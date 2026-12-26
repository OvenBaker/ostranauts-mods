using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The two gas machines, the oxygen extractor and the gas extractor: their figures, and the sums for what one step
    /// takes, where it goes and when a pressure valve stops it. No game types here, so tools/torch-tests.sh checks all of
    /// it; Game/ExtractorParts.cs makes the parts and Game/Extractors.cs runs them.
    ///
    /// Every mole taken comes out of an outlet. Neither machine knows when a vessel is full: only a pressure valve fitted
    /// to it stops it, at the valve's setting, as it stops a pump (Fittings.PumpMay).
    /// </summary>
    internal static class ExtractorModel
    {
        // ---------------------------------------------------------------- the figures

        // Names, mass, price and power are the brief's proposals, the author's to check; the oxygen extractor's 1,000 W is the author's. Work and toughness are placeholders:
        // the oxygen extractor's is the stock contaminant scrubber's, though that has one solid tile to its two; the gas extractor's is the stock
        // CO2 scrubber's 900 for three solid tiles, by its own eight, with the atmosphere scoop's repair and toughness.
        internal static readonly PartFigures Oxygen = new PartFigures("Oxygen", "Kang Oxygen Extractor", 45, 5200, 450, 1000, 5,
            "mass and price proposed in the brief; work and toughness the stock contaminant scrubber's");
        internal static readonly PartFigures Gas = new PartFigures("Extractor", "Gas Extractor", 320, 65000, 2400, 1500, 10,
            "mass and price proposed in the brief; work the stock CO2 scrubber's by solid tiles, repair and toughness the atmosphere scoop's");

        /// <summary>Full draw, W, while gas moves. With none moving Ad Aspera idles them, as it does a stock pump.</summary>
        internal const double OxygenWatts = 1000.0, GasWatts = 4500.0;

        /// <summary>The oxygen extractor: 1 g/s from ordinary cabin air (oxygen at 21 kPa), in proportion to that pressure, 4 g/s at most.</summary>
        internal const double OxygenKgS = 0.001, OxygenMostKgS = 0.004, CabinKpa = 21.0;
        /// <summary>Oxygen thinner than this at the intake, kPa, counts as none: it would give less than 5 mg a second.</summary>
        internal const double LeastKpa = 0.1;
        /// <summary>The gas extractor's feed, mol/s, whatever is in it.</summary>
        internal const double FeedMolS = 8.0;

        /// <summary>
        /// A stream this small does not count: a trace of one gas does not stop the machine at that gas's outlet, and a
        /// vessel with no more than this in it is empty.
        /// </summary>
        internal const double Trace = 1e-6;
        /// <summary>The valve has it stopped, for the lamp, below this share of the full step: a vessel at the setting still takes a little as it cools.</summary>
        internal const double Stopped = 0.02;

        // ---------------------------------------------------------------- the products

        /// <summary>A gas the gas extractor can be set to give: the game's key for it, and its name.</summary>
        internal sealed class Pick
        {
            internal readonly string Key, Called;
            internal Pick(string key, string called) { Key = key; Called = called; }
            internal bool IsOff { get { return Key == "Off"; } }
        }

        /// <summary>In the order the menu goes through them, and round again.</summary>
        internal static readonly Pick[] Picks =
        {
            new Pick("N2", "nitrogen"), new Pick("O2", "oxygen"), new Pick("CO2", "carbon dioxide"), new Pick("CH4", "methane"), new Pick("NH3", "ammonia"), new Pick("Off", "off"),
        };
        /// <summary>What a new one gives: A oxygen, B nitrogen.</summary>
        internal static readonly int[] First = { 1, 0 };
        internal static readonly string[] Products = { "A", "B" };

        internal static int Next(int pick) { return (pick + 1) % Picks.Length; }

        // ---------------------------------------------------------------- a step

        internal const int A = 0, B = 1, Waste = 2;
        internal static readonly string[] Outlets = { "product A", "product B", "waste" };

        /// <summary>What an outlet delivers into, as it is now.</summary>
        internal sealed class Outlet
        {
            /// <summary>The vessel or room itself: two outlets may lead to one.</summary>
            internal object Into;
            internal double Kpa, Volume;
            internal bool Room, Void;
            /// <summary>The fitted valve's setting here; infinite with none.</summary>
            internal double Ceiling = double.PositiveInfinity;
        }

        /// <summary>One step: what leaves by each outlet, in moles of each gas, and what stopped it.</summary>
        internal sealed class Step
        {
            internal Dictionary<string, double>[] Out;
            /// <summary>The outlet that stopped the whole machine, or -1; and whether it is the valve that did, or there is nothing there to put gas into.</summary>
            internal int Stopped = -1;
            internal bool Valve;
            internal double Mols { get { double n = 0.0; if (Out != null) foreach (Dictionary<string, double> o in Out) n += Sum(o); return n; } }
        }

        internal static double Sum(Dictionary<string, double> gas) { double n = 0.0; foreach (double m in gas.Values) n += m; return n; }

        /// <summary>
        /// What the gas extractor takes from its feed in this many seconds, sorted: all of A's gas to A, all of B's to B, the
        /// rest to waste. The same gas on both goes to A. Everything leaves the feed in the proportions it is there in, so a
        /// long step takes what many short ones would.
        /// </summary>
        internal static Dictionary<string, double>[] Sort(FittingModel.Vessel feed, int a, int b, double seconds)
        {
            Dictionary<string, double>[] to = { New(), New(), New() };
            double total = 0.0;
            foreach (double m in feed.Mols.Values) total += Math.Max(0.0, m);
            if (!(total > Trace) || !(seconds > 0.0)) return to;
            double share = Math.Min(1.0, FeedMolS * seconds / total);
            foreach (KeyValuePair<string, double> g in feed.Mols)
                if (g.Value > 0.0) to[g.Key == Picks[a].Key ? A : g.Key == Picks[b].Key ? B : Waste][g.Key] = g.Value * share;
            return to;
        }

        /// <summary>
        /// Moles of oxygen the oxygen extractor takes in this many seconds. The rate follows the oxygen's own pressure, which
        /// falls as a closed room or bottle is drawn down, so a long step is worked out as the sum of short ones: at the
        /// most it can do while there is plenty, then a like share of what is left each second. endless: the source is the
        /// open air outside, which does not run down.
        /// </summary>
        internal static double Take(double mols, double kpa, double seconds, bool endless)
        {
            double most = OxygenMostKgS / FittingModel.Molar("O2"), rate = OxygenKgS / FittingModel.Molar("O2") * kpa / CabinKpa;
            if (!(seconds > 0.0) || !(rate > 0.0)) return 0.0;
            if (endless) return Math.Min(rate, most) * seconds;
            if (!(mols > 0.0)) return 0.0;
            double k = rate / mols;                                         // a second's share of what is there, while it follows the pressure
            double full = rate > most ? (mols - most / k) / most : 0.0;     // seconds at its most
            if (seconds <= full) return Math.Min(mols, most * seconds);
            double left = rate > most ? most / k : mols;
            return Math.Min(mols, mols - left * Math.Exp(-k * (seconds - full)));
        }

        /// <summary>
        /// What of a step may go. If an outlet with gas to give has nothing to put it into, or its vessel is at the valve's
        /// setting, nothing moves at all; if the step would carry one past the setting, the whole step is cut to the share
        /// that just reaches it. temp: the gas's, K.
        /// </summary>
        internal static Step Deliver(Dictionary<string, double>[] streams, Outlet[] outlets, double temp)
        {
            Step s = new Step();
            double share = 1.0;
            for (int i = 0; i < streams.Length; i++)
            {
                double mine = Sum(streams[i]);
                if (!(mine > Trace)) continue;
                Outlet o = outlets[i];
                if (o == null) return new Step { Stopped = i };
                if (!FittingModel.PumpMay(false, o.Ceiling, double.NaN, o.Kpa, 0.0)) return new Step { Stopped = i, Valve = true };
                if (o.Void) continue;
                for (int j = 0; j < streams.Length; j++) if (j != i && outlets[j] != null && ReferenceEquals(outlets[j].Into, o.Into)) mine += Sum(streams[j]);
                double part = SleeveModel.StepShare(o.Ceiling, o.Kpa, o.Volume, mine, temp, o.Room ? 1.0 : 1.4);      // as Fittings.PumpMay
                if (!(part < share)) continue;
                share = part;
                if (share < Stopped) { s.Stopped = i; s.Valve = true; }
            }
            s.Out = new Dictionary<string, double>[streams.Length];
            for (int i = 0; i < streams.Length; i++)
            {
                s.Out[i] = New();
                foreach (KeyValuePair<string, double> g in streams[i]) if (outlets[i] != null) s.Out[i][g.Key] = g.Value * share;
            }
            return s;
        }

        private static Dictionary<string, double> New() { return new Dictionary<string, double>(StringComparer.Ordinal); }
    }
}
