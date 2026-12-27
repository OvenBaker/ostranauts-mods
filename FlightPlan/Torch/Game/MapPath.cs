// The plan on the nav map: a line where it would take the ship, a tick where each step ends, and the time slider's ghost
// of the ship moved to where the plan would have it. Shown while the map and the Flight Plan module are both on the panel in view.
//
// The line is drawn as the map draws orbits: as seen from what the ship is flying by, set down where that will be at the
// slider's time. So the ghost is always on the line, and a planet's own motion does not smear it. What the ship is flying by
// is what the map is following, if that is not the ship itself; else the body that pulls hardest.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using Ostranauts.ShipGUIs.Utilities;
using UnityEngine;
using Vectrosity;

namespace FlightPlan
{
    internal static class MapPath
    {
        private const double Slice = 2.0;           // thousandths of a second each frame
        private static readonly AccessTools.FieldRef<GUIOrbitDraw, GameObject> PanelOf = AccessTools.FieldRefAccess<GUIOrbitDraw, GameObject>("goOrbitPanel");
        private static readonly AccessTools.FieldRef<GUIOrbitDraw, double> TimeOf = AccessTools.FieldRefAccess<GUIOrbitDraw, double>("dEpoch");

        /// <summary>One forecast: the ship's track, and a free ship's that it is seen from.</summary>
        private sealed class Sheet
        {
            internal string Plan;           // the steps it was made from
            internal Ship Ship, Mark;
            internal BodyOrbit Body;
            internal double Start;
            internal Track Track, Marks;
            internal double Cost;
            internal float Made;
            internal readonly List<Vector2d> From = new List<Vector2d>();       // where the mark is at each of the track's points
        }

        private struct Vector2d { internal double X, Y; }

        private static Sheet shown, making;
        private static VectorLine line;
        private static GUIOrbitDraw on;

        internal static bool Showing { get { return Torchship.NavPanels.InView("NavModMap") && Torchship.NavPanels.InView(Chip.Panel); } }

        /// <summary>Seconds from now to the end of a step, if the path on the map was made from this plan; else -1.</summary>
        internal static double EndOf(string plan, int step)
        {
            if (shown == null || shown.Plan != plan || step < 0 || step >= shown.Track.Ends.Length || !Showing) return -1.0;
            double t = shown.Track.Ends[step];
            return double.IsNaN(t) ? -1.0 : t;
        }

        /// <summary>A path is being worked out for this map, or is about to be.</summary>
        internal static bool Coming(GUIOrbitDraw gui)
        {
            CondOwner nav = gui.COSelfBase();
            return Showing && nav != null && nav.ship != null && nav.ship.objSS != null && Free(nav.ship) && !MapPatch.Failed;
        }

        /// <summary>Not held, and nothing else is flying it: a plan could start from here.</summary>
        private static bool Free(Ship ship) { return !Flights.Held(ship) && !ship.objSS.HasNavData() && Flights.On(ship) == null; }

        internal static void Draw(GUIOrbitDraw gui)
        {
            CondOwner nav = gui.COSelfBase();
            Ship ship = nav == null ? null : nav.ship;
            if (ship == null || ship.objSS == null || !Showing) { Drop(); return; }
            Flight f = Flights.From(nav);
            List<Step> steps = f != null ? f.Run.Steps : Flights.PlanOf(nav);
            if (steps.Count == 0 || (f != null && f.Run.Done) || (f == null && !Free(ship))) { Drop(); return; }

            double now = StarSystem.fEpoch, ahead = Math.Max(0.0, TimeOf(gui) - now);
            Work(gui, ship, f, steps, now, ahead);
            Sheet s = shown;
            if (s == null || !ReferenceEquals(s.Ship, ship)) { Hide(); return; }

            // The mark at the slider's time, which is where the map draws the bodies' own forecasts.
            double since = now - s.Start, at = since + ahead;
            Vector2d seen;
            if (!Place(s, at, out seen)) { Hide(); return; }
            Restore(s);
            List<Vector2> points = Points(gui, s, since, seen);
            if (points.Count == 0) Hide();
            else
            {
                if (line == null || !ReferenceEquals(on, gui))
                {
                    Clear();
                    on = gui;
                    line = new VectorLine("Flight Plan", new List<Vector2> { Vector2.zero, Vector2.one }, GUIOrbitDraw.fLineWidth, LineType.Discrete);
                    line.color = GUIOrbitDraw.clrOrange01;
                    line.SetCanvas(PanelOf(gui), false);
                }
                line.active = true;
                line.points2 = points;
                line.matrix = Matrix4x4.Scale(Vector3.one);
                line.Draw();
            }
            Track.Point p;
            if (ahead > 0.0 && gui.sdNS != null && s.Track.At(at, out p)) Ghost(gui, p);
        }

        // ------------------------------------------------------------- working it out

        private static void Work(GUIOrbitDraw gui, Ship ship, Flight f, List<Step> steps, double now, double ahead)
        {
            string plan = Plan.Write(steps);
            Ship mark;
            BodyOrbit body;
            Mark(gui, ship, out mark, out body);
            if (making != null && !Fits(making, plan, ship, mark, body)) making = null;
            if (shown != null && !ReferenceEquals(shown.Ship, ship)) shown = null;
            bool good = shown != null && Fits(shown, plan, ship, mark, body);
            // Made again twice a second, or less often if it takes long: the ship moves on, thrust and gas change.
            if (making == null && (!good || Time.unscaledTime - shown.Made > Math.Max(0.5, shown.Cost * 0.02)))
            {
                List<BodyOrbit> all = Skips.Bodies(CrewSim.system);
                if (body == null && mark == null) body = Skips.Main(CrewSim.system, all, ship.objSS);
                making = new Sheet { Plan = plan, Ship = ship, Mark = mark, Body = body, Start = now };
                Runner run = f != null ? f.Run.Copy() : new Runner(steps);
                if (run == null) { making = null; return; }
                making.Track = new Track(new Forecast.Flyer(run, Skips.CraftOf(ship), Skips.Torch(ship), Skips.FieldOf(CrewSim.system, all, ship, now, null), 0.004, 0.25));
                if (mark != null) making.Marks = new Track(new Forecast.Flyer(new Runner(new List<Step>()) { At = 0 }, Skips.CraftOf(mark), l => 0.0, Skips.FieldOf(CrewSim.system, all, mark, now, null), 0.004, 0.25));
                Back(all, now);
            }
            Stopwatch clock = Stopwatch.StartNew();
            if (making != null)
            {
                bool done = Further(making, 0.0, clock) && Further(making, now - making.Start + ahead, clock);
                making.Cost += clock.Elapsed.TotalMilliseconds;
                if (done) { making.Made = Time.unscaledTime; shown = making; making = null; }
            }
            else if (shown != null) Further(shown, now - shown.Start + ahead, clock);        // the slider has gone past the end of the plan
            Back(Skips.Bodies(CrewSim.system), now);
        }

        private static bool Fits(Sheet s, string plan, Ship ship, Ship mark, BodyOrbit body)
        {
            return s.Plan == plan && ReferenceEquals(s.Ship, ship) && ReferenceEquals(s.Mark, mark) && (body == null || ReferenceEquals(s.Body, body));
        }

        /// <summary>Flies the plan out, and on to the time given. False if this frame's share of time ran out first.</summary>
        private static bool Further(Sheet s, double until, Stopwatch clock)
        {
            for (int n = 1; ; n++)
            {
                Track t = s.Track;
                if (!t.Struck && !(t.Finished && t.Reach >= until - 1e-3)) t.Step(t.Finished ? until : double.MaxValue);
                else if (s.Marks != null && !s.Marks.Struck && s.Marks.Reach < t.Reach - 1e-3) s.Marks.Step(t.Reach);
                else return true;
                if (n % 4 == 0 && clock.Elapsed.TotalMilliseconds > Slice) return false;
            }
        }

        private static void Back(List<BodyOrbit> all, double now) { foreach (BodyOrbit b in all) b.UpdateTime(now); }
        private static void Restore(Sheet s) { if (s.Body != null) s.Body.UpdateTime(StarSystem.fEpoch); }

        /// <summary>What the map is following: a body (or the body a station is fixed to), or a ship flying free. Neither if it follows us.</summary>
        private static void Mark(GUIOrbitDraw gui, Ship ship, out Ship mark, out BodyOrbit body)
        {
            mark = null;
            body = null;
            NavPOI poi = gui.follow;
            if (poi == null) return;
            if (poi.bodyOrbit != null) { body = poi.bodyOrbit; return; }
            Ship s = poi.Ship;
            if (s == null || ReferenceEquals(s, ship) || s.bDestroyed || s.objSS == null) return;
            if ((s.objSS.bIsBO || s.objSS.bBOLocked) && s.objSS.strBOPORShip != null) body = CrewSim.system.GetBO(s.objSS.strBOPORShip);
            if (body == null) mark = s;
        }

        /// <summary>Where the mark is, so many seconds after the sheet's start. It moves the body: put it back.</summary>
        private static bool Place(Sheet s, double t, out Vector2d at)
        {
            at = new Vector2d();
            if (s.Body != null)
            {
                s.Body.UpdateTime(s.Start + t, true, false);
                at.X = s.Body.dXReal;
                at.Y = s.Body.dYReal;
                return true;
            }
            Track.Point p;
            if (s.Marks == null || !s.Marks.At(t, out p)) return s.Marks == null;
            at.X = p.X;
            at.Y = p.Y;
            return true;
        }

        // ------------------------------------------------------------- drawing it

        private static List<Vector2> Points(GUIOrbitDraw gui, Sheet s, double since, Vector2d seen)
        {
            List<Vector2> all = new List<Vector2>();
            List<Track.Point> way = s.Track.Points;
            for (int i = s.From.Count; i < way.Count; i++)
            {
                Vector2d at;
                if (!Place(s, way[i].T, out at)) break;
                s.From.Add(at);
            }
            Restore(s);
            Rect r = PanelOf(gui).GetComponent<RectTransform>().rect;
            double x0 = 0, y0 = 0;
            bool have = false;
            int end = 0;
            double[] ends = s.Track.Ends;
            double over = 0.0;                  // the line stops where the plan does
            foreach (double e in ends) if (!double.IsNaN(e)) over = Math.Max(over, e);
            if (s.Track.Struck) over = s.Track.Reach;
            for (int i = s.Track.Before(since); i < s.From.Count && way[i].T <= over + 1e-6; i++)
            {
                double x1, y1;
                gui.SolarToCanvas(way[i].X - s.From[i].X + seen.X, way[i].Y - s.From[i].Y + seen.Y, out x1, out y1);
                if (have)
                {
                    double a = x0, b = y0, c = x1, d = y1;
                    if (Clip.Line(ref a, ref b, ref c, ref d, r.width, r.height, 20.0)) Add(all, a, b, c, d);
                    while (end < ends.Length && (double.IsNaN(ends[end]) || ends[end] < way[i].T - 1e-6)) end++;
                    if (end < ends.Length && Math.Abs(ends[end] - way[i].T) < 1e-6 && x1 > 0 && y1 > 0 && x1 < r.width && y1 < r.height)
                    {
                        // A tick across the way it is going; upright where it is going nowhere.
                        double dx = x1 - x0, dy = y1 - y0, n = Math.Sqrt(dx * dx + dy * dy);
                        if (n < 0.01) { dx = 1; dy = 0; n = 1; }
                        dx *= 5.0 / n; dy *= 5.0 / n;
                        Add(all, x1 - dy, y1 + dx, x1 + dy, y1 - dx);
                    }
                }
                x0 = x1; y0 = y1;
                have = true;
            }
            return all;
        }

        private static void Add(List<Vector2> all, double a, double b, double c, double d)
        {
            all.Add(new Vector2((float)a, (float)b));
            all.Add(new Vector2((float)c, (float)d));
        }

        /// <summary>The map has just drawn its own ghost of this ship, coasting: draw the same lines again where the plan has it, at the same size.</summary>
        private static void Ghost(GUIOrbitDraw gui, Track.Point p)
        {
            List<VectorLine> ghosts = gui.sdNS.GetProjection();
            if (ghosts == null || ghosts.Count == 0 || ghosts[0] == null) return;
            double ox, oy, ux, uy;
            gui.SolarToCanvas(0.0, 0.0, out ox, out oy);
            gui.SolarToCanvas(1.0, 0.0, out ux, out uy);
            double unit = Math.Sqrt((ux - ox) * (ux - ox) + (uy - oy) * (uy - oy));
            Matrix4x4 m = ghosts[0].matrix;
            double size = Math.Sqrt((double)m.m00 * m.m00 + (double)m.m10 * m.m10);
            if (unit > 0.0 && size > 0.0) gui.DrawVectorLine(ghosts[0], p.X, p.Y, (float)p.Theta, (float)(size / unit));
        }

        private static void Hide() { if (line != null) line.active = false; }

        private static void Drop() { Hide(); shown = null; making = null; }

        /// <summary>The console is closing and takes every line on its map with it.</summary>
        internal static void Clear()
        {
            if (line != null) try { VectorLine.Destroy(ref line); } catch (Exception) { }
            line = null;
            on = null;
        }

        internal static void Close() { Clear(); shown = null; making = null; }
    }

    [HarmonyPatch(typeof(GUIOrbitDraw), "DrawSystem")]
    internal static class MapPatch
    {
        private static bool failed;
        internal static bool Failed { get { return failed; } }

        private static void Postfix(GUIOrbitDraw __instance)
        {
            if (failed) return;
            try { MapPath.Draw(__instance); }
            catch (Exception e)
            {
                failed = true;          // no more tries: whatever is wrong would be wrong every frame
                try { foreach (BodyOrbit b in Skips.Bodies(CrewSim.system)) b.UpdateTime(StarSystem.fEpoch); } catch (Exception) { }
                MapPath.Close();
                Report.Once("Drawing the plan on the map failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GUIOrbitDraw), "SaveAndClose")]
    internal static class MapClosePatch
    {
        private static void Prefix() { MapPath.Close(); }
    }
}
