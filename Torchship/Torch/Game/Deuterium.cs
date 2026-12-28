using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// Liquid deuterium, the ring reactor's second fuel, and the tank that holds it. The game stores only heavy water, which a ring cannot
    /// burn, so this is a stored liquid of our own, as the peroxide is. All of it is here but the lines that call it. The tank stands in
    /// the deck as the stock 7 by 7 heavy water tank does, with that one's weight and work and pictures of its own.
    ///
    /// It is a vacuum flask: no refrigerator, no power. A little of the liquid always boils, which keeps the rest cold. A lit ring burns that
    /// vapour first, and only what it does not use goes overboard, never into the room. The tank is read ship-wide, as the game reads heavy water: no
    /// pipe to lay. The refuel kiosk sells the fuel wherever it sells heavy water, by heavy water's own regional factors; there is no other source of it.
    /// </summary>
    internal static class Deuterium
    {
        internal const string Stored = "StatLiqTsDeuterium", Mark = "IsTsDeuteriumTank", Key = "DeuteriumTank";
        /// <summary>What a full tank holds, kg: its 40 cubic metres at liquid deuterium's 162 kg each.</summary>
        internal const double TankKg = 6500.0;
        /// <summary>What boils in a tank in a second, kg: one part in a hundred of a full one a day, however full it is, since the heat that gets in is the same.</summary>
        internal const double BoilOff = 0.01 * TankKg / 86400.0;
        /// <summary>$ a kg before the region's factor.</summary>
        internal const double Price = 5.5;
        /// <summary>The empty tank. Weight, work and toughness are the stock 7 by 7 tank's; the work to mend a broken one is a proposal.</summary>
        internal static readonly PartFigures Tank = new PartFigures(Key, "Deuterium Tank", 1500, 9600, 1400, 2800, 40, "the stock 7 by 7 heavy water tank's");
        private const string Stock = "CanisterLH02";

        internal static int Made;

        private static readonly KeptList fitted = new KeptList(new CondTrigger { strName = "TIsTsDeuteriumFitted", aReqs = new[] { Mark, "IsInstalled" }, aForbids = new[] { "IsDamaged" }, bAND = true });
        private static readonly KeptList standing = new KeptList(new CondTrigger { strName = "TIsTsDeuteriumStanding", aReqs = new[] { Mark }, aForbids = new string[0], bAND = true });
        private static readonly CondTrigger any = new CondTrigger { strName = "TIsTsDeuteriumAny", aReqs = new[] { Mark }, aForbids = new string[0], bAND = true };

        internal static string Name(string form) { return Equipment.Prefix + Key + form; }

        /// <summary>Makes the tank's four forms. The stock tank has no broken one and no job to mend it, so those come from the stock N2 canister, and the rest from the tank. Null when they can be made; otherwise why not.</summary>
        internal static string Prepare(FittingParts.Batch b)
        {
            Made = 0;
            JsonCond simple, liquid;
            if (!DataHandler.dictConds.TryGetValue("IsRTA", out simple) || simple == null) return "the condition IsRTA is not in the game's data";
            if (!DataHandler.dictConds.TryGetValue("StatLiqD2O", out liquid) || liquid == null) return "the condition StatLiqD2O is not in the game's data";
            foreach (string c in new[] { Stored, Mark }) if (DataHandler.dictConds.ContainsKey(c)) return "the condition " + c + " is already in the game's data";
            FittingParts.Hidden(b, simple, Mark, "Deuterium Tank", "[us] [is] a liquid deuterium tank.");
            FittingParts.Shown(b, liquid, Stored, "Liquid Deuterium", "[us]'s liquid deuterium in kg.", true);

            Family fam = new Family("RTAN2", "Ts" + Key);
            string why = fam.Read();
            if (why != null) return why;
            foreach (string f in Family.Forms)
            {
                string from = "Itm" + Stock + (f.EndsWith("Loose", StringComparison.Ordinal) ? "Loose" : "");
                JsonCondOwner like; JsonItemDef laid;
                if (!DataHandler.dictCOs.TryGetValue(from, out like) || like == null) return from + " is not in the game's data";
                if (like.strItemDef == null || !DataHandler.dictItemDefs.TryGetValue(like.strItemDef, out laid) || laid == null) return from + " has no picture definition in the game's data";
                JsonCondOwner canister = fam.Like[f];
                like = Family.Copy(like); laid = Family.Copy(laid);
                like.strName = canister.strName;                              // whose jobs it takes
                like.aUpdateCommands = canister.aUpdateCommands;              // and what it becomes when it breaks
                // The stock tank shows wear as a coat of rust. Ours has a worn picture (put in by Form), untinted, on the working forms; a broken one is drawn broken already.
                bool broken = f.StartsWith("Dmg", StringComparison.Ordinal);
                laid.strImgDamaged = broken ? "" : "ours";
                if (!broken) laid.strDmgColor = "DamageTintNone";
                fam.Like[f] = like; fam.LikeItem[f] = laid;
            }
            fam.Marks["IsVesselN2"] = fam.Marks["IsRTA"] = fam.Marks["IsVesselH2"] = Mark;
            string pic = Equipment.Prefix + Key, desc = "A vacuum flask for liquid deuterium, the second fuel of a ring reactor. It holds " + TankKg.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)
                + " kg and needs no power: a little of the liquid boils off, " + (BoilOff * 86400.0).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " kg a day, and keeps the rest cold. A lit ring burns that vapour first. What it does not use goes overboard.";
            foreach (string f in Family.Forms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                JsonItemDef like = fam.LikeItem[f];
                int w = like.nCols, h = like.aSocketAdds.Length / w;
                JsonCondOwner co = CoolantParts.Form(b, fam, f, w, h, pic + f, pic, like.aSocketAdds, like.aSocketReqs, like.aSocketForbids, true);
                if (f == "Dmg") RailParts.Cracked(b, fam.Items[fam.Items.Count - 1], pic);
                Made++;
                CoolantParts.Describe(co, Tank, loose, damaged, desc + (damaged ? " This one has lost its vacuum and holds nothing until it is mended." : ""));
                // Nothing in it that the game knows: no heavy water, and no gas to warm or leak.
                List<string> conds = new List<string>(RailParts.Without(CoolantParts.Starting(co.aStartingConds, Tank, 0.0, damaged, new string[0]), "StatLiqD2O"));
                conds.Add(TankModel.Line("StatRepairProgressMax", Tank.Repair));
                if (damaged) { conds.Add(TankModel.Line("IsDamaged", 1)); conds.RemoveAll(c => TankModel.Head(c) == "IsSalvageValueHigh"); }
                co.aStartingConds = conds.ToArray();
                co.aStartingCondRules = null;
                co.aUpdateCommands = FittingParts.NoLeak(co.aUpdateCommands);
            }
            why = fam.CopyJobs();
            if (why == null) why = fam.CopyDamage();
            if (why != null) return why;
            // The canister's tests leave out what is oversized, and this is.
            foreach (CondTrigger test in fam.Cts.Values) test.aForbids = Array.FindAll(test.aForbids ?? new string[0], c => c != "IsOversized");
            foreach (JsonInstallable job in fam.Jobs) if (job.strName.EndsWith("Repair", StringComparison.Ordinal)) job.aInputs = new[] { "TIsScrapSteel=1.0x4", "TIsPartsMechSmall=1.0x2" };
            b.Families.Add(fam);
            return null;
        }

        /// <summary>The ship's fitted tanks, but for broken ones.</summary>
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

        /// <summary>What a lit ring has burned of the vapour and the tanks have not yet been told of, kg.</summary>
        private sealed class Vapour { internal double Kg; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Ship, Vapour> burned = new System.Runtime.CompilerServices.ConditionalWeakTable<Ship, Vapour>();

        /// <summary>
        /// A lit ring has taken so much deuterium from the ship's tanks in this time. Of that, what boiled in the same time was vapour that will
        /// not go overboard. It is counted at each of the ring's own turns, never more than boiled in that turn, so an hour lit in a
        /// skip of ten spares an hour's vapour and no more.
        /// </summary>
        internal static void Burned(Ship ship, double kg, double seconds)
        {
            int holding = 0;
            foreach (CondOwner co in Tanks(ship)) if (co.HasCond(Stored)) holding++;
            if (kg > 0.0 && holding > 0) burned.GetOrCreateValue(ship).Kg += Math.Min(kg, holding * BoilOff * seconds);
        }

        /// <summary>Once a second: what has gone overboard since the last look, by the game's own clock, so a skip of hours takes its share. A ship that is not loaded loses none.</summary>
        internal static void Tick()
        {
            if (Made == 0 || CrewSim.system == null || Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + 1f;
            foreach (Ship ship in CrewSim.system.GetAllLoadedShips())
                if (ship != null && !ship.bDestroyed && ship.LoadState >= Ship.Loaded.Full) Boil(ship, StarSystem.fEpoch);
        }

        internal static void Boil(Ship ship, double epoch)
        {
            List<KeyValuePair<CondOwner, double>> fed = new List<KeyValuePair<CondOwner, double>>();
            double boiled = 0.0;
            foreach (CondOwner co in standing.On(ship))
            {
                Seen s = seen.GetOrCreateValue(co);
                double last = s.Epoch, has = co.GetCondAmount(Stored);
                s.Epoch = epoch;
                if (has <= 0.0) continue;
                if (co.HasCond("IsDamaged")) { Fill(co, -has); continue; }              // no vacuum: all of it goes at once
                if (!(epoch > last)) continue;
                double lost = Math.Min(has, BoilOff * (epoch - last));
                if (!co.HasCond("IsInstalled")) { Fill(co, -lost); continue; }          // nothing takes the vapour from one that is not fitted
                fed.Add(new KeyValuePair<CondOwner, double>(co, lost));
                boiled += lost;
            }
            Vapour v;
            double spared = boiled > 0.0 && burned.TryGetValue(ship, out v) ? Math.Min(v.Kg, boiled) : 0.0;
            if (spared > 0.0) burned.GetOrCreateValue(ship).Kg -= spared;
            if (boiled > spared) foreach (KeyValuePair<CondOwner, double> t in fed) Fill(t.Key, -t.Value * (1.0 - spared / boiled));
        }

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
