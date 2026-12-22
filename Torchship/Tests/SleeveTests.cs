using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

// Torchship stage B: the cooling sleeves' definitions, as the game would get them, and the doors into Ad Aspera that
// they use. Part of EquipmentTests (its helpers, and the game's data already read and made).
internal static partial class EquipmentTests
{
    private static void SleeveChecks(Assembly dll, List<string> stockInputTests, List<string> fitShops, FieldInfo parsed)
    {
        Console.WriteLine("S. Cooling sleeves");
        var cos = DataHandler.dictCOs; var items = DataHandler.dictItemDefs; var jobs = DataHandler.dictInstallables; var cts = DataHandler.dictCTs; var loot = DataHandler.dictLoot; var ias = DataHandler.dictInteractions; var conds = DataHandler.dictConds;
        BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        Type model = dll.GetType("Torchship.SleeveModel", true);
        var sizes = ((Array)model.GetField("Sizes", any).GetValue(null)).Cast<object>().Select(s => new
        {
            Key = (string)s.GetType().GetField("Key", any).GetValue(s), W = (int)s.GetType().GetField("W", any).GetValue(s), H = (int)s.GetType().GetField("H", any).GetValue(s),
            Power = (string)s.GetType().GetField("Power", any).GetValue(s),
            Mass = (double)s.GetType().GetProperty("Mass", any).GetValue(s, null), Price = (double)s.GetType().GetProperty("Price", any).GetValue(s, null), Damaged = (double)s.GetType().GetProperty("DamagedPrice", any).GetValue(s, null),
            Work = new Func<double, double>(v => (double)s.GetType().GetMethod("Work", any).Invoke(s, new object[] { v })),
        }).ToList();
        string[] forms = { "Off", "OnG", "OffLoose", "Dmg", "DmgLoose" };
        var ours = cos.Keys.Where(k => k.StartsWith("ItmTsSleeve", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList();
        HashSet<string> set = new HashSet<string>(ours);
        Check("four sizes, five forms each, and no other sleeve", string.Join(" ", sizes.Select(s => s.Key).ToArray()) == "1x1 1x2 1x3 2x2" && ours.SequenceEqual(sizes.SelectMany(s => forms.Select(f => "ItmTsSleeve" + s.Key + f)).OrderBy(n => n, StringComparer.Ordinal)), Join(ours));
        Check("its tile lists: it marks its tiles with a mark of its own alone, and is kept off walls and other sleeves",
            Join(loot["TILTsSleeveAdds"].aCOs) == "[IsTsSleeveTile=1.0x1]" && Join(loot["TILTsSleeveForbids"].aCOs) == "[IsTsSleeveTile=1.0x1, IsWall=1.0x1]");
        // What a tank and a sleeve do to each other's tiles, whichever went down first.
        Func<string, HashSet<string>> tile = l => new HashSet<string>((loot[l].aCOs ?? new string[0]).Select(Head));
        foreach (var s in sizes)
        {
            string tank = s.Key == "1x1" ? "ItmRTAN2" : "ItmTsTank" + s.Key + "N2";
            JsonItemDef ti = items[cos[tank].strItemDef], si = items["ItmTsSleeve" + s.Key + "Off"];
            Check("the " + s.Key + " sleeve goes over " + tank + ", and the tank under the sleeve, the same tiles either way",
                ti.nCols == s.W && ti.aSocketAdds.Length == s.W * s.H && si.nCols == s.W && si.aSocketAdds.Length == s.W * s.H
                && !si.aSocketForbids.Where(x => x != "Blank").Distinct().Any(x => tile(x).Overlaps(ti.aSocketAdds.Distinct().SelectMany(y => tile(y))))
                && !ti.aSocketForbids.Where(x => x != "Blank").Distinct().Any(x => tile(x).Overlaps(tile("TILTsSleeveAdds")))
                && ti.fZScale < si.fZScale && si.fZScale < items[cos["ItmTsSplitter"].strItemDef].fZScale, "tank " + ti.fZScale + " sleeve " + si.fZScale);
        }
        Check("a conduit can be laid under a sleeve and its tank (it is kept off by other conduits alone)", !tile("TILPowerConduitOff").Overlaps(tile("TILTsSleeveAdds")) && !tile("TILPowerConduitOff").Overlaps(tile("TILFixtureAdds")));

        foreach (var s in sizes)
        {
            string stem = "ItmTsSleeve" + s.Key;
            foreach (string f in forms)
            {
                string n = stem + f;
                JsonCondOwner co = cos[n], pump = cos["ItmAirPump02" + f]; JsonItemDef it = items[co.strItemDef];
                bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg"), live = !loose && !dmg;
                string adds = loose ? "TILItemAdds" : "TILTsSleeveAdds", req = loose ? "Blank" : "TILFloor", forbid = loose ? "TILItemForbids" : "TILTsSleeveForbids";
                int border = (s.W + 2) * (s.H + 2);
                Check(n + ": " + s.Key + ", " + (loose ? "a loose thing on the floor" : "on floor"), it.nCols == s.W && it.aSocketAdds.Length == s.W * s.H && it.aSocketAdds.All(x => x == adds)
                    && it.aSocketReqs.Length == border && it.aSocketReqs.Count(x => x != "Blank") == (loose ? 0 : s.W * s.H) && it.aSocketReqs.All(x => x == "Blank" || x == req)
                    && it.aSocketForbids.Length == border && it.aSocketForbids.Count(x => x == forbid) == s.W * s.H && it.aSocketForbids.All(x => x == "Blank" || x == forbid));
                Check(n + ": marked as a sleeve of its size; no pump, no vessel, no wiring, no obstacle once fitted; every condition defined",
                    Has(co, "IsTsSleeve") && Has(co, "IsTsSleeve" + s.Key) && Has(co, "IsInstalled") == !loose && Has(co, "IsDamaged") == dmg && Has(co, "IsPowered") == (f == "OnG") && Has(co, "IsOff") == (f != "OnG")
                    && !new[] { "IsAirPump", "IsReverse", "IsSlowMode", "IsSignalable", "IsAirtight", "StatVolume", "IsTsFitting", "IsTsTank", "IsTsSleeveDeep", "IsOverrideOff" }.Any(c => Has(co, c)) && Has(co, "IsSolid") == loose
                    && Conds(co).Select(Head).All(conds.ContainsKey), Join(Conds(co)));
                Check(n + ": figures: kg, $, work", Amount(co, "StatMass") == s.Mass && Amount(co, "StatBasePrice") == (dmg ? s.Damaged : s.Price)
                    && new[] { "StatInstallProgressMax", "StatUninstallProgressMax", "StatDismantleProgressMax" }.All(c => Amount(co, c) == s.Work(Amount(pump, c))) && (!dmg || Amount(co, "StatRepairProgressMax") == s.Work(Amount(pump, "StatRepairProgressMax"))));
                string pic = stem + (f == "Off" ? "" : f == "OnG" ? "On" : f == "OffLoose" ? "Loose" : f);
                Check(n + ": shows " + pic + ", lit by nothing", it.strImg == pic && it.strImgNorm == stem + (loose ? "Loosen" : "n") && (string.IsNullOrEmpty(it.strImgDamaged) || it.strImgDamaged == stem + (loose ? "DmgLoose" : "Dmg")) && it.aLights == null, it.strImg + " " + it.strImgNorm + " " + it.strImgDamaged);
                var acts = (co.aInteractions ?? new string[0]).Where(a => a.StartsWith("ACTTsSleeve") && !a.StartsWith("ACTTsSleeve" + s.Key)).ToList();
                Check(n + ": " + (live ? "offers both set points and the switch" : "offers none of the switches") + ", and never the pump's panel", acts.SequenceEqual(live ? new[] { "ACTTsSleeveDeep", "ACTTsSleeveChill", "ACTTsSleeveOn", "ACTTsSleeveOff" } : new string[0])
                    && !co.aInteractions.Contains("GUIAirPump") && (co.mapGUIPropMaps ?? new string[0]).Length == 0, Join(co.aInteractions));
                Check(n + ": " + (live ? "its own power, in at the middle of one of its tiles" : "no power") + ", no pump and no signals running",
                    !(co.aUpdateCommands ?? new string[0]).Any(c => !c.StartsWith("Destructable,")) && (live ? co.jsonPI == "TsSleeve" + s.Key && co.aTickers.Contains("Power") && co.mapPoints.Contains(s.Power) : string.IsNullOrEmpty(co.jsonPI)), Join(co.aUpdateCommands) + " " + Join(co.mapPoints));
            }
            string[] xy = s.Power.Split(',');
            Check(stem + ": the power point is a tile's centre", (int.Parse(xy[1]) + 8 * s.W - 8) % 16 == 0 && (int.Parse(xy[2]) + 8 * s.H - 8) % 16 == 0 && Math.Abs(int.Parse(xy[1])) < 8 * s.W && Math.Abs(int.Parse(xy[2])) < 8 * s.H, s.Power);
            JsonPowerInfo p = DataHandler.dictPowerInfo["TsSleeve" + s.Key];
            Check(stem + ": rated 782 W; power turns it on and lack of it off, to its own forms", Math.Abs(p.fAmount * 3.6e6 - 782.0) < 1e-6 && p.fOverrideAmount == 0.0 && p.aInputPts.SequenceEqual(new[] { "PowerA" })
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
            foreach (string t in cts.Keys.Where(k => k.StartsWith("TIsTsSleeve" + s.Key, StringComparison.Ordinal)).ToList())
                Check(t + " accepts only this size's forms", Accepted(t).Count > 0 && Accepted(t).All(x => x.StartsWith(stem, StringComparison.Ordinal)), Join(Accepted(t)));
        }
        Check("the 130 K setting and the switch are saved and carried through every change of form (bPersists)", conds["IsTsSleeveDeep"].bPersists && conds["IsOverrideOff"].bPersists);
        Check("no stock job's part test takes a sleeve", !stockInputTests.Any(t => Accepted(t).Any(set.Contains)), Join(stockInputTests.Where(t => Accepted(t).Any(set.Contains))));
        Check("no stock consumer takes a sleeve for a vessel, a pump or a canister", new[] { "TIsAirtightShipCan", "TIsRCSValidInput", "TIsAirtightNoHuman", "TIsRTAO2Installed", "TIsValidRCSTankInstalled", "TIsAirPump02Installed", "TIsCanister" }.All(t => !Accepted(t).Any(set.Contains)));
        Check("each switch is offered only when it would do something", Join(cts["TIsTsSleeveChilling"].aForbids) == "[IsDamaged, IsTsSleeveDeep]" && cts["TIsTsSleeveDeep"].aReqs.Contains("IsTsSleeveDeep") && cts["TIsTsSleeveSwitchedOn"].aForbids.Contains("IsOverrideOff") && cts["TIsTsSleeveSwitchedOff"].aReqs.Contains("IsOverrideOff")
            && ias["ACTTsSleeveDeep"].CTTestThem == "TIsTsSleeveChilling" && ias["ACTTsSleeveChill"].CTTestThem == "TIsTsSleeveDeep" && ias["ACTTsSleeveOff"].CTTestThem == "TIsTsSleeveSwitchedOn" && ias["ACTTsSleeveOn"].CTTestThem == "TIsTsSleeveSwitchedOff");

        // Which vessels each size takes, by the mod's own rule for the stock canisters.
        MethodInfo canister = dll.GetType("Torchship.Sleeves", true).GetMethod("IsCanister", any);
        var taken = cos.Keys.Where(k => (bool)canister.Invoke(null, new object[] { k })).ToList();
        Check("the 1x1 sleeve takes the stock 787-litre canisters, every form, and nothing else", taken.Count == 16 && taken.All(k => Has(cos[k], "IsAirtight") && Math.Abs(Amount(cos[k], "StatVolume") - 0.787) < 1e-9), Join(taken));
        Check("an ammonia canister, fitted, takes a sleeve, and under one it is still the only vessel on its tile for an evaporator to find", taken.Contains(jobs.Values.Single(j => j.strActionCO == "ItmTsCanisterNH3Loose").strStartInstall) && !ours.Any(n => Has(cos[n], "IsAirtight")));

        // Shops.
        var shops = loot.Where(l => l.Key.EndsWith("Inv", StringComparison.Ordinal) && (l.Value.aLoots ?? new string[0]).Any(x => x.Contains("ItmTsSleeve1x1OffLoose"))).Select(l => l.Key).ToList();
        Check("working sleeves of every size are sold wherever the fittings are (" + shops.Count + " lists), the supply kiosks among them", shops.Count > 0 && shops.OrderBy(k => k).SequenceEqual(fitShops.OrderBy(k => k)) && shops.Contains("ItmSupplyKioskInv")
            && shops.All(k => sizes.All(s => loot[k].aLoots.Any(l => l.Contains("ItmTsSleeve" + s.Key + "OffLoose="))) && !loot[k].aLoots.Any(l => l.Contains("ItmTsSleeve") && l.Contains("Dmg"))), Join(shops));
        Check("the game parses their lines", shops.All(k => ((List<List<LootUnit>>)parsed.GetValue(loot[k])).Any(u => u.Any(x => x.strName.StartsWith("ItmTsSleeve")))));
        string counter = (string)dll.GetType("Torchship.SleeveParts", true).GetMethod("CounterLine", any).Invoke(null, null);
        Check("damaged ones, every size, on the Scrap Kiosk's line: " + counter, sizes.All(s => counter.Contains("ItmTsSleeve" + s.Key + "DmgLoose=")) && counter.Split('|').All(x => loot.ContainsKey(Head(x))));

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
            object r = step.Invoke(null, new object[] { a, cap, b, capB, 0.7, 0.0, 180.0, 0.5, 60.0 });
            double leak = (double)r.GetType().GetField("Leak").GetValue(r), q = (double)exchange.Invoke(null, new object[] { b, capB, a, cap, 0.7, 60.0 });
            worst = Math.Max(worst, Math.Abs(leak - q));
        }
        Check("and its leak follows Ad Aspera's own exchange between two bodies", worst < 1e-6, worst.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("      sleeve figures, as made (for review): size, kg, $, $ damaged, install/uninstall work, repair work, toughness, W/K");
        foreach (var s in sizes)
        {
            JsonCondOwner f = cos["ItmTsSleeve" + s.Key + "Off"], d = cos["ItmTsSleeve" + s.Key + "Dmg"];
            double v = s.Key == "1x1" ? 0.787 : Amount(cos["ItmTsTank" + s.Key + "N2"], "StatVolume");
            Console.WriteLine("      " + s.Key + ": " + string.Join(" / ", new[] { Amount(f, "StatMass"), Amount(f, "StatBasePrice"), Amount(d, "StatBasePrice"), Amount(f, "StatInstallProgressMax"), Amount(d, "StatRepairProgressMax"), Amount(f, "StatDamageMax"), (double)model.GetMethod("Conductance", any).Invoke(null, new object[] { v }) }
                .Select(x => x.ToString("0.###", CultureInfo.InvariantCulture)).ToArray()));
        }
    }
}
