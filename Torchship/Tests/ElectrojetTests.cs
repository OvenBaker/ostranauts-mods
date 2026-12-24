using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Ostranauts.Trading;

// The electrojets and their heaters as made, line by line of ElectrojetModel's table, and the stock Chimera as changed: forms, marks, figures, tiles, jobs, power, shops. What they do is in ElectrojetRun.cs. Part of EquipmentTests.
internal static partial class EquipmentTests
{
    /// <summary>The Chimera's forms as the game has them, line by line. Taken before anything of ours is made.</summary>
    private static Dictionary<string, string[]> chimera;
    private static readonly string[] JetForms = { "", "Off", "Loose", "Dmg", "DmgLoose" };
    private static void ElectrojetBefore() { chimera = JetForms.ToDictionary(f => "ItmRCSCluster04" + f, f => (string[])DataHandler.dictCOs["ItmRCSCluster04" + f].aStartingConds.Clone()); }

    private static void ElectrojetChecks(Assembly dll, Dictionary<string, JsonCond> conds, List<string> asked)
    {
        Console.WriteLine("Electrojets, their heaters, and the stock Chimera: each line of the table");
        const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Dictionary<string, JsonCondOwner> cos = DataHandler.dictCOs;
        Dictionary<string, Loot> loot = DataHandler.dictLoot;
        Type model = dll.GetType("Torchship.ElectrojetModel", true), parts = dll.GetType("Torchship.ElectrojetParts", true);
        Func<string, JsonItemDef> laid = n => DataHandler.dictItemDefs[cos[n].strItemDef];
        Dictionary<string, string> marks = new Dictionary<string, string> { { "RCSCluster01", "IsTSDO" }, { "RCSCluster02", "IsHalvorson" }, { "RCSCluster03", "IsRYO" }, { "RCSCluster04", "IsMiura" }, { "RCSDistro01", "IsMiura" }, { "RCSDistro02", "IsKang" } };
        Func<object, string, object> get = (o, f) => { FieldInfo x = o.GetType().GetField(f, any); return x == null ? null : x.GetValue(o); };
        Func<object, string, double> num = (o, f) => Convert.ToDouble(get(o, f) ?? 0.0);
        object[] heads = ((Array)model.GetField("Ours", any).GetValue(null)).Cast<object>().ToArray(), heaters = ((Array)model.GetField("Heaters", any).GetValue(null)).Cast<object>().ToArray(), intakes = heaters.Where(i => num(i, "Wide") == 0).ToArray();
        Func<object, bool> wired = k => (bool)(get(k, "Wired") ?? true);
        Func<object, string[]> forms = k => wired(k) ? JetForms : JetForms.Where(f => f != "Off").ToArray();       // what needs no power is never off
        Func<string, bool> mine = n => n.StartsWith("ItmTsElectrojet", StringComparison.Ordinal) || n.StartsWith("ItmTsPeroxideJet", StringComparison.Ordinal);
        List<string> all = heads.Concat(heaters).SelectMany(k => forms(k).Select(f => "ItmTs" + get(k, "Key") + f)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Check("the forms are five for each line, four for the one without wiring, " + all.Count + ", and no others", all.SequenceEqual(cos.Keys.Where(mine).OrderBy(n => n, StringComparer.Ordinal)) && Field<int>(parts, "Made") == all.Count);
        foreach (object k in heads.Concat(heaters))
        {
            bool head = heads.Contains(k), floor = !head && !intakes.Contains(k);          // floor: a heater unit, on tiles of its own
            string stem = "ItmTs" + get(k, "Key"), stockKey = (string)get(k, "Stock"), from = "Itm" + stockKey, socket = (string)get(k, "Socket");
            int more = (int)num(k, "Wider");
            double bigger = 1.0 + (double)more / laid(from).nCols;
            foreach (string f in forms(k))
            {
                JsonCondOwner co = cos[stem + f], stock = cos[from + f];
                JsonItemDef it = laid(stem + f), si = laid(from + f);
                bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg"), live = !loose && !dmg;
                bool marked = Has(co, stem.Replace("Itm", "Is")) && !Has(co, marks[stockKey]) && Has(co, "IsTsElectrojet") == !loose && Has(co, "IsRCSCluster") == head && Has(co, "IsRCSReg") == (!head && !floor) && Has(co, "IsTsJetHeater") == floor && Has(co, "IsInstalled") == !loose && Has(co, "IsDamaged") == dmg && Has(co, "IsOff") == Has(stock, "IsOff") && Has(co, "IsPowered") == (f == "" && wired(k)) && Has(co, "IsSignalable") == (live && wired(k)) && Conds(co).Select(Head).All(conds.ContainsKey) && Conds(co).Select(Head).Distinct().Count() == Conds(co).Length;
                bool figures = Amount(co, "StatMass") == num(k, "Mass") && (dmg ? Amount(co, "StatBasePrice") < 0.25 * num(k, "Price") : Amount(co, "StatBasePrice") == num(k, "Price")) && Amount(co, "StatInstallProgressMax") == bigger * Amount(stock, "StatInstallProgressMax") && Amount(co, "StatDamageMax") == Amount(stock, "StatDamageMax");
                bool jet = !head || dmg ? !Has(co, "StatThrustStrength") && !Has(co, "StatThrustExhaustV") : Amount(co, "StatThrustStrength") == num(k, "Strength") && Amount(co, "StatThrustExhaustV") == 1;        // cold, to a game without our code
                bool works = (co.jsonPI != null) == (live && wired(k)) && (co.jsonPI ?? stem.Substring(3)) == stem.Substring(3) && Join(co.aUpdateCommands) == Join(stock.aUpdateCommands.Where(c => wired(k) || c != "Electrical,Electrical")).Replace(stockKey, stem.Substring(3)) && (wired(k) || co.mapGUIPropMaps == null && co.aTickers.Length == 0);
                int w = floor ? (int)num(k, "Wide") : si.nCols + more, h = floor ? (int)num(k, "Deep") : si.aSocketAdds.Length / si.nCols;
                bool looks = it.nCols == w && it.aSocketAdds.Length == w * h && it.aSocketReqs.Length == (w + 2) * (h + 2) && it.aSocketForbids.Length == it.aSocketReqs.Length && it.aLights != null && it.aLights.Length == 0 && it.strImg == stem + (f == "Off" ? "" : f) && it.strImgNorm == stem + (loose ? "Loosen" : "n") && co.strPortraitImg == it.strImg;
                // The stock part's tiles, with its first column again for each one it is wider.
                Func<string[], int, int, List<string>> cols = (l, wide, b) => Enumerable.Range(0, l.Length / wide).SelectMany(r => Enumerable.Range(0, wide + more).Select(c => l[r * wide + (c <= b ? c : c <= b + more ? b : c - more)])).ToList();
                bool same = it.aSocketAdds.SequenceEqual(cols(si.aSocketAdds, si.nCols, 0)) && it.aSocketReqs.SequenceEqual(cols(si.aSocketReqs, si.nCols + 2, 1)) && it.aSocketForbids.SequenceEqual(cols(si.aSocketForbids, si.nCols + 2, 1));
                Func<string, IEnumerable<string>> inner = t => Enumerable.Range(0, (w + 2) * (h + 2)).Select(n => n / (w + 2) % (h + 1) > 0 && n % (w + 2) % (w + 1) > 0 ? t : "Blank");
                if (floor) same = it.aSocketAdds.All(t => t == (loose ? "TILItemAdds" : "TILFixtureAdds")) && it.aSocketReqs.SequenceEqual(inner(loose ? "Blank" : "TILFloor")) && it.aSocketForbids.SequenceEqual(inner(loose ? "TILItemForbids" : "TILObstruction"));
                string[] points = co.mapPoints ?? new string[0], theirs = (stock.mapPoints ?? new string[0]).Where(p => wired(k) || !p.StartsWith("Power")).ToArray();
                bool placed = more == 0 && socket == null ? points.SequenceEqual(theirs) : points.Length == theirs.Length && points.All(p => { double x = double.Parse(p.Split(',')[1]); return p.StartsWith("Power") && socket != null ? p.EndsWith("," + socket) : Math.Abs(x) <= w * 8 - 8 && (x + w * 8 - 8) % 16 == 0; });
                if (floor) placed = points.Length == (live ? 1 : 0) && points.All(p => { double[] at = p.Split(',').Skip(1).Select(double.Parse).ToArray(); return p.StartsWith("Power,") && Math.Abs(at[0]) <= w * 8 - 8 && (at[0] + w * 8 - 8) % 16 == 0 && Math.Abs(at[1]) <= h * 8 - 8 && (at[1] + h * 8 - 8) % 16 == 0; });
                Check(stem + f + ": " + w + "x" + h + ", marked, weighed, " + (wired(k) ? "wired" : "without wiring") + " and placed as " + (floor ? "a unit on the floor" : from + f) + (more > 0 ? ", " + more + " wider" : "") + (head ? ", cold as the game sees it" : ""), marked && figures && jet && works && looks && same && placed, marked + " " + figures + " " + jet + " " + works + " " + looks + " " + same + " " + placed + " " + Join(Conds(co)) + Join(points));
            }
            if (!wired(k)) Check("  it has no power entry", !DataHandler.dictPowerInfo.ContainsKey(stem.Substring(3)));
            else { JsonPowerInfo pi = DataHandler.dictPowerInfo[stem.Substring(3)], spi = DataHandler.dictPowerInfo[stockKey];
            Check("  its power entry is the stock part's" + (more > 0 ? ", for its width" : "") + ", and switches its own forms", Math.Abs(pi.fAmount / spi.fAmount - bigger) < 1e-3 && Join(pi.aInputPts) == Join(spi.aInputPts) && new[] { pi.strIntPowerOn, pi.strIntPowerOff }.All(n => n.Contains(stem.Substring(3)) && Head(loot[DataHandler.dictInteractions[n].objLootModeSwitch].aCOs[0]).StartsWith(stem, StringComparison.Ordinal))); }
            var jobs = DataHandler.dictInstallables.Values.Where(j => j.strActionCO != null && forms(k).Any(f => j.strActionCO == stem + f)).ToList();
            int count = DataHandler.dictInstallables.Values.Count(j => j.strActionCO != null && forms(k).Any(f => j.strActionCO == from + f));
            Check("  the stock part's " + count + " jobs, all giving its own forms", jobs.Count == count && jobs.All(j => (j.aLootCOs ?? new string[0]).All(c => c.StartsWith(stem, StringComparison.Ordinal) && cos.ContainsKey(c))) && jobs.All(j => j.CTThem == null || DataHandler.dictCTs.ContainsKey(j.CTThem)), jobs.Count.ToString());
            string own = stem.Replace("Itm", "Is");
            List<string> tests = DataHandler.dictCTs.Where(c => (c.Value.aReqs ?? new string[0]).Contains(own)).Select(c => c.Key).ToList();
            Check("  its " + tests.Count + " part tests take it and nothing else", tests.Count >= 4 && tests.All(c => { List<string> t = Accepted(c); return t.Count > 0 && t.All(n => JetForms.Any(f => n == stem + f)); }), Join(tests));
            string says = cos[stem].strDesc;
            string kw = (head ? ((double)k.GetType().GetProperty(num(k, "Own") > 1 ? "Power" : "Need", any).GetValue(k, null)).ToString("0") : num(k, "Kw").ToString("#,0")) + " kW";
            Check("  it says its power and what it does without: " + says, says.Contains(kw) && says.Contains(head ? "cold" : "between burns") && (!head || says.Contains((num(k, "Own") > 1 ? num(k, "Own") : 1.6) + " times")) && !says.Contains("  "));
        }
        string[] on = heads.Select(h => "ItmTs" + get(h, "Key")).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Check("the game counts the fitted heads that are on as jets, and no other form", Accepted("TIsRCSClusterAudioEmitter").Where(mine).SequenceEqual(on));
        Check("  and the heating intake that is on as an intake, but no heater unit, with the gas points of the stock ones", Accepted("TIsRCSDistroInstalledOn").Where(n => n.StartsWith("ItmTsElectrojet")).SequenceEqual(intakes.Select(i => "ItmTs" + get(i, "Key"))) && intakes.All(i => cos["ItmTs" + get(i, "Key")].mapPoints.Any(p => p.StartsWith("GasInput"))));
        List<string> taken = asked.Where(c => Accepted(c).Any(mine)).ToList();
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
        foreach (object h in heads)
        {
            List<string> at = sells("ItmTs" + get(h, "Key") + "Loose");
            Check(get(h, "Key") + " is sold where the stock jet whose tiles it takes is (" + at.Count + " lists)" + (num(h, "Own") == 1 ? ", and the heaters with it" : ""), at.Count > 0 && at.SequenceEqual(sells("Itm" + get(h, "Stock") + "Loose")) && (num(h, "Own") > 1 || heaters.All(i => at.All(sells("ItmTs" + get(i, "Key") + "Loose").Contains))), Join(at));
        }
        string[] scrap = (string[])parts.GetMethod("ScrapLines", any).Invoke(null, null);
        Check("K-Leg's Scrap Kiosk gets the damaged ones and no working one", scrap.SelectMany(x => x.Split('|')).Select(Head).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(all.Where(n => n.EndsWith("DmgLoose"))), Join(scrap));
    }
}
