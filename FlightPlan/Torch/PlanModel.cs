// The flight plan itself: its steps, how they are written down, and the runner that turns them into thrust,
// tick by tick. Nothing here touches the game, so tools/flightplan-tests.sh can fly it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FlightPlan
{
    internal enum StepKind { Turn, Burn, Wait, Torch }

    /// <summary>One line of the plan. Value: degrees for a turn (left is positive, as the game counts), seconds for the rest.</summary>
    internal sealed class Step
    {
        internal StepKind Kind;
        internal double Value;
        internal int Dir;               // RCS burns: 0 forward, 1 back, 2 left, 3 right
        internal double Rate = 1.0;     // RCS burns: share of full thrust. Torch burns: where the lever goes

        internal Step Copy() { return (Step)MemberwiseClone(); }

        internal static Step New(StepKind kind)
        {
            switch (kind)
            {
                case StepKind.Turn: return new Step { Kind = kind, Value = 90.0 };
                case StepKind.Burn: return new Step { Kind = kind, Value = 10.0 };
                case StepKind.Torch: return new Step { Kind = kind, Value = 60.0, Rate = Plan.TorchRates[0].Lever };
                default: return new Step { Kind = kind, Value = 60.0 };
            }
        }
    }

    internal struct TorchRate
    {
        internal readonly string Name;
        internal readonly double Lever;
        internal TorchRate(string name, double lever) { Name = name; Lever = lever; }
    }

    internal static class Plan
    {
        internal const int Most = 10;
        internal const double MaxTurn = 360.0, MinSeconds = 0.1, MaxSeconds = 99.0 * 3600.0;
        internal static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Torchship's firing rates and where its lever rests for each: read from Torchship when the game starts, so a rate added there is offered here. These stand in outside the game.</summary>
        internal static TorchRate[] TorchRates = { new TorchRate("QUARTER", 0.25), new TorchRate("HALF", 0.5), new TorchRate("FULL", 1.0) };
        internal static readonly double[] BurnRates = { 1.0, 0.75, 0.5, 0.25, 0.1 };
        private static readonly string[] DirNames = { "FWD", "BACK", "LEFT", "RIGHT" };

        // ------------------------------------------------------------- kept on the console, and so in the save

        internal static string Write(IList<Step> steps)
        {
            StringBuilder sb = new StringBuilder();
            foreach (Step s in steps)
            {
                if (sb.Length > 0) sb.Append(';');
                sb.Append((int)s.Kind).Append(' ').Append(s.Value.ToString("R", Inv)).Append(' ').Append(s.Dir).Append(' ').Append(s.Rate.ToString("R", Inv));
            }
            return sb.ToString();
        }

        /// <summary>Lines that make no sense are left out; what is read is always a plan that can be flown.</summary>
        internal static List<Step> Read(string text)
        {
            List<Step> steps = new List<Step>();
            foreach (string line in (text ?? "").Split(';'))
            {
                string[] p = line.Split(' ');
                int kind, dir;
                double value, rate;
                if (steps.Count >= Most || p.Length != 4 || !int.TryParse(p[0], NumberStyles.Integer, Inv, out kind) || kind < 0 || kind > 3 || !Num(p[1], out value)
                    || !int.TryParse(p[2], NumberStyles.Integer, Inv, out dir) || dir < 0 || dir > 3 || !Num(p[3], out rate) || rate < 0.0 || rate > 1.0) continue;
                Step s = new Step { Kind = (StepKind)kind, Dir = dir, Rate = rate };
                s.Value = Limit(s.Kind, value);
                steps.Add(s);
            }
            return steps;
        }

        internal static bool Num(string s, out double v)
        {
            return double.TryParse(s, NumberStyles.Float, Inv, out v) && !double.IsNaN(v) && !double.IsInfinity(v);
        }

        internal static double Limit(StepKind kind, double v)
        {
            return kind == StepKind.Turn ? Math.Max(-MaxTurn, Math.Min(MaxTurn, v)) : Math.Max(MinSeconds, Math.Min(MaxSeconds, v));
        }

        // ------------------------------------------------------------- in words

        internal static string Clock(double s)
        {
            if (s < 60.0 && Math.Abs(s - Math.Round(s)) > 0.049) return s.ToString("0.0", Inv) + "s";
            long n = (long)Math.Round(s);
            if (n < 60) return n + "s";
            return n < 3600 ? n / 60 + ":" + (n % 60).ToString("00") : n / 3600 + ":" + (n / 60 % 60).ToString("00") + ":" + (n % 60).ToString("00");
        }

        internal static string Name(Step s)
        {
            switch (s.Kind)
            {
                case StepKind.Turn: return s.Value < 0.0 ? "TURN RIGHT" : "TURN LEFT";
                case StepKind.Burn: return "RCS " + DirNames[s.Dir] + (s.Rate < 0.995 ? " " + Math.Round(s.Rate * 100.0).ToString(Inv) + "%" : "");
                case StepKind.Torch: return "TORCH " + RateName(s.Rate);
                default: return "WAIT";
            }
        }

        internal static string Amount(Step s)
        {
            return s.Kind == StepKind.Turn ? Math.Abs(s.Value).ToString("0.#", Inv) + "°" : Clock(s.Value);
        }

        private static string RateName(double lever)
        {
            foreach (TorchRate r in TorchRates) if (Math.Abs(r.Lever - lever) < 1e-6) return r.Name;
            return Math.Round(lever * 100.0).ToString(Inv) + "%";
        }

        /// <summary>
        /// What was typed: seconds (90, 90s), minutes and hours (2m, 1h30m), a clock (1:30, 1:00:00), or for a turn degrees,
        /// a minus or an R for right. False if it is none of these.
        /// </summary>
        internal static bool Typed(StepKind kind, string text, out double value)
        {
            value = 0.0;
            string t = (text ?? "").Trim().ToLowerInvariant().Replace(" ", "").Replace("°", "").Replace(',', '.');
            if (t.Length == 0) return false;
            if (kind == StepKind.Turn)
            {
                char end = t[t.Length - 1];
                bool right = end == 'r';
                if (right || end == 'l') t = t.Substring(0, t.Length - 1);
                if (!Num(t, out value)) return false;
                if (right) value = -Math.Abs(value);
                value = Limit(kind, value);
                return true;
            }
            if (t.IndexOf(':') >= 0)
            {
                string[] p = t.Split(':');
                if (p.Length > 3) return false;
                foreach (string part in p)
                {
                    double v;
                    if (!Num(part, out v) || v < 0.0) return false;
                    value = value * 60.0 + v;
                }
            }
            else
            {
                int from = 0;
                for (int i = 0; i < t.Length; i++)
                {
                    double unit = t[i] == 'h' ? 3600.0 : (t[i] == 'm' ? 60.0 : (t[i] == 's' ? 1.0 : 0.0));
                    if (unit == 0.0) continue;
                    double v;
                    if (!Num(t.Substring(from, i - from), out v) || v < 0.0) return false;
                    value += v * unit;
                    from = i + 1;
                }
                if (from < t.Length)
                {
                    double v;
                    if (from > 0 || !Num(t, out v) || v < 0.0) return false;
                    value = v;
                }
            }
            value = Limit(kind, value);
            return true;
        }

        /// <summary>One press of + or -: a step that suits the size of what is there.</summary>
        internal static double Nudge(StepKind kind, double v, int way)
        {
            if (kind == StepKind.Turn) return Limit(kind, Math.Round(v) + way);
            double by = v < 60.0 || (v == 60.0 && way < 0) ? 1.0 : (v < 600.0 || (v == 600.0 && way < 0) ? 10.0 : (v < 3600.0 || (v == 3600.0 && way < 0) ? 60.0 : 600.0));
            return Limit(kind, v + way * by);
        }

        internal static double NextRate(Step s)
        {
            if (s.Kind == StepKind.Torch)
            {
                for (int i = 0; i < TorchRates.Length; i++) if (Math.Abs(TorchRates[i].Lever - s.Rate) < 1e-6) return TorchRates[(i + 1) % TorchRates.Length].Lever;
                return TorchRates[0].Lever;
            }
            for (int i = 0; i < BurnRates.Length; i++) if (Math.Abs(BurnRates[i] - s.Rate) < 1e-6) return BurnRates[(i + 1) % BurnRates.Length];
            return BurnRates[0];
        }

        /// <summary>About how long a plan takes, from a ship that is not spinning.</summary>
        internal static double Length(IList<Step> steps)
        {
            double t = 0.0;
            foreach (Step s in steps) t += s.Kind == StepKind.Turn ? (s.Value == 0.0 ? 0.0 : Math.Abs(s.Value) / 6.0 + 0.5) : s.Value;
            return t;
        }
    }

    /// <summary>What to do for the tick about to be flown.</summary>
    internal struct Order
    {
        internal double X, Y, R;        // the thruster orders, as the game's Ship.Maneuver takes them
        internal bool SetSpin;          // the spin is within a hair of what it should be: set it
        internal double Spin;
        internal double Lever;          // the torch lever, or NaN to leave it alone
    }

    /// <summary>
    /// Flies a plan. Tick is called just before each stretch of game time, with the ship's heading and spin as they
    /// stand, and says what to do for that stretch. It holds times and angles, never a course: a burn is so many
    /// seconds whatever it achieves, and a turn is so many degrees from wherever the ship was pointing.
    ///
    /// First of all it stops the ship's spin. Turns run at 6 degrees a second.
    ///
    /// The game's turning thrust: an order R held for a tick of dt changes the spin by R dt at once and by R dt again over
    /// the tick, so 2 R dt, and turns the ship by (spin before) dt + 1.5 R dt^2. That 2 is only where it starts: what
    /// each order really does is measured, so thrusters that turn the ship more or less briskly are flown the same.
    /// </summary>
    internal sealed class Runner
    {
        internal const double TurnRate = 6.0 * Math.PI / 180.0;
        internal const double MaxOrder = 0.1;           // turning order: 6 degrees a second is reached in about half a second
        internal const double StallTime = 5.0;          // seconds of thrust that turns nothing before it gives up
        internal const double Near = 1e-4, Still = 1e-5;

        internal readonly List<Step> Steps;
        internal int At = -1;                           // -1: stopping the spin; Steps.Count: finished
        internal double T;                              // seconds into the step
        internal bool Lit;                              // a torch step has moved the lever and not yet put it back
        internal string Fault;

        private bool turning;
        private double left, w0, gain = 2.0, stall, sent, sentDt, prevTheta, prevW;

        internal Runner(List<Step> steps) { Steps = steps; }

        internal bool Done { get { return At >= Steps.Count; } }
        internal Step Now { get { return At >= 0 && At < Steps.Count ? Steps[At] : null; } }

        internal double Remaining
        {
            get
            {
                Step s = Now;
                if (s == null) return 0.0;
                return s.Kind == StepKind.Turn ? (turning ? Math.Abs(left) : Math.Abs(s.Value) * Math.PI / 180.0) / TurnRate : Math.Max(0.0, s.Value - T);
            }
        }

        /// <summary>The longest stretch worth flying in one go from here when time is being skipped. coast: the longest the orbit allows.</summary>
        internal double Stretch(double coast)
        {
            if (Done) return coast;
            Step s = Now;
            if (s == null || s.Kind == StepKind.Turn) return Math.Min(0.0625, coast);
            return Math.Min(Math.Max(0.001, s.Value - T), coast);
        }

        private void Next() { At++; T = 0.0; turning = false; stall = 0.0; }

        internal Order Tick(double dt, double theta, double w)
        {
            Order o = new Order { Lever = double.NaN };
            Measure(theta, w);
            if (!(dt > 0.0)) return o;
            double avail = dt;
            for (int guard = 0; guard < 64 && !Done && avail > 1e-12; guard++)
            {
                if (At < 0)
                {
                    if (Math.Abs(w) < Still) { o.SetSpin = true; o.Spin = w = 0.0; Next(); continue; }
                    if (stall > StallTime) { Fault = "RCS CANNOT STOP THE SPIN"; At = Steps.Count; break; }
                    o.R = Send(-w, dt, theta, w);
                    break;
                }
                Step s = Steps[At];
                if (s.Kind == StepKind.Turn)
                {
                    if (avail < dt - 1e-12) break;          // turns start on a whole tick
                    if (!turning) { turning = true; left = s.Value * Math.PI / 180.0; w0 = w; stall = 0.0; }
                    double v = w - w0;
                    if (stall > StallTime) { Next(); continue; }        // nothing to turn with: the step comes to nothing, as a dry burn does
                    if (Math.Abs(left) < Near && Math.Abs(v) < Still) { o.SetSpin = true; o.Spin = w = w0; Next(); continue; }
                    o.R = Send(Wanted(v, dt) - v, dt, theta, w);
                    break;
                }
                double rest = s.Value - T;
                if (s.Kind == StepKind.Torch)
                {
                    if (!Lit || T <= 0.0) { Lit = true; o.Lever = s.Rate; }
                    // The lever can only be moved between ticks, so the burn ends at whichever edge is nearer.
                    if (rest <= avail * 0.5 || rest <= 1e-9) { Lit = false; o.Lever = 0.0; avail -= Math.Max(0.0, rest); Next(); continue; }
                    T = Math.Min(s.Value, T + avail);
                    break;
                }
                double use = Math.Min(rest, avail);
                if (use > 0.0 && s.Kind == StepKind.Burn)
                {
                    double f = s.Rate * use / dt;           // a burn that ends inside the tick fires that much weaker for all of it
                    if (s.Dir == 0) o.Y += f; else if (s.Dir == 1) o.Y -= f; else if (s.Dir == 2) o.X -= f; else o.X += f;
                }
                T += use;
                avail -= use;
                if (T >= s.Value - 1e-9) Next(); else break;
            }
            if (o.R == 0.0) { sent = 0.0; }
            prevTheta = theta; prevW = w; sentDt = dt;
            return o;
        }

        /// <summary>The order that changes the spin by dv over this tick, as near as the limit allows.</summary>
        private double Send(double dv, double dt, double theta, double w)
        {
            double r = dv / (gain * dt);
            sent = Math.Max(-MaxOrder, Math.Min(MaxOrder, r));
            return sent;
        }

        /// <summary>The spin to have at the end of this tick.</summary>
        private double Wanted(double v, double dt)
        {
            double a = MaxOrder * gain * dt;
            // Two ticks from done: the spin from which one more tick stops the ship exactly on the angle.
            double last = left / dt - 0.25 * v;
            if (Math.Abs(last) <= Math.Min(a, TurnRate) && Math.Abs(last - v) <= a) return last;
            double way = left < 0.0 ? -1.0 : 1.0;
            double c = Math.Abs(left) - 0.25 * way * v * dt;
            double acc = a / dt;
            double fast = c <= 0.0 ? 0.0 : acc * (Math.Sqrt(dt * dt + 2.0 * c / acc) - dt);      // stops in what is left, with a little to spare
            return way * Math.Min(TurnRate, fast);
        }

        /// <summary>What the last tick did: how far the ship turned, and what the turning order was worth.</summary>
        private void Measure(double theta, double w)
        {
            if (!(sentDt > 0.0)) return;
            if (turning)
            {
                double d = (theta - prevTheta) % (2.0 * Math.PI);
                if (d > Math.PI) d -= 2.0 * Math.PI; else if (d < -Math.PI) d += 2.0 * Math.PI;
                left -= d - w0 * sentDt;
            }
            double push = sent * sentDt;
            if (Math.Abs(push * gain) > 1e-6)
            {
                double ratio = (w - prevW) / push;
                if (ratio < 0.002) stall += sentDt;
                else
                {
                    stall = 0.0;
                    if (Math.Abs(push) > 1e-4) gain += 0.5 * (Math.Min(20.0, ratio) - gain);
                }
            }
            sentDt = 0.0;
        }

        // ------------------------------------------------------------- where it has got to, for the save

        internal string Write()
        {
            double[] v = { At, T, Lit ? 1 : 0, turning ? 1 : 0, left, w0, gain, stall, sent, sentDt, prevTheta, prevW };
            string[] s = new string[v.Length];
            for (int i = 0; i < v.Length; i++) s[i] = v[i].ToString("R", Plan.Inv);
            return string.Join(" ", s);
        }

        internal static Runner Read(List<Step> steps, string text)
        {
            string[] p = (text ?? "").Split(' ');
            if (p.Length != 12) return null;
            double[] v = new double[12];
            for (int i = 0; i < 12; i++) if (!Plan.Num(p[i], out v[i])) return null;
            if (v[0] < -1 || v[0] > steps.Count || !(v[6] > 0.0)) return null;
            return new Runner(steps) { At = (int)v[0], T = v[1], Lit = v[2] != 0, turning = v[3] != 0, left = v[4], w0 = v[5], gain = v[6], stall = v[7], sent = v[8], sentDt = v[9], prevTheta = v[10], prevW = v[11] };
        }

        internal Runner Copy() { return Read(Steps, Write()); }
    }

    /// <summary>
    /// Where a plan would take the ship, worked out without touching it, so the skip screen can refuse a skip that ends in
    /// a planet. The same runner flies a point with steady mass and full tanks.
    /// </summary>
    internal static class Forecast
    {
        internal struct Craft
        {
            internal double X, Y, VX, VY, Theta, W;     // AU, AU/s, radians
            internal double Rcs;                        // AU/s2 at full thrust
            internal double TorchNow;                   // AU/s2 it is making as the forecast starts
        }

        /// <summary>The pull at a place and time, how fast an orbit there turns (radians a second), and whether the place is inside something.</summary>
        internal delegate bool Field(double t, double x, double y, out double ax, out double ay, out double omega);

        /// <summary>Torchship's thrust follows the lever by 0.8 g for each turn of the reactor, 0.27 s.</summary>
        internal const double TorchRise = 0.8 * 9.81 * 6.684587E-12 / 0.27;

        /// <summary>How long to coast in one go where an orbit turns at omega, for a stretch of that many radians.</summary>
        internal static double Coast(double omega, double share) { return Math.Max(1.0, Math.Min(60.0, share / Math.Max(omega, 1e-9))); }

        /// <summary>Seconds until the ship is inside something, or -1 if it gets through the whole stretch.</summary>
        internal static double Fly(Runner run, ref Craft c, double seconds, Func<double, double> torch, Field field)
        {
            double t = 0.0, ax, ay, om, thrust = c.TorchNow, want = c.TorchNow;
            if (field(0.0, c.X, c.Y, out ax, out ay, out om)) return 0.0;
            while (t < seconds - 1e-6)
            {
                double dt = Math.Min(seconds - t, run.Stretch(Coast(om, 0.02)));
                if (thrust != want) dt = Math.Min(dt, 0.27);
                Order o = run.Tick(dt, c.Theta, c.W);
                if (o.SetSpin) c.W = o.Spin;
                if (!double.IsNaN(o.Lever)) want = o.Lever > 0.0 ? torch(o.Lever) : 0.0;
                double most = TorchRise * dt;
                double mean = thrust;
                thrust += Math.Max(-most, Math.Min(most, want - thrust));
                mean = 0.5 * (mean + thrust);
                double turn = c.W * dt + 1.5 * o.R * dt * dt;
                double cos = Math.Cos(c.Theta), sin = Math.Sin(c.Theta);
                double fx = o.X * c.Rcs, fy = o.Y * c.Rcs + mean;
                double tx = fx * cos - fy * sin, ty = fx * sin + fy * cos;
                c.X += c.VX * dt + 0.5 * (ax + tx) * dt * dt;
                c.Y += c.VY * dt + 0.5 * (ay + ty) * dt * dt;
                double bx, by;
                t += dt;
                bool hit = field(t, c.X, c.Y, out bx, out by, out om);
                c.VX += (0.5 * (ax + bx) + tx) * dt;
                c.VY += (0.5 * (ay + by) + ty) * dt;
                ax = bx; ay = by;
                c.Theta += turn;
                c.W += 2.0 * o.R * dt;
                if (hit) return t;
            }
            return -1.0;
        }
    }
}
