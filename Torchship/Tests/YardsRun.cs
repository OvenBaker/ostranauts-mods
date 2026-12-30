// Huygens Drydock and its two counters (Torchship/Torch/Game/Drydock.cs and Yards.cs): Torchship's own code as built, with the
// game's own data, station making, docking replies, ledger, lift, trader, trade window, containers and stacking. Stood in for: the
// engine (where things are, what is drawn), making a part (a bare one with its definition's conditions, stack size and container),
// and a ship's list of what is aboard and what stands on each tile, which are laid here from the same definitions the game lays
// them from. Run by tools/torchship-tests.sh.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using BepInEx.Logging;
using HarmonyLib;
using Ostranauts.Core.Models;
using Ostranauts.Inventory;
using Ostranauts.Core;
using Ostranauts.ShipGUIs.MFD;
using Ostranauts.ShipGUIs.Trade;
using Ostranauts.Ships;
using Ostranauts.Trading;
using Ostranauts.Ships.Comms;
using UnityEngine;
using UnityEngine.UI;

internal static partial class YardsRun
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
    private static readonly Nothing2 LifeSize = (a, v) => Marshal.Copy(new[] { 1f, 1f, 1f }, 0, v, 3);

    // ---------------------------------------------------------------- the stand-ins

    private static readonly Dictionary<Ship, List<CondOwner>> Aboard = new Dictionary<Ship, List<CondOwner>>();
    private static readonly List<string> Said = new List<string>(), Stored = new List<string>();
    /// <summary>From section K on the game itself says which ships are docked or moored to which.</summary>
    private static bool real;
    private static int ids;

    private static class Stubs
    {
        internal static bool Skip() { return false; }
        internal static bool Yes(ref bool __result) { __result = true; return false; }
        internal static bool Owner(CondOwner ___co, ref CondOwner __result) { __result = ___co; return false; }
        internal static bool Into(Container __instance, CondOwner co) { co.objCOParent = __instance.CO; return false; }
        internal static bool OutOf(CondOwner co) { co.objCOParent = null; return false; }
        internal static bool MakeOne(string __0, ref CondOwner __result) { __result = Thing(__0); return false; }
        internal static bool MakeNamed(string __0, string __1, ref CondOwner __result)
        {
            __result = Bodied(Thing(__0));
            if (__1 != null) { DataHandler.mapCOs.Remove(__result.strID); WatchTests.Set(__result, "_strID", __1); DataHandler.mapCOs[__1] = __result; }
            return false;
        }
        /// <summary>Ship.MoveShip and Ship.RotateCW as far as where things are: what is aboard and every tile. The game moves the level under them all.</summary>
        internal static bool Shoves(Ship __instance, Vector2 ptOffset)
        {
            Vector3 by = new Vector3(ptOffset.x, ptOffset.y, 0f);
            foreach (CondOwner c in __instance.GetMappedCos().Values) c.tf.position += by;
            foreach (Tile t in __instance.aTiles) t.tf.position += by;
            __instance.vShipPos += ptOffset;
            return false;
        }
        internal static bool Spins(Ship __instance)
        {
            Ship s = __instance;
            foreach (CondOwner c in s.GetMappedCos().Values) { c.Item.RotateCW(); Vector3 p = c.tf.position; c.tf.position = new Vector3(p.y, -p.x, p.z); }
            foreach (Tile t in s.aTiles) { Vector3 p = t.tf.position; t.tf.position = new Vector3(p.y, -p.x, p.z); }
            s.aTiles = s.aTiles.OrderByDescending(t => Math.Round(t.tf.position.y)).ThenBy(t => Math.Round(t.tf.position.x)).ToList();
            for (int i = 0; i < s.aTiles.Count; i++) WatchTests.Set(s.aTiles[i], "nIndex", i);
            int n = s.nCols; s.nCols = s.nRows; s.nRows = n;
            WatchTests.Set(s, "nGridRotation", (s.nGridRotation + 90) % 360);
            s.vShipPos = new Vector2(s.aTiles[0].tf.position.x, s.aTiles[0].tf.position.y);
            return false;
        }
        internal static bool Spawns(string __0, Ship.Loaded __1, ref Ship __result)
        {
            if (!real) return true;
            __result = stars.GetShipByRegID(__0);
            if (__result != null && __result.LoadState >= __1) __result.InitShip(false, __1);        // as the game does each time it asks for a ship, near or not: nothing of its own, but every hook on it runs
            return false;
        }
        internal static bool Wires(string strDef) { if (recording) Wired.Add(strDef); return !recording; }
        internal static bool Untrimmed() { return !real; }        // section J trims in earnest; here nothing may, there being no way to take a tile away
        internal static bool Saves(Ship __0) { Stored.Add(__0.strRegID); return false; }
        internal static bool Gone(CondOwner __instance) { __instance.bDestroyed = true; return false; }
        internal static bool Text(string __0, ref string __result) { __result = __0; return false; }
        internal static bool Log(string strMsg) { Said.Add(strMsg); return false; }
        internal static bool Zero(ref float __result) { __result = 0f; return false; }
        internal static bool ShipOf(CondOwner __instance, Ship value) { WatchTests.Set(__instance, "_objShip", value); return false; }
        internal static bool ShipsAt(Ship __instance, ref IReadOnlyList<Ship> __result) { if (real) return true; List<Ship> l; __result = At.TryGetValue(__instance, out l) ? l : new List<Ship>(); return false; }
        // Item.RotateCW without the picture: the game's own turning of the socket lists.
        internal static bool Turn(Item __instance, ref float ___fRotLast)
        {
            Item i = __instance;
            ___fRotLast = MathUtils.NormalizeAngleDegrees(___fRotLast - 90f);
            i.aSocketReqs = TileUtils.RotateTilesCW(i.aSocketReqs, i.nWidthInTiles + 2);
            i.aSocketForbids = TileUtils.RotateTilesCW(i.aSocketForbids, i.nWidthInTiles + 2);
            i.aSocketAdds = TileUtils.RotateTilesCW(i.aSocketAdds, i.nWidthInTiles);
            int w = i.nWidthInTiles; i.nWidthInTiles = i.nHeightInTiles; i.nHeightInTiles = w;
            if (real) i.TF.rotation = Quaternion.Euler(0f, 0f, i.TF.rotation.eulerAngles.z - 90f);
            return false;
        }
        internal static bool Joins(Ship __instance, CondOwner __0, bool __1, bool __runOriginal)
        {
            if (!__runOriginal) return false;        // the mod has already seen to it
            CondOwner co = __0;
            if (!Aboard[__instance].Contains(co)) Aboard[__instance].Add(co);
            foreach (CondOwner c in co.StackAsList) { WatchTests.Set(c, "_objShip", __instance); __instance.GetMappedCos()[c.strID] = c; }
            if (__1) Lay(__instance, co.Item, co.tf.position.x, co.tf.position.y, 1);
            if (real) Port(__instance, co, true);
            return false;
        }
        /// <summary>A ship's list of her airlocks and docking ports, as Ship.AddICO and RemoveICO keep it.</summary>
        private static void Port(Ship s, CondOwner co, bool on)
        {
            if (!DataHandler.GetCondTrigger("TIsDockSysInstalled").Triggered(co)) return;
            List<string> ports = (List<string>)AccessTools.Field(typeof(Ship), "aDockingPorts").GetValue(s);
            if (!on) { s.aDocksys.Remove(co); ports.Remove(co.strID); }
            else if (co.HasCond("IsTypeB")) { s.aDocksys.Add(co); ports.Add(co.strID); }
            else { s.aDocksys.Insert(0, co); ports.Insert(0, co.strID); }
        }
        internal static bool Leaves(Ship __instance, CondOwner __0)
        {
            CondOwner co = __0;
            if (co.objCOParent == null && co.coStackHead == null && Aboard[__instance].Contains(co)) Lay(__instance, co.Item, co.tf.position.x, co.tf.position.y, -1);
            Aboard[__instance].Remove(co);
            if (co.coStackHead != null) { co.coStackHead.aStack.Remove(co); co.coStackHead = null; }      // as the game does for one taken out of the middle of a pile
            foreach (CondOwner c in co.StackAsList) __instance.GetMappedCos().Remove(c.strID);
            if (real) Port(__instance, co, false);
            WatchTests.Set(co, "_objShip", null);
            return false;
        }
        internal static bool Here(Ship __instance, Vector2 __0, CondTrigger __1, bool __2, List<CondOwner> __4)
        {
            List<Ship> docked;
            foreach (CondOwner c in __2 && At.TryGetValue(__instance, out docked) ? Aboard[__instance].Concat(docked.SelectMany(d => Aboard[d])).ToList() : Aboard[__instance])
                if (ReferenceEquals(c.objCOParent, null) && ReferenceEquals(c.coStackHead, null) && Math.Abs(c.tf.position.x - __0.x) < c.Item.nWidthInTiles / 2f && Math.Abs(c.tf.position.y - __0.y) < c.Item.nHeightInTiles / 2f && (__1 == null || __1.Triggered(c))) __4.Add(c);
            return false;
        }
        /// <summary>A background as DataHandler.GetBackground makes it, but for the drawing.</summary>
        internal static bool Ground(string __0, ref Item __result) { __result = Shape(DataHandler.dictCOs[__0].strItemDef); Grounds.Add(new KeyValuePair<string, Item>(__0, __result)); return false; }
        internal static bool Sold(GUITradeBase __instance) { WatchTests.Set(__instance, "bFits", true); return false; }
    }
    /// <summary>The game's own log: what it calls an error, or says went wrong, fails the test.</summary>
    private sealed class GameLog : ILogHandler
    {
        internal static readonly List<string> Bad = new List<string>();
        public void LogFormat(LogType t, UnityEngine.Object o, string format, params object[] a) { string s = string.Format(format, a); if (t == LogType.Error || t == LogType.Exception || s.Contains("ERROR") || s.Contains("Unable to load")) Bad.Add(s); }
        public void LogException(Exception e, UnityEngine.Object o) { Bad.Add(e.ToString()); }
    }
    private static readonly List<KeyValuePair<string, Item>> Grounds = new List<KeyValuePair<string, Item>>();
    /// <summary>Which ships are docked at which.</summary>
    private static readonly Dictionary<Ship, List<Ship>> At = new Dictionary<Ship, List<Ship>>();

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
        co.mapPoints = new Dictionary<string, Vector2>();
        foreach (string m in b.mapPoints ?? new string[0]) { string[] v = m.Split(','); co.mapPoints[v[0]] = new Vector2(float.Parse(v[1]), float.Parse(v[2])); }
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
        if (co.HasCond("IsInfiniteContainer") || b.nContainerWidth > 1 && b.nContainerHeight > 1)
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

    // ---------------------------------------------------------------- the station

    private static Dictionary<string, int> Counts(string list)
    {
        Loot l = DataHandler.GetLoot(list);
        return l.aCOs.Concat(l.aLoots).ToDictionary(x => x.Substring(0, x.IndexOf('=')), x => int.Parse(x.Substring(x.LastIndexOf('x') + 1)));
    }

    /// <summary>The goods on a list that the game draws with one of its own stand-in pictures: a part others are made from, never meant to be seen.</summary>
    private static List<string> StandIns(string list)
    {
        return Counts(list).Keys.Where(k =>
        {
            JsonCOOverlay over;
            string img = !DataHandler.dictCOs.ContainsKey(k) && DataHandler.dictCOOverlays.TryGetValue(k, out over) && !string.IsNullOrEmpty(over.strImg) ? over.strImg : Base(k) == null ? "" : DataHandler.dictItemDefs[Base(k).strItemDef].strImg;
            return img.IndexOf("Debug", StringComparison.OrdinalIgnoreCase) >= 0;
        }).ToList();
    }

    private static string Id = "SVIR|Huygens", File = "Station_TsHuygens";      // the yard under test: MarsRun.cs changes to the other
    private const string Bay = "ItmTsDeliveryBay", Fuel = "ItmKiosk01", Lift = "ItmKioskTransit03b";

    /// <summary>The drydock as its ship file has it: everything's marks on the tiles, its zones, and its bay, kiosks and lift themselves.</summary>
    private static Ship Dock()
    {
        JsonShip js = DataHandler.dictShips[File];
        Ship s = Deck<Ship>(Id, js.nCols, js.nRows, js.vShipPos.x, js.vShipPos.y);
        foreach (JsonItem i in js.aItems)
        {
            JsonCondOwner b = Base(i.strName);
            if (b == null || b.strItemDef == null || !DataHandler.dictItemDefs.ContainsKey(b.strItemDef)) continue;
            Item shape = Shape(b.strItemDef);
            shape.fLastRotation = i.fRotation;
            Lay(s, shape, i.fX, i.fY, 1);
            if (!new[] { Bay, Hull, Refit, Fuel, Lift }.Contains(i.strName)) continue;
            CondOwner co = Thing(i.strName);
            co.tf.position = new Vector3(i.fX, i.fY, 0f);
            WatchTests.Set(co, "_objShip", s);
            s.GetMappedCos()[co.strID] = co; Aboard[s].Add(co);
        }
        s.mapZones = js.aZones.ToDictionary(z => z.strName, z => z.Clone());
        foreach (JsonZone z in s.mapZones.Values) z.strRegID = Id;
        return Berth(s, true, true);
    }
    private static CondOwner One(Ship s, string kind) { return Aboard[s].First(c => c.strCODef == kind); }

    /// <summary>Gives a ship what the game's traffic, radio and account books ask of it.</summary>
    private static Ship Berth(Ship s, bool station, bool port)
    {
        AccessTools.Property(typeof(Ship), "objSS").SetValue(s, FormatterServices.GetUninitializedObject(typeof(ShipSitu)), null);
        s.objSS.bIsBO = station; s.objSS.vPosx = 5.0;
        WatchTests.Set(s, "nLoadState", Ship.Loaded.Full);
        if (port) WatchTests.Set(s, "aDockingPorts", new List<string> { "port" });
        CondOwner co = Thing("ItmCrate01"); WatchTests.Set(co, "_strID", s.strRegID); WatchTests.Set(co, "_objShip", s);
        AccessTools.Property(typeof(Ship), "ShipCO").SetValue(s, co, null);
        AccessTools.Property(typeof(Ship), "Comms").SetValue(s, new Comms(s), null);
        if (s.strRegID.Contains("|")) { s.HideFromSystem = true; WatchTests.Set(s, "_subStation", true); }
        return s;
    }
    private static Ship Place(string id, bool station, bool port) { return Berth(Deck<Ship>(id, 1, 1, 0f, 0f), station, port); }

    private static Ship cassini, yard, dock, home, mine;
    private static StarSystem stars;
    private static CondOwner player;
    private static StarSystem Sky(params Ship[] ships)
    {
        StarSystem s = (StarSystem)FormatterServices.GetUninitializedObject(typeof(StarSystem));
        s.dictShips = ships.ToDictionary(x => x.strRegID);
        WatchTests.Set(s, "dictShipOwners", new Dictionary<string, string> { { "SVIR", "Titan" }, { "MINE", "player" }, { "SVIR|RES_1", "player" } });
        return CrewSim.system = s;
    }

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
            Check(name + " is stock's supply kiosk with its own sign, restocked and selling as stock's Testudo kiosk is" + (hull ? ", and buying nothing" : ""), o.strCOBase == DataHandler.dictCOOverlays["ItmKioskTestudo01SVIR"].strCOBase && o.strImg == k && o.strCondLoot == "Blank"
                && map["strLoot"] == list && new[] { "strRestockCond", "strTicker", "strLootCTsSell" }.All(x => map[x] == testudo[x]) && (map["strLootCTsBuy"] == testudo["strLootCTsBuy"]) == hull, string.Join(" ", map.Select(p => p.Key + "=" + p.Value).ToArray()));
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
        Check("everything on both has a picture of its own, not one of the game's stand-ins", StandIns(HullList).Concat(StandIns(RefitList)).Count() == 0, List(StandIns(HullList).Concat(StandIns(RefitList)).ToList()));
        Dictionary<string, int> h = Counts(HullList);
        Check("one visit is the largest 20x30 hull in Testudo's plain plate: 120 walls, 333 floors, 123 conduits", h[PlainWall] >= 120 && h[PlainFloor] >= 333 && h[Conduit] >= 123);
        Check("and the smallest one's 51 walls and 185 floors in Langdon-Phillips' own", h[Wall] >= 51 && h.Where(p => p.Key.StartsWith("ItmFloorLDPH", StringComparison.Ordinal)).Sum(p => p.Value) >= 185);
        foreach (string p in new[] { "ItmDoor01ClosedLoose", "ItmDoor05ClosedLoose", "ItmDockSys03ClosedLoose", "ItmWallWindow1x1Loose", "ItmHullPatch01" }) Check("a few of " + p, h.ContainsKey(p) && h[p] > 1);
        // Read from the files, so that nothing the mod adds to other lists counts.
        var raw = new Dictionary<string, Loot>(); EquipmentTests.Read(roots, "loot", raw);
        List<string> strays = DataHandler.dictLoot.Values.Where(l => l.strName != HullList && l.strName != RefitList && l.strName != "ItmTsYardHull" && l.strName != "ItmTsYardRefit" && l.aCOs != null && l.aCOs.Concat(l.aLoots ?? new string[0]).Any(x => x.Contains("ItmTsYard") || x.Contains("ItmTsKiosk"))).Select(l => l.strName).ToList();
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

    private static void Restocks()
    {
        Console.WriteLine("D. A restock (the game's own trader), and what a player pays");
        foreach (string k in new[] { Hull, Refit })
        {
            CondOwner kiosk = One(dock, k);
            WatchTests.Set(kiosk, "_objShip", dock);
            Trader t = WatchTests.Alive<Trader>();
            WatchTests.Set(t, "COSelf", kiosk);
            WatchTests.Set(t, "mapZonesUs", new Dictionary<JsonZone, Ship>());
            Check(k + ": the trader takes its settings", t.UpdateGPMs());
            Check(k + (k == Hull ? ": it buys nothing, as a Testudo kiosk" : ": it sells, and buys"), t.CTBuy.Triggered(Thing(Wall)) == (k == Refit) && t.CTSell.Triggered(Thing(Wall)));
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
            shops[k] = kiosk; traders[k] = t;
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
    // ---------------------------------------------------------------- the drydock itself

    private static JsonShip spawned;
    private static class Spawn
    {
        /// <summary>The ship object the game would build; everything before it, and what is set on it after, is the game's and the mod's own.</summary>
        internal static bool Init(Ship __instance, string strRegIDNew)
        {
            spawned = __instance.json;
            foreach (FieldInfo f in typeof(Ship).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                if (f.GetValue(__instance) == null && f.FieldType.IsGenericType && !f.FieldType.IsInterface && f.FieldType.GetConstructor(Type.EmptyTypes) != null) f.SetValue(__instance, Activator.CreateInstance(f.FieldType));
            __instance.strRegID = strRegIDNew;
            Berth(__instance, false, true);
            __instance.publicName = __instance.json.publicName;
            WatchTests.Set(__instance, "nLoadState", Ship.Loaded.Shallow);
            return false;
        }
        internal static bool Make(StarSystem __instance, JsonShip json, string strOwner, bool bTemplate, ref Ship __result)
        {
            Ship s = (Ship)FormatterServices.GetUninitializedObject(typeof(Ship));
            s.json = json;
            Init(s, json.strRegID);
            __instance.dictShips[json.strRegID] = s;
            owner = strOwner;
            __result = s;
            return false;
        }
        internal static string owner;
    }

    private static void Opens()
    {
        Console.WriteLine("C. Huygens Drydock is made, once, in any game");
        JsonShip js = DataHandler.dictShips[File];
        Check("its ship file is read by the game's own reader: " + js.aItems.Length + " parts, " + js.aRooms.Length + " rooms, " + js.aZones.Length + " zones, one docking port", js.aItems.Length > 1000 && js.aZones.Length == 3 && js.aDockingPorts.Length == 1);
        List<string> unknown = js.aItems.Where(i => i.strName != "Compartment" && Base(i.strName) == null).Select(i => i.strName).ToList();
        Check("every part in it is one the game or the mod has", unknown.Count == 0, List(unknown));
        Func<string, int> of = k => js.aItems.Count(i => i.strName == k);
        Check("one of each counter, the fuel and docking kiosk, a lift, and the bay's two racking units", of(Hull) == 1 && of(Refit) == 1 && of(Fuel) == 1 && of(Lift) == 1 && of(Bay) == 2);
        Func<string> shape = () => LitJson.JsonMapper.ToJson(js.aItems) + LitJson.JsonMapper.ToJson(js.aRooms) + LitJson.JsonMapper.ToJson(js.aZones);
        string before = shape();

        Harmony h = new Harmony("test.spawn");
        h.Patch(AccessTools.Method(typeof(StarSystem), "_SpawnShip"), new HarmonyMethod(typeof(Spawn).GetMethod("Make", Any)) { priority = Priority.Last });
        h.Patch(AccessTools.Method(typeof(Ship), "ToggleVis"), new HarmonyMethod(typeof(Stubs).GetMethod("Skip", Any)));
        h.Patch(AccessTools.Method(typeof(ShipSitu), "UpdateTime"), new HarmonyMethod(typeof(Stubs).GetMethod("Skip", Any)));
        Type migration = torch.GetType("Torchship.Migration", true);
        object arrivals = migration.GetField("arrivals", Any).GetValue(null);
        CrewSim sim = WatchTests.Alive<CrewSim>();
        CrewSim.objInstance = sim;
        WatchTests.Set(sim, "_finishedLoading", true);
        player = CrewSim.coPlayer = Thing("ItmCrate01"); WatchTests.Set(player, "_strID", "player"); player.strName = "player"; player.AddCondAmount("IsPlayer", 1.0); player.bAlive = true;
        Action<Ship> arrives = s =>
        {
            WatchTests.Set(s, "nLoadState", Ship.Loaded.Full);
            arrivals.GetType().GetMethod("Spawned", Any).Invoke(arrivals, new object[] { s, false, true });
            for (int i = 0; i < 5; i++) migration.GetMethod("Tick", Any).Invoke(null, null);
        };
        bool torchOn = (bool)AccessTools.Property(torch.GetType("Torchship.TorchSwitch", true), "On").GetValue(null, null);
        Ship port = Place("SVIR", true, true), kleg = Place("OKLG", true, true);
        port.objSS.strBOPORShip = "SVIR"; port.strLaw = "SVIR"; port.publicName = "Cassini Spaceport"; port.ShipCO.AddCondAmount("StationMaintLvl", 0.9);
        StarSystem sky = Sky(kleg);
        arrives(kleg);
        Check("a system with no Cassini gets none", sky.dictShips.Count == 1);
        sky = Sky(port, kleg);
        arrives(kleg);
        Ship made; sky.dictShips.TryGetValue(Id, out made);
        Check("in a new game or an old save, wherever the player is and with the game's own torch: one, a few quiet frames after loading", !torchOn && made != null && sky.dictShips.Count == 3);
        if (made == null) return;
        Check("it rides Cassini's own orbit, is under Titan's law and owner, and is named Huygens Drydock", made.objSS.bIsBO && made.objSS.strBOPORShip == "SVIR" && made.strLaw == "SVIR" && Spawn.owner == "Titan" && made.publicName == "Huygens Drydock");
        Check("it charges docking fees, is no region of its own, and is hidden from the nav map", !made.objSS.bIsNoFees && !made.objSS.bIsRegion && made.HideFromSystem);
        Check("the port's crew keep it in repair", made.ShipCO.GetCondAmount("StationMaintLvl") == 0.9);
        Check("its parts are the file's, untouched by the mod's changes to new ships", spawned.aItems.Length == js.aItems.Length && spawned.aItems.Select(i => i.strName).SequenceEqual(js.aItems.Select(i => i.strName)));
        arrives(port);
        Check("a second visit, or the save loaded again, adds none and changes none", sky.dictShips.Count == 3 && sky.dictShips[Id] == made);
        Check("the file's own parts, rooms and zones are as they were", before == shape());
        h.UnpatchSelf();
    }

    /// <summary>
    /// A save's record of a level nobody has been to, made from another plan. The record goes through the game's own copying, writer and reader.
    /// Stood in for: the building of the ship object from the record, which is set here field by field as Ship.InitShip sets it.
    /// </summary>
    private static void Renews()
    {
        Console.WriteLine("C2. A drydock nobody has ever been to is made again from today's plan when a save is loaded");
        Harmony h = new Harmony("test.renew");
        h.Patch(AccessTools.Method(typeof(StarSystem), "_SpawnShip"), new HarmonyMethod(typeof(Spawn).GetMethod("Make", Any)) { priority = Priority.Last });
        MethodInfo open = torch.GetType("Torchship.Drydock", true).GetMethod("Open", Any, null, Type.EmptyTypes, null);
        FieldInfo ports = AccessTools.Field(typeof(Ship), "aDockingPorts"), first = AccessTools.Field(typeof(Ship), "strPrimaryDockingPortID");
        JsonShip plan = DataHandler.dictShips[File];
        Func<JsonShip, JsonShip> saved = r => LitJson.JsonMapper.ToObject<JsonShip>(LitJson.JsonMapper.ToJson(r.Clone()));
        Func<JsonShip, string> layout = r => LitJson.JsonMapper.ToJson(r.aItems.Select(i => i.Clone()).ToArray()) + LitJson.JsonMapper.ToJson(r.aRooms) + LitJson.JsonMapper.ToJson(r.aZones) + r.nRows + "x" + r.nCols + r.vShipPos.x + "," + r.vShipPos.y + r.dimensions + string.Join(" ", r.aDockingPorts);
        string today = layout(plan);
        // As the game writes a level it has made and never built.
        Func<JsonShip, JsonShip> record = p =>
        {
            JsonShip r = saved(p);
            r.bPrefill = true; r.aCOs = new JsonCondOwnerSave[0]; r.aCrew = new JsonItem[0]; r.aPlaceholders = new JsonPlaceholder[0]; r.aShallowPSpecs = new JsonItem[0]; r.aDocked = null;
            r.strLaw = "SVIR"; r.strXPDR = Id;
            return r;
        };
        // An older plan: the heater elsewhere, a part less, another docking port, a row less.
        JsonShip older = saved(plan);
        JsonItem heater = older.aItems.Single(i => i.strName == "ItmHeater01"); heater.fX += 3f; heater.fY -= 4f;
        older.aItems = older.aItems.Where((i, n) => n != 7).ToArray(); older.aDockingPorts = new[] { "an-older-port" }; older.nRows--; older.dimensions = "older";
        Ship port = null, hers = null, level = null; StarSystem sky = null;
        Action<JsonShip> load = r =>
        {
            port = Place("SVIR", true, true); hers = Place("MINE", false, true); level = Place(Id, true, true);
            level.json = r; level.objSS.strBOPORShip = "SVIR"; level.strLaw = r.strLaw; level.publicName = "Huygens Drydock"; level.vShipPos = r.vShipPos; level.dimensions = r.dimensions;
            level.fLastVisit = r.fLastVisit; level.fFirstVisit = r.fFirstVisit;
            ports.SetValue(level, r.aDockingPorts.ToList()); first.SetValue(level, r.strPrimaryDockingPortID);
            WatchTests.Set(level, "nLoadState", Ship.Loaded.Shallow);
            DataHandler.dictCOSaves = new Dictionary<string, JsonCondOwnerSave>();
            sky = Sky(port, hers, level); WatchTests.Set(player, "_objShip", hers);
            ((Dictionary<string, string>)AccessTools.Field(typeof(StarSystem), "dictShipOwners").GetValue(sky))[Id] = "Titan";
            foreach (Ship s in sky.dictShips.Values.Where(x => x.json == null)) s.json = new JsonShip();
        };
        Action opens = () => open.Invoke(null, null);
        Func<bool> renewed = () => layout(level.json) == today, asItWas = () => layout(level.json) == layout(older);
        Check("(the older plan here differs from today's)", layout(older) != today);

        load(record(older));
        string transit = LitJson.JsonMapper.ToJson(DataHandler.dictTransit["SVIR|"]);
        opens();
        Check("its record has today's parts, links, rooms and zones, and its berth's port", renewed() && ((List<string>)ports.GetValue(level)).SequenceEqual(plan.aDockingPorts) && level.vShipPos == plan.vShipPos && level.dimensions == plan.dimensions, "differs");
        Check("it is the same ship to the game: registration, owner, orbit, law, name and the lift's stops", sky.dictShips.Count == 3 && sky.dictShips[Id] == level && level.strRegID == Id && sky.GetShipOwner(Id) == "Titan" && level.objSS.strBOPORShip == "SVIR" && level.strLaw == "SVIR" && level.publicName == "Huygens Drydock" && LitJson.JsonMapper.ToJson(DataHandler.dictTransit["SVIR|"]) == transit);
        Check("it is still one nobody has been to, so the game builds it as new when somebody comes", level.IsTemplateShip && level.json.bPrefill && level.LoadState == Ship.Loaded.Shallow);
        level.json.aItems[0].fX += 1f;
        Check("the mod's own plan is no part of it", layout(plan) == today);
        level.json.aItems[0].fX -= 1f;

        // Saved and loaded again.
        JsonShip again = saved(level.json);
        load(again);
        JsonItem[] same = again.aItems;
        opens();
        Check("saved and loaded a second time, nothing changes", ReferenceEquals(level.json, again) && ReferenceEquals(again.aItems, same) && renewed());
        load(record(plan));
        same = level.json.aItems;
        opens();
        Check("nor does one made from today's plan in the first place", ReferenceEquals(level.json.aItems, same));

        Action<string, Action> keeps = (what, first_) =>
        {
            load(record(older));
            first_();
            JsonItem[] had = level.json.aItems; string before = layout(level.json);
            opens();
            Check("left alone: " + what, ReferenceEquals(level.json.aItems, had) && layout(level.json) == before);
        };
        keeps("one somebody has been to", () => { level.fLastVisit = level.json.fLastVisit = 5000.0; });
        keeps("one somebody has set foot on, by the ship's own note alone", () => { level.fLastVisit = -1.0; });
        keeps("one with a first visit noted", () => { level.fFirstVisit = level.json.fFirstVisit = 5000.0; });
        keeps("one the game has built before", () => { level.json.bPrefill = false; });
        keeps("one that stands built now", () => WatchTests.Set(level, "nLoadState", Ship.Loaded.Full));
        keeps("one the player is on", () => WatchTests.Set(player, "_objShip", level));
        keeps("one with crew noted on it", () => { level.json.aCrew = new[] { new JsonItem { strName = "Crew", strID = "somebody" } }; });
        keeps("one with a thing aboard now", () => level.GetMappedCos()["a crate"] = Thing("ItmCrate01"));
        keeps("one with a thing on it that has a record of its own", () => { DataHandler.dictCOSaves[level.json.aItems[40].strID] = new JsonCondOwnerSave(); });
        keeps("one with saved things still to be read", () => { level.json.aCOs = new[] { new JsonCondOwnerSave() }; });
        keeps("one with a job laid out on it", () => { level.json.aPlaceholders = new[] { new JsonPlaceholder() }; });
        keeps("one with a ship docked, by the level's record", () => { level.json.aDocked = new Dictionary<string, string> { { "berth", "MINE" } }; });
        keeps("one with a ship docked, by the ship's record", () => { WatchTests.Set(hers, "nLoadState", Ship.Loaded.Shallow); hers.json.aDocked = new Dictionary<string, string> { { "hers", Id } }; });
        keeps("one a ship is cleared to come to", () => { hers.Comms.Clearance = new Clearance { TargetRegId = Id, DockID = "an-older-port" }; });

        load(record(older)); hers.Comms.Clearance = new Clearance { TargetRegId = "SVIR", DockID = "01" };
        opens();
        Check("a ship cleared for the port itself does not hold it up", renewed());
        load(record(older)); level.fLastVisit = -1.0; opens(); level.fLastVisit = 0.0; opens();
        Check("it is looked at once in a load, not later in play", asItWas());
        h.UnpatchSelf();
        DataHandler.dictCOSaves = new Dictionary<string, JsonCondOwnerSave>();
    }

    private static void Stop(string[] roots)
    {
        Console.WriteLine("H. Docking, fees, the lift and other ships (the game's own replies, account books and timetable)");
        WatchTests.Set(player, "_objShip", mine);

        // The list Cassini's reply opens.
        object page = FormatterServices.GetUninitializedObject(typeof(MFDComms));
        Interaction reply = DataHandler.GetInteraction("STATIONMultiDockingStartAllow");
        reply.aInverse = reply.aInverse.Where(x => x.Contains("|")).ToArray();
        List<string> offers = ((List<Interaction>)AccessTools.Method(typeof(MFDComms), "BuildInvIas").Invoke(page, new object[] { reply, cassini.ShipCO })).Select(i => i.strTitle).ToList();
        Console.WriteLine("    Cassini's reply offers: " + string.Join("; ", offers.ToArray()));
        Check("asked for a dock, Cassini offers itself and the drydock's two ways to lie, each once and with its charge, and that the open berth needs suits", offers.Count(o => o == "Huygens Drydock corridor, $5,000") == 1 && offers.Count(o => o == "Huygens Drydock open berth, suits, $5,000") == 1 && offers.Count(o => o.StartsWith("SVIR - ", StringComparison.Ordinal)) == 1 && !offers.Any(o => o.Contains(Id)));

        // What the drydock says before a port is picked.
        WatchTests.Set(stars, "_messagesEnRoute", new Dictionary<string, ShipMessage>());
        Func<Ship, string, string> says = (from, what) => { Interaction ia = DataHandler.GetInteraction(what); ia.objUs = from.ShipCO; ia.objThem = mine.ShipCO; return from.Comms.SendMessage(ia, "").MessageText; };
        string answer = says(dock, "SHIPMultiDockSelectAllow");
        Console.WriteLine("    and the drydock answers: " + answer);
        Check("the drydock's own answer gives the charge before a port is picked; Cassini's does not", answer.EndsWith("We take ships up to Titanmax. The berth charge is $5,000, on top of Cassini's docking fees.", StringComparison.Ordinal) && !answer.Contains("suit") && !says(cassini, "SHIPMultiDockSelectAllow").Contains("5,000"));
        MethodInfo named = torch.GetType("Torchship.DockModel", true).GetMethod("Named", Any);
        Check("screens show its name for its registration, in capitals too", (string)named.Invoke(null, new object[] { "DOCKED WITH SVIR|HUYGENS" }) == "DOCKED WITH HUYGENS DRYDOCK" && (string)named.Invoke(null, new object[] { "<SVIR|Huygens - Docking" }) == "<Huygens Drydock - Docking");
        Check("and leave the yard's and a home's alone", (string)named.Invoke(null, new object[] { "SVIR_Shipyard SVIR|RES_1" }) == "SVIR_Shipyard SVIR|RES_1");

        // Clearance.
        Action<string> clear = id => WatchTests.Set(mine.Comms, AccessTools.Field(typeof(Comms), "Clearance") != null ? "Clearance" : "<Clearance>k__BackingField", id == null ? null : new Clearance { TargetRegId = id });
        clear(Id);
        Check("cleared for the drydock, Cassini's page and the drydock's both have the DOCKING button; the yard's has not", mine.Comms.HasClearanceWithTarget("SVIR") && mine.Comms.HasClearanceWithTarget(Id) && !mine.Comms.HasClearanceWithTarget("SVIR_Shipyard"));
        clear("SVIR");
        Check("cleared for Cassini it is as before", mine.Comms.HasClearanceWithTarget("SVIR") && !mine.Comms.HasClearanceWithTarget(Id));
        clear(null);
        Check("and with no clearance there is none", !mine.Comms.HasClearanceWithTarget("SVIR"));

        // Fees.
        GUIStationRefuel.dictPrices = new Dictionary<string, float> { { "rowFuelConnect", 28.8f }, { "rowLifeExchange", 112.33f }, { "rowPowerHookup", 28.8f }, { "rowDock", 28.8f }, { "rowDockFacilities", 11.83f } };
        cassini.objSS.bIsRegion = true;
        string port = "SVIR" + DataHandler.GetString("GUI_REFUEL_PORT_SUFFIX"), ours = Id + DataHandler.GetString("GUI_REFUEL_PORT_SUFFIX");
        MethodInfo bill = AccessTools.Method(typeof(Ship), "AddDockingFees");
        Func<List<LedgerLI>> owed = () => Ledger.GetUnpaidLIs(port, "player", null, false, "MINE");
        Action fresh = () => AccessTools.Method(typeof(Ledger), "Init").Invoke(null, AccessTools.Method(typeof(Ledger), "Init").GetParameters().Select(x => (object)null).ToArray());
        fresh();
        bill.Invoke(mine, new object[] { cassini });
        float asCassini = owed().Sum(l => l.fAmount);
        Check("a berth at Cassini costs what it did, with no berth charge", owed().Count > 0 && !owed().Any(l => l.strDesc.Contains("Huygens")), string.Join("; ", owed().Select(l => l.strDesc + " " + l.fAmount).ToArray()));
        fresh();
        bill.Invoke(mine, new object[] { dock });
        List<LedgerLI> lines = owed();
        Console.WriteLine("    billed on docking: " + string.Join("; ", lines.Select(l => l.strDesc + " " + l.fAmount.ToString("#,0.00")).ToArray()));
        Check("a berth at the drydock costs the same and $5,000 more, on a line of its own, owed to Cassini", lines.Count(l => l.strDesc == "Huygens Drydock: berth charge" && l.fAmount == 5000f) == 1 && Math.Abs(lines.Sum(l => l.fAmount) - asCassini - 5000f) < 0.01);
        Check("the undocking check, which asks in the drydock's name, finds it owed", Ledger.HasUnpaidDockingFees(Id, player));
        Check("the fuel kiosk there finds the same bill in either name", Ledger.GetUnpaidLIs(ours, "player", null, false).Count == lines.Count && Ledger.GetUnpaidAmount(ours, "player", null, null) == Ledger.GetUnpaidAmount(port, "player", null, null));
        Ledger.AddLI(new LedgerLI(ours, "player", 77f, "Fuel", "MINE"));
        Check("and what it sells goes on that bill", owed().Any(l => l.fAmount == 77f));
        foreach (LedgerLI l in Ledger.GetUnpaidLIs(ours, "player", null, false)) l.fTimePaid = 1.0;
        Check("paid, the ship may leave", !Ledger.HasUnpaidDockingFees(Id, player));
        int all = owed().Count;
        WatchTests.Set(player, "_objShip", dock);
        bill.Invoke(mine, new object[] { dock });
        Check("a ship that docks without the player aboard is not billed, nor is the player for coming by the lift", owed().Count == all && !Ledger.HasUnpaidDockingFees(Id, player));
        WatchTests.Set(player, "_objShip", mine);
        List<string> callers = typeof(Ship).Assembly.GetTypes().SelectMany(t => t.GetMethods(Any | BindingFlags.DeclaredOnly)).Where(m => m != bill && Calls(m, bill)).Select(m => m.DeclaringType.Name + "." + m.Name).ToList();
        Check("the game bills from one routine only, a ship's docking, which loading a save goes through without billing", callers.SequenceEqual(new[] { "Ship.Dock" }), List(callers));

        // The lift.
        Func<string, string, List<string>> stops = (id, kind) =>
        {
            CondOwner kiosk = Thing(kind); WatchTests.Set(kiosk, "_objShip", stars.GetShipByRegID(id));
            return DataHandler.GetTransitConnections(id).GetConnectionsForKiosk(kiosk).Where(c => !c.bHide).Select(c => c.strLabelNameOptional + " > " + c.strTargetRegID).ToList();
        };
        foreach (string[] l in new[] { new[] { "SVIR", "ItmKioskTransit03" }, new[] { "SVIR_Shipyard", Lift } })
            Check("the lift at " + l[0] + " has one stop for Huygens Drydock, and a home is still a home", stops(l[0], l[1]).Count(x => x.EndsWith("> " + Id, StringComparison.Ordinal)) == 1 && stops(l[0], l[1]).Contains("Huygens Drydock > " + Id) && stops(l[0], l[1]).Count(x => x.StartsWith("Private Residence | SVIR|RES_1", StringComparison.Ordinal)) == 1, List(stops(l[0], l[1])));
        Check("from the drydock it goes to Cassini and to the yard, and not to where it is", stops(Id, Lift).Count(x => x.EndsWith("> SVIR", StringComparison.Ordinal) || x.EndsWith("> SVIR_Shipyard", StringComparison.Ordinal)) == 2 && !stops(Id, Lift).Any(x => x.EndsWith(Id, StringComparison.Ordinal)), List(stops(Id, Lift)));
        Check("a home's lift does not take it for another home", !stops("SVIR|RES_1", Lift).Any(x => x.Contains(Id)));
        Check("crew left on either level find their own way to the other", new[] { "SVIR", "SVIR_Shipyard" }.All(x => JsonTransit.IsTransitConnected(x, Id) && JsonTransit.IsTransitConnected(Id, x)) && !JsonTransit.IsTransitConnected("OKLG", Id));

        // Computer ships.
        cassini.objSS.vPosx = 5.0000001;
        Check("the station nearest to it is Cassini, even when Cassini's place lags a hair", stars.GetNearestStation(5.0, 0.0).strRegID == "SVIR");
        cassini.objSS.vPosx = 5.0;
        Check("computer ships are never given it to fly to", !stars.GetStations().Contains(dock) && stars.GetStations().Contains(cassini));
    }

    /// <summary>Whether a routine's code has a call to another, by its token.</summary>
    private static bool Calls(MethodInfo from, MethodInfo to)
    {
        MethodBody body = from.GetMethodBody();
        if (body == null || from.Module != to.Module) return false;
        byte[] il = body.GetILAsByteArray(), token = BitConverter.GetBytes(to.MetadataToken);
        for (int i = 0; i + 4 < il.Length; i++) if ((il[i] == 0x28 || il[i] == 0x6f) && il[i + 1] == token[0] && il[i + 2] == token[1] && il[i + 3] == token[2] && il[i + 4] == token[3]) return true;
        return false;
    }

    // ---------------------------------------------------------------- the trade window at the drydock

    private static readonly Dictionary<string, CondOwner> shops = new Dictionary<string, CondOwner>();
    private static readonly Dictionary<string, Trader> traders = new Dictionary<string, Trader>();
    private static CondOwner crew;

    /// <summary>A trade window as opened by one of the crew at a counter, with the game's own look for zones and list of places.</summary>
    private static GUITrade Window_(string shop, bool selling)
    {
        GUITrade w = WatchTests.Alive<GUITrade>();
        self = shops[shop];
        foreach (string f in new[] { "chkSell", "chkBuy", "chkSellToZone" }) AccessTools.Field(typeof(GUITrade), f).SetValue(w, WatchTests.Alive<Toggle>());
        WatchTests.Set(w.chkSell, "m_IsOn", selling); WatchTests.Set(AccessTools.Field(typeof(GUITrade), "chkBuy").GetValue(w), "m_IsOn", !selling); WatchTests.Set(w.chkSellToZone, "m_IsOn", true);
        Dropdown places = WatchTests.Alive<Dropdown>(); WatchTests.Set(places, "m_Options", new Dropdown.OptionDataList());
        AccessTools.Field(typeof(GUITradeBase), "ddShipSelection").SetValue(w, places);
        AccessTools.Field(typeof(GUITradeBase), "_coUser").SetValue(w, crew);
        foreach (string f in new[] { "_mapZonesUser", "_mapZonesSelf" }) AccessTools.Field(typeof(GUITradeBase), f).SetValue(w, new Dictionary<JsonZone, Ship>());
        Look(w);
        return w;
    }
    private static void Look(GUITrade w) { AccessTools.Method(typeof(GUITradeBase), "GetZones").Invoke(w, null); AccessTools.Method(typeof(GUITradeBase), "SetShipDropDown").Invoke(w, null); }
    private static Dictionary<JsonZone, Ship> ZonesOf(GUITrade w) { return (Dictionary<JsonZone, Ship>)AccessTools.Field(typeof(GUITradeBase), "_mapZonesUser").GetValue(w); }
    private static List<string> Places(GUITrade w) { return ((Dropdown)AccessTools.Field(typeof(GUITradeBase), "ddShipSelection").GetValue(w)).options.Select(o => o.text).ToList(); }
    private static string Buy(GUITrade w, List<string> ids)
    {
        shorted = 0;
        try { AccessTools.Method(typeof(GUITradeBase), "BuyItems").Invoke(w, new object[] { ids, 1f, ZonesOf(w) }); return null; } catch (TargetInvocationException e) { return e.InnerException.ToString().Replace("\n", " "); }
    }
    private static List<string> Shelf(string shop, Func<string, bool> want) { return shops[shop].objContainer.ContainedCOs.Where(c => c.coStackHead == null && want(c.strCODef)).SelectMany(c => new[] { c }.Concat(c.aStack)).Select(c => c.strID).ToList(); }
    private static Dictionary<string, int> Sum(IEnumerable<CondOwner> l) { return l.Where(c => c.coStackHead == null).GroupBy(c => c.strCODef).ToDictionary(g => g.Key, g => g.Sum(c => c.StackCount)); }
    private static List<CondOwner> Bays() { return Aboard[dock].Where(c => c.strCODef == Bay).ToList(); }
    private static Dictionary<string, int> InBay() { return Sum(Bays().SelectMany(b => b.objContainer.ContainedCOs)); }
    private static List<CondOwner> OnFloor(string zone)
    {
        HashSet<int> tiles = new HashSet<int>(dock.mapZones[zone].aTiles);
        return Aboard[dock].Where(c => c.objCOParent == null && c.coStackHead == null && !c.HasCond("IsInstalled") && tiles.Contains(dock.GetTileIndexAtWorldCoords(c.tf.position.x, c.tf.position.y))).ToList();
    }

    private static readonly string[] Plant =
    {
        "ItmFusionReactorCore01Loose*4", "ItmFusionFieldCoils01Loose*2", "ItmFusionCorePump01Loose", "ItmFusionPelletFeeder01Loose*2", "ItmFusionLaserArray01Loose*4", "ItmFusionCryoPump01Loose*4", "ItmFusionFuelRegulator01Loose",
        "ItmFusionMHDGenerator01Loose", "ItmCapacitor01Loose", "ItmCanisterLHe01Loose", "ItmCanisterLHe02Loose", "ItmCanisterLH02Loose",
    }, Jets = { "ItmTsPeroxideJetLoose*8", "ItmTsShireLoose*4" };

    private static void Delivers()
    {
        Console.WriteLine("E. Buying at the drydock: the bay and the Deliveries zone (the game's own trade window, containers and stacking)");
        foreach (CondOwner b in Bays()) Check("a racking unit holds 400 piles, takes hull parts and conduit, and nobody can take it out or break it up", b.objContainer.gridLayout.gridID.Length == 400 && b.objContainer.AllowedCO(Thing(PlainWall)) && b.objContainer.AllowedCO(Thing(Conduit)) && !b.objContainer.AllowedCO(Thing("ItmFusionReactorCore01Loose")) && b.HasCond("IsIndestructable")
            && !DataHandler.dictInstallables.Values.Any(i => (i.strJobType == "uninstall" || i.strJobType == "dismantle") && i.CTThem != null && DataHandler.dictCTs.ContainsKey(i.CTThem) && DataHandler.GetCondTrigger(i.CTThem).Triggered(b)));
        At.Clear(); At[dock] = new List<Ship> { mine }; At[mine] = new List<Ship> { dock };
        foreach (Ship x in new[] { cassini, yard, dock }) Check("a counter at " + x.strRegID + " offers the player's ship docked at the drydock as a place to send to", Ship.GetOwnedDockedShips(player, x, true).Distinct().SequenceEqual(new[] { "MINE" }));
        CondOwner stranger = Thing("ItmCrate01"); stranger.bAlive = true;
        Check("the zones are the player's crew's, not a counter's nor a stranger's", dock.GetZones("IsZoneBarter", crew, false).Count == 3 && dock.GetZones("IsZoneBarter", shops[Hull], false).Count == 0 && dock.GetZones("IsZoneBarter", stranger, false).Count == 0);

        GUITrade w = Window_(Hull, false);
        Check("buying: goods go to the Delivery Bay and to Deliveries, never to Trade-in", ZonesOf(w).Keys.Select(z => z.strName).OrderBy(x => x).SequenceEqual(new[] { "Deliveries", "Delivery Bay" }), List(ZonesOf(w).Keys.Select(z => z.strName)));
        Check("the drydock is picked when the window opens, with the ship below it", Places(w).SequenceEqual(new[] { "Huygens Drydock", "MINE" }) && w.chkSellToZone.isOn && (string)AccessTools.Method(typeof(GUITradeBase), "GetSelectedBarterZoneShipId").Invoke(w, null) == Id, List(Places(w)));
        WatchTests.Set(w.chkSellToZone, "m_IsOn", false); Look(w);
        Check("switched off by the player it stays off", !w.chkSellToZone.isOn);
        At.Clear();
        w = Window_(Hull, false);
        Check("with no ship docked goods can still be sent, to the drydock", Places(w).SequenceEqual(new[] { "Huygens Drydock" }) && w.chkSellToZone.isOn);
        Look(w);
        Check("and still when the list is built again", w.chkSellToZone.isOn);

        traders[Hull].DebugRestock(); traders[Refit].DebugRestock();
        string why = Buy(w, Shelf(Hull, k => k == PlainWall || k == PlainFloor || k == Conduit));
        Check("130 walls, 350 floors and 150 conduits go into the bay, none on the floor", why == null && InBay().Count == 3 && InBay()[PlainWall] == 130 && InBay()[PlainFloor] == 350 && InBay()[Conduit] == 150 && OnFloor("Deliveries").Count == 0, why);
        foreach (string[] load in new[] { Plant, Jets })
        {
            w = Window_(Refit, false);
            List<string> goods = load.SelectMany(p => Shelf(Refit, k => k == p.Split('*')[0]).Take(p.Contains("*") ? int.Parse(p.Split('*')[1]) : 1)).ToList();
            why = Buy(w, goods);
            Check((load == Plant ? "a whole reactor plant" : "eight Cobs and four Shires") + " (" + goods.Count + " pieces) all stand in Deliveries", why == null && OnFloor("Deliveries").Sum(c => c.StackCount) == goods.Count && OnFloor("Trade-in").Count == 0, why + " " + OnFloor("Deliveries").Count + ", refused " + shorted);
            foreach (CondOwner c in OnFloor("Deliveries")) dock.RemoveCO(c);
        }

        // To the brim.
        int sent = 630, rounds = 0;
        w = Window_(Hull, false);
        Func<int> spilled = () => OnFloor("Deliveries").Where(c => c.strCODef == PlainWall || c.strCODef == PlainFloor).Sum(c => c.StackCount);
        while (rounds < 14 && spilled() == 0 && why == null)
        {
            traders[Hull].DebugRestock();
            List<string> ids = Shelf(Hull, k => k == PlainWall || k == PlainFloor);
            why = Buy(w, ids);
            sent += ids.Count; rounds++;
        }
        int cells = Bays().Sum(b => b.objContainer.gridLayout.gridID.Cast<string>().Count(x => !string.IsNullOrEmpty(x)));
        List<CondOwner> piles = Bays().SelectMany(b => b.objContainer.ContainedCOs.Where(c => c.coStackHead == null)).ToList();
        Console.WriteLine("    " + rounds + " more shelves of 480 bought: the bay holds " + InBay().Values.Sum() + " pieces in " + piles.Count + " piles");
        Check("the bay fills to its 800 piles, the rest goes on to Deliveries, and nothing is lost", cells == 800 && piles.Count == 800 && spilled() > 0 && (why == null ? InBay().Values.Sum() + spilled() == sent : shorted > 0), InBay().Values.Sum() + " + " + spilled() + " of " + sent + " " + why);
        CondOwner one = piles[100], from = one.objCOParent;
        from.objContainer.RemoveCO(one);
        Check("a pile taken out frees its place", from.objContainer.gridLayout.gridID.Cast<string>().Count(x => string.IsNullOrEmpty(x)) == 1);

        // Crew at work on a ship in the berth, with nothing carried over first.
        Console.WriteLine("    Building on the docked ship from the bay (the game's own search for what a job needs)");
        At[dock] = new List<Ship> { mine }; At[mine] = new List<Ship> { dock };
        foreach (string fit in new[] { "ItmWallTSDO01", "ItmFloorTSDO01", "ItmConduit01" })
        {
            JsonInstallable job = DataHandler.dictInstallables.Values.First(i => i.strJobType == "install" && i.aLootCOs != null && i.aLootCOs.Contains(fit));
            CondTrigger need = DataHandler.GetCondTrigger(job.aInputs[0].Split('=')[0]);
            List<CondOwner> found = new List<CondOwner>();
            mine.VisitCOs(need, true, true, false, c => found.Add(c));
            Check(fit + ": the crew's search from their own ship finds " + found.Count + " in the bay, reached from the tile before its rollers", found.Count > 100 && found.Where(c => c.objCOParent != null).All(c => c.objCOParent.strCODef == Bay && Walkable(c.objCOParent.GetPos("use"))), string.Join(" ", Bays().Select(b => b.tf.position + " " + b.GetPos("use")).ToArray()));
        }
        At.Clear();
    }
    private static bool Walkable(Vector2 p) { Tile t = dock.GetTileAtWorldCoords1(p.x, p.y, false); return t != null && t.coProps.HasCond("IsFloor") && !t.coProps.HasCond("IsWall") && !t.coProps.HasCond("IsObstruction"); }

    // ---------------------------------------------------------------- trade-ins

    /// <summary>A part with so much wear, or broken outright where the game has a broken form of it.</summary>
    private static CondOwner Worn(string kind, double share) { CondOwner c = Thing(kind); if (share > 0) c.AddCondAmount("StatDamage", share * c.GetCondAmount("StatDamageMax")); return c; }

    private static void TradesIn(string[] roots)
    {
        Console.WriteLine("F. The refit counter buys old equipment");
        Trader t = traders[Refit];
        t.DebugRestock();
        double pays = shops[Refit].GetCondAmount("DiscountBuy");
        Check("at an eighth of its own price, the same at every restock", Math.Abs(pays - 0.125) < 1e-6 && DataHandler.dictLoot["CONDTsYardTradeIn"].aCOs[0] == "DiscountBuy=1.0x0.125");
        Check("the hull counter buys nothing", !traders[Hull].CTBuy.Triggered(Thing(Wall)) && !traders[Hull].CTBuy.Triggered(Thing("ItmFusionReactorCore01Loose")));

        // Everything a ship can be stripped of.
        List<string> loose = DataHandler.dictInstallables.Values.Where(i => i.strJobType == "uninstall" && i.aLootCOs != null).SelectMany(i => i.aLootCOs).Distinct().Where(n => Base(n) != null).ToList();
        CondTrigger barter = DataHandler.GetCondTrigger("TIsBarter"), pod = DataHandler.GetCondTrigger("TIsCargoPodUninstalled");
        List<string> no = loose.Where(n => { CondOwner c = Thing(n); return barter.Triggered(c) && !c.HasCond("IsCargoPod") && !t.CTBuy.Triggered(c); }).ToList();
        Check("it takes all " + loose.Count + " things the game's own jobs take out of a ship, any maker's, whole or broken, but cargo pods", loose.Count > 300 && no.Count == 0, List(no));
        string[] takes = { "ItmWall1x1Loose", "ItmScrapSteel", "ItmScrapAluminum", "ItmHullPatch01", "ItmNavModTorchDrive", "ItmPartsMechSmall01", "ItmShipWeaponPDC01Loose" }, leaves = { "ItmPDACart01", "ItmPillAntibiotic01", "ItmCigViceroy01", "ItmTrencherKungPaoChicken", "ItmShirt01", "ItmAmmo9mm", "ItmWeaponPistol01", "OutfitEVA01", "ItmCargoPod01Loose" };
        Check("scrap, hull patches, console modules, small machine parts and ship's guns too", takes.All(n => t.CTBuy.Triggered(Thing(n))), List(takes.Where(n => !t.CTBuy.Triggered(Thing(n)))));
        Check("no cartridges, medicine, cigarettes, food, clothes, suits, hand weapons, ammunition or cargo", !leaves.Any(n => t.CTBuy.Triggered(Thing(n))), List(leaves.Where(n => t.CTBuy.Triggered(Thing(n)))));

        // Nothing can be bought anywhere to be sold here at a gain: read from the shops' own price files.
        var raw = new Dictionary<string, Loot>(); EquipmentTests.Read(roots, "loot", raw);
        var maps = new Dictionary<string, JsonGUIPropMap>(); EquipmentTests.Read(roots, "guipropmaps", maps);
        List<string> gain = new List<string>(); int sellers = 0;
        foreach (JsonGUIPropMap m in maps.Values)
        {
            Dictionary<string, string> d = DataHandler.ConvertStringArrayToDict(m.dictGUIPropMap);
            string cut, stock;
            if (d == null || !d.TryGetValue("strLootSellDiscount", out cut) || !raw.ContainsKey(cut) || !d.TryGetValue("strLoot", out stock)) continue;
            sellers++;
            string x = raw[cut].aCOs[0];
            if (double.Parse(x.Substring(x.LastIndexOf('x') + 1).Split('-')[0], System.Globalization.CultureInfo.InvariantCulture) > 2 * pays) continue;
            gain.AddRange(DataHandler.GetLoot(stock).GetLootNames().Where(n => Base(n) != null && t.CTBuy.Triggered(Thing(n))).Select(n => m.strName + ": " + n));
        }
        Check("none of the game's " + sellers + " shops sells a thing it takes for as little as twice what it pays", sellers > 50 && gain.Count == 0, List(gain));

        // The table for the notes, against what else pays for them.
        string[] factors = { "K-Leg licensed", "TIsBarterChargen", "0.41", "0.6", "K-Leg unlicensed", "TIsBarterOKLGSupplyKiosk", "0.4", "0.5", "Venus VORB", "TIsBarterVORBScrapKiosk", "0.4", "0.5" };
        Console.WriteLine("    paid for one, as it stands: here; then " + factors[0] + ", " + factors[4] + ", " + factors[8]);
        Action<string, string, int, double> row = (label, kind, n, wear) =>
        {
            CondOwner c = Worn(kind, wear);
            double own = c.GetTotalPrice(DataHandler.GetCondTrigger("TNever"), false, null) * n;
            List<string> cells = new List<string> { (own * pays).ToString("#,0") };
            for (int i = 0; i < factors.Length; i += 4) cells.Add(!DataHandler.GetCondTrigger(factors[i + 1]).Triggered(c) ? "no" : (own * double.Parse(factors[i + 2], System.Globalization.CultureInfo.InvariantCulture)).ToString("#,0") + " to " + (own * double.Parse(factors[i + 3], System.Globalization.CultureInfo.InvariantCulture)).ToString("#,0"));
            Console.WriteLine("      | " + label + " | " + string.Join(" | ", cells.ToArray()) + " |");
        };
        foreach (string[] k in new[] { new[] { "Sulaiman reactor core (4 pieces)", "ItmFusionReactorCore01", "4" }, new[] { "S-Lift", "ItmRCSCluster01", "1" }, new[] { "Kang intake", "ItmRCSDistro02", "1" } })
        {
            row(k[0], k[1] + "Loose", int.Parse(k[2]), 0);
            row(k[0] + ", broken", k[1] + "DmgLoose", int.Parse(k[2]), 0.95);
        }
        row("Wall, Testudo", PlainWall, 1, 0); row("Wall, Testudo, worn to its last", PlainWall, 1, 0.95);
        row("Wall, Langdon-Phillips", Wall, 1, 0); row("Wall, Langdon-Phillips, worn to its last", Wall, 1, 0.95);

        // Sold off the floor.
        foreach (CondOwner c in OnFloor("Deliveries")) dock.RemoveCO(c);
        CondOwner core = Thing("ItmFusionReactorCore01Loose"), broken = Worn("ItmRCSCluster01DmgLoose", 0.95), left = Thing("ItmRCSDistro02Loose");
        Vector2 a = dock.GetWorldCoordsAtTileIndex1(dock.mapZones["Trade-in"].aTiles[12]), b = dock.GetWorldCoordsAtTileIndex1(dock.mapZones["Trade-in"].aTiles[35]), d2 = dock.GetWorldCoordsAtTileIndex1(dock.mapZones["Deliveries"].aTiles[20]);
        core.tf.position = new Vector3(a.x, a.y, 0f); broken.tf.position = new Vector3(b.x, b.y, 0f); left.tf.position = new Vector3(d2.x, d2.y, 0f);
        foreach (CondOwner c in new[] { core, broken, left }) dock.AddCO(c, false);
        GUITrade w = Window_(Refit, true);
        Check("selling: the window looks in Trade-in and in Deliveries, not in the bay", ZonesOf(w).Keys.Select(z => z.strName).OrderBy(x => x).SequenceEqual(new[] { "Deliveries", "Trade-in" }), List(ZonesOf(w).Keys.Select(z => z.strName)));
        CondTrigger sellable = DataHandler.GetCondTrigger("TIsBarter");
        Dictionary<string, List<CondOwner>> rows = ZonesOf(w).ToDictionary(z => z.Key.strName, z => z.Value.GetCOsInZone(z.Key, sellable, true));
        Check("each lists what lies in it", rows["Trade-in"].Count == 2 && rows["Trade-in"].Contains(core) && rows["Trade-in"].Contains(broken) && rows["Deliveries"].SequenceEqual(new[] { left }), List(rows.SelectMany(r => r.Value.Select(c => r.Key + ":" + c.strCODef))));
        MarketManager markets = WatchTests.Alive<MarketManager>();
        AccessTools.Field(typeof(MonoSingleton<MarketManager>), "_instance").SetValue(null, markets); WatchTests.Set(markets, "_market", new Dictionary<string, ShipMarket>());
        double price = core.GetTotalPrice(t.CTBuy, false, Id), was = core.GetTotalPrice(t.CTBuy, false, null);
        Check("the drydock has no market of its own to move prices", price == was);
        dock.RemoveCO(core); dock.RemoveCO(broken);
        Check("the counter takes both, onto its own shelf", shops[Refit].AddCO(core, false, true, true) == null && shops[Refit].AddCO(broken, false, true, true) == null && shops[Refit].objContainer.ContainedCOs.Contains(core));
        double back = core.GetTotalPrice(t.CTSell, false, Id) * shops[Refit].GetCondAmount("DiscountSell");
        Check("until the next restock it is for sale there as the used part it is, at " + (back / (price * pays)).ToString("0") + " times what was paid for it, and not as new", back >= 1.2 * price - 0.01 && back > 9 * price * pays && !core.HasCond("IsPristine"));
        Check("a broken one is not for sale at all", !t.CTSell.Triggered(broken));
        double cheapest = Counts(RefitList).Keys.Where(k => Base(k) != null).Min(k => { CondOwner n = Thing(k); double p = n.GetTotalPrice(t.CTBuy, false, null); return p <= 0 ? 99 : p * 1.2 / (p * pays); });
        Check("nothing sold here can be sold back for more than a ninth of what it cost", cheapest > 9);
        t.DebugRestock();
        Check("a restock clears them away with the rest of the shelf", !shops[Refit].objContainer.ContainedCOs.Contains(core) && core.bDestroyed && broken.bDestroyed);
        Check("what was left on the floor is still there", OnFloor("Deliveries").Contains(left) && !left.bDestroyed);
    }

    private static void Kept()
    {
        Console.WriteLine("I. Saved and loaded");
        JsonShip js = DataHandler.dictShips[File];
        JsonShip back = LitJson.JsonMapper.ToObject<JsonShip>(LitJson.JsonMapper.ToJson(js));
        Check("the level's record survives the game's own writer and reader: parts, zones, their owners and tiles", back.aItems.Length == js.aItems.Length && back.aZones.Length == 3 && back.aZones.Select(z => z.strName + z.strTargetPSpec + z.aTiles.Length).SequenceEqual(js.aZones.Select(z => z.strName + z.strTargetPSpec + z.aTiles.Length)));
        // A full bay as a save puts it back: each pile straight into the place it had (Ship.SpawnItems), not through its opening.
        CondOwner was = Bays()[0], now = Thing(Bay);
        foreach (CondOwner c in was.objContainer.ContainedCOs.Where(x => x.coStackHead == null).ToList()) { PairXY at = c.pairInventoryXY; was.objContainer.RemoveCOSimple(c); now.objContainer.AddCOSimple(c, at); }
        int cells = now.objContainer.gridLayout.gridID.Cast<string>().Count(x => !string.IsNullOrEmpty(x)), piles = now.objContainer.ContainedCOs.Count(c => c.coStackHead == null);
        Check("a loaded bay has every pile in the place it had (" + piles + ")", piles >= 399 && cells == piles);
        CondOwner more = Thing("ItmDoor01ClosedLoose");
        Check("and once full still refuses more", cells < 400 || now.objContainer.AddCO(more) == more);
    }

    // ---------------------------------------------------------------- the open deck

    private static void Outside()
    {
        Console.WriteLine("J. The open deck (the game's own fitting, trimming and walking rules)");
        Type mod = torch.GetType("Torchship.DrydockDeck", true);
        Func<string, object> held = n => mod.GetField(n, Any).GetValue(null);
        Func<string, object[], object> call = (n, a) => mod.GetMethod(n, Any).Invoke(null, a);
        string text = new System.IO.StreamReader(torch.GetManifestResourceStream("TsHuygensDeck.txt")).ReadToEnd();
        Torchship.DeckModel plan = new Torchship.DeckModel(text);
        JsonShip js = DataHandler.dictShips[File];
        JsonItem port = js.aItems.First(i => i.strName.StartsWith("ItmDockSys", StringComparison.Ordinal));

        // The picture.
        Check("Titanmax: 101 tiles wide, centred on the berth, and 112 deep from it, with 54 lamps, none in the approach lane", plan.Class == "Titanmax" && plan.Wide == 101 && plan.Left + 50 == port.fX - js.vShipPos.x && plan.Top + plan.High - 1 - (js.vShipPos.y - port.fY) == 111.5 && plan.Lamps.Count == 54 && plan.Lamps.All(l => Math.Abs(l[0] - 51) > 4), plan.Wide + ", " + (plan.Top + plan.High - 1 - (js.vShipPos.y - port.fY)) + ", " + plan.Lamps.Count);
        Func<string, KeyValuePair<int, byte[]>> art = n =>
        {
            byte[] b = new byte[16 * 16 * 4];
            for (int i = 0; i < 256; i++) { b[4 * i] = (byte)(i % 16 * 10); b[4 * i + 1] = (byte)(i / 16 * 10); b[4 * i + 2] = (byte)n.Length; b[4 * i + 3] = (byte)(n.StartsWith("Itm", StringComparison.Ordinal) || n.StartsWith("lights", StringComparison.Ordinal) ? 0 : 255); }
            return new KeyValuePair<int, byte[]>(16, b);
        };
        byte[] flat = plan.Compose(art, false), relief = plan.Compose(art, true);
        Func<byte[], int, int, int, int, int> px = (img, col, row, x, y) => { int at = 4 * (((row - plan.Top) * 16 + y) * plan.Wide * 16 + (col - plan.Left) * 16 + x); return img[at] * 1000 + img[at + 1]; };
        Check("its picture is one, of the game's plates, with nothing left open; the lane's right edge is the left one turned round, and its relief with it", flat.Length == 4 * 1616 * 2112 && Enumerable.Range(0, 1616 * 2112).All(i => flat[4 * i + 3] == 255)
            && px(flat, 47, 63, 3, 5) == 30050 && px(flat, 55, 63, 3, 5) == 120100 && px(relief, 47, 63, 3, 5) == 30050 && px(relief, 55, 63, 3, 5) == (255 - 120) * 1000 + 255 - 100);
        Check("the mod asks the game for no picture but the plates, the lamps' and the lettering's, all of which it has", plan.Plates.Values.SelectMany(p => new[] { p.Picture, p.Picture + "n", p.Over }).Concat(plan.Signs.Select(x => x.Picture)).Where(x => x != null).All(x => System.IO.File.Exists(roots0 + "/../images/" + x + ".png")));

        // The station's tiles, as Ship.UpdateTiles counts them out: every part's own and one round it.
        float left = 999, right = -999, top = -999, low = 999;
        foreach (JsonItem i in js.aItems.Where(i => Base(i.strName) != null && i.strName != "Compartment"))
        {
            JsonItemDef d = DataHandler.dictItemDefs[Base(i.strName).strItemDef];
            int w = d.nCols, h = d.aSocketAdds.Length / d.nCols;
            if (Math.Round(i.fRotation / 90.0) % 2 != 0) { int was = w; w = h; h = was; }
            left = Math.Min(left, i.fX - (w - 1) / 2f - 1); right = Math.Max(right, i.fX + (w - 1) / 2f + 1); top = Math.Max(top, i.fY + (h - 1) / 2f + 1); low = Math.Min(low, i.fY - (h - 1) / 2f - 1);
        }
        Check("the level's own tiles reach the deck's far corners, and are the " + js.nCols + " by " + js.nRows + " its file counts its zones by", left == js.vShipPos.x && top == js.vShipPos.y && right - left + 1 == js.nCols && top - low + 1 == js.nRows && js.nCols > plan.Left + plan.Wide && js.nRows > plan.Top + plan.High, left + ".." + right + ", " + top + ".." + low);
        CondOwner corner = Thing("ItmTsDeckCorner");
        Check("what holds them out is nothing one meets: two parts of one tile that put nothing on it, passed over by docking and building", js.aItems.Count(i => i.strName == "ItmTsDeckCorner") == 2 && corner.HasCond("IsSystem") && corner.HasCond("IsInstalled") && corner.Item.nWidthInTiles == 1 && corner.Item.aSocketAdds.All(l => l.GetLootNames().Count == 0));
        int rows = dock.nRows;
        for (int i = 0; i < 4; i++) TileUtils.TrimTiles(dock);
        Check("and a save or a casting off does not trim them away", dock.nRows == rows && dock.aTiles.Count == rows * dock.nCols && dock.nRows == js.nRows);

        // Laid under the berth however the level has been turned and moved to meet a ship.
        Check("the file has no background of its own, so a save cannot put a second one down", (js.aBGNames ?? new string[0]).Length == 0 && Grounds.Count == 0);
        CondOwner stands = Thing(port.strName);
        WatchTests.Set(dock, "aDocksys", new List<CondOwner> { stands });
        for (int q = 3; q >= 0; q--)
        {
            Func<double, double, double[]> game = (x, y) => { for (int i = 0; i < q; i++) { double was = x; x = y; y = -was; } return q == 0 ? new[] { x, y } : new[] { x + 7, y - 31 }; };      // Ship.RotateCW, then MoveShip
            double[] p = game(port.fX, port.fY);
            stands.tf.position = new Vector3((float)p[0], (float)p[1], 0f);
            stands.tf.rotation = Quaternion.Euler(0f, 0f, port.fRotation - 90f * q);
            Grounds.Clear(); mod.GetField("laid", Any).SetValue(null, null);
            call("Lay", new object[] { dock });
            Item deck = Grounds.Single(g => g.Key == "ItmTsDeck").Value;
            double[] mid = game(js.vShipPos.x + plan.Left + 50, js.vShipPos.y - plan.Top - 65.5);
            List<Vector3> lit = Grounds.Where(g => g.Key == "ItmTsDeckLamp").Select(g => g.Value.TF.position).ToList();
            bool lamps = plan.Lamps.All(l => { double[] at = game(js.vShipPos.x + l[0], js.vShipPos.y - l[1]); return lit.Any(v => Math.Abs(v.x - at[0]) < 0.01 && Math.Abs(v.y - at[1]) < 0.01); });
            Check("laid with the level turned " + q + " quarters" + (q == 0 ? "" : " and moved") + ": the deck and its lamps lie by the berth as planned", Math.Abs(deck.TF.position.x - mid[0]) < 0.01 && Math.Abs(deck.TF.position.y - mid[1]) < 0.01 && lit.Count == 56 && lamps && Math.Abs(Mathf.DeltaAngle(deck.TF.rotation.eulerAngles.z, -90f * q)) < 0.1);
            JsonItem[] walls = js.aItems.Where(i => i.strName == "ItmTsBridgeWall").ToArray();
            Item[] parts = Grounds.Where(g => g.Key == "ItmTsBridge").Select(g => g.Value).ToArray();
            // Every wall of the corridor has one of the pictures' outer columns under it: three tiles from the middle, and within the two either way that a section is long.
            bool under = parts.Length == 3 && walls.Length == 24 && walls.All(w => parts.Count(s =>
            {
                double[] at = game(w.fX, w.fY); double dx = Math.Abs(at[0] - s.TF.position.x), dy = Math.Abs(at[1] - s.TF.position.y);
                return q % 2 == 0 ? Math.Abs(dx - 3) < 0.01 && dy < 2 : Math.Abs(dy - 3) < 0.01 && dx < 2;
            }) == 1);
            Check("  and the corridor's three sections lie under its walls, end to end", under);
            double[] edge = game(js.vShipPos.x + 1, js.vShipPos.y - 151), off = game(js.vShipPos.x + 1, js.vShipPos.y - 152);
            Check("  and is walked on to its far corner and no further", (bool)call("On", new object[] { new Vector3((float)edge[0], (float)edge[1], 0f) }) && !(bool)call("On", new object[] { new Vector3((float)off[0], (float)off[1], 0f) }));
        }
        call("Lay", new object[] { dock });
        Check("spawned again while it lies there, it is not laid twice", Grounds.Count == 60);

        // Walking and lying about on it.
        Func<int, int, Vector3> spot = (c, r) => new Vector3(js.vShipPos.x + 51 + c, js.vShipPos.y - 40 - r, 0f);      // from the first row past the port
        Func<int, int, Tile> tile = (c, r) => dock.GetTileAtWorldCoords1(js.vShipPos.x + 51 + c, js.vShipPos.y - 40 - r, false);
        foreach (Tile t in dock.aTiles) WatchTests.Set(t.coProps, "_objShip", dock);
        Check("the deck is no floor: bare tiles, open to space", new[] { tile(-20, 12), tile(0, 32), tile(50, 111) }.All(t => t.coProps.mapConds.Count == 0) && js.aRooms.Single(x => x.bVoid).aTiles.Contains(151 * js.nCols + 101));
        PathResult way = new PathResult(true);
        dock.objSS.bGrounded = false;
        Check("crew can stand on any of it, walking as on a floor; past its edge they float", new[] { tile(-20, 12), tile(0, 32), tile(50, 111) }.All(t => t.IsWalkable(player, way) && !Tile.IsFloatTile(t)) && Tile.IsFloatTile(tile(51, 12)) && Tile.IsFloatTile(tile(20, -23)));
        Check("the corridor is walked from the lock to the port between walls, and is one airlock with the lock", Enumerable.Range(-13, 12).All(r => Enumerable.Range(-2, 5).All(c => tile(c, r).IsWalkable(player, way)) && !tile(-3, r).IsWalkable(player, way) && !tile(3, r).IsWalkable(player, way))
            && js.aRooms.Single(x => x.aTiles.Contains(27 * js.nCols + 51)) == js.aRooms.Single(x => x.aTiles.Contains(23 * js.nCols + 51)) && js.aRooms.Single(x => x.aTiles.Contains(38 * js.nCols + 51)) == js.aRooms.Single(x => x.aTiles.Contains(23 * js.nCols + 51)));
        foreach (string[] k in new[] { new[] { "ItmTsBridgeWall", "ItmWall1x1" }, new[] { "ItmTsBridgeFloor", "ItmFloorGrate01" } })
        {
            JsonItemDef ours = DataHandler.dictItemDefs[k[0]], stock = DataHandler.dictItemDefs[k[1]];
            CondOwner part = Thing(k[0]);
            Check(k[0] + " is stock's " + k[1] + " to everything but the eye, and nobody can take it out, mend it or break it", ours.aSocketAdds.SequenceEqual(stock.aSocketAdds) && ours.aShadowBoxes.SequenceEqual(stock.aShadowBoxes) && ours.strImg == "blank" && !ours.bHasSpriteSheet && stock.strImg != "blank"
                && part.HasCond("IsIndestructable") && part.HasCond("IsInstalled") && !part.mapConds.Keys.Any(n => n.Contains("Progress")) && DataHandler.dictCOs[k[1]].aUpdateCommands.Length + DataHandler.dictCOs[k[1]].aStartingConds.Length > DataHandler.dictCOs[k[0]].aStartingConds.Length);
        }
        CondOwner crate = Thing("ItmCrate01"); Vector3 lies; WatchTests.Set(crate.Item, "_co", crate);
        bool fits = TileUtils.TryFitItem(crate.Item, dock, new JsonZone { aTiles = new[] { 72 * js.nCols + 66, 72 * js.nCols + 67, 71 * js.nCols + 66, 71 * js.nCols + 67 }, strRegID = Id }, out lies);
        Check("a crate can be put down there and does not drift off, the level being weightless", fits && lies.x == spot(15, 32).x + 0.5f && lies.y == spot(15, 32).y + 0.5f && !tile(15, 32).IsEvaTileWithGravitation(), fits + " " + lies);
        Check("and the level's docking port is on its books again afterwards", dock.aDocksys.Single() == stands);
        MethodInfo says = torch.GetType("Torchship.Drydock", true).GetNestedType("Answer", Any).GetMethod("Postfix", Any);
        Func<string> told = () => { ShipMessage m = new ShipMessage { SenderRegId = Id, MessageText = "Your ship does not fit at our docking facility" }; says.Invoke(null, new object[] { DataHandler.GetInteraction("SHIPDockWithShipDenyDoesNotFit"), m }); return m.MessageText; };
        string clear = told();
        crate.tf.position = lies; dock.AddCO(crate, true);
        string littered = told();
        Console.WriteLine("    with goods out on the deck a refused ship hears: " + littered);
        Check("a ship refused for want of room is told of goods on the deck, and only when there are some", clear.EndsWith("facility", StringComparison.Ordinal) && littered.Contains("goods or people on the deck"));
        dock.RemoveCO(crate);
        JsonShip was_ = dock.json; JsonShip far = js.Clone();
        far.aItems = js.aItems.Concat(new[] { new JsonItem { strName = "ItmCrate01", strID = "far", fX = lies.x, fY = lies.y } }).ToArray();
        WatchTests.Set(dock, "nLoadState", Ship.Loaded.Shallow);
        WatchTests.Set(dock, "json", js); clear = told(); WatchTests.Set(dock, "json", far); littered = told();
        WatchTests.Set(dock, "json", was_); WatchTests.Set(dock, "nLoadState", Ship.Loaded.Full);
        Check("the same when she is still far off and the level is only a record", clear.EndsWith("facility", StringComparison.Ordinal) && littered.Contains("goods or people on the deck"));

        // A ship of ten by ten in the berth, and hull built out from her.
        Ship hers = Deck<Ship>("HERS", 12, 12, js.vShipPos.x + 45, js.vShipPos.y - 41);
        foreach (Tile t in hers.aTiles) WatchTests.Set(t.coProps, "_objShip", hers);
        CondOwner lock_ = Thing(port.strName); lock_.tf.position = spot(0, 1); lock_.tf.rotation = Quaternion.Euler(0f, 0f, port.fRotation + 180f);
        WatchTests.Set(hers, "aDocksys", new List<CondOwner> { lock_ });
        for (int i = 0; i < 100; i++) { CondOwner w = Thing("ItmWallTSDO01"); w.tf.position = spot(i % 10 - 5, i / 10 + 2); hers.AddCO(w, true); }
        At[dock] = new List<Ship> { hers }; At[hers] = new List<Ship> { dock };
        WatchTests.Set(dock, "aDocked", new Dictionary<string, Ship> { { "a", hers } }); WatchTests.Set(hers, "aDocked", new Dictionary<string, Ship> { { "b", dock } });
        Func<string, Ship, int, int, bool> may = (kind, from, c, r) => { CondOwner part = Thing(kind); part.tf.position = spot(c, r); WatchTests.Set(part.Item, "_co", part); return part.Item.CheckFit(spot(c, r), from); };
        foreach (string kind in new[] { "ItmWallTSDO01", "ItmFloorTSDO01" })
            Check(kind + " can be ordered against her hull, two and ten tiles out over the deck, by crew aboard her and by crew out on the deck", new[] { hers, dock }.All(from => may(kind, from, 5, 7) && may(kind, from, 6, 7) && may(kind, from, 15, 7) && may(kind, from, 0, 12)));
        Check("but not past her docking line, beside the corridor: that is the game's rule for every ship", !may("ItmWallTSDO01", dock, -20, -4) && !may("ItmWallTSDO01", hers, -20, -4));
        CondOwner goods = Thing("ItmCrate01"); goods.tf.position = spot(6, 8); dock.AddCO(goods, true);
        crew.tf.position = spot(6, 6); Aboard[dock].Add(crew); WatchTests.Set(crew, "_objShip", dock);
        Check("goods and crew standing beside the hull do not stop it", may("ItmWallTSDO01", hers, 5, 7) && may("ItmWallTSDO01", dock, 5, 7));
        Aboard[dock].Remove(crew);
        CondOwner fixedThere = Thing(Fuel); fixedThere.tf.position = spot(7, 10) - new Vector3(0.5f, 0.5f, 0f); dock.AddCO(fixedThere, true);
        Check("a part of the drydock's own there would, as the game has it", !may("ItmWallTSDO01", hers, 5, 10));
        dock.RemoveCO(fixedThere);
        foreach (int c in new[] { 5, 15 })
        {
            CondOwner sign = Thing("ItmWallTSDO01"); sign.AddCondAmount("IsPlaceholder", 1.0); sign.tf.position = spot(c, 10);
            dock.AddCO(sign, true);
            Check("the order " + (c - 4) + " out from her hull is hers, not the drydock's", sign.ship == hers && Aboard[hers].Contains(sign) && !Aboard[dock].Contains(sign));
        }
        CondOwner loose = Thing("ItmCrate01"); loose.tf.position = spot(20, 17); dock.AddCO(loose, true);
        Check("a crate put down on the deck is the drydock's, and stays when she leaves", loose.ship == dock);
        Check("a lamp under her is out and one beside her lit", (bool)call("Covered", new object[] { spot(-5, 4) }) && !(bool)call("Covered", new object[] { spot(-13, 4) }));
        WatchTests.Set(dock, "aDocked", new Dictionary<string, Ship>());
        At.Clear();
    }

    // ---------------------------------------------------------------- the open berth

    private static readonly List<GCHandle> Kept_ = new List<GCHandle>();
    private static readonly Dictionary<IntPtr, IntPtr> Bodies = new Dictionary<IntPtr, IntPtr>();
    private static readonly Upward Body = a => { IntPtr h; return Bodies.TryGetValue(a, out h) ? h : IntPtr.Zero; };
    /// <summary>Lets the game find where a thing is by asking the thing, as well as by the shortcut it keeps.</summary>
    private static CondOwner Bodied(CondOwner co)
    {
        GCHandle h = GCHandle.Alloc(co.tf); Kept_.Add(h);
        IntPtr self_ = Marshal.AllocHGlobal(64);
        Marshal.Copy(new byte[64], 0, self_, 64);
        Marshal.WriteInt32(self_, 1000000 + Kept_.Count);
        AccessTools.Field(typeof(UnityEngine.Object), "m_CachedPtr").SetValue(co, self_);
        Bodies[self_] = GCHandle.ToIntPtr(h);
        WatchTests.Set(co.Item, "_tf", co.tf);
        return co;
    }
    private static ShipSitu Orbit(bool station)
    {
        ShipSitu o = new ShipSitu(false);
        o.bIsBO = station; o.bIsNoFees = false; o.vPosx = 5.0; o.Size = 10;
        return o;
    }

    private static void Moored()
    {
        Console.WriteLine("K. The open berth (the game's own docking, mooring, account books and building rules)");
        real = true;
        CrewSim.objInstance = CrewSim.objInstance ?? WatchTests.Alive<CrewSim>();
        dock = Dock();
        JsonShip js = DataHandler.dictShips[File];
        JsonItem port = js.aItems.First(i => i.strName.StartsWith("ItmDockSys", StringComparison.Ordinal));
        Func<string, string, float, float, float, Ship, CondOwner> fit = (kind, name, x, y, turned, to) =>
        {
            CondOwner co = Bodied(Thing(kind));
            DataHandler.mapCOs.Remove(co.strID); WatchTests.Set(co, "_strID", name); DataHandler.mapCOs[name] = co;
            co.tf.position = new Vector3(x, y, 0f);
            co.Item.fLastRotation = turned; co.tf.rotation = Quaternion.Euler(0f, 0f, turned);
            to.AddCO(co, true);
            return co;
        };
        WatchTests.Set(dock, "aDockingPorts", new List<string>());
        CondOwner stands = fit(port.strName, "berth-1", port.fX, port.fY, port.fRotation, dock);
        dock.json = new JsonShip { strName = Id, strRegID = Id, aItems = new JsonItem[0] };
        Ship hers = Berth(Deck<Ship>("MINE", 14, 24, 200f, 100f), false, false);
        hers.json = new JsonShip { strName = "MINE", strRegID = "MINE", aItems = new JsonItem[0] };
        WatchTests.Set(hers, "aDockingPorts", new List<string>());
        CondOwner primary = fit("ItmDockSys02Closed", "hers-1", 206f, 90.5f, 0f, hers);
        Check("her primary airlock is among her airlocks by the game's own test", hers.aDocksys.Contains(primary) && hers.PrimaryDockingPortID == "hers-1");
        for (int i = 0; i < 60; i++) { CondOwner w = Bodied(Thing("ItmWallTSDO01")); w.tf.position = new Vector3(202f + i % 10, 89f - i / 10, 0f); hers.AddCO(w, true); }
        foreach (Ship s in new[] { dock, hers }) AccessTools.Property(typeof(Ship), "objSS").SetValue(s, Orbit(s == dock), null);
        stars = Sky(cassini, yard, dock, home, hers);
        foreach (Ship x in new[] { dock, hers }) foreach (Tile t in x.aTiles) WatchTests.Set(t.coProps, "_objShip", x);
        Type deckOf = torch.GetType("Torchship.DrydockDeck", true);
        deckOf.GetField("laid", Any).SetValue(null, null);
        deckOf.GetMethod("Lay", Any).Invoke(null, new object[] { dock });
        AccessTools.Field(typeof(CrewSim), "aLoadedShips").SetValue(null, new List<Ship> { hers, dock });
        stars.aBOs = new Dictionary<string, BodyOrbit>();
        mine = hers;
        WatchTests.Set(player, "_objShip", hers);
        Type berth = torch.GetType("Torchship.OpenBerth", true), locks = torch.GetType("Torchship.Airlocks", true);
        Func<Ship, bool> holds = x => (bool)berth.GetMethod("Holds", Any).Invoke(null, new object[] { x });
        List<string> actions = ((HashSet<string>)locks.GetField("Removals", Any).GetValue(null)).ToList();
        MethodInfo rule = torch.GetType("Torchship.AirlockLastOne", true).GetMethod("Postfix", Any);
        // Asks the mod's rule about one action on one airlock, the game having allowed it.
        Func<string, CondOwner, string> takeOut = (action, co) =>
        {
            Interaction ia = DataHandler.GetInteraction("Wait") ?? new Interaction(); ia.strName = action;
            ia.AddFailReason("main", " ");        // as the game leaves it on one it allows
            object[] a = { ia, co, true };
            rule.Invoke(null, a);
            return (bool)a[2] ? null : ia.FailReasons(true, true, false).Trim();
        };
        Func<string, Ship, float, float, float, bool> may = (kind, from, x, y, turned) => { CondOwner part = Bodied(Thing(kind)); part.tf.position = new Vector3(x, y, 0f); part.Item.fLastRotation = turned; WatchTests.Set(part.Item, "_co", part); return part.Item.CheckFit(new Vector3(x, y, 0f), from); };

        // Out in space first.
        string alone = takeOut("ACTDockSys02ClosedUninstall", primary);
        CondOwner second = fit("ItmDockSys03Closed", "hers-2", 208f, 83.5f, 180f, hers);
        Check("in space the last exterior airlock stays, for every way of taking one out (" + actions.Count / 2 + "), and either comes out while she has the other", alone != null && actions.Count >= 12 && actions.All(a => takeOut(a, primary) == null && takeOut(a, second) == null), alone);
        hers.RemoveCO(second);
        Check("and once that one is gone the primary is the last again", actions.All(a => takeOut(a, primary) != null));

        // The replies, as the player goes through them.
        object page = FormatterServices.GetUninitializedObject(typeof(MFDComms));
        WatchTests.Set(player, "_objShip", hers);
        Func<string, bool, List<Interaction>> picks = (what, open) =>
        {
            Interaction reply = DataHandler.GetInteraction(what);
            if (open) reply.strTitle = "Huygens Drydock open berth, suits, $5,000";
            return (List<Interaction>)AccessTools.Method(typeof(MFDComms), "BuildInvIas").Invoke(page, new object[] { reply, dock.ShipCO });
        };
        Interaction asked = DataHandler.GetInteraction("SHIPMultiDockSelect"); asked.strTitle = "Huygens Drydock open berth, suits, $5,000";
        Func<Interaction, bool> about = i => (bool)berth.GetMethod("About", Any).Invoke(null, new object[] { i });
        Check("what the player asks is told apart by the line picked", about(asked) && !about(DataHandler.GetInteraction("SHIPMultiDockSelect")));
        Func<string, bool, Interaction, string> says = (what, open, answer) =>
        {
            MethodInfo set = berth.GetNestedType("Asked", Any).GetMethod("Prefix", Any), end = berth.GetNestedType("Asked", Any).GetMethod("Finalizer", Any);
            Interaction ask = DataHandler.GetInteraction("SHIPMultiDockSelect"); if (open) ask.strTitle = asked.strTitle;
            set.Invoke(null, new object[] { dock, new ShipMessage { Interaction = ask } });
            answer.objUs = dock.ShipCO; answer.objThem = hers.ShipCO;
            string said = dock.Comms.SendMessage(answer, "").MessageText;
            end.Invoke(null, null);
            return said;
        };
        WatchTests.Set(stars, "_messagesEnRoute", new Dictionary<string, ShipMessage>());
        Interaction yes = DataHandler.GetInteraction("SHIPMultiDockSelectAllow");
        string words = says("SHIPMultiDockSelectAllow", true, yes);
        Console.WriteLine("    asked for the open berth the drydock answers: " + words);
        Check("the answer says she will be moored in the open, that it takes suits, and the charge, and is marked for the list of ports", words.Contains("needs a suit") && words.Contains("$5,000") && about(yes));
        Interaction plain = DataHandler.GetInteraction("SHIPMultiDockSelectAllow");
        Check("and asked for the corridor it says none of that", !says("SHIPMultiDockSelectAllow", false, plain).Contains("suit") && !about(plain));
        List<Interaction> ports = picks("SHIPMultiDockSelectAllow", true), usual = picks("SHIPMultiDockSelectAllow", false);
        Console.WriteLine("    ports offered: " + string.Join("; ", ports.Select(i => i.strTitle + " = " + i.LootCTsThem.aCOs[0]).ToArray()) + " | " + string.Join("; ", usual.Select(i => i.strTitle + " = " + i.LootCTsThem.aCOs[0]).ToArray()));
        Check("the ports are then offered by the game's own look at whether she fits, as the open berth or as the port", ports.Count == 1 && usual.Count == 1 && ports[0].strTitle == "OPEN BERTH BER" && !usual[0].strTitle.Contains("OPEN") && about(ports[0]) && !about(usual[0]));
        string id = ports.Count == 0 ? "berth-1~open" : ports[0].LootCTsThem.aCOs[0].Split('=')[0].Split('#')[1];
        Check("the clearance keeps which it was, and its page calls it by name", id == "berth-1~open" && dock.GetPortName(id) == "OPEN BERTH", id + " " + dock.GetPortName(id));

        // Docking.
        cassini.objSS.bIsRegion = true;
        AccessTools.Method(typeof(Ledger), "Init").Invoke(null, AccessTools.Method(typeof(Ledger), "Init").GetParameters().Select(x => (object)null).ToArray());
        string owes = "SVIR" + DataHandler.GetString("GUI_REFUEL_PORT_SUFFIX");
        Func<List<LedgerLI>> bill = () => Ledger.GetUnpaidLIs(owes, "player", null, false, "MINE");
        Vector3 before = primary.tf.position; Vector2 deck = dock.vShipPos;
        Action<string> come = with => { hers.Comms.Clearance = new Clearance { TargetRegId = Id, DockID = with }; };
        come("berth-1");
        CrewSim.DockShip(hers, Id, null, null, hers.Comms.Clearance);
        float atPort = bill().Sum(l => l.fAmount);
        Check("asked for the corridor she docks at the port as before, moored to nothing", !holds(hers) && hers.GetDockedShipsAndPortIDs().Keys.Single() == "hers-1" && (stands.tf.position - primary.tf.position).magnitude == 2f && primary.HasCond("IsDockSysInUse"), string.Join(" ", hers.GetDockedShipsAndPortIDs().Keys.ToArray()) + " " + stands.tf.position + primary.tf.position + primary.HasCond("IsDockSysInUse"));
        CrewSim.UndockShip(hers, dock, false);
        AccessTools.Method(typeof(Ledger), "Init").Invoke(null, AccessTools.Method(typeof(Ledger), "Init").GetParameters().Select(x => (object)null).ToArray());
        come(id);
        Ship at = CrewSim.DockShip(hers, Id, null, null, hers.Comms.Clearance);
        Vector3 gap = stands.tf.position - primary.tf.position;
        Func<Ship, List<string>> moorings = x => x.GetMappedCos().Values.Where(c => c.strID.StartsWith("MP|", StringComparison.Ordinal)).Select(c => c.strID).ToList();
        Check("asked for the open berth she is held by one of the game's moorings on each side, and by nothing else", at == dock && holds(hers) && holds(dock) && hers.GetDockedShipsAndPortIDs().Count == 1 && dock.GetDockedShipsAndPortIDs().Count == 1 && moorings(hers).Single() == hers.GetDockedShipsAndPortIDs().Keys.Single() && moorings(dock).Single() == dock.GetDockedShipsAndPortIDs().Keys.Single());
        Check("in line with the berth, with twelve clear tiles between the corridor's end and her airlock, which faces it and is joined to nothing", gap.x == 0f && gap.y == 14f && primary.tf.position == before && !primary.HasCond("IsDockSysInUse") && !stands.HasCond("IsDockSysInUse"), gap.ToString());
        Check("a mooring is no airlock of either's", hers.aDocksys.Single() == primary && dock.aDocksys.Single() == stands && !DataHandler.GetCondTrigger("TIsDockSysInstalled").Triggered(Thing("MooringPort")));
        Check("billed once, as at the port, the $5,000 with it", bill().Sum(l => l.fAmount) == atPort && atPort > 5000f && bill().Count(l => l.fAmount == 5000f) == 1, bill().Sum(l => l.fAmount) + " / " + atPort);

        // Held as a docked ship is.
        Check("the game takes her for docked at the drydock and not for moored: clearance, clamps and warnings go by it", hers.IsDocked(true) && dock.IsDocked(true) && hers.IsDockedWith(dock) && !hers.IsMooredWith(dock) && !dock.IsMooredWith(hers) && !hers.IsMoored() && !dock.IsMoored() && hers.GetDockedBO() == dock);
        Check("her place is fixed to the station's, so jets, torch and autopilots have nothing to move", hers.objSS.bBOLocked);
        CrewSim.UnMoorShip(hers, dock); hers.UnMoorFrom(dock); dock.UnMoorFrom(hers);
        Check("nothing that undoes a mooring lets her go", holds(hers) && holds(dock) && moorings(hers).Count == 1);
        Check("no other ship is offered the berth while she lies there, either way", dock.GetOpenDockingPorts().Count == 0);

        // Saved and loaded, at each stage of the job, with the player on either side.
        Func<Vector3> between = () => stands.tf.position - hers.GetCOByID(moorings(hers).Single()).tf.position;
        float bow = 0f, mid = 0f;
        Action<string> reload = stage =>
        {
            Vector3 was = between(); int unpaid = bill().Count; string airlocks = string.Join(" ", hers.aDocksys.Select(c => c.strID).ToArray()), active = hers.PrimaryDockingPortID;
            foreach (bool herFirst in new[] { true, false })
            {
                foreach (Ship x in new[] { hers, dock }) { WatchTests.Set(x, "aDocked", new Dictionary<string, Ship>()); x.ResetDockedCache(); x.objSS._dockGroup = null; }
                dock.MoveShip(new Vector2(40f, 17f));        // the level comes back where its file has it
                (herFirst ? hers : dock).InitDocking(Ship.Loaded.Full);
                Check("saved " + stage + " and loaded, " + (herFirst ? "the player aboard her" : "the player out on the deck") + ": held in the same place, to the station, at no new charge, her airlocks as they were", holds(hers) && holds(dock) && between() == was && hers.objSS.bBOLocked && hers.IsDocked(true) && !hers.IsMoored() && bill().Count == unpaid && moorings(hers).Count == 1 && moorings(dock).Count == 1
                    && string.Join(" ", hers.aDocksys.Select(c => c.strID).ToArray()) == airlocks && hers.PrimaryDockingPortID == active && hers.aDocksys.All(c => !c.HasCond("IsDockSysInUse")), between() + " was " + was);
            }
            mid = stands.tf.position.x; bow = stands.tf.position.y - 14f;        // loaded with the player on the deck, it was she who came to the level
        };
        reload("with her airlock where it was");

        // The job: the airlock out, hull ahead of where it stood, an airlock at the new front.
        Check("while it is fitted the game lets nothing be built past her airlock", !may("ItmWallTSDO01", hers, mid + 4, bow + 4, 0f) && !may("ItmWallTSDO01", dock, mid + 4, bow + 4, 0f));
        Check("here her last airlock comes out, by every way", actions.All(a => takeOut(a, primary) == null));
        Check("but the drydock's own port does not", actions.All(a => takeOut(a, stands) != null));

        // Leaving, asked of the port's own look at bills.
        Interaction granted = DataHandler.GetInteraction("SHIPUndockAllow");
        granted.objUs = dock.ShipCO; granted.objThem = hers.ShipCO;
        MethodInfo fees = AccessTools.Method(typeof(Comms), "CheckDockingFees");
        Func<Ship, Interaction> leave = from => { Interaction ask = DataHandler.GetInteraction("Wait"); ask.objUs = player; return (Interaction)fees.Invoke(from.Comms, new object[] { new ShipMessage { SenderRegId = "MINE", Interaction = ask }, granted }); };
        WatchTests.Set(hers.ShipCO, "_objShip", hers);
        player.AddCondAmount("TutorialDockingFeesStart", 1.0);
        Check("departure is refused while the bill is unpaid", leave(dock).strName == "SHIPUndockDenyUnpaidFee", leave(dock).strName);
        hers.RemoveCO(primary);
        Check("with no airlock as well she hears of the bill first", hers.aDocksys.Count == 0 && leave(dock).strName == "SHIPUndockDenyUnpaidFee");
        foreach (LedgerLI l in Ledger.GetUnpaidLIs(null, "player", null, true)) l.fTimePaid = 1.0;
        Interaction denied = leave(dock);
        Console.WriteLine("    paid, with no airlock: " + denied.strTitle + ": " + denied.strDesc);
        Check("paid up and with no airlock she is refused as not up to code, with no clearance", denied.strName == "SHIPTsUndockDenyNoAirlock" && denied.strDesc.StartsWith("Departure clearance denied. Your ship is not up to code: no exterior airlock fitted.", StringComparison.Ordinal) && !Comms.ContainsClearance(denied.LootCTsThem));
        Check("her docking port reads as none rather than the one she had, and looks up as none", hers.PrimaryDockingPortID == "" && hers.PrimaryDockingPortIDFriendly == "NONE" && !hers.HasDockingPorts);
        // A clearance got first, and the airlock taken out after.
        object clamps = FormatterServices.GetUninitializedObject(typeof(GUIDockSys));
        self = hers.ShipCO; hers.Comms.Clearance = new Clearance { TargetRegId = Id };
        berth.GetNestedType("StillUpToCode", Any).GetMethod("Prefix", Any).Invoke(null, new[] { clamps });
        Check("a clearance got before the airlock came out does not open the clamps", hers.Comms.Clearance == null);

        for (int r = 0; r < 2; r++) foreach (float c in new[] { -4f, 4f }) Check((r + 1) * 4 + " tiles ahead of where it stood, hull goes on " + (c < 0 ? "to port" : "to starboard"), may("ItmWallTSDO01", hers, mid + c, bow + 4 + 4 * r, 0f) && may("ItmFloorTSDO01", dock, mid + c, bow + 4 + 4 * r, 0f));
        Check("and right where it stood, the mooring's own tile and every one beside it", Enumerable.Range(-1, 3).All(c => Enumerable.Range(-1, 3).All(r => may("ItmWallTSDO01", hers, mid + c, (float)Math.Floor(bow) + 1 + r, 0f) && may("ItmFloorTSDO01", dock, mid + c, (float)Math.Floor(bow) + 1 + r, 0f))));
        for (int y = 0; y < 9; y++) for (int x = -4; x <= 4; x++) if (Math.Abs(x) == 4 || y == 0 && false) { CondOwner w = Bodied(Thing("ItmWallTSDO01")); w.tf.position = new Vector3((float)Math.Floor(mid) + x, (float)Math.Floor(bow) + y, 0f); hers.AddCO(w, true); }

        reload("with no airlock and the hull built forward");
        denied = leave(dock);
        Check("and still refused departure", denied.strName == "SHIPTsUndockDenyNoAirlock");

        // The new front.
        int reach = Enumerable.Range(0, 14).Where(n => may("ItmDockSys02Closed", hers, mid, bow + n, 0f)).DefaultIfEmpty(-1).Max(), second_ = Enumerable.Range(0, 14).Where(n => may("ItmDockSys03Closed", hers, mid, bow + n, 0f)).DefaultIfEmpty(-1).Max();
        Console.WriteLine("    the furthest ahead of the old one the game lets an airlock be fitted: " + reach + " tiles, a secondary " + second_);
        Check("the game lets a primary be fitted eleven tiles ahead of the old one, facing the corridor, with a tile between, and a secondary too", reach == 11 && second_ == 11);
        CondOwner fitted = fit("ItmDockSys02Closed", "hers-3", mid, bow + 11f, 0f, hers);
        Check("a primary fitted at the new front, right up to the corridor, is her docking port, and the port clears her", hers.PrimaryDockingPortID == "hers-3" && leave(dock) == granted);
        // Every tile up to the airlock's line filled, eight to each side of it.
        int laid = 0;
        for (int y = 0; y < 12; y++) for (int x = -8; x <= 8; x++)
        {
            float c = (float)Math.Floor(mid) + x, r = (float)Math.Floor(bow) + y;
            if (!may("ItmFloorTSDO01", hers, c, r, 0f)) continue;
            CondOwner f = Bodied(Thing("ItmFloorTSDO01")); f.tf.position = new Vector3(c, r, 0f); hers.AddCO(f, true); laid++;
        }
        Check("the twelve rows ahead of the old front take floor on every tile, eight to each side, and with all of it laid she is still cleared", laid == 12 * 17 && leave(dock) == granted, laid.ToString());
        reload("with the new front built full and its airlock fitted");
        Check("and is cleared after that load too", leave(dock) == granted);
        CrewSim.UndockShip(hers, dock, false);
        Check("undocked, she and the drydock have no mooring left, in play or in what a save keeps", !hers.IsDocked() && !dock.IsDocked() && !holds(hers) && !holds(dock) && moorings(hers).Count == 0 && moorings(dock).Count == 0 && !hers.objSS.bBOLocked
            && new[] { hers, dock }.All(x => !((List<string>)AccessTools.Field(typeof(Ship), "aDockingPorts").GetValue(x)).Any(n => n.StartsWith("MP|", StringComparison.Ordinal)) && !(x.json.aDockingPorts ?? new string[0]).Any(n => n.StartsWith("MP|", StringComparison.Ordinal))));
        Check("the drydock is kept as any station left behind is", Stored.Contains(Id));
        cassini = Berth(Deck<Ship>("SVIR", 6, 6, -300f, 0f), true, false);
        cassini.json = new JsonShip { strName = "SVIR", strRegID = "SVIR", aItems = new JsonItem[0] };
        AccessTools.Property(typeof(Ship), "objSS").SetValue(cassini, Orbit(true), null);
        WatchTests.Set(cassini, "aDockingPorts", new List<string>());
        CondOwner theirs = fit("ItmDockSys02Closed", "svir-1", -297f, -2.5f, 180f, cassini);
        stars.dictShips["SVIR"] = cassini;
        hers.Comms.Clearance = new Clearance { TargetRegId = "SVIR", DockID = "svir-1" };
        Check("she docks at Cassini by the airlock at her new front", CrewSim.DockShip(hers, "SVIR", null, null, hers.Comms.Clearance) == cassini && hers.GetDockedShipsAndPortIDs().Keys.Single() == "hers-3" && (theirs.tf.position - fitted.tf.position).magnitude == 2f);
        Check("where her last airlock stays put", takeOut("ACTDockSys02ClosedUninstall", fitted) != null);
        CrewSim.UndockShip(hers, cassini, false);

        // Her first lost there: a secondary does as well.
        come("berth-1~open");
        CrewSim.DockShip(hers, Id, null, null, hers.Comms.Clearance);
        hers.RemoveCO(fitted);
        foreach (LedgerLI l in Ledger.GetUnpaidLIs(null, "player", null, true)) l.fTimePaid = 1.0;
        bool stuck = leave(dock).strName == "SHIPTsUndockDenyNoAirlock";
        fit("ItmDockSys03Closed", "hers-4", mid, bow + 11f, 0f, hers);
        Check("one lost there, a secondary bought at the counter does as well", stuck && leave(dock) == granted && hers.PrimaryDockingPortID == "hers-4");

        // Sold from there, far off: the game undocks two records.
        foreach (Ship x in new[] { hers, dock }) { x.json.aItems = moorings(x).Select(m => new JsonItem { strName = "MooringPort", strID = m }).ToArray(); WatchTests.Set(x, "nLoadState", Ship.Loaded.Shallow); }
        hers.Undock(dock);
        Check("undocked while only a record, as a ship sold at a broker is, nothing of the mooring stays in either's", new[] { hers, dock }.All(x => x.json.aItems.Length == 0 && !(x.json.aDockingPorts ?? new string[0]).Any(n => n.StartsWith("MP|", StringComparison.Ordinal)) && x.json.aDocked.Count == 0));
        real = false;
    }
    // ---------------------------------------------------------------- the loose primary airlock

    private static readonly List<string> Wired = new List<string>();
    private static bool recording;

    private static void Unbreakable()
    {
        Console.WriteLine("L. The loose primary airlock, which nothing may destroy");
        const string Loose = "ItmDockSys02Loose", Second = "ItmDockSys03ClosedLoose";
        MethodInfo setUp = AccessTools.Method(typeof(CondOwner), "SetUpBehaviours");
        CondTrigger blown = DataHandler.GetCondTrigger("TIsExplosionTarget"), fits = DataHandler.GetCondTrigger("TIsDockSys02Uninstalled");
        recording = true;
        Func<CondOwner, string> wires = co => { Wired.Clear(); setUp.Invoke(co, null); return string.Join("; ", Wired.ToArray()); };
        Check("the game gives a part with a damage limit and no way to break one that turns it to scrap", wires(Thing("ItmDockSys02Closed")) == "" && Unmarked("ItmDockSys02Closed").Any(x => wires(x).Contains("ACTMechDestroy")));
        CondOwner made = Thing(Loose);
        Check("a new loose primary gets none, so no blow, shot, fire or blast has anything to break: all go by that", wires(made) == "", string.Join("; ", Wired.ToArray()));
        Check("and no blast picks it out as a target", !blown.Triggered(made));
        CondOwner old = Thing(Loose);
        old.ZeroCondAmount("IsIndestructable"); old.AddCondAmount("IsDestructable", 1.0); old.AddCondAmount("StatDamage", 24.0);
        Check("nor does one from a save made with Quartermaster's, worn nearly through", wires(old) == "" && old.HasCond("IsIndestructable") && !blown.Triggered(old), string.Join("; ", Wired.ToArray()));
        old.AddCondAmount("StatDamage", 500.0);
        Check("worn twenty times past its limit it can still be fitted", fits.Triggered(old));
        recording = false;
        CondOwner furnace = Thing("ItmCrate01");
        furnace.objContainer.gridLayout = new Ostranauts.Inventory.GridLayout(3, 3); furnace.objContainer.ctAllowed = DataHandler.GetCondTrigger("TIsFitContainerSolid");
        CondOwner trash = Thing("ItmScrapTrash");
        Check("it does not go into a garbage furnace's three by three squares, where scrap does", furnace.objContainer.AddCO(made) == made && furnace.objContainer.AddCO(trash) == null);
        Dictionary<string, int> shelf = Counts(HullList);
        Check("the hull counter sells both exterior airlocks, two of each", shelf[Loose] == 2 && shelf[Second] == 2);
    }
    /// <summary>A part as it would be without the game's mark that it cannot be destroyed.</summary>
    private static IEnumerable<CondOwner> Unmarked(string kind) { CondOwner co = Thing(kind); co.ZeroCondAmount("IsIndestructable"); yield return co; }

    /// <summary>What every scoop made by 0.17.0 to 0.20.0, the builds that have been played, carries: written down from the parts as those builds make them, before the mend.</summary>
    private static readonly string[][] ScoopsKept =
    {
        new[] { "ItmTsScoopLoose", "IsTsScoop", "IsOff", "IsSalvageValueHigh", "IsShipSpecialItem", "IsSolid", "IsCumbersome", "StatBasePrice", "StatDismantleProgressMax", "StatInstallProgressMax", "StatUninstallProgressMax", "StatMass", "StatDamageMax", "IsMechanical", "IsCategoryControlSystems" },
        new[] { "ItmTsScoopDmgLoose", "IsDamaged", "IsTsScoop", "IsOff", "IsShipSpecialItem", "IsSolid", "IsCumbersome", "StatBasePrice", "StatDismantleProgressMax", "StatInstallProgressMax", "StatUninstallProgressMax", "StatRepairProgressMax", "StatMass", "StatDamageMax", "IsMechanical", "IsCategoryControlSystems" },
        new[] { "ItmTsScoop", "IsHiddenInv", "IsInstalled", "IsTsScoop", "IsSalvageValueHigh", "IsShipSpecialItem", "IsSolid", "StatBasePrice", "StatDismantleProgressMax", "StatInstallProgressMax", "StatUninstallProgressMax", "StatMass", "IsPowered", "StatDamageMax", "IsMechanical", "IsCategoryControlSystems", "IsSignalable" },
        new[] { "ItmTsScoopOff", "IsHiddenInv", "IsInstalled", "IsTsScoop", "IsOff", "IsSalvageValueHigh", "IsShipSpecialItem", "IsSolid", "StatBasePrice", "StatDismantleProgressMax", "StatInstallProgressMax", "StatUninstallProgressMax", "StatMass", "StatDamageMax", "IsMechanical", "IsCategoryControlSystems", "IsSignalable" },
        new[] { "ItmTsScoopDmg", "IsDamaged", "IsHiddenInv", "IsInstalled", "IsTsScoop", "IsOff", "IsShipSpecialItem", "IsSolid", "StatBasePrice", "StatDismantleProgressMax", "StatInstallProgressMax", "StatUninstallProgressMax", "StatRepairProgressMax", "StatMass", "StatDamageMax", "IsMechanical", "IsCategoryControlSystems" },
    };
    /// <summary>The game's own parts and jobs, before the mod makes its own.</summary>
    private static HashSet<string> stockParts, stockJobs;

    private static void InAndOut()
    {
        Console.WriteLine("M. Every part we make can be fitted, taken out and mended, by the game's own look at a real one");
        List<string> parts = DataHandler.dictCOs.Keys.Where(k => !stockParts.Contains(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
        List<JsonInstallable> jobs = DataHandler.dictInstallables.Values.Where(j => !stockJobs.Contains(j.strName)).ToList();
        Func<string, CondTrigger> test = n => DataHandler.GetCondTrigger(n);
        int asked = 0;
        Func<string, List<string>> refused = type =>
        {
            List<string> no = new List<string>();
            foreach (JsonInstallable j in jobs.Where(j => j.strJobType == type))
            {
                CondOwner on = Thing(j.strActionCO);
                if (on == null) { no.Add(j.strName + ": no " + j.strActionCO); continue; }
                foreach (string there in new[] { "StatDamage", "StatICABLWall", "IsDamagedSoftware" }) if (j.strProgressStat != "StatRepairProgress" && type == "repair") on.AddCondAmount(there, 1.0);        // a job that takes off wear, scorching or a fault wants some there
                asked++;
                CondTrigger them = test(j.CTThem);
                if (!them.Triggered(on)) no.Add(j.strName + ": " + j.CTThem + " refuses " + j.strActionCO);
                if (type == "install" && !(j.aInputs ?? new string[0]).Any(i => test(i.Split('=')[0]).Triggered(on))) no.Add(j.strName + ": takes no " + j.strActionCO + " as its part, " + string.Join(" ", j.aInputs ?? new string[0]));
            }
            return no;
        };
        foreach (string[] t in new[] { new[] { "install", "every loose form passes its own install job's tests" }, new[] { "uninstall", "every fitted form its own uninstall job's" }, new[] { "repair", "every damaged or worn form its repair's" }, new[] { "dismantle", "and whatever can be dismantled its dismantling's" } })
        {
            asked = 0;
            List<string> no = refused(t[0]);
            Check(t[1] + " (" + asked + " jobs)", asked > 0 && no.Count == 0, no.Count + ": " + string.Join("; ", no.ToArray()));
        }
        // And no form is without the job it should have.
        Func<string, string, bool> has = (part, type) => DataHandler.dictInstallables.Values.Any(j => j.strActionCO == part && j.strJobType == type && (type != "repair" || j.strProgressStat != "StatDamage"));
        Func<string, string, bool> marked = (part, cond) => (DataHandler.dictCOs[part].aStartingConds ?? new string[0]).Any(c => c.StartsWith(cond + "=", StringComparison.Ordinal));
        List<string> none = new List<string>();
        foreach (string p in parts)
        {
            if (marked(p, "IsReadable")) continue;                       // a book is carried, not built
            bool fitted = marked(p, "IsInstalled");
            if (!has(p, fitted ? "uninstall" : "install")) none.Add(p + (fitted ? " uninstall" : " install"));
            if (marked(p, "IsDamaged") && !has(p, "repair")) none.Add(p + " repair");
        }
        // The ring's manual, once the batch makes it: the stock fusion manual with our pages, and with none of its maker's marks.
        JsonCondOwner book, like = DataHandler.dictCOs["ItmBookFusionManual01"];
        if (DataHandler.dictCOs.TryGetValue("ItmTsRingManual", out book))
        {
            Dictionary<string, string> pages;
            Check("the ring's manual is read in the game's own reader, opens our pages and leaves the stock manual's alone", DataHandler.dictGUIPropMaps.TryGetValue(book.mapGUIPropMaps[1], out pages) && pages["strGUIPrefab"] == "GUIMultiSheet" && pages["strManual"] == "TsRing"
                && book.aInteractions.Contains("GUIMultiSheet") && DataHandler.dictGUIPropMaps[like.mapGUIPropMaps[1]]["strManual"] == "Fusion", null);
            Check("it goes in a pocket, looks like a stock book, and is not a Sulaiman's", marked("ItmTsRingManual", "IsReadable") && marked("ItmTsRingManual", "IsPocketable") && !marked("ItmTsRingManual", "IsSulaiman") && !marked("ItmTsRingManual", "IsFusionManual")
                && book.strItemDef == like.strItemDef && marked("ItmBookFusionManual01", "IsSulaiman"), null);
        }
        // The drydock's own fittings stay where they are; a valve is clipped on from its menu; a core that runs is shut down first, as the game's is.
        string[] rightly = { "ItmTsBridge uninstall", "ItmTsBridgeFloor uninstall", "ItmTsBridgeWall uninstall", "ItmTsDeck uninstall", "ItmTsDeckCorner uninstall", "ItmTsDeckLamp uninstall", "ItmTsDeckMars uninstall", "ItmTsDeliveryBay uninstall",
            "ItmTsPressureValveDmgLoose install", "ItmTsPressureValveOffLoose install", "ItmTsRailChamberBatt uninstall", "ItmTsRailChamberIgnition uninstall" };
        Check("none of our " + parts.Count + " forms is without a job it should have (" + rightly.Length + " are so by design)", none.SequenceEqual(rightly), string.Join(", ", none.Except(rightly).Concat(rightly.Except(none).Select(x => "not " + x)).ToArray()));

        // Quartermaster's finishwork ends a job by the step the game ends it with: it must know the job, and the part must have that step.
        MethodInfo known = Assembly.LoadFrom(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(torch.Location), "Quartermaster.dll")).GetType("Quartermaster.FinishWork", true).GetMethod("Job", Any);
        List<JsonInstallable> inOut = jobs.Where(j => j.strJobType == "install" || j.strJobType == "uninstall").ToList();
        if (DataHandler.dictInstallables2 == null) DataHandler.dictInstallables2 = new Dictionary<string, JsonInstallable>();
        foreach (JsonInstallable j in inOut) Installables.Create(j);        // what the game does with every job once the data is in
        List<string> stuck = inOut.Where(j =>
        {
            string[] full = (DataHandler.dictCOs[j.strActionCO].aUpdateCommands ?? new string[0]).Select(c => c.Split(',')).FirstOrDefault(c => c[0] == "Destructable" && c[1] == j.strProgressStat);
            Loot end; JsonInteraction ia = null;
            return !ReferenceEquals(known.Invoke(null, new object[] { "ACT" + j.strName }), j) || full == null || !DataHandler.dictLoot.TryGetValue(full[2], out end)
                || !end.aCOs.All(c => DataHandler.dictInteractions.TryGetValue(c.Split('=')[0], out ia) && !string.IsNullOrEmpty(ia.objLootModeSwitch));
        }).Select(j => j.strName).ToList();
        Check("Quartermaster's finishwork can finish each of them (" + inOut.Count + ")", inOut.Count > 300 && stuck.Count == 0, string.Join(", ", stuck.ToArray()));

        // A save keeps a thing's conditions; its menu, jobs and their tests are the data's. So a scoop bought or left lying with an earlier build has what that build gave it.
        foreach (string[] kept in ScoopsKept)
        {
            CondOwner old = Thing(kept[0]);
            foreach (string c in old.mapConds.Keys.Except(kept.Skip(1)).ToList()) old.mapConds.Remove(c);
            bool all = kept.Skip(1).All(old.HasCond);
            List<string> not = jobs.Where(j => j.strActionCO == kept[0] && (j.strJobType == "install" || j.strJobType == "uninstall" || j.strProgressStat == "StatRepairProgress")).Where(j => !test(j.CTThem).Triggered(old) || j.strJobType == "install" && !test(j.aInputs[0].Split('=')[0]).Triggered(old)).Select(j => j.strName).ToList();
            Check(kept[0] + " as an earlier build's save has it can be " + (kept[0].EndsWith("Loose") ? "fitted" : "taken out") + (kept[0].Contains("Dmg") ? " and mended" : ""), all && not.Count == 0 && old.mapConds.Count == kept.Length - 1, all + " " + string.Join(", ", not.ToArray()));
        }
        Check("no condition of the scoop's is there twice, in its forms or its tests", ScoopsKept.All(k => DataHandler.dictCOs[k[0]].aStartingConds.Select(c => c.Split('=')[0]).Distinct().Count() == DataHandler.dictCOs[k[0]].aStartingConds.Length)
            && DataHandler.dictCTs.Where(t => t.Key.Contains("TsScoop")).All(t => (t.Value.aReqs ?? new string[0]).Distinct().Count() == (t.Value.aReqs ?? new string[0]).Length));
    }

    private static string roots0;
    private static CondOwner self;
    private static int shorted;
    private static class Window
    {
        internal static bool Set(Toggle __instance, bool __0) { WatchTests.Set(__instance, "m_IsOn", __0); return false; }
        internal static bool Able(Selectable __instance, bool __0) { WatchTests.Set(__instance, "m_Interactable", __0); return false; }
        internal static bool Drawn() { return false; }
        internal static bool Self(ref CondOwner __result) { __result = self; return false; }
        /// <summary>The buyer's own hands and pockets are full: only the zone takes goods. The kiosk is itself.</summary>
        internal static bool Hands(CondOwner __instance, CondOwner __0, ref CondOwner __result)
        {
            if (__instance != crew) return true;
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

    private static int Main(string[] args)
    {
        torch = Assembly.LoadFrom(args[0]);
        Console.WriteLine("Huygens Drydock and its two counters");
        WatchTests.Engine();
        WatchTests.Home("ts-yards-run");
        WatchTests.mono_add_internal_call("UnityEngine.Random::get_value", Marshal.GetFunctionPointerForDelegate(Value));
        WatchTests.mono_add_internal_call("UnityEngine.Random::Range", Marshal.GetFunctionPointerForDelegate(Range));
        WatchTests.mono_add_internal_call("UnityEngine.Random::RandomRangeFloat", Marshal.GetFunctionPointerForDelegate(Range));
        WatchTests.mono_add_internal_call("UnityEngine.Component::GetComponentFastPath_Injected", Marshal.GetFunctionPointerForDelegate(NoComponent));
        WatchTests.mono_add_internal_call("UnityEngine.Time::get_realtimeSinceStartup", Marshal.GetFunctionPointerForDelegate(Value));
        WatchTests.mono_add_internal_call("UnityEngine.Transform::GetParent_Injected", Marshal.GetFunctionPointerForDelegate(NoParent));
        WatchTests.mono_add_internal_call("UnityEngine.Transform::get_localScale_Injected", Marshal.GetFunctionPointerForDelegate(LifeSize));
        WatchTests.mono_add_internal_call("UnityEngine.Transform::set_localPosition_Injected", Marshal.GetFunctionPointerForDelegate(NoMove));
        Debug.unityLogger.logHandler = new GameLog();
        string[] roots = args[1].Split(':');
        roots0 = roots[0];
        EquipmentTests.Load(roots);
        EquipmentTests.AdAspera(args[0]);
        DataHandler.dictCOOverlays = new Dictionary<string, JsonCOOverlay>();
        EquipmentTests.Read(roots, "cooverlays", DataHandler.dictCOOverlays);
        DataHandler.dictShips = new Dictionary<string, JsonShip>();
        DataHandler.dictDataCOs = new Dictionary<string, Ostranauts.Trading.DataCO>();
        EquipmentTests.Read(roots, "ships", DataHandler.dictShips);
        DataHandler.dictTickers = new Dictionary<string, JsonTicker>();
        EquipmentTests.Read(roots, "tickers", DataHandler.dictTickers);
        DataHandler.mapCOs = new Dictionary<string, CondOwner>();
        ManualLogSource log = new ManualLogSource("Torchship");
        log.LogEvent += (o, e) =>
        {
            if ((e.Level & (LogLevel.Error | LogLevel.Fatal | LogLevel.Warning)) != 0) Check("nothing goes wrong inside the mod", false, Convert.ToString(e.Data));
        };
        stockParts = new HashSet<string>(DataHandler.dictCOs.Keys); stockJobs = new HashSet<string>(DataHandler.dictInstallables.Keys);
        string why = (string)torch.GetType("Torchship.Equipment", true).GetMethod("Make", Any).Invoke(null, new object[] { true });
        Check("the mod makes its parts", why == null, why);
        torch.GetType("Torchship.Plugin", true).GetField("Log", Any).SetValue(null, log);
        limits = new BepInEx.Configuration.ConfigFile(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ts-yards.cfg"), false) { SaveOnConfigSet = false }.Bind("Drydocks", "BerthSizeLimits", true, "");
        torch.GetType("Torchship.Plugin", true).GetField("BerthLimits", Any).SetValue(null, limits);
        // The words of the game's own grammar, for texts with names and registrations in them.
        DataHandler.dictVerbs = new Dictionary<string, string[]>(); DataHandler.dictJsonTokens = new Dictionary<string, JsonCustomTokens>(); DataHandler.listCustomTokens = new List<string>();
        EquipmentTests.Read(roots, "tokens", DataHandler.dictJsonTokens);
        typeof(DataHandler).GetMethod("UnpackTokens", Any).Invoke(null, null);
        foreach (string n in new[] { "SHIPUnDock", "SHIPUndockAllow", "SHIPUndockDenyUnpaidFee", "SHIPMultiDockSelectAllow", "SHIPMultiDockSelect", "SHIPDock", "SHIPDockWithShipDenyDoesNotFit" }) typeof(DataHandler).GetMethod("PrepareInflectedString", Any, null, new[] { typeof(object), typeof(string) }, null).Invoke(null, new object[] { DataHandler.dictInteractions[n], DataHandler.dictInteractions[n].strDesc });
        // In the order Equipment.Define has them, and twice, as a reload of the data would.
        torch.GetType("Torchship.Airlocks", true).GetMethod("Ready", Any).Invoke(null, null);
        torch.GetType("Torchship.Availability", true).GetMethod("Define", Any).Invoke(null, null);
        Drawn();
        Define();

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
        stub(typeof(DataHandler).GetMethods().First(m => m.Name == "GetCondOwner" && m.GetParameters().Length == 8), "MakeNamed");
        stub(AccessTools.Method(typeof(DataHandler), "GetString", new[] { typeof(string), typeof(bool) }) ?? typeof(DataHandler).GetMethods().First(m => m.Name == "GetString"), "Text");
        stub(AccessTools.Method(typeof(Item), "RotateCW"), "Turn");
        stub(AccessTools.Method(typeof(Item), "GetZPos"), "Zero");
        stub(AccessTools.Method(typeof(Item), "ResetTransforms"), "Skip");
        stub(AccessTools.Method(typeof(Ship), "AddCO", new[] { typeof(CondOwner), typeof(bool) }), "Joins");
        stub(AccessTools.Method(typeof(BarterZoneShip), "AddCO", new[] { typeof(CondOwner), typeof(bool) }), "Joins");
        stub(AccessTools.Method(typeof(Ship), "RemoveCO"), "Leaves");
        stub(AccessTools.Method(typeof(BarterZoneShip), "RemoveCO"), "Leaves");
        stub(AccessTools.Method(typeof(Ship), "GetCOsAtWorldCoords1"), "Here");
        stub(AccessTools.Method(typeof(Ship), "GetAllDockedShips"), "ShipsAt");
        stub(AccessTools.Method(typeof(Ship), "LogAdd"), "Skip");
        stub(AccessTools.Method(typeof(DataHandler), "GetBackground"), "Ground");
        WatchTests.mono_add_internal_call("UnityEngine.Component::get_transform_Injected", Marshal.GetFunctionPointerForDelegate(Body));
        stub(AccessTools.Method(typeof(CondOwner), "AddCommand"), "Wires");
        stub(AccessTools.Method(typeof(Ship), "MoveShip"), "Shoves");
        stub(AccessTools.Method(typeof(Ship), "RotateCW"), "Spins");
        stub(AccessTools.Method(typeof(StarSystem), "SpawnShip", new[] { typeof(string), typeof(Ship.Loaded) }), "Spawns");
        stub(AccessTools.Method(typeof(CrewSim), "SaveToShallow"), "Saves");
        stub(AccessTools.Method(typeof(AudioManager), "SuggestMusic"), "Skip"); stub(AccessTools.Method(typeof(AudioManager), "PlayAudioEmitter"), "Skip"); AudioManager.am = WatchTests.Alive<AudioManager>();
        typeof(MonoSingleton<AsyncShipLoader>).GetFields(Any).First(f => f.FieldType == typeof(AsyncShipLoader)).SetValue(null, WatchTests.Alive<AsyncShipLoader>());
        foreach (MethodInfo m in typeof(AsyncShipLoader).GetMethods(Any).Where(m => m.Name == "Unload")) stub(m, "Skip");
        stub(AccessTools.Method(typeof(TileUtils), "TrimAllSides"), "Skip"); stub(AccessTools.Method(typeof(TileUtils), "TrimTiles"), "Untrimmed");
        foreach (string n in new[] { "SyncFuelDelayed", "DockingSetVisibility", "DockingCheckTutorials", "ForceUpdateAnimators", "DockingUpdateNavStations", "TryFirstDerelictEncounter" }) stub(AccessTools.Method(typeof(CrewSim), n), "Skip");
        stub(AccessTools.Method(typeof(CrimeManager), "ClearCrimeFlags"), "Skip");
        foreach (MethodInfo m in typeof(CrewSim).GetMethods(Any).Where(m => m.Name == "ShowBlocksAndLights")) stub(m, "Skip");
        stub(AccessTools.Method(typeof(Trader), "RemoveOwnedShips"), "Skip");
        stub(AccessTools.PropertyGetter(typeof(StarSystem), "sUTCEpoch"), "Skip");
        CrewSim.inventoryGUI = GUIInventory.instance = WatchTests.Alive<GUIInventory>();
        stub(AccessTools.Method(typeof(GUIInventory), "RemoveAndDestroy"), "Skip");
        stub(AccessTools.Method(typeof(GUITrade), "RecordTransaction"), "Sold");
        put(typeof(Window), AccessTools.PropertyGetter(typeof(GUIData), "COSelf"), "Self");
        put(typeof(Window), AccessTools.PropertySetter(typeof(Toggle), "isOn"), "Set");
        put(typeof(Window), AccessTools.PropertySetter(typeof(Selectable), "interactable"), "Able");
        put(typeof(Window), AccessTools.Method(typeof(Dropdown), "RefreshShownValue"), "Drawn");
        put(typeof(Window), AccessTools.Method(typeof(CondOwner), "AddCO"), "Hands");

        Defined(roots);
        Sets();
        // The mod's own hooks on the game, as Plugin.Awake puts them on.
        Harmony mod = new Harmony("mod");
        foreach (Type t in new[] { "Torchship.Drydock", "Torchship.DrydockDeck", "Torchship.OpenBerth", "Torchship.Transponders" }.SelectMany(n => torch.GetType(n, true).GetNestedTypes(Any)).Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0).Concat(new[] { torch.GetType("Torchship.AirlockUnbroken", true) })) mod.CreateClassProcessor(t).Patch();
        if (StarSystem.OnNewShipCommsMessage == null) StarSystem.OnNewShipCommsMessage = new Ostranauts.Events.OnNewShipCommsMessageEvent();
        FieldInfo social = AccessTools.Field(typeof(DataHandler), "dictSocialStats"); if (social.GetValue(null) == null) social.SetValue(null, Activator.CreateInstance(social.FieldType));
        DataHandler.dictTransit = new Dictionary<string, JsonTransit>(); EquipmentTests.Read(roots, "transit", DataHandler.dictTransit);
        DataHandler.dictShipSpecs = new Dictionary<string, JsonShipSpec>(); EquipmentTests.Read(roots, "shipspecs", DataHandler.dictShipSpecs);
        DataHandler.dictPersonSpecs = new Dictionary<string, JsonPersonSpec>(); EquipmentTests.Read(roots, "personspecs", DataHandler.dictPersonSpecs);
        List<string> shut = DataHandler.dictCOs.Keys.Where(k => k.StartsWith("ItmTs", StringComparison.Ordinal) && k.EndsWith("Loose", StringComparison.Ordinal) && !DataHandler.GetCondTrigger("TIsFitContainerUnlimited").Triggered(Thing(k))).ToList();
        Check("every loose part of the mod's can lie on a shop's shelf", shut.Count == 0, List(shut));
        Opens();
        Renews();
        dock = Dock(); cassini = Place("SVIR", true, true); yard = Place("SVIR_Shipyard", true, false); home = Place("SVIR|RES_1", true, false); mine = Place("MINE", false, true);
        stars = Sky(cassini, yard, dock, home, mine);
        crew = player; crew.AddCondAmount("IsPlayerCrew", 1.0);
        if (args.Length < 3)        // any third argument: the yard on the ground alone, which is much quicker
        {
            Restocks();
            Delivers();
            TradesIn(roots);
            Piles();
            Stop(roots);
            Kept();
            Outside();
            Moored();
            Unbreakable();
            InAndOut();
        }
        Classes();
        Ground();
        Check("the game itself logged nothing wrong", GameLog.Bad.Count == 0, List(GameLog.Bad));
        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
