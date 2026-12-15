using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AdAspera.Torch
{
    /// <summary>
    /// Shows the engineering screen's tube. The picture itself is TubeArt's; this lays it down twice.
    ///
    /// Once sharp, as this graphic's own mesh on the panel.
    ///
    /// Once as glow. The same strokes, a little wider, are drawn into a small off-screen image whose colour is
    /// the phosphor's throughout and whose alpha is how brightly each stroke burns. That image is blurred by
    /// halving it and doubling it back, twice over at two sizes, and the two blurred images are laid under the
    /// sharp strokes. Light spreads the way it does in glass, and there is no shape to it but the picture's.
    /// tools/tube-preview draws the same thing outside the game, by the same steps and the same numbers.
    ///
    /// If the off-screen drawing cannot be set up, the glow is left out and the sharp picture stands.
    /// </summary>
    internal sealed class TubeGraphic : MaskableGraphic, ITubeSink
    {
        // ---- the glow's numbers: keep in step with tools/tube-preview/render.py
        private const float SrcWidth = 1.3f, SrcExtra = 0.25f;          // glow strokes against sharp ones: times as wide, plus this (panel units; half a pixel at 1440p)
        private const int BaseWidth = 704;                               // the first off-screen image, across: half the tube's width on a 1440p screen
        private static readonly Color Amber = new Color(1f, 0.62f, 0.14f, 1f);

        private readonly TubeArt art = new TubeArt();
        private VertexHelper into;

        public void Show(int lasersFitted, int lasersWorking, int feedersFitted, int feedersWorking, int pumpsFitted, int pumpsWorking,
                         bool firing, double rate, double plumeShare, double heatLoad, bool latePulse, bool trial)
        {
            art.Show(lasersFitted, lasersWorking, feedersFitted, feedersWorking, pumpsFitted, pumpsWorking, firing, rate, plumeShare, heatLoad, latePulse, trial);
        }

        public void Gauss(float amount) { art.Gauss(amount); }

        public bool Degauss() { return art.Degauss(Time.unscaledTime); }

        private void Update()
        {
            // The running plant's picture keeps the game's time, so it stops when the game is paused. A trial is only a picture, and runs regardless.
            art.Tick(Time.unscaledTime, !art.Trial && CrewSim.Paused);
            SetVerticesDirty();
        }

        private void LateUpdate()
        {
            if (glowBroken) return;
            try { Glow(); }
            catch (Exception e) { glowBroken = true; Hide(); Report.Once("The tube's glow could not be drawn, so it is left out", e); }
        }

        // ---------------------------------------------------------------- sharp

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            into = vh;
            try { art.Draw(this, rectTransform.rect); }
            finally { into = null; }
        }

        void ITubeSink.Stroke(Vector2 from, Vector2 to, float width, Color32 color)
        {
            Vector2 d = to - from;
            float len = d.magnitude;
            if (len < 0.001f) return;
            Vector2 along = d / len, across = new Vector2(-along.y, along.x);
            if (into == null) { GlowQuad(from, to, across * ((width * SrcWidth + SrcExtra) * 0.5f), color); return; }
            Vector2 side = across * (width * 0.5f);
            int n = into.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.color = color;
            v.position = from - side; into.AddVert(v);
            v.position = from + side; into.AddVert(v);
            v.position = to + side; into.AddVert(v);
            v.position = to - side; into.AddVert(v);
            into.AddTriangle(n, n + 1, n + 2); into.AddTriangle(n, n + 2, n + 3);
            // The stroke's edge, feathered to nothing over most of a pixel: the panel has no other smoothing.
            Color32 clear = new Color32(color.r, color.g, color.b, 0);
            Vector2 soft = across * 0.45f;
            n = into.currentVertCount;
            v.color = clear; v.position = from - side - soft; into.AddVert(v);
            v.color = color; v.position = from - side; into.AddVert(v);
            v.color = color; v.position = to - side; into.AddVert(v);
            v.color = clear; v.position = to - side - soft; into.AddVert(v);
            v.color = color; v.position = from + side; into.AddVert(v);
            v.color = clear; v.position = from + side + soft; into.AddVert(v);
            v.color = clear; v.position = to + side + soft; into.AddVert(v);
            v.color = color; v.position = to + side; into.AddVert(v);
            into.AddTriangle(n, n + 1, n + 2); into.AddTriangle(n, n + 2, n + 3);
            into.AddTriangle(n + 4, n + 5, n + 6); into.AddTriangle(n + 4, n + 6, n + 7);
        }

        void ITubeSink.Dot(Vector2 centre, float radius, Color32 color)
        {
            const int steps = 10;
            if (into == null) { GlowDot(centre, radius * SrcWidth + SrcExtra * 0.5f, color, steps); return; }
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
        private Mesh mesh;
        private Material ink;
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<Color> tints = new List<Color>();
        private readonly List<int> corners = new List<int>();
        private RenderTexture half, quarter, eighth, quarterUp, tight, sixteenth, thirtySecond, sixteenthUp, wide;
        private RawImage[] tightShown, wideShown;

        /// <summary>How much a stroke feeds the glow: by its brightness. Given as the vertex alpha that lays that much down (the pass blends alpha by alpha).</summary>
        private static Color Feed(Color32 c)
        {
            float level = c.r / 255f * (c.a / 255f); level *= level;
            return new Color(Amber.r, Amber.g, Amber.b, Mathf.Sqrt(Mathf.Clamp01(level)));
        }

        private void GlowQuad(Vector2 from, Vector2 to, Vector2 side, Color32 color)
        {
            Color feed = Feed(color);
            if (feed.a < 0.06f) return;
            int n = points.Count;
            points.Add(from - side); points.Add(from + side); points.Add(to + side); points.Add(to - side);
            tints.Add(feed); tints.Add(feed); tints.Add(feed); tints.Add(feed);
            corners.Add(n); corners.Add(n + 1); corners.Add(n + 2); corners.Add(n); corners.Add(n + 2); corners.Add(n + 3);
        }

        private void GlowDot(Vector2 centre, float radius, Color32 color, int steps)
        {
            Color feed = Feed(color);
            if (feed.a < 0.06f) return;
            int n = points.Count;
            points.Add(centre); tints.Add(feed);
            for (int i = 0; i <= steps; i++)
            {
                float a = 2f * Mathf.PI * i / steps;
                points.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius); tints.Add(feed);
            }
            for (int i = 0; i < steps; i++) { corners.Add(n); corners.Add(n + 1 + i); corners.Add(n + 2 + i); }
        }

        private static RenderTexture Sheet(int w, int h, int smooth)
        {
            RenderTexture rt = new RenderTexture(Mathf.Max(1, w), Mathf.Max(1, h), 0, RenderTextureFormat.ARGB32);
            rt.antiAliasing = smooth; rt.filterMode = FilterMode.Bilinear; rt.wrapMode = TextureWrapMode.Clamp; rt.useMipMap = false;
            rt.hideFlags = HideFlags.HideAndDontSave;
            rt.Create();
            rt.filterMode = FilterMode.Bilinear;
            return rt;
        }

        private bool Ready(Rect r)
        {
            float strength = Plugin.TubeGlow.Value;
            if (!(strength > 0.001f) || r.width < 10f || r.height < 10f) { Hide(); return false; }
            if (tightShown == null)
            {
                Transform holder = transform.parent;
                if (holder == null) return false;
                tightShown = new[] { Find(holder, "glowTight0"), Find(holder, "glowTight1") };
                wideShown = new[] { Find(holder, "glowWide0"), Find(holder, "glowWide1") };
            }
            if (ink == null)
            {
                Shader shader = Shader.Find("Hidden/Internal-Colored");          // the engine's own flat-colour shader: always there
                if (shader == null) throw new InvalidOperationException("no flat-colour shader");
                ink = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                ink.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                ink.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                ink.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                ink.SetInt("_ZWrite", 0);
                ink.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            }
            if (mesh == null) { mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave }; mesh.MarkDynamic(); }
            if (half == null || !half.IsCreated())
            {
                Free();
                int w = BaseWidth, h = Mathf.Max(8, Mathf.RoundToInt(BaseWidth * r.height / r.width));
                half = Sheet(w, h, 4);
                quarter = Sheet(w / 2, h / 2, 1); eighth = Sheet(w / 4, h / 4, 1); quarterUp = Sheet(w / 2, h / 2, 1); tight = Sheet(w, h, 1);
                sixteenth = Sheet(w / 8, h / 8, 1); thirtySecond = Sheet(w / 16, h / 16, 1); sixteenthUp = Sheet(w / 8, h / 8, 1); wide = Sheet(w / 4, h / 4, 1);
            }
            return true;
        }

        private static RawImage Find(Transform holder, string name)
        {
            Transform t = holder.Find(name);
            return t != null ? t.GetComponent<RawImage>() : null;
        }

        private void Glow()
        {
            Rect r = rectTransform.rect;
            if (!Ready(r)) return;

            points.Clear(); tints.Clear(); corners.Clear();
            art.Draw(this, r);                  // "into" is null here, so the strokes come to the glow's lists
            mesh.Clear();
            mesh.SetVertices(points); mesh.SetColors(tints); mesh.SetTriangles(corners, 0, false);

            RenderTexture before = RenderTexture.active;
            try
            {
                RenderTexture.active = half;
                // Everything about where the strokes land is set here outright. Left to what the last camera had,
                // the picture came out 40 units to one side of itself (0.17.1).
                GL.Viewport(new Rect(0f, 0f, half.width, half.height));
                GL.Clear(true, true, new Color(Amber.r, Amber.g, Amber.b, 0f));         // the phosphor's colour everywhere, lit nowhere
                GL.PushMatrix();
                try
                {
                    GL.LoadProjectionMatrix(Matrix4x4.Ortho(r.xMin, r.xMax, r.yMin, r.yMax, -1f, 1f));
                    GL.modelview = Matrix4x4.identity;
                    if (ink.SetPass(0)) Graphics.DrawMeshNow(mesh, Matrix4x4.identity);
                }
                finally { GL.PopMatrix(); }
                // Halve, halve, and double back: once from half size for the close glow, once from an eighth for the wide.
                Graphics.Blit(half, quarter); Graphics.Blit(quarter, eighth);
                Graphics.Blit(eighth, quarterUp); Graphics.Blit(quarterUp, tight);
                Graphics.Blit(eighth, sixteenth); Graphics.Blit(sixteenth, thirtySecond);
                Graphics.Blit(thirtySecond, sixteenthUp); Graphics.Blit(sixteenthUp, wide);
            }
            finally { RenderTexture.active = before; }
            if (!dumped && Plugin.TubeGlowDump.Value && ++frames > 90) { dumped = true; Dump(r); }

            float strength = Mathf.Clamp(Plugin.TubeGlow.Value, 0f, 2f);
            Lay(tightShown, tight, strength); Lay(wideShown, wide, strength);
        }

        /// <summary>One blurred image, shown once up to full strength and a second time over it for anything beyond.</summary>
        private static void Lay(RawImage[] shown, Texture image, float strength)
        {
            if (shown == null) return;
            for (int i = 0; i < shown.Length; i++)
            {
                RawImage at = shown[i];
                if (at == null) continue;
                float part = Mathf.Clamp01(strength - i);
                bool on = part > 0.004f;
                if (at.enabled != on) at.enabled = on;
                if (!on) continue;
                if (at.texture != image) at.texture = image;
                Color tint = new Color(1f, 1f, 1f, part);
                if (at.color != tint) at.color = tint;
                Rect uv = Plugin.TubeGlowFlipped.Value ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f);
                if (at.uvRect != uv) at.uvRect = uv;
            }
        }

        private static bool dumped; private int frames;

        /// <summary>Writes each stage of the glow to a picture file, once a session, so a fault can be seen stage by stage without the game.</summary>
        private void Dump(Rect r)
        {
            try
            {
                string dir = System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath, "AdAspera-tube");
                System.IO.Directory.CreateDirectory(dir);
                RenderTexture before = RenderTexture.active;
                string[] names = { "half", "quarter", "eighth", "quarterUp", "tight", "sixteenth", "thirtySecond", "sixteenthUp", "wide" };
                RenderTexture[] sheets = { half, quarter, eighth, quarterUp, tight, sixteenth, thirtySecond, sixteenthUp, wide };
                System.Text.StringBuilder note = new System.Text.StringBuilder();
                note.Append("rect ").Append(r.ToString()).Append("  screen ").Append(Screen.width).Append('x').Append(Screen.height)
                    .Append("  colour space ").Append(QualitySettings.activeColorSpace).Append("  graphics ").Append(SystemInfo.graphicsDeviceType)
                    .Append("  strokes ").Append(points.Count / 4).Append('\n');
                Camera main = Camera.main;
                if (main != null) note.Append("main camera at ").Append(main.transform.position.ToString("F3")).Append(" pixelRect ").Append(main.pixelRect.ToString()).Append('\n');
                Canvas canvas = GetComponentInParent<Canvas>();
                if (canvas != null) note.Append("canvas ").Append(canvas.renderMode).Append(" scale ").Append(canvas.scaleFactor).Append('\n');
                for (int i = 0; i < sheets.Length; i++)
                {
                    RenderTexture rt = sheets[i];
                    if (rt == null) continue;
                    RenderTexture.active = rt;
                    Texture2D copy = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                    copy.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); copy.Apply();
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, names[i] + ".png"), ImageConversion.EncodeToPNG(copy));
                    Destroy(copy);
                    note.Append(names[i]).Append(' ').Append(rt.width).Append('x').Append(rt.height).Append(" filter ").Append(rt.filterMode).Append(" aa ").Append(rt.antiAliasing).Append('\n');
                }
                RenderTexture.active = before;
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "note.txt"), note.ToString());
                Plugin.Log.LogInfo("Tube glow stages written to " + dir);
            }
            catch (Exception e) { Report.Once("Tube glow stages could not be written", e); }
        }

        private void Hide()
        {
            foreach (RawImage[] set in new[] { tightShown, wideShown })
                if (set != null) foreach (RawImage at in set) if (at != null && at.enabled) at.enabled = false;
        }

        private void Free()
        {
            foreach (RenderTexture rt in new[] { half, quarter, eighth, quarterUp, tight, sixteenth, thirtySecond, sixteenthUp, wide })
                if (rt != null) { rt.Release(); Destroy(rt); }
            half = quarter = eighth = quarterUp = tight = sixteenth = thirtySecond = sixteenthUp = wide = null;
        }

        protected override void OnDestroy()
        {
            try { Free(); if (mesh != null) Destroy(mesh); if (ink != null) Destroy(ink); } catch (Exception) { }
            base.OnDestroy();
        }
    }
}
