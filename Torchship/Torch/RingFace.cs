using System;
using System.Collections.Generic;
using System.Globalization;

namespace Torchship
{
    /// <summary>What a control on the ring's panels did, for whoever makes the sounds.</summary>
    internal enum RingCue { ButtonOn, ButtonOff, Switch, LidOpen, LidShut, Fuel, FuelOff, Lit, Refused, Tune, Lever, Mark }

    /// <summary>
    /// The Valadares ring's way of drawing: lit square buttons, hinged caps, edgewise meters, glowing numerals, coloured tapes, trim
    /// knobs and heavy levers, cut from the pictures tools/ring-panels made of the approved page. The panel at rest is one picture
    /// beneath; this lays what moves or lights over it. Panel units are the stock reactor panel's: 1211 by 616, from the bottom left.
    ///
    /// Nothing here knows the game. The controls work the ring's own sums (RingModel) directly and the panel is drawn from the same
    /// object, so there is no second copy of anything. What is under the hand is noted as it is drawn. Nothing is allocated from
    /// one drawing to the next.
    /// </summary>
    internal abstract class RingFace
    {
        internal const float W = 1211f, H = 616f;
        protected const double Turn = 2.0 * Math.PI;

        /// <summary>The ring the panel belongs to.</summary>
        internal RingState S = new RingState();
        /// <summary>Told what a control did. A knob being dragged says so at every step.</summary>
        internal Action<RingCue> Cue;

        private readonly Dictionary<string, FacePic> pics = new Dictionary<string, FacePic>();
        private struct Hit { public float X, Y, W, H; public int Id; }
        private readonly Hit[] hits = new Hit[24];
        private int count;
        private readonly float[] eased = new float[64];
        private readonly double[] refused = new double[32];
        protected IFaceSink To;
        private float step;                              // this frame, in sixtieths of a second: what the drawing's easing counts in
        private bool drawn;
        protected double Now;
        /// <summary>How far the plasma has caught, 0 to 1: it takes about a second, and goes out faster.</summary>
        internal double Burning;
        /// <summary>The control the hand is on, or 0.</summary>
        internal int Held { get; private set; }

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        protected RingFace(string sheet)
        {
            string[] lines = sheet.Split('\n');
            for (int i = 1; i < lines.Length; i++)
            {
                string[] f = lines[i].Trim().Split(' ');
                if (f.Length != 9) continue;
                pics[f[0]] = new FacePic { X = int.Parse(f[1], Inv), Y = int.Parse(f[2], Inv), W = int.Parse(f[3], Inv), H = int.Parse(f[4], Inv), Left = float.Parse(f[5], Inv), Foot = float.Parse(f[6], Inv), Wide = float.Parse(f[7], Inv), High = float.Parse(f[8], Inv) };
            }
            for (int i = 0; i < eased.Length; i++) eased[i] = float.NaN;
        }

        /// <summary>Pictures asked for and not on the sheet: none, or the sheet and the drawing are out of step.</summary>
        internal readonly HashSet<string> Missing = new HashSet<string>();

        /// <summary>Lays the panel down as it stands, seconds after the last time. The first is drawn as it is found, with nothing on the move.</summary>
        internal void Draw(IFaceSink to, float seconds)
        {
            To = to; step = Math.Max(0f, Math.Min(seconds, 0.25f)) * 60f; Now += seconds;
            Burning = drawn ? Clamp(Burning + (S.Lit ? seconds / 1.1 : -seconds / 0.5)) : S.Lit ? 1.0 : 0.0;
            drawn = true; count = 0;
            Lay();
        }
        protected abstract void Lay();

        protected static double Clamp(double v, double a = 0.0, double b = 1.0) { return v > a ? (v < b ? v : b) : a; }

        // ---------------------------------------------------------------- the hand

        protected void Press(float x, float y, float w, float h, int id) { hits[count++] = new Hit { X = x, Y = y, W = w, H = h, Id = id }; }
        /// <summary>The control here, or 0.</summary>
        internal int At(float x, float y)
        {
            for (int i = count - 1; i >= 0; i--) { Hit h = hits[i]; if (x >= h.X && x <= h.X + h.W && y >= h.Y && y <= h.Y + h.H) return h.Id; }
            return 0;
        }
        /// <summary>The hand closes on what is here: a button acts at once, a knob or lever is taken hold of.</summary>
        internal void Down(float x, float y) { Held = At(x, y); if (Held != 0) Take(Held, x, y); }
        internal void Drag(float x, float y) { if (Held != 0) Pull(Held, x, y); }
        internal void Up() { Held = 0; }
        /// <summary>The mouse wheel over what is here, in notches, up being more.</summary>
        internal void Wheel(float x, float y, float notches) { int id = At(x, y); if (id != 0) Nudge(id, Clamp(notches, -1.0, 1.0)); }

        protected abstract void Take(int id, float x, float y);
        protected virtual void Pull(int id, float x, float y) { }
        protected virtual void Nudge(int id, double n) { }

        protected void Say(RingCue c) { if (Cue != null) Cue(c); }
        /// <summary>What a button came to. One that could not act shows its lamp red for a moment, as the page does.</summary>
        protected void Answer(int id, RingNo no, RingCue did) { if (no == RingNo.None) { refused[id] = 0.0; Say(did); } else { refused[id] = Now + 1.6; Say(RingCue.Refused); } }
        protected bool Refusing(int id) { return Now < refused[id]; }

        // ---------------------------------------------------------------- the drawing

        /// <summary>Things with weight take a moment to move. rate is the share of the way gone in a sixtieth of a second.</summary>
        protected float Ease(int slot, double to, double rate)
        {
            float v = eased[slot], t = (float)to;
            if (float.IsNaN(v) || Math.Abs(t - v) < 1e-4f) return eased[slot] = t;
            return eased[slot] = v + (t - v) * (1f - (float)Math.Pow(1.0 - rate, step));
        }
        /// <summary>Lamps that ask to be seen to.</summary>
        protected bool Flash { get { return Now % 0.9 < 0.5; } }

        internal FacePic Find(string name) { FacePic p; if (pics.TryGetValue(name, out p)) return p; Missing.Add(name); return null; }

        protected void Pic(string name, float x, float y, double alpha = 1.0, float size = 1f)
        {
            FacePic p = Find(name);
            if (p == null || !(alpha > 0.004)) return;
            float l = x + p.Left * size, r = l + p.Wide * size, b = y + p.Foot * size, t = b + p.High * size;
            To.Quad(l, t, r, t, r, b, l, b, p.X, p.Y, p.X + p.W, p.Y + p.H, 255, 255, 255, (float)Math.Min(alpha, 1.0));
        }

        /// <summary>A picture turned about the point it is placed by, in turns clockwise.</summary>
        protected void Turned(string name, float x, float y, double turns)
        {
            FacePic p = Find(name);
            if (p == null) return;
            float c = (float)Math.Cos(turns * Turn), s = (float)Math.Sin(turns * Turn), l = p.Left, r = l + p.Wide, b = p.Foot, t = b + p.High;
            To.Quad(x + l * c + t * s, y - l * s + t * c, x + r * c + t * s, y - r * s + t * c, x + r * c + b * s, y - r * s + b * c, x + l * c + b * s, y - l * s + b * c,
                p.X, p.Y, p.X + p.W, p.Y + p.H, 255, 255, 255, 1f);
        }

        /// <summary>A plain colour.</summary>
        protected void Fill(float x, float y, float w, float h, byte r, byte g, byte b, float alpha)
        {
            FacePic p = Find("white");
            if (p != null && w > 0f) To.Quad(x, y + h, x + w, y + h, x + w, y, x, y, p.X + 4, p.Y + 4, p.X + p.W - 4, p.Y + p.H - 4, r, g, b, alpha);
        }

        protected void Stroke(double ax, double ay, double bx, double by, double width, byte r, byte g, byte b, float alpha)
        {
            FacePic p = Find("stroke");
            double dx = bx - ax, dy = by - ay, len = Math.Sqrt(dx * dx + dy * dy);
            if (p == null || len < 1e-4) return;
            float sx = (float)(-dy / len * width * 0.8), sy = (float)(dx / len * width * 0.8);          // eight pixels wide, five of them full
            To.Quad((float)bx + sx, (float)by + sy, (float)bx - sx, (float)by - sy, (float)ax - sx, (float)ay - sy, (float)ax + sx, (float)ay + sy, p.X, p.Y + 4, p.X + p.W, p.Y + p.H - 4, r, g, b, alpha);
        }

        private static readonly string[][] Wires = { Named("nL"), Named("nM"), Named("nS") };
        private static readonly string[] Dots = { "dotL", "dotM", "dotS" };
        private static readonly double[] Sizes = { 1.85, 1.3, 1.08 };
        private static string[] Named(string what, int n = 10, string after = "") { string[] all = new string[n]; for (int i = 0; i < n; i++) all[i] = what + i + after; return all; }

        /// <summary>Glowing numerals behind dark glass, one tube to a figure, as many places after the point as asked. NaN is no power; more than fits is all nines.</summary>
        protected void Digits(double value, float x, float y, float w, float h, int n, int places = 0)
        {
            if (double.IsNaN(value)) return;
            double ten = places > 0 ? 10.0 : 1.0, whole = Math.Floor(Math.Max(0.0, value) * ten + 0.5), most = Math.Pow(10.0, n);
            bool over = whole >= most;
            float cw = w / n, s = (float)Math.Min(h * 0.72 / 16.0, cw * 0.66 / 10.0), mid = y + h / 2f;
            int size = s > 1.55f ? 0 : s > 1.19f ? 1 : 2;
            float by = (float)(s / Sizes[size]);
            for (int i = 0; i < n; i++)
            {
                if (i > places && whole < 1.0 && !over) break;
                float at = x + w - (i + 0.5f) * cw;
                Pic(Wires[size][over ? 9 : (int)(whole % 10.0)], at, mid, 1.0, by);
                if (places > 0 && i == places) Pic(Dots[size], at + cw / 2f, mid, 1.0, by);
                whole = Math.Floor(whole / 10.0);
            }
        }

        /// <summary>The blade of an edgewise meter, and the glass over its face. share: 0 to 1 up the scale.</summary>
        protected void Blade(string blade, double share, float x, float y, float w, float h, int slot)
        {
            float v = Ease(slot, Clamp(double.IsNaN(share) ? 0.0 : share, -0.03, 1.03), 0.14);
            Pic(blade, x, y + 9f + (h - 18f) * v);
            FacePic p = Find("glass");
            if (p != null) To.Quad(x, y + h, x + w, y + h, x + w, y, x, y, p.X, p.Y + 2, p.X + p.W, p.Y + p.H - 2, 255, 255, 255, 1f);
        }

        /// <summary>A coloured tape drawn out behind a window.</summary>
        protected void Tape(string name, double share, float x, float y, float w, float h, int slot)
        {
            float v = Ease(slot, Clamp(share), 0.16) * w;
            FacePic p = Find(name);
            if (p == null || !(v > 0.001f * w)) return;
            To.Quad(x, y + h, x + v, y + h, x + v, y, x, y, p.X + 6, p.Y, p.X + p.W - 6, p.Y + p.H, 255, 255, 255, 1f);
            Fill(x + v - 1.6f, y, 1.6f, h - 3f, 0, 0, 0, 0.45f);
        }

        /// <summary>An engraved window that lights when it has something to say.</summary>
        protected void Sign(string name, bool on, int slot) { Pic(name, 0f, 0f, Ease(slot, on ? 1.0 : 0.0, 0.3)); }

        /// <summary>A push button that lights from within. The pictures are of the button lit, and of the button held down with the dark of its hole round it.</summary>
        protected void Button(string lit, string litDown, string down, bool on, float x, float y, int id, int slot)
        {
            float v = Ease(slot, on ? 1.0 : 0.0, 0.35);
            if (Held == id) { Pic(down, x, y); Pic(litDown, x, y, v); } else Pic(lit, x, y, v);
        }
        protected void White(int size, bool on, float x, float y, int id, int slot)
        {
            if (size == 36) Button("white36-on", "white36-on-down", "white36-off-down", on, x, y, id, slot); else Button("white38-on", "white38-on-down", "white38-off-down", on, x, y, id, slot);
            Press(x - 4f, y - 4f, size + 8f, size + 8f, id);
        }

        protected static string[] Lids(string size) { return Named("cap" + size + "-", 9); }
        /// <summary>The hinged cap of clear red over a button. Shut, a press lifts it; open, its edge shuts it and the button is free.</summary>
        protected void Lid(string[] frames, bool open, float x, float y, float size, int id, int lift, int slot)
        {
            Pic(frames[(int)Math.Round(Ease(slot, open ? 1.0 : 0.0, 0.25) * 8f)], x, y);
            if (!open) { Press(x - 6f, y - 8f, size + 12f, size + 18f, lift); return; }
            Press(x - 4f, y - 4f, size + 8f, size + 8f, id);
            Press(x - 8f, y + size + 4f, size + 16f, 20f, lift);
        }

        /// <summary>A machine's own lamp: red when it is broken or has just refused, steady when it is doing its job, blinking until then.</summary>
        protected void Lamp(string name, float x, float y, int id, bool lost, bool on, bool ready)
        {
            if (Refusing(id) || lost) Pic("lamp-red", x, y); else if (on) Pic(name, x, y, ready ? 0.95 : Flash ? 0.9 : 0.12);
        }
    }

    /// <summary>The cooling panel: the ring from above with a switch where each machine stands, the coils' chart, and where the heat goes.</summary>
    internal sealed class CoolingFace : RingFace
    {
        internal const int Vacuum = 1, Pump = 2, Chiller = 4;                             // two pumps, four refrigerators
        private const float MidX = 299f, MidY = 477.26f;                                  // the middle of the drawn ring
        private static readonly int[] Rows = { 544, 472, 404 };
        // the chart: its window, and the film in it, which goes round a roller at the left
        private const float Cx = 622f, Cy = 330f, Cw = 562f, Ch = 238f, Fw = Cw - 74f, Fy = Cy + 16f, Fh = Ch - 32f, Roll = 34f, Slot = 6f;
        private const double Low = 18.0, High = 34.0;
        private const float BarX = 438f, BarW = 300f, BarTop = 40f;
        private double soonAt, soon = double.NaN;

        internal CoolingFace(string sheet) : base(sheet) { }

        private static readonly string[] Amber = Seg("-amber"), Pink = Seg("-pink");
        private static string[] Seg(string after) { string[] all = new string[12]; for (int i = 0; i < 12; i++) all[i] = "seg" + i + after; return all; }
        private static readonly string[] RadGreen = { "rad1-green", "rad2-green" }, RadRed = { "rad1-red", "rad2-red" }, RadDark = { "rad1-red-off", "rad2-red-off" };

        protected override void Take(int id, float x, float y)
        {
            bool was = id == Vacuum ? S.Vacuum : id < Chiller ? S.Pumps[id - Pump] : S.Chillers[id - Chiller];
            RingNo no = id == Vacuum ? RingModel.ToggleVacuum(S) : id < Chiller ? RingModel.TogglePump(S, id - Pump) : RingModel.ToggleChiller(S, id - Chiller);
            Answer(id, no, was ? RingCue.ButtonOff : RingCue.ButtonOn);
        }

        protected override void Lay()
        {
            bool on = S.Bus;
            // twelve lamps let into the casing, filling clockwise from the top as the field climbs, and turning to the plasma's colour
            bool still = S.Field < 1.0 || RingModel.Stable(S);
            for (int i = 0; i < 12; i++)
            {
                float v = Ease(i, Clamp(S.Field * 12.0 - i) * (still ? 1.0 : 0.86 + 0.14 * Math.Sin(Now * 3.0 + i * 2.1)), 0.3);
                if (v > 0.05f) { if (Burning < 1f) Pic(Amber[i], 0f, 0f, v); Pic(Pink[i], 0f, 0f, v * Burning); }
            }
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? 114f : 448f, lamp = side == 0 ? 97f : 501f;
                for (int row = 0; row < 3; row++)
                {
                    int i = row == 0 ? side : side * 2 + row - 1, id = (row == 0 ? Pump : Chiller) + i;
                    bool lit = row == 0 ? S.Pumps[i] : S.Chillers[i], lost = row == 0 ? S.LostPumps[i] : S.LostChillers[i];
                    White(36, lit, x, Rows[row], id, 12 + id);
                    Lamp(row == 0 ? "lamp-green" : "lamp-blue", lamp, Rows[row] + 18f, id, lost && on, lit, row == 0 || S.Going[i] >= 1.0);
                }
            }
            White(36, S.Vacuum, 206f, 306f, Vacuum, 12 + Vacuum);
            Lamp("lamp-green", 187f, 324f, Vacuum, false, S.Vacuum, S.KPa <= RingModel.Vac * 1.05);
            Digits(on ? S.Kelvin : double.NaN, MidX - 56f, MidY - 14f, 112f, 46f, 4, 1);
            // the pen: off the paper when the panel has no power or the coils are off its scale
            Pic(on && S.Kelvin <= High ? "pen" : "pen-off", Cx + Fw, (float)Level(Ease(20, Clamp(S.Kelvin, Low, High + 0.5), 0.3)));

            Blade("blade68", (Math.Log10(S.KPa) + 2.0) / 4.0, 27f, 82f, 68f, 172f, 21);
            Blade("blade68", S.Room / 120.0, 123f, 82f, 68f, 172f, 22);
            Blade("blade68", on && S.Capacity > 0.0 ? S.Energy / S.Capacity : 0.0, 219f, 82f, 68f, 172f, 23);
            Blade("blade68", on ? S.BusLoad / 400.0 : 0.0, 315f, 82f, 68f, 172f, 24);
            Tape("tape-red", on ? RingModel.Leaks(S) / BarTop : 0.0, BarX, 182f, BarW, 44f, 25);
            Tape("tape-blue", on ? S.RoomCooling / BarTop : 0.0, BarX, 72f, BarW, 44f, 26);
            if (!(Now < soonAt)) { soonAt = Now + 0.5; soon = RingModel.HoursLeft(S); }
            Digits(on && soon >= 0.0 ? Math.Min(soon, 99.9) : double.NaN, 790f, 130f, 88f, 56f, 3, 1);
            for (int i = 0; i < 2; i++)
            {
                bool lost = S.LostRadiators[i];
                if (lost) Pic(RadDark[i], 0f, 0f);
                Sign(lost ? RadRed[i] : RadGreen[i], on && (lost ? Flash : S.Radiators[i] && S.CoolerKW > 0.05), 27 + i);
            }
            Tape(S.Salt >= RingModel.SaltWarn ? "tape-hot" : "tape-orange", on ? S.Salt / RingModel.SaltTop : 0.0, 926f, 144f, 261f, 34f, 29);
            Digits(on ? RingModel.Shed(S) : double.NaN, 928f, 26f, 78f, 32f, 4, 1);
            Digits(on ? S.CoolerKW : double.NaN, 1018f, 26f, 78f, 32f, 4, 1);
            Digits(on ? S.CoolerDraw : double.NaN, 1108f, 26f, 78f, 32f, 4, 1);
            Sign("hotCooling", on && RingModel.Alarm(S) && Flash, 30);
        }

        // ---------------------------------------------------------------- the film

        private static double Level(double k) { return Fy + 22.0 + (Fh - 34.0) * (k - Low) / (High - Low); }
        private double Bend(double t) { return Math.Min(Math.PI / 2.0, Math.Max(0.0, ((S.Paper - t) / RingModel.PaperSeconds * Fw - Fw + Slot + Roll) / Roll)); }
        /// <summary>Where the film of this moment is: it runs left from the pen and goes down round the roller.</summary>
        private double Across(double t)
        {
            double a = Bend(t);
            return a > 0.0 ? Cx + Slot + Roll * (1.0 - Math.Sin(a)) : Cx + Fw - (S.Paper - t) / RingModel.PaperSeconds * Fw;
        }

        /// <summary>
        /// Lays down the film: its minute lines, its holes, the trace, and the words and the roller over it. It creeps, a unit in four
        /// seconds, so it is a layer of its own that is only laid again when it has moved. It goes under everything Draw lays.
        /// </summary>
        internal void Film(IFaceSink to)
        {
            To = to;
            double gone = RingModel.PaperSeconds * (1.0 + (Roll * (Math.PI / 2.0 - 1.0) - Slot) / Fw), top = Level(High), foot = Level(Low), red = Level(RingModel.Lost), right = Cx + Fw;
            for (double t = Math.Ceiling((S.Paper - gone) / 60.0) * 60.0; t <= S.Paper; t += 60.0)
            {
                bool big = Math.Abs(t % 300.0) < 0.5;
                double x = Across(t);
                // in two pieces, so that the red line stays over it
                for (int i = 0; i < 2; i++)
                    if (big) Stroke(x, i == 0 ? foot : red + 1.3, x, i == 0 ? red - 1.3 : top, 1.0, 90, 102, 100, 0.55f); else Stroke(x, i == 0 ? foot : red + 1.3, x, i == 0 ? red - 1.3 : top, 0.8, 110, 120, 110, 0.17f);
                Hole(x, Cy + 8f, Math.Max(0.12, Math.Cos(Bend(t))), right); Hole(x, Cy + Ch - 8f, Math.Max(0.12, Math.Cos(Bend(t))), right);
            }
            double ax = 0.0, ay = 0.0;
            bool down = false;
            int marks = S.TraceCount;
            for (int i = 0; i <= marks; i++)
            {
                double t = S.Paper, k = S.Kelvin;
                if (i < marks) S.Trace(i, out t, out k); else if (!S.Bus) break;
                if (t < S.Paper - gone) continue;
                if (k > High || k < Low) { down = false; continue; }
                double x = Across(t), y = Level(k);
                if (down)
                {
                    // a little over at each end, so that no gap opens where the line bends
                    double dx = x - ax, dy = y - ay, n = Math.Sqrt(dx * dx + dy * dy), e = n > 1e-6 ? 0.4 / n : 0.0;
                    Stroke(ax - dx * e, ay - dy * e, x + dx * e, y + dy * e, 2.3, 0x1c, 0x24, 0x40, 1f);
                }
                ax = x; ay = y; down = true;
            }
            Pic("film-words", 0f, 0f); Pic("film-turn", 0f, 0f);
        }

        private void Hole(double x, float y, double narrow, double right)
        {
            // the last of them is still coming out from under the edge of the paper's window
            const double r = 3.0;
            FacePic hole = Find("hole");
            double l = x - r * narrow, e = Math.Min(x + r * narrow, right), share = (e - l) / (2.0 * r * narrow);
            if (hole != null && share > 0.0) To.Quad((float)l, y + (float)r, (float)e, y + (float)r, (float)e, y - (float)r, (float)l, y - (float)r, hole.X, hole.Y, (float)(hole.X + hole.W * share), hole.Y + hole.H, 255, 255, 255, 1f);
        }
    }

    /// <summary>The thrust lever's slot: ESPERA low on the left, a step sideways, then the long way up. Its way is measured along the slot.</summary>
    internal static class RingGate
    {
        internal const double HoldX = 832.0, HoldY = 62.0, Foot = 124.0, X = 880.0, Economy = 346.0, Top = 530.0;
        internal const double Corner = Foot - HoldY, Least = Corner + X - HoldX, End = Least + Top - Foot;

        internal static void Point(double d, out double x, out double y)
        {
            x = d <= Corner ? HoldX : d <= Least ? HoldX + d - Corner : X;
            y = d <= Corner ? HoldY + d : d <= Least ? Foot : Foot + d - Least;
        }
        private static double Height(double lever) { return lever <= 1.0 ? Foot + (lever - RingModel.Least) / (1.0 - RingModel.Least) * (Economy - Foot) : Economy + (lever - 1.0) * (Top - Economy); }
        /// <summary>The setting for a place along the slot: nothing until the lever is across at the foot of the long part.</summary>
        internal static double Lever(double d)
        {
            if (d < Least - 1e-6) return 0.0;
            double y = Foot + Math.Min(d, End) - Least;
            return y <= Economy ? RingModel.Least + (1.0 - RingModel.Least) * (y - Foot) / (Economy - Foot) : 1.0 + (y - Economy) / (Top - Economy);
        }
        internal static double Way(double lever) { return lever < RingModel.Least ? 0.0 : Least + Height(lever) - Foot; }

        private static double Far(double d, double x, double y) { double a, b; Point(d, out a, out b); return Math.Sqrt((a - x) * (a - x) + (b - y) * (b - y)); }
        /// <summary>Follows a hand, only along the slot: it stops at the corner until the hand moves sideways. It catches at the economical mark and at ESPERA.</summary>
        internal static double Follow(double d, double x, double y)
        {
            for (int s = 1; s >= -1; s -= 2)
                while (true)
                {
                    double q = Math.Max(0.0, Math.Min(End, d + s));
                    if (q == d || Far(q, x, y) >= Far(d, x, y)) break;
                    d = q;
                }
            double mark = Way(1.0);
            return Math.Abs(d - mark) < 5.0 ? mark : d < 4.0 ? 0.0 : d;
        }
    }

    /// <summary>The ring panel: the field and its shape, the knobs that tune it, lighting, and the thrust lever.</summary>
    internal sealed class ThrustFace : RingFace
    {
        internal const int Field = 10, Switch = 11, ToAuto = 12, ToHand = 13, Size = 14, Angle = 17, Fuel = 20, Light = 21, LightLid = 22, Thrust = 23, Safety = 24, SafetyLid = 25;
        internal const float ScopeX = 363f, ScopeY = 399f, ScopeR = 168f;
        private const float FieldX = 46f, FieldFoot = 62f, FieldTop = 480f, KnobR = 29f;
        private const double Range = RingModel.TrimMost - RingModel.TrimLeast;
        /// <summary>Panel units of drag on a knob's face for one whole turn.</summary>
        internal const double DragTurn = 420.0;
        private static readonly string[] Lid38 = Lids("38"), Lid56 = Lids("56");

        internal bool LightOpen, SafetyOpen;
        /// <summary>
        /// The thrust lever and the safety are the nav console's too, so the panel asks for them here and never writes them itself. The
        /// lever may be refused, as in a station's no-wake zone: it then stays where it was. Both take effect at once.
        /// </summary>
        internal Func<double, bool> SetLever;
        internal Action<bool> SetSafety;
        private double way;
        // the hand on a knob: what it stood at, where the hand closed, whether it has the rim, and how far it has turned
        private double from, startX, startY, last, turns, swung;
        private bool rim, outside, balked;
        private double gripX, gripY;

        internal ThrustFace(string sheet) : base(sheet) { SetLever = v => { S.Lever = v; return true; }; SetSafety = on => S.Safety = on; }

        internal static float KnobX(int id) { return id < Angle ? 622f : 714f; }
        internal static float KnobY(int id) { return 494f - (id < Angle ? id - Size : id - Angle) * 152f; }

        protected override void Take(int id, float x, float y)
        {
            balked = false;
            switch (id)
            {
                case Field: gripY = FieldFoot + (FieldTop - FieldFoot) * S.Charge - y; break;
                case Thrust: { double hx, hy; RingGate.Point(way, out hx, out hy); gripX = hx - x; gripY = hy - y; break; }
                case Switch: Hand(!S.Hand); break;
                case ToAuto: Hand(false); break;
                case ToHand: Hand(true); break;
                case Fuel: { bool was = S.Fuel; Answer(id, RingModel.ToggleFuel(S), was ? RingCue.FuelOff : RingCue.Fuel); break; }
                case Light: Answer(id, RingModel.Light(S), RingCue.Lit); break;
                case LightLid: LightOpen = !LightOpen; Say(LightOpen ? RingCue.LidOpen : RingCue.LidShut); break;
                case SafetyLid: SafetyOpen = !SafetyOpen; Say(SafetyOpen ? RingCue.LidOpen : RingCue.LidShut); break;
                case Safety: SetSafety(!S.Safety); Say(S.Safety ? RingCue.ButtonOn : RingCue.ButtonOff); break;
                default:
                    bool size = id < Angle;
                    from = size ? S.Trim[id - Size].Size : S.Trim[id - Angle].Shift;
                    startX = x; startY = y; last = Bearing(id, x, y); turns = swung = 0.0;
                    rim = Far(id, x, y) > KnobR * 0.62; outside = false;
                    break;
            }
        }
        private void Hand(bool hand) { if (S.Hand == hand) return; S.Hand = hand; Say(RingCue.Switch); }

        private static double Bearing(int id, float x, float y) { return Math.Atan2(x - KnobX(id), y - KnobY(id)) / Turn; }
        private static double Far(int id, float x, float y) { double a = x - KnobX(id), b = y - KnobY(id); return Math.Sqrt(a * a + b * b); }

        /// <summary>
        /// Taken by the rim a knob turns with the hand; taken by its face it turns as the hand goes up or right, a whole turn for
        /// DragTurn units. A hand that began on the face and then circles the knob is turning it.
        /// </summary>
        protected override void Pull(int id, float x, float y)
        {
            if (id == Field) { Lever((y + gripY - FieldFoot) / (FieldTop - FieldFoot)); return; }
            if (id == Thrust)
            {
                double was = S.Lever;
                double to = RingGate.Follow(way, x + gripX, y + gripY), v = RingGate.Lever(to);
                if (v != was && !SetLever(v)) { if (!balked) { balked = true; Say(RingCue.Refused); } return; }
                way = to;
                if (v != was) Say(S.Lever == 0.0 || S.Lever == 1.0 ? RingCue.Mark : RingCue.Lever);
                return;
            }
            if (id < Size || id >= Fuel) return;
            double at = Bearing(id, x, y), d = at - last;
            d -= Math.Round(d); last = at;
            if (rim) turns += d;
            else
            {
                turns = (y - startY + x - startX) / DragTurn;
                bool wasOut = outside; outside = Far(id, x, y) > KnobR * 0.9;
                swung = outside ? wasOut && Math.Abs(d) < 0.25 ? swung + d : swung : 0.0;       // straight across the middle is no part of a circle
                if (Math.Abs(swung) > 0.3) rim = true;
            }
            Set(id, id < Angle ? from + turns / 0.75 * Range : from + turns * Turn);
        }

        /// <summary>A notch of the wheel: a sixtieth of a size knob's range, or four degrees of an angle.</summary>
        protected override void Nudge(int id, double n)
        {
            if (id < Size || id >= Fuel) return;
            balked = false;
            Set(id, id < Angle ? S.Trim[id - Size].Size + n * Range / 60.0 : S.Trim[id - Angle].Shift + n * Turn / 90.0);
        }

        private void Set(int id, double v)
        {
            RingNo no = id < Angle ? RingModel.TurnSize(S, id - Size, v) : RingModel.TurnShift(S, id - Angle, v);
            if (no == RingNo.None) Say(RingCue.Tune); else if (!balked) { balked = true; Say(RingCue.Refused); }
        }

        private void Lever(double v)
        {
            v = v > 0.97 ? 1.0 : v < 0.02 ? 0.0 : v;
            double was = S.Charge;
            RingNo no = RingModel.SetField(S, v);
            if (no != RingNo.None && !balked) { balked = true; Say(RingCue.Refused); } else if (S.Charge != was) Say(v == 0.0 || v == 1.0 ? RingCue.Mark : RingCue.Lever);
        }

        /// <summary>ESTÁVEL blinks while the loop is in the green and still settling, lit for longer each time as the jitter goes, and stays lit when it is ready.</summary>
        private bool Settled()
        {
            if (!S.Bus) return false;
            return RingModel.Stable(S) || RingModel.Inside(S) && Now % 1.1 / 1.1 < 0.3 + 0.6 * (1.0 - Math.Min(1.0, RingModel.Jitter(S) / RingModel.JitterEdge));
        }

        protected override void Lay()
        {
            bool on = S.Bus;
            double none = double.NaN;
            Digits(on ? Math.Floor(S.Field * 100.0 + 1e-6) : none, 32f, 540f, 80f, 42f, 3);
            float fy = FieldFoot + (FieldTop - FieldFoot) * Ease(0, S.Charge, 0.5);
            Pic("handle", FieldX, fy); Press(FieldX - 35f, fy - 21f, 70f, 42f, Field);
            Sign("stable", Settled(), 1); Sign("hotRing", on && RingModel.Alarm(S) && Flash, 2);

            // the round switch: AUTO to the upper left, MANUAL to the upper right
            double turn = (90.0 - Ease(3, S.Hand ? 25.0 : 155.0, 0.25)) / 360.0;
            Pic("switchShadow", 486f, 160f); Turned("switchRim", 486f, 160f, turn); Pic("switchShade", 486f, 160f); Pic("switchFace", 486f, 160f); Turned("switchLine", 486f, 160f, turn);
            Press(458f, 132f, 56f, 56f, Switch); Press(410f, 158f, 38f, 34f, ToAuto); Press(526f, 158f, 38f, 34f, ToHand);
            for (int i = 0; i < 3; i++) { Knob(Size + i, ((S.Trim[i].Size - RingModel.TrimLeast) / Range - 0.5) * 0.75); Knob(Angle + i, S.Trim[i].Shift / Turn); }

            White(38, S.Fuel, 186f, 51f, Fuel, 4);
            Lamp("lamp-blue", 166f, 70f, Fuel, false, on && S.Fuel, S.Chilled >= 1.0);
            Digits(on ? Math.Ceiling(RingModel.LineK(S) - 1e-6) : none, 256f, 50f, 56f, 36f, 3);
            Button("amber38-on", "amber38-on-down", "amber38-off-down", S.Lit, 362f, 51f, Light, 5);
            Lid(Lid38, LightOpen, 362f, 51f, 38f, Light, LightLid, 6);
            Lamp("lamp-red", 340f, 70f, Light, false, false, false);
            Pic("lampBig-green", 477f, 70f, Ease(7, S.Lit ? 0.95 : 0.0, 0.1));
            for (int i = 0; i < 3; i++) Digits(on ? S.Damage[i] : none, 563f + i * 73f, 42f, 58f, 32f, 3);

            if (Math.Abs(RingGate.Lever(way) - S.Lever) > 1e-6) way = RingGate.Way(S.Lever);
            double hx, hy;
            RingGate.Point(Ease(8, way, 0.5), out hx, out hy);
            Pic("handle", (float)hx, (float)hy); Press((float)hx - 35f, (float)hy - 21f, 70f, 42f, Thrust);
            RingSetting run = RingModel.Running(S);
            Blade("blade50", on ? run.Thrust / 4.0 : 0.0, 1010f, 398f, 50f, 178f, 9);
            Blade("blade50", on ? run.Exhaust / 27000.0 : 0.0, 1076f, 398f, 50f, 178f, 10);
            Blade("blade50", on ? RingModel.Gees(S) / 8.0 : 0.0, 1142f, 398f, 50f, 178f, 11);

            Button("green56-on", "green56-on-down", "green56-off-down", on && S.Safety, 1018f, 276f, Safety, 12);
            Lid(Lid56, SafetyOpen, 1018f, 276f, 56f, Safety, SafetyLid, 13);
            Sign("coilsWarm", on && S.Kelvin >= RingModel.Amber && S.Kelvin < RingModel.Warm - 40.0, 14); Sign("tooLight", on && RingModel.TooLight(S), 15);
            Digits(on ? S.He3 : none, 1011f, 144f, 82f, 36f, 5); Digits(on ? S.Deuterium : none, 1109f, 144f, 82f, 36f, 5);
            Digits(on ? RingModel.Hours(S) : none, 1011f, 60f, 82f, 36f, 5); Digits(on ? S.Mass : none, 1109f, 60f, 82f, 36f, 4, 1);
        }

        private void Knob(int id, double turn)
        {
            float x = KnobX(id), y = KnobY(id);
            bool held = Held == id;
            Pic("knobShadow", x, y); Turned("knobRim", x, y, turn); Pic("knobShade", x, y); Pic(held ? "knobFace-held" : "knobFace", x, y); Turned(held ? "knobLine-held" : "knobLine", x, y, turn);
            Press(x - KnobR - 6f, y - KnobR - 6f, 2f * KnobR + 12f, 2f * KnobR + 12f, id);
        }
    }
}
