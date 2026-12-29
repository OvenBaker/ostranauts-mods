// The nav map at a later time. The game's own look ahead draws two moments on one picture: everything where it is now, and an
// unnamed outline of everything where it will be. Between the two the planet has gone a few tens of thousands of km round the
// sun, so close in the two are never on the screen together; and it puts every free ship on a straight line, which round
// a planet is hundreds of km out in ten minutes.
//
// Here the time slider shows one moment instead: the map as it will be then, on any nav console, with the Flight Plan module or
// without (without it, this ship just coasts). Every ship and body is drawn, with its name, its rings and its trail, where it will be: this ship where its plan takes
// it, one on a plotted course along that, and everything else coasting round what it orbits. The map follows what it was
// following and the crosshair stays on its target. (Logbook used to mend only the last part, by the game's straight-line guess; from
// Logbook 0.2.5 that is gone, and an older one beside this moves the view twice.)
//
// How: the game draws the map from the clock and from where each ship is. For the length of that one drawing both are set
// to the later moment, and then put back. Nothing else runs in between. The places the map asks for outside the drawing (what it
// follows, the crosshair, what is under the mouse) are answered for the later moment too.
using System;
using System.Collections.Generic;
using HarmonyLib;
using Ostranauts.ShipGUIs.Utilities;
using Ostranauts.Ships;
using Ostranauts.Ships.Sensors;
using Ostranauts.Utils.Models;
using SolarSystem;
using UnityEngine;

namespace Torchship.NavMods
{
    internal static class MapThen
    {
        internal struct Place { internal double X, Y, VX, VY; internal float Theta; }

        private static readonly AccessTools.FieldRef<GUIOrbitDraw, double> TimeOf = AccessTools.FieldRefAccess<GUIOrbitDraw, double>("dEpoch");
        private static readonly AccessTools.FieldRef<GUIOrbitDraw, List<ShipDraw>> Ships = AccessTools.FieldRefAccess<GUIOrbitDraw, List<ShipDraw>>("aShipDraws");
        private static readonly AccessTools.FieldRef<GUIOrbitDraw, Dictionary<string, StellarObjectGroup>> Rocks = AccessTools.FieldRefAccess<GUIOrbitDraw, Dictionary<string, StellarObjectGroup>>("aStellarObjectGroups");
        private static readonly AccessTools.FieldRef<ShipDraw, double> Guess = AccessTools.FieldRefAccess<ShipDraw, double>("_posTimeStamp");
        private const double Trail = 7200.0;        // the game slides a trail along with the planet in a straight line: past two hours that is far off

        internal static bool Failed;
        private static GUIOrbitDraw map;            // the map that shows a later time, or null
        private static bool asking;                 // the map is asking where things are
        private static double now, then;
        private static double slidX, slidY, slideX, slideY;     // how far the body nearby has gone by then, last frame, and since
        private static readonly Dictionary<Ship, Place> places = new Dictionary<Ship, Place>();

        internal static bool On(GUIOrbitDraw gui) { return map != null && ReferenceEquals(map, gui); }

        // ------------------------------------------------------------- when

        /// <summary>The map has just worked out the time it is to show.</summary>
        internal static void Time(GUIOrbitDraw gui)
        {
            places.Clear();
            map = null;
            asking = false;
            CondOwner nav = gui.COSelfBase();
            Ship ship = nav == null ? null : nav.ship;
            double x = 0.0, y = 0.0;
            if (!Failed && ship != null && ship.objSS != null && gui.fTimeFuture >= 1.02f)
            {
                now = StarSystem.fEpoch;
                then = now + gui.fTimeFuture;       // the game takes whole orbits off it while a body is followed, which only suits the body
                TimeOf(gui) = then;
                map = gui;
                asking = true;
                Held near = Near(ship.objSS.vPosx, ship.objSS.vPosy);
                if (near != null)
                {
                    near.Body.UpdateTime(then, true, false);
                    x = near.Body.dXReal - near.X; y = near.Body.dYReal - near.Y;
                    near.Body.UpdateTime(now, true, false);
                }
            }
            slideX = x - slidX; slideY = y - slidY;
            slidX = x; slidY = y;
        }

        internal static void Quiet()
        {
            asking = false;
            if (loose && !set) Back();
        }

        internal static void Ask(GUIOrbitDraw gui) { asking = On(gui); }

        internal static void Close()
        {
            Restore();
            map = null;
            Quiet();
            places.Clear();
            bodies.Clear();
            bodiesAt = double.NaN;
            slidX = slidY = slideX = slideY = 0.0;
        }

        // ------------------------------------------------------------- where

        /// <summary>A body at the present, and at the other times it is asked for.</summary>
        private sealed class Held
        {
            internal BodyOrbit Body;
            internal double X, Y, Reach;            // Reach: how far its hold goes
            internal Place Now, Then;
            internal double At = double.NaN;        // the time Now and Then were worked out for
        }

        private static readonly List<Held> bodies = new List<Held>();
        private static double bodiesAt = double.NaN;
        private static bool loose;                  // bodies may have been left at another time

        /// <summary>Every body where it is at a time, with the reach of its hold: the smallest hold a place is in is the one it is moving round.</summary>
        private static List<Held> Bodies(double t)
        {
            List<Held> all = new List<Held>();
            foreach (BodyOrbit b in CrewSim.system.aBOs.Values)
            {
                if (b == null || b.IsPlaceholder() || b.IsAsteroidField || !(b.fMass > 0.0)) continue;
                b.UpdateTime(t, true, false);
                Held h = new Held { Body = b, X = b.dXReal, Y = b.dYReal, Reach = double.MaxValue * 0.5 };
                if (b.boParent != null && b.boParent.fMass > b.fMass)
                {
                    double px = b.dXReal - b.boParent.dXReal, py = b.dYReal - b.boParent.dYReal;
                    h.Reach = Math.Sqrt(px * px + py * py) * Math.Pow(b.fMass / b.boParent.fMass, 0.4);
                }
                all.Add(h);
            }
            return all;
        }

        private static Held Holder(List<Held> all, double x, double y)
        {
            Held best = null;
            foreach (Held h in all)
            {
                double dx = x - h.X, dy = y - h.Y;
                if (dx * dx + dy * dy < h.Reach * h.Reach && (best == null || h.Reach < best.Reach)) best = h;
            }
            return best;
        }

        private static Held Near(double x, double y)
        {
            if (bodiesAt != StarSystem.fEpoch) { bodies.Clear(); bodies.AddRange(Bodies(StarSystem.fEpoch)); bodiesAt = StarSystem.fEpoch; }
            return Holder(bodies, x, y);
        }

        private static Place State(BodyOrbit b, double t)
        {
            Place p = new Place();
            b.UpdateTime(t + 1.0, true, false);
            p.VX = b.dXReal; p.VY = b.dYReal;
            b.UpdateTime(t - 1.0, true, false);
            p.VX = 0.5 * (p.VX - b.dXReal); p.VY = 0.5 * (p.VY - b.dYReal);
            b.UpdateTime(t, true, false);
            p.X = b.dXReal; p.Y = b.dYReal;
            return p;
        }

        /// <summary>A place at one time, taken on to another with nothing pushing it.</summary>
        internal static Place Coast(Place p, double from, double to)
        {
            Held hold;
            if (from == StarSystem.fEpoch) hold = Near(p.X, p.Y);
            else { hold = Holder(Bodies(from), p.X, p.Y); loose = true; }
            if (hold == null) { Orbit.Coast(0.0, to - from, ref p.X, ref p.Y, ref p.VX, ref p.VY); return p; }
            if (hold.At != to)
            {
                hold.Now = State(hold.Body, from);
                hold.Then = State(hold.Body, to);
                hold.At = to;
                hold.Body.UpdateTime(StarSystem.fEpoch, true, false);
            }
            Place a = hold.Now, b = hold.Then;
            p.X -= a.X; p.Y -= a.Y; p.VX -= a.VX; p.VY -= a.VY;
            Orbit.Coast(Pull(hold.Body), to - from, ref p.X, ref p.Y, ref p.VX, ref p.VY);
            p.X += b.X; p.Y += b.Y; p.VX += b.VX; p.VY += b.VY;
            return p;
        }

        /// <summary>A place that goes along with the body it is at.</summary>
        internal static Place Stay(Place p, double from, double to)
        {
            Held hold = Holder(Bodies(from), p.X, p.Y);
            loose = true;
            if (hold == null) return p;
            Place a = State(hold.Body, from), b = State(hold.Body, to);
            return new Place { X = p.X - a.X + b.X, Y = p.Y - a.Y + b.Y, VX = b.VX, VY = b.VY, Theta = p.Theta };
        }

        /// <summary>A body's pull times distance squared, by the game's own reckoning.</summary>
        private static double Pull(BodyOrbit b)
        {
            const double far = 1e-4;
            ShipSitu there = new ShipSitu { vPosx = b.dXReal + far, vPosy = b.dYReal };
            double off = there.vPosx - b.dXReal;
            return CrewSim.system.GetGravAccel(b, there).magnitude * off * off;
        }

        private static void Back()
        {
            loose = false;
            foreach (BodyOrbit b in CrewSim.system.aBOs.Values) if (b != null) b.UpdateTime(StarSystem.fEpoch, true, false);
        }

        /// <summary>Where a ship flying on as it is will be at a time: on its rail, held to one on a rail, on its plotted course, or coasting.</summary>
        internal static Place Later(Ship ship, double t)
        {
            ShipSitu s = ship.objSS, host = s._dockGroup == null ? null : s._dockGroup.Anchor;
            Place p = new Place { X = s.vPosx, Y = s.vPosy, VX = s.vVelX, VY = s.vVelY, Theta = s.fRot };
            double ahead = t - StarSystem.fEpoch;
            if (ahead <= 0.0) return p;
            Place rail;
            if (host != null && !ReferenceEquals(host, s) && Rail(host, t, out rail))
            {
                double turn = rail.Theta - host.fRot, cos = Math.Cos(turn), sin = Math.Sin(turn), dx = s.vPosx - host.vPosx, dy = s.vPosy - host.vPosy;
                return new Place { X = rail.X + dx * cos - dy * sin, Y = rail.Y + dx * sin + dy * cos, VX = rail.VX, VY = rail.VY, Theta = (float)(s.fRot + turn) };
            }
            if (Rail(s, t, out rail)) return rail;
            if (s.HasNavData())
            {
                ShipSitu on = s.NavData.GetShipSituAtTime(t, true);
                loose = true;
                if (on != null) return new Place { X = on.vPosx, Y = on.vPosy, VX = on.vVelX, VY = on.vVelY, Theta = on.fRot };
            }
            p = Coast(p, StarSystem.fEpoch, t);
            p.Theta = (float)(s.fRot + s.fW * ahead);
            return p;
        }

        private static bool Rail(ShipSitu s, double t, out Place p)
        {
            p = new Place();
            BodyOrbit b = (s.bBOLocked || s.bIsBO || s.bOrbitLocked) && s.strBOPORShip != null ? CrewSim.system.GetBO(s.strBOPORShip) : null;
            if (b == null) return false;
            double ahead = t - StarSystem.fEpoch, x, y;
            p = State(b, t);
            b.UpdateTime(StarSystem.fEpoch, true, false);
            s.GetBOOffsetPrediction(t, out x, out y);
            p.X += x; p.Y += y;
            p.VX -= s.fOrbitW * y; p.VY += s.fOrbitW * x;
            p.Theta = (float)(s.fRot + s.fOrbitW * ahead + (s.bOrbitLocked ? s.fW * ahead : 0.0));
            return true;
        }

        /// <summary>Where a ship will be at the time the map shows.</summary>
        internal static Place Where(Ship ship)
        {
            Place p;
            if (places.TryGetValue(ship, out p)) return p;
            CondOwner nav = map.COSelfBase();
            Ship own = nav.ship;
            if (ReferenceEquals(ship, own)) { if (!MapPath.Own(ship, then - now, out p)) p = Later(ship, then); }
            else if (own.objSS._dockGroup != null && ReferenceEquals(own.objSS._dockGroup, ship.objSS._dockGroup))
            {
                // Held to this ship: it goes where she goes, and round with her.
                Place us = Where(own);
                double turn = us.Theta - own.objSS.fRot, cos = Math.Cos(turn), sin = Math.Sin(turn), dx = ship.objSS.vPosx - own.objSS.vPosx, dy = ship.objSS.vPosy - own.objSS.vPosy;
                p = new Place { X = us.X + dx * cos - dy * sin, Y = us.Y + dx * sin + dy * cos, VX = us.VX, VY = us.VY, Theta = (float)(ship.objSS.fRot + turn) };
            }
            else p = Later(ship, then);
            places[ship] = p;
            return p;
        }

        /// <summary>The map asks where one of its points is.</summary>
        internal static bool Answer(NavPOI poi, ref double x, ref double y)
        {
            if (poi.bodyOrbit == null && poi.Ship == null && poi.stellarObj == null)
            {
                // Nothing in particular: with the map free to be dragged, what is on it goes along with the body nearby.
                NavPOI follow = GUIOrbitDraw.Instance == null ? null : GUIOrbitDraw.Instance.follow;
                if (!moving || !ReferenceEquals(poi, follow)) return false;
                x += slideX; y += slideY;
                return true;
            }
            if (!asking) return false;
            if (poi.bodyOrbit != null)
            {
                poi.bodyOrbit.UpdateTime(then, true, false);
                x = poi.bodyOrbit.dXReal + poi.fOffsetSX; y = poi.bodyOrbit.dYReal + poi.fOffsetSY;
                poi.bodyOrbit.UpdateTime(now, true, false);
            }
            else if (poi.Ship != null && poi.Ship.objSS != null)
            {
                Place p = Where(poi.Ship);
                x = p.X + poi.fOffsetSX + poi.SensorOffset.X; y = p.Y + poi.fOffsetSY + poi.SensorOffset.Y;
            }
            else if (poi.stellarObj != null && poi.stellarObj.objSS != null)
            {
                ShipSitu s = poi.stellarObj.objSS;
                BodyOrbit b = s.strBOPORShip == null ? null : CrewSim.system.GetBO(s.strBOPORShip);
                if (b == null) return false;
                double ox, oy;
                b.UpdateTime(then, true, false);
                s.GetBOOffsetPrediction(then, out ox, out oy);
                x = b.dXReal + ox + poi.fOffsetSX; y = b.dYReal + oy + poi.fOffsetSY;
                b.UpdateTime(now, true, false);
            }
            else return false;
            return true;
        }

        private static bool moving;                 // between the map's working out its time and its drawing, when it moves its view
        internal static void Moving(bool on) { moving = on; }

        /// <summary>The ship under the mouse, as the map shows them.</summary>
        internal static ShipDraw Nearest(GUIOrbitDraw gui, Vector2 at, float radius)
        {
            ShipDraw best = null;
            foreach (ShipDraw d in Ships(gui))
            {
                if (d == null || d.ship == null || d.ship.objSS == null) continue;
                Place p = Where(d.ship);
                Point off = d.GetPositionOffset();
                double x, y, x1, y1;
                gui.SolarToCanvas(p.X + off.X, p.Y + off.Y, out x, out y);
                gui.SolarToCanvas(p.X + off.X + d.fRadiusAU, p.Y + off.Y, out x1, out y1);
                float gap = (float)(MathUtils.GetDistance(at.x, at.y, x, y) - MathUtils.GetDistance(x, y, x1, y1));
                if (radius > gap) { radius = gap; best = d; }
            }
            return best;
        }

        // ------------------------------------------------------------- the drawing

        /// <summary>One ship as it is now, to be put back.</summary>
        private struct Kept
        {
            private ShipSitu s;
            private double x, y, vx, vy, w0, last, magnitude, ox, oy;
            private float rot, w, a;
            private bool bo, orbit, isBo;
            private List<Ostranauts.Core.Models.Tuple<double, Point>> path;

            internal static Kept Of(ShipSitu s)
            {
                return new Kept { s = s, x = s.vPosx, y = s.vPosy, vx = s.vVelX, vy = s.vVelY, ox = s.vBOOffsetx, oy = s.vBOOffsety, w0 = s.fOrbitW, last = s.fOrbitTimeLast, magnitude = s.fAccelMagSquaredLast,
                    rot = s.fRot, w = s.fW, a = s.fA, bo = s.bBOLocked, orbit = s.bOrbitLocked, isBo = s.bIsBO, path = s.aPathRecent };
            }

            internal void Put()
            {
                s.vPosx = x; s.vPosy = y; s.vVelX = vx; s.vVelY = vy; s.vBOOffsetx = ox; s.vBOOffsety = oy; s.fOrbitW = w0; s.fOrbitTimeLast = last; s.fAccelMagSquaredLast = magnitude;
                s.fRot = rot; s.fW = w; s.fA = a; s.bBOLocked = bo; s.bOrbitLocked = orbit; s.bIsBO = isBo; s.aPathRecent = path;
            }
        }

        private struct Rock { internal ShipSitu S; internal double X, Y; }

        private static readonly List<Kept> kept = new List<Kept>();
        private static readonly List<Rock> rocks = new List<Rock>();
        private static readonly List<KeyValuePair<ShipDraw, double>> guesses = new List<KeyValuePair<ShipDraw, double>>();
        private static bool set;

        /// <summary>Sets the clock and the ships to the time the map shows. Restore puts them back.</summary>
        internal static void Set(GUIOrbitDraw gui)
        {
            if (!On(gui)) return;
            List<ShipDraw> draws = Ships(gui);
            foreach (ShipDraw d in draws) if (d != null && d.ship != null && !d.ship.bDestroyed && d.ship.objSS != null) Where(d.ship);     // all worked out before any is moved
            CondOwner nav = gui.COSelfBase();
            if (nav.ship.objSS != null) Where(nav.ship);
            set = true;
            foreach (KeyValuePair<Ship, Place> p in places)
            {
                ShipSitu s = p.Key.objSS;
                if (s == null) continue;
                kept.Add(Kept.Of(s));
                // Off its rail, or the game would put it back where the rail has it.
                s.bBOLocked = s.bOrbitLocked = s.bIsBO = false;
                s.vPosx = p.Value.X; s.vPosy = p.Value.Y; s.vVelX = p.Value.VX; s.vVelY = p.Value.VY; s.fRot = p.Value.Theta;
                if (then - now > Trail) s.aPathRecent = null;
            }
            foreach (ShipDraw d in draws)
            {
                // A faint contact is drawn a random way off, thrown again every few seconds by the clock: not on this one.
                if (d == null || d.SignalVisibility == SignalVisibility.Visible) continue;
                guesses.Add(new KeyValuePair<ShipDraw, double>(d, Guess(d)));
                Guess(d) = double.MaxValue;
            }
            foreach (StellarObjectGroup g in Rocks(gui).Values)
            {
                if (g == null || g.BOAnchor == null || g.StellarObjectDraws.Count == 0) continue;
                g.BOAnchor.UpdateTime(now, true, false);
                double x = g.BOAnchor.dXReal, y = g.BOAnchor.dYReal;
                g.BOAnchor.UpdateTime(then, true, false);
                x = g.BOAnchor.dXReal - x; y = g.BOAnchor.dYReal - y;
                foreach (StellarObjectDraw d in g.StellarObjectDraws)
                {
                    ShipSitu s = d == null || d.StellarObject == null ? null : d.StellarObject.objSS;
                    if (s == null) continue;
                    rocks.Add(new Rock { S = s, X = s.vPosx, Y = s.vPosy });
                    s.vPosx += x; s.vPosy += y;
                }
            }
            StarSystem.fEpoch = then;
        }

        internal static void Restore()
        {
            if (!set) return;
            set = false;
            StarSystem.fEpoch = now;
            foreach (Kept k in kept) k.Put();
            foreach (Rock r in rocks) { r.S.vPosx = r.X; r.S.vPosy = r.Y; }
            foreach (KeyValuePair<ShipDraw, double> g in guesses) Guess(g.Key) = g.Value;
            kept.Clear();
            rocks.Clear();
            guesses.Clear();
            foreach (BodyOrbit b in CrewSim.system.aBOs.Values) if (b != null) b.UpdateTime(now);
        }

        internal static void Fail(Exception e)
        {
            Failed = true;          // the game's own look ahead from here on
            try { Close(); } catch (Exception) { }
            Report.Once("Showing the map at a later time failed", e);
        }
    }

    [HarmonyPatch(typeof(GUIOrbitDraw), "UpdateTime")]
    internal static class MapTimePatch
    {
        private static void Postfix(GUIOrbitDraw __instance)
        {
            if (MapThen.Failed) return;
            try { MapThen.Time(__instance); MapThen.Moving(true); }
            catch (Exception e) { MapThen.Fail(e); }
        }
    }

    [HarmonyPatch(typeof(NavPOI), "GetSXY")]
    internal static class MapPlacePatch
    {
        private static void Postfix(NavPOI __instance, ref double sx, ref double sy, ref Point __result)
        {
            if (MapThen.Failed) return;
            try { if (MapThen.Answer(__instance, ref sx, ref sy)) __result = new Point(sx, sy); }
            catch (Exception e) { MapThen.Fail(e); }
        }
    }

    /// <summary>What the map draws or measures by its points outside the drawing of the system itself.</summary>
    [HarmonyPatch]
    internal static class MapAskPatch
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(GUIOrbitDraw), "SetOldFollow");
            yield return AccessTools.Method(typeof(GUIOrbitDraw), "DrawCrossHair");
            yield return AccessTools.Method(typeof(GUIOrbitDraw), "DrawStationKeepingCrossHair");
        }

        private static void Prefix(GUIOrbitDraw __instance) { MapThen.Ask(__instance); }
        private static void Finalizer() { MapThen.Quiet(); }
    }

    [HarmonyPatch(typeof(GUIOrbitDraw), "FindNearestShipDraw")]
    internal static class MapShipPatch
    {
        private static bool Prefix(GUIOrbitDraw __instance, Vector2 canvasPos, float radius, double fTargetEpoch, ref ShipDraw __result)
        {
            if (!MapThen.On(__instance)) return true;
            try { __result = fTargetEpoch > StarSystem.fEpoch ? MapThen.Nearest(__instance, canvasPos, radius) : null; return false; }     // nothing on the map is where it is now
            catch (Exception e) { MapThen.Fail(e); return true; }
        }
    }

    [HarmonyPatch]
    internal static class MapBodyPatch
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(GUIOrbitDraw), "FindNearestBodyOrbit");
            yield return AccessTools.Method(typeof(GUIOrbitDraw), "FindNearestStellarObject");
        }

        private static bool Prefix(GUIOrbitDraw __instance, double fTargetEpoch) { return !MapThen.On(__instance) || fTargetEpoch > StarSystem.fEpoch; }
    }

    [HarmonyPatch(typeof(GUIOrbitDraw), "FindNearestNavPOI")]
    internal static class MapPickPatch
    {
        /// <summary>The game marks a target picked while looking ahead as one at that later place, for every readout on the console. Here it is just the target.</summary>
        private static void Postfix(GUIOrbitDraw __instance, NavPOI __result) { if (__result != null && MapThen.On(__instance)) __result.fTargetFuture = 0.0; }
    }

    /// <summary>However the map's frame ends, nothing is left asking.</summary>
    [HarmonyPatch(typeof(GUIOrbitDraw), "Update")]
    internal static class MapFramePatch
    {
        private static void Finalizer() { MapThen.Quiet(); MapThen.Moving(false); }
    }
}
