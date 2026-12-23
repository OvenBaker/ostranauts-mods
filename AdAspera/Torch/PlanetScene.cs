using System;

namespace AdAspera
{
    /// <summary>
    /// What the backdrop shows of a planet from where the ship is: how large, how lit, how deep in haze. Pure arithmetic, and
    /// the light on each part of it. Lengths are in screen widths, from the middle of the screen, x right and y down,
    /// in the planet's own frame: the planet is always "up", and the whole is turned to where it really lies from the ship.
    /// </summary>
    internal sealed class PlanetScene
    {
        /// <summary>A planet with pictures of its own.</summary>
        internal sealed class Body
        {
            internal string Name;
            internal double RadiusKm;
            internal double HazeTop, HazeLow;               // km up, in the game's air: where the haze begins, and where only cloud is left
            internal double RealHazeTop, RealHazeLow;       // the same with RealHeights
            internal double AirKm;                          // how high the haze that catches the light round the edge reaches
            internal double LowR, LowCy;                    // the low-orbit picture: the planet's radius, and its centre from the top, in picture sides
            internal string Globe, Low, Sky;                // our pictures, and the game's cloud backdrop
            internal string[] Clouds;                       // the game's cloud layers over it, far to near
            internal float[] Haze, Glow, Dusk;              // the haze by day; the lit edge; the same where the sun is low
        }

        internal static readonly Body[] Bodies =
        {
            new Body
            {
                Name = "Venus", RadiusKm = 6052, HazeTop = 175, HazeLow = 90, RealHazeTop = 100, RealHazeLow = 62, AirKm = 90,
                LowR = 1.0103, LowCy = -0.4076, Globe = "ViewVenusGlobe.jpg", Low = "ViewVenusLow.jpg", Sky = "VenusAtmosphere_Transparent01.png",
                Clouds = new[] { "PlxVenusCloud03.png", "PlxVenusCloud01.png", "PlxVenusCloud02.png", "PlxVenusCloud03.png" },
                Haze = new[] { 0.68f, 0.64f, 0.54f }, Glow = new[] { 1f, 0.93f, 0.76f }, Dusk = new[] { 1f, 0.62f, 0.32f }
            },
        };

        internal static Body For(string name)
        {
            foreach (Body b in Bodies) if (b.Name == name) return b;
            return null;
        }

        internal double D;                   // distance from the centre, in radii
        internal double R, Cy;               // the disc's radius and its centre
        internal double LowBlend;            // 0 the globe, 1 the low-orbit picture
        internal double Veil, Cloud;         // how far haze, and then cloud, covers everything
        internal double SunX, SunY, CosPhase;   // the sun's bearing in the frame; the cosine of the angle at the planet between sun and ship
        internal double Day;                 // 0 night to 1 day where the ship is

        private const double Full = 1.75;    // the largest the disc is drawn

        /// <param name="aspect">screen width over height</param>
        internal static PlanetScene Lay(Body b, double altKm, double aspect, bool realHeights, double sunX, double sunY, double cosPhase)
        {
            PlanetScene s = new PlanetScene();
            double alt = Math.Max(altKm, 1.0), top = realHeights ? b.RealHazeTop : b.HazeTop, low = realHeights ? b.RealHazeLow : b.HazeLow;
            s.D = 1.0 + alt / b.RadiusKm;
            double high = 2.0 * b.RadiusKm, near = 0.075 * b.RadiusKm;       // from here the planet's edge slides down the screen, to here
            double centre = -(0.5 - 0.5 / aspect);                            // where the game puts its globe
            s.R = Size(b, alt);
            if (alt >= high) s.Cy = centre;
            else
            {
                double from = centre + Size(b, high), to = 0.22 / aspect, edge;
                if (alt > near) edge = from + (to - from) * Smooth(Math.Log(high), Math.Log(near), Math.Log(alt));
                else edge = to + (0.46 - to) * Smooth(near, 0.5 * (top + low), alt);      // and off it, at any heading, by the time haze hides it
                s.Cy = edge - s.R;
            }
            double wide = 1.02 * b.LowR * Math.Sqrt(1.0 + 1.0 / (aspect * aspect));      // only once the picture is wider than the screen from corner to corner
            s.LowBlend = Smooth(wide, wide + 0.2, s.R);
            double h = Smooth(top, low, alt);
            s.Veil = Math.Min(1.0, 1.6 * h);
            s.Cloud = Smooth(0.35, 1.0, h);
            double l = Math.Sqrt(sunX * sunX + sunY * sunY);
            s.SunX = l > 0 ? sunX / l : 1; s.SunY = l > 0 ? sunY / l : 0;
            s.CosPhase = Math.Max(-1.0, Math.Min(1.0, cosPhase));
            s.Day = Smooth(-0.22, 0.35, s.CosPhase);
            return s;
        }

        /// <summary>The disc's radius: as wide as the planet really looks through a 90 degree view, a little more close in.</summary>
        private static double Size(Body b, double alt)
        {
            double d = 1.0 + alt / b.RadiusKm;
            double r = 0.5 / Math.Sqrt(d * d - 1.0) * (1.0 + 0.1 * Smooth(0.5 * b.RadiusKm, 0.11 * b.RadiusKm, alt));
            return Math.Max(0.004, Math.Min(Full, r));
        }

        internal static double Smooth(double a, double b, double x)
        {
            double t = (x - a) / (b - a);
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            return t * t * (3 - 2 * t);
        }

        internal const int Spokes = 192;

        /// <summary>How far out the points of the drawing lie, in radii: evenly over the disc, closer together at its edge, and on through the glow outside.</summary>
        internal double[] Rings(Body b, double pixel)
        {
            double rim = Rim(b, pixel), soft = 0.75 * pixel / R;
            System.Collections.Generic.List<double> r = new System.Collections.Generic.List<double>();
            for (int i = 0; i < 40; i++) if (i / 40.0 < 1.0 - 8.0 * rim) r.Add(i / 40.0);
            foreach (double k in new[] { 7.5, 5.5, 4.0, 3.0, 2.2, 1.5, 1.0, 0.6, 0.3 }) if (1.0 - k * rim > 0.02 && k * rim > soft * 1.2) r.Add(1.0 - k * rim);
            r.Add(1.0 - soft); r.Add(1.0 + soft);
            foreach (double k in new[] { 0.3, 0.6, 1.0, 1.5, 2.2, 3.0, 4.0, 5.5 }) if (k * rim > soft * 1.2) r.Add(1.0 + k * rim);
            return r.ToArray();
        }

        /// <summary>How fast the glow fades outside the edge, in radii: as deep as the haze really is, and never too thin to see.</summary>
        private double Rim(Body b, double pixel) { return Math.Min(0.1, Math.Max(1.6 * pixel / R, 0.4 * b.AirKm / b.RadiusKm)); }

        /// <summary>
        /// The light at a point: rho radii from the disc's centre, in the direction (dx, dy). shade is what the evenly lit
        /// picture is multiplied by; glow is laid over it, red green blue and alpha: the haze that catches the sun round the
        /// planet's edge. That haze stays lit some way past the day's end, so a planet with the sun behind it wears a ring.
        /// </summary>
        internal void Light(Body b, double pixel, double rho, double dx, double dy, float[] shade, float[] glow)
        {
            double sinA = Math.Sqrt(1 - CosPhase * CosPhase), towards = dx * SunX + dy * SunY, rim = Rim(b, pixel);
            double cosL = 1.0 / D, sinL = Math.Sqrt(1 - cosL * cosL);
            double behind = Smooth(0.2, -0.9, CosPhase);                 // haze throws light forward: brightest with the sun behind the planet
            double edgeSun = cosL * CosPhase + sinL * sinA * towards;    // how high the sun stands at the edge there, as a sine
            double lit = Smooth(-0.5, 0.2, edgeSun), g;
            double inside = Math.Min(1.0, rho), angle = Math.Asin(inside) - Math.Asin(inside / D);
            double sun = Math.Cos(angle) * CosPhase + Math.Sin(angle) * sinA * towards;
            double day = sun > -0.16 ? Math.Pow(Math.Min(1.0, (sun + 0.16) / 1.0), 0.7) : 0.0;
            double low = Smooth(0.45, 0.0, sun);                         // sunlight that has come a long way through haze is warmer
            for (int c = 0; c < 3; c++) shade[c] = (float)(Night[c] + (1.0 - Night[c]) * day * (1.0 - 0.45 * low * (1.0 - b.Dusk[c])));
            if (rho >= 1.0) g = Math.Exp(-(rho - 1.0) / rim) * (Airglow + (1.0 - Airglow) * lit * (0.55 + 0.45 * behind));
            else g = Math.Exp(-(1.0 - rho) / (2.5 * rim)) * (Airglow + (1.0 - Airglow) * lit * (0.25 + 0.75 * behind));
            if (rho > 1.0 + 5.4 * rim) g = 0.0;
            double dusk = Smooth(0.3, -0.15, edgeSun);
            for (int c = 0; c < 3; c++) glow[c] = (float)(b.Glow[c] + (b.Dusk[c] - b.Glow[c]) * dusk);
            glow[3] = (float)Math.Min(0.95, g);
        }

        private const double Airglow = 0.2;                                  // the upper air shines faintly by itself all night: the edge never quite goes out
        private static readonly double[] Night = { 0.100, 0.103, 0.120 };    // starlight: enough to tell planet from space

        /// <summary>What haze and cloud are multiplied by for the time of day.</summary>
        internal void Sky(Body b, float[] tint)
        {
            double low = 0.6 * Smooth(0.5, 0.0, CosPhase);                // the low sun's colour, as on the ship
            for (int c = 0; c < 3; c++) tint[c] = (float)(1.3 * Night[c] + (1.0 - 1.3 * Night[c]) * Day * (1.0 - low * (1.0 - b.Dusk[c])));
        }

        /// <summary>Whether the light must be worked out again. Growth and movement alone are followed by stretching the drawing.</summary>
        internal bool Stale(PlanetScene o)
        {
            return o == null || Math.Abs(CosPhase - o.CosPhase) > 0.004 || Math.Abs(SunX - o.SunX) + Math.Abs(SunY - o.SunY) > 0.004
                || Math.Abs(R / o.R - 1) > 0.02 || Math.Abs(D - o.D) > 0.02 * (D - 1) + 0.0002;
        }
    }
}
