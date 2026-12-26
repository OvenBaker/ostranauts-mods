using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Torchship
{
    /// <summary>
    /// A kind of nav console with more than one panel: every figure that sets one kind apart from another. A console with
    /// another number of panels is one more line in ConsoleModel.Kinds; nothing else counts panels.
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
        /// <summary>How many a shop that sells them has: the chance, then the number ("1.0x0-2" is always one or two).</summary>
        internal readonly string Stock;

        internal ConsoleKind(string name, string called, string shortly, int panels, int wide, int seats, int rackW, int rackH, double price, double mass, double power, string stock, string desc)
        {
            Name = name; Called = called; Short = shortly; Panels = panels; Wide = wide; Seats = seats; RackW = rackW; RackH = rackH; Price = price; Mass = mass; Power = power; Stock = stock; Desc = desc;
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
    /// Which chip is on which panel of a console with several: the rules alone, with nothing of the game in them. A chip is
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
        };

        internal const string FirstLayout = "NavModConfig";     // the game's own layout map: panel 1
        internal const string StateMap = "TsConsole";       // the panels' names
        /// <summary>In the state map of a console a ship was made with, until it is first opened: its modules are still to be put in their places.</summary>
        internal const string Found = "found";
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
