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
        Func<string, ElectrojetModel.Head> of = k => Array.Find(ElectrojetModel.Ours, h => h.Key == "Electrojet" + k);
        ElectrojetModel.Head old = ElectrojetModel.Chimera;
        True("the Chimera: 228.1 kW at full thrust, 1.35, no more than that and no hot gas", near(old.Power, 228.1) && Math.Abs(old.Alone - 1.35) < 1e-9 && old.Need == old.Power && !old.Takes);
        True("alone: compact 140, standard 280, large 690 kW, for 1.50, 1.50 and 1.75, where the large one draws no more than it can stand", of("Compact").Power == 140 && of("Std").Power == 280 && near(of("Large").Power, 1.5 * 0.728 * 1.04 * 293 * (1.75 * 1.75 - 1)) && Math.Abs(of("Compact").Alone - 1.504) < 1e-3 && Math.Abs(of("Std").Alone - 1.504) < 1e-3 && Math.Abs(of("Large").Alone - 1.75) < 1e-9);
        True("  each takes hot gas; without a heater of its own it is cold alone", Array.TrueForAll(ElectrojetModel.Ours, h => h.Takes && (h.Own == 0 ? h.Alone == 1.0 : h.Hottest >= h.Alone)));
        ElectrojetModel.Head jet = Array.Find(ElectrojetModel.Ours, h => h.Key == "PeroxideJet");
        True("the peroxide jet: strength 1, no heater, needs no power, and the only one that stands all of peroxide's heat", jet.Strength == 1 && jet.Own == 0 && !jet.Wired && jet.Hottest == JetStream.Peroxided && Array.TrueForAll(ElectrojetModel.Ours, h => h == jet || h.Hottest <= 1.75 && h.Wired));
        True("heat and factor are each other the other way round, 305 kJ/kg to the first unit of factor squared", Math.Abs(JetStream.Heat(Math.Sqrt(2)) - 304.72) < 1e-9 && Math.Abs(JetStream.Factor(JetStream.Heat(1.6)) - 1.6) < 1e-12 && JetStream.Heat(1) == 0);

        Console.WriteLine("Electrojets: what they may draw on");
        True("a battery lends all but its last tenth, a producer all it has", ElectrojetModel.Lends(80.96, 80.96, false) == 80.96 - 8.096 && ElectrojetModel.Lends(8.0, 80.96, false) == 0.0 && ElectrojetModel.Lends(0.004, 0.0, true) == 0.004);
        double second = 277.3 / 3600.0;
        True("a cold heater wants five seconds of power, a hot one stays for one", !ElectrojetModel.On(false, 4.9 * second, 277.3) && ElectrojetModel.On(false, 5.1 * second, 277.3) && ElectrojetModel.On(true, 1.1 * second, 277.3) && !ElectrojetModel.On(true, 0.9 * second, 277.3));
        True("with nothing to draw on it is off either way", !ElectrojetModel.On(true, 0.0, 277.3) && !ElectrojetModel.On(false, 0.0, 277.3));

        True("as a percentage heat is rounded down: 100 is enough and nothing less is", ElectrojetModel.Percent(1) == "100%" && ElectrojetModel.Percent(0.9999) == "99%" && ElectrojetModel.Percent(0.75) == "75%" && ElectrojetModel.Percent(0.29) == "29%" && ElectrojetModel.Percent(0) == "0%");
        Func<string, ElectrojetModel.Heater> heater = k => Array.Find(ElectrojetModel.Heaters, x => x.Key == k);
        True("the units have heat for two and four of the sample fed head at full thrust, the intake for one", heater("ElectrojetHeater").Kw > 2 * of("Fed").Need && heater("ElectrojetHeaterLarge").Kw > 4 * of("Fed").Need && heater("ElectrojetIntake").Kw > of("Fed").Need && heater("ElectrojetHeaterLarge").Kw < 5 * of("Fed").Need);

        Console.WriteLine("The gas stream: heaters");
        const double unit = 1.04 * 293.0, rate = 0.728;
        Func<double, double, double, JetStream.Jet> hot = (strong, own, most) => new JetStream.Jet { Strength = strong, Cold = 1.0, Own = own, Limit = JetStream.Heat(most), Takes = true };
        Func<double, double, JetStream.Jet> cold1 = (strong, factor) => new JetStream.Jet { Strength = strong, Cold = factor };
        Func<double, JetStream.Jet[], JetStream> on = (kw, jets) => new JetStream { Jets = jets, Kw = kw, Gas = 1000 };
        Func<double, double> at = heat => Math.Sqrt(1.0 + heat / unit);
        JetStream.Fired f = on(350, new[] { hot(1, 0, 1.6), hot(1, 0, 1.6) }).Full();
        True("350 kW over two jets of strength 1: the kilowatts over the kilograms a second", near(f.Common, 350) && Math.Abs(f.Factors[0] - at(350 / (2 * rate))) < 1e-5);
        JetStream few = on(350, new[] { hot(1, 0, 1.6), hot(1, 0, 1.6) });
        JetStream.Fired gentle = few.Burn(0.4 * 2 * rate, 1), three = few.Burn(3 * 2 * rate, 1);
        True("  two fifths of the thrust: fully hot, and only what that takes is drawn", Math.Abs(gentle.Factors[0] - 1.6) < 1e-5 && near(gentle.Common, 0.8 * rate * unit * 1.56));
        True("  forward, sideways and turning at once: the same 350 kW, and a cooler stream", near(three.Common, 350) && Math.Abs(three.Factors[1] - at(350 / (6 * rate))) < 1e-5);
        f = on(0, new[] { hot(1.25, 1.25 * 183, 1.35) }).Burn(3 * 1.25 * rate, 1);
        True("  a jet's own heater is a real limit too: 1.35 on one axis, 1.129 on three", Math.Abs(f.Factors[0] - 1.129) < 1e-3 && near(f.Own[0], 1.25 * 183));
        f = on(1000, new[] { hot(1, 0, 1.6), hot(1, 0, 1.2), cold1(1, 0.9) }).Full();
        True("a jet at its limit takes no more and leaves the rest to the others; one that takes no hot gas gets none", Math.Abs(f.Factors[1] - 1.2) < 1e-5 && Math.Abs(f.Factors[0] - 1.6) < 1e-5 && f.Factors[2] == 0.9 && near(f.Common, rate * unit * (1.56 + 0.44)));
        f = on(300, new[] { hot(1, 0, 1.6), hot(1, 0, 1.2), cold1(1, 0.9) }).Full();
        True("  with too little for both, the rest goes to the one that can stand it", Math.Abs(f.Factors[1] - 1.2) < 1e-5 && near(f.Common, 300) && Math.Abs(unit * rate * (f.Factors[0] * f.Factors[0] - 1) - (300 - unit * rate * 0.44)) < 1e-5);
        double second1 = rate * unit * 1.56;
        f = on(second1, new[] { hot(1, 183, 1.75) }).Full();
        True("the author's example: gas at 1.6 into a jet with a 1.35 heater and a limit of 1.75 is 1.75, 9% better", Math.Abs(f.Factors[0] - 1.75) < 1e-5 && Math.Abs(f.Factors[0] / 1.6 - 1.094) < 1e-3 && f.Own[0] < 183);
        f = on(100, new[] { hot(1, 183, 1.75) }).Full();
        True("  under the limit the two heats add up", Math.Abs(f.Factors[0] - at(283 / rate)) < 1e-5 && near(f.Own[0], 183));

        Console.WriteLine("The gas stream: peroxide");
        Func<double, double, double, JetStream.Jet[], JetStream> with = (gas, peroxide, flow, jets) => new JetStream { Jets = jets, Gas = gas, Peroxide = peroxide, Flow = flow * rate };
        f = with(100, 100, 2, new[] { hot(2, 0, 1.9) }).Full();
        True("an intake for strength 2 and jets of 2: all peroxide, 1.8, no gas and no power", f.Gas == 0 && near(f.Peroxide, 2 * rate) && Math.Abs(f.Factors[0] - 1.8) < 1e-5 && f.Common == 0);
        f = with(100, 100, 2, new[] { hot(2, 0, 1.6) }).Full();
        True("  a jet that stands 1.6 is 1.6", Math.Abs(f.Factors[0] - 1.6) < 1e-5);
        f = with(100, 100, 2, new[] { hot(4, 0, 1.9), cold1(1, 1) }).Full();
        True("  jets of 4 and a stock one: half and half, the heat of one in the mass of both; the stock one has gas alone", near(f.Peroxide, 2 * rate) && near(f.Gas, 3 * rate) && Math.Abs(f.Factors[0] - at(unit * 2.24 / 2)) < 1e-5 && f.Factors[1] == 1);
        JetStream both = with(100, 100, 2, new[] { hot(4, 0, 1.9) }); both.Kw = 500; f = both.Full();
        True("  heaters top the mixture up", Math.Abs(f.Factors[0] - at(unit * 1.12 + 500 / (4 * rate))) < 1e-5 && near(f.Common, 500));
        JetStream alone = with(0, 100, 2, new[] { hot(4, 0, 1.9), cold1(1, 1) });
        True("no gas: what the intake can feed, strength 2 of 5, at 1.8", Math.Abs(alone.Strength - 2) < 1e-5 && Math.Abs(alone.Exhaust - 1.8) < 1e-5);
        f = alone.Burn(3 * 2 * rate, 1);
        True("  and on three axes no more flows than that", near(f.Peroxide, 2 * rate) && f.Gas == 0);
        JetStream stock = with(100, 100, 2, new[] { cold1(1, 1), cold1(1.75, 1.25) });
        True("only stock jets: peroxide is no propellant, and nothing burns it", stock.Fuel == 100 && stock.Full().Peroxide == 0 && Math.Abs(stock.Push - 100 * (1 + 1.75 * 1.25) / 2.75) < 1e-5);
        True("  and with the gas gone they have nothing, at the strength the game shows for dry tanks", with(0, 100, 2, new[] { cold1(1, 1) }).Burn(1, 1).Kg == 0 && with(0, 100, 2, new[] { cold1(1, 1) }).Strength == 1);

        // Burnt bit by bit, any ship gives what was said at the start; and no heat comes from nowhere.
        System.Random r = new System.Random(5); double worst = 0.0, off = 0.0;
        for (int n = 0; n < 300; n++)
        {
            List<JetStream.Jet> jets = new List<JetStream.Jet>();
            for (int i = 1 + r.Next(3); i > 0; i--) jets.Add(hot(0.5 + r.Next(3) * 0.5, r.Next(2) * 280, 1.5 + 0.1 * r.Next(5)));
            for (int i = r.Next(3); i > 0; i--) jets.Add(cold1(1 + r.Next(3) * 0.25, 0.9 + 0.1 * r.Next(4)));
            JetStream s = with(r.Next(4) == 0 ? 0 : 5 + r.NextDouble() * 50, r.Next(4) == 0 ? 0 : 5 + r.NextDouble() * 50, 2 * r.Next(3), jets.ToArray()); s.Kw = r.Next(4) * 350;
            double said = s.Push, came = 0.0;
            for (int k = 0; k < 9000; k++) { f = s.Burn(rate * s.Strength * 0.05, 0.05); if (!(f.Kg > 0)) break; came += f.Push; s.Gas -= f.Gas; s.Peroxide -= f.Peroxide; }
            if (said > 0) worst = Math.Max(worst, Math.Abs(came - said) / said);
            s.Gas = 1000; s.Peroxide = 1000;
            double much = 0.1 + 3 * r.NextDouble(), had = 0.0, given;
            f = s.Burn(rate * s.Strength * much, 1);
            given = f.Common + f.Peroxide * unit * 2.24;
            for (int i = 0; i < jets.Count; i++) { given += f.Own[i]; double x = f.Factors[i] / jets[i].Cold; had += f.Each[i] * unit * (x * x - 1); }
            off = Math.Max(off, had - given);
        }
        True("300 ships burnt to the last drop give what was said at the start (worst " + (100 * worst).ToString("0.00") + "%)", worst < 0.01);
        True("  and at any thrust their gas has no more heat than was given", off < 1e-5);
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
