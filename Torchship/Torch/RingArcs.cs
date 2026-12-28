using System;

namespace Torchship
{
    /// <summary>
    /// The arcs of plasma that break off the burning ring, as on the sun, worked out as the approved page draws them. Each is rooted
    /// at one place on the loop: it rises, holds and burns brighter, trembles, then its neck closes and it snaps off, and what broke
    /// away is thrown out, melts and fades. There are none at idle, now and then one at the economical setting, and two or three
    /// stronger ones at the top of the lever: plasma lost this way is part of why thrust past the economical mark costs exhaust speed.
    ///
    /// The scope lays them over its two pictures: what is thin on the fine one, what is wide on the soft one. Places are in panel
    /// units from the middle of the glass, y down, as the page counts round.
    /// </summary>
    internal sealed class RingArcs
    {
        private const double Round = 2.0 * Math.PI;
        private const int N = 360, Most = 26;

        private sealed class Arc { public double At, Big, Age, Rise, Hold, Away, Lean, V; public bool Kicked; }
        private readonly Arc[] arcs = new Arc[3];
        private readonly Random chance;
        /// <summary>How far each place round the loop is drawn in, or sprung out, by the arcs there.</summary>
        internal readonly float[] Tug = new float[N + 1];
        internal bool Pulling;

        // ---- a picture that light is added to, stroke by stroke: where a stroke crosses itself it is no brighter
        internal sealed class Sheet
        {
            internal readonly int Wide;
            internal readonly float[] R, G, B;
            /// <summary>What each arc has lit since Clear: columns and rows, the last not in it. Two may overlap.</summary>
            internal struct Box { public int X0, Y0, X1, Y1; }
            internal readonly Box[] Boxes = new Box[3];
            internal int Arc;                                                             // the one being drawn
            private readonly float unit, reach;
            private readonly float[] near, share;                                         // the stroke in hand: its distance squared from each point, and its strength there
            private readonly int[] touched;
            private int x0, y0, x1, y1, many;
            internal Sheet(int wide, float glass) { Wide = wide; reach = glass; unit = 2f * glass / wide; int n = wide * wide; R = new float[n]; G = new float[n]; B = new float[n]; near = new float[n]; share = new float[n]; touched = new int[n]; for (int i = 0; i < n; i++) near[i] = 1e9f; x0 = y0 = wide; }

            internal void Clear()
            {
                for (int n = 0; n < Boxes.Length; n++)
                {
                    Box b = Boxes[n];
                    for (int j = b.Y0; j < b.Y1; j++) { int p = j * Wide + b.X0, w = b.X1 - b.X0; Array.Clear(R, p, w); Array.Clear(G, p, w); Array.Clear(B, p, w); }
                    Boxes[n] = new Box();
                }
            }

            /// <summary>One piece of the stroke in hand, noted as far out as its widest ink will reach.</summary>
            internal void Piece(float ax, float ay, float a, float bx, float by, float b, float width)
            {
                float far = width / 2f + unit, dx = bx - ax, dy = by - ay, along = dx * dx + dy * dy, most = far * far;
                int l = Math.Max(0, (int)((Math.Min(ax, bx) - far + reach) / unit)), r = Math.Min(Wide, (int)((Math.Max(ax, bx) + far + reach) / unit) + 1);
                int low = Math.Max(0, (int)((reach - Math.Max(ay, by) - far) / unit)), high = Math.Min(Wide, (int)((reach - Math.Min(ay, by) + far) / unit) + 1);
                if (l >= r || low >= high) return;
                x0 = Math.Min(x0, l); x1 = Math.Max(x1, r); y0 = Math.Min(y0, low); y1 = Math.Max(y1, high);
                float per = along > 1e-6f ? 1f / along : 0f;
                for (int j = low; j < high; j++)
                {
                    float y = reach - (j + 0.5f) * unit - ay;
                    for (int i = l, p = j * Wide + l; i < r; i++, p++)
                    {
                        float x = (i + 0.5f) * unit - reach - ax, t = (x * dx + y * dy) * per;
                        t = t < 0f ? 0f : t > 1f ? 1f : t;
                        float ex = x - t * dx, ey = y - t * dy, d = ex * ex + ey * ey;
                        if (d >= most || d >= near[p]) continue;
                        if (near[p] > 1e8f) touched[many++] = p;
                        near[p] = d; share[p] = a + (b - a) * t;
                    }
                }
            }
            /// <summary>Lays the stroke in hand with one ink. It may be laid again with another.</summary>
            internal void Ink(double width, double level, float g, float b, double most = 1.0)
            {
                float half = (float)width / 2f, l = (float)level, m = (float)most, full = Math.Min(1f, (float)width / unit);
                float per = 1f / unit, over = half + unit / 2f, square = over * over;
                for (int n = 0; n < many; n++)
                {
                    int p = touched[n];
                    float d = near[p];
                    if (d >= square) continue;
                    float v = (half - (float)Math.Sqrt(d)) * per + 0.5f;
                    float k = l * share[p];
                    v = (v < full ? v : full) * (k < 1f ? k : 1f) * m;
                    R[p] += v; G[p] += v * g; B[p] += v * b;
                }
            }
            internal void Lift()
            {
                for (int n = 0; n < many; n++) near[touched[n]] = 1e9f;
                many = 0;
                Reach(x0, y0, x1, y1);
                x0 = y0 = Wide; x1 = y1 = 0;
            }
            private void Reach(int l, int low, int r, int high)
            {
                if (l >= r || low >= high) return;
                Box b = Boxes[Arc];
                Boxes[Arc] = b.X1 == 0 ? new Box { X0 = l, Y0 = low, X1 = r, Y1 = high } : new Box { X0 = Math.Min(b.X0, l), Y0 = Math.Min(b.Y0, low), X1 = Math.Max(b.X1, r), Y1 = Math.Max(b.Y1, high) };
            }

            /// <summary>A soft round puff, brightest in the middle.</summary>
            internal void Puff(double x, double y, double radius, double hot)
            {
                int l = Math.Max(0, (int)((x - radius + reach) / unit)), r = Math.Min(Wide, (int)((x + radius + reach) / unit) + 1), low = Math.Max(0, (int)((reach - y - radius) / unit)), high = Math.Min(Wide, (int)((reach - y + radius) / unit) + 1);
                double inner = Math.Min(1.0, 0.34 * hot), outer = Math.Min(1.0, 0.13 * hot);
                for (int j = low; j < high; j++) for (int i = l, p = j * Wide + l; i < r; i++, p++)
                {
                    double ex = (i + 0.5) * unit - reach - x, ey = reach - (j + 0.5) * unit - y, t = Math.Sqrt(ex * ex + ey * ey) / radius;
                    if (t >= 1.0) continue;
                    double k = Math.Min(1.0, 2.0 * t), v = t < 0.5 ? inner + (outer - inner) * k : outer * (2.0 - 2.0 * t);
                    R[p] += (float)v; G[p] += (float)(v * (130.0 - 38.0 * k) / 255.0); B[p] += (float)(v * (214.0 - 14.0 * k) / 255.0);
                }
                Reach(l, low, r, high);
            }
        }
        internal readonly Sheet Thin, Broad;

        internal RingArcs(int fine, int soft, float glass, int seed = 7)
        {
            chance = new Random(seed);
            Thin = new Sheet(fine, glass); Broad = new Sheet(soft, glass);
            for (int i = 0; i < 3; i++) { arcs[i] = new Arc { At = (0.07 + i * 0.382) % 1.0 }; Spring(arcs[i], 0.6 + 1.7 * i); }
        }

        private static double Clamp(double v) { return v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v; }
        /// <summary>Winds one up again. Most are small, a few are great; each takes its own time.</summary>
        private void Spring(Arc n, double wait)
        {
            n.Big = 0.55 + 0.95 * Math.Pow(chance.NextDouble(), 2.2); n.Age = -wait;
            n.Rise = 0.7 + 1.1 * chance.NextDouble() + 0.5 * n.Big; n.Hold = 0.5 + (1.0 + 2.6 * n.Big) * chance.NextDouble(); n.Away = 1.1 + 0.5 * chance.NextDouble() + 0.5 * n.Big;
            n.Lean = chance.NextDouble() - 0.5; n.Kicked = false;
        }

        /// <summary>
        /// Where an arc rises it pushes the loop away: a shallow dent under it, deeper as it gathers strength. When it breaks, the
        /// loop springs out past its line and quivers.
        /// </summary>
        internal void Pull(double burn)
        {
            if (Pulling) Array.Clear(Tug, 0, Tug.Length);
            Pulling = false;
            if (!(burn > 0.01)) return;
            foreach (Arc n in arcs)
            {
                if (!(n.V > 0.0) || n.Age <= 0.0) continue;
                double t = n.Age - n.Rise - n.Hold;
                double k = -n.V * 6.0 * n.Big * (t > 0.0 ? Math.Exp(-t / 0.2) * Math.Cos(t * 30.0) : Clamp(n.Age / n.Rise) * (0.3 + 0.7 * Math.Pow(Clamp(1.0 + t / n.Hold), 2.0)));
                if (Math.Abs(k) < 0.02) continue;
                Pulling = true;
                double wide = 0.12 + 0.07 * n.Big;
                int mid = (int)(n.At * N), to = (int)(3.0 * wide / Round * N) + 1;
                for (int i = mid - to; i <= mid + to; i++) { double d = ((double)i / N - n.At) * Round / wide; Tug[(i % N + N) % N] += (float)(k * Math.Exp(-d * d)); }
            }
            Tug[N] = Tug[0];
        }

        private readonly float[] px = new float[Most + 1], py = new float[Most + 1], ps = new float[Most + 1];
        private static readonly double[] Sizes = { 1.0, 0.84, 0.6, 0.92 }, Slips = { 9.0, -7.0, 2.0, -3.0 };

        /// <summary>
        /// Moves the arcs on by dt and draws them afresh. calm: how far out the loop is at each place without them. Gives how hard the
        /// whole loop flares because one has just snapped off, or 0.
        /// </summary>
        internal double Step(double dt, double burn, double power, float[] calm)
        {
            Thin.Clear(); Broad.Clear();
            double kick = 0.0, many = power <= 1.0 ? power : 1.0 + 2.0 * (power - 1.0);
            for (int i = 0; i < 3; i++)
            {
                Arc n = arcs[i];
                n.Age += dt;
                if (n.Age > n.Rise + n.Hold + n.Away)
                {
                    for (int j = 0; j < 12; j++)
                    {
                        n.At = chance.NextDouble();
                        bool free = true;
                        foreach (Arc m in arcs) if (m != n && Math.Abs((n.At - m.At + 1.5) % 1.0 - 0.5) <= 0.14) free = false;
                        if (free) break;
                    }
                    Spring(n, 0.3 - Math.Log(1.0 - 0.95 * chance.NextDouble()) * (2.6 - 0.8 * power));
                }
                // One starts only if the lever calls for it, but one that has started runs its course.
                if (n.Age <= 0.0) n.V = Clamp(many - i);
                double v = burn * n.V;
                Thin.Arc = Broad.Arc = i;
                if (v > 0.01 && n.Age > 0.0) kick = Math.Max(kick, Draw(n, i, v, power, calm));
            }
            return kick;
        }

        private static double At(float[] line, double turn) { turn = (turn % Round + Round) % Round * N / Round; int i = Math.Min(N - 1, (int)turn); return line[i] + (line[i + 1] - line[i]) * (turn - i); }

        private double Draw(Arc n, int which, double v, double power, float[] calm)
        {
            double a = n.At * Round, end = n.Rise + n.Hold, foot0 = At(calm, a), late = Math.Max(0.0, n.Age - end), q = 1.0 - Math.Pow(1.0 - Clamp(n.Age / n.Rise), 2.0), held = Clamp((n.Age - n.Rise) / n.Hold), strong = 0.35 * q + 0.65 * Math.Pow(held, 1.5);
            double neck = Math.Pow(Clamp((n.Age - end + 0.28) / 0.28), 2.0), gone = Math.Min(1.0, late / n.Away), away = 1.0 - Math.Pow(1.0 - gone, 4.0), wide = 0.55 + 0.65 * n.Big;
            double foot = (8.0 + 8.0 * q) * wide * (1.0 - 0.95 * neck), crown = (11.0 + 11.0 * q + 4.0 * held) * wide * (1.0 + 0.7 * away);
            double up = Math.Min(62.0, (18.0 + 12.0 * power) * n.Big * (0.82 * q + 0.18 * held + 0.08 * neck)), lift = 0.14 * neck * up + (late > 0.0 ? (0.5 * up + 22.0) * away : 0.0);
            double hot = v * Math.Min(1.0, q * 3.0) * (0.45 + 0.75 * strong + 0.25 * power * strong) * (late > 0.0 ? (1.0 + 0.8 * Math.Exp(-late / 0.09)) * Math.Pow(1.0 - gone, 1.5) : 1.0), even = Math.Min(1.0, gone * 6.0), thick = 0.75 + strong * (0.5 + 0.35 * n.Big);
            bool loose = late > 0.0;
            double shake = q * (0.9 + 1.6 * Math.Pow(strong, 3.0)), wideInk = 10.0 * thick + 20.0 * away, midInk = 3.8 * thick + 11.0 * away, thinInk = 1.1 * thick + 2.0 * away;
            for (int j = 0; j < 4; j++)
            {
                // the fourth strand comes only as it gathers strength
                double size = Sizes[j], here = j < 3 ? 1.0 : Clamp(strong * 2.0 - 0.8);
                if (here <= 0.0) continue;
                double f = foot * (0.5 + 0.5 * size), c = crown * size, h = up * (size + (0.75 - size) * 0.5 * away) * 4.0 / 3.0 * (1.0 - 0.25 * away), slip = away * Slips[j], tilt = (n.Lean * 18.0 + Math.Sin(n.Age * 1.9 + j * 2.1 + which) * 4.0) * q, rise = lift * (1.0 - (1.0 - size) * 0.5 * away);
                double from = loose ? rise : 0.0;                                         // while it is rooted the neck only narrows; the strands leave the loop when it snaps
                for (int m = 0; m <= Most; m++)
                {
                    double t = (double)m / Most, u = 1.0 - t, b = 3.0 * u * u * t, d = 3.0 * u * t * t;
                    double sway = Math.Sin(t * 9.0 + n.Age * (5.0 + 9.0 * Math.Pow(strong, 3.0) - 4.0 * away) + j * 2.4) * (1.4 * shake + 2.0 * away) * Math.Sin(Math.PI * t);
                    Put(m, a, foot0, -f * u * u * u + (tilt - c) * b + (tilt + c) * d + f * t * t * t + sway + slip, from + h * (b + d) + sway * 0.6, calm, loose);
                    // rooted, it is brightest at its feet and faint at the crown until it is strong; loose, it is the same all over
                    double k = Clamp((Math.Sqrt(px[m] * px[m] + py[m] * py[m]) - foot0) / (lift + up)) * 2.0, near = 0.5 + 0.3 * strong, top = 0.26 + 0.44 * strong, w = k < 1.0 ? 1.0 + (near - 1.0) * k : near + (top - near) * (k - 1.0);
                    ps[m] = (float)(hot * (w + (0.6 - w) * even));
                }
                // once it has spread it is as soft as the wide ink, and quicker laid on the soft picture
                Sheet mid = midInk < 8.0 ? Thin : Broad;
                Strand(Thin, Most, mid == Thin ? midInk : thinInk, loose);
                if (mid == Broad) Strand(Broad, Most, midInk, loose);
                mid.Ink(midInk, 0.3 * (1.0 - 0.45 * away), 120f / 255f, 210f / 255f, here);
                if (mid == Broad) Broad.Lift();
                Thin.Ink(thinInk, 0.8 * Math.Pow(1.0 - away, 2.2), 232f / 255f, 248f / 255f, here);
                Thin.Lift();
                if (j > 0) continue;
                Strand(Broad, Most, wideInk, loose);
                Broad.Ink(wideInk, 0.13, 92f / 255f, 200f / 255f);
                Broad.Lift();
            }
            if (!loose) return 0.0;
            // what has broken away melts into a puff
            Put(0, a, foot0, n.Lean * 18.0, lift + up * 0.5, calm, true);
            Broad.Puff(px[0], py[0], (10.0 + 28.0 * away) * wide, hot * Math.Min(1.0, gone * 6.0));
            // the snap: a flash runs off both ways from where the foot was
            if (late < 0.5)
            {
                double t = late / 0.5, fade = v * (1.0 - t) * (1.0 - t), size = wide * (1.0 - 0.5 * t);
                for (int m = 0; m <= 12; m++) { Put(m, a, foot0, (m / 6.0 - 1.0) * (5.0 + 52.0 * (1.0 - (1.0 - t) * (1.0 - t))) * wide, 0.0, calm, true); ps[m] = (float)fade; }
                Strand(Broad, 12, 15.0 * size, false); Broad.Ink(15.0 * size, 0.2, 226f / 255f, 246f / 255f); Broad.Lift();
                Strand(Thin, 12, 6.0 * size, false); Thin.Ink(6.0 * size, 0.5, 226f / 255f, 246f / 255f); Thin.Ink(2.4 * size, 0.95, 226f / 255f, 246f / 255f); Thin.Lift();
            }
            if (n.Kicked) return 0.0;
            n.Kicked = true;
            return 0.32 * n.Big * n.V;
        }

        /// <summary>A point of a stroke: so far along the loop from the arc's root and so far out from it.</summary>
        private void Put(int m, double a, double foot, double along, double high, float[] calm, bool loose)
        {
            double t = a + along / foot, r = At(calm, t) + (loose ? 0.0 : At(Tug, t)) + high;
            px[m] = (float)(Math.Cos(t) * r); py[m] = (float)(Math.Sin(t) * r);
        }
        private void Strand(Sheet on, int pieces, double width, bool closed)
        {
            for (int m = 0; m < pieces; m++) on.Piece(px[m], py[m], ps[m], px[m + 1], py[m + 1], ps[m + 1], (float)width);
            if (closed) on.Piece(px[pieces], py[pieces], ps[pieces], px[0], py[0], ps[0], (float)width);
        }
    }
}
