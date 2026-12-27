// What the Air Data module reads from the game: which body's air the ship is in, that body's table, and Ad Aspera's ram
// temperature where Ad Aspera is there. The sums are in AirModel.cs.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace FlightPlan
{
    internal static class AirData
    {
        private delegate BodyOrbit Strongest(StarSystem system, ShipSitu at, ref Vector2 pull, ref BodyOrbit nearest);
        private static readonly Strongest Fast = Find();

        private static Strongest Find()
        {
            MethodInfo m = AccessTools.Method(typeof(StarSystem), "GetGreatestGravBOFast");
            return m == null ? null : (Strongest)Delegate.CreateDelegate(typeof(Strongest), null, m, false);
        }

        private static readonly ConditionalWeakTable<BodyOrbit, AirBody> Bodies = new ConditionalWeakTable<BodyOrbit, AirBody>();

        /// <summary>A body for the air sums. Its table does not change while the game runs, so it is made once.</summary>
        internal static AirBody Of(BodyOrbit bo) { return Bodies.GetValue(bo, Make); }

        private static AirBody Make(BodyOrbit bo)
        {
            List<AirLayer> air = new List<AirLayer>();
            if (bo.aAtmospheres != null) foreach (JsonAtmosphere a in bo.aAtmospheres)
                air.Add(new AirLayer(a.fMaxAltitude, a.fTemp, a.fCO2, a.fCH4, a.fNH3, a.fN2, a.fH2SO4, a.fO2, a.fH2O, a.fH2, a.fHe2, a.fCO, a.fSmoke));     // in AirModel.Gases' order
            return new AirBody(bo.strName, bo.fRadiusKM, air);
        }

        /// <summary>
        /// The body whose air the game gives this ship (Ship.UpdateGravAndAtmo's boAtmo, chosen in StarSystem's ship step): the
        /// nearest by its centre, not the one that pulls hardest. A ship held to something keeps the one it had.
        /// </summary>
        internal static BodyOrbit BodyFor(ShipSitu at)
        {
            if ((at.bIsBO || at.bBOLocked || at.bOrbitLocked) && at.BOGreatestGrav != null && at.BOClosest != null) return at.BOClosest;
            Vector2 pull = Vector2.zero;
            BodyOrbit nearest = null, strongest = Fast != null ? Fast(CrewSim.system, at, ref pull, ref nearest)
                : CrewSim.system.GetGreatestGravBO(at, StarSystem.fEpoch, ref pull, ref nearest);
            return nearest ?? strongest;
        }

        private static bool Fixed(ShipSitu s) { return s != null && (s.bIsBO || s.bBOLocked || s.bOrbitLocked); }

        /// <summary>The body Target Data gives a ship's range and speed against: the one that pulls hardest, or a station's parent.</summary>
        private static BodyOrbit Reference(ShipSitu at)
        {
            BodyOrbit b = string.IsNullOrEmpty(at.strBOPORShip) ? null : CrewSim.system.GetBO(at.strBOPORShip);
            return b != null && b.IsPlaceholder() ? b.boParent : b;
        }

        private static AirReading Seen(BodyOrbit from, ShipSitu at, bool held)
        {
            from.UpdateTime(StarSystem.fEpoch);
            return AirModel.Read(Of(from), at.vPosx - from.dXReal, at.vPosy - from.dYReal, at.vVelX - from.dVelX, at.vVelY - from.dVelY, at.GetRadiusAU() * AirModel.KmPerAu, held);
        }

        /// <summary>The figures for this ship now, and the body whose air it is in. False if there is no saying.</summary>
        internal static bool Read(Ship ship, out AirReading now, out BodyOrbit body)
        {
            now = new AirReading();
            body = null;
            ShipSitu at = ship == null ? null : ship.objSS;
            if (at == null || CrewSim.system == null || (body = BodyFor(at)) == null) return false;
            bool held = Fixed(at) || (at._dockGroup != null && Fixed(at._dockGroup.Anchor));
            now = Seen(body, at, held);
            // Beside a small moon the air is the moon's, though the planet still pulls harder. The height and climb stay the planet's, as Target Data's do.
            BodyOrbit by = Reference(at) ?? body;
            if (by != body)
            {
                AirReading r = Seen(by, at, held);
                now.AltitudeKm = r.AltitudeKm;
                now.Climb = r.Climb;
            }
            if (by.IsAsteroidField) now.AltitudeKm = now.Climb = double.NaN;     // a cloud of rocks: it has no surface
            return true;
        }

        // ------------------------------------------------------------- Ad Aspera

        private static bool looked;
        private static Func<Ship, object> outside;
        private static FieldInfo any, driving, over;

        /// <summary>Whether Ad Aspera is there to say how hot the air runs against the hull. If not, the panel has no line for it.</summary>
        internal static bool HasRam
        {
            get
            {
                if (looked) return outside != null;
                looked = true;
                Type air = AccessTools.TypeByName("AdAspera.Outside"), state = air == null ? null : AccessTools.Inner(air, "State");
                if (state == null) return false;
                any = AccessTools.Field(state, "Any");
                driving = AccessTools.Field(state, "Driving");
                over = AccessTools.Field(state, "Body");
                MethodInfo of = AccessTools.Method(air, "For", new[] { typeof(Ship) });
                if (any != null && driving != null && over != null && of != null) outside = (Func<Ship, object>)Delegate.CreateDelegate(typeof(Func<Ship, object>), of, false);
                return outside != null;
            }
        }

        /// <summary>Ad Aspera's ram temperature in K, or NaN with no air, or while Ad Aspera goes by another body than the game's air does.</summary>
        internal static double RamK(Ship ship, BodyOrbit body)
        {
            object s = outside(ship);
            return s != null && (bool)any.GetValue(s) && (string)over.GetValue(s) == body.strName ? (double)driving.GetValue(s) : double.NaN;
        }
    }
}
