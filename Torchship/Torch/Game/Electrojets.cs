using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using Ostranauts.ShipGUIs.Utilities;

namespace Torchship
{
    /// <summary>
    /// The electrojets' heaters at work, the stock Chimera's with them. To the ship they are gas jets among the others, and
    /// PeroxideJets keeps the ship's sums; here is how hot each one's gas is, and what that costs.
    ///
    /// Some heads have a heater of their own. The others are fed: the heaters aboard, wherever they stand, make one capacity
    /// for the ship, in kilowatts, and the fed heads share it. With too little of it their gas is less hot. Stock jets are
    /// never heated, and which intake the gas came from does not matter.
    ///
    /// The game takes a ship's exhaust factor as the plain mean over its jets, which gives some of a small hot jet's heat to
    /// a strong cold one beside it. On a ship with a head of ours the mean is taken by strength, so each jet gives its own
    /// thrust and no other's.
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
        private static ElectrojetModel.Heater Heater(CondOwner co) { ElectrojetModel.Heater h; return co != null && co.strCODef != null && ElectrojetParts.Heaters.TryGetValue(co.strCODef, out h) ? h : null; }
        internal static bool Is(CondOwner co) { return Of(co) != null; }
        internal static bool IsHeater(CondOwner co) { return Heater(co) != null; }

        /// <summary>Whether the mean over these jets is by strength: there is a head of ours among them. With no more than a stock Chimera it is the game's own.</summary>
        internal static bool Weighs(List<CondOwner> jets) { return jets != null && jets.Exists(j => j != null && Is(j) && Of(j) != ElectrojetModel.Chimera); }

        /// <summary>A computer pilot's ship. The game never takes that mark off again, so one the player owns or stands in is the player's.</summary>
        private static bool Flown(Ship ship)
        {
            if (!ship.IsAIShip || CrewSim.coPlayer != null && CrewSim.coPlayer.OwnsShip(ship.strRegID)) return false;
            CondOwner crew = CrewSim.GetSelectedCrew();
            return crew == null || crew.ship != ship;
        }

        private static readonly ConditionalWeakTable<Ship, List<CondOwner>> Aboard = new ConditionalWeakTable<Ship, List<CondOwner>>();     // each ship's fitted heaters, which the game keeps no list of

        /// <summary>A thing has come aboard, or gone.</summary>
        internal static void Fit(Ship ship, CondOwner co, bool there)
        {
            if (!IsHeater(co)) return;
            List<CondOwner> all = Aboard.GetOrCreateValue(ship);
            all.Remove(co);
            if (there) all.Add(co);
        }

        private static List<CondOwner> Fitted(Ship ship)
        {
            List<CondOwner> all = Aboard.GetOrCreateValue(ship);
            all.RemoveAll(c => c == null || c.bDestroyed);
            return all;
        }
        /// <summary>The ship's heaters that are whole, switched on and have their valve power.</summary>
        private static List<CondOwner> Working(Ship ship) { return Fitted(ship).FindAll(c => !c.HasCond("IsOff") && !c.HasCond("IsDamaged")); }

        private static List<CondOwner> Hot(Ship ship) { return Working(ship).FindAll(c => States.GetOrCreateValue(c).Hot); }
        /// <summary>The heat these heaters can put into gas, kW.</summary>
        private static double Capacity(List<CondOwner> heaters) { double sum = 0.0; foreach (CondOwner c in heaters) sum += Heater(c).Kw; return sum; }
        /// <summary>What the fed heads among these jets can take at full thrust, kW.</summary>
        private static double Need(List<CondOwner> jets) { double sum = 0.0; foreach (CondOwner c in jets) if (c != null && Is(c) && Of(c).Fed) sum += Of(c).Power; return sum; }

        /// <summary>The share of full heat the ship's fed heads get now.</summary>
        internal static double Share(Ship ship, List<CondOwner> jets)
        {
            double need = Cold > 0 || jets == null ? 0.0 : Need(jets);
            return need > 0.0 && !Flown(ship) ? ElectrojetModel.Share(Capacity(Hot(ship)), need) : 0.0;
        }

        /// <summary>A head's exhaust factor as things are now. share: what its ship's fed heads get (Share).</summary>
        internal static double Factor(CondOwner co, double share)
        {
            ElectrojetModel.Head h = Of(co);
            if (Cold > 0) return h.Cold;
            if (Flown(co.ship)) return h == ElectrojetModel.Chimera ? h.Hot : h.Cold;
            return h.Fed ? ElectrojetModel.Factor(h, share) : States.GetOrCreateValue(co).Hot ? h.Hot : h.Cold;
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

        /// <summary>Once a second: which heaters of the ship's, in a head or not, have power for a burn now. A cold one comes on only with enough for five seconds of them all.</summary>
        internal static void Look(Ship ship, List<CondOwner> jets)
        {
            if (jets == null || Flown(ship)) return;
            List<CondOwner> heaters = Working(ship);
            double need = Need(jets), capacity = Capacity(heaters), share = ElectrojetModel.Share(capacity, need), power = 0.0;
            foreach (CondOwner co in jets)
            {
                if (co == null || !Is(co)) continue;
                ElectrojetModel.Head h = Of(co);
                if (!h.Fed) power += h.Power; else foreach (CondOwner c in heaters) power += h.Power * share * Heater(c).Kw / capacity * (1.0 + Heater(c).Leak);
            }
            foreach (CondOwner co in jets) if (co != null && Is(co) && !Of(co).Fed) Look(co, power);
            foreach (CondOwner c in heaters) if (need > 0.0) Look(c, power); else States.GetOrCreateValue(c).Hot = false;
        }

        private static void Look(CondOwner heater, double power)
        {
            State s = States.GetOrCreateValue(heater);
            s.Hot = ElectrojetModel.On(s.Hot, Supply(heater, Sources(heater)), power);
        }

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
        /// strength. plan: the exhaust factor each head was to have, or null for what it has now, with share for the fed
        /// ones. The answer is what the heads fell short of that, summed, by strength where the ship's mean is.
        /// </summary>
        internal static double Pay(Ship ship, List<CondOwner> heads, double share, double kg, double strength, double seconds, Dictionary<CondOwner, double> plan)
        {
            if (!(kg > 0.0) || !(strength > 0.0) || Flown(ship)) return 0.0;
            bool weigh = Weighs(heads);
            double lost = 0.0, kWh = 0.0, want = plan == null ? share : 0.0;
            foreach (CondOwner co in heads)
            {
                ElectrojetModel.Head h = Of(co);
                if (!h.Fed) continue;
                kWh += h.Energy(kg * h.Strength / strength);
                if (plan != null) want = Math.Max(want, ElectrojetModel.ShareFor(h, plan[co]));
            }
            foreach (CondOwner c in Working(ship)) States.GetOrCreateValue(c).Kw = 0.0;
            double got = Heat(plan == null ? Hot(ship) : Working(ship), Need(heads), kWh, want, seconds);
            foreach (CondOwner co in heads)
            {
                ElectrojetModel.Head h = Of(co);
                double meant = plan == null ? Factor(co, share) : plan[co], factor = h.Fed ? ElectrojetModel.Factor(h, got) : h.Cold;
                if (!h.Fed)
                {
                    States.GetOrCreateValue(co).Kw = 0.0;
                    if (meant > h.Cold && Paid(co, h.Energy(kg * h.Strength / strength), seconds)) factor = h.Hot;
                }
                lost += (weigh ? h.Strength : 1.0) * Math.Max(0.0, meant - factor);
            }
            return lost;
        }

        /// <summary>Gives the fed heads' gas this share (want) of its full heat (kWh), as far as these heaters go, each its part by its capacity. The answer is the share it got.</summary>
        private static double Heat(List<CondOwner> heaters, double need, double kWh, double want, double seconds)
        {
            double capacity = Capacity(heaters), got = 0.0;
            want = Math.Min(want, ElectrojetModel.Share(capacity, need));
            if (!(want > 0.0)) return 0.0;
            Dictionary<Room, double> warmed = new Dictionary<Room, double>();
            foreach (CondOwner c in heaters)
            {
                ElectrojetModel.Heater h = Heater(c);
                double part = want * h.Kw / capacity, leak = kWh * part * h.Leak;
                if (!Paid(c, kWh * part + leak, seconds)) continue;
                got += part;
                Room room = c.ship.GetRoomAtWorldCoords1(c.GetPos("Power"), false);
                if (room == null) continue;
                double had;
                warmed.TryGetValue(room, out had);
                warmed[room] = had + leak * 3.6e6;
            }
            foreach (KeyValuePair<Room, double> r in warmed) Peroxide.Sky.Give(r.Key, heaters[0].ship, r.Value, seconds);
            return got;
        }

        // ---------------------------------------------------------------- a plotted course

        private sealed class Plan { internal Dictionary<CondOwner, double> Factors; internal double At; }         // each head's exhaust factor when it was plotted; when the game last moved the ship along it
        private static readonly ConditionalWeakTable<NavData, Plan> Plans = new ConditionalWeakTable<NavData, Plan>();
        private static NavData course;
        /// <summary>How long the step along the course is, s.</summary>
        internal static double Step;

        /// <summary>Whether the game is moving this ship along its course.</summary>
        internal static bool Coursing(Ship ship) { return course != null && ship.objSS != null && ship.objSS.NavData == course; }

        /// <summary>The exhaust factor the course counts on from each head. One read from a save does not say: as hot as the heaters that are on can make it, so that a course is never cheaper for it.</summary>
        internal static Dictionary<CondOwner, double> Meant(Ship ship, List<CondOwner> heads)
        {
            Dictionary<CondOwner, double> known = Plans.GetOrCreateValue(course).Factors, all = new Dictionary<CondOwner, double>();
            double share = ElectrojetModel.Share(Capacity(Working(ship)), Need(heads)), f;
            foreach (CondOwner co in heads) all[co] = known != null ? known.TryGetValue(co, out f) ? f : Of(co).Cold : ElectrojetModel.Factor(Of(co), Of(co).Fed ? share : 1.0);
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
                    double share = Share(ship, heads);
                    Dictionary<CondOwner, double> all = new Dictionary<CondOwner, double>();
                    foreach (CondOwner co in heads) all[co] = Factor(co, share);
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
        /// Chimera (stock), as files are kept, or with ours, for a ship held as a record; by strength with a head of ours in it. NaN for a ship without one, one
        /// with peroxide jets, whose file has a sum of its own, or one whose parts do not add up to its jets.
        /// </summary>
        internal static double Summed(JsonShip file, bool stock)
        {
            if (file == null || file.aItems == null || file.nRCSCountRaw == 0 || ElectrojetParts.Changed.Count == 0) return double.NaN;
            double sum = 0.0, weighed = 0.0, strong = 0.0; int jets = 0; bool chimera = false, ours = false;
            foreach (JsonItem item in file.aItems)
            {
                string name = item == null ? null : item.strName;
                if (name == null) continue;
                if (name.StartsWith(PeroxideParts.Jet(""), StringComparison.Ordinal) || name.StartsWith(PeroxideParts.Intake(""), StringComparison.Ordinal)) return double.NaN;
                double strength, factor = Listed(name, out strength);
                if (double.IsNaN(factor)) continue;
                jets++;
                if (name == ElectrojetParts.Miura)
                {
                    chimera = true;
                    if (stock) foreach (KeyValuePair<string, string> l in ElectrojetParts.Changed[name]) if (TankModel.Head(l.Key) == "StatThrustExhaustV") factor = TankModel.Amount(l.Key);
                }
                else if (ElectrojetParts.Heads.ContainsKey(name)) ours = true;
                sum += factor; weighed += strength * factor; strong += strength;
            }
            if (!chimera || jets != file.nRCSCountRaw) return double.NaN;
            return ours ? weighed / strong * jets : sum;
        }

        /// <summary>A definition's exhaust factor and strength, if it is a jet the game would count; otherwise NaN.</summary>
        private static double Listed(string name, out double strength)
        {
            strength = 1.0;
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
                    case "StatThrustStrength": strength = TankModel.Amount(line); break;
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
            if (h.Fed)
                return new[]
                {
                    Peroxide.Row("Heat", "How hot it would fire now. It has no heater of its own: the ship's gas heaters share their heat among all the jets like it, " + h.Power.ToString("0") + " kW for this one at full thrust.", () => co.HasCond("IsOff") ? "off" : Fed(co.ship)),
                };
            return new[]
            {
                Peroxide.Row("Heater", "Whether it would fire hot now. It needs " + h.Power.ToString("0") + " kW at full thrust, and more with a turn or a sideways push at the same time." + Room, () =>
                {
                    if (co.HasCond("IsOff")) return "off";
                    if (Factor(co, 0.0) > h.Cold) return "hot";
                    return Flown(co.ship) ? "cold: a computer pilot has the ship" : "cold: not enough power";
                }),
                Drew(co),
            };
        }

        private static string Fed(Ship ship)
        {
            if (Flown(ship)) return "cold: a computer pilot has the ship";
            if (Working(ship).Count == 0) return "cold: no gas heater working";
            double share = Share(ship, PeroxideJets.Heads(ship));
            return share >= 1.0 ? "full" : share > 0.0 ? ElectrojetModel.Percent(share) + " of full: " + (Idle(ship) > 0 ? Idle(ship) + (Idle(ship) == 1 ? " heater" : " heaters") + " off" : "too few heaters") : "cold: not enough power for the heaters";
        }

        /// <summary>How many of the ship's heaters are broken, off or without power.</summary>
        private static int Idle(Ship ship) { return Fitted(ship).Count - Hot(ship).Count; }

        /// <summary>What the ship's hot heaters give of the heat its fed heads can take, and how many are not hot: "heaters 75%, 1 off". Null with no such head.</summary>
        internal static string Told(Ship ship)
        {
            List<CondOwner> heads = ship == null ? null : PeroxideJets.Heads(ship);
            if (heads == null || !(Need(heads) > 0.0)) return null;
            return "heaters " + ElectrojetModel.Percent(Share(ship, heads)) + (Idle(ship) > 0 ? ", " + Idle(ship) + " off" : "");
        }

        internal static IEnumerable<AdAspera.Radiators.Row> HeaterRows(CondOwner co)
        {
            Func<double> need = () => Need(PeroxideJets.Heads(co.ship) ?? new List<CondOwner>());
            return new[]
            {
                Peroxide.Row("Heater", "Whether it has power to heat gas now." + Room, () =>
                {
                    if (co.HasCond("IsDamaged")) return "broken";
                    if (co.HasCond("IsOff")) return "off";
                    if (!(need() > 0.0)) return "cold: no jet aboard needs it";
                    if (Flown(co.ship)) return "cold: a computer pilot has the ship";
                    return States.GetOrCreateValue(co).Hot ? "hot" : "cold: not enough power";
                }),
                Peroxide.Row("Ship's heaters", "What all the gas heaters aboard that are on can give, against what the jets that need it can take at full thrust. With less the jets push less; more is no use.", () => Capacity(Working(co.ship)).ToString("#,0") + " kW for jets of " + need().ToString("#,0") + " kW"),
                Drew(co),
            };
        }

        /// <summary>The nav console's reserves panel says it under the ship's power.</summary>
        [HarmonyPatch(typeof(NavModReserves), "SetPower")]
        internal static class PanelHeaters
        {
            private static void Postfix(CondOwner ___COSelf, TMPro.TMP_Text ___txtPower)
            {
                try { string told = ___COSelf == null || ___txtPower == null ? null : Told(___COSelf.ship); if (told != null) ___txtPower.text += "\n" + told; }
                catch (Exception e) { Failed(e); }
            }
        }

        private static void Failed(Exception e) { Report.Once("The electrojets failed", e); }
    }
}
