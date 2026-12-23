// Fixtures for the pilot's course checks and detours. Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Torchship;

internal static partial class TorchTests
{
    private const double Km = 1000.0;

    private static Obstacle Still(string name, double x, double y, double limit, double solid = 0.0)
    {
        return new Obstacle { Name = name, Solid = solid, KeepOut = limit, Limit = limit, Where = (double t, out double bx, out double by) => { bx = x; by = y; } };
    }

    private static Obstacle Moving(string name, double x, double y, double vx, double vy, double t0, double limit)
    {
        return new Obstacle { Name = name, KeepOut = limit, Limit = limit, Where = (double t, out double bx, out double by) => { bx = x + vx * (t - t0); by = y + vy * (t - t0); } };
    }

    private static Obstacle Circling(string name, Obstacle parent, double radius, double period, double phase, double limit)
    {
        Obstacle o = new Obstacle { Name = name, KeepOut = limit, Limit = limit, Parent = parent, Reach = radius + limit, Step = period / 16.0 };
        o.Where = (double t, out double bx, out double by) =>
        {
            double px, py; parent.Where(t, out px, out py);
            double a = phase + 2.0 * Math.PI * t / period;
            bx = px + radius * Math.Cos(a); by = py + radius * Math.Sin(a);
        };
        return o;
    }

    private static DetourRequest Request(TorchState start, double destX, double destY, double destVx, double destVy, params Obstacle[] bodies)
    {
        DetourRequest q = new DetourRequest();
        q.Start = start; q.Hw = Hw(2, 2, 2); q.Limits = Limits(false, true, 1.2); q.Cfg = Cfg; q.G = 3.0; q.SpeedLimit = 0.00020039887409959505 * AU;
        q.DestX = destX; q.DestY = destY; q.DestVx = destVx; q.DestVy = destVy;
        q.Bodies = new List<Obstacle>(bodies);
        q.Sides = new Dictionary<string, double[]>();
        return q;
    }

    private static TorchState At(double x, double y, double vx, double vy)
    {
        TorchState s = Ship(38500.0, 10432.0, 10432.0 * 10.0 / 3.0);
        s.X = x; s.Y = y; s.Vx = vx; s.Vy = vy; s.Epoch = 1.0e9;
        return s;
    }

    private static double He3Used(DetourRequest q, DetourPlan p) { return q.Start.He3 - p.End.He3 + p.Short; }

    /// <summary>Everything a detour must hold to: clear of every body at the right time, inside the limit at every slice, ending at rest at the destination, and its time and fuel those the steps fly.</summary>
    private static void Holds(string name, DetourRequest q, DetourPlan p)
    {
        True(name + ": a course is found (" + (p.Why ?? "ok") + ")", p.Ok);
        if (!p.Ok) return;
        foreach (Obstacle o in q.Bodies)
        {
            Approach c = KeepOut.Closest(p.Rails, o);
            True("  clear of " + o.Name + ": " + (c.Distance / Km).ToString("N0") + " km against " + (o.Limit / Km).ToString("N0"), !c.Incomplete && c.Distance >= o.Limit);
        }
        double worst = 0.0;
        for (int i = 1; i < p.Rails.Count; i++)
        {
            double dt = p.Rails[i].T - p.Rails[i - 1].T;
            if (dt > 0.0) worst = Math.Max(worst, Dist(p.Rails[i].Vx - p.Rails[i - 1].Vx, p.Rails[i].Vy - p.Rails[i - 1].Vy) / dt / Cfg.G0);
        }
        True("  the drive's figure never over the limit: " + p.Peak.Whole.ToString("0.000") + " g", p.Peak.Whole <= q.G + 1e-9);
        True("  nor the acceleration between waypoints the game flies: " + worst.ToString("0.000") + " g", worst <= q.G * (1.0 + 1e-6));
        double sum = 0.0;
        foreach (CourseStep s in p.Steps) sum += s.Seconds;
        Near("  takes the time its steps add up to", p.End.Epoch - q.Start.Epoch, sum, 1e-9);
        True("  ends at the destination (miss " + p.Miss.ToString("0.###") + " m)", p.Miss < 1000.0);
        True("  at rest there", Dist(p.End.Vx - q.DestVx, p.End.Vy - q.DestVy) < 1.0);
        double again = 0.0;
        List<RailPoint> rails = new List<RailPoint>();
        TorchState e = Rails.Fly(q.Start, q.Hw, q.Limits, q.Cfg, q.G, p.Steps, rails, ref again, null);
        Near("  its fuel is what the steps burn", e.He3 - again, p.End.He3 - p.Short, 1e-12);
        True("  never stops on the way", NoStop(q, p));
        True("  the as-flown check clears the course it gives", !KeepOut.First(p.Rails, q.Bodies, q.Craft).Found);
        double length = KeepOut.Length(p.Rails, q.DestVx, q.DestVy), time = p.End.Epoch - q.Start.Epoch;
        True("  no faster on average than its cruising speed", length / time <= p.Speed * (1.0 + 1e-9));
    }

    /// <summary>Between leaving and arriving the ship is never at rest relative to the destination.</summary>
    private static bool NoStop(DetourRequest q, DetourPlan p)
    {
        for (int i = 1; i + 1 < p.Rails.Count; i++)
            if (Dist(p.Rails[i].Vx - q.DestVx, p.Rails[i].Vy - q.DestVy) < 1.0) return false;
        return true;
    }

    private static double Dist(double x, double y) { return Math.Sqrt(x * x + y * y); }

    private static DetourPlan Direct(DetourRequest q)
    {
        DetourRequest d = Request(q.Start, q.DestX, q.DestY, q.DestVx, q.DestVy);
        d.G = q.G; d.SpeedLimit = q.SpeedLimit;
        return Detour.Plan(d);
    }

    private static void Costs(string name, DetourRequest q, DetourPlan straight, DetourPlan bent)
    {
        if (!straight.Ok || !bent.Ok) return;
        double ts = straight.End.Epoch - q.Start.Epoch, tb = bent.End.Epoch - q.Start.Epoch;
        double fs = He3Used(q, straight), fb = He3Used(q, bent);
        double ls = KeepOut.Length(straight.Rails, q.DestVx, q.DestVy), lb = KeepOut.Length(bent.Rails, q.DestVx, q.DestVy);
        Console.WriteLine("  " + name + ": straight " + (ts / 3600.0).ToString("0.00") + " h, " + fs.ToString("0") + " kg He3, " + (ls / AU).ToString("0.0000") + " AU; round "
            + (tb / 3600.0).ToString("0.00") + " h, " + fb.ToString("0") + " kg He3, " + (lb / AU).ToString("0.0000") + " AU: +" + ((tb - ts) / 60.0).ToString("0.0") + " min, +"
            + (fb - fs).ToString("0.0") + " kg (" + (100.0 * (fb - fs) / fs).ToString("0.0") + "%), +" + ((lb - ls) / Km).ToString("N0") + " km; peak " + bent.Peak.Whole.ToString("0.00") + " g, cruise "
            + (bent.Speed / Km).ToString("N0") + " km/s, " + bent.Rounds + " rounds");
    }

    private static void Avoid()
    {
        Console.WriteLine("Pilot: keep-out limits");
        Near("an origin inside the keep-out lowers it to 98% of its distance", KeepOut.Lowered(7042 * Km, 6052 * Km, 6500 * Km, 1e9, 0.98), 6370 * Km, 1e-12);
        Near("so does a destination (an entry point 50 km over Venus's air data)", KeepOut.Lowered(7042 * Km, 6052 * Km, 1e9, 6452 * Km, 0.98), 6322.96 * Km, 1e-12);
        Near("the lower of the two when both are inside", KeepOut.Lowered(7042 * Km, 6052 * Km, 6500 * Km, 6452 * Km, 0.98), 6322.96 * Km, 1e-12);
        Near("never below the solid body", KeepOut.Lowered(7042 * Km, 6052 * Km, 6100 * Km, 1e9, 0.98), 6052 * Km, 1e-12);
        Near("points outside leave it as set", KeepOut.Lowered(7042 * Km, 6052 * Km, 8000 * Km, 1e9, 0.98), 7042 * Km, 1e-12);
        Near("a Sun keep-out of 0.5 AU with Mercury's 0.35 AU inside it: passing it is held to 0.343 AU", KeepOut.Lowered(0.5 * AU, 695510 * Km, 0.35 * AU, 1.5 * AU, 0.98) / AU, 0.343, 1e-12);

        Console.WriteLine("Pilot: the check");
        DetourRequest q0 = Request(At(-0.5 * AU, 0, 0, 0), 0.5 * AU, 0, 0, 0);
        DetourPlan line = Detour.Plan(q0);
        True("a straight course is planned with nothing in the way", line.Ok && line.Around.Count == 0);
        Obstacle sideways = Still("off the line", 0.0, 0.2 * AU, 0.05 * AU);
        True("nothing in the way: the check finds nothing (the plot is left as it was)", !KeepOut.First(line.Rails, new[] { sideways }).Found);
        Obstacle grazeOut = Still("just clear", 0.0, 0.05 * AU * 1.001, 0.05 * AU), grazeIn = Still("just inside", 0.0, 0.05 * AU * 0.999, 0.05 * AU);
        True("grazing just outside the limit: nothing found", !KeepOut.First(line.Rails, new[] { grazeOut }).Found);
        Approach graze = KeepOut.First(line.Rails, new[] { grazeIn });
        True("grazing just inside: found", graze.Found);
        Near("  at the nearest point", graze.Distance / AU, 0.04995, 1e-6);
        Approach nearest = KeepOut.Closest(line.Rails, grazeIn);
        Near("the closest approach is exact on a straight course", nearest.Distance / AU, 0.04995, 1e-9);

        // A moon fast on its orbit: Phobos's size and period round a planet that is standing still. The ship crosses the moon's track
        // where the moon is, and then ten minutes later, when it has gone on.
        Obstacle mars = Still("planet", 0.0, 0.0, 3960 * Km);
        double period = 27554.0, r = 9376 * Km, tc = 1.0e9 + 5000.0;
        Obstacle moon = Circling("moon", mars, r, period, 0.3, 12.4 * Km);
        double mx, my; moon.Where(tc, out mx, out my);
        List<RailPoint> cross = new List<RailPoint> { new RailPoint(tc - 5000.0, mx - 5e7, my + 2e7), new RailPoint(tc + 5000.0, mx + 5e7, my - 2e7) };
        KeepOut.Looks = 0;
        Approach m1 = KeepOut.First(cross, new[] { mars, moon });
        True("a course through a fast moon where it is: found", m1.Found && m1.Body == 1);
        Near("  at the moment it is there", m1.T, tc, 1e-7);
        Console.WriteLine("  (" + KeepOut.Looks + " looks at the bodies)");
        List<RailPoint> late = new List<RailPoint> { new RailPoint(tc - 4400.0, mx - 5e7, my + 2e7), new RailPoint(tc + 5600.0, mx + 5e7, my - 2e7) };
        Approach m2 = KeepOut.First(late, new[] { mars, moon });
        double brute = double.PositiveInfinity;
        for (int i = 0; i <= 2000000; i++)
        {
            double f = i / 2000000.0, t = late[0].T + f * (late[1].T - late[0].T), bx, by;
            moon.Where(t, out bx, out by);
            brute = Math.Min(brute, Dist(late[0].X + f * (late[1].X - late[0].X) - bx, late[0].Y + f * (late[1].Y - late[0].Y) - by));
        }
        True("the same course ten minutes later misses it: nothing found (sampled every 5 ms the nearest is " + (brute / Km).ToString("N0") + " km)", !m2.Found && brute > 12.4 * Km);
        Approach m3 = KeepOut.Closest(late, moon);
        Near("  and the closest approach agrees with sampling every 5 ms", m3.Distance, brute, 1e-6);

        Console.WriteLine("Pilot: detours (85 t reference ship, 2/2/2 drive with overdrive, 3 g limit)");
        Stopwatch watch = Stopwatch.StartNew();
        // A body standing in the middle of a 1 AU run, its centre a little off the line.
        Obstacle mid = Still("body mid-course", 0.0, 0.01 * AU, 0.05 * AU);
        DetourRequest q1 = Request(At(-0.5 * AU, 0, 0, 0), 0.5 * AU, 0, 0, 0, mid);
        True("the straight course goes through it", KeepOut.First(line.Rails, q1.Bodies).Found);
        DetourPlan p1 = Detour.Plan(q1);
        Holds("round a body standing in the way", q1, p1);
        True("  on the side the straight course was nearer", p1.Ok && Side(p1, mid) < 0.0);
        Costs("1 AU round a 0.05 AU keep-out", q1, line, p1);

        // A body crossing the course while it is flown: it is where the course would meet it, at the time, not where it was at the start.
        DetourPlan l2 = line;
        double meet = l2.End.Epoch - (l2.End.Epoch - q0.Start.Epoch) * 0.5;
        Obstacle crosser = Moving("crossing body", 0.0, -100000.0 * (meet - 1.0e9), 0.0, 100000.0, 1.0e9, 0.02 * AU);
        True("a body crossing the course at 100 km/s reaches it in the middle", KeepOut.First(l2.Rails, new[] { crosser }).Found);
        True("  but stands well off it at the start", 100000.0 * (meet - 1.0e9) > 2.0 * 0.02 * AU);
        DetourRequest q2 = Request(At(-0.5 * AU, 0, 0, 0), 0.5 * AU, 0, 0, 0, crosser);
        DetourPlan p2 = Detour.Plan(q2);
        Holds("round a body moving across the way", q2, p2);
        Costs("1 AU round a moving 0.02 AU keep-out", q2, line, p2);

        // The Sun at 0.2 AU, between a start at 1 AU moving as Earth does and a destination at 1.5 AU on the far side, moving as Mars does.
        Obstacle sun = Still("Sun", 0.0, 0.0, 0.2 * AU, 695510 * Km);
        DetourRequest q3 = Request(At(-1.0 * AU, 0, 0, -29780.0), 1.5 * AU, 0, 0, 24070.0, sun);
        DetourPlan s3 = Direct(q3);
        True("Earth to Mars across the Sun: the straight course goes through 0.2 AU", s3.Ok && KeepOut.First(s3.Rails, q3.Bodies).Found);
        DetourPlan p3 = Detour.Plan(q3);
        Holds("round the Sun at 0.2 AU", q3, p3);
        Costs("Earth to Mars round the Sun", q3, s3, p3);

        // Two bodies in the way, one on each side of the line.
        Obstacle one = Still("first body", -0.2 * AU, 0.005 * AU, 0.03 * AU), two = Still("second body", 0.25 * AU, -0.005 * AU, 0.03 * AU);
        DetourRequest q4 = Request(At(-0.5 * AU, 0, 0, 0), 0.5 * AU, 0, 0, 0, one, two);
        DetourPlan p4 = Detour.Plan(q4);
        Holds("round two bodies in the way", q4, p4);
        True("  both are gone round", p4.Ok && p4.Around.Count == 2);
        Costs("1 AU round two 0.03 AU keep-outs", q4, line, p4);

        // Leaving from inside a planet's keep-out (Venus Orbital at its lowest, 6,500 km) for somewhere on the planet's far side, with the planet standing still.
        double vk = 6402 * Km * 1.1;
        Obstacle venus = Still("Venus", 0.0, 0.0, vk, 6052 * Km);
        venus.AirTop = 6402 * Km; venus.Air = VenusAir;
        KeepOut.Exempt(venus, 6500 * Km, 0.0, 1.0e9, -2e6 * Km, 0.0, 1.0e9 + 20000.0, 0.98);
        Craft jsla = new Craft { DragPerMass = 91.0 / 82594.0, SafeAccel = 3.0 * Cfg.G0 };
        DetourRequest q5 = Request(At(6500 * Km, 0, 0, 7000.0), -2e6 * Km, 0, 0, 0, venus);
        q5.Craft = jsla;
        DetourPlan s5 = Direct(q5);
        True("from inside the keep-out, straight through the planet", s5.Ok && KeepOut.First(s5.Rails, q5.Bodies).Found);
        DetourPlan p5 = Detour.Plan(q5);
        Holds("leaving from inside the keep-out, round the planet", q5, p5);
        Costs("from 6,500 km round Venus", q5, s5, p5);
        DetourRequest q5b = Request(At(6500 * Km, 0, 0, 7000.0), 2e6 * Km, 0, 0, 0, venus);
        DetourPlan p5b = Detour.Plan(q5b);
        True("from inside the keep-out, straight away from the planet: no detour", p5b.Ok && p5b.Around.Count == 0);

        // Leaving orbit on the planet's far side from the destination, the planet moving away from it at 30 km/s: the burn for the
        // destination points straight through the planet. The course opens with a burn out to the side.
        Obstacle runaway = Moving("Venus", -2e7 * Km, 0.0, -30000.0, 0.0, 1.0e9, vk);
        runaway.Solid = 6052 * Km;
        runaway.AirTop = 6402 * Km; runaway.Air = VenusAir;
        KeepOut.Exempt(runaway, -2e7 * Km - 6500 * Km, 0.0, 1.0e9, 0.0, 0.0, 1.0e9 + 60000.0, 0.98);
        DetourRequest q8 = Request(At(-2e7 * Km - 6500 * Km, 0, -30000.0, 7000.0), 0.0, 0.0, 0.0, 0.0, runaway);
        q8.Craft = jsla;
        DetourPlan s8 = Direct(q8);
        True("leaving orbit on the far side: the straight course goes through the planet", s8.Ok && KeepOut.First(s8.Rails, q8.Bodies).Found);
        DetourPlan p8 = Detour.Plan(q8);
        Holds("leaving orbit on the far side, out to the side first", q8, p8);
        True("  it opens with a burn across its way out, the way its orbit carries it", p8.Ok && p8.Steps.Count > 0 && Math.Abs(p8.Steps[0].DirX) < 0.05 * Math.Abs(p8.Steps[0].DirY) && p8.Steps[0].DirY > 0.0);
        Costs("20 million km from orbit behind a planet", q8, s8, p8);

        // Arriving at an entry point 50 km over Venus's air data on the planet's far side.
        Obstacle venus2 = Still("Venus", 0.0, 0.0, vk, 6052 * Km);
        venus2.AirTop = 6402 * Km; venus2.Air = VenusAir;
        KeepOut.Exempt(venus2, 5e6 * Km, 0.0, 1.0e9, -6452 * Km, 0.0, 1.0e9 + 30000.0, 0.98);
        DetourRequest q6 = Request(At(5e6 * Km, 0, 0, 0), -6452 * Km, 0, 0, 0, venus2);
        q6.Craft = jsla;
        DetourPlan s6 = Direct(q6);
        True("to an entry point on the far side: straight through the planet", s6.Ok && KeepOut.First(s6.Rails, q6.Bodies).Found);
        DetourPlan p6 = Detour.Plan(q6);
        Holds("to an entry point on the far side, round the planet", q6, p6);
        Costs("5 million km to the far side of Venus", q6, s6, p6);

        // A destination inside the solid body: no course can reach it. The planner says so; the plot keeps the drive's own answer for a course it cannot plot.
        Obstacle venus3 = Still("Venus", 0.0, 0.0, vk, 6052 * Km);
        KeepOut.Exempt(venus3, 5e6 * Km, 0.0, 1.0e9, -3000 * Km, 0.0, 1.0e9 + 30000.0, 0.98);
        DetourRequest q7 = Request(At(5e6 * Km, 0, 0, 0), -3000 * Km, 0, 0, 0, venus3);
        DetourPlan p7 = Detour.Plan(q7);
        True("a destination inside the planet: no course (" + (p7.Why ?? "?") + ")", !p7.Ok);

        // The plan is the same every time it is asked: the game plans a course eleven times over.
        DetourPlan p1b = Detour.Plan(Request(At(-0.5 * AU, 0, 0, 0), 0.5 * AU, 0, 0, 0, mid));
        True("the same request gives the same course to the last bit", p1.Ok && p1b.Ok && p1.End.Epoch == p1b.End.Epoch && p1.End.X == p1b.End.X && p1.End.He3 == p1b.End.He3);
        Console.WriteLine("  (detour fixtures took " + watch.ElapsedMilliseconds + " ms)");
        AvoidAsFlown();
        VenusFlight();
        VenusRealAir();
        EntryDiamonds();
        Consoles();
    }

    /// <summary>Which side of the body the course passes, across the straight line: negative is the side away from where the body stands off it.</summary>
    private static double Side(DetourPlan p, Obstacle o)
    {
        Approach c = KeepOut.Closest(p.Rails, o);
        return c.Y - c.By;
    }
}
