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
    /// Our nav consoles, in use. The game keeps one panel object for each kind of module and one layout;
    /// here the console keeps a layout for each panel (ConsoleModel.LayoutMap) and its name, and each chip keeps which panel
    /// it is on. All of them are property maps, which the game saves and carries through every change of form.
    ///
    /// A chip's map names the console it was mounted in, so it means nothing once the chip is anywhere else, and there is
    /// nothing to clear when one is taken out of the rack, moved by a change of the console's form, or sold.
    ///
    /// The panels stand in a line with the game's Comms screen (ConsoleModel.Step), and its own screen switch goes along it.
    /// A step from panel to panel hides every module, looks again at the rack through the game's own LoadModules (other mods
    /// add their modules there), and wakes those now showing. A stock console runs the game's own code throughout.
    ///
    /// The wide console has one panel, so it has no steps, names or plate, and its arrows are the game's. Its modules are
    /// drawn small (Shrink): places on it are still shares of the panel, and only the modules are a smaller share of it.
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
        private static readonly MethodInfo Screws = AccessTools.Method(typeof(GUIOrbitDraw), "ToggleEditMode", new Type[0]);
        private static readonly FieldInfo ToLeft = AccessTools.Field(typeof(CrewSim), "btnCPLeft"), ToRight = AccessTools.Field(typeof(CrewSim), "btnCPRight");

        private static bool stepping, straight, replot;

        /// <summary>The panel in view of the console on the screen. Opening one always starts on the first.</summary>
        internal static int View = ConsoleModel.First;

        /// <summary>The size the modules of the console on the screen are drawn at, in percent.</summary>
        private static int drawn = 100;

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

        /// <summary>The kind of console of ours on this screen; null for a stock one, and for the PDA's nav screen.</summary>
        internal static ConsoleKind KindOn(GUIOrbitDraw gui) { return gui == null || gui.IsPDANav ? null : ConsoleParts.KindOf(gui.COSelfBase()); }
        /// <summary>The same, of those with more than one panel to go between.</summary>
        internal static ConsoleKind Paged(GUIOrbitDraw gui) { ConsoleKind kind = KindOn(gui); return kind == null || kind.Panels == 1 ? null : kind; }

        internal static string Name(CondOwner nav, int panel)
        {
            Dictionary<string, string> state;
            nav.mapGUIPropMaps.TryGetValue(ConsoleModel.StateMap, out state);
            return ConsoleModel.Name(state, panel);
        }

        internal static void Rename(CondOwner nav, int panel, string text)
        {
            ConsoleModel.Rename(Map(nav, ConsoleModel.StateMap), panel, text);
            NavPanels.Changes++;
        }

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
            /// <summary>Its place on a stock console until it is moved.</summary>
            internal string Usual { get { string p; Map.TryGetValue("strDefaultPos", out p); return p; } }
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

        /// <summary>
        /// Draws the modules on the board at this size: each one's own rectangle is made larger than the panel and scaled down
        /// to cover it again. What is in it is laid out as on a stock console, and its place is still a share of the panel, as
        /// the game's dragging and its fit test take it to be. The board is kept from one console to the next, so this is
        /// done for every console.
        /// </summary>
        internal static void Shrink(GUIOrbitDraw gui, int percent)
        {
            drawn = percent;
            foreach (NavModBase mod in Modules(gui, false)) Shrink(mod.transform);
        }

        private static void Shrink(Transform module)
        {
            float scale = drawn / 100f, over = (1f / scale - 1f) / 2f;
            RectTransform all = (RectTransform)module;
            if (all.localScale.x == scale) return;
            all.anchorMin = new Vector2(-over, -over); all.anchorMax = new Vector2(1f + over, 1f + over);
            all.offsetMin = Vector2.zero; all.offsetMax = Vector2.zero;
            all.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>Arranges a console's modules again if the size they are drawn at has been changed since it was last opened.</summary>
        private static void LayAgain(CondOwner nav, ConsoleKind kind, List<Item> items)
        {
            Dictionary<string, string> state = Map(nav, ConsoleModel.StateMap);
            string text;
            int was;
            if (state.TryGetValue(ConsoleModel.DrawnAt, out text) && int.TryParse(text, out was) && Array.IndexOf(ConsoleModel.Sizes, was) >= 0 && was != drawn)
                for (int p = 1; p <= kind.Panels; p++)
                {
                    Dictionary<string, string> layout = Map(nav, ConsoleModel.LayoutMap(p));
                    List<ConsoleModel.Spot> spots = new List<ConsoleModel.Spot>();
                    foreach (Item i in items)
                    {
                        string place;
                        if (i.Chip.Panel != p || spots.Exists(s => s.Kind == i.Chip.Kind) || !layout.TryGetValue(i.Chip.Kind, out place)) continue;
                        ConsoleModel.Spot spot = ConsoleModel.At(i.Chip.Kind, place, i.Usual, was);
                        if (spot != null) spots.Add(spot);
                    }
                    layout.Clear();
                    foreach (ConsoleModel.Spot s in ConsoleModel.LayAgain(spots, was, drawn)) layout[s.Kind] = ConsoleModel.Write(s, drawn);
                }
            state[ConsoleModel.DrawnAt] = ConsoleModel.Write(drawn);
        }

        /// <summary>LoadModules for our console: the chips on the panel in view, each at its place, and the loose ones for the tray.</summary>
        internal static void Load(GUIOrbitDraw gui, CondOwner nav, ConsoleKind kind)
        {
            foreach (NavModBase mod in Modules(gui, false)) Hide(mod);
            OutOfView.Watch(gui, new List<NavModBase>());
            if (!stepping) View = ConsoleModel.First;
            int view = View;
            List<CondOwner> rack;
            if (!OwnSet) rack = nav.GetCOsSafe(true, DataHandler.GetCondTrigger("TIsFitContainerNavMod"));
            else
            {
                rack = stepping ? MadeSet(gui) : null;
                if (rack == null || rack.Count == 0)
                {
                    rack = DataHandler.GetLoot("ItmNavStationModsAll").GetCOLoot(nav, false);
                    MadeSet(gui) = new List<CondOwner>(rack);
                }
            }
            List<Item> items = Chips(rack);
            foreach (Item i in items) i.Chip.Panel = OwnSet ? view : PanelOf(i.Co, nav, kind);      // a set of the editor's own goes wherever the layout has a place
            if (kind.Drawn != 100) LayAgain(nav, kind, items);
            float[] at = new float[4];
            Func<int, string, bool> placed = (p, module) => ConsoleModel.Rect(Read(nav, ConsoleModel.LayoutMap(p), module), at);
            if (!OwnSet && Map(nav, ConsoleModel.StateMap).Remove(ConsoleModel.Found)) AvailabilityModel.LayOut(items.ConvertAll(i => i.Chip), kind.Panels, placed);
            ConsoleModel.Settle(items.ConvertAll(i => i.Chip), kind.Panels, placed);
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
            OutOfView.Watch(gui, Elsewhere(gui, items, view, at));
            Transform board = gui.transform.Find("pnlPegboardBG");
            if (board != null) board.SetAsFirstSibling();
        }

        /// <summary>The modules on other panels that go on working there. One not made yet is made, and kept hidden as a loose one is.</summary>
        private static List<NavModBase> Elsewhere(GUIOrbitDraw gui, List<Item> items, int view, float[] at)
        {
            List<NavModBase> away = new List<NavModBase>();
            foreach (ConsoleModel.Chip c in ConsoleModel.Elsewhere(items.ConvertAll(i => i.Chip), view))
            {
                Item item = items.Find(i => ReferenceEquals(i.Chip, c));
                if (gui.transform.Find(item.Name) == null) Place(gui, item, null, at);
                Transform t = gui.transform.Find(item.Name);
                NavModBase mod = t == null ? null : t.GetComponent<NavModBase>();
                if (mod != null) away.Add(mod);
            }
            return away;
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
                Shrink(t);
            }
            // Never yet active, a module does not know its screen, and would show without listening (NavModBase.Awake, EnableMod).
            t.gameObject.SetActive(true);
            NavModBase mod = t.GetComponent<NavModBase>();
            RectTransform box = t.Find("Container") as RectTransform;
            if (mod == null || box == null) return;
            string usual = item.Usual;
            if (drawn != 100)
            {
                ConsoleModel.Spot here = ConsoleModel.At(item.Chip.Kind, place, usual, drawn), stock = ConsoleModel.At(item.Chip.Kind, usual, usual, 100);
                if (here != null) place = ConsoleModel.Write(here, drawn);
                if (stock != null) usual = ConsoleModel.Write(ConsoleModel.LayAgain(new[] { stock }, 100, drawn)[0], drawn);
            }
            bool mounted = ConsoleModel.Rect(place, at);
            if (mounted || ConsoleModel.Rect(usual, at))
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
            int view = View;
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

        // ---------------------------------------------------------------- the screen switch

        internal static bool Editing(GUIOrbitDraw gui) { EditMenu tray = Tray(gui); return tray != null && tray.gameObject.activeSelf; }

        /// <summary>
        /// The game's switch to the screen on the left or right: its edge buttons and keys. True when it was a step between
        /// panels, which is done here; otherwise it is the game's. No step while modules are being mounted.
        /// </summary>
        internal static bool Switch(string way)
        {
            bool left = way == IGUIHarness.DIR_LEFT;
            GameObject screen = CrewSim.goUI;
            if (screen == null || !left && way != IGUIHarness.DIR_RIGHT) return false;
            GUIOrbitDraw gui = screen.GetComponent<GUIOrbitDraw>();
            ConsoleKind kind = Paged(gui);
            if (kind == null)
            {
                // Back from Comms, which is beside the first panel, however it was reached.
                GUIOrbitDraw nav = gui == null && left ? OnLeft(screen) : null;
                kind = Paged(nav);
                if (kind == null || View == ConsoleModel.First || !Still(screen)) return false;
                if (Editing(nav)) Screws.Invoke(nav, null);
                Show(nav, ConsoleModel.First);
                return false;
            }
            int to = straight ? ConsoleModel.Comms : ConsoleModel.Step(View, left, kind.Panels);
            if (to == ConsoleModel.Comms) return false;
            if (to == View || Editing(gui) || !Still(screen)) return true;
            Show(gui, to);
            CrewSim.SetUIArrows();
            AudioManager.am.PlayAudioEmitter("UIPanelSwitch", false);
            return true;
        }

        /// <summary>To Comms from any panel: the nav screen's own arrow to it, which means that and not the next panel.</summary>
        internal static void ToComms()
        {
            straight = true;
            try { CrewSim.SwitchUI(IGUIHarness.DIR_RIGHT); }
            finally { straight = false; }
        }

        /// <summary>The game's own test, before it moves off a screen, that it is not on its way in or out (IGUIHarness.GoDir).</summary>
        private static bool Still(GameObject screen)
        {
            int at = screen.GetComponent<Animator>().GetInteger("AnimState");
            return at == IGUIHarness.ANIM_CENTER || at == IGUIHarness.ANIM_LEFTIN;
        }

        private static GUIOrbitDraw OnLeft(GameObject screen)
        {
            IGUIHarness h = screen.GetComponent<IGUIHarness>();
            return h == null || h.goUILeft == null ? null : h.goUILeft.GetComponent<GUIOrbitDraw>();
        }

        /// <summary>Another panel comes into view. Nothing but the view changes.</summary>
        private static void Show(GUIOrbitDraw gui, int panel)
        {
            stepping = true;
            replot = false;
            View = panel;
            try
            {
                NavMods(gui).Clear();
                LoadModules.Invoke(gui, new object[] { gui.COSelfBase() });
                WakeAll(gui, false);
            }
            finally { stepping = false; }
        }

        /// <summary>After the game has set its edge arrows: those that lead to a panel, with its name.</summary>
        internal static void Arrows()
        {
            GameObject screen = CrewSim.goUI;
            if (screen == null) return;
            GUIOrbitDraw gui = screen.GetComponent<GUIOrbitDraw>(), nav = gui == null ? OnLeft(screen) : null;
            if (Paged(nav) != null) Arrow(ToLeft, Name(nav.COSelfBase(), ConsoleModel.First));
            ConsoleKind kind = Paged(gui);
            if (kind == null) return;
            foreach (bool left in new[] { true, false })
            {
                int to = ConsoleModel.Step(View, left, kind.Panels);
                if (to != ConsoleModel.Comms) Arrow(left ? ToLeft : ToRight, to == View || Editing(gui) ? null : Name(gui.COSelfBase(), to));
            }
        }

        private static void Arrow(FieldInfo which, string to)
        {
            Button arrow = (Button)which.GetValue(null);
            arrow.gameObject.SetActive(to != null);
            if (to != null) arrow.transform.Find("RotatedChild/txt").GetComponent<TMP_Text>().text = DataHandler.GetString("GUI_NAV_SWITCH") + to;
        }

        // ---------------------------------------------------------------- waking and hiding modules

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
            if (mod is NavModWeaponsControl) t.Field("_lastUpdateTimeStamp").SetValue(StarSystem.fEpoch);       // time in the rack is not time spent aiming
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
    /// The plate at the top left of the frame, beside the edit legend, with the name of the panel in view. While the edit
    /// tray is open it can be clicked and typed into.
    /// </summary>
    internal sealed class NamePlate : MonoBehaviour
    {
        private const string Called = "aaPanelName", Legend = "pnlEditMenu";
        private const float Gap = 0.0012f, Wide = 0.046f;       // the titles of the wider modules below it begin past that
        private static readonly Color Plain = new Color(0.12f, 0.15f, 0.19f, 1f), Open = new Color(0.02f, 0.03f, 0.04f, 1f), Ink = new Color(0.85f, 0.87f, 0.82f, 1f);

        private GUIOrbitDraw gui;
        private CondOwner nav;
        private int panel;
        private bool typing;
        private Image back;
        private TMP_Text words;
        private TMP_InputField field;

        /// <summary>Fits the plate to a console with several panels, and takes it off one without.</summary>
        internal static void Fit(GUIOrbitDraw gui)
        {
            ConsoleKind kind = Consoles.Paged(gui);
            Transform had = gui.transform.Find(Called);
            NamePlate plate = had == null ? null : had.GetComponent<NamePlate>();
            if (plate != null) plate.Stop();
            if (kind == null)
            {
                if (had != null) DestroyImmediate(had.gameObject);
                return;
            }
            if (plate == null) plate = Make(gui);
            plate.nav = gui.COSelfBase();
            plate.panel = Consoles.View;
            plate.Show();
        }

        private static NamePlate Make(GUIOrbitDraw gui)
        {
            RectTransform legend = gui.transform.Find(Legend) as RectTransform;
            float x = (legend == null ? 0.0423f : legend.anchorMax.x) + Gap, low = legend == null ? 0.969f : legend.anchorMin.y, high = legend == null ? 0.992f : legend.anchorMax.y;
            GameObject holder = new GameObject(Called, typeof(RectTransform)), area = new GameObject("area", typeof(RectTransform)), txt = new GameObject("txt", typeof(RectTransform));
            holder.SetActive(false);        // the field looks for its text as it wakes
            holder.transform.SetParent(gui.transform, false);
            area.transform.SetParent(holder.transform, false);
            txt.transform.SetParent(area.transform, false);
            TorchControls.Span(holder.transform, x, low, x + Wide, high);
            TorchControls.Span(area.transform, 0.04f, 0.04f, 0.96f, 0.96f);
            TorchControls.Span(txt.transform, 0f, 0f, 1f, 1f);
            if (legend != null) holder.transform.SetSiblingIndex(legend.GetSiblingIndex() + 1);
            area.AddComponent<RectMask2D>();
            NamePlate plate = holder.AddComponent<NamePlate>();
            plate.gui = gui;
            plate.back = holder.AddComponent<Image>();
            TextMeshProUGUI words = txt.AddComponent<TextMeshProUGUI>();
            TMP_Text like = legend == null ? null : legend.GetComponentInChildren<TMP_Text>(true);
            if (like != null) { words.font = like.font; words.fontSharedMaterial = like.fontSharedMaterial; }
            words.color = Ink;
            words.alignment = TextAlignmentOptions.Center;
            words.enableWordWrapping = false;
            words.raycastTarget = false;
            plate.words = words;
            TMP_InputField field = plate.field = holder.AddComponent<TMP_InputField>();
            field.textViewport = (RectTransform)area.transform;
            field.textComponent = words;
            field.targetGraphic = plate.back;
            field.transition = Selectable.Transition.None;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.richText = false;
            field.characterLimit = ConsoleModel.NameLength;
            field.customCaretColor = true;
            field.caretColor = Ink;
            field.onFocusSelectAll = true;
            field.interactable = false;
            field.onValueChanged.AddListener(s => plate.Size());
            field.onEndEdit.AddListener(plate.Named);
            plate.back.color = Plain;
            holder.SetActive(true);

            Transform dock = gui.transform.Find("btnDockArrow");
            Button toComms = dock == null ? null : dock.GetComponent<Button>();
            if (toComms != null)
            {
                toComms.onClick = new Button.ButtonClickedEvent();
                toComms.onClick.AddListener(Consoles.ToComms);
            }
            return plate;
        }

        private void Show()
        {
            field.SetTextWithoutNotify(Consoles.Name(nav, panel));
            Size();
        }

        /// <summary>As large as the plate has room for.</summary>
        private void Size()
        {
            Rect room = field.textViewport.rect;
            if (room.width <= 0f || room.height <= 0f) return;
            float size = room.height * 0.8f;
            words.fontSize = size;
            float wide = words.GetPreferredValues(field.text).x;
            if (wide > room.width * 0.94f) words.fontSize = size * room.width * 0.94f / wide;
        }

        private void Named(string text)
        {
            Type(false);
            try
            {
                if (ConsoleParts.KindOf(nav) == null) return;
                Consoles.Rename(nav, panel, text);
                Show();
            }
            catch (Exception e) { Report.Once("Naming the nav console's panel failed", e); }
        }

        /// <summary>Whether typed letters are the plate's and not the game's keys. Told to the game only when it changes, so as not to speak for another text field.</summary>
        private void Type(bool on)
        {
            if (typing == on) return;
            typing = on;
            if (!on) { CrewSim.EndTyping(); return; }
            CrewSim.StartTyping();
            SteamManager.OpenOnScreenKeyboard(field.transform);
        }

        /// <summary>Done with typing, whether or not the player was: what is there is the name.</summary>
        private void Stop()
        {
            if (field.isFocused) field.DeactivateInputField();
            Type(false);
        }

        private void Update()
        {
            bool open = Consoles.Editing(gui);
            if (field.interactable != open)
            {
                if (!open) Stop();
                field.interactable = open;
                back.color = open ? Open : Plain;
            }
            Type(field.isFocused);
        }

        private void OnRectTransformDimensionsChange() { if (field != null && field.textViewport != null) Size(); }

        /// <summary>The screen closing, however it came to: never with the keyboard still held.</summary>
        private void OnDisable() { Type(false); }
    }

    /// <summary>The game's switch from one screen to the next. On our console some of the steps are from panel to panel.</summary>
    [HarmonyPatch(typeof(CrewSim), "SwitchUI")]
    internal static class ConsoleStep
    {
        private static bool Prefix(string strDirection)
        {
            try { return !Consoles.Switch(strDirection); }
            catch (Exception e) { Report.Once("Switching the nav console's panel failed", e); return true; }
        }
    }

    [HarmonyPatch(typeof(CrewSim), "SetUIArrows")]
    internal static class ConsoleArrows
    {
        private static void Postfix()
        {
            try { Consoles.Arrows(); }
            catch (Exception e) { Report.Once("The arrows to the nav console's panels could not be set", e); }
        }
    }

    /// <summary>The edit tray opening and closing, which hides and brings back the arrows to other panels.</summary>
    [HarmonyPatch(typeof(GUIOrbitDraw), "ToggleEditMode", new Type[0])]
    internal static class ConsoleScrews
    {
        private static void Postfix(GUIOrbitDraw __instance) { if (Consoles.Paged(__instance) != null && CrewSim.goUI == __instance.gameObject) CrewSim.SetUIArrows(); }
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
            try { Consoles.Shrink(__instance, ConsoleParts.Drawn(kind)); }
            catch (Exception e) { Report.Once("Setting the size of the nav console's modules failed", e); }
            if (kind == null) return true;
            try { Consoles.Load(__instance, coNav, kind); }
            catch (Exception e) { Report.Once("Loading the nav console's panel failed", e); }
            return false;
        }

        private static void Postfix(GUIOrbitDraw __instance)
        {
            NavPanels.Changes++;
            try { if (Consoles.KindOn(__instance) == null) OutOfView.Watch(__instance, new List<NavModBase>()); }
            catch (Exception e) { Report.Once("The nav console's modules on other panels could not be let go", e); }
            try { NamePlate.Fit(__instance); }
            catch (Exception e) { Report.Once("The nav console's name plate could not be fitted", e); }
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
    /// modules asleep and on the old console; for ours they are woken on the new one. The arrows are set again if either is ours.
    /// </summary>
    [HarmonyPatch(typeof(GUIOrbitDraw), "CrewSwitch")]
    internal static class ConsoleSwitch
    {
        private static void Prefix(GUIOrbitDraw __instance, CondOwner coNav, out bool __state)
        {
            CondOwner from = __instance.COSelfBase();
            __state = coNav != from && (ConsoleParts.KindOf(coNav) != null || ConsoleParts.KindOf(from) != null);
        }

        private static void Postfix(GUIOrbitDraw __instance, CondOwner coNav, bool __state)
        {
            if (!__state) return;
            if (ConsoleParts.KindOf(coNav) != null) Consoles.WakeAll(__instance, true);
            if (CrewSim.goUI != null) CrewSim.SetUIArrows();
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
