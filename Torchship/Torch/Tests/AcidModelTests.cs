// The acid's pure model (Torchship/Torch/AcidModel.cs), and which jets of a burn had how much of the ordinary gas
// (JetStream.Gassed). Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using System.Linq;
using Torchship;

internal static partial class TorchTests
{
    private static void AcidChecks()
    {
        Console.WriteLine("Acid in the jet gas");
        Near("25 kg is the whole life of an S-Lift", AcidModel.Wear(25.0, 1.0), 1.0, 1e-12);
        Near("  and half the life of a jet twice as strong", AcidModel.Wear(25.0, 2.0), 0.5, 1e-12);
        True("  none, or no strength: no wear", AcidModel.Wear(0.0, 1.0) == 0.0 && AcidModel.Wear(1.0, 0.0) == 0.0 && AcidModel.Wear(double.NaN, 1.0) == 0.0);
        Dictionary<string, double> gas = Gas("CO2", 90.0, "N2", 9.0, "H2SO4", 1.0);
        double all = 90 * 0.04401 + 9 * 0.0280134 + 0.0980785;
        Near("the share of a gas, by weight", AcidModel.Share(gas), 0.0980785 / all, 1e-12);
        Near("  with more on its way in", AcidModel.Share(gas, Gas("H2SO4", 1.0)), 2 * 0.0980785 / (all + 0.0980785), 1e-12);
        Near("  by the game's own names", AcidModel.Share(Gas("StatGasMolCO2", 90.0, "StatGasMolN2", 9.0, "StatGasMolH2SO4", 1.0, "StatGasMolTotal", 100.0), Gas("StatGasMolCO2", 0.0), 10), 0.0980785 / all, 1e-12);
        True("  none in clean gas, nothing or acid on its way out", AcidModel.Share(Gas("N2", 5.0)) == 0.0 && AcidModel.Share(Gas()) == 0.0 && AcidModel.Share(gas, Gas("H2SO4", -1.0)) == 0.0);
        True("  all of it when there is nothing else", AcidModel.Share(Gas(), Gas("H2SO4", 2.0)) == 1.0);
        True("spoken of from a hundredth of a percent", AcidModel.Clean(0.00009) && !AcidModel.Clean(0.0001) && AcidModel.Clean(double.NaN) && AcidModel.Outside(0.0, true) == "none outside" && AcidModel.Outside(0.0079, true).StartsWith("0.79%: WEARS THE JETS") && AcidModel.Outside(0.0079, false) == "0.79%" && AcidModel.Inside(0.0079, false) == "0.79%");

        Console.WriteLine("Acid by height over Venus, in the game's table");
        double top = 0.0, most = 0.0;
        for (double km = 30.0; km < 200.0; km += 0.1)
        {
            int i = 0; while (6052 + km > VenusTops[i]) i++;
            double t = (6052 + km - VenusTops[i - 1]) / (VenusTops[i] - VenusTops[i - 1]);
            Func<double[], double> at = table => table[i - 1] + (table[i] - table[i - 1]) * t;
            ScoopModel.Air air = new ScoopModel.Air { TempK = at(VenusTemp), DrivingK = at(VenusTemp), Speed = 100.0 }.With("CO2", at(VenusCO2)).With("N2", at(VenusN2)).With("H2SO4", at(VenusH2SO4));
            double share = ScoopModel.Acid(air);
            if (!AcidModel.Clean(share)) top = km;
            most = Math.Max(most, share);
        }
        True("the scoop finds acid up to " + top.ToString("0.0") + " km, and none above", top > 67.0 && top <= 68.0);
        Near("  at most " + (100 * most).ToString("0.00") + "% by weight", most, 0.0115, 0.03);

        Console.WriteLine("Which jets had the ordinary gas");
        Random r = new Random(3);
        double worst = 0.0; bool takers = true;
        for (int n = 0; n < 5000; n++)
        {
            JetStream s = new JetStream { Jets = Enumerable.Range(0, 1 + r.Next(6)).Select(i => new JetStream.Jet { Strength = 0.5 + r.NextDouble() * 5, Cold = 1.0, Own = 1.0, Gain = 1.0, Takes = r.Next(2) == 0 }).ToArray(),
                Gas = r.Next(4) == 0 ? r.NextDouble() : r.NextDouble() * 1000, Peroxide = r.Next(3) == 0 ? 0.0 : r.NextDouble() * 500, Flow = r.Next(3) * 3.5 * JetStream.Rate };
            JetStream.Fired f = s.Burn(r.NextDouble() * 20);
            double[] had = s.Gassed(f);
            worst = Math.Max(worst, Math.Abs(had.Sum() - f.Gas));
            for (int i = 0; i < had.Length; i++) takers &= had[i] >= 0.0 && had[i] <= f.Each[i] + 1e-12;
        }
        True("5,000 burns at random, with peroxide or without, running short or not: what the jets had adds up to the gas drawn", worst < 1e-9 && takers);
        JetStream spent = new JetStream { Jets = new[] { new JetStream.Jet { Strength = 1, Cold = 1, Own = 1, Gain = 1 }, new JetStream.Jet { Strength = 1.75, Cold = 1, Own = 1, Gain = 1, Takes = true } }, Gas = 100, Peroxide = 100, Flow = 3.5 * JetStream.Rate };
        double[] each = spent.Gassed(spent.Spend(10.0));
        True("kilograms only added up: the cold jet has all of it while the other is on peroxide", each[0] > 0.0 && each[1] == 0.0);
    }
}
