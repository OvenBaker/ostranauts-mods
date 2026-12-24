using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using UnityEngine;

// 9. Accurate step (AccurateStep, Ad Aspera 0.12.9): a free ship's step is velocity Verlet with the game's pull law in
//    place of one pull, taken from the ship's start place to the body's end place, held for the whole step.
//    The same harness as 8: the game's own ShipSitu.TimeAdvance, its pull line for line, its bodies through Rails,
//    and the mod's Carry and Accurate called where the patches call them.
//    Also the AI flight that runs under gravity, flown here as the game flies it (AIShipManager.AIIntercept2, the
//    law behind FlyToManual, HaulShip, Undock and evasion), stock step against accurate.
internal static partial class CarryTests
{
    private delegate int CorrectFn(double gm, double x0, double y0, double b0x, double b0y, double b1x, double b1y,
                                   double sx, double sy, double dt, ref double px, ref double py, ref double vx, ref double vy);
    private static Action<double, bool, bool> beginFrame3;
    private static FieldInfo steppedField, tooLongField;
    private static long AccSteps() { return (long)steppedField.GetValue(null); }

    // The three ways a free ship can be stepped.
    private enum Mode { Stock, Carried, Accurate, AccurateOnly }
    private static string Name(Mode m) { return m == Mode.Stock ? "stock" : m == Mode.Carried ? "0.12.8" : m == Mode.Accurate ? "0.12.9" : "acc only"; }

    // One frame of StarSystem.Update for these ships, stepped as the mode says; each ship's thrust (vAccRCS) is its own.
    private static void FrameM(Sys sys, Clock clock, IList<ShipSitu> ships, BodyOrbit body, Mode mode)
    {
        double t0 = clock.T, dt = clock.Next();
        clock.T += dt;
        StarSystem.fEpoch = clock.T;
        foreach (BodyOrbit bo in sys.Order) railsUpdate(bo, clock.T, true, true);
        bool hooks = mode != Mode.Stock;
        if (hooks) beginFrame3(t0, mode == Mode.Carried || mode == Mode.Accurate, mode == Mode.Accurate || mode == Mode.AccurateOnly);
        foreach (ShipSitu s in ships)
        {
            Vector2 keep = s.vAccEx;
            s.vAccEx += Grav(body, s);
            if (hooks)
            {
                arm(s, dt);
                bool st = before(s, dt, false);
                s.TimeAdvance(dt, false);
                after(s, dt, st);
            }
            else s.TimeAdvance(dt, false);
            s.vAccEx = keep;
        }
        if (hooks) endFrame();
    }

    private static BodyOrbit RailE(Sys sys, string name, string parent, double periKm, double e, double deg)
    {
        BodyOrbit p = sys.All[parent];
        double peri = periKm * 1000.0 / 149597872000.0, a = peri / (1 - e), aph = a * (1 + e);
        double years = Math.PI * 2.0 * Math.Sqrt(a * a * a / (double)GravK / p.fMass) / Year;
        return sys.Add(new BodyOrbit(name, peri, aph, deg, e, years, 1.0, 100000.0, 1.0, p));
    }

    private static ShipSitu OnRail(BodyOrbit rail, string body)
    {
        var s = new ShipSitu(false);
        double vx, vy;
        velocityAt(rail, StarSystem.fEpoch, true, out vx, out vy);
        s.vPosx = rail.dXReal; s.vPosy = rail.dYReal; s.vVelX = vx; s.vVelY = vy;
        s.strBOPORShip = body;
        return s;
    }

    private static void Drop(Sys sys, BodyOrbit bo) { sys.Order.Remove(bo); sys.All.Remove(bo.strName); }

    // Specific orbital energy in the body's frame, with the game's own G (J/kg).
    private static double Energy(ShipSitu s, BodyOrbit body)
    {
        double vx, vy;
        velocityAt(body, StarSystem.fEpoch, true, out vx, out vy);
        double ux = (s.vVelX - vx) * MG, uy = (s.vVelY - vy) * MG;
        double rx = (s.vPosx - body.dXReal) * MG, ry = (s.vPosy - body.dYReal) * MG;
        double gm = (double)GravK * body.fMass * MG * MG * MG;
        return 0.5 * (ux * ux + uy * uy) - gm / Math.Sqrt(rx * rx + ry * ry);
    }

    // The mod's accurate step bound to the harness as well (and to the station-holding flights), after Bind.
    private static CorrectFn BindAccurate(Assembly mod)
    {
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        Type carry = mod.GetType("AdAspera.Carry", true), acc = mod.GetType("AdAspera.Accurate", true);
        beginFrame3 = (Action<double, bool, bool>)Delegate.CreateDelegate(typeof(Action<double, bool, bool>),
            carry.GetMethod("BeginFrame", any, null, new[] { typeof(double), typeof(bool), typeof(bool) }, null));
        CorrectFn correct = (CorrectFn)Delegate.CreateDelegate(typeof(CorrectFn), acc.GetMethod("Correct", any));
        HoldTests.Correct = (gm, x0, y0, b0x, b0y, b1x, b1y, sx, sy, dt, px, py, vx, vy) =>
        {
            int r = correct(gm, x0, y0, b0x, b0y, b1x, b1y, sx, sy, dt, ref px, ref py, ref vx, ref vy);
            return new[] { r, px, py, vx, vy };
        };
        steppedField = acc.GetField("Stepped", any);
        tooLongField = acc.GetField("TooLong", any);
        return correct;
    }

    // The sections of 9 (OrbitTests.Sections), each on a solar system of its own so that they can run in separate processes.
    internal static void RunAccurate(Assembly mod, Action<bool, string> chk)
    {
        Sys sys = Bind(mod, chk);
        BindAccurate(mod);
        Console.WriteLine();
        Console.WriteLine("Accurate step (AccurateStep): velocity Verlet with the game's pull law for free ships.");
        Order(sys);
        CoOrbitAccurate(sys);
        Thrust(sys);
        OffIsStock(mod, sys);
        AccurateInvariants(sys);
        LongStep(sys);
    }

    internal static void RunAccurateCost(Assembly mod, Action<bool, string> chk)
    {
        Sys sys = Bind(mod, chk);
        AccurateCost(sys, BindAccurate(mod));
    }

    internal static void RunHoldAccurate(Assembly mod, Action<bool, string> chk)
    {
        Bind(mod, chk);
        BindAccurate(mod);
        HoldTests.RunAccurate(mod, chk);
    }

    internal static void RunAIFlight(Assembly mod, Action<bool, string> chk)
    {
        Sys sys = Bind(mod, chk);
        BindAccurate(mod);
        AIFlight(sys);
    }

    // 9.1 Order of accuracy: one orbit at fixed step lengths, circular and eccentric, 0.12.8's step against 0.12.9's.
    //     Energy error (largest over the orbit, relative) and, on the circular orbit, distance from the point on rails.
    private static void Order(Sys sys)
    {
        Console.WriteLine();
        Console.WriteLine("Order of accuracy, one orbit round Earth (carried), steady steps. Energy: largest relative error; place: m off the rail at the end");
        Console.WriteLine("(compared on the circular orbit only: on the eccentric one the rail's own anomaly solver, which stops at 1e-6, is the larger error).");
        Console.WriteLine(string.Format("{0,-26} {1,6} | {2,10} {3,10} | {4,10} {5,10}", "orbit", "step s", "0.12.8 E", "place m", "0.12.9 E", "place m"));
        var orbits = new[] { new double[] { 6771, 0.0 }, new double[] { 7000, 0.5 } };
        double[] steps = { 0.5, 1, 2, 4, 8 };
        int bad = 0;
        foreach (double[] o in orbits)
        {
            var eE = new double[2, steps.Length];
            var eP = new double[2, steps.Length];
            for (int k = 0; k < steps.Length; k++)
                for (int pass = 0; pass < 2; pass++)
                {
                    var clock = new Clock(steps[k], 1.0, 1) { J = 0 };
                    Place(sys, clock.T);
                    BodyOrbit earth = sys.All["Earth"];
                    BodyOrbit rail = RailE(sys, "orbit", "Earth", o[0], o[1], 21.0);
                    railsUpdate(rail, clock.T, true, true);
                    ShipSitu s = OnRail(rail, "Earth");
                    double e0 = Energy(s, earth), worst = 0, period = Math.Abs(rail.fPeriod);
                    var ships = new[] { s };
                    while (clock.T - Epoch < period)
                    {
                        FrameM(sys, clock, ships, earth, pass == 0 ? Mode.Carried : Mode.Accurate);
                        worst = Math.Max(worst, Math.Abs(Energy(s, earth) / e0 - 1));
                    }
                    eE[pass, k] = worst;
                    eP[pass, k] = Dist(s, rail);
                    Drop(sys, rail);
                }
            for (int k = 0; k < steps.Length; k++)
                Console.WriteLine(string.Format("{0,-26} {1,6} | {2,10:G3} {3,10:G3} | {4,10:G3} {5,10:G3}",
                    o[0] + " km e " + o[1], steps[k], eE[0, k], eP[0, k], eE[1, k], eP[1, k]));
            // Orders from the two longest steps (clear of rounding): energy error ratio per doubling.
            int n = steps.Length;
            double qs = Math.Log(eE[0, n - 1] / eE[0, n - 2], 2), qa = Math.Log(eE[1, n - 1] / eE[1, n - 2], 2);
            Console.WriteLine("  energy error per doubling of the step: 0.12.8 x" + Math.Pow(2, qs).ToString("F2") + " (order " + qs.ToString("F2")
                + "), 0.12.9 x" + Math.Pow(2, qa).ToString("F2") + " (order " + qa.ToString("F2") + ")");
            if (!(qa > 1.8)) bad++;
            for (int k = 0; k < n; k++) if (!(eE[1, k] < eE[0, k] * 0.1)) bad++;
            if (o[1] == 0.0) for (int k = 0; k < n; k++) if (!(eP[1, k] < eP[0, k] * 0.1)) bad++;
        }
        check(bad == 0, "accurate step: not second order, or not at least ten times better than 0.12.8, in " + bad + " cases");
    }

    // 9.2 Co-orbiting with a point on rails, as 8.3: stock, 0.12.8 (carried), 0.12.9 (carried and accurate).
    private static void CoOrbitAccurate(Sys sys)
    {
        Console.WriteLine();
        Console.WriteLine("Co-orbiting with a point on rails on the same circular orbit: separation after 10 minutes and 1 hour, m.");
        Console.WriteLine(string.Format("{0,-24} {1,-6} | {2,9} {3,9} | {4,9} {5,9} | {6,9} {7,9}", "orbit", "speed", "stock 10m", "1 h", "0.12.8", "1 h", "0.12.9", "1 h"));
        var cases = new[]
        {
            new KeyValuePair<string, double>("Earth", 6771.0), new KeyValuePair<string, double>("Venus", 6600.0),
            new KeyValuePair<string, double>("Luna", 1837.0), new KeyValuePair<string, double>("Titan", 3350.0),
            new KeyValuePair<string, double>("Ganymede", 3160.0),
        };
        int bad = 0;
        double worst16 = 0, worst1 = 0;
        foreach (var c in cases)
            foreach (double[] cfg in new[] { new[] { 1.0, 60.0 }, new[] { 16.0, 30.0 } })
            {
                BodyOrbit body = sys.All[c.Key];
                var sep = new double[3, 2];
                for (int pass = 0; pass < 3; pass++)
                {
                    var clock = new Clock(cfg[0], cfg[1], 11);
                    Place(sys, clock.T);
                    BodyOrbit rail = sys.Rail("rail " + c.Key, c.Key, c.Value, 21.0);
                    railsUpdate(rail, clock.T, true, true);
                    ShipSitu s = OnRail(rail, c.Key);
                    var ships = new[] { s };
                    int m = 0;
                    double[] marks = { 600.0, 3600.0 };
                    while (m < 2)
                    {
                        FrameM(sys, clock, ships, body, (Mode)pass);
                        while (m < 2 && clock.T - Epoch >= marks[m]) { sep[pass, m] = Dist(s, rail); m++; }
                    }
                    Drop(sys, rail);
                }
                Console.WriteLine(string.Format("{0,-24} {1,-6} | {2,9:G3} {3,9:G3} | {4,9:G3} {5,9:G3} | {6,9:G3} {7,9:G3}",
                    c.Key + " " + c.Value + " km", cfg[0] + "x" + cfg[1], sep[0, 0], sep[0, 1], sep[1, 0], sep[1, 1], sep[2, 0], sep[2, 1]));
                if (!(sep[2, 1] < sep[1, 1])) bad++;
                if (cfg[0] == 16.0) worst16 = Math.Max(worst16, sep[2, 1]); else worst1 = Math.Max(worst1, sep[2, 1]);
            }
        Console.WriteLine("0.12.9 worst after an hour: " + worst1.ToString("G3") + " m at 1x, " + worst16.ToString("G3") + " m at 16x.");
        check(bad == 0, "accurate step did not cut the co-orbit separation in " + bad + " cases");
        check(worst16 < 100.0 && worst1 < 100.0, "accurate step leaves a co-orbiting ship more than 100 m off in an hour");
    }

    // 9.3 Thrust: a 60 s burn at 1 m/s2 (prograde, then radial) under Earth's pull. What the burn adds, against an
    //     unburnt twin stepped the same way, must be the same with either step (the gravity is the step's business,
    //     the thrust the game's).
    private static void Thrust(Sys sys)
    {
        Console.WriteLine();
        double worst = 0;
        foreach (double ts in new[] { 1.0, 16.0 })
            foreach (int dir in new[] { 0, 1 })
            {
                var dv = new double[2];
                for (int pass = 0; pass < 2; pass++)
                {
                    var clock = new Clock(ts, 30.0, 4);
                    Place(sys, clock.T);
                    BodyOrbit earth = sys.All["Earth"];
                    BodyOrbit rail = sys.Rail("burn", "Earth", 6771.0, 50.0);
                    railsUpdate(rail, clock.T, true, true);
                    ShipSitu burn = OnRail(rail, "Earth"), coast = OnRail(rail, "Earth");
                    double rx = burn.vPosx - earth.dXReal, ry = burn.vPosy - earth.dYReal, rn = Math.Sqrt(rx * rx + ry * ry);
                    double ux = dir == 0 ? -ry / rn : rx / rn, uy = dir == 0 ? rx / rn : ry / rn;
                    burn.vAccRCS = new Vector2((float)(ux / MG), (float)(uy / MG));
                    var ships = new[] { burn, coast };
                    Mode mode = pass == 0 ? Mode.Carried : Mode.Accurate;
                    while (clock.T - Epoch < 60.0) FrameM(sys, clock, ships, earth, mode);
                    burn.vAccRCS = Vector2.zero;
                    double ex = (burn.vVelX - coast.vVelX) * MG, ey = (burn.vVelY - coast.vVelY) * MG;
                    dv[pass] = Math.Sqrt(ex * ex + ey * ey);
                    Drop(sys, rail);
                }
                double rel = Math.Abs(dv[1] / dv[0] - 1);
                worst = Math.Max(worst, rel);
                Console.WriteLine("Burn 60 s at 1 m/s2, " + (dir == 0 ? "prograde" : "radial") + ", " + ts + "x: delta-v over the unburnt twin "
                    + dv[0].ToString("F5") + " m/s (0.12.8), " + dv[1].ToString("F5") + " m/s (0.12.9).");
            }
        check(worst < 1e-4, "a burn under gravity gives a different delta-v with the accurate step (" + worst + ")");
    }

    // 9.4 Setting off: both fixes off is the game's step to the bit; the carry alone is 0.12.8's to the bit.
    private static void OffIsStock(Assembly mod, Sys sys)
    {
        BodyOrbit earth = sys.All["Earth"];
        Func<int, bool, ShipSitu> run = (way, thrust) =>
        {
            var clock = new Clock(16.0, 30.0, 9);
            Place(sys, clock.T);
            ShipSitu s = ShipAt(earth, 6900e3 / AU, 1000e3 / AU, -1000.0 / AU, 7400.0 / AU);
            s.strBOPORShip = "Earth";
            if (thrust) s.vAccRCS = new Vector2(0.3f / (float)MG, -0.2f / (float)MG);
            var ships = new[] { s };
            for (int f = 0; f < 3000; f++)
            {
                if (way == 0) Frame(sys, clock, ships, earth, true, false);              // the game, no hooks
                else if (way == 1) FrameM(sys, clock, ships, earth, Mode.Stock);         // both settings off
                else if (way == 2) Frame(sys, clock, ships, earth, true, true);          // 0.12.8's own call
                else FrameM(sys, clock, ships, earth, Mode.Carried);                     // carry on, accurate off
            }
            return s;
        };
        Func<ShipSitu, ShipSitu, bool> same = (a, b) => a.vPosx == b.vPosx && a.vPosy == b.vPosy && a.vVelX == b.vVelX && a.vVelY == b.vVelY;
        int bad = 0;
        foreach (bool thrust in new[] { false, true })
        {
            if (!same(run(0, thrust), run(1, thrust))) bad++;
            if (!same(run(2, thrust), run(3, thrust))) bad++;
        }
        // The frame hook through the real setting: off with both unset, open with AccurateStep alone on.
        Type framePatch = mod.GetType("AdAspera.CarryFramePatch", true);
        MethodInfo pre = framePatch.GetMethod("Prefix", BindingFlags.NonPublic | BindingFlags.Static);
        PropertyInfo framed = mod.GetType("AdAspera.Carry", true).GetProperty("Framed", BindingFlags.NonPublic | BindingFlags.Static);
        pre.Invoke(null, null);
        bool openNull = (bool)framed.GetValue(null, null);
        bool openOff = false, openOn = true;
        string note = "";
        try
        {
            Assembly bep = Assembly.LoadFrom(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(mod.Location), "BepInEx.dll"));
            Type entryType = bep.GetType("BepInEx.Configuration.ConfigEntry`1", true).MakeGenericType(typeof(bool));
            object entry = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(entryType);
            FieldInfo valueField = entryType.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).First(f => f.FieldType == typeof(bool));
            FieldInfo field = mod.GetType("AdAspera.Plugin", true).GetField("AccurateStep", BindingFlags.NonPublic | BindingFlags.Static);
            field.SetValue(null, entry);
            valueField.SetValue(entry, false);
            pre.Invoke(null, null);
            openOff = (bool)framed.GetValue(null, null);
            valueField.SetValue(entry, true);
            pre.Invoke(null, null);
            openOn = (bool)framed.GetValue(null, null);
            endFrame();
            field.SetValue(null, null);
        }
        catch (Exception e) { Exception ie = e.InnerException ?? e; note = " (config entry not testable here: " + ie.GetType().Name + ")"; }
        Console.WriteLine();
        Console.WriteLine("Settings off: both off = the game's step bit for bit, carry alone = 0.12.8 bit for bit, coasting and thrusting, 3000 frames at 16x"
            + (bad > 0 ? " -- FAILED " + bad : "") + "; AccurateStep alone opens the frame hook" + (openNull || openOff || !openOn ? " -- FAILED" : "") + note + ".");
        check(bad == 0, "settings off are not the game's (or 0.12.8's) step to the bit in " + bad + " cases");
        check(!openNull && !openOff && openOn, "AccurateStep does not gate the frame hook (unset " + openNull + ", off " + openOff + ", on " + openOn + ")");
    }

    // 9.5 Only the armed step of a free pulled ship is touched, as for the carry (8.6), with the accurate step on (alone and with the carry).
    private static void AccurateInvariants(Sys sys)
    {
        var clock = new Clock(16.0, 30.0, 8);
        Place(sys, clock.T);
        BodyOrbit earth = sys.All["Earth"];
        int fails = 0, controls = 0;
        Func<ShipSitu, ShipSitu, bool> same = (a, b) => a.vPosx == b.vPosx && a.vPosy == b.vPosy && a.vVelX == b.vVelX && a.vVelY == b.vVelY;
        Func<ShipSitu, ShipSitu> twin = s => { var t = new ShipSitu(false); t.CopyFrom(s, false); return t; };
        foreach (bool withCarry in new[] { false, true })
        {
            Func<string, ShipSitu> fresh = name =>
            {
                ShipSitu s = ShipAt(earth, 7000e3 / AU, 0, 0, 7500.0 / AU);
                s.strBOPORShip = name;
                return s;
            };
            // One frame: the ship's step through the mod (pull added as the game adds it), its twin's plainly with the same pull.
            Func<ShipSitu, ShipSitu, bool, bool, double, bool> unchanged2 = (s, plain, armIt, ignoreAccel, dtArm) =>
            {
                double t0 = clock.T, dt = clock.Next();
                clock.T += dt; StarSystem.fEpoch = clock.T;
                foreach (BodyOrbit bo in sys.Order) railsUpdate(bo, clock.T, true, true);
                Vector2 g = Grav(earth, s);
                Vector2 k1 = s.vAccEx, k2 = plain.vAccEx;
                s.vAccEx += g; plain.vAccEx += g;
                beginFrame3(t0, withCarry, true);
                if (armIt) arm(s, dtArm < 0 ? dt : dtArm);
                bool st = before(s, dt, ignoreAccel);
                s.TimeAdvance(dt, ignoreAccel);
                after(s, dt, st);
                endFrame();
                plain.TimeAdvance(dt, ignoreAccel);
                s.vAccEx = k1; plain.vAccEx = k2;
                return same(s, plain);
            };
            Func<ShipSitu, bool, bool, double, bool> unchanged = (s, armIt, ignoreAccel, dtArm) => unchanged2(s, twin(s), armIt, ignoreAccel, dtArm);
            if (!unchanged(fresh("Sol"), true, false, -1)) fails++;
            if (!unchanged(fresh("Earth"), false, false, -1)) fails++;
            if (!unchanged(fresh("Earth"), true, false, 0.123)) fails++;
            if (!unchanged(fresh("Earth"), true, true, -1)) fails++;
            { ShipSitu s = fresh("Earth"); s.bIgnoreGrav = true; if (!unchanged(s, true, false, -1)) fails++; }
            foreach (int kind in new[] { 0, 2 })
            {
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
                ShipSitu s = fresh("Earth"), plain = twin(s);
                s.bOrbitLocked = true;
                beginFrame3(clock.T - 0.5, withCarry, true); arm(s, 0.5); bool st = before(s, 0.5, false); after(s, 0.5, st); endFrame();
                if (st || !same(s, plain)) fails++;
            }
            {
                ShipSitu s = fresh("Earth"), plain = twin(s);
                double t0 = clock.T, dt = clock.Next();
                clock.T += dt; StarSystem.fEpoch = clock.T;
                foreach (BodyOrbit bo in sys.Order) railsUpdate(bo, clock.T, true, true);
                beginFrame3(t0, withCarry, true); arm(s, dt); bool st = before(s, dt, false); navStep(s, true); after(s, dt, st); endFrame();
                if (!same(s, plain) || !st) fails++;
            }
            {
                ShipSitu s = fresh("Earth"), plain = twin(s);
                double t0 = clock.T, dt = clock.Next();
                clock.T += dt; StarSystem.fEpoch = clock.T;
                foreach (BodyOrbit bo in sys.Order) railsUpdate(bo, clock.T, true, true);
                earth.UpdateTime(clock.T + 5.0, true, false);
                Vector2 g = Grav(earth, s); s.vAccEx += g; plain.vAccEx += g;
                beginFrame3(t0, withCarry, true); arm(s, dt); bool st = before(s, dt, false); s.TimeAdvance(dt, false); after(s, dt, st); endFrame();
                plain.TimeAdvance(dt, false);
                if (!same(s, plain)) fails++;
                railsUpdate(earth, clock.T, true, true);
            }
            // Something else already in vAccEx (not the game's pull alone): left to the game (the carry still applies if on).
            if (!withCarry)
            {
                ShipSitu s = fresh("Earth");
                s.vAccEx = new Vector2(3e-12f, 0f);
                if (!unchanged(s, true, false, -1)) fails++;
            }
            long a0 = AccSteps();
            if (!unchanged(fresh("Earth"), true, false, -1)) controls++;
            if (AccSteps() != a0 + 1) fails++;
        }
        Console.WriteLine();
        Console.WriteLine("Invariants with the accurate step (alone and with the carry): star-pulled, unarmed, other step length, accelerations or gravity ignored, "
            + "held to a body, held to an orbit, a body, a plotted course, a body placed elsewhere, something else in vAccEx: all left as the game steps them"
            + (fails > 0 ? " -- FAILED " + fails : "") + "; a free pulled ship is stepped accurately" + (controls == 2 ? "" : " -- FAILED") + ".");
        check(fails == 0 && controls == 2, "accurate step invariants: " + fails + " cases changed, " + controls + " of 2 controls stepped");
    }

    // 9.6 A step too long for the orbit (super fast-forward, a jump in time) is left to the game; a frame hitch is not.
    private static void LongStep(Sys sys)
    {
        BodyOrbit earth = sys.All["Earth"];
        var res = new List<string>();
        int bad = 0;
        foreach (double dt in new[] { 5.3, 60.0, 3600.0 })
        {
            var clock = new Clock(dt, 1.0, 2) { J = 0 };
            Place(sys, clock.T);
            ShipSitu s = ShipAt(earth, 6771e3 / AU, 0, 0, 7672.0 / AU);
            s.strBOPORShip = "Earth";
            var plain = new ShipSitu(false); plain.CopyFrom(s, false);
            long a0 = AccSteps(), l0 = (long)tooLongField.GetValue(null);
            FrameM(sys, clock, new[] { s }, earth, Mode.AccurateOnly);
            bool took = AccSteps() == a0 + 1, left = (long)tooLongField.GetValue(null) == l0 + 1;
            res.Add(dt + " s: " + (took ? "accurate" : left ? "left to the game" : "??"));
            if (dt < 1000.0 ? !took : !left) bad++;
        }
        Console.WriteLine();
        Console.WriteLine("Step length, low Earth orbit (0.0011 rad/s; limit 0.1 rad a step): " + string.Join("; ", res) + ".");
        check(bad == 0, "the accurate step's length limit is not where it should be");
    }

    // 9.7 Cost: time per ship step, 0.12.8 against 0.12.9, 50 ships near Earth and near Luna; and the correction alone.
    private static void AccurateCost(Sys sys, CorrectFn correct)
    {
        Console.WriteLine();
        foreach (string where in new[] { "Earth", "Luna" })
        {
            BodyOrbit body = sys.All[where];
            var times = new double[2];
            for (int rep = 0; rep < 3; rep++)
                for (int pass = 0; pass < 2; pass++)
                {
                    var clock = new Clock(16.0, 30.0, 3);
                    Place(sys, clock.T);
                    var ships = new List<ShipSitu>();
                    for (int i = 0; i < 50; i++)
                    {
                        double r = (where == "Earth" ? 6900e3 : 2000e3) + i * 1000;
                        double v = Math.Sqrt((double)GravK * body.fMass * MG * MG * MG / r);
                        ShipSitu s = ShipAt(body, r / AU, 0, 0, v / AU);
                        s.strBOPORShip = where;
                        ships.Add(s);
                    }
                    Mode mode = pass == 0 ? Mode.Carried : Mode.Accurate;
                    for (int f = 0; f < 100; f++) FrameM(sys, clock, ships, body, mode);
                    var sw = Stopwatch.StartNew();
                    for (int f = 0; f < 2000; f++) FrameM(sys, clock, ships, body, mode);
                    double us = sw.Elapsed.TotalMilliseconds * 1000.0 / (2000 * 50.0);
                    times[pass] = rep == 0 ? us : Math.Min(times[pass], us);
                }
            Console.WriteLine("Cost near " + where + ", 50 ships, 16x: " + times[0].ToString("F3") + " us a ship-step with 0.12.8 (the game's step, pull and carry, "
                + "and the harness), " + times[1].ToString("F3") + " us with 0.12.9: " + (times[1] - times[0]).ToString("F3") + " us added.");
        }
        {
            double px = 1, py = 0, vx = 0, vy = 1e-7, sink = 0;
            int n = 2000000;
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < n; i++)
            {
                double qx = px, qy = py, wx = vx, wy = vy;
                correct(1.2e-19, 1.00004 + i * 1e-15, 0, 1, 0, 1 + 1e-9, 1e-9, -1e-11, 0, 0.53, ref qx, ref qy, ref wx, ref wy);
                sink += qx;
            }
            double ns = sw.Elapsed.TotalMilliseconds * 1e6 / n;
            Console.WriteLine("The correction alone: " + ns.ToString("F0") + " ns a call" + (sink == 0 ? "." : "."));
            check(ns < 2000, "the accurate step costs more than 2 us a ship-step");
        }
    }

    // ---- AI flight ----

    // MathUtils, as the game has them (RotateAngleCCW and CW use the new x for y, as there).
    private static void SetLen(ref float u, ref float v, float len) { float n = u * u + v * v; if (n != 0f) { float k = len / (float)Math.Sqrt(n); u *= k; v *= k; } }
    private static void SetLen(ref double u, ref double v, double len) { double n = u * u + v * v; if (n != 0.0) { double k = len / Math.Sqrt(n); u *= k; v *= k; } }
    private static void RotCCW(ref double x, ref double y, double deg) { double a = deg * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a); x = x * c - y * s; y = x * s + y * c; }
    private static void RotCW(ref double x, ref double y, double deg) { double a = deg * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a); x = x * c + y * s; y = -x * s + y * c; }
    private static Vector2 Norm(Vector2 v) { float m = (float)Math.Sqrt(v.x * v.x + v.y * v.y); return m > 1e-5f ? new Vector2(v.x / m, v.y / m) : Vector2.zero; }

    // AIShipManager.AIIntercept2, in the sun's frame: the game works out a thrust in the ship's frame from the same world
    // vectors and Ship.Maneuver turns it back with the same angle, so the world thrust is this vector at this length times
    // RCSAccelMax. Returns the thrust (AU/s2). timeDiff as the game's (HaulShip passes one; FlyToManual and the rest 0).
    private static Vector2 Intercept(ShipSitu us, double chaseX, double chaseY, double chaseVX, double chaseVY, double fTrim, ShipSitu atc, double maxSpeed, double rcsMax, double timeDiff = 0.0)
    {
        if (maxSpeed == 0.0) maxSpeed = 5.013440329548757E-09;
        double num3 = chaseVX - us.vVelX, num4 = chaseVY - us.vVelY;
        float num5 = (float)(chaseX - us.vPosx), num6 = (float)(chaseY - us.vPosy);
        float u = num5, v = num6;
        SetLen(ref u, ref v, (float)fTrim);
        num5 -= u; num6 -= v;
        double u2 = num5, v2 = num6;
        SetLen(ref u2, ref v2, 1.0);
        double num7 = u2 * num4 - v2 * num3, num8 = 3.34229345588799E-11;
        if (num7 > num8) RotCCW(ref u2, ref v2, 45.0);
        else if (num7 < -num8) RotCW(ref u2, ref v2, 45.0);
        else u2 = v2 = 0.0;
        float num9 = 0.5f;
        double magnitude = Math.Sqrt(num3 * num3 + num4 * num4);
        float magnitude2 = (float)Math.Sqrt(num5 * num5 + num6 * num6);
        double num10 = Math.Min(rcsMax, 1.9016982118751132E-10) * num9;
        double stopping = magnitude * magnitude / (2.0 * num10);
        if (magnitude > 6.68458691177598E-11 && magnitude2 < stopping + magnitude * timeDiff * 1.25)
        {
            num5 = (float)num3; num6 = (float)num4; u2 = 0.0; v2 = 0.0;
        }
        else if (atc != null)
        {
            double num12 = atc.vVelX - us.vVelX, num13 = atc.vVelY - us.vVelY;
            double magnitude3 = Math.Sqrt(num12 * num12 + num13 * num13);
            if (magnitude3 > maxSpeed)
            {
                Vector2 lhs = Norm(new Vector2((float)num12 * 149597870f, (float)num13 * 149597870f));
                Vector2 rhs = Norm(new Vector2(num5 * 149597870f, num6 * 149597870f));
                float dot = lhs.x * rhs.x + lhs.y * rhs.y;
                if (dot < 0f)
                {
                    if (magnitude3 > maxSpeed * 1.25) { num5 = (float)num3; num6 = (float)num4; }
                    else if (Math.Abs(dot + 1f) < 0.0001) { num5 = num6 = 0f; u2 = 0.0; v2 = 0.0; }
                    else num5 = num6 = 0f;
                }
            }
        }
        float num18 = (float)(num10 / rcsMax);
        if ((double)magnitude2 < stopping && num18 < 1f) num18 = Math.Min(1f, num18 / num9);
        float wx = num5 + (float)u2, wy = num6 + (float)v2;
        SetLen(ref wx, ref wy, num18);
        return new Vector2((float)(wx * rcsMax), (float)(wy * rcsMax));
    }

    private sealed class Flight { public bool Arrived; public double ArriveT = double.NaN, ArriveV, DvApproach, DvKeep, MeanKeep, MaxKeep; public int KeepN; }

    // An AI ship flying FlyToManual's law at a target near Earth, as the game runs it: the ships step (StarSystem.Update),
    // then the AI decides (AIShipManager.Update after), its thrust held until it next decides. Arrival as FlyToManual has
    // it: inside the hand-off distance (3 x the two radii) and under 100 m/s relative. Then, as a pursuit or a keep-in-range
    // command would, it carries on flying at the target for half an hour: delta-v spent and distance kept.
    private static Flight Fly(Sys sys, Mode mode, double ts, double fps, int every, bool railTarget, double[] start, int seed)
    {
        var clock = new Clock(ts, fps, 31 + seed);
        start = (double[])start.Clone();
        start[0] += 37.0 * seed; start[1] -= 53.0 * seed;          // each seed a slightly different start
        Place(sys, clock.T);
        BodyOrbit earth = sys.All["Earth"];
        BodyOrbit rail = sys.Rail("target", "Earth", 6771.0, 33.0);
        railsUpdate(rail, clock.T, true, true);
        ShipSitu target = OnRail(rail, "Earth");
        double rx = (target.vPosx - earth.dXReal), ry = (target.vPosy - earth.dYReal), rn = Math.Sqrt(rx * rx + ry * ry);
        double ux = rx / rn, uy = ry / rn, tx = -uy, ty = ux;                  // radial and along-track
        ShipSitu ai = OnRail(rail, "Earth");
        ai.vPosx += (start[0] * ux + start[1] * tx) / AU; ai.vPosy += (start[0] * uy + start[1] * ty) / AU;
        ai.vVelX += (start[2] * ux + start[3] * tx) / AU; ai.vVelY += (start[2] * uy + start[3] * ty) / AU;
        // An 85 t ship with 12 RCS clusters (8.1 m/s2 a side), 40 m across; the target 200 m (a station) or 40 m (a ship).
        double rcsMax = 100.0 * 0.728 * 12 * 5.26077E-09 / 85000.0;
        double trim = (40.0 + (railTarget ? 200.0 : 40.0)) / AU, handoff = 3 * trim, maxSpeed = 1.0026880659097515E-08;
        var ships = railTarget ? new[] { ai } : new[] { ai, target };
        var r = new Flight();
        int frame = 0;
        double keepEnd = double.NaN;
        while (clock.T - Epoch < 4 * 3600.0)
        {
            double t0 = clock.T;
            FrameM(sys, clock, ships, earth, mode);
            double dt = clock.T - t0;
            double thrust = Math.Sqrt(ai.vAccRCS.x * ai.vAccRCS.x + ai.vAccRCS.y * ai.vAccRCS.y) * MG * dt;
            ShipSitu tg = target;
            if (railTarget) { double vx, vy; velocityAt(rail, clock.T, true, out vx, out vy); tg = new ShipSitu(false); tg.vPosx = rail.dXReal; tg.vPosy = rail.dYReal; tg.vVelX = vx; tg.vVelY = vy; }
            double dx = tg.vPosx - ai.vPosx, dy = tg.vPosy - ai.vPosy, range = Math.Sqrt(dx * dx + dy * dy);
            double rv = Math.Sqrt((tg.vVelX - ai.vVelX) * (tg.vVelX - ai.vVelX) + (tg.vVelY - ai.vVelY) * (tg.vVelY - ai.vVelY)) * MG;
            if (!r.Arrived) r.DvApproach += thrust; else r.DvKeep += thrust;
            if (!r.Arrived && range < handoff && rv < 100.0)
            {
                r.Arrived = true; r.ArriveT = clock.T - Epoch; r.ArriveV = rv; keepEnd = clock.T + 1800.0;
            }
            else if (r.Arrived)
            {
                r.MeanKeep += range * AU; r.KeepN++; r.MaxKeep = Math.Max(r.MaxKeep, range * AU);
                if (clock.T >= keepEnd) break;
            }
            if (frame++ % every == 0) ai.vAccRCS = Intercept(ai, tg.vPosx, tg.vPosy, tg.vVelX, tg.vVelY, trim, tg, maxSpeed, rcsMax);
        }
        if (r.KeepN > 0) r.MeanKeep /= r.KeepN;
        Drop(sys, rail);
        return r;
    }

    private sealed class FlightCase { public bool RailTarget; public double[] Start, Cfg; public int Every; }

    private static void AIFlight(Sys sys)
    {
        var starts = new[]
        {
            new[] { 0.0, -20e3, 0.0, 0.0 },        // 20 km behind on the same orbit
            new[] { -30e3, 0.0, 0.0, 34.0 },       // 30 km below, on a circular orbit of its own
            new[] { 2e3, 5e3, -5.0, 20.0 },        // 5 km ahead, closing fast
        };
        var rows = new List<FlightCase>();
        foreach (bool railTarget in new[] { true, false })
            foreach (double[] st in starts)
                foreach (double[] cfg in new[] { new[] { 1.0, 60.0 }, new[] { 16.0, 30.0 } })
                    foreach (int every in new[] { 1, 8 })
                        rows.Add(new FlightCase { RailTarget = railTarget, Start = st, Cfg = cfg, Every = every });
        // Each case is flown three ways, and each way from every start.
        Flight[][] flown = Rows.All(rows.Count * 3, i => rows[i / 3].Cfg[1] / rows[i / 3].Cfg[0], i =>
        {
            FlightCase c = rows[i / 3];
            return Enumerable.Range(0, Seeds).Select(seed => Fly(sys, (Mode)(i % 3), c.Cfg[0], c.Cfg[1], c.Every, c.RailTarget, c.Start, seed)).ToArray();
        });

        Console.WriteLine();
        Console.WriteLine("AI flight under gravity (AIIntercept2, FlyToManual's law) round low Earth orbit: an 85 t ship flown at a target on the same orbit,");
        Console.WriteLine("deciding every frame (a ship the AI has prioritised, as it does within 15 km) or every 8th (one of several AI ships taking turns).");
        Console.WriteLine("Arrive: s to FlyToManual's success (inside hand-off, under 100 m/s) and delta-v spent; keep: half an hour more at the target (as a");
        Console.WriteLine("pursuit or keep-in-range command flies), delta-v and mean range. Means of " + Seeds + " starts each (a few tens of metres and the frame");
        Console.WriteLine("jitter apart; the game's law is bang-bang, so single runs scatter by several per cent either way).");
        Console.WriteLine(string.Format("{0,-26} {1,-6} {2,-4} | {3,-8} | {4,7} {5,8} | {6,8} {7,7}", "start (radial, along km; m/s)", "speed", "AI", "step", "arrive", "dv", "keep dv", "mean m"));
        int worse = 0, failed = 0, cases = 0, better = 0;
        for (int row = 0; row < rows.Count; row++)
        {
            FlightCase c = rows[row];
            double[] st = c.Start, cfg = c.Cfg;
            int every = c.Every;
            var m = new double[3, 4];
            var sd = new double[3, 4];
            for (int mode = 0; mode < 3; mode++)
            {
                var vals = new List<double[]>();
                foreach (Flight f in flown[row * 3 + mode])
                {
                    if (!f.Arrived) { failed++; continue; }
                    vals.Add(new[] { f.ArriveT, f.DvApproach, f.DvKeep, f.MeanKeep });
                }
                for (int k = 0; k < 4; k++)
                {
                    double mean = vals.Count > 0 ? vals.Average(x => x[k]) : double.NaN;
                    m[mode, k] = mean;
                    sd[mode, k] = vals.Count > 1 ? Math.Sqrt(vals.Sum(x => (x[k] - mean) * (x[k] - mean)) / (vals.Count - 1) / vals.Count) : 0;
                }
            }
            string label = (c.RailTarget ? "station " : "ship ") + (st[0] / 1000) + ", " + (st[1] / 1000) + "; " + st[2] + ", " + st[3];
            for (int mode = 0; mode < 3; mode++)
                Console.WriteLine(string.Format("{0,-26} {1,-6} {2,-4} | {3,-8} | {4,7:F1} {5,8:F1} | {6,8:F0} {7,7:F0}",
                    label, cfg[0] + "x" + cfg[1], "1/" + every, Name((Mode)mode), m[mode, 0], m[mode, 1], m[mode, 2], m[mode, 3]));
            cases++;
            // No worse than 0.12.8 beyond the scatter: each mean within twice the combined standard error, and 2% (1 s, 2 m/s, 5 m).
            double[] floor = { 1.0, 2.0, 2.0, 5.0 };
            for (int k = 0; k < 4; k++)
            {
                double margin = Math.Max(2 * Math.Sqrt(sd[1, k] * sd[1, k] + sd[2, k] * sd[2, k]), Math.Max(0.02 * m[1, k], floor[k]));
                if (m[2, k] > m[1, k] + margin) worse++;
                if (m[2, k] < m[1, k] - margin) better++;
            }
        }
        Console.WriteLine("AI flight: " + cases + " cases of " + Seeds + " runs, " + failed + " runs not arrived; 0.12.9 against 0.12.8, measures worse beyond the scatter: "
            + worse + ", better: " + better + ".");
        check(failed == 0, "AI flight did not arrive in " + failed + " runs");
        check(worse == 0, "AI flight was worse with the accurate step in " + worse + " measures");
    }

    private const int Seeds = 8;

}
