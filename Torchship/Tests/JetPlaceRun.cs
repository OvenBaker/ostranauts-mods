// Whether the electrojets go where their shapes say: the game's own Item.CheckFit, CondTrigger.Triggered, RotateTilesCW and line of
// sight (Visibility.IsCondOwnerLOSVisibleBlocks) on a small deck whose tiles carry the marks the game's own walls, floors and
// fixtures lay. Stood in for: laying a part's marks on the tiles under it (Ship.UpdateTiles, which finds them with a ray).
// Part of PeroxideRun, on its deck.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Ostranauts.Inventory;
using UnityEngine;

internal static partial class PeroxideRun
{
    /// <summary>The jets' shapes, written out again: o outside, w wall, r room, "." not its own; where power comes in; where it is worked from.</summary>
    private static readonly Dictionary<string, object[]> Shapes = new Dictionary<string, object[]>
    {
        { "Jiko", new object[] { "o/w/r", 0, 2, 0, 3 } }, { "SaettaNeedle", new object[] { ".o./.w./rrr/.r.", 1, 3, 1, 4 } }, { "SaettaSpike", new object[] { ".o./.w./.r./rrr", 1, 3, 1, 4 } },
        { "Serenade", new object[] { "oo/ww/rr/r./r.", 1, 2, 0, 5 } }, { "Nue", new object[] { "oo../orww/.wrr/.wr.", 2, 2, 3, 3 } }, { "NuePro", new object[] { "oo../orww/.wrr/.wr.", 2, 2, 3, 3 } },
        { "Shire", new object[] { "ooo/www/rrr/r../rrr", 2, 4, 2, 5 } }, { "PeroxideJet", new object[] { "oo/ww/rr", -1, -1, 1, 3 } },
    };

    private static int turned;              // the hull's, in quarters anticlockwise
    private static bool cut;                // the hull has a cut corner at the origin, for a corner jet

    /// <summary>Where a tile of the hull is on the deck: right along the wall, and up is outside.</summary>
    private static Vector2 Spot(double right, double up)
    {
        int c = turned == 0 ? 1 : turned == 2 ? -1 : 0, s = turned == 1 ? 1 : turned == 3 ? -1 : 0;
        return new Vector2((float)(50 + c * right - s * up), (float)(50 + s * right + c * up));
    }
    private static Tile At(double right, double up) { Vector2 v = Spot(right, up); return grid[Key(v.x, v.y)]; }

    private static void Stamp(Tile t, string loot, int sign)
    {
        foreach (string m in DataHandler.GetLoot(loot).GetLootNames())
        {
            Condition had;
            double n = (t.coProps.mapConds.TryGetValue(m, out had) ? had.fCount : 0.0) + sign;
            if (n > 0) t.coProps.mapConds[m] = Cond(m, n); else t.coProps.mapConds.Remove(m);
        }
        t.coProps = t.coProps;              // has it look at its marks again
    }

    /// <summary>A hull: a straight wall along up = 0 with a deck below it, or a cut corner whose two walls run right and down from the empty tile at 0, 0.</summary>
    private static void Hull(int quarter, bool corner)
    {
        turned = quarter; cut = corner;
        grid = new Dictionary<string, Tile>();
        CrewSim.blocks = new HashSet<Block>();
        for (int x = -9; x <= 12; x++)
            for (int y = -9; y <= 4; y++)
            {
                Tile t = Laid(); Vector2 v = Spot(x, y);
                t.tf = WatchTests.Alive<Transform>(); t.tf.position = v;
                grid[Key(v.x, v.y)] = t;
                bool wallHere = corner ? y == 0 && x >= 1 || x == 0 && y <= -1 : y == 0, deck = y < 0 && (!corner || x > 0);
                if (deck || wallHere) Stamp(t, "TILFloor", 1);
                if (wallHere) Wall(x, y);
            }
    }
    private static void Wall(int x, int y)
    {
        Stamp(At(x, y), "TILWallAdds", 1);
        Block b = WatchTests.Alive<Block>(); Vector2 v = Spot(x, y);
        b.x = v.x; b.y = v.y; b.rx = b.ry = 0.5f; WatchTests.Set(b, "tf", WatchTests.Alive<Transform>());
        CrewSim.blocks.Add(b);
    }

    /// <summary>A part's item, turned with the hull by the game's own turning of lists, and the tile of the hull its top left one goes on.</summary>
    private sealed class Laying { internal Item It; internal int W, H; internal double X, Y; internal string Name; }
    private static Laying Ready(string name, int left, int top)
    {
        JsonItemDef d = DataHandler.dictItemDefs[DataHandler.dictCOs[name].strItemDef];
        Item it = WatchTests.Alive<Item>();
        Func<string[], int, List<Loot>> loots = (l, wide) =>
        {
            List<Loot> all = l.Select(n => DataHandler.GetLoot(n)).ToList();
            for (int i = 0; i < (4 - turned) % 4; i++) { int deep = all.Count / wide; all = TileUtils.RotateTilesCW(all, wide); wide = deep; }
            return all;
        };
        int w = d.nCols, h = d.aSocketAdds.Length / w;
        it.aSocketAdds = loots(d.aSocketAdds, w); it.aSocketReqs = loots(d.aSocketReqs, w + 2); it.aSocketForbids = loots(d.aSocketForbids, w + 2);
        it.nWidthInTiles = turned % 2 == 0 ? w : h; it.nHeightInTiles = turned % 2 == 0 ? h : w;
        return new Laying { It = it, W = w, H = h, X = left + (w - 1) / 2.0, Y = top - (h - 1) / 2.0, Name = name };
    }
    private static bool Fits(Laying l) { return l.It.CheckFit(Spot(l.X, l.Y), ship); }
    /// <summary>Its marks on the tiles under it, or off them again, tile by tile as Ship.UpdateTiles goes over them.</summary>
    private static void Lay(Laying l, bool there)
    {
        Vector2 mid = Spot(l.X, l.Y);
        for (int i = 0; i < l.It.nHeightInTiles; i++)
            for (int j = 0; j < l.It.nWidthInTiles; j++)
                Stamp(grid[Key(mid.x - (l.It.nWidthInTiles / 2.0 - 0.5) + j, mid.y + (l.It.nHeightInTiles / 2.0 - 0.5) - i)], l.It.aSocketAdds[i * l.It.nWidthInTiles + j].strName, there ? 1 : -1);
    }

    private static void Placing()
    {
        Console.WriteLine("The electrojets' shapes, put in by the game's own placing");
        Afloat(20000.0);
        ship.aDocksys = new List<CondOwner>();
        if (GUIInventory.instance == null) GUIInventory.instance = WatchTests.Alive<GUIInventory>();
        Harmony stand = new Harmony("test.placing");
        foreach (System.Reflection.MethodInfo m in typeof(MathUtils).GetMethods(Any).Where(m => m.Name == "Rand" && m.ReturnType == typeof(double))) stand.Patch(m, new HarmonyMethod(typeof(PeroxideRun).GetMethod("Least", Any)));      // the marks are certain; the game rolls for them all the same
        stand.Patch(typeof(Ship).GetMethods(Any).Single(m => m.Name == "IsDocked"), new HarmonyMethod(typeof(PeroxideRun).GetMethod("NotDocked", Any)));
        stand.Patch(AccessTools.PropertyGetter(typeof(Transform), "parent"), new HarmonyMethod(typeof(PeroxideRun).GetMethod("NoParent", Any)));
        try { Shaped(); Nested(); Tanked(); Stood(); Extracted(); Scooped(); }
        finally { stand.UnpatchSelf(); grid = null; CrewSim.blocks = new HashSet<Block>(); }
    }
    private static bool Least(double __0, ref double __result) { __result = __0; return false; }
    private static bool NotDocked(ref bool __result) { __result = false; return false; }
    private static bool NoParent(ref Transform __result) { __result = null; return false; }

    /// <summary>The atmosphere scoop, whole and damaged, on open deck: four tiles by five through the deck, with the tile behind its control box kept clear.</summary>
    private static void Scooped()
    {
        foreach (string name in new[] { "ItmTsScoopOff", "ItmTsScoopDmg" })
        {
            List<string> wrong = new List<string>();
            for (int q = 0; q < 4; q++)
            {
                Hull(q, false);
                Laying scoop = Ready(name, 0, -3);
                if (!Fits(scoop)) wrong.Add("turned " + 90 * q + ": does not go on open deck");
                for (int x = -1; x <= 4; x++)
                    for (int y = -8; y <= -2; y++)
                    {
                        bool minds = x >= 0 && x <= 3 && y >= -7 && y <= -3 || x == 2 && y == -8;
                        Stamp(At(x, y), "TILFixtureAdds", 1);
                        if (Fits(scoop) == minds) wrong.Add("turned " + 90 * q + ": a fixture at " + x + "," + y + (minds ? " is not minded" : " keeps it out"));
                        Stamp(At(x, y), "TILFixtureAdds", -1);
                    }
                if (Fits(Ready(name, 0, 0))) wrong.Add("turned " + 90 * q + ": goes in the hull's wall");
            }
            Check(name + ": the game lets it be fitted on open deck, each way round, on its own twenty tiles and with the tile behind its control box clear", wrong.Count == 0, string.Join("; ", wrong.ToArray()));
        }
    }

    private static void Shaped()
    {
        const string Deck1 = "ItmTsPeroxideTank";      // a thing one tile big that wants a clear tile of floor
        foreach (KeyValuePair<string, object[]> s in Shapes)
        {
            string name = "ItmTs" + s.Key; string[] rows = ((string)s.Value[0]).Split('/');
            bool corner = rows[0].Length == 4;
            // The part's top left tile on the hull, so that its wall tiles come on the wall.
            int left = corner ? -1 : 0, top = 1, w = rows[0].Length, h = rows.Length;
            List<string> wrong = new List<string>(); int blocked = 0, free = 0, clear = 0;
            for (int q = 0; q < 4; q++)
            {
                Action<string, bool> must = (what, ok) => { if (!ok) wrong.Add("turned " + 90 * q + ": " + what); };
                Hull(q, corner);
                Laying jet = Ready(name, left, top);
                must("goes in", Fits(jet));
                for (int r = -1; r <= h; r++)
                    for (int c = -1; c <= w; c++)
                    {
                        char t = r < 0 || r >= h || c < 0 || c >= w ? '.' : rows[r][c];
                        Tile at = At(left + c, top - r);
                        if (at.IsWall && t == '.') continue;                                     // wall beside it, which is there already
                        bool beside = !corner && new[] { new[] { c - 1, r }, new[] { c + 1, r }, new[] { c, r + 1 } }.Any(n => n[1] == 0 && n[0] >= 0 && n[0] < w && rows[0][n[0]] == 'o');
                        Stamp(at, "TILFixtureAdds", 1);
                        bool fits = Fits(jet);
                        Stamp(at, "TILFixtureAdds", -1);
                        must("a fixture at " + c + "," + r + (fits ? " is not minded" : " keeps it out"), fits == (t == '.' && !beside));
                        if (t != '.') blocked++; else if (beside) clear++; else free++;
                    }
                // Its wall tiles have to be wall, and its others must not be.
                for (int r = 0; r < h; r++)
                    for (int c = 0; c < w; c++)
                    {
                        if (rows[r][c] == '.') continue;
                        Tile at = At(left + c, top - r); bool wallThere = rows[r][c] == 'w';
                        must("wall at " + c + "," + r, at.IsWall == wallThere);
                        Stamp(at, "TILWallAdds", wallThere ? -1 : 1);
                        must((wallThere ? "goes in without wall at " : "goes in over wall at ") + c + "," + r, !Fits(jet));
                        Stamp(at, "TILWallAdds", wallThere ? 1 : -1);
                    }
                Lay(jet, true);
                must("goes in twice", !Fits(jet));
                for (int r = 0; r < h; r++)
                    for (int c = 0; c < w; c++)
                    {
                        Tile at = At(left + c, top - r);
                        if (rows[r][c] == 'r') must("walkable at " + c + "," + r, !at.bPassable);
                        if (rows[r][c] == '.' && !at.IsWall) must("no way through " + c + "," + r, at.bPassable);
                        if (rows[r][c] == '.' && at.coProps.HasCond("IsFloor") && !at.IsWall) must("nothing can stand at " + c + "," + r, Fits(Ready(Deck1, left + c, top - r)));
                        if (rows[r][c] != '.') must("something can stand on " + c + "," + r, !Fits(Ready(Deck1, left + c, top - r)));
                    }
                // Worked from a clear tile, in reach and in sight of it by the game's own routine; power from a conduit under one of its own tiles, led in from there.
                CondOwner co = Part(name, Spot(jet.X, jet.Y).x, Spot(jet.X, jet.Y).y, q);
                Func<string, string> point = p => { Vector2 v = co.GetPos(p); return Key(v.x, v.y); };
                Func<int, int, string> tile = (c, r) => { Vector2 v = Spot(left + c, top - r); return Key(v.x, v.y); };
                int useX = (int)s.Value[3], useY = (int)s.Value[4];
                must("worked from " + point("use"), point("use") == tile(useX, useY) && At(left + useX, top - useY).bPassable);
                List<int[]> stands = new List<int[]> { new[] { useX, useY } };
                if (s.Key == "Shire") { stands.Add(new[] { 1, 3 }); stands.Add(new[] { 2, 3 }); }
                foreach (int[] p in stands) must("no work from " + p[0] + "," + p[1], At(left + p[0], top - p[1]).bPassable && Vector2.Distance(Spot(left + p[0], top - p[1]), co.GetPos("use")) <= 3f && Visibility.IsCondOwnerLOSVisibleBlocks(co, Spot(left + p[0], top - p[1])));
                if ((int)s.Value[1] >= 0)
                {
                    string[] sockets = DataHandler.dictPowerInfo[name.Substring(3)].aInputPts;
                    must("its power at " + point(sockets[0]), sockets.All(p => co.mapPoints.ContainsKey(p) && point(p) == tile((int)s.Value[1], (int)s.Value[2])));
                    for (int r = (int)s.Value[2]; r <= h; r++) must("no conduit at row " + r, Fits(Ready("ItmConduit00", left + (int)s.Value[1], top - r)));
                }
                else must("it has a socket", !co.mapPoints.Keys.Any(k => k.StartsWith("Power")));
                Lay(jet, false);
                must("not out again", Fits(jet));
            }
            Check(name + " (" + s.Value[0] + "), turned four ways: goes in; kept out by a fixture or the wrong wall on any of its " + blocked / 4 + " tiles; the " + free / 4 + " others in and round it are free, " + clear / 4 + " beside its exhaust only wanted clear; worked, seen and wired as drawn", wrong.Count == 0, string.Join("; ", wrong.Distinct().Take(8).ToArray()));
        }
    }

    /// <summary>Needles and spikes in turn along one wall, two tiles apart, in every order; each taken out and put back.</summary>
    private static void Nested()
    {
        string[] kinds = { "ItmTsSaettaNeedle", "ItmTsSaettaSpike" };
        List<int[]> orders = new List<int[]>();
        for (int n = 0; n < 256; n++) { int[] o = { n & 3, n >> 2 & 3, n >> 4 & 3, n >> 6 & 3 }; if (o.Distinct().Count() == 4) orders.Add(o); }
        List<string> wrong = new List<string>(); int tries = 0;
        for (int q = 0; q < 4; q++)
            for (int first = 0; first < 2; first++)
            {
                Hull(q, false);
                Laying[] row = Enumerable.Range(0, 4).Select(i => Ready(kinds[(i + first) % 2], 2 * i, 1)).ToArray();
                foreach (int[] o in orders)
                {
                    foreach (int i in o) { tries++; if (!Fits(row[i])) wrong.Add("turned " + 90 * q + ", order " + string.Join("", o.Select(x => x.ToString()).ToArray()) + ": number " + i); Lay(row[i], true); }
                    foreach (int i in o) { Lay(row[i], false); tries++; if (!Fits(row[i])) wrong.Add("turned " + 90 * q + ": number " + i + " back in"); Lay(row[i], true); }
                    foreach (int i in o) Lay(row[i], false);
                }
                foreach (Laying l in row) Lay(l, true);
                for (int i = 0; i < 4; i++)
                {
                    CondOwner co = Part(row[i].Name, Spot(row[i].X, row[i].Y).x, Spot(row[i].X, row[i].Y).y, q);
                    Vector2 use = co.GetPos("use");
                    if (!grid[Key(use.x, use.y)].bPassable || !Visibility.IsCondOwnerLOSVisibleBlocks(co, use)) wrong.Add("number " + i + " cannot be worked");
                }
                Laying alike = Ready(row[0].Name, 0, 1), near = Ready(row[0].Name, 2, 1);
                foreach (Laying l in row) Lay(l, false);
                Lay(alike, true);
                if (Fits(near)) wrong.Add("two of a kind two tiles apart");
                Laying other = Ready(row[1].Name, 1, 1);
                if (Fits(other)) wrong.Add("one of each a tile apart");
            }
        Check("four Saettas along a wall, needle and spike in turn, two tiles apart: all " + orders.Count + " orders, either kind first, all four ways round, and each out and in again beside the others (" + tries + " placings); each worked from below", wrong.Count == 0, string.Join("; ", wrong.Take(6).ToArray()));
        List<string> apart = new List<string>();
        foreach (string k in new[] { "Jiko", "PeroxideJet", "Serenade", "Shire" })
            for (int q = 0; q < 4; q++)
            {
                Hull(q, false); int wide = ((string)Shapes[k][0]).IndexOf('/');
                foreach (int i in new[] { 0, 2, 1 }) { Laying l = Ready("ItmTs" + k, i * wide, 1); if (!Fits(l)) apart.Add(k + " " + 90 * q); Lay(l, true); }
            }
        Check("the other straight jets go side by side along a wall with no tile between, the middle one last", apart.Count == 0, string.Join("; ", apart.ToArray()));
        Check("  two of a kind do not go that close, nor one of each a tile apart", !wrong.Any(x => x.StartsWith("two of") || x.StartsWith("one of")));
    }

    /// <summary>The standing heaters on the deck: r solid, b where a bottle stands, "." open; and the tile with the socket.</summary>
    private static readonly Dictionary<string, object[]> Floors = new Dictionary<string, object[]>
    {
        { "HeaterBarrel", new object[] { "r/r/r", 0, 2 } }, { "HeaterModule", new object[] { "r/r/r", 0, 2 } }, { "HeaterKiln", new object[] { "rr/rr/rr", 1, 2 } },
        { "HeaterOrochi", new object[] { ".../brb/.b.", 1, 1 } }, { "HeaterCompressore", new object[] { "../rr/.b", 1, 1 } },
    };

    private static void Stood()
    {
        foreach (KeyValuePair<string, object[]> s in Floors)
        {
            string name = "ItmTs" + s.Key; string[] rows = ((string)s.Value[0]).Split('/');
            int w = rows[0].Length, h = rows.Length, solid = 0, bottles = 0; List<string> wrong = new List<string>();
            for (int q = 0; q < 4; q++)
            {
                Action<string, bool> must = (what, ok) => { if (!ok) wrong.Add("turned " + 90 * q + ": " + what); };
                Hull(q, false);
                Laying part = Ready(name, 2, -3);
                must("goes in", Fits(part));
                for (int r = -1; r <= h; r++)
                    for (int c = -1; c <= w; c++)
                    {
                        bool own = r >= 0 && r < h && c >= 0 && c < w && rows[r][c] == 'r';
                        Stamp(At(2 + c, -3 - r), "TILFixtureAdds", 1);
                        must("a fixture at " + c + "," + r, Fits(part) == !own);
                        Stamp(At(2 + c, -3 - r), "TILFixtureAdds", -1);
                        if (own) solid++;
                    }
                Lay(part, true);
                must("goes in twice", !Fits(part));
                CondOwner co = Part(name, Spot(part.X, part.Y).x, Spot(part.X, part.Y).y, q);
                Func<string, string> point = p => { Vector2 v = co.GetPos(p); return Key(v.x, v.y); };
                Func<int, int, string> tile = (c, r) => { Vector2 v = Spot(2 + c, -3 - r); return Key(v.x, v.y); };
                must("its power at " + point("Power"), point("Power") == tile((int)s.Value[1], (int)s.Value[2]));
                must("no conduit there", Fits(Ready("ItmConduit00", 2 + (int)s.Value[1], -3 - (int)s.Value[2])));
                List<string> inputs = co.mapPoints.Keys.Where(p => p.StartsWith("GasInput")).Select(point).ToList();
                for (int r = 0; r < h; r++)
                    for (int c = 0; c < w; c++)
                    {
                        must("walkable at " + c + "," + r, At(2 + c, -3 - r).bPassable == (rows[r][c] != 'r'));
                        if (rows[r][c] != 'b') { must("a bottle's place at " + c + "," + r, !inputs.Contains(tile(c, r))); continue; }
                        bottles++;
                        must("no bottle at " + c + "," + r, inputs.Remove(tile(c, r)) && Fits(Ready("ItmRTAN2", 2 + c, -3 - r)));
                    }
                must("a bottle elsewhere", inputs.Count == 0);
            }
            Check(name + " (" + s.Value[0] + "), turned four ways: goes on the floor and is solid on its " + solid / 4 + " tiles alone; a conduit reaches its socket" + (bottles > 0 ? "; a bottle goes on each of its " + bottles / 4 + " inputs, and nowhere else" : ""), wrong.Count == 0, string.Join("; ", wrong.Distinct().Take(8).ToArray()));
        }
        // Heads together over one row that both have their outlets on, by the author: "a 3x2 with top intake left, empty space to right, 2 across, then output row bottom right".
        List<string> no = new List<string>();
        for (int q = 0; q < 4; q++)
        {
            Hull(q, false);
            Laying low = Ready("ItmTsHeaterCompressore", 2, -5), beside = Ready("ItmTsHeaterCompressore", 4, -5);
            turned = (q + 2) % 4;
            // Turned about: the same tiles from the other side. Its outlet row is the row the lower one has its own on.
            Laying high = Ready("ItmTsHeaterCompressore", 0, 0);
            turned = q; high.X = 2.5; high.Y = -4;
            foreach (Laying l in new[] { low, high, beside }) { if (!Fits(l)) no.Add("turned " + 90 * q); Lay(l, true); }
        }
        Check("two Compressores facing each other over one row that both have their outlets on, and a third beside them: they go in, all four ways round", no.Count == 0, string.Join("; ", no.ToArray()));
    }

    /// <summary>The peroxide intake with its tank on its open corner, alone and on the generator's tank.</summary>
    private static void Tanked()
    {
        List<string> wrong = new List<string>();
        for (int q = 0; q < 4; q++)
        {
            Hull(q, false);
            Laying gen = Ready("ItmTsPeroxideGenOn", 0, 1), can = Ready("ItmTsPeroxideTank", 0, -2), intake = Ready("ItmTsPeroxideIntake", -2, -2), cond = Ready("ItmTsPeroxideCondOn", -1, 0), vessel = Ready("ItmTsPeroxideTank", -1, -2);
            foreach (Laying[] order in new[] { new[] { gen, can, intake }, new[] { intake, can, gen }, new[] { can, intake, gen }, new[] { intake, gen, can } })
            {
                foreach (Laying l in order) { if (!Fits(l)) wrong.Add("turned " + 90 * q + ": " + l.Name + " in " + string.Join(", ", order.Select(o => o.Name).ToArray())); Lay(l, true); }
                if (!Fits(Ready("ItmConduit00", 0, -3))) wrong.Add("no conduit to its socket");
                if (!Fits(cond)) wrong.Add("no condenser beside them");
                if (Fits(vessel)) wrong.Add("room for the condenser's oxygen vessel");
                foreach (Laying l in order) Lay(l, false);
            }
        }
        Check("generator, tank and peroxide intake, the tank in the intake's open corner: in any order, all four ways round, with a conduit under its socket. A condenser still goes on the wall, but its oxygen vessel has no room", wrong.Count == 0, string.Join("; ", wrong.Distinct().Take(6).ToArray()));
    }
}
