// The two counters at Titan Shipyards (Torchship/Torch/Game/Yards.cs): Torchship's own code as built, with the game's own
// data, station file, loot lists, trader, trade window and stacking. Stood in for: the engine (where things are, what is
// drawn), making a part (a bare one with its definition's conditions and stack size), a ship's list of what is aboard and what
// stands on each tile, which are laid here from the same definitions the game lays them from. Run by tools/torchship-tests.sh.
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

internal static class YardsRun
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Hull = "ItmTsKioskLangdonPhillips", Refit = "ItmTsKioskTitanYards", HullList = "ItmTsYardLangdonPhillips", RefitList = "ItmTsYardTitanYards";
    private const string Wall = "ItmWallLDPH01Loose", Floor = "ItmFloorLDPH01Loose", PlainWall = "ItmWallTSDO01Loose", PlainFloor = "ItmFloorTSDO01Loose", Conduit = "ItmConduit01Loose";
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
    private static readonly System.Random dice = new System.Random(20261227);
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
        if (co.HasCond("IsInfiniteContainer"))
        {
            Container c = WatchTests.Alive<Container>();
            WatchTests.Set(c, "aCOs", Activator.CreateInstance(typeof(Container).GetField("aCOs", Any).FieldType));
            WatchTests.Set(c, "co", co);
            c.gridLayout = new Ostranauts.Inventory.GridLayout(1, 1);
            c.bAllowStacking = true;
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

    // ---------------------------------------------------------------- the station

    private static Dictionary<string, int> Counts(string list)
    {
        Loot l = DataHandler.GetLoot(list);
        return l.aCOs.Concat(l.aLoots).ToDictionary(x => x.Substring(0, x.IndexOf('=')), x => int.Parse(x.Substring(x.LastIndexOf('x') + 1)));
    }

    /// <summary>Titan Shipyards as its file has it: everything's marks on the tiles, and the lift itself.</summary>
    private static Ship Yard(Func<JsonItem, bool> skip = null)
    {
        JsonShip file = DataHandler.dictShips["Station_SVIR_Shipyard"];
        List<JsonItem> all = file.aItems.Where(i => i.strParentID == null && i.strSlotParentID == null && Base(i.strName) != null && (skip == null || !skip(i))).ToList();
        int left = (int)Math.Floor(all.Min(i => i.fX)) - 6, right = (int)Math.Ceiling(all.Max(i => i.fX)) + 6, low = (int)Math.Floor(all.Min(i => i.fY)) - 6, top = (int)Math.Ceiling(all.Max(i => i.fY)) + 6;
        Ship s = Deck<Ship>("SVIR_Shipyard", right - left + 1, top - low + 1, left, top);
        foreach (JsonItem i in all)
        {
            JsonCondOwner b = Base(i.strName);
            if (b.strItemDef == null || !DataHandler.dictItemDefs.ContainsKey(b.strItemDef)) continue;
            Item shape = Shape(b.strItemDef);
            shape.fLastRotation = i.fRotation;
            Lay(s, shape, i.fX, i.fY, 1);
            if (i.strName != "ItmKioskTransit03b") continue;
            CondOwner lift = Thing(i.strName);
            lift.tf.position = new Vector3(i.fX, i.fY, 0f);
            WatchTests.Set(lift, "_objShip", s);
            s.GetMappedCos()[lift.strID] = lift; Aboard[s].Add(lift);
        }
        return s;
    }

    private static MethodInfo goOver;
    private static void Visit(Ship s) { goOver.Invoke(null, new object[] { s }); }
    private static List<CondOwner> Kiosks(Ship s, string kind = null) { return Aboard[s].Where(c => kind == null ? c.strCODef == Hull || c.strCODef == Refit : c.strCODef == kind).ToList(); }
    private static string Where(CondOwner c) { return c.tf.position.x.ToString("0.#") + "," + c.tf.position.y.ToString("0.#") + " turned " + c.Item.fLastRotation.ToString("0"); }

    // ---------------------------------------------------------------- the checks

    private static void Defined(string[] roots)
    {
        Console.WriteLine("A. What the two counters are and hold");
        CondTrigger barter = DataHandler.GetCondTrigger("TIsBarter"), sells = DataHandler.GetCondTrigger("TIsBarterChargen"), spawns = DataHandler.GetCondTrigger("TIsLootSpawnOK");
        var testudo = DataHandler.dictGUIPropMaps[DataHandler.dictCOOverlays["ItmKioskTestudo01SVIR"].mapGUIPropMaps.Last()];
        foreach (string k in new[] { Hull, Refit })
        {
            bool hull = k == Hull;
            string list = hull ? HullList : RefitList, name = hull ? "The hull counter" : "The refit counter";
            JsonCOOverlay o = DataHandler.dictCOOverlays[k];
            var map = DataHandler.dictGUIPropMaps[o.mapGUIPropMaps.Last()];
            Check(name + " is stock's supply kiosk with its own sign, restocked, buying and selling as stock's Testudo kiosk is", o.strCOBase == DataHandler.dictCOOverlays["ItmKioskTestudo01SVIR"].strCOBase && o.strImg == k && o.strCondLoot == "Blank"
                && map["strLoot"] == list && new[] { "strRestockCond", "strTicker", "strLootCTsBuy", "strLootCTsSell" }.All(x => map[x] == testudo[x]), string.Join(" ", map.Select(p => p.Key + "=" + p.Value).ToArray()));
            Check(name + "'s kiosk is five tiles wide", Shape(Base(k).strItemDef).nWidthInTiles == 5);
            Dictionary<string, int> n = Counts(list);
            List<string> parts = DataHandler.GetLoot(list).aCOs.Select(x => x.Substring(0, x.IndexOf('='))).ToList();
            Check(name + ": every part exists", parts.All(p => Base(p) != null), List(parts.Where(p => Base(p) == null)));
            Check(name + ": every console module has its list", DataHandler.GetLoot(list).aLoots.All(x => DataHandler.dictLoot.ContainsKey(x.Substring(0, x.IndexOf('=')))));
            List<string> bad = parts.Where(p => Base(p) != null).Where(p => { CondOwner c = Thing(p); return !barter.Triggered(c) || !sells.Triggered(c) || !spawns.Triggered(c); }).ToList();
            Check(name + ": the game will show and sell every one of them", bad.Count == 0, List(bad));
            string[] rivals = { "Gong", "Obuya", "Tsukuyo", "Bellandi", "Himeji" }, kinds = { "Rail", "Ring", "Breech", "Electrojet", "Jiko", "Saetta", "Nue", "Heater", "Orochi" };
            Func<string, string> words = p => { JsonCOOverlay ov; JsonCondOwner b = Base(p); return DataHandler.dictCOs.ContainsKey(p) || !DataHandler.dictCOOverlays.TryGetValue(p, out ov) ? b.strNameFriendly + " " + b.strNameShort + " " + b.strDesc : ov.strNameFriendly + " " + ov.strNameShort + " " + ov.strDesc; };
            List<string> theirs = n.Keys.Where(p => kinds.Any(r => p.StartsWith("ItmTs" + r, StringComparison.Ordinal)) || Base(p) != null && rivals.Any(r => words(p).Contains(r))).ToList();
            Check(name + ": nothing of Great Gong, Obuya, Tsukuyo or Bellandi, no ring or rail part, no electric jet or heater", theirs.Count == 0, List(theirs.Select(t => t + " (" + words(t) + ")")));
            int pieces = n.Values.Sum();
            Check(name + " holds " + pieces + " pieces of " + n.Count + " kinds, about the 1,150 of stock's Testudo kiosk at the mall or fewer", pieces <= 1200);
        }
        Dictionary<string, int> h = Counts(HullList);
        Check("one visit is the largest 20x30 hull in Testudo's plain plate: 120 walls, 333 floors, 123 conduits", h[PlainWall] >= 120 && h[PlainFloor] >= 333 && h[Conduit] >= 123);
        Check("and the smallest one's 51 walls and 185 floors in Langdon-Phillips' own", h[Wall] >= 51 && h.Where(p => p.Key.StartsWith("ItmFloorLDPH", StringComparison.Ordinal)).Sum(p => p.Value) >= 185);
        foreach (string p in new[] { "ItmDoor01ClosedLoose", "ItmDoor05ClosedLoose", "ItmDockSys03ClosedLoose", "ItmWallWindow1x1Loose", "ItmHullPatch01" }) Check("a few of " + p, h.ContainsKey(p) && h[p] > 1);
        // Read from the files, so that nothing the mod adds to other lists counts.
        var raw = new Dictionary<string, Loot>(); EquipmentTests.Read(roots, "loot", raw);
        List<string> strays = DataHandler.dictLoot.Values.Where(l => l.strName != HullList && l.strName != RefitList && l.aCOs != null && l.aCOs.Concat(l.aLoots ?? new string[0]).Any(x => x.Contains("ItmTsYard") || x.Contains("ItmTsKiosk"))).Select(l => l.strName).ToList();
        Check("no other list holds the counters or their stock lists", strays.Count == 0 && !raw.Keys.Any(k => k.StartsWith("ItmTsYard", StringComparison.Ordinal)), List(strays));
    }

    private static void Sets()
    {
        Console.WriteLine("B. A whole refit in one visit (what each job takes, asked of the game's own install jobs)");
        Dictionary<string, int> shelf = Counts(RefitList);
        Action<string, Dictionary<string, int>, int> set = (what, jobs, times) =>
        {
            Dictionary<string, int> left = new Dictionary<string, int>(shelf);
            string missing = null;
            foreach (var j in jobs)
            {
                List<JsonInstallable> all = DataHandler.dictInstallables.Values.Where(i => i.strJobType == "install" && i.aLootCOs != null && i.aLootCOs.Contains(j.Key) && i.aInputs != null && i.aInputs.Length > 0).ToList();
                if (all.Count == 0) { missing = "no job makes " + j.Key; break; }
                foreach (string input in all[0].aInputs)
                {
                    CondTrigger ct = DataHandler.GetCondTrigger(input.Substring(0, input.IndexOf('=')));
                    int wants = int.Parse(input.Substring(input.LastIndexOf('x') + 1)) * j.Value * times;
                    foreach (string p in left.Keys.ToList())
                    {
                        if (wants == 0) break;
                        if (Base(p) == null || left[p] == 0 || !ct.Triggered(Thing(p))) continue;
                        int take = Math.Min(wants, left[p]); left[p] -= take; wants -= take;
                    }
                    if (wants > 0) missing = wants + " short of " + input + " for " + j.Key;
                }
            }
            Check(what, missing == null, missing);
        };
        Dictionary<string, int> reactor = new Dictionary<string, int>
        {
            { "ItmFusionReactorCore01Off", 1 }, { "ItmFusionFieldCoils01Off", 1 }, { "ItmFusionCorePump01Off", 1 }, { "ItmFusionPelletFeeder01Off", 2 }, { "ItmFusionLaserArray01Off", 4 }, { "ItmFusionCryoPump01Off", 4 },
            { "ItmFusionFuelRegulator01Off", 1 }, { "ItmFusionMHDGenerator01", 1 }, { "ItmCanisterLHe01", 1 }, { "ItmCanisterLHe02", 1 }, { "ItmCanisterLH02", 1 },
        };
        set("one whole Sulaiman plant", reactor, 1);
        reactor["ItmCanisterLH03"] = reactor["ItmCanisterLH02"]; reactor.Remove("ItmCanisterLH02");
        set("a second one beside it", reactor, 2);
        foreach (string mod in new[] { "TorchDrive", "CoursePlot", "EngineMode", "Reserves" }) Check("the console's " + mod + " module", shelf["ItmNavMod" + mod] >= 1);
        Check("its capacitor and its manual", shelf["ItmCapacitor01Loose"] >= 1 && shelf["ItmBookFusionManual01"] >= 1);
        // The jets of a salvage tug (up to four) and of a heavy tug (eight two-wide), with the intakes and gas canisters stock's own have.
        foreach (string jet in new[] { "ItmTsSerenadeLoose", "ItmTsPeroxideJetLoose" })
            Check("a heavy tug's eight " + jet + ", six intakes and eight nitrogen canisters", shelf[jet] >= 8 && shelf["ItmRCSDistro02Loose"] >= 6 && shelf["ItmRTAN2Loose"] >= 8);
        Check("a peroxide intake for every two Cobs, and a tank for every one", shelf["ItmTsPeroxideIntakeLoose"] * 2 >= shelf["ItmTsPeroxideJetLoose"] && shelf["ItmTsPeroxideTankLoose"] >= shelf["ItmTsPeroxideJetLoose"]);
        Check("four Shires for a big ship", shelf["ItmTsShireLoose"] >= 4);
    }

    private static CondOwner shop;
    private static Trader trader;
    private static void Restocks()
    {
        Console.WriteLine("D. A restock (the game's own trader), and what a player pays");
        shop = Thing(Hull);
        WatchTests.Set(shop, "_objShip", Yard0);
        foreach (string k in new[] { Hull, Refit })
        {
            CondOwner kiosk = k == Hull ? shop : Thing(Refit);
            WatchTests.Set(kiosk, "_objShip", Yard0);
            Trader t = WatchTests.Alive<Trader>();
            WatchTests.Set(t, "COSelf", kiosk);
            WatchTests.Set(t, "mapZonesUs", new Dictionary<JsonZone, Ship>());
            Check(k + ": the trader takes its settings", t.UpdateGPMs());
            Check(k + ": it buys nothing, as a Testudo kiosk", !t.CTBuy.Triggered(Thing(Wall)) && t.CTSell.Triggered(Thing(Wall)));
            Dictionary<string, int> wants = Counts(k == Hull ? HullList : RefitList);
            foreach (string which in new[] { "first", "second" })
            {
                t.DebugRestock();
                Dictionary<string, int> has = kiosk.objContainer.ContainedCOs.Where(c => c.coStackHead == null).SelectMany(c => c.StackAsList).GroupBy(c => c.strCODef).ToDictionary(g => g.Key, g => g.Count());
                List<string> off = wants.Where(w => !w.Key.StartsWith("ItmNavMod", StringComparison.Ordinal) && (!has.ContainsKey(w.Key) || has[w.Key] != w.Value)).Select(w => w.Key + " " + (has.ContainsKey(w.Key) ? has[w.Key] : 0) + " for " + w.Value).ToList();
                Check(k + ": the " + which + " restock leaves the whole list on the shelf and no more", off.Count == 0 && has.Values.Sum() == wants.Values.Sum(), List(off) + " (" + has.Values.Sum() + " pieces, " + wants.Values.Sum() + " listed)");
            }
            double lo = 9, hi = 0;
            for (int i = 0; i < 200; i++) { AccessTools.Method(typeof(Trader), "UpdateDiscounts").Invoke(t, null); double d = kiosk.GetCondAmount("DiscountSell"); lo = Math.Min(lo, d); hi = Math.Max(hi, d); }
            Check(k + ": it charges 1.2 to 1.3 times (" + lo.ToString("0.00") + " to " + hi.ToString("0.00") + " in 200 restocks)", lo >= 1.2 - 1e-6 && hi <= 1.3 + 1e-6 && hi - lo > 0.05);
            List<CondOwner> piles = kiosk.objContainer.ContainedCOs.Where(c => c.coStackHead == null).ToList();
            Console.WriteLine("    " + k + ": " + piles.Sum(c => c.StackCount) + " pieces lie in " + piles.Count + " piles");
            if (k == Hull) trader = t;
        }
        CondTrigger none = DataHandler.GetCondTrigger("TNever");
        Console.WriteLine("    paid for one, new, at 1.2 and at 1.3 times:");
        foreach (string p in Counts(HullList).Keys.Concat(Counts(RefitList).Keys).Where(x => Base(x) != null).Distinct())
        {
            CondOwner c = Thing(p); c.AddCondAmount("IsPristine", 1.0);
            double one = c.GetTotalPrice(none, false, null);
            Console.WriteLine("      " + p.PadRight(34) + (one * 1.2).ToString("#,0").PadLeft(9) + (one * 1.3).ToString("#,0").PadLeft(9));
            if (p == Wall) Check("a new wall is a quarter over its own price before the counter's factor", Math.Abs(one - 1.25 * c.GetCondAmount("StatBasePrice")) < 0.01, one.ToString());
        }
    }
    private static Ship Yard0;

    private static void Stands()
    {
        Console.WriteLine("C. Standing them in the hall (the station's own file)");
        Ship s = Yard();
        Visit(s);
        Check("a new game, or an old save visited: one of each", Kiosks(s, Hull).Count == 1 && Kiosks(s, Refit).Count == 1);
        foreach (CondOwner k in Kiosks(s)) Console.WriteLine("    " + k.strCODef + " at " + Where(k));
        List<string> before = Kiosks(s).Select(c => c.strID).ToList();
        Visit(s);
        Check("a second visit, or the save loaded again, adds none", Kiosks(s).Select(c => c.strID).SequenceEqual(before));
        CondOwner gone = Kiosks(s, Refit)[0];
        s.RemoveCO(gone);
        Visit(s);
        Check("with one gone, only that one comes back, in the same place", Kiosks(s, Hull).Count == 1 && Kiosks(s, Refit).Count == 1 && Kiosks(s, Hull)[0].strID == before.First(b => b.StartsWith(Hull, StringComparison.Ordinal)) && Where(Kiosks(s, Refit)[0]) == Where(gone));
        Visit(s = Yard());
        Check("the station made anew has both again", Kiosks(s).Count == 2);
        Ship other = Deck<Ship>("SVIR", 40, 40, -20f, 20f);
        Visit(other);
        Check("no other station gets one", Kiosks(other).Count == 0);

        // Each place taken in turn by something left on its middle tile.
        Vector3 lift = Aboard[s].First(c => c.strCODef == "ItmKioskTransit03b").tf.position;
        s = Yard();
        HashSet<string> used = new HashSet<string>();
        int found = 0;
        for (int i = 0; i < 9; i++)
        {
            Visit(s);
            List<CondOwner> now = Kiosks(s);
            if (now.Count == 0) break;
            foreach (CondOwner k in now)
            {
                if (used.Add(Where(k))) found++;
                Vector3 at = k.tf.position;
                s.RemoveCO(k);
                CondOwner crate = Thing("ItmCrate01"); crate.tf.position = at;
                s.AddCO(crate, false);
            }
        }
        Check("with its first place taken a counter goes to the next: all seven places do", found == 7, found + ": " + string.Join("; ", used.ToArray()));
        Check("with every place taken there is none, and nothing is left behind", Kiosks(s).Count == 0 && s.GetMappedCos().Values.All(c => c.strCODef != Hull && c.strCODef != Refit));
        Aboard[s].Where(c => c.strCODef == "ItmCrate01").ToList().ForEach(c => s.RemoveCO(c));
        Visit(s);
        Check("once there is room they stand", Kiosks(s).Count == 2);

        s = Yard();
        string tiles = Marks(s);
        breakNext = true;
        wantError = true;
        Visit(s);
        wantError = false;
        Check("when the game fails halfway, that counter is taken away whole and the other still stands", Kiosks(s).Count == 1 && errors == 1);
        s.RemoveCO(Kiosks(s)[0]);
        Check("and the tiles are as they were", Marks(s) == tiles);
        Visit(s);
        Check("and the next visit stands both", Kiosks(s).Count == 2);

        s = Yard(i => i.strName.StartsWith("ItmWall", StringComparison.Ordinal));
        Visit(s);
        Check("with no wall behind them they do not stand", Kiosks(s).Count == 0);
        Yard0 = Yard();
        Visit(Yard0);
    }
    private static bool wantError;
    private static int errors;
    private static string Marks(Ship s) { return string.Join("|", s.aTiles.Select(t => string.Join(",", t.coProps.mapConds.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + p.Value.fCount).ToArray())).ToArray()); }

    private static void Delivers()
    {
        Console.WriteLine("E. Testudo walls and floors sent to a trade zone on a ship at Cassini (the game's own trade window and stacking)");
        CondOwner buyer = Thing(Wall);
        WatchTests.Set(buyer, "_strID", "player");
        // Where they lie: the yard and Cassini Spaceport ride one orbit round Titan, in star_system.json, so they are at one place.
        Ship cassini = Deck<Ship>("SVIR", 1, 1, 0f, 0f), mine = Deck<Ship>("MINE", 1, 1, 0f, 0f);
        foreach (Ship x in new[] { cassini, Yard0, mine }) { AccessTools.Property(typeof(Ship), "objSS").SetValue(x, FormatterServices.GetUninitializedObject(typeof(ShipSitu)), null); x.objSS.bIsBO = x != mine; }
        WatchTests.Set(cassini, "aDockingPorts", new List<string> { "port" });
        StarSystem stars = (StarSystem)FormatterServices.GetUninitializedObject(typeof(StarSystem));
        stars.dictShips = new Dictionary<string, Ship> { { "SVIR", cassini }, { "SVIR_Shipyard", Yard0 }, { "MINE", mine } };
        WatchTests.Set(stars, "dictShipOwners", new Dictionary<string, string> { { "MINE", "player" } });
        CrewSim.system = stars;
        Docked = new List<Ship> { mine };
        List<string> ships = Ship.GetOwnedDockedShips(buyer, Yard0, true);
        Docked = new List<Ship>();
        Check("the window at the yard offers the player's ship docked at Cassini", ships.SequenceEqual(new[] { "MINE" }) || ships.Distinct().SequenceEqual(new[] { "MINE" }), List(ships));

        // The ship's own floor, and a trade zone of so many clear tiles on it.
        foreach (int[] order in new[] { new[] { 100, 200, 0, 60 }, new[] { 100, 200, 0, 59 }, new[] { 120, 333, 123, 116 } })
        {
            int tiles = order[3];
            trader.DebugRestock();
            BarterZoneShip ship = Deck<BarterZoneShip>("MINE", 12, 12, 0f, 0f);
            Item floor = Shape(Base("ItmFloorLDPH01").strItemDef);
            for (int i = 0; i < ship.aTiles.Count; i++) { Vector2 at = ship.GetWorldCoordsAtTileIndex1(i); Lay(ship, floor, at.x, at.y, 1); }
            JsonZone zone = new JsonZone { strName = "Trade", strRegID = "MINE", aTiles = Enumerable.Range(0, tiles).Select(i => i + 12).ToArray() };
            GUITrade window = WatchTests.Alive<GUITrade>();
            Toggle on = WatchTests.Alive<Toggle>();
            WatchTests.Set(on, "m_IsOn", true);
            AccessTools.Field(typeof(GUITradeBase), "chkSellToZone").SetValue(window, on);
            AccessTools.Field(typeof(GUITradeBase), "_coUser").SetValue(window, buyer);
            self = shop;
            AccessTools.Field(typeof(GUITradeBase), "ctLootSpawnOK").SetValue(null, DataHandler.GetCondTrigger("TIsLootSpawnOK"));
            // A row of the window holds its goods in this order: the piles from the last, each its top one and then the rest from the bottom.
            Func<string, int, List<string>> cart = (kind, n) => shop.objContainer.ContainedCOs.Where(c => c.coStackHead == null && c.strCODef == kind).Reverse().SelectMany(c => new[] { c }.Concat(c.aStack)).Take(n).Select(c => c.strID).ToList();
            List<string> ids = cart(PlainWall, order[0]).Concat(cart(PlainFloor, order[1])).Concat(cart(Conduit, order[2])).ToList();
            shorted = 0;
            object[] args = { ids, 1f, new Dictionary<JsonZone, Ship> { { zone, ship } } };
            string why = null;
            try { AccessTools.Method(typeof(GUITradeBase), "BuyItems").Invoke(window, args); } catch (TargetInvocationException e) { why = e.InnerException.ToString(); }
            List<CondOwner> heads = Aboard[ship].Where(c => c.coStackHead == null).ToList();
            Func<string, int> came = kind => heads.Where(c => c.strCODef == kind).Sum(c => c.StackCount), piles = kind => heads.Count(c => c.strCODef == kind);
            string said = came(PlainWall) + " walls in " + piles(PlainWall) + " piles, " + came(PlainFloor) + " floors in " + piles(PlainFloor) + ", " + came(Conduit) + " conduits in " + piles(Conduit) + ", " + shorted + " refusals. " + why;
            if (tiles != 59)
            {
                Check(order[0] + " walls, " + order[1] + " floors and " + order[2] + " conduits all arrive in a zone of " + tiles + " tiles, in fives", why == null && came(PlainWall) == order[0] && came(PlainFloor) == order[1] && came(Conduit) == order[2]
                    && piles(PlainWall) == (order[0] + 4) / 5 && piles(PlainFloor) == (order[1] + 4) / 5 && piles(Conduit) == (order[2] + 4) / 5, said);
                Check("each pile on a tile of its own inside the zone", heads.Select(c => ship.GetTileIndexAtWorldCoords(c.tf.position.x, c.tf.position.y)).Distinct().Count(i => zone.aTiles.Contains(i)) == tiles);
                Check("the shelf is that much shorter", shop.objContainer.ContainedCOs.Where(c => c.coStackHead == null && c.strCODef == PlainWall).Sum(c => c.StackCount) == Counts(HullList)[PlainWall] - order[0]);
            }
            // The window has no line of text here to say so in, and stops at that.
            else Check("one tile short, 295 arrive and the window stops at the next floor to say there is no room", shorted == 1 && came(PlainWall) == 100 && came(PlainFloor) == 195 && why != null && why.Contains("NullReferenceException") && heads.Count == 59, said);
        }
    }
    private static CondOwner self;
    private static int shorted;
    private static class Window
    {
        internal static bool Self(ref CondOwner __result) { __result = self; return false; }
        /// <summary>The buyer's own hands and pockets are full: only the zone takes goods. The kiosk is itself.</summary>
        internal static bool Hands(CondOwner __instance, CondOwner __0, ref CondOwner __result)
        {
            if (__instance.strID != "player") return true;
            shorted++; __result = __0;
            return false;
        }
    }

    private static void Piles()
    {
        Console.WriteLine("F. Walls that lie in fives");
        string[] walls = DataHandler.dictCOOverlays.Values.Where(o => o.strCOBase == "ItmWall1x1Loose" || o.strCOBase == "ItmWallPlastic1x1Loose").Select(o => o.strName).Concat(new[] { "ItmWall1x1Loose", "ItmWallPlastic1x1Loose" }).ToArray();
        Check("every maker's plain loose wall (" + walls.Length + ") lies in piles of five, with the two actions stock's floors have", walls.All(w => Base(w).nStackLimit == 5 && Base(w).aInteractions.Contains("DropItemStack") && Base(w).aInteractions.Contains("PickupItemStack")));
        foreach (string w in new[] { "ItmWallAero1x1Loose", "ItmWallAero1x1SqLoose", "ItmWall1x1", "ItmWallPlastic1x1" }) Check(w + " is left as it was", Base(w).nStackLimit <= 1 && !(Base(w).aInteractions ?? new string[0]).Contains("PickupItemStack"));
        CondTrigger job = DataHandler.GetCondTrigger(DataHandler.dictInstallables.Values.First(i => i.strJobType == "install" && i.aLootCOs != null && i.aLootCOs.Contains("ItmWall1x1")).aInputs[0].Split('=')[0]);
        Check("the job that fits a wall still takes one of it", job.Triggered(Thing("ItmWall1x1Loose")) && DataHandler.dictInstallables.Values.First(i => i.strJobType == "install" && i.aLootCOs != null && i.aLootCOs.Contains("ItmWall1x1")).aInputs[0].EndsWith("x1", StringComparison.Ordinal));

        Ship s = Deck<Ship>("S", 5, 5, 0f, 0f);
        List<CondOwner> six = Enumerable.Range(0, 6).Select(i => { CondOwner c = Thing(Wall); c.tf.position = new Vector3(1f, -1f, 0f); s.AddCO(c, false); return c; }).ToList();
        six[2].AddCondAmount("StatDamage", 3.0);
        CondOwner head = six[0];
        for (int i = 1; i < 5; i++) { if (head.StackCO(six[i]) != null) throw new Exception("the wall would not pile"); head = six[i].coStackHead ?? head; if (head.coStackHead != null) head = head.coStackHead; }
        head = six.Take(5).First(c => c.coStackHead == null);
        Check("five pile and a sixth does not", head.StackCount == 5 && head.StackCO(six[5]) == six[5]);
        Check("another maker's wall does not pile with them", head.CanStackOnItem(Thing("ItmWallTSDO01Loose")) == 0);
        Check("each keeps its own wear", head.StackAsList.Count(c => c.GetCondAmount("StatDamage") == 3.0) == 1);
        CondOwner rest = head.PopHeadFromStack();
        Check("one taken off leaves four, and is alone", rest != null && rest.StackCount == 4 && head.StackCount == 1 && head.coStackHead == null);
        // A pile kept in a save from a game with the mod, once the mod is gone and a wall is single again.
        foreach (CondOwner c in rest.StackAsList) c.nStackLimit = 1;
        Check("without the mod a pile left in a save takes no more, and still comes apart one by one", rest.CanStackOnItem(head) == 0 && rest.PopHeadFromStack().StackCount == 3);
    }

    // ---------------------------------------------------------------- through the game's own frame

    private static void Frame()
    {
        Console.WriteLine("G. In every save, whichever drive it flies on");
        Type migration = torch.GetType("Torchship.Migration", true);
        Ship s = Yard();
        WatchTests.Set(s, "nLoadState", Ship.Loaded.Full);
        object arrivals = migration.GetField("arrivals", Any).GetValue(null);
        arrivals.GetType().GetMethod("Spawned", Any).Invoke(arrivals, new object[] { s, false, true });
        CrewSim sim = WatchTests.Alive<CrewSim>();
        CrewSim.objInstance = sim;
        WatchTests.Set(sim, "_finishedLoading", true);
        CrewSim.coPlayer = Thing(Wall);
        bool torchOn = (bool)AccessTools.Property(torch.GetType("Torchship.TorchSwitch", true), "On").GetValue(null, null);
        for (int i = 0; i < 5; i++) migration.GetMethod("Tick", Any).Invoke(null, null);
        Check("with the torch off, both stand a few quiet frames after the yard has loaded", !torchOn && Kiosks(s).Count == 2, "torch " + torchOn + ", " + Kiosks(s).Count + " counters");
    }

    private static int Main(string[] args)
    {
        torch = Assembly.LoadFrom(args[0]);
        Console.WriteLine("The two counters at Titan Shipyards");
        WatchTests.Engine();
        WatchTests.Home("ts-yards-run");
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
        foreach (string t in new[] { "Availability", "Yards", "Yards" }) torch.GetType("Torchship." + t, true).GetMethod("Define", Any).Invoke(null, null);
        goOver = torch.GetType("Torchship.Yards", true).GetMethod("GoOver", Any);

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

        Defined(roots);
        Sets();
        Stands();
        Restocks();
        Delivers();
        Piles();
        Frame();
        Check("the game itself logged nothing wrong", GameLog.Bad.Count == 0, List(GameLog.Bad));
        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
