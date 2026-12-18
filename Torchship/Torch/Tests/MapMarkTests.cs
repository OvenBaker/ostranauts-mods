// Fixtures for the entry points' diamonds on the nav map. Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using Torchship;

internal static partial class TorchTests
{
    /// <summary>The game's map transform, as GUIOrbitDraw.SolarToCanvas does it: offset, then scale and turn.</summary>
    private static void Canvas(double xx, double xy, double offX, double offY, double sx, double sy, out double cx, out double cy)
    {
        double a = sx + offX, b = sy + offY;
        cx = a * xx - b * xy;
        cy = a * xy + b * xx;
    }

    private static void EntryDiamonds()
    {
        Console.WriteLine("Pilot: entry point diamonds on the map");
        // Zoomed right out (the game's opening scale), near a planet, and in close at a station; each turned and panned.
        double[][] maps = { new[] { 0.5, 0.0, 1.0, 1.0 }, new[] { 3e6, 1.2e6, -0.72, 0.01 }, new[] { -4e10, 2.5e10, -0.723, 0.0004 } };
        foreach (double[] map in maps)
        {
            double ox, oy, ux, uy;
            Canvas(map[0], map[1], map[2], map[3], 0.0, 0.0, out ox, out oy);
            Canvas(map[0], map[1], map[2], map[3], 1.0, 0.0, out ux, out uy);
            float scale;
            bool ok = MapMark.Scale(ox, oy, ux, uy, MapMark.Pixels, out scale);
            // The game's line drawer sizes a shape by the map's 1 AU vector times the scale.
            double perAU = Math.Sqrt((ux - ox) * (ux - ox) + (uy - oy) * (uy - oy));
            True("at " + perAU.ToString("G3") + " canvas units per AU the transform is usable", ok);
            Near("  and the diamond is 5 across on screen", perAU * scale, 5.0, 1e-6);
        }
        float none;
        True("a map with no scale draws no diamond", !MapMark.Scale(10, 10, 10, 10, MapMark.Pixels, out none) && none == 0f);
        True("nor one whose transform is not a number", !MapMark.Scale(double.NaN, 0, 1, 0, MapMark.Pixels, out none) && none == 0f);
        True("nor one whose transform runs to infinity", !MapMark.Scale(0, 0, double.PositiveInfinity, 0, MapMark.Pixels, out none) && none == 0f);
        True("nor one so far out the size will not fit a float", !MapMark.Scale(0, 0, 1e-300, 0, MapMark.Pixels, out none) && none == 0f);
        True("an ordinary point is drawn", MapMark.Finite(-0.72, 0.0004));
        True("a point that is not a number is not", !MapMark.Finite(double.NaN, 0.0) && !MapMark.Finite(0.0, double.NaN));
        True("nor one at infinity", !MapMark.Finite(double.NegativeInfinity, 0.0) && !MapMark.Finite(0.0, double.PositiveInfinity));
    }
}
