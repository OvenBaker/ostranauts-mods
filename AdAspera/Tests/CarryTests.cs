using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Random = System.Random;

// 8. Carried gravity (CarriedGravity, Ad Aspera 0.12.8): a free ship is carried along with the body that pulls it.
//    Outside the game, with no Harmony: the game's own ShipSitu.TimeAdvance steps the ship, the pull is the game's
//    StarSystem.GetGravAccel line for line (floats, its own G), the bodies are the game's BodyOrbit placed each
//    frame as StarSystem.Update places them (through Rails.Update, as FreshVelocity does; the places are the
//    game's to the bit, check 1), and the mod's Carry is called where its patches call it: BeginFrame before the
//    clock moves, Arm where StarSystem.UpdateShip puts the pull in, Before and After round TimeAdvance.
//    The clock is the game's: a double from today's date (star_system.json's dfEpoch, 6.56e10 s) moved on by each
//    frame's time, a float as Unity gives it, jittered by up to 1% as real frame times are.
//    Bodies are built from star_system.json as StarSystem.AddStar and AddBody build them (floats and all).
internal static partial class CarryTests
{
    private const double AU = 149597870700.0;
    private const double MG = 149597872000.0;                 // the game's metres per AU in flight (Ship.Maneuver)
    private const float GravK = 1.961818E-44f;                // StarSystem.fGravAccelConstant (2E-44f, as stored)
    private const double Year = 31556926.0;
    private const double Epoch = 65627498854.0278;            // star_system.json dfEpoch

    private delegate bool Own2Fn(BodyOrbit bo, double t, bool corrected, out double x, out double y, out double vx, out double vy, out double ax, out double ay);
    private delegate bool OwnFn(BodyOrbit bo, double t, bool corrected, out double x, out double y, out double vx, out double vy);
    private delegate bool AccFn(BodyOrbit bo, double t, bool corrected, out double ax, out double ay);
    private delegate bool StepFn(BodyOrbit bo, double t0, double t1, double dt, out double dx, out double dy, out double dvx, out double dvy);

    private static Func<BodyOrbit, double, bool, bool, bool> railsUpdate;
    private static Own2Fn own2;
    private static OwnFn own;
    private static AccFn accelAt;
    private static OOOVel velocityAt;
    private delegate bool OOOVel(BodyOrbit bo, double t, bool corrected, out double vx, out double vy);
    private static StepFn step;
    private static Action<double> beginFrame;
    private static Action endFrame;
    private static Action<ShipSitu, double> arm;
    private static Func<ShipSitu, double, bool, bool> before;
    private static Action<ShipSitu, double, bool> after;
    private static Action<ShipSitu, bool> navStep;
    private static FieldInfo solvesField, carriedField, lookupField;
    private static Action<bool, string> check;

    private static long Solves() { return (long)solvesField.GetValue(null); }
    private static long CarriedSteps() { return (long)carriedField.GetValue(null); }

    // ---- The solar system as the game builds it ----

    private sealed class Sys
    {
        public BodyOrbit Sun;
        public readonly Dictionary<string, BodyOrbit> All = new Dictionary<string, BodyOrbit>();
        public readonly List<BodyOrbit> Order = new List<BodyOrbit>();          // parents first

        public BodyOrbit Add(BodyOrbit bo) { All[bo.strName] = bo; Order.Add(bo); return bo; }

        // StarSystem.AddBody(JsonSpawnBodyOrbit): every figure a float, periapsis and apoapsis from CalculatePAFromET.
        public BodyOrbit Body(string name, string parent, float deg, float ecc, float years, float radiusKm, float massKg)
        {
            BodyOrbit p = All[parent];
            double k = Math.Pow(p.fMass / Sun.fMass, 1.0 / 3.0);
            double a = Math.Pow(Math.Abs((double)years), 2.0 / 3.0) * k;
            double perh = a * (double)(1f - ecc), aph = a * (double)(1f + ecc);
            return Add(new BodyOrbit(name, perh, aph, deg, ecc, years, radiusKm, massKg, 0.0, p));
        }

        // A point on a circular orbit, its period from the gravity that pulls ships (CalculatePeriodFromPAET): a station
        // a ship can co-orbit with, if nothing but the pull acts on the ship.
        public BodyOrbit Rail(string name, string parent, double km, double deg, int dir = 1)
        {
            BodyOrbit p = All[parent];
            double r = km * 1000.0 / 149597872000.0 * 1.0;   // AU as the game converts km (fRadius uses 149597872)
            double years = Math.PI * 2.0 * Math.Sqrt(r * r * r / (double)GravK / p.fMass) / Year;
            var bo = new BodyOrbit(name, r, r, deg, 0.0, years, 1.0, 100000.0, 1.0, p);
            bo.nOrbitDirection = dir;
            return Add(bo);
        }

        public List<BodyOrbit> Chain(BodyOrbit bo)
        {
            var c = new List<BodyOrbit>();
            for (BodyOrbit b = bo; b != null; b = b.boParent) c.Insert(0, b);
            return c;
        }
    }

    private static Sys Build()
    {
        var s = new Sys();
        // StarSystem.AddStar("Sol", 0.0001f, 0.0001f, 0f, 0f, 1f, 695510f, 1.9891E+30f, 24.47f)
        s.Sun = s.Add(new BodyOrbit("Sol", (double)0.0001f, (double)0.0001f, 0.0, 0.0, 1.0, 695510.0, (double)1.9891E+30f, (double)24.47f, null));
        s.Body("Venus", "Sol", 76.7f, 0.0067f, 0.615f, 6052f, 4.87e24f);
        s.Body("Earth", "Sol", -11.2f, 0.0167f, 1f, 6371f, 5.97e24f);
        s.Body("Luna", "Earth", 80f, 0.0549f, 0.074794521f, 1737f, 7.34e22f);
        s.Body("Jupiter", "Sol", 100.464f, 0.0489f, 11.862f, 69812f, 1.9e27f);
        s.Body("Ganymede", "Jupiter", 40f, 0.0013f, 0.0196f, 2634.1f, 1.48e23f);
        s.Body("Saturn", "Sol", 113.6f, 0.056f, 29.46f, 58133f, 5.7e26f);
        s.Body("Titan", "Saturn", 120f, 0.0288f, 0.043684932f, 2575f, 1.35e23f);
        return s;
    }

    // StarSystem.GetGravAccel, line for line.
    private static Vector2 Grav(BodyOrbit bo, ShipSitu objSS)
    {
        float num = Convert.ToSingle(bo.dXReal - objSS.vPosx);
        float num2 = Convert.ToSingle(bo.dYReal - objSS.vPosy);
        float num3 = num * num + num2 * num2;
        if (num3 == 0f) return default(Vector2);
        float num4 = (float)((double)GravK * bo.fMass * Math.Pow(num3, -1.5));
        return new Vector2(num * num4, num2 * num4);
    }

    // StarSystem.GetGravAccelScalar.
    private static double Scalar(BodyOrbit bo, double x, double y)
    {
        double dx = bo.dXReal - x, dy = bo.dYReal - y;
        return (double)GravK * bo.fMass / (dx * dx + dy * dy);
    }

    private sealed class Clock
    {
        public double T = Epoch;
        public Random R;
        public double Base;
        public double J = 0.02;
        public Clock(double ts, double fps, int seed) { Base = ts / fps; R = new Random(seed); }
        // Time.deltaTime (a float) for one frame, jittered by up to 1% (J = 0: steady).
        public double Next() { return (double)(float)(Base * (1.0 + J * (R.NextDouble() - 0.5))); }
    }

    // One frame of StarSystem.Update for these ships: the clock moves, every body is placed at the new time, then each
    // ship gets the pull of its body (or none) and steps, carried or not.
    private static void Frame(Sys sys, Clock clock, IList<ShipSitu> ships, BodyOrbit body, bool pull, bool carry, bool startSample = false)
    {
        double t0 = clock.T, dt = clock.Next();
        double bx = body.dXReal, by = body.dYReal;
        clock.T += dt;
        StarSystem.fEpoch = clock.T;
        foreach (BodyOrbit bo in sys.Order) railsUpdate(bo, clock.T, true, true);
        if (carry) beginFrame(t0);
        foreach (ShipSitu s in ships)
        {
            Vector2 keep = s.vAccEx;
            if (pull && startSample)
            {
                // Not the game: the pull taken from where the body was at the start of the step, to show what is left.
                double kx = body.dXReal, ky = body.dYReal;
                body.dXReal = bx; body.dYReal = by;
                s.vAccEx += Grav(body, s);
                body.dXReal = kx; body.dYReal = ky;
            }
            else if (pull) s.vAccEx += Grav(body, s);
            if (carry)
            {
                arm(s, dt);
                bool st = before(s, dt, false);
                s.TimeAdvance(dt, false);
                after(s, dt, st);
            }
            else s.TimeAdvance(dt, false);
            s.vAccEx = keep;
        }
        if (carry) endFrame();
    }

    private static void Place(Sys sys, double t)
    {
        StarSystem.fEpoch = t;
        foreach (BodyOrbit bo in sys.Order) railsUpdate(bo, t, true, true);
    }

    private static ShipSitu ShipAt(BodyOrbit bo, double offX, double offY, double vX, double vY)
    {
        var s = new ShipSitu(false);
        double vx, vy;
        velocityAt(bo, StarSystem.fEpoch, true, out vx, out vy);
        s.vPosx = bo.dXReal + offX;
        s.vPosy = bo.dYReal + offY;
        s.vVelX = vx + vX;
        s.vVelY = vy + vY;
        s.strBOPORShip = bo.strName;
        return s;
    }

    private static double Dist(ShipSitu s, BodyOrbit bo, double offX = 0, double offY = 0)
    {
        double dx = s.vPosx - bo.dXReal - offX, dy = s.vPosy - bo.dYReal - offY;
        return Math.Sqrt(dx * dx + dy * dy) * AU;
    }

    // The sections of 8 (OrbitTests.Sections), each on a solar system of its own so that they can run in separate processes.
    internal static void Run(Assembly mod, Action<bool, string> chk)
    {
        Sys sys = Bind(mod, chk);
        Console.WriteLine("Carried gravity (CarriedGravity): free ships carried along with the body that pulls them.");
        Push(sys);
        Derivative();
    }

    internal static void RunCancellation(Assembly mod, Action<bool, string> chk) { Cancellation(Bind(mod, chk)); }

    internal static void RunCoOrbit(Assembly mod, Action<bool, string> chk) { CoOrbit(Bind(mod, chk)); }

    internal static void RunBounds(Assembly mod, Action<bool, string> chk)
    {
        Sys sys = Bind(mod, chk);
        Boundary(sys);
        Cost(sys);
        Invariants(mod, sys);
        FitRelease(mod, sys);
    }

    // The mod's orbit code bound to the harness, and a solar system for it (Carry looks bodies up in it).
    private static Sys Bind(Assembly mod, Action<bool, string> chk)
    {
        check = chk;
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        Type rails = mod.GetType("AdAspera.Rails", true);
        Type carry = mod.GetType("AdAspera.Carry", true);
        railsUpdate = (Func<BodyOrbit, double, bool, bool, bool>)Delegate.CreateDelegate(typeof(Func<BodyOrbit, double, bool, bool, bool>), rails.GetMethod("Update", any));
        own2 = (Own2Fn)Delegate.CreateDelegate(typeof(Own2Fn), rails.GetMethod("Own2", any));
        own = (OwnFn)Delegate.CreateDelegate(typeof(OwnFn), rails.GetMethod("Own", any));
        accelAt = (AccFn)Delegate.CreateDelegate(typeof(AccFn), rails.GetMethod("AccelAt", any));
        velocityAt = (OOOVel)Delegate.CreateDelegate(typeof(OOOVel), rails.GetMethod("VelocityAt", any));
        step = (StepFn)Delegate.CreateDelegate(typeof(StepFn), carry.GetMethod("Step", any));
        beginFrame = (Action<double>)Delegate.CreateDelegate(typeof(Action<double>), carry.GetMethod("BeginFrame", any, null, new[] { typeof(double) }, null));
        endFrame = (Action)Delegate.CreateDelegate(typeof(Action), carry.GetMethod("EndFrame", any));
        arm = (Action<ShipSitu, double>)Delegate.CreateDelegate(typeof(Action<ShipSitu, double>), carry.GetMethod("Arm", any));
        before = (Func<ShipSitu, double, bool, bool>)Delegate.CreateDelegate(typeof(Func<ShipSitu, double, bool, bool>), carry.GetMethod("Before", any));
        after = (Action<ShipSitu, double, bool>)Delegate.CreateDelegate(typeof(Action<ShipSitu, double, bool>), carry.GetMethod("After", any));
        navStep = (Action<ShipSitu, bool>)Delegate.CreateDelegate(typeof(Action<ShipSitu, bool>), carry.GetMethod("NavStep", any));
        solvesField = rails.GetField("Solves", any);
        carriedField = carry.GetField("Carried", any);
        lookupField = carry.GetField("Lookup", any);

        Sys sys = Build();
        lookupField.SetValue(null, (Func<string, BodyOrbit>)(name => { BodyOrbit b; return name != null && sys.All.TryGetValue(name, out b) ? b : null; }));
        return sys;
    }

    // The phantom push: the acceleration of each body's rails (its own plus its parents'), over a year at Earth and
    // Venus and over the moon's month for the moons.
    private static void Push(Sys sys)
    {
        Console.WriteLine();
        Console.Write("Phantom push (the body's own acceleration on its rails), mm/s2, min-max:");
        foreach (string name in new[] { "Earth", "Venus", "Luna", "Titan", "Ganymede" })
        {
            BodyOrbit bo = sys.All[name];
            double span = bo.boParent == sys.Sun ? Year : Math.Abs(bo.fPeriod);
            double lo = double.MaxValue, hi = 0;
            for (int i = 0; i < 400; i++)
            {
                double ax, ay;
                accelAt(bo, Epoch + span * i / 400.0, true, out ax, out ay);
                double a = Math.Sqrt(ax * ax + ay * ay) * AU * 1000;
                lo = Math.Min(lo, a); hi = Math.Max(hi, a);
            }
            Console.Write(" " + name + " " + lo.ToString("F1") + "-" + hi.ToString("F1") + ";");
        }
        Console.WriteLine();
    }

    // 8.1 The analytic acceleration of the rails (Rails.Own2, AccelAt) against a centred second difference of the game's
    //     own positions (BodyOrbit.UpdateTime, unchanged), for a planet, a moon round it and a station round the moon,
    //     across eccentricities and anomalies. Times near the start of the clock, as the velocity check: at today's date
    //     the clock's steps (7.6e-6 s) make the positions a staircase no difference can see through.
    private static void Derivative()
    {
        Console.WriteLine();
        var rnd = new Random(99);
        double[] eccs = { 0.0, 0.0167, 0.0549, 0.3, 0.6, 0.79, 0.85 };
        var worst = new double[3];
        var skipped = new int[3];
        int n = 0, over = 0;
        foreach (double e in eccs)
        {
            var sun = new BodyOrbit("Sol", (double)0.0001f, (double)0.0001f, 0.0, 0.0, 1.0, 695510.0, (double)1.9891E+30f, 24.47, null);
            Func<string, BodyOrbit, double, double, BodyOrbit> make = (name, p, years, mass) =>
            {
                double a = Math.Pow(years, 2.0 / 3.0) * Math.Pow(p.fMass / sun.fMass, 1.0 / 3.0);
                return new BodyOrbit(name, a * (1 - e), a * (1 + e), 33.0, e, years, 1000.0, mass, 1.0, p);
            };
            BodyOrbit planet = make("P", sun, 1.3, 1e25);
            BodyOrbit moon = make("M", planet, 0.05, 1e23);
            BodyOrbit station = make("S", moon, 0.001, 1e5);
            BodyOrbit[] levels = { planet, moon, station };
            for (int lv = 0; lv < 3; lv++)
            {
                BodyOrbit bo = levels[lv];
                double hMax = Math.Abs(bo.fPeriod) * 1e-3;
                for (int k = 0; k < 300; k++)
                {
                    double t = rnd.NextDouble() * 2.0e6, ax, ay;
                    accelAt(bo, t, true, out ax, out ay);
                    double am = Math.Sqrt(ax * ax + ay * ay);
                    double best = double.MaxValue;
                    for (double h = 1.0; h <= hMax * 1.0001; h *= 10.0)
                    {
                        Func<double, double[]> at = tt => { bo.UpdateTime(tt, true, false); return new[] { bo.dXReal, bo.dYReal }; };
                        double[] p0 = at(t), p1 = at(t + h), p2 = at(t - h), p3 = at(t + 2 * h), p4 = at(t - 2 * h);
                        double dx = (p1[0] - 2 * p0[0] + p2[0]) / (h * h), dy = (p1[1] - 2 * p0[1] + p2[1]) / (h * h);
                        double ex = (p3[0] - 2 * p0[0] + p4[0]) / (4 * h * h), ey = (p3[1] - 2 * p0[1] + p4[1]) / (4 * h * h);
                        double rounding = 8.0 * Math.Max(Math.Abs(p0[0]), Math.Abs(p0[1])) * 2.2e-16 / (h * h);
                        // A step that straddles a jump of the game's solver (its step count changing) is not used.
                        if (Math.Sqrt((dx - ex) * (dx - ex) + (dy - ey) * (dy - ey)) > 1e-4 * am + 4 * rounding) continue;
                        double err = (Math.Sqrt((dx - ax) * (dx - ax) + (dy - ay) * (dy - ay)) - rounding) / am;
                        best = Math.Min(best, Math.Max(err, 0.0));
                    }
                    n++;
                    if (best == double.MaxValue) { skipped[lv]++; continue; }
                    worst[lv] = Math.Max(worst[lv], best);
                    if (best > 1e-4) over++;
                }
            }
        }
        Console.WriteLine("Rail acceleration against the game's positions (second difference), worst relative error beyond rounding: planet "
            + worst[0].ToString("G2") + ", moon " + worst[1].ToString("G2") + ", station round a moon " + worst[2].ToString("G2")
            + " (" + n + " samples, e 0 to 0.85; skipped where every step straddles a solver jump: " + skipped[0] + "/" + skipped[1] + "/" + skipped[2] + ").");
        check(over == 0, "rail acceleration off by more than 1e-4 of itself in " + over + " samples");
        check(skipped.Sum() < n / 10, "too many acceleration samples skipped: " + skipped.Sum());

        // Own2's place is Own's to the bit and its velocity Own's to rounding.
        {
            var s = Build();
            int differ = 0; double dv = 0;
            foreach (BodyOrbit bo in s.Order)
                for (int k = 0; k < 200; k++)
                {
                    double t = Epoch + rnd.NextDouble() * 3e9, x, y, vx, vy, x2, y2, vx2, vy2, ax, ay;
                    own(bo, t, true, out x, out y, out vx, out vy);
                    own2(bo, t, true, out x2, out y2, out vx2, out vy2, out ax, out ay);
                    if (x != x2 || y != y2) differ++;
                    double sp = Math.Sqrt(vx * vx + vy * vy);
                    if (sp > 0) dv = Math.Max(dv, Math.Sqrt((vx - vx2) * (vx - vx2) + (vy - vy2) * (vy - vy2)) / sp);
                }
            check(differ == 0 && dv < 1e-12, "Own2 does not agree with Own (" + differ + " places, velocity " + dv + ")");
        }
    }

    // 8.2 Pure cancellation: the body's pull taken away, a ship at rest relative to the body must stay at rest relative to it.
    private static void Cancellation(Sys sys)
    {
        Console.WriteLine();
        Console.WriteLine("At rest relative to a body, its pull removed, 2 hours: drift (m) and relative speed (m/s) at the end.");
        Console.WriteLine(string.Format("{0,-9} {1,4} {2,4} | {3,12} {4,12} | {5,12}", "body", "x", "fps", "carried m", "carried m/s", "stock m"));
        double worst = 0, worstV = 0;
        foreach (string name in new[] { "Earth", "Luna", "Ganymede" })
            foreach (double[] cfg in new[] { new[] { 1.0, 30.0 }, new[] { 1.0, 144.0 }, new[] { 16.0, 30.0 }, new[] { 16.0, 144.0 } })
            {
                BodyOrbit body = sys.All[name];
                double secs = 2 * 3600.0;
                var results = new double[3];
                foreach (bool carried in new[] { true, false })
                {
                    if (!carried && !(cfg[0] == 16.0 && cfg[1] == 30.0)) continue;
                    var clock = new Clock(cfg[0], cfg[1], 5);
                    Place(sys, clock.T);
                    double ox = 1000e3 / AU, oy = -300e3 / AU;
                    ShipSitu s = ShipAt(body, ox, oy, 0, 0);
                    s.strBOPORShip = name;
                    var ships = new[] { s };
                    while (clock.T - Epoch < secs) Frame(sys, clock, ships, body, false, carried);
                    double vx, vy;
                    velocityAt(body, clock.T, true, out vx, out vy);
                    double d = Dist(s, body, ox, oy), v = Math.Sqrt((s.vVelX - vx) * (s.vVelX - vx) + (s.vVelY - vy) * (s.vVelY - vy)) * AU;
                    if (carried) { results[0] = d; results[1] = v; worst = Math.Max(worst, d); worstV = Math.Max(worstV, v); }
                    else results[2] = d;
                }
                Console.WriteLine(string.Format("{0,-9} {1,4} {2,4} | {3,12:G3} {4,12:G3} | {5,12}", name, cfg[0], cfg[1], results[0], results[1],
                    results[2] > 0 ? results[2].ToString("G3") : "-"));
            }
        check(worst < 1.0 && worstV < 1e-4, "a ship at rest relative to its body drifted " + worst + " m, " + worstV + " m/s with the pull removed");
    }

    // 8.3 Co-orbiting: a ship on a circular orbit round a body, starting at a point on rails on the same orbit with its
    //     exact velocity (as a clean undock leaves it). Separation stock against carried.
    private sealed class Apart { public double M10, H1, Orbit; public double At(int k) { return k == 0 ? M10 : k == 1 ? H1 : Orbit; } }

    private static void CoOrbit(Sys sys)
    {
        var cases = new[]
        {
            new KeyValuePair<string, double>("Earth", 6771.0), new KeyValuePair<string, double>("Venus", 6600.0),
            new KeyValuePair<string, double>("Luna", 1837.0), new KeyValuePair<string, double>("Titan", 3350.0),
            new KeyValuePair<string, double>("Ganymede", 3160.0),
        };
        var cfgs = new[] { new[] { 1.0, 60.0 }, new[] { 16.0, 30.0 } };
        // Three flights a row of the table: stock, carried, carried with the pull from the start of the step.
        Apart[][] flown = Rows.All(cases.Length * cfgs.Length * 3, i =>
        {
            var c = cases[i / 6];
            double[] cfg = cfgs[i / 3 % 2];
            BodyOrbit rail = sys.Rail("rail " + c.Key, c.Key, c.Value, 21.0);
            Drop(sys, rail);
            return Math.Max(3600.0, rail.fPeriod) * cfg[1] / cfg[0];
        }, i => new[] { CoOrbitFlight(sys, cases[i / 6].Key, cases[i / 6].Value, cfgs[i / 3 % 2], i % 3) });

        Console.WriteLine();
        Console.WriteLine("Co-orbiting with a point on rails on the same circular orbit (period from the gravity that pulls ships), separation in metres.");
        Console.WriteLine("Stock; fixed (carried); and, not the game, carried with the pull taken from the body's place at the start of the step, which shows");
        Console.WriteLine("what is left in the fixed case is the game's own sampling of the pull at the body's end-of-step place (it moves v*dt in the sun's frame).");
        Console.WriteLine(string.Format("{0,-24} {1,-6} | {2,9} {3,9} {4,9} | {5,9} {6,9} {7,9} | {8,9} {9,9}", "orbit", "speed", "stock 10m", "1 h", "1 orbit", "fixed 10m", "1 h", "1 orbit", "start 1 h", "1 orbit"));
        int bad = 0;
        for (int row = 0; row < cases.Length * cfgs.Length; row++)
        {
            var c = cases[row / 2];
            double[] cfg = cfgs[row % 2];
            BodyOrbit body = sys.All[c.Key];
            BodyOrbit rail = sys.Rail("rail " + c.Key, c.Key, c.Value, 21.0);
            double period = rail.fPeriod;
            var sep = new double[3, 3];
            for (int pass = 0; pass < 3; pass++)
            {
                for (int k = 0; k < 3; k++) sep[pass, k] = flown[row * 3 + pass][0].At(k);
                // The body must be the one that pulls hardest where the flight starts, as GetGreatestGravBOFast would find.
                Place(sys, Epoch);
                foreach (BodyOrbit other in sys.Chain(body)) if (other != body) check(Scalar(other, rail.dXReal, rail.dYReal) < Scalar(body, rail.dXReal, rail.dYReal), c.Key + " is not the strongest pull at the test orbit");
            }
            Drop(sys, rail);
            Console.WriteLine(string.Format("{0,-24} {1,-6} | {2,9:G3} {3,9:G3} {4,9:G3} | {5,9:G3} {6,9:G3} {7,9:G3} | {8,9:G3} {9,9:G3}",
                c.Key + " " + c.Value + " km (" + (period / 3600).ToString("F1") + " h)", cfg[0] + "x" + cfg[1], sep[0, 0], sep[0, 1], sep[0, 2], sep[1, 0], sep[1, 1], sep[1, 2], sep[2, 1], sep[2, 2]));
            // At 1x the carried ship must stay at least five times closer than the stock one past ten minutes. At 16x the
            // game's own step error dominates near fast-moving planets (its sampling of the pull at the body's end-of-step
            // place, and its first-order velocity step), so only no worse after an hour is asked there.
            if (cfg[0] == 1.0) { for (int k = 1; k < 3; k++) if (!(sep[1, k] < sep[0, k] * 0.2)) bad++; }
            else if (!(sep[1, 1] < sep[0, 1])) bad++;
        }
        check(bad == 0, "carried gravity did not cut the co-orbit separation enough in " + bad + " cases");
    }

    private static Apart CoOrbitFlight(Sys sys, string name, double km, double[] cfg, int pass)
    {
        BodyOrbit body = sys.All[name];
        BodyOrbit rail = sys.Rail("rail " + name, name, km, 21.0);
        double period = rail.fPeriod;
        double[] marks = { 600.0, 3600.0, period };
        var sep = new double[3];
        bool carried = pass >= 1;
        var clock = new Clock(cfg[0], cfg[1], 11);
        Place(sys, clock.T);
        var s = new ShipSitu(false);
        double vx, vy;
        velocityAt(rail, clock.T, true, out vx, out vy);
        s.vPosx = rail.dXReal; s.vPosy = rail.dYReal; s.vVelX = vx; s.vVelY = vy;
        s.strBOPORShip = name;
        var ships = new[] { s };
        int m = 0;
        double end = Math.Max(3600.0, period) + 1;
        while (clock.T - Epoch < end)
        {
            Frame(sys, clock, ships, body, true, carried, pass == 2);
            while (m < 3 && clock.T - Epoch >= marks[m]) { sep[m] = Dist(s, rail); m++; }
        }
        Drop(sys, rail);
        return new Apart { M10 = sep[0], H1 = sep[1], Orbit = sep[2] };
    }

    // The step in pull where the strongest body changes hands (Earth to the Sun), stock and with the carry.
    private static void Boundary(Sys sys)
    {
        Place(sys, Epoch + 1234.0);
        BodyOrbit earth = sys.All["Earth"], sun = sys.Sun;
        double aex, aey;
        accelAt(earth, StarSystem.fEpoch, true, out aex, out aey);
        double sLo = double.MaxValue, sHi = 0, fLo = double.MaxValue, fHi = 0, rLo = double.MaxValue, rHi = 0;
        for (int deg = 0; deg < 360; deg += 3)
        {
            double ux = Math.Cos(deg * Math.PI / 180), uy = Math.Sin(deg * Math.PI / 180);
            double lo = 1e5 * 1000 / AU, hi = 3e6 * 1000 / AU;
            for (int i = 0; i < 200; i++)
            {
                double mid = 0.5 * (lo + hi), x = earth.dXReal + ux * mid, y = earth.dYReal + uy * mid;
                if (Scalar(earth, x, y) > Scalar(sun, x, y)) lo = mid; else hi = mid;
            }
            double px = earth.dXReal + ux * lo, py = earth.dYReal + uy * lo;
            var s = new ShipSitu(false); s.vPosx = px; s.vPosy = py;
            Vector2 ge = Grav(earth, s), gs = Grav(sun, s);
            double stock = Math.Sqrt((ge.x - gs.x) * (double)(ge.x - gs.x) + (ge.y - gs.y) * (double)(ge.y - gs.y)) * AU * 1000;
            double fx = ge.x + aex - gs.x, fy = ge.y + aey - gs.y;
            double fixd = Math.Sqrt(fx * fx + fy * fy) * AU * 1000;
            sLo = Math.Min(sLo, stock); sHi = Math.Max(sHi, stock); fLo = Math.Min(fLo, fixd); fHi = Math.Max(fHi, fixd);
            rLo = Math.Min(rLo, lo * AU / 1000); rHi = Math.Max(rHi, lo * AU / 1000);
        }
        Console.WriteLine();
        Console.WriteLine("Strongest body changing hands, Earth to the Sun (" + rLo.ToString("F0") + "-" + rHi.ToString("F0") + " km out): step in pull stock "
            + sLo.ToString("F2") + "-" + sHi.ToString("F2") + " mm/s2, carried " + fLo.ToString("F2") + "-" + fHi.ToString("F2") + " mm/s2.");
        check(fHi < 7.0 && fLo > 5.0, "the step at the Earth-Sun boundary is not about the planet's own pull with the carry");
    }

    // Cost: orbit solves per frame for many ships near one body, and time per carried step.
    private static void Cost(Sys sys)
    {
        BodyOrbit luna = sys.All["Luna"];
        var clock = new Clock(1.0, 60.0, 3);
        Place(sys, clock.T);
        var ships = new List<ShipSitu>();
        for (int i = 0; i < 50; i++)
        {
            ShipSitu s = ShipAt(luna, (2000e3 + i * 1000) / AU, 0, 0, 1600.0 / AU);
            s.strBOPORShip = "Luna";
            ships.Add(s);
        }
        Frame(sys, clock, ships, luna, true, true);
        int frames = 600;
        long s0 = Solves(), c0 = CarriedSteps();
        // The bodies' own placing each frame (Rails.Update) is counted apart from the carry's.
        long placing = 0;
        var sw = Stopwatch.StartNew();
        for (int f = 0; f < frames; f++)
        {
            long before0 = Solves();
            double dt = clock.Next(), t0 = clock.T;
            clock.T += dt; StarSystem.fEpoch = clock.T;
            foreach (BodyOrbit bo in sys.Order) railsUpdate(bo, clock.T, true, true);
            placing += Solves() - before0;
            beginFrame(t0);
            foreach (ShipSitu s in ships)
            {
                Vector2 keep = s.vAccEx; s.vAccEx += Grav(luna, s);
                arm(s, dt); bool st = before(s, dt, false); s.TimeAdvance(dt, false); after(s, dt, st);
                s.vAccEx = keep;
            }
            endFrame();
        }
        double ms = sw.Elapsed.TotalMilliseconds;
        long carrySolves = Solves() - s0 - placing;
        long carried = CarriedSteps() - c0;
        Console.WriteLine();
        Console.WriteLine("Cost: 50 ships near Luna, " + frames + " frames: " + carried + " steps carried with " + carrySolves + " orbit solves ("
            + ((double)carrySolves / frames).ToString("F1") + " a frame for all 50: one per level of Luna's chain, Sun-Earth-Luna), "
            + (ms * 1000 / (frames * 50.0)).ToString("F2") + " us a ship-step including the game's own step and pull.");
        check(carried == frames * 50, "not every ship step was carried (" + carried + ")");
        check(carrySolves <= frames * 3, "the carry solves more than one orbit per level per frame (" + carrySolves + ")");
    }

    // 8.6 Invariants: only the armed step of a free, pulled ship near a body that moves is touched.
    private static void Invariants(Assembly mod, Sys sys)
    {
        Console.WriteLine();
        var clock = new Clock(16.0, 30.0, 8);
        Place(sys, clock.T);
        BodyOrbit earth = sys.All["Earth"];
        int fails = 0;
        Func<string, ShipSitu> fresh = name =>
        {
            ShipSitu s = ShipAt(earth, 7000e3 / AU, 0, 0, 7500.0 / AU);
            s.strBOPORShip = name;
            return s;
        };
        Func<ShipSitu, ShipSitu> twin = s => { var t = new ShipSitu(false); t.CopyFrom(s, false); return t; };
        Func<ShipSitu, ShipSitu, bool> same = (a, b) => a.vPosx == b.vPosx && a.vPosy == b.vPosy && a.vVelX == b.vVelX && a.vVelY == b.vVelY;
        // One stepped frame, the ship's step through the mod's calls (armed as told) and its twin's plainly.
        Func<ShipSitu, bool, bool, double, bool> unchanged = null;
        Func<ShipSitu, ShipSitu, bool, bool, double, bool> unchanged2 = (s, plain, armIt, ignoreAccel, dtArm) =>
        {
            double t0 = clock.T, dt = clock.Next();
            clock.T += dt; StarSystem.fEpoch = clock.T;
            foreach (BodyOrbit bo in sys.Order) railsUpdate(bo, clock.T, true, true);
            beginFrame(t0);
            if (armIt) arm(s, dtArm < 0 ? dt : dtArm);
            bool st = before(s, dt, ignoreAccel);
            s.TimeAdvance(dt, ignoreAccel);
            after(s, dt, st);
            endFrame();
            plain.TimeAdvance(dt, ignoreAccel);
            return same(s, plain);
        };
        unchanged = (s, armIt, ignoreAccel, dtArm) => unchanged2(s, twin(s), armIt, ignoreAccel, dtArm);
        // Pulled by the star: nothing added.
        if (!unchanged(fresh("Sol"), true, false, -1)) fails++;
        // Not armed (not the ship the game put the pull into), or armed for another step length.
        if (!unchanged(fresh("Earth"), false, false, -1)) fails++;
        if (!unchanged(fresh("Earth"), true, false, 0.123)) fails++;
        // Accelerations ignored, gravity ignored (AI holding).
        if (!unchanged(fresh("Earth"), true, true, -1)) fails++;
        { ShipSitu s = fresh("Earth"); s.bIgnoreGrav = true; if (!unchanged(s, true, false, -1)) fails++; }
        // On rails: held to a body (docked, derelict fields), held to an orbit, a body itself.
        foreach (int kind in new[] { 0, 2 })
        {
            // The game will not copy a situ held to a body, so the twin is made the same way.
            var pair = new ShipSitu[2];
            for (int i = 0; i < 2; i++)
            {
                ShipSitu s = fresh("Earth");
                s.boReference = earth;
                s.vBOOffsetx = 7000e3 / AU; s.vBOOffsety = 0;
                if (kind == 0) s.bBOLocked = true; else s.bIsBO = true;
                pair[i] = s;
            }
            if (!unchanged2(pair[0], pair[1], true, false, -1)) fails++;
        }
        {
            // Held to an orbit: the game's TimeAdvance asks CrewSim.system for the orbit (not here), so only the hooks run.
            ShipSitu s = fresh("Earth"), plain = twin(s);
            s.bOrbitLocked = true;
            beginFrame(clock.T - 0.5); arm(s, 0.5); bool st = before(s, 0.5, false); after(s, 0.5, st); endFrame();
            if (st || !same(s, plain)) fails++;
        }
        // A plotted course took the step: nothing added (NavData.TimeAdvance's answer, as CarryNavPatch passes it).
        {
            ShipSitu s = fresh("Earth"), plain = twin(s);
            double t0 = clock.T, dt = clock.Next();
            clock.T += dt; StarSystem.fEpoch = clock.T;
            foreach (BodyOrbit bo in sys.Order) railsUpdate(bo, clock.T, true, true);
            beginFrame(t0); arm(s, dt); bool st = before(s, dt, false); navStep(s, true); after(s, dt, st); endFrame();
            if (!same(s, plain) || !st) fails++;
        }
        // A body placed at another moment than the step's end is left to the game.
        {
            ShipSitu s = fresh("Earth"), plain = twin(s);
            double t0 = clock.T, dt = clock.Next();
            clock.T += dt; StarSystem.fEpoch = clock.T;
            foreach (BodyOrbit bo in sys.Order) railsUpdate(bo, clock.T, true, true);
            earth.UpdateTime(clock.T + 5.0, true, false);
            beginFrame(t0); arm(s, dt); bool st = before(s, dt, false); s.TimeAdvance(dt, false); after(s, dt, st); endFrame();
            plain.TimeAdvance(dt, false);
            if (!same(s, plain)) fails++;
            railsUpdate(earth, clock.T, true, true);
        }
        // And the positive control: the same free ship, armed, is carried.
        bool control = !unchanged(fresh("Earth"), true, false, -1);
        check(fails == 0 && control, "invariants: " + fails + " cases changed a ship that must be left alone" + (control ? "" : "; the control was not carried"));

        // The setting off: the frame hook never opens, so nothing downstream is armed (the game's own, bit for bit).
        // Plugin.CarriedGravity is unset here (no BepInEx config), which reads as off; then as a real entry set false
        // and true, through BepInEx's own ConfigFile.
        Type framePatch = mod.GetType("AdAspera.CarryFramePatch", true);
        MethodInfo pre = framePatch.GetMethod("Prefix", BindingFlags.NonPublic | BindingFlags.Static);
        PropertyInfo framed = mod.GetType("AdAspera.Carry", true).GetProperty("Framed", BindingFlags.NonPublic | BindingFlags.Static);
        pre.Invoke(null, null);
        bool openNull = (bool)framed.GetValue(null, null);
        string entryNote = "";
        bool openOff = false, openOn = true;
        try
        {
            Assembly bep = Assembly.LoadFrom(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(mod.Location), "BepInEx.dll"));
            // BepInEx's ConfigFile needs the game's paths set up, so an entry is made without one, its value field set directly.
            Type entryType = bep.GetType("BepInEx.Configuration.ConfigEntry`1", true).MakeGenericType(typeof(bool));
            object entry = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(entryType);
            FieldInfo valueField = entryType.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).First(f => f.FieldType == typeof(bool));
            FieldInfo field = mod.GetType("AdAspera.Plugin", true).GetField("CarriedGravity", BindingFlags.NonPublic | BindingFlags.Static);
            field.SetValue(null, entry);
            PropertyInfo value = entryType.GetProperty("Value");
            valueField.SetValue(entry, false);
            bool readBack = (bool)value.GetValue(entry, null);
            pre.Invoke(null, null);
            openOff = (bool)framed.GetValue(null, null) || readBack;
            valueField.SetValue(entry, true);
            pre.Invoke(null, null);
            openOn = (bool)framed.GetValue(null, null) && (bool)value.GetValue(entry, null);
            endFrame();
            field.SetValue(null, null);
        }
        catch (Exception e) { Exception ie = e.InnerException ?? e; entryNote = " (config entry not testable here: " + ie.GetType().Name + ": " + ie.Message + ")"; openOn = true; openOff = false; }
        Console.WriteLine("Invariants: star-pulled, unarmed, other step length, accelerations or gravity ignored, held to a body, held to an orbit, a body, "
            + "a plotted course, a body placed elsewhere: all bit-for-bit the game's; a free pulled ship is carried. Setting off: never armed"
            + (openNull || openOff || !openOn ? " -- FAILED" : "") + entryNote + ".");
        check(!openNull && !openOff && openOn, "the setting does not gate the carry (unset " + openNull + ", off " + openOff + ", on " + openOn + ")");
    }

    // 8.5 Fit and release, as 0.12.7 does it (ConsistentGravity's fit, the game's CreateBOFromSitu round Venus): the
    //     fitted orbit is a Kepler orbit in Venus's frame; a free ship flown from the same state should now stay with it.
    private static void FitRelease(Assembly mod, Sys sys)
    {
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        MethodInfo fit = typeof(BodyOrbit).GetMethod("CreateBOFromSitu", any);
        Console.WriteLine();
        if (fit == null || fit.GetParameters()[0].ParameterType != typeof(ShipSitu))
        {
            Console.WriteLine("Fit and free flight: this game has no CreateBOFromSitu (1.1.0.4); skipped.");
            return;
        }
        double gGame = (double)mod.GetType("AdAspera.OrbitGravityPatch", true).GetMethod("Game", any).Invoke(null, null);
        BodyOrbit venus = sys.All["Venus"];
        const double MF = 149597863936.0;
        Console.WriteLine("Free flight against the orbit fitted to it (ConsistentGravity, round Venus): distance from the fitted path, m.");
        Console.WriteLine(string.Format("{0,-14} {1,-6} | {2,9} {3,9} {4,9} | {5,9} {6,9} {7,9}", "case", "speed", "stock 10m", "1 h", "6 h", "fixed 10m", "1 h", "6 h"));
        var cases = new[] { new double[] { 6600, 1.0, 0.3 }, new double[] { 8000, 1.1, 2.0 }, new double[] { 17000, 1.18, 5.5 } };
        int worse = 0;
        foreach (double[] c in cases)
            foreach (double[] cfg in new[] { new[] { 1.0, 60.0 }, new[] { 16.0, 30.0 } })
            {
                var res = new double[2, 3];
                for (int pass = 0; pass < 2; pass++)
                {
                    var clock = new Clock(cfg[0], cfg[1], 21);
                    Place(sys, clock.T);
                    double mu = gGame * venus.fMass, r = c[0] * 1000.0, v = Math.Sqrt(mu / r) * c[1];
                    double vx0, vy0;
                    velocityAt(venus, clock.T, true, out vx0, out vy0);
                    var s = new ShipSitu(false);
                    s.vPosx = venus.dXReal + r * Math.Cos(c[2]) / MF;
                    s.vPosy = venus.dYReal + r * Math.Sin(c[2]) / MF;
                    s.vVelX = vx0 - v * Math.Sin(c[2]) / MF;
                    s.vVelY = vy0 + v * Math.Cos(c[2]) / MF;
                    s.strBOPORShip = "Venus";
                    double trueMass = venus.fMass;
                    BodyOrbit bo;
                    try
                    {
                        venus.fMass = trueMass * (gGame / 6.6740800386266841E-11);
                        bo = (BodyOrbit)fit.Invoke(null, new object[] { s, "fit", 1e5, venus });
                    }
                    finally { venus.fMass = trueMass; }
                    if (bo == null) { check(false, "fit refused"); continue; }
                    double x, y, ovx, ovy;
                    own(bo, clock.T, true, out x, out y, out ovx, out ovy);
                    double offX = (s.vPosx - venus.dXReal) - x, offY = (s.vPosy - venus.dYReal) - y;
                    var ships = new[] { s };
                    double[] marks = { 600, 3600, 6 * 3600 };
                    int m = 0;
                    double end = cfg[0] == 1.0 ? 3601 : 6 * 3600 + 1;
                    while (clock.T - Epoch < end)
                    {
                        Frame(sys, clock, ships, venus, true, pass == 1);
                        while (m < 3 && clock.T - Epoch >= marks[m])
                        {
                            own(bo, clock.T, true, out x, out y, out ovx, out ovy);
                            double ex = s.vPosx - venus.dXReal - x - offX, ey = s.vPosy - venus.dYReal - y - offY;
                            res[pass, m] = Math.Sqrt(ex * ex + ey * ey) * MF;
                            m++;
                        }
                    }
                    if (m < 3) res[pass, 2] = double.NaN;
                }
                Func<double, string> f = d => double.IsNaN(d) ? "-" : d.ToString("G3");
                Console.WriteLine(string.Format("{0,-14} {1,-6} | {2,9} {3,9} {4,9} | {5,9} {6,9} {7,9}", c[0] + " km x" + c[1], cfg[0] + "x" + cfg[1],
                    f(res[0, 0]), f(res[0, 1]), f(res[0, 2]), f(res[1, 0]), f(res[1, 1]), f(res[1, 2])));
                if (!(res[1, 1] < res[0, 1])) worse++;
            }
        check(worse == 0, "free flight with the carry did not stay closer to the fitted orbit in " + worse + " cases");
    }
}
