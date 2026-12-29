// The ring reactor's maker's two counters (Torchship/Torch/Game/RingShop.cs): Torchship's own code as built, with the game's own
// data, station files, loot lists, trader and trade window. Stood in for: the engine (where things are, what is drawn), making a part
// (a bare one with its definition's conditions, stack size and pocket), a ship's list of what is aboard and what stands on each tile,
// which are laid here from the same definitions the game lays them from. Run by tools/torchship-tests.sh.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using BepInEx.Logging;
using HarmonyLib;
using Ostranauts.Core;
using Ostranauts.Core.Models;
using Ostranauts.Inventory;
using Ostranauts.ShipGUIs.Trade;
using Ostranauts.Ships;
using UnityEngine;
using UnityEngine.UI;

internal static class RingShopRun
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static int passed, failed;
    private static Assembly torch;

    private static void Check(string what, bool ok, string why = null)
    {
        if (ok) passed++; else failed++;
        Console.WriteLine((ok ? "  pass  " : "  FAIL  ") + what + (ok || string.IsNullOrEmpty(why) ? "" : ": " + why));
    }
    private static string List(IEnumerable<string> names) { return string.Join(", ", names.Distinct().Take(8).ToArray()); }

    private delegate float FloatFn();
    private delegate float RangeFn(float a, float b);
    private delegate void Nothing3(IntPtr a, IntPtr b, IntPtr c);
    private delegate void Nothing2(IntPtr a, IntPtr b);
    private static readonly System.Random dice = new System.Random(20261229);
    private static readonly FloatFn Value = () => (float)dice.NextDouble();
    private static readonly RangeFn Range = (a, b) => a + (b - a) * (float)dice.NextDouble();
    private static readonly Nothing3 NoComponent = (a, b, c) => { };
    private delegate IntPtr Upward(IntPtr a);
    private static readonly Upward NoParent = a => IntPtr.Zero;
    private static readonly Nothing2 NoMove = (a, b) => { };

    // ---------------------------------------------------------------- the stand-ins

    private static readonly Dictionary<Ship, List<CondOwner>> Aboard = new Dictionary<Ship, List<CondOwner>>();
    private static readonly List<string> Said = new List<string>();
    private static bool breakNext;
    private static int ids;

    private static class Stubs
    {
        internal static bool Skip() { return false; }
        internal static bool Yes(ref bool __result) { __result = true; return false; }
        internal static bool Owner(CondOwner ___co, ref CondOwner __result) { __result = ___co; return false; }
        internal static bool Into(Container __instance, CondOwner co) { co.objCOParent = __instance.CO; return false; }
        internal static bool OutOf(CondOwner co) { co.objCOParent = null; return false; }
        internal static bool MakeOne(string __0, ref CondOwner __result) { __result = Thing(__0); return false; }
        internal static bool Gone(CondOwner __instance) { __instance.bDestroyed = true; return false; }
        internal static bool Text(string __0, ref string __result) { __result = __0; return false; }
        internal static bool Log(string strMsg) { Said.Add(strMsg); return false; }
        internal static bool Zero(ref float __result) { __result = 0f; return false; }
        internal static bool ShipOf(CondOwner __instance, Ship value) { WatchTests.Set(__instance, "_objShip", value); return false; }
        internal static bool NoShips(ref IReadOnlyList<Ship> __result) { __result = Docked; return false; }
        // Item.RotateCW without the picture: the game's own turning of the socket lists.
        internal static bool Turn(Item __instance, ref float ___fRotLast)
        {
            Item i = __instance;
            ___fRotLast = MathUtils.NormalizeAngleDegrees(___fRotLast - 90f);
            i.aSocketReqs = TileUtils.RotateTilesCW(i.aSocketReqs, i.nWidthInTiles + 2);
            i.aSocketForbids = TileUtils.RotateTilesCW(i.aSocketForbids, i.nWidthInTiles + 2);
            i.aSocketAdds = TileUtils.RotateTilesCW(i.aSocketAdds, i.nWidthInTiles);
            int w = i.nWidthInTiles; i.nWidthInTiles = i.nHeightInTiles; i.nHeightInTiles = w;
            return false;
        }
        internal static bool Joins(Ship __instance, CondOwner __0, bool __1)
        {
            CondOwner co = __0;
            if (!Aboard[__instance].Contains(co)) Aboard[__instance].Add(co);
            foreach (CondOwner c in co.StackAsList) { WatchTests.Set(c, "_objShip", __instance); __instance.GetMappedCos()[c.strID] = c; }
            if (__1) Lay(__instance, co.Item, co.tf.position.x, co.tf.position.y, 1);
            if (breakNext) { breakNext = false; throw new InvalidOperationException("as if the game had failed here"); }
            return false;
        }
        internal static bool Leaves(Ship __instance, CondOwner __0)
        {
            CondOwner co = __0;
            if (co.objCOParent == null && co.coStackHead == null && Aboard[__instance].Contains(co)) Lay(__instance, co.Item, co.tf.position.x, co.tf.position.y, -1);
            Aboard[__instance].Remove(co);
            if (co.coStackHead != null) { co.coStackHead.aStack.Remove(co); co.coStackHead = null; }      // as the game does for one taken out of the middle of a pile
            foreach (CondOwner c in co.StackAsList) __instance.GetMappedCos().Remove(c.strID);
            WatchTests.Set(co, "_objShip", null);
            return false;
        }
        internal static bool Here(Ship __instance, Vector2 __0, CondTrigger __1, List<CondOwner> __4)
        {
            foreach (CondOwner c in Aboard[__instance])
                if (c.objCOParent == null && c.coStackHead == null && Math.Abs(c.tf.position.x - __0.x) < c.Item.nWidthInTiles / 2f && Math.Abs(c.tf.position.y - __0.y) < c.Item.nHeightInTiles / 2f && (__1 == null || __1.Triggered(c))) __4.Add(c);
            return false;
        }
        internal static bool Sold(GUITradeBase __instance) { WatchTests.Set(__instance, "bFits", true); return false; }
    }
    /// <summary>The game's own log: what it calls an error, or says went wrong, fails the test.</summary>
    private sealed class GameLog : ILogHandler
    {
        internal static readonly List<string> Bad = new List<string>();
        public void LogFormat(LogType t, UnityEngine.Object o, string format, params object[] a) { string s = string.Format(format, a); if (t == LogType.Error || t == LogType.Exception || s.Contains("ERROR") || s.Contains("Unable to load")) Bad.Add(s); }
        public void LogException(Exception e, UnityEngine.Object o) { Bad.Add(e.ToString()); }
    }
    private static List<Ship> Docked = new List<Ship>();

    private static JsonCondOwner Base(string kind)
    {
        JsonCOOverlay over;
        return DataHandler.dictCOs.ContainsKey(kind) ? DataHandler.dictCOs[kind] : DataHandler.dictCOOverlays.TryGetValue(kind, out over) && DataHandler.dictCOs.ContainsKey(over.strCOBase) ? DataHandler.dictCOs[over.strCOBase] : null;
    }

    private static Item Shape(string itemDef)
    {
        JsonItemDef d = DataHandler.dictItemDefs[itemDef];
        Item i = WatchTests.Alive<Item>();
        WatchTests.Set(i, "_tf", WatchTests.Alive<Transform>());
        i.aSocketAdds = d.aSocketAdds.Select(n => DataHandler.GetLoot(n)).ToList();
        i.aSocketReqs = d.aSocketReqs.Select(n => DataHandler.GetLoot(n)).ToList();
        i.aSocketForbids = d.aSocketForbids.Select(n => DataHandler.GetLoot(n)).ToList();
        i.bHasSpriteSheet = d.bHasSpriteSheet;
        i.nWidthInTiles = d.nCols; i.nHeightInTiles = d.aSocketAdds.Length / d.nCols;
        return i;
    }

    /// <summary>A part as DataHandler.GetCondOwner makes it, as far as shops, stacks and floors ask: its base's conditions and stack size, its overlay's own.</summary>
    private static CondOwner Thing(string kind)
    {
        JsonCondOwner b = Base(kind);
        if (b == null) return null;
        CondOwner co = EquipmentTests.Live(b.strName, kind + " " + ++ids);
        co.strCODef = kind; co.strName = kind; co.strNameFriendly = kind;
        co.nStackLimit = b.nStackLimit;
        co.aStack = new TrackingCollection<CondOwner>(x => { });
        co.aLot = new TrackingCollection<CondOwner>(x => { });
        WatchTests.Set(co, "tf", WatchTests.Alive<Transform>());
        WatchTests.Set(co, "bTriedGettingItemRef", true); WatchTests.Set(co, "bTriedGettingCrewRef", true);
        WatchTests.Set(co, "_itemComponentReference", Shape(b.strItemDef));
        JsonCOOverlay over;
        if (!DataHandler.dictCOs.ContainsKey(kind) && DataHandler.dictCOOverlays.TryGetValue(kind, out over))
        {
            if (over.strCondLoot != null) DataHandler.GetLoot(over.strCondLoot).ApplyCondLoot(co, 1f);
            for (int i = 0; over.mapGUIPropMaps != null && i + 1 < over.mapGUIPropMaps.Length; i += 2)
                if (DataHandler.dictGUIPropMaps.ContainsKey(over.mapGUIPropMaps[i + 1])) co.mapGUIPropMaps[over.mapGUIPropMaps[i]] = new Dictionary<string, string>(DataHandler.dictGUIPropMaps[over.mapGUIPropMaps[i + 1]]);
        }
        if (co.HasCond("IsInfiniteContainer") || b.nContainerWidth > 0 && b.nContainerHeight > 0 && b.strContainerCT != null)
        {
            Container c = WatchTests.Alive<Container>();
            WatchTests.Set(c, "aCOs", Activator.CreateInstance(typeof(Container).GetField("aCOs", Any).FieldType));
            WatchTests.Set(c, "co", co);
            c.gridLayout = new Ostranauts.Inventory.GridLayout(Math.Max(1, b.nContainerWidth), Math.Max(1, b.nContainerHeight));
            c.bAllowStacking = true;
            if (b.strContainerCT != null) c.ctAllowed = DataHandler.GetCondTrigger(b.strContainerCT);
            co.objContainer = c; co.HasSubCOs = true;
            FieldInfo asks = AccessTools.Field(typeof(CondOwner), "temp_vHash");
            asks.SetValue(co, Activator.CreateInstance(asks.FieldType));
        }
        DataHandler.mapCOs[co.strID] = co;
        return co;
    }

    private static T Deck<T>(string id, int cols, int rows, float left, float top) where T : Ship
    {
        T s = (T)FormatterServices.GetUninitializedObject(typeof(T));
        foreach (FieldInfo f in typeof(Ship).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            if (f.GetValue(s) == null && f.FieldType.IsGenericType && !f.FieldType.IsInterface && f.FieldType.GetConstructor(Type.EmptyTypes) != null) f.SetValue(s, Activator.CreateInstance(f.FieldType));
        AccessTools.Field(typeof(Ship), "mapICOs").SetValue(s, Activator.CreateInstance(AccessTools.Field(typeof(Ship), "mapICOs").FieldType));
        s.strRegID = id; s.nCols = cols; s.nRows = rows; s.vShipPos = new Vector2(left, top);
        s.aTiles = new List<Tile>();
        for (int i = 0; i < cols * rows; i++)
        {
            Tile t = WatchTests.Alive<Tile>();
            CondOwner p = WatchTests.Alive<CondOwner>();
            p.mapConds = new Dictionary<string, Condition>();
            t.tf = WatchTests.Alive<Transform>();
            t.tf.position = new Vector3(left + i % cols, top - i / cols, 0f);
            WatchTests.Set(t, "nIndex", i);
            t.coProps = p;
            s.aTiles.Add(t);
        }
        Aboard[s] = new List<CondOwner>();
        return s;
    }

    /// <summary>What a thing puts on the tiles under it (Ship.UpdateTiles), or takes off again.</summary>
    private static void Lay(Ship s, Item it, float x, float y, int sign)
    {
        for (int k = 0; k < it.aSocketAdds.Count; k++)
        {
            Tile t = s.GetTileByIndex(s.GetTileIndexAtWorldCoords(x - (it.nWidthInTiles - 1) / 2f + k % it.nWidthInTiles, y + (it.nHeightInTiles - 1) / 2f - k / it.nWidthInTiles));
            if (t == null) continue;
            CondOwner p = t.coProps;
            foreach (string c in it.aSocketAdds[k].GetLootNames())
            {
                Condition v;
                if (!p.mapConds.TryGetValue(c, out v)) { v = (Condition)FormatterServices.GetUninitializedObject(typeof(Condition)); v.strName = c; p.mapConds[c] = v; }
                v.fCount += sign;
                if (v.fCount <= 0.0) p.mapConds.Remove(c);
            }
            t.coProps = p;
        }
    }

    // ---------------------------------------------------------------- the stations

    private const string Lab = "MLAB", Porto = "JPTN", KioskOf = "ItmTsKioskValadares";
    private static readonly string[] Stations = { Lab, Porto };
    private static string Called(string station) { return station == Lab ? "the Labyrinth" : "Porto Nuevo"; }
    private static string ListOf(string station) { return "ItmTsValadares" + station + "Inv"; }

    /// <summary>What is fixed or lies on each tile of a station, by name, for the checks a fit does not make.</summary>
    private static readonly Dictionary<Ship, Dictionary<string, List<string>>> On = new Dictionary<Ship, Dictionary<string, List<string>>>();
    private static string Key(double x, double y) { return Math.Round(x) + "," + Math.Round(y); }
    private static List<string> At(Ship s, double x, double y) { List<string> l; return On[s].TryGetValue(Key(x, y), out l) ? l : new List<string>(); }

    /// <summary>A station's own things, from the game's file.</summary>
    private static List<JsonItem> FileOf(string station)
    {
        return DataHandler.dictShips["Station_" + station].aItems.Where(i => i.strParentID == null && i.strSlotParentID == null && Base(i.strName) != null && Base(i.strName).strItemDef != null && DataHandler.dictItemDefs.ContainsKey(Base(i.strName).strItemDef)).ToList();
    }

    /// <summary>
    /// A station with these things on it: everything's marks on the tiles, and its kiosks themselves. Turned by so many quarters clockwise as
    /// Ship.RotateCW turns it, which is about the middle of the world and not of the station, and moved as Ship.MoveShip moves it.
    /// </summary>
    private static Ship Station(string id, List<JsonItem> all, int quarters = 0, float dx = 0f, float dy = 0f)
    {
        List<JsonItem> now = all.Select(i =>
        {
            float x = i.fX, y = i.fY, r = i.fRotation;
            for (int q = 0; q < quarters; q++) { float was = x; x = y; y = -was; if (!DataHandler.dictItemDefs[Base(i.strName).strItemDef].bHasSpriteSheet) r = (r + 270f) % 360f; }
            return new JsonItem { strName = i.strName, strID = i.strID, fX = x + dx, fY = y + dy, fRotation = r };
        }).ToList();
        int left = (int)Math.Floor(now.Min(i => i.fX)) - 6, right = (int)Math.Ceiling(now.Max(i => i.fX)) + 6, low = (int)Math.Floor(now.Min(i => i.fY)) - 6, top = (int)Math.Ceiling(now.Max(i => i.fY)) + 6;
        Ship s = Deck<Ship>(id, right - left + 1, top - low + 1, left, top);
        On[s] = new Dictionary<string, List<string>>();
        foreach (JsonItem i in now)
        {
            Item shape = Shape(Base(i.strName).strItemDef);
            shape.fLastRotation = i.fRotation;
            Lay(s, shape, i.fX, i.fY, 1);
            for (int k = 0; k < shape.aSocketAdds.Count; k++)
            {
                string at = Key(i.fX - (shape.nWidthInTiles - 1) / 2f + k % shape.nWidthInTiles, i.fY + (shape.nHeightInTiles - 1) / 2f - k / shape.nWidthInTiles);
                if (!On[s].ContainsKey(at)) On[s][at] = new List<string>();
                On[s][at].Add(i.strName);
            }
            if (!i.strName.Contains("Kiosk")) continue;
            CondOwner kiosk = Thing(i.strName);
            if (i.strID != null) WatchTests.Set(kiosk, "_strID", i.strID);
            kiosk.tf.position = new Vector3(i.fX, i.fY, 0f);
            kiosk.Item.fLastRotation = i.fRotation;
            WatchTests.Set(kiosk, "_objShip", s);
            s.GetMappedCos()[kiosk.strID] = kiosk; Aboard[s].Add(kiosk);
        }
        return s;
    }

    private static MethodInfo goOver;
    private static void Visit(Ship s) { goOver.Invoke(null, new object[] { s }); }
    private static List<CondOwner> Kiosks(Ship s) { return Aboard[s].Where(c => c.strCODef.StartsWith(KioskOf, StringComparison.Ordinal)).ToList(); }
    private static string Where(CondOwner c) { return c.tf.position.x.ToString("0.#") + "," + c.tf.position.y.ToString("0.#") + " turned " + c.Item.fLastRotation.ToString("0"); }

    /// <summary>The way a kiosk faces: away from its wall. Drawn unturned, its wall is above it.</summary>
    private static Vector2 Facing(CondOwner k)
    {
        switch ((int)Math.Round(k.Item.fLastRotation) % 360)
        {
            case 0: return new Vector2(0f, -1f);
            case 90: return new Vector2(1f, 0f);
            case 180: return new Vector2(0f, 1f);
            default: return new Vector2(-1f, 0f);
        }
    }

    private static bool Walkable(Ship s, double x, double y)
    {
        Tile t = s.GetTileAtWorldCoords1((float)x, (float)y, false);
        return t != null && (t.coProps.HasCond("IsFloor") && !t.coProps.HasCond("IsWall") && !t.coProps.HasCond("IsObstruction") || At(s, x, y).Any(n => n.StartsWith("ItmDoor", StringComparison.Ordinal)));
    }

    /// <summary>Every tile a person can walk to from the station's lift, by its floors and doors.</summary>
    private static HashSet<string> Reach(Ship s)
    {
        Vector3 lift = Aboard[s].First(c => c.strCODef.StartsWith("ItmKioskTransit", StringComparison.Ordinal)).tf.position;
        var got = new HashSet<string>();
        var next = new Queue<Vector2>();
        // From the floor nearest to the lift's kiosk.
        next.Enqueue(s.aTiles.Select(t => (Vector2)t.tf.position).Where(p => Walkable(s, p.x, p.y) && !At(s, p.x, p.y).Any(n => n.StartsWith("ItmDoor", StringComparison.Ordinal))).OrderBy(p => Math.Abs(p.x - lift.x) + Math.Abs(p.y - lift.y)).First());
        got.Add(Key(next.Peek().x, next.Peek().y));
        while (next.Count > 0)
        {
            Vector2 p = next.Dequeue();
            foreach (Vector2 d in new[] { new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f) })
            {
                Vector2 q = p + d;
                if (Walkable(s, q.x, q.y) && got.Add(Key(q.x, q.y))) next.Enqueue(q);
            }
        }
        return got;
    }

    // ---------------------------------------------------------------- the checks

    private static void Defined()
    {
        Console.WriteLine("A. What the two counters are");
        Dictionary<string, string> testudo = DataHandler.dictGUIPropMaps[DataHandler.dictCOOverlays["ItmKioskTestudo01SVIR"].mapGUIPropMaps.Last()];
        string sign = torch.GetManifestResourceInfo(KioskOf + ".png") != null ? KioskOf : "ItmKioskSupplies01";
        Console.WriteLine("    the sign: " + (sign == KioskOf ? "the maker's own" : "the stock supply kiosk's, until the maker's own is in res/"));
        foreach (string st in Stations)
        {
            JsonCOOverlay o = DataHandler.dictCOOverlays[KioskOf + st];
            Dictionary<string, string> map = DataHandler.dictGUIPropMaps[o.mapGUIPropMaps.Last()];
            Check(Called(st) + ": the stock supply kiosk under its own name, with that sign, restocked, buying and selling as a stock Testudo kiosk", o.strCOBase == "ItmKioskSupplies01" && o.strImg == sign && o.strPortraitImg == sign && o.strNameFriendly == "Valadares"
                && map["strLoot"] == ListOf(st) && new[] { "strRestockCond", "strTicker", "strLootCTsBuy", "strLootCTsSell" }.All(x => map[x] == testudo[x]), string.Join(" ", map.Select(p => p.Key + "=" + p.Value).ToArray()));
            Check("  dollars, not a faction's money", !map.ContainsKey("strCurrency") && !map.ContainsKey("strFaction"));
            Check("  five tiles wide, and it holds any number of things", Shape(Base(o.strName).strItemDef).nWidthInTiles == 5 && Thing(o.strName).HasCond("IsInfiniteContainer"));
        }
        // Everything of the ring's, wherever it is listed: the maker's own lists, its counters', and no other.
        string[] ring = { "ItmTsRing", "ItmTsDeuteriumTank" };
        string[] lists = DataHandler.dictLoot.Values.Where(l => l != null && l.strType == "item" && !ring.Any(r => l.strName.StartsWith(r, StringComparison.Ordinal))
            && (l.aCOs ?? new string[0]).Concat(l.aLoots ?? new string[0]).SelectMany(x => x.Split('|')).Any(x => ring.Any(r => x.TrimStart('-').StartsWith(r, StringComparison.Ordinal)))).Select(l => l.strName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Check("nothing of the ring is in any list but its counters' two: no faction kiosk, no scrap kiosk, no wreck", lists.SequenceEqual(Stations.Select(ListOf).OrderBy(n => n, StringComparer.Ordinal)), string.Join(", ", lists));
    }

    private static void Stands()
    {
        Console.WriteLine("B. Standing them (the stations' own files)");
        foreach (string st in Stations)
        {
            string say = Called(st) + ": ";
            List<JsonItem> file = FileOf(st);
            Ship s = Station(st, file);
            string bare = Marks(s);
            Visit(s);
            Check(say + "a new game, or an old save visited: one", Kiosks(s).Count == 1);
            CondOwner k = Kiosks(s)[0];
            Check("  where it was meant to be, at " + Where(k), Where(k) == (st == Lab ? "-14,-10 turned 0" : "-9,30 turned 90"));
            Visit(s);
            Check("  a second pass adds none", Kiosks(s).Count == 1 && ReferenceEquals(Kiosks(s)[0], k));
            // Into a save and out of it, twice: the thing's own record as the game writes it (Ship.GetJsonItem).
            for (int load = 1; load <= 2; load++)
            {
                s = Station(st, file.Concat(Kiosks(s).Select(c => s.GetJsonItem(c))).ToList());
                Visit(s);
                Check("  after " + (load == 1 ? "a load" : "a second load") + " still that one, in its place", Kiosks(s).Count == 1 && Kiosks(s)[0].strID == k.strID && Where(Kiosks(s)[0]) == Where(k));
            }
            s = Station(st, file);
            Visit(s);
            Check("  the station made anew has one again", Kiosks(s).Count == 1);
            s.RemoveCO(Kiosks(s)[0]);
            Check("  and it leaves nothing behind it when it goes", Marks(s) == bare);

            // Each place in turn: what the game's fit does not ask.
            s = Station(st, file);
            HashSet<string> reach = Reach(s);
            var used = new List<string>();
            for (int i = 0; i < 4; i++)
            {
                Visit(s);
                if (Kiosks(s).Count == 0) break;
                k = Kiosks(s)[0];
                used.Add(Where(k));
                Vector2 f = Facing(k), along = new Vector2(f.y, f.x), mid = k.tf.position;
                Vector2[] own = Enumerable.Range(-2, 5).Select(n => mid + n * along).ToArray();
                string[] behind = own.Select(p => p - f).SelectMany(p => At(s, p.x, p.y)).Where(n => n.StartsWith("ItmWall", StringComparison.Ordinal) || n.StartsWith("ItmDoor", StringComparison.Ordinal)).ToArray();
                Check("  place " + (i + 1) + ", " + Where(k) + ": five tiles of wall behind it, and no door", behind.Length == 5 && behind.All(n => n.StartsWith("ItmWall", StringComparison.Ordinal)), List(behind));
                string[] under = own.SelectMany(p => At(s, p.x, p.y)).Where(n => !n.Contains("Floor") && !n.Contains("Conduit")).ToArray();
                Check("    it covers nothing of the station's but floor", under.Length == 0, List(under));
                Check("    all of its front can be walked to from the lift", own.All(p => reach.Contains(Key(p.x + f.x, p.y + f.y))));
                HashSet<string> with = Reach(s);
                Check("    and it cuts nobody off: every tile that could be walked to still can, but its own at most", reach.Where(p => !with.Contains(p)).All(p => own.Any(o => Key(o.x, o.y) == p)), reach.Count + " " + with.Count);
                s.RemoveCO(k);
                CondOwner crate = Thing("ItmCrate01"); crate.tf.position = mid;
                s.AddCO(crate, false);
            }
            Check("  with the first place taken it goes to the second, and with both taken there is none and nothing is left behind", used.Distinct().Count() == 2 && Kiosks(s).Count == 0 && s.GetMappedCos().Values.All(c => !c.strCODef.StartsWith(KioskOf, StringComparison.Ordinal)), string.Join("; ", used.ToArray()));
            Aboard[s].Where(c => c.strCODef == "ItmCrate01").ToList().ForEach(c => s.RemoveCO(c));
            Visit(s);
            Check("  once there is room it stands", Kiosks(s).Count == 1);

            // Docked or left: the game turns whole stations. The Labyrinth is half round from its file once it has been left (CrewSim.UndockShip, its nGridRotation).
            for (int q = 1; q < 4; q++)
            {
                s = Station(st, file, q, 37f, -12f);
                Visit(s);
                List<JsonItem> one = file.Concat(new[] { new JsonItem { strName = KioskOf + st, fX = st == Lab ? -14f : -9f, fY = st == Lab ? -10f : 30f, fRotation = st == Lab ? 0f : 90f } }).ToList();
                Ship like = Station(st, one, q, 37f, -12f);
                Check("  the station turned by " + q * 90 + " and moved: the same place in it", Kiosks(s).Count == 1 && Where(Kiosks(s)[0]) == Where(Kiosks(like)[0]) && Marks(s) == Marks(like), Kiosks(s).Count == 1 ? Where(Kiosks(s)[0]) + " for " + Where(Kiosks(like)[0]) : "none");
            }

            s = Station(st, file);
            breakNext = wantError = true; errors = 0;
            Visit(s);
            wantError = false;
            Check("  when the game fails halfway it is taken away whole", Kiosks(s).Count == 0 && errors == 1 && Marks(s) == bare);
            Visit(s);
            Check("  and the next visit stands it", Kiosks(s).Count == 1);
            s = Station(st, file.Where(i => !i.strName.StartsWith("ItmWall", StringComparison.Ordinal)).ToList());
            Visit(s);
            Check("  with no wall behind it, it does not stand", Kiosks(s).Count == 0);
            here[st] = Station(st, file);
            Visit(here[st]);
        }
        foreach (string other in new[] { "MTRS", "JATL" })
        {
            Ship s = Station(other, FileOf(other));
            Visit(s);
            Check("none at " + other, Kiosks(s).Count == 0);
        }
    }
    private static readonly Dictionary<string, Ship> here = new Dictionary<string, Ship>();
    private static bool wantError;
    private static int errors;
    private static string Marks(Ship s) { return string.Join("|", s.aTiles.Select(t => string.Join(",", t.coProps.mapConds.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + p.Value.fCount).ToArray())).ToArray()); }

    private static readonly Dictionary<string, Trader> traders = new Dictionary<string, Trader>();
    private static readonly string[] Parts = { "ItmTsRingLoose", "ItmTsRingManual", "ItmTsRingPumpLoose", "ItmTsRingBankLoose", "ItmTsRingMeterLoose", "ItmTsDeuteriumTankLoose" };

    private static void Restocks()
    {
        Console.WriteLine("C. Restocks (the game's own trader), and what a player pays");
        const int times = 4000;
        foreach (string st in Stations)
        {
            CondOwner kiosk = Kiosks(here[st])[0];
            Trader t = WatchTests.Alive<Trader>();
            WatchTests.Set(t, "COSelf", kiosk);
            WatchTests.Set(t, "mapZonesUs", new Dictionary<JsonZone, Ship>());
            Check(Called(st) + ": the trader takes its settings, sells the ring's parts and buys nothing", t.UpdateGPMs() && !t.CTBuy.Triggered(Thing(Parts[2])) && Parts.All(p => t.CTSell.Triggered(Thing(p))));
            traders[st] = t;
            var seen = Parts.ToDictionary(p => p, p => new int[8]);
            int plants = 0, partial = 0, strange = 0, most = 0;
            double lo = 9, hi = 0;
            for (int i = 0; i < times; i++)
            {
                t.DebugRestock();
                Dictionary<string, int> has = Shelf(kiosk);
                Func<string, int> n = p => { int v; return has.TryGetValue(p, out v) ? v : 0; };
                foreach (string p in Parts) seen[p][Math.Min(7, n(p))]++;
                if (n(Parts[0]) == 4 && n(Parts[1]) == 1 && n(Parts[2]) >= 2 && n(Parts[3]) >= 2 && n(Parts[4]) >= 1) plants++; else if (n(Parts[0]) != 0 || n(Parts[1]) != 0) partial++;
                strange += has.Keys.Count(p => !Parts.Contains(p));
                most = Math.Max(most, has.Values.Sum());
                double d = kiosk.GetCondAmount("DiscountSell"); lo = Math.Min(lo, d); hi = Math.Max(hi, d);
            }
            foreach (string p in Parts) Console.WriteLine("    " + p.PadRight(26) + string.Join(", ", Enumerable.Range(0, 8).Where(k => seen[p][k] > 0).Select(k => k + " on " + (100.0 * seen[p][k] / times).ToString("0.0") + "%").ToArray()));
            Func<string, int, double, bool> near = (p, k, share) => Math.Abs((double)seen[p][k] / times - share) < 0.03;
            Check("  never a ring without the rest of its plant, and nothing that is not Valadares's", partial == 0 && strange == 0, partial + " " + strange);
            Check("  always one deuterium tank", seen[Parts[5]][1] == times);
            if (st == Lab)
            {
                Check("  a whole plant at every restock", plants == times, plants.ToString());
                Check("  one or two spare pumps and banks, as often one as two, besides the plant's two of each", new[] { Parts[2], Parts[3] }.All(p => near(p, 3, 0.5) && near(p, 4, 0.5) && seen[p][3] + seen[p][4] == times));
                Check("  and one spare metering block", seen[Parts[4]][2] == times);
            }
            else
            {
                Check("  a whole plant on about one restock in four (" + (100.0 * plants / times).ToString("0.0") + " in 100)", Math.Abs((double)plants / times - 0.27) < 0.03);
                Check("  spare pumps and banks on half of them, one or two; a spare metering block on one in four", new[] { Parts[2], Parts[3] }.All(p => near(p, 0, 0.73 * 0.5) && near(p, 1, 0.73 * 0.25) && near(p, 2, 0.73 * 0.25 + 0.27 * 0.5) && near(p, 3, 0.27 * 0.25) && near(p, 4, 0.27 * 0.25)) && near(Parts[4], 0, 0.73 * 0.73) && near(Parts[4], 2, 0.27 * 0.27));
            }
            // A restock clears the shelf first, so a week unsold is the last day's goods and no more.
            Check("  " + times + " restocks with nothing sold never leave more than one restock's goods: " + most + " pieces at most, the manual among them", most <= 16 && seen[Parts[0]].Skip(5).Sum() == 0);
            double from = st == Lab ? 1.2 : 1.3, to = st == Lab ? 1.3 : 1.5;
            Check("  it charges " + from + " to " + to + " times (" + lo.ToString("0.000") + " to " + hi.ToString("0.000") + ")", lo >= from - 1e-6 && lo < from + 0.01 && hi <= to + 1e-6 && hi > to - 0.01);

            CondTrigger none = DataHandler.GetCondTrigger("TNever");
            Func<string, double> one = p => { CondOwner c = Thing(p); c.AddCondAmount("IsPristine", 1.0); return c.GetTotalPrice(none, false, null); };
            Func<double, string> range = p => "$" + (p * from).ToString("#,0") + " to $" + (p * to).ToString("#,0");
            double whole = 4 * one(Parts[0]) + 2 * one(Parts[2]) + 2 * one(Parts[3]) + one(Parts[4]);
            Console.WriteLine("    a whole set, new: " + range(whole) + "; the tank: " + range(one(Parts[5])));
            foreach (string p in Parts) Console.WriteLine("      " + p.PadRight(26) + range(one(p)).PadRight(24) + string.Join(" ", Thing(p).mapConds.Keys.Where(c => c.StartsWith("IsCategory", StringComparison.Ordinal)).ToArray()));
            Check("  a whole set lists at $236,000 and the tank at $9,600, and new goods are a quarter dearer, as the game has it", Math.Abs(whole / 1.25 - 236000) < 1 && Math.Abs(one(Parts[5]) / 1.25 - 9600) < 1, whole + " " + one(Parts[5]));
        }
    }

    /// <summary>What lies on a counter's shelf, the manual in a section's pocket counted too.</summary>
    private static Dictionary<string, int> Shelf(CondOwner kiosk)
    {
        var all = new List<CondOwner>();
        foreach (CondOwner c in kiosk.objContainer.ContainedCOs.Where(c => c.coStackHead == null).SelectMany(c => c.StackAsList)) { all.Add(c); if (c.objContainer != null) all.AddRange(c.objContainer.ContainedCOs); }
        return all.GroupBy(c => c.strCODef).ToDictionary(g => g.Key, g => g.Count());
    }

    private static void Sells()
    {
        Console.WriteLine("D. A whole plant bought to a trade zone on the player's ship (the game's own trade window)");
        CondOwner buyer = Thing("ItmCrate01");
        WatchTests.Set(buyer, "_strID", "player");
        StarSystem stars = (StarSystem)FormatterServices.GetUninitializedObject(typeof(StarSystem));
        stars.dictShips = Stations.ToDictionary(st => st, st => here[st]);
        CrewSim.system = stars;
        foreach (string st in Stations)
        {
            CondOwner shop = Kiosks(here[st])[0];
            Dictionary<string, int> had;
            do { traders[st].DebugRestock(); had = Shelf(shop); } while (!had.ContainsKey(Parts[0]));
            BarterZoneShip ship = Deck<BarterZoneShip>("MINE", 40, 40, 0f, 0f);
            Item floor = Shape(Base("ItmFloorLDPH01").strItemDef);
            for (int i = 0; i < ship.aTiles.Count; i++) { Vector2 at = ship.GetWorldCoordsAtTileIndex1(i); Lay(ship, floor, at.x, at.y, 1); }
            JsonZone zone = new JsonZone { strName = "Trade", strRegID = "MINE", aTiles = Enumerable.Range(0, 1600).Where(i => i % 40 > 1 && i % 40 < 38 && i / 40 > 1 && i / 40 < 38).ToArray() };
            GUITrade window = WatchTests.Alive<GUITrade>();
            Toggle on = WatchTests.Alive<Toggle>();
            WatchTests.Set(on, "m_IsOn", true);
            AccessTools.Field(typeof(GUITradeBase), "chkSellToZone").SetValue(window, on);
            AccessTools.Field(typeof(GUITradeBase), "_coUser").SetValue(window, buyer);
            self = shop;
            AccessTools.Field(typeof(GUITradeBase), "ctLootSpawnOK").SetValue(null, DataHandler.GetCondTrigger("TIsLootSpawnOK"));
            Func<string, int, IEnumerable<CondOwner>> cart = (kind, n) => shop.objContainer.ContainedCOs.Where(c => c.strCODef == kind).Take(n);
            List<string> want = cart(Parts[0], 4).Concat(cart(Parts[2], 2)).Concat(cart(Parts[3], 2)).Concat(cart(Parts[4], 1)).Concat(cart(Parts[5], 1)).Select(c => c.strID).ToList();
            double rate = shop.GetCondAmount("DiscountSell"), due = want.Sum(id => DataHandler.mapCOs[id].GetTotalPrice(traders[st].CTSell, false, null)) * rate;
            Check(Called(st) + ": ring, pumps, banks, metering block and tank, with the manual, come to $" + due.ToString("#,0") + " at " + rate.ToString("0.000"), Math.Abs(due / rate - 1.25 * (236000 + 9600) - 1258) < 2, (due / rate).ToString());
            string why = null;
            try { AccessTools.Method(typeof(GUITradeBase), "BuyItems").Invoke(window, new object[] { want, 1f, new Dictionary<JsonZone, Ship> { { zone, ship } } }); } catch (TargetInvocationException e) { why = e.InnerException.ToString(); }
            string got = string.Join(", ", Aboard[ship].GroupBy(c => c.strCODef).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Count() + " " + g.Key.Substring(5)).ToArray());
            Check(Called(st) + ": four sections, two pumps, two banks, the metering block and a tank lie in the zone, the manual in a section", why == null && got == "1 DeuteriumTankLoose, 2 RingBankLoose, 4 RingLoose, 1 RingMeterLoose, 2 RingPumpLoose"
                && Aboard[ship].Where(c => c.strCODef == Parts[0]).Sum(c => c.objContainer == null ? 0 : c.objContainer.ContainedCOs.Count(b => b.strCODef == Parts[1])) == 1, got + ". " + why);
            Dictionary<string, int> left = Shelf(shop);
            Check("  and the shelf is that much shorter", !left.ContainsKey(Parts[0]) && had.Values.Sum() - left.Values.Sum() == 11, had.Values.Sum() + " " + left.Values.Sum());
        }
    }
    private static CondOwner self;
    private static class Window
    {
        internal static bool Self(ref CondOwner __result) { __result = self; return false; }
        /// <summary>The buyer's own hands and pockets are full: only the zone takes goods.</summary>
        internal static bool Hands(CondOwner __instance, CondOwner __0, ref CondOwner __result)
        {
            if (__instance.strID != "player") return true;
            __result = __0;
            return false;
        }
    }

    /// <summary>The help the game gives a player who is one stock reactor part short comes from other traders (Trader.BonusReactorPart).</summary>
    private static void NoFavours()
    {
        foreach (string st in Stations)
        {
            CrewSim.coPlayer = Thing("ItmCrate01");
            WatchTests.Set(CrewSim.coPlayer, "_objShip", here[st]);
            MethodInfo asks = AccessTools.Method(typeof(Trader), "EvaluateReactorSpawn");
            bool ours = (bool)asks.Invoke(traders[st], null);
            Kiosks(here[st])[0].ZeroCondAmount("IsNotTradingReactorParts");
            bool stock = (bool)asks.Invoke(traders[st], null);
            Check(Called(st) + ": the game puts no other maker's reactor part on this shelf, as it may on a stock trader's", !ours && stock, ours + " " + stock);
        }
    }

    // ---------------------------------------------------------------- through the game's own frame

    private static void Frame()
    {
        Console.WriteLine("E. In every save, whichever drive it flies on");
        Type migration = torch.GetType("Torchship.Migration", true);
        object arrivals = migration.GetField("arrivals", Any).GetValue(null);
        CrewSim sim = WatchTests.Alive<CrewSim>();
        CrewSim.objInstance = sim;
        WatchTests.Set(sim, "_finishedLoading", true);
        CrewSim.coPlayer = Thing("ItmCrate01");
        bool torchOn = (bool)AccessTools.Property(torch.GetType("Torchship.TorchSwitch", true), "On").GetValue(null, null);
        foreach (string st in Stations)
        {
            Ship s = Station(st, FileOf(st));
            WatchTests.Set(s, "nLoadState", Ship.Loaded.Full);
            arrivals.GetType().GetMethod("Spawned", Any).Invoke(arrivals, new object[] { s, false, true });
            for (int i = 0; i < 5; i++) migration.GetMethod("Tick", Any).Invoke(null, null);
            Check(Called(st) + ": with the torch off, it stands a few quiet frames after the station has loaded", !torchOn && Kiosks(s).Count == 1, "torch " + torchOn + ", " + Kiosks(s).Count);
        }
    }

    private static int Main(string[] args)
    {
        torch = Assembly.LoadFrom(args[0]);
        Console.WriteLine("The ring reactor's maker's two counters");
        WatchTests.Engine();
        WatchTests.Home("ts-ring-shop-run");
        WatchTests.mono_add_internal_call("UnityEngine.Random::get_value", Marshal.GetFunctionPointerForDelegate(Value));
        WatchTests.mono_add_internal_call("UnityEngine.Random::Range", Marshal.GetFunctionPointerForDelegate(Range));
        WatchTests.mono_add_internal_call("UnityEngine.Random::RandomRangeFloat", Marshal.GetFunctionPointerForDelegate(Range));
        WatchTests.mono_add_internal_call("UnityEngine.Component::GetComponentFastPath_Injected", Marshal.GetFunctionPointerForDelegate(NoComponent));
        WatchTests.mono_add_internal_call("UnityEngine.Time::get_realtimeSinceStartup", Marshal.GetFunctionPointerForDelegate(Value));
        WatchTests.mono_add_internal_call("UnityEngine.Transform::GetParent_Injected", Marshal.GetFunctionPointerForDelegate(NoParent));
        WatchTests.mono_add_internal_call("UnityEngine.Transform::set_localPosition_Injected", Marshal.GetFunctionPointerForDelegate(NoMove));
        Debug.unityLogger.logHandler = new GameLog();
        string[] roots = args[1].Split(':');
        EquipmentTests.Load(roots);
        EquipmentTests.AdAspera(args[0]);
        DataHandler.dictCOOverlays = new Dictionary<string, JsonCOOverlay>();
        EquipmentTests.Read(roots, "cooverlays", DataHandler.dictCOOverlays);
        DataHandler.dictShips = new Dictionary<string, JsonShip>();
        EquipmentTests.Read(roots, "ships", DataHandler.dictShips);
        DataHandler.dictTickers = new Dictionary<string, JsonTicker>();
        EquipmentTests.Read(roots, "tickers", DataHandler.dictTickers);
        DataHandler.mapCOs = new Dictionary<string, CondOwner>();
        ManualLogSource log = new ManualLogSource("Torchship");
        log.LogEvent += (o, e) =>
        {
            if ((e.Level & (LogLevel.Error | LogLevel.Fatal)) != 0 && wantError) errors++;
            else if ((e.Level & (LogLevel.Error | LogLevel.Fatal | LogLevel.Warning)) != 0) Check("nothing goes wrong inside the mod", false, Convert.ToString(e.Data));
        };
        string why = (string)torch.GetType("Torchship.Equipment", true).GetMethod("Make", Any).Invoke(null, new object[] { true });
        Check("the mod makes its parts", why == null, why);
        torch.GetType("Torchship.Plugin", true).GetField("Log", Any).SetValue(null, log);
        // In the order Equipment.Define has them, and twice, as a reload of the data would.
        foreach (string t in new[] { "Availability", "Yards", "RingShop", "RingShop" }) torch.GetType("Torchship." + t, true).GetMethod("Define", Any).Invoke(null, null);
        goOver = torch.GetType("Torchship.RingShop", true).GetMethod("GoOver", Any);

        Harmony h = new Harmony("test.stubs");
        Action<Type, MethodBase, string> put = (from, m, name) => { if (m == null) throw new Exception("no such routine for " + name); h.Patch(m, new HarmonyMethod(from.GetMethod(name, Any)) { priority = Priority.Last }); };
        Action<MethodBase, string> stub = (m, name) => put(typeof(Stubs), m, name);
        stub(AccessTools.PropertyGetter(typeof(Container), "CO"), "Owner");
        stub(AccessTools.Method(typeof(Container), "SetIsInContainer"), "Into");
        stub(AccessTools.Method(typeof(Container), "ClearIsInContainer"), "OutOf");
        stub(AccessTools.Method(typeof(Container), "Redraw"), "Skip");
        foreach (MethodInfo m in typeof(Transform).GetMethods().Where(m => m.Name == "SetParent")) stub(m, "Skip");
        foreach (string n in new[] { "ValidateParent", "ValidateParentRecursive", "AddMass", "GetTotalMass", "UpdateAppearance", "AddTicker", "GetInteractionCurrent" }) stub(AccessTools.Method(typeof(CondOwner), n), "Skip");
        typeof(MonoSingleton<GUIRenderTargets>).GetFields(Any).First(f => f.FieldType == typeof(GUIRenderTargets)).SetValue(null, WatchTests.Alive<GUIRenderTargets>());
        stub(AccessTools.Method(typeof(GUIRenderTargets), "UpdateFaces"), "Skip");
        stub(AccessTools.PropertySetter(typeof(CondOwner), "Visible"), "Skip");
        stub(AccessTools.PropertyGetter(typeof(CondOwner), "Visible"), "Yes");
        stub(AccessTools.PropertySetter(typeof(CondOwner), "ship"), "ShipOf");
        stub(AccessTools.Method(typeof(CondOwner), "Destroy"), "Gone");
        stub(AccessTools.Method(typeof(CondOwner), "LogMessage"), "Log");
        stub(AccessTools.Method(typeof(DataHandler), "GetCondOwner", new[] { typeof(string) }), "MakeOne");
        stub(typeof(DataHandler).GetMethods().First(m => m.Name == "GetCondOwner" && m.GetParameters().Length == 8), "MakeOne");
        stub(AccessTools.Method(typeof(DataHandler), "GetString", new[] { typeof(string), typeof(bool) }) ?? typeof(DataHandler).GetMethods().First(m => m.Name == "GetString"), "Text");
        stub(AccessTools.Method(typeof(Item), "RotateCW"), "Turn");
        stub(AccessTools.Method(typeof(Item), "GetZPos"), "Zero");
        stub(AccessTools.Method(typeof(Item), "ResetTransforms"), "Skip");
        stub(AccessTools.Method(typeof(Ship), "AddCO", new[] { typeof(CondOwner), typeof(bool) }), "Joins");
        stub(AccessTools.Method(typeof(BarterZoneShip), "AddCO", new[] { typeof(CondOwner), typeof(bool) }), "Joins");
        stub(AccessTools.Method(typeof(Ship), "RemoveCO"), "Leaves");
        stub(AccessTools.Method(typeof(BarterZoneShip), "RemoveCO"), "Leaves");
        stub(AccessTools.Method(typeof(Ship), "GetCOsAtWorldCoords1"), "Here");
        stub(AccessTools.Method(typeof(Ship), "GetAllDockedShips"), "NoShips");
        stub(AccessTools.Method(typeof(Ship), "LogAdd"), "Skip");
        stub(AccessTools.Method(typeof(Trader), "RemoveOwnedShips"), "Skip");
        stub(AccessTools.PropertyGetter(typeof(StarSystem), "sUTCEpoch"), "Skip");
        CrewSim.inventoryGUI = GUIInventory.instance = WatchTests.Alive<GUIInventory>();
        stub(AccessTools.Method(typeof(GUIInventory), "RemoveAndDestroy"), "Skip");
        stub(AccessTools.Method(typeof(GUITrade), "RecordTransaction"), "Sold");
        put(typeof(Window), AccessTools.PropertyGetter(typeof(GUIData), "COSelf"), "Self");
        put(typeof(Window), AccessTools.Method(typeof(CondOwner), "AddCO"), "Hands");

        Defined();
        Stands();
        Restocks();
        Sells();
        NoFavours();
        Frame();
        Check("the game itself logged nothing wrong", GameLog.Bad.Count == 0, List(GameLog.Bad));
        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
