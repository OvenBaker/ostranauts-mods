using System;

namespace Torchship
{
    /// <summary>
    /// Finds the length of flight that gives itself back: how long a course takes depends on where its destination will be, and that
    /// on how long the course takes. No game code here (Torch/Tests covers it).
    /// </summary>
    internal static class Settle
    {
        internal const double Close = 0.05;         // seconds
        private const int Most = 40;

        /// <summary>
        /// takes: how long the course laid for a flight of so many seconds really lasts; NaN if there is none. It is called with the length
        /// chosen last, whatever else was tried. Starts as the game does, feeding the answer back, and closes in between two that miss on either side.
        /// </summary>
        internal static double Find(double guess, Func<double, double> takes)
        {
            double at = guess, best = guess, least = double.PositiveInfinity, last = guess;
            double was = double.NaN, wasOff = 0.0, longer = double.NaN, shorter = double.NaN;     // two lengths tried: one whose course takes longer than it, and one whose takes less
            for (int i = 0; i < Most; i++)
            {
                double off = takes(at) - at;
                last = at;
                if (double.IsNaN(off)) break;
                if (Math.Abs(off) < least) { least = Math.Abs(off); best = at; }
                if (least < Close) break;
                if (off > 0.0) longer = at; else shorter = at;
                double next = at + off;
                if (!double.IsNaN(was) && off != wasOff) next = at - off * (at - was) / (off - wasOff);
                bool both = !double.IsNaN(longer) && !double.IsNaN(shorter);
                double a = Math.Min(longer, shorter), b = Math.Max(longer, shorter);
                if (both && (b - a < 1e-3)) break;                                          // a jump, not a crossing: nothing between them gives itself back
                if (both && (i % 3 == 2 || !(next > a && next < b))) next = 0.5 * (a + b);
                else if (!both && !(next > 0.25 * at && next < 4.0 * at)) next = at + off;
                if (!(next > 0.0)) next = 0.5 * at;
                was = at; wasOff = off; at = next;
            }
            if (last != best) takes(best);
            return best;
        }
    }
}
