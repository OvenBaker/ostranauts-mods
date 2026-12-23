using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Ostranauts.ShipGUIs.Utilities;

namespace Torchship
{
    /// <summary>
    /// The electrojets' heaters at work, the stock Chimera's with them. To the ship they are gas jets among the others, and
    /// PeroxideJets keeps the ship's sums; here is whether each one is hot, and what that costs.
    ///
    /// A heater is paid for by the kilogram of gas it heats, from what the head's own power sockets are joined to, by the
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
        internal static bool Is(CondOwner co) { return Of(co) != null; }

        /// <summary>A computer pilot's ship. The game never takes that mark off again, so one the player owns or stands in is the player's.</summary>
        private static bool Flown(Ship ship)
        {
            if (!ship.IsAIShip || CrewSim.coPlayer != null && CrewSim.coPlayer.OwnsShip(ship.strRegID)) return false;
            CondOwner crew = CrewSim.GetSelectedCrew();
            return crew == null || crew.ship != ship;
        }

        internal static double Heated(CondOwner co) { return Of(co).Hot; }

        /// <summary>A head's exhaust factor as things are now.</summary>
        internal static double Factor(CondOwner co)
        {
            ElectrojetModel.Head h = Of(co);
            bool hot = Cold == 0 && (Flown(co.ship) ? h == ElectrojetModel.Chimera : States.GetOrCreateValue(co).Hot);
            return hot ? h.Hot : 1.0;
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

        /// <summary>Once a second: which heaters of the ship's have power for a burn now. A cold one comes on only with enough for five seconds of them all.</summary>
        internal static void Look(Ship ship, List<CondOwner> jets)
        {
            double power = 0.0;
            foreach (CondOwner co in jets) if (co != null && Is(co)) power += Of(co).Power;
            if (!(power > 0.0) || Flown(ship)) return;
            foreach (CondOwner co in jets)
            {
                if (co == null || !Is(co)) continue;
                State s = States.GetOrCreateValue(co);
                s.Hot = ElectrojetModel.On(s.Hot, Supply(co, Sources(co)), power);
            }
        }

        /// <summary>
        /// Pays for the heat in this much gas, each head by its share of the strength. A head that cannot is cold from
        /// here on. meant: the heads to pay for, or null for those that are hot. The answer is the exhaust factor lost, summed over the heads that could not.
        /// </summary>
        internal static double Pay(Ship ship, List<CondOwner> heads, double kg, double strength, double seconds, ICollection<CondOwner> meant)
        {
            if (!(kg > 0.0) || !(strength > 0.0) || Flown(ship)) return 0.0;
            double lost = 0.0;
            foreach (CondOwner co in heads)
            {
                State s = States.GetOrCreateValue(co);
                s.Kw = 0.0;
                if (meant == null ? !s.Hot : !meant.Contains(co)) continue;
                ElectrojetModel.Head h = Of(co);
                double kWh = h.Energy(kg * h.Strength / strength);
                List<CondOwner> sources = Sources(co);
                if (Supply(co, sources) >= kWh) { Take(co, sources, kWh); s.Kw = kWh * 3600.0 / seconds; }
                else { s.Hot = false; lost += h.Hot - 1.0; }
            }
            return lost;
        }

        // ---------------------------------------------------------------- a plotted course

        private sealed class Plan { internal List<CondOwner> Hot; internal double At; }         // the heads that were hot when it was plotted; when the game last moved the ship along it
        private static readonly ConditionalWeakTable<NavData, Plan> Plans = new ConditionalWeakTable<NavData, Plan>();
        private static NavData course;
        /// <summary>How long the step along the course is, s.</summary>
        internal static double Step;

        /// <summary>Whether the game is moving this ship along its course.</summary>
        internal static bool Coursing(Ship ship) { return course != null && ship.objSS != null && ship.objSS.NavData == course; }

        /// <summary>The heads the course counts on being hot. One read from a save does not say: all of them, so that a course is never cheaper for it.</summary>
        internal static ICollection<CondOwner> Meant(List<CondOwner> heads) { return Plans.GetOrCreateValue(course).Hot ?? heads; }

        [HarmonyPatch(typeof(NavData), MethodType.Constructor, typeof(Ship))]
        internal static class PlotPatch
        {
            private static void Postfix(NavData __instance, Ship ship)
            {
                try
                {
                    List<CondOwner> heads = PeroxideJets.Heads(ship);
                    if (heads != null) Plans.GetOrCreateValue(__instance).Hot = heads.FindAll(c => States.GetOrCreateValue(c).Hot);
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

        internal static IEnumerable<AdAspera.Radiators.Row> Rows(CondOwner co)
        {
            ElectrojetModel.Head h = Of(co);
            return new[]
            {
                Peroxide.Row("Heater", "Whether it would fire hot now. It needs " + h.Power.ToString("0") + " kW at full thrust, and more with a turn or a sideways push at the same time. The heaters leave a battery's last tenth alone, and come back on once there is power for five seconds of them all.", () =>
                {
                    if (co.HasCond("IsOff")) return "off";
                    if (Factor(co) > 1.0) return "hot";
                    return Flown(co.ship) ? "cold: a computer pilot has the ship" : "cold: not enough power";
                }),
                Peroxide.Row("Last burn", "What its heater drew the last time it fired. Between burns it draws nothing.", () => { double kw = States.GetOrCreateValue(co).Kw; return kw < 0.0 ? "none yet" : kw.ToString(kw < 10.0 ? "0.0" : "#,0") + " kW"; }),
            };
        }

        private static void Failed(Exception e) { Report.Once("The electrojets failed", e); }
    }
}
