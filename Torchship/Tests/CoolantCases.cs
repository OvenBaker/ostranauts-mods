using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AdAspera;
using LitJson;
using Torchship;

// Cases worked out by the mods' own code, compiled straight in here (Torchship/Torch/CoolantModel.cs and
// AdAspera/Torch/HeatPump.cs), for tools/coolant_rules.py to work out again: it lays out the ship variations' coolers and
// radiators by the same rules, and stops at the first case where the two differ.
internal static class CoolantCases
{
    private static object Part(CoolantModel.Part p)
    {
        return new Dictionary<string, object> { { "id", p.Id }, { "tiles", p.Tiles.Select(c => new[] { c.X, c.Y }).ToArray() }, { "working", p.Working }, { "radiator", p.Radiator }, { "evaporator", p.Evaporator }, { "chosen", p.Chosen } };
    }

    internal static string Write(string path)
    {
        Random r = new Random(705);
        List<object> links = new List<object>(), views = new List<object>(), pumps = new List<object>();
        int made = 0, pumped = 0, spare = 0, chosen = 0;
        for (int n = 0; n < 400; n++)
        {
            // Corridors of wall with gaps (doors) in them, so that links go round corners and break.
            int w = 14 + r.Next(14), h = 6 + r.Next(10);
            bool[,] wall = new bool[w, h];
            for (int k = 0; k < 5 + r.Next(5); k++)
            {
                bool across = r.Next(2) == 0;
                int at = r.Next(across ? h : w), from = r.Next(across ? w : h);
                for (int i = from; i < (across ? w : h); i++) wall[across ? i : at, across ? at : i] = r.Next(14) != 0;
            }
            List<CoolantModel.Cell> free = new List<CoolantModel.Cell>();
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (wall[x, y]) free.Add(new CoolantModel.Cell(x, y));
            Func<string, int, List<CoolantModel.Part>> some = (id, most) =>
            {
                List<CoolantModel.Part> list = new List<CoolantModel.Part>();
                for (int i = r.Next(most + 1); i > 0 && free.Count > 0; i--)
                {
                    CoolantModel.Cell a = free[r.Next(free.Count)];
                    CoolantModel.Cell[] tiles = Enumerable.Range(0, 1 + r.Next(3)).Select(d => new CoolantModel.Cell(a.X + d, a.Y)).TakeWhile(c => free.Contains(c)).ToArray();
                    foreach (CoolantModel.Cell c in tiles) free.Remove(c);
                    list.Add(new CoolantModel.Part { Id = id + i, Tiles = tiles, Working = r.Next(4) != 0 });
                }
                return list;
            };
            List<CoolantModel.Part> coolers = some("c", 4), radiators = some("r", 4), evaporators = some("e", 2), through = some("p", 3);
            foreach (CoolantModel.Part c in coolers)
            {
                if (r.Next(3) == 0) c.Radiator = "r" + (1 + r.Next(4));
                if (r.Next(3) == 0) c.Evaporator = "e" + (1 + r.Next(2));
                if (r.Next(4) == 0) c.Chosen = "r" + (1 + r.Next(4));
            }
            List<CoolantModel.Link> got = CoolantModel.Solve(coolers, radiators, evaporators, through, c => c.X >= 0 && c.X < w && c.Y >= 0 && c.Y < h && wall[c.X, c.Y]);
            made += got.Count;
            pumped += got.Count(l => l.Pump != null);
            spare += got.Count(l => l.Spare);
            chosen += got.Count(l => l.To.Id == l.Cooler.Chosen);
            links.Add(new Dictionary<string, object>
            {
                { "plan", Enumerable.Range(0, h).Select(y => new string(Enumerable.Range(0, w).Select(x => wall[x, y] ? '#' : '.').ToArray())).ToArray() },
                { "coolers", coolers.Select(Part).ToArray() }, { "radiators", radiators.Select(Part).ToArray() },
                { "evaporators", evaporators.Select(Part).ToArray() }, { "pumps", through.Select(Part).ToArray() },
                { "made", string.Join(" ", got.Select(l => l.Cooler.Id + "-" + l.To.Id + ":" + l.Length + (l.Pump != null ? "/" + l.Pump.Id : "") + (l.Flows ? "" : "off") + (l.Spare ? "+" : "")).ToArray()) },
            });
        }
        for (int n = 0; n < 200; n++)
        {
            int width = new[] { 3, 4, 6 }[r.Next(3)], many = r.Next(30);
            HashSet<long> met = new HashSet<long>();
            List<int[]> cells = new List<int[]>();
            for (int i = 0; i < many; i++)
            {
                int x = r.Next(-10, 16), y = r.Next(0, 11);
                if (met.Add(x * 100L + y)) cells.Add(new[] { x, y });
            }
            views.Add(new Dictionary<string, object> { { "width", width }, { "met", cells.ToArray() }, { "view", Clearance.View(Clearance.Blocked(width, (x, y) => met.Contains(x * 100L + y))) } });
        }
        for (int n = 0; n < 200; n++)
        {
            double air = r.Next(2) == 0 ? 0.0 : 293.0;
            double[] a = { 500.0 + 6000.0 * r.NextDouble(), 0.2 + 0.4 * r.NextDouble(), HeatPump.Plate(180.0 + 200.0 * r.NextDouble()), r.Next(2) == 0 ? 450.0 : 550.0,
                1.0 + 8.0 * r.NextDouble(), 0.5 + 0.5 * r.NextDouble(), 9000.0 * r.NextDouble() * r.NextDouble(), air, air > 0.0 ? 40.0 * r.NextDouble() : 0.0, air };
            HeatPump.Load[] others = Enumerable.Range(0, n % 4).Select(i => new HeatPump.Load { Want = 500.0 + 3000.0 * r.NextDouble(), Plate = HeatPump.Plate(180.0 + 200.0 * r.NextDouble()) }).ToArray();
            HeatPump.Balance b = HeatPump.Solve(a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7], a[8], a[9], others);
            pumps.Add(new Dictionary<string, object> { { "in", a }, { "others", others.Select(o => new[] { o.Want, o.Plate }).ToArray() }, { "out", new[] { b.Hot, b.Cop, b.Net, b.Cooling } } });
        }
        File.WriteAllText(path, JsonMapper.ToJson(new Dictionary<string, object> { { "links", links }, { "views", views }, { "pumps", pumps } }));
        return made > 200 && pumped > 20 && spare > 20 && chosen > 20 ? null : "too few links to mean anything: " + made + ", " + pumped + " by way of a pump, " + spare + " shared, " + chosen + " picked by hand";
    }
}
