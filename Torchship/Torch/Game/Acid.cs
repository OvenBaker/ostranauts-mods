using System;
using System.Collections.Generic;
using AdAspera;
using HarmonyLib;
using Ostranauts.Ships.Commands;
using Ostranauts.ShipGUIs.Utilities;
using Ostranauts.UI.MegaToolTip.DataModules;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// Sulphuric acid in the jet gas wears the jets. The game takes a ship's jet gas in one routine (Ship.RemoveGasMass),
    /// for a burn and for much else: a fuel transfer, theft, bringing a ship's tanks in line with its record, debugging. So a
    /// burn is known by who asks: an order to the jets (Ship.Maneuver: by hand, autopilot, docking, station keeping, computer
    /// pilots), a step along a plotted course (NavData.TimeAdvance), or a computer pilot's trip paid for as it goes
    /// (FlyTo.ApplyTripFuel). While one of those runs, the acid in what leaves each vessel is counted; when it is done, that
    /// goes onto the jets as the game's own damage, which breaks them, shows and is mended as ever. A ship held only as a record
    /// has no vessels to count. The sums are in AcidModel.
    /// </summary>
    internal static class Acid
    {
        private const string Mol = "StatGasMol", Mine = Mol + AcidModel.Gas;
        /// <summary>In the save's own list of what has been done to it: the player has had the first warning.</summary>
        private const string Told = TorchSwitch.Key + "=acid told";

        private struct Burn
        {
            internal bool Mine;                 // set by the routine that began it
            internal Ship Ship;
            internal double Kg, All;            // of acid, and of gas with acid in it
            internal List<CondOwner> Jets;      // which jets had the gas and how much of it each, where GasStream knows better than by strength
            internal double[] Gas;
        }
        private static Burn now;                // Ship null: nothing is burning

        internal static bool On { get { return Plugin.AcidWear == null || Plugin.AcidWear.Value; } }

        // ---------------------------------------------------------------- counting

        private static void Begin(Ship ship, out Burn outer)
        {
            outer = now;
            outer.Mine = true;
            now = new Burn { Ship = On ? ship : null };
        }

        private static void End(Burn outer)
        {
            if (!outer.Mine) return;
            Burn done = now;
            now = outer;
            if (!(done.Kg > 0.0)) return;
            try { Wear(done); } catch (Exception e) { Report.Once("Acid could not wear the jets", e); }
        }

        /// <summary>From GasStream, for a ship with hot gas: which jets had the ordinary gas of this burn. Asked for only when there was acid in it.</summary>
        internal static void By(List<CondOwner> jets, Func<double[]> gas)
        {
            if (now.Ship == null || !(now.Kg > 0.0)) return;
            now.Jets = jets;
            now.Gas = gas();
        }

        [HarmonyPatch(typeof(GasContainer), "RemoveGasMass")]
        internal static class DrawnPatch
        {
            private static void Prefix(GasContainer __instance, out double __state)
            {
                __state = 0.0;
                if (now.Ship != null) __state = Share(__instance);
            }
            private static void Postfix(double __result, double __state)
            {
                if (!(__state > 0.0) || now.Ship == null) return;
                now.Kg += __result * __state;
                now.All += __result;
            }
        }

        /// <summary>How much of what is in a vessel is acid, by weight. For one with none this is two look-ups.</summary>
        private static double Share(GasContainer gas)
        {
            if (gas == null || gas.mapGasMols1 == null) return 0.0;
            double n, more = 0.0;
            gas.mapGasMols1.TryGetValue(Mine, out n);
            if (gas.mapDGasMols != null) gas.mapDGasMols.TryGetValue(Mine, out more);       // on its way in or out: the game settles that before it takes any
            return n + more > 0.0 ? AcidModel.Share(gas.mapGasMols1, gas.mapDGasMols, Mol.Length) : 0.0;
        }

        [HarmonyPatch(typeof(Ship), "Maneuver")]
        internal static class ManeuverPatch
        {
            private static void Prefix(Ship __instance, out Burn __state) { Begin(__instance, out __state); }
            private static Exception Finalizer(Burn __state, Exception __exception) { End(__state); return __exception; }
        }

        [HarmonyPatch(typeof(NavData), "TimeAdvance")]
        internal static class CoursePatch
        {
            private static void Prefix(Ship ____shipUs, out Burn __state) { Begin(____shipUs, out __state); }
            private static Exception Finalizer(Burn __state, Exception __exception) { End(__state); return __exception; }
        }

        [HarmonyPatch(typeof(FlyTo), "ApplyTripFuel")]
        internal static class TripPatch
        {
            private static void Prefix(FlyTo __instance, out Burn __state) { Begin(__instance.ShipUs, out __state); }
            private static Exception Finalizer(Burn __state, Exception __exception) { End(__state); return __exception; }
        }

        // ---------------------------------------------------------------- wearing

        private static void Wear(Burn b)
        {
            List<CondOwner> jets = b.Jets ?? GasStream.Thrusters(b.Ship);
            if (jets == null) return;
            double sum = 0.0;
            double[] gas = b.Gas;
            if (gas != null) foreach (double g in gas) sum += g;
            if (!(sum > 0.0))
            {
                gas = new double[jets.Count];
                for (int i = 0; i < gas.Length; i++) sum += gas[i] = jets[i] == null ? 0.0 : GasStream.Figure(jets[i], "StatThrustStrength");
                if (!(sum > 0.0)) return;
            }
            List<CondOwner> half = null, broken = null;
            for (int i = 0; i < gas.Length; i++)
            {
                CondOwner jet = jets[i];
                if (jet == null || !(gas[i] > 0.0)) continue;
                double life = jet.GetCondAmount("StatDamageMax"), had = jet.GetCondAmount("StatDamage"), more = life * AcidModel.Wear(b.Kg * gas[i] / sum, GasStream.Figure(jet, "StatThrustStrength"));
                if (!(life > 0.0) || had >= life || !(more > 0.0)) continue;            // at its end, it waits for the game to break it
                // No further than its end, or what is over would go on to the broken jet, which the next break destroys.
                bool ends = had + more >= life;
                jet.AddCondAmount("StatDamage", ends ? life * (1.0 + 1e-9) - had : more);
                if (ends) (broken ?? (broken = new List<CondOwner>())).Add(jet);
                else if (had < life / 2 && had + more >= life / 2) (half ?? (half = new List<CondOwner>())).Add(jet);
            }
            Tell(b, half, broken);
        }

        /// <summary>A ship the player owns, or flies: the crew member they are playing is aboard and no computer pilot has it.</summary>
        private static bool Players(Ship ship)
        {
            if (CrewSim.coPlayer != null && CrewSim.coPlayer.OwnsShip(ship.strRegID)) return true;
            CondOwner crew = ship.IsAIShip ? null : CrewSim.GetSelectedCrew();
            return crew != null && crew.ship == ship;
        }

        private static void Tell(Burn b, List<CondOwner> half, List<CondOwner> broken)
        {
            List<string> save = CrewSim.aPatchesApplied;
            bool first = save != null && !save.Contains(Told) && !AcidModel.Clean(b.Kg / b.All);
            if (!first && half == null && broken == null || !Players(b.Ship)) return;
            CondOwner reader = CrewSim.GetSelectedCrew() ?? CrewSim.coPlayer;
            if (reader == null) return;
            if (first) { save.Add(Told); reader.LogMessage(AcidModel.First, "Bad", reader.strID); }
            if (half != null) reader.LogMessage(AcidModel.Half(half[0].FriendlyName, half.Count), "Bad", reader.strID);
            if (broken != null) reader.LogMessage(AcidModel.Broken(broken[0].FriendlyName, broken.Count), "Bad", reader.strID);
        }

        // ---------------------------------------------------------------- seeing it

        private static CondTrigger feeds;

        /// <summary>How much of the gas a thruster intake draws from is acid, by weight, over all the vessels on it.</summary>
        private static double Fed(CondOwner intake)
        {
            if (intake.ship == null || intake.mapPoints == null) return 0.0;
            if (feeds == null) feeds = DataHandler.GetCondTrigger("TIsRCSValidInput");
            double acid = 0.0, all = 0.0;
            List<CondOwner> found = new List<CondOwner>();
            Fittings.Push(Fittings.Drawing);
            try { foreach (KeyValuePair<string, Vector2> p in intake.mapPoints) if (p.Key.IndexOf("GasInput", StringComparison.Ordinal) >= 0) intake.ship.GetCOsAtWorldCoords1(intake.GetPos(p.Key), feeds, true, false, found); }
            finally { Fittings.Pop(); }
            HashSet<CondOwner> seen = new HashSet<CondOwner>();
            foreach (CondOwner c in found)
            {
                GasContainer gas = c != null && seen.Add(c) ? c.GasContainer : null;
                if (gas == null) continue;
                double kg = gas.Mass;
                all += kg;
                acid += kg * Share(gas);
            }
            return all > 0.0 ? acid / all : 0.0;
        }

        private const string IntakeHelp = "Sulphuric acid in the gas this intake draws, by weight. Burning it wears every gas jet that fires on it: 25 kg of acid is the whole life of an S-Lift. A gas extractor sends it out by its waste ring: lead that to a vessel or overboard, not into the cabin.";

        /// <summary>These rows, and for a fitted thruster intake whose gas holds acid one more that says so.</summary>
        internal static IEnumerable<Radiators.Row> With(CondOwner co, IEnumerable<Radiators.Row> rows)
        {
            if (co == null || !co.HasCond("IsRCSReg") || !co.HasCond("IsInstalled") || AcidModel.Clean(Fed(co))) return rows;
            List<Radiators.Row> all = rows == null ? new List<Radiators.Row>() : new List<Radiators.Row>(rows);
            all.Add(Peroxide.Row("Acid", IntakeHelp, () => AcidModel.Inside(Fed(co), On)));
            return all;
        }

        /// <summary>The game's own line for the acid in a vessel, its kilograms and pressure: with its share of the gas by weight.</summary>
        [HarmonyPatch(typeof(GasModule), "UpdateGasString")]
        internal static class VesselPatch
        {
            private static void Postfix(string cond2, CondOwner ____co, ref string __result)
            {
                if (cond2 != Mine || ____co == null || ____co.HasCond("IsRoom")) return;
                try
                {
                    double share = Share(____co.GasContainer);
                    if (!AcidModel.Clean(share)) __result = AcidModel.Percent(share) + " |  " + __result;
                }
                catch (Exception e) { Report.Once("The share of acid in a vessel could not be shown", e); }
            }
        }
    }
}
