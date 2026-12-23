using System;
using System.Collections.Generic;
using HarmonyLib;
using Ostranauts.Ships.Commands;
using Ostranauts.ShipGUIs.NavStation;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The peroxide jets at work, and the sums of every ship with one, or with an electrojet. They and their intakes are in
    /// the game's own lists of jets and intakes, beside the stock ones, and all of them fire on every order. The game keeps one strength and one mean exhaust factor for a ship, and
    /// everything that flies it reads those (the autopilots, Ad Aspera and Flight Plan too), so on a ship with a part of
    /// ours they are kept at what can really fire now (PeroxideModel.Jets). Each kind burns from its own tanks: gas by the
    /// game's own routine, which finds nothing at our intakes, and peroxide here.
    ///
    /// A ship held only as a record has one amount of propellant. It is stored as what the pair can give at the ship's mean
    /// exhaust factor, so its thrust, its delta-v and what a course costs it come out right.
    ///
    /// An electrojet, the stock Chimera too, is a gas jet whose exhaust factor depends on its heater: see Electrojets.
    ///
    /// A ship with none of these is never touched.
    /// </summary>
    internal static class PeroxideJets
    {
        private static readonly HashSet<Ship> Ours = new HashSet<Ship>();       // ships with a jet or an intake of ours, or an electrojet
        private static readonly HashSet<Ship> Changed = new HashSet<Ship>();    // whose jets or intakes have changed this frame
        private static readonly HashSet<CondOwner> Drawn = new HashSet<CondOwner>();        // intakes that have fed a burn since the game last ran their power
        private static readonly AccessTools.FieldRef<Ship, List<CondOwner>> thrusters = AccessTools.FieldRefAccess<Ship, List<CondOwner>>("aRCSThrusters");
        private static readonly AccessTools.FieldRef<Ship, float> strength = AccessTools.FieldRefAccess<Ship, float>("fRCSCount"), exhaust = AccessTools.FieldRefAccess<Ship, float>("fRCSExhaustV");

        private static int gasOnly;             // above 0: the game's own answers are wanted, about gas alone
        private static Ship flying;             // the ship whose Maneuver is running, and what it has to burn
        private static Reading now;
        private static double step;             // and for how long, s

        private static bool Has(Ship ship) { return Ours.Count > 0 && ship != null && Ours.Contains(ship) && ship.LoadState > Ship.Loaded.Shallow; }
        private static bool Is(CondOwner co) { return co.HasCond(PeroxideParts.JetMark) || co.HasCond(PeroxideParts.IntakeMark) || Electrojets.Is(co) || Electrojets.IsIntake(co); }

        /// <summary>The electrojets that can fire on this ship, or null for a ship not kept here.</summary>
        internal static List<CondOwner> Heads(Ship ship) { return Has(ship) ? thrusters(ship).FindAll(j => j != null && Electrojets.Is(j)) : null; }

        /// <summary>A tank and the intake that feeds from it.</summary>
        private struct Source { internal CondOwner Intake, Tank; }

        private sealed class Reading
        {
            internal PeroxideModel.Jets Jets;
            internal readonly List<Source> Sources = new List<Source>();        // each tank once, in the order of the intakes
            internal readonly List<CondOwner> Heads = new List<CondOwner>();    // the electrojets among the gas jets
            internal List<Electrojets.Bank> Banks;                              // and those of them on hot intakes of their own
        }

        // ---------------------------------------------------------------- what there is

        /// <summary>The ship's jets of both kinds and what is in their tanks, or with most what the tanks hold when full. gas: the game's own figure for the gas, if it is known.</summary>
        private static Reading Read(Ship ship, bool most = false, double gas = double.NaN)
        {
            Reading r = new Reading { Banks = Electrojets.Banks(ship, thrusters(ship) ?? new List<CondOwner>(), most) };
            foreach (CondOwner jet in thrusters(ship) ?? new List<CondOwner>())
            {
                if (jet == null) continue;
                if (jet.HasCond(PeroxideParts.JetMark)) Add(ref r.Jets.Peroxide, jet, r.Banks); else Add(ref r.Jets.Gas, jet, r.Banks);
                if (Electrojets.Is(jet)) r.Heads.Add(jet);
            }
            if (r.Jets.Gas.Count > 0) r.Jets.Gas.Exhaust /= r.Jets.Gas.Count;
            if (r.Jets.Peroxide.Count > 0) r.Jets.Peroxide.Exhaust /= r.Jets.Peroxide.Count;
            if (double.IsNaN(gas))
            {
                gasOnly++;
                try { gas = most ? ship.GetRCSMax() : ship.GetRCSRemain(); }
                finally { gasOnly--; }
            }
            r.Jets.Gas.Fuel = gas;
            if (r.Banks.Count > 0)
            {
                double open = gas, others = r.Jets.Gas.Strength;
                ElectrojetModel.Pool[] pools = r.Banks.ConvertAll(b => { open -= b.Gas; others -= b.Strength; return new ElectrojetModel.Pool { Gas = b.Gas, Strength = b.Strength, Adds = b.Adds }; }).ToArray();
                r.Jets.Gas.Later = ElectrojetModel.Push(Math.Max(0.0, open), Math.Max(0.0, others), r.Jets.Gas.Count, r.Jets.Gas.Exhaust, pools) - gas * r.Jets.Gas.Exhaust;
            }
            foreach (CondOwner intake in ship.aRCSDistros ?? new List<CondOwner>())
            {
                if (intake == null || !intake.HasCond(PeroxideParts.IntakeMark)) continue;
                CondOwner tank = Peroxide.Tank(intake);
                if (tank == null || tank.HasCond("IsDamaged") || r.Sources.Exists(s => s.Tank == tank)) continue;
                r.Sources.Add(new Source { Intake = intake, Tank = tank });
                r.Jets.Peroxide.Fuel += most ? PeroxideModel.TankFull : tank.GetCondAmount(PeroxideParts.Fuel);
            }
            return r;
        }

        /// <summary>As the game counts a jet, 1 for a figure it does not have.</summary>
        private static void Add(ref PeroxideModel.Kind kind, CondOwner jet, List<Electrojets.Bank> banks = null)
        {
            kind.Count++;
            kind.Strength += jet.HasCond("StatThrustStrength") ? jet.GetCondAmount("StatThrustStrength") : 1.0;
            kind.Exhaust += Electrojets.Is(jet) ? Electrojets.Factor(jet, banks) : jet.HasCond("StatThrustExhaustV") ? jet.GetCondAmount("StatThrustExhaustV") : 1.0;
        }

        /// <summary>Gives the game the ship's strength and mean exhaust factor. It divides the second by its own count of jets.</summary>
        private static void Write(Ship ship, PeroxideModel.Jets jets)
        {
            strength(ship) = (float)jets.Strength;
            exhaust(ship) = (float)(jets.Exhaust * (jets.Gas.Count + jets.Peroxide.Count));
        }

        private static Reading Refresh(Ship ship) { Reading r = Read(ship); Write(ship, r.Jets); return r; }

        /// <summary>Every frame: ships whose parts have changed. each: once a second, every ship with parts of ours, for a tank filled or run down by something else.</summary>
        internal static void Tick(bool each)
        {
            if (each) { Ours.RemoveWhere(s => s == null || s.bDestroyed); Drawn.RemoveWhere(c => c == null || c.bDestroyed); Changed.UnionWith(Ours); }
            if (Changed.Count == 0) return;
            foreach (Ship ship in Changed) if (Has(ship)) { Electrojets.Look(ship, thrusters(ship)); Refresh(ship); }
            Changed.Clear();
        }

        /// <summary>A jet or an intake has come or gone, and the game has changed its sums by it: they are made afresh. What can fire is worked out when the ship is whole, a frame later at most.</summary>
        private static void Changes(Ship ship, CondOwner co)
        {
            if (PeroxideParts.Made == 0 || co == null) return;
            bool ours = Is(co);
            if (!ours && (!Ours.Contains(ship) || !co.HasCond("IsRCSCluster") && !co.HasCond("IsRCSReg"))) return;
            List<CondOwner> jets = thrusters(ship);
            if (jets == null) return;
            PeroxideModel.Jets all = new PeroxideModel.Jets();
            foreach (CondOwner jet in jets) if (jet != null) Add(ref all.Gas, jet);
            if (jets.Exists(j => j != null && Is(j)) || ship.aRCSDistros != null && ship.aRCSDistros.Exists(i => i != null && Is(i))) { Ours.Add(ship); Changed.Add(ship); }
            else if (!Ours.Remove(ship)) return;
            strength(ship) = (float)all.Gas.Strength;
            exhaust(ship) = (float)all.Gas.Exhaust;             // summed, as the game has it
        }

        // ---------------------------------------------------------------- burning

        private static void Burn(Ship ship, Reading r, double gas, double peroxide, out double gasGot, out double peroxideGot)
        {
            gasGot = peroxideGot = 0.0;
            if (gas > 0.0)
            {
                List<CondOwner> rest = ship.aRCSDistros, hot = new List<CondOwner>();
                foreach (Electrojets.Bank b in r.Banks)
                {
                    b.Got = Feed(ship, b.Hot, gas * b.Strength / r.Jets.Gas.Strength, false);
                    gasGot += b.Got;
                    hot.AddRange(b.Hot);
                }
                if (hot.Count > 0) { rest = rest.FindAll(i => !hot.Contains(i)); rest.AddRange(hot); }         // the others leave the hot intakes' gas till last
                if (gas - gasGot > 1e-6 * gas) gasGot += Feed(ship, rest, gas - gasGot, false);
            }
            foreach (Source s in r.Sources)
            {
                double kg = Math.Min(peroxide - peroxideGot, s.Tank.GetCondAmount(PeroxideParts.Fuel));
                if (!(kg > 0.0)) continue;
                s.Tank.AddCondAmount(PeroxideParts.Fuel, -kg);
                peroxideGot += kg;
                Drawn.Add(s.Intake);
            }
            TorchDrive.FuelChanged(ship, -peroxideGot);
            r.Jets.Gas.Fuel -= gasGot;
            r.Jets.Peroxide.Fuel -= peroxideGot;
            Write(ship, r.Jets);
        }

        /// <summary>So much gas from these intakes alone, by the game's own routine; or, to look, what is on them.</summary>
        private static double Feed(Ship ship, List<CondOwner> intakes, double kg, bool most, bool look = false)
        {
            List<CondOwner> all = ship.aRCSDistros;
            gasOnly++;
            ship.aRCSDistros = intakes;
            try { return look ? most ? ship.GetRCSMax() : ship.GetRCSRemain() : ship.RemoveGasMass((float)kg); }
            finally { ship.aRCSDistros = all; gasOnly--; }
        }

        /// <summary>The gas on these intakes, kg, or with most what their canisters hold when full.</summary>
        internal static double On(Ship ship, List<CondOwner> intakes, bool most) { return Feed(ship, intakes, 0.0, most, true); }

        /// <summary>
        /// This many kilograms for the ship's jets, or as much as there is. The answer is the kilograms; but to a burn it is
        /// what the pair gave in kilograms at the mean exhaust factor the game is about to multiply it by.
        /// </summary>
        private static double Draw(Ship ship, double kg)
        {
            bool burn = flying == ship && now != null;
            Reading r = burn ? now : Read(ship);
            double gas, peroxide, push = r.Jets.Gas.Exhaust, pushPeroxide = r.Jets.Peroxide.Exhaust;
            r.Jets.Share(kg, out gas, out peroxide);
            Burn(ship, r, gas, peroxide, out gas, out peroxide);
            if (r.Heads.Count > 0 && gas > 0.0)
            {
                if (burn)
                {
                    r.Jets.Gas.Exhaust = push -= Electrojets.Pay(ship, r.Heads, r.Banks, gas, r.Jets.Gas.Strength, step, null) / r.Jets.Gas.Count;
                    Write(ship, r.Jets);
                }
                else if (Electrojets.Coursing(ship) && Unpaid(ship, r, gas)) return 0.0;        // less than the course asked for, which ends it with the game's own alarm
            }
            if (!burn) return gas + peroxide;
            double mean = r.Jets.Exhaust;
            return mean > 0.0 ? (gas * push + peroxide * pushPeroxide) / mean : 0.0;
        }

        /// <summary>A step along a plotted course: pays for the heat it counted on. For what cannot be paid the gas a cold jet would have needed goes too, and the answer is true.</summary>
        private static bool Unpaid(Ship ship, Reading r, double gas)
        {
            Dictionary<CondOwner, double> meant = Electrojets.Meant(ship, r.Heads);
            double hot = 0.0;               // the mean the course was worked out at
            foreach (CondOwner jet in thrusters(ship))
                if (jet != null && !jet.HasCond(PeroxideParts.JetMark)) hot += Electrojets.Is(jet) ? meant[jet] : jet.HasCond("StatThrustExhaustV") ? jet.GetCondAmount("StatThrustExhaustV") : 1.0;
            double lost = Electrojets.Pay(ship, r.Heads, r.Banks, gas, r.Jets.Gas.Strength, Electrojets.Step, meant);
            if (!(lost > 1e-4)) return false;               // rounding is no shortage
            gasOnly++;
            try { ship.RemoveGasMass((float)(gas * lost / (hot - lost))); }
            finally { gasOnly--; }
            Refresh(ship);
            return true;
        }

        // ---------------------------------------------------------------- the info panel

        /// <summary>Why this intake feeds nothing, or null.</summary>
        private static string Fault(CondOwner intake)
        {
            CondOwner tank = Peroxide.Tank(intake);
            if (intake.HasCond("IsOff")) return intake.HasCond(CoolantParts.OffMark) ? "switched off" : "no power";
            if (tank == null) return "no tank on its inlet";
            if (tank.HasCond("IsDamaged")) return "tank broken";
            return tank.GetCondAmount(PeroxideParts.Fuel) > 0.0 ? null : "tank empty";
        }

        private static readonly CondTrigger intakes = new CondTrigger { strName = "TIsTsPeroxideIntakeFitted", aReqs = new[] { PeroxideParts.IntakeMark, "IsInstalled" }, aForbids = new[] { "IsDamaged" }, bAND = true };

        private static int Fitted(Ship ship) { return thrusters(ship).FindAll(j => j != null && j.HasCond(PeroxideParts.JetMark)).Count; }

        internal static IEnumerable<AdAspera.Radiators.Row> JetRows(CondOwner co)
        {
            return new[]
            {
                Peroxide.Row("Jet", "Whether it can fire, and if not, why. It burns peroxide from any peroxide intake on the ship that is working. Stock jets fire with it, on their own gas.", () =>
                {
                    string why = "no peroxide intake fitted";
                    foreach (CondOwner intake in co.ship.GetICOs1(intakes, false, false, true)) { why = Fault(intake); if (why == null) return "ready"; why = "intake: " + why; }
                    return why;
                }),
            };
        }

        internal static IEnumerable<AdAspera.Radiators.Row> IntakeRows(CondOwner co)
        {
            return new[]
            {
                Peroxide.Row("Feeding", "What it feeds, or why it feeds nothing. Its tank stands in its open back corner, where a stock intake has its canister.", () =>
                {
                    int jets = Fitted(co.ship);
                    return Fault(co) ?? (jets == 0 ? "no peroxide jets fitted" : jets == 1 ? "1 peroxide jet" : jets + " peroxide jets");
                }),
                Peroxide.Row("Peroxide", "What is left in the tank it feeds from.", () => { CondOwner t = Peroxide.Tank(co); return t == null ? "no tank" : t.GetCondAmount(PeroxideParts.Fuel).ToString("#,0") + " kg"; }),
            };
        }

        // ---------------------------------------------------------------- the game's side

        private static void Failed(Exception e) { Report.Once("The peroxide jets failed", e); }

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
            private static void Postfix(Ship __instance, CondOwner __0) { try { Changes(__instance, __0); } catch (Exception e) { Failed(e); } }
        }

        [HarmonyPatch(typeof(Ship), "RemoveCO")]
        internal static class RemovePatch
        {
            private static void Postfix(Ship __instance, CondOwner __0) { try { Changes(__instance, __0); } catch (Exception e) { Failed(e); } }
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
                try { __result = Read(__instance, false, __result).Jets.Fuel; } catch (Exception e) { Failed(e); }
            }
        }

        [HarmonyPatch(typeof(Ship), "GetRCSMax")]
        internal static class MaxPatch
        {
            [HarmonyPriority(Priority.Last)]            // after the cooling sleeves' own correction to the gas
            private static void Postfix(Ship __instance, ref double __result)
            {
                if (gasOnly > 0 || !Has(__instance)) return;
                try { __result = Read(__instance, true, __result).Jets.Fuel; } catch (Exception e) { Failed(e); }
            }
        }

        /// <summary>What the pair gives, over what its kilograms would give at the ship's present mean exhaust factor. 1 for a ship with one kind.</summary>
        private static double Better(Ship ship, bool most)
        {
            PeroxideModel.Jets jets = Read(ship, most).Jets;
            double mean = (most ? Read(ship).Jets : jets).Exhaust;
            return jets.Fuel > 0.0 && mean > 0.0 ? jets.Push / (jets.Fuel * mean) : 1.0;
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
                if (Has(ship)) try { __result = Read(ship, false, __result).Jets.Fuel; } catch (Exception e) { Failed(e); }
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
            // With the heaters taken as off, here and in SyncPatch, so that what is written is what is read back.
            private static void Prefix(Ship __instance, out bool __state) { Electrojets.Cold++; __state = true; if (Has(__instance)) try { Refresh(__instance); } catch (Exception e) { Failed(e); } }
            private static void Postfix(Ship __instance, JsonShip __result)
            {
                if (__result == null) return;
                try
                {
                    double sum = Electrojets.Summed(__result, true);
                    if (!double.IsNaN(sum)) __result.nRCSExhaustV = (float)sum;
                    if (!Has(__instance)) return;
                    PeroxideModel.Jets jets = Read(__instance).Jets;
                    if (jets.Peroxide.Count == 0 && jets.Peroxide.Fuel == 0.0) return;      // gas alone: the game's own figures are right
                    double mean = jets.Exhaust;
                    if (!(mean > 0.0)) return;
                    __result.fShallowRCSRemass = jets.Push / mean;
                    __result.fShallowRCSRemassMax = Read(__instance, true).Jets.Push / mean;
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
            private static void Postfix(Ship __instance)
            {
                if (__instance.LoadState != Ship.Loaded.Shallow) return;
                try { double sum = Electrojets.Summed(__instance.json, false); if (!double.IsNaN(sum)) exhaust(__instance) = (float)sum; } catch (Exception e) { Failed(e); }
            }
        }

        /// <summary>A ship just loaded: what it used as a record comes out of its tanks, from both kinds as they would have burnt it.</summary>
        [HarmonyPatch(typeof(Ship), "SyncFuel")]
        internal static class SyncPatch
        {
            private static bool Prefix(Ship __instance)
            {
                if (!Has(__instance)) return true;
                Electrojets.Cold++;
                try
                {
                    Reading r = Refresh(__instance);
                    double gas, peroxide;
                    r.Jets.Spend(r.Jets.Push - __instance.fShallowRCSRemass * r.Jets.Exhaust, out gas, out peroxide);
                    Burn(__instance, r, gas, peroxide, out gas, out peroxide);
                }
                catch (Exception e) { Failed(e); }
                finally { Electrojets.Cold--; }
                try { Refresh(__instance); } catch (Exception e) { Failed(e); }
                return false;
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
