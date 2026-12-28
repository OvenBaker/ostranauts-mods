using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using Ostranauts.ShipGUIs.Utilities;
using Ostranauts.Ships.Commands;
using SolarSystem;
using UnityEngine;
using Vectrosity;

namespace Torchship
{
    /// <summary>
    /// Courses plotted at the nav console to a ship that is flying free. The game fixes the place such a ship is in now to the
    /// nearest body (FlyToPath.CreateNavPointStatic), so its plan goes to where the ship would be if it hung beside that body, and
    /// arrives at the body's speed: thousands of kilometres off after some hours. Here the plan's destination is the ship itself,
    /// wherever it will be: along its own plotted course while it has one, and falling freely before or after.
    ///
    /// It works under the planner, whichever one that is (the drive's own, the course round a body, the game's for the thrusters):
    /// for as long as a console is plotting, the destination and every copy the planner takes of it answer ShipSitu.UpdateTime with
    /// the ship's real place and velocity at that time. What the planner adds to their offset (the crosshair's, the stopping distance)
    /// is added to that place, as it is for a point beside a body. Any other destination is left to the game.
    ///
    /// The same is open while the player's autopilot runs. When a course ends short of its target and another crew member is at the
    /// console, the autopilot plots the next leg itself (FlyToPath.RunCommand). Such a leg to a moving ship is plotted as at the console.
    /// </summary>
    internal static class Intercept
    {
        private static Ship _ship;                  // the one whose console, or autopilot, is plotting now
        private static bool _auto;                  // it is the autopilot
        private static bool _lost;                  // and it has no target but the middle of the sun
        private static TargetPath _path;            // where its target will be, if that is flying free
        private static bool _settling;
        private static NavData _settled;            // the leg settled on last, and what it was asked for with
        private static double _length, _took, _limit, _offX, _offY;
        private static float _limiter;
        private static readonly ConditionalWeakTable<ShipSitu, TargetPath> Goals = new ConditionalWeakTable<ShipSitu, TargetPath>();
        private static AccessTools.FieldRef<NavModBase, CondOwner> _console;
        private static MethodInfo _sub;

        internal static void Install(Harmony h)
        {
            try
            {
                MethodInfo plot = AccessTools.Method(typeof(NavModCoursePlot), "PlanTrip"), point = AccessTools.Method(typeof(FlyToPath), "CreateNavPointStatic");
                MethodInfo time = AccessTools.Method(typeof(ShipSitu), "UpdateTime"), copy = AccessTools.Method(typeof(ShipSitu), "CopyFrom");
                _sub = AccessTools.Method(typeof(FlyToPath), "PlanTrip4Sub");
                _console = AccessTools.FieldRefAccess<NavModBase, CondOwner>("COSelf");
                if (plot == null || point == null || time == null || copy == null || _sub == null || !TargetPath.Ready)
                {
                    Plugin.Log.LogWarning("Courses to moving ships could not be fitted: the game has changed. They are plotted as the game plots them, and miss.");
                    return;
                }
                h.Patch(time, prefix: Hm("TimePre"));
                h.Patch(copy, postfix: Hm("CopyPost"));
                h.Patch(_sub, prefix: new HarmonyMethod(typeof(Intercept), nameof(SubPre)) { priority = Priority.First }, postfix: Hm("SubPost"));
                h.Patch(point, postfix: Hm("PointPost"));
                h.Patch(plot, prefix: Hm("PlotPre"), postfix: Hm("PlotPost"), finalizer: Hm("PlotFinal"));
                h.Patch(AccessTools.Method(typeof(FlyToAutoPilot), "RunCommand"), prefix: Hm("AutoPre"), finalizer: Hm("PlotFinal"));
                h.Patch(AccessTools.Method(typeof(FlyToPath), "PlanTrip4"), postfix: Hm("LegPost"));
                h.Patch(AccessTools.PropertyGetter(typeof(Ship), "NavPlayerManned"), prefix: Hm("MannedPre"));
                _drawn = AccessTools.FieldRefAccess<GUIOrbitDraw, List<ShipDraw>>("aShipDraws");
                _slider = AccessTools.FieldRefAccess<GUIOrbitDraw, double>("dEpoch");
                h.Patch(AccessTools.Method(typeof(GUIOrbitDraw), "DrawSystem"), postfix: Hm("DrawPost"));
            }
            catch (Exception e) { Report.Once("Courses to moving ships could not be fitted", e); }
        }

        private static HarmonyMethod Hm(string name) { return new HarmonyMethod(typeof(Intercept).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)); }

        private static void PlotPre(NavModCoursePlot __instance)
        {
            CondOwner co = _console(__instance);
            _ship = co == null ? null : co.ship;
            _path = null;
            _settled = null;
            _misses = false;
        }

        private static void PlotFinal() { _ship = null; _path = null; _settled = null; _settling = _auto = _lost = false; }

        /// <summary>
        /// The game's autopilot for courses engaged at a console; no computer pilot uses this command. A console opened before 0.25.2 could
        /// leave a ship with no target and its course's end at the middle of the sun, and a save keeps that. The course stops there.
        /// </summary>
        private static void AutoPre(FlyToAutoPilot __instance)
        {
            _ship = __instance.ShipUs;
            _path = null;
            _settled = null;
            _misses = false;
            _auto = _ship != null;
            ShipSitu at = _auto && _ship.shipScanTarget == null ? _ship.shipSituTarget : null;
            _lost = at != null && at.vPosx == 0.0 && at.vPosy == 0.0;
        }

        /// <summary>
        /// With the player at the console the planner goes straight for its target, and the autopilot stops where it is if there is no
        /// course. With anyone else there it goes by way of points beside planets. A leg to a moving ship is plotted as for the player; one
        /// to the middle of the sun is not plotted at all, as the autopilot plots none with the player there.
        /// </summary>
        private static bool MannedPre(Ship __instance, ref bool __result)
        {
            if (!_auto || _path == null && !_lost || !ReferenceEquals(__instance, _ship)) return true;
            __result = true;
            return false;
        }

        private static void LegPost(ref NavData __result) { if (_auto) PlotPost(ref __result); }

        /// <summary>The planner asks again and again. A leg already settled, asked for again for its own length and no other change, is that leg.</summary>
        internal static NavData Again(NavDataPoint destination, float limiter, double seconds, double speedLimit)
        {
            if (_path == null || _settling || _settled == null) return null;
            ShipSitu s = destination.ObjSS;
            return limiter == _limiter && speedLimit == _limit && s.vBOOffsetx == _offX && s.vBOOffsety == _offY
                && Math.Min(Math.Abs(seconds - _length), Math.Abs(seconds - _took)) < Settle.Close ? _settled : null;
        }

        /// <summary>The planner's destination has been made: if it stands for a ship flying free or held on an orbit, it is that ship's from here on.</summary>
        private static void PointPost(ShipSitu target, double fEpoch, NavDataPoint __result)
        {
            if (_ship == null || __result == null || target == null || !ReferenceEquals(target, _ship.shipSituTarget)) return;
            try
            {
                Ship them = _ship.shipScanTarget;
                if (!TargetPath.Moves(them, __result.ObjSS.strBOPORShip)) return;
                _path = new TargetPath(them, fEpoch);
                ShipSitu s = __result.ObjSS;
                s.bBOLocked = s.bIsBO = s.bOrbitLocked = false;
                s.strBOPORShip = null;
                s.fOrbitW = 0.0;
                // The crosshair, and a contact the sensors cannot place exactly: the course goes to where the map shows it, not to where it really is.
                NavPOI at = GUIOrbitDraw.CrossHairTarget;
                // The autopilot's own legs go to the ship itself, which is what it measures its distance from.
                bool shown = !_auto && at != null && ReferenceEquals(at.Ship, them);
                s.vBOOffsetx = shown ? at.fOffsetSX + at.SensorOffset.X : 0.0;
                s.vBOOffsety = shown ? at.fOffsetSY + at.SensorOffset.Y : 0.0;
                Goals.Add(s, _path);
                s.UpdateTime(fEpoch);
            }
            catch (Exception e) { Report.Once("A moving ship could not be made a course's destination; the game's fixed point was used", e); }
        }

        private static bool TimePre(ShipSitu __instance, double timeStamp)
        {
            TargetPath path;
            if (_path == null || !Goals.TryGetValue(__instance, out path)) return true;
            double x, y, vx, vy;
            path.At(timeStamp, out x, out y, out vx, out vy);
            __instance.vPosx = x + __instance.vBOOffsetx;
            __instance.vPosy = y + __instance.vBOOffsety;
            __instance.vVelX = vx;
            __instance.vVelY = vy;
            return false;
        }

        private static void CopyPost(ShipSitu __instance, ShipSitu objSS, bool bKinematicsOnly)
        {
            TargetPath path;
            if (_path == null || bKinematicsOnly || !Goals.TryGetValue(objSS, out path)) return;
            Goals.Remove(__instance);
            Goals.Add(__instance, path);
        }

        private static void SubPre(FlyToPath __instance, out double __state) { __state = __instance.LastSpeedMax; }

        /// <summary>
        /// A leg is worked out for a flight of the length given, to where the destination is then and in a straight line with it from
        /// there. The game closes the gap between that length and the flight's own by feeding one back as the other. For a ship falling
        /// round a planet that can swing back and forth and never settle, so the length that gives itself back is looked for here (Settle).
        /// </summary>
        private static void SubPost(FlyToPath __instance, NavDataPoint navOrigin, NavDataPoint navDestination, float fLimiter, double fDurationEst, bool bUsesTorch, bool bInAtmo, bool bIsNPCShip, double ___fTorchSpeedLimit, double __state, ref NavData __result)
        {
            TargetPath path;
            if (_path == null || _settling || __result == null || ReferenceEquals(__result, _settled) || navDestination == null || !Goals.TryGetValue(navDestination.ObjSS, out path)) return;
            NavData route = __result;
            double length = fDurationEst;
            bool first = true;
            _settling = true;
            try
            {
                length = Settle.Find(fDurationEst, seconds =>
                {
                    if (!first)
                    {
                        __instance.LastSpeedMax = __state;
                        route = (NavData)_sub.Invoke(__instance, new object[] { navOrigin, navDestination, fLimiter, seconds, bUsesTorch, bInAtmo, bIsNPCShip });
                    }
                    first = false;
                    return Lasts(route);
                }, seconds => Clear(__instance, route, seconds - Lasts(route)), ___fTorchSpeedLimit > Unlimited);
            }
            catch (Exception e) { Report.Once("A course to a moving ship could not be settled", e); return; }
            finally { _settling = false; }
            if (route == null) return;
            __result = route;
            double took = Lasts(route);
            if (length - took > Settle.Close) Wait(route, length - took);
            _misses = Misses(path, route.Origin.ArrivalTime, length, Lasts(route), bUsesTorch);
            if (!bUsesTorch) return;        // the game's own thruster legs learn from the one before
            _settled = route; _length = length; _took = took; _limiter = fLimiter; _limit = ___fTorchSpeedLimit;
            _offX = navDestination.ObjSS.vBOOffsetx; _offY = navDestination.ObjSS.vBOOffsety;
        }

        private const double Unlimited = 0.0002;    // AU/s: the planner's first legs have a limit above this. They only show how fast the ship gets, for the coasting limit, and are thrown away.

        private const double MostOff = 30000.0, MostFast = 25.0;       // metres, m/s: a torch course that would miss by more, of the 300 km it stops short, is refused
        private const double MostOffJets = 100.0;                      // on the thrusters, which stop about 1 km short
        private static bool _misses;

        /// <summary>Whether a leg laid for a flight of one length, and lasting another, would end too far from where the ship will be by then, or at another speed.</summary>
        internal static bool Misses(TargetPath path, double from, double length, double lasts, bool torch)
        {
            double ax, ay, avx, avy, bx, by, bvx, bvy, late = lasts - length;
            path.At(from + length, out ax, out ay, out avx, out avy);
            path.At(from + lasts, out bx, out by, out bvx, out bvy);
            double x = ax + avx * late - bx, y = ay + avy * late - by, vx = avx - bvx, vy = avy - bvy;
            return !(Math.Sqrt(x * x + y * y) * TorchDrive.MetresPerAU <= (torch ? MostOff : MostOffJets)) || !(Math.Sqrt(vx * vx + vy * vy) * TorchDrive.MetresPerAU <= MostFast);
        }

        /// <summary>Whether a course, with a wait at its end, would pass the pilot's check of the whole plot.</summary>
        private static bool Clear(FlyToPath plan, NavData route, double wait)
        {
            Ship ship = TorchDrive.ShipOf(plan);
            if (ship == null || !Pilot.AvoidOn || !Pilot.Qualified(ship)) return true;
            List<RailPoint> rails = Pilot.RailsOf(route.GetNavDataPoints());
            RailPoint a = rails[0], b = rails[rails.Count - 1];
            b = new RailPoint(b.T + wait, b.X + b.Vx * wait, b.Y + b.Vy * wait, b.Vx, b.Vy);
            rails.Add(b);
            Pilot.Plot plot = Pilot.Current();
            plot.SetLimits(a.X, a.Y, a.T, b.X, b.Y, b.T);
            Approach hit = KeepOut.First(rails, plot.Bodies, Pilot.CraftOf(ship));
            return !hit.Found && !hit.Incomplete;
        }

        private static double Lasts(NavData route) { return route == null ? double.NaN : route.Destination.ArrivalTime - route.Origin.ArrivalTime; }

        /// <summary>Over early, and moving as the target will: the course drifts on with it until it is there.</summary>
        private static void Wait(NavData route, double seconds)
        {
            NavDataPoint end = route.Destination.Clone();
            end.ArrivalTime += seconds;
            end.ObjSS.vPosx += end.ObjSS.vVelX * seconds;
            end.ObjSS.vPosy += end.ObjSS.vVelY * seconds;
            end.ObjSS.vAccIn = end.ObjSS.vAccRCS = Vector2.zero;
            route.AddNavDataPoint(end);
        }

        private static void PlotPost(ref NavData __result)
        {
            if (_path != null && _misses) __result = null;      // no length was found that meets it: the console says there is no plot
            if (__result == null) return;
            _shown = __result; _shownPath = _path; _shownShip = _ship == null ? null : _ship.shipScanTarget;
            if (_path == null || !TorchTrace.On) return;
            try
            {
                NavDataPoint end = __result.Destination;
                double x, y, vx, vy;
                _path.At(end.ArrivalTime, out x, out y, out vx, out vy);
                double dx = end.ObjSS.vPosx - x, dy = end.ObjSS.vPosy - y, dvx = end.VelX - vx, dvy = end.VelY - vy;
                TorchTrace.Note("INTERCEPT target=" + _ship.shipScanTarget.strRegID + " by=" + _path.How + " x=" + F(x) + " y=" + F(y) + " vx=" + F(vx) + " vy=" + F(vy)
                    + " ends_off_km=" + Pilot.F(Math.Sqrt(dx * dx + dy * dy) * TorchDrive.MetresPerAU / 1000.0) + " at_ms=" + Pilot.F(Math.Sqrt(dvx * dvx + dvy * dvy) * TorchDrive.MetresPerAU), _ship);
            }
            catch (Exception) { }
        }

        // The course plotted last, and where it takes its target to go: the time slider's ghost of that ship is drawn there.
        private static NavData _shown;
        private static TargetPath _shownPath;
        private static Ship _shownShip;
        private static AccessTools.FieldRef<GUIOrbitDraw, List<ShipDraw>> _drawn;
        private static AccessTools.FieldRef<GUIOrbitDraw, double> _slider;
        private const double Strayed = 300000.0 / TorchDrive.MetresPerAU;      // as far off as a course stops short: past that it does not lead to the ship, and the ghost should not say so

        /// <summary>
        /// Where the course shown takes its target to be at a time. False if this is not that course, if it is over, if its target has gone
        /// another way since, or if the game's own ghost is right already (a ship held on an orbit).
        /// </summary>
        internal static bool Expected(NavData course, double t, out double x, out double y)
        {
            x = y = 0.0;
            if (course == null || _shownPath == null || _shownPath.Circles || _shownShip == null || !ReferenceEquals(course, _shown)) return false;
            double end = course.GetArrivalEpoch(), vx, vy;
            if (StarSystem.fEpoch > end) return false;
            _shownPath.At(StarSystem.fEpoch, out x, out y, out vx, out vy);
            if (_shownShip.bDestroyed || _shownShip.objSS == null || _shownShip.objSS.GetDistance(x, y) > Strayed) return false;
            _shownPath.At(Math.Min(t, end), out x, out y, out vx, out vy);
            if (t > end) { x += vx * (t - end); y += vy * (t - end); }       // as the game draws the player's own ship on past the end of its course
            return true;
        }

        /// <summary>The game draws a free ship's ghost straight ahead of it. The ghost of the target of the course shown is moved to where that course expects it. A faint contact's is left alone.</summary>
        private static void DrawPost(GUIOrbitDraw __instance)
        {
            if (_shownPath == null) return;
            try
            {
                double t = _slider(__instance), x, y, cx, cy;
                if (!(t > StarSystem.fEpoch) || !Expected(__instance.navPlan, t, out x, out y)) return;
                foreach (ShipDraw d in _drawn(__instance))
                {
                    if (!ReferenceEquals(d.ship, _shownShip)) continue;
                    List<VectorLine> ghost = d.IsVisible ? d.GetProjection() : null;
                    if (ghost == null || ghost.Count == 0) return;
                    __instance.SolarToCanvas(x, y, out cx, out cy);
                    Matrix4x4 m = ghost[0].matrix;
                    m.m03 = (float)cx; m.m13 = (float)cy;
                    ghost[0].matrix = m;
                    ghost[0].Draw();
                    return;
                }
            }
            catch (Exception e) { _shownPath = null; Report.Once("A target's place at the time slider could not be drawn", e); }
        }

        private static string F(double au) { return (au * TorchDrive.MetresPerAU).ToString("R", System.Globalization.CultureInfo.InvariantCulture); }
    }

    /// <summary>Where a ship will be: held on an orbit, going round it; else on its own plotted course (or that of the ship it is docked to) to its end, then falling.</summary>
    internal sealed class TargetPath
    {
        private delegate void GroupStep(StarSystem sys, double dt);
        private delegate BodyOrbit PullOf(StarSystem sys, ShipSitu at, ref Vector2 pull, ref BodyOrbit near);
        private static readonly GroupStep Move = Delegated<GroupStep>("UpdateDockingGroups");
        private static readonly PullOf Pulling = Delegated<PullOf>("GetGreatestGravBOFast");
        private static readonly FieldInfo Groups = AccessTools.Field(typeof(StarSystem), "_dockingGroups"), Situ = AccessTools.Field(typeof(Ship), "<objSS>k__BackingField");

        private static T Delegated<T>(string name) where T : Delegate
        {
            MethodInfo m = AccessTools.Method(typeof(StarSystem), name);
            return m == null ? null : AccessTools.MethodDelegate<T>(m);
        }

        internal static bool Ready { get { return Move != null && Pulling != null && Groups != null && Situ != null; } }

        // The fall: a stand-in for the ship, stepped by the game, and where it has been.
        private readonly Ship _double;
        private readonly ShipSitu _fall;
        private readonly DockGroup _group;
        private struct Node { public double T, X, Y, Vx, Vy; }
        private readonly List<Node> _nodes = new List<Node>();
        private BodyOrbit _struck;                  // it has fallen into this body, and stays where it struck
        private double _struckX, _struckY;

        private readonly NavData _course;
        private readonly double _besideX, _besideY, _courseEnd;

        private readonly BodyOrbit _orbit;          // what it is held to
        private readonly ShipSitu _held;            // its place beside that, turning as the game turns it

        internal bool Circles { get { return _orbit != null; } }
        internal string How { get { return Circles ? "orbit" : (_course == null ? "fall" : "course"); } }

        /// <summary>
        /// Whether a target moves otherwise than the fixed point the game has made of it, beside the body named. A ship held on an orbit is
        /// held to an orbit of its own (a BodyOrbit named after it), which the game passes over when it picks that body.
        /// </summary>
        internal static bool Moves(Ship them, string fixedTo)
        {
            if (Free(them)) return true;
            ShipSitu s = Holder(them);
            return s != null && !them.objSS.bBOLocked && !them.objSS.bIsBO && (s.fOrbitW != 0.0 || s.strBOPORShip != fixedTo) && CrewSim.system.GetBO(s.strBOPORShip) != null;
        }

        /// <summary>What holds a ship to a body: its own place, or that of the group it is docked in.</summary>
        private static ShipSitu Holder(Ship them)
        {
            if (them == null || them.bDestroyed || them.objSS == null) return null;
            ShipSitu group = them.DockGroup == null ? null : them.DockGroup.Anchor;
            return Held(them.objSS) ? them.objSS : (group != null && Held(group) ? group : null);
        }

        internal static bool Free(Ship them)
        {
            if (them == null || them.bDestroyed || them.objSS == null) return false;
            return !Held(them.objSS) && (them.DockGroup == null || them.DockGroup.Anchor == null || !Held(them.DockGroup.Anchor));
        }

        private static bool Held(ShipSitu s) { return s.bBOLocked || s.bIsBO || s.bOrbitLocked; }

        internal TargetPath(Ship them, double epoch)
        {
            ShipSitu at = them.objSS, holder = Holder(them);
            if (holder != null)
            {
                _orbit = CrewSim.system.GetBO(holder.strBOPORShip);
                double was = _orbit.dTimeCalcLast;
                _orbit.UpdateTime(epoch);
                _held = new ShipSitu(false) { vBOOffsetx = at.vPosx - _orbit.dXReal, vBOOffsety = at.vPosy - _orbit.dYReal, fOrbitW = holder.fOrbitW, fOrbitTimeLast = epoch };
                _orbit.UpdateTime(was);
                return;
            }
            Node start = new Node { T = epoch, X = at.vPosx, Y = at.vPosy, Vx = at.vVelX, Vy = at.vVelY };
            Ship flying = them.objSS.HasNavData() ? them : null;
            if (flying == null && them.DockGroup != null)
                foreach (DockGroupMember m in them.DockGroup.DockedShips) if (m != null && m.Ship != null && m.Ship.objSS != null && m.Ship.objSS.HasNavData()) flying = m.Ship;
            ShipSitu end = null;
            if (flying != null)
            {
                _courseEnd = flying.objSS.NavData.GetArrivalEpoch();
                end = _courseEnd > epoch ? flying.objSS.NavData.GetShipSituAtTime(_courseEnd, false) : null;
            }
            if (end != null)
            {
                _course = flying.objSS.NavData;
                _besideX = at.vPosx - flying.objSS.vPosx;
                _besideY = at.vPosy - flying.objSS.vPosy;
                start = new Node { T = _courseEnd, X = end.vPosx + _besideX, Y = end.vPosy + _besideY, Vx = end.vVelX, Vy = end.vVelY };
            }
            _nodes.Add(start);

            // The game steps a docked group by one place, its anchor, under nothing but gravity: a group of no ships is a falling point.
            _fall = new ShipSitu(false) { vPosx = start.X, vPosy = start.Y, vVelX = start.Vx, vVelY = start.Vy };
            _group = new DockGroup { Anchor = _fall };
            _double = (Ship)FormatterServices.GetUninitializedObject(typeof(Ship));
            Situ.SetValue(_double, new ShipSitu(false) { _dockGroup = _group });
        }

        /// <summary>The ship's place (AU) and velocity (AU/s) at a time, in the game's frame.</summary>
        internal void At(double t, out double x, out double y, out double vx, out double vy)
        {
            if (_orbit != null)
            {
                double was = _orbit.dTimeCalcLast, ox, oy;
                _orbit.UpdateTime(t);
                _held.GetBOOffsetPrediction(t, out ox, out oy);
                x = _orbit.dXReal + ox; y = _orbit.dYReal + oy;
                vx = _orbit.dVelX - _held.fOrbitW * oy; vy = _orbit.dVelY + _held.fOrbitW * ox;
                _orbit.UpdateTime(was);
                return;
            }
            if (_course != null && t <= _courseEnd)
            {
                ShipSitu s = _course.GetShipSituAtTime(t, false);
                x = s.vPosx + _besideX; y = s.vPosy + _besideY; vx = s.vVelX; vy = s.vVelY;
                return;
            }
            if (_nodes[_nodes.Count - 1].T < t && _struck == null) Fall(t);
            Node b = _nodes[_nodes.Count - 1];
            if (t >= b.T)
            {
                x = b.X; y = b.Y; vx = b.Vx; vy = b.Vy;
                if (_struck == null || t == b.T) return;
                _struck.UpdateTime(t);
                x = _struck.dXReal + _struckX; y = _struck.dYReal + _struckY; vx = _struck.dVelX; vy = _struck.dVelY;
                return;
            }
            int lo = 0, hi = _nodes.Count - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (_nodes[mid].T <= t) lo = mid; else hi = mid; }
            Node a = _nodes[lo];
            b = _nodes[hi];
            // Between two steps, the curve that has both their places and velocities.
            double d = b.T - a.T, u = (t - a.T) / d, w = 1.0 - u;
            double ha = w * w * (1.0 + 2.0 * u), hb = u * u * (1.0 + 2.0 * w), ga = u * w * w * d, gb = -u * u * w * d;
            x = a.X * ha + b.X * hb + a.Vx * ga + b.Vx * gb;
            y = a.Y * ha + b.Y * hb + a.Vy * ga + b.Vy * gb;
            double k = 6.0 * u * w / d, la = w * (1.0 - 3.0 * u), lb = u * (1.0 - 3.0 * w);
            vx = (b.X - a.X) * k + a.Vx * la + b.Vx * lb;
            vy = (b.Y - a.Y) * k + a.Vy * la + b.Vy * lb;
        }

        private const double Turn = 0.0025;         // the longest step, as a share of the orbit's turn (radians): 2.4 km out after 32 turns low round Mars
        private const double Longest = 600.0;       // seconds: short enough to meet every planet on the way
        private const double Look = 60.0;           // seconds between looks at every body; the one it falls round moves every step
        private const double Change = 5.0;          // seconds: the longest step over the place where another body begins to pull harder

        /// <summary>
        /// Flies the stand-in on to a time by the game's own step for free ships, inside a frame of Ad Aspera's, so that whatever gravity
        /// ships really fly under is what is worked out here. The clock and the bodies are moved along with it and put back.
        /// </summary>
        private void Fall(double until)
        {
            StarSystem sys = CrewSim.system;
            double now = StarSystem.fEpoch;
            List<BodyOrbit> bodies = new List<BodyOrbit>(sys.aBOs.Values);
            double[] was = new double[bodies.Count];
            for (int i = 0; i < was.Length; i++) was[i] = bodies[i].dTimeCalcLast;
            List<Ship> docking = (List<Ship>)Groups.GetValue(sys), kept = new List<Ship>(docking);
            Node n = _nodes[_nodes.Count - 1];
            double looked = double.NegativeInfinity;
            BodyOrbit round = null, near = null;
            Vector2 pull = Vector2.zero;
            ShipSitu ahead = new ShipSitu(false);
            Action<double> all = t => { foreach (BodyOrbit b in bodies) b.UpdateTime(t, true, false); };
            try
            {
                docking.Clear();
                docking.Add(_double);
                while (n.T < until)
                {
                    StarSystem.fEpoch = n.T;
                    if (n.T - looked >= Look) { all(n.T); looked = n.T; }
                    if (round == null) round = Pulling(sys, _fall, ref pull, ref near);
                    else round.UpdateTime(n.T, true, false);
                    double r = _fall.GetDistance(round.dXReal, round.dYReal);
                    if (r <= round.fRadius) { _struck = round; _struckX = n.X - round.dXReal; _struckY = n.Y - round.dYReal; break; }
                    double turning = Math.Sqrt(sys.GetGravAccel(round, _fall).magnitude / r);
                    // Longer steps the longer it goes on, so that weeks low round a planet are still worked out in a moment.
                    double dt = Math.Min(Longest, Turn * (1.0 + _nodes.Count / 200000.0) / turning);
                    // One body pulls at a time, the strongest. The game picks it from where the ship is before a step and the bodies after it,
                    // which over a long step are thousands of kilometres on. So a long step is only taken where the same one is picked throughout.
                    if (dt > Look)
                    {
                        all(n.T);
                        BodyOrbit strongest = Pulling(sys, _fall, ref pull, ref near);
                        for (; dt > Change; dt = Math.Max(Change, 0.5 * dt))
                        {
                            all(n.T + dt);
                            ahead.vPosx = n.X + n.Vx * dt; ahead.vPosy = n.Y + n.Vy * dt;
                            if (ReferenceEquals(Pulling(sys, ahead, ref pull, ref near), strongest) && ReferenceEquals(Pulling(sys, _fall, ref pull, ref near), strongest)) break;
                        }
                        all(n.T);
                    }
                    double next = n.T + dt;
                    AdAspera.OrbitFrame.Open();
                    StarSystem.fEpoch = next;
                    if (next - looked >= Look) { all(next); looked = next; }
                    else round.UpdateTime(next, true, false);
                    Move(sys, next - n.T);
                    AdAspera.OrbitFrame.Close();
                    round = sys.GetBO(_fall.strBOPORShip);
                    n = new Node { T = next, X = _fall.vPosx, Y = _fall.vPosy, Vx = _fall.vVelX, Vy = _fall.vVelY };
                    _nodes.Add(n);
                }
            }
            finally
            {
                AdAspera.OrbitFrame.Close();
                docking.Clear();
                docking.AddRange(kept);
                StarSystem.fEpoch = now;
                for (int i = 0; i < was.Length; i++) bodies[i].UpdateTime(was[i], true, false);
            }
        }
    }
}
