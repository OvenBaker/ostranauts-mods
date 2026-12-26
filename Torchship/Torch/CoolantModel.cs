using System;
using System.Collections.Generic;
using System.Globalization;

namespace Torchship
{
    /// <summary>A wall cooler: its size, its cold plate and its standing draw.</summary>
    internal sealed class CoolerSize
    {
        internal readonly PartFigures Figures;
        internal readonly int W;
        internal readonly double Plate, Watts;      // W out of the room at one atmosphere; W drawn while it runs
        internal CoolerSize(PartFigures figures, int w, double plate, double watts) { Figures = figures; W = w; Plate = plate; Watts = watts; }
    }

    /// <summary>A hull radiator: how many triangles, over how many tiles, and the hottest it runs.</summary>
    internal sealed class RadiatorSize
    {
        internal readonly PartFigures Figures;
        internal readonly int Triangles, W;
        internal readonly double Limit;             // K
        internal RadiatorSize(PartFigures figures, int triangles, int w, double limit) { Figures = figures; Triangles = triangles; W = w; Limit = limit; }

        /// <summary>Its area as the stock cooler's StatHeatArea counts it: 2 for the stock five triangles.</summary>
        internal double Area { get { return CoolantModel.StockArea * Triangles / 5.0; } }
        /// <summary>Tiles wide when packed: half its fitted width, as the stock cooler's 4x3 packs to 2x3 (Gareth, 26 December: "Packed radiators are too big. They should be narrower than unpacked.").</summary>
        internal int PackedW { get { return W / 2; } }
        internal string Label { get { return Triangles + " wide, " + Limit.ToString("0", CultureInfo.InvariantCulture) + " K"; } }
    }

    /// <summary>
    /// The pure rules of stage B's coolers and radiators: their figures, and the coolant link. The link is never drawn or
    /// laid: it runs through wall tiles, side to side, from a cooler to a radiator in reach. Doors break it.
    /// </summary>
    internal static class CoolantModel
    {
        internal const int Reach = 8;               // wall tiles from cooler to radiator (Gareth, 21 December)
        internal const int PumpedReach = 16;        // with one radiator pump on the way
        internal const double StockArea = 2.0;      // the stock cooler's StatHeatArea
        internal const double BoilHeat = 1.37e6;    // J to boil a kilogram of ammonia (NIST, as the heat page has it)
        internal const double AmmoniaMolar = 0.017031;      // kg/mol
        internal const double AmmoniaShare = 0.95;  // the evaporator takes nothing from a canister with less ammonia than this
        /// <summary>
        /// Whether the refuel kiosk's ammonia row fills a canister, and in which turn: 0 for one an evaporator feeds from
        /// that holds ammonia or nothing, 1 for any other that holds ammonia, -1 for none of these. Total and ammonia in mol.
        /// </summary>
        internal static int AmmoniaTurn(double total, double ammonia, bool feeds)
        {
            if (!(total > 1.0)) return feeds ? 0 : -1;         // empty, as the evaporator reads it
            return ammonia / total >= AmmoniaShare ? (feeds ? 0 : 1) : -1;
        }

        internal const double AmmoniaFill = 13373.0;        // mol in a stock 0.787 m3 canister at 41.4 MPa and 293 K: 228 kg

        // Every figure below but the plates, the limits and the widths is a placeholder for the author. They are cut from the stock
        // cooler ($7,360, 130 kg, 700 of work, cooler and radiator in one) so that the standard cooler and the five-wide
        // 450 K radiator together come to it. Repair work is three times install and dismantling 250/700 of it, as stock.
        internal static readonly CoolerSize[] Coolers =
        {
            new CoolerSize(new PartFigures("CoolerSmall", "Small Wall Cooler", 30, 1900, 180, 540, 3, "placeholder, about half the standard cooler"), 1, 1000.0, 91.2),
            new CoolerSize(new PartFigures("CoolerStd", "Standard Wall Cooler", 60, 3860, 350, 1050, 3, "placeholder: the stock cooler less its radiator"), 2, 3000.0, 273.6),
            new CoolerSize(new PartFigures("CoolerLarge", "Large Wall Cooler", 110, 7000, 525, 1575, 3, "placeholder, a little under twice the standard cooler"), 3, 6000.0, 547.2),
        };
        internal static readonly RadiatorSize[] Radiators =
        {
            new RadiatorSize(new PartFigures("Radiator3w450", "Hull Radiator, 3 Wide, 450 K", 42, 2100, 210, 630, 3, "placeholder: 14 kg and $700 a triangle"), 3, 3, 450.0),
            new RadiatorSize(new PartFigures("Radiator5w450", "Hull Radiator, 5 Wide, 450 K", 70, 3500, 350, 1050, 3, "placeholder: 14 kg and $700 a triangle"), 5, 4, 450.0),
            new RadiatorSize(new PartFigures("Radiator7w450", "Hull Radiator, 7 Wide, 450 K", 98, 4900, 490, 1470, 3, "placeholder: 14 kg and $700 a triangle"), 7, 6, 450.0),
            new RadiatorSize(new PartFigures("Radiator3w550", "Hull Radiator, 3 Wide, 550 K", 48, 3360, 210, 630, 3, "placeholder: 16 kg and $1,120 a triangle"), 3, 3, 550.0),
            new RadiatorSize(new PartFigures("Radiator5w550", "Hull Radiator, 5 Wide, 550 K", 80, 5600, 350, 1050, 3, "placeholder: 16 kg and $1,120 a triangle"), 5, 4, 550.0),
            new RadiatorSize(new PartFigures("Radiator7w550", "Hull Radiator, 7 Wide, 550 K", 113, 7840, 490, 1470, 3, "placeholder: 16 kg and $1,120 a triangle"), 7, 6, 550.0),
        };
        internal static readonly PartFigures Pump = new PartFigures("RadPump", "Radiator Pump", 11, 1000, 250, 750, 4, "placeholder; mass and toughness from the stock air pump, half its price and work");
        internal static readonly PartFigures Evaporator = new PartFigures("Evaporator", "Ammonia Evaporator", 25, 1800, 500, 1500, 4, "placeholder; work and toughness from the stock air pump");
        internal const double PumpWatts = 120.0, EvaporatorWatts = 20.0;
        /// <summary>The ammonia canister's price: the stock empty canister's $410 and the gas at the game's own $3.40 a kilogram.</summary>
        internal const double CanisterPrice = 1185.0, CanisterMass = 230.0;

        /// <summary>A damaged part's price: the stock cooler's damaged share ($1,340 of $7,360).</summary>
        internal static double Damaged(double price) { return Math.Round(price * 1340.0 / 7360.0); }

        internal static double BoilMols(double joules) { return joules / (BoilHeat * AmmoniaMolar); }
        internal static double BoilJoules(double mols) { return mols * AmmoniaMolar * BoilHeat; }

        // ---------------------------------------------------------------- the link

        /// <summary>A tile of the ship's grid.</summary>
        internal struct Cell : IEquatable<Cell>
        {
            internal readonly int X, Y;
            internal Cell(int x, int y) { X = x; Y = y; }
            public bool Equals(Cell o) { return X == o.X && Y == o.Y; }
            public override bool Equals(object o) { return o is Cell && Equals((Cell)o); }
            public override int GetHashCode() { return unchecked(X * 7919 + Y); }
        }

        /// <summary>One part on the ship: its id, and the wall tiles it is set in.</summary>
        internal sealed class Part
        {
            internal string Id;
            internal Cell[] Tiles;
            internal bool Working = true;                   // a pump: it has power
            internal string Radiator, Evaporator;           // a cooler: what it was linked to last
            internal string Chosen;                         // a cooler: the radiator picked for it by hand, or null for automatic
        }

        /// <summary>A link from a cooler to a radiator or an evaporator, by way of a pump or not.</summary>
        internal sealed class Link
        {
            internal Part Cooler, To, Pump;
            internal int Length;                            // 0: back to back, in the same tiles
            /// <summary>Made on a radiator another cooler has, because no free one was in reach. Not a pair to keep: the cooler takes a free one when there is one.</summary>
            internal bool Spare;
            /// <summary>Coolant gets through: no pump is needed, or the one there is runs.</summary>
            internal bool Flows { get { return Pump == null || Pump.Working; } }
            internal int Limit { get { return Pump == null ? Reach : PumpedReach; } }
        }

        /// <summary>
        /// Every link on a ship, radiators first. A cooler has one radiator; a radiator may have several coolers. In turn:
        /// the radiators picked by hand, used already or not; then each other cooler's own from before, while it can be;
        /// then the nearest free ones, the shortest links first and ties going by id; and a cooler that has found none
        /// shares the nearest. An evaporator serves one cooler. A pump works for one cooler. A pump without power keeps the
        /// link it had, so a flicker does not shuffle the ship's radiators, but no coolant gets through.
        /// </summary>
        internal static List<Link> Solve(IList<Part> coolers, IList<Part> radiators, IList<Part> evaporators, IList<Part> pumps, Func<Cell, bool> wall)
        {
            List<Dictionary<Cell, int>> fromCooler = new List<Dictionary<Cell, int>>(), fromPump = new List<Dictionary<Cell, int>>();
            foreach (Part c in coolers) fromCooler.Add(Spread(c.Tiles, wall, PumpedReach));
            foreach (Part p in pumps) fromPump.Add(Spread(p.Tiles, wall, PumpedReach));
            Dictionary<Part, Part> pumpOf = new Dictionary<Part, Part>(), workingFor = new Dictionary<Part, Part>();
            List<Link> made = new List<Link>();
            foreach (IList<Part> kind in new[] { radiators, evaporators })
            {
                List<Link> could = new List<Link>();
                for (int c = 0; c < coolers.Count; c++) Could(could, coolers[c], fromCooler[c], kind, pumps, fromPump);
                bool rad = kind == radiators;
                could.Sort((x, y) =>
                {
                    int by = Before(y, rad).CompareTo(Before(x, rad));
                    if (by == 0) by = y.Flows.CompareTo(x.Flows);
                    if (by == 0) by = x.Length.CompareTo(y.Length);
                    if (by == 0) by = string.CompareOrdinal(x.Cooler.Id, y.Cooler.Id);
                    if (by == 0) by = string.CompareOrdinal(x.To.Id, y.To.Id);
                    if (by == 0 && x.Pump != null && y.Pump != null) by = string.CompareOrdinal(x.Pump.Id, y.Pump.Id);
                    return by;
                });
                HashSet<Part> served = new HashSet<Part>(), used = new HashSet<Part>(), kept = new HashSet<Part>();
                for (int turn = rad ? Chosen : Own; turn <= (rad ? Sharing : Own); turn++)
                    foreach (Link l in could)
                    {
                        if (served.Contains(l.Cooler)) continue;
                        bool before = Before(l, rad);
                        if (turn == Chosen && l.To.Id != l.Cooler.Chosen) continue;
                        // Its own from before, though someone has picked that one by hand for another cooler; else a free one, and not
                        // one behind a stopped pump while there may be another to share.
                        if (turn == Own && (before ? kept.Contains(l.To) : used.Contains(l.To) || rad && !l.Flows)) continue;
                        if (l.Pump != null)
                        {
                            Part other;
                            if (workingFor.TryGetValue(l.Pump, out other) && other != l.Cooler) continue;
                            if (pumpOf.TryGetValue(l.Cooler, out other) && other != l.Pump) continue;
                            workingFor[l.Pump] = l.Cooler;
                            pumpOf[l.Cooler] = l.Pump;
                        }
                        l.Spare = turn == Sharing && used.Contains(l.To);
                        served.Add(l.Cooler);
                        used.Add(l.To);
                        if (turn == Own) kept.Add(l.To);
                        made.Add(l);
                    }
            }
            return made;
        }

        /// <summary>Every link a cooler could have: straight, or by way of each pump that would do.</summary>
        private static void Could(List<Link> could, Part cooler, Dictionary<Cell, int> from, IList<Part> kind, IList<Part> pumps, List<Dictionary<Cell, int>> fromPump)
        {
            foreach (Part to in kind)
            {
                int d = Distance(from, to);
                if (d <= Reach) { could.Add(new Link { Cooler = cooler, To = to, Length = d }); continue; }
                for (int p = 0; p < pumps.Count; p++)
                {
                    int a = Distance(from, pumps[p]), b = Distance(fromPump[p], to);
                    if (a <= PumpedReach && b <= PumpedReach && a + b <= PumpedReach) could.Add(new Link { Cooler = cooler, To = to, Pump = pumps[p], Length = a + b });
                }
            }
        }

        /// <summary>The radiators one cooler can be given by hand, nearest first, used or not. pumps: those not working for another cooler.</summary>
        internal static List<Link> InReach(Part cooler, IList<Part> radiators, IList<Part> pumps, Func<Cell, bool> wall)
        {
            List<Dictionary<Cell, int>> fromPump = new List<Dictionary<Cell, int>>();
            foreach (Part p in pumps) fromPump.Add(Spread(p.Tiles, wall, PumpedReach));
            List<Link> could = new List<Link>(), one = new List<Link>();
            Could(could, cooler, Spread(cooler.Tiles, wall, PumpedReach), radiators, pumps, fromPump);
            could.Sort((x, y) => x.Length != y.Length ? x.Length.CompareTo(y.Length) : string.CompareOrdinal(x.To.Id, y.To.Id));
            foreach (Link l in could) if (!one.Exists(o => o.To == l.To)) one.Add(l);
            return one;
        }

        /// <summary>Where something stands from here, in tiles: "6 east, 2 north". North is up on the deck plan.</summary>
        internal static string Where(double dx, double dy)
        {
            int x = (int)Math.Round(dx, MidpointRounding.AwayFromZero), y = (int)Math.Round(dy, MidpointRounding.AwayFromZero);
            string across = x == 0 ? null : Math.Abs(x) + (x > 0 ? " east" : " west"), up = y == 0 ? null : Math.Abs(y) + (y > 0 ? " north" : " south");
            return across == null ? up ?? "here" : up == null ? across : across + ", " + up;
        }

        private const int Chosen = 0, Own = 1, Sharing = 2;     // the turns links are made in

        private static bool Before(Link l, bool radiator) { return l.To.Id == (radiator ? l.Cooler.Radiator : l.Cooler.Evaporator); }

        private static int Distance(Dictionary<Cell, int> from, Part to)
        {
            int best = int.MaxValue, d;
            foreach (Cell t in to.Tiles) if (from.TryGetValue(t, out d) && d < best) best = d;
            return best;
        }

        /// <summary>
        /// What a fitting marks a tile with: a fixture, something that blocks it, something hung on a wall, a wall. A lamp, a
        /// conduit, a label, a floor and what lies under one mark none of these.
        /// </summary>
        internal static readonly string[] Fixings = { "IsFixture", "IsObstruction", "IsWallDeco", "IsWall" };

        internal static bool Fixes(IEnumerable<string> marks)
        {
            if (marks != null) foreach (string m in marks) if (Array.IndexOf(Fixings, m) >= 0) return true;
            return false;
        }

        /// <summary>Whether a wall tile is clear for a cooler or a radiator's root: every fixture on it is the other of the two.</summary>
        internal static bool Clear(double fixtures, double theOther) { return fixtures - theOther <= 0.0; }

        /// <summary>How many wall tiles on from these each wall tile in reach is. A step is to one of the four tiles beside it, never across a corner.</summary>
        internal static Dictionary<Cell, int> Spread(Cell[] from, Func<Cell, bool> wall, int reach)
        {
            Dictionary<Cell, int> found = new Dictionary<Cell, int>();
            Queue<Cell> next = new Queue<Cell>();
            foreach (Cell c in from) if (!found.ContainsKey(c)) { found[c] = 0; next.Enqueue(c); }
            while (next.Count > 0)
            {
                Cell at = next.Dequeue();
                int d = found[at] + 1;
                if (d > reach) continue;
                foreach (Cell c in new[] { new Cell(at.X + 1, at.Y), new Cell(at.X - 1, at.Y), new Cell(at.X, at.Y + 1), new Cell(at.X, at.Y - 1) })
                {
                    if (found.ContainsKey(c) || !wall(c)) continue;
                    found[c] = d;
                    next.Enqueue(c);
                }
            }
            return found;
        }

        /// <summary>
        /// Where a part's tiles are in the world, row by row from the top of its picture: its middle, which ways its right
        /// and top point (one of the four deck directions), and its size.
        /// </summary>
        internal static void Tiles(double x, double y, int rightX, int rightY, int w, int h, int row, double[] outX, double[] outY)
        {
            int upX = -rightY, upY = rightX;
            double up = (h - 1) / 2.0 - row;
            for (int i = 0; i < w; i++)
            {
                double along = i - (w - 1) / 2.0;
                outX[i] = x + rightX * along + upX * up;
                outY[i] = y + rightY * along + upY * up;
            }
        }
    }
}
