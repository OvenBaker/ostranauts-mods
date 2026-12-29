using System;
using System.Collections.Generic;
using System.Reflection;

namespace Torchship
{
    /// <summary>
    /// The Approach View module as a thing: a nav console module by Zhuangzi, the maker of sensors, on the same board as the
    /// game's own modules with a screen. Its pictures are its own (res/); its shops are in AvailabilityModel.
    /// </summary>
    internal static class ApproachChip
    {
        // A save holds the item's name, and a console's layout the panel's: neither may change.
        internal const string Panel = "NavModApproachView", Item = "Itm" + Panel, Dmg = "Dmg";
        private const string Stock = "ItmNavModSensorsMFD", StockPanel = "NavModSensorsMFD", Console = "ItmNavStationModsAll";
        private const string Place = "0|0.4|0.15|0.8";          // beside Target Data where the game puts that, over half of Course Plot
        private const string Words = "A hot-swappable control module by Zhuangzi. Fits the Polaris \"Standard Navigation Console\" (PSNC) and others like it.\n\n"
            + "Draws the way in from the ship to whatever is under the crosshair: how far, how fast it closes, how fast the ship slides across, how wide it will pass, and the point by which it must start to brake. "
            + "Close over a planet it shows which way the ground is, and how high the ship is above it. What is wrong is drawn in red. It works no controls. Zhuangzi reminds pilots that the mark is where braking must begin, not where to begin thinking about it.";

        private static readonly MethodInfo Register = typeof(DataHandler).GetMethod("BuildDataCO", BindingFlags.Static | BindingFlags.NonPublic);

        /// <summary>When the game has read its data: makes the module, and puts it in the shops. It needs none of the equipment.</summary>
        internal static void Define()
        {
            int sold;
            string why = Make(out sold);
            if (why != null) Plugin.Log.LogWarning("The Approach View module is unavailable: " + why + ".");
            else Plugin.Log.LogInfo("Approach View module made; sold by " + sold + " traders.");
        }

        /// <summary>Null, or why it could not be made.</summary>
        internal static string Make(out int sold)
        {
            sold = 0;
            JsonCOOverlay good, bad;
            Dictionary<string, string> panel;
            Loot every;
            if (DataHandler.dictCOOverlays == null || DataHandler.dictLoot == null || DataHandler.dictGUIPropMaps == null) return "the game's data is not loaded";
            if (!DataHandler.dictCOOverlays.TryGetValue(Stock, out good) || !DataHandler.dictCOOverlays.TryGetValue(Stock + Dmg, out bad)) return "the Sensors module it is copied from is not in this version of the game";
            if (!DataHandler.dictGUIPropMaps.TryGetValue(StockPanel, out panel)) return "the Sensors panel's settings are not in this version of the game";
            if (!DataHandler.dictCOs.ContainsKey(good.strCOBase) || !DataHandler.dictCOs.ContainsKey(bad.strCOBase)) return "the module board is not in this version of the game";
            if (Register == null) return "the traders' register is not as it was in this version of the game";
            DataHandler.dictGUIPropMaps[Panel] = new Dictionary<string, string>(panel) { ["strGUIPrefab"] = Panel, ["strGUIPrefabDmg"] = Panel + Dmg, ["strDefaultPos"] = Place };
            Copy(good, bad, "", "Zhuangzi Navigation Approach View Module", "Approach View", 420);
            Copy(bad, good, Dmg, "Zhuangzi Navigation Approach View Module (Damaged)", "Approach View (Dmg)", 90);
            // The ship editor's console has one of everything.
            if (DataHandler.dictLoot.TryGetValue(Console, out every) && every != null)
            {
                List<string> all = new List<string>(every.aCOs ?? new string[0]);
                if (!all.Contains(Item + "=1.0x1")) all.Add(Item + "=1.0x1");
                every.aCOs = all.ToArray();
            }
            foreach (KeyValuePair<string, string> l in Availability.NamedShops("approach")) if (Availability.Add(l)) sold++;
            return null;
        }

        /// <summary>The stock module's overlay again as one of ours. The price is on top of the bare board's, as stock's are.</summary>
        private static void Copy(JsonCOOverlay from, JsonCOOverlay other, string end, string name, string shortName, int price)
        {
            JsonCOOverlay c = Family.Copy(from);
            foreach (FieldInfo f in typeof(JsonCOOverlay).GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                if (f.Name.StartsWith("map", StringComparison.Ordinal)) f.SetValue(c, null);       // what it has already looked up belongs to the stock module
            string board = end == "" ? from.strCOBase : other.strCOBase, broken = end == "" ? other.strCOBase : from.strCOBase;
            c.strName = Item + end;
            c.strNameFriendly = name;
            c.strNameShort = shortName;
            c.strDesc = Words;
            c.strCondLoot = "CNDOL" + Panel + end;
            c.mapGUIPropMaps = new[] { "NavMod", Panel };
            c.mapModeSwitches = new[] { board, Item, broken, Item + Dmg };
            c.strImg = c.strPortraitImg = AirDataChip.Folder + c.strName;
            c.strImgNorm = c.strImg + "n";
            DataHandler.dictCOOverlays[c.strName] = c;
            // The bare board carries Polaris's mark. The game takes a mark off in this way itself (CNDOLAirPump03).
            DataHandler.dictLoot[c.strCondLoot] = new Loot { strName = c.strCondLoot, strType = "condition", aCOs = new[] { "-IsPolaris=1.0x1.0", "IsZhuangzi=1.0x1.0", "StatBasePrice=1.0x" + price }, aLoots = new string[0] };
            DataHandler.dictLoot[c.strName] = new Loot { strName = c.strName, strType = "item", aCOs = new[] { c.strName + "=1.0x1" }, aLoots = new string[0] };
            Register.Invoke(null, new object[] { c.strName, c, null });       // the traders' register, as for the Air Data module
        }

        /// <summary>The console holds an Approach View module, a working one or any.</summary>
        internal static bool In(CondOwner nav, bool damagedToo)
        {
            if (nav == null) return false;
            foreach (CondOwner co in nav.GetCOsSafe(true, DataHandler.GetCondTrigger("TIsFitContainerNavMod")))
                if (co != null && co.GetGPMInfo("NavMod", "strGUIPrefab") == Panel && (damagedToo || !co.HasCond("IsDamaged"))) return true;
            return false;
        }
    }
}
