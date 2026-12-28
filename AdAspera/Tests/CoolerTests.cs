// Fixtures for the cooler's arithmetic (AdAspera/Torch/HeatPump.cs): the same figures as before radiators could be
// blocked or stand apart, the page's tables for three widths and two ratings, and the clearance check.
// Run with tools/cooler-tests.sh. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using AdAspera;

internal static class CoolerTests
{
    private static int _passed, _failed;

    private static void True(string what, bool ok)
    {
        if (ok) _passed++; else { _failed++; Console.WriteLine("  FAILED: " + what); }
    }

    private static void Near(string what, double got, double want, double by)
    {
        True(what + ": got " + got.ToString("0.###") + ", expected " + want.ToString("0.###"), Math.Abs(got - want) <= by);
    }

    // ---- the cooler's sums as Ad Aspera 0.12.12 had them, word for word, to compare with

    private const double Sigma = 5.67e-8, RadiatorEmissivity = 0.9, PlateDrop = 10.0, MinLift = 20.0;

    private static double Cop(double share, double cold, double hot) { return Math.Min(12.0, share * cold / Math.Max(MinLift, hot - cold)); }

    private static double Sheds(double k, double th, double back, double film, double air) { return k * th * th * th * th - back + film * (th - air); }

    private static double Spare(double k, double th, double sunLoad, double cooling, double share, double cold, double back, double film, double air)
    {
        return Sheds(k, th, back, film, air) - sunLoad - cooling * (1.0 + 1.0 / Cop(share, cold, th));
    }

    private static double[] Before(double want, double share, double airT, double limit, double area, double sunLoad, bool any, double sink, double filmPer, double driving)
    {
        double plate = Math.Max(200.0, airT - PlateDrop);
        double k = RadiatorEmissivity * Sigma * area;
        double back = 0.0, film = 0.0, outT = 0.0;
        if (any)
        {
            back = k * sink * sink * sink * sink;
            film = filmPer * area;
            outT = driving;
        }
        double top = Math.Max(plate + MinLift, limit);
        double lo = plate + MinLift, hi = top, th;
        if (Spare(k, lo, sunLoad, want, share, plate, back, film, outT) >= 0.0) th = lo;
        else if (Spare(k, hi, sunLoad, want, share, plate, back, film, outT) < 0.0) th = hi;
        else
        {
            for (int i = 0; i < 40; i++)
            {
                double mid = 0.5 * (lo + hi);
                if (Spare(k, mid, sunLoad, want, share, plate, back, film, outT) >= 0.0) hi = mid; else lo = mid;
            }
            th = hi;
        }
        double cop = Cop(share, plate, th);
        double net = Math.Max(0.0, Sheds(k, th, back, film, outT) - sunLoad);
        double cooling = Math.Min(want, net / (1.0 + 1.0 / cop));
        return new[] { th, cop, net, cooling };
    }

    private static void SameAsBefore()
    {
        Console.WriteLine("A stock cooler with a clear view: the same figures as 0.12.12, to the last bit");
        int cases = 0, off = 0;
        foreach (double want in new[] { 0.0, 50.0, 700.0, 3000.0, 10000.0 })
            foreach (double air in new[] { 180.0, 255.0, 293.0, 330.0, 420.0 })
                foreach (double limit in new[] { 300.0, 450.0, 700.0 })
                    foreach (double area in new[] { 1.0, 6.0, 20.0 })
                        foreach (double share in new[] { 0.1, 0.5, 1.0 })
                            foreach (double sun in new[] { 0.0, 1633.0, 40000.0 })
                                foreach (int sky in new[] { 0, 1, 2 })
                                {
                                    double sink = sky == 0 ? 0.0 : sky == 1 ? 210.0 : 737.0, film = sky == 0 ? 0.0 : sky == 1 ? 1.3 : 40.0, driving = sky == 0 ? 0.0 : sky == 1 ? 210.0 : 760.0;
                                    double[] was = Before(want, share, air, limit, area, sun, sky > 0, sink, film, driving);
                                    HeatPump.Balance now = HeatPump.Solve(want, share, HeatPump.Plate(air), limit, area, 1.0, sun, sink, film * area, driving);
                                    cases++;
                                    if (was[0] != now.Hot || was[1] != now.Cop || was[2] != now.Net || was[3] != now.Cooling) off++;
                                    foreach (HeatPump.Load[] nobody in new[] { null, new HeatPump.Load[0] })       // asked with a list of sharers that has nobody in it
                                    {
                                        HeatPump.Balance alone = HeatPump.Solve(want, share, HeatPump.Plate(air), limit, area, 1.0, sun, sink, film * area, driving, nobody);
                                        if (was[0] != alone.Hot || was[1] != alone.Cop || was[2] != alone.Net || was[3] != alone.Cooling) off++;
                                    }
                                }
        True(cases + " cases, " + off + " differ", off == 0 && cases == 6075);
    }

    // ---- the page's tables

    private const double Room = 293.0;

    /// <summary>Cooling, radiator temperature and the electricity the work takes, for a radiator in a 293 K room.</summary>
    private static double[] Run(double rating, double width, double limit, double view = 1.0, double sunAU = double.PositiveInfinity)
    {
        double area = 6.0 * width / 5.0, sun = 0.2 * 1361.0 / (sunAU * sunAU) * area;
        HeatPump.Balance b = HeatPump.Solve(rating, 0.5, HeatPump.Plate(Room), limit, area, view, sun, 0.0, 0.0, 0.0);
        return new[] { b.Cooling, b.Hot, b.Cooling / b.Cop, b.Net };
    }

    private static double Closest(double width, double limit, Func<double[], bool> good)
    {
        double near = 0.05, far = 5.0;
        for (int i = 0; i < 60; i++) { double mid = 0.5 * (near + far); if (good(Run(3000, width, limit, 1.0, mid))) far = mid; else near = mid; }
        return far;
    }

    private static void Tables()
    {
        Console.WriteLine("The page's tables: a 3 kW cooler in a 293 K room, radiator in shade");
        double[][] shade = { new[] { 3.0, 425.0, 3.02 }, new[] { 5.0, 344.0, 1.30 }, new[] { 7.0, 303.0, 0.42 } };
        foreach (double limit in new[] { 450.0, 550.0 })
            foreach (double[] w in shade)
            {
                double[] r = Run(3000, w[0], limit);
                Near(w[0] + " wide at " + limit + " K cools 3 kW", r[0], 3000, 1);
                Near(w[0] + " wide at " + limit + " K runs at", r[1], w[1], 0.5);
                Near(w[0] + " wide at " + limit + " K takes (kW)", r[2] / 1000, w[2], 0.005);
            }
        double[][] sun = { new[] { 3, 450, 0.99 }, new[] { 5, 450, 0.52 }, new[] { 7, 450, 0.46 }, new[] { 3, 550, 0.35 }, new[] { 5, 550, 0.29 }, new[] { 7, 550, 0.27 } };
        foreach (double[] s in sun)
        {
            Near(s[0] + " wide at " + s[1] + " K holds 3 kW square to the sun out to (AU)", Closest(s[0], s[1], r => r[0] >= 2999.0), s[2], 0.0051);
            Near(s[0] + " wide at " + s[1] + " K is swamped inside (AU)", Closest(s[0], s[1], r => r[3] > 0.0), s[1] < 500 ? 0.36 : 0.24, 0.0051);
        }

        Console.WriteLine("The page's table of lost view: stock radiator, 3 kW cooler, shade");
        double[][] views = { new[] { 1.0, 3.0, 344, 1.30 }, new[] { 0.75, 3.0, 389, 2.24 }, new[] { 0.5, 2.88, 450, 3.40 }, new[] { 0.4, 2.30, 450, 2.72 } };
        foreach (double[] v in views)
        {
            double[] r = Run(3000, 5, 450, v[0]);
            Near(v[0] + " of the view: cooling (kW)", r[0] / 1000, v[1], 0.0051);
            Near(v[0] + " of the view: radiator (K)", r[1], v[2], 0.5);
            Near(v[0] + " of the view: draw (kW)", r[2] / 1000, v[3], 0.0051);
        }

        Console.WriteLine("The other two coolers");
        double[] large = Run(6000, 7, 450);
        Near("6 kW on seven wide: radiator (K)", large[1], 400, 0.6);
        Near("6 kW on seven wide: draw (kW)", large[2] / 1000, 5.0, 0.05);
        large = Run(6000, 5, 450);
        Near("6 kW on five wide falls short (kW)", large[0] / 1000, 5.8, 0.05);
        Near("6 kW on five wide: draw at its limit (kW)", large[2] / 1000, 6.8, 0.05);
        double[] small = Run(1000, 3, 450);
        Near("1 kW on three wide: radiator (K)", small[1], 303, 0.5);
        Near("1 kW on three wide: draw (W)", small[2], 141, 1.0);
    }

    // ---- one radiator, several coolers

    /// <summary>A radiator with coolers on it, each asked in its own turn with what the others wanted when they were last asked, as CoolerPatch.Step does.</summary>
    private sealed class Shared
    {
        internal double Limit = 450.0, Area = 6.0, View = 1.0, Sun, Sink, Film, Air;
        internal double[] Want, Room;          // W, K
        internal double[] Last;                // what each wanted when last asked; 0 while it is off
        internal HeatPump.Balance[] Got;

        internal Shared(double[] want, double[] room) { Want = want; Room = room; Last = new double[want.Length]; Got = new HeatPump.Balance[want.Length]; }

        internal void Ask(int i)
        {
            List<HeatPump.Load> others = new List<HeatPump.Load>();
            for (int j = 0; j < Want.Length; j++) if (j != i && Last[j] > 0.0) others.Add(new HeatPump.Load { Want = Last[j], Plate = HeatPump.Plate(Room[j]) });
            Got[i] = HeatPump.Solve(Want[i], 0.5, HeatPump.Plate(Room[i]), Limit, Area, View, Sun, Sink, Film * Area, Air, others.ToArray());
            Last[i] = Want[i];
        }

        internal double Sheds(double th)
        {
            double k = 0.9 * 5.67e-8 * Area * View;
            return k * (Math.Pow(th, 4) - Math.Pow(Sink, 4)) + Film * Area * (th - Air);
        }
        internal double OnIt { get { double all = 0.0; foreach (HeatPump.Balance b in Got) all += b.Cooling * (1.0 + 1.0 / b.Cop); return all; } }
    }

    private static IEnumerable<int[]> Orders(int n)
    {
        if (n == 1) { yield return new[] { 0 }; yield break; }
        foreach (int[] rest in Orders(n - 1))
            for (int at = 0; at < n; at++)
            {
                List<int> o = new List<int>(rest);
                o.Insert(at, n - 1);
                yield return o.ToArray();
            }
    }

    private static void Sharing()
    {
        Console.WriteLine("One radiator, several coolers");
        double[] warm = { 293.0, 293.0, 293.0 };
        HeatPump.Balance one = HeatPump.Solve(3000, 0.5, HeatPump.Plate(Room), 450, 6, 1, 0, 0, 0, 0);
        Shared pair = new Shared(new[] { 3000.0, 3000.0 }, warm);
        pair.Ask(0); pair.Ask(1); pair.Ask(0);
        Console.WriteLine("  5 wide, 450 K, shade: one 3 kW cooler runs it at " + one.Hot.ToString("0") + " K and draws " + (one.Cooling / one.Cop / 1000).ToString("0.00") + " kW; two run it at "
            + pair.Got[0].Hot.ToString("0") + " K, each moving " + (pair.Got[0].Cooling / 1000).ToString("0.00") + " kW and drawing " + (pair.Got[0].Cooling / pair.Got[0].Cop / 1000).ToString("0.00") + " kW");
        True("two coolers run it hotter than one, and each pays more", pair.Got[0].Hot > one.Hot + 20 && pair.Got[0].Cop < one.Cop);

        int cases = 0, limited = 0, wrong = 0;
        string first = null;
        double[][] wants = { new[] { 1000.0, 1000.0 }, new[] { 3000.0, 1000.0 }, new[] { 3000.0, 3000.0 }, new[] { 1000.0, 1000.0, 1000.0 }, new[] { 6000.0, 3000.0, 1000.0 }, new[] { 6000.0, 6000.0, 6000.0 }, new[] { 500.0, 0.0, 3000.0 } };
        double[][] rooms = { warm, new[] { 293.0, 330.0, 300.0 }, new[] { 180.0, 293.0, 420.0 } };
        foreach (double[] want in wants)
            foreach (double[] room in rooms)
                foreach (double limit in new[] { 450.0, 550.0 })
                    foreach (double area in new[] { 3.6, 8.4 })
                        foreach (double view in new[] { 1.0, 0.6 })
                            foreach (double sun in new[] { 0.0, 1633.0 })
                                foreach (bool air in new[] { false, true })
                                {
                                    double hot = -1.0;
                                    foreach (int[] order in Orders(want.Length))
                                    {
                                        Shared s = new Shared(want, room) { Limit = limit, Area = area, View = view, Sun = sun, Sink = air ? 210.0 : 0.0, Film = air ? 1.3 : 0.0, Air = air ? 210.0 : 0.0 };
                                        foreach (int i in order) s.Ask(i);
                                        foreach (int i in order) s.Ask(i);       // by now each has the others' wants
                                        cases++;
                                        string bad = null;
                                        double net = s.Sheds(s.Got[0].Hot) - sun, share = -1.0, floor = double.MaxValue;
                                        for (int i = 0; i < want.Length; i++)
                                        {
                                            HeatPump.Balance b = s.Got[i];
                                            if (Math.Abs(b.Hot - s.Got[0].Hot) > 1e-6) bad = "two temperatures";
                                            if (want[i] <= 0.0) { if (b.Cooling != 0.0) bad = "cooling nobody asked for"; continue; }
                                            floor = Math.Min(floor, HeatPump.Plate(room[i]) + 20.0);
                                            if (share < 0.0) share = b.Cooling / want[i];
                                            if (Math.Abs(b.Cooling / want[i] - share) > 1e-9) bad = "an unfair share";
                                            HeatPump.Balance own = HeatPump.Solve(want[i], 0.5, HeatPump.Plate(room[i]), limit, area, view, sun, air ? 210.0 : 0.0, air ? 1.3 * area : 0.0, air ? 210.0 : 0.0);
                                            if (b.Cooling > own.Cooling + 1e-6 || b.Cop > own.Cop + 1e-9) bad = "better off than alone";
                                        }
                                        if (share < 1.0 - 1e-9) limited++;
                                        // What is on it is what it sheds beyond the sunlight. At its coolest it could shed more, as with one cooler.
                                        bool coolest = Math.Abs(s.Got[0].Hot - floor) < 1e-6;
                                        if (coolest ? s.OnIt > Math.Max(0.0, net) + 0.01 : Math.Abs(s.OnIt - Math.Max(0.0, net)) > 0.01) bad = "energy out of balance: " + s.OnIt + " on it, sheds " + net;
                                        if (share < 1.0 - 1e-9 && s.Got[0].Hot < limit - 1e-6) bad = "short of cooling below its limit";
                                        if (hot < 0.0) hot = s.Got[0].Hot;
                                        else if (Math.Abs(hot - s.Got[0].Hot) > 1e-6) bad = "the order of asking matters";
                                        if (bad != null) { wrong++; if (first == null) first = bad; }
                                    }
                                }
        True(cases + " loads and orders of asking, " + limited + " of them at the limit: one temperature, energy in balance with sun and air counted once, the same share for each, never better off than alone (" + wrong + " wrong: " + first + ")",
            wrong == 0 && limited > 500 && cases - limited > 500);

        // What the lag comes to: a cooler that starts is not known to the other until that one is next asked, a second later at most.
        Shared late = new Shared(new[] { 3000.0, 3000.0 }, warm);
        late.Ask(0); late.Ask(0);
        True("before the second starts, the first has the radiator to itself, to the last bit", late.Got[0].Hot == one.Hot && late.Got[0].Cop == one.Cop && late.Got[0].Cooling == one.Cooling);
        late.Ask(1);
        double over = late.OnIt - late.Sheds(late.Got[1].Hot);
        late.Ask(0);
        True("the second it starts is right for it at once, and for the first a turn later", late.Got[0].Hot == late.Got[1].Hot && over <= 3000.0 && Math.Abs(late.OnIt - late.Sheds(late.Got[0].Hot)) < 0.01);
        late.Last[1] = 0.0;             // it switches off, or its thermostat does
        late.Ask(0);
        True("and when it stops the first is as it was, to the last bit", late.Got[0].Hot == one.Hot && late.Got[0].Cop == one.Cop && late.Got[0].Cooling == one.Cooling);
    }

    // ---- clearance

    /// <summary>The share of view left for a radiator on a plan: 'R' its outer tiles, '#' anything that blocks, north up. The radiator faces north.</summary>
    private static double Plan(params string[] rows)
    {
        int left = -1, top = -1, width = 0;
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if (rows[y][x] == 'R') { if (width++ == 0) { left = x; top = y; } }
        return Clearance.View(Clearance.Blocked(width, (side, out_) =>
        {
            int x = left + side, y = top - out_;
            return y >= 0 && y < rows.Length && x >= 0 && x < rows[y].Length && rows[y][x] == '#';
        }));
    }

    private static string[] Yard(int side, int gap)
    {
        // A closed yard with the radiator in the middle of its south wall and this many clear tiles in front.
        List<string> rows = new List<string> { new string('#', 2 * side + 6) };
        for (int i = 0; i < gap; i++) rows.Add("#" + new string('.', 2 * side + 4) + "#");
        rows.Add("#" + new string('.', side) + "RRRR" + new string('.', side) + "#");
        rows.Add(new string('#', 2 * side + 6));
        return rows.ToArray();
    }

    private static void Clear()
    {
        Console.WriteLine("Clearance");
        Near("an open flank, hull either side in line with the wall", Plan("..........", "..........", "...RRRR...", "##########"), 1.0, 0.0);
        Near("a radiator beside it in the same row costs nothing", Plan("...............", "..RRRR####.....", "###############"), 1.0, 0.0);
        Near("a small closed yard: half the view", Plan(Yard(1, 3)), 0.5, 0.0);
        Near("a wall right in front: half the view", Plan("############", "...RRRR....."), 0.5, 0.01);
        // Six rays in sixteen come to it within ten tiles; the rest run past it at a slant.
        Near("a wall across the whole of the view, nine clear tiles away", Plan(Join(new string('#', 60), 9, "............................RRRR............................")), 1.0 - 0.5 * (0.375 - 0.25) / 0.75, 1e-12);
        double far = Plan(Join(new string('#', 60), 10, "............................RRRR............................"));
        Near("and past ten tiles nothing", far, 1.0, 0.0);
        double wing = Plan("....#....", "....#....", "....#....", "....#....", "....#....", "RRRR#....", "#########");
        True("a wing standing at one end: some of the view, less than a wall in front (" + wing.ToString("0.00") + ")", wing < 1.0 && wing > 0.7);
        double mast = Plan("..........", "..........", "....#.....", "..........", "..........", "...RRRR...");
        Near("a single mast three tiles out is within the free quarter", mast, 1.0, 0.0);
        Near("a quarter blocked is free", Clearance.View(0.25), 1.0, 0.0);
        Near("five eighths blocked: three quarters of the view", Clearance.View(0.625), 0.75, 1e-12);
        Near("all of it blocked: half the view", Clearance.View(1.0), 0.5, 0.0);
        True("mirror images see the same", Plan("#.........", "#.........", "#.........", "#RRR......", "##########") == Plan(".........#", ".........#", ".........#", "......RRR#", "##########"));
    }

    private static string[] Join(string wall, int gap, string radiator)
    {
        List<string> rows = new List<string> { wall };
        for (int i = 0; i < gap; i++) rows.Add(new string('.', wall.Length));
        rows.Add(radiator);
        return rows.ToArray();
    }

    /// <summary>Air through a door: the heat in the two rooms together stays what it was, however long the step.</summary>
    private static void Doors()
    {
        double worst = 0.0;
        foreach (double nB in new[] { 0.0, 0.01, 5.0, 40.0, 400.0 })
            foreach (double tB in new[] { 150.0, 250.0, 300.0, 420.0 })
                foreach (double share in new[] { 0.0, 0.01, 0.5, 1.0 })
                    foreach (double mix in new[] { 0.0, 0.01, 0.5, 1.0 })
                        foreach (bool aHigh in new[] { true, false })
                        {
                            double nA = 40.0, tA = 300.0, bulk = share * 0.5 * (aHigh ? nA : nB), dA, dB;
                            Exchange.Heat(nA, tA, nB, tB, aHigh, bulk, mix, out dA, out dB);
                            double a = aHigh ? nA - bulk : nA + bulk, b = aHigh ? nB + bulk : nB - bulk;
                            worst = Math.Max(worst, Math.Abs(a * (tA + dA) + b * (tB + dB) - nA * tA - nB * tB) / (nA * tA + nB * tB));
                            double lo = Math.Min(tA, tB) - 1e-9, hi = Math.Max(tA, tB) + 1e-9;
                            if (nB > 0.0 && (tA + dA < lo || tA + dA > hi || tB + dB < lo || tB + dB > hi)) True("a door leaves a room hotter or colder than either was", false);
                        }
        True("air through a door makes or loses heat: " + worst.ToString("E1"), worst < 1e-12);
        // Equal rooms, 100 kPa at 300 K and 10 kPa at 250 K, wide open for long enough: one temperature for both.
        double p = 100.0 / 300.0, q = 10.0 / 250.0, flow = 90.0 / (300.0 * 2.0), da, db;
        Exchange.Heat(p, 300.0, q, 250.0, true, flow, 1.0, out da, out db);
        Near("door, the full room", 300.0 + da, (100.0 + 10.0) / (p + q), 1e-9);
        Near("door, the empty room", 250.0 + db, (100.0 + 10.0) / (p + q), 1e-9);
    }

    private static void Skips()
    {
        Near("a skip it ran a quarter of", Exchange.Charge(21600.0, 6.0, 21600.0, 0.0011), 6.0, 1e-9);
        Near("no skip worked through", Exchange.Charge(21600.0, 0.0, 0.0, 0.001), 21.6, 1e-9);
        Near("a gap longer than what was worked through", Exchange.Charge(7200.0, 2.0, 3600.0, 0.001), 5.6, 1e-9);
        Near("a gap cut short", Exchange.Charge(1800.0, 2.0, 3600.0, 0.001), 1.0, 1e-9);
    }

    private static int Main()
    {
        SameAsBefore();
        Tables();
        Sharing();
        Clear();
        Doors();
        Skips();
        Console.WriteLine();
        Console.WriteLine(_passed + " passed, " + _failed + " failed");
        return _failed == 0 ? 0 : 1;
    }
}
