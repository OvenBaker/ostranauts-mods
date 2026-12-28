// The air's push through the step about to be flown, under Ad Aspera's RealLift. The game works lift and drag out after a ship
// has moved and holds them for the next steps, so what a ship has is what she is about to feel. RealLift works them out as
// she takes the step, thrust and all, after Cruise has given its order. This has Ad Aspera's own routines do that sum
// early, for the thrust Cruise has in mind. They are found by name, since they are not for other mods: if they are not there,
// or RealLift is off, Cruise goes by what the ship has.
using System;
using HarmonyLib;
using SolarSystem;
using UnityEngine;

namespace FlightPlan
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

        /// <summary>Whether a ship's push is still to be worked out as she takes the step.</summary>
        internal static bool On { get { return !broken && Found && Real(); } }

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
