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
    public sealed class Obstacle
    {
        public string Name;
        public double Solid;              // the body's own radius
        public double KeepOut;            // as set: the solid radius or the top of the air, whichever is higher, plus the margin; for the Sun the set distance
        public double Limit;              // for the plot in hand: KeepOut, lowered where the origin or destination lies inside it
        public BodyTrack Where;
        public double Step = double.PositiveInfinity;   // longest stretch of time over which the body's path between two looks is trusted to bend no more than the look in the middle shows
        public Obstacle Parent;           // for a moon: the body it circles, looked at first
        public double Reach;              // farthest the body goes from its parent, plus its Limit; 0 = not used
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

        /// <summary>The first place along the course where it goes inside a body's limit, earliest first.</summary>
        public static Approach First(IList<RailPoint> rails, IList<Obstacle> bodies)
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
                    if (o == null || o.Where == null || !(o.Limit > 0.0)) continue;
                    if (o.Parent != null && o.Reach > 0.0 && o.Parent.Where != null)
                    {
                        Approach near = new Approach();
                        if (!Inside(rails[i], rails[i + 1], o.Parent, o.Reach, ref near)) { if (near.Incomplete) return Unsure(); continue; }
                    }
                    Approach hit = new Approach();
                    if (Inside(rails[i], rails[i + 1], o, o.Limit, ref hit))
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

        private static bool Inside(RailPoint a, RailPoint b, Obstacle o, double k, ref Approach hit)
        {
            double ax, ay, bx, by;
            Look(o, a.T, out ax, out ay); Look(o, b.T, out bx, out by);
            return Probe(a.T, a.X, a.Y, ax, ay, b.T, b.X, b.Y, bx, by, o, k, 0, ref hit);
        }

        private static bool Probe(double ta, double sax, double say, double bax, double bay,
                                  double tb, double sbx, double sby, double bbx, double bby,
                                  Obstacle o, double k, int depth, ref Approach hit)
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
                Fill(ref hit, ta + tau * (tb - ta), m, sax + tau * (sbx - sax), say + tau * (sby - say), bax + tau * (bbx - bax), bay + tau * (bby - bay));
                return true;
            }
            double smx = 0.5 * (sax + sbx), smy = 0.5 * (say + sby);
            if (Probe(ta, sax, say, bax, bay, tm, smx, smy, bmx, bmy, o, k, depth + 1, ref hit)) return true;
            if (hit.Incomplete) return false;
            return Probe(tm, smx, smy, bmx, bmy, tb, sbx, sby, bbx, bby, o, k, depth + 1, ref hit);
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
