using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

// The ring reactor's four parts as made: forms, marks, figures, footprint against the approved plan, plugs, points, power, pocket and jobs.
// How they go together on a deck and how the reactor runs is in RingRun.cs. Part of EquipmentTests.
internal static partial class EquipmentTests
{
    private const string DeuteriumTank = "ItmTsDeuteriumTank";

    private static void RingChecks(Assembly dll, Dictionary<string, JsonCond> conds, List<string> asked)
    {
        Console.WriteLine("The ring reactor's parts");
        const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Dictionary<string, JsonCondOwner> cos = DataHandler.dictCOs;
        Dictionary<string, Loot> loot = DataHandler.dictLoot;
        Dictionary<string, JsonInteraction> ias = DataHandler.dictInteractions;
        Func<string, JsonItemDef> laid = n => DataHandler.dictItemDefs[cos[n].strItemDef];
        Type names = dll.GetType("Torchship.RingName", true), parts = dll.GetType("Torchship.RingParts", true), layout = dll.GetType("Torchship.RingLayout", true);
        Func<string, string> name = n => (string)names.GetField(n, any).GetValue(null);
        string[] coreForms = { "Off", "Loose", "Dmg", "DmgLoose" }, forms = { "", "Loose", "Dmg", "DmgLoose" };
        var kinds = new[]
        {
            new { Key = "RingPump", Mark = "IsTsRingPump", Called = "Pump", W = 2, H = 2, PW = 2, PH = 1, Mass = 60.0, Price = 9000.0, Repair = "TIsMotor=1.0x1 TIsPartsElecSmall=1.0x1 TIsPartsMechSmall=1.0x4 TIsScrapSteel=1.0x1" },
            new { Key = "RingBank", Mark = "IsTsRingBank", Called = "Bank", W = 2, H = 5, PW = 3, PH = 1, Mass = 120.0, Price = 18000.0, Repair = "TIsMobo=1.0x1 TIsPartsElecSmall=1.0x8 TIsPartsMechSmall=1.0x2 TIsScrapSteel=1.0x2" },
            new { Key = "RingMeter", Mark = "IsTsRingMeter", Called = "Meter", W = 4, H = 2, PW = 3, PH = 1, Mass = 120.0, Price = 14000.0, Repair = "TIsMobo=1.0x1 TIsMotor=1.0x1 TIsPartsElecSmall=1.0x3 TIsPartsMechSmall=1.0x5" },
            new { Key = "Ring", Mark = "IsTsRingCore", Called = "Ring", W = 13, H = 10, PW = 2, PH = 3, Mass = 1870.0, Price = 168000.0, Repair = "TIsHeatSink=1.0x4 TIsMobo=1.0x3 TIsMotor=1.0x1 TIsPartsElecSmall=1.0x10 TIsPartsMechSmall=1.0x8 TIsScrapSteel=1.0x6" },
        };
        const string stem = "ItmTsRing";
        List<string> all = kinds.SelectMany(k => (k.Key == "Ring" ? coreForms : forms).Select(f => "ItmTs" + k.Key + f)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        var found = cos.Keys.Where(n => n.StartsWith(stem, StringComparison.Ordinal) && !n.StartsWith("ItmTsRingManual", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Check("sixteen forms and no others, counted", all.Count == 16 && all.SequenceEqual(found) && Field<int>(parts, "Made") == 16, Join(found.Except(all)) + Join(all.Except(found)) + Field<int>(parts, "Made"));
        Check("the plant weighs the author's 1,962 kg with its four cryo pumps, and its 500 kg of salt is on top", kinds.Sum(k => k.Mass * (k.Key == "RingPump" || k.Key == "RingBank" ? 2 : 1)) + 4 * Amount(cos["ItmFusionCryoPump01"], "StatMass") == 2462.0);
        Dictionary<string, string> normals = WornNormals(dll);
        Check("each fitted working form shows its worn normal as it wears", new[] { "ItmTsRingOff", "ItmTsRingPump", "ItmTsRingBank", "ItmTsRingMeter" }.All(n => normals.ContainsKey(n)) && normals.Keys.Count(n => n.StartsWith(stem, StringComparison.Ordinal)) == 4, Join(normals.Keys));

        string[] plan = (string[])layout.GetField("Plan", any).GetValue(null);
        foreach (var k in kinds)
            foreach (string f in k.Key == "Ring" ? coreForms : forms)
            {
                string n = "ItmTs" + k.Key + f;
                JsonCondOwner co = cos[n];
                JsonItemDef it = laid(n);
                bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg"), ring = k.Key == "Ring";
                List<string> heads = Conds(co).Select(Head).ToList(), undefined = heads.Where(c => !conds.ContainsKey(c)).ToList();
                bool marked = heads.Contains(k.Mark) && kinds.All(o => o == k || !heads.Contains(o.Mark)) && heads.Contains("IsTsRingPart") && !heads.Contains("IsSulaiman") && heads.Contains("IsInstalled") == !loose && heads.Contains("IsDamaged") == dmg
                    && !heads.Any(c => c == "IsFusionLaserArray" || c == "IsFusionFieldCoils" || c == "IsFusionCapacitor" || c == "IsSmall" && ring ) && (!ring || loose || heads.Contains("IsOff")) && heads.Distinct().Count() == heads.Count && undefined.Count == 0
                    && heads.Contains("IsFusionReactorCore") == (ring && !loose) && (loose || dmg || heads.Contains("IsFusionCoreModule") == !ring);
                double share = ring && loose ? 0.25 : 1.0;
                bool numbers = Amount(co, "StatMass") == k.Mass * share && (dmg || Amount(co, "StatBasePrice") == k.Price * share) && Amount(co, "StatInstallProgressMax") == (ring ? 3000 : 1000) && (!dmg || Amount(co, "StatRepairProgressMax") == (ring ? 8000 : 3000));
                int w = loose ? k.PW : k.W, h = loose ? k.PH : k.H;
                bool size = it.nCols == w && it.aSocketAdds.Length == w * h && it.aSocketForbids.Length == (w + 2) * (h + 2) && it.aSocketReqs.Length == (w + 2) * (h + 2);
                bool tiles = true;
                if (!loose)
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            HashSet<string> adds = new HashSet<string>(loot[it.aSocketAdds[y * w + x]].GetAllLootNames());
                            int b = (y + 1) * (w + 2) + x + 1;
                            char c = ring ? plan[y][x] : '#';
                            bool ours = c != '.' && c != 'u', well = c == 'w', walked = c == '=' || well || "PBMC".IndexOf(c) >= 0;
                            // What is not the reactor's asks for nothing, refuses nothing and marks nothing: the ship's own floor.
                            if (!ours) { tiles &= it.aSocketAdds[y * w + x] == "Blank" && it.aSocketReqs[b] == "Blank" && it.aSocketForbids[b] == "Blank"; continue; }
                            tiles &= adds.Contains("IsFixture") && adds.Contains("IsObstruction") == !walked && adds.Contains("IsFusionReactorCoreFixture") == (c == 'c') && adds.Contains("IsFloorSealed") == well && adds.Contains("IsTsRingFoot") == ("PBMC".IndexOf(c) >= 0)
                                && it.aSocketReqs[b] == (well ? "Blank" : "TILFloor") && (!ring || it.aSocketForbids[b] == (well ? "TILFloorFixtureForbids" : "TILObstruction"));
                        }
                bool pocket = ring == (co.strContainerCT == "TIsTsRingBook") && (!ring || co.aInteractions.Contains("Inventory") && co.nContainerWidth == 2 && co.nContainerHeight == 1);
                string pf = ring && !loose && !dmg ? "" : f, pic = "ItmTs" + k.Key;
                bool looks = it.strImg == pic + pf && it.strImgNorm == pic + (loose ? "Loosen" : dmg ? "Dmgn" : "n") && (dmg ? string.IsNullOrEmpty(it.strImgDamaged) : it.strImgDamaged == pic + (loose ? "WornLoose" : "Worn")) && (it.aLights == null || it.aLights.Length == 0);
                bool works = (co.jsonPI == null) == (!ring || loose || dmg) && (co.jsonPI == null || co.jsonPI == "TsRing" && DataHandler.dictPowerInfo.ContainsKey("TsRing")) && (co.aTickers ?? new string[0]).Length == 0
                    && (ring || (co.mapGUIPropMaps ?? new string[0]).Length == 0) && (co.aUpdateCommands ?? new string[0]).Where(c => c.StartsWith("Destructable,")).All(c => loot.ContainsKey(c.Split(',')[2]) && loot[c.Split(',')[2]].GetAllLootNames().All(ias.ContainsKey));
                Check(n + ": " + w + "x" + h + (loose ? " packed" : "") + ", marks, figures, tiles by the approved plan, pictures, workings", marked && numbers && size && tiles && looks && works && pocket,
                    (marked ? "" : "marks " + Join(heads)) + (numbers ? "" : "figures " + Join(Conds(co))) + (size ? "" : "size ") + (tiles ? "" : "tiles ") + (pocket ? "" : "pocket ") + (looks ? "" : "looks " + it.strImg + " " + it.strImgNorm + " " + it.strImgDamaged + Join(it.aLights)) + (works ? "" : "works " + co.jsonPI + Join(co.aUpdateCommands)));
            }

        foreach (var k in kinds)
        {
            bool ring = k.Key == "Ring";
            var mine = (ring ? coreForms : forms).Select(f => "ItmTs" + k.Key + f).ToList();
            var jobs = DataHandler.dictInstallables.Values.Where(j => j.strActionCO != null && mine.Contains(j.strActionCO)).ToList();
            Func<string, string, JsonInstallable> job = (from, type) => jobs.FirstOrDefault(j => j.strActionCO == from && j.strJobType == type);
            string loose = "ItmTs" + k.Key + "Loose", fitted = "ItmTs" + k.Key + (ring ? "Off" : "");
            bool round = job(loose, "install") != null && job(loose, "install").strStartInstall == fitted && job(fitted, "uninstall") != null && Join(job(fitted, "uninstall").aLootCOs) == "[" + string.Join(", ", Enumerable.Repeat(loose, ring ? 4 : 1).ToArray()) + "]"
                && job("ItmTs" + k.Key + "Dmg", "uninstall") != null && jobs.Where(j => j.strJobType == "install").All(j => j.aInputs.Length == 1 && j.aInputs[0].EndsWith(ring ? "=1.0x4" : "=1.0x1"));
            var repairs = jobs.Where(j => j.strName.EndsWith("Repair")).ToList();
            bool mends = repairs.Count == 2 && repairs.All(j => string.Join(" ", j.aInputs.OrderBy(i => i, StringComparer.Ordinal).ToArray()) == k.Repair);
            bool own = jobs.SelectMany(j => new[] { j.strActionCO, j.strStartInstall }.Concat(j.aLootCOs ?? new string[0])).Where(c => !string.IsNullOrEmpty(c)).All(mine.Contains) && (!ring || job(fitted, "dismantle").CTThem == "TIsTsRingIdle" && job(fitted, "uninstall").CTThem == "TIsTsRingInstalled");
            Check("ItmTs" + k.Key + ": goes in, comes out whole in " + (ring ? "four pieces" : "one piece") + ", and is mended for its own parts", round && mends && own,
                (round ? "" : "round ") + (mends ? "" : "repair ") + (own ? "" : "names ") + string.Join("; ", jobs.Select(j => j.strName + " " + j.strJobType + " " + j.strActionCO + ">" + j.strStartInstall + Join(j.aLootCOs) + Join(j.aInputs)).ToArray()));
        }
        List<string> lost = loot.Where(l => l.Key.Contains("TsRing")).SelectMany(l => (l.Value.strType == "item" ? l.Value.aCOs ?? new string[0] : new string[0]).Where(c => !cos.ContainsKey(Head(c)) && Head(c) != "ItmTsRingManual").Concat((l.Value.aLoots ?? new string[0]).Where(c => !loot.ContainsKey(Head(c)))).Select(c => l.Key + ": " + c)).ToList();
        Check("every list of ours names only things and lists the game has", lost.Count == 0, Join(lost));
        var actions = ias.Where(i => i.Key.Contains("TsRing")).ToList();
        List<string> strays = actions.SelectMany(i => (i.Value.aInverse ?? new string[0]).Concat(new[] { i.Value.objLootModeSwitch, i.Value.objLootModeSwitchThem }).Where(s => !string.IsNullOrEmpty(s) && (s.Contains("FusionReactorCore01") || s.Contains("FusionLaserArray01"))).Select(s => i.Key + ": " + s)).ToList();
        Check("breaking or working one of these never leaves a stock part behind", strays.Count == 0 && actions.Count > 0, Join(strays));
        var stockCore = DataHandler.dictInstallables.Values.Where(j => j.strActionCO == "ItmFusionReactorCore01Loose" || j.strActionCO == "ItmFusionReactorCore01DmgLoose").SelectMany(j => (j.aInputs ?? new string[0]).Select(Head)).Distinct().ToList();
        List<string> taken = asked.Concat(stockCore).Distinct().Where(DataHandler.dictCTs.ContainsKey).SelectMany(t => Accepted(t).Where(n => n.StartsWith(stem, StringComparison.Ordinal)).Select(n => t + " takes " + n)).ToList();
        Check("no stock job takes one of these parts, so four packed sections are not a stock core", stockCore.Count > 0 && taken.Count == 0, Join(taken.Take(6)));

        // The manual: no form starts with one, so changing form never makes another. A new ring's first section comes with one in its pocket.
        Check("no form of the ring starts with a manual of its own", all.All(n => cos[n].strLoot == null));
        Check("a new ring is four sections, the manual in the first", Join(loot["ItmTsRingSet"].aLoots) == "[ItmTsRingBooked=1.0x1, ItmTsRingLoose=1.0x3]" && loot["ItmTsRingBooked"].bNested
            && Join(loot["ItmTsRingBooked"].aCOs) == "[ItmTsRingLoose=1.0x1, ItmTsRingManual=1.0x1]" && cos.ContainsKey("ItmTsRingManual"));
        Check("a whole plant is that ring, two pumps, two banks and a metering block, and so all that stands round it", Join(loot["ItmTsRingPlant"].aLoots) == "[ItmTsRingSet=1.0x1, ItmTsRingPumpLoose=1.0x2, ItmTsRingBankLoose=1.0x2, ItmTsRingMeterLoose=1.0x1]" && (loot["ItmTsRingPlant"].aCOs ?? new string[0]).Length == 0);
        // Its second fuel's tank: in the deck as the stock heavy water tank is, with pictures of its own and a broken form, which that has not.
        foreach (string f in new[] { "", "Loose", "Dmg", "DmgLoose" })
        {
            bool broken = f.StartsWith("Dmg", StringComparison.Ordinal), packed = f.EndsWith("Loose", StringComparison.Ordinal);
            JsonCondOwner co = cos[DeuteriumTank + f], was = cos["ItmCanisterLH02" + (packed ? "Loose" : "")];
            JsonItemDef a = laid(was.strName), b = laid(DeuteriumTank + f);
            Check(DeuteriumTank + f + ": the stock 7 by 7 tank's tiles, weight, work and toughness, its own price; nothing in it, and not a heavy water tank to the game", a.nCols == b.nCols && a.fZScale == b.fZScale && a.aSocketAdds.SequenceEqual(b.aSocketAdds) && a.aSocketReqs.SequenceEqual(b.aSocketReqs) && a.aSocketForbids.SequenceEqual(b.aSocketForbids)
                && Amount(co, "StatMass") == 1500.0 && Amount(co, "StatInstallProgressMax") == 1400.0 && Amount(co, "StatDamageMax") == 40.0 && Amount(co, "StatRepairProgressMax") == 2800.0 && (broken ? Amount(co, "StatBasePrice") < 2000.0 : Amount(co, "StatBasePrice") == 9600.0)
                && Has(co, "IsTsDeuteriumTank") && Has(co, "IsDamaged") == broken && Has(co, "IsInstalled") == !packed && Has(co, "IsOversized") == packed && !Has(co, "IsRTA") && !Has(co, "IsVesselN2") && !Has(co, "IsVesselH2") && !Conds(co).Any(c => c.StartsWith("StatGas") || c.StartsWith("StatLiq") || c.StartsWith("StatVolume") || c.StartsWith("IsAirtight") || c.StartsWith("IsPower")) && co.jsonPI == null, Join(Conds(co)));
            Check("  its own pictures: worn while it works, broken when it is", b.strImg == DeuteriumTank + f && (broken ? string.IsNullOrEmpty(b.strImgDamaged) : b.strImgDamaged == DeuteriumTank + "Worn" + (packed ? "Loose" : "") && b.strDmgColor == "DamageTintNone") && b.strImgNorm == DeuteriumTank + (packed ? "Loosen" : broken ? "Dmgn" : "n"), b.strImg + " " + b.strImgNorm + " " + b.strImgDamaged);
        }
        var tankJobs = DataHandler.dictInstallables.Values.Where(j => j.strActionCO != null && j.strActionCO.StartsWith(DeuteriumTank, StringComparison.Ordinal)).ToList();
        Func<string, string, string, bool> does = (type, from, to) => tankJobs.Any(j => j.strJobType == type && j.strActionCO == DeuteriumTank + from && Join(j.aLootCOs) == "[" + DeuteriumTank + to + "]" && Accepted(j.CTThem).Contains(DeuteriumTank + from));
        Check("  it goes in, comes out and is mended as itself, whole or broken, and every job takes it", does("install", "Loose", "") && does("install", "DmgLoose", "Dmg") && does("uninstall", "", "Loose") && does("uninstall", "Dmg", "DmgLoose") && does("repair", "Dmg", "") && does("repair", "DmgLoose", "Loose"),
            string.Join("; ", tankJobs.Select(j => j.strJobType + " " + j.strActionCO + " " + j.CTThem + Join(j.aLootCOs)).ToArray()));
        Check("  and the tests of its jobs take nothing else", tankJobs.SelectMany(j => new[] { j.CTThem }).Where(c => c != null && c.Contains("Deuterium")).Distinct().All(c => Accepted(c).All(n => n.StartsWith(DeuteriumTank, StringComparison.Ordinal))));
        Console.WriteLine("  the ring's own words: " + cos["ItmTsRingOff"].strDesc.Replace("\n", " / "));
    }
}
