// The Air Data module's sums: from the air outside (as the scoop has it) and the ship's motion against a body, how high it is,
// how fast it climbs, what the air is made of and how far off the edge of the air is. No game code and no Unity. Also where
// things go on the module's panel.
using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>One gas and its share of the pressure, 0 to 1.</summary>
    internal struct AirShare
    {
        internal string Gas;
        internal double Share;
    }

    /// <summary>The figures. NaN where there is nothing true to say: no air, or a ship held still in it.</summary>
    internal struct AirReading
    {
        internal double AltitudeKm;         // from the ship's edge to the body's radius, as Target Data's RNG: nought is a crash
        internal double Climb;              // m/s, up is plus
        internal double Airspeed;           // m/s
        internal double Kpa, TempK, RamK;
        internal double AboveAirKm;         // minus inside the air
        internal AirShare[] Mix;            // the largest gases first, AirDataModel.Shown of them at most; null outside the air
    }

    internal static class AirDataModel
    {
        internal const double KmPerAu = 149597872.0;                        // the game's, for its air tables and radii
        internal const double MetresPerAu = 1.0 / 6.6845869117759804E-12;   // the game's, for speeds; Ad Aspera's too
        internal const double Line = 0.05;                                  // kPa: BodyOrbit.AtmoKPaThreshold
        internal const double Least = 0.01;                                 // kPa: below this stock's Flight Dynamics shows a dash
        internal const double WarmK = ScoopModel.ReopenK;                   // ram temperature turns amber: a scoop that has shut stays shut above this
        internal const int Shown = 3;                                       // gases named: no air in the game has more

        /// <summary>How high a ship is, this far from a body's centre. sizeKm is its size as the game counts it (ShipSitu.Size): it counts a crash that much sooner.</summary>
        internal static double AltitudeKm(double km, double radiusKm, double sizeKm) { return Math.Max(0.0, km - radiusKm - sizeKm); }

        /// <summary>m/s straight up for a ship at x, y (AU) from the body's centre, moving at vx, vy (AU/s) against the body's own motion.</summary>
        internal static double Climb(double x, double y, double vx, double vy)
        {
            double r = Math.Sqrt(x * x + y * y);
            return r > 0.0 ? (x * vx + y * vy) / r * MetresPerAu : 0.0;
        }

        /// <summary>
        /// Everything about the air. speed: m/s against the body itself, for the game's air does not turn with the planet. held:
        /// fixed to a station, the ground or an orbit, where that speed means nothing. aboveKm: how far past the edge of the air.
        /// </summary>
        internal static AirReading Read(ScoopModel.Air air, double speed, bool held, double aboveKm)
        {
            double kpa = air == null ? 0.0 : air.Pressure;
            bool there = kpa >= Least, thick = kpa >= Line;
            return new AirReading
            {
                AltitudeKm = double.NaN,
                Climb = double.NaN,
                Airspeed = there && !held ? speed : double.NaN,
                Kpa = there ? kpa : double.NaN,
                TempK = there ? air.TempK : double.NaN,
                RamK = thick ? Math.Max(air.TempK, air.DrivingK) : double.NaN,
                AboveAirKm = aboveKm,
                Mix = thick ? Mix(air) : null
            };
        }

        /// <summary>What the air is made of, the largest gases first, by their share of the pressure.</summary>
        internal static AirShare[] Mix(ScoopModel.Air air)
        {
            List<AirShare> all = new List<AirShare>();
            double sum = air.Pressure;
            foreach (KeyValuePair<string, double> g in air.Kpa) if (g.Value > 0.0) all.Add(new AirShare { Gas = g.Key, Share = g.Value / sum });
            all.Sort((a, b) => b.Share.CompareTo(a.Share));
            if (all.Count > Shown) all.RemoveRange(Shown, all.Count - Shown);
            return all.ToArray();
        }
    }

    /// <summary>Where things go on the Air Data panel, in shares of it. The plate's corners, with their screws, take 0.05 by 0.17 each.</summary>
    internal static class AirLayout
    {
        internal struct Box { internal readonly float X0, Y0, X1, Y1; internal Box(float a, float b, float c, float d) { X0 = a; Y0 = b; X1 = c; Y1 = d; } }

        internal const int Rows = 3, AirTemp = 2, Ram = 5, Pressure = 6, Mix = 7, Windows = Mix + AirDataModel.Shown;
        // Down the left side, down the right, then two rows across both: the pressure, and the mix with a window for each gas.
        internal static readonly string[] Labels = { "Altitude", "Climb Rate", "Air Temp", "Above Air", "Airspeed", "Ram Temp", "Pressure", "Air Mix" };
        internal static readonly Box Title = new Box(0f, 0.85f, 1f, 0.98f);

        private const float Pitch = 0.155f, High = 0.135f, Left = 0.225f, Right = 0.94f, Gap = 0.01f;
        private static float Bottom(int i) { return 0.695f - (i < Pressure ? i % Rows : i < Mix ? Rows : Rows + 1) * Pitch; }

        internal static Box Label(int i)
        {
            float x = i < Rows || i >= Pressure ? 0.055f : 0.515f, y = Bottom(i);
            return new Box(x, y, x + 0.165f, y + High);
        }

        /// <summary>A figure's window.</summary>
        internal static Box Well(int i)
        {
            float all = Right - Left, wide = i >= Mix ? (all - (AirDataModel.Shown - 1) * Gap) / AirDataModel.Shown : i == Pressure ? all : 0.255f;
            float x = i >= Mix ? Left + (i - Mix) * (wide + Gap) : i < Rows || i == Pressure ? Left : Right - wide, y = Bottom(i);
            return new Box(x, y, x + wide, y + High);
        }
    }
}
