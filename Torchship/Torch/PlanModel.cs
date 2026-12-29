// The flight plan itself: its steps, how they are written down, and the runner that turns them into thrust,
// tick by tick. Nothing here touches the game, so tools/flightplan-tests.sh can fly it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Torchship.NavMods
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
                case StepKind.Turn: return new Step { Kind = kind, Value = -90.0 };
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
        internal static readonly string[] DirNames = { "FWD", "BACK", "LEFT", "RIGHT" };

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

        /// <summary>A turn as the panel shows it: left is minus, right is plus (the author: "a left turn is -n degrees"). The game counts the other way.</summary>
        private static double Shown(double turn) { return turn == 0.0 ? 0.0 : -turn; }

        internal static string Amount(Step s)
        {
            return s.Kind == StepKind.Turn ? Shown(s.Value).ToString("+0.#;-0.#;0", Inv) + "°" : Clock(s.Value);
        }

        /// <summary>For the plan page: what the step is, and beside it how much.</summary>
        internal static string Label(Step s) { return s.Kind == StepKind.Turn ? "TURN" : Name(s); }
        internal static string Sized(Step s) { return s.Kind == StepKind.Turn ? Amount(s) + "  " + Clock(Length(new[] { s })) : Amount(s); }

        internal static string RateName(double lever)
        {
            foreach (TorchRate r in TorchRates) if (Math.Abs(r.Lever - lever) < 1e-6) return r.Name;
            return Math.Round(lever * 100.0).ToString(Inv) + "%";
        }

        /// <summary>
        /// One press of a - or + key: a second or a degree. Of a double key: on to the next whole minute, or the next 15 degrees.
        /// Held a while (fast), times go ten times as far and stop at one second. A turn goes through nothing and out the other side.
        /// </summary>
        internal static double Press(StepKind kind, double v, bool big, int way, bool fast)
        {
            bool turn = kind == StepKind.Turn;
            double unit = (turn ? (big ? 15.0 : 1.0) : (big ? 60.0 : 1.0) * (fast ? 10.0 : 1.0)), size = turn ? Shown(v) : v;
            double to = way > 0 ? (Math.Floor(size / unit + 1e-9) + 1.0) * unit : (Math.Ceiling(size / unit - 1e-9) - 1.0) * unit;
            return Limit(kind, turn ? Shown(to) : Math.Max(1.0, to));
        }

        /// <summary>The step whose end the map is put to, from the plan page's keys: - and + go a step, the double keys to the present (-1) and to the plan's end.</summary>
        internal static int Look(int at, int steps, bool big, int way)
        {
            return big ? (way < 0 ? -1 : steps - 1) : Math.Max(-1, Math.Min(steps - 1, Math.Min(at, steps - 1) + way));
        }

        /// <summary>The next kind of step. Seconds carry over from one timed step to another.</summary>
        internal static Step Other(Step s)
        {
            Step n = Step.New((StepKind)(((int)s.Kind + 1) % 4));
            if (s.Kind != StepKind.Turn && n.Kind != StepKind.Turn) n.Value = s.Value;
            return n;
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
        internal static double Length(IList<Step> steps) { return Length(steps, steps.Count); }

        /// <summary>The same for the first so many steps.</summary>
        internal static double Length(IList<Step> steps, int first)
        {
            double t = 0.0;
            for (int i = 0; i < first; i++) { Step s = steps[i]; t += s.Kind == StepKind.Turn ? (s.Value == 0.0 ? 0.0 : Math.Abs(s.Value) / 6.0 + 0.5) : s.Value; }
            return t;
        }
    }

    /// <summary>What a step's thrust is worth.</summary>
    internal static class Gain
    {
        private const double Metre = 6.684587E-12;      // in AU, as the game has it

        /// <summary>
        /// The change of speed a step gives, metres a second: 0 for a turn or a wait. rcs: AU/s2 at full thrust; torch: the same for a lever.
        /// The torch comes up and dies away at the same pace, so what it lacks at the start it makes good after the lever is back.
        /// </summary>
        internal static double Of(Step s, double rcs, Func<double, double> torch)
        {
            double push = s.Kind == StepKind.Burn ? s.Rate * rcs : s.Kind == StepKind.Torch ? torch(s.Rate) : 0.0;
            return push * s.Value / Metre;
        }

        internal static double Of(IList<Step> steps, double rcs, Func<double, double> torch)
        {
            double all = 0.0;
            foreach (Step s in steps) all += Of(s, rcs, torch);
            return all;
        }

        /// <summary>A speed in few letters.</summary>
        internal static string Words(double mps)
        {
            if (mps < 99.95) return mps.ToString("0.0", Plan.Inv) + " m/s";
            return mps < 9999.5 ? mps.ToString("0", Plan.Inv) + " m/s" : (mps / 1000.0).ToString("0.0", Plan.Inv) + " km/s";
        }
    }

    /// <summary>Where something that only coasts will be: round one body, by Kepler, in one go however far ahead.</summary>
    internal static class Orbit
    {
        /// <summary>Moves a place and speed, as seen from the body, on by dt seconds. gm: the body's pull times distance squared; 0 for a straight line.</summary>
        internal static void Coast(double gm, double dt, ref double x, ref double y, ref double vx, ref double vy)
        {
            double r0 = Math.Sqrt(x * x + y * y);
            if (!(gm > 0.0) || !(r0 > 0.0) || dt == 0.0) { x += vx * dt; y += vy * dt; return; }
            // Universal variables: one way of working for a circle, an ellipse and a flyby alike.
            double root = Math.Sqrt(gm), radial = (x * vx + y * vy) / r0, a = 2.0 / r0 - (vx * vx + vy * vy) / gm;      // a: one over the half length of the orbit
            if (a > 0.0) dt = Math.IEEERemainder(dt, 2.0 * Math.PI / (root * a * Math.Sqrt(a)));
            double want = root * dt, k = r0 * radial / root, c, s, lo = 0.0, hi = dt < 0.0 ? -Math.Sqrt(r0) : Math.Sqrt(r0);
            for (int i = 0; i < 200 && Math.Abs(Span(hi, r0, k, a, out c, out s)) < Math.Abs(want); i++) { lo = hi; hi *= 1.5; }
            double q = hi;
            for (int i = 0; i < 100; i++)
            {
                double off = Span(q, r0, k, a, out c, out s) - want;
                if ((off > 0.0) == (hi > lo)) hi = q; else lo = q;
                if (Math.Abs(off) <= 1e-14 * Math.Abs(want) || Math.Abs(hi - lo) <= 1e-15 * Math.Abs(hi)) break;
                double slope = k * q * (1.0 - a * q * q * s) + (1.0 - a * r0) * q * q * c + r0, next = q - off / slope;
                q = next > Math.Min(lo, hi) && next < Math.Max(lo, hi) ? next : 0.5 * (lo + hi);
            }
            Span(q, r0, k, a, out c, out s);
            double f = 1.0 - q * q / r0 * c, g = dt - q * q * q / root * s;
            double nx = f * x + g * vx, ny = f * y + g * vy, r = Math.Sqrt(nx * nx + ny * ny);
            double df = root / (r * r0) * (a * q * q * q * s - q), dg = 1.0 - q * q / r * c;
            double nvx = df * x + dg * vx, nvy = df * y + dg * vy;
            x = nx; y = ny; vx = nvx; vy = nvy;
        }

        private static double Span(double q, double r0, double k, double a, out double c, out double s)
        {
            double z = a * q * q;
            if (z > 1e-3) { double u = Math.Sqrt(z); c = (1.0 - Math.Cos(u)) / z; s = (u - Math.Sin(u)) / (u * z); }
            else if (z < -1e-3) { double u = Math.Sqrt(-z); c = (Math.Cosh(u) - 1.0) / -z; s = (Math.Sinh(u) - u) / (u * -z); }
            else { c = 0.5 - z / 24.0 + z * z / 720.0; s = 1.0 / 6.0 - z / 120.0 + z * z / 5040.0; }
            return k * q * q * c + (1.0 - a * r0) * q * q * q * s + r0 * q;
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

        /// <summary>About how long until the whole plan is over.</summary>
        internal double Left
        {
            get
            {
                double t = Remaining;
                for (int i = Math.Max(0, At + 1); i < Steps.Count; i++) t += Plan.Length(new[] { Steps[i] });
                return t;
            }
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
            Flyer f = new Flyer(run, c, torch, field, 0.01, 0.0);
            while (f.Struck < 0.0 && f.T < seconds - 1e-6) f.Step(seconds);
            c = f.C;
            return f.Struck;
        }

        /// <summary>A forecast that can be flown a little at a time.</summary>
        internal sealed class Flyer
        {
            internal readonly Runner Run;
            internal Craft C;
            internal double T, Struck = -1.0;       // seconds flown; when it met something, or -1
            private readonly Func<double, double> torch;
            private readonly Field field;
            private readonly double share;          // radians of an orbit to coast in one go
            private readonly double hold;           // seconds a pull may be used again for: fine steps need not each ask for it
            private double ax, ay, om, thrust, want, asked;

            internal Flyer(Runner run, Craft c, Func<double, double> torch, Field field, double share, double hold)
            {
                Run = run; C = c; this.torch = torch; this.field = field; this.share = share; this.hold = hold;
                thrust = want = c.TorchNow;
                if (field(0.0, c.X, c.Y, out ax, out ay, out om)) Struck = 0.0;
            }

            /// <summary>One stretch, not past the time given.</summary>
            internal void Step(double until)
            {
                double dt = Math.Min(until - T, Run.Stretch(Coast(om, share)));
                if (thrust != want) dt = Math.Min(dt, 0.27);
                Order o = Run.Tick(dt, C.Theta, C.W);
                if (o.SetSpin) C.W = o.Spin;
                if (!double.IsNaN(o.Lever)) want = o.Lever > 0.0 ? torch(o.Lever) : 0.0;
                double most = TorchRise * dt;
                double mean = thrust;
                thrust += Math.Max(-most, Math.Min(most, want - thrust));
                mean = 0.5 * (mean + thrust);
                double turn = C.W * dt + 1.5 * o.R * dt * dt;
                double cos = Math.Cos(C.Theta), sin = Math.Sin(C.Theta);
                double fx = o.X * C.Rcs, fy = o.Y * C.Rcs + mean;
                double tx = fx * cos - fy * sin, ty = fx * sin + fy * cos;
                C.X += C.VX * dt + 0.5 * (ax + tx) * dt * dt;
                C.Y += C.VY * dt + 0.5 * (ay + ty) * dt * dt;
                double bx = ax, by = ay;
                T += dt;
                bool hit = false;
                if (T - asked >= hold || T >= until - 1e-6) { hit = field(T, C.X, C.Y, out bx, out by, out om); asked = T; }
                C.VX += (0.5 * (ax + bx) + tx) * dt;
                C.VY += (0.5 * (ay + by) + ty) * dt;
                ax = bx; ay = by;
                C.Theta += turn;
                C.W += 2.0 * o.R * dt;
                if (hit) Struck = T;
            }
        }
    }

    /// <summary>
    /// Where a ship will be, from now on: points along the way, closer together early on, at every step's end and as it turns.
    /// Worked out a slice at a time, so that a long plan does not hold up the screen.
    /// </summary>
    internal sealed class Track
    {
        internal struct Point { internal double T, X, Y, VX, VY, Theta; }

        internal readonly List<Point> Points = new List<Point>();
        internal readonly double[] Ends;            // when each step ends; NaN if not flown yet, or over before this began
        private readonly Forecast.Flyer flyer;

        internal Track(Forecast.Flyer f)
        {
            flyer = f;
            Ends = new double[f.Run.Steps.Count];
            for (int i = 0; i < Ends.Length; i++) Ends[i] = double.NaN;
            Mark();
        }

        internal double Reach { get { return flyer.T; } }
        internal bool Struck { get { return flyer.Struck >= 0.0; } }
        internal bool Finished { get { return flyer.Run.Done || Struck; } }

        /// <summary>One stretch further, not past the time given.</summary>
        internal void Step(double until)
        {
            if (Struck || flyer.T >= until - 1e-6) return;
            int at = flyer.Run.At;
            flyer.Step(until);
            Point last = Points[Points.Count - 1];
            bool ended = flyer.Run.At != at;
            for (int i = Math.Max(0, at); i < flyer.Run.At && i < Ends.Length; i++) Ends[i] = flyer.T;
            if (ended || Struck || Math.Abs(flyer.C.Theta - last.Theta) > 0.2 || flyer.T - last.T >= Math.Max(1.0, 0.01 * flyer.T)) Mark();
        }

        /// <summary>As far as it is known.</summary>
        internal Point Last { get { return Here; } }

        private Point Here { get { return new Point { T = flyer.T, X = flyer.C.X, Y = flyer.C.Y, VX = flyer.C.VX, VY = flyer.C.VY, Theta = flyer.C.Theta }; } }
        private void Mark() { Points.Add(Here); }

        /// <summary>The place in Points of the last one at or before t.</summary>
        internal int Before(double t)
        {
            int lo = 0, hi = Points.Count - 1;
            while (lo < hi) { int mid = (lo + hi + 1) / 2; if (Points[mid].T <= t) lo = mid; else hi = mid - 1; }
            return lo;
        }

        /// <summary>Where the ship is at t; past the end of what is known, false.</summary>
        internal bool At(double t, out Point p)
        {
            int i = Before(t);
            p = Points[i];
            if (t <= p.T) return true;
            Point q = i + 1 < Points.Count ? Points[i + 1] : Here;
            if (t > q.T + 1e-6 || q.T <= p.T) return false;
            // The curve that leaves one point and meets the next at the speeds the ship has there.
            double d = q.T - p.T, k = (t - p.T) / d, h = k * k * (3.0 - 2.0 * k), m0 = k * (1.0 - k) * (1.0 - k) * d, m1 = -k * k * (1.0 - k) * d;
            p = new Point
            {
                T = t, Theta = p.Theta + k * (q.Theta - p.Theta), VX = p.VX + k * (q.VX - p.VX), VY = p.VY + k * (q.VY - p.VY),
                X = p.X + h * (q.X - p.X) + m0 * p.VX + m1 * q.VX, Y = p.Y + h * (q.Y - p.Y) + m0 * p.VY + m1 * q.VY
            };
            return true;
        }
    }

    internal static class Clip
    {
        /// <summary>Cuts a line to a box from 0, 0 to w, h with an edge around it. False if none of it is inside.</summary>
        internal static bool Line(ref double x0, ref double y0, ref double x1, ref double y1, double w, double h, double edge)
        {
            double a = 0.0, b = 1.0, dx = x1 - x0, dy = y1 - y0;
            if (!Cut(-dx, x0 + edge, ref a, ref b) || !Cut(dx, w + edge - x0, ref a, ref b) || !Cut(-dy, y0 + edge, ref a, ref b) || !Cut(dy, h + edge - y0, ref a, ref b)) return false;
            x1 = x0 + b * dx; y1 = y0 + b * dy;
            x0 += a * dx; y0 += a * dy;
            return true;
        }

        /// <summary>For a point off a map from 0, 0 to w, h: where the way to it from the middle meets the edge, so far inside it, and which way that is. False if it is on the map.</summary>
        internal static bool Edge(double x, double y, double w, double h, double inside, out double px, out double py, out double dx, out double dy)
        {
            px = x; py = y; dx = x - 0.5 * w; dy = y - 0.5 * h;
            if (x >= 0.0 && y >= 0.0 && x <= w && y <= h) return false;
            double k = Math.Min((0.5 * w - inside) / Math.Max(1e-9, Math.Abs(dx)), (0.5 * h - inside) / Math.Max(1e-9, Math.Abs(dy))), n = Math.Sqrt(dx * dx + dy * dy);
            px = 0.5 * w + k * dx; py = 0.5 * h + k * dy;
            dx /= n; dy /= n;
            return true;
        }

        private static bool Cut(double p, double q, ref double a, ref double b)
        {
            if (p == 0.0) return q >= 0.0;
            double r = q / p;
            if (p < 0.0) { if (r > b) return false; if (r > a) a = r; }
            else { if (r < a) return false; if (r < b) b = r; }
            return true;
        }
    }

    /// <summary>Where everything on the panel goes: shares of its width and height, from the bottom left.</summary>
    internal static class Layout
    {
        internal struct Box { internal readonly float X0, Y0, X1, Y1; internal Box(float a, float b, float c, float d) { X0 = a; Y0 = b; X1 = c; Y1 = d; } }

        internal const int Rows = 5;
        internal static readonly Box Title = new Box(0.2f, 0.92f, 0.8f, 0.98f), Screen = new Box(0.135f, 0.205f, 0.865f, 0.91f);
        // The keys under the screen start at its left edge and RUN ends at its right one, clear of the plate's corner screws.
        internal static readonly Box Hazard = new Box(0.74f, 0.028f, 0.865f, 0.182f), RunKey = new Box(0.7555f, 0.041f, 0.8495f, 0.169f);
        internal static readonly string[] Presses = { "--", "-", "+", "++" };

        // On a lit key: its word, and the glow behind it when it is on, white times this.
        internal const string Run = "RUN";
        internal static readonly Box Word = new Box(0.2f, 0.2f, 0.8f, 0.8f), Glow = new Box(0.13f, 0.12f, 0.87f, 0.88f);
        internal const float GlowTint = 0.55f;

        /// <summary>The key beside a line of the screen; side 0 is the left.</summary>
        internal static Box Key(int side, int row)
        {
            float mid = 0.773f - row * 0.112f, x = side == 0 ? 0.02f : 0.875f;
            return new Box(x, mid - 0.05f, x + 0.105f, mid + 0.05f);
        }

        internal static Box Press(int i) { return new Box(0.135f + i * 0.14f, 0.04f, 0.26f + i * 0.14f, 0.17f); }

        // On the screen, in shares of the screen.
        internal static readonly Box Head = new Box(0.03f, 0.905f, 0.97f, 0.985f), Foot = new Box(0.03f, 0.015f, 0.97f, 0.09f);

        private static float Mid(int row) { return (0.773f - row * 0.112f - Screen.Y0) / (Screen.Y1 - Screen.Y0); }

        /// <summary>Words with no label over them: level with their key.</summary>
        internal static Box Alone(int side, int row)
        {
            float mid = Mid(row), x = side == 0 ? 0.025f : 0.51f;
            return new Box(x, mid - 0.0425f, x + 0.465f, mid + 0.0425f);
        }

        internal static Box Cell(int side, int row, bool label)
        {
            float mid = Mid(row), x = side == 0 ? 0.025f : 0.51f;
            return label ? new Box(x, mid + 0.01f, x + 0.465f, mid + 0.07f) : new Box(x, mid - 0.075f, x + 0.465f, mid + 0.01f);
        }
    }
}
