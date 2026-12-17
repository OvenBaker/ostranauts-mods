using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using Ostranauts.ShipGUIs.Utilities;
using Ostranauts.Ships;
using UnityEngine;
using Vectrosity;

namespace Torchship
{
    /// <summary>
    /// What a qualified pilot at the nav console adds to a torch ship: an entry point above every station that sits inside
    /// a planet's air, to plot to and drop in from, and torch courses that go round the bodies in their way. Without a
    /// pilot at the console (the game's own test: someone at the nav with the Spaceship Operations skill) nothing here
    /// shows or changes anything.
    /// </summary>
    internal static class Pilot
    {
        private const double AU = TorchDrive.MetresPerAU;
        internal const string Suffix = " ENTRY";

        internal static bool EntryOn { get { try { return Plugin.PilotEntry.Value; } catch (Exception) { return false; } } }
        internal static bool AvoidOn { get { try { return Plugin.PilotAvoid.Value; } catch (Exception) { return false; } } }

        /// <summary>A torch ship of the player's, on this mod's drive, with a qualified pilot at its nav console.</summary>
        internal static bool Qualified(Ship ship)
        {
            try { return ship != null && !ship.bDestroyed && TorchSwitch.On && ship.SkilledPilot && TorchDrive.ForShip(ship) != null; }
            catch (Exception) { return false; }
        }

        // ================================================================ entry points

        /// <summary>A point a fixed height over the top of a planet's air data, straight above a station inside the air, turning with it.</summary>
        internal sealed class EntryMarker : IStellarObject
        {
            public string strID { get; set; }
            public ShipSitu objSS { get { return Situ; } }
            public string strLoot { get; set; }
            public int MapID { get; set; }
            internal ShipSitu Situ;
            internal string Station, Body;
            internal double RadiusAU;
            internal VectorLine Line;
        }

        private static readonly Dictionary<string, EntryMarker> Markers = new Dictionary<string, EntryMarker>();
        private static readonly ConditionalWeakTable<ShipSitu, EntryMarker> Tags = new ConditionalWeakTable<ShipSitu, EntryMarker>();
        private static float _refreshedAt = -999f;
        private static double _heightKm = double.NaN;

        /// <summary>Finds the stations inside air and lays an entry point over each. Cheap enough to run every few seconds; nothing is saved.</summary>
        private static void Refresh()
        {
            float now = Time.realtimeSinceStartup;
            double height = Math.Max(0.0, Math.Min(5000.0, (double)Plugin.PilotEntryKm.Value));
            if (now - _refreshedAt < 3f && height == _heightKm) return;
            _refreshedAt = now; _heightKm = height;
            if (CrewSim.system == null) return;
            double epoch = StarSystem.fEpoch;
            HashSet<string> live = new HashSet<string>();
            Dictionary<BodyOrbit, BodyOrbit> copies = new Dictionary<BodyOrbit, BodyOrbit>();
            foreach (Ship station in CrewSim.system.GetStations(false))
            {
                try
                {
                    if (station == null || station.bDestroyed || station.HideFromSystem || string.IsNullOrEmpty(station.strRegID)) continue;
                    BodyOrbit own = CrewSim.system.GetBO(station.strRegID);
                    BodyOrbit planet = own == null ? null : own.boParent;
                    double top = AirTopKm(planet);
                    if (!(top > 0.0)) continue;
                    BodyOrbit oc = own.CreatePredictionCopy(copies), pc = planet.CreatePredictionCopy(copies);
                    oc.UpdateTime(epoch, true, false);
                    double rx = oc.dXReal - pc.dXReal, ry = oc.dYReal - pc.dYReal, r = Math.Sqrt(rx * rx + ry * ry);
                    if (!(r > 0.0) || r * AU / 1000.0 >= top) continue;
                    oc.UpdateTime(epoch + 60.0, true, false);
                    double qx = oc.dXReal - pc.dXReal, qy = oc.dYReal - pc.dYReal;
                    double w = Math.Atan2(rx * qy - ry * qx, rx * qx + ry * qy) / 60.0;      // the station's turn about the planet's centre, radians a second
                    double rm = (top + height) * 1000.0 / AU;
                    EntryMarker m;
                    if (!Markers.TryGetValue(station.strRegID, out m))
                    {
                        m = new EntryMarker { strID = station.strRegID + Suffix, Station = station.strRegID, strLoot = "", MapID = 0 };
                        m.Situ = new ShipSitu(false);
                        Markers[station.strRegID] = m;
                    }
                    ShipSitu s = m.Situ;
                    s.bIsBO = false; s.bOrbitLocked = false; s.bBOLocked = true;
                    s.strBOPORShip = planet.strName;
                    s.boReference = null;
                    s.vBOOffsetx = rx / r * rm; s.vBOOffsety = ry / r * rm;
                    s.fOrbitW = w; s.fOrbitTimeLast = epoch;
                    s.fRot = 0f; s.fW = 0f; s.fA = 0f;
                    s.Size = 0;
                    s.UpdateTime(epoch, true);
                    m.Body = planet.strName; m.RadiusAU = rm;
                    live.Add(station.strRegID);
                }
                catch (Exception e) { Report.Once("Entry point for a station could not be laid", e); }
            }
            List<string> gone = new List<string>();
            foreach (string key in Markers.Keys) if (!live.Contains(key)) gone.Add(key);
            foreach (string key in gone) { Hide(Markers[key]); Markers.Remove(key); }
        }

        /// <summary>The top of a body's air data, as a distance from its centre in km; 0 for none.</summary>
        internal static double AirTopKm(BodyOrbit bo)
        {
            if (bo == null || bo.aAtmospheres == null) return 0.0;
            double top = 0.0;
            foreach (JsonAtmosphere a in bo.aAtmospheres) if (a != null) top = Math.Max(top, a.fMaxAltitude);
            return top;
        }

        private static void Hide(EntryMarker m)
        {
            try { if (m.Line != null) m.Line.active = false; } catch (Exception) { }
        }

        private static void HideAll()
        {
            foreach (EntryMarker m in Markers.Values) Hide(m);
        }

        private static bool Showing(Ship ship) { return EntryOn && Qualified(ship); }

        // ---------------------------------------------------------------- the map

        private static AccessTools.FieldRef<GUIOrbitDraw, GameObject> _panel;
        private static Func<GUIOrbitDraw, Ship> _navShip;
        private static Action<GUIOrbitDraw, NavPOI> _lock;
        private static GUIOrbitDraw _drawnOn;

        private static Ship NavShip(GUIOrbitDraw map)
        {
            try { return map == null || _navShip == null ? null : _navShip(map); } catch (Exception) { return null; }
        }

        /// <summary>After the map is drawn: each entry point as a diamond in the stations' colour, a fixed size on screen.</summary>
        private static void DrawPost(GUIOrbitDraw __instance)
        {
            try
            {
                Ship ship = NavShip(__instance);
                if (!Showing(ship))
                {
                    HideAll();
                    LetGo();
                    return;
                }
                Refresh();
                if (!ReferenceEquals(_drawnOn, __instance))
                {
                    foreach (EntryMarker m in Markers.Values) m.Line = null;      // the old map's lines went with its panel
                    _drawnOn = __instance;
                }
                double ox, oy, ux, uy;
                __instance.SolarToCanvas(0.0, 0.0, out ox, out oy);
                __instance.SolarToCanvas(1.0, 0.0, out ux, out uy);
                double perAU = Math.Sqrt((ux - ox) * (ux - ox) + (uy - oy) * (uy - oy));
                if (!(perAU > 0.0)) return;
                float scale = (float)(5.0 / perAU);
                GameObject panel = _panel == null ? null : _panel(__instance);
                foreach (EntryMarker m in Markers.Values)
                {
                    m.Situ.UpdateTime(StarSystem.fEpoch, true);
                    if (m.Line == null)
                    {
                        if (panel == null) continue;
                        m.Line = NavIcon.SetupVectorLine(m.strID, GUIOrbitDraw.clrWhite01, panel, NavIcon.Diamond(1f));
                    }
                    if (!m.Line.active) m.Line.active = true;
                    __instance.DrawVectorLine(m.Line, m.Situ.vPosx, m.Situ.vPosy, 0f, scale);
                }
            }
            catch (Exception e) { Report.Once("Entry points could not be drawn", e); }
        }

        /// <summary>With no pilot at the console an entry point held in the crosshair becomes a plain point where it stood, as a ship lost from the sensors does.</summary>
        private static void LetGo()
        {
            NavPOI t = GUIOrbitDraw.CrossHairTarget;
            if (t == null || !(t.stellarObj is EntryMarker)) return;
            double sx, sy;
            t.GetSXY(out sx, out sy);
            GUIOrbitDraw.CrossHairTarget = new NavPOI(sx, sy);
        }

        /// <summary>A click on the map: an entry point within reach is taken over a body, a cloud or an empty point, and over a ship further from the click.</summary>
        private static void PickPost(GUIOrbitDraw __instance, Vector2 canvasPos, float radius, ref NavPOI __result)
        {
            try
            {
                if (Markers.Count == 0 || !Showing(NavShip(__instance))) return;
                EntryMarker best = null;
                double bestD = radius;
                foreach (EntryMarker m in Markers.Values)
                {
                    double cx, cy;
                    m.Situ.UpdateTime(StarSystem.fEpoch, true);
                    __instance.SolarToCanvas(m.Situ.vPosx, m.Situ.vPosy, out cx, out cy);
                    double d = Math.Sqrt((cx - canvasPos.x) * (cx - canvasPos.x) + (cy - canvasPos.y) * (cy - canvasPos.y));
                    if (d < bestD) { bestD = d; best = m; }
                }
                if (best == null) return;
                if (__result != null && __result.Ship != null && __result.Ship.objSS != null)
                {
                    double sx, sy, cx, cy;
                    __result.GetSXY(out sx, out sy);
                    __instance.SolarToCanvas(sx, sy, out cx, out cy);
                    if (Math.Sqrt((cx - canvasPos.x) * (cx - canvasPos.x) + (cy - canvasPos.y) * (cy - canvasPos.y)) <= bestD) return;
                }
                __result = Target(best);
            }
            catch (Exception e) { Report.Once("Entry point selection failed", e); }
        }

        private static NavPOI Target(EntryMarker m)
        {
            NavPOI poi = new NavPOI(m.Situ.vPosx, m.Situ.vPosy);
            poi.stellarObj = m;
            return poi;
        }

        /// <summary>Reopening the console with an entry point in the crosshair: the game looks for it among the asteroid fields and wrecks and does not find it.</summary>
        private static void ReopenPost(GUIOrbitDraw __instance, string regID)
        {
            try
            {
                if (string.IsNullOrEmpty(regID) || !regID.EndsWith(Suffix) || _lock == null) return;
                if (!Showing(NavShip(__instance))) return;
                _refreshedAt = -999f;
                Refresh();
                EntryMarker m;
                if (Markers.TryGetValue(regID.Substring(0, regID.Length - Suffix.Length), out m)) _lock(__instance, Target(m));
            }
            catch (Exception e) { Report.Once("Entry point could not be put back in the crosshair", e); }
        }

        /// <summary>The target panel: the entry point's name, as a ship's or a body's is shown. The game would look for it on its sensors.</summary>
        private static bool TargetLinesPre(NavModTargetData __instance)
        {
            try
            {
                EntryMarker m = GUIOrbitDraw.CrossHairTarget == null ? null : GUIOrbitDraw.CrossHairTarget.stellarObj as EntryMarker;
                if (m == null || _addLine == null) return true;
                _addLine.Invoke(__instance, new object[] { "I: ", m.strID });
                return false;
            }
            catch (Exception) { return true; }
        }

        private static MethodInfo _addLine;

        /// <summary>An entry point is not something to moor to.</summary>
        private static bool CanMoorPre(ref bool __result)
        {
            if (GUIOrbitDraw.CrossHairTarget != null && GUIOrbitDraw.CrossHairTarget.stellarObj is EntryMarker) { __result = false; return false; }
            return true;
        }

        private static void MoorTextPost(NavModMooringControl __instance)
        {
            try
            {
                if (GUIOrbitDraw.CrossHairTarget == null || !(GUIOrbitDraw.CrossHairTarget.stellarObj is EntryMarker)) return;
                TMPro.TMP_Text t = Traverse.Create(__instance).Field("txtTargetStatus").GetValue<TMPro.TMP_Text>();
                if (t != null) t.text = "-";
            }
            catch (Exception) { }
        }

        // ---------------------------------------------------------------- plotting to an entry point

        private static Ship _plotting;

        private static AccessTools.FieldRef<NavModBase, CondOwner> _console;

        private static void PlotPre(NavModCoursePlot __instance)
        {
            try
            {
                CondOwner co = __instance == null || _console == null ? null : _console(__instance);
                _plotting = co == null ? null : co.ship;
            }
            catch (Exception) { _plotting = null; }
        }

        private static void PlotFinal() { _plotting = null; }

        /// <summary>
        /// The course plot makes its destination a fixed point where the crosshair stands. For an entry point it is the entry
        /// point itself instead: a point locked to the planet that turns with it, as the game's own docking targets are, so the
        /// plot meets it where it will be and the autopilot hands over beside it. It is also what the ship keeps as its target.
        /// </summary>
        private static void NavPointPre(object __instance, ref ShipSitu target)
        {
            try
            {
                Ship ship = _plotting;
                if (ship == null || target == null || !ReferenceEquals(target, ship.shipSituTarget) || ship.shipScanTarget != null) return;
                if (!ReferenceEquals(TorchDrive.ShipOf(__instance), ship) || !Showing(ship)) return;
                EntryMarker m = GUIOrbitDraw.CrossHairTarget == null ? null : GUIOrbitDraw.CrossHairTarget.stellarObj as EntryMarker;
                if (m == null) return;
                ShipSitu s = new ShipSitu(m.Situ, false);
                s.UpdateTime(StarSystem.fEpoch, true);
                Tags.Remove(s);
                Tags.Add(s, m);
                ship.shipSituTarget = s;
                target = s;
            }
            catch (Exception e) { Report.Once("Entry point could not be made the course's destination", e); }
        }

        /// <summary>
        /// For a torch course to an entry point: the destination is the entry point itself, at the time the plot arrives, not the
        /// game's stopping point 300 km short of it on the line from where the ship started (which, coming from the far side of the
        /// planet, lies inside the air or the planet). Moved straight up, 50 km at a time, if it lies within a station's no-wake zone
        /// while the no-wake lock is on (Mars's ground stations are 258 km below theirs: those courses end at 3,700 km).
        /// Null for any other course.
        /// </summary>
        internal static NavDataPoint EntryEnd(Ship ship, NavDataPoint given, double when)
        {
            try
            {
                EntryMarker m;
                ShipSitu target = ship == null ? null : ship.shipSituTarget;
                if (target == null || given == null || !Tags.TryGetValue(target, out m)) return null;
                ShipSitu s = new ShipSitu(target, false);
                s.UpdateTime(when, true);
                bool locks = true;
                try { locks = Plugin.TorchNoWake.Value; } catch (Exception) { }
                for (int i = 0; locks && i < 12 && InNoWake(s.vPosx, s.vPosy, when); i++)
                {
                    double r = Math.Sqrt(s.vBOOffsetx * s.vBOOffsetx + s.vBOOffsety * s.vBOOffsety);
                    if (!(r > 0.0)) break;
                    double up = (r + 50000.0 / AU) / r;
                    s.vBOOffsetx *= up; s.vBOOffsety *= up;
                    s.UpdateTime(when, true);
                }
                return new NavDataPoint(given.ArrivalTime, s);
            }
            catch (Exception e) { Report.Once("Entry point course end failed; the game's stopping point was used", e); return null; }
        }

        /// <summary>
        /// The game's own no-wake test (within 300 km of a full station), made on copies of the stations' orbits: the game's test
        /// moves every station it looks at to the time asked, and a plot looks hours ahead.
        /// </summary>
        private static bool InNoWake(double x, double y, double when)
        {
            Dictionary<BodyOrbit, BodyOrbit> copies = new Dictionary<BodyOrbit, BodyOrbit>();
            foreach (Ship st in CrewSim.system.GetStations(false))
            {
                if (st == null || st.IsNotAFullStation || st.objSS == null) continue;
                BodyOrbit bo = string.IsNullOrEmpty(st.objSS.strBOPORShip) ? null : CrewSim.system.GetBO(st.objSS.strBOPORShip);
                double sx, sy;
                if (bo != null && (st.objSS.bIsBO || st.objSS.bBOLocked || st.objSS.bOrbitLocked))
                {
                    BodyOrbit c = bo.CreatePredictionCopy(copies);
                    c.UpdateTime(when, true, false);
                    double ox, oy;
                    st.objSS.GetBOOffsetPrediction(when, out ox, out oy);
                    sx = c.dXReal + ox; sy = c.dYReal + oy;
                }
                else { sx = st.objSS.vPosx; sy = st.objSS.vPosy; }
                double dx = sx - x, dy = sy - y;
                if (Math.Sqrt(dx * dx + dy * dy) < 2.0053760181326652E-06) return true;
            }
            return false;
        }

        // ================================================================ courses round bodies

        /// <summary>The bodies a course is checked against, for one plot: copies of the game's orbits, so looking ahead moves nothing in the game.</summary>
        internal sealed class Plot
        {
            internal readonly List<Obstacle> Bodies = new List<Obstacle>();
            internal readonly Dictionary<string, double[]> Sides = new Dictionary<string, double[]>();
            internal readonly Dictionary<Obstacle, double> ParentReach = new Dictionary<Obstacle, double>();
            internal string Summary;             // what the last pass of the plot did round bodies, for the trace
            internal NavData SummaryRoute;

            /// <summary>Each body's limit for a course from (ox, oy) at t0 to (dx, dy) at t1, in metres.</summary>
            internal void SetLimits(double ox, double oy, double t0, double dx, double dy, double t1)
            {
                double share = 0.98;
                foreach (Obstacle o in Bodies)
                {
                    double ax, ay, bx, by;
                    o.Where(t0, out ax, out ay);
                    o.Where(t1, out bx, out by);
                    double od = Math.Sqrt((ox - ax) * (ox - ax) + (oy - ay) * (oy - ay));
                    double dd = Math.Sqrt((dx - bx) * (dx - bx) + (dy - by) * (dy - by));
                    o.Limit = KeepOut.Lowered(o.KeepOut, o.Solid, od, dd, share);
                    double reach;
                    if (ParentReach.TryGetValue(o, out reach)) o.Reach = reach + o.Limit;
                }
            }
        }

        private static Plot _plot;
        private static int _depth;
        private static readonly ConditionalWeakTable<NavData, object> Checked = new ConditionalWeakTable<NavData, object>();

        /// <summary>The bodies for the plot under way, built the first time a part of it asks.</summary>
        internal static Plot Current()
        {
            if (_plot != null) return _plot;
            _plot = Build();
            return _plot;
        }

        private static Plot Build()
        {
            Plot p = new Plot();
            if (CrewSim.system == null || CrewSim.system.aBOs == null) return p;
            double margin = Math.Max(0.0, (double)Plugin.PilotMargin.Value);
            double sunAU = Math.Max(0.0, (double)Plugin.PilotSunAU.Value);
            Dictionary<BodyOrbit, BodyOrbit> copies = new Dictionary<BodyOrbit, BodyOrbit>();
            Dictionary<BodyOrbit, Obstacle> made = new Dictionary<BodyOrbit, Obstacle>();
            foreach (BodyOrbit bo in CrewSim.system.aBOs.Values)
            {
                if (bo == null || bo.IsPlaceholder() || bo.IsAsteroidField || bo.IsShipOrbit()) continue;
                BodyOrbit copy = bo.CreatePredictionCopy(copies);
                double solid = bo.fRadius * AU;
                double keep = Math.Max(solid, AirTopKm(bo) * 1000.0) * (1.0 + margin);
                if (bo.boParent == null) keep = Math.Max(sunAU * AU, solid);
                Obstacle o = new Obstacle { Name = bo.strName, Solid = solid, KeepOut = keep, Limit = keep };
                o.Where = (double t, out double x, out double y) => { copy.UpdateTime(t, true, false); x = copy.dXReal * AU; y = copy.dYReal * AU; };
                if (bo.boParent != null && bo.fPeriod > 0.0) o.Step = Math.Abs(bo.fPeriod) / 16.0;
                made[bo] = o;
                p.Bodies.Add(o);
            }
            foreach (KeyValuePair<BodyOrbit, Obstacle> kv in made)
            {
                BodyOrbit parent = kv.Key.boParent;
                Obstacle po;
                if (parent == null || parent.boParent == null || !made.TryGetValue(parent, out po)) continue;      // the Sun's own planets are looked at whole
                kv.Value.Parent = po;
                double far = Math.Max(kv.Key.fAph, kv.Key.fPerh) * AU * 1.01;
                p.ParentReach[kv.Value] = far;
                kv.Value.Reach = far + kv.Value.Limit;
            }
            return p;
        }

        private static void PlanPre() { _depth++; }

        /// <summary>
        /// The whole plot is done: with a pilot at the console, a torch course this mod plotted that still goes inside a body's
        /// limit (no way round was found) is not given. The game shows its own "no plot" warning, as for any course the drive
        /// cannot plot.
        /// </summary>
        private static void PlanPost(object __instance, ref NavData __result)
        {
            if (_depth != 1 || __result == null) return;
            try
            {
                object mark;
                if (!Checked.TryGetValue(__result, out mark)) return;
                Ship ship = TorchDrive.ShipOf(__instance);
                if (_plot != null && _plot.Summary != null && (_plot.SummaryRoute == null || ReferenceEquals(_plot.SummaryRoute, __result))) TorchTrace.Note(_plot.Summary, ship);
                List<NavDataPoint> pts = __result.GetNavDataPoints();
                if (pts == null || pts.Count < 2) return;
                List<RailPoint> rails = RailsOf(pts);
                Plot plot = Current();
                RailPoint a = rails[0], b = rails[rails.Count - 1];
                plot.SetLimits(a.X, a.Y, a.T, b.X, b.Y, b.T);
                Approach hit = KeepOut.First(rails, plot.Bodies);
                if (!hit.Found) return;
                Obstacle o = plot.Bodies[hit.Body];
                TorchTrace.Note("AVOID no_course body=" + o.Name + " at_ep=" + F(hit.T) + " closest_km=" + F(hit.Distance / 1000.0) + " limit_km=" + F(o.Limit / 1000.0)
                    + " keepout_km=" + F(o.KeepOut / 1000.0) + " -> the plot is refused", ship);
                __result = null;
            }
            catch (Exception e) { Report.Once("Final course check failed; the course was left as plotted", e); }
        }

        private static void PlanFinal()
        {
            if (--_depth > 0) return;
            _depth = 0;
            _plot = null;
        }

        internal static void MarkChecked(NavData route) { if (route != null) { Checked.Remove(route); Checked.Add(route, null); } }

        internal static List<RailPoint> RailsOf(List<NavDataPoint> pts)
        {
            List<RailPoint> rails = new List<RailPoint>(pts.Count);
            foreach (NavDataPoint p in pts)
                rails.Add(new RailPoint(p.ArrivalTime, p.ObjSS.vPosx * AU, p.ObjSS.vPosy * AU, p.ObjSS.vVelX * AU, p.ObjSS.vVelY * AU));
            return rails;
        }

        internal static string F(double v) { return v.ToString("G7", System.Globalization.CultureInfo.InvariantCulture); }

        // ================================================================ fitting

        internal static void Install(Harmony h)
        {
            try
            {
                Type path = AccessTools.TypeByName("Ostranauts.Ships.Commands.FlyToPath");
                MethodInfo plan = path == null ? null : AccessTools.Method(path, "PlanTrip4");
                if (plan != null)
                {
                    HarmonyMethod post = new HarmonyMethod(typeof(Pilot).GetMethod("PlanPost", BindingFlags.Static | BindingFlags.NonPublic));
                    post.priority = Priority.First;      // before the drive bills the course and the trace writes it down
                    h.Patch(plan, prefix: Hm("PlanPre"), postfix: post, finalizer: Hm("PlanFinal"));
                }
                else Plugin.Log.LogWarning("The pilot's course check could not be fitted; courses are plotted as the drive plots them.");

                MethodInfo point = path == null ? null : AccessTools.Method(path, "CreateNavPointStatic");
                MethodInfo plot = AccessTools.Method(typeof(NavModCoursePlot), "PlanTrip");
                _console = AccessTools.FieldRefAccess<NavModBase, CondOwner>("COSelf");
                if (point != null && plot != null)
                {
                    h.Patch(plot, prefix: Hm("PlotPre"), finalizer: Hm("PlotFinal"));
                    h.Patch(point, prefix: Hm("NavPointPre"));
                }
                else Plugin.Log.LogWarning("Entry points could not be fitted to the course plot.");

                _panel = AccessTools.FieldRefAccess<GUIOrbitDraw, GameObject>("goOrbitPanel");
                MethodInfo navShip = AccessTools.Method(typeof(GUIOrbitDraw), "GetNavStationShip");
                if (navShip != null) _navShip = (Func<GUIOrbitDraw, Ship>)Delegate.CreateDelegate(typeof(Func<GUIOrbitDraw, Ship>), navShip);
                MethodInfo lockTo = AccessTools.Method(typeof(GUIOrbitDraw), "LockTarget", new[] { typeof(NavPOI) });
                if (lockTo != null) _lock = (Action<GUIOrbitDraw, NavPOI>)Delegate.CreateDelegate(typeof(Action<GUIOrbitDraw, NavPOI>), lockTo);
                MethodInfo draw = AccessTools.Method(typeof(GUIOrbitDraw), "DrawSystem");
                MethodInfo pick = AccessTools.Method(typeof(GUIOrbitDraw), "FindNearestNavPOI");
                MethodInfo reopen = AccessTools.Method(typeof(GUIOrbitDraw), "LockStellarObjectDelayed");
                if (draw != null && pick != null && _navShip != null)
                {
                    h.Patch(draw, postfix: Hm("DrawPost"));
                    h.Patch(pick, postfix: Hm("PickPost"));
                    if (reopen != null) h.Patch(reopen, postfix: Hm("ReopenPost"));
                }
                else Plugin.Log.LogWarning("Entry points could not be fitted to the nav map.");
                _addLine = AccessTools.Method(typeof(NavModTargetData), "AddLine", new[] { typeof(string), typeof(string) });
                MethodInfo lines = AccessTools.Method(typeof(NavModTargetData), "SetStringsStellarObject");
                if (lines != null) h.Patch(lines, prefix: Hm("TargetLinesPre"));
                MethodInfo moor = AccessTools.Method(typeof(NavModMooringControl), "CanMoor");
                if (moor != null) h.Patch(moor, prefix: Hm("CanMoorPre"));
                MethodInfo moorText = AccessTools.Method(typeof(NavModMooringControl), "UpdateText");
                if (moorText != null) h.Patch(moorText, postfix: Hm("MoorTextPost"));
            }
            catch (Exception e) { Report.Once("The pilot's nav additions could not be fitted", e); }
        }

        private static HarmonyMethod Hm(string name) { return new HarmonyMethod(typeof(Pilot).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)); }
    }
}
