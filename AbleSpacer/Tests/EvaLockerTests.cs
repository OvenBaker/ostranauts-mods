using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Ostranauts.Trading;

// Able Spacer 0.11.15: the EVA suit locker.
// The game's own data files are read with the game's own loader (DataHandler.JsonToData), the locker is made from them
// by the mod's own code (EvaLocker.Make, from the built DLL), and the game's own Installables.Create then turns every
// job into actions, as it does at load. What is checked is what the game would get.
//   1 The four forms: names, footprint and place rules (the Rack 1x2's), price, mass, marks, compartments.
//   2 The compartments: what each kind takes, over every kind of thing in the game; sizes; a suit on its side.
//   3 The jobs and the tests they use: which things each accepts, round trip, every name they use exists.
//   4 Its damage: the switch to its damaged form, as the rack's.
//   5 The game's own wiring of the jobs into actions and the build menu; the rack untouched.
//   6 Sold where the rack is sold; pictures; defining twice.
internal static class EvaLockerTests
{
    private static int passed, failed;
    private static Type locker;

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
        // Simple conditions (conditions_simple) are turned into these by the game at load; the mark it copies is one.
        DataHandler.dictConds["IsRack1x2"] = new JsonCond { strName = "IsRack1x2", strNameFriendly = "Rack 0.66m", strDesc = "[us] [is] a storage rack." };
    }

    private static string Make(bool sell) { return (string)locker.GetMethod("Make", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { sell }); }
    private static T Field<T>(string name) { return (T)locker.GetField(name, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null); }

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

    private static int Main(string[] args)
    {
        if (args.Length < 2) { Console.WriteLine("usage: evalocker-tests.exe <AbleSpacer.dll> <StreamingAssets/data>[:<more data folders>]"); return 2; }
        locker = Assembly.LoadFrom(args[0]).GetType("AbleSpacer.EvaLocker", true);
        string[] roots = args[1].Split(':');
        const string Name = "ItmAsEvaLocker01", Rack = "ItmRack1x201";
        string[] forms = { "", "Loose", "Dmg", "DmgLoose" };

        Load(roots);
        Console.WriteLine("Read " + DataHandler.dictCOs.Count + " kinds of thing, " + DataHandler.dictInstallables.Count + " jobs, " + DataHandler.dictCTs.Count + " tests, " + DataHandler.dictLoot.Count + " loot lists, "
            + DataHandler.dictInteractions.Count + " actions, " + DataHandler.dictSlots.Count + " slots from " + string.Join(", ", roots));
        int rackJobs = DataHandler.dictInstallables.Values.Count(j => j.strActionCO != null && forms.Any(f => j.strActionCO == Rack + f));
        var rackIas = forms.ToDictionary(f => f, f => Join(DataHandler.dictCOs[Rack + f].aInteractions));
        int rackSellers = DataHandler.dictLoot.Count(l => l.Key.EndsWith("Inv", StringComparison.Ordinal) && (l.Value.aLoots ?? new string[0]).Concat(l.Value.aCOs ?? new string[0])
            .Any(x => x.StartsWith("ItmRack1x201Loose=", StringComparison.Ordinal) || x.StartsWith("ItmRandomRackLoose=", StringComparison.Ordinal)));

        string why = Make(true);
        Check("the mod makes the EVA locker from the stock data", why == null, why);
        if (why != null) return Finish();
        var cos = DataHandler.dictCOs; var items = DataHandler.dictItemDefs; var jobs = DataHandler.dictInstallables; var cts = DataHandler.dictCTs; var loot = DataHandler.dictLoot; var ias = DataHandler.dictInteractions;

        Console.WriteLine("1. The four forms");
        foreach (string f in forms)
        {
            JsonCondOwner mine = cos.ContainsKey(Name + f) ? cos[Name + f] : null, rack = cos[Rack + f];
            Check(Name + f + " exists, with a picture definition of its own", mine != null && mine.strItemDef == Name + f && items.ContainsKey(Name + f));
            if (mine == null) continue;
            JsonItemDef it = items[Name + f], rit = items[rack.strItemDef];
            Check(Name + f + ": the Rack 1x2's footprint and place rules", it.nCols == rit.nCols && it.aSocketReqs.SequenceEqual(rit.aSocketReqs) && it.aSocketForbids.SequenceEqual(rit.aSocketForbids) && it.aSocketAdds.SequenceEqual(rit.aSocketAdds));
            Check(Name + f + ": called " + mine.strNameFriendly, mine.strNameFriendly == rack.strNameFriendly.Replace("Rack 1x2", "EVA Suit Locker") && mine.strNameShort == "EVA Locker");
            Check(Name + f + ": price and mass about the rack's (" + Amount(rack, "StatBasePrice") + ", " + Amount(rack, "StatMass") + " kg)",
                Math.Abs(Amount(mine, "StatBasePrice") - Amount(rack, "StatBasePrice")) <= 0.1 * Amount(rack, "StatBasePrice") + 15 && Math.Abs(Amount(mine, "StatMass") - Amount(rack, "StatMass")) <= 1.5,
                Amount(mine, "StatBasePrice") + ", " + Amount(mine, "StatMass"));
            var expect = new HashSet<string>(Conds(rack).Where(c => !c.StartsWith("IsContainer=") && !c.StartsWith("IsRack=") && !c.StartsWith("IsRack1x2=") && !c.StartsWith("StatBasePrice=") && !c.StartsWith("StatMass=")));
            var got = new HashSet<string>(Conds(mine).Where(c => !c.StartsWith("IsAsEvaLocker=") && !c.StartsWith("StatBasePrice=") && !c.StartsWith("StatMass=")));
            Check(Name + f + ": the rack's conditions, less IsContainer, IsRack and IsRack1x2, plus IsAsEvaLocker", got.SetEquals(expect) && Has(mine, "IsAsEvaLocker") && !Has(mine, "IsRack1x2"), Join(Conds(mine)));
            Check(Name + f + ": no inside of its own, nine compartments in a layout, spawned from its pocket list", mine.strContainerCT == null && mine.aSlotsWeHave != null && mine.aSlotsWeHave.Length == 9
                && mine.dictSlotsLayout != null && mine.aSlotsWeHave.All(s => mine.dictSlotsLayout.ContainsKey(s) && DataHandler.dictSlots.ContainsKey(s)) && mine.strLoot != null && loot.ContainsKey(mine.strLoot));
            Check(Name + f + ": the rack's actions, points and drag", Join(mine.aInteractions) == rackIas[f] && Join(mine.mapPoints) == Join(rack.mapPoints) && Join(mine.mapSlotEffects) == Join(rack.mapSlotEffects), Join(mine.aInteractions));
            Check(Name + f + ": hidden from the floor inventory exactly when the rack is", Has(mine, "IsHiddenInv") == Has(rack, "IsHiddenInv"));
        }
        JsonCondOwner fitted = cos[Name];
        var layout = fitted.dictSlotsLayout;
        Check("the layout is three bays side by side, hook above, shelf and clip below, none overlapping",
            Enumerable.Range(0, 3).All(b => layout["pocket_asEvaHook" + (b + 1)].x == b * 44f && layout["pocket_asEvaHook" + (b + 1)].y == 0f
                && layout["pocket_asEvaShelf" + (b + 1)].x == b * 44f && layout["pocket_asEvaShelf" + (b + 1)].y == -20f
                && layout["pocket_asEvaClip" + (b + 1)].x == b * 44f + 20f && layout["pocket_asEvaClip" + (b + 1)].y == -20f));

        Console.WriteLine("2. The compartments");
        string[] pockets = { "PocketAsEvaHook01", "PocketAsEvaShelf01", "PocketAsEvaClip01" };
        Check("the pocket list gives three of each kind", Join(loot[fitted.strLoot].aCOs) == Join(pockets.SelectMany(p => Enumerable.Repeat(p + "=1.0x1", 3))));
        foreach (string p in pockets)
        {
            JsonCondOwner pc = cos[p];
            Check(p + ": a locked system container that slots into its three slots", pc.bSlotLocked && Has(pc, "IsSystem") && Has(pc, "IsContainer") && pc.mapSlotEffects.Length == 6
                && pc.mapSlotEffects.Where((x, i) => i % 2 == 0).All(s => fitted.aSlotsWeHave.Contains(s)) && pc.aInteractions.Length == 0, Join(pc.mapSlotEffects));
        }
        Check("hook 2 x 1, shelf and clip 1 x 1", cos[pockets[0]].nContainerWidth == 2 && cos[pockets[0]].nContainerHeight == 1 && cos[pockets[1]].nContainerWidth == 1 && cos[pockets[1]].nContainerHeight == 1 && cos[pockets[2]].nContainerWidth == 1);
        List<string> hooked = Accepted(cos[pockets[0]].strContainerCT);
        List<string> suits = cos.Where(kv => Has(kv.Value, "IsEVASuit")).Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
        Check("the hook takes every EVA suit (on, off, damaged, every make: " + suits.Count + ") and nothing else", Join(hooked) == Join(suits), Join(hooked.Except(suits)) + " extra");
        Check("the hook takes no pressure suit, helmet or bottle", !hooked.Any(n => Has(cos[n], "IsPSSuit") || Has(cos[n], "IsEVAHelmet") || Has(cos[n], "IsPSHelmet") || Has(cos[n], "IsVesselO2")));
        Check("the shelf is a general one-square store (the game's TIsFitContainerSolid)", cos[pockets[1]].strContainerCT == "TIsFitContainerSolid");
        List<string> shelved = Accepted("TIsFitContainerSolid");
        Check("a pressure suit and every helmet fit the shelf's test", cos.Where(kv => Has(kv.Value, "IsPSSuit") || Has(kv.Value, "IsEVAHelmet")).All(kv => shelved.Contains(kv.Key)));
        Check("the clip takes O2 bottles only (the game's EVA suit bottle test)", cos[pockets[2]].strContainerCT == "TIsFitContainerEVABottle" && Accepted("TIsFitContainerEVABottle").All(n => Has(cos[n], "IsVesselO2")));
        var depth = new Func<string, int>(n => DataHandler.dictSlots[n].nDepth);
        Check("compartments are offered things in the order clips, hooks, shelves (by slot depth, the game's own sort)",
            Enumerable.Range(1, 3).All(i => depth("pocket_asEvaClip" + i) < depth("pocket_asEvaHook" + i) && depth("pocket_asEvaHook" + i) < depth("pocket_asEvaShelf" + i)));
        var grid = new Ostranauts.Inventory.GridLayout(2, 1);
        Check("an EVA suit (2 x 1) has a place on a hook; turned on its side (1 x 2) it has none", grid.FindFirstUnoccupiedTile(2, 1).IsValid() && !grid.FindFirstUnoccupiedTile(1, 2).IsValid());

        Console.WriteLine("3. The jobs and their tests");
        var mineJobs = jobs.Values.Where(j => j.strActionCO != null && j.strActionCO.StartsWith(Name, StringComparison.Ordinal)).ToList();
        Check("as many jobs as the rack has (" + rackJobs + ")", mineJobs.Count == rackJobs, mineJobs.Count.ToString());
        foreach (JsonInstallable job in mineJobs)
        {
            var missing = new List<string>();
            foreach (string co in new[] { job.strActionCO, job.strStartInstall }.Concat(job.aLootCOs ?? new string[0])) if (co != null && !cos.ContainsKey(co)) missing.Add(co);
            foreach (string ct in new[] { job.CTThem, job.CTUs, job.CTAllowUs }.Concat((job.aInputs ?? new string[0]).Select(i => i.Split('=')[0])).Concat(job.aToolCTsUse ?? new string[0])) if (ct != null && !cts.ContainsKey(ct)) missing.Add(ct);
            foreach (string l in new[] { job.strAllowLootCTsUs, job.strAllowLootCTsThem, job.strLootOut }) if (l != null && !loot.ContainsKey(l)) missing.Add(l);
            foreach (string ia in new[] { job.strInteractionTemplate, job.strInteractionTemplate + "Allow" }) if (!ias.ContainsKey(ia)) missing.Add(ia);
            Check(job.strName + ": every name it uses exists, and none is the rack's own form", missing.Count == 0 && !(job.aLootCOs ?? new string[0]).Concat(new[] { job.strStartInstall }).Any(n => n != null && n.StartsWith(Rack, StringComparison.Ordinal)), Join(missing));
            Check(job.strName + ": its progress limit is on what it works on", Amount(cos[job.strActionCO], job.strProgressStat + "Max") > 0 || job.strProgressStat == "StatDamage");
        }
        foreach (string t in cts.Keys.Where(k => k.Contains("AsEvaLocker01")).ToList())
        {
            List<string> acc = Accepted(t);
            Check(t + " accepts only EVA locker forms " + Join(acc), acc.Count > 0 && acc.All(n => n.StartsWith(Name, StringComparison.Ordinal)));
            string theirs = t.Replace("AsEvaLocker01", "Rack1x201");
            List<string> rackAcc = Accepted(theirs);
            Check(theirs + " (the rack's) still accepts no EVA locker", !rackAcc.Any(n => n.StartsWith(Name, StringComparison.Ordinal)), Join(rackAcc));
        }
        JsonInstallable install = jobs["AsEvaLocker01Install"], uninstall = jobs["AsEvaLocker01Uninstall"];
        Check("install works on the loose locker, is in the furniture build menu, and gives the fitted one", install.strActionCO == Name + "Loose" && install.strStartInstall == Name && Join(install.aLootCOs) == "[" + Name + "]" && install.strBuildType == jobs["Rack1x201Install"].strBuildType);
        Check("uninstall gives the loose locker back; same tools and times as the rack", Join(uninstall.aLootCOs) == "[" + Name + "Loose]" && Join(uninstall.aToolCTsUse) == Join(jobs["Rack1x201Uninstall"].aToolCTsUse)
            && Amount(cos[Name], "StatUninstallProgressMax") == Amount(cos[Rack], "StatUninstallProgressMax") && Amount(cos[Name + "Loose"], "StatInstallProgressMax") == Amount(cos[Rack + "Loose"], "StatInstallProgressMax"));
        if (jobs.ContainsKey("Rack1x201Dismantle"))      // (a partial copy of the game's data may lack the dismantle jobs)
            Check("dismantling gives the rack's parts", jobs.ContainsKey("AsEvaLocker01Dismantle") && jobs["AsEvaLocker01Dismantle"].strLootOut == jobs["Rack1x201Dismantle"].strLootOut);

        Console.WriteLine("4. Its damage");
        string dmgCmd = fitted.aUpdateCommands.FirstOrDefault(c => c.StartsWith("Destructable,StatDamage,", StringComparison.Ordinal));
        string dmgLoot = dmgCmd != null ? dmgCmd.Split(',')[2] : null;
        Check("worn out, it runs a damage loot of its own (" + dmgLoot + ")", dmgLoot != null && dmgLoot.Contains("AsEvaLocker01") && loot.ContainsKey(dmgLoot));
        if (dmgLoot != null && loot.ContainsKey(dmgLoot))
        {
            string ms = loot[dmgLoot].aCOs[0].Split('=')[0];
            Check("which switches it with " + ms, ias.ContainsKey(ms) && ias[ms].objLootModeSwitch != null && loot.ContainsKey(ias[ms].objLootModeSwitch));
            if (ias.ContainsKey(ms) && loot.ContainsKey(ias[ms].objLootModeSwitch))
            {
                Loot left = loot[ias[ms].objLootModeSwitch], rackLeft = loot[ias[ms.Replace("AsEvaLocker01", "Rack1x201")].objLootModeSwitch];
                Check("into the damaged locker, with the rack's spare parts", Join(left.aCOs) == "[" + Name + "Dmg=1.0x1]" && Join(left.aLoots) == Join(rackLeft.aLoots), Join(left.aCOs) + " " + Join(left.aLoots));
            }
        }
        Check("the damaged forms break up as the rack's do", cos[Name + "Dmg"].aUpdateCommands.SequenceEqual(cos[Rack + "Dmg"].aUpdateCommands));

        Console.WriteLine("5. The game's own wiring (Installables.Create over every job)");
        foreach (JsonInstallable ji in jobs.Values.ToList()) Installables.Create(ji);
        Check("the fitted locker offers Uninstall and the PDA's tools find it", cos[Name].aInteractions.Contains("ACTAsEvaLocker01Uninstall") && cos[Name].GetJobActions("uninstall").Contains("ACTAsEvaLocker01Uninstall") && cos[Name].GetJobActions("dismantle").Count == cos[Rack].GetJobActions("dismantle").Count, Join(cos[Name].aInteractions));
        Check("the loose locker offers Install", cos[Name + "Loose"].aInteractions.Contains("ACTAsEvaLocker01Install"), Join(cos[Name + "Loose"].aInteractions));
        Check("the damaged locker can be repaired, fitted or loose", cos[Name + "Dmg"].GetJobActions("repair").Count > 0 && cos[Name + "DmgLoose"].GetJobActions("repair").Count > 0);
        Dictionary<string, JsonInstallable> furn;
        Check("the build menu lists it beside the rack", Installables.dictJobBuildOptions.TryGetValue(install.strBuildType, out furn) && furn.ContainsKey(Name) && furn.ContainsKey(Rack));
        Check("the game's install and uninstall output lists give the right form", Join(loot["OutputAsEvaLocker01Install"].aCOs) == "[" + Name + "=1.0x1]" && Join(loot["OutputAsEvaLocker01Uninstall"].aCOs) == "[" + Name + "Loose=1.0x1]");
        foreach (string f in forms)
            Check(Rack + f + " took none of the locker's actions", !cos[Rack + f].aInteractions.Any(i => i.Contains("AsEvaLocker")) && !cos[Name + f].aInteractions.Any(i => i.Contains("Rack1x201")), Join(cos[Rack + f].aInteractions));
        foreach (string f in forms)
        {
            var bad = new List<string>();
            foreach (string cmd in cos[Name + f].aUpdateCommands ?? new string[0])
            {
                string[] p = cmd.Split(',');
                if (p.Length > 3 && p[0] == "Destructable" && Amount(cos[Name + f], p[3]) <= 0) bad.Add(p[3]);
            }
            Check(Name + f + ": every progress check the game wired up has its limit", bad.Count == 0, Join(bad));
        }

        Console.WriteLine("6. Sold, pictured, made once");
        var sellers = loot.Where(l => (l.Value.aLoots ?? new string[0]).Contains(Name + "Loose=1.0x2")).Select(l => l.Key).ToList();
        Check("on the stock list of every trader that sells racks (" + rackSellers + "), two at a time", sellers.Count == rackSellers && rackSellers > 0 && Field<int>("Sold") == rackSellers, Join(sellers));
        Check("the Rakow trader at San Diego is one", !loot.ContainsKey("ItmTraderSanDiegoRakowInv") || sellers.Contains("ItmTraderSanDiegoRakowInv"));
        Check("a self-reference loot list for each form, as the rack has (for trade and the console's spawn)", forms.All(f => loot.ContainsKey(Name + f) && Join(loot[Name + f].aCOs) == "[" + Name + f + "=1.0x1]"));
        var standIn = Field<Dictionary<string, string>>("StandIn");
        var pics = forms.SelectMany(f => new[] { items[Name + f].strImg, items[Name + f].strImgNorm, items[Name + f].strImgDamaged, cos[Name + f].strPortraitImg }).Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
        Check("every picture it asks for is one of its own names, standing in for the rack's " + Join(pics), pics.All(x => x.StartsWith(Name, StringComparison.Ordinal) && standIn.ContainsKey(x + ".png") && standIn[x + ".png"].StartsWith("containers/ItmRack1x201", StringComparison.Ordinal)));
        Check("making it again is refused and changes nothing", Make(true) != null && cos[Name] == fitted);
        Load(roots);
        string off = Make(false);
        Check("with EvaLockersSold off it is made but sold nowhere", off == null && DataHandler.dictCOs.ContainsKey(Name) && !DataHandler.dictLoot.Values.Any(l => (l.aLoots ?? new string[0]).Any(x => x.StartsWith(Name, StringComparison.Ordinal))) && Field<int>("Sold") == 0, off);
        return Finish();
    }

    private static int Finish()
    {
        Console.WriteLine(failed == 0 ? "All " + passed + " EVA locker checks passed." : failed + " of " + (passed + failed) + " EVA locker checks FAILED.");
        return failed == 0 ? 0 : 1;
    }
}
