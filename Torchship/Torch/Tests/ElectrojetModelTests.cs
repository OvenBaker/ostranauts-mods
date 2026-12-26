// The electrojets' pure models (Torchship/Torch/ElectrojetModel.cs, JetStream.cs). Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using Torchship;

internal static partial class TorchTests
{
    private static void ElectrojetChecks()
    {
        Console.WriteLine("Electrojets: the table");
        Func<double, double, bool> near = (a, b) => Math.Abs(a - b) < 0.05;
        Func<string, ElectrojetModel.Head> of = k => Array.Find(ElectrojetModel.Ours, h => h.Key == k);
        ElectrojetModel.Head old = ElectrojetModel.Chimera;
        True("the Chimera: 228.1 kW at full thrust for 1.35, a hundredth of it over for the room, and no hot gas", near(old.Power, 228.1) && old.Own == 1.35 && old.Leak == 0.01 && !old.Takes);
        double[] draws = { 340.7, 340.7, 519.1, 415.9, 415.9, 821.1 }; string[] keys = { "SaettaNeedle", "SaettaSpike", "Serenade", "Nue", "NuePro", "Shire" };
        True("alone: the Saettas 341 kW each, Serenade 519, Nue 416, Nue Pro the same for its 1.65, Shire 821", Array.TrueForAll(keys, k => near(of(k).Power, draws[Array.IndexOf(keys, k)])) && Math.Abs(of("NuePro").Alone - 1.65) < 1e-12 && of("Nue").Alone == 1.5);
        True("  the Serenade alone has a second mode: 1.75 for 686 kW, leaking a hundredth", Array.TrueForAll(ElectrojetModel.Ours, h => h.Hard == (h.Key == "Serenade" ? JetStream.Limit : 0) && h.HardLeak == (h.Key == "Serenade" ? 0.01 : 0)) && near(of("Serenade").Kw(1.75), 686.3));
        ElectrojetModel.Head jet = of("PeroxideJet");
        True("  each takes hot gas; the Cob has strength 1.75 and needs no power; the Jiko wants 458 kW of heaters, the Cob 801", Array.TrueForAll(ElectrojetModel.Ours, h => h.Takes && h.Wired == (h != jet)) && jet.Strength == 1.75 && jet.Own == 1 && near(of("Jiko").Need, 457.5) && near(jet.Need, 800.7));
        True("  no heater leaks less than a third of a percent, and no jet has one that takes its gas past 1.75", Array.TrueForAll(ElectrojetModel.Ours, h => (h.Own > 1 ? h.Leak >= 0.0033 : h.Leak == 0) && h.Own <= JetStream.Limit) && Array.TrueForAll(ElectrojetModel.Heaters, h => h.Leak >= 0.0033));
        True("  the two Saettas name each other, are alike in every figure, and nobody else has a pair; the Nue Pro alone has a gain", of("SaettaNeedle").Twin == "SaettaSpike" && of("SaettaSpike").Twin == "SaettaNeedle" && of("SaettaNeedle").Power == of("SaettaSpike").Power && of("SaettaNeedle").Price == of("SaettaSpike").Price && Array.TrueForAll(ElectrojetModel.Ours, h => (h.Twin != null) == h.Key.StartsWith("Saetta", StringComparison.Ordinal) && h.Gain == (h.Key == "NuePro" ? 1.1 : 1.0)));
        True("  every shape is square-cornered, with its socket and its working tile where they can be", Array.TrueForAll(ElectrojetModel.Ours, h => Array.TrueForAll(h.Rows, row => row.Length == h.Rows[0].Length) && (h.Socket == null || h.Rows[h.Socket[1]][h.Socket[0]] == 'r') && (h.Work[1] == h.Rows.Length || h.Rows[h.Work[1]][h.Work[0]] == '.')));
        True("heat and factor are each other the other way round, 305 kJ/kg to the first unit of factor squared", Math.Abs(JetStream.Heat(Math.Sqrt(2)) - 304.72) < 1e-9 && Math.Abs(JetStream.Factor(JetStream.Heat(1.6)) - 1.6) < 1e-12 && JetStream.Heat(1) == 0);

        Console.WriteLine("Electrojets: what they may draw on");
        True("a battery lends all but its last tenth, a producer all it has", ElectrojetModel.Lends(80.96, 80.96, false) == 80.96 - 8.096 && ElectrojetModel.Lends(8.0, 80.96, false) == 0.0 && ElectrojetModel.Lends(0.004, 0.0, true) == 0.004);
        double second = 277.3 / 3600.0;
        True("a cold heater wants five seconds of power, a hot one stays for one", !ElectrojetModel.On(false, 4.9 * second, 277.3) && ElectrojetModel.On(false, 5.1 * second, 277.3) && ElectrojetModel.On(true, 1.1 * second, 277.3) && !ElectrojetModel.On(true, 0.9 * second, 277.3));
        True("with nothing to draw on it is off either way", !ElectrojetModel.On(true, 0.0, 277.3) && !ElectrojetModel.On(false, 0.0, 277.3));

        True("the gas is shown rounded down: 1.75 is enough and nothing less is", ElectrojetModel.Gas(1.75) == "jet gas x1.75" && ElectrojetModel.Gas(1.7499) == "jet gas x1.74" && ElectrojetModel.Gas(1) == "jet gas x1.00" && ElectrojetModel.Gas(Math.Sqrt(3.24)) == "jet gas x1.80");
        True("the standing heaters: every shape square-cornered, power on a solid tile, bottles on open ones, and only the two intakes have any", Array.TrueForAll(ElectrojetModel.Heaters, h => Array.TrueForAll(h.Rows, row => row.Length == h.Rows[0].Length) && h.Rows[h.Socket[1]][h.Socket[0]] == 'r' && Array.TrueForAll(h.Bottles, b => h.Rows[b[1]][b[0]] == '.') && h.Bottles.Length == (h.Key == "HeaterOrochi" ? 3 : h.Key == "HeaterCompressore" ? 1 : 0)));

        Console.WriteLine("The gas stream: heaters");
        const double unit = 1.04 * 293.0, rate = 0.728;
        Func<double, double, JetStream.Jet> hot = (strong, own) => new JetStream.Jet { Strength = strong, Cold = 1.0, Own = own, Gain = 1.0, Takes = true };
        Func<double, double, JetStream.Jet> cold1 = (strong, factor) => new JetStream.Jet { Strength = strong, Cold = factor, Gain = 1.0 };
        Func<double, JetStream.Jet[], JetStream> on = (kw, jets) => new JetStream { Jets = jets, Kw = kw, Gas = 1000 };
        Func<double, double> at = heat => Math.Sqrt(1.0 + heat / unit);
        JetStream few = on(350, new[] { hot(1, 1), hot(1, 1), cold1(1, 0.9) });
        JetStream.Fired f = few.Full();
        True("350 kW over two jets of strength 1: the kilowatts over the kilograms a second; one that takes no hot gas gets none", near(f.Common, 350) && Math.Abs(f.Factors[0] - at(350 / (2 * rate))) < 1e-5 && f.Factors[2] == 0.9);
        JetStream.Fired gentle = few.Burn(0.4 * 3 * rate), three = few.Burn(3 * 3 * rate);
        True("  as hot at two fifths of the thrust, and forward, sideways and turning at once: two fifths of the heat, and three times", gentle.Factors[0] == f.Factors[0] && three.Factors[0] == f.Factors[0] && near(gentle.Common, 0.4 * 350) && near(three.Common, 3 * 350));
        f = on(1400, new[] { hot(1, 1) }).Full();
        True("more heaters than the jets need: 1.75 and no more, and only that is drawn", Math.Abs(f.Factors[0] - 1.75) < 1e-9 && near(f.Common, of("Jiko").Need));
        JetStream chimera = on(1400, new[] { new JetStream.Jet { Strength = 1.25, Cold = 1.0, Own = 1.35, Gain = 1.0 } });
        f = chimera.Burn(3 * 1.25 * rate);
        True("the Chimera: 1.35 on three axes too, for three times the power, and nothing from the ship's heaters", Math.Abs(f.Factors[0] - 1.35) < 1e-12 && near(f.Own[0], 3 * old.Power) && f.Common == 0);
        Func<double, double, JetStream.Fired> both1 = (kw, own) => on(kw, new[] { hot(1, own) }).Full();
        f = both1(100, 1.5);
        True("a jet with a heater of its own on 100 kW of the ship's: the two add up, " + f.Factors[0].ToString("0.000"), Math.Abs(f.Factors[0] - at(100 / rate + unit * 1.25)) < 1e-5 && near(f.Common, 100) && near(f.Own[0], rate * unit * 1.25));
        f = both1(250, 1.5);
        True("  on 250 kW they reach the limit, and its own draws only what is missing", Math.Abs(f.Factors[0] - 1.75) < 1e-9 && near(f.Common, 250) && near(f.Common + f.Own[0], of("Jiko").Need));
        f = both1(1400, 1.5);
        True("  where the gas comes at the limit its own draws nothing; without power for its own: the gas as it comes", Math.Abs(f.Factors[0] - 1.75) < 1e-9 && Math.Abs(f.Own[0]) < 1e-9 && Math.Abs(both1(100, 1).Factors[0] - at(100 / rate)) < 1e-5);

        Func<double, double, double, JetStream.Jet> more = (own, gain, strong) => new JetStream.Jet { Strength = strong, Cold = 1.0, Own = own, Gain = gain, Takes = true };
        f = on(0, new[] { more(1.4, 1.05, 1.6), more(1.4, 1, 1.6), more(1.5, 1.1, 1.5) }).Full();
        True("a nozzle's gain comes on top and costs nothing: 1.47 beside a Saetta's 1.4, 1.65 for a Nue Pro", Math.Abs(f.Factors[0] - 1.47) < 1e-9 && Math.Abs(f.Factors[1] - 1.4) < 1e-9 && Math.Abs(f.Factors[2] - 1.65) < 1e-9 && Math.Abs(f.Own[0] - f.Own[1]) < 1e-9 && near(f.Own[2], of("NuePro").Power));
        f = on(5000, new[] { more(1.4, 1.05, 1.6), more(1.5, 1.1, 1.5) }).Full();
        True("  on gas at the limit: 1.8375 and 1.925, and the stream itself is still 1.75", Math.Abs(f.Factors[0] - 1.8375) < 1e-9 && Math.Abs(f.Factors[1] - 1.925) < 1e-9 && Math.Abs(f.Arrives - 1.75) < 1e-9);
        True("  cold gas has it too", Math.Abs(on(0, new[] { more(1, 1.1, 1) }).Full().Factors[0] - 1.1) < 1e-9);

        Console.WriteLine("The gas stream: peroxide");
        Func<double, double, double, JetStream.Jet[], JetStream> with = (gas, peroxide, flow, jets) => new JetStream { Jets = jets, Gas = gas, Peroxide = peroxide, Flow = flow * rate };
        f = with(100, 100, 2, new[] { hot(2, 1) }).Full();
        True("an intake for strength 2 and jets of 2: all peroxide, 1.8, no gas and no power", f.Gas == 0 && near(f.Peroxide, 2 * rate) && Math.Abs(f.Factors[0] - 1.8) < 1e-5 && f.Common == 0);
        f = with(100, 100, 2, new[] { hot(2, 1.5) }).Full();
        True("  a jet with a heater of its own gets no more out of it, and draws nothing; a gain still comes on top", Math.Abs(f.Factors[0] - 1.8) < 1e-9 && f.Own[0] == 0.0 && Math.Abs(with(100, 100, 2, new[] { more(1.5, 1.1, 2) }).Full().Factors[0] - 1.98) < 1e-9);
        f = with(100, 100, 2, new[] { hot(4, 1), cold1(1, 1) }).Full();
        True("  jets of 4 and a stock one: half and half, the heat of one in the mass of both; the stock one has gas alone", near(f.Peroxide, 2 * rate) && near(f.Gas, 3 * rate) && Math.Abs(f.Factors[0] - at(unit * 2.24 / 2)) < 1e-5 && f.Factors[1] == 1);
        JetStream both = with(100, 100, 2, new[] { hot(4, 1) }); both.Kw = 500; f = both.Full();
        True("  500 kW go into the ordinary half of it and leave the peroxide's as it is", Math.Abs(f.Factors[0] - at(unit * 1.12 + 500 / (4 * rate))) < 1e-5 && near(f.Common, 500));
        both.Kw = 5000; f = both.Full();
        True("  any number of heaters: that half at 1.75, which is " + f.Factors[0].ToString("0.000") + " for the whole", Math.Abs(f.Factors[0] - at(unit * (1.12 + 2.0625 / 2))) < 1e-9 && near(f.Common, 2 * rate * unit * 2.0625));
        True("  a jet's own heater adds nothing to a mixture that is past the limit, and only what is missing to one below it", Math.Abs(with(100, 100, 2, new[] { hot(2.1, 1.5) }).Full().Own[0]) < 1e-9 && Math.Abs(with(100, 100, 2, new[] { hot(3, 1.6) }).Full().Factors[0] - 1.75) < 1e-9);
        True("  and it is the same on three axes: all of it three times over", both.Burn(3 * 4 * rate).Factors[0] == f.Factors[0] && near(both.Burn(3 * 4 * rate).Peroxide, 3 * 2 * rate));
        JetStream alone = with(0, 100, 2, new[] { hot(4, 1), cold1(1, 1) });
        True("no gas: what the intake can feed, strength 2 of 5, at 1.8", Math.Abs(alone.Strength - 2) < 1e-5 && Math.Abs(alone.Exhaust - 1.8) < 1e-5);
        f = alone.Burn(3 * 2 * rate);
        True("  and on three axes three times that", near(f.Peroxide, 3 * 2 * rate) && f.Gas == 0 && Math.Abs(f.Factors[0] - 1.8) < 1e-9);
        JetStream stock = with(100, 100, 2, new[] { cold1(1, 1), cold1(1.75, 1.25) });
        True("only stock jets: peroxide is no propellant, and nothing burns it", stock.Fuel == 100 && stock.Full().Peroxide == 0 && Math.Abs(stock.Push - 100 * (1 + 1.75 * 1.25) / 2.75) < 1e-5);
        True("  and with the gas gone they have nothing, at the strength the game shows for dry tanks", with(0, 100, 2, new[] { cold1(1, 1) }).Burn(1).Kg == 0 && with(0, 100, 2, new[] { cold1(1, 1) }).Strength == 1);

        // Burnt bit by bit, any ship gives what was said at the start; and no heat comes from nowhere.
        System.Random r = new System.Random(5); double worst = 0.0, off = 0.0;
        for (int n = 0; n < 300; n++)
        {
            List<JetStream.Jet> jets = new List<JetStream.Jet>();
            for (int i = 1 + r.Next(3); i > 0; i--) jets.Add(hot(0.5 + r.Next(3) * 0.5, 1 + 0.25 * r.Next(4)));
            for (int i = r.Next(3); i > 0; i--) jets.Add(cold1(1 + r.Next(3) * 0.25, 0.9 + 0.1 * r.Next(4)));
            JetStream s = with(r.Next(4) == 0 ? 0 : 5 + r.NextDouble() * 50, r.Next(4) == 0 ? 0 : 5 + r.NextDouble() * 50, 2 * r.Next(3), jets.ToArray()); s.Kw = r.Next(4) * 350;
            double said = s.Push, came = 0.0;
            for (int k = 0; k < 9000; k++) { f = s.Burn(rate * s.Strength * 0.05); if (!(f.Kg > 0)) break; came += f.Push; s.Gas -= f.Gas; s.Peroxide -= f.Peroxide; }
            if (said > 0) worst = Math.Max(worst, Math.Abs(came - said) / said);
            s.Gas = 1000; s.Peroxide = 1000;
            double much = 0.1 + 3 * r.NextDouble(), had = 0.0, given;
            f = s.Burn(rate * s.Strength * much);
            given = f.Common + f.Peroxide * unit * 2.24;
            for (int i = 0; i < jets.Count; i++) { given += f.Own[i]; double x = f.Factors[i] / jets[i].Cold; had += f.Each[i] * unit * (x * x - 1); }
            off = Math.Max(off, Math.Abs(had - given));
        }
        True("300 ships burnt to the last drop give what was said at the start (worst " + (100 * worst).ToString("0.00") + "%)", worst < 0.01);
        True("  and at any thrust their gas has the heat that was given, no more and no less", off < 1e-6);
        f = both.Spend(40);
        True("taken out of the tanks at once: both kinds, as they burn", near(f.Gas, 20) && near(f.Peroxide, 20));
        True("the game's plain mean where no jet is ours", Math.Abs(new JetStream { Plain = true, Gas = 10, Jets = new[] { cold1(1, 1), cold1(3, 1.5) } }.Exhaust - 1.25) < 1e-12);

        Console.WriteLine("Electrojets: a long step's heat, shared with the walls");
        const double air = 2657, walls = 190000, film = 102;
        Func<double, double, double, double> to = (joules, above, seconds) => ElectrojetModel.ToWalls(joules, above, air, walls, film, seconds);
        double inAir = 0.0, inWalls = 0.0; const int parts = 200000;
        for (int n = 0; n < parts; n++) { inAir += 1000.0 * 60 / parts / air; double q = film * (inAir - inWalls) * 60 / parts; inAir -= q / air; inWalls += q / walls; }
        True("60 s of 1 kW: as much in the walls as when it is given a moment at a time", Math.Abs(to(60000, 0, 60) / (inWalls * walls) - 1.0) < 1e-4);
        True("  nearly none of a frame's, nearly all but the air's share of a day's", to(1000.0 / 60, 0, 1.0 / 60) < 0.02 && Math.Abs(to(1e6, 0, 86400) / (1e6 * walls / (air + walls)) - 1.0) < 1e-3 && to(1000, 0, 0) == 0.0);
        True("  air that was warmer than the walls has evened out after a long gap", Math.Abs(10.0 - to(0, 10, 1000) * (1 / air + 1 / walls)) < 1e-6);
    }
}
