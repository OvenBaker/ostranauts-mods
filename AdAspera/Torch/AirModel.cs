using System;
using System.Collections.Generic;

namespace AdAspera
{
    /// <summary>
    /// The air of each planet and Titan by height, from measured profiles (docs/AIR.md has the sources, and which rows are
    /// estimates). Between rows pressure and density fall by a constant factor per km, as real air does, and temperature
    /// goes in a straight line. Pure arithmetic: nothing here touches the game.
    /// </summary>
    internal sealed class AirModel
    {
        internal struct Sample { public double Pressure, Temp, Density; }   // kPa, K, kg/m3

        private const double Vanishing = 1e-13;     // kg/m3: no air worth the name from here up
        internal const double Thin = 1e-6;          // kg/m3: the top of the air, for the nav map and torch courses: about 0.003 g even at 10 km/s
        internal const double Felt = 1e-8;          // kg/m3: a ship at orbital speed starts to lose speed worth counting

        private readonly double zero;               // km above the game's surface where the table's height 0 lies
        private readonly double[] h, lnP, t, lnD;

        // Rows of height km, pressure kPa, temperature K, density kg/m3.
        private AirModel(double zeroKm, params double[] rows)
        {
            zero = zeroKm;
            int n = rows.Length / 4;
            h = new double[n]; lnP = new double[n]; t = new double[n]; lnD = new double[n];
            for (int i = 0; i < n; i++)
            {
                h[i] = rows[4 * i]; lnP[i] = Math.Log(rows[4 * i + 1]); t[i] = rows[4 * i + 2]; lnD[i] = Math.Log(rows[4 * i + 3]);
            }
        }

        /// <summary>The air this many km above the game's surface. Past either end the last two rows' trend carries on.</summary>
        internal Sample At(double altKm)
        {
            double a = Math.Max(altKm, 0.0) - zero;
            int i = 1;
            while (i < h.Length - 1 && a > h[i]) i++;
            double f = (a - h[i - 1]) / (h[i] - h[i - 1]), g = Math.Max(0.0, Math.Min(1.0, f));
            Sample s;
            s.Density = Math.Exp(lnD[i - 1] + (lnD[i] - lnD[i - 1]) * f);
            s.Pressure = Math.Exp(lnP[i - 1] + (lnP[i] - lnP[i - 1]) * f);
            s.Temp = t[i - 1] + (t[i] - t[i - 1]) * g;
            if (!(s.Density > Vanishing)) { s.Density = 0.0; s.Pressure = 0.0; }
            return s;
        }

        /// <summary>The height (km) below which air is dense enough to slow a ship at orbital speed.</summary>
        internal double FeltBelow() { return Below(Felt); }

        /// <summary>The height (km) below which the air is denser than this (kg/m3).</summary>
        internal double Below(double dense)
        {
            double lo = 0.0, hi = 5000.0;
            for (int i = 0; i < 40; i++)
            {
                double mid = 0.5 * (lo + hi);
                if (At(mid).Density > dense) lo = mid; else hi = mid;
            }
            return lo;
        }

        /// <summary>
        /// Lift rotor efficiency for a raw figure of pressure over 100 kPa. At 1 and above it is the game's own (at most
        /// 1.5). Below, rotors spin faster in thinner air: the figure is raised to this power (1 = the game's own).
        /// </summary>
        internal static double Rotor(double raw, double power)
        {
            if (!(raw > 0.0)) return 0.0;
            if (raw >= 1.0) return Math.Min(raw, 1.5);
            return Math.Pow(raw, power);
        }

        internal static AirModel For(string body)
        {
            AirModel m;
            return body != null && Bodies.TryGetValue(body, out m) ? m : null;
        }

        // The game's giants have their "surface" at crushing depth; its own tables put 1 bar 150 km (Jupiter) or 200 km above it.
        private static readonly Dictionary<string, AirModel> Bodies = new Dictionary<string, AirModel>
        {
            { "Venus", new AirModel(0,
                0, 9216, 731, 65.3,   10, 4720, 651, 38.0,   20, 2214, 576, 20.3,   30, 928, 492, 9.94,   40, 333, 415, 4.22,
                50, 100, 347, 1.52,   60, 22.0, 268, 0.429,   70, 3.44, 244, 0.074,   80, 0.445, 196, 0.0119,   90, 0.0317, 165, 1.0e-3,
                100, 2.25e-3, 174, 6.7e-5,   110, 2.1e-4, 194, 5.5e-6,   150, 4.2e-8, 200, 1e-9,   190, 5.5e-10, 200, 1e-11) },
            { "Earth", new AirModel(0,
                0, 101.3, 288.15, 1.225,   11, 22.6, 216.65, 0.364,   20, 5.53, 216.65, 0.0889,   30, 1.20, 226.5, 0.0184,
                50, 0.0798, 270.65, 1.03e-3,   80, 1.05e-3, 198.6, 1.85e-5,   100, 3.2e-5, 195, 5.6e-7,   150, 4.5e-7, 634, 2.08e-9,
                200, 8.5e-8, 855, 2.54e-10,   300, 8.8e-9, 976, 1.92e-11,   400, 1.45e-9, 996, 2.80e-12,   500, 3.0e-10, 999, 5.2e-13) },
            { "Mars", new AirModel(0,
                0, 0.762, 237, 0.0168,   4, 0.539, 223, 0.0127,   32, 0.0312, 175, 9.3e-4,   40, 0.0123, 157, 4.1e-4,
                56, 1.56e-3, 137, 6.0e-5,   80, 6.7e-5, 137, 2.6e-6,   104, 3.0e-6, 149, 1.1e-7,   130, 8.8e-8, 120, 3.8e-9,
                155, 5.8e-9, 185, 1.5e-10,   175, 1.0e-9, 158, 2.8e-11,   190, 2.5e-10, 143, 6.6e-12) },
            { "Jupiter", new AirModel(150,
                -132, 2200, 429, 1.37,   -90, 1000, 340, 0.78,   0, 100, 165, 0.16,   17, 50, 133, 0.101,   30, 25, 117, 0.057,
                47, 10, 114, 0.024,   92, 1.0, 147, 1.8e-3,   148, 0.11, 169, 1.8e-4,   320, 1e-4, 200, 1.3e-7,   850, 3.4e-8, 900, 1e-11) },
            { "Saturn", new AirModel(200,
                -200, 1000, 260, 0.95,   -14, 130, 146, 0.221,   0, 100, 135, 0.185,   49, 33, 96.5, 0.085,   90, 10, 83.4, 0.030,
                143, 2.0, 90.5, 5.5e-3,   200, 0.50, 124, 1.0e-3,   273, 0.126, 143, 2.2e-4,   377, 0.020, 139, 3.6e-5,
                1627, 5.8e-8, 400, 3.6e-11) },
            { "Uranus", new AirModel(200,
                -200, 1000, 150, 2.1,   -27.5, 231, 101, 0.727,   0, 100, 76.4, 0.416,   27, 36, 57.4, 0.201,   50, 13, 53.2, 0.079,
                82, 3.2, 55.5, 0.018,   130, 0.50, 67.9, 2.3e-3,   184, 0.079, 80.8, 3.1e-4,   232, 0.025, 96, 8.3e-5,
                1250, 4.7e-8, 500, 3e-11) },
            { "Neptune", new AirModel(200,
                -150, 1000, 140, 2.3,   -54, 627, 135, 1.45,   -30, 316, 110, 0.90,   0, 100, 71.5, 0.437,   17, 40, 56.0, 0.222,
                38, 10, 51.8, 0.060,   59, 2.5, 58.3, 0.0135,   104, 0.32, 100, 9.8e-4,   141, 0.10, 124, 2.5e-4,   180, 0.035, 131, 8.4e-5,
                1000, 1.6e-8, 500, 1e-11) },
            { "Titan", new AirModel(0,
                0, 146.7, 93.7, 5.3,   20, 49.4, 77.0, 2.14,   40, 14.4, 71.2, 0.68,   60, 4.28, 77.5, 0.185,   100, 0.962, 143, 0.022,
                150, 0.250, 163, 5.1e-3,   200, 0.075, 169, 1.5e-3,   250, 0.03, 187, 5.4e-4,   500, 1.5e-5, 170, 3e-7,
                955, 1.2e-7, 150, 2.7e-9,   1400, 4.5e-10, 150, 1e-11) },
        };
    }
}
