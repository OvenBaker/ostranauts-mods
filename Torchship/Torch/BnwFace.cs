using System;
using System.Collections.Generic;
using System.Globalization;

namespace Torchship
{
    /// <summary>One picture on the sheet of panel parts: where it is, in pixels from the top left, and where it goes from the point it is placed by, in panel units with y up.</summary>
    internal sealed class FacePic
    {
        public int X, Y, W, H;
        public float Left, Foot, Wide, High;
    }

    /// <summary>What a panel's moving parts are laid down with: cut from one sheet, one after another, later over earlier. The game side makes them one mesh; the preview rig an image.</summary>
    internal interface IFaceSink
    {
        /// <summary>Four corners in panel units (top left, top right, bottom right, bottom left), the piece of the sheet they show, in its pixels, and a tint.</summary>
        void Quad(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy, float u0, float v0, float u1, float v1, byte r, byte g, byte b, float alpha);
    }

    /// <summary>
    /// The Brave New World panels' way of drawing: steel levers, hinged caps, needles, number drums and lamps, all cut from the
    /// pictures tools/bnw-panels made of the approved drawing. The panel itself, with everything at rest, is one picture beneath;
    /// this lays what moves or lights over it. Panel units are the stock reactor panel's: 1211 by 616, from the bottom left.
    ///
    /// Nothing here knows the game. What is under the hand is noted as it is drawn, so a control is always where it looks to be.
    /// </summary>
    internal abstract class BnwFace
    {
        internal const float W = 1211f, H = 616f;

        private readonly Dictionary<string, FacePic> pics = new Dictionary<string, FacePic>();
        private readonly float[] eased = new float[160];
        private struct Hit { public float X, Y, W, H; public int Does; }
        private readonly List<Hit> hits = new List<Hit>();
        private IFaceSink sink;
        private float step;                              // this frame, in sixtieths of a second: what the drawing's easing counts in
        private double clock;

        protected BnwFace(string sheet)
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
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Pictures asked for and not on the sheet: none, or the sheet and the drawing are out of step.</summary>
        internal readonly HashSet<string> Missing = new HashSet<string>();

        /// <summary>Lays the panel down as it stands, seconds after the last time. The first is drawn as it is found, with nothing on the move.</summary>
        internal void Draw(IFaceSink to, float seconds)
        {
            sink = to; step = Math.Max(0f, Math.Min(seconds, 0.25f)) * 60f; clock += seconds;
            hits.Clear();
            Lay();
        }
        protected abstract void Lay();

        /// <summary>Lamps that ask to be seen to: on a little more than half of every eight tenths of a second.</summary>
        protected bool Blink { get { return clock % 0.8 < 0.45; } }
        protected double Clock { get { return clock; } }

        /// <summary>What a press here does; 0 for nothing.</summary>
        internal int At(float x, float y)
        {
            for (int i = hits.Count - 1; i >= 0; i--) { Hit h = hits[i]; if (x >= h.X && x <= h.X + h.W && y >= h.Y && y <= h.Y + h.H) return h.Does; }
            return 0;
        }
        protected void Press(float x, float y, float w, float h, int does) { hits.Add(new Hit { X = x, Y = y, W = w, H = h, Does = does }); }

        /// <summary>Things with weight take a moment to move. rate is the share of the way gone in a sixtieth of a second.</summary>
        protected float Ease(int slot, float to, float rate)
        {
            float v = eased[slot];
            if (float.IsNaN(v) || Math.Abs(to - v) < 1e-4f) return eased[slot] = to;
            return eased[slot] = v + (to - v) * (1f - (float)Math.Pow(1.0 - rate, step));
        }

        protected void Pic(string name, float x, float y, float alpha = 1f, bool over = false)
        {
            FacePic p;
            if (!pics.TryGetValue(name, out p)) { Missing.Add(name); return; }
            if (!(alpha > 0.004f)) return;
            float l = x + p.Left, r = l + p.Wide, b = y + p.Foot, t = b + p.High;
            if (over) { float m = 2f * y; float o = b; b = m - t; t = m - o; }           // turned over about the line it is placed by
            sink.Quad(l, t, r, t, r, b, l, b, p.X, over ? p.Y + p.H : p.Y, p.X + p.W, over ? p.Y : p.Y + p.H, 255, 255, 255, Math.Min(alpha, 1f));
        }

        protected void Lamp(string name, bool on, int slot) { Pic(name, 0f, 0f, Ease(slot, on ? 1f : 0f, 0.3f)); }

        private static readonly string[] Turns = { "0", "1", "2", "3", "4" };
        private readonly Dictionary<string, string[]> frames = new Dictionary<string, string[]>();
        private string Frame(string name, float part)
        {
            string[] all;
            if (!frames.TryGetValue(name, out all)) frames[name] = all = Array.ConvertAll(Turns, t => name + t);
            return all[Math.Max(0, Math.Min(4, (int)Math.Round(part * 4f)))];
        }

        /// <summary>A flat steel lever in its slot, x at its middle and y at the slot's foot.</summary>
        protected void Paddle(string kind, bool on, float x, float y, float w, float h, int does, int slot)
        {
            Pic(Frame(kind, (Ease(slot, on ? 1f : -1f, 0.34f) + 1f) / 2f), x, y);
            if (does != 0) Press(x - w / 2f - 8f, y - 13f, w + 16f, h + 26f, does);
        }

        /// <summary>The same lever under a hinged red cap: lift the cap, then throw it.</summary>
        protected void Capped(string kind, string cap, bool open, bool on, float x, float y, float w, float h, int lift, int does, int slot)
        {
            Paddle(kind, on, x, y, w, h, open ? does : 0, slot);
            Pic(Frame(cap, Ease(slot + 1, open ? 1f : 0f, 0.28f)), x, y);
            float wide = w + 18f, high = h + 28f;
            if (open) Press(x - wide / 2f, y + h + 10f, wide, 28f, lift); else Press(x - wide / 2f, y - 14f, wide, high, lift);
        }

        /// <summary>The needle of a meter whose face is on the panel already, and the glass over it. share: 0 to 1 across the scale.</summary>
        protected void Needle(float share, float x, float y, float w, float h, string glass, int slot)
        {
            float v = Ease(slot, Math.Max(-0.03f, Math.Min(1.04f, float.IsNaN(share) ? 0f : share)), 0.12f);
            double r = h * 0.78, span = Math.Min(1.02, Math.Asin(Math.Min(0.98, (w / 2.0 - 20.0) / r))), a = (v * 2.0 - 1.0) * span;
            float cx = x + w / 2f, cy = y - h * 0.03f, sin = (float)Math.Sin(a), cos = (float)Math.Cos(a), tip = (float)r - 1f, from = (y + 6f - cy) / cos;
            // From where it comes up past the edge of the face; its shadow lies a little down and to the right.
            float low = from + 3f / cos;
            Stroke(cx + 2f + sin * low, cy - 3f + cos * low, cx + 2f + sin * tip, cy - 3f + cos * tip, 2f, 0, 0, 0, 0.2f);
            Stroke(cx + sin * from, cy + cos * from, cx + sin * tip, cy + cos * tip, 1.7f, 0x15, 0x13, 0x0f, 1f);
            Pic(glass, x, y);
        }

        private void Stroke(float ax, float ay, float bx, float by, float width, byte r, byte g, byte b, float alpha)
        {
            FacePic p;
            if (!pics.TryGetValue("stroke", out p)) return;
            float dx = bx - ax, dy = by - ay, len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.01f) return;
            float sx = -dy / len * width * 0.8f, sy = dx / len * width * 0.8f;          // eight pixels wide, five of them full
            sink.Quad(bx + sx, by + sy, bx - sx, by - sy, ax - sx, ay - sy, ax + sx, ay + sy, p.X, p.Y, p.X + p.W, p.Y + p.H, r, g, b, alpha);
        }

        /// <summary>Number drums, the last places of them pale. A drum turns as the one to its right goes from 9 to 0.</summary>
        protected void Drums(double value, float x, float y, int digits, int places, float cw, float h, int slot)
        {
            double ten = Math.Pow(10.0, places), most = Math.Pow(10.0, digits) - 1.0, want = Math.Min(most, Math.Round(Math.Max(0.0, double.IsNaN(value) ? 0.0 : value) * ten));
            double v = Roll(slot, want), settled = Math.Abs(v - Math.Round(v)) < 0.02 ? Math.Round(v) : v;
            float roll = (float)(settled - Math.Floor(settled)), wide = cw * digits;
            FacePic shade; pics.TryGetValue("shade", out shade);
            for (int i = 0; i < digits; i++)
            {
                int d = (int)(Math.Floor(settled / Math.Pow(10.0, i)) % 10.0);
                FacePic p;
                if (!pics.TryGetValue(i < places ? "drumPale" : "drum", out p)) return;
                float l = x + wide - (i + 1) * cw + 0.7f, r = l + cw - 1.4f, cell = p.H / 11f, half = (cw - 1.4f) * cell / h / 2f, mid = p.X + p.W / 2f, top = p.Y + (d + roll) * cell;
                sink.Quad(l, y + h, r, y + h, r, y, l, y, mid - half, top, mid + half, top + cell, 255, 255, 255, 1f);
                if (shade != null) sink.Quad(l, y + h, r, y + h, r, y, l, y, shade.X, shade.Y, shade.X + shade.W, shade.Y + shade.H, 255, 255, 255, 1f);
                if (d != 9) roll = 0f;
            }
            if (places > 0) Pic("point", x + wide - places * cw, y + 3.5f);
        }

        private readonly Dictionary<int, double> rolled = new Dictionary<int, double>();
        private double Roll(int slot, double to)
        {
            double v;
            if (!rolled.TryGetValue(slot, out v) || Math.Abs(to - v) < 1e-4) v = to;
            else v += (to - v) * (1.0 - Math.Pow(1.0 - 0.13, step));
            return rolled[slot] = v;
        }
    }
}
