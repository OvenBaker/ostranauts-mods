using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// A ship's manoeuvring jets and the gas they burn, as sums. All heat is counted in kilojoules for a kilogram of gas,
    /// whatever it comes from, and a jet's exhaust factor follows from it (Factor). The jets that take hot gas share one
    /// stream: hot gas from peroxide first, as large a part of it as the intakes are rated for, ordinary gas for the rest,
    /// and what the ship's heaters put in. A jet's own heater adds to what comes to it. Heat adds up, whichever heater it is
    /// from, and none takes ordinary gas past one limit. The other jets burn ordinary gas as it comes.
    ///
    /// Heaters and intakes are rated for full thrust on one axis, and the stream is as hot as that on any order: what is
    /// fitted and working decides, not how the ship is flown. A burn on three axes only uses three times as much of everything.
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
        /// <summary>The factor no heater takes gas past, 897 K, in a jet or standing. Peroxide's gas comes hotter and is left as it is.</summary>
        internal const double Limit = 1.75;

        /// <summary>The heat in a kilogram of gas that leaves at this factor, kJ. The factor is a speed, and the speed goes with the root of the temperature.</summary>
        internal static double Heat(double factor) { return GasHeat * GasTemp * (factor * factor - 1.0); }
        /// <summary>The other way round.</summary>
        internal static double Factor(double heat) { return Math.Sqrt(1.0 + heat / (GasHeat * GasTemp)); }

        internal struct Jet
        {
            internal double Strength, Cold;     // Cold: its exhaust factor on ordinary gas
            internal double Own, Gain;          // the factor its own heater gives cold gas, 1 for none or no power; and what its nozzle multiplies the result by, which costs nothing
            internal bool Takes;                // hot gas
        }

        /// <summary>What came of a burn. For each jet: its kilograms, its factor, and what its own heater gave (kJ).</summary>
        internal sealed class Fired
        {
            internal double Gas, Peroxide, Push, Common, Warmed, Arrives;        // kg; kg; kilograms times factor; kJ from the ship's heaters, and for each kilogram of the stream; the factor of the stream as it comes to the jets
            internal double[] Each, Factors, Own;
            internal double Kg { get { return Gas + Peroxide; } }
        }

        internal Jet[] Jets = new Jet[0];
        internal bool Plain;                    // the mean factor is over the jets, as the game has it, not by strength
        internal double Kw;                     // the ship's heaters
        internal double Brings = Peroxided;     // the factor of the gas its peroxide makes; 1 for a ship as its file has it, all cold
        internal double Gas, Peroxide, Flow;    // kg; kg; kg/s its intakes are rated for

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
        internal Fired Full() { return Fire(Rate * Strength, GasFires || !PeroxideFires ? double.MaxValue : 0.0, PeroxideFires ? double.MaxValue : 0.0); }
        /// <summary>The mean exhaust factor, so that strength times this is the thrust.</summary>
        internal double Exhaust { get { Fired f = Full(); return f.Kg > 0.0 ? f.Push / f.Kg : 0.0; } }

        /// <summary>An order for this many kilograms, as far as the tanks go.</summary>
        internal Fired Burn(double kg) { return Fire(kg, GasFires ? Gas : 0.0, PeroxideFires ? Peroxide : 0.0); }

        private Fired Fire(double kg, double gas, double peroxide)
        {
            Fired f = new Fired { Each = new double[Jets.Length], Factors = new double[Jets.Length], Own = new double[Jets.Length] };
            double all = Sum(true), taking = Taking, hot = !(all > 0.0) ? 0.0 : gas > 0.0 ? kg * taking / all : kg;
            f.Peroxide = Math.Min(peroxide, gas > 0.0 && taking > 0.0 ? hot * Math.Min(1.0, Flow / (Rate * taking)) : hot);
            double wanted = all > 0.0 ? kg - f.Peroxide : 0.0, part;
            f.Gas = Math.Min(wanted, gas);
            part = wanted > 0.0 ? f.Gas / wanted : 0.0;                     // gas that runs short is short for every jet alike
            double stream = f.Peroxide + (hot - f.Peroxide) * part;
            double hotter = stream > 0.0 ? f.Peroxide / stream : 0.0, carried = hotter * Heat(Brings);
            for (int i = 0; i < Jets.Length; i++) f.Each[i] = Jets[i].Takes ? stream * Jets[i].Strength / taking : all > taking ? (kg - hot) * part * Jets[i].Strength / (all - taking) : 0.0;

            // The ship's heaters heat the ordinary gas in the stream, up to the limit; the peroxide's has heat of its own.
            if (stream > 0.0) f.Warmed = Math.Min(Kw / (Rate * taking), (1.0 - hotter) * Heat(Limit));
            f.Common = f.Warmed * stream;
            double sum = 0.0;
            f.Arrives = Factor(carried + f.Warmed);
            for (int i = 0; i < Jets.Length; i++)
            {
                Jet j = Jets[i];
                double was = j.Takes ? carried + f.Warmed : 0.0, now = j.Own > 1.0 ? Math.Max(was, Math.Min(Heat(Limit), was + Heat(j.Own))) : was;
                f.Own[i] = f.Each[i] * (now - was);
                f.Factors[i] = j.Cold * Factor(now) * j.Gain;
                f.Push += f.Each[i] * f.Factors[i];
                sum += f.Factors[i];
            }
            if (Plain && Jets.Length > 0) f.Push = f.Kg * sum / Jets.Length;
            return f;
        }

        /// <summary>The ordinary gas each jet had of a burn, without the peroxide, kg; for one that was only added up (Spend), of a second at full thrust.</summary>
        internal double[] Gassed(Fired f)
        {
            if (f.Each == null) f = Full();
            double stream = 0.0;
            for (int i = 0; i < Jets.Length; i++) if (Jets[i].Takes) stream += f.Each[i];
            double plain = stream > 0.0 ? Math.Max(0.0, 1.0 - f.Peroxide / stream) : 0.0;
            double[] gas = new double[Jets.Length];
            for (int i = 0; i < gas.Length; i++) gas[i] = Jets[i].Takes ? f.Each[i] * plain : f.Each[i];
            return gas;
        }

        /// <summary>The mean factor of a burn had each jet had this one.</summary>
        internal double Mean(Fired f, double[] factors)
        {
            double sum = 0.0;
            for (int i = 0; i < factors.Length; i++) sum += Plain ? factors[i] / factors.Length : f.Kg > 0.0 ? f.Each[i] * factors[i] / f.Kg : 0.0;
            return sum;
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
