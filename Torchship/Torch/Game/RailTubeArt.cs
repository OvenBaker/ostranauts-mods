using System;
using System.Collections.Generic;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The green storage tube's strokes as they show on the glass: each bent to the glass's curve and laid three times, a wide
    /// faint one, a narrower one and the stroke itself, which is all the glow a storage tube has. Used by the game's tube and by
    /// tools/panel-preview alike.
    /// </summary>
    internal static class RailTubeArt
    {
        private static readonly float[] Wider = { 5f, 2f, 0f }, Shows = { 0.11f, 0.2f, 0.95f };
        private const float Soft = 0.45f;               // TubeGraphic feathers every stroke by this much beyond its width: half of it a side is ink
        private const byte R = 122, G = 255, B = 150;

        /// <summary>Lays the first count strokes, and this part of the one after them with the beam's spot at its end. glow: the player's setting, 1 as drawn.</summary>
        internal static void Lay(ITubeSink to, Rect r, List<TubePen.Line> strokes, int count, float part, float glow)
        {
            float k = r.width / RailPages.Wide;
            for (int i = 0; i < count && i < strokes.Count; i++) One(to, r, k, strokes[i], 1f, glow);
            if (count >= strokes.Count || !(part > 0f)) return;
            TubePen.Line l = strokes[count];
            One(to, r, k, l, part, glow);
            Vector2 at = Place(r, k, l.Ax + (l.Bx - l.Ax) * part, l.Ay + (l.By - l.Ay) * part);
            to.Dot(at, 7f * k, new Color32(141, 255, 168, (byte)(60f * Mathf.Clamp01(glow))));
            to.Dot(at, 2.4f * k, new Color32(234, 255, 238, 255));
        }

        private static Vector2 Place(Rect r, float k, float x, float y) { RailTube.Bend(ref x, ref y); return new Vector2(r.xMin + x * k, r.yMax - y * k); }

        private static void One(ITubeSink to, Rect r, float k, TubePen.Line l, float part, float glow)
        {
            int n = Math.Max(1, (int)Math.Ceiling(l.Length * part / 60f));
            for (int pass = 0; pass < 3; pass++)
            {
                float width = l.Width + Wider[pass], level = Shows[pass] * l.Level * (pass < 2 ? glow : 1f);
                if (!(level > 0.004f)) continue;
                Color32 ink = new Color32(R, G, B, (byte)(255f * Mathf.Clamp01(level) + 0.5f));
                Vector2 from = Place(r, k, l.Ax, l.Ay);
                for (int i = 1; i <= n; i++)
                {
                    float t = part * i / n;
                    Vector2 next = Place(r, k, l.Ax + (l.Bx - l.Ax) * t, l.Ay + (l.By - l.Ay) * t);
                    // Round ends, near enough: the first and last pieces run on by a third of the width.
                    Vector2 on = (next - from).normalized * (width * k / 3f);
                    to.Stroke(i == 1 ? from - on : from, i == n ? next + on : next, Math.Max(0.4f, width * k - Soft), ink);
                    from = next;
                }
            }
        }
    }
}
