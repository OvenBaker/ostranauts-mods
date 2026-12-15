using System;
using UnityEngine;

namespace AdAspera.Torch
{
    /// <summary>What the tube's picture is laid down with: strokes and dots of one colour each. The game side turns them into a mesh; the preview rig into an image.</summary>
    internal interface ITubeSink
    {
        void Stroke(Vector2 from, Vector2 to, float width, Color32 color);
        void Dot(Vector2 centre, float radius, Color32 color);
    }

    /// <summary>
    /// The engineering screen's tube picture: the reactor as fitted, as amber line work the way a vector tube
    /// would draw it. Pellet hoppers on the left with their tracks, laser emitters over the chamber, the
    /// segmented liner inside its helium jacket, the throat, field coils and bell to the right, and the
    /// cryo pumps on their loop below. Each fitted part is drawn once; a failed one is hollow and crossed.
    ///
    /// Each feeder's cycle: a pellet runs to the focus, the lasers fire on it (and, when spare laser energy
    /// drives a second pulse, fire again on the same pellet a moment later), the chamber flashes, and one
    /// pulse leaves down the bell. Pellet rate sets the pace, thrust the length of the plume.
    ///
    /// The picture can be bowed, as a tube is by a strong field beside it: Gauss() sets it, Degauss() swings
    /// it back square. It is only the picture.
    ///
    /// Nothing here knows the game or how it is shown: it is handed numbers and a clock, and lays down
    /// strokes. The glow is not drawn here: it is the same strokes, blurred, by whoever shows them.
    /// </summary>
    internal sealed class TubeArt
    {
        public static readonly Color32 Bright = new Color32(255, 186, 60, 255);
        public static readonly Color32 Dim = new Color32(168, 112, 30, 255);
        // The faint ones are the bright colour laid thinly, not a dark colour laid solid: over another stroke's glow they add to it, where a dark line would cut across it.
        public static readonly Color32 Faint = new Color32(255, 186, 60, 84);
        public static readonly Color32 Grid = new Color32(255, 186, 60, 70);
        public static readonly Color32 Hot = new Color32(255, 238, 190, 255);

        private int lasersFitted, lasers, feedersFitted, feeders, pumpsFitted, pumps;
        private bool firing, late, trial;
        private double rate, plume, load;
        public double Phase;           // cycles turned, kept running so a change of rate does not jump the picture
        public double Flow;            // the coolant's travelling marks
        private float last = -1f;

        private float bias;            // how far the picture is bowed, 0 = square
        private float swingFrom, swingAt = -10f;
        public float Bow, Swell;       // this frame's
        public float Beam = 1f;        // the beam's brightness this frame: a tube never holds quite steady
        private Vector2 mid; private float halfW, halfH;
        private ITubeSink sink;

        public bool Trial { get { return trial; } }
        public bool Firing { get { return firing; } }

        /// <summary>
        /// rate: pellets a second from each feeder, as shown. plumeShare: thrust as a share of the most the
        /// plant can make. heatLoad: 1 = all the cooling carries. latePulse: a second pulse on each pellet.
        /// </summary>
        public void Show(int lasersFitted, int lasersWorking, int feedersFitted, int feedersWorking, int pumpsFitted, int pumpsWorking,
                         bool firing, double rate, double plumeShare, double heatLoad, bool latePulse, bool trial)
        {
            this.lasersFitted = Mathf.Clamp(lasersFitted, 0, 8); lasers = Mathf.Clamp(lasersWorking, 0, this.lasersFitted);
            this.feedersFitted = Mathf.Clamp(feedersFitted, 0, 8); feeders = Mathf.Clamp(feedersWorking, 0, this.feedersFitted);
            this.pumpsFitted = Mathf.Clamp(pumpsFitted, 0, 8); pumps = Mathf.Clamp(pumpsWorking, 0, this.pumpsFitted);
            this.firing = firing && lasers > 0 && feeders > 0 && rate > 0.0;
            this.rate = double.IsNaN(rate) ? 0.0 : Math.Max(0.0, Math.Min(rate, 4.0));
            plume = double.IsNaN(plumeShare) ? 0.0 : Math.Max(0.0, Math.Min(plumeShare, 1.0));
            load = double.IsNaN(heatLoad) ? 0.0 : Math.Max(0.0, heatLoad);
            late = latePulse; this.trial = trial;
        }

        /// <summary>Bows the picture (1) or leaves it square (0). No swing: it is simply how the tube is found.</summary>
        public void Gauss(float amount) { bias = Mathf.Clamp01(amount); swingAt = -10f; }

        /// <summary>The degauss button: the picture swells, swings the other way and settles square. False if it is already swinging.</summary>
        public bool Degauss(float now)
        {
            if (now - swingAt < SwingTime) return false;
            swingFrom = Mathf.Max(bias, 0.45f);                         // a clean tube still kicks
            bias = 0f; swingAt = now;
            return true;
        }

        private const float Linger = 0.14f;                             // seconds the phosphor takes to fade behind something moving
        private const float SwingTime = 2.4f;                           // the recording: a thump, then a hum dying over about two seconds

        /// <summary>Moves the picture on to this moment. Held, the cycle stands still (the game is paused), though a swing still plays out.</summary>
        public void Tick(float now, bool held)
        {
            float dt = last >= 0f ? Math.Max(0f, Math.Min(now - last, 0.25f)) : 0f;
            if (firing && !held) { Phase += dt * rate; Flow += dt * 0.6; }
            last = now;
            float t = now - swingAt;
            if (t >= 0f && t < SwingTime)
            {
                Bow = swingFrom * Mathf.Exp(-2.0f * t) * Mathf.Cos(2f * Mathf.PI * 2.6f * t);
                Swell = 0.05f * swingFrom * Mathf.Exp(-5f * t) * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 5f));
            }
            else { Bow = bias; Swell = 0f; }
            Beam = 0.92f + 0.08f * Mathf.PerlinNoise(now * 11f, 0.37f) - (firing ? 0.03f * Mathf.PerlinNoise(now * 40f, 7.1f) : 0f);
        }

        /// <summary>Where a point of the square picture lands on the bowed one.</summary>
        private Vector2 Bend(Vector2 p)
        {
            if (Bow == 0f && Swell == 0f) return p;
            float u = (p.x - mid.x) / halfW, v = (p.y - mid.y) / halfH;
            float b = Bow * 0.08f * halfH, hold = Mathf.Max(0f, 1f - v * v);
            float x = p.x + b * hold * (0.35f + 0.65f * Mathf.Max(0f, 1f - u * u));
            float y = p.y - b * 0.7f * u * hold;
            float taper = Mathf.Max(0f, 1f - Mathf.Max(u * u, v * v));          // the swell dies at the glass edge
            x += (x - mid.x) * Swell * taper; y += (y - mid.y) * Swell * taper;
            return new Vector2(x, y);
        }

        public void Draw(ITubeSink to, Rect r)
        {
            sink = to;
            float w = r.width, h = r.height;
            if (w < 10f || h < 10f) return;
            mid = r.center; halfW = w * 0.5f; halfH = h * 0.5f;
            float line = Mathf.Max(0.8f, h * 0.0031f);
            float left = r.xMin, right = r.xMax, top = r.yMax, bottom = r.yMin;

            // ---- a faint square grid, the dashed axis, a fine inset border
            // The graticule is dotted, as on the nav console's display: the same phosphor, laid a dot at a time, inside the border.
            float inset = h * 0.035f;
            float cell = h / 6f, pitch = h / 94f, dot = pitch * 0.36f;
            for (float x = mid.x - Mathf.Floor((mid.x - left) / cell) * cell; x < right - inset - 2f; x += cell)
                if (x > left + inset + 2f) for (float y = bottom + inset + pitch * 0.5f; y < top - inset - dot; y += pitch) Line(new Vector2(x, y), new Vector2(x, y + dot), line * 0.9f, Grid);
            for (float y = mid.y - Mathf.Floor((mid.y - bottom) / cell) * cell; y < top - inset - 2f; y += cell)
                if (y > bottom + inset + 2f) for (float x = left + inset + pitch * 0.5f; x < right - inset - dot; x += pitch) Line(new Vector2(x, y), new Vector2(x + dot, y), line * 0.9f, Grid);
            Vector2 b0 = new Vector2(left + inset, bottom + inset), b1 = new Vector2(left + inset, top - inset), b2 = new Vector2(right - inset, top - inset), b3 = new Vector2(right - inset, bottom + inset);
            Line(b0, b1, line * 0.7f, Dim); Line(b1, b2, line * 0.7f, Dim); Line(b2, b3, line * 0.7f, Dim); Line(b3, b0, line * 0.7f, Dim);

            Vector2 c = new Vector2(left + 0.40f * w, mid.y + 0.02f * h);          // the focus
            float rad = 0.17f * h, jacket = rad * 1.14f;
            for (float x = left + inset + 4f; x < right - inset - 10f; x += 16f) Line(new Vector2(x, c.y), new Vector2(x + 8f, c.y), line * 0.5f, Faint);

            Color32 on = firing ? Bright : Dim;

            // ---- chamber: the helium jacket, and inside it the liner in segments
            Ring(c, jacket, line, on, 44, 14f, 346f);
            for (int i = 0; i < 12; i++) Ring(c, rad, line * 1.5f, load > 1.0 + 1e-9 && firing ? Hot : on, 4, 18f + i * 27f + 3f, 18f + i * 27f + 24f);

            // ---- throat, bell and the field coils over and under it
            float throat = 0.035f * h, mouth = 0.125f * h;
            float x0 = c.x + jacket * Mathf.Cos(14f * Mathf.Deg2Rad), x1 = x0 + 0.045f * w, x2 = x1 + 0.22f * w;
            Line(new Vector2(x0, c.y + throat), new Vector2(x1, c.y + throat), line, on); Line(new Vector2(x0, c.y - throat), new Vector2(x1, c.y - throat), line, on);
            Line(new Vector2(x1, c.y + throat), new Vector2(x2, c.y + mouth), line, on); Line(new Vector2(x1, c.y - throat), new Vector2(x2, c.y - mouth), line, on);
            Line(new Vector2(x2, c.y + mouth), new Vector2(x2, c.y + mouth * 0.25f), line, on); Line(new Vector2(x2, c.y - mouth), new Vector2(x2, c.y - mouth * 0.25f), line, on);
            for (int i = 0; i < 3; i++)
            {
                float cx = x1 + 0.035f * w + i * 0.075f * w;
                Crossed(new Vector2(cx, c.y + mouth + 0.075f * h), 0.052f * w, 0.075f * h, line, firing ? Bright : Dim);
                Crossed(new Vector2(cx, c.y - mouth - 0.075f * h), 0.052f * w, 0.075f * h, line, firing ? Bright : Dim);
            }

            // ---- pellet hoppers and their tracks, on the left
            float fgap = Mathf.Min(0.27f * h, 0.74f * h / Mathf.Max(1, feedersFitted));
            float hs = Mathf.Min(0.085f * h, fgap * 0.40f);
            float hx = left + 0.115f * w;
            for (int i = 0; i < feedersFitted; i++)
            {
                bool works = i < feeders;
                Vector2 at = new Vector2(hx, c.y - (i - (feedersFitted - 1) * 0.5f) * fgap);
                Hopper(at, hs, line, works ? on : Faint, works, works && firing);
                Vector2 a, k, e; Track(c, jacket, at, hs, i, out a, out k, out e);
                Line(a, k, line * 0.8f, works ? Dim : Faint); Line(k, e, line * 0.8f, works ? Dim : Faint);
            }

            // ---- laser emitters, over the chamber
            for (int i = 0; i < lasersFitted; i++)
            {
                bool works = i < lasers;
                Vector2 at = LaserAt(c, rad, i, lasersFitted);
                float size = Mathf.Clamp(4.5f / Mathf.Max(1, lasersFitted), 0.55f, 1f);
                Emitter(at, c, 0.055f * h * size, 0.085f * h * size, line, works ? on : Faint, works);
                if (works) Line(Toward(at, c, (at - c).magnitude - 0.06f * h), Toward(at, c, jacket), line * 0.5f, Faint);
            }

            // ---- the helium circuit: jacket, down the left riser, the return header, up through each pump, the supply header, back to the jacket
            float y1 = c.y - jacket - 0.055f * h, y2 = y1 - 0.15f * h;
            float pgap = Mathf.Min(0.09f * w, 0.42f * w / Mathf.Max(1, pumpsFitted));
            // Pumps stand either side of the supply stub; an odd one out goes to the right, so none sits under the stub.
            float pfirst = c.x - (pumpsFitted - 1) * pgap * 0.5f + (pumpsFitted % 2 == 1 ? pgap * 0.5f : 0f);
            float xl = Mathf.Min(c.x - 0.07f * w, pfirst - 0.035f * w), xr = Mathf.Max(c.x + 0.035f * w, pfirst + (pumpsFitted - 1) * pgap + 0.035f * w);
            Color32 pipe = pumps > 0 ? Dim : Faint;
            Vector2 tap = c + Polar(jacket, 236f);
            Line(tap, new Vector2(xl, tap.y), line * 0.8f, pipe); Line(new Vector2(xl, tap.y), new Vector2(xl, y2), line * 0.8f, pipe);
            Line(new Vector2(xl, y2), new Vector2(xr, y2), line * 0.8f, pipe);
            Line(new Vector2(xr, y2), new Vector2(xr, y1), line * 0.8f, pipe);
            Line(new Vector2(xl + 0.02f * w, y1), new Vector2(xr, y1), line * 0.8f, pipe);
            Line(new Vector2(c.x, y1), new Vector2(c.x, c.y - jacket), line * 0.8f, pipe);
            float pr = 0.047f * h;
            bool circulating = firing && pumps > 0;
            for (int i = 0; i < pumpsFitted; i++)
            {
                bool works = i < pumps;
                Vector2 at = new Vector2(pfirst + i * pgap, (y1 + y2) * 0.5f);
                Line(new Vector2(at.x, y2), new Vector2(at.x, at.y - pr), line * 0.8f, works ? Dim : Faint);
                Line(new Vector2(at.x, at.y + pr), new Vector2(at.x, y1), line * 0.8f, works ? Dim : Faint);
                Ring(at, pr, line, works ? on : Faint, 18, 0f, 360f);
                if (works) for (int k = 0; k < 3; k++) Line(at + Polar(pr * 0.62f, k * 60f), at - Polar(pr * 0.62f, k * 60f), line * 0.7f, on);
                else { Line(at + Polar(pr * 1.3f, 45f), at - Polar(pr * 1.3f, 45f), line, Dim); Line(at + Polar(pr * 1.3f, 135f), at - Polar(pr * 1.3f, 135f), line, Dim); }
                if (works && circulating)
                {
                    float f = (float)((Flow + i * 0.37) % 1.0);
                    Disc(new Vector2(at.x, Mathf.Lerp(y2, y1, f)), line * 1.5f, Hot, 6);
                }
            }
            if (circulating)
            {
                float f = (float)(Flow % 1.0);
                Disc(new Vector2(xl, Mathf.Lerp(tap.y, y2, f)), line * 1.5f, Hot, 6);
                Disc(new Vector2(c.x, Mathf.Lerp(y1, c.y - jacket, f)), line * 1.5f, Hot, 6);
            }

            // ---- the boxed SIM mark's box; the word is a label laid over it
            if (trial)
            {
                Vector2 s0 = new Vector2(left + 0.885f * w, top - 0.20f * h), s2 = new Vector2(left + 0.965f * w, top - 0.085f * h);
                Vector2 s1 = new Vector2(s0.x, s2.y), s3 = new Vector2(s2.x, s0.y);
                Line(s0, s1, line, Bright); Line(s1, s2, line, Bright); Line(s2, s3, line, Bright); Line(s3, s0, line, Bright);
            }

            if (!firing) return;

            // ---- the cycle, once per working feeder, each a step behind the last
            float far = right - inset - 0.02f * w;
            float reach = (far - x2) * Mathf.Lerp(0.12f, 1f, (float)plume);
            Line(new Vector2(x2, c.y), new Vector2(x2 + reach, c.y), line * 1.2f, Bright);
            for (int i = 0; i < feeders; i++)
            {
                float p = (float)((Phase + i / (double)feeders) % 1.0);
                Vector2 at = new Vector2(hx, c.y - (i - (feedersFitted - 1) * 0.5f) * fgap);
                Vector2 a, k, e; Track(c, jacket, at, hs, i, out a, out k, out e);
                if (p < 0.45f)
                {
                    // The pellet: along the track, through the wall, to the focus.
                    float f = p / 0.45f;
                    float l1 = (k - a).magnitude, l2 = (e - k).magnitude, l3 = (c - e).magnitude, d = f * (l1 + l2 + l3);
                    Vector2 at2 = d < l1 ? Vector2.Lerp(a, k, d / l1) : (d < l1 + l2 ? Vector2.Lerp(k, e, (d - l1) / Mathf.Max(0.01f, l2)) : Vector2.Lerp(e, c, (d - l1 - l2) / Mathf.Max(0.01f, l3)));
                    // The phosphor it has just crossed is still fading: a short tail behind it.
                    float tail = Mathf.Clamp((float)rate * Linger / 0.45f, 0.01f, 0.25f) * (l1 + l2 + l3);
                    Vector2 behind = at2;
                    for (int n = 1; n <= 6; n++)
                    {
                        float back = Mathf.Max(0f, d - tail * n / 6f);
                        Vector2 was = back < l1 ? Vector2.Lerp(a, k, back / l1) : (back < l1 + l2 ? Vector2.Lerp(k, e, (back - l1) / Mathf.Max(0.01f, l2)) : Vector2.Lerp(e, c, (back - l1 - l2) / Mathf.Max(0.01f, l3)));
                        Line(behind, was, line * 1.6f, Fade(Bright, 0.75f * (1f - n / 7f) * (1f - n / 7f)), false);
                        behind = was;
                    }
                    Disc(at2, line * 2.1f, Hot, 8);
                }
                float blink = Mathf.Clamp((float)rate * 0.11f, 0.02f, 0.11f);      // a flash is brief however slowly the pellets come
                bool first = p >= 0.45f && p < 0.45f + blink, second = late && p >= 0.45f + blink * 1.7f && p < 0.45f + blink * 2.6f;
                if (first || second)
                {
                    for (int n = 0; n < lasers; n++) Line(LaserAt(c, rad, n, lasersFitted), c, line * (second ? 1.5f : 1.1f), Hot);
                    Disc(c, line * (second ? 3.2f : 2.4f), Hot, 10);
                }
                else
                {
                    // After the flash the beam paths fade over a moment; they do not simply go out.
                    float since = p - (0.45f + blink * (late ? 2.6f : 1f)), fade = Mathf.Clamp((float)rate * Linger * 1.6f, 0.02f, 0.3f);
                    if (since >= 0f && since < fade)
                    {
                        float left2 = 1f - since / fade;
                        for (int n = 0; n < lasers; n++) Line(LaserAt(c, rad, n, lasersFitted), c, line, Fade(Bright, 0.8f * left2 * left2), false);
                    }
                }
                float ring = Mathf.Clamp((float)rate * 0.5f, 0.06f, 0.5f);
                if (p >= 0.45f && p < 0.45f + ring)
                {
                    // The burning pellet's trace, widening. A second pulse lifts it again partway out.
                    float f = (p - 0.45f) / ring;
                    bool lifted = late && p >= 0.45f + blink * 1.7f;
                    float glow = 1f - f; if (lifted) glow = Mathf.Min(1f, glow + 0.45f);
                    Ring(c, Mathf.Max(line * 2f, rad * 0.9f * f), line * Mathf.Lerp(2.2f, 1f, f), Fade(lifted ? Hot : Bright, glow), 28, 0f, 360f);
                }
                // The pulse it sent out, down the bell through the following cycle.
                float q = (p + 0.5f) % 1f;
                float px = x1 + (x2 + reach - x1) * q;
                float spread = px < x2 ? Mathf.Lerp(throat, mouth, (px - x1) / (x2 - x1)) * 0.82f : mouth * 0.82f * Mathf.Max(0.15f, 1f - (px - x2) / Mathf.Max(1f, reach) * 0.6f);
                // Where the pulse has just been, the phosphor is still fading: a smear behind it, laid in thin slices so it fades evenly.
                float smear = Mathf.Clamp((float)rate * Linger * 0.5f, 0.01f, 0.12f);
                for (int n = 10; n >= 1; n--)
                {
                    float q1 = Mathf.Max(0f, q - smear * n / 10f), q0 = Mathf.Max(0f, q - smear * (n - 1) / 10f);
                    if (q0 - q1 < 0.0005f) continue;
                    float xa = x1 + (x2 + reach - x1) * q1, xb = x1 + (x2 + reach - x1) * q0, xm = (xa + xb) * 0.5f;
                    float sm = xm < x2 ? Mathf.Lerp(throat, mouth, (xm - x1) / (x2 - x1)) * 0.82f : mouth * 0.82f * Mathf.Max(0.15f, 1f - (xm - x2) / Mathf.Max(1f, reach) * 0.6f);
                    Line(new Vector2(xa, c.y), new Vector2(xb, c.y), sm * 2f, Fade(Bright, (1f - q * 0.85f) * 0.28f * (1f - (n - 0.5f) / 10f) * (1f - (n - 0.5f) / 10f)), false);
                }
                Line(new Vector2(px, c.y + spread), new Vector2(px, c.y - spread), line * Mathf.Lerp(2.4f, 1f, q), Fade(Hot, 1f - q * 0.85f));
            }
        }

        /// <summary>Emitters stand in a fan over the chamber, clear of the tracks to the left and the coils to the right.</summary>
        private static Vector2 LaserAt(Vector2 c, float rad, int i, int count)
        {
            float step = count <= 1 ? 0f : Mathf.Min(40f, 108f / (count - 1));
            float a = 99f + ((count - 1) * 0.5f - i) * step;
            return c + Polar(rad * 1.95f, a);
        }

        /// <summary>A feeder's track: out of the hopper's foot, level, then in to the chamber wall.</summary>
        private void Track(Vector2 c, float jacket, Vector2 hopper, float hs, int i, out Vector2 a, out Vector2 k, out Vector2 e)
        {
            float off = ((feedersFitted - 1) * 0.5f - i) * Mathf.Min(26f, 64f / Mathf.Max(1, feedersFitted - 1));
            e = c + Polar(jacket, 180f - off);
            a = hopper + new Vector2(hs * 0.9f, -hs * 0.75f);
            k = new Vector2(c.x - jacket * 1.9f, a.y);
            if (k.x < a.x + 4f) k.x = a.x + 4f;
        }

        private void Hopper(Vector2 at, float s, float line, Color32 color, bool works, bool fed)
        {
            Vector2 a = at + new Vector2(-s * 1.1f, s), b = at + new Vector2(s * 1.1f, s), cc = at + new Vector2(s * 0.9f, -s * 0.2f), d = at + new Vector2(s * 0.25f, -s), e = at + new Vector2(-s * 0.25f, -s), f = at + new Vector2(-s * 0.9f, -s * 0.2f);
            Line(a, b, line, color); Line(b, cc, line, color); Line(cc, d, line, color); Line(d, e, line, color); Line(e, f, line, color); Line(f, a, line, color);
            Line(d, at + new Vector2(s * 0.9f, -s * 0.75f), line * 0.8f, color);
            if (works)
            {
                for (int row = 0; row < 3; row++) for (int n = 0; n <= 2 - row; n++)
                    Disc(at + new Vector2((n - (2 - row) * 0.5f) * s * 0.42f, s * 0.35f - row * s * 0.36f), line * 0.9f, fed ? Bright : Dim, 5);
            }
            else { Line(a, d, line, Dim); Line(b, e, line, Dim); }
        }

        /// <summary>An emitter: a box turned to face the focus, with a short barrel. Failed, it is hollow and crossed.</summary>
        private void Emitter(Vector2 at, Vector2 toward, float width, float length, float line, Color32 color, bool works)
        {
            Vector2 dir = (toward - at).normalized, side = new Vector2(-dir.y, dir.x);
            Vector2 a = at - dir * length * 0.5f - side * width * 0.5f, b = at - dir * length * 0.5f + side * width * 0.5f, cc = at + dir * length * 0.5f + side * width * 0.5f, d = at + dir * length * 0.5f - side * width * 0.5f;
            Line(a, b, line, color); Line(b, cc, line, color); Line(cc, d, line, color); Line(d, a, line, color);
            if (works)
            {
                Vector2 n0 = at + dir * length * 0.5f, n1 = at + dir * length * 0.85f;
                Line(n0 - side * width * 0.22f, n1 - side * width * 0.22f, line, color); Line(n0 + side * width * 0.22f, n1 + side * width * 0.22f, line, color);
                Line(n1 - side * width * 0.22f, n1 + side * width * 0.22f, line, color);
            }
            else { Line(a, cc, line, Dim); Line(b, d, line, Dim); }
        }

        private void Crossed(Vector2 centre, float width, float height, float line, Color32 color)
        {
            float x = width * 0.5f, y = height * 0.5f;
            Vector2 a = centre + new Vector2(-x, -y), b = centre + new Vector2(-x, y), cc = centre + new Vector2(x, y), d = centre + new Vector2(x, -y);
            Line(a, b, line, color); Line(b, cc, line, color); Line(cc, d, line, color); Line(d, a, line, color);
            Line(a, cc, line * 0.8f, color); Line(b, d, line * 0.8f, color);
        }

        // ---------------------------------------------------------------- drawing

        private static Vector2 Polar(float radius, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius);
        }

        /// <summary>The point short of "to" by "stop", coming from "from".</summary>
        private static Vector2 Toward(Vector2 from, Vector2 to, float stop)
        {
            Vector2 d = to - from;
            float len = d.magnitude;
            return len <= stop ? from : from + d * ((len - stop) / len);
        }

        private static Color32 Fade(Color32 c, float alpha)
        {
            return new Color32(c.r, c.g, c.b, (byte)Mathf.Clamp(Mathf.RoundToInt(255f * alpha), 0, 255));
        }

        /// <summary>The colour as the beam lays it down this frame.</summary>
        private Color32 Lit(Color32 c)
        {
            return new Color32((byte)(c.r * Beam), (byte)(c.g * Beam), (byte)(c.b * Beam), c.a);
        }

        /// <summary>
        /// A stroke, as a beam lays it: round at its ends, and a little hotter there, where the beam stops to turn.
        /// On a bowed picture it is laid in short pieces so that it bends. "ends" off is for a piece of a longer
        /// curve, or a stroke too faint to have them.
        /// </summary>
        private void Line(Vector2 a, Vector2 b, float width, Color32 color, bool ends = true)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            bool bent = Bow != 0f || Swell != 0f;
            int pieces = bent ? Mathf.Clamp(Mathf.CeilToInt(len / (halfH * 0.16f)), 1, 40) : 1;
            Color32 lit = Lit(color);
            Vector2 first = bent ? Bend(a) : a, from = first;
            for (int i = 1; i <= pieces; i++)
            {
                Vector2 to = i == pieces ? b : a + d * (i / (float)pieces);
                if (bent) to = Bend(to);
                sink.Stroke(from, to, width, lit);
                from = to;
            }
            if (!ends || color.a < 255) return;
            sink.Dot(first, width * 0.5f, lit); sink.Dot(from, width * 0.5f, lit);
            if (color.r < 200) return;                       // only a bright stroke shows where the beam dwelt
            Color32 dwell = Lit(new Color32(Hot.r, Hot.g, Hot.b, 150));
            sink.Dot(first, width * 0.62f, dwell); sink.Dot(from, width * 0.62f, dwell);
        }

        private void Ring(Vector2 centre, float radius, float width, Color32 color, int steps, float fromDeg, float toDeg)
        {
            Vector2 before = centre + Polar(radius, fromDeg);
            for (int i = 1; i <= steps; i++)
            {
                Vector2 at = centre + Polar(radius, Mathf.Lerp(fromDeg, toDeg, i / (float)steps));
                Line(before, at, width, color, false);
                if (color.a == 255 && i < steps) sink.Dot(Bend(at), width * 0.5f, Lit(color));       // keeps the curve whole where its pieces meet
                before = at;
            }
            if (color.a < 255 || Mathf.Abs(toDeg - fromDeg) >= 359.9f) return;
            // An arc has ends like any stroke.
            Color32 lit = Lit(color);
            Vector2 p0 = Bend(centre + Polar(radius, fromDeg)), p1 = Bend(centre + Polar(radius, toDeg));
            sink.Dot(p0, width * 0.5f, lit); sink.Dot(p1, width * 0.5f, lit);
            if (color.r < 200) return;
            Color32 dwell = Lit(new Color32(Hot.r, Hot.g, Hot.b, 150));
            sink.Dot(p0, width * 0.62f, dwell); sink.Dot(p1, width * 0.62f, dwell);
        }

        private void Disc(Vector2 centre, float radius, Color32 color, int steps)
        {
            sink.Dot(Bend(centre), radius, Lit(color));
        }
    }
}
