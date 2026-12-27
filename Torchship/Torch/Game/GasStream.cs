using System;
using System.Collections.Generic;
using HarmonyLib;
using Ostranauts.Ships.Commands;
using Ostranauts.ShipGUIs.NavStation;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The sums of a ship with an electrojet, the stock Chimera too, kept at what its jets can do now. The game keeps one
    /// strength, one mean exhaust factor and one amount of propellant for a ship, and everything that flies it reads those (the
    /// autopilots, Ad Aspera and Flight Plan too). Here they are made from its jets, its heaters and its peroxide intakes
    /// (JetStream), and a burn is drawn from its tanks: gas by the game's own routine, which finds nothing at a peroxide
    /// intake, and peroxide here. What the heat costs, and which heater has power, is in Electrojets.
    ///
    /// Peroxide counts as propellant when a jet that takes hot gas is aboard. A ship held only as a record is its jets cold and
    /// the kilograms of both, by the game's own sums.
    ///
    /// A ship with none of these jets is never touched, whatever intakes it has.
    /// </summary>
    internal static class GasStream
    {
        private static readonly HashSet<Ship> Ours = new HashSet<Ship>();       // ships with an electrojet
        private static readonly HashSet<Ship> Changed = new HashSet<Ship>();    // whose jets, intakes or heaters have changed this frame
        private static readonly HashSet<CondOwner> Drawn = new HashSet<CondOwner>();        // peroxide intakes that have fed a burn since the game last ran their power
        private static readonly AccessTools.FieldRef<Ship, List<CondOwner>> thrusters = AccessTools.FieldRefAccess<Ship, List<CondOwner>>("aRCSThrusters");
        private static readonly AccessTools.FieldRef<Ship, float> strength = AccessTools.FieldRefAccess<Ship, float>("fRCSCount"), exhaust = AccessTools.FieldRefAccess<Ship, float>("fRCSExhaustV");

        private static int gasOnly;             // above 0: the game's own answers are wanted, about gas alone
        private static Ship flying;             // the ship whose Maneuver is running, and what it has to burn
        private static Reading now;
        private static double step;             // and for how long, s

        /// <summary>The jets the game counts: fitted, whole and switched on.</summary>
        internal static List<CondOwner> Thrusters(Ship ship) { return thrusters(ship); }

        private static bool Has(Ship ship) { return Ours.Count > 0 && ship != null && Ours.Contains(ship) && ship.LoadState > Ship.Loaded.Shallow; }

        /// <summary>A ship's jets as the game lists them, and the stream they burn from.</summary>
        internal sealed class Reading
        {
            internal List<CondOwner> Parts;
            internal JetStream Stream;
            internal readonly List<KeyValuePair<CondOwner, CondOwner>> Feeds = new List<KeyValuePair<CondOwner, CondOwner>>();      // each peroxide intake with something in its tank, and the tank
        }

        // ---------------------------------------------------------------- what there is

        /// <summary>The ship as it is now, or null for one not kept here. most: with full tanks. gas: the game's own figure for the gas, if it is known. all: with every heater that is on as if it had its power.</summary>
        internal static Reading Read(Ship ship, bool most = false, double gas = double.NaN, bool all = false)
        {
            if (!Has(ship)) return null;
            Reading r = new Reading { Parts = thrusters(ship).FindAll(j => j != null) };
            r.Stream = Electrojets.Stream(ship, r.Parts, all);
            if (double.IsNaN(gas))
            {
                gasOnly++;
                try { gas = most ? ship.GetRCSMax() : ship.GetRCSRemain(); }
                finally { gasOnly--; }
            }
            r.Stream.Gas = gas;
            HashSet<CondOwner> tanks = new HashSet<CondOwner>();
            foreach (CondOwner intake in ship.aRCSDistros ?? new List<CondOwner>())
            {
                if (intake == null || !intake.HasCond(PeroxideParts.IntakeMark)) continue;
                CondOwner tank = Peroxide.Tank(intake);
                double kg = tank == null || tank.HasCond("IsDamaged") ? 0.0 : most ? PeroxideModel.TankFull : tank.GetCondAmount(PeroxideParts.Fuel);
                if (!(kg > 0.0)) continue;
                r.Feeds.Add(new KeyValuePair<CondOwner, CondOwner>(intake, tank));
                r.Stream.Flow += PeroxideModel.IntakeStrength * JetStream.Rate;
                if (tanks.Add(tank)) r.Stream.Peroxide += kg;
            }
            return r;
        }

        /// <summary>Reads the ship and gives the game its strength and mean exhaust factor. The game divides the second by its own count of jets.</summary>
        private static Reading Refresh(Ship ship)
        {
            Reading r = Read(ship);
            strength(ship) = (float)r.Stream.Strength;
            exhaust(ship) = (float)(r.Stream.Exhaust * r.Parts.Count);
            return r;
        }

        /// <summary>Every frame: ships whose parts have changed. each: once a second, every ship kept here, for a tank filled or run down by something else.</summary>
        internal static void Tick(bool each)
        {
            if (each) { Ours.RemoveWhere(s => s == null || s.bDestroyed); Drawn.RemoveWhere(c => c == null || c.bDestroyed); Changed.UnionWith(Ours); }
            if (Changed.Count == 0) return;
            foreach (Ship ship in Changed) if (Has(ship)) { Electrojets.Look(ship, thrusters(ship)); Refresh(ship); }
            Changed.Clear();
        }

        /// <summary>A jet, an intake or a heater has come or gone, and the game has changed its sums by it: they are made afresh. What can fire is worked out when the ship is whole, a frame later at most.</summary>
        private static void Changes(Ship ship, CondOwner co)
        {
            if (PeroxideParts.Made == 0 || co == null) return;
            if (Electrojets.IsHeater(co) && Ours.Contains(ship)) Changed.Add(ship);
            if (!Electrojets.Is(co) && (!Ours.Contains(ship) || !co.HasCond("IsRCSCluster") && !co.HasCond("IsRCSReg"))) return;
            List<CondOwner> jets = thrusters(ship);
            if (jets == null) return;
            if (jets.Exists(j => j != null && Electrojets.Is(j))) { Ours.Add(ship); Changed.Add(ship); }
            else if (!Ours.Remove(ship)) return;
            double strong = 0.0, sum = 0.0;                     // summed over what the jets' own conditions say, as the game has it
            foreach (CondOwner jet in jets) if (jet != null) { strong += Figure(jet, "StatThrustStrength"); sum += Figure(jet, "StatThrustExhaustV"); }
            strength(ship) = (float)strong;
            exhaust(ship) = (float)sum;
        }

        /// <summary>As the game counts a jet, 1 for a figure it does not have.</summary>
        internal static double Figure(CondOwner jet, string stat) { return jet.HasCond(stat) ? jet.GetCondAmount(stat) : 1.0; }

        // ---------------------------------------------------------------- burning

        /// <summary>
        /// This many kilograms for the ship's jets, or as much as there is. The answer is the kilograms; but to a burn it is
        /// what they gave at the mean exhaust factor the game is about to multiply it by, which is not theirs if a tank or the power gave out.
        /// </summary>
        private static double Draw(Ship ship, double kg)
        {
            bool burn = flying == ship && now != null, course = !burn && Electrojets.Coursing(ship);
            Reading r = burn ? now : Read(ship, all: course);
            JetStream s = r.Stream;
            double mean = burn ? s.Exhaust : 0.0, seconds = burn ? step : Electrojets.Step;
            double[] meant = course ? Electrojets.Meant(r) : null;
            Func<JetStream.Fired> fire = () => burn || course ? s.Burn(kg) : s.Spend(kg);
            JetStream.Fired f = fire();
            double gas = Gas(ship, f.Gas);
            if (gas < f.Gas * 0.9999) { s.Gas = gas; f = fire(); }          // the tanks had less than they showed
            double peroxide = f.Peroxide;
            foreach (double each in new[] { f.Peroxide / Math.Max(1, r.Feeds.Count), double.MaxValue })      // from each intake alike, and what one could not give from the others
                foreach (KeyValuePair<CondOwner, CondOwner> feed in r.Feeds)
                {
                    double some = Math.Min(Math.Min(peroxide, each), feed.Value.GetCondAmount(PeroxideParts.Fuel));
                    if (!(some > 0.0)) continue;
                    feed.Value.AddCondAmount(PeroxideParts.Fuel, -some);
                    peroxide -= some;
                    Drawn.Add(feed.Key);
                }
            TorchDrive.FuelChanged(ship, peroxide - f.Peroxide);
            if (!burn && !course) { if (Acid.Sour) Acid.By(Electrojets.Drew(ship, s, r.Parts, f, false)); return f.Kg; }
            f = Electrojets.Pay(ship, s, r.Parts, f, kg, seconds, course);
            if (Acid.Sour) Acid.By(Electrojets.Drew(ship, s, r.Parts, f, true));
            if (burn) return mean > 0.0 ? f.Push / mean : 0.0;
            // A course counted on its heat. For what it did not get the gas goes that a cooler jet would have needed, and it is told that there is none, which ends it with the game's own alarm.
            double want = s.Mean(f, meant), got = s.Mean(f, f.Factors);
            if (!(want - got > 1e-4)) return f.Kg;              // rounding is no shortage
            Gas(ship, f.Kg * (want - got) / got);
            Refresh(ship);
            return 0.0;
        }

        /// <summary>Gas by the game's own routine.</summary>
        private static double Gas(Ship ship, double kg)
        {
            if (!(kg > 0.0)) return 0.0;
            gasOnly++;
            try { return ship.RemoveGasMass((float)kg); }
            finally { gasOnly--; }
        }

        // ---------------------------------------------------------------- the info panel

        /// <summary>Why this intake feeds nothing, or null.</summary>
        private static string Fault(CondOwner intake)
        {
            CondOwner tank = Peroxide.Tank(intake);
            if (intake.HasCond("IsOff")) return intake.HasCond(CoolantParts.OffMark) || intake.HasCond("IsSignalOff") ? "switched off" : "no power";
            if (tank == null) return "no tank on its inlet";
            if (tank.HasCond("IsDamaged")) return "tank broken";
            return tank.GetCondAmount(PeroxideParts.Fuel) > 0.0 ? null : "tank empty";
        }

        internal static IEnumerable<AdAspera.Radiators.Row> IntakeRows(CondOwner co)
        {
            return new[]
            {
                Peroxide.Row("Feeding", "The jets it can feed hot gas, or why it feeds none. They burn it before ordinary gas: to burn ordinary gas only, switch this intake off. Stock jets, the Chimera with them, burn ordinary gas only: with no other jet aboard its peroxide is not used, and the ship does not count it as propellant. Its tank stands in its open back corner, where a stock intake has its canister.", () =>
                {
                    int jets = Electrojets.Takers(thrusters(co.ship));
                    return jets == 0 ? "nothing: no jet aboard takes hot gas" : Fault(co) ?? (jets == 1 ? "1 jet" : jets + " jets") + ", before ordinary gas";
                }),
                Peroxide.Row("Peroxide", "What is left in the tank it feeds from.", () => { CondOwner t = Peroxide.Tank(co); return t == null ? "no tank" : t.GetCondAmount(PeroxideParts.Fuel).ToString("#,0") + " kg"; }),
            };
        }

        // ---------------------------------------------------------------- the game's side

        private static void Failed(Exception e) { Report.Once("The jets failed", e); }

        /// <summary>The routine that adds a thing to a ship: the longest of its forms, which the others call.</summary>
        [HarmonyPatch]
        internal static class AddPatch
        {
            private static System.Reflection.MethodBase TargetMethod()
            {
                List<System.Reflection.MethodInfo> all = AccessTools.GetDeclaredMethods(typeof(Ship)).FindAll(m => m.Name == "AddCO");
                all.Sort((a, b) => b.GetParameters().Length - a.GetParameters().Length);
                return all[0];
            }
            private static void Postfix(Ship __instance, CondOwner __0) { try { Electrojets.Fit(__instance, __0, true); Changes(__instance, __0); } catch (Exception e) { Failed(e); } }
        }

        [HarmonyPatch(typeof(Ship), "RemoveCO")]
        internal static class RemovePatch
        {
            private static void Postfix(Ship __instance, CondOwner __0) { try { Electrojets.Fit(__instance, __0, false); Changes(__instance, __0); } catch (Exception e) { Failed(e); } }
        }

        [HarmonyPatch(typeof(Ship), "Maneuver")]
        internal static class ManeuverPatch
        {
            [HarmonyPriority(Priority.Last)]            // after any that drops the order
            private static void Prefix(Ship __instance, float fX, float fY, float fR, int nNoiseOnly, float fDeltaTime, out bool __state)
            {
                __state = false;
                if (!Has(__instance) || fX == 0f && fY == 0f && fR == 0f && nNoiseOnly == 0) return;
                try { now = Refresh(__instance); step = fDeltaTime; flying = __instance; __state = true; }
                catch (Exception e) { Failed(e); }
            }
            private static Exception Finalizer(bool __state, Exception __exception) { if (__state) { flying = null; now = null; } return __exception; }
        }

        [HarmonyPatch(typeof(Ship), "RemoveGasMass")]
        internal static class DrawPatch
        {
            private static bool Prefix(Ship __instance, float fMassNeeded, ref float __result)
            {
                if (gasOnly > 0 || !(fMassNeeded > 0f) || !Has(__instance)) return true;
                try { __result = (float)Draw(__instance, fMassNeeded); return false; }
                catch (Exception e) { Failed(e); return true; }
            }
        }

        [HarmonyPatch(typeof(Ship), "GetRCSRemain")]
        internal static class RemainPatch
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Ship __instance, ref double __result)
            {
                if (gasOnly > 0 || !Has(__instance)) return;
                try { __result = Read(__instance, false, __result).Stream.Fuel; } catch (Exception e) { Failed(e); }
            }
        }

        [HarmonyPatch(typeof(Ship), "GetRCSMax")]
        internal static class MaxPatch
        {
            [HarmonyPriority(Priority.Last)]            // after the cooling sleeves' own correction to the gas
            private static void Postfix(Ship __instance, ref double __result)
            {
                if (gasOnly > 0 || !Has(__instance)) return;
                try { __result = Read(__instance, true, __result).Stream.Fuel; } catch (Exception e) { Failed(e); }
            }
        }

        /// <summary>What the propellant gives, over what its kilograms would give at the ship's present mean exhaust factor. 1 unless there is peroxide.</summary>
        private static double Better(Ship ship, bool most)
        {
            JetStream s = Read(ship, most).Stream;
            double mean = (most ? Read(ship).Stream : s).Exhaust;
            return s.Fuel > 0.0 && mean > 0.0 ? s.Push / (s.Fuel * mean) : 1.0;
        }

        [HarmonyPatch(typeof(Ship), "DeltaVRemainingRCS", MethodType.Getter)]
        internal static class DeltaVPatch
        {
            private static void Postfix(Ship __instance, ref double __result) { if (Has(__instance)) try { __result *= Better(__instance, false); } catch (Exception e) { Failed(e); } }
        }

        [HarmonyPatch(typeof(Ship), "DeltaVMaxRCS", MethodType.Getter)]
        internal static class DeltaVMaxPatch
        {
            private static void Postfix(Ship __instance, ref double __result) { if (Has(__instance)) try { __result *= Better(__instance, true); } catch (Exception e) { Failed(e); } }
        }

        /// <summary>The nav console's reserves panel has sums of its own.</summary>
        [HarmonyPatch(typeof(NavModReserves), "GetRCSRemain")]
        internal static class PanelRemain
        {
            private static void Postfix(CondOwner ___COSelf, ref double __result)
            {
                Ship ship = ___COSelf != null ? ___COSelf.ship : null;
                if (Has(ship)) try { __result = Read(ship, false, __result).Stream.Fuel; } catch (Exception e) { Failed(e); }
            }
        }

        [HarmonyPatch(typeof(NavModReserves), "GetDeltaVRemaining")]
        internal static class PanelDeltaV
        {
            private static void Postfix(CondOwner ___COSelf, ref float __result)
            {
                Ship ship = ___COSelf != null ? ___COSelf.ship : null;
                if (Has(ship)) try { __result *= (float)Better(ship, false); } catch (Exception e) { Failed(e); }
            }
        }

        // ---- saved, and held as a record

        [HarmonyPatch(typeof(Ship), "GetJSON")]
        internal static class SavePatch
        {
            // With every jet cold: nobody pays for the heat of a ship that is only a record.
            private static void Prefix(Ship __instance, out bool __state) { Electrojets.Cold++; __state = true; if (Has(__instance)) try { Refresh(__instance); } catch (Exception e) { Failed(e); } }
            private static void Postfix(Ship __instance, JsonShip __result)
            {
                if (__result == null) return;
                try
                {
                    double sum = Electrojets.Summed(__result, true);
                    if (!double.IsNaN(sum)) __result.nRCSExhaustV = (float)sum;
                }
                catch (Exception e) { Failed(e); }
            }
            private static Exception Finalizer(Ship __instance, bool __state, Exception __exception)
            {
                if (__state) Electrojets.Cold--;
                if (Has(__instance)) try { Refresh(__instance); } catch (Exception e) { Failed(e); }
                return __exception;
            }
        }

        /// <summary>A ship held only as a record, from the game's data or a save: its file has the game's own figure for a Chimera.</summary>
        [HarmonyPatch(typeof(Ship), "InitShip")]
        internal static class RecordPatch
        {
            // A ship last saved by 0.13.0 with a peroxide jet, which wrote the peroxide's 1.8 on the jet and no true kilograms in the record. The jet is a cold one to the game now, and the record is taken as full, so that what is in the tanks stays as it is.
            private static void Prefix(Ship __instance)
            {
                JsonShip file = __instance.json;
                if (file == null || file.aCOs == null) return;
                bool old = false;
                foreach (JsonCondOwnerSave co in file.aCOs)
                    if (co != null && co.aConds != null && co.strCODef != null && co.strCODef.StartsWith(ElectrojetParts.Peroxide, StringComparison.Ordinal))
                        for (int i = 0; i < co.aConds.Length; i++)
                            if (TankModel.Head(co.aConds[i]) == "StatThrustExhaustV" && TankModel.Amount(co.aConds[i]) != 1.0) { co.aConds[i] = TankModel.Line("StatThrustExhaustV", 1.0); old = true; }
                if (old) file.fShallowRCSRemass = Math.Max(file.fShallowRCSRemass, file.fShallowRCSRemassMax);
            }
            private static void Postfix(Ship __instance)
            {
                if (__instance.LoadState != Ship.Loaded.Shallow) return;
                try { double sum = Electrojets.Summed(__instance.json, false); if (!double.IsNaN(sum)) exhaust(__instance) = (float)sum; } catch (Exception e) { Failed(e); }
            }
        }

        // ---- where the game sells, moves or steals gas, peroxide is not counted

        [HarmonyPatch(typeof(GUIStationRefuel), "SetupFields")]
        internal static class KioskPatch
        {
            private static void Prefix(out bool __state) { gasOnly++; __state = true; }
            private static Exception Finalizer(bool __state, Exception __exception) { if (__state) gasOnly--; return __exception; }
        }

        [HarmonyPatch(typeof(TakeFuel), "RunCommand")]
        internal static class TakePatch
        {
            private static void Prefix(out bool __state) { gasOnly++; __state = true; }
            private static Exception Finalizer(bool __state, Exception __exception) { if (__state) gasOnly--; return __exception; }
        }

        [HarmonyPatch(typeof(PirateShakeDown), "StealFuel")]
        internal static class StealPatch
        {
            private static void Prefix(out bool __state) { gasOnly++; __state = true; }
            private static Exception Finalizer(bool __state, Exception __exception) { if (__state) gasOnly--; return __exception; }
        }

        // ---- power

        /// <summary>An intake draws its 50 W for a second in which it has fed a burn, and next to nothing otherwise. Before Ad Aspera's own, which puts what is drawn into the room as heat.</summary>
        [HarmonyPatch(typeof(Powered), "UsePower")]
        internal static class PowerPatch
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(Powered __instance, CondOwner __0, ref double __1)
            {
                JsonPowerInfo pi = __instance.jsonPI;
                if (pi == null || pi.strName != PeroxideParts.IntakePower || Drawn.Remove(__0)) return;
                __1 *= PeroxideModel.IntakeIdle / PeroxideModel.IntakeWatts;
            }
        }
    }
}
