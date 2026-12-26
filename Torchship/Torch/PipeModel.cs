using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// How standing heaters draw the pipes between them. Looks only: which heaters are joined changes nothing else. A heater
    /// is a body with a row of pipework over its top, one tile column at a time; the columns are given art, on one sheet, and
    /// here is which of them a heater wears beside its neighbours, and the putting together of the picture.
    ///
    /// Heaters side by side, turned alike and level, share a pipe; so do two rows head to head. All of a group's gas goes down
    /// at one place, at its left end. Two Compressores may also stand over one row that both have their outlets on, for which there
    /// are columns of their own. Checked by tools/torch-tests.sh. The game's side is Game/HeaterPipes.cs; the rules in words are
    /// in docs/ELECTROJET.md.
    /// </summary>
    internal static class PipeModel
    {
        /// <summary>A fitted heater: its middle in tiles, up and right on the screen, and its quarter turns, anticlockwise.</summary>
        internal struct Stand { internal ElectrojetModel.Heater Kind; internal double X, Y; internal int Turn; }

        // The sheet: 16 columns to a row, by their names. A name says: whether an upper heater's neck is there, a lower one's, what
        // joins on the left and on the right (- nothing, o a pipe that faces nothing, s one that two rows share, b or t the same where
        // only the lower or the upper row stands), and the way down (v upright, h lying).
        private static readonly string[] Between = ("00bb- 00bs- 00bt- 00oo- 00sb- 00ss- 00st- 00tb- 00ts- 00tt- 01--v 01-bh 01-o- 01-ov 01-sh 01-th "
            + "01b-- 01bb- 01bs- 01bt- 01o-- 01o-v 01oo- 01s-- 01sb- 01ss- 01st- 01t-- 01tb- 01ts- 01tt- 10-bh 10-sh 10-th 10b-- 10bb- 10bs- 10bt- 10s-- 10sb- 10ss- 10st- 10t-- 10tb- 10ts- 10tt- "
            + "11--h 11-bh 11-sh 11-th 11b-- 11bb- 11bs- 11bt- 11s-- 11sb- 11ss- 11st- 11t-- 11tb- 11ts- 11tt-").Split(' ');
        private static readonly string[] Over = "00ss- 01-s- 01-sh 01s-- 01ss- 10-s- 10-sh 10s-- 10ss- 11-s- 11-sh 11s-- 11ss- 11--h".Split(' ');
        internal const int SheetWide = 256, SheetHigh = 144;
        private const int Tile = 16, High = 48, Half = 14, OverAt = 112, TopAt = 130;      // px: a tile, a heater's picture, its share of what is between two rows; where on the sheet the second set starts, and the Orochi's top
        /// <summary>The one kind that can stand head to head over a single row, and the one whose body reaches up among the pipes.</summary>
        private const string Folds = "HeaterCompressore", Tall = "HeaterOrochi";

        private sealed class Place { internal ElectrojetModel.Heater Kind; internal int X, Y, Wide, Neck; internal bool Down; internal string[] Wears; internal bool Folded, Marked; internal int Line { get { return Down ? Y + 3 : Y; } } }

        /// <summary>
        /// What each of these wears over its top: null for the picture it has alone, otherwise a name for the picture, the same for
        /// the same look. Tiles are as each heater sees itself, unturned.
        /// </summary>
        internal static string[] Join(IList<Stand> all)
        {
            string[] looks = new string[all.Count];
            // Heaters a quarter turn apart never join. Those on their sides are looked at from the side: what is left is upright or upside down.
            for (int side = 0; side < 2; side++)
            {
                List<Place> here = new List<Place>();
                List<int> which = new List<int>();
                double x0 = 0.0, y0 = 0.0;
                for (int i = 0; i < all.Count; i++)
                {
                    int turn = ((all[i].Turn % 4) + 4) % 4;
                    if (turn % 2 != side) continue;
                    int wide = all[i].Kind.Rows[0].Length;
                    double x = (side == 0 ? all[i].X : all[i].Y) - (wide - 1) / 2.0, y = side == 0 ? -all[i].Y : all[i].X;
                    if (here.Count == 0) { x0 = x; y0 = y; }
                    Place p = new Place { Kind = all[i].Kind, Wide = wide, X = (int)Math.Round(x - x0), Y = (int)Math.Round(y - y0), Down = turn >= 2, Wears = new string[wide] };
                    p.Neck = p.X + (p.Down ? wide - 1 - p.Kind.Outlet : p.Kind.Outlet);
                    here.Add(p); which.Add(i);
                }
                Fold(here);
                foreach (List<Place> line in Lines(here.FindAll(p => !p.Folded), p => p.Line)) Line(line);
                foreach (Place p in here) p.Marked = p.Wide == 1 && here.Exists(q => q.Y == p.Y && q.Down == p.Down && q.X == p.X + (p.Down ? -q.Wide : 1));
                for (int i = 0; i < here.Count; i++) looks[which[i]] = Name(here[i]);
            }
            return looks;
        }

        private static string Name(Place p)
        {
            string[] cols = new string[p.Wide];
            bool alone = !p.Folded && !p.Marked;
            for (int i = 0; i < p.Wide; i++) { cols[i] = p.Wears[i] ?? "-"; alone &= cols[i] == (i == p.Kind.Outlet ? "a01--v" : "-"); }
            return alone ? null : (p.Folded ? "n" : "") + (p.Marked ? "r" : "") + "." + string.Join(".", cols);
        }

        private static List<List<Place>> Lines(List<Place> all, Func<Place, int> at)
        {
            SortedDictionary<int, List<Place>> by = new SortedDictionary<int, List<Place>>();
            foreach (Place p in all) { List<Place> l; if (!by.TryGetValue(at(p), out l)) by[at(p)] = l = new List<Place>(); l.Add(p); }
            return new List<List<Place>>(by.Values);
        }

        /// <summary>The columns of one line that hang together: next to each other, both with an upper heater or both with a lower one.</summary>
        private static List<List<int>> Groups(List<Place> line, out HashSet<int> up, out HashSet<int> low)
        {
            up = new HashSet<int>(); low = new HashSet<int>();
            foreach (Place p in line) for (int i = 0; i < p.Wide; i++) (p.Down ? up : low).Add(p.X + i);
            SortedDictionary<int, bool> xs = new SortedDictionary<int, bool>();
            foreach (int x in up) xs[x] = true;
            foreach (int x in low) xs[x] = true;
            List<List<int>> groups = new List<List<int>>();
            foreach (int x in xs.Keys)
            {
                List<int> last = groups.Count > 0 ? groups[groups.Count - 1] : null;
                if (last != null && last[last.Count - 1] == x - 1 && (up.Contains(x) && up.Contains(x - 1) || low.Contains(x) && low.Contains(x - 1))) last.Add(x);
                else groups.Add(new List<int> { x });
            }
            return groups;
        }

        /// <summary>Puts a column on the heaters that stand at x, the upper ones or the lower ones. The upper see it upside down.</summary>
        private static void Wear(List<Place> line, int x, bool down, string column)
        {
            foreach (Place p in line) if (p.Down == down && x >= p.X && x < p.X + p.Wide) p.Wears[down ? p.Wide - 1 - (x - p.X) : x - p.X] = column;
        }

        private static HashSet<int> Necks(List<Place> line, bool down) { HashSet<int> n = new HashSet<int>(); foreach (Place p in line) if (p.Down == down) n.Add(p.Neck); return n; }

        private static string Key(bool up, bool low, char left, char right, char way) { return new string(new[] { up ? '1' : '0', low ? '1' : '0', left, right, way }); }

        /// <summary>Compressores with others over the same row: their pipes are on that row, half of it in the picture of each.</summary>
        private static void Fold(List<Place> all)
        {
            foreach (List<Place> line in Lines(all.FindAll(p => p.Kind.Key == Folds), p => p.Down ? p.Y + 2 : p.Y))
            {
                HashSet<int> up, low, ups = Necks(line, true), lows = Necks(line, false);
                foreach (List<int> g in Groups(line, out up, out low))
                {
                    if (!g.Exists(x => up.Contains(x) && low.Contains(x))) continue;
                    foreach (Place p in line) if (g.Contains(p.X)) p.Folded = true;
                    List<int> necks = g.FindAll(x => ups.Contains(x) || lows.Contains(x));
                    int from = necks[0], to = necks[necks.Count - 1];
                    for (int x = from; x <= to; x++)
                    {
                        string key = Key(ups.Contains(x), lows.Contains(x), x == from ? '-' : 's', x == to ? '-' : 's', x == from ? 'h' : '-');
                        bool both = up.Contains(x) && low.Contains(x);
                        Wear(line, x, false, (both ? "c" : "e") + key);
                        Wear(line, x, true, (both ? "d" : "f") + key);
                    }
                }
            }
        }

        /// <summary>The heaters on both sides of one line.</summary>
        private static void Line(List<Place> line)
        {
            HashSet<int> up, low, ups = Necks(line, true), lows = Necks(line, false);
            foreach (List<int> g in Groups(line, out up, out low))
            {
                List<int> necks = g.FindAll(x => ups.Contains(x) || lows.Contains(x));
                int from = necks[0], to = necks[necks.Count - 1];
                bool faces = g.Exists(x => x >= from && x <= to && up.Contains(x) && low.Contains(x));
                Func<int, char> edge = x => x < from || x >= to ? '-' : !faces ? 'o' : up.Contains(x) && low.Contains(x) && up.Contains(x + 1) && low.Contains(x + 1) ? 's' : up.Contains(x) && up.Contains(x + 1) ? 't' : 'b';
                for (int x = from; x <= to; x++)
                {
                    char left = edge(x - 1), right = edge(x);
                    if (faces)
                    {
                        string key = Key(ups.Contains(x), lows.Contains(x), left, right, x == from ? 'h' : '-');
                        Wear(line, x, false, "a" + key);
                        Wear(line, x, true, "b" + key);
                    }
                    else if (up.Contains(x)) Wear(line, x, true, "a" + Key(false, ups.Contains(x), right, left, x == from ? 'v' : '-'));       // a row that faces nothing is always the lower one
                    else Wear(line, x, false, "a" + Key(false, lows.Contains(x), left, right, x == from ? 'v' : '-'));
                }
            }
        }

        // ---------------------------------------------------------------- the picture

        private const char Joined = '~';

        /// <summary>The name of a heater's picture with this look; look: from Join, null for the picture as it is.</summary>
        internal static string Named(string picture, string look) { return look == null ? picture : picture + Joined + look; }

        /// <summary>The kind of heater such a name is for, the picture it is made from and the look; null for any other name.</summary>
        internal static ElectrojetModel.Heater Read(string file, out string picture, out string look)
        {
            picture = look = null;
            int cut = file.IndexOf(Joined);
            if (cut < 0) return null;
            string from = file.Substring(0, cut);
            foreach (ElectrojetModel.Heater h in ElectrojetModel.Heaters)
            {
                if (!from.StartsWith("ItmTs" + h.Key, StringComparison.Ordinal)) continue;
                picture = from;
                look = file.Substring(cut + 1, file.Length - cut - 1 - (file.EndsWith(".png", StringComparison.Ordinal) ? 4 : 0));
                return h;
            }
            return null;
        }

        /// <summary>
        /// A heater's picture with these pipes. alone: its picture with none beside it, on, off or broken, or its normal map; pipes: the
        /// sheet that goes with that; mask: the colour sheet, which says what is pipe. All as bytes, red, green, blue and alpha, from the top left.
        /// </summary>
        internal static byte[] Compose(ElectrojetModel.Heater kind, byte[] alone, string look, byte[] pipes, byte[] mask, bool normal)
        {
            string[] cols = look.Split('.');
            int wide = kind.Rows[0].Length, w = wide * Tile;
            if (alone.Length != w * High * 4 || pipes.Length != SheetWide * SheetHigh * 4 || mask.Length != pipes.Length || cols.Length != wide + 1) throw new ArgumentException("a heater's picture is not the size it should be, or \"" + look + "\" is not for it");
            byte[] px = (byte[])alone.Clone();
            bool folded = cols[0].Contains("n");
            Action<int, int> clear = (x, y) => { int i = 4 * (y * w + x); px[i] = px[i + 1] = normal ? (byte)127 : (byte)0; px[i + 2] = px[i + 3] = normal ? (byte)255 : (byte)0; };
            for (int y = 0; y < (folded ? 17 : Half); y++) for (int x = 0; x < w; x++) clear(x, y);
            if (cols[0].Contains("r")) for (int y = 45; y < High; y++) for (int x = 13; x < Tile; x++) clear(x, y);
            // The pixel at x, y of the sheet, if there is pipe there; turned: seen upside down, and lit so.
            Action<int, int, int, int, bool> put = (x, y, sx, sy, turned) =>
            {
                int i = 4 * (y * w + x), s = 4 * (sy * SheetWide + sx);
                if (mask[s + 3] == 0) return;
                for (int c = 0; c < 4; c++) px[i + c] = turned && normal && c < 2 ? (byte)(254 - Math.Min((int)pipes[s + c], 254)) : pipes[s + c];
            };
            if (kind.Key == Tall && !folded) for (int y = 0; y < Half; y++) for (int x = 0; x < w; x++) put(x, y, x, TopAt + y, false);
            for (int col = 0; col < wide; col++)
            {
                string c = cols[col + 1];
                if (c == "-") continue;
                bool over = c[0] >= 'c', turned = c[0] == 'b' || c[0] == 'd' || c[0] == 'f';
                int at = Array.IndexOf(over ? Over : Between, c.Substring(1)), high = over ? 18 : 2 * Half;
                if (at < 0) throw new ArgumentException("no pipe is drawn for \"" + c + "\"");
                // Of what is between two rows each draws the half on its own side; over a shared row the one that stands there alone draws it all, but for the pixel row that is the other's body's.
                int first = !over ? Half : c[0] < 'e' ? 9 : 1, top = !over ? 0 : first - 1;
                for (int y = first; y < high; y++)
                    for (int x = 0; x < Tile; x++)
                    {
                        int sx = at % 16 * Tile + (turned ? Tile - 1 - x : x), sy = (over ? OverAt : 0) + at / 16 * high + (turned ? high - 1 - y : y);
                        put(col * Tile + x, top + y - first, sx, sy, turned);
                    }
            }
            return px;
        }
    }
}
