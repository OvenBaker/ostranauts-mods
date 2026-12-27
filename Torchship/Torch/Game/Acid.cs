using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AdAspera;
using HarmonyLib;
using Ostranauts.Ships.Commands;
using Ostranauts.ShipGUIs.Utilities;
using Ostranauts.UI.MegaToolTip.DataModules;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// Sulphuric acid in the jet gas wears the jets, and the gas heaters it passes. The game takes a ship's jet gas in one
    /// routine (Ship.RemoveGasMass), for a burn and for much else: a fuel transfer, theft, bringing a ship's tanks in line with its
    /// record, debugging. So a burn is known by who asks: an order to the jets (Ship.Maneuver: by hand, autopilot, docking, station
    /// keeping, computer pilots), a step along a plotted course (NavData.TimeAdvance), or a computer pilot's trip paid for as it goes
    /// (FlyTo.ApplyTripFuel). Asked by one of those, the acid in what leaves each vessel is counted, and when the gas is drawn it
    /// goes onto the parts as the game's own damage, which breaks them, shows and is mended as ever. A ship held only as a record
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
            internal AcidModel.Flown How;
            internal int Depth;                 // of RemoveGasMass, which GasStream answers by asking it again
            internal double Kg, All;            // of acid, and of gas with acid in it
            internal Drawn By;                  // null: by strength, and cold
        }
        /// <summary>How the gas of a burn went, from GasStream.</summary>
        internal sealed class Drawn
        {
            internal List<CondOwner> Jets, Heaters = new List<CondOwner>();     // Heaters: those that heated it
            internal double[] Gas;              // for each jet, the ordinary gas it had, kg
            internal bool[] Heating, Hot;       // for each jet: its own heater was working; its gas came through the ship's
            internal double Need;               // kW the ship's heaters put in
        }
        private static Burn now;                // Ship null: nothing is burning

        private sealed class State { internal double Half = double.NegativeInfinity; }        // when the player was last told of a part at half its life
        private static readonly ConditionalWeakTable<Ship, State> States = new ConditionalWeakTable<Ship, State>();

        // ---------------------------------------------------------------- counting

        private static void Begin(Ship ship, AcidModel.Flown how, out Burn outer)
        {
            outer = now;
            outer.Mine = true;
            now = new Burn { Ship = ship, How = how };
        }
        private static void End(Burn outer) { if (outer.Mine) now = outer; }

        /// <summary>Acid has been drawn for a burn that is running.</summary>
        internal static bool Sour { get { return now.Ship != null && now.Kg > 0.0; } }
        internal static void By(Drawn how) { now.By = how; }

        /// <summary>The gas of a burn, all of it: when it has been drawn the acid in it does its work.</summary>
        [HarmonyPatch(typeof(Ship), "RemoveGasMass")]
        internal static class WearPatch
        {
            [HarmonyPriority(Priority.First)]           // before GasStream answers in its stead
            private static void Prefix(Ship __instance) { if (now.Ship == __instance && now.Ship != null) now.Depth++; }
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Ship __instance, ref float __result)
            {
                if (now.Ship == null || now.Ship != __instance || --now.Depth > 0 || !(now.Kg > 0.0)) return;
                Burn done = now;
                now.Kg = now.All = 0.0; now.By = null;
                // The game ends a plotted course of the player's when it gets no gas, as it does when a jet is gone: the gas for this step is spent.
                try { if (Wear(done)) __result = 0f; } catch (Exception e) { Report.Once("Acid could not wear the jets", e); }
            }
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
            private static void Prefix(Ship __instance, out Burn __state) { Begin(__instance, AcidModel.Flown.Order, out __state); }
            private static Exception Finalizer(Burn __state, Exception __exception) { End(__state); return __exception; }
        }

        [HarmonyPatch(typeof(NavData), "TimeAdvance")]
        internal static class CoursePatch
        {
            private static void Prefix(Ship ____shipUs, out Burn __state) { Begin(____shipUs, ____shipUs != null && !____shipUs.IsAIShip ? AcidModel.Flown.Course : AcidModel.Flown.Trip, out __state); }
            private static Exception Finalizer(Burn __state, Exception __exception) { End(__state); return __exception; }
        }

        [HarmonyPatch(typeof(FlyTo), "ApplyTripFuel")]
        internal static class TripPatch
        {
            private static void Prefix(FlyTo __instance, out Burn __state) { Begin(__instance.ShipUs, AcidModel.Flown.Trip, out __state); }
            private static Exception Finalizer(Burn __state, Exception __exception) { End(__state); return __exception; }
        }

        // ---------------------------------------------------------------- wearing

        private static double Life(CondOwner co) { double most = co.GetCondAmount("StatDamageMax"); return most > 0.0 ? Math.Max(0.0, 1.0 - co.GetCondAmount("StatDamage") / most) : 1.0; }

        /// <summary>Wears the parts. Answers whether a plotted course ends with it.</summary>
        private static bool Wear(Burn b)
        {
            Drawn d = b.By ?? new Drawn { Jets = GasStream.Thrusters(b.Ship) };
            if (d.Jets == null) return false;
            List<CondOwner> cos = new List<CondOwner>();
            List<AcidModel.Part> jets = new List<AcidModel.Part>(), heaters = new List<AcidModel.Part>();
            for (int i = 0; i < d.Jets.Count; i++)
            {
                CondOwner jet = d.Jets[i];
                if (jet == null) continue;
                double strong = GasStream.Figure(jet, "StatThrustStrength");
                cos.Add(jet);
                jets.Add(new AcidModel.Part { Takes = d.Gas == null ? strong : d.Gas[i], PerKg = PerKg(jet, strong, d.Heating != null && d.Heating[i]), Left = Life(jet), Hot = d.Hot != null && d.Hot[i] });
            }
            foreach (CondOwner h in d.Heaters)
            {
                double kw = Electrojets.Heater(h).Kw;
                cos.Add(h);
                heaters.Add(new AcidModel.Part { Takes = kw, PerKg = PerKg(h, AcidModel.Brings(kw), true), Left = Life(h) });
            }
            bool over = AcidModel.Burn(b.Kg, jets, heaters, d.Need, b.How);
            List<CondOwner> half = new List<CondOwner>(), broken = new List<CondOwner>();
            for (int i = 0; i < cos.Count; i++)
            {
                AcidModel.Part p = i < jets.Count ? jets[i] : heaters[i - jets.Count];
                if (!(p.Used > 0.0)) continue;
                double life = cos[i].GetCondAmount("StatDamageMax"), had = cos[i].GetCondAmount("StatDamage");
                // No further than its end, or what is over would go on to the broken part, which the next break destroys.
                cos[i].AddCondAmount("StatDamage", p.Broke ? life * (1.0 + 1e-9) - had : life * p.Used);
                if (p.Broke) broken.Add(cos[i]);
                else if (p.Left <= 0.5 && p.Left + p.Used > 0.5) half.Add(cos[i]);
            }
            Tell(b, half, broken);
            return over;
        }
        /// <summary>None for a part the game gives no end.</summary>
        private static double PerKg(CondOwner co, double strong, bool heated) { return co.GetCondAmount("StatDamageMax") > 0.0 ? AcidModel.PerKg(strong, heated, AcidModel.Luck(co.strID)) : 0.0; }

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
            if (!first && half.Count == 0 && broken.Count == 0 || !Players(b.Ship)) return;
            CondOwner reader = CrewSim.GetSelectedCrew() ?? CrewSim.coPlayer;
            if (reader == null) return;
            Action<string> say = text => reader.LogMessage(text, "Bad", reader.strID);
            if (first) { save.Add(Told); say(AcidModel.First); }
            State s = States.GetOrCreateValue(b.Ship);
            if (half.Count > 0 && !(Math.Abs(StarSystem.fEpoch - s.Half) < AcidModel.HalfEvery))
            {
                int heaters = half.FindAll(Electrojets.IsHeater).Count;
                s.Half = StarSystem.fEpoch;
                say(AcidModel.Half(half[0].FriendlyName, half.Count - heaters, heaters));
            }
            foreach (bool heater in new[] { false, true })
            {
                List<CondOwner> gone = broken.FindAll(c => Electrojets.IsHeater(c) == heater);
                if (gone.Count == 0) continue;
                List<CondOwner> fitted = heater ? Electrojets.Fitted(b.Ship) : Jets(b.Ship);
                say(AcidModel.Broken(gone[0].FriendlyName, gone.Count, fitted.FindAll(c => !c.HasCond("IsDamaged") && Life(c) > 0.0).Count, fitted.Count, heater));
            }
        }

        /// <summary>Every gas jet fitted, broken and switched off ones too. The game keeps no list of those; this is asked for only when one breaks.</summary>
        private static List<CondOwner> Jets(Ship ship)
        {
            HashSet<CondOwner> all = new HashSet<CondOwner>(GasStream.Thrusters(ship));
            all.UnionWith(ship.GetCOs(DataHandler.GetCondTrigger("TIsRCSClusterInstalled"), false, false, true));
            all.RemoveWhere(c => c == null || c.bDestroyed);
            return new List<CondOwner>(all);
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

        private const string IntakeHelp = "Sulphuric acid in the gas this intake draws, by weight. Burning it wears out every gas jet that fires on it, and the gas heaters it passes: about 650 g of acid is the life of an S-Lift, and half that where the gas is heated. A gas extractor sends it out by its waste ring: lead that to a vessel or overboard, not into the cabin.";

        /// <summary>These rows, and for a fitted thruster intake whose gas holds acid one more that says so.</summary>
        internal static IEnumerable<Radiators.Row> With(CondOwner co, IEnumerable<Radiators.Row> rows)
        {
            if (co == null || !co.HasCond("IsRCSReg") || !co.HasCond("IsInstalled") || AcidModel.Clean(Fed(co))) return rows;
            List<Radiators.Row> all = rows == null ? new List<Radiators.Row>() : new List<Radiators.Row>(rows);
            all.Add(Peroxide.Row("Acid", IntakeHelp, () => AcidModel.Inside(Fed(co))));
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
