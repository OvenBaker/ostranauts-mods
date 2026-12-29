// Cruise being flown: engaging, letting go, and each tick of play. What thrust to order is CruiseModel.cs's business; this
// tells it what the ship is about to feel and hands its orders to the game.
//
// Like a plan (Flights.cs) it flies just before the game moves the solar system, once for each move, through the game's own
// Ship.Maneuver, so gas, rotor power, wear and noise are as if the pilot had done it, and it does not matter whether the console
// is open or how fast time runs. It never touches the ship's speed or place.
//
// A skip is another matter. The game takes one as a single step of hours, and asks the rotors for their electricity only
// frame by frame: a ship held up through one would fly for nothing. So the skip screen says no while Cruise is on, and any
// other long jump makes it let go and say so.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using SolarSystem;
using UnityEngine;

namespace Torchship.NavMods
{
    internal sealed class Cruising
    {
        internal Ship Ship;
        internal CondOwner Nav;             // the console whose module is flying
        internal string NavId;              // its name, for when losing power has put another in its place
        internal CruiseSet Set;
        internal CruiseOrder Last;          // what was ordered for the step just flown, as it went out
        internal double Jets = 1.0;         // what the thrusters really give, over what the ship's figures say
        internal double FeltX = double.NaN, FeltY, HadX, HadY;      // what those aboard felt through the last step and the thrust in it, m/s2; NaN before the first
        internal double Borne = double.PositiveInfinity;            // the most they have had to feel ever since it was engaged, m/s2
        internal bool Levelling = true;     // it has yet to come out of the climb or dive it was engaged in
        internal readonly CruiseTrim Trim = new CruiseTrim();
        internal Ship.EngineMode Mode;      // the console's, as last read
        internal bool Off;                  // it has let go, and its thrust is dying away
        internal bool Swung;                // it was turning the nose when it let go
        internal readonly HashSet<string> Alongside = new HashSet<string>();        // what was docked when it began
    }

    internal static class Cruise
    {
        internal const string OnKey = "crOn";
        internal const double Metres = 1.0 / 6.6845869117759804E-12;        // in an AU: the game's figure, for speeds
        private const double KmPerAu = 149597872.0;                         // and for bodies' sizes

        internal static bool Ours;
        private const double Astray = 10.0 * Math.PI / 180.0;
        internal static bool Trims = true;      // for the checks alone: what it would be without
        private static readonly List<Cruising> All = new List<Cruising>();
        private static StarSystem system;
        private static float nextLook;

        internal static bool Any { get { return All.Count > 0; } }

        internal static Cruising On(Ship ship)
        {
            for (int i = 0; i < All.Count; i++) if (!All[i].Off && ReferenceEquals(All[i].Ship, ship)) return All[i];
            return null;
        }

        /// <summary>Whether it is thrusting on this ship: on, or letting go gently.</summary>
        internal static bool Pushing(Ship ship)
        {
            for (int i = 0; i < All.Count; i++) if (ReferenceEquals(All[i].Ship, ship)) return true;
            return false;
        }

        internal static Cruising From(CondOwner nav)
        {
            for (int i = 0; i < All.Count; i++) if (!All[i].Off && ReferenceEquals(All[i].Nav, nav)) return All[i];
            return null;
        }

        /// <summary>The one flying this ship, or one docked to it: they move as one. off: the one letting go of it.</summary>
        private static Cruising Over(Ship ship, bool off = false)
        {
            DockGroup g = ship == null || ship.objSS == null ? null : ship.objSS._dockGroup;
            for (int i = 0; i < All.Count; i++) if (All[i].Off == off && (ReferenceEquals(All[i].Ship, ship) || (g != null && All[i].Ship.objSS != null && ReferenceEquals(All[i].Ship.objSS._dockGroup, g)))) return All[i];
            return null;
        }

        // ------------------------------------------------------------- what the ship is over, and what it feels

        /// <summary>The body Target Data and Air Data give range and speed against, or null in open space.</summary>
        internal static BodyOrbit Body(Ship ship)
        {
            ShipSitu at = ship == null ? null : ship.objSS;
            BodyOrbit b = at == null || string.IsNullOrEmpty(at.strBOPORShip) || CrewSim.system == null ? null : CrewSim.system.GetBO(at.strBOPORShip);
            if (b != null && b.IsPlaceholder()) b = b.boParent;
            return b == null || b.boParent == null || b.IsAsteroidField ? null : b;
        }

        /// <summary>From the body's middle to where the ship would touch its ground, m.</summary>
        internal static double Ground(Ship ship, BodyOrbit body) { return (body.fRadiusKM / KmPerAu + ship.objSS.GetRadiusAU()) * Metres; }

        private static double Weight(Ship s) { double m = s.Mass; return m > 0.0 && !double.IsInfinity(m) ? m : 0.0; }

        /// <summary>The lift and drag of the coming step, m/s2: the ship's own, or shared out by mass among all that are docked, as DockGroup has it.</summary>
        private static void Air(Ship ship, out double x, out double y)
        {
            DockGroup g = ship.DockGroup;
            double sum = 0.0;
            x = y = 0.0;
            if (g != null)
                foreach (DockGroupMember m in g.DockedShips)
                {
                    if (m == null || m.Ship == null || m.Ship.bDestroyed || m.Ship.objSS == null) continue;
                    double w = Weight(m.Ship);
                    ShipSitu s = m.Ship.objSS;
                    x += w * (s.vAccLift.x + s.vAccDrag.x);
                    y += w * (s.vAccLift.y + s.vAccDrag.y);
                    sum += w;
                }
            if (!(sum > 0.0)) { x = ship.objSS.vAccLift.x + ship.objSS.vAccDrag.x; y = ship.objSS.vAccLift.y + ship.objSS.vAccDrag.y; sum = 1.0; }
            x *= Metres / sum;
            y *= Metres / sum;
        }

        private static readonly Func<Ship, float> Momentum = Find();
        private static Func<Ship, float> Find()
        {
            MethodInfo m = AccessTools.Method(typeof(Ship), "GetRotorMomentum");
            return m == null ? null : (Func<Ship, float>)Delegate.CreateDelegate(typeof(Func<Ship, float>), null, m, false);
        }

        private static readonly AccessTools.FieldRef<Ship, double> Skill = AccessTools.FieldRefAccess<Ship, double>("fFuelEfficiencyMod");

        private static readonly AccessTools.FieldRef<Ship, float> Jets = AccessTools.FieldRefAccess<Ship, float>("fRCSCount");

        /// <summary>What a full order on one axis gives, m/s2, as Ship.Maneuver works it out: the rotors' part and the thrusters'. The mode is settled if it was AUTO.</summary>
        private static void Power(Ship ship, ref Ship.EngineMode mode, out double rotors, out double jets)
        {
            double strength = ship.LiftRotorsThrustStrength, grip = ship.CurrentRotorEfficiency, mass = Weight(ship);
            if (mode == Ship.EngineMode.AUTO) mode = strength > 0.0 && grip > 0.0 ? Ship.EngineMode.MIXED : Ship.EngineMode.RCS;
            IReadOnlyList<Ship> docked = ship.GetAllDockedShips();
            if (docked != null) foreach (Ship d in docked) if (d != null) mass += Weight(d);
            rotors = mode == Ship.EngineMode.RCS ? 0.0 : strength * grip / KmPerAu / Math.Max(mass, 0.01) * Metres;
            jets = mode == Ship.EngineMode.ROTOR ? 0.0 : ship.RCSAccelMax * Skill(ship) * Metres;
            if (!(rotors > 0.0) || double.IsInfinity(rotors)) rotors = 0.0;
            if (!(jets > 0.0) || double.IsInfinity(jets)) jets = 0.0;
        }

        /// <summary>The console's engine mode, as the game's own hold-thrust button reads it.</summary>
        private static Ship.EngineMode Mode(CondOwner nav)
        {
            Dictionary<string, string> map = Flights.Memory(nav);
            string s;
            int n;
            return map != null && map.TryGetValue("nKnobEngineMode", out s) && int.TryParse(s, out n) && n >= 0 && n <= 3 ? (Ship.EngineMode)n : Ship.EngineMode.RCS;
        }

        private static CruiseSight See(Ship ship, BodyOrbit body, double dt)
        {
            ShipSitu at = ship.objSS;
            double ax, ay;
            Air(ship, out ax, out ay);
            ax += at.vAccIn.x * Metres;
            ay += at.vAccIn.y * Metres;
            Vector2 pull = CrewSim.system.GetGravAccel(body, at);
            return new CruiseSight
            {
                X = (at.vPosx - body.dXReal) * Metres, Y = (at.vPosy - body.dYReal) * Metres,
                VX = (at.vVelX - body.dVelX) * Metres, VY = (at.vVelY - body.dVelY) * Metres,
                Rot = at.fRot, Spin = at.fW, Dt = dt,
                PullX = pull.x * Metres + ax, PullY = pull.y * Metres + ay, AirX = ax, AirY = ay,
                Floor = Ground(ship, body) + CruiseKeys.LowestKm * 500.0
            };
        }

        /// <summary>The orders for the stretch of dt seconds about to be flown.</summary>
        private static void Fly(Cruising c, BodyOrbit body, double dt)
        {
            Ship ship = c.Ship;
            ShipSitu at = ship.objSS;
            if (!c.Off) c.Mode = Mode(c.Nav);
            Ship.EngineMode mode = c.Mode;
            double rotors, jets;
            Power(ship, ref mode, out rotors, out jets);
            CruiseSight s = See(ship, body, dt);
            s.Full = rotors + jets * c.Jets;
            s.Twist = mode == Ship.EngineMode.RCS || Momentum == null ? 0.0 : Momentum(ship);
            if (double.IsNaN(c.FeltX)) Feel(c, s, at.vAccRCS.x * Metres, at.vAccRCS.y * Metres);
            s.FeltX = c.FeltX;
            s.FeltY = c.FeltY;
            c.Borne = Math.Min(c.Borne, Math.Sqrt(c.FeltX * c.FeltX + c.FeltY * c.FeltY));
            s.Borne = c.Borne;
            s.Levelling = c.Levelling;
            s.HadX = c.HadX;
            s.HadY = c.HadY;
            if (c.Off) { s.Swung = c.Swung; s.Nose = c.Trim.Stop(dt); }
            else if (Trims) s.Nose = Trim(c, s, body, mode);
            CruiseOrder o = AirAhead.On ? Ahead(c, ref s, body) : Order(c, s);
            c.Set.Angle += s.Nose * dt;
            if (double.IsNaN(c.Trim.Goal)) c.Set.Angle = Math.IEEERemainder(c.Set.Angle, 2.0 * Math.PI);
            c.Levelling = o.Levelling;
            at.vAccRCS = Vector2.zero;
            at.fA = 0f;
            Ours = true;
            try { ship.Maneuver((float)o.X, (float)o.Y, (float)o.R, 0, (float)dt, mode); }
            finally { Ours = false; }
            // A sputtering thruster, in the one mode that fires both, leaves the game dividing nothing by nothing.
            if (float.IsNaN(at.vAccRCS.x) || float.IsNaN(at.vAccRCS.y)) at.vAccRCS = Vector2.zero;
            double got = at.vAccRCS.magnitude * Metres, asked = Math.Sqrt(o.X * o.X + o.Y * o.Y);
            if (rotors + jets <= 0.0) o.X = o.Y = 0.0;
            // Hot-gas jets push harder than the ship's figures say, worn ones less.
            bool dead = got < 0.05 * asked * s.Full;
            double cos = Math.Cos(s.Rot), sin = Math.Sin(s.Rot), sure = dead ? 0.0 : s.Full;
            Feel(c, s, (o.X * cos - o.Y * sin) * sure, (o.X * sin + o.Y * cos) * sure);
            if (!dead && jets > 0.0 && asked > 0.002) c.Jets += (Math.Max(0.02, Math.Min(5.0, (got / asked - rotors) / jets)) - c.Jets) * dt / (dt + 2.0);
            c.Last = o;
        }

        /// <summary>How fast to turn the nose through this step, towards the angle at which level flight takes the least work.</summary>
        private static double Trim(Cruising c, CruiseSight s, BodyOrbit body, Ship.EngineMode mode)
        {
            Ship ship = c.Ship;
            double r = Math.Sqrt(s.X * s.X + s.Y * s.Y), along = (s.VY * s.X - s.VX * s.Y) / r, before = c.Set.Angle;
            Vector2 pull = CrewSim.system.GetGravAccel(body, ship.objSS);
            TrimSight t = new TrimSight
            {
                Weight = pull.magnitude * Metres - along * along / r, Full = s.Full, Along = along, Rise = (s.VX * s.X + s.VY * s.Y) / r,
                Climb = c.Last.Climb, Set = c.Set.Speed, Way = c.Set.Way, Levelling = c.Levelling, Dt = s.Dt,
                Burn = mode == Ship.EngineMode.ROTOR ? 0.0 : 0.728 * Jets(ship) * Skill(ship), Aboard = ship.GetRCSRemain,
                Air = (double at, double on, double rise, out double up, out double push) => AirAhead.Lying(ship, body, pull, at, on, rise, out up, out push)
            };
            // A ship that cannot turn, or has not stopped the spin she had, is trimmed from where she lies.
            double lean = CruiseLaw.Lean(s.X, s.Y, s.Rot);
            if (Math.Abs(Math.IEEERemainder(lean - before, 2.0 * Math.PI)) > Astray) { c.Set.Angle = lean; c.Trim.Lost(); }
            return c.Trim.Turn(t, c.Set.Angle);
        }

        private static CruiseOrder Order(Cruising c, CruiseSight s) { return c.Off ? CruiseLaw.Fade(s) : CruiseLaw.Step(c.Set, s); }

        /// <summary>
        /// The order when the air answers to the thrust: the one that is right for the push it will itself bring about. The push is
        /// guessed, an order worked out for it, and the guess put right by what that order would really bring, until they agree.
        /// In thick air and a long step the push gives way almost as much as the thrust changes, and more across the hull than
        /// along it, so each round learns from the last how the two hang together (Broyden's method).
        /// </summary>
        private static CruiseOrder Ahead(Cruising c, ref CruiseSight s, BodyOrbit body)
        {
            Vector2 pull = CrewSim.system.GetGravAccel(body, c.Ship.objSS);
            // The game moves the body before the ship, so what RealLift is told of its pull points to where it will be by then.
            Vector2 told = CrewSim.system.GetGravAccelPoint(body, c.Ship.objSS.vPosx - body.dVelX * s.Dt, c.Ship.objSS.vPosy - body.dVelY * s.Dt);
            double inX = c.Ship.objSS.vAccIn.x * Metres, inY = c.Ship.objSS.vAccIn.y * Metres, x, y, least = double.PositiveInfinity;
            double cos = Math.Cos(s.Rot), sin = Math.Sin(s.Rot);
            CruiseOrder best = Order(c, s);
            if (!AirAhead.Push(c.Ship, s.Dt, s.HadX, s.HadY, told, s.Spin, out x, out y)) return best;
            double a = 1.0, b = 0.0, d = 0.0, e = 1.0, wasX = 0.0, wasY = 0.0, stepX = 0.0, stepY = 0.0;       // the guess is moved by (a b; d e) times what it is out by
            for (int i = 0; i < 12; i++)
            {
                CruiseSight t = s;
                t.AirX = x + inX;
                t.AirY = y + inY;
                t.PullX = pull.x * Metres + t.AirX;
                t.PullY = pull.y * Metres + t.AirY;
                CruiseOrder o = Order(c, t);
                double px, py;
                if (!AirAhead.Push(c.Ship, s.Dt, (o.X * cos - o.Y * sin) * s.Full, (o.X * sin + o.Y * cos) * s.Full, told, s.Spin + (o.R + s.Twist) * s.Dt, out px, out py)) return best;
                double outX = px - x, outY = py - y, off = outX * outX + outY * outY;
                if (off < least) { least = off; best = o; s = t; }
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
                if (!(far <= most)) { if (double.IsNaN(far)) return best; stepX *= most / far; stepY *= most / far; }
                x += stepX;
                y += stepY;
            }
            return best;
        }

        /// <summary>Remembers what those aboard feel with this thrust: the sum the game takes for it.</summary>
        private static void Feel(Cruising c, CruiseSight s, double x, double y)
        {
            c.HadX = x;
            c.HadY = y;
            c.FeltX = x + s.AirX;
            c.FeltY = y + s.AirY;
        }

        // ------------------------------------------------------------- engaging, tuning and letting go

        /// <summary>Holds this console's ship as it goes now. Null if it does, else why not.</summary>
        internal static string Engage(CondOwner nav)
        {
            Ship ship = nav == null ? null : nav.ship;
            if (ship == null || ship.objSS == null) return "NO SHIP";
            if (Over(ship) != null) return "ANOTHER CRUISE IS ON";
            if (Flights.Held(ship)) return "SHIP HELD: UNDOCK FIRST";
            if (Flights.On(ship) != null) return "FLIGHT PLAN IS RUNNING";
            if (Piloted(ship)) return "AUTOPILOT IS ON";
            BodyOrbit body = Body(ship);
            if (body == null) return "NO PLANET TO HOLD TO";
            CruiseSight s = See(ship, body, 1.0);
            double r = Math.Sqrt(s.X * s.X + s.Y * s.Y), along = (s.VY * s.X - s.VX * s.Y) / r, lean = CruiseLaw.Lean(s.X, s.Y, s.Rot);
            bool hover = Math.Abs(along) < CruiseLaw.Hover;
            Cruising c = new Cruising { Ship = ship, Nav = nav, NavId = nav.strID };
            // From a hover, a speed set later goes the way the nose leans, or anticlockwise with the nose straight up or down.
            c.Set = new CruiseSet { Body = body.strName, Radius = Math.Max(r, Ground(ship, body) + CruiseKeys.LowestKm * 1000.0), Speed = hover ? 0.0 : Math.Abs(along), Angle = lean,
                Way = hover ? (Math.Sin(lean) < -0.05 ? -1 : 1) : along < 0.0 ? -1 : 1 };
            Cruising going = Over(ship, true);      // on again while still letting go
            if (going != null) All.Remove(going);
            Begin(c);
            return null;
        }

        /// <summary>ENGAGE was pressed and nothing will come of it: the button stays dark, and this says why.</summary>
        internal static void Refuse(Ship ship, string why)
        {
            string say = "Cruise did not engage: " + why.ToLowerInvariant() + ".";
            if (ship != null) ship.LogAdd(say, StarSystem.fEpoch, true);
            Say.Crew(ship, say, "Bad");
            Say.Alarm(ship, say);
        }

        private static void Begin(Cruising c)
        {
            foreach (Ship d in c.Ship.GetAllDockedShips()) if (d != null) c.Alongside.Add(d.strRegID);
            All.Add(c);         // first, so the ship cannot be put back on rails
            if (c.Ship.objSS.bOrbitLocked) { c.FeltX = c.FeltY = 0.0; c.Ship.UnlockFromOrbit(); }       // held to an orbit nothing is felt
        }

        internal static double AltitudeKm(Cruising c)
        {
            BodyOrbit body = Body(c.Ship);
            return body == null ? double.NaN : (c.Set.Radius - Ground(c.Ship, body)) / 1000.0;
        }

        /// <summary>A press of a key: row 0 is altitude, 1 airspeed.</summary>
        internal static void Tune(Cruising c, int row, bool coarse, int way, bool fast)
        {
            BodyOrbit body = Body(c.Ship);
            if (body == null) return;
            if (row == 0) c.Set.Radius = CruiseKeys.Altitude(AltitudeKm(c), coarse, way, fast) * 1000.0 + Ground(c.Ship, body);
            else c.Set.Speed = CruiseKeys.Speed(c.Set.Speed, coarse, way, fast);
        }

        /// <summary>Another pilot has the ship, or one docked to it: station keeping, hold thrust, a plotted course.</summary>
        private static bool Piloted(Ship ship)
        {
            if (ship.objSS.HasNavData() || AIShipManager.GetAIShipByRegID(ship.strRegID) != null) return true;
            IReadOnlyList<Ship> docked = ship.GetAllDockedShips();
            if (docked != null) foreach (Ship d in docked) if (d != null && d.objSS != null && d.objSS.HasNavData()) return true;
            return false;
        }

        /// <summary>
        /// Lets go, and says why once: in the ship's log and the crew's, and unless it was the pilot's own hand on the
        /// console, on the console's screen with its alarm. Never on the panel, which has only print and lamps. idle: nobody else is thrusting, so its thrust dies away gently, or stops if there is no flying left to do.
        /// </summary>
        internal static void Drop(Cruising c, string why, bool own = false, bool idle = true)
        {
            if (c.Off || !All.Remove(c)) return;
            CondOwner nav = c.Nav;
            // A console that loses its power is a new thing under the old one's name.
            if (nav == null || nav.bDestroyed) { nav = null; if (DataHandler.mapCOs != null && c.NavId != null) DataHandler.mapCOs.TryGetValue(c.NavId, out nav); }
            Dictionary<string, string> map = Flights.Memory(nav);
            if (map != null) map.Remove(OnKey);
            if (c.Ship == null || c.Ship.bDestroyed || c.Ship.objSS == null) return;
            if (idle) { c.Off = true; c.Swung = c.Trim.Rate != 0.0; All.Add(c); }
            string say = "Cruise is off: " + why.ToLowerInvariant() + ".";
            c.Ship.LogAdd(say, StarSystem.fEpoch, true);
            Say.Crew(c.Ship, say, own ? "Neutral" : "Bad");
            if (!own) Say.Alarm(c.Ship, say);
        }

        // ------------------------------------------------------------- each tick

        /// <summary>Before the game moves the solar system on by dt.</summary>
        internal static void Before(StarSystem sys, double dt)
        {
            if (!ReferenceEquals(sys, system)) { system = sys; All.Clear(); nextLook = 0f; }        // another save
            if (!(dt > 0.0)) return;
            if (Time.unscaledTime >= nextLook || dt >= Flights.SkipFrom) { nextLook = Time.unscaledTime + 1f; Look(); }
            Step(sys, dt);
        }

        internal static void Step(StarSystem sys, double dt)
        {
            for (int i = All.Count - 1; i >= 0; i--) if (!All[i].Off) Hold(All[i], dt);
            for (int i = All.Count - 1; i >= 0; i--) if (All[i].Off) Ease(All[i], dt);
        }

        private static void Hold(Cruising c, double dt)
        {
            bool own, idle;
            string why = Trouble(c, dt, out own, out idle);
            if (why != null) { Drop(c, why, own, idle); return; }
            if (c.Ship.objSS.bOrbitLocked) c.Ship.UnlockFromOrbit();
            Fly(c, Body(c.Ship), dt);
        }

        /// <summary>One more step of letting go: until the thrust is gone, or there is somebody else flying or nothing left to fly.</summary>
        private static void Ease(Cruising c, double dt)
        {
            Ship ship = c.Ship;
            if (ship == null || ship.bDestroyed || ship.objSS == null) { All.Remove(c); return; }
            if (Say.Hand(ship) || Flights.On(ship) != null || Piloted(ship)) { All.Remove(c); return; }
            BodyOrbit body = Body(ship);
            if (body != null && !Flights.Held(ship) && dt < Flights.SkipFrom)
            {
                Fly(c, body, dt);
                if (Math.Abs(c.Last.X) + Math.Abs(c.Last.Y) > 1e-5 || c.Trim.Rate != 0.0) return;
            }
            All.Remove(c);
            Ours = true;
            try { ship.Maneuver(0f, 0f, 0f, 0, 0.01f); }
            finally { Ours = false; }
        }

        /// <summary>Why it must let go now, or null.</summary>
        private static string Trouble(Cruising c, double dt, out bool own, out bool idle)
        {
            own = false;
            idle = true;
            Ship ship = c.Ship;
            if (ship == null || ship.bDestroyed || ship.objSS == null) return "SHIP LOST";
            CondOwner nav = c.Nav;
            if (nav == null || nav.bDestroyed || nav.HasCond("IsOff")) return "CONSOLE HAS NO POWER";
            if (!ReferenceEquals(nav.ship, ship)) return "CONSOLE REMOVED";
            if (Say.Hand(ship)) { own = true; idle = false; return "HAND ON THE CONTROLS"; }
            if (Flights.On(ship) != null) { own = true; idle = false; return "FLIGHT PLAN RUNNING"; }
            if (Piloted(ship)) { own = true; idle = false; return "AUTOPILOT HAS THE SHIP"; }
            if (Flights.Held(ship)) return "SHIP DOCKED OR MOORED";
            foreach (Ship d in ship.GetAllDockedShips()) if (d != null && !c.Alongside.Contains(d.strRegID)) return "SHIP DOCKED";
            BodyOrbit body = Body(ship);
            if (body == null || body.strName != c.Set.Body) return body == null ? "NO PLANET TO HOLD TO" : "NEARER " + body.strName.ToUpperInvariant() + " NOW";
            if (dt >= Flights.SkipFrom) return "CANNOT HOLD THROUGH A TIME SKIP";
            return null;
        }

        /// <summary>Once a second: a module that has gone lets go, and one that a loaded save had engaged is taken up again.</summary>
        internal static void Look()
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (!All[i].Off && All[i].Nav != null && !All[i].Nav.bDestroyed && !CruiseChip.In(All[i].Nav, false)) Drop(All[i], CruiseChip.In(All[i].Nav, true) ? "MODULE DAMAGED" : "MODULE REMOVED");
            if (CrewSim.coPlayer == null || CrewSim.coPlayer.ship == null) return;
            Resume(CrewSim.coPlayer.ship);
            foreach (Ship s in CrewSim.coPlayer.ship.GetAllDockedShips()) Resume(s);
        }

        private static void Resume(Ship ship)
        {
            if (ship == null || ship.objSS == null || ship.aNavs == null) return;
            foreach (CondOwner nav in ship.aNavs)
            {
                Dictionary<string, string> map = Flights.Memory(nav);
                string at;
                CruiseSet set;
                if (map == null || !map.TryGetValue(OnKey, out at)) continue;
                map.Remove(OnKey);
                if (Over(ship) != null || !CruiseSet.Read(at, out set) || !CruiseChip.In(nav, false)) continue;
                Begin(new Cruising { Ship = ship, Nav = nav, NavId = nav.strID, Set = set });
                return;
            }
        }

        /// <summary>The game is about to save this console, or has: what is held goes in for the save alone, so a console that changes its form in play does not carry it over.</summary>
        internal static void Saving(CondOwner nav, bool done)
        {
            Cruising c = All.Count == 0 ? null : From(nav);
            Dictionary<string, string> map = c == null ? null : Flights.Memory(nav);
            if (map == null) return;
            if (done) map.Remove(OnKey); else map[OnKey] = c.Set.Write();
        }

        /// <summary>The ships on Cruise, for the skip screen, or null if there are none; and what one of them is over.</summary>
        internal static string Names()
        {
            List<string> all = new List<string>();
            foreach (Cruising c in All) if (!c.Off && c.Ship != null && !c.Ship.bDestroyed) all.Add(c.Ship.strRegID);
            return all.Count == 0 ? null : string.Join(", ", all.ToArray());
        }

        internal static BodyOrbit Under()
        {
            foreach (Cruising c in All) if (!c.Off) { BodyOrbit b = Body(c.Ship); if (b != null) return b; }
            return null;
        }

        /// <summary>Something calls for thrust on a ship. False to drop the call.</summary>
        internal static bool Asked(Ship ship, float x, float y, float r)
        {
            if (Ours || All.Count == 0) return true;
            Cruising c = Over(ship), going = c == null ? Over(ship, true) : null;
            if (c == null && going == null) return true;
            if (!Flights.Ours && Math.Abs(x) + Math.Abs(y) + Math.Abs(r) <= 1E-05f) return false;        // the console, with nothing pressed
            if (c == null) { All.Remove(going); return true; }
            Drop(c, Flights.Ours ? "FLIGHT PLAN RUNNING" : Piloted(ship) ? "AUTOPILOT HAS THE SHIP" : "HAND ON THE CONTROLS", true, false);
            return true;
        }
    }

    /// <summary>The console's screens: whether the pilot has a thrust or turn key down, and the alarm.</summary>
    internal static class Say
    {
        /// <summary>A key down on the nav or docking screen of this ship or one docked to it. With the throttle at 0 the key orders nothing, and it is still a hand on the controls.</summary>
        internal static bool Hand(Ship ship)
        {
            GUIOrbitDraw nav = GUIOrbitDraw.Instance;
            if (!ReferenceEquals(nav, null) && nav != null && nav.PlayerThrusting && Same(nav.COSelfBase(), ship)) return true;
            GUIDockSys dock = CrewSim.goUI == null ? null : CrewSim.goUI.GetComponent<GUIDockSys>();
            return dock != null && dock.PlayerThrusting && Same(dock.COSelf, ship);
        }

        private static bool Same(CondOwner nav, Ship ship)
        {
            return nav != null && nav.ship != null && (ReferenceEquals(nav.ship, ship) || (ship.objSS._dockGroup != null && nav.ship.objSS != null && ReferenceEquals(nav.ship.objSS._dockGroup, ship.objSS._dockGroup)));
        }

        /// <summary>To the crew's log, for whoever is aboard.</summary>
        internal static void Crew(Ship ship, string say, string colour)
        {
            CondOwner crew = CrewSim.coPlayer;
            if (crew != null && ReferenceEquals(crew.ship, ship)) crew.LogMessage(say, colour, crew.strName);
        }

        /// <summary>On the console's screen with its alarm, if it is open.</summary>
        internal static void Alarm(Ship ship, string say)
        {
            GUIOrbitDraw nav = GUIOrbitDraw.Instance;
            if (!ReferenceEquals(nav, null) && nav != null && Same(nav.COSelfBase(), ship)) nav.CGClampWarning(say.ToUpperInvariant(), true);
        }
    }

    // ------------------------------------------------------------- hooks

    [HarmonyPatch(typeof(StarSystem), "Update", new Type[] { typeof(double) })]
    internal static class CruiseTickPatch
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(StarSystem __instance, double fTimeDelta)
        {
            try { Cruise.Before(__instance, fTimeDelta); }
            catch (Exception e) { Report.Once("Flying on Cruise failed", e); }
        }
    }

    [HarmonyPatch(typeof(Ship), "Maneuver")]
    internal static class CruiseHandsPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Ship __instance, float fX, float fY, float fR)
        {
            try { return Cruise.Asked(__instance, fX, fY, fR); }
            catch (Exception e) { Report.Once("Watching the controls for Cruise failed", e); return true; }
        }
    }

    // The game puts a ship that is not thrusting on rails, where thrust does nothing. Not one on Cruise, nor what is docked to it.
    [HarmonyPatch(typeof(Ship), "CanFollowOrbit")]
    internal static class CruiseNoRailsPatch
    {
        private static void Postfix(Ship __instance, ref bool __result) { if (__result && Cruise.Any && Cruise.Pushing(__instance)) __result = false; }
    }

    [HarmonyPatch(typeof(DockGroup), "CanFollowOrbit")]
    internal static class CruiseNoGroupRailsPatch
    {
        private static void Postfix(DockGroup __instance, ref bool __result)
        {
            if (!__result || !Cruise.Any) return;
            foreach (DockGroupMember m in __instance.DockedShips) if (m != null && Cruise.Pushing(m.Ship)) { __result = false; return; }
        }
    }

    [HarmonyPatch(typeof(Ship), "LockToOrbit")]
    internal static class CruiseNoLockPatch
    {
        private static bool Prefix(Ship __instance, ref BodyOrbit __result)
        {
            if (!Cruise.Any || !Cruise.Pushing(__instance)) return true;
            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(CondOwner), "GetJSONSave")]
    internal static class CruiseSavePatch
    {
        private static void Prefix(CondOwner __instance) { Put(__instance, false); }
        private static Exception Finalizer(CondOwner __instance, Exception __exception) { Put(__instance, true); return __exception; }
        private static void Put(CondOwner nav, bool done)
        {
            try { Cruise.Saving(nav, done); }
            catch (Exception e) { Report.Once("Saving Cruise failed", e); }
        }
    }

    /// <summary>The skip screen refuses a skip that it sees end in something now, so while any ship is on Cruise that is what it is told.</summary>
    [HarmonyPatch(typeof(GUIFFWD), "GetCollisionInfo")]
    internal static class CruiseNoSkipPatch
    {
        private static readonly AccessTools.FieldRef<GUIFFWD, BodyOrbit> Struck = AccessTools.FieldRefAccess<GUIFFWD, BodyOrbit>("boCollision");
        private static readonly AccessTools.FieldRef<GUIFFWD, double> When = AccessTools.FieldRefAccess<GUIFFWD, double>("fCollisionTime");

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(GUIFFWD __instance, ref string __result)
        {
            try
            {
                string who = Cruise.Names();
                if (who == null) return;
                BodyOrbit body = Cruise.Under();
                if (body == null) return;
                Struck(__instance) = body;
                When(__instance) = 0.0;
                __result = "Checking flight path... CRUISE IS ON (" + who + "). It cannot hold a ship up through a time skip. Turn it off, and leave the ship where it will not fall.\n";
            }
            catch (Exception e) { Report.Once("Telling the skip screen about Cruise failed", e); }
        }
    }
}
