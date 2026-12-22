using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LitJson;
using Torchship;

// The swap of stock wall coolers when a save is loaded (Torchship/Torch/MigrationModel.cs, compiled straight in here).
//   1 Every stock ship template that has a stock cooler, laid out by tools/migration_check.py: where the swap puts the new
//     parts, or why it leaves the old one. The tool then checks each answer by its own copy of the game's rules.
//   2 Every reason to leave one, on small plans.
//   3 All or nothing: a swap that fails at any step is put back, step by step.
// The parts' tiles, sockets and points are as the mod itself reads them from the game's data (ShipTests writes them).
// Not reached here: the moment of loading, and the game's own Ship.AddCO, RemoveCO and CheckFit, which need Unity.
internal static class MigrationTests
{
    private static int passed, failed;
    private static Dictionary<string, MigrationModel.Shape> shapes;

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) { passed++; Console.WriteLine("  pass  " + name); }
        else { failed++; Console.WriteLine("  FAIL  " + name + (detail == null ? "" : ": " + detail)); }
    }

    private static string[][] Lists(JsonData d) { return Enumerable.Range(0, d.Count).Select(i => Enumerable.Range(0, d[i].Count).Select(j => (string)d[i][j]).ToArray()).ToArray(); }
    private static double Num(JsonData d) { return d.IsInt ? (int)d : d.IsLong ? (long)d : (double)d; }

    /// <summary>A ship on paper: what each tile has, its airtight room and its power net.</summary>
    private sealed class Paper : MigrationModel.Deck
    {
        private static readonly string[] Solid = { "IsWall", "IsPortal", "IsObstruction", "IsFixture", "IsFloor", "IsSubTile" };
        internal readonly Dictionary<CoolantModel.Cell, Dictionary<string, double>> Conds = new Dictionary<CoolantModel.Cell, Dictionary<string, double>>();
        internal readonly Dictionary<CoolantModel.Cell, string> Rooms = new Dictionary<CoolantModel.Cell, string>();
        internal readonly Dictionary<CoolantModel.Cell, int> Nets = new Dictionary<CoolantModel.Cell, int>();
        internal readonly HashSet<int> Supply = new HashSet<int>();

        internal override bool Exists(int x, int y) { return Solid.Any(c => Amount(x, y, c) > 0.0); }
        internal override double Amount(int x, int y, string cond)
        {
            Dictionary<string, double> at;
            double n;
            return Conds.TryGetValue(new CoolantModel.Cell(x, y), out at) && at.TryGetValue(cond, out n) ? n : 0.0;
        }
        internal override object Room(int x, int y) { string r; return Rooms.TryGetValue(new CoolantModel.Cell(x, y), out r) ? r : null; }
        internal override bool Live(int x, int y) { int n; return Nets.TryGetValue(new CoolantModel.Cell(x, y), out n) && (Supply.Count == 0 || Supply.Contains(n)); }

        internal void Add(int x, int y, string cond, double n)
        {
            CoolantModel.Cell c = new CoolantModel.Cell(x, y);
            if (!Conds.ContainsKey(c)) Conds[c] = new Dictionary<string, double>();
            Conds[c][cond] = Amount(x, y, cond) + n;
        }

        internal void Put(MigrationModel.Shape s, MigrationModel.Spot at, int sign)
        {
            for (int i = 0; i < s.Adds.Length; i++)
            {
                double right = i % s.W - 0.5 * (s.W - 1), up = 0.5 * (s.H - 1) - i / s.W;
                foreach (string c in s.Adds[i]) Add((int)Math.Round(at.X + right * at.RightX - up * at.RightY), (int)Math.Round(at.Y + right * at.RightY + up * at.RightX), c, sign);
            }
        }

        /// <summary>As Migration.Deck does: the old cooler's own supplies are the ones that count, if it has any.</summary>
        internal void Supplied(MigrationModel.Shape old, MigrationModel.Spot at)
        {
            Supply.Clear();
            for (int i = 0; i < old.Power.Length; i += 2)
            {
                double right = old.Power[i] / 16.0, up = old.Power[i + 1] / 16.0;
                int n;
                if (Nets.TryGetValue(new CoolantModel.Cell((int)Math.Round(at.X + right * at.RightX - up * at.RightY), (int)Math.Round(at.Y + right * at.RightY + up * at.RightX)), out n)) Supply.Add(n);
            }
        }
    }

    private static MigrationModel.Spot Spot(double x, double y, int turn)
    {
        return new MigrationModel.Spot { X = x, Y = y, RightX = turn == 0 ? 1 : turn == 180 ? -1 : 0, RightY = turn == 90 ? 1 : turn == 270 ? -1 : 0 };
    }

    private static List<MigrationModel.Spot> Places(Paper ship, MigrationModel.Spot at, string form, IEnumerable<MigrationModel.Spot> toCome, out MigrationModel.Spot radiator, out string why)
    {
        MigrationModel.Shape old = shapes["ItmCooler01" + form];
        ship.Supplied(old, at);
        return MigrationModel.Places(ship, old, at, shapes["ItmTsRadiator5w450"], 1, shapes["ItmTsCoolerStd" + form], toCome, out radiator, out why);
    }

    // ---------------------------------------------------------------- the stock ships

    private static void Stock(string from, string to)
    {
        JsonData ships = JsonMapper.ToObject(File.ReadAllText(from));
        List<object> answers = new List<object>();
        Dictionary<string, int> count = new Dictionary<string, int>();
        int coolers = 0;
        for (int s = 0; s < ships.Count; s++)
        {
            Paper ship = new Paper();
            JsonData tiles = ships[s]["tiles"];
            for (int i = 0; i < tiles.Count; i++)
            {
                int x = (int)tiles[i][0], y = (int)tiles[i][1];
                CoolantModel.Cell c = new CoolantModel.Cell(x, y);
                foreach (string cond in ((System.Collections.IDictionary)tiles[i][2]).Keys) ship.Add(x, y, cond, Num(tiles[i][2][cond]));
                if ((int)tiles[i][3] >= 0) ship.Rooms[c] = string.Intern("room " + (int)tiles[i][3]);     // one object a room, as in the game
                if ((int)tiles[i][4] >= 0) ship.Nets[c] = (int)tiles[i][4];
            }
            JsonData old = ships[s]["coolers"];
            for (int i = 0; i < old.Count; i++)         // in the order the mod takes them: from the bottom up, then left to right
            {
                coolers++;
                MigrationModel.Spot at = Spot(Num(old[i]["x"]), Num(old[i]["y"]), (int)old[i]["turn"]), radiator;
                string form = (string)old[i]["form"], why;
                List<MigrationModel.Spot> places = Places(ship, at, form, Enumerable.Range(i + 1, old.Count - i - 1).Select(j => Spot(Num(old[j]["x"]), Num(old[j]["y"]), (int)old[j]["turn"])).ToArray(), out radiator, out why);
                count[why ?? "swapped"] = (count.ContainsKey(why ?? "swapped") ? count[why ?? "swapped"] : 0) + 1;
                Dictionary<string, object> a = new Dictionary<string, object> { { "ship", (string)ships[s]["name"] }, { "n", (int)old[i]["n"] }, { "why", why } };
                if (why == null)
                {
                    a["radiator"] = new[] { radiator.X, radiator.Y, radiator.Turn };
                    a["cooler"] = new[] { places[0].X, places[0].Y, places[0].Turn };
                    a["length"] = places[0].Length;
                    a["live"] = places[0].Live;
                    a["places"] = places.Count;
                    ship.Put(shapes["ItmCooler01" + form], at, -1);
                    ship.Put(shapes["ItmTsRadiator5w450"], radiator, 1);
                    ship.Put(shapes["ItmTsCoolerStd" + form], places[0], 1);
                }
                answers.Add(a);
            }
        }
        File.WriteAllText(to, JsonMapper.ToJson(answers));
        Console.WriteLine("  " + coolers + " stock coolers on " + ships.Count + " templates: " + string.Join("; ", count.OrderByDescending(c => c.Value).Select(c => c.Value + " " + c.Key).ToArray()));
        Check("every one is swapped or left for a reason", coolers > 300 && count.ContainsKey("swapped"));
    }

    // ---------------------------------------------------------------- small plans

    /// <summary>
    /// # wall, D door, . sealed deck, blank space. The stock cooler stands in the top wall with its radiator outside,
    /// its middle at 4.5 and its radiator over columns 3 to 6. Every wall has power, unless net says otherwise.
    /// </summary>
    private static Paper Plan(string[] rows, Func<int, int, bool> net, bool breached)
    {
        Paper p = new Paper();
        for (int r = 0; r < rows.Length; r++)
            for (int x = 0; x < rows[r].Length; x++)
            {
                char c = rows[r][x];
                if (c == ' ') continue;
                p.Add(x, -r, "IsFloor", 1.0);
                p.Add(x, -r, "IsFloorSealed", 1.0);
                if (c == '#' || c == 'D') p.Add(x, -r, "IsWall", 1.0);
                if (c == 'D') p.Add(x, -r, "IsPortal", 1.0);
                if (c == 'x') { p.Add(x, -r, "IsObstruction", 1.0); p.Add(x, -r, "IsFixture", 1.0); }
                if (c == '#' && net(x, -r)) p.Nets[new CoolantModel.Cell(x, -r)] = 1;
                if ((c == '.' || c == 'x') && !breached) p.Rooms[new CoolantModel.Cell(x, -r)] = "room";
            }
        return p;
    }

    private static readonly string[] Box =
    {
        "               ",
        " ############  ",
        " #..........#  ",
        " #..........#  ",
        " #..........#  ",
        " ############  ",
    };

    private static string Answer(string[] rows, Func<int, int, bool> net = null, bool breached = false, Action<Paper> more = null, params MigrationModel.Spot[] toCome)
    {
        Paper p = Plan(rows, net ?? ((x, y) => true), breached);
        MigrationModel.Spot at = Spot(4.5, -1.0, 0), radiator;
        p.Put(shapes["ItmCooler01On"], at, 1);
        if (more != null) more(p);
        string why;
        List<MigrationModel.Spot> places = Places(p, at, "On", toCome, out radiator, out why);
        return why ?? "radiator " + radiator.X + "," + radiator.Y + " cooler " + places[0].X + "," + places[0].Y + " turned " + places[0].Turn + ", " + places[0].Length + " tiles" + (places[0].Live ? "" : ", no power");
    }

    private static void Same(string name, string got, string want) { Check(name + ": " + want, got == want, "got " + got); }

    private static void Reasons()
    {
        Console.WriteLine("When a cooler is left as it is");
        Func<int, int, bool> own = (x, y) => y == -1 && x > 2 && x < 7;             // the wall the old one stands in, and no more
        Same("a room with free walls", Answer(Box), "radiator 4.5,-0.5 cooler 1.5,-1 turned 0, 1 tiles");
        Same("power only further along", Answer(Box, (x, y) => own(x, y) || y == -1 && x > 8), "radiator 4.5,-0.5 cooler 9.5,-1 turned 0, 3 tiles");
        Same("power only in the end wall", Answer(Box, (x, y) => own(x, y) || x == 12), "radiator 4.5,-0.5 cooler 12,-1.5 turned 270, 6 tiles");
        Same("power nowhere else", Answer(Box, own), MigrationModel.NoPower);
        Same("the old one had none: any wall will do", Answer(Box, (x, y) => false), "radiator 4.5,-0.5 cooler 1.5,-1 turned 0, 1 tiles, no power");
        Same("the old one had none: one with power is still preferred", Answer(Box, (x, y) => y == -1 && x > 8), "radiator 4.5,-0.5 cooler 9.5,-1 turned 0, 3 tiles");
        Same("a different supply does not count", Answer(Box, own, false, p => { for (int x = 7; x < 11; x++) p.Nets[new CoolantModel.Cell(x, -1)] = 2; }), MigrationModel.NoPower);
        Same("room is left for the next stock cooler's radiator", Answer(Box, (x, y) => own(x, y) || x > 6, false, null, Spot(9.5, -1.0, 0)), "radiator 4.5,-0.5 cooler 12,-1.5 turned 270, 6 tiles");
        Same("a room open to space", Answer(Box, null, true), MigrationModel.NoRoom);
        Same("something stands where the radiator's end would go", Answer(Box, null, false, p => p.Add(6, -1, "IsFixture", 1.0)), MigrationModel.NoRadiator);
        string[] cut = { "               ", " #D####D#####  ", " #..........#  ", " #..........#  ", " #..........#  ", " ############  " };
        Same("doors on both sides stop the coolant", Answer(cut), MigrationModel.NoWall);
        string[] crowded = { "               ", " ############  ", " #xxxxxxxxxx#  ", " #x........x#  ", " #x........x#  ", " #xxxxxxxxxx#  ", " ############  " };
        Same("nowhere to stand in front of it", Answer(crowded), MigrationModel.NoWall);
        string[] far = { "                 ", " ########        ", "        #        " };
        Same("the only free walls face away from its room", Answer(far, null, false, p => { p.Rooms.Clear(); p.Rooms[new CoolantModel.Cell(5, -3)] = "room"; p.Add(5, -3, "IsFloor", 1.0); }), MigrationModel.NoWall);
    }

    // ---------------------------------------------------------------- all or nothing

    private static void AllOrNothing()
    {
        Console.WriteLine("A swap that fails half way");
        // The four steps of Migration.Swap on a ship on paper. Each step fails in turn, before and after it has done its work.
        for (int step = -1; step < 4; step++)
            for (int late = 0; late < (step < 0 ? 1 : 2); late++)
            {
                HashSet<string> ship = new HashSet<string> { "old", "wall" };
                Dictionary<string, string> ids = new Dictionary<string, string> { { "id", "old" } };
                string[] on = new string[4];
                int at = step;
                Func<int, Action, Action> act = (n, a) => () => { on[n] = "begun"; if (n == at && late == 0) throw new Exception("forced"); a(); if (n == at) throw new Exception("forced"); };
                Exception came = null;
                int undoTrouble = 0;
                try
                {
                    MigrationModel.Run(new[]
                    {
                        new MigrationModel.Step(act(0, () => ship.Remove("old")), () => ship.Add("old")),
                        new MigrationModel.Step(act(1, () => ship.Add("radiator")), () => ship.Remove("radiator")),
                        new MigrationModel.Step(act(2, () => ids["id"] = "cooler"), () => ids["id"] = "old"),
                        new MigrationModel.Step(act(3, () => ship.Add("cooler")), () => ship.Remove("cooler")),
                    }, e => undoTrouble++);
                }
                catch (Exception e) { came = e; }
                string now = string.Join(",", ship.OrderBy(s => s).ToArray()) + " id=" + ids["id"];
                if (step < 0) Check("nothing fails: the new parts, one id", came == null && now == "cooler,radiator,wall id=cooler", now);
                else Check("step " + (step + 1) + " fails " + (late == 0 ? "before" : "after") + " its work: the old cooler, whole, and nothing new", came != null && came.Message == "forced" && now == "old,wall id=old" && undoTrouble == 0 && on.Count(o => o != null) == step + 1, now);
            }
        List<string> put = new List<string>();
        int trouble = 0;
        try
        {
            MigrationModel.Run(new[]
            {
                new MigrationModel.Step(() => { }, () => put.Add("first")),
                new MigrationModel.Step(() => { }, () => { throw new Exception("cannot be put back"); }),
                new MigrationModel.Step(() => { throw new Exception("forced"); }, null),
            }, e => trouble++);
        }
        catch (Exception) { put.Add("told"); }
        Check("one step that cannot be put back does not stop the others, and is reported", trouble == 1 && string.Join(",", put.ToArray()) == "first,told");
    }

    private static int Main(string[] args)
    {
        if (args.Length < 3) { Console.WriteLine("usage: migration-tests.exe <shapes.json> <ships.json> <answers.json>"); return 2; }
        shapes = new Dictionary<string, MigrationModel.Shape>();
        JsonData all = JsonMapper.ToObject(File.ReadAllText(args[0]));
        foreach (string name in ((System.Collections.IDictionary)all).Keys)
        {
            JsonData d = all[name];
            shapes[name] = new MigrationModel.Shape { W = (int)d["W"], H = (int)d["H"], Adds = Lists(d["Adds"]), Needs = Lists(d["Needs"]), Forbids = Lists(d["Forbids"]), UseX = (int)d["UseX"], UseY = (int)d["UseY"], Power = Enumerable.Range(0, d["Power"].Count).Select(i => (int)d["Power"][i]).ToArray() };
        }
        Console.WriteLine("Stock coolers swapped on load: every stock ship that has one");
        Stock(args[1], args[2]);
        Reasons();
        AllOrNothing();
        Console.WriteLine();
        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
