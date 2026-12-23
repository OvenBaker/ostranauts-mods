using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>What a ship is, so far as our parts go: the first of these that is true of it.</summary>
    internal enum Hull { Reactor, Armed, Cabin, Small }

    /// <summary>
    /// A part of ours that takes a stock part's place on a share of ordinary ships. Both cover the same tiles, and every form
    /// of the stock part has one of ours of the same name ("Itm" + Stock + "Dmg", "Itm" + Ours + "Dmg").
    /// </summary>
    internal sealed class Swap
    {
        /// <summary>What it is, for the log; the stock part's name and ours, without the "Itm" and the form.</summary>
        internal readonly string Called, Stock, Ours;
        /// <summary>Every one aboard, or one.</summary>
        internal readonly bool All;
        private readonly double[] shares;

        /// <summary>The shares are of ships with a reactor; armed ones without; others with a cabin; and pods and racers.</summary>
        internal Swap(string called, string stock, string ours, bool all, double reactor, double armed, double cabin, double small)
        {
            Called = called; Stock = stock; Ours = ours; All = all; shares = new[] { reactor, armed, cabin, small };
        }

        internal double Share(Hull hull) { return shares[(int)hull]; }
    }

    /// <summary>
    /// Which of our parts turn up on ordinary ships and how often, and how a two-panel console found on one is laid out: the
    /// figures and the rules, with nothing of the game in them.
    /// </summary>
    internal static class AvailabilityModel
    {
        /// <summary>
        /// The table. Placeholders, the author's to change. A part of the same tiles and forms as a stock one is one more
        /// line; when the electrojet is in:
        ///     new Swap("electrojets", "RCSCluster03", "TsElectrojet", true, 0.10, 0.0, 0.0, 0.0),
        /// </summary>
        internal static readonly Swap[] Swaps =
        {
            new Swap("a two-panel nav console", "StationNav", "TsStationNav2", false, 0.15, 0.15, 0.05, 0.0),
        };

        /// <summary>How often each module a found console has beyond the ship's own is there.</summary>
        internal const double Extra = 0.75;

        internal static Hull Of(bool reactor, bool armed, bool cabin) { return reactor ? Hull.Reactor : armed ? Hull.Armed : cabin ? Hull.Cabin : Hull.Small; }

        /// <summary>
        /// A number from 0 to 1 that is always the same for one ship and one part, by the ship's registration: a ship the
        /// game puts away before anyone has been aboard, and later makes again, comes out as it was.
        /// </summary>
        internal static double Roll(string ship, string part)
        {
            uint h = 2166136261;
            foreach (char c in ship + "|" + part) h = (h ^ c) * 16777619;
            h ^= h >> 16; h *= 0x85ebca6b; h ^= h >> 13; h *= 0xc2b2ae35; h ^= h >> 16;
            return h / 4294967296.0;
        }

        // ---------------------------------------------------------------- the panels of a found console

        internal const string Map = "NavModMap", Display = "NavModDisplayControls", Zoom = "NavModTimeZoom", Course = "NavModCoursePlot", Torch = "NavModTorchDrive";

        /// <summary>
        /// The first panel, every module in its stock place: module, place, module, place. The course plot and the torch drive
        /// have theirs whatever the ship, for a ship's own modules may include them.
        /// </summary>
        internal static readonly string[] Flight =
        {
            Zoom, "0.00|0.80|0.25|1.00", Display, "0.25|0.80|0.50|1.00", "NavModControlToggle", "0.50|0.80|0.60|1.00", "NavModReserves", "0.60|0.80|0.75|1.00", "NavModWarnings", "0.75|0.80|1.00|1.00",
            Course, "0.00|0.40|0.25|0.80", Torch, "0.00|0.00|0.25|0.40", Map, "0.25|0.00|0.65|0.80", "NavModControls", "0.65|0.00|0.90|0.40", "NavModEngineMode", "0.90|0.00|1.00|0.40",
            "NavModFlightDynamics", "0.65|0.40|0.90|0.60", "NavModTransponder", "0.65|0.60|0.90|0.80", "NavModDiagnostics", "0.90|0.40|1.00|0.80",
        };
        /// <summary>The second, on an unarmed ship. Target data stands at the right, as on many stock ships: its usual place is under the Duhrt module.</summary>
        internal static readonly string[] Approach =
        {
            Zoom, "0.00|0.80|0.25|1.00", Display, "0.25|0.80|0.50|1.00", Map, "0.25|0.00|0.65|0.80", "NavModSensorsMFD", "0.00|0.00|0.25|0.40", "NavModDuhrt", "0.15|0.60|0.25|0.80",
            "NavModMooringControl", "0.65|0.40|0.90|0.60", "NavModTargetData", "0.90|0.40|1.00|0.80",
        };
        /// <summary>The second, on an armed ship: weapons above the sensors, as the stock warships have them, and the two fire controls in their own places.</summary>
        internal static readonly string[] Weapons =
        {
            Zoom, "0.00|0.80|0.25|1.00", Display, "0.25|0.80|0.50|1.00", Map, "0.25|0.00|0.65|0.80", "NavModSensorsMFD", "0.00|0.00|0.25|0.40", "NavModWeaponsMFD", "0.00|0.40|0.25|0.80",
            "NavModFire3x3", "0.65|0.40|0.75|0.80", "NavModFire2x2", "0.80|0.50|0.90|0.70", "NavModTargetData", "0.90|0.40|1.00|0.80", "NavModMooringControl", "0.65|0.20|0.90|0.40",
        };

        internal static string[] Second(bool armed) { return armed ? Weapons : Approach; }
        internal static string SecondName(bool armed) { return armed ? "Weapons" : "Approach"; }
        internal const string FirstName = "Flight";

        /// <summary>
        /// The modules the two panels have a place for and the ship's own set has not, one for each place. The course plot and
        /// the torch drive only with a reactor. Mooring is no extra on an armed ship: its place there is for the ship's own.
        /// </summary>
        internal static List<string> Extras(IEnumerable<string> own, bool reactor, bool armed)
        {
            List<string> have = new List<string>(own), extra = new List<string>();
            foreach (string[] panel in new[] { Flight, Second(armed) })
                for (int i = 0; i < panel.Length; i += 2)
                    if (!have.Remove(panel[i]) && (reactor || panel[i] != Course && panel[i] != Torch) && !(armed && panel[i] == "NavModMooringControl")) extra.Add(panel[i]);
            return extra;
        }

        /// <summary>
        /// The first time a found console is opened, its loose chips go to their places, undamaged ones first: each to the
        /// first panel that has a place for its kind and no chip of it yet. The rest stay loose.
        /// </summary>
        internal static void LayOut(IList<ConsoleModel.Chip> chips, int panels, Func<int, string, bool> placed)
        {
            for (int pass = 0; pass < 2; pass++)
                foreach (ConsoleModel.Chip c in chips)
                    for (int p = 1; p <= panels && c.Panel == 0 && c.Damaged == (pass == 1); p++)
                    {
                        bool taken = false;
                        foreach (ConsoleModel.Chip o in chips) taken |= o.Panel == p && o.Kind == c.Kind;
                        if (!taken && placed(p, c.Kind)) c.Panel = p;
                    }
        }
    }
}
