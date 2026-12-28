using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Torchship
{
    /// <summary>
    /// A kind of nav console of ours: every figure that sets one kind apart from another. A console with another number of
    /// panels is one more line in ConsoleModel.Kinds; nothing else counts panels.
    /// </summary>
    internal sealed class ConsoleKind
    {
        /// <summary>In every name, in place of the stock "StationNav": ItmTsStationNav2Loose. The pictures' names too.</summary>
        internal readonly string Name;
        internal readonly string Called, Short, Desc;
        internal readonly int Panels, RackW, RackH;
        /// <summary>Tiles across, seats side by side in them. It is as deep as the stock console, which is 3 across with one seat.</summary>
        internal readonly int Wide, Seats;
        internal readonly double Price, Mass;
        /// <summary>What it draws, as a multiple of the stock console's power.</summary>
        internal readonly double Power;
        /// <summary>How many the Polaris trader has: the chance, then the number ("1.0x0-2" is always one or two). Null if it sells none.</summary>
        internal readonly string Stock;
        /// <summary>The size its modules are drawn at, in percent of their own. Under 100, more of them fit on a panel, and the player can choose the size.</summary>
        internal readonly int Drawn;
        /// <summary>Of Polaris's make, as the stock console is, or another maker's.</summary>
        internal readonly bool Polaris;
        /// <summary>It has pictures of its wear, which it wears through to while it works; one without wears through to its broken picture.</summary>
        internal readonly bool HasWorn;

        internal ConsoleKind(string name, string called, string shortly, int panels, int wide, int seats, int rackW, int rackH, double price, double mass, double power, string stock, string desc, int drawn = 100, bool polaris = true, bool hasWorn = false)
        {
            Name = name; Called = called; Short = shortly; Panels = panels; Wide = wide; Seats = seats; RackW = rackW; RackH = rackH; Price = price; Mass = mass; Power = power; Stock = stock; Desc = desc; Drawn = drawn; Polaris = polaris; HasWorn = hasWorn;
        }

        /// <summary>The condition every form of it carries, by which stock jobs leave it alone and the game code knows it.</summary>
        internal string Mark { get { return "Is" + Name; } }
        internal string Def(string form) { return "Itm" + Name + form; }
        /// <summary>With two seats, each has actions of its own: walking up to use the console there, and sitting down.</summary>
        internal string UseAction(int seat) { return "GUI" + Name + ConsoleModel.Side(seat); }
        internal string SitAction(int seat) { return UseAction(seat) + "Sit"; }
        /// <summary>A damaged one is worth the same share of a whole one as the stock console's is.</summary>
        internal double DamagedPrice(double stock, double stockDamaged) { return stock > 0.0 ? Math.Round(Price * stockDamaged / stock) : Price; }
    }

    /// <summary>
    /// Which chip is on which panel of a console of ours, and where: the rules alone, with nothing of the game in them. A chip is
    /// on one panel or loose in the rack (panel 0). A panel holds one chip of a kind at most. Panels count from 1.
    /// </summary>
    internal static class ConsoleModel
    {
        /// <summary>
        /// The author's to change: panels, tiles, seats, rack, price, mass, power and shop stock, all here. The tandem's
        /// figures are placeholders, but for its power, which is the author's.
        /// </summary>
        internal static readonly ConsoleKind[] Kinds =
        {
            new ConsoleKind("TsStationNav2", "Two-Panel Nav Console", "2-Panel Nav", panels: 2, wide: 3, seats: 1, rackW: 8, rackH: 4, price: 38000.0, mass: 650.0, power: 1.25, stock: AvailabilityModel.PolarisTwoPanel,
                desc: "A nav console with two full panels at one station, and one of them in view at a time. The screen's left and right arrows, the ones that lead to comms, go from one to the other. "
                    + "Its rack takes 32 modules. A module is on one panel or the other, or loose in the rack: to have the map on both takes two map modules. "
                    + "It comes without modules. New ones wait in the edit tray until they are mounted. "
                    + "Each panel can be given a name, on the plate at the top left, while the tray is open. It draws 2.5 kW, a quarter more than a standard nav console."),
            new ConsoleKind("TsStationNavTandem", "Tandem Nav Console", "Tandem Nav", panels: 4, wide: 5, seats: 2, rackW: 8, rackH: 8, price: 72000.0, mass: 1150.0, power: 2.0, stock: AvailabilityModel.PolarisTandem,
                desc: "A nav console for two, side by side at one desk with one screen between them. Two people can use it at once, a pilot and a gunner for example, or one can take the controls while the other stands watch in the left seat. "
                    + "It has four full panels, one of them in view at a time. The screen's left and right arrows, the ones that lead to comms, go along them. "
                    + "Its rack takes 64 modules. A module is on one panel, or loose in the rack. It comes without modules. New ones wait in the edit tray until they are mounted. "
                    + "Each panel can be given a name, on the plate at the top left, while the tray is open. It draws 4 kW, twice what a standard nav console does."),
            // The author's: "a single panel console that is just... bigger. Zoomed out, you can fit more modules. Not Polaris."
            new ConsoleKind("TsStationNavWide", "Zhuangzi Wide Nav Console", "Wide Nav", panels: 1, wide: 3, seats: 1, rackW: 7, rackH: 4, price: 26000.0, mass: 560.0, power: 1.375, stock: null, drawn: 80, polaris: false, hasWorn: true,
                desc: "A nav console by Zhuangzi with one wide panel. Modules are drawn on it at four fifths of their usual size, so more of them are in view at once than on a standard nav console. "
                    + "It is Polaris-compatible and takes standard Polaris navigation modules. Its rack takes 28. "
                    + "It comes without modules. New ones wait in the edit tray until they are mounted. It draws 2.75 kW, over a third more than a standard nav console."),
        };

        internal const string FirstLayout = "NavModConfig";     // the game's own layout map: panel 1
        internal const string StateMap = "TsConsole";       // the panels' names
        /// <summary>In the state map of a console a ship was made with, until it is first opened: its modules are still to be put in their places.</summary>
        internal const string Found = "found";
        /// <summary>In the state map of a console whose modules are drawn small: the size, in percent, that its layouts were made at.</summary>
        internal const string DrawnAt = "drawn";
        internal const string ChipMap = "TsPanel", ChipConsole = "console", ChipPanel = "panel";

        /// <summary>The panel a console opens on, beside Comms.</summary>
        internal const int First = 1;
        /// <summary>To the right of the first panel is the game's Comms screen.</summary>
        internal const int Comms = 0;

        /// <summary>
        /// Where the game's screen switch leads from a panel. They stand in a line: ... 3, 2, 1, Comms. On the last there is
        /// nothing further left, and it stays.
        /// </summary>
        internal static int Step(int panel, bool left, int panels) { return left ? Math.Min(panel + 1, panels) : panel - 1; }

        // ---------------------------------------------------------------- the seats

        /// <summary>
        /// The seats of a console with two. The left has the game's own names for its points, "use" to stand behind it and
        /// "sit" in it, so the watch, which goes by them, is kept there. The right has "use2" and "sit2".
        /// </summary>
        internal const int Left = 1, Right = 2;
        internal const string Stand = "use", Sit = "sit";
        internal static string Point(string point, int seat) { return seat == Left ? point : point + Write(seat); }
        internal static string Side(int seat) { return seat == Left ? "Left" : "Right"; }

        /// <summary>In a seat, or as near as makes no difference: tiles.</summary>
        private const double InIt = 0.4;
        /// <summary>Whether a person this far from a seat is in it.</summary>
        internal static bool In(double away) { return away < InIt; }

        /// <summary>
        /// Who has a seat, going by how far each of these is from it, so far as one of them is concerned: null when it is
        /// free for them, or theirs already. It goes by where people are, not what they are doing: a watchkeeper has the
        /// seat between two stints as well.
        /// </summary>
        internal static T Holder<T>(IEnumerable<T> people, T me, Func<T, double> away) where T : class
        {
            if (In(away(me))) return null;
            foreach (T p in people) if (!ReferenceEquals(p, null) && !ReferenceEquals(p, me) && In(away(p))) return p;
            return null;
        }

        private const int SeatApart = 32;       // pixels, as they are drawn

        /// <summary>
        /// The stock form's map points ("sit,0,-10"), with a pair for each seat, evenly spaced about the middle, and the
        /// rest left in the middle. A form nobody sits at keeps its own.
        /// </summary>
        internal static string[] Points(string[] stock, int seats)
        {
            if (stock == null || seats < 2 || !Array.Exists(stock, p => p.StartsWith(Sit + ",", StringComparison.Ordinal))) return stock;
            List<string> points = new List<string>();
            foreach (string line in stock)
            {
                string[] p = line.Split(',');
                if (p.Length != 3 || p[0] != Sit && p[0] != Stand) { points.Add(line); continue; }
                double x = double.Parse(p[1], CultureInfo.InvariantCulture);
                for (int s = 1; s <= seats; s++) points.Add(Point(p[0], s) + "," + (x + (s - (seats + 1) / 2.0) * SeatApart).ToString("0.##", CultureInfo.InvariantCulture) + "," + p[2]);
            }
            return points.ToArray();
        }

        /// <summary>A list of tiles, row by row, made wider by repeating its middle column.</summary>
        internal static string[] Widen(string[] tiles, int cols, int by)
        {
            List<string> wide = new List<string>();
            for (int i = 0; i < tiles.Length; i++)
                for (int n = i % cols == cols / 2 ? by : 0; n >= 0; n--) wide.Add(tiles[i]);
            return wide.ToArray();
        }

        /// <summary>Which seat someone is at, in it or behind it: the nearest. Given the distance to a seat's points.</summary>
        internal static int SeatOf(int seats, Func<string, double> away)
        {
            int best = Left;
            double least = double.MaxValue;
            for (int s = 1; s <= seats; s++)
            {
                double d = Math.Min(away(Point(Sit, s)), away(Point(Stand, s)));
                if (d < least) { least = d; best = s; }
            }
            return best;
        }

        internal enum WatchSeat { Free, MoveOver, Refused }

        /// <summary>
        /// Someone comes to stand watch. The left seat is theirs: whoever is using the console from it moves over to the
        /// right. With both seats taken, or someone in the left who is not using the console, there is no watch here.
        /// </summary>
        internal static WatchSeat ForWatch(bool leftTaken, bool leftUsing, bool rightTaken)
        {
            return !leftTaken ? WatchSeat.Free : leftUsing && !rightTaken ? WatchSeat.MoveOver : WatchSeat.Refused;
        }

        internal const int NameLength = 16;

        /// <summary>What a panel is called, from the console's state map.</summary>
        internal static string Name(IDictionary<string, string> state, int panel)
        {
            string n;
            n = state != null && state.TryGetValue("name" + Write(panel), out n) ? Clean(n) : "";
            return n.Length > 0 ? n : "Panel " + Write(panel);
        }

        /// <summary>Names a panel. With nothing left to call it by, or its usual name, it goes back to that.</summary>
        internal static void Rename(IDictionary<string, string> state, int panel, string text)
        {
            string key = "name" + Write(panel), n = Clean(text);
            state.Remove(key);
            if (n.Length > 0 && n != Name(state, panel)) state[key] = n;
        }

        /// <summary>A name as typed, without what the game's labels would read as an instruction (tags, backslash codes) or cannot show.</summary>
        internal static string Clean(string text)
        {
            StringBuilder kept = new StringBuilder();
            foreach (char c in text ?? "")
                if (c != '<' && c != '>' && c != '\\' && !char.IsControl(c) && !char.IsSurrogate(c) && char.GetUnicodeCategory(c) != UnicodeCategory.Format) kept.Append(c);
            string n = kept.ToString().Trim();
            return n.Length > NameLength ? n.Substring(0, NameLength).TrimEnd() : n;
        }

        /// <summary>A panel number as written, or what to take it for when it is not one of this console's.</summary>
        internal static int Panel(string text, int panels, int otherwise)
        {
            int n;
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n >= 1 && n <= panels ? n : otherwise;
        }
        internal static string Write(int panel) { return panel.ToString(CultureInfo.InvariantCulture); }

        /// <summary>The console's property map that holds a panel's layout: module name to a rectangle.</summary>
        internal static string LayoutMap(int panel) { return panel == 1 ? FirstLayout : "TsNavModConfig" + Write(panel); }

        /// <summary>A place on a panel, as the game writes it: left, bottom, right and top as shares of the panel.</summary>
        internal static bool Rect(string text, float[] into)
        {
            string[] parts = string.IsNullOrEmpty(text) ? null : text.Split('|');
            if (parts == null || parts.Length != 4) return false;
            for (int i = 0; i < 4; i++)
                if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out into[i])) return false;
            return true;
        }
        internal static string Rect(double left, double bottom, double right, double top)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            return left.ToString("f2", c) + "|" + bottom.ToString("f2", c) + "|" + right.ToString("f2", c) + "|" + top.ToString("f2", c);
        }

        // ---------------------------------------------------------------- modules drawn small

        /// <summary>
        /// The sizes a wide console's modules can be drawn at, in percent. The game keeps places to a hundredth of a panel.
        /// Every stock module is a whole number of hundredths across at 80 and at 100; at 90 a few are rounded up half a hundredth.
        /// </summary>
        internal static readonly int[] Sizes = { 80, 90, 100 };

        /// <summary>
        /// How far across or up a module is when drawn at this size, in hundredths of a panel, from what it is on a stock
        /// console. Always worked out from that, never from the size it was last saved with, so it cannot creep.
        /// </summary>
        internal static int Small(int stock, int percent) { return Math.Max(1, (stock * percent + 50) / 100); }

        /// <summary>A module's place on a panel in whole hundredths, by its lower left corner, and its size on a stock console.</summary>
        internal sealed class Spot
        {
            internal string Kind;
            internal int X, Y, W, H;
            internal bool Over(Spot o, int percent)
            {
                return X < o.X + Small(o.W, percent) && o.X < X + Small(W, percent) && Y < o.Y + Small(o.H, percent) && o.Y < Y + Small(H, percent);
            }
        }

        /// <summary>
        /// Where a module is, from its saved place and its usual one on a stock console, which gives its size. One with no
        /// usual place is as large as it was saved. Null when it has no place.
        /// </summary>
        internal static Spot At(string module, string place, string usual, int percent)
        {
            float[] at = new float[4], like = new float[4];
            if (!Rect(place, at)) return null;
            bool known = Rect(usual, like) && like[2] > like[0] && like[3] > like[1];
            return new Spot
            {
                Kind = module, X = Hundredths(at[0]), Y = Hundredths(at[1]),
                W = known ? Hundredths(like[2] - like[0]) : Hundredths((at[2] - at[0]) * 100f / percent),
                H = known ? Hundredths(like[3] - like[1]) : Hundredths((at[3] - at[1]) * 100f / percent),
            };
        }
        private static int Hundredths(float share) { return (int)Math.Round(share * 100.0); }

        internal static string Write(Spot s, int percent)
        {
            return Rect(s.X / 100.0, s.Y / 100.0, (s.X + Small(s.W, percent)) / 100.0, (s.Y + Small(s.H, percent)) / 100.0);
        }

        /// <summary>
        /// A layout made at one size, laid out again at another. Each module goes where it was in proportion, moved aside just
        /// enough that whatever was beside, above or below it still is. Drawn smaller there is always room for that. Drawn
        /// larger there may not be: then the smallest of those in the way comes off and goes to the nearest free place, or with
        /// none is left out, for the tray. None overlaps another or leaves the panel.
        /// </summary>
        internal static List<Spot> LayAgain(IEnumerable<Spot> layout, int was, int now)
        {
            List<Spot> order = new List<Spot>(layout), laid = null;
            Comparison<Spot> bySize = (a, b) => a.W * a.H != b.W * b.H ? b.W * b.H - a.W * a.H : a.Y != b.Y ? a.Y - b.Y : a.X != b.X ? a.X - b.X : string.CompareOrdinal(a.Kind, b.Kind);
            order.Sort(bySize);
            List<Spot> off = new List<Spot>();
            while (laid == null)
            {
                int[] x, y;
                HashSet<int> tight = new HashSet<int>();
                Along(order, was, now, true, out x, tight);
                Along(order, was, now, false, out y, tight);
                if (tight.Count > 0)
                {
                    int least = tight.Max();
                    off.Add(order[least]);
                    order.RemoveAt(least);
                    continue;
                }
                laid = new List<Spot>();
                for (int i = 0; i < order.Count; i++) laid.Add(new Spot { Kind = order[i].Kind, X = x[i], Y = y[i], W = order[i].W, H = order[i].H });
            }
            off.Sort(bySize);
            foreach (Spot s in off)
            {
                Spot best = Nearest(s, laid, was, now);
                if (best != null) laid.Add(best);
            }
            return laid;
        }

        private static int Scaled(int at, int was, int now) { return (at * now + was / 2) / was; }

        /// <summary>
        /// Where each module goes across the panel, or up it. Two that stood apart stay so, in the direction they were
        /// further apart. The ones there is no room for are added to "tight", by their place in the list.
        /// </summary>
        private static void Along(List<Spot> all, int was, int now, bool across, out int[] at, HashSet<int> tight)
        {
            int n = all.Count;
            Func<Spot, bool, int> from = (s, x) => x ? s.X : s.Y;
            Func<Spot, bool, int> length = (s, x) => x ? s.W : s.H;
            Func<Spot, Spot, bool, int> gap = (a, b, x) => from(b, x) - from(a, x) - Small(length(a, x), was);
            Func<int, int, bool> before = (a, b) => gap(all[a], all[b], across) >= 0 && gap(all[a], all[b], across) >= Math.Max(gap(all[a], all[b], !across), gap(all[b], all[a], !across)) + (across ? 0 : 1);
            int[] order = new int[n], size = new int[n], first = new int[n], last = new int[n];
            for (int i = 0; i < n; i++) { order[i] = i; size[i] = Small(length(all[i], across), now); last[i] = 100 - size[i]; }
            Array.Sort(order, (a, b) => from(all[a], across) != from(all[b], across) ? from(all[a], across) - from(all[b], across) : a - b);
            for (int j = 0; j < n; j++) for (int i = 0; i < j; i++) if (before(order[i], order[j])) first[order[j]] = Math.Max(first[order[j]], first[order[i]] + size[order[i]]);
            for (int i = n - 1; i >= 0; i--) for (int j = i + 1; j < n; j++) if (before(order[i], order[j])) last[order[i]] = Math.Min(last[order[i]], last[order[j]] - size[order[i]]);
            at = new int[n];
            for (int j = 0; j < n; j++)
            {
                int b = order[j], least = 0;
                if (first[b] > last[b]) tight.Add(b);
                for (int i = 0; i < j; i++) if (before(order[i], b)) least = Math.Max(least, at[order[i]] + size[order[i]]);
                at[b] = Math.Max(least, Math.Min(last[b], Scaled(from(all[b], across), was, now)));
            }
        }

        private static Spot Nearest(Spot s, List<Spot> laid, int was, int now)
        {
            int right = 100 - Small(s.W, now), top = 100 - Small(s.H, now), toX = Scaled(s.X, was, now), toY = Scaled(s.Y, was, now), least = int.MaxValue;
            Spot best = null;
            for (int y = 0; y <= top; y++)
                for (int x = 0; x <= right; x++)
                {
                    int away = (x - toX) * (x - toX) + (y - toY) * (y - toY);
                    if (away >= least) continue;
                    Spot at = new Spot { Kind = s.Kind, X = x, Y = y, W = s.W, H = s.H };
                    if (laid.Exists(o => o.Over(at, now))) continue;
                    best = at;
                    least = away;
                }
            return best;
        }

        /// <summary>One chip in the rack.</summary>
        internal sealed class Chip
        {
            /// <summary>Its module's name, undamaged ("NavModMap"): two chips of a kind have the same.</summary>
            internal string Kind;
            internal bool Damaged;
            /// <summary>The panel it is on; 0 is loose.</summary>
            internal int Panel;
        }

        /// <summary>
        /// Puts right what the chips say of themselves. A chip stays where it says it is if that panel has a place for its
        /// kind (placed); where two claim one place the undamaged one keeps it. Every other chip is loose. None is added or
        /// dropped.
        /// </summary>
        internal static void Settle(IList<Chip> chips, int panels, Func<int, string, bool> placed)
        {
            Dictionary<string, Chip> holds = new Dictionary<string, Chip>(StringComparer.Ordinal);
            foreach (Chip c in chips)
            {
                if (c.Panel < 1 || c.Panel > panels || !placed(c.Panel, c.Kind)) { c.Panel = 0; continue; }
                string place = Write(c.Panel) + "|" + c.Kind;
                Chip had;
                if (!holds.TryGetValue(place, out had)) holds[place] = c;
                else if (had.Damaged && !c.Damaged) { had.Panel = 0; holds[place] = c; }
                else c.Panel = 0;
            }
        }

        /// <summary>
        /// The chips the game is to know of while a panel is in view, in order: those on it, then the loose ones, undamaged
        /// first. Never one on another panel. The game keeps one chip a name, and a damaged chip's name is its own, so of
        /// several loose alike the tray shows one; the rest follow as it is used.
        /// </summary>
        internal static List<Chip> InView(IList<Chip> chips, int panel)
        {
            List<Chip> seen = new List<Chip>();
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            for (int pass = 0; pass < 3; pass++)
                foreach (Chip c in chips)
                    if ((pass == 0 ? c.Panel == panel : c.Panel == 0 && c.Damaged == (pass == 2)) && names.Add((c.Damaged ? "d|" : "|") + c.Kind)) seen.Add(c);
            return seen;
        }

        /// <summary>The modules that do something for the ship without being pressed (OutOfView), so are needed on whichever panel they are.</summary>
        internal static readonly string[] Working = { "NavModCoursePlot", "NavModMooringControl", "NavModWeaponsMFD", "NavModTorchDrive" };

        /// <summary>The working modules mounted on the panels out of view, one of a kind. A damaged one does nothing, wherever it is.</summary>
        internal static List<Chip> Elsewhere(IList<Chip> chips, int panel)
        {
            List<Chip> away = new List<Chip>();
            foreach (Chip c in chips)
                if (c.Panel != 0 && c.Panel != panel && !c.Damaged && Array.IndexOf(Working, c.Kind) >= 0 && !away.Exists(o => o.Kind == c.Kind)) away.Add(c);
            return away;
        }

        /// <summary>
        /// When the edit tray closes: of the chips now showing on the panel, the ones that stay. A whole and a damaged one of
        /// a kind can both have been dropped on it; the whole one stays and the other goes back to the tray.
        /// </summary>
        internal static HashSet<Chip> Keep(IList<Chip> showing)
        {
            HashSet<Chip> kept = new HashSet<Chip>();
            HashSet<string> kinds = new HashSet<string>(StringComparer.Ordinal);
            for (int pass = 0; pass < 2; pass++)
                foreach (Chip c in showing)
                    if (c.Damaged == (pass == 1) && kinds.Add(c.Kind)) kept.Add(c);
            return kept;
        }
    }

    /// <summary>
    /// The engage switch of a Course Plot out of view. As the module does at every update, it follows the autopilot; and if
    /// the console's entry has gone to "off" since it was last seen on, with the course still being flown, the controls have
    /// been taken by hand. What it finds the first time it looks says nothing, for the entry may be an old one.
    /// </summary>
    internal sealed class HiddenCourse
    {
        private bool on;

        internal void Forget() { on = false; }

        /// <summary>True, once, when the course is to be given up. Otherwise the entry is to be made to agree with the autopilot.</summary>
        internal bool Taken(bool? entry, bool flying)
        {
            bool taken = on && flying && entry == false;
            on = flying && !taken;
            return taken;
        }
    }

    /// <summary>What a torch drive module out of view would have warned of: its own tests, on what it last saw.</summary>
    internal sealed class HiddenTorch
    {
        [Flags]
        internal enum Cut { None = 0, NoWake = 1, Safety = 2 }

        private bool burning, safe;

        internal void Forget() { burning = safe = false; }

        internal Cut See(double cycle, bool safety, bool noWake)
        {
            Cut why = Cut.None;
            if (burning && cycle == 0.0) why = (noWake ? Cut.NoWake : Cut.None) | (safe ? Cut.None : Cut.Safety);
            if (safe && !safety && noWake) why |= Cut.NoWake;
            burning = cycle != 0.0; safe = safety;
            return why;
        }
    }
}
