using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Random = System.Random;

// 10. Traffic (Ad Aspera 0.12.10): ships that fly on lift rotors alone, and AI ships the game has taken out of play at a
//     station. The harness of 8 and 9: the game's own ShipSitu.TimeAdvance, its pull line for line, its bodies through
//     Rails, and the mod's own code from the DLL. Venus is the harness's (the game's radius and mass); its air is a table
//     made up here from rounded, representative figures (about 9,000 kPa at the surface, 150 at 50 km, 25 at 100 km, 1 at
//     200 km, 0.02 at 350 km, nothing above), read through the game's own BodyOrbit.GetAtmosphereAtDistance. A cloud
//     station is a point on rails 50 km up, going round with the clouds once in about 12 days (37 m/s), not in orbit.
//     The ship is Sundancer-like: rotor strength 450, 1,073 kg, no thrusters, a 300 m collision radius (the game gives a
//     ship 20 m of radius per tile of its length).
//     10.1 Rotors: efficiency, acceleration, where rotors can hold a ship up; what counts as rotors alone.
//     10.2 The hand-flying law: the mod's against the copy of the game's AIIntercept2 (Intercept, in AccurateTests.cs),
//          the same pilot with a different engine, and no NaN at the edges.
//     10.3 Flying by hand on rotors under Venus's pull, to a point held at 50 km, against the game's result (no thrust).
//     10.4 Ships out of play held beside a cloud station, against the game's fall.
internal static partial class CarryTests
{
    private delegate void DecideFn(double px, double py, double vx, double vy, double cx, double cy, double cvx, double cvy, double trim,
                                   bool atc, double atcVX, double atcVY, double maxSpeed, double timeDiff, double accel,
                                   out float thrustX, out float thrustY, out float aimX, out float aimY);
    private delegate bool CanHoldFn(float strength, double mass, double radius, BodyOrbit bo, double x, double y, double k);

    private static Func<double, float> efficiency;
    private static Func<float, float, double, double> rotorAccel;
    private static Func<double, double, double, double> pull;
    private static Func<BodyOrbit, double, double, double> outsideKPa;
    private static CanHoldFn canHold;
    private static Func<float, double, bool> rotorsOnly;
    private static DecideFn decide;
    private static Action<ShipSitu, ShipSitu, BodyOrbit> park;
    private static float parkGap;

    private const float Strength = 450f;
    private const double ShipMass = 1073.0;
    private const double ShipRadiusM = 300.0, StationRadiusM = 1500.0;
    private const double VenusKm = 6052.0;

    // Altitude (km) at the top of each layer, and its pressure (kPa); the game's tables give the top as a distance from the centre.
    private static readonly double[,] VenusAir =
    {
        { 5, 9000 }, { 10, 5000 }, { 20, 2000 }, { 30, 1000 }, { 48, 200 }, { 52, 100 }, { 70, 80 }, { 100, 25 }, { 200, 1 }, { 350, 0.02 },
    };

    private static JsonAtmosphere[] Air(double radiusKm, double[,] table)
    {
        var layers = new JsonAtmosphere[table.GetLength(0)];
        for (int i = 0; i < layers.Length; i++)
            layers[i] = new JsonAtmosphere { strName = "layer " + i, fMaxAltitude = (float)(radiusKm + table[i, 0]), fCO2 = (float)table[i, 1], fTemp = 300f };
        return layers;
    }

    // A point on rails round Venus at this altitude, going round in this many days (a cloud station, or something held there).
    private static BodyOrbit CloudRail(Sys sys, string name, double altKm, double days, double deg)
    {
        double r = (VenusKm + altKm) / 149597872.0;
        return sys.Add(new BodyOrbit(name, r, r, deg, 0.0, days * 86400.0 / Year, 1.0, 100000.0, 1.0, sys.All["Venus"]));
    }

    internal static void RunTraffic(Assembly mod, Action<bool, string> chk)
    {
        Sys sys = Bind(mod, chk);
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        Type carry = mod.GetType("AdAspera.Carry", true);
        beginFrame3 = (Action<double, bool, bool>)Delegate.CreateDelegate(typeof(Action<double, bool, bool>),
            carry.GetMethod("BeginFrame", any, null, new[] { typeof(double), typeof(bool), typeof(bool) }, null));
        Type rotors = mod.GetType("AdAspera.Rotors", true), law = mod.GetType("AdAspera.HandLaw", true), parked = mod.GetType("AdAspera.Parked", true);
        efficiency = (Func<double, float>)Delegate.CreateDelegate(typeof(Func<double, float>), rotors.GetMethod("Efficiency", any));
        rotorAccel = (Func<float, float, double, double>)Delegate.CreateDelegate(typeof(Func<float, float, double, double>), rotors.GetMethod("Accel", any));
        pull = (Func<double, double, double, double>)Delegate.CreateDelegate(typeof(Func<double, double, double, double>), rotors.GetMethod("Pull", any));
        outsideKPa = (Func<BodyOrbit, double, double, double>)Delegate.CreateDelegate(typeof(Func<BodyOrbit, double, double, double>), rotors.GetMethod("OutsideKPa", any));
        canHold = (CanHoldFn)Delegate.CreateDelegate(typeof(CanHoldFn), rotors.GetMethod("CanHold", any, null,
            new[] { typeof(float), typeof(double), typeof(double), typeof(BodyOrbit), typeof(double), typeof(double), typeof(double) }, null));
        rotorsOnly = (Func<float, double, bool>)Delegate.CreateDelegate(typeof(Func<float, double, bool>), rotors.GetMethod("Only", any, null, new[] { typeof(float), typeof(double) }, null));
        decide = (DecideFn)Delegate.CreateDelegate(typeof(DecideFn), law.GetMethod("Decide", any));
        park = (Action<ShipSitu, ShipSitu, BodyOrbit>)Delegate.CreateDelegate(typeof(Action<ShipSitu, ShipSitu, BodyOrbit>), parked.GetMethod("Place", any));
        parkGap = (float)parked.GetField("Gap", any).GetValue(null);

        BodyOrbit venus = sys.All["Venus"];
        venus.aAtmospheres = Air(VenusKm, VenusAir);
        // As the game reads it with the mod in (0.15.0, SmoothAir): the same table, smooth between its heights, as a layer every 2 km.
        var smooth = (Func<BodyOrbit, double, JsonAtmosphere, JsonAtmosphere>)Delegate.CreateDelegate(typeof(Func<BodyOrbit, double, JsonAtmosphere, JsonAtmosphere>), mod.GetType("AdAspera.SmoothAir", true).GetMethod("At", any));
        var fine = new List<JsonAtmosphere>();
        double airTop = venus.aAtmospheres[venus.aAtmospheres.Length - 1].fMaxAltitude;
        for (double r = VenusKm + 2; r <= airTop; r += 2)
        {
            JsonAtmosphere layer = smooth(venus, r / 149597872.0, venus.GetAtmosphereAtDistance(r / 149597872.0));
            layer.fMaxAltitude = (float)r;
            fine.Add(layer);
        }
        venus.aAtmospheres = fine.ToArray();

        Console.WriteLine("Traffic: ships on lift rotors alone, and ships out of play at a station. Venus with a made-up air table; a Sundancer-like ship");
        Console.WriteLine("(rotors 450, 1,073 kg, no thrusters, 300 m radius); a cloud station on rails 50 km up, round with the clouds in 12 days.");
        RotorSums(venus);
        LawMatches();
        RotorFlight(sys, venus);
        ParkedHold(sys, venus);
    }

    private static double Alt(ShipSitu s, BodyOrbit body) { return Dist(s, body) / 1000.0 - VenusKm; }

    // 10.1 The rotor sums.
    private static void RotorSums(BodyOrbit venus)
    {
        Console.WriteLine();
        int bad = 0;
        // Efficiency: outside kPa / 100, from 0 to 1.5 (Ship.CurrentRotorEfficiency); below 1 to the power 0.7 (0.15.0).
        var eff = new[] { new[] { -5.0, 0 }, new[] { 0.0, 0 }, new[] { 50.0, Math.Pow(0.5, 0.7) }, new[] { 100.0, 1 }, new[] { 150.0, 1.5 }, new[] { 9000.0, 1.5 } };
        foreach (double[] e in eff) if (Math.Abs(efficiency(e[0]) - (float)e[1]) > 1e-6) bad++;
        check(bad == 0, "rotor efficiency is not outside kPa / 100 between 0 and 1.5, to the power 0.7 below 1");
        // Acceleration at full throttle, as Ship.Maneuver works it out in ROTOR mode (strength x efficiency / 149597870f / mass).
        double a1 = rotorAccel(Strength, 1f, ShipMass) * MG, want = Strength / (double)149597870f / ShipMass * MG;
        check(Math.Abs(a1 / want - 1) < 1e-9, "rotor acceleration is not strength x efficiency / 149597872 / mass (" + a1 + " against " + want + " m/s2)");
        check(rotorAccel(Strength, 1f, 0.0) > 0 && !double.IsInfinity(rotorAccel(Strength, 1f, 0.0)), "rotor acceleration with no mass is not finite");
        // Where the rotors can hold the ship: the air (kPa), what that gives and the pull, by altitude.
        double k = (double)GravK, radius = ShipRadiusM / MG;
        Func<double, bool> holds = km => canHold(Strength, ShipMass, radius, venus, venus.dXReal + (VenusKm + km) / 149597872.0, venus.dYReal, k);
        Console.WriteLine("Rotors at Venus (made-up air), by altitude: kPa read / rotor m/s2 at full throttle / pull m/s2 / can hold.");
        var line = new List<string>();
        foreach (double km in new[] { 1.0, 50, 100, 150, 190, 200, 300, 400 })
        {
            double d = (VenusKm + km) / 149597872.0, kpa = outsideKPa(venus, d, radius);
            double a = rotorAccel(Strength, efficiency(kpa), ShipMass) * MG, g = pull(k, venus.fMass, d) * MG;
            line.Add(km + " km: " + kpa.ToString("G3") + " / " + a.ToString("F1") + " / " + g.ToString("F2") + " / " + (holds(km) ? "yes" : "no"));
        }
        Console.WriteLine("  " + string.Join("; ", line));
        double lo = 50, hi = 350;
        for (int i = 0; i < 60; i++) { double mid = 0.5 * (lo + hi); if (holds(mid)) lo = mid; else hi = mid; }
        Console.WriteLine("  Ceiling for this ship: " + lo.ToString("F1") + " km (the cloud stations are at 50 km).");
        check(holds(50) && holds(1) && holds(150), "rotors cannot hold the ship at 1, 50 or 150 km in thick air");
        check(!holds(300) && !holds(400), "rotors hold the ship at 300 km (thin air) or 400 km (no air)");
        check(lo > 195 && lo < 230, "the rotor ceiling is not where the smooth air thins to about 0.5 kPa (" + lo + " km)");
        var bare = new BodyOrbit("Airless", 1, 1, 0, 0, 1, VenusKm, venus.fMass, 1, null);
        check(!canHold(Strength, ShipMass, radius, bare, bare.dXReal + (VenusKm + 50) / 149597872.0, bare.dYReal, k), "rotors hold a ship up over a body with no air");
        check(!canHold(0f, ShipMass, radius, venus, venus.dXReal + (VenusKm + 50) / 149597872.0, venus.dYReal, k), "no rotors hold a ship up");
        // Rotors alone: rotors and no thrust from thrusters (none fitted is 0; 0/0 with no mass is NaN). A ship with thrusters is not.
        double rcs = 100f * (0.728f * 2f) * 5.26077E-09f / 1458.0;       // two RCS clusters (Ship.RCSAccelMax)
        check(rotorsOnly(Strength, 0.0) && rotorsOnly(Strength, double.NaN), "a ship with rotors and no thrusters does not count as rotors alone");
        check(!rotorsOnly(Strength, rcs) && !rotorsOnly(0f, 0.0) && !rotorsOnly(-1f, 0.0), "a ship with thrusters, or with no rotors, counts as rotors alone");
    }

    // 10.2 The law: the mod's with acceleration A against the game's AIIntercept2 (the stock copy) given RCSAccelMax = A.
    private static void LawMatches()
    {
        Console.WriteLine();
        var r = new Random(1234);
        int n = 50000, same = 0, off = 0, nan = 0, braking = 0, sides = 0, limits = 0;
        double worst = 0;
        Func<double> u = () => r.NextDouble();
        for (int i = 0; i < n; i++)
        {
            var us = new ShipSitu(false);
            us.vPosx = 0.52 + u() * 1e-3; us.vPosy = -0.49 + u() * 1e-3;
            us.vVelX = (u() - 0.5) * 1e-6; us.vVelY = (u() - 0.5) * 1e-6;
            double range = Math.Pow(10, u() * 5) / AU, ang = u() * 2 * Math.PI;           // 1 m to 100 km
            double rel = u() < 0.1 ? 0.0 : Math.Pow(10, u() * 3.0 - 0.5) / AU, ang2 = u() * 2 * Math.PI;   // 0, or 0.3 to 300 m/s
            double cx = us.vPosx + range * Math.Cos(ang), cy = us.vPosy + range * Math.Sin(ang);
            double cvx = us.vVelX + rel * Math.Cos(ang2), cvy = us.vVelY + rel * Math.Sin(ang2);
            double trim = u() < 0.3 ? 0.0 : u() * 2000.0 / AU;
            ShipSitu atc = null;
            double pick = u();
            if (pick < 0.4)
            {
                atc = new ShipSitu(false);
                double fast = pick < 0.2 ? 0.0 : Math.Pow(10, u() * 3.3) / AU, ang3 = u() * 2 * Math.PI;   // up to 2 km/s off the target's
                atc.vVelX = cvx + fast * Math.Cos(ang3); atc.vVelY = cvy + fast * Math.Sin(ang3);
            }
            double maxSpeed = u() < 0.5 ? 0.0 : (20.0 + u() * 900.0) / AU;
            double timeDiff = u() < 0.7 ? 0.0 : u() * 20.0;
            double a = Math.Pow(10, u() * 5.0 - 2.0) / AU;                                  // 0.01 to 1,000 m/s2
            Vector2 game = Intercept(us, cx, cy, cvx, cvy, trim, atc, maxSpeed, a, timeDiff);
            float tx, ty, ax, ay;
            decide(us.vPosx, us.vPosy, us.vVelX, us.vVelY, cx, cy, cvx, cvy, trim, atc != null, atc != null ? atc.vVelX : 0, atc != null ? atc.vVelY : 0,
                maxSpeed, timeDiff, a, out tx, out ty, out ax, out ay);
            var ours = new Vector2((float)(tx * a), (float)(ty * a));
            if (float.IsNaN(tx + ty + ax + ay)) nan++;
            if (ours.x == game.x && ours.y == game.y) same++;
            else
            {
                double d = Math.Sqrt((ours.x - game.x) * (ours.x - game.x) + (ours.y - game.y) * (ours.y - game.y));
                double m = Math.Max(Math.Sqrt(game.x * game.x + game.y * game.y), 1e-30);
                worst = Math.Max(worst, d / m);
                if (d / m > 1e-6) off++;
            }
            // What the cases covered: emergency braking (thrust along the relative velocity), the side-step, the speed limit.
            double vrel = Math.Sqrt((cvx - us.vVelX) * (cvx - us.vVelX) + (cvy - us.vVelY) * (cvy - us.vVelY));
            if (vrel > 0 && Math.Abs(ax - (float)(cvx - us.vVelX)) < 1e-30 && Math.Abs(ay - (float)(cvy - us.vVelY)) < 1e-30) braking++;
            else if (ax == 0f && ay == 0f) limits++;
            else if (Math.Abs(Math.Atan2(ty, tx) - Math.Atan2(ay, ax)) > 0.01) sides++;
        }
        Console.WriteLine("Hand-flying law, " + n + " random states (1 m to 100 km, 0 to 300 m/s, trims, speed limits, timeDiff, 0.01 to 1,000 m/s2): "
            + same + " thrusts the game's to the bit, " + off + " further off than 1e-6 (worst " + worst.ToString("G2") + "); NaN in " + nan
            + ". Covered: " + braking + " braking, " + sides + " with a side-step, " + limits + " coasting under the speed limit.");
        check(off == 0 && nan == 0, "the hand-flying law is not the game's given the same acceleration (" + off + " off, " + nan + " NaN)");
        check(braking > 100 && sides > 100 && limits > 10, "the law comparison did not cover braking, side-steps and the speed limit");

        // The edges: no range, no relative speed, both, the trim longer than the range, tiny and huge accelerations.
        int edgeBad = 0;
        double x0 = 0.52, y0 = -0.49;
        foreach (double a in new[] { 1e-6 / AU, 1.0 / AU, 629.0 / AU, 1e6 / AU })
            foreach (double[] c in new[] { new[] { 0.0, 0, 0, 0 }, new[] { 0.0, 0, 50, 0 }, new[] { 1000.0, 0, 0, 0 }, new[] { 300.0, 0, 0, 0 }, new[] { 0.0, 0, 0, 1e-9 } })
                foreach (bool withAtc in new[] { false, true })
                {
                    float tx, ty, ax, ay;
                    decide(x0, y0, 0, 0, x0 + c[0] / AU, y0 + c[1] / AU, c[2] / AU, c[3] / AU, 300.0 / AU, withAtc, 2000.0 / AU, 0, 0, 0, a,
                        out tx, out ty, out ax, out ay);
                    float len = (float)Math.Sqrt(tx * tx + ty * ty);
                    if (float.IsNaN(tx + ty + ax + ay) || float.IsInfinity(tx + ty + ax + ay) || len > 1.000001f) edgeBad++;
                }
        Console.WriteLine("Edges (no range, no relative speed, both, trim past the target; 1e-6 to 1e6 m/s2; with and without a speed limit): "
            + (edgeBad == 0 ? "no NaN, throttle never over full." : edgeBad + " FAILED"));
        check(edgeBad == 0, "the hand-flying law gives NaN, infinity or more than full throttle at an edge (" + edgeBad + ")");
    }

    private sealed class RotorRun { public bool Arrived, Fell; public double ArriveT = double.NaN, ArriveV, MinAlt = double.MaxValue, MaxThrottle, Dv; }

    // A rotor ship flown by hand at a point held at 50 km, the AI deciding after each step (StarSystem.Update, then
    // AIShipManager), its thrust held until it next decides. Rotor thrust from the air where the ship is, at that moment.
    // Arrival as FlyToManual has it: inside the hand-off distance (3 x the two radii) and under 100 m/s relative. With no
    // thrust (the game's result), only reaching the surface ends the run.
    private static RotorRun FlyRotor(Sys sys, BodyOrbit venus, Mode mode, double ts, double fps, int every, double targetRadiusM,
                                     double[] start, bool thrust, int seed, double limitS)
    {
        var clock = new Clock(ts, fps, 71 + seed);
        Place(sys, clock.T);
        BodyOrbit rail = CloudRail(sys, "held point", 50.0, 12.0, 140.0);
        railsUpdate(rail, clock.T, true, true);
        ShipSitu ai = OnRail(rail, "Venus");
        ai.Size = (int)ShipRadiusM;
        double rx = rail.dXReal - venus.dXReal, ry = rail.dYReal - venus.dYReal, rn = Math.Sqrt(rx * rx + ry * ry);
        double ux = rx / rn, uy = ry / rn, tx = -uy, ty = ux;                          // up and along
        ai.vPosx += (start[0] * ux + start[1] * tx) / AU; ai.vPosy += (start[0] * uy + start[1] * ty) / AU;
        ai.vVelX += (start[2] * ux + start[3] * tx) / AU; ai.vVelY += (start[2] * uy + start[3] * ty) / AU;
        double trim = (ShipRadiusM + targetRadiusM) / AU, handoff = 3 * trim;
        // AIShip.CalculateMaxSpeed in the air, for a ship with rotors.
        float lim = (float)((double)Strength / ShipMass) * 100f;
        float top = (float)(500.0 * (Math.Log(lim + 1f) / Math.Log((double)lim + 1000.0)));
        double maxSpeed = Math.Max(1.002688E-09f, top * 6.684587E-12f);
        var r = new RotorRun();
        var ships = new[] { ai };
        int frame = 0;
        double radius = ShipRadiusM / MG;
        while (clock.T - Epoch < limitS)
        {
            double t0 = clock.T;
            FrameM(sys, clock, ships, venus, mode);
            double dt = clock.T - t0;
            r.Dv += Math.Sqrt(ai.vAccRCS.x * ai.vAccRCS.x + ai.vAccRCS.y * ai.vAccRCS.y) * MG * dt;
            double vx, vy;
            velocityAt(rail, clock.T, true, out vx, out vy);
            double alt = Alt(ai, venus);
            r.MinAlt = Math.Min(r.MinAlt, alt);
            if (alt < 0) { r.Fell = true; r.ArriveT = clock.T - Epoch; break; }
            double dx = rail.dXReal - ai.vPosx, dy = rail.dYReal - ai.vPosy, range = Math.Sqrt(dx * dx + dy * dy);
            double rv = Math.Sqrt((vx - ai.vVelX) * (vx - ai.vVelX) + (vy - ai.vVelY) * (vy - ai.vVelY)) * MG;
            if (thrust && range < handoff && rv < 100.0) { r.Arrived = true; r.ArriveT = clock.T - Epoch; r.ArriveV = rv; break; }
            if (!thrust || frame++ % every != 0) continue;
            double d = Dist(ai, venus) / AU;
            double a = rotorAccel(Strength, efficiency(outsideKPa(venus, d, radius)), ShipMass);
            float fx, fy, aimx, aimy;
            decide(ai.vPosx, ai.vPosy, ai.vVelX, ai.vVelY, rail.dXReal, rail.dYReal, vx, vy, trim, true, vx, vy, maxSpeed, 0.0, a,
                out fx, out fy, out aimx, out aimy);
            r.MaxThrottle = Math.Max(r.MaxThrottle, Math.Sqrt(fx * fx + fy * fy));
            ai.vAccRCS = new Vector2((float)(fx * a), (float)(fy * a));
        }
        Drop(sys, rail);
        return r;
    }

    // 10.3 Flying by hand on rotors.
    private static void RotorFlight(Sys sys, BodyOrbit venus)
    {
        Console.WriteLine();
        Console.WriteLine("Flying by hand on rotors (RotorHandFlying) to a point held 50 km up: arrive = FlyToManual's success, s and m/s; lowest");
        Console.WriteLine("altitude km; most throttle; delta-v m/s. Stock = the game's result, no thrust at all: s to the surface.");
        Console.WriteLine(string.Format("{0,-34} {1,-6} {2,-4} {3,-8} | {4,8} {5,6} {6,7} {7,5} {8,6} | {9,8}", "target, start (up, along km; m/s)", "speed", "AI", "step", "arrive", "m/s", "low km", "thr", "dv", "stock s"));
        var starts = new[]
        {
            new[] { 0.0, -12e3, 0.0, 0.0 },        // 12 km behind, at rest beside it
            new[] { 3e3, -8e3, 0.0, 0.0 },         // 3 km above, 8 km behind
            new[] { -3e3, 5e3, 0.0, -30.0 },       // 3 km below, 5 km ahead, closing at 30 m/s
            new[] { 0.0, 8e3, 20.0, 0.0 },         // 8 km ahead, climbing at 20 m/s
        };
        int failed = 0, low = 0, stockKept = 0, runs = 0;
        double worstT = 0;
        foreach (double targetR in new[] { StationRadiusM, 40.0 })
            foreach (double[] st in starts)
                foreach (double[] cfg in new[] { new[] { 1.0, 60.0, 1 }, new[] { 16.0, 30.0, 1 }, new[] { 1.0, 60.0, 8 } })
                    foreach (Mode mode in new[] { Mode.Accurate, Mode.Stock })
                    {
                        RotorRun f = FlyRotor(sys, venus, mode, cfg[0], cfg[1], (int)cfg[2], targetR, st, true, runs, 1800.0);
                        RotorRun s = FlyRotor(sys, venus, mode, cfg[0], cfg[1], (int)cfg[2], targetR, st, false, runs, 1800.0);
                        runs++;
                        if (!f.Arrived) failed++;
                        if (f.MinAlt < 40.0 || f.Fell) low++;
                        if (!s.Fell || s.ArriveT > 600.0) stockKept++;
                        if (f.Arrived) worstT = Math.Max(worstT, f.ArriveT);
                        string label = (targetR > 100 ? "station " : "point ") + (st[0] / 1000) + ", " + (st[1] / 1000) + "; " + st[2] + ", " + st[3];
                        Console.WriteLine(string.Format("{0,-34} {1,-6} {2,-4} {3,-8} | {4,8:F1} {5,6:F1} {6,7:F2} {7,5:F3} {8,6:F0} | {9,8:F0}",
                            label, cfg[0] + "x" + cfg[1], "1/" + cfg[2], Name(mode), f.Arrived ? f.ArriveT : double.NaN, f.ArriveV, f.MinAlt, f.MaxThrottle, f.Dv,
                            s.Fell ? s.ArriveT : double.NaN));
                    }
        Console.WriteLine("Rotor flight: " + runs + " runs, " + failed + " not arrived in 30 minutes (slowest " + worstT.ToString("F0") + " s), " + low
            + " below 40 km at some point; stock: " + stockKept + " runs not below the surface within 10 minutes.");
        check(failed == 0, "a rotor ship flying by hand did not arrive in " + failed + " runs");
        check(low == 0, "a rotor ship flying by hand sank below 40 km in " + low + " runs");
        check(stockKept == 0, "the stock result (no thrust) did not fall below the surface within 10 minutes in " + stockKept + " runs");
    }

    // 10.4 A ship out of play beside a cloud station, stepped as the game steps it (a free ship under gravity, through the
    //      mod's carried and accurate step), then held (ParkedShips) or not (the game).
    private static void ParkedHold(Sys sys, BodyOrbit venus)
    {
        Console.WriteLine();
        int bad = 0, notFallen = 0;
        var res = new List<string>();
        foreach (double[] cfg in new[] { new[] { 1.0, 60.0 }, new[] { 16.0, 30.0 } })
            foreach (bool hold in new[] { true, false })
            {
                var clock = new Clock(cfg[0], cfg[1], 5);
                Place(sys, clock.T);
                BodyOrbit rail = CloudRail(sys, "VNXX (cloud station)", 50.0, 12.0, 200.0);
                railsUpdate(rail, clock.T, true, true);
                var station = new ShipSitu(false);
                station.bIsBO = true;
                station.strBOPORShip = rail.strName;
                station.boReference = rail;
                station.Size = (int)StationRadiusM;
                station.TimeAdvance(0.0);
                ShipSitu ship = OnRail(rail, "Venus");                          // put away where it docked: at the station, moving with it
                ship.Size = (int)ShipRadiusM;
                ship.vPosx += 2000.0 / AU;
                var ships = new[] { ship };
                double reach = (double)(station.GetRadiusAU() + ship.GetRadiusAU() + parkGap);
                double worstPos = 0, worstVel = 0, firstBelow = double.NaN, maxSep = 0;
                long frames = 0;
                while (clock.T - Epoch < 3600.0)
                {
                    FrameM(sys, clock, ships, venus, Mode.Accurate);
                    frames++;
                    if (hold) park(ship, station, venus);
                    double vx, vy;
                    velocityAt(rail, clock.T, true, out vx, out vy);
                    double ox = rail.dXReal - venus.dXReal, oy = rail.dYReal - venus.dYReal, on = Math.Sqrt(ox * ox + oy * oy);
                    double ex = rail.dXReal + ox / on * reach, ey = rail.dYReal + oy / on * reach;
                    double dp = Math.Sqrt((ship.vPosx - ex) * (ship.vPosx - ex) + (ship.vPosy - ey) * (ship.vPosy - ey)) * AU;
                    double dv = Math.Sqrt((ship.vVelX - vx) * (ship.vVelX - vx) + (ship.vVelY - vy) * (ship.vVelY - vy)) * AU;
                    worstPos = Math.Max(worstPos, dp);
                    worstVel = Math.Max(worstVel, dv);
                    maxSep = Math.Max(maxSep, dp);
                    if (double.IsNaN(firstBelow) && Alt(ship, venus) < 0) firstBelow = clock.T - Epoch;
                }
                Drop(sys, rail);
                if (hold)
                {
                    if (!(worstPos < 0.001 && worstVel < 1e-6)) bad++;
                    res.Add(cfg[0] + "x" + cfg[1] + " held: " + frames + " frames, worst " + worstPos.ToString("G2") + " m off the spot, " + worstVel.ToString("G2") + " m/s off the station");
                }
                else
                {
                    if (double.IsNaN(firstBelow) || firstBelow > 600.0) notFallen++;
                    res.Add("stock: below the surface after " + firstBelow.ToString("F0") + " s, up to " + (maxSep / 1000).ToString("F0") + " km from the spot");
                }
            }
        Console.WriteLine("Ship out of play beside a cloud station (ParkedShips), an hour of frames: " + string.Join("; ", res) + ".");
        check(bad == 0, "a ship out of play is not held at its spot beside the station, with its velocity, every frame (" + bad + " runs)");
        check(notFallen == 0, "without the hold, a ship out of play beside a cloud station does not fall through the planet within 10 minutes (" + notFallen + " runs)");
    }
}
