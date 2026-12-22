using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The pure rules of swapping a stock wall cooler for a Standard Wall Cooler and a five-triangle 450 K hull radiator:
    /// where both can go, by the game's own fitting rule (Item.CheckFit), and how a swap that fails half way is undone. The
    /// radiator takes the old cooler's own wall and its place on the hull, so its view of space is the one it had.
    /// </summary>
    internal static class MigrationModel
    {
        internal const string JobWaiting = "a job on it is waiting", NoRoom = "its cold side is in no airtight room",
            NoRadiator = "the radiator does not fit in its place", NoWall = "no free wall of its room is in reach of the radiator",
            NoPower = "the free walls in reach have no power";

        /// <summary>One kind of part as the game's data has it, unturned: its tiles from the top left, and the ring round them.</summary>
        internal sealed class Shape
        {
            internal int W, H;
            internal string[][] Adds;                   // W x H: the conditions each tile gets
            internal string[][] Needs, Forbids;         // (W + 2) x (H + 2): what each tile must and must not have
            internal int UseX, UseY;                    // the "use" point, in sixteenths of a tile from the centre
            internal int[] Power;                       // the power points, x and y in turn
        }

        /// <summary>Where a part stands: its centre in the world, and the way its right side points.</summary>
        internal struct Spot
        {
            internal double X, Y;
            internal int RightX, RightY;
            internal int Length;                        // a cooler: wall tiles to the radiator
            internal bool Live;                         // a cooler: its power points are on the old cooler's supply, or any if that had none
            internal bool InTheWay;                     // a cooler: it takes wall that the radiator of a stock cooler not yet swapped will want
            internal double Turn { get { return RightX == 1 ? 0.0 : RightY == 1 ? 90.0 : RightX == -1 ? 180.0 : 270.0; } }
        }

        /// <summary>The ship as it stands, the old cooler still on it. Tiles by their place in the world.</summary>
        internal abstract class Deck
        {
            internal abstract bool Exists(int x, int y);
            /// <summary>How many times over a tile has a condition.</summary>
            internal abstract double Amount(int x, int y, string cond);
            /// <summary>The airtight room a tile is in, or null.</summary>
            internal abstract object Room(int x, int y);
            /// <summary>A power supply reaches this tile, and one of the old cooler's if it had any.</summary>
            internal abstract bool Live(int x, int y);
        }

        /// <summary>
        /// The places the new cooler can have once the radiator is where the old cooler was, best first: with power, then
        /// out of the way of the stock coolers still to come, then the shortest run of wall to the radiator, then a fixed
        /// order. Empty: why not says what is missing.
        /// </summary>
        internal static List<Spot> Places(Deck deck, Shape old, Spot at, Shape radiator, int radiatorRow, Shape cooler, IEnumerable<Spot> toCome, out Spot radiatorAt, out string whyNot)
        {
            List<Spot> places = new List<Spot>();
            radiatorAt = Outward(at);
            HashSet<CoolantModel.Cell> wanted = new HashSet<CoolantModel.Cell>();
            foreach (Spot next in toCome) wanted.UnionWith(Row(radiator, Outward(next), radiatorRow));
            int x, y;
            Point(at, old.UseX, old.UseY, out x, out y);
            object room = deck.Room(x, y);
            if (room == null) { whyNot = NoRoom; return places; }

            bool had = false;
            for (int i = 0; i < old.Power.Length; i += 2) { Point(at, old.Power[i], old.Power[i + 1], out x, out y); had |= deck.Live(x, y); }

            Changed after = new Changed(deck);
            after.Put(old, at, -1);
            if (!Fits(after, radiator, radiatorAt)) { whyNot = NoRadiator; return places; }
            after.Put(radiator, radiatorAt, 1);

            Dictionary<CoolantModel.Cell, int> run = CoolantModel.Spread(Row(radiator, radiatorAt, radiatorRow), c => after.Has(c.X, c.Y, "IsWall") && !after.Has(c.X, c.Y, "IsPortal"), CoolantModel.Reach);
            HashSet<Spot> seen = new HashSet<Spot>();
            bool unpowered = false;
            int[] rights = { 1, 0, 0, 1, -1, 0, 0, -1 };
            foreach (CoolantModel.Cell c in run.Keys)
                for (int r = 0; r < 8; r += 2)
                    for (int first = 0; first < cooler.W; first++)          // this wall tile as each tile of the cooler in turn
                    {
                        Spot s = new Spot { RightX = rights[r], RightY = rights[r + 1] };
                        double along = 0.5 * (cooler.W - 1) - first;
                        s.X = c.X + along * s.RightX;
                        s.Y = c.Y + along * s.RightY;
                        if (!seen.Add(s)) continue;
                        Point(s, cooler.UseX, cooler.UseY, out x, out y);
                        if (deck.Room(x, y) != room || !Walkable(after, x, y) || !Fits(after, cooler, s)) continue;
                        s.Length = int.MaxValue;
                        int d;
                        foreach (CoolantModel.Cell t in Row(cooler, s, 0))
                        {
                            if (run.TryGetValue(t, out d)) s.Length = Math.Min(s.Length, d);
                            s.InTheWay |= wanted.Contains(t);
                        }
                        s.Live = true;
                        for (int i = 0; i < cooler.Power.Length; i += 2) { Point(s, cooler.Power[i], cooler.Power[i + 1], out x, out y); s.Live &= deck.Live(x, y); }
                        if (had && !s.Live) { unpowered = true; continue; }
                        places.Add(s);
                    }
            places.Sort(Better);
            whyNot = places.Count > 0 ? null : unpowered ? NoPower : NoWall;
            return places;
        }

        /// <summary>Where the radiator goes: it is one tile less deep than the stock cooler, on the cold side, so its centre is half a tile further out.</summary>
        private static Spot Outward(Spot at)
        {
            at.X -= at.RightY * 0.5;
            at.Y += at.RightX * 0.5;
            return at;
        }

        private static int Better(Spot a, Spot b)
        {
            return a.Live != b.Live ? (a.Live ? -1 : 1) : a.InTheWay != b.InTheWay ? (a.InTheWay ? 1 : -1) : a.Length != b.Length ? a.Length.CompareTo(b.Length)
                : a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X != b.X ? a.X.CompareTo(b.X) : a.Turn.CompareTo(b.Turn);
        }

        /// <summary>A row of a part's tiles, counted from the top of its picture.</summary>
        private static CoolantModel.Cell[] Row(Shape shape, Spot at, int row)
        {
            CoolantModel.Cell[] cells = new CoolantModel.Cell[shape.W];
            for (int i = 0; i < shape.W; i++) { int x, y; Tile(shape, at, i, row, out x, out y); cells[i] = new CoolantModel.Cell(x, y); }
            return cells;
        }

        /// <summary>The tile a column and row of the unturned part come to; -1 and the size are the ring round it.</summary>
        private static void Tile(Shape shape, Spot at, int col, int row, out int x, out int y)
        {
            Turned(at, col - 0.5 * (shape.W - 1), 0.5 * (shape.H - 1) - row, out x, out y);
        }

        private static void Point(Spot at, int px, int py, out int x, out int y) { Turned(at, px / 16.0, py / 16.0, out x, out y); }

        private static void Turned(Spot at, double right, double up, out int x, out int y)
        {
            x = (int)Math.Floor(at.X + right * at.RightX - up * at.RightY + 0.5);
            y = (int)Math.Floor(at.Y + right * at.RightY + up * at.RightX + 0.5);
        }

        /// <summary>Item.CheckFit: every tile of the part and of the ring round it has what it needs and nothing it forbids.</summary>
        private static bool Fits(Changed deck, Shape shape, Spot at)
        {
            for (int row = -1; row <= shape.H; row++)
                for (int col = -1; col <= shape.W; col++)
                {
                    int i = (row + 1) * (shape.W + 2) + col + 1, x, y;
                    if (shape.Needs[i].Length + shape.Forbids[i].Length == 0) continue;
                    Tile(shape, at, col, row, out x, out y);
                    if (!deck.Exists(x, y)) { if (shape.Needs[i].Length > 0) return false; continue; }
                    foreach (string c in shape.Needs[i]) if (!deck.Has(x, y, c)) return false;
                    foreach (string c in shape.Forbids[i]) if (deck.Has(x, y, c)) return false;
                }
            return true;
        }

        /// <summary>Tile.IsWalkable for a crew member.</summary>
        private static bool Walkable(Changed deck, int x, int y)
        {
            return deck.Exists(x, y) && (!deck.Has(x, y, "IsWall") || deck.Has(x, y, "IsPortal")) && !(deck.Has(x, y, "IsObstruction") && deck.Has(x, y, "IsFixture"));
        }

        /// <summary>The ship with parts taken off it and put on it.</summary>
        private sealed class Changed
        {
            private readonly Deck deck;
            private readonly Dictionary<KeyValuePair<CoolantModel.Cell, string>, int> change = new Dictionary<KeyValuePair<CoolantModel.Cell, string>, int>();
            internal Changed(Deck deck) { this.deck = deck; }

            internal void Put(Shape shape, Spot at, int sign)
            {
                for (int row = 0; row < shape.H; row++)
                    for (int col = 0; col < shape.W; col++)
                    {
                        int x, y, n;
                        Tile(shape, at, col, row, out x, out y);
                        foreach (string c in shape.Adds[row * shape.W + col])
                        {
                            KeyValuePair<CoolantModel.Cell, string> key = new KeyValuePair<CoolantModel.Cell, string>(new CoolantModel.Cell(x, y), c);
                            change.TryGetValue(key, out n);
                            change[key] = n + sign;
                        }
                    }
            }

            internal bool Exists(int x, int y) { return deck.Exists(x, y); }

            internal bool Has(int x, int y, string cond)
            {
                int n;
                change.TryGetValue(new KeyValuePair<CoolantModel.Cell, string>(new CoolantModel.Cell(x, y), cond), out n);
                return deck.Amount(x, y, cond) + n > 0.0;
            }
        }

        // ---------------------------------------------------------------- all or nothing

        /// <summary>One thing done to the ship, and how it is put back. Undo must do no harm if Do stopped half way.</summary>
        internal struct Step
        {
            internal readonly Action Do, Undo;
            internal Step(Action act, Action undo) { Do = act; Undo = undo; }
        }

        /// <summary>
        /// Does every step, or puts back all it did, latest first, and throws what stopped it. Putting one step back does
        /// not wait on another: each is tried whatever became of the rest.
        /// </summary>
        internal static void Run(IList<Step> steps, Action<Exception> undoFailed)
        {
            int i = 0;
            try { for (; i < steps.Count; i++) steps[i].Do(); }
            catch (Exception)
            {
                for (; i >= 0; i--)
                    try { if (steps[i].Undo != null) steps[i].Undo(); }
                    catch (Exception e) { undoFailed(e); }
                throw;
            }
        }
    }
}
