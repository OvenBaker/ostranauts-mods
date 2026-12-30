// The Cruise module as a thing, by Van Hummel: made as the Flight Plan module is (Chip.cs), from the game's Course Plot module, and
// sold beside it, but not by Polaris. Its panel is at the console's lower left, the upper half of the room the torch drive
// or the sensors have on other ships: a stock ship made for air has neither, and nothing there. Its pictures are its own, built
// into the mod from res/.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Torchship.NavMods
{
    internal static class CruiseChip
    {
        internal const string Panel = "NavModCruise", Item = "Itm" + Panel, Dmg = "Dmg";
        private const string Stock = "ItmNavModCoursePlot", Mobo = "ItmNavModMobo", Folder = AirDataChip.Folder;
        internal const string Place = "0|0.2|0.25|0.4";
        private const string Words = "A hot-swappable control module for the Polaris \"Standard Navigation Console\" (PSNC).\n\n"
            + "On ENGAGE it holds the altitude and airspeed the ship has, by thrust alone, and then lets you change them. At speed it brings the nose round to where that takes the least thrust. "
            + "Runs on lift rotors or on gas, whichever the engine mode says. Touch the controls and it lets go. Van Hummel does not say how long a tank of gas will hold a ship up.";

        private static readonly MethodInfo Register = typeof(DataHandler).GetMethod("BuildDataCO", BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly MethodInfo Clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);

        internal static bool In(CondOwner nav, bool damagedToo) { return Chip.Has(nav, Panel, damagedToo); }

        /// <summary>What is a module's own among those made this way: Cruise and Approach.</summary>
        internal struct Board { internal string Panel, Place, Words, Name, Short, Shops; internal int Price, DmgPrice; }

        /// <summary>Makes the module. Null, or why it could not be. Plain code with no Unity in it, so the tests can run it on the game's own data.</summary>
        internal static string Make(out int sold)
        {
            return Make(new Board { Panel = Panel, Place = Place, Words = Words, Name = "Van Hummel Navigation Cruise Module", Short = "Cruise", Price = 380, DmgPrice = 80, Shops = "cruise" }, out sold);
        }

        internal static string Make(Board b, out int sold)
        {
            sold = 0;
            JsonCOOverlay good, bad;
            Loot every;
            if (DataHandler.dictCOOverlays == null || DataHandler.dictLoot == null || DataHandler.dictGUIPropMaps == null) return "the game's data is not loaded";
            if (!DataHandler.dictCOOverlays.TryGetValue(Stock, out good) || !DataHandler.dictCOOverlays.TryGetValue(Stock + Dmg, out bad)) return "the Course Plot module it is copied from is not in this version of the game";
            if (!DataHandler.dictCOs.ContainsKey(good.strCOBase) || !DataHandler.dictCOs.ContainsKey(bad.strCOBase)) return "the module board is not in this version of the game";
            if (Register == null) return "the traders' register is not as it was in this version of the game";
            DataHandler.dictGUIPropMaps[b.Panel] = new Dictionary<string, string> { ["strGUIPrefab"] = b.Panel, ["strGUIPrefabDmg"] = b.Panel + Dmg, ["strDefaultPos"] = b.Place };
            Copy(b, good, "", b.Name, b.Short, b.Price);
            Copy(b, bad, Dmg, b.Name + " (Damaged)", b.Short + " (Dmg)", b.DmgPrice);
            foreach (KeyValuePair<string, string> l in Availability.NamedShops(b.Shops)) if (Availability.Add(l)) sold++;
            // The ship editor's console has one of everything.
            if (DataHandler.dictLoot.TryGetValue("ItmNavStationModsAll", out every)) every.aCOs = Chip.With(every.aCOs, "Itm" + b.Panel + "=1.0x1");
            return null;
        }

        /// <summary>The stock module's overlay again as one of ours. The price is on top of the bare board's, as stock's are.</summary>
        private static void Copy(Board b, JsonCOOverlay from, string end, string name, string shortName, int price)
        {
            string item = "Itm" + b.Panel;
            JsonCOOverlay c = (JsonCOOverlay)Clone.Invoke(from, null);
            foreach (FieldInfo f in typeof(JsonCOOverlay).GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                if (f.Name.StartsWith("map", StringComparison.Ordinal)) f.SetValue(c, null);       // what it has already looked up belongs to the stock module
            c.strName = item + end;
            c.strNameFriendly = name;
            c.strNameShort = shortName;
            c.strDesc = b.Words;
            c.strImg = c.strPortraitImg = Folder + c.strName;
            c.strImgNorm = c.strImg + "n";
            c.strCondLoot = "CNDOL" + b.Panel + end;
            c.mapGUIPropMaps = new[] { "NavMod", b.Panel };
            c.mapModeSwitches = new[] { Mobo, item, Mobo + Dmg, item + Dmg };
            DataHandler.dictCOOverlays[c.strName] = c;
            // The bare board carries Polaris's mark. The game has none for Van Hummel or Testudo.
            DataHandler.dictLoot[c.strCondLoot] = new Loot { strName = c.strCondLoot, strType = "condition", aCOs = new[] { "-IsPolaris=1.0x1.0", "StatBasePrice=1.0x" + price }, aLoots = new string[0] };
            DataHandler.dictLoot[c.strName] = new Loot { strName = c.strName, strType = "item", aCOs = new[] { c.strName + "=1.0x1" }, aLoots = new string[0] };
            Register.Invoke(null, new object[] { c.strName, c, null });     // the traders' register, as in Chip.cs
        }
    }

    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    internal static class CruiseChipPatch
    {
        private static void Postfix()
        {
            try
            {
                int sold;
                string why = CruiseChip.Make(out sold);
                if (why != null) Plugin.Log.LogWarning("The Cruise module is unavailable: " + why + ".");
                else Plugin.Log.LogInfo("Cruise module made; sold by " + sold + " traders.");
            }
            catch (Exception e) { Report.Once("Making the Cruise module failed", e); }
        }
    }
}
