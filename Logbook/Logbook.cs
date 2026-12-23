// Logbook: the nav console remembers where you have been.
// The game already records, for every ship and station, when you first docked or came aboard and
// when you were last aboard. Nothing shows it. This adds a short note beside the target's ID in the
// nav console's readout: when you were last aboard, or that you docked but never went aboard. It
// only appears once the target is identified, as the other identity lines do.
//
// It also carries corrections to the nav console's own behaviour:
//  - Tracking Mode holds what it is tracking while the map looks ahead in time (stock 1.1.0.4 loses it).
//  - The DUHRT tomographer module no longer throws when a wreck or station is targeted (stock 1.1.0.13).
using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using Ostranauts.ShipGUIs.Utilities;

namespace Logbook
{
    [BepInPlugin(Guid, "Logbook", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.logbook";
        public const string Version = "0.2.4";
        private const string OldTraceDefault = "Backpack,ItmTV,WristPDA";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, TrackAhead;
        internal static ConfigEntry<string> TraceMade;
        private static readonly System.Collections.Generic.HashSet<string> Reported = new System.Collections.Generic.HashSet<string>();

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "Show when you were last aboard a target in the nav console's target readout.");
            TrackAhead = Config.Bind("Fixes", "TrackingLookAhead", true, "Tracking Mode keeps the tracked ship, station or target in view while the nav map looks ahead in time. The game (1.1.0.4) follows where it is now while drawing it where it will be, so it slides off the map. Off = the game's own behaviour.");
            TraceMade = Config.Bind("Debug", "TraceMade", "", "For chasing duplicated items. Whenever the game makes a new item whose kind contains one of these comma-separated fragments (not when it loads one from a save, and not when an item only changes form, such as a TV changing channel), the log records what made it, for example Backpack,ItmTV,WristPDA. Empty = off.");
            // Up to 0.2.2 the trace was on by default with these kinds. A config still holding that old default is switched off.
            if (TraceMade.Value == OldTraceDefault)
            {
                TraceMade.Value = "";
                Config.Save();
            }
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

    /// <summary>
    /// Stock bug, read in 1.1.0.13. The DUHRT tomographer module reads the target's make-up as an asteroid's, but the map
    /// holds distant wrecks and stations in the same way. Those have no asteroid blueprint, and it throws, once for each one
    /// targeted, leaving the last asteroid's figures up and the rest of that update undone. Here it shows its blank page instead.
    /// </summary>
    [HarmonyPatch(typeof(NavModDuhrt), "UpdateUI")]
    internal static class TomographerGuard
    {
        private static readonly MethodInfo Blank = AccessTools.Method(typeof(NavModDuhrt), "Reset");

        private static bool Prefix(NavModDuhrt __instance)
        {
            try
            {
                var target = GUIOrbitDraw.CrossHairTarget;
                if (Blank == null || target == null || target.stellarObj == null || HasMakeUp(target.stellarObj.strLoot)) return true;
                Blank.Invoke(__instance, null);
                return false;
            }
            catch (Exception e) { Plugin.Once("Guarding the tomographer failed", e); return true; }
        }

        internal static bool HasMakeUp(string blueprint)
        {
            JsonAsteroidClusterBlueprint found;
            return blueprint != null && DataHandler.dictAsteroidClusterBlueprints != null && DataHandler.dictAsteroidClusterBlueprints.TryGetValue(blueprint, out found) && found != null;
        }
    }

    /// <summary>
    /// Stock bug, seen in 1.1.0.4. With the map looking ahead in time, everything is drawn where it will be,
    /// but Tracking Mode goes on following where its subject is now: a free ship at its present position, a
    /// station at its present place round its planet. The further ahead the map looks, the further the
    /// subject sits from the centre, until it is off the map. (The game can place a point at its future
    /// position, and does for a target clicked on the map while looking ahead; it never does for the
    /// tracked one.)
    ///
    /// The correction is to the view only. Each frame it works out how far the subject's future position
    /// is from the one the game will follow, and carries that in the map's own follow offset, which is the
    /// same offset the pan keys move. Nothing about the target, the readouts or a plotted course changes.
    /// </summary>
    [HarmonyPatch(typeof(GUIOrbitDraw), "Update")]
    internal static class TrackingLookAhead
    {
        private sealed class Held { public double X, Y; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GUIOrbitDraw, Held> Maps = new System.Runtime.CompilerServices.ConditionalWeakTable<GUIOrbitDraw, Held>();
        private static readonly FieldInfo Epoch = AccessTools.Field(typeof(GUIOrbitDraw), "dEpoch");

        private static void Prefix(GUIOrbitDraw __instance)
        {
            try
            {
                if (__instance == null || Epoch == null) return;
                Held held = Maps.GetOrCreateValue(__instance);
                double x = 0.0, y = 0.0;
                NavPOI subject = __instance.follow;
                if (Plugin.TrackAhead.Value && subject != null && !(subject.fTargetFuture > 0.0))
                {
                    double shown = (double)Epoch.GetValue(__instance);
                    double ahead = shown - StarSystem.fEpoch;
                    if (ahead > 1.0)
                    {
                        // What the game is about to follow: it moves the subject to the shown time first, which
                        // carries a planet (and a station's planet) forward but not a ship or a station's own orbit.
                        subject.UpdateTime(shown);
                        double followedX, followedY, futureX, futureY;
                        subject.GetSXY(out followedX, out followedY);
                        subject.fTargetFuture = ahead;
                        try { subject.GetSXY(out futureX, out futureY); }
                        finally { subject.fTargetFuture = 0.0; }
                        x = futureX - followedX;
                        y = futureY - followedY;
                        if (double.IsNaN(x) || double.IsNaN(y) || double.IsInfinity(x) || double.IsInfinity(y)) { x = 0.0; y = 0.0; }
                    }
                }
                __instance.dFollowOffsetSX += x - held.X;
                __instance.dFollowOffsetSY += y - held.Y;
                held.X = x;
                held.Y = y;
            }
            catch (Exception e) { Plugin.Once("Keeping the tracked target in view failed", e); }
        }

        /// <summary>Turning the Tracking Mode knob clears the map's follow offset, ours included.</summary>
        internal static void Cleared(GUIOrbitDraw map)
        {
            Held held;
            if (map != null && Maps.TryGetValue(map, out held)) { held.X = 0.0; held.Y = 0.0; }
        }
    }

    [HarmonyPatch(typeof(NavModDisplayControls), "SetFollow")]
    internal static class TrackingKnobTurned
    {
        private static readonly FieldInfo Map = AccessTools.Field(typeof(NavModBase), "_guiOrbitDraw");

        private static void Postfix(NavModDisplayControls __instance)
        {
            try { if (Map != null) TrackingLookAhead.Cleared(Map.GetValue(__instance) as GUIOrbitDraw); }
            catch (Exception e) { Plugin.Once("Tracking knob follow-up failed", e); }
        }
    }

    /// <summary>
    /// Debug aid. Items were being duplicated (a tote, wrist PDAs, earlier TVs) with no error logged. This
    /// records every new item of the kinds named in TraceMade as it is made, with the chain of calls that
    /// made it, so one repeat of the fault names the code responsible. Items read back from a save are skipped, and so
    /// are mode switches, which keep the old item's id. Off unless TraceMade names some kinds.
    /// </summary>
    [HarmonyPatch(typeof(DataHandler), "GetCondOwner", new[] { typeof(string), typeof(string), typeof(string), typeof(bool), typeof(string), typeof(JsonCondOwnerSave), typeof(string), typeof(UnityEngine.Transform) })]
    internal static class MadeTrace
    {
        private static void Postfix(string strCO, JsonCondOwnerSave jcos, string strIDOld, CondOwner __result)
        {
            try
            {
                string want = Plugin.TraceMade.Value;
                if (string.IsNullOrEmpty(want) || strCO == null || jcos != null || CrewSim.coPlayer == null) return;
                // A mode switch (Interaction's loot mode switch: a TV changing channel, for one) remakes the item under its
                // old id. That is not a new item.
                if (strIDOld != null && __result != null && __result.strID == strIDOld) return;
                if (MadeElsewhere.Depth > 0) return;              // a person or an AI ship being made: their kit, not the fault
                bool hit = false;
                foreach (string part in want.Split(','))
                    if (part.Trim().Length > 0 && strCO.IndexOf(part.Trim(), StringComparison.OrdinalIgnoreCase) >= 0) { hit = true; break; }
                if (!hit) return;
                if (__result != null && __result.ship != null && !Ours(__result.ship)) return;
                string[] lines = Environment.StackTrace.Split('\n');
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                int shown = 0;
                string last = null;
                foreach (string line in lines)
                {
                    string t = line.Trim();
                    if (t.Length == 0 || t.Contains("MadeTrace") || t.Contains("System.Environment") || t.Contains("DMD<") && t.Contains("GetCondOwner")) continue;
                    int cut = t.IndexOf(" [0x", StringComparison.Ordinal);            // the IL offset and module hash say nothing here
                    if (cut > 0) t = t.Substring(0, cut);
                    if (t == last) continue;                                          // Loot.GetCOLoot calls itself once per loot level
                    last = t;
                    sb.Append("\n    ").Append(t.Length > 150 ? t.Substring(0, 150) : t);
                    if (++shown >= 10) break;
                }
                Plugin.Log.LogInfo("MADE " + strCO + " id " + (__result != null ? __result.strID : "?") + (strIDOld != null ? " (old id " + strIDOld + ")" : "") + " at " + StarSystem.fEpoch.ToString("0") + sb);
            }
            catch (Exception e) { Plugin.Once("Tracing a new item failed", e); }
        }

        /// <summary>The player's own ship, or one docked with it (the player's ship is the one they are aboard, or one they own).</summary>
        private static bool Ours(Ship ship)
        {
            CondOwner player = CrewSim.coPlayer;
            if (player == null || ship == null) return true;
            if (ship == player.ship || (ship.strRegID != null && player.OwnsShip(ship.strRegID))) return true;
            try { return player.ship != null && player.ship.IsDockedWith(ship); }
            catch (Exception) { return true; }
        }
    }

    /// <summary>
    /// Counts the game's calls that make people and AI ships (PersonSpec.MakeCondOwner, the AIShip constructors and
    /// AIShip.AddCrew). While any is running, MadeTrace stays quiet: the kit a new NPC or an AI ship's crew is
    /// given is not what the duplication question is about. A finalizer takes the count down even if the call fails.
    /// </summary>
    [HarmonyPatch]
    internal static class MadeElsewhere
    {
        internal static int Depth;

        private static System.Collections.Generic.IEnumerable<MethodBase> TargetMethods()
        {
            MethodInfo person = AccessTools.Method(typeof(PersonSpec), "MakeCondOwner");
            if (person != null) yield return person;
            Type ai = AccessTools.TypeByName("Ostranauts.Ships.AIPilots.AIShip");
            if (ai == null) yield break;
            foreach (ConstructorInfo c in ai.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)) yield return c;
            foreach (MethodInfo m in ai.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                if (m.Name == "AddCrew") yield return m;
        }

        private static void Prefix() { Depth++; }

        private static Exception Finalizer(Exception __exception)
        {
            if (Depth > 0) Depth--;
            return __exception;
        }
    }
}
