using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Ostranauts.Trading;

// The nav console with several panels (0.9.0): its definitions, as the game would get them, and the stock console's, which
// must be as they were. Part of EquipmentTests (its helpers, and the game's data already read and made). Which chip is on
// which panel is checked in Torchship/Torch/Tests/ConsoleTests.cs.
internal static partial class EquipmentTests
{
    private const string StockNav = "ItmStationNav", OurNav = "ItmTsStationNav2", PolarisShop = "ItmTraderSanDiegoPolarisInv";
    private static readonly string[] NavForms = { "", "Off", "Loose", "Dmg", "DmgLoose" };
    private static readonly string[] NavJobTests = { "TIsStationNavInstalled", "TIsStationNavInstalledDmg", "TIsStationNavUninstalled" };

    private static Dictionary<string, string> navBefore, navAfter;
    private static Dictionary<string, string> navTaken;
    private static HashSet<string> navTests;

    /// <summary>Everything a definition holds, written out, to tell whether it has changed.</summary>
    private static string Dump(object o)
    {
        if (o == null) return "-";
        if (o is string || o.GetType().IsPrimitive || o is Enum) return Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture);
        IEnumerable list = o as IEnumerable;
        if (list != null) return "[" + string.Join("|", list.Cast<object>().Select(Dump).ToArray()) + "]";
        if (o.GetType().Namespace == "System" || o.GetType().Namespace == "UnityEngine") return o.ToString();
        return "{" + string.Join(";", o.GetType().GetProperties().Where(p => p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0).Select(p => p.Name + "=" + Dump(p.GetValue(o, null)))
            .Concat(o.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public).Select(f => f.Name + "=" + Dump(f.GetValue(o)))).ToArray()) + "}";
    }

    private static Dictionary<string, string> StockConsole()
    {
        Dictionary<string, string> all = new Dictionary<string, string>();
        Func<string, bool> nav = n => n != null && n.Contains("StationNav") && !n.Contains("TsStationNav");
        foreach (var c in DataHandler.dictCOs) if (nav(c.Key)) all["thing " + c.Key] = Dump(c.Value);
        foreach (var c in DataHandler.dictItemDefs) if (nav(c.Key)) all["item " + c.Key] = Dump(c.Value);
        foreach (var c in DataHandler.dictInstallables) if (nav(c.Key) || nav(c.Value.strActionCO)) if (!c.Key.Contains("TsStationNav")) all["job " + c.Key] = Dump(c.Value);
        foreach (var c in DataHandler.dictLoot) if (nav(c.Key)) all["list " + c.Key] = Dump(c.Value.aCOs) + Dump(c.Value.aLoots) + c.Value.bSuppress + c.Value.strType;
        foreach (var c in DataHandler.dictInteractions) if (nav(c.Key)) all["action " + c.Key] = Dump(c.Value);
        foreach (var c in DataHandler.dictPowerInfo) if (nav(c.Key)) all["power " + c.Key] = Dump(c.Value);
        foreach (var c in DataHandler.dictCTs) if (nav(c.Key)) all["test " + c.Key] = Dump(c.Value.aReqs) + Dump(c.Value.aTriggers) + Dump(c.Value.aTriggersForbid) + (NavJobTests.Contains(c.Key) ? "" : Dump(c.Value.aForbids)) + c.Value.bAND + c.Value.fChance;
        return all;
    }

    /// <summary>For every test: which of these five forms it takes, as five marks.</summary>
    private static Dictionary<string, string> TakenBy(IEnumerable<string> tests, string stem)
    {
        DataCO[] forms = NavForms.Select(f => new DataCO(DataHandler.dictCOs[stem + f])).ToArray();
        return tests.ToDictionary(t => t, t => new string(forms.Select(f => DataHandler.dictCTs[t].TriggeredDataCO(f, false) ? 'x' : '.').ToArray()));
    }

    /// <summary>Before the parts are made: the stock console as the game has it.</summary>
    private static void ConsoleBefore()
    {
        navBefore = StockConsole();
        // Those that roll a chance are left out: they need the engine, and none is about a console.
        Func<string, bool> rolls = null;
        rolls = t => { CondTrigger ct; return !DataHandler.dictCTs.TryGetValue(t, out ct) || ct == null || ct.fChance < 1f || (ct.aTriggers ?? new string[0]).Concat(ct.aTriggersForbid ?? new string[0]).Any(rolls); };
        navTests = new HashSet<string>(DataHandler.dictCTs.Keys.Where(t => !rolls(t)));
        navTaken = TakenBy(navTests, StockNav);
    }

    /// <summary>And straight after, before the game wires the jobs, which changes them.</summary>
    private static void ConsoleAfter() { navAfter = StockConsole(); }

    private static void ConsoleChecks(Assembly dll, FieldInfo parsed, string[] roots)
    {
        Console.WriteLine("C. The nav console with two panels");
        var cos = DataHandler.dictCOs; var items = DataHandler.dictItemDefs; var jobs = DataHandler.dictInstallables; var cts = DataHandler.dictCTs; var loot = DataHandler.dictLoot; var ias = DataHandler.dictInteractions; var conds = DataHandler.dictConds;
        BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        Func<string, string> ours = s => s == null ? null : s.Replace("StationNav", "TsStationNav2");
        List<string> made = cos.Keys.Where(k => k.StartsWith("ItmTsStationNav", StringComparison.Ordinal)).ToList();
        Check("one kind, in the stock console's five forms", made.OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(NavForms.Select(f => OurNav + f).OrderBy(n => n, StringComparer.Ordinal)) && Field<int>(dll.GetType("Torchship.ConsoleParts", true), "Made") == 5, Join(made));

        // The forms.
        foreach (string f in NavForms)
        {
            string n = OurNav + f;
            JsonCondOwner co = cos[n], like = cos[StockNav + f];
            JsonItemDef it = items[co.strItemDef], li = items[like.strItemDef];
            bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg");
            Check(n + ": the stock console's 3 x 3 footprint and place rules", it.strName == n && it.nCols == 3 && it.nCols == li.nCols && it.aSocketAdds.SequenceEqual(li.aSocketAdds) && it.aSocketReqs.SequenceEqual(li.aSocketReqs) && it.aSocketForbids.SequenceEqual(li.aSocketForbids));
            Check(n + ": a rack of 8 x 4 for nav modules alone; the stock one stays 5 x 4", co.nContainerWidth == 8 && co.nContainerHeight == 4 && co.strContainerCT == like.strContainerCT && co.strContainerCT == "TIsFitContainerNavMod" && like.nContainerWidth == 5 && like.nContainerHeight == 4);
            double price = dmg ? Math.Round(38000.0 * Amount(cos[StockNav + "Dmg"], "StatBasePrice") / Amount(cos[StockNav], "StatBasePrice")) : 38000.0;
            Check(n + ": 650 kg, " + price + " dollars", Amount(co, "StatMass") == 650.0 && Amount(co, "StatBasePrice") == price);
            string[] mine = Conds(co).Where(c => !c.StartsWith("StatMass=") && !c.StartsWith("StatBasePrice=") && !c.StartsWith("IsTsStationNav2=")).OrderBy(c => c, StringComparer.Ordinal).ToArray();
            string[] stock = Conds(like).Where(c => !c.StartsWith("StatMass=") && !c.StartsWith("StatBasePrice=")).OrderBy(c => c, StringComparer.Ordinal).ToArray();
            Check(n + ": otherwise it starts as the stock one does, and is a nav station to the game, with a mark of its own", mine.SequenceEqual(stock) && Has(co, "IsNavStation") && Has(co, "IsTsStationNav2") && conds.ContainsKey("IsTsStationNav2") && !Has(like, "IsTsStationNav2"), Join(mine.Except(stock).Concat(stock.Except(mine))));
            List<string> maps = new List<string>();
            foreach (string m in like.mapGUIPropMaps ?? new string[0]) if (m != "NavModConfig") maps.Add(m);
            Check(n + ": the stock panels, power and storage, without the stock layout", (co.mapGUIPropMaps ?? new string[0]).SequenceEqual(maps) && co.jsonPI == ours(like.jsonPI) && co.strLoot == like.strLoot && Dump(co.aTickers) == Dump(like.aTickers) && Dump(co.mapPoints) == Dump(like.mapPoints) && Dump(co.aSlotsWeHave) == Dump(like.aSlotsWeHave),
                Join(co.mapGUIPropMaps) + " for " + Join(maps) + " " + co.jsonPI + " " + co.strLoot + Dump(co.aTickers) + Dump(co.mapPoints) + Dump(co.aSlotsWeHave));
            Check(n + ": named and described as itself", co.strNameFriendly.StartsWith("Two-Panel Nav Console") && !string.IsNullOrEmpty(co.strNameShort) && co.strDesc != like.strDesc && !co.strDesc.Contains("Polaris"));
            string shape = (dmg ? "Dmg" : "") + (loose ? "Loose" : "");
            Func<string, string, bool> shows = (pic, s) => pic == (dll.GetManifestResourceNames().Contains(OurNav + s + ".png") ? OurNav : "ItmStationNav01") + s;
            Check(n + ": our picture where there is one, otherwise the stock one of the same shape", shows(it.strImg, shape) && shows(it.strImgNorm, shape + "n") && shows(co.strPortraitImg, shape) && (string.IsNullOrEmpty(li.strImgDamaged) ? it.strImgDamaged == li.strImgDamaged : shows(it.strImgDamaged, loose ? "DmgLoose" : "Dmg")), it.strImg + " " + it.strImgNorm + " " + it.strImgDamaged);
        }

        // The glow. The game asks LoadPNG for a light's picture (Item.SetData, DataHandler.GetMaterial), where Equipment.Picture answers for names of ours.
        JsonLight glow, stockGlow = DataHandler.dictLights["StationNav01"];
        MethodInfo artOf = equipment.GetMethod("Art", any), answers = equipment.GetMethod("OurPicture", any);
        Check("lit by a light of its own in place of the stock one, in the same colour and place, on every form the stock one lights, and by the stock notice light", DataHandler.dictLights.TryGetValue("TsStationNav2", out glow)
            && NavForms.All(f => Join(items[OurNav + f].aLights) == Join(items[StockNav + f].aLights == null ? null : items[StockNav + f].aLights.Select(l => l == "StationNav01" ? "TsStationNav2" : l)))
            && Join(items[OurNav].aLights) == "[TsStationNav2, NavNotification]" && glow.strImg == "ItmLitTsStationNav2" && glow.strColor == stockGlow.strColor && glow.ptPos.x == stockGlow.ptPos.x && glow.ptPos.y == stockGlow.ptPos.y && glow.fRadius == stockGlow.fRadius && glow.bCanBlink == stockGlow.bCanBlink,
            string.Join(" ", NavForms.Select(f => Join(items[OurNav + f].aLights)).ToArray()));
        Check("the stock light is as it was", stockGlow.strName == "StationNav01" && stockGlow.strImg == "ItmLitStationNav01" && Join(items[StockNav].aLights) == "[StationNav01, NavNotification]");
        Check("the mod answers for its picture, which the game's own folder has not got, and leaves the stock one to the game", artOf.Invoke(null, new object[] { glow.strImg + ".png" }) != null && (bool)answers.Invoke(null, new object[] { glow.strImg + ".png" }) && !(bool)answers.Invoke(null, new object[] { stockGlow.strImg + ".png" }));

        // Who takes what. Every test in the game, on every form.
        Dictionary<string, string> now = TakenBy(navTests, StockNav), oursNow = TakenBy(navTests, OurNav);
        Check("all " + navTests.Count + " tests in the game that roll no dice take the stock console's forms just as they did", navTests.All(t => now[t] == navTaken[t]), Join(navTests.Where(t => now[t] != navTaken[t])));
        Check("and take ours just as they do the stock one's, but for the stock jobs' three, which refuse it", navTests.Where(t => oursNow[t] != now[t]).OrderBy(t => t, StringComparer.Ordinal).SequenceEqual(NavJobTests.OrderBy(t => t, StringComparer.Ordinal))
            && NavJobTests.All(t => oursNow[t] == "....." && now[t] != "....."), Join(navTests.Where(t => oursNow[t] != now[t])));
        List<string> own = cts.Keys.Where(t => t.Contains("TsStationNav2")).ToList();
        Dictionary<string, string> ownOurs = TakenBy(own, OurNav);
        Check("our jobs' own tests (" + own.Count + ") take our forms and nothing else in the game", own.Count >= 3 && own.All(t => (ownOurs[t] != "....." || now[t.Replace("TsStationNav2", "StationNav")] == ".....") && Accepted(t).All(n => n.StartsWith(OurNav, StringComparison.Ordinal))) && NavJobTests.All(t => ownOurs[ours(t)] == now[t]), Join(own));

        // The jobs, both ways.
        Func<JsonInstallable, List<string>> gives = j => (j.aLootCOs ?? new string[0]).Concat(j.strLootOut != null && loot.ContainsKey(j.strLootOut) ? (loot[j.strLootOut].aCOs ?? new string[0]).Concat(loot[j.strLootOut].aLoots ?? new string[0]).Select(Head) : new string[0]).Concat(new[] { j.strStartInstall }).Where(x => !string.IsNullOrEmpty(x)).ToList();
        var stockJobs = jobs.Values.Where(j => j.strActionCO != null && NavForms.Any(f => j.strActionCO == StockNav + f)).ToList();
        var ourJobs = jobs.Values.Where(j => j.strActionCO != null && j.strActionCO.StartsWith(OurNav, StringComparison.Ordinal)).ToList();
        var unlike = new List<string>();
        foreach (JsonInstallable s in stockJobs)
        {
            JsonInstallable o = ourJobs.FirstOrDefault(j => j.strActionCO == ours(s.strActionCO) && (j.strName == ours(s.strName) || j.strName == "TsStationNav2" + s.strName));
            if (o == null) { unlike.Add("no " + s.strName); continue; }
            if (o.strJobType != s.strJobType || o.strInteractionTemplate != s.strInteractionTemplate || !gives(o).SequenceEqual(gives(s).Select(ours)) || Dump(o.aInputs) != ours(Dump(s.aInputs)) || o.CTThem != ours(s.CTThem) || Dump(o.aToolCTsUse) != Dump(s.aToolCTsUse)) unlike.Add(o.strName + " gives " + Join(gives(o)));
            foreach (string x in gives(o)) if (x.Contains("StationNav") && !cos.ContainsKey(x) && !loot.ContainsKey(x)) unlike.Add(o.strName + ": no " + x);
            foreach (string x in new[] { o.CTThem, o.CTUs, o.CTAllowUs }.Concat((o.aInputs ?? new string[0]).Select(Head))) if (x != null && !cts.ContainsKey(x)) unlike.Add(o.strName + ": no test " + x);
        }
        Check("every stock job on the console (" + stockJobs.Count + ") has its like on ours, with our parts for theirs and all else the same", stockJobs.Count > 5 && ourJobs.Count == stockJobs.Count && unlike.Count == 0, Join(unlike));
        foreach (string type in new[] { "install", "uninstall", "repair" }) Check("  " + type + " is among them", ourJobs.Any(j => j.strJobType == type), Join(ourJobs.Select(j => j.strName + " " + j.strJobType).ToArray()));
        Func<string, bool> theirs = x => x.Contains("StationNav") && !x.Contains("TsStationNav");
        Check("no job on ours gives a stock console, or takes one", ourJobs.All(j => !gives(j).Any(theirs) && !(j.aInputs ?? new string[0]).Any(theirs) && !theirs(j.CTThem ?? "") && !theirs(j.strLootOut ?? "")));
        Check("no other job in the game gives one of ours, or takes one", jobs.Values.Except(ourJobs).All(j => !gives(j).Any(x => x.Contains("TsStationNav")) && !(j.aInputs ?? new string[0]).Any(i => cts.ContainsKey(Head(i)) && Accepted(Head(i)).Any(n => n.StartsWith(OurNav)) )),
            Join(jobs.Values.Except(ourJobs).Where(j => (j.aInputs ?? new string[0]).Any(i => cts.ContainsKey(Head(i)) && Accepted(Head(i)).Any(n => n.StartsWith(OurNav)))).Select(j => j.strName)));
        // A list of the game's marked bSuppress hands on what it swaps without filling it anew: lost, a repair would give a second set of contents.
        var lists = loot.Where(l => l.Key.Contains("TsStationNav2")).ToList();
        Check("the lists behind the jobs, damage and power (" + lists.Count + ") are the stock ones, naming ours, and keep the game's note not to fill the new form again",
            lists.Count >= 7 && lists.Where(l => l.Key != l.Value.strName || loot.ContainsKey(l.Key.Replace("TsStationNav2", "StationNav"))).All(l => { Loot s; return loot.TryGetValue(l.Key.Replace("TsStationNav2", "StationNav"), out s) && l.Value.bSuppress == s.bSuppress && Dump(l.Value.aCOs) == ours(Dump(s.aCOs)) && Dump(l.Value.aLoots) == ours(Dump(s.aLoots)); })
            && lists.Count(l => l.Value.bSuppress) == 7, Join(lists.Select(l => l.Key + " " + l.Value.bSuppress)));
        foreach (string f in new[] { "", "Off", "Loose" })
        {
            string dl = cos[OurNav + f].aUpdateCommands.First(x => x.StartsWith("Destructable,")).Split(',')[2];
            string swap = Head(loot[dl].aCOs[0]), to = Head(loot[ias[swap].objLootModeSwitch].aCOs[0]);
            Check(OurNav + f + ": worn out, it becomes " + OurNav + (f == "Loose" ? "DmgLoose" : "Dmg"), to == OurNav + (f == "Loose" ? "DmgLoose" : "Dmg"), dl + " " + swap + " " + to);
        }
        JsonPowerInfo p = DataHandler.dictPowerInfo["TsStationNav2"], sp = DataHandler.dictPowerInfo["StationNav"];
        Check("draws a quarter more than the stock console: 2.5 kW for its 2.0, on every form that draws, and says so", Math.Abs(p.fAmount - 1.25 * sp.fAmount) < 1e-15 && Math.Abs(sp.fAmount * 3600.0 - 2.0) < 0.005 && Math.Abs(p.fAmount * 3600.0 - 2.5) < 0.005
            && NavForms.All(f => (cos[OurNav + f].jsonPI == null) == (cos[StockNav + f].jsonPI == null)) && cos[OurNav].strDesc.Contains("2.5 kW"), p.fAmount + " for " + sp.fAmount);
        Check("fed, switched and shut off otherwise as the stock one is", Dump(p).Replace("TsStationNav2", "StationNav").Replace(Dump(p.fAmount), Dump(sp.fAmount)) == Dump(sp), Dump(p));
        Check("power turns it on and lack of it off, to its own forms", Head(loot[ias[p.strIntPowerOn].objLootModeSwitch].aCOs[0]) == OurNav && Head(loot[ias[p.strIntPowerOff].objLootModeSwitch].aCOs[0]) == OurNav + "Off"
            && ias[p.strIntPowerOn].CTTestUs == ias[sp.strIntPowerOn].CTTestUs && ias[p.strIntPowerOff].CTTestUs == ias[sp.strIntPowerOff].CTTestUs);
        Func<string, string> offers = n => string.Join(",", new[] { "uninstall", "repair", "install" }.Select(j => cos[n].GetJobActions(j).Count.ToString()).ToArray());
        Check("the game's own wiring: every form offers as many jobs of each sort as the stock one; fitted ones Uninstall, damaged ones Repair", NavForms.All(f => offers(OurNav + f) == offers(StockNav + f)) && cos[OurNav].GetJobActions("uninstall").Count > 0 && cos[OurNav + "Dmg"].GetJobActions("repair").Count > 0 && cos[OurNav + "DmgLoose"].GetJobActions("repair").Count > 0,
            string.Join(" ", new[] { StockNav, OurNav }.SelectMany(x => NavForms.Select(f => x + f + ":" + offers(x + f))).ToArray()));

        // Chips and everything the game's own code finds by name.
        List<string> chips = Accepted("TIsFitContainerNavMod");
        Check("nothing of ours fits a console's rack but a chip", !chips.Any(c => c.StartsWith("ItmTs")), Join(chips.Where(c => c.StartsWith("ItmTs"))));
        Type gui = typeof(GUIOrbitDraw), nav = gui.Assembly.GetType("Ostranauts.ShipGUIs.NavStation.NavModBase", true);
        Func<string, Type> mod = n => gui.Assembly.GetType("Ostranauts.ShipGUIs.NavStation." + n, true);
        var missing = new List<string>();
        Action<Type, string> has = (t, m) => { if (t.GetMember(m, any).Length == 0) missing.Add(t.Name + "." + m); };
        foreach (string m in new[] { "_navMods", "aNavModCleanup", "_editMenu", "LoadModules", "SaveModules", "CrewSwitch", "ToggleEditMode" }) has(gui, m);
        foreach (string m in new[] { "SwitchUI", "SetUIArrows", "goUI", "btnCPLeft", "btnCPRight" }) has(typeof(CrewSim), m);
        foreach (string m in new[] { "COSelf", "dictPropMap", "Modstate", "Start", "Init", "OnDestroy" }) has(nav, m);
        foreach (string m in new[] { "_tripPlanerCoRoutine", "UpdateUI", "OnDriftSliderChanged", "chkEngage" }) has(mod("NavModCoursePlot"), m);
        foreach (string m in new[] { "OnShipFired", "_hasAmmoDict" }) has(mod("NavModFireIndicators"), m);
        foreach (string m in new[] { "_power", "_rcsDistroCache" }) has(mod("NavModReserves"), m);
        foreach (string m in new[] { "btnTether", "bmpRedLamp", "DisengageMooring" }) has(mod("NavModMooringControl"), m);
        foreach (string m in new[] { "bDiagStarted", "bLogsStarted" }) has(mod("NavModDiagnostics"), m);
        foreach (string m in new[] { "FlashStationWarn", "FlashCycleSafety", "NavModMessageEvent" }) has(gui, m);
        foreach (string m in new[] { "_lastUpdateTimeStamp", "Start", "Update" }) has(mod("NavModWeaponsControl"), m);
        has(mod("NavModTorchDrive"), "GetLimiterSafetyMax"); has(mod("NavModWarnings"), "goEngageDock"); has(mod("NavModTorchDrive"), "bPauseListenersReactor"); has(mod("NavModWrapper"), "_navModName");
        Check("every part of the game's screen that changing panels reaches by name is there", missing.Count == 0, Join(missing));

        string[] working = (string[])dll.GetType("Torchship.ConsoleModel", true).GetField("Working", any).GetValue(null);
        var gpms = new Dictionary<string, JsonGUIPropMap>();
        Read(roots, "guipropmaps", gpms);
        var panelsOf = new HashSet<string>(gpms.Values.Select(m => DataHandler.ConvertStringArrayToDict(m.dictGUIPropMap)).Where(m => m.ContainsKey("strGUIPrefab")).Select(m => m["strGUIPrefab"]));
        Check("the modules that go on working out of view are ones the game has chips for", working.Length == 4 && working.All(panelsOf.Contains), Join(working.Where(w => !panelsOf.Contains(w))));

        // The panels' names: through a save and back by the game's own code, and nothing in a new form's definition to take their place.
        Type model = dll.GetType("Torchship.ConsoleModel", true);
        var named = new Dictionary<string, string>();
        foreach (string n in new[] { "Ops, main", "A|B \"x\" Über" }) model.GetMethod("Rename", any).Invoke(null, new object[] { named, named.Count + 1, n });
        var saved = LitJson.JsonMapper.ToObject<string[]>(LitJson.JsonMapper.ToJson(DataHandler.ConvertDictToStringArray(named)));
        var back = DataHandler.ConvertStringArrayToDict(saved);
        Check("the panels' names come through a save as they were", named.Count == 2 && Enumerable.Range(1, 2).All(i => (string)model.GetMethod("Name", any).Invoke(null, new object[] { back, i }) == new[] { "Ops, main", "A|B \"x\" Über" }[i - 1]), Join(saved));
        string[] kept = { "TsConsole", "NavModConfig", "TsNavModConfig2" };
        Check("and a change of form, which hands on every map the new form has not got of its own, keeps them and both layouts", NavForms.All(f => !(cos[OurNav + f].mapGUIPropMaps ?? new string[0]).Any(m => kept.Contains(m))));

        // The stock console.
        Dictionary<string, string> after = navAfter;
        Check("the stock console's things, jobs, lists, actions, power and tests (" + navBefore.Count + ") are as they were, but for what its three job tests refuse", navBefore.Count > 30 && after.Count == navBefore.Count && navBefore.All(b => after[b.Key] == b.Value), Join(navBefore.Where(b => !after.ContainsKey(b.Key) || after[b.Key] != b.Value).Select(b => b.Key).Concat(after.Keys.Except(navBefore.Keys))));

        // The shop.
        var sellers = loot.Where(l => (l.Value.aLoots ?? new string[0]).Concat(l.Value.aCOs ?? new string[0]).Any(x => x.Contains("TsStationNav2")) && !l.Key.Contains("TsStationNav2")).Select(l => l.Key).ToList();
        Check("sold by the Polaris trader alone, one or two at a time, beside the stock one", sellers.SequenceEqual(new[] { PolarisShop }) && loot[PolarisShop].aLoots.Count(x => x == OurNav + "Loose=1.0x1-2") == 1 && loot[PolarisShop].aLoots.Any(x => x.StartsWith(StockNav + "Loose=")), Join(sellers));
        Check("the game parses the line", ((List<List<LootUnit>>)parsed.GetValue(loot[PolarisShop])).Any(u => u.Any(x => x.strName == OurNav + "Loose")));
    }

    /// <summary>On data read afresh, with some of our console's pictures taken away.</summary>
    private static void ConsoleUndrawn(string[] roots, string torchship)
    {
        const BindingFlags any = BindingFlags.Static | BindingFlags.NonPublic;
        IDictionary art = (IDictionary)equipment.GetField("art", any).GetValue(null);
        string glow = "ItmLitTsStationNav2.png";
        string[] all = new[] { "", "Loose", "Dmg", "DmgLoose" }.SelectMany(s => new[] { OurNav + s + ".png", OurNav + s + "n.png" }).Concat(new[] { glow }).ToArray();
        foreach (string[] gone in new[] { all, new[] { glow }, new[] { OurNav + ".png" } })
        {
            foreach (string p in gone) art[p] = null;       // looked for, and not found
            Load(roots);
            AdAspera(torchship);
            string why = Make(true);
            var items = DataHandler.dictItemDefs;
            bool stockLit = why == null && Join(items[OurNav].aLights) == "[StationNav01, NavNotification]" && !DataHandler.dictLights.ContainsKey("TsStationNav2");
            if (gone == all) Check("with none of our pictures, every form has the stock console's pictures and its light", stockLit && NavForms.All(f => items[OurNav + f].strImg == items[StockNav + f].strImg && items[OurNav + f].strImgNorm == items[StockNav + f].strImgNorm && items[OurNav + f].strImgDamaged == items[StockNav + f].strImgDamaged), why);
            else Check("without " + gone[0] + " alone, the stock light, since ours fits only our own picture; the rest stay ours", stockLit && items[OurNav].strImg == (gone[0] == glow ? OurNav : "ItmStationNav01") && items[OurNav + "Loose"].strImg == OurNav + "Loose", why);
            foreach (string p in gone) art.Remove(p);
        }
    }

    /// <summary>With the setting off, on data read afresh: made, so a console in a save keeps working, and sold nowhere.</summary>
    private static void ConsoleNotSold(Assembly dll, string[] roots, string torchship)
    {
        const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        FieldInfo setting = dll.GetType("Torchship.Plugin", true).GetField("TwoPanel", any);
        object off = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(setting.FieldType);
        setting.FieldType.GetField("_typedValue", any).SetValue(off, false);
        setting.SetValue(null, off);
        try
        {
            Load(roots);
            AdAspera(torchship);
            string shop = Join(DataHandler.dictLoot[PolarisShop].aLoots), why = Make(true);
            Check("with the setting off the console is still made, and no shop has it", why == null && NavForms.All(f => DataHandler.dictCOs.ContainsKey(OurNav + f)) && Join(DataHandler.dictLoot[PolarisShop].aLoots.Where(x => !x.Contains("ItmTs"))) == shop
                && !DataHandler.dictLoot.Any(l => !l.Key.Contains("TsStationNav2") && (l.Value.aLoots ?? new string[0]).Any(x => x.Contains("TsStationNav2"))), why);
        }
        finally { setting.SetValue(null, null); }
    }
}
