// Acceptance fixtures for the fusion drive model. Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using Torchship;

internal static partial class TorchTests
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

    // ---- the plant at four fixed rates
    private static PlantOutput Out(int f, int l, int p, TorchRate r, PlantConfig c = null, int caps = -1)
    {
        return TorchPlant.Evaluate(PlantFit.Stock(f, l, p, caps), r, c ?? PlantConfig.Default);
    }

    private static void Plant()
    {
        Console.WriteLine("Plant: reference table at FULL (MN, km/s, He3 kg/h, cooling needed)");
        object[][] table =
        {
            // thrust: 95 pellets a minute x 0.05 kg x exhaust speed, per feeder. Speed: 14,400 x sqrt(1 + 0.25 x extra). Pumps, per feeder: 1.40 + 0.35 x extra.
            new object[] { 1, 1, 1.140, 14400.0, 171.0, 1.40 },
            new object[] { 1, 2, 1.27456, 16099.69, 171.0, 1.75 },
            new object[] { 2, 2, 2.280, 14400.0, 342.0, 2.80 },
            new object[] { 2, 3, 2.41831, 15273.51, 342.0, 3.15 },      // half an extra head each: sqrt(1.125)
            new object[] { 2, 4, 2.54912, 16099.69, 342.0, 3.50 },
            new object[] { 3, 3, 3.420, 14400.0, 513.0, 4.20 },          // the Halberd and RF-72m
            new object[] { 3, 4, 3.55965, 14988.00, 513.0, 4.55 },       // a third of an extra head each: sqrt(1.08333)
            new object[] { 3, 6, 3.82368, 16099.69, 513.0, 5.25 },
        };
        foreach (object[] row in table)
        {
            int f = (int)row[0], l = (int)row[1];
            PlantOutput full = Out(f, l, 1, TorchRate.Full);
            string name = f + "+" + l;
            Near(name + " FULL MN", full.Thrust / 1e6, (double)row[2], 1e-4);
            Near(name + " FULL km/s", full.ExhaustSpeed / 1000.0, (double)row[3], 1e-5);
            Near(name + " FULL He3 kg/h", full.He3 * 3600.0, (double)row[4], 1e-9);
            Near(name + " FULL cooling needed", full.CryoLoad, (double)row[5], 1e-9);
        }
        Near("1+1 QUARTER MN", Out(1, 1, 1, TorchRate.Quarter).Thrust / 1e6, 0.2375, 1e-9);
        Near("1+1 HALF MN", Out(1, 1, 1, TorchRate.Half).Thrust / 1e6, 0.5225, 1e-9);
        Near("2+2 HALF MN", Out(2, 2, 2, TorchRate.Half).Thrust / 1e6, 1.045, 1e-9);
        Near("2+4 HALF MN", Out(2, 4, 2, TorchRate.Half).Thrust / 1e6, 1.045 * 1.118034, 1e-6);
        Near("QUARTER km/s", Out(1, 1, 1, TorchRate.Quarter).ExhaustSpeed / 1000.0, 12000.0, 1e-12);
        Near("HALF km/s", Out(1, 1, 1, TorchRate.Half).ExhaustSpeed / 1000.0, 13200.0, 1e-12);
        True("a higher rate burns cleaner", Out(2, 2, 4, TorchRate.Full).ExhaustSpeed > Out(2, 2, 4, TorchRate.Half).ExhaustSpeed && Out(2, 2, 4, TorchRate.Half).ExhaustSpeed > Out(2, 2, 4, TorchRate.Quarter).ExhaustSpeed);

        Console.WriteLine("Plant: a second head, and no third");
        PlantConfig c = PlantConfig.Default;
        Near("two heads on a feeder: a quarter more energy", c.Burn(2.0) * c.Burn(2.0), 1.25, 1e-12);
        Near("  for a quarter more heat", Out(1, 2, 1, TorchRate.Full).CryoLoad / Out(1, 1, 1, TorchRate.Full).CryoLoad, 1.25, 1e-12);
        Near("half an extra head: an eighth more of each", c.Burn(1.5) * c.Burn(1.5), 1.125, 1e-12);
        Near("  2+3 heat over 2+2", Out(2, 3, 1, TorchRate.Full).CryoLoad / Out(2, 2, 1, TorchRate.Full).CryoLoad, 1.125, 1e-12);
        True("under one head's worth is not a slower burn", c.Burn(0.5) == 1.0);
        foreach (int[] b in new[] { new[] { 1, 3, 2 }, new[] { 1, 4, 2 }, new[] { 2, 5, 4 }, new[] { 2, 6, 4 }, new[] { 3, 7, 6 } })
            for (int m = 0; m < 4; m++)
            {
                PlantOutput more = Out(b[0], b[1], 3, (TorchRate)m), two = Out(b[0], b[2], 3, (TorchRate)m);
                bool order = true;
                for (int i = 0; i < 8; i++) if (more.Order[i].Feeder != two.Order[i].Feeder || more.Order[i].Heads != two.Order[i].Heads || more.Order[i].Heads > 2) order = false;
                True(b[0] + "+" + b[1] + " " + (TorchRate)m + " is " + b[0] + "+" + b[2] + ": thrust, fuel, heat, firing order, heads lit", more.Valid && more.Thrust == two.Thrust && more.ExhaustSpeed == two.ExhaustSpeed
                    && more.He3 == two.He3 && more.HeavyWater == two.HeavyWater && more.CryoLoad == two.CryoLoad && more.Ignition == two.Ignition && order && more.HeadsLit == b[2]);
            }
        PlantFit big = PlantFit.Stock(1, 1, 3); big.Lasers[0] = 3.0;
        PlantOutput bigOut = TorchPlant.Evaluate(big, TorchRate.Full, c), pair = Out(1, 2, 3, TorchRate.Full);
        True("one head rated 3 counts as 2", bigOut.Thrust == pair.Thrust && bigOut.CryoLoad == pair.CryoLoad);
        PlantFit odd = PlantFit.Stock(2, 2, 4); odd.Lasers[0] = 3.0;
        Near("  and the rest is not passed to the other feeder: 3 and 1 fly as 2+3", TorchPlant.Evaluate(odd, TorchRate.Full, c).Thrust, Out(2, 3, 4, TorchRate.Full).Thrust, 1e-12);

        Console.WriteLine("Plant: what each installation can hold at FULL");
        True("2+2 with four pumps holds 2+2", Out(2, 2, 4, TorchRate.Full).CryoLoad <= 1.0);
        True("  and 2+4 as well; three hold neither", Out(2, 4, 4, TorchRate.Full).CryoLoad <= 1.0 && Out(2, 4, 3, TorchRate.Full).CryoLoad > 1.0 && Out(2, 3, 3, TorchRate.Full).CryoLoad > 1.0);
        True("1+2 needs two pumps, and so do 1+3 and 1+4", Out(1, 2, 2, TorchRate.Full).CryoLoad <= 1.0 && Out(1, 3, 2, TorchRate.Full).CryoLoad <= 1.0 && Out(1, 4, 2, TorchRate.Full).CryoLoad <= 1.0 && Out(1, 2, 1, TorchRate.Full).CryoLoad > 1.0);
        True("2+3 with two pumps holds neither 2+3 nor 2+2", Out(2, 3, 2, TorchRate.Full).CryoLoad > 1.0 && Out(2, 2, 2, TorchRate.Full).CryoLoad > 1.0);
        True("1+2 on one pump holds HALF; 2+4 on two does", Out(1, 2, 1, TorchRate.Half).CryoLoad <= 1.0 && Out(2, 4, 2, TorchRate.Half).CryoLoad <= 1.0);
        Near("3+3 on its one stock pump: QUARTER is a twentieth over", Out(3, 3, 1, TorchRate.Quarter).CryoLoad, 1.05, 1e-12);
        True("no cooling: unavailable, not a division by zero", double.IsPositiveInfinity(Out(2, 2, 0, TorchRate.Half).CryoLoad));

        Console.WriteLine("Plant: ratings, not counts");
        PlantFit better = PlantFit.Stock(2, 3, 2); better.Cooling = 2 * 1.5;
        True("two pumps rated 1.5 let a 2+3 chassis hold 2+2 at FULL", TorchPlant.Evaluate(PlantFit.Stock(2, 2, 3), TorchRate.Full, c).CryoLoad <= 1.0 && better.Cooling >= 2.8);
        True("and still not 2+3 at FULL", TorchPlant.Evaluate(better, TorchRate.Full, c).CryoLoad > 1.0);
        PlantFit bank = PlantFit.Stock(2, 4, 3, 1); 
        True("four heads on one stock bank: two lit", TorchPlant.Evaluate(bank, TorchRate.Full, c).HeadsLit == 2);
        bank.HeadsPowered = 4.0;
        True("one bank rated for four lights all four", TorchPlant.Evaluate(bank, TorchRate.Full, c).HeadsLit == 4 && Math.Abs(TorchPlant.Evaluate(bank, TorchRate.Full, c).Ignition - 2.0) < 1e-9);
        PlantFit hot = PlantFit.Stock(1, 1, 5); hot.Lasers[0] = 2.0;
        Near("one head rated 2 burns as two stock heads do", TorchPlant.Evaluate(hot, TorchRate.Full, c).ExhaustSpeed, Out(1, 2, 5, TorchRate.Full).ExhaustSpeed, 1e-12);
        PlantFit fast = PlantFit.Stock(1, 1, 5); fast.Feeders[0] = 1.5;
        Near("a feeder rated 1.5 feeds half as much again", TorchPlant.Evaluate(fast, TorchRate.Full, c).PelletRate / Out(1, 1, 5, TorchRate.Full).PelletRate, 1.5, 1e-12);

        PlantFit quick = PlantFit.Stock(2, 2, 4); quick.Cycle = 1.25;
        PlantOutput q0 = Out(2, 2, 4, TorchRate.Full), q1 = TorchPlant.Evaluate(quick, TorchRate.Full, c);
        Near("a core that cycles a quarter faster: a quarter more thrust", q1.Thrust / q0.Thrust, 1.25, 1e-12);
        Near("and a quarter more heat, so it needs the cooling", q1.CryoLoad / q0.CryoLoad, 1.25, 1e-12);
        True("four stock pumps hold it; three would not", q1.CryoLoad <= 1.0 && q1.CryoLoad * 4.0 / 3.0 > 1.0);
        PlantFit fine = PlantFit.Stock(2, 2, 4); fine.Coils = 1.1;
        PlantOutput f1 = TorchPlant.Evaluate(fine, TorchRate.Full, c);
        True("better field coils: more from the same pellets, no more fuel or heat", Math.Abs(f1.ExhaustSpeed / q0.ExhaustSpeed - 1.1) < 1e-12 && f1.He3 == q0.He3 && f1.CryoLoad == q0.CryoLoad);

        Console.WriteLine("Plant: firing order and faults");
        PlantOutput h = Out(2, 3, 2, TorchRate.Half), fl = Out(2, 3, 2, TorchRate.Full);
        True("2+3 HALF fires on beats 1,3,5,7 as A B A B", h.Order[0].Feeder == 0 && h.Order[2].Feeder == 1 && h.Order[4].Feeder == 0 && h.Order[6].Feeder == 1 && h.Order[1].Feeder == -1);
        True("2+3: A's pellets take two heads, B's one", fl.Order[0].Heads == 2 && fl.Order[1].Heads == 1 && fl.Order[2].Heads == 2);
        True("1+3: every pellet takes two heads", Out(1, 3, 3, TorchRate.Full).Order[5].Heads == 2 && Out(1, 3, 3, TorchRate.Full).Order[5].Feeder == 0);
        Near("HALF to FULL doubles the He3", fl.He3 / h.He3, 2.0, 1e-9);
        True("two feeders, one powered head: no propulsion, no phantom stream", !Out(2, 1, 2, TorchRate.Full).Valid && Out(2, 1, 2, TorchRate.Full).Thrust == 0.0);
        PlantOutput short1 = Out(2, 3, 2, TorchRate.Full, null, 1);
        True("three heads on one bank: the third is dark, two feeders run", short1.Valid && short1.HeadsLit == 2 && Math.Abs(short1.Ignition - 1.0) < 1e-9);
        Near("three heads on one bank flies as 2+2", short1.Thrust / 1e6, 2.280, 1e-9);

        Console.WriteLine("Plant: standby and the ship");
        PlantOutput sb = Out(2, 3, 2, TorchRate.Standby), sb1 = Out(1, 1, 1, TorchRate.Standby);
        Near("standby shots a day", sb.PelletRate * 86400.0, 160.0, 1e-9);
        Near("standby He3 a day", sb.He3 * 86400.0, 4.8, 1e-9);
        Near("standby heavy water a day", sb.HeavyWater * 86400.0, 16.0, 1e-9);
        True("standby: no thrust, and the same whatever is fitted", sb.Thrust == 0.0 && sb.He3 == sb1.He3);
        Near("heavy water to He3 by mass", fl.HeavyWater / fl.He3, 10.0 / 3.0, 1e-9);
        Near("mass leaving the ship per pellet, kg", fl.MassLost / fl.PelletRate, 0.130, 1e-9);
        PlantFit p22 = PlantFit.Stock(2, 2, 4);
        Near("2+2 FULL, 85 t fuelled, g", TorchPlant.Gees(Out(2, 2, 4, TorchRate.Full), 84995.0), 2.7354, 1e-4);
        True("safety off, fuelled, a 3 g crew can take FULL", TorchPlant.Allowed(p22, TorchRate.Full, 84995.0, 3.0, false, c) == TorchRate.Full);
        True("near empty, the autopilot has stepped down to HALF", TorchPlant.Allowed(p22, TorchRate.Full, 45000.0, 3.0, false, c) == TorchRate.Half);
        True("it never steps below QUARTER while burning", TorchPlant.Allowed(p22, TorchRate.Full, 1000.0, 3.0, false, c) == TorchRate.Quarter);
        True("and never steps up past what was selected", TorchPlant.Allowed(p22, TorchRate.Half, 84995.0, 3.0, false, c) == TorchRate.Half);
        True("STANDBY stays STANDBY", TorchPlant.Allowed(p22, TorchRate.Standby, 84995.0, 3.0, true, c) == TorchRate.Standby);

        Console.WriteLine("Plant: the safety");
        True("safety on holds a 3 g crew to 2 g: FULL at 85 t (2.74 g) becomes HALF", TorchPlant.Allowed(p22, TorchRate.Full, 84995.0, 3.0, true, c) == TorchRate.Half);
        True("safety on, a heavier ship under 2 g keeps FULL", TorchPlant.Allowed(p22, TorchRate.Full, 120000.0, 3.0, true, c) == TorchRate.Full);
        PlantFit thin = PlantFit.Stock(2, 2, 2);
        True("safety on passes over a rate the cooling cannot hold", TorchPlant.Allowed(thin, TorchRate.Full, 200000.0, 3.0, true, c) == TorchRate.Half && !TorchPlant.Holds(thin, TorchRate.Full, c));
        True("safety off: off is off, heat and all", TorchPlant.Allowed(thin, TorchRate.Full, 200000.0, 3.0, false, c) == TorchRate.Full);

        Console.WriteLine("Plant: whole trips through the course planner (reference ship: 39.79 t dry, 85 t fuelled; safety off)");
        TorchLimits off; off.TorchSafety = false; off.Overdrive = true; off.OutputCap = 1.0;
        TorchState js = Ship(39790.0, 10432.0, 34773.0);
        TorchHardware sprint = Hw(2, 2, 4).OnPlant(PlantFit.Stock(2, 2, 4), TorchRate.Full, c);
        TorchHardware haul = Hw(3, 1, 3).OnPlant(PlantFit.Stock(1, 3, 3), TorchRate.Full, c);
        StraightCourse a3 = TorchCourse.RestToRest(js, sprint, off, 3.0, 0.3 * AU, 1e12, Cfg);
        StraightCourse b3 = TorchCourse.RestToRest(js, haul, off, 3.0, 0.3 * AU, 1e12, Cfg);
        StraightCourse a5 = TorchCourse.RestToRest(js, sprint, off, 5.0, 0.3 * AU, 1e12, Cfg);
        True("the planner finds all three courses", a3.Ok && b3.Ok && a5.Ok);
        // Hours worked apart from this code, leg by leg from the figures above. Before 24 December 2026: 27.2, 27.4 and 22.2. The 2+2 gains a
        // fifth in thrust, but at 3 g leaves FULL at 77.5 t instead of 64.6 t. The 1+3 loses its third head: 1.275 MN, was 1.378.
        Near("0.3 AU, 3 g crew, 2+2 with four pumps: hours", (a3.AccelTime + a3.CoastTime + a3.BrakeTime) / 3600.0, 26.91, 1e-3);
        Near("0.3 AU, 3 g crew, 1+3 with three pumps, flying as 1+2: hours", (b3.AccelTime + b3.CoastTime + b3.BrakeTime) / 3600.0, 28.38, 1e-3);
        Near("0.3 AU, 5 g crew, 2+2 with four pumps: hours", (a5.AccelTime + a5.CoastTime + a5.BrakeTime) / 3600.0, 20.47, 1e-3);
        double unused = 0.0;
        TorchResult leg = TorchCourse.BurnThrough(js, sprint, off, TorchCourse.BurnTo(1.0, 0.0, 3.0, 1e9), Cfg, ref unused);
        True("a 3 g crew on the sprinter is never over 3 g by more than the last step leaves", leg.GEnd <= 3.0 + 1e-6 || leg.XEnd < 0.3);
        TorchLimits on = off; on.TorchSafety = true;
        TorchResult safe = TorchModel.Step(js, sprint, on, TorchCourse.BurnTo(1.0, 0.0, 3.0, 0.0), Cfg);
        Near("safety on: the sprinter starts at HALF, 85 t", safe.GStart, 1.045e6 / 84995.0 / 9.81, 1e-9);
        True("and is held under 2 g", safe.GEnd <= 2.0 + 1e-9);

        PlotPeak(js, sprint, off, on, c);
        Limiter(sprint, off, on, c);
        StepDown(js, sprint, off, on);
        OneSource();
        Slices(c);
        Settling();
    }

    /// <summary>A course is worked out as whole burns and then laid as waypoints, each burn cut in slices. The slices have to add up to the burn, wherever a step down falls among them.</summary>
    private static void Slices(PlantConfig c)
    {
        Console.WriteLine("Plant: a burn laid in slices is the burn that was planned");
        TorchHardware hw = Hw(2, 2, 6).OnPlant(PlantFit.Stock(2, 2, 6), TorchRate.Full, c);
        double worst = 0.0, unused = 0.0;
        for (double peak = 130000.0; peak < 145000.0; peak += 50.0)
        {
            TorchState s = Ship(64552.0, 10241.0, 44087.0);
            StraightCourse run = TorchCourse.RestToRest(s, hw, Limits(true, false, 1.0), 3.0, 1e11, peak, Cfg);
            System.Collections.Generic.List<double> spans = new System.Collections.Generic.List<double>();
            Rails.Cut(spans, run.AccelTime, 10, 2, 0);
            foreach (double span in spans) s = TorchCourse.BurnThrough(s, hw, Limits(true, false, 1.0), Burn(3.0, span), Cfg, ref unused).State;
            worst = Math.Max(worst, Math.Abs(s.Vx - run.Peak));
        }
        True("300 burns that step down from FULL to HALF on the way: each ends at the speed planned (worst " + worst.ToString("G3") + " m/s; was 1,000)", worst < 1e-3);

        // The other two plants judge their limit and time their next step by the same g.
        PlantFit ring = PlantFit.Ring(); ring.RingFloor = true;
        TorchConfig deuterium = Cfg.OnRing();
        hw = Hw(0, 0, 0).OnPlant(ring, TorchRate.Full, c);
        worst = 0.0; int stepped = 0, courses = 0;
        foreach (double g in new[] { 1.0, 1.5, 1.9, 3.0 })
        for (double dry = 100000.0; dry < 200000.0; dry += 1370.0)
        {
            TorchState s = Ship(dry, 7990.0, 4990.0), s0 = s;
            StraightCourse run = TorchCourse.RestToRest(s, hw, Limits(true, false, 1.0), g, 3e9, 1e9, deuterium);
            courses++;
            if (TorchPlant.Allowed(ring, TorchRate.Full, s.WetMass, g, true, c) != TorchPlant.Allowed(ring, TorchRate.Full, 0.99 * s.WetMass, g, true, c)) stepped++;
            System.Collections.Generic.List<double> spans = new System.Collections.Generic.List<double>();
            Rails.Cut(spans, run.AccelTime, 10, 2, 0);
            foreach (double span in spans) s = TorchCourse.BurnThrough(s, hw, Limits(true, false, 1.0), Burn(g, span), deuterium, ref unused).State;
            worst = Math.Max(worst, Math.Abs(s.Vx - run.Peak));
        }
        True(courses + " with the ring, below and past its economical mark, its lever easing back on " + stepped + ": the same (worst " + worst.ToString("G3") + " m/s)", worst < 0.1 && stepped > courses / 2);
        hw = Hw(1, 0, 6).OnPlant(PlantFit.Rail(7, 1.0, 6.0), TorchRate.Full, c);
        worst = 0.0;
        for (double dry = 60000.0; dry < 160000.0; dry += 1370.0)
        {
            TorchState s = Ship(dry, 10000.0, 42000.0);
            StraightCourse run = TorchCourse.RestToRest(s, hw, Limits(false, true, 1.0), 1e6, 1e10, 1e9, Cfg);
            System.Collections.Generic.List<double> spans = new System.Collections.Generic.List<double>();
            Rails.Cut(spans, run.AccelTime, 10, 2, 0);
            foreach (double span in spans) s = TorchCourse.BurnThrough(s, hw, Limits(false, true, 1.0), Burn(1e6, span), Cfg, ref unused).State;
            worst = Math.Max(worst, Math.Abs(s.Vx - run.Peak));
        }
        True("  and with the beamline, which has no step to take (worst " + worst.ToString("G3") + " m/s)", worst < 0.1);
    }

    private static void Settling()
    {
        Console.WriteLine("A length of flight that gives itself back");
        int asked = 0; double last = 0.0, blocked = 0.0;
        Func<Func<double, double>, double, double> find = (f, guess) => { asked = 0; return Settle.Find(guess, t => { asked++; last = t; return f(t); }, t => t > blocked, false); };
        Near("one that settles by itself", find(t => 5000.0 + 0.01 * t, 3000.0), 5000.0 / 0.99, 1e-4);
        // Fed back as the game does it, this one swings ever wider: its answer changes faster than the length does.
        Func<double, double> swings = t => 9000.0 + 700.0 * Math.Sin(t / 300.0);
        double got = find(swings, 8000.0);
        True("one that would swing for ever (" + asked + " tries)", Math.Abs(swings(got) - got) < Settle.Close && last == got);
        Func<double, double> jumps = t => t < 6000.0 ? 6400.0 : 5700.0;
        got = find(jumps, 5000.0);
        True("one that jumps over the answer: a course that is over early, and asked for last (" + asked + " tries)", jumps(got) == 5700.0 && got < 6300.0 && last == got);
        blocked = 6500.0;
        got = find(jumps, 5000.0);
        True("  or the next one, where that would drift into something", got > 6500.0 && got < 7500.0 && last == got);
        find(t => t < 40000.0 ? t + 9000.0 : t + 4000.0, 5000.0);
        True("one with no answer is given up after " + asked + " tries, so that the console does not hang", asked <= 18);
        True("no course at all ends it at once", find(t => double.NaN, 5000.0) == 5000.0 && asked == 1);
    }

    /// <summary>A ship that steps down as it lightens: the speed change left aboard, and a course the drive model did not plot, against the same burn flown by the planner.</summary>
    private static void StepDown(TorchState js, TorchHardware sprint, TorchLimits off, TorchLimits on)
    {
        Console.WriteLine("Step-down: the speed change left aboard (2+2, 85 t fuelled, 39.79 t dry)");
        // By hand: exhaust speed over all that leaves the ship is 5/13 of the pellet's. FULL holds 3 g down to 2.28 MN / (3 x 9.81) = 77.47 t; HALF does the rest.
        double full = 14.4e6 * 5.0 / 13.0, half = 13.2e6 * 5.0 / 13.0, quarter = 12.0e6 * 5.0 / 13.0, wet = js.WetMass, g0 = 9.81;
        double spent = wet - 1.3 * js.D2O;        // the heavy water runs out first, by a third of a kilogram: 130 g leaves the ship for each 100 g of it
        double at3 = 2.28e6 / (3.0 * g0), at2 = 1.045e6 / (2.0 * g0);
        double want3 = full * Math.Log(wet / at3) + half * Math.Log(at3 / spent);
        double left3 = TorchCourse.DeltaVAboard(js, sprint, off, 3.0, Cfg);
        Near("limiter at 3 g: FULL, then HALF, km/s", left3 / 1000.0, want3 / 1000.0, 1e-6);
        double all = full * Math.Log(wet / spent);
        Near("limiter at 8 g: FULL to the end", TorchCourse.DeltaVAboard(js, sprint, off, 8.0, Cfg), all, 1e-6);
        True("  which is what the gauge used to say at any setting, 7% over at 3 g", all / left3 > 1.07 && all / left3 < 1.09);
        Near("safety on: HALF, then QUARTER", TorchCourse.DeltaVAboard(js, sprint, on, 3.0, Cfg), half * Math.Log(wet / at2) + quarter * Math.Log(at2 / spent), 1e-6);
        TorchState s = js; double flown = 0.0;
        for (int i = 0; i < 2000 && s.D2O > 1e-6; i++) { TorchResult r = TorchModel.Advance(s, sprint, off, Burn(3.0, 300.0), Cfg); flown += r.DeltaV; s = r.State; }
        Near("the same course flown in five-minute slices", flown, left3, 1e-6);
        StraightCourse inside = TorchCourse.RestToRest(js, sprint, off, 3.0, 5.0 * AU, 0.4995 * left3, Cfg), beyond = TorchCourse.RestToRest(js, sprint, off, 3.0, 5.0 * AU, 0.5005 * left3, Cfg);
        True("a course needing just under it is inside the tanks, one needing just over is short", inside.Ok && inside.He3Short == 0.0 && beyond.Ok && beyond.He3Short > 0.0);
        Near("no fuel, none left", TorchCourse.DeltaVAboard(Ship(39790.0, 0.0, 0.0), sprint, off, 3.0, Cfg), 0.0, 0.0);
        TorchHardware old = Hw(2, 2, 2);
        Near("the continuous drive's is the plain rocket equation, as before", TorchCourse.DeltaVAboard(js, old, off, 3.0, Cfg), TorchLedger.DeltaVAvailable(wet, js.He3, js.D2O, TorchLedger.ExhaustVelocity(old, Cfg), Cfg), 1e-12);

        Console.WriteLine("Step-down: a course the drive model did not plot");
        double dv = 2.0e6, unused = 0.0;
        TorchResult plan = TorchCourse.BurnThrough(js, sprint, off, TorchCourse.BurnTo(1.0, 0.0, 3.0, dv), Cfg, ref unused);
        TorchState b = js; double billed = 0.0;
        for (int i = 0; i < 10; i++) billed += TorchCourse.HeldStretch(ref b, sprint, off, 3.0 * g0, dv / 10.0, Cfg);
        Near("ten stretches held at 3 g cost what the planner's 3 g burn does, kg of helium-3", billed, plan.He3Used, 1e-6);
        double end = at3 * Math.Exp(-(dv - full * Math.Log(wet / at3)) / half);
        Near("  which is FULL's exhaust to 77.5 t and HALF's from there", billed, (wet - end) * 3.0 / 13.0, 1e-6);
        True("  and more than FULL's all the way, as it was billed", billed > 1.03 * TorchLedger.MassForDeltaV(wet, dv, full) * 3.0 / 13.0);
        TorchState heavy = js;
        Near("a stretch held at 1 g is billed at QUARTER's", TorchCourse.HeldStretch(ref heavy, sprint, off, g0, 1.0e5, Cfg), wet * (1.0 - Math.Exp(-1.0e5 / quarter)) * 3.0 / 13.0, 1e-9);
        Near("  and leaves the ship that much lighter", wet - heavy.WetMass, wet * (1.0 - Math.Exp(-1.0e5 / quarter)), 1e-9);

        Console.WriteLine("Step-down: a plot that asks for more than the tanks hold");
        double over = 0.0;
        TorchResult ghost = TorchCourse.BurnThrough(Ship(39790.0, 0.0, 0.0), sprint, off, TorchCourse.BurnTo(1.0, 0.0, 3.0, 1.0e5), Cfg, ref over);
        Near("empty at 39.79 t under 3 g it runs at HALF, s", ghost.Elapsed, 1.0e5 * 39790.0 / 1.045e6, 1e-9);
        Near("  and the shortfall is HALF's helium-3 for that long, kg", over, 0.0475 * 1.0e5 * 39790.0 / 1.045e6, 1e-9);
        Near("  at the 2.68 g HALF gives there", ghost.GPeak, 1.045e6 / 39790.0 / g0, 1e-9);
    }

    /// <summary>The pellet is the one source of the fuel split and FULL of the exhaust speed: the older drive's figures must be the plant's.</summary>
    private static void OneSource()
    {
        Console.WriteLine("One source: the fuel split and the exhaust speed");
        TorchConfig t = new TorchConfig();
        PlantOutput o = Out(1, 1, 2, TorchRate.Full);
        Near("helium-3's share of what burns: 30 g of 50", t.He3Fraction, 0.6, 1e-12);
        Near("heavy water per helium-3: 100 g to 30", t.D2OPerHe3, 10.0 / 3.0, 1e-12);
        Near("oxygen per helium-3: 80 g to 30", t.OxygenPerHe3, 8.0 / 3.0, 1e-12);
        Near("mass lost per helium-3: 130 g to 30", t.MassPerHe3, 13.0 / 3.0, 1e-12);
        Near("the plant draws the same heavy water", o.HeavyWater / o.He3, t.D2OPerHe3, 1e-12);
        Near("  and loses the same mass", o.MassLost / o.He3, t.MassPerHe3, 1e-12);
        Near("  and burns the same share", o.He3 * o.ExhaustSpeed / o.Thrust, t.He3Fraction, 1e-12);
        Near("the older drive's exhaust is the plant's at FULL, m/s", t.DirectedVelocity, 14400000.0, 1e-12);
        Near("  as the plant runs", o.ExhaustSpeed, t.DirectedVelocity, 1e-12);
        Near("  and over everything that leaves the ship", TorchLedger.ExhaustVelocity(Hw(1, 1, 2).OnPlant(PlantFit.Stock(1, 1, 2), TorchRate.Full, null), t), TorchLedger.ExhaustVelocity(Hw(1, 1, 2), t), 1e-12);
    }

    /// <summary>The course limiter's scale: what the lever reads anywhere on it, old settings carried over, bad lists refused, and plans at the extremes.</summary>
    private static void Limiter(TorchHardware sprint, TorchLimits off, TorchLimits on, PlantConfig c)
    {
        Console.WriteLine("Limiter: a continuous lever on a scale engraved in g");
        bool valid;
        double[] p = LimiterScale.Parse(LimiterScale.DefaultText, out valid);
        True("the standard marks read: 1, 1.5, 2, 3, 4, 5, 6, 8", valid && p.Length == 8 && p[0] == 1.0 && p[1] == 1.5 && p[3] == 3.0 && p[7] == 8.0);
        Near("bottom of travel is the lowest mark, 1 g", LimiterScale.GAt(p, 0.0), 1.0, 1e-12);
        Near("top of travel is the highest mark, 8 g", LimiterScale.GAt(p, 1.0), 8.0, 1e-12);
        bool marks = true;
        for (int i = 0; i < p.Length; i++) if (Math.Abs(LimiterScale.GAt(p, LimiterScale.Travel(i, p.Length)) - p[i]) > 1e-9) marks = false;
        True("at each mark, evenly spaced, the lever reads that mark's value", marks && Math.Abs(LimiterScale.Travel(1, 8) - 1.0 / 7.0) < 1e-12);
        Near("halfway between the 3 and 4 marks: 3.5 g", LimiterScale.GAt(p, 3.5 / 7.0), 3.5, 1e-9);
        Near("halfway between the 6 and 8 marks: 7 g", LimiterScale.GAt(p, 6.5 / 7.0), 7.0, 1e-9);
        Near("a quarter of the way from 1 to 1.5: 1.125 g", LimiterScale.GAt(p, 0.25 / 7.0), 1.125, 1e-9);
        Near("past the bottom reads as the bottom", LimiterScale.GAt(p, -0.5), 1.0, 1e-12);
        Near("past the top reads as the top", LimiterScale.GAt(p, 1.5), 8.0, 1e-12);
        Near("3.5 g stands halfway between the 3 and 4 marks", LimiterScale.TravelOf(p, 3.5), 3.5 / 7.0, 1e-12);
        Near("7 g stands halfway between the 6 and 8 marks", LimiterScale.TravelOf(p, 7.0), 6.5 / 7.0, 1e-12);
        Near("a limit under the scale stands at the bottom", LimiterScale.TravelOf(p, 0.2), 0.0, 1e-12);
        Near("a limit over the scale stands at the top", LimiterScale.TravelOf(p, 12.0), 1.0, 1e-12);
        bool round = true, roundG = true;
        for (int k = 0; k <= 200; k++)
        {
            float t = k / 200f;          // the slider's own float
            double g = LimiterScale.GAt(p, t);
            double back = LimiterScale.TravelOf(p, LimiterScale.Read(LimiterScale.Write(g)));
            if (Math.Abs(back - t) > 1e-9) round = false;
            if (Math.Abs(LimiterScale.GAt(p, back) - g) > 1e-9) roundG = false;
        }
        True("round trip: lever -> stored g -> lever comes back to the same place", round);
        True("  and reads the same g", roundG);
        bool rising = true;
        for (int k = 1; k <= 700; k++) if (!(LimiterScale.GAt(p, k / 700.0) > LimiterScale.GAt(p, (k - 1) / 700.0))) rising = false;
        True("the limit rises all the way up the travel", rising);
        double[] q = LimiterScale.Parse("2, 2.5, 6");
        Near("other marks: halfway up 2, 2.5, 6 is the 2.5 mark", LimiterScale.GAt(q, 0.5), 2.5, 1e-12);
        Near("  three quarters up is halfway from 2.5 to 6: 4.25 g", LimiterScale.GAt(q, 0.75), 4.25, 1e-12);
        Near("  4.25 g stands three quarters up", LimiterScale.TravelOf(q, 4.25), 0.75, 1e-12);
        Near("  a new lever on them stands at 3 g", LimiterScale.DefaultG(q), 3.0, 1e-12);
        double[] hi = LimiterScale.Parse("4, 6, 8");
        Near("marks starting above 3 g: a new lever stands at the bottom, 4 g", LimiterScale.DefaultG(hi), 4.0, 1e-12);
        Near("a new lever on the standard marks stands at 3 g", LimiterScale.DefaultG(p), 3.0, 1e-12);
        Near("  which is the 3 g mark", LimiterScale.TravelOf(p, LimiterScale.DefaultG(p)), 3.0 / 7.0, 1e-12);
        Near("a stored limit no longer on a narrower scale is kept to its end", LimiterScale.Clamp(LimiterScale.Parse("1, 2, 4"), 7.0), 4.0, 1e-12);
        True("legends: 1, 1.5, 8", LimiterScale.Legend(1.0) == "1" && LimiterScale.Legend(1.5) == "1.5" && LimiterScale.Legend(8.0) == "8");
        True("a stored limit reads back exactly", LimiterScale.Read(LimiterScale.Write(3.4285714285714284)) == 3.4285714285714284 && double.IsNaN(LimiterScale.Read("fast")) && double.IsNaN(LimiterScale.Read(null)));

        Console.WriteLine("Limiter: an old slider setting carried over (old top 6 g)");
        Near("full slider: 6 g", LimiterScale.FromOldG(p, 1.0, 6.0), 6.0, 1e-12);
        Near("half slider: 3 g", LimiterScale.FromOldG(p, 0.5f, 6.0), 3.0, 1e-12);
        Near("0.6 of 6 g: 3.6 g exactly, no rounding to a mark", LimiterScale.FromOldG(p, 0.6, 6.0), 3.6, 1e-12);
        Near("0.1 of 6 g is under the scale: its bottom, 1 g", LimiterScale.FromOldG(p, 0.1, 6.0), 1.0, 1e-12);
        Near("an old top of 20 g at full slider: the scale's top, 8 g", LimiterScale.FromOldG(p, 1.0, 20.0), 8.0, 1e-12);
        Near("a figure past the slider's end reads as its end", LimiterScale.FromOldG(p, 3.0, 6.0), 6.0, 1e-12);

        Console.WriteLine("Limiter: lists refused for the standard one");
        string[] bad = { null, "", "3", "1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11", "1, 3, 2", "1, 1, 2", "0.05, 1", "1, 25", "1, fast", "1,,2", "1, NaN", "-1, 2" };
        foreach (string b in bad)
        {
            double[] got = LimiterScale.Parse(b, out valid);
            True("  \"" + (b ?? "(none)") + "\" gives the standard list", !valid && got.Length == 8 && got[7] == 8.0);
        }
        double[] two = LimiterScale.Parse("1.5, 2.5", out valid);
        True("two marks are enough", valid && two.Length == 2 && two[1] == 2.5);
        double[] ten = LimiterScale.Parse("0.1, 1, 2, 3, 4, 5, 6, 7, 8, 20", out valid);
        True("ten marks, 0.1 to 20 g, are allowed", valid && ten.Length == 10 && ten[0] == 0.1 && ten[9] == 20.0);
        double[] marked = LimiterScale.Parse("2; 4g; 6 G", out valid);
        True("semicolons and a trailing g are read", valid && marked.Length == 3 && marked[1] == 4.0 && marked[2] == 6.0);
        True("ten marks lay out evenly too", Math.Abs(LimiterScale.Travel(1, 10) - 1.0 / 9.0) < 1e-12 && Math.Abs(LimiterScale.GAt(ten, LimiterScale.Travel(8, 10)) - 8.0) < 1e-12);
        Near("  and halfway between the 8 and 20 marks reads 14 g", LimiterScale.GAt(ten, 8.5 / 9.0), 14.0, 1e-9);

        Console.WriteLine("Limiter: plans at the top of the scale (2+2 with four pumps on a light ship, 31 t fuelled)");
        double eight = LimiterScale.Top(p), g0 = Cfg.G0;
        PlantOutput full = Out(2, 2, 4, TorchRate.Full);
        TorchState light = Ship(18000.0, 3000.0, 10000.0);
        True("  FULL starts under 8 g", TorchPlant.Gees(full, light.WetMass) < eight);
        double burn = 0.8 * 13000.0 / full.MassLost;
        CoursePeak p8 = new CoursePeak();
        TorchState e8 = PeakBurn(light, sprint, off, eight, burn, 10, p8);
        True("  and FULL would pass 8 g by the burn's end", full.Thrust / e8.WetMass / g0 > eight);
        Near("safety off at 8 g: the plan steps down and peaks at 8 g", p8.Whole, eight, 1e-6);
        True("  never above it", p8.Whole <= eight + 1e-6);
        double seven = LimiterScale.GAt(p, 6.5 / 7.0);
        CoursePeak p7 = new CoursePeak();
        PeakBurn(light, sprint, off, seven, burn, 10, p7);
        Near("  the lever halfway between the 6 and 8 marks asks 7 g", seven, 7.0, 1e-9);
        True("  FULL (7.5 g here) is over it from the start, so the plan opens a rate lower and never passes 7 g", p7.Any && p7.Whole <= seven + 1e-6 && p7.Whole < TorchPlant.Gees(full, light.WetMass));
        double unused = 0.0;
        TorchResult leg = TorchCourse.BurnThrough(light, sprint, off, TorchCourse.BurnTo(1.0, 0.0, eight, 1e9), Cfg, ref unused);
        True("a whole 8 g burn ends stepped down, under 8 g or at QUARTER", leg.GEnd <= eight + 1e-6 || leg.XEnd < 0.3);
        StraightCourse c8 = TorchCourse.RestToRest(light, sprint, off, eight, 0.05 * AU, 1e12, Cfg);
        StraightCourse c3 = TorchCourse.RestToRest(light, sprint, off, 3.0, 0.05 * AU, 1e12, Cfg);
        True("an 8 g course is found, and is quicker than a 3 g one", c8.Ok && c3.Ok && c8.AccelTime + c8.CoastTime + c8.BrakeTime < c3.AccelTime + c3.CoastTime + c3.BrakeTime);
        CoursePeak s8 = new CoursePeak();
        PeakBurn(light, sprint, on, eight, burn, 10, s8);
        True("safety on with the lever at 8 g: the plan never passes 2 g", s8.Any && s8.Whole <= TorchPlant.SafetyGees + 1e-9);
        CoursePeak s6 = new CoursePeak();
        PeakBurn(light, sprint, on, LimiterScale.G(p, 6), burn, 10, s6);
        Near("  nor at 6 g: the same plan as at 8 g", s6.Whole, s8.Whole, 1e-12);
        CoursePeak low = new CoursePeak();
        PeakBurn(light, sprint, off, LimiterScale.G(p, 0), burn, 10, low);
        True("at 1 g the plan runs at QUARTER, which is more than 1 g here: there is no gentler torch", low.Whole > 1.0 && low.Whole <= TorchPlant.Gees(Out(2, 2, 4, TorchRate.Quarter), 18000.0) + 1e-9);
    }

    /// <summary>Flies a burn as the plotter lays it, in slices, noting each slice's peak as the plotter does.</summary>
    private static TorchState PeakBurn(TorchState s, TorchHardware hw, TorchLimits lim, double g, double seconds, int slices, CoursePeak peak)
    {
        double unused = 0.0;
        for (int i = 0; i < slices; i++)
        {
            TorchCommand cmd = Burn(g, seconds / slices);
            TorchState before = s;
            TorchResult r = TorchCourse.BurnThrough(before, hw, lim, cmd, Cfg, ref unused);
            s = r.State; s.Epoch = before.Epoch + seconds / slices;
            peak.Note(s.Epoch, r.GPeak);
        }
        return s;
    }

    private static void PlotPeak(TorchState js, TorchHardware sprint, TorchLimits off, TorchLimits on, PlantConfig c)
    {
        Console.WriteLine("Plan: the course plot's peak acceleration (reference ship, 85 t fuelled)");
        PlantOutput full = Out(2, 2, 4, TorchRate.Full), half = Out(2, 2, 4, TorchRate.Half);
        double g0 = Cfg.G0;       // the model's own g, which the peak is reckoned in
        double six = LimiterScale.G(LimiterScale.Default, 6);      // the limiter's 6 g position, where the old full-scale slider stood
        Near("  the limiter's seventh position is 6 g", six, 6.0, 1e-12);
        // Safety off, 6 g allowed: FULL all the way. A long burn that takes the ship from 85 t to about 50 t peaks at its end.
        double longBurn = 0.85 * (js.WetMass - 50000.0) / full.MassLost;
        CoursePeak p1 = new CoursePeak();
        TorchState e1 = PeakBurn(js, sprint, off, six, longBurn, 10, p1);
        True("  a long burn loses a lot of mass", e1.WetMass < 0.7 * js.WetMass);
        Near("safety off, long burn: peak is thrust over end-of-burn mass", p1.Whole, full.Thrust / e1.WetMass / g0, 1e-9);
        True("  well above the start figure the plot used to show", p1.Whole > 1.4 * TorchPlant.Gees(full, js.WetMass));
        CoursePeak p2 = new CoursePeak();
        TorchState e2 = PeakBurn(js, sprint, off, six, 60.0, 10, p2);
        Near("safety off, short burn: peak about equal to start", p2.Whole, TorchPlant.Gees(full, js.WetMass), 1e-3);
        Near("  and exactly thrust over its end mass", p2.Whole, full.Thrust / e2.WetMass / g0, 1e-9);
        // Safety on: 2 g at most. The sprinter starts at HALF and the peak is HALF over the end mass, never above 2 g.
        CoursePeak p3 = new CoursePeak();
        TorchState e3 = PeakBurn(js, sprint, on, six, 0.85 * (js.WetMass - 50000.0) / half.MassLost, 10, p3);
        True("safety on, long burn: never shown over the 2 g cap", p3.Whole <= 2.0 + 1e-9);
        Near("  peak is HALF over end-of-burn mass", p3.Whole, half.Thrust / e3.WetMass / g0, 1e-9);
        CoursePeak p4 = new CoursePeak();
        PeakBurn(js, sprint, on, six, 60.0, 10, p4);
        Near("safety on, short burn: peak about equal to start", p4.Whole, TorchPlant.Gees(half, js.WetMass), 1e-3);
        // A burn that reaches the cap partway steps down there: the peak is the cap, reached inside a slice, not the slice's end.
        CoursePeak p5 = new CoursePeak();
        PeakBurn(js, sprint, on, six, 2.0 * (js.WetMass - half.Thrust / (2.0 * g0)) / half.MassLost, 3, p5);
        Near("safety on, a burn that reaches 2 g and steps down: peak is the cap", p5.Whole, 2.0, 1e-6);
        CoursePeak p6 = new CoursePeak();
        PeakBurn(js, sprint, off, 3.0, longBurn, 10, p6);
        Near("safety off under a 3 g limit: the plan steps down and peaks at the limit", p6.Whole, 3.0, 1e-6);
        // Burns ahead and behind: the figure for the rest of a course is the most still to come.
        CoursePeak p7 = new CoursePeak();
        p7.Note(100.0, 4.0); p7.Note(200.0, 3.0); p7.Note(300.0, 3.5);
        Near("still to come: the later burns only", p7.From(150.0), 3.5, 1e-12);
        Near("every burn behind: the whole course's", p7.From(400.0), 4.0, 1e-12);
        True("a coast or nothing at all notes nothing", !new CoursePeak().Any);
    }

    private static void Main()
    {
        Plant();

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
        // Worked apart from this code. At 12,000 km/s it was 18.90, 16.99, 14.44, 50.34 h and 9,438 kg: the same thrust now spends a sixth less, so the ship stays heavier.
        Near("accelerating, h", v.AccelTime / 3600.0, 19.41, 1e-3);
        Near("coasting, h", v.CoastTime / 3600.0, 16.29, 1e-3);
        Near("braking, h", v.BrakeTime / 3600.0, 14.94, 1e-3);
        Near("total, h", v.TotalTime / 3600.0, 50.64, 1e-3);
        Near("helium used, kg", v.He3Used, 8306.0, 1e-3);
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
            Near("exhaust velocity, km/s", ve / 1000.0, 14400.0 * (5.0 / 3.0) / (13.0 / 3.0), 1e-9);
            Near("helium at rated output, kg/s", rate, 2 * 652365.0 / 14400000.0 * 0.6, 1e-9);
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
        Console.WriteLine("Climbing course");
        {
            TorchConfig k_big = new TorchConfig(); k_big.RatedThrustPerFeeder = 1400000.0;
            TorchHardware k_hw = TorchHardware.From(2, 99, 2, 99, 2, true, k_big);
            TorchState k_bal = Ship(39790, 10432, 34773);
            TorchLimits k_open = Limits(false, false, 1.0), k_safe = Limits(true, false, 1.0);
            double k_far = 1.2 * AU;
            // A speed limit the tanks and the distance both allow is simply flown.
            StraightCourse c12 = TorchCourse.RestToRest(k_bal, k_hw, k_open, 6.0, k_far, 1200000.0, k_big);
            TransferPlan t12 = TorchTransfer.RestToRest(k_bal, k_hw, k_open, k_far, 6.0, 1200000.0, 0, 0, k_big);
            True("1,200 km/s limit is flown as asked, inside the tanks", c12.Ok && c12.He3Short == 0.0 && Math.Abs(c12.Peak - 1200000.0) < 1e-6);
            Near("and matches the transfer planner, time", c12.AccelTime + c12.CoastTime + c12.BrakeTime, t12.TotalTime, 1e-9);
            True("braking is shorter than the run-up (the ship is lighter)", c12.BrakeTime < c12.AccelTime && c12.BrakeDist < c12.AccelDist);
            Near("the three legs cover the distance", c12.AccelDist + c12.CoastDist + c12.BrakeDist, k_far, 1e-12);
            // No limit: the distance decides (a straight flip), and the plot says how far short the tanks are. It does not refuse.
            StraightCourse cMax = TorchCourse.RestToRest(k_bal, k_hw, k_open, 6.0, k_far, 30000000.0, k_big);
            double k_ve = TorchLedger.ExhaustVelocity(k_hw, k_big);
            double aboard = TorchLedger.DeltaVAvailable(k_bal.WetMass, k_bal.He3, k_bal.D2O, k_ve, k_big);
            True("with no speed limit the plot is a flip with no coast", cMax.Ok && cMax.CoastDist < k_far * 1e-6);
            True("that flip needs more speed change than is aboard, and says so", 2.0 * cMax.Peak > aboard && cMax.He3Short > 0.0);
            // Just inside the tanks: nothing short. Just outside: a little short.
            StraightCourse cIn = TorchCourse.RestToRest(k_bal, k_hw, k_open, 6.0, k_far, 0.499 * aboard, k_big);
            StraightCourse cOut = TorchCourse.RestToRest(k_bal, k_hw, k_open, 6.0, k_far, 0.51 * aboard, k_big);
            True("a peak of just under half the speed change aboard is covered", cIn.Ok && cIn.He3Short == 0.0);
            True("just over half is short by a little (" + cOut.He3Short.ToString("0") + " kg helium-3)", cOut.Ok && cOut.He3Short > 0.0 && cOut.He3Short < 0.05 * k_bal.He3);
            // Past empty the burn carries on at the empty ship's mass: the shortfall is thrust times time over exhaust speed.
            {
                double over = 0.0;
                TorchState emptyShip = Ship(39790, 0, 0);
                TorchResult ghost = TorchCourse.BurnThrough(emptyShip, k_hw, k_open, TorchCourse.BurnTo(1, 0, 2.0, 100000.0), k_big, ref over);
                Near("burning on empty: time is speed over g", ghost.Elapsed, 100000.0 / (2.0 * k_big.G0), 1e-12);
                Near("burning on empty: shortfall is the fuel that thrust would draw", over, 2.0 * k_big.G0 * 39790 * ghost.Elapsed / k_ve / k_big.MassPerHe3, 1e-9);
            }
            // Short k_hop: the distance decides, with no coast.
            StraightCourse k_hop = TorchCourse.RestToRest(k_bal, k_hw, k_open, 6.0, 1.0e9, 30000000.0, k_big);
            True("a short hop is burn and flip with no coast, inside the tanks", k_hop.Ok && k_hop.He3Short == 0.0 && k_hop.CoastDist < 1.0e9 * 1e-6);
            // Safety holds 2 g, so the legs are the textbook ones.
            StraightCourse k_s2 = TorchCourse.RestToRest(k_bal, k_hw, k_safe, 6.0, k_far, 900000.0, k_big);
            Near("under the safety, run-up time is speed over 2 g", k_s2.AccelTime, 900000.0 / (2.0 * k_big.G0), 1e-9);
            // A ship already k_moving plans the same run: only speed relative to the destination counts.
            TorchState k_moving = k_bal; k_moving.Vx = 250000.0; k_moving.Vy = -90000.0;
            StraightCourse k_cm = TorchCourse.RestToRest(k_moving, k_hw, k_open, 6.0, k_far, 1200000.0, k_big);
            Near("own velocity does not change the plan", k_cm.AccelTime + k_cm.CoastTime + k_cm.BrakeTime, c12.AccelTime + c12.CoastTime + c12.BrakeTime, 1e-12);
            // The game adapter lays waypoints by cutting each burn into time slices. Flown that way the course must still arrive at rest, at the destination.
            foreach (StraightCourse c in new[] { c12, cMax, k_hop })
            {
                TorchState at = k_bal; at.X = 0; at.Vx = 0;
                double sliceOver = 0.0;
                double[] legs = { c.AccelTime, c.CoastTime, c.BrakeTime };
                for (int leg = 0; leg < 3; leg++)
                    for (int i = 0; i < 10 && legs[leg] > 0.0; i++)
                    {
                        TorchCommand cmd = new TorchCommand();
                        cmd.Mode = leg == 1 ? TorchMode.Coast : TorchMode.Burn; cmd.DirX = leg == 2 ? -1.0 : 1.0; cmd.RequestG = 6.0; cmd.Interval = legs[leg] / 10.0;
                        at = TorchCourse.BurnThrough(at, k_hw, k_open, cmd, k_big, ref sliceOver).State;
                    }
                double dist = c.AccelDist + c.CoastDist + c.BrakeDist;
                True("sliced: arrives at rest (" + at.Vx.ToString("0.000") + " m/s left of " + (c.Peak / 1000).ToString("0") + " km/s)", Math.Abs(at.Vx) < 1e-6 * c.Peak + 0.05);
                True("sliced: same shortfall as the plot (" + sliceOver.ToString("0") + " kg)", Math.Abs(sliceOver - c.He3Short) <= 1e-6 * Math.Max(1.0, c.He3Short));
                True("sliced: arrives on the spot (" + ((at.X - dist) / 1000).ToString("0.0") + " km off over " + (dist / 1e9).ToString("0.0") + " Gm)", Math.Abs(at.X - dist) < 1e-6 * dist);
            }
            var k_sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 200; i++) TorchCourse.RestToRest(k_bal, k_hw, k_open, 6.0, k_far * (1.0 + i * 1e-3), 30000000.0, k_big);
            k_sw.Stop();
            True("200 flip solves take under a second (" + k_sw.ElapsedMilliseconds + " ms)", k_sw.ElapsedMilliseconds < 1000);
            Console.WriteLine("       1.2 AU at 1,200 km/s: " + ((c12.AccelTime + c12.CoastTime + c12.BrakeTime) / 3600).ToString("0.0") + " h; run-up " + (c12.AccelTime / 3600).ToString("0.0") + " h, braking " + (c12.BrakeTime / 3600).ToString("0.0") + " h; straight flip peaks at " + (cMax.Peak / 1000).ToString("0") + " km/s, " + cMax.He3Short.ToString("0") + " kg helium-3 short");
        }
        Console.WriteLine();
        Console.WriteLine("Aimed braking");
        {
            TorchConfig a_cfg = new TorchConfig(); a_cfg.RatedThrustPerFeeder = 1400000.0;
            TorchHardware a_hw = TorchHardware.From(2, 99, 2, 99, 2, true, a_cfg);
            TorchLimits a_open = Limits(false, false, 1.0);
            // His case: closing at 1,641 km/s on a station 61.72 Gm off, 250,000 km to one side of where a straight brake stops.
            TorchState a_s = Ship(39790, 4438, 15279);
            a_s.Vx = 1641000.0;
            double a_un = 0;
            TorchResult a_plain = TorchCourse.BurnThrough(a_s, a_hw, a_open, TorchCourse.BurnTo(-1, 0, 2.21, 1641000.0), a_cfg, ref a_un);
            double a_stop = a_plain.State.X;
            TorchCourse.AimedBrake a1 = TorchCourse.Aim(a_s, a_hw, a_open, 2.21, a_stop, 250000000.0, 0, 0, a_cfg);
            True("aims", a1.Ok);
            True("stops within 5,000 km of a station exactly one stopping distance off (" + (a1.Gap / 1000).ToString("0") + " km: holding to one side lengthens the brake a touch)", a1.Gap < 5000000.0);
            True("ends at rest", Math.Abs(a1.End.Vx) < 1.0 && Math.Abs(a1.End.Vy) < 1.0);
            True("takes little longer than a straight brake (" + (a1.Total / 3600).ToString("0.00") + " h against " + (a_plain.Elapsed / 3600).ToString("0.00") + " h)", a1.Total < a_plain.Elapsed * 1.01);
            True("  and burns little more helium", a_s.He3 - a1.End.He3 < (a_s.He3 - a_plain.State.He3) * 1.01);
            // Target further off than the stopping distance: it coasts first.
            TorchCourse.AimedBrake a2 = TorchCourse.Aim(a_s, a_hw, a_open, 2.21, a_stop + 5e9, -100000000.0, 0, 0, a_cfg);
            True("coasts before braking when there is room", a2.Ok && a2.Coast > 2500.0 && a2.Coast < 3500.0);
            True("  and still stops at the station (" + (a2.Gap / 1000).ToString("0") + " km)", a2.Gap < 1000000.0);
            // Target nearer than the stopping distance: no aim can stop in time, and the gap says so.
            TorchCourse.AimedBrake a3 = TorchCourse.Aim(a_s, a_hw, a_open, 2.21, a_stop - 5e9, 0, 0, 0, a_cfg);
            True("cannot stop short: the overshoot is left as a gap (" + (a3.Gap / 1e9).ToString("0.0") + " Gm)", a3.Ok && a3.Gap > 4e9 && a3.Coast == 0.0);
            // A moving target.
            TorchCourse.AimedBrake a4 = TorchCourse.Aim(a_s, a_hw, a_open, 2.21, a_stop + 1e9, 250000000.0, 20000.0, -15000.0, a_cfg);
            True("meets a moving target (" + (a4.Gap / 1000).ToString("0") + " km)", a4.Ok && a4.Gap < 1000000.0);
            True("  at its speed", Math.Abs(a4.End.Vx - 20000.0) < 1.0 && Math.Abs(a4.End.Vy + 15000.0) < 1.0);
        }
        Console.WriteLine("Heat by source, and the energy behind it");
        {
            TorchConfig e_cfg = new TorchConfig(); e_cfg.RatedThrustPerFeeder = 1400000.0;
            TorchHardware e22 = TorchHardware.From(2, 99, 2, 99, 2, true, e_cfg), e42 = TorchHardware.From(4, 99, 2, 99, 3, true, e_cfg), e24 = TorchHardware.From(2, 99, 4, 99, 2, true, e_cfg);
            foreach (double ex in new[] { 0.3, 1.0, 1.2, 1.4 })
                Near("coil and X-ray heat add up to the model's heat at " + ex, TorchLedger.CoilHeat(e22, ex, e_cfg) + TorchLedger.XRayHeat(e22, ex, e_cfg), TorchModel.Heat(e22, ex, e_cfg), 1e-12);
            Near("heat load is the two over the cooling", (TorchLedger.CoilHeat(e22, 1.2, e_cfg) + TorchLedger.XRayHeat(e22, 1.2, e_cfg)) / TorchLedger.Cooling(e22, 1.2, e_cfg), TorchLedger.HeatLoad(e22, 1.2, e_cfg), 1e-12);
            // The X-ray load is a fixed share of the stream's energy, whatever the fit or the throttle.
            double e_ratio = TorchLedger.XRayHeat(e22, 1.0, e_cfg) / TorchLedger.StreamPower(e22, 1.0, e_cfg);
            Near("X-ray load follows stream power: 2/2 at 40%", TorchLedger.XRayHeat(e22, 0.4, e_cfg) / TorchLedger.StreamPower(e22, 0.4, e_cfg), e_ratio, 1e-12);
            Near("  2/2 in overdrive", TorchLedger.XRayHeat(e22, 1.4, e_cfg) / TorchLedger.StreamPower(e22, 1.4, e_cfg), e_ratio, 1e-12);
            Near("  four lasers on two feeders", TorchLedger.XRayHeat(e42, 1.0, e_cfg) / TorchLedger.StreamPower(e42, 1.0, e_cfg), e_ratio, 1e-12);
            Near("  two lasers on four feeders", TorchLedger.XRayHeat(e24, 0.8, e_cfg) / TorchLedger.StreamPower(e24, 0.8, e_cfg), e_ratio, 1e-12);
            Near("coil heat follows the feed: double the pellets, double the heat", TorchLedger.CoilHeat(e22, 1.0, e_cfg) / TorchLedger.CoilHeat(e22, 0.5, e_cfg), 2.0, 1e-12);
            // Stream power is half thrust times stream speed inside rated.
            Near("stream power at rated, TW", TorchLedger.StreamPower(e22, 1.0, e_cfg) / 1e12, 0.5 * 2800000.0 * 14400000.0 / 1e12, 1e-12);
            Near("  which is half thrust times stream speed", TorchLedger.StreamPower(e22, 0.6, e_cfg), 0.5 * TorchModel.RatedThrust(e22, e_cfg) * 0.6 * 14400000.0, 1e-12);
            Near("a pellet carries the same energy at 30% as at rated", TorchLedger.PelletEnergy(e22, 0.3, e_cfg), TorchLedger.PelletEnergy(e22, 1.0, e_cfg), 1e-12);
            Near("  5.04 TJ on the 2/2", TorchLedger.PelletEnergy(e22, 1.0, e_cfg) / 1e12, 5.04, 1e-12);
            True("  and less in overdrive", TorchLedger.PelletEnergy(e22, 1.4, e_cfg) < TorchLedger.PelletEnergy(e22, 1.0, e_cfg) * 0.8);
            Near("  by the same factor the liner rule uses", TorchLedger.PelletEnergy(e22, 1.4, e_cfg) / TorchLedger.PelletEnergy(e22, 1.0, e_cfg), Math.Pow(1.4 / TorchModel.Feed(1.4, e_cfg), 2), 1e-12);
            True("more lasers per feeder: a harder burn per pellet", TorchLedger.PelletEnergy(e42, 1.0, e_cfg) > TorchLedger.PelletEnergy(e22, 1.0, e_cfg) * 1.3);
            Near("four pellets a second from two feeders at rated, the game's own figure", TorchLedger.Pulses(e22, 1.0, e_cfg), 4.0, 1e-12);
            Console.WriteLine("       2/2 at rated: " + (TorchLedger.StreamPower(e22, 1.0, e_cfg) / 1e12).ToString("0.0") + " TW in the stream, " + (TorchLedger.PelletEnergy(e22, 1.0, e_cfg) / 1e12).ToString("0.00") + " TJ a pellet; coil " + TorchLedger.CoilHeat(e22, 1.0, e_cfg).ToString("0.00") + ", X-ray " + TorchLedger.XRayHeat(e22, 1.0, e_cfg).ToString("0.00") + " against cooling " + TorchLedger.Cooling(e22, 1.0, e_cfg).ToString("0.00"));
            Console.WriteLine("       2/2 at 140%: coil " + TorchLedger.CoilHeat(e22, 1.4, e_cfg).ToString("0.00") + ", X-ray " + TorchLedger.XRayHeat(e22, 1.4, e_cfg).ToString("0.00") + " against cooling " + TorchLedger.Cooling(e22, 1.4, e_cfg).ToString("0.00") + "; 4/2 at rated: coil " + TorchLedger.CoilHeat(e42, 1.0, e_cfg).ToString("0.00") + ", X-ray " + TorchLedger.XRayHeat(e42, 1.0, e_cfg).ToString("0.00") + " against " + TorchLedger.Cooling(e42, 1.0, e_cfg).ToString("0.00"));
        }
        Console.WriteLine("The engineer's heat limit");
        {
            TorchConfig l_cfg = new TorchConfig(); l_cfg.RatedThrustPerFeeder = 1400000.0;
            TorchHardware l222 = TorchHardware.From(2, 99, 2, 99, 2, true, l_cfg), l221 = TorchHardware.From(2, 99, 2, 99, 1, true, l_cfg);
            TorchHardware l322 = TorchHardware.From(3, 99, 2, 99, 2, true, l_cfg), l322p = TorchHardware.From(3, 99, 2, 99, 2, false, l_cfg);
            Near("at 100% a 2/2/2 holds what the cooling sustains", TorchLedger.OutputForHeat(l222, 1.4, 1.0, l_cfg), TorchModel.CoolingCeiling(l222, 1.4, l_cfg), 1e-9);
            Near("  which is 123.1%", TorchLedger.OutputForHeat(l222, 1.4, 1.0, l_cfg), 1.231, 5e-4);
            Near("raised to 110% it reaches full overdrive", TorchLedger.OutputForHeat(l222, 1.4, 1.1, l_cfg), 1.4, 1e-9);
            Near("it never lifts the cap it is given", TorchLedger.OutputForHeat(l222, 1.0, 1.5, l_cfg), 1.0, 1e-12);
            Near("one pump on two feeders holds 60%", TorchLedger.OutputForHeat(l221, 1.4, 1.0, l_cfg), 0.6, 1e-6);
            True("a limit below what any burn makes gives no output", TorchLedger.OutputForHeat(l222, 1.4, 0.5, l_cfg) == 0.0);
            // The commissioning run in the panel proposal: three lasers, two feeders, two pumps, at rated.
            Near("3/2/2 primary: 2.80 MN", TorchModel.RatedThrust(l322p, l_cfg) / 1e6, 2.80, 1e-9);
            Near("3/2/2 assisted: 3.07 MN", TorchModel.RatedThrust(l322, l_cfg) / 1e6, 3.0672, 1e-4);
            Near("  6.05 TJ a pellet", TorchLedger.PelletEnergy(l322, 1.0, l_cfg) / 1e12, 6.048, 1e-9);
            Near("  X-ray load 75% of cooling", TorchLedger.XRayHeat(l322, 1.0, l_cfg) / TorchLedger.Cooling(l322, 1.0, l_cfg), 0.75, 1e-12);
            Near("  cooling used 95.8%", TorchLedger.HeatLoad(l322, 1.0, l_cfg), 0.958333333, 1e-8);
            Near("  liner wears half again as fast", TorchModel.LinerWear(l322, 1.0, l_cfg) / TorchModel.LinerWear(l322p, 1.0, l_cfg), 1.5, 1e-12);
            Near("  0.67% of a liner an hour, primary", 100.0 * TorchLedger.He3Rate(l322p, l_cfg) * 3600.0 * TorchModel.LinerWear(l322p, 1.0, l_cfg) / l_cfg.LinerHe3, 0.671, 1e-3);
        }
        RailChecks(); RailFaceChecks(); RingChecks(); RingFaceChecks();
        Avoid();
        EquipmentModel();
        FittingModelChecks();
        SleeveChecks();
        HoseModelChecks();
        CoolantModelChecks();
        PeroxideChecks();
        ScoopChecks();
        RowChecks();
        ExtractorChecks();
        AcidChecks();
        ElectrojetChecks();
        RigChecks();
        PipeChecks();
        Console.WriteLine(passed + " passed, " + failed + " failed");
        Environment.Exit(failed == 0 ? 0 : 1);
    }
}
