using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;

// Checks Ad Aspera's orbit fixes against the game's own BodyOrbit, outside the game.
// Run with tools/orbit-tests.sh. Uses the real Assembly-CSharp; nothing here needs Unity running, and no
// Harmony: the game's UpdateTime is called as it is, and Rails.Update called where the patch would call it.
//  1. Positions placed by Rails.Update are bit-for-bit the game's.
//  2. Velocities from Rails match a fine centred difference of the game's own positions.
//  3. The game's stock velocity, as it stands frame by frame, for comparison.
//  4. Cost: orbit solves and time for a minute of frames, stock against Rails.
//  5. The fitted-orbit gravity: every place the game uses the true constant, and the figure that pulls ships.
//  6. Hold station, in HoldTests.cs.
//  7. Fit and release (super fast-forward, docked groups), in ReleaseTests.cs.
//  8. Carried gravity (free ships carried along with their body), in CarryTests.cs.
//  9. Accurate step, in AccurateTests.cs.
// 10. Traffic (ships on lift rotors alone; ships out of play at a station), in TrafficTests.cs.
// 11. Suit scrubbers (the game's search of a suit's contents; the scrubber's sum), in ScrubberTests.cs.
// 12. Weights of gas vessels, below.
// 13. The refuel kiosk's gas rows, in KioskTests.cs.
// The test classes and the mod keep their state in statics, so the work is shared between processes, not threads: see
// Sections, and Rows.cs for the long tables. One section alone: orbit-tests.sh traffic
internal static class OrbitTests
{
    private const double AU = 149597870700.0;
    private delegate bool OwnFn(BodyOrbit bo, double t, bool corrected, out double x, out double y, out double vx, out double vy);
    private delegate bool VelFn(BodyOrbit bo, double t, bool corrected, out double vx, out double vy);

    private static int failures, passes;
    private static Func<BodyOrbit, double, bool, bool, bool> railsUpdate;
    private static OwnFn own;
    private static VelFn velocityAt;
    private static Func<double, double, double> solveBigE;

    private static void Check(bool ok, string what)
    {
        if (Rows.Flying) throw new InvalidOperationException("a check before the shared rows: " + what);
        if (ok) passes++; else { failures++; Console.WriteLine("FAIL: " + what); }
    }

    private delegate double SolveFn(double m, double e, out double rate);
    private static FieldInfo solvesField;
    private static long Solves() { return (long)solvesField.GetValue(null); }

    // The game's BodyOrbit.UpdateTime line for line, with its parents done the same way, so its orbit solves can
    // be counted. Its position step is Rails.Own's, which check 1 shows is the game's to the bit.
    private static void Stock(BodyOrbit bo, double dTime, bool bCorrectTimes, bool bCalcV)
    {
        if (bCalcV)
        {
            double num = bo.dVelCalcLast - dTime;
            if (num > 1.5 || num < -1.5)
            {
                bo.dVelCalcLast = dTime;
                Stock(bo, dTime - 1.0, bCorrectTimes, false);
                double x0 = bo.dXReal, y0 = bo.dYReal;
                Stock(bo, dTime, bCorrectTimes, false);
                bo.dVelX = bo.dXReal - x0;
                bo.dVelY = bo.dYReal - y0;
            }
        }
        if (bo.dTimeCalcLast != dTime)
        {
            double x, y, vx, vy;
            own(bo, dTime, bCorrectTimes, out x, out y, out vx, out vy);
            if (bo.boParent != null)
            {
                Stock(bo.boParent, dTime, bCorrectTimes, false);
                x += bo.boParent.dXReal;
                y += bo.boParent.dYReal;
            }
            bo.dXReal = x;
            bo.dYReal = y;
            bo.dTimeCalcLast = dTime;
        }
    }

    // Rails.Update standing in for every UpdateTime of a frame, as the patch does in the game. In the game the
    // parent's own UpdateTime inside goes through Rails too; here it is the game's, which places it the same.
    private static void RailsFrame(List<BodyOrbit> tree, double t)
    {
        foreach (BodyOrbit bo in tree) railsUpdate(bo, t, true, true);
    }

    // A small solar system: real periods and eccentricities from the game's star_system.json, sizes from
    // Kepler's third law as the game works them out for stations, plus orbits made up to cover the edges.
    // Parents come before their children, as in the game's list.
    internal static List<BodyOrbit> Build()
    {
        var all = new List<BodyOrbit>();
        Func<string, double, double, double, double, double, BodyOrbit, BodyOrbit> add = (name, periodYr, e, aries, massKg, parentMass, parent) =>
        {
            double a = Math.Pow(Math.Abs(periodYr), 2.0 / 3.0) * Math.Pow(parentMass / 1.9891E+30, 1.0 / 3.0);
            var bo = new BodyOrbit(name, a * (1 - e), a * (1 + e), aries, e, periodYr, 1000.0, massKg, 1.0, parent);
            all.Add(bo);
            return bo;
        };
        BodyOrbit sol = new BodyOrbit("Sol", 0.0001, 0.0001, 0, 0, 1, 695510, 1.9891E+30, 24.47, null);
        all.Add(sol);
        double ms = 1.9891E+30;
        add("Mercury", 0.241, 0.206, 10, 3.3e23, ms, sol);
        BodyOrbit venus = add("Venus", 0.615, 0.0067, 50, 4.87e24, ms, sol);
        BodyOrbit earth = add("Earth", 1.0, 0.0167, 100, 5.97e24, ms, sol);
        add("Luna", 0.074794521, 0.0549, 30, 7.35e22, 5.97e24, earth);
        BodyOrbit mars = add("Mars", 1.88, 0.094, 200, 6.42e23, ms, sol);
        add("Phobos", 0.000873973, 0.0151, 5, 1.07e16, 6.42e23, mars);
        BodyOrbit jup = add("Jupiter", 11.862, 0.0489, 300, 1.898e27, ms, sol);
        BodyOrbit gan = add("Ganymede", 0.0196, 0.0013, 70, 1.48e23, 1.898e27, jup);
        add("Pasiphae (retrograde)", -2.093369863, 0.2953, 80, 3e17, 1.898e27, jup);
        add("1036 Ganymed", 4.35, 0.5335, 120, 1e16, ms, sol);
        add("Sedna", 11400, 0.855, 140, 1e21, ms, sol);
        BodyOrbit sat = add("Saturn", 29.46, 0.056, 20, 5.68e26, ms, sol);
        BodyOrbit titan = add("Titan", 0.043684932, 0.0288, 60, 1.345e23, 5.68e26, sat);
        add("SVIR (Titan station)", 0.0006, 0.0011, 0, 1e5, 1.345e23, titan);
        // VORB: a station given periapsis and apoapsis, period from the game's own gravity (CalculatePeriodFromPAET).
        double perh = 4.345e-05, aph = 0.000116, sma = (perh + aph) / 2;
        double years = Math.PI * 2.0 * Math.Sqrt(sma * sma * sma / (double)1.961818E-44f / 4.87e24) / 31556926.0;
        all.Add(new BodyOrbit("VORB (Venus station)", perh, aph, 0, 0, years, 1, 1e5, 1, venus));
        all.Add(new BodyOrbit("VNCA (Venus cloud city)", 4.07910137e-05, 4.07910137e-05, 180, 0, 0.0327626, 1, 1e5, 1, venus));
        add("Ganymede e=0 station", 0.0196, 0.0, 0, 1e5, 1.48e23, gan);
        var ship = add("Ship orbit, low Earth, retro", 92.0 * 60 / 31556926.0, 0.001, 45, 1e5, 5.97e24, earth);
        ship.nOrbitDirection = -1;
        foreach (double e in new[] { 0.0, 0.05, 0.3, 0.6, 0.79, 0.8, 0.85, 0.95 })
            add("Synthetic e=" + e, 0.01, e, 33, 1e5, 1e25, null);
        return all;
    }

    /// <summary>
    /// A part of the tests that stands alone: its own process can run it, and every check belongs to exactly one.
    /// Shares: how many processes fly its table's rows between them (Rows); 1 for a section run whole.
    /// Alone: it checks a time on the clock, so nothing else of ours may be running beside it.
    /// </summary>
    private sealed class Section
    {
        public string Name; public int Shares = 1; public bool Gap, Alone; public Action<Assembly, Action<bool, string>> Run;
    }

    // In the order they print. Keep each process under about 25 s: raise Shares, or split the section.
    private static readonly Section[] Sections =
    {
        new Section { Name = "rails", Run = RailsRun },
        // 6. Hold station: the mod's HoldLaw against the game's HoldStationAutoPilot, in the game's flight model.
        new Section { Name = "hold", Gap = true, Shares = 3, Run = HoldTests.Run },
        new Section { Name = "hold-carried", Shares = 3, Run = HoldTests.RunCarried },
        new Section { Name = "hold-limits", Run = HoldTests.RunLimits },
        new Section { Name = "hold-hover", Run = HoldTests.RunHover },
        // 7. Fit an orbit to a coasting ship and let it go: single ships and docked groups.
        new Section { Name = "release", Gap = true, Run = (mod, check) => ReleaseTests.Run(mod, check, Build) },
        // 8. Carried gravity: free ships carried along with the body that pulls them.
        new Section { Name = "carry", Gap = true, Run = CarryTests.Run },
        new Section { Name = "carry-rest", Run = CarryTests.RunCancellation },
        new Section { Name = "carry-orbit", Shares = 3, Run = CarryTests.RunCoOrbit },
        new Section { Name = "carry-bounds", Run = CarryTests.RunBounds },
        // 9. The accurate step.
        new Section { Name = "accurate", Run = CarryTests.RunAccurate },
        new Section { Name = "accurate-cost", Alone = true, Run = CarryTests.RunAccurateCost },
        new Section { Name = "accurate-hold", Shares = 3, Run = CarryTests.RunHoldAccurate },
        new Section { Name = "accurate-flight", Shares = 18, Run = CarryTests.RunAIFlight },
        // 10. Traffic: ships on lift rotors alone, and ships out of play at a station.
        new Section { Name = "traffic", Gap = true, Run = CarryTests.RunTraffic },
        // 11. Suit scrubbers.
        new Section { Name = "scrubber", Gap = true, Run = ScrubberTests.Run },
        // 13. The refuel kiosk's gas rows.
        new Section { Name = "kiosk", Gap = true, Run = KioskTests.Run },
        // 14. The air of eight bodies, and the views of the worlds below.
        new Section { Name = "air", Gap = true, Run = AirTests.Run },
        new Section { Name = "views", Run = ViewTests.Run },
        // 12. Weights of gas vessels.
        new Section { Name = "weights", Gap = true, Run = Weights },
    };

    // orbit-tests.exe <AdAspera.dll>                      every section, one after another
    // orbit-tests.exe <AdAspera.dll> plan                 the sections: name, shares, and whether to run it alone
    // orbit-tests.exe <AdAspera.dll> <section>            one section, whole
    // orbit-tests.exe <AdAspera.dll> <section> 2/3 <dir>  fly the second third of its rows into the folder; no checks
    // orbit-tests.exe <AdAspera.dll> <section> rows <dir> print and check it from the rows in the folder
    private static int Main(string[] args)
    {
        if (args.Length == 2 && args[1] == "plan")
        {
            foreach (Section s in Sections) Console.WriteLine(s.Name + " " + s.Shares + " " + (s.Alone ? "alone" : "beside"));
            return 0;
        }
        Assembly mod = Assembly.LoadFrom(args[0]);
        Section[] run = args.Length > 1 ? Sections.Where(s => s.Name == args[1]).ToArray() : Sections;
        if (run.Length == 0 || args.Length == 3 || args.Length > 4)
        {
            Console.WriteLine("No such section, or not its arguments: " + string.Join(" ", args.Skip(1)) + ". Sections: " + string.Join(", ", Sections.Select(s => s.Name)) + ".");
            return 2;
        }
        if (args.Length == 4)
        {
            string[] part = args[2].Split('/');
            if (part.Length == 2) Rows.Fly(args[1], int.Parse(part[0]), int.Parse(part[1]), args[3]);
            else Rows.Collect(args[1], args[3]);
        }
        try
        {
            foreach (Section s in run)
            {
                if (s.Gap) Console.WriteLine();
                s.Run(mod, Check);
            }
            Rows.Finished();
        }
        catch (Rows.Done) { return 0; }
        Console.WriteLine();
        Console.WriteLine(passes + " passed, " + failures + " failed.");
        return failures == 0 ? 0 : 1;
    }

    /// <summary>Checks 0 to 5: the orbits themselves, their cost, and the gravity figures.</summary>
    private static void RailsRun(Assembly mod, Action<bool, string> check)
    {
        Type rails = mod.GetType("AdAspera.Rails", true);
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        railsUpdate = (Func<BodyOrbit, double, bool, bool, bool>)Delegate.CreateDelegate(typeof(Func<BodyOrbit, double, bool, bool, bool>), rails.GetMethod("Update", any));
        own = (OwnFn)Delegate.CreateDelegate(typeof(OwnFn), rails.GetMethod("Own", any));
        velocityAt = (VelFn)Delegate.CreateDelegate(typeof(VelFn), rails.GetMethod("VelocityAt", any));
        solveBigE = (Func<double, double, double>)Delegate.CreateDelegate(typeof(Func<double, double, double>), typeof(BodyOrbit).GetMethod("SolveBigE", any));
        // Rails counts every orbit solve it makes (the stock copy below shares its position step, so is counted too).
        solvesField = rails.GetField("Solves", any);
        var railsSolve = (SolveFn)Delegate.CreateDelegate(typeof(SolveFn), rails.GetMethod("Solve", any));

        // 0. Rails' solver is the game's, to the bit, across eccentricities and anomalies (negative ones too).
        {
            var r0 = new Random(7);
            int differ = 0, n = 0;
            foreach (double e in new[] { 0.0, 1e-4, 0.0167, 0.2, 0.5, 0.79, 0.8, 0.855, 0.95, 0.999 })
                for (int k = 0; k < 20000; k++)
                {
                    double m = (r0.NextDouble() - 0.3) * 40.0;
                    double rate;
                    if (railsSolve(m, e, out rate) != solveBigE(m, e)) differ++;
                    n++;
                }
            Check(differ == 0, "Rails' anomaly differs from the game's in " + differ + " of " + n);
            Console.WriteLine("Anomaly solver: " + (n - differ) + " of " + n + " identical to the game's.");
        }

        var rnd = new Random(12345);
        double t0 = 6.56e10;          // the game's clock in a current save, in seconds
        double[] times = Enumerable.Range(0, 400).Select(i => t0 + rnd.NextDouble() * 3.0e9).ToArray();

        // 1. Bit-for-bit positions: the game's own UpdateTime on one copy, Rails.Update on another, and the
        //    line-for-line stock copy used for counting on a third.
        List<BodyOrbit> game = Build(), mine = Build(), copy = Build();
        int mismatches = 0, copyMismatches = 0, cases = 0;
        foreach (double t in times)
            for (int i = 0; i < game.Count; i++)
            {
                game[i].UpdateTime(t, true, false);
                railsUpdate(mine[i], t, true, false);
                Stock(copy[i], t, true, false);
                cases++;
                if (mine[i].dXReal != game[i].dXReal || mine[i].dYReal != game[i].dYReal) mismatches++;
                if (copy[i].dXReal != game[i].dXReal || copy[i].dYReal != game[i].dYReal) copyMismatches++;
            }
        Check(mismatches == 0, "positions differ from the game's in " + mismatches + " of " + cases + " cases");
        Check(copyMismatches == 0, "the stock copy differs from the game in " + copyMismatches + " cases");
        Console.WriteLine("Positions: Rails " + (cases - mismatches) + " of " + cases + " identical to the game's, bit for bit (stock copy " + (cases - copyMismatches) + ").");

        // 3 and 4. A minute of play at 60 frames a second, every orbit updated each frame as StarSystem.Update
        //    does: the game's stock velocity error frame by frame, and the solves both ways.
        int frames = 3600;
        List<BodyOrbit> stockTree = Build(), gameTree = Build();
        var stockErr = new List<double>[stockTree.Count];
        for (int i = 0; i < stockTree.Count; i++) stockErr[i] = new List<double>();
        long stockSolves = 0;
        int copyVelDiffers = 0;
        double tl = t0 + 1234.5;
        for (int f = 0; f < frames; f++)
        {
            tl += 1.0 / 60.0;
            long before = Solves();
            foreach (BodyOrbit bo in stockTree) Stock(bo, tl, true, true);
            stockSolves += Solves() - before;
            foreach (BodyOrbit bo in gameTree) bo.UpdateTime(tl);
            if (f < 300) continue;
            for (int i = 0; i < stockTree.Count; i++)
            {
                if (stockTree[i].dVelX != gameTree[i].dVelX || stockTree[i].dVelY != gameTree[i].dVelY) copyVelDiffers++;
                double vx, vy;
                velocityAt(gameTree[i], tl, true, out vx, out vy);
                double ex = gameTree[i].dVelX - vx, ey = gameTree[i].dVelY - vy;
                stockErr[i].Add(Math.Sqrt(ex * ex + ey * ey) * AU);
            }
        }
        Check(copyVelDiffers == 0, "stock copy velocity differs from the game's " + copyVelDiffers + " times");
        List<BodyOrbit> railTree = Build();
        long start = Solves();
        tl = t0 + 1234.5;
        for (int f = 0; f < frames; f++) { tl += 1.0 / 60.0; RailsFrame(railTree, tl); }
        long railSolves = Solves() - start;

        // Time: the game's own UpdateTime for stock, Rails.Update for the mod.
        int rounds = 20;
        List<BodyOrbit> timeA = Build(), timeB = Build();
        var sw = Stopwatch.StartNew();
        tl = t0;
        for (int f = 0; f < frames * rounds; f++) { tl += 1.0 / 60.0; foreach (BodyOrbit bo in timeA) bo.UpdateTime(tl); }
        double stockMs = sw.Elapsed.TotalMilliseconds;
        sw = Stopwatch.StartNew();
        tl = t0;
        for (int f = 0; f < frames * rounds; f++) { tl += 1.0 / 60.0; RailsFrame(timeB, tl); }
        double railMs = sw.Elapsed.TotalMilliseconds;

        // 2. Velocity against a centred difference of the game's own positions (its UpdateTime, unchanged).
        //    Checked near the start of the game's clock: at today's date (6.6e10 s) a double counts time in steps
        //    of 7.6e-6 s, so the game's own positions are a staircase on that scale and no difference taken from
        //    them can be trusted to better than about 1e-5 of the speed. Near zero the steps are 1e-10 s.
        //    Times are after zero, as the game's always are (its clock and period shifts are positive), so the mean
        //    anomaly is in 0 to 2 pi except on backwards periods.
        double[] early = Enumerable.Range(0, 400).Select(i => rnd.NextDouble() * 2.0e6).ToArray();
        Console.WriteLine();
        Console.WriteLine(string.Format("{0,-30} {1,11} {2,10} {3,8} {4,13} {5,13}", "Velocity error, m/s", "Rails max", "relative", "skipped", "stock max", "stock median"));
        List<BodyOrbit> refTree = Build(), velTree = Build();
        for (int i = 0; i < velTree.Count; i++)
        {
            BodyOrbit bo = velTree[i], rf = refTree[i];
            // The reference is taken at several steps, from half a second up to a ten-thousandth of the orbit, and
            // the best kept: a small step is swamped by rounding far out (Sedna), a large one may straddle one of
            // the jumps the game's solver makes where its step count changes (a difference across a jump means
            // nothing, and only ever makes the error look larger). A step whose two-sided checks disagree is
            // taken to straddle a jump and not used; a sample with no usable step at all is counted as skipped.
            double hMax = Math.Max(0.5, Math.Abs(bo.fPeriod) * 1e-4);
            double maxErr = 0.0, maxRel = 0.0;
            int skipped = 0, worse = 0;
            foreach (double t in early)
            {
                var chain = new List<BodyOrbit>();
                for (BodyOrbit up = bo.boParent; up != null; up = up.boParent) chain.Insert(0, up);
                foreach (BodyOrbit up in chain) railsUpdate(up, t, true, true);
                railsUpdate(bo, t, true, true);
                double vx = bo.dVelX, vy = bo.dVelY;
                double best = double.MaxValue, bestRounding = 0.0, speed = Math.Sqrt(vx * vx + vy * vy);
                for (double h = 0.5; h <= hMax * 1.0001; h *= 10.0)
                {
                    Func<double, double[]> at = tt => { rf.UpdateTime(tt, true, false); return new[] { rf.dXReal, rf.dYReal }; };
                    double[] p2 = at(t + h), p1 = at(t - h), p4 = at(t + 2 * h), p3 = at(t - 2 * h);
                    double rx = (8 * (p2[0] - p1[0]) - (p4[0] - p3[0])) / (12 * h);
                    double ry = (8 * (p2[1] - p1[1]) - (p4[1] - p3[1])) / (12 * h);
                    double fx = (p2[0] - p1[0]) / (2 * h), gx = (p4[0] - p3[0]) / (4 * h);
                    double fy = (p2[1] - p1[1]) / (2 * h), gy = (p4[1] - p3[1]) / (4 * h);
                    // Rounding of the game's positions alone: a few units in the last place, over the step.
                    double rounding = 4.0 * Math.Max(Math.Abs(p2[0]), Math.Abs(p2[1])) * 2.2e-16 / h;
                    if (Math.Sqrt((fx - gx) * (fx - gx) + (fy - gy) * (fy - gy)) > 1e-6 * speed + 4.0 * rounding) continue;
                    double err = Math.Sqrt((vx - rx) * (vx - rx) + (vy - ry) * (vy - ry));
                    if (err < best) { best = err; bestRounding = rounding; }
                }
                if (best == double.MaxValue) { skipped++; continue; }
                maxErr = Math.Max(maxErr, best * AU);
                if (speed > 0) maxRel = Math.Max(maxRel, best / speed);
                if (best > 1e-7 * speed + bestRounding) worse++;
            }
            var se = stockErr[i].OrderBy(x => x).ToList();
            Console.WriteLine(string.Format("{0,-30} {1,11:G3} {2,10:G2} {3,8} {4,13:G3} {5,13:G3}", bo.strName, maxErr, maxRel, skipped, se.Last(), se[se.Count / 2]));
            // Within a ten-millionth of the speed, beyond what rounding of the positions explains. On orbits of
            // e >= 0.8 the game's solver changes step count often, and those samples are skipped (its position
            // itself jumps there).
            Check(worse == 0 && skipped < early.Length * 2 / 3, bo.strName + ": velocity off by " + maxRel + " of its speed (" + skipped + " skipped, " + worse + " beyond rounding)");
        }

        // Where the game's solver does not settle (e >= 0.8 from a negative mean anomaly, which only a backwards
        // period gives), the velocity falls back to Kepler's and stays finite and of the right size.
        {
            List<BodyOrbit> tree = Build();
            int bad = 0, n = 0;
            foreach (BodyOrbit bo in tree.Where(b => b.fEcc >= 0.8 && b.boParent == null))
                for (int k = 0; k < 2000; k++)
                {
                    double t = -rnd.NextDouble() * 1e7, vx, vy;
                    velocityAt(bo, t, true, out vx, out vy);
                    double a = (bo.fPerh + (bo.fAxis1 - bo.fPerh)) / 2.0, speed = Math.Sqrt(vx * vx + vy * vy);
                    double fastest = 2 * Math.PI * a / Math.Abs(bo.fPeriod) * Math.Sqrt((1 + bo.fEcc) / (1 - bo.fEcc));
                    n++;
                    if (double.IsNaN(speed) || speed > 1.01 * fastest) bad++;
                }
            Check(bad == 0, "unsettled anomaly gave " + bad + " wild velocities of " + n);
        }

        // The anomaly as the map sometimes asks for it, uncorrected (bCorrectTimes false).
        {
            BodyOrbit bo = velTree.First(b => b.strName == "Synthetic e=0.3");
            double t = 777.0, h = 0.5;
            bo.UpdateTime(t + h, false, false); double x2 = bo.dXReal, y2 = bo.dYReal;
            bo.UpdateTime(t - h, false, false); double x1 = bo.dXReal, y1 = bo.dYReal;
            railsUpdate(bo, t, false, true);
            double rx = (x2 - x1) / (2 * h), ry = (y2 - y1) / (2 * h);
            double rel = Math.Sqrt((bo.dVelX - rx) * (bo.dVelX - rx) + (bo.dVelY - ry) * (bo.dVelY - ry)) / Math.Sqrt(rx * rx + ry * ry);
            Console.WriteLine("Uncorrected anomaly (the map's parents): off by " + rel.ToString("G2") + " of the speed.");
            Check(rel < 1e-8, "uncorrected-anomaly velocity off by " + rel);
        }

        // The velocity always belongs to the moment the position is at, whatever order things are asked in.
        {
            List<BodyOrbit> tree = Build();
            BodyOrbit bo = tree.First(b => b.strName == "Phobos");
            double t = t0 + 99.0, vx, vy;
            railsUpdate(bo, t + 5000.0, true, false);    // somewhere else, no velocity asked for
            railsUpdate(bo, t, true, false);             // back, still no velocity asked for
            velocityAt(bo, t, true, out vx, out vy);
            Check(bo.dVelX == vx && bo.dVelY == vy, "velocity left from another moment");
            railsUpdate(bo.boParent, t + 1.0, true, true);    // parent placed by Rails at t+1 ...
            bo.boParent.UpdateTime(t + 3.0, true, true);      // ... then moved on by the game, which refreshes its own velocity
            bo.boParent.UpdateTime(t + 1.0, true, false);     // and back: its stored velocity is not for t+1 any more
            railsUpdate(bo, t + 1.0, true, true);
            velocityAt(bo, t + 1.0, true, out vx, out vy);
            double ex = bo.dVelX - vx, ey = bo.dVelY - vy;
            Check(Math.Sqrt(ex * ex + ey * ey) * AU < 1e-6, "child took a parent velocity from another moment");
        }

        Console.WriteLine();
        Console.WriteLine("Cost, " + railTree.Count + " orbits, one minute at 60 frames a second: orbit solves stock " + stockSolves + ", Rails " + railSolves + ".");
        Console.WriteLine("Time for " + rounds + " such minutes: stock " + stockMs.ToString("F0") + " ms, Rails " + railMs.ToString("F0") + " ms (per frame: stock " +
            (stockMs * 1000 / (frames * rounds)).ToString("F1") + " us, Rails " + (railMs * 1000 / (frames * rounds)).ToString("F1") + " us).");
        Check(railSolves <= stockSolves, "Rails solves more orbits than the game");

        // 5. Where the game uses the true gravitational constant (ldc.r8 or ldc.r4 within 1% of 6.674e-11).
        Console.WriteLine();
        var where = new List<string>();
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        Type[] types;
        try { types = typeof(BodyOrbit).Assembly.GetTypes(); }
        catch (ReflectionTypeLoadException e) { types = e.Types.Where(x => x != null).ToArray(); }
        foreach (Type ty in types)
            foreach (MethodBase m in ty.GetMethods(all).Cast<MethodBase>().Concat(ty.GetConstructors(all)))
            {
                byte[] il;
                try { MethodBody body = m.GetMethodBody(); if (body == null) continue; il = body.GetILAsByteArray(); } catch (Exception) { continue; }
                for (int k = 0; k < il.Length; k++)
                {
                    if (il[k] == 0x23 && k + 9 <= il.Length && Math.Abs(Math.Abs(BitConverter.ToDouble(il, k + 1)) / 6.674e-11 - 1) < 1e-4) where.Add(ty.Name + "." + m.Name + " (double)");
                    if (il[k] == 0x22 && k + 5 <= il.Length && Math.Abs(Math.Abs(BitConverter.ToSingle(il, k + 1)) / 6.674e-11f - 1) < 1e-4f) where.Add(ty.Name + "." + m.Name + " (float)");
                }
            }
        Console.WriteLine("True gravitational constant in the game's code: " + string.Join(", ", where) + ".");
        // 1.1.0.4 fits the orbit in CreateBOFromShip; the beta renamed it CreateBOFromSitu.
        Check(where.Count(w => w == "BodyOrbit.CreateBOFromShip (double)" || w == "BodyOrbit.CreateBOFromSitu (double)") == 1, "the orbit fit should hold the constant once");
        Check(where.Count(w => w.StartsWith("BodyOrbit.IsEscaping")) == 1, "IsEscaping should hold the constant once (negated)");
        // Left alone, and accounted for: GetOrbitW (derelicts held round a body) and GravRadius (a map ring).
        Check(where.Count == 4 && where.Contains("BodyOrbit.GetOrbitW (double)") && where.Contains("BodyOrbit.get_GravRadius (double)"), "the true constant is used somewhere not accounted for");
        Type gravity = mod.GetType("AdAspera.OrbitGravityPatch", true);
        double gGame = (double)gravity.GetMethod("Game", any).Invoke(null, null);
        double exact = (double)1.961818E-44f * 149597863936.0 * 149597863936.0 * 149597863936.0;
        Console.WriteLine("Gravity that pulls ships: " + gGame.ToString("G6") + " m3/kg/s2, " + ((1 - gGame / 6.6740800386266841E-11) * 100).ToString("F2") + "% under the true constant.");
        Check(gGame == exact, "the game's gravity figure is not what ships feel");
    }

    /// <summary>
    /// 12. Tank weights: the mod's own routine run on definitions as the game has them (1.1.0.13), with its setting on.
    /// Vessels in a save are set to the same table by difference (TankWeights.Apply), which needs the running game.
    /// </summary>
    private static void Weights(Assembly mod, Action<bool, string> check)
    {
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
        Type plugin = mod.GetType("AdAspera.Plugin", true);
        FieldInfo setting = plugin.GetField("TankWeights", any), log = plugin.GetField("Log", any);
        object on = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(setting.FieldType);
        setting.FieldType.GetField("_typedValue", any).SetValue(on, true);
        setting.SetValue(null, on);
        log.SetValue(null, Activator.CreateInstance(log.FieldType, "tests"));

        // Name, the game's weight, the mod's.
        object[][] vessels =
        {
            new object[] { "ItmCanisterO2Small", 11.0, 2.0 }, new object[] { "ItmCanister01", 70.0, 230.0 }, new object[] { "ItmRTAN2", 115.0, 230.0 },
            new object[] { "ItmCanisterN2Big", 1500.0, 4000.0 }, new object[] { "ItmCanisterN2BigLoose", 1500.0, 4000.0 },
            // Rated 500 kPa: left as the game has them.
            new object[] { "ItmCanisterLH03", 500.0, 500.0 }, new object[] { "ItmCanisterLHe01", 300.0, 300.0 }, new object[] { "ItmCanisterLHe02", 1500.0, 1500.0 },
        };
        DataHandler.dictCOs = new Dictionary<string, JsonCondOwner>();
        foreach (object[] v in vessels)
            DataHandler.dictCOs[(string)v[0]] = new JsonCondOwner { strName = (string)v[0], aStartingConds = new[] { "IsAirtight=1.0x1", "StatMass=1.0x" + ((double)v[1]).ToString("0.0"), "StatBasePrice=1.0x410" } };
        mod.GetType("AdAspera.TankWeights", true).GetMethod("Definitions", any).Invoke(null, null);
        Console.WriteLine("Tank weights: definitions as the mod leaves them.");
        foreach (object[] v in vessels)
        {
            string[] lines = DataHandler.dictCOs[(string)v[0]].aStartingConds;
            double kg = double.Parse(lines[1].Substring(lines[1].IndexOf('x') + 1), System.Globalization.CultureInfo.InvariantCulture);
            Check(kg == (double)v[2] && lines[0] == "IsAirtight=1.0x1" && lines[2] == "StatBasePrice=1.0x410",
                v[0] + " should weigh " + v[2] + " kg with nothing else changed, has " + string.Join(", ", lines));
            Console.WriteLine("  " + ((string)v[0]).PadRight(24) + v[1] + " -> " + kg + " kg");
        }
        // The deck the big tank is built into: 55 kg a tile over 7x7 tiles, off a vessel of 6.7 t.
        Check(Math.Abs(6700.0 - 55.0 * 49.0 - 4000.0) < 10.0, "4.0 t should be the 6.7 t vessel less 55 kg a tile of deck framing");
    }
}
