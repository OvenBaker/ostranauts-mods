// A plan through a super fast-forward.
//
// The game takes a skip in one step of hours: every coasting ship goes on rails, the solar system moves once, and the
// reactor is caught up afterwards. A ship with a plan is kept off the rails (Flights.cs). Its hours are flown here, just
// before that one step, in short stretches: the clock and the bodies are put at each moment in turn, the plan gives its
// orders, the reactor is run up to that moment while it is burning, and the game's own ship step is called for
// that ship alone, inside a frame of Ad Aspera's own so its orbit work applies. Then the clock and bodies go back, the
// game takes its step, and once it has moved everything the ship (and whatever is docked to it) is put where its flight
// ended. Everything else in the skip is the game's.
//
// Rough where rough will do, as the game's own skip is: a burn or a coast goes in stretches of up to a minute at steady thrust, a
// few seconds near a planet. Only a turn (a sixteenth of a second) and the first seconds after the lever moves (0.27 s, a turn of
// the reactor) are flown finely. The reactor counts at most a second of heat for each run, so a torch burn in a skip heats the
// ship less than one sat through; fuel is by the clock.
using System;
using System.Collections.Generic;
using HarmonyLib;
using Ostranauts.Utils.Models;
using SolarSystem;
using UnityEngine;

namespace Torchship.NavMods
{
    internal static class Skips
    {
        private delegate void ShipStep(StarSystem sys, double dt, Ship ship);
        private delegate void GroupStep(StarSystem sys, double dt);

        private static readonly ShipStep MoveShip = AccessTools.MethodDelegate<ShipStep>(AccessTools.Method(typeof(StarSystem), "UpdateShip"));
        private static readonly GroupStep MoveGroups = AccessTools.MethodDelegate<GroupStep>(AccessTools.Method(typeof(StarSystem), "UpdateDockingGroups"));
        private static readonly AccessTools.FieldRef<StarSystem, List<Ship>> Groups = AccessTools.FieldRefAccess<StarSystem, List<Ship>>("_dockingGroups");

        /// <summary>One situ's motion, to be put back after the game has had its step. Not its thrust: the next tick gives that afresh, or the plan is over.</summary>
        private struct Motion
        {
            private ShipSitu s;
            private double x, y, vx, vy;
            private float rot, w;
            private List<Ostranauts.Core.Models.Tuple<double, Point>> path;       // the trail on the nav map: the game's one big step would add a place the ship never was

            internal static Motion Of(ShipSitu s) { return new Motion { s = s, path = s.aPathRecent == null ? null : new List<Ostranauts.Core.Models.Tuple<double, Point>>(s.aPathRecent), x = s.vPosx, y = s.vPosy, vx = s.vVelX, vy = s.vVelY, rot = s.fRot, w = s.fW }; }
            internal void Put() { s.vPosx = x; s.vPosy = y; s.vVelX = vx; s.vVelY = vy; s.fRot = rot; s.fW = w; s.fA = 0f; s.vAccRCS = Vector2.zero; s.aPathRecent = path; }
        }

        private static readonly List<Motion> after = new List<Motion>();
        internal static void Clear() { after.Clear(); quiet.Clear(); }

        // The game's look at the air and the tides round a ship goes over every tile and room, and rolls for micrometeoroids. In a
        // skip it is made once, as the game makes it, but where the ship really ends up; in air, where it gives the drag, every step.
        private static readonly List<Ship> quiet = new List<Ship>();
        internal static bool Quiet(Ship ship) { return quiet.Count > 0 && quiet.Contains(ship); }

        /// <summary>The game has moved every ship: ours go where their plans took them.</summary>
        internal static void Land()
        {
            if (after.Count == 0) return;
            foreach (Motion m in after) m.Put();
            after.Clear();
            Ship[] look = quiet.ToArray();
            quiet.Clear();
            foreach (Ship s in look) s.UpdateGravAndAtmo();
        }

        private const double Settle = 5.0;          // seconds the torch is watched closely after its lever moves

        internal static List<BodyOrbit> Bodies(StarSystem sys)
        {
            List<BodyOrbit> all = new List<BodyOrbit>();
            foreach (BodyOrbit b in sys.aBOs.Values) if (b != null && !b.IsPlaceholder()) all.Add(b);
            return all;
        }

        /// <summary>The body whose solid surface (or air, if asked) a place is inside, or null.</summary>
        private static BodyOrbit Inside(List<BodyOrbit> bodies, Ship ship, double x, double y, bool air)
        {
            foreach (BodyOrbit b in bodies)
            {
                if (b.IsAsteroidField) continue;
                double dx = b.dXReal - x, dy = b.dYReal - y, d2 = dx * dx + dy * dy;
                double r = CollisionManager.GetCollisionDistanceAU(ship, b);
                if (air) r = Math.Max(r, b.RadiusAtmo);
                if (d2 < r * r) return b;
            }
            return null;
        }

        internal static void Fly(StarSystem sys, Flight f, double seconds)
        {
            Ship ship = f.Ship;
            ShipSitu at = ship.objSS;
            DockGroup group = ship.DockGroup;
            List<BodyOrbit> bodies = Bodies(sys);
            FusionIC reactor = ship.Reactor == null ? null : ship.Reactor.GetComponent<FusionIC>();
            List<Ship> docking = Groups(sys), kept = new List<Ship>(docking);
            double start = StarSystem.fEpoch, end = start + seconds, now = start, coast = 1.0, settled = start + Settle;
            float thrust = at.vAccIn.magnitude;
            bool steady = false, air = Inside(bodies, ship, at.vPosx, at.vPosy, true) != null;
            BodyOrbit hit = null;
            // Stations near enough to have a no-wake zone the plan could be in: the reactor looks for them once a second.
            List<ShipSitu> stations = new List<ShipSitu>();
            foreach (Ship s in sys.dictShips.Values)
                if (s != null && !s.bDestroyed && s.objSS != null && s.IsStation() && s.objSS.GetDistance(at) < 0.01) stations.Add(s.objSS);
            Action catchUp = () => { Reactor(reactor, now); settled = now + Settle; };
            try
            {
                while (now < end)
                {
                    double dt = f.Run.Stretch(coast);
                    bool burning = f.Run.Lit || thrust > 0f || (f.Run.Now != null && f.Run.Now.Kind == StepKind.Torch);
                    if (burning && !f.Run.Lit) settled = now + Settle;
                    if (burning && !(steady && now >= settled)) dt = Math.Min(dt, 0.27);
                    double next = now + dt;
                    if (next > end - 1e-3) next = end;
                    dt = next - now;
                    f.Fly(dt, catchUp);
                    quiet.Remove(ship);
                    if (!air) quiet.Add(ship);
                    AdAspera.OrbitFrame.Open();
                    StarSystem.fEpoch = next;
                    foreach (BodyOrbit b in bodies) b.UpdateTime(next);
                    MoveShip(sys, dt, ship);
                    if (group != null)
                    {
                        docking.Clear();
                        docking.Add(ship);
                        MoveGroups(sys, dt);
                    }
                    AdAspera.OrbitFrame.Close();
                    now = next;
                    if (burning || f.Run.Lit)
                    {
                        foreach (ShipSitu s in stations) s.UpdateTime(now);
                        Reactor(reactor, now);
                        float was = thrust;
                        thrust = at.vAccIn.magnitude;
                        steady = Math.Abs(thrust - was) <= 0.01f * was;
                    }
                    air = Inside(bodies, ship, at.vPosx, at.vPosy, true) != null;
                    coast = air ? 1.0 : Longest(sys, at);
                    if (air) hit = Inside(bodies, ship, at.vPosx, at.vPosy, false);
                    if (hit != null) break;
                }
                if (hit != null)
                {
                    // Stay where it struck, on the turning of the clock to the end of the skip, for the game to deal with.
                    double dx = at.vPosx - hit.dXReal, dy = at.vPosy - hit.dYReal, vx = at.vVelX - hit.dVelX, vy = at.vVelY - hit.dVelY;
                    double x0 = at.vPosx, y0 = at.vPosy, vx0 = at.vVelX, vy0 = at.vVelY;
                    hit.UpdateTime(end);
                    Shift(ship, group, hit.dXReal + dx - x0, hit.dYReal + dy - y0, hit.dVelX + vx - vx0, hit.dVelY + vy - vy0);
                    f.Run.Fault = "STOPPED: IMPACT";
                    f.Run.At = f.Run.Steps.Count;
                }
            }
            finally
            {
                AdAspera.OrbitFrame.Close();
                docking.Clear();
                docking.AddRange(kept);
                StarSystem.fEpoch = start;
                foreach (BodyOrbit b in bodies) b.UpdateTime(start);
                quiet.Remove(ship);
                quiet.Add(ship);        // through the game's own step, until Land
            }
            after.Add(Motion.Of(at));
            if (group == null) return;
            after.Add(Motion.Of(group.Anchor));
            foreach (DockGroupMember m in group.DockedShips) if (m != null && m.Ship != null && m.Ship.objSS != null && !ReferenceEquals(m.Ship, ship)) after.Add(Motion.Of(m.Ship.objSS));
        }

        private static void Shift(Ship ship, DockGroup group, double x, double y, double vx, double vy)
        {
            List<ShipSitu> all = new List<ShipSitu> { ship.objSS };
            if (group != null)
            {
                all.Add(group.Anchor);
                foreach (DockGroupMember m in group.DockedShips) if (m != null && m.Ship != null && m.Ship.objSS != null && !ReferenceEquals(m.Ship, ship)) all.Add(m.Ship.objSS);
            }
            foreach (ShipSitu s in all) { s.vPosx += x; s.vPosy += y; s.vVelX += vx; s.vVelY += vy; }
        }

        /// <summary>Runs the reactor up to a moment: its own clock is put there and its own update does the rest. The game's catch-up after the skip then has only what is left.</summary>
        private static void Reactor(FusionIC reactor, double epoch)
        {
            if (reactor == null || reactor.COSelf == null || epoch <= reactor.COSelf.Clock.Epoch) return;
            reactor.COSelf.Clock.Epoch = epoch;
            reactor.CatchUp();
        }

        /// <summary>The longest stretch to coast in one go here: a four-hundredth of a radian of the local orbit (the gap from play goes with its square: at a fiftieth, 3 km in an hour round Earth).</summary>
        private static double Longest(StarSystem sys, ShipSitu at)
        {
            BodyOrbit b = string.IsNullOrEmpty(at.strBOPORShip) ? null : sys.GetBO(at.strBOPORShip);
            return b == null ? 1.0 : Forecast.Coast(Turning(sys, b, at), 0.0025);
        }

        private static double Turning(StarSystem sys, BodyOrbit b, ShipSitu at)
        {
            double r = at.GetDistance(b.dXReal, b.dYReal);
            return r > 0.0 ? Math.Sqrt(sys.GetGravAccel(b, at).magnitude / r) : 0.0;
        }

        // ------------------------------------------------------------- the skip screen's look ahead

        /// <summary>Seconds until this ship's plan flies it into a body or its air within the time given, or -1. Changes nothing.</summary>
        internal static double Look(StarSystem sys, Flight f, double seconds, out BodyOrbit struck)
        {
            List<BodyOrbit> bodies = Bodies(sys);
            double start = StarSystem.fEpoch;
            BodyOrbit found = null;
            Forecast.Craft c = CraftOf(f.Ship);
            try { return Forecast.Fly(f.Run.Copy(), ref c, seconds, Torch(f.Ship), FieldOf(sys, bodies, f.Ship, start, b => found = b)); }
            finally
            {
                struck = found;
                foreach (BodyOrbit b in bodies) b.UpdateTime(start);
            }
        }

        /// <summary>A ship as it stands, for a forecast.</summary>
        internal static Forecast.Craft CraftOf(Ship ship)
        {
            ShipSitu at = ship.objSS;
            return new Forecast.Craft
            {
                X = at.vPosx, Y = at.vPosy, VX = at.vVelX, VY = at.vVelY, Theta = at.fRot, W = at.fW,
                Rcs = ship.RCSCount > 0f ? ship.RCSAccelMax : 0.0, TorchNow = at.vAccIn.magnitude
            };
        }

        internal static Func<double, double> Torch(Ship ship) { return lever => ship.Reactor == null ? 0.0 : ship.GetMaxTorchAccel((float)lever); }

        /// <summary>The pull of every body at so many seconds from start. It moves the bodies: put them back to the present afterwards.</summary>
        internal static Forecast.Field FieldOf(StarSystem sys, List<BodyOrbit> bodies, Ship ship, double start, Action<BodyOrbit> struck)
        {
            ShipSitu there = new ShipSitu();
            return (double t, double x, double y, out double ax, out double ay, out double omega) =>
            {
                ax = ay = omega = 0.0;
                there.vPosx = x;
                there.vPosy = y;
                double most = 0.0;
                BodyOrbit main = null;
                foreach (BodyOrbit b in bodies)
                {
                    b.UpdateTime(start + t, true, false);
                    if (b.IsAsteroidField) continue;
                    Vector2 g = sys.GetGravAccel(b, there);
                    ax += g.x;
                    ay += g.y;
                    double pull = g.magnitude;
                    if (pull > most) { most = pull; main = b; }
                }
                if (main != null) omega = Turning(sys, main, there);
                BodyOrbit found = Inside(bodies, ship, x, y, true);
                if (found != null && struck != null) struck(found);
                return found != null;
            };
        }

        /// <summary>The body that pulls hardest on a ship where it is now.</summary>
        internal static BodyOrbit Main(StarSystem sys, List<BodyOrbit> bodies, ShipSitu at)
        {
            BodyOrbit main = null;
            double most = 0.0;
            foreach (BodyOrbit b in bodies)
            {
                if (b.IsAsteroidField) continue;
                double pull = sys.GetGravAccel(b, at).magnitude;
                if (pull > most) { most = pull; main = b; }
            }
            return main;
        }
    }

    [HarmonyPatch(typeof(Ship), "UpdateGravAndAtmo", new Type[] { typeof(BodyOrbit), typeof(BodyOrbit), typeof(Vector2) })]
    internal static class QuietPatch
    {
        private static bool Prefix(Ship __instance) { return !Skips.Quiet(__instance); }
    }

    [HarmonyPatch(typeof(StarSystem), "UpdateDockingGroups")]
    internal static class LandPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix() { Skips.Land(); }
    }

    /// <summary>
    /// The skip screen works out whether the ship will hit anything, coasting, and refuses the skip if it will. For a ship
    /// with a plan running that is the wrong question both ways: it is asked of the plan instead.
    /// </summary>
    [HarmonyPatch(typeof(GUIFFWD), "GetCollisionInfo")]
    internal static class LookPatch
    {
        private static readonly AccessTools.FieldRef<GUIFFWD, BodyOrbit> Body = AccessTools.FieldRefAccess<GUIFFWD, BodyOrbit>("boCollision");
        private static readonly AccessTools.FieldRef<GUIFFWD, double> When = AccessTools.FieldRefAccess<GUIFFWD, double>("fCollisionTime");
        private static readonly AccessTools.FieldRef<GUIFFWD, UnityEngine.UI.Slider> Hours = AccessTools.FieldRefAccess<GUIFFWD, UnityEngine.UI.Slider>("sldHours");

        private static void Postfix(GUIFFWD __instance, ref string __result)
        {
            try
            {
                Flight f = Flights.Any && __instance.COSelf != null ? Flights.On(__instance.COSelf.ship) : null;
                if (f == null) return;
                BodyOrbit struck;
                double t = Skips.Look(CrewSim.system, f, Hours(__instance).value * 3600.0, out struck);
                bool other = Body(__instance) != null && __result != null && __result.Contains("will collide with");       // another of the player's ships
                if (t >= 0.0 && struck != null)
                {
                    if (other && When(__instance) <= t) return;
                    Body(__instance) = struck;
                    When(__instance) = t;
                    __result = "Checking flight plan... DANGER: the plan meets " + struck.strName + " in " + MathUtils.GetTimeNAV(t) + "\n";
                }
                else if (!other)
                {
                    Body(__instance) = null;
                    When(__instance) = 0.0;
                    __result = "Checking flight plan... ALL CLEAR: the plan runs through the skip.\n";
                }
            }
            catch (Exception e) { Report.Once("Looking ahead along a plan failed", e); }
        }
    }
}
