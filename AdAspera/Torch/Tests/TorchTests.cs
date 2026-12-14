// Acceptance fixtures for the fusion drive model. Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using AdAspera.Torch;

internal static class TorchTests
{
    private static int failed, passed;
    private static readonly TorchConfig Cfg = TorchConfig.Default;
    private const double AU = 149597870700.0;

    private static void Near(string what, double got, double want, double rel)
    {
        bool ok = Math.Abs(got - want) <= Math.Abs(want) * rel + 1e-9;
        if (ok) passed++; else failed++;
        Console.WriteLine((ok ? "  ok   " : "  FAIL ") + what + ": " + got.ToString("G9") + (ok ? "" : "   expected " + want.ToString("G9")));
    }

    private static void True(string what, bool ok)
    {
        if (ok) passed++; else failed++;
        Console.WriteLine((ok ? "  ok   " : "  FAIL ") + what);
    }

    private static TorchHardware Hw(double l, double f, double pumps, bool assisted = false)
    {
        return TorchHardware.From(l, 99, f, 99, pumps, assisted, Cfg);
    }

    private static TorchState Ship(double dry, double he, double d2o)
    {
        TorchState s = new TorchState();
        s.DryMass = dry; s.He3 = he; s.D2O = d2o; s.Liner = 1.0;
        return s;
    }

    private static TorchLimits Limits(bool safety, bool overdrive, double cap)
    {
        TorchLimits l; l.TorchSafety = safety; l.Overdrive = overdrive; l.OutputCap = cap; return l;
    }

    private static TorchCommand Burn(double g, double seconds)
    {
        TorchCommand c = new TorchCommand();
        c.Mode = TorchMode.Burn; c.DirX = 1.0; c.RequestG = g; c.Interval = seconds;
        return c;
    }

    private static void Main()
    {
        Console.WriteLine("Parity");
        TorchHardware h22 = Hw(2, 2, 2);
        Near("2/2 rated thrust, N", TorchModel.RatedThrust(h22, Cfg), 1304730.0, 1e-9);
        Near("2/2 rated g at 38 t", TorchModel.RatedThrust(h22, Cfg) / 38000.0 / Cfg.G0, 3.5, 1e-4);
        Near("feed factor at x = 1.4", TorchModel.Feed(1.4, Cfg), 1.6, 1e-12);
        Near("g at x = 1.4, 38 t", TorchModel.RatedThrust(h22, Cfg) * 1.4 / 38000.0 / Cfg.G0, 4.9, 1e-4);
        Near("two pumps sustain x", TorchModel.CoolingCeiling(h22, 1.4, Cfg), 1.231, 1e-3);
        Near("three pumps sustain x", TorchModel.CoolingCeiling(Hw(2, 2, 3), 1.4, Cfg), 1.4, 1e-12);
        TorchLimit why;
        Near("no cryo, no sustained torch", TorchModel.OutputCeiling(Hw(2, 2, 0), Limits(false, true, 1.4), Cfg, out why), 0.0, 0);
        True("  and says why", why == TorchLimit.NoCooling);
        Near("no lasers, no thrust", TorchModel.RatedThrust(Hw(0, 2, 2), Cfg), 0.0, 0);
        Near("primary only caps E at 1 on 4/2", TorchModel.Energy(Hw(4, 2, 1, false)), 1.0, 1e-12);
        Near("assisted 4/2 E", TorchModel.Energy(Hw(4, 2, 1, true)), 4.0 / 3.0, 1e-12);
        Near("2/4 E either way", TorchModel.Energy(Hw(2, 4, 1, true)), 2.0 / 3.0, 1e-12);

        Console.WriteLine("Weak-reactor regression");
        TorchState s = Ship(38000.0, 3000.0, 10000.0);
        TorchResult a11 = TorchModel.Step(s, Hw(1, 1, 2), Limits(false, false, 1.0), Burn(1.0, 60.0), Cfg);
        TorchResult a22 = TorchModel.Step(s, h22, Limits(false, false, 1.0), Burn(1.0, 60.0), Cfg);
        Near("1/1 and 2/2 at 1 g: same fuel per impulse", a11.He3Used / a11.Impulse, a22.He3Used / a22.Impulse, 1e-12);
        Near("  and the same impulse", a11.Impulse, a22.Impulse, 1e-12);
        TorchResult one = TorchModel.Step(s, h22, Limits(false, false, 1.0), Burn(1.0, 1e-3), Cfg);
        TorchResult two = TorchModel.Step(s, h22, Limits(false, false, 1.0), Burn(2.0, 1e-3), Cfg);
        Near("2 g costs twice the flow of 1 g", two.He3Used / one.He3Used, 2.0, 1e-5);

        Console.WriteLine("Inventory");
        TorchResult inv = TorchModel.Step(s, h22, Limits(false, false, 1.0), Burn(1.0, 600.0), Cfg);
        Near("heavy water per helium", inv.D2OUsed / inv.He3Used, 10.0 / 3.0, 1e-12);
        Near("oxygen per helium", inv.OxygenVented / inv.He3Used, 8.0 / 3.0, 1e-12);
        Near("ship mass per helium", inv.MassLost / inv.He3Used, 13.0 / 3.0, 1e-12);
        Near("mass off the ship", s.WetMass - inv.State.WetMass, inv.MassLost, 1e-12);
        TorchResult zero = TorchModel.Step(s, h22, Limits(false, false, 1.0), Burn(1.0, 0.0), Cfg);
        Near("zero-length update spends nothing", zero.He3Used + zero.Impulse + zero.Elapsed, 0.0, 0);
        TorchState low = Ship(38000.0, 0.3, 10000.0);
        TorchResult part = TorchModel.Step(low, h22, Limits(false, false, 1.0), Burn(1.0, 600.0), Cfg);
        True("fuel-limited tick ends early", part.Elapsed < 600.0 && part.Boundary == TorchBoundary.He3Empty);
        Near("  having burned exactly what was there", part.He3Used, 0.3, 1e-9);
        TorchResult whole = TorchModel.Advance(low, h22, Limits(false, false, 1.0), Burn(1.0, 600.0), Cfg);
        Near("  and the full interval then coasts", whole.Elapsed, 600.0, 1e-12);
        Near("  with only that fuel's impulse", whole.Impulse, part.Impulse, 1e-12);
        TorchState waterShort = Ship(38000.0, 3000.0, 1.0);
        TorchResult ws = TorchModel.Step(waterShort, h22, Limits(false, false, 1.0), Burn(1.0, 600.0), Cfg);
        True("heavy water can be the one that runs out", ws.Boundary == TorchBoundary.D2OEmpty);
        Near("  leaving the helium it could not pair", ws.State.He3, 3000.0 - 0.3, 1e-9);
        TorchCommand held = Burn(1.0, 600.0); held.ReserveHe3 = 0.2;
        TorchResult res = TorchModel.Step(low, h22, Limits(false, false, 1.0), held, Cfg);
        Near("a reserve is not touched", res.State.He3, 0.2, 1e-9);

        Console.WriteLine("Limits");
        TorchState light = Ship(38000.0, 100.0, 400.0);
        double x;
        Near("torch safety holds 2 g", TorchModel.DeliveredG(light, h22, Limits(true, false, 1.0), 3.0, Cfg, out x, out why), 2.0, 1e-12);
        True("  and says so", why == TorchLimit.TorchSafety);
        Near("safety off alone gives what was asked", TorchModel.DeliveredG(light, h22, Limits(false, false, 1.0), 3.0, Cfg, out x, out why), 3.0, 1e-12);
        Near("zero request, no thrust", TorchModel.Step(light, h22, Limits(false, true, 1.4), Burn(0.0, 60.0), Cfg).Impulse, 0.0, 0);
        TorchState heavy = Ship(120000.0, 5216.0, 17386.7);
        Near("a heavy ship is output-limited below 2 g", TorchModel.DeliveredG(heavy, h22, Limits(true, false, 1.0), 2.0, Cfg, out x, out why), 1304730.0 / heavy.WetMass / 9.81, 1e-9);
        True("  by rated output, not the safety", why == TorchLimit.Rated);
        TorchResult coast = TorchModel.Step(light, h22, Limits(true, false, 1.0), new TorchCommand { Mode = TorchMode.Coast, Interval = 100.0 }, Cfg);
        Near("coast spends nothing", coast.He3Used + coast.Impulse, 0.0, 0);

        Console.WriteLine("Same burn in one piece or many");
        TorchState full = Ship(38500.0, 10432.0, 10432.0 * 10.0 / 3.0);
        TorchLimits od = Limits(false, true, 1.2);
        TorchResult big = TorchModel.Advance(full, h22, od, Burn(3.0, 40000.0), Cfg);
        TorchState st = full; double imp = 0, heUsed = 0;
        for (int i = 0; i < 4000; i++) { TorchResult r = TorchModel.Advance(st, h22, od, Burn(3.0, 10.0), Cfg); st = r.State; imp += r.Impulse; heUsed += r.He3Used; }
        Near("impulse", imp, big.Impulse, 1e-6);
        Near("helium", heUsed, big.He3Used, 1e-6);
        Near("speed", st.Vx, big.State.Vx, 1e-6);
        Near("position", st.X, big.State.X, 1e-6);

        Console.WriteLine("Venus worksheet");
        Near("wet mass, t", full.WetMass / 1000.0, 83.705, 1e-5);
        TransferPlan v = TorchTransfer.RestToRest(full, h22, od, 1.2 * AU, 3.0, 1500000.0, 0, 0, Cfg);
        True("plots: " + (v.Problem ?? "ok"), v.Ok);
        Near("departure g", v.DepartG, 1.907, 1e-3);
        Near("accelerating, h", v.AccelTime / 3600.0, 18.90, 1e-3);
        Near("coasting, h", v.CoastTime / 3600.0, 16.99, 1e-3);
        Near("braking, h", v.BrakeTime / 3600.0, 14.44, 1e-3);
        Near("total, h", v.TotalTime / 3600.0, 50.34, 1e-3);
        Near("helium used, kg", v.He3Used, 9438.0, 1e-3);
        Console.WriteLine("       flip at " + v.FlipG.ToString("0.000") + " g, arrive at " + v.ArriveG.ToString("0.000") + " g, liner used " + (v.LinerUsed * 100).ToString("0.00") + "%");

        Console.WriteLine("Refusals");
        TransferPlan tooFast = TorchTransfer.RestToRest(full, h22, od, 0.05 * AU, 3.0, 1500000.0, 0, 0, Cfg);
        True("peak too high for the distance is refused: " + tooFast.Problem, !tooFast.Ok);
        TransferPlan noFuel = TorchTransfer.RestToRest(Ship(38500.0, 2000.0, 6666.7), h22, od, 1.2 * AU, 3.0, 1500000.0, 0, 0, Cfg);
        True("a peak the fuel cannot reach and shed is refused: " + noFuel.Problem, !noFuel.Ok);

        Console.WriteLine("RCS");
        Near("wet ship's share of dry cold-gas range", 38500.0 / full.WetMass, 0.46, 1e-2);

        Console.WriteLine("Ledger (what the game adapter bills with)");
        {
            double ve = TorchLedger.ExhaustVelocity(h22, Cfg);
            double rate = TorchLedger.He3Rate(h22, Cfg);
            Near("exhaust velocity, km/s", ve / 1000.0, 12000.0 * (5.0 / 3.0) / (13.0 / 3.0), 1e-9);
            Near("helium at rated output, kg/s", rate, 2 * 652365.0 / 12000000.0 * 0.6, 1e-9);
            TorchState js = Ship(39790, 10432, 44718);
            // A held 1 g burn for an hour, billed by the ledger and flown by the model.
            TorchResult flown = TorchModel.Advance(js, h22, Limits(false, false, 1.0), Burn(1.0, 3600.0), Cfg);
            double lost = TorchLedger.MassForDeltaV(js.WetMass, Cfg.G0 * 3600.0, ve);
            Near("held burn: ledger matches the model, helium", lost / Cfg.MassPerHe3, flown.He3Used, 1e-6);
            Near("held burn: heavy water in proportion", lost / Cfg.MassPerHe3 * Cfg.D2OPerHe3, flown.D2OUsed, 1e-6);
            // Billed in ten pieces, as the game'js planner does, it must come to the same.
            double jm = js.WetMass, pieces = 0.0;
            for (int i = 0; i < 10; i++) { double d = TorchLedger.MassForDeltaV(jm, Cfg.G0 * 360.0, ve); pieces += d; jm -= d; }
            Near("held burn: ten pieces equal one", pieces, lost, 1e-9);
            // A burn at fixed thrust for a short tick, as hand flying is billed.
            double thrust = 0.5 * TorchModel.RatedThrust(h22, Cfg);
            Near("fixed thrust: half output draws half the rated helium", TorchLedger.MassForThrust(thrust, 10.0, ve) / Cfg.MassPerHe3, 0.5 * rate * 10.0, 1e-9);
            Near("tank life at rated output, h", TorchLedger.RatedSeconds(10432, 44718, rate, Cfg) / 3600.0, 10432 / rate / 3600.0, 1e-9);
            Near("tank life: heavy water can be the limit", TorchLedger.RatedSeconds(10432, 3000, rate, Cfg), 3000 / (rate * Cfg.D2OPerHe3), 1e-9);
            double dv = TorchLedger.DeltaVAvailable(js.WetMass, js.He3, js.D2O, ve, Cfg);
            double usable = Math.Min(js.He3, js.D2O / Cfg.D2OPerHe3) * Cfg.MassPerHe3;
            Near("speed change aboard matches the rocket equation", dv, ve * Math.Log(js.WetMass / (js.WetMass - usable)), 1e-12);
            Near("spending it all uses exactly the usable fuel", TorchLedger.MassForDeltaV(js.WetMass, dv, ve), usable, 1e-9);
            // Above rated output: a held 2.6 g on a 62.4 t ship starts near 122% and eases as fuel burns off.
            TorchHardware h223 = Hw(2, 2, 3);
            TorchState trim = Ship(39790, 5216, 17387);
            double ratedN = TorchModel.RatedThrust(h223, Cfg), mrate = TorchModel.MassRate(h223, Cfg);
            True("that burn starts above rated output", 2.6 * Cfg.G0 * trim.WetMass / ratedN > 1.2);
            TorchResult hot = TorchModel.Advance(trim, h223, Limits(false, true, 1.4), Burn(2.6, 3600.0), Cfg);
            Near("overdriven burn: ledger matches the model, helium", TorchLedger.MassForHeldBurn(trim.WetMass, 2.6 * Cfg.G0, 3600.0, ratedN, mrate, Cfg) / Cfg.MassPerHe3, hot.He3Used, 1e-5);
            Near("inside rated output the stepped sum is the rocket equation", TorchLedger.MassForHeldBurn(js.WetMass, Cfg.G0, 3600.0, ratedN, mrate, Cfg), lost, 1e-12);
            Near("fixed thrust at 120% draws 125% of rated fuel", TorchLedger.MassForOutput(1.2 * ratedN, 10.0, ratedN, mrate, Cfg), 1.25 * mrate * 10.0, 1e-12);
            Near("fixed thrust at 140% draws 160%", TorchLedger.MassForOutput(1.4 * ratedN, 10.0, ratedN, mrate, Cfg), 1.6 * mrate * 10.0, 1e-12);
            True("two pumps carry the heat at 120%", TorchLedger.HeatLoad(h22, 1.2, Cfg) < 1.0);
            True("two pumps cannot at 130%", TorchLedger.HeatLoad(h22, 1.3, Cfg) > 1.0);
            Near("heat load is exactly 1 at the cooling ceiling", TorchLedger.HeatLoad(h22, TorchModel.CoolingCeiling(h22, 1.4, Cfg), Cfg), 1.0, 1e-6);
            True("three pumps carry 140%", TorchLedger.HeatLoad(h223, 1.4, Cfg) <= 1.0 + 1e-9);
            Console.WriteLine("       heat load, two pumps: 100% " + TorchLedger.HeatLoad(h22, 1.0, Cfg).ToString("0.00") + ", 120% " + TorchLedger.HeatLoad(h22, 1.2, Cfg).ToString("0.00") + ", 140% " + TorchLedger.HeatLoad(h22, 1.4, Cfg).ToString("0.00"));
            Console.WriteLine("       his ship as loaded: " + (js.WetMass / 1000).ToString("0.0") + " t wet, " + (TorchModel.RatedThrust(h22, Cfg) / js.WetMass / Cfg.G0).ToString("0.00") + " g at rated output, "
                + (dv / 1000).ToString("0") + " km/s aboard, " + (TorchLedger.RatedSeconds(js.He3, js.D2O, rate, Cfg) / 3600).ToString("0.0") + " h at rated output");
        }
        Console.WriteLine();
        Console.WriteLine(passed + " passed, " + failed + " failed");
        Environment.Exit(failed == 0 ? 0 : 1);
    }
}
