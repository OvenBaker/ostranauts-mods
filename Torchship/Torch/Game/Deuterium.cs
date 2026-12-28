using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// Liquid deuterium, the ring reactor's second fuel, and the tank that holds it. The game stores only heavy water, which a ring cannot
    /// burn, so this is a stored liquid of our own, as the peroxide is. NOT YET APPROVED BY THE AUTHOR: all of it is here but the lines that call
    /// it. The tank is the stock 7 by 7 heavy water tank under another name: its pictures, footprint, weight, price and work.
    ///
    /// It is read ship-wide, as the game reads heavy water: no pipe to lay. A little of it always boils away, overboard and never into the
    /// room. The refuel kiosk sells it wherever it sells heavy water, by heavy water's own regional factors.
    /// </summary>
    internal static class Deuterium
    {
        internal const string Stored = "StatLiqTsDeuterium", Mark = "IsTsDeuteriumTank", Key = "DeuteriumTank";
        /// <summary>What a full tank holds, kg: its 40 cubic metres at liquid deuterium's 162 kg each.</summary>
        internal const double TankKg = 6500.0;
        /// <summary>What boils off, as a share of what is in the tank a day. A proposal.</summary>
        internal const double BoilOffDay = 0.01;
        /// <summary>$ a kg before the region's factor: twice what the deuterium in heavy water costs by weight. A proposal.</summary>
        internal const double Price = 5.5;

        internal static int Made;

        private static readonly KeptList fitted = new KeptList(new CondTrigger { strName = "TIsTsDeuteriumFitted", aReqs = new[] { Mark, "IsInstalled" }, aForbids = new string[0], bAND = true });
        private static readonly CondTrigger any = new CondTrigger { strName = "TIsTsDeuteriumAny", aReqs = new[] { Mark }, aForbids = new string[0], bAND = true };

        internal static string Name(string form) { return Equipment.Prefix + Key + form; }

        /// <summary>Makes the tank's two forms, fitted and loose: the stock one has no damaged form. Null when they can be made; otherwise why not.</summary>
        internal static string Prepare(FittingParts.Batch b)
        {
            Made = 0;
            JsonCond simple, liquid;
            if (!DataHandler.dictConds.TryGetValue("IsRTA", out simple) || simple == null) return "the condition IsRTA is not in the game's data";
            if (!DataHandler.dictConds.TryGetValue("StatLiqD2O", out liquid) || liquid == null) return "the condition StatLiqD2O is not in the game's data";
            foreach (string c in new[] { Stored, Mark }) if (DataHandler.dictConds.ContainsKey(c)) return "the condition " + c + " is already in the game's data";
            FittingParts.Hidden(b, simple, Mark, "Deuterium Tank", "[us] [is] a liquid deuterium tank.");
            FittingParts.Shown(b, liquid, Stored, "Liquid Deuterium", "[us]'s liquid deuterium in kg.", true);

            string[] forms = { "", "Loose" };
            Family fam = new Family("CanisterLH02", "Ts" + Key, forms);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsVesselH2"] = Mark;
            foreach (string f in forms)
            {
                JsonItemDef like = fam.LikeItem[f];
                int w = like.nCols, h = like.aSocketAdds.Length / w;
                JsonCondOwner co = fam.Form(f, w, h, like.strImg, like.strImgNorm, like.strImgDamaged, like.aSocketAdds, like.aSocketReqs, like.aSocketForbids);
                Made++;
                co.strPortraitImg = fam.Like[f].strPortraitImg;
                co.strNameFriendly = "Deuterium Tank" + (f == "Loose" ? " (Loose)" : "");
                co.strNameShort = "Deuterium Tank";
                co.strDesc = "A large tank for liquid deuterium, the second fuel of a ring reactor. It holds " + TankKg.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " kg. About one percent of what is in it boils away overboard each day.";
                // Nothing in it that the game knows: no heavy water, and no gas to warm or leak.
                co.aStartingConds = Array.FindAll(co.aStartingConds ?? new string[0], line =>
                {
                    string head = TankModel.Head(line);
                    return head != "StatLiqD2O" && head != "IsAirtight" && head != "IsGasMolChanged" && head != "StatVolume" && !(head ?? "").StartsWith("StatGas", StringComparison.Ordinal);
                });
                co.aStartingCondRules = null;
                co.aUpdateCommands = FittingParts.NoLeak(co.aUpdateCommands);
            }
            why = fam.CopyJobs();
            if (why == null) why = fam.CopyDamage();
            if (why != null) return why;
            b.Families.Add(fam);
            return null;
        }

        /// <summary>The ship's fitted tanks.</summary>
        internal static List<CondOwner> Tanks(Ship ship) { return Made == 0 || ship == null ? new List<CondOwner>() : fitted.On(ship); }

        internal static double Aboard(Ship ship)
        {
            double kg = 0.0;
            foreach (CondOwner co in Tanks(ship)) kg += co.GetCondAmount(Stored);
            return kg;
        }

        internal static void Fillable(Ship ship, List<StationFill.Tank> row)
        {
            foreach (CondOwner co in Tanks(ship)) row.Add(new StationFill.Tank { Co = co, Cap = TankKg, Aboard = co.GetCondAmount(Stored), Tier = 0 });
        }

        internal static void Fill(CondOwner tank, double kg)
        {
            tank.AddCondAmount(Stored, kg);
            TorchDrive.FuelChanged(tank.ship, kg);
        }

        // ---------------------------------------------------------------- boil-off

        private sealed class Seen { internal double Epoch = double.NaN; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CondOwner, Seen> seen = new System.Runtime.CompilerServices.ConditionalWeakTable<CondOwner, Seen>();
        private static double next;

        /// <summary>Once a second: what has boiled off since the last look, by the game's own clock, so a skip of hours takes its share. A ship that is not loaded loses none.</summary>
        internal static void Tick()
        {
            if (Made == 0 || CrewSim.system == null || Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + 1f;
            foreach (Ship ship in CrewSim.system.GetAllLoadedShips())
                if (ship != null && !ship.bDestroyed && ship.LoadState >= Ship.Loaded.Full) Boil(ship, StarSystem.fEpoch);
        }

        internal static void Boil(Ship ship, double epoch)
        {
            foreach (CondOwner co in Tanks(ship))
            {
                Seen s = seen.GetOrCreateValue(co);
                double last = s.Epoch;
                s.Epoch = epoch;
                double has = co.GetCondAmount(Stored);
                if (has > 0.0 && epoch > last) Fill(co, -Lost(has, epoch - last));
            }
        }

        internal static double Lost(double kg, double seconds) { return kg * (1.0 - Math.Pow(1.0 - BoilOffDay, seconds / 86400.0)); }

        // ---------------------------------------------------------------- the game's side

        /// <summary>The game weighs heavy water and helium-3 with the ship; this is counted with them.</summary>
        [HarmonyPatch(typeof(Ship), "RebuildFluidMass")]
        internal static class MassPatch
        {
            private static void Postfix(Ship __instance, ref double ____fluidMass)
            {
                if (Made == 0) return;
                try { foreach (CondOwner co in __instance.GetCOs(any, true, false, true)) if (co != null) ____fluidMass += co.GetCondAmount(Stored); }
                catch (Exception e) { Report.Once("The liquid deuterium aboard could not be weighed", e); }
            }
        }

        /// <summary>A wreck's is gone, or as good as.</summary>
        [HarmonyPatch(typeof(Ship), "BreakIn")]
        internal static class WreckPatch
        {
            private static void Postfix(Ship __instance)
            {
                if (Made == 0) return;
                try
                {
                    foreach (CondOwner co in __instance.GetCOs(any, true, false, true))
                        if (co != null && co.HasCond(Stored)) Fill(co, -co.GetCondAmount(Stored) * UnityEngine.Random.Range(0.95f, 1f));
                }
                catch (Exception e) { Report.Once("Draining a wreck's deuterium failed", e); }
            }
        }
    }
}
