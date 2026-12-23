using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LitJson;
using Torchship;

// The swap of stock wall coolers when a ship is spawned (Torchship/Torch/MigrationModel.cs, compiled straight in here).
//   1 Every stock ship template that has a stock cooler, as tools/migration_check.py found them: where the swap puts the new
//     parts. The tool then checks each answer by its own copy of the game's rules.
//   2 When a ship is gone over: save load, arrival, new game, respawn, a bought ship, and when not.
//   3 All or nothing: a swap that fails at any step is put back, step by step, down to the marks on the tiles.
// Not reached here: the game's own Ship.InitShip, AddCO and RemoveCO, which need Unity.
internal static class MigrationTests
{
    private static int passed, failed;

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) { passed++; Console.WriteLine("  pass  " + name); }
        else { failed++; Console.WriteLine("  FAIL  " + name + (detail == null ? "" : ": " + detail)); }
    }

    private static double Num(JsonData d) { return d.IsInt ? (int)d : d.IsLong ? (long)d : (double)d; }

    private static MigrationModel.Spot Spot(double x, double y, int turn)
    {
        return new MigrationModel.Spot { X = x, Y = y, RightX = turn == 0 ? 1 : turn == 180 ? -1 : 0, RightY = turn == 90 ? 1 : turn == 270 ? -1 : 0 };
    }

    // ---------------------------------------------------------------- the stock ships

    private static void Stock(string from, string to)
    {
        JsonData ships = JsonMapper.ToObject(File.ReadAllText(from));
        List<object> answers = new List<object>();
        for (int s = 0; s < ships.Count; s++)
            for (int i = 0; i < ships[s]["coolers"].Count; i++)
            {
                JsonData old = ships[s]["coolers"][i];
                MigrationModel.Spot at = Spot(Num(old["x"]), Num(old["y"]), (int)old["turn"]), cooler = MigrationModel.Inward(at), radiator = MigrationModel.Outward(at);
                answers.Add(new Dictionary<string, object> { { "ship", (string)ships[s]["name"] }, { "n", (int)old["n"] }, { "cooler", new[] { cooler.X, cooler.Y, cooler.Turn } }, { "radiator", new[] { radiator.X, radiator.Y, radiator.Turn } } });
            }
        File.WriteAllText(to, JsonMapper.ToJson(answers));
        Check("every template's stock coolers placed", answers.Count > 300, answers.Count.ToString());
    }

    // ---------------------------------------------------------------- which ships, and when

    private sealed class Craft { internal string Name; internal int State; internal bool Destroyed, RoomsToDo; }      // State: the game's None, Shallow, Edit, Full

    /// <summary>The game on paper: InitShip as the mod's patch on it sees it, and the mod's own turn once a frame.</summary>
    private sealed class Game
    {
        internal readonly MigrationModel.Arrivals<Craft> Waiting = new MigrationModel.Arrivals<Craft>();
        internal bool Playing;
        internal Craft Init(Craft c, int to)
        {
            int was = c.State;
            if (to > was) c.State = to;             // InitShip returns at once if the ship is that far already
            Waiting.Spawned(c, was >= 3, c.State >= 3);
            return c;
        }
        internal string Frame()
        {
            List<Craft> now = Waiting.Ready(Playing, c => c.Destroyed || c.State < 3, c => c.RoomsToDo);
            return now == null ? "" : string.Join(",", now.Select(c => c.Name).ToArray());
        }
    }

    private static void Triggers()
    {
        Console.WriteLine("When a ship is gone over");
        Game g = new Game();
        g.Init(new Craft { Name = "own" }, 3);
        g.Init(new Craft { Name = "station" }, 3);
        g.Init(new Craft { Name = "far" }, 1);
        string early = g.Frame();
        g.Playing = true;
        string first = g.Frame();
        Check("save load: nothing until the load is finished, then every ship spawned whole, once; not one far away", early == "" && first == "own,station" && g.Frame() == "" && !g.Waiting.Any, early + "|" + first);

        Craft far = new Craft { Name = "arrival" };
        g.Init(far, 1);
        string shallow = g.Frame();
        g.Init(far, 3);
        Check("arrival: a ship is gone over when it is spawned whole", shallow == "" && g.Frame() == "arrival");
        g.Init(far, 3);
        g.Init(far, 1);
        Check("asked for again while it is there: not gone over again", g.Frame() == "" && !g.Waiting.Any);
        far.Destroyed = true;
        g.Init(new Craft { Name = "arrival" }, 3);
        Check("respawn: gone, and made anew under the same registration, it is gone over again", g.Frame() == "arrival");
        g.Init(new Craft { Name = "bought" }, 3);
        Check("bought: a ship delivered from a template is gone over when it is spawned", g.Frame() == "bought");

        Craft busy = g.Init(new Craft { Name = "rooms", RoomsToDo = true }, 3);
        string waits = g.Frame();
        busy.RoomsToDo = false;
        Check("a ship whose rooms are not worked out waits for them", waits == "" && g.Frame() == "rooms");
        Craft lost = g.Init(new Craft { Name = "lost", RoomsToDo = true }, 3);
        g.Frame();
        lost.Destroyed = true;
        Check("one that is gone before its turn is dropped", g.Frame() == "" && !g.Waiting.Any);

        Game started = new Game();
        started.Init(new Craft { Name = "first ship" }, 3);
        started.Init(new Craft { Name = "home station" }, 3);
        string making = started.Frame();
        started.Playing = true;
        Check("new game: the first ships are gone over once play begins", making == "" && started.Frame() == "first ship,home station");
        started.Init(new Craft { Name = "in the editor" }, 3);
        started.Waiting.Forget();
        Check("the ship editor: nothing is kept for later", started.Frame() == "" && !started.Waiting.Any);
    }

    // ---------------------------------------------------------------- all or nothing

    private static void AllOrNothing()
    {
        Console.WriteLine("A swap that fails half way");
        // The wall tiles 0 to 3 and the fins' outside them, a stock cooler in the middle two and another fitting over its end fin; what each part marks.
        Dictionary<string, string[]> marks = new Dictionary<string, string[]>
        {
            { "old", new[] { "1 IsFixture", "2 IsFixture", "fin 0", "fin 1", "fin 2", "fin 3" } }, { "other", new[] { "3 IsFixture", "fin 3 IsFixture" } }, { "cooler", new[] { "1 IsFixture", "2 IsFixture", "1 cooler", "2 cooler" } },
            { "radiator", new[] { "1 IsFixture", "2 IsFixture", "1 root", "2 root", "fin 0", "fin 1", "fin 2", "fin 3" } },
        };
        // The four steps of Migration.Swap on a ship on paper. Each step fails in turn, before and after it has done its work.
        for (int step = -1; step < 4; step++)
            for (int late = 0; late < (step < 0 ? 1 : 2); late++)
            {
                HashSet<string> ship = new HashSet<string>();
                Dictionary<string, int> tiles = new Dictionary<string, int>();
                Action<string, int> put = (part, sign) =>
                {
                    if (sign > 0 ? !ship.Add(part) : !ship.Remove(part)) return;
                    foreach (string m in marks[part]) { int n; tiles.TryGetValue(m, out n); tiles[m] = n + sign; }
                };
                Func<string> now = () => string.Join(",", ship.OrderBy(s => s).ToArray()) + " " + string.Join(",", tiles.Where(t => t.Value != 0).OrderBy(t => t.Key).Select(t => t.Key + "x" + t.Value).ToArray());
                put("old", 1);
                put("other", 1);
                string before = now(), id = "old";
                int at = step, undoTrouble = 0, begun = 0;
                Func<int, Action, Action> act = (n, a) => () => { begun++; if (n == at && late == 0) throw new Exception("forced"); a(); if (n == at) throw new Exception("forced"); };
                Exception came = null;
                try
                {
                    MigrationModel.Run(new[]
                    {
                        new MigrationModel.Step(act(0, () => put("old", -1)), () => put("old", 1)),
                        new MigrationModel.Step(act(1, () => put("radiator", 1)), () => put("radiator", -1)),
                        new MigrationModel.Step(act(2, () => id = "cooler"), () => id = "old"),
                        new MigrationModel.Step(act(3, () => put("cooler", 1)), () => put("cooler", -1)),
                    }, e => undoTrouble++);
                }
                catch (Exception e) { came = e; }
                if (step >= 0) { Check("step " + (step + 1) + " fails " + (late == 0 ? "before" : "after") + " its work: the old cooler, whole, every tile as it was, and nothing new", came != null && came.Message == "forced" && now() == before && id == "old" && undoTrouble == 0 && begun == step + 1, now()); continue; }
                Check("nothing fails: the new parts, one id", came == null && string.Join(",", ship.OrderBy(s => s).ToArray()) == "cooler,other,radiator" && id == "cooler", now());
                Check("only the fin the other fitting stands on counts as overlapped", MigrationModel.OnFin(tiles["fin 3 IsFixture"], 0, 0, tiles["fin 3"]) && !MigrationModel.OnFin(0, 0, 0, tiles["fin 0"]) && MigrationModel.Others(tiles["1 IsFixture"], 1, 1) == 0 && MigrationModel.Others(tiles["2 IsFixture"], 1, 1) == 0);
                Check("a second part hung on a fin's tile, a wall there or anything that blocks it counts too", MigrationModel.OnFin(0, 0, 0, 2) && MigrationModel.OnFin(0, 0, 1, 1) && MigrationModel.OnFin(0, 1, 0, 1));
                put("other", -1);
                bool stand = new[] { 0, 1, 2, 3 }.All(i => tiles["fin " + i] == 1) && new[] { 1, 2 }.All(i => tiles[i + " IsFixture"] == 2 && tiles[i + " root"] == 1) && tiles["3 IsFixture"] == 0 && tiles["fin 3 IsFixture"] == 0;
                put("other", 1);
                put("radiator", -1);
                Check("taking the other fitting out leaves the radiator's marks; taking the radiator out leaves its", stand && tiles["3 IsFixture"] == 1 && tiles["fin 3 IsFixture"] == 1 && tiles["1 IsFixture"] == 1 && tiles["fin 3"] == 0);
            }
        List<string> done = new List<string>();
        int trouble = 0;
        try
        {
            MigrationModel.Run(new[]
            {
                new MigrationModel.Step(() => { }, () => done.Add("first")),
                new MigrationModel.Step(() => { }, () => { throw new Exception("cannot be put back"); }),
                new MigrationModel.Step(() => { throw new Exception("forced"); }, null),
            }, e => trouble++);
        }
        catch (Exception) { done.Add("told"); }
        Check("one step that cannot be put back does not stop the others, and is reported", trouble == 1 && string.Join(",", done.ToArray()) == "first,told");
    }

    private static int Main(string[] args)
    {
        if (args.Length < 2) { Console.WriteLine("usage: migration-tests.exe <ships.json> <answers.json>"); return 2; }
        Console.WriteLine("Stock coolers swapped where they stand: every stock ship that has one");
        Stock(args[0], args[1]);
        Triggers();
        AllOrNothing();
        Console.WriteLine();
        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
