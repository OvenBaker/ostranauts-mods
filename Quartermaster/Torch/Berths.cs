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
        public object Source;
    }

    /// <summary>A stockpile zone as the planner sees it. The game side answers the questions from the live ship.</summary>
    public sealed class Ground
    {
        public string Name;
        public object Source;
        /// <summary>Zones on one ship share their tiles.</summary>
        public object Ship;
        public int[] Tiles = new int[0];
        public Func<Thing, bool> Takes;
        /// <summary>The stacks there this would join, whatever room they have.</summary>
        public Func<Thing, IEnumerable<Pile>> Piles;
        /// <summary>The tiles this would cover if put down at this one, or null if it does not fit there.</summary>
        public Func<Thing, int, List<int>> Cells;
    }

    /// <summary>A spot given to a carried stack: onto a pile, or a free tile, which more of the same kind can share up to a full stack.</summary>
    public sealed class Berth
    {
        public Ground Ground;
        public Pile Pile;
        public int Tile = -1;
        public Thing First;
        public int Count;
        /// <summary>Tried and cannot be walked to: not offered again.</summary>
        public bool Shut;
    }

    /// <summary>
    /// The spots of one trip. Everything given out is counted: a pile is never promised more than it has room for, and a free
    /// tile takes one kind, up to a full stack; then the next tile.
    /// </summary>
    public sealed class Berths
    {
        private readonly List<Ground> grounds;
        private readonly List<Berth> given = new List<Berth>();
        private readonly Dictionary<Pile, int> promised = new Dictionary<Pile, int>();
        private readonly Dictionary<object, HashSet<int>> used = new Dictionary<object, HashSet<int>>();
        private readonly HashSet<Ground> closed = new HashSet<Ground>();

        public Berths(IEnumerable<Ground> inOrder) { grounds = new List<Ground>(inOrder); }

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
                if (closed.Contains(g)) continue;
                foreach (Pile p in g.Piles(x))
                {
                    int had;
                    promised.TryGetValue(p, out had);
                    if (p.Room - had < count || given.Exists(b => b.Pile == p && b.Shut)) continue;
                    promised[p] = had + count;
                    why = null;
                    return Give(new Berth { Ground = g, Pile = p, First = x, Count = count });
                }
                foreach (Berth b in given)
                {
                    if (b.Pile != null || b.Shut || b.Ground != g || b.First.Def != x.Def || x.Limit - b.Count < count) continue;
                    if (Loadout.Unstackable != null && Loadout.Unstackable(b.First, x)) continue;
                    b.Count += count;
                    why = null;
                    return b;
                }
                HashSet<int> taken;
                object ship = g.Ship ?? this;
                if (!used.TryGetValue(ship, out taken)) used[ship] = taken = new HashSet<int>();
                foreach (int t in g.Tiles)
                {
                    if (taken.Contains(t)) continue;
                    List<int> cells = g.Cells(x, t);
                    if (cells == null || cells.Exists(taken.Contains)) continue;
                    foreach (int c in cells) taken.Add(c);
                    taken.Add(t);
                    why = null;
                    return Give(new Berth { Ground = g, Tile = t, First = x, Count = count });
                }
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
