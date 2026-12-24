using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// A ship's manoeuvring jets and the gas they burn, as sums. All heat is counted in kilojoules for a kilogram of gas,
    /// whatever it comes from, and a jet's exhaust factor follows from it (Factor). The jets that take hot gas share one
    /// stream: hot gas from peroxide first, as much of it as its intakes can make, ordinary gas for the rest, and what
    /// the ship's heaters put in. A jet with a heater of its own adds to what arrives. No jet's gas is ever hotter than
    /// the jet can stand, and heat that no jet can use is not made. The other jets burn ordinary gas as it comes.
    ///
    /// Heaters give kilowatts and intakes kilograms a second, so the harder the ship burns the cooler the stream. The game
    /// wants one strength, one mean exhaust factor and one amount of propellant: these are for full thrust on one axis.
    /// Checked by tools/torch-tests.sh; the ship's side is Game/GasStream.cs, the notes are in docs/ELECTROJET.md.
    /// </summary>
    internal sealed class JetStream
    {
        internal const double GasHeat = 1.04, GasTemp = 293.0;      // nitrogen's kJ/kg K, and the K it comes in at
        /// <summary>Propellant a jet uses, kg/s for each unit of strength: the game's own, for every jet.</summary>
        internal const double Rate = 0.728f;
        /// <summary>Less than this in all the tanks of a kind (kg) is as good as empty.</summary>
        internal const double Dregs = 0.01;
        /// <summary>The exhaust factor of the gas that peroxide turns into.</summary>
        internal const double Peroxided = 1.8;

        /// <summary>The heat in a kilogram of gas that leaves at this factor, kJ. The factor is a speed, and the speed goes with the root of the temperature.</summary>
        internal static double Heat(double factor) { return GasHeat * GasTemp * (factor * factor - 1.0); }
        /// <summary>The other way round.</summary>
        internal static double Factor(double heat) { return Math.Sqrt(1.0 + heat / (GasHeat * GasTemp)); }

        internal struct Jet
        {
            internal double Strength, Cold;     // Cold: its exhaust factor on ordinary gas
            internal double Own, Limit;         // its own heater, kW; the most heat it can stand, kJ/kg
            internal bool Takes;                // hot gas
        }

        /// <summary>What came of a burn. For each jet: its kilograms, its factor, and what its own heater gave (kJ).</summary>
        internal sealed class Fired
        {
            internal double Gas, Peroxide, Push, Common;        // kg; kg; kilograms times factor; kJ from the ship's heaters
            internal double[] Each, Factors, Own;
            internal double Kg { get { return Gas + Peroxide; } }
        }

        internal Jet[] Jets = new Jet[0];
        internal bool Plain;                    // the mean factor is over the jets, as the game has it, not by strength
        internal double Kw;                     // the ship's heaters
        internal double Gas, Peroxide, Flow;    // kg; kg; kg/s its intakes can turn into gas

        private double Sum(bool all) { double s = 0.0; foreach (Jet j in Jets) if (all || j.Takes) s += j.Strength; return s; }
        /// <summary>The strength of the jets that take hot gas.</summary>
        internal double Taking { get { return Sum(false); } }
        private bool GasFires { get { return Gas > Dregs; } }
        private bool PeroxideFires { get { return Peroxide > Dregs && Flow > 0.0 && Taking > 0.0; } }

        /// <summary>What can fire now. On peroxide alone that is what its intakes can feed. With nothing to burn it is every jet, as the game has a stock ship with dry tanks.</summary>
        internal double Strength { get { return !GasFires && PeroxideFires ? Math.Min(Taking, Flow / Rate) : Sum(true); } }
        /// <summary>Propellant that has jets to burn it, kg.</summary>
        internal double Fuel { get { return Gas + (Taking > 0.0 ? Peroxide : 0.0); } }

        /// <summary>A second at full thrust on one axis, with whatever there is any of.</summary>
        internal Fired Full() { return Fire(Rate * Strength, 1.0, GasFires || !PeroxideFires ? double.MaxValue : 0.0, PeroxideFires ? Flow : 0.0); }
        /// <summary>The mean exhaust factor, so that strength times this is the thrust.</summary>
        internal double Exhaust { get { Fired f = Full(); return f.Kg > 0.0 ? f.Push / f.Kg : 0.0; } }

        /// <summary>An order for this many kilograms over this many seconds, as far as the tanks go.</summary>
        internal Fired Burn(double kg, double seconds) { return Fire(kg, seconds, GasFires ? Gas : 0.0, PeroxideFires ? Math.Min(Peroxide, Flow * seconds) : 0.0); }

        private Fired Fire(double kg, double seconds, double gas, double peroxide)
        {
            Fired f = new Fired { Each = new double[Jets.Length], Factors = new double[Jets.Length], Own = new double[Jets.Length] };
            double all = Sum(true), taking = Taking, hot = !(all > 0.0) ? 0.0 : gas > 0.0 ? kg * taking / all : kg;
            f.Peroxide = Math.Min(hot, peroxide);
            double wanted = all > 0.0 ? kg - f.Peroxide : 0.0, part;
            f.Gas = Math.Min(wanted, gas);
            part = wanted > 0.0 ? f.Gas / wanted : 0.0;                     // gas that runs short is short for every jet alike
            double stream = f.Peroxide + (hot - f.Peroxide) * part;
            double carried = stream > 0.0 ? f.Peroxide / stream * Heat(Peroxided) : 0.0, level = carried;
            for (int i = 0; i < Jets.Length; i++) f.Each[i] = Jets[i].Takes ? stream * Jets[i].Strength / taking : all > taking ? (kg - hot) * part * Jets[i].Strength / (all - taking) : 0.0;

            // The ship's heaters warm the stream as far as they go. A jet at its limit takes no more, and leaves the rest to the others.
            for (double left = Kw * seconds; left > 0.0;)
            {
                double next = double.MaxValue, mass = 0.0;
                for (int i = 0; i < Jets.Length; i++) if (Jets[i].Takes && Jets[i].Limit > level && f.Each[i] > 0.0) { mass += f.Each[i]; next = Math.Min(next, Jets[i].Limit); }
                if (!(mass > 0.0)) break;
                double use = Math.Min(left, mass * (next - level));
                f.Common += use; left -= use;
                level = left > 0.0 ? next : level + use / mass;
            }

            double sum = 0.0;
            for (int i = 0; i < Jets.Length; i++)
            {
                Jet j = Jets[i];
                double heat = j.Takes ? Math.Min(level, j.Limit) : 0.0;
                if (j.Own > 0.0 && f.Each[i] > 0.0)
                {
                    double more = Math.Min(j.Own * seconds / f.Each[i], j.Limit - heat);
                    f.Own[i] = more * f.Each[i];
                    heat += more;
                }
                f.Factors[i] = j.Cold * Factor(heat);
                f.Push += f.Each[i] * f.Factors[i];
                sum += f.Factors[i];
            }
            if (Plain && Jets.Length > 0) f.Push = f.Kg * sum / Jets.Length;
            return f;
        }

        /// <summary>The mean factor of a burn had each jet had this one.</summary>
        internal double Mean(Fired f, double[] factors)
        {
            double sum = 0.0;
            for (int i = 0; i < factors.Length; i++) sum += Plain ? factors[i] / factors.Length : f.Kg > 0.0 ? f.Each[i] * factors[i] / f.Kg : 0.0;
            return sum;
        }

        /// <summary>Of the heat the jets that take hot gas could stand in a burn, how much they had. 0 with no such jet.</summary>
        internal double Share(Fired f)
        {
            double had = 0.0, most = 0.0;
            for (int i = 0; i < Jets.Length; i++) if (Jets[i].Takes) { had += f.Each[i] * Heat(f.Factors[i] / Jets[i].Cold); most += f.Each[i] * Jets[i].Limit; }
            return most > 0.0 ? had / most : 0.0;
        }

        /// <summary>This much propellant burnt at full thrust on one axis, or all there is: both kinds for as long as there are both, then the other alone.</summary>
        internal Fired Spend(double kg)
        {
            JetStream s = (JetStream)MemberwiseClone();
            Fired all = new Fired();
            for (int i = 0; i < 3 && kg > 0.0 && (s.GasFires || s.PeroxideFires); i++)
            {
                Fired f = s.Full();
                double t = Math.Min(kg / f.Kg, Math.Min(f.Gas > 0.0 ? s.Gas / f.Gas : double.MaxValue, f.Peroxide > 0.0 ? s.Peroxide / f.Peroxide : double.MaxValue));
                all.Gas += t * f.Gas; all.Peroxide += t * f.Peroxide; all.Push += t * f.Push;
                s.Gas -= t * f.Gas; s.Peroxide -= t * f.Peroxide; kg -= t * f.Kg;
            }
            return all;
        }
        /// <summary>What all the propellant can give, in kilograms times factor.</summary>
        internal double Push { get { return Spend(double.MaxValue).Push; } }
    }
}
