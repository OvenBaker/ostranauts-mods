using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

// 7. Fitting an orbit to a coasting ship and letting it go again, as super fast-forward does in 1.1.0.7 for every
//    free coasting ship (GUIFFWD: CreateOrbitBO, which fits with CreateBOFromSitu, then Ship.UnlockFromOrbit or
//    DockGroup.ReleaseOrbit), and as the nav station does for the player's ship.
//    The fit is the game's own CreateBOFromSitu, first as it is and then as ConsistentGravity's transpiler leaves
//    it. Harmony cannot patch outside the game here (its MonoMod detour libraries ship with BepInEx, not in its
//    core folder), so the patched fit is had another way: the method uses the constant only as G times the
//    body's mass, so the stock method run with the body's mass scaled by (game G / true G) gives the patched
//    result to the last bit or two. Check 5 shows the constant is there once to be replaced. The reference is the path the ship
//    would coast on round the planet under the gravity that actually pulls ships (StarSystem.fGravAccelConstant),
//    integrated finely; the game's own free flight is pulled by the one body only, as here. Release is
//    Rails.Release / Rails.ReleaseGroup, called where the patches call them.
//    Needs 1.1.0.7 (CreateBOFromSitu); on 1.1.0.4 the fit takes a Ship, which cannot be made outside the game,
//    and the round trip is skipped.
internal static class ReleaseTests
{
    private const double M = 149597863936.0;     // metres per AU, as the game's orbit fit counts them
    private delegate bool OwnFn(BodyOrbit bo, double t, bool corrected, out double x, out double y, out double vx, out double vy);
    private delegate bool VelFn(BodyOrbit bo, double t, bool corrected, out double vx, out double vy);

    private sealed class Case { public string Name; public double Km, Speed, Angle; public int Dir; }

    // Relative two-body motion under mu (m3/s2), RK4 at 0.25 s: the coasting path the orbit stands in for.
    private static void Coast(double mu, double[] s, double seconds)
    {
        double h = 0.25;
        int n = (int)Math.Round(seconds / h);
        Func<double[], double[]> f = y =>
        {
            double r2 = y[0] * y[0] + y[1] * y[1], r3 = r2 * Math.Sqrt(r2);
            return new[] { y[2], y[3], -mu * y[0] / r3, -mu * y[1] / r3 };
        };
        for (int i = 0; i < n; i++)
        {
            double[] k1 = f(s);
            double[] k2 = f(Add(s, k1, h / 2)), k3 = f(Add(s, k2, h / 2)), k4 = f(Add(s, k3, h));
            for (int j = 0; j < 4; j++) s[j] += h / 6 * (k1[j] + 2 * k2[j] + 2 * k3[j] + k4[j]);
        }
    }

    private static double[] Add(double[] a, double[] b, double k)
    {
        return new[] { a[0] + b[0] * k, a[1] + b[1] * k, a[2] + b[2] * k, a[3] + b[3] * k };
    }

    private static double VX(VelFn velocityAt, BodyOrbit bo, double t) { double x, y; velocityAt(bo, t, true, out x, out y); return x; }
    private static double VY(VelFn velocityAt, BodyOrbit bo, double t) { double x, y; velocityAt(bo, t, true, out x, out y); return y; }

    internal static void Run(Assembly mod, Action<bool, string> check, Func<List<BodyOrbit>> build)
    {
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        Type rails = mod.GetType("AdAspera.Rails", true);
        var own = (OwnFn)Delegate.CreateDelegate(typeof(OwnFn), rails.GetMethod("Own", any));
        var velocityAt = (VelFn)Delegate.CreateDelegate(typeof(VelFn), rails.GetMethod("VelocityAt", any));
        var railsUpdate = (Func<BodyOrbit, double, bool, bool, bool>)Delegate.CreateDelegate(typeof(Func<BodyOrbit, double, bool, bool, bool>), rails.GetMethod("Update", any));
        MethodInfo release = rails.GetMethod("Release", any);
        MethodInfo releaseGroup = rails.GetMethod("ReleaseGroup", any);
        Type gravity = mod.GetType("AdAspera.OrbitGravityPatch", true);
        double gGame = (double)gravity.GetMethod("Game", any).Invoke(null, null);
        MethodInfo fit = typeof(BodyOrbit).GetMethod("CreateBOFromSitu", any);
        if (fit == null || fit.GetParameters()[0].ParameterType != typeof(ShipSitu))
        {
            Console.WriteLine("Fit and release: this game has no CreateBOFromSitu (1.1.0.4); skipped.");
            return;
        }

        List<BodyOrbit> tree = build();
        BodyOrbit venus = tree.First(b => b.strName == "Venus");
        double t0 = 6.56e10 + 4321.0;
        Action<double> at = t => { StarSystem.fEpoch = t; foreach (BodyOrbit b in tree) railsUpdate(b, t, true, true); };   // as FreshVelocity leaves them
        at(t0);
        double mu = gGame * venus.fMass;
        double vX0 = VX(velocityAt, venus, t0), vY0 = VY(velocityAt, venus, t0);

        var cases = new[]
        {
            new Case { Name = "low circular", Km = 6600, Speed = 1.0, Angle = 0.3, Dir = 1 },
            new Case { Name = "e~0.2", Km = 8000, Speed = 1.1, Angle = 2.0, Dir = 1 },
            new Case { Name = "retrograde e~0.4", Km = 12000, Speed = 0.75, Angle = 4.0, Dir = -1 },
            new Case { Name = "e~0.4 at VORB's height", Km = 17000, Speed = 1.18, Angle = 5.5, Dir = 1 },
        };
        const double Skip = 6 * 3600.0;

        Console.WriteLine("Fit and release round Venus (the game's CreateBOFromSitu), " + (Skip / 3600).ToString("F0") + " h on the orbit then let go, against the coasting path under the gravity that pulls ships:");
        Console.WriteLine(string.Format("{0,-24} {1,-6} {2,12} {3,10} {4,12} {5,12}", "case", "fit", "dv at fit", "offset m", "pos err m", "vel err m/s"));
        var results = new Dictionary<string, double[]>();
        BodyOrbit kept = null;
        Case keptCase = null;
        double[] keptOffset = null;
        double trueMass = venus.fMass;
        try
        {
            foreach (string pass in new[] { "stock", "mod" })
            {
                foreach (Case c in cases)
                {
                    at(t0);
                    venus.fMass = pass == "mod" ? trueMass * (gGame / 6.6740800386266841E-11) : trueMass;
                    double r = c.Km * 1000.0, v = Math.Sqrt(mu / r) * c.Speed;
                    double[] s = { r * Math.Cos(c.Angle), r * Math.Sin(c.Angle), -c.Dir * v * Math.Sin(c.Angle), c.Dir * v * Math.Cos(c.Angle) };
                    var situ = new ShipSitu(false);
                    situ.vPosx = venus.dXReal + s[0] / M;
                    situ.vPosy = venus.dYReal + s[1] / M;
                    situ.vVelX = vX0 + s[2] / M;
                    situ.vVelY = vY0 + s[3] / M;
                    BodyOrbit bo = (BodyOrbit)fit.Invoke(null, new object[] { situ, "fit " + c.Name, 1e5, venus });
                    if (bo == null) { check(false, pass + " fit refused " + c.Name); continue; }

                    // Held on the orbit (ShipSitu.LockToOrbit): the orbit's place plus the offset at the moment of the fit.
                    double x, y, ovx, ovy;
                    own(bo, t0, true, out x, out y, out ovx, out ovy);
                    double offX = s[0] / M - x, offY = s[1] / M - y;
                    double dv0 = Math.Sqrt((ovx - s[2] / M) * (ovx - s[2] / M) + (ovy - s[3] / M) * (ovy - s[3] / M)) * M;
                    double off = Math.Sqrt(offX * offX + offY * offY) * M;

                    // Let go after the skip: where the orbit puts it, and the velocity CleanRelease gives it.
                    double t1 = t0 + Skip;
                    at(t1);
                    railsUpdate(bo, t1, true, true);
                    var free = new ShipSitu(false);
                    free.vPosx = bo.dXReal + offX;
                    free.vPosy = bo.dYReal + offY;
                    free.vVelX = VX(velocityAt, bo, t1 - 1.2);           // a velocity left from earlier, as the game's can be
                    free.vVelY = VY(velocityAt, bo, t1 - 1.2);
                    release.Invoke(null, new object[] { free, bo, 0.0 });
                    double evx = VX(velocityAt, bo, t1), evy = VY(velocityAt, bo, t1);
                    check(free.vVelX == evx && free.vVelY == evy, pass + " " + c.Name + ": release did not give the orbit's velocity now");
                    release.Invoke(null, new object[] { free, bo, 0.0 });
                    check(free.vVelX == evx && free.vVelY == evy, pass + " " + c.Name + ": a second release changed the velocity again");

                    venus.fMass = trueMass;
                    double[] coast = (double[])s.Clone();
                    Coast(mu, coast, Skip);
                    double px = (free.vPosx - venus.dXReal) * M, py = (free.vPosy - venus.dYReal) * M;
                    double qx = (free.vVelX - VX(velocityAt, venus, t1)) * M, qy = (free.vVelY - VY(velocityAt, venus, t1)) * M;
                    double perr = Math.Sqrt((px - coast[0]) * (px - coast[0]) + (py - coast[1]) * (py - coast[1]));
                    double verr = Math.Sqrt((qx - coast[2]) * (qx - coast[2]) + (qy - coast[3]) * (qy - coast[3]));
                    results[pass + c.Name] = new[] { dv0, off, perr, verr };
                    Console.WriteLine(string.Format("{0,-24} {1,-6} {2,12:G3} {3,10:G3} {4,12:G3} {5,12:G3}", c.Name, pass, dv0, off, perr, verr));
                    if (pass == "mod" && kept == null) { kept = bo; keptCase = c; keptOffset = new[] { offX, offY }; }
                }
            }
        }
        finally
        {
            venus.fMass = trueMass;
        }

        // With ConsistentGravity the ship comes off the orbit on the path it was coasting on, to within what the
        // game's fit itself places: its period-shift search stops a few hundred metres along the orbit from the ship
        // (the "offset" column, carried as a fixed offset while held), and the orbit's velocity there is up to about
        // half a m/s from the ship's. That is the game's own, and the same with the clock near zero, so not a time
        // rounding. Limits: within 1 m/s at the fit, and after six hours within 2 km and 1 m/s. The stock fit, with
        // the stronger gravity, misses by thousands of km and km/s; it must be at least 100 times worse.
        foreach (Case c in cases)
        {
            double[] m, st;
            if (!results.TryGetValue("mod" + c.Name, out m) || !results.TryGetValue("stock" + c.Name, out st)) continue;
            check(m[0] < 1.0, c.Name + ": velocity at the fit off by " + m[0] + " m/s with ConsistentGravity");
            check(m[2] < 2000.0 && m[3] < 1.0, c.Name + ": after the skip off by " + m[2] + " m, " + m[3] + " m/s with ConsistentGravity");
            check(st[2] > 100.0 * Math.Max(m[2], 1.0), c.Name + ": the stock fit is not worse (" + st[2] + " m against " + m[2] + " m)");
        }

        // A docked group let go (Rails.ReleaseGroup, as GroupReleasePatch calls it after DockGroup.ReleaseOrbit):
        // every member the game moves with the anchor gets the anchor's new velocity, the orbit's velocity now,
        // exactly; no position moves; a member held to a body is left alone.
        if (kept != null)
        {
            double t1 = t0 + 1234.5;
            at(t1);
            railsUpdate(kept, t1, true, true);
            double sx = VX(velocityAt, kept, t1 - 1.4), sy = VY(velocityAt, kept, t1 - 1.4);   // stale, as the game's own refresh can leave it
            var anchor = new ShipSitu(false);
            anchor.vPosx = kept.dXReal + keptOffset[0];
            anchor.vPosy = kept.dYReal + keptOffset[1];
            anchor.vVelX = sx; anchor.vVelY = sy;
            var members = new List<ShipSitu>();
            double[][] offsets = { new[] { 40.0, 0.0 }, new[] { -35.0, 12.0 }, new[] { 0.0, -120.0 }, new[] { 300.0, 210.0 } };
            foreach (double[] o in offsets)
            {
                var m = new ShipSitu(false);
                m.vPosx = anchor.vPosx + o[0] / M;
                m.vPosy = anchor.vPosy + o[1] / M;
                m.vVelX = sx; m.vVelY = sy;
                members.Add(m);
            }
            members[3].bBOLocked = true;                                   // held to a body: not the group's to move
            members[3].vVelX = sx * 0.5;
            double[] px = members.Select(m => m.vPosx).ToArray(), py = members.Select(m => m.vPosy).ToArray();
            double ax = anchor.vPosx, ay = anchor.vPosy;
            bool changed = (bool)releaseGroup.Invoke(null, new object[] { anchor, members, kept, 0.0 });
            double ex = VX(velocityAt, kept, t1), ey = VY(velocityAt, kept, t1);
            check(changed && anchor.vVelX == ex && anchor.vVelY == ey, "group release: the anchor did not get the orbit's velocity now");
            int same = 0;
            for (int i = 0; i < 3; i++) if (members[i].vVelX == anchor.vVelX && members[i].vVelY == anchor.vVelY) same++;
            check(same == 3, "group release: " + (3 - same) + " member(s) do not share the anchor's velocity");
            check(members[3].vVelX == sx * 0.5 && members[3].vVelY == sy, "group release: a member held to a body was moved");
            bool still = anchor.vPosx == ax && anchor.vPosy == ay;
            for (int i = 0; i < members.Count; i++) still &= members[i].vPosx == px[i] && members[i].vPosy == py[i];
            check(still, "group release moved a position");
            double jolt = Math.Sqrt((ex - sx) * (ex - sx) + (ey - sy) * (ey - sy)) * M;
            Console.WriteLine("Docked group let go (" + keptCase.Name + " orbit): anchor and " + same + " members on the orbit's velocity now, exactly (the stale figure replaced was "
                + jolt.ToString("G3") + " m/s out); relative positions unchanged to the bit; a member held to a body left alone.");

            // A velocity so far from the orbit's that something else set it: nothing in the group is touched.
            anchor.vVelX = sx + 1e-7; anchor.vVelY = sy;
            foreach (ShipSitu m in members.Take(3)) { m.vVelX = anchor.vVelX; m.vVelY = anchor.vVelY; }
            changed = (bool)releaseGroup.Invoke(null, new object[] { anchor, members, kept, 0.0 });
            check(!changed && anchor.vVelX == sx + 1e-7 && members[0].vVelX == sx + 1e-7, "group release changed a velocity set by something else");
            at(t0);
        }
    }
}
