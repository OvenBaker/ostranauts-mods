using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The cooling sleeve's definitions, made at load with the fittings and added with them, all or nothing: four sizes,
    /// each its own family copied from the stock air pump's five forms (off, running, loose, damaged, damaged loose), as
    /// the L-pump is, with the pump, its panel and its wiring taken out. A sleeve is a thing of its own that is
    /// installed on the tiles of the tank it covers, not a state of the tank: it has its own power, damage and uninstall,
    /// and the game saves it, so nothing that happens to the tank can lose it. What it does is in Sleeves.cs.
    /// </summary>
    internal static class SleeveParts
    {
        internal const string AnySleeve = "IsTsSleeve", Tile = "IsTsSleeveTile";
        internal const string DeepMark = "IsTsSleeveDeep";      // set to 130 K; without it, 180 K
        internal const string DeepAction = "ACTTsSleeveDeep", ChillAction = "ACTTsSleeveChill", OnAction = "ACTTsSleeveOn", OffAction = "ACTTsSleeveOff";
        private const string Adds = "TILTsSleeveAdds", Forbids = "TILTsSleeveForbids";

        internal static string Mark(SleeveSize s) { return AnySleeve + s.Key; }
        internal static string Def(SleeveSize s, string form) { return Equipment.Prefix + "Sleeve" + s.Key + form; }

        internal static string Prepare(FittingParts.Batch b)
        {
            Dictionary<string, JsonCond> conds = DataHandler.dictConds;
            JsonCond simple = conds["IsRTA"], shown = conds["IsVesselN2"];      // FittingParts.Prepare has checked both
            FittingParts.Hidden(b, simple, AnySleeve, "Cooling Sleeve", "[us] [is] a cooling sleeve for a gas tank.");
            FittingParts.Hidden(b, simple, Tile, "Cooling Sleeve", "A cooling sleeve is on this tile.");
            foreach (SleeveSize s in SleeveModel.Sizes) FittingParts.Hidden(b, simple, Mark(s), "Cooling Sleeve " + s.Key, "[us] [is] a " + s.Key + " cooling sleeve.");
            FittingParts.Shown(b, shown, DeepMark, "Set to 130 K", "The sleeve's switch is on 130 K instead of 180 K.", true);
            b.Loot[Adds] = FittingParts.Tiles(Adds, Tile);
            b.Loot[Forbids] = FittingParts.Tiles(Forbids, Tile, "IsWall");

            string[] fitted = { AnySleeve, "IsInstalled" };
            FittingParts.Ct(b, "TIsTsSleeveChilling", fitted, new[] { "IsDamaged", DeepMark });
            FittingParts.Ct(b, "TIsTsSleeveDeep", new[] { AnySleeve, "IsInstalled", DeepMark }, new[] { "IsDamaged" });
            FittingParts.Ct(b, "TIsTsSleeveSwitchedOn", fitted, new[] { "IsDamaged", "IsOverrideOff" });
            FittingParts.Ct(b, "TIsTsSleeveSwitchedOff", new[] { AnySleeve, "IsInstalled", "IsOverrideOff" }, new[] { "IsDamaged" });
            JsonInteraction panel = DataHandler.dictInteractions["GUISensor"];
            FittingParts.Act(b, panel, DeepAction, "Set to 130 K", "[us] [is] turning the switch on [them].", "Cools the tank to 130 K. It holds more than at 180 K, and holding it there takes nearly three times the power.", "TIsTsSleeveChilling");
            FittingParts.Act(b, panel, ChillAction, "Set to 180 K", "[us] [is] turning the switch on [them].", "Cools the tank to 180 K. A tank already colder warms up to that by itself.", "TIsTsSleeveDeep");
            FittingParts.Act(b, panel, OffAction, "Switch Off", "[us] [is] switching off [them].", "Stops the cooling head. The jacket still insulates: a cold tank warms over days.", "TIsTsSleeveSwitchedOn");
            FittingParts.Act(b, panel, OnAction, "Switch On", "[us] [is] switching on [them].", "Starts the cooling head.", "TIsTsSleeveSwitchedOff");

            foreach (SleeveSize s in SleeveModel.Sizes)
            {
                string why = Make(b, s);
                if (why != null) return why;
            }
            return null;
        }

        private static string Make(FittingParts.Batch b, SleeveSize s)
        {
            Family fam = new Family("AirPump02", "TsSleeve" + s.Key, FittingParts.PumpForms);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsAirPump"] = Mark(s);
            JsonPowerInfo stockPower;
            if (!DataHandler.dictPowerInfo.TryGetValue("AirPump02", out stockPower) || stockPower == null) return "the stock air pump's power entry AirPump02 is not in the game's data";
            foreach (string f in FittingParts.PumpForms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal), on = f == "OnG";
                string picture = Def(s, loose ? (damaged ? "DmgLoose" : "Loose") : damaged ? "Dmg" : on ? "On" : "");
                string normal = Def(s, loose ? "Loosen" : "n"), dmgPic = Def(s, loose ? "DmgLoose" : "Dmg");
                JsonCondOwner co = fam.Form(f, s.W, s.H, picture, normal, dmgPic,
                    TankModel.Footprint(s.W, s.H, loose ? "TILItemAdds" : Adds),
                    TankModel.Bordered(s.W, s.H, loose ? "Blank" : "TILFloor"),
                    TankModel.Bordered(s.W, s.H, loose ? "TILItemForbids" : Forbids));
                co.strNameFriendly = "Cooling Sleeve " + s.Key + (damaged ? (loose ? " (Damaged, Loose)" : " (Damaged)") : loose ? " (Loose)" : on ? "" : " (Off)");
                co.strNameShort = "Sleeve";
                co.strDesc = "An insulated jacket with a small cooling head, which goes over " + s.Fits + " where it stands. It chills the gas to 180 K, or 130 K, so the tank holds more at the same pressure, and a refuel kiosk fills the tank cold, at the sleeve's setting, at no charge for the cold. "
                    + "The heat it takes out goes into the room, with the electricity it uses. Without power the jacket alone keeps a cold tank cold for a day or two; damaged, it does nothing. A tank filled cold is far over its rating once warm: fit it with a pressure valve.";
                co.aStartingConds = Starting(co.aStartingConds, s, loose, damaged);
                List<string> acts = new List<string>();
                foreach (string a in co.aInteractions) if (a != "GUIAirPump") acts.Add(a);
                if (!loose && !damaged) acts.AddRange(new[] { DeepAction, ChillAction, OnAction, OffAction });
                co.aInteractions = acts.ToArray();
                List<string> cmds = new List<string>();
                foreach (string c in co.aUpdateCommands ?? new string[0])
                    if (c != null && !c.StartsWith("GasPump,", StringComparison.Ordinal) && !c.StartsWith("Electrical,", StringComparison.Ordinal)) cmds.Add(c);
                co.aUpdateCommands = cmds.ToArray();
                co.mapGUIPropMaps = new string[0];                  // the pump's panel and wiring
                co.mapPoints = !loose && !damaged ? new[] { "use,0,0", s.Power } : new[] { "use,0,0" };
                if (co.jsonPI != null) co.jsonPI = "TsSleeve" + s.Key;
                JsonItemDef item = fam.Items[fam.Items.Count - 1];
                item.aLights = null;                                // the pump's green lamp; the sleeve's is in its picture
                if (!loose) item.fZScale = 0.55f;                   // over the tank (0.5), under a fitting's head (0.6)
                b.Pictures.Add(picture + ".png"); b.Pictures.Add(normal + ".png");
                if (!string.IsNullOrEmpty(fam.LikeItem[f].strImgDamaged)) b.Pictures.Add(dmgPic + ".png");
            }
            why = fam.CopyJobs();
            if (why == null) why = fam.CopyDamage();
            if (why == null) why = fam.CopyAction(stockPower.strIntPowerOn);
            if (why == null) why = fam.CopyAction(stockPower.strIntPowerOff);
            if (why != null) return why;
            JsonPowerInfo power = Family.Copy(stockPower);
            power.strName = "TsSleeve" + s.Key;
            power.fAmount = Parts.PowerAmount(SleeveModel.RatedWatts);
            power.fOverrideAmount = 0.0;
            power.strOverrideCond = null;
            power.strIntPowerOn = fam.Mine(stockPower.strIntPowerOn);
            power.strIntPowerOff = fam.Mine(stockPower.strIntPowerOff);
            b.Power[power.strName] = power;
            b.Families.Add(fam);
            return null;
        }

        /// <summary>The pump's starting conditions without the pump: its switches and signals, and its being an obstacle.</summary>
        private static string[] Starting(string[] pump, SleeveSize s, bool loose, bool damaged)
        {
            List<string> mine = new List<string>();
            foreach (string line in pump ?? new string[0])
            {
                string head = TankModel.Head(line);
                switch (head)
                {
                    case "IsReverse":
                    case "IsSlowMode":
                    case "IsSignalable": break;
                    case "IsHiddenInv":
                    case "IsSolid": if (loose) mine.Add(line); break;
                    case "StatMass": mine.Add(TankModel.Line(head, s.Mass)); break;
                    case "StatBasePrice": mine.Add(TankModel.Line(head, damaged ? s.DamagedPrice : s.Price)); break;
                    case "StatInstallProgressMax":
                    case "StatUninstallProgressMax":
                    case "StatDismantleProgressMax":
                    case "StatRepairProgressMax": mine.Add(TankModel.Line(head, s.Work(TankModel.Amount(line)))); break;
                    default: mine.Add(line); break;
                }
            }
            mine.Add(TankModel.Line(AnySleeve, 1));
            return mine.ToArray();
        }

        // ---------------------------------------------------------------- shops

        /// <summary>The working sleeves' lines, where the stock loose canisters are sold. Placeholder odds.</summary>
        internal static string[] ShopLines()
        {
            return new[]
            {
                Def(SleeveModel.Sizes[0], "OffLoose") + "=0.25x1",
                Def(SleeveModel.Sizes[1], "OffLoose") + "=0.1x1|" + Def(SleeveModel.Sizes[2], "OffLoose") + "=0.1x1|" + Def(SleeveModel.Sizes[3], "OffLoose") + "=0.05x1",
            };
        }

        /// <summary>The damaged ones' line at K-Leg's Scrap Kiosk (ShipVariations.CounterStock).</summary>
        internal static string CounterLine()
        {
            return Def(SleeveModel.Sizes[0], "DmgLoose") + "=0.1x1|" + Def(SleeveModel.Sizes[1], "DmgLoose") + "=0.05x1|"
                + Def(SleeveModel.Sizes[2], "DmgLoose") + "=0.05x1|" + Def(SleeveModel.Sizes[3], "DmgLoose") + "=0.05x1";
        }
    }
}
