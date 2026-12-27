// The atmosphere scoop's pure model (Torchship/Torch/ScoopModel.cs): the catch, the cut-off at the vessel's rating and
// the overspeed. Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using Torchship;

internal static partial class TorchTests
{
    /// <summary>Venus-like air: 96.5% CO2 and 3.5% N2 by pressure, with Ad Aspera's ram heating at this speed.</summary>
    private static ScoopModel.Air Venusian(double kpa, double k, double speed)
    {
        ScoopModel.Air a = new ScoopModel.Air { TempK = k, Speed = speed, DrivingK = k + 0.85 * speed * speed / 2000.0 };
        return a.With("CO2", kpa * 0.965).With("N2", kpa * 0.035);
    }

    private static void ScoopChecks()
    {
        Console.WriteLine("Atmosphere scoop: the share bottled");
        Near("3.9% of the passing air at 226 K (the 80 kPa level)", ScoopModel.Share(226.0), 0.039, 1e-12);
        Near("3.1% at 336 K (Long Beach)", ScoopModel.Share(336.0), 0.031, 1e-12);
        True("colder air cools better: more", ScoopModel.Share(200.0) > ScoopModel.Share(300.0));
        True("kept within its bounds however cold or hot", ScoopModel.Share(0.0) == ScoopModel.MostShare && ScoopModel.Share(5000.0) == ScoopModel.LeastShare && ScoopModel.Share(double.NaN) == 0.0);

        Console.WriteLine("Atmosphere scoop: the catch, against the workshop's arithmetic");
        ScoopModel.Air cloud = Venusian(80.0, 226.0, 150.0);
        Near("the 80 kPa level is 1.85 kg/m3, as the notes have it", cloud.Density, 1.85, 0.01);
        ScoopModel.Catch c = ScoopModel.Take(cloud, false);
        True("it takes air in", c.Why == ScoopModel.Stop.None && !c.Hot);
        Near("at 150 m/s about 43 kg/s (the notes' 43, less a little for the ram heating)", c.Kg, 43.0, 0.02);
        Near("  of 1.85 x 4 m2 x 150 m/s crossing the mouth", c.Crossing, cloud.Density * ScoopModel.Mouth * 150.0, 1e-9);
        Near("  about 283 kg for every km flown", ScoopModel.PerKm(cloud), 283.0, 0.01);
        ScoopModel.Air beach = Venusian(143.0, 336.0, 100.0);
        Near("Long Beach is about 2.23 kg/m3", beach.Density, 2.23, 0.03);
        Near("at 100 m/s about 27.6 kg/s", ScoopModel.Take(beach, false).Kg, 27.6, 0.02);
        Near("  about 275 kg a km", ScoopModel.PerKm(beach), 275.0, 0.01);
        double twice = ScoopModel.Take(Venusian(80.0, 226.0, 300.0), false).Kg / c.Kg;
        True("twice the speed, a little under twice the catch: the rammed air is warmer and cools less (" + twice.ToString("0.00") + ")", twice > 1.85 && twice < 2.0);
        Near("the mixture as the air's, by moles", c.Mols["N2"] / c.Mols["CO2"], 0.035 / 0.965, 1e-12);
        ScoopModel.Air sour = Venusian(80.0, 226.0, 150.0).With("H2SO4", 0.5).With("Smoke", 0.1);
        ScoopModel.Catch sc = ScoopModel.Take(sour, false);
        True("smoke is left out", !sc.Mols.ContainsKey("Smoke") && sc.Mols.ContainsKey("CO2"));
        Near("acid comes in by its share of the air", sc.Mols["H2SO4"] / sc.Mols["CO2"], 0.5 / (80.0 * 0.965), 1e-12);
        Near("  and by weight as the panel says", sc.Mols["H2SO4"] * 0.0980785 / sc.Kg, ScoopModel.Acid(sour), 1e-12);
        Near("  what is bottled and what goes by add up to what crossed", sc.Kg / sc.Share + 0.1 * 4.0 * 150.0 / (FittingModel.R * 226.0) * 0.0980785, sc.Crossing, 1e-12);
        True("  though it still crosses the mouth", sc.Crossing > c.Crossing);
        Near("the game's density sum", new ScoopModel.Air { TempK = 300.0 }.With("N2", 100.0).Density, 100.0 * 0.0280134 / (FittingModel.R * 300.0), 1e-12);

        Console.WriteLine("Atmosphere scoop: nothing in, and why");
        True("vacuum", ScoopModel.Take(new ScoopModel.Air { TempK = 3.0, Speed = 5000.0 }, false).Why == ScoopModel.Stop.NoAir);
        True("no air at all", ScoopModel.Take(null, false).Why == ScoopModel.Stop.NoAir);
        ScoopModel.Catch still = ScoopModel.Take(Venusian(80.0, 226.0, 0.0), false);
        True("docked or hovering: no airspeed, nothing", still.Why == ScoopModel.Stop.NoAirspeed && still.Kg == 0.0 && still.Mols.Count == 0);
        True("a crawl below 1 m/s is no airspeed", ScoopModel.Take(Venusian(80.0, 226.0, 0.5), false).Why == ScoopModel.Stop.NoAirspeed);

        Console.WriteLine("Atmosphere scoop: overspeed");
        // Ad Aspera's ram heating: 0.85 v^2 / 2 cp. 450 K is reached at about 726 m/s in 226 K air and 518 m/s in 336 K air.
        double v226 = Math.Sqrt((450.0 - 226.0) * 2000.0 / 0.85), v336 = Math.Sqrt((450.0 - 336.0) * 2000.0 / 0.85);
        Near("the 80 kPa level shuts it at about 726 m/s", v226, 726.0, 0.002);
        Near("Long Beach at about 518 m/s", v336, 518.0, 0.002);
        True("  just under: open", !ScoopModel.Take(Venusian(80.0, 226.0, v226 - 2.0), false).Hot);
        ScoopModel.Catch fast = ScoopModel.Take(Venusian(80.0, 226.0, v226 + 2.0), false);
        True("  just over: shut, HOT AIR, nothing in", fast.Hot && fast.Why == ScoopModel.Stop.HotAir && fast.Kg == 0.0);
        True("shut, it stays shut until the air at the coolers is below 440 K", ScoopModel.Hot(445.0, true) && !ScoopModel.Hot(439.0, true) && !ScoopModel.Hot(445.0, false) && ScoopModel.Hot(451.0, false));
        True("  so slowing a little is not enough", ScoopModel.Take(Venusian(80.0, 226.0, v226 - 2.0), true).Hot);
        double v440 = Math.Sqrt((439.0 - 226.0) * 2000.0 / 0.85);
        True("  slowing to below 440 K opens it again", !ScoopModel.Take(Venusian(80.0, 226.0, v440), true).Hot);
        True("  and hot air on a ship that has stopped still shuts it", ScoopModel.Take(new ScoopModel.Air { TempK = 500.0, DrivingK = 500.0 }.With("CO2", 50.0), false).Why == ScoopModel.Stop.HotAir);

        Console.WriteLine("Atmosphere scoop: delivery and the cut-off");
        FittingModel.Vessel empty = new FittingModel.Vessel(13.2, 293.0);
        Near("an empty 4x4 takes its rating's worth: 13.2 m3 at 41.4 MPa, 293 K", ScoopModel.Room(empty), 41400.0 * 13.2 / (FittingModel.R * 293.0), 1e-12);
        Dictionary<string, double> sec = ScoopModel.Deliver(c, 1.0, empty);
        Near("a second's catch goes in whole", ScoopModel.Kg(sec), c.Kg, 1e-12);
        Near("  ten seconds, ten times", ScoopModel.Kg(ScoopModel.Deliver(c, 10.0, empty)), 10.0 * c.Kg, 1e-12);
        double fill = ScoopModel.Room(empty) * (0.965 * 0.04401 + 0.035 * 0.0280134);
        Near("a full 4x4 of this air is about 9.9 t", fill, 9900.0, 0.02);
        Near("  about 4 minutes at 43 kg/s", fill / c.Kg / 60.0, 3.9, 0.05);
        Dictionary<string, double> hour = ScoopModel.Deliver(c, 3600.0, empty);
        double got = 0.0; foreach (double m in hour.Values) got += m;
        Near("an hour's catch stops exactly at the rating", got, ScoopModel.Room(empty), 1e-9);
        Near("  in the air's own mixture", hour["N2"] / hour["CO2"], 0.035 / 0.965, 1e-12);
        FittingModel.Vessel full = new FittingModel.Vessel(13.2, 293.0).With("CO2", ScoopModel.Room(empty));
        True("a vessel at its rating takes nothing", ScoopModel.Deliver(c, 1.0, full).Count == 0 && ScoopModel.Room(full) == 0.0);
        FittingModel.Vessel over = new FittingModel.Vessel(13.2, 293.0).With("CO2", ScoopModel.Room(empty) * 1.1);
        True("  nor one already past it", ScoopModel.Room(over) == 0.0 && ScoopModel.Deliver(c, 1.0, over).Count == 0);
        FittingModel.Vessel hot = new FittingModel.Vessel(13.2, 450.0).With("CO2", 50000.0);
        True("a warmer vessel has less room for the same moles", ScoopModel.Room(hot) < ScoopModel.Room(new FittingModel.Vessel(13.2, 293.0).With("CO2", 50000.0)));
        True("no vessel, no catch, no step: nothing", ScoopModel.Deliver(c, 1.0, null).Count == 0 && ScoopModel.Deliver(c, 0.0, empty).Count == 0 && ScoopModel.Deliver(still, 1.0, empty).Count == 0);
        True("no rating or no volume: no room", ScoopModel.Room(new FittingModel.Vessel(13.2, 293.0, 0.0)) == 0.0 && ScoopModel.Room(new FittingModel.Vessel(0.0, 293.0)) == 0.0);

        Console.WriteLine("Atmosphere scoop: figures (placeholders)");
        True("4 by 5, a 4 m2 mouth", ScoopModel.W == 4 && ScoopModel.H == 5 && ScoopModel.Mouth == 4.0);
        True("the author's 5,500 W, a trickle when idle", ScoopModel.Watts == 5500.0 && ScoopModel.IdleWatts < ScoopModel.Watts);
        True("1,200 kg, $80,000, damaged $10,341", ScoopModel.Part.Mass == 1200 && ScoopModel.Part.Price == 80000 && ScoopModel.Part.DamagedPrice == 10341);
        True("hot air shuts it above where it opens again", ScoopModel.ReopenK < ScoopModel.HotK);
    }
}
