// The Approach module's sums (Torch/ArriveModel.cs) without the game: a point of a ship flown to a stop by its law over many
// starts, thrusts, pulls and clocks; the time and delta-v it says beforehand; the four keys; and what the display reads.
// Run by tools/flightplan-tests.sh, before the same law is flown on the game's own ships (ArriveTests.cs).
using System;
using System.Linq;
using Torchship.NavMods;

internal static class ArriveSums
{
    private static int bad, ran;
    private static void Check(string what, bool ok, string saw = "")
    {
        ran++;
        if (!ok) bad++;
        Console.WriteLine((ok ? "  ok    " : "  FAIL  ") + what + (saw == "" ? "" : "   (" + saw + ")"));
    }

    private sealed class Run
    {
        internal double Time, Dv, Least = double.PositiveInfinity, Fastest, Jump, SaidTime, SaidDv, Off, Speed;
        internal bool There, Turned;
        internal string Phases = "";
    }

    private static Run Fly(ArriveSet set, double range, double closing, double crossing, double lean, double full, double gx, double gy, Func<double> clock, double worn = 1.0, double limit = 40000)
    {
        const double Contact = 60;
        double x = 0, y = -(range + Contact), vx = crossing, vy = closing, rot = lean, spin = 0, hadX = -gx, hadY = -gy, dist = 0, turned = 0, pace = double.NaN;
        Run r = new Run();
        bool pointed = false;
        ArrivePhase was = ArrivePhase.None;
        while (r.Time < limit)
        {
            double dt = clock();
            ArriveSight s = new ArriveSight { Dx = -x, Dy = -y, Vx = vx, Vy = vy, Contact = Contact, Rot = rot, Spin = spin, PullX = gx, PullY = gy, HadX = hadX, HadY = hadY, FeltX = hadX, FeltY = hadY, Full = full, Pointed = pointed, Was = was, Dt = dt, Pace = pace = ArriveLaw.Paced(pace, dt) };
            if (r.Time == 0) ArriveLaw.Reckon(set, s, out r.SaidTime, out r.SaidDv);
            ArriveOrder o = ArriveLaw.Step(set, s);
            if (Math.Abs(o.X) > 1.0000001 || Math.Abs(o.Y) > 1.0000001 || double.IsNaN(o.X + o.Y + o.R)) throw new Exception("an order past full");
            pointed = o.Pointed || (turned += dt) > ArriveLaw.Patience;
            if (o.Phase != was) { was = o.Phase; r.Phases += r.Phases == "" ? o.Phase.ToString() : " " + o.Phase; }
            if (o.Done) { r.There = true; break; }
            double c = Math.Cos(rot), n = Math.Sin(rot), ax = (o.X * c - o.Y * n) * full, ay = (o.X * n + o.Y * c) * full;
            r.Jump = Math.Max(r.Jump, Math.Sqrt((ax - hadX) * (ax - hadX) + (ay - hadY) * (ay - hadY)));
            r.Dv += Math.Sqrt(ax * ax + ay * ay) * dt;
            hadX = ax; hadY = ay;
            ax = ax * worn + gx; ay = ay * worn + gy;
            x += vx * dt + ax * dt * dt / 2; y += vy * dt + ay * dt * dt / 2;
            vx += ax * dt; vy += ay * dt;
            spin += o.R * dt;
            rot += spin * dt;
            dist = Math.Sqrt(x * x + y * y);
            r.Least = Math.Min(r.Least, dist - Contact);
            r.Fastest = Math.Max(r.Fastest, -(x * vx + y * vy) / dist);
            r.Time += dt;
        }
        r.Off = Math.Sqrt(x * x + y * y) - Contact - set.StopKm * 1000;
        r.Speed = Math.Sqrt(vx * vx + vy * vy);
        r.Turned = pointed;
        return r;
    }

    /// <summary>Where each lit part goes, for art/tools/approach-panel-preview.py: what it is cut from and where it is laid.</summary>
    private static void Lay(ArriveShown s)
    {
        Action<ArriveFace.Rect, ArriveFace.Rect> put = (from, to) => Console.WriteLine(string.Join(" ", new[] { from.X, from.Y, from.W, from.H, to.X, to.Y, to.W, to.H }.Select(v => v.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray()));
        for (int c = 0; c < 4; c++) for (int i = 0; i < ArriveFace.Digits[c]; i++) if (s.Words[c][i] != ' ') put(ArriveFace.OnSheet(s.Words[c][i]), ArriveFace.Digit(c, i));
        if (s.Point) put(ArriveFace.PointOnSheet, ArriveFace.Point);
        if (s.Colon) put(ArriveFace.ColonOnSheet, ArriveFace.Colon);
        if (s.Hours) put(ArriveFace.HoursOnSheet, ArriveFace.Hours);
        if (s.Phase != ArrivePhase.None) put(ArriveFace.PhaseOnSheet((int)s.Phase), ArriveFace.Phase((int)s.Phase));
        if (s.On) put(ArriveFace.LampOnSheet, ArriveFace.Lamp);
        for (int i = 0; i < 5; i++) { ArriveFace.Rect k = i < 4 ? ArriveFace.Key(i) : ArriveFace.Engage; Console.WriteLine("key " + string.Join(" ", new[] { k.X, k.Y, k.W, k.H }.Select(v => v.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray())); }
    }

    private static int Main(string[] args)
    {
        if (args.Length == 7)       // speed, km, time, delta-v, phase, on, err
        {
            Func<int, double> of = i => double.Parse(args[i], System.Globalization.CultureInfo.InvariantCulture);
            Lay(ArriveShown.Of(new ArriveSet { Speed = of(0), StopKm = of(1) }, of(2), of(3), (ArrivePhase)(int)of(4), of(5) > 0, of(6) > 0, true));
            return 0;
        }
        Console.WriteLine("Approach: flown to a stop by its own sums");
        Random dice = new Random(11);
        Func<double, Func<double>> about = step => () => step * (0.7 + 0.6 * dice.NextDouble());
        ArriveSet far = new ArriveSet { Speed = 500, StopKm = 1 };
        foreach (double step in new[] { 1.0 / 60, 16.0 / 60, 16.0 / 20 })
        {
            Run r = Fly(far, 300e3, 0, 0, 2.0, 3.0, 0, 0, about(step));
            Check("300 km at 500 m/s, steps of about " + step.ToString("0.000") + " s: there and stopped", r.There && Math.Abs(r.Off) < 1.01 && r.Speed < 0.08 && r.Fastest < 505 && r.Least > 995, "in " + r.Time.ToString("0") + " s for " + r.Dv.ToString("0") + " m/s; " + r.Phases);
            Check("  as it said it would", Math.Abs(r.Time - r.SaidTime) < 0.06 * r.Time && Math.Abs(r.Dv - r.SaidDv) < 0.05 * r.Dv, r.SaidTime.ToString("0") + " s, " + r.SaidDv.ToString("0") + " m/s");
            Check("  through its four phases in order", r.Phases == "Turn Close Brake Stop", r.Phases);
        }
        int stuck = 0, wide = 0, hit = 0, rough = 0, n = 0, back = 0; string worst = "";
        double slowest = 0, dearest = 0;
        for (int i = 0; i < 1500; i++)
        {
            double full = Math.Pow(10, dice.NextDouble() * 2.5 - 0.7), range = Math.Pow(10, 3.2 + dice.NextDouble() * 2.3), v = 20 + dice.NextDouble() * 780, step = new[] { 1.0 / 60, 0.27, 0.8, 2.0 }[i % 4];
            double brake = 0.5 * Math.Min(9.81, full), stop = 1 + Math.Floor(dice.NextDouble() * Math.Min(20, range / 2000)), room = Math.Max(0, range - stop * 1000);
            double closing = (dice.NextDouble() * 1.3 - 0.5) * Math.Min(v, Math.Sqrt(2 * brake * room)), crossing = (dice.NextDouble() - 0.5) * 60, a = dice.NextDouble() * 6.3, g = i % 3 == 0 ? Math.Min(9.5, 0.45 * full * dice.NextDouble()) : 0;
            ArriveSet set = new ArriveSet { Speed = Math.Round(v), StopKm = stop };
            Run r = Fly(set, range, closing, crossing, dice.NextDouble() * 6.3, full, g * Math.Cos(a), g * Math.Sin(a), about(step));
            n++;
            if (step < 1 && closing <= v && r.Phases.Split(' ').Length > 4) back++;
            if (!r.There) { stuck++; worst = "stuck " + r.Off.ToString("0.0") + " m off at " + r.Speed.ToString("0.00") + ", thrust " + full.ToString("0.0") + " step " + step + " pull " + g.ToString("0.0"); }
            else if (Math.Abs(r.Off) > 1.01 || r.Speed > 0.1) wide++;
            if (closing <= v && r.Least < Math.Min(range, stop * 1000) - (step < 1 ? 60 : 300)) { hit++; worst = r.Least.ToString("0") + " m for " + stop + " km, thrust " + full.ToString("0.0") + ", from " + range.ToString("0") + " at " + closing.ToString("0") + " step " + step; }
            if (g == 0 && room > 5e3 && step < 1 && closing > -20) { slowest = Math.Max(slowest, Math.Abs(r.Time - r.SaidTime) - 0.05 * r.Time); dearest = Math.Max(dearest, Math.Abs(r.Dv - r.SaidDv) / (r.Dv + 60)); }
            if (r.Jump > 0.31 * 9.81) rough++;
        }
        Check(n + " approaches of every sort, steps to 2 s, a third against a pull: all arrive", stuck == 0 && wide == 0, stuck + " stuck, " + wide + " out of place" + (stuck > 0 ? "; " + worst : ""));
        Check("  none runs more than 60 m past the distance set, or 300 m at two seconds a step", hit == 0, hit + "; " + (hit > 0 ? worst : ""));
        Check("  the time and delta-v it says are near enough with 5 km to go, with no pull", slowest < 30 && dearest < 0.3, "by at most " + slowest.ToString("0") + " s over a twentieth, and " + dearest.ToString("0.00"));
        Check("  the lamps go one way, but for a few", back < n / 50, back.ToString());
        Check("  nobody aboard is shaken", rough == 0, rough.ToString());
        Run t = Fly(new ArriveSet { Speed = 100, StopKm = 1 }, 300, 0, 0, 0, 2, 0, 0, about(1.0 / 60));
        Check("nearer than the distance set, she backs off to it", t.There && t.Least > 295, t.Time.ToString("0") + " s");
        t = Fly(new ArriveSet { Speed = 100, StopKm = 1 }, 20e3, 900, 0, 0, 2, 0, 0, about(1.0 / 60));
        Check("far too fast to stop, she brakes at once, goes by and comes back", t.There && t.Phases.StartsWith("Brake"), t.Phases + "; said " + t.SaidDv.ToString("0") + ", took " + t.Dv.ToString("0"));
        t = Fly(new ArriveSet { Speed = 200, StopKm = 2 }, 50e3, 0, 20, 1, 2, 0, 0, about(1.0 / 60), 0.8);
        Check("with thrusters that give a fifth less than they say she still stops there", t.There && t.Least > 1900, t.Phases);

        Console.WriteLine("Approach: the keys");
        ArriveKeys k = new ArriveKeys();
        ArriveSet s0 = new ArriveSet { Speed = 100, StopKm = 5 };
        k.Down(0, 1, s0);
        ArriveSet q = k.Hold(s0, 0);
        Check("a press moves it by one, paused or not", q.Speed == 101 && q.StopKm == 5);
        Func<int, int, double, double, ArriveSet> held = (row, way, secs, frame) => { ArriveKeys e = new ArriveKeys(); ArriveSet z = s0; e.Down(row, way, z); for (double c = 0; c < secs - 1e-9; c += frame) z = e.Hold(z, frame); return z; };
        double[] at = new[] { 1.0, 2, 3, 4, 5 }.Select(c => held(0, 1, c, 1.0 / 60).Speed).ToArray();
        Check("held, it runs on faster and faster", Enumerable.Range(1, 3).All(i => at[i + 1] - at[i] > 1.4 * (at[i] - at[i - 1])), string.Join(", ", at.Select(c => c.ToString("0")).ToArray()) + " after 1 to 5 s");
        Check("  the same whatever the frame rate", Math.Abs(held(0, 1, 4, 1.0 / 30).Speed - held(0, 1, 4, 1.0 / 144).Speed) < 0.05 * at[3]);
        Check("  and by the game's clock: half a second at 16x is eight seconds", held(0, 1, 0.5 * 16, 16.0 / 60).Speed > 1000, held(0, 1, 8, 16.0 / 60).Speed.ToString("0"));
        Check("the distance: a tenth of a km a press, and no figure is skipped to a round one", Math.Abs(held(1, 1, 0.1, 0.1).StopKm - 5.1) < 1e-9 && Math.Abs(held(1, -1, 0.1, 0.1).StopKm - 4.9) < 1e-9);
        ArriveKeys low = new ArriveKeys();
        ArriveSet near = new ArriveSet { Speed = 100, StopKm = 1.1 };
        low.Down(1, -1, near); near = low.Hold(near, 0);
        bool fine = !low.Err && near.StopKm == 1.0;
        low.Up(); low.Down(1, -1, near); near = low.Hold(near, 0);
        Check("down to 1.0 km and no further: below it, ERR", fine && low.Err && near.StopKm == 1.0);
        low.Down(1, 1, near);
        Check("  and the next key clears it", !low.Err);
        Check("speed stays from 1 to 9999, distance to 999 km", held(0, -1, 30, 0.1).Speed == 1 && held(0, 1, 60, 0.1).Speed == 9999 && held(1, 1, 60, 0.1).StopKm == 999);
        ArriveSet w = new ArriveSet { Speed = 437, StopKm = 12.3 }, b = ArriveSet.Read(w.Write());
        Check("kept and read back; a spoilt one is as new", b.Speed == 437 && b.StopKm == 12.3 && new[] { null, "", "5", "x|1", "NaN|1", "5|0.2", "0|5", "5|5|5" }.All(c => ArriveSet.Read(c).Speed == 100 && ArriveSet.Read(c).StopKm == 1));

        Console.WriteLine("Approach: the display");
        bool p, h;
        Func<double, string> reads = km => { string c = ArriveFace.Stop(km, out p); return c + (p ? "." : ""); }, time = c => { string y = ArriveFace.Time(c, out h); return y + (h ? "H" : ""); };
        Check("distance", reads(1) == " 10." && reads(12.3) == "123." && reads(99.9) == "999." && reads(100) == "100" && reads(300) == "300" && reads(999) == "999", string.Join(" ", new[] { reads(1), reads(12.3), reads(300) }));
        Check("time", time(620) == "1020" && time(5) == " 005" && time(5999) == "9959" && time(6000) == " 140H" && time(86400) == "2400H" && time(double.PositiveInfinity) == "----" && time(double.NaN) == "----");
        Check("speed and delta-v", ArriveFace.Speed(500) == " 500" && ArriveFace.Whole(1010, 4) == "1010" && ArriveFace.Whole(9999.7, 4) == "----" && ArriveFace.Whole(0.2, 4) == "   0");
        ArriveShown shown = ArriveShown.Of(new ArriveSet { Speed = 500, StopKm = 1 }, double.NaN, double.NaN, ArrivePhase.None, false, false, true), wrong = ArriveShown.Of(new ArriveSet { Speed = 500, StopKm = 1 }, 5, 5, ArrivePhase.None, false, true, true), gone = ArriveShown.Of(new ArriveSet { Speed = 500, StopKm = 1 }, 5, 5, ArrivePhase.None, false, true, false);
        Check("with no target, dashes for time and delta-v and no colon", string.Join("|", shown.Words) == " 500| 10|----|----" && shown.Point && !shown.Colon, string.Join("|", shown.Words));
        Check("ERR flashes in place of the distance, without its point", wrong.Words[1] == "Err" && !wrong.Point && gone.Words[1] == "   " && !gone.Point && gone.Words[0] == " 500");
        Check("every figure is one the display has", " 0123456789Er-".All(ArriveFace.Knows));
        string over = "";
        ArriveFace.Rect[] sheet = "0123456789Er-".Select(ArriveFace.OnSheet).Concat(Enumerable.Range(0, 4).Select(ArriveFace.PhaseOnSheet)).Concat(new[] { ArriveFace.PointOnSheet, ArriveFace.ColonOnSheet, ArriveFace.HoursOnSheet, ArriveFace.LampOnSheet }).ToArray();
        for (int i = 0; i < sheet.Length; i++)
        {
            if (sheet[i].X < 0 || sheet[i].Y < 0 || sheet[i].X + sheet[i].W > ArriveFace.SheetW || sheet[i].Y + sheet[i].H > ArriveFace.SheetH) over += i + " off the sheet ";
            for (int j = i + 1; j < sheet.Length; j++) if (sheet[i].X < sheet[j].X + sheet[j].W && sheet[j].X < sheet[i].X + sheet[i].W && sheet[i].Y < sheet[j].Y + sheet[j].H && sheet[j].Y < sheet[i].Y + sheet[i].H) over += i + " over " + j + " ";
        }
        Check("the lit parts lie apart on their sheet", over == "", over);
        Console.WriteLine(bad == 0 ? ran + " checks, all good" : bad + " of " + ran + " FAILED");
        return bad == 0 ? 0 : 1;
    }
}
