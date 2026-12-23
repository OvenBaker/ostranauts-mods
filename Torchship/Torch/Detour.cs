using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>One piece of a plotted course: a burn held in one direction, or a coast, and how finely the plot cuts it into waypoints.</summary>
    public struct CourseStep
    {
        public bool Burn;
        public double DirX, DirY, Seconds;
        public int Slices, EaseIn, EaseOut;

        public static CourseStep Burning(double dirX, double dirY, double seconds, int slices, int easeIn, int easeOut)
        {
            CourseStep s = new CourseStep();
            s.Burn = true; s.DirX = dirX; s.DirY = dirY; s.Seconds = seconds; s.Slices = slices; s.EaseIn = easeIn; s.EaseOut = easeOut;
            return s;
        }

        public static CourseStep Coasting(double seconds, int slices)
        {
            CourseStep s = new CourseStep();
            s.Seconds = seconds; s.Slices = slices;
            return s;
        }
    }

    /// <summary>How the course plot lays waypoints along burns and coasts. The game flies straight from one waypoint to the next.</summary>
    public static class Rails
    {
        /// <summary>A burn is cut into equal slices, with the first or last slice cut finer (and its first or last finer again) where it starts from, or ends at, something the ship has to meet precisely.</summary>
        public static void Cut(List<double> spans, double seconds, int slices, int easeIn, int easeOut)
        {
            double each = seconds / slices;
            for (int i = 0; i < slices; i++)
            {
                if (i == 0 && easeIn > 0) Cut(spans, each, slices, easeIn - 1, 0);
                else if (i == slices - 1 && easeOut > 0) Cut(spans, each, slices, 0, easeOut - 1);
                else spans.Add(each);
            }
        }

        /// <summary>
        /// Flies the steps on the drive model exactly as the course plot lays its waypoints, and gives the waypoints.
        /// Each burn slice is charged to the tanks as it goes (overHe3 counts what is asked beyond them) and noted in peak.
        /// </summary>
        public static TorchState Fly(TorchState s, TorchHardware h, TorchLimits limits, TorchConfig cfg, double g, IList<CourseStep> steps,
                                     List<RailPoint> rails, ref double overHe3, CoursePeak peak)
        {
            if (rails != null) rails.Add(new RailPoint(s.Epoch, s.X, s.Y, s.Vx, s.Vy));
            List<double> spans = new List<double>();
            for (int k = 0; k < steps.Count; k++)
            {
                CourseStep step = steps[k];
                if (step.Burn)
                {
                    if (!(step.Seconds > 0.0)) continue;
                    spans.Clear();
                    Cut(spans, step.Seconds, step.Slices, step.EaseIn, step.EaseOut);
                    for (int i = 0; i < spans.Count; i++)
                    {
                        TorchCommand c = new TorchCommand();
                        c.Mode = TorchMode.Burn; c.DirX = step.DirX; c.DirY = step.DirY; c.RequestG = g; c.Interval = spans[i];
                        TorchState before = s;
                        TorchResult r = TorchCourse.BurnThrough(before, h, limits, c, cfg, ref overHe3);
                        s = r.State;
                        s.Epoch = before.Epoch + spans[i];
                        if (peak != null) peak.Note(s.Epoch, r.GPeak);
                        if (rails != null) rails.Add(new RailPoint(s.Epoch, s.X, s.Y, s.Vx, s.Vy));
                    }
                }
                else
                {
                    for (int i = 0; i < step.Slices; i++)
                    {
                        TorchCommand c = new TorchCommand();
                        c.Mode = TorchMode.Coast; c.Interval = step.Seconds / step.Slices;
                        TorchState before = s;
                        s = TorchModel.Advance(before, h, limits, c, cfg).State;
                        s.Epoch = before.Epoch + step.Seconds / step.Slices;
                        if (rails != null) rails.Add(new RailPoint(s.Epoch, s.X, s.Y, s.Vx, s.Vy));
                    }
                }
            }
            return s;
        }
    }

    /// <summary>What the detour planner is given. Positions in metres, velocities in m/s, in the plot's frame.</summary>
    public sealed class DetourRequest
    {
        public TorchState Start;                      // the ship where the plot begins, fuel and all
        public TorchHardware Hw;
        public TorchLimits Limits;
        public TorchConfig Cfg;
        public double G;                              // the limit the plot keeps to, in g
        public double SpeedLimit;                     // m/s relative to the destination
        public double DestX, DestY, DestVx, DestVy;   // the destination at Start.Epoch, taken to move in a straight line
        public IList<Obstacle> Bodies;
        public Dictionary<string, double[]> Sides;    // which side each body was passed on before, kept from one pass of the plot to the next
        public int Rounds = 24;
        public double Arrival = double.NaN;           // the arrival time DestX, DestY were worked out for, if they come from an estimate; NaN = no estimate
        public Craft Craft;                           // for the air rule; null leaves it out
    }

    /// <summary>A body the course goes round: how close it comes, and when.</summary>
    public sealed class Passage
    {
        public string Body;
        public double Limit, Closest, Time;
        public int Corners;
    }

    public sealed class DetourPlan
    {
        public bool Ok;
        public bool Guess;            // arrives at another time than the destination was worked out for, and is not clear there: good only for its arrival time
        public string Why;
        public List<CourseStep> Steps = new List<CourseStep>();
        public List<RailPoint> Rails = new List<RailPoint>();
        public TorchState End;
        public double Short;          // kg of helium-3 asked for beyond what is aboard
        public double Speed;          // m/s, the cruising speed relative to the destination
        public double Miss;           // m between where the course ends and the destination
        public CoursePeak Peak = new CoursePeak();
        public List<Passage> Around = new List<Passage>();
        public int Rounds;
    }

    /// <summary>
    /// Plans a course that goes round bodies in its way as one continuous flight. Seen from the destination, the ship
    /// burns from the velocity it has onto a heading, coasts, swings onto each new heading by a burn held in one
    /// direction (across its motion, and slowing or speeding it as the next leg needs), and brakes to rest at the
    /// destination. Every burn is at the same limit as the rest of the plot, so the drive's thrust is the only
    /// acceleration there is and it is never more than the limit. The ship never stops on the way.
    ///
    /// Where the headings change: each body in the way gets the shortest way round it on one side: the line from the
    /// last point to touch a circle round the body, around the circle, and on to the next. The circle is drawn with
    /// corners, never turning more than 60 degrees at one, and the course turns at each. Each leg has its own speed:
    /// as fast as the speed limit allows where the swings at its ends fit, slower where they would not, so a ship
    /// cruises fast and slows before swinging round a planet. A swing cuts inside its corner; where it cuts into the
    /// limit the circle is widened. The body is placed where it is when the ship passes it, found by flying the plan.
    ///
    /// Leaving a body whose limit the ship's first burn would cross (a ship in orbit burning for somewhere that lies
    /// beyond the planet), the course opens with a burn out to the side, doubled in length until the rest clears.
    /// </summary>
    public static class Detour
    {
        private const double MaxTurn = Math.PI / 3.0;

        private sealed class Group
        {
            public int Body;
            public double Nx, Ny;     // the side the course passes on, from the body's centre
            public double Pad = 1.08;
            public double PassT;
            public int Grown;
        }

        public static DetourPlan Plan(DetourRequest q)
        {
            DetourPlan plan = new DetourPlan();
            if (q == null || q.Bodies == null || !(q.G > 0.0) || !(q.SpeedLimit > 0.0)) { plan.Why = "nothing to plan with"; return plan; }
            List<Group> groups = new List<Group>();
            List<CourseStep> lead = new List<CourseStep>();
            TorchState from = q.Start;
            double leadOver = 0.0, cap = q.SpeedLimit;
            int leadBody = -1;
            DetourPlan guess = null;
            for (int round = 0; round < q.Rounds; round++)
            {
                plan.Rounds = round + 1;
                List<double[]> nodes = Nodes(q, from, groups);
                double top;
                List<CourseStep> steps;
                if (!Lay(q, from, nodes, cap, out steps, out top)) { plan.Why = "no speeds let the course turn where it must"; return plan; }
                List<CourseStep> all = new List<CourseStep>(lead);
                all.AddRange(steps);
                List<RailPoint> rails = new List<RailPoint>();
                double over = 0.0;
                CoursePeak peak = new CoursePeak();
                TorchState end = Rails.Fly(q.Start, q.Hw, q.Limits, q.Cfg, q.G, all, rails, ref over, peak);
                Approach hit = KeepOut.First(rails, q.Bodies, q.Craft);
                if (hit.Incomplete) { plan.Why = "the course could not be checked"; return plan; }
                for (int i = 0; i < groups.Count; i++)
                {
                    Approach c = KeepOut.Closest(rails, q.Bodies[groups[i].Body]);
                    if (c.Found) groups[i].PassT = c.T;
                }
                // A long way round takes far longer than the first guess, and the planet curves away meanwhile, so the point aimed at can
                // lie in the planet's air. Handing the course back gives the plot its real arrival time to aim for next.
                // Only when no clear course turns up: the first such course is kept for that.
                if (hit.Found && guess == null && hit.T > end.Epoch - 600.0 && Math.Abs(end.Epoch - q.Arrival) > 60.0)
                    guess = new DetourPlan { Ok = true, Guess = true, Steps = all, Rails = rails, End = end, Short = over, Peak = peak, Speed = top, Rounds = round + 1 };
                if (guess != null && guess.Rounds == round + 1 && q.Sides != null)      // the next pass starts from this shape, or two shapes can take turns for ever
                    foreach (Group k in groups)
                    {
                        q.Sides["wide " + q.Bodies[k.Body].Name] = new[] { k.Pad };
                        q.Sides[q.Bodies[k.Body].Name] = new[] { k.Nx, k.Ny };
                    }
                if (!hit.Found)
                {
                    plan.Ok = true;
                    plan.Steps = all; plan.Rails = rails; plan.End = end; plan.Short = over; plan.Peak = peak;
                    plan.Speed = top;
                    double gone = end.Epoch - q.Start.Epoch;
                    double mx = end.X - (q.DestX + q.DestVx * gone), my = end.Y - (q.DestY + q.DestVy * gone);
                    plan.Miss = Math.Sqrt(mx * mx + my * my);
                    List<int> seen = new List<int>();
                    for (int i = 0; i < groups.Count; i++) seen.Add(groups[i].Body);
                    if (leadBody >= 0 && !seen.Contains(leadBody)) seen.Add(leadBody);
                    foreach (int b in seen)
                    {
                        Obstacle o = q.Bodies[b];
                        Approach c = KeepOut.Closest(rails, o);
                        plan.Around.Add(new Passage { Body = o.Name, Limit = o.Limit, Closest = c.Distance, Time = c.T });
                    }
                    if (q.Sides != null)
                        for (int i = 0; i < groups.Count; i++) q.Sides[q.Bodies[groups[i].Body].Name] = new[] { groups[i].Nx, groups[i].Ny };
                    return plan;
                }
                Obstacle body = q.Bodies[hit.Body];
                double sx = hit.X - hit.Bx, sy = hit.Y - hit.By, sl = Math.Sqrt(sx * sx + sy * sy);

                // Inside the limit while the opening burn is still under way: the ship is leaving and its first burn points through the body.
                double opening = q.Start.Epoch;
                for (int i = 0; i < all.Count && i <= lead.Count; i++) opening += all[i].Seconds;
                double obx, oby;
                body.Where(q.Start.Epoch, out obx, out oby);
                bool home = Dist(q.Start.X - obx, q.Start.Y - oby) <= 3.0 * body.Limit;      // the body the ship is leaving
                if (home && hit.T <= opening && (leadBody < 0 || leadBody == hit.Body))
                {
                    if (lead.Count >= 9) { plan.Why = "no way out past " + body.Name; return plan; }
                    double nx, ny;
                    string key = "out " + body.Name;
                    double[] kept;
                    if (lead.Count > 0) { nx = lead[0].DirX; ny = lead[0].DirY; }
                    else if (q.Sides != null && q.Sides.TryGetValue(key, out kept) && kept != null && kept.Length == 2) { nx = kept[0]; ny = kept[1]; }
                    else
                    {
                        // Across the way the first burn points, on the side the ship lies off the body's centre, or failing that the side it is already moving to.
                        double dx = rails[1].Vx - rails[0].Vx, dy = rails[1].Vy - rails[0].Vy, ex, ey;
                        Unit(dx, dy, out ex, out ey);
                        double rx = q.Start.X - obx, ry = q.Start.Y - oby, ra = rx * ex + ry * ey;
                        double px = rx - ra * ex, py = ry - ra * ey;
                        if (Dist(px, py) > 0.1 * Dist(rx, ry)) Unit(px, py, out nx, out ny);
                        else
                        {
                            nx = -ey; ny = ex;
                            double wx = q.Start.Vx - q.DestVx, wy = q.Start.Vy - q.DestVy;
                            if (nx * wx + ny * wy < 0.0) { nx = -nx; ny = -ny; }
                        }
                    }
                    double seconds = lead.Count == 0 ? 120.0 : 2.0 * lead[0].Seconds;
                    lead.Clear();
                    lead.Add(CourseStep.Burning(nx, ny, seconds, 10, 1, 0));
                    leadBody = hit.Body;
                    if (q.Sides != null) q.Sides[key] = new[] { nx, ny };
                    leadOver = 0.0;
                    from = Rails.Fly(q.Start, q.Hw, q.Limits, q.Cfg, q.G, lead, null, ref leadOver, null);
                    continue;
                }

                Group g = null;
                for (int i = 0; i < groups.Count; i++) if (groups[i].Body == hit.Body) g = groups[i];
                if (g != null)
                {
                    Approach c = KeepOut.Closest(rails, body);
                    double near = c.Found ? c.Distance : hit.Distance;
                    g.Pad *= Math.Max(1.05, Math.Min(2.0, 1.03 * body.Outer / Math.Max(near, 0.05 * body.Outer)));
                    g.Grown++;
                    if (g.Grown % 4 == 0) cap *= 0.7;      // widening alone is not settling it: everything a little slower
                }
                else
                {
                    if (groups.Count >= 4) { plan.Why = "too many bodies in the way"; return plan; }
                    g = new Group { Body = hit.Body, PassT = hit.T };
                    double[] kept;
                    if (q.Sides != null && q.Sides.TryGetValue(body.Name, out kept) && kept != null && kept.Length == 2) { g.Nx = kept[0]; g.Ny = kept[1]; }
                    else if (sl > 1e-9 * body.Limit) { g.Nx = sx / sl; g.Ny = sy / sl; }
                    else
                    {
                        // Straight through the middle: pass on the left of the way the ship is going.
                        RailPoint a = rails[hit.Segment], b = rails[hit.Segment + 1];
                        double dt = b.T - a.T;
                        double vx = b.X - a.X - q.DestVx * dt, vy = b.Y - a.Y - q.DestVy * dt, vl = Math.Sqrt(vx * vx + vy * vy);
                        if (vl > 0.0) { g.Nx = -vy / vl; g.Ny = vx / vl; } else { g.Nx = 0.0; g.Ny = 1.0; }
                    }
                    if (q.Sides != null && q.Sides.TryGetValue("wide " + body.Name, out kept) && kept != null && kept.Length == 1) g.Pad = kept[0];
                    groups.Add(g);
                }
                groups.Sort((a, b) => a.PassT.CompareTo(b.PassT));
            }
            plan.Why = "no course found round the bodies in the way";
            return guess ?? plan;
        }

        // ------------------------------------------------------------------ the shape, seen from the destination

        /// <summary>A body's centre seen from the destination, at time t.</summary>
        private static void Seen(DetourRequest q, Obstacle o, double t, out double x, out double y)
        {
            o.Where(t, out x, out y);
            double gone = t - q.Start.Epoch;
            x -= q.DestX + q.DestVx * gone;
            y -= q.DestY + q.DestVy * gone;
        }

        private static List<double[]> Nodes(DetourRequest q, TorchState from, List<Group> groups)
        {
            List<double[]> nodes = new List<double[]>();
            double fromGone = from.Epoch - q.Start.Epoch;
            nodes.Add(new[] { from.X - q.DestX - q.DestVx * fromGone, from.Y - q.DestY - q.DestVy * fromGone });
            for (int i = 0; i < groups.Count; i++)
            {
                Group g = groups[i];
                Obstacle o = q.Bodies[g.Body];
                double cx, cy;
                Seen(q, o, g.PassT, out cx, out cy);
                double[] a = nodes[nodes.Count - 1];
                double[] b = new[] { 0.0, 0.0 };
                if (i + 1 < groups.Count)
                {
                    Group h = groups[i + 1];
                    Obstacle p = q.Bodies[h.Body];
                    double hx, hy;
                    Seen(q, p, h.PassT, out hx, out hy);
                    double r = p.Outer * h.Pad;
                    b = new[] { hx + h.Nx * r, hy + h.Ny * r };
                }
                double radius = o.Outer * g.Pad;
                double da = Dist(a[0] - cx, a[1] - cy), db = Dist(b[0] - cx, b[1] - cy);
                // A destination inside the circle is not a reason to go round low: the course goes round at the circle and comes
                // down to it from straight above (Touch gives its own bearing), inside the cone where its lowered limit applies.
                bool lastInside = i + 1 == groups.Count && db < radius;
                radius = Math.Min(radius, 0.995 * da);
                if (!lastInside) radius = Math.Min(radius, 0.995 * db);
                if (SegmentDistance(a, b, cx, cy) >= radius) continue;
                Wrap(a, b, cx, cy, radius, g.Nx, g.Ny, nodes);
            }
            nodes.Add(new[] { 0.0, 0.0 });
            return nodes;
        }

        private static double Dist(double x, double y) { return Math.Sqrt(x * x + y * y); }

        private static double SegmentDistance(double[] a, double[] b, double cx, double cy)
        {
            double dx = b[0] - a[0], dy = b[1] - a[1], dd = dx * dx + dy * dy;
            double t = dd > 0.0 ? Math.Max(0.0, Math.Min(1.0, ((cx - a[0]) * dx + (cy - a[1]) * dy) / dd)) : 0.0;
            return Dist(a[0] + t * dx - cx, a[1] + t * dy - cy);
        }

        /// <summary>The point where a line from p touches the circle, on the side n.</summary>
        private static double Touch(double[] p, double cx, double cy, double r, double nx, double ny)
        {
            double px = p[0] - cx, py = p[1] - cy, d = Dist(px, py);
            double phi = Math.Atan2(py, px);
            if (!(d > r)) return phi;
            double alpha = Math.Acos(r / d);
            double a1 = phi + alpha, a2 = phi - alpha;
            return Math.Cos(a1) * nx + Math.Sin(a1) * ny >= Math.Cos(a2) * nx + Math.Sin(a2) * ny ? a1 : a2;
        }

        private static void Wrap(double[] a, double[] b, double cx, double cy, double r, double nx, double ny, List<double[]> nodes)
        {
            double fa = Touch(a, cx, cy, r, nx, ny), fb = Touch(b, cx, cy, r, nx, ny);
            double ccw = (fb - fa) % (2.0 * Math.PI);
            if (ccw < 0.0) ccw += 2.0 * Math.PI;
            double cw = ccw > 0.0 ? 2.0 * Math.PI - ccw : 0.0;
            double mc = fa + 0.5 * ccw, mw = fa - 0.5 * cw;
            int dir = Math.Cos(mc) * nx + Math.Sin(mc) * ny >= Math.Cos(mw) * nx + Math.Sin(mw) * ny ? 1 : -1;
            double sweep = dir > 0 ? ccw : cw;
            if (!(sweep > 1e-9)) return;
            int n = Math.Max(1, (int)Math.Ceiling(sweep / MaxTurn - 1e-12));
            double each = sweep / n, rho = r / Math.Cos(0.5 * each);
            for (int j = 1; j <= n; j++)
            {
                double ang = fa + dir * (j - 0.5) * each;
                nodes.Add(new[] { cx + rho * Math.Cos(ang), cy + rho * Math.Sin(ang) });
            }
        }

        /// <summary>
        /// Lays the course through the corners on the drive model, in the destination's frame. Each swing is made at one
        /// speed (the burn turns the velocity without changing its size), the fastest at which it fits in 45% of each leg
        /// beside it. Along each leg the ship burns straight up to the leg's speed, coasts, and burns straight down to the next
        /// swing's speed: the leg's speed is the fastest that fits, up to the cap. Every burn's length, and how far it carries
        /// the ship, come from the model at the mass the ship has by then. Where a leg cannot fit even at its swings' speeds,
        /// the swing is made slower and the course laid again.
        /// </summary>
        private static bool Lay(DetourRequest q, TorchState from, List<double[]> nodes, double cap, out List<CourseStep> steps, out double top)
        {
            steps = null; top = 0.0;
            int k = nodes.Count - 2;
            double[] ux = new double[k + 1], uy = new double[k + 1], len = new double[k + 1];
            for (int i = 0; i <= k; i++)
            {
                Unit(nodes[i + 1][0] - nodes[i][0], nodes[i + 1][1] - nodes[i][1], out ux[i], out uy[i]);
                len[i] = Dist(nodes[i + 1][0] - nodes[i][0], nodes[i + 1][1] - nodes[i][1]);
            }
            double[] turn = new double[k + 2];
            for (int c = 1; c <= k; c++) turn[c] = SwingSpeed(q, from, ux[c - 1], uy[c - 1], ux[c], uy[c], 0.45 * len[c - 1], 0.45 * len[c], cap);
            for (int attempt = 0; attempt < 40; attempt++)
            {
                int bad;
                if (Forward(q, from, nodes, turn, cap, out steps, out top, out bad)) return true;
                if (bad < 1 || bad > k) return false;
                turn[bad] *= 0.7;
                if (turn[bad] < 1.0) return false;
            }
            return false;
        }

        /// <summary>The fastest speed at which a swing from one heading to the other fits within the room given on each side of its corner.</summary>
        private static double SwingSpeed(DetourRequest q, TorchState s, double ax, double ay, double bx, double by, double roomIn, double roomOut, double cap)
        {
            double cross = ax * by - ay * bx;
            if (Math.Abs(cross) < 1e-12) return cap;
            double lo = 0.0, hi = cap;
            for (int i = 0; i < 50 && hi - lo > 1e-6 * hi; i++)
            {
                double t = i == 0 ? cap : 0.5 * (lo + hi);
                double ea, eb;
                bool fits = Swing(q, s, ax, ay, bx, by, t, out ea, out eb) && ea <= roomIn && eb <= roomOut;
                if (i == 0) { if (fits) return cap; continue; }
                if (fits) lo = t; else hi = t;
            }
            return lo;
        }

        /// <summary>A swing at speed t: how far before the corner it starts (ea, along the old heading) and after it ends (eb, along the new).</summary>
        private static bool Swing(DetourRequest q, TorchState s, double ax, double ay, double bx, double by, double t, out double ea, out double eb)
        {
            ea = eb = 0.0;
            double cross = ax * by - ay * bx;
            double dx = t * (bx - ax), dy = t * (by - ay), dv = Dist(dx, dy);
            if (!(dv > 1e-6) || Math.Abs(cross) < 1e-12) return true;
            s.Vx = t * ax; s.Vy = t * ay;
            double unused = 0.0;
            TorchResult r = BurnFor(q, s, dx, dy, dv, ref unused);
            if (r.Boundary != TorchBoundary.DeltaVReached) return false;
            ea = (r.DispX * by - r.DispY * bx) / cross;
            eb = (ax * r.DispY - ay * r.DispX) / cross;
            return ea >= 0.0 && eb >= 0.0;
        }

        private struct LegRun
        {
            public bool Ok;
            public double Coast;                  // m of coast the leg has room for
            public TorchState End;                // after the swing at its end (or at rest, for the last)
            public double Ux, Uy;                 // heading the leg was flown on
            public double OpenTime, OpenDx, OpenDy, UpTime, DownTime, SwingTime, SwingDx, SwingDy, Eb;
        }

        /// <summary>One leg at speed v, from state s at its start (at speed vin on heading u, or for the first leg the ship as it is), to the swing at its end.</summary>
        private static LegRun Leg(DetourRequest q, TorchState s, bool first, double[] start, double[] corner, double ux, double uy,
                                  double vin, double v, double vout, double nx, double ny, bool last, ref double over)
        {
            LegRun run = new LegRun();
            double legX = start[0], legY = start[1];
            if (first)
            {
                // From the velocity the ship has onto the heading at speed v, aimed so that it ends on the line to the corner. A burn held in
                // one direction from w0 carries the ship w0 T plus some distance d along the burn, and the burn is (v u - w0) / dv, so where it
                // ends lies on the line through the corner along u exactly when u points from the start, less w0 (T - d / dv), to the corner.
                double wox = s.Vx, woy = s.Vy;
                Unit(corner[0] - start[0], corner[1] - start[1], out ux, out uy);
                TorchResult open = new TorchResult();
                bool burned = false;
                for (int it = 0; it < 40; it++)
                {
                    double dvx = v * ux - wox, dvy = v * uy - woy, dv = Dist(dvx, dvy);
                    if (!(dv > 1e-3)) { burned = false; break; }
                    double unused = 0.0;
                    open = BurnFor(q, s, dvx, dvy, dv, ref unused);
                    if (open.Boundary != TorchBoundary.DeltaVReached) return run;
                    burned = true;
                    double carried = ((open.DispX - wox * open.Elapsed) * dvx + (open.DispY - woy * open.Elapsed) * dvy) / dv;
                    double tau = open.Elapsed - carried / dv;
                    double ax, ay;
                    Unit(corner[0] - start[0] - wox * tau, corner[1] - start[1] - woy * tau, out ax, out ay);
                    double change = Dist(ax - ux, ay - uy);
                    ux = ax; uy = ay;
                    if (change < 1e-14) break;
                }
                if (burned)
                {
                    double dvx = v * ux - wox, dvy = v * uy - woy, dv = Dist(dvx, dvy);
                    open = BurnFor(q, s, dvx, dvy, dv, ref over);
                    if (open.Boundary != TorchBoundary.DeltaVReached) return run;
                    run.OpenTime = open.Elapsed; run.OpenDx = dvx; run.OpenDy = dvy;
                    legX = start[0] + open.DispX; legY = start[1] + open.DispY;
                    s = open.State;
                }
                vin = v;
            }
            else if (v > vin)
            {
                s.Vx = vin * ux; s.Vy = vin * uy;
                TorchResult up = BurnFor(q, s, ux, uy, v - vin, ref over);
                if (up.Boundary != TorchBoundary.DeltaVReached) return run;
                run.UpTime = up.Elapsed;
                legX += up.DispX; legY += up.DispY;
                s = up.State;
            }
            s.Vx = v * ux; s.Vy = v * uy;
            double down = 0.0;
            if (v > vout)
            {
                TorchResult br = BurnFor(q, s, -ux, -uy, v - vout, ref over);
                if (br.Boundary != TorchBoundary.DeltaVReached) return run;
                run.DownTime = br.Elapsed;
                down = br.DispX * ux + br.DispY * uy;
                s = br.State;
            }
            s.Vx = vout * ux; s.Vy = vout * uy;
            double ea = 0.0;
            if (!last)
            {
                double cross = ux * ny - uy * nx;
                double dx = vout * (nx - ux), dy = vout * (ny - uy), dv = Dist(dx, dy);
                if (dv > 1e-6 && Math.Abs(cross) > 1e-12)
                {
                    TorchResult sw = BurnFor(q, s, dx, dy, dv, ref over);
                    if (sw.Boundary != TorchBoundary.DeltaVReached) return run;
                    ea = (sw.DispX * ny - sw.DispY * nx) / cross;
                    run.Eb = (ux * sw.DispY - uy * sw.DispX) / cross;
                    if (ea < 0.0 || run.Eb < 0.0) return run;
                    run.SwingTime = sw.Elapsed; run.SwingDx = dx; run.SwingDy = dy;
                    s = sw.State;
                }
                s.Vx = vout * nx; s.Vy = vout * ny;
            }
            run.Coast = (corner[0] - legX) * ux + (corner[1] - legY) * uy - down - ea;
            run.Ux = ux; run.Uy = uy;
            run.End = s;
            run.Ok = run.Coast >= 0.0;
            return run;
        }

        private static bool Forward(DetourRequest q, TorchState from, List<double[]> nodes, double[] turn, double cap, out List<CourseStep> steps, out double top, out int bad)
        {
            steps = new List<CourseStep>();
            top = 0.0; bad = -1;
            int k = nodes.Count - 2;
            double over = 0.0;
            TorchState s = from;
            s.X = nodes[0][0]; s.Y = nodes[0][1];
            s.Vx = from.Vx - q.DestVx; s.Vy = from.Vy - q.DestVy;
            double[] start = nodes[0];
            double ux = 0.0, uy = 0.0, vin = 0.0;
            for (int i = 0; i <= k; i++)
            {
                bool first = i == 0, last = i == k;
                double[] corner = nodes[i + 1];
                double vout = last ? 0.0 : turn[i + 1];
                double nx = 0.0, ny = 0.0;
                if (!last) Unit(nodes[i + 2][0] - corner[0], nodes[i + 2][1] - corner[1], out nx, out ny);
                if (!first) Unit(corner[0] - start[0], corner[1] - start[1], out ux, out uy);
                double lowest = Math.Max(first ? 0.0 : vin, vout);
                if (first && lowest < 1.0) lowest = Math.Min(1.0, cap);
                double unused = 0.0;
                LegRun run = Leg(q, s, first, start, corner, ux, uy, vin, cap, vout, nx, ny, last, ref unused);
                double v = cap;
                if (!run.Ok)
                {
                    run = Leg(q, s, first, start, corner, ux, uy, vin, lowest, vout, nx, ny, last, ref unused);
                    if (!run.Ok) { bad = last ? (first ? -1 : i) : i + 1; if (!first && !last && lowest == vin && vin > vout) bad = i; return false; }
                    double lo = lowest, hi = cap;
                    for (int it = 0; it < 50 && hi - lo > 1e-6 * hi; it++)
                    {
                        double mid = 0.5 * (lo + hi);
                        if (Leg(q, s, first, start, corner, ux, uy, vin, mid, vout, nx, ny, last, ref unused).Ok) lo = mid; else hi = mid;
                    }
                    v = lo;
                }
                run = Leg(q, s, first, start, corner, ux, uy, vin, v, vout, nx, ny, last, ref over);
                if (!run.Ok) { bad = last ? i : i + 1; return false; }
                top = Math.Max(top, v);
                if (run.OpenTime > 0.0) steps.Add(CourseStep.Burning(run.OpenDx, run.OpenDy, run.OpenTime, 10, 1, 0));
                if (run.UpTime > 0.0) steps.Add(CourseStep.Burning(run.Ux, run.Uy, run.UpTime, 10, 0, 0));
                if (run.Coast > 0.0) steps.Add(CourseStep.Coasting(run.Coast / v, 4));
                if (run.DownTime > 0.0) steps.Add(CourseStep.Burning(-run.Ux, -run.Uy, run.DownTime, 10, 0, last ? 2 : 0));
                if (run.SwingTime > 0.0) steps.Add(CourseStep.Burning(run.SwingDx, run.SwingDy, run.SwingTime, 10, 0, 0));
                s = run.End;
                if (!last) { start = new[] { corner[0] + run.Eb * nx, corner[1] + run.Eb * ny }; vin = vout; }
            }
            return true;
        }

        private static TorchResult BurnFor(DetourRequest q, TorchState s, double dx, double dy, double dv, ref double over)
        {
            return TorchCourse.BurnThrough(s, q.Hw, q.Limits, TorchCourse.BurnTo(dx, dy, q.G, dv), q.Cfg, ref over);
        }

        private static void Unit(double x, double y, out double ux, out double uy)
        {
            double l = Dist(x, y);
            if (l > 0.0) { ux = x / l; uy = y / l; } else { ux = 1.0; uy = 0.0; }
        }
    }
}
