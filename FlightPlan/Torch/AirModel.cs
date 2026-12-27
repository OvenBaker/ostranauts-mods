// The air data sums: given a body, and where a ship is and how fast it goes seen from that body, how high it is, how fast
// it climbs, what the air outside is like and how far off the edge of the air is. No game code and no Unity, so that a
// plan can ask the same of any point along its path (docs/AIR-DATA.md says how). Also where things go on the module's panel.
using System;
using System.Collections.Generic;

namespace FlightPlan
{
    /// <summary>One row of a body's air table: what the air is like at this distance from the body's centre.</summary>
    internal struct AirLayer
    {
        internal readonly double TopKm, Kpa, TempK;
        internal AirLayer(double topKm, double kpa, double tempK) { TopKm = topKm; Kpa = kpa; TempK = tempK; }
    }

    /// <summary>The six figures. NaN where there is nothing true to say: no air, or a ship held still in it.</summary>
    internal struct AirReading
    {
        internal double AltitudeKm;         // the ship's centre above the body's radius
        internal double Climb;              // m/s, up is plus
        internal double Airspeed;           // m/s
        internal double Kpa, TempK;
        internal double AboveAirKm;         // minus inside the air
    }

    /// <summary>A body as the air sums see it. Distances from its centre, in km as the game counts them (AirModel.KmPerAu).</summary>
    internal sealed class AirBody
    {
        internal readonly string Name;
        internal readonly double RadiusKm;
        /// <summary>Where the pressure falls through the game's line for air; NaN for a body with none.</summary>
        internal readonly double EdgeKm;
        private readonly AirLayer[] air;    // from the ground up

        internal AirBody(string name, double radiusKm, IEnumerable<AirLayer> layers)
        {
            Name = name;
            RadiusKm = radiusKm;
            air = new List<AirLayer>(layers).ToArray();
            EdgeKm = Edge();
        }

        /// <summary>
        /// The air at this distance, as the game reads its table: straight lines between one row and the next, the lowest row all
        /// the way down, nothing above the highest.
        /// </summary>
        internal void At(double km, out double kpa, out double tempK)
        {
            kpa = tempK = 0.0;
            for (int i = 0; i < air.Length; i++)
            {
                if (km > air[i].TopKm) continue;
                AirLayer hi = air[i], lo = i == 0 ? hi : air[i - 1];
                double t = i == 0 ? 0.0 : (km - lo.TopKm) / (hi.TopKm - lo.TopKm);
                kpa = lo.Kpa + (hi.Kpa - lo.Kpa) * t;
                tempK = lo.TempK + (hi.TempK - lo.TempK) * t;
                return;
            }
        }

        // Not BodyOrbit.RadiusAtmo: that stops at the highest row still above the line, and so leaves out the stretch above it
        // where the pressure is still coming down to the line (146 km of it at Venus).
        private double Edge()
        {
            for (int i = air.Length - 1; i >= 0; i--)
            {
                if (air[i].Kpa < AirModel.Line) continue;
                if (i == air.Length - 1) return air[i].TopKm;
                return air[i].TopKm + (air[i + 1].TopKm - air[i].TopKm) * (air[i].Kpa - AirModel.Line) / (air[i].Kpa - air[i + 1].Kpa);
            }
            return double.NaN;
        }
    }

    internal static class AirModel
    {
        internal const double KmPerAu = 149597872.0;                        // the game's, for its air tables and radii
        internal const double MetresPerAu = 1.0 / 6.6845869117759804E-12;   // the game's, for speeds; Ad Aspera's too
        internal const double Line = 0.05;                                  // kPa: BodyOrbit.AtmoKPaThreshold
        internal const double Least = 0.01;                                 // kPa: below this stock's Flight Dynamics shows a dash
        internal const double WarmK = 440.0;                                // ram temperature turns amber; Torchship's scoop shuts at 450 K

        /// <summary>
        /// The figures for a ship at x, y (AU) from the body's centre, moving at vx, vy (AU/s) against the body's own motion.
        /// sizeKm is the ship's size as the game counts it (ShipSitu.Size, metres / 1000): it takes the air that much further out.
        /// held: fixed to a station, the ground or an orbit, where its speed through the air means nothing.
        /// </summary>
        internal static AirReading Read(AirBody body, double x, double y, double vx, double vy, double sizeKm, bool held)
        {
            double r = Math.Sqrt(x * x + y * y), km = r * KmPerAu, kpa, temp;
            body.At(km + sizeKm, out kpa, out temp);
            bool air = kpa >= Least;
            return new AirReading
            {
                AltitudeKm = km - body.RadiusKm,
                Climb = r > 0.0 ? (x * vx + y * vy) / r * MetresPerAu : 0.0,
                // The game's air does not turn with the planet: drag and Ad Aspera's heating both go by the speed against the body itself.
                Airspeed = air && !held ? Math.Sqrt(vx * vx + vy * vy) * MetresPerAu : double.NaN,
                Kpa = air ? kpa : double.NaN,
                TempK = air ? temp : double.NaN,
                AboveAirKm = km + sizeKm - body.EdgeKm
            };
        }
    }

    /// <summary>Where things go on the Air Data panel, in shares of it. The plate's corners, with their screws, take 0.05 by 0.17 each.</summary>
    internal static class AirLayout
    {
        internal const int Rows = 4, Ram = 7;
        internal static readonly string[] Labels = { "Altitude", "Climb Rate", "Airspeed", "Above Air", "Nearest", "Pressure", "Air Temp", "Ram Temp" };
        internal static readonly Layout.Box Title = new Layout.Box(0f, 0.85f, 1f, 0.98f);

        private static float Bottom(int i) { return 0.67f - i % Rows * 0.185f; }

        internal static Layout.Box Label(int i)
        {
            float x = i < Rows ? 0.055f : 0.515f, y = Bottom(i);
            return new Layout.Box(x, y + 0.015f, x + 0.165f, y + 0.145f);
        }

        internal static Layout.Box Well(int i)
        {
            float x = i < Rows ? 0.225f : 0.685f, y = Bottom(i);
            return new Layout.Box(x, y, x + 0.255f, y + 0.16f);
        }
    }
}
