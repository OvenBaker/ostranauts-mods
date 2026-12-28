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
    /// What a qualified pilot at the nav console adds to a torch ship: entry points beside every station that sits inside
    /// a planet's air, to plot to and drop in from, and torch courses that go round the bodies in their way. Without a
    /// pilot at the console (the game's own test: someone at the nav with the Spaceship Operations skill) nothing here
    /// shows or changes anything.
    /// </summary>
    internal static class Pilot
    {
        private const double AU = TorchDrive.MetresPerAU;
        private const double NoWakeM = 2.0053760181326652E-06 * AU;      // the game's no-wake distance, 300 km

        internal static bool EntryOn { get { try { return Plugin.PilotEntry.Value; } catch (Exception) { return false; } } }
        internal static bool AvoidOn { get { try { return Plugin.PilotAvoid.Value; } catch (Exception) { return false; } } }

        /// <summary>A torch ship of the player's, on this mod's drive, with a qualified pilot at its nav console.</summary>
        internal static bool Qualified(Ship ship)
        {
            try { return ship != null && !ship.bDestroyed && TorchSwitch.On && ship.SkilledPilot && TorchDrive.ForShip(ship) != null; }
            catch (Exception) { return false; }
        }

        // ================================================================ entry points

        /// <summary>A point over the top of a planet's air: straight above a station inside the air and out of every no-wake zone, or with Ad Aspera's real heights low down beside it, just outside its zone (EntrySpots). It turns with the planet.</summary>
        internal sealed class EntryMarker : IStellarObject
        {
            public string strID { get; set; }
            public ShipSitu objSS { get { return Situ; } }
            public string strLoot { get; set; }
            public int MapID { get; set; }
            internal ShipSitu Situ;
            internal string Body;
            internal VectorLine Line;
        }

        private static readonly Dictionary<string, EntryMarker> Markers = new Dictionary<string, EntryMarker>();
        private static readonly ConditionalWeakTable<ShipSitu, EntryMarker> Tags = new ConditionalWeakTable<ShipSitu, EntryMarker>();
        private static float _refreshedAt = -999f;
        private static double _heightKm = double.NaN;

        /// <summary>A station as seen from the body it circles or stands on, on copies of their orbits; null for one that has none.</summary>
        private static EntryStation StationAt(Ship station, double epoch, Dictionary<BodyOrbit, BodyOrbit> copies, out BodyOrbit planet)
        {
            planet = null;
            if (station == null || station.bDestroyed || string.IsNullOrEmpty(station.strRegID)) return null;
            BodyOrbit own = CrewSim.system.GetBO(station.strRegID);
            planet = own == null ? null : own.boParent;
            if (planet == null) return null;
            BodyOrbit oc = own.CreatePredictionCopy(copies), pc = planet.CreatePredictionCopy(copies);
            oc.UpdateTime(epoch, true, false);
            pc.UpdateTime(epoch, true, false);      // a station copied when it was already at this time leaves its planet where the last one asked about put it
            double rx = oc.dXReal - pc.dXReal, ry = oc.dYReal - pc.dYReal, r = Math.Sqrt(rx * rx + ry * ry);
            if (!(r > 0.0)) return null;
            oc.UpdateTime(epoch + 60.0, true, false);
            double qx = oc.dXReal - pc.dXReal, qy = oc.dYReal - pc.dYReal;
            return new EntryStation
            {
                Name = station.strRegID, Bearing = Math.Atan2(ry, rx), R = r * AU,
                W = Math.Atan2(rx * qy - ry * qx, rx * qx + ry * qy) / 60.0, NoWake = !station.IsNotAFullStation
            };
        }

        /// <summary>Finds the stations inside air and lays the entry points beside each. Cheap enough to run every few seconds; nothing is saved.</summary>
        private static void Refresh()
        {
            float now = Time.realtimeSinceStartup;
            double height = Math.Max(0.0, Math.Min(5000.0, (double)Plugin.PilotEntryKm.Value));
            double overReal = Math.Max(0.0, Math.Min(5000.0, (double)Plugin.PilotEntryRealKm.Value));
            if (now - _refreshedAt < 3f && height == _heightKm) return;
            _refreshedAt = now; _heightKm = height;
            if (CrewSim.system == null) return;
            double epoch = StarSystem.fEpoch;
            HashSet<string> live = new HashSet<string>();
            Dictionary<BodyOrbit, BodyOrbit> copies = new Dictionary<BodyOrbit, BodyOrbit>();
            Dictionary<BodyOrbit, List<EntryStation>> inAir = new Dictionary<BodyOrbit, List<EntryStation>>(), all = new Dictionary<BodyOrbit, List<EntryStation>>();
            foreach (Ship station in CrewSim.system.GetStations(false))
            {
                try
                {
                    BodyOrbit planet;
                    EntryStation e = StationAt(station, epoch, copies, out planet);
                    double top = AirTopKm(planet);
                    if (e == null || !(top > 0.0)) continue;
                    List<EntryStation> there;
                    if (!all.TryGetValue(planet, out there)) all[planet] = there = new List<EntryStation>();
                    there.Add(e);
                    if (station.HideFromSystem || e.R / 1000.0 >= top) continue;
                    if (!inAir.TryGetValue(planet, out there)) inAir[planet] = there = new List<EntryStation>();
                    there.Add(e);
                }
                catch (Exception e) { Report.Once("A station could not be given entry points", e); }
            }
            foreach (KeyValuePair<BodyOrbit, List<EntryStation>> kv in inAir)
            {
                BodyOrbit planet = kv.Key;
                bool real = AdAspera.AirTop.Km(planet) > 0.0;
                double least = (AirTopKm(planet) + (real ? overReal : height)) * 1000.0, clear = NoWakeM + (real ? 5000.0 : 50000.0);      // straight above a zone the ship falls into it as soon as it arrives: 50 km give the pilot a few minutes
                foreach (EntrySpot spot in EntrySpots.Place(kv.Value, least, real ? clear : 0.0, 60000.0))
                {
                    double r = real ? least : EntrySpots.Raise(spot, least, all[planet], clear);
                    EntryMarker m;
                    if (!Markers.TryGetValue(spot.Name, out m))
                    {
                        m = new EntryMarker { strID = spot.Name, strLoot = "", MapID = 0 };
                        m.Situ = new ShipSitu(false);
                        Markers[spot.Name] = m;
                    }
                    ShipSitu s = m.Situ;
                    s.bIsBO = false; s.bOrbitLocked = false; s.bBOLocked = true;
                    s.strBOPORShip = planet.strName;
                    s.boReference = null;
                    s.vBOOffsetx = Math.Cos(spot.Bearing) * r / AU; s.vBOOffsety = Math.Sin(spot.Bearing) * r / AU;
                    s.fOrbitW = spot.W; s.fOrbitTimeLast = epoch;
                    s.fRot = 0f; s.fW = 0f; s.fA = 0f;
                    s.Size = 0;
                    s.UpdateTime(epoch, true);
                    m.Body = planet.strName;
                    live.Add(spot.Name);
                }
            }
            List<string> gone = new List<string>();
            foreach (string key in Markers.Keys) if (!live.Contains(key)) gone.Add(key);
            foreach (string key in gone) { Drop(Markers[key]); Markers.Remove(key); }
        }

        /// <summary>The top of a body's air, as a distance from its centre in km; 0 for none. Ad Aspera's real air where it has it, else the top of the game's table.</summary>
        internal static double AirTopKm(BodyOrbit bo)
        {
            if (bo == null || bo.aAtmospheres == null) return 0.0;
            double real = AdAspera.AirTop.Km(bo);
            if (real > 0.0) return real;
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

        /// <summary>
        /// Takes a diamond's line off the map for good. The map is drawn on a panel the game keeps for as long as it runs,
        /// not one that goes with the console: a line left on it stays, at the place it was last drawn, over every map shown
        /// after (the game destroys each of its own lines when the console closes, for the same reason).
        /// </summary>
        private static void Drop(EntryMarker m)
        {
            try { if (m.Line != null) m.Line.active = false; } catch (Exception) { }
            try { VectorLine.Destroy(ref m.Line); } catch (Exception) { }
            m.Line = null;
        }

        private static void DropAll()
        {
            foreach (EntryMarker m in Markers.Values) Drop(m);
        }

        private static bool Showing(Ship ship) { return EntryOn && Qualified(ship); }

        // ---------------------------------------------------------------- the map

        private static AccessTools.FieldRef<GUIOrbitDraw, GameObject> _panel;
        private static Func<GUIOrbitDraw, Ship> _navShip;
        private static Action<GUIOrbitDraw, NavPOI> _lock;
        private static GUIOrbitDraw _drawnOn;
        private static GameObject _drawnOnPanel;

        private static Ship NavShip(GUIOrbitDraw map)
        {
            try { return map == null || _navShip == null ? null : _navShip(map); } catch (Exception) { return null; }
        }

        /// <summary>
        /// After the map is drawn: each entry point as a diamond in the stations' colour, a fixed size on screen, drawn by the
        /// game's own line drawer where the point is now, as the stations are. Every frame a diamond is either drawn afresh or
        /// hidden: never left standing where an earlier frame put it.
        /// </summary>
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
                GameObject panel = _panel == null ? null : _panel(__instance);
                if (!ReferenceEquals(_drawnOn, __instance) || !ReferenceEquals(_drawnOnPanel, panel))
                {
                    DropAll();      // lines from an earlier console (or panel) would stay where they were last drawn
                    _drawnOn = __instance;
                    _drawnOnPanel = panel;
                }
                double ox, oy, ux, uy;
                float scale;
                __instance.SolarToCanvas(0.0, 0.0, out ox, out oy);
                __instance.SolarToCanvas(1.0, 0.0, out ux, out uy);
                if (panel == null || !MapMark.Scale(ox, oy, ux, uy, MapMark.Pixels, out scale))
                {
                    HideAll();
                    return;
                }
                foreach (EntryMarker m in Markers.Values)
                {
                    try
                    {
                        m.Situ.UpdateTime(StarSystem.fEpoch, true);
                        if (!MapMark.Finite(m.Situ.vPosx, m.Situ.vPosy)) { Hide(m); continue; }
                        if (m.Line == null) m.Line = NavIcon.SetupVectorLine(m.strID, GUIOrbitDraw.clrWhite01, panel, NavIcon.Diamond(1f));
                        if (!m.Line.active) m.Line.active = true;
                        __instance.DrawVectorLine(m.Line, m.Situ.vPosx, m.Situ.vPosy, 0f, scale);
                    }
                    catch (Exception e) { Hide(m); Report.Once("An entry point could not be drawn", e); }
                }
            }
            catch (Exception e) { HideAll(); Report.Once("Entry points could not be drawn", e); }
        }

        /// <summary>
        /// The console is closing: the game destroys every line it drew on the map's panel, which it keeps for the next
        /// console. The diamonds go with them; the next map makes its own.
        /// </summary>
        private static void ClosePre()
        {
            try { DropAll(); } catch (Exception) { }
            _drawnOn = null;
            _drawnOnPanel = null;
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
                    if (!MapMark.Finite(m.Situ.vPosx, m.Situ.vPosy)) continue;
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
                if (string.IsNullOrEmpty(regID) || regID.IndexOf(EntrySpots.Word, StringComparison.Ordinal) < 0 || _lock == null) return;
                if (!Showing(NavShip(__instance))) return;
                _refreshedAt = -999f;
                Refresh();
                EntryMarker m;
                if (Markers.TryGetValue(regID, out m)) _lock(__instance, Target(m));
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
        /// while the no-wake lock is on: an entry point is laid outside them, but another station may be passing.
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
                if (locks && _depth > 0 && AdAspera.AirTop.Km(CrewSim.system.GetBO(m.Body)) > 0.0) LayZones(m.Body, when);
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
        /// For a course to an entry point, with the no-wake lock on: the zones of the stations round that planet become walls. The
        /// torch would be cut in any of them, and a ship cut off half way through its braking falls on past the point.
        /// </summary>
        private static void LayZones(string body, double when)
        {
            Obstacle o = null;
            foreach (Obstacle b in Current().Bodies) if (b.Name == body) o = b;
            if (o == null) return;
            List<Zone> zones = new List<Zone>();
            Dictionary<BodyOrbit, BodyOrbit> copies = new Dictionary<BodyOrbit, BodyOrbit>();
            foreach (Ship station in CrewSim.system.GetStations(false))
            {
                BodyOrbit planet;
                EntryStation e = StationAt(station, when, copies, out planet);
                if (e == null || !e.NoWake || planet.strName != body || e.R - NoWakeM > o.KeepOut) continue;
                zones.Add(new Zone { T = when, Bearing = e.Bearing, W = e.W, R = e.R, Radius = NoWakeM + 1000.0 });
            }
            o.Zones = zones.Count > 0 ? zones : null;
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

            /// <summary>
            /// Each body's limits for a course from (ox, oy) at t0 to (dx, dy) at t1, in metres: its keep-out, lowered only in a cone over
            /// an origin or destination that lies inside it, and never into the air for a point above it (KeepOut.Exempt).
            /// </summary>
            internal void SetLimits(double ox, double oy, double t0, double dx, double dy, double t1)
            {
                foreach (Obstacle o in Bodies)
                {
                    KeepOut.Exempt(o, ox, oy, t0, dx, dy, t1, 0.98);
                    double reach;
                    if (ParentReach.TryGetValue(o, out reach)) o.Reach = reach + o.Outer;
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
                double air = AirTopKm(bo) * 1000.0;
                if (air > 0.0)
                {
                    BodyOrbit real = bo;
                    o.AirTop = air;
                    // The game's own: the air at that distance (BodyOrbit.GetAtmosphereAtDistance takes AU of 149,597,872 km) and its density.
                    o.Air = r => GasContainer.GetGasDensity(real.GetAtmosphereAtDistance(r / 1000.0 / 149597872.0));
                }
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
                kv.Value.Reach = far + kv.Value.Outer;
            }
            return p;
        }

        private static void PlanPre() { _depth++; }

        /// <summary>
        /// The whole plot is done: with a pilot at the console, every torch course this mod plotted is checked as the game will fly it
        /// (its own waypoints, straight from one to the next, each body where it is at that moment) against each body's limits and, in
        /// any air, against the crew's safe figure for thrust and drag together. One that fails, or that cannot be checked, is not
        /// given: the game shows its own "no plot" warning, as for any course the drive cannot plot. Every plan's waypoints, and the
        /// bodies it comes near, go to the trace.
        /// </summary>
        private static void PlanPost(object __instance, ref NavData __result)
        {
            if (_depth != 1 || __result == null) return;
            Ship ship = null;
            try
            {
                object mark;
                if (!Checked.TryGetValue(__result, out mark)) return;
                ship = TorchDrive.ShipOf(__instance);
                if (_plot != null && _plot.Summary != null && (_plot.SummaryRoute == null || ReferenceEquals(_plot.SummaryRoute, __result))) TorchTrace.Note(_plot.Summary, ship);
                List<NavDataPoint> pts = __result.GetNavDataPoints();
                if (pts == null || pts.Count < 2) return;
                List<RailPoint> rails = RailsOf(pts);
                Plot plot = Current();
                RailPoint a = rails[0], b = rails[rails.Count - 1];
                plot.SetLimits(a.X, a.Y, a.T, b.X, b.Y, b.T);
                Craft craft = CraftOf(ship);
                Approach hit = KeepOut.First(rails, plot.Bodies, craft);
                string id = RuntimeHelpers.GetHashCode(__result).ToString("x");
                TraceCourse(ship, id, rails, plot, craft);
                if (!hit.Found && !hit.Incomplete) return;
                if (hit.Incomplete) TorchTrace.Note("AVOID unchecked id=" + id + ": the course could not be checked as flown -> the plot is refused", ship);
                else
                {
                    Obstacle o = plot.Bodies[hit.Body];
                    TorchTrace.Note("AVOID no_course id=" + id + " body=" + o.Name + " at_ep=" + F(hit.T) + " distance_km=" + F(hit.Distance / 1000.0)
                        + " limit_there_km=" + F(o.LimitAt(hit.X - hit.Bx, hit.Y - hit.By, hit.T) / 1000.0) + " keepout_km=" + F(o.KeepOut / 1000.0)
                        + (hit.InAir ? " in_air felt_g=" + F(hit.FeltG) + " speed_kms=" + F(hit.Speed / 1000.0) + " safe_g=" + F(craft.SafeAccel / 9.80665) : "")
                        + " -> the plot is refused", ship);
                }
                __result = null;
            }
            catch (Exception e)
            {
                Report.Once("Final course check failed; the plot was refused", e);
                __result = null;
            }
        }

        /// <summary>
        /// The ship as the air sees it, by the game's drag law (Ship.CalculateLiftDrag): its side-on coefficient (the larger), over its
        /// mass; and the most the crew may feel: the torch safety's ceiling with safeties on, the course limiter's setting with them off.
        /// </summary>
        /// <summary>g allowed over the figure, so a burn held at exactly the limit is not refused for the wisp of drag at the very top of the air.</summary>
        internal const double Allowance = 0.05;

        internal static Craft CraftOf(Ship ship)
        {
            Craft c = new Craft();
            double size = (ship.nCols + ship.nRows) * 0.32 / 2.0;
            if (ship.LoadState <= Ship.Loaded.Shallow && ship.json != null) size = (ship.json.nCols + ship.json.nRows) * 0.32 / 2.0;
            double k = Mathf.Lerp(3f, 15f, (float)(size - 3.0) / 50f);
            double mass = Math.Max(1.0, ship.Mass);
            c.DragPerMass = size * k / mass;
            TorchDrive.Rec rec = TorchDrive.ForShip(ship);
            double g = rec != null && TorchDrive.FixedRates ? rec.Plant.SafetyGees : TorchDrive.Cfg.SafetyG;
            if (rec != null && rec.SafetyOff)
            {
                double plan = TorchDrive.FixedRates ? TorchLimiter.PlanG(ship) : 0.0;
                if (plan > 0.0) g = plan;
            }
            c.SafeAccel = (g + Allowance) * TorchDrive.Cfg.G0;
            return c;
        }

        /// <summary>
        /// The plan, for the trace: every waypoint (time, position and velocity, metres and m/s in the game's frame) and, for each body
        /// the course comes within three keep-outs of, where it is at each waypoint and the clearance there against its limit.
        /// </summary>
        private static void TraceCourse(Ship ship, string id, List<RailPoint> rails, Plot plot, Craft craft)
        {
            if (!TorchTrace.On) return;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("COURSEPTS id=").Append(id).Append(" n=").Append(rails.Count).Append(" drag_per_mass=").Append(F(craft.DragPerMass)).Append(" safe_g=").Append(F(craft.SafeAccel / 9.80665));
            TorchTrace.Note(sb.ToString(), ship);
            List<Obstacle> near = new List<Obstacle>();
            foreach (Obstacle o in plot.Bodies)
            {
                Approach c = KeepOut.Closest(rails, o);
                if (c.Found && c.Distance < 3.0 * Math.Max(o.Outer, o.AirTop))
                {
                    near.Add(o);
                    TorchTrace.Note("COURSEBODY id=" + id + " body=" + o.Name + " closest_km=" + F(c.Distance / 1000.0) + " at_ep=" + F(c.T) + " keepout_km=" + F(o.KeepOut / 1000.0)
                        + " air_top_km=" + F(o.AirTop / 1000.0) + (o.OriginIn ? " origin_limit_km=" + F(o.OriginLimit / 1000.0) : "") + (o.DestIn ? " dest_limit_km=" + F(o.DestLimit / 1000.0) : ""), ship);
                }
            }
            for (int i = 0; i < rails.Count; i++)
            {
                RailPoint r = rails[i];
                sb.Length = 0;
                sb.Append("COURSEPT id=").Append(id).Append(" i=").Append(i).Append(" t=").Append(r.T.ToString("R", System.Globalization.CultureInfo.InvariantCulture))
                  .Append(" x=").Append(r.X.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(" y=").Append(r.Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture))
                  .Append(" vx=").Append(F(r.Vx)).Append(" vy=").Append(F(r.Vy));
                foreach (Obstacle o in near)
                {
                    double bx, by;
                    o.Where(r.T, out bx, out by);
                    double rx = r.X - bx, ry = r.Y - by, d = Math.Sqrt(rx * rx + ry * ry);
                    sb.Append(" | ").Append(o.Name).Append(" bx=").Append(bx.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(" by=").Append(by.ToString("R", System.Globalization.CultureInfo.InvariantCulture))
                      .Append(" d_km=").Append(F(d / 1000.0)).Append(" clear_km=").Append(F((d - o.LimitAt(rx, ry, r.T)) / 1000.0));
                }
                TorchTrace.Note(sb.ToString(), null);
            }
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
                    MethodInfo close = AccessTools.Method(typeof(GUIOrbitDraw), "SaveAndClose");
                    if (close != null) h.Patch(close, prefix: Hm("ClosePre"));
                    else Plugin.Log.LogWarning("Entry points could not be fitted to the nav console's closing; their lines are cleared when the next map opens.");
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
