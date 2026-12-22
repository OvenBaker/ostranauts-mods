// The hoses' pure model (Torchship/Torch/HoseModel.cs). Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Torchship;

internal static partial class TorchTests
{
    /// <summary>A small floor plan for the path checks: '.' floor, '#' wall, 'D' door, 'B' bottle (each its own),
    /// 'T' one tank over every 'T', 'P' a pump or other fixed thing, 'H' a fitting head, 'V' a vent target, ' ' no
    /// floor, '|' floor of a second room. Row 0 is the top (north); the first end's tile is given in plan coordinates.</summary>
    private sealed class Plan
    {
        private readonly string[] rows;
        private readonly int ax, ay;
        private readonly object roomA = new object(), roomB = new object(), tank = new object();
        private readonly Dictionary<long, object> bottles = new Dictionary<long, object>();
        internal readonly HashSet<long> HoseMiddle = new HashSet<long>(), HoseEnd = new HashSet<long>();
        internal Plan(int ax, int ay, params string[] rows) { this.rows = rows; this.ax = ax; this.ay = ay; }
        internal static long K(int x, int y) { return ((long)x << 32) ^ (uint)y; }
        /// <summary>The spot at an offset from the first end (x east, y north).</summary>
        internal HoseModel.Spot At(int dx, int dy)
        {
            int x = ax + dx, y = ay - dy;
            HoseModel.Spot s = new HoseModel.Spot();
            if (y < 0 || y >= rows.Length || x < 0 || x >= rows[y].Length) return s;
            char c = rows[y][x];
            s.Floor = c != ' ';
            s.Wall = c == '#';
            s.Portal = c == 'D';
            s.Room = c == '|' ? roomB : c == '#' || c == 'D' || c == ' ' ? null : roomA;
            s.Fixed = c == 'B' || c == 'T' || c == 'P';
            if (c == 'B') { object b; if (!bottles.TryGetValue(K(x, y), out b)) bottles[K(x, y)] = b = new object(); s.Vessel = b; }
            if (c == 'T') s.Vessel = tank;
            s.Head = c == 'H';
            s.Vent = c == 'V';
            s.HoseMiddle = HoseMiddle.Contains(K(dx, dy));
            s.HoseEnd = HoseEnd.Contains(K(dx, dy));
            return s;
        }
    }

    private static List<int> Steps(string s)
    {
        List<int> d = new List<int>();
        foreach (char c in s) d.Add("ENWS".IndexOf(c));
        return d;
    }

    private static string Check(HoseLength len, Plan p, string steps, bool complete = true)
    {
        return HoseModel.Check(len, Steps(steps), p.At, complete);
    }

    private static void HoseModelChecks()
    {
        Console.WriteLine("Hoses: lengths, colours and names");
        True("short 1 to 5 steps, medium 3 to 8, long 6 to 11 (the author's lengths and least lengths)",
            HoseModel.Short.Min == 1 && HoseModel.Short.Max == 5 && HoseModel.Medium.Min == 3 && HoseModel.Medium.Max == 8 && HoseModel.Long.Min == 6 && HoseModel.Long.Max == 11);
        True("six colours from the art sheet, each its own stock", HoseModel.Colours.Length == 6 && HoseModel.Colours.Select(c => c.Key).Distinct().Count() == 6);
        True("safety orange is ff8238", HoseModel.Colours[0].R == 0xff && HoseModel.Colours[0].G == 0x82 && HoseModel.Colours[0].B == 0x38);
        bool names = true;
        foreach (HoseLength l in HoseModel.Lengths)
            foreach (HoseColour c in HoseModel.Colours)
                foreach (string f in HoseModel.Forms)
                {
                    HoseLength l2; HoseColour c2; string f2;
                    if (!HoseModel.Parse(HoseModel.Def(l, c, f), out l2, out c2, out f2) || l2 != l || c2 != c || f2 != f) names = false;
                }
        True("every name (" + HoseModel.Lengths.Length * HoseModel.Colours.Length * 4 + ") reads back as its length, colour and form", names);
        HoseLength xl; HoseColour xc; string xf;
        True("other names are not hoses (ItmTsHoseEnd, ItmTsHoseShortPurple, ItmTsHoseShortOrangeOff)",
            !HoseModel.Parse("ItmTsHoseEnd", out xl, out xc, out xf) && !HoseModel.Parse("ItmTsHoseShortPurple", out xl, out xc, out xf) && !HoseModel.Parse("ItmTsHoseShortOrangeOff", out xl, out xc, out xf));
        True("fitted and damaged forms are laid; coils are not", HoseModel.Laid("") && HoseModel.Laid("Dmg") && !HoseModel.Laid("Loose") && !HoseModel.Laid("DmgLoose"));

        Console.WriteLine("Hoses: the path as one number, through a save");
        List<int> path = Steps("EESSE");
        double code = HoseModel.Encode(path);
        True("EESSE encodes and decodes", HoseModel.Decode(code).SequenceEqual(path));
        List<int> longest = Steps("EEESSWWWSEE");
        double big = HoseModel.Encode(longest);
        True("eleven steps stay below 4^12 (" + big.ToString(CultureInfo.InvariantCulture) + ")", big < Math.Pow(4, 12) && HoseModel.Decode(big).SequenceEqual(longest));
        True("twelve steps, an empty path and a step that is not a direction encode to nothing",
            HoseModel.Encode(Steps("EEEEEEEEEEEE")) == 0 && HoseModel.Encode(new List<int>()) == 0 && HoseModel.Encode(new List<int> { 4 }) == 0);
        True("nothing, a fraction and the bare sentinel decode to no path", HoseModel.Decode(0) == null && HoseModel.Decode(1) == null && HoseModel.Decode(21.5) == null);
        // The game writes a condition as "Name=1.0x" + the amount (a double, the current culture) and reads it back with
        // double.TryParse (Loot.ParseCondEquation). Every path round-trips in any culture, decimal comma included.
        bool trip = true;
        CultureInfo was = Thread.CurrentThread.CurrentCulture;
        try
        {
            foreach (string culture in new[] { "", "de-DE", "fr-FR", "en-US" })
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);
                foreach (string s in new[] { "E", "S", "EESSE", "NNNWWWSSSEE", "EEESSWWWSEE", "WNWNWNWNWNW" })
                {
                    double c = HoseModel.Encode(Steps(s));
                    string line = "StatTsHosePath=1.0x" + c;
                    double back;
                    if (!double.TryParse(line.Substring(line.IndexOf('x') + 1), out back) || back != c || !HoseModel.Decode(back).SequenceEqual(Steps(s))) trip = false;
                    double order = 1234567.0;
                    double oback;
                    if (!double.TryParse(("x" + order).Substring(1), out oback) || oback != order) trip = false;
                }
            }
        }
        finally { Thread.CurrentThread.CurrentCulture = was; }
        True("a path and a placement number survive the save's text form in four cultures", trip);
        True("the path is kept relative to the hose's rotation: turned with the ship and back it is the same",
            HoseModel.Turn(HoseModel.Turn(path, 1), -1).SequenceEqual(path) && HoseModel.Turn(path, 4).SequenceEqual(path));
        True("a ship turned clockwise turns every step clockwise (E to S)", HoseModel.Turn(Steps("EN"), -1).SequenceEqual(Steps("SE")));
        True("angles to quarter turns: 0, 90, 180, -90, 270, 359.6", HoseModel.Quarter(0) == 0 && HoseModel.Quarter(90) == 1 && HoseModel.Quarter(180) == 2 && HoseModel.Quarter(-90) == 3 && HoseModel.Quarter(270) == 3 && HoseModel.Quarter(359.6) == 0);
        // Laid: the world steps, the end's rotation chosen so its fitting faces the path, and the steps kept relative to it.
        bool facing = true;
        foreach (int first in new[] { 0, 1, 2, 3 })
        {
            int q = HoseModel.FacingFirst(first);
            List<int> world = new List<int> { first, (first + 1) & 3 };
            List<int> local = HoseModel.Turn(world, -q);
            if (local[0] != HoseModel.W || !HoseModel.Turn(local, q).SequenceEqual(world)) facing = false;
        }
        True("whichever way it starts, the first end is turned so the path leaves its west side, and the steps come back", facing);

        Console.WriteLine("Hoses: where a path may go");
        Plan open = new Plan(1, 1,
            "##########",
            "#B.....P.#",
            "#..H.....#",
            "#...V....#",
            "#.......B#",
            "######D###");
        True("a bottle to free floor, short, 1 step", Check(HoseModel.Short, open, "E") == null);
        True("bottle to bottle round the fittings, long, 10 steps", Check(HoseModel.Long, open, "SSSEEEEEEE") == null);
        True("too short for its kind: a medium over 2 steps", Check(HoseModel.Medium, open, "EE") != null && Check(HoseModel.Medium, open, "EEE") == null);
        True("too long for its kind: a short over 6 steps", Check(HoseModel.Short, open, "EEEEEE") != null && Check(HoseModel.Short, open, "EEEEE") == null);
        True("never a long hose over 12", Check(HoseModel.Long, open, "EEEEEESSSWWW") != null);
        True("not through a wall", Check(HoseModel.Short, open, "N") != null && Check(HoseModel.Short, open, "WE") != null);
        True("not across itself", Check(HoseModel.Medium, open, "SENW") != null);
        True("not across a fitting head or a vent target", Check(HoseModel.Short, open, "SEEE") != null && Check(HoseModel.Medium, open, "SSEEEE") != null);
        True("not across a pump or a bottle between its ends", Check(HoseModel.Long, open, "EEEEEEEE") != null && Check(HoseModel.Long, open, "SSSEEEEEEEN") != null);
        True("an end goes on free floor or a bottle, not on a pump's tile", Check(HoseModel.Long, open, "EEEEEE") != null);
        Plan door = new Plan(2, 1,
            "#####",
            "#B..#",
            "#...D",
            "#...#",
            "##D##",
            "#|||#");
        True("not through a door into the next room", Check(HoseModel.Short, door, "SSSS") != null && Check(HoseModel.Short, door, "SS") == null);
        Plan rooms = new Plan(0, 0, "..|||");
        True("not from one room's floor into another's", Check(HoseModel.Short, rooms, "EE") != null && Check(HoseModel.Short, rooms, "E") == null);
        Plan tank = new Plan(1, 0, "TT..", "TT..");
        True("not both ends on one tank", Check(HoseModel.Short, tank, "W") != null && Check(HoseModel.Short, tank, "E") == null);
        Plan cross = new Plan(0, 1, ".....", ".....", ".....");
        cross.HoseMiddle.Add(Plan.K(2, 0));
        True("it may cross another hose's middle", Check(HoseModel.Short, cross, "EEEE") == null);
        True("  but not end on it", Check(HoseModel.Short, cross, "EE") != null);
        cross.HoseEnd.Add(Plan.K(3, 0));
        True("it may not cross or share another hose's end", Check(HoseModel.Short, cross, "EEEE") != null && Check(HoseModel.Short, cross, "EEE") != null);
        True("while being laid, a path may be short of its least length", Check(HoseModel.Long, open, "EE", false) == null && Check(HoseModel.Long, open, "EE") != null);
        True("  and may stop on a bottle, but not go past it", Check(HoseModel.Long, open, "SSSEEEEEEE", false) == null && Check(HoseModel.Long, open, "SSSEEEEEEEN", false) != null);
        Plan past = new Plan(0, 0, ".B..");
        True("  (a bottle between: refused)", Check(HoseModel.Short, past, "E", false) == null && Check(HoseModel.Short, past, "EE", false) != null);
        Plan nofloor = new Plan(0, 0, ".. ..");
        True("not over a gap in the floor", Check(HoseModel.Short, nofloor, "EEE") != null);

        Console.WriteLine("Hoses: what a laid hose keeps off its tiles, and lifting it");
        True("a pump, a wall or any equipment is refused on its middle tiles", HoseModel.Blocks(HoseModel.Role.Middle, true, false) && HoseModel.Blocks(HoseModel.Role.Middle, true, true));
        True("a bottle may stand under an end; nothing else may", !HoseModel.Blocks(HoseModel.Role.End, true, true) && HoseModel.Blocks(HoseModel.Role.End, true, false));
        True("loose things lie anywhere", !HoseModel.Blocks(HoseModel.Role.Middle, false, false) && !HoseModel.Blocks(HoseModel.Role.End, false, false));
        True("other tiles are free", !HoseModel.Blocks(HoseModel.Role.None, true, false));
        HoseModel.Layout<string> lay = new HoseModel.Layout<string>();
        lay.Add("green", new[] { 10, 11, 12, 13, 14 });
        lay.Add("red", new[] { 2, 7, 12, 17 });
        True("two hoses cross at tile 12: it is a middle of both", lay.RoleAt(12) == HoseModel.Role.Middle);
        True("their ends are ends, other tiles nothing", lay.RoleAt(10) == HoseModel.Role.End && lay.RoleAt(17) == HoseModel.Role.End && lay.RoleAt(99) == HoseModel.Role.None);
        True("each end presents the other: red's end 2 to 17 and back", lay.Far("red", 2) == 17 && lay.Far("red", 17) == 2 && lay.Far("red", 12) == -1);
        HoseModel.Layout<string> lifted = new HoseModel.Layout<string>();
        lifted.Add("green", new[] { 10, 11, 12, 13, 14 });
        True("red lifted: every one of its tiles is free again, green's still held", new[] { 2, 7, 17 }.All(t => lifted.RoleAt(t) == HoseModel.Role.None) && lifted.RoleAt(12) == HoseModel.Role.Middle && lifted.Count == 1);
        HoseModel.Layout<string> none = new HoseModel.Layout<string>();
        none.Add("ghost", new[] { 5 });
        True("a hose with no path takes up no tiles (one that lost it would block nothing)", none.Count == 0 && none.RoleAt(5) == HoseModel.Role.None);

        Console.WriteLine("Hoses: stacking in placement order");
        True("the next hose is laid after the latest (1, 2, 7 laid: 8)", HoseModel.NextOrder(new[] { 1.0, 2.0, 7.0 }) == 8.0 && HoseModel.NextOrder(new double[0]) == 1.0);
        var orders = new Dictionary<string, double> { { "red", 5 }, { "green", 2 }, { "yellow", 9 }, { "charcoal", 2 } };
        var rank = HoseModel.Ranks(orders.Keys.ToList(), k => orders[k], k => k);
        True("ranks by placement: charcoal and green (2, tie by key), red (5), yellow (9)", rank["charcoal"] == 0 && rank["green"] == 1 && rank["red"] == 2 && rank["yellow"] == 3);
        True("a later hose is drawn above an earlier one", HoseModel.Depth(1, 4) > HoseModel.Depth(0, 4) && HoseModel.Depth(3, 4) > HoseModel.Depth(2, 4));
        True("all hoses lie above the floor (0.01) and below loose things (0.02), however many",
            new[] { 1, 2, 16, 40, 200 }.All(n => Enumerable.Range(0, n).All(r => HoseModel.Depth(r, n) > 0.01 && HoseModel.Depth(r, n) < 0.02)));
        True("their ends lie over a bottle (0.5) and under nothing of a head's", HoseModel.StubDepth > 0.5 && HoseModel.FittingDepth > HoseModel.StubDepth && HoseModel.BandDepth > HoseModel.FittingDepth);

        Console.WriteLine("Hoses: the pieces drawn");
        var ps = HoseModel.Pieces(Steps("EESSE"));
        True("EESSE: stub, straight, bend, straight, bend, stub",
            ps.Count == 6 && ps[0].Piece == HoseModel.Piece.Stub && ps[1].Piece == HoseModel.Piece.Straight && ps[2].Piece == HoseModel.Piece.Corner
            && ps[3].Piece == HoseModel.Piece.Straight && ps[4].Piece == HoseModel.Piece.Corner && ps[5].Piece == HoseModel.Piece.Stub);
        bool joined = true;
        foreach (string s in new[] { "E", "N", "W", "S", "EESSE", "NNWWSSSEEE", "ENWNENWNEN", "SWSWSWSWSWS" })
        {
            List<int> d = Steps(s);
            var drawn = HoseModel.Pieces(d);
            for (int i = 0; i < drawn.Count; i++)
            {
                HashSet<int> want = new HashSet<int>();
                if (i > 0) want.Add(HoseModel.Back(d[i - 1]));
                if (i < d.Count) want.Add(d[i]);
                HashSet<int> got = new HashSet<int>(HoseModel.Joins(drawn[i].Piece, drawn[i].Quarter));
                if (!want.SetEquals(got) || drawn[i].End != (i == 0 || i == d.Count)) joined = false;
            }
        }
        True("every piece of eight paths joins exactly its neighbours along the path", joined);
        True("the art's own turns: the bend joins west and south unturned, the stub points west", HoseModel.Joins(HoseModel.Piece.Corner, 0).OrderBy(x => x).SequenceEqual(new[] { 2, 3 }) && HoseModel.Joins(HoseModel.Piece.Stub, 0)[0] == HoseModel.W);

        Console.WriteLine("Hoses: what each end presents, and two bottles mixing");
        Dictionary<int, object> standing = new Dictionary<int, object>();
        object o2 = "O2 bottle", n2 = "N2 bottle";
        standing[10] = o2;
        Func<int, object> on = t => standing.ContainsKey(t) ? standing[t] : null;
        True("a pump's input at the far end (14) is given the bottle under the near end (10)", ReferenceEquals(HoseModel.Presented(14, 10, 14, on), o2));
        True("nothing is presented at the near end while the far end has no bottle", HoseModel.Presented(10, 10, 14, on) == null);
        standing[14] = n2;
        True("with a bottle under each end, each end presents the other's", ReferenceEquals(HoseModel.Presented(10, 10, 14, on), n2) && ReferenceEquals(HoseModel.Presented(14, 10, 14, on), o2));
        True("tiles between the ends present nothing", HoseModel.Presented(12, 10, 14, on) == null);
        FittingModel.Vessel a = Can("O2", 20000.0), b = Can("N2", 1000.0);
        double before = a.Total + b.Total, o2Before = a.Of("O2");
        for (int i = 0; i < 30; i++)
        {
            var change = FittingModel.Mix(new List<FittingModel.Vessel> { a, b }, FittingModel.Share(1.0, FittingModel.MixTau));
            foreach (var g in change[0]) a.Mols[g.Key] = a.Of(g.Key) + g.Value;
            foreach (var g in change[1]) b.Mols[g.Key] = b.Of(g.Key) + g.Value;
        }
        Near("two bottles on a hose settle to one pressure (kPa)", a.Pressure, b.Pressure, 1e-6);
        Near("  and one mixture (O2 share)", a.Of("O2") / a.Total, b.Of("O2") / b.Total, 1e-6);
        Near("  losing nothing", a.Total + b.Total, before, 1e-9);
        Near("  the oxygen shared out", a.Of("O2") + b.Of("O2"), o2Before, 1e-9);
        var once = FittingModel.Mix(new List<FittingModel.Vessel> { Can("O2", 20000.0), Can("N2", 1000.0) }, FittingModel.Share(1.0, FittingModel.MixTau));
        True("one second goes 1 - 1/e of the way, as a mixing coupler (MixTau 1 s)", Math.Abs(FittingModel.Share(1.0, FittingModel.MixTau) - (1 - Math.Exp(-1))) < 1e-12 && once[0].Values.Sum() < 0 && once[1].Values.Sum() > 0);

        Console.WriteLine("Hoses: the tint");
        string file; HoseColour col; double shade;
        True("ItmTsHoseStraightOrange.png is the straight piece in safety orange", HoseModel.Untint("ItmTsHoseStraightOrange.png", out file, out col, out shade) && file == "ItmTsHoseStraight" && col.Key == "Orange" && shade == 1.0);
        True("ItmTsHoseDmgLooseBlue is the coil in blue, darkened", HoseModel.Untint("ItmTsHoseDmgLooseBlue", out file, out col, out shade) && file == "ItmTsHoseLoose" && col.Key == "Blue" && shade == HoseModel.DamagedShade);
        True("the art files themselves and the fitting are not tinted", !HoseModel.Untint("ItmTsHoseStraight", out file, out col, out shade) && !HoseModel.Untint("ItmTsHoseEnd", out file, out col, out shade) && !HoseModel.Untint("ItmTsHoseStraightn", out file, out col, out shade));
        byte[] px = { 255, 255, 255, 255, 128, 128, 128, 200, 0, 0, 0, 0 };
        HoseModel.Tint(px, HoseModel.Colours[0], 1.0);
        True("white takes the colour, mid grey half of it, alpha kept", px[0] == 0xff && px[1] == 0x82 && px[2] == 0x38 && px[3] == 255 && px[4] == 128 && px[5] == 65 && px[6] == 28 && px[7] == 200 && px[11] == 0);
    }
}
