using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The one home of the ring reactor's names: what a player reads anywhere takes it from here. The maker is the author's
    /// own invention (28 December 2026). The part names and descriptions wait for the author's wording pass.
    /// </summary>
    internal static class RingName
    {
        internal const string Maker = "Valadares", Home = "Tharsis Landing";
        internal const string Full = Maker + " Ring Reactor", Part = "Ring";
        internal const string Ring = Full, Section = Part + " Section", Pump = Part + " Circulation Pump", Bank = Part + " Field Bank", Meter = Part + " Metering Block";
    }

    /// <summary>
    /// The four parts' figures and what it takes to mend them. The plant's weight is the author's: 1,962 kg, taken, as the Gong's 800 kg is,
    /// to include the stock parts on it (four cryo pumps, 112 kg), with 500 kg of salt on top. How it splits between the
    /// parts, every price and every repair bill were proposals the author approved on 28 December 2026. The prices were set beside the Gong's ($162,500 with seven sections) and the stock core's ($41,000).
    /// </summary>
    internal static class RingFigures
    {
        /// <summary>The ring and its cradle whole, salt and all: 1,370 kg and 500.</summary>
        internal const double Cradle = 1370.0, Price = 168000.0;
        internal const int Sections = 4;
        internal static readonly PartFigures Whole = new PartFigures("Ring", RingName.Ring, Cradle + RingModel.SaltKg, Price, 3000, 8000, 30, "work and toughness the stock core's, half as much again");
        /// <summary>A quarter of it, as it is carried, sold and priced. Each takes its share of the salt with it.</summary>
        internal static readonly PartFigures Section = new PartFigures("Ring", RingName.Section, Whole.Mass / Sections, Price / Sections, Whole.Install, Whole.Repair, Whole.Damage, "a quarter of the ring");
        internal static readonly PartFigures Pump = new PartFigures("RingPump", RingName.Pump, 60, 9000, 1000, 3000, 6, "work and toughness the stock laser array's");
        internal static readonly PartFigures Bank = new PartFigures("RingBank", RingName.Bank, 120, 18000, 1000, 3000, 6, "work and toughness the stock laser array's");
        internal static readonly PartFigures Meter = new PartFigures("RingMeter", RingName.Meter, 120, 14000, 1000, 3000, 6, "work and toughness the stock laser array's");

        internal static readonly RailFigures.Bill RingBill = new RailFigures.Bill { Motor = 1, HeatSink = 4, Mobo = 3, Elec = 10, Mech = 8, Steel = 6 };
        internal static readonly RailFigures.Bill PumpBill = new RailFigures.Bill { Motor = 1, Elec = 1, Mech = 4, Steel = 1 };
        internal static readonly RailFigures.Bill BankBill = new RailFigures.Bill { Mobo = 1, Elec = 8, Mech = 2, Steel = 2 };
        internal static readonly RailFigures.Bill MeterBill = new RailFigures.Bill { Motor = 1, Mobo = 1, Elec = 3, Mech = 5 };
    }

    /// <summary>
    /// Where everything stands, by the approved drawing (studies/ring/layout_cradle.txt): columns and rows from the top left of the
    /// ring's own 13 by 10 tiles, the aft wall at the top. The plan's letters: # the ring and cradle, = the grating (walked over),
    /// w the opening in the hull under it, c a cryo pump's plug, P B M C the feet for a pump, a bank, the metering block and the
    /// coil cabinet (not built yet). A dot or a u is not the reactor's: the u's are the ship's own floor in the middle.
    /// </summary>
    internal static class RingLayout
    {
        internal const int W = 13, H = 10;
        internal static readonly string[] Plan =
        {
            ".###########.",
            "P###########P",
            ".c##########.",
            ".###uuuuu##c.",
            ".c##uuuuu###.",
            ".###uuuuu##c.",
            ".###uuuuu###.",
            "B===========B",
            ".=====w=====.",
            "...M.....C...",
        };
        internal static char At(int col, int row) { return Plan[row][col]; }

        /// <summary>The plugs for the stock cryo pumps: refrigerators 1 and 2 on the left, aft first, 3 and 4 on the right.</summary>
        internal static readonly int[][] Plugs = { new[] { 1, 2 }, new[] { 1, 4 }, new[] { 11, 3 }, new[] { 11, 5 } };
        /// <summary>Where it is worked from, clear of the grating, and the two corners of the grating where power comes in and goes out.</summary>
        internal static readonly int[] Use = { 6, 9 }, PowerIn = { 1, 8 }, PowerOut = { 11, 8 };

        /// <summary>A part that stands on a foot: its size, which of its own tiles may be the one on the foot, and the top left tile of each of its places.</summary>
        internal sealed class Stand
        {
            internal readonly char Foot;
            internal readonly int W, H, FootRow;
            internal readonly int[] FootCols;
            internal readonly int[][] Places;
            internal Stand(char foot, int w, int h, int footRow, int[] footCols, params int[][] places) { Foot = foot; W = w; H = h; FootRow = footRow; FootCols = footCols; Places = places; }
            /// <summary>Its middle from the ring's middle at one of its places, in tiles, y up.</summary>
            internal double X(int place) { return Places[place][0] + (W - 1) / 2.0 - (RingLayout.W - 1) / 2.0; }
            internal double Y(int place) { return (RingLayout.H - 1) / 2.0 - Places[place][1] - (H - 1) / 2.0; }
        }
        /// <summary>The left place first. A pump and a bank stand on either side: nothing can be flipped, so each has a foot-tile for both.</summary>
        internal static readonly Stand Pump = new Stand('P', 2, 2, 1, new[] { 0, 1 }, new[] { -1, 0 }, new[] { 12, 0 });
        internal static readonly Stand Bank = new Stand('B', 2, 5, 1, new[] { 0, 1 }, new[] { -1, 6 }, new[] { 12, 6 });
        internal static readonly Stand Meter = new Stand('M', 4, 2, 0, new[] { 2 }, new[] { 1, 9 });

        /// <summary>A tile of a part w by h after this many quarter turns clockwise.</summary>
        internal static void Turned(ref int col, ref int row, int w, int h, int quarters)
        {
            for (int i = 0; i < quarters; i++) { int c = h - 1 - row; row = col; col = c; int t = w; w = h; h = t; }
        }
        /// <summary>A step across the deck, y up, after this many quarter turns clockwise.</summary>
        internal static void Turned(ref double x, ref double y, int quarters)
        {
            for (int i = 0; i < quarters; i++) { double t = x; x = y; y = -t; }
        }
    }
}
