// The coolers' and radiators' pure model (Torchship/Torch/CoolantModel.cs). Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using System.Linq;
using Torchship;

internal static partial class TorchTests
{
    /// <summary>A wall plan for the link: '#' wall, 'D' a door in the wall, '.' floor. Upper case letters A to C are
    /// coolers, R to T radiators' roots, E and F evaporators' stems, P and Q pumps with power, p one without: all set in wall.</summary>
    private static List<CoolantModel.Link> Linked(string[] rows, Action<Dictionary<char, CoolantModel.Part>> before = null)
    {
        var parts = new Dictionary<char, List<CoolantModel.Cell>>();
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
            {
                char c = rows[y][x];
                if ("#D. ".IndexOf(c) >= 0) continue;
                if (!parts.ContainsKey(c)) parts[c] = new List<CoolantModel.Cell>();
                parts[c].Add(new CoolantModel.Cell(x, y));
            }
        var made = parts.ToDictionary(p => p.Key, p => new CoolantModel.Part { Id = p.Key.ToString(), Tiles = p.Value.ToArray(), Working = p.Key != 'p' });
        if (before != null) before(made);
        Func<string, List<CoolantModel.Part>> of = names => made.Where(m => names.IndexOf(m.Key) >= 0).OrderByDescending(m => m.Key).Select(m => m.Value).ToList();
        Func<CoolantModel.Cell, bool> wall = c => c.Y >= 0 && c.Y < rows.Length && c.X >= 0 && c.X < rows[c.Y].Length && "D. ".IndexOf(rows[c.Y][c.X]) < 0;
        return CoolantModel.Solve(of("ABC"), of("RST"), of("EF"), of("PQp"), wall);
    }

    /// <summary>"A-R 8, B-S 12 P": each link, by cooler.</summary>
    private static string Links(params string[] rows) { return Text(Linked(rows)); }
    private static string Text(List<CoolantModel.Link> links)
    {
        return string.Join(", ", links.OrderBy(l => l.Cooler.Id + l.To.Id, StringComparer.Ordinal).Select(l => l.Cooler.Id + "-" + l.To.Id + " " + l.Length + (l.Pump == null ? "" : " " + l.Pump.Id) + (l.Flows ? "" : " off") + (l.Spare ? " shared" : "")).ToArray());
    }

    private static void Same(string what, string got, string want) { True(what + " (" + got + ")", got == want); }

    private static void CoolantModelChecks()
    {
        Console.WriteLine("Coolers and radiators: the link");
        Same("side by side is one tile", Links("AR"), "A-R 1");
        Same("back to back, in the radiator's own tiles, is nearer than side by side", Text(Linked(new[] { "A..RRRRSSSS", "..........." }, p => p['A'].Tiles = new[] { new CoolantModel.Cell(8, 0), new CoolantModel.Cell(9, 0) })), "A-S 0");
        Same("  whichever of them has the lower id", Text(Linked(new[] { "A..SSSSRRRR", "..........." }, p => p['A'].Tiles = new[] { new CoolantModel.Cell(4, 0), new CoolantModel.Cell(5, 0) })), "A-S 0");
        Same("two pairs side by side: each cooler has the radiator behind it", Text(Linked(new[] { "A..SSSSRRRR", "B.........." }, p => { p['A'].Tiles = new[] { new CoolantModel.Cell(4, 0), new CoolantModel.Cell(5, 0) }; p['B'].Tiles = new[] { new CoolantModel.Cell(8, 0), new CoolantModel.Cell(9, 0) }; })), "A-S 0, B-R 0");
        Same("eight wall tiles are in reach", Links("A#######R"), "A-R 8");
        Same("nine are not", Links("A########R"), "");
        Same("the nearest tiles of a wide cooler and radiator count", Links("AAA#######RRRR"), "A-R 8");
        // The root is what a radiator claims, the middle of its width: one tile of three, two of four, four of six.
        foreach (int root in new[] { 1, 2, 4 })
        {
            string r = new string('R', root);
            Same("a root of " + root + ": eight tiles to its nearest claimed tile is in reach, nine is not, sixteen is with a pump and seventeen is not",
                Links("A#######" + r) + " | " + Links("A########" + r) + " | " + Links("A#######P#######" + r) + " | " + Links("A#######P########" + r), "A-R 8 |  | A-R 16 P | ");
            foreach (int cooler in new[] { 1, 2, 3 })
            {
                // Slid along the wall past the root: as many tiles off as lie between the two, and none while they share one.
                string plan = "##########" + r + "##########", got = "", want = "";
                int back = 0;
                for (int at = 6; at <= 10 + root + 3; at++)
                {
                    List<CoolantModel.Link> l = Linked(new[] { plan, "A" + new string('.', plan.Length - 1) }, p => p['A'].Tiles = Enumerable.Range(at, cooler).Select(t => new CoolantModel.Cell(t, 0)).ToArray());
                    int off = Math.Max(0, Math.Max(10 - (at + cooler - 1), at - (10 + root - 1)));
                    got += l.Count == 1 ? l[0].Length + " " : "none ";
                    want += off + " ";
                    if (off == 0) back++;
                }
                True("  a cooler " + cooler + " wide slid past it: its length is the tiles between, and it is back to back in " + back + " places", got == want && back == cooler + root - 1);
            }
        }
        Same("the picker offers every root in reach, back to back first", string.Join(" ", CoolantModel.InReach(new CoolantModel.Part { Id = "A", Tiles = new[] { new CoolantModel.Cell(4, 0), new CoolantModel.Cell(5, 0) } },
            new[] { new CoolantModel.Part { Id = "far", Tiles = new[] { new CoolantModel.Cell(14, 0) } }, new CoolantModel.Part { Id = "six", Tiles = Enumerable.Range(9, 4).Select(t => new CoolantModel.Cell(t, 0)).ToArray() },
                new CoolantModel.Part { Id = "three", Tiles = new[] { new CoolantModel.Cell(5, 0) } } }, new CoolantModel.Part[0], c => c.Y == 0 && c.X >= 0 && c.X < 20).Select(l => l.To.Id + " " + l.Length).ToArray()), "three 0 six 4");
        Same("round a corner, tile by tile", Links("A##", "..#", "RR#"), "A-R 5");
        Same("not across a corner", Links("A.", ".R"), "");
        Same("a door breaks it", Links("A#D#R"), "");
        Same("a gap in the wall breaks it", Links("A#.#R"), "");
        Same("the other way round a door", Links("A#D#R", "#...#", "#####"), "A-R 8");
        Same("a pump on the way takes it to sixteen", Links("A#######P#######R"), "A-R 16 P");
        Same("wherever on the way it is", Links("A##P############R"), "A-R 16 P");
        Same("but not to seventeen", Links("A#######P########R"), "");
        Same("two pumps do not chain", Links("A#######P#######Q#######R"), "");
        Same("a pump off to one side counts the way there and back", Links("A########R", "....#.....", "....P....."), "A-R 13 P");
        Same("a pump is not used where none is needed", Links("A##P###R"), "A-R 7");
        Same("a pump without power keeps the link and stops the coolant", Links("A#######p#######R"), "A-R 16 p off");
        Same("two coolers, one radiator: they share it, and it is the nearer one's own", Links("A###R##B"), "A-R 4 shared, B-R 3");
        Same("a free one further off is taken before a used one", Links("R#B##A######S"), "A-S 7, B-R 2");
        Same("  if it is in reach", Links("R#B##A########S"), "A-R 5 shared, B-R 2");
        Same("each its own", Links("A#R#S#B"), "A-R 2, B-S 2");
        Same("a tie goes by id, not by the order the ship lists them", Links("R##A##S"), "A-R 3");
        Same("and between coolers", Links("A##R##B"), "A-R 3, B-R 3 shared");
        Same("one pump serves one cooler, shared radiator or not", Links("A########P####R", ".........#.....", "B########P####S"), "A-R 14 P");
        Same("one pump, two coolers wanting it", Links("BA#########P##R#S"), "A-R 13 P");
        Same("a cooler takes a radiator and an evaporator", Links("E#A##R"), "A-E 2, A-R 3");
        Same("or an evaporator alone", Links("E#A"), "A-E 2");
        Same("both by way of the same pump", Links("A########P##R#E"), "A-E 14 P, A-R 12 P");
        Same("an evaporator does not take the radiator's place", Links("A#R#E#B"), "A-R 2, B-E 2, B-R 4 shared");
        Same("an evaporator is never shared", Links("A##E##B"), "A-E 3");
        Same("three on one radiator", Links("A#R#B#C"), "A-R 2, B-R 2 shared, C-R 4 shared");
        Same("the nearest used one, where there are two", Links("A#R###B###S#C"), "A-R 2, B-R 4 shared, C-S 2");
        Same("one in use that runs, before a free one behind a stopped pump", Links("R#B##A######p#####S"), "A-R 5 shared, B-R 2");

        string[] middle = { "R##A##S" };
        Same("a pair stays together though another radiator is as near", Text(Linked(middle, p => p['A'].Radiator = "S")), "A-S 3");
        Same("or nearer", Text(Linked(new[] { "R#A###S" }, p => p['A'].Radiator = "S")), "A-S 4");
        Same("a nearer cooler does not take it", Text(Linked(new[] { "A####R#B" }, p => p['A'].Radiator = "R")), "A-R 5, B-R 2 shared");
        Same("a radiator that is gone is forgotten for the nearest", Text(Linked(middle, p => p['A'].Radiator = "X")), "A-R 3");
        Same("one moved out of reach too", Text(Linked(new[] { "R##A#########S" }, p => p['A'].Radiator = "S")), "A-R 3");
        Same("a pair over an unpowered pump is kept", Text(Linked(new[] { "S##A#######p#######R" }, p => p['A'].Radiator = "R")), "A-R 16 p off");
        Same("two that remember the same one: the nearer keeps it", Text(Linked(new[] { "A###R##B##S" }, p => { p['A'].Radiator = "R"; p['B'].Radiator = "R"; })), "A-R 4 shared, B-R 3");
        Same("  and the other takes a free one that is in reach", Text(Linked(new[] { "S##A###R##B" }, p => { p['A'].Radiator = "R"; p['B'].Radiator = "R"; })), "A-S 3, B-R 3");

        Console.WriteLine("Coolers and radiators: picked by hand");
        Same("the radiator picked, though another is nearer and free", Text(Linked(new[] { "R#A###S" }, p => p['A'].Chosen = "S")), "A-S 4");
        Same("and over the one it had", Text(Linked(new[] { "R#A###S" }, p => { p['A'].Radiator = "R"; p['A'].Chosen = "S"; })), "A-S 4");
        Same("a used one: both have it, and the other keeps its own", Text(Linked(new[] { "A##R#B###S" }, p => { p['B'].Radiator = "R"; p['A'].Chosen = "R"; })), "A-R 3, B-R 2");
        Same("a cooler with none of its own goes to a free one, not the one picked", Text(Linked(new[] { "A##R#B###S" }, p => p['A'].Chosen = "R")), "A-R 3, B-S 4");
        Same("two may pick the same", Text(Linked(new[] { "A##R#B###S" }, p => { p['A'].Chosen = "R"; p['B'].Chosen = "R"; })), "A-R 3, B-R 2");
        Same("out of reach: automatic", Text(Linked(new[] { "R##A#########S" }, p => p['A'].Chosen = "S")), "A-R 3");
        Same("gone: automatic", Text(Linked(middle, p => { p['A'].Chosen = "X"; p['A'].Radiator = "S"; })), "A-S 3");
        Same("over a pump, and before any other cooler's claim on the pump", Text(Linked(new[] { "BA#########P##R#S" }, p => p['B'].Chosen = "S")), "B-S 16 P");
        Same("a stopped pump keeps the pick and stops the coolant", Text(Linked(new[] { "S##A#######p#######R" }, p => p['A'].Chosen = "R")), "A-R 16 p off");

        // The same ship through changes, each cooler's memory written after each as Coolant.Build does.
        string[] all = { "R#A###S##B#T" }, noS = { "R#A######B#T" }, noR = { "##A###S##B#T" }, onlyT = { "##A######B#T" };
        Dictionary<char, string> own = new Dictionary<char, string>(), hand = new Dictionary<char, string>();
        Func<string[], string> next = plan =>
        {
            List<CoolantModel.Link> links = Linked(plan, p => { foreach (char c in "AB") { string id; if (own.TryGetValue(c, out id)) p[c].Radiator = id; if (hand.TryGetValue(c, out id)) p[c].Chosen = id; } });
            foreach (CoolantModel.Link l in links) if (!l.Spare) own[l.Cooler.Id[0]] = l.To.Id;
            return Text(links);
        };
        Same("automatic: each the nearest", next(all), "A-R 2, B-T 2");
        hand['A'] = "S";
        Same("A is given S by hand", next(all), "A-S 4, B-T 2");
        Same("S goes: A takes the nearest free", next(noS), "A-R 2, B-T 2");
        Same("S is back: so is the pick", next(all), "A-S 4, B-T 2");
        Same("R goes too: nothing changes for A", next(noR), "A-S 4, B-T 2");
        Same("only T is left, nine tiles from A: out of reach", next(onlyT), "B-T 2");
        Same("all back: as picked", next(all), "A-S 4, B-T 2");
        hand.Clear(); own.Remove('A');
        Same("back to automatic: the nearest again", next(all), "A-R 2, B-T 2");
        string[] one = { "A##R##B" }, two = { "A##R##B##S" };
        own.Clear();
        Same("two share the only one", next(one), "A-R 3, B-R 3 shared");
        Same("again: the same way", next(one), "A-R 3, B-R 3 shared");
        Same("a second is fitted: the one that shared takes it, and nobody else moves", next(two), "A-R 3, B-S 3");
        Same("and gives it up when it goes", next(one), "A-R 3, B-R 3 shared");

        Console.WriteLine("Coolers and radiators: the figures");
        CoolerSize std = CoolantModel.Coolers[1];
        RadiatorSize five = CoolantModel.Radiators[1];
        True("three coolers of 1, 3 and 6 kW, one, two and three tiles wide", string.Join(" ", CoolantModel.Coolers.Select(c => c.W + ":" + c.Plate).ToArray()) == "1:1000 2:3000 3:6000");
        True("the standard cooler draws what the stock one does, the small one less", std.Watts == 273.6 && CoolantModel.Coolers[0].Watts < 273.6);
        True("3, 5 and 7 triangles over 3, 4 and 6 tiles, at 450 and 550 K", string.Join(" ", CoolantModel.Radiators.Select(r => r.Triangles + ":" + r.W + ":" + r.Limit).ToArray()) == "3:3:450 5:4:450 7:6:450 3:3:550 5:4:550 7:6:550");
        foreach (RadiatorSize r in CoolantModel.Radiators) Near(r.Label + ": area at Ad Aspera's default of 3 a unit", r.Area * 3.0, r.Triangles == 3 ? 3.6 : r.Triangles == 5 ? 6.0 : 8.4, 1e-9);
        True("a standard cooler and a five-wide radiator come to the stock cooler: $7,360, 130 kg, 700 of work",
            std.Figures.Price + five.Figures.Price == 7360 && std.Figures.Mass + five.Figures.Mass == 130 && std.Figures.Install + five.Figures.Install == 700);
        Near("3.27 kW boils 8.6 kg of ammonia an hour", CoolantModel.BoilMols(3273.6 * 3600) * CoolantModel.AmmoniaMolar, 8.6, 0.01);
        Near("a canister holds 228 kg", CoolantModel.AmmoniaFill * CoolantModel.AmmoniaMolar, 228.0, 0.5);
        Near("and takes 312 MJ", CoolantModel.BoilJoules(CoolantModel.AmmoniaFill) / 1e6, 312.0, 0.5);

        double[] x = new double[4], y = new double[4];
        CoolantModel.Tiles(10.5, 5.5, 1, 0, 4, 2, 0, x, y);
        True("a radiator's outer row lies north of its root as drawn", x.SequenceEqual(new[] { 9.0, 10, 11, 12 }) && y.All(v => v == 6));
        CoolantModel.Tiles(10.5, 5.5, 0, 1, 4, 2, 0, x, y);
        True("and west of it a quarter turn on", x.All(v => v == 10) && y.SequenceEqual(new[] { 4.0, 5, 6, 7 }));
    }
}
