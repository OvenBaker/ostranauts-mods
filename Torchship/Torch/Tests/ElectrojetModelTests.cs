// The electrojets' pure model (Torchship/Torch/ElectrojetModel.cs). Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using Torchship;

internal static partial class TorchTests
{
    private static void ElectrojetChecks()
    {
        Console.WriteLine("Electrojets: the power from the exhaust factor");
        Func<double, double, bool> near = (a, b) => Math.Abs(a - b) < 0.05;
        Func<string, ElectrojetModel.Head> of = k => Array.Find(ElectrojetModel.Ours, h => h.Key == "Electrojet" + k);
        True("Chimera 228.1, compact 138.6, standard 277.3, large 686.3 kW at full thrust", near(ElectrojetModel.Chimera.Power, 228.1) && near(of("Compact").Power, 138.65) && near(of("Std").Power, 277.3) && near(of("Large").Power, 686.3));
        Func<double, double, ElectrojetModel.Head> head = (hot, cold) => new ElectrojetModel.Head("", "", "", "", 1.0, hot, cold, 0, 0, 0, 0);
        ElectrojetModel.Head twice = head(2.0, 1.0), plain = head(1.0, 1.0);
        True("a head's power follows its factor: at 2.0 three times the gas's own 305 kJ/kg, at 1.0 nothing", Math.Abs(twice.Energy(3600.0) - 3 * 1.04 * 293.0) < 1e-9 && plain.Power == 0.0);
        True("  a head that is better cold too needs less: 1.8 over 0.9 is the same twice", Math.Abs(head(1.8, 0.9).Power - twice.Power) < 1e-9);
        True("the energy goes by the kilogram", Math.Abs(twice.Energy(7.0) - 7.0 * twice.Energy(1.0)) < 1e-12);

        Console.WriteLine("Electrojets: what they may draw on");
        True("a battery lends all but its last tenth, a producer all it has", ElectrojetModel.Lends(80.96, 80.96, false) == 80.96 - 8.096 && ElectrojetModel.Lends(8.0, 80.96, false) == 0.0 && ElectrojetModel.Lends(0.004, 0.0, true) == 0.004);
        double second = 277.3 / 3600.0;
        True("a cold heater wants five seconds of power, a hot one stays for one", !ElectrojetModel.On(false, 4.9 * second, 277.3) && ElectrojetModel.On(false, 5.1 * second, 277.3) && ElectrojetModel.On(true, 1.1 * second, 277.3) && !ElectrojetModel.On(true, 0.9 * second, 277.3));
        True("with nothing to draw on it is off either way", !ElectrojetModel.On(true, 0.0, 277.3) && !ElectrojetModel.On(false, 0.0, 277.3));

        Console.WriteLine("Electrojets: heaters shared by the ship");
        True("300 kW is all that jets of 200 or 300 take, and three quarters of what those of 400 do", ElectrojetModel.Share(300, 200) == 1 && ElectrojetModel.Share(300, 300) == 1 && ElectrojetModel.Share(300, 400) == 0.75 && ElectrojetModel.Share(0, 400) == 0 && ElectrojetModel.Share(300, 0) == 0);
        True("  as a percentage it is rounded down: 100 is enough and nothing less is", ElectrojetModel.Percent(1) == "100%" && ElectrojetModel.Percent(0.9999) == "99%" && ElectrojetModel.Percent(0.75) == "75%" && ElectrojetModel.Percent(0.29) == "29%" && ElectrojetModel.Percent(0) == "0%");
        Func<string, ElectrojetModel.Heater> heater = k => Array.Find(ElectrojetModel.Heaters, x => x.Key == k);
        True("  the units have heat for two and four of the sample fed head, the intake for one", ElectrojetModel.Share(heater("ElectrojetHeater").Kw, 2 * of("Fed").Power) == 1 && ElectrojetModel.Share(heater("ElectrojetHeaterLarge").Kw, 4 * of("Fed").Power) == 1 && ElectrojetModel.Share(heater("ElectrojetIntake").Kw, of("Fed").Power) == 1);
        ElectrojetModel.Head fed = head(1.6, 1.0);
        True("none leaves a head at its cold factor and all of it at its hot one", ElectrojetModel.Factor(fed, 0) == 1.0 && Math.Abs(ElectrojetModel.Factor(fed, 1) - 1.6) < 1e-12);
        bool energy = true, back = true;
        for (double s = 0.0; s <= 1.0; s += 0.05)
        {
            double f = ElectrojetModel.Factor(fed, s);
            energy &= Math.Abs(1.04 * 293.0 * (f * f - 1.0) - s * fed.Energy(3600.0)) < 1e-9;         // the kilojoules in a kilogram, from the speed it leaves at
            back &= Math.Abs(ElectrojetModel.ShareFor(fed, f) - s) < 1e-12;
        }
        True("at any share the gas carries that share of the energy, no more: half the heat gives 1.334, not 1.3", energy && Math.Abs(ElectrojetModel.Factor(fed, 0.5) - 1.33417) < 1e-5);
        True("  and the share can be had back from the factor", back);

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
