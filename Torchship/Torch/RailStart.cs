using System;

namespace Torchship
{
    /// <summary>
    /// The start-up's own sums, which the laser plants do by the stock routine and its parts: pumping the reactor out,
    /// charging the rail and firing one slug with no target. The pumps and the charging are the stock ones' rates; the bore
    /// is the longer way round, so it follows the chamber. Times are game seconds.
    /// </summary>
    public static class RailStart
    {
        public const double Ready = 0.12;                    // of an atmosphere, the most either gauge may read to charge and light: the red starts here
        public const double Turbine = 0.35;                  // the roughing pump runs above this, the turbine below
        public const double ChamberSeconds = 12.0, BoreSeconds = 15.0, LeakSeconds = 1800.0;
        public const double ChamberFloor = 0.04, BoreFloor = 0.03;
        public const double PumpKWhPerSecond = 7.6e-05;      // the stock core pump's
        public const double Full = 0.996;                    // the game's own idea of a charged capacitor
        public const double DrainPerSecond = 0.5;
        public const double FullLoadKW = 250.0;              // the load meter's full scale: the most the rail takes while it charges

        /// <summary>A space's pressure (1 full of air) after this long, pumped or left. Left, it leaks back slowly.</summary>
        public static double Pressure(double now, bool pumping, bool bore, double seconds)
        {
            double floor = bore ? BoreFloor : ChamberFloor, s = Math.Max(0.0, seconds);
            now = Clamp(now);
            if (pumping) return now <= floor ? now : floor + (now - floor) * Math.Exp(-s / (bore ? BoreSeconds : ChamberSeconds));
            return 1.0 - (1.0 - now) * Math.Exp(-s / LeakSeconds);
        }

        /// <summary>How far a rail can charge: up to its first broken section and no farther.</summary>
        public static double Limit(RailLine line)
        {
            if (!line.Breech || line.Sections == 0) return 0.0;
            return line.Broken < 0 ? 1.0 : (double)line.Broken / line.Sections;
        }

        /// <summary>The rail's charge (0 to 1) after this long on charge: the stock capacitor's rate.</summary>
        public static double Charge(double now, double limit, double seconds)
        {
            if (now >= limit) return limit;
            return Math.Min(limit, now + Math.Max(0.04, Math.Min(0.1, (1.0 - now) / 10.0)) * Math.Max(0.0, seconds));
        }
        public static double Drain(double now, double seconds) { return Math.Max(0.0, now - DrainPerSecond * Math.Max(0.0, seconds)); }

        /// <summary>How full one section is, S1 at 0. They fill in order from the breech.</summary>
        public static double Cell(double charge, int section, int sections) { return Clamp(charge * sections - section); }

        /// <summary>How many sections the test slug has gone by this long after it was fired, on the slowed clock; it gains speed evenly from rest.</summary>
        public static double Passed(int sections, double worst, double seconds)
        {
            double all = RailModel.Transit(sections, worst) * RailModel.Slowed;
            if (!(all > 0.0) || double.IsInfinity(all)) return 0.0;
            double part = Clamp(seconds / all);
            return sections * part * part;
        }

        private static double Clamp(double v) { return !(v > 0.0) ? 0.0 : (v > 1.0 ? 1.0 : v); }
    }
}
