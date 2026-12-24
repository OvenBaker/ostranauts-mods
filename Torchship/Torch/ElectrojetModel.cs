using System;

namespace Torchship
{
    /// <summary>
    /// The electrojets: gas thrusters whose gas is heated by electricity, in the head itself or by heater units that serve the
    /// whole ship. The family's figures, a line for each part, and the sums. Checked by tools/torch-tests.sh. What the game sees is
    /// in Game/ElectrojetParts.cs and Game/Electrojets.cs, the notes in docs/ELECTROJET.md.
    /// </summary>
    internal static class ElectrojetModel
    {
        internal const double GasHeat = 1.04, GasTemp = 293.0;      // nitrogen's kJ/kg K, and the K it comes in at
        /// <summary>The heaters leave this share of a battery's charge alone, so that flying never puts the lights, the valves and the intakes out.</summary>
        internal const double Reserve = 0.10;
        /// <summary>Seconds of every heater at full thrust that must be there for a cold heater to come on, and for a hot one to stay on. The gap keeps it from flickering.</summary>
        internal const double Start = 5.0, Stay = 1.0;

        /// <summary>A part of the family, as the table gives it. Its work, toughness and valve power are the stock part's whose tiles it takes.</summary>
        internal abstract class Part
        {
            internal readonly string Key, Stock, Called, Says;
            internal readonly double Mass, Price, Odds;
            internal readonly int Most;                 // for sale: the chance of each, and how many at the most
            protected Part(string key, string stock, string called, string says, double mass, double price, double odds, int most) { Key = key; Stock = stock; Called = called; Says = says; Mass = mass; Price = price; Odds = odds; Most = most; }
        }

        internal sealed class Head : Part
        {
            internal readonly double Strength, Hot, Cold;           // a stock jet's thrust and exhaust being 1
            internal readonly bool Fed;                             // it has no heater, and shares the ship's heater units with the others like it
            internal readonly int Wider;                            // tiles wider than the stock part (from the CL-03 only)
            internal readonly string Socket;                        // where power comes in, "x,y" in pixels from its middle; null: where the stock part has it
            internal Head(string key, string stock, string called, string says, double strength, double hot, double cold, double mass, double price, double odds, int most, bool fed = false, int wider = 0, string socket = null)
                : base(key, stock, called, says, mass, price, odds, most) { Strength = strength; Hot = hot; Cold = cold; Fed = fed; Wider = wider; Socket = socket; }

            /// <summary>Electricity to heat this many kilograms, kWh. An exhaust factor is a speed, and the speed goes with the root of the temperature.</summary>
            internal double Energy(double kg) { return kg * GasHeat * GasTemp * (Hot * Hot / (Cold * Cold) - 1.0) / 3600.0; }
            /// <summary>At full thrust, kW.</summary>
            internal double Power { get { return Energy(Strength * PeroxideModel.JetRate) * 3600.0; } }
        }

        /// <summary>A heater unit, or an intake with a small one in it. Those that work make one capacity for the ship, whatever they are joined to.</summary>
        internal sealed class Heater : Part
        {
            internal readonly int Wide, Deep;           // tiles of floor; 0 for one that takes the stock part's, and is the intake that is
            internal readonly double Kw, Leak;          // the heat it puts into gas at the most; of its draw for the gas, what the room it stands in gets on top
            internal Heater(string key, string stock, string called, string says, int wide, int deep, double kw, double leak, double mass, double price, double odds, int most)
                : base(key, stock, called, says, mass, price, odds, most) { Wide = wide; Deep = deep; Kw = kw; Leak = leak; }
        }

        // THE TABLE. A new part is one line here and its pictures in res/ (docs/ELECTROJET.md, section 2). All of it is
        // placeholders, but for the Chimera's exhaust factor, which is the author's; ours are samples until the author has chosen four.
        /// <summary>The stock Chimera, whose exhaust factor, price and description are changed; the rest of its line is what it is.</summary>
        internal static readonly Head Chimera = new Head("RCSCluster04", "RCSCluster04", "Chimera",
            "An electric manoeuvring jet by Miura LLC, now gone, and the simplest of the electrojets. It sits across a corner of the hull, and it is light, frail and slow to mend.", 1.25, 1.35, 1.0, 16.5, 5500, 0, 0);

        internal static readonly Head[] Ours =
        {
            //       key                  tiles of        name                    description                                                                                          strength hot cold  kg     $  chance most
            new Head("ElectrojetCompact", "RCSCluster01", "Compact Electrojet",  "An electric manoeuvring jet. It goes through the hull where an S-Lift would, and burns half as much gas.", 0.5, 1.5, 1.0, 25, 6500, 0.5, 2),
            new Head("ElectrojetStd",     "RCSCluster03", "Standard Electrojet", "An electric manoeuvring jet. It goes through the hull where a CL-03 would.",                             1.0, 1.5, 1.0, 60, 14500, 0.4, 2),
            new Head("ElectrojetLarge",   "RCSCluster03", "Large Electrojet",    "An electric manoeuvring jet. It goes through a straight stretch of hull, three tiles wide. For ships with a reactor.", 1.5, 1.75, 1.0, 110, 27000, 0.15, 1, wider: 1, socket: "0,-16"),
            new Head("ElectrojetFed",     "RCSCluster02", "Fed Electrojet",      "An electric manoeuvring jet. It goes through the hull where a Washburne would.",                         1.0, 1.6, 1.0, 20, 4000, 0.4, 2, fed: true),
        };

        internal static readonly Heater[] Heaters =
        {
            //         key                       works as a     name                description                                                         tiles  kW   leak   kg     $  chance most
            new Heater("ElectrojetHeater",      "RCSDistro02", "Gas Heater",       "An electric heater for the gas that manoeuvring jets burn.",       1, 2,  700, 0.001, 35, 6000, 0.4, 2),
            new Heater("ElectrojetHeaterLarge", "RCSDistro02", "Large Gas Heater", "A large electric heater for the gas that manoeuvring jets burn.",  2, 2, 1400, 0.001, 60, 11000, 0.25, 1),
            new Heater("ElectrojetIntake",      "RCSDistro02", "Heating Intake",   "A gas intake with a small electric heater in it. It stands as a Kang does, with one canister, and feeds every gas jet like any other.", 0, 0,  350, 0.001, 45, 6500, 0.3, 1),
        };

        /// <summary>What a store lends the heaters, of what is in it (kWh). A producer lends all it has made.</summary>
        internal static double Lends(double charge, double full, bool producer) { return Math.Max(0.0, producer ? charge : charge - Reserve * full); }

        /// <summary>Whether heaters of this power in all (kW) are on, with this much to draw on (kWh).</summary>
        internal static bool On(bool was, double kWh, double power) { return kWh >= power * (was ? Stay : Start) / 3600.0; }

        /// <summary>The share of full heat that heaters of this many kW give fed heads that take this many at full thrust.</summary>
        internal static double Share(double kw, double need) { return need > 0.0 ? Math.Min(1.0, kw / need) : 0.0; }
        /// <summary>That share as the console has it, rounded down, so that 100 means enough.</summary>
        internal static string Percent(double share) { return Math.Floor(100.0 * share + 1e-6).ToString("0") + "%"; }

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

        /// <summary>
        /// A head's exhaust factor with this share of its full heat in all its gas. Heat goes with the square of the exhaust
        /// speed, so half the heat gives more than half the gain.
        /// </summary>
        internal static double Factor(Head h, double share) { return Math.Sqrt(h.Cold * h.Cold + (h.Hot * h.Hot - h.Cold * h.Cold) * share); }
        /// <summary>The share of full heat that this factor takes: Factor the other way round.</summary>
        internal static double ShareFor(Head h, double factor) { return (factor * factor - h.Cold * h.Cold) / (h.Hot * h.Hot - h.Cold * h.Cold); }
    }
}
