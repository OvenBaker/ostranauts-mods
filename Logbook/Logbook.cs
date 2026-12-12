// Logbook: the nav console remembers where you have been.
// The game already records, for every ship and station, when you first docked or came aboard and
// when you were last aboard. Nothing shows it. This adds one line to the nav console's target
// readout, under the ship's identity lines: when you were last aboard, or that you docked but never
// went aboard. It only appears once the target is identified, as the other identity lines do.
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
        public const string Version = "0.1.0";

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

    /// <summary>Adds the visit line to the target readout just before it is drawn.</summary>
    [HarmonyPatch(typeof(NavModTargetData), "ApplyText")]
    internal static class VisitLine
    {
        private const string Pre = "<color=orange>V: ", Post = "</color>";
        private static readonly FieldInfo TempData = AccessTools.Field(typeof(NavModTargetData), "tempData");
        private static readonly FieldInfo Index = AccessTools.Field(typeof(NavModTargetData), "_dataIndex");
        private static FieldInfo linePre, lineData;
        private static MethodInfo setData;

        private static void Prefix(NavModTargetData __instance)
        {
            try
            {
                if (!Plugin.Enabled.Value || __instance == null || TempData == null || Index == null) return;
                Array lines = TempData.GetValue(__instance) as Array;
                if (lines == null) return;
                int used = (int)Index.GetValue(__instance);
                if (used >= lines.Length) return;        // no room: the readout is full

                Type dto = lines.GetType().GetElementType();
                if (linePre == null)
                {
                    linePre = AccessTools.Field(dto, "Pre");
                    lineData = AccessTools.Field(dto, "Data");
                    setData = AccessTools.Method(dto, "SetData", new[] { typeof(string), typeof(string), typeof(string) });
                }
                if (linePre == null || lineData == null || setData == null) return;

                // Only for an identified ship: its identity lines are there and its ID is not "?".
                int after = -1;
                bool identified = false;
                for (int i = 0; i < used; i++)
                {
                    object line = lines.GetValue(i);
                    string pre = line == null ? null : linePre.GetValue(line) as string;
                    if (pre == null) continue;
                    if (pre.StartsWith(Pre, StringComparison.Ordinal)) return;     // already added
                    if (pre.StartsWith("<color=orange>I: ", StringComparison.Ordinal))
                        identified = (lineData.GetValue(line) as string) != "?";
                    if (pre.StartsWith("<color=orange>", StringComparison.Ordinal) && pre.Length > 15 && pre[15] == ':' && "INCMDF".IndexOf(pre[14]) >= 0)
                        after = i;
                }
                if (!identified || after < 0) return;

                var poi = GUIOrbitDraw.CrossHairTarget;
                Ship ship = poi != null ? poi.Ship : null;
                string text = Describe(ship);
                if (text == null) return;

                // Open a slot under the identity lines with the spare entry at the end.
                object spare = lines.GetValue(used);
                for (int i = used; i > after + 1; i--) lines.SetValue(lines.GetValue(i - 1), i);
                lines.SetValue(spare, after + 1);
                setData.Invoke(spare, new object[] { Pre, text, Post });
                Index.SetValue(__instance, used + 1);
            }
            catch (Exception e) { Plugin.Once("Adding the visit line failed", e); }
        }

        internal static string Describe(Ship ship)
        {
            if (ship == null || ship.bDestroyed) return null;
            CondOwner player = CrewSim.coPlayer;
            if (player != null && player.ship == ship) return "Aboard now";
            double first = ship.fFirstVisit, last = ship.fLastVisit;
            if (last > 0.0) return "Aboard " + Ago(StarSystem.fEpoch - last) + " ago";
            if (last < 0.0 || first > 0.0) return "Docked, never aboard";
            return "No record";
        }

        private static string Ago(double seconds)
        {
            if (seconds < 0.0) seconds = 0.0;
            double hours = seconds / 3600.0;
            if (hours < 1.0) return Math.Max(1, (int)(seconds / 60.0)) + "m";
            if (hours < 48.0) return (int)hours + "h";
            double days = hours / 24.0;
            if (days < 60.0) return (int)days + "d " + (int)(hours % 24.0) + "h";
            return (int)days + "d";
        }
    }
}
