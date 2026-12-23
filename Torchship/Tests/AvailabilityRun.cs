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

internal static class AvailabilityRun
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
        // A part that takes the place of every one aboard, as the electrojet will: tried with the peroxide jet, which has the CL-03's forms.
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
        string[] selling = DataHandler.dictLoot.Values.Where(l => (l.aLoots ?? new string[0]).Any(x => x.StartsWith("ItmCooler01OffLoose="))).Select(l => l.strName).ToArray();
        var odd = new List<string>();
        foreach (string s in selling) { var d = draw(s, 20); if (Math.Round(of(d, "ItmTsCoolerStdOffLoose"), 6) != 6 || Math.Round(of(d, "ItmTsRadiator5w450Loose"), 6) != 6) odd.Add(s); }
        Check(selling.Length + " shops sold six stock coolers: each has six of our coolers and six radiators now", selling.Length > 10 && odd.Count == 0, string.Join(", ", odd.ToArray()));
        string[] still = DataHandler.dictLoot.Values.Where(l => l.GetAllLootNames().Any(n => n.StartsWith("ItmCooler01")) && !l.strName.StartsWith("ItmCooler01")).Select(l => l.strName).ToArray();
        Check("no list in the game gives a stock cooler any more, but the five that change one into another form of itself", still.Length == 0, string.Join(", ", still));
        var scrap = draw("ItmRandomDamagedParts", 40000);
        Check("damaged ones come as a pair among the damaged parts", of(scrap, "ItmTsCoolerStdDmgLoose") > 0.005 && of(scrap, "ItmTsCoolerStdDmgLoose") == of(scrap, "ItmTsRadiator5w450DmgLoose"));
        Check("Polaris always has the two-panel console", of(draw("ItmTraderSanDiegoPolarisInv", 200), Ours + "Loose") >= 1);
        var fixer = draw("ItmOKLGFixer", 20000);
        Check("K-Leg's fixer has it half as often as the stock one", Math.Abs(of(fixer, Ours + "Loose") - 0.1) < 0.01 && Math.Abs(of(fixer, Stock + "Loose") - 0.2) < 0.012);
        Check("a damaged one: the Flotilla's broker one time in four, K-Leg's scrap kiosk one in twenty", Math.Abs(of(draw("ItmFlotillaBrokerInv", 20000), Ours + "DmgLoose") - 0.25) < 0.015 && Math.Abs(of(draw("ItmOKLGSupplyKioskInv", 20000), Ours + "DmgLoose") - 0.05) < 0.01);
        Check("no other list has the two-panel console, and none but Polaris the tandem", DataHandler.dictLoot.Values.Where(l => (l.aLoots ?? new string[0]).Any(x => x.Contains(Ours))).Count() == 4 && DataHandler.dictLoot.Values.Count(l => (l.aLoots ?? new string[0]).Any(x => x.Contains("ItmTsStationNavTandem"))) == 1);
        foreach (string find in new[] { "ItmTsFindSmall", "ItmTsFindBig" })
        {
            List<string> names = DataHandler.GetLoot(find).GetAllLootNames();
            Check(find + ": every part in it is one the mod makes, and one always comes", names.Count > 4 && names.All(n => DataHandler.dictCOs.ContainsKey(n)) && Math.Abs(draw(find, 4000).Values.Sum() - 1.0) < 0.001, string.Join(", ", names.Where(n => !DataHandler.dictCOs.ContainsKey(n)).ToArray()));
        }
        foreach (string where in new[] { "ItmDerelictMediumShip", "ItmLootSpawnBulkCargo", "ItmLootSpawnEngineering", "ItmRandomCrateLockedContents" })
            Console.WriteLine("    " + where + ": one of ours in " + (100 * draw(where, 60000).Where(k => k.Key.StartsWith("ItmTs")).Sum(k => k.Value)).ToString("0.0") + " of 100");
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

        Ships(25);
        Exceptions();
        Lists();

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

        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
