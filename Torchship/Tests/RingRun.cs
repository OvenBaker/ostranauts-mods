// The ring reactor on a deck and running: Torchship's own code as built, hooked by the real Harmony into the game's own reactor
// routine (FusionIC.Run), its own fit check (Item.CheckFit) and its own sharing out of power (Powered.GatherPower). Stood in for: the ship and its things are bare
// objects made from the parts' definitions, placed on a small deck kept here; conditions are added and taken off by the few lines
// below in place of CondOwner's, which wants a screen; a change of form or a reload is done here the way the game does it, by a new thing given the
// lasting conditions and the panel settings of the old. The room is a tank of air with nothing leaving it but what a scene says; how Ad Aspera
// shares heat between air and walls is not tried here. Run by tools/torchship-tests.sh.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using BepInEx.Logging;
using HarmonyLib;
using Torchship;
using UnityEngine;

internal static class RingRun
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Stem = "ItmTsRing";
    private static int passed, failed, looks, ids, sounds, resets, lines;
    private static Assembly torch;
    private static Type ring, drive, skip;

    private static void Check(string what, bool ok, string why = null)
    {
        if (ok) passed++; else failed++;
        Console.WriteLine((ok ? "  pass  " : "  FAIL  ") + what + (ok || why == null ? "" : ": " + why));
    }
    private static bool Near(double a, double b, double by) { return Math.Abs(a - b) <= by; }

    // ---------------------------------------------------------------- the ship

    private static readonly List<CondOwner> Aboard = new List<CondOwner>();
    private static readonly Dictionary<CondOwner, FusionIC> Cores = new Dictionary<CondOwner, FusionIC>();
    private static readonly Dictionary<string, HashSet<string>> Deck = new Dictionary<string, HashSet<string>>();       // the marks on each tile
    private static Ship ship;
    private static Condowner.Utils.Clock clock;
    private static double now, thrust, mass, warmed;
    private static readonly List<string> Told = new List<string>();
    private static Room room;
    private static CondOwner air;
    private const double RoomJ = 2.33e6;           // J a degree

    private static string Key(double x, double y) { return Math.Round(x) + "," + Math.Round(y); }
    private static bool Meets(CondOwner co, CondTrigger ct) { return ct == null || (ct.aReqs ?? new string[0]).All(co.mapConds.ContainsKey) && !(ct.aForbids ?? new string[0]).Any(co.mapConds.ContainsKey); }
    private static JsonItemDef Laid(CondOwner co) { return DataHandler.dictItemDefs[DataHandler.dictCOs[co.strCODef].strItemDef]; }
    private static readonly Dictionary<CondOwner, int> Quarter = new Dictionary<CondOwner, int>();       // turns clockwise

    /// <summary>Whether a thing covers this place, by its own footprint: what the game's look straight down through the deck finds.</summary>
    private static bool Covers(CondOwner co, Vector2 at)
    {
        JsonItemDef it = Laid(co);
        int w = it.nCols, h = it.aSocketAdds.Length / it.nCols;
        if (Quarter[co] % 2 == 1) { int t = w; w = h; h = t; }
        return Math.Abs(at.x - co.tf.position.x) < w / 2.0 && Math.Abs(at.y - co.tf.position.y) < h / 2.0;
    }
    private static class Stubs
    {
        internal static bool Here(Vector2 __0, CondTrigger __1, List<CondOwner> __4) { looks++; __4.AddRange(Aboard.Where(c => Meets(c, __1) && Covers(c, __0))); return false; }
        internal static bool Ours(ref bool __result) { __result = true; return false; }
        internal static bool Tanks(CondTrigger __0, string __1, ref List<CondOwner> __result) { __result = Aboard.Where(c => c.strCODef == __1 && Meets(c, __0)).ToList(); return false; }
        internal static bool Things(CondTrigger __0, ref List<CondOwner> __result) { looks++; __result = Aboard.Where(c => Meets(c, __0)).ToList(); return false; }
        internal static bool TheRoom(ref Room __result) { __result = room; return false; }
        internal static bool Holds(ref double air, ref double walls) { air = RoomJ; walls = 0.0; return false; }
        internal static bool Warms(double joules, double seconds) { warmed += joules; Set(RingRun.air, "StatGasTemp", Get(RingRun.air, "StatGasTemp") + joules / RoomJ); return false; }
        internal static bool Unchanged(ref int __result) { __result = parts; return false; }
        internal static bool Reads(CondOwner __0, ref AdAspera.Radiators.Work __1, ref bool __result)
        {
            __1 = new AdAspera.Radiators.Work(); __result = __0.strCODef == Cooler;
            if (__result) { __1.Cooling = cooling; __1.Electric = cooling / 4.0; }
            return false;
        }
        internal static bool Sounds() { sounds++; return false; }
        internal static bool Silent() { sounds = 0; return false; }
        internal static bool Resets() { resets++; return false; }
        internal static bool Lines() { lines++; return false; }
        internal static bool Push(double __0) { thrust = __0; return false; }
        internal static bool Weighs(ref double __result) { __result = mass; return false; }
        internal static bool Skip() { return false; }
        // Pockets: what is in each, and the game's change of form as far as what is in the lot goes: the first one's things are carried over, and the rest go with their sections.
        internal static bool Inside(Container __instance, ref List<CondOwner> __result) { __result = new List<CondOwner>(Pocket[__instance]); return false; }
        internal static bool Visits(Container __instance, CondOwnerVisitor __0) { foreach (CondOwner co in Pocket[__instance]) __0.Visit(co); return false; }
        internal static bool Leaves(CondOwner __instance) { foreach (List<CondOwner> l in Pocket.Values) l.Remove(__instance); __instance.objCOParent = null; return false; }
        internal static bool Goes(CondOwner __instance, CondOwner __0, ref CondOwner __result)
        {
            List<CondOwner> l = Pocket[__instance.objContainer];
            if (l.Count >= 2) __result = __0; else { l.Add(__0); __0.objCOParent = __instance; __instance.HasSubCOs = true; }
            return false;
        }
        internal static bool Drops(CondOwner __0) { OnDeck.Add(__0); return false; }
        internal static bool Switches(CondOwner __instance, CondOwner __0)
        {
            foreach (CondOwner section in __instance.aLot) foreach (CondOwner co in Pocket[section.objContainer]) if (section == __instance.aLot[0]) Pocket[__0.objContainer].Add(co); else co.bDestroyed = true;
            return false;
        }
        internal static bool Nothing(ref Interaction __result) { __result = null; return false; }
        internal static bool First(ref CondOwner __result) { __result = Aboard.FirstOrDefault(Cores.ContainsKey); return false; }
        internal static bool Adds(CondOwner __instance, string __0, double __1)
        {
            if (__1 == 0.0 || double.IsNaN(__1)) return false;
            Condition c;
            if (!__instance.mapConds.TryGetValue(__0, out c)) __instance.mapConds[__0] = c = Cond(__0, 0.0);
            c.fCount = Math.Max(0.0, c.fCount + __1);
            if (c.fCount <= 0.0) __instance.mapConds.Remove(__0);
            return false;
        }
        internal static bool NotSo(ref bool __result) { __result = false; return false; }
        internal static FusionIC CoreIn(Component c) { FusionIC f; return Cores.TryGetValue((CondOwner)c, out f) ? f : null; }
        internal static Powered NoPower(Component c) { return null; }
        /// <summary>The engine finds a thing's parts for it; here they are looked up.</summary>
        internal static IEnumerable<CodeInstruction> Parts(IEnumerable<CodeInstruction> code)
        {
            foreach (CodeInstruction i in code)
            {
                MethodInfo m = i.operand as MethodInfo;
                if (m != null && m.Name == "GetComponent" && m.IsGenericMethod)
                {
                    Type t = m.GetGenericArguments()[0];
                    MethodInfo mine = typeof(Stubs).GetMethod(t == typeof(FusionIC) ? "CoreIn" : "NoPower", Any);
                    yield return new CodeInstruction(OpCodes.Call, mine) { labels = i.labels };
                }
                else yield return i;
            }
        }
        // For the fit check: the deck's tiles by the marks on them.
        internal static bool TileAt(float __0, float __1, ref Tile __result) { __result = TileOf(Key(__0, __1)); return false; }
        internal static bool Marked(CondTrigger __instance, CondOwner __0, ref bool __result) { __result = Meets(__0, __instance); return false; }
    }
    private static readonly Dictionary<Container, List<CondOwner>> Pocket = new Dictionary<Container, List<CondOwner>>();
    private static readonly List<CondOwner> OnDeck = new List<CondOwner>();

    private static CondOwner WithPocket(string kind)
    {
        CondOwner co = Place(kind, 300, 300);
        co.objContainer = WatchTests.Alive<Container>(); Pocket[co.objContainer] = new List<CondOwner>(); WatchTests.Set(co, "temp_vHash", new CondOwnerVisitorAddToHashSet());
        return co;
    }

    /// <summary>Four packed sections made into a ring, with books in the pockets of any of them.</summary>
    private static void Pockets()
    {
        Console.WriteLine("The pocket");
        MethodInfo change = typeof(CondOwner).GetMethod("ModeSwitch", Any), seen = torch.GetType("Torchship.RingManualView", true).GetMethod("InPocket", Any);
        foreach (int holder in new[] { 0, 3 })
        {
            Build(); OnDeck.Clear();
            CondOwner built = WatchTests.Alive<CondOwner>(), book = Place("ItmTsRingManual", 300, 300);
            built.strCODef = "Placeholder"; built.aLot = new Ostranauts.Core.Models.TrackingCollection<CondOwner>(any => { });
            for (int i = 0; i < 4; i++) built.aLot.Add(WithPocket(Stem + "Loose"));
            Pocket[built.aLot[holder].objContainer].Add(book); book.objCOParent = built.aLot[holder];
            CondOwner made = WithPocket(Stem + "Off");
            change.Invoke(built, new object[] { made, Vector3.zero });
            Check("the manual in the " + (holder == 0 ? "first" : "last") + " of four sections is in the ring's pocket when it is built, once, unharmed, and the panels see it",
                (bool)seen.Invoke(null, new object[] { made }) && Pocket[made.objContainer].Single() == book && !book.bDestroyed && OnDeck.Count == 0, Pocket[made.objContainer].Count + " in, " + OnDeck.Count + " on the deck");
        }
        CondOwner four = WatchTests.Alive<CondOwner>(), ringed = WithPocket(Stem + "Off");
        OnDeck.Clear(); four.strCODef = "Placeholder"; four.aLot = new Ostranauts.Core.Models.TrackingCollection<CondOwner>(any => { });
        List<CondOwner> books = new List<CondOwner>();
        for (int i = 0; i < 4; i++) { CondOwner s = WithPocket(Stem + "Loose"), b = Place("ItmTsRingManual", 300, 300); four.aLot.Add(s); Pocket[s.objContainer].Add(b); b.objCOParent = s; books.Add(b); }
        change.Invoke(four, new object[] { ringed, Vector3.zero });
        Check("with a book in each, two are in the pocket and two on the deck: none lost and none twice", Pocket[ringed.objContainer].Count == 2 && OnDeck.Count == 2 && Pocket[ringed.objContainer].Concat(OnDeck).OrderBy(b => books.IndexOf(b)).SequenceEqual(books) && books.All(b => !b.bDestroyed),
            Pocket[ringed.objContainer].Count + " in, " + OnDeck.Count + " on the deck");
        Check("without it the panels see none", !(bool)seen.Invoke(null, new object[] { WithPocket(Stem + "Off") }));
    }

    private const string Cooler = "ItmCooler01On";
    private static double cooling;
    private static int parts;

    private static Condition Cond(string name, double amount)
    {
        Condition c = (Condition)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Condition));
        c.strName = name; c.fCount = amount; c.fClampMax = float.MaxValue;
        JsonCond def;
        if (DataHandler.dictConds.TryGetValue(name, out def)) c.bPersists = def.bPersists;
        return c;
    }

    // Tiles count from the top left, x to the right and y down, as the drawing has them; the ship's own y runs up.
    private static CondOwner Place(string kind, double x, double y, int quarter = 0)
    {
        CondOwner co = EquipmentTests.Live(kind, "r" + ++ids);
        co.mapConds.Remove("StatDamage"); co.mapConds.Remove("IsOverrideOn");
        co.tf = WatchTests.Alive<Transform>();
        co.tf.position = new Vector3((float)x, (float)y, 0f);
        co.tf.rotation = new Quaternion(0f, 0f, (float)Math.Sin(-quarter * Math.PI / 4), (float)Math.Cos(-quarter * Math.PI / 4));
        WatchTests.Set(co, "_objShip", ship); WatchTests.Set(co, "bTriedGettingItemRef", true);
        co.Clock = clock;
        co.mapPoints = new Dictionary<string, Vector2>();
        foreach (string p in DataHandler.dictCOs[kind].mapPoints ?? new string[0]) { string[] s = p.Split(','); co.mapPoints[s[0]] = new Vector2(float.Parse(s[1]), float.Parse(s[2])); }
        Quarter[co] = ((quarter % 4) + 4) % 4;
        Aboard.Add(co);
        ship.bCheckFusion = true;
        return co;
    }
    private static void Take(CondOwner co) { co.bDestroyed = true; Aboard.Remove(co); ship.bCheckFusion = true; }
    private static CondOwner core, meter, battery;
    private static readonly CondOwner[] Pumps = new CondOwner[2], Banks = new CondOwner[2], Chillers = new CondOwner[4];
    private static int heading;

    /// <summary>A place by its distance from the ring's middle as drawn, y up, on a ring facing any of four ways.</summary>
    private static Vector2 At(double x, double y)
    {
        double a = -heading * Math.PI / 2;
        Vector2 m = Middle;
        return new Vector2((float)Math.Round(m.x + Math.Cos(a) * x - Math.Sin(a) * y, 3), (float)Math.Round(m.y + Math.Sin(a) * x + Math.Cos(a) * y, 3));
    }
    private static Vector2 Middle { get { return heading % 2 == 0 ? new Vector2(100f, 100.5f) : new Vector2(100.5f, 100f); } }
    /// <summary>The middle of something on the drawing (13 by 10, from the top left) that covers this much of it.</summary>
    private static Vector2 Drawn(double col, double row, double w = 1, double h = 1) { return At(col + (w - 1) / 2.0 - 6.0, 4.5 - row - (h - 1) / 2.0); }
    private static CondOwner Put(string kind, double col, double row, double w, double h, int turn = 0) { Vector2 v = Drawn(col, row, w, h); return Place(kind, v.x, v.y, heading + turn); }

    private static void Build(int quarter = 0, double tons = 180.0, double kWh = 405.0)
    {
        if (core != null) core.bDestroyed = true;
        Aboard.Clear(); Cores.Clear(); Quarter.Clear(); Told.Clear(); parts++;
        heading = quarter; now += 1e5; Time(0); thrust = warmed = cooling = 0.0; mass = tons * 1000.0; sounds = resets = lines = 0;
        ship = (Ship)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Ship));
        ship.strRegID = "TEST-" + ++ids;
        WatchTests.Set(ship, "nLoadState", Ship.Loaded.Full);
        WatchTests.Set(ship, "<objSS>k__BackingField", System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(ShipSitu)));
        room = (Room)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Room));
        air = WatchTests.Alive<CondOwner>(); air.mapConds = new Dictionary<string, Condition>(); WatchTests.Set(air, "_strID", "air" + ++ids);
        Set(air, "StatGasPressure", 101.3); Set(air, "StatGasTemp", 293.15);
        GasContainer gas = WatchTests.Alive<GasContainer>(); gas.mapGasMols1 = new Dictionary<string, double>();
        WatchTests.Set(air, "_gasContainerComponentReference", gas); WatchTests.Set(room, "coRoom", air);
        core = Put(Stem + "Off", 0, 0, 13, 10);
        Wake(core, new Dictionary<string, string>());
        for (int i = 0; i < 2; i++) { Pumps[i] = Put(Stem + "Pump", i == 0 ? -1 : 12, 0, 2, 2); Banks[i] = Put(Stem + "Bank", i == 0 ? -1 : 12, 6, 2, 5); }
        meter = Put(Stem + "Meter", 1, 9, 4, 2);
        int[][] plugs = { new[] { 1, 2 }, new[] { 1, 4 }, new[] { 11, 3 }, new[] { 11, 5 } };
        for (int i = 0; i < 4; i++) Chillers[i] = Put("ItmFusionCryoPump01", plugs[i][0], plugs[i][1], 1, 1);
        Set(Place("ItmCanisterLH02", 210, 200), "StatLiqD2O", 20000.0);
        Set(Place("ItmTsDeuteriumTank", 215, 200), "StatLiqTsDeuterium", 5000.0); Set(Place("ItmCanisterLHe02", 220, 200), "StatSolidHe3", 8000.0);
        battery = Place("ItmBattery02", 230, 200);
        Powered p = WatchTests.Alive<Powered>(); p.co = battery; WatchTests.Set(p, "fMaxStored", 405.0); WatchTests.Set(battery, "pwr", p);
        Set(battery, "IsPowerStorage", 1.0); Set(battery, "StatPower", kWh);
        Turn(); Turn(0.27); Set(battery, "StatPower", kWh);
    }
    private static CondOwner Tank(string kind) { return Aboard.Single(c => c.strCODef == kind); }

    /// <summary>Gives a ring its reactor routine, fresh, as when the game has just made it.</summary>
    private static void Wake(CondOwner co, Dictionary<string, string> panel)
    {
        FusionIC f = WatchTests.Alive<FusionIC>();
        WatchTests.Set(f, "co", co);
        WatchTests.Set(f, "fReactantD", -1.0); WatchTests.Set(f, "fReactantHe3", -1.0);
        WatchTests.Set(f, "aeAlarm", WatchTests.Alive<AudioEmitter>());
        Powered p = WatchTests.Alive<Powered>();
        p.co = co;
        DataHandler.dictPowerInfo.TryGetValue(DataHandler.dictCOs[co.strCODef].jsonPI ?? "", out p.jsonPI);
        WatchTests.Set(co, "pwr", p);
        co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>> { { "Panel A", panel } };
        co.mapInfo = new Dictionary<string, string>();
        foreach (string k in new[] { "knobRatio", "slidCycle" }) if (!panel.ContainsKey(k)) panel[k] = "0";
        Cores[co] = f;
        typeof(FusionIC).GetMethod("Init", Any).Invoke(f, null);
    }
    /// <summary>The same ring in another form, or read back from a save: a new thing, with the conditions that last and the panel's settings.</summary>
    private static void Become(string form)
    {
        CondOwner was = core;
        ring.GetMethod("Keep", Any).Invoke(null, new object[] { was });           // what the hooks on saving and on a change of form call
        Dictionary<string, string> panel = new Dictionary<string, string>(was.mapGUIPropMaps["Panel A"]);
        Aboard.Remove(was); Cores.Remove(was); was.bDestroyed = true;
        core = Put(Stem + form, 0, 0, 13, 10);
        foreach (var c in was.mapConds) if (c.Value.bPersists && !core.mapConds.ContainsKey(c.Key)) core.mapConds[c.Key] = Cond(c.Key, c.Value.fCount);
        Wake(core, panel);
    }

    private static double Get(CondOwner co, string cond) { Condition c; return co.mapConds.TryGetValue(cond, out c) ? c.fCount : 0.0; }
    private static void Set(CondOwner co, string cond, double v) { co.mapConds.Remove(cond); if (v > 0.0) co.mapConds[cond] = Cond(cond, v); }
    private static void Time(double seconds) { now += seconds; StarSystem.fEpoch = now; WatchTests.Set(clock, "_epochAtAnchor", now); }
    private static readonly MethodInfo Runs = typeof(FusionIC).GetMethod("Run", Any);
    private static void Turn(double seconds = 0.27)
    {
        Time(seconds); realtime += 3f;
        Runs.Invoke(Cores[core], new object[] { seconds });
        ring.GetMethod("Tick", Any).Invoke(null, null);
        drive.GetMethod("Sweep", Any).Invoke(null, null);         // every frame, in the game: thrust the reactor no longer gives is eased off, never cut dead
    }
    private static void Pass(double seconds, double step = 0.27) { for (double t = 0; t < seconds - 1e-6; t += step) Turn(Math.Min(step, seconds - t)); }
    private static float realtime = 100f;

    private static string Panel(string key) { string v; return core.mapGUIPropMaps["Panel A"].TryGetValue(key, out v) ? v : null; }
    private static void Panel(string key, string v) { core.mapGUIPropMaps["Panel A"][key] = v; }
    private static RingState State { get { return (RingState)ring.GetMethod("StateOf", Any).Invoke(null, new object[] { core }); } }
    private static bool Lever(double v) { return (bool)ring.GetMethod("SetLever", Any).Invoke(null, new object[] { core, v }); }
    private static double kWh { get { return Get(battery, "StatPower"); } }
    private static double Kg(string tank, string what) { return Get(Tank(tank), what); }
    private static double He { get { return Kg("ItmCanisterLHe02", "StatSolidHe3"); } }
    private static double D { get { return Kg("ItmTsDeuteriumTank", "StatLiqTsDeuterium"); } }

    /// <summary>A repeatable run of chances for the field.</summary>
    private static void Dice(int seed) { System.Random r = new System.Random(seed); State.Random = r.NextDouble; }

    private static void Cold()
    {
        Turn();
        RingState s = State;
        RingModel.ToggleVacuum(s); for (int i = 0; i < 2; i++) RingModel.TogglePump(s, i); RingModel.ToggleFuel(s);
        Pass(1500, 1);
        for (int i = 0; i < 4; i++) RingModel.ToggleChiller(s, i);
        Pass(1500, 1);
    }
    private static void Raise() { RingModel.SetField(State, 1.0); for (int i = 0; i < 7000 && !RingModel.Stable(State); i++) Turn(1.0); }
    private static void StartUp() { Cold(); Dice(4); Raise(); RingModel.Light(State); Turn(); Turn(); Set(air, "StatGasTemp", 293.15); }

    private static readonly Dictionary<string, Tile> Tiles = new Dictionary<string, Tile>();
    private static Tile TileOf(string key)
    {
        HashSet<string> marks;
        if (!Deck.TryGetValue(key, out marks)) return null;
        Tile t;
        if (!Tiles.TryGetValue(key, out t))
        {
            Tiles[key] = t = WatchTests.Alive<Tile>();
            t.coProps = WatchTests.Alive<CondOwner>();
            t.aConnectedPowerCOs = new List<Powered>();
        }
        t.aConnectedPowerCOs.Clear();
        if (battery != null) t.aConnectedPowerCOs.Add(battery.Pwr);
        t.coProps.mapConds = marks.ToDictionary(m => m, m => Cond(m, 1.0));
        return t;
    }
    /// <summary>A part ready to be put down, turned this many quarters clockwise by the game's own turning of its tile lists.</summary>
    private static Item Held(string kind, int quarter)
    {
        JsonItemDef d = DataHandler.dictItemDefs[DataHandler.dictCOs[kind].strItemDef];
        Item it = WatchTests.Alive<Item>();
        int w = d.nCols, h = d.aSocketAdds.Length / d.nCols;
        Func<string[], List<Loot>> lists = names => names.Select(n => DataHandler.GetLoot(n)).ToList();
        it.aSocketAdds = lists(d.aSocketAdds); it.aSocketReqs = lists(d.aSocketReqs); it.aSocketForbids = lists(d.aSocketForbids);
        for (int i = 0; i < ((quarter % 4) + 4) % 4; i++)
        {
            it.aSocketReqs = TileUtils.RotateTilesCW(it.aSocketReqs, w + 2); it.aSocketForbids = TileUtils.RotateTilesCW(it.aSocketForbids, w + 2); it.aSocketAdds = TileUtils.RotateTilesCW(it.aSocketAdds, w);
            int t = w; w = h; h = t;
        }
        it.nWidthInTiles = w; it.nHeightInTiles = h;
        return it;
    }
    private static bool Fits(Item it, Vector2 middle) { return it.CheckFit(new Vector3(middle.x, middle.y, 0f), ship); }
    private static void Lay(Item it, Vector2 middle)
    {
        for (int y = 0; y < it.nHeightInTiles; y++)
            for (int x = 0; x < it.nWidthInTiles; x++)
                Deck[Key(middle.x - (it.nWidthInTiles - 1) / 2.0 + x, middle.y + (it.nHeightInTiles - 1) / 2.0 - y)].UnionWith(it.aSocketAdds[y * it.nWidthInTiles + x].GetLootNames());
    }

    private static void NewDeck()
    {
        Deck.Clear(); Tiles.Clear();
        for (int x = 40; x <= 160; x++) for (int y = 40; y <= 160; y++) Deck[Key(x, y)] = new HashSet<string> { "IsFloor", "IsFloorSealed" };
    }
    private static void Fitting()
    {
        Console.WriteLine("Putting it together, by the game's own fit check");
        ship = (Ship)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Ship));
        WatchTests.Set(ship, "aDocksys", new List<CondOwner>());
        var places = new[] {
            new { Kind = "Pump", W = 2, H = 2, At = new[] { new[] { -1, 0 }, new[] { 12, 0 } } },
            new { Kind = "Bank", W = 2, H = 5, At = new[] { new[] { -1, 6 }, new[] { 12, 6 } } },
            new { Kind = "Meter", W = 4, H = 2, At = new[] { new[] { 1, 9 } } } };
        int[][] plugs = { new[] { 1, 2 }, new[] { 1, 4 }, new[] { 11, 3 }, new[] { 11, 5 } };
        for (int q = 0; q < 4; q++)
        {
            heading = q; NewDeck(); Aboard.Clear();
            Item whole = Held(Stem + "Off", q);
            bool floor = Fits(whole, Middle);
            Vector2 well = Drawn(6, 8);
            Deck[Key(well.x, well.y)].Clear();
            Check("turned " + 90 * q + ": the ring wants the one opening under its grating, and a whole deck everywhere else", !floor && Fits(whole, Middle));
            Lay(whole, Middle);
            Check("  it is the hull there, and the ship's own floor in the middle is left bare", Deck[Key(well.x, well.y)].Contains("IsFloorSealed") && !Deck[Key(Drawn(6, 5).x, Drawn(6, 5).y)].Contains("IsFixture") && !Fits(whole, Middle));
            Check("  no pump, bank or metering block goes anywhere on a ship without a ring", places.All(p => Everywhere(Stem + p.Kind).Count == 0));
            core = Place(Stem + "Off", Middle.x, Middle.y, q);
            foreach (var p in places)
            {
                var want = p.At.Select(a => { Vector2 v = Drawn(a[0], a[1], p.W, p.H); return Spot(v, q); }).OrderBy(x => x, StringComparer.Ordinal).ToList();
                var got = Everywhere(Stem + p.Kind);
                Check("  a " + p.Kind.ToLowerInvariant() + " goes at its " + want.Count + " place" + (want.Count > 1 ? "s, one on either side," : "") + " facing as the ring faces, and nowhere else at any turn", want.SequenceEqual(got), string.Join(" ", got.Take(5).ToArray()) + " for " + string.Join(" ", want.ToArray()));
            }
            // Stock cryo pumps on the plugs.
            HashSet<string> sockets = new HashSet<string>(plugs.Select(a => { Vector2 v = Drawn(a[0], a[1]); return Key(v.x, v.y); })), used = new HashSet<string>(), strays = new HashSet<string>();
            for (int r = 0; r < 4; r++)
            {
                Item it = Held("ItmFusionCryoPump01Off", r);
                foreach (Vector2 middle in Spots(it))
                {
                    if (!Fits(it, middle)) continue;
                    int w = it.nWidthInTiles + 2;
                    for (int i = 0; i < it.aSocketReqs.Count; i++)
                        if (it.aSocketReqs[i].GetLootNames().Contains("IsFusionReactorCoreFixture"))
                        {
                            string plug = Key(middle.x - (it.nWidthInTiles - 1) / 2.0 - 1 + i % w, middle.y + (it.nHeightInTiles - 1) / 2.0 + 1 - i / w);
                            if (sockets.Contains(plug)) used.Add(plug); else strays.Add(plug);
                        }
                }
            }
            Check("  a stock cryo pump goes on each of its four plugs and on nothing else of it", used.Count == 4 && strays.Count == 0, used.Count + " " + string.Join(" ", strays.ToArray()));
            List<string> bad = new List<string>();
            foreach (var p in places)
                foreach (int[] a in p.At)
                {
                    Item it = Held(Stem + p.Kind, q); Vector2 v = Drawn(a[0], a[1], p.W, p.H);
                    if (!Fits(it, v)) bad.Add(p.Kind + " " + a[0]);
                    Lay(it, v);
                    if (Fits(it, v)) bad.Add(p.Kind + " twice");
                }
            int turnL = -1, turnR = -1;
            for (int r = 0; r < 4; r++) { if (Lands(plugs[0], r)) turnL = r; if (Lands(plugs[2], r)) turnR = r; }
            Check("  and all of it goes down together, the cryo pumps last", bad.Count == 0 && turnL >= 0 && turnR >= 0, string.Join("; ", bad.ToArray()) + " " + turnL + " " + turnR);
        }
    }
    private static bool Lands(int[] plug, int r)
    {
        Item it = Held("ItmFusionCryoPump01Off", r); Vector2 v = Drawn(plug[0], plug[1]); string key = Key(v.x, v.y); int w = it.nWidthInTiles + 2;
        return Spots(it).Any(m => Fits(it, m) && Enumerable.Range(0, it.aSocketReqs.Count).Any(i => it.aSocketReqs[i].GetLootNames().Contains("IsFusionReactorCoreFixture")
            && Key(m.x - (it.nWidthInTiles - 1) / 2.0 - 1 + i % w, m.y + (it.nHeightInTiles - 1) / 2.0 + 1 - i / w) == key));
    }
    private static string Spot(Vector2 v, int turn) { return v.x.ToString("0.0") + "," + v.y.ToString("0.0") + "/" + turn; }
    private static IEnumerable<Vector2> Spots(Item it)
    {
        double hx = (it.nWidthInTiles - 1) / 2.0, hy = (it.nHeightInTiles - 1) / 2.0;
        for (int x = 84; x <= 116; x++) for (int y = 84; y <= 116; y++) yield return new Vector2((float)(x + hx), (float)(y - hy));
    }
    private static List<string> Everywhere(string kind)
    {
        List<string> all = new List<string>();
        for (int r = 0; r < 4; r++) { Item it = Held(kind, r); foreach (Vector2 m in Spots(it)) if (Fits(it, m)) all.Add(Spot(m, r)); }
        all.Sort(StringComparer.Ordinal);
        return all;
    }

    private static void Starting()
    {
        Console.WriteLine("Starting it on the ship's own power");
        for (int q = 0; q < 4; q++)
        {
            Build(q); Turn();
            RingState s = State;
            bool all = !s.LostPumps.Any(x => x) && !s.LostChillers.Any(x => x) && s.Damage.All(x => x == 0.0) && s.Bus;
            List<string> wrong = new List<string>();
            for (int i = 0; i < 2; i++) { Take(Pumps[i]); Turn(); if (!s.LostPumps[i] || s.LostPumps[1 - i] && i == 0) wrong.Add("pump " + (i + 1)); }
            for (int i = 0; i < 4; i++) { Take(Chillers[i]); Turn(); if (!s.LostChillers[i] || i < 3 && s.LostChillers[i + 1]) wrong.Add("refrigerator " + (i + 1)); }
            Take(Banks[1]); Turn(); if (s.Damage[1] != 100.0) wrong.Add("bank"); Take(meter); Turn(); if (s.Damage[2] != 100.0) wrong.Add("metering block");
            Check("turned " + 90 * q + ": its nine parts are found where they stand, and each is missed when it is taken out", all && wrong.Count == 0, all + " " + string.Join(", ", wrong.ToArray()));
        }
        Build(); Turn();
        RingState r = State;
        Check("the tanks are read: 8,000 kg of helium-3, and the deuterium, not the heavy water", r.He3 == 8000.0 && r.Deuterium == 5000.0, r.He3 + " " + r.Deuterium);
        Check("it may be taken out while it is cold: the game's off mark is on it", core.mapConds.ContainsKey("IsOff"));
        double had = kWh, asked = 0.0;
        RingModel.ToggleVacuum(r); RingModel.TogglePump(r, 0); RingModel.TogglePump(r, 1); RingModel.ToggleFuel(r);
        for (int i = 0; i < 1000; i++) { asked += RingModel.Load(r) / 3600.0; Turn(1.0); }
        Check("what it asks comes out of the ship's batteries, once", Near(had - kWh, asked, 0.02) && asked > 1.0, (had - kWh) + " kWh for " + asked);
        double salt0 = r.Salt;
        for (int i = 0; i < 4; i++) RingModel.ToggleChiller(r, i);
        Pass(1500, 1);
        Check("the refrigerators cool the coils to 20 K and the salt takes their heat", r.Kelvin <= 20.01 && r.Salt > salt0 + 10.0, r.Kelvin + " " + r.Salt);
        double room0 = Get(air, "StatGasTemp"); warmed = 0.0;
        double due = 0.0; for (int i = 0; i < 600; i++) { due += RingModel.Leaks(r) * 1000.0; Turn(1.0); }
        Check("  the salt warms the room by 21.7 kW for each 400 degrees it is over it", warmed > 0.0 && Near(warmed, due, due * 0.01), warmed + " " + due);
        Dice(4); had = kWh;
        RingModel.SetField(r, 1.0); Turn(1.0); Turn(1.0);
        double before = kWh; Pass(60, 1);
        Check("the field at NORMAL: 250 kW, the refrigerators in it, and the panel, vacuum and salt pumps", Near((before - kWh) * 60.0, 250.0 + 1.0 + 0.5 + 4.0, 0.6) && r.Building, ((before - kWh) * 60.0).ToString());
        Check("  the ring may not be taken out now", !core.mapConds.ContainsKey("IsOff"));
        Check("  the panel is told the batteries and the load", Near(r.Energy, kWh, 0.2) && r.Capacity == 405.0 && Near(r.BusLoad, 255.5, 2.0), r.Energy + " " + r.Capacity + " " + r.BusLoad);
        int n = 0; while (!RingModel.Stable(r) && n++ < 7000) Turn(1.0);
        Check("AUTO has it stable in " + (n / 60) + " minutes, for " + (had - kWh).ToString("0") + " kWh", RingModel.Stable(r) && n > 2400 && n < 4300);
        Check("lit", RingModel.Light(r) == RingNo.None, RingModel.Light(r).ToString()); Turn(); Turn();
        Check("  the ship has a running reactor, for the consoles and the autopilot", ship.bFusionReactorRunning && Get(core, "StatICCoreTemp") > 0.7 && core.mapConds.ContainsKey("IsTorchDrive"));
        double he = He, d = D, heavy = Kg("ItmCanisterLH02", "StatLiqD2O"), at = now;
        Pass(360, 1);
        Check("  at HOLD 3 kg of helium-3 an hour and 2 of deuterium, no thrust, and no heavy water", Near((he - He) / (now - at) * 3600.0, 3.0, 0.02) && Near((d - D) / (now - at) * 3600.0, 2.0, 0.02) && thrust == 0.0 && Kg("ItmCanisterLH02", "StatLiqD2O") == heavy, ((he - He) / (now - at) * 3600.0) + " " + ((d - D) / (now - at) * 3600.0));
        Check("  its generator keeps 250 kW on the supply for the game to share out", Get(core, "StatPower") > 0.0 && core.mapConds.ContainsKey("IsReadyRecharge") && Get(core, "StatPower") < 1.0, Get(core, "StatPower").ToString());
        double gave = 0.0; for (int i = 0; i < 600; i++) { gave += Get(core, "StatPower"); Set(core, "StatPower", 0.0); Turn(1.0); }
        Check("  taken as it comes, that is 250 kW", Near(gave * 6.0, 250.0, 1.0), (gave * 6.0).ToString());
        double held = kWh; Pass(60, 1);
        Check("  lit, it takes nothing from the batteries", kWh == held);
        RingModel.SetField(r, 0.0); Pass(120, 1);
        Check("the field let down: out, no field, nothing hurt, and it may be taken out again", !r.Lit && r.Field == 0.0 && !ship.bFusionReactorRunning && Get(core, "StatDamage") == 0.0 && Banks.All(b => Get(b, "StatDamage") == 0.0) && core.mapConds.ContainsKey("IsOff") && Get(core, "StatPower") == 0.0);
        NothingWrong();
    }
    private static void NothingWrong() { Check("nothing went wrong inside a hook", Told.Count == 0, string.Join("; ", Told.Take(3).ToArray())); }

    private static void Flying()
    {
        Console.WriteLine("Under thrust");
        Build(); StartUp();
        Check("lit", State.Lit, RingModel.Light(State).ToString());
        Lever(1.0); Pass(6);
        Check("180 t at the economical mark: 2.67 MN, 1.5 g", Near(thrust, 2.67e6, 100.0) && Near(RingModel.Gees(State), 1.51, 0.01), thrust.ToString());
        double he = He, d = D, at = now; Pass(360, 1);
        Check("  320 kg of helium-3 an hour, and two thirds of that of deuterium", Near((he - He) / (now - at) * 3600.0, 320.0, 0.5) && Near((d - D) / (he - He), 2.0 / 3.0, 1e-6), ((he - He) / (now - at) * 3600.0).ToString());
        Panel("slidCycle", "0.35"); Pass(6);
        Check("the console's lever stops anywhere: 0.7 is 1.87 MN", Near(thrust, 2.67e6 * 0.7, 2000.0) && Near(double.Parse(Panel("slidCycle")), 0.35, 1e-3), thrust + " " + Panel("slidCycle"));
        Panel("slidCycle", "0.06"); Pass(6);
        Check("  below half its lowest setting it falls back to hold", thrust == 0.0 && Panel("slidCycle") == "0" && State.Lit, Panel("slidCycle"));
        Panel("slidCycle", "0.15"); Pass(6);
        Check("  and from there up it takes the lowest, 0.4", Near(thrust, 2.67e6 * 0.4, 2000.0) && Near(double.Parse(Panel("slidCycle")), 0.2, 1e-3), thrust + " " + Panel("slidCycle"));
        mass = 100000.0; Lever(2.0); Pass(8);
        Check("100 t, all the way over: the safety holds her at 2 g", Near(thrust / 1e5 / 9.80665, 2.0, 0.02) && Panel("slidCycle") == "1", (thrust / 1e5 / 9.80665).ToString());
        ring.GetMethod("SetSafety", Any).Invoke(null, new object[] { core, false }); Pass(8);
        Check("  the safety off: 3.64 MN, 3.7 g", Near(thrust, 3.6409e6, 500.0) && Panel("aaTorchSafetyOff") == "1" && !State.Safety, thrust.ToString());
        he = He; at = now; Pass(120, 1);
        Check("  595 kg an hour", Near((he - He) / (now - at) * 3600.0, 595.0, 1.0), ((he - He) / (now - at) * 3600.0).ToString());
        ring.GetMethod("SetSafety", Any).Invoke(null, new object[] { core, true });
        mass = 50000.0; Pass(8);
        Check("50 t: more than 2 g even at the lowest, so the safety gives nothing", thrust == 0.0 && State.Lit && RingModel.TooLight(State));
        mass = 180000.0; Pass(8); Panel("knobRatio", "0"); Pass(8);
        Check("the torch disabled at the console: no thrust, still lit, and the lever back at hold", thrust == 0.0 && State.Lit && Panel("slidCycle") == "0");
        Panel("bNWZ", "true"); bool may = Lever(1.0); Panel("bNWZ", "false");
        Check("inside a station's no-wake zone the lever does not move", !may && Panel("slidCycle") == "0");

        Lever(1.0); Pass(6);
        string kept = State.Save();
        Become("Off"); drive.GetMethod("Forget", Any).Invoke(null, null);
        Check("saved and loaded: every last thing of its own as it was", State.Save() == kept, State.Save());
        Pass(8);
        Check("  lit and thrusting", State.Lit && Near(thrust, 2.67e6, 100.0), thrust.ToString());
        he = He; Turn(3600.0);
        Check("an hour in one step: 320 kg", State.Lit && Near(he - He, 320.0, 1.0), (he - He).ToString());
        Set(Tank("ItmTsDeuteriumTank"), "StatLiqTsDeuterium", 0.05); Pass(12);
        Check("out of deuterium, with heavy water aboard: it goes out, and the field holds", !State.Lit && State.Field == 1.0 && thrust == 0.0 && !ship.bFusionReactorRunning, State.Lit + " " + State.Field + " " + thrust + " " + State.Deuterium);
        Build(); StartUp(); Lever(1.0); Pass(6);
        BepInEx.Configuration.ConfigEntry<bool> rates = (BepInEx.Configuration.ConfigEntry<bool>)torch.GetType("Torchship.Plugin", true).GetField("TorchRates", Any).GetValue(null);
        rates.Value = false; Pass(12); bool out1 = !State.Lit; RingNo no = RingModel.Light(State); rates.Value = true;
        Check("without this mod's fixed-rate drive it goes out and will not light: nothing would draw its fuel", out1 && no != RingNo.None, no.ToString());
        NothingWrong();
    }

    private static T Of<T>(object o, string name)
    {
        FieldInfo f = o.GetType().GetField(name, Any);
        return (T)(f != null ? f.GetValue(o) : o.GetType().GetProperty(name, Any).GetValue(o, null));
    }
    private static double limitG = 1.5;
    private static bool Limit(ref double __result) { __result = limitG; return false; }
    private static Ostranauts.ShipGUIs.Utilities.NavData Plot(double km, double hours)
    {
        Type plotter = torch.GetType("Torchship.TorchPlotter", true);
        object rec = drive.GetMethod("ForShip", Any).Invoke(null, new object[] { ship });
        ShipSitu from = new ShipSitu(false), to = new ShipSitu(false); to.vPosx = km / 149597870.7;
        object[] args = { ship, rec, new Ostranauts.ShipGUIs.Utilities.NavDataPoint(now, from), new Ostranauts.ShipGUIs.Utilities.NavDataPoint(now + hours * 3600.0, to), 0.5f, hours * 3600.0, false, 1.0, 0.0 };
        return (Ostranauts.ShipGUIs.Utilities.NavData)plotter.GetMethod("Build", Any).Invoke(null, args);
    }

    private static void Courses()
    {
        Console.WriteLine("A plotted course");
        Build(); StartUp(); Pass(3);
        double dry = 167000.0; mass = dry + He + D;
        ShipSitu here = new ShipSitu(false); WatchTests.Set(ship, "<objSS>k__BackingField", here);
        var route = Plot(3.0e6, 20.0);
        var points = route.GetNavDataPoints();
        double span = route.Destination.ArrivalTime - now, reach = route.Destination.ObjSS.vPosx * 149597870.7;
        object[] peak = { route, double.NegativeInfinity, 0.0 };
        drive.GetMethod("PlannedPeak", Any).Invoke(null, peak);
        Check("three million kilometres at 1.5 g: plotted in " + points.Count + " points, " + (span / 3600.0).ToString("0.0") + " hours, there and stopped, never over 1.5 g", Near(reach, 3.0e6, 1.0) && Math.Abs(route.Destination.ObjSS.vVelX) * 149597870.7 < 0.001 && (double)peak[2] <= 1.5001 && (double)peak[2] > 1.45, reach + " " + peak[2]);
        double top = points.Max(p => p.TorchCycle), least = points.Where(p => p.TorchCycle > 0.0).Min(p => p.TorchCycle);
        Check("  the lever eases back as the tanks empty, near the economical mark", top <= 0.55 && least > 0.4 && least < top, least + " to " + top);
        double he = He, d = D, billed = points[0].TorchFuelLevel - points[points.Count - 1].TorchFuelLevel;
        double rate = Of<double>(drive.GetMethod("ForShip", Any).Invoke(null, new object[] { ship }), "HeRate");
        here.NavData = route;
        double lever = double.NaN; bool lit = true;
        for (int i = 0; i < 7000 && here.NavData != null; i++)
        {
            Time(5.0); realtime += 3f;
            if (!route.TimeAdvance(here)) break;
            Runs.Invoke(Cores[core], new object[] { 5.0 }); mass = dry + He + D; lit &= State.Lit;
            if (i == 400) {lever = State.Lever; }
        }
        Check("  flown: lit all the way, on the helium-3 the plot said, and two thirds of it in deuterium", lit && Near(he - He, billed * rate, 4.0) && Near((d - D) / (he - He), 2.0 / 3.0, 1e-3), lit + " " + (he - He) + " kg for " + (billed * rate) + " and " + (d - D));
        Check("  the ring's own lever and gauges follow the plan", lever > 0.8 && lever < 1.1, lever.ToString());
        here.NavData = null;
        Build(0, 60.0); StartUp(); Pass(3); mass = 60000.0; WatchTests.Set(ship, "<objSS>k__BackingField", new ShipSitu(false));
        route = Plot(3.0e5, 20.0); peak = new object[] { route, double.NegativeInfinity, 0.0 };
        if (route != null) drive.GetMethod("PlannedPeak", Any).Invoke(null, peak);
        string no = route == null ? null : RingModel.Refusal((double)peak[2], 1.5, true);
        Check("60 t at 1.5 g: too light for its lowest setting, so refused and told the lightest that may fly", no != null && no.Contains("72.7 t"), route == null ? "no route" : peak[2] + " " + no);
        NothingWrong();
    }

    private static void Alike()
    {
        Console.WriteLine("The same however time goes by");
        double[] kelvin = new double[2], salt = new double[2], took = new double[2];
        for (int k = 0; k < 2; k++)
        {
            double step = k == 0 ? 0.5 : 45.0;
            Build(); Turn(); RingState s = State; Dice(9);
            RingModel.ToggleVacuum(s); RingModel.TogglePump(s, 0); RingModel.TogglePump(s, 1);
            Pass(1530, step); for (int i = 0; i < 4; i++) RingModel.ToggleChiller(s, i);
            Pass(900, step); kelvin[k] = s.Kelvin; Pass(900, step); RingModel.SetField(s, 1.0); Pass(4500, step);
            salt[k] = s.Salt; took[k] = 405.0 - kWh;
            Check("start-up in steps of " + step + " s: stable", RingModel.Stable(s));
        }
        Check("  the same cold, salt and power", Near(kelvin[0], kelvin[1], 1.0) && Near(salt[0], salt[1], 2.0) && Near(took[0], took[1], 3.0), string.Join(" ", kelvin.Concat(salt).Concat(took).Select(x => x.ToString("0.00")).ToArray()));

        // A save half way up, with a new thing in its place.
        Build(); Cold(); Dice(2); RingModel.SetField(State, 1.0); Pass(200, 1); RingModel.TurnSize(State, 1, 0.5); Pass(60, 1);
        string kept = State.Save(); Become("Off");
        Check("saved with the field half up and a knob turned by hand: field, bulges, knobs, jitter, salt, coils, vacuum, line and levers come back", State.Save() == kept && State.Hand && State.Building && State.Field > 0.5 && State.Field < 1.0);
        Turn(1.0); double f = State.Field; Pass(20, 1);
        Check("  and it goes on climbing", State.Field > f);
        NothingWrong();
    }

    private static void Losing()
    {
        Console.WriteLine("Losing the field");
        Build(); StartUp(); Lever(1.0); Pass(6);
        foreach (CondOwner p in Pumps) Take(p);
        Turn(); double left = RingModel.MinutesLeft(State);
        int n = 0; bool warned = false; while (State.Field > 0.0 && n++ < 3000) { Turn(1.0); warned |= core.mapConds.ContainsKey("IsTsRingAlarm") && State.Field > 0.0; }
        Pass(12);
        RingState s = State;
        double[] hurt = { Get(core, "StatDamage") / Get(core, "StatDamageMax"), Get(Banks[0], "StatDamage") / Get(Banks[0], "StatDamageMax"), Get(meter, "StatDamage") / Get(meter, "StatDamageMax") };
        Check("lit at the economical mark, both salt pumps gone: about " + left.ToString("0.0") + " minutes, warned of, and at 32 K the field is lost", Near(n / 60.0, left, 1.2) && warned && s.Collapse == RingCollapse.Hot && !s.Lit && thrust == 0.0 && !ship.bFusionReactorRunning, (left) + " " + thrust + " " + (n / 60.0) + " " + warned + " " + s.Collapse);
        Check("  the coils, the banks and the metering block are hurt by the page's figures, 24, 36 and 18 in the hundred", Near(hurt[0], 0.24, 1e-3) && Near(hurt[1], 0.36, 1e-3) && Near(hurt[2], 0.18, 1e-3) && Near(Get(Banks[1], "StatDamage") / Get(Banks[1], "StatDamageMax"), 0.36, 1e-3), string.Join(" ", hurt.Select(x => x.ToString("0.000")).ToArray()));
        Check("  the ship is still there, and so is the ring", !core.bDestroyed && !ship.bDestroyed && s.Hit.All(h => h == 0.0));
        Check("  tripped until the field lever goes back to zero", s.Tripped && RingModel.Blocked(s) == RingNo.Tripped);

        Build(0, 180.0, 405.0); Cold(); Dice(4); Raise(); s = State;
        Set(battery, "StatPower", 0.0); Turn(1.0);
        Check("not lit, the field up, and the power gone: lost at once, for 8, 12 and 5 in the hundred", s.Collapse == RingCollapse.Power && s.Field == 0.0 && !s.Bus && Near(Get(core, "StatDamage") / Get(core, "StatDamageMax"), 0.08, 1e-3) && Near(Get(meter, "StatDamage") / Get(meter, "StatDamageMax"), 0.05, 1e-3), s.Collapse + " " + Get(core, "StatDamage"));
        Build(); Cold(); Dice(4); RingModel.SetField(State, 1.0); Pass(100, 1); Set(battery, "StatPower", 0.0); Turn(1.0); Pass(100, 1);
        Check("a field still building sinks away when the power goes, and hurts nothing", State.Field == 0.0 && State.Tripped && Get(core, "StatDamage") == 0.0, State.Field + " " + Get(core, "StatDamage"));

        Build(); StartUp(); Lever(1.0); Pass(6); Take(meter); Turn(); bool out1 = !State.Lit && !ship.bFusionReactorRunning; Pass(12);
        Check("the metering block gone: out in that turn, the thrust eased off, and the field holds", out1 && State.Field == 1.0 && thrust == 0.0 && Get(core, "StatDamage") == 0.0);
        Build(); StartUp(); Take(Banks[0]); Turn(); Pass(5);
        Check("a field bank gone while it burns: it burns on", State.Lit && State.Damage[1] == 100.0);
        Build(); StartUp(); Lever(2.0); Pass(6); Become("Dmg"); Pass(12);
        Check("the ring itself broken under thrust: out, with no field, and nothing else hurt", Banks.All(b => Get(b, "StatDamage") == 0.0) && !State.Lit && State.Field == 0.0 && thrust == 0.0 && !ship.bFusionReactorRunning, State.Lit + " " + State.Field + " " + thrust + " " + ship.bFusionReactorRunning);
        double salt = State.Salt; Pass(600, 1);
        Check("  and its salt goes on cooling", State.Salt < salt);
        Build(); StartUp(); Lever(1.0); Pass(6); typeof(FusionIC).GetMethod("SetDerelict", Any).Invoke(Cores[core], null);
        Check("a ship made a wreck: its ring is cold and unhurt", !State.Lit && State.Field == 0.0 && State.Kelvin == 293.0 && Get(core, "StatDamage") == 0.0 && !ship.bFusionReactorRunning);
        NothingWrong();
    }

    private static void Warning()
    {
        Console.WriteLine("The overheat alarm, and skips of hours");
        Build(); StartUp(); Lever(1.0); Pass(6); sounds = resets = lines = 0;
        Check("nothing hot, no alarm", !core.mapConds.ContainsKey("IsTsRingAlarm"));
        Set(air, "StatGasTemp", 273.15 + 49.0); Turn(); bool early = core.mapConds.ContainsKey("IsTsRingAlarm");
        Set(air, "StatGasTemp", 273.15 + 51.0); speed = 4f; Turn(); Pass(5);
        Check("the room at 50 degrees: a line in the alarm list, the sound, and time back to normal once", !early && core.mapConds.ContainsKey("IsTsRingAlarm") && lines > 0 && sounds == 1 && resets == 1, early + " " + lines + " " + sounds + " " + resets);
        Check("  and nothing eased: she still pushes as hard", Near(thrust, 2.67e6, 100.0));
        Check("  no skip while it is on", (bool)ring.GetMethod("Alarmed", Any).Invoke(null, new object[] { ship }));
        speed = 1f; Set(air, "StatGasTemp", 293.0); Turn();
        Check("the room cooled: it clears itself", !core.mapConds.ContainsKey("IsTsRingAlarm") && sounds == 0 && !(bool)ring.GetMethod("Alarmed", Any).Invoke(null, new object[] { ship }), core.mapConds.ContainsKey("IsTsRingAlarm") + " " + sounds + " " + State.Salt + " " + State.Kelvin + " " + State.Room + " " + RingModel.Alarm(State) + " " + RingModel.MinutesLeft(State));

        // A skip, worked a minute at a time as Ad Aspera works it.
        Set(air, "StatGasTemp", 273.15 + 60.0); Turn(); CondOwner gone = core; bool rang = sounds > 0; gone.bDestroyed = true; ring.GetMethod("Tick", Any).Invoke(null, null);
        Check("a ring that is destroyed while it sounds stops sounding", rang && sounds == 0); gone.bDestroyed = false;
        Set(air, "StatGasTemp", 293.0); Turn();
        Lever(1.0); Pass(6);
        double forecast = RingModel.HoursLeft(State) * 3600.0, cut = Cut(8 * 3600.0);
        Check("with no wall coolers the room would be too hot in " + (forecast / 3600.0).ToString("0.0") + " hours: a skip of eight stops there", forecast > 600.0 && Near(cut, forecast, 1.0), cut + " " + forecast);
        double he = He, from = now; int minutes = Skipped(8, 60);
        cut = Cut(8 * 3600.0);
        Check("  worked through, it stops within a few minutes of that", Near(cut, forecast, 900.0) && Near(minutes * 60.0, cut, 60.0), cut + " after " + minutes + " minutes");
        Check("  for that much fuel", Near(he - He, 320.0 * cut / 3600.0, 1.5), (he - He) + " kg");
        double salt = State.Salt; he = He;
        Time(cut); Turn();
        Check("  and when the clock has caught up none of it is counted twice", Near(he - He, 0.0, 0.1) && Near(State.Salt, salt, 0.2) && core.mapConds.ContainsKey("IsTsRingAlarm"), (he - He) + " " + State.Salt + " " + salt);
        Build(); StartUp(); Pass(5); cooling = 40000.0;
        CondOwner wall = Place(Cooler, 100, 90); Set(wall, "IsPowered", 1.0); parts++;
        Pass(300, 1);
        Check("a wall cooler in the room is read for the panel: what it could take, does take, and draws", Near(State.RoomCooling, 40.0, 0.01) && Near(State.CoolerKW, 40.0, 0.1) && Near(State.CoolerDraw, 10.0, 0.1), State.RoomCooling + " " + State.CoolerKW + " " + State.CoolerDraw);
        Check("  and with that a skip of eight hours at hold is let through", Cut(8 * 3600.0) == 8 * 3600.0, Cut(8 * 3600.0).ToString());
        NothingWrong();
    }
    private static double Cut(double seconds) { return (double)skip.GetMethod("Cut", Any).Invoke(null, new object[] { ship, seconds }); }
    private static int Skipped(int hours, int each)
    {
        Type run = skip.GetNestedType("Hours", Any), minute = skip.GetNestedType("Minute", Any);
        object[] args = { ship, null };
        run.GetMethod("Prefix", Any).Invoke(null, args);
        Func<int, string, bool> after = (Func<int, string, bool>)args[1];
        int n = 0;
        for (int h = 1; h <= hours; h++)
        {
            for (int i = 0; i < each; i++)
                if ((bool)minute.GetMethod("Prefix", Any).Invoke(null, null)) { minute.GetMethod("Postfix", Any).Invoke(null, null); n++; }
            if (after(h, null)) break;
        }
        run.GetMethod("Postfix", Any).Invoke(null, null);
        return n;
    }

    private static double StartHe;
    private static void Deuterium()
    {
        Console.WriteLine("Liquid deuterium");
        Type d = torch.GetType("Torchship.Deuterium", true);
        MethodInfo boil = d.GetMethod("Boil", Any);
        const double Day = 65.0, Hour = Day / 24.0;
        Action at = () => boil.Invoke(null, new object[] { ship, now });
        Func<double> burned = () => StartHe - He;                                       // helium-3; it takes two thirds of that in deuterium
        Build(); double had = D, room0 = Get(air, "StatGasTemp");
        at(); double first = D;
        boil.Invoke(null, new object[] { ship, now + 43200.0 }); boil.Invoke(null, new object[] { ship, now + 86400.0 });
        Check("with no ring lit 65 kg a day boils off, however the day is cut up, and none for time before it was seen", first == had && Near(D, had - Day, 1e-6), D.ToString());
        Check("  overboard: the room is no warmer and nothing is in its air", Get(air, "StatGasTemp") == room0 && air.mapConds.Keys.All(k => k == "StatGasPressure" || k == "StatGasTemp"));
        Check("  and heavy water does not", Kg("ItmCanisterLH02", "StatLiqD2O") == 20000.0);
        Set(Tank("ItmTsDeuteriumTank"), "StatLiqTsDeuterium", 1.0); boil.Invoke(null, new object[] { ship, now + 2 * 86400.0 });
        Check("  as much from a tank nearly empty, and never less than nothing left", D == 0.0, D.ToString());

        foreach (double lever in new[] { 1.0, 0.0 })
        {
            Build(); StartUp(); Lever(lever); Pass(6); at(); had = D; StartHe = He; double used = 0.0;
            for (int i = 0; i < 3600; i++) { Turn(1.0); if (i % 4 == 0) at(); }
            at(); used = burned() * 2.0 / 3.0;
            double over = had - D - used;
            Check(lever > 0.0 ? "lit at the economical mark the ring burns " + used.ToString("0") + " kg in an hour and nothing goes overboard" : "at HOLD it burns " + used.ToString("0.0") + " kg in an hour and only the other " + over.ToString("0.0") + " goes overboard",
                lever > 0.0 ? Near(used, 213.3, 1.0) && Math.Abs(over) < 0.01 : Near(used, 2.0, 0.05) && Near(over, Hour - used, 0.01), used + " " + over);
        }
        // The same hour at HOLD in turns of a minute with one look at the end, as a skip has it; and then an hour with it out.
        Build(); StartUp(); Lever(0.0); Pass(6); at(); had = D; StartHe = He;
        for (int i = 0; i < 60; i++) Turn(60.0);
        at(); double skip = had - D;
        Check("  the same through a skip", Near(skip, Hour, 0.02) && Near(burned() * 2.0 / 3.0, 2.0, 0.05), skip.ToString());
        Build(); StartUp(); Lever(1.0); Pass(6); at(); had = D; StartHe = He;
        for (int i = 0; i < 60; i++) Turn(60.0);
        double hour = burned() * 2.0 / 3.0; Become("Dmg"); Time(9 * 3600.0); at();
        Check("a skip of ten hours, lit for the first: that hour's vapour is spared and no more", Near(had - D - hour, 9 * Hour, 0.02), (had - D - hour).ToString());

        Build(); at(); CondOwner second = Place("ItmTsDeuteriumTank", 240, 200), loose = Place("ItmTsDeuteriumTankLoose", 250, 200), dead = Place("ItmTsDeuteriumTankDmg", 260, 200);
        foreach (CondOwner t in new[] { second, loose, dead }) Set(t, "StatLiqTsDeuterium", 3000.0);
        parts++; Turn(); at(); Time(86400.0); at();
        Check("each tank loses its own, a packed one too", Near(Get(second, "StatLiqTsDeuterium"), 3000.0 - Day, 0.01) && Near(Get(loose, "StatLiqTsDeuterium"), 3000.0 - Day, 0.01), Get(second, "StatLiqTsDeuterium") + " " + Get(loose, "StatLiqTsDeuterium"));
        Check("a broken one loses all it held, and is not one of the ring's tanks", Get(dead, "StatLiqTsDeuterium") == 0.0 && !((List<CondOwner>)d.GetMethod("Tanks", Any).Invoke(null, new object[] { ship })).Contains(dead));
    }

    private static float speed = 1f;

    private delegate float FloatFn();
    private delegate float RangeFn(float a, float b);
    private static readonly System.Random dice = new System.Random(20261226);
    private static readonly RangeFn Range = (a, b) => a + (b - a) * (float)dice.NextDouble();
    private static readonly FloatFn Chance = () => (float)dice.NextDouble(), Realtime = () => realtime, Frame = () => 0.27f, Speed = () => speed;
    private static int Main(string[] args)
    {
        torch = typeof(RingModel).Assembly;
        ring = torch.GetType("Torchship.Ring", true); skip = torch.GetType("Torchship.RingSkip", true); drive = torch.GetType("Torchship.TorchDrive", true);
        Console.WriteLine("The ring reactor, in the game's own reactor routine");
        WatchTests.Engine();
        string home = WatchTests.Home("ts-ring-run");
        WatchTests.mono_add_internal_call("UnityEngine.Time::get_realtimeSinceStartup", Marshal.GetFunctionPointerForDelegate(Realtime));
        WatchTests.mono_add_internal_call("UnityEngine.Time::get_deltaTime", Marshal.GetFunctionPointerForDelegate(Frame));
        WatchTests.mono_add_internal_call("UnityEngine.Time::get_timeScale", Marshal.GetFunctionPointerForDelegate(Speed));
        WatchTests.mono_add_internal_call("UnityEngine.Random::Range", Marshal.GetFunctionPointerForDelegate(Range));
        WatchTests.mono_add_internal_call("UnityEngine.Random::get_value", Marshal.GetFunctionPointerForDelegate(Chance));
        EquipmentTests.Load(args[1].Split(':'));
        EquipmentTests.AdAspera(args[0]);
        string why = (string)torch.GetType("Torchship.Equipment", true).GetMethod("Make", Any).Invoke(null, new object[] { true });
        Check("the mod makes its parts", why == null, why);
        ManualLogSource log = new ManualLogSource("Torchship");
        log.LogEvent += (o, e) => { if ((e.Level & (LogLevel.Error | LogLevel.Fatal | LogLevel.Warning)) != 0) { Told.Add(Convert.ToString(e.Data)); Console.WriteLine("      log: " + Convert.ToString(e.Data)); } };
        Type plugin = torch.GetType("Torchship.Plugin", true);
        plugin.GetField("Log", Any).SetValue(null, log);
        var file = new BepInEx.Configuration.ConfigFile(System.IO.Path.Combine(home, "ring.cfg"), false) { SaveOnConfigSet = false };
        foreach (string k in new[] { "NewTorch", "TorchRates", "TorchNoWake", "TorchLiner" }) plugin.GetField(k, Any).SetValue(null, file.Bind("Test", k, true));
        plugin.GetField("TorchThrust", Any).SetValue(null, file.Bind("Test", "TorchThrust", 1.4f));
        plugin.GetField("TorchIdle", Any).SetValue(null, file.Bind("Test", "TorchIdle", 4.8f));
        plugin.GetField("TorchTopG", Any).SetValue(null, file.Bind("Test", "TorchTopG", 6f));
        plugin.GetField("LimiterList", Any).SetValue(null, file.Bind("Test", "LimiterList", (string)torch.GetType("Torchship.LimiterScale", true).GetField("DefaultText", Any).GetValue(null)));

        Harmony mods = new Harmony("test.mods"), stubs = new Harmony("test.stubs");
        Action<MethodBase, string> stub = (m, name) => { if (m == null) throw new Exception("no such routine for " + name); stubs.Patch(m, new HarmonyMethod(typeof(Stubs).GetMethod(name, Any)) { priority = Priority.Last }); };
        Action<MethodBase> parts = m => stubs.Patch(m, transpiler: new HarmonyMethod(typeof(Stubs).GetMethod("Parts", Any)));
        parts(AccessTools.Method(typeof(FusionIC), "ShutDown")); parts(AccessTools.Method(drive, "Core"));
        Type sky = torch.GetType("Torchship.Peroxide", true).GetNestedType("Sky", Any), radiators = typeof(AdAspera.Radiators);
        stub(AccessTools.Method(sky, "Holds"), "Holds"); stub(AccessTools.Method(sky, "Give", new[] { typeof(Room), typeof(Ship), typeof(double), typeof(double) }), "Warms");
        stub(AccessTools.Method(radiators, "Parts"), "Unchanged"); stub(AccessTools.Method(radiators, "Read"), "Reads");
        stub(AccessTools.Method(typeof(Ship), "GetICOs1"), "Things"); stub(AccessTools.Method(typeof(Ship), "GetRoomAtWorldCoords1"), "TheRoom");
        stub(AccessTools.Method(ring, "Mine"), "Ours");
        Type pilot = torch.GetType("Torchship.Pilot", true);
        stub(AccessTools.Method(pilot, "EntryEnd"), "Skip"); stub(AccessTools.Method(pilot, "Qualified"), "NotSo"); parts(AccessTools.Method(typeof(Ostranauts.ShipGUIs.Utilities.NavData), "TimeAdvance"));
        stubs.Patch(AccessTools.Method(torch.GetType("Torchship.TorchLimiter", true), "PlanG"), new HarmonyMethod(typeof(RingRun).GetMethod("Limit", Any)));
        stub(AccessTools.Method(typeof(AudioManager), "PlayAudioEmitter"), "Sounds"); stub(AccessTools.Method(typeof(AudioManager), "StopAudioEmitter"), "Silent");
        stub(AccessTools.Method(typeof(CrewSim), "ResetTimeScale"), "Resets");
        stub(AccessTools.Method(typeof(Ostranauts.Objectives.ObjectiveTracker), "AddObjective"), "Lines"); stub(AccessTools.Method(typeof(Ostranauts.Objectives.ObjectiveTracker), "CheckObjective"), "Skip");
        stub(AccessTools.Method(torch.GetType("Torchship.Rail", true), "Overlay"), "Skip");
        stub(AccessTools.Method(typeof(Item), "VisualizeOverlays"), "Skip");
        typeof(Ostranauts.Core.MonoSingleton<Ostranauts.Objectives.ObjectiveTracker>).GetField("_instance", Any).SetValue(null, WatchTests.Alive<Ostranauts.Objectives.ObjectiveTracker>());
        typeof(AudioManager).GetField("am", Any).SetValue(null, WatchTests.Alive<AudioManager>());
        stub(typeof(Ship).GetMethods(Any).Single(m => m.Name == "GetCOsAtWorldCoords1"), "Here");
        stub(AccessTools.PropertyGetter(typeof(Ship), "Reactor"), "First");
        stub(AccessTools.Method(typeof(CondOwner), "AddCondAmount", new[] { typeof(string), typeof(double), typeof(double), typeof(float) }), "Adds");
        stub(AccessTools.Method(typeof(CODicts), "GetTriggeredCOListByType"), "Tanks");
        stub(AccessTools.Method(typeof(Ship), "SetThrust"), "Push");
        stub(AccessTools.PropertyGetter(typeof(Ship), "Mass"), "Weighs"); stub(AccessTools.PropertyGetter(typeof(Ship), "MassWithDockedShips"), "Weighs");
        stub(AccessTools.Method(typeof(Ship), "AddFluidMass"), "Skip");
        stub(AccessTools.Method(typeof(Debug), "LogWarning", new[] { typeof(object) }), "Skip");
        stub(AccessTools.Method(typeof(Ship), "UnlockFromOrbit"), "Skip");
        stub(AccessTools.Method(typeof(CrewSim), "UnlockAchievement"), "Skip");
        stub(AccessTools.Method(typeof(DataHandler), "GetInteraction"), "Nothing");
        stub(AccessTools.Method(drive, "IsOurs"), "Ours");
        stub(AccessTools.Method(typeof(Ship), "GetTileAtWorldCoords1"), "TileAt");
        stub(AccessTools.Method(typeof(Ship), "IsDocked"), "NotSo");
        stub(typeof(CondTrigger).GetMethods(Any).Single(m => m.Name == "Triggered" && m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == typeof(CondOwner) && m.DeclaringType == typeof(CondTrigger)), "Marked");
        CrewSim.objInstance = WatchTests.Alive<CrewSim>();
        CrewSim.objInstance.coDicts = (CODicts)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(CODicts));
        Ostranauts.Inventory.GUIInventory.instance = (Ostranauts.Inventory.GUIInventory)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Ostranauts.Inventory.GUIInventory));

        string bad = null;
        int n = 0;
        Type parted = torch.GetType("Torchship.RingParts", true);
        Type[] hooks = { ring, ring.GetNestedType("Saved", Any), ring.GetNestedType("Changed", Any), ring.GetNestedType("Wrecked", Any), skip.GetNestedType("Hours", Any), skip.GetNestedType("Minute", Any), skip.GetNestedType("Skip", Any), skip.GetNestedType("Refuse", Any), parted.GetNestedType("EitherSide", Any), parted.GetNestedType("Pockets", Any) };
        try { foreach (Type t in hooks) n += mods.CreateClassProcessor(t).Patch().Count; } catch (Exception e) { bad = e.ToString(); }
        Check("Harmony fits the ring to the reactor's routine, to saving, to changes of form, to the fit check and to skips", bad == null && n == hooks.Length, bad ?? n.ToString());
        try { n = mods.CreateClassProcessor(torch.GetType("Torchship.Rail", true)).Patch().Count; } catch (Exception e) { bad = e.ToString(); }
        drive.GetMethod("Install", Any).Invoke(null, new object[] { mods });
        Check("and the drive", (bool)drive.GetField("_on", Any).GetValue(null));

        bad = null;
        try { torch.GetType("Torchship.RingPanels", true).GetMethod("Install", Any).Invoke(null, new object[] { mods }); } catch (Exception e) { bad = e.ToString(); }
        Check("and its panels and its manual to the game's", bad == null, bad);
        stub(AccessTools.Method(typeof(Container), "GetCOs"), "Inside"); stub(AccessTools.Method(typeof(Container), "VisitCOs"), "Visits"); stub(AccessTools.Method(typeof(CondOwner), "RemoveFromCurrentHome"), "Leaves");
        stub(AccessTools.Method(typeof(CondOwner), "AddCO"), "Goes"); stub(AccessTools.Method(typeof(CondOwner), "DropCO"), "Drops"); stub(AccessTools.Method(typeof(CondOwner), "ModeSwitch"), "Switches");

        clock = (Condowner.Utils.Clock)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Condowner.Utils.Clock));
        WatchTests.Set(clock, "_isDisposed", true);        // it then gives the time it was last set to
        try { Fitting(); Starting(); Flying(); Courses(); Alike(); Losing(); Warning(); Deuterium(); Pockets(); }
        catch (Exception e) { Exception x = e; while (x is TargetInvocationException && x.InnerException != null) x = x.InnerException; Check("the scenes ran", false, x.ToString()); }
        Console.WriteLine(failed == 0 ? "All " + passed + " ring reactor checks passed." : failed + " of " + (passed + failed) + " ring reactor checks FAILED.");
        return failed == 0 ? 0 : 1;
    }
}
