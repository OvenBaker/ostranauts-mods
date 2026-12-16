using System;
using System.Collections.Generic;
using System.Globalization;

namespace Torchship
{
    /// <summary>
    /// The course limiter's engraved scale, in g. The marks are spaced evenly along the lever's travel; the values
    /// engraved against them need not be: equal travel between unequal steps is how 8 g fits on a lever whose working
    /// range is 2 to 5. The lever moves smoothly and stands anywhere: between two marks the limit runs straight from
    /// one mark's value to the next, so the scale is piecewise linear. Bottom of travel is the lowest mark, top the highest.
    /// </summary>
    public static class LimiterScale
    {
        public const string DefaultText = "1, 1.5, 2, 3, 4, 5, 6, 8";
        public const int MinCount = 2, MaxCount = 10;
        public const double MinG = 0.1, MaxG = 20.0;
        public const double NormalG = 3.0;       // where a lever with no setting of its own stands: the normal target

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static double[] Default { get { return new[] { 1.0, 1.5, 2.0, 3.0, 4.0, 5.0, 6.0, 8.0 }; } }

        /// <summary>
        /// Reads a list of positions such as "1, 1.5, 2, 3". Two to ten values, rising, each from 0.1 to 20 g. Anything
        /// else (a word, a value out of range, one not above the last, too few or too many) gives the standard list.
        /// </summary>
        public static double[] Parse(string text, out bool valid)
        {
            valid = false;
            if (string.IsNullOrEmpty(text)) return Default;
            string[] parts = text.Split(new[] { ',', ';' }, StringSplitOptions.None);
            if (parts.Length < MinCount || parts.Length > MaxCount) return Default;
            List<double> list = new List<double>();
            foreach (string part in parts)
            {
                double g;
                string p = part.Trim();
                if (p.EndsWith("g", StringComparison.OrdinalIgnoreCase)) p = p.Substring(0, p.Length - 1).Trim();
                if (p.Length == 0 || !double.TryParse(p, NumberStyles.Float, Inv, out g)) return Default;
                if (double.IsNaN(g) || double.IsInfinity(g) || g < MinG || g > MaxG) return Default;
                if (list.Count > 0 && !(g > list[list.Count - 1])) return Default;
                list.Add(g);
            }
            valid = true;
            return list.ToArray();
        }

        public static double[] Parse(string text) { bool valid; return Parse(text, out valid); }

        /// <summary>The g engraved at a position. A position off either end reads as the end.</summary>
        public static double G(double[] positions, int index)
        {
            if (positions == null || positions.Length == 0) return NormalG;
            if (index < 0) index = 0;
            if (index >= positions.Length) index = positions.Length - 1;
            return positions[index];
        }

        public static double Top(double[] positions) { return G(positions, int.MaxValue); }

        /// <summary>Where a position sits along the lever's travel, 0 at the bottom to 1 at the top: evenly spaced.</summary>
        public static double Travel(int index, int count)
        {
            if (count <= 1) return 0.0;
            if (index < 0) index = 0;
            if (index > count - 1) index = count - 1;
            return (double)index / (count - 1);
        }

        /// <summary>The limit, in g, with the lever at this point of its travel (0 bottom, 1 top): straight between the two marks either side.</summary>
        public static double GAt(double[] positions, double travel)
        {
            if (positions == null || positions.Length == 0) return NormalG;
            int n = positions.Length;
            if (n == 1 || double.IsNaN(travel) || travel <= 0.0) return positions[0];
            if (travel >= 1.0) return positions[n - 1];
            double at = travel * (n - 1);
            int i = Math.Min(n - 2, (int)Math.Floor(at));
            double k = at - i;
            return positions[i] + (positions[i + 1] - positions[i]) * k;
        }

        /// <summary>Where the lever stands for a limit in g: the inverse of GAt. A limit off the scale stands at its end.</summary>
        public static double TravelOf(double[] positions, double g)
        {
            if (positions == null || positions.Length < 2 || double.IsNaN(g)) return 0.0;
            int n = positions.Length;
            if (g <= positions[0]) return 0.0;
            if (g >= positions[n - 1]) return 1.0;
            for (int i = 0; i < n - 1; i++)
                if (g <= positions[i + 1])
                    return (i + (g - positions[i]) / (positions[i + 1] - positions[i])) / (n - 1);
            return 1.0;
        }

        /// <summary>A limit kept on the scale's range: the lowest mark to the highest.</summary>
        public static double Clamp(double[] positions, double g)
        {
            if (positions == null || positions.Length == 0) return NormalG;
            if (double.IsNaN(g)) return positions[0];
            return Math.Max(positions[0], Math.Min(positions[positions.Length - 1], g));
        }

        /// <summary>Where a new lever stands: 3 g, or the end of the scale nearest it.</summary>
        public static double DefaultG(double[] positions) { return Clamp(positions, NormalG); }

        /// <summary>
        /// A limit set with the game's old 0 to 1 slider, read as that share of the old top figure (the setting ThrottleTopG,
        /// 6 g as standard), kept on the scale's range.
        /// </summary>
        public static double FromOldG(double[] positions, double fraction, double oldTopG)
        {
            if (double.IsNaN(fraction) || fraction < 0.0) fraction = 0.0;
            if (fraction > 1.0) fraction = 1.0;
            return Clamp(positions, fraction * Math.Max(0.0, oldTopG));
        }

        /// <summary>The legend engraved against a position: the figure alone ("1.5"), the g being on the scale's heading.</summary>
        public static string Legend(double g) { return g.ToString("0.##", Inv); }

        /// <summary>A stored limit, in g, as the console keeps it. Unreadable gives NaN.</summary>
        public static double Read(string text)
        {
            double g;
            if (string.IsNullOrEmpty(text) || !double.TryParse(text, NumberStyles.Float, Inv, out g) || double.IsInfinity(g)) return double.NaN;
            return g;
        }

        public static string Write(double g) { return g.ToString("R", Inv); }
    }
}
