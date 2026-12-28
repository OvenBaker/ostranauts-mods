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
        private const double Jump = 0.005;          // of the flight: two lengths this near that still miss by much more, one on either side
        private const double Step = 0.01, Wider = 1.9;        // of the flight, when looking for a length that is long enough, and how much wider each next step is
        private const int Most = 10, Steps = 5, Few = 2;         // each try is a course laid whole, a tenth of a second or more where it goes round a planet

        /// <summary>
        /// takes: how long the course laid for a flight of so many seconds really lasts; NaN if there is none. It is called with the length
        /// chosen last, whatever else was tried. Starts as the game does, feeding the answer back, and closes in between two that miss on either side.
        /// Now and then no length gives itself back: the course jumps, as when it has to go round a planet for one length and not for the next.
        /// Then it is the shortest length found whose course is over early. Such a ship already moves as its target will, so it only has to wait for it.
        /// clear: whether the course just laid, with that wait, keeps clear of everything. rough: a try or two will do.
        /// </summary>
        internal static double Find(double guess, Func<double, double> takes, Func<double, bool> clear, bool rough)
        {
            double at = guess, best = guess, least = double.PositiveInfinity, last = guess, early = double.PositiveInfinity, quickest = double.PositiveInfinity;
            double was = double.NaN, wasOff = 0.0, longer = double.NaN, shorter = double.NaN, late = 0.0, soon = 0.0;     // two lengths tried: one whose course takes longer than it, and one whose takes less
            for (int i = 0; i < (rough ? Few : Most); i++)
            {
                double off = takes(at) - at;
                last = at;
                if (double.IsNaN(off)) break;
                if (Math.Abs(off) < least) { least = Math.Abs(off); best = at; }
                if (least < Close) break;
                quickest = Math.Min(quickest, at + off);
                if (off > 0.0) { longer = at; late = off; } else { shorter = at; soon = -off; if (!rough && at < early && clear(at)) early = at; }
                double next = at + off;
                if (!double.IsNaN(was) && off != wasOff) next = at - off * (at - was) / (off - wasOff);
                bool both = !double.IsNaN(longer) && !double.IsNaN(shorter);
                double a = Math.Min(longer, shorter), b = Math.Max(longer, shorter);
                if (both && b - a < Jump * b && late + soon > 4.0 * (b - a)) break;            // a jump, not a crossing: nothing between them gives itself back
                if (both && (i % 3 == 2 || !(next > a && next < b))) next = 0.5 * (a + b);
                else if (!both && !((next - at) * off > 0.0 && next > 0.25 * at && next < 4.0 * at)) next = at + off;
                if (!(next > 0.0)) next = 0.5 * at;
                was = at; wasOff = off; at = next;
            }
            if (!rough && !(least < Close) && !double.IsInfinity(quickest))
            {
                double step = Step;
                at = quickest;
                for (int i = 0; i < Steps; i++, step *= Wider)
                {
                    at += quickest * step;
                    if (at >= early) break;
                    bool enough = takes(at) <= at;
                    last = at;
                    if (enough && clear(at)) { early = at; break; }
                }
                if (!double.IsInfinity(early)) best = early;
            }
            if (rough) best = last;
            if (last != best) takes(best);
            return best;
        }
    }
}
