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

    /// <summary>What the tube is asked to show: which view, of which plant, at which rate.</summary>
    internal sealed class TubeScene
    {
        public int View;                        // 0 CYCLE, 1 ORDER, 2 PERF, 3 THERMAL
        public bool Trial;                      // a trial build (SIM) rather than the running plant (LIVE)
        public bool Burning = true;             // LIVE only: the plant is really turning over at this rate. A trial always runs.
        public int Feeders, FeedersOn, Lasers, LasersLit, Capacitors, Regulators, Pumps, PumpsOn;
        public TorchRate Rate;
        public PlantOutput[] Rows;              // this plant at each of the four rates
        public PlantOutput[] Ref, Actual;       // the factory plant and the ship's own, for the comparison rows; null when not asked for
        public PlantOutput Now { get { return Rows != null && Rows.Length == 4 ? Rows[(int)Rate] : new PlantOutput(); } }
    }

    /// <summary>
    /// The engineering screen's tube: the Sulaiman reactor performance simulator of design R19, drawn as a
    /// vector tube would draw it, letters included. Four views of one plant:
    ///   CYCLE    the plant turning over, slowed as under a strobe: capacitor banks and the laser rail, the heads
    ///            over the chamber, feeders A and B, the nozzle and its coils, the coolant branches, and the
    ///            eight-beat firing order along the bottom. Every head on a feeder fires on its pellet together.
    ///   ORDER    the eight beats as a chart: which feeder feeds and which heads fire on each.
    ///   PERF     the plant's figures at all four rates, with the factory plant and the ship's own to compare.
    ///   THERMAL  the same table for heat against cooling.
    ///
    /// The picture can be bowed, as a tube is by a strong field beside it: Gauss() sets it, Degauss() swings
    /// it back square. It is only the picture.
    ///
    /// Nothing here knows the game or how it is shown: it is handed a scene and a clock, and lays down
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

        private TubeScene scene = new TubeScene();
        public double Clock;           // beats turned: eight to a round of the firing order
        public double Flow;            // the coolant's travelling marks
        private float last = -1f;

        private float bias;            // how far the picture is bowed, 0 = square
        private float swingFrom, swingAt = -10f;
        public float Bow, Swell;       // this frame's
        public float Beam = 1f;        // the beam's brightness this frame: a tube never holds quite steady
        private Vector2 mid; private float halfW, halfH;
        private ITubeSink sink;

        // The drawing is set out on the simulator's own sheet, 416 high with y running down, and as wide as the glass allows.
        private float sx, sy, k, wide, line;

        public bool Trial { get { return scene.Trial; } }

        public void Show(TubeScene s) { if (s != null) scene = s; }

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

        private const float SwingTime = 2.4f;                           // the recording: a thump, then a hum dying over about two seconds

        /// <summary>Moves the picture on to this moment. Held, the cycle stands still (the game is paused), though a swing still plays out.</summary>
        public void Tick(float now, bool held)
        {
            float dt = last >= 0f ? Math.Max(0f, Math.Min(now - last, 0.25f)) : 0f;
            PlantOutput o = scene.Now;
            bool turning = o.Valid && (scene.Trial || scene.Burning);
            if (turning && !held)
            {
                // Slowed as under a strobe, so each beat can be followed: two feeders turn over twice as fast as one.
                Clock += dt * (scene.Rate == TorchRate.Standby ? 1.6 : (o.FeedersRunning >= 2 ? 1.45 : 0.725));
                Flow += dt * 0.6;
            }
            last = now;
            float t = now - swingAt;
            if (t >= 0f && t < SwingTime)
            {
                Bow = swingFrom * Mathf.Exp(-2.0f * t) * Mathf.Cos(2f * Mathf.PI * 2.6f * t);
                Swell = 0.05f * swingFrom * Mathf.Exp(-5f * t) * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 5f));
            }
            else { Bow = bias; Swell = 0f; }
            Beam = 0.92f + 0.08f * Mathf.PerlinNoise(now * 11f, 0.37f) - (turning ? 0.03f * Mathf.PerlinNoise(now * 40f, 7.1f) : 0f);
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

        private static readonly string[] RateNames = { "STANDBY", "QUARTER", "HALF", "FULL" };

        public void Draw(ITubeSink to, Rect r)
        {
            sink = to;
            float w = r.width, h = r.height;
            if (w < 10f || h < 10f) return;
            mid = r.center; halfW = w * 0.5f; halfH = h * 0.5f;
            line = Mathf.Max(0.8f, h * 0.0031f);
            k = h / 416f; sx = r.xMin; sy = r.yMax; wide = w / k;

            // The graticule is dotted, as on the nav console's display: the same phosphor, laid a dot at a time, inside the border.
            float cell = 32f, pitch = 416f / 94f, dot = pitch * 0.36f;
            for (float x = 7f + cell; x < wide - 9f; x += cell) for (float y = 7f + pitch * 0.5f; y < 409f - dot; y += pitch) L(x, y, x, y + dot, 0.9f, Grid);
            for (float y = 7f + cell; y < 407f; y += cell) for (float x = 7f + pitch * 0.5f; x < wide - 7f - dot; x += pitch) L(x, y, x + dot, y, 0.9f, Grid);
            Box(7f, 7f, wide - 7f, 409f, 0.7f, Dim);

            switch (scene.View)
            {
                case 1: Order(); break;
                case 2: Table(false); break;
                case 3: Table(true); break;
                default: Cycle(); break;
            }
        }

        private string Mark { get { return scene.Trial ? "SIM" : "LIVE"; } }

        private int Sockets { get { return 2 + scene.Lasers + scene.Capacitors + scene.Feeders + scene.Regulators + scene.Pumps; } }

        /// <summary>The beat in hand, how far through it, and what fires on it (Feeder -1: a silent beat).</summary>
        private PlantBeat Beat(PlantOutput o, out int i, out float t)
        {
            i = (int)(Math.Floor(Clock) % 8.0); if (i < 0) i += 8;
            t = (float)(Clock - Math.Floor(Clock));
            PlantBeat none; none.Feeder = -1; none.Heads = 0;
            return o.Valid && o.Order != null && o.Order.Length == 8 ? o.Order[i] : none;
        }

        private string Phase(PlantOutput o, PlantBeat e, float t)
        {
            bool m = scene.Rate != TorchRate.Standby;
            if (!o.Valid) return "IGNITION INHIBITED";
            if (!scene.Trial && !scene.Burning) return "HOLD";
            if (e.Feeder < 0) return m ? "RECOVERY" : "STANDBY";
            if (t < 0.30f) return "INJECTION  " + (char)('A' + e.Feeder);
            if (t < 0.50f) return "IGNITION  X" + e.Heads;
            if (t < 0.68f) return "CONFINEMENT";
            return m ? "EXHAUST" : "CYCLE CLOSED";
        }

        // ---------------------------------------------------------------- CYCLE

        private void Cycle()
        {
            PlantOutput o = scene.Now;
            int beat; float t;
            PlantBeat e = Beat(o, out beat, out t);
            bool m = scene.Rate != TorchRate.Standby, live = o.Valid && (scene.Trial || scene.Burning);
            bool shot = live && e.Feeder >= 0, pri = shot && t >= 0.30f && t < 0.50f;
            int F = Mathf.Clamp(scene.Feeders, 0, 3), Ln = Mathf.Clamp(scene.Lasers, 0, 6), P = Mathf.Clamp(scene.Pumps, 0, 6), C = Mathf.Clamp(scene.Capacitors, 0, 3);
            float right = wide - 30f, stretch = (right - 547f) / 343f;          // the nozzle runs out to the glass edge
            const float cx = 382f, cy = 196f;

            Dashed(20f, cy, wide - 20f, cy, 10f, 7f, 0.6f, Faint);
            Text(25f, 37f, Mark + " / " + RateNames[(int)scene.Rate], 15f, -1, Bright);
            Text(wide - 27f, 37f, Phase(o, e, t), 21f, 1, Bright);
            Text(wide - 27f, 65f, !m ? "09:00   X108" : Sockets + " / 12 SOCKETS", 16f, 1, Dim);

            // ---- capacitor banks and the laser rail
            float gap = Ln > 3 ? 64f : 85f;
            float lastHead = cx + (Ln - 1) * 0.5f * gap;
            if (Ln > 0 && C > 0)
            {
                L(198f, 23f, lastHead, 23f, 0.9f, Dim); L(lastHead, 23f, lastHead, 47f, 0.9f, Dim);
                L(198f, 70f, 262f, 70f, 0.9f, Dim); L(262f, 70f, 262f, 47f, 0.9f, Dim); L(262f, 47f, lastHead, 47f, 0.9f, Dim);
            }
            for (int j = 0; j < C; j++)
            {
                float x = 188f + j * 45f;
                // Charged until the heads fire, drawn down by the shot, filling again through the exhaust.
                float q = !shot || t < 0.30f ? 1f : Mathf.Min(1f, 0.52f + Mathf.Max(0f, t - 0.68f) * 2.9f);
                Box(x, 23f, x + 30f, 70f, 1.1f, Bright);
                for (int n = 0; n < 6; n++) L(x + 6f, 61f - 6f * n, x + 24f, 61f - 6f * n, 2.2f, q * 6f > n ? Bright : Faint);
            }

            // ---- nozzle and containment
            Color32 body = live ? Bright : Dim;
            Arc(cx, cy, 93f, 24.1f, 335.9f, 1.4f, body, 60);
            L(467f, 158f, 547f, 158f, 1.4f, body); L(467f, 234f, 547f, 234f, 1.4f, body);
            Curve(547f, 158f, 547f + 145f * stretch, 84f, right, 84f, 1.4f, body);
            Curve(547f, 234f, 547f + 145f * stretch, 308f, right, 308f, 1.4f, body);
            Curve(550f, 163f, 547f + 144f * stretch, 110f, right - 15f, 110f, 0.8f, Dim);
            Curve(550f, 229f, 547f + 144f * stretch, 282f, right - 15f, 282f, 0.8f, Dim);
            Arc(cx, cy, 84f, 0f, 360f, 0.6f, Dim, 48);
            for (int j = 0; j < 16; j++) Arc(cx, cy, 78f, j * 22.5f - 8.5f, j * 22.5f + 8.5f, 2.2f, pri ? Hot : (o.CryoLoad > 1.0 + 1e-9 && live && m ? Hot : body), 4);
            bool venting = shot && m && t > 0.68f;
            for (int j = 0; j < 5; j++)
            {
                float x = 486f + j * 12f;
                Box(x, 152f, x + 7f, 240f, 1f, body);
                if (venting) L(x + 3.5f, 156f, x + 3.5f, 236f, 2.6f, Bright);
            }
            if (!m && o.Valid) L(476f, 159f, 476f, 233f, 2.6f, Hot);          // the exhaust, shut

            // ---- laser heads, in a rank over the chamber
            for (int j = 0; j < Ln; j++)
            {
                float x = cx + (j - (Ln - 1) * 0.5f) * gap;
                bool ok = j < scene.LasersLit, on = pri && ok && (m ? j % Math.Max(1, o.FeedersRunning) == e.Feeder : j == 0);      // the heads are shared between the feeders in turn
                if (ok) L(x, 47f, x, 69f, 0.9f, Bright); else Dashed(x, 47f, x, 69f, 3f, 5f, 0.8f, Dim);
                L(x, 90f, cx, cy, on ? 1.7f : 0.8f, on ? Hot : (ok ? Faint : Grid));
                Box(x - 22f, 69f, x + 22f, 90f, 1.1f, on ? Hot : (ok ? Bright : Dim));
                if (ok) L(x - 12f, 80f, x + 12f, 80f, on ? 3.2f : 1.7f, on ? Hot : Bright);
                else L(x - 20f, 67f, x + 20f, 92f, 1f, Dim);
            }

            // ---- feeders A and B
            for (int j = 0; j < F; j++)
            {
                float y = cy + (j - (F - 1) * 0.5f) * 76f;
                bool works = j < scene.FeedersOn && o.Valid, on = shot && j == e.Feeder;
                Color32 col = on ? Hot : (works ? Bright : Dim);
                L(60f, y - 17f, 168f, y - 17f, 1.1f, col); L(168f, y - 17f, 187f, y, 1.1f, col); L(187f, y, 168f, y + 17f, 1.1f, col);
                L(168f, y + 17f, 60f, y + 17f, 1.1f, col); L(60f, y + 17f, 60f, y - 17f, 1.1f, col);
                Text(114f, y + 6f, ((char)('A' + j)).ToString(), 18f, 0, col);
                Dashed(187f, y, cx, cy, 4f, 7f, 0.8f, on ? Bright : Faint);
                if (!works) L(115f, y + 18f, 165f, y - 18f, 1f, Dim);
                if (on && t < 0.30f)
                {
                    float u = t / 0.30f;
                    for (int n = 5; n >= 1; n--)
                    {
                        float b0 = Mathf.Max(0f, u - 0.05f * n), b1 = Mathf.Max(0f, u - 0.05f * (n - 1));
                        L(187f + 195f * b0, y + (cy - y) * b0, 187f + 195f * b1, y + (cy - y) * b1, 1.8f, Fade(Bright, 0.7f * (1f - n / 6f)), false);
                    }
                    Spot(187f + 195f * u, y + (cy - y) * u, 3.4f, Hot);
                }
            }

            // ---- the shot at the focus, and what leaves down the nozzle
            if (shot && t >= 0.30f && t < 0.68f)
            {
                float rr = pri ? 10f + 6f * e.Heads : 8f;
                Spot(cx, cy, rr * 0.9f, Fade(Hot, pri ? 0.55f : 0.3f));
                Arc(cx, cy, rr, 0f, 360f, 1.4f, Hot, 24);
                L(344f, cy, 420f, cy, 0.9f, Hot); L(cx, 158f, cx, 234f, 0.9f, Hot);
            }
            if (venting)
            {
                float u = (t - 0.68f) / 0.32f, x = cx + (right - 13f - cx) * u, fade = Mathf.Min(1f, (1f - u) * 5f);
                for (int j = 0; j < 4; j++)
                    Oval(x - j * 24f * u, cy, 10f + u * (52f - j * 8f), 5f + u * (e.Heads > 1 ? 29f : 19f), 1.2f, Fade(Hot, fade * (1f - j * 0.23f)));
            }

            // ---- the coolant: one branch a pump, side by side
            if (P > 0)
            {
                float start = 373f - (P - 1) * 29f, end = 373f + (P - 1) * 29f;
                Color32 pipe = scene.PumpsOn > 0 ? Bright : Dim;
                L(319f, 265f, 319f, 312f, 1f, pipe); L(458f, 249f, 458f, 312f, 1f, pipe);
                L(Mathf.Min(319f, start), 312f, Mathf.Max(458f, end), 312f, 1f, pipe);
                L(end, 382f, 222f, 382f, 1f, pipe); L(222f, 382f, 222f, 287f, 1f, pipe); L(222f, 287f, 300f, 240f, 1f, pipe);
                for (int j = 0; j < P; j++)
                {
                    float x = start + 58f * j;
                    bool works = j < scene.PumpsOn;
                    L(x, 312f, x, 330f, 1f, works ? pipe : Dim); L(x, 364f, x, 382f, 1f, works ? pipe : Dim);
                    Arc(x, 347f, 17f, 0f, 360f, 1.1f, works ? Bright : Dim, 22);
                    if (works) for (int n = 0; n < 6; n++)
                    {
                        float a = n * 60f * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        L(x, 347f, x + sa * 13f, 347f - ca * 13f, 0.8f, Bright);
                        L(x + sa * 10f - ca * 4f, 347f - ca * 10f - sa * 4f, x + sa * 6f, 347f - ca * 6f, 0.8f, Bright);
                        L(x + sa * 10f + ca * 4f, 347f - ca * 10f + sa * 4f, x + sa * 6f, 347f - ca * 6f, 0.8f, Bright);
                    }
                    else { L(x - 16f, 331f, x + 16f, 363f, 1f, Dim); L(x - 16f, 363f, x + 16f, 331f, 1f, Dim); }
                    if (works && live) Spot(x, 313f + (float)((Flow + j * 0.37) % 1.0) * 68f, 1.6f, Hot);
                }
            }

            // ---- the firing order, eight beats
            float shift = wide - 920f;
            Text(26f, 389f, !o.Valid ? "INHIBITED" : (!live ? "HOLD" : "STROBE"), 16f, -1, Dim);
            Text(894f + shift, 346f, "ORDER   " + (beat + 1) + " / 8", 15f, 1, Dim);
            for (int j = 0; j < 8; j++)
            {
                float x = 572f + shift + j * 42f;
                bool here = live && beat == j;
                Box(x - 17f, 358f, x + 17f, 392f, here ? 1.3f : 0.8f, here ? Hot : Dim);
                PlantBeat b = o.Valid && o.Order != null && o.Order.Length == 8 ? o.Order[j] : default(PlantBeat);
                if (o.Valid && o.Order != null && b.Feeder >= 0)
                {
                    Text(x, 381f, ((char)('A' + b.Feeder)).ToString(), 17f, 0, here ? Hot : Bright);
                    if (b.Heads > 1) L(x - 10f, 387f, x + 10f, 387f, 1.2f, here ? Hot : Bright);
                }
                else L(x - 2f, 375f, x + 2f, 375f, 1.4f, Dim);
            }
        }

        // ---------------------------------------------------------------- ORDER

        private void Order()
        {
            PlantOutput o = scene.Now;
            int beat; float t;
            PlantBeat e = Beat(o, out beat, out t);
            bool m = scene.Rate != TorchRate.Standby, live = o.Valid && (scene.Trial || scene.Burning);
            int F = Mathf.Clamp(scene.Feeders, 1, 3), Ln = Mathf.Clamp(scene.Lasers, 1, 6);
            float shift = (wide - 920f) * 0.5f;
            Text(24f, 40f, Mark + "   /   " + RateNames[(int)scene.Rate], 18f, -1, Bright);
            Text(wide - 25f, 40f, Phase(o, e, t), 18f, 1, Bright);
            L(24f, 60f, wide - 24f, 60f, 0.7f, Dim);
            int rows = 1 + F + Ln;
            float dy = 242f / (rows - 1);
            for (int j = 0; j < rows; j++)
            {
                string label = j == 0 ? "BEAT" : (j <= F ? "FEED " + (char)('A' + j - 1) : "LASER " + (j - F));
                Text(27f, 94f + j * dy, label, 16f, -1, j == 0 ? Dim : Bright);
                Dashed(150f + shift, 87f + j * dy, 894f + shift, 87f + j * dy, 3f, 6f, 0.6f, Faint);
            }
            for (int j = 0; j < 8; j++)
            {
                float x = 196f + shift + 93f * j;
                if (live && beat == j) Box(x - 38f, 68f, x + 38f, 355f, 1.1f, Hot);
                Text(x, 94f, (j + 1).ToString(), 20f, 0, Dim);
                if (!o.Valid || o.Order == null || o.Order[j].Feeder < 0) continue;
                PlantBeat b = o.Order[j];
                L(x - 11f, 87f + (1 + b.Feeder) * dy, x + 11f, 87f + (1 + b.Feeder) * dy, 3.4f, Hot);
                // The heads are shared between the feeders in turn: head h fires on feeder h mod (feeders running).
                for (int h = 0; h < o.HeadsLit && h < Ln; h++)
                    if (!m ? h == 0 : h % Math.Max(1, o.FeedersRunning) == b.Feeder) { Arc(x, 87f + (1 + F + h) * dy, 8f, 0f, 360f, 1.3f, Hot, 16); Spot(x, 87f + (1 + F + h) * dy, 4.5f, Bright); }
            }
            Text(27f, 390f, "- FEED     O HEAD FIRES", 15f, -1, Dim);
            Text(wide - 30f, 390f, !m ? "09:00   X108" : Num(o.Ignition, 1) + " HEADS / PELLET", 15f, 1, Dim);
        }

        // ---------------------------------------------------------------- PERF and THERMAL

        private static string Num(double v, int places)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "--";
            return v.ToString(places == 0 ? "0" : (places == 1 ? "0.0" : (places == 2 ? "0.00" : "0.000")), System.Globalization.CultureInfo.InvariantCulture);
        }

        private float[] cols;

        private void Row(float y, string label, string[] vals, Color32 color)
        {
            Text(21f, y, label, 16f, -1, color);
            for (int i = 0; i < vals.Length && i < 4; i++) Text(cols[i], y, vals[i], 17f, 0, color);
        }

        private static string[] Each(PlantOutput[] rows, Func<PlantOutput, string> pick)
        {
            string[] a = new string[4];
            for (int i = 0; i < 4; i++) a[i] = rows != null && i < rows.Length && rows[i].Valid ? pick(rows[i]) : "--";
            return a;
        }

        private static string[] Summary(PlantOutput b)
        {
            if (!b.Valid) return new[] { "--", "--", "--", "--" };
            return new[] { Num(b.Thrust / 1e6, 3), Num(b.He3 * 3600.0, 2), Num(b.ExhaustSpeed / 1000.0, 0), Num(b.CryoLoad * 100.0, 1) };
        }

        private void Table(bool thermal)
        {
            float span = wide - 920f;
            cols = new[] { 280f + span * 0.25f, 450f + span * 0.5f, 623f + span * 0.75f, 807f + span };
            int m = (int)scene.Rate;
            Text(22f, 32f, Mark + " / " + (thermal ? "COOLING" : "PERFORMANCE"), 16f, -1, Bright);
            Text(wide - 28f, 32f, Sockets + " / 12 SOCKETS", 16f, 1, Dim);
            Box(cols[m] - 78f, 47f, cols[m] + 78f, 284f, 1.1f, Bright);
            Row(75f, "FEED RATE", RateNames, Bright);
            PlantOutput[] all = scene.Rows;
            if (thermal)
            {
                Row(119f, "BASE %", Each(all, b => Num(b.BaseLoad * 100.0, 1)), Bright);
                Row(158f, "EXTRA HEADS %", Each(all, b => Num(b.HeadLoad * 100.0, 1)), Bright);
                Row(197f, "CRYO %", Each(all, b => Num(b.CryoLoad * 100.0, 1)), Bright);
                Row(236f, "MARGIN %", Each(all, b => Num(100.0 - b.CryoLoad * 100.0, 1)), Bright);
                Row(275f, "THRUST MN", Each(all, b => Num(b.Thrust / 1e6, 3)), Bright);
            }
            else
            {
                Row(119f, "THRUST MN", Each(all, b => Num(b.Thrust / 1e6, 3)), Bright);
                Row(158f, "HE3 KG/H", Each(all, b => Num(b.He3 * 3600.0, 2)), Bright);
                Row(197f, "EXHAUST KM/S", Each(all, b => Num(b.ExhaustSpeed / 1000.0, 0)), Bright);
                Row(236f, "HEADS/PELLET", Each(all, b => Num(b.Ignition, 1)), Bright);
                Row(275f, "CRYO %", Each(all, b => Num(b.CryoLoad * 100.0, 1)), Bright);
            }
            L(20f, 291f, wide - 21f, 291f, 0.7f, Dim);
            Row(316f, RateNames[m], new[] { "MN", "HE3 KG/H", "KM/S", "CRYO %" }, Dim);
            Row(341f, Mark, Summary(scene.Now), Bright);
            if (scene.Ref != null && scene.Ref.Length == 4) Row(368f, ". . REF", Summary(scene.Ref[m]), Dim);
            if (scene.Actual != null && scene.Actual.Length == 4) Row(395f, "- - ACTUAL", Summary(scene.Actual[m]), Dim);
        }

        // ---------------------------------------------------------------- the sheet: the simulator's own coordinates, y down

        private Vector2 At(float x, float y) { return new Vector2(sx + x * k, sy - y * k); }

        /// <summary>A stroke on the sheet. Width is in the tube's own line widths.</summary>
        private void L(float x0, float y0, float x1, float y1, float width, Color32 color, bool ends = true) { Line(At(x0, y0), At(x1, y1), line * width, color, ends); }

        private void Box(float x0, float y0, float x1, float y1, float width, Color32 color)
        {
            L(x0, y0, x1, y0, width, color); L(x1, y0, x1, y1, width, color); L(x1, y1, x0, y1, width, color); L(x0, y1, x0, y0, width, color);
        }

        private void Dashed(float x0, float y0, float x1, float y1, float on, float off, float width, Color32 color)
        {
            float dx = x1 - x0, dy = y1 - y0, len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.01f) return;
            dx /= len; dy /= len;
            for (float d = 0f; d < len; d += on + off)
            {
                float e = Mathf.Min(len, d + on);
                L(x0 + dx * d, y0 + dy * d, x0 + dx * e, y0 + dy * e, width, color, false);
            }
        }

        /// <summary>An arc about a point of the sheet, in degrees counted anticlockwise from the right as seen on the glass.</summary>
        private void Arc(float cx, float cy, float radius, float fromDeg, float toDeg, float width, Color32 color, int steps)
        {
            Ring(At(cx, cy), radius * k, line * width, color, steps, fromDeg, toDeg);
        }

        private void Oval(float cx, float cy, float rx, float ry, float width, Color32 color)
        {
            const int steps = 22;
            float px = cx + rx, py = cy;
            for (int i = 1; i <= steps; i++)
            {
                float a = i * 2f * Mathf.PI / steps, x = cx + Mathf.Cos(a) * rx, y = cy + Mathf.Sin(a) * ry;
                L(px, py, x, y, width, color, false);
                px = x; py = y;
            }
        }

        /// <summary>A curve from one point to another, pulled toward a third between them.</summary>
        private void Curve(float x0, float y0, float xc, float yc, float x1, float y1, float width, Color32 color)
        {
            const int steps = 14;
            float px = x0, py = y0;
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps, u = 1f - t;
                float x = u * u * x0 + 2f * u * t * xc + t * t * x1, y = u * u * y0 + 2f * u * t * yc + t * t * y1;
                L(px, py, x, y, width, color, false);
                if (color.a == 255 && i < steps) sink.Dot(Bend(At(x, y)), line * width * 0.5f, Lit(color));
                px = x; py = y;
            }
        }

        private void Spot(float x, float y, float radius, Color32 color) { Disc(At(x, y), radius * k, color, 8); }

        // ---------------------------------------------------------------- lettering: the beam writes it, a stroke at a time

        // Each letter is a few strokes on a grid four wide and six high; a pair of digits is a point, a comma lifts the beam.
        private static readonly System.Collections.Generic.Dictionary<char, string> Glyphs = new System.Collections.Generic.Dictionary<char, string>
        {
            { 'A', "0004264440,0343" }, { 'B', "00063645443303,3342413000" }, { 'C', "4536160501103041" }, { 'D', "00063645413000" },
            { 'E', "46060040,0333" }, { 'F', "460600,0333" }, { 'G', "45361605011030414323" }, { 'H', "0006,4046,0343" },
            { 'I', "1030,1636,2026" }, { 'J', "0110304146" }, { 'K', "0006,460340" }, { 'L', "060040" }, { 'M', "0006234640" },
            { 'N', "00064046" }, { 'O', "100105163645413010" }, { 'P', "00063645443303" }, { 'Q', "100105163645413010,2240" },
            { 'R', "00063645443303,2340" }, { 'S', "453616050413334241301001" }, { 'T', "0646,2620" }, { 'U', "060110304146" },
            { 'V', "062046" }, { 'W', "0610233046" }, { 'X', "0046,0640" }, { 'Y', "062346,2320" }, { 'Z', "06460040" },
            { '0', "100105163645413010" }, { '1', "152620,1030" }, { '2', "05163645440040" }, { '3', "05163645443313,334241301001" },
            { '4', "30360242" }, { '5', "460603334241301001" }, { '6', "4536160501103041423303" }, { '7', "064610" },
            { '8', "13040516364544331302011030414233" }, { '9', "0110304145361605041343" },
            { '/', "0046" }, { '.', "2021" }, { ':', "2122,2425" }, { '-', "0343" }, { '+', "0343,2125" },
            { '%', "0046,0506161505,3031414030" }, { '*', "1145,1541,0343" },
        };

        /// <summary>Lettering on the sheet. y is the line the letters stand on; align -1 starts at x, 0 centres on it, 1 ends at it.</summary>
        private void Text(float x, float y, string text, float size, int align, Color32 color)
        {
            if (string.IsNullOrEmpty(text)) return;
            float u = size * 0.72f / 6f, step = u * 5.7f;
            float at = align < 0 ? x : (align == 0 ? x - (text.Length * step - u * 1.7f) * 0.5f : x - (text.Length * step - u * 1.7f));
            for (int i = 0; i < text.Length; i++, at += step)
            {
                string g;
                if (!Glyphs.TryGetValue(char.ToUpperInvariant(text[i]), out g)) continue;
                int from = 0;
                while (from < g.Length)
                {
                    int to = g.IndexOf(',', from); if (to < 0) to = g.Length;
                    for (int p = from + 2; p + 1 < to; p += 2)
                        L(at + (g[p - 2] - '0') * u, y - (g[p - 1] - '0') * u, at + (g[p] - '0') * u, y - (g[p + 1] - '0') * u, 0.85f, color, false);      // lettering goes without the round ends: a screenful of it would be more than one mesh can hold
                    from = to + 1;
                }
            }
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
