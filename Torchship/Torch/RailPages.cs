using System;
using System.Collections.Generic;
using System.Globalization;

namespace Torchship
{
    /// <summary>Straight strokes on a sheet 690 by 474, y running down: all a storage tube can write, its letters included.</summary>
    internal sealed class TubePen
    {
        internal struct Line { public float Ax, Ay, Bx, By, Width, Level, Length; }

        public readonly List<Line> Strokes = new List<Line>();
        public float Total;                     // how long the beam takes over it all: the strokes' lengths, and a little for each move between

        public void Clear() { Strokes.Clear(); Total = 0f; }

        public void L(double ax, double ay, double bx, double by, double width = 1.4, double level = 1.0)
        {
            Line l = new Line { Ax = (float)ax, Ay = (float)ay, Bx = (float)bx, By = (float)by, Width = (float)width, Level = (float)level };
            l.Length = (float)Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            Strokes.Add(l); Total += l.Length + Move;
        }
        internal const float Move = 3f;

        public void Box(double x, double y, double w, double h, double width = 1.4, double level = 1.0)
        {
            L(x, y, x + w, y, width, level); L(x + w, y, x + w, y + h, width, level); L(x + w, y + h, x, y + h, width, level); L(x, y + h, x, y, width, level);
        }

        public void Dash(double ax, double ay, double bx, double by, double on, double off, double width = 1.4, double level = 1.0)
        {
            double l = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)), x = (bx - ax) / l, y = (by - ay) / l;
            for (double t = 0; t < l; t += on + off) { double e = Math.Min(l, t + on); L(ax + x * t, ay + y * t, ax + x * e, ay + y * e, width, level); }
        }

        public void Hatch(double x, double y, double w, double h, double gap = 6.0, double level = 0.7)
        {
            if (!(h > 0.0) || !(w > 0.0)) return;
            for (double t = gap; t < w + h; t += gap) L(x + Math.Max(0, t - h), y + Math.Min(t, h), x + Math.Min(t, w), y + Math.Max(0, t - w), 1.0, level);
        }

        /// <summary>align: -1 from the left, 0 about the middle, 1 to the right.</summary>
        public void Text(string s, double x, double y, double size = 14.0, int align = -1, double level = 1.0, double width = 0.0)
        {
            double u = size * 0.12, step = u * 5.7, len = s.Length * step - u * 1.7, at = align < 0 ? x : (align > 0 ? x - len : x - len / 2.0);
            foreach (char c in s)
            {
                string glyph;
                if (Glyphs.TryGetValue(char.ToUpperInvariant(c), out glyph))
                    foreach (string st in glyph.Split(','))
                        for (int i = 2; i + 1 < st.Length; i += 2)
                            L(at + (st[i - 2] - '0') * u, y - (st[i - 1] - '0') * u, at + (st[i] - '0') * u, y - (st[i + 1] - '0') * u, width > 0.0 ? width : size > 20.0 ? 1.9 : 1.45, level);
                at += step;
            }
        }

        internal static bool Knows(char c) { return c == ' ' || Glyphs.ContainsKey(char.ToUpperInvariant(c)); }

        // Each letter's corners on a grid 4 across and 6 up, a comma where the beam lifts.
        private static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string>
        {
            { 'A', "0004264440,0343" }, { 'B', "00063645443303,3342413000" }, { 'C', "4536160501103041" }, { 'D', "00063645413000" }, { 'E', "46060040,0333" }, { 'F', "460600,0333" },
            { 'G', "45361605011030414323" }, { 'H', "0006,4046,0343" }, { 'I', "1030,1636,2026" }, { 'J', "0110304146" }, { 'K', "0006,460340" }, { 'L', "060040" }, { 'M', "0006234640" },
            { 'N', "00064046" }, { 'O', "100105163645413010" }, { 'P', "00063645443303" }, { 'Q', "100105163645413010,2240" }, { 'R', "00063645443303,2340" }, { 'S', "453616050413334241301001" },
            { 'T', "0646,2620" }, { 'U', "060110304146" }, { 'V', "062046" }, { 'W', "0610233046" }, { 'X', "0046,0640" }, { 'Y', "062346,2320" }, { 'Z', "06460040" },
            { '0', "100105163645413010" }, { '1', "152620,1030" }, { '2', "05163645440040" }, { '3', "05163645443313,334241301001" }, { '4', "30360242" }, { '5', "460603334241301001" },
            { '6', "4536160501103041423303" }, { '7', "064610" }, { '8', "13040516364544331302011030414233" }, { '9', "0110304145361605041343" },
            { '/', "0046" }, { '.', "2021" }, { ':', "2122,2425" }, { '-', "0343" }, { '+', "0343,2125" }, { '%', "0046,0506161505,3031414030" },
            { '?', "05163645442322,2021" }, { '\u00b0', "1636341416" },
        };
    }

    /// <summary>The engineering tube's four pages, from the approved drawing. A page is written once and stays; what moves is drawn over it and never kept.</summary>
    internal static class RailPages
    {
        internal const float Wide = 690f, High = 474f;

        private static string F(double v, int places) { return v.ToString(places == 0 ? "0" : (places == 1 ? "0.0" : "0.00"), CultureInfo.InvariantCulture); }
        private static int Percent(double share) { return (int)Math.Round(share * 100.0, MidpointRounding.AwayFromZero); }

        /// <summary>Everything a page is written from, as it would be read off it: a page is written again only when this changes.</summary>
        internal static string Stamp(RailScene s)
        {
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            b.Append(s.View).Append(s.Trial ? 'T' : 'L').Append(s.Sound ? 'S' : '-').Append(s.Lit ? 'l' : '-').Append(s.Firing ? 'f' : '-').Append('|');
            for (int i = 0; i < s.Sections; i++) b.Append(Percent(s.Condition[i])).Append(',');
            if (s.View == 1) for (int i = 0; i < s.Sections; i++) b.Append(s.Charged[i] >= 0.995 ? 'c' : '.');
            if (s.View == 2) b.Append('|').Append(F(s.Limit, 1)).Append('|').Append(F(s.Dry, 1)).Append('|').Append(F(s.Laden, 1)).Append('|').Append(F(Axis(s), 0));
            if (s.View == 3) b.Append('|').Append(s.Pumps).Append('|').Append(F(s.Cooling, 1)).Append(s.Hot ? 'h' : '-').Append(s.SafetyOff ? 'o' : '-');
            return b.ToString();
        }

        internal static void Write(TubePen p, RailScene s)
        {
            string[] names = { "SLUG SPEED", "RAIL SECTIONS", "ACCELERATION BY SHIP MASS", "COOLING" };
            p.Text((s.Trial ? "SIM" : "LIVE") + " / " + names[s.View], 24, 36, 16);
            p.Text(!s.Sound ? "RAIL OPEN" : (s.Firing ? "THRUST" : (s.Lit ? "STANDBY" : "COLD")), 666, 36, 16, 1);
            p.L(20, 50, 670, 50, 1, 0.6);
            if (s.View == 0) Slug(p, s); else if (s.View == 1) Rail(p, s); else if (s.View == 2) Perf(p, s); else Cooling(p, s);
        }

        // ---------------------------------------------------------------- SLUG

        private const double Sx0 = 66, Sx1 = 470, Sy0 = 372, Sy1 = 92;
        private static double SlugX(int n, double i) { return Sx0 + (Sx1 - Sx0) * i / n; }
        private static double SlugY(double kms) { return Sy0 - (Sy0 - Sy1) * kms / (RailModel.Slug(RailModel.Most) / 1000.0); }

        private static void Slug(TubePen p, RailScene s)
        {
            int n = s.Sections;
            p.L(Sx0, Sy0, Sx1, Sy0); p.L(Sx0, Sy0, Sx0, Sy1);
            p.Text("KM/S", 24, 78, 13, -1, 0.7);
            for (int v = 200; v <= 600; v += 200) { p.Dash(Sx0, SlugY(v), Sx1, SlugY(v), 3, 8, 1, 0.5); p.Text(F(v, 0), Sx0 - 8, SlugY(v) + 5, 12, 1, 0.8); }
            if (n > 0) for (int i = 0; i <= n; i++) p.L(SlugX(n, i), Sy0, SlugX(n, i), Sy0 + 7);
            double worst = s.Worst;
            for (int i = 0; i < n; i++)
            {
                double q = s.Condition[i], x = SlugX(n, i) + 4, w = SlugX(n, 1) - SlugX(n, 0) - 8;
                p.Text("S" + (i + 1), SlugX(n, i + 0.5), Sy0 + 24, 12, 0, q == worst && Percent(q) < 100 ? 1 : 0.75);
                p.Box(x, Sy0 + 36, w, 20, 1.2);
                if (q > 0.0) p.Hatch(x, Sy0 + 36, w * q, 20, 5, 0.6);
                else { p.L(x, Sy0 + 36, x + w, Sy0 + 56, 2); p.L(x, Sy0 + 56, x + w, Sy0 + 36, 2); }
            }
            p.Text("CONDITION", Sx0, Sy0 + 78, 12, -1, 0.7); p.Text("TRACE SLOWED 1:100000", 666, Sy0 + 78, 12, 1, 0.75);
            if (n > 0 && Percent(worst) < 100)
            {
                p.Text("AS NEW", SlugX(n, n), SlugY(RailModel.Slug(n) / 1000.0) - 9, 12, 1, 0.8);
                Curve(p, n, 1.0, 1, 0.6, true);
            }
            if (s.Sound) Curve(p, n, worst, 2.1, 1, false);
            string[] what = { "AT TARGET", "SHOTS", "IN RAIL", "WORST" }, units = { "KM/S", "PER S", "MICROSEC", "%" };
            string[] value =
            {
                s.Sound ? F(RailModel.Slug(s.Effective) / 1000.0, 0) : "0", s.Firing ? F(RailModel.ShotsPerSecond, 1) : (s.Lit ? "0.002" : "0"),
                s.Sound ? F(RailModel.Transit(n, worst) * 1e6, 0) : "-", Percent(worst).ToString(CultureInfo.InvariantCulture)
            };
            for (int i = 0; i < 4; i++) { double y = 104 + i * 76; p.Text(what[i], 506, y, 12, -1, 0.75); p.Text(value[i], 506, y + 34, 25); p.Text(units[i], 666, y + 34, 12, 1, 0.75); }
        }

        private static void Curve(TubePen p, int n, double worst, double width, double level, bool dashed)
        {
            double lx = Sx0, ly = Sy0;
            for (int j = 1; j <= 60; j++)
            {
                double u = n * j / 60.0, x = SlugX(n, u), y = SlugY(RailModel.Slug(u * worst) / 1000.0);
                if (!dashed || j % 2 == 1) p.L(lx, ly, x, y, width, level);
                lx = x; ly = y;
            }
        }

        // ---------------------------------------------------------------- RAIL

        private static void Rail(TubePen p, RailScene s)
        {
            int n = s.Sections;
            const double x0 = 150, top = 100, foot = 280;
            p.Text("CONDITION", 24, top + 12, 12, -1, 0.75); p.Text("CHARGE %", 24, 338, 12, -1, 0.75); p.Text("GAIN KM/S", 24, 372, 12, -1, 0.75); p.Text("HELD BACK %", 24, 406, 12, -1, 0.75);
            double step = 510.0 / Math.Max(1, n), v2 = 0.0, one = RailModel.Slug(1) / 1000.0;
            int low = -1;
            for (int i = 0; i < n; i++) if (Percent(s.Condition[i]) < 100 && s.Condition[i] == s.Worst) { low = i; break; }
            for (int i = 0; i < n; i++)
            {
                double q = s.Condition[i], x = x0 + i * step, w = step * 0.5, bx = x + step * 0.25, mid = x + step / 2, h = (foot - top) * q, was = Math.Sqrt(v2);
                v2 += s.Sound ? one * one * s.Worst : 0.0;
                p.Text((i + 1).ToString(CultureInfo.InvariantCulture), mid, top - 14, 15, 0);
                p.Box(bx, top, w, foot - top, 1.1, 0.7);
                p.Hatch(bx, foot - h, w, h, 6, 0.75);
                if (q > 0.0) p.L(bx, foot - h, bx + w, foot - h, 2.2);
                p.Text(Percent(q).ToString(CultureInfo.InvariantCulture), mid, foot + 24, 14, 0);
                p.Text(s.Charged[i] >= 0.995 ? "100" : "0", mid, 338, 13, 0);
                p.Text(F(Math.Sqrt(v2) - was, 0), mid, 372, 13, 0);
                p.Text(s.Sound ? Percent(1.0 - s.Worst / q).ToString(CultureInfo.InvariantCulture) : "-", mid, 406, 13, 0);
                if (i == low || q <= 0.0) p.Box(x + 3, top - 36, step - 6, 358, 2.2);
            }
            p.Text(s.Sound ? (low >= 0 ? "S" + (low + 1) + " HOLDS THE RAIL TO " + Percent(s.Worst) + " %" : "ALL SECTIONS SOUND") : "NO SHOT CAN PASS THE BREAK", 24, 452, 15);
        }

        // ---------------------------------------------------------------- PERF

        private const double Px0 = 46, Px1 = 410, Py0 = 396, Py1 = 92;
        /// <summary>What the mass scale runs to, t: 300, or as many more hundreds as the ship needs.</summary>
        internal static double Axis(RailScene s) { return 300.0 * Math.Max(1.0, Math.Ceiling(Math.Max(s.Laden, s.Ship) / 300.0 - 1e-6)); }
        private static double PerfX(double axis, double t) { return Px0 + (Px1 - Px0) * t / axis; }
        private static double PerfY(double g) { return Py0 - (Py0 - Py1) * Math.Min(g, 9.0) / 9.0; }

        private static void Perf(TubePen p, RailScene s)
        {
            double axis = Axis(s), eff = s.Effective, limit = s.Limit;
            p.L(Px0, Py0, Px1, Py0); p.L(Px0, Py0, Px0, Py1);
            p.Text("G", 24, 80, 13, -1, 0.75);
            for (int i = 1; i <= 3; i++) { double m = axis * i / 3.0; p.L(PerfX(axis, m), Py0, PerfX(axis, m), Py0 + 7); p.Text(F(m, 0), PerfX(axis, m), Py0 + 24, 12, 0, 0.8); }
            p.Text("SHIP T", Px0, Py0 + 46, 12, -1, 0.75);
            for (int g = 1; g <= 9; g += 2) { p.L(Px0 - 5, PerfY(g), Px0, PerfY(g)); p.Text(F(g, 0), Px0 - 10, PerfY(g) + 5, 12, 1, 0.8); }
            p.Dash(Px0, PerfY(limit), Px1, PerfY(limit), 9, 5, 1.4);
            p.Text("LIMIT " + limit.ToString("0.#", CultureInfo.InvariantCulture) + " G", Px1, PerfY(limit) - 8, 12, 1);
            if (eff > 0.0)
            {
                double m0 = Math.Min(axis, RailScene.Lightest(eff, limit));
                p.L(PerfX(axis, m0), Py0, PerfX(axis, m0), PerfY(limit), 1.6);
                p.Hatch(Px0, PerfY(limit), PerfX(axis, m0) - Px0, Py0 - PerfY(limit), 9, 0.4);
                double lx = double.NaN, ly = 0.0;
                for (double m = RailScene.Lightest(eff, 9.0); m <= axis; m += axis / 75.0)
                {
                    double x = PerfX(axis, m), y = PerfY(RailScene.Gees(eff, m));
                    if (!double.IsNaN(lx)) p.L(lx, ly, x, y, 2.2);
                    lx = x; ly = y;
                }
                Mark(p, axis, eff, s.Dry, "DRY", true);
                if (s.Laden > s.Dry) Mark(p, axis, eff, s.Laden, "LADEN", false);
            }
            double[] at = { 446, 548, 606, 668 };
            Row(p, at, 96, new[] { "RAIL", "KM/S", "MN", "MIN T" }, 0.75);
            p.L(442, 106, 670, 106, 1, 0.6);
            // Every rail length, as this one's worst section would have it.
            double worst = s.Sound ? s.Worst : 0.0;
            for (int k = RailModel.Least; k <= RailModel.Most; k++)
            {
                double e = k * worst, y = 136 + (k - RailModel.Least) * 32;
                Row(p, at, y, new[] { F(k, 0), e > 0 ? F(Math.Round(RailModel.Exhaust(e) / 1e4, MidpointRounding.AwayFromZero) * 10.0, 0) : "-", e > 0 ? F(RailModel.Thrust(e) / 1e6, 2) : "-", e > 0 ? F(RailScene.Lightest(e, limit), 0) : "-" }, 1);
                if (k == s.Sections) p.Box(438, y - 20, 234, 28, 1.8);
            }
            p.Text("SHIP T", 446, 372, 12, -1, 0.75); p.Text("ACCEL G", 446, 406, 12, -1, 0.75);
        }

        private static void Mark(TubePen p, double axis, double eff, double tonnes, string name, bool dry)
        {
            double x = PerfX(axis, tonnes), y = PerfY(RailScene.Gees(eff, tonnes));
            p.L(x, y - 8, x, y + 8, 1.8);
            p.Text(name, x + (dry ? -6 : 8), y - (dry ? -22 : 24), 11, dry ? 1 : -1, 0.9);
        }

        private static void Row(TubePen p, double[] at, double y, string[] v, double level) { for (int i = 0; i < v.Length; i++) p.Text(v[i], at[i], y, 13, i > 0 ? 1 : -1, level); }

        // ---------------------------------------------------------------- COOLING

        private static void Cooling(TubePen p, RailScene s)
        {
            double heat = RailModel.Heat, left = heat;
            p.Text("HEAT AT THRUST  " + F(heat, 1) + " PUMPS", 24, 86, 14);
            for (int i = 0; i < 5; i++)
            {
                double x = 24 + i * 130, q = Math.Max(0.0, Math.Min(1.0, left));
                bool on = i < s.Pumps;
                left -= 1.0;
                if (on) p.Box(x, 112, 118, 110, 1.6); else p.L(x, 112, x + 118, 222, 1, 0.5);
                p.Hatch(x, 222 - 110 * q, 118, 110 * q, on ? 7 : 13, on ? 0.75 : 0.45);
                p.Text("P" + (i + 1), x + 59, 246, 14, 0, on ? 1 : 0.6);
            }
            p.Text(s.Hot ? (s.SafetyOff ? "NOT ENOUGH. CORE WILL HEAT." : "NOT ENOUGH. THRUST HELD.") : F(s.Cooling - heat, 1) + " PUMPS TO SPARE", 24, 286, 16);
            p.L(20, 304, 670, 304, 1, 0.6);
            double[] at = { 260, 360, 460, 560, 660 };
            string[] name = { "PUMPS FITTED", "LOAD THRUST %", "MAY WEAR TO %", "LOAD STANDBY %" };
            for (int r = 0; r < 4; r++)
            {
                double y = 334 + r * 34;
                p.Text(name[r], 24, y, 12, -1, 0.75);
                for (int k = 1; k <= 5; k++)
                {
                    double load = heat / k;
                    p.Text(r == 0 ? F(k, 0) : (r == 1 ? F(load * 100.0, 0) : (r == 2 ? (load > 1.0 ? "-" : F(load * 100.0, 1)) : F(EngineeringFace.StandbyLoad / k, 1))), at[k - 1], y, 14, 1);
                }
            }
            if (s.Pumps >= 1) p.Box(at[Math.Min(5, s.Pumps) - 1] - 62, 314, 72, 132, 1.8);
        }

        // ---------------------------------------------------------------- what moves

        /// <summary>The slug's cross running up its curve, or the ship's place on the mass curve and its figures. False when there is nothing to draw.</summary>
        internal static bool Live(TubePen p, RailScene s)
        {
            if (s.View == 0)
            {
                bool struck;
                double run = s.Lit && s.Sound ? StartScene.Replay(s.Trace, s.Sections, s.Worst, s.Firing, out struck) : -1.0;
                if (run < 0.0) return false;
                double u = run * s.Sections, x = SlugX(s.Sections, u), y = SlugY(RailModel.Slug(u * s.Worst) / 1000.0);
                p.L(x - 9, y, x + 9, y, 2); p.L(x, y - 9, x, y + 9, 2);
                return true;
            }
            if (s.View != 2) return false;
            double g = s.Pull;
            p.Text(F(s.Ship, 1), 668, 372, 17, 1); p.Text(g > 0.0 ? F(g, 2) : "0", 668, 406, 17, 1);
            if (!(g > 0.0)) return true;
            double cx = PerfX(Axis(s), s.Ship), cy = PerfY(g);
            p.L(cx - 13, cy, cx - 4, cy, 2); p.L(cx + 4, cy, cx + 13, cy, 2); p.L(cx, cy - 13, cx, cy - 4, 2); p.L(cx, cy + 4, cx, cy + 13, 2);
            if (cy + 16 < Py0) p.Dash(cx, cy + 16, cx, Py0, 3, 5, 1, 0.7);
            return true;
        }
    }

    /// <summary>
    /// The storage tube at work: a new page floods the glass, then is written stroke by stroke over a second and a half and stays.
    /// It is told the scene and the time, and says whether its picture has changed since it was last laid down.
    /// </summary>
    internal sealed class RailTube
    {
        private readonly TubePen page = new TubePen(), moving = new TubePen();
        private string stamp;
        private double started = -100.0;
        private int done;
        private float spent;
        private const double Pause = 0.42, Writing = 1.5;

        public bool Changed { get; private set; }               // the page, this time
        public bool Moved { get; private set; }                 // what is drawn over it
        public double Flash { get; private set; }

        /// <summary>finished: found already written, as when the panel is opened.</summary>
        public void Show(RailScene s, double now, bool finished = false)
        {
            string want = RailPages.Stamp(s);
            Changed = false;
            if (want != stamp)
            {
                stamp = want; page.Clear(); RailPages.Write(page, s);
                started = finished ? now - 100.0 : now; done = 0; spent = 0f; Changed = true;
            }
            double since = now - started, t = since - Pause;
            if (done < page.Strokes.Count)
            {
                double target = t < 0.0 ? 0.0 : page.Total * Math.Min(1.0, t / Writing);
                while (done < page.Strokes.Count && (t >= Writing || spent + page.Strokes[done].Length + TubePen.Move <= target)) spent += page.Strokes[done++].Length + TubePen.Move;
                Part = done < page.Strokes.Count && t > 0.0 ? (float)Math.Max(0.0, Math.Min(1.0, (target - spent) / (page.Strokes[done].Length + TubePen.Move))) : 0f;
                Changed = true;
            }
            Flash = since >= 0.0 && since < 0.5 ? (since < 0.1 ? since * 6.0 : 0.6 * Math.Exp(-(since - 0.1) * 8.0)) : 0.0;
            bool had = moving.Strokes.Count > 0;
            moving.Clear();
            bool has = done >= page.Strokes.Count && t > Writing && RailPages.Live(moving, s);
            Moved = had || has;
        }

        public List<TubePen.Line> Page { get { return page.Strokes; } }
        public int Written { get { return done; } }             // strokes of it on the glass
        public float Part { get; private set; }                 // of the next one
        public List<TubePen.Line> Moving { get { return moving.Strokes; } }

        /// <summary>Where a point of the sheet lands on the curved glass.</summary>
        internal static void Bend(ref float x, ref float y)
        {
            float u = x / RailPages.Wide * 2f - 1f, v = y / RailPages.High * 2f - 1f, q = 1f - 0.022f * (u * u + v * v);
            x = (u * q + 1f) * RailPages.Wide / 2f; y = (v * q + 1f) * RailPages.High / 2f;
        }
    }
}
