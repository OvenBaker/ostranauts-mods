// Checks on the flight plan's step timing, outside the game. The ship here turns and burns as the game's own code does
// (Ship.Maneuver, then ShipSitu.TimeAdvance, copied step for step in floats where the game uses floats).
using System;
using System.Collections.Generic;
using Torchship.NavMods;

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

        Console.WriteLine("Plans, written and changed");
        {
            List<Step> p = new List<Step> { S(StepKind.Turn, -12.5), S(StepKind.Burn, 3.3, 2, 0.25), S(StepKind.Wait, 86400), S(StepKind.Torch, 600, 0, 0.5) };
            Check("a plan reads back as it was written", Plan.Write(Plan.Read(Plan.Write(p))) == Plan.Write(p));
            Check("nonsense lines are dropped", Plan.Read("0 90 0 1;junk;9 1 0 1;1 NaN 0 1;1 5 7 1;2 60 0 1").Count == 2 && Plan.Read(null).Count == 0);
            string many = ""; for (int i = 0; i < 14; i++) many += "2 60 0 1;";
            Check("never more than ten steps", Plan.Read(many).Count == 10);
            Func<StepKind, double, string, bool, double> press = (k, v, keys, fast) =>
            {
                foreach (string one in keys.Split(' ')) v = Plan.Press(k, v, one.Length == 2, one[0] == '-' ? -1 : 1, fast);
                return v;
            };
            object[][] pressed = {
                new object[] { StepKind.Wait, 58.0, "+ + +", 61.0 }, new object[] { StepKind.Wait, 61.0, "- - -", 58.0 }, new object[] { StepKind.Burn, 1.0, "-", 1.0 }, new object[] { StepKind.Burn, 10.0, "++ ++", 120.0 },
                new object[] { StepKind.Wait, 90.0, "--", 60.0 }, new object[] { StepKind.Wait, 60.0, "--", 1.0 }, new object[] { StepKind.Turn, 90.0, "-", 91.0 }, new object[] { StepKind.Turn, 91.0, "--", 105.0 },
                new object[] { StepKind.Turn, -91.0, "--", -90.0 }, new object[] { StepKind.Turn, -1.0, "-", 0.0 }, new object[] { StepKind.Turn, -10.0, "-- --", 15.0 }, new object[] { StepKind.Turn, 12.5, "+", 12.0 }, new object[] { StepKind.Turn, -90.0, "+ +", -92.0 }, new object[] { StepKind.Turn, 355.0, "-- --", 360.0 }, new object[] { StepKind.Turn, -355.0, "++ ++", -360.0 }, new object[] { StepKind.Turn, 1.0, "+ +", -1.0 },
                new object[] { StepKind.Burn, 4.5, "+", 5.0 }, new object[] { StepKind.Burn, 4.5, "-", 4.0 }, new object[] { StepKind.Wait, 356400.0, "++", 356400.0 } };
            foreach (object[] t in pressed) { double v = press((StepKind)t[0], (double)t[1], (string)t[2], false); Check(t[0] + " " + t[1] + " and " + t[2] + " is " + t[3], v == (double)t[3], v.ToString()); }
            double six = 60; int n = 0; for (; n < 100 && six < 21600; n++) six = Plan.Press(StepKind.Wait, six, true, 1, n >= 16);
            Check("six hours is a few seconds' hold", six == 21600 && n < 60, n + " changes, " + six);
            Step kind = S(StepKind.Burn, 45, 1, 0.5); string kinds = "";
            for (int i = 0; i < 4; i++) { kind = Plan.Other(kind); kinds += kind.Kind + " " + kind.Value + " "; }
            Check("TYPE goes round the four, and seconds carry over", kinds == "Wait 45 Torch 45 Turn -90 Burn 10 ", kinds);
            Check("on the plan page", Plan.Label(p[0]) == "TURN" && Plan.Sized(p[0]) == "+12.5°  2.6s" && Plan.Label(p[1]) == "RCS LEFT 25%" && Plan.Sized(p[2]) == "24:00:00");
            Check("left is minus, right is plus, and nothing has no sign", Plan.Amount(S(StepKind.Turn, 90)) == "-90°" && Plan.Amount(S(StepKind.Turn, -90)) == "+90°" && Plan.Amount(S(StepKind.Turn, Plan.Press(StepKind.Turn, -1, false, -1, false))) == "0°");
            foreach (double deg in new[] { 1.0, 15.0, -90.0, 360.0, 0.0 })
            {
                Runner r = new Runner(new List<Step> { S(StepKind.Turn, deg) });
                Track t = new Track(new Forecast.Flyer(r, new Forecast.Craft(), l => 0.0, (double at, double x, double y, out double ax, out double ay, out double om) => { ax = ay = om = 0; return false; }, 0.004, 0.25));
                while (!t.Finished) t.Step(1000);
                Check("a turn of " + deg + " takes about as long as the panel says", Math.Abs(t.Ends[0] - Plan.Length(r.Steps)) < 0.6, t.Ends[0] + " s, said " + Plan.Length(r.Steps));
            }
            Check("- and + go through the plan a step at a time, and stop at the present and the end", Plan.Look(-1, 3, false, 1) == 0 && Plan.Look(0, 3, false, -1) == -1 && Plan.Look(-1, 3, false, -1) == -1 && Plan.Look(2, 3, false, 1) == 2
                && Plan.Look(int.MaxValue, 3, false, -1) == 1 && Plan.Look(int.MaxValue, 3, false, 1) == 2 && Plan.Look(1, 3, true, -1) == -1 && Plan.Look(-1, 3, true, 1) == 2);
            Check("a step's end is the sum of those up to it", Plan.Length(p, 0) == 0.0 && Plan.Length(p, p.Count) == Plan.Length(p) && Math.Abs(Plan.Length(p, 2) - Plan.Length(p, 1) - 3.3) < 1e-9);
            Check("in words", Plan.Name(p[0]) == "TURN RIGHT" && Plan.Amount(p[0]) == "+12.5°" && Plan.Name(p[1]) == "RCS LEFT 25%" && Plan.Amount(p[2]) == "24:00:00" && Plan.Name(p[3]) == "TORCH HALF");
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

            Console.WriteLine("The path for the map");
            Step[] steps = { S(StepKind.Turn, 90), S(StepKind.Burn, 100), S(StepKind.Wait, 1800), S(StepKind.Turn, -180), S(StepKind.Burn, 50, 1, 0.5) };
            Forecast.Craft from = new Forecast.Craft { X = r0, VY = v0, Rcs = 0.02 * G };
            Func<double, Track> track = hold => { Track t = new Track(new Forecast.Flyer(R(steps), from, l => 0, earth, 0.004, hold)); while (!t.Finished) t.Step(double.MaxValue); while (t.Reach < 7200) t.Step(7200); return t; };
            Track fine = track(0), quick = track(0.25);
            double apart = 0; Track.Point a, b;
            for (double t = 0; t <= 7200; t += 7) { if (!fine.At(t, out a) || !quick.At(t, out b)) { apart = 1; break; } apart = Math.Max(apart, Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y))); }
            Check("asking for the pull four times a second is near enough", apart * 149597870.7 < 0.5, (apart * 149597870.7).ToString("0.000") + " km apart at most, " + quick.Points.Count + " points");
            c = from; Forecast.Fly(R(steps), ref c, 7200, l => 0, earth); fine.At(7200, out a);
            Check("the path ends where the look ahead does", (Math.Abs(c.X - a.X) + Math.Abs(c.Y - a.Y)) * 149597870.7 < 5, ((Math.Abs(c.X - a.X) + Math.Abs(c.Y - a.Y)) * 149597870.7).ToString("0.000") + " km");
            double[] e = quick.Ends;
            Check("each step has its end, in order", e[0] > 15 && e[0] < 16 && Math.Abs(e[1] - e[0] - 100) < 0.1 && Math.Abs(e[2] - e[1] - 1800) < 0.1 && Math.Abs(e[3] - e[2] - 30.5) < 1 && Math.Abs(e[4] - e[3] - 50) < 0.1, string.Join(" ", Array.ConvertAll(e, v => v.ToString("0.0"))));
            quick.At(e[0] + 50, out a); quick.At(e[3] + 1, out b);
            Check("and it points where the plan turned it", Math.Abs(a.Theta - Math.PI / 2) < 0.01 && Math.Abs(b.Theta + Math.PI / 2) < 0.01, a.Theta + " " + b.Theta);
            Check("nothing past the end of what is known", !quick.At(7300, out a) && quick.At(-5, out a) && a.T == 0);
            Track dive = new Track(new Forecast.Flyer(R(S(StepKind.Burn, 1200, 1)), new Forecast.Craft { X = r0, VY = v0, Rcs = 0.5 * G }, l => 0, earth, 0.004, 0.25)); for (int i = 0; i < 100000 && !dive.Struck; i++) dive.Step(double.MaxValue);
            Check("a path into a planet stops there", dive.Struck && Math.Abs(dive.Reach - hit) < 60, dive.Reach + " " + hit);
            Track over = new Track(new Forecast.Flyer(R(S(StepKind.Wait, 100)), from, l => 0, earth, 0.004, 0.25)); while (!over.Finished) over.Step(double.MaxValue);
            Check("a plan that is over goes no further unless asked", Math.Abs(over.Reach - 100) < 0.1);
        }

        Console.WriteLine("Coasting in one go");
        {
            const double Gm = 4e14;             // metres and seconds: near enough Earth
            object[][] ways = {
                new object[] { "a circle", 7e6, 0.0, 0.0, Math.Sqrt(Gm / 7e6), 3000.0 }, new object[] { "a long ellipse", 7e6, 0.0, 1000.0, 10000.0, 20000.0 }, new object[] { "falling in from far off", 3e7, 1e6, -2000.0, 1500.0, 6000.0 },
                new object[] { "a flyby", -5e7, 3e7, 9000.0, -2000.0, 9000.0 }, new object[] { "just escaping", 7e6, 0.0, 0.0, Math.Sqrt(2 * Gm / 7e6), 5000.0 }, new object[] { "a short while", 7e6, 0.0, 0.0, 7500.0, 1.0 }, new object[] { "back in time", 7e6, 0.0, 500.0, 7000.0, -2500.0 } };
            foreach (object[] w in ways)
            {
                double x = (double)w[1], y = (double)w[2], vx = (double)w[3], vy = (double)w[4], dt = (double)w[5], X = x, Y = y, VX = vx, VY = vy;
                int n = 400000; double h = dt / n;
                for (int i = 0; i < n; i++)     // leapfrog, finely
                {
                    double r = Math.Sqrt(X * X + Y * Y), k = Gm / (r * r * r); VX -= X * k * h / 2; VY -= Y * k * h / 2; X += VX * h; Y += VY * h;
                    r = Math.Sqrt(X * X + Y * Y); k = Gm / (r * r * r); VX -= X * k * h / 2; VY -= Y * k * h / 2;
                }
                Orbit.Coast(Gm, dt, ref x, ref y, ref vx, ref vy);
                double off = Math.Sqrt((x - X) * (x - X) + (y - Y) * (y - Y)), v = Math.Sqrt((vx - VX) * (vx - VX) + (vy - VY) * (vy - VY));
                Check(w[0] + " comes out where small steps do", off < 5 && v < 0.01, off.ToString("0.000") + " m, " + v.ToString("0.00000") + " m/s");
            }
            double a0 = 7e6, b0 = 0, va = 0, vb = Math.Sqrt(Gm / 7e6), day = 2 * Math.PI * Math.Sqrt(7e6 * 7e6 * 7e6 / Gm);
            Orbit.Coast(Gm, 1000 * day, ref a0, ref b0, ref va, ref vb);
            Check("a thousand times round is back where it began", Math.Abs(a0 - 7e6) + Math.Abs(b0) < 1, (Math.Abs(a0 - 7e6) + Math.Abs(b0)).ToString("0.000") + " m");
            a0 = 5; b0 = 6; va = 1; vb = -2; Orbit.Coast(0, 10, ref a0, ref b0, ref va, ref vb);
            Check("with nothing pulling it is a straight line", a0 == 15 && b0 == -14 && va == 1 && vb == -2);
        }

        Console.WriteLine("What a step does to the speed");
        {
            const double M = 6.684587E-12;
            Func<double, double> torch = l => 20 * l * M;
            Check("thrusters, 10 s at half of 0.5 m/s2", Math.Abs(Gain.Of(S(StepKind.Burn, 10, 1, 0.5), 0.5 * M, torch) - 2.5) < 1e-9);
            Check("a turn and a wait give nothing", Gain.Of(new[] { S(StepKind.Turn, 90), S(StepKind.Wait, 600) }, 0.5 * M, torch) == 0);
            Forecast.Field none = (double t, double x, double y, out double ax, out double ay, out double om) => { ax = ay = om = 0; return false; };
            foreach (double secs in new[] { 2.0, 30.0, 600.0 })
            {
                Step[] one = { S(StepKind.Torch, secs, 0, 0.5) };
                Forecast.Craft c = new Forecast.Craft(); Forecast.Fly(R(one), ref c, secs + 60, torch, none);
                Check("the torch for " + secs + " s gives what the panel says", Math.Abs(c.VY / M / Gain.Of(one, 0, torch) - 1) < (secs < 5 ? 0.2 : 0.02), (c.VY / M).ToString("0.0") + " m/s, said " + Gain.Of(one, 0, torch).ToString("0.0"));
            }
            Check("in few letters", Gain.Words(0) == "0.0 m/s" && Gain.Words(12.44) == "12.4 m/s" && Gain.Words(99.97) == "100 m/s" && Gain.Words(4610) == "4610 m/s" && Gain.Words(12345) == "12.3 km/s");
        }

        Console.WriteLine("The map's edge");
        {
            double x0 = -100, y0 = 50, x1 = 300, y1 = 50;
            Check("a line across is cut at both sides", Clip.Line(ref x0, ref y0, ref x1, ref y1, 200, 100, 10) && x0 == -10 && x1 == 210 && y0 == 50 && y1 == 50, x0 + " " + x1);
            x0 = 20; y0 = 20; x1 = 80; y1 = 60;
            Check("a line inside is left alone", Clip.Line(ref x0, ref y0, ref x1, ref y1, 200, 100, 10) && x0 == 20 && y1 == 60);
            x0 = -500; y0 = 0; x1 = 0; y1 = 1e9;
            Check("a line past the corner is dropped", !Clip.Line(ref x0, ref y0, ref x1, ref y1, 200, 100, 10));
            double px, py, dx, dy;
            Check("what is on the map needs no arrow", !Clip.Edge(150, 20, 200, 100, 10, out px, out py, out dx, out dy));
            Check("what is far to the right has one at the right edge", Clip.Edge(1e9, 50, 200, 100, 10, out px, out py, out dx, out dy) && Math.Abs(px - 190) < 1e-6 && Math.Abs(py - 50) < 1e-6 && dx == 1 && dy == 0, px + " " + py);
            Check("and below, at the bottom, pointing down", Clip.Edge(120, -5000, 200, 100, 10, out px, out py, out dx, out dy) && Math.Abs(py - 10) < 1e-6 && px > 100 && px < 101 && dy < -0.99, px + " " + py);
            x0 = 500; y0 = 0; x1 = 500; y1 = 90;
            Check("a line beside is dropped", !Clip.Line(ref x0, ref y0, ref x1, ref y1, 200, 100, 10));
        }

        Console.WriteLine("The panel's layout");
        {
            List<KeyValuePair<string, Layout.Box>> all = new List<KeyValuePair<string, Layout.Box>>(), text = new List<KeyValuePair<string, Layout.Box>>();
            all.Add(new KeyValuePair<string, Layout.Box>("title", Layout.Title)); all.Add(new KeyValuePair<string, Layout.Box>("screen", Layout.Screen)); all.Add(new KeyValuePair<string, Layout.Box>("run", Layout.Hazard));
            for (int i = 0; i < 4; i++) all.Add(new KeyValuePair<string, Layout.Box>("press" + i, Layout.Press(i)));
            text.Add(new KeyValuePair<string, Layout.Box>("head", Layout.Head)); text.Add(new KeyValuePair<string, Layout.Box>("foot", Layout.Foot));
            for (int side = 0; side < 2; side++) for (int i = 0; i < Layout.Rows; i++)
            {
                all.Add(new KeyValuePair<string, Layout.Box>("key" + side + i, Layout.Key(side, i)));
                text.Add(new KeyValuePair<string, Layout.Box>("label" + side + i, Layout.Cell(side, i, true))); text.Add(new KeyValuePair<string, Layout.Box>("value" + side + i, Layout.Cell(side, i, false)));
            }
            string off = "";
            for (int side = 0; side < 2; side++) for (int i = 0; i < Layout.Rows; i++)
            {
                Layout.Box k = Layout.Key(side, i), a = Layout.Alone(side, i);
                float mid = Layout.Screen.Y0 + 0.5f * (a.Y0 + a.Y1) * (Layout.Screen.Y1 - Layout.Screen.Y0);
                if (Math.Abs(mid - 0.5f * (k.Y0 + k.Y1)) > 1e-4f) off += "line " + side + i + " ";
            }
            Check("words with no label are level with their key", off == "", off);
            Check("the keys under the screen keep to its edges", Math.Abs(Layout.Press(0).X0 - Layout.Screen.X0) < 1e-5f && Math.Abs(Layout.Hazard.X1 - Layout.Screen.X1) < 1e-5f);
            foreach (List<KeyValuePair<string, Layout.Box>> set in new[] { all, text })
            {
                string wrong = "";
                for (int i = 0; i < set.Count; i++)
                {
                    Layout.Box p = set[i].Value;
                    if (p.X0 < 0.005f || p.Y0 < 0.005f || p.X1 > 0.995f || p.Y1 > 0.995f || p.X1 <= p.X0 || p.Y1 <= p.Y0) wrong += set[i].Key + " is off the edge ";
                    for (int j = i + 1; j < set.Count; j++) { Layout.Box q = set[j].Value; if (p.X0 < q.X1 - 1e-5f && q.X0 < p.X1 - 1e-5f && p.Y0 < q.Y1 - 1e-5f && q.Y0 < p.Y1 - 1e-5f) wrong += set[i].Key + " over " + set[j].Key + " "; }
                }
                Check(set == all ? "nothing on the plate overlaps" : "nothing on the screen overlaps", wrong == "", wrong);
            }
        }

        Console.WriteLine(bad == 0 ? ran + " checks, all good" : bad + " of " + ran + " FAILED");
        return bad == 0 ? 0 : 1;
    }
}
