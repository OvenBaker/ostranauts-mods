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

        Console.WriteLine("Electrojets: heated at an intake");
        True("an intake with heat for 3 heats all of 2 and 3, and three quarters of 4; a second one the rest", ElectrojetModel.Share(3, 2) == 1 && ElectrojetModel.Share(3, 3) == 1 && ElectrojetModel.Share(3, 4) == 0.75 && ElectrojetModel.Share(6, 4) == 1 && ElectrojetModel.Share(3, 0) == 0);
        True("  so four heads at 1.6 fly at 1.45", Math.Abs(ElectrojetModel.Factor(head(1.6, 1.0), 0.75) - 1.45) < 1e-12);
        Func<double, double, double, ElectrojetModel.Pool> pool = (gas, strong, adds) => new ElectrojetModel.Pool { Gas = gas, Strength = strong, Adds = adds };
        // One hot head (1.6) and one plain jet (1.0), strength 1 each: a mean of 1.3 while the hot gas lasts, 1.0 after.
        True("what is left, burnt to the end: hot gas outlasting the rest, every kilogram at 1.3", Math.Abs(ElectrojetModel.Push(100, 1, 2, 1.3, pool(300, 1, 0.6)) - 400 * 1.3) < 1e-9);
        True("  the rest outlasting it: 200 kg at 1.3, then 200 at 1.0", Math.Abs(ElectrojetModel.Push(300, 1, 2, 1.3, pool(100, 1, 0.6)) - (200 * 1.3 + 200)) < 1e-9);
        True("  hot gas alone, and none at all", Math.Abs(ElectrojetModel.Push(0, 1, 2, 1.3, pool(100, 1, 0.6)) - 130) < 1e-9 && ElectrojetModel.Push(0, 1, 2, 1.3, pool(0, 1, 0.6)) == 0.0 && ElectrojetModel.Push(50, 2, 2, 1.0) == 50.0);
        // Any mix, against small steps.
        Random r = new Random(5); double worst = 0.0;
        for (int n = 0; n < 200; n++)
        {
            double open = r.Next(5) * 40, others = r.Next(3), a = 1 + r.Next(3) * 40, c = 1 + r.Next(3) * 40, all = others + 3, was = ElectrojetModel.Push(open, others, 6, 1.4, pool(a, 1, 0.6), pool(c, 2, 0.9)), sum = 0.0;
            while (open + a + c > 1e-6)
            {
                const double dt = 0.001; double f = 1.4, free = others, ta = 0, tc = 0;
                if (a > 1e-9) ta = Math.Min(a, dt); else { free += 1; f -= 0.1; }
                if (c > 1e-9) tc = Math.Min(c, 2 * dt); else { free += 2; f -= 0.15; }
                a -= ta; c -= tc; double want = free * dt, x = Math.Min(open, want); open -= x; want -= x; double got = ta + tc + x;
                x = Math.Min(a, want); a -= x; want -= x; got += x; x = Math.Min(c, want); c -= x; got += x;
                sum += got * f;
            }
            worst = Math.Max(worst, Math.Abs(sum - was) / was);
        }
        True("  200 mixtures with two kinds of hot intake, flown in small steps, give the same (worst " + worst.ToString("0.00000") + ")", worst < 1e-3);
    }
}
