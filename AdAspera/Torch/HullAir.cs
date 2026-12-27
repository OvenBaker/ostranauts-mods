using System;

namespace AdAspera
{
    /// <summary>
    /// How air pushes on a hull that need not point where it is going (RealLift). Pure arithmetic in metres, seconds and
    /// kilograms: nothing here touches the game, so the tests can fly it.
    ///
    /// The game's own rule keeps its two ends: nose first the drag area is Front, side on it is Side. Between them the game goes
    /// in a straight line with the sine of the angle, so 14 degrees off costs a well-winged ship ten times the drag, and its
    /// lift is greatest with the nose dead level, pulls straight up whichever way the ship lies, and falls with the square of
    /// the mass. Here the air resists being crossed by the hull more than being run along it:
    ///
    ///   force = -1/2 rho v (Front u + K w n),   K = Wing (1 - t) + (Side - Front) t,   t = |w| / v
    ///
    /// u is the velocity through the air, v its size, n the direction across the hull and w = u.n the speed across it. The part
    /// along u is drag, Front + K t^2; the part at right angles to it is lift, K t cos a, towards the side the nose leans.
    /// Nose first there is no lift. The first part of K is the aerodynamic walls', the second the bare hull's. Wing is held to
    /// twice (Side - Front), which keeps the whole force at any angle within the game's own side-on drag.
    /// </summary>
    internal static class HullAir
    {
        internal const double WingPerPoint = 0.005;     // m2 for each point of the game's StatAeroLift (100 for a square of aerodynamic wall)
        internal const double Most = 2000.0;            // m/s2: the game's own ceiling on drag
        private const double Share = 0.2, Fine = 0.1;   // a step within the step: at most this share of the speed gone to the air, and this many seconds
        private const double Far = 200.0;               // m: how far she goes before the air is looked up again
        private const int MostSteps = 4000;             // about a millisecond, and only in a skip of a quarter of an hour or more

        internal struct Hull
        {
            public double Front, Side, Wing;            // m2
            public double Rot;                          // radians, the game's: 0 is nose up the map, plus is anticlockwise
        }

        /// <summary>The game's own areas (Ship.CalculateLiftDrag) for a ship this many tiles long and wide with these points of lift.</summary>
        internal static Hull Of(int cols, int rows, double points, double rot)
        {
            Hull h = new Hull();
            double size = (cols + rows) * 0.32 / 2.0;
            h.Side = size * (3.0 + 12.0 * Math.Max(0.0, Math.Min(1.0, (size - 3.0) / 50.0)));
            h.Front = h.Side / Math.Max(1.0, points / 100.0);
            h.Wing = Math.Max(0.0, Math.Min(WingPerPoint * points, 2.0 * (h.Side - h.Front)));
            h.Rot = rot;
            return h;
        }

        /// <summary>The air's force on one hull, N, for a velocity through the air of (ux, uy) m/s. slip: the most it takes off the speed, as a drag area.</summary>
        internal static void Force(Hull h, double turn, double rho, double ux, double uy, out double fx, out double fy, out double slip)
        {
            fx = fy = slip = 0.0;
            double v = Math.Sqrt(ux * ux + uy * uy);
            if (!(v > 0.0) || !(rho > 0.0)) return;
            double nx = Math.Cos(h.Rot + turn), ny = Math.Sin(h.Rot + turn);
            double w = ux * nx + uy * ny, t = Math.Min(1.0, Math.Abs(w) / v);
            double k = h.Wing * (1.0 - t) + (h.Side - h.Front) * t, q = -0.5 * rho * v;
            fx = q * (h.Front * ux + k * w * nx);
            fy = q * (h.Front * uy + k * w * ny);
            slip = h.Front + k;
        }

        /// <summary>
        /// What the air does to these hulls, joined and flying as one, over a step of dt seconds: the mean acceleration, m/s2, as
        /// drag and lift. (ux, uy): velocity through the air at the start; (ax, ay): everything else that pushes, held through the
        /// step; spin: radians a second. The game then moves the ship by a constant acceleration, and with the mean it ends the
        /// step at the speed this worked out. Air at full step length would throw a light, fast ship about: at 300 m/s an Air
        /// Racer's sinking is stopped in a seventh of a second, and a step at 16x is half of one. dt of 0: the push at this moment.
        /// thin: for a long step, the air's density once she is (x, y) metres from where she began, against the body; null, rho throughout.
        /// </summary>
        internal static void Mean(Hull[] hulls, int count, double mass, double rho, double ux, double uy, double ax, double ay, double spin, double dt,
                                  out double dragX, out double dragY, out double liftX, out double liftY, Func<double, double, double> thin = null)
        {
            dragX = dragY = liftX = liftY = 0.0;
            if (!(mass > 0.0) || !(rho > 0.0)) return;
            double left = Math.Max(0.0, dt), gone = 0.0, px = 0.0, py = 0.0, ox = 0.0, oy = 0.0, fine = Math.Max(Fine, 2.0 * left / MostSteps);
            for (int i = 0; ; i++)
            {
                if (thin != null && (px - ox) * (px - ox) + (py - oy) * (py - oy) > Far * Far) { rho = thin(px, py); ox = px; oy = py; }
                double fx = 0.0, fy = 0.0, slip = 0.0;
                for (int j = 0; j < count; j++)
                {
                    double x, y, s;
                    Force(hulls[j], spin * gone, rho, ux, uy, out x, out y, out s);
                    fx += x; fy += y; slip += s;
                }
                fx /= mass; fy /= mass;
                double size = Math.Sqrt(fx * fx + fy * fy);
                if (size > Most) { fx *= Most / size; fy *= Most / size; }
                double v2 = ux * ux + uy * uy, along = v2 > 0.0 ? (fx * ux + fy * uy) / v2 : 0.0;
                double dx = along * ux, dy = along * uy;
                if (!(dt > 0.0)) { dragX = dx; dragY = dy; liftX = fx - dx; liftY = fy - dy; return; }
                double rate = 0.5 * rho * Math.Sqrt(v2) * slip / mass, h = Math.Min(left, fine);
                if (rate * h > Share) h = Share / rate;
                // A skip of hours in thick air: by now she falls or flies steadily, the air holding up whatever pushes her.
                if (i >= MostSteps) { h = left; if (rate * left > 1.0) { dx = fx = -ax; dy = fy = -ay; } }
                dragX += dx * h; dragY += dy * h; liftX += (fx - dx) * h; liftY += (fy - dy) * h;
                px += (ux + 0.5 * (fx + ax) * h) * h; py += (uy + 0.5 * (fy + ay) * h) * h;
                ux += (fx + ax) * h; uy += (fy + ay) * h;
                gone += h; left -= h;
                if (!(left > 1e-9 * dt)) break;
            }
            dragX /= dt; dragY /= dt; liftX /= dt; liftY /= dt;
        }
    }
}
