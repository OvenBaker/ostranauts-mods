using System;

namespace Torchship
{
    /// <summary>
    /// The electrojets: gas thrusters with an electric heater on the way out. The family's figures, all in one table, and
    /// the sum that gives a head's power from its exhaust factor. Checked by tools/torch-tests.sh. What the game sees is
    /// in Game/ElectrojetParts.cs and Game/Electrojets.cs, the notes in docs/ELECTROJET.md.
    /// </summary>
    internal static class ElectrojetModel
    {
        internal const double GasHeat = 1.04, GasTemp = 293.0;      // nitrogen's kJ/kg K, and the K it comes in at
        /// <summary>The heaters leave this share of a battery's charge alone, so that flying never puts the lights, the valves and the intakes out.</summary>
        internal const double Reserve = 0.10;
        /// <summary>Seconds of every heater at full thrust that must be there for a cold heater to come on, and for a hot one to stay on. The gap keeps it from flickering.</summary>
        internal const double Start = 5.0, Stay = 1.0;

        /// <summary>One head of the family.</summary>
        internal sealed class Head
        {
            internal readonly PartFigures Figures;
            internal readonly double Strength, Hot, Valve;          // a stock jet's thrust and exhaust being 1; W for its valves, hot or cold
            internal Head(double strength, double hot, double valve, PartFigures figures) { Strength = strength; Hot = hot; Valve = valve; Figures = figures; }

            /// <summary>Electricity to heat this many kilograms, kWh. An exhaust factor is a speed, and the speed goes with the root of the temperature.</summary>
            internal double Energy(double kg) { return kg * GasHeat * GasTemp * (Hot * Hot - 1.0) / 3600.0; }
            /// <summary>At full thrust, kW.</summary>
            internal double Power { get { return Energy(Strength * PeroxideModel.JetRate) * 3600.0; } }
        }

        // Every figure is a placeholder but the Chimera's exhaust factor, which is the author's (docs/ELECTROJET.md).
        internal static readonly Head Chimera = new Head(1.25, 1.35, 28.0, new PartFigures("RCSCluster04", "Chimera", 16.5, 5500, 1300, 5000, 4,
            "the stock Chimera; the exhaust factor is the author's, the price a placeholder"));
        internal static readonly Head Compact = new Head(0.5, 1.5, 10.0, new PartFigures("ElectrojetCompact", "Compact Electrojet", 25, 6500, 750, 2000, 6,
            "placeholder: work, toughness and valve power are the S-Lift's"));
        internal static readonly Head Standard = new Head(1.0, 1.5, 15.0, new PartFigures("ElectrojetStd", "Standard Electrojet", 60, 14500, 1200, 4500, 15,
            "placeholder: work, toughness and valve power are the CL-03's"));
        internal static readonly Head Large = new Head(1.5, 1.75, 28.0, new PartFigures("ElectrojetLarge", "Large Electrojet", 110, 27000, 1800, 6750, 15,
            "placeholder: half as much work again as the CL-03, its toughness, the Chimera's valve power"));
        internal static readonly Head[] Ours = { Compact, Standard, Large };

        /// <summary>What a store lends the heaters, of what is in it (kWh). A producer lends all it has made.</summary>
        internal static double Lends(double charge, double full, bool producer) { return Math.Max(0.0, producer ? charge : charge - Reserve * full); }

        /// <summary>Whether heaters of this power in all (kW) are on, with this much to draw on (kWh).</summary>
        internal static bool On(bool was, double kWh, double power) { return kWh >= power * (was ? Stay : Start) / 3600.0; }
    }
}
