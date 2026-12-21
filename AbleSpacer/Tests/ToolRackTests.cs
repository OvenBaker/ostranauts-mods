using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Ostranauts.Trading;

// Able Spacer 0.11.18: the tool rack.
// The game's own data files are read with the game's own loader (DataHandler.JsonToData), the rack is made from them
// by the mod's own code (ToolRack.Make, from the built DLL), and the game's own Installables.Create then turns every
// job into actions, as it does at load. What is checked is what the game would get.
//   1 The four forms: names, footprint and place rules (the Bulkhead Bin 3x's), price, mass, marks, its grid.
//   2 What it takes: tools only, over every kind of thing in the game.
//   3 The jobs and the tests they use: which things each accepts, round trip, every name they use exists.
//   4 Its damage: the switch to its damaged form, as the bin's.
//   5 The game's own wiring of the jobs into actions and the build menu; the bin untouched.
//   6 Sold where the bin is sold; pictures; not a bin, not a locker; made once; beside the EVA locker.
internal static class ToolRackTests
{
    private static int passed, failed;
    private static Type rack;
    private const string Name = "ItmAsToolRack01", Bin = "ItmStorageBin3x101", Fit = "TIsAsFitToolRack";
    private static readonly string[] Forms = { "", "Loose", "Dmg", "DmgLoose" };

    /// <summary>The stock tools, by the game's own tool tests and categories (see the README): what the rack should take.</summary>
    private static readonly string[] Tools =
    {
        "ItmToolCrowbar01", "ItmToolDrill01", "ItmToolDrill01Dmg", "ItmToolDrillMining01", "ItmToolDrillMining01Dmg", "ItmToolDrillMining02", "ItmToolDrillMining02Dmg",
        "ItmToolFireEx01", "ItmToolGrinder02", "ItmToolGrinder02Dmg", "ItmToolHacksaw01", "ItmToolLaserTorch01", "ItmToolLaserTorch01Dmg", "ItmToolScrewDriver01",
        "ItmToolSolderingIron01", "ItmToolSolderingIron01Dmg", "ItmToolWelder01", "ItmToolWelder01Dmg", "ItmToolWorkLamp01", "ItmToolWorkLamp01On",
    };
    /// <summary>Things near the line that it should not take.</summary>
    private static readonly string[] NotTools =
    {
        "ItmToolFireEx01Dmg", "ItmToolBox01", "ItmToolBox02", "ItmCrate01", "ItmDolly01", "ItmHullPatch01", "ItmExplosiveCharge02", "ItmWeaponCutlass01", "ItmWeaponKatana01",
        "ItmWeaponMachete01", "ItmWeaponGoat01", "ItmBatteryDrill01", "ItmCanisterO2Small",
    };

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) { passed++; Console.WriteLine("  pass  " + name); }
        else { failed++; Console.WriteLine("  FAIL  " + name + (detail == null ? "" : ": " + detail)); }
    }

    /// <summary>Each kind of data from the first of the folders that has it.</summary>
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
        DataHandler.dictSlots = new Dictionary<string, JsonSlot>();
        DataHandler.dictSlotEffects = new Dictionary<string, JsonSlotEffects>();
        DataHandler.dictConds = new Dictionary<string, JsonCond>();
        Read(roots, "condowners", DataHandler.dictCOs);
        Read(roots, "items", DataHandler.dictItemDefs);
        Read(roots, "installables", DataHandler.dictInstallables);
        Read(roots, "condtrigs", DataHandler.dictCTs);
        Read(roots, "loot", DataHandler.dictLoot);
        Read(roots, "interactions", DataHandler.dictInteractions);
        Read(roots, "slots", DataHandler.dictSlots);
        Read(roots, "slot_effects", DataHandler.dictSlotEffects);
        Read(roots, "conditions", DataHandler.dictConds);
        // Simple conditions, made into conditions as the game makes them at load (DataHandler.ParseConditionsSimple): name, friendly name, description, ...
        var simple = new Dictionary<string, JsonSimple>();
        Read(roots, "conditions_simple", simple);
        foreach (JsonSimple js in simple.Values)
            for (int i = 0; js.aValues != null && i + 2 < js.aValues.Length; i += 7)
                if (!DataHandler.dictConds.ContainsKey(js.aValues[i]))
                    DataHandler.dictConds[js.aValues[i]] = new JsonCond { strName = js.aValues[i], strNameFriendly = js.aValues[i + 1], strDesc = js.aValues[i + 2] };
        if (!DataHandler.dictConds.ContainsKey("IsRack1x2")) DataHandler.dictConds["IsRack1x2"] = new JsonCond { strName = "IsRack1x2", strNameFriendly = "Rack 0.66m", strDesc = "[us] [is] a storage rack." };
    }

    private static string Make(Type t, bool sell) { return (string)t.GetMethod("Make", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { sell }); }
    private static T Field<T>(string name) { return (T)rack.GetField(name, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null); }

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
    private static List<string> Accepted(string test)
    {
        CondTrigger ct = DataHandler.dictCTs[test];
        return DataHandler.dictCOs.Where(kv => kv.Value != null && ct.TriggeredDataCO(new DataCO(kv.Value), false)).Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
    }

    /// <summary>Lists that can give that thing: it names it, or one of its picks is a list that can.</summary>
    private static bool Gives(Loot list, string thing, int depth)
    {
        foreach (string line in (list.aLoots ?? new string[0]).Concat(list.aCOs ?? new string[0]))
            foreach (string pick in line.Split('|'))
            {
                string head = pick.Split('=')[0];
                Loot sub;
                if (head == thing) return true;
                if (depth < 3 && DataHandler.dictLoot.TryGetValue(head, out sub) && sub != list && sub.strType == "item" && Gives(sub, thing, depth + 1)) return true;
            }
        return false;
    }

    private static int[] PngSize(byte[] png) { return png == null || png.Length < 24 ? null : new[] { (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19], (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23] }; }

    private static int Main(string[] args)
    {
        if (args.Length < 2) { Console.WriteLine("usage: toolrack-tests.exe <AbleSpacer.dll> <StreamingAssets/data>[:<more data folders>]"); return 2; }
        Assembly dll = Assembly.LoadFrom(args[0]);
        rack = dll.GetType("AbleSpacer.ToolRack", true);
        Type locker = dll.GetType("AbleSpacer.EvaLocker", true);
        string[] roots = args[1].Split(':');

        Load(roots);
        Console.WriteLine("Read " + DataHandler.dictCOs.Count + " kinds of thing, " + DataHandler.dictInstallables.Count + " jobs, " + DataHandler.dictCTs.Count + " tests, " + DataHandler.dictLoot.Count + " loot lists, "
            + DataHandler.dictInteractions.Count + " actions, " + DataHandler.dictConds.Count + " conditions from " + string.Join(", ", roots));
        int binJobs = DataHandler.dictInstallables.Values.Count(j => j.strActionCO != null && Forms.Any(f => j.strActionCO == Bin + f));
        var binIas = Forms.ToDictionary(f => f, f => Join(DataHandler.dictCOs[Bin + f].aInteractions));
        var binSellers = DataHandler.dictLoot.Where(l => l.Key.EndsWith("Inv", StringComparison.Ordinal) && (l.Value.aLoots ?? new string[0]).Concat(l.Value.aCOs ?? new string[0])
            .Any(x => x.Split('|').Any(p => new[] { "ItmStorageBin3x101Loose", "ItmRandomStorageBinLoose", "ItmRandomStorageBin3x1Loose" }.Contains(p.Split('=')[0])))).Select(l => l.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
        List<string> solid = Accepted("TIsFitContainerSolid");

        string why = Make(rack, true);
        Check("the mod makes the tool rack from the stock data", why == null, why);
        if (why != null) return Finish();
        var cos = DataHandler.dictCOs; var items = DataHandler.dictItemDefs; var jobs = DataHandler.dictInstallables; var cts = DataHandler.dictCTs; var loot = DataHandler.dictLoot; var ias = DataHandler.dictInteractions;

        Console.WriteLine("1. The four forms");
        foreach (string f in Forms)
        {
            JsonCondOwner mine = cos.ContainsKey(Name + f) ? cos[Name + f] : null, bin = cos[Bin + f];
            Check(Name + f + " exists, with a picture definition of its own", mine != null && mine.strItemDef == Name + f && items.ContainsKey(Name + f));
            if (mine == null) continue;
            JsonItemDef it = items[Name + f], bit = items[bin.strItemDef];
            Check(Name + f + ": the Bulkhead Bin 3x's footprint and wall-mount rules", it.nCols == bit.nCols && it.aSocketReqs.SequenceEqual(bit.aSocketReqs) && it.aSocketForbids.SequenceEqual(bit.aSocketForbids) && it.aSocketAdds.SequenceEqual(bit.aSocketAdds) && it.fZScale == bit.fZScale);
            Check(Name + f + ": called " + mine.strNameFriendly, mine.strNameFriendly == bin.strNameFriendly.Replace("Bulkhead Bin 3x", "Tool Rack") && mine.strNameShort == "Tool Rack");
            Check(Name + f + ": price and mass about the bin's (" + Amount(bin, "StatBasePrice") + ", " + Amount(bin, "StatMass") + " kg)",
                Math.Abs(Amount(mine, "StatBasePrice") - Amount(bin, "StatBasePrice")) <= 0.1 * Amount(bin, "StatBasePrice") + 15 && Math.Abs(Amount(mine, "StatMass") - Amount(bin, "StatMass")) <= 0.15 * Amount(bin, "StatMass"),
                Amount(mine, "StatBasePrice") + ", " + Amount(mine, "StatMass"));
            var expect = new HashSet<string>(Conds(bin).Where(c => !c.StartsWith("IsStorageBin=") && !c.StartsWith("IsStorageBin3x1=") && !c.StartsWith("StatBasePrice=") && !c.StartsWith("StatMass=")));
            var got = new HashSet<string>(Conds(mine).Where(c => !c.StartsWith("IsAsToolRack=") && !c.StartsWith("StatBasePrice=") && !c.StartsWith("StatMass=")));
            Check(Name + f + ": the bin's conditions, less IsStorageBin and IsStorageBin3x1, plus IsAsToolRack", got.SetEquals(expect) && Has(mine, "IsAsToolRack") && !Has(mine, "IsStorageBin") && !Has(mine, "IsStorageBin3x1"), Join(Conds(mine)));
            Check(Name + f + ": one grid, three by three (the bin's is " + bin.nContainerWidth + " by " + bin.nContainerHeight + "), for tools (" + Fit + ")", mine.strContainerCT == Fit && bin.nContainerWidth == 3 && bin.nContainerHeight == 2
                && mine.nContainerWidth == 3 && mine.nContainerHeight == 3 && Has(mine, "IsContainer") && (mine.aSlotsWeHave == null || mine.aSlotsWeHave.Length == 0), mine.strContainerCT + " " + mine.nContainerWidth + "x" + mine.nContainerHeight);
            Check(Name + f + ": the bin's actions, points and drag", Join(mine.aInteractions) == binIas[f] && Join(mine.mapPoints) == Join(bin.mapPoints) && Join(mine.mapSlotEffects) == Join(bin.mapSlotEffects), Join(mine.aInteractions));
            Check(Name + f + ": hidden from the floor inventory exactly when the bin is; passive (no power) as the bin is", Has(mine, "IsHiddenInv") == Has(bin, "IsHiddenInv") && mine.jsonPI == bin.jsonPI && !Has(mine, "IsPowered"));
        }

        Console.WriteLine("2. What it takes");
        List<string> takes = Accepted(Fit);
        List<string> tools = Tools.Where(cos.ContainsKey).ToList();
        Console.WriteLine("  (takes " + takes.Count + ": " + Join(takes) + ")");
        Check("it takes the stock tools found in this data (" + tools.Count + " of " + Tools.Length + ") and nothing else", Join(takes) == Join(tools.OrderBy(k => k, StringComparer.Ordinal)),
            "extra " + Join(takes.Except(tools)) + ", missing " + Join(tools.Except(takes)));
        Check("it refuses the things near the line: a broken extinguisher, toolboxes, crates, swords, a drill battery, an O2 bottle", NotTools.Where(cos.ContainsKey).All(n => !takes.Contains(n)), Join(NotTools.Where(takes.Contains)));
        Check("everything it takes is in the game's Tools category, handheld, and fits the bin's own test", takes.All(n => Has(cos[n], "IsCategoryTools") && Has(cos[n], "IsHandheld") && solid.Contains(n)), Join(takes.Where(n => !Has(cos[n], "IsCategoryTools") || !Has(cos[n], "IsHandheld") || !solid.Contains(n))));
        Check("nothing it takes is a container (no toolbox or crate to turn it into general storage), a weapon, worn or a bottle",
            !takes.Any(n => Has(cos[n], "IsContainer") || Has(cos[n], "IsCategoryWeapons") || Has(cos[n], "IsEVASuit") || Has(cos[n], "IsPSSuit") || Has(cos[n], "IsEVAHelmet") || Has(cos[n], "IsPSHelmet") || Has(cos[n], "IsVesselO2")
                || (cos[n].mapSlotEffects != null && cos[n].mapSlotEffects.Length > 0 && (cos[n].mapSlotEffects[0].StartsWith("shirt_") || cos[n].mapSlotEffects[0].StartsWith("pants_") || cos[n].mapSlotEffects[0] == "head_out" || cos[n].mapSlotEffects[0].StartsWith("shoe")))));
        var toolTests = jobs.Values.SelectMany(j => j.aToolCTsUse ?? new string[0]).Where(t => t.StartsWith("TIsTool", StringComparison.Ordinal) && cts.ContainsKey(t)).Distinct().OrderBy(t => t, StringComparer.Ordinal).ToList();
        var jobTools = toolTests.SelectMany(Accepted).Distinct().Where(n => solid.Contains(n) && !Has(cos[n], "IsContainer")).ToList();
        Check("it takes every loose thing the game's jobs accept as a tool " + Join(toolTests), jobTools.All(takes.Contains), Join(jobTools.Where(n => !takes.Contains(n))));
        foreach (string trig in new[] { "TIsToolFireExtinguisher", "TIsPryingTool" })
            if (cts.ContainsKey(trig))
                Check("it takes what the game's " + trig + " accepts, if it is sold as a tool", Accepted(trig).Where(n => Has(cos[n], "IsCategoryTools") && solid.Contains(n)).All(takes.Contains));
        Check("it takes far less than the bin (" + solid.Count + " kinds)", takes.Count > 0 && takes.All(solid.Contains) && takes.Count * 10 < solid.Count);
        CondTrigger tool = cts["TIsAsTool"];
        Check("the tool test asks only for conditions the game knows, so the game can describe it " + Join(tool.aReqs), tool.aReqs.Length > 0 && tool.aReqs.All(DataHandler.dictConds.ContainsKey) && !tool.bAND);
        DataHandler.bLoaded = true;
        string rules = null;
        try { rules = cts[Fit].RulesInfo; } catch (Exception e) { rules = "threw " + e.GetType().Name; }
        DataHandler.bLoaded = false;
        Check("the game describes the rack's test without fault: \"" + rules + "\"", rules != null && !rules.StartsWith("threw") && !rules.Contains("MISSING"));

        Console.WriteLine("3. The jobs and their tests");
        var mineJobs = jobs.Values.Where(j => j.strActionCO != null && j.strActionCO.StartsWith(Name, StringComparison.Ordinal)).ToList();
        Check("as many jobs as the bin has (" + binJobs + ")", mineJobs.Count == binJobs && binJobs > 0, mineJobs.Count.ToString());
        foreach (JsonInstallable job in mineJobs)
        {
            var missing = new List<string>();
            foreach (string co in new[] { job.strActionCO, job.strStartInstall }.Concat(job.aLootCOs ?? new string[0])) if (co != null && !cos.ContainsKey(co)) missing.Add(co);
            foreach (string ct in new[] { job.CTThem, job.CTUs, job.CTAllowUs }.Concat((job.aInputs ?? new string[0]).Select(i => i.Split('=')[0])).Concat(job.aToolCTsUse ?? new string[0])) if (ct != null && !cts.ContainsKey(ct)) missing.Add(ct);
            foreach (string l in new[] { job.strAllowLootCTsUs, job.strAllowLootCTsThem, job.strLootOut }) if (l != null && !loot.ContainsKey(l)) missing.Add(l);
            foreach (string ia in new[] { job.strInteractionTemplate, job.strInteractionTemplate + "Allow" }) if (!ias.ContainsKey(ia)) missing.Add(ia);
            Check(job.strName + ": every name it uses exists, and none is the bin's own form", missing.Count == 0 && !(job.aLootCOs ?? new string[0]).Concat(new[] { job.strStartInstall }).Any(n => n != null && n.StartsWith(Bin, StringComparison.Ordinal)), Join(missing));
            Check(job.strName + ": its progress limit is on what it works on", Amount(cos[job.strActionCO], job.strProgressStat + "Max") > 0 || job.strProgressStat == "StatDamage");
        }
        foreach (string t in cts.Keys.Where(k => k.Contains("AsToolRack01")).ToList())
        {
            List<string> acc = Accepted(t);
            Check(t + " accepts only tool rack forms " + Join(acc), acc.Count > 0 && acc.All(n => n.StartsWith(Name, StringComparison.Ordinal)));
            string theirs = t.Replace("AsToolRack01", "StorageBin3x101");
            List<string> binAcc = Accepted(theirs);
            Check(theirs + " (the bin's) still accepts no tool rack", !binAcc.Any(n => n.StartsWith(Name, StringComparison.Ordinal)), Join(binAcc));
        }
        Check("the fitted test knows a working or damaged fitted rack, and nothing else", Join(Accepted("TIsAsToolRack01Installed")) == "[" + Name + ", " + Name + "Dmg]");
        JsonInstallable install = jobs["AsToolRack01Install"], uninstall = jobs["AsToolRack01Uninstall"];
        Check("install works on the loose rack, is in the furniture build menu, and gives the fitted one", install.strActionCO == Name + "Loose" && install.strStartInstall == Name && Join(install.aLootCOs) == "[" + Name + "]" && install.strBuildType == jobs["StorageBin3x101Install"].strBuildType);
        Check("uninstall gives the loose rack back; same tools and times as the bin", Join(uninstall.aLootCOs) == "[" + Name + "Loose]" && Join(uninstall.aToolCTsUse) == Join(jobs["StorageBin3x101Uninstall"].aToolCTsUse)
            && Amount(cos[Name], "StatUninstallProgressMax") == Amount(cos[Bin], "StatUninstallProgressMax") && Amount(cos[Name + "Loose"], "StatInstallProgressMax") == Amount(cos[Bin + "Loose"], "StatInstallProgressMax"));
        if (jobs.ContainsKey("StorageBin3x101Dismantle"))
            Check("dismantling gives the bin's parts", jobs.ContainsKey("AsToolRack01Dismantle") && jobs["AsToolRack01Dismantle"].strLootOut == jobs["StorageBin3x101Dismantle"].strLootOut);
        if (jobs.ContainsKey("StorageBin3x101DmgRepair"))
            Check("repair takes the bin's parts and tools", jobs.ContainsKey("AsToolRack01DmgRepair") && Join(jobs["AsToolRack01DmgRepair"].aInputs) == Join(jobs["StorageBin3x101DmgRepair"].aInputs) && Join(jobs["AsToolRack01DmgRepair"].aToolCTsUse) == Join(jobs["StorageBin3x101DmgRepair"].aToolCTsUse));

        Console.WriteLine("4. Its damage");
        JsonCondOwner fitted = cos[Name];
        string dmgCmd = fitted.aUpdateCommands.FirstOrDefault(c => c.StartsWith("Destructable,StatDamage,", StringComparison.Ordinal));
        string dmgLoot = dmgCmd != null ? dmgCmd.Split(',')[2] : null;
        Check("worn out, it runs a damage loot of its own (" + dmgLoot + ")", dmgLoot != null && dmgLoot.Contains("AsToolRack01") && loot.ContainsKey(dmgLoot));
        if (dmgLoot != null && loot.ContainsKey(dmgLoot))
        {
            string ms = loot[dmgLoot].aCOs[0].Split('=')[0];
            Check("which switches it with " + ms, ias.ContainsKey(ms) && ias[ms].objLootModeSwitch != null && loot.ContainsKey(ias[ms].objLootModeSwitch));
            if (ias.ContainsKey(ms) && loot.ContainsKey(ias[ms].objLootModeSwitch))
            {
                Loot left = loot[ias[ms].objLootModeSwitch], binLeft = loot[ias[ms.Replace("AsToolRack01", "StorageBin3x101")].objLootModeSwitch];
                Check("into the damaged rack, with the bin's spare parts", Join(left.aCOs) == "[" + Name + "Dmg=1.0x1]" && Join(left.aLoots) == Join(binLeft.aLoots), Join(left.aCOs) + " " + Join(left.aLoots));
            }
        }
        Check("the damaged forms break up as the bin's do", cos[Name + "Dmg"].aUpdateCommands.SequenceEqual(cos[Bin + "Dmg"].aUpdateCommands));

        Console.WriteLine("5. The game's own wiring (Installables.Create over every job)");
        foreach (JsonInstallable ji in jobs.Values.ToList()) Installables.Create(ji);
        Check("the fitted rack offers Uninstall and the PDA's tools find it", cos[Name].aInteractions.Contains("ACTAsToolRack01Uninstall") && cos[Name].GetJobActions("uninstall").Contains("ACTAsToolRack01Uninstall") && cos[Name].GetJobActions("dismantle").Count == cos[Bin].GetJobActions("dismantle").Count, Join(cos[Name].aInteractions));
        Check("the loose rack offers Install", cos[Name + "Loose"].aInteractions.Contains("ACTAsToolRack01Install"), Join(cos[Name + "Loose"].aInteractions));
        Check("the damaged rack can be repaired, fitted or loose", cos[Name + "Dmg"].GetJobActions("repair").Count > 0 && cos[Name + "DmgLoose"].GetJobActions("repair").Count > 0);
        Dictionary<string, JsonInstallable> furn;
        Check("the build menu lists it beside the bin", Installables.dictJobBuildOptions.TryGetValue(install.strBuildType, out furn) && furn.ContainsKey(Name) && furn.ContainsKey(Bin));
        Check("the game's install and uninstall output lists give the right form", Join(loot["OutputAsToolRack01Install"].aCOs) == "[" + Name + "=1.0x1]" && Join(loot["OutputAsToolRack01Uninstall"].aCOs) == "[" + Name + "Loose=1.0x1]");
        foreach (string f in Forms)
            Check(Bin + f + " took none of the rack's actions", !cos[Bin + f].aInteractions.Any(i => i.Contains("AsToolRack")) && !cos[Name + f].aInteractions.Any(i => i.Contains("StorageBin3x101")), Join(cos[Bin + f].aInteractions));
        foreach (string f in Forms)
        {
            var bad = new List<string>();
            foreach (string cmd in cos[Name + f].aUpdateCommands ?? new string[0])
            {
                string[] p = cmd.Split(',');
                if (p.Length > 3 && p[0] == "Destructable" && Amount(cos[Name + f], p[3]) <= 0) bad.Add(p[3]);
            }
            Check(Name + f + ": every progress check the game wired up has its limit", bad.Count == 0, Join(bad));
        }

        Console.WriteLine("6. Sold, pictured, known, made once");
        var sellers = loot.Where(l => (l.Value.aLoots ?? new string[0]).Contains(Name + "Loose=1.0x2")).Select(l => l.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
        Check("on the stock list of every trader that sells the bin (" + binSellers.Count + "), two at a time", Join(sellers) == Join(binSellers) && binSellers.Count > 0 && Field<int>("Sold") == binSellers.Count, Join(sellers));
        Check("the Rakow trader at San Diego is one", !loot.ContainsKey("ItmTraderSanDiegoRakowInv") || sellers.Contains("ItmTraderSanDiegoRakowInv"));
        Check("a self-reference loot list for each form, as the bin has (for trade and the console's spawn)", Forms.All(f => loot.ContainsKey(Name + f) && Join(loot[Name + f].aCOs) == "[" + Name + f + "=1.0x1]"));
        var standIn = Field<Dictionary<string, string>>("StandIn");
        var pics = Forms.SelectMany(f => new[] { items[Name + f].strImg, items[Name + f].strImgNorm, items[Name + f].strImgDamaged, cos[Name + f].strPortraitImg }).Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
        Check("every picture it asks for is one of its own names, standing in for the bin's " + Join(pics), pics.Count == 8 && pics.All(x => x.StartsWith(Name, StringComparison.Ordinal) && standIn.ContainsKey(x + ".png") && standIn[x + ".png"].StartsWith("containers/" + Bin, StringComparison.Ordinal)));
        var built = new HashSet<string>(dll.GetManifestResourceNames());
        Check("each is built into the mod", pics.All(x => built.Contains(x + ".png")), Join(pics.Where(x => !built.Contains(x + ".png"))));
        foreach (string x in pics.Where(p => built.Contains(p + ".png")))
        {
            byte[] png;
            using (Stream s = dll.GetManifestResourceStream(x + ".png")) { png = new byte[s.Length]; s.Read(png, 0, png.Length); }
            int[] ours = PngSize(png);
            string stockFile = roots.Select(r => Path.Combine(Path.Combine(Path.GetDirectoryName(r.TrimEnd('/')), "images"), standIn[x + ".png"])).FirstOrDefault(File.Exists);
            int[] theirs = stockFile != null ? PngSize(File.ReadAllBytes(stockFile)) : null;
            bool loose = x.Contains("Loose");
            Check(x + ".png is " + ours[0] + " x " + ours[1] + (theirs != null ? ", as the bin's" : " (the bin's picture is not in this data; the brief's size)"),
                theirs != null ? ours[0] == theirs[0] && ours[1] == theirs[1] : ours[0] == 48 && ours[1] == (loose ? 16 : 32), theirs != null ? theirs[0] + " x " + theirs[1] : null);
        }
        Check("its mark IsAsToolRack is a condition the game knows, on every form", DataHandler.dictConds.ContainsKey("IsAsToolRack") && DataHandler.dictConds["IsAsToolRack"].strNameFriendly == "Tool Rack" && Forms.All(f => Has(cos[Name + f], "IsAsToolRack")));
        Check("not a bin: a cabin's storage test (TIsStorageBinInstalled) does not count it, and still counts the bin", !cts.ContainsKey("TIsStorageBinInstalled") || (!Accepted("TIsStorageBinInstalled").Contains(Name) && Accepted("TIsStorageBinInstalled").Contains(Bin)));
        MethodInfo isLocker = dll.GetType("AbleSpacer.Stowage", true).GetMethod("IsLockerDef", BindingFlags.Static | BindingFlags.NonPublic);
        Check("not a locker for the outfit rules (no claiming, no clothes, suits or bottles put in it); the bin still is", Forms.All(f => !(bool)isLocker.Invoke(null, new object[] { Name + f })) && (bool)isLocker.Invoke(null, new object[] { Bin }));
        Check("making it again is refused and changes nothing", Make(rack, true) != null && cos[Name] == fitted);
        string both = Make(locker, true);
        Check("the EVA suit locker is made beside it, and a kiosk sells both", both == null && cos.ContainsKey("ItmAsEvaLocker01") && (!loot.ContainsKey("ItmFurnishingsKioskVNCAInv") || (loot["ItmFurnishingsKioskVNCAInv"].aLoots.Contains(Name + "Loose=1.0x2") && loot["ItmFurnishingsKioskVNCAInv"].aLoots.Contains("ItmAsEvaLocker01Loose=1.0x2"))), both);
        Load(roots);
        string off = Make(rack, false);
        Check("with ToolRacksSold off it is made but sold nowhere", off == null && DataHandler.dictCOs.ContainsKey(Name) && !DataHandler.dictLoot.Values.Any(l => (l.aLoots ?? new string[0]).Any(x => x.StartsWith(Name, StringComparison.Ordinal))) && Field<int>("Sold") == 0, off);
        return Finish();
    }

    private static int Finish()
    {
        Console.WriteLine(failed == 0 ? "All " + passed + " tool rack checks passed." : failed + " of " + (passed + failed) + " tool rack checks FAILED.");
        return failed == 0 ? 0 : 1;
    }
}
