// Fixtures for stage A's fittings and L-pump, the pure parts: valve stops, relief and cutoff, what a consumer sees
// through each fitting, mixing on a coupler, the thrusters' draw through each fitting (the breathing reserve check),
// the suit-bottle refill, the fill order through fittings, the L-pump's layout and every part figure.
// Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using Torchship;

internal static partial class TorchTests
{
    private static FittingModel.Vessel Can(string gas, double kpa, double volume = 0.787, double temp = 293.0)
    {
        return new FittingModel.Vessel(volume, temp).With(gas, kpa * volume / (FittingModel.R * temp));
    }

    private static List<FittingModel.Port> Ports(params object[] pairs)
    {
        List<FittingModel.Port> ports = new List<FittingModel.Port>();
        for (int i = 0; i + 1 < pairs.Length; i += 2) ports.Add(new FittingModel.Port((FittingModel.Vessel)pairs[i], (bool)pairs[i + 1]));
        return ports;
    }

    private static List<FittingModel.Vessel> Pick(IList<FittingModel.Port> ports, List<int> seen)
    {
        List<FittingModel.Vessel> v = new List<FittingModel.Vessel>();
        foreach (int i in seen) v.Add(ports[i].Bottle);
        return v;
    }

    private static void FittingModelChecks()
    {
        Console.WriteLine("Fittings: pressure valve stops");
        FittingModel.Stop[] stops = FittingModel.Stops;
        True("eleven stops: five for rooms, five for bottles, and RATING", stops.Length == 11 && stops[0].Kpa == 50 && stops[4].Kpa == 300 && stops[5].Kpa == 1000 && stops[8].Kpa == 20700 && stops[9].Kpa == 41400 && stops[10].IsRating);
        bool rising = true;
        for (int i = 1; i < 10; i++) rising &= stops[i].Kpa > stops[i - 1].Kpa;
        True("each stop above the one before", rising);
        True("raising clicks up one stop and stops at RATING", FittingModel.Raise(0) == 1 && FittingModel.Raise(9) == 10 && FittingModel.Raise(10) == 10);
        True("lowering clicks down one stop and stops at 50 kPa", FittingModel.Lower(10) == 9 && FittingModel.Lower(1) == 0 && FittingModel.Lower(0) == 0);
        Near("RATING on a stock canister is its 41.4 MPa", stops[10].Setting(41400), 41400, 0);
        Near("RATING on a suit bottle is its 20.7 MPa", stops[10].Setting(20684), 20684, 0);
        True("RATING on something with no rating never closes", double.IsPositiveInfinity(stops[10].Setting(0)));
        Near("a marked stop is the same on everything", stops[4].Setting(20684), 300, 0);
        True("a new valve is set to RATING", FittingModel.Stops[FittingModel.DefaultStop].IsRating);
        True("stops are found by their key", FittingModel.StopIndex("300kPa") == 4 && FittingModel.StopIndex("Rating") == 10 && FittingModel.StopIndex("7kPa") == -1);

        Console.WriteLine("Fittings: relief");
        FittingModel.Vessel hot = Can("N2", 1500);
        double bleed = FittingModel.Relief(hot, 1000, 101, 1.0);
        Near("at a full step a 1.5 MPa canister on a 1 MPa valve bleeds down to 1 MPa", (hot.Total - bleed) * FittingModel.R * hot.Temp / hot.Volume, 1000, 1e-9);
        True("a part step bleeds part of it", FittingModel.Relief(hot, 1000, 101, 0.5) < bleed && FittingModel.Relief(hot, 1000, 101, 0.5) > 0);
        Near("below its setting it holds", FittingModel.Relief(Can("N2", 900), 1000, 101, 1.0), 0, 0);
        double venus = FittingModel.Relief(Can("N2", 400), 300, 9200, 1.0);
        Near("a passive valve cannot push into a higher pressure outside", venus, 0, 0);
        double longBeach = FittingModel.Relief(Can("N2", 400), 50, 143, 1.0);
        Near("into 143 kPa outside it bleeds only down to 143 kPa", (Can("N2", 400).Total - longBeach) * FittingModel.R * 293 / 0.787, 143, 1e-9);

        Console.WriteLine("Fittings: cutoff and the L-pump's ceiling");
        True("the L-pump delivers below 300 kPa", FittingModel.PumpMay(true, double.NaN, double.NaN, 299.9, 100));
        True("and stops at 300 kPa", !FittingModel.PumpMay(true, double.NaN, double.NaN, 300.0, 100));
        True("a stock pump with no valve has no ceiling", FittingModel.PumpMay(false, double.NaN, double.NaN, 1e6, 100));
        True("a regulator stops a pump at its setting", !FittingModel.PumpMay(false, 20700, double.NaN, 20700, 100) && FittingModel.PumpMay(false, 20700, double.NaN, 20699, 100));
        True("a regulator at RATING stops a pump bursting a canister", !FittingModel.PumpMay(false, stops[10].Setting(41400), double.NaN, 41400, 100));
        True("the L-pump's own ceiling wins over a higher regulator", !FittingModel.PumpMay(true, 1000, double.NaN, 300, 100));
        True("and a lower regulator wins over the L-pump's ceiling", !FittingModel.PumpMay(true, 200, double.NaN, 250, 100));
        True("an intake valve opens only at its setting", !FittingModel.PumpMay(false, double.NaN, 100, 50, 99.9) && FittingModel.PumpMay(false, double.NaN, 100, 50, 100));

        Console.WriteLine("Fittings: what a consumer sees");
        FittingModel.Vessel a = Can("N2", 20000), b = Can("N2", 30000), c = Can("O2", 10000);
        List<FittingModel.Port> mixed = Ports(a, true, b, true, c, false);
        List<int> seen = FittingModel.Coupler(mixed, FittingModel.Side.Draw);
        True("mixing coupler, drawing: the open bottles, the fullest first", seen.Count == 2 && seen[0] == 1 && seen[1] == 0);
        seen = FittingModel.Coupler(mixed, FittingModel.Side.Fill);
        True("mixing coupler, filling (a filling manifold): the open bottles, the emptiest first", seen.Count == 2 && seen[0] == 0 && seen[1] == 1);
        True("a shut tap and an empty port show nothing", FittingModel.Coupler(Ports(null, true, a, false), FittingModel.Side.Draw).Count == 0);
        FittingModel.Vessel dry = new FittingModel.Vessel(0.787, 293).With("N2", 0.001);
        List<FittingModel.Port> prio = Ports(dry, true, a, true, c, true);
        seen = FittingModel.Priority(prio, FittingModel.Side.Draw);
        True("priority coupler: in port order, an empty bottle last", seen.Count == 3 && seen[0] == 1 && seen[1] == 2 && seen[2] == 0);
        True("priority coupler, filling: nothing (non-return valves)", FittingModel.Priority(prio, FittingModel.Side.Fill).Count == 0);
        seen = FittingModel.Priority(Ports(null, false, a, false, c, false), FittingModel.Side.Draw);
        True("a bottle taken off port 1 hands straight over to port 2 (domes, no taps)", seen.Count == 2 && seen[0] == 1);
        List<FittingModel.Port> two = Ports(a, true, c, true);
        True("switching connector on A: A only", FittingModel.Switch(two, FittingModel.Handle.A).Count == 1 && FittingModel.Switch(two, FittingModel.Handle.A)[0] == 0);
        True("on B: B only", FittingModel.Switch(two, FittingModel.Handle.B).Count == 1 && FittingModel.Switch(two, FittingModel.Handle.B)[0] == 1);
        True("on SHUT: nothing, so the consumer starves", FittingModel.Switch(two, FittingModel.Handle.Shut).Count == 0);
        True("a bottle removed from the live side stops the feed", FittingModel.Switch(Ports(null, true, c, true), FittingModel.Handle.A).Count == 0);

        Console.WriteLine("Fittings: open bottles share their gas");
        FittingModel.Vessel full = Can("N2", 40000), low = Can("N2", 2000), big = Can("O2", 10000, 2.5, 320);
        List<FittingModel.Vessel> set = new List<FittingModel.Vessel> { full, low, big };
        double n2Before = full.Of("N2") + low.Of("N2") + big.Of("N2"), o2Before = full.Of("O2") + low.Of("O2") + big.Of("O2");
        List<Dictionary<string, double>> step = FittingModel.Mix(set, FittingModel.Share(1.0, FittingModel.MixTau));
        FittingModel.Apply(set, step);
        Near("every gas is kept: nitrogen", full.Of("N2") + low.Of("N2") + big.Of("N2"), n2Before, 1e-9);
        Near("every gas is kept: oxygen", full.Of("O2") + low.Of("O2") + big.Of("O2"), o2Before, 1e-9);
        True("after a second the full bottle has topped up the low one, part of the way", low.Pressure > 2000 && full.Pressure < 40000 && low.Pressure < full.Pressure);
        for (int i = 0; i < 60; i++) FittingModel.Apply(set, FittingModel.Mix(set, FittingModel.Share(1.0, FittingModel.MixTau)));
        Near("after a minute one pressure", low.Pressure, full.Pressure, 1e-3);
        Near("in the big bottle too", big.Pressure, full.Pressure, 1e-3);
        Near("and one mixture", low.Of("O2") / low.Total, big.Of("O2") / big.Total, 1e-3);
        FittingModel.Vessel x1 = Can("N2", 30000), x2 = Can("N2", 10000);
        List<FittingModel.Vessel> pair = new List<FittingModel.Vessel> { x1, x2 };
        FittingModel.Apply(pair, FittingModel.Mix(pair, 1.0));
        Near("a full step settles two like bottles at the mean", x1.Pressure, 20000, 1e-6);
        Near("  both of them", x2.Pressure, 20000, 1e-6);
        True("a lone open bottle shares with nothing", FittingModel.Mix(new List<FittingModel.Vessel> { Can("N2", 100) }, 1.0)[0].Count == 0);
        Near("a step of no time moves nothing", FittingModel.Share(0, 1), 0, 0);
        True("a long step settles at once", FittingModel.Share(3600, 1) > 0.999999);

        Console.WriteLine("Fittings: a manoeuvre and the breathing reserve");
        // The hazard: a mixing coupler on a thruster intake, the oxygen bottle's tap left open. A long burn takes the
        // oxygen with the nitrogen, and it is not the gauge of the air pump the crew watches that shows it.
        FittingModel.Vessel m1 = Can("N2", 20000), m2 = Can("N2", 20000), m3 = Can("O2", 20000);
        List<FittingModel.Port> rcs = Ports(m1, true, m2, true, m3, true);
        List<FittingModel.Vessel> onTap = Pick(rcs, FittingModel.Coupler(rcs, FittingModel.Side.Draw));
        double o2Start = m3.Of("O2");
        for (int s = 0; s < 120; s++)
        {
            FittingModel.Apply(onTap, FittingModel.Mix(onTap, FittingModel.Share(1.0, FittingModel.MixTau)));
            FittingModel.Draw(Pick(rcs, FittingModel.Coupler(rcs, FittingModel.Side.Draw)), 0.4);
        }
        True("an open mixing tap: a two-minute burn takes oxygen from the breathing bottle", m3.Of("O2") < 0.8 * o2Start);
        // The tap is the control: shut, the oxygen bottle is out of the set.
        FittingModel.Vessel s1 = Can("N2", 20000), s2 = Can("N2", 20000), s3 = Can("O2", 20000);
        List<FittingModel.Port> shut = Ports(s1, true, s2, true, s3, false);
        for (int s = 0; s < 120; s++)
        {
            List<FittingModel.Vessel> open = Pick(shut, FittingModel.Coupler(shut, FittingModel.Side.Draw));
            FittingModel.Apply(open, FittingModel.Mix(open, FittingModel.Share(1.0, FittingModel.MixTau)));
            FittingModel.Draw(Pick(shut, FittingModel.Coupler(shut, FittingModel.Side.Draw)), 0.4);
        }
        Near("its tap shut: the same burn leaves the oxygen bottle untouched", s3.Of("O2"), Can("O2", 20000).Of("O2"), 0);
        // Priority coupler: oxygen on port 3 is drawn only once ports 1 and 2 are dry.
        FittingModel.Vessel p1 = Can("N2", 20000), p2 = Can("N2", 20000), p3 = Can("O2", 20000);
        List<FittingModel.Port> pri = Ports(p1, true, p2, true, p3, true);
        double nitrogen = p1.Mass + p2.Mass;
        FittingModel.Draw(Pick(pri, FittingModel.Priority(pri, FittingModel.Side.Draw)), nitrogen * 0.9);
        Near("priority coupler: a burn smaller than ports 1 and 2 hold leaves port 3's oxygen untouched", p3.Of("O2"), Can("O2", 20000).Of("O2"), 0);
        True("  port 1 is drawn dry before port 2 is touched", p1.Mass < 1e-6 && p2.Mass > 0);
        double left = p2.Mass;
        FittingModel.Draw(Pick(pri, FittingModel.Priority(pri, FittingModel.Side.Draw)), left + 1.0);
        True("  and port 3 only once port 2 is dry, so the last hiss is the one the crew can breathe", p2.Mass < 1e-6 && Math.Abs(p3.Mass - (Can("O2", 20000).Mass - 1.0)) < 1e-6);
        // Switching connector: the burn draws from the live side only.
        FittingModel.Vessel w1 = Can("N2", 20000), w2 = Can("O2", 20000);
        List<FittingModel.Port> sw = Ports(w1, true, w2, true);
        FittingModel.Draw(Pick(sw, FittingModel.Switch(sw, FittingModel.Handle.A)), w1.Mass + 10.0);
        Near("switching connector on A: a burn that empties A takes nothing from B", w2.Of("O2"), Can("O2", 20000).Of("O2"), 0);
        True("  and the jets go dead with A dry", Pick(sw, FittingModel.Switch(sw, FittingModel.Handle.A))[0].Mass < 1e-6);
        // The splitter by design has no reserve (Gareth, 20 Dec): what the jets draw, the cabin pump loses.
        FittingModel.Vessel shared = Can("O2", 20000);
        FittingModel.Draw(new List<FittingModel.Vessel> { shared }, shared.Mass);
        True("splitter: the jets can empty the bottle the cabin pump shares (no reserve, ruled)", shared.Mass < 1e-6);

        Console.WriteLine("Fittings: the suit-bottle refiller");
        string why;
        FittingModel.Vessel suit = new FittingModel.Vessel(0.003, 293, 20684).With("O2", 0.0);
        double move = FittingModel.Refill(Can("O2", 41400), suit, out why);
        Near("from a full canister an empty suit bottle fills to its 20.7 MPa rating", (suit.Total + move) * FittingModel.R * 293 / 0.003, 20684, 1e-6);
        True("  and says nothing against it", why == null);
        FittingModel.Vessel dregs = Can("O2", 2000);
        double some = FittingModel.Refill(dregs, suit, out why);
        Near("from a canister at 2 MPa, without a booster, until the pressures meet", (suit.Total + some) * FittingModel.R * 293 / 0.003, (dregs.Total - some) * FittingModel.R * 293 / 0.787, 1e-6);
        True("  a partial fill, about a tenth of the bottle", (suit.Total + some) * FittingModel.R * 293 / 0.003 < 0.11 * 20684 && some > 0);
        FittingModel.Refill(Can("N2", 41400), suit, out why);
        True("a nitrogen canister is refused", why == "not oxygen");
        FittingModel.Vessel venusMix = Can("O2", 41400).With("CO2", Can("O2", 41400).Of("O2") * 0.05);
        FittingModel.Refill(venusMix, suit, out why);
        True("a mixed source is refused", why == "not oxygen");
        FittingModel.Vessel topped = new FittingModel.Vessel(0.003, 293, 20684).With("O2", 20684 * 0.003 / (FittingModel.R * 293));
        FittingModel.Refill(Can("O2", 41400), topped, out why);
        True("a full bottle takes nothing", why != null);
        FittingModel.Refill(new FittingModel.Vessel(0.787, 293).With("O2", 0.001), suit, out why);
        True("an empty canister gives nothing", why == "empty");

        Console.WriteLine("Fittings: station fill through fittings");
        // What a consumer draws from counts as attached (tier 0); a tank only marked fills after (tier 1).
        FittingModel.Vessel f1 = Can("N2", 1000), f2 = Can("N2", 1000), f3 = Can("N2", 1000), marked = Can("N2", 1000);
        List<FittingModel.Port> kang = Ports(f1, true, f2, true, f3, false);
        List<int> attached = FittingModel.Coupler(kang, FittingModel.Side.Draw);
        List<double> room = new List<double>();
        List<int> tiers = new List<int>();
        foreach (int i in attached) { room.Add(100.0); tiers.Add(0); }
        room.Add(100.0); tiers.Add(1);      // the shut-tap bottle, marked for station fill
        double[] give = FillPlan.Share(150.0, room, tiers);
        True("bottles on open taps behind a coupler are attached: they fill first, in proportion", attached.Count == 2 && Math.Abs(give[0] - 75) < 1e-9 && Math.Abs(give[1] - 75) < 1e-9);
        Near("  a bottle behind a shut tap waits with the marked ones", give[2], 0, 0);
        List<int> prioAttached = FittingModel.Priority(Ports(f1, true, f2, true, dry, true), FittingModel.Side.Draw);
        True("every bottle on a priority coupler is attached, the empty one too", prioAttached.Count == 3);
        True("only the live side of a switching connector is attached", FittingModel.Switch(Ports(f1, true, f2, true), FittingModel.Handle.B).Count == 1);

        Console.WriteLine("Fittings: layouts");
        string name;
        double px, py;
        True("a point line reads as its name and offset", FittingLayout.Parse("TsPort1,-16,0", out name, out px, out py) && name == "TsPort1" && px == -16 && py == 0);
        True("cross ports west, north, east; the outlet on its own tile", Has(FittingLayout.Cross, "TsPort1,-16,0") && Has(FittingLayout.Cross, "TsPort2,0,16") && Has(FittingLayout.Cross, "TsPort3,16,0") && Has(FittingLayout.Cross, "TsOutlet,0,0"));
        True("bar ports along its north side, the outlet on its middle tile", Has(FittingLayout.Bar, "TsPort1,-16,16") && Has(FittingLayout.Bar, "TsPort3,16,16") && Has(FittingLayout.Bar, "TsOutlet,0,0"));
        True("switching connector: A west, B east", Has(FittingLayout.Switch, "TsPort1,-16,0") && Has(FittingLayout.Switch, "TsPort2,16,0"));
        True("splitter outlets east and south", Has(FittingLayout.Splitter, "TsOut1,16,0") && Has(FittingLayout.Splitter, "TsOut2,0,-16"));
        True("vent target: out through the wall to the north", Has(FittingLayout.Vent, "TsOutside,0,32"));
        True("no fitting has a point the game would take for a gas input", !AnyGasInput(FittingLayout.Cross) && !AnyGasInput(FittingLayout.Bar) && !AnyGasInput(FittingLayout.Switch) && !AnyGasInput(FittingLayout.Splitter) && !AnyGasInput(FittingLayout.Vent) && !AnyGasInput(FittingLayout.Refiller));
        string[] addsR = FittingLayout.LPumpAdds(true), addsL = FittingLayout.LPumpAdds(false);
        True("L-pump R: delivery, wall, main intake down the left; second intake bottom right; the rest open", addsR.Length == 6 && addsR[0] == "TILWallDecoAdds" && addsR[1] == "Blank" && addsR[2] == "TILFixtureAdds" && addsR[3] == "Blank" && addsR[4] == "TILWallDecoAdds" && addsR[5] == "TILWallDecoAdds");
        True("L-pump L is its mirror", addsL[0] == "Blank" && addsL[1] == "TILWallDecoAdds" && addsL[3] == "TILFixtureAdds" && addsL[4] == "TILWallDecoAdds" && addsL[5] == "TILWallDecoAdds");
        string[] reqR = FittingLayout.LPumpReqs(true), forR = FittingLayout.LPumpForbids(true), forL = FittingLayout.LPumpForbids(false);
        True("its wall tile needs a wall and nothing fixed in it, as the stock pump's", reqR.Length == 20 && reqR[9] == "TILWall" && forR[9] == "TILFixture" && Count(reqR, "Blank") == 19);
        True("its second intake needs a tile with no wall", forR[14] == "TILWall" && forL[13] == "TILWall" && forL[10] == "TILFixture" && Count(forR, "Blank") == 18);
        True("its points: delivery above the wall, the two intakes side by side below", Has(FittingLayout.LPumpR, "GasOutput,-8,16") && Has(FittingLayout.LPumpR, "GasInput,-8,-16") && Has(FittingLayout.LPumpR, "GasInput2,8,-16") && Has(FittingLayout.LPumpL, "GasInput2,-8,-16"));

        Console.WriteLine("Fittings: figures");
        Near("L-pump, turbo: four times a turbopump, 154 L/s (Gareth's spec)", Parts.LPumpTurboLitres, 4 * 0.00193 * 20 * 1000, 1e-9);
        Near("  each intake half of it", Parts.LPumpVolPerIntake * 20 * 1000, 77.2, 1e-9);
        Near("  normal mode four times the stock pump's too", Parts.LPumpLitres, 4 * 1.93, 1e-9);
        Near("  power four times the stock pump's 273.6 W", Parts.LPumpWatts, 1094.4, 1e-9);
        Near("  and in turbo four times its 540 W", Parts.LPumpTurboWatts, 2160, 1e-9);
        Near("  the game's power figure for 273.6 W is the stock pump's 7.6e-05", Parts.PowerAmount(273.6), 7.6e-05, 1e-12);
        Near("  mass, price and work twice the stock pump's", Parts.LPumpMass + Parts.LPumpPrice + Parts.LPumpInstall, 22 + 4100 + 1000, 0);
        bool priced = true;
        foreach (PartFigures f in Parts.Floor) priced &= f.Mass > 0 && f.Price > 0 && f.Price < 1692 && f.Install > 0 && f.Damage > 0 && f.DamagedPrice < f.Price;
        True("every fitting has a mass and a price, below a Kang's $1,692", priced && Parts.Floor.Length == 8);
        True("a damaged part sells for the stock canister's share", Parts.CouplerCross.DamagedPrice == Math.Round(240 * 53.0 / 410.0));
    }

    private static bool Has(string[] points, string line) { return Array.IndexOf(points, line) >= 0; }
    private static int Count(string[] a, string what) { int n = 0; foreach (string s in a) if (s == what) n++; return n; }
    private static bool AnyGasInput(string[] points)
    {
        foreach (string p in points) if (p.StartsWith("GasInput", StringComparison.Ordinal) || p.StartsWith("GasOutput", StringComparison.Ordinal) || p.StartsWith("leak", StringComparison.Ordinal)) return true;
        return false;
    }
}
