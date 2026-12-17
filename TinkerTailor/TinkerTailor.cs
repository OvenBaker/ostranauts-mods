// Tinker & Tailor: markings for your ship. This first part is the stencil tool: paint symbols,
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
using UnityEngine.UI;

namespace TinkerTailor
{
    [BepInPlugin(Guid, "Tinker & Tailor", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.tinkertailor";
        public const string Version = "0.11.16";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, Lit;
        internal static ConfigEntry<KeyboardShortcut> Key;
        internal static ConfigEntry<float> Opacity, GlowMinutes;
        internal static ConfigEntry<int> Uses;
        internal static ConfigEntry<bool> NeedKit, GiveKit, GiveStitcher, PatchMood, PdaApp;
        internal static ConfigEntry<float> ClothSpeed;
        private static bool retouch;
        internal static ConfigEntry<float> ReflectBase, ReflectShine, ReflectWhite, ReflectGain, MatteDark, MatteThin, GlowStrength, GlowWash;
        internal static string LogoFolder;
        private static readonly HashSet<string> Reported = new HashSet<string>();

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "Draw floor markings and offer the stencil tool. Off hides them; nothing is deleted.");
            Key = Config.Bind("Stencil", "Key", new KeyboardShortcut(KeyCode.G, KeyCode.LeftControl), "Opens and closes the stencil tool.");
            Opacity = Config.Bind("Stencil", "Opacity", 0.9f,
                new ConfigDescription("How solid the paint is. 1 = fully opaque.", new AcceptableValueRange<float>(0.2f, 1f)));
            NeedKit = Config.Bind("Stencil", "NeedKit", true,
                "Markings are ordered and a crew member prints them with a T-Inker surface printer. Off: they are painted at once, anywhere on the ship, with nothing.");
            Uses = Config.Bind("Stencil", "Uses", 200,
                new ConfigDescription("How many tiles a new printer paints before it is used up. 0 = it never runs out. Cleaning markings off is free.", new AcceptableValueRange<int>(0, 5000)));
            GiveKit = Config.Bind("Stencil", "GiveKit", false,
                "For testing: set this on and a surface printer drops at your selected crew member's feet, once. It switches itself off again.");
            GlowMinutes = Config.Bind("Stencil", "GlowTime", 30f,
                new ConfigDescription("How long luminous paint goes on glowing after the lights go out, in minutes of game time. It fades the whole way.", new AcceptableValueRange<float>(0.5f, 240f)));
            ReflectBase = Config.Bind("Tuning", "ReflectBase", 0.1f, new ConfigDescription("Reflective paint: how far the paint itself is pushed toward white.", new AcceptableValueRange<float>(0f, 1f)));
            ReflectShine = Config.Bind("Tuning", "ReflectShine", 0.9f, new ConfigDescription("Reflective paint: how strong the shine is when a lamp can see it.", new AcceptableValueRange<float>(0f, 1f)));
            ReflectWhite = Config.Bind("Tuning", "ReflectWhite", 0f, new ConfigDescription("Reflective paint: how white the shine is. 0 = the paint's own colour.", new AcceptableValueRange<float>(0f, 1f)));
            ReflectGain = Config.Bind("Tuning", "ReflectGain", 3f, new ConfigDescription("Reflective paint: how many times more of the light reaching it is thrown back than the deck throws back. Higher shines further from a lamp.", new AcceptableValueRange<float>(1f, 40f)));
            MatteDark = Config.Bind("Tuning", "MatteBrightness", 0.72f, new ConfigDescription("Matte paint: brightness against normal paint.", new AcceptableValueRange<float>(0.2f, 1f)));
            MatteThin = Config.Bind("Tuning", "MatteSolid", 0.9f, new ConfigDescription("Matte paint: how solid it is against normal paint.", new AcceptableValueRange<float>(0.2f, 1f)));
            GlowStrength = Config.Bind("Tuning", "GlowStrength", 0.35f, new ConfigDescription("Luminous paint: how strong the glow is in the dark, fully charged.", new AcceptableValueRange<float>(0f, 1f)));
            GlowWash = Config.Bind("Tuning", "GlowWash", 0.3f, new ConfigDescription("Luminous paint: how much of its colour shows under the lights. 0 = a pale off-white.", new AcceptableValueRange<float>(0f, 1f)));
            // Changed in play (the configuration manager's sliders, say): the markings are made again once the mouse is let go.
            foreach (ConfigEntry<float> look in new[] { ReflectBase, ReflectShine, ReflectWhite, MatteDark, MatteThin, GlowStrength, GlowWash, Opacity })
                look.SettingChanged += (a, b) => retouch = true;
            Lit = Config.Bind("Stencil", "Lit", true,
                "Markings take the ship's lighting like the floor they are on. Off: they are drawn at full brightness, for use if they do not show up.");
            PatchMood = Config.Bind("Stitcher", "PatchMood", true,
                "Patches matter at greetings: a small lift when both wear the same patch, a small dip when one of your crew, aboard a ship of yours, wears a patch that is not that ship's.");
            ClothSpeed = Config.Bind("Stitcher", "ClothSpeed", 1f,
                new ConfigDescription("How much a charged stitcher to hand adds to the tool rate on jobs that use cloth. A power drill counts 2.", new AcceptableValueRange<float>(0f, 4f)));
            GiveStitcher = Config.Bind("Stitcher", "GiveStitcher", false,
                "For testing: set this on and a Gott stitcher and a battery for it drop at your selected crew member's feet, once. It switches itself off again.");
            PdaApp = Config.Bind("General", "PdaApp", true,
                "The marking tool opens as an app inside the PDA. Off, or if the PDA cannot hold it, it opens as the old floating window.");
            LogoFolder = Path.Combine(Paths.ConfigPath, "TinkerTailor");
            LogoFolder = Path.Combine(LogoFolder, "logos");
            try { Directory.CreateDirectory(LogoFolder); } catch (Exception e) { Once("Making the logos folder failed", e); }
            new Harmony(Guid).PatchAll();
            Log.LogInfo("Tinker & Tailor " + Version + " loaded. Logos to import go in " + LogoFolder);
        }

        private void Update()
        {
            try
            {
                if (Key.Value.IsDown()) Tool.Toggle();
                if (retouch && !Input.GetMouseButton(0)) { retouch = false; Paint.Redo(); }
                Survey.Run();
                Kit.Gift();
                Sew.Gift();
                Sew.Offer();
                Tool.Work();
                Tool.PdaTick();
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

    /// <summary>The symbols: the built-in set from inside the DLL, the player's own logos kept in the saved game, and lettering and emblems made on demand.</summary>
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

        private const string LogosKey = "TtLogos";
        private static CondOwner owner;

        private static Dictionary<string, string> Kept(bool make)
        {
            CondOwner me = CrewSim.coPlayer;
            if (me == null) return null;
            Dictionary<string, string> kept;
            if (me.mapGUIPropMaps != null && me.mapGUIPropMaps.TryGetValue(LogosKey, out kept) && kept != null) return kept;
            if (!make) return null;
            if (me.mapGUIPropMaps == null) me.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            kept = new Dictionary<string, string>();
            me.mapGUIPropMaps[LogosKey] = kept;
            return kept;
        }

        /// <summary>Copies every PNG in the logos folder into the saved game. One of the same name is replaced.</summary>
        internal static string Import()
        {
            try
            {
                Dictionary<string, string> kept = Kept(true);
                if (kept == null) return "Load a game first.";
                if (!Directory.Exists(Plugin.LogoFolder)) return "There is no logos folder: " + Plugin.LogoFolder;
                int taken = 0, skipped = 0;
                foreach (string f in Directory.GetFiles(Plugin.LogoFolder, "*.png"))
                {
                    byte[] data = File.ReadAllBytes(f);
                    Texture2D probe = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                    bool ok = probe.LoadImage(data) && probe.width <= 128 && probe.height <= 128;
                    UnityEngine.Object.Destroy(probe);
                    string name = Clean(Path.GetFileNameWithoutExtension(f)).Trim();
                    if (name.Length == 0) name = "LOGO " + (kept.Count + 1);
                    if (!ok) { skipped++; continue; }
                    kept[name] = Convert.ToBase64String(data);
                    taken++;
                }
                Load(true);
                return taken == 0 && skipped == 0 ? "No PNG files in " + Plugin.LogoFolder
                    : "Imported " + taken + (taken == 1 ? " logo" : " logos") + " into this saved game." + (skipped > 0 ? " " + skipped + " skipped: not a PNG, or over 128 pixels a side." : "");
            }
            catch (Exception e) { Plugin.Once("Importing logos failed", e); return "Importing failed; see the log."; }
        }

        /// <summary>Takes one of your logos out of the saved game. Patches sewn with it carry their own copy and stay; deck markings painted with it stop showing.</summary>
        internal static void Forget(string id)
        {
            Dictionary<string, string> kept = Kept(false);
            if (kept == null || id == null || !id.StartsWith("i:", StringComparison.Ordinal)) return;
            kept.Remove(id.Substring(2));
            Load(true);
        }

        internal static void Load(bool again = false)
        {
            if (loaded && !again) return;
            loaded = true;
            All.Clear(); ById.Clear(); Tinted.Clear();
            Assembly asm = typeof(Art).Assembly;
            string[] names = asm.GetManifestResourceNames();
            Array.Sort(names, StringComparer.Ordinal);
            foreach (string res in names)
            {
                if (!res.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || res.StartsWith("kit_", StringComparison.Ordinal) || res.StartsWith("stitcher_", StringComparison.Ordinal) || res.StartsWith("order_", StringComparison.Ordinal)) continue;
                using (Stream s = asm.GetManifestResourceStream(res))
                {
                    if (s == null) continue;
                    byte[] data = new byte[s.Length];
                    s.Read(data, 0, data.Length);
                    string name = Path.GetFileNameWithoutExtension(res);
                    Add("s:" + name, Pretty(name), data, false);
                }
            }
            // The player's own logos live in the saved game, on their character, so a marking or a
            // patch made with one is still there on another machine. The folder is only where they
            // are imported from.
            owner = CrewSim.coPlayer;
            try
            {
                Dictionary<string, string> kept = Kept(false);
                if (kept != null)
                {
                    List<string> mine = new List<string>(kept.Keys);
                    mine.Sort(StringComparer.OrdinalIgnoreCase);
                    foreach (string n in mine) Add("i:" + n, n, Convert.FromBase64String(kept[n]), true);
                }
            }
            catch (Exception e) { Plugin.Once("Reading your saved logos failed", e); }
            Plugin.Log.LogInfo("Stencils: " + All.Count + " symbols (" + All.FindAll(x => x.Own).Count + " of your own).");
        }

        private static string Pretty(string name)
        {
            return name.Replace('_', ' ');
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

        internal static Symbol Get(string id)
        {
            if (owner != CrewSim.coPlayer) Load(true);        // another saved game: its own logos
            else Load();
            Symbol s;
            if (id == null) return null;
            if (id.StartsWith("u:", StringComparison.Ordinal)) id = "i:" + Clean(id.Substring(2)).Trim();      // from before logos were kept in the save
            if (ById.TryGetValue(id, out s)) return s;
            // Markings from before lettering was typed: single letters and the short labels.
            if (id.StartsWith("s:char_", StringComparison.Ordinal)) id = "t1:" + id.Substring(7);
            else if (id.StartsWith("s:word_", StringComparison.Ordinal)) id = "t3:" + id.Substring(7);
            if (ById.TryGetValue(id, out s)) return s;
            return id.StartsWith("c:", StringComparison.Ordinal) ? Composed(id) : Lettered(id);
        }

        // Stencil lettering, 3 x 5: rows top to bottom, bits left to right.
        private static readonly Dictionary<char, string> Font = new Dictionary<char, string>
        {
            {'A',"010101111101101"},{'B',"110101110101110"},{'C',"011100100100011"},{'D',"110101101101110"},{'E',"111100110100111"},
            {'F',"111100110100100"},{'G',"011100101101011"},{'H',"101101111101101"},{'I',"111010010010111"},{'J',"001001001101010"},
            {'K',"101101110101101"},{'L',"100100100100111"},{'M',"101111111101101"},{'N',"110101101101101"},{'O',"010101101101010"},
            {'P',"110101110100100"},{'Q',"010101101110011"},{'R',"110101110101101"},{'S',"011100010001110"},{'T',"111010010010010"},
            {'U',"101101101101111"},{'V',"101101101101010"},{'W',"101101111111101"},{'X',"101101010101101"},{'Y',"101101010010010"},
            {'Z',"111001010100111"},{'0',"111101101101111"},{'1',"010110010010111"},{'2',"110001010100111"},{'3',"110001010001110"},
            {'4',"101101111001001"},{'5',"111100110001110"},{'6',"011100111101111"},{'7',"111001010010010"},{'8',"111101111101111"},
            {'9',"111101111001110"},{' ',"000000000000000"},{'-',"000000111000000"},{'.',"000000000000010"},{'/',"001001010100100"},
            {':',"000010000010000"},{'!',"010010010000010"},{'?',"110001010000010"},{'+',"000010111010000"},{'#',"101111101111101"},
            {'<',"001010100010001"},{'>',"100010001010100"},{'=',"000111000111000"},{'\'',"010010000000000"}
        };
        internal const int Longest = 36;

        /// <summary>What was typed, as the stencil can cut it: capitals, digits and a little punctuation.</summary>
        internal static string Clean(string typed)
        {
            if (string.IsNullOrEmpty(typed)) return "";
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (char raw in typed)
            {
                char c = char.ToUpperInvariant(raw);
                if (Font.ContainsKey(c) && sb.Length < Longest) sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>The lettering cut into tiles, so many characters to each. Spaces are full width, so they can be used to centre it.</summary>
        internal static List<string> Strip(string text, int per)
        {
            List<string> ids = new List<string>();
            text = Clean(text).TrimEnd();
            per = Mathf.Clamp(per, 1, 3);
            for (int i = 0; i < text.Length; i += per)
                ids.Add("t" + per + ":" + text.Substring(i, Mathf.Min(per, text.Length - i)));
            return ids;
        }

        internal static bool Blank(string id) { return id != null && id.Length >= 3 && id[0] == 't' && id.Substring(3).Trim().Length == 0; }

        /// <summary>One tile of lettering, "t3:ABC": three fine, two normal or one large character to the tile.</summary>
        internal static readonly string[] Borders = { "None", "Square", "Rounded", "Octagon", "Circle", "Diamond" };

        /// <summary>The id of an emblem made of parts: a border, a built-in symbol inside it, and up to two short lines of lettering.</summary>
        internal static string Emblem(int border, string insert, string line1, string line2, Color edge, Color inner)
        {
            return "c:" + Mathf.Clamp(border, 0, Borders.Length - 1) + ";" + (insert ?? "") + ";" + Clean(line1) + ";" + Clean(line2) + ";" + Hex(edge) + ";" + Hex(inner);
        }

        /// <summary>What goes on an emblem for this ship's name: the name if it fits, else its initials.</summary>
        internal static string Short(string name, bool initials)
        {
            string clean = Clean(name).Trim();
            if (!initials && clean.Length <= 7) return clean;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (string word in clean.Split(new[] { ' ', '-', '.', '/' }, StringSplitOptions.RemoveEmptyEntries)) if (sb.Length < 7) sb.Append(word[0]);
            return sb.ToString();
        }

        private static bool Inside(int border, float x, float y, float r)
        {
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y), far = Mathf.Max(ax, ay);
            switch (border)
            {
                case 1: return far < r;
                case 2: return far < r && ax + ay < r * 1.8f;
                case 3: return far < r && ax + ay < r * 1.45f;
                case 4: return x * x + y * y < r * r;
                case 5: return ax + ay < r;
                default: return false;
            }
        }

        /// <summary>
        /// An emblem, two tiles square: "c:border;insert;line1;line2;edge colour;insert colour".
        /// Everything it is made of is in its id, so it is saved with whatever carries it (a deck
        /// marking, a patch) and needs no file.
        /// </summary>
        private static Symbol Composed(string id)
        {
            string[] part = id.Substring(2).Split(';');
            if (part.Length < 6) return null;
            int border;
            int.TryParse(part[0], out border);
            Color edge = FromHex(part[4]), inner = FromHex(part[5]);
            string line1 = part[2], line2 = part[3];
            if (line1.Length == 0) { line1 = line2; line2 = ""; }
            bool hadLines = line1.Length > 0;
            int lines = (line1.Length > 0 ? 1 : 0) + (line2.Length > 0 ? 1 : 0);
            if (border == 5) lines = 0;                 // a diamond's insert sits in the middle; its lettering goes in the corners (below)
            const int n = 32;
            Color[] px = new Color[n * n];
            System.Action<int, int, Color> dot = (x, top, c) => { if (x >= 0 && x < n && top >= 0 && top < n) px[(n - 1 - top) * n + x] = c; };

            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = x + 0.5f - n / 2f, cy = y + 0.5f - n / 2f;
                    if (Inside(border, cx, cy, n / 2f) && !Inside(border, cx, cy, n / 2f - 2f)) dot(x, y, edge);
                }

            Symbol insert = part[1].Length > 0 && !part[1].StartsWith("c:", StringComparison.Ordinal) ? Get(part[1]) : null;
            if (insert != null && insert.Tex != null)
            {
                int top = lines == 0 ? 8 : lines == 1 ? 4 : 1;
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                    {
                        Color c = insert.Tex.GetPixel(Mathf.Min(insert.Tex.width - 1, x * insert.Tex.width / 16), Mathf.Min(insert.Tex.height - 1, (15 - y) * insert.Tex.height / 16));
                        if (c.a > 0.5f) dot(8 + x, top + y, insert.Own ? c : inner);
                    }
            }
            int[] rows = lines == 2 ? new[] { 18, 24 } : new[] { insert != null ? 22 : 13 };
            string[] text = { line1, line2 };
            if (border == 5)
            {
                // A diamond leaves no room inside for lettering, but its four corners are empty.
                // Up to four letters go two and two in the bottom corners; five to seven start in
                // the top corners and carry on below. There is no room for a registration as well.
                string t = line1.Length > 7 ? line1.Substring(0, 7) : line1;
                List<string> bits4 = new List<string>();
                if (t.Length <= 4) { int half = (t.Length + 1) / 2; bits4.Add(""); bits4.Add(""); bits4.Add(t.Substring(0, half)); bits4.Add(t.Substring(half)); }
                else { bits4.Add(t.Substring(0, 2)); bits4.Add(t.Substring(2, 2)); bits4.Add(t.Substring(4, Math.Min(2, t.Length - 4))); bits4.Add(t.Length > 6 ? t.Substring(6) : ""); }
                for (int q = 0; q < 4; q++)
                {
                    string part4 = bits4[q];
                    int left = q % 2 == 0 ? 0 : n - (part4.Length * 4 - 1), top = q < 2 ? 0 : n - 5;
                    for (int i = 0; i < part4.Length; i++)
                    {
                        string bits;
                        if (!Font.TryGetValue(part4[i], out bits)) continue;
                        for (int r = 0; r < 5; r++)
                            for (int c = 0; c < 3; c++)
                                if (bits[r * 3 + c] == '1') dot(left + i * 4 + c, top + r, edge);
                    }
                }
                lines = 0;
            }
            for (int l = 0; l < lines; l++)
            {
                string t = text[l].Length > 7 ? text[l].Substring(0, 7) : text[l];
                int left = (n - (t.Length * 4 - 1)) / 2;
                for (int i = 0; i < t.Length; i++)
                {
                    string bits;
                    if (!Font.TryGetValue(t[i], out bits)) continue;
                    for (int r = 0; r < 5; r++)
                        for (int c = 0; c < 3; c++)
                            if (bits[r * 3 + c] == '1') dot(left + i * 4 + c, rows[l] + r, edge);
                }
            }
            Texture2D tex = new Texture2D(n, n, TextureFormat.ARGB32, false);
            tex.SetPixels(px);
            tex.Apply(false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = id;
            Symbol sym = new Symbol { Id = id, Name = "Emblem" + (line1.Length > 0 ? " " + line1 : ""), Tex = tex, Own = true };
            ById[id] = sym;
            return sym;
        }

        private static Symbol Lettered(string id)
        {
            if (id.Length < 4 || id[0] != 't' || id[2] != ':' || id[1] < '1' || id[1] > '3') return null;
            int per = id[1] - '0', size = per == 3 ? 1 : per == 2 ? 2 : 3;
            string text = id.Substring(3);
            Texture2D tex = new Texture2D(16, 16, TextureFormat.ARGB32, false);
            Color[] px = new Color[256];
            float slot = 16f / per;
            int top = (16 - 5 * size) / 2;
            for (int i = 0; i < text.Length && i < per; i++)
            {
                string bits;
                if (!Font.TryGetValue(text[i], out bits)) continue;
                int left = Mathf.FloorToInt(i * slot + (slot - 3 * size) / 2f + 0.5f);
                for (int r = 0; r < 5; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        if (bits[r * 3 + c] != '1') continue;
                        for (int dy = 0; dy < size; dy++)
                            for (int dx = 0; dx < size; dx++)
                            {
                                int x = left + c * size + dx, y = 15 - (top + r * size + dy);
                                if (x >= 0 && x < 16 && y >= 0 && y < 16) px[y * 16 + x] = Color.white;
                            }
                    }
            }
            tex.SetPixels(px);
            tex.Apply(false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = id;
            Symbol sym = new Symbol { Id = id, Name = "\"" + text.Trim() + "\"", Tex = tex, Own = false };
            ById[id] = sym;
            return sym;
        }

        internal static readonly Color[] Phosphors = { new Color(0.45f, 1f, 0.55f), new Color(0.88f, 1f, 0.35f) };
        internal static readonly string[] PhosphorNames = { "Green", "Yellow" };
        internal static readonly string[] Finishes = { "Normal", "Matte", "Reflective", "Luminous" };
        internal const int Normal = 0, Matte = 1, Reflective = 2, Luminous = 3;

        internal static string Hex(Color c)
        {
            return ((int)(Mathf.Clamp01(c.r) * 255f)).ToString("X2") + ((int)(Mathf.Clamp01(c.g) * 255f)).ToString("X2") + ((int)(Mathf.Clamp01(c.b) * 255f)).ToString("X2");
        }

        internal static Color FromHex(string hex)
        {
            int i;
            if (hex != null && hex.Length <= 2 && int.TryParse(hex, out i)) return Colours[Mathf.Clamp(i, 0, Colours.Length - 1)];     // 0.2.0 stored a palette number
            int v;
            if (hex == null || hex.Length != 6 || !int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out v)) return Colours[0];
            return new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f);
        }

        /// <summary>The symbol in a paint. The built-in set is white and takes the colour; your own art is multiplied by it, so white paint leaves it as drawn.</summary>
        internal static Texture2D Coloured(Symbol sym, Color tint, float alpha)
        {
            if (sym == null) return null;
            string key = sym.Id + "|" + Hex(tint) + "|" + alpha.ToString("0.00");
            Texture2D made;
            if (Tinted.TryGetValue(key, out made) && made != null) return made;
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
        internal const string MapKey = "TtDecals";
        internal const string PendKey = "TtPending";        // ordered, not yet printed: drawn faint, and a job for the crew
        internal const string CleanKey = "TtClean";         // tiles whose markings are to be cleaned off: drawn dim, and a job for the crew
        private const string Dim = "|~";                    // on the end of what is drawn for a marking that is to be cleaned off
        private const float Lift = 0.012f;                  // above the floor (z -0.04), below anything else on the deck
        private const float Step = 0.00025f;                // between one layer and the next: enough to order them, too little to climb over anything

        private sealed class Drawn
        {
            public GameObject Go; public Renderer Rend, FloorRend, Over; public CondOwner Floor; public string Value;
            public float Target, Alpha, Fixed, Span; public double SeenAt = -1.0;
            public Vector2[] Pts; public float[] FixedV, AlphaV;
            public bool Want; public MeshFilter Sheet; public Mesh Own; public Color32[] Tint; public int Nx, Ny;
            public int Finish; public float Charge; public Color Shine; public Vector2 At;
        }
        private static readonly List<Visibility> Lamps = new List<Visibility>();
        private static readonly List<Segment> Edges = new List<Segment>();
        private static Shader bright;
        private static float shone = -10f;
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

        /// <summary>tiles: how many tiles square to draw it, or 0 for the picture's own size at 16 pixels a tile.</summary>
        internal static bool Stamp(Ship ship, int x, int y, string id, int rot, Color colour, int finish, int tiles = 0)
        {
            return Put(MapKey, ship, x, y, id, rot, colour, finish, tiles) != null;
        }

        /// <summary>Orders a marking: it is drawn faint where it will go, and whoever takes the job prints it.</summary>
        internal static bool Plan(Ship ship, int x, int y, string id, int rot, Color colour, int finish, int tiles = 0)
        {
            lastKey = null;
            CondOwner floor = Put(PendKey, ship, x, y, id, rot, colour, finish, tiles);
            if (floor == null) return false;
            Jobs.Touched(floor, false);
            Jobs.Ensure(floor);
            if (lastKey != null) Tool.Ordered(floor.strID, lastKey);
            return true;
        }

        private static string lastKey;

        /// <summary>Takes back one order, if it is still waiting. True if it was.</summary>
        internal static bool Unplan(string floorID, string key)
        {
            CondOwner floor;
            Dictionary<string, string> map;
            if (floorID == null || key == null || DataHandler.mapCOs == null || !DataHandler.mapCOs.TryGetValue(floorID, out floor) || floor == null) return false;
            if (floor.mapGUIPropMaps == null) return false;
            if (key.StartsWith("!", StringComparison.Ordinal))
            {
                if (!floor.mapGUIPropMaps.TryGetValue(CleanKey, out map) || map == null || !map.Remove(key.Substring(1))) return false;
                Jobs.Touched(floor, true);
                if (map.Count == 0) { floor.mapGUIPropMaps.Remove(CleanKey); Jobs.CancelClean(floor); }
                Show(floor);
                return true;
            }
            if (!floor.mapGUIPropMaps.TryGetValue(PendKey, out map) || map == null || !map.Remove(key)) return false;
            Jobs.Touched(floor, false);
            if (map.Count == 0) { floor.mapGUIPropMaps.Remove(PendKey); Jobs.Cancel(floor); }
            Show(floor);
            return true;
        }

        private static CondOwner Put(string key, Ship ship, int x, int y, string id, int rot, Color colour, int finish, int tiles)
        {
            CondOwner floor = FloorAt(ship, x, y);
            if (floor == null || floor.ship == null || floor.ship.IsStation(true)) return null;
            if (floor.mapGUIPropMaps == null) floor.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            Dictionary<string, string> map;
            if (!floor.mapGUIPropMaps.TryGetValue(key, out map) || map == null) { map = new Dictionary<string, string>(); floor.mapGUIPropMaps[key] = map; }
            string value = id + "|" + (rot & 3) + "|" + Art.Hex(colour) + "|" + finish + (tiles > 0 ? "|" + tiles : "");
            string free = Free(map, Spot(floor, x, y), value);
            if (free == null) return floor;                 // already there, or the tile is full
            map[free] = value;
            if (key == PendKey) lastKey = free;
            Show(floor);
            return floor;
        }

        internal const int Layers = 6;

        /// <summary>
        /// A tile holds a stack of markings, each printed over the last: "x,y" is the first, "x,y#1" the next, and so on.
        /// Returns the next free place in the stack, or null if this very marking is already in it or the stack is full.
        /// </summary>
        private static string Free(Dictionary<string, string> map, string spot, string value)
        {
            for (int i = 0; i < Layers; i++)
            {
                string key = i == 0 ? spot : spot + "#" + i, has;
                if (!map.TryGetValue(key, out has)) return key;
                if (has == value) return null;
            }
            return null;
        }

        /// <summary>Takes every marking on a tile out of a map. True if there were any.</summary>
        private static bool Clear(Dictionary<string, string> map, string spot)
        {
            bool had = false;
            for (int i = 0; i < Layers; i++) had |= map.Remove(i == 0 ? spot : spot + "#" + i);
            return had;
        }

        /// <summary>
        /// Clears a tile. Orders on it that have not been printed are simply taken back. Printed markings are marked for
        /// cleaning: they go dim, and a crew member comes and cleans them off. With "now" they are gone at once.
        /// </summary>
        internal static bool Erase(Ship ship, int x, int y, bool now)
        {
            CondOwner floor = FloorAt(ship, x, y);
            if (floor == null || floor.mapGUIPropMaps == null) return false;
            Dictionary<string, string> map;
            string spot = Spot(floor, x, y);
            if (floor.mapGUIPropMaps.TryGetValue(PendKey, out map) && map != null && Clear(map, spot))
            {
                Jobs.Touched(floor, false);
                if (map.Count == 0) { floor.mapGUIPropMaps.Remove(PendKey); Jobs.Cancel(floor); }
                Show(floor);
                return true;
            }
            if (!floor.mapGUIPropMaps.TryGetValue(MapKey, out map) || map == null) return false;
            if (!now)
            {
                if (!map.ContainsKey(spot)) return false;
                Dictionary<string, string> clean;
                if (!floor.mapGUIPropMaps.TryGetValue(CleanKey, out clean) || clean == null) { clean = new Dictionary<string, string>(); floor.mapGUIPropMaps[CleanKey] = clean; }
                if (!clean.ContainsKey(spot)) { clean[spot] = "1"; Tool.Ordered(floor.strID, "!" + spot); }
                Show(floor);
                Jobs.Touched(floor, true);
                Jobs.EnsureClean(floor);
                return true;
            }
            bool had = Clear(map, spot);
            if (map.Count == 0) floor.mapGUIPropMaps.Remove(MapKey);
            if (had) Show(floor);
            return had;
        }

        internal static bool ToClean(CondOwner floor)
        {
            Dictionary<string, string> map;
            return floor != null && floor.mapGUIPropMaps != null && floor.mapGUIPropMaps.TryGetValue(CleanKey, out map) && map != null && map.Count > 0;
        }

        /// <summary>A crew member has cleaned this floor piece: every tile marked for it is cleared.</summary>
        internal static void Cleaned(CondOwner floor)
        {
            Dictionary<string, string> clean, map;
            if (floor == null || floor.mapGUIPropMaps == null || !floor.mapGUIPropMaps.TryGetValue(CleanKey, out clean) || clean == null) return;
            if (floor.mapGUIPropMaps.TryGetValue(MapKey, out map) && map != null)
            {
                foreach (string spot in clean.Keys) Clear(map, spot);
                if (map.Count == 0) floor.mapGUIPropMaps.Remove(MapKey);
            }
            floor.mapGUIPropMaps.Remove(CleanKey);
            Show(floor);
        }

        /// <summary>Leaves the markings on a floor piece alone after all.</summary>
        internal static void Spare(CondOwner floor)
        {
            if (floor == null || floor.mapGUIPropMaps == null || !floor.mapGUIPropMaps.Remove(CleanKey)) return;
            Show(floor);
        }

        /// <summary>Drops everything ordered on a floor piece and not yet printed.</summary>
        internal static void Withdraw(CondOwner floor)
        {
            if (floor == null || floor.mapGUIPropMaps == null || !floor.mapGUIPropMaps.Remove(PendKey)) return;
            Show(floor);
        }

        internal static bool Pending(CondOwner floor)
        {
            Dictionary<string, string> map;
            return floor != null && floor.mapGUIPropMaps != null && floor.mapGUIPropMaps.TryGetValue(PendKey, out map) && map != null && map.Count > 0;
        }

        /// <summary>
        /// Prints what was ordered on this floor piece, using the printer up as it goes. Returns how many went down;
        /// what the printer could not finish stays ordered.
        /// </summary>
        internal static int Finish(CondOwner floor, CondOwner kit, out bool spent)
        {
            spent = false;
            Dictionary<string, string> want, map;
            if (floor == null || floor.mapGUIPropMaps == null || !floor.mapGUIPropMaps.TryGetValue(PendKey, out want) || want == null) return 0;
            if (!floor.mapGUIPropMaps.TryGetValue(MapKey, out map) || map == null) { map = new Dictionary<string, string>(); floor.mapGUIPropMaps[MapKey] = map; }
            int done = 0;
            List<string> order = new List<string>(want.Keys);
            order.Sort(StringComparer.Ordinal);             // "x,y" before "x,y#1": printed in the order they were asked for
            foreach (string key in order)
            {
                if (spent) break;
                int hash = key.IndexOf('#');
                string free = Free(map, hash < 0 ? key : key.Substring(0, hash), want[key]);
                if (free != null) { map[free] = want[key]; done++; if (kit != null && Kit.Spend(kit)) spent = true; }
                want.Remove(key);
            }
            if (want.Count == 0) floor.mapGUIPropMaps.Remove(PendKey);
            if (map.Count == 0) floor.mapGUIPropMaps.Remove(MapKey);
            Show(floor);
            return done;
        }

        /// <summary>Brings what is drawn for this floor piece into line with what is stored on it: what is painted, what is ordered, and what is to be cleaned off.</summary>
        private static void Show(CondOwner floor)
        {
            Dictionary<string, string> clean = null;
            if (floor.mapGUIPropMaps != null) floor.mapGUIPropMaps.TryGetValue(CleanKey, out clean);
            for (int pass = 0; pass < 2; pass++)
            {
                bool pending = pass == 1;
                Dictionary<string, string> map = null;
                if (floor.mapGUIPropMaps != null) floor.mapGUIPropMaps.TryGetValue(pending ? PendKey : MapKey, out map);
                string prefix = (pending ? "~" : "") + floor.strID + "|";
                // What should be drawn: each marking as stored, dimmed if its tile is marked for cleaning.
                Dictionary<string, string> want = new Dictionary<string, string>();
                if (map != null && Plugin.Enabled.Value)
                    foreach (KeyValuePair<string, string> e in map)
                    {
                        int hash = e.Key.IndexOf('#');
                        bool dim = !pending && clean != null && clean.ContainsKey(hash < 0 ? e.Key : e.Key.Substring(0, hash));
                        want[e.Key] = dim ? e.Value + Dim : e.Value;
                    }
                Gone.Clear();
                foreach (KeyValuePair<string, Drawn> d in Shown)
                {
                    if (!d.Key.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    string has;
                    if (!want.TryGetValue(d.Key.Substring(prefix.Length), out has) || has != d.Value.Value) Gone.Add(d.Key);
                }
                foreach (string k in Gone) Drop(k);
                foreach (KeyValuePair<string, string> e in want)
                    if (!Shown.ContainsKey(prefix + e.Key)) Make(floor, e.Key, e.Value, pending);
            }
        }

        private static readonly List<Vector2> Feet = new List<Vector2>();
        private static readonly Dictionary<int, Mesh> Grids = new Dictionary<int, Mesh>();
        private const float HoleIn = 0.3f, HoleOut = 0.7f;      // tiles from a person: no shine inside the first, full shine beyond the second

        // What is on top of a shining marking. The bright layer is drawn with the lights, which know nothing of what is
        // standing where, so each thing over it is drawn again there as a black copy of itself, in its own exact shape,
        // after the shine and before the lamps: the shine is hidden behind it and the lamps then light it as usual.
        private sealed class Cut { public GameObject Go; public Renderer Rend; public MeshFilter Filter; public SpriteRenderer Sprite; public SkinnedMeshRenderer Skin; public Material Mat; public MeshFilter From; }
        private static readonly Dictionary<Renderer, Cut> Cuts = new Dictionary<Renderer, Cut>();
        private static readonly HashSet<Renderer> Wanted = new HashSet<Renderer>();
        private static readonly HashSet<Renderer> Things = new HashSet<Renderer>();          // things standing on shining markings, found twice a second
        private static readonly Dictionary<CondOwner, Renderer[]> Bodies = new Dictionary<CondOwner, Renderer[]>();
        private static readonly List<Bounds> Glowing = new List<Bounds>();
        private static readonly List<CondOwner> OnTile = new List<CondOwner>();
        private static readonly List<Renderer> Spent = new List<Renderer>();
        private static int lightLayer = -2, lightSort, lightOrder = -30000, lightQueue = 2900;
        private static bool lightKnown;

        /// <summary>Where the game's lamps sit in the drawing order, so the shine and its cut-outs can go just before them.</summary>
        private static void Order(Renderer shine, int step)
        {
            if (lightLayer == -2) lightLayer = LayerMask.NameToLayer("Light Sprites");
            if (!lightKnown && CrewSim.aLights != null)
                foreach (Visibility v in CrewSim.aLights)
                {
                    MeshRenderer mr = v == null ? null : v.GetComponent<MeshRenderer>();
                    if (mr == null || mr.sharedMaterial == null) continue;
                    lightSort = mr.sortingLayerID; lightOrder = mr.sortingOrder - 20; lightQueue = Mathf.Min(mr.sharedMaterial.renderQueue, 3000) - 20;
                    lightKnown = true;
                    break;
                }
            shine.sortingLayerID = lightSort;
            shine.sortingOrder = lightOrder + step;
            if (shine.sharedMaterial != null) shine.sharedMaterial.renderQueue = lightQueue + step;
        }

        private static readonly int shipLayerA = LayerMask.NameToLayer("Default"), shipLayerB = LayerMask.NameToLayer("Ghosts"), shipLayerC = LayerMask.NameToLayer("Tile Helpers");
        private static readonly System.Reflection.FieldInfo stepsField = AccessTools.Field(typeof(Pathfinder), "goPath");
        private static readonly Dictionary<GameObject, Renderer> Steps = new Dictionary<GameObject, Renderer>();
        private static bool told;
        private static GameObject heldLast;
        private static Renderer[] heldParts = new Renderer[0];

        /// <summary>Once, for the log: how the selected crew member is drawn, so a cut-out that does not work can be diagnosed.</summary>
        private static void Tell(CondOwner person, Renderer[] usable)
        {
            try
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder("Cut-outs: " + person.strName + " has " + usable.Length + " usable parts. Lamps drawn at layer " + lightSort + " order " + (lightOrder + 20) + " queue " + (lightQueue + 20) + " (known " + lightKnown + ").");
                foreach (Renderer r in person.gameObject.GetComponentsInChildren<Renderer>(true))
                {
                    Material m = r.sharedMaterial;
                    sb.Append("\n  ").Append(r.GetType().Name).Append(" '").Append(r.name).Append("' on ").Append(r.enabled && r.gameObject.activeInHierarchy ? "" : "(off) ")
                      .Append("layer ").Append(LayerMask.LayerToName(r.gameObject.layer)).Append(" order ").Append(r.sortingOrder)
                      .Append(" shader ").Append(m == null || m.shader == null ? "none" : m.shader.name)
                      .Append(" tex ").Append(m == null || !m.HasProperty("_MainTex") || m.mainTexture == null ? "none" : m.mainTexture.name + " " + m.mainTexture.width + "x" + m.mainTexture.height)
                      .Append(" z ").Append(r.transform.position.z.ToString("0.000"));
                }
                Plugin.Log.LogInfo(sb.ToString());
            }
            catch (Exception e) { Plugin.Once("Describing the crew member failed", e); }
        }

        /// <summary>The parts of a thing that can be cut out: drawn, textured, and not a lamp's light or a marking.</summary>
        private static Renderer[] Maskable(GameObject thing)
        {
            List<Renderer> found = new List<Renderer>();
            if (thing != null)
                foreach (Renderer r in thing.GetComponentsInChildren<Renderer>(false))
                {
                    if (r == null || !r.enabled || r.name.StartsWith("Tt", StringComparison.Ordinal)) continue;
                    // Only what the game draws as part of the ship: its ship camera takes these three layers and no others.
                    // A lamp's pool of light is a mesh too, on a layer of its own, and a cut-out of that would blot the
                    // shine out wherever the lamp shone.
                    int on = r.gameObject.layer;
                    if (on != shipLayerA && on != shipLayerB && on != shipLayerC) continue;
                    if (r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name.IndexOf("LoSPass", StringComparison.Ordinal) >= 0) continue;
                    if (r is SpriteRenderer) { found.Add(r); continue; }
                    // A crew member is a jointed figure, not a flat picture: each part is a skinned mesh moved by its bones.
                    SkinnedMeshRenderer skin = r as SkinnedMeshRenderer;
                    if (skin != null) { if (skin.sharedMesh != null && skin.sharedMaterial != null && skin.sharedMaterial.HasProperty("_MainTex")) found.Add(r); continue; }
                    if (r is MeshRenderer && r.GetComponent<MeshFilter>() != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_MainTex")) found.Add(r);
                }
            return found.ToArray();
        }

        /// <summary>Twice a second: what stands on each shining marking, and draws above its paint.</summary>
        private static void Survey()
        {
            Things.Clear(); Glowing.Clear(); Bodies.Clear();
            foreach (Drawn x in Shown.Values)
            {
                if (x.Over == null || !x.Want || x.Floor == null || x.Floor.ship == null) continue;
                Bounds b = x.Rend.bounds;
                Glowing.Add(b);
                float z = x.Go.transform.position.z;
                for (int tx = Mathf.RoundToInt(b.min.x + 0.5f); tx <= Mathf.RoundToInt(b.max.x - 0.5f); tx++)
                    for (int ty = Mathf.RoundToInt(b.min.y + 0.5f); ty <= Mathf.RoundToInt(b.max.y - 0.5f); ty++)
                    {
                        OnTile.Clear();
                        x.Floor.ship.GetCOsAtWorldCoords1(new Vector2(tx, ty), null, true, true, OnTile);
                        foreach (CondOwner co in OnTile)
                        {
                            if (co == null || co == x.Floor) continue;
                            foreach (Renderer r in Maskable(co.gameObject))
                            {
                                // Above the paint the same way the game decides it: a later place in the drawing order, or the same place and nearer.
                                bool above = r.sortingOrder > x.Rend.sortingOrder || (r.sortingOrder == x.Rend.sortingOrder && r.transform.position.z < z);
                                if (above) Things.Add(r);
                            }
                        }
                    }
            }
        }

        /// <summary>Every frame: a black copy of each wanted thing, kept in step with it.</summary>
        private static void Masks()
        {
            Spent.Clear();
            foreach (KeyValuePair<Renderer, Cut> c in Cuts) if (c.Key == null || !Wanted.Contains(c.Key)) Spent.Add(c.Key);
            foreach (Renderer r in Spent) { Cut c = Cuts[r]; if (c.Go != null) UnityEngine.Object.Destroy(c.Go); if (c.Mat != null) UnityEngine.Object.Destroy(c.Mat); Cuts.Remove(r); }
            if (bright == null) return;
            foreach (Renderer src in Wanted)
            {
                Cut c;
                if (!Cuts.TryGetValue(src, out c))
                {
                    c = new Cut { Go = new GameObject("TtCut") };
                    c.Go.layer = lightLayer >= 0 ? lightLayer : src.gameObject.layer;
                    c.Mat = new Material(bright) { color = Color.black };
                    if (src is SpriteRenderer) { c.Sprite = c.Go.AddComponent<SpriteRenderer>(); c.Sprite.color = Color.black; c.Rend = c.Sprite; }
                    else if (src is SkinnedMeshRenderer)
                    {
                        // The same mesh on the same bones takes the same pose, frame for frame.
                        SkinnedMeshRenderer body = (SkinnedMeshRenderer)src;
                        c.Skin = c.Go.AddComponent<SkinnedMeshRenderer>();
                        c.Skin.sharedMesh = body.sharedMesh; c.Skin.bones = body.bones; c.Skin.rootBone = body.rootBone;
                        c.Skin.localBounds = body.localBounds; c.Skin.updateWhenOffscreen = true;
                        c.Rend = c.Skin;
                    }
                    else
                    {
                        c.From = src.GetComponent<MeshFilter>();
                        c.Filter = c.Go.AddComponent<MeshFilter>();
                        c.Rend = c.Go.AddComponent<MeshRenderer>();
                    }
                    c.Rend.sharedMaterial = c.Mat;
                    Order(c.Rend, 10);
                    Cuts[src] = c;
                }
                Transform from = src.transform, to = c.Go.transform;
                to.position = from.position; to.rotation = from.rotation; to.localScale = from.lossyScale;
                bool on = src.enabled && src.gameObject.activeInHierarchy;
                if (c.Rend.enabled != on) c.Rend.enabled = on;
                if (!on) continue;
                if (c.Sprite != null)
                {
                    SpriteRenderer sr = (SpriteRenderer)src;
                    if (c.Sprite.sprite != sr.sprite) c.Sprite.sprite = sr.sprite;
                    c.Sprite.flipX = sr.flipX; c.Sprite.flipY = sr.flipY;
                    continue;
                }
                if (c.Skin == null && c.From != null && c.Filter.sharedMesh != c.From.sharedMesh) c.Filter.sharedMesh = c.From.sharedMesh;
                Material m = src.sharedMaterial;
                if (m == null || !m.HasProperty("_MainTex")) { c.Rend.enabled = false; continue; }
                if (c.Mat.mainTexture != m.mainTexture) c.Mat.mainTexture = m.mainTexture;
                c.Mat.mainTextureOffset = m.mainTextureOffset; c.Mat.mainTextureScale = m.mainTextureScale;
            }
        }

        /// <summary>A flat sheet cut into quarter-tile squares, so the shine can be faded corner by corner.</summary>
        private static Mesh Grid(int nx, int ny)
        {
            Mesh m;
            if (Grids.TryGetValue(nx * 1000 + ny, out m) && m != null) return m;
            Vector3[] vs = new Vector3[(nx + 1) * (ny + 1)];
            Vector2[] uv = new Vector2[vs.Length];
            Color32[] cs = new Color32[vs.Length];
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++)
                {
                    int k = j * (nx + 1) + i;
                    uv[k] = new Vector2(i / (float)nx, j / (float)ny);
                    vs[k] = new Vector3(uv[k].x - 0.5f, uv[k].y - 0.5f, 0f);
                    cs[k] = new Color32(255, 255, 255, 255);
                }
            int[] tri = new int[nx * ny * 12];
            int t = 0;
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int p = j * (nx + 1) + i, q = p + 1, r = p + nx + 1, u = r + 1;
                    tri[t++] = p; tri[t++] = r; tri[t++] = q; tri[t++] = r; tri[t++] = u; tri[t++] = q;      // both faces, as the plain quad
                    tri[t++] = p; tri[t++] = q; tri[t++] = r; tri[t++] = r; tri[t++] = q; tri[t++] = u;
                }
            m = new Mesh { name = "TtGrid" };
            m.vertices = vs; m.uv = uv; m.colors32 = cs; m.triangles = tri;
            m.RecalculateNormals();
            Grids[nx * 1000 + ny] = m;
            return m;
        }

        /// <summary>
        /// Every frame: the bright layer is drawn with the lights, which know nothing of who is standing where, so it
        /// would show through anyone on top of it. Round each person the shine fades to nothing, a soft hole that
        /// moves with them; the rest of the marking goes on shining.
        /// </summary>
        private static void Cover()
        {
            Feet.Clear();
            Wanted.Clear();
            foreach (Renderer r in Things) if (r != null) Wanted.Add(r);
            // A part being placed or moved is drawn over the deck too, and is on no tile yet.
            GameObject held = CrewSim.objInstance != null && Glowing.Count > 0 ? CrewSim.objInstance.goSelPart : null;
            if (held != null)
            {
                if (held != heldLast) { heldLast = held; heldParts = Maskable(held); }
                foreach (Renderer r in heldParts) if (r != null) Wanted.Add(r);
            }
            else heldLast = null;
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew != null && crew.ship != null && Glowing.Count > 0)
                foreach (CondOwner person in crew.ship.GetPeople(true))
                {
                    if (person == null || person.tf == null) continue;
                    // The footprints that mark where they are walking to: the game's own, kept on their pathfinder.
                    try
                    {
                        Pathfinder pf = person.Pathfinder;
                        GameObject steps = pf == null || stepsField == null ? null : stepsField.GetValue(pf) as GameObject;
                        if (steps != null && steps.activeInHierarchy)
                        {
                            Renderer sr;
                            if (!Steps.TryGetValue(steps, out sr)) Steps[steps] = sr = steps.GetComponent<MeshRenderer>();
                            if (sr != null && sr.GetComponent<MeshFilter>() != null) Wanted.Add(sr);
                        }
                    }
                    catch (Exception e) { Plugin.Once("Finding the walk marker failed", e); }
                    Vector2 at = new Vector2(person.tf.position.x, person.tf.position.y);
                    bool near = false;
                    for (int i = 0; i < Glowing.Count && !near; i++)
                        near = Mathf.Abs(at.x - Glowing[i].center.x) < Glowing[i].extents.x + 1.5f && Mathf.Abs(at.y - Glowing[i].center.y) < Glowing[i].extents.y + 1.5f;
                    if (!near) continue;
                    Renderer[] body;
                    if (!Bodies.TryGetValue(person, out body))
                    {
                        Bodies[person] = body = Maskable(person.gameObject);
                        if (!told && person == crew) { told = true; Tell(person, body); }
                    }
                    if (body.Length == 0) Feet.Add(at);          // nothing to cut their shape from: the soft patch instead
                    else foreach (Renderer r in body) if (r != null) Wanted.Add(r);
                }
            Masks();
            foreach (Drawn x in Shown.Values)
            {
                if (x.Over == null || !x.Want) continue;
                if (!x.Over.enabled) x.Over.enabled = true;
                if (x.Over.sortingOrder != lightOrder || x.Over.sortingLayerID != lightSort) Order(x.Over, 0);      // made before any lamp was seen
                if (x.Finish == Art.Reflective) continue;      // its sheet is its own, shaded corner by corner
                Transform tf = x.Over.transform;
                if (x.Sheet == null)
                {
                    Vector3 size = tf.lossyScale;
                    x.Nx = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(size.x) * 4f), 4, 32);
                    x.Ny = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(size.y) * 4f), 4, 32);
                    x.Sheet = x.Over.GetComponent<MeshFilter>();
                    if (x.Sheet == null) continue;
                    x.Sheet.sharedMesh = Grid(x.Nx, x.Ny);
                }
                Bounds b = x.Rend.bounds;
                bool near = false;
                for (int i = 0; i < Feet.Count && !near; i++)
                    near = Mathf.Abs(Feet[i].x - b.center.x) < b.extents.x + HoleOut && Mathf.Abs(Feet[i].y - b.center.y) < b.extents.y + HoleOut;
                Mesh whole = Grid(x.Nx, x.Ny);
                if (!near) { if (x.Sheet.sharedMesh != whole) x.Sheet.sharedMesh = whole; continue; }
                if (x.Own == null) { x.Own = UnityEngine.Object.Instantiate(whole); x.Own.name = "TtGridOwn"; x.Tint = new Color32[whole.vertexCount]; }
                Vector3[] vs = whole.vertices;
                for (int k = 0; k < vs.Length; k++)
                {
                    Vector3 w = tf.TransformPoint(vs[k]);
                    float least = float.MaxValue;
                    for (int i = 0; i < Feet.Count; i++) least = Mathf.Min(least, (Feet[i].x - w.x) * (Feet[i].x - w.x) + (Feet[i].y - w.y) * (Feet[i].y - w.y));
                    float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HoleIn, HoleOut, Mathf.Sqrt(least)));
                    x.Tint[k] = new Color32(255, 255, 255, (byte)(open * 255f));
                }
                x.Own.colors32 = x.Tint;
                if (x.Sheet.sharedMesh != x.Own) x.Sheet.sharedMesh = x.Own;
            }
        }

        /// <summary>Make every marking again, after a change to how the finishes look.</summary>
        internal static void Redo()
        {
            foreach (string k in new List<string>(Shown.Keys)) Drop(k);
            looked = -10f; shone = -10f;
        }

        private static void Drop(string key)
        {
            Drawn d;
            if (!Shown.TryGetValue(key, out d)) return;
            if (d.Go != null) UnityEngine.Object.Destroy(d.Go);
            if (d.Own != null) UnityEngine.Object.Destroy(d.Own);
            Shown.Remove(key);
        }

        private static void Make(CondOwner floor, string spot, string value, bool pending)
        {
            int layer = 0, hashAt = spot.IndexOf('#');
            if (hashAt >= 0) { int.TryParse(spot.Substring(hashAt + 1), out layer); }
            bool dim = value.EndsWith(Dim, StringComparison.Ordinal);
            string[] at = (hashAt < 0 ? spot : spot.Substring(0, hashAt)).Split(','), v = (dim ? value.Substring(0, value.Length - Dim.Length) : value).Split('|');
            int dx, dy, rot = 0, finish = 0, tiles = 0;
            if (at.Length != 2 || !int.TryParse(at[0], out dx) || !int.TryParse(at[1], out dy) || v.Length < 1) return;
            if (v.Length > 1) int.TryParse(v[1], out rot);
            if (v.Length > 3) int.TryParse(v[3], out finish);
            if (v.Length > 4) int.TryParse(v[4], out tiles);
            Color paint = Art.FromHex(v.Length > 2 ? v[2] : null);
            Art.Symbol sym = Art.Get(v[0]);
            // What the paint looks like under the ship's lights. Matte is duller and a touch thinner;
            // reflective is pushed toward white; luminous paint by daylight is a pale wash of its phosphor.
            float solid = Plugin.Opacity.Value;
            float md = Plugin.MatteDark.Value;
            Color lit = finish == Art.Matte ? new Color(paint.r * md, paint.g * md, paint.b * md)
                : finish == Art.Reflective ? Color.Lerp(paint, Color.white, Plugin.ReflectBase.Value)
                : finish == Art.Luminous ? Color.Lerp(new Color(0.9f, 0.9f, 0.86f), paint, Plugin.GlowWash.Value) : paint;
            if (pending) { lit = paint; finish = Art.Normal; solid *= 0.45f; }      // an order: a faint copy, and no light of its own
            if (dim) { finish = Art.Normal; solid *= 0.3f; }                        // to be cleaned off: barely there
            Texture2D tex = Art.Coloured(sym, lit, finish == Art.Matte ? solid * Plugin.MatteThin.Value : solid);
            Renderer floorRend = floor.GetComponent<Renderer>();
            if (tex == null || floorRend == null) return;

            if (quad == null)
            {
                quad = new Mesh { name = "TtQuad" };
                quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
                quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
                quad.triangles = new[] { 0, 2, 1, 2, 3, 1, 0, 1, 2, 2, 1, 3 };        // both faces
                quad.RecalculateNormals();
            }
            MeshFilter stock = floor.GetComponent<MeshFilter>();
            GameObject go = new GameObject("TtDecal");
            go.layer = floor.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = stock != null && stock.sharedMesh != null ? stock.sharedMesh : quad;
            MeshRenderer rend = go.AddComponent<MeshRenderer>();
            Material mat;
            if (Plugin.Lit.Value && !pending && floorRend.sharedMaterial != null)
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
            mat.name = "TtDecal " + value;
            rend.sharedMaterial = mat;
            rend.sortingLayerID = floorRend.sortingLayerID;
            rend.sortingOrder = floorRend.sortingOrder + 1;     // one step above the floor and no more, or markings draw over the crew and everything else on the deck

            // Whole tiles: an odd-sized marking centres on the tile, an even-sized one sits on its corner.
            float w = tiles > 0 ? tiles : Mathf.Max(1, Mathf.RoundToInt(tex.width / 16f)), h = tiles > 0 ? tiles : Mathf.Max(1, Mathf.RoundToInt(tex.height / 16f));
            bool turned = (rot & 1) == 1;
            float sx = turned ? h : w, sy = turned ? w : h;
            Vector3 p = new Vector3(Mathf.RoundToInt(floor.tf.position.x) + dx + ((int)sx % 2 == 0 ? 0.5f : 0f),
                                    Mathf.RoundToInt(floor.tf.position.y) + dy - ((int)sy % 2 == 0 ? 0.5f : 0f), floor.tf.position.z - Lift - Step * 2f * (layer + (pending ? Layers : 0)));     // later prints a hair above earlier ones, orders above both
            go.transform.position = p;
            go.transform.rotation = Quaternion.Euler(0f, 0f, -90f * (rot & 3));
            go.transform.localScale = new Vector3(w, h, 1f);

            // Reflective and luminous paint have a second, self-bright layer whose strength follows the light:
            // reflective shines back when a lamp reaches it, luminous glows when none does.
            Renderer over = null;
            if (finish == Art.Reflective || finish == Art.Luminous)
            {
                if (bright == null) bright = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default") ?? Shader.Find("Unlit/Transparent");
                if (bright != null)
                {
                    GameObject top = new GameObject("TtDecalShine");
                    // The game draws the ship unlit, then a second camera draws the lights over it, and that lit picture is what
                    // you see: anything drawn with the ship is black where no lamp reaches, whatever its shader. So the bright
                    // layer is drawn with the lights instead, where its colour goes straight into the lit picture.
                    int lights = LayerMask.NameToLayer("Light Sprites");
                    top.layer = lights >= 0 ? lights : go.layer;
                    top.transform.SetParent(go.transform, false);
                    top.transform.localPosition = new Vector3(0f, 0f, -Step);
                    top.AddComponent<MeshFilter>().sharedMesh = quad;
                    MeshRenderer tr = top.AddComponent<MeshRenderer>();
                    Material tm = new Material(bright);
                    tm.mainTexture = Art.Coloured(sym, Color.white, 1f);
                    tm.color = new Color(1f, 1f, 1f, 0f);
                    tr.sharedMaterial = tm;
                    Order(tr, 0);
                    tr.enabled = false;
                    over = tr;
                }
            }
            Shown[(pending ? "~" : "") + floor.strID + "|" + spot] = new Drawn
            {
                Go = go, Rend = rend, FloorRend = floorRend, Floor = floor, Value = value, Over = over, Finish = finish,
                Shine = finish == Art.Reflective ? Color.Lerp(paint, Color.white, Plugin.ReflectWhite.Value) : paint, At = new Vector2(p.x, p.y), Charge = -1f
            };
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
                    if (x.Over != null && !on && x.Over.enabled) x.Over.enabled = false;
                }
                foreach (string k in Gone) Drop(k);
                Shine();
                Cover();
            }
            if (Time.unscaledTime - looked < 3f || CrewSim.objInstance == null || !Plugin.Enabled.Value) return;
            looked = Time.unscaledTime;
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew == null || crew.ship == null) return;
            foreach (CondOwner co in crew.ship.GetCOs(null, false, true, true))
            {
                if (co == null) continue;
                if (co.mapGUIPropMaps == null) continue;
                bool ordered = co.mapGUIPropMaps.ContainsKey(PendKey), cleaning = co.mapGUIPropMaps.ContainsKey(CleanKey);
                if (ordered || cleaning || co.mapGUIPropMaps.ContainsKey(MapKey)) Show(co);
                if (ordered) Jobs.Ensure(co);
                if (cleaning) Jobs.EnsureClean(co);
            }
        }

        /// <summary>
        /// True if light from this point gets to the marking, by the game's own rule for what
        /// blocks light: the shadow boxes its lighting is drawn with. Walls and closed doors stop
        /// it; an open door, a window or a gap in the hull does not. The same sums as the game's
        /// Visibility.IsCondOwnerLOSVisibleBlocks, but from a point, since the sun and reflected
        /// light belong to no item.
        /// </summary>
        private static bool Sees(Visibility light, Vector2 from, Vector2 to)
        {
            try
            {
                if (CrewSim.blocks == null || (from - to).sqrMagnitude <= 1f) return true;
                float x0 = Mathf.Min(from.x, to.x) - 0.001f, x1 = Mathf.Max(from.x, to.x) + 0.001f;
                float y0 = Mathf.Min(from.y, to.y) - 0.001f, y1 = Mathf.Max(from.y, to.y) + 0.001f;
                Vector2 d = to - from;
                float len = d.magnitude;
                Transform own = light.tfParent;
                foreach (Block b in CrewSim.blocks)
                {
                    if (b == null || b.bIsGlass || b.TF == null) continue;
                    if (b.x + b.rx < x0 || b.x - b.rx > x1 || b.y + b.ry < y0 || b.y - b.ry > y1) continue;
                    // A long ray (the sun's) has a huge box round it: drop boxes far off the line.
                    if (Mathf.Abs(d.x * (b.y - from.y) - d.y * (b.x - from.x)) > (b.rx + b.ry) * len) continue;
                    if (own != null && b.TF.parent == own) continue;                    // the lamp's own fitting
                    if (Mathf.Abs(b.x - from.x) < b.rx && Mathf.Abs(b.y - from.y) < b.ry) continue;
                    if (Mathf.Abs(b.x - to.x) < b.rx && Mathf.Abs(b.y - to.y) < b.ry) continue;
                    Edges.Clear();
                    List<Segment> edges = Edges;
                    b.GetSegments(ref edges);
                    foreach (Segment e in edges)
                    {
                        float u = 0f, t = 0f;
                        if (!Visibility.SolveST(ref u, ref t, from, to, e.pos1, e.pos2)) continue;
                        if (u < 0f || 1f < u || t < 0f || 1f < t) continue;
                        return false;
                    }
                }
                return true;
            }
            catch (Exception e) { Plugin.Once("Checking a light's line of sight failed", e); return true; }
        }

        /// <summary>
        /// Twice a second: is a working lamp shining on each special marking? Reflective paint
        /// answers the light. Luminous paint soaks it up, then gives it back in the dark, fading
        /// over GlowMinutes of game time.
        /// </summary>
        private static readonly List<Visibility> Carried = new List<Visibility>();
        private static double shineAt = -1.0;

        // The game shapes every lamp with a picture laid over the deck, centred on the lamp and reaching out to its radius:
        // a soft disc for a wall lamp, a cone for a head lamp. The picture turns with whatever the lamp is fixed to. These
        // are the stock disc's values from centre to edge, read out of the game's files, since that picture cannot be read
        // while the game runs.
        private static readonly float[] Disc = { 0.98f, 0.98f, 0.98f, 0.98f, 0.98f, 0.97f, 0.95f, 0.89f, 0.80f, 0.69f, 0.55f, 0.40f, 0.25f, 0.14f, 0.06f, 0.01f, 0f };
        private const int Grain = 32;
        private static readonly Dictionary<Texture, float[]> Shapes = new Dictionary<Texture, float[]>();
        private static readonly Dictionary<Visibility, float[]> ShapeOf = new Dictionary<Visibility, float[]>();

        /// <summary>
        /// Any picture at all, read by drawing it small onto a surface that can be read back. This is what makes the stock
        /// disc readable, and any lamp picture another mod brings that the game would not otherwise let a script see.
        /// </summary>
        private static float[] Copied(Texture tex)
        {
            RenderTexture was = RenderTexture.active, rt = null;
            Texture2D copy = null;
            try
            {
                rt = RenderTexture.GetTemporary(Grain, Grain, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                copy = new Texture2D(Grain, Grain, TextureFormat.ARGB32, false);
                copy.ReadPixels(new Rect(0f, 0f, Grain, Grain), 0, 0);
                copy.Apply();
                Color[] px = copy.GetPixels();
                float[] grid = new float[Grain * Grain];
                float most = 0f;
                for (int i = 0; i < px.Length; i++) { grid[i] = (0.3f * px[i].r + 0.59f * px[i].g + 0.11f * px[i].b) * px[i].a; most = Mathf.Max(most, grid[i]); }
                Plugin.Log.LogInfo("Lamp shape '" + tex.name + "' (" + tex.width + "x" + tex.height + ") read by copying; brightest point " + most.ToString("0.00") + ".");
                return most > 0.01f ? grid : null;       // a blank copy means the copy failed: fall back to the built-in disc
            }
            catch (Exception e) { Plugin.Once("Copying a lamp's shape failed", e); return null; }
            finally
            {
                RenderTexture.active = was;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (copy != null) UnityEngine.Object.Destroy(copy);
            }
        }

        /// <summary>A lamp's picture as a small grid of brightness, or null if it cannot be had, when the built-in disc stands in.</summary>
        private static float[] Shape(Visibility v)
        {
            float[] grid;
            if (ShapeOf.TryGetValue(v, out grid)) return grid;
            grid = null;
            try
            {
                MeshRenderer mr = v.GetComponent<MeshRenderer>();
                Texture2D tex = null;
                if (mr != null)
                    foreach (Material m in mr.sharedMaterials)
                        if (m != null && m.HasProperty("_CookieTex")) { tex = m.GetTexture("_CookieTex") as Texture2D; if (tex != null) break; }
                if (tex != null && !Shapes.TryGetValue(tex, out grid))
                {
                    try
                    {
                        grid = new float[Grain * Grain];
                        for (int j = 0; j < Grain; j++)
                            for (int i = 0; i < Grain; i++)
                            {
                                Color c = tex.GetPixelBilinear((i + 0.5f) / Grain, (j + 0.5f) / Grain);
                                grid[j * Grain + i] = (0.3f * c.r + 0.59f * c.g + 0.11f * c.b) * c.a;
                            }
                    }
                    catch (Exception) { grid = Copied(tex); }   // the game keeps this one where a script cannot read it: have the graphics card draw a copy that can be
                    Shapes[tex] = grid;
                }
            }
            catch (Exception e) { Plugin.Once("Reading a lamp's shape failed", e); }
            ShapeOf[v] = grid;
            return grid;
        }

        /// <summary>
        /// How much of one lamp's light falls on a point, worked out as the game lights the deck: the lamp's colour and
        /// strength (the colour's alpha), shaped by the lamp's picture, which is laid out exactly as the game lays it
        /// (Visibility.ResetLightMesh), given a clear line to the lamp. So a head lamp lights what is in front of its
        /// wearer and a wall lamp fades the way it does on the deck.
        /// </summary>
        private static float Falls(Visibility v, Vector2 at)
        {
            if (v == null || v.GO == null || !v.GO.activeInHierarchy) return 0f;
            Color lc = v.LightColor;
            float strength = (0.3f * lc.r + 0.59f * lc.g + 0.11f * lc.b) * lc.a;
            if (strength < 0.01f) return 0f;                                    // lit, but black
            float reach = Mathf.Max(0.5f, v.Radius);
            Vector3 lp = v.transform.position;
            Vector2 from = new Vector2(lp.x, lp.y), p = at - from;
            float far = p.magnitude;
            if (far >= reach) return 0f;
            float shape;
            float[] grid = Shape(v);
            if (grid == null)
            {
                float t = far / reach * (Disc.Length - 1);
                int k = Mathf.Min((int)t, Disc.Length - 2);
                shape = Mathf.Lerp(Disc[k], Disc[k + 1], t - k);
            }
            else
            {
                float turn = v.tfParent != null ? -v.tfParent.rotation.eulerAngles.z * Mathf.Deg2Rad : 0f;
                float cs = Mathf.Cos(turn) / reach / 2f, sn = Mathf.Sin(turn) / reach / 2f;
                float u = 0.5f + cs * p.x - sn * p.y, w = 0.5f + sn * p.x + cs * p.y;
                if (u < 0f || u > 1f || w < 0f || w > 1f) return 0f;
                shape = grid[Mathf.Min((int)(w * Grain), Grain - 1) * Grain + Mathf.Min((int)(u * Grain), Grain - 1)];
            }
            float falls = strength * shape;
            if (falls < 0.002f) return 0f;                                      // too faint to be worth a line-of-sight test
            return Sees(v, from, at) ? falls : 0f;
        }

        private static readonly List<Visibility> InReach = new List<Visibility>();

        /// <summary>
        /// Reflective paint, corner by corner. A lamp's light has an edge: the rim of a beam, the shadow a door frame throws.
        /// Judged once at its middle, a whole tile would shine or not; judged at each corner of a half-tile grid and blended
        /// between, the shine stops where the light stops.
        /// </summary>
        private static void Reflect(Drawn x, bool due, float ease, double now)
        {
            bool first = x.Pts == null;
            if (first)
            {
                Transform tf = x.Over.transform;
                Vector3 size = tf.lossyScale;
                x.Nx = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(size.x) * 2f), 2, 16);
                x.Ny = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(size.y) * 2f), 2, 16);
                x.Sheet = x.Over.GetComponent<MeshFilter>();
                if (x.Sheet == null) return;
                Mesh whole = Grid(x.Nx, x.Ny);
                x.Own = UnityEngine.Object.Instantiate(whole); x.Own.name = "TtGridOwn";
                x.Sheet.sharedMesh = x.Own;
                Vector3[] vs = whole.vertices;
                x.Pts = new Vector2[vs.Length];
                for (int k = 0; k < vs.Length; k++) { Vector3 w = tf.TransformPoint(vs[k]); x.Pts[k] = new Vector2(w.x, w.y); }
                x.FixedV = new float[vs.Length]; x.AlphaV = new float[vs.Length]; x.Tint = new Color32[vs.Length];
                x.Span = Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y)) * 0.75f;
            }
            if (due || first)
            {
                x.SeenAt = now;
                for (int k = 0; k < x.Pts.Length; k++)
                {
                    float still = 0f;
                    for (int i = 0; i < Lamps.Count && still < 1f; i++) still += Falls(Lamps[i], x.Pts[k]);
                    x.FixedV[k] = still;
                }
            }
            // Only the carried lamps that could reach this marking at all.
            InReach.Clear();
            for (int i = 0; i < Carried.Count; i++)
            {
                Visibility v = Carried[i];
                if (v == null || v.GO == null || !v.GO.activeInHierarchy) continue;
                Vector3 lp = v.transform.position;
                if ((new Vector2(lp.x, lp.y) - x.At).magnitude < v.Radius + x.Span) InReach.Add(v);
            }
            float gain = Plugin.ReflectGain.Value, most = 0f;
            bool changed = first;
            for (int k = 0; k < x.Pts.Length; k++)
            {
                float light = x.FixedV[k];
                for (int i = 0; i < InReach.Count && light < 1f; i++) light += Falls(InReach[i], x.Pts[k]);
                float want = Mathf.Clamp01(light * gain), was = x.AlphaV[k];
                float next = Mathf.Abs(want - was) < 0.004f ? want : Mathf.Lerp(was, want, ease);
                if (next != was) { x.AlphaV[k] = next; x.Tint[k] = new Color32(255, 255, 255, (byte)(next * 255f)); changed = true; }
                else if (first) x.Tint[k] = new Color32(255, 255, 255, (byte)(next * 255f));
                if (next > most) most = next;
            }
            if (changed) x.Own.colors32 = x.Tint;
            float cap = Plugin.ReflectShine.Value;
            x.Alpha = most * cap;
            bool show = x.Alpha > 0.01f && x.Rend.enabled;
            x.Want = show;
            if (!show && x.Over.enabled) x.Over.enabled = false;
            if (show) x.Over.sharedMaterial.color = new Color(x.Shine.r, x.Shine.g, x.Shine.b, cap);
        }

        /// <summary>
        /// Every frame: how brightly each luminous or reflective marking shines.
        ///
        /// Lamps come in two kinds. Fixed ones (wall lamps, equipment lights, the sun) do not move, so the light they put on
        /// a marking is worked out now and then, a sixth of the markings each frame. Lamps a person carries (head, arm and
        /// hand lamps, a tool's sparks) move every frame and there are only a few, so theirs is worked out every frame.
        /// The marking's brightness then eases toward the answer, so nothing steps.
        /// </summary>
        private static void Shine()
        {
            // Twice a second: which lights there are and who carries them, and what is standing on the markings.
            if (Time.unscaledTime - shone >= 0.5f)
            {
                shone = Time.unscaledTime;
                Lamps.Clear(); Carried.Clear(); ShapeOf.Clear();
                if (CrewSim.aLights != null)
                    foreach (Visibility light in CrewSim.aLights)
                    {
                        if (light == null) continue;
                        bool carried = (light.tfParent != null && light.tfParent.GetComponentInParent<Crew>() != null) || light.GetComponentInParent<Crew>() != null;
                        (carried ? Carried : Lamps).Add(light);
                    }
                try { Survey(); }
                catch (Exception e) { Plugin.Once("Finding what stands on the markings failed", e); }
            }
            double now = StarSystem.fEpoch;
            float dt = shineAt < 0.0 ? 0f : Mathf.Clamp((float)(now - shineAt), 0f, 3600f);
            shineAt = now;
            float fadeOut = Mathf.Max(30f, Plugin.GlowMinutes.Value * 60f) / 3f;      // about 5% left at the end
            float ease = 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.12f);
            int turn = Time.frameCount % 6, n = 0;
            foreach (Drawn x in Shown.Values)
            {
                if (x.Over == null || x.Go == null) continue;
                if (x.Finish == Art.Reflective) { Reflect(x, n++ % 6 == turn, ease, now); continue; }
                if (n++ % 6 == turn || x.SeenAt < 0.0)
                {
                    x.SeenAt = now;
                    float still = 0f;
                    for (int i = 0; i < Lamps.Count && still < 1f; i++) still += Falls(Lamps[i], x.At);
                    x.Fixed = still;
                }
                float light = x.Fixed;
                for (int i = 0; i < Carried.Count && light < 1f; i++) light += Falls(Carried[i], x.At);
                if (x.Finish == Art.Reflective)
                    // Reflective paint throws back much more of what reaches it than the deck does: it is bright where the deck has gone dim.
                    x.Target = Plugin.ReflectShine.Value * Mathf.Clamp01(light * Plugin.ReflectGain.Value);
                else
                {
                    // Luminous paint is charged by any real light and fades in the dark, over GlowTime. Nothing else changes
                    // it: it glows the same with a lamp on it as without. The game adds lamp light softly on top of what is
                    // already there, so in a lit room the glow is lost in the light by itself, as it is in life.
                    if (light > 0.03f) x.Charge = 1f;
                    else if (x.Charge < 0f) x.Charge = 0f;
                    else x.Charge *= Mathf.Exp(-dt / fadeOut);
                    x.Target = x.Charge * Plugin.GlowStrength.Value;
                }
                x.Alpha = Mathf.Abs(x.Target - x.Alpha) < 0.004f ? x.Target : Mathf.Lerp(x.Alpha, x.Target, ease);
                bool show = x.Alpha > 0.01f && x.Rend.enabled;
                x.Want = show;
                if (!show && x.Over.enabled) x.Over.enabled = false;
                if (show) x.Over.sharedMaterial.color = new Color(x.Shine.r, x.Shine.g, x.Shine.b, x.Alpha);
            }
        }
    }

    /// <summary>
    /// The stencil kit: a hand tool the painter has to be carrying. It is a new kind of item, made
    /// here when the game's data has loaded, so the mod stays a single DLL with no data files.
    /// Each marking uses a little of it; the game's own wear does the counting, and destroys the
    /// kit when it is spent.
    /// </summary>
    internal static class Kit
    {
        internal const string Name = "ItmTtStencilKit01";
        private const string Image = Name + ".png";
        private const double Life = 10.0;           // StatDamageMax in the definition below
        private static bool made;
        private static readonly List<CondOwner> Found = new List<CondOwner>();

        private const string CoJson = @"[{
  ""strName"": ""ItmTtStencilKit01"", ""strNameShort"": ""Printer"",
  ""strNameFriendly"": ""T-Inker Surface Printer"",
  ""strDesc"": ""A hand-held direct-to-surface printer. A sealed internal reservoir of fast-setting solution is mixed with pigment on demand, so every colour and finish comes out of the one unit. Key in the lettering or pick a symbol, hold it to the deck, and it lays the marking down: arrows, labels, warnings or your own ship's emblem. Good for about two hundred tiles. DRM prevents refilling or cartridge replacement."",
  ""strItemDef"": ""ItmTtStencilKit01"", ""strType"": ""Item"", ""strLoot"": null,
  ""aInteractions"": [""DropItem"", ""PickupItem"", ""ACTTtPrint""],
  ""aStartingConds"": [""IsHandheld=1.0x1.0"", ""IsRigid=1.0x1.0"", ""IsSolid=1.0x1.0"", ""IsClippable=1.0x1.0"",
    ""StatMass=1.0x1.5"", ""StatBasePrice=1.0x85.0"", ""StatDamageMax=1.0x10"", ""IsCategoryTools=1.0x1""],
  ""mapCondTolerance"": [], ""mapPoints"": [],
  ""mapChargeProfiles"": [""Melee"", ""MeleeAttackDefault""],
  ""aUpdateCommands"": [""Destructable,StatDamage,ACTDefaultDestroy,StatDamageMax,1.0""],
  ""mapGUIPropMaps"": null, ""strPortraitImg"": ""ItmTtStencilKit01Port"",
  ""mapSlotEffects"": [""heldL"", ""HeldItmTtStencilKit01L"", ""heldR"", ""HeldItmTtStencilKit01R""], ""jsonPI"": null
}]";
        private const string ItemJson = @"[{
  ""strName"": ""ItmTtStencilKit01"", ""strImg"": ""ItmTtStencilKit01"", ""strImgNorm"": ""blank"", ""strImgDamaged"": """",
  ""strDmgColor"": ""DamageTintTransparent"", ""nDmgMode"": 0, ""bLerp"": false, ""bSinew"": true, ""fZScale"": 0.02, ""nCols"": 2,
  ""aSocketAdds"": [""TILItemAdds"", ""TILItemAdds""],
  ""aSocketForbids"": [""Blank"", ""Blank"", ""Blank"", ""Blank"", ""Blank"", ""TILItemForbids"", ""TILItemForbids"", ""Blank"", ""Blank"", ""Blank"", ""Blank"", ""Blank""],
  ""aSocketReqs"": [""Blank"", ""Blank"", ""Blank"", ""Blank"", ""Blank"", ""Blank"", ""Blank"", ""Blank"", ""Blank"", ""Blank"", ""Blank"", ""Blank""]
}]";      // two tiles wide and one high, set out exactly as the game's angle grinder is

        internal const string Use = "ACTTtPrint";
        internal const string Job = "ACTTtPrintJob";         // the job: walk to an ordered marking and print it
        internal const string Work = "ACTTtPrintWork";       // the printing itself, once there
        internal const string CleanWork = "ACTTtCleanWork";  // and the cleaning
        internal const string CleanJob = "ACTTtCleanJob";    // the job: walk to markings that are to go and clean them off
        internal const string Mark = "IsTtPrinter";          // what makes a printer a printer, so the job can ask for one as its tool
        private const string MarkTrigger = "TIsTtPrinter", MarkLoot = "CTTtPrintUse";
        internal static bool Tooled;                         // the job knows to fetch a printer, as an install job fetches its tools

        /// <summary>
        /// The game's jobs name their tools by what the tool is, not by which item it is, and send the crew member
        /// to fetch one if they are not carrying it. For that the printer needs a mark of its own, a test for the mark,
        /// and a list naming the test. Made from the game's own "is a tool" mark so nothing about it is new to the game.
        /// </summary>
        private static bool Tooling()
        {
            try
            {
                if (DataHandler.dictConds == null || DataHandler.dictCTs == null || DataHandler.dictLoot == null) return false;
                if (!DataHandler.dictConds.ContainsKey(Mark))
                {
                    JsonCond like;
                    if (!DataHandler.dictConds.TryGetValue("IsCategoryTools", out like) || like == null) return false;
                    JsonCond mine = (JsonCond)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(like, null);
                    mine.strName = Mark;
                    DataHandler.dictConds[Mark] = mine;
                }
                if (!DataHandler.dictCTs.ContainsKey(MarkTrigger))
                    DataHandler.dictCTs[MarkTrigger] = new CondTrigger { strName = MarkTrigger, aReqs = new[] { Mark } };
                Loot loot = DataHandler.GetLoot(MarkLoot);
                if (loot.strName != MarkLoot)
                {
                    loot.strName = MarkLoot;
                    loot.strType = "trigger";
                    loot.aCOs = new[] { MarkTrigger + "=1.0x1" };
                    DataHandler.dictLoot[MarkLoot] = loot;
                }
                return true;
            }
            catch (Exception e) { Plugin.Once("Teaching the game that a printer is a tool failed; print jobs will not fetch one", e); return false; }
        }

        /// <summary>
        /// Printers from before the mark existed are given it, so jobs can find them. A printer with no solution left
        /// loses it, so the game does not send anyone to fetch it for a print job. Returns the tiles of solution aboard
        /// (a printer that never runs out counts as one).
        /// </summary>
        internal static int Remark(Ship ship)
        {
            int tiles = 0;
            if (!Tooled || ship == null) return 0;
            foreach (CondOwner co in ship.GetCOs(null, true, true, true))
                if (co != null && co.strCODef == Name) tiles += Mark1(co);
            foreach (CondOwner person in ship.GetPeople(true))
            {
                if (person == null) continue;
                List<CondOwner> held = person.GetCOs(true, null);
                if (held == null) continue;
                foreach (CondOwner co in held)
                    if (co != null && co.strCODef == Name) tiles += Mark1(co);
            }
            return tiles;
        }

        private static int Mark1(CondOwner co)
        {
            int left = Plugin.Uses.Value <= 0 ? 1 : Left(co);
            if (left > 0 && !co.HasCond(Mark)) co.AddCondAmount(Mark, 1.0);
            else if (left <= 0 && co.HasCond(Mark)) co.ZeroCondAmount(Mark);
            return left;
        }

        private static void JobAction()
        {
            try
            {
                JsonInteraction panel;
                if (DataHandler.dictInteractions == null || DataHandler.dictInteractions.ContainsKey(Job)) return;
                if (!DataHandler.dictInteractions.TryGetValue("GUISensor", out panel) || panel == null) return;
                // Walk up to a thing and do something to it, with nothing opened afterwards.
                JsonInteraction mine = panel.Clone();
                mine.strName = Job;
                mine.strTitle = "Print Marking";
                mine.strDesc = "[us] [is] getting down to print a marking.";
                mine.strTooltip = "Prints the markings ordered on this piece of deck.";
                mine.strDuty = "Construct";
                mine.strMapIcon = "IcoRepair";
                mine.strIdleAnim = "Tooling";
                mine.aInverse = new string[0];
                mine.CTTestUs = "TIsHumanAwake";
                mine.CTTestThem = "TIsLootSpawnOK";
                mine.bHumanOnly = false;
                mine.bOpener = false;
                mine.fTargetPointRange = 1f;
                // The game takes up an action's pose when the action ends, not when it starts, and holds it until another
                // action sets a different one. So the job is two steps: a moment to get down to it, which ends by taking
                // up the working pose, and then the work, which takes the time, does the printing as it ends, and stands
                // the crew member up again.
                mine.fDuration = 0.0001f;
                if (Tooled) mine.aLootItms = new[] { "Use," + MarkLoot + ",true" };
                DataHandler.dictInteractions[Job] = mine;
                JsonInteraction work = mine.Clone();
                work.strName = Work;
                work.strDesc = "[us] [is] printing a marking on the deck.";
                work.strIdleAnim = "Idle";
                work.fDuration = 0.0014f;                      // about five seconds
                DataHandler.dictInteractions[Work] = work;
                // Cleaning is the same errand with nothing to carry.
                JsonInteraction clean = mine.Clone();
                clean.strName = CleanJob;
                clean.strTitle = "Clean Off Markings";
                clean.strDesc = "[us] [is] getting down to clean markings off.";
                clean.strTooltip = "Cleans off the markings on this piece of deck that are marked to go.";
                clean.aLootItms = new string[0];
                DataHandler.dictInteractions[CleanJob] = clean;
                JsonInteraction cleanWork = work.Clone();
                cleanWork.strName = CleanWork;
                cleanWork.strTitle = clean.strTitle;
                cleanWork.strDesc = "[us] [is] cleaning markings off the deck.";
                cleanWork.strTooltip = clean.strTooltip;
                cleanWork.aLootItms = new string[0];
                DataHandler.dictInteractions[CleanWork] = cleanWork;
                MethodInfo prepare = AccessTools.Method(typeof(DataHandler), "PrepareInflectedString", new[] { typeof(object), typeof(string) });
                if (prepare != null)
                    foreach (JsonInteraction ia in new[] { mine, clean, work, cleanWork })
                    {
                        prepare.Invoke(null, new object[] { ia, ia.strDesc });
                        prepare.Invoke(null, new object[] { ia, ia.strTooltip });
                    }
            }
            catch (Exception e) { Plugin.Once("Adding the print job failed", e); }
        }

        /// <summary>The kit's own entry on its right-click menu, which opens the marking window.</summary>
        private static void Action()
        {
            try
            {
                JsonInteraction order;
                if (DataHandler.dictInteractions == null || DataHandler.dictInteractions.ContainsKey(Use)) return;
                if (!DataHandler.dictInteractions.TryGetValue("ACTCancelTaskThem", out order) || order == null) return;
                JsonInteraction mine = order.Clone();
                mine.strName = Use;
                mine.strTitle = "Print Markings";
                mine.strDesc = "[us] [readies] the deck printer.";
                mine.strTooltip = "Opens the marking window: lettering, symbols and your own logos, ordered onto the deck for the crew to print.";
                mine.strActionGroup = "Work";
                mine.CTTestUs = "TIsHumanAwake";
                mine.CTTestThem = null;
                mine.bHumanOnly = true;
                mine.aInverse = new string[0];
                DataHandler.dictInteractions[Use] = mine;
                MethodInfo prepare = AccessTools.Method(typeof(DataHandler), "PrepareInflectedString", new[] { typeof(object), typeof(string) });
                if (prepare != null)
                {
                    prepare.Invoke(null, new object[] { mine, mine.strDesc });
                    prepare.Invoke(null, new object[] { mine, mine.strTooltip });
                }
            }
            catch (Exception e) { Plugin.Once("Adding the kit's menu entry failed", e); }
        }

        /// <summary>Adds the kit to the game's tables: its definition, its picture, and a place on supply kiosk shelves.</summary>
        /// <summary>
        /// How the paper doll holds a tool. The game's own tools each have a large picture drawn in the doll's frame with
        /// the grip in its left hand, mirrored for the right; without one, the small deck picture is stretched into the hand.
        /// This gives an item of ours the same: held as the game holds any soft-gripped thing, shown with its own picture.
        /// </summary>
        internal static void Hold(string item)
        {
            try
            {
                if (DataHandler.dictSlotEffects == null) return;
                foreach (string side in new[] { "L", "R" })
                {
                    JsonSlotEffects stock;
                    if (!DataHandler.dictSlotEffects.TryGetValue("HeldItmDefaultSoft" + side, out stock) || stock == null) continue;
                    JsonSlotEffects mine = stock.Clone();
                    mine.strName = "Held" + item + side;
                    mine.strSlotImage = item + "Held";
                    mine.bWholeBody = true;
                    mine.bMirror = side == "R";
                    DataHandler.dictSlotEffects[mine.strName] = mine;
                }
            }
            catch (Exception e) { Plugin.Once("Giving a tool its in-hand picture failed", e); }
        }

        /// <summary>One of the large pictures, made the first time the game asks for it: in the hand, or as a portrait.</summary>
        internal static bool Large(string asked, string item, string stem)
        {
            string res = asked == item + "Held.png" ? stem + "_held.png" : asked == item + "Port.png" ? stem + "_port.png" : null;
            if (res == null || DataHandler.dictImages == null) return false;
            Texture2D had;
            if (DataHandler.dictImages.TryGetValue(asked, out had) && had != null) return true;
            using (Stream s = typeof(Kit).Assembly.GetManifestResourceStream(res))
            {
                if (s == null) return false;
                byte[] data = new byte[s.Length];
                s.Read(data, 0, data.Length);
                Texture2D tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                tex.LoadImage(data);
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.name = asked;
                DataHandler.dictImages[asked] = tex;
            }
            return true;
        }

        /// <summary>The kit's picture, made the first time the game asks for it (which it does on the main thread).</summary>
        internal static void Picture(string asked)
        {
            if (Large(asked, Name, "kit")) return;
            string icon = OrdersButton.Icon + ".png";
            if ((asked != Image && asked != icon) || DataHandler.dictImages == null) return;
            Texture2D had;
            if (DataHandler.dictImages.TryGetValue(asked, out had) && had != null) return;
            using (Stream s = typeof(Kit).Assembly.GetManifestResourceStream(asked == icon ? "order_mark.png" : "kit_item.png"))
            {
                if (s == null) return;
                byte[] data = new byte[s.Length];
                s.Read(data, 0, data.Length);
                Texture2D tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                tex.LoadImage(data);
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.name = asked;
                DataHandler.dictImages[asked] = tex;
            }
        }

        internal static bool Ready()
        {
            if (DataHandler.dictCOs == null || DataHandler.dictItemDefs == null || DataHandler.dictImages == null) return false;
            if (made && DataHandler.dictCOs.ContainsKey(Name) && DataHandler.dictItemDefs.ContainsKey(Name)) return true;

            // Data only here: the game reads its data on a loading thread, and nothing of Unity's
            // (a texture, say) may be made anywhere but the main thread. The picture is made in
            // Picture(), when the game first asks for it.
            Action();
            Tooled = Tooling();
            JobAction();
            Hold(Name);
            foreach (JsonItemDef def in LitJson.JsonMapper.ToObject<JsonItemDef[]>(ItemJson)) DataHandler.dictItemDefs[def.strName] = def;
            foreach (JsonCondOwner co in LitJson.JsonMapper.ToObject<JsonCondOwner[]>(CoJson))
            {
                if (Tooled && co.aStartingConds != null)
                {
                    List<string> conds = new List<string>(co.aStartingConds);
                    conds.Add(Mark + "=1.0x1.0");
                    co.aStartingConds = conds.ToArray();
                }
                DataHandler.dictCOs[co.strName] = co;
            }

            // Stock it where the stations sell tools and supplies.
            int shelves = 0;
            if (DataHandler.dictLoot != null)
                foreach (KeyValuePair<string, Loot> l in DataHandler.dictLoot)
                {
                    if (l.Value == null || !l.Key.StartsWith("ItmSupplyKiosk", StringComparison.Ordinal) || !l.Key.EndsWith("Inv", StringComparison.Ordinal)) continue;
                    string[] has = l.Value.aCOs ?? new string[0];
                    if (Array.Exists(has, x => x != null && x.StartsWith(Name, StringComparison.Ordinal))) continue;
                    string[] more = new string[has.Length + 1];
                    has.CopyTo(more, 0);
                    more[has.Length] = Name + "=1.0x2";
                    l.Value.aCOs = more;
                    shelves++;
                }
            made = true;
            Plugin.Log.LogInfo("Surface printer defined; stocked at " + shelves + " supply kiosks.");
            return true;
        }

        internal static CondOwner Carried(CondOwner crew)
        {
            if (crew == null) return null;
            List<CondOwner> held = crew.GetCOs(true, null);
            if (held == null) return null;
            foreach (CondOwner co in held)
                if (co != null && co.strCODef == Name && (Plugin.Uses.Value <= 0 || Left(co) > 0)) return co;
            return null;
        }

        private const string Store = "TtKit";

        /// <summary>
        /// How many tiles of solution a printer has left. It is kept as a count on the printer itself and written into
        /// its description, so the tooltip says "tiles left". The printer's condition is left alone: using it up is not
        /// wear. A printer from before this was counted is worked out once from the wear it was given then, which is undone.
        /// </summary>
        internal static int Left(CondOwner kit)
        {
            int uses = Plugin.Uses.Value;
            if (kit == null || uses <= 0) return 0;
            if (kit.mapGUIPropMaps == null) kit.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            Dictionary<string, string> map;
            int left;
            string has;
            if (kit.mapGUIPropMaps.TryGetValue(Store, out map) && map != null && map.TryGetValue("left", out has) && int.TryParse(has, out left)) return Mathf.Max(0, left);
            double worn = kit.GetCondAmount("StatDamage");
            left = Mathf.Clamp(Mathf.CeilToInt((float)((Life - worn) / (Life / uses))), 0, uses);
            if (worn > 0.0 && left > 0) kit.AddCondAmount("StatDamage", -worn);
            Keep(kit, left);
            return left;
        }

        private static void Keep(CondOwner kit, int left)
        {
            if (kit.mapGUIPropMaps == null) kit.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            kit.mapGUIPropMaps[Store] = new Dictionary<string, string> { { "left", left.ToString() } };
            JsonCondOwner def;
            string about = DataHandler.dictCOs != null && DataHandler.dictCOs.TryGetValue(Name, out def) && def != null ? def.strDesc : kit.strDesc;
            kit.strDesc = about + "\n\nSolution left: " + left + " of " + Plugin.Uses.Value + " tiles.";
        }

        /// <summary>Uses up one tile's worth. True if that was the last of it; the caller then bins the printer.</summary>
        internal static bool Spend(CondOwner kit)
        {
            int uses = Plugin.Uses.Value;
            if (kit == null || uses <= 0) return false;
            int left = Left(kit) - 1;
            Keep(kit, Mathf.Max(0, left));
            return left <= 0;
        }

        /// <summary>An empty printer is rubbish: it cannot be refilled. It is swapped for a piece of the game's own trash, in the hands of whoever was using it.</summary>
        internal static void Bin(CondOwner holder, CondOwner kit)
        {
            if (kit == null) return;
            try
            {
                kit.RemoveFromCurrentHome();
                kit.Destroy();
                CondOwner trash = DataHandler.GetCondOwner("ItmScrapTrash");
                if (trash == null || holder == null) return;
                CondOwner over = holder.AddCO(trash, false, true, false);
                if (over != null) holder.DropCO(over, false);
            }
            catch (Exception e) { Plugin.Once("Binning a spent printer failed", e); }
        }

        /// <summary>The testing aid: one kit at the selected crew member's feet.</summary>
        internal static void Gift()
        {
            if (!Plugin.GiveKit.Value || CrewSim.objInstance == null) return;
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew == null || crew.ship == null || !Ready()) return;
            Plugin.GiveKit.Value = false;
            CondOwner kit = DataHandler.GetCondOwner(Name);
            if (kit == null) { Plugin.Log.LogWarning("Could not make a surface printer."); return; }
            CondOwner left = crew.AddCO(kit, false, true, false);
            if (left != null) crew.DropCO(left, false);
            crew.LogMessage(crew.strName + " has been handed a T-Inker surface printer.", "Neutral", crew.strID);
        }
    }

    /// <summary>
    /// The Tailor half: the Gott portable stitcher (on the Gott power tool battery), the ship's patch it sews onto shirts and coveralls, mending, and a quicker hand
    /// with any job that uses cloth. Patches are kept on the garment, in its saved properties,
    /// as they were when sewn: change a ship's patch and old ones stay as they are.
    /// </summary>
    internal static class Sew
    {
        internal const string Stem = "ItmTtStitcher";
        internal const string SewOn = "ACTTtSew", Unpick = "ACTTtUnpick", Mend = "ACTTtMend";
        internal const string PatchKey = "TtPatch", CrewKey = "TtCrewPatch";
        internal const string BaseCloth = "cloth";                      // no backing of its own: a dark tone of the garment
        internal static readonly string BaseDefault = Art.Hex(Art.Colours[6]);      // black: it stands out on any garment
        private const double Stitch = 0.0576 / 40.0;        // one job's charge: forty to a Gott battery

        // brand, the game's own brand marker, what battery fits, picture, name, battery in words, battery to hand out for testing
        private static readonly string[][] Brands =
        {
            // Gott makes the game's small cordless tools (drill, grinder, soldering iron), all on one battery. The stitcher is a fourth.
            new[] { "Gott", "IsGott", "TIsFitContainerDrill01Battery", "stitcher_gott.png", "Gott Portable Stitcher", "a Gott power tool battery", "ItmBatteryDrill01" }
        };

        private const string CoJson = @"[{
  ""strName"": ""@NAME@"", ""strNameShort"": ""Stitcher"", ""strNameFriendly"": ""@TITLE@"",
  ""strDesc"": ""A hand-held powered stitcher. Sews patches onto clothing, mends torn fabric and bags, and makes shorter work of any job that involves cloth. Rated for emergency medical use. Takes @CELL@."",
  ""strItemDef"": ""@NAME@"", ""strType"": ""Item"", ""strLoot"": null,
  ""aInteractions"": [""Inventory"", ""DropItem"", ""PickupItem""],
  ""aStartingConds"": [@BRAND@""IsHandheld=1.0x1.0"", ""IsRigid=1.0x1.0"", ""IsSolid=1.0x1.0"", ""IsPocketable=1.0x1.0"", ""IsClippable=1.0x1.0"", ""IsSharpPoint=1.0x1.0"",
    ""StatMass=1.0x1.2"", ""StatBasePrice=1.0x160.0"", ""StatDamageMax=1.0x6"", ""IsPowerObservable=1.0x1"", ""IsMechanical=1.0x1"", ""IsCategoryTools=1.0x1""],
  ""mapCondTolerance"": [], ""mapPoints"": [],
  ""strContainerCT"": ""@FITS@"", ""nContainerHeight"": 1, ""nContainerWidth"": 1,
  ""mapChargeProfiles"": [""Melee"", ""MeleeAttackDefault""],
  ""aUpdateCommands"": [""Destructable,StatDamage,ACTDefaultDestroy,StatDamageMax,1.0""],
  ""mapGUIPropMaps"": null, ""strPortraitImg"": ""@NAME@Port"",
  ""mapSlotEffects"": [""heldL"", ""Held@NAME@L"", ""heldR"", ""Held@NAME@R""], ""jsonPI"": null
}]";
        private const string ItemJson = @"[{
  ""strName"": ""@NAME@"", ""strImg"": ""@NAME@"", ""strImgNorm"": ""blank"", ""strImgDamaged"": """",
  ""strDmgColor"": ""DamageTintTransparent"", ""nDmgMode"": 0, ""bLerp"": false, ""bSinew"": true, ""fZScale"": 0.02, ""nCols"": 1,
  ""aSocketAdds"": [""TILItemAdds""],
  ""aSocketForbids"": [""Blank"", ""Blank"", ""Blank"", ""Blank"", ""TILItemForbids"", ""Blank"", ""Blank"", ""Blank"", ""Blank""],
  ""aSocketReqs"": [""Blank"", ""Blank"", ""Blank"", ""Blank"", ""Blank"", ""Blank"", ""Blank"", ""Blank"", ""Blank""]
}]";

        private static bool made;
        private static float offered = -10f;
        private static readonly HashSet<string> ClothJobs = new HashSet<string>();
        private static readonly Dictionary<string, Texture2D> Pictures = new Dictionary<string, Texture2D>();

        private static string NameOf(string[] brand) { return Stem + brand[0] + "01"; }

        /// <summary>Data only (this can run on the game's loading thread): the three stitchers, their menu actions, a place on kiosk shelves, and which jobs use cloth.</summary>
        internal static bool Ready()
        {
            if (DataHandler.dictCOs == null || DataHandler.dictItemDefs == null || DataHandler.dictInteractions == null) return false;
            if (made && DataHandler.dictCOs.ContainsKey(NameOf(Brands[0])) && DataHandler.dictInteractions.ContainsKey(SewOn)) return true;

            foreach (string[] b in Brands)
            {
                string name = NameOf(b);
                // Only claim a brand marker the game really has.
                string marker = DataHandler.dictConds != null && DataHandler.dictConds.ContainsKey(b[1]) ? "\"" + b[1] + "=1.0x1\", " : "";
                string co = CoJson.Replace("@NAME@", name).Replace("@TITLE@", b[4]).Replace("@CELL@", b[5]).Replace("@FITS@", b[2]).Replace("@BRAND@", marker);
                Kit.Hold(name);
                foreach (JsonItemDef def in LitJson.JsonMapper.ToObject<JsonItemDef[]>(ItemJson.Replace("@NAME@", name))) DataHandler.dictItemDefs[def.strName] = def;
                foreach (JsonCondOwner one in LitJson.JsonMapper.ToObject<JsonCondOwner[]>(co)) DataHandler.dictCOs[one.strName] = one;
            }

            JsonInteraction order;
            if (!DataHandler.dictInteractions.TryGetValue("ACTCancelTaskThem", out order) || order == null) return false;
            Add(order, SewOn, "Sew On Ship's Patch", "[us] [stitches] a patch onto [them].", "Sews your ship's patch onto this garment. Needs a portable stitcher with a charged battery, and a patch set for the ship you are aboard, in the marking window.");
            Add(order, Unpick, "Unpick Patch", "[us] [unpicks] the patch from [them].", "Takes the patch off this garment. Needs a portable stitcher.");
            Add(order, Mend, "Mend", "[us] [mends] [them].", "Stitches up the wear and tear. Needs a portable stitcher with a charged battery.");

            if (DataHandler.dictLoot != null)
                foreach (KeyValuePair<string, Loot> l in DataHandler.dictLoot)
                {
                    if (l.Value == null || !l.Key.StartsWith("ItmSupplyKiosk", StringComparison.Ordinal) || !l.Key.EndsWith("Inv", StringComparison.Ordinal)) continue;
                    string[] has = l.Value.aCOs ?? new string[0];
                    if (Array.Exists(has, x => x != null && x.StartsWith(Stem, StringComparison.Ordinal))) continue;
                    string[] more = new string[has.Length + Brands.Length];
                    has.CopyTo(more, 0);
                    for (int i = 0; i < Brands.Length; i++) more[has.Length + i] = NameOf(Brands[i]) + "=1.0x1";
                    l.Value.aCOs = more;
                }

            // Jobs that take cloth: the game makes two actions for each, the order and the work itself.
            ClothJobs.Clear();
            if (DataHandler.dictInstallables != null)
                foreach (JsonInstallable ji in DataHandler.dictInstallables.Values)
                {
                    if (ji == null || ji.aInputs == null || ji.strName == null) continue;
                    if (!Array.Exists(ji.aInputs, x => x != null && x.IndexOf("Cloth", StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                    ClothJobs.Add("ACT" + ji.strName);
                    ClothJobs.Add("ACT" + ji.strName + "Allow");
                }
            made = true;
            Plugin.Log.LogInfo("Portable stitcher defined; " + ClothJobs.Count / 2 + " cloth jobs it speeds up.");
            return true;
        }

        private static void Add(JsonInteraction order, string name, string title, string desc, string tip)
        {
            JsonInteraction mine = order.Clone();
            mine.strName = name;
            mine.strTitle = title;
            mine.strDesc = desc;
            mine.strTooltip = tip;
            mine.strActionGroup = "Work";
            mine.CTTestUs = "TIsHumanAwake";
            mine.CTTestThem = null;
            mine.bHumanOnly = true;
            mine.aInverse = new string[0];
            DataHandler.dictInteractions[name] = mine;
            try
            {
                MethodInfo prepare = AccessTools.Method(typeof(DataHandler), "PrepareInflectedString", new[] { typeof(object), typeof(string) });
                if (prepare == null) return;
                prepare.Invoke(null, new object[] { mine, mine.strDesc });
                prepare.Invoke(null, new object[] { mine, mine.strTooltip });
            }
            catch (Exception e) { Plugin.Once("Preparing a stitcher action's text failed", e); }
        }

        /// <summary>A stitcher's picture, made the first time the game asks for it (on the main thread).</summary>
        internal static void Picture(string asked)
        {
            if (asked == null || DataHandler.dictImages == null || !asked.StartsWith(Stem, StringComparison.Ordinal)) return;
            foreach (string[] b in Brands) if (Kit.Large(asked, NameOf(b), b[3].Replace(".png", ""))) return;
            Texture2D had;
            if (DataHandler.dictImages.TryGetValue(asked, out had) && had != null) return;
            foreach (string[] b in Brands)
            {
                if (asked != NameOf(b) + ".png") continue;
                using (Stream s = typeof(Sew).Assembly.GetManifestResourceStream(b[3]))
                {
                    if (s == null) return;
                    byte[] data = new byte[s.Length];
                    s.Read(data, 0, data.Length);
                    Texture2D tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                    tex.LoadImage(data);
                    tex.filterMode = FilterMode.Point;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.name = asked;
                    DataHandler.dictImages[asked] = tex;
                }
            }
        }

        /// <summary>A stitcher this crew member is carrying, and the battery in it if that has charge for a job.</summary>
        internal static CondOwner Carried(CondOwner crew, out CondOwner cell)
        {
            cell = null;
            if (crew == null) return null;
            CondOwner found = null;
            foreach (CondOwner co in crew.GetCOs(true, null))
            {
                if (co == null || co.strCODef == null || !co.strCODef.StartsWith(Stem, StringComparison.Ordinal)) continue;
                if (found == null) found = co;
                foreach (CondOwner inside in co.GetCOs(true, null))
                    if (inside != null && inside.HasCond("IsPowerStorage") && inside.GetCondAmount("StatPower") >= Stitch) { cell = inside; return co; }
            }
            return found;
        }

        internal static bool Garment(CondOwner co)
        {
            if (co == null || co.mapSlotEffects == null) return false;
            foreach (string slot in co.mapSlotEffects.Keys) if (slot != null && slot.StartsWith("shirt", StringComparison.Ordinal)) return true;
            return false;
        }

        private static bool Worn(CondOwner co) { return co != null && co.slotNow != null && co.slotNow.strName != null && co.slotNow.strName.StartsWith("shirt", StringComparison.Ordinal); }

        private static bool Mendable(CondOwner co)
        {
            return co != null && (co.HasCond("IsCategoryTextiles") || co.HasCond("IsBackpack")) && co.GetCondAmount("StatDamage") > 0.01;
        }

        internal static Dictionary<string, string> PatchOn(CondOwner co)
        {
            Dictionary<string, string> p;
            return co != null && co.mapGUIPropMaps != null && co.mapGUIPropMaps.TryGetValue(PatchKey, out p) && p != null && p.ContainsKey("sig") ? p : null;
        }

        /// <summary>The patch on the outermost thing this person is wearing on top, if it has one.</summary>
        internal static Dictionary<string, string> Wearing(CondOwner person)
        {
            if (person == null) return null;
            Dictionary<string, string> best = null;
            int rank = -1;
            foreach (CondOwner co in person.GetCOs(true, null))
            {
                if (!Worn(co)) continue;
                Dictionary<string, string> p = PatchOn(co);
                if (p == null) continue;
                string slot = co.slotNow.strName;
                int r = slot.EndsWith("out", StringComparison.Ordinal) ? 2 : slot.EndsWith("mid", StringComparison.Ordinal) ? 1 : 0;
                if (r > rank) { rank = r; best = p; }
            }
            return best;
        }

        internal static string ShipName(string reg)
        {
            if (reg == null) return "";
            try
            {
                Ship ship = CrewSim.system != null ? CrewSim.system.GetShipByRegID(reg) : null;
                if (ship != null && !string.IsNullOrEmpty(ship.publicName)) return ship.publicName;
            }
            catch (Exception e) { Plugin.Once("Looking up a ship's name failed", e); }
            return reg;
        }

        /// <summary>
        /// The ship a patch is made for: the one this crew member is standing aboard, if the player
        /// owns it. On a station, or aboard someone else's ship, there is none.
        /// </summary>
        internal static string For(CondOwner crew)
        {
            CondOwner me = CrewSim.coPlayer;
            if (me == null || crew == null || crew.ship == null || crew.ship.strRegID == null) return null;
            return me.OwnsShip(crew.ship.strRegID) ? crew.ship.strRegID : null;
        }

        /// <summary>A ship's patch as it stands now. Kept on the player's own character, one entry per ship, so it is saved with the game.</summary>
        internal static Dictionary<string, string> ShipPatch(string reg)
        {
            CondOwner me = CrewSim.coPlayer;
            Dictionary<string, string> p;
            return reg != null && me != null && me.mapGUIPropMaps != null && me.mapGUIPropMaps.TryGetValue(CrewKey + ":" + reg, out p) && p != null && p.ContainsKey("sig") ? p : null;
        }

        /// <summary>Makes this symbol, in this colour, the patch of the ship picked, from now on. Patches already sewn keep what they had.</summary>
        internal static string Choose(Art.Symbol sym, Color colour, string backing = null)
        {
            CondOwner me = CrewSim.coPlayer;
            if (me == null || sym == null) return "Pick a symbol or one of your logos first.";
            string reg = For(CrewSim.GetSelectedCrew());
            if (reg == null) return "You have to be aboard one of your own ships to set its patch.";
            Texture2D src = Art.Coloured(sym, sym.Own ? Color.white : colour, 1f);
            if (src == null) return "That symbol could not be read.";
            // A patch is small: one tile's worth for small art, two tiles square for anything bigger.
            int n = src.width <= 16 && src.height <= 16 ? 16 : 32;
            Texture2D small = new Texture2D(n, n, TextureFormat.ARGB32, false);
            Color[] px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = src.GetPixel(Mathf.Min(src.width - 1, x * src.width / n), Mathf.Min(src.height - 1, y * src.height / n));
            small.SetPixels(px);
            small.Apply(false);
            byte[] png = small.EncodeToPNG();
            UnityEngine.Object.Destroy(small);
            // What makes two patches the same patch. For an emblem that is its design less the
            // registration line, so ships flying the same emblem match whatever their numbers.
            byte[] same = png;
            if (sym.Id.StartsWith("c:", StringComparison.Ordinal))
            {
                string[] part = sym.Id.Split(';');
                if (part.Length >= 6) { part[3] = ""; same = System.Text.Encoding.UTF8.GetBytes(string.Join(";", part)); }
            }
            uint h = 2166136261;
            foreach (byte b in same) h = (h ^ b) * 16777619;
            if (me.mapGUIPropMaps == null) me.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            me.mapGUIPropMaps[CrewKey + ":" + reg] = new Dictionary<string, string>
            {
                { "sig", h.ToString("X8") }, { "name", sym.Name }, { "colour", Art.Hex(colour) }, { "png", Convert.ToBase64String(png) },
                { "ship", reg }, { "shipname", ShipName(reg) }, { "base", backing ?? BaseDefault }
            };
            return "";
        }

        /// <summary>A patch's picture, for the window.</summary>
        internal static Texture2D Show(Dictionary<string, string> patch)
        {
            string sig, png;
            if (patch == null || !patch.TryGetValue("sig", out sig) || !patch.TryGetValue("png", out png)) return null;
            Texture2D tex;
            if (Pictures.TryGetValue(sig, out tex) && tex != null) return tex;
            try
            {
                tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                tex.LoadImage(Convert.FromBase64String(png));
                tex.filterMode = FilterMode.Point;
                Pictures[sig] = tex;
                return tex;
            }
            catch (Exception e) { Plugin.Once("Reading a patch's picture failed", e); return null; }
        }

        /// <summary>Every couple of seconds: put the right stitcher actions on the garments and worn cloth around the selected crew member.</summary>
        internal static void Offer()
        {
            if (Time.unscaledTime - offered < 2f || CrewSim.objInstance == null) return;
            offered = Time.unscaledTime;
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew == null || crew.ship == null || !Ready()) return;
            bool on = Plugin.Enabled.Value, aboard = For(crew) != null;         // a patch is sewn aboard the ship it is for
            foreach (CondOwner co in crew.ship.GetCOs(null, true, false, true)) Offer(co, on, aboard);
            foreach (CondOwner co in crew.GetCOs(true, null)) Offer(co, on, aboard);
        }

        private static void Offer(CondOwner co, bool on, bool aboard)
        {
            if (co == null || co.aInteractions == null) return;
            bool garment = on && Garment(co), patched = garment && PatchOn(co) != null;
            Set(co, SewOn, garment && !patched && aboard);
            Set(co, Unpick, patched);
            Set(co, Mend, on && Mendable(co));
        }

        private static void Set(CondOwner co, string name, bool want)
        {
            bool has = co.aInteractions.Contains(name);
            if (want && !has) co.aInteractions.Add(name);
            else if (!want && has) co.aInteractions.Remove(name);
        }

        private static void Say(CondOwner crew, string text) { if (crew != null) crew.LogMessage(text, "Neutral", crew.strID); }

        /// <summary>One of the stitcher's actions was chosen from a menu. Done on the spot; no job is queued.</summary>
        internal static bool Do(Interaction ia)
        {
            string name = ia.strName;
            if (name != SewOn && name != Unpick && name != Mend) return false;
            CondOwner us = ia.objUs ?? CrewSim.GetSelectedCrew(), them = ia.objThem;
            if (us == null || them == null) return true;
            CondOwner cell, tool = Carried(us, out cell);
            if (tool == null) { Say(us, us.ShortName + " needs a portable stitcher for that."); return true; }
            if (name == Unpick)
            {
                Doll.Unname(them);
                if (them.mapGUIPropMaps != null) them.mapGUIPropMaps.Remove(PatchKey);
                Say(us, us.ShortName + " unpicks the patch from the " + them.ShortName + ".");
                Doll.Redraw(them);
                offered = -10f;
                return true;
            }
            if (cell == null) { Say(us, "The stitcher needs a charged battery."); return true; }
            if (name == SewOn)
            {
                string reg = For(us);
                Dictionary<string, string> patch = ShipPatch(reg);
                if (patch == null) { Say(us, reg == null ? us.ShortName + " has to be aboard one of your own ships to sew its patch." : ShipName(reg) + " has no emblem yet. Save one in the marking window first."); return true; }
                if (!Garment(them)) return true;
                if (them.mapGUIPropMaps == null) them.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
                them.mapGUIPropMaps[PatchKey] = new Dictionary<string, string>(patch);
                Say(us, us.ShortName + " stitches the " + ShipName(reg) + " patch onto the " + them.ShortName + ".");
                Doll.Redraw(them);
            }
            else
            {
                double torn = them.GetCondAmount("StatDamage");
                if (torn <= 0.0) return true;
                them.AddCondAmount("StatDamage", -torn);
                Say(us, us.ShortName + " mends the " + them.ShortName + ".");
            }
            cell.AddCondAmount("StatPower", -Stitch);
            offered = -10f;
            return true;
        }

        /// <summary>
        /// A greeting between two people. Matching patches: the one greeted feels a little more
        /// part of something. One of your crew in a patch that is not the ship's: a little less.
        /// No patch, no effect.
        /// </summary>
        internal static void Greeted(CondOwner us, CondOwner them)
        {
            if (us == null || them == null || us == them || !Plugin.Enabled.Value || !Plugin.PatchMood.Value) return;
            Dictionary<string, string> theirs = Wearing(us);
            if (theirs == null) return;
            Dictionary<string, string> mine = Wearing(them);
            if (mine != null && mine["sig"] == theirs["sig"])
            {
                them.AddCondAmount("StatFamily", -10.0);
                them.AddCondAmount("StatEsteem", -5.0);
                Say(them, them.ShortName + " is glad to see the same patch on " + us.ShortName + ".");
                return;
            }
            // The wrong patch is one that is not this ship's, worn by one of your own crew aboard a ship of yours that has a patch.
            Ship here = them.ship;
            Dictionary<string, string> ships = here != null ? ShipPatch(here.strRegID) : null;
            CondOwner me = CrewSim.coPlayer;
            if (ships == null || ships["sig"] == theirs["sig"] || me == null || me.Company == null || me.Company.mapRoster == null) return;
            if (!OnRoster(me, us) || !OnRoster(me, them)) return;
            them.AddCondAmount("StatEsteem", 8.0);
            Say(them, them.ShortName + " notices " + us.ShortName + " is not wearing this ship's patch.");
        }

        private static bool OnRoster(CondOwner me, CondOwner who) { return who == me || me.Company.mapRoster.ContainsKey(who.strID); }

        /// <summary>True if this piece of work uses cloth and the worker has a stitcher with charge to hand.</summary>
        internal static bool Helps(Interaction ia)
        {
            if (ia == null || ia.strName == null || !ClothJobs.Contains(ia.strName) || !Plugin.Enabled.Value) return false;
            CondOwner cell;
            return Carried(ia.objUs, out cell) != null && cell != null;
        }

        /// <summary>The testing aid: a Gott stitcher and a battery for it at the selected crew member's feet.</summary>
        internal static void Gift()
        {
            if (!Plugin.GiveStitcher.Value || CrewSim.objInstance == null) return;
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew == null || crew.ship == null || !Ready()) return;
            Plugin.GiveStitcher.Value = false;
            foreach (string what in new[] { NameOf(Brands[0]), Brands[0][6] })
            {
                CondOwner co = DataHandler.GetCondOwner(what);
                if (co == null) { Plugin.Log.LogWarning("Could not make " + what + "."); continue; }
                CondOwner left = crew.AddCO(co, false, true, false);
                if (left != null) crew.DropCO(left, false);
            }
            crew.LogMessage(crew.strName + " has been handed a portable stitcher and a battery.", "Neutral", crew.strID);
        }
    }

    /// <summary>Patches and greetings: see Sew.Greeted.</summary>
    /// <summary>
    /// Shows a sewn-on patch on the paper doll, as a child of the garment's own picture.
    ///
    /// Every clothing picture for the doll is drawn on the same 968 by 1200 frame, so the body under it is
    /// known. The patch is treated as lying on a cylinder: an upper arm (measured from the game's base
    /// body) or the chest. On an arm it sits on the outer side, turned fifty-six degrees away from the viewer
    /// and stretched to the sleeve's real edge, so it wraps out of sight there and can never reach the armpit. The garment's picture is
    /// read to choose the spot: wherever, on an arm or the chest, the cloth is most nearly one material.
    ///
    /// The patch is then drawn for that spot as stitching, not as flat colour: matte thread, tinted a
    /// little by the cloth and never much brighter than it; a backing in a dark tone of the garment's own
    /// colour; shaded round the limb; raised stitches lit from the upper left; the garment's own folds
    /// carried through; and a thin shadow where the patch lifts off the cloth.
    /// </summary>
    internal static class Doll
    {
        private const string Child = "TtPatch";
        private struct Spot { public float Cx, Cy, Ax, Ay, R, Th0, S; public bool Ok; public double Cost; }
        private struct Pt { public int X, Y; public float U, V, Th; }
        private class Patch { public Texture2D Tex; public int X0, Y0; }
        private static readonly Dictionary<string, Spot> Spots = new Dictionary<string, Spot>();
        private static readonly Dictionary<string, Patch> Made = new Dictionary<string, Patch>();
        private class Hint { public string Place; public float X = -1f, Y = -1f, Size = -1f; }
        private static Dictionary<string, Hint> hints;

        /// <summary>
        /// A clothing mod can say where its garments take a patch, in tinkertailor/patches.json in its own folder:
        /// { "patches": [ { "image": "paperdoll/bodyMyJacket", "place": "chest", "x": 540, "y": 292, "size": 52 } ] }
        /// "image" is the garment's doll picture as its slot effect names it. "place" is "chest" (x and y are the
        /// patch's centre, in that picture's own pixels), "arm-left" or "arm-right" as seen in the picture (y, optional,
        /// is how far down the arm), "auto", or "none". A mod loaded later wins.
        /// </summary>
        private static Dictionary<string, Hint> Hints()
        {
            if (hints != null) return hints;
            hints = new Dictionary<string, Hint>(StringComparer.OrdinalIgnoreCase);
            if (DataHandler.aModPaths == null) return hints;
            for (int m = DataHandler.aModPaths.Count - 1; m >= 0; m--)     // the game puts later mods first; read them last so they win
            {
                string file = DataHandler.aModPaths[m] + "tinkertailor/patches.json";
                try
                {
                    if (!System.IO.File.Exists(file)) continue;
                    LitJson.JsonData root = LitJson.JsonMapper.ToObject(System.IO.File.ReadAllText(file));
                    LitJson.JsonData list = Has(root, "patches") ? root["patches"] : null;
                    if (list == null || !list.IsArray) { Plugin.Log.LogWarning(file + ": expected { \"patches\": [ ... ] }"); continue; }
                    int read = 0;
                    for (int i = 0; i < list.Count; i++)
                    {
                        LitJson.JsonData e = list[i];
                        if (e == null || !e.IsObject || !Has(e, "image") || !e["image"].IsString) continue;
                        Hint hint = new Hint { Place = Has(e, "place") && e["place"].IsString ? ((string)e["place"]).Trim().ToLowerInvariant() : "auto" };
                        if (Has(e, "x")) hint.X = Num(e["x"]);
                        if (Has(e, "y")) hint.Y = Num(e["y"]);
                        if (Has(e, "size")) hint.Size = Num(e["size"]);
                        hints[Name((string)e["image"])] = hint;
                        read++;
                    }
                    Plugin.Log.LogInfo("Patch placement for " + read + " garment picture(s) read from " + file);
                }
                catch (Exception ex) { Plugin.Log.LogWarning("Could not read " + file + ": " + ex.Message); }
            }
            return hints;
        }

        private static bool Has(LitJson.JsonData obj, string key) { return obj != null && obj.IsObject && ((System.Collections.IDictionary)obj).Contains(key); }

        private static float Num(LitJson.JsonData v)
        {
            if (v == null) return -1f;
            if (v.IsInt) return (int)v;
            if (v.IsLong) return (long)v;
            if (v.IsDouble) return (float)(double)v;
            return -1f;
        }

        /// <summary>A picture's name without its folder slashes turned about or its ending.</summary>
        /// <summary>The game's own garments that want a smaller chest patch than the search would give them: the largest size they take, or 0.</summary>
        private static float Smaller(string garment)
        {
            // The duster: a full-size patch runs onto the parting of the coat.
            return garment != null && garment.EndsWith("bodyOutfitSuit01", StringComparison.OrdinalIgnoreCase) ? 52f : 0f;
        }

        private static string Name(string image)
        {
            string n = (image ?? "").Trim().Replace('\\', '/');
            return n.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? n.Substring(0, n.Length - 4) : n;
        }
        // Chest: left, top, right, bottom of the patch's centre on the 968 by 1200 frame, and how much we would rather not.
        private static readonly int[][] Zones = { new[] { 500, 250, 600, 340, 5 }, new[] { 368, 250, 468, 340, 6 } };
        private static readonly int[][] Sizes = { new[] { 68, 0 }, new[] { 60, 3 }, new[] { 52, 7 } };      // a size up from the first set, which read as small beside a shoulder patch
        // The upper arm, from the base body: outer edge x = 636 + 0.27 (y - 275), inner edge x = 592 + 0.47 (y - 350)
        // on the right of the picture, mirrored about x = 485 on the left. It runs down and outward at about twenty degrees.
        private const float AxisX = 0.347f, AxisY = 0.938f, Outward = 0.977f, Light = -0.436f, Chest = 125f;

        internal static void Redraw(CondOwner garment)
        {
            try { if (CrewSim.inventoryGUI != null && CrewSim.inventoryGUI.PaperDollManager != null) CrewSim.inventoryGUI.PaperDollManager.UpdatePaperDollImage(garment); }
            catch (Exception e) { Plugin.Once("Redrawing the paper doll failed", e); }
        }

        /// <summary>Version 0.9.0 wrote the patch into the garment's name. Put the old name back wherever that was done.</summary>
        internal static void Unname(CondOwner garment)
        {
            Dictionary<string, string> patch = Sew.PatchOn(garment);
            string was;
            if (patch == null || !patch.TryGetValue("was", out was)) return;
            garment.strNameFriendly = was.Length > 0 ? was : null;
            patch.Remove("was");
        }

        internal static void Dress(GUIPaperDollManager doll, CondOwner garment)
        {
            Unname(garment);
            GameObject go;
            if (doll == null || garment == null || garment.strID == null || !doll.mapCOIDsToGO.TryGetValue(garment.strID, out go) || go == null) return;
            Transform old = go.transform.Find(Child);
            if (old != null) UnityEngine.Object.Destroy(old.gameObject);
            Dictionary<string, string> patch = Sew.PatchOn(garment);
            if (patch == null) return;
            RawImage cloth = go.GetComponent<RawImage>();
            Texture2D emblem = Sew.Show(patch), under = cloth != null ? cloth.texture as Texture2D : null;
            if (under == null || emblem == null) return;
            int w = under.width, h = under.height;
            float shape = (float)w / h;
            if (shape < 0.75f || shape > 0.87f || w < 200) return;     // not a full-figure picture, so nothing is where we think
            bool mirrored = go.transform.localScale.x < 0f;
            string sig, backing;
            patch.TryGetValue("sig", out sig);
            if (!patch.TryGetValue("base", out backing) || string.IsNullOrEmpty(backing)) backing = Sew.BaseDefault;      // patches from before the base could be chosen
            string place = under.name + "|" + w, key = place + "|" + sig + "|" + mirrored + "|" + backing;
            Patch made;
            if (!Made.TryGetValue(key, out made))
            {
                Color32[] px;
                try { px = under.GetPixels32(); } catch (Exception) { px = null; }
                if (px != null && px.Length != w * h) px = null;
                Spot spot;
                if (!Spots.TryGetValue(place, out spot))
                {
                    Hint hint;
                    Hints().TryGetValue(Name(under.name), out hint);
                    float f = w / 968f;
                    if (hint != null && hint.Place == "none") { Made[key] = null; return; }
                    if (hint != null && hint.Place == "chest" && hint.X >= 0f && hint.Y >= 0f)
                        spot = new Spot { Cx = 485f * f, Cy = hint.Y, Ax = 0f, Ay = 1f, R = Chest * f, Th0 = Mathf.Asin(Mathf.Clamp((hint.X - 485f * f) / (Chest * f), -0.85f, 0.85f)), S = hint.Size > 0f ? hint.Size : 52f * f, Ok = true };
                    else if (hint != null && (hint.Place == "arm-left" || hint.Place == "arm-right"))
                        spot = FindArm(px, w, h, hint.Place == "arm-left" ? -1 : 1, hint.Y);
                    if (!spot.Ok)
                    {
                        float cap = hint != null && hint.Place == "auto" && hint.Size > 0f ? hint.Size : Smaller(Name(under.name));
                        spot = FindChest(px, w, h, cap);
                        Spot arm = FindArm(px, w, h, 0, -1f);
                        if (arm.Ok && (!spot.Ok || arm.Cost + 2.0 <= spot.Cost)) spot = arm;      // the chest, unless the arm is clearly the better cloth
                    }
                    if (!spot.Ok)
                    {
                        float k = w / 968f;                               // nothing better known: the chest, on the wearer's left
                        spot = new Spot { Cx = 485f * k, Cy = 292f * k, Ax = 0f, Ay = 1f, R = Chest * k, Th0 = Mathf.Asin(63f / Chest), S = 52f * k, Ok = true };
                    }
                    Spots[place] = spot;
                }
                made = Make(px, w, h, spot, emblem, mirrored, backing);
                Made[key] = made;
            }
            if (made == null || made.Tex == null) return;
            GameObject badge = new GameObject(Child, typeof(RectTransform), typeof(RawImage));
            badge.transform.SetParent(go.transform, false);
            RawImage img = badge.GetComponent<RawImage>();
            img.texture = made.Tex;
            img.raycastTarget = false;
            RectTransform rt = badge.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2((float)made.X0 / w, 1f - (float)(made.Y0 + made.Tex.height) / h);
            rt.anchorMax = new Vector2((float)(made.X0 + made.Tex.width) / w, 1f - (float)made.Y0 / h);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static bool Solid(Color32[] px, int w, int h, int x, int y) { return x >= 0 && y >= 0 && x < w && y < h && (px == null || px[(h - 1 - y) * w + x].a > 250); }

        /// <summary>The picture's pixels covered by a patch of flat size S on the spot's cylinder, each with its place on the patch (0 to 1 across and down) and its angle round the cylinder.</summary>
        private static List<Pt> Foot(Spot sp, Color32[] cloth, int w, int h)
        {
            float px = sp.Ay, py = -sp.Ax, u0 = sp.R * Mathf.Sin(sp.Th0), X = sp.Cx + px * u0, Y = sp.Cy + py * u0;
            int half = (int)(sp.S * 0.75f + sp.R * 0.4f) + 2, ix = Mathf.RoundToInt(X), iy = Mathf.RoundToInt(Y), out_ = sp.Th0 > 0f ? 1 : -1;
            bool arm = cloth != null && sp.Ax != 0f;
            Dictionary<int, float> edges = new Dictionary<int, float>();
            List<Pt> pts = new List<Pt>();
            for (int oy = -half; oy <= half; oy++)
                for (int ox = -half; ox <= half; ox++)
                {
                    float dx = ix + ox - sp.Cx, dy = iy + oy - sp.Cy, v = dx * sp.Ax + dy * sp.Ay, u = dx * px + dy * py;
                    if (Mathf.Abs(v) >= sp.S / 2f) continue;
                    if (arm && u * out_ > 0f)
                    {
                        // The sleeve's real edge is where the arm turns out of sight, so the patch is stretched to reach it and no cloth shows beyond.
                        int row = Mathf.RoundToInt(v);
                        float edge;
                        if (!edges.TryGetValue(row, out edge))
                        {
                            edge = sp.R * 0.5f;
                            while (edge < sp.R * 1.7f && Solid(cloth, w, h, Mathf.RoundToInt(sp.Cx + sp.Ax * row + px * out_ * (edge + 1f)), Mathf.RoundToInt(sp.Cy + sp.Ay * row + py * out_ * (edge + 1f)))) edge += 1f;
                            edge = Mathf.Max(edge, sp.R * 0.6f);
                            edges[row] = edge;
                        }
                        u = u * sp.R / edge;
                    }
                    if (Mathf.Abs(u) >= sp.R * 0.999f) continue;
                    float th = Mathf.Asin(u / sp.R), flat = sp.R * (th - sp.Th0);
                    if (Mathf.Abs(flat) >= sp.S / 2f) continue;
                    pts.Add(new Pt { X = ix + ox, Y = iy + oy, U = flat / sp.S + 0.5f, V = v / sp.S + 0.5f, Th = th });
                }
            return pts;
        }

        /// <summary>The best place on the chest: fully on the cloth, and on as nearly one colour as can be found.</summary>
        private static Spot FindChest(Color32[] px, int w, int h, float largest = 0f)
        {
            Spot none = new Spot();
            float k = w / 968f;
            if (px == null) return none;
            int rx0 = (int)(320 * k), ry0 = (int)(205 * k), rw = (int)(330 * k), rh = (int)(180 * k);
            if (rx0 + rw > w || ry0 + rh > h) return none;
            long[,] solid = new long[rh + 1, rw + 1];
            long[][,] sum = { new long[rh + 1, rw + 1], new long[rh + 1, rw + 1], new long[rh + 1, rw + 1] }, sq = { new long[rh + 1, rw + 1], new long[rh + 1, rw + 1], new long[rh + 1, rw + 1] };
            int[] val = new int[3];
            for (int y = 0; y < rh; y++)
            {
                int row = (h - 1 - (ry0 + y)) * w + rx0;
                for (int x = 0; x < rw; x++)
                {
                    Color32 c = px[row + x];
                    val[0] = c.r; val[1] = c.g; val[2] = c.b;
                    solid[y + 1, x + 1] = (c.a > 250 ? 1 : 0) + solid[y, x + 1] + solid[y + 1, x] - solid[y, x];
                    for (int i = 0; i < 3; i++)
                    {
                        sum[i][y + 1, x + 1] = val[i] + sum[i][y, x + 1] + sum[i][y + 1, x] - sum[i][y, x];
                        sq[i][y + 1, x + 1] = val[i] * val[i] + sq[i][y, x + 1] + sq[i][y + 1, x] - sq[i][y, x];
                    }
                }
            }
            double best = double.MaxValue;
            Spot found = none;
            int step = Math.Max(1, (int)(3 * k));
            foreach (int[] zone in Zones)
                foreach (int[] sz in Sizes)
                {
                    if (largest > 0f && sz[0] > largest && sz[0] > Sizes[Sizes.Length - 1][0]) continue;      // this garment takes a smaller patch
                    int size = (int)(sz[0] * k), m = size / 2 + Math.Max(1, (int)(3 * k));
                    for (int cy = (int)(zone[1] * k); cy <= (int)(zone[3] * k); cy += step)
                        for (int cx = (int)(zone[0] * k); cx <= (int)(zone[2] * k); cx += step)
                        {
                            int ax = cx - m - rx0, ay = cy - m - ry0, bx = cx + m - rx0, by = cy + m - ry0;
                            if (ax < 0 || ay < 0 || bx > rw || by > rh) continue;
                            // On the chest means on the chest: not out onto the arm or up into the armpit. The arm begins
                            // at its inner edge, which is known from the base body.
                            float inner = (592f + 0.47f * (cy / k - 350f)) * k;
                            if (cx > 485f * k ? cx + size / 2 > inner - 6f * k : cx - size / 2 < 970f * k - inner + 6f * k) continue;
                            long n = (long)(bx - ax) * (by - ay);
                            if (solid[by, bx] - solid[ay, bx] - solid[by, ax] + solid[ay, ax] < n) continue;
                            double var = 0;
                            for (int i = 0; i < 3; i++)
                            {
                                double mean = (double)(sum[i][by, bx] - sum[i][ay, bx] - sum[i][by, ax] + sum[i][ay, ax]) / n;
                                var += (double)(sq[i][by, bx] - sq[i][ay, bx] - sq[i][by, ax] + sq[i][ay, ax]) / n - mean * mean;
                            }
                            double cost = Math.Sqrt(Math.Max(var, 0)) + zone[4] + sz[1];
                            if (cost >= best) continue;
                            best = cost;
                            float r = Chest * k;
                            found = new Spot { Cx = 485f * k, Cy = cy, Ax = 0f, Ay = 1f, R = r, Th0 = Mathf.Asin(Mathf.Clamp((cx - 485f * k) / r, -0.85f, 0.85f)), S = size, Ok = true, Cost = cost };
                        }
                }
            return found;
        }

        /// <summary>
        /// The best place on an upper arm, if the garment has sleeves there. Worked in the game's 968 by 1200 frame and
        /// scaled to the picture, so clothing drawn at another size is treated the same. only: -1 or 1 for one arm, 0 for
        /// either. atY: a row of the picture to use, or below zero to choose.
        /// </summary>
        private static Spot FindArm(Color32[] px, int w, int h, int only, float atY)
        {
            Spot none = new Spot();
            if (px == null) return none;
            float k = w / 968f;
            double best = double.MaxValue;
            Spot found = none;
            int from = 268, to = 325;      // the shoulder and upper sleeve only: nobody sews a patch at the elbow
            if (atY >= 0f) { from = Mathf.Clamp(Mathf.RoundToInt(atY / k), 250, 420); to = from + 1; }
            for (int sign = -1; sign <= 1; sign += 2)
                for (int cy = from; cy < to; cy += 3)
                {
                    if (only != 0 && sign != only) continue;
                    float ob = 636f + 0.27f * (cy - 275), ib = 592f + 0.47f * (cy - 350);
                    int row = Mathf.RoundToInt(cy * k);
                    if (!Solid(px, w, h, Mathf.RoundToInt(Side(ob - 4f, sign) * k), row)) continue;
                    float x = ob;
                    while (x - ob < 40f && Solid(px, w, h, Mathf.RoundToInt(Side(x + 1f, sign) * k), row)) x += 1f;      // a thick sleeve stands out further than the bare arm
                    float bulk = x - ob, r = ((ob - ib) / 2f + bulk / 2f) * 0.94f, size = Mathf.Min(64f, 1.6f * r);
                    if (size < 36f) continue;
                    Spot sp = new Spot { Cx = Side((ob + ib) / 2f + bulk / 2f, sign) * k, Cy = cy * k, Ax = AxisX * sign, Ay = AxisY, R = r * k, Th0 = Outward * sign, S = size * k, Ok = true };
                    List<Pt> pts = Foot(sp, px, w, h);
                    double[] sum = new double[3], sq = new double[3];
                    int n = 0;
                    foreach (Pt p in pts)
                    {
                        if (!Solid(px, w, h, p.X, p.Y)) continue;
                        Color32 c = px[(h - 1 - p.Y) * w + p.X];
                        sum[0] += c.r; sum[1] += c.g; sum[2] += c.b; sq[0] += c.r * c.r; sq[1] += c.g * c.g; sq[2] += c.b * c.b;
                        n++;
                    }
                    if (n < 200f * k * k || n < 0.85f * pts.Count) continue;      // too much of it would hang off the sleeve
                    double var = 0;
                    for (int i = 0; i < 3; i++) var += sq[i] / n - (sum[i] / n) * (sum[i] / n);
                    sp.Cost = Math.Sqrt(Math.Max(var, 0)) + (sign < 0 ? 0 : 2) + (64f - size) * 0.25f;   // the arm on the left of the picture faces the light
                    if (sp.Cost < best) { best = sp.Cost; found = sp; }
                }
            return found;
        }

        private static float Side(float x, int sign) { return sign > 0 ? x : 970f - x; }

        /// <summary>The patch as it looks sewn onto this garment at this spot.</summary>
        private static Patch Make(Color32[] cloth, int w, int h, Spot spot, Texture2D emblem, bool mirrored, string backing)
        {
            Color32[] art;
            try { art = emblem.GetPixels32(); } catch (Exception) { return null; }
            int ew = emblem.width, eh = emblem.height;
            if (spot.S < 8f || art.Length != ew * eh) return null;
            // What lies inside the emblem's outline but is empty is the patch's backing. Flood from the edges to find the outside.
            bool[] outside = new bool[ew * eh];
            Stack<int> todo = new Stack<int>();
            for (int x = 0; x < ew; x++) { todo.Push(x); todo.Push((eh - 1) * ew + x); }
            for (int y = 0; y < eh; y++) { todo.Push(y * ew); todo.Push(y * ew + ew - 1); }
            while (todo.Count > 0)
            {
                int i = todo.Pop();
                if (outside[i] || art[i].a > 127) continue;
                outside[i] = true;
                int x = i % ew, y = i / ew;
                if (x > 0) todo.Push(i - 1);
                if (x < ew - 1) todo.Push(i + 1);
                if (y > 0) todo.Push(i - ew);
                if (y < eh - 1) todo.Push(i + ew);
            }
            List<Pt> pts = Foot(spot, cloth, w, h);
            pts.RemoveAll(p => !Solid(cloth, w, h, p.X, p.Y));
            if (pts.Count == 0) return null;
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            float mr = 0f, mg = 0f, mb = 0f;
            foreach (Pt p in pts)
            {
                minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y); maxX = Math.Max(maxX, p.X); maxY = Math.Max(maxY, p.Y);
                Color32 c = cloth != null ? cloth[(h - 1 - p.Y) * w + p.X] : new Color32(120, 120, 120, 255);
                mr += c.r; mg += c.g; mb += c.b;
            }
            mr /= pts.Count; mg /= pts.Count; mb /= pts.Count;
            float mean = Mathf.Max(1f, 0.299f * mr + 0.587f * mg + 0.114f * mb), grey = (mr + mg + mb) / 3f, top = Mathf.Max(mean * 1.7f, 170f);
            // The backing: a piece of cloth in the colour chosen for the emblem, dyed and not bright; or, where the emblem
            // asks for none of its own, a dark tone of the garment's colour, as if stitched straight onto it.
            float br = (grey + (mr - grey) * 0.8f) * 0.42f + 6f, bg = (grey + (mg - grey) * 0.8f) * 0.42f + 7f, bb = (grey + (mb - grey) * 0.8f) * 0.42f + 9f;
            if (backing != Sew.BaseCloth)
            {
                Color own = Art.FromHex(backing);
                float o1 = own.r * 255f, o2 = own.g * 255f, o3 = own.b * 255f, og = (o1 + o2 + o3) / 3f;
                br = (og + (o1 - og) * 0.85f) * 0.60f + mr * 0.05f; bg = (og + (o2 - og) * 0.85f) * 0.60f + mg * 0.05f; bb = (og + (o3 - og) * 0.85f) * 0.60f + mb * 0.05f;
            }
            int tw = maxX - minX + 3, th = maxY - minY + 3;                    // a pixel of margin on the right and below, for the shadow
            bool[] on = new bool[tw * th];
            Color32[] outPx = new Color32[tw * th];
            float step = 1f / Mathf.Max(ew, eh);
            foreach (Pt p in pts)
            {
                float u = mirrored ? 1f - p.U : p.U, ar = 0f, ag = 0f, ab = 0f, height = 0f;
                int n = 0;
                for (int i = 0; i < 4; i++)                                        // four samples, since the emblem is turned and squeezed
                {
                    float r, g, b;
                    float hh = Sample(art, outside, ew, eh, u + ((i & 1) == 0 ? -0.25f : 0.25f) / spot.S, p.V + (i < 2 ? -0.25f : 0.25f) / spot.S, br, bg, bb, out r, out g, out b);
                    if (hh < 0f) continue;
                    ar += r; ag += g; ab += b; height += hh;
                    n++;
                }
                if (n < 2) continue;
                ar /= n; ag /= n; ab /= n; height /= n;
                if (height >= 0.5f)
                {
                    // Thread: its own colour, matte, a touch of the cloth in it, and not a great deal brighter than the cloth.
                    float tg = (ar + ag + ab) / 3f;
                    ar = (tg + (ar - tg) * 0.92f) * 0.80f * 0.94f + mr * 0.06f; ag = (tg + (ag - tg) * 0.92f) * 0.80f * 0.94f + mg * 0.06f; ab = (tg + (ab - tg) * 0.92f) * 0.80f * 0.94f + mb * 0.06f;
                    float most = Mathf.Max(ar, Mathf.Max(ag, ab));
                    if (most > top) { float f = top / most; ar *= f; ag *= f; ab *= f; }
                }
                float x1, x2, x3, side = mirrored ? -step : step;
                float up = Mathf.Max(0f, Sample(art, outside, ew, eh, u - side, p.V - step, br, bg, bb, out x1, out x2, out x3));
                float down = Mathf.Max(0f, Sample(art, outside, ew, eh, u + side, p.V + step, br, bg, bb, out x1, out x2, out x3));
                float bevel = 0.16f * (height - up) - 0.16f * (height - down);     // raised stitching: lit from the upper left, shaded lower right
                float round = 0.66f + 0.34f * Mathf.Cos(p.Th - Light);              // shaded round the limb
                float fall = 1.07f - 0.14f * p.V;                                   // a little lighter at the top
                Color32 c = cloth != null ? cloth[(h - 1 - p.Y) * w + p.X] : new Color32(120, 120, 120, 255);
                float fold = Mathf.Clamp((0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / mean, 0.5f, 1.35f);   // the garment's own folds
                float weave = ((p.X / 2 + p.Y / 2) & 1) == 0 ? 0.96f : 1.04f;
                float k = fold * round * fall * weave * (1f + bevel);
                int tx = p.X - minX, ty = p.Y - minY;
                on[ty * tw + tx] = true;
                outPx[(th - 1 - ty) * tw + tx] = new Color32((byte)Mathf.Clamp(ar * k, 0f, 255f), (byte)Mathf.Clamp(ag * k, 0f, 255f), (byte)Mathf.Clamp(ab * k, 0f, 255f), 255);
            }
            for (int y = 1; y < th; y++)
                for (int x = 1; x < tw; x++)
                    if (!on[y * tw + x] && (on[y * tw + x - 1] || on[(y - 1) * tw + x] || on[(y - 1) * tw + x - 1]) && Solid(cloth, w, h, minX + x, minY + y))
                        outPx[(th - 1 - y) * tw + x] = new Color32(0, 0, 0, 66);
            Texture2D tex = new Texture2D(tw, th, TextureFormat.ARGB32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(outPx);
            tex.Apply();
            return new Patch { Tex = tex, X0 = minX, Y0 = minY };
        }

        /// <summary>The emblem at a point (0 to 1 across and down). Returns how far the surface stands up there: 1 for stitching, 0.35 for backing, -1 for off the patch.</summary>
        private static float Sample(Color32[] art, bool[] outside, int ew, int eh, float u, float v, float br, float bg, float bb, out float r, out float g, out float b)
        {
            r = g = b = 0f;
            int ex = Mathf.FloorToInt(u * ew), ey = Mathf.FloorToInt(v * eh);
            if (ex < 0 || ey < 0 || ex >= ew || ey >= eh) return -1f;
            int i = (eh - 1 - ey) * ew + ex;
            if (outside[i]) return -1f;
            Color32 a = art[i];
            if (a.a <= 127) { r = br; g = bg; b = bb; return 0.35f; }
            r = a.r; g = a.g; b = a.b;
            return 1f;
        }
    }

    [HarmonyPatch(typeof(GUIPaperDollManager), "CreateNewPaperDollImage")]
    internal static class DollPatch
    {
        private static void Postfix(GUIPaperDollManager __instance, CondOwner coSlotted)
        {
            try { Doll.Dress(__instance, coSlotted); }
            catch (Exception e) { Plugin.Once("Showing a patch on the paper doll failed", e); }
        }
    }

    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class GreetingDone
    {
        private static void Postfix(Interaction __instance, bool isCancelIa)
        {
            try
            {
                if (isCancelIa || __instance == null || __instance.strName == null) return;
                if (__instance.strName == Kit.Job) { Jobs.Begin(__instance.objUs, __instance.objThem, Kit.Work); return; }
                if (__instance.strName == Kit.CleanJob) { Jobs.Begin(__instance.objUs, __instance.objThem, Kit.CleanWork); return; }
                if (__instance.strName == Kit.Work) { Jobs.Ran(__instance); Jobs.Done(__instance.objUs, __instance.objThem); return; }
                if (__instance.strName == Kit.CleanWork) { Jobs.Ran(__instance); Jobs.Scrubbed(__instance.objUs, __instance.objThem); return; }
                if (!__instance.strName.StartsWith("SOCGreet", StringComparison.Ordinal)) return;
                Sew.Greeted(__instance.objUs, __instance.objThem);
            }
            catch (Exception e) { Plugin.Once("Weighing up patches at a greeting failed", e); }
        }
    }

    /// <summary>A stitcher to hand counts as one more tool on a job that uses cloth.</summary>
    [HarmonyPatch(typeof(Interaction), "CalcRate")]
    internal static class ClothWork
    {
        private static void Prefix(bool ___bCTThemModifierCalculated, out bool __state) { __state = !___bCTThemModifierCalculated; }

        private static void Postfix(Interaction __instance, bool ___bCTThemModifierCalculated, ref float ___fCTThemModifierTools, bool __state)
        {
            try
            {
                if (!__state || !___bCTThemModifierCalculated || !Sew.Helps(__instance)) return;
                ___fCTThemModifierTools += Plugin.ClothSpeed.Value;
            }
            catch (Exception e) { Plugin.Once("Speeding up cloth work failed", e); }
        }
    }

    /// <summary>
    /// A one-off survey of how the game's own PDA screens are put together (the Timer, Bounties,
    /// Home and heat-view panels): every object's name, size, components, text, fonts and colours,
    /// written to BepInEx\config\TinkerTailor\pda-layout.txt. It changes nothing. It is here so
    /// the marking screens can be rebuilt as a real PDA app from the game's own parts.
    /// </summary>
    internal static class Survey
    {
        private static bool done;

        internal static void Run()
        {
            if (done || GUIPDA.instance == null) return;
            done = true;
            try
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                Traverse pda = Traverse.Create(GUIPDA.instance);
                foreach (string field in new[] { "cgTimer", "cgBounties", "cgHome", "cgViz", "cgJobs" })
                {
                    CanvasGroup cg = pda.Field(field).GetValue<CanvasGroup>();
                    sb.AppendLine("==== " + field + (cg == null ? " (none)" : ""));
                    if (cg != null) Walk(cg.transform, 0, sb);
                }
                sb.AppendLine("==== PDA root upward");
                for (Transform t = GUIPDA.instance.transform; t != null; t = t.parent) sb.AppendLine(Line(t));
                Directory.CreateDirectory(Plugin.LogoFolder);
                string path = Path.Combine(Path.GetDirectoryName(Plugin.LogoFolder), "pda-layout.txt");
                File.WriteAllText(path, sb.ToString());
                Plugin.Log.LogInfo("PDA layout survey written to " + path);
            }
            catch (Exception e) { Plugin.Once("The PDA layout survey failed", e); }
        }

        private static void Walk(Transform t, int depth, System.Text.StringBuilder sb)
        {
            if (depth > 7) return;
            sb.Append(new string(' ', depth * 2)).AppendLine(Line(t));
            int shown = 0;
            foreach (Transform child in t)
            {
                if (++shown > 40) { sb.Append(new string(' ', depth * 2 + 2)).AppendLine("... " + (t.childCount - 40) + " more"); break; }
                Walk(child, depth + 1, sb);
            }
        }

        private static string Line(Transform t)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append(t.name).Append(t.gameObject.activeSelf ? "" : " (off)");
            RectTransform rt = t as RectTransform;
            if (rt != null) sb.Append(" pos").Append(rt.anchoredPosition).Append(" size").Append(rt.rect.size).Append(" anchors").Append(rt.anchorMin).Append(rt.anchorMax).Append(" pivot").Append(rt.pivot);
            foreach (Component c in t.GetComponents<Component>())
            {
                if (c == null || c is Transform || c is CanvasRenderer) continue;
                Type type = c.GetType();
                sb.Append(" | ").Append(type.Name);
                foreach (string prop in new[] { "text", "fontSize", "font", "color", "sprite", "cellSize", "spacing", "padding", "childAlignment", "alpha", "preferredWidth", "preferredHeight" })
                {
                    try
                    {
                        PropertyInfo pi = type.GetProperty(prop, BindingFlags.Public | BindingFlags.Instance);
                        if (pi == null || !pi.CanRead || pi.GetIndexParameters().Length > 0) continue;
                        object v = pi.GetValue(c, null);
                        if (v == null) continue;
                        string text = v is UnityEngine.Object ? ((UnityEngine.Object)v).name : v.ToString();
                        if (text.Length > 60) text = text.Substring(0, 60) + "...";
                        sb.Append(' ').Append(prop).Append('=').Append(text.Replace("\n", " "));
                    }
                    catch (Exception) { }
                }
            }
            return sb.ToString();
        }
    }

    /// <summary>Define the kit as soon as the game has read its own data, and again if it is ever asked for and missing.</summary>
    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    internal static class Early
    {
        private static void Postfix()
        {
            try { Kit.Ready(); }
            catch (Exception e) { Plugin.Once("Defining the stencil kit failed", e); }
            try { Sew.Ready(); }
            catch (Exception e) { Plugin.Once("Defining the portable stitchers failed", e); }
        }
    }

    [HarmonyPatch(typeof(DataHandler), "LoadPNG", new[] { typeof(string), typeof(bool), typeof(bool) })]
    internal static class KitPicture
    {
        private static void Prefix(string strFileName)
        {
            try { Kit.Picture(strFileName); Sew.Picture(strFileName); }
            catch (Exception e) { Plugin.Once("Making the stencil kit's picture failed", e); }
        }
    }

    [HarmonyPatch(typeof(DataHandler), "GetCondOwner", new[] { typeof(string), typeof(string), typeof(string), typeof(bool), typeof(string), typeof(JsonCondOwnerSave), typeof(string), typeof(Transform) })]
    internal static class KitAsked
    {
        private static void Prefix(string strCO)
        {
            try { if (strCO == Kit.Name) Kit.Ready(); else if (strCO != null && strCO.StartsWith(Sew.Stem, StringComparison.Ordinal)) Sew.Ready(); }
            catch (Exception e) { Plugin.Once("Restoring the stencil kit failed", e); }
        }
    }

    /// <summary>
    /// Markings are ordered from anywhere aboard and printed by the crew, like any other work. An ordered marking is a
    /// job on the Construct duty, one for each piece of deck with orders on it. Whoever takes it fetches a printer if
    /// they are not carrying one, walks there and prints everything ordered on that piece.
    /// </summary>
    internal static class Jobs
    {
        private static readonly Dictionary<string, float> Wait = new Dictionary<string, float>();
        private static float marked = -100f;

        // Work that ends without printing (or cleaning) is a failed attempt, counted per floor piece and per kind of job.
        // After Tries failures in a row the piece is parked: its orders stay on the deck, faint or dim, but no job is
        // queued for it until something changes that could let it succeed.
        private const int Tries = 3;
        private static readonly Dictionary<string, int> Fails = new Dictionary<string, int>();
        private static readonly HashSet<string> Parked = new HashSet<string>();
        private static readonly Dictionary<string, int> Stock = new Dictionary<string, int>();     // printer tiles aboard each ship, last seen
        private static readonly HashSet<Interaction> Applied = new HashSet<Interaction>();       // work steps that ran to their end
        private static CondOwner player;

        private static string Key(CondOwner floor, bool clean) { return (clean ? "clean:" : "print:") + floor.strID; }
        private static string Kind(bool clean) { return clean ? "Cleaning" : "Printing"; }

        /// <summary>A fresh game load forgets every count and every parked piece.</summary>
        private static void Fresh()
        {
            if (player == CrewSim.coPlayer) return;
            player = CrewSim.coPlayer;
            Wait.Clear(); Fails.Clear(); Parked.Clear(); Stock.Clear(); Applied.Clear();
        }

        internal static void Ensure(CondOwner floor)
        {
            try
            {
                if (floor == null || floor.strID == null || CrewSim.objInstance == null || CrewSim.objInstance.workManager == null || !Kit.Ready()) return;
                Fresh();
                if (Time.unscaledTime - marked > 5f) { marked = Time.unscaledTime; Restock(floor.ship); }
                if (Parked.Contains(Key(floor, false))) return;
                float until;
                if (Wait.TryGetValue(floor.strID, out until) && Time.unscaledTime < until) return;
                Task2 task = new Task2 { strDuty = "Construct", strInteraction = Kit.Job, strTargetCOID = floor.strID, strName = "TtPrintJob" + floor.strID, bManual = false };
                CrewSim.objInstance.workManager.AddTask(task);      // refused if the job is already there
            }
            catch (Exception e) { Plugin.Once("Ordering a print job failed", e); }
        }

        /// <summary>
        /// Printers are marked so the job can fetch one; an empty one loses the mark, so the game does not hand the job
        /// out for it. When the printer tiles aboard go up (a printer bought, brought aboard or found), parked print
        /// orders on that ship are tried again.
        /// </summary>
        private static void Restock(Ship ship)
        {
            if (ship == null || ship.strRegID == null) return;
            int now = Kit.Remark(ship), before;
            bool had = Stock.TryGetValue(ship.strRegID, out before);
            Stock[ship.strRegID] = now;
            if (!had || now <= before) return;
            List<string> back = new List<string>();
            foreach (string key in Parked)
            {
                CondOwner floor;
                if (!key.StartsWith("print:", StringComparison.Ordinal) || DataHandler.mapCOs == null) continue;
                if (DataHandler.mapCOs.TryGetValue(key.Substring(6), out floor) && floor != null && floor.ship == ship) back.Add(key);
            }
            foreach (string key in back)
            {
                Parked.Remove(key); Fails.Remove(key);
                Plugin.Log.LogInfo("Print orders on floor piece " + key.Substring(6) + " are tried again: a surface printer with solution is aboard.");
            }
        }

        /// <summary>The player has ordered, erased or taken back something on this piece: whatever failed before is tried afresh.</summary>
        internal static void Touched(CondOwner floor, bool clean)
        {
            if (floor == null || floor.strID == null) return;
            Fresh();
            string key = Key(floor, clean);
            Fails.Remove(key);
            if (Parked.Remove(key)) Plugin.Log.LogInfo(Kind(clean) + " orders on floor piece " + floor.strID + " are tried again: the player changed them.");
        }

        /// <summary>The orders of this kind are gone from the piece: nothing to count any more.</summary>
        internal static void Forget(CondOwner floor, bool clean)
        {
            if (floor == null || floor.strID == null) return;
            Fails.Remove(Key(floor, clean));
            Parked.Remove(Key(floor, clean));
        }

        private static void Succeeded(CondOwner floor, bool clean)
        {
            if (floor == null || floor.strID == null) return;
            Fails.Remove(Key(floor, clean));
            Parked.Remove(Key(floor, clean));
        }

        /// <summary>An attempt ended without the work being done. Three in a row and the piece is parked.</summary>
        private static void Failed(CondOwner us, CondOwner floor, bool clean, string why)
        {
            Stand(us);
            if (floor == null || floor.strID == null) return;
            Fresh();
            string key = Key(floor, clean);
            int n;
            Fails.TryGetValue(key, out n);
            Fails[key] = ++n;
            Plugin.Log.LogInfo(Kind(clean) + " on floor piece " + floor.strID + " by " + (us != null ? us.strName : "nobody") + " failed (" + n + " in a row): " + why + ".");
            if (n < Tries || !Parked.Add(key)) return;
            if (clean) CancelClean(floor); else Cancel(floor);
            Plugin.Log.LogInfo(Kind(clean) + " on floor piece " + floor.strID + " is parked after " + n + " failures: the orders stay on the deck, but no job is queued "
                + (clean ? "until they are erased again or the game is loaded." : "until a surface printer with solution comes aboard, the orders there are changed, or the game is loaded."));
        }

        /// <summary>Up off the deck: the kneeling pose taken up for the work is dropped, however the work ended.</summary>
        internal static void Stand(CondOwner us)
        {
            try
            {
                if (us == null) return;
                string idle = "Idle";
                if (us.Pathfinder != null) idle = us.Pathfinder.GetAnimFor(idle) ?? idle;
                us.strIdleAnim = idle;
            }
            catch (Exception e) { Plugin.Once("Standing a crew member up after marking work failed", e); }
        }

        /// <summary>
        /// A crew member has reached the deck and got down to it: now the work itself. The game counts the job done at
        /// this point, so it is not asked for again until the work has had time to finish.
        /// </summary>
        internal static void Begin(CondOwner us, CondOwner floor, string work)
        {
            bool clean = work == Kit.CleanWork;
            try
            {
                if (us == null || floor == null) return;
                if (floor.strID != null) Wait[floor.strID] = Time.unscaledTime + 15f;
                Interaction ia = DataHandler.GetInteraction(work);
                if (ia == null) { Failed(us, floor, clean, "the work step could not be made"); return; }
                us.QueueInteraction(floor, ia, true);       // if it is refused, the game clears it, and Ended counts that
            }
            catch (Exception e) { Plugin.Once("Starting the work on a marking failed", e); Failed(us, floor, clean, "starting the work threw an error"); }
        }

        /// <summary>A work step ran to its end. Called before the game clears it from the queue.</summary>
        internal static void Ran(Interaction ia) { if (ia != null) Applied.Add(ia); }

        /// <summary>
        /// A work step is leaving a crew member's queue. If it did not run to its end it was interrupted or dropped:
        /// that is a failed attempt, and the crew member stands up.
        /// </summary>
        internal static void Ended(CondOwner us, Interaction ia)
        {
            if (ia == null || ia.strName == null || (ia.strName != Kit.Work && ia.strName != Kit.CleanWork)) return;
            if (Applied.Remove(ia)) return;
            if (us == null || us.aQueue == null || !us.aQueue.Contains(ia)) return;      // already gone: cleared twice
            bool clean = ia.strName == Kit.CleanWork;
            Failed(us, ia.objThem, clean, "the work was interrupted before it was done");
            if (ia.objThem != null && ia.objThem.strID != null) Wait[ia.objThem.strID] = Time.unscaledTime + 5f;
        }

        internal static void EnsureClean(CondOwner floor)
        {
            try
            {
                if (floor == null || floor.strID == null || CrewSim.objInstance == null || CrewSim.objInstance.workManager == null || !Kit.Ready()) return;
                Fresh();
                if (Parked.Contains(Key(floor, true))) return;
                float until;
                if (Wait.TryGetValue(floor.strID, out until) && Time.unscaledTime < until) return;
                Task2 task = new Task2 { strDuty = "Construct", strInteraction = Kit.CleanJob, strTargetCOID = floor.strID, strName = "TtCleanJob" + floor.strID, bManual = false };
                CrewSim.objInstance.workManager.AddTask(task);      // refused if the job is already there
            }
            catch (Exception e) { Plugin.Once("Ordering a cleaning job failed", e); }
        }

        internal static void CancelClean(CondOwner floor)
        {
            try { if (floor != null && CrewSim.objInstance != null && CrewSim.objInstance.workManager != null) CrewSim.objInstance.workManager.RemoveTask("Construct", Kit.CleanJob, floor.strID); }
            catch (Exception e) { Plugin.Once("Cancelling a cleaning job failed", e); }
        }

        internal static void Cancel(CondOwner floor)
        {
            try { if (floor != null && CrewSim.objInstance != null && CrewSim.objInstance.workManager != null) CrewSim.objInstance.workManager.RemoveTask("Construct", Kit.Job, floor.strID); }
            catch (Exception e) { Plugin.Once("Cancelling a print job failed", e); }
        }

        /// <summary>A crew member has finished cleaning this piece.</summary>
        internal static void Scrubbed(CondOwner us, CondOwner floor)
        {
            Stand(us);
            Paint.Cleaned(floor);
            CancelClean(floor);
            Succeeded(floor, true);
        }

        /// <summary>A crew member has reached the deck and done the work.</summary>
        internal static void Done(CondOwner us, CondOwner floor)
        {
            Stand(us);
            if (us == null || floor == null) return;
            if (!Paint.Pending(floor)) { Succeeded(floor, false); return; }
            CondOwner kit = Kit.Carried(us);
            if (kit == null && Plugin.NeedKit.Value)
            {
                // Should not happen when the job fetches its own tool. Try again in a while; someone may have one by then.
                Wait[floor.strID] = Time.unscaledTime + 30f;
                Tool.Tell(us.strName + " has no surface printer to print with.");
                Failed(us, floor, false, "no surface printer in hand when the printing ended");
                return;
            }
            bool spent;
            int done = Paint.Finish(floor, Plugin.NeedKit.Value ? kit : null, out spent);
            if (spent)
            {
                Kit.Bin(us, kit);
                Tool.Tell("That was the last of the solution. " + us.strName + "'s printer is empty: it is trash now.");
            }
            if (done == 0 && Paint.Pending(floor)) Failed(us, floor, false, "the printer had no solution left");
            else Succeeded(floor, false);
            if (Paint.Pending(floor)) { Wait[floor.strID] = Time.unscaledTime + 5f; }      // the rest waits for another printer
            else { Wait.Remove(floor.strID); Cancel(floor); }
        }
    }

    /// <summary>A work step leaving a crew member's queue, however it ends: see Jobs.Ended.</summary>
    [HarmonyPatch(typeof(CondOwner), "ClearInteraction")]
    internal static class WorkCleared
    {
        private static void Prefix(CondOwner __instance, Interaction objInteraction)
        {
            try { Jobs.Ended(__instance, objInteraction); }
            catch (Exception e) { Plugin.Once("Noticing the end of marking work failed", e); }
        }
    }

    /// <summary>
    /// The delete button on a row of the PDA's job list. Only the player presses it, so cancelling a print or cleaning
    /// job there cancels its orders, as Cancel Task does. The game's own removals of a task (a worker giving it up, a job
    /// done, a target gone) go through WorkManager.RemoveTask and never through here.
    /// </summary>
    [HarmonyPatch(typeof(GUITaskRow), "DeleteTask")]
    internal static class JobListCancel
    {
        private static void Prefix(Task2 ___task)
        {
            try
            {
                CondOwner floor;
                if (___task == null || ___task.strTargetCOID == null || DataHandler.mapCOs == null) return;
                if (___task.strInteraction != Kit.Job && ___task.strInteraction != Kit.CleanJob) return;
                if (!DataHandler.mapCOs.TryGetValue(___task.strTargetCOID, out floor) || floor == null) return;
                if (___task.strInteraction == Kit.Job) { Paint.Withdraw(floor); Jobs.Forget(floor, false); }
                else { Paint.Spare(floor); Jobs.Forget(floor, true); }
                Plugin.Log.LogInfo("Marking job on floor piece " + floor.strID + " cancelled from the job list; its orders are taken back.");
            }
            catch (Exception e) { Plugin.Once("Cancelling marking orders from the job list failed", e); }
        }
    }

    /// <summary>
    /// A click on the deck with a marking ready is an order for a marking, and nothing else. Without this the game
    /// takes the same click as "walk here" and the selected crew member sets off across the ship.
    /// </summary>
    [HarmonyPatch(typeof(CrewSim), "MouseHandler", new Type[0])]
    internal static class DeckClick
    {
        private static bool Prefix()
        {
            try { return !Tool.Claims(); }
            catch (Exception e) { Plugin.Once("Keeping a marking click from the game failed", e); return true; }
        }
    }

    /// <summary>
    /// Cancelling the job the game's way cancels the order: the PDA's cancel tool swept over the deck, or Cancel Task
    /// on the floor's own menu. Both take every job off the thing they are pointed at, and the ordered markings go with them.
    /// </summary>
    [HarmonyPatch(typeof(WorkManager), "RemoveTask", new[] { typeof(string) })]
    internal static class OrderCancelled
    {
        private static void Prefix(string strCOID)
        {
            try
            {
                CondOwner co;
                if (strCOID == null || DataHandler.mapCOs == null || !DataHandler.mapCOs.TryGetValue(strCOID, out co) || co == null) return;
                if (Paint.Pending(co)) { Paint.Withdraw(co); Jobs.Forget(co, false); }
                if (Paint.ToClean(co)) { Paint.Spare(co); Jobs.Forget(co, true); }
            }
            catch (Exception e) { Plugin.Once("Withdrawing cancelled markings failed", e); }
        }
    }

    /// <summary>Right-click the kit and choose Print Markings: the window opens, and no job is queued.</summary>
    [HarmonyPatch(typeof(RadialContextMenuObject), "ProcessInteraction", new[] { typeof(Interaction) })]
    internal static class KitUsed
    {
        private static bool Prefix(Interaction interaction)
        {
            try
            {
                if (interaction == null || interaction.strName == null) return true;
                if (Sew.Do(interaction)) return false;
                if (interaction.strName != Kit.Use) return true;
                Tool.Show();
                return false;
            }
            catch (Exception e) { Plugin.Once("Opening the marking window from the kit failed", e); return true; }
        }
    }

    /// <summary>
    /// A MARK choice in the PDA's install menu, after HULL, HVAC and the rest, which opens the
    /// marking window. The row holds eight, so MARK starts a second line; the game's own
    /// choices are left exactly as they were.
    /// </summary>
    [HarmonyPatch(typeof(GUIPDA), "ShowJobPaintUI")]
    internal static class OrdersButton
    {
        internal const string Icon = "TtOrderMark";

        private static void Postfix(GUIPDA __instance, string btn)
        {
            try
            {
                if (btn == "actions" || !Plugin.Enabled.Value || !Kit.Ready()) return;
                Traverse pda = Traverse.Create(__instance);
                GameObject row = pda.Field("goJobTypes").GetValue<GameObject>();
                Ostranauts.UI.PDA.GUIJobItem prefab = pda.Field("prefabGUIJobItem").GetValue<Ostranauts.UI.PDA.GUIJobItem>();
                if (row == null || prefab == null) return;
                UnityEngine.Object.Instantiate(prefab, row.transform).SetData("MARK", Icon, delegate
                {
                    try { CrewSim.objInstance.FinishPaintingJob(); Tool.Show(); }
                    catch (Exception e) { Plugin.Once("Opening the marking window from the install menu failed", e); }
                });
            }
            catch (Exception e) { Plugin.Once("Adding MARK to the install menu failed", e); }
        }
    }

    /// <summary>
    /// The marking tool as an app inside the game's PDA. It takes the place of the Timer panel
    /// while it is up (same parent, same size), so it has the PDA's own frame, status bar and
    /// home and close buttons round it. Everything is laid out on a 708 x 766 design sheet and
    /// scaled to whatever size the PDA's app area really is. The whole panel is redrawn after
    /// each click: it is small, and that keeps what is shown and what is set from drifting apart.
    /// The state (what is picked, the colour, the emblem's parts) is the same state the old
    /// floating window used, so painting on the deck is unchanged.
    /// </summary>
    internal static partial class Tool
    {
        internal static bool Pda;                       // the PDA app is up, in place of the floating window
        internal static bool Setting;                   // we are the ones changing the PDA's state
        private static GameObject panel;
        private static RectTransform sheet;
        private static TMPro.TMP_FontAsset font;
        private static bool dirty;
        private static int view, page, emPage;          // 0 stencil, 1 letter, 2 emblem; which page of symbols
        private static string focus;                    // "letter" or "emblem" while a text box is being typed in
        private static float scale = 0.65f;
        private const float W = 708f, H = 766f;
        private const int PerPage = 17;
        private static readonly Dictionary<Texture2D, Sprite> Sprites = new Dictionary<Texture2D, Sprite>();

        private static readonly Color Amber = Art.FromHex("E3BE62"), Dark = Art.FromHex("1B1810"), Shade = Art.FromHex("2A2517"),
            Label = Art.FromHex("A8935A"), Value = Art.FromHex("F2E6C4"), Deck = Art.FromHex("5A5246"), On = Art.FromHex("8DE04B"), Off = Art.FromHex("4E7F2E"), Ink = Art.FromHex("0C1A08");

        /// <summary>Brings the app up in the PDA. False if the PDA is not there to hold it.</summary>
        internal static bool OpenPda()
        {
            try
            {
                GUIPDA pda = GUIPDA.instance;
                if (pda == null || CrewSim.objInstance == null) return false;
                CanvasGroup timer = Traverse.Create(pda).Field("cgTimer").GetValue<CanvasGroup>();
                if (timer == null) return false;
                if (panel == null) Build(timer);
                // Open the PDA on the Timer, which shows nothing else, then stand in for it.
                Setting = true;
                try { pda.State = GUIPDA.UIState.Timer; } finally { Setting = false; }
                CanvasManager.HideCanvasGroup(timer);
                foreach (Sprite s in Sprites.Values) if (s != null) UnityEngine.Object.Destroy(s);
                Sprites.Clear();
                Art.Load(true);
                panel.SetActive(true);
                Pda = true; open = true; status = ""; dirty = true;
                lastX = lastY = int.MinValue;
                return true;
            }
            catch (Exception e) { Plugin.Once("Opening the Markings app in the PDA failed; using the window", e); return false; }
        }

        /// <summary>True while the mouse is over the PDA, so a click on it is not also a click on the deck behind it.</summary>
        private static bool OverPda()
        {
            try
            {
                if (sheet == null) return false;
                Canvas canvas = sheet.GetComponentInParent<Canvas>();
                Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                Vector2 mouse = Input.mousePosition;
                if (RectTransformUtility.RectangleContainsScreenPoint(sheet, mouse, cam)) return true;
                RectTransform whole = GUIPDA.instance != null ? GUIPDA.instance.transform as RectTransform : null;
                return whole != null && RectTransformUtility.RectangleContainsScreenPoint(whole, mouse, cam);
            }
            catch (Exception e) { Plugin.Once("Telling whether the mouse is over the PDA failed", e); return false; }
        }

        /// <summary>Takes the app down. The PDA itself is left to whatever asked for the change.</summary>
        internal static void ClosePda()
        {
            if (panel != null) panel.SetActive(false);
            if (!Pda) return;
            Pda = false; open = false; focus = null;
            armed = false; History.Clear();                // undo is for the sitting: once Markings is closed, what was ordered stands
            Quiet();
        }

        private static void Build(CanvasGroup timer)
        {
            RectTransform like = timer.transform as RectTransform;
            panel = new GameObject("TtMarkings", typeof(RectTransform));
            sheet = panel.GetComponent<RectTransform>();
            sheet.SetParent(like.parent, false);
            sheet.anchorMin = like.anchorMin; sheet.anchorMax = like.anchorMax; sheet.pivot = like.pivot;
            sheet.anchoredPosition = like.anchoredPosition; sheet.sizeDelta = like.sizeDelta;
            sheet.localScale = like.localScale; sheet.localRotation = like.localRotation;
            sheet.SetSiblingIndex(like.GetSiblingIndex() + 1);      // drawn where the Timer is, under whatever the PDA draws over its apps
            Image back = panel.AddComponent<Image>();
            back.color = Dark;                          // also stops clicks on the app reaching the deck behind
            font = GUIPDA.txtPDAUTC != null ? GUIPDA.txtPDAUTC.font : null;
            if (font == null)
            {
                TMPro.TMP_Text any = timer.GetComponentInChildren<TMPro.TMP_Text>(true);
                if (any != null) font = any.font;
            }
            Plugin.Log.LogInfo("Markings app built in the PDA: area " + like.rect.size + ", font " + (font != null ? font.name : "none"));
        }

        // ---- drawing on the design sheet: x, y from the top left, in design pixels

        private static RectTransform Place(string name, float x, float y, float w, float h)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(sheet, false);
            rt.anchorMin = new Vector2(x / W, 1f - (y + h) / H);
            rt.anchorMax = new Vector2((x + w) / W, 1f - y / H);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static Image Fill(float x, float y, float w, float h, Color c, bool catches = false)
        {
            Image im = Place("fill", x, y, w, h).gameObject.AddComponent<Image>();
            im.color = c;
            im.raycastTarget = catches;
            return im;
        }

        private static void Words(float x, float y, float w, float h, string s, Color c, float size, TMPro.TextAlignmentOptions align = TMPro.TextAlignmentOptions.Center)
        {
            TMPro.TextMeshProUGUI t = Place("text", x, y, w, h).gameObject.AddComponent<TMPro.TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = s ?? "";
            t.color = c;
            t.fontSize = Mathf.Max(4f, size * scale);
            t.alignment = align;
            t.enableWordWrapping = true;
            t.raycastTarget = false;
            t.richText = false;
        }

        private static void Picture(float x, float y, float w, float h, Texture2D tex, Color tint)
        {
            if (tex == null) return;
            Sprite sp;
            if (!Sprites.TryGetValue(tex, out sp) || sp == null)
            {
                sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 16f);
                Sprites[tex] = sp;
            }
            Image im = Place("picture", x, y, w, h).gameObject.AddComponent<Image>();
            im.sprite = sp;
            im.color = tint;
            im.preserveAspect = true;
            im.raycastTarget = false;
        }

        /// <summary>A flat PDA button: an amber edge round a block of colour, with a click.</summary>
        private static void Press(float x, float y, float w, float h, string label, bool lit, Action act, float size = 17f, Color? on = null, Color? off = null)
        {
            Color fillOn = on ?? Amber, fillOff = off ?? Dark;
            bool edged = on == null;
            if (edged) Fill(x, y, w, h, Amber);
            Image face = edged ? Fill(x + 2f, y + 2f, w - 4f, h - 4f, lit ? fillOn : fillOff, true) : Fill(x, y, w, h, lit ? fillOn : fillOff, true);
            Button b = face.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() =>
            {
                try { act(); }
                catch (Exception e) { Plugin.Once("A Markings button failed", e); }
                dirty = true;
            });
            if (!string.IsNullOrEmpty(label)) Words(x, y, w, h, label, edged ? (lit ? Dark : Amber) : Ink, size);
        }

        private static string Tag(Art.Symbol s)
        {
            string n = (s.Name ?? "").ToUpperInvariant();
            return n.Length > 9 ? n.Substring(0, 9) : n;
        }

        /// <summary>A page of symbols as tiles, the last tile turning the page.</summary>
        private static void Tiles(List<Art.Symbol> all, ref int at, float y, int cols, float cellW, float cellH, Func<Art.Symbol, bool> chosen, Action<Art.Symbol> pick, Action turn)
        {
            int pages = Mathf.Max(1, Mathf.CeilToInt(all.Count / (float)PerPage));
            if (at >= pages) at = 0;
            float gap = (W - 24f - cols * cellW) / (cols - 1);
            for (int i = 0; i <= PerPage; i++)
            {
                float x = 12f + (i % cols) * (cellW + gap), top = y + (i / cols) * (cellH + 6f);
                if (i == PerPage)
                {
                    if (pages > 1) Press(x, top, cellW, cellH, "MORE\n" + (at + 1) + "/" + pages, false, turn, 15f);
                    break;
                }
                int n = at * PerPage + i;
                if (n >= all.Count) continue;
                Art.Symbol s = all[n];
                bool lit = chosen(s);
                Press(x, top, cellW, cellH, null, lit, () => pick(s));
                float icon = cellH - 26f;
                Picture(x + (cellW - icon) / 2f, top + 4f, icon, icon, s.Tex, s.Own ? Color.white : (lit ? Dark : Amber));
                Words(x, top + cellH - 20f, cellW, 18f, Tag(s), lit ? Dark : Amber, 11f);
            }
        }

        private static void Redraw()
        {
            if (sheet == null) return;
            for (int i = sheet.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(sheet.GetChild(i).gameObject);
            float tall = sheet.rect.height;
            if (tall > 10f) scale = tall / H;

            Fill(0f, 0f, W, 44f, Amber);
            Words(0f, 0f, W, 44f, view == 2 ? "CUSTOMISE EMBLEM" : "MARKINGS", Dark, 30f);
            string[] tabs = { "STENCIL", "LETTER", "EMBLEM" };
            for (int i = 0; i < 3; i++)
            {
                int which = i;
                Press(12f + i * 228f, 52f, 228f, 40f, tabs[i], view == i, () =>
                {
                    view = which; focus = null; Quiet(); writing = which == 1; if (which != 1) erase = false; armed = false;
                    // What is picked belongs to the view it was picked in: the emblem does not follow you to the stencils.
                    if (which == 0 && picked != null && picked.StartsWith("c:", StringComparison.Ordinal)) picked = null;
                });
            }
            if (view == 0) Stencils();
            else if (view == 1) Letters();
            else Emblems();
            Paints();
        }

        private static void Stencils()
        {
            List<Art.Symbol> all = Art.All;
            Tiles(all, ref page, 100f, 6, 108f, 84f, s => !writing && !erase && picked == s.Id,
                s => { picked = !writing && !erase && picked == s.Id ? null : s.Id; writing = false; erase = false; }, () => page++);      // click the picked one again to put it down
            Art.Symbol now = writing ? null : Art.Get(picked);
            Fill(12f, 376f, W - 24f, 180f, Label);
            Fill(14f, 378f, W - 28f, 176f, Dark);
            Words(26f, 384f, 300f, 16f, "STENCIL:", Label, 12f, TMPro.TextAlignmentOptions.Left);
            Words(26f, 400f, 380f, 26f, now == null ? "none picked" : now.Name, Value, 19f, TMPro.TextAlignmentOptions.Left);
            Words(26f, 432f, 300f, 16f, "COVERS:", Label, 12f, TMPro.TextAlignmentOptions.Left);
            Words(26f, 448f, 380f, 26f, now == null || now.Tex == null ? "-" : Mathf.Max(1, now.Tex.width / 16) + " x " + Mathf.Max(1, now.Tex.height / 16) + " tiles", Value, 19f, TMPro.TextAlignmentOptions.Left);
            Words(26f, 480f, 300f, 16f, "FINISH:", Label, 12f, TMPro.TextAlignmentOptions.Left);
            Words(26f, 496f, 380f, 26f, Art.Finishes[finish], Value, 19f, TMPro.TextAlignmentOptions.Left);
            Press(26f, 524f, 180f, 26f, "IMPORT LOGOS", false, () => status = Art.Import(), 13f);
            if (now != null && now.Id.StartsWith("i:", StringComparison.Ordinal))
            {
                Art.Symbol mine = now;
                Press(214f, 524f, 180f, 26f, "USE AS EMBLEM", false, () => status = Sew.Choose(mine, Color.white), 13f);
                Press(402f, 524f, 110f, 26f, "REMOVE", false, () => { Art.Forget(mine.Id); picked = null; }, 13f);
            }
            Fill(540f, 388f, 150f, 150f, Deck);
            if (now != null) Picture(548f, 396f, 134f, 134f, now.Tex, now.Own ? Color.white : Paintwork);
        }

        private static void Letters()
        {
            Words(12f, 100f, W - 24f, 18f, "LETTERING: CLICK THE BOX TO TYPE, ENTER WHEN DONE", Label, 12f, TMPro.TextAlignmentOptions.Left);
            bool typingHere = focus == "letter";
            Press(12f, 122f, W - 24f, 52f, null, false, () => { focus = "letter"; writing = true; erase = false; });
            Words(24f, 122f, W - 48f, 52f, (text ?? "") + (typingHere ? "_" : ""), typingHere ? Value : Amber, 26f, TMPro.TextAlignmentOptions.Left);
            string[] sizes = { "FINE: 3 A TILE", "NORMAL: 2", "LARGE: 1" };
            for (int i = 0; i < 3; i++)
            {
                int n = 3 - i;
                Press(12f + i * 230f, 186f, 224f, 44f, sizes[i], per == n, () => { per = n; writing = true; erase = false; });
            }
            Words(12f, 244f, W - 24f, 18f, "PREVIEW, TILE BY TILE", Label, 12f, TMPro.TextAlignmentOptions.Left);
            List<string> strip = Art.Strip(text, per);
            for (int i = 0; i < strip.Count && i < 12; i++)
            {
                float x = 12f + (i % 6) * 114f, y = 266f + (i / 6) * 114f;
                Fill(x, y, 108f, 108f, Deck);
                Art.Symbol s = Art.Get(strip[i]);
                if (s != null) Picture(x + 4f, y + 4f, 100f, 100f, s.Tex, Paintwork);
            }
            if (strip.Count > 12) Words(12f, 496f, W - 24f, 20f, "+" + (strip.Count - 12) + " more tiles", Label, 13f, TMPro.TextAlignmentOptions.Left);
            Words(12f, 520f, W - 24f, 40f, strip.Count == 0 ? "Type the lettering, then click the deck where it starts." : strip.Count + (strip.Count == 1 ? " tile." : " tiles.") + " Press PRINT, then click the deck where it starts. TURN changes which way it runs.", Value, 14f, TMPro.TextAlignmentOptions.Left);
        }

        private static void Emblems()
        {
            CondOwner crew = CrewSim.GetSelectedCrew();
            string reg = Sew.For(crew);
            if (reg == null)
            {
                Words(24f, 200f, W - 48f, 120f, "Go aboard one of your own ships to make its emblem.", Value, 20f);
                return;
            }
            if (emShip != reg) { emShip = reg; emTyped = null; }
            string derived = emText == 0 ? "" : Art.Short(Sew.ShipName(reg), emText == 2);
            string name = emTyped ?? derived;
            string id = Art.Emblem(emBorder, emInsert, name, emDesig ? reg : "", emEdge, emInner);
            Art.Symbol made = Art.Get(id);

            Fill(12f, 100f, 154f, 154f, Amber);
            Fill(14f, 102f, 150f, 150f, Art.FromHex("0B1114"));
            if (made != null) Picture(20f, 108f, 138f, 138f, made.Tex, Color.white);
            Words(180f, 100f, W - 192f, 26f, Sew.ShipName(reg), Value, 20f, TMPro.TextAlignmentOptions.Left);
            Words(180f, 128f, W - 192f, 64f, "One emblem per ship. Suitable for marking on the deck or patching on a suit. It might even look good on a mug.", Label, 13f, TMPro.TextAlignmentOptions.TopLeft);
            Dictionary<string, string> saved = Sew.ShipPatch(reg);
            Press(180f, 204f, 252f, 50f, "SAVE AS EMBLEM", true, () => { if (made != null) status = Sew.Choose(made, Color.white, emBase); if (status == "") status = "Saved. Available for use with T-Inker and stitchers."; });
            Press(440f, 204f, 168f, 50f, "PAINT ON DECK", false, () => { picked = id; writing = false; erase = false; colour = Art.Colours[0]; armed = true; });
            Press(612f, 204f, 84f, 50f, deckTiles + " X " + deckTiles, true, () => { deckTiles = deckTiles == 3 ? 2 : 3; });

            Words(12f, 260f, 300f, 16f, "BORDER" + (saved != null ? "     (EMBLEM SAVED: " + saved["name"].ToUpperInvariant() + ")" : ""), Label, 12f, TMPro.TextAlignmentOptions.Left);
            for (int i = 0; i < Art.Borders.Length; i++)
            {
                int b = i;
                Press(12f + i * 115f, 278f, 109f, 38f, Art.Borders[i].ToUpperInvariant(), emBorder == i, () => emBorder = b, 13f);
            }
            Words(12f, 320f, 300f, 16f, "INSERT", Label, 12f, TMPro.TextAlignmentOptions.Left);
            // Deck-layout stencils (lines and edges) make no sense inside a badge.
            List<Art.Symbol> plain = Art.All.FindAll(s => !s.Own && s.Id != "s:line_edge" && s.Id != "s:line_mid" && s.Id != "s:hazard_edge" && s.Id != "s:corner");
            Tiles(plain, ref emPage, 338f, 9, 70f, 56f, s => emInsert == s.Id, s => emInsert = s.Id, () => emPage++);

            Words(12f, 464f, 500f, 16f, "LETTERING: FROM THE SHIP'S NAME, OR CLICK TO TYPE YOUR OWN" + (emBorder == 5 ? " (GOES IN THE CORNERS)" : ""), Label, 12f, TMPro.TextAlignmentOptions.Left);
            bool typingHere = focus == "emblem";
            Press(12f, 482f, 190f, 40f, null, false, () => { focus = "emblem"; });
            Words(22f, 482f, 170f, 40f, name + (typingHere ? "_" : ""), typingHere ? Value : Amber, 22f, TMPro.TextAlignmentOptions.Left);
            Press(208f, 482f, 118f, 40f, "INITIALS", emTyped == null && emText == 2, () => { emText = 2; emTyped = null; }, 13f, On, Off);
            Press(332f, 482f, 90f, 40f, "NAME", emTyped == null && emText == 1, () => { emText = 1; emTyped = null; }, 13f, On, Off);
            Press(428f, 482f, 90f, 40f, "NONE", emTyped == null && emText == 0, () => { emText = 0; emTyped = null; }, 13f, On, Off);
            Press(524f, 482f, 172f, 40f, "+ REGISTRATION", emDesig, () => emDesig = !emDesig, 13f, On, Off);

            // Three colours: the border and lettering, the insert, and the cloth the patch is cut from.
            Words(12f, 526f, 52f, 34f, "BORDER\nCOLOUR", Label, 11f, TMPro.TextAlignmentOptions.Left);
            Words(244f, 526f, 52f, 34f, "INSERT\nCOLOUR", Label, 11f, TMPro.TextAlignmentOptions.Left);
            Words(476f, 526f, 52f, 34f, "PATCH\nBASE", Label, 11f, TMPro.TextAlignmentOptions.Left);
            for (int i = 0; i < 7 && i < Art.Colours.Length; i++)
            {
                Color c = Art.Colours[i];
                string hex = Art.Hex(c);
                bool e = Art.Hex(emEdge) == hex, n = Art.Hex(emInner) == hex, k = emBase == hex;
                Fill(64f + i * 24f, 526f, 22f, 34f, e ? Value : Dark);
                Press(66f + i * 24f, 529f, 18f, 28f, null, true, () => emEdge = c, 12f, c, c);
                Fill(296f + i * 24f, 526f, 22f, 34f, n ? Value : Dark);
                Press(298f + i * 24f, 529f, 18f, 28f, null, true, () => emInner = c, 12f, c, c);
                Fill(552f + i * 21f, 526f, 20f, 34f, k ? Value : Dark);
                Press(554f + i * 21f, 529f, 16f, 28f, null, true, () => emBase = hex, 12f, c, c);
            }
            // Or no cloth of its own: stitched straight onto the garment.
            bool bare = emBase == Sew.BaseCloth;
            Fill(528f, 526f, 22f, 34f, bare ? Value : Dark);
            Press(530f, 529f, 18f, 28f, "-", bare, () => emBase = Sew.BaseCloth, 12f);
        }

        /// <summary>The paint settings every view shares, and the line that says what is going on.</summary>
        private static void Paints()
        {
            Fill(0f, 568f, W, H - 568f, Shade);
            for (int i = 0; i < Art.Finishes.Length; i++)
            {
                int f = i;
                Press(12f + i * 122f, 578f, 116f, 40f, Art.Finishes[i].ToUpperInvariant(), finish == i, () => finish = f, 13f, On, Off);
            }
            Press(506f, 578f, 92f, 40f, "TURN (R)", false, () => rot = (rot + 1) & 3, 13f);
            Press(604f, 578f, 92f, 40f, "ERASE", erase, () => { erase = !erase; armed = false; if (erase) writing = false; }, 13f);
            Color[] pots = finish == Art.Luminous ? Art.Phosphors : Art.Colours;
            for (int i = 0; i < pots.Length && i < 9; i++)
            {
                Color c = pots[i];
                bool chosen = Art.Hex(Paintwork) == Art.Hex(c);
                Fill(12f + i * 50f, 628f, 46f, 46f, chosen ? Value : Shade);
                Press(15f + i * 50f, 631f, 40f, 40f, null, true, () => { if (finish == Art.Luminous) phosphor = c; else colour = c; }, 12f, c, c);
            }
            // Markings are printed by whoever takes the job, so the selected crew member's printer is only worth a mention if there is one.
            CondOwner held = Plugin.NeedKit.Value ? Kit.Carried(CrewSim.GetSelectedCrew()) : null;
            string kit = held == null ? "" : Plugin.Uses.Value > 0 ? "PRINTER: " + Kit.Left(held) + " LEFT" : "";
            Words(380f, 740f, 316f, 18f, kit, Label, 13f, TMPro.TextAlignmentOptions.Right);
            bool ready = !erase && (writing ? Art.Strip(text, per).Count > 0 : picked != null);
            Press(506f, 631f, 92f, 40f, armed ? "STOP" : "PRINT", armed, () =>
            {
                if (armed) { armed = false; return; }
                if (erase) { erase = false; writing = view == 1; }
                bool can = writing ? Art.Strip(text, per).Count > 0 : picked != null;
                if (can) { armed = true; status = ""; } else status = writing ? "Type the lettering first." : "Pick a stencil first.";
            }, 13f);
            if (Plugin.NeedKit.Value) Press(604f, 631f, 92f, 40f, "UNDO", false, Undo, 13f);
            string say = !string.IsNullOrEmpty(status) ? status
                : erase ? "Click or drag across the deck to mark tiles for cleaning. Orders not yet printed are just taken back."
                : view == 2 ? "Design the emblem, then save it or paint it on the deck."
                : writing ? (armed ? "Click the deck where the lettering starts." : ready ? "Press PRINT, then click the deck where it starts. Until then, clicks walk as usual." : "")
                : picked == null ? "Pick a stencil, then press PRINT."
                : !armed ? "Press PRINT, then click the deck. Until then, clicks walk as usual."
                : picked.StartsWith("c:", StringComparison.Ordinal) ? "Click the deck where the emblem goes."
                : "Click or drag across the deck. It keeps printing until you press STOP.";
            Words(12f, 682f, W - 24f, 76f, say, !string.IsNullOrEmpty(status) ? Art.FromHex("E8A040") : Value, 14f, TMPro.TextAlignmentOptions.TopLeft);
        }

        /// <summary>Every frame while the app is up: typing into a box, and redrawing after a change.</summary>
        internal static void PdaTick()
        {
            if (!Pda) return;
            if (panel == null || !panel.activeInHierarchy) { ClosePda(); return; }
            if (focus != null)
            {
                if (!typing) { CrewSim.Typing = true; typing = true; }
                foreach (char c in Input.inputString)
                {
                    if ((c == 'r' || c == 'R') && turnedOn == Time.frameCount) continue;       // that R turned the marking
                    bool emblem = focus == "emblem";
                    string now = emblem ? (emTyped ?? Art.Short(Sew.ShipName(emShip), emText == 2)) : (text ?? "");
                    if (emblem && emText == 0 && emTyped == null) now = "";
                    if (c == '\b') { if (now.Length > 0) now = now.Substring(0, now.Length - 1); }
                    else if (c == '\n' || c == '\r') { focus = null; Quiet(); dirty = true; break; }
                    else now = Art.Clean(now + c);
                    if (emblem) emTyped = now.Length > 7 ? now.Substring(0, 7) : now;
                    else { text = now; writing = true; erase = false; }
                    dirty = true;
                }
            }
            string before = status;
            if (dirty || lastStatus != status)
            {
                dirty = false;
                lastStatus = status;
                try { Redraw(); }
                catch (Exception e) { Plugin.Once("Drawing the Markings app failed", e); }
            }
        }
        private static string lastStatus = "";
        private static int turnedOn = -1;

        // What has been ordered since Markings was opened, newest last. One press of the mouse is one entry, however many tiles the drag or the lettering covered.
        private static readonly List<List<KeyValuePair<string, string>>> History = new List<List<KeyValuePair<string, string>>>();
        private static int press, pressOrdered = -1;       // which press of the mouse button an order belongs to: a drag is one entry

        internal static void Ordered(string floorID, string key)
        {
            if (pressOrdered != press || History.Count == 0) { History.Add(new List<KeyValuePair<string, string>>()); pressOrdered = press; }
            History[History.Count - 1].Add(new KeyValuePair<string, string>(floorID, key));
            if (History.Count > 200) History.RemoveAt(0);
        }

        /// <summary>Takes back the most recent order still waiting to be printed.</summary>
        internal static void Undo()
        {
            while (History.Count > 0)
            {
                List<KeyValuePair<string, string>> last = History[History.Count - 1];
                History.RemoveAt(History.Count - 1);
                int back = 0;
                foreach (KeyValuePair<string, string> o in last) if (Paint.Unplan(o.Key, o.Value)) back++;
                if (back > 0) { status = "Taken back."; dirty = true; return; }      // one already printed is skipped: try the one before
            }
            status = "Nothing waiting to take back.";
            dirty = true;
        }
        internal static int deckTiles = 3;          // an emblem on the deck: three tiles square fits in front of an airlock door, or two

        /// <summary>A line for the player from outside the tool: the status line if it is open, and the crew log.</summary>
        internal static void Tell(string text)
        {
            status = text;
            dirty = true;
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew != null) crew.LogMessage(text, "Neutral", crew.strID);
        }
    }

    /// <summary>
    /// When the PDA moves to another app, or closes, while Markings is standing in for the Timer,
    /// take Markings down and let the PDA carry on as if it had been on no app at all.
    /// </summary>
    [HarmonyPatch(typeof(GUIPDA), "State", MethodType.Setter)]
    internal static class PdaMoved
    {
        private static void Prefix(ref GUIPDA.UIState ___nState)
        {
            try
            {
                if (!Tool.Pda || Tool.Setting) return;
                Tool.ClosePda();
                ___nState = GUIPDA.UIState.Loading;         // so the PDA does not think it is already where it is going
            }
            catch (Exception e) { Plugin.Once("Handing the PDA back from Markings failed", e); }
        }
    }

    /// <summary>The stencil tool: pick a symbol, a colour and a turn, then click or drag across floor tiles.</summary>
    internal static partial class Tool
    {
        private static bool open, erase, writing, typing, unfocus;
        private static string picked, text = "";
        private static int per = 3;
        private const string Field = "TtLettering";
        private static readonly int[] StepX = { 1, 0, -1, 0 }, StepY = { 0, -1, 0, 1 };     // which way the lettering runs for each turn
        private static int rot, finish;
        private static Color colour = Art.Colours[1], phosphor = Art.Phosphors[0];
        private static Color Paintwork { get { return finish == Art.Luminous ? phosphor : colour; } }
        private static Rect window = new Rect(0f, 0f, 356f, 520f);
        private static Vector2 scroll;
        private static int lastX = int.MinValue, lastY = int.MinValue;
        private static bool overWindow;
        private static GUIStyle cell, note;
        private static string status = "";

        internal static void Show() { if (!open) Toggle(); }

        internal static void Toggle()
        {
            // The PDA app, where the PDA can hold it; the floating window otherwise.
            if (Pda) { try { GUIPDA.instance.State = GUIPDA.UIState.Closed; } catch (Exception) { ClosePda(); } return; }
            if (!open && Plugin.PdaApp.Value && OpenPda()) return;
            open = !open;
            if (open) { Art.Load(true); status = ""; }
            else { History.Clear(); Quiet(); }
            lastX = lastY = int.MinValue;
        }

        /// <summary>
        /// How many tiles of a strip can be laid from here before a wall or the edge of the ship
        /// stops it. Doorways are open deck as far as paint goes.
        /// </summary>
        private static int Run(Ship ship, int x, int y, int count)
        {
            for (int i = 0; i < count; i++)
            {
                global::Tile t = ship.GetTileAtWorldCoords1(x + StepX[rot & 3] * i, y + StepY[rot & 3] * i, true);
                if (t == null || (t.IsWall && !t.IsPortal)) return i;
            }
            return count;
        }

        /// <summary>Hands the keyboard back to the game.</summary>
        private static void Quiet()
        {
            if (typing) { CrewSim.Typing = false; typing = false; }
            unfocus = true;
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

        /// <summary>PRINT pressed: deck clicks place orders. Off, they are the game's, so you can walk about and look first.</summary>
        private static bool armed;
        private static bool Armed { get { return armed || !Pda; } }
        private static bool pressMine;
        private static int claimedOn = -1, idle;

        /// <summary>
        /// Whether this press of the mouse belongs to the tool, so the game should not also act on it and send the
        /// selected crew member walking to the tile. Decided when the button goes down and held until it comes up, so
        /// the game never sees half a click.
        /// </summary>
        internal static bool Claims()
        {
            if (claimedOn == Time.frameCount) return pressMine;
            claimedOn = Time.frameCount;
            bool down = Input.GetMouseButtonDown(0), held = Input.GetMouseButton(0), up = Input.GetMouseButtonUp(0);
            if (!down && !held && !up) { if (++idle > 1) pressMine = false; return pressMine; }      // two quiet frames end a press, not one: a blanked frame is not a release
            idle = 0;
            if (down)
            {
                bool letters = !erase && writing;
                pressMine = open && Plugin.Enabled.Value && CrewSim.objInstance != null && !(Pda ? OverPda() : overWindow)
                    && (erase || (Armed && (picked != null || (letters && Art.Strip(text, per).Count > 0))));
            }
            return pressMine;
        }

        /// <summary>Clicks on the ship while the tool is open.</summary>
        internal static void Work()
        {
            if (!open || CrewSim.objInstance == null || !Plugin.Enabled.Value) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (Pda) { if (focus != null) { focus = null; Quiet(); dirty = true; } return; }       // the PDA closes itself on Esc
                open = false; History.Clear(); Quiet(); return;
            }
            if (Pda) overWindow = OverPda();
            // R turns the marking under the mouse, as it turns a part you are placing.
            // With the mouse over the deck R always turns it, even while a text box is waiting for letters; over the PDA it is a letter.
            if (Input.GetKeyDown(KeyCode.R) && !overWindow && (Pda || (focus == null && !typing))) { rot = (rot + 1) & 3; dirty = true; turnedOn = Time.frameCount; }
            // Ctrl+Z takes back the last order, as the UNDO button does.
            if (Input.GetKeyDown(KeyCode.Z) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && focus == null && !typing) Undo();
            if (!Input.GetMouseButton(0)) { lastX = lastY = int.MinValue; press++; return; }
            if (!Claims()) return;      // this press went to the game: PRINT is not on, or it began over the PDA
            if (!erase && !Armed) return;      // a one-off has gone down on this press
            bool letters = !erase && writing;
            List<string> strip = letters ? Art.Strip(text, per) : null;
            if (overWindow || (!erase && !letters && picked == null) || (letters && strip.Count == 0)) return;
            Ship ship; int x, y;
            if (!Tile(out ship, out x, out y) || (x == lastX && y == lastY)) return;
            bool fresh = lastX == int.MinValue;
            lastX = x; lastY = y;
            if (letters && !fresh) return;          // a strip goes down once per click, not along a drag
            if (typing) { Quiet(); focus = null; dirty = true; }
            // No Input.ResetInputAxes here. It used to keep the click from the game, but it also blanked the mouse for a
            // frame, which made this press look finished; the game then took the rest of it as its own and drew a
            // selection box from wherever the mouse last went down. The game is kept out by Claims alone now.
            // Ordered from wherever you are looking; the crew print it. With NeedKit off there are no jobs: it is painted at once.
            bool order = Plugin.NeedKit.Value;
            int tiles = !letters && !erase && picked != null && picked.StartsWith("c:", StringComparison.Ordinal) ? deckTiles : 0;
            CondOwner kit = null;
            if (letters)
            {
                // The strip runs from the tile clicked, the way it is turned. Blank tiles cost nothing.
                int put = 0, missed = 0;
                bool spent = false;
                if (Run(ship, x, y, strip.Count) < strip.Count) { status = "There is a wall in the way. The lettering has to fit on open deck; doorways are fine."; return; }
                for (int i = 0; i < strip.Count && !spent; i++)
                {
                    if (Art.Blank(strip[i])) continue;
                    int tx = x + StepX[rot & 3] * i, ty = y + StepY[rot & 3] * i;
                    if (!(order ? Paint.Plan(ship, tx, ty, strip[i], rot, Paintwork, finish) : Paint.Stamp(ship, tx, ty, strip[i], rot, Paintwork, finish))) { missed++; continue; }
                    put++;
                    if (kit != null && Kit.Spend(kit)) spent = true;
                }
                status = put == 0 ? "Markings go on your own deck: no floor there."
                    : missed > 0 ? missed + " of the tiles had no floor to paint."
                    : order ? "Ordered. A crew member on Construct duty will print it." : "";
                if (put > 0) { armed = false; dirty = true; }      // lettering goes down once
                return;
            }
            bool done = erase ? Paint.Erase(ship, x, y, !order) : order ? Paint.Plan(ship, x, y, picked, rot, Paintwork, finish, tiles) : Paint.Stamp(ship, x, y, picked, rot, Paintwork, finish, tiles);
            if (done && tiles > 0) { armed = false; dirty = true; }      // so does the emblem; a stencil repeats until STOP
            status = !done ? (erase ? "Nothing painted there." : "Markings go on your own deck: no floor there.") : order && !erase ? "Ordered. A crew member on Construct duty will print it." : "";
        }

        internal static void Draw()
        {
            if (!open || CrewSim.objInstance == null) return;
            if (Pda) { if (!overWindow) Ghost(); return; }
            if (cell == null)
            {
                cell = new GUIStyle(GUI.skin.button) { padding = new RectOffset(4, 4, 4, 4), margin = new RectOffset(1, 1, 1, 1) };
                note = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true };
            }
            float scale = Mathf.Max(1f, Screen.height / 1080f);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            if (window.x == 0f && window.y == 0f) { window.x = 30f; window.y = 120f; }
            CondOwner holder = CrewSim.GetSelectedCrew();
            CondOwner held = Plugin.NeedKit.Value ? Kit.Carried(holder) : null;
            string left = held != null && Plugin.Uses.Value > 0 ? "  " + Kit.Left(held) + " left" : "";
            window = GUILayout.Window(0x57574C, window, Body, "Stencils" + left + "  (" + Plugin.Key.Value + " or Esc closes)");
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
            for (int i = 0; i < Art.Finishes.Length; i++)
                if (GUILayout.Toggle(finish == i, Art.Finishes[i], GUI.skin.button)) finish = i;
            GUILayout.EndHorizontal();

            Color was = GUI.backgroundColor;
            GUILayout.BeginHorizontal();
            if (finish == Art.Luminous)
            {
                for (int i = 0; i < Art.Phosphors.Length; i++)
                {
                    GUI.backgroundColor = Art.Phosphors[i];
                    bool on = Art.Hex(phosphor) == Art.Hex(Art.Phosphors[i]);
                    if (GUILayout.Toggle(on, on ? "X  " + Art.PhosphorNames[i] : Art.PhosphorNames[i], GUI.skin.button, GUILayout.Height(24f))) phosphor = Art.Phosphors[i];
                }
            }
            else
            {
                for (int i = 0; i < Art.Colours.Length; i++)
                {
                    GUI.backgroundColor = Art.Colours[i];
                    bool on = Art.Hex(colour) == Art.Hex(Art.Colours[i]);
                    if (GUILayout.Toggle(on, on ? "X" : "", GUI.skin.button, GUILayout.Width(44f), GUILayout.Height(24f)) && !on) colour = Art.Colours[i];
                }
            }
            GUI.backgroundColor = was;
            GUILayout.EndHorizontal();
            if (finish != Art.Luminous)
            {
                // Any colour you like: mix it.
                GUILayout.BeginHorizontal();
                GUILayout.Label("R", GUILayout.Width(14f)); colour.r = GUILayout.HorizontalSlider(colour.r, 0f, 1f);
                GUILayout.Label("G", GUILayout.Width(14f)); colour.g = GUILayout.HorizontalSlider(colour.g, 0f, 1f);
                GUILayout.Label("B", GUILayout.Width(14f)); colour.b = GUILayout.HorizontalSlider(colour.b, 0f, 1f);
                GUI.backgroundColor = colour;
                GUILayout.Box("", GUILayout.Width(28f), GUILayout.Height(18f));
                GUI.backgroundColor = was;
                GUILayout.EndHorizontal();
            }

            Lettering();
            scroll = GUILayout.BeginScrollView(scroll);
            Grid(true, "Your logos");
            Grid(false, "Symbols");
            GUILayout.EndScrollView();

            Art.Symbol now = Art.Get(picked);
            int tiles = writing ? Art.Strip(text, per).Count : 0;
            GUILayout.Label(erase ? "Click or drag across the deck to clean markings off."
                : writing ? (tiles == 0 ? "Type the lettering, then click the deck where it starts."
                    : "Lettering, " + tiles + (tiles == 1 ? " tile, " : " tiles, ") + Art.Finishes[finish].ToLowerInvariant() + ". Click the deck where it starts; Turn changes which way it runs.")
                : now == null ? "Pick a symbol, then click or drag across the deck."
                : "<b>" + now.Name + "</b>, " + Art.Finishes[finish].ToLowerInvariant() + ". Click or drag across the deck.", note);
            EmblemRows(now);
            CrewPatchRow(now);
            if (!string.IsNullOrEmpty(status)) GUILayout.Label("<color=#E0A040>" + status + "</color>", note);
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 22f));
        }

        /// <summary>Type what the stencil should say. The preview shows it tile by tile, as it will go on the deck.</summary>
        private static void Lettering()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Lettering</b>", note, GUILayout.Width(66f));
            GUI.SetNextControlName(Field);
            string typed = GUILayout.TextField(text, Art.Longest);
            if (typed != text) { text = Art.Clean(typed); writing = true; erase = false; }
            string focus = GUI.GetNameOfFocusedControl();
            bool now = focus == Field, any = now || focus == EmField;
            if (unfocus && Event.current.type == EventType.Repaint) { unfocus = false; if (any) { GUI.FocusControl(null); now = any = false; } }
            if (now) { writing = true; erase = false; }
            if (any != typing) { CrewSim.Typing = any; typing = any; }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Size", note, GUILayout.Width(66f));
            for (int n = 3; n >= 1; n--)
                if (GUILayout.Toggle(per == n, n == 3 ? "Fine (3 a tile)" : n == 2 ? "Normal (2)" : "Large (1)", GUI.skin.button) && per != n) { per = n; writing = true; erase = false; }
            GUILayout.EndHorizontal();

            List<string> strip = Art.Strip(text, per);
            if (strip.Count == 0) return;
            GUILayout.BeginHorizontal();
            Color was = GUI.color;
            GUI.color = writing ? new Color(1f, 0.77f, 0.24f) : Color.white;
            for (int i = 0; i < strip.Count && i < 8; i++)
            {
                Art.Symbol s = Art.Get(strip[i]);
                if (s != null && GUILayout.Button(new GUIContent(s.Tex), cell, GUILayout.Width(38f), GUILayout.Height(38f))) { writing = true; erase = false; }
            }
            GUI.color = was;
            if (strip.Count > 8) GUILayout.Label("+" + (strip.Count - 8), note);
            GUILayout.EndHorizontal();
        }

        private static int emBorder = 4, emText = 2;      // initials: few ship names are short enough to go on whole
        private static bool emDesig;
        private static string emInsert = "s:star";
        private static Color emEdge = Art.Colours[0], emInner = Art.Colours[1];
        private static string emBase = Sew.BaseDefault;      // the patch's own cloth: a paint colour, or Sew.BaseCloth for none
        private static readonly string[] TextModes = { "No name", "Name", "Initials" };
        private const string EmField = "TtEmblemText";
        private static string emTyped, emShip;       // lettering typed over what the ship's name gives; null = as derived

        /// <summary>
        /// The emblem maker: a border, a built-in symbol inside it, the ship's name and, if wanted,
        /// its registration. Made for the ship you are aboard; its lettering is the ship's own.
        /// </summary>
        private static void EmblemRows(Art.Symbol now)
        {
            CondOwner crew = CrewSim.GetSelectedCrew();
            string reg = Sew.For(crew);
            if (reg == null) return;
            if (emShip != reg) { emShip = reg; emTyped = null; }         // another ship: back to its own name
            string derived = emText == 0 ? "" : Art.Short(Sew.ShipName(reg), emText == 2);
            string name = emTyped ?? derived;
            string id = Art.Emblem(emBorder, emInsert, name, emDesig ? reg : "", emEdge, emInner);
            Art.Symbol made = Art.Get(id);
            GUILayout.Label("<b>Emblem of " + Sew.ShipName(reg) + "</b>  <color=#9FB4C0>One emblem per ship. Suitable for marking on the deck or patching on a suit. It might even look good on a mug.</color>", note);
            GUILayout.BeginHorizontal();
            if (made != null) GUILayout.Box(new GUIContent(made.Tex), cell, GUILayout.Width(70f), GUILayout.Height(70f));
            GUILayout.BeginVertical();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Border: " + Art.Borders[emBorder])) emBorder = (emBorder + 1) % Art.Borders.Length;
            if (GUILayout.Button(TextModes[emText])) { emText = (emText + 1) % TextModes.Length; emTyped = null; }
            if (GUILayout.Button(emDesig ? "Registration: on" : "Registration: off")) emDesig = !emDesig;
            GUILayout.EndHorizontal();
            // The lettering comes from the ship's name, and can be typed over. Seven characters at most.
            GUILayout.BeginHorizontal();
            GUILayout.Label("Lettering", note, GUILayout.Width(66f));
            GUI.SetNextControlName(EmField);
            string typed = GUILayout.TextField(name, 7);
            if (typed != name) { emTyped = Art.Clean(typed); if (emTyped.Length > 7) emTyped = emTyped.Substring(0, 7); }
            GUI.enabled = emTyped != null;
            if (GUILayout.Button("From name", GUILayout.Width(84f))) emTyped = null;
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            bool plain = !writing && now != null && now.Id.StartsWith("s:", StringComparison.Ordinal);
            GUI.enabled = plain;
            if (GUILayout.Button("Insert: picked symbol")) emInsert = now.Id;
            GUI.enabled = true;
            if (GUILayout.Button("No insert")) emInsert = "";
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Border colour: current")) emEdge = Paintwork;
            if (GUILayout.Button("Insert colour: current")) emInner = Paintwork;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("Paint on deck", "Two tiles square, as shown.")) && made != null) { picked = id; writing = false; erase = false; colour = Art.Colours[0]; Quiet(); }
            if (GUILayout.Button(new GUIContent("Save as emblem", "Makes this the ship's emblem: what a stitcher sews on as its patch.")) && made != null) status = Sew.Choose(made, Color.white);
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        /// <summary>The ship's patch: which ship, what its patch is now, and a button to make the picked symbol or logo its patch from here on.</summary>
        private static void CrewPatchRow(Art.Symbol now)
        {
            string reg = Sew.For(CrewSim.GetSelectedCrew());
            if (reg == null)
            {
                GUILayout.Label("<b>Ship's emblem</b>: go aboard one of your own ships to make its emblem or sew its patch.", note);
                return;
            }
            Dictionary<string, string> patch = Sew.ShipPatch(reg);
            Texture2D shown = Sew.Show(patch);
            GUILayout.BeginHorizontal();
            if (shown != null) GUILayout.Box(new GUIContent(shown), cell, GUILayout.Width(38f), GUILayout.Height(38f));
            GUILayout.Label(patch == null ? "<b>No emblem saved yet.</b> Save the one above, or pick one of your imported logos and press Use logo. A portable stitcher then sews it onto shirts and coveralls."
                : "<b>Saved emblem</b>: " + patch["name"] + ". This is what a stitcher sews on as the ship's patch. Patches already sewn keep what they were sewn with.", note);
            GUI.enabled = !writing && now != null && now.Id.StartsWith("i:", StringComparison.Ordinal);
            if (GUILayout.Button(new GUIContent("Use logo", "Makes the picked imported logo the ship's emblem instead."), GUILayout.Width(70f), GUILayout.Height(38f))) status = Sew.Choose(now, Color.white);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private static void Grid(bool own, string title)
        {
            List<Art.Symbol> list = Art.All.FindAll(s => s.Own == own);
            if (own)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("<b>" + title + "</b>" + (list.Count == 0 ? " <color=#9FB4C0>none in this saved game yet</color>" : ""), note);
                GUILayout.FlexibleSpace();
                Art.Symbol mine = Art.Get(picked);
                GUI.enabled = !writing && mine != null && mine.Id.StartsWith("i:", StringComparison.Ordinal);
                if (GUILayout.Button("Remove", GUILayout.Width(70f))) { Art.Forget(picked); picked = null; }
                GUI.enabled = true;
                if (GUILayout.Button(new GUIContent("Import", "Copies the PNG files in BepInEx\\config\\TinkerTailor\\logos into this saved game. 16 pixels per tile, up to 128 a side."), GUILayout.Width(70f))) status = Art.Import();
                GUILayout.EndHorizontal();
                if (list.Count == 0) return;
            }
            else GUILayout.Label("<b>" + title + "</b>", note);
            const int perRow = 8;
            Color was = GUI.color;
            for (int i = 0; i < list.Count; i++)
            {
                if (i % perRow == 0) GUILayout.BeginHorizontal();
                Art.Symbol s = list[i];
                GUI.color = !writing && picked == s.Id ? new Color(1f, 0.77f, 0.24f) : Color.white;
                if (GUILayout.Button(new GUIContent(s.Tex, s.Name), cell, GUILayout.Width(38f), GUILayout.Height(38f))) { picked = s.Id; erase = false; writing = false; Quiet(); }
                if (i % perRow == perRow - 1 || i == list.Count - 1) GUILayout.EndHorizontal();
            }
            GUI.color = was;
        }

        /// <summary>A faint copy of the symbol on the tile under the cursor, so you can see where and which way up.</summary>
        private static void Ghost()
        {
            if (erase || !Armed) return;        // the copy under the cursor is the sign that a click will print
            Ship ship; int x, y;
            if (!Tile(out ship, out x, out y)) return;
            if (writing)
            {
                List<string> strip = Art.Strip(text, per);
                bool fits = Run(ship, x, y, strip.Count) == strip.Count;
                for (int i = 0; i < strip.Count; i++)
                    if (!Art.Blank(strip[i])) GhostAt(Art.Get(strip[i]), ship, x + StepX[rot & 3] * i, y + StepY[rot & 3] * i, fits);
            }
            else if (picked != null) GhostAt(Art.Get(picked), ship, x, y, true, picked.StartsWith("c:", StringComparison.Ordinal) ? deckTiles : 0);
        }

        private static void GhostAt(Art.Symbol sym, Ship ship, int x, int y, bool fits, int tiles = 0)
        {
            if (sym == null) return;
            Camera cam = CrewSim.objInstance.camMain != null ? CrewSim.objInstance.camMain : Camera.main;
            float w = tiles > 0 ? tiles : Mathf.Max(1, Mathf.RoundToInt(sym.Tex.width / 16f)), h = tiles > 0 ? tiles : Mathf.Max(1, Mathf.RoundToInt(sym.Tex.height / 16f));
            bool turned = (rot & 1) == 1;
            float sx = turned ? h : w, sy = turned ? w : h;
            Vector3 centre = new Vector3(x + ((int)sx % 2 == 0 ? 0.5f : 0f), y - ((int)sy % 2 == 0 ? 0.5f : 0f), 0f);
            Vector3 a = cam.WorldToScreenPoint(centre - new Vector3(w / 2f, h / 2f, 0f)), b = cam.WorldToScreenPoint(centre + new Vector3(w / 2f, h / 2f, 0f));
            Rect r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Screen.height - Mathf.Max(a.y, b.y), Mathf.Max(a.x, b.x), Screen.height - Mathf.Min(a.y, b.y));
            Matrix4x4 old = GUI.matrix;
            Color was = GUI.color;
            GUIUtility.RotateAroundPivot(90f * (rot & 3), r.center);
            Color c = Paintwork;
            GUI.color = new Color(c.r, c.g, c.b, fits && Paint.FloorAt(ship, x, y) != null ? 0.75f : 0.25f);
            GUI.DrawTexture(r, sym.Tex, ScaleMode.StretchToFill, true);
            GUI.color = was;
            GUI.matrix = old;
        }
    }
}
