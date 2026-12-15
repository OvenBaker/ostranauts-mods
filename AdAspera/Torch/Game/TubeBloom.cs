using System;

namespace AdAspera.Torch
{
    /// <summary>
    /// The tube's glow, worked out in plain arithmetic. The picture's strokes are laid into a small grid of
    /// brightness, a quarter of the tube's size on screen, and the grid is blurred twice over: a little, for
    /// the glow that hugs each stroke, and a lot at a quarter of that size again, for the light that spreads
    /// into the glass. What comes out is two small maps of how brightly the phosphor's colour should show.
    ///
    /// Nothing here touches the graphics card or the game, so it gives the same answer everywhere, and
    /// tools/tube-preview runs this same code to show what the game will show.
    /// </summary>
    internal sealed class TubeBloom
    {
        public const int Across = 352;                  // the close map, across: a quarter of the tube's width on a 1440p screen
        public const int Coarser = 4;                   // the wide map is this many times coarser again
        public const float StrokeWidth = 1.3f, StrokeExtra = 0.25f;     // glow strokes against sharp ones: times as wide, plus this much (panel units)
        // Set against the nav console's display, measured from a screenshot (2026-12-15): beside a full-bright line its halo
        // stands at about 30% of the line, 20% a dozen pixels out, 12% at twenty-five. One lighting model for both tubes.
        public const float TightGain = 1.1f, WideGain = 2.8f;           // how strongly each map shows

        public int W, H, Ww, Wh;
        public byte[] Tight, Wide;                      // row 0 is the bottom of the picture
        private float[] lit, close, far, spare;
        private float x0, y0, sx, sy;

        public void Begin(float xMin, float yMin, float width, float height)
        {
            int w = Across, h = Math.Max(8, (int)Math.Round(Across * height / width));
            h -= h % Coarser;
            if (lit == null || w != W || h != H)
            {
                W = w; H = h; Ww = W / Coarser; Wh = H / Coarser;
                lit = new float[W * H]; close = new float[W * H]; spare = new float[W * H]; far = new float[Ww * Wh];
                Tight = new byte[W * H]; Wide = new byte[Ww * Wh];
            }
            else Array.Clear(lit, 0, lit.Length);
            x0 = xMin; y0 = yMin; sx = W / width; sy = H / height;
        }

        /// <summary>A stroke, in the picture's own units, burning at "level" (0 to 1).</summary>
        public void Stroke(float ax, float ay, float bx, float by, float width, float level)
        {
            if (!(level > 0.01f)) return;
            ax = (ax - x0) * sx; ay = (ay - y0) * sy; bx = (bx - x0) * sx; by = (by - y0) * sy;
            float half = (width * StrokeWidth + StrokeExtra) * sx * 0.5f, reach = half + 1f;
            int i0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, bx) - reach)), i1 = Math.Min(W - 1, (int)Math.Ceiling(Math.Max(ax, bx) + reach));
            int j0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, by) - reach)), j1 = Math.Min(H - 1, (int)Math.Ceiling(Math.Max(ay, by) + reach));
            float dx = bx - ax, dy = by - ay, len2 = dx * dx + dy * dy;
            for (int j = j0; j <= j1; j++)
            {
                float py = j + 0.5f - ay;
                for (int i = i0; i <= i1; i++)
                {
                    float px = i + 0.5f - ax;
                    float t = len2 > 1e-6f ? (px * dx + py * dy) / len2 : 0f;
                    if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
                    float ex = px - dx * t, ey = py - dy * t;
                    float cover = half + 0.5f - (float)Math.Sqrt(ex * ex + ey * ey);
                    if (cover <= 0f) continue;
                    if (cover > 1f) cover = 1f;
                    int at = j * W + i;
                    lit[at] += (1f - lit[at]) * cover * level;
                }
            }
        }

        public void Dot(float cx, float cy, float radius, float level)
        {
            Stroke(cx, cy, cx, cy, Math.Max(0f, (radius * 2f * StrokeWidth - StrokeExtra) / StrokeWidth), level);
        }

        /// <summary>Blurs what was laid down into the two maps. strength scales both (the player's setting).</summary>
        public void Finish(float strength)
        {
            // Close: six passes of a three-wide average, each way, is near enough a bell curve two pixels of the map across (eight on screen).
            Array.Copy(lit, close, lit.Length);
            for (int pass = 0; pass < 6; pass++) Soften(close, spare, W, H);
            // Wide: the same at a quarter the size.
            for (int j = 0; j < Wh; j++)
                for (int i = 0; i < Ww; i++)
                {
                    float sum = 0f;
                    for (int v = 0; v < Coarser; v++) { int row = (j * Coarser + v) * W + i * Coarser; for (int u = 0; u < Coarser; u++) sum += lit[row + u]; }
                    far[j * Ww + i] = sum / (Coarser * Coarser);
                }
            for (int pass = 0; pass < 3; pass++) Soften(far, spare, Ww, Wh);
            Pack(close, Tight, TightGain * strength); Pack(far, Wide, WideGain * strength);
        }

        private static void Pack(float[] from, byte[] to, float gain)
        {
            for (int i = 0; i < to.Length; i++)
            {
                float v = from[i] * gain;
                // Bright spots are eased off toward full rather than cut flat, so a crowded corner still shows its shape.
                v = v / (1f + 0.6f * v);
                to[i] = (byte)(v >= 1f ? 255 : (v <= 0f ? 0 : (int)(v * 255f + 0.5f)));
            }
        }

        /// <summary>One three-wide average along each row, then along each column. The edges repeat their last value.</summary>
        private static void Soften(float[] a, float[] tmp, int w, int h)
        {
            const float third = 1f / 3f;
            for (int j = 0; j < h; j++)
            {
                int row = j * w;
                for (int i = 0; i < w; i++)
                    tmp[row + i] = (a[row + (i > 0 ? i - 1 : 0)] + a[row + i] + a[row + (i < w - 1 ? i + 1 : i)]) * third;
            }
            for (int j = 0; j < h; j++)
            {
                int row = j * w, up = (j < h - 1 ? j + 1 : j) * w, down = (j > 0 ? j - 1 : 0) * w;
                for (int i = 0; i < w; i++) a[row + i] = (tmp[down + i] + tmp[row + i] + tmp[up + i]) * third;
            }
        }
    }
}
