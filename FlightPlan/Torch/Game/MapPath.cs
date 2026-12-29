// The plan on the nav map: a line where it would take the ship, a tick where each step ends, and in the map's corner how far
// ahead it is looking (with or without the module), and how far from the target and how fast that has the ship. Shown while the map and the Flight Plan module
// are both on the panel in view. With the time slider moved, MapThen.cs draws everything else on the map at that time as well.
//
// The line is drawn as the map draws orbits: as seen from the target, set down where that will be at the slider's time. So the
// ship is always on the line, the target is where the line is seen from, and a planet's own motion does not smear it. The target is the one
// under the map's crosshair; else what the map follows, if that is not the ship itself; else the body that pulls hardest.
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
            internal object Course;         // what carries the mark, if it does not coast: its plotted course, or the body it is fixed to
            internal readonly List<Vector2d> From = new List<Vector2d>();       // where the mark is at each of the track's points
            internal double Closest = -1.0, When;                               // the nearest it comes, AU between middles, and at what time
            internal int Looked;                                                // how much of the way that was worked out over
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
            if (ship == null || ship.objSS == null) { Drop(); return; }
            if (!Showing)
            {
                shown = making = null;
                Hide();
                Say(gui, ship, null, StarSystem.fEpoch, Math.Max(0.0, TimeOf(gui) - StarSystem.fEpoch));
                return;
            }
            Flight f = Flights.From(nav);
            List<Step> steps = f != null ? f.Run.Steps : Flights.PlanOf(nav);
            double now = StarSystem.fEpoch, ahead = Math.Max(0.0, TimeOf(gui) - now);
            if (f != null && f.Run.Done) f = null;
            // With no plan it is the way the ship will coast, up to the time the map shows.
            if ((steps.Count == 0 && ahead <= 0.0) || (f == null && !Free(ship)))
            {
                shown = making = null;
                Hide();
                Say(gui, ship, null, now, ahead);
                return;
            }
            Work(gui, ship, f, steps, now, ahead);
            Sheet s = shown;
            Say(gui, ship, s, now, ahead);
            if (s == null || !ReferenceEquals(s.Ship, ship)) { Hide(); return; }

            // The mark at the slider's time, which is where the map draws the bodies' own forecasts.
            double since = now - s.Start, at = since + ahead;
            Vector2d seen;
            if (!Place(s, at, out seen)) { Hide(); return; }
            Restore(s);
            List<Vector2> points = Points(gui, s, since, at, seen);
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
        }

        /// <summary>Where the plan has the ship so many seconds from now. Past what has been worked out so far, it coasts on from there.</summary>
        internal static bool Own(Ship ship, double ahead, out MapThen.Place p)
        {
            p = new MapThen.Place();
            Sheet s = shown;
            if (s == null || !ReferenceEquals(s.Ship, ship)) return false;
            double t = StarSystem.fEpoch - s.Start + ahead;
            Track.Point q;
            bool known = s.Track.At(t, out q);
            if (!known) q = s.Track.Last;
            p = new MapThen.Place { X = q.X, Y = q.Y, VX = q.VX, VY = q.VY, Theta = (float)q.Theta };
            if (!known) p = s.Track.Struck ? MapThen.Stay(p, s.Start + q.T, s.Start + t) : MapThen.Coast(p, s.Start + q.T, s.Start + t);
            return true;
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
                Runner run = f != null ? f.Run.Copy() : steps.Count > 0 ? new Runner(steps) : new Runner(new List<Step>()) { At = 0 };      // no plan: no stopping the spin either
                if (run == null) { making = null; return; }
                making.Track = new Track(new Forecast.Flyer(run, Skips.CraftOf(ship), Skips.Torch(ship), Skips.FieldOf(CrewSim.system, all, ship, now, null), 0.004, 0.25));
                making.Course = Carried(mark);
                if (making.Course == null && mark != null) making.Marks = new Track(new Forecast.Flyer(new Runner(new List<Step>()) { At = 0 }, Skips.CraftOf(mark), l => 0.0, Skips.FieldOf(CrewSim.system, all, mark, now, null), 0.004, 0.25));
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
            return s.Plan == plan && ReferenceEquals(s.Ship, ship) && ReferenceEquals(s.Mark, mark) && ReferenceEquals(s.Course, Carried(mark)) && (body == null || ReferenceEquals(s.Body, body));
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

        /// <summary>What the line is seen from: a body or a ship. Neither if there is nothing but us.</summary>
        private static void Mark(GUIOrbitDraw gui, Ship ship, out Ship mark, out BodyOrbit body)
        {
            if (!Mark(GUIOrbitDraw.CrossHairTarget, ship, out mark, out body)) Mark(gui.follow, ship, out mark, out body);
        }

        private static bool Mark(NavPOI poi, Ship ship, out Ship mark, out BodyOrbit body)
        {
            mark = null;
            body = null;
            if (poi == null) return false;
            if (poi.bodyOrbit != null) { body = poi.bodyOrbit; return true; }
            Ship s = poi.Ship;
            if (s == null || ReferenceEquals(s, ship) || s.bDestroyed || s.objSS == null) return false;
            mark = s;
            return true;
        }

        private static object Carried(Ship mark)
        {
            if (mark == null) return null;
            ShipSitu s = mark.objSS, host = s._dockGroup == null ? null : s._dockGroup.Anchor;
            foreach (ShipSitu one in new[] { host, s })
                if (one != null && (one.bIsBO || one.bBOLocked || one.bOrbitLocked) && one.strBOPORShip != null)
                {
                    BodyOrbit b = CrewSim.system.GetBO(one.strBOPORShip);
                    if (b != null) return b;
                }
            return s.HasNavData() ? s.NavData : null;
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
            if (s.Course != null)
            {
                MapThen.Place on = MapThen.Later(s.Mark, s.Start + t);
                at.X = on.X; at.Y = on.Y;
                return true;
            }
            Track.Point p;
            if (s.Marks == null || !s.Marks.At(t, out p)) return s.Marks == null;
            at.X = p.X;
            at.Y = p.Y;
            return true;
        }

        // ------------------------------------------------------------- drawing it

        private static List<Vector2> Points(GUIOrbitDraw gui, Sheet s, double since, double shows, Vector2d seen)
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
            double over = shows;                // the line stops where the plan does, or at the ship if the map looks further
            foreach (double e in ends) if (!double.IsNaN(e)) over = Math.Max(over, e);
            if (s.Track.Struck) over = s.Track.Reach;
            for (int i = s.Track.Before(since); i < s.From.Count && way[i].T <= over + 1e-6; i++)
            {
                double x1, y1;
                gui.SolarToCanvas(way[i].X - s.From[i].X + seen.X, way[i].Y - s.From[i].Y + seen.Y, out x1, out y1);
                if (!have && shows > since && x1 > 0 && y1 > 0 && x1 < r.width && y1 < r.height)
                {
                    // Where the ship is now, as the target sees it: a small box at the line's beginning.
                    const double b = 4.0;
                    Add(all, x1 - b, y1 - b, x1 + b, y1 - b); Add(all, x1 + b, y1 - b, x1 + b, y1 + b);
                    Add(all, x1 + b, y1 + b, x1 - b, y1 + b); Add(all, x1 - b, y1 + b, x1 - b, y1 - b);
                }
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
            if (shows > since)
            {
                // Off the map's edge: which way to look.
                MapThen.Place us;
                NavPOI target = GUIOrbitDraw.CrossHairTarget;
                double x, y;
                gui.SolarToCanvas(seen.X, seen.Y, out x, out y);
                if (target != null && target.IsShipOrOrbit() && !ReferenceEquals(target.Ship, s.Ship)) Arrow(all, x, y, r.width, r.height, 1);
                if (Own(s.Ship, shows - since, out us)) { gui.SolarToCanvas(us.X, us.Y, out x, out y); Arrow(all, x, y, r.width, r.height, 2); }
            }
            return all;
        }

        /// <summary>For something that is off the map, an arrowhead at the edge towards it: one for the target, two for this ship.</summary>
        private static void Arrow(List<Vector2> all, double x, double y, double w, double h, int heads)
        {
            double px, py, dx, dy;
            if (!Clip.Edge(x, y, w, h, 12.0, out px, out py, out dx, out dy)) return;
            for (int i = 0; i < heads; i++, px -= 7.0 * dx, py -= 7.0 * dy)
            {
                Add(all, px - 9.0 * dx - 7.0 * dy, py - 9.0 * dy + 7.0 * dx, px, py);
                Add(all, px, py, px - 9.0 * dx + 7.0 * dy, py - 9.0 * dy - 7.0 * dx);
            }
        }

        private static void Add(List<Vector2> all, double a, double b, double c, double d)
        {
            all.Add(new Vector2((float)a, (float)b));
            all.Add(new Vector2((float)c, (float)d));
        }

        // ------------------------------------------------------------- the words in the corner

        private static TMPro.TMP_Text words;
        private static float next;

        /// <summary>
        /// While the map looks ahead: how far ahead; how far from the target the ship will be then and how fast it will be moving past it;
        /// and the nearest it comes to it on the way. Distances are to its skin, as Target Data has them.
        /// </summary>
        private static void Say(GUIOrbitDraw gui, Ship ship, Sheet s, double now, double ahead)
        {
            if (ahead <= 0.0) { if (words != null) words.text = ""; return; }
            if (words == null || !words.transform.IsChildOf(PanelOf(gui).transform))
            {
                Transform like = PanelOf(gui).transform.Find("txtRange");
                if (like == null) return;
                GameObject go = UnityEngine.Object.Instantiate(like.gameObject, like.parent, false);
                go.name = "txtFlightPlan";
                RectTransform at = (RectTransform)go.transform;
                at.anchorMin = new Vector2(0.02f, 0.015f);
                at.anchorMax = new Vector2(0.98f, 0.2f);
                at.offsetMin = at.offsetMax = Vector2.zero;
                words = go.GetComponent<TMPro.TMP_Text>();
                words.alignment = TMPro.TextAlignmentOptions.BottomLeft;
                words.enableWordWrapping = false;
                words.enableAutoSizing = false;         // or it would grow to fill its place
                words.fontSize = like.GetComponent<TMPro.TMP_Text>().fontSize;
                words.color = GUIOrbitDraw.clrOrange01;
                words.raycastTarget = false;
                next = 0f;
            }
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.1f;
            string say = "MAP AHEAD  +" + MathUtils.GetTimeUnits((float)ahead, "");
            if (s != null && ReferenceEquals(s.Ship, ship))
            {
                double since = now - s.Start, t = since + ahead, rim = Rim(s);
                Vector2d a, b;
                MapThen.Place us;
                if (Own(ship, ahead, out us) && Place(s, t - 1.0, out a) && Place(s, t, out b))
                {
                    double dx = us.X - b.X, dy = us.Y - b.Y, vx = us.VX - (b.X - a.X), vy = us.VY - (b.Y - a.Y);
                    say += "\n" + Name(gui, s) + "  RNG " + MathUtils.GetDistUnits(Math.Max(0.0, Math.Sqrt(dx * dx + dy * dy) - rim)) + "  VREL " + MathUtils.GetDistUnits(Math.Sqrt(vx * vx + vy * vy)) + "/s";
                }
                Nearest(s, since);
                if (s.Closest >= 0.0)
                    say += "\nCLOSEST " + MathUtils.GetDistUnits(Math.Max(0.0, s.Closest - rim)) + (s.When <= since + 1.0 ? "  NOW" : "  AT +" + MathUtils.GetTimeUnits((float)(s.When - since), ""));
                if (s.Track.Struck) say += "\nAIR OR GROUND" + (s.Track.Reach <= since + 1.0 ? "  NOW" : "  AT +" + MathUtils.GetTimeUnits((float)(s.Track.Reach - since), ""));      // the forecast goes no further
                Back(Skips.Bodies(CrewSim.system), now);
            }
            words.text = say;
        }

        private static string Name(GUIOrbitDraw gui, Sheet s)
        {
            NavPOI poi = GUIOrbitDraw.CrossHairTarget;
            Ship target = s.Mark ?? (poi == null || ReferenceEquals(poi.Ship, s.Ship) ? null : poi.Ship);
            if (target == null) return s.Body == null ? "" : s.Body.strName.ToUpperInvariant();
            ShipDraw d = gui.FindShipDraw(target);
            return d == null || string.IsNullOrEmpty(d.sDisplayRegID) ? "TARGET" : d.sDisplayRegID;
        }

        private static double Rim(Sheet s)
        {
            if (s.Mark != null) return CollisionManager.GetCollisionDistanceAU(s.Ship, s.Mark);
            return s.Body == null ? 0.0 : CollisionManager.GetCollisionDistanceAU(s.Ship, s.Body);
        }

        private static double Gap(Sheet s, double t)
        {
            Track.Point p;
            Vector2d m;
            if (!s.Track.At(t, out p) || !Place(s, t, out m)) return double.MaxValue;
            double dx = p.X - m.X, dy = p.Y - m.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>The nearest the ship comes to the mark on as much of the way as is known: the nearest of its points, then closed in on.</summary>
        private static void Nearest(Sheet s, double since)
        {
            int n = Math.Min(s.From.Count, s.Track.Points.Count);
            if (n < 2 || (s.Looked == n && s.When >= since)) return;
            s.Looked = n;
            int best = -1;
            double least = double.MaxValue;
            for (int i = s.Track.Before(since); i < n; i++)
            {
                double dx = s.Track.Points[i].X - s.From[i].X, dy = s.Track.Points[i].Y - s.From[i].Y, d = dx * dx + dy * dy;
                if (d < least) { least = d; best = i; }
            }
            if (best < 0) return;
            double lo = Math.Max(since, s.Track.Points[Math.Max(0, best - 1)].T), hi = s.Track.Points[Math.Min(n - 1, best + 1)].T;
            for (int i = 0; i < 40 && hi - lo > 0.05; i++)
            {
                double a = lo + (hi - lo) / 3.0, b = hi - (hi - lo) / 3.0;
                if (Gap(s, a) < Gap(s, b)) hi = b; else lo = a;
            }
            s.When = 0.5 * (lo + hi);
            s.Closest = Gap(s, s.When);
            if (s.Closest == double.MaxValue) s.Closest = -1.0;
        }

        private static void Hide() { if (line != null) line.active = false; }

        private static void Drop() { Hide(); shown = null; making = null; if (words != null) words.text = ""; }

        /// <summary>The console is closing and takes every line on its map with it.</summary>
        internal static void Clear()
        {
            if (line != null) try { VectorLine.Destroy(ref line); } catch (Exception) { }
            line = null;
            on = null;
        }

        internal static void Close()
        {
            Clear();
            if (words != null) UnityEngine.Object.Destroy(words.gameObject);
            words = null;
            shown = null;
            making = null;
            MapThen.Close();
        }
    }

    [HarmonyPatch(typeof(GUIOrbitDraw), "DrawSystem")]
    internal static class MapPatch
    {
        private static bool failed;
        internal static bool Failed { get { return failed; } }

        private static void Prefix(GUIOrbitDraw __instance)
        {
            MapThen.Moving(false);
            if (MapThen.Failed) return;
            try { MapThen.Set(__instance); }
            catch (Exception e) { MapThen.Fail(e); }
        }

        // However the drawing ends, the clock and the ships go back.
        private static Exception Finalizer(Exception __exception)
        {
            MapThen.Restore();
            return __exception;
        }

        private static void Postfix(GUIOrbitDraw __instance)
        {
            MapThen.Restore();
            if (failed) return;
            try { MapPath.Draw(__instance); MapThen.Quiet(); }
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
