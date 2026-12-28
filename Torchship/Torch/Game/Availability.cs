using System;
using System.Collections.Generic;
using HarmonyLib;

namespace Torchship
{
    /// <summary>
    /// Where Torchship's equipment turns up besides the shops that sell gas canisters: on a share of the ordinary ships the
    /// game makes, in the shops and scrap that stock parts of the kind are in, and loose in wrecks and holds. The shares and
    /// the console's layouts are in AvailabilityModel; docs/AVAILABILITY.md has the whole of it.
    ///
    /// The game makes every new ship from one of its ship files, in StarSystem._SpawnShip with bTemplate true: traffic,
    /// wrecks, ships for sale, stations. A ship read from a save goes through the same routine with bTemplate false. So the
    /// two cannot be mistaken, and nothing has to be marked. The part is changed in the new ship's own copy of the file,
    /// before anything on it exists. From there on it is the game's: the same place, wiring and wear, the same looting of a
    /// wreck, and the same save.
    /// </summary>
    internal static class Availability
    {
        private const string Spawner = "SysLootSpawner", Modules = "ItmNavStationMods", Panel = "Panel A", LootKey = "strLoot", CountKey = "strCount";

        /// <summary>A career's own ship is being made: the player's, or a contact's.</summary>
        private static bool choosing;

        [HarmonyPatch(typeof(GUIChargenCareer), "SelectShip")]
        internal static class OwnShip
        {
            private static void Prefix() { choosing = true; }
            private static void Finalizer() { choosing = false; }
        }

        [HarmonyPatch(typeof(StarSystem), "_SpawnShip")]
        internal static class NewShip
        {
            private static void Prefix(bool bTemplate, JsonShip json, string strOwner)
            {
                if (!bTemplate || json == null) return;
                try { Fit(json, strOwner); }
                catch (Exception e) { Report.Once("Putting Torchship's equipment on a new ship failed, and the ship is as the game makes it", e); }
            }
        }

        // ---------------------------------------------------------------- which ships

        /// <summary>
        /// Not the player's own nor one offered as a first ship, not a station or anything still being built, nothing with a part a plot goes by, and none of
        /// the game's tutorial and test ships ("SalvagePodTut", "_fighttest"). A save that keeps the game's own torch is left alone.
        /// </summary>
        private static bool Ordinary(JsonShip ship, string owner)
        {
            if (!TorchSwitch.On || CrewSim.bShipEdit || choosing || ship.aItems == null || string.IsNullOrEmpty(ship.strName)) return false;
            if (owner == "vendor-temp") return false;       // the starter ship a broker offers is made anew each time its window is opened
            if (owner != null && !ReferenceEquals(CrewSim.coPlayer, null) && owner == CrewSim.coPlayer.strID) return false;
            if (ship.objSS != null && ship.objSS.bIsBO || ship.nConstructionProgress < 100 || ship.aUniques != null && ship.aUniques.Length > 0) return false;
            return ship.strName[0] != '_' && !ship.strName.StartsWith("Tutorial", StringComparison.Ordinal) && !ship.strName.EndsWith("Tut", StringComparison.Ordinal);
        }

        private static bool Has(string def, string cond)
        {
            JsonCondOwner co;
            return DataHandler.dictCOs.TryGetValue(def, out co) && co != null && co.aStartingConds != null && Array.Exists(co.aStartingConds, l => l.StartsWith(cond + "=", StringComparison.Ordinal));
        }

        /// <summary>Goes down the table for a ship that is being made, and changes its parts.</summary>
        private static void Fit(JsonShip ship, string owner)
        {
            if (!Ordinary(ship, owner)) return;
            bool reactor = false, armed = false, cabin = false;
            foreach (JsonItem i in ship.aItems)
            {
                string def = Def(i);
                if (def == null || !Has(def, "IsInstalled")) continue;
                reactor |= Has(def, "IsReactorIC");
                armed |= Has(def, "IsShipWeapon");
                cabin |= Has(def, "IsBed01") || Has(def, "IsBed02") || Has(def, "IsToilet01");
            }
            Hull hull = AvailabilityModel.Of(reactor, armed, cabin);
            foreach (Swap swap in AvailabilityModel.Swaps)
            {
                // One not yet registered is given its number after this, so it cannot be rolled by it.
                double roll = string.IsNullOrEmpty(ship.strRegID) ? UnityEngine.Random.value : AvailabilityModel.Roll(ship.strRegID, swap.Ours);
                if (roll >= swap.Share(hull) || Array.Exists(ship.aItems, i => (Def(i) ?? "").StartsWith("Itm" + swap.Ours, StringComparison.Ordinal))) continue;
                bool console = swap.Ours == ConsoleModel.Kinds[0].Name;
                if (console && !ConsoleParts.Selling(ConsoleModel.Kinds[0])) continue;
                string said = console ? Console(ship, swap, reactor, armed) : Parts(ship, swap);
                if (said != null) Plugin.Log.LogInfo("New ship " + (ship.strRegID ?? "(not yet registered)") + ", " + ship.strName + ": " + swap.Called + said);
            }
        }

        private static string Def(JsonItem item) { return item == null || item.strName == null ? null : item.strName.Trim(); }

        /// <summary>Our part for this one, in the same form, if it is a fitted one of the swap's stock parts; or null.</summary>
        private static string Instead(JsonItem item, Swap swap)
        {
            string def = Def(item), stock = "Itm" + swap.Stock;
            if (def == null || !def.StartsWith(stock, StringComparison.Ordinal)) return null;
            string ours = "Itm" + swap.Ours + def.Substring(stock.Length);
            return Has(def, "IsInstalled") && Has(ours, "IsInstalled") ? ours : null;
        }

        /// <summary>It is the same item of the ship's from here on: its place, turn, wear, settings and wiring stay.</summary>
        private static void Change(JsonShip ship, JsonItem item, string ours)
        {
            ship.fShallowMass += Mass(ours) - Mass(Def(item));       // what a ship weighs until somebody comes near it
            item.strName = ours;
        }
        private static double Mass(string def)
        {
            foreach (string line in DataHandler.dictCOs[def].aStartingConds) if (TankModel.Head(line) == "StatMass") return TankModel.Amount(line);
            return 0.0;
        }

        private static string Parts(JsonShip ship, Swap swap)
        {
            int n = 0;
            foreach (JsonItem i in ship.aItems)
            {
                string ours = Instead(i, swap);
                if (ours == null) continue;
                Change(ship, i, ours);
                n++;
                if (!swap.All) break;
            }
            return n == 0 ? null : ", " + n + ".";
        }

        // ---------------------------------------------------------------- the console

        private static Dictionary<string, string> Settings(JsonItem item)
        {
            JsonGUIPropMap map = item.aGPMSettings == null ? null : Array.Find(item.aGPMSettings, m => m != null && m.strName == Panel);
            return map == null || map.dictGUIPropMap == null ? null : DataHandler.ConvertStringArrayToDict(map.dictGUIPropMap);
        }

        /// <summary>
        /// The two-panel console in place of one stock console: of several, the one with the most modules. A ship file gives
        /// a console its modules with a loot spawner on it, so each extra module is one more of the same, and is broken and
        /// looted like the rest. A console with no spawner, or one that rolls for its modules, has no set to lay out, and is left.
        /// </summary>
        private static string Console(JsonShip ship, Swap swap, bool reactor, bool armed)
        {
            JsonItem nav = null, like = null;
            List<string> own = new List<string>();
            foreach (JsonItem i in ship.aItems)
            {
                if (Instead(i, swap) == null) continue;
                List<string> gives = new List<string>();
                JsonItem from = null;
                foreach (JsonItem s in ship.aItems)
                {
                    if (Def(s) == null || !Def(s).StartsWith(Spawner, StringComparison.Ordinal) || Math.Abs(s.fX - i.fX) > 1.5f || Math.Abs(s.fY - i.fY) > 1.5f) continue;
                    Dictionary<string, string> set = Settings(s);
                    string list;
                    Loot loot;
                    if (set == null || !set.TryGetValue(LootKey, out list) || list == null || !list.StartsWith(Modules, StringComparison.Ordinal) || !DataHandler.dictLoot.TryGetValue(list, out loot) || !Array.TrueForAll(loot.aCOs, l => l.IndexOf('|') < 0) || loot.aCOs.Length == 0) continue;
                    from = s;
                    foreach (string chip in loot.GetAllLootNames()) gives.Add(chip.Substring(3));       // ItmNavModMap
                }
                if (from == null || gives.Count <= own.Count) continue;
                nav = i; like = from; own = gives;
            }
            if (nav == null) return null;

            armed |= own.Contains("NavModWeaponsMFD");      // the station of an unarmed warship is still a gunner's
            List<JsonItem> items = new List<JsonItem>(ship.aItems);
            List<string> extras = AvailabilityModel.Extras(own, reactor, armed), there = new List<string>();
            foreach (string module in extras)
            {
                if (!DataHandler.dictLoot.ContainsKey("Itm" + module) || UnityEngine.Random.value >= AvailabilityModel.Extra) continue;
                JsonItem more = like.Clone();
                more.strID = Guid.NewGuid().ToString();
                Dictionary<string, string> set = Settings(more);
                set[LootKey] = "Itm" + module;
                set[CountKey] = "1";
                Array.Find(more.aGPMSettings, m => m != null && m.strName == Panel).dictGUIPropMap = DataHandler.ConvertDictToStringArray(set);
                items.Add(more);
                there.Add(module.Substring(6));
            }
            List<JsonGUIPropMap> maps = new List<JsonGUIPropMap>(nav.aGPMSettings ?? new JsonGUIPropMap[0]);
            maps.RemoveAll(m => m == null || m.strName == ConsoleModel.LayoutMap(1));
            maps.Add(new JsonGUIPropMap { strName = ConsoleModel.LayoutMap(1), dictGUIPropMap = (string[])AvailabilityModel.Flight.Clone() });
            maps.Add(new JsonGUIPropMap { strName = ConsoleModel.LayoutMap(2), dictGUIPropMap = (string[])AvailabilityModel.Second(armed).Clone() });
            maps.Add(new JsonGUIPropMap { strName = ConsoleModel.StateMap, dictGUIPropMap = new[] { "name1", AvailabilityModel.FirstName, "name2", AvailabilityModel.SecondName(armed), ConsoleModel.Found, "1" } });
            nav.aGPMSettings = maps.ToArray();
            Change(ship, nav, Instead(nav, swap));
            ship.aItems = items.ToArray();
            return ", its panels laid out for " + AvailabilityModel.FirstName + " and " + AvailabilityModel.SecondName(armed) + ", with " + there.Count + " of " + extras.Count + " extra modules"
                + (there.Count == 0 ? "." : ": " + string.Join(", ", there.ToArray()) + ".");
        }

        // ---------------------------------------------------------------- shops, scrap and finds

        /// <summary>
        /// The two loot lists through which the game gives a loose stock cooler, and what they give now: a cooler and a
        /// radiator, each of any size (AvailabilityModel.CoolerEach, RadiatorEach; damaged, DamagedCoolerEach and
        /// DamagedRadiatorEach). Wrecks, holds and the damaged parts in the scrap kiosks name these lists and not the part.
        /// The furnishings kiosks named the first six times over; they draw their own list instead (CoolantKiosk).
        /// </summary>
        internal static readonly KeyValuePair<string, string[]>[] CoolerLists =
        {
            new KeyValuePair<string, string[]>("ItmCooler01OffLoose", AvailabilityModel.For(Shop.StockCooler, "coolant")),
            new KeyValuePair<string, string[]>("ItmCooler01DmgLoose", AvailabilityModel.For(Shop.StockCoolerDamaged, "coolant")),
        };

        /// <summary>The supply kiosks' lists with a line for this thing.</summary>
        private static string[] Kiosks(string thing)
        {
            List<string> lists = new List<string>();
            foreach (KeyValuePair<string, Loot> l in DataHandler.dictLoot)
                if (l.Value != null && l.Key.StartsWith("ItmSupplyKiosk", StringComparison.Ordinal) && l.Key.EndsWith("Inv", StringComparison.Ordinal)
                    && Array.Exists(l.Value.aLoots ?? new string[0], x => TankModel.Head(x) == thing)) lists.Add(l.Key);
            return lists.ToArray();
        }

        /// <summary>The game's lists for each shop that is named lists, by name; none for the other shops found by what they sell.</summary>
        internal static string[] ListsOf(Shop shop)
        {
            switch (shop)
            {
                case Shop.Fixer: return new[] { "ItmOKLGFixer" };
                case Shop.FlotillaBroker: return new[] { "ItmFlotillaBrokerInv" };
                case Shop.KLegScrap: return new[] { ShipVariations.Counter };
                case Shop.AtmosphericDocks: return AvailabilityModel.AtmosphericDocks;
                case Shop.AtmosphericScrap: return AvailabilityModel.AtmosphericScrap;
                case Shop.Polaris: return new[] { "ItmTraderSanDiegoPolarisInv" };
                case Shop.NavModules: return Kiosks("ItmNavModCoursePlot");
                case Shop.Railguns: return new[] { "ItmFactionKioskBCRSInv" };
                case Shop.Tharsis: return new[] { "ItmFactionKioskMTRSInv" };
                default: return new string[0];
            }
        }

        /// <summary>A family's lines in named lists (the consoles' besides Polaris, which always has them, ConsoleParts.Sell; the scoop's; the Air Data module's): the list, and the line it gets.</summary>
        internal static IEnumerable<KeyValuePair<string, string>> NamedShops(string of)
        {
            foreach (StockLine l in AvailabilityModel.Stock)
                if (l.Of == of)
                    foreach (string list in ListsOf(l.Shop)) yield return new KeyValuePair<string, string>(list, l.Line);
        }

        /// <summary>
        /// The furnishings kiosks' six stock coolers become AvailabilityModel.KioskDraws draws on our own list. Only a line
        /// that is the stock cooler alone, six at a time, is changed, so a second call changes nothing.
        /// </summary>
        private static int Furnish()
        {
            int changed = 0;
            foreach (Loot list in new List<Loot>(DataHandler.dictLoot.Values))
            {
                if (list == null || list.aLoots == null) continue;
                string[] lines = (string[])list.aLoots.Clone();
                bool any = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (line == null || line.IndexOf('|') >= 0 || TankModel.Head(line) != "ItmCooler01OffLoose" || !line.EndsWith("x6", StringComparison.Ordinal)) continue;
                    lines[i] = AvailabilityModel.CoolantKioskList + "=1.0x" + AvailabilityModel.KioskDraws;
                    any = true;
                }
                if (!any) continue;
                list.aLoots = lines;        // through the setter, which reads the lines again
                changed++;
            }
            return changed;
        }

        /// <summary>Called once the equipment is made.</summary>
        internal static void Define()
        {
            try
            {
                List<string> missing = new List<string>();
                foreach (KeyValuePair<string, string[]> l in CoolerLists)
                {
                    Loot list;
                    if (DataHandler.dictLoot.TryGetValue(l.Key, out list) && list != null) list.aCOs = l.Value;
                    else missing.Add(l.Key);
                }
                foreach (KeyValuePair<string, string[]> finds in new[] { new KeyValuePair<string, string[]>(AvailabilityModel.FindSmall, AvailabilityModel.SmallFinds), new KeyValuePair<string, string[]>(AvailabilityModel.FindBig, AvailabilityModel.BigFinds),
                    new KeyValuePair<string, string[]>(AvailabilityModel.CoolantKioskList, AvailabilityModel.For(Shop.CoolantKiosk, "coolant")) })
                    DataHandler.dictLoot[finds.Key] = new Loot { strName = finds.Key, strType = "item", aCOs = finds.Value, aLoots = new string[0] };
                Furnish();
                if (ScoopParts.Made > 0)
                    foreach (KeyValuePair<string, string> l in NamedShops("scoop")) if (!Add(l)) missing.Add(l.Key);
                if (RailParts.Made > 0)
                    foreach (KeyValuePair<string, string> l in NamedShops("rail")) if (!Add(l)) missing.Add(l.Key);
                if (RingParts.Made > 0)
                    foreach (KeyValuePair<string, string> l in NamedShops("ring")) if (!Add(l)) missing.Add(l.Key);
                foreach (KeyValuePair<string, string> l in AvailabilityModel.FindIn) if (!Add(l)) missing.Add(l.Key);
                if (ConsoleParts.Selling(ConsoleModel.Kinds[0]))
                    foreach (KeyValuePair<string, string> l in NamedShops("console")) if (!Add(l)) missing.Add(l.Key);
                if (ConsoleParts.Selling(ConsoleModel.Kinds[1]))
                    foreach (KeyValuePair<string, string> l in NamedShops("tandem")) if (!Add(l)) missing.Add(l.Key);
                if (ConsoleParts.Selling(ConsoleModel.Kinds[2]))
                    foreach (KeyValuePair<string, string> l in NamedShops("wide")) if (!Add(l)) missing.Add(l.Key);
                if (missing.Count > 0) Plugin.Log.LogWarning("These lists are not in the game's data, so Torchship's equipment is not in them: " + string.Join(", ", missing.ToArray()) + ".");
            }
            catch (Exception e) { Report.Once("Putting Torchship's equipment in the game's lists failed", e); }
        }

        /// <summary>One more line at the end of a list, once. False if there is no such list.</summary>
        internal static bool Add(KeyValuePair<string, string> line)
        {
            Loot list;
            if (!DataHandler.dictLoot.TryGetValue(line.Key, out list) || list == null) return false;
            List<string> lines = new List<string>(list.aLoots ?? new string[0]);
            if (!lines.Contains(line.Value)) lines.Add(line.Value);
            list.aLoots = lines.ToArray();
            return true;
        }
    }
}
