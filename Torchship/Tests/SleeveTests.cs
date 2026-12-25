using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

// Torchship stage B: the cooling sleeve's definitions, as the game would get them, and the doors into Ad Aspera that
// they use. Part of EquipmentTests (its helpers, and the game's data already read and made).
internal static partial class EquipmentTests
{
    private static void SleeveChecks(Assembly dll, List<string> stockInputTests, List<string> fitShops, FieldInfo parsed)
    {
        Console.WriteLine("S. Cooling sleeve");
        var cos = DataHandler.dictCOs; var items = DataHandler.dictItemDefs; var jobs = DataHandler.dictInstallables; var cts = DataHandler.dictCTs; var loot = DataHandler.dictLoot; var ias = DataHandler.dictInteractions; var conds = DataHandler.dictConds;
        BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        Type model = dll.GetType("Torchship.SleeveModel", true);
        Func<string, double> figure = n => Convert.ToDouble(model.GetField(n, any).GetValue(null));
        const string stem = "ItmTsSleeve1x1";
        string[] forms = { "Off", "OnG", "OffLoose", "Dmg", "DmgLoose" };
        var ours = cos.Keys.Where(k => k.StartsWith("ItmTsSleeve", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList();
        HashSet<string> set = new HashSet<string>(ours);
        Check("one size, for one-tile canisters, in five forms, and no other sleeve", ours.SequenceEqual(forms.Select(f => stem + f).OrderBy(n => n, StringComparer.Ordinal)), Join(ours));
        Check("called Cooling Sleeve, with no size in any name or text the player sees", ours.All(n => cos[n].strNameFriendly.StartsWith("Cooling Sleeve") && !(cos[n].strNameFriendly + cos[n].strNameShort + cos[n].strDesc).Contains("1x1"))
            && conds.Values.Where(c => c.strName.StartsWith("IsTsSleeve")).All(c => !(c.strNameFriendly + c.strDesc).Contains("1x1")), Join(ours.Select(n => cos[n].strNameFriendly)));
        Check("its tile lists: it marks its tiles with a mark of its own alone, and is kept off walls and other sleeves",
            Join(loot["TILTsSleeveAdds"].aCOs) == "[IsTsSleeveTile=1.0x1]" && Join(loot["TILTsSleeveForbids"].aCOs) == "[IsTsSleeveTile=1.0x1, IsWall=1.0x1]");
        // What a tank and a sleeve do to each other's tiles, whichever went down first.
        Func<string, HashSet<string>> tile = l => new HashSet<string>((loot[l].aCOs ?? new string[0]).Select(Head));
        JsonItemDef ti = items[cos["ItmRTAN2"].strItemDef], si = items[stem + "Off"];
        Check("the sleeve goes over a canister, and a canister under the sleeve, the same tile either way",
            ti.aSocketAdds.Length == 1 && si.aSocketAdds.Length == 1
            && !si.aSocketForbids.Where(x => x != "Blank").Distinct().Any(x => tile(x).Overlaps(ti.aSocketAdds.Distinct().SelectMany(y => tile(y))))
            && !ti.aSocketForbids.Where(x => x != "Blank").Distinct().Any(x => tile(x).Overlaps(tile("TILTsSleeveAdds")))
            && ti.fZScale < si.fZScale && si.fZScale < items[cos["ItmTsSplitter"].strItemDef].fZScale, "canister " + ti.fZScale + " sleeve " + si.fZScale);
        Check("a conduit can be laid under a sleeve and its canister (it is kept off by other conduits alone)", !tile("TILPowerConduitOff").Overlaps(tile("TILTsSleeveAdds")) && !tile("TILPowerConduitOff").Overlaps(tile("TILFixtureAdds")));

        foreach (string f in forms)
        {
            string n = stem + f;
            JsonCondOwner co = cos[n], pump = cos["ItmAirPump02" + f]; JsonItemDef it = items[co.strItemDef];
            bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg"), live = !loose && !dmg;
            string adds = loose ? "TILItemAdds" : "TILTsSleeveAdds", req = loose ? "Blank" : "TILFloor", forbid = loose ? "TILItemForbids" : "TILTsSleeveForbids";
            const int border = 9;
            Check(n + ": 1x1, " + (loose ? "a loose thing on the floor" : "on floor"), it.nCols == 1 && it.aSocketAdds.Length == 1 && it.aSocketAdds.All(x => x == adds)
                && it.aSocketReqs.Length == border && it.aSocketReqs.Count(x => x != "Blank") == (loose ? 0 : 1) && it.aSocketReqs.All(x => x == "Blank" || x == req)
                && it.aSocketForbids.Length == border && it.aSocketForbids.Count(x => x == forbid) == 1 && it.aSocketForbids.All(x => x == "Blank" || x == forbid));
            Check(n + ": marked as a sleeve, once; no pump, no vessel, no wiring, no obstacle once fitted; every condition defined",
                Conds(co).Count(c => Head(c) == "IsTsSleeve") == 1 && Has(co, "IsInstalled") == !loose && Has(co, "IsDamaged") == dmg && Has(co, "IsPowered") == (f == "OnG") && Has(co, "IsOff") == (f != "OnG")
                && !new[] { "IsAirPump", "IsReverse", "IsSlowMode", "IsSignalable", "IsAirtight", "StatVolume", "IsTsFitting", "IsTsTank", "IsTsSleeveMild", "IsTsSleeveDeep", "IsOverrideOff" }.Any(c => Has(co, c)) && Has(co, "IsSolid") == loose
                && Conds(co).Select(Head).All(conds.ContainsKey), Join(Conds(co)));
            Check(n + ": figures: kg, $, work", Amount(co, "StatMass") == figure("Mass") && Amount(co, "StatBasePrice") == figure(dmg ? "DamagedPrice" : "Price")
                && new[] { "StatInstallProgressMax", "StatUninstallProgressMax", "StatDismantleProgressMax" }.All(c => Amount(co, c) == Amount(pump, c)) && (!dmg || Amount(co, "StatRepairProgressMax") == Amount(pump, "StatRepairProgressMax")));
            string pic = stem + (f == "Off" ? "" : f == "OnG" ? "On" : f == "OffLoose" ? "Loose" : f);
            Check(n + ": shows " + pic + ", lit by nothing", it.strImg == pic && it.strImgNorm == stem + (loose ? "Loosen" : "n") && (string.IsNullOrEmpty(it.strImgDamaged) || it.strImgDamaged == stem + (loose ? "DmgLoose" : "Dmg")) && it.aLights != null && it.aLights.Length == 0, it.strImg + " " + it.strImgNorm + " " + it.strImgDamaged);
            var acts = (co.aInteractions ?? new string[0]).Where(a => a.StartsWith("ACTTsSleeve") && !a.StartsWith("ACTTsSleeve1x1")).ToList();
            Check(n + ": " + (live ? "offers the three set points and the switch" : "offers none of the switches") + ", and never the pump's panel", acts.SequenceEqual(live ? new[] { "ACTTsSleeveMild", "ACTTsSleeveChill", "ACTTsSleeveDeep", "ACTTsSleeveOn", "ACTTsSleeveOff" } : new string[0])
                && !co.aInteractions.Contains("GUIAirPump") && (co.mapGUIPropMaps ?? new string[0]).Length == 0, Join(co.aInteractions));
            Check(n + ": " + (live ? "its own power, in at the middle of its tile" : "no power") + ", no pump and no signals running",
                !(co.aUpdateCommands ?? new string[0]).Any(c => !c.StartsWith("Destructable,")) && (live ? co.jsonPI == "TsSleeve1x1" && co.aTickers.Contains("Power") && co.mapPoints.Contains("PowerA,0,0") : string.IsNullOrEmpty(co.jsonPI)), Join(co.aUpdateCommands) + " " + Join(co.mapPoints));
        }
        JsonPowerInfo p = DataHandler.dictPowerInfo["TsSleeve1x1"];
        Check(stem + ": rated 1,000 W; power turns it on and lack of it off, to its own forms", Math.Abs(p.fAmount * 3.6e6 - 1000.0) < 1e-6 && p.fOverrideAmount == 0.0 && p.aInputPts.SequenceEqual(new[] { "PowerA" })
            && ias[p.strIntPowerOn].objLootModeSwitch == stem + "OnG" && ias[p.strIntPowerOff].objLootModeSwitch == stem + "Off" && cts.ContainsKey(ias[p.strIntPowerOn].CTTestUs) && cts.ContainsKey(ias[p.strIntPowerOff].CTTestUs));
        var mine = jobs.Values.Where(j => j.strActionCO != null && j.strActionCO.StartsWith(stem, StringComparison.Ordinal)).ToList();
        Check(stem + ": " + mine.Count + " jobs, every name existing and none giving a pump; the loose form installs, both fitted ones uninstall to it, the damaged ones too, and are repaired",
            mine.Count > 0 && mine.All(j => (j.aLootCOs ?? new string[0]).Concat(new[] { j.strActionCO, j.strStartInstall }).Where(x => !string.IsNullOrEmpty(x)).All(x => x.StartsWith(stem) && cos.ContainsKey(x))
                && new[] { j.CTThem, j.CTUs, j.CTAllowUs }.Concat((j.aInputs ?? new string[0]).Select(Head)).Where(x => x != null).All(cts.ContainsKey))
            && mine.Any(j => j.strJobType == "install" && j.strActionCO == stem + "OffLoose" && j.strStartInstall == stem + "Off")
            && new[] { "Off", "OnG" }.All(f => mine.Any(j => j.strJobType == "uninstall" && j.strActionCO == stem + f && Join(j.aLootCOs) == "[" + stem + "OffLoose]"))
            && mine.Any(j => j.strJobType == "uninstall" && j.strActionCO == stem + "Dmg" && Join(j.aLootCOs) == "[" + stem + "DmgLoose]")
            && cos[stem + "Dmg"].GetJobActions("repair").Count > 0 && cos[stem + "DmgLoose"].GetJobActions("repair").Count > 0, Join(mine.Select(j => j.strName + " " + j.strJobType + " " + j.strActionCO + ">" + Join(j.aLootCOs))));
        bool worn = true;
        foreach (string f in new[] { "Off", "OnG", "OffLoose" })
        {
            string dl = cos[stem + f].aUpdateCommands.First(x => x.StartsWith("Destructable,")).Split(',')[2];
            string to = loot.ContainsKey(dl) ? ias[Head(loot[dl].aCOs[0])].objLootModeSwitch : null;
            worn &= to != null && Head(loot[to].aCOs[0]) == stem + (f == "OffLoose" ? "DmgLoose" : "Dmg");
        }
        Check(stem + ": worn out, it becomes its damaged form; every form has a list of its own", worn && forms.All(f => loot.ContainsKey(stem + f) && Head(loot[stem + f].aCOs[0]) == stem + f));
        foreach (string t in cts.Keys.Where(k => k.StartsWith("TIsTsSleeve1x1", StringComparison.Ordinal)).ToList())
            Check(t + " accepts only the sleeve's forms", Accepted(t).Count > 0 && Accepted(t).All(x => x.StartsWith(stem, StringComparison.Ordinal)), Join(Accepted(t)));
        Check("the 230 K and 130 K settings and the switch are saved and carried through every change of form (bPersists)", conds["IsTsSleeveMild"].bPersists && conds["IsTsSleeveDeep"].bPersists && conds["IsOverrideOff"].bPersists);
        Check("no stock job's part test takes a sleeve", !stockInputTests.Any(t => Accepted(t).Any(set.Contains)), Join(stockInputTests.Where(t => Accepted(t).Any(set.Contains))));
        Check("no stock consumer takes a sleeve for a vessel, a pump or a canister", new[] { "TIsAirtightShipCan", "TIsRCSValidInput", "TIsAirtightNoHuman", "TIsRTAO2Installed", "TIsValidRCSTankInstalled", "TIsAirPump02Installed", "TIsCanister" }.All(t => !Accepted(t).Any(set.Contains)));
        Check("each switch is offered only when it would do something", Join(cts["TIsTsSleeveNotDeep"].aForbids) == "[IsDamaged, IsTsSleeveDeep]" && Join(cts["TIsTsSleeveNotMild"].aForbids) == "[IsDamaged, IsTsSleeveMild]" && cts["TIsTsSleeveNotDeep"].bAND && cts["TIsTsSleeveNotMild"].bAND
            && !cts["TIsTsSleeveNotChill"].bAND && Join(cts["TIsTsSleeveNotChill"].aReqs) == "[IsTsSleeveMild, IsTsSleeveDeep]" && Join(cts["TIsTsSleeveNotChill"].aForbids) == "[IsDamaged]" && cts["TIsTsSleeveSwitchedOn"].aForbids.Contains("IsOverrideOff") && cts["TIsTsSleeveSwitchedOff"].aReqs.Contains("IsOverrideOff")
            && ias["ACTTsSleeveDeep"].CTTestThem == "TIsTsSleeveNotDeep" && ias["ACTTsSleeveMild"].CTTestThem == "TIsTsSleeveNotMild" && ias["ACTTsSleeveChill"].CTTestThem == "TIsTsSleeveNotChill" && ias["ACTTsSleeveOff"].CTTestThem == "TIsTsSleeveSwitchedOn" && ias["ACTTsSleeveOn"].CTTestThem == "TIsTsSleeveSwitchedOff");

        // Which vessels it takes, and which keep it off, by the mod's own rule, over every kind of thing in the game and ours.
        Type sleeves = dll.GetType("Torchship.Sleeves", true);
        MethodInfo vesselTiles = sleeves.GetMethod("VesselTiles", any), refused = sleeves.GetMethod("Refused", any);
        Func<string, int> tiles = k => (int)vesselTiles.Invoke(null, new object[] { k });
        Func<string[], bool> off = here => (bool)refused.Invoke(null, new object[] { here });
        var taken = cos.Keys.Where(k => tiles(k) == 1).OrderBy(k => k, StringComparer.Ordinal).ToList();
        var stockCanisters = new[] { "ItmRTAO2", "ItmRTAN2", "ItmRTACO2", "ItmCanister01" }.SelectMany(k => new[] { "", "Loose", "Dmg", "DmgLoose" }.Select(f => k + f));
        Check("it takes the stock 787-litre canisters in every form and the loose ammonia canister, and nothing else: no bottle, flask or oxygen candle", taken.SequenceEqual(stockCanisters.Concat(new[] { "ItmTsCanisterNH3Loose" }).OrderBy(k => k, StringComparer.Ordinal))
            && taken.All(k => Has(cos[k], "IsAirtight") && Math.Abs(Amount(cos[k], "StatVolume") - 0.787) < 1e-9), Join(taken));
        var larger = cos.Keys.Where(k => tiles(k) > 1).OrderBy(k => k, StringComparer.Ordinal).ToList();
        var ourTanks = cos.Keys.Where(k => k.StartsWith("ItmTsTank", StringComparison.Ordinal)).ToList();
        string[] stockTanks = { "ItmCanisterLH02", "ItmCanisterLH03", "ItmCanisterLHe01", "ItmCanisterLHe02", "ItmCanisterN2Big" };
        Check("every larger tank keeps it off, fitted, loose or damaged: all " + ourTanks.Count + " forms of ours, and the stock D2O, He3 and N2 tanks",
            ourTanks.Count == 80 && larger.SequenceEqual(ourTanks.Concat(stockTanks).Concat(stockTanks.Select(k => k + "Loose")).OrderBy(k => k, StringComparer.Ordinal)) && larger.All(k => off(new[] { k }) && off(new[] { "ItmWall1x1", k })), Join(larger));
        Check("nothing else does: an empty tile, a canister, or any other thing in the game", !off(new string[0]) && !off(new string[] { null }) && cos.Keys.Where(k => !larger.Contains(k)).All(k => !off(new[] { k })));
        Check("a canister standing on the deck over the edge of a stock tank built into it takes one", !off(new[] { "ItmCanisterN2Big", "ItmRTAO2" }) && !off(new[] { "ItmRTAO2", "ItmCanisterN2Big" }));
        MethodInfo fits = typeof(Item).GetMethod("CheckFit"), asked = dll.GetType("Torchship.SleeveFit", true).GetMethod("Postfix", any);
        Check("the rule is asked after the game's own fit check, whose arguments it names", fits != null && asked.GetParameters().Where(q => !q.Name.StartsWith("__")).All(q => fits.GetParameters().Any(g => g.Name == q.Name && g.ParameterType == q.ParameterType)));
        Check("an ammonia canister, fitted, takes a sleeve, and under one it is still the only vessel on its tile for an evaporator to find", taken.Contains(jobs.Values.Single(j => j.strActionCO == "ItmTsCanisterNH3Loose").strStartInstall) && !ours.Any(n => Has(cos[n], "IsAirtight")));

        // Shops.
        var shops = loot.Where(l => l.Key.EndsWith("Inv", StringComparison.Ordinal) && (l.Value.aLoots ?? new string[0]).Any(x => x.Contains("ItmTsSleeve1x1OffLoose"))).Select(l => l.Key).ToList();
        Check("working sleeves are sold wherever the fittings are (" + shops.Count + " lists), the supply kiosks among them", shops.Count > 0 && shops.OrderBy(k => k).SequenceEqual(fitShops.OrderBy(k => k)) && shops.Contains("ItmSupplyKioskInv")
            && shops.All(k => loot[k].aLoots.Count(l => l.Contains("ItmTsSleeve")) == 1 && loot[k].aLoots.Any(l => l.Contains("ItmTsSleeve1x1OffLoose=0.27x1")) && !loot[k].aLoots.Any(l => l.Contains("ItmTsSleeve") && l.Contains("Dmg"))), Join(shops));
        Check("the game parses their lines", shops.All(k => ((List<List<LootUnit>>)parsed.GetValue(loot[k])).Any(u => u.Any(x => x.strName.StartsWith("ItmTsSleeve")))));
        string counter = (string)dll.GetType("Torchship.SleeveParts", true).GetMethod("CounterLine", any).Invoke(null, null);
        Check("damaged ones, about one in eight, on the Scrap Kiosk's line: " + counter, counter == "ItmTsSleeve1x1DmgLoose=0.12x1" && loot.ContainsKey(Head(counter)));

        // The doors into Ad Aspera.
        Type jackets = adAspera.GetType("AdAspera.TankJackets"), jm = adAspera.GetType("AdAspera.JacketModel");
        Check("Ad Aspera has the public doors the sleeve uses: Fit, Idle, Clear, On, FillTemperature", jackets != null && jackets.IsPublic && new[] { "Fit", "Idle", "Clear", "On", "FillTemperature" }.All(m => jackets.GetMethod(m, BindingFlags.Static | BindingFlags.Public) != null));
        MethodInfo coolers = adAspera.GetType("AdAspera.HeatPump", true).GetMethod("Cop", any), heads = jm.GetMethod("Cop");
        bool rule = true;
        for (double cold = 100; cold < 320; cold += 7) for (double hot = 200; hot < 700; hot += 13) rule &= (double)coolers.Invoke(null, new object[] { 0.5, cold, hot }) == (double)heads.Invoke(null, new object[] { 0.5, cold, hot });
        Check("the cooling head's electricity follows the coolers' rule exactly", rule);
        MethodInfo exchange = adAspera.GetType("AdAspera.Heat", true).GetMethod("Exchange", any), step = jm.GetMethod("Step");
        double worst = 0;
        for (int i = 0; i < 200; i++)
        {
            double a = 100 + i, cap = 1000 + 997 * i, b = 300, capB = 5e4;
            object r = step.Invoke(null, new object[] { a, cap, b, capB, 0.7, 0.0, 0.0, 180.0, 0.5, 60.0 });
            double leak = (double)r.GetType().GetField("Leak").GetValue(r), q = (double)exchange.Invoke(null, new object[] { b, capB, a, cap, 0.7, 60.0 });
            worst = Math.Max(worst, Math.Abs(leak - q));
        }
        Check("and its leak follows Ad Aspera's own exchange between two bodies", worst < 1e-6, worst.ToString(CultureInfo.InvariantCulture));
        JsonCondOwner whole = cos[stem + "Off"], broken = cos[stem + "Dmg"];
        Console.WriteLine("      sleeve figures, as made (for review): kg, $, $ damaged, install/uninstall work, repair work, toughness, W/K: "
            + string.Join(" / ", new[] { Amount(whole, "StatMass"), Amount(whole, "StatBasePrice"), Amount(broken, "StatBasePrice"), Amount(whole, "StatInstallProgressMax"), Amount(broken, "StatRepairProgressMax"), Amount(whole, "StatDamageMax"), (double)model.GetMethod("Conductance", any).Invoke(null, new object[] { 0.787 }) }
                .Select(x => x.ToString("0.###", CultureInfo.InvariantCulture)).ToArray()));
    }
}
