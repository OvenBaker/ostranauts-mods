// The air's push through the step about to be flown, under Ad Aspera's RealLift. The game works lift and drag out after a ship
// has moved and holds them for the next steps, so what a ship has is what she is about to feel. RealLift works them out as
// she takes the step, thrust and all, after Cruise has given its order. This has Ad Aspera's own routines do that sum
// early, for the thrust Cruise has in mind. They are found by name, since they are not for other mods: if they are not there,
// or RealLift is off, Cruise goes by what the ship has.
using System;
using HarmonyLib;
using SolarSystem;
using UnityEngine;

namespace Torchship.NavMods
{
    internal static class AirAhead
    {
        private static readonly Type Air = typeof(AdAspera.OrbitFrame).Assembly.GetType("AdAspera.RealLiftAir");
        private static readonly Func<bool> Real = Find<Func<bool>>("get_On");
        private static readonly Func<Ship, bool> Felt = Find<Func<Ship, bool>>("Felt");
        private static readonly Action<Ship, double, double> Alone = Find<Action<Ship, double, double>>("Alone");
        private static readonly Action<DockGroup, ShipSitu, double, double> Share = Find<Action<DockGroup, ShipSitu, double, double>>("Share");
        private static bool broken;

        private static T Find<T>(string name) where T : class
        {
            System.Reflection.MethodInfo m = Air == null ? null : AccessTools.DeclaredMethod(Air, name);
            return m == null ? null : Delegate.CreateDelegate(typeof(T), null, m, false) as T;
        }

        internal static bool Found { get { return Real != null && Felt != null && Alone != null && Share != null; } }

        private static readonly Action<Ship, Vector2> Own = Delegate.CreateDelegate(typeof(Action<Ship, Vector2>), null, AccessTools.DeclaredMethod(typeof(Ship), "CalculateLiftDrag"), false) as Action<Ship, Vector2>;

        /// <summary>
        /// What the air would do, m/s2 up and along the horizon anticlockwise, if she flew here at these speeds with her nose this
        /// far from straight up: asked of Ad Aspera's routine under RealLift, else of the game's own. Docked ships as one. She is
        /// put so for the asking alone, and left as she was.
        /// </summary>
        internal static bool Lying(Ship ship, BodyOrbit body, Vector2 pull, double lean, double along, double rise, out double up, out double on)
        {
            up = on = 0.0;
            DockGroup g = ship.objSS._dockGroup;
            ShipSitu s = g != null && g.Anchor != null ? g.Anchor : ship.objSS;
            bool one = ReferenceEquals(s, ship.objSS), real = On;
            if (real ? one && !Felt(ship) : Own == null) return false;
            double x = s.vPosx - body.dXReal, y = s.vPosy - body.dYReal, r = Math.Sqrt(x * x + y * y), vx = s.vVelX, vy = s.vVelY;
            if (!(r > 0.0)) return false;
            x /= r; y /= r;
            float rot = s.fRot, to = (float)(Math.Atan2(y, x) - Math.PI / 2.0 + lean);
            int n = one ? 1 : g.DockedShips.Count;
            if (kept.Length < 2 * n + 2) Array.Resize(ref kept, 2 * n + 2);
            kept[0] = s.vAccLift; kept[1] = s.vAccDrag;
            for (int i = 0; i < n && !one; i++)
            {
                Ship d = g.DockedShips[i] == null ? null : g.DockedShips[i].Ship;
                if (d != null && d.objSS != null) { kept[2 * i + 2] = d.objSS.vAccLift; kept[2 * i + 3] = d.objSS.vAccDrag; }
            }
            try
            {
                if (!one) to -= ship.objSS._dockOffsetRot;
                s.fRot = to;
                s.vVelX = body.dVelX + (rise * x - along * y) / Cruise.Metres;
                s.vVelY = body.dVelY + (rise * y + along * x) / Cruise.Metres;
                Vector2 push;
                if (real)
                {
                    // No step to come: the push at this moment, whatever else pushes her.
                    if (one) Alone(ship, 0.0, 0.0); else Share(g, s, 0.0, 0.0);
                    push = s.vAccLift + s.vAccDrag;
                }
                else if (one) { Own(ship, pull); push = s.vAccLift + s.vAccDrag; }
                else
                {
                    push = Vector2.zero;
                    double all = 0.0;
                    for (int i = 0; i < n; i++)
                    {
                        Ship d = g.DockedShips[i] == null ? null : g.DockedShips[i].Ship;
                        if (d == null || d.bDestroyed || d.objSS == null) continue;
                        double m = d.Mass;
                        if (!(m > 0.0) || double.IsInfinity(m)) continue;
                        all += m;
                        if (kept[2 * i + 2].x == 0f && kept[2 * i + 2].y == 0f && kept[2 * i + 3].x == 0f && kept[2 * i + 3].y == 0f) continue;       // the game gives no air to one that is not loaded in full
                        float was = d.objSS.fRot;
                        d.objSS.fRot = to + d.objSS._dockOffsetRot;
                        try { Own(d, pull); }
                        finally { d.objSS.fRot = was; }
                        push += (d.objSS.vAccLift + d.objSS.vAccDrag) * (float)m;
                    }
                    if (all > 0.0) push /= (float)all;
                }
                up = (push.x * x + push.y * y) * Cruise.Metres;
                on = (push.y * x - push.x * y) * Cruise.Metres;
                return !double.IsNaN(up + on) && !double.IsInfinity(up + on);
            }
            catch (Exception e) { Report.Once("Cruise could not ask what the air does at another angle", e); return false; }
            finally
            {
                s.fRot = rot; s.vVelX = vx; s.vVelY = vy;
                s.vAccLift = kept[0]; s.vAccDrag = kept[1];
                for (int i = 0; i < n && !one; i++)
                {
                    Ship d = g.DockedShips[i] == null ? null : g.DockedShips[i].Ship;
                    if (d != null && d.objSS != null) { d.objSS.vAccLift = kept[2 * i + 2]; d.objSS.vAccDrag = kept[2 * i + 3]; }
                }
            }
        }

        private static Vector2[] kept = new Vector2[8];

        /// <summary>Whether a ship's push is still to be worked out as she takes the step.</summary>
        internal static bool On { get { return !broken && Found && Real(); } }

        /// <summary>What a module would order, as shares of full thrust in the ship's own axes, if the air pushed so.</summary>
        internal delegate void Answer(double airX, double airY, out double x, out double y, out double r);

        /// <summary>
        /// The push that goes with the thrust it calls forth. It is guessed, an order worked out for it, and the guess put right
        /// by what that order would really bring, until they agree. In thick air and a long step the push gives way almost as
        /// much as the thrust changes, and more across the hull than along it, so each round learns from the last how the two
        /// hang together (Broyden's method). False if nothing better than what the ship has now is to be had.
        /// </summary>
        internal static bool Agree(Ship ship, BodyOrbit body, double dt, double rot, double spin, double twist, double full, double hadX, double hadY, Answer order, out double airX, out double airY)
        {
            // The game moves the body before the ship, so what RealLift is told of its pull points to where it will be by then.
            Vector2 told = CrewSim.system.GetGravAccelPoint(body, ship.objSS.vPosx - body.dVelX * dt, ship.objSS.vPosy - body.dVelY * dt);
            double x, y, least = double.PositiveInfinity, cos = Math.Cos(rot), sin = Math.Sin(rot);
            airX = airY = 0.0;
            if (!Push(ship, dt, hadX, hadY, told, spin, out x, out y)) return false;
            bool any = false;
            double a = 1.0, b = 0.0, d = 0.0, e = 1.0, wasX = 0.0, wasY = 0.0, stepX = 0.0, stepY = 0.0;       // the guess is moved by (a b; d e) times what it is out by
            for (int i = 0; i < 12; i++)
            {
                double ox, oy, r, px, py;
                order(x, y, out ox, out oy, out r);
                if (!Push(ship, dt, (ox * cos - oy * sin) * full, (ox * sin + oy * cos) * full, told, spin + (r + twist) * dt, out px, out py)) return any;
                double outX = px - x, outY = py - y, off = outX * outX + outY * outY;
                if (off < least) { least = off; airX = x; airY = y; any = true; }
                if (off < 1e-6) break;
                if (i > 0)
                {
                    double lessX = wasX - outX, lessY = wasY - outY, hx = a * lessX + b * lessY, hy = d * lessX + e * lessY, by = stepX * hx + stepY * hy;
                    if (Math.Abs(by) > 1e-9 * (stepX * stepX + stepY * stepY))
                    {
                        double ux = (stepX - hx) / by, uy = (stepY - hy) / by, vx = stepX * a + stepY * d, vy = stepX * b + stepY * e;
                        a += ux * vx; b += ux * vy; d += uy * vx; e += uy * vy;
                    }
                }
                wasX = outX;
                wasY = outY;
                stepX = a * outX + b * outY;
                stepY = d * outX + e * outY;
                double far = Math.Sqrt(stepX * stepX + stepY * stepY), most = 20.0 * Math.Sqrt(off);
                if (!(far <= most)) { if (double.IsNaN(far)) return any; stepX *= most / far; stepY *= most / far; }
                x += stepX;
                y += stepY;
            }
            return any;
        }

        /// <summary>
        /// The mean push, m/s2, over the coming dt seconds, with this thrust (m/s2, on the map), pull and turning speed held
        /// through it. It is written where the ship keeps her lift and drag, and written there again when she takes the step.
        /// </summary>
        internal static bool Push(Ship ship, double dt, double thrustX, double thrustY, Vector2 pull, double spin, out double x, out double y)
        {
            x = y = 0.0;
            DockGroup g = ship.objSS._dockGroup;
            ShipSitu s = g != null && g.Anchor != null ? g.Anchor : ship.objSS;
            Vector2 rcs = s.vAccRCS, ex = s.vAccEx;
            float turn = s.fW;
            try
            {
                // A ship by herself that the game has not yet given air since RealLift came on has none until it does, a third of a second at most.
                if (g == null && !Felt(ship)) return true;
                s.vAccRCS = new Vector2((float)(thrustX / Cruise.Metres), (float)(thrustY / Cruise.Metres));
                s.vAccEx = pull;
                s.fW = (float)spin;
                // A step of no length: she and the body are both where they are now. The push is for the dt to come.
                if (ReferenceEquals(s, ship.objSS)) Alone(ship, 0.0, dt); else Share(g, s, 0.0, dt);
                x = ((double)s.vAccLift.x + s.vAccDrag.x) * Cruise.Metres;
                y = ((double)s.vAccLift.y + s.vAccDrag.y) * Cruise.Metres;
                return !double.IsNaN(x + y);
            }
            catch (Exception e) { broken = true; Report.Once("Cruise could not look ahead at RealLift's push", e); return false; }
            finally { s.vAccRCS = rcs; s.vAccEx = ex; s.fW = turn; }
        }
    }
}
