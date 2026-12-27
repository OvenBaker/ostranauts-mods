using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Ostranauts.Trading;

// The Primary Exterior Airlock can be uninstalled and installed (Torchship/Torch/Game/Airlocks.cs; Quartermaster's until its 0.6.3).
// The game's own data files are read with the game's own loader (DataHandler.JsonToData), the mod's definitions are
// made from them by the mod's own code (Airlocks.Define, from the built DLL), and the game's own Installables.Create
// then turns every job into actions, as it does at load. What is checked is what the game would get.
//   1 The loose primary airlock: what it is made from, what it is called, what it carries.
//   2 The tests the jobs use, run over every kind of thing in the game: which things each one accepts.
//   3 The jobs: what each takes and gives, round trip, tools, and that every name they use exists.
//   4 Progress limits: every job on a primary airlock has its limit on the thing it works on.
//   5 Where it fits: the secondary's place rules.
//   6 The game's own wiring of the jobs into actions, the build menu and the uninstall tool.
//   7 The last-airlock rule: the actions it covers, by the names the game gives them.
//   8 A second definition refused, which is what an older Quartermaster beside this mod meets.
internal static class AirlockTests
{
    private static int passed, failed;
    private static Type airlocks;

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) { passed++; Console.WriteLine("  pass  " + name); }
        else { failed++; Console.WriteLine("  FAIL  " + name + (detail == null ? "" : ": " + detail)); }
    }

    private sealed class Data
    {
        public Dictionary<string, JsonCondOwner> Cos = new Dictionary<string, JsonCondOwner>();
        public Dictionary<string, JsonItemDef> Items = new Dictionary<string, JsonItemDef>();
        public Dictionary<string, JsonInstallable> Jobs = new Dictionary<string, JsonInstallable>();
        public Dictionary<string, CondTrigger> Cts = new Dictionary<string, CondTrigger>();
        public Dictionary<string, Loot> Loot = new Dictionary<string, Loot>();
        public Dictionary<string, JsonInteraction> Ias = new Dictionary<string, JsonInteraction>();
    }

    private static void Read<T>(string folder, Dictionary<string, T> into)
    {
        if (!Directory.Exists(folder)) return;
        foreach (string f in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            DataHandler.JsonToData(f, into);
    }

    private static Data Load(string data)
    {
        Data d = new Data();
        Read(Path.Combine(data, "condowners"), d.Cos);
        Read(Path.Combine(data, "items"), d.Items);
        Read(Path.Combine(data, "installables"), d.Jobs);
        Read(Path.Combine(data, "condtrigs"), d.Cts);
        Read(Path.Combine(data, "loot"), d.Loot);
        Read(Path.Combine(data, "interactions"), d.Ias);
        return d;
    }

    private static string Define(Data d)
    {
        MethodInfo m = airlocks.GetMethod("Define", BindingFlags.Static | BindingFlags.NonPublic);
        return (string)m.Invoke(null, new object[] { d.Cos, d.Items, d.Jobs, d.Cts, d.Loot });
    }

    private static T Field<T>(string name)
    {
        return (T)airlocks.GetField(name, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
    }

    private static string[] Conds(JsonCondOwner co) { return co == null || co.aStartingConds == null ? new string[0] : co.aStartingConds; }
    private static bool Has(JsonCondOwner co, string cond) { return Conds(co).Any(c => c.StartsWith(cond + "=", StringComparison.Ordinal)); }
    private static double Amount(JsonCondOwner co, string cond)
    {
        string line = Conds(co).FirstOrDefault(c => c.StartsWith(cond + "=", StringComparison.Ordinal));
        double v;
        return line != null && double.TryParse(line.Substring(line.LastIndexOf('x') + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0;
    }
    private static string Join(IEnumerable<string> s) { return s == null ? "(none)" : "[" + string.Join(", ", s.ToArray()) + "]"; }

    /// <summary>Every kind of thing in the game that a test accepts, judged on what it starts with, as the game's own grids judge kinds.</summary>
    private static List<string> Accepted(Data d, string test)
    {
        CondTrigger ct = d.Cts[test];
        return d.Cos.Where(kv => kv.Value != null && ct.TriggeredDataCO(new DataCO(kv.Value), false)).Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
    }

    private static int Main(string[] args)
    {
        if (args.Length < 3) { Console.WriteLine("usage: airlock-tests.exe <Torchship.dll> <StreamingAssets/data> <Quartermaster.dll>"); return 2; }
        airlocks = Assembly.LoadFrom(args[0]).GetType("Torchship.Airlocks", true);
        string data = args[1];
        const string Closed = "ItmDockSys02Closed", Open = "ItmDockSys02Open", Loose = "ItmDockSys02Loose";

        DataHandler.dictConds = new Dictionary<string, JsonCond>();   // the tests' failure text looks names up here
        Data d = Load(data);
        Console.WriteLine("Read " + d.Cos.Count + " kinds of thing, " + d.Jobs.Count + " jobs, " + d.Cts.Count + " tests, " + d.Loot.Count + " loot lists, " + d.Ias.Count + " actions from " + data);
        JsonCondOwner stockClosed = d.Cos[Closed];
        string[] stockClosedConds = (string[])stockClosed.aStartingConds.Clone();
        string[] stockForbids = (string[])d.Items[Closed].aSocketForbids.Clone();

        string why = Define(d);
        Check("the mod defines the primary airlock from the stock data", why == null, why);
        if (why != null) return Finish();

        Console.WriteLine("1. The loose primary airlock");
        JsonCondOwner loose = d.Cos[Loose], likeLoose = d.Cos["ItmDockSys03ClosedLoose"];
        Check("its name is not taken for a fitted primary by the game's outline drawing (SilhouetteUtility matches names containing ItmDockSys02Closed or ItmDockSys02Open)",
            !Loose.Contains("ItmDockSys02Closed") && !Loose.Contains("ItmDockSys02Open") && airlocks.GetField("Loose", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null).Equals(Loose));
        Check("it has a picture definition", loose.strItemDef != null && d.Items.ContainsKey(loose.strItemDef));
        Check("its picture is the loose airlock's", d.Items[loose.strItemDef].strImg == d.Items[likeLoose.strItemDef].strImg, d.Items[loose.strItemDef].strImg);
        Check("it is called \"Primary Exterior Airlock (Loose)\", short \"Primary Airlock\"", loose.strNameFriendly == "Primary Exterior Airlock (Loose)" && loose.strNameShort == "Primary Airlock", loose.strNameFriendly + " / " + loose.strNameShort);
        var want = new HashSet<string>(Conds(likeLoose).Where(c => !c.StartsWith("IsTypeB=", StringComparison.Ordinal) && !c.StartsWith("StatBasePrice=", StringComparison.Ordinal)).Concat(new[] { "IsIndestructable=1.0x1" }).Concat(stockClosedConds.Where(c => c.StartsWith("StatBasePrice=", StringComparison.Ordinal))));
        Check("it lists at what the fitted primary does, as the loose secondary does at the fitted secondary's", Amount(loose, "StatBasePrice") == Amount(stockClosed, "StatBasePrice") && Amount(likeLoose, "StatBasePrice") == Amount(d.Cos["ItmDockSys03Closed"], "StatBasePrice"), Amount(loose, "StatBasePrice") + ", " + Amount(likeLoose, "StatBasePrice"));
        Check("it carries the loose secondary's other conditions, less the secondary's IsTypeB, and the fitted primary's mark that it cannot be destroyed", Has(stockClosed, "IsIndestructable") && want.SetEquals(Conds(loose)), Join(Conds(loose)));
        Check("it is a dock system, not installed, not type B", Has(loose, "IsDockSys") && !Has(loose, "IsInstalled") && !Has(loose, "IsTypeB"));
        Check("it has no damage command (the fitted primary has no damaged form either)", loose.aUpdateCommands != null && loose.aUpdateCommands.Length == 0, Join(loose.aUpdateCommands));
        Check("it can be picked up, dropped and dragged like the loose secondary", Join(loose.aInteractions) == Join(likeLoose.aInteractions) && Join(loose.mapSlotEffects) == Join(likeLoose.mapSlotEffects));
        if (d.Loot.ContainsKey("ItmDockSys03ClosedLoose"))
            Check("a self-reference loot list names it, as one names the loose secondary", d.Loot.ContainsKey(Loose) && Join(d.Loot[Loose].aCOs) == "[" + Loose + "=1.0x1]");

        Console.WriteLine("2. The tests, over every kind of thing in the game");
        List<string> fitted = Accepted(d, "TIsDockSys02Installed");
        Check("TIsDockSys02Installed (uninstall) accepts the fitted primary, shut and open, and nothing else", Join(fitted) == Join(new[] { Closed, Open }), Join(fitted));
        List<string> loosed = Accepted(d, "TIsDockSys02Uninstalled");
        Check("TIsDockSys02Uninstalled (install input) accepts the loose primary and nothing else", Join(loosed) == Join(new[] { Loose }), Join(loosed));
        List<string> secondaryFitted = Accepted(d, "TIsDockSys03Installed"), secondaryLoose = Accepted(d, "TIsDockSys03Uninstalled");
        Check("the secondary's tests do not accept any primary", !secondaryFitted.Concat(secondaryLoose).Any(n => n.Contains("DockSys02")), Join(secondaryFitted.Concat(secondaryLoose)));
        List<string> ports = Accepted(d, "TIsDockSysInstalled");
        Check("the game's dock port test (TIsDockSysInstalled) does not count the loose primary", !ports.Contains(Loose) && ports.Contains(Closed) && ports.Contains(Open), Join(ports));
        CondTrigger inUse = d.Cts["TIsDockSys02Installed"];
        Check("uninstall is refused while the port is in use (IsDockSysInUse), as the secondary's is", inUse.aForbids.Contains("IsDockSysInUse") && d.Cts["TIsDockSys03Installed"].aForbids.Contains("IsDockSysInUse"), Join(inUse.aForbids));

        Console.WriteLine("3. The jobs");
        JsonInstallable install = d.Jobs["DockSys02ClosedInstall"], outShut = d.Jobs["DockSys02ClosedUninstall"], outOpen = d.Jobs["DockSys02OpenUninstall"];
        Check("the only job on a loose one is to fit it: none dismantles, scraps or takes it apart", d.Jobs.Values.Where(j => j.strActionCO == Loose).All(j => j.strJobType == "install"));
        Check("install works on the loose primary and gives the stock fitted primary", install.strActionCO == Loose && install.strStartInstall == Closed && Join(install.aLootCOs) == Join(new[] { Closed }), install.strActionCO + " -> " + Join(install.aLootCOs));
        Check("install takes one loose primary as its part", Join(install.aInputs) == "[TIsDockSys02Uninstalled=1.0x1]" && install.CTThem == "TIsDockSys02Uninstalled", Join(install.aInputs));
        Check("install is offered in the build menu with the hull, as the secondary's is", install.strBuildType == d.Jobs["DockSys03ClosedInstall"].strBuildType && install.strJobType == "install");
        Check("uninstall, shut or open, gives the loose primary", outShut.strActionCO == Closed && outOpen.strActionCO == Open && Join(outShut.aLootCOs) == Join(new[] { Loose }) && Join(outOpen.aLootCOs) == Join(new[] { Loose }));
        Check("round trip: uninstall then install gives back the same kind of airlock", d.Jobs.Values.First(j => j.strActionCO == outShut.aLootCOs[0] && j.strJobType == "install").aLootCOs[0] == Closed);
        Check("tools as the secondary's: structure cutter out, welder in", Join(outShut.aToolCTsUse) == Join(d.Jobs["DockSys03ClosedUninstall"].aToolCTsUse) && Join(install.aToolCTsUse) == Join(d.Jobs["DockSys03ClosedInstall"].aToolCTsUse), Join(outShut.aToolCTsUse) + " / " + Join(install.aToolCTsUse));
        foreach (JsonInstallable job in new[] { install, outShut, outOpen })
        {
            var missing = new List<string>();
            foreach (string co in new[] { job.strActionCO, job.strStartInstall }.Concat(job.aLootCOs ?? new string[0])) if (co != null && !d.Cos.ContainsKey(co)) missing.Add(co);
            foreach (string ct in new[] { job.CTThem, job.CTUs, job.CTAllowUs }.Concat((job.aInputs ?? new string[0]).Select(i => i.Split('=')[0])).Concat(job.aToolCTsUse ?? new string[0])) if (ct != null && !d.Cts.ContainsKey(ct)) missing.Add(ct);
            foreach (string l in new[] { job.strAllowLootCTsUs, job.strAllowLootCTsThem, job.strLootOut }) if (l != null && !d.Loot.ContainsKey(l)) missing.Add(l);
            foreach (string ia in new[] { job.strInteractionTemplate, job.strInteractionTemplate + "Allow" }) if (!d.Ias.ContainsKey(ia)) missing.Add(ia);
            Check(job.strName + ": every name it uses exists", missing.Count == 0, Join(missing));
        }

        Console.WriteLine("4. Progress limits");
        var limits = Field<System.Collections.IDictionary>("Limits");
        foreach (JsonInstallable job in d.Jobs.Values.Where(j => j.strActionCO == Closed || j.strActionCO == Open || j.strActionCO == Loose))
        {
            string limit = job.strProgressStat + "Max";
            Check(job.strName + ": " + job.strActionCO + " starts with " + limit, Amount(d.Cos[job.strActionCO], limit) > 0, Join(Conds(d.Cos[job.strActionCO])));
        }
        Check("uninstall limits are the secondary's (1000 here), for old saves too", limits.Contains(Closed) && limits.Contains(Open)
            && ((KeyValuePair<string, double>)limits[Closed]).Value == Amount(d.Cos["ItmDockSys03Closed"], "StatUninstallProgressMax")
            && ((KeyValuePair<string, double>)limits[Closed]).Key == "StatUninstallProgressMax", limits.Count + " limits");
        Check("nothing else on the fitted primary changed", d.Cos[Closed].aStartingConds.Where(c => !c.StartsWith("StatUninstallProgressMax=", StringComparison.Ordinal)).SequenceEqual(stockClosedConds));

        Console.WriteLine("5. Where it fits");
        Check("the primary and secondary are built alike (same footprint and walls)", d.Items[Closed].nCols == d.Items["ItmDockSys03Closed"].nCols && d.Items[Closed].aSocketAdds.SequenceEqual(d.Items["ItmDockSys03Closed"].aSocketAdds));
        Check("the primary now fits where the secondary does", d.Items[Closed].aSocketForbids.SequenceEqual(d.Items["ItmDockSys03Closed"].aSocketForbids) && Field<bool>("SamePlacing"));
        Check("the game's own place rules for the primary did differ (so the swap does something)", !stockForbids.SequenceEqual(d.Items["ItmDockSys03Closed"].aSocketForbids));

        Console.WriteLine("6. The game's own wiring (Installables.Create over every job)");
        DataHandler.dictCOs = d.Cos;
        DataHandler.dictInteractions = d.Ias;
        DataHandler.dictLoot = d.Loot;
        DataHandler.dictCTs = d.Cts;
        DataHandler.dictInstallables = d.Jobs;
        DataHandler.dictInstallables2 = new Dictionary<string, JsonInstallable>();
        foreach (JsonInstallable ji in d.Jobs.Values.ToList()) Installables.Create(ji);
        Check("the fitted primary offers Uninstall, shut and open", d.Cos[Closed].aInteractions.Contains("ACTDockSys02ClosedUninstall") && d.Cos[Open].aInteractions.Contains("ACTDockSys02OpenUninstall"), Join(d.Cos[Closed].aInteractions));
        Check("the PDA's uninstall tool finds it", d.Cos[Closed].GetJobActions("uninstall").Contains("ACTDockSys02ClosedUninstall") && d.Cos[Open].GetJobActions("uninstall").Contains("ACTDockSys02OpenUninstall"));
        Check("the loose primary offers Install", d.Cos[Loose].aInteractions.Contains("ACTDockSys02ClosedInstall"), Join(d.Cos[Loose].aInteractions));
        Check("the loose primary took none of the secondary's actions or jobs", !d.Cos[Loose].aInteractions.Any(i => i.Contains("DockSys03")) && d.Cos[Loose].GetJobActions("dismantle").Count == 0 && d.Cos[Loose].GetJobActions("repair").Count == 0, Join(d.Cos[Loose].aInteractions));
        Check("the loose secondary took none of the primary's", !d.Cos["ItmDockSys03ClosedLoose"].aInteractions.Any(i => i.Contains("DockSys02")), Join(d.Cos["ItmDockSys03ClosedLoose"].aInteractions));
        Dictionary<string, JsonInstallable> hull;
        Check("the build menu lists the primary under the hull, as the game lists the secondary", Installables.dictJobBuildOptions.TryGetValue(install.strBuildType, out hull) && hull.ContainsKey(Closed) && hull[Closed].strName == install.strName && hull.ContainsKey("ItmDockSys03Closed"));
        Check("uninstall gives the loose primary (the game's output list)", d.Loot.ContainsKey("OutputDockSys02ClosedUninstall") && Join(d.Loot["OutputDockSys02ClosedUninstall"].aCOs) == "[" + Loose + "=1.0x1]" && Join(d.Loot["OutputDockSys02OpenUninstall"].aCOs) == "[" + Loose + "=1.0x1]");
        Check("install gives the fitted primary (the game's output list)", Join(d.Loot["OutputDockSys02ClosedInstall"].aCOs) == "[" + Closed + "=1.0x1]");
        Check("the uninstall work is tested on the airlock with TIsDockSys02Installed", d.Ias["ACTDockSys02ClosedUninstallAllow"].CTTestThem == "TIsDockSys02Installed" && d.Ias["ACTDockSys02ClosedUninstall"].CTTestThem == "TIsDockSys02Installed");
        foreach (string co in new[] { Closed, Open, Loose })
        {
            var bad = new List<string>();
            foreach (string cmd in d.Cos[co].aUpdateCommands ?? new string[0])
            {
                string[] p = cmd.Split(',');
                if (p.Length > 3 && p[0] == "Destructable" && Amount(d.Cos[co], p[3]) <= 0) bad.Add(p[3]);
            }
            Check(co + ": every progress check the game wired up has its limit (none finishes the moment it looks)", bad.Count == 0, Join(bad));
        }

        Console.WriteLine("6b. Quartermaster's finishwork: every install and uninstall in the game leads to its own finishing step");
        MethodInfo known = Assembly.LoadFrom(args[2]).GetType("Quartermaster.FinishWork", true).GetMethod("Job", BindingFlags.NonPublic | BindingFlags.Static);
        Func<string, JsonInstallable> behind = a => (JsonInstallable)known.Invoke(null, new object[] { a });
        var unknown = new List<string>(); var noParts = new List<string>(); var noEnd = new List<string>(); var others = new List<string>();
        int jobs = 0;
        foreach (JsonInstallable ji in d.Jobs.Values)
        {
            string act = "ACT" + ji.strName;
            if (!DataHandler.dictInstallables2.ContainsKey(act + "Allow")) continue;
            if (ji.strJobType != "install" && ji.strJobType != "uninstall") { if (behind(act) != null || behind(act + "Allow") != null) others.Add(ji.strName); continue; }
            jobs++;
            if (behind(act) != ji || behind(act + "Allow") != ji) unknown.Add(ji.strName);
            if (ji.strJobType == "install" && (!d.Loot.ContainsKey("FeedItmCT" + act) || !d.Loot["FeedItmCT" + act].aCOs.SequenceEqual(ji.aInputs))) noParts.Add(ji.strName);
            JsonCondOwner on;
            if (!d.Cos.TryGetValue(ji.strActionCO, out on)) continue;           // a make of something: its base is checked
            string[] full = (on.aUpdateCommands ?? new string[0]).Select(c => c.Split(',')).FirstOrDefault(c => c[0] == "Destructable" && c[1] == ji.strProgressStat);
            if (full == null || !d.Loot.ContainsKey(full[2]) || !d.Loot[full[2]].aCOs.All(c => d.Ias.ContainsKey(c.Split('=')[0]) && !string.IsNullOrEmpty(d.Ias[c.Split('=')[0]].objLootModeSwitch))) noEnd.Add(ji.strName);
        }
        Check(jobs + " jobs: each is known from its first step and from the work itself", jobs > 900 && unknown.Count == 0, Join(unknown));
        Check("the primary airlock's own three are among them", new[] { install, outShut, outOpen }.All(j => behind("ACT" + j.strName) == j && behind("ACT" + j.strName + "Allow") == j));
        Check("scrap, dismantle, repair and the rest are not", others.Count == 0 && behind("ACTHaulItem") == null && behind(null) == null, Join(others));
        Check("each install has its list of parts", noParts.Count == 0, Join(noParts));
        Check("each has a finishing step that turns it into something", noEnd.Count == 0, Join(noEnd));

        Console.WriteLine("7. The last-airlock rule");
        var removals = Field<HashSet<string>>("Removals");
        string[] covered = { "DockSys02ClosedUninstall", "DockSys02OpenUninstall", "DockSys03ClosedUninstall", "DockSys03OpenUninstall", "DockSys03ClosedDmgUninstall",
                             "DockSys03ClosedDismantle", "DockSys03OpenDismantle", "DockSys03ClosedDmgScrap" };
        var expect = new HashSet<string>(covered.Where(n => d.Jobs.ContainsKey(n)).SelectMany(n => new[] { "ACT" + n, "ACT" + n + "Allow" }));
        Check("it covers every uninstall, dismantle and scrap of a fitted airlock (" + expect.Count / 2 + " jobs), and nothing else", removals.SetEquals(expect), Join(removals.Except(expect)) + " extra, " + Join(expect.Except(removals)) + " missing");
        var unmade = removals.Where(n => !d.Ias.ContainsKey(n)).ToList();
        Check("every action it covers is one the game made, by the same name", unmade.Count == 0, Join(unmade));

        Console.WriteLine("8. Defining twice");
        Check("defining again on the same data is refused and changes nothing", Define(d) != null && d.Jobs["DockSys02ClosedUninstall"] == outShut && d.Cos[Loose] == loose);
        return Finish();
    }

    private static int Finish()
    {
        Console.WriteLine((failed == 0 ? "All " + passed + " airlock checks passed." : failed + " of " + (passed + failed) + " airlock checks FAILED."));
        return failed == 0 ? 0 : 1;
    }
}
