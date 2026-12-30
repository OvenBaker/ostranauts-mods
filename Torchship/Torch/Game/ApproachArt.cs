using System;
using System.Collections.Generic;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// How the Approach View's strokes show on its glass: a colour tube whose beam reaches one of two layers of phosphor, lime
    /// for what is and orange-red for what is wrong. Each stroke is bent to the curve of the glass and laid three times, wide and
    /// faint to narrow and bright, which is all its glow. Used by the game's panel and by tools/approach-preview alike.
    /// </summary>
    internal static class ApproachArt
    {
        private static readonly Color32 Fair = new Color32(186, 255, 110, 255), Bad = new Color32(255, 104, 48, 255);
        private static readonly float[] Wider = { 3f, 1.1f, 0f }, Shows = { 0.05f, 0.13f, 1f };
        private const float Soft = 0.45f;               // TubeGraphic feathers every stroke by this much beyond its width: half of it a side is ink

        /// <summary>glow: the player's setting, 1 as drawn.</summary>
        internal static void Lay(ITubeSink to, Rect r, List<TubePen.Line> fair, List<TubePen.Line> bad, float glow)
        {
            // One scale both ways, in the middle of the glass, whatever shape a console makes it.
            float k = Math.Min(r.width / ApproachSheet.Wide, r.height / ApproachSheet.High);
            float x = r.xMin + (r.width - ApproachSheet.Wide * k) / 2f, y = r.yMax - (r.height - ApproachSheet.High * k) / 2f;
            for (int pass = 0; pass < 3; pass++)
            {
                foreach (TubePen.Line l in fair) One(to, x, y, k, l, Fair, pass, glow);
                foreach (TubePen.Line l in bad) One(to, x, y, k, l, Bad, pass, glow);
            }
        }

        private static Vector2 Place(float x0, float y0, float k, float x, float y)
        {
            float u = x / ApproachSheet.Wide * 2f - 1f, v = y / ApproachSheet.High * 2f - 1f, q = 1f - 0.012f * (u * u + v * v);
            return new Vector2(x0 + (u * q + 1f) * ApproachSheet.Wide / 2f * k, y0 - (v * q + 1f) * ApproachSheet.High / 2f * k);
        }

        private static void One(ITubeSink to, float x, float y, float k, TubePen.Line l, Color32 of, int pass, float glow)
        {
            // A thin or faint stroke throws less light, or small lettering drowns in its own.
            float level = Shows[pass] * l.Level * (pass < 2 ? glow * l.Level * Math.Min(1f, l.Width / 1.6f) : 1f), width = l.Width + Wider[pass] * Math.Min(1f, l.Width / 1.6f);
            if (!(level > 0.004f)) return;
            Color32 ink = new Color32(of.r, of.g, of.b, (byte)(255f * Mathf.Clamp01(level) + 0.5f));
            int n = Math.Max(1, (int)Math.Ceiling(l.Length / 50f));
            Vector2 from = Place(x, y, k, l.Ax, l.Ay);
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n;
                Vector2 next = Place(x, y, k, l.Ax + (l.Bx - l.Ax) * t, l.Ay + (l.By - l.Ay) * t);
                Vector2 on = (next - from).normalized * (width * k / 3f);           // near enough to round ends
                to.Stroke(i == 1 ? from - on : from, i == n ? next + on : next, Math.Max(0.4f, width * k - Soft), ink);
                from = next;
            }
        }
    }
}
