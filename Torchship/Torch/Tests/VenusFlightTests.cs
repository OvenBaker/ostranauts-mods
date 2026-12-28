// The J-SLA flight of 18 Dec 2026 (Torchship 0.1.10, both crew dead of g-load in Venus's air), rebuilt from its trace, and the
// as-flown check. Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using Torchship;

internal static partial class TorchTests
{
    private const double GameAU = 149597870700.0;      // the mod's metres per AU (TorchDrive.MetresPerAU)

    // Venus as the game places it (BodyOrbit.UpdateTime with the save's figures), and its air (star_system.json, the game's lerp and density).
    private static double SolveE(double m, double e)
    {
        double num = e < 0.8 ? m : Math.PI;
        for (int i = 0; i < 10; i++)
        {
            double n2 = num - e * Math.Sin(num) - m;
            if (Math.Abs(n2) < 1e-6) break;
            double n5 = 1.0 - e * Math.Cos(num);
            num -= n2 / n5;
        }
        double w = Math.Floor(m / (2 * Math.PI)), r = num % (2 * Math.PI);
        if (r < 0) r += 2 * Math.PI;
        return r + 2 * Math.PI * w;
    }

    private static void Orbit(double t, double perh, double ax1, double ax2, double ecc, double angleDeg, double period, out double x, out double y)
    {
        double m = 2 * Math.PI * ((t % period) / period);
        double e = SolveE(m, ecc);
        double dx = ax1 / 2 * Math.Cos(e) - (ax1 / 2 - perh), dy = ax2 / 2 * Math.Sin(e);
        double a = angleDeg * (Math.PI / 180.0), c = Math.Cos(a), s = Math.Sin(a);
        x = dx * c - dy * s; y = dx * s + dy * c;
    }

    // The trace's epochs are near 6.56e10 s, where a double holds only about 1e-5 s: the fixtures fly at epoch 1e9 and look Venus up at the trace's time.
    private const double TraceT0 = 65628336636.973, FixtureT0 = 1.0e9;

    private static void VenusAt(double t, out double x, out double y)
    {
        t += TraceT0 - FixtureT0;
        Orbit(t, 0.718340772273422, 1.44637223824566, 1.44633977405843, 0.00669999979436398, 76.6999969482422, 19407509.7909503, out x, out y);
        x *= GameAU; y *= GameAU;
    }

    private static readonly double[] VenusTops = { 6057, 6062, 6072, 6082, 6100, 6104, 6120, 6152, 6252, 6402 };
    private static readonly double[] VenusCO2 = { 8887, 4550, 2202, 965, 190, 96, 80, 26.055, 1.0, 0.02 };
    private static readonly double[] VenusN2 = { 322, 190, 80, 15, 7, 3.5, 2.89, 0.94, 0.1, 0 };
    private static readonly double[] VenusH2SO4 = { 0, 0, 0, 0, 0.5, 0.5, 0, 0, 0, 0 };
    private static readonly double[] VenusTemp = { 735, 658, 579, 495, 373, 308, 230, 161, 212, 300 };

    /// <summary>Venus's air density (kg/m3) at a distance from its centre (m), as GetAtmosphereAtDistance and GasContainer.GetGasDensity give it.</summary>
    private static double VenusAir(double r)
    {
        double km = r / 1000.0;
        for (int i = 0; i < VenusTops.Length; i++)
        {
            if (km > VenusTops[i]) continue;
            double lo = i == 0 ? 6052.0 : VenusTops[i - 1];
            double t = Math.Max(0.0, Math.Min(1.0, (km - lo) / (VenusTops[i] - lo)));
            int j = i == 0 ? 0 : i - 1;
            double co2 = VenusCO2[j] + (VenusCO2[i] - VenusCO2[j]) * t, n2 = VenusN2[j] + (VenusN2[i] - VenusN2[j]) * t;
            double h2so4 = VenusH2SO4[j] + (VenusH2SO4[i] - VenusH2SO4[j]) * t, temp = VenusTemp[j] + (VenusTemp[i] - VenusTemp[j]) * t;
            if (temp == 0.0) return 0.0;
            return (co2 * 0.04401 + n2 * 0.0280134 + h2so4 * 0.0980785) / 0.008314000442624092 / temp;
        }
        return 0.0;
    }

    private static Obstacle VenusBody()
    {
        Obstacle o = new Obstacle { Name = "Venus", Solid = 6052 * Km, KeepOut = 6402 * Km * 1.1, AirTop = 6402 * Km, Air = VenusAir };
        o.Limit = o.KeepOut;
        o.Where = (double t, out double x, out double y) => VenusAt(t, out x, out y);
        o.Step = 19407509.7909503 / 16.0;
        return o;
    }

    /// <summary>The checks of the as-flown rule on hand-made courses.</summary>
    private static void AvoidAsFlown()
    {
        Console.WriteLine("Pilot: the course as flown");
        // A fast ship, two points 1,000 s apart, both 25,000 km clear of a body moving 35 km/s across the chord: halfway, the body is on it.
        Obstacle mover = Moving("crossing planet", 0.0, -17500.0 * Km, 0.0, 35000.0, 1.0e9 + 500.0 - 500.0, 7000 * Km);
        mover.Where = (double t, out double x, out double y) => { x = 0.0; y = 35000.0 * (t - 1.0e9 - 500.0); };
        List<RailPoint> chord = new List<RailPoint> { new RailPoint(1.0e9, -25000 * Km, 0.0, 50000.0, 0.0), new RailPoint(1.0e9 + 1000.0, 25000 * Km, 0.0, 50000.0, 0.0) };
        double b0x, b0y, b1x, b1y; mover.Where(chord[0].T, out b0x, out b0y); mover.Where(chord[1].T, out b1x, out b1y);
        True("a 50 km/s chord: both ends well clear of the moving body", Dist(chord[0].X - b0x, chord[0].Y - b0y) > 3 * 7000 * Km && Dist(chord[1].X - b1x, chord[1].Y - b1y) > 3 * 7000 * Km);
        Approach ch = KeepOut.First(chord, new[] { mover });
        True("  but halfway along the body is on the chord: found", ch.Found && Math.Abs(ch.T - (1.0e9 + 500.0)) < 60.0 && ch.Distance < 7000 * Km);

        // The air rule: a coast through Venus's top layer at 10 km/s against the same at 100 m/s.
        Obstacle v = Moving("Venus", 0.0, 0.0, 0.0, 0.0, 0.0, 6402 * Km * 1.1);
        v.Solid = 6052 * Km; v.AirTop = 6402 * Km; v.Air = VenusAir; v.KeepOut = v.Limit = 6300 * Km;
        Craft craft = new Craft { DragPerMass = 91.0 / 82594.0, SafeAccel = 2.0 * Cfg.G0 };
        List<RailPoint> fast = new List<RailPoint> { new RailPoint(0.0, -3000 * Km, -6350 * Km, 10000.0, 0.0), new RailPoint(600.0, 3000 * Km, -6350 * Km, 10000.0, 0.0) };
        Approach af = KeepOut.First(fast, new[] { v }, craft);
        True("through the air at 10 km/s, 300 km up: found by the air rule (" + af.FeltG.ToString("0.0") + " g)", af.Found && af.InAir && af.FeltG > 2.0);
        True("  the plain keep-out check alone would have let it by", !KeepOut.First(fast, new[] { v }).Found);
        List<RailPoint> slow = new List<RailPoint> { new RailPoint(0.0, -30 * Km, -6350 * Km, 100.0, 0.0), new RailPoint(600.0, 30 * Km, -6350 * Km, 100.0, 0.0) };
        True("the same at 100 m/s: clear", !KeepOut.First(slow, new[] { v }, craft).Found);
        List<RailPoint> burning = new List<RailPoint> { new RailPoint(0.0, -30 * Km, -6350 * Km, 100.0, 0.0), new RailPoint(600.0, 30 * Km, -6350 * Km, 100.0 + 600.0 * 2.1 * Cfg.G0, 0.0) };
        True("at 100 m/s but burning 2.1 g against a 2 g figure: found", KeepOut.First(burning, new[] { v }, craft).Found);

        // The cone: an entry point 50 km over the air; low passes allowed only coming down to it, never round the planet.
        Obstacle vc = Moving("Venus", 0.0, 0.0, 0.0, 0.0, 0.0, 6402 * Km * 1.1);
        vc.Solid = 6052 * Km; vc.AirTop = 6402 * Km; vc.Air = VenusAir; vc.KeepOut = 6402 * Km * 1.1;
        KeepOut.Exempt(vc, 5e6 * Km, 0.0, 0.0, 0.0, -6452 * Km, 1000.0, 0.98);
        Near("an entry point 50 km over Venus's air: lowered to the air plus half the height, not 98% (6,323 km, in the air)", vc.DestLimit / Km, 6427.0, 1e-12);
        Near("  a point inside the air: 98% of it, not below the solid body", KeepOut.LoweredFor(7042 * Km, 6052 * Km, 6402 * Km, 6102 * Km, 0.98) / Km, 6052.0, 1e-12);
        Near("  a point outside the keep-out: none", KeepOut.LoweredFor(7042 * Km, 6052 * Km, 6402 * Km, 8000 * Km, 0.98) / Km, 7042.0, 1e-12);
        Near("  inside the cone round the entry point", vc.LimitAt(0.0, -6440 * Km) / Km, 6427.0, 1e-12);
        Near("  beside the planet, 90 degrees round from it: the whole keep-out", vc.LimitAt(6440 * Km, 0.0) / Km, 7042.2, 1e-12);
        List<RailPoint> round = new List<RailPoint> { new RailPoint(0.0, 0.0, 6440 * Km, 1000.0, 0.0), new RailPoint(1.0, 1.0 * Km, 6440 * Km, 1000.0, 0.0) };
        True("  a pass at 6,440 km on the far side is found", KeepOut.First(round, new[] { vc }).Found);
        List<RailPoint> down = new List<RailPoint> { new RailPoint(0.0, 0.0, -9000 * Km, 0.0, -100.0), new RailPoint(100.0, 0.0, -6452 * Km, 0.0, 0.0) };
        True("  straight down to it from above is clear", !KeepOut.First(down, new[] { vc }, craft).Found);
    }

    /// <summary>J-SLA, 18 Dec 2026: a plot from 16,200 km off Venus to the Long Beach Terminal (VNCA) entry point, 6,452 km from the centre.</summary>
    private static void VenusFlight()
    {
        Console.WriteLine("Pilot: the J-SLA flight (Venus, 18 Dec 2026), rebuilt from its trace");
        const double t0 = FixtureT0;
        double vx0, vy0; VenusAt(t0, out vx0, out vy0);
        TorchState s = Ship(83106.92 - 10430.07 - 34917.44, 10430.07, 34917.44);
        s.Epoch = t0; s.X = 0.2539198 * GameAU; s.Y = -0.681438 * GameAU; s.Vx = 2.327075E-07 * GameAU; s.Vy = 6.3374E-08 * GameAU;
        Console.WriteLine("  ship at plot: " + (Dist(s.X - vx0, s.Y - vy0) / Km).ToString("N0") + " km from Venus's centre");

        // The destination: the entry point over VNCA (its orbit 4.07910137e-05 AU, 180 degrees, period 1,033,886.94 s round Venus), 50 km over the air data.
        double dur = 1550.0, te = t0 + dur;
        double ex, ey, sx, sy, ex1, ey1;
        VenusAt(te, out ex, out ey); VenusAt(te + 1.0, out ex1, out ey1);
        Orbit(te + TraceT0 - FixtureT0, 4.07910137e-05, 8.15820274e-05, 8.15820274e-05, 0.0, 180.0, 1033886.9437676, out sx, out sy);
        double sl = Dist(sx, sy);
        double destX = ex + sx / sl * 6452 * Km, destY = ey + sy / sl * 6452 * Km, dvx = ex1 - ex, dvy = ey1 - ey;

        Func<Obstacle, Craft, DetourRequest> ask = (o, c) =>
        {
            DetourRequest q = Request(s, destX - dvx * dur, destY - dvy * dur, dvx, dvy, o);
            q.G = 2.347135; q.Craft = c; q.Hw = Hw(4, 4, 4); q.Limits = Limits(false, true, 1.0);
            return q;
        };
        // The ship's drag, from the trace: 8.045 g of drag at 6,390 km from the centre, 8.77 km/s through the air.
        double cdm = 2.0 * 8.045025 * Cfg.G0 / (VenusAir(6390.0 * Km) * 8770.0 * 8770.0);
        Console.WriteLine("  its drag coefficient over mass, from the trace: " + (cdm * 82594.0).ToString("0") + " over 82.6 t");
        Craft craft = new Craft { DragPerMass = cdm, SafeAccel = 2.347135 * Cfg.G0 };

        DetourRequest qs = ask(VenusBody(), null);
        qs.Bodies = new List<Obstacle>();
        DetourPlan ps = Detour.Plan(qs);
        if (ps.Ok)
        {
            Approach cs = KeepOut.Closest(ps.Rails, VenusBody());
            Obstacle airOnly = VenusBody();
            airOnly.KeepOut = airOnly.Limit = airOnly.Solid;
            Approach fs = KeepOut.First(ps.Rails, new[] { airOnly }, craft);
            Console.WriteLine("  with no avoidance (a straight burn-coast-burn): closest " + (cs.Distance / Km).ToString("N0") + " km at +" + (cs.T - t0).ToString("0") + " s; as flown "
                + (fs.InAir ? fs.FeltG.ToString("0.0") + " g in the air at " + (fs.Distance / Km).ToString("N0") + " km" : "no air"));
        }

        // 0.1.10: the destination lies inside the keep-out, so the whole limit came down to 98% of its distance.
        Obstacle old = VenusBody();
        old.Limit = old.KeepOut = KeepOut.Lowered(old.KeepOut, old.Solid, 1e12, 6452 * Km, 0.98);
        old.Air = null; old.AirTop = 0.0;
        Near("0.1.10's limit for the plot", old.Limit / Km, 6322.96, 1e-6);
        DetourRequest q0 = ask(old, null);
        DetourPlan p0 = Detour.Plan(q0);
        True("0.1.10 found a course", p0.Ok);
        if (p0.Ok)
        {
            Obstacle venus = VenusBody();
            Approach c0 = KeepOut.Closest(p0.Rails, venus);
            Console.WriteLine("  0.1.10's course: closest " + (c0.Distance / Km).ToString("N0") + " km from the centre at +" + (c0.T - t0).ToString("0") + " s, "
                + ((c0.Distance - 6052 * Km) / Km).ToString("N0") + " km up; arrives +" + (p0.End.Epoch - t0).ToString("0") + " s");
            True("  it goes into the air (top at 6,402 km), as the ship did", c0.Distance < 6402 * Km);
            // Where the course had the ship when the trace saw drag begin: +1,231.4 s, 6,390 km out at (-210, -6,387) km from the centre.
            double tt = 65628337868.373 - TraceT0 + FixtureT0, px = 0, py = 0;
            for (int i = 0; i + 1 < p0.Rails.Count; i++)
                if (p0.Rails[i].T <= tt && tt <= p0.Rails[i + 1].T)
                {
                    double f = (tt - p0.Rails[i].T) / (p0.Rails[i + 1].T - p0.Rails[i].T);
                    px = p0.Rails[i].X + f * (p0.Rails[i + 1].X - p0.Rails[i].X); py = p0.Rails[i].Y + f * (p0.Rails[i + 1].Y - p0.Rails[i].Y);
                }
            double vtx, vty; VenusAt(tt, out vtx, out vty);
            double gap = Dist(px - (0.2542867 * GameAU), py - (-0.6813379 * GameAU));
            Console.WriteLine("  at the moment drag began the rebuilt course is " + (gap / Km).ToString("N0") + " km from where the ship was ("
                + (Dist(px - vtx, py - vty) / Km).ToString("N0") + " km from the centre, against 6,390 flown)");
            True("  and puts the ship within 150 km of where the trace has it then", gap < 150 * Km);
            Obstacle air = VenusBody();
            air.KeepOut = air.Limit = old.Limit;
            Approach a0 = KeepOut.First(p0.Rails, new[] { air }, craft);
            True("  the as-flown check finds it: " + a0.FeltG.ToString("0.0") + " g at " + (a0.Distance / Km).ToString("N0") + " km, " + (a0.Speed / 1000.0).ToString("0.0") + " km/s through the air", a0.Found && a0.InAir && a0.FeltG > 8.0);
        }

        // 0.1.11: the lowered limit only in the cone over the entry point, never into the air; the air rule; the check as flown.
        Obstacle now = VenusBody();
        KeepOut.Exempt(now, s.X, s.Y, t0, destX, destY, te, 0.98);
        DetourRequest q1 = ask(now, craft);
        DetourPlan p1 = Detour.Plan(q1);
        Holds("0.1.11: the same plot", q1, p1);
        if (p1.Ok)
        {
            Approach c1 = KeepOut.Closest(p1.Rails, now);
            Console.WriteLine("  closest " + (c1.Distance / Km).ToString("N0") + " km from the centre at +" + (c1.T - t0).ToString("0") + " s; arrives +" + (p1.End.Epoch - t0).ToString("0") + " s; cruise " + (p1.Speed / 1000.0).ToString("0.0") + " km/s");
            True("  never in the air", c1.Distance > 6402 * Km);
            bool outside = true;
            for (int i = 0; i + 1 < p1.Rails.Count; i++)
                for (int j = 0; j < 200; j++)
                {
                    double f = j / 200.0, t = p1.Rails[i].T + f * (p1.Rails[i + 1].T - p1.Rails[i].T), bx, by;
                    VenusAt(t, out bx, out by);
                    double rx = p1.Rails[i].X + f * (p1.Rails[i + 1].X - p1.Rails[i].X) - bx, ry = p1.Rails[i].Y + f * (p1.Rails[i + 1].Y - p1.Rails[i].Y) - by;
                    if (Dist(rx, ry) < now.LimitAt(rx, ry)) outside = false;
                }
            True("  sampled 200 times a leg as flown against Venus where it is: outside its limit everywhere", outside);
            // The game plots again while flying (the plot screen's replot, Engage): from halfway along, the same check.
            int mid = p1.Rails.Count / 2;
            TorchState h = p1.Steps.Count > 0 ? s : s;
            h = Rails.Fly(s, q1.Hw, q1.Limits, q1.Cfg, q1.G, p1.Steps.GetRange(0, 1), null, ref dummyOver, null);
            Obstacle again = VenusBody();
            KeepOut.Exempt(again, h.X, h.Y, h.Epoch, destX, destY, te, 0.98);
            DetourRequest q2 = Request(h, destX - dvx * dur, destY - dvy * dur, dvx, dvy, again);
            q2.G = 2.347135; q2.Craft = craft; q2.Hw = q1.Hw; q2.Limits = q1.Limits;
            DetourPlan p2 = Detour.Plan(q2);
            True("  plotted again after its first burn: " + (p2.Ok ? "a course that the as-flown check clears" : "refused (" + p2.Why + ")"), !p2.Ok || !KeepOut.First(p2.Rails, q2.Bodies, craft).Found);
        }

        // Straight to the station itself, in the air at 6,102 km, with safeties on (2 g): there is no way in under the crew's limit.
        Obstacle st = VenusBody();
        double stX = ex + sx / sl * 6102.25 * Km, stY = ey + sy / sl * 6102.25 * Km;
        KeepOut.Exempt(st, s.X, s.Y, t0, stX, stY, te, 0.98);
        DetourRequest q3 = Request(s, stX - dvx * dur, stY - dvy * dur, dvx, dvy, st);
        q3.Hw = Hw(4, 4, 4); q3.G = 2.0; q3.Craft = new Craft { DragPerMass = cdm, SafeAccel = 2.0 * Cfg.G0 };
        DetourPlan p3 = Detour.Plan(q3);
        True("to the aerostat itself, in the air, at 2 g: no course (" + (p3.Why ?? "a course") + "), so the plot is refused", !p3.Ok);
        DetourRequest q4 = Request(s, stX - dvx * dur, stY - dvy * dur, dvx, dvy);
        q4.G = 2.0; q4.Hw = q3.Hw;
        DetourPlan s4 = Detour.Plan(q4);
        Approach a4 = s4.Ok ? KeepOut.First(s4.Rails, new[] { st }, q3.Craft) : new Approach();
        True("  and the straight course there fails the final check (" + a4.FeltG.ToString("0.0") + " g in the air)", s4.Ok && a4.Found);
    }

    /// <summary>Where the entry points go, with the game's own stations (star_system.json), and courses to Venus's in Ad Aspera's real air.</summary>
    private static void VenusRealAir()
    {
        Console.WriteLine("Pilot: entry points beside the stations, in real air");
        const double clear = 305 * Km, zone = 301 * Km, deg = Math.PI / 180.0;
        Func<string, double, double, double, EntryStation> st = (n, b, r, w) => new EntryStation { Name = n, Bearing = b * deg, R = r * Km, W = w, NoWake = true };
        double vw = 2 * Math.PI / 1033886.9437676, mw = 2 * Math.PI / 88642.0;
        List<EntryStation> venusSt = new List<EntryStation> { st("VNCA", 180, 6102, vw), st("VNCA_SD", 180, 6102, vw), st("VLA00", 180.5, 6102, vw), st("VLA01", 180.1, 6102, vw),
            st("VLA02", 180.1, 6102, vw), st("VCBR", 174.4, 6102, vw), st("VCBR_SCI", 174.4, 6102, vw), st("VENC", 185.6, 6102, vw), st("VENC_SVL", 185.6, 6102, vw), st("VENC_GRN", 185.6, 6102, vw) };
        List<EntryStation> marsSt = new List<EntryStation> { st("MTRS", 0, 3397, mw), st("MLAB", 12, 3397, mw), st("MTAM_LZ", -12, 3397, mw) };
        AdAspera.AirModel air = AdAspera.AirModel.For("Venus");
        double top = (6052 + air.Below(AdAspera.AirModel.Thin)) * Km, entry = top + 3.0 * Km;
        double marsEntry = (3396 + AdAspera.AirModel.For("Mars").Below(AdAspera.AirModel.Thin) + 3.0) * Km;
        List<EntrySpot> vs = EntrySpots.Place(venusSt, entry, clear, 60 * Km), ms = EntrySpots.Place(marsSt, marsEntry, clear, 60 * Km);
        foreach (EntrySpot e in vs) Console.WriteLine("  Venus: " + e.Name + " at " + (e.Bearing / deg).ToString("0.00") + " degrees");
        foreach (EntrySpot e in ms) Console.WriteLine("  Mars: " + e.Name + " at " + (e.Bearing / deg).ToString("0.00") + " degrees");
        True("Venus: one each side of the three cloud cities, the middle one shared", vs.Count == 3 && vs.Exists(e => e.Name == "VCBR ENTRY W") && vs.Exists(e => e.Name == "VCBR-VNCA ENTRY") && vs.Exists(e => e.Name == "VENC ENTRY E"));
        True("Mars: two for each of its three ground stations", ms.Count == 6 && ms.Exists(e => e.Name == "MTRS ENTRY E") && ms.Exists(e => e.Name == "MTRS ENTRY W"));
        Func<List<EntrySpot>, List<EntryStation>, double, double> nearest = (sp, sts, r) =>
        {
            double least = double.PositiveInfinity;
            foreach (EntrySpot e in sp) foreach (EntryStation s0 in sts)
                least = Math.Min(least, Dist(r * Math.Cos(e.Bearing) - s0.R * Math.Cos(s0.Bearing), r * Math.Sin(e.Bearing) - s0.R * Math.Sin(s0.Bearing)));
            return least;
        };
        True("  all outside every no-wake zone: the nearest is " + (nearest(vs, venusSt, entry) / Km).ToString("0.0") + " and " + (nearest(ms, marsSt, marsEntry) / Km).ToString("0.0") + " km off", nearest(vs, venusSt, entry) > 304.9 * Km && nearest(ms, marsSt, marsEntry) > 304.9 * Km);
        List<EntrySpot> one = EntrySpots.Place(new List<EntryStation> { st("LONE", 0.0, 6102, -vw) }, entry, clear, 60 * Km);
        True("  a lone station across bearing 0 has two; with the planet turning the other way E and W change over", one.Count == 2 && one.Exists(e => e.Name == "LONE ENTRY E" && Math.Sin(e.Bearing) < 0) && one.Exists(e => e.Name == "LONE ENTRY W" && Math.Sin(e.Bearing) > 0));
        List<EntrySpot> high = EntrySpots.Place(venusSt, 6452 * Km, 0.0, 60 * Km);
        True("  50 km over the game's own air (400 km up): straight above each station, as before", high.Count == venusSt.Count && high[0].Name == "VNCA ENTRY" && high[0].Bearing == venusSt[0].Bearing);
        True("  high enough already, they stay", high.TrueForAll(e => Math.Abs(EntrySpots.Raise(e, 6452 * Km, venusSt, 350 * Km) - 6452 * Km) < 1.0));
        List<EntrySpot> low0 = EntrySpots.Place(marsSt, 3650 * Km, 0.0, 60 * Km);
        True("  over Mars, 50 km over the game's own air is inside the zone: raised to 350 km above the station", low0.Count == 3 && low0.TrueForAll(e => Math.Abs(EntrySpots.Raise(e, 3650 * Km, marsSt, 350 * Km) - 3747 * Km) < 1.0));
        List<EntryStation> stack = new List<EntryStation> { st("LOW", 0, 3397, mw), st("HIGH", 1, 3980, mw), st("PASSING", 0, 4100, 5 * mw), new EntryStation { Name = "OUTPOST", R = 4300 * Km, W = mw } };
        double over = EntrySpots.Raise(low0[0], 3650 * Km, stack, clear);
        Near("  lifted out of one zone into another, it goes on up, to the real distance from a station to one side; one that only passes, or has no zone, does not count",
            Dist(over - 3980 * Km * Math.Cos(deg), 3980 * Km * Math.Sin(deg)) / Km, 305, 1e-9);
        Zone z1 = new Zone { R = 6102 * Km, Radius = zone };
        Near("  a no-wake zone's far side straight above the station", z1.Top(0.0, 0.0) / Km, 6403, 1e-12);
        Near("  and none 5 degrees round", z1.Top(5 * deg, 0.0), 0.0, 1e-12);

        // Courses to each from 16 bearings round the planet, two planets' widths and more away, the no-wake lock on.
        int asked = 0, found = 0, clean = 0, crossed = 0;
        double low = double.PositiveInfinity;
        foreach (EntrySpot e in vs)
            for (int from = 0; from < 16; from++)
            {
                asked++;
                double cx, cy, cx1, cy1, a0 = from * Math.PI / 8.0;
                VenusAt(FixtureT0, out cx, out cy); VenusAt(FixtureT0 + 1.0, out cx1, out cy1);
                TorchState s = Ship(83106.92 - 10430.07 - 34917.44, 10430.07, 34917.44);
                s.Epoch = FixtureT0; s.X = cx + 40000 * Km * Math.Cos(a0); s.Y = cy + 40000 * Km * Math.Sin(a0); s.Vx = cx1 - cx; s.Vy = cy1 - cy;
                Craft craft = new Craft { DragPerMass = 91.0 / 82594.0, SafeAccel = 2.4 * Cfg.G0 };
                DetourPlan p = null;
                Obstacle o = null;
                double dur = 3000.0;
                Dictionary<string, double[]> sides = new Dictionary<string, double[]>();
                for (int pass = 0; pass < 11; pass++)      // the game plots again with each new arrival time, ten times at most
                {
                    double te = FixtureT0 + dur, ex, ey, ex1, ey1;
                    VenusAt(te, out ex, out ey); VenusAt(te + 1.0, out ex1, out ey1);
                    double b = e.Bearing + vw * dur, dx = ex + entry * Math.Cos(b), dy = ey + entry * Math.Sin(b);
                    double dvx = ex1 - ex - vw * entry * Math.Sin(b), dvy = ey1 - ey + vw * entry * Math.Cos(b);
                    o = VenusBody();
                    o.AirTop = top; o.KeepOut = o.Limit = top * 1.1; o.Air = r => air.At(r / Km - 6052.0).Density;
                    o.Zones = new List<Zone>();
                    foreach (EntryStation c in venusSt) o.Zones.Add(new Zone { T = FixtureT0, Bearing = c.Bearing, W = vw, R = c.R, Radius = zone });
                    KeepOut.Exempt(o, s.X, s.Y, FixtureT0, dx, dy, te, 0.98);
                    DetourRequest q = Request(s, dx - dvx * dur, dy - dvy * dur, dvx, dvy, o);
                    q.G = 2.347135; q.Craft = craft; q.Hw = Hw(4, 4, 4); q.Limits = Limits(false, true, 1.0); q.Sides = sides; q.Arrival = te;
                    p = Detour.Plan(q);
                    if (!p.Ok) break;
                    double took = p.End.Epoch - FixtureT0;
                    if (Math.Abs(took - dur) < 1.0) break;
                    dur = took;
                }
                if (p == null || !p.Ok || p.Guess) { Console.WriteLine("  " + e.Name + " from " + (from * 22.5) + " degrees: no course (" + (p == null ? "" : p.Why) + ")"); continue; }
                found++;
                bool bad = false;
                for (int i = 0; i + 1 < p.Rails.Count; i++)
                    for (int j = 0; j <= 200; j++)
                    {
                        double f = j / 200.0, t = p.Rails[i].T + f * (p.Rails[i + 1].T - p.Rails[i].T), bx, by;
                        VenusAt(t, out bx, out by);
                        double rx = p.Rails[i].X + f * (p.Rails[i + 1].X - p.Rails[i].X) - bx, ry = p.Rails[i].Y + f * (p.Rails[i + 1].Y - p.Rails[i].Y) - by;
                        low = Math.Min(low, Dist(rx, ry));
                        foreach (EntryStation c in venusSt)
                            if (Dist(rx - c.R * Math.Cos(c.Bearing + vw * (t - FixtureT0)), ry - c.R * Math.Sin(c.Bearing + vw * (t - FixtureT0))) < 300 * Km) bad = true;
                    }
                if (bad) crossed++;
                if (!KeepOut.First(p.Rails, new[] { o }, craft).Found) clean++;
            }
        True("courses to the three from 16 bearings, 40,000 km off: " + found + " of " + asked + " found", found == asked);
        True("  " + clean + " pass the check as flown", clean == found);
        True("  " + crossed + " go through a no-wake zone, sampled 200 times a leg", crossed == 0);
        True("  the lowest any goes is " + (low / Km - 6052).ToString("0.0") + " km up, above the air (" + (top / Km - 6052).ToString("0.0") + ")", low > top);
    }

    private static double dummyOver;
}
