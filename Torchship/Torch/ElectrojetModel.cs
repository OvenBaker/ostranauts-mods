using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The electrojets: gas thrusters whose gas is heated by electricity, in the head itself or in an intake that goes with
    /// it. The family's figures, a line for each part, and the sums. Checked by tools/torch-tests.sh. What the game sees is
    /// in Game/ElectrojetParts.cs and Game/Electrojets.cs, the notes in docs/ELECTROJET.md.
    /// </summary>
    internal static class ElectrojetModel
    {
        internal const double GasHeat = 1.04, GasTemp = 293.0;      // nitrogen's kJ/kg K, and the K it comes in at
        /// <summary>The heaters leave this share of a battery's charge alone, so that flying never puts the lights, the valves and the intakes out.</summary>
        internal const double Reserve = 0.10;
        /// <summary>Seconds of every heater at full thrust that must be there for a cold heater to come on, and for a hot one to stay on. The gap keeps it from flickering.</summary>
        internal const double Start = 5.0, Stay = 1.0;
        /// <summary>Of what a heating intake draws for the gas, the share that ends up in the room it stands in, on top. A head's own heater is in the hull and gives the room nothing.</summary>
        internal const double Leak = 0.01;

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
            internal readonly string From;                          // the key of the intake that heats its gas; null: it does so itself
            internal readonly int Wider;                            // tiles wider than the stock part (from the CL-03 only)
            internal readonly string Socket;                        // where power comes in, "x,y" in pixels from its middle; null: where the stock part has it
            internal Head(string key, string stock, string called, string says, double strength, double hot, double cold, double mass, double price, double odds, int most, string from = null, int wider = 0, string socket = null)
                : base(key, stock, called, says, mass, price, odds, most) { Strength = strength; Hot = hot; Cold = cold; From = from; Wider = wider; Socket = socket; }

            /// <summary>Electricity to heat this many kilograms, kWh. An exhaust factor is a speed, and the speed goes with the root of the temperature.</summary>
            internal double Energy(double kg) { return kg * GasHeat * GasTemp * (Hot * Hot / (Cold * Cold) - 1.0) / 3600.0; }
            /// <summary>At full thrust, kW.</summary>
            internal double Power { get { return Energy(Strength * PeroxideModel.JetRate) * 3600.0; } }
        }

        /// <summary>An intake that feeds every gas jet, and heats what the heads that name it burn.</summary>
        internal sealed class Intake : Part
        {
            internal readonly double Heats;             // the strength of heads it has heat for
            internal Intake(string key, string stock, string called, string says, double heats, double mass, double price, double odds, int most) : base(key, stock, called, says, mass, price, odds, most) { Heats = heats; }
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
            new Head("ElectrojetPiped",   "RCSCluster02", "Piped Electrojet",    "An electric manoeuvring jet. It goes through the hull where a Washburne would.",                         1.0, 1.6, 1.0, 20, 4000, 0.4, 2, from: "ElectrojetIntake"),
        };

        internal static readonly Intake[] Intakes =
        {
            //         key                 tiles of       name              description                                                       heats kg    $  chance most
            new Intake("ElectrojetIntake", "RCSDistro02", "Heating Intake", "A gas intake with a heater in it. It stands as a Kang does.",    3.0, 70, 16000, 0.3, 1),
        };

        internal static Intake Feeds(Head h) { return h.From == null ? null : Array.Find(Intakes, i => i.Key == h.From); }

        /// <summary>What a store lends the heaters, of what is in it (kWh). A producer lends all it has made.</summary>
        internal static double Lends(double charge, double full, bool producer) { return Math.Max(0.0, producer ? charge : charge - Reserve * full); }

        /// <summary>Whether heaters of this power in all (kW) are on, with this much to draw on (kWh).</summary>
        internal static bool On(bool was, double kWh, double power) { return kWh >= power * (was ? Stay : Start) / 3600.0; }

        /// <summary>The share of its heads' gas that intakes with heat for this much strength in all can heat.</summary>
        internal static double Share(double heats, double strength) { return strength > 0.0 ? Math.Min(1.0, heats / strength) : 0.0; }

        /// <summary>A head's exhaust factor with this share of its gas hot.</summary>
        internal static double Factor(Head h, double share) { return h.Cold + (h.Hot - h.Cold) * share; }

        /// <summary>The gas on hot intakes of one kind, kg; the strength of the heads that take theirs from it first; and what its heat adds to those heads' exhaust factors, summed.</summary>
        internal struct Pool { internal double Gas, Strength, Adds; }

        /// <summary>
        /// What all the gas gives, kilograms times the mean exhaust factor of the moment, burnt to the end. The heads take
        /// theirs from their own pool while it lasts and are cold after. The rest take the open gas first (kg), then the
        /// pools'. mean: with every pool still there; others: the strength of the other gas jets; jets: how many there are in all.
        /// </summary>
        internal static double Push(double open, double others, int jets, double mean, params Pool[] pools)
        {
            double[] left = new double[pools.Length], rate = new double[pools.Length];
            double all = others, push = 0.0;
            for (int i = 0; i < pools.Length; i++) { left[i] = pools[i].Gas; all += pools[i].Strength; }
            if (!(all > 0.0) || jets == 0) return 0.0;
            for (int phase = 0; phase < pools.Length + 2; phase++)
            {
                double free = others, factor = mean;            // free: the strength that draws on the open gas
                int first = -1;
                for (int i = 0; i < pools.Length; i++)
                {
                    bool there = left[i] > 1e-9;
                    rate[i] = there ? pools[i].Strength : 0.0;
                    if (there) { if (first < 0) first = i; } else { free += pools[i].Strength; factor -= pools[i].Adds / jets; }
                }
                if (!(open > 1e-9)) { if (first < 0) break; rate[first] += free; free = 0.0; }
                double time = free > 0.0 ? open / free : double.MaxValue;
                for (int i = 0; i < pools.Length; i++) if (rate[i] > 0.0) time = Math.Min(time, left[i] / rate[i]);
                push += time * all * factor;
                open -= time * free;
                for (int i = 0; i < pools.Length; i++) left[i] -= time * rate[i];
            }
            return push;
        }
    }
}
