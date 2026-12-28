using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace AdAspera
{
    /// <summary>
    /// Planets/TrueViews. The game finishes its backdrop picture (GameRenderer.RTParallax) before each frame is put together
    /// with the ship over it. When that backdrop is one of a planet's two scenes, this draws the planet over it instead:
    /// stars, globe, low-orbit view, light, haze and clouds, all from where the ship is (PlanetScene). Which scene the game
    /// has picked, its lights and its distances are left alone, so nothing but the picture changes and nothing is saved.
    /// </summary>
    [HarmonyPatch(typeof(GameRenderer), "OnPreRender")]
    internal static class PlanetView
    {
        private static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();
        private static Material paint;
        private static Mesh quad;

        /// <summary>One world as it was last lit: the shapes it is drawn with, and what they were worked out for.</summary>
        private sealed class Shapes
        {
            internal Mesh Disc, LowDisc, Halo, RingBack, RingFront;
            internal PlanetScene Scene;
            internal PlanetScene.Body Body;
            internal double Pixel;
        }
        private static readonly Shapes near = new Shapes(), far = new Shapes();     // the world the ship is at, and a moon's planet behind it
        private static bool broken;
        private static Vector2 drift;
        private static int driftFrame;
        // Two ways of drawing the same thing. The first look at each that ought to show something is read back: if it is black the next is tried, and after that the game's own picture is left alone.
        private static int way;
        private static bool seen;
        private static readonly HashSet<string> visited = new HashSet<string>();        // worlds the log has a line about
        private static float looked;                // and once a minute after that, whether it has gone black
        // A world that comes out black three looks running, a second apart, is left to the game's own picture until the game is started again.
        private static readonly Dictionary<string, int> blacks = new Dictionary<string, int>();
        private const int Blacks = 3;
        // When each picture was last wanted. One not wanted for five minutes is let go, and made again if the ship comes back.
        private static readonly Dictionary<string, float> wanted = new Dictionary<string, float>();
        private const float Keep = 300f;
        private static float swept;
        // A single odd frame, as in a fast time skip, must not blink the planet away: the last good view stands in for a moment.
        private const int Patience = 6;             // frames
        private static PlanetScene.Body lastBody;
        private static Ship lastShip;
        private static double lastX, lastY;         // the ship from the body's centre, AU
        private static int lastFrame = -100, held, told;
        private static CommandBuffer list;
        private static MaterialPropertyBlock block;
        private static readonly int MainTex = Shader.PropertyToID("_MainTex"), MainTexST = Shader.PropertyToID("_MainTex_ST"), Tint = Shader.PropertyToID("_Color"), ZTest = Shader.PropertyToID("unity_GUIZTestMode");

        private static void Postfix(GameRenderer __instance)
        {
            if (broken || Plugin.PlanetViews == null || !Plugin.PlanetViews.Value || !__instance.ShowParallax || GameRenderer.RTParallax == null) return;
            RenderTexture before = RenderTexture.active;
            bool pushed = false;
            try
            {
                if (Time.unscaledTime - swept > 30f) Sweep();
                string scene = ParallaxController.ActiveParallax;
                CondOwner crew = CrewSim.GetSelectedCrew();
                Ship ship = crew != null ? crew.ship : null;
                bool recent = lastBody != null && Time.frameCount - lastFrame <= 2 && held < Patience;       // drawn just now, and not already standing in for too long
                string odd = null;
                if (recent && (ship == null || ship.objSS == null) && lastShip != null && lastShip.objSS != null) { odd = "no crew ship"; ship = lastShip; }
                if (string.IsNullOrEmpty(scene) && recent) { odd = "no scene"; scene = ""; }
                if (scene == null || ship == null || ship.objSS == null || CrewSim.system == null || CrewSim.system.aBOs == null) return;
                PlanetScene.Body body = null;
                BodyOrbit bo = null, sol;
                foreach (PlanetScene.Body b in PlanetScene.Bodies)
                    if (CrewSim.system.aBOs.TryGetValue(b.Name, out bo) && bo != null && (bo.strParallax == scene || bo.strGravParallax == scene)) { body = b; break; }
                // In its planet's scene, or deep space, a moon or other world near by is the one the ship is at. The planet is still drawn, behind it, so nothing is lost as it takes over.
                // Of several, the one that looks largest.
                double most = double.MaxValue;
                foreach (PlanetScene.Body b in PlanetScene.Bodies)
                {
                    BodyOrbit its, over;
                    if (b.Parent == null || !CrewSim.system.aBOs.TryGetValue(b.Name, out its) || its == null) continue;
                    double radii = ship.objSS.GetDistance(its.dXReal, its.dYReal) * 149597872.0 / b.RadiusKm;
                    if (!(radii < Math.Min(b.Reach, most))) continue;
                    if (CrewSim.system.aBOs.TryGetValue(b.Parent, out over) && over != null && (over.strParallax == scene || over.strGravParallax == scene)) { body = b; bo = its; most = radii; }
                }
                if (body == null && recent && ship == lastShip && CrewSim.system.aBOs.TryGetValue(lastBody.Name, out bo) && bo != null) { body = lastBody; if (odd == null) odd = "scene " + scene; }
                int dark;
                if (body != null && blacks.TryGetValue(body.Name, out dark) && dark >= Blacks) return;
                double wx, wy, r;
                if (body == null || !CrewSim.system.aBOs.TryGetValue("Sol", out sol) || sol == null || !Sun.Bearing(ship, out wx, out wy, out r)) return;

                double px = ship.objSS.vPosx - bo.dXReal, py = ship.objSS.vPosy - bo.dYReal, sx = sol.dXReal - bo.dXReal, sy = sol.dYReal - bo.dYReal;
                double d = Math.Sqrt(px * px + py * py), s = Math.Sqrt(sx * sx + sy * sy);
                // A place it cannot have reached in a frame: more than a tenth nearer, further or round.
                double leap = Math.Sqrt((px - lastX) * (px - lastX) + (py - lastY) * (py - lastY));
                if (recent && body == lastBody && ship == lastShip && !(leap < 0.1 * Math.Sqrt(lastX * lastX + lastY * lastY)))
                {
                    odd = "place moved " + (leap * 149597872.0).ToString("0") + " km";
                    px = lastX; py = lastY; d = Math.Sqrt(px * px + py * py);
                }
                if (!(d > 0) || !(s > 0)) return;
                if (odd == null) held = 0;
                else
                {
                    held++;
                    if (told < 8) { told++; Plugin.Log.LogInfo("Planet view: kept through an odd frame (" + odd + "), " + (d * 149597872.0 - body.RadiusKm).ToString("0") + " km up, frame of " + Time.deltaTime.ToString("0.000") + " s, time x" + Time.timeScale.ToString("0") + "."); }
                }
                lastBody = body; lastShip = ship; lastX = px; lastY = py; lastFrame = Time.frameCount;
                RenderTexture to = GameRenderer.RTParallax;
                double aspect = (double)to.width / to.height, pixel = 1.0 / to.width;
                float turn = ParallaxController.fRotationWorld;                      // degrees the backdrop is turned against the ship
                // The planet is drawn in the direction it really lies in: "up" in its own frame, which turns with the ship and as the ship goes round it.
                double up, upBehind = 0;
                PlanetScene now = Place(body, ship, px, py, sx, sy, wx, wy, aspect, out up), then = null;
                PlanetScene.Body planet = now.Veil < 1.0 ? PlanetScene.Behind(body) : null;
                BodyOrbit po;
                if (planet != null && CrewSim.system.aBOs.TryGetValue(planet.Name, out po) && po != null)
                {
                    then = Place(planet, ship, px + bo.dXReal - po.dXReal, py + bo.dYReal - po.dYReal, sol.dXReal - po.dXReal, sol.dYReal - po.dYReal, wx, wy, aspect, out upBehind);
                    if (!(then.R > 0)) then = null;
                }
                Drift(ship, bo);
                if (d * 149597872.0 - body.RadiusKm < 5.0 * body.RadiusKm) Ready(body);

                if (paint == null) paint = new Material(Graphic.defaultGraphicMaterial) { hideFlags = HideFlags.HideAndDontSave };
                if (quad == null) quad = Quad();
                Build(near, body, now, pixel);
                if (then != null) Build(far, planet, then, pixel);

                // Something large should show: the disc, or haze and cloud all over.
                // Only where the sun lights most of what is seen: the night side is meant to be black.
                bool large = (now.R > 0.08 || now.Veil > 0.5) && now.CosPhase > 0.3;
                bool look = large && (!seen || Mathf.Abs(Time.unscaledTime - looked) > (visited.Contains(body.Name) && !blacks.ContainsKey(body.Name) ? 60f : 1f));
                string had = look ? Look(to) : null;
                float ztest = Shader.GetGlobalFloat(ZTest);
                GL.PushMatrix(); pushed = true;
                if (way == 0)
                {
                    if (list == null) { list = new CommandBuffer { name = "Ad Aspera planet view" }; block = new MaterialPropertyBlock(); }
                    list.Clear();
                    list.SetRenderTarget(to);
                    list.ClearRenderTarget(true, true, new Color(0f, 0f, 0f, 1f));
                    list.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0f, 1f, 0f, 1f, -1f, 1f));
                    list.SetGlobalFloat(ZTest, (float)CompareFunction.Always);
                }
                else
                {
                    Shader.SetGlobalFloat(ZTest, (float)CompareFunction.Always);
                    Graphics.SetRenderTarget(to);
                    GL.LoadOrtho();
                    GL.Clear(true, true, new Color(0f, 0f, 0f, 1f));
                }
                // Lengths in screen widths from the middle, turned with the backdrop, to LoadOrtho's 0 to 1.
                Matrix4x4 screen = Matrix4x4.Translate(new Vector3(0.5f, 0.5f, 0f)) * Matrix4x4.Scale(new Vector3(1f, (float)aspect, 1f));
                Matrix4x4 frame = screen * Matrix4x4.Rotate(Quaternion.AngleAxis(turn, Vector3.forward));
                float side = 1.01f * (float)Math.Sqrt(1.0 + 1.0 / (aspect * aspect));
                Matrix4x4 all = frame * Matrix4x4.Scale(new Vector3(side, side, 1f));
                float[] sky = new float[3];
                now.Sky(body, sky);
                if (now.Veil < 1.0)
                {
                    Draw(quad, all, Stock("Starfield_Transparent01.png"), Color.white, side, Vector2.zero);
                    if (then != null) World(far, planet, then, screen, upBehind);
                    World(near, body, now, screen, up);
                    float rocks = (float)PlanetScene.Smooth(0.8 * body.RocksFrom, 1.2 * body.RocksFrom, d * 149597872.0 - body.RadiusKm);
                    for (int i = 0; i < body.Rocks.Length; i++)
                        Draw(quad, all, Soft(body.Rocks[i]), new Color(1f, 1f, 1f, rocks), side, drift * (0.5f + 0.5f * i) + new Vector2(0.37f * i, 0.61f * i));
                }
                if (!body.Ground && now.Veil > 0.0 && now.Cloud < 1.0)
                    Draw(quad, all, Texture2D.whiteTexture, new Color(body.Haze[0] * sky[0], body.Haze[1] * sky[1], body.Haze[2] * sky[2], (float)now.Veil), 1f, Vector2.zero);
                if (now.Cloud > 0.0)
                {
                    Color c = new Color(sky[0], sky[1], sky[2], (float)now.Cloud);
                    Draw(quad, all, Soft(body.Sky), c, side, drift * 0.25f);
                    for (int i = 0; i < body.Clouds.Length; i++)                      // nearer layers go by faster, and each starts somewhere else
                        Draw(quad, all, Soft(body.Clouds[i]), c, side, drift * (0.5f + 0.5f * i) + new Vector2(0.37f * i, 0.61f * i));
                }
                if (way == 0) { list.SetGlobalFloat(ZTest, ztest); Graphics.ExecuteCommandBuffer(list); }
                else Shader.SetGlobalFloat(ZTest, ztest);
                if (look)
                {
                    string got = Look(to);
                    bool black = got.StartsWith("0 "), known = seen;
                    looked = Time.unscaledTime;
                    if (!black) blacks.Remove(body.Name);
                    else if (known)
                    {
                        blacks.TryGetValue(body.Name, out dark);
                        blacks[body.Name] = dark + 1;
                        if (dark + 1 >= Blacks) Plugin.Log.LogWarning("Planet view: " + body.Name + " came out black " + Blacks + " times running, so the game's own picture is used there until the game is started again.");
                    }
                    if (black || visited.Add(body.Name)) Plugin.Log.LogInfo("Planet view of " + body.Name + ", way " + (way + 1) + ": " + (black ? "nothing was drawn" : "drawn") + ". Lit points of 576: the game's " + had + ", ours " + got + ". " + scene + ", "
                        + (d * 149597872.0 - body.RadiusKm).ToString("0") + " km up, radius " + now.R.ToString("0.000") + ", centre " + now.Cy.ToString("0.000") + ", phase " + now.CosPhase.ToString("0.00") + ", low " + now.LowBlend.ToString("0.00")
                        + ", haze " + now.Veil.ToString("0.00") + "/" + now.Cloud.ToString("0.00") + ", screen " + to.width + "x" + to.height + ", " + SystemInfo.graphicsDeviceType + ", " + QualitySettings.activeColorSpace
                        + ", shader " + paint.shader.name + " (" + paint.passCount + "), depth test " + ztest + ", globe " + Ours(body.Globe).width + ", points " + near.Disc.vertexCount + (then != null ? ", " + planet.Name + " behind, radius " + then.R.ToString("0.000") : "") + ".");
                    if (!black) seen = true;
                    else if (!known && ++way > 1) { broken = true; Plugin.Log.LogWarning("Planet view: neither way of drawing shows anything here, so the game's own pictures are used."); }
                }
            }
            catch (Exception e) { broken = true; Report.Once("The planet view could not be drawn, the game's own is used", e); }
            finally
            {
                if (pushed) GL.PopMatrix();
                RenderTexture.active = before;
            }
        }

        /// <summary>How far the clouds have gone by, in screen widths: a slow wind, and the ship's own speed through them, held down so that they never blur.</summary>
        private static void Drift(Ship ship, BodyOrbit bo)
        {
            if (driftFrame == Time.frameCount) return;
            driftFrame = Time.frameCount;
            float dt = Mathf.Clamp(CrewSim.TimeElapsedScaled(), 0f, 0.1f);
            double vx = (ship.objSS.vVelX - bo.dVelX) * 149597872.0, vy = (ship.objSS.vVelY - bo.dVelY) * 149597872.0, v = Math.Sqrt(vx * vx + vy * vy);   // km/s
            double pace = v > 0 ? 0.08 / (v + 0.5) : 0.0;
            drift += new Vector2((float)(vx * pace) + 0.0025f, (float)(vy * pace) + 0.0006f) * dt;
            drift = new Vector2(Mathf.Repeat(drift.x, 8f), Mathf.Repeat(drift.y, 8f));       // every layer's share of 8 is a whole picture, or a whole picture and its mirror image
        }

        /// <summary>A world as it lies from the ship. px, py: the ship from its centre; sx, sy: the sun from its centre; wx, wy: the sun's bearing on the deck. up: how far its frame is turned, in radians.</summary>
        private static PlanetScene Place(PlanetScene.Body body, Ship ship, double px, double py, double sx, double sy, double wx, double wy, double aspect, out double up)
        {
            double d = Math.Sqrt(px * px + py * py), s = Math.Sqrt(sx * sx + sy * sy), bx, by;
            Sun.Deck(ship, -px / d, -py / d, out bx, out by);
            up = Math.Atan2(by, bx) - 0.5 * Math.PI;
            double fx = wx * Math.Cos(up) + wy * Math.Sin(up), fy = -wx * Math.Sin(up) + wy * Math.Cos(up);
            return PlanetScene.Lay(body, d * 149597872.0 - body.RadiusKm, aspect, RealAirPatch.On, fx, -fy, (px * sx + py * sy) / (d * s));
        }

        private static void World(Shapes m, PlanetScene.Body body, PlanetScene now, Matrix4x4 screen, double up)
        {
            Matrix4x4 at = screen * Matrix4x4.Rotate(Quaternion.AngleAxis((float)(up * 180.0 / Math.PI), Vector3.forward)) * Matrix4x4.Translate(new Vector3(0f, (float)-now.Cy, 0f)) * Matrix4x4.Scale(new Vector3((float)now.R, (float)-now.R, 1f));
            if (body.Ring != null) Draw(m.RingBack, at, Ours(body.Ring), Color.white, 1f, Vector2.zero);
            if (now.LowBlend < 1.0) Draw(m.Disc, at, body.Shape != null ? Cut(body) : Ours(body.Globe), new Color(body.Tint[0], body.Tint[1], body.Tint[2], 1f), 1f, Vector2.zero);
            if (now.LowBlend > 0.0) Draw(m.LowDisc, at, Ours(body.Low), new Color((body.LowTint ?? body.Tint)[0], (body.LowTint ?? body.Tint)[1], (body.LowTint ?? body.Tint)[2], (float)now.LowBlend), 1f, Vector2.zero);
            if (body.AirKm > 0) Draw(m.Halo, at, Texture2D.whiteTexture, Color.white, 1f, Vector2.zero);
            if (body.Ring != null) Draw(m.RingFront, at, Ours(body.Ring), new Color(1f, 1f, 1f, 1f - (float)now.LowBlend), 1f, Vector2.zero);
        }

        private static void Draw(Mesh mesh, Matrix4x4 at, Texture picture, Color colour, float scale, Vector2 offset)
        {
            if (way == 0)
            {
                block.SetTexture(MainTex, picture);
                block.SetVector(MainTexST, new Vector4(scale, scale, offset.x, offset.y));
                block.SetColor(Tint, colour);
                list.DrawMesh(mesh, at, paint, 0, 0, block);
                return;
            }
            paint.mainTexture = picture;
            paint.mainTextureScale = new Vector2(scale, scale);
            paint.mainTextureOffset = offset;
            paint.color = colour;
            if (paint.SetPass(0)) Graphics.DrawMeshNow(mesh, at);
        }

        /// <summary>How many of 32 by 18 points of the picture are not black, and how bright the brightest is.</summary>
        private static string Look(RenderTexture at)
        {
            RenderTexture was = RenderTexture.active, small = RenderTexture.GetTemporary(32, 18, 0, RenderTextureFormat.ARGB32);
            Texture2D t = new Texture2D(32, 18, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(at, small);
                RenderTexture.active = small;
                t.ReadPixels(new Rect(0, 0, 32, 18), 0, 0);
                int lit = 0, most = 0;
                foreach (Color32 c in t.GetPixels32()) { int v = Math.Max(c.r, Math.Max(c.g, c.b)); if (v > 5) lit++; if (v > most) most = v; }
                return lit + " (brightest " + most + ")";
            }
            finally
            {
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(small);
                UnityEngine.Object.Destroy(t);
            }
        }

        private static Mesh Quad()
        {
            Mesh m = new Mesh { name = "AdAsperaSky", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            return m;
        }

        /// <summary>The planet as rings of points, in radii, y down: the light goes on the points, so its edge is sharp at any size.</summary>
        private static void Build(Shapes m, PlanetScene.Body b, PlanetScene s, double pixel)
        {
            if (m.Disc != null && m.Body == b && m.Pixel == pixel && !s.Stale(m.Scene) && !(b.Shape != null && Math.Abs(s.R / m.Scene.R - 1) > 0.004 && s.Even > 0 && m.Scene.Even < 1)) return;
            double[] outline = null;
            double swell = 1, even = 0;
            if (b.Shape != null) { Cut(b); outline = outlines[b.Globe]; swell = PlanetScene.Swell(outline); even = s.Even; }
            m.Scene = s; m.Body = b; m.Pixel = pixel;
            double[] rings = s.Rings(b, pixel);
            int n = PlanetScene.Spokes + 1, count = rings.Length * n;
            int edge = 0;
            while (rings[edge] < 1.0) edge++;                                   // the first ring outside: the disc's picture has faded out there
            Vector3[] at = new Vector3[count];
            Vector2[] globe = new Vector2[count], low = new Vector2[count];
            Color[] lit = new Color[count], glow = new Color[count];
            float[] shade = new float[3], g = new float[4];
            for (int i = 0; i < rings.Length; i++)
                for (int j = 0; j < n; j++)
                {
                    double a = 2 * Math.PI * (j % PlanetScene.Spokes) / PlanetScene.Spokes, dx = Math.Cos(a), dy = Math.Sin(a), rho = rings[i];
                    int k = i * n + j;
                    double inner = Math.Min(rho, 1.0), lump = outline == null ? 1.0 : outline[j % PlanetScene.Spokes], reach = outline == null ? 1.0 : lump * swell + (1.0 - lump * swell) * even;
                    at[k] = new Vector3((float)(rho * reach * dx), (float)(rho * reach * dy), 0f);
                    globe[k] = new Vector2((float)(0.5 + 0.5 * inner * lump * dx), (float)(0.5 - 0.5 * inner * lump * dy));
                    low[k] = new Vector2((float)(0.5 + b.LowR * inner * dx), (float)(1.0 - (b.LowCy + b.LowR * inner * dy)));
                    s.Light(b, pixel, rho, dx, dy, shade, g);
                    lit[k] = new Color(shade[0], shade[1], shade[2], i < edge ? 1f : 0f);
                    glow[k] = new Color(g[0], g[1], g[2], g[3]);
                }
            Fill(ref m.Disc, "AdAsperaGlobe", at, globe, lit, edge, n);
            Fill(ref m.LowDisc, "AdAsperaLowOrbit", at, low, lit, edge, n);
            Fill(ref m.Halo, "AdAsperaHaze", at, globe, glow, rings.Length - 1, n);
            if (b.Ring != null) { Rings(b, s, ref m.RingFront, 0); Rings(b, s, ref m.RingBack, Math.PI); }
        }

        private static void Rings(PlanetScene.Body b, PlanetScene s, ref Mesh m, double from)
        {
            const int n = PlanetScene.RingSpokes / 2 + 1, steps = PlanetScene.RingSteps;
            Vector3[] at = new Vector3[(steps + 1) * n];
            Vector2[] uv = new Vector2[at.Length];
            Color[] lit = new Color[at.Length];
            for (int i = 0; i <= steps; i++)
                for (int j = 0; j < n; j++)
                {
                    double x, y, light, out01 = (double)i / steps;
                    s.RingAt(b, b.RingIn + (b.RingOut - b.RingIn) * out01, from + Math.PI * j / (n - 1), out x, out y, out light);
                    int k = i * n + j;
                    at[k] = new Vector3((float)x, (float)y, 0f);
                    uv[k] = new Vector2((float)(0.002 + 0.996 * out01), 0.5f);
                    lit[k] = new Color((float)light, (float)light, (float)light, 1f);
                }
            Fill(ref m, "AdAsperaRings", at, uv, lit, steps, n);
        }

        private static void Fill(ref Mesh m, string name, Vector3[] at, Vector2[] uv, Color[] colours, int bands, int n)
        {
            if (m == null) m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            else m.Clear();
            int[] t = new int[bands * (n - 1) * 6];
            int k = 0;
            for (int i = 0; i < bands; i++)
                for (int j = 0; j < n - 1; j++)
                {
                    int a = i * n + j, c = a + n;
                    t[k++] = a; t[k++] = c; t[k++] = a + 1; t[k++] = a + 1; t[k++] = c; t[k++] = c + 1;
                }
            m.vertices = at; m.uv = uv; m.colors = colours; m.triangles = t;
        }

        private static Texture2D Stock(string name)
        {
            Texture2D t = DataHandler.LoadPNG(name, false);
            if (t != null && t.wrapMode != TextureWrapMode.Repeat) t.wrapMode = TextureWrapMode.Repeat;
            return t;
        }

        // The game's cloud pictures are 640 pixels wide and are stretched over the whole screen. These are larger, softened copies,
        // worked out beside the game and handed over one a frame. Until one is ready the game's own is drawn. Its larger ones
        // (ground, the giants' clouds) are copied at their own size, to be drawn smoothly; the game's are never changed.
        private sealed class Copy { internal int W, H, Times; internal bool Mirror; internal volatile byte[] Done; internal Texture2D Picture; }
        private static readonly Dictionary<string, Copy> soft = new Dictionary<string, Copy>();
        private static int handed;

        /// <summary>Lets go of the pictures not wanted for a while: a world's take tens of megabytes.</summary>
        private static void Sweep()
        {
            swept = Time.unscaledTime;
            List<string> old = null;
            foreach (KeyValuePair<string, float> k in wanted) if (swept - k.Value > Keep) (old ?? (old = new List<string>())).Add(k.Key);
            if (old == null) return;
            foreach (string name in old)
            {
                Copy c;
                Texture2D t;
                if (soft.TryGetValue(name, out c))
                {
                    if (c.Picture == null) continue;            // still being made, or the game's own is used: nothing of ours to free
                    UnityEngine.Object.Destroy(c.Picture);
                    soft.Remove(name);
                    handed--;
                }
                if (pictures.TryGetValue(name, out t)) { if (t != null) UnityEngine.Object.Destroy(t); pictures.Remove(name); }
                wanted.Remove(name);
            }
        }

        private static void Ready(PlanetScene.Body body)
        {
            Ask(body.Sky, body.Mirror);
            foreach (string c in body.Clouds) Ask(c, false);
            foreach (string c in body.Rocks) Ask(c, false);
            if (handed == soft.Count) return;
            foreach (KeyValuePair<string, Copy> k in soft)
            {
                Copy c = k.Value;
                if (c.Done == null || c.Picture != null) continue;
                Texture2D t = new Texture2D(c.W * c.Times, c.H * c.Times, TextureFormat.RGBA32, false) { name = "AdAspera" + k.Key, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = c.Mirror ? TextureWrapMode.Mirror : TextureWrapMode.Repeat };
                t.LoadRawTextureData(c.Done);
                t.Apply(false, true);
                c.Picture = t; c.Done = null; handed++;
                return;
            }
        }

        private static void Ask(string name, bool mirror)
        {
            wanted[name] = Time.unscaledTime;
            if (soft.ContainsKey(name)) return;
            Copy c = new Copy();
            soft[name] = c;
            Texture2D t = Stock(name);
            if (t == null || !t.isReadable || t.width > 4096 || t.height > 4096) { handed++; return; }      // another mod's larger picture is used as it is
            Color32[] p = t.GetPixels32();
            c.W = t.width; c.H = t.height; c.Mirror = mirror; c.Times = Math.Max(c.W, c.H) <= 1024 ? 3 : 1;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    byte[] b = new byte[p.Length * 4];
                    for (int i = 0; i < p.Length; i++) { b[4 * i] = p[i].r; b[4 * i + 1] = p[i].g; b[4 * i + 2] = p[i].b; b[4 * i + 3] = p[i].a; }
                    c.Done = c.Times == 1 ? b : Enlarge.Repeating(b, c.W, c.H, c.Times);
                }
                catch (Exception e) { Report.Once("A cloud picture could not be softened, the game's own is used", e); }
            });
        }

        private static Texture2D Soft(string name)
        {
            Copy c;
            wanted[name] = Time.unscaledTime;
            return soft.TryGetValue(name, out c) && c.Picture != null ? c.Picture : Stock(name);
        }

        private static readonly Dictionary<string, double[]> outlines = new Dictionary<string, double[]>();

        /// <summary>A lumpy moon's picture, cut out by its mask.</summary>
        private static Texture2D Cut(PlanetScene.Body b)
        {
            Texture2D t;
            string name = b.Shape;
            wanted[name] = Time.unscaledTime;
            if (pictures.TryGetValue(name, out t) && t != null && outlines.ContainsKey(b.Globe)) return t;
            Texture2D colour = Load(b.Globe, false), mask = Load(name, false);
            try
            {
                int w = colour.width, h = colour.height;
                if (mask.width != w || mask.height != h) throw new InvalidDataException(name);
                Color32[] p = colour.GetPixels32(), m = mask.GetPixels32();
                for (int i = 0; i < p.Length; i++) p[i].a = m[i].r;
                outlines[b.Globe] = PlanetScene.Outline((x, y) => m[Mathf.Clamp((int)((0.5 - 0.5 * y) * h), 0, h - 1) * w + Mathf.Clamp((int)((0.5 + 0.5 * x) * w), 0, w - 1)].r / 255.0);
                t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                t.SetPixels32(p);
                t.Apply(true, true);
            }
            finally { UnityEngine.Object.Destroy(colour); UnityEngine.Object.Destroy(mask); }
            pictures[name] = t;
            return t;
        }

        private static Texture2D Ours(string name)
        {
            Texture2D t;
            wanted[name] = Time.unscaledTime;
            if (pictures.TryGetValue(name, out t) && t != null) return t;
            t = Load(name, true);
            pictures[name] = t;
            return t;
        }

        private static Texture2D Load(string name, bool mips)
        {
            byte[] data;
            using (Stream s = typeof(PlanetView).Assembly.GetManifestResourceStream(name))
            {
                if (s == null) throw new FileNotFoundException(name);
                data = new byte[s.Length];
                int got = 0, more;
                while (got < data.Length && (more = s.Read(data, got, data.Length - got)) > 0) got += more;
            }
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGB24, mips) { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (!t.LoadImage(data)) throw new InvalidDataException(name);
            t.filterMode = FilterMode.Trilinear;
            t.wrapMode = TextureWrapMode.Mirror;
            return t;
        }
    }
}
