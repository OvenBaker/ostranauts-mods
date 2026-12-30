using System;

namespace Torchship
{
    /// <summary>
    /// The ring's manual in use at the panels, as the nav console's note is at that one: tucked at the panel's lower edge until it
    /// is pulled up, up in a quarter of a second, and it can be dragged aside while the ship flies on. One of these is kept for
    /// each ring and both panels show it, so it is the same book at the same page on either.
    ///
    /// Places are in panel units from the panel's bottom left, y up, and the book is placed by its middle. The game shows nothing past
    /// the edges of the space it gives a panel, so the panel is drawn a little smaller than that, at the top of it, and the manual lies on
    /// the ledge left below.
    /// </summary>
    internal sealed class RingBook
    {
        /// <summary>Leaves in the book, Portuguese on the left and the same page in English on the right: the two covers, then fourteen pages.</summary>
        internal const int Leaves = 16;
        internal const float LeafW = 463f, LeafH = LeafW * 842f / 650f, BarH = LeafW * 60f / 650f, Wide = 2f * LeafW, High = LeafH + BarH;
        /// <summary>The leaf that shows each panel.</summary>
        internal const int CoolingLeaf = 2, RingLeaf = 4;
        internal const float Seconds = 0.25f;
        private const float RestX = 605.5f, RestY = RingFace.H - 2f - High / 2f, Under = 760f, Lean = 6.4f;

        /// <summary>The panel's size in the space the game gives it, and how much of that is left below it, in panel units.</summary>
        internal const float Board = 0.944f, Ledge = RingFace.H / Board - RingFace.H;

        // the strip that shows of it when it is tucked: its top right corner, how far it leans and how much of it there is to press
        internal const float TuckX = 1185f, TuckW = 430f, TuckH = 120f, TuckLean = 1f;
        private const float TuckY = 2f;

        internal enum Part { None, Tuck, Back, On, Shut, Page }

        internal bool Raised;
        internal int Leaf;                                                                // the left-hand one of the two that show: even
        internal float X, Y;                                                              // how far it has been dragged from the middle of the panel
        private int from = -1;                                                            // the panel it was last pulled up on

        internal bool CanBack { get { return Leaf > 0; } }
        internal bool CanOn { get { return Leaf + 2 < Leaves; } }
        /// <summary>Turns one pair of pages back (-1) or on (1). False at either end.</summary>
        internal bool Turn(int way)
        {
            int to = Leaf + 2 * way;
            if (to < 0 || to >= Leaves) return false;
            Leaf = to;
            return true;
        }

        /// <summary>Pulls it up on a panel whose own page is this leaf. It opens where it was left, unless it is at the cover or was last used at the other panel.</summary>
        internal void Raise(int leaf)
        {
            if (from >= 0 && from != leaf || Leaf == 0) Leaf = leaf;
            from = leaf; Raised = true;
        }
        internal void Drop() { Raised = false; }

        /// <summary>Moves it with the hand, always leaving enough on the panel to take hold of again, and never its bar above the panel's top.</summary>
        internal void Move(float x, float y)
        {
            X = Math.Max(180f - Wide / 2f - RestX, Math.Min(RingFace.W - 180f + Wide / 2f - RestX, x));
            Y = Math.Max(60f - High / 2f - RestY, Math.Min(RingFace.H - High / 2f - RestY, y));
        }

        /// <summary>Where its middle is and how far it leans, in degrees clockwise, with it this far up: 0 out of sight, 1 up.</summary>
        internal void Place(float up, out float x, out float y, out float lean)
        {
            float t = up * up * (3f - 2f * up);
            x = RestX + X; y = RestY + Y - (1f - t) * Under; lean = (1f - t) * Lean;
        }

        internal float TuckTop(float up) { return TuckY - 60f * up; }

        /// <summary>What is under the hand, with the book up or tucked. at: from the middle of the book when it is up, else from the panel's corner.</summary>
        internal Part At(float x, float y, float up)
        {
            if (up >= 1f)
            {
                float a = x - RestX - X + Wide / 2f, d = RestY + Y + High / 2f - y, unit = LeafW / 650f;     // from its top left corner, down
                if (a >= 0f && a <= Wide && d >= 0f && d <= High)
                {
                    if (d >= 8f * unit && d <= 52f * unit)
                    {
                        if (a >= 858f * unit && a <= 923f * unit) return Part.Back;
                        if (a >= 1118f * unit && a <= 1180f * unit) return Part.On;
                        if (a >= 1189f * unit && a <= 1292f * unit) return Part.Shut;
                    }
                    return Part.Page;
                }
            }
            double t = TuckLean * Math.PI / 180.0, bx = x - TuckX, by = y - TuckTop(up), along = bx * Math.Cos(t) - by * Math.Sin(t), over = bx * Math.Sin(t) + by * Math.Cos(t);
            return along >= -TuckW && along <= 0.0 && over <= 4.0 && over >= -TuckH ? Part.Tuck : Part.None;
        }

        // ---- kept with the reactor: whether it is up, its page, its place and the panel it was last used at
        internal string Save() { return string.Join(" ", new[] { Raised ? "1" : "0", Leaf.ToString(Inv), X.ToString("0", Inv), Y.ToString("0", Inv), from.ToString(Inv) }); }
        internal void Load(string text)
        {
            string[] f = (text ?? "").Split(' ');
            int leaf, p; float x, y;
            if (f.Length != 5 || !int.TryParse(f[1], out leaf) || !float.TryParse(f[2], System.Globalization.NumberStyles.Float, Inv, out x) || !float.TryParse(f[3], System.Globalization.NumberStyles.Float, Inv, out y) || !int.TryParse(f[4], out p)) return;
            Raised = f[0] == "1"; Leaf = Math.Max(0, Math.Min(Leaves - 2, leaf / 2 * 2)); from = p; Move(x, y);
        }
        private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        /// <summary>The picture of a leaf, 0 to 15.</summary>
        internal static readonly string[] Pictures = Names();
        private static string[] Names() { string[] all = new string[Leaves]; for (int i = 0; i < Leaves; i++) all[i] = "RingManual" + (i + 1).ToString("00", Inv) + ".png"; return all; }
    }
}
