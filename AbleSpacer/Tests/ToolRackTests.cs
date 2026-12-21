using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Ostranauts.Trading;

// Able Spacer 0.11.18 to 0.11.21: the tool rack.
// The game's own data files are read with the game's own loader (DataHandler.JsonToData), the rack is made from them
// by the mod's own code (ToolRack.Make, from the built DLL), and the game's own Installables.Create then turns every
// job into actions, as it does at load. What is checked is what the game would get.
//   1 The four forms: names, footprint and place rules (the Bulkhead Bin 3x's), price, mass, marks, its grid.
//   2 What it takes: tools only, over every kind of thing in the game.
//   3 The jobs and the tests they use: which things each accepts, round trip, every name they use exists.
//   4 Its damage: the switch to its damaged form, as the bin's.
//   5 The game's own wiring of the jobs into actions and the build menu; the bin untouched.
//   6 Sold where the bin is sold; pictures; not a bin, not a locker; made once; beside the EVA locker.
//   7 The shelf (0.11.21): its slot, its compartment, the loot that gives it, what it takes; 0.11.20's top shelf kept hidden.
//   8 The shelf as drawn on the picture (0.11.21): where each tool goes, worked out by the mod's own code.
//   9 The pictures and the shelf: the shelf lies on the rack, and which pictures have tools painted on.
internal static class ToolRackTests
{
    private static int passed, failed;
    private static Type rack;
    private const string Name = "ItmAsToolRack01", Bin = "ItmStorageBin3x101", Fit = "TIsAsFitToolRack";
    private static readonly string[] Forms = { "", "Loose", "Dmg", "DmgLoose" };
    private const string ShelfSlot = "pocket_asToolShelf", ShelfCo = "PocketAsToolShelf02", ShelfLoot = "ItmPocketsAsToolRack01";
    private static readonly string[] OldShelves = { "pocket_asToolShelf1", "pocket_asToolShelf2", "pocket_asToolShelf3" };
    private const string OldShelfCo = "PocketAsToolShelf01", OldFit = "TIsAsFitToolShelfOld";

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
            Check(Name + f + ": its wall board is the bin's own grid, three by two, for tools (" + Fit + "), with a shelf slot given its compartment by " + ShelfLoot + ", and 0.11.20's three", mine.strContainerCT == Fit && bin.nContainerWidth == 3 && bin.nContainerHeight == 2
                && mine.nContainerWidth == 3 && mine.nContainerHeight == 2 && Has(mine, "IsContainer") && Join(mine.aSlotsWeHave) == Join(new[] { ShelfSlot }.Concat(OldShelves)) && mine.strLoot == ShelfLoot,
                mine.strContainerCT + " " + mine.nContainerWidth + "x" + mine.nContainerHeight + " " + Join(mine.aSlotsWeHave) + " " + mine.strLoot);
            var lay = mine.dictSlotsLayout;
            Check(Name + f + ": its window shows the wall board at the top and the shelf under it, column under column",
                lay != null && lay.Count == 2 && lay.ContainsKey("self") && lay["self"].x == 0f && lay["self"].y == 0f
                && lay.ContainsKey(ShelfSlot) && lay[ShelfSlot].x == 0f && lay[ShelfSlot].y == -36f,
                lay == null ? "(none)" : string.Join(", ", lay.Select(kv => kv.Key + " " + kv.Value.x + "," + kv.Value.y).ToArray()));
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
        cos = DataHandler.dictCOs; loot = DataHandler.dictLoot;

        Console.WriteLine("7. The shelf");
        var slots = DataHandler.dictSlots;
        Check("the shelf slot: one thing, shown, not held in the hands, called Shelf", slots.ContainsKey(ShelfSlot) && slots[ShelfSlot].nItems == 1 && !slots[ShelfSlot].bHide && !slots[ShelfSlot].bHoldSlot && slots[ShelfSlot].strNameFriendly == "Shelf");
        JsonCondOwner shelf = cos.ContainsKey(ShelfCo) ? cos[ShelfCo] : null;
        Check(ShelfCo + ": a locked system compartment, three squares by one, taking what the board takes (" + Fit + ")", shelf != null && shelf.bSlotLocked && Has(shelf, "IsSystem") && Has(shelf, "IsContainer")
            && shelf.strContainerCT == Fit && shelf.nContainerWidth == 3 && shelf.nContainerHeight == 1 && (shelf.aInteractions == null || shelf.aInteractions.Length == 0));
        if (shelf != null)
        {
            Check(ShelfCo + ": fits the shelf slot and nothing else", shelf.mapSlotEffects != null && Join(shelf.mapSlotEffects) == "[" + ShelfSlot + ", Blank]");
            Check("a shelf compartment is not itself something the rack takes (no shelf on a shelf)", !Accepted(Fit).Contains(ShelfCo));
        }
        Check(ShelfLoot + " gives one shelf compartment", loot.ContainsKey(ShelfLoot) && Join(loot[ShelfLoot].aCOs) == "[" + ShelfCo + "=1.0x1]");
        Check("room for nine squares in all, a rack's: six on the wall board, three on the shelf", shelf != null && cos[Name].nContainerWidth * cos[Name].nContainerHeight + shelf.nContainerWidth * shelf.nContainerHeight == 9);
        Check("the board and the shelf take the same tools: the stock tools found in this data and nothing else", Join(Accepted(shelf != null ? shelf.strContainerCT : "?")) == Join(Accepted(Fit)) && Accepted(Fit).Count == Tools.Count(cos.ContainsKey));
        Check("the shelf's own test is the rack's own, so hauling and drops refuse anything but tools there too (Container.AllowedCO and CanFit read it)", shelf != null && shelf.strContainerCT == cos[Name].strContainerCT);
        Check("0.11.20's three top shelf slots are kept, hidden, so a rack saved by 0.11.20 loads with them", OldShelves.All(x => slots.ContainsKey(x) && slots[x].nItems == 1 && slots[x].bHide && !slots[x].bHoldSlot));
        JsonCondOwner oldShelf = cos.ContainsKey(OldShelfCo) ? cos[OldShelfCo] : null;
        Check(OldShelfCo + " (0.11.20's compartment) is kept: one square, fits any of those slots, a locked system compartment", oldShelf != null && oldShelf.bSlotLocked && Has(oldShelf, "IsContainer") && oldShelf.nContainerWidth == 1 && oldShelf.nContainerHeight == 1
            && oldShelf.mapSlotEffects != null && oldShelf.mapSlotEffects.Length == 6 && Enumerable.Range(0, 3).All(i => oldShelf.mapSlotEffects[2 * i] == OldShelves[i] && oldShelf.mapSlotEffects[2 * i + 1] == "Blank"));
        Check("it takes nothing (" + OldFit + "), so nothing new lands in a hidden compartment before its tools are moved to the shelf", oldShelf != null && oldShelf.strContainerCT == OldFit && cts.ContainsKey(OldFit) && Accepted(OldFit).Count == 0, oldShelf != null && cts.ContainsKey(OldFit) ? Join(Accepted(OldFit)) : null);
        Check("no loot gives the old compartment any more", !loot.Values.Any(l => (l.aCOs ?? new string[0]).Any(x => x.StartsWith(OldShelfCo + "=", StringComparison.Ordinal))));

        Console.WriteLine("8. The shelf as drawn");
        Type drawing = dll.GetType("AbleSpacer.ToolShelf", true);
        MethodInfo place = drawing.GetMethod("Place", BindingFlags.Static | BindingFlags.NonPublic);
        Func<string, int> constant = n => (int)rack.GetField(n, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        int sx = constant("ShelfX"), sy = constant("ShelfY"), cw = constant("PlaceW"), ch = constant("PlaceH"), cols = constant("ShelfCols"), rows = constant("ShelfRows"), pw = constant("PicW"), ph = constant("PicH");
        Console.WriteLine("  (shelf x " + sx + " to " + (sx + cols * cw - 1) + ", y " + sy + " to " + (sy + rows * ch - 1) + " of a " + pw + " x " + ph + " picture; a place is " + cw + " x " + ch + ")");
        Check("the wall board is three by two, the rack's grid", constant("BoardCols") == cos[Name].nContainerWidth && constant("BoardRows") == cos[Name].nContainerHeight);
        Check("the shelf is three by one, its compartment's grid", shelf != null && cols == shelf.nContainerWidth && rows == shelf.nContainerHeight);
        Check("the shelf lies over the floor (the picture's bottom 16 rows) inside the cupboard's sides and above its front lip: x 3 to 44, y 16 to 26 of 48 x 32", sx == 3 && sx + cols * cw == 45 && sy == 16 && sy + rows * ch == 27 && pw == 48 && ph == 32 && sy >= ph / 2);
        Func<int, int, int, int, int, int, bool, int[]> at = (c, r, w, h, sw, sh, turned) =>
        {
            object[] a = { c, r, w, h, sw, sh, turned, 0, 0, 0, 0 };
            return (bool)place.Invoke(null, a) ? new[] { (int)a[7], (int)a[8], (int)a[9], (int)a[10] } : null;
        };
        Func<int[], string> box = b => b == null ? "not drawn" : "x " + b[0] + ", y " + b[1] + ", " + b[2] + " x " + b[3];
        int[] drawn;
        drawn = at(0, 0, 1, 1, 16, 15, false);
        Check("a square tool (the drill, 16 x 15 painted) in the left place: 11 x 11, centred: " + box(drawn), drawn != null && drawn.SequenceEqual(new[] { 4, 16, 11, 11 }));
        drawn = at(2, 0, 1, 1, 16, 16, false);
        Check("a square tool in the right place: 11 x 11 at x 32, y 16: " + box(drawn), drawn != null && drawn.SequenceEqual(new[] { 32, 16, 11, 11 }));
        drawn = at(1, 0, 1, 1, 16, 5, false);
        Check("the screwdriver (16 x 5 painted) fills its place's width: 14 x 4, centred in the depth: " + box(drawn), drawn != null && drawn.SequenceEqual(new[] { 17, 19, 14, 4 }));
        drawn = at(0, 0, 2, 1, 30, 16, false);
        Check("the grinder (two squares, 30 x 16 painted) lying along two places: 20 x 11: " + box(drawn), drawn != null && drawn.SequenceEqual(new[] { 7, 16, 20, 11 }));
        drawn = at(1, 0, 2, 1, 30, 16, false);
        Check("the same in the middle and right places: " + box(drawn), drawn != null && drawn.SequenceEqual(new[] { 21, 16, 20, 11 }));
        drawn = at(0, 0, 2, 1, 16, 32, true);
        Check("a tall tool (one square by two, 16 x 32) turned flat along two places: 22 x 11: " + box(drawn), drawn != null && drawn.SequenceEqual(new[] { 6, 16, 22, 11 }));
        Check("a tall tool standing upright (one by two) does not lie on a shelf one square deep, so is not drawn", at(0, 0, 1, 2, 16, 32, false) == null && at(1, 0, 2, 2, 32, 32, false) == null);
        Check("a tool not wholly on the shelf is not drawn (off the right, before the start, below, too long)", at(2, 0, 2, 1, 16, 16, false) == null && at(-1, 0, 1, 1, 16, 16, false) == null && at(0, 1, 1, 1, 16, 16, false) == null && at(0, 0, 4, 1, 16, 16, false) == null);
        int tried = 0, wrong = 0;
        string firstBad = null;
        int[][] sizes = { new[] { 1, 1 }, new[] { 2, 1 }, new[] { 3, 1 }, new[] { 1, 2 }, new[] { 2, 2 } };
        foreach (int[] sz in sizes)
            for (int c = -1; c <= cols; c++)
                for (int r = -1; r <= rows; r++)
                    for (int sw = 1; sw <= 48; sw += 1)
                        for (int sh = 1; sh <= 48; sh += 1)
                            foreach (bool turned in new[] { false, true })
                            {
                                tried++;
                                int[] b = at(c, r, sz[0], sz[1], sw, sh, turned);
                                bool fits = c >= 0 && r >= 0 && c + sz[0] <= cols && r + sz[1] <= rows;
                                int x0 = sx + c * cw, y0 = sy + r * ch, bw = sz[0] * cw, bh = sz[1] * ch, fw = turned ? sh : sw, fh = turned ? sw : sh;
                                bool ok = !fits ? b == null                                                                                                   // not wholly on the shelf: not drawn
                                    : b != null && b[2] >= 1 && b[3] >= 1 && b[0] >= x0 && b[1] >= y0 && b[0] + b[2] <= x0 + bw && b[1] + b[3] <= y0 + bh    // in its own places
                                    && (b[2] == bw || b[3] == bh || (b[2] == fw && b[3] == fh))                                                          // as large as they allow, or as the game draws it
                                    && Math.Abs(b[2] * fh - b[3] * fw) <= Math.Max(fw, fh)                                                                    // in proportion, to a pixel
                                    && Math.Abs((b[0] - x0) * 2 + b[2] - bw) <= 1 && Math.Abs((b[1] - y0) * 2 + b[3] - bh) <= 1;                               // centred
                                if (!ok) { wrong++; if (firstBad == null) firstBad = c + "," + r + " " + sz[0] + "x" + sz[1] + " sprite " + sw + "x" + sh + (turned ? " turned" : "") + ": " + box(b); }
                            }
        Check("every tool, any size of picture up to 48 x 48, any footprint and place, turned or not (" + tried + " cases): on the shelf, in its own places, as large as they allow, in proportion, centred; off it, not drawn", wrong == 0, wrong + " wrong, first " + firstBad);

        Console.WriteLine("9. The pictures and the shelf");
        MethodInfo painted = drawing.GetMethod("IsPainted", BindingFlags.Static | BindingFlags.NonPublic);
        foreach (string pic in new[] { Name, Name + "Dmg" })
        {
            byte[] png;
            using (Stream st = dll.GetManifestResourceStream(pic + ".png")) { png = new byte[st.Length]; st.Read(png, 0, png.Length); }
            int w, h;
            int[] alpha = Alpha(png, out w, out h);
            if (alpha == null) { Check(pic + ".png can be read here (8-bit, not interlaced)", false); continue; }
            int holes = 0;
            for (int y = sy; y < sy + rows * ch; y++) for (int x = sx; x < sx + cols * cw; x++) if (alpha[y * w + x] != 255) holes++;
            Check(pic + ".png (built in): the shelf lies wholly on the rack (every pixel of it opaque), so a tool drawn there never hangs over bare floor", w == pw && h == ph && holes == 0, holes + " clear pixels");
            bool isPainted = (bool)painted.Invoke(null, new object[] { png });
            Console.WriteLine("  (" + pic + ".png built in " + (isPainted ? "has tools painted on: the tools wait for a picture with an empty shelf" : "has an empty shelf: the tools are drawn on it") + ")");
        }
        foreach (string f in new[] { "ItmAsToolRack01.png", "ItmAsToolRack01Dmg.png" })
        {
            string file = Path.Combine("AbleSpacer/art/tool-rack/alt-tiedown", f);
            if (File.Exists(file)) Check("the tie-down board's " + f + " (not chosen) is known to have tools painted on", (bool)painted.Invoke(null, new object[] { File.ReadAllBytes(file) }));
        }
        byte[] loosePng;
        using (Stream st = dll.GetManifestResourceStream(Name + "Loose.png")) { loosePng = new byte[st.Length]; st.Read(loosePng, 0, loosePng.Length); }
        Check("any other picture counts as an empty shelf (the loose picture, say)", !(bool)painted.Invoke(null, new object[] { loosePng }) && !(bool)painted.Invoke(null, new object[] { new byte[] { 1, 2, 3 } }));
        return Finish();
    }

    /// <summary>The alpha of each pixel of a PNG, top row first (8-bit grey, grey and alpha, RGB, palette or RGBA, not interlaced); null otherwise.</summary>
    private static int[] Alpha(byte[] png, out int w, out int h)
    {
        w = h = 0;
        int depth = 0, type = 0, laced = 0, pos = 8;
        MemoryStream idat = new MemoryStream();
        byte[] trns = null;
        Func<int, int> be = i => (png[i] << 24) | (png[i + 1] << 16) | (png[i + 2] << 8) | png[i + 3];
        while (pos + 8 <= png.Length)
        {
            int len = be(pos);
            string kind = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
            if (kind == "IHDR") { w = be(pos + 8); h = be(pos + 12); depth = png[pos + 16]; type = png[pos + 17]; laced = png[pos + 20]; }
            else if (kind == "IDAT") idat.Write(png, pos + 8, len);
            else if (kind == "tRNS") { trns = new byte[len]; Array.Copy(png, pos + 8, trns, 0, len); }
            else if (kind == "IEND") break;
            pos += 12 + len;
        }
        int bpp = type == 6 ? 4 : type == 2 ? 3 : type == 4 ? 2 : type == 0 || type == 3 ? 1 : 0;
        if (depth != 8 || laced != 0 || bpp == 0) return null;
        byte[] z = idat.ToArray();
        MemoryStream raw = new MemoryStream();
        using (var ds = new System.IO.Compression.DeflateStream(new MemoryStream(z, 2, z.Length - 2), System.IO.Compression.CompressionMode.Decompress)) ds.CopyTo(raw);
        byte[] d = raw.ToArray();
        int stride = w * bpp;
        byte[] prev = new byte[stride], cur = new byte[stride];
        int[] alpha = new int[w * h];
        for (int y = 0; y < h; y++)
        {
            int filter = d[y * (stride + 1)];
            Array.Copy(d, y * (stride + 1) + 1, cur, 0, stride);
            for (int i = 0; i < stride; i++)
            {
                int a = i >= bpp ? cur[i - bpp] : 0, b = prev[i], c = i >= bpp ? prev[i - bpp] : 0, v = cur[i];
                if (filter == 1) v += a;
                else if (filter == 2) v += b;
                else if (filter == 3) v += (a + b) / 2;
                else if (filter == 4) { int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c); v += pa <= pb && pa <= pc ? a : pb <= pc ? b : c; }
                cur[i] = (byte)v;
            }
            for (int x = 0; x < w; x++)
                alpha[y * w + x] = type == 6 ? cur[x * 4 + 3] : type == 4 ? cur[x * 2 + 1] : type == 3 ? (trns != null && cur[x] < trns.Length ? trns[cur[x]] : 255) : 255;
            byte[] t = prev; prev = cur; cur = t;
        }
        return alpha;
    }

    private static int Finish()
    {
        Console.WriteLine(failed == 0 ? "All " + passed + " tool rack checks passed." : failed + " of " + (passed + failed) + " tool rack checks FAILED.");
        return failed == 0 ? 0 : 1;
    }
}
