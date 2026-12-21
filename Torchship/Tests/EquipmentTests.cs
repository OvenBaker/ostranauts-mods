using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Ostranauts.Trading;

// Torchship 0.2.0: the stage A equipment, milestone 1 (tanks, designations, station fill marks, shop stock).
// The game's own data files are read with the game's own loader (DataHandler.JsonToData), the tanks are made from them
// by the mod's own code (Equipment.Make, from the built DLL), and the game's own Installables.Create then turns every job
// into actions, as it does at load. What is checked is what the game would get. Nothing here runs the game.
//   1 The forms: names, footprints, place rules, stats, marks, gas, every condition defined.
//   2 Safety: no stock job takes one of our tanks as its part; no job of ours takes a stock thing.
//   3 The jobs and the tests they use; the damage switches.
//   4 The game's own wiring of the jobs into actions.
//   5 Designation and station fill actions; the designation table round trip.
//   6 Shops: where sold, one line a size, the roll.
//   7 Pictures: every name the game will ask for has an answer; the art manifest agrees; the built-in placeholder's size.
//   8 Regions: every kiosk station's region; making twice changes nothing.
internal static class EquipmentTests
{
    private static int passed, failed;
    private static Type equipment, prices;

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) { passed++; Console.WriteLine("  pass  " + name); }
        else { failed++; Console.WriteLine("  FAIL  " + name + (detail == null ? "" : ": " + detail)); }
    }

    private static void Read<T>(string[] roots, string kind, Dictionary<string, T> into)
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

    private static void Load(string[] roots)
    {
        DataHandler.dictCOs = new Dictionary<string, JsonCondOwner>();
        DataHandler.dictItemDefs = new Dictionary<string, JsonItemDef>();
        DataHandler.dictInstallables = new Dictionary<string, JsonInstallable>();
        DataHandler.dictInstallables2 = new Dictionary<string, JsonInstallable>();
        DataHandler.dictCTs = new Dictionary<string, CondTrigger>();
        DataHandler.dictLoot = new Dictionary<string, Loot>();
        DataHandler.dictInteractions = new Dictionary<string, JsonInteraction>();
        DataHandler.dictConds = new Dictionary<string, JsonCond>();
        DataHandler.dictSlots = new Dictionary<string, JsonSlot>();
        DataHandler.dictSlotEffects = new Dictionary<string, JsonSlotEffects>();
        Read(roots, "condowners", DataHandler.dictCOs);
        Read(roots, "items", DataHandler.dictItemDefs);
        Read(roots, "installables", DataHandler.dictInstallables);
        Read(roots, "condtrigs", DataHandler.dictCTs);
        Read(roots, "loot", DataHandler.dictLoot);
        Read(roots, "interactions", DataHandler.dictInteractions);
        Read(roots, "conditions", DataHandler.dictConds);
        // The simple conditions (IsRTA, IsVesselO2 and the like), turned into conditions by the game's own step.
        Dictionary<string, JsonSimple> simple = new Dictionary<string, JsonSimple>();
        Read(roots, "conditions_simple", simple);
        typeof(DataHandler).GetMethod("ParseConditionsSimple", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { simple });
    }

    private static string Make(bool sell) { return (string)equipment.GetMethod("Make", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { sell }); }
    private static T Field<T>(Type t, string name) { return (T)t.GetField(name, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null); }

    private static string[] Conds(JsonCondOwner co) { return co == null || co.aStartingConds == null ? new string[0] : co.aStartingConds; }
    private static bool Has(JsonCondOwner co, string cond) { return Conds(co).Any(c => c.StartsWith(cond + "=", StringComparison.Ordinal)); }
    private static double Amount(JsonCondOwner co, string cond)
    {
        string line = Conds(co).FirstOrDefault(c => c.StartsWith(cond + "=", StringComparison.Ordinal));
        double v;
        return line != null && double.TryParse(line.Substring(line.LastIndexOf('x') + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : double.NaN;
    }
    private static string Head(string line) { int eq = line == null ? -1 : line.IndexOf('='); return eq >= 0 ? line.Substring(0, eq) : line; }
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

    private static int Main(string[] args)
    {
        if (args.Length < 3) { Console.WriteLine("usage: equipment-tests.exe <Torchship.dll> <StreamingAssets/data>[:<more data folders>] <ART-MANIFEST.json> [refuse]"); return 2; }
        Assembly dll = Assembly.LoadFrom(args[0]);
        equipment = dll.GetType("Torchship.Equipment", true);
        prices = dll.GetType("Torchship.RegionalPrices", true);
        string[] roots = args[1].Split(':');
        string manifest = Regex.Replace(File.ReadAllText(args[2]), @"\s+", " ");
        string[] forms = { "", "Loose", "Dmg", "DmgLoose" };
        string[] sizes = { "1x2", "2x2", "1x3", "3x5" };
        int[][] feet = { new[] { 1, 2 }, new[] { 2, 2 }, new[] { 1, 3 }, new[] { 3, 5 } };
        double[] volumes = { 1.75, 3.9, 2.5, 12.4 };
        string[] gases = { "O2", "N2", "CO2", "Gas" };
        string[] marks = { "IsVesselO2", "IsVesselN2", "IsVesselCO2", "IsTsVesselGas" };
        const string Stock = "ItmRTAN2";

        Load(roots);
        Console.WriteLine("Read " + DataHandler.dictCOs.Count + " kinds of thing, " + DataHandler.dictInstallables.Count + " jobs, " + DataHandler.dictCTs.Count + " tests, " + DataHandler.dictLoot.Count + " loot lists, "
            + DataHandler.dictInteractions.Count + " actions, " + DataHandler.dictConds.Count + " conditions from " + string.Join(", ", roots));
        var cos = DataHandler.dictCOs; var items = DataHandler.dictItemDefs; var jobs = DataHandler.dictInstallables; var cts = DataHandler.dictCTs; var loot = DataHandler.dictLoot; var ias = DataHandler.dictInteractions; var conds = DataHandler.dictConds;
        int stockJobs = jobs.Values.Count(j => j.strActionCO != null && forms.Any(f => j.strActionCO == Stock + f));
        HashSet<string> stockNames = new HashSet<string>(cos.Keys);
        var stockInputs = jobs.Values.Where(j => j.aInputs != null).SelectMany(j => j.aInputs.Select(i => new { Job = j.strName, Ct = Head(i) })).Where(x => x.Ct != null && cts.ContainsKey(x.Ct)).ToList();
        var canisterActs = new[] { "ItmCanister01", "ItmRTAO2", "ItmRTAN2", "ItmRTACO2" }.SelectMany(n => forms.Select(f => n + f)).Where(cos.ContainsKey).ToDictionary(n => n, n => Join(cos[n].aInteractions));
        int sellers = loot.Count(l => l.Key.EndsWith("Inv", StringComparison.Ordinal));

        string[] counts = { cos.Count + " " + items.Count + " " + jobs.Count + " " + cts.Count + " " + loot.Count + " " + ias.Count + " " + conds.Count };
        string shops = string.Join(";", loot.Where(l => l.Key.EndsWith("Inv")).Select(l => l.Key + Join(l.Value.aLoots)).ToArray());
        string why = Make(true);
        if (args.Length > 3 && args[3] == "refuse")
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
            return Finish();
        }
        Check("the mod makes the tanks from the stock data", why == null, why);
        if (why != null) return Finish();
        List<string> ours = cos.Keys.Where(k => k.StartsWith("ItmTs", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList();
        HashSet<string> ourSet = new HashSet<string>(ours);

        Console.WriteLine("1. The forms");
        Check("64 forms: four sizes, four designations, four forms each", ours.Count == 64, ours.Count.ToString());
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
                    Check(n + ": " + w + "x" + h + " footprint and the canister's place rules", foot && place, Join(it.aSocketReqs) + " " + Join(it.aSocketForbids));
                    bool marked = Has(co, "IsTsTank") && Has(co, "IsTsTank" + sizes[si]) && Has(co, marks[gi]) && !Has(co, "IsRTA") && !Has(co, "IsVessel01") && !Has(co, "IsOversized")
                        && marks.Where((m, i) => i != gi).All(m => !Has(co, m)) && Has(co, "IsDamaged") == dmg && Has(co, "IsInstalled") == !loose && Has(co, "IsCumbersome") == loose && Has(co, "IsAirtight");
                    Check(n + ": marked as ours, its size and its designation, not as the stock canister", marked, Join(Conds(co)));
                    double scale = volumes[si] / 0.787;
                    bool stats = Amount(co, "StatVolume") == volumes[si] && Amount(co, "StatGasPressureMax") == 41400 && Amount(co, "StatMass") == Math.Round(115 * scale)
                        && Amount(co, "StatBasePrice") == Math.Round((dmg ? 53 : 410) * scale) && Amount(co, "StatInstallProgressMax") > Amount(like, "StatInstallProgressMax")
                        && Amount(co, "StatDamageMax") >= Amount(like, "StatDamageMax");
                    Check(n + ": " + volumes[si] + " m3 at 41.4 MPa; mass, price and work scaled from the canister", stats,
                        Amount(co, "StatVolume") + " " + Amount(co, "StatMass") + " " + Amount(co, "StatBasePrice"));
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
            && canisterActs.Keys.Where(n => n.Contains("Dmg")).All(n => !cos[n].aInteractions.Any(a => a.StartsWith("ACTTs"))));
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
        var standIn = Field<Dictionary<string, string>>(equipment, "StandIn");
        var asked = new HashSet<string>();
        foreach (string n in ours)
        {
            JsonItemDef it = items[n];
            foreach (string p in new[] { it.strImg, it.strImgNorm, it.strImgDamaged, cos[n].strPortraitImg }) if (!string.IsNullOrEmpty(p)) asked.Add(p);
        }
        var stockPics = new HashSet<string>(items.Values.Where(i => !i.strName.StartsWith("ItmTs")).SelectMany(i => new[] { i.strImg, i.strImgNorm, i.strImgDamaged }).Where(p => !string.IsNullOrEmpty(p)));
        var unanswered = asked.Where(p => !p.StartsWith("ItmTs") || !standIn.ContainsKey(p + ".png") || !stockPics.Contains(standIn[p + ".png"].Replace(".png", ""))).ToList();
        Check("every picture the game will ask for (" + asked.Count + ") is ours and has a stock stand-in until it is drawn", unanswered.Count == 0, Join(unanswered.Take(5)));
        var entries = Regex.Matches(manifest, "\"file\": \"(?<f>[^\"]+)\"[^}]*?\"footprint_tiles\": \\[ ?(?<w>\\d+), (?<h>\\d+) ?\\], \"pixels\": \\[ ?(?<pw>\\d+), (?<ph>\\d+) ?\\]")
            .Cast<Match>().ToDictionary(m => m.Groups["f"].Value, m => new[] { int.Parse(m.Groups["w"].Value), int.Parse(m.Groups["h"].Value), int.Parse(m.Groups["pw"].Value), int.Parse(m.Groups["ph"].Value) });
        var offManifest = new List<string>();
        foreach (string p in asked)
        {
            int[] e;
            string size = Regex.Match(p, @"\d+x\d+").Value;
            int si = Array.IndexOf(sizes, size);
            if (si < 0 || !entries.TryGetValue(p, out e) || e[0] != feet[si][0] || e[1] != feet[si][1] || e[2] != 16 * feet[si][0] || e[3] != 16 * feet[si][1]) offManifest.Add(p);
        }
        Check("the art manifest lists every one, at its footprint and 16 pixels a tile", offManifest.Count == 0, Join(offManifest.Take(5)));
        string[] built = dll.GetManifestResourceNames().Where(r => r.StartsWith("ItmTs")).OrderBy(r => r, StringComparer.Ordinal).ToArray();
        var misfit = new List<string>();
        int drawn = 0;
        foreach (string r in built)
        {
            using (Stream s = dll.GetManifestResourceStream(r))
            {
                byte[] head = new byte[24]; s.Read(head, 0, 24);
                int pw = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19], ph = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
                string n = r.EndsWith(".png") ? r.Substring(0, r.Length - 4) : r;
                int[] e;
                if (!entries.TryGetValue(n, out e) || e[2] != pw || e[3] != ph) misfit.Add(r + " " + pw + "x" + ph);
                if (asked.Contains(n)) drawn++;
            }
        }
        // Pictures for later milestones' parts may be built in before their parts exist: the manifest is the check for those.
        Check("pictures built into the DLL (" + built.Length + ") are all in the art manifest, at the size it gives", built.Length > 0 && misfit.Count == 0, Join(misfit.Take(5)));
        Console.WriteLine("      drawn: " + drawn + " of the " + asked.Count + " pictures the tanks ask for are built in; the rest show their stand-ins");

        Console.WriteLine("8. Regions, and making twice");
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
        return Finish();
    }

    private static int Finish()
    {
        Console.WriteLine(failed == 0 ? "All " + passed + " equipment checks passed." : failed + " of " + (passed + failed) + " equipment checks FAILED.");
        return failed == 0 ? 0 : 1;
    }
}
