// The Approach module's own sums: the thrust that brings a ship to a stop at a distance from its target, how long that will
// take and how much delta-v, what holding a key does, and what the display reads and where. No game code and no Unity.
// Metres, seconds and radians, in the map's axes.
//
// "Approach View" (ApproachModel.cs) only looks. This flies, so all of it is called Arrive.
using System;
using System.Globalization;

namespace Torchship.NavMods
{
    /// <summary>What the pilot has set.</summary>
    internal struct ArriveSet
    {
        internal double Speed;          // m/s: the most it closes at
        internal double StopKm;         // km between the two hulls when it lets go

        internal static ArriveSet New { get { return new ArriveSet { Speed = 100.0, StopKm = ArriveKeys.NearestKm }; } }

        internal string Write()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            return Speed.ToString("R", c) + "|" + StopKm.ToString("R", c);
        }

        /// <summary>What is written, or what a new module comes set to if it is spoilt.</summary>
        internal static ArriveSet Read(string s)
        {
            string[] p = (s ?? "").Split('|');
            CultureInfo c = CultureInfo.InvariantCulture;
            double v, km;
            if (p.Length != 2 || !double.TryParse(p[0], NumberStyles.Float, c, out v) || !double.TryParse(p[1], NumberStyles.Float, c, out km)) return New;
            if (!(v >= ArriveKeys.Slowest && v <= ArriveKeys.Fastest && km >= ArriveKeys.NearestKm && km <= ArriveKeys.FurthestKm)) return New;
            return new ArriveSet { Speed = v, StopKm = km };
        }
    }

    /// <summary>The ship and its target at the start of a step.</summary>
    internal struct ArriveSight
    {
        internal double Dx, Dy;         // from the ship to the target, middle to middle
        internal double Vx, Vy;         // the ship's motion against the target
        internal double Contact;        // middle to middle when the two touch
        internal double Rot, Spin;      // Rot 0 is the nose along +Y, plus is anticlockwise
        internal double PullX, PullY;   // how that motion changes with no thrust: gravity the target does not feel, air, the target's own thrust. m/s2
        internal double HadX, HadY;     // the thrust in the last step, m/s2
        internal double AirX, AirY;     // the air's push in the step to come, which is part of the pull
        internal double FeltX, FeltY;   // what those aboard felt in the last step: thrust and air
        internal double Full;           // what a full order on one axis gives, m/s2
        internal double Twist;          // the turn its running rotors put on it, in the units of a turn order
        internal bool Pointed;          // the nose has been on the target since it was engaged, or was given up on
        internal ArrivePhase Was;       // the last step's, so that the lamps do not flicker between two
        internal double Dt, Pace;       // this step, and what one usually takes just now (ArriveLaw.Paced), s: frames are uneven, and what it aims for should not be
    }

    internal enum ArrivePhase { None = -1, Turn = 0, Close = 1, Brake = 2, Stop = 3 }

    /// <summary>One order for Ship.Maneuver, and how far along the approach is.</summary>
    internal struct ArriveOrder
    {
        internal double X, Y, R;        // sideways (right is plus), forward, turn (anticlockwise is plus)
        internal ArrivePhase Phase;
        internal bool Pointed, Done;
    }

    internal static class ArriveLaw
    {
        internal const double Turning = 6.0 * Math.PI / 180.0;      // rad/s, as a Flight Plan turns
        internal const double Patience = 60.0;                      // s: a ship that cannot turn in this long goes as she lies
        private const double OnIt = 3.0 * Math.PI / 180.0;          // the nose is on the target
        private const double Kept = 0.75;                           // the share of its thrust it means to brake with. The rest is for what it did not foresee
        // Those aboard: a g of its own at most, over what holds her up, and a little more where she comes in too fast. With a g to hold
        // her up besides it stays under CruiseLaw.Bear, where the feeble begin to pass out.
        private const double Most = CruiseLaw.Pull, Hard = 1.4 * CruiseLaw.Gravity;
        private const double Quick = 1.0, PerStep = 0.5;            // how fast a speed is put right: all of it in a second, and never more than this much in a step
        private const double Settles = 15.0;                        // s: the last few metres, taken gently
        internal const double Near = 1.0, Still = 0.05;             // m and m/s: she has arrived

        internal static double Range(ArriveSight s) { return Math.Max(0.0, Math.Sqrt(s.Dx * s.Dx + s.Dy * s.Dy) - s.Contact); }

        internal static ArriveOrder Step(ArriveSet set, ArriveSight s)
        {
            ArriveOrder o = new ArriveOrder { Phase = ArrivePhase.Close, Pointed = s.Pointed };
            double far = Math.Sqrt(s.Dx * s.Dx + s.Dy * s.Dy);
            if (!(far > 0.0) || !(s.Dt > 0.0)) return o;
            double full = Math.Max(s.Full, 1e-9), cos = Math.Cos(s.Rot), sin = Math.Sin(s.Rot);
            double ux = s.Dx / far, uy = s.Dy / far, closing = s.Vx * ux + s.Vy * uy, cx = s.Vx - closing * ux, cy = s.Vy - closing * uy;
            double left = far - s.Contact - set.StopKm * 1000.0, way = left < 0.0 ? -1.0 : 1.0, on = Math.Abs(left), going = way * closing;

            double err = Lean(s), spin = (s.Dy * s.Vx - s.Dx * s.Vy) / (far * far);         // and how fast the line to it is turning
            if (Math.Abs(err) < OnIt) o.Pointed = true;

            // First what holds her against the pull, then what is left of the thrust goes to putting her motion right.
            double hx = -s.PullX / full, hy = -s.PullY / full, held = Room(0.0, 0.0, hx, hy, cos, sin);
            if (held < 1.0) { hx *= held; hy *= held; }
            double pace = Math.Max(s.Pace, 1e-3), change = Math.Min(CruiseLaw.Ease, CruiseLaw.EaseStep / pace);        // how fast the thrust may change, m/s3
            double brake = Brakes(set, Kept * full * Room(hx, hy, -way * ux, -way * uy, cos, sin), change);
            double kv = Math.Min(Quick, PerStep / pace), kp = kv / 4.0;
            // The speed for this far off, and how it changes with the distance.
            // While she is gathering speed that thrust has to die away before she can hold it or brake, and she gains speed and ground until it has.
            double gain = Math.Max(0.0, way * ((s.HadX + s.PullX) * ux + (s.HadY + s.PullY) * uy)), dies = gain / change;
            double v = Math.Max(0.5 * set.Speed, set.Speed - 0.5 * gain * dies), bend = 0.0;
            bool last = false;
            if (kp * on < v) { v = kp * on; bend = kp; last = true; }
            // The thrust takes time to come up to braking, and she covers ground meanwhile.
            double lag = 0.5 * pace + 0.5 * brake / change;
            double then = Math.Max(0.0, on - Math.Max(0.0, going) * dies - gain * dies * dies / 3.0);
            double least = Math.Max(0.0, Math.Sqrt(brake * lag * brake * lag + 2.0 * brake * then) - brake * lag - 0.5 * gain * dies);
            bool near = least < (s.Was == ArrivePhase.Brake ? 1.2 : 1.0) * v;
            if (least < v) { v = least; bend = brake / (v + brake * lag); last = false; }
            bool slowing = going > 0.0 && ((bend > 0.0 || near) && going > (s.Was >= ArrivePhase.Brake ? 0.7 : 0.97) * v || going > 1.02 * v);
            if (!o.Pointed && going < v) { v = Math.Max(0.0, going); bend = 0.0; }          // no gathering speed until the nose is on it
            double along = kv * (way * v - closing) - bend * closing, across = kv * Math.Sqrt(cx * cx + cy * cy), most = going > 1.05 * v ? Hard : Most;
            along = Clamp(along, most);
            double less = across > Most ? Most / across : 1.0;

            double x = hx, y = hy, ax = along * ux / full, ay = along * uy / full, bx = -less * kv * cx / full, by = -less * kv * cy / full;
            // Slowing comes before the drift across; gathering speed after it.
            bool first = along * closing < 0.0;
            for (int i = 0; i < 2; i++)
            {
                double px = first == (i == 0) ? ax : bx, py = first == (i == 0) ? ay : by, k = Math.Min(1.0, Room(x, y, px, py, cos, sin));
                x += k * px;
                y += k * py;
            }
            Ease(ref x, ref y, s, full);
            o.X = Clamp(x * cos + y * sin, 1.0);
            o.Y = Clamp(-x * sin + y * cos, 1.0);

            // An order of r adds r x step to the spin, and the ship's step half as much again to where the nose will be.
            double want = spin + Clamp(err * Math.Min(0.5, 0.25 / s.Dt), Turning), turn = Clamp((want - s.Spin) / (1.5 * s.Dt), 1.0);
            o.R = (Math.Abs(err) < 0.002 && Math.Abs(want - s.Spin) < 2e-4 ? 0.0 : turn) - s.Twist;

            o.Done = on < Near && Math.Abs(closing) < Still && Math.Sqrt(cx * cx + cy * cy) < Still;
            bool settling = last && Math.Abs(going) <= v * 1.1 + Still && (going > 0.5 * v || on < 25.0 || s.Was == ArrivePhase.Stop)
                || s.Was == ArrivePhase.Stop && on < 2000.0 && going * going < 2.6 * brake * on + 1.0;
            o.Phase = o.Done || settling ? ArrivePhase.Stop : slowing ? ArrivePhase.Brake : !o.Pointed ? ArrivePhase.Turn : ArrivePhase.Close;
            return o;
        }

        /// <summary>Letting go before she is there: the thrust dies away as gently as it changes in flight. Nothing left when X and Y are 0.</summary>
        internal static ArriveOrder Fade(ArriveSight s, bool swung)
        {
            double full = Math.Max(s.Full, 1e-9), x = 0.0, y = 0.0, cos = Math.Cos(s.Rot), sin = Math.Sin(s.Rot);
            Ease(ref x, ref y, s, full);
            return new ArriveOrder { X = Clamp(x * cos + y * sin, 1.0), Y = Clamp(-x * sin + y * cos, 1.0), R = (swung ? Clamp(-s.Spin / s.Dt, 1.0) : 0.0) - s.Twist, Phase = ArrivePhase.None };
        }

        /// <summary>What it means to brake with, m/s2: some of what there is, and no more than can be brought to bear while she still has most of her speed.</summary>
        private static double Brakes(ArriveSet set, double have, double change) { return Math.Max(0.01, Math.Min(have, Math.Min(Kept * Most, Math.Sqrt(0.3 * change * set.Speed)))); }

        /// <summary>The usual length of a step, from the last reckoning of it and this one: at once when time is run faster, a little at a time otherwise.</summary>
        internal static double Paced(double pace, double dt) { return !(dt <= 1.5 * pace) ? dt : pace + 0.1 * (dt - pace); }

        /// <summary>How far the nose has to turn to be on the target, plus anticlockwise.</summary>
        internal static double Lean(ArriveSight s) { return Math.IEEERemainder(Math.Atan2(s.Dy, s.Dx) - Math.PI / 2.0 - s.Rot, 2.0 * Math.PI); }

        /// <summary>
        /// Towards this thrust no faster than those aboard can keep their feet: CruiseLaw's own bounds. It is what they feel that is
        /// eased, thrust and air together, so where the air changes by itself the thrust makes up for it.
        /// </summary>
        private static void Ease(ref double x, ref double y, ArriveSight s, double full)
        {
            double hadX = (s.FeltX - s.AirX) / full, hadY = (s.FeltY - s.AirY) / full;
            double most = Math.Min(CruiseLaw.Ease * s.Dt, CruiseLaw.EaseStep) / full, dx = x - hadX, dy = y - hadY, far = Math.Sqrt(dx * dx + dy * dy);
            if (!(far > most)) return;
            x = hadX + dx * most / far;
            y = hadY + dy * most / far;
        }

        /// <summary>How many times over a push (px, py) can be added to one already ordered with neither axis of the ship going past full.</summary>
        private static double Room(double x, double y, double px, double py, double cos, double sin)
        {
            double side = x * cos + y * sin, ahead = -x * sin + y * cos, pside = px * cos + py * sin, pahead = -px * sin + py * cos;
            return Math.Max(0.0, Math.Min(Axis(side, pside), Axis(ahead, pahead)));
        }

        private static double Axis(double have, double more) { return Math.Abs(more) < 1e-12 ? 1e12 : ((more > 0.0 ? 1.0 : -1.0) - have) / more; }

        private static double Clamp(double v, double most) { return Math.Max(-most, Math.Min(most, v)); }

        // ---------------------------------------------------------------- what it will take

        /// <summary>How long from here to standing at the distance set, s, and the delta-v for it, m/s. Infinite: she has not the thrust.</summary>
        internal static void Reckon(ArriveSet set, ArriveSight s, out double time, out double dv)
        {
            time = dv = double.PositiveInfinity;
            double far = Math.Sqrt(s.Dx * s.Dx + s.Dy * s.Dy), full = s.Full;
            if (!(far > 0.0) || !(full > 0.0)) return;
            // As it will lie once the nose is on the target, or as it lies.
            double ux = s.Dx / far, uy = s.Dy / far, cos = uy, sin = -ux, hx = -s.PullX / full, hy = -s.PullY / full;
            if (Room(0.0, 0.0, hx, hy, cos, sin) <= 1.0) return;
            double closing = s.Vx * ux + s.Vy * uy, cross = Math.Sqrt(Math.Max(0.0, s.Vx * s.Vx + s.Vy * s.Vy - closing * closing));
            double left = far - s.Contact - set.StopKm * 1000.0, way = left < 0.0 ? -1.0 : 1.0;
            double up = Math.Min(Most, full * Room(hx, hy, way * ux, way * uy, cos, sin)), down = Brakes(set, Kept * full * Room(hx, hy, -way * ux, -way * uy, cos, sin), CruiseLaw.Ease);
            time = 0.0;
            dv = cross;
            double on = Math.Abs(left), v = way * closing;
            if (!s.Pointed && v < set.Speed)
            {
                // She gathers no speed until she has turned, and goes on at what she has.
                double turn = Math.Max(0.0, Math.Abs(Lean(s)) - OnIt) / Turning;
                time += turn;
                if (v > 0.0) on -= Math.Min(v * turn, Math.Max(0.0, on - v * v / (2.0 * down)));
            }
            for (int i = 0; i < 2; i++)
            {
                if (v > 0.0 && v * v / (2.0 * down) > on)
                {
                    // Too fast to stop there: past it, and back.
                    double by = v * v / (2.0 * down) - on, was = up;
                    time += v / down;
                    dv += v;
                    if (by < 1.0) { on = 0.0; v = 0.0; break; }
                    on = by; v = 0.0; up = Math.Min(Most, down / Kept); down = Brakes(set, was * Kept, CruiseLaw.Ease);
                }
            }
            if (on > 0.0)
            {
                double top = set.Speed;
                if (v > top) { double t = (v - top) / down; time += t; dv += v - top; on -= (v + top) * 0.5 * t; v = top; }
                double peak = Math.Min(top, Math.Sqrt(Math.Max(0.0, (on + v * v / (2.0 * up)) / (0.5 / up + 0.5 / down))));
                if (peak < v) peak = v;
                time += (peak - v) / up + peak / down;
                dv += (peak - v) + peak;
                double rest = on - (peak * peak - v * v) / (2.0 * up) - peak * peak / (2.0 * down);
                if (rest > 0.0 && peak > 0.0) time += rest / peak;
            }
            if (Math.Abs(left) > 25.0) time += Settles;
            dv += Math.Sqrt(s.PullX * s.PullX + s.PullY * s.PullY) * time;
        }

        /// <summary>She stands where she was sent: what lights STOP, whether or not it has her.</summary>
        internal static bool There(ArriveSet set, ArriveSight s)
        {
            return Math.Abs(Range(s) - set.StopKm * 1000.0) < 25.0 && Math.Sqrt(s.Vx * s.Vx + s.Vy * s.Vy) < 0.5;
        }
    }

    /// <summary>
    /// The four keys: - and + under each of the two figures. A press moves it by one, and holding the key runs it on, faster
    /// the longer it is held, by the game's own clock: at 16x it runs away. (The author, 30 December 2026: "Don't step through
    /// values, hold the button and it changes. Buttons accelerate the longer you hold them, in game time - don't tune this
    /// during 16x.")
    /// </summary>
    internal sealed class ArriveKeys
    {
        internal const double Slowest = 1.0, Fastest = 9999.0, NearestKm = 1.0, FurthestKm = 999.0;
        internal const double Pause = 0.35;             // s of play before it starts to run
        private const double Power = 2.5, Run = 8.0, RunKm = 0.4;       // how far it has run after t s: Run x t^Power

        internal int Row = -1, Way;                     // 0 speed, 1 distance; -1 none
        internal bool Err;                              // it was sent below the least distance: ERR, until the key is let go and a little longer
        private double from, held;

        internal void Down(int row, int way, ArriveSet set) { Row = row; Way = way; held = 0.0; Err = false; from = row == 0 ? set.Speed : set.StopKm; }
        internal void Up() { Row = -1; }

        /// <summary>The key has been down for this much more of the game's time.</summary>
        internal ArriveSet Hold(ArriveSet set, double dt)
        {
            if (Row < 0) return set;
            held += Math.Max(0.0, dt);
            double t = Math.Pow(Math.Max(0.0, held - Pause), Power);
            if (Row == 0) set.Speed = Math.Max(Slowest, Math.Min(Fastest, Math.Round(from + Way * (1.0 + Run * t))));
            else
            {
                double km = Math.Round((from + Way * (0.1 + RunKm * t)) * 10.0) / 10.0;
                if (km < NearestKm - 1e-9) Err = true;
                set.StopKm = Math.Max(NearestKm, Math.Min(FurthestKm, km));
            }
            return set;
        }
    }

    /// <summary>
    /// The display and the keys: panel units, 320 by 144 from the top left, the same figures as art/tools/approach-panel.py
    /// drew the two pictures by. The first is all that never changes; the second holds each thing that lights.
    /// </summary>
    internal static class ArriveFace
    {
        internal const float Wide = 320f, High = 144f;
        internal const string Back = "NavModApproach.png", Lit = "NavModApproachLit.png";

        internal struct Rect
        {
            internal float X, Y, W, H;
            internal Rect(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
        }

        internal static readonly Rect Glass = new Rect(13.4f, 27.4f, 293.2f, 56.2f), Engage = new Rect(225.4f, 96.4f, 77.2f, 24.2f), Lamp = new Rect(248f, 96.6f, 32f, 13f);
        /// <summary>The four keys: speed - and +, distance - and +.</summary>
        internal static Rect Key(int i) { return new Rect(16f + i / 2 * 76f + i % 2 * 35f, 97f, 32f, 23f); }

        private const float DigitTop = 44f, Pitch = 11.6f, Edge = 5f;
        internal const float CellW = 18f, CellH = 25f;
        private static readonly float[] Column = { 28f, 104f, 180f, 248f };
        internal static readonly int[] Digits = { 4, 3, 4, 4 };         // speed, distance, time, delta-v

        internal static Rect Digit(int column, int i)
        {
            float gap = column == 1 && i > 1 ? 3.4f : column == 2 && i > 1 ? 2.4f : 0f;
            return new Rect(Column[column] + i * Pitch + gap - Edge, DigitTop - Edge, CellW, CellH);
        }

        internal static readonly Rect Point = new Rect(121.1f, 53.8f, 10f, 10f), Colon = new Rect(198.7f, 44.6f, 10f, 17f), Hours = new Rect(226f, 50.2f, 13f, 14f);
        internal static Rect Phase(int i) { return new Rect(20f + i * 70.5f - 4f, 64f, 77f, 19f); }

        // Where each is on the picture of what lights, in the same units; that picture is 320 by 72.
        internal const float SheetW = 320f, SheetH = 72f;
        private const string Glyphs = "0123456789Er-";
        internal static Rect OnSheet(char c) { int i = Glyphs.IndexOf(c); return new Rect(i * CellW, 0f, CellW, CellH); }
        internal static bool Knows(char c) { return c == ' ' || Glyphs.IndexOf(c) >= 0; }
        internal static Rect PhaseOnSheet(int i) { return new Rect(i * 78f, 26f, 77f, 19f); }
        internal static readonly Rect PointOnSheet = new Rect(236f, 0f, 10f, 10f), ColonOnSheet = new Rect(248f, 0f, 10f, 17f), HoursOnSheet = new Rect(260f, 0f, 13f, 14f), LampOnSheet = new Rect(276f, 0f, 32f, 13f);

        // ---------------------------------------------------------------- what it reads

        internal static string Speed(double v) { return Whole(v, 4); }

        /// <summary>Three figures: tenths of a km after the point, or whole ones from 100 km up.</summary>
        internal static string Stop(double km, out bool point)
        {
            point = km < 99.95;
            return Whole(point ? km * 10.0 : km, 3);
        }

        /// <summary>Minutes and seconds, or from 100 minutes hours and minutes.</summary>
        internal static string Time(double s, out bool hours)
        {
            hours = false;
            if (!(s >= 0.0) || s >= 359999.0) return "----";
            long t = (long)Math.Round(s);
            hours = t >= 6000;
            long a = hours ? t / 3600 : t / 60, b = hours ? t / 60 % 60 : t % 60;
            return (a < 10 ? " " : "") + a.ToString(CultureInfo.InvariantCulture) + b.ToString("00", CultureInfo.InvariantCulture);
        }

        internal static string Whole(double v, int places)
        {
            if (!(v >= 0.0) || Math.Round(v) >= Math.Pow(10.0, places)) return new string('-', places);
            return Math.Round(v).ToString("0", CultureInfo.InvariantCulture).PadLeft(places);
        }
    }

    /// <summary>Everything on the display at one moment.</summary>
    internal struct ArriveShown
    {
        internal string[] Words;        // speed, distance, time, delta-v: a character for each of ArriveFace.Digits
        internal bool Point, Colon, Hours, On;
        internal ArrivePhase Phase;

        /// <summary>err: ERR in place of the distance, there and gone by turns.</summary>
        internal static ArriveShown Of(ArriveSet set, double time, double dv, ArrivePhase phase, bool on, bool err, bool blink)
        {
            ArriveShown s = new ArriveShown { Phase = phase, On = on };
            string stop = ArriveFace.Stop(set.StopKm, out s.Point), t = ArriveFace.Time(time, out s.Hours);
            if (err) { stop = blink ? "Err" : "   "; s.Point = false; }
            s.Colon = t[3] != '-';
            s.Words = new[] { ArriveFace.Speed(set.Speed), stop, t, ArriveFace.Whole(dv, 4) };
            return s;
        }
    }
}
