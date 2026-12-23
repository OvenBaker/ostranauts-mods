// The electrojets' pure model (Torchship/Torch/ElectrojetModel.cs). Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using Torchship;

internal static partial class TorchTests
{
    private static void ElectrojetChecks()
    {
        Console.WriteLine("Electrojets: the power from the exhaust factor");
        Func<double, double, bool> near = (a, b) => Math.Abs(a - b) < 0.05;
        True("Chimera 228.1, compact 138.6, standard 277.3, large 686.3 kW at full thrust", near(ElectrojetModel.Chimera.Power, 228.1) && near(ElectrojetModel.Compact.Power, 138.65) && near(ElectrojetModel.Standard.Power, 277.3) && near(ElectrojetModel.Large.Power, 686.3));
        ElectrojetModel.Head twice = new ElectrojetModel.Head(1.0, 2.0, 0.0, null), plain = new ElectrojetModel.Head(1.0, 1.0, 0.0, null);
        True("a head's power follows its factor: at 2.0 three times the gas's own 305 kJ/kg, at 1.0 nothing", Math.Abs(twice.Energy(3600.0) - 3 * 1.04 * 293.0) < 1e-9 && plain.Power == 0.0);
        True("the energy goes by the kilogram", Math.Abs(twice.Energy(7.0) - 7.0 * twice.Energy(1.0)) < 1e-12);

        Console.WriteLine("Electrojets: what they may draw on");
        True("a battery lends all but its last tenth, a producer all it has", ElectrojetModel.Lends(80.96, 80.96, false) == 80.96 - 8.096 && ElectrojetModel.Lends(8.0, 80.96, false) == 0.0 && ElectrojetModel.Lends(0.004, 0.0, true) == 0.004);
        double second = 277.3 / 3600.0;
        True("a cold heater wants five seconds of power, a hot one stays for one", !ElectrojetModel.On(false, 4.9 * second, 277.3) && ElectrojetModel.On(false, 5.1 * second, 277.3) && ElectrojetModel.On(true, 1.1 * second, 277.3) && !ElectrojetModel.On(true, 0.9 * second, 277.3));
        True("with nothing to draw on it is off either way", !ElectrojetModel.On(true, 0.0, 277.3) && !ElectrojetModel.On(false, 0.0, 277.3));
    }
}
