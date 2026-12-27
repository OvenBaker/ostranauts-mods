// The Air Data module as a thing: made as the Flight Plan module is (Chip.cs), from the game's Flight Dynamics module, whose
// panel it can change places with. Its pictures are its own, built into the mod from res/.
using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace FlightPlan
{
    internal static class AirChip
    {
        internal const string Panel = "NavModAirData", Item = "Itm" + Panel;
        private const string Stock = "ItmNavModFlightDynamics", StockPanel = "NavModFlightDynamics", Folder = "navmod/";
        private const string Words = "A hot-swappable control module for the Polaris \"Standard Navigation Console\" (PSNC).\n\n"
            + "Reads altitude, climb rate, airspeed, outside pressure and temperature, what the air is made of, and how far the ship is above or below the edge of the air. "
            + "A dash means there is nothing out there to measure. Polaris recommends reading it before the dive.";

        /// <summary>Makes the module. Null, or why it could not be. Plain code with no Unity in it, so the tests can run it on the game's own data.</summary>
        internal static string Make(bool shops, out int sold)
        {
            sold = 0;
            JsonCOOverlay good, bad;
            Dictionary<string, string> panel;
            if (DataHandler.dictCOOverlays == null || DataHandler.dictLoot == null || DataHandler.dictGUIPropMaps == null) return "the game's data is not loaded";
            if (!DataHandler.dictCOOverlays.TryGetValue(Stock, out good) || !DataHandler.dictCOOverlays.TryGetValue(Stock + Chip.Dmg, out bad)) return "the Flight Dynamics module it is copied from is not in this version of the game";
            if (!DataHandler.dictGUIPropMaps.TryGetValue(StockPanel, out panel)) return "the Flight Dynamics panel's settings are not in this version of the game";
            if (!DataHandler.dictCOs.ContainsKey(good.strCOBase) || !DataHandler.dictCOs.ContainsKey(bad.strCOBase)) return "the module board is not in this version of the game";
            if (Chip.Register == null) return "the traders' register is not as it was in this version of the game";
            DataHandler.dictGUIPropMaps[Panel] = new Dictionary<string, string>(panel) { ["strGUIPrefab"] = Panel, ["strGUIPrefabDmg"] = Panel + Chip.Dmg };
            Wear(Chip.Copy(good, Panel, "", "Polaris Navigation Air Data Module", "Air Data", Words, 280));
            Wear(Chip.Copy(bad, Panel, Chip.Dmg, "Polaris Navigation Air Data Module (Damaged)", "Air Data (Dmg)", Words, 60));
            sold = Chip.Stocked(DataHandler.dictLoot, Item, shops);
            return null;
        }

        private static void Wear(JsonCOOverlay c)
        {
            c.strImg = c.strPortraitImg = Folder + c.strName;
            c.strImgNorm = c.strImg + "n";
        }

        // ------------------------------------------------------------- pictures

        /// <summary>One of our pictures as the file built into the mod, or null for any other.</summary>
        internal static byte[] Picture(string asked)
        {
            if (asked == null || !asked.StartsWith(Folder + Item, StringComparison.Ordinal)) return null;
            using (Stream s = typeof(AirChip).Assembly.GetManifestResourceStream(asked.Substring(Folder.Length)))
            {
                if (s == null) return null;
                byte[] png = new byte[s.Length];
                s.Read(png, 0, png.Length);
                return png;
            }
        }
    }

    /// <summary>The first time the game asks for one of our pictures, put it where the game keeps those it has loaded.</summary>
    [HarmonyPatch(typeof(DataHandler), "LoadPNG", new[] { typeof(string), typeof(bool), typeof(bool) })]
    internal static class AirPictures
    {
        private static void Prefix(string strFileName, bool bNorm)
        {
            try
            {
                Texture2D had;
                if (DataHandler.dictImages == null || (DataHandler.dictImages.TryGetValue(strFileName ?? "", out had) && had != null)) return;
                byte[] png = AirChip.Picture(strFileName);
                if (png == null) return;
                Texture2D t = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                t.LoadImage(png);
                t.filterMode = FilterMode.Point;
                t.wrapMode = TextureWrapMode.Clamp;
                if (bNorm) t = ShaderSetup.NormalPNGtoDXTnm(t);
                t.name = strFileName;
                DataHandler.dictImages[strFileName] = t;
            }
            catch (Exception e) { Report.Once("Loading one of the Air Data module's pictures failed", e); }
        }
    }

    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    internal static class AirChipPatch
    {
        private static void Postfix()
        {
            try
            {
                int sold;
                string why = AirChip.Make(Plugin.Shops.Value, out sold);
                if (why != null) Plugin.Log.LogWarning("The Air Data module is unavailable: " + why + ".");
                else Plugin.Log.LogInfo("Air Data module made; sold at " + sold + " kiosks.");
            }
            catch (Exception e) { Report.Once("Making the Air Data module failed", e); }
        }
    }
}
