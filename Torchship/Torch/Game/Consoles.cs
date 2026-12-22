using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Ostranauts.Ships;
using Ostranauts.Ships.AIPilots;
using Ostranauts.ShipGUIs.NavStation;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Drag = Ostranauts.ShipGUIs.NavStation.Draggable;

namespace Torchship
{
    /// <summary>
    /// The nav console with several panels, in use. The game keeps one panel object for each kind of module and one layout;
    /// here the console keeps a layout for each panel (ConsoleModel.LayoutMap) and which one is in view, and each chip keeps
    /// which panel it is on. All of them are property maps, which the game saves and carries through every change of form.
    ///
    /// A chip's map names the console it was mounted in, so it means nothing once the chip is anywhere else, and there is
    /// nothing to clear when one is taken out of the rack, moved by a change of the console's form, or sold.
    ///
    /// A flip hides every module, looks again at the rack through the game's own LoadModules (other mods add their modules
    /// there), and wakes those now showing. Every method here is for our consoles only: a stock one runs the game's own code.
    /// </summary>
    internal static class Consoles
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly AccessTools.FieldRef<GUIOrbitDraw, Dictionary<string, CondOwner>> NavMods = AccessTools.FieldRefAccess<GUIOrbitDraw, Dictionary<string, CondOwner>>("_navMods");
        private static readonly AccessTools.FieldRef<GUIOrbitDraw, List<CondOwner>> MadeSet = AccessTools.FieldRefAccess<GUIOrbitDraw, List<CondOwner>>("aNavModCleanup");
        private static readonly AccessTools.FieldRef<GUIOrbitDraw, EditMenu> Tray = AccessTools.FieldRefAccess<GUIOrbitDraw, EditMenu>("_editMenu");
        private static readonly MethodInfo LoadModules = AccessTools.Method(typeof(GUIOrbitDraw), "LoadModules");
        private static readonly AccessTools.FieldRef<NavModBase, CondOwner> SelfOf = AccessTools.FieldRefAccess<NavModBase, CondOwner>("COSelf");
        private static readonly AccessTools.FieldRef<NavModBase, Dictionary<string, string>> PropsOf = AccessTools.FieldRefAccess<NavModBase, Dictionary<string, string>>("dictPropMap");
        private static readonly FieldInfo ModState = AccessTools.Field(typeof(NavModBase), "Modstate");
        private static readonly object Enabled = Enum.Parse(ModState.FieldType, "Enabled");
        private static readonly MethodInfo Start = AccessTools.Method(typeof(NavModBase), "Start"), Init = AccessTools.Method(typeof(NavModBase), "Init"), Unlisten = AccessTools.Method(typeof(NavModBase), "OnDestroy");

        private static bool flipping, replot;

        // ---------------------------------------------------------------- what is kept, and where

        private static string Read(CondOwner co, string map, string key)
        {
            Dictionary<string, string> m;
            string v;
            return co.mapGUIPropMaps != null && co.mapGUIPropMaps.TryGetValue(map, out m) && m != null && m.TryGetValue(key, out v) ? v : null;
        }

        private static Dictionary<string, string> Map(CondOwner co, string map)
        {
            Dictionary<string, string> m;
            if (!co.mapGUIPropMaps.TryGetValue(map, out m) || m == null) co.mapGUIPropMaps[map] = m = new Dictionary<string, string>();
            return m;
        }

        /// <summary>The panel this console was left on.</summary>
        internal static int View(CondOwner nav, ConsoleKind kind) { return ConsoleModel.Panel(Read(nav, ConsoleModel.StateMap, ConsoleModel.ViewKey), kind.Panels, 1); }

        private static int PanelOf(CondOwner chip, CondOwner nav, ConsoleKind kind)
        {
            return Read(chip, ConsoleModel.ChipMap, ConsoleModel.ChipConsole) == nav.strID ? ConsoleModel.Panel(Read(chip, ConsoleModel.ChipMap, ConsoleModel.ChipPanel), kind.Panels, 0) : 0;
        }

        private static void Put(CondOwner chip, CondOwner nav, int panel)
        {
            if (panel == 0) { chip.mapGUIPropMaps.Remove(ConsoleModel.ChipMap); return; }
            chip.mapGUIPropMaps[ConsoleModel.ChipMap] = new Dictionary<string, string> { { ConsoleModel.ChipConsole, nav.strID }, { ConsoleModel.ChipPanel, ConsoleModel.Write(panel) } };
        }

        // ---------------------------------------------------------------- loading and saving a panel

        /// <summary>The ship editor and the fight test fill a console with a full set of their own, and destroy it on closing.</summary>
        private static bool OwnSet { get { return CrewSim.bShipEdit || CrewSim.bDebugFightMode; } }

        private sealed class Item
        {
            internal CondOwner Co;
            internal Dictionary<string, string> Map;
            internal ConsoleModel.Chip Chip;
            /// <summary>The panel object's name, and the game's key for the chip.</summary>
            internal string Name { get { string n; Map.TryGetValue(Chip.Damaged ? "strGUIPrefabDmg" : "strGUIPrefab", out n); return n; } }
        }

        /// <summary>The module chips among these. The rack can hold other mods' cards, which have no module.</summary>
        private static List<Item> Chips(IEnumerable<CondOwner> rack)
        {
            List<Item> items = new List<Item>();
            foreach (CondOwner co in rack)
            {
                Dictionary<string, string> map;
                string name;
                if (co == null || co.mapGUIPropMaps == null || !co.mapGUIPropMaps.TryGetValue("NavMod", out map) || map == null || !map.TryGetValue("strGUIPrefab", out name) || string.IsNullOrEmpty(name)) continue;
                items.Add(new Item { Co = co, Map = map, Chip = new ConsoleModel.Chip { Kind = name, Damaged = co.HasCond("IsDamaged") } });
            }
            return items;
        }

        private static List<NavModBase> Modules(GUIOrbitDraw gui, bool showing)
        {
            List<NavModBase> all = new List<NavModBase>();
            foreach (Transform t in gui.transform)
            {
                NavModBase mod = t.GetComponent<NavModBase>();
                if (mod != null && (!showing || t.gameObject.activeSelf)) all.Add(mod);
            }
            return all;
        }

        /// <summary>LoadModules for our console: the chips on the panel in view, each at its place, and the loose ones for the tray.</summary>
        internal static void Load(GUIOrbitDraw gui, CondOwner nav, ConsoleKind kind)
        {
            foreach (NavModBase mod in Modules(gui, false)) Hide(mod);
            int view = View(nav, kind);
            List<CondOwner> rack;
            if (!OwnSet) rack = nav.GetCOsSafe(true, DataHandler.GetCondTrigger("TIsFitContainerNavMod"));
            else
            {
                rack = flipping ? MadeSet(gui) : null;
                if (rack == null || rack.Count == 0)
                {
                    rack = DataHandler.GetLoot("ItmNavStationModsAll").GetCOLoot(nav, false);
                    MadeSet(gui) = new List<CondOwner>(rack);
                }
            }
            List<Item> items = Chips(rack);
            foreach (Item i in items) i.Chip.Panel = OwnSet ? view : PanelOf(i.Co, nav, kind);      // a set of the editor's own goes wherever the layout has a place
            float[] at = new float[4];
            ConsoleModel.Settle(items.ConvertAll(i => i.Chip), kind.Panels, (p, module) => ConsoleModel.Rect(Read(nav, ConsoleModel.LayoutMap(p), module), at));
            if (!OwnSet)
            {
                foreach (Item i in items) if (i.Chip.Panel != PanelOf(i.Co, nav, kind)) Put(i.Co, nav, i.Chip.Panel);
                // A place whose chip has gone is given up, so the chip waits in the tray if it comes back.
                for (int p = 1; p <= kind.Panels; p++)
                {
                    Dictionary<string, string> layout = Map(nav, ConsoleModel.LayoutMap(p));
                    foreach (string module in layout.Keys.ToList()) if (!items.Exists(i => i.Chip.Panel == p && i.Chip.Kind == module)) layout.Remove(module);
                }
            }
            Dictionary<string, CondOwner> known = NavMods(gui);
            foreach (ConsoleModel.Chip c in ConsoleModel.InView(items.ConvertAll(i => i.Chip), view))
            {
                Item item = items.Find(i => ReferenceEquals(i.Chip, c));
                if (string.IsNullOrEmpty(item.Name) || known.ContainsKey(item.Name)) continue;
                known[item.Name] = item.Co;
                Place(gui, item, c.Panel == view ? Read(nav, ConsoleModel.LayoutMap(view), c.Kind) : null, at);
            }
            Transform board = gui.transform.Find("pnlPegboardBG");
            if (board != null) board.SetAsFirstSibling();
        }

        /// <summary>A chip's panel object, made if there is none yet: shown at that place, or with no place kept hidden for the tray.</summary>
        private static void Place(GUIOrbitDraw gui, Item item, string place, float[] at)
        {
            Transform t = gui.transform.Find(item.Name);
            if (t == null)
            {
                GameObject like = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/" + item.Name);
                if (like == null) { Plugin.Log.LogWarning("Could not load the nav console module " + item.Name); return; }
                t = UnityEngine.Object.Instantiate(like, gui.transform).transform;
                t.name = item.Name;
                t.SetAsFirstSibling();
            }
            // Never yet active, a module does not know its screen, and would show without listening (NavModBase.Awake, EnableMod).
            t.gameObject.SetActive(true);
            NavModBase mod = t.GetComponent<NavModBase>();
            RectTransform box = t.Find("Container") as RectTransform;
            if (mod == null || box == null) return;
            string usual;
            bool mounted = ConsoleModel.Rect(place, at);
            if (mounted || item.Map.TryGetValue("strDefaultPos", out usual) && ConsoleModel.Rect(usual, at))
            {
                box.anchorMin = new Vector2(at[0], at[1]); box.anchorMax = new Vector2(at[2], at[3]);
                box.offsetMin = Vector2.zero; box.offsetMax = Vector2.zero;
            }
            if (mounted) mod.EnableMod();
            if (!mounted || !Tray(gui).DoesModFit(mod)) mod.DisableMod(false);
        }

        /// <summary>SaveModules for our console, as its edit tray closes: what shows is on the panel in view, and the rest the tray had is loose.</summary>
        internal static void Save(GUIOrbitDraw gui, CondOwner nav, ConsoleKind kind)
        {
            int view = View(nav, kind);
            Dictionary<string, CondOwner> known = NavMods(gui);
            List<Item> items = Chips(known.Values);
            List<Item> showing = items.FindAll(i => { Transform t = gui.transform.Find(i.Name); return t != null && t.gameObject.activeSelf; });
            HashSet<ConsoleModel.Chip> kept = ConsoleModel.Keep(showing.ConvertAll(i => i.Chip));
            Dictionary<string, string> layout = Map(nav, ConsoleModel.LayoutMap(view));
            layout.Clear();
            foreach (Item i in items)
            {
                NavModBase mod = gui.transform.Find(i.Name) == null ? null : gui.transform.Find(i.Name).GetComponent<NavModBase>();
                bool on = mod != null && kept.Contains(i.Chip);
                if (on)
                {
                    var r = mod.GetRoundedAnchors();
                    layout[i.Chip.Kind] = ConsoleModel.Rect(r.Item1.X, r.Item1.Y, r.Item2.X, r.Item2.Y);
                }
                else if (mod != null) Hide(mod);
                if (!OwnSet) Put(i.Co, nav, on ? view : 0);
            }
            // The tray leaves some modules listening twice, or listening while hidden, and fills the reserves' battery list again.
            foreach (NavModBase mod in Modules(gui, true))
            {
                Listen(mod);
                if (mod is NavModReserves) { ForgetTanks(mod); Init.Invoke(mod, null); }
            }
            NavPanels.Changes++;
        }

        // ---------------------------------------------------------------- the flip

        internal static bool Editing(GUIOrbitDraw gui) { EditMenu tray = Tray(gui); return tray != null && tray.gameObject.activeSelf; }

        /// <summary>The next panel comes into view. Nothing but the view changes. Not while modules are being mounted.</summary>
        internal static void Flip(GUIOrbitDraw gui)
        {
            CondOwner nav = gui == null ? null : gui.COSelfBase();
            ConsoleKind kind = ConsoleParts.KindOf(nav);
            if (kind == null || gui.IsPDANav || Editing(gui)) return;
            flipping = true;
            replot = false;
            try
            {
                Map(nav, ConsoleModel.StateMap)[ConsoleModel.ViewKey] = ConsoleModel.Write(ConsoleModel.Next(View(nav, kind), kind.Panels));
                NavMods(gui).Clear();
                LoadModules.Invoke(gui, new object[] { nav });
                WakeAll(gui, false);
            }
            finally { flipping = false; }
        }

        internal static void WakeAll(GUIOrbitDraw gui, bool moved)
        {
            foreach (NavModBase mod in Modules(gui, true))
            {
                try { Wake(gui, mod, moved); }
                catch (Exception e) { Report.Once("Waking the nav console module " + mod.name + " failed", e); }
            }
        }

        /// <summary>Takes a module off the screen, listening to nothing, ready to be shown somewhere else.</summary>
        private static void Hide(NavModBase mod)
        {
            if (mod is NavModCoursePlot)
            {
                // Hiding stops the wait before it plots again for a moved slider, but it would go on thinking it was waiting.
                FieldInfo waiting = AccessTools.Field(typeof(NavModCoursePlot), "_tripPlanerCoRoutine");
                if (waiting != null && waiting.GetValue(mod) != null) { waiting.SetValue(mod, null); replot = true; }
            }
            mod.DisableMod(false);
            mod.DraggableRef = null;            // the tray finds it again; until then nothing wakes the module by way of it
            Transform box = mod.transform.Find("Container");
            Drag drag = box == null ? null : box.GetComponent<Drag>();
            if (drag == null || drag.Fits) return;
            drag.Fits = true;                   // where it did not fit was another place
            Transform back = box.Find("bg");
            Image image = back == null ? null : back.GetComponent<Image>();
            if (image != null) image.color = new Color(0.25f, 39f / 128f, 0.37890625f, 1f);     // the game's own, for one that fits
        }

        /// <summary>Has a showing module listen once, whatever it was doing.</summary>
        private static void Listen(NavModBase mod)
        {
            Unlisten.Invoke(mod, null);
            mod.EnableMod();
            HearShots(mod);
        }

        /// <summary>The fire buttons hear the guns from when they are made, and stop for good when first hidden.</summary>
        private static void HearShots(NavModBase mod)
        {
            if (!(mod is NavModFireIndicators)) return;
            UnityAction<string, string> shot = (UnityAction<string, string>)Delegate.CreateDelegate(typeof(UnityAction<string, string>), mod, typeof(NavModFireIndicators).GetMethod("OnShipFired", Any));
            WeaponsSystem.ShipFired.RemoveListener(shot);
            WeaponsSystem.ShipFired.AddListener(shot);
            Traverse.Create(mod).Field("_hasAmmoDict").Method("Clear").GetValue();      // what was fired meanwhile was not heard: look again
        }

        private static void ForgetTanks(NavModBase reserves)
        {
            Traverse t = Traverse.Create(reserves);
            t.Field("_power").Method("Clear").GetValue();
            t.Field("_rcsDistroCache").SetValue(null);
        }

        /// <summary>
        /// Brings a shown module up to date without pressing anything. The game wakes one by running its Start again, which
        /// also works its switches; that is kept for the modules on which it is harmless, and for a console just switched to
        /// (moved), whose settings are not the ones on the screen. One that has never been shown is left to start by itself.
        /// </summary>
        private static void Wake(GUIOrbitDraw gui, NavModBase mod, bool moved)
        {
            Traverse t = Traverse.Create(mod);
            HearShots(mod);
            if (mod is NavModWeaponsControl) t.Field("_lastUpdateTimeStamp").SetValue(StarSystem.fEpoch);       // time out of view is not time spent aiming
            if (SelfOf(mod) == null) return;
            if (mod is NavModReserves) ForgetTanks(mod);
            else if (mod is NavModDiagnostics) { t.Field("bDiagStarted").SetValue(false); t.Field("bLogsStarted").SetValue(false); }
            else if (mod is NavModWarnings)
            {
                GUILamp dock = ((NavModWarnings)mod).goEngageDock;
                if (dock != null && dock.State == 2) dock.State = 0;        // left flashing when hiding stopped its timer
            }
            else if (mod is NavModMooringControl)
            {
                // Starting it again would have the tether key answer twice.
                Button tether = t.Field("btnTether").GetValue<Button>();
                GUILamp red = t.Field("bmpRedLamp").GetValue<GUILamp>();
                if (tether != null) tether.interactable = true;
                if (red != null) red.State = 0;
                Bind(gui, mod);
                return;
            }
            else if (mod is NavModCoursePlot)
            {
                // Engaged is what the autopilot is doing, not what the switch or the console last said: a difference would be taken for a press.
                Ship ship = gui.COSelfBase().ship;
                AIShip ai = ship == null ? null : AIShipManager.GetAIShipByRegID(ship.strRegID);
                gui.SetPropMapData("chkEngage", (ai != null && ai.ActiveCommandName == "FlyToAutoPilot").ToString());
                if (moved) TorchControls.Unfit(mod.transform);
                else
                {
                    // Starting it again would drop the plotted course.
                    Bind(gui, mod);
                    AccessTools.Method(typeof(NavModCoursePlot), "UpdateUI").Invoke(mod, null);     // sets the switch without pressing it
                    if (replot) AccessTools.Method(typeof(NavModCoursePlot), "OnDriftSliderChanged").Invoke(mod, new object[] { 0 });
                    return;
                }
            }
            else if (mod is NavModTorchDrive)
            {
                if (!moved) { Bind(gui, mod); return; }         // it reads its levers and safeties from the plant at every update
                NavModTorchDrive torch = (NavModTorchDrive)mod;
                torch.bPauseListenersReactor = true;
                try { Start.Invoke(mod, null); } finally { torch.bPauseListenersReactor = false; }
                return;
            }
            else if (mod is NavModTransponder && !moved) { Bind(gui, mod); return; }     // starting it again can switch a faulty transponder off
            Start.Invoke(mod, null);
        }

        /// <summary>What the game's Start does for a module, without its Init.</summary>
        private static void Bind(GUIOrbitDraw gui, NavModBase mod)
        {
            CondOwner nav = gui.COSelfBase();
            SelfOf(mod) = nav;
            PropsOf(mod) = nav.mapGUIPropMaps["Panel A"];
            ModState.SetValue(mod, Enabled);
        }
    }

    /// <summary>
    /// The flip key on the frame's top edge, beside the edit legend at the top left: the game's own small key and, for each
    /// panel, its own small lamp with the panel's number, the one in view lit.
    /// </summary>
    internal sealed class FlipKey : MonoBehaviour
    {
        private const string Name = "aaFlipKey", Parts = "GUIShip/GUIOrbitDraw/NavModWarnings", Legend = "pnlEditMenu";
        private const float Gap = 0.0012f, KeyWide = 0.0185f, LampWide = 0.0105f;

        private GUIOrbitDraw gui;
        private Button key;
        private readonly List<GUILamp> lamps = new List<GUILamp>();

        /// <summary>Fits the key to a console with several panels, and takes it off one without.</summary>
        internal static void Fit(GUIOrbitDraw gui, CondOwner nav)
        {
            ConsoleKind kind = ConsoleParts.KindOf(nav);
            Transform had = gui.transform.Find(Name);
            FlipKey flip = had == null ? null : had.GetComponent<FlipKey>();
            if (had != null && (kind == null || flip.lamps.Count != kind.Panels)) { DestroyImmediate(had.gameObject); flip = null; }
            if (kind == null) return;
            if (flip == null) flip = Make(gui, kind.Panels);
            if (flip != null) flip.Show(Consoles.View(nav, kind));
        }

        private static FlipKey Make(GUIOrbitDraw gui, int panels)
        {
            GameObject from = Resources.Load<GameObject>(Parts);
            Transform button = from == null ? null : from.transform.Find("Container/btnProxClear"), lamp = from == null ? null : from.transform.Find("Container/bmpEngageDock");
            RectTransform legend = gui.transform.Find(Legend) as RectTransform;
            if (button == null || lamp == null) { Plugin.Log.LogError("The nav console's flip key could not be made: the game's key and lamp are not where they were."); return null; }
            float x = legend == null ? 0.0423f : legend.anchorMax.x, low = legend == null ? 0.969f : legend.anchorMin.y, high = legend == null ? 0.992f : legend.anchorMax.y;
            GameObject holder = new GameObject(Name, typeof(RectTransform));
            holder.transform.SetParent(gui.transform, false);
            TorchControls.Span(holder.transform, 0f, 0f, 1f, 1f);
            if (legend != null) holder.transform.SetSiblingIndex(legend.GetSiblingIndex() + 1);
            FlipKey flip = holder.AddComponent<FlipKey>();
            flip.gui = gui;
            x += Gap;
            flip.key = Copy(button, holder.transform, "FLIP", x, low, x + KeyWide, high).GetComponent<Button>();
            flip.key.onClick = new Button.ButtonClickedEvent();
            flip.key.onClick.AddListener(flip.Pressed);
            x += KeyWide + Gap;
            for (int p = 1; p <= panels; p++, x += LampWide + Gap / 2f)
                flip.lamps.Add(Copy(lamp, holder.transform, ConsoleModel.Write(p), x, low, x + LampWide, high).GetComponent<GUILamp>());
            return flip;
        }

        private static GameObject Copy(Transform like, Transform parent, string legend, float x0, float y0, float x1, float y1)
        {
            GameObject go = Instantiate(like.gameObject, parent, false);
            go.name = "aa" + legend;
            TorchControls.Span(go.transform, x0, y0, x1, y1);
            foreach (TMP_Text label in go.GetComponentsInChildren<TMP_Text>(true))
            {
                label.text = legend; label.enableWordWrapping = false;
                label.enableAutoSizing = true; label.fontSizeMin = 2f;
            }
            return go;
        }

        private void Show(int panel) { for (int i = 0; i < lamps.Count; i++) lamps[i].State = i + 1 == panel ? GUILamp.STATE_ON : GUILamp.STATE_OFF; }

        private void Pressed()
        {
            try { Consoles.Flip(gui); }
            catch (Exception e) { Report.Once("Flipping the nav console's panel failed", e); }
        }

        /// <summary>The key is dead while the edit tray is open.</summary>
        private void Update()
        {
            bool free = !Consoles.Editing(gui);
            if (key.interactable != free) key.interactable = free;
        }
    }

    /// <summary>
    /// The game putting a console's modules on its board. Ours runs its own; other mods' steps before and after it run as
    /// they always do, and those before it first (Flight Plan makes its panel there).
    /// </summary>
    [HarmonyPatch(typeof(GUIOrbitDraw), "LoadModules")]
    internal static class ConsoleLoad
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(GUIOrbitDraw __instance, CondOwner coNav)
        {
            ConsoleKind kind = ConsoleParts.KindOf(coNav);
            if (kind == null) return true;
            try { Consoles.Load(__instance, coNav, kind); }
            catch (Exception e) { Report.Once("Loading the nav console's panel failed", e); }
            return false;
        }

        private static void Postfix(GUIOrbitDraw __instance, CondOwner coNav)
        {
            NavPanels.Changes++;
            try { FlipKey.Fit(__instance, coNav); }
            catch (Exception e) { Report.Once("The nav console's flip key could not be fitted", e); }
        }
    }

    /// <summary>The game writing down where the modules are, as the edit tray closes.</summary>
    [HarmonyPatch(typeof(GUIOrbitDraw), "SaveModules")]
    internal static class ConsoleSave
    {
        private static bool Prefix(GUIOrbitDraw __instance)
        {
            CondOwner nav = __instance.COSelfBase();
            ConsoleKind kind = ConsoleParts.KindOf(nav);
            if (kind == null) { NavPanels.Changes++; return true; }
            if (__instance.IsPDANav) return false;      // the PDA's screen has none of the console's modules on it to write down
            try { Consoles.Save(__instance, nav, kind); }
            catch (Exception e) { Report.Once("Saving the nav console's panel failed", e); }
            return false;
        }
    }

    /// <summary>
    /// The screen moving from one console to another without closing, as the player changes crew member. The game leaves the
    /// modules asleep and on the old console; for ours they are woken on the new one.
    /// </summary>
    [HarmonyPatch(typeof(GUIOrbitDraw), "CrewSwitch")]
    internal static class ConsoleSwitch
    {
        private static void Prefix(GUIOrbitDraw __instance, CondOwner coNav, out bool __state) { __state = coNav != __instance.COSelfBase(); }

        private static void Postfix(GUIOrbitDraw __instance, CondOwner coNav, bool __state)
        {
            if (__state && ConsoleParts.KindOf(coNav) != null) Consoles.WakeAll(__instance, true);
        }
    }

    /// <summary>
    /// A chip in the edit tray. The game always drags out the undamaged panel, which does nothing for a damaged chip, or for
    /// the map or controls gives a working one. A stock console mounts a damaged chip by itself; on ours every chip comes
    /// from the tray, so a damaged one brings its own panel.
    /// </summary>
    [HarmonyPatch(typeof(NavModWrapper), "SetData")]
    internal static class ConsoleTray
    {
        private static readonly AccessTools.FieldRef<NavModWrapper, string> Module = AccessTools.FieldRefAccess<NavModWrapper, string>("_navModName");

        private static void Postfix(NavModWrapper __instance, CondOwner co, Transform orbitDrawTf)
        {
            try
            {
                GUIOrbitDraw gui = orbitDrawTf == null ? null : orbitDrawTf.GetComponent<GUIOrbitDraw>();
                string damaged;
                if (gui != null && ConsoleParts.KindOf(gui.COSelfBase()) != null && co.HasCond("IsDamaged") && co.mapGUIPropMaps["NavMod"].TryGetValue("strGUIPrefabDmg", out damaged)) Module(__instance) = damaged;
            }
            catch (Exception e) { Report.Once("A damaged module could not be put in the edit tray", e); }
        }
    }
}
