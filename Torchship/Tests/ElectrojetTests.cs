using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Ostranauts.Trading;

// The three electrojets as made, and the stock Chimera as changed: forms, marks, figures, tiles, jobs, power, shops. What they do is in ElectrojetRun.cs. Part of EquipmentTests.
internal static partial class EquipmentTests
{
    /// <summary>The Chimera's forms as the game has them, line by line. Taken before anything of ours is made.</summary>
    private static Dictionary<string, string[]> chimera;
    private static readonly string[] JetForms = { "", "Off", "Loose", "Dmg", "DmgLoose" };
    private static void ElectrojetBefore() { chimera = JetForms.ToDictionary(f => "ItmRCSCluster04" + f, f => (string[])DataHandler.dictCOs["ItmRCSCluster04" + f].aStartingConds.Clone()); }

    private static void ElectrojetChecks(Assembly dll, Dictionary<string, JsonCond> conds, List<string> asked)
    {
        Console.WriteLine("Electrojets, and the stock Chimera");
        const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Dictionary<string, JsonCondOwner> cos = DataHandler.dictCOs;
        Dictionary<string, Loot> loot = DataHandler.dictLoot;
        Type model = dll.GetType("Torchship.ElectrojetModel", true), parts = dll.GetType("Torchship.ElectrojetParts", true);
        Func<string, JsonItemDef> laid = n => DataHandler.dictItemDefs[cos[n].strItemDef];
        var kinds = new[]
        {
            new { Name = "Compact", Stem = "ItmTsElectrojetCompact", From = "ItmRCSCluster01", Mark = "IsTSDO", W = 1, Packed = 1, Kw = 138.65, Strength = 0.5 },
            new { Name = "Standard", Stem = "ItmTsElectrojetStd", From = "ItmRCSCluster03", Mark = "IsRYO", W = 2, Packed = 2, Kw = 277.30, Strength = 1.0 },
            new { Name = "Large", Stem = "ItmTsElectrojetLarge", From = "ItmRCSCluster03", Mark = "IsRYO", W = 3, Packed = 3, Kw = 686.31, Strength = 1.5 },
        };
        List<string> all = kinds.SelectMany(k => JetForms.Select(f => k.Stem + f)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Check("the forms are these " + all.Count + " and no others", all.SequenceEqual(cos.Keys.Where(n => n.StartsWith("ItmTsElectrojet", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal)) && Field<int>(parts, "Made") == all.Count);
        Console.WriteLine("      figures (placeholders): part, kg, $, $ damaged, install/uninstall work, repair work, toughness; strength, exhaust factor hot, kW, W between burns; source");
        foreach (var k in kinds.Select(k => new { k.Name, k.Stem }).Concat(new[] { new { Name = "Chimera", Stem = "ItmRCSCluster04" } }))
        {
            object head = model.GetField(k.Name, any).GetValue(null), fig = head.GetType().GetField("Figures", any).GetValue(head);
            Func<string, double> of = n => Convert.ToDouble(head.GetType().GetField(n, any).GetValue(head)), figure = n => Convert.ToDouble(fig.GetType().GetField(n, any).GetValue(fig));
            Console.WriteLine("      " + fig.GetType().GetField("Called", any).GetValue(fig) + ": " + string.Join(" / ", new[] { figure("Mass"), figure("Price"), Amount(cos[k.Stem + "Dmg"], "StatBasePrice"), figure("Install"), figure("Repair"), figure("Damage") }.Select(v => v.ToString("0.##")).ToArray())
                + "; " + of("Strength") + " / " + of("Hot") + " / " + ((double)head.GetType().GetProperty("Power", any).GetValue(head, null)).ToString("0.0") + " / " + of("Valve") + "; " + fig.GetType().GetField("Source", any).GetValue(fig));
            Check(k.Stem + ": the table's own mass, price, work, toughness and strength are the part's", new[] { "", "Off", "Loose" }.All(f => Amount(cos[k.Stem + f], "StatMass") == figure("Mass") && Amount(cos[k.Stem + f], "StatBasePrice") == figure("Price") && Amount(cos[k.Stem + f], "StatInstallProgressMax") == figure("Install")
                && Amount(cos[k.Stem + f], "StatDamageMax") == figure("Damage") && Amount(cos[k.Stem + f], "StatThrustStrength") == of("Strength")));
            Check("  and a fitted one draws its " + of("Valve") + " W by its power entry, no more", Math.Abs(DataHandler.dictPowerInfo[cos[k.Stem].jsonPI].fAmount * 3.6e6 - of("Valve")) < 0.02, (DataHandler.dictPowerInfo[cos[k.Stem].jsonPI].fAmount * 3.6e6).ToString());
        }
        foreach (var k in kinds)
        {
            object head = model.GetField(k.Name, any).GetValue(null);
            Check(k.Stem + ": " + k.Kw + " kW", Math.Abs((double)head.GetType().GetProperty("Power", any).GetValue(head, null) - k.Kw) < 0.01);
            foreach (string f in JetForms)
            {
                JsonCondOwner co = cos[k.Stem + f], stock = cos[k.From + f];
                JsonItemDef it = laid(k.Stem + f), si = laid(k.From + f);
                bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg"), live = !loose && !dmg;
                bool marked = Has(co, k.Stem.Replace("Itm", "Is")) && !Has(co, k.Mark) && Has(co, "IsTsElectrojet") == !loose && Has(co, "IsRCSCluster") && Has(co, "IsInstalled") == !loose && Has(co, "IsDamaged") == dmg && Has(co, "IsOff") == Has(stock, "IsOff") && Has(co, "IsPowered") == (f == "") && Conds(co).Select(Head).All(conds.ContainsKey) && Conds(co).Select(Head).Distinct().Count() == Conds(co).Length;
                bool jet = Has(co, "StatThrustStrength") == !dmg && (dmg ? !Has(co, "StatThrustExhaustV") : Amount(co, "StatThrustExhaustV") == 1);        // cold, to a game without our code
                bool works = (co.jsonPI != null) == live && (co.jsonPI ?? k.Stem.Substring(3)) == k.Stem.Substring(3) && Join(co.aUpdateCommands).Contains("Electrical") == live;
                int w = loose ? k.Packed : k.W, h = loose ? 2 : 3;
                bool looks = it.nCols == w && it.aSocketAdds.Length == w * h && it.aSocketReqs.Length == (w + 2) * (h + 2) && it.aSocketForbids.Length == it.aSocketReqs.Length && it.aLights != null && it.aLights.Length == 0 && it.strImg == k.Stem + (f == "Off" ? "" : f) && it.strImgNorm == k.Stem + (loose ? "Loosen" : "n") && co.strPortraitImg == it.strImg;
                // The same tiles as the stock jet, the large one with one more like the CL-03's first.
                Func<string[], int, int, List<string>> cols = (l, wide, b) => Enumerable.Range(0, l.Length / wide).SelectMany(r => Enumerable.Range(0, w + 2 * b).Select(c => l[r * wide + (c < b ? c : c < w + b ? b : wide - 1)])).ToList();
                bool same = it.aSocketAdds.SequenceEqual(cols(si.aSocketAdds, si.nCols, 0)) && it.aSocketReqs.SequenceEqual(cols(si.aSocketReqs, si.nCols + 2, 1)) && it.aSocketForbids.SequenceEqual(cols(si.aSocketForbids, si.nCols + 2, 1));
                Check(k.Stem + f + ": " + w + "x" + h + ", marked, wired and placed as the stock jet of its size, cold as the game sees it", marked && jet && works && looks && same, marked + " " + jet + " " + works + " " + looks + " " + same + " " + Join(Conds(co)) + co.jsonPI);
            }
            string says = cos[k.Stem].strDesc;
            Check("  it says its power and what it does without", says.Contains(k.Kw.ToString("0") + " kW") && says.Contains("cold") && !says.Contains("  "), says);
            Check("  its sockets are in the wall row and it is worked from inside", Join(cos[k.Stem].mapPoints) == (k.W == 1 ? "[Power,0,0]" : k.W == 2 ? "[use,8,-32, PowerA,-8,0, PowerB,8,0]" : "[use,0,-32, PowerA,-16,0, PowerB,16,0]") && Join(cos[k.Stem].mapPoints) == Join(cos[k.Stem + "Off"].mapPoints) && Join(DataHandler.dictPowerInfo[k.Stem.Substring(3)].aInputPts) == Join(DataHandler.dictPowerInfo[k.From.Substring(3)].aInputPts), Join(cos[k.Stem].mapPoints));
            JsonPowerInfo pi = DataHandler.dictPowerInfo[k.Stem.Substring(3)];
            Check("  power switches its own forms", new[] { pi.strIntPowerOn, pi.strIntPowerOff }.All(n => n.Contains(k.Stem.Substring(3)) && Head(loot[DataHandler.dictInteractions[n].objLootModeSwitch].aCOs[0]).StartsWith(k.Stem, StringComparison.Ordinal)));
            var jobs = DataHandler.dictInstallables.Values.Where(j => j.strActionCO != null && JetForms.Any(f => j.strActionCO == k.Stem + f)).ToList();
            int theirs = DataHandler.dictInstallables.Values.Count(j => j.strActionCO != null && JetForms.Any(f => j.strActionCO == k.From + f));
            Check("  the stock jet's " + theirs + " jobs, all giving its own forms", jobs.Count == theirs && jobs.All(j => (j.aLootCOs ?? new string[0]).All(c => c.StartsWith(k.Stem, StringComparison.Ordinal) && cos.ContainsKey(c))) && jobs.All(j => j.CTThem == null || DataHandler.dictCTs.ContainsKey(j.CTThem)), jobs.Count.ToString());
        }
        Check("the game counts the fitted ones that are on as jets, and no other form", Accepted("TIsRCSClusterAudioEmitter").Where(n => n.StartsWith("ItmTsElectrojet")).SequenceEqual(kinds.Select(k => k.Stem).OrderBy(n => n, StringComparer.Ordinal)));
        List<string> taken = asked.Where(c => Accepted(c).Any(n => n.StartsWith("ItmTsElectrojet", StringComparison.Ordinal))).ToList();
        Check("no stock job's part test takes one of them", taken.Count == 0, Join(taken));

        // ---- the Chimera
        foreach (string f in JetForms)
        {
            JsonCondOwner co = cos["ItmRCSCluster04" + f];
            string[] was = chimera[co.strName];
            List<string> apart = was.Select((l, i) => l == co.aStartingConds[i] ? null : Head(l)).Where(l => l != null).ToList();
            Check(co.strName + ": only its exhaust factor and price are changed, and its description says it is electric", was.Length == co.aStartingConds.Length && apart.All(l => l == "StatThrustExhaustV" || l == "StatBasePrice") && apart.Count == (f.StartsWith("Dmg") ? 1 : 2) && co.strDesc.Contains("electric") && co.strDesc.Contains("228 kW"), Join(apart));
            double price = Amount(co, "StatBasePrice");
            Check("  $" + price + (f.StartsWith("Dmg") ? "" : ", factor " + Amount(co, "StatThrustExhaustV")), price == (f.StartsWith("Dmg") ? 1100 : 5500) && (f.StartsWith("Dmg") || Amount(co, "StatThrustExhaustV") == 1.35));
        }

        // ---- shops
        Func<string, List<string>> sells = n => loot.Where(l => l.Key.EndsWith("Inv", StringComparison.Ordinal) && (l.Value.aCOs ?? new string[0]).Concat(l.Value.aLoots ?? new string[0]).Any(x => x.Split('|').Any(p => Head(p) == n))).Select(l => l.Key).OrderBy(n2 => n2, StringComparer.Ordinal).ToList();
        List<string> small = sells("ItmTsElectrojetCompactLoose"), mid = sells("ItmTsElectrojetStdLoose"), big = sells("ItmTsElectrojetLargeLoose");
        Check("the compact one is sold where the S-Lift is (" + small.Count + " lists), the standard one where the CL-03 is (" + mid.Count + "), the large one there and with the Chimera (" + big.Count + ")", small.Count > 10 && small.SequenceEqual(sells("ItmRCSCluster01Loose")) && mid.Count > 8 && mid.SequenceEqual(sells("ItmRCSCluster03Loose")) && big.SequenceEqual(mid.Concat(sells("ItmRCSCluster04Loose")).Distinct().OrderBy(n => n, StringComparer.Ordinal)), Join(small) + Join(mid) + Join(big));
        string[] scrap = (string[])parts.GetMethod("ScrapLines", any).Invoke(null, null);
        Check("K-Leg's Scrap Kiosk gets the damaged ones and no working one", scrap.SelectMany(x => x.Split('|')).Select(Head).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(all.Where(n => n.EndsWith("DmgLoose"))), Join(scrap));
    }
}
