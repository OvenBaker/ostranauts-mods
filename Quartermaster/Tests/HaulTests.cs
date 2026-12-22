using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.InteropServices;
using Ostranauts.Core.Models;
using Ostranauts.Inventory;
using Ostranauts.Trading;
using Quartermaster.Model;

// Quartermaster 0.5.0: the fill-order model behind the haul planner (Torch/Loadout.cs), checked outside the game.
// The model is built here from the game's own data files, read with the game's own loader; the game's own slot order
// and its own Slot.OpenSpaces and Slot.CanFit are run on stand-in game objects and compared with the model.
//   1 The data: read the game's way; slot keys expanded as CondOwner does (secondaries after their primary).
//   2 Paper loadouts: Bryan as found, a bare crew member, a CDA suit, a tool in each hand, a held helmet, a full
//     backpack, a dolly in the drag slot.
//   3 Expected fills: hands, stacking, drag, the swap, cargo webs, a two-square item, the hauler's own ammo.
//   4 Sequences: the same things in two orders; the planner's choice of what goes on a trip.
//   5 Against the game: its slot order for a crew member (Slots.GetSlotsHeldFirst), and Slot.OpenSpaces and
//     Slot.CanFit over every slot of the paper loadouts.
//   6 A sweep over every kind of thing that can be carried.
//   7 Miners taking their ore to the haul zone (Torch/Unloading.cs): when they are full, with the game's own drills,
//     suits and packs; when they set out; which pieces of a stack are put down; the game's mining data.
//     Not run here: the noting of mined pieces and the trip itself (Torch/Game/Mined.cs, Hauls.cs), which need the live game.
//   8 Bags first (Loadout.Take): the pack before the drag slot, its shapes, stacks and filter; what counts as a bag.
//   9 Spots for several of a kind on one trip (Torch/Berths.cs).
//  10 The author's trip of 22 December 2026, one thing at a time in 0.5.4, planned again.
internal static partial class HaulTests
{
    private static int passed, failed;
    private static Dictionary<string, JsonCondOwner> Cos = new Dictionary<string, JsonCondOwner>();
    private static Dictionary<string, JsonSlot> SlotDefs = new Dictionary<string, JsonSlot>();
    private static Dictionary<string, JsonSlotEffects> Effects = new Dictionary<string, JsonSlotEffects>();
    private static Dictionary<string, JsonItemDef> Items = new Dictionary<string, JsonItemDef>();
    private static Dictionary<string, CondTrigger> Cts = new Dictionary<string, CondTrigger>();
    private static Comparison<Slot> HeldFirst;
    private static readonly Dictionary<Bay, Slot> SlotOf = new Dictionary<Bay, Slot>();
    private static readonly Dictionary<Thing, List<Slot>> Added = new Dictionary<Thing, List<Slot>>();
    private static int serial;

    private const string Ore = "ItmMineral01", Ore2 = "ItmMineral02", Ore3 = "ItmMineral03", Web = "ItmCargoWeb01Loose",
        Pack = "ItmBackpack01", Bingham = "OutfitEVA01A", Cda = "OutfitEVA11", Helmet = "OutfitHelmet03", Ammo = "ItmAmmo9mm",
        Dolly = "ItmDolly01", Driver = "ItmToolScrewDriver01", Welder = "ItmToolWelder01", Crowbar = "ItmToolCrowbar01";

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) { passed++; Console.WriteLine("  pass  " + name + (detail == null ? "" : " (" + detail + ")")); }
        else { failed++; Console.WriteLine("  FAIL  " + name + (detail == null ? "" : ": " + detail)); }
    }

    private static void Read<T>(string folder, Dictionary<string, T> into)
    {
        if (!Directory.Exists(folder)) return;
        foreach (string f in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            DataHandler.JsonToData(f, into);
    }

    private static bool Has(JsonCondOwner j, string cond)
    {
        return j.aStartingConds != null && j.aStartingConds.Any(c => c.StartsWith(cond + "=", StringComparison.Ordinal));
    }

    private static double Amount(JsonCondOwner j, string cond)
    {
        string c = j.aStartingConds == null ? null : j.aStartingConds.FirstOrDefault(x => x.StartsWith(cond + "=", StringComparison.Ordinal));
        return c == null ? 0.0 : double.Parse(c.Substring(c.LastIndexOf('x') + 1), System.Globalization.CultureInfo.InvariantCulture);
    }

    // ---- the model from data, as the game builds a thing (CondOwner.SetData) ----

    private static Thing Make(string def, int count = 1)
    {
        JsonCondOwner j = Cos[def];
        Thing t = new Thing
        {
            Id = def + "#" + (++serial), Def = j.strCODef ?? j.strName, Name = j.strNameFriendly ?? j.strName, Count = count,
            Limit = Math.Max(1, j.nStackLimit), SlotLocked = j.bSlotLocked, Source = j
        };
        // Item: nWidthInTiles = nCols, nHeightInTiles = socket count / nCols. The grid uses inventoryWidth/Height over that.
        JsonItemDef it;
        int w = 1, h = 1;
        if (j.strItemDef != null && Items.TryGetValue(j.strItemDef, out it) && it != null && it.nCols > 0)
        {
            w = it.nCols;
            h = (it.aSocketAdds != null ? it.aSocketAdds.Length : 0) / it.nCols;
        }
        t.Space = Math.Max(1, w * h);
        t.Mass = Amount(j, "StatMass") * count;
        t.Bag = Has(j, "IsBackpack") ? 3 : Has(j, "IsCrate") ? 2 : Has(j, "IsToolBox") ? 1 : 0;
        t.W = Math.Max(1, j.inventoryWidth != 0 ? j.inventoryWidth : w);
        t.H = Math.Max(1, j.inventoryHeight != 0 ? j.inventoryHeight : h);
        if (j.mapSlotEffects != null)
        {
            List<KeyValuePair<string, Effect>> keys = new List<KeyValuePair<string, Effect>>();
            foreach (KeyValuePair<string, string> kv in DataHandler.ConvertStringArrayToDict(j.mapSlotEffects))
            {
                JsonSlotEffects e;
                if (kv.Value == null || !Effects.TryGetValue(kv.Value, out e) || e == null) continue;
                Effect ef = new Effect { Primary = kv.Key, Secondary = e.aSlotsSecondary };
                keys.Add(new KeyValuePair<string, Effect>(kv.Key, ef));
                if (e.aSlotsSecondary != null) foreach (string s in e.aSlotsSecondary) keys.Add(new KeyValuePair<string, Effect>(s, ef));
            }
            t.SetKeys(keys);
        }
        if (j.aSlotsWeHave != null)
        {
            // The game's own Slot objects, in the order AddSlot gives them, sorted by the game's own comparer.
            List<Slot> added = new List<Slot>();
            foreach (string s in j.aSlotsWeHave)
            {
                JsonSlot js;
                if (s != null && SlotDefs.TryGetValue(s, out js) && js != null && js.strName != null) added.Add(new Slot(js));
            }
            List<Slot> sorted = new List<Slot>(added);
            sorted.Sort(HeldFirst);
            t.Bays = new List<Bay>();
            foreach (Slot s in sorted)
            {
                Bay b = new Bay { Name = s.strName, Hold = s.bHoldSlot, Stacks = s.bAllowStacks, Depth = s.nDepth, Owner = t, Items = new Thing[s.aCOs.Length] };
                SlotOf[b] = s;
                t.Bays.Add(b);
            }
            Added[t] = added;
        }
        if (j.strContainerCT != null)
        {
            bool grid = j.nContainerWidth != 0 && j.nContainerHeight != 0;     // else the game keeps its default 6 by 6
            Pack p = new Pack
            {
                W = grid ? j.nContainerWidth : 6, H = grid ? j.nContainerHeight : 6, Owner = t,
                Locked = Has(j, "IsLocked"), Infinite = Has(j, "IsInfiniteContainer")
            };
            p.Used = new bool[p.W, p.H];
            CondTrigger ct;
            if (Cts.TryGetValue(j.strContainerCT, out ct) && ct != null)
                p.Allows = x => ct.TriggeredDataCO(new DataCO((JsonCondOwner)x.Source), false);     // judged on starting conditions
            t.Pack = p;
        }
        return t;
    }

    private static Bay Find(Thing t, string name)
    {
        if (t.Bays == null) return null;
        foreach (Bay b in t.Bays) if (b.Name == name) return b;
        foreach (Bay b in t.Bays)
            foreach (Thing o in b.Items)
                if (o != null)
                {
                    Bay s = Find(o, name);
                    if (s != null) return s;
                }
        return null;
    }

    /// <summary>Slots a thing as the game's SlotItem would for this key: the effect's own slot and its other slots.</summary>
    private static Thing Put(Thing crew, Thing x, string key)
    {
        Effect e = x.Effects[key];
        Bay main = Find(crew, e.Primary);
        if (main == null) throw new Exception("no slot " + e.Primary + " for " + x.Def);
        int i = Array.IndexOf(main.Items, null);
        if (i < 0) throw new Exception("slot " + e.Primary + " is full");
        main.Items[i] = x;
        x.In = main;
        x.Parent = main.Owner;
        if (e.Secondary != null)
            foreach (string s in e.Secondary)
            {
                Bay b = Find(crew, s);
                if (b == null) throw new Exception("no slot " + s + " for " + x.Def);
                int k = Array.IndexOf(b.Items, null);
                if (k < 0) throw new Exception("slot " + s + " is full");
                b.Items[k] = x;
            }
        return x;
    }

    /// <summary>Puts a thing in a container at its first free patch, as Container.AddCO does.</summary>
    private static Thing Stow(Thing bag, Thing x)
    {
        Pack p = bag.Pack;
        for (int y = 0; y + x.H <= p.H; y++)
            for (int px = 0; px + x.W <= p.W; px++)
            {
                bool free = true;
                for (int j = y; j < y + x.H && free; j++)
                    for (int i = px; i < px + x.W && free; i++) free = !p.Used[i, j];
                if (!free) continue;
                for (int j = y; j < y + x.H; j++)
                    for (int i = px; i < px + x.W; i++) p.Used[i, j] = true;
                p.Contents.Add(x);
                p.At[x] = new[] { px, y };
                x.Parent = bag;
                return x;
            }
        throw new Exception("no room in " + bag.Def + " for " + x.Def);
    }

    /// <summary>A crew member with arms, hands, legs and feet slotted, as one spawned has them.</summary>
    private static Thing Crew()
    {
        Thing c = Make("Crew01");
        foreach (string part in new[]
        {
            "BodyarmUpperLA", "BodyarmLowerLA", "BodyhandLA", "BodyarmUpperRA", "BodyarmLowerRA", "BodyhandRA",
            "BodylegUpperLA", "BodylegLowerLA", "BodyfootLA", "BodylegUpperRA", "BodylegLowerRA", "BodyfootRA"
        })
        {
            Thing p = Make(part);
            Put(c, p, p.Keys[0]);
        }
        return c;
    }

    private static Thing Bryan(out Thing backpack)
    {
        Thing c = Crew();
        Put(c, Make(Bingham), "shirt_out");
        backpack = Put(c, Make(Pack), "heldL");
        return c;
    }

    private static Fill Take(Loadout l, Thing x, int load = 0) { return l.Add(Loadout.Fresh(x).Tag(load)); }

    private static string Show(Fill f)
    {
        string s = string.Join(", ", f.ByKey().Select(kv => kv.Key + " x" + kv.Value).ToArray());
        if (f.Swap) s += " SWAP";
        if (f.Left > 0) s += " left " + f.Left;
        return (s.Length == 0 ? "nowhere" : s) + " [" + (f.Why ?? "ok") + "; " + f.Want + "]";
    }

    private static bool Is(Fill f, string key, int count)
    {
        Dictionary<string, int> d = f.ByKey();
        int n;
        return f.Ok && d.Count == 1 && d.TryGetValue(key, out n) && n == count;
    }

    // ---- stand-in game objects, for the game's own slot routines ----

    private static readonly FieldInfo Ptr = typeof(UnityEngine.Object).GetField("m_CachedPtr", BindingFlags.Instance | BindingFlags.NonPublic);
    private static IntPtr native;

    [DllImport("__Internal")]
    private static extern void mono_add_internal_call(string name, IntPtr method);

    private delegate int NoArgs();
    private static readonly NoArgs Offset = () => 0;

    /// <summary>
    /// Unity's Object asks the engine for one number as its type starts up (where its instance id sits in the engine's
    /// own copy of an object). Outside Unity there is no engine to ask, and every comparison of game objects then fails.
    /// The question is answered here instead: 0, with each stand-in pointing at a zeroed block, so an instance id reads 0.
    /// </summary>
    private static bool Standalone()
    {
        try
        {
            mono_add_internal_call("UnityEngine.Object::GetOffsetOfInstanceIDInCPlusPlusObject", Marshal.GetFunctionPointerForDelegate(Offset));
            native = Marshal.AllocHGlobal(64);
            for (int i = 0; i < 64; i++) Marshal.WriteByte(native, i, 0);
            object probe = FormatterServices.GetUninitializedObject(typeof(Slots));
            return (UnityEngine.Object)probe == null;     // not yet alive: no native pointer
        }
        catch (Exception e)
        {
            Console.WriteLine("        cannot stand in for game objects here: " + e.GetType().Name + " " + e.Message);
            return false;
        }
    }

    /// <summary>An uninitialised game object that Unity's equality takes for a live one (a non-zero native pointer).</summary>
    private static T Alive<T>()
    {
        object o = FormatterServices.GetUninitializedObject(typeof(T));
        Ptr.SetValue(o, native);
        return (T)o;
    }

    private static void Set(object o, string field, object v)
    {
        FieldInfo f = null;
        for (Type ty = o.GetType(); ty != null && f == null; ty = ty.BaseType)
            f = ty.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
        if (f == null) throw new Exception("no field " + field + " on " + o.GetType().Name);
        f.SetValue(o, v);
    }

    private static CondOwner Game(Thing t, Dictionary<Thing, CondOwner> map)
    {
        CondOwner co;
        if (map.TryGetValue(t, out co)) return co;
        co = Alive<CondOwner>();
        map[t] = co;
        Set(co, "_strID", t.Id);
        co.strName = ((JsonCondOwner)t.Source).strName;
        co.strCODef = t.Def;
        co.nStackLimit = t.Limit;
        co.bSlotLocked = t.SlotLocked;
        TrackingCollection<CondOwner> stack = new TrackingCollection<CondOwner>();
        for (int i = 1; i < t.Count; i++) stack.Add(Alive<CondOwner>());
        co.aStack = stack;
        co.mapSlotEffects = new Dictionary<string, JsonSlotEffects>();
        Dictionary<Effect, JsonSlotEffects> fx = new Dictionary<Effect, JsonSlotEffects>();
        foreach (string k in t.Keys)
        {
            Effect e = t.Effects[k];
            JsonSlotEffects je;
            if (!fx.TryGetValue(e, out je)) fx[e] = je = new JsonSlotEffects { strSlotPrimary = e.Primary, aSlotsSecondary = e.Secondary };
            co.mapSlotEffects[k] = je;
        }
        Set(co, "bTriedGettingItemRef", true);      // no Item: the game then counts every thing as one square (Container.GetSpace)
        if (t.Bays != null)
        {
            Slots s = Alive<Slots>();
            TrackingCollection<Slot> slots = new TrackingCollection<Slot>();
            List<string> names = new List<string>();
            Set(s, "aSlots", slots);
            Set(s, "aSlotNames", names);
            Set(s, "coUs", co);
            Dictionary<Slot, Bay> bayOf = t.Bays.ToDictionary(b => SlotOf[b], b => b);
            foreach (Slot sl in Added[t])
            {
                Bay b = bayOf[sl];
                sl.aCOs = new CondOwner[b.Items.Length];
                for (int i = 0; i < b.Items.Length; i++)
                    if (b.Items[i] != null)
                    {
                        sl.aCOs[i] = Game(b.Items[i], map);
                        if (b.Items[i].In == b) sl.aCOs[i].slotNow = sl;
                    }
                sl.compSlots = s;
                slots.Add(sl);
                names.Add(sl.strName);
            }
            Set(co, "_compSlots", s);
        }
        if (t.Pack != null)
        {
            Container c = Alive<Container>();
            TrackingCollection<CondOwner> inside = new TrackingCollection<CondOwner>();
            foreach (Thing x in t.Pack.Contents) inside.Add(Game(x, map));
            Set(c, "aCOs", inside);
            Set(c, "co", co);
            c.ctAllowed = null;                     // its filter needs live conditions; both sides go without it here
            c.bAllowStacking = t.Pack.Stacking;
            c.gridLayout = new GridLayout(t.Pack.W, t.Pack.H);
            co.objContainer = c;
        }
        return co;
    }

    private static IEnumerable<Bay> AllBays(Thing t, HashSet<Thing> seen = null)
    {
        seen = seen ?? new HashSet<Thing>();
        if (t == null || !seen.Add(t) || t.Bays == null) yield break;
        foreach (Bay b in t.Bays)
        {
            yield return b;
            foreach (Thing o in b.Items)
                foreach (Bay d in AllBays(o, seen)) yield return d;
        }
    }

    private static void NoFilters(Thing t, HashSet<Thing> seen = null)
    {
        seen = seen ?? new HashSet<Thing>();
        if (t == null || !seen.Add(t)) return;
        if (t.Pack != null)
        {
            t.Pack.Allows = null;
            foreach (Thing x in t.Pack.Contents) NoFilters(x, seen);
        }
        if (t.Bays != null) foreach (Bay b in t.Bays) foreach (Thing o in b.Items) NoFilters(o, seen);
    }

    private static int Main(string[] args)
    {
        if (args.Length < 1) { Console.WriteLine("usage: haul-tests.exe <StreamingAssets/data>"); return 2; }
        string data = args[0];
        DataHandler.dictConds = new Dictionary<string, JsonCond>();
        Read(Path.Combine(data, "condowners"), Cos);
        Read(Path.Combine(data, "slots"), SlotDefs);
        Read(Path.Combine(data, "slot_effects"), Effects);
        Read(Path.Combine(data, "items"), Items);
        Read(Path.Combine(data, "condtrigs"), Cts);
        DataHandler.dictCTs = Cts;
        DataHandler.dictCOs = Cos;
        MethodInfo cmp = typeof(Slots).GetMethod("SortSlotHeldFirst", BindingFlags.NonPublic | BindingFlags.Static);
        HeldFirst = (Comparison<Slot>)Delegate.CreateDelegate(typeof(Comparison<Slot>), cmp);
        Console.WriteLine("Read " + Cos.Count + " kinds of thing, " + SlotDefs.Count + " slots, " + Effects.Count + " slot effects, " + Items.Count + " item pictures, " + Cts.Count + " tests from " + data);

        Console.WriteLine("1. The data");
        Check("the data has the slot definitions (slots/)", SlotDefs.ContainsKey("heldL") && SlotDefs.ContainsKey("drag") && SlotDefs.ContainsKey("back"));
        if (!SlotDefs.ContainsKey("heldL")) return Finish();
        foreach (string k in new[] { "heldL", "heldR", "drag", "back" })
            Check(k + " is a hold slot", SlotDefs[k].bHoldSlot, "depth " + SlotDefs[k].nDepth + (SlotDefs[k].bAllowStacks ? ", stacks" : ", no stacking"));
        Check("no hold slot has an auto-slot condition (the model leaves them out; only wound slots have one, and a pick-up never slots into those)",
            SlotDefs.Values.All(s => s == null || !s.bHoldSlot || string.IsNullOrEmpty(s.strCTAutoSlot)),
            SlotDefs.Values.Count(s => s != null && !string.IsNullOrEmpty(s.strCTAutoSlot)) + " wound slots have one");
        Thing suit = Make(Bingham), cdaSuit = Make(Cda), ore = Make(Ore, 3), web = Make(Web, 5);
        Check("ore's keys in the game's order", ore.Keys.SequenceEqual(new[] { "heldL", "heldR", "drag" }), string.Join(" ", ore.Keys.ToArray()));
        Check("Bingham-12's keys: each secondary right after its primary", suit.Keys.SequenceEqual(new[] { "shirt_out", "pants_mid", "pants_out", "back", "shoeL", "shoeR", "shirt_mid", "heldL", "heldR" }),
            string.Join(" ", suit.Keys.ToArray()));
        Check("a CDA suit worn also takes the left hand; its held-in-hand key keeps that place in the order, with its own effect",
            cdaSuit.Effects["shirt_out"].Secondary.Contains("heldL") && cdaSuit.Keys.IndexOf("heldL") == 6 && cdaSuit.Effects["heldL"].Primary == "heldL",
            string.Join(" ", cdaSuit.Keys.ToArray()));
        Check("cargo webs: hands only, stacks of 5, one square", web.Keys.SequenceEqual(new[] { "heldL", "heldR" }) && web.Limit == 5 && web.W == 1 && web.H == 1 && web.Space == 1);
        Thing bp = Make(Pack), crowbar = Make(Crowbar);
        Check("the backpack: a 4 by 4 grid with a filter, 2 by 2 itself", bp.Pack != null && bp.Pack.W == 4 && bp.Pack.H == 4 && bp.Pack.Allows != null && bp.W == 2 && bp.H == 2);
        Check("the backpack's filter takes ore and webs, not another backpack or a dolly",
            bp.Pack.Allows(ore) && bp.Pack.Allows(web) && !bp.Pack.Allows(Make(Pack)) && !bp.Pack.Allows(Make(Dolly)));
        Check("a crowbar is two squares and fits the backpack's filter", crowbar.W * crowbar.H == 2 && bp.Pack.Allows(crowbar), crowbar.W + " by " + crowbar.H);

        Console.WriteLine("2. Paper loadouts");
        Thing bryanPack;
        Thing bryan = Bryan(out bryanPack);
        string seen = new Loadout(bryan).Describe();
        Console.WriteLine("        Bryan: " + seen);
        Check("Bryan: Bingham-12 worn takes the back", seen.Contains("back: " + suit.Name + " (worn)"));
        Check("Bryan: backpack in the left hand, right hand and drag empty", seen.Contains("left hand: " + bryanPack.Name) && seen.Contains("right hand: empty") && seen.Contains("drag: empty"));
        Check("Bryan: the backpack has 16 free squares", seen.Contains(bryanPack.Name + ": 16 of 16 free"));
        Thing bare = Crew();
        Check("a bare crew member: both hands, drag and back empty", new Loadout(bare).Describe().Contains("left hand: empty") && new Loadout(bare).Describe().Contains("back: empty"));
        Thing cda = Crew();
        Put(cda, Make(Cda), "shirt_out");
        string cdaSeen = new Loadout(cda).Describe();
        Console.WriteLine("        CDA: " + cdaSeen);
        Check("a CDA suit worn shows in the left hand", cdaSeen.Contains("left hand: " + cdaSuit.Name + " (worn)"));
        Thing tools = Crew();
        Put(tools, Make(Driver), "heldL");
        Put(tools, Make(Welder), "heldR");
        Thing helmet = Crew();
        Thing helmetPack = Put(helmet, Make(Pack), "heldL");
        Put(helmet, Make(Helmet), "heldR");
        Thing fullPack;
        Thing full = Bryan(out fullPack);
        for (int i = 0; i < 16; i++) Stow(fullPack, Make(Driver));
        Check("a full backpack shows no free squares", new Loadout(full).Describe().Contains(fullPack.Name + ": 0 of 16 free"));
        Thing dragger = Crew();
        Thing dolly = Put(dragger, Make(Dolly), "drag");
        Check("a dolly in the drag slot", new Loadout(dragger).Describe().Contains("drag: " + dolly.Name));

        Console.WriteLine("3. Expected fills");
        Loadout b = new Loadout(bryan).Clone();
        string packKey = "in:" + bryanPack.Id;
        Fill f1 = Take(b, Make(Ore, 3), 0);
        Check("Bryan: ore x3 to the right hand", Is(f1, "slot:heldR", 3), Show(f1));
        Fill f2 = Take(b, Make(Ore, 3), 1);
        Check("the same ore x3 joins it, to 6", f2.Ok && f2.Places.Count == 1 && f2.Places[0].Joined && f2.Places[0].Key == "slot:heldR" && f2.Joins.Contains(0) && !f2.Own, Show(f2));
        Fill f3 = Take(b, Make(Ore2, 3), 2);
        Check("a second kind of ore to the drag slot", Is(f3, "slot:drag", 3), Show(f3));
        Fill f4 = Take(b, Make(Ore3, 3), 3);
        Check("a third kind: the game would drop what is dragged to take it (swap)", f4.Swap && f4.Why == "would-swap" && f4.Swapped != null && f4.Swapped.Def == Ore2, Show(f4));

        Fill w1 = Take(new Loadout(bryan).Clone(), Make(Web, 5));
        Check("Bryan: webs x5 to the free right hand", Is(w1, "slot:heldR", 5), Show(w1));
        Thing busy = Bryan(out bryanPack);
        Put(busy, Make(Driver), "heldR");
        Fill w2 = Take(new Loadout(busy).Clone(), Make(Web, 5));
        Check("right hand busy: webs x5 to the backpack, top-left square", Is(w2, "in:" + bryanPack.Id, 5) && w2.Places[0].Name.EndsWith(" 0,0"), Show(w2));
        Loadout bw = new Loadout(busy).Clone();
        Take(bw, Make(Web, 5), 0);
        Fill w3 = Take(bw, Make(Web, 1), 1);
        Check("a sixth web: the stack of 5 is full, so it takes a square of its own", Is(w3, "in:" + bryanPack.Id, 1) && !w3.Places[0].Joined && w3.Places[0].Name.EndsWith(" 1,0"), Show(w3));
        Thing split = Bryan(out bryanPack);
        Thing mine = Put(split, Make(Web, 2), "heldR");
        mine.Loads = new Dictionary<int, int> { { 0, 2 } };              // picked up earlier on this trip
        Fill w4 = Take(new Loadout(split).Clone(), Make(Web, 5), 1);
        Check("webs x5 with webs x2 in the right hand: all 5 placed, none left", w4.Ok && w4.Places.Sum(p => p.Count) == 5, Show(w4));
        Console.WriteLine("        (where they go depends on which arm the overflow reaches first: " + Show(w4) + ")");

        Thing tight = Bryan(out bryanPack);
        Put(tight, Make(Driver), "heldR");
        for (int i = 0; i < 15; i++) Stow(bryanPack, Make(Driver));
        Loadout tl = new Loadout(tight);
        Fill c1 = Take(tl.Clone(), Make(Crowbar));
        Check("a two-square crowbar with one square left: refused, the backpack is full for it", !c1.Ok && c1.Left == 1 && c1.Why == "no-room-pack", Show(c1));
        Check("... though the game's own room count says it fits (Container.CanFit counts free squares)", Loadout.PackCanFit(bryanPack.Pack, Make(Crowbar), false));
        Fill c2 = Take(tl.Clone(), Make(Driver));
        Check("a one-square screwdriver takes that last square", Is(c2, "in:" + bryanPack.Id, 1) && c2.Places[0].Name.EndsWith(" 3,3"), Show(c2));

        Thing gunner = Bryan(out bryanPack);
        Put(gunner, Make(Ammo, 5), "heldR");
        Fill a1 = Take(new Loadout(gunner).Clone(), Make(Ammo, 3));
        Check("ammo x3 onto the hauler's own ammo x5: flagged as their own stack", a1.Own && a1.Why == "own-stack" && a1.Places.Count == 1 && a1.Places[0].Joined, Show(a1));

        Loadout.Unstackable = (t, x) => true;          // as the live game answers when another mod refuses the stack (Larder: freshness)
        Loadout vl = new Loadout(Crew()).Clone();
        Take(vl, Make(Ore, 3), 0);
        Fill v2 = Take(vl, Make(Ore, 3), 1);
        Loadout.Unstackable = null;
        Check("a stack the live game refuses is not joined: the same ore goes to the other hand", Is(v2, "slot:heldR", 3), Show(v2));

        Fill t1 = Take(new Loadout(tools).Clone(), Make(Ore, 3));
        Check("a tool in each hand: ore to the drag slot", Is(t1, "slot:drag", 3), Show(t1));
        Fill t2 = Take(new Loadout(tools).Clone(), Make(Web, 5));
        Check("a tool in each hand: webs have nowhere to go (no bag)", !t2.Ok && t2.Left == 5 && t2.Why == "no-room-hands", Show(t2));
        Fill h1 = Take(new Loadout(helmet).Clone(), Make(Web, 5));
        Check("a held helmet and a backpack: webs to the backpack", Is(h1, "in:" + helmetPack.Id, 5), Show(h1));
        Loadout fl = new Loadout(full).Clone();
        Fill p1 = Take(fl, Make(Web, 5), 0);
        Fill p2 = Take(fl, Make(Web, 5), 1);
        Check("a full backpack: the first webs to the right hand, the next refused", Is(p1, "slot:heldR", 5) && !p2.Ok && p2.Why == "no-room-pack", Show(p1) + " / " + Show(p2));
        Fill cd = Take(new Loadout(cda).Clone(), Make(Ore, 3));
        Check("a CDA suit: ore goes to the right hand (the left is taken)", Is(cd, "slot:heldR", 3), Show(cd));

        Loadout dl = new Loadout(dragger).Clone();
        Fill d1 = Take(dl, Make(Ore, 6), 0), d2 = Take(dl, Make(Ore2, 6), 1);
        Check("a bare crew member: the left hand is filled first, then the right", Is(d1, "slot:heldL", 6) && Is(d2, "slot:heldR", 6), Show(d1) + " / " + Show(d2));
        Fill d3 = Take(dl, Make(Ore3, 3), 2);
        bool dollyTakesOre = dolly.Pack.Allows(Make(Ore3, 3));
        Check(dollyTakesOre ? "hands full, a dolly dragged: ore goes into the dolly" : "hands full, a dolly dragged: its filter refuses ore, so the game would drop the dolly",
            dollyTakesOre ? Is(d3, "in:" + dolly.Id, 3) : d3.Swap, Show(d3));

        Console.WriteLine("4. Sequences and the planner's choice");
        Thing emptyPackFull;
        Thing seqCrew = Bryan(out emptyPackFull);
        for (int i = 0; i < 16; i++) Stow(emptyPackFull, Make(Driver));
        Loadout seq = new Loadout(seqCrew);
        List<Thing> two = new List<Thing> { Make(Ore, 3), Make(Web, 5) };
        List<Fill> r1 = seq.Run(two);
        Check("full backpack, [ore, webs]: the ore takes the free hand and the webs have nowhere", r1[0].Ok && !r1[1].Ok, Show(r1[0]) + " / " + Show(r1[1]));
        List<Thing> reordered = Planning.DragLast(two);
        List<Fill> r2 = seq.Run(reordered);
        Check("draggables last, [webs, ore]: both fit (webs in hand, ore dragged)", reordered[0].Def == Web && r2.All(x => x.Ok)
            && Is(r2[0], "slot:heldR", 5) && Is(r2[1], "slot:drag", 3), Show(r2[0]) + " / " + Show(r2[1]));
        Check("the model left the loadout it ran from alone", seq.Describe().Contains("right hand: empty") && seq.Describe().Contains("drag: empty"));

        Thing first = Make(Ore, 3);
        List<Thing> near = new List<Thing> { Make(Ore2, 3), Make(Ore3, 3), Make(Web, 5), Make(Ore, 2) };
        Choice ch = Planning.Choose(new Loadout(bryan), first, near, 8, t => null);
        Console.WriteLine("        picks: " + string.Join(", ", ch.Picks.Select(t => t.Label).ToArray()) + "; left: " + string.Join(", ", ch.Left.Select(kv => kv.Key.Label + " " + kv.Value).ToArray()));
        Check("Bryan's trip: first ore, the webs, then the draggables", ch.Picks.Select(t => t.Def).SequenceEqual(new[] { Ore, Web, Ore2, Ore }));
        Check("... the third kind of ore is left out: it would swap", ch.Left.Count == 1 && ch.Left[0].Key.Def == Ore3 && ch.Left[0].Value == "would-swap");
        Check("... and the whole trip fits as planned", ch.Fills.All(x => x.Ok && x.Why == null), string.Join(" / ", ch.Fills.Select(Show).ToArray()));
        Choice noRoom = Planning.Choose(new Loadout(bryan), first, near, 8, all => all.Any(c => c.Stack.Def == Web) ? "dest-full" : null);
        Check("nowhere to put the webs: they stay, with the reason", !noRoom.Picks.Any(t => t.Def == Web) && noRoom.Left.Any(kv => kv.Key.Def == Web && kv.Value == "dest-full"));
        Choice capped = Planning.Choose(new Loadout(bryan), first, near, 2, t => null);
        Check("a trip of at most 2: one extra", capped.Picks.Count == 2);
        Choice own = Planning.Choose(new Loadout(gunner), Make(Driver), new List<Thing> { Make(Ammo, 3) }, 8, t => null);
        Check("ammo that would join the hauler's own is not taken along", own.Picks.Count == 1 && own.Left.Count == 1 && own.Left[0].Value == "own-stack");

        Console.WriteLine("5. Against the game's own slot routines");
        bool standalone = Standalone();
        Check("game objects can be stood in for outside Unity", standalone);
        if (!standalone) return Finish();
        Thing order = Crew();
        Dictionary<Thing, CondOwner> gm = new Dictionary<Thing, CondOwner>();
        CondOwner gcrew = Game(order, gm);
        List<Slot> gameOrder = gcrew.compSlots.GetSlotsHeldFirst(false);
        Console.WriteLine("        a crew member's slots in the game's order: " + string.Join(" ", gameOrder.Select(s => s.strName).ToArray()));
        Check("the game's order (Slots.GetSlotsHeldFirst) is the model's", gameOrder.Select(s => s.strName).SequenceEqual(order.Bays.Select(x => x.Name)));
        Check("hold slots first: drag and back", gameOrder.Count >= 2 && gameOrder.Take(2).All(s => s.bHoldSlot) && gameOrder.Skip(2).All(s => !s.bHoldSlot));
        int armR = gameOrder.FindIndex(s => s.strName == "armUpperR"), armL = gameOrder.FindIndex(s => s.strName == "armUpperL");
        Console.WriteLine("        overflow reaches the " + (armR < armL ? "right" : "left") + " arm first (armUpperR at " + armR + ", armUpperL at " + armL + ")");
        List<Slot> deep = gcrew.GetSlots(true);
        Check("the game's deep slot list reaches both hands", deep.Any(s => s.strName == "heldL") && deep.Any(s => s.strName == "heldR"));

        int pairs = 0;
        List<string> wrong = new List<string>();
        Thing[] loadouts = { Bryan(out bryanPack), Crew(), cda, tools, helmet, full, dragger, gunner, tight, split };
        foreach (Thing lo in loadouts) NoFilters(lo);
        Thing[] probes = { Make(Ore, 3), Make(Ore, 1), Make(Ore2, 6), Make(Web, 5), Make(Web, 1), Make(Crowbar), Make(Ammo, 3), Make(Driver), Make(Helmet), Make(Pack), Make(Dolly) };
        foreach (Thing pr in probes) NoFilters(pr);
        foreach (Thing lo in loadouts)
        {
            Dictionary<Thing, CondOwner> map = new Dictionary<Thing, CondOwner>();
            Game(lo, map);
            foreach (Thing pr in probes)
            {
                CondOwner gp = Game(pr, map);
                foreach (Bay bay in AllBays(lo))
                {
                    Slot sl = SlotOf[bay];
                    if (!string.IsNullOrEmpty(SlotDefs[bay.Name].strCTAutoSlot)) continue;     // wound slots: their condition needs live conditions; never a pick-up's
                    pairs++;
                    int go = sl.OpenSpaces(gp, true), mo = Loadout.OpenSpaces(bay, pr);
                    if (go != mo) wrong.Add(bay.Name + "/" + pr.Label + " OpenSpaces game " + go + " model " + mo);
                    bool gf = sl.CanFit(gp, true, false, false, false), mf = Loadout.CanFit(bay, pr, false, 0);
                    if (gf != mf) wrong.Add(bay.Name + "/" + pr.Label + " CanFit game " + gf + " model " + mf);
                    bool gs = sl.CanFit(gp, true, false, true, false), ms = Loadout.CanFit(bay, pr, true, 0);
                    if (gs != ms) wrong.Add(bay.Name + "/" + pr.Label + " CanFit(stacks) game " + gs + " model " + ms);
                }
            }
        }
        Check("Slot.OpenSpaces and Slot.CanFit (with and without stacks), game and model agree on every slot of " + loadouts.Length + " loadouts for " + probes.Length + " things",
            wrong.Count == 0, wrong.Count == 0 ? pairs + " slot and thing pairs" : wrong.Count + " differ: " + string.Join("; ", wrong.Take(8).ToArray()));

        Console.WriteLine("6. Every kind of thing that can be carried");
        int kinds = 0, bareOk = 0, bryanOk = 0, dragOnly = 0, packOk = 0, gridDiff = 0;
        Dictionary<string, int> why = new Dictionary<string, int>();
        List<string> dragOnlyNames = new List<string>(), notBare = new List<string>(), noSwap = new List<string>(), errors = new List<string>();
        Thing sweepPack = Make(Pack);
        Loadout bareL = new Loadout(Crew());
        Thing dragging = Crew();
        Put(dragging, Make(Ore, 3), "drag");
        Loadout dragL = new Loadout(dragging);
        Loadout bryanL = new Loadout(Bryan(out bryanPack));
        foreach (string def in Cos.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            JsonCondOwner j = Cos[def];
            if (j == null || j.mapSlotEffects == null) continue;
            Thing t;
            try { t = Make(def, Math.Max(1, j.nStackLimit)); }
            catch (Exception e) { errors.Add(def + ": " + e.Message); continue; }
            bool hand = t.Keys.Contains("heldL") || t.Keys.Contains("heldR"), drag = t.Keys.Contains("drag");
            if (!hand && !drag) continue;
            kinds++;
            if (t.W * t.H != t.Space) gridDiff++;
            try
            {
                if (sweepPack.Pack.Allows(t)) packOk++;
                Fill fb = Take(bareL.Clone(), t);
                if (fb.Ok) bareOk++; else notBare.Add(def + " " + fb.Why);
                Fill fy = Take(bryanL.Clone(), t);
                if (fy.Ok) bryanOk++;
                string w = fy.Why ?? "ok";
                int n;
                why.TryGetValue(w, out n);
                why[w] = n + 1;
                if (drag && !hand)
                {
                    dragOnly++;
                    dragOnlyNames.Add(def);
                    Fill fd = Take(dragL.Clone(), t);
                    if (!fd.Swap && t.Def != Ore) noSwap.Add(def + " " + Show(fd));
                }
            }
            catch (Exception e) { errors.Add(def + ": " + e.GetType().Name + " " + e.Message); }
        }
        Console.WriteLine("        " + kinds + " kinds; " + bareOk + " fit a bare crew member; " + bryanOk + " fit Bryan as found (" + string.Join(", ", why.Select(kv => kv.Key + " " + kv.Value).ToArray()) + "); "
            + packOk + " pass the backpack's filter; " + gridDiff + " take a different grid size than their world size");
        Console.WriteLine("        " + dragOnly + " can only be dragged; the first: " + string.Join(", ", dragOnlyNames.Take(12).ToArray()));
        Check("the model runs over every kind without an error", errors.Count == 0, errors.Count == 0 ? null : string.Join("; ", errors.Take(5).ToArray()));
        Check("every kind with a hand key or a drag key fits a bare crew member", notBare.Count == 0, notBare.Count == 0 ? null : notBare.Count + ": " + string.Join("; ", notBare.Take(8).ToArray()));
        Check("every kind that can only be dragged would swap with ore already dragged", noSwap.Count == 0, noSwap.Count == 0 ? dragOnly + " kinds" : string.Join("; ", noSwap.Take(8).ToArray()));
        Miners(data);
        BagsFirst();
        Destinations();
        BryansOre();
        return Finish();
    }

    // ---- 7 ----

    private const string Drill = "ItmToolDrillMining01", Drill2 = "ItmToolDrillMining02", Ice = "ItmIce01";

    private static void Room(string name, Thing crew, Thing ore, string want)
    {
        string before = new Loadout(crew).Describe(), why = Unloading.NoRoom(new Loadout(crew), ore);
        Check(name, why == want && new Loadout(crew).Describe() == before, (why ?? "room") + "; " + before);
    }

    private static void Miners(string data)
    {
        Console.WriteLine("7. Miners and their ore");
        if (!Cos.ContainsKey(Drill)) { Console.WriteLine("  skip  this copy of the data has no mining items"); return; }
        Thing some = Make(Ore);

        // Bingham-12, the back taken, no pack: a drill in one hand.
        Thing m = Crew();
        Put(m, Make(Bingham), "shirt_out");
        Put(m, Make(Drill), "heldR");
        Room("EVA suit and drill: room for a first piece", m, some, null);
        Put(m, Make(Ore, 3), "heldL");
        Room("... ore in the other hand: room, in the drag slot", m, some, null);
        Put(m, Make(Ore2, 1), "drag");
        Room("... and another kind dragged: full, the next kind would knock it onto the rock", m, some, "would-swap");
        Check("... the drill is never what is put down: only pieces noted as mined are", Unloading.OnTop(new[] { "drill" }, new HashSet<string> { "a", "b" }) == 0);
        Fill same = Take(new Loadout(m).Clone(), Make(Ore, 1));
        Check("(more of the same kind would still have joined the stack in hand)", same.Ok && same.Places[0].Joined, Show(same));

        Thing bagged = Bryan(out Thing bag);
        Put(bagged, Make(Drill2), "heldR");
        Room("EVA suit, pack in one hand, drill in the other: room for one kind, dragged", bagged, some, null);
        Put(bagged, Make(Ore, 1), "drag");
        Room("... full with one stack dragged, however empty the pack: the game tries the drag slot before bags", bagged, some, "would-swap");
        Check("... the pack is empty and would take ore", new Loadout(bagged).Describe().Contains(": 16 of 16 free") && bag.Pack.Allows(some));

        Thing light = Crew();
        Put(light, Make(Pack), "back");
        Put(light, Make(Drill), "heldR");
        Put(light, Make(Ore, 6), "heldL");
        Room("no EVA suit, pack on the back, a hand full of ore: room, dragged", light, some, null);
        Put(light, Make(Ice, 1), "drag");
        Room("... and ice dragged: full", light, some, "would-swap");

        Thing dolly = Crew();
        Put(dolly, Make(Drill), "heldR");
        Put(dolly, Make(Ore, 6), "heldL");
        Thing cart = Put(dolly, Make(Dolly), "drag");
        bool takes = cart.Pack != null && cart.Pack.Allows(some);
        Room(takes ? "dragging a dolly that takes ore: room in it" : "dragging a dolly that refuses ore: full", dolly, some, takes ? null : "would-swap");

        Console.WriteLine("   When they set out");
        Func<int, Next, bool, bool, int, Unload> go = (mined, next, full, more, empties) => Unloading.Decide(true, mined, next, full, more, empties);
        Check("full, a mining job next: they go", go(3, Next.Mining, true, true, 0) == Unload.Full);
        Check("room for more, a mining job next: they mine", go(3, Next.Mining, false, true, 0) == Unload.No);
        Check("full, but none of it mined: they mine, as in the stock game", go(0, Next.Mining, true, true, 0) == Unload.No);
        Check("other work next and no mining left: they go first", go(1, Next.Other, false, false, 0) == Unload.RunOut);
        Check("other work next, mining still listed: not yet", go(1, Next.Other, true, true, 0) == Unload.No);
        Check("nothing to do and no mining left: they go", go(1, Next.Nothing, false, false, 0) == Unload.RunOut);
        Check("nothing found this time, mining jobs not yet tried: not yet, but not for ever",
            go(1, Next.Nothing, false, true, 1) == Unload.No && go(1, Next.Nothing, false, true, Unloading.Empties) == Unload.RunOut);
        Check("nothing mined, nothing to do: no trip", go(0, Next.Nothing, false, false, 9) == Unload.No);
        bool never = true, waits = true;
        foreach (Next next in Enum.GetValues(typeof(Next)))
            foreach (bool full in new[] { false, true })
                foreach (bool more in new[] { false, true })
                    for (int e = 0; e < 5; e++)
                    {
                        if (Unloading.Decide(false, 6, next, full, more, e) != Unload.No) never = false;
                        if ((next == Next.Urgent || next == Next.Waiting) && go(6, next, full, more, e) != Unload.No) waits = false;
                    }
        Check("auto-task or the setting off: never", never);
        Check("a job given by name, a fire, reloading, or the game still choosing: never before that", waits);

        Console.WriteLine("   Nowhere to put it");
        Patience p = new Patience();
        Check("not waiting before anything went wrong", !p.Waiting("bryan", 100f));
        Check("no haul zone: said the first time", p.Kept("bryan", "no-zone", 100f));
        Check("... left alone for a minute, then looked at again", p.Waiting("bryan", 101f) && p.Waiting("bryan", 159f) && !p.Waiting("bryan", 160f));
        Check("... still none: not said again, and another minute", !p.Kept("bryan", "no-zone", 160f) && p.Waiting("bryan", 200f));
        Check("a full zone is another reason: said once too", p.Kept("bryan", "dest-full", 230f) && !p.Kept("bryan", "dest-full", 300f));
        Check("someone else is told for themselves", !p.Waiting("ada", 301f) && p.Kept("ada", "dest-full", 301f));
        p.PutAway("bryan");
        Check("some put away since: said again if the zone fills again", p.Kept("bryan", "dest-full", 900f));
        Check("a clock that has gone back does not hold anyone up", !p.Waiting("bryan", 3f));
        Check("several stacks, several reasons: the nearest to working is given", Unloading.Worst("no-zone", "dest-full") == "dest-full" && Unloading.Worst("no-route", "dest-full") == "no-route" && Unloading.Worst("no-zone", "no-zone") == "no-zone");

        Console.WriteLine("   Which pieces");
        HashSet<string> noted = new HashSet<string> { "m1", "m2", "m3" };
        Check("a stack all mined goes down whole", Unloading.OnTop(new[] { "m1", "m2", "m3" }, noted) == 3);
        Check("mined pieces on top of one of their own: those come off, theirs stays", Unloading.OnTop(new[] { "own", "m1", "m2" }, noted) == 2);
        Check("their own on top: the stack stays with them", Unloading.OnTop(new[] { "m1", "m2", "own" }, noted) == 0);
        Check("their own in the middle: only what is above it", Unloading.OnTop(new[] { "m1", "own", "m2" }, noted) == 1);
        Check("a stack with nothing mined in it stays", Unloading.OnTop(new[] { "x", "y" }, noted) == 0);

        Console.WriteLine("   The game's mining data");
        Dictionary<string, JsonInteraction> ias = new Dictionary<string, JsonInteraction>();
        Dictionary<string, Loot> loots = new Dictionary<string, Loot>();
        Read(Path.Combine(data, "interactions"), ias);
        Read(Path.Combine(data, "loot"), loots);
        List<string> gives = new List<string>(), other = new List<string>();
        HashSet<string> pools = new HashSet<string>();
        foreach (JsonInteraction i in ias.Values)
            if (i != null && i.aLootItms != null)
                foreach (string l in i.aLootItms)
                {
                    if (l == null || !l.StartsWith("addus,", StringComparison.OrdinalIgnoreCase) || l.IndexOf("Mine", StringComparison.Ordinal) < 0) continue;
                    (i.strName.Contains("ACTMine") ? gives : other).Add(i.strName);
                    pools.Add(l.Split(',')[1]);
                }
        if (gives.Count == 0 || !pools.All(loots.ContainsKey)) { Console.WriteLine("  skip  this copy of the data has no mining actions"); return; }
        Check("every action that hands over ore is one the game's Mine tool would name", other.Count == 0, gives.Count + " actions, " + pools.Count + " sorts of deposit");
        HashSet<string> kinds = new HashSet<string>();
        foreach (string pool in pools) Kinds(pool, loots, kinds, 0);
        Check("all they hand over is a mineral or ice, for the hands or the drag slot, in the same order as the piece used to judge room",
            kinds.Count > 0 && kinds.All(k => Cos.ContainsKey(k) && (Has(Cos[k], "IsMineral") || Has(Cos[k], "IsIce")) && Make(k).Keys.SequenceEqual(some.Keys)),
            string.Join(" ", kinds.OrderBy(k => k, StringComparer.Ordinal).ToArray()));
        Check("no mining drill is either", new[] { Drill, Drill2 }.All(k => !Has(Cos[k], "IsMineral") && !Has(Cos[k], "IsIce")));
    }

    // ---- 8 ----

    private static Loadout Bagged(Thing crew) { return new Loadout(crew) { UseBags = true }; }

    private static void BagsFirst()
    {
        Console.WriteLine("8. Bags first (Hauling/UseBags)");
        Thing bag;
        Thing b = Bryan(out bag);
        Put(b, Make(Drill2), "heldR");
        string into = "in:" + bag.Id;
        Loadout l = Bagged(b).Clone();
        Fill f = l.Take(Make(Ore, 2).Tag(0));
        Check("a drill in one hand, the pack in the other: ore goes in the pack, not the drag slot", Is(f, into, 2) && f.Bag != null && f.Places[0].Name.EndsWith(" 0,0"), Show(f));
        f = l.Take(Make(Ore, 3).Tag(1));
        Check("... more of the same joins it", Is(f, into, 3) && f.Places[0].Joined && f.Joins.Contains(0), Show(f));
        f = l.Take(Make(Ore, 3).Tag(2));
        Check("... past a full stack of 6 the rest takes the next square", f.Ok && f.Places.Count == 2 && f.Places[0].Joined && f.Places[0].Count == 1 && f.Places[1].Count == 2 && f.Places.All(p => p.Key == into), Show(f));
        Thing big = Make(Dolly);
        f = l.Take(big.Tag(3));
        Check("a thing no bag takes still has the drag slot", Is(f, "slot:drag", 1) && f.Bags != null, Show(f) + " " + f.Bags);
        f = l.Clone().Take(Make(Dolly).Tag(4));
        Check("... and a second one would swap: refused, and the reason names the bag and the thing dragged",
            f.Why == "would-swap" && f.Limit.Contains("does not take it") && f.Limit.Contains("is being dragged"), f.Why + ": " + f.Limit);

        Thing stuffed = Bryan(out bag);
        Put(stuffed, Make(Drill2), "heldR");
        Put(stuffed, Make(Ore, 3), "drag");
        for (int i = 0; i < 16; i++) Stow(bag, Make(Driver));
        f = Bagged(stuffed).Take(Make(Ore2, 1).Tag(5));
        Check("pack full, something dragged: bag-full, with the squares counted", f.Swap && f.Why == "bag-full" && f.Limit.Contains("0 of 16 squares free"), f.Why + ": " + f.Limit);

        Thing shape = Bryan(out bag);
        Put(shape, Make(Drill2), "heldR");
        for (int i = 0; i < 16; i++) Stow(bag, Make(Driver));
        foreach (int[] free in new[] { new[] { 0, 0 }, new[] { 1, 1 }, new[] { 3, 2 } })
        {
            Thing out1 = bag.Pack.At.First(kv => kv.Value[0] == free[0] && kv.Value[1] == free[1]).Key;
            bag.Pack.Contents.Remove(out1);
            bag.Pack.At.Remove(out1);
            bag.Pack.Used[free[0], free[1]] = false;
        }
        f = Bagged(shape).Take(Make(Crowbar).Tag(0));
        Check("three single squares are no place for a two-square crowbar", f.Bag == null && !f.Ok && f.BagFull && f.Bags.Contains("3 of 16"), Show(f) + " " + f.Bags);
        f = Bagged(shape).Clone().Take(Make(Ore, 1).Tag(0));
        Check("... but ore takes one", Is(f, "in:" + bag.Id, 1), Show(f));

        Thing own = Bryan(out bag);
        Put(own, Make(Drill2), "heldR");
        Stow(bag, Make(Ore, 2));
        f = Bagged(own).Clone().Take(Make(Ore, 1).Tag(0));
        Check("ore of their own in the pack: a haul does not join it, it is dragged", Is(f, "slot:drag", 1) && f.Bags.Contains("of their own"), Show(f) + " " + f.Bags);
        f = Bagged(own).Clone().Take(Make(Ore, 1), true);
        Check("... ore being mined does", f.Bag != null && f.Ok && f.Places[0].Joined, Show(f));

        Thing guns = Crew();
        Put(guns, Make("ItmWeaponPistolEnergy01"), "heldL");
        Put(guns, Make(Drill2), "heldR");
        Check("a gun and a drill in hand are no bags, though both hold things", Bagged(guns).Bags().Count == 0);
        Thing suited = Crew();
        Put(suited, Make(Bingham), "shirt_out");
        Check("nor is a suit", Bagged(suited).Bags().Count == 0);
        Thing pair = Crew();
        Put(pair, Make("ItmToolBox01"), "heldL");
        Thing worn = Put(pair, Make(Pack), "back");
        Check("a worn backpack comes before a toolbox in hand", Bagged(pair).Bags().Count == 2 && Bagged(pair).Bags()[0] == worn);
        Check("with the setting off, the game's order alone", Is(new Loadout(b).Clone().Take(Make(Ore, 2).Tag(0)), "slot:drag", 2));

        // Miners: full only when the pack is.
        Thing miner = Bryan(out bag);
        Put(miner, Make(Drill2), "heldR");
        Put(miner, Make(Ore, 1), "drag");
        Check("a miner dragging ore with an empty pack has room for the next kind", Unloading.NoRoom(Bagged(miner), Make(Ore)) == null);
        for (int i = 0; i < 16; i++) Stow(bag, Make(Driver));
        Check("... and is full when the pack is", Unloading.NoRoom(Bagged(miner), Make(Ore)) == "bag-full");
    }

    // ---- 9 ----

    private static Ground Zone(string name, int tiles, Func<Thing, bool> takes, params KeyValuePair<string, int>[] piles)
    {
        Dictionary<string, List<Pile>> by = new Dictionary<string, List<Pile>>();
        foreach (KeyValuePair<string, int> p in piles)
        {
            if (!by.ContainsKey(p.Key)) by[p.Key] = new List<Pile>();
            by[p.Key].Add(new Pile { Id = name + p.Key + by[p.Key].Count, Room = Make(p.Key).Limit - p.Value });
        }
        return new Ground
        {
            Name = name, Tiles = Enumerable.Range(0, tiles).ToArray(), Takes = takes,
            Piles = x => by.ContainsKey(x.Def) ? by[x.Def].Where(p => p.Room > 0) : new Pile[0],
            Cells = (x, t) => x.W == 1 ? new List<int> { t } : t + 1 < tiles ? new List<int> { t, t + 1 } : null
        };
    }

    private static KeyValuePair<string, int> P(string def, int count) { return new KeyValuePair<string, int>(def, count); }

    private static void Destinations()
    {
        Console.WriteLine("9. Spots for several of a kind (Torch/Berths.cs)");
        string why;
        Ground g = Zone("z", 2, x => true, P(Ore, 4));
        Berths s = new Berths(new[] { g });
        Berth b1 = s.Find(Make(Ore), 1, out why), b2 = s.Find(Make(Ore), 1, out why), b3 = s.Find(Make(Ore), 1, out why);
        Check("a pile of 4: two more go onto it, the third to a tile", b1.Pile != null && b2.Pile == b1.Pile && b3.Pile == null && b3.Tile == 0);
        Berth b4 = s.Find(Make(Ore), 5, out why), b5 = s.Find(Make(Ore), 1, out why);
        Check("the tile takes up to a full stack, then the next tile", b4 == b3 && b3.Count == 6 && b5.Tile == 1);
        Berth b6 = s.Find(Make(Ore2), 1, out why);
        Check("another kind does not share a tile: full, and says so", b6 == null && why == "dest-full", why);
        s.Clear();
        Check("worked out afresh: all of it is free again", s.Find(Make(Ore), 2, out why).Pile != null && s.Find(Make(Ore2), 6, out why).Tile == 0);
        Berths none = new Berths(new[] { Zone("webs only", 3, x => x.Def == Web) });
        Check("no zone takes the kind: a reason of its own", none.Find(Make(Ore), 1, out why) == null && why == "no-zone", why);
        s.Clear();
        s.Find(Make(Ore), 1, out why).Shut = true;
        Berth other = s.Find(Make(Ore), 1, out why);
        Check("a pile nobody can walk to is not offered again", other != null && other.Pile == null);
        Berth wide = new Berths(new[] { Zone("w", 3, x => true) }).Find(new Thing { Def = "wide", W = 2 }, 1, out why);
        Check("a wide thing covers its tiles", wide != null && wide.Tile == 0);
    }

    // ---- 10 ----

    /// <summary>
    /// The ore on the rock on 22 December 2026, when every trip carried one thing: the haul jobs in the order the trace of trip
    /// 289c lists them, Bryan's pack as his save has it, and the ore stacks in the author's zone (a stockpile that is also a trade zone).
    /// </summary>
    private static void BryansOre()
    {
        Console.WriteLine("10. Bryan's trip of 22 December 2026");
        Dictionary<char, string> kind = new Dictionary<char, string> { { 'S', "ItmMineral04" }, { 'H', "ItmMineral11" }, { 'C', "ItmMineral03" }, { 'O', "ItmMineral02" }, { 'V', "ItmMineral79" }, { 'I', "ItmIce01" } };
        if (!kind.Values.All(Cos.ContainsKey) || !Cos.ContainsKey("ItmBackpack02")) { Console.WriteLine("  skip  this copy of the data has no such ore"); return; }
        const string lying = "H1 H1 C1 H1 C1 C1 H1 S1 S1 H1 H1 S1 H1 H1 H1 V1 H1 I1 V1 C3 S1 H2 C1 S1 S1 H1 H1 C1 C1 O1 O1 V1 C1 C1 C3";
        Thing first = Make(kind['S'], 1);
        List<Thing> near = lying.Split(' ').Select(x => Make(kind[x[0]], x[1] - '0')).ToList();
        Thing bryan = Crew();
        Put(bryan, Make(Bingham), "shirt_out");
        Thing drill = Put(bryan, Make(Drill2), "heldR"), pack = Put(bryan, Make("ItmBackpack02"), "heldL");
        // A textbook and a toothbrush, one square each, are stood in for by screwdrivers.
        foreach (string x in new[] { Driver + " 0 0", "ItmCanisterO2Small 1 0", Driver + " 2 0", "ItmToolLaserTorch01 3 0", "ItmToolGrinder02 0 1", "ItmDataCard01 3 2", "ItmWeaponPistolEnergy01 0 3", "ItmScrapClothClean 1 3" })
        {
            string[] p = x.Split(' ');
            Thing t = Make(p[0], p[0] == "ItmScrapClothClean" ? 10 : 1);
            int px = int.Parse(p[1]), py = int.Parse(p[2]);
            for (int i = px; i < px + t.W; i++) for (int j = py; j < py + t.H; j++) { if (pack.Pack.Used[i, j]) throw new Exception("overlap at " + x); pack.Pack.Used[i, j] = true; }
            pack.Pack.Contents.Add(t);
            pack.Pack.At[t] = new[] { px, py };
            t.Parent = pack;
        }
        string was = new Loadout(bryan).Describe();
        Check("Bryan as the trace has him: drill, pack with 6 of 16 squares free, nothing dragged",
            was.Contains(pack.Name + ": 6 of 16 free") && was.Contains("right hand: " + drill.Name) && was.Contains("drag: empty"), was);

        Func<bool, Berths> zone = trade => new Berths(trade ? new[] { Zone("ship trade", 40, x => true, P(kind['S'], 1), P(kind['S'], 2), P(kind['S'], 3), P(kind['O'], 4), P(kind['H'], 2), P(kind['I'], 5), P(kind['C'], 2), P(kind['V'], 1)) } : new Ground[0]);
        Func<Berths, Func<IList<Carried>, string>> place = b => stacks =>
        {
            b.Clear();
            string why;
            foreach (Carried c in stacks) if (b.Find(c.Stack, c.Count, out why) == null && (c.Loads.Count > 1 || !c.Loads.ContainsKey(0))) return why;
            return null;
        };
        Choice old = Planning.Choose(new Loadout(bryan), first, near, 8, place(zone(false)));
        Check("0.5.4 (no bags, a trade zone not counted): one thing, as in the trace", old.Picks.Count == 1, old.Picks.Count + " thing, " + old.Picks.Sum(t => t.Count) + " piece; "
            + string.Join(", ", old.Left.GroupBy(kv => kv.Value).Select(x => x.Key + " " + x.Count()).ToArray()));
        Choice half = Planning.Choose(new Loadout(bryan), first, near, 8, place(zone(true)));
        Console.WriteLine("        the zone put right, without bags: " + half.Picks.Count + " things, " + half.Picks.Sum(t => t.Count) + " pieces");
        Choice c1 = Planning.Choose(Bagged(bryan), first, near, 8, place(zone(true)));
        int pieces = c1.Picks.Sum(t => t.Count);
        Console.WriteLine("        now: " + string.Join(", ", c1.Stacks.Select(x => x.Stack.Name + " x" + x.Count + " (" + (x.Stack.In != null ? Loadout.Where(x.Stack.In) : "pack") + ")").ToArray()));
        Console.WriteLine("        left: " + string.Join(", ", c1.Left.Select(kv => kv.Key.Label + " " + kv.Value + (c1.Limits.ContainsKey(kv.Key) ? " [" + c1.Limits[kv.Key] + "]" : "")).ToArray()));
        Check("now: the same scene, one trip", c1.Picks.Count > 25, c1.Picks.Count + " of " + (near.Count + 1) + " things, " + pieces + " of " + (near.Sum(t => t.Count) + 1) + " pieces, " + Math.Round(c1.Picks.Sum(t => t.Mass)) + " kg");
        Check("... nothing swapped out, nothing left over, nothing in with his own things", c1.Fills.All(f => f.Ok && !f.Swap && !f.Own));
        Loadout after;
        Bagged(bryan).Run(c1.Picks, out after);
        string now = after.Describe();
        Check("... the drill and the pack stay in his hands, and his own things in the pack", now.Contains("right hand: " + drill.Name) && now.Contains("left hand: " + pack.Name)
            && pack.Pack.Contents.All(t => after.Bags()[0].Pack.Contents.Any(o => o.Id == t.Id && o.Count == t.Count)), now);
        Check("... no stack over its limit, and every piece accounted for", c1.Stacks.All(x => x.Count <= x.Stack.Limit) && c1.Stacks.Sum(x => x.Count) == pieces);
        Check("... every piece in the pack is on a real square of its own stack", after.Bags()[0].Pack.Contents.GroupBy(t => after.Bags()[0].Pack.At[t][0] + "," + after.Bags()[0].Pack.At[t][1]).All(x => x.Count() == 1));
        Choice weight = Planning.Choose(Bagged(bryan), first, near, 8, place(zone(true)), 55);
        Check("under gravity, with 55 kg to spare: stops at the weight", weight.Picks.Sum(t => t.Mass) <= 55 && weight.Picks.Count > 1 && weight.Left.Any(kv => kv.Value == "too-heavy"), weight.Picks.Sum(t => t.Mass) + " kg");
        Choice none = Planning.Choose(Bagged(bryan), first, near, 8, place(zone(true)), 0);
        Check("... and with none to spare the job they were given goes alone", none.Picks.Count == 1);
        Choice two = Planning.Choose(Bagged(bryan), first, near, 2, place(zone(true)));
        Check("Load at 2: two stacks, however many pieces", two.Stacks.Count == 2 && two.Picks.Count > 2 && two.Left.Any(kv => kv.Value == "trip-full"), two.Picks.Count + " things");
    }

    /// <summary>The kinds of thing a loot table can give.</summary>
    private static void Kinds(string loot, Dictionary<string, Loot> loots, HashSet<string> into, int depth)
    {
        Loot l;
        if (depth > 8 || !loots.TryGetValue(loot, out l) || l == null) return;
        foreach (string part in (l.aCOs ?? new string[0]).SelectMany(x => x.Split('|'))) into.Add(part.Split('=')[0]);
        foreach (string part in (l.aLoots ?? new string[0]).SelectMany(x => x.Split('|'))) Kinds(part.Split('=')[0], loots, into, depth + 1);
    }

    private static int Finish()
    {
        Console.WriteLine(failed == 0 ? "All " + passed + " haul checks passed." : failed + " of " + (passed + failed) + " haul checks FAILED.");
        return failed == 0 ? 0 : 1;
    }
}
