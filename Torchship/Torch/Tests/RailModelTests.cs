// The rail reactor's sums, its own torch safety and the courses it will and will not fly. The table is the approved design
// page's own output (beamline.js), worked out apart from this code.
using System;
using Torchship;

internal static partial class TorchTests
{
    private static readonly double[,] RailPage =
    {
        // sections, worst section, thrust N, exhaust m/s, slug m/s, microseconds in the rail, lightest ship at 3 g in t
            { 5, 1, 3017377.2, 16284257.7, 507092.6, 18.9315, 102.5623 },
            { 5, 0.72, 2893055.4, 15613314.7, 430282.3, 22.3109, 98.3365 },
            { 5, 0.6, 2829820.1, 15272045.2, 392792.2, 24.4404, 96.1871 },
            { 6, 1, 3089419.7, 16673058.7, 555492.1, 20.7384, 105.0110 },
            { 6, 0.72, 2960750.3, 15978652.6, 471350.6, 24.4404, 100.6375 },
            { 6, 0.6, 2893055.4, 15613314.7, 430282.3, 26.7731, 98.3365 },
            { 7, 1, 3150000.0, 17000000.0, 600000.0, 22.4000, 107.0702 },
            { 7, 0.72, 3020504.9, 16301137.5, 509116.9, 26.3987, 102.6686 },
            { 7, 0.6, 2950046.1, 15920884.0, 464758.0, 28.9183, 100.2737 },
            { 8, 1, 3200941.8, 17274923.8, 641427.0, 23.9466, 108.8017 },
            { 8, 0.72, 3073250.4, 16585795.9, 544268.8, 28.2213, 104.4614 },
            { 8, 0.6, 3001409.1, 16198080.9, 496847.2, 30.9149, 102.0195 },
            { 9, 1, 3243778.5, 17506106.2, 680336.1, 25.3992, 110.2578 },
            { 9, 0.72, 3119809.1, 16837064.7, 577284.3, 29.9333, 106.0440 },
            { 9, 0.6, 3047700.0, 16447904.8, 526986.0, 32.7902, 103.5930 },
            { 10, 1, 3279799.8, 17700506.7, 717137.2, 26.7731, 111.4822 },
            { 10, 0.72, 3160906.5, 17058860.5, 608511.1, 31.5524, 107.4409 },
            { 10, 0.6, 3089419.7, 16673058.7, 555492.1, 34.5640, 105.0110 },
    };

    private static RailLine Line(int sections, int crossing, bool breech = true, int broken = -1, int second = -1)
    {
        double[] c = new double[sections]; bool[] x = new bool[sections];
        for (int i = 0; i < sections; i++) { c[i] = i == broken ? 0.0 : 1.0; x[i] = i == crossing || i == second; }
        return RailModel.Judge(c, x, breech);
    }

    private static void RailChecks()
    {
        Console.WriteLine("Rail plant: the design page's sums, 5 to 10 sections, new and worn");
        PlantConfig c = PlantConfig.Default;
        double worst = 0.0;
        for (int i = 0; i < RailPage.GetLength(0); i++)
        {
            int n = (int)RailPage[i, 0]; double w = RailPage[i, 1], e = RailModel.Effective(n, w);
            PlantOutput o = TorchPlant.Evaluate(PlantFit.Rail(n, w, 5.0), TorchRate.Full, c);
            double[] got = { o.Thrust, o.ExhaustSpeed, RailModel.Slug(e), RailModel.Transit(n, w) * 1e6, RailModel.Lightest(e, 3.0) / 1000.0 };
            for (int k = 0; k < got.Length; k++) worst = Math.Max(worst, Math.Abs(got[k] / RailPage[i, k + 2] - 1.0));
            if (!o.Valid || Math.Abs(o.He3 * 3600.0 - 400.0) > 1e-9 || Math.Abs(o.HeavyWater / o.He3 - 100.0 / 30.0) > 1e-9 || Math.Abs(o.CryoLoad - 0.74) > 1e-12)
                True("  " + n + " sections at " + w + ": 400 kg/h, 100 g to 30 g, 74% of five pumps", false);
        }
        True("all " + RailPage.GetLength(0) + " rows within 0.1% (worst " + (worst * 100.0).ToString("0.00000") + "%)", worst < 1e-3);
        Near("lightest ship at 3 g, 5 sections, t", Math.Round(RailModel.Lightest(5, 3.0) / 1000.0), 103.0, 0);
        Near("  7 sections", Math.Round(RailModel.Lightest(7, 3.0) / 1000.0), 107.0, 0);
        Near("  10 sections", Math.Round(RailModel.Lightest(10, 3.0) / 1000.0), 111.0, 0);
        PlantOutput idle = TorchPlant.Evaluate(PlantFit.Rail(7, 1.0, 5.0), TorchRate.Standby, c), laser = Out(2, 2, 5, TorchRate.Standby);
        True("standby is the laser plant's: one cold shot each nine minutes, 0.04 pump", idle.Valid && idle.Thrust == 0.0 && idle.He3 == laser.He3 && idle.HeavyWater == laser.HeavyWater && idle.CryoLoad == laser.CryoLoad);

        Console.WriteLine("Rail plant: on or off, and its own safety");
        PlantFit rail = PlantFit.Rail(7, 1.0, 5.0);
        True("its safety is 3 g; a laser plant's stays 2 g", rail.SafetyGees == 3.0 && PlantFit.Stock(2, 2, 4).SafetyGees == 2.0);
        bool never = true, quarter = true;
        for (double t = 40.0; t <= 300.0; t += 5.0)
            for (int m = 0; m <= 3; m++)
                for (int s = 0; s < 2; s++)
                    foreach (double pumps in new[] { 0.0, 3.0, 5.0 })
                    {
                        TorchRate r = TorchPlant.Allowed(PlantFit.Rail(7, 1.0, pumps), (TorchRate)m, t * 1000.0, 8.0, s == 0, c);
                        never &= r == TorchRate.Standby || r == TorchRate.Full;
                        quarter &= !(r == TorchRate.Full && s == 0) || TorchPlant.Gees(TorchPlant.Evaluate(rail, r, c), t * 1000.0) <= 3.0 + 1e-6;
                    }
        True("Allowed gives ON or STANDBY, never QUARTER, at any mass, cooling and limit", never);
        True("  and never more than 3 g with the safety on", quarter);
        True("safety on: ON at 107.1 t, held on STANDBY at 107.0 t", TorchPlant.Allowed(rail, TorchRate.Full, 107100.0, 8.0, true, c) == TorchRate.Full && TorchPlant.Allowed(rail, TorchRate.Full, 107000.0, 8.0, true, c) == TorchRate.Standby);
        True("safety off: only the 8 g top mark holds (40.2 t)", TorchPlant.Allowed(rail, TorchRate.Full, 40200.0, 8.0, false, c) == TorchRate.Full && TorchPlant.Allowed(rail, TorchRate.Full, 40000.0, 8.0, false, c) == TorchRate.Standby);
        PlantFit warm = PlantFit.Rail(7, 1.0, 3.6);
        True("cooling short: the safety holds the thrust, and off is off", TorchPlant.Allowed(warm, TorchRate.Full, 200000.0, 8.0, true, c) == TorchRate.Standby && TorchPlant.Allowed(warm, TorchRate.Full, 200000.0, 8.0, false, c) == TorchRate.Full);
        True("no such rate as a quarter or a half", TorchPlant.Evaluate(rail, TorchRate.Quarter, c).Thrust == 0.0 && TorchPlant.Evaluate(rail, TorchRate.Half, c).Thrust == 0.0);
        PlantFit bare = PlantFit.Rail(7, 1.0, 5.0); bare.Feeders = new double[0];
        PlantFit dry = PlantFit.Rail(7, 1.0, 5.0); dry.FeedersSupplied = 0.0;
        True("no target feeder, no regulator or a broken rail: no output at all", !TorchPlant.Evaluate(bare, TorchRate.Full, c).Valid && !TorchPlant.Evaluate(dry, TorchRate.Full, c).Valid && !TorchPlant.Evaluate(PlantFit.Rail(7, 0.0, 5.0), TorchRate.Standby, c).Valid);

        Console.WriteLine("Rail plant: how a rail may be laid");
        True("seven with the crossing fourth", Line(7, 3).Sound);
        bool all = true;
        for (int n = 5; n <= 10; n++) for (int x = 0; x < n; x++) all &= Line(n, x).Sound == (n % 2 == 1 ? x == n / 2 : x == n / 2 || x == n / 2 - 1);
        True("5 to 10 sections: only a middle place takes the crossing, either one on an even rail", all);
        True("four or eleven: LENGTH and nothing else", Line(4, 2).Faults == RailFault.Length && Line(11, 5).Faults == RailFault.Length);
        True("no crossing, or two: CROSSING", Line(7, -1).Faults == RailFault.Crossing && Line(8, 3, true, -1, 4).Faults == RailFault.Crossing);
        RailLine hurt = Line(7, 3, true, 5);
        True("a broken section: SECTION, and it is the sixth", hurt.Faults == RailFault.Section && hurt.Broken == 5 && hurt.Worst == 0.0 && !hurt.Sound);
        True("no breech: BREECH, with nothing said of length or crossing", Line(3, 2, false).Faults == RailFault.Breech);
        True("nothing at all is not sound", !RailModel.Judge(null, null, false).Sound && RailModel.Judge(null, null, false).Worst == 0.0);

        Console.WriteLine("Rail plant: a burn, and a plotted course");
        TorchLimits on = TorchLimits.Normal, off = on; off.TorchSafety = false;
        TorchHardware hw = Hw(1, 1, 5).OnPlant(rail, TorchRate.Full, c);
        TorchState cr = Ship(139200.0, 4015.4, 13384.6);          // the page's loaded CR-53b: 139.2 t dry, 156.6 t wet
        TorchResult hour = TorchModel.Advance(cr, hw, on, Burn(8.0, 3600.0), Cfg);
        Near("an hour of thrust: 400 kg of helium-3", hour.He3Used, 400.0, 1e-9);
        TorchState rf = Ship(65500.0, 13400.0, 44700.0);          // an RF-72m: 65.5 t dry, 123.6 t wet
        TorchResult cut = TorchModel.Advance(rf, hw, on, Burn(8.0, 1e6), Cfg);
        Near("light ship, safety on: thrust ends at 107.07 t, with fuel left", cut.State.WetMass / 1000.0, 107.0702, 1e-4);
        True("  and does not come back at a lower rate", cut.GEnd == 0.0 && cut.Limit == TorchLimit.TorchSafety);
        double one = TorchModel.Advance(rf, hw, on, Burn(8.0, 40000.0), Cfg).DeltaV, many = 0.0;
        TorchState step = rf;
        for (int i = 0; i < 4000; i++) { TorchResult r = TorchModel.Advance(step, hw, on, Burn(8.0, 10.0), Cfg); many += r.DeltaV; step = r.State; }
        Near("  the same however the time is cut up", many, one, 1e-6);

        // The plan is worked as if nothing held the plant, so its peak is the true one; then it is judged.
        StraightCourse trip = TorchCourse.RestToRest(cr, hw, off, 1e6, 0.03 * AU, 1e12, Cfg);
        True("a loaded CR-53b crosses 0.03 AU on the fuel it has", trip.Ok && trip.He3Short == 0.0);
        double unused = 0.0;
        TorchResult up = TorchCourse.BurnThrough(cr, hw, off, TorchCourse.BurnTo(1, 0, 1e6, trip.Peak), Cfg, ref unused);
        TorchResult down = TorchCourse.BurnThrough(up.State, hw, off, TorchCourse.BurnTo(-1, 0, 1e6, trip.Peak), Cfg, ref unused);
        double peak = down.GPeak * Cfg.G0 / TorchPlant.G0;
        Near("  peaking where it ends, at its lightest", peak, TorchPlant.Gees(TorchPlant.Evaluate(rail, TorchRate.Full, c), down.State.WetMass), 1e-9);
        True("  and may fly at 3 g", RailModel.Refusal(rail, peak, 3.0, true, c) == null);
        string light = RailModel.Refusal(rail, 3.4, 8.0, true, c), slow = RailModel.Refusal(rail, peak, 1.0, true, c), hot = RailModel.Refusal(warm, 1.0, 3.0, true, c);
        True("3.4 g at the end of the burn: refused, with 107.1 t given", light != null && light.Contains("3.4 g") && light.Contains("limit of 3 g") && light.Contains("107.1 t"));
        True("a limiter at 1 g refuses it too: no gentler thrust", slow != null && slow.Contains("limit of 1 g"));
        True("short cooling refuses with the safety on, not off", hot != null && hot.Contains("3.7") && RailModel.Refusal(warm, 1.0, 3.0, false, c) == null);
        True("safety off at 8 g: 3.4 g flies", RailModel.Refusal(rail, 3.4, 8.0, false, c) == null);

        Console.WriteLine("Rail plant: pumping out, charging and the test shot");
        double at = 0.0; while (RailStart.Pressure(1.0, true, true, at) >= RailStart.Ready) at += 0.1;
        True("the bore is down to the red's edge in half a minute, the chamber sooner", at > 25.0 && at < 40.0 && RailStart.Pressure(1.0, true, false, at) < RailStart.Ready);
        Near("  the same however the time is cut up", RailStart.Pressure(RailStart.Pressure(1.0, true, true, 10.0), true, true, 20.0), RailStart.Pressure(1.0, true, true, 30.0), 1e-9);
        True("  never below what the pumps can hold, and never above the air it stands in", RailStart.Pressure(1.0, true, false, 1e9) >= RailStart.ChamberFloor && RailStart.Pressure(0.1, false, false, 1e9) <= 1.0);
        double c0 = 0.0, took = 0.0; while (c0 < 1.0 && took < 100.0) { c0 = RailStart.Charge(c0, 1.0, 0.27); took += 0.27; }
        True("a flat rail charges in some twenty seconds", took > 10.0 && took < 25.0);
        Near("  and past a skip is full and no more", RailStart.Charge(0.0, 1.0, 3600.0), 1.0, 1e-12);
        True("the sections fill in order from the breech", RailStart.Cell(0.5, 2, 7) == 1.0 && RailStart.Cell(0.5, 3, 7) > 0.4 && RailStart.Cell(0.5, 3, 7) < 0.6 && RailStart.Cell(0.5, 4, 7) == 0.0);
        Near("a rail broken at S4 charges its first three", RailStart.Limit(Line(7, 3, true, 3)), 3.0 / 7.0, 1e-12);
        True("  and with no breech none", RailStart.Limit(Line(7, 3, false)) == 0.0);
        Near("the slug is a quarter of the way at half its time", RailStart.Passed(8, 1.0, RailModel.Transit(8, 1.0) * RailModel.Slowed / 2.0), 2.0, 1e-9);
        True("  and out at the end of it, for good", RailStart.Passed(8, 1.0, 1e9) == 8.0 && RailStart.Passed(8, 0.0, 10.0) == 0.0);
        True("a line past ten sections is too long, breech or no breech; one with no breech is not called too short", (Line(11, 5, false).Faults & RailFault.Length) != 0 && (Line(3, 1, false).Faults & RailFault.Length) == 0);
    }
}
