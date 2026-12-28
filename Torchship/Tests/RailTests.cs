using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

// The rail reactor's four parts as made: forms, marks, figures, footprints, sockets, points, power, damage and jobs. How they
// go together on a deck and how the reactor runs is in RailRun.cs. Part of EquipmentTests.
internal static partial class EquipmentTests
{
    private static void RailChecks(Assembly dll, Dictionary<string, JsonCond> conds, List<string> asked)
    {
        Console.WriteLine("The rail reactor's parts");
        const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Dictionary<string, JsonCondOwner> cos = DataHandler.dictCOs;
        Dictionary<string, Loot> loot = DataHandler.dictLoot;
        Dictionary<string, JsonInteraction> ias = DataHandler.dictInteractions;
        Func<string, JsonItemDef> laid = n => DataHandler.dictItemDefs[cos[n].strItemDef];
        Type figures = dll.GetType("Torchship.RailFigures", true), names = dll.GetType("Torchship.RailName", true), parts = dll.GetType("Torchship.RailParts", true);
        Func<string, string> name = n => (string)names.GetField(n, any).GetValue(null);
        Func<string, string, double> figure = (p, n) => { object f = figures.GetField(p, any).GetValue(null); return Convert.ToDouble(f.GetType().GetField(n, any).GetValue(f)); };
        string[] coreForms = { "Off", "Batt", "Ignition", "Loose", "Dmg", "DmgLoose" }, forms = { "", "Loose", "Dmg", "DmgLoose" };
        var kinds = new[]
        {
            new { Key = "Breech", Mark = "IsTsRailBreech", W = 3, H = 3, PW = 2, PH = 2, Mass = 80.0, Price = 36000.0, Repair = "TIsMobo=1.0x1 TIsMotor=1.0x1 TIsPartsElecSmall=1.0x2 TIsPartsMechSmall=1.0x4 TIsScrapAluminum=1.0x1 TIsScrapSteel=1.0x2" },
            new { Key = "Section", Mark = "IsTsRailSection", W = 3, H = 1, PW = 3, PH = 1, Mass = 30.0, Price = 8000.0, Repair = "TIsMobo=1.0x1 TIsPartsElecSmall=1.0x6 TIsPartsMechSmall=1.0x2 TIsScrapSteel=1.0x1" },
            new { Key = "Crossing", Mark = "IsTsRailCrossing", W = 3, H = 1, PW = 3, PH = 1, Mass = 30.0, Price = 8500.0, Repair = "TIsMobo=1.0x1 TIsPartsElecSmall=1.0x6 TIsPartsMechSmall=1.0x2 TIsScrapSteel=1.0x1" },
            new { Key = "Chamber", Mark = "IsTsRailCore", W = 5, H = 3, PW = 3, PH = 3, Mass = 269.0, Price = 70000.0, Repair = "TIsHeatSink=1.0x2 TIsMobo=1.0x3 TIsMotor=1.0x1 TIsPartsElecSmall=1.0x9 TIsPartsMechSmall=1.0x6 TIsScrapSteel=1.0x3" },
        };
        const string stem = "ItmTsRail";
        List<string> all = kinds.SelectMany(k => (k.Key == "Chamber" ? coreForms : forms).Select(f => stem + k.Key + f)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Check("eighteen forms and no others, counted", all.Count == 18 && all.SequenceEqual(cos.Keys.Where(n => n.StartsWith(stem, StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal)) && Field<int>(parts, "Made") == 18);
        Check("the names are the author's: " + name("Full") + "; " + string.Join(", ", kinds.Select(k => name(k.Key)).ToArray()), name("Full") == "Brave New World 'Great Gong 大锣' Reactor"
            && kinds.Select(k => name(k.Key)).SequenceEqual(new[] { "Gong Breech", "Gong Rail Section", "Gong Crossing", "Gong Chamber" }) && kinds.All(k => cos.Where(c => c.Key.StartsWith(stem + k.Key, StringComparison.Ordinal)).All(c => c.Value.strNameFriendly.StartsWith(name(k.Key)))));

        HashSet<string> plain = new HashSet<string>(loot["TILFixtureAdds"].GetAllLootNames());
        // A working part wears with its worn picture, never the broken one's hole, which only the broken item shows; and no other part of ours has the two pictures.
        Dictionary<string, string> normals = WornNormals(dll);
        Check("only these four parts, the ring reactor's, its deuterium tank and the wide nav console have worn pictures: six fitted working forms with a worn normal, and no other part's definition names one", normals.Keys.Count(all.Contains) == 6 && normals.Keys.All(n => all.Contains(n) || n.StartsWith("ItmTsRing", StringComparison.Ordinal) || n == DeuteriumTank || n == "ItmTsStationNavWide" || n == "ItmTsStationNavWideOff")
            && cos.Keys.Where(n => n.StartsWith("ItmTs", StringComparison.Ordinal) && !n.StartsWith("ItmTsRing", StringComparison.Ordinal) && !n.StartsWith(DeuteriumTank, StringComparison.Ordinal) && !n.StartsWith("ItmTsStationNavWide", StringComparison.Ordinal) && !all.Contains(n)).Select(laid).All(i => new[] { i.strImg, i.strImgNorm, i.strImgDamaged }.All(p => p == null || !p.Contains("Worn"))), Join(normals.Keys));
        foreach (var k in kinds)
            foreach (string f in k.Key == "Chamber" ? coreForms : forms)
            {
                string n = stem + k.Key + f;
                JsonCondOwner co = cos[n];
                JsonItemDef it = laid(n);
                bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg"), chamber = k.Key == "Chamber", crossing = k.Key == "Crossing";
                List<string> heads = Conds(co).Select(Head).ToList(), undefined = heads.Where(c => !conds.ContainsKey(c)).ToList();
                bool marked = heads.Contains(k.Mark) && kinds.All(o => o == k || !heads.Contains(o.Mark)) && heads.Contains("IsBNW") && !heads.Contains("IsSulaiman") && heads.Contains("IsInstalled") == !loose && heads.Contains("IsDamaged") == dmg
                    && heads.Contains("IsTsRailPart") == !chamber && !heads.Any(c => c == "IsFusionLaserArray" || c == "IsFusionFieldCoils" || c == "IsFusionCapacitor") && heads.Distinct().Count() == heads.Count && undefined.Count == 0
                    && heads.Contains("IsFusionReactorCore") == (chamber && !loose) && (loose || heads.Contains("IsFusionCoreModule") == !chamber || chamber) && (!crossing || loose || !heads.Contains("IsSolid"));
                bool numbers = Amount(co, "StatMass") == k.Mass && (dmg || Amount(co, "StatBasePrice") == k.Price) && Amount(co, "StatInstallProgressMax") == (chamber ? 2000 : 1000) && (!dmg || Amount(co, "StatRepairProgressMax") == (chamber ? 6000 : 3000))
                    && Amount(co, "StatDamageMax") == (chamber ? (dmg ? 75 : 25) : (dmg ? 19 : 6)) && Amount(co, "StatDismantleProgressMax") == (chamber ? (dmg ? 150 : 750) : (dmg ? 50 : 150));
                int w = loose ? k.PW : k.W, h = loose ? k.PH : k.H;
                bool size = it.nCols == w && it.aSocketAdds.Length == w * h && it.aSocketForbids.Length == (w + 2) * (h + 2) && it.aSocketReqs.Length == (w + 2) * (h + 2);
                bool tiles = true;
                if (!loose)
                {
                    int[][] sockets = chamber ? new[] { new[] { 1, 0 }, new[] { 3, 0 }, new[] { 1, 2 }, new[] { 3, 2 }, new[] { 4, 0 }, new[] { 4, 1 }, new[] { 4, 2 } } : k.Key == "Breech" ? new[] { new[] { 1, 0 }, new[] { 1, 2 } } : new int[0][];
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            HashSet<string> adds = new HashSet<string>(loot[it.aSocketAdds[y * w + x]].GetAllLootNames());
                            bool well = chamber && x == 2 && y == 1, socket = sockets.Any(s => s[0] == x && s[1] == y);
                            tiles &= adds.Contains("IsObstruction") == !crossing && adds.Contains("IsFusionReactorCoreFixture") == socket && adds.Contains("IsFloorSealed") == well && adds.Contains("IsFixture");
                            int b = (y + 1) * (w + 2) + x + 1;
                            tiles &= it.aSocketReqs[b] == (well ? "Blank" : "TILFloor") && it.aSocketForbids[b] == (well ? "TILFloorFixtureForbids" : "TILObstruction");
                        }
                    tiles &= it.aSocketReqs.Count(r => r == "TILFloor") == w * h - (chamber ? 1 : 0) && it.aSocketForbids.Count(r => r != "Blank") == w * h;
                    var points = (co.mapPoints ?? new string[0]).Where(p => p.StartsWith("Module")).Select(p => p.Split(',')).Select(p => int.Parse(p[1]) + "," + int.Parse(p[2])).ToList();
                    tiles &= points.SequenceEqual(dmg ? new string[0] : sockets.Select(s => (16 * s[0] - 8 * (w - 1)) + "," + (8 * (h - 1) - 16 * s[1])).ToArray());
                }
                bool looks = it.strImg == stem + k.Key + (chamber && !loose && !dmg ? "" : f) && it.strImgNorm == stem + k.Key + (loose ? "Loosen" : dmg ? "Dmgn" : "n")
                    && (dmg ? string.IsNullOrEmpty(it.strImgDamaged) : it.strImgDamaged == stem + k.Key + (loose ? "WornLoose" : "Worn")) && normals.ContainsKey(n) == (!loose && !dmg) && (loose || dmg || normals[n] == stem + k.Key + "Wornn")
                    && Join(it.aLights) == (f == "Batt" || f == "Ignition" ? "[TsRailChamberOn]" : "[]");
                bool works = (co.jsonPI == null) == (!chamber || loose || dmg) && (co.jsonPI == null || co.jsonPI == "TsRailChamber" + f && DataHandler.dictPowerInfo.ContainsKey(co.jsonPI))
                    && (chamber || (co.mapGUIPropMaps ?? new string[0]).Length == 0 && (co.aTickers ?? new string[0]).Length == 0 && (co.aUpdateCommands ?? new string[0]).All(c => c.StartsWith("Destructable,")))
                    && (co.aUpdateCommands ?? new string[0]).Where(c => c.StartsWith("Destructable,")).All(c => loot.ContainsKey(c.Split(',')[2]) && loot[c.Split(',')[2]].GetAllLootNames().All(ias.ContainsKey) && c.Split(',')[2].Contains("TsRail" + k.Key));
                Check(n + ": " + w + "x" + h + (loose ? " packed" : "") + ", marks, figures, tiles and sockets, pictures, workings", marked && numbers && size && tiles && looks && works,
                    (marked ? "" : "marks ") + (numbers ? "" : "figures ") + (size ? "" : "size ") + (tiles ? "" : "tiles ") + (looks ? "" : "looks ") + (works ? "" : "works " + Join(co.mapGUIPropMaps) + Join(co.aTickers) + Join((co.aUpdateCommands ?? new string[0]).Where(c => c.StartsWith("Destructable,") && !loot.ContainsKey(c.Split(',')[2])))) + Join(undefined) + Join(Conds(co)) + Join(co.mapPoints) + Join(it.aSocketAdds) + Join(it.aLights) + " " + co.jsonPI + Join(co.aUpdateCommands));
            }

        foreach (var k in kinds)
        {
            var mine = all.Where(n => n.StartsWith(stem + k.Key, StringComparison.Ordinal)).ToList();
            var jobs = DataHandler.dictInstallables.Values.Where(j => j.strActionCO != null && mine.Contains(j.strActionCO)).ToList();
            Func<string, string, JsonInstallable> job = (from, type) => jobs.FirstOrDefault(j => j.strActionCO == from && j.strJobType == type);
            string loose = stem + k.Key + "Loose", fitted = stem + k.Key + (k.Key == "Chamber" ? "Off" : "");
            bool round = job(loose, "install") != null && job(loose, "install").strStartInstall == fitted && job(fitted, "uninstall") != null && Join(job(fitted, "uninstall").aLootCOs) == "[" + loose + "]"
                && job(fitted, "dismantle") != null && job(loose, "dismantle") != null && job(stem + k.Key + "Dmg", "uninstall") != null
                && jobs.Where(j => j.strJobType == "install").All(j => j.aInputs.Length == 1 && j.aInputs[0].EndsWith("=1.0x1"));
            var repairs = jobs.Where(j => j.strName.EndsWith("Repair")).ToList();
            bool mends = repairs.Count == 2 && repairs.All(j => string.Join(" ", j.aInputs.OrderBy(i => i, StringComparer.Ordinal).ToArray()) == k.Repair);
            bool own = jobs.SelectMany(j => new[] { j.strActionCO, j.strStartInstall }.Concat(j.aLootCOs ?? new string[0])).Where(c => !string.IsNullOrEmpty(c)).All(c => c.StartsWith(stem + k.Key, StringComparison.Ordinal) && cos.ContainsKey(c));
            bool gives = jobs.Where(j => j.strJobType == "dismantle").All(j => loot.ContainsKey(j.strLootOut) && loot[j.strLootOut].GetAllLootNames().Contains("ItmComponentMobo01") && loot[j.strLootOut].GetAllLootNames().Contains("ItmScrapTrash"));
            Check(stem + k.Key + ": goes in, comes out whole in one piece, is mended for the plan's parts, and gives them back with scrap when taken apart", round && mends && own && gives,
                (round ? "" : "round ") + (mends ? "" : "repair ") + (own ? "" : "names ") + (gives ? "" : "gives ") + string.Join("; ", jobs.Select(j => j.strName + " " + j.strJobType + " " + j.strActionCO + ">" + j.strStartInstall + Join(j.aLootCOs) + Join(j.aInputs) + j.strLootOut).ToArray()));
        }
        List<string> lost = loot.Where(l => l.Key.Contains("TsRail")).SelectMany(l => (l.Value.strType == "item" ? l.Value.aCOs ?? new string[0] : new string[0]).Where(c => !cos.ContainsKey(Head(c))).Concat((l.Value.aLoots ?? new string[0]).Where(c => !loot.ContainsKey(Head(c)))).Select(c => l.Key + ": " + c)).ToList();
        Check("every list of ours names only things and lists the game has", lost.Count == 0, Join(lost));
        // The stock damage switch explodes a lit core one time in three; ours must do it with our own parts, never leaving a Sulaiman behind.
        var actions = ias.Where(i => i.Key.Contains("TsRailChamber")).ToList();
        List<string> strays = actions.SelectMany(i => (i.Value.aInverse ?? new string[0]).Concat(new[] { i.Value.objLootModeSwitch, i.Value.objLootModeSwitchThem }).Where(s => !string.IsNullOrEmpty(s) && s.Contains("FusionReactorCore01")).Select(s => i.Key + ": " + s)).ToList();
        JsonInteraction either;
        Check("breaking a chamber gives a broken chamber or the stock core's explosion, never a stock core", strays.Count == 0 && ias.TryGetValue("MSTsRailChamberDamageSwitch", out either) && either.aInverse.Length == 2 && either.aInverse.All(i => ias.ContainsKey(Head(i)) || ias.ContainsKey(i))
            && loot["ItmTsRailChamberDamageExplode"].GetAllLootNames().Contains("SysExplosionFusion") && loot["ItmTsRailChamberDamageExplode"].GetAllLootNames().Contains("ItmTsRailChamberDmg"), Join(strays));

        // Four packed chambers in one place must not be taken for the four pieces of a stock core.
        var stockCore = DataHandler.dictInstallables.Values.Where(j => j.strActionCO == "ItmFusionReactorCore01Loose" || j.strActionCO == "ItmFusionReactorCore01DmgLoose").SelectMany(j => (j.aInputs ?? new string[0]).Select(Head)).Distinct().ToList();
        List<string> taken = asked.Concat(stockCore).Distinct().Where(DataHandler.dictCTs.ContainsKey).SelectMany(t => Accepted(t).Where(n => n.StartsWith(stem, StringComparison.Ordinal)).Select(n => t + " takes " + n)).ToList();
        Check("no stock job takes one of these parts, so four packed chambers are not a stock core (" + Join(stockCore) + ")", stockCore.Count > 0 && taken.Count == 0, Join(taken.Take(6)));
        Check("a fitted chamber is a core and a reactor to the game; a rail part is neither", Accepted("TIsFusionReactorCore01Installed").Any(n => n.StartsWith(stem)) || new[] { "Off", "Batt", "Ignition" }.All(f => Has(cos[stem + "Chamber" + f], "IsReactorIC")));
        string text = cos[stem + "ChamberOff"].strDesc;
        Check("the chamber says what it is, and what it shares with the railgun: \"" + text.Split('\n')[0] + "\"", text.Contains(name("Full")) && text.Contains("common heritage, shared engineering and a fair amount of part compatibility with BNW's railgun") && !text.Contains("first"));
    }
}
