// The Approach module flying: engaging, letting go, and each tick of play. What thrust to order is ArriveModel.cs's business;
// this tells it where the target is and how she moves against it, and hands its orders to the game.
//
// Like a plan and like Cruise it flies just before the game moves the solar system, once for each move, through the game's own
// Ship.Maneuver, so gas, rotor power, wear and noise are as if the pilot had done it, and it does not matter whether the console
// is open or how fast time runs. It never touches the ship's speed or place, and looks at nothing but its target.
//
// What pulls the two apart is reckoned from the game's gravity and the air on the hull, under RealLift with the push its own
// order will bring about, as Cruise does. Whatever that leaves out (Ad Aspera's orbits, a target under way, a torch left lit)
// shows in how they really moved over the last step, and is put to it.
using System;
using System.Collections.Generic;
using HarmonyLib;
using Ostranauts.ShipGUIs.Utilities;
using SolarSystem;
using UnityEngine;

namespace Torchship.NavMods
{
    internal sealed class Arriving
    {
        internal Ship Ship, Target;
        internal string TargetId;
        internal CondOwner Nav;             // the console whose module is flying
        internal string NavId;              // its name, for when losing power has put another in its place
        internal ArriveOrder Last;
        internal bool Pointed;
        internal double Turning;            // s spent getting the nose round
        internal double Pace = double.NaN;  // how long a step usually is, s
        internal double Jets = 1.0;         // what the thrusters really give, over what the ship's figures say
        internal double FeltX, FeltY;       // what those aboard felt in it: thrust and air
        internal double HadX = double.NaN, HadY;                    // the thrust in the last step, m/s2; NaN before the first
        internal double SpareX, SpareY;                             // how they part besides what is reckoned, m/s2
        internal double WasVX = double.NaN, WasVY, WasDt, ThenX, ThenY;     // the motion at the last step, its length, and what was reckoned for it, thrust and all
        internal bool Off, Swung;           // it has let go, and its thrust is dying away; it was turning her when it did
        internal readonly HashSet<string> Alongside = new HashSet<string>();        // what was docked when it began
    }

    internal static class Arrive
    {
        internal const string OnKey = "apOn", SetKey = "apSet";
        private const double Metres = Cruise.Metres;
        internal static bool Ours;
        private static readonly List<Arriving> All = new List<Arriving>();
        private static StarSystem system;
        private static float nextLook;

        internal static bool Any { get { return All.Count > 0; } }

        internal static Arriving From(CondOwner nav)
        {
            for (int i = 0; i < All.Count; i++) if (!All[i].Off && ReferenceEquals(All[i].Nav, nav)) return All[i];
            return null;
        }

        /// <summary>The one flying this ship, or one docked to it: they move as one. off: the one letting go of it.</summary>
        internal static Arriving Over(Ship ship, bool off = false)
        {
            DockGroup g = ship == null || ship.objSS == null ? null : ship.objSS._dockGroup;
            for (int i = 0; i < All.Count; i++) if (All[i].Off == off && (ReferenceEquals(All[i].Ship, ship) || (g != null && All[i].Ship.objSS != null && ReferenceEquals(All[i].Ship.objSS._dockGroup, g)))) return All[i];
            return null;
        }

        /// <summary>Whether it is thrusting on this ship: on, or letting go gently.</summary>
        internal static bool Pushing(Ship ship)
        {
            for (int i = 0; i < All.Count; i++) if (ReferenceEquals(All[i].Ship, ship)) return true;
            return false;
        }

        // ------------------------------------------------------------- what is set, kept by the console

        internal static ArriveSet SetOf(CondOwner nav)
        {
            Dictionary<string, string> map = Flights.Memory(nav);
            string s;
            return ArriveSet.Read(map != null && map.TryGetValue(SetKey, out s) ? s : null);
        }

        internal static void Keep(CondOwner nav, ArriveSet set)
        {
            Dictionary<string, string> map = Flights.Memory(nav);
            if (map != null) map[SetKey] = set.Write();
        }

        // ------------------------------------------------------------- where the target is

        /// <summary>The ship or station under the crosshair, if this ship could go to it.</summary>
        internal static Ship Aimed(Ship ship)
        {
            NavPOI poi = GUIOrbitDraw.CrossHairTarget;
            Ship it = poi == null ? null : poi.Ship;
            return Reachable(ship, it) ? it : null;
        }

        internal static bool Reachable(Ship ship, Ship it)
        {
            if (ship == null || ship.objSS == null || it == null || it.bDestroyed || it.objSS == null || ReferenceEquals(it, ship)) return false;
            foreach (Ship d in ship.GetAllDockedShips()) if (ReferenceEquals(d, it)) return false;
            return true;
        }

        /// <summary>How the two stand and move, and what the ship can push, in the console's engine mode. air: what the hull feels now, which is part of the pull.</summary>
        internal static ArriveSight See(Ship ship, Ship target, double worn, ref Ship.EngineMode mode, out double rotors, out double jets, out Vector2 gravity, out BodyOrbit by)
        {
            ShipSitu me = ship.objSS, it = target.objSS;
            Cruise.Power(ship, ref mode, out rotors, out jets);
            ArriveSight s = new ArriveSight
            {
                Dx = (it.vPosx - me.vPosx) * Metres, Dy = (it.vPosy - me.vPosy) * Metres,
                Vx = (me.vVelX - it.vVelX) * Metres, Vy = (me.vVelY - it.vVelY) * Metres,
                Contact = CollisionManager.GetCollisionDistanceAU(me, it) * Metres,
                Rot = me.fRot, Spin = me.fW, Full = rotors + jets * worn, Was = ArrivePhase.None, Dt = 1.0
            };
            by = OutsideAir.Puller(me, out gravity);
            if (by != null) gravity -= ApproachEye.Feels(by, it, null, it.vPosx, it.vPosy, it.vVelX, it.vVelY);
            double ax, ay;
            Cruise.Air(ship, out ax, out ay);
            s.AirX = ax;
            s.AirY = ay;
            s.PullX = (gravity.x + me.vAccIn.x) * Metres + ax;
            s.PullY = (gravity.y + me.vAccIn.y) * Metres + ay;
            return s;
        }

        /// <summary>What the panel shows: what is set, and what it will take from here to what is under the crosshair, or to where it is going.</summary>
        internal static ArriveShown Shown(CondOwner nav, bool err, bool blink)
        {
            Arriving c = From(nav);
            ArriveSet set = SetOf(nav);
            Ship ship = nav.ship, target = c != null ? c.Target : Aimed(ship);
            double time = double.NaN, dv = double.NaN;
            ArrivePhase phase = c == null ? ArrivePhase.None : c.Last.Phase;
            if (target != null && target.objSS != null && ship != null && ship.objSS != null)
            {
                Ship.EngineMode mode = Cruise.Mode(nav);
                double rotors, jets;
                Vector2 gravity;
                BodyOrbit by;
                ArriveSight s = See(ship, target, c == null ? 1.0 : c.Jets, ref mode, out rotors, out jets, out gravity, out by);
                s.Pointed = c != null && c.Pointed;
                if (ArriveLaw.There(set, s)) { phase = ArrivePhase.Stop; time = dv = 0.0; }
                else ArriveLaw.Reckon(set, s, out time, out dv);
            }
            return ArriveShown.Of(set, time, dv, phase, c != null, err, blink);
        }

        // ------------------------------------------------------------- flying

        private static void Fly(Arriving c, double dt)
        {
            Ship ship = c.Ship;
            ShipSitu at = ship.objSS;
            Ship.EngineMode mode = Cruise.Mode(c.Nav);
            double rotors, jets;
            Vector2 gravity;
            BodyOrbit by;
            ArriveSight s = See(ship, c.Target, c.Jets, ref mode, out rotors, out jets, out gravity, out by);
            s.Dt = dt;
            s.Pace = c.Pace = ArriveLaw.Paced(c.Pace, dt);
            s.Twist = mode == Ship.EngineMode.RCS || Cruise.Momentum == null ? 0.0 : Cruise.Momentum(ship);
            s.Pointed = c.Pointed;
            s.Was = c.Last.Phase;
            if (double.IsNaN(c.HadX))
            {
                c.HadX = at.vAccRCS.x * Metres;
                c.HadY = at.vAccRCS.y * Metres;
                c.FeltX = c.HadX + s.AirX;
                c.FeltY = c.HadY + s.AirY;
            }
            s.HadX = c.HadX;
            s.HadY = c.HadY;
            s.FeltX = c.FeltX;
            s.FeltY = c.FeltY;
            if (!double.IsNaN(c.WasVX))
            {
                double x = (s.Vx - c.WasVX) / c.WasDt - c.ThenX, y = (s.Vy - c.WasVY) / c.WasDt - c.ThenY, k = c.WasDt / (c.WasDt + 2.0);
                if (x * x + y * y < 2500.0) { c.SpareX += (x - c.SpareX) * k; c.SpareY += (y - c.SpareY) * k; }        // more is a jump, not a pull
            }
            s.PullX += c.SpareX;
            s.PullY += c.SpareY;
            BodyOrbit body = AirAhead.On && !c.Off ? Cruise.Body(ship) : null;
            if (body != null)
            {
                // Under RealLift the air answers to the thrust. All the pull but the air's, then that with each push it might give.
                double airX, airY;
                ArriveSight from = s;
                from.PullX -= s.AirX;
                from.PullY -= s.AirY;
                ArriveSet set = SetOf(c.Nav);
                AirAhead.Answer answer = (double ax, double ay, out double ox, out double oy, out double r) =>
                {
                    ArriveOrder q = ArriveLaw.Step(set, With(from, ax, ay));
                    ox = q.X; oy = q.Y; r = q.R;
                };
                if (AirAhead.Agree(ship, body, dt, s.Rot, s.Spin, s.Twist, s.Full, s.HadX, s.HadY, answer, out airX, out airY)) s = With(from, airX, airY);
            }
            ArriveOrder o = c.Off ? ArriveLaw.Fade(s, c.Swung) : ArriveLaw.Step(SetOf(c.Nav), s);
            c.Pointed = o.Pointed || !c.Off && (c.Turning += dt) > ArriveLaw.Patience;
            c.Last = o;
            at.vAccRCS = Vector2.zero;
            at.fA = 0f;
            Ours = true;
            try { ship.Maneuver((float)o.X, (float)o.Y, (float)o.R, 0, (float)dt, mode); }
            finally { Ours = false; }
            // A sputtering thruster, in the one mode that fires both, leaves the game dividing nothing by nothing.
            if (float.IsNaN(at.vAccRCS.x) || float.IsNaN(at.vAccRCS.y)) at.vAccRCS = Vector2.zero;
            double got = at.vAccRCS.magnitude * Metres, asked = Math.Sqrt(o.X * o.X + o.Y * o.Y);
            if (jets > 0.0 && asked > 0.002 && got >= 0.05 * asked * s.Full) c.Jets += (Math.Max(0.02, Math.Min(5.0, (got / asked - rotors) / jets)) - c.Jets) * dt / (dt + 2.0);       // hot-gas jets push harder than the ship's figures say, worn ones less
            c.HadX = at.vAccRCS.x * Metres;
            c.HadY = at.vAccRCS.y * Metres;
            c.FeltX = c.HadX + s.AirX;
            c.FeltY = c.HadY + s.AirY;
            c.WasVX = s.Vx; c.WasVY = s.Vy; c.WasDt = dt;
            c.ThenX = s.PullX - c.SpareX + c.HadX;
            c.ThenY = s.PullY - c.SpareY + c.HadY;
        }

        private static ArriveSight With(ArriveSight s, double airX, double airY)
        {
            s.PullX += airX;
            s.PullY += airY;
            s.AirX = airX;
            s.AirY = airY;
            return s;
        }

        // ------------------------------------------------------------- engaging and letting go

        /// <summary>Takes this console's ship to what is under its crosshair. Null if it does, else why not.</summary>
        internal static string Engage(CondOwner nav, Ship target)
        {
            Ship ship = nav == null ? null : nav.ship;
            if (ship == null || ship.objSS == null) return "NO SHIP";
            if (Over(ship) != null) return "ANOTHER APPROACH IS ON";
            if (Flights.Held(ship)) return "SHIP HELD: UNDOCK FIRST";
            if (Flights.On(ship) != null) return "FLIGHT PLAN IS RUNNING";
            if (Cruise.Over(ship) != null) return "CRUISE IS ON";
            if (Cruise.Piloted(ship)) return "AUTOPILOT IS ON";
            if (!Reachable(ship, target)) return "NO SHIP OR STATION UNDER THE CROSSHAIR";
            if (!Bears(nav, ship, target)) return "NOT THRUST ENOUGH TO STAND STILL THERE";
            Arriving going = Over(ship, true);      // on again while still letting go
            if (going != null) All.Remove(going);
            Begin(new Arriving { Ship = ship, Target = target, TargetId = target.strRegID, Nav = nav, NavId = nav.strID });
            return null;
        }

        /// <summary>She can hold herself up beside it. One that flies on her wings alone would be braked until she fell.</summary>
        private static bool Bears(CondOwner nav, Ship ship, Ship target)
        {
            Ship.EngineMode mode = Cruise.Mode(nav);
            double rotors, jets;
            Vector2 gravity;
            BodyOrbit by;
            ArriveSight s = See(ship, target, 1.0, ref mode, out rotors, out jets, out gravity, out by);
            double pull = gravity.magnitude * Metres;
            return pull < ApproachModel.Falls || s.Full > 1.05 * pull;
        }

        internal static void Refuse(Ship ship, string why)
        {
            string say = "Approach did not engage: " + why.ToLowerInvariant() + ".";
            if (ship != null) ship.LogAdd(say, StarSystem.fEpoch, true);
            Say.Crew(ship, say, "Bad");
            Say.Alarm(ship, say);
        }

        private static void Begin(Arriving c)
        {
            foreach (Ship d in c.Ship.GetAllDockedShips()) if (d != null) c.Alongside.Add(d.strRegID);
            c.Last.Phase = ArrivePhase.None;
            All.Add(c);         // first, so the ship cannot be put back on rails
            if (c.Ship.objSS.bOrbitLocked) c.Ship.UnlockFromOrbit();
        }

        /// <summary>Lets go, and says why once, as Cruise does. idle: nobody else is thrusting, so its thrust dies away gently.</summary>
        internal static void Drop(Arriving c, string why, bool own = false, bool idle = true)
        {
            if (c.Off || !All.Remove(c)) return;
            CondOwner nav = c.Nav;
            if (nav == null || nav.bDestroyed) { nav = null; if (DataHandler.mapCOs != null && c.NavId != null) DataHandler.mapCOs.TryGetValue(c.NavId, out nav); }
            Dictionary<string, string> map = Flights.Memory(nav);
            if (map != null) map.Remove(OnKey);
            if (c.Ship == null || c.Ship.bDestroyed || c.Ship.objSS == null) return;
            if (idle) { c.Off = true; c.Swung = Math.Abs(c.Ship.objSS.fW) < 1.2 * ArriveLaw.Turning; All.Add(c); }
            string say = "Approach is off: " + why.ToLowerInvariant() + ".";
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
            Step(dt);
        }

        internal static void Step(double dt)
        {
            for (int i = All.Count - 1; i >= 0; i--) if (!All[i].Off) Hold(All[i], dt);
            for (int i = All.Count - 1; i >= 0; i--) if (All[i].Off) Ease(All[i], dt);
        }

        private static void Hold(Arriving c, double dt)
        {
            bool own, idle;
            string why = Trouble(c, dt, out own, out idle);
            if (why != null) { Drop(c, why, own, idle); return; }
            if (c.Ship.objSS.bOrbitLocked) c.Ship.UnlockFromOrbit();
            Fly(c, dt);
            if (!c.Last.Done) return;
            bool kept = Stay(c);        // it takes the thrust over as it stands, so there is nothing to let die away
            Drop(c, "STOPPED BESIDE " + c.TargetId + (kept ? ", STATION KEEPING IS ON" : ""), true, !kept);
        }

        /// <summary>
        /// Turns the game's station keeping on beside the target, as the console's own switch does (GUIOrbitDraw.ToggleStationKeeping),
        /// whether or not the console is open. The console's throttle and engine mode are its own business from here: it goes by them.
        /// </summary>
        private static bool Stay(Arriving c)
        {
            Ship ship = c.Ship;
            GUIOrbitDraw open = GUIOrbitDraw.Instance;
            if (ReferenceEquals(open, null) || open == null || open.IsPDANav || open.chkStationKeeping == null || open.COSelfBase() == null || !ReferenceEquals(open.COSelfBase().ship, ship)) open = null;
            Dictionary<string, string> map = open != null ? open.GetPropMap() : Flights.Memory(c.Nav);
            string mode, throttle;
            if (map == null || !map.TryGetValue("nKnobEngineMode", out mode)) mode = "1";
            if (map == null || !map.TryGetValue("slidThrottle", out throttle)) throttle = 0.25f.ToString();
            ship.shipStationKeepingTarget = c.Target;
            // The switch sends no payload, for the console is open. With it closed the autopilot has nowhere else to read these two.
            if (AIShipManager.AddAIToShip(ship, AIType.Auto, "INTERREGIONAL", new JsonAIShipSave
            {
                strATCLast = AIShipManager.strATCLast, strRegId = ship.strRegID, strHomeStation = "OKLG", enumAIType = AIType.Auto,
                strActiveCommand = "HoldStationAutoPilot", strActiveCommandPayload = new[] { mode, throttle }
            }) == null) { ship.shipStationKeepingTarget = null; return false; }
            if (map != null) map["chkStationKeeping"] = true.ToString();
            if (open != null) open.chkStationKeeping.SetIsOnWithoutNotify(true);        // told, it would go to whatever is under the crosshair now, or off
            return true;
        }

        /// <summary>One more step of letting go: until the thrust is gone, or there is somebody else flying.</summary>
        private static void Ease(Arriving c, double dt)
        {
            Ship ship = c.Ship;
            if (ship == null || ship.bDestroyed || ship.objSS == null || Say.Hand(ship) || Flights.On(ship) != null || Cruise.Over(ship) != null || Cruise.Piloted(ship)) { All.Remove(c); return; }
            if (Lives(c) && c.Nav != null && !c.Nav.bDestroyed && !Flights.Held(ship) && dt < Flights.SkipFrom)
            {
                Fly(c, dt);
                if (Math.Abs(c.Last.X) + Math.Abs(c.Last.Y) > 1e-5) return;
            }
            All.Remove(c);
            Ours = true;
            try { ship.Maneuver(0f, 0f, 0f, 0, 0.01f); }
            finally { Ours = false; }
        }

        /// <summary>The target is still there. The game makes a ship anew when it loads her in full, under the same name.</summary>
        private static bool Lives(Arriving c)
        {
            if (c.Target == null || c.Target.bDestroyed)
            {
                c.Target = CrewSim.system == null ? null : CrewSim.system.GetShipByRegID(c.TargetId);
                c.WasVX = double.NaN;
            }
            return c.Target != null && !c.Target.bDestroyed && c.Target.objSS != null;
        }

        /// <summary>Why it must let go now, or null.</summary>
        private static string Trouble(Arriving c, double dt, out bool own, out bool idle)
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
            if (Cruise.Piloted(ship)) { own = true; idle = false; return "AUTOPILOT HAS THE SHIP"; }
            if (Flights.Held(ship)) return "SHIP DOCKED OR MOORED";
            foreach (Ship d in ship.GetAllDockedShips()) if (d != null && !c.Alongside.Contains(d.strRegID)) return "SHIP DOCKED";
            if (!Lives(c)) return "TARGET LOST";
            if (dt >= Flights.SkipFrom) return "CANNOT FLY THROUGH A TIME SKIP";
            return null;
        }

        /// <summary>Once a second: a module that has gone lets go, and one that a loaded save had engaged is taken up again.</summary>
        internal static void Look()
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (!All[i].Off && All[i].Nav != null && !All[i].Nav.bDestroyed && !ArriveChip.In(All[i].Nav, false)) Drop(All[i], ArriveChip.In(All[i].Nav, true) ? "MODULE DAMAGED" : "MODULE REMOVED");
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
                string id;
                if (map == null || !map.TryGetValue(OnKey, out id)) continue;
                map.Remove(OnKey);
                Ship target = string.IsNullOrEmpty(id) || CrewSim.system == null ? null : CrewSim.system.GetShipByRegID(id);
                if (Over(ship) != null || Cruise.Over(ship) != null || !Reachable(ship, target) || !ArriveChip.In(nav, false)) continue;
                Begin(new Arriving { Ship = ship, Target = target, TargetId = id, Nav = nav, NavId = nav.strID });
                return;
            }
        }

        /// <summary>The game is about to save this console, or has: where it is going goes in for the save alone.</summary>
        internal static void Saving(CondOwner nav, bool done)
        {
            Arriving c = All.Count == 0 ? null : From(nav);
            Dictionary<string, string> map = c == null ? null : Flights.Memory(nav);
            if (map == null) return;
            if (done) map.Remove(OnKey); else map[OnKey] = c.TargetId;
        }

        /// <summary>The ships on Approach, for the skip screen, or null; and a body for it to say they strike.</summary>
        internal static string Names(out BodyOrbit body)
        {
            body = null;
            List<string> all = new List<string>();
            foreach (Arriving c in All)
                if (!c.Off && c.Ship != null && !c.Ship.bDestroyed) { all.Add(c.Ship.strRegID); if (body == null) body = Cruise.Body(c.Ship); }
            if (all.Count == 0) return null;
            if (body == null && CrewSim.system != null) foreach (BodyOrbit b in CrewSim.system.aBOs.Values) if (b != null && !b.IsPlaceholder()) { body = b; break; }
            return string.Join(", ", all.ToArray());
        }

        /// <summary>Something calls for thrust on a ship. False to drop the call.</summary>
        internal static bool Asked(Ship ship, float x, float y, float r)
        {
            if (Ours || All.Count == 0) return true;
            Arriving c = Over(ship), going = c == null ? Over(ship, true) : null;
            if (c == null && going == null) return true;
            if (!Flights.Ours && !Cruise.Ours && Math.Abs(x) + Math.Abs(y) + Math.Abs(r) <= 1E-05f) return false;        // the console, with nothing pressed
            if (c == null) { All.Remove(going); return true; }
            Drop(c, Flights.Ours ? "FLIGHT PLAN RUNNING" : Cruise.Ours ? "CRUISE HAS THE SHIP" : Cruise.Piloted(ship) ? "AUTOPILOT HAS THE SHIP" : "HAND ON THE CONTROLS", true, false);
            return true;
        }
    }

    // ------------------------------------------------------------- hooks

    [HarmonyPatch(typeof(StarSystem), "Update", new Type[] { typeof(double) })]
    internal static class ArriveTickPatch
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(StarSystem __instance, double fTimeDelta)
        {
            try { Arrive.Before(__instance, fTimeDelta); }
            catch (Exception e) { Report.Once("Flying an approach failed", e); }
        }
    }

    [HarmonyPatch(typeof(Ship), "Maneuver")]
    internal static class ArriveHandsPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Ship __instance, float fX, float fY, float fR)
        {
            try { return Arrive.Asked(__instance, fX, fY, fR); }
            catch (Exception e) { Report.Once("Watching the controls for Approach failed", e); return true; }
        }
    }

    // The game puts a ship that is not thrusting on rails, where thrust does nothing. Not one on Approach, nor what is docked to it.
    [HarmonyPatch(typeof(Ship), "CanFollowOrbit")]
    internal static class ArriveNoRailsPatch
    {
        private static void Postfix(Ship __instance, ref bool __result) { if (__result && Arrive.Any && Arrive.Pushing(__instance)) __result = false; }
    }

    [HarmonyPatch(typeof(DockGroup), "CanFollowOrbit")]
    internal static class ArriveNoGroupRailsPatch
    {
        private static void Postfix(DockGroup __instance, ref bool __result)
        {
            if (!__result || !Arrive.Any) return;
            foreach (DockGroupMember m in __instance.DockedShips) if (m != null && Arrive.Pushing(m.Ship)) { __result = false; return; }
        }
    }

    [HarmonyPatch(typeof(Ship), "LockToOrbit")]
    internal static class ArriveNoLockPatch
    {
        private static bool Prefix(Ship __instance, ref BodyOrbit __result)
        {
            if (!Arrive.Any || !Arrive.Pushing(__instance)) return true;
            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(CondOwner), "GetJSONSave")]
    internal static class ArriveSavePatch
    {
        private static void Prefix(CondOwner __instance) { Put(__instance, false); }
        private static Exception Finalizer(CondOwner __instance, Exception __exception) { Put(__instance, true); return __exception; }
        private static void Put(CondOwner nav, bool done)
        {
            try { Arrive.Saving(nav, done); }
            catch (Exception e) { Report.Once("Saving an approach failed", e); }
        }
    }

    /// <summary>The skip screen refuses a skip that it sees end in something now, so while any ship is on Approach that is what it is told.</summary>
    [HarmonyPatch(typeof(GUIFFWD), "GetCollisionInfo")]
    internal static class ArriveNoSkipPatch
    {
        private static readonly AccessTools.FieldRef<GUIFFWD, BodyOrbit> Struck = AccessTools.FieldRefAccess<GUIFFWD, BodyOrbit>("boCollision");
        private static readonly AccessTools.FieldRef<GUIFFWD, double> When = AccessTools.FieldRefAccess<GUIFFWD, double>("fCollisionTime");

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(GUIFFWD __instance, ref string __result)
        {
            try
            {
                BodyOrbit body;
                string who = Arrive.Names(out body);
                if (who == null || body == null) return;
                Struck(__instance) = body;
                When(__instance) = 0.0;
                __result = "Checking flight path... APPROACH IS ON (" + who + "). It cannot fly a ship through a time skip. Turn it off first.\n";
            }
            catch (Exception e) { Report.Once("Telling the skip screen about Approach failed", e); }
        }
    }
}
