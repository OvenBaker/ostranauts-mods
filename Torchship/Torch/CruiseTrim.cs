// Cruise's trim: which way the nose should point for level flight to take the least work, and how it gets there. No game code
// and no Unity. Angles are radians from straight up, plus anticlockwise, as CruiseSet.Angle is; pushes are m/s2.
//
// Work is what the game bills gas by (Ship.Maneuver): the forward and the sideways order added together. A tilted hull asks
// something of both. What the air does at an angle is asked of whoever works it out in the game, never reckoned here.
using System;

namespace Torchship.NavMods
{
    /// <summary>What the air would do to her at this angle and these speeds: up, and along the horizon anticlockwise. False if there is no saying.</summary>
    internal delegate bool AirAt(double lean, double along, double rise, out double up, out double on);

    internal struct TrimSight
    {
        internal AirAt Air;
        internal double Weight;         // what holds her down in level flight: gravity less the curve of the path
        internal double Full;           // what a full order on one axis gives
        internal double Along, Rise;    // m/s, as she goes now
        internal double Climb;          // m/s: how fast she is wanted to rise just now
        internal double Set;            // m/s: the airspeed set, never below 0
        internal int Way;               // 1 or -1: which way round
        internal bool Levelling;        // still coming out of a climb or a dive
        internal double Burn;           // kg of gas a full order on one axis takes in a second
        internal Func<double> Aboard;   // kg of it there is
        internal double Dt;
    }

    internal sealed class CruiseTrim
    {
        private const double Degree = Math.PI / 180.0;
        internal const double Fastest = 6.0 * Degree, Gather = 1.0 * Degree;    // a second, and a second a second: the flight plan's own rate of turn, come up to in six seconds
        internal const double Worth = 0.02 * CruiseLaw.Gravity;                 // the least gain it stirs for
        internal const double Matters = 0.05 * CruiseLaw.Gravity;               // the air's push side on, below which her angle is her own affair
        internal const double Shove = CruiseLaw.Gravity;                        // the most the air may slow her, over what the thrust can meet, on the way round
        internal const double PayBack = 600.0;                                  // s in which a turn has to earn its gas
        internal const double Spend = 0.1;                                      // or the share of the gas aboard it may cost, only to face the way she goes
        internal const double InHand = 0.9;                                     // the part of the thrust an angle may count on
        private const double Forward = 0.03 * CruiseLaw.Gravity;                // how much she would rather face the way she goes than lie side on, all else being equal: a hull with no walls is pushed alike at any angle
        private const double Upward = 0.01 * CruiseLaw.Gravity;                 // and nose up than nose down
        private const int Round = 144;                                          // angles looked at, all the way round
        private const double Part = 2.0 * Math.PI / Round;

        /// <summary>Level flight at one angle: what cannot be held up, what cannot be kept of the speed, and the work of the rest, in orders.</summary>
        internal struct Lie
        {
            internal double Short, Slow, Work;
            internal double Cost(double full) { return 1000.0 * Short + 10.0 * Slow + full * Work; }
        }

        internal double Goal = double.NaN;      // where the nose is going, not brought back into one turn; NaN when it is where it should be
        internal double Rate;                   // how fast it is turning, against the horizon
        private double due;
        private readonly Lie[] steady = new Lie[Round], going = new Lie[Round];

        /// <summary>What level flight takes with her nose at this angle, at these speeds.</summary>
        internal static bool At(TrimSight s, double lean, double along, double rise, out Lie lie)
        {
            lie = new Lie();
            double up, on;
            if (!s.Air(lean, along, rise, out up, out on)) return false;
            double full = Math.Max(s.Full, 1e-6), sin = Math.Sin(lean), cos = Math.Cos(lean), lift = s.Weight - up, push = -on;
            // Of more lift than she wants she is rid by gaining no more speed, and the law sees to that: no angle need keep thrust in hand for it.
            double most = lift < 0.0 ? full : InHand * full;
            double x = lift * sin - push * cos, y = lift * cos + push * sin;
            if (Math.Max(Math.Abs(x), Math.Abs(y)) > most)
            {
                // The height first, then as much of the speed as is left.
                double reach = most * (Math.Abs(sin) + Math.Abs(cos)), held = Math.Max(-reach, Math.Min(reach, lift));
                lie.Short = Math.Abs(lift - held);
                double a = double.NegativeInfinity, b = double.PositiveInfinity;
                Room(held * sin, -cos, 1.02 * most, ref a, ref b);
                Room(held * cos, sin, 1.02 * most, ref a, ref b);
                double got = a > b ? 0.5 * (a + b) : Math.Max(a, Math.Min(b, push));
                lie.Slow = Math.Abs(push - got);
                x = held * sin - got * cos;
                y = held * cos + got * sin;
            }
            lie.Work = (Math.Abs(x) + Math.Abs(y)) / full;
            return !double.IsNaN(lie.Short + lie.Slow + lie.Work);
        }

        private static void Room(double have, double t, double most, ref double least, ref double more)
        {
            if (Math.Abs(t) < 1e-9) return;
            double a = (-most - have) / t, b = (most - have) / t;
            least = Math.Max(least, Math.Min(a, b));
            more = Math.Min(more, Math.Max(a, b));
        }

        /// <summary>The nose is not where it was sent: begin again from where it is.</summary>
        internal void Lost() { Goal = double.NaN; Rate = 0.0; due = Math.Max(due, 1.0); }

        /// <summary>It has been let go in the middle of a turn: what is left of the turn, stopped within a second.</summary>
        internal double Stop(double dt)
        {
            Goal = double.NaN;
            Rate -= Math.Max(-Fastest * dt, Math.Min(Fastest * dt, Rate));
            return Rate;
        }

        /// <summary>How fast the nose should turn through the coming step, for a nose at this angle now.</summary>
        internal double Turn(TrimSight s, double lean)
        {
            due -= s.Dt;
            if (due <= 0.0)
            {
                due = double.IsNaN(Goal) ? 2.0 : 1.0;
                Goal = Seek(s, lean);
            }
            double left = double.IsNaN(Goal) ? 0.0 : Goal - lean, more = Gather * s.Dt, way = left < 0.0 ? -1.0 : 1.0, far = Math.Abs(left);
            // As fast as still lets it stop there; gathered and lost gently.
            double want = way * Math.Min(Fastest, Math.Sqrt(0.25 * more * more + 2.0 * Gather * far) - 0.5 * more);
            Rate += Math.Max(-more, Math.Min(more, want - Rate));
            if (Math.Abs(Rate) <= 2.0 * more && far <= Math.Abs(Rate) * s.Dt + 1e-6) { Rate = 0.0; Goal = double.NaN; if (s.Dt > 0.0) return left / s.Dt; }
            return Rate;
        }

        /// <summary>Where the nose should go from here, or NaN to leave it.</summary>
        private double Seek(TrimSight s, double lean)
        {
            double rise = Math.Max(Math.Min(0.0, s.Climb), Math.Min(Math.Max(0.0, s.Climb), s.Rise)), along = s.Along;
            int way = s.Way;
            Lie now, real;
            if (!At(s, lean, along, rise, out now) || !At(s, lean, along, s.Rise, out real)) return double.NaN;
            // Thrust for the height first, and the nose left alone, for as long as the thrust will do it.
            if (s.Levelling && real.Short <= 0.0) return double.NaN;
            double path = way * Math.PI / 2.0 - Math.Atan2(rise, Math.Max(way * along, 1e-3)) * way, up, on;       // the way she goes, as an angle of the nose
            if (!s.Air(path + Math.PI / 2.0, along, rise, out up, out on)) return double.NaN;
            bool matters = way * along > 1.0 && up * up + on * on >= Matters * Matters;
            if (!matters && now.Short <= 0.0) return double.NaN;
            // Not to be held up at this speed, but at the one that is set: lie as for that, so that she gathers it.
            if (now.Short > 0.0 && way * along < s.Set - 1.0)
            {
                Lie fast;
                double at = Best(s, path, way * s.Set, 0.0, out fast);
                if (!double.IsNaN(at) && fast.Short <= 0.0) { along = way * s.Set; rise = 0.0; if (!At(s, lean, along, rise, out now)) return double.NaN; }
            }
            bool apart = Math.Abs(s.Rise - rise) > 2.0 || along != s.Along;
            for (int i = 0; i < Round; i++)
            {
                if (!At(s, lean + i * Part, along, rise, out steady[i])) return double.NaN;
                if (!apart) going[i] = steady[i];
                else if (!At(s, lean + i * Part, s.Along, s.Rise, out going[i])) return double.NaN;
            }

            // Both ways round, as far as she can go and keep her height, with nobody thrown. On a long way round she goes on as she began, for as long as it is open.
            Reach reach = new Reach();
            double left = double.IsNaN(Goal) ? 0.0 : Goal - lean;
            bool bound = Math.Abs(left) > 4.0 * Part;
            if (bound) Sweep(s, lean, path, matters, Math.Sign(left), now, real, ref reach);
            if (!reach.Fore)
            {
                bound = false;
                Sweep(s, lean, path, matters, -1, now, real, ref reach);
                Sweep(s, lean, path, matters, 1, now, real, ref reach);
            }
            if (matters && reach.Fore && Math.Cos(lean - path) <= 1e-6)
            {
                // She does not face the way she goes, and could.
                // Its price is the gas over that of the best she can do without.
                double extra = Math.Max(0.0, reach.ForeWork - reach.BestWork) + Math.Sqrt(Gather * Math.Abs(reach.ForeAt - lean));
                if (bound || s.Burn <= 0.0 || (reach.BestLies - reach.ForeLies) * PayBack >= extra * s.Full || extra * s.Burn <= Spend * s.Aboard()) return Fine(s, reach.ForeAt, along, rise);
            }
            Lie then;
            double to = Fine(s, matters && Math.Cos(lean - path) > 1e-6 && reach.Fore ? reach.ForeAt : reach.BestAt, along, rise);
            if (!At(s, to, along, rise, out then)) return double.NaN;
            if (!double.IsNaN(Goal)) return to;
            double held = now.Short - then.Short, saved = now.Slow - then.Slow + s.Full * (now.Work - then.Work);
            if (matters) saved += Forward * (Math.Cos(to - path) - Math.Cos(lean - path));
            return held > Worth || (held > -0.1 * Worth && saved > Worth) ? to : double.NaN;
        }

        /// <summary>The best angles within reach: of those that face the way she goes, and of the rest (of all, where it does not matter), with the work of getting there over that of staying.</summary>
        private struct Reach
        {
            internal bool Any, Fore;
            internal double Best, BestAt, BestLies, BestWork, ForeBest, ForeAt, ForeLies, ForeWork;
        }

        private void Sweep(TrimSight s, double lean, double path, bool matters, int turn, Lie now, Lie real, ref Reach r)
        {
            double work = 0.0;
            for (int i = 0; i <= Round * 3 / 4; i++)
            {
                int k = turn > 0 ? i % Round : (Round - i) % Round;
                Lie there = going[k];
                if (there.Short > real.Short + Worth || there.Slow > Math.Max(Shove, real.Slow)) return;
                work += there.Work * Part / Fastest;
                double angle = lean + turn * i * Part, facing = Math.Cos(angle - path), plain = steady[k].Cost(s.Full), cost = plain + Upward * (1.0 - Math.Cos(angle)) + s.Full * work / PayBack;         // of two ways round to it, the one of less work
                if (matters) cost += Forward * (1.0 - facing);
                if ((!matters || facing <= 1e-6) && (!r.Any || cost < r.Best)) { r.Any = true; r.Best = cost; r.BestAt = angle; r.BestLies = plain; r.BestWork = work - now.Work * i * Part / Fastest; }
                if (facing > 1e-6 && (!r.Fore || cost < r.ForeBest)) { r.Fore = true; r.ForeBest = cost; r.ForeLies = plain; r.ForeAt = angle; r.ForeWork = work - now.Work * i * Part / Fastest; }
            }
        }

        /// <summary>The best angle all round, or facing the way she goes, by looking everywhere.</summary>
        internal static double Best(TrimSight s, double path, double along, double rise, out Lie lie)
        {
            double at = double.NaN, least = double.PositiveInfinity;
            lie = new Lie();
            for (int i = -Round / 4 + 1; i < Round / 4; i++)
            {
                Lie l;
                if (!At(s, path + i * Part, along, rise, out l)) return double.NaN;
                if (l.Cost(s.Full) < least) { least = l.Cost(s.Full); at = path + i * Part; lie = l; }
            }
            return at;
        }

        /// <summary>The best angle hard by this one.</summary>
        private static double Fine(TrimSight s, double at, double along, double rise)
        {
            const double cut = 0.6180339887498949;
            double a = at - Part, b = at + Part, c = b - cut * (b - a), d = a + cut * (b - a), fc = Cost(s, c, along, rise), fd = Cost(s, d, along, rise);
            for (int i = 0; i < 12; i++)
            {
                if (fc < fd) { b = d; d = c; fd = fc; c = b - cut * (b - a); fc = Cost(s, c, along, rise); }
                else { a = c; c = d; fc = fd; d = a + cut * (b - a); fd = Cost(s, d, along, rise); }
            }
            double mid = 0.5 * (a + b);
            return Cost(s, mid, along, rise) <= Cost(s, at, along, rise) ? mid : at;
        }

        private static double Cost(TrimSight s, double lean, double along, double rise)
        {
            Lie l;
            return At(s, lean, along, rise, out l) ? l.Cost(s.Full) : double.PositiveInfinity;
        }
    }
}
