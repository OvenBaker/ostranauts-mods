using System;

namespace Torchship
{
    /// <summary>
    /// The sums behind an entry point's diamond on the nav map. The diamond is drawn by the game's own line drawer at the
    /// point's place in the solar frame, as a station is, so it moves and turns with the map; only its size is fixed on
    /// screen. A diamond that cannot be placed this frame is not drawn at all: a line left standing keeps the place it was
    /// last drawn at and stays there on the screen whatever the map does.
    /// </summary>
    public static class MapMark
    {
        /// <summary>The diamond's half-width on the map, in canvas units, at every zoom.</summary>
        public const double Pixels = 5.0;

        /// <summary>
        /// The scale to hand the game's line drawer for a shape of unit size to come out <paramref name="pixels"/> across on
        /// screen, from where the map puts the Sun's centre (ox, oy) and a point 1 AU from it along x (ux, uy). False, with
        /// a scale of 0, when the map's transform gives nothing usable (no length, or not a number).
        /// </summary>
        public static bool Scale(double ox, double oy, double ux, double uy, double pixels, out float scale)
        {
            scale = 0f;
            double dx = ux - ox, dy = uy - oy;
            double perAU = Math.Sqrt(dx * dx + dy * dy);
            if (!Finite(perAU) || !(perAU > 0.0) || !Finite(pixels) || !(pixels > 0.0)) return false;
            double s = pixels / perAU;
            if (!Finite(s) || !(s > 0.0) || s > float.MaxValue) return false;
            scale = (float)s;
            return scale > 0f;
        }

        /// <summary>A position fit to draw at or pick: both coordinates real numbers.</summary>
        public static bool Finite(double x, double y) { return Finite(x) && Finite(y); }

        public static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }
    }
}
