using System;
using System.Collections.Generic;
using System.Globalization;

namespace Torchship
{
    /// <summary>
    /// The course limiter's engraved positions, in g. The lever has a fixed number of positions spaced evenly
    /// along its travel; the values engraved against them need not be: equal travel between unequal steps is
    /// how 8 g fits on a lever whose working range is 2 to 5.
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

        /// <summary>The highest position at or below this many g; the lowest position if every one is above it.</summary>
        public static int AtOrBelow(double[] positions, double g)
        {
            if (positions == null || positions.Length == 0) return 0;
            int at = 0;
            if (double.IsNaN(g)) return 0;
            for (int i = 0; i < positions.Length; i++) if (positions[i] <= g + 1e-6) at = i;
            return at;
        }

        /// <summary>Where a new lever stands: at 3 g, or the highest position below it.</summary>
        public static int DefaultIndex(double[] positions) { return AtOrBelow(positions, NormalG); }

        /// <summary>
        /// A limit set before the lever had positions: the game's 0 to 1 slider, read as that share of the old top figure
        /// (the setting ThrottleTopG, 6 g as standard). It goes to the nearest position at or below what it asked for.
        /// </summary>
        public static int FromOld(double[] positions, double fraction, double oldTopG)
        {
            if (double.IsNaN(fraction) || fraction < 0.0) fraction = 0.0;
            if (fraction > 1.0) fraction = 1.0;
            return AtOrBelow(positions, fraction * Math.Max(0.0, oldTopG));
        }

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

        /// <summary>The nearest position to a point on the travel.</summary>
        public static int IndexAt(double travel, int count)
        {
            if (count <= 1 || double.IsNaN(travel)) return 0;
            int i = (int)Math.Round(Math.Max(0.0, Math.Min(1.0, travel)) * (count - 1), MidpointRounding.AwayFromZero);
            return Math.Max(0, Math.Min(count - 1, i));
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
