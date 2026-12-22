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
        return string.Join(", ", links.OrderBy(l => l.Cooler.Id + l.To.Id, StringComparer.Ordinal).Select(l => l.Cooler.Id + "-" + l.To.Id + " " + l.Length + (l.Pump == null ? "" : " " + l.Pump.Id) + (l.Flows ? "" : " off")).ToArray());
    }

    private static void Same(string what, string got, string want) { True(what + " (" + got + ")", got == want); }

    private static void CoolantModelChecks()
    {
        Console.WriteLine("Coolers and radiators: the link");
        Same("side by side is one tile", Links("AR"), "A-R 1");
        Same("eight wall tiles are in reach", Links("A#######R"), "A-R 8");
        Same("nine are not", Links("A########R"), "");
        Same("the nearest tiles of a wide cooler and radiator count", Links("AAA#######RRRR"), "A-R 8");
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
        Same("one radiator serves one cooler, the nearest", Links("A###R##B"), "B-R 3");
        Same("each its own", Links("A#R#S#B"), "A-R 2, B-S 2");
        Same("a tie goes by id, not by the order the ship lists them", Links("R##A##S"), "A-R 3");
        Same("and between coolers", Links("A##R##B"), "A-R 3");
        Same("one pump serves one cooler", Links("A########P####R", ".........#.....", "B########P####S"), "A-R 14 P");
        Same("one pump, two coolers wanting it", Links("BA#########P##R#S"), "A-R 13 P");
        Same("a cooler takes a radiator and an evaporator", Links("E#A##R"), "A-E 2, A-R 3");
        Same("or an evaporator alone", Links("E#A"), "A-E 2");
        Same("both by way of the same pump", Links("A########P##R#E"), "A-E 14 P, A-R 12 P");
        Same("an evaporator does not take the radiator's place", Links("A#R#E#B"), "A-R 2, B-E 2");

        string[] middle = { "R##A##S" };
        Same("a pair stays together though another radiator is as near", Text(Linked(middle, p => p['A'].Radiator = "S")), "A-S 3");
        Same("or nearer", Text(Linked(new[] { "R#A###S" }, p => p['A'].Radiator = "S")), "A-S 4");
        Same("a nearer cooler does not take it", Text(Linked(new[] { "A####R#B" }, p => p['A'].Radiator = "R")), "A-R 5");
        Same("a radiator that is gone is forgotten for the nearest", Text(Linked(middle, p => p['A'].Radiator = "X")), "A-R 3");
        Same("one moved out of reach too", Text(Linked(new[] { "R##A#########S" }, p => p['A'].Radiator = "S")), "A-R 3");
        Same("a pair over an unpowered pump is kept", Text(Linked(new[] { "S##A#######p#######R" }, p => p['A'].Radiator = "R")), "A-R 16 p off");
        Same("two that remember the same one: the nearer keeps it", Text(Linked(new[] { "A###R##B##S" }, p => { p['A'].Radiator = "R"; p['B'].Radiator = "R"; })), "B-R 3");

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
