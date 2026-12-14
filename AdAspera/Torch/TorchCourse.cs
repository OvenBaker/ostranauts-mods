using System;

namespace AdAspera.Torch
{
    /// <summary>A straight run from rest to rest relative to the destination: burn, coast, burn.</summary>
    public struct StraightCourse
    {
        public bool Ok;
        public double Peak;                             // m/s reached relative to the destination
        public double AccelTime, CoastTime, BrakeTime;  // s
        public double AccelDist, CoastDist, BrakeDist;  // m
        public bool FuelLimited;                        // the peak is what the tanks allow, not what was asked or what the distance allows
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

        private static bool Try(TorchState start, TorchHardware h, TorchLimits limits, double g, double distance, double peak, TorchConfig cfg, ref StraightCourse p, out bool fuel)
        {
            fuel = false;
            TorchResult up = TorchModel.Advance(start, h, limits, BurnTo(1.0, 0.0, g, peak), cfg);
            if (up.Boundary != TorchBoundary.DeltaVReached) { fuel = true; return false; }
            TorchState mid = up.State;
            TorchResult down = TorchModel.Advance(mid, h, limits, BurnTo(-1.0, 0.0, g, peak), cfg);
            if (down.Boundary != TorchBoundary.DeltaVReached) { fuel = true; return false; }
            // Distances as speeds relative to the start: the ship is at rest there, whatever its real velocity.
            double accelDist = up.DispX - start.Vx * up.Elapsed;
            double brakeDist = down.DispX - start.Vx * down.Elapsed;
            if (accelDist + brakeDist > distance) return false;
            p.Ok = true; p.Peak = peak;
            p.AccelTime = up.Elapsed; p.BrakeTime = down.Elapsed;
            p.AccelDist = accelDist; p.BrakeDist = brakeDist;
            p.CoastDist = distance - accelDist - brakeDist;
            p.CoastTime = peak > 0.0 ? p.CoastDist / peak : 0.0;
            return true;
        }

        /// <summary>
        /// The fastest burn-coast-burn over a distance at this throttle that keeps to the speed limit, fits
        /// inside the distance, and leaves enough fuel to stop.
        /// </summary>
        public static StraightCourse RestToRest(TorchState start, TorchHardware h, TorchLimits limits, double g, double distance, double speedLimit, TorchConfig cfg)
        {
            StraightCourse best = new StraightCourse();
            if (!(distance > 0.0) || !(g > 0.0) || !(speedLimit > 0.0)) return best;
            TorchState s = start; s.Vx = 0.0; s.Vy = 0.0; s.X = 0.0; s.Y = 0.0;
            bool fuel;
            if (Try(s, h, limits, g, distance, speedLimit, cfg, ref best, out fuel)) return best;
            double lo = 0.0, hi = speedLimit;
            bool fuelStopped = fuel;
            for (int i = 0; i < 48 && hi - lo > 1e-9 * hi; i++)
            {
                double mid = 0.5 * (lo + hi);
                StraightCourse p = new StraightCourse();
                if (Try(s, h, limits, g, distance, mid, cfg, ref p, out fuel)) { lo = mid; best = p; }
                else { hi = mid; fuelStopped = fuel; }
            }
            best.FuelLimited = best.Ok && fuelStopped;
            return best;
        }
    }
}
