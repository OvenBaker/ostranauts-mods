using System;
using UnityEngine;
using UnityEngine.UI;

namespace AdAspera.Torch
{
    /// <summary>
    /// The engineering screen's tube: the reactor as fitted, drawn as line work the way a vacuum-tube display
    /// would draw it, with the firing cycle running. Feeders above the chamber, laser arrays around its back,
    /// cryo pumps below, the nozzle to the right.
    ///
    /// Each feeder's cycle: a pellet falls to the chamber, the working lasers fire on it (and again, fainter,
    /// when spare laser energy drives a late pulse), the chamber flashes, and a pulse leaves by the nozzle.
    /// The pellet rate sets the pace, the energy in each pellet the size of the flash, the thrust the length
    /// of the plume. A part that is fitted but not working is drawn hollow and takes no part.
    ///
    /// It is all quads in one mesh, rebuilt each frame while it is on screen. Nothing here reads the game:
    /// the panel hands it numbers.
    /// </summary>
    internal sealed class TubeGraphic : MaskableGraphic
    {
        private static readonly Color32 Bright = new Color32(90, 255, 140, 255);
        private static readonly Color32 Dim = new Color32(40, 120, 66, 255);
        private static readonly Color32 Faint = new Color32(24, 70, 40, 255);
        private static readonly Color32 Amber = new Color32(255, 180, 50, 255);
        private static readonly Color32 Red = new Color32(255, 80, 64, 255);
        private static readonly Color32 White = new Color32(230, 255, 235, 255);

        private int lasersFitted, lasers, feedersFitted, feeders, pumpsFitted, pumps;
        private bool firing, late, trial;
        private double rate, energy, plume, load;
        private double phase;          // cycles turned, kept running so a change of rate does not jump the picture
        private float last = -1f;

        /// <summary>
        /// rate: pellets a second from each feeder, as shown. energy: how hard each pellet burns, 1 = a plain
        /// burn at rated. plumeShare: thrust as a share of the most the plant can make. heatLoad: 1 = all the cooling carries.
        /// </summary>
        public void Show(int lasersFitted, int lasersWorking, int feedersFitted, int feedersWorking, int pumpsFitted, int pumpsWorking,
                         bool firing, double rate, double energy, double plumeShare, double heatLoad, bool latePulse, bool trial)
        {
            this.lasersFitted = Mathf.Clamp(lasersFitted, 0, 8); lasers = Mathf.Clamp(lasersWorking, 0, this.lasersFitted);
            this.feedersFitted = Mathf.Clamp(feedersFitted, 0, 8); feeders = Mathf.Clamp(feedersWorking, 0, this.feedersFitted);
            this.pumpsFitted = Mathf.Clamp(pumpsFitted, 0, 8); pumps = Mathf.Clamp(pumpsWorking, 0, this.pumpsFitted);
            this.firing = firing && lasers > 0 && feeders > 0 && rate > 0.0;
            this.rate = double.IsNaN(rate) ? 0.0 : Math.Max(0.0, Math.Min(rate, 4.0));
            this.energy = double.IsNaN(energy) ? 0.0 : Math.Max(0.0, Math.Min(energy, 2.5));
            plume = double.IsNaN(plumeShare) ? 0.0 : Math.Max(0.0, Math.Min(plumeShare, 1.0));
            load = double.IsNaN(heatLoad) ? 0.0 : Math.Max(0.0, heatLoad);
            late = latePulse; this.trial = trial;
        }

        private void Update()
        {
            // The running plant's picture keeps the game's time, so it stops when the game is paused. A trial is only a picture, and runs regardless.
            float now = Time.unscaledTime;
            bool held = !trial && CrewSim.Paused;
            if (last >= 0f && firing && !held) phase += Math.Max(0f, Math.Min(now - last, 0.25f)) * rate;
            last = now;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            float w = r.width, h = r.height;
            if (w < 10f || h < 10f) return;
            Vector2 mid = r.center;
            float line = Mathf.Max(1.5f, h * 0.008f);
            Vector2 c = mid + new Vector2(-0.14f * w, 0f);          // the chamber
            float rad = 0.20f * h;
            Color32 shell = load > 1.0 + 1e-9 ? Red : (load > 0.9 ? Amber : Bright);

            // Chamber and nozzle.
            Ring(vh, c, rad, line * 1.4f, shell, 40, 35f, 325f);
            Vector2 lipUp = c + Polar(rad, 35f), lipDown = c + Polar(rad, -35f);
            Vector2 endUp = mid + new Vector2(0.44f * w, 0.34f * h), endDown = mid + new Vector2(0.44f * w, -0.34f * h);
            Line(vh, lipUp, endUp, line * 1.4f, shell); Line(vh, lipDown, endDown, line * 1.4f, shell);
            // Field coils: two bands across the throat.
            Line(vh, c + new Vector2(rad * 1.25f, rad * 0.95f), c + new Vector2(rad * 1.25f, rad * 0.55f), line * 3f, Dim);
            Line(vh, c + new Vector2(rad * 1.25f, -rad * 0.95f), c + new Vector2(rad * 1.25f, -rad * 0.55f), line * 3f, Dim);

            // Feeders, above.
            float gap = Mathf.Min(0.11f * w, 0.5f * w / Mathf.Max(1, feedersFitted));
            for (int i = 0; i < feedersFitted; i++)
            {
                bool works = i < feeders;
                Vector2 at = new Vector2(c.x + (i - (feedersFitted - 1) * 0.5f) * gap, mid.y + 0.40f * h);
                Box(vh, at, 0.045f * w, 0.09f * h, line, works ? Bright : Amber, works);
                Line(vh, at + new Vector2(0f, -0.045f * h), Toward(at, c, rad * 1.02f), line * 0.8f, works ? Dim : Faint);
            }
            // Laser arrays, round the back of the chamber.
            for (int i = 0; i < lasersFitted; i++)
            {
                bool works = i < lasers;
                Vector2 at = LaserAt(c, w, h, i, lasersFitted);
                Box(vh, at, 0.05f * w, 0.075f * h, line, works ? Bright : Amber, works);
                Line(vh, at, Toward(at, c, rad * 1.5f), line * 0.6f, works ? Faint : new Color32(60, 44, 14, 255));
            }
            // Cryo pumps, below, each on its loop.
            float pgap = Mathf.Min(0.10f * w, 0.5f * w / Mathf.Max(1, pumpsFitted));
            for (int i = 0; i < pumpsFitted; i++)
            {
                bool works = i < pumps;
                Vector2 at = new Vector2(c.x + (i - (pumpsFitted - 1) * 0.5f) * pgap, mid.y - 0.40f * h);
                Ring(vh, at, 0.05f * h, line, works ? Bright : Amber, 16, 0f, 360f);
                if (works) Ring(vh, at, 0.022f * h, line, Dim, 10, 0f, 360f);
                Line(vh, at + new Vector2(0f, 0.05f * h), Toward(at, c, rad * 1.02f), line * 0.8f, works ? Dim : Faint);
            }

            if (!firing) return;

            // The cycle, once per working feeder, each a step behind the last.
            float flashMost = rad * Mathf.Lerp(0.35f, 0.95f, Mathf.Clamp01((float)(energy / 1.6)));
            float reach = (endUp.x - lipUp.x) * Mathf.Lerp(0.18f, 1f, (float)plume);
            for (int i = 0; i < feeders; i++)
            {
                float p = (float)((phase + i / (double)feeders) % 1.0);
                Vector2 from = new Vector2(c.x + (i - (feedersFitted - 1) * 0.5f) * gap, mid.y + 0.355f * h);
                if (p < 0.45f) Disc(vh, Vector2.Lerp(from, c, p / 0.45f), line * 2.2f, White, 8);
                else if (p < 0.62f || (late && p >= 0.66f && p < 0.74f))
                {
                    bool second = p >= 0.66f;
                    for (int k = 0; k < lasers; k++)
                    {
                        Vector2 at = LaserAt(c, w, h, k, lasersFitted);
                        Line(vh, at, c, second ? line : line * 1.8f, second ? Bright : White);
                    }
                    Disc(vh, c, line * 2.6f, White, 10);
                }
                if (p >= 0.45f && p < 0.95f)
                {
                    float f = (p - 0.45f) / 0.5f;
                    Color32 glow = Fade(energy < 0.8 ? Amber : White, 1f - f);
                    Ring(vh, c, Mathf.Max(line * 2f, flashMost * f), line * Mathf.Lerp(2.4f, 1f, f), glow, 28, 0f, 360f);
                }
                // The pulse it sent out, running down the nozzle through the following cycle.
                float q = (p + 0.5f) % 1f;
                float px = lipUp.x + reach * q;
                float spread = Mathf.Lerp(lipUp.y - c.y, endUp.y - c.y, (px - lipUp.x) / Mathf.Max(1f, endUp.x - lipUp.x)) * 0.86f;
                Line(vh, new Vector2(px, c.y + spread), new Vector2(px, c.y - spread), line * Mathf.Lerp(2.6f, 1f, q), Fade(Bright, 1f - q * 0.85f));
            }
        }

        /// <summary>Laser arrays stand in an arc behind the chamber, well clear of the feeders above and the pumps below.</summary>
        private static Vector2 LaserAt(Vector2 c, float w, float h, int i, int count)
        {
            float half = count <= 1 ? 0f : Mathf.Min(38f, 14f * (count - 1));
            float a = count <= 1 ? 180f : Mathf.Lerp(180f - half, 180f + half, i / (float)(count - 1));
            float rad = a * Mathf.Deg2Rad;
            return c + new Vector2(Mathf.Cos(rad) * 0.25f * w, Mathf.Sin(rad) * 0.42f * h);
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

        private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 cc, Vector2 d, Color32 color)
        {
            int n = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.color = color;
            v.position = a; vh.AddVert(v);
            v.position = b; vh.AddVert(v);
            v.position = cc; vh.AddVert(v);
            v.position = d; vh.AddVert(v);
            vh.AddTriangle(n, n + 1, n + 2);
            vh.AddTriangle(n, n + 2, n + 3);
        }

        private static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color32 color)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            Vector2 side = new Vector2(-d.y, d.x) * (width * 0.5f / len);
            Quad(vh, a - side, a + side, b + side, b - side, color);
        }

        private static void Ring(VertexHelper vh, Vector2 centre, float radius, float width, Color32 color, int steps, float fromDeg, float toDeg)
        {
            Vector2 before = centre + Polar(radius, fromDeg);
            for (int i = 1; i <= steps; i++)
            {
                Vector2 at = centre + Polar(radius, Mathf.Lerp(fromDeg, toDeg, i / (float)steps));
                Line(vh, before, at, width, color);
                before = at;
            }
        }

        private static void Disc(VertexHelper vh, Vector2 centre, float radius, Color32 color, int steps)
        {
            int n = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.color = color;
            v.position = centre; vh.AddVert(v);
            for (int i = 0; i <= steps; i++) { v.position = centre + Polar(radius, 360f * i / steps); vh.AddVert(v); }
            for (int i = 0; i < steps; i++) vh.AddTriangle(n, n + 1 + i, n + 2 + i);
        }

        /// <summary>A part: an outlined box, with a bar across it when it works. Hollow means fitted and dead.</summary>
        private static void Box(VertexHelper vh, Vector2 centre, float width, float height, float line, Color32 color, bool works)
        {
            float x = width * 0.5f, y = height * 0.5f;
            Vector2 a = centre + new Vector2(-x, -y), b = centre + new Vector2(-x, y), cc = centre + new Vector2(x, y), d = centre + new Vector2(x, -y);
            Line(vh, a, b, line, color); Line(vh, b, cc, line, color); Line(vh, cc, d, line, color); Line(vh, d, a, line, color);
            if (works) Line(vh, centre + new Vector2(-x * 0.55f, 0f), centre + new Vector2(x * 0.55f, 0f), line * 2f, color);
        }
    }
}
