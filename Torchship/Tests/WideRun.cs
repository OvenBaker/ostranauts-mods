// The wide nav console in use: Torchship's hooks as built, fitted by the real Harmony to the game's own nav screen. The game's own
// code loads and saves the layouts (GUIOrbitDraw.LoadModules, SaveModules, CrewSwitch, ToggleEditMode), takes modules out of the
// tray and drags them (NavModWrapper, Draggable), and says whether they fit (EditMenu.DoesModFit, NavModBase.GetRoundedAnchors).
// The modules, their usual places and their console definitions are the game's own data. Stood in for: Unity's rectangles, kept
// here by its own rules for anchors, offsets, pivots and scale; the modules' panels, which are a root and a Container as every
// stock one's is, without what is in them; the pictures in the tray and the sounds; and the name plate. Run by tools/torchship-tests.sh.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using BepInEx.Logging;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Drag = Ostranauts.ShipGUIs.NavStation.Draggable;

internal static class WideRun
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Folder = "GUIShip/GUIOrbitDraw/";
    private static int passed, failed;
    private static Assembly torch;

    private static void Check(string what, bool ok, string why = null)
    {
        if (ok) passed++; else failed++;
        Console.WriteLine((ok ? "  pass  " : "  FAIL  ") + what + (ok || why == null ? "" : ": " + why));
    }

    // ---------------------------------------------------------------- the engine's part: things on the screen

    /// <summary>A game object, its rectangle and its other components.</summary>
    private sealed class Node
    {
        internal string Name;
        internal GameObject Go;
        internal RectTransform Tf;
        internal readonly List<Component> Parts = new List<Component>();
        internal Node Parent;
        internal readonly List<Node> Kids = new List<Node>();
        internal bool Active = true, Awoken, Scene;
        internal float[] Min = { 0, 0 }, Max = { 1, 1 }, Pos = { 0, 0 }, Size = { 0, 0 }, Pivot = { 0.5f, 0.5f }, Scale = { 1, 1, 1 };

        internal bool Shown { get { return Active && (Parent == null ? Scene : Parent.Shown); } }
        /// <summary>Its own rectangle's size, before any scale.</summary>
        internal float Wide(int i) { return Size[i] + (Parent == null ? 0f : Parent.Wide(i) * (Max[i] - Min[i])); }
        /// <summary>Where its pivot is, from its parent's.</summary>
        internal float Local(int i) { return Pos[i] + (Parent == null ? 0f : Parent.Wide(i) * (Min[i] + (Max[i] - Min[i]) * Pivot[i] - Parent.Pivot[i])); }
        internal float WorldScale(int i) { return Scale[i] * (Parent == null ? 1f : Parent.WorldScale(i)); }
        internal float World(int i) { return Parent == null ? Pos[i] : Parent.World(i) + Parent.WorldScale(i) * Local(i); }
        internal IEnumerable<Node> All() { yield return this; foreach (Node k in Kids.ToArray()) foreach (Node n in k.All()) yield return n; }
    }
    private static readonly Dictionary<IntPtr, Node> Nodes = new Dictionary<IntPtr, Node>();
    private static readonly Dictionary<IntPtr, UnityEngine.Object> Things = new Dictionary<IntPtr, UnityEngine.Object>();
    private static readonly Dictionary<UnityEngine.Object, IntPtr> Handles = new Dictionary<UnityEngine.Object, IntPtr>(new Same());
    private sealed class Same : IEqualityComparer<UnityEngine.Object>
    {
        public bool Equals(UnityEngine.Object a, UnityEngine.Object b) { return ReferenceEquals(a, b); }
        public int GetHashCode(UnityEngine.Object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); }
    }
    private static readonly FieldInfo Ptr = typeof(UnityEngine.Object).GetField("m_CachedPtr", Any);
    private static readonly MethodInfo AliveOf = typeof(WatchTests).GetMethod("Alive", Any);

    private static UnityEngine.Object Own(Node n, Type type)
    {
        var o = (UnityEngine.Object)AliveOf.MakeGenericMethod(type).Invoke(null, null);
        IntPtr p = (IntPtr)Ptr.GetValue(o);
        Nodes[p] = n; Things[p] = o;
        Handles[o] = GCHandle.ToIntPtr(GCHandle.Alloc(o));
        if (o is Drag) ((Drag)o).Fits = true;       // as it starts out in the game
        return o;
    }
    private static Node Make(string name, Node parent, params Type[] parts)
    {
        Node n = new Node { Name = name, Parent = parent };
        n.Go = (GameObject)Own(n, typeof(GameObject));
        n.Tf = (RectTransform)Own(n, typeof(RectTransform));
        n.Parts.Add(n.Tf);
        foreach (Type t in parts) n.Parts.Add((Component)Own(n, t));
        if (parent != null) parent.Kids.Add(n);
        return n;
    }
    private static Node Copy(Node from, Node parent)
    {
        Node n = Make(from.Name, parent, from.Parts.Skip(1).Select(p => p.GetType()).ToArray());
        n.Active = from.Active;
        n.Min = (float[])from.Min.Clone(); n.Max = (float[])from.Max.Clone(); n.Pos = (float[])from.Pos.Clone(); n.Size = (float[])from.Size.Clone(); n.Scale = (float[])from.Scale.Clone();
        foreach (Node k in from.Kids) Copy(k, n);
        return n;
    }
    /// <summary>What has just come to be shown for the first time wakes.</summary>
    private static void Wake(Node top)
    {
        foreach (Node n in top.All().Where(x => x.Shown && !x.Awoken).ToList())
        {
            n.Awoken = true;
            foreach (Component c in n.Parts) if (c is NavModBase || c is Drag) AccessTools.Method(c.GetType(), "Awake").Invoke(c, null);
        }
    }
    private static Node Of(UnityEngine.Object o) { return Nodes[(IntPtr)Ptr.GetValue(o)]; }
    private static IntPtr Handle(UnityEngine.Object o) { return o == null ? IntPtr.Zero : Handles[o]; }
    private static Component Part(Node n, Type t) { return n == null ? null : n.Parts.FirstOrDefault(t.IsInstanceOfType); }

    // A managed object as the engine is handed one, and back.
    private delegate object ToObject(IntPtr p);
    private delegate IntPtr ToRaw(object o);
    private delegate void StoreAt(IntPtr where, object o);
    private static T Emit<T>(Type back, Type[] takes, params OpCode[] code) where T : class
    {
        DynamicMethod m = new DynamicMethod(typeof(T).Name, back, takes, typeof(WideRun).Module, true);
        ILGenerator il = m.GetILGenerator();
        foreach (OpCode c in code) if (c == OpCodes.Ldarga_S) il.Emit(c, (byte)0); else il.Emit(c);
        return (T)(object)m.CreateDelegate(typeof(T));
    }
    private static readonly ToObject Object_ = Emit<ToObject>(typeof(object), new[] { typeof(IntPtr) }, OpCodes.Ldarga_S, OpCodes.Ldind_Ref, OpCodes.Ret);
    private static readonly ToRaw Raw = Emit<ToRaw>(typeof(IntPtr), new[] { typeof(object) }, OpCodes.Ldarga_S, OpCodes.Ldind_I, OpCodes.Ret);
    private static readonly StoreAt Store = Emit<StoreAt>(typeof(void), new[] { typeof(IntPtr), typeof(object) }, OpCodes.Ldarg_0, OpCodes.Ldarg_1, OpCodes.Stind_Ref, OpCodes.Ret);

    private delegate void P2(IntPtr a, IntPtr b);
    private delegate void P3(IntPtr a, IntPtr b, IntPtr c);
    private delegate IntPtr R1(IntPtr a);
    private delegate IntPtr R2(IntPtr a, int b);
    private delegate IntPtr R3(IntPtr a, IntPtr b, byte c);
    private delegate IntPtr R4(IntPtr a, IntPtr b);
    private delegate IntPtr R7(IntPtr a, IntPtr b, byte c, byte d, byte e, byte f, IntPtr g);
    private delegate int I1(IntPtr a);
    private delegate byte B1(IntPtr a);
    private delegate void S1(IntPtr a);
    private delegate void S2(IntPtr a, int b);
    private delegate void SB(IntPtr a, byte b);
    private static readonly List<Delegate> Kept = new List<Delegate>();
    private static void Answer(string name, Delegate d) { Kept.Add(d); WatchTests.mono_add_internal_call("UnityEngine." + name, Marshal.GetFunctionPointerForDelegate(d)); }
    private static void Give(IntPtr to, params float[] v) { Marshal.Copy(v, 0, to, v.Length); }
    private static float[] Take(IntPtr from, int n) { float[] v = new float[n]; Marshal.Copy(from, v, 0, n); return v; }

    private static void Engine()
    {
        WatchTests.Engine();
        Action<string, Func<Node, float[]>, Action<Node, float[]>, int> value = (name, get, set, n) =>
        {
            Answer(name.Replace("$", "get_") + "_Injected", new P2((s, v) => Give(v, get(Nodes[s]))));
            if (set != null) Answer(name.Replace("$", "set_") + "_Injected", new P2((s, v) => set(Nodes[s], Take(v, n))));
        };
        value("RectTransform::$anchorMin", n => n.Min, (n, v) => n.Min = v, 2);
        value("RectTransform::$anchorMax", n => n.Max, (n, v) => n.Max = v, 2);
        value("RectTransform::$anchoredPosition", n => n.Pos, (n, v) => n.Pos = v, 2);
        value("RectTransform::$sizeDelta", n => n.Size, (n, v) => n.Size = v, 2);
        value("RectTransform::$pivot", n => n.Pivot, null, 2);
        value("RectTransform::$rect", n => new[] { -n.Pivot[0] * n.Wide(0), -n.Pivot[1] * n.Wide(1), n.Wide(0), n.Wide(1) }, null, 4);
        value("Transform::$localScale", n => n.Scale, (n, v) => n.Scale = v, 3);
        value("Transform::$localPosition", n => new[] { n.Local(0), n.Local(1), 0f }, (n, v) => n.Pos = new[] { n.Pos[0] + v[0] - n.Local(0), n.Pos[1] + v[1] - n.Local(1) }, 3);
        value("Transform::$position", n => new[] { n.World(0), n.World(1), 0f }, null, 3);
        value("Transform::$rotation", n => new[] { 0f, 0f, 0f, 1f }, null, 4);
        value("Transform::$localToWorldMatrix", n => new[] { n.WorldScale(0), 0, 0, 0, 0, n.WorldScale(1), 0, 0, 0, 0, 1, 0, n.World(0), n.World(1), 0, 1 }, null, 16);
        Answer("Transform::InverseTransformPoint_Injected", new P3((s, v, to) => { Node n = Nodes[s]; float[] p = Take(v, 3); Give(to, (p[0] - n.World(0)) / n.WorldScale(0), (p[1] - n.World(1)) / n.WorldScale(1), p[2]); }));
        Answer("Transform::get_childCount_Injected", new I1(s => Nodes[s].Kids.Count));
        Answer("Transform::GetChild_Injected", new R2((s, i) => Handle(Nodes[s].Kids[i].Tf)));
        Answer("Transform::GetParent_Injected", new R1(s => Nodes[s].Parent == null ? IntPtr.Zero : Handle(Nodes[s].Parent.Tf)));
        Answer("Transform::GetSiblingIndex_Injected", new I1(s => Nodes[s].Parent.Kids.IndexOf(Nodes[s])));
        Action<Node, int> place = (n, i) => { n.Parent.Kids.Remove(n); n.Parent.Kids.Insert(Math.Max(0, Math.Min(i, n.Parent.Kids.Count)), n); };
        Answer("Transform::SetSiblingIndex_Injected", new S2((s, i) => place(Nodes[s], i)));
        Answer("Transform::SetAsFirstSibling_Injected", new S1(s => place(Nodes[s], 0)));
        Answer("GameObject::get_transform_Injected", new R1(s => Handle(Nodes[s].Tf)));
        Answer("Component::get_transform_Injected", new R1(s => Handle(Nodes[s].Tf)));
        Answer("Component::get_gameObject_Injected", new R1(s => Handle(Nodes[s].Go)));
        Answer("GameObject::get_activeSelf_Injected", new B1(s => (byte)(Nodes[s].Active ? 1 : 0)));
        Answer("GameObject::get_activeInHierarchy_Injected", new B1(s => (byte)(Nodes[s].Shown ? 1 : 0)));
        Answer("GameObject::SetActive_Injected", new SB((s, on) => { Nodes[s].Active = on != 0; Wake(Nodes[s]); }));
        // The game's own things (consoles, chips) have no place on the screen, and no components here.
        P3 fast = (s, type, to) => { Node n; Component c = Nodes.TryGetValue(s, out n) ? Part(n, (Type)Object_(type)) : null; if (!ReferenceEquals(c, null)) Store(to - IntPtr.Size, c); };
        Answer("Component::GetComponentFastPath_Injected", fast);
        Answer("GameObject::GetComponentFastPath_Injected", fast);
        Answer("GameObject::GetComponent_Injected", new R4((s, type) => Handle(Part(Nodes[s], (Type)Object_(type)))));
        Answer("GameObject::GetComponentInParent_Injected", new R3((s, type, hidden) => { Type t = (Type)Object_(type); for (Node n = Nodes[s]; n != null; n = n.Parent) if ((hidden != 0 || n.Shown) && Part(n, t) != null) return Handle(Part(n, t)); return IntPtr.Zero; }));
        Answer("GameObject::GetComponentInChildren_Injected", new R3((s, type, hidden) => { Type t = (Type)Object_(type); return Handle(Nodes[s].All().Where(n => hidden != 0 || n.Shown).Select(n => Part(n, t)).FirstOrDefault(c => c != null)); }));
        Answer("GameObject::GetComponentsInternal_Injected", new R7((s, type, typed, deep, hidden, back, list) =>
        {
            Type t = (Type)Object_(type);
            Component[] found = (deep != 0 ? Nodes[s].All() : new[] { Nodes[s] }).Where(n => hidden != 0 || n.Shown).SelectMany(n => n.Parts).Where(t.IsInstanceOfType).ToArray();
            Array all = Array.CreateInstance(typed != 0 ? t : typeof(Component), found.Length);
            Array.Copy(found, all, found.Length);
            return Raw(all);
        }));
        Answer("GameObject::Internal_AddComponentWithType_Injected", new R4((s, type) => { Component c = (Component)Own(Nodes[s], (Type)Object_(type)); Nodes[s].Parts.Add(c); return Handle(c); }));
        Answer("Object::Internal_CloneSingleWithParent_Injected", new R3((s, parent, stays) => { Node n = Copy(Nodes[s], Nodes[parent]); n.Name += "(Clone)"; Wake(n); return Handle(n.Go); }));
        Answer("Object::DestroyImmediate_Injected", new SB((s, assets) => { Node n = Nodes[s]; n.Parent.Kids.Remove(n); }));
        Answer("Behaviour::set_enabled_Injected", new SB((s, on) => { }));
        Answer("Behaviour::get_enabled_Injected", new B1(s => 1));
        Answer("CanvasGroup::set_interactable_Injected", new SB((s, on) => { }));
    }

    // ---------------------------------------------------------------- the game's part that is stood in for

    /// <summary>The modules' panels: the root and its Container fill what they are in, as in every one of the game's.</summary>
    private sealed class Panels : ResourcesAPI
    {
        internal static readonly Dictionary<string, Node> Made = new Dictionary<string, Node>();
        protected override UnityEngine.Object Load(string path, Type type)
        {
            if (!path.StartsWith(Folder + "NavMod", StringComparison.Ordinal)) return null;
            string name = path.Substring(Folder.Length);
            Node n;
            if (!Made.TryGetValue(name, out n)) Made[name] = n = Module(name, null);
            return n.Go;
        }
    }
    private static Node Module(string name, Node parent)
    {
        Node n = Make(name, parent, typeof(NavModBase)), box = Make("Container", n, typeof(Image), typeof(CanvasGroup), typeof(Drag)), inside = Make("Display", box);
        inside.Min = new[] { 0.1f, 0.25f }; inside.Max = new[] { 0.9f, 0.95f };
        return n;
    }

    private static readonly Dictionary<CondOwner, List<CondOwner>> Racks = new Dictionary<CondOwner, List<CondOwner>>();
    private static int arrows, plates;
    private static class Stubs
    {
        internal static bool Skip() { return false; }
        internal static bool No(ref bool __result) { __result = false; return false; }
        internal static bool Rack(CondOwner __instance, ref List<CondOwner> __result) { __result = new List<CondOwner>(Racks[__instance]); return false; }
        internal static bool Trigger(ref CondTrigger __result) { __result = null; return false; }
        internal static bool Find(Transform __instance, string n, ref Transform __result) { Node k = Of(__instance).Kids.FirstOrDefault(x => x.Name == n); __result = k == null ? null : k.Tf; return false; }
        internal static bool Name(UnityEngine.Object __instance, ref string __result) { Node n; __result = Nodes.TryGetValue((IntPtr)Ptr.GetValue(__instance), out n) ? n.Name : "?"; return false; }
        internal static bool Rename(UnityEngine.Object __instance, string value) { Of(__instance).Name = value; return false; }
        internal static bool Arrows() { arrows++; return false; }
        internal static bool Plate(GUIOrbitDraw gui) { if (Kind(gui, "Paged") == null) return true; plates++; return false; }
    }
    /// <summary>A module the game has not got, put on the board as Flight Plan puts Cruise there and Torchship Air Data: before the chips are looked at, by a hook of ordinary priority.</summary>
    private static class Another
    {
        internal const string Name = "NavModCruise", At = "0|0.20|0.25|0.40";
        internal static void Prefix() { if (Mod(Name) == null) { Node n = Module(Name, board); n.Active = false; } }
    }
    private static object Kind(GUIOrbitDraw gui, string of) { return torch.GetType("Torchship.Consoles", true).GetMethod(of, Any).Invoke(null, new object[] { gui }); }

    // ---------------------------------------------------------------- consoles and chips

    private static Dictionary<string, JsonGUIPropMap> maps;
    private static int ids;
    private static CondOwner Thing(string name, params string[] conds)
    {
        CondOwner c = WatchTests.Alive<CondOwner>();
        c.strName = name; WatchTests.Set(c, "_strID", name + " " + ++ids);
        c.mapConds = new Dictionary<string, Condition>();
        foreach (string n in conds) { Condition k = (Condition)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Condition)); k.strName = n; k.fCount = 1.0; c.mapConds[n] = k; }
        c.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
        JsonCOOverlay chip;
        string[] own = (DataHandler.dictCOOverlays.TryGetValue(name, out chip) ? chip.mapGUIPropMaps : DataHandler.dictCOs[name].mapGUIPropMaps) ?? new string[0];
        for (int i = 0; i + 1 < own.Length; i += 2) { JsonGUIPropMap m; if (maps.TryGetValue(own[i + 1], out m)) c.mapGUIPropMaps[own[i]] = DataHandler.ConvertStringArrayToDict(m.dictGUIPropMap); }
        DataHandler.mapCOs[c.strID] = c;
        return c;
    }
    private static CondOwner Chip(string module, bool damaged = false) { return damaged ? Thing("Itm" + module, "IsDamaged") : Thing("Itm" + module); }
    private static CondOwner Desk(string kind, params CondOwner[] rack)
    {
        CondOwner n = kind == "StationNav" ? Thing("ItmStationNav", "IsNavStation") : Thing("Itm" + kind, "IsNavStation", "Is" + kind);
        Racks[n] = rack.ToList();
        return n;
    }
    private static string[] everything;
    private static CondOwner[] FullSet() { return everything.Select(m => Chip(m)).ToArray(); }

    private static Node screen, board, tray;
    private static GUIOrbitDraw gui;
    private static EditMenu menu;
    private static BepInEx.Configuration.ConfigEntry<int> size;

    /// <summary>The nav screen afresh, on a display of this size, with nothing on it but the two modules the game keeps there.</summary>
    private static void Screen(float wide, float high, float scale)
    {
        screen = Make("Canvas", null); screen.Scene = true;
        screen.Size = new[] { wide / scale, high / scale }; screen.Scale = new[] { scale, scale, 1f }; screen.Pos = new[] { wide / 2, high / 2 };
        board = Make("GUIOrbitDraw", screen, typeof(GUIOrbitDraw));
        board.Min = new[] { 0.071f, 0.063f }; board.Max = new[] { 0.93f, 0.951f };
        gui = (GUIOrbitDraw)board.Parts[1];
        foreach (string m in new[] { "NavModMap", "NavModControls" }) Module(m, board).Active = false;
        Make("pnlPegboardBG", board);
        tray = Make("pnlEdit", board, typeof(EditMenu)); tray.Active = false;
        menu = (EditMenu)tray.Parts[1];
        WatchTests.Set(menu, "_srContent", Make("content", tray).Tf);
        WatchTests.Set(menu, "_spawnedItems", new Dictionary<CondOwner, GameObject>());
        WatchTests.Set(gui, "_editMenu", menu);
        WatchTests.Set(gui, "_navMods", new Dictionary<string, CondOwner>());
        WatchTests.Set(gui, "dictPropMap", new Dictionary<string, string>());
        GUIOrbitDraw.Instance = gui;
        CrewSim.goUI = board.Go;
        Wake(screen);
    }
    private static Dictionary<string, CondOwner> Known { get { return (Dictionary<string, CondOwner>)AccessTools.Field(typeof(GUIOrbitDraw), "_navMods").GetValue(gui); } }
    private static readonly MethodInfo LoadModules = AccessTools.Method(typeof(GUIOrbitDraw), "LoadModules"), Screws = AccessTools.Method(typeof(GUIOrbitDraw), "ToggleEditMode", new Type[0]), SetData = AccessTools.Method(typeof(GUIData), "SetData");

    /// <summary>A console opened, as GUIOrbitDraw.Init does it.</summary>
    private static void Open(CondOwner nav)
    {
        Known.Clear();
        SetData.Invoke(gui, new object[] { nav, nav.mapGUIPropMaps["Panel A"], "Panel A" });
        gui.COSelfBase();       // Init asks for it too, and the screen does not find its console until something has
        LoadModules.Invoke(gui, new object[] { nav });
    }
    private static void Turn() { Screws.Invoke(gui, null); }

    private static List<Node> Modules { get { return board.Kids.Where(k => k.Parts.Any(p => p is NavModBase)).ToList(); } }
    private static List<Node> Showing { get { return Modules.Where(m => m.Active).ToList(); } }
    private static Node Mod(string name) { return board.Kids.FirstOrDefault(k => k.Name == name); }
    /// <summary>Where a rectangle is seen, as shares of the panel: left, bottom, right, top.</summary>
    private static double[] Seen(Node n)
    {
        Vector3[] c = new Vector3[4], b = new Vector3[4];
        n.Tf.GetWorldCorners(c); board.Tf.GetWorldCorners(b);
        return new double[] { (c[0].x - b[0].x) / (b[2].x - b[0].x), (c[0].y - b[0].y) / (b[2].y - b[0].y), (c[2].x - b[0].x) / (b[2].x - b[0].x), (c[2].y - b[0].y) / (b[2].y - b[0].y) };
    }
    private static bool Near(double[] a, double[] b, double by = 2e-5) { return a.Zip(b, (x, y) => Math.Abs(x - y)).All(d => d <= by); }
    private static double[] Place(string text) { return text.Split('|').Select(t => double.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); }
    private static string Usual(string module) { return Chip(module).mapGUIPropMaps["NavMod"]["strDefaultPos"]; }
    private static Dictionary<string, string> Layout(CondOwner nav) { Dictionary<string, string> l; return nav.mapGUIPropMaps.TryGetValue("NavModConfig", out l) ? l : new Dictionary<string, string>(); }
    private static string Text(CondOwner nav) { return string.Join(" ", Layout(nav).Where(l => l.Value != "").OrderBy(l => l.Key, StringComparer.Ordinal).Select(l => l.Key.Substring(6) + "=" + l.Value).ToArray()); }

    /// <summary>Every module shown is where the layout says, the size it should be there, inside the panel and clear of the rest.</summary>
    private static string Unsound(CondOwner nav, int percent)
    {
        List<string> bad = new List<string>();
        List<Node> on = Showing;
        foreach (Node m in on)
        {
            string kind = m.Name.EndsWith("Dmg") ? m.Name.Substring(0, m.Name.Length - 3) : m.Name;
            double[] at = Seen(m.Kids[0]), usual = Place(Usual(kind));
            if (!Near(Seen(m), new double[] { 0, 0, 1, 1 })) bad.Add(m.Name + "'s own rectangle does not cover the panel");
            if (!Layout(nav).ContainsKey(kind) || !Near(at, Place(Layout(nav)[kind]))) bad.Add(m.Name + " is not where the layout says");
            for (int i = 0; i < 2; i++)
            {
                double is_ = at[i + 2] - at[i], due = Math.Floor((usual[i + 2] - usual[i]) * percent + 0.5 + 1e-6) / 100;
                if (Math.Abs(is_ - due) > 2e-5) bad.Add(m.Name + " is " + is_.ToString("0.0000") + " for " + due);
            }
            if (at[0] < -1e-5 || at[1] < -1e-5 || at[2] > 1 + 1e-5 || at[3] > 1 + 1e-5) bad.Add(m.Name + " is off the panel");
            foreach (Node o in on) if (o != m) { double[] b = Seen(o.Kids[0]); if (at[0] < b[2] - 1e-5 && b[0] < at[2] - 1e-5 && at[1] < b[3] - 1e-5 && b[1] < at[3] - 1e-5) bad.Add(m.Name + " overlaps " + o.Name); }
        }
        return string.Join("; ", bad.Take(4).ToArray());
    }

    /// <summary>One module taken out of the tray with the mouse and let go with its lower left corner at this place on the panel, give or take the hand's shake. Says whether it fitted.</summary>
    private static bool Mount(string module, double x, double y, double shake = 0.002)
    {
        Node w = Make("card", tray, typeof(NavModWrapper));
        NavModWrapper card = (NavModWrapper)w.Parts[1];
        WatchTests.Set(card, "_navModName", module); WatchTests.Set(card, "_orbitDrawTf", board.Tf); WatchTests.Set(card, "_editMenuRef", menu);
        Vector3[] b = new Vector3[4];
        board.Tf.GetWorldCorners(b);
        Vector2 hand = new Vector2(b[0].x + (b[2].x - b[0].x) * 0.45f, b[0].y + (b[2].y - b[0].y) * 0.5f);
        PointerEventData e = new PointerEventData(null) { position = hand };
        card.OnBeginDrag(e);
        double[] from = Seen(Mod(module).Kids[0]);
        e.position = hand + new Vector2((float)((x + shake - from[0]) * (b[2].x - b[0].x)), (float)((y - shake - from[1]) * (b[2].y - b[0].y)));
        card.OnDrag(e);
        card.OnEndDrag(e);
        if (tray.Kids.Contains(w)) tray.Kids.Remove(w);
        return ((Drag)Mod(module).Kids[0].Parts.First(p => p is Drag)).Fits;
    }

    // One way of having all twenty on the panel at 80, found by trying: the lower left corners, in hundredths.
    private static readonly Dictionary<string, int[]> AllTwenty = new Dictionary<string, int[]>
    {
        { "NavModControlToggle", new[] { 28, 80 } }, { "NavModControls", new[] { 52, 0 } }, { "NavModCoursePlot", new[] { 72, 0 } }, { "NavModDiagnostics", new[] { 60, 64 } }, { "NavModDisplayControls", new[] { 0, 64 } },
        { "NavModDuhrt", new[] { 88, 64 } }, { "NavModEngineMode", new[] { 20, 64 } }, { "NavModFlightDynamics", new[] { 72, 32 } }, { "NavModMap", new[] { 0, 0 } }, { "NavModMooringControl", new[] { 68, 64 } },
        { "NavModReserves", new[] { 48, 64 } }, { "NavModSensorsMFD", new[] { 52, 32 } }, { "NavModTargetData", new[] { 92, 32 } }, { "NavModTimeZoom", new[] { 0, 80 } }, { "NavModTorchDrive", new[] { 32, 32 } },
        { "NavModTransponder", new[] { 72, 48 } }, { "NavModWarnings", new[] { 28, 64 } }, { "NavModWeaponsMFD", new[] { 32, 0 } }, { "NavModFire3x3", new[] { 92, 0 } }, { "NavModFire2x2", new[] { 36, 80 } },
    };

    // ---------------------------------------------------------------- the checks

    private static int Main(string[] args)
    {
        torch = Assembly.LoadFrom(args[0]);
        Console.WriteLine("The wide nav console in use, on the game's own nav screen");
        Engine();
        string home = WatchTests.Home("ts-wide-run");
        string[] roots = args[1].Split(':');
        EquipmentTests.Load(roots);
        EquipmentTests.AdAspera(args[0]);
        string why = (string)torch.GetType("Torchship.Equipment", true).GetMethod("Make", Any).Invoke(null, new object[] { true });
        Check("the mod makes its parts", why == null, why);
        maps = new Dictionary<string, JsonGUIPropMap>();
        EquipmentTests.Read(roots, "guipropmaps", maps);
        DataHandler.dictCOOverlays = new Dictionary<string, JsonCOOverlay>();
        EquipmentTests.Read(roots, "cooverlays", DataHandler.dictCOOverlays);
        DataHandler.mapCOs = new Dictionary<string, CondOwner>();
        everything = DataHandler.dictLoot["ItmNavStationModsAll"].GetAllLootNames().Select(n => n.Substring(3)).ToArray();
        ResourcesAPI.overrideAPI = new Panels();
        AudioManager.am = WatchTests.Alive<AudioManager>();

        ManualLogSource log = new ManualLogSource("Torchship");
        log.LogEvent += (o, e) => { if ((e.Level & (LogLevel.Error | LogLevel.Fatal | LogLevel.Warning)) != 0) Check("nothing goes wrong inside a hook", false, Convert.ToString(e.Data)); };
        Type plugin = torch.GetType("Torchship.Plugin", true);
        plugin.GetField("Log", Any).SetValue(null, log);
        var file = new BepInEx.Configuration.ConfigFile(System.IO.Path.Combine(home, "wide.cfg"), false) { SaveOnConfigSet = false };
        int[] sizes = (int[])torch.GetType("Torchship.ConsoleModel", true).GetField("Sizes", Any).GetValue(null);
        size = file.Bind("Test", "WideModuleSize", 80, new BepInEx.Configuration.ConfigDescription("", new BepInEx.Configuration.AcceptableValueList<int>(sizes)));
        plugin.GetField("WideSize", Any).SetValue(null, size);

        Harmony mods = new Harmony("test.mods"), stubs = new Harmony("test.stubs");
        Action<MethodBase, string> stub = (m, name) => { if (m == null) throw new Exception("no such routine for " + name); stubs.Patch(m, new HarmonyMethod(typeof(Stubs).GetMethod(name, Any)) { priority = Priority.Last }); };
        stub(AccessTools.Method(typeof(CondOwner), "GetCOsSafe"), "Rack");
        stub(typeof(DataHandler).GetMethods(Any).Single(m => m.Name == "GetCondTrigger" && m.GetParameters().Length == 1), "Trigger");
        stub(AccessTools.Method(typeof(Transform), "Find", new[] { typeof(string) }), "Find");
        stub(AccessTools.PropertyGetter(typeof(UnityEngine.Object), "name"), "Name");
        stub(AccessTools.PropertySetter(typeof(UnityEngine.Object), "name"), "Rename");
        stub(AccessTools.Method(typeof(EditMenu), "SpawnItem", new[] { typeof(CondOwner) }), "Skip");
        stub(AccessTools.Method(typeof(EditMenu), "SetBackgroundText"), "Skip");
        stub(AccessTools.Method(typeof(Drag), "SpawnMenuItem"), "Skip");
        stub(AccessTools.Method(typeof(NavModWrapper), "MouseIsOverUs"), "No");
        stub(AccessTools.PropertyGetter(typeof(CrewSim), "Paused"), "No");
        stub(AccessTools.PropertySetter(typeof(CrewSim), "Paused"), "Skip");
        stub(AccessTools.PropertySetter(typeof(CrewSim), "bPauseLock"), "Skip");
        stub(AccessTools.Method(typeof(CrewSim), "UnlockAchievement"), "Skip");
        stub(AccessTools.Method(typeof(CrewSim), "SetUIArrows"), "Arrows");
        foreach (MethodInfo m in typeof(AudioManager).GetMethods(Any).Where(m => m.Name == "PlayAudioEmitter")) stub(m, "Skip");

        // The stock console before any of our hooks is fitted, to be the same after.
        Screen(1920, 1080, 1f);
        CondOwner plain = Desk("StationNav", FullSet());
        Open(plain);
        Func<string> look = () => string.Join(" ", Modules.OrderBy(m => m.Name, StringComparer.Ordinal).Select(m => m.Name + (m.Active ? "+" : "-") + string.Join(",", m.Min.Concat(m.Max).Concat(m.Scale).Concat(m.Kids[0].Min).Concat(m.Kids[0].Max).Select(f => f.ToString("0.######")).ToArray())).ToArray());
        string asLoaded = look();
        Turn(); Turn();
        string asSaved = Text(plain), afterTray = look();
        Check("a stock console, without the mod: " + Showing.Count + " of the " + everything.Length + " modules have a place in its layout", everything.Length == 20 && Showing.Count >= 10);

        foreach (string t in new[] { "ConsoleLoad", "ConsoleSave", "ConsoleSwitch", "ConsoleScrews" })
        {
            string bad = null; int n = 0;
            try { n = mods.CreateClassProcessor(torch.GetType("Torchship." + t, true)).Patch().Count; } catch (Exception e) { bad = (e.InnerException ?? e).Message; }
            Check("Harmony fits " + t + " to its routine", bad == null && n == 1, bad ?? n.ToString());
        }
        stub(AccessTools.Method(torch.GetType("Torchship.NamePlate", true), "Fit"), "Plate");

        Screen(1920, 1080, 1f);
        plain = Desk("StationNav", FullSet());
        Open(plain);
        bool same = look() == asLoaded;
        Turn(); Turn();
        Check("with it, a stock console loads, edits and saves to the same rectangles, scales and layout", same && look() == afterTray && Text(plain) == asSaved);

        foreach (float[] d in new[] { new[] { 1920f, 1080f, 1f }, new[] { 1280f, 720f, 0.6667f }, new[] { 3440f, 1440f, 1.3333f } }) InUse(d);
        Settings();
        Between();

        Console.WriteLine(failed == 0 ? "All " + passed + " wide console checks passed." : failed + " of " + (passed + failed) + " wide console checks FAILED.");
        return failed == 0 ? 0 : 1;
    }

    /// <summary>A new wide console: a full set put on it by hand, on one size of screen.</summary>
    private static void InUse(float[] d)
    {
        string with = d[0] + " x " + d[1] + ": ";
        Screen(d[0], d[1], d[2]);
        CondOwner wide = Desk("TsStationNavWide", FullSet());
        plates = arrows = 0;
        Open(wide);
        Check(with + "a new one opens with nothing on it and all twenty modules in the tray", Showing.Count == 0 && Known.Count == 20 && Modules.Count == 20 && Text(wide) == "");
        Check(with + "each has its usual place at 80%, from the panel's lower left corner", Modules.All(m => Near(Seen(m.Kids[0]), Place(Usual(m.Name)).Select(v => v * 0.8).ToArray())), string.Join(" ", Modules.Where(m => !Near(Seen(m.Kids[0]), Place(Usual(m.Name)).Select(v => v * 0.8).ToArray())).Select(m => m.Name).ToArray()));
        Vector2 asStock = new Vector2(board.Wide(0), board.Wide(1));
        Check(with + "what is in a module is laid out in the room it has on a stock console, and drawn at 80%", Modules.All(m => { double[] u = Place(Usual(m.Name)); Rect r = m.Kids[0].Tf.rect; return Math.Abs(r.width - asStock.x * (u[2] - u[0])) < 0.02 && Math.Abs(r.height - asStock.y * (u[3] - u[1])) < 0.02 && m.Scale[0] == 0.8f && m.Scale[1] == 0.8f && m.Scale[2] == 1f; }));

        Turn();
        List<string> refused = new List<string>();
        foreach (var m in AllTwenty) if (!Mount(m.Key, m.Value[0] / 100.0, m.Value[1] / 100.0)) refused.Add(m.Key);
        Check(with + "all twenty stock modules go on the one panel together, dragged there from the tray, and the game says each fits", refused.Count == 0 && Showing.Count == 20, string.Join(", ", refused.ToArray()));
        Check(with + "each lands on the hundredth it was let go nearest to, where it is seen to be", AllTwenty.All(m => { double[] s = Seen(Mod(m.Key).Kids[0]); return Math.Abs(s[0] - m.Value[0] / 100.0) < 2e-5 && Math.Abs(s[1] - m.Value[1] / 100.0) < 2e-5; }),
            string.Join(" ", AllTwenty.Where(m => Math.Abs(Seen(Mod(m.Key).Kids[0])[0] - m.Value[0] / 100.0) >= 2e-5).Select(m => m.Key + " " + Seen(Mod(m.Key).Kids[0])[0]).ToArray()));
        Turn();
        string first = Text(wide), bad = Unsound(wide, 80);
        double filled = AllTwenty.Keys.Sum(k => { double[] at = Place(Layout(wide)[k]); return (at[2] - at[0]) * (at[3] - at[1]); });
        Check(with + "with the tray closed they are all still there, saved as they are seen, none overlapping (" + (100 * filled).ToString("0") + "% of the panel)", Showing.Count == 20 && Layout(wide).Count == 20 && bad == "", bad);

        for (int i = 0; i < 30; i++) { Turn(); Turn(); }
        bool steady = Text(wide) == first;
        for (int i = 0; i < 30; i++) { Screen(d[0], d[1], d[2]); Open(wide); Turn(); Turn(); }
        bad = Unsound(wide, 80);
        Check(with + "after 30 more goes with the tray, and 30 on a screen made anew, not one has moved or grown", steady && Text(wide) == first && Showing.Count == 20 && bad == "", bad + " " + steady + " " + Showing.Count + " " + Text(wide));

        // A module nudged about many times: its size is always the same.
        Turn();
        Mod("NavModFire2x2").Active = false;        // back in the tray
        bool fits = Mount("NavModFire2x2", 0.60, 0.70);
        Check(with + "dropped on another module, it does not fit", !fits);
        Turn();
        Check(with + "... and goes back to the tray", !Mod("NavModFire2x2").Active && !Layout(wide).ContainsKey("NavModFire2x2") && Unsound(wide, 80) == "");
        Turn();
        fits = Mount("NavModFire2x2", 0.95, 0.90);
        Check(with + "nor does it hanging over the panel's edge", !fits);
        bool kept = true;
        for (int i = 0; i < 25; i++)
        {
            Mount("NavModFire2x2", 0.36 + 0.01 * (i % 5), 0.80 + 0.01 * (i % 4), 0.0031);
            double[] s = Seen(Mod("NavModFire2x2").Kids[0]);
            kept &= Math.Abs(s[2] - s[0] - 0.08) < 2e-5 && Math.Abs(s[3] - s[1] - 0.16) < 2e-5;
        }
        fits = Mount("NavModFire2x2", 0.36, 0.80);
        Turn();
        Check(with + "dragged 25 times, it is the same size, and it goes back where it was", kept && fits && Text(wide) == first);

        // The map. The game turns the mouse into a share of its display's rectangle (GUIOrbitDraw.MouseHandler).
        Node map = Mod("NavModMap").Kids[0].Kids[0];
        Vector3[] c = new Vector3[4];
        map.Tf.GetWorldCorners(c);
        bool lands = true;
        foreach (float x in new[] { 0f, 0.13f, 0.5f, 0.99f })
            foreach (float y in new[] { 0f, 0.31f, 1f })
            {
                Vector2 at;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(map.Tf, new Vector2(c[0].x + (c[2].x - c[0].x) * x, c[0].y + (c[2].y - c[0].y) * y), null, out at);
                lands &= Math.Abs((at.x - map.Tf.rect.x) / map.Tf.rect.width - x) < 1e-4 && Math.Abs((at.y - map.Tf.rect.y) / map.Tf.rect.height - y) < 1e-4;
            }
        Check(with + "a point of the small map under the mouse is the same point of the map by the game's sum", lands);

        Type consoles = torch.GetType("Torchship.Consoles", true);
        MethodInfo step = consoles.GetMethod("Switch", Any);
        Check(with + "it has one panel: no name plate, both arrows left to the game, and its tray does not touch them", plates == 0 && arrows == 0 && Kind(gui, "KindOn") != null && !(bool)step.Invoke(null, new object[] { IGUIHarness.DIR_LEFT }) && !(bool)step.Invoke(null, new object[] { IGUIHarness.DIR_RIGHT }));
        consoles.GetMethod("Arrows", Any).Invoke(null, null);       // would fail here if it wrote on one
    }

    /// <summary>The size changed with a layout in place.</summary>
    private static void Settings()
    {
        Screen(1920, 1080, 1f);
        // A stock console's own thirteen, which cover its whole panel.
        string[] whole = { "NavModSensorsMFD", "NavModTimeZoom", "NavModDisplayControls", "NavModControlToggle", "NavModReserves", "NavModWarnings", "NavModMap", "NavModControls", "NavModEngineMode", "NavModFlightDynamics", "NavModTransponder", "NavModDiagnostics", "NavModCoursePlot" };
        CondOwner wide = Desk("TsStationNavWide", FullSet());
        Open(wide); Turn();
        foreach (string m in whole) { double[] u = Place(Usual(m)); Mount(m, u[0] * 0.8, u[1] * 0.8); }
        Turn();
        string at80 = Text(wide);
        Check("a stock console's own arrangement, at 80", Showing.Count == 13 && Unsound(wide, 80) == "", Unsound(wide, 80) + " " + Showing.Count + " " + Text(wide));
        foreach (int to in new[] { 100, 80, 90, 80, 90, 100, 80 })
        {
            size.Value = to;
            string before = Text(wide);
            Open(wide);
            string bad = Unsound(wide, to);
            Check("opened with the setting at " + to + ": all 13 are there at that size, inside the panel, and none overlaps", Showing.Count == 13 && Layout(wide).Count == 13 && Known.Count == 20 && bad == "", bad + " " + Showing.Count + " " + Text(wide));
            string now = Text(wide);
            Turn(); Turn(); Open(wide); Turn(); Turn();
            Check("... and stay put after that", Text(wide) == now && Unsound(wide, to) == "");
            if (to == 100) Check("... each at its very place on a stock console", whole.All(m => Near(Seen(Mod(m).Kids[0]), Place(Usual(m)))));
        }
        size.Value = 100; Open(wide); size.Value = 80; Open(wide);
        CondOwner fresh = Desk("TsStationNavWide", FullSet());
        Open(fresh); Turn();
        foreach (var m in AllTwenty) Mount(m.Key, m.Value[0] / 100.0, m.Value[1] / 100.0);
        Turn();
        foreach (int to in new[] { 90, 100 })
        {
            size.Value = to;
            Open(fresh);
            string bad = Unsound(fresh, to);
            int on = Showing.Count;
            Check("a panel with all twenty on it, opened at " + to + ": " + on + " stay, and the other " + (20 - on) + " are in the tray", on >= 10 && on < 20 && Known.Count == 20 && Layout(fresh).Count == on && bad == "", bad);
            Turn();
            Check("... from where they can be mounted again, at that size", Modules.Count == 20 && Modules.Where(m => !m.Active).All(m => Near(Seen(m), new double[] { 0, 0, 1, 1 })));
            Turn();
        }
        size.Value = 80;
    }

    /// <summary>The screen kept up, or its modules kept, from one console to another.</summary>
    private static void Between()
    {
        Screen(1920, 1080, 1f);
        CondOwner wide = Desk("TsStationNavWide", FullSet()), plain = Desk("StationNav", FullSet()), two = Desk("TsStationNav2", FullSet()), tandem = Desk("TsStationNavTandem", FullSet());
        Open(plain); Turn(); Turn();
        string stock = Text(plain);
        Action<CondOwner, double> fill = (nav, by) => { Open(nav); Turn(); foreach (string m in new[] { "NavModMap", "NavModControls", "NavModTimeZoom", "NavModTorchDrive" }) { double[] u = Place(Usual(m)); Mount(m, u[0] * by, u[1] * by); } Turn(); };
        fill(wide, 0.8); fill(two, 1); fill(tandem, 1);
        Dictionary<CondOwner, string> was = new[] { wide, plain, two, tandem }.ToDictionary(n => n, n => Text(n));
        Dictionary<CondOwner, int> count = new Dictionary<CondOwner, int> { { wide, 4 }, { two, 4 }, { tandem, 4 }, { plain, Layout(plain).Values.Count(v => v != "") } };
        Func<CondOwner, int> of = n => n == wide ? 80 : 100;
        List<string> wrong = new List<string>();
        int changes = 0;
        CondOwner on = tandem;
        foreach (CondOwner a in was.Keys.ToArray())
            foreach (CondOwner b in was.Keys.ToArray())
                foreach (CondOwner to in new[] { a, b })
                {
                    if (to == on) continue;
                    gui.CrewSwitch(to);
                    changes++;
                    string how = on.strName + " to " + to.strName + ": ", bad = Unsound(to, of(to));
                    if (bad != "") wrong.Add(how + bad);
                    if (Showing.Count != count[to]) wrong.Add(how + Showing.Count + " shown for " + count[to]);
                    if (Modules.Any(m => m.Scale[0] != (to == wide ? 0.8f : 1f) || to != wide && !(m.Min.Concat(m.Max).SequenceEqual(new[] { 0f, 0f, 1f, 1f }) && m.Pos.Concat(m.Size).All(v => v == 0f)))) wrong.Add(how + "a module keeps the last console's scale");
                    if (changes % 3 == 0) { Turn(); Turn(); }
                    on = to;
                }
        Check("switched " + changes + " times between a stock console, a two-panel, a tandem and a wide one, every way: each shows its own modules, at its own size, and nothing else", wrong.Count == 0, string.Join("; ", wrong.Take(4).ToArray()));
        Check("and each layout is what it was", was.All(w => Text(w.Key) == w.Value));

        // A module of ours or another mod's.
        new Harmony("test.another").Patch(LoadModules, new HarmonyMethod(typeof(Another).GetMethod("Prefix", Any)));
        Screen(1920, 1080, 1f);
        CondOwner own = Chip("NavModMap"), with = Desk("TsStationNavWide", own);
        own.mapGUIPropMaps["NavMod"] = new Dictionary<string, string> { { "strGUIPrefab", Another.Name }, { "strGUIPrefabDmg", Another.Name + "Dmg" }, { "strDefaultPos", Another.At } };
        Open(with);
        Node added = Mod(Another.Name);
        Check("a module that a mod adds to the board itself is drawn small like the rest, from the first time", added.Scale[0] == 0.8f && Near(Seen(added), new double[] { 0, 0, 1, 1 }) && Near(Seen(added.Kids[0]), new[] { 0, 0.16, 0.20, 0.32 }));
        Turn();
        bool goes = Mount(Another.Name, 0.8, 0.84);
        Turn();
        Check("... is mounted and saved so", goes && Layout(with)[Another.Name] == "0.80|0.84|1.00|1.00", Text(with));
        gui.CrewSwitch(plain);

        // One chip moved from console to console. It carries no size with it.
        CondOwner chip = Racks[wide].Single(c => c.strName == "ItmNavModTorchDrive");
        CondOwner bare = Desk("StationNav"); bare.mapGUIPropMaps["NavModConfig"].Clear();
        Racks[wide].Remove(chip); Racks[bare].Add(chip);
        gui.CrewSwitch(wide);
        Check("a chip taken out of the wide console gives up its place there", Showing.Count == 3 && !Layout(wide).ContainsKey("NavModTorchDrive"));
        gui.CrewSwitch(bare); Turn();
        Check("in a stock one it goes on at its full size", Mount("NavModTorchDrive", 0, 0.1));
        Turn();
        Check("... and is saved so", Layout(bare)["NavModTorchDrive"] == "0.00|0.10|0.25|0.50" && Unsound(bare, 100) == "", Text(bare));
        Racks[bare].Remove(chip); Racks[wide].Add(chip);
        gui.CrewSwitch(wide); Turn();
        Check("and back in the wide one it is loose, and goes on at 80%", !Mod("NavModTorchDrive").Active && Mount("NavModTorchDrive", 0, 0.30));
        Turn();
        Check("... and is saved so", Layout(wide)["NavModTorchDrive"] == "0.00|0.30|0.20|0.62" && Unsound(wide, 80) == "", Text(wide));

        // A damaged chip has a panel of its own, made only now, after the rest were drawn small.
        CondOwner hurt = Desk("TsStationNavWide", Chip("NavModReserves", true));
        gui.CrewSwitch(hurt); Turn();
        Node broken = Mod("NavModReservesDmg");
        Check("a damaged module's own panel is drawn small too", broken != null && broken.Scale[0] == 0.8f && Mount("NavModReservesDmg", 0.4, 0.4));
        Turn();
        Check("... and is saved at that size", Text(hurt) == "Reserves=0.40|0.40|0.52|0.56" && Unsound(hurt, 80) == "", Text(hurt));
        gui.CrewSwitch(plain);
        Check("after all that a stock console is as it was", Text(plain) == stock && Unsound(plain, 100) == "" && Modules.All(m => m.Scale[0] == 1f));
    }
}
