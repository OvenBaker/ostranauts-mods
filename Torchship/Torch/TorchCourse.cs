using System;

namespace Torchship
{
    /// <summary>A straight run from rest to rest relative to the destination: burn, coast, burn.</summary>
    public struct StraightCourse
    {
        public bool Ok;
        public double Peak;                             // m/s reached relative to the destination
        public double AccelTime, CoastTime, BrakeTime;  // s
        public double AccelDist, CoastDist, BrakeDist;  // m
        public double He3Short;                         // kg of helium-3 the run needs beyond what is aboard; zero when the tanks cover it
    }

    /// <summary>
    /// Course planning on the drive model: thrust follows the throttle and the fitted reactor, so a ship
    /// accelerates harder as it burns off fuel, and braking from a given speed takes less time and
    /// distance than reaching it did. Works on copies; nothing here touches a live ship.
    /// </summary>
    public static class TorchCourse
    {
        private const double Forever = 1e12;

        public static TorchCommand BurnTo(double dirX, double dirY, double g, double deltaV)
        {
            TorchCommand c = new TorchCommand();
            c.Mode = TorchMode.Burn; c.DirX = dirX; c.DirY = dirY; c.RequestG = g; c.Interval = Forever; c.StopAtDeltaV = deltaV;
            return c;
        }

        /// <summary>
        /// Advance, but a burn does not stop when the tanks run dry. A plot is allowed to ask for more fuel
        /// than is aboard, as the game's own plots are: past empty the burn goes on at the ship's empty
        /// mass, on the plant at the rate it would run at there, and the shortfall is counted in overHe3 (kg),
        /// for the pilot to see and deal with.
        /// </summary>
        public static TorchResult BurnThrough(TorchState s, TorchHardware h, TorchLimits limits, TorchCommand cmd, TorchConfig cfg, ref double overHe3)
        {
            if (cmd.Mode != TorchMode.Burn) return TorchModel.Advance(s, h, limits, cmd, cfg);
            bool byDeltaV = cmd.StopAtDeltaV > 0.0;
            // The model coasts out the rest of an interval once the tanks are dry. Here the burn has to go
            // on, so it is only ever asked to burn while there is fuel, and told to stop the moment there is not.
            TorchResult r = new TorchResult();
            r.State = s;
            double usable = Math.Min(Math.Max(0.0, s.He3), Math.Max(0.0, s.D2O) / cfg.D2OPerHe3) * cfg.MassPerHe3;
            if (usable > 1e-12 * s.WetMass)
            {
                TorchCommand fuelled = cmd;
                if (!byDeltaV) fuelled.StopAtDeltaV = 1e30;
                r = TorchModel.Advance(s, h, limits, fuelled, cfg);
            }
            else r.Limit = TorchLimit.NoFuel;
            double left = byDeltaV ? cmd.StopAtDeltaV - r.DeltaV : cmd.Interval - r.Elapsed;
            if (byDeltaV ? r.Boundary == TorchBoundary.DeltaVReached || left <= cmd.StopAtDeltaV * 1e-13 : left <= cmd.Interval * 1e-13) return r;
            bool dry = r.Boundary == TorchBoundary.He3Empty || r.Boundary == TorchBoundary.D2OEmpty || r.Limit == TorchLimit.NoFuel;
            if (!dry) return r;

            double len = Math.Sqrt(cmd.DirX * cmd.DirX + cmd.DirY * cmd.DirY);
            if (!(len > 0.0)) return r;
            double ux = cmd.DirX / len, uy = cmd.DirY / len;
            TorchLimit why;
            double ceil = TorchModel.OutputCeiling(h, limits, cfg, out why), rated = TorchModel.RatedThrust(h, cfg);
            TorchState e = r.State;
            double m = e.WetMass;
            double want = Math.Max(0.0, cmd.RequestG) * cfg.G0;
            if (limits.TorchSafety) want = Math.Min(want, (h.UsePlant ? h.Plant.SafetyGees : cfg.SafetyG) * cfg.G0);
            double a = m > 0.0 ? Math.Min(want, ceil * rated / m) : 0.0;
            PlantOutput o = new PlantOutput();
            if (h.UsePlant && a > 0.0)
            {
                PlantConfig pc = h.PlantCfg ?? PlantConfig.Default;
                o = TorchPlant.Evaluate(h.Plant, TorchPlant.Allowed(h.Plant, h.Rate, m, cmd.RequestG, limits.TorchSafety, pc), pc);
                a = o.Thrust / m;
            }
            if (!(a > 0.0)) return r;
            double t = byDeltaV ? left / a : left;
            double x = a * m / rated;
            overHe3 += h.UsePlant ? o.He3 * t : TorchModel.MassRate(h, cfg) * TorchModel.Feed(x, cfg) * t / cfg.MassPerHe3;
            double dx = e.Vx * t + 0.5 * a * t * t * ux, dy = e.Vy * t + 0.5 * a * t * t * uy;
            e.X += dx; e.Y += dy; e.Vx += a * t * ux; e.Vy += a * t * uy; e.Epoch += t;
            r.State = e;
            r.Elapsed += t; r.DeltaV += a * t; r.DispX += dx; r.DispY += dy;
            r.GEnd = a / cfg.G0; r.XEnd = x;
            r.GPeak = Math.Max(r.GPeak, r.GEnd);
            if (r.GStart <= 0.0) { r.GStart = r.GEnd; r.XStart = x; }
            if (byDeltaV) r.Boundary = TorchBoundary.DeltaVReached;
            return r;
        }

        /// <summary>
        /// Helium-3 (kg) for a stretch flown on the plant at a held acceleration (m/s2), for a course the drive model did
        /// not plot. Billed as a plotted burn under that limit is: at each mass, the exhaust speed of the rate the plant
        /// would run at. The state is moved on past the stretch; fuel wanted beyond what is aboard is counted too.
        /// </summary>
        public static double HeldStretch(ref TorchState s, TorchHardware h, TorchLimits limits, double accel, double deltaV, TorchConfig cfg)
        {
            if (!(accel > 0.0) || !(deltaV > 0.0)) return 0.0;
            double over = 0.0;
            TorchResult r = BurnThrough(s, h, limits, BurnTo(1.0, 0.0, accel / cfg.G0, deltaV), cfg, ref over);
            s = r.State;
            return r.He3Used + over;
        }

        /// <summary>
        /// Speed change (m/s) the fuel aboard can deliver on a course flown under this limit (g): on the plant, burned from
        /// here to empty with every step down on the way. A few sums, no search: cheap enough to ask every frame.
        /// </summary>
        public static double DeltaVAboard(TorchState s, TorchHardware h, TorchLimits limits, double g, TorchConfig cfg)
        {
            if (!h.UsePlant) return TorchLedger.DeltaVAvailable(s.WetMass, s.He3, s.D2O, TorchLedger.ExhaustVelocity(h, cfg), cfg);
            return TorchModel.Advance(s, h, limits, BurnTo(1.0, 0.0, g, 1e30), cfg).DeltaV;
        }

        private static bool Try(TorchState start, TorchHardware h, TorchLimits limits, double g, double distance, double peak, TorchConfig cfg, ref StraightCourse p)
        {
            double over = 0.0;
            TorchResult up = BurnThrough(start, h, limits, BurnTo(1.0, 0.0, g, peak), cfg, ref over);
            if (up.Boundary != TorchBoundary.DeltaVReached) return false;
            TorchResult down = BurnThrough(up.State, h, limits, BurnTo(-1.0, 0.0, g, peak), cfg, ref over);
            if (down.Boundary != TorchBoundary.DeltaVReached) return false;
            // Distances as speeds relative to the start: the ship is at rest there, whatever its real velocity.
            double accelDist = up.DispX - start.Vx * up.Elapsed;
            double brakeDist = down.DispX - start.Vx * down.Elapsed;
            if (accelDist + brakeDist > distance) return false;
            p.Ok = true; p.Peak = peak;
            p.AccelTime = up.Elapsed; p.BrakeTime = down.Elapsed;
            p.AccelDist = accelDist; p.BrakeDist = brakeDist;
            p.CoastDist = distance - accelDist - brakeDist;
            p.CoastTime = peak > 0.0 ? p.CoastDist / peak : 0.0;
            p.He3Short = over;
            return true;
        }

        /// <summary>
        /// The fastest burn-coast-burn over a distance at this throttle that keeps to the speed limit and
        /// fits inside the distance. It does not check the tanks: He3Short says how much helium-3 the run
        /// needs beyond what is aboard.
        /// </summary>
        public static StraightCourse RestToRest(TorchState start, TorchHardware h, TorchLimits limits, double g, double distance, double speedLimit, TorchConfig cfg)
        {
            StraightCourse best = new StraightCourse();
            if (!(distance > 0.0) || !(g > 0.0) || !(speedLimit > 0.0)) return best;
            TorchState s = start; s.Vx = 0.0; s.Vy = 0.0; s.X = 0.0; s.Y = 0.0;
            if (Try(s, h, limits, g, distance, speedLimit, cfg, ref best)) return best;
            double lo = 0.0, hi = speedLimit;
            for (int i = 0; i < 60 && hi - lo > 1e-12 * hi; i++)
            {
                double mid = 0.5 * (lo + hi);
                StraightCourse p = new StraightCourse();
                if (Try(s, h, limits, g, distance, mid, cfg, ref p)) { lo = mid; best = p; }
                else hi = mid;
            }
            return best;
        }

        /// <summary>A braking approach aimed at the target: coast, a first burn held a little off the line, then a burn that matches the target's velocity.</summary>
        public struct AimedBrake
        {
            public bool Ok;
            public double Coast, FirstTime, FirstDirX, FirstDirY;
            public double Total;               // s, start to velocity matched
            public double Gap;                 // m still between ship and target once matched
            public TorchState End;
        }

        private static bool FlyAimed(TorchState s, TorchHardware h, TorchLimits limits, double g, double coast, double firstTime, double dirX, double dirY,
                                     double tvx, double tvy, TorchConfig cfg, out TorchState end, out double total)
        {
            double unused = 0.0;
            end = s; total = 0.0;
            if (coast > 0.0)
            {
                TorchCommand c = new TorchCommand();
                c.Mode = TorchMode.Coast; c.Interval = coast;
                end = TorchModel.Advance(end, h, limits, c, cfg).State;
            }
            if (firstTime > 0.0)
            {
                TorchCommand c = new TorchCommand();
                c.Mode = TorchMode.Burn; c.DirX = dirX; c.DirY = dirY; c.RequestG = g; c.Interval = firstTime;
                end = BurnThrough(end, h, limits, c, cfg, ref unused).State;
            }
            total = coast + firstTime;
            double dvx = tvx - end.Vx, dvy = tvy - end.Vy, dv = Math.Sqrt(dvx * dvx + dvy * dvy);
            if (dv > 1e-3)
            {
                TorchResult r = BurnThrough(end, h, limits, BurnTo(dvx, dvy, g, dv), cfg, ref unused);
                if (r.Boundary != TorchBoundary.DeltaVReached) return false;
                end = r.State; total += r.Elapsed;
            }
            return true;
        }

        /// <summary>
        /// Arriving fast at something that is nearly, but not quite, dead ahead. Braking straight against the
        /// motion stops the ship wherever that happens to leave it, and the gap then costs a second trip.
        /// Here the same braking is aimed: it starts later if the target is further off than the stopping
        /// distance, and its first half is held a little to one side so that the ship stops at the target.
        /// The target is taken to move in a straight line at (tvx, tvy) from (tx, ty) at the start.
        /// What cannot be closed this way (the ship cannot stop in the room it has) is left as Gap.
        /// </summary>
        public static AimedBrake Aim(TorchState s, TorchHardware h, TorchLimits limits, double g, double tx, double ty, double tvx, double tvy, TorchConfig cfg)
        {
            AimedBrake best = new AimedBrake();
            double rvx = s.Vx - tvx, rvy = s.Vy - tvy, v0 = Math.Sqrt(rvx * rvx + rvy * rvy);
            if (!(v0 > 1.0)) return best;
            double ux = rvx / v0, uy = rvy / v0;          // the way the ship is closing
            double nx = -uy, ny = ux;                      // across it
            TorchState end; double total;
            if (!FlyAimed(s, h, limits, g, 0.0, 0.0, 0.0, 0.0, tvx, tvy, cfg, out end, out total) || !(total > 0.0)) return best;
            double brake = total, accel = v0 / brake, first = 0.5 * brake;
            double coast = 0.0, side = 0.0;
            for (int i = 0; i < 12; i++)
            {
                double along = Math.Sqrt(Math.Max(0.0, 1.0 - side * side));
                double dx = -ux * along + nx * side, dy = -uy * along + ny * side;
                if (!FlyAimed(s, h, limits, g, coast, first, dx, dy, tvx, tvy, cfg, out end, out total)) break;
                double gx = tx + tvx * total - end.X, gy = ty + tvy * total - end.Y;
                double gap = Math.Sqrt(gx * gx + gy * gy);
                if (!best.Ok || gap < best.Gap)
                {
                    best.Ok = true; best.Coast = coast; best.FirstTime = first; best.FirstDirX = dx; best.FirstDirY = dy;
                    best.Total = total; best.Gap = gap; best.End = end;
                }
                if (gap < 1000.0) break;
                coast = Math.Max(0.0, coast + (gx * ux + gy * uy) / v0);
                side = Math.Max(-0.6, Math.Min(0.6, side + (gx * nx + gy * ny) / (accel * first * brake * 0.5)));
            }
            return best;
        }
    }
}
