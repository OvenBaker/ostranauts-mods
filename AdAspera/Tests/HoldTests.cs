using System;
using System.Collections.Generic;
using System.Reflection;

// Hold station, flown outside the game: Ad Aspera's HoldLaw (the mod's own code, from the DLL) against a copy of
// the game's HoldStationAutoPilot control step, in the game's flight model:
//  - Positions in AU (double), accelerations as floats in AU/s2, as ShipSitu keeps them.
//  - The ship feels the pull of one body, worked out as StarSystem.GetGravAccel does (floats, the game's G), from
//    where the ship was at the start of the step and where the planet is at its end (the game moves the bodies
//    first), then steps with that acceleration held constant (ShipSitu.TimeAdvance).
//  - The planet goes round the sun, which pulls it but not the ship. The target station is on a fixed circular
//    orbit round the planet, with its true velocity (FreshVelocity).
//  - Thrust through a copy of Ship.Maneuver: thrust per axis in the ship's frame, gas on the sum of all three
//    (two axes and the turn), the command set after the step and flown over the next one, as AIShipManager runs
//    after the ships have moved. The game's turn towards the target, unchanged, in both.
internal static class HoldTests
{
    /// <summary>Ad Aspera's Accurate.Correct, set by the accurate-step tests: returns { result, x, y, vx, vy }.</summary>
    internal static Func<double, double, double, double, double, double, double, double, double, double, double, double, double, double, double[]> Correct;

    private const double M = 149597872000.0;              // metres per AU, the game's
    private const double G = (double)1.961818E-44f;       // the game's StarSystem.fGravAccelConstant (AU3/kg/s2)
    private const double EarthMass = 5.97e24;
    private const double Year = 31556926.0;
    private const float Exhaust = 5.26077E-09f;

    // The ship: 85 t wet with 12 RCS clusters (Mesa, Halberd and Rouncy carry 12), exhaust ratio 1, an average pilot.
    private const double Mass = 85000.0;
    private const float Rcs = 12f;
    private const double Tank = 2997.46;                  // kg: four 749 kg canisters, the stock fit for a 12-cluster ship

    private static readonly double AFullAU = 100f * (0.728f * Rcs) * Exhaust / Mass;     // Ship.RCSAccelMax
    internal static double AFull { get { return AFullAU * M; } }
    private static float Cap(float slider) { return (float)((Math.Pow(10.0, slider) - 1.0) / 9.0); }  // MathUtils.ExpMap

    internal sealed class Result
    {
        public bool Settled, Nan, Diverged, Anchored; public double AnchorTime = double.NaN;
        public double SettleTime = double.NaN, MaxErr, MaxV, Gas, GasMove, Resets, MaxF, MeanD, SumD; public long N; public double Ideal, MaxVAll, FinalDist;
    }

    private sealed class Sim
    {
        public double R, Ts, Dt, Fps;
        public double Sx, Sy, Vx, Vy;          // ship, AU and AU/s
        public float Rot, W, A;
        public float RcsX, RcsY;
        public double T;
        public double GasLeft = Tank;
        public float CapShare;
        public double Afull = AFullAU;         // AU/s2 for full thrust on one axis
        public bool Carried;                   // CarriedGravity (0.12.8): the ship carried along with the planet's own motion
        public bool Hover;                     // the thing held on hangs in place over the body, as a cloud city does
        public bool Accurate;                  // AccurateStep (0.12.9): the mod's Verlet correction after the step

        public void Body(double t, out double ex, out double ey, out double evx, out double evy)
        {
            double w = 2 * Math.PI / Year;
            ex = Math.Cos(w * t); ey = Math.Sin(w * t);
            evx = -w * Math.Sin(w * t); evy = w * Math.Cos(w * t);
        }

        public void Station(double t, out double x, out double y, out double vx, out double vy)
        {
            double ex, ey, evx, evy;
            Body(t, out ex, out ey, out evx, out evy);
            double n = Hover ? 0.0 : Math.Sqrt(G * EarthMass / (R * R * R));
            x = ex + R * Math.Cos(n * t); y = ey + R * Math.Sin(n * t);
            vx = evx - R * n * Math.Sin(n * t); vy = evy + R * n * Math.Cos(n * t);
        }

        // StarSystem.Update for the ship: bodies to the new time, then the ship steps from its old place.
        public void Advance()
        {
            double bx0, by0, bvx0, bvy0;
            Body(T, out bx0, out by0, out bvx0, out bvy0);
            T += Dt;
            double ex, ey, evx, evy;
            Body(T, out ex, out ey, out evx, out evy);
            double sx0 = Sx, sy0 = Sy;
            float gx = Convert.ToSingle(ex - Sx), gy = Convert.ToSingle(ey - Sy);
            float d2 = gx * gx + gy * gy;
            float k = (float)(G * EarthMass * Math.Pow(d2, -1.5));
            float ax = RcsX + gx * k, ay = RcsY + gy * k;
            double h = 0.5 * Dt * Dt;
            Sx += Vx * Dt + ax * h;
            Sy += Vy * Dt + ay * h;
            Rot += (float)(W * Dt + A * h);
            Vx += ax * Dt;
            Vy += ay * Dt;
            if (Carried)
            {
                // Carry.Step: the planet's place change less its start velocity over the step, and its velocity change.
                Sx += (ex - bx0) - bvx0 * Dt;
                Sy += (ey - by0) - bvy0 * Dt;
                Vx += evx - bvx0;
                Vy += evy - bvy0;
            }
            if (Accurate)
            {
                double[] r = Correct(G * EarthMass, sx0, sy0, bx0, by0, ex, ey, gx * k, gy * k, Dt, Sx, Sy, Vx, Vy);
                if (r[0] == 0) { Sx = r[1]; Sy = r[2]; Vx = r[3]; Vy = r[4]; }
            }
            float w0 = W;
            W += (float)(A * Dt);
            if (W * w0 < 0f) { W = 0f; A = 0f; }
        }

        // The game's turn towards the target (HoldStationAutoPilot.RunCommand).
        public float Turn(double tx, double ty, out bool still)
        {
            float c = (float)Math.Cos(Rot), s = (float)Math.Sin(Rot);
            float dx = (float)(tx - Sx), dy = (float)(ty - Sy);
            float x = (float)Math.Atan2(dx * c + dy * s, -dx * s + dy * c) * (-0.2f + -0.3f / (float)Ts) - W * 0.3f;
            float lim = 1f / (float)Ts;
            x = Math.Max(-lim, Math.Min(lim, x));
            still = Math.Abs(x) <= 0.05f && W == 0f;
            return x;
        }

        // Ship.Maneuver, RCS mode. Returns the gas used.
        public double Maneuver(float fX, float fY, float fR, double dt, out double moveGas)
        {
            moveGas = 0;
            float num = Math.Abs(fX) + Math.Abs(fY) + Math.Abs(fR);
            if (dt <= 1E-9 || num <= 1E-05f) { RcsX = RcsY = 0f; A = 0f; return 0; }
            double want = 0.728f * Rcs * num * dt;
            double got = Math.Min(want, GasLeft);
            GasLeft -= got;
            if (got <= 0) { RcsX = RcsY = 0f; A = 0f; return 0; }
            double share = got / want;
            float c = (float)Math.Cos(Rot), s = (float)Math.Sin(Rot);
            RcsX = (float)((fX * c - fY * s) * share * Afull);
            RcsY = (float)((fX * s + fY * c) * share * Afull);
            moveGas = got * (Math.Abs(fX) + Math.Abs(fY)) / num;
            float n18 = (float)(fR * dt);
            if (Math.Abs(W) > 1E-07 && W * (W + n18) < 0f) W = 0f;
            else { W += n18; A = (float)(n18 / dt); }
            return got;
        }
    }

    private static Sim Start(double rKm, double ts, double fps, double offset, double speed, double dtOverride, bool carried = false)
    {
        var sim = new Sim { R = rKm * 1000.0 / M, Ts = ts, Fps = fps, Dt = dtOverride > 0 ? dtOverride : ts / fps, CapShare = Cap(0.25f), Carried = carried };
        double x, y, vx, vy;
        sim.Station(0, out x, out y, out vx, out vy);
        double a1 = 0.52, a2 = 2.1;   // the offset at 30 degrees, the drift at 120 degrees, in the sun's frame
        sim.Sx = x + offset / M * Math.Cos(a1); sim.Sy = y + offset / M * Math.Sin(a1);
        sim.Vx = vx + speed / M * Math.Cos(a2); sim.Vy = vy + speed / M * Math.Sin(a2);
        double phi = Math.Atan2(y - sim.Sy, x - sim.Sx);
        sim.Rot = (float)(phi - Math.PI / 2 + 0.3);
        return sim;
    }

    // The game's HoldStationAutoPilot step, rotation included, with its velocity set on the minor axis.
    internal static Result Stock(double rKm, double ts, double fps, double offset, double speed, double seconds, bool carried = false)
    {
        Sim s = Start(rKm, ts, fps, offset, speed, 0, carried);
        var r = new Result();
        double setX = 0, setY = 0;
        while (s.T < seconds)
        {
            s.Advance();
            double tx, ty, tvx, tvy;
            s.Station(s.T, out tx, out ty, out tvx, out tvy);
            bool still;
            float turn = s.Turn(tx, ty, out still);
            float dvx = (float)(tvx - s.Vx), dvy = (float)(tvy - s.Vy);
            float n11 = Math.Abs(dvx), n12 = Math.Abs(dvy);
            double mg;
            if (n11 <= 1E-11 && n12 <= 1E-11 && still)
            {
                s.Maneuver(0, 0, 0, 1E-10, out mg);
            }
            else
            {
                float num = 0, num2 = 0;
                if (n11 > 1E-11 && n11 > n12) num = dvx < 0 ? -1f : 1f; else s.Vx = tvx;
                if (n12 > 1E-11 && n12 > n11) num2 = dvy < 0 ? -1f : 1f; else s.Vy = tvy;
                float c = (float)Math.Cos(s.Rot), sn = (float)Math.Sin(s.Rot);
                float fx = num * c + num2 * sn, fy = -(num * sn - num2 * c);
                r.Gas += s.Maneuver(fx * s.CapShare, fy * s.CapShare, turn * s.CapShare, s.Dt, out mg);
                r.GasMove += mg;
            }
            double px = (s.Sx - tx) * M, py = (s.Sy - ty) * M;
            double rv = Math.Sqrt((s.Vx - tvx) * (s.Vx - tvx) + (s.Vy - tvy) * (s.Vy - tvy)) * M;
            if (!r.Settled && n11 <= 1E-11 && n12 <= 1E-11)
            {
                r.Settled = true; r.SettleTime = s.T; setX = px; setY = py;
            }
            if (r.Settled)
            {
                r.MaxErr = Math.Max(r.MaxErr, Math.Sqrt((px - setX) * (px - setX) + (py - setY) * (py - setY)));
                r.MaxV = Math.Max(r.MaxV, rv);
            }
        }
        return r;
    }

    // Ad Aspera's: HoldStation.Run's step with the mod's HoldLaw.
    internal static Result Mod(Type lawType, double rKm, double ts, double fps, double offset, double speed, double seconds,
                               double dtOverride = 0, float capShare = -1, double tank = Tank, double thrustScale = 1, bool carried = false, bool accurate = false, bool hover = false, bool told = true)
    {
        Sim s = Start(rKm, ts, fps, offset, speed, dtOverride, carried);
        s.Accurate = accurate;
        if (hover)
        {
            double x0, y0, vx0, vy0, x1, y1, vx1, vy1;
            s.Station(0, out x0, out y0, out vx0, out vy0);
            s.Hover = true;
            s.Station(0, out x1, out y1, out vx1, out vy1);
            s.Sx += x1 - x0; s.Sy += y1 - y0; s.Vx += vx1 - vx0; s.Vy += vy1 - vy0;
        }
        MethodInfo pull = lawType.GetMethod("Pull", BindingFlags.Static | BindingFlags.NonPublic);
        var pulled = new object[7];
        if (capShare >= 0) s.CapShare = capShare;
        s.GasLeft = tank;
        s.Afull = AFullAU * thrustScale;
        object law = Activator.CreateInstance(lawType, true);
        var step = (Action<double, double[]>)Delegate.CreateDelegate(typeof(Action<double, double[]>), law, lawType.GetMethod("Step", BindingFlags.Instance | BindingFlags.NonPublic));
        FieldInfo anchored = lawType.GetField("Anchored", BindingFlags.Instance | BindingFlags.NonPublic);
        FieldInfo ax = lawType.GetField("AnchorX", BindingFlags.Instance | BindingFlags.NonPublic);
        FieldInfo ay = lawType.GetField("AnchorY", BindingFlags.Instance | BindingFlags.NonPublic);
        var io = new double[13];
        var r = new Result();
        double full = s.Afull * M;
        bool wasAnchored = false;
        double anchorX = 0, anchorY = 0;
        while (s.T < seconds)
        {
            s.Advance();
            double tx, ty, tvx, tvy;
            s.Station(s.T, out tx, out ty, out tvx, out tvy);
            bool still;
            float turn = s.Turn(tx, ty, out still);
            io[0] = (s.Sx - tx) * M; io[1] = (s.Sy - ty) * M;
            io[2] = (s.Vx - tvx) * M; io[3] = (s.Vy - tvy) * M;
            io[4] = s.RcsX * M; io[5] = s.RcsY * M;
            io[6] = full; io[7] = s.CapShare;
            if (told)
            {
                double ex0, ey0, evx, evy;
                s.Body(s.T, out ex0, out ey0, out evx, out evy);
                pulled[0] = G * EarthMass * M * M * M; pulled[1] = (s.Sx - ex0) * M; pulled[2] = (s.Sy - ey0) * M;
                pulled[3] = (tvx - evx) * M; pulled[4] = (tvy - evy) * M;
                pull.Invoke(null, pulled);
                io[11] = (double)pulled[5]; io[12] = (double)pulled[6];
            }
            step(s.Dt, io);
            for (int i = 0; i < 11; i++) if (double.IsNaN(io[i]) || double.IsInfinity(io[i])) r.Nan = true;
            bool coast = io[10] != 0.0;
            double mg;
            if (coast && still) s.Maneuver(0, 0, 0, 1E-10, out mg);
            else
            {
                float fx = 0f, fy = 0f;
                if (!coast && full > 0 && s.CapShare > 0)
                {
                    float c = (float)Math.Cos(s.Rot), sn = (float)Math.Sin(s.Rot);
                    double wx = io[8] / full, wy = io[9] / full;
                    double sx = wx * c + wy * sn, sy = -wx * sn + wy * c;
                    double big = Math.Max(Math.Abs(sx), Math.Abs(sy));
                    if (big > s.CapShare) { sx *= s.CapShare / big; sy *= s.CapShare / big; }
                    fx = (float)sx; fy = (float)sy;
                }
                r.MaxF = Math.Max(r.MaxF, Math.Max(Math.Abs(fx), Math.Abs(fy)));
                r.Gas += s.Maneuver(fx, fy, turn * s.CapShare, s.Dt, out mg);
                r.GasMove += mg;
            }
            bool isAnchored = (bool)anchored.GetValue(law);
            if (isAnchored && !wasAnchored) { anchorX = (double)ax.GetValue(law); anchorY = (double)ay.GetValue(law); if (r.Settled) r.Resets++; }
            if (!isAnchored && wasAnchored && r.Settled) r.Resets++;
            wasAnchored = isAnchored;
            if (!r.Settled && isAnchored && coast) { r.Settled = true; r.SettleTime = s.T; }
            if (isAnchored && !r.Anchored) { r.Anchored = true; r.AnchorTime = s.T; }
            if (r.Settled || (dtOverride > 0 && r.Anchored && s.T > r.AnchorTime + 120))
            {
                double ex = io[0] - anchorX, ey = io[1] - anchorY;
                r.MaxErr = Math.Max(r.MaxErr, Math.Sqrt(ex * ex + ey * ey));
                r.MaxV = Math.Max(r.MaxV, Math.Sqrt(io[2] * io[2] + io[3] * io[3]));
            }
            FieldInfo fdx = lawType.GetField("Dx", BindingFlags.Instance | BindingFlags.NonPublic), fdy = lawType.GetField("Dy", BindingFlags.Instance | BindingFlags.NonPublic);
            double ddx = (double)fdx.GetValue(law), ddy = (double)fdy.GetValue(law);
            r.SumD += Math.Sqrt(ddx * ddx + ddy * ddy); r.N++; r.MeanD = r.SumD / r.N;
            if (r.Settled) { double cc = Math.Cos(s.Rot), ss = Math.Sin(s.Rot); r.Ideal += (Math.Abs(ddx * cc + ddy * ss) + Math.Abs(-ddx * ss + ddy * cc)) / full * 0.728 * Rcs * s.Dt; }
            r.MaxVAll = Math.Max(r.MaxVAll, Math.Sqrt(io[2] * io[2] + io[3] * io[3]));
            r.FinalDist = Math.Sqrt(io[0] * io[0] + io[1] * io[1]);
            if (Math.Abs(io[0]) > 1E8 || Math.Abs(io[2]) > 1E4) { r.Diverged = true; break; }
        }
        return r;
    }

    private const double Hour = 3600.0;
    private static readonly KeyValuePair<string, double>[] orbits = { new KeyValuePair<string, double>("low", 6771.0), new KeyValuePair<string, double>("high", 42164.0) };

    private sealed class Case { public KeyValuePair<string, double> O; public double Ts, Fps, Off, V; public bool Shown { get { return O.Key == "low" && Off == 500.0; } } }

    // The grid all three tables fly, in the order they print it.
    private static List<Case> Cases()
    {
        var all = new List<Case>();
        foreach (var o in orbits)
            foreach (double ts in new[] { 1.0, 16.0 })
                foreach (double fps in new[] { 30.0, 144.0 })
                    foreach (double off in new[] { 50.0, 500.0, 5000.0 })
                        foreach (double v in new[] { 0.0, 5.0, 50.0 })
                            all.Add(new Case { O = o, Ts = ts, Fps = fps, Off = off, V = v });
        return all;
    }

    // 6.1 The game's hold and the mod's over the grid.
    internal static void Run(Assembly mod, Action<bool, string> check)
    {
        Type law = mod.GetType("AdAspera.HoldLaw", true);
        List<Case> cases = Cases();
        Result[][] rows = Rows.All(cases.Count, i => cases[i].Fps / cases[i].Ts, i =>
        {
            Case c = cases[i];
            return new[] { Stock(c.O.Value, c.Ts, c.Fps, c.Off, c.V, Hour), Mod(law, c.O.Value, c.Ts, c.Fps, c.Off, c.V, Hour) };
        });
        Console.WriteLine("Hold station: 85 t ship, 12 RCS clusters, throttle at the game's 0.25 (" + (Cap(0.25f) * 100).ToString("F1")
            + "% of " + AFull.ToString("F2") + " m/s2 = " + (Cap(0.25f) * AFull).ToString("F2") + " m/s2 a side), tank "
            + Tank.ToString("F0") + " kg, one hour each.");
        Console.WriteLine("Settle: stock = first inside its 1.5 m/s band; mod = first coasting at its hold point. Drift/err: furthest from where it settled, after. Gas: kg, all thrust incl. the turn.");
        Console.WriteLine("Floor: the least gas that could hold against the push measured (with the ship turned as the game turns it); push: its mean, mm/s2.");
        Console.WriteLine(string.Format("{0,-5} {1,3} {2,4} {3,6} {4,5} | {5,8} {6,9} {7,7} | {8,7} {9,6} {10,7} {11,6} {12,7} {13,6}",
            "orbit", "x", "fps", "offset", "m/s", "stock s", "drift m", "gas kg", "mod s", "err m", "gas kg", "max v", "floor", "push"));
        int unsettled = 0, wide = 0, resets = 0, nan = 0;
        double worstErr = 0, worstSettle = 0;
        for (int i = 0; i < cases.Count; i++)
        {
            Case c = cases[i];
            Result a = rows[i][0], b = rows[i][1];
            Console.WriteLine(string.Format("{0,-5} {1,3} {2,4} {3,6} {4,5} | {5,8:F0} {6,9:F0} {7,7:F1} | {8,7:F0} {9,6:F2} {10,7:F1} {11,6:F3} {12,7:F1} {13,6:F1}",
                c.O.Key, c.Ts, c.Fps, c.Off, c.V, a.SettleTime, a.MaxErr, a.Gas, b.SettleTime, b.MaxErr, b.Gas, b.MaxV, b.Ideal, b.MeanD * 1000));
            if (!b.Settled) unsettled++;
            if (b.MaxErr > 3.0) wide++;
            resets += (int)b.Resets;
            if (b.Nan || b.Diverged) nan++;
            worstErr = Math.Max(worstErr, b.MaxErr);
            if (b.Settled) worstSettle = Math.Max(worstSettle, b.SettleTime);
        }
        Console.WriteLine("Mod: worst settle " + worstSettle.ToString("F0") + " s, worst error after settling " + worstErr.ToString("F2") + " m.");
        check(unsettled == 0, "hold station did not settle in " + unsettled + " cases");
        check(wide == 0, "hold station strayed more than 3 m after settling in " + wide + " cases");
        check(resets == 0, "hold station started over " + resets + " times after settling");
        check(nan == 0, "hold station went wild in " + nan + " cases");
    }

    // 6.2 With CarriedGravity (0.12.8) the sun's share of the push is gone: what is left is the tide over the gap and the
    // game's own step error. The same grid, all of it held to the same standard; the low-orbit 500 m rows shown.
    internal static void RunCarried(Assembly mod, Action<bool, string> check)
    {
        Type law = mod.GetType("AdAspera.HoldLaw", true);
        List<Case> cases = Cases();
        Result[][] rows = Rows.All(cases.Count, i => cases[i].Fps / cases[i].Ts * (cases[i].Shown ? 3 : 1), i =>
        {
            Case c = cases[i];
            Result b = Mod(law, c.O.Value, c.Ts, c.Fps, c.Off, c.V, Hour, carried: true);
            if (!c.Shown) return new[] { b };
            Result a = Mod(law, c.O.Value, c.Ts, c.Fps, c.Off, c.V, Hour);
            return new[] { b, a, Stock(c.O.Value, c.Ts, c.Fps, c.Off, c.V, Hour), Stock(c.O.Value, c.Ts, c.Fps, c.Off, c.V, Hour, true) };
        });
        Console.WriteLine("With CarriedGravity (0.12.8), low orbit, 500 m off: the mod's hold, before and after (gas kg, error m after settling, push mm/s2).");
        Console.WriteLine(string.Format("{0,3} {1,4} {2,5} | {3,8} {4,7} {5,6} | {6,8} {7,7} {8,6} | {9,8} {10,8}",
            "x", "fps", "m/s", "gas", "err", "push", "gas", "err", "push", "stock gas", "carried"));
        int cUnsettled = 0, cWide = 0, cResets = 0, cNan = 0;
        double cWorst = 0, gasBefore = 0, gasAfter = 0;
        for (int i = 0; i < cases.Count; i++)
        {
            Case c = cases[i];
            Result b = rows[i][0];
            if (!b.Settled) cUnsettled++;
            if (b.MaxErr > 3.0) cWide++;
            cResets += (int)b.Resets;
            if (b.Nan || b.Diverged) cNan++;
            cWorst = Math.Max(cWorst, b.MaxErr);
            if (c.Shown)
            {
                Result a = rows[i][1], sa = rows[i][2], sb = rows[i][3];
                gasBefore += a.Gas; gasAfter += b.Gas;
                Console.WriteLine(string.Format("{0,3} {1,4} {2,5} | {3,8:F1} {4,7:F2} {5,6:F1} | {6,8:F1} {7,7:F2} {8,6:F1} | {9,8:F1} {10,8:F1}",
                    c.Ts, c.Fps, c.V, a.Gas, a.MaxErr, a.MeanD * 1000, b.Gas, b.MaxErr, b.MeanD * 1000, sa.Gas, sb.Gas));
            }
        }
        Console.WriteLine("Carried, whole grid: worst error after settling " + cWorst.ToString("F2") + " m; low orbit 500 m rows, gas " + gasBefore.ToString("F1") + " kg before, " + gasAfter.ToString("F1") + " kg after.");
        check(cUnsettled == 0, "carried: hold station did not settle in " + cUnsettled + " cases");
        check(cWide == 0, "carried: hold station strayed more than 3 m after settling in " + cWide + " cases");
        check(cResets == 0, "carried: hold station started over " + cResets + " times after settling");
        check(cNan == 0, "carried: hold station went wild in " + cNan + " cases");
        check(gasAfter < gasBefore, "carried: hold station used no less gas");
    }

    // 6.3 The hold at its limits: long frames, too little thrust, no gas, full throttle.
    /// <summary>Beside something that hangs in place in full gravity (a Venus cloud city): 9.6 m/s2 of it, more than the measured push may ever reach.</summary>
    internal static void RunHover(Assembly mod, Action<bool, string> check)
    {
        Type law = mod.GetType("AdAspera.HoldLaw", true);
        double g = G * EarthMass * M * M * M / (6371000.0 * 6371000.0);
        Console.WriteLine("Hovering beside a cloud city: " + g.ToString("F2") + " m/s2 of gravity, thrust for 20 m/s2 a side, half an hour.");
        double scale = 20.0 / AFull;
        foreach (bool carried in new[] { false, true })
            foreach (double ts in new[] { 1.0, 16.0 })
                foreach (double fps in new[] { 30.0, 144.0 })
                    foreach (double v in new[] { 0.0, 5.0, 50.0 })
                    {
                        Result b = Mod(law, 6371.0, ts, fps, 500, v, 1800, 0, 1f, 1e9, scale, carried, false, true);
                        string what = "x" + ts + ", " + fps + " fps, " + v + " m/s" + (carried ? ", carried" : "");
                        Console.WriteLine("  " + what + ": holding from " + b.AnchorTime.ToString("F0") + " s, " + b.FinalDist.ToString("F1") + " m off at the end (from 500), fastest " + b.MaxVAll.ToString("F1") + " m/s.");
                        check(b.Anchored && !b.Nan && !b.Diverged && b.FinalDist < 500.0 + 60.0 + 12.0 * v && b.MaxVAll < v + 6.0, "hold station does not hold beside a cloud city (" + what + ")");
                    }
        Result blind = Mod(law, 6371.0, 1, 30, 500, 0, 600, 0, 1f, 1e9, scale, false, false, true, false);
        Console.WriteLine("  Without being told of the pull (0.12.6 to 0.21.0): " + blind.FinalDist.ToString("F0") + " m off after ten minutes, fastest " + blind.MaxVAll.ToString("F0") + " m/s.");
        check(blind.FinalDist > 1000.0, "the hover test does not show the fault it is there for");
        // Too little thrust to stay up: it sinks, without going wild.
        Result weak = Mod(law, 6371.0, 1, 30, 500, 0, 60, 0, 1f, 1e9, 5.0 / AFull, false, false, true);
        Console.WriteLine("  Thrust for 5 m/s2: " + weak.FinalDist.ToString("F0") + " m off after a minute, thrust at most " + weak.MaxF.ToString("F2") + " of full.");
        check(!weak.Nan && weak.MaxF <= 1.0001, "hold station without the thrust to hover went wild");
    }

    internal static void RunLimits(Assembly mod, Action<bool, string> check)
    {
        Type law = mod.GetType("AdAspera.HoldLaw", true);
        // A long frame: 16x with the frame held at Unity's 1/3 s ceiling, 5.3 s steps.
        foreach (var o in orbits)
            foreach (double v in new[] { 0.0, 50.0 })
            {
                Result b = Mod(law, o.Value, 16, 3, 500, v, Hour, 16.0 / 3.0);
                Console.WriteLine("5.3 s steps, " + o.Key + ", " + v + " m/s: holding from " + b.AnchorTime.ToString("F0") + " s, coasting from " + b.SettleTime.ToString("F0") + " s, err " + b.MaxErr.ToString("F2") + " m, gas " + b.Gas.ToString("F1") + " kg, max v after " + b.MaxV.ToString("F3") + " m/s.");
                // In low orbit the game's own step error at 5.3 s is a push of about 0.4 m/s2 that turns round once an
                // orbit: the hold is expected to stay close and steady, not to coast.
                check(b.Anchored && !b.Nan && !b.Diverged && b.MaxErr < 50.0 && b.MaxV < 0.5, "hold station strayed with 5.3 s steps (" + o.Key + ", " + v + " m/s)");
            }

        // Too little thrust for the push (a throttle share giving 5 mm/s2 against about 28 mm/s2 at 16x, 30 fps, in low orbit):
        // it should drift, thrusting no harder than allowed, without swinging or going wild.
        {
            float share = (float)(0.005 / AFull);
            Result b = Mod(law, 6771.0, 16, 30, 500, 5, Hour, 0, share);
            Console.WriteLine("Weak thrust (" + (share * AFull * 1000).ToString("F1") + " mm/s2): settled " + b.Settled + ", max thrust share " + (b.MaxF / share).ToString("F3") + " of allowed, fastest " + b.MaxVAll.ToString("F2") + " m/s, " + b.FinalDist.ToString("F0") + " m off after an hour (from 500), gas " + b.Gas.ToString("F1") + " kg.");
            check(!b.Nan && !b.Diverged && b.MaxF <= share * 1.0001, "hold station with weak thrust went wild or over its share");
        }
        // Out of gas part way (5 kg in the tank, 50 m/s to take off): thrust stops, nothing goes wild.
        {
            Result b = Mod(law, 6771.0, 16, 30, 500, 50, 600, 0, -1, 5.0);
            Console.WriteLine("Out of gas: used " + b.Gas.ToString("F2") + " of 5 kg, settled " + b.Settled + ".");
            check(!b.Nan && !b.Diverged && b.Gas <= 5.0 + 1e-9, "hold station misbehaved out of gas");
        }
        // Full throttle: the same at the strongest the player can set.
        {
            Result b = Mod(law, 6771.0, 16, 30, 5000, 50, Hour, 0, 1f);
            Console.WriteLine("Full throttle, low, 16x 30 fps, 5 km, 50 m/s: settled " + b.SettleTime.ToString("F0") + " s, err " + b.MaxErr.ToString("F2") + " m, gas " + b.Gas.ToString("F1") + " kg.");
            check(b.Settled && !b.Nan && b.MaxErr < 3.0, "hold station at full throttle");
        }
    }

    // 6.4 With AccurateStep (0.12.9) as well: the game's step error is gone, so the push left is the tide over the gap. The whole grid
    // held to the same standard; the low-orbit 500 m rows shown, 0.12.8 against 0.12.9.
    internal static void RunAccurate(Assembly mod, Action<bool, string> check)
    {
        Type law = mod.GetType("AdAspera.HoldLaw", true);
        List<Case> cases = Cases();
        Result[][] rows = Rows.All(cases.Count, i => cases[i].Fps / cases[i].Ts * (cases[i].Shown ? 2 : 1), i =>
        {
            Case c = cases[i];
            Result b = Mod(law, c.O.Value, c.Ts, c.Fps, c.Off, c.V, Hour, carried: true, accurate: true);
            return c.Shown ? new[] { b, Mod(law, c.O.Value, c.Ts, c.Fps, c.Off, c.V, Hour, carried: true) } : new[] { b };
        });
        Console.WriteLine();
        Console.WriteLine("Hold station with AccurateStep (0.12.9), low orbit, 500 m off: gas kg, error m after settling, push mm/s2; 0.12.8 against 0.12.9.");
        Console.WriteLine(string.Format("{0,3} {1,4} {2,5} | {3,8} {4,7} {5,6} | {6,8} {7,7} {8,6}", "x", "fps", "m/s", "0.12.8", "err", "push", "0.12.9", "err", "push"));
        int un = 0, wide = 0, resets = 0, nan = 0;
        double worst = 0;
        var before = new Dictionary<double, double>(); var after = new Dictionary<double, double>();
        for (int i = 0; i < cases.Count; i++)
        {
            Case c = cases[i];
            Result b = rows[i][0];
            if (!b.Settled) un++;
            if (b.MaxErr > 3.0) wide++;
            resets += (int)b.Resets;
            if (b.Nan || b.Diverged) nan++;
            worst = Math.Max(worst, b.MaxErr);
            if (c.Shown)
            {
                Result a = rows[i][1];
                double key = c.Ts;
                before[key] = (before.ContainsKey(key) ? before[key] : 0) + a.Gas;
                after[key] = (after.ContainsKey(key) ? after[key] : 0) + b.Gas;
                Console.WriteLine(string.Format("{0,3} {1,4} {2,5} | {3,8:F1} {4,7:F2} {5,6:F1} | {6,8:F1} {7,7:F2} {8,6:F1}",
                    c.Ts, c.Fps, c.V, a.Gas, a.MaxErr, a.MeanD * 1000, b.Gas, b.MaxErr, b.MeanD * 1000));
            }
        }
        Console.WriteLine("Accurate, whole grid: worst error after settling " + worst.ToString("F2") + " m; low orbit 500 m rows, gas at 1x "
            + before[1.0].ToString("F1") + " kg before, " + after[1.0].ToString("F1") + " after; at 16x " + before[16.0].ToString("F1") + " before, " + after[16.0].ToString("F1") + " after.");
        check(un == 0, "accurate: hold station did not settle in " + un + " cases");
        check(wide == 0, "accurate: hold station strayed more than 3 m after settling in " + wide + " cases");
        check(resets == 0, "accurate: hold station started over " + resets + " times after settling");
        check(nan == 0, "accurate: hold station went wild in " + nan + " cases");
        check(after[16.0] < before[16.0] && after[1.0] <= before[1.0] * 1.02, "accurate: hold station used more gas");
    }

}
