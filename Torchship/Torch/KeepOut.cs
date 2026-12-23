using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>Where a body is at a time: metres in the plot's frame, seconds of game epoch.</summary>
    public delegate void BodyTrack(double t, out double x, out double y);

    /// <summary>
    /// Something a course must keep clear of: a body and the distance from its centre that a plotted course
    /// stays outside. Distances in metres.
    /// </summary>
    /// <summary>A station's no-wake zone as seen from the planet's centre: where the torch is locked off.</summary>
    public sealed class Zone
    {
        public double T, Bearing, W;      // the station's bearing from the centre at time T, and its turn (radians a second)
        public double R, Radius;          // m: the station's distance from the centre, and the zone's radius
        public bool Off;                  // the course starts inside it: no wall to that course

        /// <summary>How far from the planet's centre the far side of the zone is along this bearing at time t; 0 where the zone does not lie.</summary>
        public double Top(double bearing, double t)
        {
            double a = bearing - Bearing - W * (t - T), side = R * Math.Sin(a), c = Math.Cos(a);
            if (Off || !(c > 0.0) || Math.Abs(side) >= Radius) return 0.0;
            return R * c + Math.Sqrt(Radius * Radius - side * side);
        }
    }

    public sealed class Obstacle
    {
        public string Name;
        public double Solid;              // the body's own radius
        public double KeepOut;            // as set: the solid radius or the top of the air, whichever is higher, plus the margin; for the Sun the set distance
        public double Limit;              // for the plot in hand: KeepOut, lowered where the origin or destination lies inside it
        public BodyTrack Where;
        public double Step = double.PositiveInfinity;   // longest stretch of time over which the body's path between two looks is trusted to bend no more than the look in the middle shows
        public Obstacle Parent;           // for a moon: the body it circles, looked at first
        public double Reach;              // farthest the body goes from its parent, plus its KeepOut; 0 = not used

        // The air: its top as a distance from the centre (0 for none), and its density (kg/m3) at a distance from the centre (m), by the game's own tables.
        public double AirTop;
        public Func<double, double> Air;

        // Where the origin or the destination lies inside KeepOut: the lowered limit, and the bearing from the body's centre to the point
        // (a unit vector) inside whose cone it applies. Outside both cones the course keeps to KeepOut. With neither set, Limit applies everywhere.
        public bool OriginIn, DestIn;
        public double OriginLimit, DestLimit;
        public double OriginNx, OriginNy, DestNx, DestNy;

        // For a course to an entry point: the no-wake zones round the body, which it may not cross, for it brakes on the torch all the way in. Null for none.
        public List<Zone> Zones;

        /// <summary>The limit at a point this far (rx, ry) from the body's centre at time t: raised over a no-wake zone to the zone's far side.</summary>
        public double LimitAt(double rx, double ry, double t)
        {
            double k = LimitAt(rx, ry);
            if (Zones == null) return k;
            double b = Math.Atan2(ry, rx);
            foreach (Zone z in Zones) k = Math.Max(k, z.Top(b, t));
            return k;
        }

        /// <summary>The limit at a point this far (rx, ry) from the body's centre.</summary>
        public double LimitAt(double rx, double ry)
        {
            if (!OriginIn && !DestIn) return Limit;
            double d = Math.Sqrt(rx * rx + ry * ry), k = KeepOut;
            if (!(d > 0.0)) return k;
            if (OriginIn && (rx * OriginNx + ry * OriginNy) >= KeepOutCheck.Cone * d) k = Math.Min(k, OriginLimit);
            if (DestIn && (rx * DestNx + ry * DestNy) >= KeepOutCheck.Cone * d) k = Math.Min(k, DestLimit);
            return k;
        }

        /// <summary>The highest limit anywhere round the body: what the coarse look prunes with.</summary>
        public double Outer
        {
            get
            {
                double k = OriginIn || DestIn ? Math.Max(KeepOut, Limit) : Limit;
                if (Zones != null) foreach (Zone z in Zones) if (!z.Off) k = Math.Max(k, z.R + z.Radius);
                return k;
            }
        }
    }

    /// <summary>The ship as the air sees it: what the as-flown check needs to work out drag by the game's own law.</summary>
    public sealed class Craft
    {
        public double DragPerMass;        // m2/kg: the game's drag coefficient over the ship's mass; drag = 0.5 rho v^2 * this
        public double SafeAccel;          // m/s2: the most the crew may feel, thrust and drag together
    }

    internal static class KeepOutCheck
    {
        /// <summary>Half-angle of the cone round an origin or destination inside a keep-out where its lowered limit applies: 60 degrees.</summary>
        internal const double Cone = 0.5;
    }

    /// <summary>One point of a plotted course: the ship goes in a straight line from each to the next, as the game flies a plot.</summary>
    public struct RailPoint
    {
        public double T, X, Y;
        public double Vx, Vy;             // the velocity the plot gives the ship there
        public RailPoint(double t, double x, double y) { T = t; X = x; Y = y; Vx = 0.0; Vy = 0.0; }
        public RailPoint(double t, double x, double y, double vx, double vy) { T = t; X = x; Y = y; Vx = vx; Vy = vy; }
    }

    /// <summary>The nearest a course comes to a body, or where it first goes inside a body's limit.</summary>
    public struct Approach
    {
        public bool Found;
        public bool Incomplete;           // the check ran out of looks before it was done: what it says is not to be trusted
        public int Body;
        public double T, Distance;
        public double X, Y, Bx, By;       // the ship and the body's centre at that moment
        public int Segment;
        public bool InAir;                // found by the air rule: thrust and drag together over the safe figure
        public double FeltG;              // for the air rule: thrust and drag together, in g
        public double Speed;              // for the air rule: m/s relative to the body
    }

    /// <summary>
    /// Checks a plotted course against bodies that move while it is flown. Each straight piece of the course
    /// is looked at with each body where both are at the same moment; a piece is cut in half wherever the
    /// body could come near enough, so only the close stretches are looked at finely.
    /// </summary>
    public static class KeepOut
    {
        /// <summary>Looks at a body's position taken by the last check, for the tests.</summary>
        public static long Looks;
        private const long Budget = 2000000;
        private static long _spent;

        /// <summary>
        /// The limit used for a plot. A body's keep-out applies to passing it, not to going there or leaving it:
        /// where the origin or the destination lies inside the keep-out, the limit is lowered, for the whole plot,
        /// to that share (0.98) of the point's distance from the body's centre, so a course can arrive or leave
        /// without going any lower than the point itself. Never below the body's solid radius.
        /// </summary>
        public static double Lowered(double keepOut, double solid, double originDistance, double destinationDistance, double share)
        {
            double k = keepOut;
            if (originDistance < keepOut) k = Math.Min(k, share * originDistance);
            if (destinationDistance < keepOut) k = Math.Min(k, share * destinationDistance);
            return Math.Max(k, solid);
        }

        /// <summary>
        /// The limit for passing near an origin or destination at this distance from a body's centre that lies inside its keep-out.
        /// As Lowered, and never below the top of the air plus half the point's height over it when the point is above the air, so a
        /// course to an entry point stays out of the air. A point inside the air gets share of its distance (the as-flown air rule then
        /// limits the speed there).
        /// </summary>
        public static double LoweredFor(double keepOut, double solid, double airTop, double distance, double share)
        {
            if (!(distance < keepOut)) return keepOut;
            double k = share * distance;
            if (airTop > 0.0 && distance > airTop) k = Math.Max(k, airTop + 0.5 * (distance - airTop));
            return Math.Min(keepOut, Math.Max(k, solid));
        }

        /// <summary>
        /// Sets a body's limits for a plot from (ox, oy) at t0 to (dx, dy) at t1: KeepOut everywhere, lowered only inside a 60 degree cone
        /// round the bearing of an origin or destination that lies inside it, so a course may come down to (or climb from) the point but
        /// may not pass round the body low. Limit is set to the lowest of them, for reports.
        /// </summary>
        public static void Exempt(Obstacle o, double ox, double oy, double t0, double dx, double dy, double t1, double share)
        {
            double ax, ay, bx, by;
            o.Where(t0, out ax, out ay);
            o.Where(t1, out bx, out by);
            double orx = ox - ax, ory = oy - ay, drx = dx - bx, dry = dy - by;
            double od = Math.Sqrt(orx * orx + ory * ory), dd = Math.Sqrt(drx * drx + dry * dry);
            o.OriginIn = od < o.KeepOut && od > 0.0;
            o.DestIn = dd < o.KeepOut && dd > 0.0;
            o.Limit = o.KeepOut;
            if (o.Zones != null)
                foreach (Zone z in o.Zones)
                {
                    double a = z.Bearing + z.W * (t0 - z.T), zx = orx - z.R * Math.Cos(a), zy = ory - z.R * Math.Sin(a);
                    z.Off = zx * zx + zy * zy < z.Radius * z.Radius;
                }
            if (o.OriginIn) { o.OriginLimit = LoweredFor(o.KeepOut, o.Solid, o.AirTop, od, share); o.OriginNx = orx / od; o.OriginNy = ory / od; o.Limit = Math.Min(o.Limit, o.OriginLimit); }
            if (o.DestIn) { o.DestLimit = LoweredFor(o.KeepOut, o.Solid, o.AirTop, dd, share); o.DestNx = drx / dd; o.DestNy = dry / dd; o.Limit = Math.Min(o.Limit, o.DestLimit); }
        }

        /// <summary>The first place along the course where it goes inside a body's limit, earliest first.</summary>
        public static Approach First(IList<RailPoint> rails, IList<Obstacle> bodies)
        {
            return First(rails, bodies, null);
        }

        /// <summary>
        /// The first place along the course, flown as the game flies it (straight from point to point, velocity running evenly between
        /// them), where it goes inside a body's limit at that point, or where, inside a body's air, the thrust of that stretch and the
        /// drag by the game's law (on speed relative to the body) come to more than the craft's safe figure. Earliest first.
        /// </summary>
        public static Approach First(IList<RailPoint> rails, IList<Obstacle> bodies, Craft craft)
        {
            Approach none = new Approach();
            _spent = 0;
            if (rails == null || bodies == null || rails.Count < 2) return none;
            for (int i = 0; i + 1 < rails.Count; i++)
            {
                Approach best = new Approach();
                for (int b = 0; b < bodies.Count; b++)
                {
                    Obstacle o = bodies[b];
                    if (o == null || o.Where == null || !(o.Outer > 0.0 || o.AirTop > 0.0)) continue;
                    if (o.Parent != null && o.Reach > 0.0 && o.Parent.Where != null)
                    {
                        Approach near = new Approach();
                        if (!Near(rails[i], rails[i + 1], o.Parent, o.Reach, ref near)) { if (near.Incomplete) return Unsure(); continue; }
                    }
                    Approach hit = new Approach();
                    if (Inside(rails[i], rails[i + 1], o, craft, ref hit))
                    {
                        hit.Body = b; hit.Segment = i;
                        if (!best.Found || hit.T < best.T) best = hit;
                    }
                    else if (hit.Incomplete) return Unsure();
                }
                if (best.Found) return best;
            }
            return none;
        }

        private static Approach Unsure() { Approach a = new Approach(); a.Incomplete = true; return a; }

        /// <summary>The nearest the whole course comes to this body, and when.</summary>
        public static Approach Closest(IList<RailPoint> rails, Obstacle o)
        {
            Approach best = new Approach();
            best.Distance = double.PositiveInfinity;
            _spent = 0;
            if (rails == null || o == null || o.Where == null) return best;
            for (int i = 0; i + 1 < rails.Count; i++)
            {
                RailPoint a = rails[i], b = rails[i + 1];
                double ax, ay, bx, by;
                Look(o, a.T, out ax, out ay); Look(o, b.T, out bx, out by);
                Nearest(a.T, a.X, a.Y, ax, ay, b.T, b.X, b.Y, bx, by, o, 0, i, ref best);
                if (_spent > Budget) { best.Incomplete = true; break; }
            }
            best.Found = !double.IsInfinity(best.Distance);
            return best;
        }

        private static void Look(Obstacle o, double t, out double x, out double y)
        {
            _spent++; Looks++;
            o.Where(t, out x, out y);
        }

        /// <summary>Nearest point of the two moving in straight lines between the ends: fraction of the way, and the distance there.</summary>
        private static double Linear(double sax, double say, double bax, double bay, double sbx, double sby, double bbx, double bby, out double tau)
        {
            double rx = sax - bax, ry = say - bay;
            double dx = (sbx - bbx) - rx, dy = (sby - bby) - ry;
            double dd = dx * dx + dy * dy;
            tau = dd > 0.0 ? Math.Max(0.0, Math.Min(1.0, -(rx * dx + ry * dy) / dd)) : 0.0;
            double px = rx + tau * dx, py = ry + tau * dy;
            return Math.Sqrt(px * px + py * py);
        }

        /// <summary>Whether the piece comes within k of the body at all (a plain distance, no air): for a moon's parent.</summary>
        private static bool Near(RailPoint a, RailPoint b, Obstacle o, double k, ref Approach hit)
        {
            double ax, ay, bx, by;
            Look(o, a.T, out ax, out ay); Look(o, b.T, out bx, out by);
            return Probe(a, b, a.T, a.X, a.Y, ax, ay, b.T, b.X, b.Y, bx, by, o, k, null, false, 0, ref hit);
        }

        private static bool Inside(RailPoint a, RailPoint b, Obstacle o, Craft craft, ref Approach hit)
        {
            double ax, ay, bx, by;
            Look(o, a.T, out ax, out ay); Look(o, b.T, out bx, out by);
            double k = craft != null && o.Air != null ? Math.Max(o.Outer, o.AirTop) : o.Outer;
            return Probe(a, b, a.T, a.X, a.Y, ax, ay, b.T, b.X, b.Y, bx, by, o, k, craft, true, 0, ref hit);
        }

        private static bool Probe(RailPoint ra, RailPoint rb, double ta, double sax, double say, double bax, double bay,
                                  double tb, double sbx, double sby, double bbx, double bby,
                                  Obstacle o, double k, Craft craft, bool full, int depth, ref Approach hit)
        {
            if (_spent > Budget) { hit.Incomplete = true; return false; }
            double tm = 0.5 * (ta + tb);
            double bmx, bmy;
            Look(o, tm, out bmx, out bmy);
            double devx = bmx - 0.5 * (bax + bbx), devy = bmy - 0.5 * (bay + bby);
            double dev = Math.Sqrt(devx * devx + devy * devy);
            double tau;
            double m = Linear(sax, say, bax, bay, sbx, sby, bbx, bby, out tau);
            bool trusted = tb - ta <= o.Step;
            if (trusted && m - 2.0 * dev > k) return false;
            bool fine = tb - ta < 0.5 || dev < Math.Max(1.0, 1e-5 * k) || depth > 60;
            if (trusted && fine)
            {
                if (!(m < k)) return false;
                if (!full)
                {
                    Fill(ref hit, ta + tau * (tb - ta), m, sax + tau * (sbx - sax), say + tau * (sby - say), bax + tau * (bbx - bax), bay + tau * (bby - bay));
                    return true;
                }
                return Sample(ra, rb, ta, sax, say, bax, bay, tb, sbx, sby, bbx, bby, tau, o, craft, ref hit);
            }
            double smx = 0.5 * (sax + sbx), smy = 0.5 * (say + sby);
            if (Probe(ra, rb, ta, sax, say, bax, bay, tm, smx, smy, bmx, bmy, o, k, craft, full, depth + 1, ref hit)) return true;
            if (hit.Incomplete) return false;
            return Probe(ra, rb, tm, smx, smy, bmx, bmy, tb, sbx, sby, bbx, bby, o, k, craft, full, depth + 1, ref hit);
        }

        /// <summary>
        /// A short piece, over which the body moves in a straight line, that comes within the body's outer limit: looked at point by point,
        /// close enough together (1/200 of the keep-out of movement relative to the body, and the nearest point itself) that no dip between
        /// looks matters, against the limit where each point lies and, in the air, the drag there.
        /// </summary>
        private static bool Sample(RailPoint ra, RailPoint rb, double ta, double sax, double say, double bax, double bay,
                                   double tb, double sbx, double sby, double bbx, double bby, double tauNear, Obstacle o, Craft craft, ref Approach hit)
        {
            double rx0 = sax - bax, ry0 = say - bay, rx1 = sbx - bbx, ry1 = sby - bby;
            double moved = Math.Sqrt((rx1 - rx0) * (rx1 - rx0) + (ry1 - ry0) * (ry1 - ry0));
            double step = Math.Max(1.0, 0.005 * Math.Max(o.KeepOut, o.Limit));
            int n = (int)Math.Min(20000.0, Math.Max(8.0, Math.Ceiling(moved / step)));
            double span = rb.T - ra.T;
            double thrust = span > 0.0 ? Math.Sqrt((rb.Vx - ra.Vx) * (rb.Vx - ra.Vx) + (rb.Vy - ra.Vy) * (rb.Vy - ra.Vy)) / span : 0.0;
            double piece = tb - ta;
            double bvx = piece > 0.0 ? (bbx - bax) / piece : 0.0, bvy = piece > 0.0 ? (bby - bay) / piece : 0.0;
            double worst = 0.0;
            bool found = false;
            for (int j = 0; j <= n + 1; j++)
            {
                double f = j <= n ? (double)j / n : tauNear;
                double rx = rx0 + f * (rx1 - rx0), ry = ry0 + f * (ry1 - ry0);
                double d = Math.Sqrt(rx * rx + ry * ry);
                double t = ta + f * piece;
                double lim = o.LimitAt(rx, ry, t);
                double badness = lim > 0.0 ? (lim - d) / lim : 0.0;
                double felt = 0.0, speed = 0.0;
                if (craft != null && o.Air != null && o.AirTop > 0.0 && d <= o.AirTop)
                {
                    double g = span > 0.0 ? Math.Max(0.0, Math.Min(1.0, (t - ra.T) / span)) : 0.0;
                    double vx = ra.Vx + g * (rb.Vx - ra.Vx) - bvx, vy = ra.Vy + g * (rb.Vy - ra.Vy) - bvy;
                    speed = Math.Sqrt(vx * vx + vy * vy);
                    double drag = Math.Min(2000.0, 0.5 * Math.Max(0.0, o.Air(d)) * speed * speed * craft.DragPerMass);
                    felt = thrust + drag;
                    if (craft.SafeAccel > 0.0) badness = Math.Max(badness, (felt - craft.SafeAccel) / craft.SafeAccel);
                }
                if (badness > 0.0 && (!found || badness > worst))
                {
                    found = true; worst = badness;
                    Fill(ref hit, t, d, sax + f * (sbx - sax), say + f * (sby - say), bax + f * (bbx - bax), bay + f * (bby - bay));
                    hit.InAir = felt > 0.0 && craft != null && felt > craft.SafeAccel; hit.FeltG = felt / 9.80665; hit.Speed = speed;
                }
            }
            if (found) return true;
            return false;
        }

        private static void Nearest(double ta, double sax, double say, double bax, double bay,
                                    double tb, double sbx, double sby, double bbx, double bby,
                                    Obstacle o, int depth, int segment, ref Approach best)
        {
            if (_spent > Budget) return;
            double tm = 0.5 * (ta + tb);
            double bmx, bmy;
            Look(o, tm, out bmx, out bmy);
            double devx = bmx - 0.5 * (bax + bbx), devy = bmy - 0.5 * (bay + bby);
            double dev = Math.Sqrt(devx * devx + devy * devy);
            double tau;
            double m = Linear(sax, say, bax, bay, sbx, sby, bbx, bby, out tau);
            bool trusted = tb - ta <= o.Step;
            if (trusted && m - 2.0 * dev >= best.Distance) return;
            bool fine = tb - ta < 0.5 || dev < Math.Max(1.0, 1e-6 * m) || depth > 60;
            if (trusted && fine)
            {
                if (m < best.Distance)
                {
                    Fill(ref best, ta + tau * (tb - ta), m, sax + tau * (sbx - sax), say + tau * (sby - say), bax + tau * (bbx - bax), bay + tau * (bby - bay));
                    best.Segment = segment;
                }
                return;
            }
            double smx = 0.5 * (sax + sbx), smy = 0.5 * (say + sby);
            Nearest(ta, sax, say, bax, bay, tm, smx, smy, bmx, bmy, o, depth + 1, segment, ref best);
            Nearest(tm, smx, smy, bmx, bmy, tb, sbx, sby, bbx, bby, o, depth + 1, segment, ref best);
        }

        private static void Fill(ref Approach a, double t, double d, double x, double y, double bx, double by)
        {
            a.Found = true; a.T = t; a.Distance = d; a.X = x; a.Y = y; a.Bx = bx; a.By = by;
        }

        /// <summary>Length of a course measured in a frame moving at (vx, vy): the path as seen from a destination moving that way.</summary>
        public static double Length(IList<RailPoint> rails, double vx, double vy)
        {
            double sum = 0.0;
            for (int i = 0; i + 1 < rails.Count; i++)
            {
                double dt = rails[i + 1].T - rails[i].T;
                double dx = rails[i + 1].X - rails[i].X - vx * dt, dy = rails[i + 1].Y - rails[i].Y - vy * dt;
                sum += Math.Sqrt(dx * dx + dy * dy);
            }
            return sum;
        }
    }
}
