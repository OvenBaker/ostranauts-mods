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
            internal readonly double Own;                           // the exhaust factor its own heater gives, a stock jet's being 1; 1 for none
            internal readonly double Gain;                          // what that heater adds on top of everything else
            internal readonly bool Takes;                           // hot gas, from the ship's heater units and peroxide intakes
            internal readonly string Twin;                          // the key of the other half of a pair, which gives it Paired
            internal Head(string key, string stock, string called, string says, string shape, int[] socket, int[] work, double strength, double own, double mass, double price, double odds, int most, double gain = 1.0, int packed = 2, string twin = null, bool takes = true)
                : base(key, stock, called, says, mass, price, odds, most) { Shape = shape; Socket = socket; Work = work; Packed = packed; Strength = strength; Own = own; Gain = gain; Takes = takes; Twin = twin; }

            internal bool Wired { get { return Socket != null; } }  // if not it needs no power and is never off
            internal string[] Rows { get { return Shape.Split('/'); } }
            /// <summary>What it gives alone.</summary>
            internal double Alone { get { return Own * Gain; } }
            /// <summary>What its own heater draws at full thrust on one axis, on gas that comes in cold, kW.</summary>
            internal double Power { get { return JetStream.Heat(Alone) * Strength * JetStream.Rate; } }
            /// <summary>What the ship's gas heaters must have for it, kW.</summary>
            internal double Need { get { return JetStream.Heat(JetStream.Heated) * Strength * JetStream.Rate; } }
        }

        /// <summary>A heater unit, or an intake with a small one in it. Those that work make one capacity for the ship, whatever they are joined to.</summary>
        internal sealed class Heater : Part
        {
            internal readonly int Wide, Deep;           // tiles of floor; 0 for one that takes the stock part's, and is the intake that is
            internal readonly double Kw, Leak;          // its rating, for full thrust on one axis; of its draw for the gas, what the room it stands in gets on top
            internal Heater(string key, string stock, string called, string says, int wide, int deep, double kw, double leak, double mass, double price, double odds, int most)
                : base(key, stock, called, says, mass, price, odds, most) { Wide = wide; Deep = deep; Kw = kw; Leak = leak; }
        }

        // THE TABLE. A new part is one line here and its pictures in res/ (docs/ELECTROJET.md, section 2). All of it is
        // placeholders, but for the shapes, the names and the Chimera's exhaust factor, which are the author's.
        /// <summary>The stock Chimera, whose exhaust factor, price and description are changed; the rest of its line is what it is.</summary>
        internal static readonly Head Chimera = new Head("RCSCluster04", "RCSCluster04", "Chimera",
            "A light corner jet by Miura LLC, now gone, that heats its own gas a little: {0} times the push an S-Lift gets out of a kilogram. It wants a cut corner of the hull and {1} kW while it fires, and stays cold without.",
            null, null, null, 1.25, 1.35, 16.5, 5500, 0, 0, takes: false);

        /// <summary>The gain of one of a pair while the other works beside it.</summary>
        internal const double Paired = 1.05;
        /// <summary>How far apart the two of a pair stand, in tiles along the wall.</summary>
        internal const int Apart = 2;

        private const string NueShape = "oo../orww/.wrr/.wr.";
        internal static readonly Head[] Ours =
        {
            // In the descriptions {0} is what it gives alone, {1} the kW for that, and {2} the kW of gas heaters it wants.
            new Head("Jiko", "RCSCluster01", "Obuya Jiko",
                "A small, cheap jet by Obuya Electric for ships that make their hot gas elsewhere. It goes through one tile of wall and wants {2} kW of gas heaters or a peroxide intake aboard, and is a plain gas jet without.",
                "o/w/r", new[] { 0, 2 }, new[] { 0, 3 }, 1.0, 1.0, 20, 4000, AvailabilityModel.Ordinary, 2, packed: 1),
            new Head("SaettaNeedle", "RCSCluster03", "Bellandi Saetta N",
                "The needle half of Bellandi's pair, for ships with hot gas to put through it: two tiles along the wall from a Saetta S, each in the other's gap, both push harder. It wants {1} kW while it fires, more on hot gas from gas heaters or peroxide, and room three tiles wide and two deep.",
                ".o./.w./rrr/.r.", new[] { 1, 3 }, new[] { 1, 4 }, 1.1, 1.2, 45, 9000, AvailabilityModel.Ordinary, 2, twin: "SaettaSpike"),
            new Head("SaettaSpike", "RCSCluster03", "Bellandi Saetta S",
                "The spike half of Bellandi's pair, for ships with hot gas to put through it: two tiles along the wall from a Saetta N, each in the other's gap, both push harder. It wants {1} kW while it fires, more on hot gas from gas heaters or peroxide, and room three tiles wide and two deep.",
                ".o./.w./.r./rrr", new[] { 1, 3 }, new[] { 1, 4 }, 1.1, 1.2, 45, 9000, AvailabilityModel.Ordinary, 2, twin: "SaettaNeedle"),
            new Head("Serenade", "RCSCluster03", "Halcyon-Reyes Serenade",
                "A fine jet for a ship with no gas heaters: its own long heater gives {0} times the push an S-Lift gets out of a kilogram. It wants two tiles of wall, room three deep and {1} kW while it fires, and is a plain gas jet without the power.",
                "oo/ww/rr/r./r.", new[] { 1, 2 }, new[] { 0, 5 }, 1.0, 1.6, 70, 16000, AvailabilityModel.Specialist, 1),
            new Head("Nue", "RCSCluster03", "Tsukuyo Nue",
                "A strong corner jet by Tsukuyo Works that heats its own gas: {0} times the push an S-Lift gets out of a kilogram. It wants a cut corner with two tiles of straight wall each way and {1} kW while it fires, and is a plain gas jet without the power.",
                NueShape, new[] { 2, 2 }, new[] { 3, 3 }, 1.5, 1.5, 80, 19000, AvailabilityModel.Specialist, 1),
            new Head("NuePro", "RCSCluster03", "Tsukuyo Nue Pro",
                "The Nue with a hotter heater, for owners who want the most out of every kilogram: {0} times what an S-Lift gets. It wants the same cut corner with two tiles of straight wall each way and {1} kW while it fires, and is a plain gas jet without the power.",
                NueShape, new[] { 2, 2 }, new[] { 3, 3 }, 1.5, 1.5, 85, 32000, AvailabilityModel.Specialist, 1, gain: 1.1),
            new Head("Shire", "RCSCluster03", "Osei-Brandt Shire",
                "A tug's jet, with the push of three S-Lifts before its heater adds a little more: {0} times as much out of a kilogram. It wants three tiles of straight wall, room three deep and {1} kW while it fires, and is a plain gas jet without the power.",
                "ooo/www/rrr/r../rrr", new[] { 2, 4 }, new[] { 2, 5 }, 3.0, 1.35, 180, 38000, AvailabilityModel.Specialist, 1, packed: 3),
            new Head("PeroxideJet", "RCSCluster03", "HTP Thruster",
                "A strong jet for hot gas from a peroxide intake, with valves that need no power. It wants two tiles of wall and a peroxide intake aboard, or {2} kW of gas heaters, and is a plain gas jet without.",
                "oo/ww/rr", null, new[] { 1, 3 }, 1.75, 1.0, 50, 12000, AvailabilityModel.Ordinary, 2),
        };

        internal static readonly Heater[] Heaters =
        {
            //         key                       works as a     name                description                                                         tiles  kW   leak   kg     $  chance most
            new Heater("ElectrojetHeater",      "RCSDistro02", "Gas Heater",       "An electric heater for the gas that manoeuvring jets burn.",       1, 2,  700, 0.001, 35, 6000, AvailabilityModel.Ordinary, 2),
            new Heater("ElectrojetHeaterLarge", "RCSDistro02", "Large Gas Heater", "A large electric heater for the gas that manoeuvring jets burn.",  2, 2, 1400, 0.001, 60, 11000, AvailabilityModel.Specialist, 1),
            new Heater("ElectrojetIntake",      "RCSDistro02", "Heating Intake",   "A gas intake with a small electric heater in it. It stands as a Kang does, with one canister, and feeds every gas jet like any other.", 0, 0,  350, 0.001, 45, 6500, AvailabilityModel.Ordinary, 1),
        };

        /// <summary>What a store lends the heaters, of what is in it (kWh). A producer lends all it has made.</summary>
        internal static double Lends(double charge, double full, bool producer) { return Math.Max(0.0, producer ? charge : charge - Reserve * full); }

        /// <summary>Whether heaters of this power in all (kW) are on, with this much to draw on (kWh).</summary>
        internal static bool On(bool was, double kWh, double power) { return kWh >= power * (was ? Stay : Start) / 3600.0; }

        /// <summary>A push, plain gas being 1, as panel and console show it. Rounded down, so that 1.60 means enough.</summary>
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
