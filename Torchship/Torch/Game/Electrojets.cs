using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using Ostranauts.ShipGUIs.Utilities;

namespace Torchship
{
    /// <summary>
    /// The heaters at work: the electrojets' own, the stock Chimera's with them, and the gas heaters that serve the whole
    /// ship. GasStream keeps the ship's sums and JetStream works out how hot each jet's gas is; here is which heaters have
    /// power, and what the heat costs. Every gas heater aboard adds to one capacity, in kilowatts, wherever it stands.
    ///
    /// The game takes a ship's exhaust factor as the plain mean over its jets, which gives some of a small hot jet's heat to
    /// a strong cold one beside it. On a ship with a head of ours the mean is taken by strength, so each jet gives its own
    /// thrust and no other's.
    ///
    /// Heat is paid for as it goes into the gas, from what the heater's own power sockets are joined to, by the
    /// game's own routine for that (Powered.GatherPower): producers first, then the fullest battery. The game puts no limit
    /// on what a conduit carries or how fast a battery empties. A heater whose power is not all there gives none.
    ///
    /// A course the console flies has its thrust worked out beforehand. What was to be hot in it is paid for as it goes;
    /// what cannot be had costs the gas a cooler jet would have needed instead, and the course ends there.
    ///
    /// Computer pilots do not mind their batteries: on a ship one of them flies the Chimera is always hot and free, and no
    /// other heater works.
    /// </summary>
    internal static class Electrojets
    {
        private sealed class State { internal bool Hot; internal double Kw = -1.0, Got; }      // at its last burn: what it drew, below 0 for none yet; and, for a jet, how much of the heat it can stand its gas had
        private static readonly ConditionalWeakTable<CondOwner, State> States = new ConditionalWeakTable<CondOwner, State>();
        private static readonly AccessTools.FieldRef<Powered, double> ran = AccessTools.FieldRefAccess<Powered, double>("fUpdateLast");
        private static readonly Func<Powered, double, List<CondOwner>, double> gather = AccessTools.MethodDelegate<Func<Powered, double, List<CondOwner>, double>>(AccessTools.Method(typeof(Powered), "GatherPower"));
        private static readonly Func<Powered, List<CondOwner>, double> query = AccessTools.MethodDelegate<Func<Powered, List<CondOwner>, double>>(AccessTools.Method(typeof(Powered), "QueryPower"));

        internal static int Cold;               // above 0: every jet is taken as cold, for a ship's file

        private static ElectrojetModel.Head Of(CondOwner co) { ElectrojetModel.Head h; return co.strCODef != null && ElectrojetParts.Heads.TryGetValue(co.strCODef, out h) ? h : null; }
        private static ElectrojetModel.Heater Heater(CondOwner co) { ElectrojetModel.Heater h; return co != null && co.strCODef != null && ElectrojetParts.Heaters.TryGetValue(co.strCODef, out h) ? h : null; }
        internal static bool Is(CondOwner co) { return Of(co) != null; }
        internal static bool IsHeater(CondOwner co) { return Heater(co) != null; }

        /// <summary>How many of these jets take hot gas.</summary>
        internal static int Takers(List<CondOwner> jets) { return jets == null ? 0 : jets.FindAll(j => j != null && Is(j) && Of(j).Takes).Count; }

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

        /// <summary>The ship's jets and the heat there is for them, without what is in its tanks. all: with every heater that is on as if it had its power.</summary>
        internal static JetStream Stream(Ship ship, List<CondOwner> jets, bool all)
        {
            bool cold = Cold > 0, flown = !cold && Flown(ship);
            // With no head of ours, no more than a stock Chimera, the mean is the game's own.
            JetStream s = new JetStream { Jets = new JetStream.Jet[jets.Count], Plain = !jets.Exists(j => Is(j) && Of(j) != ElectrojetModel.Chimera), Kw = cold || flown ? 0.0 : Capacity(all ? Working(ship) : Hot(ship)) };
            for (int i = 0; i < jets.Count; i++)
            {
                ElectrojetModel.Head h = Of(jets[i]);
                double strong = GasStream.Figure(jets[i], "StatThrustStrength");
                s.Jets[i] = h == null ? new JetStream.Jet { Strength = strong, Cold = GasStream.Figure(jets[i], "StatThrustExhaustV") } : new JetStream.Jet
                {
                    Strength = strong,
                    Cold = flown && h == ElectrojetModel.Chimera ? h.Hottest : 1.0,
                    Own = !cold && !flown && (all || States.GetOrCreateValue(jets[i]).Hot) ? h.Own * strong : 0.0,
                    Limit = cold ? 0.0 : h.Limit,
                    Takes = h.Takes,
                };
            }
            return s;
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

        /// <summary>Once a second: which heaters of the ship's, in a jet or not, have power for a burn now. A cold one comes on only with enough for five seconds of them all, on gas that comes in cold.</summary>
        internal static void Look(Ship ship, List<CondOwner> jets)
        {
            if (jets == null || Flown(ship)) return;
            jets = jets.FindAll(j => j != null);
            JetStream.Fired f = Stream(ship, jets, true).Full();
            List<CondOwner> heaters = Working(ship);
            double power = 0.0, capacity = Capacity(heaters);
            foreach (CondOwner c in heaters) power += f.Common * Heater(c).Kw / capacity * (1.0 + Heater(c).Leak);
            foreach (double own in f.Own) power += own;
            foreach (CondOwner co in jets) if (Is(co) && Of(co).Own > 0.0) Look(co, power);
            bool any = Takers(jets) > 0;
            foreach (CondOwner c in heaters) if (any) Look(c, power); else States.GetOrCreateValue(c).Hot = false;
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

        /// <summary>Pays for the heat of a burn, each gas heater its part by its capacity, and warms the rooms they stand in. What came of the burn with the heat that could be paid for.</summary>
        internal static JetStream.Fired Pay(Ship ship, GasStream.Reading r, JetStream.Fired f, double kg, double seconds, bool all)
        {
            if (Flown(ship)) return f;
            List<CondOwner> heaters = all ? Working(ship) : Hot(ship);
            double capacity = Capacity(heaters), common = 0.0; bool unpaid = false;
            foreach (CondOwner c in Working(ship)) States.GetOrCreateValue(c).Kw = 0.0;
            Dictionary<Room, double> warmed = new Dictionary<Room, double>();
            if (f.Common > 0.0)
                foreach (CondOwner c in heaters)
                {
                    double part = f.Common * Heater(c).Kw / capacity, leak = part * Heater(c).Leak, had;
                    if (!Paid(c, (part + leak) / 3600.0, seconds)) { unpaid = true; continue; }
                    common += part;
                    Room room = c.ship.GetRoomAtWorldCoords1(c.GetPos("Power"), false);
                    if (room == null) continue;
                    warmed.TryGetValue(room, out had);
                    warmed[room] = had + leak * 1000.0;
                }
            foreach (KeyValuePair<Room, double> w in warmed) Peroxide.Sky.Give(w.Key, ship, w.Value, seconds);
            for (int i = 0; i < r.Parts.Count; i++)
            {
                if (!Is(r.Parts[i])) continue;
                States.GetOrCreateValue(r.Parts[i]).Kw = 0.0;
                bool paid = f.Own[i] > 0.0 && Paid(r.Parts[i], f.Own[i] / 3600.0, seconds);
                unpaid |= f.Own[i] > 0.0 && !paid;
                r.Stream.Jets[i].Own = paid ? f.Own[i] / seconds : 0.0;
            }
            if (unpaid) { r.Stream.Kw = common / seconds; f = r.Stream.Burn(kg, seconds); }
            for (int i = 0; i < r.Parts.Count; i++) if (Is(r.Parts[i])) States.GetOrCreateValue(r.Parts[i]).Got = JetStream.Heat(f.Factors[i]) / Of(r.Parts[i]).Limit;
            return f;
        }

        // ---------------------------------------------------------------- a plotted course

        private sealed class Plan { internal Dictionary<CondOwner, double> Factors; internal double At; }         // each head's exhaust factor when it was plotted; when the game last moved the ship along it
        private static readonly ConditionalWeakTable<NavData, Plan> Plans = new ConditionalWeakTable<NavData, Plan>();
        private static NavData course;
        /// <summary>How long the step along the course is, s.</summary>
        internal static double Step;

        /// <summary>Whether the game is moving this ship along its course.</summary>
        internal static bool Coursing(Ship ship) { return course != null && ship.objSS != null && ship.objSS.NavData == course; }

        /// <summary>
        /// The exhaust factor the course counts on from each jet; and no jet's gas is made any hotter than that. A course read
        /// from a save does not say: as hot as the heaters that are on can make it, so that it is never cheaper for it.
        /// </summary>
        internal static double[] Meant(GasStream.Reading r)
        {
            Dictionary<CondOwner, double> known = Plans.GetOrCreateValue(course).Factors;
            double[] all = r.Stream.Full().Factors;
            for (int i = 0; known != null && i < all.Length; i++)
                if (Is(r.Parts[i]))
                {
                    if (!known.TryGetValue(r.Parts[i], out all[i])) all[i] = 1.0;
                    r.Stream.Jets[i].Limit = Math.Min(r.Stream.Jets[i].Limit, JetStream.Heat(all[i] / r.Stream.Jets[i].Cold));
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
                    GasStream.Reading r = GasStream.Read(ship);
                    if (r == null) return;
                    double[] factors = r.Stream.Full().Factors;
                    Dictionary<CondOwner, double> all = new Dictionary<CondOwner, double>();
                    for (int i = 0; i < factors.Length; i++) if (Is(r.Parts[i])) all[r.Parts[i]] = factors[i];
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
        /// Chimera (stock), as files are kept, or with ours, for a ship held as a record; by strength with a head of ours in it. NaN for a ship without one, or one whose parts do not add up to its jets.
        /// </summary>
        internal static double Summed(JsonShip file, bool stock)
        {
            if (file == null || file.aItems == null || file.nRCSCountRaw == 0 || ElectrojetParts.Changed.Count == 0) return double.NaN;
            double sum = 0.0, weighed = 0.0, strong = 0.0; int jets = 0; bool chimera = false, ours = false;
            foreach (JsonItem item in file.aItems)
            {
                string name = item == null ? null : item.strName;
                if (name == null) continue;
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
            return Peroxide.Row("Last burn", "What its heater drew the last time the jets fired. Between burns it draws nothing.", () => { double kw = States.GetOrCreateValue(co).Kw; return kw < 0.0 ? "none yet" : Kilowatts(kw); });
        }

        internal static IEnumerable<AdAspera.Radiators.Row> Rows(CondOwner co)
        {
            ElectrojetModel.Head h = Of(co);
            List<AdAspera.Radiators.Row> rows = new List<AdAspera.Radiators.Row>
            {
                Peroxide.Row("Heat", "How hot its gas is at full thrust now, against the most it can stand, " + h.Need.ToString("0") + " kW. A gentler burn is hotter; pushing forward, sideways and turning at once is less hot." + (h.Own > 0.0 ? Room : ""), () => Warmth(co)),
            };
            rows.Add(Peroxide.Row("Last burn", "How hot its gas was the last time the jets fired" + (h.Own > 0.0 ? ", and what its own heater drew. Between burns it draws nothing." : "."), () =>
            {
                State s = States.GetOrCreateValue(co);
                return s.Kw < 0.0 ? "none yet" : Warm(s.Got) + (h.Own > 0.0 ? ", " + Kilowatts(s.Kw) : "");
            }));
            return rows;
        }

        private static string Kilowatts(double kw) { return kw.ToString(kw < 10.0 ? "0.0" : "#,0") + " kW"; }
        private static string Warm(double share) { return share > 1.0 - 1e-6 ? "full" : share > 1e-6 ? ElectrojetModel.Percent(share) + " of full" : "cold"; }

        private static string Warmth(CondOwner co)
        {
            ElectrojetModel.Head h = Of(co);
            GasStream.Reading r = GasStream.Read(co.ship);
            int i = r == null ? -1 : r.Parts.IndexOf(co);
            if (i < 0 || co.HasCond("IsOff")) return "off";
            bool flown = Flown(co.ship);
            double share = flown && h == ElectrojetModel.Chimera ? 1.0 : JetStream.Heat(r.Stream.Full().Factors[i]) / h.Limit;
            if (share > 1.0 - 1e-6) return Warm(share);
            string why = flown ? "a computer pilot has the ship" : h.Own > 0.0 ? States.GetOrCreateValue(co).Hot ? null : "not enough power" : Working(co.ship).Count == 0 ? r.Stream.Peroxide > 0.0 ? "too little hot gas" : "nothing aboard makes hot gas" : Hot(co.ship).Count == 0 ? "not enough power for the heaters" : Idle(co.ship) > 0 ? Off(co.ship) : "too few heaters";
            return Warm(share) + (why == null ? "" : ": " + why);
        }

        /// <summary>How many of the ship's heaters are broken, off or without power.</summary>
        private static int Idle(Ship ship) { return Fitted(ship).Count - Hot(ship).Count; }
        private static string Off(Ship ship) { int n = Idle(ship); return n + (n == 1 ? " heater off" : " heaters off"); }

        /// <summary>
        /// Of the heat that the jets that take hot gas can stand, what they have at full thrust on one axis, wherever it comes
        /// from; and how many heaters are not hot, or, with none, what those jets had at their last burn: "jet heat 75%, 1
        /// heater off", "jet heat 75% (last 40%)". There is no room for both. Null with no such jet.
        /// </summary>
        internal static string Told(Ship ship)
        {
            GasStream.Reading r = GasStream.Read(ship);
            if (r == null || !(r.Stream.Taking > 0.0)) return null;
            string told = "jet heat " + ElectrojetModel.Percent(r.Stream.Share(r.Stream.Full()));
            if (Idle(ship) > 0) return told + ", " + Off(ship);
            double got = 0.0, most = 0.0;
            foreach (CondOwner j in r.Parts)
            {
                if (!Is(j) || !Of(j).Takes) continue;
                State s = States.GetOrCreateValue(j);
                if (s.Kw < 0.0) return told;                    // not burnt since it was fitted or loaded
                got += s.Got * Of(j).Need; most += Of(j).Need;
            }
            return told + " (last " + ElectrojetModel.Percent(got / most) + ")";
        }

        internal static IEnumerable<AdAspera.Radiators.Row> HeaterRows(CondOwner co)
        {
            Func<double> need = () => { double sum = 0.0; GasStream.Reading r = GasStream.Read(co.ship); if (r != null) foreach (CondOwner j in r.Parts) if (Is(j) && Of(j).Takes) sum += Of(j).Need; return sum; };
            return new[]
            {
                Peroxide.Row("Heater", "Whether it has power to heat gas now." + Room, () =>
                {
                    if (co.HasCond("IsDamaged")) return "broken";
                    if (co.HasCond("IsOff")) return "off";
                    if (!(need() > 0.0)) return "cold: no jet aboard takes hot gas";
                    if (Flown(co.ship)) return "cold: a computer pilot has the ship";
                    return States.GetOrCreateValue(co).Hot ? "hot" : "cold: not enough power";
                }),
                Peroxide.Row("Ship's heaters", "What all the gas heaters aboard that are on can give, against what the jets that take hot gas can stand at full thrust. Those jets' own heaters and peroxide give part of it.", () => Capacity(Working(co.ship)).ToString("#,0") + " kW for jets of " + need().ToString("#,0") + " kW"),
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
