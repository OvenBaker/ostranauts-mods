using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Ostranauts.ShipGUIs.Utilities;

namespace Torchship
{
    /// <summary>
    /// The electrojets' heaters at work, the stock Chimera's with them. To the ship they are gas jets among the others, and
    /// PeroxideJets keeps the ship's sums; here is how hot each one's gas is, and what that costs.
    ///
    /// Some heads have a heater of their own. For others a heating intake does it: such heads burn the gas on their own hot
    /// intakes first, and that gas alone is hot. An intake has heat for so much strength; more heads than that share it.
    /// To the game a heating intake is an ordinary one, and feeds every gas jet, but the rest leave its gas till last.
    ///
    /// Heat is paid for by the kilogram of gas, from what the heater's own power sockets are joined to, by the
    /// game's own routine for that (Powered.GatherPower): producers first, then the fullest battery. The game puts no limit
    /// on what a conduit carries or how fast a battery empties. A burn whose power is not all there fires cold.
    ///
    /// A course the console flies has its thrust worked out beforehand. What was to be hot in it is paid for as it goes;
    /// what cannot be paid for costs the gas a cold jet would have needed instead, and the course ends there.
    ///
    /// Computer pilots do not mind their batteries: on a ship one of them flies the Chimera is always hot and free, and a
    /// head of ours always cold.
    /// </summary>
    internal static class Electrojets
    {
        private sealed class State { internal bool Hot; internal double Kw = -1.0; }      // Kw: at its last burn; below 0 for none yet
        private static readonly ConditionalWeakTable<CondOwner, State> States = new ConditionalWeakTable<CondOwner, State>();
        private static readonly AccessTools.FieldRef<Powered, double> ran = AccessTools.FieldRefAccess<Powered, double>("fUpdateLast");
        private static readonly Func<Powered, double, List<CondOwner>, double> gather = AccessTools.MethodDelegate<Func<Powered, double, List<CondOwner>, double>>(AccessTools.Method(typeof(Powered), "GatherPower"));
        private static readonly Func<Powered, List<CondOwner>, double> query = AccessTools.MethodDelegate<Func<Powered, List<CondOwner>, double>>(AccessTools.Method(typeof(Powered), "QueryPower"));

        internal static int Cold;               // above 0: every heater is taken as off, for a ship's file

        private static ElectrojetModel.Head Of(CondOwner co) { ElectrojetModel.Head h; return co.strCODef != null && ElectrojetParts.Heads.TryGetValue(co.strCODef, out h) ? h : null; }
        private static ElectrojetModel.Intake Heater(CondOwner co) { ElectrojetModel.Intake i; return co != null && co.strCODef != null && ElectrojetParts.Intakes.TryGetValue(co.strCODef, out i) ? i : null; }
        internal static bool Is(CondOwner co) { return Of(co) != null; }
        internal static bool IsIntake(CondOwner co) { return Heater(co) != null; }

        /// <summary>A computer pilot's ship. The game never takes that mark off again, so one the player owns or stands in is the player's.</summary>
        private static bool Flown(Ship ship)
        {
            if (!ship.IsAIShip || CrewSim.coPlayer != null && CrewSim.coPlayer.OwnsShip(ship.strRegID)) return false;
            CondOwner crew = CrewSim.GetSelectedCrew();
            return crew == null || crew.ship != ship;
        }

        /// <summary>The heads aboard that one kind of heating intake serves, and what it does for them now.</summary>
        internal sealed class Bank
        {
            internal ElectrojetModel.Intake Kind;
            internal readonly List<CondOwner> Heads = new List<CondOwner>();
            internal List<CondOwner> Hot;                       // the intakes that are hot
            internal double Strength, Share, Gas, Got;          // of the heads; of their gas that is hot; kg on the hot intakes; kg the last burn had from them
            internal double Adds { get { double sum = 0.0; foreach (CondOwner h in Heads) sum += (Of(h).Hot - Of(h).Cold) * Share; return sum; } }
        }

        /// <summary>The banks with a hot intake that has gas. most: with what its canisters hold when full.</summary>
        internal static List<Bank> Banks(Ship ship, List<CondOwner> jets, bool most)
        {
            List<Bank> all = new List<Bank>();
            if (Cold > 0 || ElectrojetParts.Intakes.Count == 0 || ship.aRCSDistros == null || Flown(ship)) return all;
            foreach (Bank b in Served(jets))
            {
                b.Hot = ship.aRCSDistros.FindAll(i => Heater(i) == b.Kind && States.GetOrCreateValue(i).Hot);
                if (b.Hot.Count == 0 || !((b.Gas = PeroxideJets.On(ship, b.Hot, most)) > PeroxideModel.Dregs)) continue;
                b.Share = ElectrojetModel.Share(b.Kind.Heats * b.Hot.Count, b.Strength);
                all.Add(b);
            }
            return all;
        }

        private static List<Bank> Served(List<CondOwner> jets)
        {
            List<Bank> all = new List<Bank>();
            foreach (CondOwner jet in jets)
            {
                ElectrojetModel.Head h = jet == null ? null : Of(jet);
                ElectrojetModel.Intake kind = h == null ? null : ElectrojetModel.Feeds(h);
                if (kind == null) continue;
                Bank b = all.Find(x => x.Kind == kind);
                if (b == null) all.Add(b = new Bank { Kind = kind });
                b.Heads.Add(jet); b.Strength += h.Strength;
            }
            return all;
        }

        /// <summary>A head's exhaust factor as things are now. banks: the ship's, or null to take a head that has no heater as cold.</summary>
        internal static double Factor(CondOwner co, List<Bank> banks)
        {
            ElectrojetModel.Head h = Of(co);
            if (Cold > 0) return h.Cold;
            if (Flown(co.ship)) return h == ElectrojetModel.Chimera ? h.Hot : h.Cold;
            if (h.From == null) return States.GetOrCreateValue(co).Hot ? h.Hot : h.Cold;
            Bank b = banks == null ? null : banks.Find(x => x.Kind.Key == h.From);
            return b == null ? h.Cold : ElectrojetModel.Factor(h, b.Share);
        }

        // ---------------------------------------------------------------- the power

        /// <summary>What the head's sockets are joined to, as the game finds it.</summary>
        private static List<CondOwner> Sources(CondOwner co)
        {
            List<CondOwner> all = new List<CondOwner>();
            Powered pwr = co.Pwr;
            if (pwr == null || pwr.jsonPI == null || pwr.jsonPI.aInputPts == null) return all;
            foreach (string point in pwr.jsonPI.aInputPts)
            {
                UnityEngine.Vector2 at = co.GetPos(point);
                Tile tile = co.ship.GetTileAtWorldCoords1(at.x, at.y, true);
                if (tile == null) continue;
                foreach (Powered p in tile.aConnectedPowerCOs) if (p != null && p.CO != null && !all.Contains(p.CO)) all.Add(p.CO);
            }
            return all;
        }

        /// <summary>What they will give the heaters, kWh. Asked of each through the game, so that a battery Ad Aspera has cut out gives nothing.</summary>
        private static double Supply(CondOwner co, List<CondOwner> sources)
        {
            double all = 0.0;
            foreach (CondOwner s in sources)
            {
                double held = query(co.Pwr, new List<CondOwner> { s });
                if (held > 0.0) all += ElectrojetModel.Lends(held, s.Pwr.PowerStoredMax, s.HasCond("IsPowerGen"));
            }
            return all;
        }

        /// <summary>Takes it. The battery's own readout adds up what it is told over its last seconds as if told once a second, so it is told the energy, however short the burn.</summary>
        private static void Take(CondOwner co, List<CondOwner> sources, double kWh)
        {
            double was = ran(co.Pwr);
            ran(co.Pwr) = co.Clock.Epoch - 1.0;
            try { gather(co.Pwr, kWh, sources); }
            finally { ran(co.Pwr) = was; }
        }

        /// <summary>Once a second: which heaters of the ship's have power for a burn now, and the intakes gas and a head to heat it for. A cold one comes on only with enough for five seconds of them all.</summary>
        internal static void Look(Ship ship, List<CondOwner> jets)
        {
            if (jets == null || Flown(ship)) return;
            List<Bank> served = Served(jets);
            List<CondOwner> intakes = ship.aRCSDistros == null ? new List<CondOwner>() : ship.aRCSDistros.FindAll(IsIntake);
            double power = 0.0;
            foreach (CondOwner co in jets) if (co != null && Is(co) && Of(co).From == null) power += Of(co).Power;
            foreach (Bank b in served)
            {
                double share = ElectrojetModel.Share(b.Kind.Heats * intakes.FindAll(i => Heater(i) == b.Kind).Count, b.Strength);
                foreach (CondOwner h in b.Heads) power += Of(h).Power * share * (1.0 + ElectrojetModel.Leak);
            }
            foreach (CondOwner co in jets) if (co != null && Is(co) && Of(co).From == null) Look(co, power);
            foreach (CondOwner i in intakes)
                if (served.Exists(b => b.Kind == Heater(i)) && Gas(i) > PeroxideModel.Dregs) Look(i, power); else States.GetOrCreateValue(i).Hot = false;
        }

        private static void Look(CondOwner heater, double power)
        {
            State s = States.GetOrCreateValue(heater);
            s.Hot = ElectrojetModel.On(s.Hot, Supply(heater, Sources(heater)), power);
        }

        private static double Gas(CondOwner intake) { return PeroxideJets.On(intake.ship, new List<CondOwner> { intake }, false); }

        /// <summary>Whether this heater has the power for a burn, which it then has had. If not it is cold from here on.</summary>
        private static bool Paid(CondOwner heater, double kWh, double seconds)
        {
            State s = States.GetOrCreateValue(heater);
            List<CondOwner> sources = Sources(heater);
            s.Hot = Supply(heater, sources) >= kWh;
            if (!s.Hot) return false;
            Take(heater, sources, kWh);
            s.Kw = kWh * 3600.0 / seconds;
            return true;
        }

        /// <summary>
        /// Pays for the heat in this much gas, burnt by gas jets of this strength in all: each head has its share of it by
        /// strength. banks: with what each got from its hot intakes. plan: the exhaust factor each head was to have, or null
        /// for what it has now. The answer is what the heads fell short of that, summed.
        /// </summary>
        internal static double Pay(Ship ship, List<CondOwner> heads, List<Bank> banks, double kg, double strength, double seconds, Dictionary<CondOwner, double> plan)
        {
            if (!(kg > 0.0) || !(strength > 0.0) || Flown(ship)) return 0.0;
            double lost = 0.0;
            if (ship.aRCSDistros != null) foreach (CondOwner i in ship.aRCSDistros) if (IsIntake(i)) States.GetOrCreateValue(i).Kw = 0.0;
            Dictionary<Bank, double> hot = new Dictionary<Bank, double>();
            foreach (Bank b in banks) hot[b] = Heat(b, heads, kg / strength, seconds, plan);
            foreach (CondOwner co in heads)
            {
                ElectrojetModel.Head h = Of(co);
                double meant = plan == null ? Factor(co, banks) : plan[co], got = h.Cold;
                if (h.From == null)
                {
                    States.GetOrCreateValue(co).Kw = 0.0;
                    if (meant > h.Cold && Paid(co, h.Energy(kg * h.Strength / strength), seconds)) got = h.Hot;
                }
                else foreach (Bank b in banks) if (b.Kind.Key == h.From) got = ElectrojetModel.Factor(h, hot[b]);
                lost += Math.Max(0.0, meant - got);
            }
            return lost;
        }

        /// <summary>Heats what a bank's heads burn, each hot intake its part of it. The answer is the share of their gas that came out hot.</summary>
        private static double Heat(Bank b, List<CondOwner> heads, double each, double seconds, Dictionary<CondOwner, double> plan)
        {
            double want = b.Share, kWh = 0.0, hot = 0.0, need = each * b.Strength;
            foreach (CondOwner co in b.Heads)
            {
                ElectrojetModel.Head h = Of(co);
                kWh += h.Energy(each * h.Strength);
                if (plan != null) want = Math.Min(b.Share, (plan[co] - h.Cold) / (h.Hot - h.Cold));       // no hotter than the course has use for
            }
            double part = need > 0.0 ? Math.Max(0.0, want) * (b.Got > need * 0.9999 ? 1.0 : b.Got / need) / b.Hot.Count : 0.0;         // rounding is no shortage
            if (!(part > 0.0)) return 0.0;
            foreach (CondOwner i in b.Hot)
            {
                double energy = kWh * part, leak = energy * ElectrojetModel.Leak;
                if (!Paid(i, energy + leak, seconds)) continue;
                hot += part;
                Peroxide.Sky.Give(i.ship.GetRoomAtWorldCoords1(i.GetPos("Power"), false), i.ship, leak * 3.6e6);
            }
            return hot;
        }

        // ---------------------------------------------------------------- a plotted course

        private sealed class Plan { internal Dictionary<CondOwner, double> Factors; internal double At; }         // each head's exhaust factor when it was plotted; when the game last moved the ship along it
        private static readonly ConditionalWeakTable<NavData, Plan> Plans = new ConditionalWeakTable<NavData, Plan>();
        private static NavData course;
        /// <summary>How long the step along the course is, s.</summary>
        internal static double Step;

        /// <summary>Whether the game is moving this ship along its course.</summary>
        internal static bool Coursing(Ship ship) { return course != null && ship.objSS != null && ship.objSS.NavData == course; }

        /// <summary>The exhaust factor the course counts on from each head. One read from a save does not say: as hot as it can be with the intakes that are on, so that a course is never cheaper for it.</summary>
        internal static Dictionary<CondOwner, double> Meant(Ship ship, List<CondOwner> heads)
        {
            Dictionary<CondOwner, double> known = Plans.GetOrCreateValue(course).Factors, all = new Dictionary<CondOwner, double>();
            List<Bank> served = Served(heads);
            foreach (CondOwner co in heads)
            {
                double f;
                ElectrojetModel.Head h = Of(co);
                Bank b = h.From == null ? null : served.Find(x => x.Kind.Key == h.From);
                all[co] = known != null ? known.TryGetValue(co, out f) ? f : h.Cold : b == null ? h.Hot
                    : ElectrojetModel.Factor(h, ElectrojetModel.Share(b.Kind.Heats * ship.aRCSDistros.FindAll(i => Heater(i) == b.Kind).Count, b.Strength));
            }
            return all;
        }

        [HarmonyPatch(typeof(NavData), MethodType.Constructor, typeof(Ship))]
        internal static class PlotPatch
        {
            private static void Postfix(NavData __instance, Ship ship)
            {
                try
                {
                    List<CondOwner> heads = PeroxideJets.Heads(ship);
                    if (heads == null) return;
                    List<Bank> banks = Banks(ship, heads, false);
                    Dictionary<CondOwner, double> all = new Dictionary<CondOwner, double>();
                    foreach (CondOwner co in heads) all[co] = Factor(co, banks);
                    Plans.GetOrCreateValue(__instance).Factors = all;
                }
                catch (Exception e) { Failed(e); }
            }
        }

        [HarmonyPatch(typeof(NavData), "TimeAdvance")]
        internal static class CoursePatch
        {
            private static void Prefix(NavData __instance)
            {
                course = __instance;
                Plan p = Plans.GetOrCreateValue(__instance);
                double now = StarSystem.fEpoch;
                Step = p.At > 0.0 && now > p.At ? now - p.At : 1.0;
                p.At = now;
            }
            private static Exception Finalizer(Exception __exception) { course = null; return __exception; }
        }

        // ---------------------------------------------------------------- the Chimera in saves

        [HarmonyPatch(typeof(CondOwner), "SetData")]
        internal static class ReadPatch
        {
            private static void Postfix(CondOwner __instance, JsonCondOwnerSave jCOSIn)
            {
                KeyValuePair<string, string>[] lines;
                if (jCOSIn == null || __instance.strCODef == null || !ElectrojetParts.Changed.TryGetValue(__instance.strCODef, out lines)) return;
                foreach (KeyValuePair<string, string> l in lines) __instance.SetCondAmount(TankModel.Head(l.Value), TankModel.Amount(l.Value));
            }
        }

        [HarmonyPatch(typeof(CondOwner), "GetJSONSave")]
        internal static class WritePatch
        {
            private static void Postfix(CondOwner __instance, JsonCondOwnerSave __result)
            {
                KeyValuePair<string, string>[] lines;
                if (__result == null || __result.aConds == null || __instance.strCODef == null || !ElectrojetParts.Changed.TryGetValue(__instance.strCODef, out lines)) return;
                foreach (KeyValuePair<string, string> l in lines)
                    for (int i = 0; i < __result.aConds.Length; i++)
                        if (TankModel.Head(__result.aConds[i]) == TankModel.Head(l.Key)) __result.aConds[i] = l.Key;
            }
        }

        /// <summary>
        /// The exhaust sum for the file of a ship with a Chimera, from the parts in it: with the game's own figure for the
        /// Chimera (stock), as files are kept, or with ours, for a ship held as a record. NaN for a ship without one, one
        /// with peroxide jets, whose file has a sum of its own, or one whose parts do not add up to its jets.
        /// </summary>
        internal static double Summed(JsonShip file, bool stock)
        {
            if (file == null || file.aItems == null || file.nRCSCountRaw == 0 || ElectrojetParts.Changed.Count == 0) return double.NaN;
            double sum = 0.0; int jets = 0; bool chimera = false;
            foreach (JsonItem item in file.aItems)
            {
                string name = item == null ? null : item.strName;
                if (name == null) continue;
                if (name.StartsWith(PeroxideParts.Jet(""), StringComparison.Ordinal) || name.StartsWith(PeroxideParts.Intake(""), StringComparison.Ordinal)) return double.NaN;
                double factor = Listed(name);
                if (double.IsNaN(factor)) continue;
                jets++;
                if (name == ElectrojetParts.Miura)
                {
                    chimera = true;
                    if (stock) foreach (KeyValuePair<string, string> l in ElectrojetParts.Changed[name]) if (TankModel.Head(l.Key) == "StatThrustExhaustV") factor = TankModel.Amount(l.Key);
                }
                sum += factor;
            }
            return chimera && jets == file.nRCSCountRaw ? sum : double.NaN;
        }

        /// <summary>A definition's exhaust factor, if it is a jet the game would count; otherwise NaN.</summary>
        private static double Listed(string name)
        {
            JsonCondOwner co;
            if (name.IndexOf("RCS", StringComparison.Ordinal) < 0 && !ElectrojetParts.Heads.ContainsKey(name) || !DataHandler.dictCOs.TryGetValue(name, out co) || co == null || co.aStartingConds == null) return double.NaN;
            bool jet = false, fitted = false; double factor = 1.0;
            foreach (string line in co.aStartingConds)
                switch (TankModel.Head(line))
                {
                    case "IsRCSCluster": jet = true; break;
                    case "IsInstalled": fitted = true; break;
                    case "IsOff": return double.NaN;
                    case "StatThrustExhaustV": factor = TankModel.Amount(line); break;
                }
            return jet && fitted ? factor : double.NaN;
        }

        // ---------------------------------------------------------------- the info panel

        private const string Room = " The heaters leave a battery's last tenth alone, and come back on once there is power for five seconds of them all.";

        private static AdAspera.Radiators.Row Drew(CondOwner co)
        {
            return Peroxide.Row("Last burn", "What its heater drew the last time the jets fired. Between burns it draws nothing.", () => { double kw = States.GetOrCreateValue(co).Kw; return kw < 0.0 ? "none yet" : kw.ToString(kw < 10.0 ? "0.0" : "#,0") + " kW"; });
        }

        internal static IEnumerable<AdAspera.Radiators.Row> Rows(CondOwner co)
        {
            ElectrojetModel.Head h = Of(co);
            if (h.From != null)
                return new[]
                {
                    Peroxide.Row("Gas", "Whether it would fire hot now. It has no heater of its own: a " + ElectrojetModel.Feeds(h).Called + " heats its gas.", () => co.HasCond("IsOff") ? "off" : Fed(co, h)),
                };
            return new[]
            {
                Peroxide.Row("Heater", "Whether it would fire hot now. It needs " + h.Power.ToString("0") + " kW at full thrust, and more with a turn or a sideways push at the same time." + Room, () =>
                {
                    if (co.HasCond("IsOff")) return "off";
                    if (Factor(co, null) > h.Cold) return "hot";
                    return Flown(co.ship) ? "cold: a computer pilot has the ship" : "cold: not enough power";
                }),
                Drew(co),
            };
        }

        private static string Fed(CondOwner co, ElectrojetModel.Head h)
        {
            if (Flown(co.ship)) return "cold: a computer pilot has the ship";
            string intake = ElectrojetModel.Feeds(h).Called;
            List<CondOwner> on = co.ship.aRCSDistros == null ? new List<CondOwner>() : co.ship.aRCSDistros.FindAll(i => Heater(i) == ElectrojetModel.Feeds(h));
            if (on.Count == 0) return "cold: no working " + intake;
            Bank b = Banks(co.ship, PeroxideJets.Heads(co.ship) ?? new List<CondOwner>(), false).Find(x => x.Kind.Key == h.From);
            if (b != null) return b.Share < 1.0 ? "hot, " + (100.0 * b.Share).ToString("0") + "% of it: too few intakes" : "hot";
            return "cold: " + intake + ", " + Why(on[0]);
        }

        /// <summary>Why a heating intake that is on heats nothing.</summary>
        private static string Why(CondOwner i) { return Gas(i) > PeroxideModel.Dregs ? "not enough power" : "no gas"; }

        internal static IEnumerable<AdAspera.Radiators.Row> IntakeRows(CondOwner co)
        {
            ElectrojetModel.Intake kind = Heater(co);
            Func<Bank> served = () => Served(PeroxideJets.Heads(co.ship) ?? new List<CondOwner>()).Find(b => b.Kind == kind);
            return new[]
            {
                Peroxide.Row("Heater", "Whether it is heating gas for the heads made for it. It feeds any other gas jet cold." + Room, () =>
                {
                    if (co.HasCond("IsOff")) return "off";
                    if (served() == null) return "cold: no jet aboard is made for it";
                    if (Flown(co.ship)) return "cold: a computer pilot has the ship";
                    return States.GetOrCreateValue(co).Hot ? "hot" : "cold: " + Why(co);
                }),
                Peroxide.Row("Heats for", "The strength of the heads made for it that are aboard, and how much one of these intakes has heat for.", () => { Bank b = served(); return PartFigures.Text(b == null ? 0.0 : b.Strength) + " of " + PartFigures.Text(kind.Heats); }),
                Drew(co),
            };
        }

        private static void Failed(Exception e) { Report.Once("The electrojets failed", e); }
    }
}
