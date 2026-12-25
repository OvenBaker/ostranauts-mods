using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The cooling sleeve's definitions, made at load with the fittings and added with them, all or nothing: one
    /// family copied from the stock air pump's five forms (off, running, loose, damaged, damaged loose), as
    /// the L-pump is, with the pump, its panel and its wiring taken out. A sleeve is a thing of its own that is
    /// installed on the tile of the canister it covers, not a state of the canister: it has its own power, damage and uninstall,
    /// and the game saves it, so nothing that happens to the canister can lose it. It is for
    /// one-tile canisters only, by the author's ruling. What it does is in Sleeves.cs.
    /// </summary>
    internal static class SleeveParts
    {
        internal const string AnySleeve = "IsTsSleeve", Tile = "IsTsSleeveTile";
        internal const string MildMark = "IsTsSleeveMild", DeepMark = "IsTsSleeveDeep";      // set to 230 K, to 130 K; with neither, 180 K
        internal const string MildAction = "ACTTsSleeveMild", DeepAction = "ACTTsSleeveDeep", ChillAction = "ACTTsSleeveChill", OnAction = "ACTTsSleeveOn", OffAction = "ACTTsSleeveOff";
        private const string Adds = "TILTsSleeveAdds", Forbids = "TILTsSleeveForbids";

        private const string Name = "TsSleeve1x1";              // in every name, the pictures' too; the player never sees the size
        internal static string Def(string form) { return "Itm" + Name + form; }

        /// <summary>A canister filled at one set point bursts on its way to the next one up, unless something lets gas out.</summary>
        private const string Colder = " A canister already colder warms up to it by itself: one filled cold goes over its rating as it does, so fit it with a pressure valve.";

        internal static string Prepare(FittingParts.Batch b)
        {
            Dictionary<string, JsonCond> conds = DataHandler.dictConds;
            JsonCond simple = conds["IsRTA"], shown = conds["IsVesselN2"];      // FittingParts.Prepare has checked both
            FittingParts.Hidden(b, simple, AnySleeve, "Cooling Sleeve", "[us] [is] a cooling sleeve for a gas canister.");
            FittingParts.Hidden(b, simple, Tile, "Cooling Sleeve", "A cooling sleeve is on this tile.");
            FittingParts.Shown(b, shown, MildMark, "Set to 230 K", "The sleeve's switch is on 230 K instead of 180 K.", true);
            FittingParts.Shown(b, shown, DeepMark, "Set to 130 K", "The sleeve's switch is on 130 K instead of 180 K.", true);
            b.Loot[Adds] = FittingParts.Tiles(Adds, Tile);
            b.Loot[Forbids] = FittingParts.Tiles(Forbids, Tile, "IsWall");

            string[] fitted = { AnySleeve, "IsInstalled" };
            FittingParts.Ct(b, "TIsTsSleeveNotMild", fitted, new[] { "IsDamaged", MildMark });
            FittingParts.Ct(b, "TIsTsSleeveNotChill", new[] { MildMark, DeepMark }, new[] { "IsDamaged" }, false);      // either; only a sleeve has them
            FittingParts.Ct(b, "TIsTsSleeveNotDeep", fitted, new[] { "IsDamaged", DeepMark });
            FittingParts.Ct(b, "TIsTsSleeveSwitchedOn", fitted, new[] { "IsDamaged", "IsOverrideOff" });
            FittingParts.Ct(b, "TIsTsSleeveSwitchedOff", new[] { AnySleeve, "IsInstalled", "IsOverrideOff" }, new[] { "IsDamaged" });
            JsonInteraction panel = DataHandler.dictInteractions["GUISensor"];
            FittingParts.Act(b, panel, MildAction, "Set to 230 K", "[us] [is] turning the switch on [them].", "Cools the canister to 230 K. Quick to reach and cheap to hold, for about a quarter more gas." + Colder, "TIsTsSleeveNotMild");
            FittingParts.Act(b, panel, DeepAction, "Set to 130 K", "[us] [is] turning the switch on [them].", "Cools the canister to 130 K. It holds more than at 180 K, and holding it there takes nearly three times the power.", "TIsTsSleeveNotDeep");
            FittingParts.Act(b, panel, ChillAction, "Set to 180 K", "[us] [is] turning the switch on [them].", "Cools the canister to 180 K. It holds over half as much gas again." + Colder, "TIsTsSleeveNotChill");
            FittingParts.Act(b, panel, OffAction, "Switch Off", "[us] [is] switching off [them].", "Stops the cooling head. The jacket still insulates: a cold canister warms over days.", "TIsTsSleeveSwitchedOn");
            FittingParts.Act(b, panel, OnAction, "Switch On", "[us] [is] switching on [them].", "Starts the cooling head.", "TIsTsSleeveSwitchedOff");

            Family fam = new Family("AirPump02", Name, FittingParts.PumpForms);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsAirPump"] = AnySleeve;
            JsonPowerInfo stockPower;
            if (!DataHandler.dictPowerInfo.TryGetValue("AirPump02", out stockPower) || stockPower == null) return "the stock air pump's power entry AirPump02 is not in the game's data";
            foreach (string f in FittingParts.PumpForms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal), on = f == "OnG";
                string picture = Def(loose ? (damaged ? "DmgLoose" : "Loose") : damaged ? "Dmg" : on ? "On" : "");
                string normal = Def(loose ? "Loosen" : "n"), dmgPic = Def(loose ? "DmgLoose" : "Dmg");
                JsonCondOwner co = fam.Form(f, 1, 1, picture, normal, dmgPic,
                    TankModel.Footprint(1, 1, loose ? "TILItemAdds" : Adds),
                    TankModel.Bordered(1, 1, loose ? "Blank" : "TILFloor"),
                    TankModel.Bordered(1, 1, loose ? "TILItemForbids" : Forbids));
                co.strNameFriendly = "Cooling Sleeve" + (damaged ? (loose ? " (Damaged, Loose)" : " (Damaged)") : loose ? " (Loose)" : on ? "" : " (Off)");
                co.strNameShort = "Sleeve";
                co.strDesc = "An insulated jacket with a small cooling head, which goes over a gas canister where it stands. It chills the gas to 230 K, 180 K or 130 K, so the canister holds more at the same pressure, and a refuel kiosk fills it cold, at the sleeve's setting, at no charge for the cold. "
                    + "The heat it takes out goes into the room, with the electricity it uses. It does not fit larger tanks. Without power the jacket alone keeps a cold canister cold for a day or two; damaged, it does nothing. A canister filled cold is far over its rating once warm: fit it with a pressure valve.";
                co.aStartingConds = Starting(co.aStartingConds, loose, damaged);
                List<string> acts = new List<string>();
                foreach (string a in co.aInteractions) if (a != "GUIAirPump") acts.Add(a);
                if (!loose && !damaged) acts.AddRange(new[] { MildAction, ChillAction, DeepAction, OnAction, OffAction });
                co.aInteractions = acts.ToArray();
                List<string> cmds = new List<string>();
                foreach (string c in co.aUpdateCommands ?? new string[0])
                    if (c != null && !c.StartsWith("GasPump,", StringComparison.Ordinal) && !c.StartsWith("Electrical,", StringComparison.Ordinal)) cmds.Add(c);
                co.aUpdateCommands = cmds.ToArray();
                co.mapGUIPropMaps = new string[0];                  // the pump's panel and wiring
                co.mapPoints = !loose && !damaged ? new[] { "use,0,0", "PowerA,0,0" } : new[] { "use,0,0" };
                if (co.jsonPI != null) co.jsonPI = Name;
                JsonItemDef item = fam.Items[fam.Items.Count - 1];
                item.aLights = new string[0];                       // empty, never null: Item.SetData walks it unasked. The pump's green lamp; the sleeve's is in its picture
                if (!loose) item.fZScale = 0.55f;                   // over the canister (0.5), under a fitting's head (0.6)
                b.Pictures.Add(picture + ".png"); b.Pictures.Add(normal + ".png");
                if (!string.IsNullOrEmpty(fam.LikeItem[f].strImgDamaged)) b.Pictures.Add(dmgPic + ".png");
            }
            why = fam.CopyJobs();
            if (why == null) why = fam.CopyDamage();
            if (why == null) why = fam.CopyAction(stockPower.strIntPowerOn);
            if (why == null) why = fam.CopyAction(stockPower.strIntPowerOff);
            if (why != null) return why;
            JsonPowerInfo power = Family.Copy(stockPower);
            power.strName = Name;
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
        private static string[] Starting(string[] pump, bool loose, bool damaged)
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
                    case "StatMass": mine.Add(TankModel.Line(head, SleeveModel.Mass)); break;
                    case "StatBasePrice": mine.Add(TankModel.Line(head, damaged ? SleeveModel.DamagedPrice : SleeveModel.Price)); break;
                    default: mine.Add(line); break;
                }
            }
            return mine.ToArray();
        }

        // ---------------------------------------------------------------- shops

        /// <summary>The working sleeve's line, where the stock loose canisters are sold. Placeholder odds: a niche part, not to be common.</summary>
        internal static string[] ShopLines() { return AvailabilityModel.For(Shop.Canisters, "sleeve"); }

        /// <summary>The damaged one's line at K-Leg's Scrap Kiosk (ShipVariations.CounterStock).</summary>
        internal static string CounterLine() { return AvailabilityModel.For(Shop.KLegScrap, "sleeve")[0]; }
    }
}
