// The Approach View module's sums: from where the target is, how the two move against each other and what the ship can push,
// how fast it closes, how wide it will pass and where it must start to brake. And its picture, written as strokes on a sheet
// for a tube to show. No game code and no Unity.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Torchship
{
    /// <summary>What is known of a ship and its target. Metres and seconds; the frame is the map's, y up.</summary>
    internal struct ApproachSight
    {
        internal string Name;               // null: nothing under the crosshair
        internal double Dx, Dy;             // from the ship to the target, middle to middle
        internal double Vx, Vy;             // the ship's motion against the target
        internal double Facing;             // the ship's turn, radians anticlockwise from the map's up
        internal double Contact;            // middle to middle when the two touch
        internal double Push;               // m/s2, everything the engine mode in hand gives
        internal double Gx, Gy;             // m/s2, the pull on the ship that the target does not feel too: nought beside another ship in the same orbit
        internal double HeightKm, Climb;    // over the ground
    }

    /// <summary>The figures. NaN where there is nothing true to say.</summary>
    internal struct ApproachReading
    {
        internal bool Any;                  // there is a target
        internal double Range;              // m, skin to skin: Target Data's RNG
        internal double Closing;            // m/s toward it, minus away
        internal double Crossing;           // m/s, plus to the right as seen looking at it: Target Data's VCRS
        internal double Bearing;            // degrees off the nose, plus to the right
        internal double Eta;                // s, range over closing speed: until she is there, or level with it, if nothing is touched
        internal double Miss;               // m, skin to skin, how wide she passes if nothing is touched. Nought: she will touch it
        internal double Pass;               // m, middle to middle and plus to the right: the same, for the picture
        internal double Slope;              // m to the right for each metre nearer
        internal double Brake;              // m, the range at which a full push must start to stop her at it. Infinite: she cannot
        internal bool Wide, Late;           // she will pass it by; the range to brake at is behind her
        internal bool Ground;               // down matters here
        internal double Down;               // radians clockwise from the line to the target
        internal double HeightKm, Climb;
    }

    internal static class ApproachModel
    {
        internal const double Still = 0.05;         // m/s: slower than this she has no track worth drawing
        internal const double Falls = 0.1;          // m/s2: a pull the target does not feel, from which the ground is shown

        internal static ApproachReading Read(ApproachSight s)
        {
            ApproachReading r = new ApproachReading { Eta = double.NaN, Miss = double.NaN, Brake = double.NaN, HeightKm = double.NaN, Climb = double.NaN };
            double far = Math.Sqrt(s.Dx * s.Dx + s.Dy * s.Dy);
            if (s.Name == null || !(far > 0.0) || double.IsInfinity(far)) return r;
            r.Any = true;
            double ux = s.Dx / far, uy = s.Dy / far;                // along the line to it; to the right of that line is (uy, -ux)
            r.Range = Math.Max(0.0, far - s.Contact);
            r.Closing = s.Vx * ux + s.Vy * uy;
            r.Crossing = s.Vx * uy - s.Vy * ux;
            // The nose is up the map at no turn, and a turn is anticlockwise.
            r.Bearing = Turn(Math.Atan2(ux, uy) + s.Facing) * 180.0 / Math.PI;

            double speed = Math.Sqrt(r.Closing * r.Closing + r.Crossing * r.Crossing), pull = Math.Sqrt(s.Gx * s.Gx + s.Gy * s.Gy);
            if (r.Closing > Still)
            {
                r.Eta = r.Range / r.Closing;
                r.Pass = far * r.Crossing / speed;
                r.Slope = r.Crossing / r.Closing;
                r.Miss = Math.Max(0.0, Math.Abs(r.Pass) - s.Contact);
                r.Wide = r.Miss > 0.0;
                // Braking is a push straight against her motion. What pulls her that way or aside comes out of the push first.
                double bx = s.Vx / speed, by = s.Vy / speed, on = s.Gx * bx + s.Gy * by, aside = s.Gx * by - s.Gy * bx;
                double left = s.Push * s.Push - aside * aside, slows = left > 0.0 ? Math.Sqrt(left) - on : 0.0;
                r.Brake = slows > 0.0 ? r.Closing * speed / (2.0 * slows) : double.PositiveInfinity;
                r.Late = r.Brake > r.Range;
            }
            if (pull >= Falls)
            {
                r.Ground = true;
                r.Down = Math.Atan2(s.Gx * uy - s.Gy * ux, s.Gx * ux + s.Gy * uy);
                r.HeightKm = s.HeightKm; r.Climb = s.Climb;
            }
            return r;
        }

        /// <summary>An angle as -pi to pi.</summary>
        private static double Turn(double a) { return a - 2.0 * Math.PI * Math.Floor((a + Math.PI) / (2.0 * Math.PI)); }

        /// <summary>What one mark of the scale stands for: 1, 2 or 5 and noughts, so that there are two to five of them.</summary>
        internal static double Mark(double range)
        {
            if (!(range > 0.0)) return 0.0;
            double ten = Math.Pow(10.0, Math.Floor(Math.Log10(range)));
            foreach (double m in new[] { 0.2, 0.5, 1.0, 2.0 }) if (range / (ten * m) <= 5.0) return ten * m;
            return ten * 2.0;
        }

        // ---------------------------------------------------------------- figures

        internal static string Far(double m)
        {
            if (double.IsNaN(m)) return "-";
            if (double.IsInfinity(m)) return "NEVER";
            double a = Math.Abs(m);
            if (a < 999.5) return N(m, a < 9.95 ? 1 : 0) + " M";
            if (a < 999.5e3) return N(m / 1e3, a < 9.995e3 ? 2 : a < 99.95e3 ? 1 : 0) + " KM";
            if (a < 7.48e10) return a < 999.5e6 ? N(m / 1e3, 0) + " KM" : N(m / 1e9, 2) + " GM";
            return N(m / 149597870700.0, 2) + " AU";
        }

        internal static string Fast(double v)
        {
            if (double.IsNaN(v)) return "-";
            double a = Math.Abs(v);
            return a < 999.5 ? N(v, a < 99.95 ? 1 : 0) + " M/S" : N(v / 1e3, a < 99.95e3 ? 2 : 0) + " KM/S";
        }

        /// <summary>A length of time, in its two largest parts.</summary>
        internal static string Long(double s)
        {
            if (double.IsNaN(s) || double.IsInfinity(s)) return "-";
            const double Day = 86400.0, Year = 365.25 * Day;
            if (s >= Year) return N(s / Year, s < 9.95 * Year ? 1 : 0) + " Y";
            int t = (int)s;
            if (t < 60) return t + " S";
            if (t < 3600) return t / 60 + "M " + (t % 60).ToString("00") + "S";
            if (t < 86400) return t / 3600 + "H " + (t / 60 % 60).ToString("00") + "M";
            return t / 86400 + "D " + (t / 3600 % 24).ToString("00") + "H";
        }

        internal static string Aside(double degrees) { return N(degrees, Math.Abs(degrees) < 99.95 ? 1 : 0) + "°"; }

        private static string N(double v, int places)
        {
            string s = v.ToString(places == 0 ? "0" : places == 1 ? "0.0" : "0.00", CultureInfo.InvariantCulture);
            return s == "-0" || s == "-0.0" || s == "-0.00" ? s.Substring(1) : s;
        }
    }

    /// <summary>
    /// The picture: the ship at the foot, always, and the target at the head, so the line between them is the line to it and
    /// not the map's up. The tube has two colours. What is wrong is in the second.
    /// </summary>
    internal static class ApproachSheet
    {
        internal const float Wide = 246f, High = 300f;
        private const double Cx = Wide / 2.0, Head = 45.0, Foot = 169.0, Side = 13.0, Rule = 197.0, Fine = 1.0;          // Fine: a small letter's stroke

        /// <summary>Writes it all anew. blink: whether what flashes is lit now.</summary>
        internal static void Write(TubePen fair, TubePen bad, ApproachReading r, string name, bool blink)
        {
            fair.Clear(); bad.Clear();
            Ship(fair, r.Any ? r.Bearing : 0.0);
            fair.L(Side, Rule, Wide - Side, Rule, 1.0, 0.45);
            if (!r.Any)
            {
                fair.Text("NO TARGET", Cx, 100.0, 15.0, 0, 0.9);
                Figures(fair, bad, new[] { "RANGE", "-", "", "CLOSING", "-", "", "CROSSING", "-", "", "BEARING", "-", "", "MISS", "-", "", "BRAKE AT", "-", "" });
                return;
            }
            double size = Math.Min(15.0, (Wide - 2.0 * Side) / Math.Max(1.0, (name ?? "?").Length * 0.684));
            fair.Text(name ?? "?", Cx, 25.0, size, 0);
            fair.Box(Cx - 7.0, Head - 7.0, 14.0, 14.0, 1.7);

            // The scale: drawn from her middle to its middle with their skins' room left out, so the target's edge is range nought.
            double tall = Foot - Head, per = r.Range > 0.0 ? tall / r.Range : 0.0;
            fair.L(Cx, Head + 10.0, Cx, Foot - 15.0, 1.0, 0.4);
            double mark = ApproachModel.Mark(r.Range);
            if (mark > 0.0)
            {
                for (int i = 1; i * mark < r.Range; i++)
                {
                    double y = Head + i * mark * per;
                    if (y > Head + 12.0 && y < Foot - 18.0) fair.L(Cx - 5.0, y, Cx + 5.0, y, 1.0, 0.55);
                }
                fair.Text("DIV " + ApproachModel.Far(mark).Replace(".00", "").Replace(".0 ", " "), Wide - Side, Rule - 6.0, 9.0, 1, 0.75, Fine);
            }

            // The track goes on one side. What has to be read goes on the other.
            // Lined up, there is no side to it: the left, so that what is read does not jump about as she trims.
            bool right = !r.Wide || r.Crossing >= 0.0;
            Track(fair, bad, r, right, per);
            Drift(fair, bad, r, r.Crossing >= 0.0);
            if (!double.IsNaN(r.Brake)) Brake(fair, bad, r, right, per, blink);
            fair.Text("ETA " + ApproachModel.Long(r.Eta), right ? Side : Wide - Side, Head + 0.5, 12.0, right ? -1 : 1, 1.0, 1.4);
            if (r.Ground) Down(fair, r.Down, right ? 38.0 : Wide - 38.0, 122.0);

            Figures(fair, bad, new[]
            {
                "RANGE", ApproachModel.Far(r.Range), "", "CLOSING", ApproachModel.Fast(r.Closing), r.Late ? "!" : "",
                "CROSSING", ApproachModel.Fast(r.Crossing), r.Wide ? "!" : "", "BEARING", ApproachModel.Aside(r.Bearing), "",
                r.Ground ? "HEIGHT" : "MISS", r.Ground ? ApproachModel.Far(r.HeightKm * 1000.0) : ApproachModel.Far(r.Miss), !r.Ground && r.Wide ? "!" : "",
                r.Ground ? "CLIMB" : "BRAKE AT", r.Ground ? ApproachModel.Fast(r.Climb) : ApproachModel.Far(r.Brake), !r.Ground && r.Late ? "!" : ""
            });
        }

        private static void Ship(TubePen p, double bearing)
        {
            double a = -bearing * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a);
            double[] x = { 0, 8, 0, -8 }, y = { -13, 9, 4.5, 9 };
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                p.L(Cx + x[i] * c - y[i] * s, Foot + x[i] * s + y[i] * c, Cx + x[j] * c - y[j] * s, Foot + x[j] * s + y[j] * c, 1.8);
            }
        }

        private static void Track(TubePen fair, TubePen bad, ApproachReading r, bool right, double per)
        {
            if (double.IsNaN(r.Miss) || !(per > 0.0)) return;
            TubePen p = r.Wide ? bad : fair;
            double tall = Foot - Head, edge = Cx - Side, off = r.Wide ? r.Miss * per * (right ? 1.0 : -1.0) : 0.0;
            // Not less than shows as a miss, and not off the glass.
            if (r.Wide && Math.Abs(off) < 9.0) off = right ? 9.0 : -9.0;
            double way = Math.Abs(r.Slope) * tall > edge * 1.02 ? edge / Math.Max(Math.Abs(r.Slope) * tall, Math.Abs(off)) : 1.0;
            bool shown = Math.Abs(off) <= edge && way >= 1.0;
            double tx = shown ? Cx + off : Cx + (right ? edge : -edge), ty = shown ? Head : Foot - tall * way;
            double dx = tx - Cx, dy = ty - Foot, len = Math.Sqrt(dx * dx + dy * dy), from = Math.Min(16.0, len * 0.5);
            p.Dash(Cx + dx * from / len, Foot + dy * from / len, tx, r.Wide ? ty : Head + 8.0, 5.0, 4.0, 1.7);
            if (!r.Wide) return;
            if (!shown) { Tip(p, tx, ty, dx / len, dy / len, 7.0); return; }
            double s = right ? 1.0 : -1.0;
            p.L(tx, Head - 5.0, tx, Head + 5.0, 1.6);
            if (Math.Abs(off) > 11.0) p.L(Cx + 9.0 * s, Head, tx, Head, 1.0, 0.55);
        }

        private static void Drift(TubePen fair, TubePen bad, ApproachReading r, bool right)
        {
            double v = Math.Abs(r.Crossing);
            if (v < ApproachModel.Still) return;
            double s = right ? 1.0 : -1.0, from = Cx + 17.0 * s, to = from + s * Math.Min(38.0, 9.0 + 12.0 * Math.Log10(1.0 + v));
            TubePen p = r.Wide ? bad : fair;
            p.L(from, Foot, to, Foot, 1.8);
            Tip(p, to, Foot, s, 0.0, 6.0);
        }

        private static void Brake(TubePen fair, TubePen bad, ApproachReading r, bool right, double per, bool blink)
        {
            if (r.Late && !blink) return;
            TubePen p = r.Late ? bad : fair;
            double y = r.Late ? Foot + 18.0 : Math.Max(Head + 13.0, Math.Min(Foot - 18.0, Head + r.Brake * per)), s = right ? -1.0 : 1.0;
            p.L(Cx - 17.0, y, Cx - 6.0, y, 2.2); p.L(Cx + 6.0, y, Cx + 17.0, y, 2.2);
            p.Text("BRAKE", Cx + 21.0 * s, y + 3.4, 9.5, right ? 1 : -1, 1.0, 1.15);
        }

        private static void Down(TubePen p, double down, double x, double y)
        {
            const double Round = 19.0;
            double gx = Math.Sin(down), gy = -Math.Cos(down);
            for (int i = 0; i < 24; i++)
            {
                double a = i * Math.PI / 12.0, b = a + Math.PI / 12.0;
                p.L(x + Round * Math.Cos(a), y + Round * Math.Sin(a), x + Round * Math.Cos(b), y + Round * Math.Sin(b), 1.0, 0.45);
            }
            p.L(x - gx * 11.0, y - gy * 11.0, x + gx * 11.0, y + gy * 11.0, 1.8);
            Tip(p, x + gx * 11.0, y + gy * 11.0, gx, gy, 6.0);
            double hx = x + gx * Round, hy = y + gy * Round;
            p.L(hx - gy * 11.0, hy + gx * 11.0, hx + gy * 11.0, hy - gx * 11.0, 2.0);
            p.Text("GROUND", x, y - 26.0, 9.0, 0, 0.75, Fine);
        }

        /// <summary>An arrow's head at the end of a line running this way.</summary>
        private static void Tip(TubePen p, double x, double y, double dx, double dy, double size)
        {
            const double C = 0.819, S = 0.574;
            p.L(x, y, x - size * (dx * C - dy * S), y - size * (dy * C + dx * S), 1.8);
            p.L(x, y, x - size * (dx * C + dy * S), y - size * (dy * C - dx * S), 1.8);
        }

        /// <summary>Six figures, two across: what each is, what it reads, and "!" if it is wrong.</summary>
        private static void Figures(TubePen fair, TubePen bad, string[] all)
        {
            for (int i = 0; i < 6; i++)
            {
                double x = i % 2 == 0 ? Side : Cx + 8.0, y = Rule + 13.0 + i / 2 * 29.5;
                fair.Text(all[3 * i], x, y, 9.0, -1, 0.75, Fine);
                (all[3 * i + 2] == "!" ? bad : fair).Text(all[3 * i + 1], x, y + 15.5, 14.5);
            }
        }
    }
}
