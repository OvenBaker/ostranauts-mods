using System;

namespace Torchship
{
    /// <summary>
    /// The electrojets and the peroxide jet: gas thrusters whose gas is heated, by a heater of their own, by heater units that
    /// serve the whole ship, or by a peroxide intake. The family's figures, a line for each part, and the rules for its electricity; what the heat
    /// does is JetStream's. Checked by tools/torch-tests.sh. What the game sees is in Game/ElectrojetParts.cs and
    /// Game/Electrojets.cs, the notes in docs/ELECTROJET.md.
    /// </summary>
    internal static class ElectrojetModel
    {
        /// <summary>The heaters leave this share of a battery's charge alone, so that flying never puts the lights, the valves and the intakes out.</summary>
        internal const double Reserve = 0.10;
        /// <summary>Seconds of every heater at full thrust that must be there for a cold heater to come on, and for a hot one to stay on. The gap keeps it from flickering.</summary>
        internal const double Start = 5.0, Stay = 1.0;

        /// <summary>A part of the family, as the table gives it. Its jobs, toughness and shops are the stock part's it is made from, and its work and valve power too, by how many more tiles it fills.</summary>
        internal abstract class Part
        {
            internal readonly string Key, Stock, Called, Says;
            internal readonly double Mass, Price, Odds;
            internal readonly int Most;                 // for sale: the chance of each, on AvailabilityModel's scale, and how many at the most
            protected Part(string key, string stock, string called, string says, double mass, double price, double odds, int most) { Key = key; Stock = stock; Called = called; Says = says; Mass = mass; Price = price; Odds = odds; Most = most; }
        }

        internal sealed class Head : Part
        {
            /// <summary>
            /// Its tiles as first placed, a row at a time from outside in, "/" between rows: o outside the hull, w in the wall,
            /// r in the room, "." not its own. One with o in more than its first row goes across a corner.
            /// </summary>
            internal readonly string Shape;
            internal readonly int[] Socket, Work;                   // the tile its power comes in at, null for one that needs none; the tile it is worked from. Column and row, from 0
            internal readonly int Packed;                           // columns of the loose form
            internal readonly double Strength;                      // a stock jet's thrust being 1
            internal readonly double Own, Leak;                     // the exhaust factor its own heater gives cold gas, a stock jet's being 1, and 1 for none; of that heater's draw for the gas, what the room gets on top
            internal readonly double Hard, HardLeak;                // the same two set to performance; 0 for a jet with one mode
            internal readonly double Gain;                          // what its nozzle multiplies the push by, whatever the gas and at no cost
            internal readonly bool Takes;                           // hot gas, from the ship's heaters and peroxide intakes
            internal readonly string Twin;                          // the key of the other half of a pair, which gives it Paired
            internal Head(string key, string stock, string called, string says, string shape, int[] socket, int[] work, double strength, double own, double leak, double mass, double price, double odds, int most, double gain = 1.0, int packed = 2, string twin = null, bool takes = true, double hard = 0.0, double hardLeak = 0.0)
                : base(key, stock, called, says, mass, price, odds, most) { Shape = shape; Socket = socket; Work = work; Packed = packed; Strength = strength; Own = own; Leak = leak; Hard = hard; HardLeak = hardLeak; Gain = gain; Takes = takes; Twin = twin; }

            internal bool Wired { get { return Socket != null; } }  // if not it needs no power and is never off
            internal string[] Rows { get { return Shape.Split('/'); } }
            /// <summary>What it gives alone.</summary>
            internal double Alone { get { return Own * Gain; } }
            /// <summary>What a heater in it that gives this factor puts into its gas at full thrust on one axis, kW.</summary>
            internal double Kw(double factor) { return JetStream.Heat(factor) * Strength * JetStream.Rate; }
            /// <summary>What its own heater puts into gas that comes in cold, kW.</summary>
            internal double Power { get { return Kw(Own); } }
            /// <summary>What the ship's heaters must have to bring its gas to the limit without its own, kW.</summary>
            internal double Need { get { return Kw(JetStream.Limit); } }
        }

        /// <summary>A standing heater, or an intake with one in it. Those that work make one capacity for the ship, wherever they stand.</summary>
        internal sealed class Heater : Part
        {
            internal readonly string Shape;             // its tiles as first placed, with its outlet at the top: r solid, "." not its own, where people walk and a bottle stands
            internal readonly int[] Socket;             // the tile its power comes in at
            internal readonly int Outlet;               // the column its gas leaves by, at the top
            internal readonly int[][] Bottles;          // the tiles an intake's bottles stand on; none for a heater that is no intake
            internal readonly int[] Packed;             // the loose form's columns and rows
            internal readonly double Kw, Leak;          // its rating, for full thrust on one axis; of its draw for the gas, what the room it stands in gets on top
            internal Heater(string key, string stock, string called, string says, string shape, int outlet, int[] socket, int[][] bottles, int[] packed, double kw, double leak, double mass, double price, double odds, int most)
                : base(key, stock, called, says, mass, price, odds, most) { Shape = shape; Outlet = outlet; Socket = socket; Bottles = bottles; Packed = packed; Kw = kw; Leak = leak; }
            internal bool Intake { get { return Bottles.Length > 0; } }
            internal string[] Rows { get { return Shape.Split('/'); } }
        }

        // THE TABLE. A new part is one line here and its pictures in res/ (docs/ELECTROJET.md, section 2). The figures are
        // proposals until the author has flown them; the names, the shapes, the Chimera's exhaust factor, the Serenade's
        // two modes and the lowest leak are the author's.
        /// <summary>The stock Chimera, whose exhaust factor, price and description are changed; the rest of its line is what it is.</summary>
        internal static readonly Head Chimera = new Head("RCSCluster04", "RCSCluster04", "Chimera",
            "A light corner jet by Miura LLC, now gone, that heats its own gas a little: {0} times the push an S-Lift gets out of a kilogram. It wants a cut corner of the hull and {1} kW while it fires, and stays cold without.",
            null, null, null, 1.25, 1.35, 0.01, 16.5, 7000, 0, 0, takes: false);

        /// <summary>The gain of one of a pair beside the other.</summary>
        internal const double Paired = 1.05;
        /// <summary>How far apart the two of a pair stand, in tiles along the wall.</summary>
        internal const int Apart = 2;

        private const string NueShape = "oo../orww/.wrr/.wr.";
        internal static readonly Head[] Ours =
        {
            // In the descriptions {0} is what it gives alone, {1} the kW for that, {2} the kW of heaters that bring its gas to the limit, and {3} and {4} the first two set to performance.
            new Head("Jiko", "RCSCluster01", "Obuya Jiko",
                "A small, cheap jet by Obuya Electric for ships that make their hot gas elsewhere. It goes through one tile of wall and wants {2} kW of gas heaters or a peroxide intake aboard, and is a plain gas jet without.",
                "o/w/r", new[] { 0, 2 }, new[] { 0, 3 }, 1.0, 1.0, 0, 20, 4000, AvailabilityModel.Ordinary, 2, packed: 1),
            new Head("SaettaNeedle", "RCSCluster03", "Bellandi Saetta N",
                "The needle half of Bellandi's pair, {0} times the push an S-Lift gets out of a kilogram: two tiles along the wall from a Saetta S, each in the other's gap, both push harder. It wants {1} kW while it fires, less on hot gas from gas heaters or peroxide, and room three tiles wide and two deep.",
                ".o./.w./rrr/.r.", new[] { 1, 3 }, new[] { 1, 4 }, 1.6, 1.4, 0.0033, 45, 9000, AvailabilityModel.Ordinary, 2, twin: "SaettaSpike"),
            new Head("SaettaSpike", "RCSCluster03", "Bellandi Saetta S",
                "The spike half of Bellandi's pair, {0} times the push an S-Lift gets out of a kilogram: two tiles along the wall from a Saetta N, each in the other's gap, both push harder. It wants {1} kW while it fires, less on hot gas from gas heaters or peroxide, and room three tiles wide and two deep.",
                ".o./.w./.r./rrr", new[] { 1, 3 }, new[] { 1, 4 }, 1.6, 1.4, 0.0033, 45, 9000, AvailabilityModel.Ordinary, 2, twin: "SaettaNeedle"),
            new Head("Serenade", "RCSCluster03", "Halcyon-Reyes Serenade",
                "A fine jet for a ship with no gas heaters: its own long heater gives {0} times the push an S-Lift gets out of a kilogram, or {3} set to performance, which warms the room more. It wants two tiles of wall, room three deep and {1} kW while it fires, {4} in performance, and is a plain gas jet without the power.",
                "oo/ww/rr/r./r.", new[] { 1, 2 }, new[] { 0, 5 }, 1.5, 1.6, 0.0033, 70, 20000, AvailabilityModel.Specialist, 1, hard: 1.75, hardLeak: 0.01),
            new Head("Nue", "RCSCluster03", "Tsukuyo Nue",
                "A strong corner jet by Tsukuyo Works that heats its own gas: {0} times the push an S-Lift gets out of a kilogram. It wants a cut corner with two tiles of straight wall each way and {1} kW while it fires, and is a plain gas jet without the power.",
                NueShape, new[] { 2, 2 }, new[] { 3, 3 }, 1.5, 1.5, 0.006, 80, 19000, AvailabilityModel.Specialist, 1),
            new Head("NuePro", "RCSCluster03", "Tsukuyo Nue Pro",
                "The Nue with a better nozzle, for owners who want the most out of every kilogram: {0} times what an S-Lift gets. It wants the same cut corner with two tiles of straight wall each way and {1} kW while it fires; without the power only the nozzle's tenth is left.",
                NueShape, new[] { 2, 2 }, new[] { 3, 3 }, 1.5, 1.5, 0.006, 85, 32000, AvailabilityModel.Specialist, 1, gain: 1.1),
            new Head("Shire", "RCSCluster03", "Osei-Brandt Shire",
                "A tug's jet, with the push of four and a half S-Lifts before its heater adds a little more: {0} times as much out of a kilogram. It wants three tiles of straight wall, room three deep and {1} kW while it fires, and is a plain gas jet without the power.",
                "ooo/www/rrr/r../rrr", new[] { 2, 4 }, new[] { 2, 5 }, 4.5, 1.35, 0.0033, 180, 38000, AvailabilityModel.Specialist, 1, packed: 3),
            // Whole ones are sold beside the peroxide intake, by a line of their own (AvailabilityModel): the chance here only sorts the damaged ones.
            new Head("PeroxideJet", "RCSCluster03", "Osei-Brandt Cob",
                "A strong jet by Osei-Brandt for hot gas from a peroxide intake, with valves that need no power. It wants two tiles of wall and a peroxide intake aboard, or {2} kW of gas heaters, and is a plain gas jet without.",
                "oo/ww/rr", null, new[] { 1, 3 }, 1.75, 1.0, 0, 50, 12000, AvailabilityModel.Ordinary, 2),
        };

        internal static readonly Heater[] Heaters =
        {
            //         key                    works as a     name                       description                                                                     tiles        outlet, power from  bottles                                                       packed            kW    leak    kg  $      chance                       most
            new Heater("HeaterBarrel",       "RCSDistro02", "Bellandi Barrel Heater",  "A plain electric heater by Bellandi for the gas that manoeuvring jets burn.",   "r/r/r",     0, new[] { 0, 2 }, new int[0][],                                                  new[] { 1, 2 },   700, 0.005,  35,  6000, AvailabilityModel.Ordinary, 2),
            new Heater("HeaterModule",       "RCSDistro02", "Tsukuyo Heater Module",   "A strong electric heater by Tsukuyo Works for the gas that manoeuvring jets burn, no bigger than a barrel.", "r/r/r", 0, new[] { 0, 2 }, new int[0][],                         new[] { 1, 2 },   900, 0.005,  45, 10000, AvailabilityModel.Ordinary, 2),
            new Heater("HeaterKiln",         "RCSDistro02", "Obuya Kiln",              "A large electric heater by Obuya Electric for the gas that manoeuvring jets burn: the most heat for the money.", "rr/rr/rr", 0, new[] { 1, 2 }, new int[0][],                  new[] { 2, 2 },  1700, 0.0033, 80, 11000, AvailabilityModel.Specialist, 1),
            new Heater("HeaterOrochi",       "RCSDistro01", "Tsukuyo Orochi",          "A gas intake by Tsukuyo Works with an electric heater in it. It has room for three canisters round it and feeds every gas jet like any other intake.", ".../.r./...", 1, new[] { 1, 1 }, new[] { new[] { 0, 1 }, new[] { 2, 1 }, new[] { 1, 2 } }, new[] { 2, 2 }, 1050, 0.005, 80, 42000, AvailabilityModel.Specialist, 1),
            new Heater("HeaterCompressore",  "RCSDistro02", "Bellandi Compressore",    "A gas intake by Bellandi with a small electric heater in it. It has room for one canister and feeds every gas jet like any other intake.", "../rr/..", 0, new[] { 1, 1 }, new[] { new[] { 1, 2 } },  new[] { 2, 1 }, 350, 0.005, 45, 6500, AvailabilityModel.Ordinary, 1),
        };

        /// <summary>What a store lends the heaters, of what is in it (kWh). A producer lends all it has made.</summary>
        internal static double Lends(double charge, double full, bool producer) { return Math.Max(0.0, producer ? charge : charge - Reserve * full); }

        /// <summary>Whether heaters of this power in all (kW) are on, with this much to draw on (kWh).</summary>
        internal static bool On(bool was, double kWh, double power) { return kWh >= power * (was ? Stay : Start) / 3600.0; }

        /// <summary>A push, plain gas being 1, as panel and console show it. Rounded down, so that 1.75 means enough.</summary>
        internal static string Shown(double factor) { return (Math.Floor(100.0 * factor + 1e-4) / 100.0).ToString("0.00"); }

        /// <summary>The hot gas as the console has it.</summary>
        internal static string Gas(double factor) { return "jet gas x" + Shown(factor); }

        /// <summary>
        /// Of heat that came into a room evenly over a step (joules), what its walls have by the end of it, by Ad Aspera's
        /// own sums for air beside walls: their heat capacities (J/K) and what passes between them (W/K). above: how much
        /// warmer than the walls the air was (K), if nothing else evens that out over the step.
        /// </summary>
        internal static double ToWalls(double joules, double above, double air, double walls, double film, double seconds)
        {
            double k = film * (1.0 / air + 1.0 / walls), t = k * seconds;
            if (!(t > 1e-6)) return 0.0;
            double gone = 1.0 - Math.Exp(-t);
            return (joules / air * (1.0 - gone / t) + above * gone) / (1.0 / air + 1.0 / walls);
        }
    }
}
