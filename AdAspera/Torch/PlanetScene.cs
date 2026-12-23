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
        /// <summary>A world with pictures of its own.</summary>
        internal sealed class Body
        {
            internal string Name;
            internal double RadiusKm;
            internal string Parent;                         // a moon's planet, which is drawn behind it (or Sol, for a world the game has no backdrop for):
            internal double Reach = 100;                    // in its scene the moon is drawn from this many radii, as a dot at first
            internal float[] Tint = White;                  // for a world that borrows another's paintings
            internal float[] LowTint;                       // the same for its low-orbit picture, where that is borrowed from someone else
            internal string Shape;                          // a lumpy moon: the mask that cuts its globe out
            internal double HazeTop, HazeLow;               // km up, in the game's air: where the haze begins, and where only cloud is left
            internal double RealHazeTop, RealHazeLow;       // the same with RealHeights
            internal double AirKm;                          // how high the haze that catches the light round the edge reaches; 0 = no air: no glow, and a sharp end to the day
            internal bool Ground;                           // coming down, the low-orbit picture gives way to the ground itself, not to haze and cloud
            internal double LowR, LowCy;                    // the low-orbit picture: the planet's radius, and its centre from the top, in picture sides
            internal string Globe, Low, Sky;                // our pictures, and the game's cloud backdrop
            internal string[] Clouds;                       // the game's cloud layers over it, far to near
            internal bool Mirror;                           // the backdrop does not repeat: its far side is its mirror image
            internal string[] Rocks = new string[0];        // rocks adrift round it, and how many km up they begin
            internal double RocksFrom;
            internal string Ring;                           // Saturn's rings: colour and thickness from the inner edge to the outer
            internal double RingIn, RingOut, RingTilt, RingRoll;    // the edges in radii; how open they are seen, as a sine; degrees the far side is turned
            internal float[] Haze = White, Glow = White, Dusk = White;      // the haze by day; the lit edge; the same where the sun is low
            internal float[] SkyTint = White;               // what the game's cloud pictures are multiplied by
        }

        private static readonly float[] White = { 1f, 1f, 1f };      // before Bodies, which uses it

        internal static readonly Body[] Bodies =
        {
            new Body
            {
                Name = "Venus", RadiusKm = 6052, HazeTop = 175, HazeLow = 90, RealHazeTop = 100, RealHazeLow = 62, AirKm = 90,
                LowR = 1.0103, LowCy = -0.4076, Globe = "ViewVenusGlobe.jpg", Low = "ViewVenusLow.jpg", Sky = "VenusAtmosphere_Transparent01.png",
                Clouds = new[] { "PlxVenusCloud03.png", "PlxVenusCloud01.png", "PlxVenusCloud02.png", "PlxVenusCloud03.png" },
                Haze = new[] { 0.68f, 0.64f, 0.54f }, Glow = new[] { 1f, 0.93f, 0.76f }, Dusk = new[] { 1f, 0.62f, 0.32f }
            },
            new Body
            {
                Name = "Mercury", RadiusKm = 2440, LowR = 0.9452, LowCy = -0.3376, Globe = "ViewMercuryGlobe.jpg", Low = "ViewMercuryLow.jpg",
                Ground = true, HazeTop = 60, HazeLow = 15, RealHazeTop = 60, RealHazeLow = 15, Sky = "Plx_Rock_lit.png", SkyTint = new[] { 0.85f, 0.82f, 0.78f }, Clouds = new string[0]
            },
            new Body
            {
                Name = "Earth", RadiusKm = 6371, LowR = 0.9688, LowCy = -0.3564, Globe = "ViewEarthGlobe.jpg", Low = "ViewEarthLow.jpg",
                HazeTop = 90, HazeLow = 25, RealHazeTop = 60, RealHazeLow = 12, AirKm = 70, Sky = "PlxAtmosphereEarth_Transparent01.png",
                Clouds = new[] { "PlxEarthCloud03.png", "PlxEarthCloud02.png", "PlxEarthCloud03.png", "PlxEarthCloud02.png" },
                Haze = new[] { 0.58f, 0.72f, 0.88f }, Glow = new[] { 0.50f, 0.74f, 1f }, Dusk = new[] { 1f, 0.60f, 0.36f }
            },
            new Body
            {
                Name = "Luna", RadiusKm = 1737, Parent = "Earth", LowR = 1.0099, LowCy = -0.4046, Globe = "ViewLunaGlobe.jpg", Low = "ViewLunaLow.jpg",
                Ground = true, HazeTop = 60, HazeLow = 15, RealHazeTop = 60, RealHazeLow = 15, Sky = "Plx_Rock_lit.png", Clouds = new string[0]
            },
            new Body
            {
                Name = "Mars", RadiusKm = 3390, LowR = 0.8568, LowCy = -0.2459, Globe = "ViewMarsGlobe.jpg", Low = "ViewMarsLow.jpg",
                Ground = true, HazeTop = 90, HazeLow = 20, RealHazeTop = 90, RealHazeLow = 20, AirKm = 45, Sky = "Plx_Mars_lit.png", SkyTint = new[] { 0.95f, 0.72f, 0.66f }, Clouds = new string[0],
                Glow = new[] { 1f, 0.84f, 0.70f }, Dusk = new[] { 0.72f, 0.82f, 1f }
            },
            new Body
            {
                Name = "Jupiter", RadiusKm = 69812, LowR = 1.0153, LowCy = -0.4108, Globe = "ViewJupiterGlobe.jpg", Low = "ViewJupiterLow.jpg",
                HazeTop = 320, HazeLow = 170, RealHazeTop = 320, RealHazeLow = 170, AirKm = 250, Sky = "Plx_Jupiter_lit.png", Mirror = true,
                Clouds = new[] { "PlxCloud03.png", "PlxCloud02.png", "PlxCloud01.png" },
                Haze = new[] { 0.76f, 0.70f, 0.62f }, Glow = new[] { 1f, 0.92f, 0.80f }, Dusk = new[] { 1f, 0.68f, 0.44f }
            },
            new Body
            {
                Name = "Europa", RadiusKm = 1560.8, Parent = "Jupiter", LowR = 0.9362, LowCy = -0.3214, Globe = "ViewEuropaGlobe.jpg", Low = "ViewEuropaLow.jpg",
                Ground = true, HazeTop = 60, HazeLow = 15, RealHazeTop = 60, RealHazeLow = 15, Sky = "PlxMoon_Europa02_lit.png", Clouds = new string[0]
            },
            new Body
            {
                Name = "Ganymede", RadiusKm = 2634.1, Parent = "Jupiter", LowR = 0.9083, LowCy = -0.2943, Globe = "ViewGanymedeGlobe.jpg", Low = "ViewGanymedeLow.jpg",
                Ground = true, HazeTop = 60, HazeLow = 15, RealHazeTop = 60, RealHazeLow = 15, Sky = "Plx_Rock_lit.png", SkyTint = new[] { 1f, 0.88f, 0.74f }, Clouds = new string[0]
            },
            new Body
            {
                Name = "Saturn", RadiusKm = 58133, LowR = 0.9888, LowCy = -0.3851, Globe = "ViewSaturnGlobe.jpg", Low = "ViewSaturnLow.jpg",
                HazeTop = 320, HazeLow = 210, RealHazeTop = 320, RealHazeLow = 210, AirKm = 250, Sky = "Plx_Saturn_lit.png", Mirror = true,
                Clouds = new[] { "PlxCloud02.png", "PlxCloud01.png" },
                Haze = new[] { 0.80f, 0.71f, 0.55f }, Glow = new[] { 1f, 0.91f, 0.72f }, Dusk = new[] { 1f, 0.68f, 0.42f },
                Ring = "ViewSaturnRings.png", RingIn = 1.29, RingOut = 2.27, RingTilt = 0.24, RingRoll = 11
            },
            new Body
            {
                Name = "Titan", RadiusKm = 2575, Parent = "Saturn", LowR = 1.0320, LowCy = -0.4260, Globe = "ViewTitanGlobe.jpg", Low = "ViewTitanLow.jpg",
                HazeTop = 220, HazeLow = 80, RealHazeTop = 220, RealHazeLow = 80, AirKm = 130, Sky = "PlxAtmosphereSaturn_Transparent01.png", SkyTint = new[] { 1f, 0.70f, 0.32f },
                Clouds = new[] { "PlxCloud02.png", "PlxCloud01.png" },
                Haze = new[] { 0.72f, 0.50f, 0.22f }, Glow = new[] { 1f, 0.76f, 0.40f }, Dusk = new[] { 1f, 0.60f, 0.30f }
            },
            new Body
            {
                Name = "Uranus", RadiusKm = 25263, LowR = 1.0153, LowCy = -0.4076, Globe = "ViewUranusGlobe.jpg", Low = "ViewUranusLow.jpg",
                HazeTop = 320, HazeLow = 210, RealHazeTop = 320, RealHazeLow = 210, AirKm = 250, Sky = "Plx_Uranus_lit.png", Mirror = true,
                Clouds = new[] { "PlxNeptuneCloud02.png", "PlxNeptuneCloud01.png" },
                Haze = new[] { 0.58f, 0.74f, 0.76f }, Glow = new[] { 0.78f, 0.96f, 1f }, Dusk = new[] { 0.66f, 0.86f, 1f }
            },
            new Body
            {
                Name = "Neptune", RadiusKm = 24522, LowR = 0.8844, LowCy = -0.2792, Globe = "ViewNeptuneGlobe.jpg", Low = "ViewNeptuneLow.jpg",
                HazeTop = 320, HazeLow = 210, RealHazeTop = 320, RealHazeLow = 210, AirKm = 250, Sky = "Plx_Neptune_lit.png", Mirror = true,
                Clouds = new[] { "PlxNeptuneCloud03.png", "PlxNeptuneCloud02.png", "PlxNeptuneCloud01.png" },
                Haze = new[] { 0.30f, 0.44f, 0.68f }, Glow = new[] { 0.60f, 0.80f, 1f }, Dusk = new[] { 0.50f, 0.68f, 1f }
            },
            new Body
            {
                Name = "Ceres", RadiusKm = 476, LowR = 1.0045, LowCy = -0.4239, Globe = "ViewCeresGlobe.jpg", Low = "ViewCeresLow.jpg",
                Ground = true, HazeTop = 20, HazeLow = 5, RealHazeTop = 20, RealHazeLow = 5, Sky = "Plx_Rock_lit.png", SkyTint = new[] { 0.85f, 0.85f, 0.85f }, Clouds = new string[0],
                Rocks = new[] { "PlxRoidsBlack01.png" }, RocksFrom = 824
            },
            // No backdrop in the game. Radii are the game's: its Triton is 14 km, where the real one is 1,353.
            Bare("Io", 1821.6, "Jupiter", "Io", 1f, 0.90f, 0.55f), Bare("Callisto", 2410.3, "Jupiter", "Callisto", 0.70f, 0.62f, 0.54f),
            Bare("Rhea", 763.8, "Saturn", "Rhea", 1f, 1f, 1f), Bare("Iapetus", 734.5, "Saturn", "Iapetus", 1f, 0.95f, 0.85f), Bare("Dione", 561.4, "Saturn", "Dione", 1f, 1f, 1f),
            Bare("Tethys", 531.1, "Saturn", "Tethys", 1f, 1f, 1f), Bare("Enceladus", 252.1, "Saturn", "Enceladus", 1f, 1f, 1f), Bare("Mimas", 198.2, "Saturn", "Mimas", 1f, 1f, 1f),
            Bare("Triton", 14, "Neptune", "Triton", 1f, 0.95f, 0.90f), Bare("Vesta", 262, "Sol", "Vesta", 0.95f, 0.92f, 0.88f), Bare("Pluto", 1184, "Sol", "Pluto", 1f, 0.90f, 0.76f),
            // Never seen close up: colours as measured from afar, on borrowed paintings.
            Bare("Pallas", 256, "Sol", "Ceres", 0.85f, 0.87f, 0.90f), Bare("Hygeia", 222, "Sol", "Ceres", 0.75f, 0.73f, 0.72f),
            Bare("Eris", 1164, "Sol", "Tethys", 1f, 1f, 1f), Bare("Haumea", 620, "Sol", "Tethys", 0.94f, 0.96f, 1f), Bare("Makemake", 716, "Sol", "Rhea", 1f, 0.84f, 0.70f),
            Bare("Sedna", 996, "Sol", "Rhea", 0.92f, 0.58f, 0.44f), Bare("2007OR10", 1280, "Sol", "Rhea", 0.80f, 0.55f, 0.45f), Bare("Quaoar", 1111, "Sol", "Mimas", 1f, 0.84f, 0.74f),
            Bare("Orcus", 917, "Sol", "Mimas", 0.95f, 0.98f, 1f), Bare("Bowie", 3637, "Sol", "Rhea", 0.70f, 0.78f, 0.92f),
            // Too small to have pulled themselves round.
            Lump("Phobos", 11.267, "Mars", "Phobos", null, "Phobos", 0.86f, 0.76f, 0.68f), Lump("Deimos", 6.2, "Mars", "Deimos", null, "Deimos", 0.92f, 0.84f, 0.74f),
            Lump("Amalthea", 83.5, "Jupiter", "Amalthea", null, "Moonlet", 0.95f, 0.62f, 0.54f), Lump("Thebe", 49.3, "Jupiter", "Amalthea", new[] { 0.80f, 0.84f, 0.82f }, "Moonlet", 0.82f, 0.62f, 0.56f),
            Lump("Metis", 21.5, "Jupiter", "Amalthea", new[] { 0.90f, 0.98f, 0.96f }, "Moonlet", 0.86f, 0.68f, 0.62f),
            Lump("Himalia", 75, "Jupiter", "Moonlet", new[] { 0.92f, 0.90f, 0.88f }, "Moonlet", 0.92f, 0.90f, 0.88f), Lump("Elara", 43, "Jupiter", "Moonlet", new[] { 0.86f, 0.84f, 0.82f }, "Moonlet", 0.86f, 0.84f, 0.82f),
            Lump("Pasiphae", 20, "Jupiter", "Moonlet", new[] { 0.88f, 0.86f, 0.86f }, "Moonlet", 0.88f, 0.86f, 0.86f), Lump("Carme", 23, "Jupiter", "Moonlet", new[] { 0.95f, 0.78f, 0.68f }, "Moonlet", 0.95f, 0.78f, 0.68f),
            Lump("Sinope", 19, "Jupiter", "Moonlet", new[] { 0.95f, 0.74f, 0.64f }, "Moonlet", 0.95f, 0.74f, 0.64f), Lump("Lysithea", 18, "Jupiter", "Moonlet", new[] { 0.90f, 0.88f, 0.86f }, "Moonlet", 0.90f, 0.88f, 0.86f),
            Lump("Ananke", 14, "Jupiter", "Moonlet", new[] { 0.94f, 0.84f, 0.76f }, "Moonlet", 0.94f, 0.84f, 0.76f),
            Lump("588 Achilles", 65, "Sol", "Moonlet", new[] { 0.88f, 0.76f, 0.68f }, "Moonlet", 0.88f, 0.76f, 0.68f), Lump("617 Patroclus", 70, "Sol", "Moonlet", new[] { 0.84f, 0.78f, 0.74f }, "Moonlet", 0.84f, 0.78f, 0.74f),
            Lump("Ultima Thule", 16, "Sol", "Arrokoth", null, "Deimos", 0.80f, 0.50f, 0.36f),
        };

        // The low-orbit paintings of worlds without a backdrop: radius, and centre from the top (art/cut.py).
        private static double[] Shape(string picture)
        {
            switch (picture)
            {
                case "Io": return new[] { 1.0153, -0.4100 };
                case "Callisto": return new[] { 0.9430, -0.3393 };
                case "Rhea": return new[] { 0.9104, -0.3099 };
                case "Iapetus": return new[] { 0.9966, -0.4112 };
                case "Dione": return new[] { 0.8380, -0.2343 };
                case "Tethys": return new[] { 0.8430, -0.2345 };
                case "Enceladus": return new[] { 0.9713, -0.3804 };
                case "Mimas": return new[] { 0.9362, -0.3294 };
                case "Triton": return new[] { 0.8282, -0.1966 };
                case "Vesta": return new[] { 1.0045, -0.3992 };
                case "Pluto": return new[] { 0.8922, -0.2806 };
                case "Phobos": return new[] { 0.9042, -0.3061 };
                case "Deimos": return new[] { 0.9063, -0.3002 };
                case "Moonlet": return new[] { 1.0180, -0.4120 };
                case "Ceres": return new[] { 1.0045, -0.4239 };
                default: throw new ArgumentException(picture);
            }
        }

        /// <summary>A world of rock or ice, without air, that the game has no backdrop for. The colour is its ground's, close up; on borrowed paintings, theirs too.</summary>
        private static Body Bare(string name, double radius, string parent, string picture, float r, float g, float b)
        {
            return Bare(name, radius, parent, picture, picture, r, g, b);
        }

        /// <summary>One that is no ball: its globe is cut out by a mask. Its close-up view may be another's, in its own colour.</summary>
        private static Body Lump(string name, double radius, string parent, string picture, float[] tint, string low, float r, float g, float b)
        {
            Body l = Bare(name, radius, parent, picture, low, r, g, b);
            l.Shape = "View" + picture + "Shape.png";
            l.Tint = tint ?? White;
            l.LowTint = low == picture ? l.Tint : new[] { r, g, b };
            return l;
        }

        private static Body Bare(string name, double radius, string parent, string picture, string ground, float r, float g, float b)
        {
            double[] shape = Shape(ground);
            double top = Math.Min(60.0, 0.035 * radius);
            float[] colour = { r, g, b };
            return new Body
            {
                Name = name, RadiusKm = radius, Parent = parent, LowR = shape[0], LowCy = shape[1],
                Globe = "View" + picture + "Globe.jpg", Low = "View" + ground + "Low.jpg", Tint = picture == name ? White : colour,
                Ground = true, HazeTop = top, HazeLow = 0.25 * top, RealHazeTop = top, RealHazeLow = 0.25 * top, Sky = "Plx_Rock_lit.png", SkyTint = colour, Clouds = new string[0]
            };
        }

        /// <summary>The planet to draw behind a moon, or null.</summary>
        internal static Body Behind(Body b) { return b.Parent == null || b.Parent == "Sol" ? null : For(b.Parent); }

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
            double alt = Math.Max(altKm, Math.Min(1.0, 0.002 * b.RadiusKm)), top = realHeights ? b.RealHazeTop : b.HazeTop, low = realHeights ? b.RealHazeLow : b.HazeLow;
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
            s.Veil = b.Ground ? h : Math.Min(1.0, 1.6 * h);
            s.Cloud = b.Ground ? h : Smooth(0.35, 1.0, h);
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

        /// <summary>
        /// A lumpy moon's outline, spoke by spoke, as a share of half its picture: how far out its mask still has something, and a
        /// little over, since the mask itself makes the edge. solid: 0 to 1 at a point of the picture, from its middle, y down.
        /// </summary>
        internal static double[] Outline(Func<double, double, double> solid)
        {
            double[] far = new double[Spokes], o = new double[Spokes];
            for (int j = 0; j < Spokes; j++)
            {
                double a = 2 * Math.PI * j / Spokes, r = 1.0;
                while (r > 0.05 && !(solid(r * Math.Cos(a), r * Math.Sin(a)) > 0.1)) r -= 0.004;
                far[j] = r;
            }
            for (int j = 0; j < Spokes; j++) o[j] = Math.Min(1.0, 0.012 + Math.Max(far[j], Math.Max(far[(j + 1) % Spokes], far[(j + Spokes - 1) % Spokes])));
            return o;
        }

        /// <summary>What an outline is enlarged by, so that the lump covers as much sky as the ball the game has.</summary>
        internal static double Swell(double[] outline)
        {
            double sum = 0;
            foreach (double o in outline) sum += o * o;
            return 1.0 / Math.Sqrt(sum / outline.Length);
        }

        /// <summary>How far a lump has turned into ground: from afar it has its own outline; close in, where its edge is the horizon, that evens out.</summary>
        internal double Even { get { return Smooth(Math.Log(0.2), Math.Log(0.95), Math.Log(R)); } }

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
            double past = b.AirKm > 0 ? 0.16 : 0.02;                     // how far past the day's end light reaches: air carries it, bare ground does not
            double day = sun > -past ? Math.Pow(Math.Min(1.0, sun + past), b.AirKm > 0 ? 0.7 : 0.85) : 0.0;
            double low = Smooth(0.45, 0.0, sun);                         // sunlight that has come a long way through haze is warmer
            for (int c = 0; c < 3; c++) shade[c] = (float)(Night[c] + (1.0 - Night[c]) * day * (1.0 - 0.45 * low * (1.0 - b.Dusk[c])));
            if (rho >= 1.0) g = Math.Exp(-(rho - 1.0) / rim) * (Airglow + (1.0 - Airglow) * lit * (0.55 + 0.45 * behind));
            else g = Math.Exp(-(1.0 - rho) / (2.5 * rim)) * (Airglow + (1.0 - Airglow) * lit * (0.25 + 0.75 * behind));
            if (rho > 1.0 + 5.4 * rim || !(b.AirKm > 0)) g = 0.0;
            double dusk = Smooth(0.3, -0.15, edgeSun);
            for (int c = 0; c < 3; c++) glow[c] = (float)(b.Glow[c] + (b.Dusk[c] - b.Glow[c]) * dusk);
            glow[3] = (float)Math.Min(0.95, g);
        }

        internal const int RingSpokes = 720, RingSteps = 14;

        /// <summary>A point of the rings, rho radii out and t round from the right-hand end: where it is drawn, and how lit. From t = 0 to pi it is in front of the planet.</summary>
        internal void RingAt(Body b, double rho, double t, out double x, out double y, out double light)
        {
            double roll = b.RingRoll * Math.PI / 180, cr = Math.Cos(roll), sr = Math.Sin(roll), k = b.RingTilt, deep = Math.Sqrt(1 - k * k);
            double c = rho * Math.Cos(t), s = rho * Math.Sin(t), z = s * deep;                // z towards the ship
            x = c * cr - s * k * sr; y = c * sr + s * k * cr;
            double sinA = Math.Sqrt(1 - CosPhase * CosPhase), ux = sinA * SunX, uy = sinA * SunY;
            double faces = deep * (sr * ux - cr * uy) + k * CosPhase;                         // does the sun shine on the face the ship sees?
            double along = x * ux + y * uy + z * CosPhase, beside = Math.Sqrt(Math.Max(0.0, rho * rho - along * along));
            double open = along < 0 ? Smooth(0.975, 1.025, beside) : 1.0;                     // the planet's shadow falls across them
            light = Night[1] + (1.0 - Night[1]) * open * (0.65 + 0.35 * Smooth(-0.12, 0.12, faces));      // some comes through from the far face
        }

        private const double Airglow = 0.2;                                  // the upper air shines faintly by itself all night: the edge never quite goes out
        private static readonly double[] Night = { 0.100, 0.103, 0.120 };    // starlight: enough to tell planet from space

        /// <summary>What haze and cloud are multiplied by for the time of day.</summary>
        internal void Sky(Body b, float[] tint)
        {
            double low = 0.6 * Smooth(0.5, 0.0, CosPhase);                // the low sun's colour, as on the ship
            for (int c = 0; c < 3; c++) tint[c] = b.SkyTint[c] * (float)(1.3 * Night[c] + (1.0 - 1.3 * Night[c]) * Day * (1.0 - low * (1.0 - b.Dusk[c])));
        }

        /// <summary>Whether the light must be worked out again. Growth and movement alone are followed by stretching the drawing.</summary>
        internal bool Stale(PlanetScene o)
        {
            return o == null || Math.Abs(CosPhase - o.CosPhase) > 0.004 || Math.Abs(SunX - o.SunX) + Math.Abs(SunY - o.SunY) > 0.004
                || Math.Abs(R / o.R - 1) > 0.02 || Math.Abs(D - o.D) > 0.02 * (D - 1) + 0.0002;
        }
    }
}
