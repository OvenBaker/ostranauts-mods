using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SolarSystem;
using UnityEngine;

namespace AdAspera
{
    /// <summary>
    /// RealLift: HullAir's push in place of the game's lift and drag. The game works its own out about three times a second, after
    /// a ship has moved, and holds it until the next time. This is worked out for every step, just before the ship takes it, and
    /// written where the game keeps its own (ShipSitu.vAccLift and vAccDrag). So the gravity felt aboard, the wear, the nav
    /// console's Flight Dynamics, braking heat, Cruise and the camera's shake all read it as they always have, and the game still
    /// moves the ship.
    ///
    /// Which ships: exactly those the game gives lift and drag, the ones loaded in full (Ship.UpdateGravAndAtmo). The rest fly
    /// without air, as before. Docked ships fly as one: their hulls' forces together, over their mass together, on every one of them.
    /// </summary>
    internal static class RealLiftAir
    {
        private const double Metre = 1.0 / 149597872000.0;      // AU: the game's own 149597872 km, near enough to its 6.6845869e-12

        private sealed class Mark { public bool Told; public Ship.Loaded Level; }
        private static readonly ConditionalWeakTable<Ship, Mark> marks = new ConditionalWeakTable<Ship, Mark>();
        private static readonly AccessTools.FieldRef<Ship, float> Points = AccessTools.FieldRefAccess<Ship, float>("fAeroCoefficient");

        private static bool broken;
        private static HullAir.Hull[] hulls = new HullAir.Hull[4];
        private static Ship armed;
        private static double groupStep;

        internal static bool On { get { return !broken && Plugin.RealLift != null && Plugin.RealLift.Value; } }

        internal static void Fail(Exception e)
        {
            broken = true;
            Report.Once("RealLift stopped; the game's own lift and drag are back", e);
        }

        private static bool Held(ShipSitu s) { return s.bIsBO || s.bBOLocked || s.bOrbitLocked; }
        private static bool Felt(Ship ship) { Mark m; return marks.TryGetValue(ship, out m) && m.Told && ship.LoadState >= m.Level; }     // not once she is out of play again

        /// <summary>The game is about to work out this ship's lift and drag: note that it has them, and leave the rest to its next step.</summary>
        internal static void Told(Ship ship)
        {
            ShipSitu s = ship.objSS;
            Mark m = marks.GetValue(ship, k => new Mark());
            bool first = !m.Told;
            m.Told = true;
            m.Level = ship.LoadState;
            if (Held(s)) { s.vAccLift = Vector2.zero; s.vAccDrag = Vector2.zero; }
            else if (first && s._dockGroup == null) Alone(ship, 0.0, 0.0);
        }

        internal static void Arm(Ship ship) { armed = ship; }
        internal static void Disarm() { armed = null; }

        /// <summary>ShipSitu.TimeAdvance begins. Does something only for the ship StarSystem.UpdateShip is moving by itself.</summary>
        internal static void Step(ShipSitu s, double dt)
        {
            Ship ship = armed;
            if (ship == null || !ReferenceEquals(s, ship.objSS)) return;
            armed = null;
            if (!(dt > 0.0) || Held(s) || s._dockGroup != null) return;
            if (Felt(ship)) Alone(ship, dt, s.HasNavData() ? 0.0 : dt);
        }

        /// <summary>
        /// step: how long the step she is about to take is, 0 if she has taken it. push: how much of it her own forces fly; none on
        /// a plotted course, which moves her itself, so her speed through the step is not theirs to change.
        /// </summary>
        private static void Alone(Ship ship, double step, double push)
        {
            ShipSitu s = ship.objSS;
            hulls[0] = HullOf(ship);
            Vector2 drag, lift;
            Air(s, 1, ship.Mass, step, push, out drag, out lift);
            s.vAccDrag = drag;
            s.vAccLift = lift;
        }

        internal static void GroupStep(double dt) { groupStep = dt; }

        /// <summary>In place of DockGroup.CalculateAverageLiftDrag. False: leave it to the game (nothing moves, or they are held).</summary>
        internal static bool Together(DockGroup group)
        {
            double dt = groupStep, push = dt;
            ShipSitu a = group.Anchor;
            if (a == null || !(dt > 0.0) || Held(a)) return false;
            double mass = 0.0;
            int n = 0;
            for (int i = 0; i < group.DockedShips.Count; i++)
            {
                Ship ship = One(group, i);
                if (ship == null) continue;
                double m = ship.Mass;
                if (!(m > 0.0) || double.IsInfinity(m)) continue;
                mass += m;
                if (ship.objSS.HasNavData()) push = 0.0;
                if (!Felt(ship)) continue;
                if (n == hulls.Length) Array.Resize(ref hulls, n * 2);
                hulls[n++] = HullOf(ship);
            }
            Vector2 drag, lift;
            Air(a, n, mass, dt, push, out drag, out lift);
            a.vAccDrag = drag;
            a.vAccLift = lift;
            for (int i = 0; i < group.DockedShips.Count; i++)
            {
                Ship ship = One(group, i);
                if (ship == null || Held(ship.objSS)) continue;
                ship.objSS.vAccDrag = drag;
                ship.objSS.vAccLift = lift;
            }
            return true;
        }

        private static Ship One(DockGroup group, int i)
        {
            DockGroupMember m = group.DockedShips[i];
            Ship ship = m == null ? null : m.Ship;
            return ship == null || ship.bDestroyed || ship.objSS == null ? null : ship;
        }

        private static HullAir.Hull HullOf(Ship ship) { return HullAir.Of(ship.nCols, ship.nRows, Points(ship), ship.objSS.fRot); }

        /// <summary>
        /// The first n hulls, moving as s does. The game moves every body to the end of the step before any ship, and Venus goes 19 km
        /// in half a second, so the air is read from where the body was when the ship was where she is.
        /// </summary>
        private static void Air(ShipSitu s, int n, double mass, double step, double push, out Vector2 drag, out Vector2 lift)
        {
            drag = lift = Vector2.zero;
            BodyOrbit bo = n == 0 || string.IsNullOrEmpty(s.strBOPORShip) ? null : CrewSim.system.GetBO(s.strBOPORShip);
            if (bo == null) return;
            double x, y, vx, vy;
            if (!(step > 0.0)) { x = bo.dXReal; y = bo.dYReal; vx = bo.dVelX; vy = bo.dVelY; }
            else if (!Carry.State(bo, Carry.Framed ? Carry.Start : StarSystem.fEpoch - step, 0, out x, out y, out vx, out vy))
            {
                vx = bo.dVelX; vy = bo.dVelY;
                x = bo.dXReal - vx * step; y = bo.dYReal - vy * step;
            }
            double rho = GasContainer.GetGasDensity(bo.GetAtmosphereAtDistance(Math.Sqrt((s.vPosx - x) * (s.vPosx - x) + (s.vPosy - y) * (s.vPosy - y))));
            if (!(rho > 0.0)) return;
            Vector2 rest = s.vAccIn + s.vAccRCS;
            if (!s.bIgnoreGrav) rest += s.vAccEx;
            double dx, dy, lx, ly;
            HullAir.Mean(hulls, n, mass, rho, (s.vVelX - vx) / Metre, (s.vVelY - vy) / Metre, rest.x / Metre, rest.y / Metre, s.fW, push, out dx, out dy, out lx, out ly);
            if (double.IsNaN(dx + dy + lx + ly) || double.IsInfinity(dx + dy + lx + ly)) return;
            drag = new Vector2((float)(dx * Metre), (float)(dy * Metre));
            lift = new Vector2((float)(lx * Metre), (float)(ly * Metre));
        }
    }

    /// <summary>RealLift: the game's own sum, which is skipped.</summary>
    [HarmonyPatch(typeof(Ship), "CalculateLiftDrag")]
    internal static class RealLiftOwnPatch
    {
        private static bool Prefix(Ship __instance)
        {
            if (!RealLiftAir.On || __instance.objSS == null) return true;
            try { RealLiftAir.Told(__instance); return false; }
            catch (Exception e) { RealLiftAir.Fail(e); return true; }
        }
    }

    /// <summary>RealLift: whose step it is.</summary>
    [HarmonyPatch(typeof(StarSystem), "UpdateShip")]
    internal static class RealLiftShipPatch
    {
        private static void Prefix(Ship ship) { if (RealLiftAir.On) RealLiftAir.Arm(ship); }

        private static Exception Finalizer(Exception __exception)
        {
            RealLiftAir.Disarm();
            return __exception;
        }
    }

    /// <summary>RealLift: a ship by herself, about to move. The body's pull is in vAccEx by now.</summary>
    [HarmonyPatch(typeof(ShipSitu), "TimeAdvance")]
    internal static class RealLiftStepPatch
    {
        private static void Prefix(ShipSitu __instance, double fTime)
        {
            if (!RealLiftAir.On) return;
            try { RealLiftAir.Step(__instance, fTime); }
            catch (Exception e) { RealLiftAir.Fail(e); }
        }
    }

    /// <summary>RealLift: docked ships, about to move. How long the step is.</summary>
    [HarmonyPatch(typeof(DockGroup), "TimeAdvance")]
    internal static class RealLiftGroupPatch
    {
        private static void Prefix(double timeDelta) { RealLiftAir.GroupStep(timeDelta); }
    }

    /// <summary>RealLift: docked ships. The game takes the mean of what each has, and then reads the gravity felt aboard from it.</summary>
    [HarmonyPatch(typeof(DockGroup), "CalculateAverageLiftDrag")]
    internal static class RealLiftMeanPatch
    {
        private static bool Prefix(DockGroup __instance)
        {
            if (!RealLiftAir.On) return true;
            try { return !RealLiftAir.Together(__instance); }
            catch (Exception e) { RealLiftAir.Fail(e); return true; }
        }
    }
}
