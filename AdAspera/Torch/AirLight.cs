using System;
using System.Collections.Generic;

namespace AdAspera
{
    /// <summary>
    /// What a world's air does to sunlight, and what light a planet or moon throws back. Pure arithmetic. Colours are scaled to
    /// the same brightness whatever their hue, so a tint alone never makes a ship darker; strengths are kept apart from them.
    /// The colours are chosen by eye from what is known of each air: what it scatters away, and what it soaks up.
    /// </summary>
    internal sealed class AirLight
    {
        internal double Ref;                        // kPa at which the air shows its colour well
        internal double[] High, Low, Sky;           // sunlight from overhead, from the horizon, and what the air scatters into the shadows
        internal double Dim = 1.0;                  // how much of the light is left deep in it

        internal static readonly Dictionary<string, AirLight> Airs = new Dictionary<string, AirLight>
        {
            { "Venus", new AirLight { Ref = 100, High = Hue(1, 0.90, 0.66), Low = Hue(1, 0.55, 0.20), Sky = Hue(1, 0.92, 0.74) } },
            { "Earth", new AirLight { Ref = 100, High = Hue(1, 0.96, 0.88), Low = Hue(1, 0.50, 0.22), Sky = Hue(0.72, 0.85, 1) } },
            { "Mars", new AirLight { Ref = 0.6, High = Hue(1, 0.80, 0.56), Low = Hue(0.72, 0.84, 1), Sky = Hue(1, 0.80, 0.58) } },      // its fine dust turns low sunlight blue
            { "Titan", new AirLight { Ref = 100, High = Hue(1, 0.72, 0.36), Low = Hue(0.8, 0.42, 0.16), Sky = Hue(1, 0.72, 0.38), Dim = 0.6 } },
            { "Jupiter", new AirLight { Ref = 100, High = Hue(1, 0.94, 0.82), Low = Hue(1, 0.70, 0.36), Sky = Hue(1, 0.94, 0.82) } },
            { "Saturn", new AirLight { Ref = 100, High = Hue(1, 0.93, 0.76), Low = Hue(1, 0.68, 0.34), Sky = Hue(1, 0.93, 0.76) } },
            { "Uranus", new AirLight { Ref = 100, High = Hue(0.78, 0.97, 1), Low = Hue(0.50, 0.85, 1), Sky = Hue(0.75, 0.96, 1) } },     // methane soaks up red
            { "Neptune", new AirLight { Ref = 100, High = Hue(0.70, 0.90, 1), Low = Hue(0.42, 0.72, 1), Sky = Hue(0.65, 0.88, 1) } },
        };

        /// <summary>How well each body reflects sunlight, and its colour. Others count as grey rock.</summary>
        internal static readonly Dictionary<string, double[]> Shines = new Dictionary<string, double[]>
        {
            { "Mercury", new[] { 0.10, 1, 0.96, 0.90 } }, { "Venus", new[] { 0.76, 1, 0.93, 0.76 } }, { "Earth", new[] { 0.31, 0.75, 0.87, 1 } },
            { "Luna", new[] { 0.12, 1, 0.97, 0.92 } }, { "Mars", new[] { 0.20, 1, 0.72, 0.50 } }, { "Ceres", new[] { 0.09, 1, 0.97, 0.94 } },
            { "Vesta", new[] { 0.35, 1, 0.97, 0.92 } }, { "Jupiter", new[] { 0.50, 1, 0.90, 0.75 } }, { "Saturn", new[] { 0.45, 1, 0.92, 0.72 } },
            { "Io", new[] { 0.63, 1, 0.93, 0.62 } }, { "Callisto", new[] { 0.20, 1, 0.94, 0.85 } }, { "Enceladus", new[] { 0.80, 0.97, 0.99, 1 } },
            { "Uranus", new[] { 0.45, 0.75, 0.95, 1 } }, { "Neptune", new[] { 0.42, 0.60, 0.80, 1 } }, { "Ganymede", new[] { 0.43, 1, 0.96, 0.90 } },
            { "Europa", new[] { 0.65, 1, 0.98, 0.95 } }, { "Titan", new[] { 0.22, 1, 0.75, 0.40 } },
            { "Triton", new[] { 0.72, 1, 0.95, 0.90 } }, { "Pluto", new[] { 0.55, 1, 0.88, 0.72 } }, { "Rhea", new[] { 0.60, 1, 1, 1 } }, { "Iapetus", new[] { 0.25, 1, 0.94, 0.82 } },
            { "Dione", new[] { 0.65, 1, 1, 1 } }, { "Tethys", new[] { 0.75, 1, 1, 1 } }, { "Mimas", new[] { 0.55, 1, 1, 1 } }, { "Eris", new[] { 0.80, 1, 1, 1 } },
            { "Haumea", new[] { 0.60, 0.95, 0.97, 1 } }, { "Makemake", new[] { 0.70, 1, 0.86, 0.72 } }, { "Sedna", new[] { 0.32, 1, 0.68, 0.52 } },
        };
        internal static readonly double[] Rock = { 0.12, 1, 0.97, 0.93 };

        /// <summary>The light at one place.</summary>
        internal sealed class Light
        {
            internal readonly double[] Sun = { 1, 1, 1 }, Fill = { 1, 1, 1 };     // hues, all of the same brightness
            internal double SunStrength = 1, FillStrength;                        // 1 = full
            internal double Thick;                                                // 0 space, 1 well inside the air
        }

        private const double Graze = 30;            // how many times more air a level ray crosses than one from overhead

        /// <param name="sine">the sun's height over the level, as a sine</param>
        /// <param name="pressure">kPa at a height in km</param>
        internal static Light At(AirLight air, double radiusKm, double altKm, double sine, Func<double, double> pressure)
        {
            Light l = new Light();
            double solid = 1.0, column = 0.0, crossed = Mass(sine), here = 0.0, scale = air == null ? 1.0 : air.Ref;
            if (air != null) here = pressure(altKm) / scale;
            double p = Math.Min(3.0, here);
            if (sine >= 0) column = crossed * p;
            else
            {
                // The ray came in over the horizon: how low did it pass?
                double lowest = (radiusKm + altKm) * Math.Sqrt(Math.Max(0.0, 1.0 - sine * sine)) - radiusKm;
                solid = altKm <= 0 ? PlanetScene.Smooth(-0.03, 0.0, sine) : PlanetScene.Smooth(-0.004 * radiusKm, 0.0, lowest);
                crossed = 2 * Graze;
                if (air != null) column = Math.Max(Graze * p, 2 * Graze * Math.Min(30.0, pressure(lowest) / scale) - Mass(-sine) * p);
            }
            l.SunStrength = solid * Math.Exp(-0.2 * Math.Max(0.0, column - Math.Min(1.5, p)));
            if (air == null) return l;
            l.Thick = 1.0 - Math.Exp(-4.0 * here * here);
            double dim = 1.0 - (1.0 - air.Dim) * l.Thick;
            l.SunStrength *= dim;
            double tint = 1.0 - Math.Exp(-1.5 * column), low = 1.0 - Math.Exp(-(crossed - 1.0) / 6.0);
            l.FillStrength = dim * PlanetScene.Smooth(-0.15, 0.12, sine);
            for (int c = 0; c < 3; c++)
            {
                l.Sun[c] = 1.0 + (air.High[c] + (air.Low[c] - air.High[c]) * low - 1.0) * tint;
                l.Fill[c] = air.Sky[c] + (air.Low[c] - air.Sky[c]) * 0.6 * low;
            }
            return l;
        }

        /// <summary>How many times more air sunlight crosses at this height of the sun than from overhead.</summary>
        private static double Mass(double sine) { return sine <= 0 ? Graze : 1.0 / (sine + Math.Exp(-11.0 * sine) / Graze); }

        /// <summary>Light thrown back by a body, as a share of sunlight: how much of the sky it fills, how much of its lit side is seen, how pale it is.</summary>
        /// <param name="distance">from its centre, in radii</param>
        /// <param name="cosPhase">cosine of the angle at the body between the sun and the ship</param>
        internal static double Shine(double reflects, double distance, double cosPhase)
        {
            double a = Math.Acos(Math.Max(-1.0, Math.Min(1.0, cosPhase))), d = Math.Max(1.0, distance);
            return 0.8 * reflects / (d * d) * (Math.Sin(a) + (Math.PI - a) * Math.Cos(a)) / Math.PI;
        }

        /// <summary>Bare sunlight between white (0) and the game's yellow (1), at the same brightness; past 1, yellower.</summary>
        internal static double[] Bare(double warmth) { return Hue(1, 1 - 0.03 * warmth * (1 - warmth), Math.Max(0.05, 1 - 0.37 * warmth)); }

        /// <summary>A colour scaled to the brightness of white.</summary>
        internal static double[] Hue(double r, double g, double b)
        {
            double l = Bright(r, g, b);
            return new[] { r / l, g / l, b / l };
        }

        internal static double Bright(double r, double g, double b) { return 0.2126 * r + 0.7152 * g + 0.0722 * b; }
    }
}
