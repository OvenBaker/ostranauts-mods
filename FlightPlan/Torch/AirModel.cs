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
        internal readonly double[] Gases;       // kPa of each, in AirModel.Gases' order

        internal AirLayer(double topKm, double tempK, params double[] gases)
        {
            TopKm = topKm;
            TempK = tempK;
            Gases = gases;
            Kpa = 0.0;
            foreach (double g in gases) Kpa += g;
        }
    }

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
        internal double Kpa, TempK;
        internal double AboveAirKm;         // minus inside the air
        internal AirShare[] Mix;            // the largest gases first, AirModel.Shown of them at most; null outside the air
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
            AirLayer lo, hi;
            double t;
            if (!Between(km, out lo, out hi, out t)) return;
            kpa = lo.Kpa + (hi.Kpa - lo.Kpa) * t;
            tempK = lo.TempK + (hi.TempK - lo.TempK) * t;
        }

        /// <summary>What the air at this distance is made of, the largest gases first, by their share of the pressure.</summary>
        internal AirShare[] Mix(double km)
        {
            List<AirShare> all = new List<AirShare>();
            AirLayer lo, hi;
            double t, sum = 0.0;
            if (!Between(km, out lo, out hi, out t)) return all.ToArray();
            for (int i = 0; i < hi.Gases.Length; i++)
            {
                double kpa = lo.Gases[i] + (hi.Gases[i] - lo.Gases[i]) * t;
                if (kpa <= 0.0) continue;
                sum += kpa;
                all.Add(new AirShare { Gas = AirModel.Gases[i], Share = kpa });
            }
            all.Sort((a, b) => b.Share.CompareTo(a.Share));
            if (all.Count > AirModel.Shown) all.RemoveRange(AirModel.Shown, all.Count - AirModel.Shown);
            for (int i = 0; i < all.Count; i++) all[i] = new AirShare { Gas = all[i].Gas, Share = all[i].Share / sum };
            return all.ToArray();
        }

        private bool Between(double km, out AirLayer lo, out AirLayer hi, out double t)
        {
            for (int i = 0; i < air.Length; i++)
            {
                if (km > air[i].TopKm) continue;
                hi = air[i];
                lo = i == 0 ? hi : air[i - 1];
                t = i == 0 ? 0.0 : (km - lo.TopKm) / (hi.TopKm - lo.TopKm);
                return true;
            }
            lo = hi = new AirLayer();
            t = 0.0;
            return false;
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
        internal const int Shown = 3;                                       // gases named: no air in the game has more
        /// <summary>The gases of the game's air tables, by the names its own gas readout gives them.</summary>
        internal static readonly string[] Gases = { "CO2", "CH4", "NH3", "N2", "H2SO4", "O2", "H2O", "H2", "He2", "CO", "Smoke" };

        /// <summary>
        /// The figures for a ship at x, y (AU) from the body's centre, moving at vx, vy (AU/s) against the body's own motion.
        /// sizeKm is the ship's size as the game counts it (ShipSitu.Size, metres / 1000): it takes the air that much
        /// further out, and counts a crash that much sooner.
        /// held: fixed to a station, the ground or an orbit, where its speed through the air means nothing.
        /// </summary>
        internal static AirReading Read(AirBody body, double x, double y, double vx, double vy, double sizeKm, bool held)
        {
            double r = Math.Sqrt(x * x + y * y), km = r * KmPerAu, kpa, temp;
            body.At(km + sizeKm, out kpa, out temp);
            bool air = kpa >= Least;
            return new AirReading
            {
                AltitudeKm = Math.Max(0.0, km - body.RadiusKm - sizeKm),
                Climb = r > 0.0 ? (x * vx + y * vy) / r * MetresPerAu : 0.0,
                // The game's air does not turn with the planet: drag and Ad Aspera's heating both go by the speed against the body itself.
                Airspeed = air && !held ? Math.Sqrt(vx * vx + vy * vy) * MetresPerAu : double.NaN,
                Kpa = air ? kpa : double.NaN,
                TempK = air ? temp : double.NaN,
                AboveAirKm = km + sizeKm - body.EdgeKm,
                Mix = kpa >= Line ? body.Mix(km + sizeKm) : null
            };
        }
    }

    /// <summary>Where things go on the Air Data panel, in shares of it. The plate's corners, with their screws, take 0.05 by 0.17 each.</summary>
    internal static class AirLayout
    {
        internal const int Rows = 3, AirTemp = 2, Ram = 5, Pressure = 6, Mix = 7, Windows = Mix + AirModel.Shown;
        // Down the left side, down the right, then two rows across both: the pressure, and the mix with a window for each gas.
        internal static readonly string[] Labels = { "Altitude", "Climb Rate", "Air Temp", "Above Air", "Airspeed", "Ram Temp", "Pressure", "Air Mix" };
        internal static readonly Layout.Box Title = new Layout.Box(0f, 0.85f, 1f, 0.98f);

        private const float Pitch = 0.155f, High = 0.135f, Left = 0.225f, Right = 0.94f, Gap = 0.01f;
        private static float Bottom(int i) { return 0.695f - (i < Pressure ? i % Rows : i < Mix ? Rows : Rows + 1) * Pitch; }

        internal static Layout.Box Label(int i)
        {
            float x = i < Rows || i >= Pressure ? 0.055f : 0.515f, y = Bottom(i);
            return new Layout.Box(x, y, x + 0.165f, y + High);
        }

        /// <summary>A figure's window. ram: whether there is a ram temperature; without one the air's takes its room.</summary>
        internal static Layout.Box Well(int i, bool ram = true)
        {
            float all = Right - Left, wide = i >= Mix ? (all - (AirModel.Shown - 1) * Gap) / AirModel.Shown : i == Pressure || (i == AirTemp && !ram) ? all : 0.255f;
            float x = i >= Mix ? Left + (i - Mix) * (wide + Gap) : i < Rows || i == Pressure ? Left : Right - wide, y = Bottom(i);
            return new Layout.Box(x, y, x + wide, y + High);
        }
    }
}
