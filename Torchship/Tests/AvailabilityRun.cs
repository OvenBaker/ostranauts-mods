// Our equipment on ordinary ships, in shops and in wrecks: Torchship's own code as built, hooked by the real Harmony into the
// game's own StarSystem.SpawnShip, with the game's own ship files, loot lists and save shape. Stood in for: the ship object
// itself, which is not built (Ship's constructor, InitShip, AddShip and the register of owners do nothing); the engine's dice,
// which are seeded here; and for the loose cooler the ship's list of things aboard. Run by tools/torchship-tests.sh.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using BepInEx.Logging;
using HarmonyLib;
using Ostranauts.Inventory;
using UnityEngine;

internal static partial class AvailabilityRun
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Ours = "ItmTsStationNav2", Stock = "ItmStationNav";
    private static int passed, failed;
    private static Assembly torch;

    private static void Check(string what, bool ok, string why = null)
    {
        if (ok) passed++; else failed++;
        Console.WriteLine((ok ? "  pass  " : "  FAIL  ") + what + (ok || why == null ? "" : ": " + why));
    }

    private delegate float FloatFn();
    private delegate float RangeFn(float a, float b);
    private static readonly System.Random dice = new System.Random(20261223);
    private static readonly FloatFn Value = () => (float)dice.NextDouble();
    private static readonly RangeFn Range = (a, b) => a + (b - a) * (float)dice.NextDouble();

    private static JsonShip made;
    private static readonly List<CondOwner> Aboard = new List<CondOwner>();
    private static class Stubs
    {
        internal static bool Skip() { return false; }
        internal static bool Init(Ship __instance) { made = __instance.json; return false; }
        internal static bool Owner(Container __instance, CondOwner ___co, ref CondOwner __result) { __result = ___co; return false; }
        internal static bool Into(Container __instance, CondOwner co) { co.objCOParent = __instance.CO; return false; }
        internal static bool OutOf(CondOwner co) { co.objCOParent = null; return false; }
        internal static bool No(ref bool __result) { __result = false; return false; }
        internal static bool Make(string __0, ref CondOwner __result) { __result = Thing(__0, "new " + __0); return false; }
        internal static bool Size(CondOwner __0, ref PairXY __result) { __result = new PairXY(__0.strCODef.Contains("Radiator") ? 3 : 2, 1); return false; }
        internal static bool Full(CondOwner __0, ref CondOwner __result) { __result = __0; return false; }
        internal static bool Gone(CondOwner __instance) { __instance.bDestroyed = true; return false; }
        internal static bool Home(CondOwner __instance) { if (__instance.objCOParent != null) __instance.objCOParent.objContainer.RemoveCOSimple(__instance); else Aboard.Remove(__instance); return false; }
        internal static bool Joins(CondOwner __0) { if (__0.objCOParent == null) Aboard.Add(__0); return false; }
        internal static bool Drops(CondOwner __0, ref CondOwner __result) { if (room) Aboard.Add(__0); __result = room ? null : __0; return false; }
        internal static bool Spot(ref object __result) { __result = null; return false; }
    }
    private static bool room = true;

    private static CondOwner Thing(string kind, string id)
    {
        CondOwner co = EquipmentTests.Live(kind, id);
        WatchTests.Set(co, "tf", WatchTests.Alive<Transform>());
        WatchTests.Set(co, "bTriedGettingItemRef", true);
        return co;
    }

    private static T Of<T>(object o, string field) { return (T)o.GetType().GetField(field, Any).GetValue(o); }

    // ---------------------------------------------------------------- one ship

    private static StarSystem stars;
    private static MethodInfo spawn;
    private static JsonShip Spawn(string file, string id, string owner = "scav", bool station = false)
    {
        made = null;
        stars.SpawnShip(file, id, Ship.Loaded.Shallow, Ship.Damage.Used, owner, 100, station);
        return made;
    }
    private static string Text(JsonShip s) { return LitJson.JsonMapper.ToJson(s); }
    private static string Text(JsonItem i) { return LitJson.JsonMapper.ToJson(i); }
    private static bool IsOurs(JsonItem i) { return i.strName.StartsWith(Ours, StringComparison.Ordinal); }
    private static Dictionary<string, string> Map(JsonItem i, string name) { JsonGUIPropMap m = (i.aGPMSettings ?? new JsonGUIPropMap[0]).FirstOrDefault(x => x.strName == name); return m == null ? null : DataHandler.ConvertStringArrayToDict(m.dictGUIPropMap); }
    private static bool Installed(JsonItem i, params string[] conds) { JsonCondOwner co; return DataHandler.dictCOs.TryGetValue(i.strName.Trim(), out co) && co.aStartingConds != null && co.aStartingConds.Any(l => l.StartsWith("IsInstalled=")) && conds.Any(c => co.aStartingConds.Any(l => l.StartsWith(c + "="))); }

    /// <summary>The chips a console would hold if every spawner gave its list whole, by the game's own reading of the lists.</summary>
    private static List<string> ChipsAt(JsonShip s, JsonItem nav)
    {
        List<string> chips = new List<string>();
        foreach (JsonItem i in s.aItems.Where(x => x.strName.StartsWith("SysLootSpawner") && Math.Abs(x.fX - nav.fX) <= 1.5f && Math.Abs(x.fY - nav.fY) <= 1.5f))
        {
            string list;
            if (Map(i, "Panel A") != null && Map(i, "Panel A").TryGetValue("strLoot", out list) && list.StartsWith("ItmNav")) chips.AddRange(DataHandler.GetLoot(list).GetAllLootNames());
        }
        return chips.Where(c => c.StartsWith("ItmNavMod")).ToList();
    }

    /// <summary>What is wrong with the panels of this console, laid out as when it is first opened; or null.</summary>
    private static string Panels(JsonShip s, JsonItem nav, List<string> chips, out int loose)
    {
        Type model = torch.GetType("Torchship.ConsoleModel", true), chip = model.GetNestedType("Chip", Any), rules = torch.GetType("Torchship.AvailabilityModel", true);
        System.Collections.IList all = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(chip));
        foreach (string c in chips) { object o = Activator.CreateInstance(chip, true); chip.GetField("Kind", Any).SetValue(o, c.Substring(3)); all.Add(o); }
        Dictionary<string, string>[] layout = { null, Map(nav, "NavModConfig"), Map(nav, "TsNavModConfig2") };
        Func<int, string, bool> placed = (p, kind) => layout[p].ContainsKey(kind);
        rules.GetMethod("LayOut", Any).Invoke(null, new object[] { all, 2, placed });
        model.GetMethod("Settle", Any).Invoke(null, new object[] { all, 2, placed });
        var at = all.Cast<object>().Select(o => new { Kind = (string)chip.GetField("Kind", Any).GetValue(o), Panel = (int)chip.GetField("Panel", Any).GetValue(o) }).ToList();
        loose = at.Count(a => a.Panel == 0);
        for (int p = 1; p <= 2; p++)
        {
            var here = at.Where(a => a.Panel == p).Select(a => new { a.Kind, R = layout[p][a.Kind].Split('|').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray() }).ToList();
            foreach (var a in here)
                foreach (var b in here)
                    if (!ReferenceEquals(a, b) && Math.Min(a.R[2], b.R[2]) - Math.Max(a.R[0], b.R[0]) > 0.001 && Math.Min(a.R[3], b.R[3]) - Math.Max(a.R[1], b.R[1]) > 0.001) return "panel " + p + ": " + a.Kind + " lies on " + b.Kind;
        }
        return null;
    }

    private static double Roll(string id) { return (double)torch.GetType("Torchship.AvailabilityModel", true).GetMethod("Roll", Any).Invoke(null, new object[] { id, "TsStationNav2" }); }
    private static double Even(double p) { return Enumerable.Range(0, 100000).Count(n => Roll("O-" + n) < p) / 100000.0; }
    /// <summary>Registrations whose roll is under this, so that a ship with any share at all gets its console.</summary>
    private static IEnumerable<string> Lucky(string stem) { for (int n = 0; ; n++) if (Roll(stem + n) < 0.04) yield return stem + n; }

    private static void Ships(int rolls)
    {
        Console.WriteLine("A. Every ship file, twice with a winning number and " + rolls + " times with any, through the game's own making of a new ship");
        string[] kinds = { "reactor", "armed", "cabin", "small" };
        double[] share = { 0.15, 0.15, 0.05, 0.0 };
        var hulls = new Dictionary<string, int>(); var can = new int[4]; var tries = new int[4]; var got = new int[4];
        var wrong = new List<string>(); var overlaps = new List<string>(); var again = new List<string>(); var fulls = new List<string>();
        long extra = 0; int changed = 0;
        foreach (JsonShip file in DataHandler.dictShips.Values.OrderBy(s => s.strName, StringComparer.Ordinal).ToList())
        {
            if (file.aItems == null) continue;
            string whole = Text(file);
            JsonShip asIs = file.Clone();      // as the game copies it: a few fields it does not use are left behind
            int hull = file.aItems.Any(i => Installed(i, "IsReactorIC")) ? 0 : file.aItems.Any(i => Installed(i, "IsShipWeapon")) ? 1 : file.aItems.Any(i => Installed(i, "IsBed01", "IsBed02", "IsToilet01")) ? 2 : 3;
            bool able = false;
            int hits = 0;
            string[] ids = Lucky("O-" + file.strName).Take(2).Concat(Enumerable.Range(0, rolls).Select(n => "A-" + file.strName + n)).ToArray();
            for (int n = 0; n < ids.Length; n++)
            {
                if (n == 2 && !able) break;
                JsonShip s = Spawn(file.strName, ids[n]);
                JsonItem nav = s == null ? null : s.aItems.FirstOrDefault(IsOurs);
                if (s == null) { wrong.Add(file.strName + ": not made"); break; }
                if (nav == null) { if (s.aItems.Length != file.aItems.Length) wrong.Add(file.strName + ": things added without a console"); continue; }
                changed++; able = true;
                extra += s.aItems.Length - file.aItems.Length;
                if (n >= 2) { hits++; continue; }
                // Everything the file has is there, with its id and as it was, but the one console, whose name and panels are ours.
                if (s.aItems.Count(IsOurs) != 1) wrong.Add(file.strName + ": more than one console of ours");
                for (int i = 0; i < file.aItems.Length; i++)
                {
                    JsonItem was = asIs.aItems[i], now = s.aItems[i];
                    if (ReferenceEquals(now, nav))
                    {
                        JsonItem back = now.Clone();
                        back.strName = Stock + now.strName.Substring(Ours.Length);
                        back.aGPMSettings = now.aGPMSettings.Where(m => !new[] { "NavModConfig", "TsNavModConfig2", "TsConsole" }.Contains(m.strName)).ToArray();
                        JsonItem bare = was.Clone();
                        bare.aGPMSettings = (was.aGPMSettings ?? new JsonGUIPropMap[0]).Where(m => m.strName != "NavModConfig").ToArray();
                        if (Text(back) != Text(bare)) wrong.Add(file.strName + ": the console lost something: " + Text(back) + " / " + Text(bare));
                    }
                    else if (Text(was) != Text(now)) { wrong.Add(file.strName + ": " + was.strName + " changed"); break; }
                }
                foreach (JsonItem i in s.aItems.Skip(file.aItems.Length))
                    if (!i.strName.StartsWith("SysLootSpawner") || !Map(i, "Panel A")["strLoot"].StartsWith("ItmNavMod") || DataHandler.GetLoot(Map(i, "Panel A")["strLoot"]).GetAllLootNames().Count != 1) wrong.Add(file.strName + ": an extra that is not one module");
                if (s.aItems.Select(i => i.strID).Distinct().Count() != file.aItems.Select(i => i.strID).Distinct().Count() + s.aItems.Length - file.aItems.Length) wrong.Add(file.strName + ": ids not all different");
                int loose;
                List<string> chips = ChipsAt(s, nav);
                string bad = Panels(s, nav, chips, out loose);
                if (bad != null) overlaps.Add(file.strName + ", " + bad);
                if (loose > 0) overlaps.Add(file.strName + ", " + loose + " with no place");
                if (chips.Count > 32) fulls.Add(file.strName);
                // Saved and read back by the game's own JSON, then through the door ships from a save use: the same to the letter.
                JsonShip saved = LitJson.JsonMapper.ToObject<JsonShip>(Text(s));
                string before = Text(saved);
                made = null;
                spawn.Invoke(stars, new object[] { false, saved, Ship.Loaded.Shallow, "scav", null });
                if (!ReferenceEquals(made, saved) || Text(made) != before) again.Add(file.strName);
            }
            if (Text(file) != whole) wrong.Add(file.strName + ": the ship file itself was changed");
            if (able) { can[hull]++; tries[hull] += rolls; got[hull] += hits; Console.WriteLine("    " + kinds[hull].PadRight(8) + file.strName + ": " + hits + " of " + rolls); }
            else if (file.aItems.Any(i => i.strName.StartsWith(Stock) && Installed(i, "IsNavStation"))) Console.WriteLine("    none    " + file.strName + " (" + kinds[hull] + ")");
        }
        for (int h = 0; h < 4; h++) Console.WriteLine("    " + kinds[h] + ": " + can[h] + " ship files, " + got[h] + " of " + tries[h] + " = " + (tries[h] == 0 ? 0 : 100.0 * got[h] / tries[h]).ToString("0.0") + "%");
        Console.WriteLine("    " + (changed == 0 ? 0 : (double)extra / changed).ToString("0.0") + " extra modules on average");
        Check("ships were changed, and nothing else aboard was: every thing has its place, id, settings and wiring, and the ship files are as they were", changed > 100 && wrong.Count == 0, string.Join("; ", wrong.Take(6).ToArray()));
        Check("each kind of ship gets it as often as the table says, within 3 points", Enumerable.Range(0, 4).All(h => tries[h] == 0 ? share[h] == 0.0 : Math.Abs((double)got[h] / tries[h] - share[h]) < 0.03));
        Check("and the numbers ships are rolled by are even, within half a point over 100,000", new[] { 0.05, 0.10, 0.15, 0.5 }.All(p => Math.Abs(Even(p) - p) < 0.005), Even(0.05) + ", " + Even(0.1) + ", " + Even(0.15) + ", " + Even(0.5));
        Check("on every one, with every module there is, each module has a place and none lies on another", overlaps.Count == 0, string.Join("; ", overlaps.Distinct().Take(8).ToArray()));
        Check("and all of them fit the console's rack", fulls.Count == 0, string.Join(", ", fulls.Distinct().ToArray()));
        Check("a ship read from a save is not touched: a second load changes nothing", again.Count == 0, string.Join(", ", again.Distinct().ToArray()));
    }

    private static void Exceptions()
    {
        Console.WriteLine("B. Whose ships are left alone");
        string file = DataHandler.dictShips.Values.First(s => s.strName == "Pugongying").strName;
        string[] ids = Lucky("O-X").Take(4).ToArray();
        Func<string, string, bool, int> count = (id, owner, station) => ids.Count(n => Spawn(file, id ?? n, owner, station).aItems.Any(IsOurs));
        Check("an ordinary one with a winning number is not", count(null, "scav", false) == 4);
        int none = Enumerable.Range(0, 150).Count(n => Spawn(file, null).aItems.Any(IsOurs));
        Check("one not yet registered is rolled by the engine's dice", none > 8 && none < 45, none.ToString());
        CrewSim.coPlayer = Thing("ItmCooler01OffLoose", "player");
        Check("one made for the player", count(null, "player", false) == 0);
        CrewSim.coPlayer = null;
        Own(true);
        Check("the ship a career starts with", count(null, "UNREGISTERED", false) == 0);
        Own(false);
        Check("the starter ship a broker offers, made anew at every look", count(null, "vendor-temp", false) == 0);
        Check("a station", count(null, "scav", true) == 0);
        DataHandler.dictShips[file].objSS.bIsBO = false;        // the game marks the ship file itself, which its copies share
        // A part that takes the place of every one aboard, tried with the peroxide jet, which has the CL-03's forms.
        Type row = torch.GetType("Torchship.Swap", true);
        Array table = (Array)torch.GetType("Torchship.AvailabilityModel", true).GetField("Swaps", Any).GetValue(null);
        object console = table.GetValue(0);
        table.SetValue(Activator.CreateInstance(row, Any, null, new object[] { "jets", "RCSCluster03", "TsPeroxideJet", true, 1.0, 0.0, 0.0, 0.0 }, null), 0);
        JsonShip was = DataHandler.dictShips[file], now = Spawn(file, "O-J");
        table.SetValue(console, 0);
        Check("a part that replaces every one aboard does, and nothing else", was.aItems.Count(i => i.strName == "ItmRCSCluster03") > 1 && now.aItems.Length == was.aItems.Length && Enumerable.Range(0, was.aItems.Length).All(i => now.aItems[i].strID == was.aItems[i].strID && now.aItems[i].strName == was.aItems[i].strName.Replace("ItmRCSCluster03", "ItmTsPeroxideJet")));
        Check("and afterwards an ordinary one is changed again, as before", count(null, "scav", false) == 4);
    }
    private static void Own(bool on) { torch.GetType("Torchship.Availability", true).GetNestedType("OwnShip", Any).GetMethod(on ? "Prefix" : "Finalizer", Any).Invoke(null, null); }

    // ---------------------------------------------------------------- shops and finds

    /// <summary>
    /// The two whole reactors (the author, 28 December 2026): how often, that one is never short of a part, and that the spares and the tank come as
    /// they did beside it. Counted over many restocks, since a restock is a roll for each line.
    /// </summary>
    private static void Whole(string ceres, string lab, string porto, Func<string, string[]> listsOf)
    {
        const int times = 40000;
        Func<string, string, Dictionary<string, int>> restock = (list, stem) => DataHandler.GetLoot(list).GetLootNames().Where(n => n.StartsWith(stem, StringComparison.Ordinal)).GroupBy(n => n).ToDictionary(g => g.Key, g => g.Count());
        Func<Dictionary<string, int>, string, int> of = (d, n) => { int v; return d.TryGetValue(n, out v) ? v : 0; };
        Func<double, double, bool> near = (n, share) => Math.Abs(n / times - share) < 0.012;
        int whole = 0, wrong = 0; var sections = new int[12]; var breeches = new int[4];
        for (int i = 0; i < times; i++)
        {
            var got = restock(ceres, "ItmTsRail");
            int s = of(got, "ItmTsRailSectionLoose"), b = of(got, "ItmTsRailBreechLoose"), x = of(got, "ItmTsRailCrossingLoose"), c = of(got, "ItmTsRailChamberLoose");
            sections[Math.Min(11, s)]++; breeches[Math.Min(3, b)]++;
            if (s >= 6) { if (b > 0 && x > 0 && c > 0) whole++; else wrong++; } else if (s == 5) wrong++;
        }
        Check("the Gong: a whole one of seven sections, its breech, crossing and chamber with it, on about one restock in four (" + (100.0 * whole / times).ToString("0.0") + " in 100), and never six rail sections without the rest", near(whole, 0.27) && wrong == 0, whole + " " + wrong);
        Check("  its spares come as before beside it: a section to four on half the restocks, a breech on one in four, with a whole one or without",
            Enumerable.Range(1, 4).All(k => near(sections[k], 0.73 * 0.125) && near(sections[6 + k], 0.27 * 0.125)) && near(sections[0], 0.73 * 0.5) && near(sections[6], 0.27 * 0.5) && sections[11] == 0 && near(breeches[1], 2 * 0.27 * 0.73) && near(breeches[2], 0.27 * 0.27) && breeches[3] == 0, string.Join(" ", sections.Concat(breeches).Select(n => n.ToString()).ToArray()));
        foreach (string at in new[] { lab, porto })
        {
            bool home = at == lab;
            int rings = 0, part = 0, noTank = 0; var pumps = new int[6]; var banks = new int[6]; var meters = new int[4];
            for (int i = 0; i < times; i++)
            {
                var got = restock(at, "ItmTs");
                int s = of(got, "ItmTsRingLoose"), p = of(got, "ItmTsRingPumpLoose"), b = of(got, "ItmTsRingBankLoose"), m = of(got, "ItmTsRingMeterLoose");
                pumps[Math.Min(5, p)]++; banks[Math.Min(5, b)]++; meters[Math.Min(3, m)]++;
                if (s == 4 && of(got, "ItmTsRingManual") == 1 && p >= 2 && b >= 2 && m >= 1) rings++; else if (s != 0 || of(got, "ItmTsRingManual") != 0) part++;
                if (of(got, "ItmTsDeuteriumTankLoose") != 1) noTank++;
            }
            Check("the ring at " + (home ? "the Labyrinth" : "Porto Nuevo") + ": a whole plant, its four sections with their manual, two pumps, two banks and the metering block, on " + (home ? "every restock" : "about one restock in four") + " (" + (100.0 * rings / times).ToString("0.0") + " in 100), and never a ring without the rest", (home ? rings == times : near(rings, 0.27)) && part == 0, rings + " " + part);
            Func<int[], bool> spares = n => home ? near(n[3], 0.5) && near(n[4], 0.5) && n[3] + n[4] == times
                : near(n[0], 0.73 * 0.5) && near(n[1], 0.73 * 0.25) && near(n[2], 0.73 * 0.25 + 0.27 * 0.5) && near(n[3], 0.27 * 0.25) && near(n[4], 0.27 * 0.25) && n[5] == 0;
            Check("  beside it " + (home ? "always one or two spare pumps and banks and a metering block" : "the spares of any other shop: a pump or two and a bank or two on half the restocks, a metering block on one in four"), spares(pumps) && spares(banks) && (home ? meters[2] == times : near(meters[1], 2 * 0.27 * 0.73) && near(meters[2], 0.27 * 0.27) && meters[3] == 0), string.Join(" ", pumps.Concat(banks).Concat(meters).Select(n => n.ToString()).ToArray()));
            Check("  a deuterium tank at every restock", noTank == 0, noTank + " without");
        }
        Check("a whole reactor is in no other list", listsOf("ItmTsRailPlant").SequenceEqual(new[] { ceres }) && listsOf("ItmTsRingPlant").SequenceEqual(new[] { porto, lab }) && listsOf("ItmTsRingSet").SequenceEqual(new[] { "ItmTsRingPlant" }));
        // What the trader itself calls: the things and not their names, and it counts them another way.
        Harmony making = new Harmony("test.making");
        foreach (MethodInfo m in typeof(DataHandler).GetMethods(BindingFlags.Static | BindingFlags.Public).Where(m => m.Name == "GetCondOwner" && m.GetParameters().Length > 1 && m.GetParameters()[0].ParameterType == typeof(string)))
            making.Patch(m, new HarmonyMethod(typeof(Stubs).GetMethod("Make", Any)));
        making.Patch(AccessTools.Method(typeof(CondOwner), "AddCO"), new HarmonyMethod(typeof(Stubs).GetMethod("Full", Any)));
        Func<string, string> made = list => string.Join(", ", DataHandler.GetLoot(list).GetCOLoot(null, false).GroupBy(c => c.strCODef).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Count() + " " + g.Key.Substring(5)).ToArray());
        string gong = made("ItmTsRailPlant"), ring = made("ItmTsRingPlant");
        making.UnpatchSelf();
        Check("the game's own making of the goods gives the same: " + gong + "; " + ring, gong == "1 RailBreechLoose, 1 RailChamberLoose, 1 RailCrossingLoose, 6 RailSectionLoose" && ring.Replace(", 1 RingManual", "") == "2 RingBankLoose, 4 RingLoose, 1 RingMeterLoose, 2 RingPumpLoose", gong + "; " + ring);
        // A kiosk destroys what it has no room for (Trader.AddNewItems). These have no end of room, and no floor of their own to lay goods out on.
        // The ring's counters are in no station's file (RingShopRun).
        foreach (string[] shop in new[] { new[] { ceres, "TraderFactionKioskBCRS" }, new[] { lab, "TraderTsValadaresMLAB" }, new[] { porto, "TraderTsValadaresJPTN" } })
        {
            string list = shop[0], map = shop[1];
            string[] kiosks = DataHandler.dictCOOverlays.Values.Where(o => o != null && (o.mapGUIPropMaps ?? new string[0]).Any(m => m.StartsWith(map, StringComparison.Ordinal))).Select(o => o.strName).ToArray();
            JsonShip[] at = DataHandler.dictShips.Values.Where(s => (s.aItems ?? new JsonItem[0]).Any(i => i != null && i.strName != null && kiosks.Contains(i.strName.Trim()))).ToArray();
            Check(list + ": the kiosks that sell it (" + string.Join(", ", kiosks) + ", at " + at.Length + " stations) hold any number of things", kiosks.Length > 0 && at.Length > 0 == (list == ceres) && at.All(s => s.aZones == null || s.aZones.Length == 0)
                && kiosks.All(k => DataHandler.dictCOs[DataHandler.dictCOOverlays[k].strCOBase].aStartingConds.Any(c => c.StartsWith("IsInfiniteContainer=", StringComparison.Ordinal))));
        }
    }

    private static void Lists()
    {
        Console.WriteLine("C. Shops, scrap and finds, by the game's own reading of its lists");
        Func<string, int, Dictionary<string, double>> draw = (list, times) =>
        {
            var n = new Dictionary<string, double>();
            for (int i = 0; i < times; i++) foreach (string s in DataHandler.GetLoot(list).GetLootNames()) { double had; n.TryGetValue(s, out had); n[s] = had + 1.0 / times; }
            return n;
        };
        Func<Dictionary<string, double>, string, double> of = (d, k) => { double v; return d.TryGetValue(k, out v) ? v : 0.0; };
        string[] selling = DataHandler.dictLoot.Values.Where(l => (l.aLoots ?? new string[0]).Any(x => x == "ItmTsCoolantKiosk=1.0x2")).Select(l => l.strName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Func<Dictionary<string, double>, string, string, double> all = (d, kind, form) => d.Where(k => k.Key.StartsWith("ItmTs" + kind, StringComparison.Ordinal) && k.Key.EndsWith(form, StringComparison.Ordinal) && !(form == "Loose" && k.Key.Contains("Dmg"))).Sum(k => k.Value);
        Check(selling.Length + " furnishings kiosk lists, which sold six stock coolers, draw our coolant list twice instead, and no list still sells six",
            selling.Length == 15 && selling.All(n => n.Contains("FurnishingsKiosk")) && !DataHandler.dictLoot.Values.Any(l => (l.aLoots ?? new string[0]).Any(x => x.StartsWith("ItmCooler01OffLoose="))), string.Join(", ", selling));
        var kiosk = draw("ItmTsCoolantKiosk", 40000);
        Check("one draw of it: a cooler about half the time and a radiator about four times in five (" + all(kiosk, "Cooler", "OffLoose").ToString("0.00") + ", " + all(kiosk, "Radiator", "Loose").ToString("0.00") + ")",
            Math.Abs(all(kiosk, "Cooler", "OffLoose") - 0.49) < 0.02 && Math.Abs(all(kiosk, "Radiator", "Loose") - 0.79) < 0.02);
        var mix = draw("ItmCooler01OffLoose", 40000);
        string[] coolers = { "Small", "Std", "Large" }, radiators = { "3w450", "5w450", "7w450", "3w550", "5w550", "7w550" };
        Check("each is one of any size, the standard cooler and the five-wide 450 K radiator the most often: " + string.Join(", ", coolers.Select(c => c + " " + (100 * of(mix, "ItmTsCooler" + c + "OffLoose")).ToString("0")).Concat(radiators.Select(r => r + " " + (100 * of(mix, "ItmTsRadiator" + r + "Loose")).ToString("0"))).ToArray()) + " in 100",
            coolers.All(c => of(mix, "ItmTsCooler" + c + "OffLoose") > 0.1) && radiators.All(r => of(mix, "ItmTsRadiator" + r + "Loose") > 0.05)
            && coolers.All(c => of(mix, "ItmTsCoolerStdOffLoose") >= of(mix, "ItmTsCooler" + c + "OffLoose")) && radiators.All(r => of(mix, "ItmTsRadiator5w450Loose") >= of(mix, "ItmTsRadiator" + r + "Loose")));
        string[] still = DataHandler.dictLoot.Values.Where(l => l.GetAllLootNames().Any(n => n.StartsWith("ItmCooler01")) && !l.strName.StartsWith("ItmCooler01")).Select(l => l.strName).ToArray();
        Check("no list in the game gives a stock cooler any more, but the five that change one into another form of itself", still.Length == 0, string.Join(", ", still));
        var scrap = draw("ItmRandomDamagedParts", 40000);
        Check("damaged ones come as a pair among the damaged parts, of every size", coolers.All(c => of(scrap, "ItmTsCooler" + c + "DmgLoose") > 0.0005) && radiators.All(r => of(scrap, "ItmTsRadiator" + r + "DmgLoose") > 0.0002)
            && Math.Abs(all(scrap, "Cooler", "DmgLoose") - all(scrap, "Radiator", "DmgLoose")) < 1e-9 && all(scrap, "Cooler", "DmgLoose") > 0.005);
        Check("Polaris always has the two-panel console", of(draw("ItmTraderSanDiegoPolarisInv", 200), Ours + "Loose") >= 1);
        var fixer = draw("ItmOKLGFixer", 20000);
        Check("K-Leg's fixer has it half as often as the stock one", Math.Abs(of(fixer, Ours + "Loose") - 0.1) < 0.01 && Math.Abs(of(fixer, Stock + "Loose") - 0.2) < 0.012);
        Check("a damaged one: the Flotilla's broker one time in four, K-Leg's scrap kiosk one in twenty", Math.Abs(of(draw("ItmFlotillaBrokerInv", 20000), Ours + "DmgLoose") - 0.25) < 0.015 && Math.Abs(of(draw("ItmOKLGSupplyKioskInv", 20000), Ours + "DmgLoose") - 0.05) < 0.01);
        Check("no other list has the two-panel console, and none but Polaris the tandem, whole or damaged (the author: \"I don't think a damaged tandem is for sale in the flotilla\")", DataHandler.dictLoot.Values.Where(l => (l.aLoots ?? new string[0]).Any(x => x.Contains(Ours))).Count() == 4
            && DataHandler.dictLoot.Values.Where(l => (l.aLoots ?? new string[0]).Any(x => x.Contains("ItmTsStationNavTandem"))).Select(l => l.strName).SequenceEqual(new[] { "ItmTraderSanDiegoPolarisInv" })
            && of(draw("ItmFlotillaBrokerInv", 20000), "ItmTsStationNavTandemDmgLoose") == 0);
        // The wide console: at every kiosk that sells the stock Course Plot module, and nowhere else.
        string[] plots = DataHandler.dictLoot.Values.Where(l => l.strName.StartsWith("ItmSupplyKiosk") && l.strName.EndsWith("Inv") && l.GetAllLootNames().Contains("ItmNavModCoursePlot")).Select(l => l.strName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        string[] sellWide = DataHandler.dictLoot.Values.Where(l => (l.aLoots ?? new string[0]).Any(x => x.Contains("ItmTsStationNavWide")) && !l.strName.Contains("StationNavWide")).Select(l => l.strName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Check("the wide console is sold by the " + plots.Length + " supply kiosks that sell the Course Plot module, about one restock in four, and by no trader: " + string.Join(", ", sellWide), plots.Length > 3 && sellWide.SequenceEqual(plots)
            && plots.All(p => Math.Abs(of(draw(p, 20000), "ItmTsStationNavWideLoose") - 0.27) < 0.015 && of(draw(p, 2000), "ItmTsStationNavWideDmgLoose") == 0));
        // The atmosphere scoop: only at the atmospheric docks (the author: "an item sold in vendors at the atmospheric docks").
        string[] docks = { "ItmSupplyKioskVCBRInv", "ItmSupplyKioskVENCInv", "ItmSupplyKioskVNCAInv", "ItmTraderSanDiegoKangInv" };
        Func<string, string[]> listsOf = part => DataHandler.dictLoot.Values.Where(l => (l.aLoots ?? new string[0]).Any(x => x.Split('|').Any(p => p.StartsWith(part + "=", StringComparison.Ordinal)))).Select(l => l.strName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Check("the scoop is sold only by the equipment sellers of the Venus cloud cities: " + string.Join(", ", listsOf("ItmTsScoopLoose")), listsOf("ItmTsScoopLoose").SequenceEqual(docks)
            && docks.All(d => Math.Abs(of(draw(d, 20000), "ItmTsScoopLoose") - 0.2) < 0.015));
        Check("and damaged only at their scrap kiosk, three restocks in a hundred: " + string.Join(", ", listsOf("ItmTsScoopDmgLoose")), listsOf("ItmTsScoopDmgLoose").SequenceEqual(new[] { "ItmAerostatScrapKioskInv" })
            && Math.Abs(of(draw("ItmAerostatScrapKioskInv", 20000), "ItmTsScoopDmgLoose") - 0.03) < 0.006);
        // The rail reactor: only where the railgun is sold, sections at the odds of anything everyday and the rest ordinary, and broken nowhere (the author: "It won't be at OKLG").
        string[] counters = { "ItmFactionKioskBCRSInv" };
        foreach (string part in new[] { "Breech", "Section", "Crossing", "Chamber" })
        {
            string whole = "ItmTsRail" + part + "Loose", broken = "ItmTsRail" + part + "DmgLoose";
            double each = part == "Section" ? 1.25 + 6 * 0.27 : 2 * 0.27;       // its own line, and the whole one's
            Check(whole + " is sold only by the railgun's seller, never at the Sulaiman counter, as a spare and in a whole one; broken nowhere, and nothing of it at K-Leg", listsOf(whole).Where(l => l != "ItmTsRailPlant").SequenceEqual(counters) && listsOf(broken).Length == 0
                && counters.All(c => Math.Abs(of(draw(c, 20000), whole) - each) < (part == "Section" ? 0.1 : 0.03)), string.Join(", ", listsOf(whole).Concat(listsOf(broken)).ToArray()));
        }
        // The ring reactor: at its maker's two counters and nowhere else. A ring comes as four sections.
        string[] maker = { "ItmTsValadaresJPTNInv", "ItmTsValadaresMLABInv" };
        foreach (object[] p in new[] { new object[] { "ItmTsRingPlant", null }, new object[] { "ItmTsRingPumpLoose", "ItmTsRingPumpDmgLoose" }, new object[] { "ItmTsRingBankLoose", "ItmTsRingBankDmgLoose" }, new object[] { "ItmTsRingMeterLoose", "ItmTsRingMeterDmgLoose" }, new object[] { "ItmTsDeuteriumTankLoose", "ItmTsDeuteriumTankDmgLoose" } })
        {
            string whole = (string)p[0];
            Check(whole + " is sold only at Valadares's counters at the Labyrinth and Porto Nuevo, and broken nowhere", listsOf(whole).Where(l => l != "ItmTsRingPlant").SequenceEqual(maker) && (p[1] == null || listsOf((string)p[1]).Length == 0), string.Join(", ", listsOf(whole)));
        }
        string[] ringLists = { "ItmTsRingBooked", "ItmTsRingSet" };
        string[] odd = DataHandler.dictLoot.Values.Where(l => l != null && (l.aLoots ?? new string[0]).Concat(l.aCOs ?? new string[0]).Any(x => x.Split('|').Any(p => p.StartsWith("ItmTsRingLoose=", StringComparison.Ordinal) || p.StartsWith("ItmTsRingBooked=", StringComparison.Ordinal))))
            .Select(l => l.strName).Where(n => n != "ItmTsRingLoose" && !n.Contains("Damage")).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Check("a ring's sections are sold as a whole ring only, never one by itself", odd.SequenceEqual(ringLists), string.Join(", ", odd));
        Whole(counters[0], maker[1], maker[0], listsOf);
        foreach (object[] pile in new[] { new object[] { "ItmTraderSanDiegoPolarisInv", Ours + "Loose", 1.0, 2 }, new object[] { "ItmOKLGSupplyKioskInv", "ItmTsCouplerCrossDmgLoose", 0.2, 2 }, new object[] { "ItmOKLGSupplyKioskInv", "ItmTsPressureValveDmgLoose", 0.2, 2 }, new object[] { "ItmSupplyKioskInv", "ItmTsPeroxideJetLoose", 0.25, 2 } })
        {
            var piles = new int[8];
            int most = (int)pile[3];
            for (int i = 0; i < 8000; i++) piles[Math.Min(7, DataHandler.GetLoot((string)pile[0]).GetLootNames().Count(n => n == (string)pile[1]))]++;
            Check((string)pile[0] + ": a restock with any " + (string)pile[1] + " has one to " + most + " of them, each number as often as the next", piles.Skip(1).Take(most).All(n => Math.Abs(n / 8000.0 - (double)pile[2] / most) < 0.02) && piles.Skip(1 + most).Sum() == 0, string.Join(", ", piles.Select(n => n.ToString()).ToArray()));
        }
        // The jets for hot gas and the heaters: only at the furnishings kiosks, and the Cob beside the peroxide intake and tank at the supply kiosks. Both sell every maker's goods; never at one maker's own counter (the author, of Sulaiman's: "Their reactor counter won't be selling a competitors gear").
        string[] small = { "Jiko" }, strong = { "SaettaNeedle", "SaettaSpike", "Serenade", "Nue", "NuePro", "Shire" }, warm = { "HeaterBarrel", "HeaterModule", "HeaterKiln", "HeaterOrochi", "HeaterCompressore" };
        string[] twos = { "Jiko", "SaettaNeedle", "SaettaSpike", "HeaterBarrel", "HeaterModule" }, usual = twos.Concat(new[] { "HeaterCompressore" }).ToArray();
        string[] all13 = listsOf("ItmTsJikoLoose"), ten = listsOf("ItmTsNueLoose"), cob = listsOf("ItmTsPeroxideJetLoose");
        Check("the Jiko and the five heaters are at the " + all13.Length + " furnishings kiosks that have the S-Lift, the other jets at the " + ten.Length + " of them that have the CL-03 but for the Cob, and none at a maker's own counter",
            all13.Length == 13 && ten.Length == 10 && all13.Concat(ten).All(l => l.Contains("FurnishingsKiosk")) && small.Concat(warm).All(k => listsOf("ItmTs" + k + "Loose").SequenceEqual(all13)) && strong.All(k => listsOf("ItmTs" + k + "Loose").SequenceEqual(ten)), string.Join(", ", all13.Concat(ten).Distinct().ToArray()));
        Check("the Cob is at the " + cob.Length + " supply kiosk lists that have the peroxide intake and tank, and at no furnishings kiosk", cob.Length > 0 && cob.SequenceEqual(listsOf("ItmTsPeroxideIntakeLoose")) && cob.SequenceEqual(listsOf("ItmTsPeroxideTankLoose")) && cob.All(l => l.Contains("SupplyKiosk") || l == "ItmOKLGProspectorInv"), string.Join(", ", cob));
        Check("  damaged only at K-Leg's scrap kiosk, the Cob too", small.Concat(strong).Concat(warm).Concat(new[] { "PeroxideJet" }).All(k => listsOf("ItmTs" + k + "DmgLoose").SequenceEqual(new[] { "ItmOKLGSupplyKioskInv" })));
        var counted = small.Concat(strong).Concat(warm).ToDictionary(k => "ItmTs" + k + "Loose", k => new int[8]);
        for (int i = 0; i < 8000; i++) { var got = DataHandler.GetLoot(ten[0]).GetLootNames().GroupBy(n => n).ToDictionary(g => g.Key, g => g.Count()); foreach (var c in counted) { int n; got.TryGetValue(c.Key, out n); c.Value[Math.Min(7, n)]++; } }
        foreach (string k in small.Concat(strong).Concat(warm))
        {
            int most = twos.Contains(k) ? 2 : 1; double each = (usual.Contains(k) ? 0.27 : k == "NuePro" ? 0.03 : 0.12) / most; int[] n = counted["ItmTs" + k + "Loose"];
            Check("  " + k + ": " + (most == 2 ? "one or two, each as often" : "one") + ", on " + Math.Round(100 * each * most) + "% of restocks", n.Skip(1).Take(most).All(x => Math.Abs(x / 8000.0 - each) < (each < 0.1 ? 0.008 : 0.02)) && n.Skip(1 + most).Sum() == 0, string.Join(", ", n.Select(x => x.ToString()).ToArray()));
        }
        // The two extractors: where the stock scrubbers are sold; the gas extractor not at Kang's own counter, which sells Kang's things.
        string[] scrubs = DataHandler.dictLoot.Values.Where(l => l != null && l.strName != null && l.strName.EndsWith("Inv", StringComparison.Ordinal) && (l.aLoots ?? new string[0]).Any(x => x.Split('|').Any(p => p.StartsWith("ItmAtmoScrubber01OffLoose=", StringComparison.Ordinal) || p.StartsWith("ItmAtmoScrubber02OffLoose=", StringComparison.Ordinal)))).Select(l => l.strName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        string[] oxygens = listsOf("ItmTsOxygenOffLoose"), sorters = listsOf("ItmTsExtractorOffLoose");
        Check("the oxygen extractor is in the " + scrubs.Length + " lists that name a stock scrubber, and the gas extractor in all of them but Kang's own counter: " + string.Join(", ", scrubs.Select(l => l.Replace("Inv", "")).ToArray()), scrubs.Length == 18 && oxygens.SequenceEqual(scrubs) && sorters.SequenceEqual(scrubs.Where(l => l != "ItmTraderSanDiegoKangInv")));
        Check("  damaged only at K-Leg's scrap kiosk", listsOf("ItmTsOxygenDmgLoose").SequenceEqual(new[] { "ItmOKLGSupplyKioskInv" }) && listsOf("ItmTsExtractorDmgLoose").SequenceEqual(new[] { "ItmOKLGSupplyKioskInv" }));
        foreach (string where in new[] { sorters[0], "ItmOKLGSupplyKioskInv" })
        {
            bool scrapped = where == "ItmOKLGSupplyKioskInv"; string form = scrapped ? "DmgLoose" : "OffLoose";
            int[] ox = new int[8], sort = new int[8];
            for (int i = 0; i < 20000; i++) { List<string> got = DataHandler.GetLoot(where).GetLootNames(); ox[Math.Min(7, got.Count(n => n == "ItmTsOxygen" + form))]++; sort[Math.Min(7, got.Count(n => n == "ItmTsExtractor" + form))]++; }
            Func<int[], string> says = n => string.Join("/", n.Take(4).Select(x => (x / 200.0).ToString("0.0")).ToArray());
            Check("  a restock of " + where + ", none/one/two/three in 100: oxygen extractor " + says(ox) + ", gas extractor " + says(sort),
                (scrapped ? Math.Abs(ox[1] / 20000.0 - 0.15) < 0.01 && ox[2] == 0 : Math.Abs(ox[1] / 20000.0 - 0.135) < 0.01 && Math.Abs(ox[2] / 20000.0 - 0.135) < 0.01) && ox.Skip(3).Sum() == 0
                && Math.Abs(sort[1] / 20000.0 - (scrapped ? 0.03 : 0.12)) < 0.01 && sort.Skip(2).Sum() == 0);
        }
        foreach (string find in new[] { "ItmTsFindSmall", "ItmTsFindBig" })
        {
            List<string> names = DataHandler.GetLoot(find).GetAllLootNames();
            Check(find + ": every part in it is one the mod makes, and one always comes", names.Count > 4 && names.All(n => DataHandler.dictCOs.ContainsKey(n)) && Math.Abs(draw(find, 4000).Values.Sum() - 1.0) < 0.001, string.Join(", ", names.Where(n => !DataHandler.dictCOs.ContainsKey(n)).ToArray()));
        }
        foreach (string where in new[] { "ItmDerelictMediumShip", "ItmLootSpawnBulkCargo", "ItmLootSpawnEngineering", "ItmRandomCrateLockedContents" })
            Console.WriteLine("    " + where + ": one of ours in " + (100 * draw(where, 60000).Where(k => k.Key.StartsWith("ItmTs")).Sum(k => k.Value)).ToString("0.0") + " of 100");
    }

    // ---------------------------------------------------------------- every part of ours, and the shops that sell it

    /// <summary>A trader's stock list, and who keeps it: kiosks on these station files, or a person.</summary>
    private sealed class Shop { internal string List; internal SortedSet<string> Traders = new SortedSet<string>(StringComparer.Ordinal), Where = new SortedSet<string>(StringComparer.Ordinal), SellTests = new SortedSet<string>(StringComparer.Ordinal); }

    /// <summary>
    /// Every list a trader restocks from, by the game's own trader maps (a map with a restock condition names its list),
    /// and where each is kept: a kiosk is a thing with the map that stands in a ship file, a person one that a person
    /// spec gives it. A list that nobody keeps is not a shop a player reaches.
    /// </summary>
    private static List<Shop> Shops(string[] roots)
    {
        var maps = new Dictionary<string, JsonGUIPropMap>();
        EquipmentTests.Read(roots, "guipropmaps", maps);
        var lists = new Dictionary<string, string>(StringComparer.Ordinal);
        var sells = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (JsonGUIPropMap m in maps.Values)
        {
            if (m == null || m.dictGUIPropMap == null) continue;
            Dictionary<string, string> d = DataHandler.ConvertStringArrayToDict(m.dictGUIPropMap);
            string list, sell;
            if (d.ContainsKey("strRestockCond") && d.TryGetValue("strLoot", out list) && list != null && DataHandler.dictLoot.ContainsKey(list) && list != "Blank") lists[m.strName] = list;
            if (d.TryGetValue("strLootCTsSell", out sell) && sell != null) sells[m.strName] = sell;
        }
        var keptBy = new Dictionary<string, string>(StringComparer.Ordinal);
        Action<string, string[]> trader = (co, gpm) =>
        {
            if (co == null || gpm == null) return;
            string t;
            if (DataHandler.ConvertStringArrayToDict(gpm).TryGetValue("Trader", out t) && t != null) keptBy[co] = t;
        };
        foreach (JsonCondOwner co in DataHandler.dictCOs.Values) if (co != null) trader(co.strName, co.mapGUIPropMaps);
        foreach (JsonCOOverlay co in DataHandler.dictCOOverlays.Values) if (co != null) trader(co.strName, co.mapGUIPropMaps);
        var where = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        Action<string, string> at = (t, w) => { SortedSet<string> s; if (!where.TryGetValue(t, out s)) where[t] = s = new SortedSet<string>(StringComparer.Ordinal); s.Add(w); };
        foreach (JsonShip ship in DataHandler.dictShips.Values)
            foreach (JsonItem i in ship.aItems ?? new JsonItem[0])
            {
                string t;
                if (i != null && i.strName != null && keptBy.TryGetValue(i.strName.Trim(), out t)) at(t, ship.strName);
            }
        // The ring's maker's counters, which the mod stands in the two stations itself (RingShopRun).
        foreach (string station in new[] { "MLAB", "JPTN" })
        {
            Dictionary<string, string> d = DataHandler.dictGUIPropMaps["TraderTsValadares" + station];
            lists["TraderTsValadares" + station] = d["strLoot"]; sells["TraderTsValadares" + station] = d["strLootCTsSell"];
            at("TraderTsValadares" + station, "Station_" + station);
        }
        foreach (string root in roots)
        {
            string folder = System.IO.Path.Combine(root, "personspecs");
            if (!System.IO.Directory.Exists(folder)) continue;
            foreach (string f in System.IO.Directory.GetFiles(folder, "*.json", System.IO.SearchOption.AllDirectories))
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(System.IO.File.ReadAllText(f), "\"Trader\"\\s*,\\s*\"(\\w+)\""))
                    at(m.Groups[1].Value, "a person");
            break;
        }
        var shops = new Dictionary<string, Shop>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> t in lists)
        {
            SortedSet<string> w;
            if (!where.TryGetValue(t.Key, out w)) continue;
            Shop s;
            if (!shops.TryGetValue(t.Value, out s)) shops[t.Value] = s = new Shop { List = t.Value };
            s.Traders.Add(t.Key);
            s.Where.UnionWith(w);
            // What the trader will show and sell: one of these tests, picked at each restock (Trader.UpdateCT).
            string sell;
            if (sells.TryGetValue(t.Key, out sell) && DataHandler.dictLoot.ContainsKey(sell)) foreach (string line in DataHandler.GetLoot(sell).aCOs) foreach (string pick in line.Split('|')) s.SellTests.Add(pick.Substring(0, pick.IndexOf('=')));
        }
        return shops.Values.OrderBy(s => s.List, StringComparer.Ordinal).ToList();
    }

    /// <summary>What a part is called in the table: its loose name without the "Itm" and the form.</summary>
    private static string Part(string loose)
    {
        string s = loose.Substring(3);
        foreach (string f in new[] { "DmgLoose", "OffLoose", "Loose" }) if (s.EndsWith(f, StringComparison.Ordinal)) return s.Substring(0, s.Length - f.Length);
        return s;
    }

    private static List<Shop> shops;
    private static readonly Dictionary<string, Dictionary<string, double>> chance = new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);       // part, list: one or more at a restock

    private static void Every(string[] roots, int restocks)
    {
        Console.WriteLine("E. Every part of ours that comes loose, and the chance a shop a player reaches has one at a restock (" + restocks + " restocks of each, by the game's own reading of its lists)");
        shops = Shops(roots);
        string[] ours = DataHandler.dictCOs.Keys.Where(k => k.StartsWith("ItmTs", StringComparison.Ordinal) && k.EndsWith("Loose", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var mine = new HashSet<string>(ours, StringComparer.Ordinal);
        var anyHose = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (Shop s in shops)
        {
            Loot list = DataHandler.GetLoot(s.List);
            if (!list.GetAllLootNames().Any(mine.Contains)) continue;
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            int hoses = 0;
            for (int r = 0; r < restocks; r++)
            {
                var got = new HashSet<string>(list.GetLootNames(), StringComparer.Ordinal);
                foreach (string n in got)
                    if (mine.Contains(n)) { int had; seen.TryGetValue(n, out had); seen[n] = had + 1; }
                if (got.Any(n => n.StartsWith("ItmTsHose", StringComparison.Ordinal) && !n.Contains("Dmg"))) hoses++;
            }
            anyHose[s.List] = (double)hoses / restocks;
            foreach (KeyValuePair<string, int> n in seen)
            {
                Dictionary<string, double> at;
                if (!chance.TryGetValue(n.Key, out at)) chance[n.Key] = at = new Dictionary<string, double>(StringComparer.Ordinal);
                at[s.List] = (double)n.Value / restocks;
            }
        }
        var unsold = new List<string>();
        foreach (string n in ours)
        {
            Dictionary<string, double> at;
            chance.TryGetValue(n, out at);
            string line = at == null ? "nowhere" : string.Join(", ", at.OrderByDescending(a => a.Value).ThenBy(a => a.Key, StringComparer.Ordinal).Select(a => a.Key.Replace("Inv", "") + " " + (100 * a.Value).ToString("0.#") + "%").ToArray());
            Console.WriteLine("    " + n.Substring(3).PadRight(34) + line);
            if (at == null) unsold.Add(n.Substring(3));
        }
        Console.WriteLine("    shops: " + string.Join("; ", shops.Where(s => chance.Values.Any(c => c.ContainsKey(s.List))).Select(s => s.List + " (" + string.Join(", ", s.Where.Take(4).ToArray()) + (s.Where.Count > 4 ? ", ..." : "") + ")").ToArray()));
        Check("every part of ours that comes loose, whole or damaged, is in the stock of a shop a player reaches, but the damaged tandem and wide consoles and the damaged parts of the Gong and the ring with its tank, which no shop sells", unsold.OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(new[] { "TsDeuteriumTankDmgLoose", "TsRailBreechDmgLoose", "TsRailChamberDmgLoose", "TsRailCrossingDmgLoose", "TsRailSectionDmgLoose", "TsRingBankDmgLoose", "TsRingDmgLoose", "TsRingMeterDmgLoose", "TsRingPumpDmgLoose", "TsStationNavTandemDmgLoose", "TsStationNavWideDmgLoose" }), unsold.Count + ": " + string.Join(", ", unsold.ToArray()));

        // The table itself: every part it names is one the mod makes, each in a list of its own where a list names it.
        Type model = torch.GetType("Torchship.AvailabilityModel", true);
        var bad = new List<string>();
        foreach (object row in (Array)model.GetField("Stock", Any).GetValue(null))
        {
            string shop = row.GetType().GetField("Shop", Any).GetValue(row).ToString(), text = (string)row.GetType().GetField("Line", Any).GetValue(row);
            double sum = 0;
            foreach (string pick in text.Split('|'))
            {
                string n = pick.Substring(0, pick.IndexOf('=')), c = pick.Substring(pick.IndexOf('=') + 1);
                sum += double.Parse(c.Substring(0, c.IndexOf('x')), System.Globalization.CultureInfo.InvariantCulture);
                if ((n == "ItmTsRingPlant" || n == "ItmTsRailPlant") && DataHandler.dictLoot.ContainsKey(n)) continue;      // a whole reactor, a list of its own: Whole
                if (new[] { "ItmNavModAirData", "ItmNavModApproachView", "ItmNavModApproach", "ItmNavModFlightPlan", "ItmNavModCruise" }.Contains(n)) continue;      // a nav module, not one of the parts made here: AirDataTests
                if (!DataHandler.dictCOs.ContainsKey(n) || !shop.StartsWith("StockCooler", StringComparison.Ordinal) && !DataHandler.dictLoot.ContainsKey(n)) bad.Add(n);
            }
            if (sum > 1.0 + 1e-9) bad.Add(shop + " line adding to " + sum);
        }
        Check("every line in the table names parts the mod makes, with chances adding to no more than 1", bad.Count == 0, string.Join(", ", bad.ToArray()));

        string[] couplers = chance["ItmTsCouplerCrossLoose"].Keys.Concat(chance["ItmTsCouplerBarLoose"].Keys).Distinct().OrderBy(k => k, StringComparer.Ordinal).ToArray();
        string[] fewHoses = couplers.Where(k => !anyHose.ContainsKey(k) || anyHose[k] < 0.5 || anyHose[k] > 0.6).ToArray();
        Check("every shop that sells couplers (" + couplers.Length + ") has a hose of some kind on 50 to 60 restocks in 100: " + (100 * couplers.Min(k => anyHose.ContainsKey(k) ? anyHose[k] : 0)).ToString("0") + " to " + (100 * couplers.Max(k => anyHose.ContainsKey(k) ? anyHose[k] : 0)).ToString("0") + " in 100",
            fewHoses.Length == 0, string.Join(", ", fewHoses.Select(k => k + " " + (anyHose.ContainsKey(k) ? anyHose[k] : 0)).ToArray()));
        string[] furnishings = shops.Select(s => s.List).Where(l => l.Contains("FurnishingsKiosk")).ToArray();
        string[] parts = ours.Where(n => (n.StartsWith("ItmTsCooler", StringComparison.Ordinal) || n.StartsWith("ItmTsRadiator", StringComparison.Ordinal)) && !n.Contains("Dmg")).ToArray();
        Func<string, string, double> sold = (n, f) => chance.ContainsKey(n) && chance[n].ContainsKey(f) ? chance[n][f] : 0.0;
        string[] pair = { "ItmTsCoolerStdOffLoose", "ItmTsRadiator5w450Loose" };
        var missing = furnishings.SelectMany(f => parts.Where(n => pair.Contains(n) ? sold(n, f) < 0.45 || sold(n, f) > 0.55 : sold(n, f) < 0.15 || sold(n, f) > 0.25).Select(n => f + ": " + n + " " + sold(n, f))).ToList();
        Check("every furnishings kiosk (" + furnishings.Length + ") has each cooler and radiator (" + parts.Length + ") on some restocks, not all: the standard cooler and the five-wide 450 K radiator on 45 to 55 in 100, each other size on 15 to 25",
            furnishings.Length >= 8 && parts.Length == 9 && missing.Count == 0, string.Join(", ", missing.Take(8).ToArray()));
        string[] stock = { "ItmCooler01OffLoose", "ItmCooler01DmgLoose", "ItmCooler01Loose" };
        Check("and none sells a stock cooler", !furnishings.Any(f => DataHandler.GetLoot(f).GetAllLootNames().Any(stock.Contains)));
    }

    /// <summary>
    /// The shops' own tests: what a restock puts down must pass the game's test for loot (TIsLootSpawnOK) and for trade
    /// goods (TIsBarter, Trader.GetInventory), and to be offered, the trader's sell test (each it may pick at a restock).
    /// </summary>
    private static void Shown()
    {
        Console.WriteLine("F. Each part in a shop passes that shop's own tests for showing and selling it, by the game's own triggers on the part as made");
        var refused = new List<string>();
        int pairs = 0;
        foreach (KeyValuePair<string, Dictionary<string, double>> part in chance.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            CondOwner co = Thing(part.Key, "shown " + part.Key);
            foreach (string list in part.Value.Keys)
            {
                Shop s = shops.First(x => x.List == list);
                foreach (string t in new[] { "TIsLootSpawnOK", "TIsBarter" }.Concat(s.SellTests))
                {
                    pairs++;
                    CondTrigger ct = DataHandler.GetCondTrigger(t);
                    if (ct == null || !ct.Triggered(co, null, false)) refused.Add(part.Key.Substring(3) + " at " + list + " (" + t + ")");
                }
            }
        }
        Check("every part, in every shop that stocks it, is put down, shown and sold (" + pairs + " part, shop and test)", pairs > 100 && refused.Count == 0, refused.Count + ": " + string.Join("; ", refused.Take(8).ToArray()));
    }

    // ---------------------------------------------------------------- a loose cooler

    private static void Loose()
    {
        Console.WriteLine("D. A loose stock cooler, on the floor and in a crate (the game's own container)");
        MethodInfo swap = torch.GetType("Torchship.Migration", true).GetMethod("SwapLoose", Any);
        Ship ship = (Ship)FormatterServices.GetUninitializedObject(typeof(Ship));
        foreach (string form in new[] { "OffLoose", "DmgLoose" })
            foreach (bool boxed in new[] { false, true })
                foreach (bool fits in new[] { true, false })
                {
                    Aboard.Clear(); room = fits;
                    CondOwner old = Thing("ItmCooler01" + form, "old"), box = null;
                    old.ship = ship;
                    if (boxed)
                    {
                        box = Thing("ItmCrate01", "crate");
                        Container c = WatchTests.Alive<Container>();
                        WatchTests.Set(c, "aCOs", Activator.CreateInstance(typeof(Container).GetField("aCOs", Any).FieldType));
                        WatchTests.Set(c, "co", box);
                        c.gridLayout = new Ostranauts.Inventory.GridLayout(fits ? 5 : 2, 1);
                        WatchTests.Set(box, "objContainer", c);
                        if (c.AddCO(old) != null) throw new Exception("the crate would not take the stock cooler");
                    }
                    else Aboard.Add(old);
                    string why = null;
                    try { swap.Invoke(null, new object[] { ship, old }); } catch (TargetInvocationException e) { why = e.InnerException.GetType().Name + ": " + e.InnerException.Message; }
                    List<string> there = (boxed ? box.objContainer.ContainedCOs : (ICollection<CondOwner>)Aboard).Select(x => x.strCODef).OrderBy(x => x, StringComparer.Ordinal).ToList();
                    string wants = fits ? "ItmTsCoolerStd" + form + ",ItmTsRadiator5w450" + (form == "DmgLoose" ? "DmgLoose" : "Loose") : "ItmCooler01" + form;
                    Check(form + (boxed ? " in a crate" : " on the floor") + (fits ? ": a pair in its place" : " with no room for the radiator: it is back where it was"), string.Join(",", there.ToArray()) == wants && old.bDestroyed == fits && (why == null) == fits && (fits || why.StartsWith("Refused")), string.Join(",", there.ToArray()) + " " + why);
                }
    }

    private static int Main(string[] args)
    {
        torch = Assembly.LoadFrom(args[0]);
        Console.WriteLine("Torchship's equipment on ordinary ships, in shops and in wrecks");
        WatchTests.Engine();
        WatchTests.Home("ts-availability-run");
        WatchTests.mono_add_internal_call("UnityEngine.Random::get_value", Marshal.GetFunctionPointerForDelegate(Value));
        WatchTests.mono_add_internal_call("UnityEngine.Random::Range", Marshal.GetFunctionPointerForDelegate(Range));
        string[] roots = args[1].Split(':');
        EquipmentTests.Load(roots);
        EquipmentTests.AdAspera(args[0]);
        DataHandler.dictCOOverlays = new Dictionary<string, JsonCOOverlay>();
        EquipmentTests.Read(roots, "cooverlays", DataHandler.dictCOOverlays);
        DataHandler.dictShips = new Dictionary<string, JsonShip>();
        EquipmentTests.Read(roots, "ships", DataHandler.dictShips);
        string why = (string)torch.GetType("Torchship.Equipment", true).GetMethod("Make", Any).Invoke(null, new object[] { true });
        Check("the mod makes its parts", why == null, why);
        Type plugin = torch.GetType("Torchship.Plugin", true);
        int lines = 0;
        ManualLogSource log = new ManualLogSource("Torchship");
        log.LogEvent += (o, e) => { if ((e.Level & (LogLevel.Error | LogLevel.Fatal | LogLevel.Warning)) != 0) Check("nothing goes wrong inside a hook", false, Convert.ToString(e.Data)); else { if (lines++ < 3) Console.WriteLine("    log: " + e.Data); } };
        plugin.GetField("Log", Any).SetValue(null, log);
        torch.GetType("Torchship.ShipVariations", true).GetMethod("Define", Any).Invoke(null, null);
        int refits = (int)torch.GetType("Torchship.ShipVariations", true).GetField("Made", Any).GetValue(null);
        Check("our refitted ships are among them", refits == 12, refits.ToString());
        torch.GetType("Torchship.Availability", true).GetMethod("Define", Any).Invoke(null, null);
        torch.GetType("Torchship.Availability", true).GetMethod("Define", Any).Invoke(null, null);
        DataHandler.dictGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
        torch.GetType("Torchship.RingShop", true).GetMethod("Define", Any).Invoke(null, null);
        var file = new BepInEx.Configuration.ConfigFile(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ts-availability.cfg"), false) { SaveOnConfigSet = false };
        plugin.GetField("NewTorch", Any).SetValue(null, file.Bind("Test", "NewTorch", true));

        Harmony mods = new Harmony("test.mods"), stubs = new Harmony("test.stubs");
        foreach (string t in new[] { "NewShip", "OwnShip" })
        {
            string bad = null; int n = 0;
            try { n = mods.CreateClassProcessor(torch.GetType("Torchship.Availability+" + t, true)).Patch().Count; } catch (Exception e) { bad = (e.InnerException ?? e).Message; }
            Check("Harmony fits " + t + " to its routine", bad == null && n == 1, bad ?? n.ToString());
        }
        Action<MethodBase, string> stub = (m, name) => { if (m == null) throw new Exception("no such routine for " + name); stubs.Patch(m, new HarmonyMethod(typeof(Stubs).GetMethod(name, Any)) { priority = Priority.Last }); };
        stub(typeof(GameObject).GetConstructor(Type.EmptyTypes), "Skip");
        stub(typeof(Ship).GetConstructor(new[] { typeof(GameObject) }), "Skip");
        stub(AccessTools.Method(typeof(Ship), "InitShip"), "Init");
        stub(AccessTools.Method(typeof(StarSystem), "AddShip"), "Skip");
        stub(AccessTools.Method(typeof(StarSystem), "RegisterShipOwner"), "Skip");
        stars = (StarSystem)FormatterServices.GetUninitializedObject(typeof(StarSystem));
        stars.dictShips = new Dictionary<string, Ship>();
        spawn = AccessTools.Method(typeof(StarSystem), "_SpawnShip");

        Pictures();
        Ships(25);
        Exceptions();
        Lists();
        Every(roots, 2000);

        Type migration = torch.GetType("Torchship.Migration", true);
        stub(AccessTools.PropertyGetter(typeof(Container), "CO"), "Owner");
        stub(AccessTools.Method(typeof(Container), "SetIsInContainer"), "Into");
        stub(AccessTools.Method(typeof(Container), "ClearIsInContainer"), "OutOf");
        stub(AccessTools.Method(typeof(Container), "Redraw"), "Skip");
        stub(AccessTools.Method(typeof(GUIInventoryItem), "GetWidthHeightForCO"), "Size");
        stub(AccessTools.Method(typeof(Transform), "SetParent", new[] { typeof(Transform) }), "Skip");
        stub(AccessTools.Method(typeof(Ship), "AddCO", new[] { typeof(CondOwner), typeof(bool) }), "Joins");
        stub(AccessTools.Method(typeof(Ship), "RemoveCO"), "Skip");
        stub(AccessTools.Method(typeof(CondOwner), "RemoveFromCurrentHome"), "Home");
        stub(AccessTools.Method(typeof(CondOwner), "DropCO"), "Drops");
        stub(AccessTools.Method(typeof(CondOwner), "AddCO"), "Full");
        stub(AccessTools.Method(typeof(CondOwner), "Destroy"), "Gone");
        stub(AccessTools.Method(typeof(CondOwner), "ValidateParent"), "Skip");
        stub(AccessTools.Method(typeof(CondOwner), "AddMass"), "Skip");
        stub(AccessTools.Method(typeof(DataHandler), "GetCondOwner", new[] { typeof(string) }), "Make");
        stub(AccessTools.Method(migration, "Busy"), "No");
        stub(AccessTools.Method(migration, "Stand"), "Skip");
        Loose();
        Shown();

        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
