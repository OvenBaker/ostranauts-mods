// Paperwork: the nav console's "DON'T CRASH" sheet is a real piece of paper.
// In the stock game the quick-reference sheet pinned to the nav console screen can only be
// flipped up or down. Here it is an item kept in the console's own storage: take it out to read
// it, pocket it, bin it. The pinned sheet on the screen shows only while the console holds one.
// A new game's starting ship comes with one; no other console gets one.
// Polaris nav manuals fit in the console's storage too.
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Paperwork
{
    [BepInPlugin(Guid, "Paperwork", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.paperwork";
        public const string Version = "0.1.1";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;
        private static readonly HashSet<string> Reported = new HashSet<string>();
        private float next;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "The nav console's DON'T CRASH sheet is an item in the console's storage, and only shows on the screen while it is there. A new game's starting ship has one.");
            new Harmony(Guid).PatchAll();
            Log.LogInfo("Paperwork " + Version + " loaded.");
        }

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 5f;
            if (!Enabled.Value || !Note.Made) return;
            try { Note.Sweep(); }
            catch (Exception e) { Once("Filing the nav notes failed", e); }
        }

        internal static void Once(string what, Exception e)
        {
            if (Reported.Add(what)) Log.LogError(what + ": " + e);
        }
    }

    internal static class Note
    {
        internal const string Item = "ItmNavNoteDontCrash";
        internal const string Sheet = "OneSheetNavNoteDontCrash";
        internal const string Picture = "manuals/DON'T CRASH/000.png";
        internal static bool Made;
        private static CondTrigger navs, notes;

        private static T Copy<T>(T of) where T : class
        {
            return (T)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(of, null);
        }

        internal static void Make()
        {
            if (Made || DataHandler.dictCOs == null || DataHandler.dictCTs == null || DataHandler.dictGUIPropMaps == null) return;
            try
            {
                JsonCondOwner like;
                if (!DataHandler.dictCOs.TryGetValue("ItmDecorPoster00Loose", out like) || like == null) return;
                JsonCondOwner note = Copy(like);
                note.strName = Item;
                note.strNameFriendly = "Note: DON'T CRASH";
                note.strNameShort = "Note";
                note.strDesc = "The quick-reference sheet that comes taped to a Polaris nav console. Somebody has underlined the title twice.";
                List<string> conds = new List<string>();
                foreach (string c in like.aStartingConds ?? new string[0])
                {
                    if (c == null || c.StartsWith("IsDecor", StringComparison.Ordinal) || c.StartsWith("IsClue=", StringComparison.Ordinal)
                        || c.StartsWith("StatBasePrice=", StringComparison.Ordinal) || c.StartsWith("StatInstall", StringComparison.Ordinal)
                        || c.StartsWith("StatUninstall", StringComparison.Ordinal)) continue;
                    conds.Add(c);
                }
                conds.Add("StatBasePrice=1.0x1");
                conds.Add("IsPolarisNavManual=1.0x1.0");        // what lets it into the console's storage
                note.aStartingConds = conds.ToArray();
                note.mapGUIPropMaps = new[] { "Panel OneSheet", Sheet };
                note.aInteractions = new[] { "GUIOneSheetInspect", "DropItem", "DropItemStack", "PickupItem", "PickupItemStack" };
                DataHandler.dictCOs[Item] = note;

                DataHandler.dictGUIPropMaps[Sheet] = new Dictionary<string, string>
                {
                    { "strGUIPrefab", "GUIOneSheet" }, { "strFriendlyName", "DON'T CRASH" },
                    { "strGUIPrefabRight", null }, { "strGUIPrefabLeft", null }, { "strGUIPrefabUp", null }, { "strGUIPrefabDown", null },
                    { "strPNG", Picture },
                };

                if (DataHandler.dictGUIPropMapUnparsed != null)
                    DataHandler.dictGUIPropMapUnparsed[Sheet] = new JsonGUIPropMap
                    {
                        strName = Sheet,
                        dictGUIPropMap = new[] { "strGUIPrefab", "GUIOneSheet", "strFriendlyName", "DON'T CRASH", "strGUIPrefabRight", null,
                            "strGUIPrefabLeft", null, "strGUIPrefabUp", null, "strGUIPrefabDown", null, "strPNG", Picture },
                    };

                // The console's storage takes nav modules; it now also takes Polaris nav paperwork.
                CondTrigger fit;
                if (DataHandler.dictCTs.TryGetValue("TIsFitContainerNavMod", out fit) && fit != null)
                {
                    List<string> reqs = new List<string>(fit.aReqs ?? new string[0]);
                    if (!reqs.Contains("IsPolarisNavManual")) reqs.Add("IsPolarisNavManual");
                    fit.aReqs = reqs.ToArray();
                }
                Made = true;
                Plugin.Log.LogInfo("Defined the DON'T CRASH note; nav consoles store nav paperwork.");
            }
            catch (Exception e) { Plugin.Once("Defining the note failed", e); }
        }

        internal static bool Holds(CondOwner nav)
        {
            if (nav == null) return false;
            if (notes == null) notes = new CondTrigger("PwNotes", new[] { "IsPolarisNavManual" }, null, null, null);
            foreach (CondOwner co in nav.GetCOs(true, notes))
                if (co != null && co.strCODef == Item) return true;
            return false;
        }

        /// <summary>Set when a new game starts: the starting ship's console gets its sheet once.</summary>
        internal static bool NewGame;
        internal static float StartedAt;

        /// <summary>A new game's starting ship gets the sheet in its nav console's storage. Nothing else does.</summary>
        internal static void Sweep()
        {
            if (!NewGame) return;
            // Only the opening minutes of a new game: a save loaded later in the session is left alone.
            if (Time.unscaledTime - StartedAt > 300f) { NewGame = false; return; }
            CondOwner player = CrewSim.coPlayer;
            List<Ship> ships = CrewSim.GetAllLoadedShips();
            if (player == null || ships == null) return;
            if (navs == null) navs = new CondTrigger("PwNavs", new[] { "IsNavStation", "IsInstalled" }, null, null, null);
            bool filed = false;
            foreach (Ship ship in ships)
            {
                if (ship == null || ship.strRegID == null || !player.OwnsShip(ship.strRegID)) continue;
                foreach (CondOwner nav in ship.GetCOs(navs, true, false, true))
                {
                    if (nav == null) continue;
                    if (Holds(nav)) { filed = true; continue; }
                    CondOwner note = DataHandler.GetCondOwner(Item);
                    if (note == null) continue;
                    if (nav.AddCO(note, false, false, true) != null) { note.Destroy(); continue; }
                    filed = true;
                }
            }
            if (filed) NewGame = false;
        }
    }

    [HarmonyPatch(typeof(CrewSim), "StartNewGame", new[] { typeof(string), typeof(string) })]
    internal static class Started
    {
        private static void Prefix() { Note.NewGame = true; Note.StartedAt = Time.unscaledTime; }
    }

    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    internal static class DataRead
    {
        private static void Postfix() { Note.Make(); }
    }

    /// <summary>The pinned sheet shows on the nav screen only while the console holds it.</summary>
    [HarmonyPatch(typeof(GUIOrbitDraw), "Init")]
    internal static class PinnedSheet
    {
        private static readonly FieldInfo Button = AccessTools.Field(typeof(GUIOrbitDraw), "btnNote");
        private static readonly FieldInfo Open = AccessTools.Field(typeof(GUIOrbitDraw), "bNoteOpen");

        private static void Postfix(GUIOrbitDraw __instance, CondOwner coSelf)
        {
            try
            {
                if (!Plugin.Enabled.Value || !Note.Made || Button == null) return;
                Button btn = Button.GetValue(__instance) as Button;
                if (btn == null) return;
                bool show = Note.Holds(coSelf);
                btn.gameObject.SetActive(show);
                if (!show && Open != null) Open.SetValue(__instance, false);
            }
            catch (Exception e) { Plugin.Once("Showing the pinned sheet failed", e); }
        }
    }
}
