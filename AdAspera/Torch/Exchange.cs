using System;

namespace AdAspera
{
    /// <summary>Sums shared by play and time skips, with nothing of the game in them, so tools/cooler-tests.sh can check them.</summary>
    internal static class Exchange
    {
        /// <summary>
        /// How far two rooms' temperatures move over a step: the bulk flow arrives first, at the temperature of the room it
        /// left, and the two airs as they then stand mix. Taking each from what the one before left is what keeps the heat
        /// in the two rooms together the same, however long the step.
        /// nA, nB: mol before the step; bulk: mol that flowed, from A if aHigh; mix: the share of the way to fully mixed.
        /// </summary>
        internal static void Heat(double nA, double tA, double nB, double tB, bool aHigh, double bulk, double mix, out double dA, out double dB)
        {
            dA = dB = 0.0;
            double a = aHigh ? nA - bulk : nA + bulk, b = aHigh ? nB + bulk : nB - bulk;
            double a1 = aHigh || !(a > 0.0) ? tA : (nA * tA + bulk * tB) / a;
            double b1 = !aHigh || !(b > 0.0) ? tB : (nB * tB + bulk * tA) / b;
            if (a + b > 0.0)
            {
                dA = (b1 - a1) * b / (a + b) * mix;
                dB = (a1 - b1) * a / (a + b) * mix;
            }
            dA += a1 - tA;
            dB += b1 - tB;
        }

        /// <summary>
        /// What a heater or cooler is charged after a time skip, in kWh: what it drew as the skip was worked through, for the
        /// part of the gap that covered, and for the rest what it would be charged as it stands now (perSecond, in kWh).
        /// </summary>
        internal static double Charge(double gap, double workedKwh, double workedSeconds, double perSecond)
        {
            if (!(workedSeconds > 0.0)) return gap * perSecond;
            double covered = Math.Min(gap, workedSeconds);
            return workedKwh * covered / workedSeconds + (gap - covered) * perSecond;
        }
    }
}
