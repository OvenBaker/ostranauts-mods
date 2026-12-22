using System;
using System.Collections.Generic;
using System.Text;

// The folder is called Torch because build.sh compiles a mod's Torch/ folder into its DLL (the name comes from
// Torchship, the first mod to use it). This file is pure model code: no Unity, no game types. The game side builds
// it from live objects (Torch/Game/Hauls.cs); the tests build it from the game's data files (Tests/HaulTests.cs).
namespace Quartermaster.Model
{
    /// <summary>A slot effect: the slot a thing goes into and the other slots it takes with it (an EVA suit takes the back).</summary>
    public sealed class Effect
    {
        public string Primary;
        public string[] Secondary;
    }

    /// <summary>
    /// One thing as the game's fill order sees it: a stack (head and members, counted), its slot keys, its own slots
    /// and its own container. A person is a thing too, with slots for hands, drag, back and the body parts that hold the hands.
    /// </summary>
    public sealed class Thing
    {
        public string Id, Def, Name;
        public int Count = 1, Limit = 1;
        /// <summary>The game's bFreezeConds (not on a trade ship): a stack that takes any count.</summary>
        public bool Freeze;
        /// <summary>The game's bSlotLocked: nothing is stacked onto it in its slot.</summary>
        public bool SlotLocked;
        /// <summary>A person carried in a slot: the game never offers things to them.</summary>
        public bool Person;
        /// <summary>Cells it takes in an inventory grid (the game's GetWidthHeightForCO).</summary>
        public int W = 1, H = 1;
        /// <summary>What the game's own room count charges for it (its world footprint, not its grid size).</summary>
        public int Space = 1;
        /// <summary>Kilograms, the whole stack.</summary>
        public double Mass;
        /// <summary>A bag to carry things in, not a tool, a gun or a suit's compartment: 3 a backpack, 2 a crate, 1 a toolbox, 0 neither.</summary>
        public int Bag;
        /// <summary>Its slot keys in the game's order: each data key, then that key's secondaries.</summary>
        public readonly List<string> Keys = new List<string>();
        public readonly Dictionary<string, Effect> Effects = new Dictionary<string, Effect>();
        /// <summary>Its own slots in the game's overflow order (GetSlots(bDeep: false)). Null: no slots at all.</summary>
        public List<Bay> Bays;
        public Pack Pack;
        /// <summary>What holds it, for the game's rule that a container never takes its own holder.</summary>
        public Thing Parent;
        /// <summary>The slot it sits in as its primary, if slotted.</summary>
        public Bay In;
        /// <summary>The live object or data it was made from.</summary>
        public object Source;
        /// <summary>Units in this stack picked up on the trip being planned, by load number. The rest are the carrier's own.</summary>
        public Dictionary<int, int> Loads;

        public int Own
        {
            get
            {
                int n = Count;
                if (Loads != null) foreach (int c in Loads.Values) n -= c;
                return n;
            }
        }

        /// <summary>Marks every unit of this (fresh) thing as belonging to one load of a trip.</summary>
        public Thing Tag(int load)
        {
            Loads = new Dictionary<int, int> { { load, Count } };
            return this;
        }

        public void SetKeys(IEnumerable<KeyValuePair<string, Effect>> inOrder)
        {
            Keys.Clear();
            Effects.Clear();
            foreach (KeyValuePair<string, Effect> kv in inOrder)
            {
                if (!Effects.ContainsKey(kv.Key)) Keys.Add(kv.Key);
                Effects[kv.Key] = kv.Value;
            }
        }

        public string Label { get { return Count > 1 ? Name + " x" + Count : Name; } }
    }

    /// <summary>A slot: a hand, the drag slot, the back, or a body part's slot that holds the next part.</summary>
    public sealed class Bay
    {
        public string Name;
        public bool Hold, Stacks;
        public int Depth;
        public Thing[] Items;
        /// <summary>Whose slot this is.</summary>
        public Thing Owner;
    }

    /// <summary>A container's grid and what is in it.</summary>
    public sealed class Pack
    {
        public int W, H;
        public bool[,] Used;
        /// <summary>Stack heads inside, in the game's order.</summary>
        public readonly List<Thing> Contents = new List<Thing>();
        public bool Locked, Infinite, Stacking = true;
        /// <summary>The container's own filter run on a thing. Null takes anything.</summary>
        public Func<Thing, bool> Allows;
        public Thing Owner;
        /// <summary>Where each content sits, for the trace.</summary>
        public readonly Dictionary<Thing, int[]> At = new Dictionary<Thing, int[]>();

        public int Free
        {
            get
            {
                int n = 0;
                for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) if (!Used[x, y]) n++;
                return n;
            }
        }
    }

    /// <summary>One place a pick-up put some of the stack.</summary>
    public sealed class Place
    {
        /// <summary>"slot:heldR" for a slot (a new entry or a stack already there), "in:&lt;id&gt;" for a container.</summary>
        public string Key;
        public string Name;
        public int Count;
        /// <summary>Joined a stack already there rather than taking a new spot.</summary>
        public bool Joined;
    }

    /// <summary>What one pick-up would do.</summary>
    public sealed class Fill
    {
        public readonly List<Place> Places = new List<Place>();
        /// <summary>The game would drop what is dragged to take this instead.</summary>
        public bool Swap;
        public Thing Swapped;
        /// <summary>Units the game would put back on the floor for want of room.</summary>
        public int Left;
        /// <summary>The overflow reached a container that takes this kind (so a refusal is "pack full", not "hands full").</summary>
        public bool TriedPack;
        /// <summary>Joined a stack the carrier had before the trip (their own ammo, say).</summary>
        public bool Own;
        /// <summary>Joined a stack holding other loads of the same trip.</summary>
        public readonly List<int> Joins = new List<int>();
        /// <summary>The bag it is put straight into (Loadout.Take), or null if the game's own order decides.</summary>
        public Thing Bag;
        /// <summary>Why each bag they have was no use for it, in words. Null if they have none, or it was not looked at.</summary>
        public string Bags;
        /// <summary>A bag takes this kind but has no room for it.</summary>
        public bool BagFull;

        public bool Ok { get { return !Swap && Left == 0; } }

        /// <summary>The reason code for a pick-up that cannot be planned, or null.</summary>
        public string Why
        {
            get
            {
                if (Swap) return BagFull ? "bag-full" : "would-swap";
                if (Left > 0) return TriedPack ? "no-room-pack" : "no-room-hands";
                if (Own) return "own-stack";
                return null;
            }
        }

        /// <summary>What stood in the way, in words: each bag, then the game's own rule. Null if nothing did.</summary>
        public string Limit
        {
            get
            {
                if (Why == null) return null;
                string own = Swap ? (Swapped != null ? Swapped.Label : "something") + " is being dragged and would be dropped for it"
                    : Left > 0 ? (TriedPack ? "no free hand and no room" : "no free hand") : "it would join the same kind they already had";
                return Bags == null ? own : Bags + "; " + own;
            }
        }

        /// <summary>Counts by place key, for comparing a prediction with what happened.</summary>
        public Dictionary<string, int> ByKey()
        {
            Dictionary<string, int> d = new Dictionary<string, int>();
            foreach (Place p in Places)
            {
                int n;
                d.TryGetValue(p.Key, out n);
                d[p.Key] = n + p.Count;
            }
            return d;
        }

        public string Want
        {
            get
            {
                if (Places.Count == 0) return Swap ? "swap" : "nowhere";
                StringBuilder sb = new StringBuilder();
                foreach (Place p in Places)
                {
                    if (sb.Length > 0) sb.Append(" + ");
                    sb.Append(p.Joined ? "joins " : "").Append(p.Name);
                    if (Places.Count > 1) sb.Append(" x").Append(p.Count);
                }
                if (Swap) sb.Append(" (drops ").Append(Swapped != null ? Swapped.Label : "what is dragged").Append(')');
                if (Left > 0) sb.Append(" (").Append(Left).Append(" left over)");
                return sb.ToString();
            }
        }
    }

    /// <summary>A stack on the carrier that was picked up on the trip: what one drop puts down.</summary>
    public sealed class Carried
    {
        public Thing Stack;
        public int Count;
        /// <summary>The loads in it, by load number, with how many of each.</summary>
        public Dictionary<int, int> Loads;
        /// <summary>The things picked up that are in it (Planning.Choose fills this in).</summary>
        public List<Thing> From;
    }

    /// <summary>
    /// What a crew member carries and where each new thing would go, following the game's own fill order
    /// (CondOwner.AddCO with the pick-up's arguments: no equipping, overflow on, locks ignored at the top).
    /// Each step below is the game routine named beside it; the comments say where the model is narrower.
    /// </summary>
    public sealed class Loadout
    {
        public readonly Thing Crew;
        private Fill fill;
        private int load = -1;
        private const int Deepest = 24;

        public Loadout(Thing crew) { Crew = crew; }

        /// <summary>Pick-ups go into a bag first where one has room (Hauling/UseBags); off, the game's own order alone.</summary>
        public bool UseBags;

        /// <summary>
        /// A veto on stacking two things of the same kind, from the live game: another mod can refuse a stack the game
        /// would otherwise make (Larder keeps food of different freshness apart). Null: same kind always stacks.
        /// </summary>
        public static Func<Thing, Thing, bool> Unstackable;

        public static readonly Dictionary<string, string> Spoken = new Dictionary<string, string>
        {
            { "heldR", "right hand" }, { "heldL", "left hand" }, { "drag", "drag" }, { "back", "back" },
            { "wristL", "left wrist" }, { "trash", "trash" }
        };

        public static string Where(Bay bay)
        {
            string s;
            return Spoken.TryGetValue(bay.Name, out s) ? s : bay.Name;
        }

        public static bool Dragged(Thing t) { return t != null && t.Effects.ContainsKey("drag"); }

        // ---- copies ----

        public Loadout Clone()
        {
            return new Loadout(Copy(Crew, new Dictionary<Thing, Thing>(), null)) { UseBags = UseBags };
        }

        /// <summary>A copy of a thing and everything in it, for a simulation that must leave the original alone.</summary>
        public static Thing Fresh(Thing t) { return Copy(t, new Dictionary<Thing, Thing>(), null); }

        private static Thing Copy(Thing t, Dictionary<Thing, Thing> map, Thing parent)
        {
            if (t == null) return null;
            Thing c;
            if (map.TryGetValue(t, out c)) return c;
            c = new Thing
            {
                Id = t.Id, Def = t.Def, Name = t.Name, Count = t.Count, Limit = t.Limit, Freeze = t.Freeze, SlotLocked = t.SlotLocked,
                Person = t.Person, W = t.W, H = t.H, Space = t.Space, Mass = t.Mass, Bag = t.Bag, Source = t.Source, Parent = parent
            };
            c.Keys.AddRange(t.Keys);
            foreach (KeyValuePair<string, Effect> kv in t.Effects) c.Effects[kv.Key] = kv.Value;
            if (t.Loads != null) c.Loads = new Dictionary<int, int>(t.Loads);
            map[t] = c;
            if (t.Bays != null)
            {
                c.Bays = new List<Bay>(t.Bays.Count);
                foreach (Bay b in t.Bays)
                {
                    Bay nb = new Bay { Name = b.Name, Hold = b.Hold, Stacks = b.Stacks, Depth = b.Depth, Owner = c, Items = new Thing[b.Items.Length] };
                    for (int i = 0; i < b.Items.Length; i++)
                    {
                        nb.Items[i] = Copy(b.Items[i], map, c);
                        if (b.Items[i] != null && b.Items[i].In == b) nb.Items[i].In = nb;
                    }
                    c.Bays.Add(nb);
                }
            }
            if (t.Pack != null)
            {
                Pack p = t.Pack, np = new Pack { W = p.W, H = p.H, Locked = p.Locked, Infinite = p.Infinite, Stacking = p.Stacking, Allows = p.Allows, Owner = c };
                np.Used = (bool[,])p.Used.Clone();
                foreach (Thing x in p.Contents)
                {
                    Thing nx = Copy(x, map, c);
                    np.Contents.Add(nx);
                    int[] at;
                    if (p.At.TryGetValue(x, out at)) np.At[nx] = at;
                }
                c.Pack = np;
            }
            return c;
        }

        // ---- simulation ----

        /// <summary>
        /// Simulates picking the thing up (the game's Give: AddCO(item, bEquip false, bOverflow true, bIgnoreLocks true)).
        /// Changes this loadout as the game would change the crew member. The thing must be a fresh copy.
        /// </summary>
        public Fill Add(Thing x)
        {
            fill = new Fill();
            load = -1;
            if (x.Loads != null) foreach (int k in x.Loads.Keys) { load = k; break; }
            Thing r = AddCO(Crew, x, false, true, true, 0);
            if (r != null) fill.Left = r.Count;
            Fill f = fill;
            fill = null;
            return f;
        }

        /// <summary>
        /// Simulates a pick-up the way the mod hands it over: straight into a bag in a hand or on the back that takes all of it
        /// (Container.AddCO, as when a player puts it in by hand), and only if none does by the game's own order (Add). The
        /// game's order never reaches a bag for anything that can be dragged. Without UseBags it is Add alone.
        /// </summary>
        /// <param name="own">It may join a stack in the bag that is not the trip's (ore being mined does).</param>
        public Fill Take(Thing x, bool own = false)
        {
            if (!UseBags) return Add(x);
            StringBuilder no = null;
            bool full = false;
            foreach (Thing bag in Bags())
            {
                bool room;
                string why = NotIn(bag, x, own, out room);
                if (why == null)
                {
                    fill = new Fill { Bag = bag };
                    load = -1;
                    if (x.Loads != null) foreach (int k in x.Loads.Keys) { load = k; break; }
                    Thing r = PackAdd(bag.Pack, x, 0);
                    if (r != null) fill.Left = r.Count;
                    Fill done = fill;
                    fill = null;
                    return done;
                }
                if (!room) full = true;
                if (no == null) no = new StringBuilder(); else no.Append("; ");
                no.Append(why);
            }
            Fill f = Add(x);
            f.Bags = no != null ? no.ToString() : null;
            f.BagFull = full;
            return f;
        }

        /// <summary>The bags in their hands and on their back, backpacks first. Not what they drag: the game reaches that by itself.</summary>
        public List<Thing> Bags()
        {
            List<Thing> bags = new List<Thing>();
            foreach (string key in new[] { "back", "heldL", "heldR" })
            {
                Bay b = GetSlot(Crew, key, 0);
                if (b == null) continue;
                foreach (Thing t in b.Items)
                    if (t != null && t.In == b && t.Bag > 0 && t.Pack != null && !t.Pack.Locked && !bags.Contains(t)) bags.Add(t);
            }
            for (int i = 1; i < bags.Count; i++)        // in place, so that two of a sort keep their order
                for (int j = i; j > 0 && bags[j].Bag > bags[j - 1].Bag; j--) { Thing t = bags[j]; bags[j] = bags[j - 1]; bags[j - 1] = t; }
            return bags;
        }

        /// <summary>Why the whole stack would not go into the bag's own squares by Container.AddCO, or null if it would.</summary>
        private static string NotIn(Thing bag, Thing x, bool own, out bool room)
        {
            room = true;
            Pack p = bag.Pack;
            if (!Allowed(p, x)) return bag.Name + " does not take it";
            int left = x.Count;
            if (p.Stacking)
                foreach (Thing c in p.Contents)
                {
                    int n = CanStackOnItem(c, x);
                    if (n <= 0) continue;
                    if (!own && c.Own > 0) return "it would join " + c.Label + " of their own in " + bag.Name;
                    left -= n;
                    break;                              // the game stops at the first stack that takes any
                }
            int px, py;
            if (left <= 0 || FirstFree(p, x.W, x.H, out px, out py)) return null;
            room = false;
            return bag.Name + " has no room for it (" + p.Free + " of " + p.W * p.H + " squares free"
                + (x.W * x.H > 1 ? ", it takes " + x.W + " by " + x.H : "") + ")";
        }

        /// <summary>
        /// Whether the whole of this goes into the container's own squares, or onto a stack in them, once everything already
        /// on its way there is in. If that does not all fit, there is no room for more. Changes none of them.
        /// </summary>
        public static bool Stows(Thing box, IEnumerable<Thing> coming, Thing x)
        {
            if (box.Pack == null || box.Pack.Locked) return false;
            Loadout l = new Loadout(Fresh(box));
            foreach (Thing c in coming) if (!l.PutIn(Fresh(c))) return false;
            return l.PutIn(Fresh(x));
        }

        private bool PutIn(Thing x)
        {
            bool room;
            if (NotIn(Crew, x, true, out room) != null) return false;
            fill = new Fill();
            load = -1;
            Thing left = PackAdd(Crew.Pack, x, 0);
            fill = null;
            return left == null;
        }

        /// <summary>Each thing picked up in turn from a copy of this loadout; the fills in the same order.</summary>
        public List<Fill> Run(IList<Thing> items)
        {
            Loadout after;
            return Run(items, out after);
        }

        public List<Fill> Run(IList<Thing> items, out Loadout after)
        {
            after = Clone();
            List<Fill> fills = new List<Fill>(items.Count);
            for (int i = 0; i < items.Count; i++) fills.Add(after.Take(Fresh(items[i]).Tag(i)));
            return fills;
        }

        /// <summary>The stacks on them that hold things picked up on the trip.</summary>
        public List<Carried> Trip()
        {
            List<Carried> all = new List<Carried>();
            HashSet<Thing> seen = new HashSet<Thing>();
            Stack<Thing> todo = new Stack<Thing>();
            todo.Push(Crew);
            while (todo.Count > 0)
            {
                Thing t = todo.Pop();
                if (t == null || !seen.Add(t)) continue;
                if (t.Loads != null)
                {
                    Carried c = new Carried { Stack = t, Loads = new Dictionary<int, int>() };
                    foreach (KeyValuePair<int, int> kv in t.Loads) if (kv.Value > 0) { c.Loads[kv.Key] = kv.Value; c.Count += kv.Value; }
                    if (c.Count > 0) all.Add(c);
                }
                if (t.Bays != null) foreach (Bay b in t.Bays) foreach (Thing o in b.Items) todo.Push(o);
                if (t.Pack != null) foreach (Thing o in t.Pack.Contents) todo.Push(o);
            }
            all.Sort((a, b) => First(a).CompareTo(First(b)));
            return all;
        }

        private static int First(Carried c)
        {
            int n = int.MaxValue;
            foreach (int l in c.Loads.Keys) if (l < n) n = l;
            return n;
        }

        // CondOwner.AddCO
        private Thing AddCO(Thing us, Thing x, bool equip, bool overflow, bool ignoreLocks, int depth)
        {
            if (x == null) return null;
            if (depth > Deepest) return x;
            if (us.Bays != null)
            {
                foreach (string key in x.Keys)
                {
                    Bay bay = GetSlot(us, key, 0);
                    if (bay != null && (equip || bay.Hold) && SlotItem(us, key, x, depth)) return null;
                }
            }
            Thing r = StackCO(us, x, depth);
            if (r != null && !overflow) return r;
            if (r != null && us.Pack != null && (ignoreLocks || !us.Pack.Locked)) r = PackAdd(us.Pack, r, depth);
            if (r != null && us.Bays != null)
            {
                foreach (Bay b in us.Bays)
                {
                    r = BayAdd(b, r, false, true, ignoreLocks, depth);
                    if (r == null) break;
                }
            }
            return r;
        }

        // Slots.GetSlot: one of its own slots by name, else the first found among the things in its slots.
        // (The game searches its slots in the order they were added; this model holds them in overflow order. The two
        // differ only if two nested slots shared a name, which no person's do.)
        private static Bay GetSlot(Thing us, string key, int depth)
        {
            if (us.Bays == null || key == null || depth > Deepest) return null;
            foreach (Bay b in us.Bays) if (b.Name == key) return b;
            foreach (Bay b in us.Bays)
                foreach (Thing t in b.Items)
                    if (t != null && t.Bays != null)
                    {
                        Bay s = GetSlot(t, key, depth + 1);
                        if (s != null) return s;
                    }
            return null;
        }

        // Slots.SlotItem (bAuto: no slot in the data has an auto-slot condition)
        private bool SlotItem(Thing us, string key, Thing x, int depth)
        {
            if (depth > Deepest) return false;
            Effect e;
            if (!x.Effects.TryGetValue(key, out e)) return false;
            if (e.Primary != key) return SlotItem(us, e.Primary, x, depth + 1);
            Bay bay = GetSlot(us, key, 0);
            if (bay == null) return false;
            if (bay.Owner != us) return SlotItem(bay.Owner, key, x, depth + 1);
            if (Array.IndexOf(bay.Items, x) >= 0) return true;
            if (OpenSpaces(bay, x) < x.Count)
            {
                if (bay.Name != "drag") return false;
                if (!CanFit(bay, x, false, 0))
                {
                    // The game unslots what is dragged and drops it where the crew member stands, then takes this.
                    Thing old = bay.Items.Length > 0 ? bay.Items[0] : null;
                    if (old != null) Unslot(us, old);
                    fill.Swap = true;
                    fill.Swapped = old;
                }
            }
            if (e.Secondary != null)
                foreach (string s in e.Secondary)
                {
                    Bay b2 = GetSlot(us, s, 0);
                    if (b2 == null || OpenSpaces(b2, x) < x.Count) return false;
                }
            if (bay.Items.Length == 0) return false;
            Thing at = bay.Items[0];
            if (at == null)
            {
                bay.Items[0] = x;
                x.In = bay;
                x.Parent = bay.Owner;
                if (e.Secondary != null)
                    foreach (string s in e.Secondary)
                    {
                        Bay b2 = GetSlot(us, s, 0);
                        for (int j = 0; j < b2.Items.Length; j++) if (b2.Items[j] == null) { b2.Items[j] = x; break; }
                    }
                Record("slot:" + bay.Name, Where(bay), Units(x), false);
                return true;
            }
            if (!at.SlotLocked && CanStackOnItem(at, x) >= x.Count)
            {
                // The game unslots what is there, stacks the newcomer onto it and slots the result.
                int units = Units(x);
                Merge(at, x, x.Count);
                Record("slot:" + bay.Name, Where(bay), units, true);
                return true;
            }
            return false;
        }

        private static void Unslot(Thing owner, Thing old)
        {
            Stack<Thing> todo = new Stack<Thing>();
            todo.Push(owner);
            HashSet<Thing> seen = new HashSet<Thing>();
            while (todo.Count > 0)
            {
                Thing t = todo.Pop();
                if (!seen.Add(t) || t.Bays == null) continue;
                foreach (Bay b in t.Bays)
                    for (int i = 0; i < b.Items.Length; i++)
                    {
                        if (b.Items[i] == old) b.Items[i] = null;
                        else if (b.Items[i] != null) todo.Push(b.Items[i]);
                    }
            }
            old.In = null;
            old.Parent = null;
        }

        // Slot.OpenSpaces
        internal static int OpenSpaces(Bay bay, Thing x)
        {
            int n = 0;
            foreach (Thing t in bay.Items)
            {
                if (t == null) n += bay.Stacks ? x.Limit : 1;
                else if (bay.Stacks) n += CanStackOnItem(t, x);
            }
            return n;
        }

        // Slot.CanFit (bAuto true, bSub false, bAllowLocked false)
        internal static bool CanFit(Bay bay, Thing x, bool checkStacks, int depth)
        {
            if (depth > Deepest) return false;
            foreach (Thing t in bay.Items)
            {
                bool empty = t == null;
                if (bay.Hold && empty && x.Effects.ContainsKey(bay.Name)) return true;
                if (checkStacks && bay.Hold && !empty && CanStackOnItem(t, x) > 0) return true;
                if (!empty && t.Bays != null)
                    foreach (Bay b in Deep(t, 0))
                        if (CanFit(b, x, checkStacks, depth + 1)) return true;
                if (!empty && t.Pack != null && PackCanFit(t.Pack, x, false)) return true;
            }
            return false;
        }

        // CondOwner.GetSlots(bDeep: true): its slots and the slots of everything in them. (Order does not matter where it is used.)
        private static List<Bay> Deep(Thing t, int depth)
        {
            List<Bay> all = new List<Bay>();
            if (t.Bays == null || depth > Deepest) return all;
            foreach (Bay b in t.Bays)
            {
                all.Add(b);
                foreach (Thing o in b.Items)
                    if (o != null && o.Bays != null) all.AddRange(Deep(o, depth + 1));
            }
            return all;
        }

        // Container.CanFit (bAllowLocked false): counts free squares, so any free square says yes.
        internal static bool PackCanFit(Pack p, Thing x, bool sub)
        {
            if (p.Locked) return false;
            int room = 0;
            if (p.Allows == null || p.Allows(x))
            {
                if (p.Infinite) return true;
                room = p.W * p.H;
            }
            int need = 0;
            foreach (Thing c in p.Contents)
                need += (c.Count < c.Limit && CanStackOnItem(c, x) != 0) ? 0 : c.Space;
            return room > need;
        }

        // CondOwner.CanStackOnItem
        private static int CanStackOnItem(Thing t, Thing x)
        {
            if (x == null || x == t || t.Def != x.Def) return 0;
            if (Unstackable != null && Unstackable(t, x)) return 0;
            int room = Math.Max(t.Limit - t.Count, 0);
            if (t.Freeze) room = x.Count;
            return Math.Min(x.Count, room);
        }

        // CondOwner.StackCO: onto a stack in a slot it first tries the slot itself (which may swap the drag slot);
        // otherwise it takes as many as there is room for and hands back the rest.
        private Thing StackCO(Thing t, Thing x, int depth)
        {
            if (x == null) return null;
            int n = CanStackOnItem(t, x);
            if (n == 0) return x;
            if (t.In != null && SlotItem(t.In.Owner, t.In.Name, x, depth + 1)) return null;
            int moved = Merge(t, x, n);
            Record(KeyOf(t), NameOf(t), moved, true);
            return x.Count > 0 ? x : null;
        }

        // Moves n units of x onto t.
        private int Merge(Thing t, Thing x, int n)
        {
            if (t.Own > 0) fill.Own = true;
            if (t.Loads != null) foreach (KeyValuePair<int, int> kv in t.Loads) if (kv.Value > 0 && kv.Key != load && !fill.Joins.Contains(kv.Key)) fill.Joins.Add(kv.Key);
            int tagged = 0;
            if (x.Loads != null && load >= 0) x.Loads.TryGetValue(load, out tagged);
            int moveTagged = Math.Min(n, tagged);
            if (moveTagged > 0)
            {
                if (t.Loads == null) t.Loads = new Dictionary<int, int>();
                int had;
                t.Loads.TryGetValue(load, out had);
                t.Loads[load] = had + moveTagged;
                x.Loads[load] = tagged - moveTagged;
            }
            t.Count += n;
            x.Count -= n;
            return load >= 0 ? moveTagged : n;
        }

        private int Units(Thing x)
        {
            if (load < 0 || x.Loads == null) return x.Count;
            int n;
            return x.Loads.TryGetValue(load, out n) ? n : 0;
        }

        private static string KeyOf(Thing t)
        {
            if (t.In != null) return "slot:" + t.In.Name;
            if (t.Parent != null) return "in:" + t.Parent.Id;
            return "?";
        }

        private static string NameOf(Thing t)
        {
            if (t.In != null) return Where(t.In);
            if (t.Parent != null && t.Parent.Pack != null)
            {
                int[] at;
                if (t.Parent.Pack.At.TryGetValue(t, out at)) return t.Parent.Name + " " + at[0] + "," + at[1];
                return t.Parent.Name;
            }
            return t.Name;
        }

        // Slot.AddCO: offers the thing to whatever is in the slot (not to a person carried there).
        private Thing BayAdd(Bay bay, Thing x, bool equip, bool overflow, bool ignoreLocks, int depth)
        {
            Thing r = x;
            foreach (Thing t in bay.Items)
            {
                if (t == null || t.Person) continue;
                r = AddCO(t, r, equip, overflow, ignoreLocks, depth + 1);
                if (r == null) break;
            }
            return r;
        }

        // Container.AddCO: stack onto something inside (the first that takes any), else the first free patch big enough,
        // scanning rows from the top left; else offer it to each thing inside, locks respected from here down.
        private Thing PackAdd(Pack p, Thing x, int depth)
        {
            if (Allowed(p, x))
            {
                fill.TriedPack = true;
                if (p.Stacking)
                {
                    foreach (Thing c in p.Contents.ToArray())
                    {
                        int before = x.Count;
                        Thing r = StackCO(c, x, depth + 1);
                        if (r == null) return null;
                        if (r.Count != before) break;
                    }
                }
                int px, py;
                if (FirstFree(p, x.W, x.H, out px, out py))
                {
                    if (!p.Infinite)
                        for (int i = px; i < px + x.W; i++)
                            for (int j = py; j < py + x.H; j++) p.Used[i, j] = true;
                    p.Contents.Add(x);
                    p.At[x] = new[] { px, py };
                    x.Parent = p.Owner;
                    x.In = null;
                    Record("in:" + p.Owner.Id, p.Infinite ? p.Owner.Name : p.Owner.Name + " " + px + "," + py, Units(x), false);
                    return null;
                }
            }
            Thing rest = x;
            foreach (Thing c in p.Contents.ToArray())
            {
                rest = AddCO(c, rest, false, true, false, depth + 1);
                if (rest == null) break;
            }
            return rest;
        }

        // Container.AllowedCO: never itself or anything that holds it; then the container's own filter.
        private static bool Allowed(Pack p, Thing x)
        {
            if (x == p.Owner) return false;
            for (Thing up = p.Owner.Parent; up != null; up = up.Parent) if (up == x) return false;
            return p.Allows == null || p.Allows(x);
        }

        // Container.CanAddSimple and GridLayout.FindFirstUnoccupiedTile
        private static bool FirstFree(Pack p, int w, int h, out int px, out int py)
        {
            px = py = -1;
            if (p.Infinite) return true;
            for (int y = 0; y + h <= p.H; y++)
                for (int x = 0; x + w <= p.W; x++)
                {
                    bool free = true;
                    for (int j = y; j < y + h && free; j++)
                        for (int i = x; i < x + w && free; i++)
                            if (p.Used[i, j]) free = false;
                    if (free) { px = x; py = y; return true; }
                }
            return false;
        }

        private void Record(string key, string name, int count, bool joined)
        {
            if (count <= 0) return;
            fill.Places.Add(new Place { Key = key, Name = name, Count = count, Joined = joined });
        }

        // ---- reading it ----

        /// <summary>The hold slots and containers, short, for a trace line or a job's status.</summary>
        public string Describe()
        {
            StringBuilder sb = new StringBuilder();
            HashSet<Thing> seen = new HashSet<Thing>();
            Walk(Crew, sb, seen, 0);
            return sb.ToString();
        }

        private static void Walk(Thing t, StringBuilder sb, HashSet<Thing> seen, int depth)
        {
            if (t == null || !seen.Add(t) || depth > Deepest) return;
            if (t.Bays != null)
                foreach (Bay b in t.Bays)
                {
                    if (b.Hold)
                    {
                        if (sb.Length > 0) sb.Append("; ");
                        Thing o = b.Items.Length > 0 ? b.Items[0] : null;
                        sb.Append(Where(b)).Append(": ").Append(o == null ? "empty" : o.Label);
                        if (o != null && o.In != b) sb.Append(" (worn)");
                    }
                    foreach (Thing o in b.Items) Walk(o, sb, seen, depth + 1);
                }
            if (t.Pack != null && depth > 0)
            {
                if (sb.Length > 0) sb.Append("; ");
                sb.Append(t.Name).Append(": ").Append(t.Pack.Free).Append(" of ").Append(t.Pack.W * t.Pack.H).Append(" free");
            }
        }
    }

    /// <summary>The planner's choice of what goes on one trip, made on the model alone.</summary>
    public sealed class Choice
    {
        /// <summary>The things to pick up, in pick-up order (the first item first, then hand-only things, then draggables).</summary>
        public readonly List<Thing> Picks = new List<Thing>();
        /// <summary>What each pick-up is predicted to do, in the same order.</summary>
        public List<Fill> Fills = new List<Fill>();
        /// <summary>Candidates turned down, with the reason code.</summary>
        public readonly List<KeyValuePair<Thing, string>> Left = new List<KeyValuePair<Thing, string>>();
        /// <summary>For some of them, the same in words.</summary>
        public readonly Dictionary<Thing, string> Limits = new Dictionary<Thing, string>();
        /// <summary>The stacks they will be carrying with all of it picked up.</summary>
        public List<Carried> Stacks = new List<Carried>();
    }

    public static class Planning
    {
        /// <summary>The game's own ceiling on the things picked up on one trip.</summary>
        public const int Ceiling = 30;

        /// <summary>
        /// Builds a trip. The first item is already known to fit. Candidates come nearest first; each is kept only if the
        /// whole trip, simulated in pick-up order, has no swap, no "no room" and no merge with the carrier's own things,
        /// and then only if every stack they would be carrying has somewhere to go (<paramref name="place"/> is given all of
        /// them each time and returns null, or a reason code). Things that can be dragged are picked up after those that
        /// cannot, so hands fill first.
        /// </summary>
        /// <param name="most">The most stacks carried. Without bags, the most things picked up.</param>
        /// <param name="kilos">The most the whole trip may weigh. A first item heavier than that goes alone.</param>
        public static Choice Choose(Loadout start, Thing first, IEnumerable<Thing> nearest, int most, Func<IList<Carried>, string> place, double kilos = double.MaxValue)
        {
            Choice c = new Choice();
            List<Thing> hands = new List<Thing>(), drags = new List<Thing>();
            Loadout after;
            List<Thing> order = Order(first, hands, drags, null, false);
            c.Fills = start.Run(order, out after);
            c.Stacks = Trip(after, order);
            place(c.Stacks);
            double mass = first.Mass;
            foreach (Thing cand in nearest)
            {
                int picks = 1 + hands.Count + drags.Count;
                if (!start.UseBags && picks >= most) break;
                string why = null, limit = null;
                if (picks >= Ceiling) { why = "trip-full"; limit = "the game's " + Ceiling + " pick-ups a trip"; }
                else if (mass + cand.Mass > kilos) { why = "too-heavy"; limit = Math.Round(mass) + " kg on the trip already"; }
                bool d = Loadout.Dragged(cand);
                List<Fill> fills = null;
                List<Carried> stacks = null;
                if (why == null)
                {
                    order = Order(first, hands, drags, cand, d);
                    fills = start.Run(order, out after);
                    foreach (Fill f in fills)
                    {
                        why = f.Why;
                        if (why == null) continue;
                        limit = f.Limit;
                        break;
                    }
                }
                if (why == null)
                {
                    stacks = Trip(after, order);
                    if (start.UseBags && stacks.Count > most && stacks.Count > c.Stacks.Count) { why = "trip-full"; limit = "Load under Trips: " + most + " stacks"; }
                    else why = place(stacks);
                }
                if (why != null)
                {
                    c.Left.Add(new KeyValuePair<Thing, string>(cand, why));
                    if (limit != null) c.Limits[cand] = limit;
                    continue;
                }
                (d ? drags : hands).Add(cand);
                mass += cand.Mass;
                c.Fills = fills;
                c.Stacks = stacks;
            }
            c.Picks.AddRange(Order(first, hands, drags, null, false));
            return c;
        }

        private static List<Carried> Trip(Loadout after, List<Thing> order)
        {
            List<Carried> all = after.Trip();
            foreach (Carried c in all)
            {
                c.From = new List<Thing>();
                foreach (int l in c.Loads.Keys) c.From.Add(order[l]);
            }
            return all;
        }

        private static List<Thing> Order(Thing first, List<Thing> hands, List<Thing> drags, Thing cand, bool candDragged)
        {
            List<Thing> order = new List<Thing>(hands.Count + drags.Count + 2) { first };
            order.AddRange(hands);
            if (cand != null && !candDragged) order.Add(cand);
            order.AddRange(drags);
            if (cand != null && candDragged) order.Add(cand);
            return order;
        }

        /// <summary>The same things with the draggable ones moved to the end, each group keeping its order.</summary>
        public static List<Thing> DragLast(IEnumerable<Thing> items)
        {
            List<Thing> a = new List<Thing>(), b = new List<Thing>();
            foreach (Thing t in items) (Loadout.Dragged(t) ? b : a).Add(t);
            a.AddRange(b);
            return a;
        }
    }
}
