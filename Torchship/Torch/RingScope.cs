using System;

namespace Torchship
{
    /// <summary>
    /// The light on the ring panel's round glass, worked out point by point as the approved page draws it: the field once round the
    /// ring as a loop, with the jitter as six strands that wander finely about it, on a phosphor that fades in a few hundredths of a
    /// second; and, once lit, the plasma that fills it, wider and brighter up the thrust lever, with knots of light racing round
    /// inside and arcs rising off it and breaking away (RingArcs). The two are pictures of their own, laid over the glass: Glow first, then Trace.
    ///
    /// What is printed on the glass, the circle and the green band, is on the panel's picture and never moves. It turns over thirty
    /// times a second. Every table is made once and nothing is allocated from one turn to the next.
    /// </summary>
    internal sealed class RingScope
    {
        /// <summary>Points across the trace's picture, and across the glow's, which is soft and so drawn small. Both reach across the whole glass.</summary>
        internal const int Fine = 480, Soft = 112;
        private const int Clear = 0xffffff;                                               // nothing, but white: a point drawn between this and a lit one must not come out darker
        /// <summary>Seconds to a turn.</summary>
        internal const float Tick = 1f / 30f;
        /// <summary>Each point's red, green, blue and alpha, red in the lowest byte, the bottom row first.</summary>
        internal readonly int[] Trace = new int[Fine * Fine], Glow = new int[Soft * Soft];
        internal bool TraceMoved, GlowMoved;

        private const int N = 360;                                                        // places round the ring
        private const float Loop = 90f, Scale = 56f, R = 168f;
        private const double Round = 2.0 * Math.PI;

        // ---- the glass, its points sorted by the place round the ring they lie at and then by how far out they are
        private sealed class Glass
        {
            internal readonly int[] Start = new int[N + 1], At;
            internal readonly float[] Far, Part;                                          // from the middle in panel units, and how far on from this place toward the next
            internal Glass(int wide)
            {
                float unit = 2f * R / wide;
                int[] far = new int[wide * wide], place = new int[wide * wide], from = new int[wide * wide];
                float[] part = new float[wide * wide], r = new float[wide * wide];
                int n = 0, most = 0;
                for (int j = 0; j < wide; j++) for (int i = 0; i < wide; i++)
                {
                    double x = (i + 0.5) * unit - R, y = R - (j + 0.5) * unit, d = Math.Sqrt(x * x + y * y);       // y down, as the page counts round
                    if (d >= R - unit) continue;
                    double a = Math.Atan2(y, x) / Round; if (a < 0.0) a += 1.0;
                    a *= N; int b = Math.Min(N - 1, (int)a);
                    from[n] = j * wide + i; r[n] = (float)d; part[n] = (float)(a - b); place[n] = b; far[n] = (int)(d * 16.0); most = Math.Max(most, far[n]); n++;
                }
                int[] byFar = Sort(far, null, n, most + 1), order = Sort(place, byFar, n, N);
                At = new int[n]; Far = new float[n]; Part = new float[n];
                for (int i = 0; i < n; i++) { int k = order[i]; At[i] = from[k]; Far[i] = r[k]; Part[i] = part[k]; Start[place[k] + 1]++; }
                for (int i = 0; i < N; i++) Start[i + 1] += Start[i];
            }
            private static int[] Sort(int[] key, int[] order, int n, int keys)
            {
                int[] at = new int[keys + 1], to = new int[n];
                for (int i = 0; i < n; i++) at[key[i] + 1]++;
                for (int i = 0; i < keys; i++) at[i + 1] += at[i];
                for (int i = 0; i < n; i++) { int k = order != null ? order[i] : i; to[at[key[k]]++] = k; }
                return to;
            }
            /// <summary>The first point at this place that is at least so far out.</summary>
            internal int From(int place, float far)
            {
                int a = Start[place], b = Start[place + 1];
                while (a < b) { int m = (a + b) >> 1; if (Far[m] < far) a = m + 1; else b = m; }
                return a;
            }
        }
        private static Glass fine, soft;
        // for the fine glass, point by point: how far out and how far on in 256ths, the point of the soft picture it lies on, and the colour of the glass there
        private static int[] far, part, on, under;
        private static void Prepare()
        {
            if (fine != null) return;
            soft = new Glass(Soft);
            Glass g = new Glass(Fine);
            int n = g.At.Length;
            far = new int[n]; part = new int[n]; on = new int[n]; under = new int[n];
            for (int k = 0; k < n; k++)
            {
                far[k] = (int)(g.Far[k] * 256f); part[k] = (int)(g.Part[k] * 256f);
                on[k] = g.At[k] / Fine * Soft / Fine * Soft + g.At[k] % Fine * Soft / Fine;
                int u = (int)(g.Far[k] * 2f);
                under[k] = (int)(UnderR[u] * 255f) << 16 | (int)(UnderG[u] * 255f) << 8 | (int)(UnderB[u] * 255f);
            }
            fine = g;
        }

        // ---- sums done once
        private const int Waves = 4096;
        private static readonly float[] Sine = Table(Waves, i => Math.Sin(i * Round / Waves)), Bound = Table(601, i => Math.Tanh((i - 300) / 100.0 / 1.3));
        private static float[] Table(int n, Func<int, double> f) { float[] t = new float[n]; for (int i = 0; i < n; i++) t[i] = (float)f(i); return t; }
        private static readonly float[][] Cos = { Lobes(0, true), Lobes(1, true), Lobes(2, true) }, Sin = { Lobes(0, false), Lobes(1, false), Lobes(2, false) };
        private static float[] Lobes(int k, bool cos) { return Table(N, i => cos ? Math.Cos(RingModel.Waves[k] * i * Round / N) : Math.Sin(RingModel.Waves[k] * i * Round / N)); }

        // What is printed on the glass at each half unit from its middle: dark, a little lighter in the middle, and the green band.
        private static readonly float[] UnderR = Table(338, i => Under(i, 26, 10, 70)), UnderG = Table(338, i => Under(i, 36, 15, 190)), UnderB = Table(338, i => Under(i, 32, 13, 110));
        private static double Under(int i, double middle, double edge, double band)
        {
            double r = i / 2.0, v = middle + (edge - middle) * Clamp((r - 20.0) / (R - 20.0));
            return (Math.Abs(r - Loop) < RingModel.Green * Scale ? v + (band - v) * 0.2 : v) / 255.0;
        }

        // Each strand is three ripples running round the loop, at speeds of their own.
        private const int Strands = 6;
        private readonly int[] ripples = new int[Strands * 3];
        private readonly double[] at = new double[Strands * 3], speed = new double[Strands * 3];
        // What goes on inside a burning loop, each at a pace of its own.
        private const int Many = 10;
        private readonly double[] knotAt = new double[Many], knotSpeed = new double[Many];
        private readonly RingArcs arcs;
        private readonly float[] calm = new float[N + 1];                                 // how far out the burning loop is without them

        private readonly float[] shape = new float[N + 1], line = new float[N + 1];
        // The phosphor, point by point in the glass's own order: red in the upper half and blue in the lower, Full being all there
        // can be. Whole numbers, for speed: this is the busiest part. Green follows from the two, as the trace has only two colours in it.
        private const int Full = 16384;
        private readonly int[] light;
        private readonly int[] low = new int[N], high = new int[N];                       // where at each place there is any light
        private readonly float[] seenR = new float[Soft * (Soft + 1) + 1], seenG = new float[Soft * (Soft + 1) + 1], seenB = new float[Soft * (Soft + 1) + 1];      // the glow as last shown, in 255ths, point by point, with a dark row past the last
        private readonly float[] halo, pr, pg, pb;                                        // the faint wide light about the trace, and the plasma
        private const int Steps = 38;                                                     // sixteenths of a unit
        private readonly int[] lit = new int[Steps];
        private int greenOfRed, greenOfBlue;                                              // green, in 1/4096 of the red and of the blue
        private readonly float[] glowAt = new float[200], haloAt = new float[22];
        private double round, beat, flare, burnt = -1.0;
        private float still;                                                              // seconds with nothing changing
        private double was;
        private readonly double[] c = new double[3], q = new double[3];                    // what the knobs leave of each bulge
        private bool dark = true, faded;                                                  // faded: the phosphor's light has been taken down already for the next turn

        internal RingScope(Random chance = null)
        {
            arcs = new RingArcs(Fine, Soft, R, chance ?? new Random());
            Prepare();
            for (int i = 0; i < Trace.Length; i++) Trace[i] = Clear;
            for (int i = 0; i < Glow.Length; i++) Glow[i] = Clear;
            light = new int[fine.At.Length];
            halo = new float[soft.At.Length]; pr = new float[soft.At.Length]; pg = new float[soft.At.Length]; pb = new float[soft.At.Length];
            for (int i = 0; i < N; i++) low[i] = high[i] = fine.Start[i];
            int[] waves = { 11, 16, 23 };
            for (int j = 0; j < Strands; j++) for (int i = 0; i < 3; i++)
            {
                int k = j * 3 + i;
                ripples[k] = waves[i] + (j * 2 + i) % 5; at[k] = j * 2.4 + i * 1.3; speed[k] = (9 + (j * 5 + i * 7) % 13) * ((i + j) % 2 != 0 ? -1 : 1);
            }
            for (int i = 0; i < Many; i++) { knotAt[i] = i * 0.618 % 1.0; knotSpeed[i] = 0.32 + i * 0.37 % 1.0 * 0.3; }
        }

        private static float Clamp(double v) { return v > 0.0 ? (v < 1.0 ? (float)v : 1f) : 0f; }

        /// <summary>One turn. moving is false while the game is paused: then the light stays and nothing in it runs. burn is how far the plasma has caught.</summary>
        internal void Step(RingState s, bool moving, double burn)
        {
            float run = moving ? Tick : 0f;
            for (int k = 0; k < 3; k++) RingModel.Left(s, k, out c[k], out q[k]);
            float strength = s.Bus ? (float)s.Field : 0f, fuzz = (float)RingModel.Fuzz(s);
            // a clean loop that stands still is drawn until its light is steady and then left alone
            double sum = strength + 3.0 * fuzz + 5.0 * burn + (s.Bus ? 7.0 : 0.0);
            for (int k = 0; k < 3; k++) sum += (11.0 + k) * c[k] + (17.0 + k) * q[k];
            still = fuzz > 0f && s.Bus || sum != was ? 0f : still + Tick; was = sum;
            for (int i = 0; i < N; i++) shape[i] = (float)(c[0] * Cos[0][i] + q[0] * Sin[0][i] + c[1] * Cos[1][i] + q[1] * Sin[1][i] + c[2] * Cos[2][i] + q[2] * Sin[2][i]);
            shape[N] = shape[0];
            arcs.Pull(burn);
            if (arcs.Pulling) still = 0f;
            bool moved = still < 0.8f;
            if (moved) Draw(s.Bus, strength, fuzz, run, burn);
            bool lit = Burn(strength, run, burn, RingModel.Running(s).Thrust > 0.0 ? s.Lever : 0.0);
            TraceMoved = GlowMoved = moved || lit;
            if (!GlowMoved) return;
            Shine(burn);
            Show(moved);
            Rise();
        }

        // ---------------------------------------------------------------- the trace

        private static readonly float Keep = (float)Math.Exp(-Tick / 0.07);              // what the phosphor still has of its light a turn later
        private static readonly int Kept = (int)(Keep * 32768f);
        private static int Less(int v, int kept) { return ((v >> 16) * kept >> 15) << 16 | (v & 0xffff) * kept >> 15; }

        private void Draw(bool on, float strength, float fuzz, float moving, double burn)
        {
            for (int k = 0; k < halo.Length; k++) halo[k] *= Keep;
            if (!faded) for (int b = 0; b < N; b++) for (int k = low[b]; k < high[b]; k++) light[k] = Less(light[k], Kept);
            if (on && strength > 0f)                                                          // a field of nothing is a point, and the page's pen draws none
            {
                int strands = fuzz > 0f ? Strands : 1;
                for (int k = 0; k < Strands * 3; k++) at[k] += speed[k] * moving * (1.0 + 0.6 * Math.Sin(at[k] * 0.37));
                // as much light as the page lays down in the same time at sixty frames a second
                Light((1.0 - Keep) / (1.0 - Math.Exp(-1.0 / 60.0 / 0.07)) / Math.Pow(strands, 0.72), burn);
                for (int j = 0; j < strands; j++)
                {
                    float reach = fuzz * (j + 1.6f) / (strands + 0.6f);
                    int a0 = Phase(at[j * 3]), a1 = Phase(at[j * 3 + 1]), a2 = Phase(at[j * 3 + 2]);
                    for (int i = 0; i < N; i++)
                    {
                        float off = shape[i] + arcs.Tug[i] / Scale;
                        if (reach > 0f)
                        {
                            float w = Sine[(a0 + ripples[j * 3] * i * Waves / N) & (Waves - 1)] + Sine[(a1 + ripples[j * 3 + 1] * i * Waves / N) & (Waves - 1)] + Sine[(a2 + ripples[j * 3 + 2] * i * Waves / N) & (Waves - 1)];
                            off += reach * Bound[(int)(w * 100f + 300.5f)];
                        }
                        float r = Loop + off * Scale;
                        if (r < 20f) r = 20f * (float)Math.Exp((r - 20f) / 20f);
                        line[i] = r * strength;
                    }
                    line[N] = line[0];
                    Lay();
                    Haze();
                }
            }
        }
        private static int Phase(double a) { a = a / Round % 1.0; return (int)((a < 0.0 ? a + 1.0 : a) * Waves); }

        /// <summary>How much light a strand lays at each distance from its middle: a bright thin stroke, a wider one, and a faint one wider still, which is soft and goes on the small picture.</summary>
        private void Light(double full, double burn)
        {
            const double pixel = 2.0 * R / Fine;
            double thinG = (214.0 + 26.0 * burn) / 255.0, midG = (170.0 - 78.0 * burn) / 255.0, thinB = (140.0 + 110.0 * burn) / 255.0, midB = (70.0 + 130.0 * burn) / 255.0, share = (thinG - midG) / (thinB - midB);
            greenOfBlue = (int)(share * 4096.0); greenOfRed = (int)((thinG - share * thinB) * 4096.0);
            for (int i = 0; i < Steps; i++)
            {
                double d = (i + 0.5) / 16.0, thin = 0.62 * full * Clamp((0.85 - d) / pixel + 0.5), mid = 0.16 * full * Clamp((1.9 - d) / pixel + 0.5);
                lit[i] = (int)(Full * Math.Min(1.0, thin + mid)) << 16 | (int)(Full * Math.Min(1.0, thin * thinB + mid * midB));
            }
            for (int i = 0; i < haloAt.Length; i++) haloAt[i] = (float)(0.05 * full * Clamp((4.0 - (i + 0.5) / 4.0) / 3.0 + 0.5));
        }

        private void Lay()
        {
            Glass g = fine;
            const float reach = (Steps - 1) / 16f;
            for (int b = 0; b < N; b++)
            {
                float r0 = line[b], slope = line[b + 1] - r0, mid = r0 + slope / 2f, run = Math.Max(mid, 1f) * (float)(Round / N);
                float square = 1f / (float)Math.Sqrt(1f + slope * slope / (run * run)), wide = Math.Abs(slope) / 2f + reach;
                int k = g.From(b, mid - wide), end = g.Start[b + 1];
                if (k >= end) continue;
                bool none = low[b] >= high[b];
                if (none || k < low[b]) { low[b] = k; if (none) high[b] = k; }
                int from = (int)(r0 * 256f), step = (int)(slope * 256f), sq = (int)(square * 256f), top = (int)((mid + wide) * 256f);
                for (; k < end; k++)
                {
                    int d = far[k];
                    if (d > top) break;
                    d -= from + (step * part[k] >> 8);
                    int i = (d < 0 ? -d : d) * sq >> 12;
                    if (i >= Steps) continue;
                    int v = light[k] + lit[i];
                    if ((v >> 16) > Full) v = Full << 16 | v & 0xffff;
                    if ((v & 0xffff) > Full) v = v & ~0xffff | Full;
                    light[k] = v;
                }
                if (k > high[b]) high[b] = k;
            }
        }

        private void Haze()
        {
            Glass g = soft;
            for (int b = 0; b < N; b++)
            {
                float r0 = line[b], slope = line[b + 1] - r0, run = Math.Max(r0, 1f) * (float)(Round / N), square = 1f / (float)Math.Sqrt(1f + slope * slope / (run * run));
                float mid = r0 + slope / 2f, wide = Math.Abs(slope) / 2f + 5.5f;
                for (int k = g.From(b, mid - wide), end = g.Start[b + 1]; k < end && g.Far[k] <= mid + wide; k++)
                {
                    int i = (int)(Math.Abs(g.Far[k] - r0 - slope * g.Part[k]) * square * 4f);
                    if (i < haloAt.Length) halo[k] += haloAt[i];
                }
            }
        }

        private static int Byte(float v) { return v < 1f ? v > 0f ? (int)(v * 255f + 0.5f) : 0 : 255; }

        /// <summary>
        /// Lights the glass with the trace, each point as opaque as it is bright. The page adds one light to another; a picture laid
        /// over another hides some of it, so each point here also carries what it hides, of the glow and of the glass. moved: it
        /// goes on fading.
        /// </summary>
        private void Show(bool moved)
        {
            bool back = !moved && faded, plain = dark;
            int lift = (int)(32768f / Keep) + 1;
            faded = moved;
            Glass g = fine;
            for (int b = 0; b < N; b++)
            {
                int first = -1, last = 0;
                for (int k = low[b], to = high[b]; k < to; k++)
                {
                    int v = light[k], p = g.At[k];
                    if (back) v = Math.Min(Full, (int)((long)(v >> 16) * lift >> 15)) << 16 | Math.Min(Full, (int)((long)(v & 0xffff) * lift >> 15));
                    int red = v >> 16, blue = v & 0xffff;
                    if (red < 48) { light[k] = 0; Trace[p] = Clear; continue; }
                    if (first < 0) first = k;
                    last = k + 1;
                    light[k] = moved ? Less(v, Kept) : v;
                    int green = red * greenOfRed + blue * greenOfBlue >> 12, sr = under[k] >> 16, sg = under[k] >> 8 & 0xff, sb = under[k] & 0xff, q = on[k];
                    if (plain) { sr += (int)seenR[q]; sg += (int)seenG[q]; sb += (int)seenB[q]; }
                    else
                    {
                        // the plasma beneath is drawn small and spread out, and so must this be
                        float x = (p % Fine + 0.5f) * ((float)Soft / Fine) - 0.5f, y = (p / Fine + 0.5f) * ((float)Soft / Fine) - 0.5f;
                        q = (int)y * Soft + (int)x; x -= (int)x; y -= (int)y;
                        float w0 = (1f - x) * (1f - y), w1 = x * (1f - y), w2 = (1f - x) * y, w3 = x * y;
                        sr += (int)(seenR[q] * w0 + seenR[q + 1] * w1 + seenR[q + Soft] * w2 + seenR[q + Soft + 1] * w3);
                        sg += (int)(seenG[q] * w0 + seenG[q + 1] * w1 + seenG[q + Soft] * w2 + seenG[q + Soft + 1] * w3);
                        sb += (int)(seenB[q] * w0 + seenB[q + 1] * w1 + seenB[q + Soft] * w2 + seenB[q + Soft + 1] * w3);
                    }
                    // Red is always the brightest of the three. As opaque as this, full red over what is beneath comes to the sum of the two.
                    int a = sr < 255 ? red * 255 / (255 - sr) : Full;
                    if (a > Full) a = Full;
                    sg += green * 255 / a; sb += blue * 255 / a;
                    Trace[p] = 255 | (sg > 255 ? 255 : sg) << 8 | (sb > 255 ? 255 : sb) << 16 | a * 255 / Full << 24;
                }
                if (first < 0) low[b] = high[b] = g.Start[b]; else { low[b] = first; high[b] = last; }
            }
        }

        // ---------------------------------------------------------------- the plasma

        private static readonly double[] Widths = { 52, 46, 40, 34, 28, 22, 17, 12, 8 };

        /// <summary>The plasma's light. False when there is none, now or a turn ago.</summary>
        private bool Burn(float strength, float dt, double burn, double power)
        {
            if (burnt < 0.0) burnt = burn;
            if (!(burn > 0.01) || !(strength > 0f))
            {
                burnt = burn;
                if (dark) return false;
                Wipe(); arcs.Thin.Clear(); arcs.Broad.Clear();
                Array.Clear(pr, 0, pr.Length); Array.Clear(pg, 0, pg.Length); Array.Clear(pb, 0, pb.Length);
                return dark = true;
            }
            dark = false;
            round = (round + dt * (0.09 + 0.11 * power)) % 1.0;
            flare = burn > burnt + 0.002 ? 1.0 : flare * Math.Exp(-dt / 0.5);             // it flares as it catches
            burnt = burn;
            for (int i = 0; i <= N; i++) { calm[i] = (Loop + shape[i] * Scale) * strength; line[i] = calm[i] + arcs.Tug[i]; }
            // it breathes, faster and deeper up the lever
            beat = (beat + dt * (0.5 + 2.2 * power)) % 1000.0;
            double glow = (burn * (0.5 + 0.25 * power) + 0.5 * flare * burn) * (1.0 + (0.04 + 0.09 * power) * (Math.Sin(beat * Round) + 0.6 * Math.Sin(beat * 1.7 * Round + 1.0)) / 1.6);
            for (int i = 0; i < glowAt.Length; i++)
            {
                double v = 0.0;
                foreach (double w in Widths) v += Clamp((w * (0.62 + 0.24 * power) * (1.0 + 0.5 * flare) / 2.0 - i / 4.0) / 3.0 + 0.5);
                glowAt[i] = (float)(v * 0.075 * glow);
            }
            Glass g = soft;
            int turned = Phase(round * Round);
            Array.Clear(pr, 0, pr.Length); Array.Clear(pg, 0, pg.Length); Array.Clear(pb, 0, pb.Length);
            for (int b = 0; b < N; b++)
            {
                float swell = 1f + 0.5f * Sine[(2 * (b * Waves / N - turned) + Waves / 4) & (Waves - 1)], r0 = line[b], slope = line[b + 1] - r0;
                for (int k = g.Start[b]; k < g.Start[b + 1]; k++)
                {
                    int i = (int)(Math.Abs(g.Far[k] - r0 - slope * g.Part[k]) * 4f);
                    if (i >= glowAt.Length) continue;
                    float v = glowAt[i] * swell;
                    pr[k] = v; pg[k] = v * (92f / 255f); pb[k] = v * (200f / 255f);
                }
            }
            for (int i = 0; i < Many; i++)
            {
                knotAt[i] = (knotAt[i] + dt * knotSpeed[i] * (0.35 + 1.5 * power)) % 1.0;
                double v = burn * Clamp(2.0 + 4.0 * power - i);
                if (v > 0.0) Knot(g, knotAt[i], v, power);
            }
            Wipe();
            flare = Math.Max(flare, arcs.Step(dt, burn, power, calm));                     // the whole loop flares as one snaps off
            return true;
        }

        /// <summary>The small picture: the plasma and the trace's faint wide light, laid over the glass, each point as opaque as it is bright.</summary>
        private void Shine(double burn)
        {
            float hg = (float)((150.0 - 58.0 * burn) / 255.0), hb = (float)((50.0 + 150.0 * burn) / 255.0);
            RingArcs.Sheet broad = arcs.Broad;
            for (int k = 0; k < pr.Length; k++)
            {
                int p = soft.At[k];
                if (broad.R[p] > 0f) { pr[k] += broad.R[p]; pg[k] += broad.G[p]; pb[k] += broad.B[p]; }
                int u = (int)(soft.Far[k] * 2f);
                float r = Math.Min(1f, pr[k] + halo[k]), g = Math.Min(1f, pg[k] + halo[k] * hg), b = Math.Min(1f, pb[k] + halo[k] * hb), a = Math.Min(1f, r / (1f - UnderR[u]));
                seenR[p] = r * 255f; seenG[p] = g * 255f; seenB[p] = b * 255f;
                Glow[p] = a > 0.002f ? 255 | Byte(g / a + UnderG[u]) << 8 | Byte(b / a + UnderB[u]) << 16 | Byte(a) << 24 : Clear;
            }
        }

        private void Add(int k, float v, float g, float b) { pr[k] += v; pg[k] += v * g; pb[k] += v * b; }

        /// <summary>A knot of light running round inside the loop with a tail of seven pieces behind it, each fainter and thinner.</summary>
        private void Knot(Glass g, double head, double v, double power)
        {
            double tail = 0.16 + 0.3 * power, wide = 5.0 + 3.0 * power, bright = v * (0.2 + 0.17 * power);
            int most = (int)((tail + 0.1) * N / Round) + 2, first = (int)(head * N);
            for (int n = -4; n <= most; n++)
            {
                int b = ((first - n) % N + N) % N;
                float r0 = line[b], slope = line[b + 1] - r0;
                for (int k = g.From(b, Math.Min(r0, r0 + slope) - 6f), end = g.Start[b + 1]; k < end; k++)
                {
                    float off = g.Far[k] - r0 - slope * g.Part[k];
                    if (off > 6f) break;
                    double back = head * N - b - g.Part[k];
                    if (back > N / 2) back -= N; else if (back < -N / 2) back += N;
                    double s = back * Round / N * r0, piece = tail / 7.0 * r0, sum = 0.0;                      // units behind the head
                    for (int j = 0; j < 7; j++)
                    {
                        double over = Math.Max(0.0, Math.Max(j * piece - s, s - (j + 1) * piece)), d = Math.Sqrt(over * over + off * off);
                        sum += (1.0 - j / 7.0) * Clamp((wide * (1.0 - j / 9.0) / 2.0 - d) / 3.0 + 0.5);
                    }
                    if (sum > 0.0) Add(k, (float)(sum * bright), 226f / 255f, 246f / 255f);
                }
            }
        }

        /// <summary>Takes last turn's arcs off the trace's picture. What of the trace was under them is laid again after.</summary>
        private void Wipe()
        {
            foreach (RingArcs.Sheet.Box b in arcs.Thin.Boxes) for (int j = b.Y0; j < b.Y1; j++) for (int i = b.X0, p = j * Fine + i; i < b.X1; i++, p++) Trace[p] = Clear;
        }

        /// <summary>Adds the arcs' light to the trace's picture, over whatever each point shows already.</summary>
        private void Rise()
        {
            RingArcs.Sheet a = arcs.Thin;
            const float unit = 2f * R / Fine, edge = (R - unit) * (R - unit), small = (float)Soft / Fine;
            foreach (RingArcs.Sheet.Box box in a.Boxes) for (int j = box.Y0; j < box.Y1; j++) for (int i = box.X0, p = j * Fine + i; i < box.X1; i++, p++)
            {
                float more = a.R[p];
                if (more < 0.003f) continue;
                a.R[p] = 0f;                                                              // laid: another arc's box may reach here too
                float x = (i + 0.5f) * unit - R, y = (j + 0.5f) * unit - R, d = x * x + y * y;
                if (d >= edge) continue;
                int u = (int)(Math.Sqrt(d) * 2.0), had = Trace[p];
                x = (i + 0.5f) * small - 0.5f; y = (j + 0.5f) * small - 0.5f;
                int q = (int)y * Soft + (int)x; x -= (int)x; y -= (int)y;
                float w0 = (1f - x) * (1f - y), w1 = x * (1f - y), w2 = (1f - x) * y, w3 = x * y;
                float ur = Math.Min(1f, UnderR[u] + (seenR[q] * w0 + seenR[q + 1] * w1 + seenR[q + Soft] * w2 + seenR[q + Soft + 1] * w3) / 255f), ug = Math.Min(1f, UnderG[u] + (seenG[q] * w0 + seenG[q + 1] * w1 + seenG[q + Soft] * w2 + seenG[q + Soft + 1] * w3) / 255f), ub = Math.Min(1f, UnderB[u] + (seenB[q] * w0 + seenB[q + 1] * w1 + seenB[q + Soft] * w2 + seenB[q + Soft + 1] * w3) / 255f);
                float was = (had >> 24 & 0xff) / 255f, r = was + ur * (1f - was) + more, g = (had >> 8 & 0xff) / 255f * was + ug * (1f - was) + a.G[p], b = (had >> 16 & 0xff) / 255f * was + ub * (1f - was) + a.B[p];
                float now = ur < 0.996f ? Math.Min(1f, Math.Max(was, (r - ur) / (1f - ur))) : 1f;
                Trace[p] = 255 | Byte((g - ug * (1f - now)) / now) << 8 | Byte((b - ub * (1f - now)) / now) << 16 | Byte(now) << 24;
            }
        }
    }
}
