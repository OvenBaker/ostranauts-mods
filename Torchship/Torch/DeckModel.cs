using System;
using System.Collections.Generic;
using System.Globalization;

namespace Torchship
{
    /// <summary>
    /// A drydock's open deck, with nothing of the game in it: what lies where, from Torchship/res/TsHuygensDeck.txt or TsMarsDeck.txt, its one
    /// picture put together from the game's own floor plates, and where that picture comes when the game has turned and moved
    /// the level to meet a ship. The game's side is Game/DrydockDeck.cs; tools/station-plan.py draws the same deck from the
    /// same file, and docs/YARDS.md has the reasons.
    /// </summary>
    internal sealed class DeckModel
    {
        /// <summary>A deck's lamps, as the game knows them.</summary>
        internal const string Lamp = "ItmTsDeckLamp";
        /// <summary>A tile of the deck with no plate: the ground shows through.</summary>
        internal const char Bare = ' ';
        /// <summary>What holds the level's grid out to the deck's far corners: see DrydockDeck.</summary>
        internal const string Corner = "ItmTsDeckCorner";
        /// <summary>The corridor to the berth: the picture of one section, four tiles of it, and its walls and floor, which have no picture of their own.</summary>
        internal const string Bridge = "ItmTsBridge", BridgeWall = "ItmTsBridgeWall", BridgeFloor = "ItmTsBridgeFloor";
        internal const int Section = 4;
        /// <summary>The light each lamp gives: stock's ceiling light's.</summary>
        internal const string Light = "Ceiling1x1White";
        internal const int Px = 16;

        /// <summary>Picture, what lies over it, and its relief: the game's own for that picture (the name and an n), or another's where the game has none.</summary>
        internal struct Plate { internal string Picture, Relief, Over; internal bool Turned; }
        internal struct Sign { internal string Picture; internal double X, Y; }

        /// <summary>The top left tile of the deck, counted as the station's plan counts them, and its size in tiles.</summary>
        internal int Left, Top, Wide, High;
        /// <summary>The largest ships it takes whole, in the game's own classes (Ship.CalculateRating).</summary>
        internal string Class;
        /// <summary>The planet's own ground, laid all round and under the deck: the game's background, and how many tiles one piece of it is wide. Null in space.</summary>
        internal string Ground;
        internal int GroundTiles;
        /// <summary>That ground's own picture and relief, from the game's data; null until they are known, and in space.</summary>
        internal string GroundPicture, GroundRelief;
        /// <summary>The corridor: its middle column, its first row and how many rows long it is.</summary>
        internal int BridgeCol, BridgeRow, BridgeLong;
        internal readonly Dictionary<char, Plate> Plates = new Dictionary<char, Plate>();
        internal readonly List<Sign> Signs = new List<Sign>();
        internal readonly List<string> Rows = new List<string>();
        /// <summary>The tiles with a lamp in them, counted like the rest.</summary>
        internal readonly List<int[]> Lamps = new List<int[]>();

        internal DeckModel(string text)
        {
            bool map = false;
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                if (map) { if (raw.Length > 0) Rows.Add(raw.Replace('.', Bare)); continue; }
                string[] w = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (w.Length == 0 || w[0] == "#") continue;
                if (w[0] == "map") { map = true; Left = int.Parse(w[1]); Top = int.Parse(w[2]); }
                else if (w[0] == "class") Class = w[1];
                else if (w[0] == "ground") { Ground = w[1]; GroundTiles = int.Parse(w[2]); }
                else if (w[0] == "bridge") { BridgeCol = int.Parse(w[1]); BridgeRow = int.Parse(w[2]); BridgeLong = int.Parse(w[3]); }
                else if (w[0] == "plate") Plates[w[1][0]] = new Plate { Picture = w[2], Relief = w.Length > 4 && w[3] == "relief" ? w[4] : w[2] + "n", Turned = w.Length > 3 && w[3] == "turned" };
                else if (w[0] == "lamp") Plates[w[1][0]] = new Plate { Picture = Plates[w[2][0]].Picture, Relief = Plates[w[2][0]].Relief, Over = w[3] };
                else if (w[0] == "sign") Signs.Add(new Sign { Picture = w[1], X = Number(w[2]), Y = Number(w[3]) });
                else throw new FormatException("the deck's file has a line that is not understood: " + raw);
            }
            High = Rows.Count;
            Wide = Rows[0].Length;
            for (int r = 0; r < High; r++)
            {
                if (Rows[r].Length != Wide) throw new FormatException("row " + r + " of the deck is " + Rows[r].Length + " tiles long, not " + Wide);
                for (int c = 0; c < Wide; c++) if (Rows[r][c] != Bare && Plates[Rows[r][c]].Over != null) Lamps.Add(new[] { Left + c, Top + r });
            }
        }

        private static double Number(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

        /// <summary>
        /// The whole deck as one picture, red, green, blue and alpha from the top left. "pixels" gives a picture of the game's in the
        /// same way, with its width. Lettering and lamps lie flat, so the relief (norm) is the plates' alone.
        /// </summary>
        internal byte[] Compose(Func<string, KeyValuePair<int, byte[]>> pixels, bool norm)
        {
            int wide = Wide * Px;
            byte[] into = new byte[4 * wide * High * Px];
            // The game does not show what lies under a clear part of a picture: it shows the sky, which over a planet is the planet far below. So
            // where there is ground it is in the deck's picture too, the same piece of it that lies there.
            if (GroundPicture != null) Under(into, wide, pixels(norm ? GroundRelief : GroundPicture));
            for (int r = 0; r < High; r++)
                for (int c = 0; c < Wide; c++)
                {
                    if (Rows[r][c] == Bare) continue;
                    Plate p = Plates[Rows[r][c]];
                    Lay(into, wide, c * Px, r * Px, pixels(norm ? p.Relief : p.Picture), p.Turned, norm);
                    if (!norm && p.Over != null) Lay(into, wide, c * Px, r * Px, pixels(p.Over), false, false);
                }
            if (norm) return into;
            foreach (Sign s in Signs)
            {
                KeyValuePair<int, byte[]> art = pixels(s.Picture);
                int w = art.Key, h = art.Value.Length / 4 / w;
                Lay(into, wide, (int)Math.Round((s.X - Left + 0.5) * Px - w / 2.0), (int)Math.Round((s.Y - Top + 0.5) * Px - h / 2.0), art, false, false);
            }
            return into;
        }

        /// <summary>The ground's picture under all of the deck's: the middle one of its pieces lies with its middle at the deck's (Spread).</summary>
        private void Under(byte[] into, int wide, KeyValuePair<int, byte[]> art)
        {
            int w = art.Key, h = art.Value.Length / 4 / w, high = High * Px;
            for (int y = 0; y < high; y++)
                for (int x = 0; x < wide; x++)
                    Array.Copy(art.Value, 4 * (Wrap(y + h / 2 - high / 2, h) * w + Wrap(x + w / 2 - wide / 2, w)), into, 4 * (y * wide + x), 4);
        }
        private static int Wrap(int n, int size) { return (n % size + size) % size; }

        /// <summary>One picture onto the deck's at x, y, by its own transparency. Half a turn also turns the way a relief leans.</summary>
        private static void Lay(byte[] into, int wide, int x, int y, KeyValuePair<int, byte[]> art, bool turned, bool norm)
        {
            byte[] from = art.Value;
            int n = from.Length / 4;
            for (int i = 0; i < n; i++)
            {
                int at = 4 * (turned ? n - 1 - i : i), to = 4 * ((y + i / art.Key) * wide + x + i % art.Key), a = from[at + 3];
                for (int k = 0; k < 3; k++)
                {
                    int v = from[at + k];
                    if (norm && turned && k < 2) v = 255 - v;
                    into[to + k] = (byte)((v * a + into[to + k] * (255 - a) + 127) / 255);
                }
                into[to + 3] = (byte)Math.Max(into[to + 3], a);
            }
        }

        /// <summary>
        /// Where something comes that the plan has so far right of and above the berth's docking port, when that port stands at
        /// portX, portY and has been turned clockwise by so many quarters, as the game turns a whole ship (Ship.RotateCW).
        /// </summary>
        internal static double[] Placed(double right, double up, int quarters, double portX, double portY)
        {
            for (int i = 0; i < Quarters(quarters); i++) { double was = right; right = up; up = -was; }
            return new[] { portX + right, portY + up };
        }

        /// <summary>
        /// Where the pieces of ground lie from the middle of the deck: enough of them that however far a player looks out from it, there is ground.
        /// </summary>
        internal List<double[]> Spread()
        {
            List<double[]> all = new List<double[]>();
            if (Ground != null) for (int r = -2; r <= 2; r++) for (int c = -2; c <= 2; c++) all.Add(new double[] { c * GroundTiles, r * GroundTiles });
            return all;
        }

        /// <summary>0 to 3.</summary>
        internal static int Quarters(int n) { return (n % 4 + 4) % 4; }

        /// <summary>Whether a place is on a deck of this size whose middle is here, turned so.</summary>
        internal bool On(double x, double y, double midX, double midY, int quarters)
        {
            bool side = Quarters(quarters) % 2 == 1;
            return Math.Abs(x - midX) <= (side ? High : Wide) / 2.0 && Math.Abs(y - midY) <= (side ? Wide : High) / 2.0;
        }
    }
}
