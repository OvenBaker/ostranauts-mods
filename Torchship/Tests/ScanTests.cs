using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

// How often a ship is searched for its radiators, coolant parts and sleeves, and what one search costs: the game's own
// search (Ship.GetICOs1) and the mods' own bookkeeping, over a ship made here from the parts of the game's biggest station
// template. No Unity: the parts have conditions and nothing else. Part of EquipmentTests.
internal static partial class EquipmentTests
{
    private static T Bare<T>() { return (T)FormatterServices.GetUninitializedObject(typeof(T)); }

    private static CondOwner Thing(string kind, params string[] more)
    {
        CondOwner co = Bare<CondOwner>();
        typeof(UnityEngine.Object).GetField("m_CachedPtr", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(co, new IntPtr(1));      // or Unity calls it destroyed
        co.mapConds = new Dictionary<string, Condition>();
        foreach (string c in Conds(DataHandler.dictCOs[kind]).Select(Head).Concat(more))
        {
            Condition cond = Bare<Condition>();
            cond.strName = c; cond.fCount = 1.0;
            co.mapConds[c] = cond;
        }
        return co;
    }

    private static Ship Station(IEnumerable<string> kinds)
    {
        const BindingFlags inside = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Ship ship = Bare<Ship>();
        FieldInfo map = typeof(Ship).GetField("mapICOs", inside);
        object all = Activator.CreateInstance(map.FieldType);
        PropertyInfo item = map.FieldType.GetProperties().First(p => p.GetIndexParameters().Length == 1 && p.GetIndexParameters()[0].ParameterType == typeof(string));
        int n = 0;
        foreach (string kind in kinds) item.SetValue(all, Thing(kind), new object[] { "p" + n++ });
        map.SetValue(ship, all);
        ship.aRooms = new List<Room>();
        FieldInfo docked = typeof(Ship).GetField("aDocked", inside);
        docked.SetValue(ship, Activator.CreateInstance(docked.FieldType));
        FieldInfo state = typeof(Ship).GetField("nLoadState", inside);
        state.SetValue(ship, Ship.Loaded.Full);
        return ship;
    }

    private static void ScanChecks(Assembly dll, string[] roots)
    {
        Console.WriteLine("Searching a whole ship for its radiators, coolant parts and sleeves");
        const BindingFlags any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        Type radiators = adAspera.GetType("AdAspera.Radiators", true);
        MethodInfo cells = radiators.GetMethod("Cells", any), fitted = adAspera.GetType("AdAspera.LayoutChangedPatch", true).GetMethod("Postfix", any),
            rebuilt = adAspera.GetType("AdAspera.RoomThermal", true).GetMethod("InvalidateGroup", any), sleeves = dll.GetType("Torchship.Sleeves", true).GetMethod("On", any);
        Func<Ship, int> layout = s => (int)radiators.GetMethod("Layout", any).Invoke(null, new object[] { s }), parts = s => (int)radiators.GetMethod("Parts", any).Invoke(null, new object[] { s });
        HashSet<string> watched = (HashSet<string>)radiators.GetField("Watched", any).GetValue(null);
        foreach (string mark in new[] { "IsTsCoolant", "IsTsSleeve" }) watched.Add(mark);       // as Coolant.Install does; it needs the game's classes to run whole
        Ship ship = Station(new[] { "ItmWall1x1", "ItmTsSleeve1x1OnG", "ItmTsSleeve2x2Dmg", "ItmTsSleeve1x2OffLoose" });
        // What a change does to the two numbers: "." nothing, "L" the layout alone (the links and views, no search), "P" both.
        Func<CondOwner, string> change = co =>
        {
            int l = layout(ship), p = parts(ship);
            fitted.Invoke(null, new object[] { ship, co });
            return parts(ship) != p ? "P" : layout(ship) != l ? "L" : ".";
        };
        Check("a door that opens, shuts or loses power changes nothing", new[] { "ItmDoor01Open", "ItmDoor01Closed", "ItmDoor01ClosedOn", "ItmDockSys02Open" }.All(d => change(Thing(d, "IsModeSwitching")) == "."));
        Check("  one that is put in does; so do a wall and a hatch, whose open form is no wall; none of them has the ship searched",
            change(Thing("ItmDoor01Closed")) == "L" && change(Thing("ItmWall1x1")) == "L" && change(Thing("ItmHatch01Open", "IsModeSwitching")) == "L" && change(Thing("ItmAirPump02OnG")) == "L");
        Check("a cooler, a radiator and a sleeve have it searched, fitted or switched; loose things do nothing",
            new[] { "ItmCooler01Off", "ItmTsSleeve1x1Off", "ItmTsSleeve1x1OnG" }.Concat(DataHandler.dictCOs.Keys.Where(k => k.StartsWith("ItmTsRadiator") && Has(DataHandler.dictCOs[k], "IsInstalled")).Take(1)).All(k => change(Thing(k)) == "P")
            && change(Thing("ItmTsSleeve1x1OffLoose")) == "." && change(Thing("ItmWall1x1Loose")) == ".");

        Func<object> found = () => sleeves.Invoke(null, new object[] { ship }), tiles = () => cells.Invoke(null, new object[] { ship });
        object list = found(), under = tiles();
        Check("the sleeves on a ship: the sound, fitted ones", ((List<CondOwner>)list).Count == 1 && ((List<CondOwner>)list)[0].HasCond("IsPowered"));
        change(Thing("ItmWall1x1")); change(Thing("ItmDoor01Open", "IsModeSwitching"));
        Check("after a wall and a door the same lists are used", ReferenceEquals(found(), list) && ReferenceEquals(tiles(), under));
        Ship other = Station(new[] { "ItmWall1x1" });
        var docked = (Dictionary<string, Ship>)typeof(Ship).GetField("aDocked", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(other);
        docked["ship"] = ship;
        rebuilt.Invoke(null, new object[] { other });
        Check("  and after the rooms of a ship docked to it are rebuilt", ReferenceEquals(found(), list) && ReferenceEquals(tiles(), under));
        rebuilt.Invoke(null, new object[] { ship });
        Check("  but not after its own are", !ReferenceEquals(found(), list) && !ReferenceEquals(tiles(), under));
        list = found(); under = tiles();
        change(Thing("ItmTsSleeve1x1Off"));
        Check("  or a sleeve is fitted", !ReferenceEquals(found(), list) && !ReferenceEquals(tiles(), under));

        string file = roots.Select(r => Path.Combine(r, "ships/LA_MAINTENANCE_1.json")).FirstOrDefault(File.Exists);
        if (file == null) { Console.WriteLine("  (no station template in this data: cost not measured)"); return; }
        Dictionary<string, string> looks = new Dictionary<string, string>();         // most deck and wall pieces are another look of a plain one
        foreach (string f in roots.Select(r => Path.Combine(r, "cooverlays")).Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*.json")))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "\"strName\"\\s*:\\s*\"([^\"]+)\"[^{}]*?\"strCOBase\"\\s*:\\s*\"([^\"]+)\"")) looks[m.Groups[1].Value] = m.Groups[2].Value;
        List<string> kinds = new List<string>();
        foreach (Match m in Regex.Matches(File.ReadAllText(file), "\"strName\"\\s*:\\s*\"([^\"]+)\""))
        {
            string n = m.Groups[1].Value, plain;
            if (looks.TryGetValue(n, out plain)) n = plain;
            // Not its coolers: what is read off each one found needs the engine. The search passes every part either way.
            if (DataHandler.dictCOs.ContainsKey(n) && !Has(DataHandler.dictCOs[n], "IsCooler")) kinds.Add(n);
        }
        ship = Station(kinds);
        Func<Action, double> cost = a => { a(); Stopwatch w = Stopwatch.StartNew(); for (int i = 0; i < 20; i++) a(); return w.Elapsed.TotalMilliseconds / 20; };
        CondOwner door = Thing("ItmDoor01Open", "IsModeSwitching"), sleeve = Thing("ItmTsSleeve1x1OnG");
        found(); tiles();
        double search = cost(() => { change(sleeve); found(); }), kept = cost(() => { change(door); found(); tiles(); });
        Console.WriteLine("  LA_MAINTENANCE_1, " + kinds.Count + " parts: one search " + search.ToString("0.00") + " ms; a door opening and both lists asked for again " + kept.ToString("0.0000") + " ms");
        Check("on the biggest station a door costs a small part of one search", kinds.Count > 20000 && kept < search / 5, kinds.Count + " parts, " + kept + " against " + search);
    }
}
