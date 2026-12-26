using System;

namespace Torchship
{
    /// <summary>What keeps a rail from being charged and lit. More than one may hold.</summary>
    [Flags]
    public enum RailFault
    {
        None = 0,
        Breech = 1,         // the line does not reach a working breech
        Section = 2,        // a section broken, missing or out of line
        Crossing = 4,       // no crossing, more than one, or not in the middle
        Length = 8          // fewer than five sections, or more than ten
    }

    /// <summary>One rail as it stands: its sections in order from the breech, S1 first. A place with nothing sound in it reads 0.</summary>
    public struct RailLine
    {
        public double[] Condition;      // of each section, 1 new to 0 broken or missing
        public bool[] Crossing;         // that section is a crossing
        public bool Breech;             // the line ends at a working breech
        public RailFault Faults;

        public int Sections { get { return Condition != null ? Condition.Length : 0; } }

        public bool Sound { get { return Sections > 0 && Faults == RailFault.None; } }

        /// <summary>The worst section's condition, whatever else is wrong; 0 with no sections.</summary>
        public double Worst
        {
            get
            {
                if (Sections == 0) return 0.0;
                double w = 1.0;
                foreach (double c in Condition) w = Math.Min(w, c);
                return Math.Max(0.0, w);
            }
        }

        /// <summary>The first broken or missing section counted from the breech; -1 when every one works.</summary>
        public int Broken
        {
            get { for (int i = 0; i < Sections; i++) if (!(Condition[i] > 0.0)) return i; return -1; }
        }
    }

    /// <summary>
    /// The rail reactor's sums: a slug thrown down a line of accelerator sections into a target pellet. One setting, on.
    /// The thrust, exhaust, fuel and heat at seven sections are Gareth's rulings of 25 December 2026; how length and wear
    /// move them is this mod's. The design page's own sums (beamline.js) are the same ones: the tests hold them together.
    /// </summary>
    public static class RailModel
    {
        public const int Least = 5, Most = 10, Standard = 7;        // sections, the crossing among them
        public const double StandardThrust = 3.15e6;                // N at seven sound sections
        public const double StandardExhaust = 1.7e7;                // m/s
        public const double He3PerHour = 400.0;                     // kg at any length
        public const double Heat = 3.7;                             // stock cryo pumps' worth, at any length
        public const double SafetyGees = 3.0;                       // what this plant's torch safety holds a ship to
        public const double RedGees = 5.0;                          // where the dial turns red
        public const double ShotsPerSecond = 1.5;
        public const double SectionMetres = 3.0 * 0.32;
        public const double StandardSlug = 600000.0;                // m/s: a placeholder, nothing in the plant's figures rests on it
        public const double Slowed = 100000.0;                      // how much slower than life the panels play a shot
        public const double ChargeKWh = 2.0 * 0.339;                // to charge the whole rail from flat: two stock capacitors
        public const double StandbyShotsPerSecond = 1.0 / 540.0;

        private static double Grow(double n) { return 1.0 + 0.45 * (1.0 - Math.Pow(2.0, -n / 4.0)); }

        /// <summary>The rail that counts: every section works only as hard as the worst one.</summary>
        public static double Effective(int sections, double worst) { return sections * Math.Max(0.0, Math.Min(1.0, worst)); }

        /// <summary>m/s for this much effective rail. A longer rail throws a faster slug, and the pellet burns better for it.</summary>
        public static double Exhaust(double effective) { return effective > 0.0 ? StandardExhaust * Grow(effective) / Grow(Standard) : 0.0; }

        /// <summary>N: the same fuel whatever the rail, so thrust follows the exhaust.</summary>
        public static double Thrust(double effective) { return StandardThrust / StandardExhaust * Exhaust(effective); }

        /// <summary>m/s at the end of the rail.</summary>
        public static double Slug(double effective) { return effective > 0.0 ? StandardSlug * Math.Sqrt(effective / Standard) : 0.0; }

        /// <summary>Seconds a slug spends in the rail, gaining speed evenly from rest.</summary>
        public static double Transit(int sections, double worst)
        {
            double v = Slug(Effective(sections, worst));
            return v > 0.0 ? 2.0 * sections * SectionMetres / v : double.PositiveInfinity;
        }

        /// <summary>The lightest ship, in kg, that stays within this many g at full thrust.</summary>
        public static double Lightest(double effective, double gees) { return gees > 0.0 ? Thrust(effective) / (gees * TorchPlant.G0) : double.PositiveInfinity; }

        /// <summary>The crossing belongs in the middle; an even rail has two middle places and takes it in either.</summary>
        public static bool Middle(int index, int sections) { return index == (sections - 1) / 2 || index == sections / 2; }

        /// <summary>Works out what is wrong with a line as read. A rail cut short of its breech is not judged on its crossing, nor on being too short: they cannot be told.</summary>
        public static RailLine Judge(double[] condition, bool[] crossing, bool breech)
        {
            RailLine l = new RailLine();
            l.Condition = condition ?? new double[0]; l.Crossing = crossing ?? new bool[0]; l.Breech = breech;
            if (!breech) l.Faults |= RailFault.Breech;
            if (l.Broken >= 0) l.Faults |= RailFault.Section;
            if (l.Sections > Most) l.Faults |= RailFault.Length;
            if (!breech) return l;
            int n = l.Sections, found = 0;
            bool middle = true;
            for (int i = 0; i < n; i++) if (l.Crossing[i]) { found++; middle &= Middle(i, n); }
            if (n < Least) l.Faults |= RailFault.Length;
            if (found != 1 || !middle) l.Faults |= RailFault.Crossing;
            return l;
        }

        /// <summary>
        /// Why a plotted course cannot be flown on this plant, in the words the nav console shows, or null if it can. The plant is
        /// at full thrust or off, so a course the ship would outpull at any point of its burns is not flown at all.
        /// </summary>
        /// <param name="peakGees">The most the course would pull, at the mass where that happens.</param>
        /// <param name="limitGees">What the course limiter allows; with the safety on, the plant's own figure as well.</param>
        public static string Refusal(PlantFit fit, double peakGees, double limitGees, bool safety, PlantConfig cfg)
        {
            double limit = safety ? Math.Min(limitGees, fit.SafetyGees) : limitGees;
            PlantOutput on = TorchPlant.Evaluate(fit, TorchRate.Full, cfg);
            if (!on.Valid) return "THE RAIL IS NOT SOUND. The plant cannot fire.";
            if (safety && on.CryoLoad > 1.0 + 1e-9)
                return "NOT ENOUGH COOLING. Thrust needs " + Heat.ToString("0.0", Inv) + " cryo pumps, and " + fit.Cooling.ToString("0.0", Inv) + " are working.";
            if (peakGees <= limit * (1.0 + 1e-6)) return null;
            return "SHIP TOO LIGHT FOR THIS COURSE. It would reach " + peakGees.ToString("0.0#", Inv) + " g against a limit of " + limit.ToString("0.##", Inv) + " g. The lightest ship that may fly is "
                + (Math.Ceiling(Lightest(Effective(fit.RailSections, fit.RailWorst), limit) / 100.0 - 1e-6) / 10.0).ToString("0.0", Inv) + " t.";
        }

        private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
    }
}
