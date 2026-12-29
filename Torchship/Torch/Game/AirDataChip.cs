using System;
using System.Collections.Generic;
using System.Reflection;

namespace Torchship
{
    /// <summary>
    /// The Air Data module as a thing: a nav console module that goes with the atmosphere scoop, made from the game's Flight
    /// Dynamics module, whose panel it can change places with. It came in Flight Plan 0.1.2 and is ours since 0.23.0: the names
    /// are the same, so one bought then is this one. Its pictures are its own (res/); its shops are in AvailabilityModel.
    /// </summary>
    internal static class AirDataChip
    {
        internal const string Panel = "NavModAirData", Item = "Itm" + Panel, Dmg = "Dmg", Folder = "navmod/";
        private const string Stock = "ItmNavModFlightDynamics", StockPanel = "NavModFlightDynamics", Mobo = "ItmNavModMobo", Console = "ItmNavStationModsAll";
        private const string Words = "A hot-swappable control module for the Polaris \"Standard Navigation Console\" (PSNC).\n\n"
            + "Reads altitude, climb rate, airspeed, outside pressure and temperature, what the air is made of, and how far the ship is above or below the edge of the air. "
            + "A dash means there is nothing out there to measure. Its ram temperature turns amber just before the air is too hot for an atmosphere scoop. NASA recommends reading it before the dive.";

        private static readonly MethodInfo Register = typeof(DataHandler).GetMethod("BuildDataCO", BindingFlags.Static | BindingFlags.NonPublic);

        /// <summary>When the game has read its data: makes the module, and puts it in the shops. It needs none of the equipment.</summary>
        internal static void Define()
        {
            int sold;
            string why = Make(out sold);
            if (why != null) Plugin.Log.LogWarning("The Air Data module is unavailable: " + why + ".");
            else Plugin.Log.LogInfo("Air Data module made; sold by " + sold + " traders.");
        }

        /// <summary>Null, or why it could not be made.</summary>
        internal static string Make(out int sold)
        {
            sold = 0;
            JsonCOOverlay good, bad;
            Dictionary<string, string> panel;
            Loot every;
            if (DataHandler.dictCOOverlays == null || DataHandler.dictLoot == null || DataHandler.dictGUIPropMaps == null) return "the game's data is not loaded";
            if (!DataHandler.dictCOOverlays.TryGetValue(Stock, out good) || !DataHandler.dictCOOverlays.TryGetValue(Stock + Dmg, out bad)) return "the Flight Dynamics module it is copied from is not in this version of the game";
            if (!DataHandler.dictGUIPropMaps.TryGetValue(StockPanel, out panel)) return "the Flight Dynamics panel's settings are not in this version of the game";
            if (!DataHandler.dictCOs.ContainsKey(good.strCOBase) || !DataHandler.dictCOs.ContainsKey(bad.strCOBase)) return "the module board is not in this version of the game";
            if (Register == null) return "the traders' register is not as it was in this version of the game";
            DataHandler.dictGUIPropMaps[Panel] = new Dictionary<string, string>(panel) { ["strGUIPrefab"] = Panel, ["strGUIPrefabDmg"] = Panel + Dmg };
            Copy(good, "", "NASA Navigation Air Data Module", "Air Data", 280);
            Copy(bad, Dmg, "NASA Navigation Air Data Module (Damaged)", "Air Data (Dmg)", 60);
            // The ship editor's console has one of everything.
            if (DataHandler.dictLoot.TryGetValue(Console, out every) && every != null)
            {
                List<string> all = new List<string>(every.aCOs ?? new string[0]);
                if (!all.Contains(Item + "=1.0x1")) all.Add(Item + "=1.0x1");
                every.aCOs = all.ToArray();
            }
            foreach (KeyValuePair<string, string> l in Availability.NamedShops("airdata")) if (Availability.Add(l)) sold++;
            return null;
        }

        /// <summary>The stock module's overlay again as one of ours. The price is on top of the bare board's, as stock's are.</summary>
        private static void Copy(JsonCOOverlay from, string end, string name, string shortName, int price)
        {
            JsonCOOverlay c = Family.Copy(from);
            foreach (FieldInfo f in typeof(JsonCOOverlay).GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                if (f.Name.StartsWith("map", StringComparison.Ordinal)) f.SetValue(c, null);       // what it has already looked up belongs to the stock module
            c.strName = Item + end;
            c.strNameFriendly = name;
            c.strNameShort = shortName;
            c.strDesc = Words;
            c.strCondLoot = "CNDOL" + Panel + end;
            c.mapGUIPropMaps = new[] { "NavMod", Panel };
            c.mapModeSwitches = new[] { Mobo, Item, Mobo + Dmg, Item + Dmg };
            c.strImg = c.strPortraitImg = Folder + c.strName;
            c.strImgNorm = c.strImg + "n";
            DataHandler.dictCOOverlays[c.strName] = c;
            // NASA's, as the game's own sensors are. The bare board carries Polaris's mark.
            DataHandler.dictLoot[c.strCondLoot] = new Loot { strName = c.strCondLoot, strType = "condition", aCOs = new[] { "-IsPolaris=1.0x1.0", "IsNASA=1.0x1.0", "StatBasePrice=1.0x" + price }, aLoots = new string[0] };
            DataHandler.dictLoot[c.strName] = new Loot { strName = c.strName, strType = "item", aCOs = new[] { c.strName + "=1.0x1" }, aLoots = new string[0] };
            // The traders' register, filled by the game's own step for it. Not GetDataCO, which files a module it does not know under its board's name.
            Register.Invoke(null, new object[] { c.strName, c, null });
        }

        /// <summary>The console holds an Air Data module, a working one or any.</summary>
        internal static bool In(CondOwner nav, bool damagedToo)
        {
            if (nav == null) return false;
            foreach (CondOwner co in nav.GetCOsSafe(true, DataHandler.GetCondTrigger("TIsFitContainerNavMod")))
                if (co != null && co.GetGPMInfo("NavMod", "strGUIPrefab") == Panel && (damagedToo || !co.HasCond("IsDamaged"))) return true;
            return false;
        }
    }
}
