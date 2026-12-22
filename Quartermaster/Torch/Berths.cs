using System;
using System.Collections.Generic;

// Pure model code (see Loadout.cs for why the folder is called Torch): no Unity, no game types. The game side is
// Hauls.Places in Torch/Game/Hauls.cs; the tests are in Tests/HaulTests.cs.
namespace Quartermaster.Model
{
    /// <summary>A stack already lying in a stockpile zone.</summary>
    public sealed class Pile
    {
        public string Id;
        /// <summary>How many more it takes as it lies there now.</summary>
        public int Room;
        /// <summary>The tile it lies on.</summary>
        public int Tile = -1;
        public object Source;
    }

    /// <summary>A container standing in a stockpile zone.</summary>
    public sealed class Box
    {
        public string Id;
        /// <summary>The container with everything in it, as the model has it.</summary>
        public Thing Thing;
        public object Source;
    }

    /// <summary>A stockpile zone as the planner sees it. The game side answers the questions from the live ship.</summary>
    public sealed class Ground
    {
        public string Name;
        public object Source;
        /// <summary>Zones on one ship share their tiles.</summary>
        public object Ship;
        /// <summary>The ship's registration, by which the ledger knows it.</summary>
        public string Reg;
        public int[] Tiles = new int[0];
        public Func<Thing, bool> Takes;
        /// <summary>The stacks there this would join, whatever room they have.</summary>
        public Func<Thing, IEnumerable<Pile>> Piles;
        /// <summary>The tiles this would cover if put down at this one, or null if it does not fit there.</summary>
        public Func<Thing, int, List<int>> Cells;
        /// <summary>The containers standing there that may be used for this, the likeliest first. Null: containers are not used.</summary>
        public Func<Thing, IEnumerable<Box>> Boxes;
    }

    /// <summary>A spot given to a carried stack: onto a pile, a free tile, which more of the same kind can share up to a full stack, or a container.</summary>
    public sealed class Berth
    {
        public Ground Ground;
        public Pile Pile;
        public Box Box;
        public int Tile = -1;
        /// <summary>The tiles it covers. Null in a container.</summary>
        public List<int> Cells;
        public Thing First;
        public int Count;
        /// <summary>Tried and cannot be walked to: not offered again.</summary>
        public bool Shut;
    }

    /// <summary>
    /// The spots of one trip. Everything given out is counted: a pile is never promised more than it has room for, and a free
    /// tile takes one kind, up to a full stack; then the next tile; then a container standing in the zone. With a ledger, what
    /// other trips have on its way is counted as well.
    /// </summary>
    public sealed class Berths
    {
        private readonly List<Ground> grounds;
        private readonly List<Berth> given = new List<Berth>();
        private readonly Dictionary<Pile, int> promised = new Dictionary<Pile, int>();
        private readonly Dictionary<object, HashSet<int>> used = new Dictionary<object, HashSet<int>>();
        private readonly HashSet<Ground> closed = new HashSet<Ground>();
        private readonly RoomLedger ledger;

        /// <summary>Spots that turned out to be no good, by the ledger's keys: not offered.</summary>
        public ICollection<string> Shut;
        /// <summary>The things the spots are for: what the ledger has for them already is not counted against them.</summary>
        public ICollection<string> Items;

        /// <param name="book">What is on its way already. Null: nobody else is considered.</param>
        public Berths(IEnumerable<Ground> inOrder, RoomLedger book = null)
        {
            grounds = new List<Ground>(inOrder);
            ledger = book;
        }

        private int Others(Ground g, int tile, List<int> cells, Thing x) { return ledger == null ? 0 : ledger.Shared(g.Reg, tile, cells, x, Items); }
        private bool No(string key) { return Shut != null && Shut.Contains(key); }

        /// <summary>Takes back everything given out.</summary>
        public void Clear()
        {
            given.Clear();
            promised.Clear();
            used.Clear();
            closed.Clear();
        }

        public void Close(Ground g) { closed.Add(g); }
        public void Open() { closed.Clear(); }

        /// <summary>Somewhere for this many of this kind together, or null and the reason ("no-zone": no zone takes it; "dest-full").</summary>
        public Berth Find(Thing x, int count, out string why)
        {
            why = "no-zone";
            foreach (Ground g in grounds)
            {
                if (!g.Takes(x)) continue;
                why = "dest-full";
                Berth b = closed.Contains(g) ? null : OnDeck(g, x, count);
                if (b == null && g.Boxes != null) b = InBox(g, x, count);
                if (b == null) continue;
                why = null;
                return b;
            }
            return null;
        }

        private Berth OnDeck(Ground g, Thing x, int count)
        {
            foreach (Pile p in g.Piles(x))
            {
                int had;
                promised.TryGetValue(p, out had);
                if (p.Room - had < count || given.Exists(b => b.Pile == p && b.Shut) || No(RoomLedger.At(g.Reg, p.Tile))) continue;
                if (p.Room - had - Math.Max(0, Others(g, p.Tile, null, x)) < count) continue;
                promised[p] = had + count;
                return Give(new Berth { Ground = g, Pile = p, Tile = p.Tile, Cells = new List<int> { p.Tile }, First = x, Count = count });
            }
            foreach (Berth b in given)
            {
                if (b.Pile != null || b.Box != null || b.Shut || b.Ground != g || b.First.Def != x.Def || x.Limit - b.Count < count) continue;
                if (x.Limit - b.Count - Math.Max(0, Others(g, b.Tile, b.Cells, x)) < count) continue;
                if (Loadout.Unstackable != null && Loadout.Unstackable(b.First, x)) continue;
                b.Count += count;
                return b;
            }
            HashSet<int> taken;
            object ship = g.Ship ?? this;
            if (!used.TryGetValue(ship, out taken)) used[ship] = taken = new HashSet<int>();
            foreach (int t in g.Tiles)
            {
                if (taken.Contains(t)) continue;
                List<int> cells = g.Cells(x, t);
                if (cells == null || cells.Exists(taken.Contains) || No(RoomLedger.At(g.Reg, t))) continue;
                int others = Others(g, t, cells, x);
                if (others < 0 || (others > 0 && x.Limit - others < count)) continue;
                foreach (int c in cells) taken.Add(c);
                taken.Add(t);
                return Give(new Berth { Ground = g, Tile = t, Cells = cells, First = x, Count = count });
            }
            return null;
        }

        private Berth InBox(Ground g, Thing x, int count)
        {
            Thing all = null;
            foreach (Box box in g.Boxes(x))
            {
                if (No(RoomLedger.In(box.Id))) continue;
                List<Thing> before = ledger != null ? ledger.Inside(box.Id, Items) : new List<Thing>();
                foreach (Berth b in given) if (b.Box != null && b.Box.Id == box.Id) before.Add(b.First);
                if (all == null) { all = Loadout.Fresh(x); all.Count = count; }
                if (!Loadout.Stows(box.Thing, before, all)) continue;
                return Give(new Berth { Ground = g, Box = box, First = all, Count = count });
            }
            return null;
        }

        private Berth Give(Berth b)
        {
            given.Add(b);
            return b;
        }
    }
}
