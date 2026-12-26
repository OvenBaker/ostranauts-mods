using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Torchship
{
    /// <summary>
    /// Shows the engineering screen's tube. The picture itself is TubeArt's; this lays it down twice.
    ///
    /// Once sharp, as this graphic's own mesh on the panel.
    ///
    /// Once as glow. The same strokes go to TubeBloom, which works out two small maps of brightness in plain
    /// arithmetic: one close about the strokes, one spread wide. Each is put in a small texture, the phosphor's
    /// colour throughout with the map as its alpha, and the panel stretches them smoothly under the sharp strokes.
    ///
    /// An earlier build drew and blurred the glow on the graphics card. It came out to one side of the picture
    /// and coarse, for reasons that could only be chased inside the game. This way gives the same answer
    /// everywhere, and tools/tube-preview shows it outside the game by running the same code.
    /// </summary>
    internal sealed class TubeGraphic : MaskableGraphic, ITubeSink
    {
        private static readonly Color32 Amber = new Color32(255, 158, 36, 255);         // the glow's colour: keep in step with tools/tube-preview/render.py

        private const int MeshRoom = 64000;
        private readonly TubeArt art = new TubeArt();
        private VertexHelper into;

        public void Show(TubeScene scene) { art.Show(scene); }

        public void Gauss(float amount) { art.Gauss(amount); }

        public bool Degauss() { return art.Degauss(Time.unscaledTime); }

        /// <summary>
        /// A picture to show in place of the laser plant's. It says when it has changed, and only then is it laid down again;
        /// it brings its own glow, so none is worked out for it.
        /// </summary>
        internal interface IPicture { bool Step(); void Draw(ITubeSink to, Rect r); }
        internal IPicture Picture;

        private void Update()
        {
            if (Picture != null) { if (Picture.Step()) SetVerticesDirty(); return; }
            // The running plant's picture keeps the game's time, so it stops when the game is paused. A trial is only a picture, and runs regardless.
            art.Tick(Time.unscaledTime, !art.Trial && CrewSim.Paused);
            SetVerticesDirty();
        }

        private void LateUpdate()
        {
            if (glowBroken || Picture != null) return;
            try { Glow(); }
            catch (Exception e) { glowBroken = true; Hide(); Report.Once("The tube's glow could not be drawn, so it is left out", e); }
        }

        // ---------------------------------------------------------------- sharp

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            into = vh;
            try { if (Picture != null) Picture.Draw(this, rectTransform.rect); else art.Draw(this, rectTransform.rect); }
            finally { into = null; }
        }

        void ITubeSink.Stroke(Vector2 from, Vector2 to, float width, Color32 color)
        {
            Vector2 d = to - from;
            float len = d.magnitude;
            if (len < 0.001f) return;
            Vector2 along = d / len, across = new Vector2(-along.y, along.x);
            if (into == null) { bloom.Stroke(from.x, from.y, to.x, to.y, width, Level(color)); return; }
            if (into.currentVertCount > MeshRoom) return;         // one mesh holds 65,000 points: past that the picture loses strokes, not the whole frame
            Vector2 side = across * (width * 0.5f);
            int n = into.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.color = color;
            v.position = from - side; into.AddVert(v);
            v.position = from + side; into.AddVert(v);
            v.position = to + side; into.AddVert(v);
            v.position = to - side; into.AddVert(v);
            into.AddTriangle(n, n + 1, n + 2); into.AddTriangle(n, n + 2, n + 3);
            if (color.a < 100 && len < 2f) return;          // the graticule's dots, thousands of them, go without
            // The stroke's edge, feathered to nothing over most of a pixel: the panel has no other smoothing.
            // It shares the stroke's own four corners, so a stroke costs eight points, not twelve.
            Color32 clear = new Color32(color.r, color.g, color.b, 0);
            Vector2 soft = across * 0.45f;
            int m = into.currentVertCount;
            v.color = clear;
            v.position = from - side - soft; into.AddVert(v);
            v.position = to - side - soft; into.AddVert(v);
            v.position = from + side + soft; into.AddVert(v);
            v.position = to + side + soft; into.AddVert(v);
            into.AddTriangle(m, n, n + 3); into.AddTriangle(m, n + 3, m + 1);
            into.AddTriangle(n + 1, m + 2, m + 3); into.AddTriangle(n + 1, m + 3, n + 2);
        }

        void ITubeSink.Dot(Vector2 centre, float radius, Color32 color)
        {
            int steps = radius < 1.5f ? 6 : 10;
            if (into == null) { bloom.Dot(centre.x, centre.y, radius, Level(color)); return; }
            if (into.currentVertCount > MeshRoom) return;
            int n = into.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.color = color;
            v.position = centre; into.AddVert(v);
            for (int i = 0; i <= steps; i++)
            {
                float a = 2f * Mathf.PI * i / steps;
                v.position = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius; into.AddVert(v);
            }
            for (int i = 0; i < steps; i++) into.AddTriangle(n, n + 1 + i, n + 2 + i);
        }

        // ---------------------------------------------------------------- glow

        private bool glowBroken;
        private readonly TubeBloom bloom = new TubeBloom();
        private Texture2D tight, wide;
        private Color32[] tightInk, wideInk;
        private RawImage[] tightShown, wideShown;

        /// <summary>How much a stroke feeds the glow: by its brightness, bright strokes far more than dim.</summary>
        private static float Level(Color32 c)
        {
            float level = c.r / 255f * (c.a / 255f);
            return level * level;
        }

        private static RawImage Find(Transform holder, string name)
        {
            Transform t = holder.Find(name);
            return t != null ? t.GetComponent<RawImage>() : null;
        }

        private static Texture2D Sheet(int w, int h)
        {
            Texture2D sheet = new Texture2D(w, h, TextureFormat.RGBA32, false);
            sheet.filterMode = FilterMode.Bilinear; sheet.wrapMode = TextureWrapMode.Clamp; sheet.hideFlags = HideFlags.HideAndDontSave;
            return sheet;
        }

        private void Glow()
        {
            Rect r = rectTransform.rect;
            float strength = Mathf.Clamp(Plugin.TubeGlow.Value, 0f, 2f);
            if (!(strength > 0.001f) || r.width < 10f || r.height < 10f) { Hide(); return; }
            if (tightShown == null)
            {
                Transform holder = transform.parent;
                if (holder == null) return;
                tightShown = new[] { Find(holder, "glowTight0") };
                wideShown = new[] { Find(holder, "glowWide0") };
            }

            bloom.Begin(r.xMin, r.yMin, r.width, r.height);
            art.Draw(this, r);                  // "into" is null here, so the strokes go to the glow
            bloom.Finish(strength);

            if (tight == null || tight.width != bloom.W || tight.height != bloom.H)
            {
                if (tight != null) Destroy(tight);
                if (wide != null) Destroy(wide);
                tight = Sheet(bloom.W, bloom.H); wide = Sheet(bloom.Ww, bloom.Wh);
                tightInk = new Color32[bloom.W * bloom.H]; wideInk = new Color32[bloom.Ww * bloom.Wh];
                for (int i = 0; i < tightInk.Length; i++) tightInk[i] = Amber;
                for (int i = 0; i < wideInk.Length; i++) wideInk[i] = Amber;
            }
            // The phosphor's colour everywhere; only how much of it shows changes.
            byte[] map = bloom.Tight;
            for (int i = 0; i < tightInk.Length; i++) tightInk[i].a = map[i];
            map = bloom.Wide;
            for (int i = 0; i < wideInk.Length; i++) wideInk[i].a = map[i];
            tight.SetPixels32(tightInk); tight.Apply(false);
            wide.SetPixels32(wideInk); wide.Apply(false);
            Lay(tightShown, tight); Lay(wideShown, wide);
        }

        private static void Lay(RawImage[] shown, Texture image)
        {
            if (shown == null) return;
            foreach (RawImage at in shown)
            {
                if (at == null) continue;
                if (at.texture != image) at.texture = image;
                if (at.color != Color.white) at.color = Color.white;
                if (!at.enabled) at.enabled = true;
            }
        }

        private void Hide()
        {
            foreach (RawImage[] set in new[] { tightShown, wideShown })
                if (set != null) foreach (RawImage at in set) if (at != null && at.enabled) at.enabled = false;
        }

        protected override void OnDestroy()
        {
            try { if (tight != null) Destroy(tight); if (wide != null) Destroy(wide); } catch (Exception) { }
            base.OnDestroy();
        }
    }
}
