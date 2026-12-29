// The air outside a ship, read in one way for everything of ours that asks: the atmosphere scoop (Scoops.cs) and the Air
// Data panel (AirDataPanel.cs).
using System;
using System.Reflection;
using AdAspera;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    internal static class OutsideAir
    {
        // ------------------------------------------------------------- whose air

        private delegate BodyOrbit Strongest(StarSystem system, ShipSitu at, ref Vector2 pull, ref BodyOrbit nearest);
        private static readonly Strongest Fast = Find();

        private static Strongest Find()
        {
            MethodInfo m = AccessTools.Method(typeof(StarSystem), "GetGreatestGravBOFast");
            return m == null ? null : (Strongest)Delegate.CreateDelegate(typeof(Strongest), null, m, false);
        }

        /// <summary>
        /// The body whose air the game gives this ship (Ship.UpdateGravAndAtmo's boAtmo, chosen in StarSystem's ship step): the
        /// nearest by its centre, not the one that pulls hardest. A ship held to something keeps the one it had.
        /// </summary>
        private static BodyOrbit BodyFor(ShipSitu at)
        {
            if (Held(at) && at.BOGreatestGrav != null && at.BOClosest != null) return at.BOClosest;
            Vector2 pull = Vector2.zero;
            BodyOrbit nearest = null, strongest = Fast != null ? Fast(CrewSim.system, at, ref pull, ref nearest)
                : CrewSim.system.GetGreatestGravBO(at, StarSystem.fEpoch, ref pull, ref nearest);
            return nearest ?? strongest;
        }

        /// <summary>The body that pulls hardest on a ship here, and its pull, AU/s2.</summary>
        internal static BodyOrbit Puller(ShipSitu at, out Vector2 pull)
        {
            pull = Vector2.zero;
            BodyOrbit nearest = null;
            return Fast != null ? Fast(CrewSim.system, at, ref pull, ref nearest) : CrewSim.system.GetGreatestGravBO(at, StarSystem.fEpoch, ref pull, ref nearest);
        }

        /// <summary>Fixed to a station, the ground or an orbit.</summary>
        internal static bool Held(ShipSitu s) { return s != null && (s.bIsBO || s.bBOLocked || s.bOrbitLocked); }

        // ------------------------------------------------------------- the air

        private static Func<Ship, object> outside;
        private static FieldInfo any, speed, driving, over;
        private static bool tried;

        private static bool Known()
        {
            if (tried) return outside != null;
            tried = true;
            try
            {
                const BindingFlags all = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                Type air = typeof(Radiators).Assembly.GetType("AdAspera.Outside", true), state = air.GetNestedType("State", all);
                any = state.GetField("Any", all); speed = state.GetField("Speed", all); driving = state.GetField("Driving", all); over = state.GetField("Body", all);
                if (any == null || speed == null || driving == null || over == null) throw new MissingFieldException("AdAspera.Outside.State", "Any, Speed, Driving or Body");
                outside = (Func<Ship, object>)Delegate.CreateDelegate(typeof(Func<Ship, object>), air.GetMethod("For", all));
            }
            catch (Exception e)
            {
                outside = null;
                if (Plugin.Log != null) Plugin.Log.LogError("The atmosphere scoop and the Air Data module cannot work: Ad Aspera's outside air was not found. " + e.Message);
            }
            return outside != null;
        }

        /// <summary>
        /// The air outside this ship, and whose it is: Ad Aspera's speed and ram temperature, and each gas's own pressure from
        /// the game's atmosphere at the ship's height (Ad Aspera's smoothed one, the same it reads), which is its size further
        /// out than its middle. Null if there is no saying; with no air, one of no pressure.
        /// </summary>
        internal static ScoopModel.Air Of(Ship ship, out BodyOrbit body)
        {
            body = null;
            ShipSitu at = ship == null ? null : ship.objSS;
            if (at == null || CrewSim.system == null || !Known()) return null;
            body = BodyFor(at);
            if (body == null) return null;
            body.UpdateTime(StarSystem.fEpoch);
            JsonAtmosphere a = body.GetAtmosphereAtDistance((double)at.GetRadiusAU() + at.GetDistance(body.dXReal, body.dYReal));
            if (a == null || !(a.fTemp > 1f)) return null;
            // Ad Aspera has no air for a station, or a ship landed at one: the air is there, the airspeed is not.
            object st = outside(ship);
            bool moving = st != null && (bool)any.GetValue(st), same = moving && (string)over.GetValue(st) == body.strName;
            ScoopModel.Air air = new ScoopModel.Air { TempK = a.fTemp, Speed = same ? (double)speed.GetValue(st) : 0.0, DrivingK = same ? (double)driving.GetValue(st) : moving ? double.NaN : a.fTemp };
            return air.With("CO2", a.fCO2).With("CH4", a.fCH4).With("NH3", a.fNH3).With("N2", a.fN2).With("H2SO4", a.fH2SO4).With("O2", a.fO2)
                .With("H2O", a.fH2O).With("H2", a.fH2).With("He2", a.fHe2).With("CO", a.fCO).With("Smoke", a.fSmoke);
        }

        /// <summary>
        /// Where a body's air ends, km from its centre, or NaN for one with none: where the game takes a coasting ship off its
        /// fixed orbit. Ad Aspera puts that at 0.05 kPa, the game's own line, or with RealHeights where the air is first felt.
        /// </summary>
        internal static double EdgeKm(BodyOrbit body)
        {
            double au = body.aAtmospheres == null || body.aAtmospheres.Length == 0 ? 0.0 : body.RadiusAtmo;
            return au > 0.0 ? au * AirDataModel.KmPerAu : double.NaN;
        }
    }
}
