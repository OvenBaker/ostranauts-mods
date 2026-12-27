// The acid's pure model (Torchship/Torch/AcidModel.cs), and which jets of a burn had how much of the ordinary gas
// (JetStream.Gassed). Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using System.Linq;
using Torchship;

internal static partial class TorchTests
{
    private const double LuckOfOne = 0.70017179;        // what this id gave in 0.21.0
    private static void AcidChecks()
    {
        Console.WriteLine("Acid in the jet gas");
        Near("650 g is the life of an S-Lift", 0.65 * AcidModel.PerKg(1.0, false, 1.0), 1.0, 1e-12);
        Near("  half the life of a jet twice as strong", 0.65 * AcidModel.PerKg(2.0, false, 1.0), 0.5, 1e-12);
        Near("  and two lives where the gas is heated", 0.65 * AcidModel.PerKg(1.0, true, 1.0), 2.0, 1e-12);
        True("  no strength: no wear", AcidModel.PerKg(0.0, false, 1.0) == 0.0);
        Near("a kiln of 1,700 kW brings strength 3.7 to full heat", AcidModel.Brings(1700.0), 1700.0 / 457.55, 1e-3);
        Dictionary<string, double> gas = Gas("CO2", 90.0, "N2", 9.0, "H2SO4", 1.0);
        double all = 90 * 0.04401 + 9 * 0.0280134 + 0.0980785;
        Near("the share of a gas, by weight", AcidModel.Share(gas), 0.0980785 / all, 1e-12);
        Near("  with more on its way in", AcidModel.Share(gas, Gas("H2SO4", 1.0)), 2 * 0.0980785 / (all + 0.0980785), 1e-12);
        Near("  by the game's own names", AcidModel.Share(Gas("StatGasMolCO2", 90.0, "StatGasMolN2", 9.0, "StatGasMolH2SO4", 1.0, "StatGasMolTotal", 100.0), Gas("StatGasMolCO2", 0.0), 10), 0.0980785 / all, 1e-12);
        True("  none in clean gas, nothing or acid on its way out", AcidModel.Share(Gas("N2", 5.0)) == 0.0 && AcidModel.Share(Gas()) == 0.0 && AcidModel.Share(gas, Gas("H2SO4", -1.0)) == 0.0);
        True("  all of it when there is nothing else", AcidModel.Share(Gas(), Gas("H2SO4", 2.0)) == 1.0);
        True("spoken of from a hundredth of a percent", AcidModel.Clean(0.00009) && !AcidModel.Clean(0.0001) && AcidModel.Clean(double.NaN) && AcidModel.Outside(0.0) == "none outside" && AcidModel.Outside(0.0079) == "0.79%");
        Func<double, double, bool> warns = (was, now) => AcidModel.Warns(new AcidModel.Part { Left = 1.0 - now, Used = now - was, Broke = now >= 1.0 });
        True("a warning for the burn that brings a part over a third of its life, whatever wore it before", warns(0.3, 0.34) && warns(0.0, 0.99) && !warns(0.0, 0.33) && !warns(0.34, 0.4) && !warns(0.5, 0.9));
        True("  none for one that breaks it", !warns(0.0, 1.0) && !warns(0.3, 1.0));
        True("the warnings", AcidModel.Warning(true, false) == "Warning: Abnormal wear rate on the RCS thrusters." && AcidModel.Warning(false, true) == "Warning: Abnormal wear rate on the gas heaters." && AcidModel.Warning(true, true) == "Warning: Abnormal wear rate on the RCS thrusters and the gas heaters.");
        True("the breaks", AcidModel.Broken("X", 1, 11, 12, false) == "X has broken down: 11 of 12 jets left." && AcidModel.Broken("X", 4, 7, 11, false) == "4 jets have broken down: 7 of 11 jets left." && AcidModel.Broken("X", 1, 0, 1, false) == "X has broken down: no jets left."
            && AcidModel.Broken("X", 1, 1, 2, true) == "X has broken down: 1 of 2 gas heaters left." && AcidModel.Broken("X", 2, 0, 2, true) == "2 gas heaters have broken down: no gas heaters left.");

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

        Console.WriteLine("Each jet's luck, from its id");
        Random ids = new Random(17);
        Func<string> id = () => { byte[] b = new byte[16]; ids.NextBytes(b); return new Guid(b).ToString(); };
        double[] luck = Enumerable.Range(0, 100000).Select(i => AcidModel.Luck(id())).ToArray();
        int[] tenths = new int[10]; foreach (double l in luck) tenths[(int)((l - 0.5) * 10)]++;
        True("100,000 ids: from " + luck.Min().ToString("0.000") + " to " + luck.Max().ToString("0.000") + ", evenly, " + luck.Average().ToString("0.000") + " in the mean", luck.Min() >= 0.5 && luck.Max() < 1.5 && Math.Abs(luck.Average() - 1.0) < 0.005 && tenths.All(t => Math.Abs(t - 10000) < 500));
        double[] near = Enumerable.Range(0, 20000).Select(i => AcidModel.Luck("jet" + i)).ToArray();
        double link = Enumerable.Range(0, 19999).Average(i => (near[i] - 1.0) * (near[i + 1] - 1.0)) * 12.0;
        True("  ids that differ by a digit have nothing to do with each other, and the same id always gives the same", Math.Abs(link) < 0.03 && AcidModel.Luck("70e7f36a-d86a-4c63-9b7d-0749d2adeffb") == AcidModel.Luck("70e7f36a-d86a-4c63-9b7d-0749d2adeffb") && AcidModel.Luck(null) == 1.0);
        Near("    and will in the next version", AcidModel.Luck("70e7f36a-d86a-4c63-9b7d-0749d2adeffb"), LuckOfOne, 1e-8);

        Console.WriteLine("One step against many");
        Random q = new Random(23);
        foreach (AcidModel.Flown how in new[] { AcidModel.Flown.Order, AcidModel.Flown.Trip, AcidModel.Flown.Course })
        {
            int odd = 0, some = 0; double off = 0.0;
            for (int n = 0; n < 400; n++)
            {
                List<AcidModel.Part> jets = Enumerable.Range(0, 1 + q.Next(12)).Select(i => new AcidModel.Part { Takes = 0.5 + q.NextDouble() * 4, PerKg = 0.3 + q.NextDouble(), Left = q.NextDouble(), Hot = q.Next(2) == 0 }).ToList();
                List<AcidModel.Part> heaters = Enumerable.Range(0, q.Next(4)).Select(i => new AcidModel.Part { Takes = 300 + q.Next(1500), PerKg = 0.5 + q.NextDouble() * 2, Left = q.NextDouble() }).ToList();
                double kg = q.NextDouble() * jets.Count * 1.5, need = heaters.Sum(p => p.Takes) * q.NextDouble(), whole = jets.Sum(p => p.Takes);
                Func<List<AcidModel.Part>, List<AcidModel.Part>> copy = l => l.Select(p => new AcidModel.Part { Takes = p.Takes, PerKg = p.PerKg, Left = p.Left, Hot = p.Hot }).ToList();
                List<AcidModel.Part> j1 = copy(jets), h1 = copy(heaters);
                bool end = AcidModel.Burn(kg, j1, h1, need, how), ended = false;
                List<AcidModel.Part> j2 = copy(jets), h2 = copy(heaters);
                const int Steps = 4000;
                for (int i = 0; i < Steps && !ended; i++)
                {
                    // As the game does it: a broken jet is gone by the next step; an order draws less gas for it, a trip the same.
                    List<AcidModel.Part> js = j2.Where(p => p.Left > 0.0).ToList(), hs = h2.Where(p => p.Left > 0.0).ToList();
                    if (js.Count == 0) break;
                    ended = AcidModel.Burn(kg / Steps * (how == AcidModel.Flown.Trip ? 1.0 : js.Sum(p => p.Takes) / whole), js, hs, need, how);
                }
                off = Math.Max(off, j1.Concat(h1).Zip(j2.Concat(h2), (a, b) => Math.Abs(a.Left - b.Left)).Max());
                if (end != ended) odd++;
                if (j1.Any(p => p.Left == 0.0) && j1.Any(p => p.Left > 0.0)) some++;
                if (j1.Concat(h1).Any(p => p.Left < 0.0 || p.Used < 0.0 || p.Broke != (p.Left == 0.0))) odd++;
            }
            True(how + ": 400 ships at random, one step against 4,000: the same to " + (100 * off).ToString("0.0") + "% of a life; in " + some + " of them some jets broke and some did not", odd <= 1 && off < 0.02 && some > 60);
        }

        Console.WriteLine("How long the jets last on raw Long Beach gas, 0.79% acid (1,000 fleets, each jet by an id at random)");
        const double raw = 0.0035 * 0.0980785 / (0.9616 * 0.04401 + 0.0349 * 0.0280134 + 0.0035 * 0.0980785);
        Func<double[], double[]> fleet = strong =>
        {
            // kg to the first, half, the last; s to each; s between the first and the last
            double[] due = strong.Select(s => 0.65 / raw / JetStream.Rate / AcidModel.Luck(id())).ToArray(), sorted = due.OrderBy(d => d).ToArray();
            Func<double, double> kg = t => due.Select((d, i) => JetStream.Rate * strong[i] * Math.Min(d, t)).Sum();
            double a = sorted[0], b = sorted[(strong.Length + 1) / 2 - 1], c = sorted.Last();
            return new[] { kg(a), kg(b), kg(c), a, b, c, c - a, kg(a / 3), a / 3 };
        };
        foreach (KeyValuePair<string, double[]> ship in new Dictionary<string, double[]> {
            { "Halberd (24.8 t dry, 70.0 t wet), 12 S-Lifts", Enumerable.Repeat(1.0, 12).ToArray() },
            { "RF-72m (65.5 t dry, 123.6 t wet), 4 S-Lifts and 4 CL-03", Enumerable.Repeat(1.0, 4).Concat(Enumerable.Repeat(1.75, 4)).ToArray() },
            { "Argute Rapid Courier (7.2 t dry and wet), 4 S-Lifts and 16 Washburnes", Enumerable.Repeat(1.0, 4).Concat(Enumerable.Repeat(1.5, 16)).ToArray() },
            { "two S-Lifts", new[] { 1.0, 1.0 } }, { "three", new[] { 1.0, 1.0, 1.0 } }, { "four", new[] { 1.0, 1.0, 1.0, 1.0 } } })
        {
            double[][] fleets = Enumerable.Range(0, 1000).Select(i => fleet(ship.Value)).ToArray();
            Func<int, double, double> at = (k, share) => fleets.Select(f => f[k]).OrderBy(x => x).ElementAt((int)(share * 999));
            Func<int, string> say = k => at(k, 0.5).ToString("#,0") + " (" + at(k, 0.1).ToString("#,0") + "-" + at(k, 0.9).ToString("#,0") + ")";
            Console.WriteLine("       " + ship.Key + ": warned at " + say(7) + " kg, " + say(8) + " s; kg to the first " + say(0) + ", half " + say(1) + ", last " + say(2) + "; s " + say(3) + ", " + say(4) + ", " + say(5) + "; all within 10 s of each other: " + (fleets.Count(f => f[6] < 10.0) / 10.0).ToString("0.0") + "%, 30 s: " + (fleets.Count(f => f[6] < 30.0) / 10.0).ToString("0.0") + "%");
            if (ship.Value.Length == 12) True("    the Halberd's first jet goes at about 700 kg", Math.Abs(at(0, 0.5) - 700) < 25);
        }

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
