// The module as a thing: a copy of the game's Course Plot module under its own name, made when the game has loaded its
// data. It wears the Course Plot module's pictures until it has its own.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace FlightPlan
{
    internal static class Chip
    {
        internal const string Item = "ItmNavModFlightPlan", Panel = "NavModFlightPlan";
        internal const string Dmg = "Dmg";
        private const string Stock = "ItmNavModCoursePlot", StockPanel = "NavModCoursePlot", Mobo = "ItmNavModMobo";
        private const string Words = "A hot-swappable control module for the Polaris \"Standard Navigation Console\" (PSNC).\n\n"
            + "Holds up to ten steps: turns, thruster burns, waits and torch burns. On RUN it stops the ship's spin, then works down the list by the clock. "
            + "It does not know where the ship is, where it is going, or what is in the way. Polaris accepts no liability for arithmetic.";

        /// <summary>Makes the module. Null, or why it could not be. Plain code with no Unity in it, so the tests can run it on the game's own data.</summary>
        internal static string Make(bool shops, out int sold)
        {
            sold = 0;
            Dictionary<string, JsonCOOverlay> all = DataHandler.dictCOOverlays;
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            JsonCOOverlay good, bad;
            Dictionary<string, string> panel;
            if (all == null || loot == null || DataHandler.dictGUIPropMaps == null) return "the game's data is not loaded";
            if (!all.TryGetValue(Stock, out good) || !all.TryGetValue(Stock + Dmg, out bad)) return "the Course Plot module it is copied from is not in this version of the game";
            if (!DataHandler.dictGUIPropMaps.TryGetValue(StockPanel, out panel)) return "the Course Plot panel's settings are not in this version of the game";
            if (!DataHandler.dictCOs.ContainsKey(good.strCOBase) || !DataHandler.dictCOs.ContainsKey(bad.strCOBase)) return "the module board is not in this version of the game";
            if (Register == null) return "the traders' register is not as it was in this version of the game";
            Dictionary<string, string> mine = new Dictionary<string, string>(panel);
            mine["strGUIPrefab"] = Panel;
            mine["strGUIPrefabDmg"] = Panel + Dmg;
            DataHandler.dictGUIPropMaps[Panel] = mine;
            Copy(good, Panel, "", "Polaris Navigation Flight Plan Module", "Flight Plan", Words, 340);
            Copy(bad, Panel, Dmg, "Polaris Navigation Flight Plan Module (Damaged)", "Flight Plan (Dmg)", Words, 70);
            sold = Stocked(loot, Item, shops);
            return null;
        }

        /// <summary>Puts a module in the ship editor's console, which has one of everything, and with shops in the kiosks: how many.</summary>
        internal static int Stocked(Dictionary<string, Loot> loot, string item, bool shops)
        {
            Loot every;
            if (loot.TryGetValue("ItmNavStationModsAll", out every)) every.aCOs = With(every.aCOs, item + "=1.0x1");
            return shops ? Sell(loot, item) : 0;
        }

        internal static readonly MethodInfo Register = typeof(DataHandler).GetMethod("BuildDataCO", BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly MethodInfo Clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>A stock module's overlay again as one of ours: "Itm" and its panel's name. The price is on top of the bare board's, as stock's are.</summary>
        internal static JsonCOOverlay Copy(JsonCOOverlay from, string panel, string end, string name, string shortName, string words, int price)
        {
            JsonCOOverlay c = (JsonCOOverlay)Clone.Invoke(from, null);
            foreach (FieldInfo f in typeof(JsonCOOverlay).GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                if (f.Name.StartsWith("map", StringComparison.Ordinal)) f.SetValue(c, null);       // what it has already looked up belongs to the stock module
            string item = "Itm" + panel;
            c.strName = item + end;
            c.strNameFriendly = name;
            c.strNameShort = shortName;
            c.strDesc = words;
            c.strCondLoot = "CNDOL" + panel + end;
            c.mapGUIPropMaps = new[] { "NavMod", panel };
            c.mapModeSwitches = new[] { Mobo, item, Mobo + Dmg, item + Dmg };
            DataHandler.dictCOOverlays[c.strName] = c;
            DataHandler.dictLoot[c.strCondLoot] = new Loot { strName = c.strCondLoot, strType = "condition", aCOs = new[] { "StatBasePrice=1.0x" + price }, aLoots = new string[0] };
            DataHandler.dictLoot[c.strName] = new Loot { strName = c.strName, strType = "item", aCOs = new[] { c.strName + "=1.0x1" }, aLoots = new string[0] };
            // The traders' register, filled by the game's own step for it. Not GetDataCO, which files a module it does not know under its board's name.
            Register.Invoke(null, new object[] { c.strName, c, null });
            return c;
        }

        /// <summary>Half the visits to any kiosk that stocks the Course Plot module.</summary>
        private static int Sell(Dictionary<string, Loot> loot, string item)
        {
            int sold = 0;
            foreach (KeyValuePair<string, Loot> l in loot)
            {
                if (l.Value == null || !l.Key.StartsWith("ItmSupplyKiosk", StringComparison.Ordinal) || !l.Key.EndsWith("Inv", StringComparison.Ordinal)) continue;
                bool co = Lists(l.Value.aCOs), sub = !co && Lists(l.Value.aLoots);
                if (co) l.Value.aCOs = With(l.Value.aCOs, item + "=0.5x1");
                else if (sub) l.Value.aLoots = With(l.Value.aLoots, item + "=0.5x1");
                else continue;
                sold++;
            }
            return sold;
        }

        private static bool Lists(string[] lines)
        {
            if (lines != null) foreach (string s in lines) if (s != null && s.StartsWith(Stock + "=", StringComparison.Ordinal)) return true;
            return false;
        }

        private static string[] With(string[] lines, string more)
        {
            List<string> all = new List<string>(lines ?? new string[0]);
            if (!all.Contains(more)) all.Add(more);
            return all.ToArray();
        }

        // ------------------------------------------------------------- in a console

        /// <summary>The console holds a working Flight Plan module.</summary>
        internal static bool In(CondOwner nav) { return Has(nav, false); }

        internal static bool Has(CondOwner nav, bool damagedToo) { return Has(nav, Panel, damagedToo); }

        internal static bool Has(CondOwner nav, string panel, bool damagedToo)
        {
            if (nav == null) return false;
            foreach (CondOwner co in nav.GetCOsSafe(true, DataHandler.GetCondTrigger("TIsFitContainerNavMod")))
            {
                if (co == null) continue;
                if (co.GetGPMInfo("NavMod", "strGUIPrefab") == panel && (damagedToo || !co.HasCond("IsDamaged"))) return true;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    internal static class ChipPatch
    {
        private static void Postfix()
        {
            try
            {
                int sold;
                string why = Chip.Make(Plugin.Shops.Value, out sold);
                if (why != null) Plugin.Log.LogWarning("The Flight Plan module is unavailable: " + why + ".");
                else Plugin.Log.LogInfo("Flight Plan module made; sold at " + sold + " kiosks.");
            }
            catch (Exception e) { Report.Once("Making the Flight Plan module failed", e); }
        }
    }
}
