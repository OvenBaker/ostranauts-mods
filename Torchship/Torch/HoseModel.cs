using System;
using System.Collections.Generic;
using System.Globalization;

namespace Torchship
{
    /// <summary>One length of hose: its key in every name, the steps it may span, and its figures.</summary>
    internal sealed class HoseLength
    {
        internal readonly string Key;
        /// <summary>Tile steps from one end to the other: at least Min, at most Max.</summary>
        internal readonly int Min, Max;
        internal readonly PartFigures Figures;
        internal HoseLength(string key, int min, int max, PartFigures figures) { Key = key; Min = min; Max = max; Figures = figures; }
    }

    /// <summary>One colour a hose is sold in: its key in every name, what the player reads, and the dye.</summary>
    internal sealed class HoseColour
    {
        internal readonly string Key, Called;
        internal readonly byte R, G, B;
        internal HoseColour(string key, string called, string hex)
        {
            Key = key; Called = called;
            R = byte.Parse(hex.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            G = byte.Parse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            B = byte.Parse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// The pure parts of stage A's hoses: the lengths and colours, the path a hose is laid along and how it is kept in a
    /// save, which tiles a path may cross, the pieces it is drawn with, the order hoses stack in, which tiles a laid
    /// hose keeps other equipment off, which bottle a hose end presents, and the tint of the grey art. No game types,
    /// so tools/torch-tests.sh checks all of it; Torch/Game/Hoses.cs and HoseParts.cs apply it in the game.
    ///
    /// A hose is one item: its first end (A), which the game places, saves and selects like any small fitting. The
    /// path to the second end (B) is kept on that item as one number, a direction for each step, relative to the
    /// item's own rotation, so it turns and moves with the ship. Nothing is written to the tiles it crosses: what it
    /// blocks is worked out from the laid hoses each time, so lifting a hose frees every tile at once.
    /// </summary>
    internal static class HoseModel
    {
        // ---------------------------------------------------------------- lengths and colours

        // The author's lengths (21 December): short 5 tiles, medium 8, long 11, with a least length of 1, 3 and 6 so the
        // long one is not always the answer. A length counts tile steps from one end to the other. Mass and price are
        // placeholders; work and toughness are the stock N2 canister's, as every floor fitting's.
        internal static readonly HoseLength Short = new HoseLength("Short", 1, 5, new PartFigures("HoseShort", "Short Hose", 2.0, 60.0, 150, 250, 4, "lengths from the author; mass and price placeholders; work from the stock N2 canister"));
        internal static readonly HoseLength Medium = new HoseLength("Medium", 3, 8, new PartFigures("HoseMedium", "Medium Hose", 3.5, 95.0, 150, 250, 4, "lengths from the author; mass and price placeholders; work from the stock N2 canister"));
        internal static readonly HoseLength Long = new HoseLength("Long", 6, 11, new PartFigures("HoseLong", "Long Hose", 5.0, 130.0, 150, 250, 4, "lengths from the author; mass and price placeholders; work from the stock N2 canister"));
        internal static readonly HoseLength[] Lengths = { Short, Medium, Long };

        /// <summary>The colours on the art review sheet. The colour belongs to the item: each is its own stock.</summary>
        internal static readonly HoseColour[] Colours =
        {
            new HoseColour("Orange", "Safety Orange", "ff8238"),
            new HoseColour("Blue", "Blue", "51acff"),
            new HoseColour("Yellow", "Yellow", "ffda3e"),
            new HoseColour("Green", "Green", "55d488"),
            new HoseColour("Red", "Red", "ff5451"),
            new HoseColour("Charcoal", "Charcoal", "424850"),
        };

        internal const string Prefix = "ItmTsHose";
        internal static readonly string[] Forms = { "", "Loose", "Dmg", "DmgLoose" };

        /// <summary>A hose definition's name: ItmTsHoseShortOrange, ItmTsHoseShortOrangeLoose, ...</summary>
        internal static string Def(HoseLength len, HoseColour c, string form) { return Prefix + len.Key + c.Key + form; }

        /// <summary>The length, colour and form of one of our hose definitions, by its name; false for anything else.</summary>
        internal static bool Parse(string name, out HoseLength len, out HoseColour colour, out string form)
        {
            len = null; colour = null; form = null;
            if (name == null || !name.StartsWith(Prefix, StringComparison.Ordinal)) return false;
            string rest = name.Substring(Prefix.Length);
            foreach (HoseLength l in Lengths)
            {
                if (!rest.StartsWith(l.Key, StringComparison.Ordinal)) continue;
                string r2 = rest.Substring(l.Key.Length);
                foreach (HoseColour c in Colours)
                {
                    if (!r2.StartsWith(c.Key, StringComparison.Ordinal)) continue;
                    string f = r2.Substring(c.Key.Length);
                    if (Array.IndexOf(Forms, f) < 0) continue;
                    len = l; colour = c; form = f;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Is this form laid on the floor (fitted, or fitted and damaged), as opposed to a coil?</summary>
        internal static bool Laid(string form) { return form == "" || form == "Dmg"; }

        // ---------------------------------------------------------------- directions and the path

        /// <summary>Directions, counter-clockwise from east: E, N, W, S. +y is north (up the screen).</summary>
        internal const int E = 0, N = 1, W = 2, S = 3;
        internal static readonly int[] DX = { 1, 0, -1, 0 }, DY = { 0, 1, 0, -1 };
        internal static int Back(int d) { return (d + 2) & 3; }

        /// <summary>The most steps any hose spans.</summary>
        internal const int MaxSteps = 11;

        /// <summary>
        /// A path as one number, so the game saves it as it saves any condition: 1, then for each step the number
        /// times four plus the step's direction. Eleven steps stay below 4^12, a whole number a double holds exactly
        /// and the save writes and reads back in full (no decimal point, so no locale can change it).
        /// </summary>
        internal static double Encode(IList<int> dirs)
        {
            if (dirs == null || dirs.Count == 0 || dirs.Count > MaxSteps) return 0.0;
            long code = 1;
            foreach (int d in dirs)
            {
                if (d < 0 || d > 3) return 0.0;
                code = code * 4 + d;
            }
            return code;
        }

        /// <summary>The steps a number stands for; null for anything that is not a path.</summary>
        internal static List<int> Decode(double code)
        {
            if (!(code >= 4.0) || code >= Math.Pow(4.0, MaxSteps + 1) || code != Math.Floor(code)) return null;
            long c = (long)code;
            List<int> dirs = new List<int>();
            while (c > 1)
            {
                dirs.Add((int)(c & 3));
                c >>= 2;
            }
            if (c != 1) return null;
            dirs.Reverse();
            return dirs.Count == 0 ? null : dirs;
        }

        /// <summary>Quarter turns counter-clockwise (0 to 3) nearest an angle in degrees.</summary>
        internal static int Quarter(double degrees)
        {
            int q = (int)Math.Round(degrees / 90.0, MidpointRounding.AwayFromZero);
            return ((q % 4) + 4) % 4;
        }

        /// <summary>Every step turned by q quarter turns counter-clockwise (q may be negative).</summary>
        internal static List<int> Turn(IList<int> dirs, int q)
        {
            List<int> t = new List<int>();
            foreach (int d in dirs) t.Add(((d + q) % 4 + 4) % 4);
            return t;
        }

        /// <summary>
        /// The quarter turns a hose's first end is set at, so its fitting faces along the path: the fitting's art takes
        /// the hose in from its west side, so the first step leaves the end to the item's west.
        /// </summary>
        internal static int FacingFirst(int firstWorldDir) { return ((firstWorldDir - W) % 4 + 4) % 4; }

        /// <summary>Each tile of the path, from the first end, as offsets (x east, y north) from the first end.</summary>
        internal static List<int[]> Offsets(IList<int> dirs)
        {
            List<int[]> at = new List<int[]> { new[] { 0, 0 } };
            int x = 0, y = 0;
            foreach (int d in dirs) { x += DX[d]; y += DY[d]; at.Add(new[] { x, y }); }
            return at;
        }

        /// <summary>The steps from one tile to another in a straight line; null if they are not in line, or the same.</summary>
        internal static List<int> Segment(int x0, int y0, int x1, int y1)
        {
            int dx = x1 - x0, dy = y1 - y0;
            if ((dx == 0) == (dy == 0)) return null;
            int d = dx > 0 ? E : dx < 0 ? W : dy > 0 ? N : S;
            int n = Math.Abs(dx) + Math.Abs(dy);
            List<int> steps = new List<int>();
            for (int i = 0; i < n; i++) steps.Add(d);
            return steps;
        }

        // ---------------------------------------------------------------- where a path may go

        /// <summary>What is on one tile, as far as laying a hose goes.</summary>
        internal struct Spot
        {
            /// <summary>A tile of the same ship as the first end, with a floor.</summary>
            internal bool Floor;
            internal bool Wall, Portal, Dock;
            /// <summary>Something fixed stands there (a fixture or obstruction): a bottle, a pump, a fitting, a console.</summary>
            internal bool Fixed;
            /// <summary>A fitting head (splitter, refiller, a hose's first end) or a vent target is there.</summary>
            internal bool Head, Vent;
            /// <summary>The fixed thing there is an airtight bottle or tank (Vessel names it, to tell two apart).</summary>
            internal object Vessel;
            /// <summary>The room it is in (null outside any).</summary>
            internal object Room;
            /// <summary>Another laid hose crosses here, or ends here.</summary>
            internal bool HoseMiddle, HoseEnd;
        }

        /// <summary>
        /// Can a hose of this length run along these steps from the first end? Null if so, otherwise why not, in words for
        /// the player. Every tile must be floor, in the first end's room, with no wall, door or docking clamp. The ends
        /// may stand on free floor or on a bottle (never both ends on one bottle), not on a fitting head or vent target or
        /// another hose. A tile between them must be clear of anything fixed, of heads and vent targets, and of another
        /// hose's end; it may cross another hose's middle. While still being laid (complete false) the path may be short,
        /// and its last tile need only be fit for an end or a middle.
        /// </summary>
        internal static string Check(HoseLength len, IList<int> dirs, Func<int, int, Spot> at, bool complete)
        {
            if (len == null || dirs == null) return "no path";
            if (dirs.Count > len.Max) return "a " + len.Key.ToLowerInvariant() + " hose reaches " + len.Max + " tiles at most";
            if (complete && dirs.Count < len.Min) return "a " + len.Key.ToLowerInvariant() + " hose must run at least " + len.Min + (len.Min == 1 ? " tile" : " tiles");
            List<int[]> tiles = Offsets(dirs);
            HashSet<long> seen = new HashSet<long>();
            object room = null;
            for (int i = 0; i < tiles.Count; i++)
            {
                int x = tiles[i][0], y = tiles[i][1];
                if (!seen.Add(((long)x << 32) ^ (uint)y)) return "a hose cannot cross itself";
                Spot s = at(x, y);
                if (!s.Floor || s.Wall || s.Portal || s.Dock) return "a hose lies on open floor, not through walls, doors or clamps";
                if (i == 0) room = s.Room;
                if (s.Room == null || !ReferenceEquals(s.Room, room)) return "a hose stays in one room";
                bool first = i == 0, last = i == tiles.Count - 1;
                bool end = !(s.Head || s.Vent || s.HoseMiddle || s.HoseEnd) && (!s.Fixed || s.Vessel != null);
                bool middle = !(s.Fixed || s.Vessel != null || s.Head || s.Vent || s.HoseEnd);
                if (first && !end) return "a hose end needs free floor or a bottle, clear of fittings and other hoses";
                if (last && !first)
                {
                    if (complete && !end) return "a hose end needs free floor or a bottle, clear of fittings and other hoses";
                    if (!complete && !end && !middle) return "nothing can be laid there";
                }
                if (!first && !last && !middle) return "a hose crosses only open floor and other hoses";
            }
            if (complete && tiles.Count > 1)
            {
                Spot a = at(tiles[0][0], tiles[0][1]), b = at(tiles[tiles.Count - 1][0], tiles[tiles.Count - 1][1]);
                if (a.Vessel != null && ReferenceEquals(a.Vessel, b.Vessel)) return "both ends would be on the same bottle";
            }
            return null;
        }

        // ---------------------------------------------------------------- what a laid hose keeps others off

        internal enum Role { None, Middle, End }

        /// <summary>
        /// Is a thing refused on a hose's tile? Loose things lie anywhere. On the tiles between the ends no equipment of
        /// any kind may be placed; on an end only a bottle or tank may (to stand under it), nothing else.
        /// </summary>
        internal static bool Blocks(Role role, bool equipment, bool vessel)
        {
            if (role == Role.None || !equipment) return false;
            return role == Role.Middle || !vessel;
        }

        /// <summary>
        /// The laid hoses of one ship and the tiles each takes up, by any key for a tile (the game uses tile indices).
        /// Built fresh from the hoses there are: a hose not in it blocks nothing.
        /// </summary>
        internal sealed class Layout<T> where T : class
        {
            private readonly Dictionary<int, List<KeyValuePair<T, Role>>> at = new Dictionary<int, List<KeyValuePair<T, Role>>>();
            private readonly Dictionary<T, int[]> ends = new Dictionary<T, int[]>();

            internal void Add(T hose, IList<int> keys)
            {
                if (hose == null || keys == null || keys.Count < 2) return;
                for (int i = 0; i < keys.Count; i++)
                {
                    List<KeyValuePair<T, Role>> here;
                    if (!at.TryGetValue(keys[i], out here)) at[keys[i]] = here = new List<KeyValuePair<T, Role>>();
                    here.Add(new KeyValuePair<T, Role>(hose, i == 0 || i == keys.Count - 1 ? Role.End : Role.Middle));
                }
                ends[hose] = new[] { keys[0], keys[keys.Count - 1] };
            }

            /// <summary>The strongest claim on a tile: an end over a middle; none if no hose is there.</summary>
            internal Role RoleAt(int key)
            {
                List<KeyValuePair<T, Role>> here;
                if (!at.TryGetValue(key, out here)) return Role.None;
                Role r = Role.None;
                foreach (KeyValuePair<T, Role> h in here) if (h.Value == Role.End) return Role.End; else r = Role.Middle;
                return r;
            }

            /// <summary>The hoses with an end on a tile.</summary>
            internal List<T> EndsAt(int key)
            {
                List<T> found = new List<T>();
                List<KeyValuePair<T, Role>> here;
                if (at.TryGetValue(key, out here)) foreach (KeyValuePair<T, Role> h in here) if (h.Value == Role.End) found.Add(h.Key);
                return found;
            }

            /// <summary>The tile at a hose's other end from this one, or -1 if this is not one of its ends.</summary>
            internal int Far(T hose, int key)
            {
                int[] e;
                if (hose == null || !ends.TryGetValue(hose, out e)) return -1;
                return key == e[0] ? e[1] : key == e[1] ? e[0] : -1;
            }

            internal int Count { get { return ends.Count; } }
            internal IEnumerable<T> Hoses { get { return ends.Keys; } }
        }

        // ---------------------------------------------------------------- stacking

        /// <summary>The placement number for a hose laid now: one after the latest on the ship.</summary>
        internal static double NextOrder(IEnumerable<double> laid)
        {
            double max = 0.0;
            if (laid != null) foreach (double o in laid) if (o > max) max = o;
            return Math.Floor(max) + 1.0;
        }

        /// <summary>Each hose's rank, 0 for the first laid: by placement number, ties by a stable key.</summary>
        internal static Dictionary<T, int> Ranks<T>(IList<T> hoses, Func<T, double> order, Func<T, string> key)
        {
            List<T> sorted = new List<T>(hoses);
            sorted.Sort((a, b) => { int c = order(a).CompareTo(order(b)); return c != 0 ? c : string.CompareOrdinal(key(a), key(b)); });
            Dictionary<T, int> rank = new Dictionary<T, int>();
            for (int i = 0; i < sorted.Count; i++) rank[sorted[i]] = i;
            return rank;
        }

        /// <summary>
        /// The depth (the game's fZScale) the length of a hose is drawn at: above the floor (0.01), below loose things
        /// (0.02), and a later hose a little above an earlier one, so where two cross the later lies on top.
        /// </summary>
        internal static double Depth(int rank, int count)
        {
            const double low = 0.011, span = 0.008;
            double step = count > 1 ? Math.Min(0.0005, span / (count - 1)) : 0.0;
            return low + step * Math.Max(0, Math.Min(rank, Math.Max(0, count - 1)));
        }

        /// <summary>The depths of the pieces drawn at an end: the stub above a bottle (0.5), the fitting over it as a
        /// fitting head (0.6, the first end's own item), the colour band over the fitting.</summary>
        internal const double StubDepth = 0.55, FittingDepth = 0.6, BandDepth = 0.62;

        // ---------------------------------------------------------------- the pieces drawn

        internal enum Piece { Stub, Straight, Corner }

        /// <summary>One piece of a drawn hose: where (offset from the first end), which, and turned how far.</summary>
        internal struct Drawn
        {
            internal int X, Y, Quarter;
            internal Piece Piece;
            internal bool End;
        }

        /// <summary>
        /// The pieces a path is drawn with, by the art's rules: the straight runs west to east, the bend west to south,
        /// the stub from the west edge to the middle of an end tile; each turned by quarter turns counter-clockwise. At
        /// each end a stub points to the next tile (the fitting and band are drawn over it, turned the same).
        /// </summary>
        internal static List<Drawn> Pieces(IList<int> dirs)
        {
            List<Drawn> ps = new List<Drawn>();
            if (dirs == null || dirs.Count == 0) return ps;
            List<int[]> at = Offsets(dirs);
            int n = dirs.Count;
            for (int i = 0; i <= n; i++)
            {
                Drawn p = new Drawn { X = at[i][0], Y = at[i][1] };
                if (i == 0) { p.Piece = Piece.Stub; p.End = true; p.Quarter = StubQuarter(dirs[0]); }
                else if (i == n) { p.Piece = Piece.Stub; p.End = true; p.Quarter = StubQuarter(Back(dirs[n - 1])); }
                else
                {
                    int into = Back(dirs[i - 1]), outof = dirs[i];
                    if (dirs[i - 1] == dirs[i]) { p.Piece = Piece.Straight; p.Quarter = dirs[i] % 2; }
                    else { p.Piece = Piece.Corner; p.Quarter = CornerQuarter(into, outof); }
                }
                ps.Add(p);
            }
            return ps;
        }

        /// <summary>The turn that points a stub (west in the art) at d.</summary>
        internal static int StubQuarter(int d) { return ((d - W) % 4 + 4) % 4; }

        /// <summary>The turn that makes the bend (west and south in the art) join a and b, two directions a quarter apart.</summary>
        internal static int CornerQuarter(int a, int b)
        {
            int lo = ((a + 1) & 3) == b ? a : b;      // the one the other follows counter-clockwise
            return ((lo - W) % 4 + 4) % 4;
        }

        /// <summary>The directions a piece joins, for checking: a stub one, a straight or bend two.</summary>
        internal static int[] Joins(Piece p, int quarter)
        {
            switch (p)
            {
                case Piece.Stub: return new[] { (W + quarter) & 3 };
                case Piece.Straight: return new[] { (W + quarter) & 3, (E + quarter) & 3 };
                default: return new[] { (W + quarter) & 3, (S + quarter) & 3 };
            }
        }

        // ---------------------------------------------------------------- what an end presents

        /// <summary>
        /// The bottle a lookup on a tile is given through a hose: on one end's tile, the bottle standing under the other
        /// end, if any; nothing anywhere else. Bottles are found only standing on a tile, never through another hose or
        /// fitting, so nothing chains.
        /// </summary>
        internal static object Presented(int tile, int a, int b, Func<int, object> standingOn)
        {
            if (tile == a) return standingOn(b);
            if (tile == b) return standingOn(a);
            return null;
        }

        // ---------------------------------------------------------------- the tint

        /// <summary>The grey pieces that take a hose's colour, and the pictures made from them for each colour.</summary>
        internal static readonly string[] Tinted = { "ItmTsHoseStraight", "ItmTsHoseCorner", "ItmTsHoseStub", "ItmTsHoseEndBand", "ItmTsHoseLoose", "ItmTsHoseDmgLoose" };

        /// <summary>A damaged coil is the coil in its colour, darkened this far. Placeholder (no art for it).</summary>
        internal const double DamagedShade = 0.55;

        /// <summary>The picture of a grey piece in a colour: ItmTsHoseStraightOrange.</summary>
        internal static string TintName(string piece, HoseColour c) { return piece + c.Key; }

        /// <summary>
        /// Is this picture name (with or without .png) one made at load by tinting? If so, the art file it is made from,
        /// the colour, and how far it is darkened.
        /// </summary>
        internal static bool Untint(string name, out string file, out HoseColour colour, out double shade)
        {
            file = null; colour = null; shade = 1.0;
            if (name == null) return false;
            if (name.EndsWith(".png", StringComparison.Ordinal)) name = name.Substring(0, name.Length - 4);
            foreach (string piece in Tinted)
            {
                if (!name.StartsWith(piece, StringComparison.Ordinal)) continue;
                string rest = name.Substring(piece.Length);
                foreach (HoseColour c in Colours)
                {
                    if (rest != c.Key) continue;
                    colour = c;
                    file = piece == "ItmTsHoseDmgLoose" ? "ItmTsHoseLoose" : piece;
                    shade = piece == "ItmTsHoseDmgLoose" ? DamagedShade : 1.0;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Multiplies straight-alpha RGBA pixels by the colour (as the art's review sheet does), then by the shade.
        /// Alpha is kept.
        /// </summary>
        internal static void Tint(byte[] rgba, HoseColour c, double shade)
        {
            if (rgba == null || c == null) return;
            for (int i = 0; i + 3 < rgba.Length; i += 4)
            {
                rgba[i] = Mul(rgba[i], c.R, shade);
                rgba[i + 1] = Mul(rgba[i + 1], c.G, shade);
                rgba[i + 2] = Mul(rgba[i + 2], c.B, shade);
            }
        }

        private static byte Mul(byte a, byte b, double shade)
        {
            double v = a * b / 255.0 * shade;
            return (byte)Math.Max(0, Math.Min(255, (int)Math.Round(v, MidpointRounding.AwayFromZero)));
        }
    }
}
