// Cruise's own sums: what to hold, the thrust that holds it, when a figure is not being held, what a press of a key does, and
// where things go on the panel. No game code and no Unity. Metres, seconds and radians throughout, seen from the middle of the
// body flown round.
//
// The thrust is worked out from what the ship will feel over the coming step, all of which the game tells beforehand: the
// body's pull, the air's lift and drag, and the curve of the path. What is left to put right is small.
using System;
using System.Globalization;

namespace FlightPlan
{
    /// <summary>What Cruise is holding. Speed is along the horizon and against the body, plus for anticlockwise on the map.</summary>
    internal struct CruiseSet
    {
        internal string Body;
        internal double Radius;         // m from the body's middle to the ship's
        internal double Speed;          // m/s, never below 0
        internal int Way;               // 1 or -1: which way round
        internal double Angle;          // the nose from straight up: 0 up, a quarter turn along the horizon

        internal string Write()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            return string.Join("|", new[] { Radius.ToString("R", c), Speed.ToString("R", c), Way.ToString(c), Angle.ToString("R", c), Body });
        }

        internal static bool Read(string s, out CruiseSet set)
        {
            set = new CruiseSet();
            string[] p = (s ?? "").Split(new[] { '|' }, 5);
            CultureInfo c = CultureInfo.InvariantCulture;
            if (p.Length != 5 || p[4].Length == 0
                || !double.TryParse(p[0], NumberStyles.Float, c, out set.Radius) || !double.TryParse(p[1], NumberStyles.Float, c, out set.Speed)
                || !int.TryParse(p[2], NumberStyles.Integer, c, out set.Way) || !double.TryParse(p[3], NumberStyles.Float, c, out set.Angle)) return false;
            set.Body = p[4];
            return set.Radius > 0.0 && set.Speed >= 0.0 && (set.Way == 1 || set.Way == -1) && !double.IsNaN(set.Radius + set.Speed + set.Angle) && !double.IsInfinity(set.Radius + set.Speed + set.Angle);
        }
    }

    /// <summary>The ship at the start of a step, and what will act on it through the step besides its thrust.</summary>
    internal struct CruiseSight
    {
        internal double X, Y, VX, VY;   // from the body, and against it
        internal double Rot, Spin;      // Rot 0 is the nose along +Y, plus is anticlockwise
        internal double PullX, PullY;   // gravity, lift, drag and the torch, m/s2
        internal double AirX, AirY;     // the part of that the crew feel: all but gravity
        internal double FeltX, FeltY;   // what they felt through the last step, thrust and all
        internal double HadX, HadY;     // the thrust in that
        internal double Borne;          // the most they have had to feel ever since it was engaged
        internal bool Levelling;        // still coming out of the climb or dive it was engaged in
        internal double Full;           // what a full order on one axis gives, m/s2
        internal double Twist;          // the turn its running rotors put on it, in the units of a turn order
        internal double Floor;          // the lowest Radius it may be sent to
        internal double Dt;
    }

    /// <summary>One order for Ship.Maneuver, and whether it is all that was wanted.</summary>
    internal struct CruiseOrder
    {
        internal double X, Y, R;        // sideways (right is plus), forward, turn (anticlockwise is plus)
        internal bool HighShort, SpeedShort, Levelling;
    }

    internal static class CruiseLaw
    {
        internal const double Climb = 50.0;                     // m/s: the fastest it changes height
        internal const double Gravity = 9.81;                   // m/s2 in a g, the game's figure
        internal const double Gentle = 2.0, Firm = 2.4;         // m/s2: gathering way, and coming to a stop at a height that was tuned: under a quarter g more or less than level flight
        // The game knocks down whoever is on their feet when what they feel changes by more than 1 g from one step to the next, and shakes the view at 0.2.
        internal const double Ease = 2.0 * Gravity, EaseStep = 0.19 * Gravity;      // the most it may change in a second, and in one step however long
        // Levelling off after ENGAGE: a g more than level flight in a dive, and thrust enough for a tenth of a g at the end of a climb. The game warns of passing out
        // from 4 g, and from 2.5 for somebody feeble, fragile and unfit at once; injury starts at more than twice that.
        internal const double Pull = Gravity, Light = 0.1 * Gravity, Bear = 2.4 * Gravity;
        internal const double EaseAir = 0.5 * Gravity;          // the most in a step when it is hard air letting up
        private const double Spare = 1.0, Share = 0.1;          // the thrust kept in hand for the height before any goes to gathering speed: m/s2, or this much of it all if that is more
        internal const double Brake = 1.0;                      // m/s2: how it comes up to the height it wants
        internal const double Hover = 1.0;                      // m/s: slower than this at ENGAGE is a hover
        private const double Quick = 0.5, PerStep = 0.35;       // how fast a speed is put right: half of it a second, and never more than this much of it in a step

        internal static CruiseOrder Step(CruiseSet set, CruiseSight s)
        {
            CruiseOrder o = new CruiseOrder();
            double r = Math.Sqrt(s.X * s.X + s.Y * s.Y);
            if (!(r > 0.0) || !(s.Dt > 0.0)) return o;
            double ux = s.X / r, uy = s.Y / r, tx = -uy, ty = ux;       // up, and anticlockwise along the horizon
            double rise = s.VX * ux + s.VY * uy, along = s.VX * tx + s.VY * ty;
            // How each speed would change with no thrust at all.
            double fall = s.PullX * ux + s.PullY * uy + along * along / r, slow = s.PullX * tx + s.PullY * ty - rise * along / r;
            double cos = Math.Cos(s.Rot), sin = Math.Sin(s.Rot);
            double us = ux * cos + uy * sin, uf = -ux * sin + uy * cos, ts = tx * cos + ty * sin, tf = -tx * sin + ty * cos;
            double full = Math.Max(s.Full, 1e-6), kv = Math.Min(Quick, PerStep / s.Dt), kp = kv / 4.0;
            double push = Clamp(kv * (set.Way * set.Speed - along), Gentle) - slow, q = push / full;
            // Height comes first and may cost her the airspeed, down to a stop: but never drive her faster than is set, nor
            // backwards. A ship lying nearly level could otherwise reach a little more lift by running away along the horizon.
            double keep = -set.Way * slow, going = set.Way * along;     // the thrust that would leave her airspeed as it is, and that airspeed
            double back = Math.Min(kv * going, Gentle);
            double up = Reach(1.0, us, uf, ts, tf, set.Way, keep - back, Math.Max(set.Way * push, keep), full);
            double down = Reach(-1.0, us, uf, ts, tf, set.Way, keep - back, Math.Max(set.Way * push, keep), full);
            // The upward thrust to spare for a minute or more, so not what she has only while there is airspeed to trade for it.
            double spare = full * Reach(1.0, us, uf, ts, tf, set.Way, keep - going / 60.0, keep + Math.Max(0.0, set.Speed - going) / 60.0, full) + fall;

            double off = set.Radius - r, far = Math.Abs(off), way = off < 0.0 ? -1.0 : 1.0;
            double brake = Math.Max(0.05, Math.Min(Brake, 0.5 * (full * (off < 0.0 ? up : down) - way * fall)));
            double v = Climb, bend = 0.0;       // the speed for this far off, and how it changes with the distance
            if (kp * far < v) { v = kp * far; bend = kp; }
            if (2.0 * brake * far < v * v) { v = Math.Sqrt(2.0 * brake * far); bend = brake / v; }
            if (off > 0.0 && v > 20.0 * spare) { v = Math.Max(0.0, 20.0 * spare); bend = 0.0; }        // no faster up than the thrust to spare can stop: near its ceiling a ship would bob
            double hi = rise < 0.0 ? Firm : Gentle, lo = rise > 0.0 ? -Firm : -Gentle;
            double weight = fall - s.AirX * ux - s.AirY * uy, free = 0.0;       // minus what they feel in level flight
            o.Levelling = s.Levelling && (rise < Math.Min(-1.0, way * v) || rise > Math.Max(1.0, way * v));      // until she does what it wants of her
            if (o.Levelling && rise < 0.0) hi = Math.Max(hi, Math.Min(Pull, Bear + weight));
            else if (o.Levelling) lo = Math.Min(lo, Math.Max(-Pull, weight + Light));
            // Harder only if she would hit the ground.
            if (rise < 0.0) hi = Math.Max(hi, 0.6 * rise * rise / Math.Max(1.0, r - s.Floor));
            // Engaged in a dive or a climb faster than any of its own, hard air may go on slowing her as hard as they feel already, but no harder.
            double want = kv * (way * v - rise) - bend * rise;
            if (rise < -Climb - 1.0) free = Math.Min(fall, s.Borne + weight);
            else if (rise > Climb + 1.0) free = Math.Max(fall, weight - s.Borne);
            double lift = Within(want, lo, hi, free) - fall;

            // Height first: all of the upward part, then as much of the rest as leaves neither axis past full.
            double p = Math.Max(-down, Math.Min(up, lift / full)), least = double.NegativeInfinity, most = double.PositiveInfinity;
            Room(p * us, ts, ref least, ref most);
            Room(p * uf, tf, ref least, ref most);
            if (least > most) least = most = 0.5 * (least + most);
            // A little of it is kept in hand for the height: with none, a ship at the end of her thrust wanders up and down.
            double more = Math.Max(-down, Math.Min(up, p + Math.Sign(p) * Math.Max(Spare / full, Share))), few = least, many = most;
            Room(more * us, ts, ref few, ref many);
            Room(more * uf, tf, ref few, ref many);
            q = few > many ? 0.5 * (few + many) : Math.Max(few, Math.Min(many, q));
            q = Math.Max(least, Math.Min(most, q));
            o.X = Clamp(p * us + q * ts, 1.0);
            o.Y = Clamp(p * uf + q * tf, 1.0);
            o.HighShort = Math.Abs(lift - full * p) > 0.01 || (off > 50.0 && spare < 0.25);
            o.SpeedShort = Math.Abs(push - q * full) > 0.05 && Math.Abs(set.Speed - set.Way * along) > Math.Max(1.0, 0.01 * set.Speed);

            Slowly(ref o, s, full, cos, sin);

            // The horizon turns under the ship. An order of r adds r x step to the spin, and the ship's step the same again.
            double lean = Math.IEEERemainder(set.Angle - (s.Rot - Math.Atan2(uy, ux) + Math.PI / 2), 2 * Math.PI);
            double spin = along / r + Clamp(lean * Math.Min(Quick, 0.25 / s.Dt), 0.2);
            o.R = Clamp((spin - s.Spin) / (2.0 * s.Dt), 1.0) - s.Twist;
            return o;
        }

        /// <summary>Letting go: the thrust dies away as gently as it changes in flight. The order for the coming step; nothing left of it when X and Y are 0.</summary>
        internal static CruiseOrder Fade(CruiseSight s)
        {
            CruiseOrder o = new CruiseOrder();
            Slowly(ref o, s, Math.Max(s.Full, 1e-6), Math.Cos(s.Rot), Math.Sin(s.Rot));
            o.R = -s.Twist;
            return o;
        }

        /// <summary>
        /// Goes from what the crew felt last towards the order no faster than they can keep their feet. It is what they feel that
        /// is eased, so a change in the air is met at once. Hard air letting up by itself is let to, but not all in one step
        /// if the thrust can help it without pushing a way that is neither wanted nor on already.
        /// </summary>
        private static void Slowly(ref CruiseOrder o, CruiseSight s, double full, double cos, double sin)
        {
            double most = Math.Min(Ease * s.Dt, EaseStep) / full;
            // The thrust that is wanted, in the map's axes, and how much further from it the last thrust is than the last feeling.
            double wx = (o.X * cos - o.Y * sin) * full, wy = (o.X * sin + o.Y * cos) * full, x = s.FeltX - s.AirX, y = s.FeltY - s.AirY;
            double had = Math.Sqrt((s.HadX - wx) * (s.HadX - wx) + (s.HadY - wy) * (s.HadY - wy)), felt = Math.Sqrt((x - wx) * (x - wx) + (y - wy) * (y - wy));
            bool easing = felt - had > most * full;
            if (easing) most = Math.Min(felt - had, EaseAir) / full;
            x /= full;
            y /= full;
            double side = Clamp(x * cos + y * sin, 1.0), ahead = Clamp(-x * sin + y * cos, 1.0);        // the thrust that would leave it as it was, or the nearest there is
            double dx = o.X - side, dy = o.Y - ahead, far = Math.Sqrt(dx * dx + dy * dy);
            if (!(far > most)) return;
            double wantX = o.X, wantY = o.Y;
            o.X = side + dx * most / far;
            o.Y = ahead + dy * most / far;
            if (!easing) return;
            o.X = Between(o.X, wantX, (s.HadX * cos + s.HadY * sin) / full);
            o.Y = Between(o.Y, wantY, (-s.HadX * sin + s.HadY * cos) / full);
        }

        /// <summary>The nose's angle from straight up, for a ship at x, y from the body.</summary>
        internal static double Lean(double x, double y, double rot) { return Math.IEEERemainder(rot - Math.Atan2(y, x) + Math.PI / 2, 2 * Math.PI); }

        /// <summary>Keeps a change of speed within bounds, but lets the air or gravity do more if that is the way it is to go: pushing against them would only waste thrust.</summary>
        private static double Within(double want, double lo, double hi, double free)
        {
            if (want > hi) return Math.Max(hi, Math.Min(want, free));
            if (want < lo) return Math.Min(lo, Math.Max(want, free));
            return want;
        }

        /// <summary>No further out than one of these, or than nothing.</summary>
        private static double Between(double v, double a, double b) { return Clamp(Math.Max(Math.Min(0.0, Math.Min(a, b)), Math.Min(Math.Max(0.0, Math.Max(a, b)), v)), 1.0); }

        private static double Clamp(double v, double most) { return Math.Max(-most, Math.Min(most, v)); }

        /// <summary>The most thrust to be had up (way 1) or down (-1), as a share of one axis at full, with what goes along the horizon, her way, between least and more m/s2.</summary>
        private static double Reach(double way, double us, double uf, double ts, double tf, int her, double least, double more, double full)
        {
            double most = Math.Abs(us) + Math.Abs(uf), a = double.NegativeInfinity, b = double.PositiveInfinity;
            Room(way * most * us, ts, ref a, ref b);
            Room(way * most * uf, tf, ref a, ref b);
            double q = 0.5 * (a + b) * full * her;
            if (q >= least && q <= more) return most;
            q = Clamp(her * (q > more ? more : least) / full, 1.0 / Math.Max(Math.Abs(ts), Math.Abs(tf)));
            a = double.NegativeInfinity;
            b = double.PositiveInfinity;
            Room(q * ts, way * us, ref a, ref b);
            Room(q * tf, way * uf, ref a, ref b);
            return Math.Max(0.0, Math.Min(most, b));
        }

        /// <summary>How much of t can be added to have on this axis without going past full.</summary>
        private static void Room(double have, double t, ref double least, ref double most)
        {
            if (Math.Abs(t) < 1e-9) return;
            double a = (-1.0 - have) / t, b = (1.0 - have) / t;
            least = Math.Max(least, Math.Min(a, b));
            most = Math.Min(most, Math.Max(a, b));
        }
    }

    /// <summary>A figure turns amber when it has not been held for a second, and back when it has been for a second.</summary>
    internal struct Amber
    {
        internal bool On;
        private double since;

        internal void Tell(bool isShort, double dt)
        {
            if (isShort == On) { since = 0.0; return; }
            since += dt;
            if (since >= 1.0) { On = isShort; since = 0.0; }
        }
    }

    internal static class CruiseKeys
    {
        internal const double LowestKm = 0.1, HighestKm = 1e6, Fastest = 1e5;

        /// <summary>The next altitude, km: a tenth of a km, or with a coarse key the next whole one. fast: a key held down.</summary>
        internal static double Altitude(double km, bool coarse, int way, bool fast) { return Math.Max(LowestKm, Math.Min(HighestKm, Next(km, coarse || fast ? 1.0 : 0.1, way))); }

        /// <summary>The next airspeed, m/s: one, or with a coarse key to the next ten.</summary>
        internal static double Speed(double v, bool coarse, int way, bool fast) { return Math.Max(0.0, Math.Min(Fastest, Next(v, coarse || fast ? 10.0 : 1.0, way))); }

        private static double Next(double v, double step, int way)
        {
            double n = v / step;
            return Math.Round((way > 0 ? Math.Floor(n + 1e-6) + 1.0 : Math.Ceiling(n - 1e-6) - 1.0) * step, 3);
        }
    }

    /// <summary>Where everything on the Cruise panel goes: shares of its width and height, from the bottom left.</summary>
    internal static class CruiseLayout
    {
        internal static readonly string[] Labels = { "Altitude", "Airspeed" }, Presses = { "--", "-", "+", "++" }, Bars = { "Fwd / Back", "Side" };
        internal const string Name = "Cruise", Engages = "ENGAGE", Short = "Short of thrust";       // printed, like the labels: no words but the figures in the windows ever change
        internal static readonly Layout.Box Title = new Layout.Box(0f, 0.85f, 1f, 0.98f), Set = new Layout.Box(0.2f, 0.735f, 0.4125f, 0.825f), Now = new Layout.Box(0.42f, 0.735f, 0.6325f, 0.825f);
        internal static readonly Layout.Box Hazard = new Layout.Box(0.715f, 0.055f, 0.94f, 0.365f), Engage = new Layout.Box(0.731f, 0.09f, 0.924f, 0.33f);
        internal static readonly Layout.Box Lamp = new Layout.Box(0.057f, 0.06f, 0.123f, 0.18f), LampLabel = new Layout.Box(0.135f, 0.06f, 0.41f, 0.18f);
        internal static readonly Layout.Box Face = new Layout.Box(0.13f, 0.12f, 0.87f, 0.88f), Legend = new Layout.Box(0.2f, 0.2f, 0.8f, 0.8f);       // on the engage key: what lights up, and the word printed on it

        internal const float Lettering = 11.5f;     // the figures: small enough that any of up to 999.99 km or 999.9 m/s has room round it, so all four are of one size

        private static float Bottom(int row) { return 0.575f - row * 0.18f; }

        internal static Layout.Box Label(int row) { return new Layout.Box(0.055f, Bottom(row), 0.195f, Bottom(row) + 0.15f); }

        /// <summary>A figure's window: 0 what is set, 1 what is so.</summary>
        internal static Layout.Box Well(int row, int which) { float x = which == 0 ? 0.2f : 0.42f; return new Layout.Box(x, Bottom(row), x + 0.2125f, Bottom(row) + 0.15f); }

        internal static Layout.Box Press(int row, int i) { float x = 0.642f + i * 0.0785f; return new Layout.Box(x, Bottom(row) - 0.005f, x + 0.077f, Bottom(row) + 0.155f); }

        internal static Layout.Box BarLabel(int i) { float x = i == 0 ? 0.055f : 0.425f; return new Layout.Box(x, 0.215f, x + (i == 0 ? 0.14f : 0.065f), 0.335f); }
        internal static Layout.Box Bar(int i) { return i == 0 ? new Layout.Box(0.2f, 0.225f, 0.41f, 0.325f) : new Layout.Box(0.49f, 0.225f, 0.7f, 0.325f); }

        /// <summary>The lit part of a thrust bar for an order from -1 to 1, out from the middle: shares of the bar. A light ship on strong rotors holds herself up on a few hundredths, so a little shows as a sliver, not as nothing.</summary>
        internal static void Lit(double order, out float from, out float to)
        {
            double size = Math.Min(1.0, Math.Abs(order));
            float end = 0.5f + (size < 0.002 ? 0f : 0.47f * (float)(Math.Sign(order) * Math.Max(0.05, size)));
            from = Math.Min(0.5f, end);
            to = Math.Max(0.5f, end);
        }
    }
}
