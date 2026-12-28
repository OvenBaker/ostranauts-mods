// The Cruise module as a thing: made as the Flight Plan module is (Chip.cs), from the game's Course Plot module, and sold beside
// it. Its panel is at the console's lower left, the upper half of the room the torch drive
// or the sensors have on other ships: a stock ship made for air has neither, and nothing there. Its pictures are its own, built
// into the mod from res/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FlightPlan
{
    internal static class CruiseChip
    {
        internal const string Panel = "NavModCruise", Item = "Itm" + Panel, Dmg = "Dmg";
        private const string Stock = "ItmNavModCoursePlot", Mobo = "ItmNavModMobo", Folder = "navmod/";
        internal const string Place = "0|0.2|0.25|0.4";
        private const string Words = "A hot-swappable control module for the Polaris \"Standard Navigation Console\" (PSNC).\n\n"
            + "On ENGAGE it holds the altitude and airspeed the ship has, by thrust alone, and then lets you change them. At speed it brings the nose round to where that takes the least thrust. "
            + "Runs on lift rotors or on gas, whichever the engine mode says. Touch the controls and it lets go. Polaris does not say how long a tank of gas will hold a ship up.";

        private static readonly MethodInfo Register = typeof(DataHandler).GetMethod("BuildDataCO", BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly MethodInfo Clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);

        internal static bool In(CondOwner nav, bool damagedToo) { return Chip.Has(nav, Panel, damagedToo); }

        /// <summary>Makes the module. Null, or why it could not be. Plain code with no Unity in it, so the tests can run it on the game's own data.</summary>
        internal static string Make(out int sold)
        {
            sold = 0;
            JsonCOOverlay good, bad;
            Loot every;
            if (DataHandler.dictCOOverlays == null || DataHandler.dictLoot == null || DataHandler.dictGUIPropMaps == null) return "the game's data is not loaded";
            if (!DataHandler.dictCOOverlays.TryGetValue(Stock, out good) || !DataHandler.dictCOOverlays.TryGetValue(Stock + Dmg, out bad)) return "the Course Plot module it is copied from is not in this version of the game";
            if (!DataHandler.dictCOs.ContainsKey(good.strCOBase) || !DataHandler.dictCOs.ContainsKey(bad.strCOBase)) return "the module board is not in this version of the game";
            if (Register == null) return "the traders' register is not as it was in this version of the game";
            DataHandler.dictGUIPropMaps[Panel] = new Dictionary<string, string> { ["strGUIPrefab"] = Panel, ["strGUIPrefabDmg"] = Panel + Dmg, ["strDefaultPos"] = Place };
            Copy(good, "", "Polaris Navigation Cruise Module", "Cruise", 380);
            Copy(bad, Dmg, "Polaris Navigation Cruise Module (Damaged)", "Cruise (Dmg)", 80);
            sold = Chip.Sell(DataHandler.dictLoot, Item);
            // The ship editor's console has one of everything.
            if (DataHandler.dictLoot.TryGetValue("ItmNavStationModsAll", out every)) every.aCOs = Chip.With(every.aCOs, Item + "=1.0x1");
            return null;
        }

        /// <summary>The stock module's overlay again as one of ours. The price is on top of the bare board's, as stock's are.</summary>
        private static void Copy(JsonCOOverlay from, string end, string name, string shortName, int price)
        {
            JsonCOOverlay c = (JsonCOOverlay)Clone.Invoke(from, null);
            foreach (FieldInfo f in typeof(JsonCOOverlay).GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                if (f.Name.StartsWith("map", StringComparison.Ordinal)) f.SetValue(c, null);       // what it has already looked up belongs to the stock module
            c.strName = Item + end;
            c.strNameFriendly = name;
            c.strNameShort = shortName;
            c.strDesc = Words;
            c.strImg = c.strPortraitImg = Folder + c.strName;
            c.strImgNorm = c.strImg + "n";
            c.strCondLoot = "CNDOL" + Panel + end;
            c.mapGUIPropMaps = new[] { "NavMod", Panel };
            c.mapModeSwitches = new[] { Mobo, Item, Mobo + Dmg, Item + Dmg };
            DataHandler.dictCOOverlays[c.strName] = c;
            DataHandler.dictLoot[c.strCondLoot] = new Loot { strName = c.strCondLoot, strType = "condition", aCOs = new[] { "StatBasePrice=1.0x" + price }, aLoots = new string[0] };
            DataHandler.dictLoot[c.strName] = new Loot { strName = c.strName, strType = "item", aCOs = new[] { c.strName + "=1.0x1" }, aLoots = new string[0] };
            Register.Invoke(null, new object[] { c.strName, c, null });     // the traders' register, as in Chip.cs
        }

        /// <summary>One of our pictures as the file built into the mod, or null for any other.</summary>
        internal static byte[] Picture(string asked)
        {
            if (asked == null || !asked.StartsWith(Folder + Item, StringComparison.Ordinal)) return null;
            using (Stream s = typeof(CruiseChip).Assembly.GetManifestResourceStream(asked.Substring(Folder.Length)))
            {
                if (s == null) return null;
                byte[] png = new byte[s.Length];
                s.Read(png, 0, png.Length);
                return png;
            }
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
                else Plugin.Log.LogInfo("Cruise module made; sold at " + sold + " kiosks.");
            }
            catch (Exception e) { Report.Once("Making the Cruise module failed", e); }
        }
    }

    /// <summary>The first time the game asks for one of our pictures, put it where the game keeps those it has loaded.</summary>
    [HarmonyPatch(typeof(DataHandler), "LoadPNG", new[] { typeof(string), typeof(bool), typeof(bool) })]
    internal static class CruisePictures
    {
        private static void Prefix(string strFileName, bool bNorm)
        {
            try
            {
                Texture2D had;
                if (DataHandler.dictImages == null || (DataHandler.dictImages.TryGetValue(strFileName ?? "", out had) && had != null)) return;
                byte[] png = CruiseChip.Picture(strFileName);
                if (png == null) return;
                Texture2D t = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                t.LoadImage(png);
                t.filterMode = FilterMode.Point;
                t.wrapMode = TextureWrapMode.Clamp;
                if (bNorm) t = ShaderSetup.NormalPNGtoDXTnm(t);
                t.name = strFileName;
                DataHandler.dictImages[strFileName] = t;
            }
            catch (Exception e) { Report.Once("Loading one of the Cruise module's pictures failed", e); }
        }
    }
}
