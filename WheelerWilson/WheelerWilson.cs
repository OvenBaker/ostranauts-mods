// Wheeler & Wilson: markings for your ship. This first part is the stencil tool: paint symbols,
// letters, numbers and your own logo onto floor tiles. Sewing (repairs and suit patches) follows.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace WheelerWilson
{
    [BepInPlugin(Guid, "Wheeler & Wilson", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.wheelerwilson";
        public const string Version = "0.1.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, Lit;
        internal static ConfigEntry<KeyboardShortcut> Key;
        internal static ConfigEntry<float> Opacity;
        internal static string LogoFolder;
        private static readonly HashSet<string> Reported = new HashSet<string>();

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "Draw floor markings and offer the stencil tool. Off hides them; nothing is deleted.");
            Key = Config.Bind("Stencil", "Key", new KeyboardShortcut(KeyCode.G, KeyCode.LeftControl), "Opens and closes the stencil tool.");
            Opacity = Config.Bind("Stencil", "Opacity", 0.9f,
                new ConfigDescription("How solid the paint is. 1 = fully opaque.", new AcceptableValueRange<float>(0.2f, 1f)));
            Lit = Config.Bind("Stencil", "Lit", true,
                "Markings take the ship's lighting like the floor they are on. Off: they are drawn at full brightness, for use if they do not show up.");
            LogoFolder = Path.Combine(Paths.ConfigPath, "WheelerWilson");
            LogoFolder = Path.Combine(LogoFolder, "logos");
            try { Directory.CreateDirectory(LogoFolder); } catch (Exception e) { Once("Making the logos folder failed", e); }
            new Harmony(Guid).PatchAll();
            Log.LogInfo("Wheeler & Wilson " + Version + " loaded. Your own logos go in " + LogoFolder);
        }

        private void Update()
        {
            try
            {
                if (Key.Value.IsDown()) Tool.Toggle();
                Tool.Work();
                Paint.Keep();
            }
            catch (Exception e) { Once("The stencil tool failed", e); }
        }

        private void OnGUI()
        {
            try { Tool.Draw(); }
            catch (Exception e) { Once("Drawing the stencil tool failed", e); }
        }

        internal static void Once(string what, Exception e)
        {
            if (Reported.Add(what)) Log.LogError(what + ": " + e);
        }
    }

    /// <summary>The symbols: the built-in set from inside the DLL, and the player's own PNGs from the logos folder.</summary>
    internal static class Art
    {
        internal sealed class Symbol { public string Id, Name; public Texture2D Tex; public bool Own; }

        internal static readonly List<Symbol> All = new List<Symbol>();
        private static readonly Dictionary<string, Symbol> ById = new Dictionary<string, Symbol>();
        private static readonly Dictionary<string, Texture2D> Tinted = new Dictionary<string, Texture2D>();
        private static bool loaded;

        internal static readonly Color[] Colours =
        {
            new Color(0.93f, 0.93f, 0.90f), new Color(1f, 0.77f, 0.24f), new Color(0.95f, 0.45f, 0.12f), new Color(0.80f, 0.16f, 0.14f),
            new Color(0.25f, 0.52f, 0.85f), new Color(0.30f, 0.68f, 0.36f), new Color(0.08f, 0.08f, 0.09f)
        };
        internal static readonly string[] ColourNames = { "White", "Yellow", "Orange", "Red", "Blue", "Green", "Black" };

        internal static void Load(bool again = false)
        {
            if (loaded && !again) return;
            loaded = true;
            All.Clear(); ById.Clear();
            Assembly asm = typeof(Art).Assembly;
            string[] names = asm.GetManifestResourceNames();
            Array.Sort(names, StringComparer.Ordinal);
            foreach (string res in names)
            {
                if (!res.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                using (Stream s = asm.GetManifestResourceStream(res))
                {
                    if (s == null) continue;
                    byte[] data = new byte[s.Length];
                    s.Read(data, 0, data.Length);
                    string name = Path.GetFileNameWithoutExtension(res);
                    Add("s:" + name, Pretty(name), data, false);
                }
            }
            try
            {
                if (Directory.Exists(Plugin.LogoFolder))
                {
                    string[] files = Directory.GetFiles(Plugin.LogoFolder, "*.png");
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    foreach (string f in files)
                        Add("u:" + Path.GetFileNameWithoutExtension(f), Path.GetFileNameWithoutExtension(f), File.ReadAllBytes(f), true);
                }
            }
            catch (Exception e) { Plugin.Once("Reading your logos failed", e); }
            Plugin.Log.LogInfo("Stencils: " + All.Count + " symbols (" + All.FindAll(x => x.Own).Count + " of your own).");
        }

        private static string Pretty(string name)
        {
            int cut = name.IndexOf('_');
            string tail = cut >= 0 && (name.StartsWith("char_") || name.StartsWith("word_")) ? name.Substring(cut + 1) : name.Replace('_', ' ');
            return tail;
        }

        private static void Add(string id, string name, byte[] png, bool own)
        {
            Texture2D tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
            if (!tex.LoadImage(png)) return;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = id;
            // A marking covers whole tiles, 16 pixels each, and no more than 8 tiles a side.
            if (tex.width < 1 || tex.height < 1 || tex.width > 128 || tex.height > 128) { Plugin.Log.LogWarning(name + ".png is larger than 128 x 128 and was skipped."); return; }
            Symbol sym = new Symbol { Id = id, Name = name, Tex = tex, Own = own };
            All.Add(sym); ById[id] = sym;
        }

        internal static Symbol Get(string id) { Load(); Symbol s; return id != null && ById.TryGetValue(id, out s) ? s : null; }

        /// <summary>The symbol in a paint colour. The built-in set is white and takes the colour; your own art keeps its own (colour 0) or is tinted.</summary>
        internal static Texture2D Coloured(Symbol sym, int colour)
        {
            if (sym == null) return null;
            colour = Mathf.Clamp(colour, 0, Colours.Length - 1);
            float alpha = Plugin.Opacity.Value;
            string key = sym.Id + "|" + colour + "|" + alpha.ToString("0.00");
            Texture2D made;
            if (Tinted.TryGetValue(key, out made) && made != null) return made;
            Color tint = sym.Own && colour == 0 ? Color.white : Colours[colour];
            Color[] px = sym.Tex.GetPixels();
            for (int i = 0; i < px.Length; i++) px[i] = new Color(px[i].r * tint.r, px[i].g * tint.g, px[i].b * tint.b, px[i].a * alpha);
            made = new Texture2D(sym.Tex.width, sym.Tex.height, TextureFormat.ARGB32, false);
            made.filterMode = FilterMode.Point;
            made.wrapMode = TextureWrapMode.Clamp;
            made.SetPixels(px);
            made.Apply(false);
            made.name = key;
            Tinted[key] = made;
            return made;
        }
    }

    /// <summary>
    /// Markings on the deck. Each is kept on the floor piece under it, in that piece's saved
    /// properties, so it is saved with the ship and goes if the floor is taken up. It is drawn as
    /// its own quad just above the floor and below everything standing on it.
    /// </summary>
    internal static class Paint
    {
        internal const string MapKey = "WwDecals";
        private const float Lift = 0.012f;                  // above the floor (z -0.04), below anything else on the deck

        private sealed class Drawn { public GameObject Go; public Renderer Rend, FloorRend; public CondOwner Floor; public string Value; }
        private static readonly Dictionary<string, Drawn> Shown = new Dictionary<string, Drawn>();
        private static readonly List<string> Gone = new List<string>();
        private static readonly List<CondOwner> Here = new List<CondOwner>();
        private static Mesh quad;
        private static float looked = -10f;

        internal static CondOwner FloorAt(Ship ship, int x, int y)
        {
            if (ship == null) return null;
            Here.Clear();
            ship.GetCOsAtWorldCoords1(new Vector2(x, y), null, true, true, Here);
            foreach (CondOwner co in Here)
                if (co != null && co.strCODef != null && co.strCODef.StartsWith("ItmFloor", StringComparison.Ordinal) && co.HasCond("IsInstalled") && co.tf != null) return co;
            return null;
        }

        private static string Spot(CondOwner floor, int x, int y)
        {
            return (x - Mathf.RoundToInt(floor.tf.position.x)) + "," + (y - Mathf.RoundToInt(floor.tf.position.y));
        }

        internal static bool Stamp(Ship ship, int x, int y, string id, int rot, int colour)
        {
            CondOwner floor = FloorAt(ship, x, y);
            if (floor == null || floor.ship == null || floor.ship.IsStation(true)) return false;
            if (floor.mapGUIPropMaps == null) floor.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            Dictionary<string, string> map;
            if (!floor.mapGUIPropMaps.TryGetValue(MapKey, out map) || map == null) { map = new Dictionary<string, string>(); floor.mapGUIPropMaps[MapKey] = map; }
            map[Spot(floor, x, y)] = id + "|" + (rot & 3) + "|" + colour;
            Show(floor);
            return true;
        }

        internal static bool Erase(Ship ship, int x, int y)
        {
            CondOwner floor = FloorAt(ship, x, y);
            Dictionary<string, string> map;
            if (floor == null || floor.mapGUIPropMaps == null || !floor.mapGUIPropMaps.TryGetValue(MapKey, out map) || map == null) return false;
            bool had = map.Remove(Spot(floor, x, y));
            if (map.Count == 0) floor.mapGUIPropMaps.Remove(MapKey);
            if (had) Show(floor);
            return had;
        }

        /// <summary>Brings what is drawn for this floor piece into line with what is stored on it.</summary>
        private static void Show(CondOwner floor)
        {
            Dictionary<string, string> map = null;
            if (floor.mapGUIPropMaps != null) floor.mapGUIPropMaps.TryGetValue(MapKey, out map);
            string prefix = floor.strID + "|";
            Gone.Clear();
            foreach (KeyValuePair<string, Drawn> d in Shown)
                if (d.Key.StartsWith(prefix, StringComparison.Ordinal) && (map == null || !map.ContainsKey(d.Key.Substring(prefix.Length)) || map[d.Key.Substring(prefix.Length)] != d.Value.Value)) Gone.Add(d.Key);
            foreach (string k in Gone) Drop(k);
            if (map == null || !Plugin.Enabled.Value) return;
            foreach (KeyValuePair<string, string> e in map)
                if (!Shown.ContainsKey(prefix + e.Key)) Make(floor, e.Key, e.Value);
        }

        private static void Drop(string key)
        {
            Drawn d;
            if (!Shown.TryGetValue(key, out d)) return;
            if (d.Go != null) UnityEngine.Object.Destroy(d.Go);
            Shown.Remove(key);
        }

        private static void Make(CondOwner floor, string spot, string value)
        {
            string[] at = spot.Split(','), v = value.Split('|');
            int dx, dy, rot = 0, colour = 0;
            if (at.Length != 2 || !int.TryParse(at[0], out dx) || !int.TryParse(at[1], out dy) || v.Length < 1) return;
            if (v.Length > 1) int.TryParse(v[1], out rot);
            if (v.Length > 2) int.TryParse(v[2], out colour);
            Art.Symbol sym = Art.Get(v[0]);
            Texture2D tex = Art.Coloured(sym, colour);
            Renderer floorRend = floor.GetComponent<Renderer>();
            if (tex == null || floorRend == null) return;

            if (quad == null)
            {
                quad = new Mesh { name = "WwQuad" };
                quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
                quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
                quad.triangles = new[] { 0, 2, 1, 2, 3, 1, 0, 1, 2, 2, 1, 3 };        // both faces
                quad.RecalculateNormals();
            }
            MeshFilter stock = floor.GetComponent<MeshFilter>();
            GameObject go = new GameObject("WwDecal");
            go.layer = floor.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = stock != null && stock.sharedMesh != null ? stock.sharedMesh : quad;
            MeshRenderer rend = go.AddComponent<MeshRenderer>();
            Material mat;
            if (Plugin.Lit.Value && floorRend.sharedMaterial != null)
            {
                mat = new Material(floorRend.sharedMaterial);
                mat.SetTexture("_MainTex", tex);
                mat.mainTextureScale = Vector2.one;
                mat.mainTextureOffset = Vector2.zero;
                if (mat.HasProperty("_DmgPresent")) mat.SetFloat("_DmgPresent", 0f);
            }
            else
            {
                mat = new Material(Shader.Find("Sprites/Default"));
                mat.mainTexture = tex;
            }
            mat.name = "WwDecal " + value;
            rend.sharedMaterial = mat;
            rend.sortingLayerID = floorRend.sortingLayerID;
            rend.sortingOrder = floorRend.sortingOrder + 1;

            // Whole tiles: an odd-sized marking centres on the tile, an even-sized one sits on its corner.
            float w = Mathf.Max(1, Mathf.RoundToInt(tex.width / 16f)), h = Mathf.Max(1, Mathf.RoundToInt(tex.height / 16f));
            bool turned = (rot & 1) == 1;
            float sx = turned ? h : w, sy = turned ? w : h;
            Vector3 p = new Vector3(Mathf.RoundToInt(floor.tf.position.x) + dx + ((int)sx % 2 == 0 ? 0.5f : 0f),
                                    Mathf.RoundToInt(floor.tf.position.y) + dy - ((int)sy % 2 == 0 ? 0.5f : 0f), floor.tf.position.z - Lift);
            go.transform.position = p;
            go.transform.rotation = Quaternion.Euler(0f, 0f, -90f * (rot & 3));
            go.transform.localScale = new Vector3(w, h, 1f);
            Shown[floor.strID + "|" + spot] = new Drawn { Go = go, Rend = rend, FloorRend = floorRend, Floor = floor, Value = value };
        }

        /// <summary>
        /// Every frame: a marking is seen exactly when its floor is, and goes when its floor does.
        /// Every few seconds: draw markings on floors that have come into play (a load, a ship arriving).
        /// </summary>
        internal static void Keep()
        {
            if (Shown.Count > 0)
            {
                Gone.Clear();
                foreach (KeyValuePair<string, Drawn> d in Shown)
                {
                    Drawn x = d.Value;
                    if (x.Floor == null || x.Go == null || x.FloorRend == null || !Plugin.Enabled.Value) { Gone.Add(d.Key); continue; }
                    bool on = x.FloorRend.enabled && x.Floor.gameObject.activeInHierarchy;
                    if (x.Rend.enabled != on) x.Rend.enabled = on;
                }
                foreach (string k in Gone) Drop(k);
            }
            if (Time.unscaledTime - looked < 3f || CrewSim.objInstance == null || !Plugin.Enabled.Value) return;
            looked = Time.unscaledTime;
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew == null || crew.ship == null) return;
            foreach (CondOwner co in crew.ship.GetCOs(null, false, true, true))
                if (co != null && co.mapGUIPropMaps != null && co.mapGUIPropMaps.ContainsKey(MapKey)) Show(co);
        }
    }

    /// <summary>The stencil tool: pick a symbol, a colour and a turn, then click or drag across floor tiles.</summary>
    internal static class Tool
    {
        private static bool open, erase;
        private static string picked;
        private static int rot, colour = 1;
        private static Rect window = new Rect(0f, 0f, 356f, 520f);
        private static Vector2 scroll;
        private static int lastX = int.MinValue, lastY = int.MinValue;
        private static bool overWindow;
        private static GUIStyle cell, note;
        private static string status = "";

        internal static void Toggle()
        {
            open = !open;
            if (open) { Art.Load(true); status = ""; }
            lastX = lastY = int.MinValue;
        }

        private static bool Tile(out Ship ship, out int x, out int y)
        {
            ship = null; x = y = 0;
            Camera cam = CrewSim.objInstance.camMain != null ? CrewSim.objInstance.camMain : Camera.main;
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (cam == null || crew == null || crew.ship == null) return false;
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            if (Mathf.Abs(ray.direction.z) < 1e-5f) return false;
            Vector3 hit = ray.origin + ray.direction * (-ray.origin.z / ray.direction.z);
            x = Mathf.RoundToInt(hit.x); y = Mathf.RoundToInt(hit.y);
            ship = crew.ship;
            return true;
        }

        /// <summary>Clicks on the ship while the tool is open.</summary>
        internal static void Work()
        {
            if (!open || CrewSim.objInstance == null || !Plugin.Enabled.Value) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { open = false; return; }
            if (!Input.GetMouseButton(0)) { lastX = lastY = int.MinValue; return; }
            if (overWindow || (!erase && picked == null)) return;
            Ship ship; int x, y;
            if (!Tile(out ship, out x, out y) || (x == lastX && y == lastY)) return;
            lastX = x; lastY = y;
            bool done = erase ? Paint.Erase(ship, x, y) : Paint.Stamp(ship, x, y, picked, rot, colour);
            status = done ? "" : erase ? "Nothing painted there." : "Markings go on your own deck: no floor there.";
            Input.ResetInputAxes();
        }

        internal static void Draw()
        {
            if (!open || CrewSim.objInstance == null) return;
            if (cell == null)
            {
                cell = new GUIStyle(GUI.skin.button) { padding = new RectOffset(4, 4, 4, 4), margin = new RectOffset(1, 1, 1, 1) };
                note = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true };
            }
            float scale = Mathf.Max(1f, Screen.height / 1080f);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            if (window.x == 0f && window.y == 0f) { window.x = 30f; window.y = 120f; }
            window = GUILayout.Window(0x57574C, window, Body, "Stencils  (" + Plugin.Key.Value + " or Esc closes)");
            GUI.matrix = old;
            Vector2 mouse = new Vector2(Input.mousePosition.x / scale, (Screen.height - Input.mousePosition.y) / scale);
            overWindow = window.Contains(mouse);
            if (overWindow && (Input.GetMouseButton(0) || Input.GetMouseButton(1))) Input.ResetInputAxes();
            if (!overWindow) Ghost();
        }

        private static void Body(int id)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(!erase, " Paint", GUI.skin.button, GUILayout.Width(80f))) erase = false;
            if (GUILayout.Toggle(erase, " Erase", GUI.skin.button, GUILayout.Width(80f))) erase = true;
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Turn", GUILayout.Width(60f))) rot = (rot + 1) & 3;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            Color was = GUI.backgroundColor;
            for (int i = 0; i < Art.Colours.Length; i++)
            {
                GUI.backgroundColor = Art.Colours[i];
                if (GUILayout.Toggle(colour == i, colour == i ? "X" : "", GUI.skin.button, GUILayout.Width(44f), GUILayout.Height(24f))) colour = i;
            }
            GUI.backgroundColor = was;
            GUILayout.EndHorizontal();

            scroll = GUILayout.BeginScrollView(scroll);
            Grid(true, "Your logos");
            Grid(false, "Symbols");
            GUILayout.EndScrollView();

            Art.Symbol now = Art.Get(picked);
            GUILayout.Label(erase ? "Click or drag across the deck to clean markings off."
                : now == null ? "Pick a symbol, then click or drag across the deck."
                : "<b>" + now.Name + "</b>, " + Art.ColourNames[colour].ToLowerInvariant() + ". Click or drag across the deck.", note);
            if (!string.IsNullOrEmpty(status)) GUILayout.Label("<color=#E0A040>" + status + "</color>", note);
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 22f));
        }

        private static void Grid(bool own, string title)
        {
            List<Art.Symbol> list = Art.All.FindAll(s => s.Own == own);
            if (own && list.Count == 0)
            {
                GUILayout.Label("<color=#9FB4C0>Your own logos: put PNG files in BepInEx\\config\\WheelerWilson\\logos (16 pixels per tile), then reopen this.</color>", note);
                return;
            }
            GUILayout.Label("<b>" + title + "</b>", note);
            const int perRow = 8;
            Color was = GUI.color;
            for (int i = 0; i < list.Count; i++)
            {
                if (i % perRow == 0) GUILayout.BeginHorizontal();
                Art.Symbol s = list[i];
                GUI.color = picked == s.Id ? new Color(1f, 0.77f, 0.24f) : Color.white;
                if (GUILayout.Button(new GUIContent(s.Tex, s.Name), cell, GUILayout.Width(38f), GUILayout.Height(38f))) { picked = s.Id; erase = false; }
                if (i % perRow == perRow - 1 || i == list.Count - 1) GUILayout.EndHorizontal();
            }
            GUI.color = was;
        }

        /// <summary>A faint copy of the symbol on the tile under the cursor, so you can see where and which way up.</summary>
        private static void Ghost()
        {
            if (erase || picked == null) return;
            Art.Symbol sym = Art.Get(picked);
            Ship ship; int x, y;
            if (sym == null || !Tile(out ship, out x, out y)) return;
            Camera cam = CrewSim.objInstance.camMain != null ? CrewSim.objInstance.camMain : Camera.main;
            float w = Mathf.Max(1, Mathf.RoundToInt(sym.Tex.width / 16f)), h = Mathf.Max(1, Mathf.RoundToInt(sym.Tex.height / 16f));
            bool turned = (rot & 1) == 1;
            float sx = turned ? h : w, sy = turned ? w : h;
            Vector3 centre = new Vector3(x + ((int)sx % 2 == 0 ? 0.5f : 0f), y - ((int)sy % 2 == 0 ? 0.5f : 0f), 0f);
            Vector3 a = cam.WorldToScreenPoint(centre - new Vector3(w / 2f, h / 2f, 0f)), b = cam.WorldToScreenPoint(centre + new Vector3(w / 2f, h / 2f, 0f));
            Rect r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Screen.height - Mathf.Max(a.y, b.y), Mathf.Max(a.x, b.x), Screen.height - Mathf.Min(a.y, b.y));
            Matrix4x4 old = GUI.matrix;
            Color was = GUI.color;
            GUIUtility.RotateAroundPivot(90f * (rot & 3), r.center);
            Color c = sym.Own && colour == 0 ? Color.white : Art.Colours[colour];
            GUI.color = new Color(c.r, c.g, c.b, Paint.FloorAt(ship, x, y) != null ? 0.75f : 0.25f);
            GUI.DrawTexture(r, sym.Tex, ScaleMode.StretchToFill, true);
            GUI.color = was;
            GUI.matrix = old;
        }
    }
}
