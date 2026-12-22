// Checks on the flight plan's step timing, outside the game. The ship here turns and burns as the game's own code does
// (Ship.Maneuver, then ShipSitu.TimeAdvance, copied step for step in floats where the game uses floats).
using System;
using System.Collections.Generic;
using FlightPlan;

internal static class PlanTests
{
    private static int bad, ran;
    private const double D = Math.PI / 180.0;

    private static void Check(string what, bool ok, string saw = "")
    {
        ran++;
        if (ok) Console.WriteLine("  ok    " + what);
        else { bad++; Console.WriteLine("  FAIL  " + what + (saw == "" ? "" : "   saw " + saw)); }
    }

    private sealed class Ship
    {
        public float Rot, W, A, Power = 1f;     // Power: how much a turning order is worth beside the stock game's
        public double DvX, DvY, Torch, Lever, Turned, Peak, Time;
        public bool Gas = true;
        public void Step(Runner run, double dt)
        {
            Order o = run.Tick(dt, Rot, W);
            if (o.SetSpin) W = (float)o.Spin;
            if (!double.IsNaN(o.Lever)) Lever = o.Lever;
            A = 0f;
            if (Gas)
            {
                float r = (float)o.R * Power, dtf = (float)dt, num = r * dtf;
                if (Math.Abs(o.X) + Math.Abs(o.Y) + Math.Abs(o.R) > 1e-5)
                {
                    if (Math.Abs(W) > 1e-7 && W * (W + num) < 0f) W = 0f; else { W += num; A = num / dtf; }
                    DvX += o.X * dt; DvY += o.Y * dt;
                }
            }
            float was = Rot;
            Rot += (float)(W * dt + A * 0.5 * dt * dt);
            float w = W;
            W += (float)(A * dt);
            if (W * w < 0f) { W = 0f; A = 0f; }
            Turned += Rot - was; Peak = Math.Max(Peak, Math.Abs(W)); Torch += Lever * dt; Time += dt;
            if (Rot > Math.PI) Rot -= (float)(2 * Math.PI); else if (Rot < -Math.PI) Rot += (float)(2 * Math.PI);
        }
        public Runner Fly(Runner run, Func<int, double> dt, double limit = 1e5)
        {
            double end = Time + limit;
            for (int i = 0; !run.Done && Time < end; i++) Step(run, dt(i));
            return run;
        }
    }

    private static Step S(StepKind k, double v, int dir = 0, double rate = 1.0) { return new Step { Kind = k, Value = v, Dir = dir, Rate = rate }; }
    private static Runner R(params Step[] s) { return new Runner(new List<Step>(s)); }

    private static int Main()
    {
        Console.WriteLine("Turns");
        double[] ticks = { 1.0 / 144, 1.0 / 60, 1.0 / 30, 0.27, 0.53, 1.6, 5.3 };
        foreach (double dt in ticks)
            foreach (double deg in new[] { 0.5, 3.0, -45.0, 90.0, 180.0, -360.0 })
            {
                Ship s = new Ship();
                Runner run = s.Fly(R(S(StepKind.Turn, deg)), i => dt, 400);
                Check(deg + " degrees at " + dt.ToString("0.###") + " s a tick", run.Done && Math.Abs(s.Turned / D - deg) < 0.05 && s.W == 0f && s.Peak <= Runner.TurnRate * 1.001,
                    "turned " + s.Turned / D + " spin " + s.W + " peak " + s.Peak / D + " done " + run.Done + " in " + s.Time);
            }
        {
            Random rnd = new Random(4);
            Ship s = new Ship();
            Runner run = s.Fly(R(S(StepKind.Turn, 90)), i => 0.005 + rnd.NextDouble() * 0.06);
            Check("90 degrees with uneven frames", run.Done && Math.Abs(s.Turned / D - 90) < 0.05 && s.Time < 16.5, s.Turned / D + " in " + s.Time);
            s = new Ship();
            s.Fly(R(S(StepKind.Turn, 90)), i => 1.0 / 60);
            Check("90 degrees takes about 15.5 s", s.Time > 15 && s.Time < 16.2, s.Time.ToString());
            foreach (float power in new[] { 0.05f, 0.3f, 3f, 8f })
            {
                s = new Ship { Power = power };
                run = s.Fly(R(S(StepKind.Turn, 90)), i => 1.0 / 60, 400);
                Check("90 degrees with thrusters worth " + power + " of the stock turning thrust", run.Done && Math.Abs(s.Turned / D - 90) < 0.1 && s.W == 0f, s.Turned / D + " in " + s.Time);
            }
        }

        Console.WriteLine("Stopping the spin first");
        foreach (double dt in ticks)
            foreach (float w in new[] { 0.002f, -0.3f, 2f })
            {
                Ship s = new Ship { W = w };
                Runner run = R(S(StepKind.Burn, 4));
                bool firedSpinning = false;
                for (int i = 0; i < 100000 && !run.Done; i++) { float before = s.W; double dv = s.DvY; s.Step(run, dt); if (s.DvY != dv && Math.Abs(before) > 1e-4) firedSpinning = true; }
                Check("spin " + w + " rad/s at " + dt.ToString("0.###") + " s a tick, then the burn", run.Done && s.W == 0f && !firedSpinning && Math.Abs(s.DvY - 4) < 1e-5, "spin " + s.W + " dv " + s.DvY + " early " + firedSpinning);
            }
        {
            Ship s = new Ship { W = 0.2f, Gas = false };
            Runner run = s.Fly(R(S(StepKind.Burn, 4)), i => 1.0 / 60, 60);
            Check("no gas: gives up, says why, and burns nothing", run.Done && run.Fault != null && s.Time < 6 && s.DvY == 0, run.Fault + " " + s.Time);
            s = new Ship { Gas = false };
            run = s.Fly(R(S(StepKind.Turn, 90), S(StepKind.Wait, 3)), i => 1.0 / 60, 60);
            Check("no gas for a turn: the turn comes to nothing and the plan goes on", run.Done && run.Fault == null && s.Time > 7.9 && s.Time < 8.3, s.Time.ToString());
        }

        Console.WriteLine("Burns, waits and the torch");
        foreach (double dt in ticks)
        {
            Ship s = new Ship();
            Runner run = s.Fly(R(S(StepKind.Burn, 7.3, 0, 0.5), S(StepKind.Wait, 20.21), S(StepKind.Burn, 7.3, 1, 0.5), S(StepKind.Burn, 2.5, 3), S(StepKind.Burn, 1.5, 2)), i => dt);
            Check("forward and back cancel, right less left is 1 s, at " + dt.ToString("0.###"), Math.Abs(s.DvY) < 1e-6 && Math.Abs(s.DvX - 1) < 1e-6 && Math.Abs(s.Time - 38.81) <= dt + 1e-6, s.DvX + " " + s.DvY + " " + s.Time);
            s = new Ship();
            run = s.Fly(R(S(StepKind.Torch, 60, 0, 0.5), S(StepKind.Torch, 30, 0, 1), S(StepKind.Wait, 10)), i => dt);
            Check("torch 60 s at half and 30 s at full, lever back to 0, at " + dt.ToString("0.###"), Math.Abs(s.Torch - 60) <= dt * 1.01 && s.Lever == 0 && !run.Lit && run.Done, s.Torch + " lever " + s.Lever);
        }
        {
            Ship s = new Ship();
            Runner run = R(S(StepKind.Turn, 90), S(StepKind.Turn, -90));
            s.Fly(run, i => 1.0 / 60);
            Check("left 90 then right 90 comes back to the same heading", Math.Abs(s.Turned / D) < 0.05, (s.Turned / D).ToString());
            // Knocked round during a wait: the next turn is still 90 from wherever it points, and the spin stays.
            s = new Ship();
            run = R(S(StepKind.Wait, 5), S(StepKind.Turn, 30));
            for (int i = 0; i < 120; i++) s.Step(run, 1.0 / 60);
            s.W = 0.01f;
            s.Fly(run, i => 1.0 / 60);
            Check("a knock during a wait is not put right", Math.Abs(s.W - 0.01f) < 1e-6, s.W.ToString());
        }

        Console.WriteLine("Saved part way");
        foreach (double at in new[] { 0.4, 3.0, 17.2, 25.0, 44.0 })
        {
            Func<Runner> make = () => R(S(StepKind.Turn, 90), S(StepKind.Burn, 10), S(StepKind.Torch, 20, 0, 1), S(StepKind.Turn, -30));
            Ship a = new Ship { W = 0.05f }, b = new Ship { W = 0.05f };
            Runner ra = make(), rb = make();
            while (a.Time < at) a.Step(ra, 1.0 / 60);
            while (b.Time < at) b.Step(rb, 1.0 / 60);
            rb = Runner.Read(Plan.Read(Plan.Write(rb.Steps)), rb.Write());
            a.Fly(ra, i => 1.0 / 60); b.Fly(rb, i => 1.0 / 60);
            Check("written down and read back at " + at + " s, it finishes the same", ra.Done && rb.Done && a.Rot == b.Rot && a.DvY == b.DvY && a.Torch == b.Torch && a.Time == b.Time);
        }
        Check("a run that cannot be read is refused", Runner.Read(new List<Step>(), "1 2 3") == null && Runner.Read(new List<Step>(), null) == null);

        Console.WriteLine("Plans, written and typed");
        {
            List<Step> p = new List<Step> { S(StepKind.Turn, -12.5), S(StepKind.Burn, 3.3, 2, 0.25), S(StepKind.Wait, 86400), S(StepKind.Torch, 600, 0, 0.5) };
            Check("a plan reads back as it was written", Plan.Write(Plan.Read(Plan.Write(p))) == Plan.Write(p));
            Check("nonsense lines are dropped", Plan.Read("0 90 0 1;junk;9 1 0 1;1 NaN 0 1;1 5 7 1;2 60 0 1").Count == 2 && Plan.Read(null).Count == 0);
            string many = ""; for (int i = 0; i < 14; i++) many += "2 60 0 1;";
            Check("never more than ten steps", Plan.Read(many).Count == 10);
            object[][] typed = {
                new object[] { StepKind.Wait, "90", 90.0 }, new object[] { StepKind.Wait, "1:30", 90.0 }, new object[] { StepKind.Wait, "1h30m", 5400.0 }, new object[] { StepKind.Burn, "2m", 120.0 },
                new object[] { StepKind.Burn, "4.5s", 4.5 }, new object[] { StepKind.Wait, "1:00:00", 3600.0 }, new object[] { StepKind.Turn, "-45", -45.0 }, new object[] { StepKind.Turn, "45r", -45.0 },
                new object[] { StepKind.Turn, "720", 360.0 }, new object[] { StepKind.Burn, "0", 0.1 } };
            foreach (object[] t in typed) { double v; bool ok = Plan.Typed((StepKind)t[0], (string)t[1], out v); Check(t[0] + " \"" + t[1] + "\" is " + t[2], ok && Math.Abs(v - (double)t[2]) < 1e-9, v.ToString()); }
            foreach (string t in new[] { "", "abc", "1:x", "-5", "5m3", "h" }) { double v; Check("\"" + t + "\" is refused", !Plan.Typed(StepKind.Wait, t, out v), v.ToString()); }
            double n = 58; for (int i = 0; i < 4; i++) n = Plan.Nudge(StepKind.Wait, n, 1);
            Check("+ goes 58, 59, 60, 70, 80", n == 80, n.ToString());
            for (int i = 0; i < 4; i++) n = Plan.Nudge(StepKind.Wait, n, -1);
            Check("and - comes back the same way", n == 58, n.ToString());
            Check("in words", Plan.Name(p[0]) == "TURN RIGHT" && Plan.Amount(p[0]) == "12.5°" && Plan.Name(p[1]) == "RCS LEFT 25%" && Plan.Amount(p[2]) == "24:00:00" && Plan.Name(p[3]) == "TORCH HALF");
        }

        Console.WriteLine("Forecast");
        {
            const double Gm = 2e-44 * 5.97e24, Re = 6371 / 149597870.7, G = 9.81 * 6.684587e-12;
            Forecast.Field empty = (double t, double x, double y, out double ax, out double ay, out double om) => { ax = ay = om = 0; return false; };
            Forecast.Field earth = (double t, double x, double y, out double ax, out double ay, out double om) =>
            { double r = Math.Sqrt(x * x + y * y), k = Gm / (r * r * r); ax = -x * k; ay = -y * k; om = Math.Sqrt(k); return r < Re; };
            Forecast.Craft c = new Forecast.Craft { Rcs = 0.1 * G };
            double hit = Forecast.Fly(R(S(StepKind.Turn, 90), S(StepKind.Burn, 100)), ref c, 3600, l => 2 * G, empty);
            Check("turn left, burn forward: goes left at the right speed", hit < 0 && Math.Abs(c.VX / (-10 * G) - 1) < 1e-3 && Math.Abs(c.VY) < 0.01 * G, c.VX / G + " " + c.VY / G);
            c = new Forecast.Craft();
            Forecast.Fly(R(S(StepKind.Torch, 100, 0, 1)), ref c, 3600, l => 2 * l * G, empty);
            Check("torch 100 s at 2 g is 200 g s", Math.Abs(c.VY / (200 * G) - 1) < 0.01, (c.VY / G).ToString());
            double r0 = 2 * Re, v0 = Math.Sqrt(Gm / r0);
            c = new Forecast.Craft { X = r0, VY = v0 };
            hit = Forecast.Fly(R(S(StepKind.Wait, 1e5)), ref c, 86400, l => 0, earth);
            Check("a day in orbit round Earth stays in orbit", hit < 0 && Math.Abs(Math.Sqrt(c.X * c.X + c.Y * c.Y) / r0 - 1) < 1e-3, (Math.Sqrt(c.X * c.X + c.Y * c.Y) / r0).ToString());
            c = new Forecast.Craft { X = r0, VY = v0, Rcs = 0.5 * G };
            hit = Forecast.Fly(R(S(StepKind.Burn, 1200, 1)), ref c, 86400, l => 0, earth);
            Check("braking out of orbit is seen to hit the planet", hit > 0, hit.ToString());
        }

        Console.WriteLine(bad == 0 ? ran + " checks, all good" : bad + " of " + ran + " FAILED");
        return bad == 0 ? 0 : 1;
    }
}
