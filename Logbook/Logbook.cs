// Logbook: the nav console remembers where you have been.
// The game already records, for every ship and station, when you first docked or came aboard and
// when you were last aboard. Nothing shows it. This adds a short note beside the target's ID in the
// nav console's readout: when you were last aboard, or that you docked but never went aboard. It
// only appears once the target is identified, as the other identity lines do.
using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;

namespace Logbook
{
    [BepInPlugin(Guid, "Logbook", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.logbook";
        public const string Version = "0.1.2";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;
        private static readonly System.Collections.Generic.HashSet<string> Reported = new System.Collections.Generic.HashSet<string>();

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "Show when you were last aboard a target in the nav console's target readout.");
            new Harmony(Guid).PatchAll();
            Log.LogInfo("Logbook " + Version + " loaded.");
        }

        internal static void Once(string what, Exception e)
        {
            if (Reported.Add(what)) Log.LogError(what + ": " + e);
        }
    }

    /// <summary>
    /// Adds the visit note to the end of the target's ID line, just before the readout is drawn.
    /// The readout has no spare line, and an ID is short enough to leave room beside it.
    /// </summary>
    [HarmonyPatch(typeof(NavModTargetData), "ApplyText")]
    internal static class VisitNote
    {
        private const string IdLine = "<color=orange>I: ";
        private static readonly FieldInfo TempData = AccessTools.Field(typeof(NavModTargetData), "tempData");
        private static readonly FieldInfo Index = AccessTools.Field(typeof(NavModTargetData), "_dataIndex");
        private static FieldInfo linePre, lineData, linePost;

        private static void Prefix(NavModTargetData __instance)
        {
            try
            {
                if (!Plugin.Enabled.Value || __instance == null || TempData == null || Index == null) return;
                Array lines = TempData.GetValue(__instance) as Array;
                if (lines == null) return;
                int used = Math.Min((int)Index.GetValue(__instance), lines.Length);

                Type dto = lines.GetType().GetElementType();
                if (linePre == null)
                {
                    linePre = AccessTools.Field(dto, "Pre");
                    lineData = AccessTools.Field(dto, "Data");
                    linePost = AccessTools.Field(dto, "Post");
                }
                if (linePre == null || lineData == null || linePost == null) return;

                for (int i = 0; i < used; i++)
                {
                    object line = lines.GetValue(i);
                    string pre = line == null ? null : linePre.GetValue(line) as string;
                    if (pre == null || !pre.StartsWith(IdLine, StringComparison.Ordinal)) continue;
                    if ((lineData.GetValue(line) as string) == "?") return;          // not identified yet
                    string post = linePost.GetValue(line) as string ?? "";
                    if (post.IndexOf(Mark, StringComparison.Ordinal) >= 0) return;    // already added
                    var poi = GUIOrbitDraw.CrossHairTarget;
                    string note = Describe(poi != null ? poi.Ship : null);
                    if (note == null) return;
                    linePost.SetValue(line, post + " " + Mark + note + "</color>");
                    return;
                }
            }
            catch (Exception e) { Plugin.Once("Adding the visit note failed", e); }
        }

        private const string Mark = "<color=#9AA0A6>";

        /// <summary>A tag short enough to sit beside the ID: [3d], [5h], [docked], [here]; null for no record.</summary>
        internal static string Describe(Ship ship)
        {
            if (ship == null || ship.bDestroyed) return null;
            CondOwner player = CrewSim.coPlayer;
            if (player != null && player.ship == ship) return "[here]";
            double first = ship.fFirstVisit, last = ship.fLastVisit;
            if (last > 0.0)
            {
                double hours = Math.Max(0.0, StarSystem.fEpoch - last) / 3600.0;
                return hours < 24.0 ? "[" + Math.Max(1, (int)hours) + "h]" : "[" + (int)(hours / 24.0) + "d]";
            }
            if (last < 0.0 || first > 0.0) return "[docked]";
            return null;
        }
    }
}
