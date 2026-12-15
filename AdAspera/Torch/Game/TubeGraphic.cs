using System;
using UnityEngine;
using UnityEngine.UI;

namespace AdAspera.Torch
{
    /// <summary>
    /// The engineering screen's tube: the reactor as fitted, drawn as amber line work the way a vector tube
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
    /// All quads in one mesh, rebuilt each frame while on screen. Nothing here reads the game.
    /// </summary>
    internal sealed class TubeGraphic : MaskableGraphic
    {
        private static readonly Color32 Bright = new Color32(255, 186, 60, 255);
        private static readonly Color32 Dim = new Color32(168, 112, 30, 255);
        private static readonly Color32 Faint = new Color32(84, 56, 16, 255);
        private static readonly Color32 Grid = new Color32(40, 27, 9, 255);
        private static readonly Color32 Hot = new Color32(255, 238, 190, 255);

        private int lasersFitted, lasers, feedersFitted, feeders, pumpsFitted, pumps;
        private bool firing, late, trial;
        private double rate, plume, load;
        private double phase;          // cycles turned, kept running so a change of rate does not jump the picture
        private double flow;           // the coolant's travelling marks
        private float last = -1f;

        private float bias;            // how far the picture is bowed, 0 = square
        private float swingFrom, swingAt = -10f;
        private float bow, swell;      // this frame's
        private float beam = 1f;       // the beam's brightness this frame: a tube never holds quite steady
        private Vector2 mid; private float halfW, halfH;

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

        /// <summary>The degauss button: the picture swells, swings the other way and settles square.</summary>
        public bool Degauss()
        {
            if (Time.unscaledTime - swingAt < SwingTime) return false;  // already swinging
            swingFrom = Mathf.Max(bias, 0.45f);                         // a clean tube still kicks
            bias = 0f; swingAt = Time.unscaledTime;
            return true;
        }

        private const float SwingTime = 2.4f;                           // the recording: a thump, then a hum dying over about two seconds

        private void Update()
        {
            // The running plant's picture keeps the game's time, so it stops when the game is paused. A trial is only a picture, and runs regardless.
            float now = Time.unscaledTime;
            bool held = !trial && CrewSim.Paused;
            float dt = last >= 0f ? Math.Max(0f, Math.Min(now - last, 0.25f)) : 0f;
            if (firing && !held) { phase += dt * rate; flow += dt * 0.6; }
            last = now;
            float t = now - swingAt;
            if (t >= 0f && t < SwingTime)
            {
                bow = swingFrom * Mathf.Exp(-2.0f * t) * Mathf.Cos(2f * Mathf.PI * 2.6f * t);
                swell = 0.05f * swingFrom * Mathf.Exp(-5f * t) * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 5f));
            }
            else { bow = bias; swell = 0f; }
            try { glow = Plugin.TubeGlow.Value; } catch (Exception) { glow = 1f; }
            beam = 0.90f + 0.10f * Mathf.PerlinNoise(now * 11f, 0.37f) - (firing ? 0.03f * Mathf.PerlinNoise(now * 40f, 7.1f) : 0f);
            SetVerticesDirty();
        }

        /// <summary>Where a point of the square picture lands on the bowed one.</summary>
        private Vector2 Bend(Vector2 p)
        {
            if (bow == 0f && swell == 0f) return p;
            float u = (p.x - mid.x) / halfW, v = (p.y - mid.y) / halfH;
            float b = bow * 0.10f * halfH, hold = Mathf.Max(0f, 1f - v * v);
            float x = p.x + b * hold * (0.35f + 0.65f * Mathf.Max(0f, 1f - u * u));
            float y = p.y - b * 0.7f * u * hold;
            float taper = Mathf.Max(0f, 1f - Mathf.Max(u * u, v * v));          // the swell dies at the glass edge
            x += (x - mid.x) * swell * taper; y += (y - mid.y) * swell * taper;
            return new Vector2(x, y);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            float w = r.width, h = r.height;
            if (w < 10f || h < 10f) return;
            mid = r.center; halfW = w * 0.5f; halfH = h * 0.5f;
            float line = Mathf.Max(1.2f, h * 0.0042f);
            float left = r.xMin, right = r.xMax, top = r.yMax, bottom = r.yMin;

            // ---- the glass itself: lit phosphor spills a little light into it, most where the picture is
            Wash(vh, new Vector2(left + 0.46f * w, mid.y), w * 0.42f, h * 0.48f, new Color32(255, 140, 30, (byte)Mathf.Clamp((firing ? 22f : 13f) * glow, 0f, 80f)));

            // ---- a faint square grid, the dashed axis, a fine inset border
            float cell = h / 10f;
            for (float x = mid.x - Mathf.Floor((mid.x - left) / cell) * cell; x < right; x += cell) if (x > left + 2f) Line(vh, new Vector2(x, bottom), new Vector2(x, top), line * 0.5f, Grid);
            for (float y = bottom + cell; y < top - 1f; y += cell) Line(vh, new Vector2(left, y), new Vector2(right, y), line * 0.5f, Grid);
            float inset = h * 0.035f;
            Vector2 b0 = new Vector2(left + inset, bottom + inset), b1 = new Vector2(left + inset, top - inset), b2 = new Vector2(right - inset, top - inset), b3 = new Vector2(right - inset, bottom + inset);
            Line(vh, b0, b1, line * 0.7f, Dim); Line(vh, b1, b2, line * 0.7f, Dim); Line(vh, b2, b3, line * 0.7f, Dim); Line(vh, b3, b0, line * 0.7f, Dim);

            Vector2 c = new Vector2(left + 0.40f * w, mid.y + 0.02f * h);          // the focus
            float rad = 0.17f * h, jacket = rad * 1.14f;
            for (float x = left + inset + 4f; x < right - inset - 10f; x += 16f) Line(vh, new Vector2(x, c.y), new Vector2(x + 8f, c.y), line * 0.5f, Faint);

            Color32 on = firing ? Bright : Dim;

            // ---- chamber: the helium jacket, and inside it the liner in segments
            Ring(vh, c, jacket, line, on, 44, 14f, 346f);
            for (int i = 0; i < 12; i++) Ring(vh, c, rad, line * 1.5f, load > 1.0 + 1e-9 && firing ? Hot : on, 4, 18f + i * 27f + 3f, 18f + i * 27f + 24f);

            // ---- throat, bell and the field coils over and under it
            float throat = 0.035f * h, mouth = 0.125f * h;
            float x0 = c.x + jacket * Mathf.Cos(14f * Mathf.Deg2Rad), x1 = x0 + 0.045f * w, x2 = x1 + 0.22f * w;
            Line(vh, new Vector2(x0, c.y + throat), new Vector2(x1, c.y + throat), line, on); Line(vh, new Vector2(x0, c.y - throat), new Vector2(x1, c.y - throat), line, on);
            Line(vh, new Vector2(x1, c.y + throat), new Vector2(x2, c.y + mouth), line, on); Line(vh, new Vector2(x1, c.y - throat), new Vector2(x2, c.y - mouth), line, on);
            Line(vh, new Vector2(x2, c.y + mouth), new Vector2(x2, c.y + mouth * 0.25f), line, on); Line(vh, new Vector2(x2, c.y - mouth), new Vector2(x2, c.y - mouth * 0.25f), line, on);
            for (int i = 0; i < 3; i++)
            {
                float cx = x1 + 0.035f * w + i * 0.075f * w;
                Crossed(vh, new Vector2(cx, c.y + mouth + 0.075f * h), 0.052f * w, 0.075f * h, line, firing ? Bright : Dim);
                Crossed(vh, new Vector2(cx, c.y - mouth - 0.075f * h), 0.052f * w, 0.075f * h, line, firing ? Bright : Dim);
            }

            // ---- pellet hoppers and their tracks, on the left
            float fgap = Mathf.Min(0.27f * h, 0.74f * h / Mathf.Max(1, feedersFitted));
            float hs = Mathf.Min(0.085f * h, fgap * 0.40f);
            float hx = left + 0.115f * w;
            for (int i = 0; i < feedersFitted; i++)
            {
                bool works = i < feeders;
                Vector2 at = new Vector2(hx, c.y - (i - (feedersFitted - 1) * 0.5f) * fgap);
                Hopper(vh, at, hs, line, works ? on : Faint, works, works && firing);
                Vector2 a, k, e; Track(c, jacket, at, hs, i, out a, out k, out e);
                Line(vh, a, k, line * 0.8f, works ? Dim : Faint); Line(vh, k, e, line * 0.8f, works ? Dim : Faint);
            }

            // ---- laser emitters, over the chamber
            for (int i = 0; i < lasersFitted; i++)
            {
                bool works = i < lasers;
                Vector2 at = LaserAt(c, rad, i, lasersFitted);
                Emitter(vh, at, c, 0.055f * h, 0.085f * h, line, works ? on : Faint, works);
                if (works) Line(vh, Toward(at, c, (at - c).magnitude - 0.06f * h), Toward(at, c, jacket), line * 0.5f, Faint);
            }

            // ---- the helium circuit: jacket, down the left riser, the return header, up through each pump, the supply header, back to the jacket
            float y1 = c.y - jacket - 0.055f * h, y2 = y1 - 0.15f * h;
            float pgap = Mathf.Min(0.09f * w, 0.42f * w / Mathf.Max(1, pumpsFitted));
            float span = Mathf.Max(0.07f * w, (pumpsFitted - 1) * pgap * 0.5f + 0.03f * w);
            float xl = c.x - span, xr = c.x + span;
            Color32 pipe = pumps > 0 ? Dim : Faint;
            Vector2 tap = c + Polar(jacket, 236f);
            Line(vh, tap, new Vector2(xl, tap.y), line * 0.8f, pipe); Line(vh, new Vector2(xl, tap.y), new Vector2(xl, y2), line * 0.8f, pipe);
            Line(vh, new Vector2(xl, y2), new Vector2(xr, y2), line * 0.8f, pipe);
            Line(vh, new Vector2(xr, y2), new Vector2(xr, y1), line * 0.8f, pipe);
            Line(vh, new Vector2(xl + 0.02f * w, y1), new Vector2(xr, y1), line * 0.8f, pipe);
            Line(vh, new Vector2(c.x, y1), new Vector2(c.x, c.y - jacket), line * 0.8f, pipe);
            float pr = 0.047f * h;
            bool circulating = firing && pumps > 0;
            for (int i = 0; i < pumpsFitted; i++)
            {
                bool works = i < pumps;
                Vector2 at = new Vector2(c.x + (i - (pumpsFitted - 1) * 0.5f) * pgap + (pumpsFitted % 2 == 1 ? 0.03f * w : 0f), (y1 + y2) * 0.5f);
                Line(vh, new Vector2(at.x, y2), new Vector2(at.x, at.y - pr), line * 0.8f, works ? Dim : Faint);
                Line(vh, new Vector2(at.x, at.y + pr), new Vector2(at.x, y1), line * 0.8f, works ? Dim : Faint);
                Ring(vh, at, pr, line, works ? on : Faint, 18, 0f, 360f);
                if (works) for (int k = 0; k < 3; k++) Line(vh, at + Polar(pr * 0.62f, k * 60f), at - Polar(pr * 0.62f, k * 60f), line * 0.7f, on);
                else { Line(vh, at + Polar(pr * 1.3f, 45f), at - Polar(pr * 1.3f, 45f), line, Dim); Line(vh, at + Polar(pr * 1.3f, 135f), at - Polar(pr * 1.3f, 135f), line, Dim); }
                if (works && circulating)
                {
                    float f = (float)((flow + i * 0.37) % 1.0);
                    Disc(vh, new Vector2(at.x, Mathf.Lerp(y2, y1, f)), line * 1.5f, Hot, 6);
                }
            }
            if (circulating)
            {
                float f = (float)(flow % 1.0);
                Disc(vh, new Vector2(xl, Mathf.Lerp(tap.y, y2, f)), line * 1.5f, Hot, 6);
                Disc(vh, new Vector2(c.x, Mathf.Lerp(y1, c.y - jacket, f)), line * 1.5f, Hot, 6);
            }

            // ---- the boxed SIM mark's box; the word is a label laid over it
            if (trial)
            {
                Vector2 s0 = new Vector2(left + 0.035f * w, top - 0.20f * h), s2 = new Vector2(left + 0.115f * w, top - 0.085f * h);
                Vector2 s1 = new Vector2(s0.x, s2.y), s3 = new Vector2(s2.x, s0.y);
                Line(vh, s0, s1, line, Bright); Line(vh, s1, s2, line, Bright); Line(vh, s2, s3, line, Bright); Line(vh, s3, s0, line, Bright);
            }

            if (!firing) return;

            // ---- the cycle, once per working feeder, each a step behind the last
            float far = right - inset - 0.02f * w;
            float reach = (far - x2) * Mathf.Lerp(0.12f, 1f, (float)plume);
            Line(vh, new Vector2(x2, c.y), new Vector2(x2 + reach, c.y), line * 1.2f, Bright);
            for (int i = 0; i < feeders; i++)
            {
                float p = (float)((phase + i / (double)feeders) % 1.0);
                Vector2 at = new Vector2(hx, c.y - (i - (feedersFitted - 1) * 0.5f) * fgap);
                Vector2 a, k, e; Track(c, jacket, at, hs, i, out a, out k, out e);
                if (p < 0.45f)
                {
                    // The pellet: along the track, through the wall, to the focus.
                    float f = p / 0.45f;
                    float l1 = (k - a).magnitude, l2 = (e - k).magnitude, l3 = (c - e).magnitude, d = f * (l1 + l2 + l3);
                    Vector2 at2 = d < l1 ? Vector2.Lerp(a, k, d / l1) : (d < l1 + l2 ? Vector2.Lerp(k, e, (d - l1) / Mathf.Max(0.01f, l2)) : Vector2.Lerp(e, c, (d - l1 - l2) / Mathf.Max(0.01f, l3)));
                    Disc(vh, at2, line * 2.1f, Hot, 8);
                }
                float blink = Mathf.Clamp((float)rate * 0.11f, 0.02f, 0.11f);      // a flash is brief however slowly the pellets come
                bool first = p >= 0.45f && p < 0.45f + blink, second = late && p >= 0.45f + blink * 1.7f && p < 0.45f + blink * 2.6f;
                if (first || second)
                {
                    for (int n = 0; n < lasers; n++) Line(vh, LaserAt(c, rad, n, lasersFitted), c, line * (second ? 1.5f : 1.1f), Hot);
                    Disc(vh, c, line * (second ? 3.2f : 2.4f), Hot, 10);
                }
                float ring = Mathf.Clamp((float)rate * 0.5f, 0.06f, 0.5f);
                if (p >= 0.45f && p < 0.45f + ring)
                {
                    // The burning pellet's trace, widening. A second pulse lifts it again partway out.
                    float f = (p - 0.45f) / ring;
                    bool lifted = late && p >= 0.45f + blink * 1.7f;
                    float glow = 1f - f; if (lifted) glow = Mathf.Min(1f, glow + 0.45f);
                    Ring(vh, c, Mathf.Max(line * 2f, rad * 0.9f * f), line * Mathf.Lerp(2.2f, 1f, f), Fade(lifted ? Hot : Bright, glow), 28, 0f, 360f);
                }
                // The pulse it sent out, down the bell through the following cycle.
                float q = (p + 0.5f) % 1f;
                float px = x1 + (x2 + reach - x1) * q;
                float spread = px < x2 ? Mathf.Lerp(throat, mouth, (px - x1) / (x2 - x1)) * 0.82f : mouth * 0.82f * Mathf.Max(0.15f, 1f - (px - x2) / Mathf.Max(1f, reach) * 0.6f);
                Line(vh, new Vector2(px, c.y + spread), new Vector2(px, c.y - spread), line * Mathf.Lerp(2.4f, 1f, q), Fade(Hot, 1f - q * 0.85f));
            }
        }

        /// <summary>Emitters stand in a fan over the chamber, clear of the tracks to the left and the coils to the right.</summary>
        private static Vector2 LaserAt(Vector2 c, float rad, int i, int count)
        {
            float step = count <= 1 ? 0f : Mathf.Min(40f, 104f / (count - 1));
            float a = 94f + ((count - 1) * 0.5f - i) * step;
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

        private void Hopper(VertexHelper vh, Vector2 at, float s, float line, Color32 color, bool works, bool fed)
        {
            Vector2 a = at + new Vector2(-s * 1.1f, s), b = at + new Vector2(s * 1.1f, s), cc = at + new Vector2(s * 0.9f, -s * 0.2f), d = at + new Vector2(s * 0.25f, -s), e = at + new Vector2(-s * 0.25f, -s), f = at + new Vector2(-s * 0.9f, -s * 0.2f);
            Line(vh, a, b, line, color); Line(vh, b, cc, line, color); Line(vh, cc, d, line, color); Line(vh, d, e, line, color); Line(vh, e, f, line, color); Line(vh, f, a, line, color);
            Line(vh, d, at + new Vector2(s * 0.9f, -s * 0.75f), line * 0.8f, color);
            if (works)
            {
                for (int row = 0; row < 3; row++) for (int n = 0; n <= 2 - row; n++)
                    Disc(vh, at + new Vector2((n - (2 - row) * 0.5f) * s * 0.42f, s * 0.35f - row * s * 0.36f), line * 0.9f, fed ? Bright : Dim, 5);
            }
            else { Line(vh, a, d, line, Dim); Line(vh, b, e, line, Dim); }
        }

        /// <summary>An emitter: a box turned to face the focus, with a short barrel. Failed, it is hollow and crossed.</summary>
        private void Emitter(VertexHelper vh, Vector2 at, Vector2 toward, float width, float length, float line, Color32 color, bool works)
        {
            Vector2 dir = (toward - at).normalized, side = new Vector2(-dir.y, dir.x);
            Vector2 a = at - dir * length * 0.5f - side * width * 0.5f, b = at - dir * length * 0.5f + side * width * 0.5f, cc = at + dir * length * 0.5f + side * width * 0.5f, d = at + dir * length * 0.5f - side * width * 0.5f;
            Line(vh, a, b, line, color); Line(vh, b, cc, line, color); Line(vh, cc, d, line, color); Line(vh, d, a, line, color);
            if (works)
            {
                Vector2 n0 = at + dir * length * 0.5f, n1 = at + dir * length * 0.85f;
                Line(vh, n0 - side * width * 0.22f, n1 - side * width * 0.22f, line, color); Line(vh, n0 + side * width * 0.22f, n1 + side * width * 0.22f, line, color);
                Line(vh, n1 - side * width * 0.22f, n1 + side * width * 0.22f, line, color);
            }
            else { Line(vh, a, cc, line, Dim); Line(vh, b, d, line, Dim); }
        }

        private void Crossed(VertexHelper vh, Vector2 centre, float width, float height, float line, Color32 color)
        {
            float x = width * 0.5f, y = height * 0.5f;
            Vector2 a = centre + new Vector2(-x, -y), b = centre + new Vector2(-x, y), cc = centre + new Vector2(x, y), d = centre + new Vector2(x, -y);
            Line(vh, a, b, line, color); Line(vh, b, cc, line, color); Line(vh, cc, d, line, color); Line(vh, d, a, line, color);
            Line(vh, a, cc, line * 0.8f, color); Line(vh, b, d, line * 0.8f, color);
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

        private void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 cc, Vector2 d, Color32 color)
        {
            int n = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.color = Lit(color);
            v.position = a; vh.AddVert(v);
            v.position = b; vh.AddVert(v);
            v.position = cc; vh.AddVert(v);
            v.position = d; vh.AddVert(v);
            vh.AddTriangle(n, n + 1, n + 2);
            vh.AddTriangle(n, n + 2, n + 3);
        }

        /// <summary>The colour as the beam lays it down this frame.</summary>
        private Color32 Lit(Color32 c)
        {
            return new Color32((byte)(c.r * beam), (byte)(c.g * beam), (byte)(c.b * beam), c.a);
        }

        /// <summary>How strongly a trace blooms into the glass round it: bright traces plainly, dim ones a little, the grid not at all.</summary>
        private float Bloom(Color32 c)
        {
            if (c.r < 120) return 0f;
            float level = c.r / 255f;
            return (c.g > 215 ? 0.62f : 0.40f) * level * level * (c.a / 255f) * glow;
        }

        private float glow = 1f;       // the player's setting, read each frame

        // The bloom is the phosphor's own colour, never the pale of a hot core: pale light spread thin over dark glass reads as fog.
        private static readonly Color32 Glow = new Color32(255, 160, 36, 255);

        /// <summary>A soft band along a stroke: full at the middle, nothing at its edges.</summary>
        private void Halo(VertexHelper vh, Vector2 from, Vector2 to, float half, Color32 color, float strength)
        {
            Vector2 d = to - from;
            float len = d.magnitude;
            if (len < 0.001f || strength <= 0f) return;
            Vector2 along = d / len, side = new Vector2(-along.y, along.x) * half;
            from -= along * (half * 0.35f); to += along * (half * 0.35f);          // run a little past the ends, so corners and tips glow too
            Color32 lit = Lit(color);
            Color32 mid = new Color32(lit.r, lit.g, lit.b, (byte)Mathf.Clamp(Mathf.RoundToInt(255f * strength), 0, 255));
            Color32 edge = new Color32(lit.r, lit.g, lit.b, 0);
            int n = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.color = edge; v.position = from - side; vh.AddVert(v);
            v.color = mid; v.position = from; vh.AddVert(v);
            v.color = edge; v.position = from + side; vh.AddVert(v);
            v.color = edge; v.position = to - side; vh.AddVert(v);
            v.color = mid; v.position = to; vh.AddVert(v);
            v.color = edge; v.position = to + side; vh.AddVert(v);
            vh.AddTriangle(n, n + 1, n + 4); vh.AddTriangle(n, n + 4, n + 3);
            vh.AddTriangle(n + 1, n + 2, n + 5); vh.AddTriangle(n + 1, n + 5, n + 4);
        }

        /// <summary>A stroke, with its bloom. On a bowed picture it is laid in short pieces so that it bends.</summary>
        private void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color32 color)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            bool bent = bow != 0f || swell != 0f;
            int pieces = bent ? Mathf.Clamp(Mathf.CeilToInt(len / (halfH * 0.16f)), 1, 40) : 1;
            float bloom = Bloom(color), near = width * 1.0f + halfH * 0.011f, far = width * 2.5f + halfH * 0.05f;
            Vector2 from = bent ? Bend(a) : a;
            for (int i = 1; i <= pieces; i++)
            {
                Vector2 to = i == pieces ? b : a + d * (i / (float)pieces);
                if (bent) to = Bend(to);
                Vector2 dd = to - from;
                float l = dd.magnitude;
                if (l > 0.001f)
                {
                    if (bloom > 0f)
                    {
                        // Two layers, as light spreads in glass: a wide faint skirt, and a close strong one that stays tight to the stroke.
                        Halo(vh, from, to, far, Glow, bloom * 0.30f);
                        Halo(vh, from, to, near, Glow, bloom);
                    }
                    Vector2 side = new Vector2(-dd.y, dd.x) * (width * 0.5f / l);
                    Quad(vh, from - side, from + side, to + side, to - side, color);
                    // The stroke's own edge, feathered: a beam has no hard side.
                    Halo(vh, from, to, width * 0.5f + 0.8f, color, 0.45f * (color.a / 255f));
                }
                from = to;
            }
        }

        private void Ring(VertexHelper vh, Vector2 centre, float radius, float width, Color32 color, int steps, float fromDeg, float toDeg)
        {
            Vector2 before = centre + Polar(radius, fromDeg);
            for (int i = 1; i <= steps; i++)
            {
                Vector2 at = centre + Polar(radius, Mathf.Lerp(fromDeg, toDeg, i / (float)steps));
                Line(vh, before, at, width, color);
                before = at;
            }
        }

        private void Disc(VertexHelper vh, Vector2 centre, float radius, Color32 color, int steps)
        {
            centre = Bend(centre);
            float bloom = Bloom(color);
            float spread = radius * 2.0f + halfH * 0.02f;
            if (bloom > 0f)
            {
                Fan(vh, centre, spread * 2.4f, spread * 2.4f, Lit(Glow), Mathf.Min(1f, bloom * 0.35f), 16);
                Fan(vh, centre, spread, spread, Lit(Glow), Mathf.Min(1f, bloom * 1.1f), 14);
            }
            Fan(vh, centre, radius, radius, Lit(color), color.a / 255f, steps, false);
        }

        /// <summary>A filled oval: solid, or fading to nothing at its rim.</summary>
        private static void Fan(VertexHelper vh, Vector2 centre, float rx, float ry, Color32 color, float alpha, int steps, bool fade = true)
        {
            int n = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.color = new Color32(color.r, color.g, color.b, (byte)Mathf.Clamp(Mathf.RoundToInt(255f * alpha), 0, 255));
            v.position = centre; vh.AddVert(v);
            if (fade) v.color = new Color32(color.r, color.g, color.b, 0);
            for (int i = 0; i <= steps; i++)
            {
                float a = 2f * Mathf.PI * i / steps;
                v.position = centre + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry); vh.AddVert(v);
            }
            for (int i = 0; i < steps; i++) vh.AddTriangle(n, n + 1 + i, n + 2 + i);
        }

        /// <summary>Light in the glass: a wide, very faint pool.</summary>
        private void Wash(VertexHelper vh, Vector2 centre, float rx, float ry, Color32 color)
        {
            Fan(vh, centre, rx, ry, Lit(color), color.a / 255f, 28);
        }
    }
}
