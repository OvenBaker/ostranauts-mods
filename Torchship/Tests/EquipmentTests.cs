using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Ostranauts.Trading;

// Torchship 0.3.0: the stage A equipment: milestone 1 (tanks, designations, station fill marks, shop stock), milestone 2
// (the fittings and the pressure valve) and the L-pump of milestone 3.
// The game's own data files are read with the game's own loader (DataHandler.JsonToData), the parts are made from them
// by the mod's own code (Equipment.Make, from the built DLL), and the game's own Installables.Create then turns every job
// into actions, as it does at load. What is checked is what the game would get. Nothing here runs the game.
//   1 The forms: names, footprints, place rules, stats, marks, gas, every condition defined.
//   2 Safety: no stock job takes one of our tanks as its part; no job of ours takes a stock thing.
//   3 The jobs and the tests they use; the damage switches.
//   4 The game's own wiring of the jobs into actions.
//   5 Designation and station fill actions; the designation table round trip.
//   6 Shops: where sold, one line a size, the roll.
//   7 Pictures: every name the game will ask for is built in; the art manifest agrees on every footprint and size.
//   9 Fittings: forms, footprints and place rules, stats, marks, no gas, points, actions, conditions.
//  10 Fittings: safety (no stock test takes one; no stock consumer takes one for a vessel), jobs, damage, wiring.
//  11 The L-pump: two hands, two intakes, its power, its switches, Change Layout. The pressure valve.
//  12 Fittings in shops; every part's figures, for review.
//  13 Hoses: forms, place rules, marks, the path's conditions, jobs, damage, wiring, safety, pictures, shops, figures.
//  14 Coolers and radiators (stage B): forms, place rules, marks, points, power, jobs, safety, shops, figures; the ammonia.
//     The cooling sleeves (stage B) are in SleeveTests.cs and the nav console with two panels in ConsoleTests.cs, run between 13 and 14.
//  15 Regions: every kiosk station's region; making twice changes nothing.
internal static partial class EquipmentTests
{
    private static HashSet<string> stockActions;
    private static int passed, failed;
    private static Type equipment, prices;

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) { passed++; Console.WriteLine("  pass  " + name); }
        else { failed++; Console.WriteLine("  FAIL  " + name + (detail == null ? "" : ": " + detail)); }
    }

    internal static void Read<T>(string[] roots, string kind, Dictionary<string, T> into)
    {
        foreach (string root in roots)
        {
            string folder = Path.Combine(root, kind);
            if (!Directory.Exists(folder)) continue;
            foreach (string f in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                try { DataHandler.JsonToData(f, into); }
                catch (Exception e) { Console.WriteLine("  (could not read " + f + ": " + e.GetType().Name + ")"); }
            }
            return;
        }
    }

    internal static void Load(string[] roots)
    {
        DataHandler.dictCOs = new Dictionary<string, JsonCondOwner>();
        DataHandler.dictItemDefs = new Dictionary<string, JsonItemDef>();
        DataHandler.dictInstallables = new Dictionary<string, JsonInstallable>();
        DataHandler.dictInstallables2 = new Dictionary<string, JsonInstallable>();
        DataHandler.dictCTs = new Dictionary<string, CondTrigger>();
        DataHandler.dictLoot = new Dictionary<string, Loot>();
        DataHandler.dictInteractions = new Dictionary<string, JsonInteraction>();
        DataHandler.dictConds = new Dictionary<string, JsonCond>();
        DataHandler.dictGasRespires = new Dictionary<string, JsonGasRespire>();
        DataHandler.dictPowerInfo = new Dictionary<string, JsonPowerInfo>();
        DataHandler.dictLights = new Dictionary<string, JsonLight>();
        DataHandler.dictSlots = new Dictionary<string, JsonSlot>();
        DataHandler.dictSlotEffects = new Dictionary<string, JsonSlotEffects>();
        Read(roots, "condowners", DataHandler.dictCOs);
        Read(roots, "items", DataHandler.dictItemDefs);
        Read(roots, "installables", DataHandler.dictInstallables);
        Read(roots, "condtrigs", DataHandler.dictCTs);
        Read(roots, "loot", DataHandler.dictLoot);
        Read(roots, "interactions", DataHandler.dictInteractions);
        stockActions = new HashSet<string>(DataHandler.dictInteractions.Keys);
        Read(roots, "conditions", DataHandler.dictConds);
        Read(roots, "gasrespires", DataHandler.dictGasRespires);
        Read(roots, "powerinfos", DataHandler.dictPowerInfo);
        Read(roots, "lights", DataHandler.dictLights);
        // Control panels' settings, turned into tables as the game does (DataHandler.Init).
        Dictionary<string, JsonGUIPropMap> panels = new Dictionary<string, JsonGUIPropMap>();
        Read(roots, "guipropmaps", panels);
        DataHandler.dictGUIPropMaps = panels.Where(p => p.Value != null && p.Value.dictGUIPropMap != null).ToDictionary(p => p.Key, p => DataHandler.ConvertStringArrayToDict(p.Value.dictGUIPropMap));
        // The simple conditions (IsRTA, IsVesselO2 and the like), turned into conditions by the game's own step.
        Dictionary<string, JsonSimple> simple = new Dictionary<string, JsonSimple>();
        Read(roots, "conditions_simple", simple);
        typeof(DataHandler).GetMethod("ParseConditionsSimple", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { simple });
        // Each test takes copies of the tests it asks, as the game has them do before Torchship's step (DataHandler.AllPostLoadAsync).
        foreach (CondTrigger t in DataHandler.dictCTs.Values)
            if ((t.aTriggers ?? new string[0]).Concat(t.aTriggersForbid ?? new string[0]).All(n => DataHandler.dictCTs.ContainsKey(n))) t.PostInit();
    }

    /// <summary>
    /// What Ad Aspera, which Torchship requires, does to the same data before Torchship makes its parts: its own routine,
    /// from the built DLL beside Torchship's, with its setting on (as it comes), reweighs the stock gas vessels. Returns
    /// its table: item name to kilograms.
    /// </summary>
    internal static Dictionary<string, double> AdAspera(string torchship)
    {
        const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        adAspera = Assembly.LoadFrom(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(torchship)), "AdAspera.dll"));
        Type plugin = adAspera.GetType("AdAspera.Plugin", true), weights = adAspera.GetType("AdAspera.TankWeights", true);
        FieldInfo setting = plugin.GetField("TankWeights", any), log = plugin.GetField("Log", any);
        object on = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(setting.FieldType);
        setting.FieldType.GetField("_typedValue", any).SetValue(on, true);
        setting.SetValue(null, on);
        log.SetValue(null, Activator.CreateInstance(log.FieldType, "tests"));
        weights.GetMethod("Definitions", any).Invoke(null, null);
        return (Dictionary<string, double>)weights.GetField("Weights", any).GetValue(null);
    }
    private static Assembly adAspera;

    private static string Make(bool sell) { return (string)equipment.GetMethod("Make", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { sell }); }
    private static Dictionary<string, string> WornNormals(Assembly dll) { return Field<Dictionary<string, string>>(dll.GetType("Torchship.Equipment", true), "WornNormal"); }
    private static T Field<T>(Type t, string name) { return (T)t.GetField(name, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null); }

    private static string[] Conds(JsonCondOwner co) { return co == null || co.aStartingConds == null ? new string[0] : co.aStartingConds; }
    private static bool Has(JsonCondOwner co, string cond) { return Conds(co).Any(c => c.StartsWith(cond + "=", StringComparison.Ordinal)); }
    internal static double AmountIn(string[] lines, string cond) { return lines.Where(l => Head(l) == cond).Select(l => double.Parse(l.Substring(l.LastIndexOf((char)120) + 1), System.Globalization.CultureInfo.InvariantCulture)).DefaultIfEmpty(double.NaN).First(); }
    private static double Amount(JsonCondOwner co, string cond)
    {
        string line = Conds(co).FirstOrDefault(c => c.StartsWith(cond + "=", StringComparison.Ordinal));
        double v;
        return line != null && double.TryParse(line.Substring(line.LastIndexOf('x') + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : double.NaN;
    }
    /// <summary>The power law through the stock D2O Short Tank and 7x7 N2 tank, read from the data.</summary>
    private static double BulkCurve(double volume, string stat)
    {
        JsonCondOwner small = DataHandler.dictCOs["ItmCanisterLH03"], big = DataHandler.dictCOs["ItmCanisterN2Big"];
        double a = Amount(small, stat), v = Amount(small, "StatVolume");
        return a * Math.Pow(volume / v, Math.Log(Amount(big, stat) / a) / Math.Log(Amount(big, "StatVolume") / v));
    }
    private static string Head(string line) { int eq = line == null ? -1 : line.IndexOf('='); return eq >= 0 ? line.Substring(0, eq) : line; }
    /// <summary>
    /// The game reads its data without asking whether a field is there, so whatever stock parts always have, ours have too.
    /// (0.7.0 to 0.9.0 had no list of lights on a cooler, where stock parts have an empty one, and Item.SetData failed on each.)
    /// </summary>
    private static void NothingBlank()
    {
        Blank("picture definitions", DataHandler.dictItemDefs);
        Blank("parts", DataHandler.dictCOs);
        Blank("power definitions", DataHandler.dictPowerInfo);
        Blank("jobs", DataHandler.dictInstallables);
        Blank("actions", DataHandler.dictInteractions);
        Blank("tests", DataHandler.dictCTs);
        Blank("conditions", DataHandler.dictConds);
        Blank("lights", DataHandler.dictLights);
    }

    private static void Blank<T>(string what, Dictionary<string, T> all) where T : class
    {
        Func<string, bool> mine = k => Regex.IsMatch(k, "Ts[A-Z]");
        List<string> bad = new List<string>();
        int ours = all.Keys.Count(mine);
        foreach (PropertyInfo p in typeof(T).GetProperties().Where(p => p.CanRead && !p.PropertyType.IsValueType && p.GetIndexParameters().Length == 0))
        {
            Func<T, bool> blank = o => { object v = p.GetValue(o, null); return v == null || v is string[] && ((string[])v).Contains(null); };
            if (all.Where(e => !mine(e.Key)).Any(e => blank(e.Value))) continue;
            List<string> without = all.Where(e => mine(e.Key) && blank(e.Value)).Select(e => e.Key).ToList();
            if (without.Count > 0) bad.Add(p.Name + " on " + without.Count + ", such as " + without[0]);
        }
        Check("our " + ours + " " + what + " have everything that every stock one has", bad.Count == 0, Join(bad));
    }

    private static string Join(IEnumerable<string> s) { return s == null ? "(none)" : "[" + string.Join(", ", s.ToArray()) + "]"; }

    private static readonly Dictionary<string, List<string>> accepted = new Dictionary<string, List<string>>();
    /// <summary>Every kind of thing in the game that a test accepts, judged on what it starts with, as the game's own grids judge kinds.</summary>
    private static List<string> Accepted(string test)
    {
        List<string> got;
        if (accepted.TryGetValue(test, out got)) return got;
        CondTrigger ct = DataHandler.dictCTs[test];
        got = DataHandler.dictCOs.Where(kv => kv.Value != null && ct.TriggeredDataCO(new DataCO(kv.Value), false)).Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
        accepted[test] = got;
        return got;
    }

    /// <summary>Stage B's coolers, radiators, radiator pump, evaporator and ammonia canister.</summary>
    private static readonly Regex Coolant = new Regex("^ItmTs(Cooler|Radiator|RadPump|Evaporator|CanisterNH3)");

    private static int Main(string[] args)
    {
        if (args.Length < 3) { Console.WriteLine("usage: equipment-tests.exe <Torchship.dll> <StreamingAssets/data>[:<more data folders>] <ART-MANIFEST.json> [refuse]"); return 2; }
        Assembly dll = Assembly.LoadFrom(args[0]);
        equipment = dll.GetType("Torchship.Equipment", true);
        prices = dll.GetType("Torchship.RegionalPrices", true);
        string[] roots = args[1].Split(':');
        string manifest = Regex.Replace(File.ReadAllText(args[2]), @"\s+", " ");
        string[] forms = { "", "Loose", "Dmg", "DmgLoose" };
        string[] sizes = { "1x2", "2x2", "1x3", "3x5", "4x4" };
        int[][] feet = { new[] { 1, 2 }, new[] { 2, 2 }, new[] { 1, 3 }, new[] { 3, 5 }, new[] { 4, 4 } };
        double[] volumes = { 1.75, 3.9, 2.5, 12.4, 13.2 };
        string[] gases = { "O2", "N2", "CO2", "Gas" };
        string[] marks = { "IsVesselO2", "IsVesselN2", "IsVesselCO2", "IsTsVesselGas" };
        const string Stock = "ItmRTAN2";

        Load(roots);
        Dictionary<string, double> weights = AdAspera(args[0]);
        Console.WriteLine("Read " + DataHandler.dictCOs.Count + " kinds of thing, " + DataHandler.dictInstallables.Count + " jobs, " + DataHandler.dictCTs.Count + " tests, " + DataHandler.dictLoot.Count + " loot lists, "
            + DataHandler.dictInteractions.Count + " actions, " + DataHandler.dictConds.Count + " conditions from " + string.Join(", ", roots));
        var cos = DataHandler.dictCOs; var items = DataHandler.dictItemDefs; var jobs = DataHandler.dictInstallables; var cts = DataHandler.dictCTs; var loot = DataHandler.dictLoot; var ias = DataHandler.dictInteractions; var conds = DataHandler.dictConds;
        int stockJobs = jobs.Values.Count(j => j.strActionCO != null && forms.Any(f => j.strActionCO == Stock + f));
        HashSet<string> stockNames = new HashSet<string>(cos.Keys);
        var stockInputs = jobs.Values.Where(j => j.aInputs != null).SelectMany(j => j.aInputs.Select(i => new { Job = j.strName, Ct = Head(i) })).Where(x => x.Ct != null && cts.ContainsKey(x.Ct)).ToList();
        var canisterActs = new[] { "ItmCanister01", "ItmRTAO2", "ItmRTAN2", "ItmRTACO2" }.SelectMany(n => forms.Select(f => n + f)).Where(cos.ContainsKey).ToDictionary(n => n, n => Join(cos[n].aInteractions));
        int sellers = loot.Count(l => l.Key.EndsWith("Inv", StringComparison.Ordinal));

        Console.WriteLine("0. Ad Aspera, which the tanks' weights are set beside");
        var needs = dll.GetType("Torchship.Plugin", true).GetCustomAttributesData().Where(a => a.Constructor.DeclaringType.Name == "BepInDependency").ToList();
        string guid = (string)adAspera.GetType("AdAspera.Plugin", true).GetField("Guid").GetValue(null);
        string version = (string)adAspera.GetType("AdAspera.Plugin", true).GetField("Version").GetValue(null);
        // Any other it names is there to be loaded first if it is installed, and no more (2 = SoftDependency).
        Func<CustomAttributeData, bool> soft = a => a.ConstructorArguments[1].Value is int && (int)a.ConstructorArguments[1].Value == 2;
        Check("and names no other but Able Spacer, which it does without", needs.Where(soft).Select(a => (string)a.ConstructorArguments[0].Value).SequenceEqual(new[] { "com.badmojo.ostranauts.ablespacer" }));
        needs.RemoveAll(a => soft(a));
        Check("Torchship requires Ad Aspera by its own id (" + guid + "), 0.15.0 or later, and this one is " + version + ": BepInEx loads it first, and Torchship not at all without it",
            needs.Count == 1 && (string)needs[0].ConstructorArguments[0].Value == guid && needs[0].ConstructorArguments[1].Value as string == "0.15.0" && new Version(version) >= new Version("0.15.0"),
            string.Join("; ", needs.Select(a => a.ToString()).ToArray()));
        Check("its table names stock vessels only (" + weights.Count + "), every one weighed as it says, and none of ours",
            weights.Count > 0 && weights.All(w => !w.Key.StartsWith("ItmTs", StringComparison.Ordinal) && cos.ContainsKey(w.Key) && Amount(cos[w.Key], "StatMass") == w.Value),
            string.Join(", ", weights.Where(w => !cos.ContainsKey(w.Key) || Amount(cos[w.Key], "StatMass") != w.Value).Select(w => w.Key).ToArray()));

        // The weights ours are scaled from, held to Ad Aspera's own. Its 7x7 tank is built into the deck and is given 2.7 t
        // less than the vessel alone, for the deck framing; ours stand on the deck and are scaled from the vessel.
        Type model = dll.GetType("Torchship.TankModel", true);
        double vessel = (double)model.GetField("BulkMass", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        const double deckCredit = 2700;
        Check("our canister weight is its " + weights[Stock] + " kg", (double)model.GetField("CanisterMass", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null) == weights[Stock]);
        Check("our bulk vessel, " + vessel + " kg, less the deck framing's " + deckCredit + " is its " + weights["ItmCanisterN2Big"] + " kg for the 7x7 tank", vessel - deckCredit == weights["ItmCanisterN2Big"]);

        string[] roomTests = { "TIsCanister", "TIsRoomEngineering" };
        Func<string, List<string>> takes = t => cos.Where(kv => kv.Value != null && cts[t].TriggeredDataCO(new DataCO(kv.Value), false)).Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
        List<string>[] roomBefore = roomTests.Select(takes).ToArray();

        string[] counts = { cos.Count + " " + items.Count + " " + jobs.Count + " " + cts.Count + " " + loot.Count + " " + ias.Count + " " + conds.Count };
        string shops = string.Join(";", loot.Where(l => l.Key.EndsWith("Inv")).Select(l => l.Key + Join(l.Value.aLoots)).ToArray());
        bool refuse = args.Length > 3 && args[3] == "refuse";
        if (!refuse) { ConsoleBefore(); ElectrojetBefore(); }
        string why = Make(true);
        if (refuse)
        {
            // Older data (1.1.0.4) lacks parts of the stock canister the tanks are copied from: the mod must refuse
            // and leave the game's data exactly as it was, so the rest of Torchship runs.
            Console.WriteLine("Expecting the tanks to be refused on this data.");
            Check("the tanks are refused, with the reason: " + why, why != null);
            Check("nothing was added or changed: counts, shop lists, the canisters' actions",
                counts[0] == cos.Count + " " + items.Count + " " + jobs.Count + " " + cts.Count + " " + loot.Count + " " + ias.Count + " " + conds.Count
                && shops == string.Join(";", loot.Where(l => l.Key.EndsWith("Inv")).Select(l => l.Key + Join(l.Value.aLoots)).ToArray())
                && canisterActs.All(kv => kv.Value == Join(cos[kv.Key].aInteractions)));
            Check("station fill falls back to the game's own (no tanks made)", Field<int>(equipment, "Made") == 0);
            Check("and no fitting or L-pump was made", Field<int>(dll.GetType("Torchship.FittingParts", true), "Made") == 0);
            Check("and no hose was made", Field<int>(dll.GetType("Torchship.HoseParts", true), "Made") == 0);
            Check("and no cooler or radiator was made", Field<int>(dll.GetType("Torchship.CoolantParts", true), "Made") == 0);
            Check("and no rail reactor was made", Field<int>(dll.GetType("Torchship.RailParts", true), "Made") == 0 && !cos.Keys.Any(k => k.StartsWith("ItmTsRail", StringComparison.Ordinal)));
            Check("and no ring reactor was made", Field<int>(dll.GetType("Torchship.RingParts", true), "Made") == 0 && !cos.Keys.Any(k => k.StartsWith("ItmTsRing", StringComparison.Ordinal)));
            Check("and no nav console was made", Field<int>(dll.GetType("Torchship.ConsoleParts", true), "Made") == 0 && !cos.Keys.Any(k => k.StartsWith("ItmTsStationNav", StringComparison.Ordinal)));
            return Finish();
        }
        ConsoleAfter();
        Check("the mod makes the tanks from the stock data", why == null, why);
        if (why != null) return Finish();
        List<string> ours = cos.Keys.Where(k => k.StartsWith("ItmTsTank", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList();
        HashSet<string> ourSet = new HashSet<string>(ours);
        List<string> allOurs = cos.Keys.Where(k => k.StartsWith("ItmTs", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList();
        NothingBlank();
        List<string> fitOurs = allOurs.Where(k => !ourSet.Contains(k) && !k.StartsWith("ItmTsHose", StringComparison.Ordinal) && !k.StartsWith("ItmTsSleeve", StringComparison.Ordinal) && !k.StartsWith("ItmTsStationNav", StringComparison.Ordinal) && !Coolant.IsMatch(k) && !k.StartsWith("ItmTsPeroxide", StringComparison.Ordinal) && !k.StartsWith("ItmTsScoop", StringComparison.Ordinal) && !k.StartsWith("ItmTsRail", StringComparison.Ordinal) && !k.StartsWith("ItmTsRing", StringComparison.Ordinal) && !k.StartsWith(DeuteriumTank, StringComparison.Ordinal) && !JetPart(k) && !Extractor(k)).ToList();
        List<string> coolOurs = allOurs.Where(k => Coolant.IsMatch(k)).ToList();
        List<string> hoseOurs = allOurs.Where(k => k.StartsWith("ItmTsHose", StringComparison.Ordinal)).ToList();

        Console.WriteLine("1. The forms");
        Check("80 forms: five sizes, four designations, four forms each", ours.Count == 80, ours.Count.ToString());
        for (int si = 0; si < sizes.Length; si++)
            for (int gi = 0; gi < gases.Length; gi++)
                foreach (string f in forms)
                {
                    string n = "ItmTs" + "Tank" + sizes[si] + gases[gi] + f;
                    JsonCondOwner co; JsonItemDef it;
                    if (!cos.TryGetValue(n, out co) || !items.TryGetValue(n, out it)) { Check(n + " exists with its picture definition", false); continue; }
                    JsonCondOwner like = cos[Stock + f]; JsonItemDef likeIt = items[like.strItemDef];
                    int w = feet[si][0], h = feet[si][1];
                    bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg");
                    bool foot = it.nCols == w && it.aSocketAdds.Length == w * h && it.aSocketAdds.All(a => a == likeIt.aSocketAdds[0])
                        && it.aSocketReqs.Length == (w + 2) * (h + 2) && it.aSocketForbids.Length == (w + 2) * (h + 2)
                        && it.aSocketReqs.Count(r => r == likeIt.aSocketReqs[4]) == (likeIt.aSocketReqs[4] == "Blank" ? (w + 2) * (h + 2) : w * h)
                        && it.aSocketForbids.Count(r => r == likeIt.aSocketForbids[4]) == w * h;
                    bool place = loose ? it.aSocketAdds[0] == "TILItemAdds" && it.aSocketForbids.Contains("TILItemForbids") : it.aSocketAdds[0] == "TILFixtureAdds" && it.aSocketReqs.Contains("TILFloor") && it.aSocketForbids.Contains("TILObstruction");
                    // The 4x4 lies wholly under the deck: its own lists, checked in ScoopChecks; loose it is as the others.
                    bool sunk = sizes[si] == "4x4" && !loose;
                    if (sunk) foot = place = it.nCols == 4 && it.aSocketAdds.Length == 16 && it.aSocketAdds.All(t => t == "TILSubfloorAdds");
                    Check(n + ": " + w + "x" + h + " footprint and " + (sunk ? "the stock 7x7's walkable ring rules on every tile" : "the canister's place rules"), foot && place, Join(it.aSocketReqs) + " " + Join(it.aSocketForbids));
                    bool marked = Has(co, "IsTsTank") && Has(co, "IsTsTank" + sizes[si]) && Has(co, marks[gi]) && !Has(co, "IsRTA") && !Has(co, "IsVessel01") && !Has(co, "IsOversized")
                        && marks.Where((m, i) => i != gi).All(m => !Has(co, m)) && Has(co, "IsDamaged") == dmg && Has(co, "IsInstalled") == !loose && Has(co, "IsCumbersome") == loose && Has(co, "IsAirtight");
                    Check(n + ": marked as ours, its size and its designation, not as the stock canister", marked, Join(Conds(co)));
                    double scale = volumes[si] / 0.787;
                    // Its figures are its family's: the canister's scaled, or on the stock bulk tanks' curve.
                    bool bulk = sizes[si] == "2x2" || sizes[si] == "3x5" || sizes[si] == "4x4";
                    double price = bulk ? BulkCurve(volumes[si], "StatBasePrice") : 410 * scale, work = bulk ? BulkCurve(volumes[si], "StatInstallProgressMax") / 150 : Math.Sqrt(scale);
                    bool stats = Amount(co, "StatVolume") == volumes[si] && Amount(co, "StatGasPressureMax") == 41400
                        && Amount(co, "StatMass") == Math.Round(bulk ? vessel * volumes[si] / 40.4 - (sizes[si] == "4x4" ? 16 * (6700.0 - 4000.0) / 49.0 : 0.0) : weights[Stock] * scale)
                        && Amount(co, "StatBasePrice") == Math.Round(dmg ? price * 53 / 410 : price)
                        && new[] { "StatInstallProgressMax", "StatUninstallProgressMax", "StatRepairProgressMax" }.All(j => Amount(co, j) == Math.Round(Amount(like, j) * work))
                        && Amount(co, "StatDamageMax") == Math.Round(bulk ? BulkCurve(volumes[si], "StatDamageMax") : 4 * Math.Sqrt(scale));
                    Check(n + ": " + volumes[si] + " m3 at 41.4 MPa; mass, price, work and toughness from the stock " + (bulk ? "bulk tanks" : "canister"), stats,
                        string.Join(" ", new[] { "StatVolume", "StatMass", "StatBasePrice", "StatInstallProgressMax", "StatRepairProgressMax", "StatDamageMax" }.Select(s => Amount(co, s).ToString(CultureInfo.InvariantCulture)).ToArray()));
                    var gasLines = Conds(co).Where(c => c.StartsWith("StatGasMol")).ToList();
                    string g = gases[gi] == "Gas" ? "O2" : gases[gi];
                    double want = gases[gi] == "Gas" ? 0.0001 : dmg ? 0.01 : loose ? 0.001 : gases[gi] == "CO2" ? 0.01 : Math.Round(13373 * scale, 1);
                    Check(n + ": starts with " + want + " mol of " + g + " and no other gas", gasLines.Count == 1 && Head(gasLines[0]) == "StatGasMol" + g && Math.Abs(Amount(co, "StatGasMol" + g) - want) < 1e-6, Join(gasLines));
                    var undefined = Conds(co).Select(Head).Where(c => !conds.ContainsKey(c)).ToList();
                    Check(n + ": every condition it starts with is defined (the game drops any that is not)", undefined.Count == 0, Join(undefined));
                    Check(n + ": named " + co.strNameFriendly, co.strNameFriendly.StartsWith(gases[gi] + " ") && co.strNameFriendly.Contains(sizes[si]) && co.strNameShort != null && !string.IsNullOrEmpty(co.strDesc));
                    Check(n + ": the stock canister's drag, points and update commands, retargeted",
                        Join(co.mapSlotEffects) == Join(like.mapSlotEffects) && Join(co.mapPoints) == Join(like.mapPoints)
                        && Join(co.aUpdateCommands) == Join((like.aUpdateCommands ?? new string[0]).Select(c => c.Replace("RTAN2", "TsTank" + sizes[si] + gases[gi]))));
                }
        Console.WriteLine("      figures, as made (for review): size, m3, MPa, kg, $, $ damaged, mol full (fitted O2/N2), install/uninstall/repair work, toughness");
        foreach (string row in new[] { Stock }.Concat(sizes.Select(z => "ItmTsTank" + z + "N2")))
        {
            JsonCondOwner f = cos[row], d = cos[row + "Dmg"];
            Console.WriteLine("      " + row + ": " + string.Join(" / ", new[] { Amount(f, "StatVolume"), Amount(f, "StatGasPressureMax") / 1000, Amount(f, "StatMass"), Amount(f, "StatBasePrice"), Amount(d, "StatBasePrice"),
                Amount(f, "StatGasMolN2"), Amount(f, "StatInstallProgressMax"), Amount(f, "StatUninstallProgressMax"), Amount(f, "StatRepairProgressMax"), Amount(f, "StatDamageMax") }.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)).ToArray()));
        }
        Check("the station-fill mark is saved with a vessel and carried through every switch (bPersists)", conds["IsTsFillMarked"].bPersists);
        Check("the gas itself is carried through every switch (StatGasMol*, StatGasTemp persist in the game's data)",
            new[] { "StatGasMolO2", "StatGasMolN2", "StatGasMolCO2", "StatGasTemp" }.All(c => conds.ContainsKey(c) && conds[c].bPersists));
        Check("designation marks are not carried (they come from the new form)", marks.All(m => conds.ContainsKey(m) && !conds[m].bPersists));

        Console.WriteLine("2. Safety: stock jobs and ours keep to their own");
        var taken = stockInputs.Select(x => new { x.Job, x.Ct, Ours = Accepted(x.Ct).Where(ourSet.Contains).ToList() }).Where(x => x.Ours.Count > 0).ToList();
        Check("no stock job's part test (" + stockInputs.Select(x => x.Ct).Distinct().Count() + " tests) takes any of our tanks", taken.Count == 0,
            string.Join("; ", taken.Take(5).Select(x => x.Job + " " + x.Ct + " " + Join(x.Ours.Take(3))).ToArray()));
        foreach (string t in cts.Keys.Where(k => k.Contains("TsTank")).OrderBy(k => k, StringComparer.Ordinal).ToList())
        {
            List<string> acc = Accepted(t);
            string fam = Regex.Match(t, @"TsTank\d+x\d+(O2|N2|CO2|Gas)").Value;
            Check(t + " accepts only " + fam + " forms " + Join(acc), acc.Count > 0 && acc.All(n => n.StartsWith("Itm" + fam, StringComparison.Ordinal) && n.Length - ("Itm" + fam).Length <= 8 && forms.Contains(n.Substring(("Itm" + fam).Length))));
        }
        // Rooms: a fitted tank of ours counts as a canister for a room's name and value.
        List<string> sound = ours.Where(n => !n.EndsWith("Loose", StringComparison.Ordinal) && !n.EndsWith("Dmg", StringComparison.Ordinal)).ToList();
        for (int i = 0; i < roomTests.Length; i++)
        {
            List<string> now = takes(roomTests[i]);
            foreach (string both in new[] { "ItmTsPeroxideIntake|ItmRCSDistro02", "ItmTsHeaterCompressore|ItmRCSDistro02", "ItmTsHeaterOrochi|ItmRCSDistro01" })         // each counts for a room wherever the stock intake it is copied from does
            {
                string intake = both.Split('|')[0], like = both.Split('|')[1];
                Check("rooms: " + roomTests[i] + " takes " + intake + " where it takes " + like, now.Where(n => n.StartsWith(intake, StringComparison.Ordinal)).Select(n => n.Substring(intake.Length)).SequenceEqual(now.Where(n => n.StartsWith(like, StringComparison.Ordinal)).Select(n => n.Substring(like.Length))));
                now.RemoveAll(n => n.StartsWith(intake, StringComparison.Ordinal));
            }
            Check("rooms: " + roomTests[i] + " takes all " + sound.Count + " fitted tanks of ours, none loose or damaged", sound.Count == 20 && now.Where(n => n.StartsWith("ItmTs", StringComparison.Ordinal)).SequenceEqual(sound), Join(now.Where(n => n.StartsWith("ItmTs", StringComparison.Ordinal)).Except(sound)));
            Check("  and the same stock things as before (" + roomBefore[i].Count + ")", roomBefore[i].Count > 0 && now.Where(n => !n.StartsWith("ItmTs", StringComparison.Ordinal)).SequenceEqual(roomBefore[i]));
        }
        List<string> readers = roots.SelectMany(r => Directory.GetDirectories(r)).Where(d => Path.GetFileName(d) != "ships")
            .SelectMany(d => Directory.GetFiles(d, "*.json", SearchOption.AllDirectories).SelectMany(f => Regex.Matches(File.ReadAllText(f), "\"TIsCanister[\"=|]").Cast<Match>().Select(m => Path.GetFileName(d)))).ToList();
        Check("  nothing in the game's data reads TIsCanister but the room kinds and TIsRoomEngineering", readers.Count(r => r == "condtrigs") == 2 && readers.All(r => r == "condtrigs" || r == "rooms")
            && cts.Where(kv => kv.Value.aTriggers.Concat(kv.Value.aTriggersForbid).Contains("TIsCanister")).Select(kv => kv.Key).SequenceEqual(new[] { "TIsRoomEngineering" }), string.Join(", ", readers.Distinct().ToArray()));
        Check("the kiosk's N2 row test (TIsValidRCSTankInstalled) takes our installed N2 tanks, as it takes stock ones",
            sizes.All(s => Accepted("TIsValidRCSTankInstalled").Contains("ItmTsTank" + s + "N2")) && !Accepted("TIsValidRCSTankInstalled").Any(n => ourSet.Contains(n) && !n.Contains("N2")));
        Check("the RCS intake test (TIsRCSValidInput) and the air pump's input test (TIsAirtightShipCan) take every tank of ours", ours.All(n => Accepted("TIsRCSValidInput").Contains(n) && Accepted("TIsAirtightShipCan").Contains(n)));
        Check("the game's own O2 canister test (TIsRTAO2Installed) takes none of ours (so station fill lists ours itself)", !Accepted("TIsRTAO2Installed").Any(ourSet.Contains));

        Console.WriteLine("3. The jobs, their tests and the damage switches");
        for (int si = 0; si < sizes.Length; si++)
            for (int gi = 0; gi < gases.Length; gi++)
            {
                string fam = "TsTank" + sizes[si] + gases[gi], name = "Itm" + fam;
                var mine = jobs.Values.Where(j => j.strActionCO != null && j.strActionCO.StartsWith(name, StringComparison.Ordinal) && forms.Contains(j.strActionCO.Substring(name.Length))).ToList();
                var missing = new List<string>();
                foreach (JsonInstallable job in mine)
                {
                    foreach (string co in new[] { job.strActionCO, job.strStartInstall }.Concat(job.aLootCOs ?? new string[0])) if (co != null && !cos.ContainsKey(co)) missing.Add(co);
                    foreach (string ct in new[] { job.CTThem, job.CTUs, job.CTAllowUs }.Concat((job.aInputs ?? new string[0]).Select(Head)).Concat(job.aToolCTsUse ?? new string[0])) if (ct != null && !cts.ContainsKey(ct)) missing.Add(ct);
                    foreach (string l in new[] { job.strAllowLootCTsUs, job.strAllowLootCTsThem }) if (l != null && !loot.ContainsKey(l)) missing.Add(l);
                    if (!ias.ContainsKey(job.strInteractionTemplate)) missing.Add(job.strInteractionTemplate);
                    if ((job.aLootCOs ?? new string[0]).Concat(new[] { job.strStartInstall }).Any(n => n != null && n.StartsWith(Stock, StringComparison.Ordinal))) missing.Add("gives a stock canister");
                }
                Check(fam + ": the canister's " + stockJobs + " jobs, every name they use existing, none giving a stock canister", mine.Count == stockJobs && missing.Count == 0, mine.Count + " " + Join(missing));
                JsonInstallable install = jobs.ContainsKey(fam + "Install") ? jobs[fam + "Install"] : null, uninstall = jobs.ContainsKey(fam + "Uninstall") ? jobs[fam + "Uninstall"] : null;
                Check(fam + ": install takes the loose tank and gives the fitted one; uninstall the reverse",
                    install != null && uninstall != null && install.strActionCO == name + "Loose" && install.strStartInstall == name && Join(install.aLootCOs) == "[" + name + "]"
                    && Join(install.aInputs) == "[TIs" + fam + "Uninstalled=1.0x1]" && Join(uninstall.aLootCOs) == "[" + name + "Loose]");
                foreach (string f in new[] { "", "Loose" })
                {
                    string cmd = cos[name + f].aUpdateCommands.FirstOrDefault(c => c.StartsWith("Destructable,"));
                    string dl = cmd == null ? null : cmd.Split(',')[2];
                    string ms = dl != null && loot.ContainsKey(dl) ? Head(loot[dl].aCOs[0]) : null;
                    string to = ms != null && ias.ContainsKey(ms) ? ias[ms].objLootModeSwitch : null;
                    Check(name + f + ": worn out, it becomes " + name + "Dmg" + f, to != null && loot.ContainsKey(to) && Join(loot[to].aCOs) == "[" + name + "Dmg" + f + "=1.0x1]", dl + " " + ms + " " + to);
                }
                Check(fam + ": every form has a list of its own (for shops and the spawn console)", forms.All(f => loot.ContainsKey(name + f) && Join(loot[name + f].aCOs) == "[" + name + f + "=1.0x1]"));
            }

        Console.WriteLine("4. The game's own wiring (Installables.Create over every job)");
        foreach (JsonInstallable ji in jobs.Values.ToList()) Installables.Create(ji);
        foreach (string s in sizes)
        {
            string n = "ItmTsTank" + s + "N2";
            Check(n + ": fitted offers Uninstall, loose offers Install, damaged can be repaired", cos[n].GetJobActions("uninstall").Contains("ACTTsTank" + s + "N2Uninstall")
                && cos[n + "Loose"].aInteractions.Contains("ACTTsTank" + s + "N2Install") && cos[n + "Dmg"].GetJobActions("repair").Count > 0 && cos[n + "DmgLoose"].GetJobActions("repair").Count > 0, Join(cos[n + "Loose"].aInteractions));
        }
        Check("the stock N2 canister's jobs are its own still", cos[Stock].GetJobActions("uninstall").Contains("ACTRTAN2Uninstall") && !cos[Stock].GetJobActions("uninstall").Any(a => a.Contains("TsTank")));

        Console.WriteLine("5. Designation and station fill");
        string[] actions = { "ACTTsFillMark", "ACTTsFillUnmark", "ACTTsDesignateO2", "ACTTsDesignateN2", "ACTTsDesignateCO2", "ACTTsDesignateGas" };
        Check("the six actions exist, each walking up to the vessel and opening nothing", actions.All(a => ias.ContainsKey(a) && ias[a].aInverse.Length == 0 && ias[a].strTargetPoint == ias["GUISensor"].strTargetPoint && ias[a].CTTestThem != null && cts.ContainsKey(ias[a].CTTestThem)));
        Check("Mark asks for an undamaged airtight vessel not yet marked; Unmark for a marked one",
            Join(cts["TIsTsFillMarkable"].aReqs) == "[IsAirtight]" && cts["TIsTsFillMarkable"].aForbids.Contains("IsTsFillMarked") && cts["TIsTsFillMarkable"].aForbids.Contains("IsDamaged") && Join(cts["TIsTsFillMarked"].aReqs) == "[IsTsFillMarked]");
        var kinds = Field<System.Collections.IDictionary>(equipment, "Kinds");
        var defs = Field<Dictionary<string, string>>(equipment, "Defs");
        List<string> designatable = ours.Where(n => !n.Contains("Dmg")).Concat(new[] { "ItmCanister01", "ItmRTAO2", "ItmRTAN2", "ItmRTACO2" }.SelectMany(n => new[] { n, n + "Loose" })).ToList();
        bool offered = true, round = true; var bad = new List<string>();
        foreach (string n in designatable)
        {
            int gi = Array.FindIndex(gases, gg => n.EndsWith(gg) || n.EndsWith(gg + "Loose") || (gg == "Gas" && n.StartsWith("ItmCanister01")) || n.StartsWith("ItmRTA" + gg));
            string desig = n.StartsWith("ItmCanister01") ? "Gas" : n.StartsWith("ItmRTA") ? Regex.Match(n, "^ItmRTA(O2|N2|CO2)").Groups[1].Value : Regex.Match(n, @"^ItmTsTank\d+x\d+(O2|N2|CO2|Gas)").Groups[1].Value;
            string[] acts = cos[n].aInteractions;
            bool sold = desig == "O2" || desig == "N2";
            bool ok = gases.All(gg => acts.Contains("ACTTsDesignate" + gg) == (gg != desig)) && acts.Contains("ACTTsFillMark") == sold && acts.Contains("ACTTsFillUnmark");
            if (!ok) { offered = false; bad.Add(n + " " + Join(acts)); }
            if (!kinds.Contains(n)) { round = false; bad.Add(n + " has no kind"); continue; }
            string form = n.EndsWith("Loose") ? "Loose" : "";
            foreach (string gg in gases)
            {
                string group = n.StartsWith("ItmTs") ? Regex.Match(n, @"^Itm(TsTank\d+x\d+)").Groups[1].Value : "Canister";
                string target;
                if (!defs.TryGetValue(group + "|" + form + "|" + gg, out target) || !cos.ContainsKey(target) || target.EndsWith("Loose") != (form == "Loose") || target.Contains("Dmg")) { round = false; bad.Add(n + " to " + gg); }
                else if (n.StartsWith("ItmTs") && !target.StartsWith("ItmTs" + group.Substring(2))) { round = false; bad.Add(n + " to " + gg + " gives " + target); }
            }
        }
        Check("every undamaged canister and tank (" + designatable.Count + ") offers the other three designations, and Mark only for O2 and N2", offered, string.Join("; ", bad.Take(4).ToArray()));
        Check("each designation leads to the same size and form, designated as asked, never to a damaged form", round, string.Join("; ", bad.Take(4).ToArray()));
        Check("damaged forms offer no designation or mark (only Unmark)", ours.Where(n => n.Contains("Dmg")).All(n => !cos[n].aInteractions.Any(a => a.StartsWith("ACTTsDesignate") || a == "ACTTsFillMark") && cos[n].aInteractions.Contains("ACTTsFillUnmark"))
            && canisterActs.Keys.Where(n => n.Contains("Dmg")).All(n => !cos[n].aInteractions.Any(a => a.StartsWith("ACTTs") && a != "ACTTsReliefRemove")));
        Check("the stock canisters keep their own actions too", new[] { "ItmRTAN2Loose", "ItmCanister01Loose" }.All(n => cos[n].aInteractions.Contains("DropItem") && cos[n].aInteractions.Contains("PickupItem")));

        Console.WriteLine("6. Shops");
        var selling = loot.Where(l => l.Key.EndsWith("Inv", StringComparison.Ordinal) && (l.Value.aLoots ?? new string[0]).Any(x => x.Contains("ItmTsTank"))).ToList();
        var smallShops = loot.Where(l => l.Key.EndsWith("Inv", StringComparison.Ordinal) && (l.Value.aLoots ?? new string[0]).Concat(l.Value.aCOs ?? new string[0]).Any(x => x.StartsWith("ItmRTAN2Loose=") || x.StartsWith("ItmRTAO2Loose="))).Select(l => l.Key).ToList();
        var bigShops = loot.Where(l => l.Key.EndsWith("Inv", StringComparison.Ordinal) && (l.Value.aLoots ?? new string[0]).Concat(l.Value.aCOs ?? new string[0]).Any(x => x.StartsWith("ItmCanisterN2BigLooseEmpty=") || x.StartsWith("ItmCanisterN2BigLoose="))).Select(l => l.Key).ToList();
        Console.WriteLine("      sold by " + selling.Count + " of " + sellers + " traders' lists: " + string.Join(", ", selling.Select(l => l.Key).Take(40).ToArray()));
        Check("every list that sells a loose O2 or N2 canister sells the 1x2 and 1x3", smallShops.Count > 0 && smallShops.All(k => loot[k].aLoots.Any(x => x.StartsWith("ItmTsTank1x2N2Loose=")) && loot[k].aLoots.Any(x => x.StartsWith("ItmTsTank1x3N2Loose="))), Join(smallShops));
        Check("every list that sells the big N2 tank sells the 2x2 and 3x5", bigShops.Count > 0 && bigShops.All(k => loot[k].aLoots.Any(x => x.StartsWith("ItmTsTank2x2N2Loose=")) && loot[k].aLoots.Any(x => x.StartsWith("ItmTsTank3x5N2Loose="))), Join(bigShops));
        bool lines = true;
        foreach (var l in selling)
            foreach (string line in l.Value.aLoots.Where(x => x.Contains("ItmTsTank")))
            {
                double total = 0; bool known = true;
                foreach (string pick in line.Split('|'))
                {
                    known &= loot.ContainsKey(Head(pick)) && Head(pick).EndsWith("Loose");
                    string c = pick.Substring(pick.IndexOf('=') + 1); total += double.Parse(c.Substring(0, c.IndexOf('x')), CultureInfo.InvariantCulture);
                }
                // One roll a line: the chances must not add past 1, or the later picks could never come up.
                if (!known || total > 1.0 + 1e-9 || line.Split('|').Any(p => p.Contains("Ts") != line.Split('|')[0].Contains("Ts"))) { lines = false; Console.WriteLine("      bad line in " + l.Key + ": " + line); }
            }
        Check("each size on a line of its own, naming loose tanks by their lists, chances adding to no more than 1", lines);
        FieldInfo parsed = typeof(Loot).GetField("aOtherLootUnits", BindingFlags.Instance | BindingFlags.NonPublic);
        Check("the game parses the new lines (the list was re-assigned, so its setter ran)", selling.All(l => ((List<List<LootUnit>>)parsed.GetValue(l.Value)).Any(u => u.Any(x => x.strName.StartsWith("ItmTsTank")))));

        Console.WriteLine("7. Pictures");
        // Every picture any of our definitions names (tanks, fittings, the valve, the L-pump), with the footprint of the
        // definition that names it.
        var asked = new Dictionary<string, int[]>();
        foreach (string n in allOurs.Where(n => n != "ItmTsCanisterNH3Loose" && n != "ItmTsRingManual"))      // those are the stock canister and book, in their own pictures; and the nav console has the stock one's until it has its own (ConsoleTests.cs)
        {
            JsonItemDef it = items[cos[n].strItemDef];
            int w = it.nCols, h = it.aSocketAdds.Length / Math.Max(1, it.nCols);
            if (n.StartsWith(DeuteriumTank, StringComparison.Ordinal)) w = h = 3;       // only its head shows, as the stock tank's does
            foreach (string p in new[] { it.strImg, it.strImgNorm, it.strImgDamaged, cos[n].strPortraitImg }) if (!string.IsNullOrEmpty(p) && !p.StartsWith("ItmStationNav01", StringComparison.Ordinal)) asked[p] = new[] { w, h };
        }
        foreach (string n in allOurs)       // the glow a light of ours lays over a part
            foreach (string l in items[cos[n].strItemDef].aLights ?? new string[0])
                if (l.StartsWith("Ts", StringComparison.Ordinal)) asked[DataHandler.dictLights[l].strImg] = new[] { items[cos[n].strItemDef].nCols, items[cos[n].strItemDef].aSocketAdds.Length / items[cos[n].strItemDef].nCols };
        foreach (KeyValuePair<string, string> n in WornNormals(dll))        // the normal a part gets when more than half worn
            asked[n.Value] = n.Key.StartsWith(DeuteriumTank, StringComparison.Ordinal) ? new[] { 3, 3 } : new[] { items[n.Key].nCols, items[n.Key].aSocketAdds.Length / items[n.Key].nCols };
        string[] built = dll.GetManifestResourceNames().Where(r => r.StartsWith("ItmTs") || r.StartsWith("ItmLitTs")).OrderBy(r => r, StringComparer.Ordinal).ToArray();
        var builtSet = new HashSet<string>(built.Select(r => r.EndsWith(".png") ? r.Substring(0, r.Length - 4) : r));
        // A hose's coil in its colour is made at load from the grey coil (HoseModel.Untint names the file): that file is what must be built in.
        MethodInfo untint = dll.GetType("Torchship.HoseModel", true).GetMethod("Untint", BindingFlags.Static | BindingFlags.NonPublic);
        Func<string, string> fileOf = p => { object[] a = { p, null, null, null }; return (bool)untint.Invoke(null, a) ? (string)a[1] : p; };
        var tinted = asked.Keys.Where(p => fileOf(p) != p).OrderBy(p => p, StringComparer.Ordinal).ToList();
        var unanswered = asked.Keys.Where(p => !p.StartsWith("ItmTs") && !p.StartsWith("ItmLitTs") || !builtSet.Contains(fileOf(p))).OrderBy(p => p, StringComparer.Ordinal).ToList();
        Check("every picture the game will ask for (" + asked.Count + ", " + tinted.Count + " of them hose coils tinted at load) is ours and built into the DLL from res/: nothing is stretched from stock", unanswered.Count == 0, Join(unanswered.Take(5)));
        Check("the mod has no stock stand-ins left", equipment.GetField("StandIn", BindingFlags.Static | BindingFlags.NonPublic) == null);
        var entries = Regex.Matches(manifest, "\"file\": \"(?<f>[^\"]+)\"[^}]*?\"footprint_tiles\": \\[ ?(?<w>\\d+), (?<h>\\d+) ?\\], \"pixels\": \\[ ?(?<pw>\\d+), (?<ph>\\d+) ?\\]")
            .Cast<Match>().ToDictionary(m => m.Groups["f"].Value, m => new[] { int.Parse(m.Groups["w"].Value), int.Parse(m.Groups["h"].Value), int.Parse(m.Groups["pw"].Value), int.Parse(m.Groups["ph"].Value) });
        var offManifest = new List<string>();
        foreach (var p in asked)
        {
            int[] e;
            if (!entries.TryGetValue(fileOf(p.Key), out e) || e[0] != p.Value[0] || e[1] != p.Value[1] || e[2] != 16 * p.Value[0] || e[3] != 16 * p.Value[1]) offManifest.Add(p.Key + " " + p.Value[0] + "x" + p.Value[1]);
        }
        Check("the art manifest lists every one, at the footprint of the part that shows it and 16 pixels a tile", offManifest.Count == 0, Join(offManifest.Take(5)));
        var misfit = new List<string>();
        int drawn = 0;
        foreach (string r in built)
        {
            using (Stream st = dll.GetManifestResourceStream(r))
            {
                byte[] head = new byte[24]; st.Read(head, 0, 24);
                int pw = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19], ph = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
                string n = r.EndsWith(".png") ? r.Substring(0, r.Length - 4) : r;
                int[] e;
                if (!entries.TryGetValue(n, out e) || e[2] != pw || e[3] != ph) misfit.Add(r + " " + pw + "x" + ph);
                if (asked.ContainsKey(n) || tinted.Any(a => fileOf(a) == n)) drawn++;
            }
        }
        // Pictures for later parts (hoses) and optional overlays may be built in before anything shows them: the manifest is the check for those.
        Check("pictures built into the DLL (" + built.Length + ") are all in the art manifest, at the size it gives", built.Length > 0 && misfit.Count == 0, Join(misfit.Take(5)));
        string[] hosePieces = { "ItmTsHoseStraight", "ItmTsHoseStraightn", "ItmTsHoseCorner", "ItmTsHoseCornern", "ItmTsHoseStub", "ItmTsHoseStubn", "ItmTsHoseEndBand" };
        Console.WriteLine("      drawn: " + drawn + " built-in pictures are what our parts ask for (hose coils through their tint); " + hosePieces.Length + " more are the pieces a laid hose is drawn with; built in but shown by nothing yet: "
            + Join(builtSet.Where(b => !asked.ContainsKey(b) && !tinted.Any(a => fileOf(a) == b) && !hosePieces.Contains(b)).OrderBy(b => b, StringComparer.Ordinal)));

        // ------------------------------------------------------------ milestone 2: the fittings; milestone 3: the L-pump
        Type fp = dll.GetType("Torchship.FittingParts", true), partsT = dll.GetType("Torchship.Parts", true);
        Func<object, string, double> fig = (o, n) => Convert.ToDouble(o.GetType().GetField(n, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(o), CultureInfo.InvariantCulture);
        Func<string, object> part = n => partsT.GetField(n, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        Func<string, HashSet<string>> tileConds = l => new HashSet<string>(loot.ContainsKey(l) ? (loot[l].aCOs ?? new string[0]).Select(Head) : new string[0]);
        Func<string, int, int, int[]> tileOf = (pt, w, h) =>
        {
            string[] f = pt.Split(',');
            double x = double.Parse(f[1], CultureInfo.InvariantCulture) / 16.0, y = double.Parse(f[2], CultureInfo.InvariantCulture) / 16.0;
            return new[] { (int)Math.Round(x + (w - 1) / 2.0), (int)Math.Round((h - 1) / 2.0 - y) };
        };
        Func<JsonCondOwner, string, string> point = (co, n) => (co.mapPoints ?? new string[0]).FirstOrDefault(p => p.StartsWith(n + ",", StringComparison.Ordinal));
        // What each fitting is: size, taps, how it sits, and where its ends are (a tile is 16 units; +y is north).
        var fkinds = new[]
        {
            new { Key = "CouplerCross", W = 1, H = 1, Taps = 3, Head = false, Vent = false, Pts = "[use,0,0, TsOutlet,0,0, TsPort1,-16,0, TsPort2,0,16, TsPort3,16,0]" },
            new { Key = "CouplerBar", W = 3, H = 1, Taps = 3, Head = false, Vent = false, Pts = "[use,0,0, TsOutlet,0,0, TsPort1,-16,16, TsPort2,0,16, TsPort3,16,16]" },
            new { Key = "PriorityCross", W = 1, H = 1, Taps = 0, Head = false, Vent = false, Pts = "[use,0,0, TsOutlet,0,0, TsPort1,-16,0, TsPort2,0,16, TsPort3,16,0]" },
            new { Key = "PriorityBar", W = 3, H = 1, Taps = 0, Head = false, Vent = false, Pts = "[use,0,0, TsOutlet,0,0, TsPort1,-16,16, TsPort2,0,16, TsPort3,16,16]" },
            new { Key = "Splitter", W = 1, H = 1, Taps = 2, Head = true, Vent = false, Pts = "[use,0,0, TsSource,0,0, TsOut1,16,0, TsOut2,0,-16]" },
            new { Key = "SwitchConn", W = 1, H = 1, Taps = 0, Head = false, Vent = false, Pts = "[use,0,0, TsOutlet,0,0, TsPort1,-16,0, TsPort2,16,0]" },
            new { Key = "VentTarget", W = 1, H = 1, Taps = 0, Head = false, Vent = true, Pts = "[use,0,0, TsOutlet,0,0, TsOutside,0,32]" },
            new { Key = "Refiller", W = 1, H = 1, Taps = 0, Head = true, Vent = false, Pts = "[use,0,0, TsSource,0,0]" },
        };
        string[] lpForms = { "Off", "OnG", "OffLoose", "Dmg", "DmgLoose" };
        var fittingNames = fkinds.SelectMany(k => forms.Select(f => "ItmTs" + k.Key + f)).Concat(new[] { "ItmTsSwitchConnShut", "ItmTsSwitchConnB", "ItmTsPressureValveOffLoose", "ItmTsPressureValveDmgLoose" })
            .Concat(new[] { "R", "L" }.SelectMany(hd => lpForms.Select(f => "ItmTsLPump" + hd + f))).OrderBy(n => n, StringComparer.Ordinal).ToList();
        HashSet<string> fitSet = new HashSet<string>(fitOurs);

        // A word in square brackets the game does not know is shown to the player as it is written: "[us.his] suit bottle".
        Func<JsonInteraction, IEnumerable<string>> tags = a => new[] { a.strTitle, a.strDesc, a.strTooltip }.Where(x => x != null).SelectMany(x => System.Text.RegularExpressions.Regex.Matches(x, @"\[[^\]]*\]").Cast<System.Text.RegularExpressions.Match>()).Select(m => m.Value);
        HashSet<string> spoken = new HashSet<string>(ias.Where(a => stockActions.Contains(a.Key)).SelectMany(a => tags(a.Value)));
        var oursActs = ias.Where(a => !stockActions.Contains(a.Key)).ToList();
        string[] unknown = oursActs.SelectMany(a => tags(a.Value).Where(t => !spoken.Contains(t)).Select(t => a.Key + " " + t)).Distinct().ToArray();
        Check("every bracketed word in the texts of our " + oursActs.Count + " actions is one the game's own actions use", oursActs.Count > 50 && unknown.Length == 0, Join(unknown));

        // The game writes "the " and a thing's short name with a small first letter: "the valadares Ring Reactor". Asked of the game's own code.
        equipment.GetMethod("Speak", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        string[] shorts = DataHandler.dictCOs.Where(c => c.Key.StartsWith("ItmTs", StringComparison.Ordinal) && !string.IsNullOrEmpty(c.Value.strNameShort)).Select(c => c.Value.strNameShort).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Console.WriteLine("      in a sentence: " + string.Join("; ", shorts.Select(n => "the " + GrammarUtils.GetLower(n)).ToArray()));
        string[] halfway = shorts.Where(n => GrammarUtils.GetLower(n) != n && System.Text.RegularExpressions.Regex.IsMatch(GrammarUtils.GetLower(n), @"\b[A-Z][a-z]")).ToArray();
        Check("each of our " + shorts.Length + " parts' short names reads in a sentence as it is written or small throughout, never half and half", shorts.Length > 30 && halfway.Length == 0, Join(halfway));
        Check("the ring reactor, its section and the Gong's breech keep or lose their capitals as names do", GrammarUtils.GetLower("Valadares Ring Reactor") == "Valadares Ring Reactor" && GrammarUtils.GetLower("Ring Section") == "ring section" && GrammarUtils.GetLower("Gong Breech") == "Gong Breech");

        Console.WriteLine("9. Fittings: the forms");
        Check(fittingNames.Count + " fitting, valve and L-pump forms, and nothing else of ours besides the tanks, hoses, sleeves, coolant, peroxide parts, electrojets, scoop, extractors, rail and ring reactors and the deuterium tank", fitOurs.SequenceEqual(fittingNames), Join(fitOurs.Except(fittingNames).Concat(fittingNames.Except(fitOurs).Select(n => "missing " + n))));
        Check("FittingParts.Made counts them, with the hoses, sleeves, coolers, radiators and nav consoles made in the same batch", Field<int>(fp, "Made") == fittingNames.Count + hoseOurs.Count + coolOurs.Count + allOurs.Count(k => k.StartsWith(DeuteriumTank, StringComparison.Ordinal) || k.StartsWith("ItmTsPeroxide", StringComparison.Ordinal) || JetPart(k) || Extractor(k) || k.StartsWith("ItmTsRail", StringComparison.Ordinal) || k.StartsWith("ItmTsRing", StringComparison.Ordinal) || k.StartsWith("ItmTsScoop", StringComparison.Ordinal) || k.StartsWith("ItmTsSleeve", StringComparison.Ordinal) || k.StartsWith("ItmTsStationNav", StringComparison.Ordinal)), Field<int>(fp, "Made").ToString());
        HashSet<string> obstruction = tileConds("TILObstruction"), fixtureAdds = tileConds("TILFixtureAdds"), headAdds = tileConds("TILTsHeadAdds"), ventAdds = tileConds("TILTsVentAdds");
        JsonItemDef can = items[cos[Stock].strItemDef];
        HashSet<string> canForbids = tileConds(can.aSocketForbids[4]);
        Check("the new tile lists: a splitter or refiller head marks its tile IsTsHeadTile, a vent target IsTsVentTile; neither is anything a canister's tile forbids, so a bottle stands on them",
            headAdds.SetEquals(new[] { "IsTsHeadTile" }) && ventAdds.SetEquals(new[] { "IsTsVentTile" }) && !headAdds.Overlaps(canForbids) && !ventAdds.Overlaps(canForbids) && fixtureAdds.Overlaps(canForbids),
            Join(headAdds) + Join(ventAdds) + Join(canForbids));
        Check("a head refuses another head or a wall on its tile; a vent target refuses what a fixture refuses, and another vent target",
            tileConds("TILTsHeadForbids").SetEquals(new[] { "IsTsHeadTile", "IsWall" }) && tileConds("TILTsVentForbids").SetEquals(obstruction.Concat(new[] { "IsTsVentTile" })));
        Check("a fitting can go on an air pump's input or output tile (what the pump puts there, TILWallDecoAdds, is nothing a fixture forbids)", !tileConds("TILWallDecoAdds").Overlaps(obstruction));
        foreach (var k in fkinds)
        {
            object figs = part(k.Key);
            string stem = "ItmTs" + k.Key;
            foreach (string f in forms.Concat(k.Key == "SwitchConn" ? new[] { "Shut", "B" } : new string[0]))
            {
                string n = stem + f;
                JsonCondOwner co; JsonItemDef it;
                if (!cos.TryGetValue(n, out co) || !items.TryGetValue(co.strItemDef ?? "", out it)) { Check(n + " exists with its picture definition", false); continue; }
                bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg"), live = !loose && !dmg;
                int w = k.W, h = k.H, cells = (w + 2) * (h + 2);
                string addWant = loose ? "TILItemAdds" : k.Head ? "TILTsHeadAdds" : k.Vent ? "TILTsVentAdds" : "TILFixtureAdds";
                bool foot = it.nCols == w && it.aSocketAdds.Length == w * h && it.aSocketAdds.All(a => a == addWant) && it.aSocketReqs.Length == cells && it.aSocketForbids.Length == cells;
                bool place;
                if (loose) place = it.aSocketForbids.Count(x => x == "TILItemForbids") == w * h && it.aSocketReqs.All(x => x == "Blank");
                else if (k.Vent) place = it.aSocketReqs[4] == "TILFloor" && it.aSocketReqs[1] == "TILWall" && it.aSocketReqs.Count(x => x != "Blank") == 2 && it.aSocketForbids[4] == "TILTsVentForbids" && it.aSocketForbids.Count(x => x != "Blank") == 1;
                else if (k.Head) place = it.aSocketReqs[4] == "TILFloor" && it.aSocketReqs.Count(x => x != "Blank") == 1 && it.aSocketForbids[4] == "TILTsHeadForbids" && it.aSocketForbids.Count(x => x != "Blank") == 1;
                else place = it.aSocketReqs.Count(x => x == "TILFloor") == w * h && it.aSocketForbids.Count(x => x == "TILObstruction") == w * h && it.aSocketReqs.Count(x => x != "Blank") == w * h;
                Check(n + ": " + w + "x" + h + ", " + (loose ? "loose on the floor" : k.Head ? "a head under a bottle, on floor" : k.Vent ? "on floor against a wall to the north" : "a floor fixture") + ", as the canister sits", foot && place, Join(it.aSocketAdds) + " " + Join(it.aSocketReqs) + " " + Join(it.aSocketForbids));
                bool marked = Has(co, "IsTs" + k.Key) && Has(co, "IsTsFitting") && Has(co, "IsInstalled") == !loose && Has(co, "IsDamaged") == dmg
                    && !Has(co, "IsAirtight") && !Has(co, "StatVolume") && !Conds(co).Any(c => c.StartsWith("StatGas")) && !Has(co, "IsRTA") && !Has(co, "IsVesselN2") && !Has(co, "IsVesselO2") && !Has(co, "IsOversized")
                    && Has(co, "IsSolid") == (loose || !(k.Head || k.Vent)) && Has(co, "IsCumbersome") == (loose && k.W > 1);
                Check(n + ": marked as a fitting of its kind, holds no gas and is no vessel", marked, Join(Conds(co)));
                bool stats = Amount(co, "StatMass") == fig(figs, "Mass") && Amount(co, "StatBasePrice") == (dmg ? Math.Round(fig(figs, "Price") * 53.0 / 410.0) : fig(figs, "Price"))
                    && Amount(co, "StatInstallProgressMax") == fig(figs, "Install") && Amount(co, "StatUninstallProgressMax") == fig(figs, "Install") && Amount(co, "StatRepairProgressMax") == fig(figs, "Repair") && Amount(co, "StatDamageMax") == fig(figs, "Damage");
                Check(n + ": mass, price, work and toughness as its figures", stats, Amount(co, "StatMass") + " kg $" + Amount(co, "StatBasePrice") + " " + Amount(co, "StatInstallProgressMax") + " " + Amount(co, "StatRepairProgressMax") + " " + Amount(co, "StatDamageMax"));
                var undefined = Conds(co).Select(Head).Where(c => !conds.ContainsKey(c)).ToList();
                Check(n + ": every condition it starts with is defined", undefined.Count == 0, Join(undefined));
                bool noLeak = !(co.aUpdateCommands ?? new string[0]).Any(c => c.StartsWith("GasExchange") || c.StartsWith("GasPump"));
                Check(n + ": named, described, and no gas exchange of the canister's left", noLeak && !string.IsNullOrEmpty(co.strNameFriendly) && !string.IsNullOrEmpty(co.strDesc) && co.strNameFriendly.StartsWith((string)figs.GetType().GetField("Called", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(figs)), co.strNameFriendly + " " + Join(co.aUpdateCommands));
                string wantPts = live || f == "Shut" || f == "B" ? k.Pts : "[use,0,0]";
                Check(n + ": its ends " + wantPts, Join(co.mapPoints) == wantPts, Join(co.mapPoints));
                var acts = co.aInteractions ?? new string[0];
                var want = new List<string>();
                if (live) for (int t = 1; t <= k.Taps; t++) { want.Add("ACTTsTapOpen" + t); want.Add("ACTTsTapShut" + t); }
                if (k.Key == "SwitchConn" && !loose && !dmg) foreach (string pos in new[] { "A", "Shut", "B" }) if (pos != (f == "" ? "A" : f)) want.Add("ACTTsHandle" + pos);
                if (k.Key == "Refiller" && live) want.Add("ACTTsRefill");
                if (k.Key == "VentTarget") { if (live) want.Add("ACTTsVentReliefFit"); want.Add("ACTTsReliefRemove"); }     // a room's relief valve (stage B)
                var ourActs = acts.Where(a => a.StartsWith("ACTTs") && !jobs.ContainsKey(a.Substring(3))).ToList();     // the jobs' own actions are checked below
                Check(n + ": offers " + Join(want), ourActs.SequenceEqual(want), Join(acts));
            }
            if (!fkinds.Any(x => x.Key == k.Key)) continue;
            JsonCondOwner fitted = cos.ContainsKey(stem) ? cos[stem] : null;
            if (fitted == null) continue;
            int[] own = { 0, 0 };
            var ports = (fitted.mapPoints ?? new string[0]).Where(p => p.StartsWith("TsPort") || p.StartsWith("TsOut,") || p.StartsWith("TsOut1") || p.StartsWith("TsOut2")).ToList();
            bool off = ports.All(p => { int[] t = tileOf(p, k.W, k.H); return t[0] < 0 || t[0] >= k.W || t[1] < 0 || t[1] >= k.H; });
            Check(stem + ": every port is a tile beside the fitting, never under it (bottles stand there; fittings do not chain)", ports.Count == Math.Max(k.Taps, k.Key.StartsWith("Priority") ? 3 : k.Key == "SwitchConn" ? 2 : 0) && off, Join(ports));
        }
        Check("a tap's position, and a valve's setting and role, are saved with the part and carried through damage, repair and designation (bPersists); a handle's position is the form's own",
            Enumerable.Range(1, 3).All(t => conds.ContainsKey("IsTsTapOpen" + t) && conds["IsTsTapOpen" + t].bPersists)
            && new[] { "Valve", "Relief", "Regulator", "IntakeValve" }.All(r => new[] { "50kPa", "100kPa", "150kPa", "200kPa", "300kPa", "1MPa", "5MPa", "10MPa", "20MPa", "41MPa", "Rating" }.All(s => conds.ContainsKey("IsTs" + r + s) && conds["IsTs" + r + s].bPersists))
            && new[] { "IsTsHandleA", "IsTsHandleShut", "IsTsHandleB" }.All(c => conds.ContainsKey(c) && !conds[c].bPersists));
        Check("taps start shut: no fitting starts with a tap open", fitOurs.All(n => !Conds(cos[n]).Any(c => c.StartsWith("IsTsTapOpen"))));
        Check("the switching connector is installed with its handle at A; its SHUT and B forms carry their own handle", Has(cos["ItmTsSwitchConn"], "IsTsHandleA") && Has(cos["ItmTsSwitchConnShut"], "IsTsHandleShut") && Has(cos["ItmTsSwitchConnB"], "IsTsHandleB")
            && cos["ItmTsSwitchConnShut"].strPortraitImg == "ItmTsSwitchConnShut" && items["ItmTsSwitchConnB"].strImg == "ItmTsSwitchConnB" && items["ItmTsSwitchConn"].strImg == "ItmTsSwitchConnA");

        Console.WriteLine("10. Fittings: safety, jobs, damage and the game's wiring");
        var takenFit = stockInputs.Select(x => new { x.Job, x.Ct, Ours = Accepted(x.Ct).Where(fitSet.Contains).ToList() }).Where(x => x.Ours.Count > 0).ToList();
        Check("no stock job's part test takes any fitting, valve or L-pump", takenFit.Count == 0, string.Join("; ", takenFit.Take(5).Select(x => x.Job + " " + x.Ct + " " + Join(x.Ours.Take(3))).ToArray()));
        Check("no stock consumer takes a fitting, valve or L-pump for a vessel (TIsAirtightShipCan, TIsRCSValidInput, TIsAirtightNoHuman, TIsRTAO2Installed, TIsValidRCSTankInstalled)",
            new[] { "TIsAirtightShipCan", "TIsRCSValidInput", "TIsAirtightNoHuman", "TIsRTAO2Installed", "TIsValidRCSTankInstalled" }.All(t => !Accepted(t).Any(fitSet.Contains)));
        foreach (string t in cts.Keys.Where(k => k.StartsWith("TIsTs") && (fkinds.Any(x => k.StartsWith("TIsTs" + x.Key)) || k.StartsWith("TIsTsLPump"))).OrderBy(k => k, StringComparer.Ordinal).ToList())
        {
            string fam = Regex.Match(t, "^TIsTs(" + string.Join("|", fkinds.Select(x => x.Key).Concat(new[] { "LPumpR", "LPumpL" }).ToArray()) + ")").Groups[1].Value;
            List<string> acc = Accepted(t);
            Check(t + " accepts only " + fam + " forms " + Join(acc), acc.Count > 0 && acc.All(n => n.StartsWith("ItmTs" + fam, StringComparison.Ordinal)));
        }
        foreach (string stem in fkinds.Select(k => "ItmTs" + k.Key).Concat(new[] { "ItmTsLPumpR", "ItmTsLPumpL", "ItmTsPressureValve" }))
        {
            var mine = jobs.Values.Where(j => j.strActionCO != null && j.strActionCO.StartsWith(stem, StringComparison.Ordinal) && (j.strActionCO.Length == stem.Length || !char.IsUpper(j.strActionCO[stem.Length]) || new[] { "Loose", "Dmg", "Off", "OnG", "Shut", "B" }.Any(f => j.strActionCO.Substring(stem.Length).StartsWith(f)))).ToList();
            var missing = new List<string>();
            foreach (JsonInstallable job in mine)
            {
                foreach (string c in new[] { job.strActionCO, job.strStartInstall }.Concat(job.aLootCOs ?? new string[0])) if (!string.IsNullOrEmpty(c) && !cos.ContainsKey(c)) missing.Add(c);
                foreach (string c in new[] { job.CTThem, job.CTUs, job.CTAllowUs }.Concat((job.aInputs ?? new string[0]).Select(Head)).Concat(job.aToolCTsUse ?? new string[0])) if (c != null && !cts.ContainsKey(c)) missing.Add(c);
                foreach (string l in new[] { job.strAllowLootCTsUs, job.strAllowLootCTsThem }) if (l != null && !loot.ContainsKey(l)) missing.Add(l);
                if (!ias.ContainsKey(job.strInteractionTemplate)) missing.Add(job.strInteractionTemplate);
                if ((job.aLootCOs ?? new string[0]).Concat(new[] { job.strStartInstall }).Any(c => !string.IsNullOrEmpty(c) && !c.StartsWith("ItmTs", StringComparison.Ordinal))) missing.Add(job.strName + " gives a stock thing");
                if ((job.aInputs ?? new string[0]).Any(i => Head(i).StartsWith("TIsTs") && !Head(i).StartsWith("TIs" + stem.Substring(3)))) missing.Add(job.strName + " takes another part");
            }
            bool isValve = stem.EndsWith("Valve");
            string loose = stem + (stem.Contains("LPump") ? "OffLoose" : isValve ? "OffLoose" : "Loose"), fittedName = stem + (stem.Contains("LPump") ? "Off" : "");
            bool install = isValve || mine.Any(j => j.strActionCO == loose && j.strStartInstall == fittedName && j.strJobType == "install" && Join(j.aInputs) == "[TIs" + stem.Substring(3) + "Uninstalled=1.0x1]");
            bool uninstall = isValve || mine.Any(j => j.strActionCO == fittedName && j.strJobType == "uninstall" && Join(j.aLootCOs) == "[" + loose + "]");
            bool repair = mine.Any(j => j.strJobType == "repair" && j.strActionCO.Contains("Dmg") && (j.aLootCOs ?? new string[0]).All(c => !c.Contains("Dmg")));
            Check(stem + ": " + mine.Count + " jobs, every name they use existing, none giving or taking a stock thing; " + (isValve ? "repaired and taken apart as the N2 alarm (it is fitted by hand, not installed)" : "install takes the loose form and gives the fitted one, uninstall the reverse, the damaged forms repair"),
                mine.Count > 0 && missing.Count == 0 && install && uninstall && repair, Join(missing));
        }
        var lpOnly = new[] { "R", "L" }.SelectMany(hd => new[] { "Off", "OnG", "OffLoose" }.Select(f => "ItmTsLPump" + hd + f));
        foreach (string n in fkinds.SelectMany(k => new[] { "ItmTs" + k.Key, "ItmTs" + k.Key + "Loose" }).Concat(new[] { "ItmTsSwitchConnShut", "ItmTsSwitchConnB", "ItmTsPressureValveOffLoose" }).Concat(lpOnly))
        {
            string cmd = (cos[n].aUpdateCommands ?? new string[0]).FirstOrDefault(c => c.StartsWith("Destructable,"));
            string dl = cmd == null ? null : cmd.Split(',')[2];
            string ms = dl != null && loot.ContainsKey(dl) ? Head(loot[dl].aCOs[0]) : null;
            string to = ms != null && ias.ContainsKey(ms) ? ias[ms].objLootModeSwitch : null;
            string got = to != null && loot.ContainsKey(to) && loot[to].aCOs != null && loot[to].aCOs.Length > 0 ? Head(loot[to].aCOs[0]) : null;
            string stem = Regex.Replace(n, "(Off|OnG|Loose|Shut|B|OffLoose)$", "");
            stem = Regex.Replace(stem, "(Off)$", "");
            string want = n.EndsWith("Loose") ? stem + "DmgLoose" : stem + "Dmg";
            Check(n + ": worn out, it becomes " + want, got == want, dl + " " + ms + " " + to + " " + got);
        }
        foreach (string n in fitOurs.Where(x => x.Contains("Dmg")))
        {
            string cmd = (cos[n].aUpdateCommands ?? new string[0]).FirstOrDefault(c => c.StartsWith("Destructable,"));
            string dl = cmd == null ? null : cmd.Split(',')[2];
            if (!(dl != null && (loot.ContainsKey(dl) || ias.ContainsKey(dl)))) Check(n + ": worn out again, it is destroyed as the stock part is (" + dl + ")", false);
        }
        Check("every damaged form, worn out again, is destroyed as the stock part it is copied from", fitOurs.Where(x => x.Contains("Dmg")).All(n => { string c = (cos[n].aUpdateCommands ?? new string[0]).FirstOrDefault(x => x.StartsWith("Destructable,")); return c != null && loot.ContainsKey(c.Split(',')[2]); }));
        Check("every form has a list of its own (for shops, mode switches and the spawn console)", fitOurs.All(n => loot.ContainsKey(n) && Head(loot[n].aCOs[0]) == n));
        // Installables.Create already ran over every job, ours included, in section 4.
        bool wired = true; var unwired = new List<string>();
        foreach (var k in fkinds)
        {
            string s = "ItmTs" + k.Key;
            bool ok = cos[s].GetJobActions("uninstall").Count > 0 && cos[s + "Loose"].aInteractions.Any(a => a.StartsWith("ACTTs" + k.Key) && a.EndsWith("Install")) && cos[s + "Dmg"].GetJobActions("repair").Count > 0 && cos[s + "DmgLoose"].GetJobActions("repair").Count > 0;
            if (!ok) { wired = false; unwired.Add(s); }
        }
        foreach (string s in new[] { "ItmTsSwitchConnShut", "ItmTsSwitchConnB", "ItmTsLPumpROff", "ItmTsLPumpROnG", "ItmTsLPumpLOff", "ItmTsLPumpLOnG" }) if (cos[s].GetJobActions("uninstall").Count == 0) { wired = false; unwired.Add(s); }
        foreach (string s in new[] { "ItmTsLPumpROffLoose", "ItmTsLPumpLOffLoose" }) if (!cos[s].aInteractions.Any(a => a.EndsWith("Install") && a.StartsWith("ACTTsLPump"))) { wired = false; unwired.Add(s); }
        if (cos["ItmTsPressureValveDmgLoose"].GetJobActions("repair").Count == 0) { wired = false; unwired.Add("valve repair"); }
        Check("the game's own wiring (Installables.Create): fitted forms offer Uninstall, loose forms Install, damaged forms Repair (the handle's SHUT and B forms too)", wired, Join(unwired));

        Console.WriteLine("11. The L-pump and the pressure valve");
        foreach (string hd in new[] { "R", "L" })
        {
            bool right = hd == "R";
            string stem = "ItmTsLPump" + hd;
            foreach (string f in lpForms)
            {
                string n = stem + f;
                JsonCondOwner co = cos[n]; JsonItemDef it = items[co.strItemDef];
                bool loose = f.EndsWith("Loose");
                string[] adds = right ? new[] { "TILWallDecoAdds", "Blank", "TILFixtureAdds", "Blank", "TILWallDecoAdds", "TILWallDecoAdds" } : new[] { "Blank", "TILWallDecoAdds", "Blank", "TILFixtureAdds", "TILWallDecoAdds", "TILWallDecoAdds" };
                int wall = right ? 9 : 10, foot = right ? 14 : 13;
                bool shape = it.nCols == 2 && it.aSocketAdds.Length == 6 && it.aSocketReqs.Length == 20 && it.aSocketForbids.Length == 20;
                bool sits = loose ? it.aSocketAdds.All(a => a == "TILItemAdds") && it.aSocketForbids.Count(x => x == "TILItemForbids") == 6
                    : it.aSocketAdds.SequenceEqual(adds) && it.aSocketReqs[wall] == "TILWall" && it.aSocketReqs.Count(x => x != "Blank") == 1 && it.aSocketForbids[wall] == "TILFixture" && it.aSocketForbids[foot] == "TILWall" && it.aSocketForbids.Count(x => x != "Blank") == 2;
                Check(n + ": 2x3, " + (loose ? "loose on the floor" : "set in a wall: one tile in the wall, the delivery tile beyond it, the two intake tiles side by side in front (" + (right ? "foot to the right" : "foot to the left") + ")"), shape && sits, Join(it.aSocketAdds) + " " + Join(it.aSocketReqs) + " " + Join(it.aSocketForbids));
                bool fitted = !loose;
                bool marked = Has(co, "IsTsLPump") && Has(co, "IsTsLPump" + hd) && Has(co, "IsAirPump") == fitted && Amount(co, "IsTurbo") == 20 && !Has(co, "IsKang") && Has(co, "IsInstalled") == fitted && Has(co, "IsDamaged") == f.StartsWith("Dmg");
                Check(n + ": an L-pump of its hand; fitted forms are air pumps to the game's pump panel and station fill, loose forms to no stock job; turbo x20 as the stock pump", marked, Join(Conds(co)));
                var undefined = Conds(co).Select(Head).Where(c => !conds.ContainsKey(c)).ToList();
                Check(n + ": every condition defined; mass 22 kg, price $" + (f.StartsWith("Dmg") ? 1020 : 4100) + ", install 1000", undefined.Count == 0 && Amount(co, "StatMass") == 22 && Amount(co, "StatBasePrice") == (f.StartsWith("Dmg") ? 1020 : 4100) && Amount(co, "StatInstallProgressMax") == 1000, Join(undefined) + " " + Amount(co, "StatBasePrice"));
            }
            JsonCondOwner on = cos[stem + "OnG"];
            var pumps = (on.aUpdateCommands ?? new string[0]).Where(c => c.StartsWith("GasPump,")).ToList();
            Check(stem + "OnG: two pumps, one for each intake (GasPump,TsLPump1 and GasPump,TsLPump2), and no stock pump", Join(pumps) == "[GasPump,TsLPump1,Panel A, GasPump,TsLPump2,Panel A]", Join(on.aUpdateCommands));
            Check(stem + "Off, Dmg and the loose forms pump nothing", new[] { "Off", "Dmg", "OffLoose", "DmgLoose" }.All(f => !(cos[stem + f].aUpdateCommands ?? new string[0]).Any(c => c.StartsWith("GasPump"))));
            string inA = point(on, "GasInput"), inB = point(on, "GasInput2"), outP = point(on, "GasOutput");
            bool pts = inA != null && inB != null && outP != null;
            int[] ta = pts ? tileOf(inA, 2, 3) : null, tb = pts ? tileOf(inB, 2, 3) : null, to = pts ? tileOf(outP, 2, 3) : null;
            int col = right ? 0 : 1;
            Check(stem + "OnG: delivery on the tile beyond the wall, the first intake in front of it, the second beside the first (" + inA + " " + inB + " " + outP + ")",
                pts && to[0] == col && to[1] == 0 && ta[0] == col && ta[1] == 2 && tb[0] == 1 - col && tb[1] == 2);
            JsonPowerInfo pi; DataHandler.dictPowerInfo.TryGetValue("TsLPump" + hd, out pi);
            Check(stem + ": its power: 1094.4 W, 2160 W in turbo, from its power point; on and off switch to its own forms",
                on.jsonPI == "TsLPump" + hd && pi != null && Math.Abs(pi.fAmount - 1094.4 / 3600000.0) < 1e-9 && pi.strOverrideCond == "IsTurboOn" && Math.Abs(pi.fOverrideAmount - 2160.0 / 3600000.0) < 1e-9 && Join(pi.aInputPts) == "[PowerA]"
                && ias.ContainsKey(pi.strIntPowerOn) && ias[pi.strIntPowerOn].objLootModeSwitch == stem + "OnG" && ias.ContainsKey(pi.strIntPowerOff) && ias[pi.strIntPowerOff].objLootModeSwitch == stem + "Off"
                && cos[stem + "Off"].jsonPI == "TsLPump" + hd, pi == null ? "no power info" : pi.fAmount + " " + pi.fOverrideAmount + " " + pi.strIntPowerOn);
            Check(stem + "OffLoose: Change Layout turns it into the other hand", cos[stem + "OffLoose"].aInteractions.Contains("ACTTsLPumpToggleLayout")
                && ias["ACTTsLPumpMirror" + hd + "Allow"].objLootModeSwitch == "ItmTsLPump" + (right ? "L" : "R") + "OffLoose" && ias["ACTTsLPumpMirror" + hd + "Allow"].CTTestUs == "TIsTsLPump" + hd + "Uninstalled");
        }
        Check("the layout switch offers both mirrors, as the stock wall aero's does", Join(ias["ACTTsLPumpToggleLayout"].aInverse) == "[ACTTsLPumpMirrorRAllow, ACTTsLPumpMirrorLAllow]");
        foreach (string r in new[] { "TsLPump1", "TsLPump2" })
        {
            JsonGasRespire g; DataHandler.dictGasRespires.TryGetValue(r, out g);
            JsonGasRespire stockPump = DataHandler.dictGasRespires["AirPump02"];
            Check(r + ": draws " + (r.EndsWith("1") ? "GasInput" : "GasInput2") + " into GasOutput at 3.86 L a step (two of them: four times the stock pump's 1.93), with the stock pump's tests",
                g != null && g.strPtA == (r.EndsWith("1") ? "GasInput" : "GasInput2") && g.strPtB == "GasOutput" && Math.Abs(g.fVol - 0.00386) < 1e-9 && g.strCTA == stockPump.strCTA && g.strCTB == stockPump.strCTB && g.bAllowExternA && g.bAllowExternB,
                g == null ? "missing" : g.strPtA + " " + g.fVol);
        }
        Check("the L-pump's flow: two intakes of 3.86 L, x20 in turbo = 154.4 L/s, four times the stock turbopump's 38.6", Math.Abs(2 * 0.00386 * 20 - 0.1544) < 1e-9 && Math.Abs(DataHandler.dictGasRespires["AirPump02"].fVol * 20 * 4 - 0.1544) < 1e-6);
        Check("the stock air pump and the L-pump take a pressure valve as regulator or on the intake",
            new[] { "ItmAirPump02Off", "ItmAirPump02OnG", "ItmTsLPumpROff", "ItmTsLPumpLOnG" }.All(n => new[] { "ACTTsRegulatorFit", "ACTTsRegulatorRemove", "ACTTsIntakeFit", "ACTTsIntakeRemove" }.All(a => cos[n].aInteractions.Contains(a))));
        JsonCondOwner valve = cos["ItmTsPressureValveOffLoose"], valveDmg = cos["ItmTsPressureValveDmgLoose"];
        Check("the pressure valve: pocketable, 0.5 kg, $120, starts at RATING, raise and lower its setting; the damaged one does neither",
            Has(valve, "IsTsPressureValve") && Has(valve, "IsPocketable") && Amount(valve, "StatMass") == 0.5 && Amount(valve, "StatBasePrice") == 120 && Has(valve, "IsTsValveRating") && Conds(valve).Count(c => c.StartsWith("IsTsValve")) == 1
            && valve.aInteractions.Contains("ACTTsValveRaise") && valve.aInteractions.Contains("ACTTsValveLower") && !valveDmg.aInteractions.Any(a => a.StartsWith("ACTTsValve")) && !Has(valveDmg, "IsTsValveRating")
            && !Has(valve, "IsKang") && !Has(valve, "IsAlarmN2") && !Has(valve, "IsSignalable"), Join(Conds(valve)));
        Check("raise stops at RATING, lower at 50 kPa", cts["TIsTsValveRaisable"].aForbids.Contains("IsTsValveRating") && cts["TIsTsValveLowerable"].aForbids.Contains("IsTsValve50kPa"));
        var vessels = ours.Where(n => !n.Contains("Dmg")).Concat(new[] { "ItmCanister01", "ItmRTAO2", "ItmRTAN2", "ItmRTACO2" }.SelectMany(n => new[] { n, n + "Loose" })).Where(cos.ContainsKey).ToList();
        Check("every undamaged canister and tank (" + vessels.Count + ") offers a relief valve (fit and remove); damaged ones only remove", vessels.All(n => cos[n].aInteractions.Contains("ACTTsReliefFit") && cos[n].aInteractions.Contains("ACTTsReliefRemove"))
            && ours.Where(n => n.Contains("Dmg")).Concat(canisterActs.Keys.Where(n => n.Contains("Dmg"))).All(n => !cos[n].aInteractions.Contains("ACTTsReliefFit") && cos[n].aInteractions.Contains("ACTTsReliefRemove")),
            Join(vessels.Where(n => !cos[n].aInteractions.Contains("ACTTsReliefFit"))));
        Check("a relief valve goes on an airtight vessel without one, never a room or a person; fitted is any of the eleven settings",
            cts["TIsTsReliefFree"].aReqs.Contains("IsAirtight") && new[] { "IsRoom", "IsHuman", "IsDamaged", "IsTsReliefRating" }.All(c => cts["TIsTsReliefFree"].aForbids.Contains(c)) && !cts["TIsTsReliefFitted"].bAND && cts["TIsTsReliefFitted"].aReqs.Length == 11);
        string[] fitActs = { "ACTTsTapOpen1", "ACTTsTapShut3", "ACTTsHandleA", "ACTTsHandleB", "ACTTsHandleShut", "ACTTsValveRaise", "ACTTsValveLower", "ACTTsReliefFit", "ACTTsReliefRemove", "ACTTsRegulatorFit", "ACTTsRegulatorRemove", "ACTTsIntakeFit", "ACTTsIntakeRemove", "ACTTsRefill" };
        Check("the fittings' actions exist, each by hand, walking up to the part and opening nothing, with its test defined", fitActs.All(a => ias.ContainsKey(a) && ias[a].aInverse.Length == 0 && ias[a].CTTestUs == "TIsHuman" && ias[a].CTTestThem != null && cts.ContainsKey(ias[a].CTTestThem) && ias[a].strTargetPoint == ias["GUISensor"].strTargetPoint && ias[a].strDuty == null),
            Join(fitActs.Where(a => !ias.ContainsKey(a))));
        Check("the handle is the game's own mode switch to the form for its position", ias["ACTTsHandleA"].objLootModeSwitchThem == "ItmTsSwitchConn" && ias["ACTTsHandleShut"].objLootModeSwitchThem == "ItmTsSwitchConnShut" && ias["ACTTsHandleB"].objLootModeSwitchThem == "ItmTsSwitchConnB");

        Console.WriteLine("12. Fittings in shops, and every part's figures");
        var fitShops = loot.Where(l => l.Key.EndsWith("Inv", StringComparison.Ordinal) && (l.Value.aLoots ?? new string[0]).Any(x => x.Contains("ItmTsCouplerCrossLoose"))).Select(l => l.Key).ToList();
        var pumpShops = loot.Where(l => l.Key.EndsWith("Inv", StringComparison.Ordinal) && (l.Value.aLoots ?? new string[0]).Any(x => x.Contains("ItmTsLPumpROffLoose"))).Select(l => l.Key).ToList();
        Console.WriteLine("      fittings sold by " + fitShops.Count + " lists: " + string.Join(", ", fitShops.ToArray()));
        Console.WriteLine("      L-pump sold by " + pumpShops.Count + " lists: " + string.Join(", ", pumpShops.ToArray()));
        Check("every list that sells a loose O2 or N2 canister sells every fitting and the valve (K-Leg's prospector is among them)", smallShops.Count > 0 && smallShops.All(fitShops.Contains) && fitShops.All(smallShops.Contains) && fitShops.Contains("ItmOKLGProspectorInv")
            && fitShops.All(k => fkinds.All(x => loot[k].aLoots.Any(l => l.Contains("ItmTs" + x.Key + "Loose="))) && loot[k].aLoots.Any(l => l.Contains("ItmTsPressureValveOffLoose="))), Join(smallShops.Except(fitShops)));
        Check("the L-pump is sold where the game means to sell air pumps (the lists naming a loose air pump: the supply kiosks and the Kang trader)", pumpShops.Count > 0 && pumpShops.Contains("ItmSupplyKioskInv") && pumpShops.Contains("ItmTraderSanDiegoKangInv"), Join(pumpShops));
        bool fitLines = true;
        foreach (string k in fitShops.Concat(pumpShops).Distinct())
            foreach (string line in loot[k].aLoots.Where(x => x.Contains("ItmTs") && !x.Contains("ItmTsTank")))
            {
                double total = 0;
                foreach (string pick in line.Split('|'))
                {
                    if (!loot.ContainsKey(Head(pick)) || !Head(pick).EndsWith("Loose") || Head(pick).Contains("Dmg")) fitLines = false;
                    string c = pick.Substring(pick.IndexOf('=') + 1); total += double.Parse(c.Substring(0, c.IndexOf('x')), CultureInfo.InvariantCulture);
                }
                if (total > 1.0 + 1e-9) { fitLines = false; Console.WriteLine("      bad line in " + k + ": " + line); }
            }
        Check("each fitting line names working loose parts by their lists, chances adding to no more than 1", fitLines);
        Check("the game parses the fitting lines", fitShops.Concat(pumpShops).Distinct().All(k => ((List<List<LootUnit>>)parsed.GetValue(loot[k])).Any(u => u.Any(x => x.strName.StartsWith("ItmTsCouplerCross") || x.strName.StartsWith("ItmTsLPump")))));
        Console.WriteLine("      figures, as made (for review): part, kg, $, $ damaged, install/uninstall work, repair work, toughness; source");
        foreach (var row in fkinds.Select(k => new { Name = "ItmTs" + k.Key, Fig = part(k.Key) }).Concat(new[] { new { Name = "ItmTsPressureValveOffLoose", Fig = part("PressureValve") } }))
        {
            JsonCondOwner f = cos[row.Name], d = cos[row.Name.Replace("OffLoose", "") + (row.Name.EndsWith("OffLoose") ? "DmgLoose" : "Dmg")];
            Console.WriteLine("      " + row.Name + ": " + string.Join(" / ", new[] { Amount(f, "StatMass"), Amount(f, "StatBasePrice"), Amount(d, "StatBasePrice"), Amount(f, "StatInstallProgressMax"), Amount(d, "StatRepairProgressMax"), Amount(f, "StatDamageMax") }
                .Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)).ToArray()) + "; " + row.Fig.GetType().GetField("Source", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(row.Fig));
        }
        foreach (string n in new[] { "ItmAirPump02Off", "ItmTsLPumpROff" })
        {
            JsonCondOwner f = cos[n], d = cos[n.Replace("Off", "Dmg")];
            string pi = f.jsonPI; JsonPowerInfo p = DataHandler.dictPowerInfo[pi];
            Console.WriteLine("      " + n + ": " + string.Join(" / ", new[] { Amount(f, "StatMass"), Amount(f, "StatBasePrice"), Amount(d, "StatBasePrice"), Amount(f, "StatInstallProgressMax"), Amount(d, "StatRepairProgressMax"), Amount(f, "StatDamageMax") }
                .Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)).ToArray()) + "; " + (p.fAmount * 3600000).ToString("0.#", CultureInfo.InvariantCulture) + " W, turbo " + (p.fOverrideAmount * 3600000).ToString("0.#", CultureInfo.InvariantCulture) + " W");
        }

        // ------------------------------------------------------------ the hoses
        Console.WriteLine("13. Hoses");
        Type hm = dll.GetType("Torchship.HoseModel", true), hp = dll.GetType("Torchship.HoseParts", true);
        Func<Type, object, string, object> member = (t, o, n) => t.GetField(n, BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic).GetValue(o);
        var hLens = ((Array)member(hm, null, "Lengths")).Cast<object>().Select(l => new
        {
            Key = (string)member(l.GetType(), l, "Key"), Min = (int)member(l.GetType(), l, "Min"), Max = (int)member(l.GetType(), l, "Max"), Fig = member(l.GetType(), l, "Figures")
        }).ToList();
        var hCols = ((Array)member(hm, null, "Colours")).Cast<object>().Select(c => new { Key = (string)member(c.GetType(), c, "Key"), Called = (string)member(c.GetType(), c, "Called") }).ToList();
        string laid = (string)member(hp, null, "LaidMark"), anyHose = (string)member(hp, null, "AnyHose"), pathStat = (string)member(hp, null, "PathStat"), orderStat = (string)member(hp, null, "OrderStat");
        var hoseNames = hLens.SelectMany(l => hCols.SelectMany(c => forms.Select(f => "ItmTsHose" + l.Key + c.Key + f))).OrderBy(n => n, StringComparer.Ordinal).ToList();
        HashSet<string> hoseSet = new HashSet<string>(hoseOurs);
        Check(hoseNames.Count + " hose forms: " + hLens.Count + " lengths, " + hCols.Count + " colours, four forms each, and no other hose of ours", hoseOurs.SequenceEqual(hoseNames), Join(hoseOurs.Except(hoseNames).Concat(hoseNames.Except(hoseOurs).Select(n => "missing " + n)).Take(6)));
        Check("HoseParts.Made counts them", Field<int>(hp, "Made") == hoseNames.Count, Field<int>(hp, "Made").ToString());
        Check("the lengths are the author's: short 1 to 5 tiles, medium 3 to 8, long 6 to 11",
            string.Join(" ", hLens.Select(l => l.Key + " " + l.Min + "-" + l.Max).ToArray()) == "Short 1-5 Medium 3-8 Long 6-11", string.Join(" ", hLens.Select(l => l.Key + " " + l.Min + "-" + l.Max).ToArray()));
        // The path and its order are what a laid hose is: saved with it, carried through every switch, never shown, never clamped.
        Check("the path and the order it was laid in are defined, saved, kept when a save loads and carried through every switch (bPersists), hidden, unclamped and never wearing off",
            new[] { pathStat, orderStat }.All(c => conds.ContainsKey(c) && conds[c].bPersists && conds[c].nDisplaySelf == 0 && conds[c].nDisplayOther == 0 && conds[c].fClampMax == 0f && conds[c].fDuration == 0f && !conds[c].bRemoveOnLoad),
            Join(new[] { pathStat, orderStat }.Where(conds.ContainsKey).Select(c => c + " persists " + conds[c].bPersists + " clamp " + conds[c].fClampMax + " duration " + conds[c].fDuration)));
        Check("the hose marks are defined and come from each form, not carried (" + anyHose + ", " + laid + ", one a length and colour)",
            new[] { anyHose, laid }.Concat(hLens.SelectMany(l => hCols.Select(c => anyHose + l.Key + c.Key))).All(c => conds.ContainsKey(c) && !conds[c].bPersists));
        Check("a path of eleven steps fits in a saved condition exactly: the largest code is below 2^24 (a float would keep it whole too)", Math.Pow(4, 12) < (1 << 24) + 1);
        JsonItemDef splitter = items[cos["ItmTsSplitter"].strItemDef];
        foreach (var l in hLens)
            foreach (var c in hCols)
            {
                string stem = "ItmTsHose" + l.Key + c.Key, fam = "TsHose" + l.Key + c.Key;
                foreach (string f in forms)
                {
                    string n = stem + f;
                    JsonCondOwner co; JsonItemDef it;
                    if (!cos.TryGetValue(n, out co) || !items.TryGetValue(co.strItemDef ?? "", out it)) { Check(n + " exists with its picture definition", false); continue; }
                    bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg");
                    bool place = loose
                        ? it.nCols == 1 && it.aSocketAdds.SequenceEqual(new[] { "TILItemAdds" }) && it.aSocketForbids.Count(x => x == "TILItemForbids") == 1 && it.aSocketReqs.All(x => x == "Blank")
                        : it.nCols == 1 && it.aSocketAdds.SequenceEqual(new[] { "TILTsHeadAdds" }) && it.aSocketReqs.Length == 9 && it.aSocketReqs[4] == "TILFloor" && it.aSocketReqs.Count(x => x != "Blank") == 1
                          && it.aSocketForbids.Length == 9 && it.aSocketForbids[4] == "TILTsHeadForbids" && it.aSocketForbids.Count(x => x != "Blank") == 1 && Math.Abs(it.fZScale - 0.6f) < 1e-6;
                    if (!loose) place &= it.aSocketReqs.SequenceEqual(splitter.aSocketReqs) && it.aSocketForbids.SequenceEqual(splitter.aSocketForbids);
                    Check(n + ": 1x1, " + (loose ? "a coil on the floor" : "its first end: a head as the splitter, on free floor or under a bottle, drawn at the fittings' depth"), place, Join(it.aSocketAdds) + " " + Join(it.aSocketReqs) + " " + Join(it.aSocketForbids) + " z " + it.fZScale);
                    bool marked = Has(co, anyHose) && Has(co, anyHose + l.Key + c.Key) && Has(co, laid) == !loose && Has(co, "IsInstalled") == !loose && Has(co, "IsDamaged") == dmg
                        && !Has(co, "IsAirtight") && !Has(co, "StatVolume") && !Conds(co).Any(x => x.StartsWith("StatGas")) && !Has(co, "IsRTA") && !Has(co, "IsVesselN2") && !Has(co, "IsVesselO2")
                        && Has(co, "IsSolid") == loose && !Has(co, "IsCumbersome") && !Has(co, "IsTsFitting") && !Has(co, pathStat) && !Has(co, orderStat);
                    Check(n + ": a hose of its length and colour, " + (loose ? "not laid" : "laid") + ", holding no gas, no vessel, walked over, with no path until laid", marked, Join(Conds(co)));
                    object lf = l.Fig;
                    bool stats = Amount(co, "StatMass") == fig(lf, "Mass") && Amount(co, "StatBasePrice") == (dmg ? Math.Round(fig(lf, "Price") * 53.0 / 410.0) : fig(lf, "Price"))
                        && Amount(co, "StatInstallProgressMax") == fig(lf, "Install") && Amount(co, "StatUninstallProgressMax") == fig(lf, "Install") && Amount(co, "StatRepairProgressMax") == fig(lf, "Repair") && Amount(co, "StatDamageMax") == fig(lf, "Damage");
                    var undefined = Conds(co).Select(Head).Where(x => !conds.ContainsKey(x)).ToList();
                    bool noLeak = !(co.aUpdateCommands ?? new string[0]).Any(x => x.StartsWith("GasExchange") || x.StartsWith("GasPump"));
                    string called = c.Called + " " + (string)member(lf.GetType(), lf, "Called");
                    Check(n + ": figures as its length's, every condition defined, no gas exchange, named \"" + called + "\" and described, one point", stats && undefined.Count == 0 && noLeak
                        && co.strNameFriendly.StartsWith(called) && (co.strDesc ?? "").Contains(l.Min + " to " + l.Max + " tiles") && Join(co.mapPoints) == "[use,0,0]",
                        Amount(co, "StatMass") + " kg $" + Amount(co, "StatBasePrice") + " " + Join(undefined) + " " + co.strNameFriendly + " " + Join(co.mapPoints));
                    string img = it.strImg, want = loose ? (dmg ? "ItmTsHoseDmgLoose" : "ItmTsHoseLoose") + c.Key : dmg ? "ItmTsHoseEndDmg" : "ItmTsHoseEnd";
                    Check(n + ": shows " + want + (loose ? " (the grey coil, tinted at load)" : ""), img == want && it.strImgNorm == (loose ? "ItmTsHoseLoosen" : "ItmTsHoseEndn") && builtSet.Contains(fileOf(img)) && builtSet.Contains(it.strImgNorm), img + " " + it.strImgNorm);
                }
                // The jobs, as for the tanks: the canister's, every name existing, none giving a stock canister.
                var mine = jobs.Values.Where(j => j.strActionCO != null && j.strActionCO.StartsWith(stem, StringComparison.Ordinal) && forms.Contains(j.strActionCO.Substring(stem.Length))).ToList();
                var missing = new List<string>();
                foreach (JsonInstallable job in mine)
                {
                    foreach (string x in new[] { job.strActionCO, job.strStartInstall }.Concat(job.aLootCOs ?? new string[0])) if (x != null && !cos.ContainsKey(x)) missing.Add(x);
                    foreach (string x in new[] { job.CTThem, job.CTUs, job.CTAllowUs }.Concat((job.aInputs ?? new string[0]).Select(Head)).Concat(job.aToolCTsUse ?? new string[0])) if (x != null && !cts.ContainsKey(x)) missing.Add(x);
                    if (!ias.ContainsKey(job.strInteractionTemplate)) missing.Add(job.strInteractionTemplate);
                    if ((job.aLootCOs ?? new string[0]).Concat(new[] { job.strStartInstall }).Any(x => x != null && x.StartsWith(Stock, StringComparison.Ordinal))) missing.Add("gives a stock canister");
                }
                JsonInstallable install = jobs.ContainsKey(fam + "Install") ? jobs[fam + "Install"] : null, uninstall = jobs.ContainsKey(fam + "Uninstall") ? jobs[fam + "Uninstall"] : null;
                Check(fam + ": the canister's " + stockJobs + " jobs, every name existing; install lays the coil as the hose, uninstall takes it up as the coil", mine.Count == stockJobs && missing.Count == 0
                    && install != null && uninstall != null && install.strActionCO == stem + "Loose" && install.strStartInstall == stem && Join(install.aLootCOs) == "[" + stem + "]" && Join(uninstall.aLootCOs) == "[" + stem + "Loose]",
                    mine.Count + " " + Join(missing));
                bool worn = true;
                foreach (string f in new[] { "", "Loose" })
                {
                    string cmd = (cos[stem + f].aUpdateCommands ?? new string[0]).FirstOrDefault(x => x.StartsWith("Destructable,"));
                    string dl = cmd == null ? null : cmd.Split(',')[2];
                    string ms = dl != null && loot.ContainsKey(dl) ? Head(loot[dl].aCOs[0]) : null;
                    string to = ms != null && ias.ContainsKey(ms) ? ias[ms].objLootModeSwitch : null;
                    worn &= to != null && loot.ContainsKey(to) && Join(loot[to].aCOs) == "[" + stem + "Dmg" + f + "=1.0x1]";
                }
                Check(fam + ": worn out, each form becomes its damaged form; every form has a list of its own", worn && forms.All(f => loot.ContainsKey(stem + f) && Join(loot[stem + f].aCOs) == "[" + stem + f + "=1.0x1]"));
                Check(fam + ": laid, it offers Uninstall; coiled, Install; damaged, repair", cos[stem].GetJobActions("uninstall").Contains("ACT" + fam + "Uninstall") && cos[stem + "Loose"].aInteractions.Contains("ACT" + fam + "Install")
                    && cos[stem + "Dmg"].GetJobActions("repair").Count > 0 && cos[stem + "DmgLoose"].GetJobActions("repair").Count > 0, Join(cos[stem + "Loose"].aInteractions));
            }
        foreach (string t in cts.Keys.Where(k => k.StartsWith("TIsTsHose", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList())
        {
            string fam = Regex.Match(t, "^TIs(TsHose(" + string.Join("|", hLens.Select(l => l.Key).ToArray()) + ")(" + string.Join("|", hCols.Select(c => c.Key).ToArray()) + "))").Groups[1].Value;
            List<string> acc = Accepted(t);
            Check(t + " accepts only " + fam + " forms", fam.Length > 0 && acc.Count > 0 && acc.All(n => n.StartsWith("Itm" + fam, StringComparison.Ordinal) && forms.Contains(n.Substring(("Itm" + fam).Length))), Join(acc));
        }
        var takenHose = stockInputs.Select(x => new { x.Job, x.Ct, Ours = Accepted(x.Ct).Where(hoseSet.Contains).ToList() }).Where(x => x.Ours.Count > 0).ToList();
        Check("no stock job's part test takes a hose", takenHose.Count == 0, string.Join("; ", takenHose.Take(5).Select(x => x.Job + " " + x.Ct + " " + Join(x.Ours.Take(3))).ToArray()));
        Check("no stock consumer takes a hose for a vessel (TIsAirtightShipCan, TIsRCSValidInput, TIsAirtightNoHuman, TIsRTAO2Installed, TIsValidRCSTankInstalled)",
            new[] { "TIsAirtightShipCan", "TIsRCSValidInput", "TIsAirtightNoHuman", "TIsRTAO2Installed", "TIsValidRCSTankInstalled" }.All(t => !Accepted(t).Any(hoseSet.Contains)));
        Check("a hose is no fitting to the fittings' own lookups (it has no " + "IsTsFitting" + ")", hoseOurs.All(n => !Has(cos[n], "IsTsFitting")));
        // Every piece a laid hose is drawn with, in every colour, comes from a grey picture built in.
        MethodInfo tintName = hm.GetMethod("TintName", BindingFlags.Static | BindingFlags.NonPublic);
        var colourObjs = ((Array)member(hm, null, "Colours")).Cast<object>().ToList();
        var pieceNames = new[] { "ItmTsHoseStraight", "ItmTsHoseCorner", "ItmTsHoseStub", "ItmTsHoseEndBand" }.SelectMany(p => colourObjs.Select(c => (string)tintName.Invoke(null, new[] { p, c }))).ToList();
        var unbuilt = pieceNames.Where(p => fileOf(p) == p || !builtSet.Contains(fileOf(p))).ToList();
        Check("every piece a laid hose is drawn with (" + pieceNames.Count + ": straight, bend, end stub and collar band in each colour) is tinted at load from a grey picture built in, with its normal map",
            unbuilt.Count == 0 && new[] { "ItmTsHoseStraightn", "ItmTsHoseCornern", "ItmTsHoseStubn", "ItmTsHoseEndn" }.All(builtSet.Contains), Join(unbuilt.Take(5)));
        // Shops: where the fittings are sold, one line a length, any colour, each at the figure in AvailabilityModel.HoseEach.
        var hoseEach = ((System.Collections.IEnumerable)dll.GetType("Torchship.AvailabilityModel", true).GetField("HoseEach", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null)).Cast<KeyValuePair<string, double>>().ToDictionary(k => k.Key, k => k.Value);
        var hoseShops = loot.Where(l => l.Key.EndsWith("Inv", StringComparison.Ordinal) && (l.Value.aLoots ?? new string[0]).Any(x => x.Contains("ItmTsHose"))).Select(l => l.Key).ToList();
        bool hoseLines = hoseShops.Count > 0 && hoseShops.SequenceEqual(fitShops.Where(hoseShops.Contains)) && fitShops.All(hoseShops.Contains);
        foreach (string k in hoseShops)
        {
            var mineLines = loot[k].aLoots.Where(x => x.Contains("ItmTsHose")).ToList();
            hoseLines &= mineLines.Count == hLens.Count && hLens.All(l => mineLines.Count(x => x.Split('|').All(p => p.StartsWith("ItmTsHose" + l.Key) && p.EndsWith("Loose=" + hoseEach[l.Key].ToString("0.###", CultureInfo.InvariantCulture) + "x1")) && x.Split('|').Length == hCols.Count) == 1);
        }
        Check("the hoses are sold, coiled, by every list that sells the fittings (" + hoseShops.Count + "): a line a length, each colour at " + string.Join(", ", hoseEach.Select(k => k.Key.ToLowerInvariant() + " " + k.Value.ToString("0.###", CultureInfo.InvariantCulture)).ToArray()), hoseLines, Join(hoseShops.Except(fitShops).Concat(fitShops.Except(hoseShops))));
        Check("the game parses the hose lines", hoseShops.All(k => ((List<List<LootUnit>>)parsed.GetValue(loot[k])).Any(u => u.Any(x => x.strName.StartsWith("ItmTsHose")))));
        Console.WriteLine("      hose figures, as made (for review): length, steps, kg, $, $ damaged, install/uninstall work, repair work, toughness; source");
        foreach (var l in hLens)
        {
            JsonCondOwner f = cos["ItmTsHose" + l.Key + hCols[0].Key], d = cos["ItmTsHose" + l.Key + hCols[0].Key + "Dmg"];
            Console.WriteLine("      " + l.Key + ": " + l.Min + "-" + l.Max + " / " + string.Join(" / ", new[] { Amount(f, "StatMass"), Amount(f, "StatBasePrice"), Amount(d, "StatBasePrice"), Amount(f, "StatInstallProgressMax"), Amount(d, "StatRepairProgressMax"), Amount(f, "StatDamageMax") }
                .Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)).ToArray()) + "; " + member(l.Fig.GetType(), l.Fig, "Source"));
        }
        Console.WriteLine("      colours: " + string.Join(", ", hCols.Select(c => c.Key + " (" + c.Called + ")").ToArray()));

        SleeveChecks(dll, stockInputs.Select(x => x.Ct).Distinct().ToList(), fitShops, parsed);
        ConsoleChecks(dll, parsed, roots);
        ScanChecks(dll, roots);

        // ------------------------------------------------------------ stage B: coolers and radiators
        Console.WriteLine("14. Coolers and radiators");
        Type cm = dll.GetType("Torchship.CoolantModel", true), cp = dll.GetType("Torchship.CoolantParts", true);
        string[] coolerForms = { "Off", "On", "OffLoose", "Dmg", "DmgLoose" };
        var ckinds = ((Array)member(cm, null, "Coolers")).Cast<object>().Select(o => new { Fig = member(o.GetType(), o, "Figures"), W = (int)member(o.GetType(), o, "W"), H = 2, Forms = coolerForms, From = "Cooler01", Watts = (double)member(o.GetType(), o, "Watts"), StockWork = 700.0 })
            .Concat(((Array)member(cm, null, "Radiators")).Cast<object>().Select(o => new { Fig = member(o.GetType(), o, "Figures"), W = (int)member(o.GetType(), o, "W"), H = 2, Forms = forms, From = "RTAN2", Watts = 0.0, StockWork = 0.0 }))
            .Concat(new[] { new { Fig = member(cm, null, "Pump"), W = 1, H = 1, Forms = lpForms, From = "AirPump02", Watts = 120.0, StockWork = 500.0 }, new { Fig = member(cm, null, "Evaporator"), W = 1, H = 3, Forms = lpForms, From = "AirPump02", Watts = 20.0, StockWork = 500.0 } })
            .Select(k => new { Key = (string)member(k.Fig.GetType(), k.Fig, "Key"), Called = (string)member(k.Fig.GetType(), k.Fig, "Called"), k.Fig, k.W, k.H, k.Forms, k.From, k.Watts, k.StockWork }).ToList();
        var coolNames = ckinds.SelectMany(k => k.Forms.Select(f => "ItmTs" + k.Key + f)).Concat(new[] { "ItmTsCanisterNH3Loose" }).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Check(coolNames.Count + " forms: three coolers, six radiators, the radiator pump, the evaporator and the ammonia canister, and no others", coolOurs.SequenceEqual(coolNames) && Field<int>(cp, "Made") == coolNames.Count, Join(coolOurs.Except(coolNames).Concat(coolNames.Except(coolOurs).Select(n => "missing " + n))));
        Check("the sizes are the page's and the pictures': coolers 1x2, 2x2, 3x2; radiators 3x2, 4x2, 6x2 twice; pump 1x1; evaporator 1x3", string.Join(" ", ckinds.Select(k => k.W + "x" + k.H).ToArray()) == "1x2 2x2 3x2 3x2 4x2 6x2 3x2 4x2 6x2 1x1 1x3", string.Join(" ", ckinds.Select(k => k.W + "x" + k.H).ToArray()));
        var fittedKinds = (System.Collections.IDictionary)member(cp, null, "Fitted");
        Check("every fitted form, and no loose one, is known to the link, and the peroxide condenser's", coolNames.All(n => fittedKinds.Contains(n) == !n.EndsWith("Loose")) && fittedKinds.Count == coolNames.Count(n => !n.EndsWith("Loose")) + 3);
        foreach (var k in ckinds)
        {
            string stem = "ItmTs" + k.Key;
            bool cooler = k.From == "Cooler01", radiator = k.From == "RTAN2", boils = k.Key == "Evaporator";
            foreach (string f in k.Forms)
            {
                string n = stem + f;
                JsonCondOwner co; JsonItemDef it;
                if (!cos.TryGetValue(n, out co) || !items.TryGetValue(co.strItemDef ?? "", out it)) { Check(n + " exists with its picture definition", false); continue; }
                bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg"), on = f.StartsWith("On");
                int w = radiator && loose ? k.W / 2 : k.W, wide = w + 2;       // a packed radiator is half as wide, as the stock cooler is
                // Row by row from the top: what the tiles become, what must be there, what must not.
                string[] adds = loose ? Enumerable.Repeat("TILItemAdds", k.H).ToArray() : radiator ? new[] { "TILTsFinAdds", "TILTsRootAdds" } : boils ? new[] { "TILWallDecoAdds", "TILFixtureAdds", "TILFixtureAdds" } : cooler ? new[] { "TILTsCoolerAdds", "TILFixtureAdds" } : new[] { "TILFixtureAdds" };
                string[] reqs = loose ? Enumerable.Repeat("Blank", k.H).ToArray() : radiator ? new[] { "Blank", "TILWall" } : boils ? new[] { "Blank", "TILWall", "TILFloor" } : cooler ? new[] { "TILWall", "Blank" } : new[] { "TILWall" };
                string[] nots = loose ? Enumerable.Repeat("TILItemForbids", k.H).ToArray() : radiator ? new[] { "TILTsFinForbids", "TILTsRootForbids" } : boils ? new[] { "TILWallAndDeco", "TILFixture", "TILObstruction" } : cooler ? new[] { "TILTsCoolerForbids", "TILObstruction" } : new[] { "TILFixture" };
                Func<string[], string[], bool> bordered = (have, want) => have.Length == wide * (k.H + 2) && have.Select((x, i) => new { x, c = i % wide, r = i / wide }).All(x =>
                    x.r == 0 || x.r == k.H + 1 || x.c == 0 || x.c == wide - 1 ? x.x == (cooler && !loose && have == it.aSocketForbids && x.r == k.H + 1 && x.c > 0 && x.c < wide - 1 ? "TILObstruction" : "Blank") : x.x == (radiator && !loose && x.r == 2 && (x.c == 1 || x.c == wide - 2) ? "Blank" : want[x.r - 1]));
                Check(n + ": " + w + "x" + k.H + ", " + (loose ? "loose on the floor" : radiator ? "its root in the middle " + (k.W - 2) + " wall tiles, its fins outside all " + k.W : boils ? "vent outside, stem in the wall, chamber on the floor" : cooler ? "a row in the wall, a row on the floor and clear floor in front" : "all in the wall"),
                    it.nCols == w && it.aSocketAdds.SequenceEqual(adds.SelectMany((a, r) => Enumerable.Range(0, w).Select(c => radiator && !loose && r == 1 && (c == 0 || c == k.W - 1) ? "Blank" : a))) && bordered(it.aSocketReqs, reqs) && bordered(it.aSocketForbids, nots),
                    Join(it.aSocketAdds) + " " + Join(it.aSocketReqs) + " " + Join(it.aSocketForbids));
                bool marked = Has(co, "IsTs" + k.Key) && Has(co, "IsTsCoolant") == !loose && Has(co, "IsInstalled") == !loose && Has(co, "IsDamaged") == dmg && Has(co, "IsCooler") == (cooler && !loose) && Has(co, "IsPowered") == on
                    && Has(co, "IsMechanical") && Has(co, "IsCategoryHVAC") && !Has(co, "IsCategoryLifeSupport") && Conds(co).Select(Head).Distinct().Count() == Conds(co).Length
                    && !new[] { "IsAirtight", "StatVolume", "IsRTA", "IsVesselN2", "IsAirPump", "IsReverse", "IsSlowMode", "IsTsFitting" }.Any(c => Has(co, c)) && !Conds(co).Any(c => c.StartsWith("StatGas"));
                Check(n + ": marked as its kind" + (cooler ? ", fitted also as a cooler for the stock panel" : "") + ", no vessel, no air pump, every mark once", marked, Join(Conds(co)));
                double work = k.StockWork > 0 && !radiator ? fig(k.Fig, "Install") / k.StockWork : 0.0;
                JsonCondOwner like = cos["Itm" + k.From + f];
                bool stats = Amount(co, "StatMass") == fig(k.Fig, "Mass") && Amount(co, "StatBasePrice") == (dmg ? Math.Round(fig(k.Fig, "Price") * 1340.0 / 7360.0) : fig(k.Fig, "Price"))
                    && Amount(co, "StatInstallProgressMax") == fig(k.Fig, "Install") && Amount(co, "StatUninstallProgressMax") == fig(k.Fig, "Install") && (!Has(co, "StatRepairProgressMax") || Amount(co, "StatRepairProgressMax") == fig(k.Fig, "Repair"))
                    && (!Has(like, "StatDismantleProgressMax") || Amount(co, "StatDismantleProgressMax") == Math.Round(Amount(like, "StatDismantleProgressMax") * work)) && Amount(co, "StatDamageMax") == (dmg && !radiator ? Amount(like, "StatDamageMax") : fig(k.Fig, "Damage"));
                Check(n + ": mass, price, work and toughness as its figures", stats, Join(Conds(co).Where(c => c.StartsWith("Stat"))));
                var undefined = Conds(co).Select(Head).Where(c => !conds.ContainsKey(c)).ToList();
                var cmds = (co.aUpdateCommands ?? new string[0]).Select(c => c.Split(',')[0]).ToList();
                Check(n + ": every condition defined, named and described, no gas moved, " + (cooler && on ? "the game's own Heater runs it" : "nothing runs in it"), undefined.Count == 0 && co.strNameFriendly.StartsWith(k.Called) && !string.IsNullOrEmpty(co.strDesc)
                    && !cmds.Contains("GasPump") && !cmds.Contains("GasExchange") && cmds.Contains("Heater") == (cooler && on) && it.aLights != null && it.aLights.Length == 0, Join(undefined) + " " + co.strNameFriendly + " " + Join(co.aUpdateCommands));
                string at = (k.W % 2 == 1 ? "0" : "8") + ",-24", ends = k.W == 1 ? "PowerA,0,8, PowerB,0,8" : k.W == 2 ? "PowerA,-8,8, PowerB,8,8" : "PowerA,-16,8, PowerB,16,8";
                string pts = loose ? "[use,0,0]" : cooler ? "[use," + at + ", LOS," + at + (dmg ? "" : ", " + ends + (on ? ", Cool,0,-8, Heat,0,24" : "")) + "]" : radiator ? "[use," + at + ", LOS," + at + "]"
                    : boils ? (dmg ? "[use,0,-16]" : "[use,0,-16, PowerA,0,0, TsVent,0,16, TsFeed,0,-32]") : dmg ? "[use,0,0]" : "[use,0,0, PowerA,0,0]";
                Check(n + ": its points " + pts, Join(co.mapPoints) == pts, Join(co.mapPoints));
                string pic = stem + (f == "Off" ? "" : on ? "On" : f == "OffLoose" ? "Loose" : f);
                Check(n + ": shows " + pic, it.strImg == pic && co.strPortraitImg == pic && it.strImgNorm == stem + (loose ? "Loosen" : "n") && entries.ContainsKey(pic) && entries.ContainsKey(it.strImgNorm) && (string.IsNullOrEmpty(it.strImgDamaged) || entries.ContainsKey(it.strImgDamaged)), it.strImg + " " + it.strImgNorm + " " + it.strImgDamaged);
            }
            if (radiator) Check(stem + ": packed, half as wide as fitted, as the stock cooler is", items[cos[stem + "Loose"].strItemDef].nCols == k.W / 2 && items[cos[stem + "DmgLoose"].strItemDef].nCols == k.W / 2
                && items[cos["ItmCooler01OffLoose"].strItemDef].nCols * 2 == items[cos["ItmCooler01Off"].strItemDef].nCols);
            // Jobs, as the other families: every stock job, every name existing, nothing stock given back.
            var mine = jobs.Values.Where(j => j.strActionCO != null && k.Forms.Any(f => j.strActionCO == stem + f)).ToList();
            int theirs = jobs.Values.Count(j => j.strActionCO != null && k.Forms.Any(f => j.strActionCO == "Itm" + k.From + f));
            var missing = new List<string>();
            foreach (JsonInstallable job in mine)
            {
                foreach (string c in new[] { job.strActionCO, job.strStartInstall }.Concat(job.aLootCOs ?? new string[0])) if (!string.IsNullOrEmpty(c) && (!cos.ContainsKey(c) || !c.StartsWith(stem))) missing.Add(c);
                foreach (string c in new[] { job.CTThem, job.CTUs, job.CTAllowUs }.Concat((job.aInputs ?? new string[0]).Select(Head)).Concat(job.aToolCTsUse ?? new string[0])) if (c != null && !cts.ContainsKey(c)) missing.Add(c);
                if (!ias.ContainsKey(job.strInteractionTemplate)) missing.Add(job.strInteractionTemplate);
            }
            string working = stem + (radiator ? "" : "Off"), packed = stem + (radiator ? "Loose" : "OffLoose");
            Check(stem + ": the stock part's " + theirs + " jobs, every name existing and its own; it goes in, comes out, breaks and is mended", mine.Count == theirs && missing.Count == 0
                && mine.Any(j => j.strActionCO == packed && j.strStartInstall == working) && mine.Any(j => j.strActionCO == working && Join(j.aLootCOs) == "[" + packed + "]")
                && mine.Any(j => j.strActionCO == stem + "Dmg" && Join(j.aLootCOs) == "[" + working + "]") && mine.Any(j => j.strActionCO == stem + "DmgLoose" && Join(j.aLootCOs) == "[" + packed + "]"), mine.Count + " " + Join(missing));
            if (radiator) Check(stem + ": mended with a heat sink and two pieces of steel", mine.Where(j => j.strName.EndsWith("Repair")).All(j => Join(j.aInputs) == "[TIsHeatSink=1.0x1, TIsScrapSteel=1.0x2]") && mine.Count(j => j.strName.EndsWith("Repair")) == 2);
            bool worn = true;
            foreach (string f in k.Forms.Where(x => !x.StartsWith("Dmg")))
            {
                string cmd = (cos[stem + f].aUpdateCommands ?? new string[0]).FirstOrDefault(x => x.StartsWith("Destructable,"));
                string dl = cmd == null ? null : cmd.Split(',')[2], ms = dl != null && loot.ContainsKey(dl) ? Head(loot[dl].aCOs[0]) : null, to = ms != null && ias.ContainsKey(ms) ? ias[ms].objLootModeSwitch : null;
                worn &= to != null && loot.ContainsKey(to) && Head(loot[to].aCOs[0]) == stem + "Dmg" + (f.EndsWith("Loose") ? "Loose" : "");
            }
            Check(stem + ": worn out, each form becomes its damaged form; every form has a list of its own", worn && k.Forms.All(f => loot.ContainsKey(stem + f) && Head(loot[stem + f].aCOs[0]) == stem + f));
            if (radiator) { Check(stem + ": needs no power", k.Forms.All(f => cos[stem + f].jsonPI == null && !(cos[stem + f].mapPoints ?? new string[0]).Any(p => p.StartsWith("Power")))); continue; }
            string onForm = stem + (cooler ? "On" : "OnG");
            JsonPowerInfo pi;
            Check(stem + ": draws " + k.Watts + " W at its own sockets, and switches between its own forms", DataHandler.dictPowerInfo.TryGetValue("Ts" + k.Key, out pi) && Math.Abs(pi.fAmount * 3600000.0 - k.Watts) < 1e-6 && pi.fOverrideAmount == 0 && cos[working].jsonPI == "Ts" + k.Key && cos[onForm].jsonPI == "Ts" + k.Key
                && pi.aInputPts.All(p => point(cos[working], p) != null && point(cos[onForm], p) != null) && ias[pi.strIntPowerOn].objLootModeSwitch == onForm && ias[pi.strIntPowerOff].objLootModeSwitch == working && Join(cos[onForm].aTickers).Contains("Power"), pi == null ? "no power entry" : pi.fAmount.ToString());
            Check(stem + ": wired as the stock part is, to a thermostat or a switch", new[] { working, onForm }.All(n => Has(cos[n], "IsSignalable") && cos[n].mapGUIPropMaps.Contains("Electrical") && cos[n].aUpdateCommands.Contains("Electrical,Electrical"))
                && (cooler ? cos[onForm].mapGUIPropMaps.Contains("Cooler") && cos[onForm].aInteractions.Contains("GUICooler") : !cos[onForm].aInteractions.Contains("GUIAirPump")), Join(cos[onForm].mapGUIPropMaps) + Join(cos[onForm].aInteractions));
        }
        BackToBackChecks(dll);
        StandChecks(dll);
        FinChecks(dll);
        // Item sets a part's place in the drawing order from its depth: a row in the wall under the wall's depth is never seen.
        Func<string, double> depth = n => { JsonItemDef d; return items.TryGetValue(cos[n].strItemDef, out d) ? d.fZScale : double.NaN; };
        Check("a wall cooler, as a radiator, is drawn at the stock cooler's depth, so the wall covers its wall row", ckinds.Where(k => k.From == "Cooler01" || k.From == "RTAN2").All(k => k.Forms.Where(f => !f.EndsWith("Loose")).All(f => depth("ItmTs" + k.Key + f) == depth("ItmCooler01On")))
            && Math.Abs(depth("ItmCooler01On") - 0.9) < 1e-6 && ckinds.Where(k => k.From == "Cooler01").All(k => depth("ItmTs" + k.Key + "OffLoose") == depth("ItmCooler01OffLoose")));
        foreach (var k in ckinds.Where(x => x.H == 1))
            Check(k.Key + ": all in the wall, it is drawn over the wall and the conduit in it", k.Forms.Where(f => !f.EndsWith("Loose")).All(f => depth("ItmTs" + k.Key + f) > Math.Max(items["ItmConduit00"].fZScale, items["ItmWall1x1"].fZScale)),
                depth("ItmTs" + k.Key + "Off") + " against " + items["ItmWall1x1"].fZScale + " and " + items["ItmConduit00"].fZScale);
        Check("a running cooler is a stock running cooler to the game: IsReadyHeat, StatHeatVol and StatSolidTemp as stock", ckinds.Where(k => k.From == "Cooler01").All(k => new[] { "IsReadyHeat", "StatHeatVol", "StatSolidTemp" }.All(c => Amount(cos["ItmTs" + k.Key + "On"], c) == Amount(cos["ItmCooler01On"], c))));
        string[] evapActs = { "ACTTsEvapOff", "ACTTsEvapAuto", "ACTTsEvapDump" };
        Check("the evaporator is set to OFF, AUTO or DUMP by hand while it is fitted and whole; it starts at AUTO; the settings are saved", evapActs.All(a => ias.ContainsKey(a) && cts.ContainsKey(ias[a].CTTestThem))
            && ckinds.Last().Forms.All(f => evapActs.All(a => cos["ItmTsEvaporator" + f].aInteractions.Contains(a)) == (f == "Off" || f == "OnG")) && conds["IsTsEvapDump"].bPersists && conds["IsOverrideOff"].bPersists && coolOurs.All(n => !Has(cos[n], "IsTsEvapDump") && !Has(cos[n], "IsOverrideOff")));
        HashSet<string> coolSet = new HashSet<string>(coolOurs);
        var takenCool = stockInputs.Select(x => new { x.Job, x.Ct, Ours = Accepted(x.Ct).Where(n => coolSet.Contains(n) && n != "ItmTsCanisterNH3Loose" && n.EndsWith("Loose")).ToList() }).Where(x => x.Ours.Count > 0).ToList();
        Check("no stock job's part test takes a loose cooler, radiator, pump or evaporator", takenCool.Count == 0, string.Join("; ", takenCool.Take(5).Select(x => x.Job + " " + x.Ct + " " + Join(x.Ours.Take(3))).ToArray()));
        foreach (var k in ckinds)
        {
            var tests = cts.Keys.Where(t => Regex.IsMatch(t, "^TIsTs" + k.Key + "(Un)?[Ii]nstalled")).ToList();
            var wrong = tests.Where(t => Accepted(t).Count == 0 || Accepted(t).Any(n => !k.Forms.Contains(n.Substring(Math.Min(n.Length, ("ItmTs" + k.Key).Length))) || !n.StartsWith("ItmTs" + k.Key))).ToList();
            Check("its " + tests.Count + " tests take only the " + k.Called, tests.Count > 0 && wrong.Count == 0, Join(wrong.Select(t => t + Join(Accepted(t)))));
        }
        JsonCondOwner nh3 = cos["ItmTsCanisterNH3Loose"], can01 = cos["ItmCanister01Loose"];
        double nh3Fill = Amount(nh3, "StatGasMolNH3") * 0.008314 * Amount(nh3, "StatGasTemp") / Amount(nh3, "StatVolume");
        Check("the ammonia canister is the stock gas canister in all but its gas, name and price: 228 kg of ammonia, at " + nh3Fill.ToString("0") + " kPa of its 41,400", nh3Fill > 41300 && nh3Fill <= 41410 && Conds(nh3).Count(c => c.StartsWith("StatGasMol")) == 1
            && Conds(nh3).Where(c => !Regex.IsMatch(c, "^Stat(GasMol|BasePrice|Mass)")).SequenceEqual(Conds(can01).Where(c => !Regex.IsMatch(c, "^Stat(GasMol|BasePrice|Mass)"))) && nh3.strItemDef == can01.strItemDef && Amount(nh3, "StatMass") == weights["ItmCanister01Loose"], Join(Conds(nh3)));
        var nh3Jobs = jobs.Values.Where(j => j.strActionCO == "ItmTsCanisterNH3Loose").ToList();
        Check("installed, by the stock canister's own job, it is the stock Gas Canister", nh3Jobs.Count == 1 && nh3Jobs[0].strStartInstall == "ItmCanister01" && Join(nh3Jobs[0].aLootCOs) == "[ItmCanister01]" && nh3Jobs[0].bNoJobMenu && Accepted(Head(nh3Jobs[0].aInputs[0])).Contains("ItmTsCanisterNH3Loose") && nh3.aInteractions.Contains("ACT" + nh3Jobs[0].strName), Join(nh3.aInteractions));
        JsonInstallable picked = Installables.GetJsonInstallable("ItmCanister01");
        Check("Install on an ordinary gas canister asks for a gas canister, not the ammonia one, and takes either", picked != null && picked.strActionCO == "ItmCanister01Loose" && picked.strInteractionName == "ACTCanister01Install" && Accepted(picked.CTThem).Contains("ItmTsCanisterNH3Loose"), picked == null ? "no job" : picked.strName + " " + picked.strActionCO);
        Check("  and the ammonia canister's job is in none of the build menu's lists", Installables.dictJobBuildOptionsListed.Values.All(l => l.Values.All(j => j.strActionCO != "ItmTsCanisterNH3Loose")));
        MethodInfo jobFor = cp.GetMethod("JobFor", BindingFlags.Static | BindingFlags.NonPublic);
        Func<JsonInstallable, string, JsonInstallable> clicked = (j, on) => { j.strPersistentCO = "that one"; return (JsonInstallable)jobFor.Invoke(null, new object[] { j, on }); };
        JsonInstallable forNh3 = clicked(picked.Clone(), "ItmTsCanisterNH3Loose"), forStock = clicked(picked.Clone(), "ItmCanister01Loose"), forTank = clicked(Installables.GetJsonInstallable("ItmRTAN2"), "ItmRTAN2Loose");
        Check("Install on the ammonia canister asks for that ammonia canister, by its own name, and makes the same Gas Canister; on any other thing the job is the game's",
            forNh3.strActionCO == "ItmTsCanisterNH3Loose" && forNh3.strPersistentCO == "that one" && forNh3.strStartInstall == "ItmCanister01" && ias.ContainsKey(forNh3.strInteractionName) && ias[forNh3.strInteractionName].strStartInstall == "ItmCanister01"
            && forStock.strName == picked.strName && forTank.strActionCO == "ItmRTAN2Loose", forNh3.strName + " " + forNh3.strActionCO + " " + forNh3.strInteractionName);
        // The same slip in any other job we copy: no part of the game's may be found under a job of ours, nor a part of ours under two.
        var installs = jobs.Values.Where(j => j.strJobType == "install" && j.strStartInstall != null && j.strBuildType != null).ToList();
        var displaced = installs.Where(j => !j.strActionCO.StartsWith("ItmTs")).Select(j => j.strStartInstall).Distinct().Where(p => { JsonInstallable j = Installables.GetJsonInstallable(p); return j != null && j.strActionCO.StartsWith("ItmTs"); }).ToList();
        var twice = installs.Where(j => j.strActionCO.StartsWith("ItmTs") && j.strActionCO != "ItmTsCanisterNH3Loose").GroupBy(j => j.strStartInstall).Where(g => g.Count() > 1 || !g.Key.StartsWith("ItmTs")).Select(g => g.Key).ToList();
        Check("no other install job of ours takes the place of one of the game's " + installs.Count(j => !j.strActionCO.StartsWith("ItmTs")) + ", or of another of ours", displaced.Count == 0 && twice.Count == 0, Join(displaced) + " " + Join(twice));
        var coolShops = loot.Where(l => l.Key.EndsWith("Inv", StringComparison.Ordinal) && (l.Value.aLoots ?? new string[0]).Any(x => x.Contains("ItmTsCoolerStdOffLoose"))).Select(l => l.Key).ToList();
        Check("every list that sells the fittings sells every one of them, loose and working, and the ammonia (" + coolShops.Count + ")", coolShops.SequenceEqual(fitShops) && coolShops.All(s => coolNames.Where(n => n.EndsWith("Loose") && !n.Contains("Dmg")).All(n => loot[s].aLoots.Count(x => x.Split('|').Any(p => Head(p) == n)) == 1)), Join(coolShops));
        string[] scrap = (string[])cp.GetMethod("ScrapLines", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        Check("K-Leg's Scrap Kiosk gets every damaged one and no working one", scrap.SelectMany(x => x.Split('|')).Select(Head).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(coolNames.Where(n => n.EndsWith("DmgLoose"))), Join(scrap));
        Console.WriteLine("      figures, as made (for review): part, kg, $, $ damaged, install/uninstall work, repair work, toughness, W; source");
        foreach (var k in ckinds)
        {
            JsonCondOwner f = cos["ItmTs" + k.Key + (k.From == "RTAN2" ? "" : "Off")], d = cos["ItmTs" + k.Key + "Dmg"];
            Console.WriteLine("      " + k.Called + ": " + string.Join(" / ", new[] { Amount(f, "StatMass"), Amount(f, "StatBasePrice"), Amount(d, "StatBasePrice"), Amount(f, "StatInstallProgressMax"), Amount(d, "StatRepairProgressMax"), Amount(f, "StatDamageMax"), k.Watts }
                .Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)).ToArray()) + "; " + member(k.Fig.GetType(), k.Fig, "Source"));
        }

        PeroxideChecks(dll, fitShops, conds, stockInputs.Select(x => x.Ct).Distinct().ToList());
        ScoopChecks(dll, conds, stockInputs.Select(x => x.Ct).Distinct().ToList());
        ExtractorChecks(dll, conds, stockInputs.Select(x => x.Ct).Distinct().ToList());
        RailChecks(dll, conds, stockInputs.Select(x => x.Ct).Distinct().ToList());
        RingChecks(dll, conds, stockInputs.Select(x => x.Ct).Distinct().ToList());
        ElectrojetChecks(dll, conds, stockInputs.Select(x => x.Ct).Distinct().ToList());
        Console.WriteLine("15. Regions, and making twice");
        MethodInfo regionOf = prices.GetMethod("RegionOfStation", BindingFlags.Static | BindingFlags.NonPublic);
        Func<string, string> region = st => (string)regionOf.Invoke(null, new object[] { st });
        string[] atc = { "OKLG", "EJDR", "HQCH", "VNCA", "MTRS", "MHNG", "MSUZ", "MVOL", "BCER", "JFTS", "JPTN", "SVIR" };
        Check("every traffic control region is its own region", atc.All(a => region(a) == a), Join(atc.Select(a => a + ":" + region(a))));
        Check("stations in a region's lists are in that region (OKLG_FLOT, VCBR, VORB, EJDR_GEO, BCER_ROOF, MTAM)", region("OKLG_FLOT") == "OKLG" && region("VCBR") == "VNCA" && region("VORB") == "VNCA"
            && region("EJDR_GEO") == "EJDR" && region("BCER_ROOF") == "BCER" && region("MTAM") == "MTRS", Join(new[] { "OKLG_FLOT", "VCBR", "EJDR_GEO", "BCER_ROOF", "MTAM" }.Select(a => a + ":" + region(a))));
        Check("a code placed by an earlier list keeps that region; a region in another's main list stays its own", region("BCRS") == "BCER" && region("JPTN") == "JPTN", "BCRS:" + region("BCRS") + " JPTN:" + region("JPTN"));
        Check("a station in no list has no region (the nearest traffic control is used instead)", region("NOWHERE") == null);
        int before = cos.Count, beforeSold = selling.Count;
        why = Make(true);
        Check("making them twice is refused and changes nothing", why != null && cos.Count == before && loot.Count(l => l.Key.EndsWith("Inv") && l.Value.aLoots.Count(x => x.StartsWith("ItmTsTank1x2N2Loose=")) > 1) == 0, why);
        ConsoleUndrawn(roots, args[0]);
        ConsoleNotSold(dll, roots, args[0]);      // last: it reads the data afresh
        return Finish();
    }

    private static int Finish()
    {
        Console.WriteLine(failed == 0 ? "All " + passed + " equipment checks passed." : failed + " of " + (passed + failed) + " equipment checks FAILED.");
        return failed == 0 ? 0 : 1;
    }
}
