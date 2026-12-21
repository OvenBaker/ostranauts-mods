using System;
using System.Collections.Generic;
using System.Globalization;

namespace Torchship
{
    /// <summary>
    /// One of Torchship's tank sizes. Volumes are the workshop's (the 1x3 and 3x5 ruled by the author, the 1x2 and 2x2
    /// proposals); rating, mass, price, work and toughness are not given there, so they are the stock canister's, scaled
    /// by volume (placeholders for play tuning).
    /// </summary>
    internal sealed class TankSize
    {
        internal readonly string Key;       // "1x2": part of every name ("ItmTsTank1x2N2Loose")
        internal readonly int W, H;         // footprint in tiles, across and up
        internal readonly double Volume;    // m3
        internal readonly string Kind;      // "Canister", "Standing Tank": the name after the gas
        internal readonly bool Big;         // sold where the big N2 tank is sold, not where canisters are
        internal readonly bool Ruled;       // the volume is the author's ruling, not a proposal

        internal TankSize(string key, int w, int h, double volume, string kind, bool big, bool ruled)
        {
            Key = key; W = w; H = h; Volume = volume; Kind = kind; Big = big; Ruled = ruled;
        }

        /// <summary>How many stock canisters of gas it holds.</summary>
        internal double Scale { get { return Volume / TankModel.CanisterVolume; } }
        internal double Mass { get { return Math.Round(TankModel.CanisterMass * Scale); } }
        internal double Price { get { return Math.Round(TankModel.CanisterPrice * Scale); } }
        internal double DamagedPrice { get { return Math.Round(TankModel.CanisterDamagedPrice * Scale); } }
        /// <summary>Moles of gas when full at its rating and 293 K: the stock canister's 13,373, by volume.</summary>
        internal double FullMols { get { return Math.Round(TankModel.CanisterFullMols * Scale, 1); } }
        /// <summary>A job on it takes longer than on a canister, by the square root of its size (placeholder).</summary>
        internal double Work(double canister) { return Math.Round(canister * Math.Sqrt(Scale)); }
        /// <summary>Damage it takes before it breaks, likewise (the canister takes 4).</summary>
        internal double Toughness { get { return Math.Max(TankModel.CanisterToughness, Math.Round(TankModel.CanisterToughness * Math.Sqrt(Scale))); } }
        internal string Called { get { return Kind + " " + Key; } }
    }

    /// <summary>A gas a vessel can be designated for, and how the game marks it.</summary>
    internal sealed class Designation
    {
        internal readonly string Key;       // "O2": part of every name
        internal readonly string Gas;       // the game's gas ("O2"), or null for a vessel for any gas
        internal readonly string Mark;      // the condition our tanks carry
        internal readonly string StockMark; // the condition the stock canister family carries
        internal readonly string StockFamily;   // the stock canister of this designation ("ItmRTAO2")
        internal readonly string Label;     // "O2": first word of the name
        internal readonly string Called;    // "oxygen": in descriptions
        internal readonly bool Sold;        // the refuel kiosk sells this gas, so a tank of it can be marked for station fill

        internal Designation(string key, string gas, string mark, string stockMark, string stockFamily, string label, string called, bool sold)
        {
            Key = key; Gas = gas; Mark = mark; StockMark = stockMark; StockFamily = stockFamily; Label = label; Called = called; Sold = sold;
        }
    }

    internal static class TankModel
    {
        // The stock O2, N2 and CO2 canisters (ItmRTAO2 and family), read in the game's data.
        internal const double CanisterVolume = 0.787, CanisterMass = 115.0, CanisterPrice = 410.0, CanisterDamagedPrice = 53.0;
        internal const double CanisterFullMols = 13373.0, Rating = 41400.0, CanisterToughness = 4.0;
        internal const double EmptyLoose = 0.001, EmptyDamaged = 0.01, EmptyPlain = 0.0001;

        internal static readonly TankSize[] Sizes =
        {
            new TankSize("1x2", 1, 2, 1.75, "Canister", false, false),
            new TankSize("2x2", 2, 2, 3.9, "Standing Tank", true, false),
            new TankSize("1x3", 1, 3, 2.5, "Long Tank", false, true),
            new TankSize("3x5", 3, 5, 12.4, "Broad Tank", true, true),
        };

        /// <summary>
        /// The four designations the stock 787-litre canisters come in, which our tanks take too. A vessel for any gas
        /// carries a mark of ours on our tanks, not the stock IsVessel01: the stock canister's install job takes any loose
        /// thing with IsVessel01 as its part, and would use up one of our tanks.
        /// </summary>
        internal static readonly Designation[] Designations =
        {
            new Designation("O2", "O2", "IsVesselO2", "IsVesselO2", "ItmRTAO2", "O2", "oxygen", true),
            new Designation("N2", "N2", "IsVesselN2", "IsVesselN2", "ItmRTAN2", "N2", "nitrogen", true),
            new Designation("CO2", "CO2", "IsVesselCO2", "IsVesselCO2", "ItmRTACO2", "CO2", "carbon dioxide", false),
            new Designation("Gas", null, "IsTsVesselGas", "IsVessel01", "ItmCanister01", "Gas", "any gas or mixture", false),
        };

        internal static Designation Find(string key)
        {
            foreach (Designation d in Designations) if (d.Key == key) return d;
            return null;
        }

        /// <summary>A footprint of w by h tiles, every tile alike: what an item definition's socket adds list holds.</summary>
        internal static string[] Footprint(int w, int h, string tile)
        {
            string[] a = new string[w * h];
            for (int i = 0; i < a.Length; i++) a[i] = tile;
            return a;
        }

        /// <summary>
        /// The footprint with a one-tile border round it, as an item definition's socket requirements and forbids are:
        /// (w+2) by (h+2), the border "Blank" and the inside all one test.
        /// </summary>
        internal static string[] Bordered(int w, int h, string inside, string border = "Blank")
        {
            int cols = w + 2, rows = h + 2;
            string[] a = new string[cols * rows];
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    a[r * cols + c] = (r == 0 || c == 0 || r == rows - 1 || c == cols - 1) ? border : inside;
            return a;
        }

        /// <summary>"StatMass=1.0x115" style: a starting condition line.</summary>
        internal static string Line(string cond, double amount)
        {
            return cond + "=1.0x" + amount.ToString("0.####", CultureInfo.InvariantCulture);
        }

        /// <summary>The condition a starting line names: "StatMass=1.0x115" to "StatMass".</summary>
        internal static string Head(string line)
        {
            if (line == null) return null;
            int eq = line.IndexOf('=');
            return eq >= 0 ? line.Substring(0, eq) : line;
        }

        /// <summary>The amount a starting line sets, or NaN.</summary>
        internal static double Amount(string line)
        {
            if (line == null) return double.NaN;
            int x = line.LastIndexOf('x');
            double v;
            return x >= 0 && double.TryParse(line.Substring(x + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : double.NaN;
        }
    }

    /// <summary>
    /// Sharing what the refuel kiosk sells among the vessels it fills. The author's rule (21 Dec): tanks attached to the
    /// ship's pumps and thrusters fill first, in proportion; tanks marked for station fill fill after those are full.
    /// </summary>
    internal static class FillPlan
    {
        /// <summary>
        /// Kilograms for each vessel, in the order given. Tier 0 first, then tier 1, and so on. Within a tier, if the
        /// tier can take all that is left each vessel gets its full room; otherwise each gets the same share of its own
        /// room. Nothing goes past a vessel's room. Nothing at all for a purchase of zero or less.
        /// </summary>
        internal static double[] Share(double amount, IList<double> room, IList<int> tier)
        {
            int n = room == null ? 0 : room.Count;
            double[] give = new double[n];
            if (!(amount > 0.0) || n == 0) return give;
            SortedSet<int> tiers = new SortedSet<int>();
            for (int i = 0; i < n; i++) tiers.Add(tier == null || i >= tier.Count ? 0 : tier[i]);
            double left = amount;
            foreach (int t in tiers)
            {
                if (!(left > 0.0)) break;
                double space = 0.0;
                for (int i = 0; i < n; i++) if (TierOf(tier, i) == t && room[i] > 0.0) space += room[i];
                if (!(space > 0.0)) continue;
                double share = Math.Min(1.0, left / space);
                for (int i = 0; i < n; i++)
                    if (TierOf(tier, i) == t && room[i] > 0.0) give[i] = room[i] * share;
                left -= Math.Min(left, space);
            }
            return give;
        }

        private static int TierOf(IList<int> tier, int i) { return tier == null || i >= tier.Count ? 0 : tier[i]; }
    }

    /// <summary>
    /// Regional prices at the refuel kiosk. Every port sells every consumable; each region multiplies the game's own
    /// price by a factor, up to about four times the cheapest (the author, 20 Dec). The factors are placeholders, set in
    /// the settings as "OKLG=1, VNCA=2.5": a region not named pays the game's price.
    /// </summary>
    internal static class RegionPrice
    {
        internal const double Least = 0.1, Most = 10.0;

        // Placeholders. K-Leg, where a game starts, pays the game's own price for everything. Oxygen is made from water,
        // so it is cheap where there is ice (Ceres, the Jovian moons) and dear where there is none (Mercury, and Venus,
        // whose clouds hold acid, not water). Nitrogen is cheapest at Titan, whose air is nitrogen.
        internal const string DefaultO2 = "OKLG=1, EJDR=1.25, HQCH=4, VNCA=3, MTRS=1.5, MHNG=1.5, MSUZ=1.5, MVOL=1.25, BCER=1, JFTS=1, JPTN=1, SVIR=1.25";
        internal const string DefaultN2 = "OKLG=1, EJDR=2, HQCH=4, VNCA=1.25, MTRS=2, MHNG=2, MSUZ=2, MVOL=2, BCER=1.5, JFTS=1.5, JPTN=1.5, SVIR=1";
        // Helium-3 and heavy water keep one price everywhere until the author rules on the open question.
        internal const string DefaultHe3 = "", DefaultD2O = "";

        /// <summary>A table of factors by region code. What cannot be read is left out and described in problems.</summary>
        internal static Dictionary<string, double> Parse(string text, List<string> problems)
        {
            Dictionary<string, double> table = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(text)) return table;
            foreach (string raw in text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string part = raw.Trim();
                if (part.Length == 0) continue;
                int eq = part.IndexOf('=');
                double f;
                if (eq <= 0 || !double.TryParse(part.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f) || double.IsNaN(f))
                {
                    if (problems != null) problems.Add("\"" + part + "\" is not REGION=factor");
                    continue;
                }
                string region = part.Substring(0, eq).Trim();
                if (f < Least || f > Most)
                {
                    if (problems != null) problems.Add(region + "'s factor " + f.ToString(CultureInfo.InvariantCulture) + " is outside " + Least + " to " + Most + "; kept to that");
                    f = Math.Max(Least, Math.Min(Most, f));
                }
                table[region] = f;
            }
            return table;
        }

        /// <summary>The factor for a region: its own, or 1 if it has none.</summary>
        internal static double Factor(Dictionary<string, double> table, string region)
        {
            double f;
            return table != null && region != null && table.TryGetValue(region, out f) ? f : 1.0;
        }
    }
}
