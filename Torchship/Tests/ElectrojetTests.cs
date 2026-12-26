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
    /// <summary>A form of a jet, or of a heater or an intake with one, of ours.</summary>
    private static bool JetPart(string n) { return new[] { "Heater", "PeroxideJet", "Jiko", "Saetta", "Serenade", "Nue", "Shire" }.Any(k => n.StartsWith("ItmTs" + k, StringComparison.Ordinal)); }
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
        object[] heads = ((Array)model.GetField("Ours", any).GetValue(null)).Cast<object>().ToArray(), heaters = ((Array)model.GetField("Heaters", any).GetValue(null)).Cast<object>().ToArray(), intakes = heaters.Where(i => ((Array)get(i, "Bottles")).Length > 0).ToArray();
        Func<object, bool> wired = k => (string)get(k, "Key") != "PeroxideJet";
        // The marks a tile of each letter lays, asks for and forbids: of the outside, of the wall, of the room.
        Dictionary<char, string[]> tile = new Dictionary<char, string[]> { { 'o', new[] { "TILWallDecoAdds", "Blank", "TILObstruction" } }, { 'w', new[] { "TILFixtureAdds", "TILWall", "TILFixture" } }, { 'r', new[] { "TILFixtureAdds", "Blank", "TILObstruction" } }, { '.', new[] { "Blank", "Blank", "Blank" } } };
        Dictionary<string, string> drawn = new Dictionary<string, string> { { "Jiko", "o/w/r" }, { "SaettaNeedle", ".o./.w./rrr/.r." }, { "SaettaSpike", ".o./.w./.r./rrr" }, { "Serenade", "oo/ww/rr/r./r." }, { "Nue", "oo../orww/.wrr/.wr." }, { "NuePro", "oo../orww/.wrr/.wr." }, { "Shire", "ooo/www/rrr/r../rrr" }, { "PeroxideJet", "oo/ww/rr" } };
        // The heaters as the author's table has them: r solid, b where a bottle stands, "." open; the size packed; the tile with the socket drawn on it.
        Dictionary<string, object[]> stood = new Dictionary<string, object[]> { { "HeaterBarrel", new object[] { "r/r/r", 1, 2, 0, 2 } }, { "HeaterModule", new object[] { "r/r/r", 1, 2, 0, 2 } }, { "HeaterKiln", new object[] { "rr/rr/rr", 2, 2, 1, 2 } }, { "HeaterOrochi", new object[] { ".../brb/.b.", 2, 2, 1, 1 } }, { "HeaterCompressore", new object[] { "../rr/.b", 2, 1, 1, 1 } } };
        Check("  and the heaters the five", heaters.Select(h => (string)get(h, "Key")).SequenceEqual(stood.Keys) && intakes.Length == 2);
        Check("the jets are the eight the author chose", heads.Select(h => (string)get(h, "Key")).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(drawn.Keys.OrderBy(n => n, StringComparer.Ordinal)));
        Func<object, string[]> forms = k => wired(k) ? JetForms : JetForms.Where(f => f != "Off").ToArray();       // what needs no power is never off
        Func<string, bool> mine = JetPart;
        List<string> all = heads.Concat(heaters).SelectMany(k => forms(k).Select(f => "ItmTs" + get(k, "Key") + f)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Check("the forms are five for each line, four for the one without wiring, " + all.Count + ", and no others", all.SequenceEqual(cos.Keys.Where(mine).OrderBy(n => n, StringComparer.Ordinal)) && Field<int>(parts, "Made") == all.Count);
        foreach (object k in heads.Concat(heaters))
        {
            bool head = heads.Contains(k), floor = !head && !intakes.Contains(k);          // floor: a heater that is no intake
            string stem = "ItmTs" + get(k, "Key"), stockKey = (string)get(k, "Stock"), from = "Itm" + stockKey;
            string[] rows = (head ? drawn[(string)get(k, "Key")] : (string)stood[(string)get(k, "Key")][0]).Split('/');
            int cells = head ? string.Join("", rows).Count(c => c != '.') : 0, packed = head ? (int)num(k, "Packed") : 0;
            double bigger = head ? (double)cells / laid(from).aSocketAdds.Count(a => a != "Blank") : 1.0;
            foreach (string f in forms(k))
            {
                JsonCondOwner co = cos[stem + f], stock = cos[from + f];
                JsonItemDef it = laid(stem + f), si = laid(from + f);
                bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg"), live = !loose && !dmg;
                bool marked = Has(co, stem.Replace("Itm", "Is")) && !Has(co, marks[stockKey]) && Has(co, "IsTsElectrojet") == !loose && Has(co, "IsRCSCluster") == head && Has(co, "IsRCSReg") == (!head && !floor) && Has(co, "IsTsJetHeater") == floor && Has(co, "IsInstalled") == !loose && Has(co, "IsDamaged") == dmg && Has(co, "IsOff") == Has(stock, "IsOff") && Has(co, "IsPowered") == (f == "" && wired(k)) && Has(co, "IsSignalable") == (live && wired(k)) && Conds(co).Select(Head).All(conds.ContainsKey) && Conds(co).Select(Head).Distinct().Count() == Conds(co).Length;
                bool figures = Amount(co, "StatMass") == num(k, "Mass") && (dmg ? Amount(co, "StatBasePrice") < 0.25 * num(k, "Price") : Amount(co, "StatBasePrice") == num(k, "Price")) && Math.Abs(Amount(co, "StatInstallProgressMax") - bigger * Amount(stock, "StatInstallProgressMax")) < 0.51 && Amount(co, "StatDamageMax") == Amount(stock, "StatDamageMax");
                bool jet = !head || dmg ? !Has(co, "StatThrustStrength") && !Has(co, "StatThrustExhaustV") : Amount(co, "StatThrustStrength") == num(k, "Strength") && Amount(co, "StatThrustExhaustV") == num(k, "Gain");        // cold, to a game without our code
                bool works = (co.jsonPI != null) == (live && wired(k)) && (co.jsonPI ?? stem.Substring(3)) == stem.Substring(3) && Join(co.aUpdateCommands) == Join(stock.aUpdateCommands.Where(c => wired(k) || c != "Electrical,Electrical")).Replace(stockKey, stem.Substring(3)) && (wired(k) || co.mapGUIPropMaps == null && co.aTickers.Length == 0);
                int w = !loose ? rows[0].Length : head ? packed : (int)stood[(string)get(k, "Key")][1], h = !loose ? rows.Length : head ? 2 : (int)stood[(string)get(k, "Key")][2];
                bool looks = it.nCols == w && it.aSocketAdds.Length == w * h && it.aSocketReqs.Length == (w + 2) * (h + 2) && it.aSocketForbids.Length == it.aSocketReqs.Length && it.aLights != null && it.aLights.Length == 0 && it.strImg == stem + (f == "Off" && head && num(k, "Own") == 1 ? "" : f) && it.strImgNorm == stem + (loose ? "Loosen" : "n") && co.strPortraitImg == it.strImg;
                bool same;
                if (head && loose) same = it.aSocketAdds.All(t => t == "TILItemAdds") && it.aSocketReqs.All(t => t == "Blank");
                else if (head)
                {
                    Func<int, int, char> letter = (c, r) => r < 0 || r >= h || c < 0 || c >= w ? '.' : rows[r][c];
                    // Round the outside tiles of a straight jet the stock jets want no obstruction; the corner jet has no such rule.
                    Func<int, int, bool> clear = (c, r) => (string)get(k, "Key") != "Nue" && (string)get(k, "Key") != "NuePro" && letter(c, r) == '.' && (letter(c - 1, r) == 'o' || letter(c + 1, r) == 'o' || letter(c, r + 1) == 'o');
                    same = Enumerable.Range(0, w * h).All(n => it.aSocketAdds[n] == tile[letter(n % w, n / w)][0])
                        && Enumerable.Range(0, (w + 2) * (h + 2)).All(n => { int c = n % (w + 2) - 1, r = n / (w + 2) - 1; return it.aSocketReqs[n] == tile[letter(c, r)][1] && it.aSocketForbids[n] == (clear(c, r) ? "TILObstruction" : tile[letter(c, r)][2]); });
                }
                else
                {
                    Func<int, int, bool> on1 = (c, r) => r >= 0 && r < h && c >= 0 && c < w && (loose || rows[r][c] == 'r');
                    Func<string, IEnumerable<string>> inner = t => Enumerable.Range(0, (w + 2) * (h + 2)).Select(n => on1(n % (w + 2) - 1, n / (w + 2) - 1) ? t : "Blank");
                    same = it.aSocketAdds.SequenceEqual(Enumerable.Range(0, w * h).Select(n => !on1(n % w, n / w) ? "Blank" : loose ? "TILItemAdds" : "TILFixtureAdds")) && it.aSocketReqs.SequenceEqual(inner(loose ? "Blank" : "TILFloor")) && it.aSocketForbids.SequenceEqual(inner(loose ? "TILItemForbids" : "TILObstruction"));
                }
                string[] points = co.mapPoints ?? new string[0], theirs = stock.mapPoints ?? new string[0];
                bool placed = head ? loose ? points.Length == (packed == 1 ? 0 : 1) : new[] { "use,", "LOS," }.All(p => points.Count(x => x.StartsWith(p)) == 1) && points.Count(p => p.StartsWith("Power")) == (wired(k) ? theirs.Count(p => p.StartsWith("Power")) : 0) : false;      // where they are: JetPlaceRun
                if (!head)
                {
                    Func<int, int, string> mid = (c, r) => (16 * c - 8 * (w - 1)) + "," + (8 * (h - 1) - 16 * r);
                    List<string> want = new List<string>();
                    if (live) want.Add("Power," + mid((int)stood[(string)get(k, "Key")][3], (int)stood[(string)get(k, "Key")][4]));
                    if (live) for (int r = 0; r < h; r++) for (int c = 0; c < w; c++) if (rows[r][c] == 'b') want.Add(mid(c, r));
                    placed = points.Select(p => p.StartsWith("GasInput") ? p.Substring(p.IndexOf(',') + 1) : p).OrderBy(p => p, StringComparer.Ordinal).SequenceEqual(want.OrderBy(p => p, StringComparer.Ordinal)) && points.Select(p => p.Split(',')[0]).Distinct().Count() == points.Length;
                }
                Check(stem + f + ": " + w + "x" + h + ", marked, weighed, " + (wired(k) ? "wired" : "without wiring") + " and laid out as " + (loose ? "a packed part" : "drawn") + (head ? ", cold as the game sees it" : ""), marked && figures && jet && works && looks && same && placed, marked + " " + figures + " " + jet + " " + works + " " + looks + " " + same + " " + placed + " " + Join(Conds(co)) + Join(points));
            }
            if (!wired(k)) Check("  it has no power entry", !DataHandler.dictPowerInfo.ContainsKey(stem.Substring(3)));
            else { JsonPowerInfo pi = DataHandler.dictPowerInfo[stem.Substring(3)], spi = DataHandler.dictPowerInfo[stockKey];
            Check("  its power entry is the stock part's" + (head ? ", for its size" : "") + ", and switches its own forms", Math.Abs(pi.fAmount / spi.fAmount - bigger) < 1e-3 && Join(pi.aInputPts) == Join(spi.aInputPts) && new[] { pi.strIntPowerOn, pi.strIntPowerOff }.All(n => n.Contains(stem.Substring(3)) && Head(loot[DataHandler.dictInteractions[n].objLootModeSwitch].aCOs[0]).StartsWith(stem, StringComparison.Ordinal))); }
            var jobs = DataHandler.dictInstallables.Values.Where(j => j.strActionCO != null && forms(k).Any(f => j.strActionCO == stem + f)).ToList();
            int count = DataHandler.dictInstallables.Values.Count(j => j.strActionCO != null && forms(k).Any(f => j.strActionCO == from + f));
            Check("  the stock part's " + count + " jobs, all giving its own forms", jobs.Count == count && jobs.All(j => (j.aLootCOs ?? new string[0]).All(c => c.StartsWith(stem, StringComparison.Ordinal) && cos.ContainsKey(c))) && jobs.All(j => j.CTThem == null || DataHandler.dictCTs.ContainsKey(j.CTThem)), jobs.Count.ToString());
            string own = stem.Replace("Itm", "Is");
            List<string> tests = DataHandler.dictCTs.Where(c => (c.Value.aReqs ?? new string[0]).Contains(own)).Select(c => c.Key).ToList();
            Check("  its " + tests.Count + " part tests take it and nothing else", tests.Count >= 4 && tests.All(c => { List<string> t = Accepted(c); return t.Count > 0 && t.All(n => JetForms.Any(f => n == stem + f)); }), Join(tests));
            string says = cos[stem].strDesc;
            string kw = (head ? ((double)k.GetType().GetProperty(num(k, "Own") > 1 ? "Power" : "Need", any).GetValue(k, null)).ToString("0") : num(k, "Kw").ToString("#,0")) + " kW";
            string maker = (string)get(k, "Called"); bool heated = head && num(k, "Own") > 1;
            Check("  " + maker + " says " + (head ? "in two sentences " : "") + "what it is for and what it wants: " + says, says.Contains(kw) && !says.Contains("{") && !says.Contains("  ") && (head ? says.Split(new[] { ". " }, StringSplitOptions.None).Length == 2 && says.Contains("want") && (!heated || says.Contains(num(k, "Own") * num(k, "Gain") + " times")) && (num(k, "Hard") > 0) == says.Contains("performance") : says.Contains("between burns")));
        }
        string[] on = heads.Select(h => "ItmTs" + get(h, "Key")).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Check("the game counts the fitted heads that are on as jets, and no other form", Accepted("TIsRCSClusterAudioEmitter").Where(mine).SequenceEqual(on));
        Check("  and the two intakes that are on as intakes, but no other heater, with gas points named as the stock ones'", Accepted("TIsRCSDistroInstalledOn").Where(n => n.StartsWith("ItmTsHeater")).OrderByDescending(n => n, StringComparer.Ordinal).SequenceEqual(intakes.Select(i => "ItmTs" + get(i, "Key"))) && intakes.All(i => cos["ItmTs" + get(i, "Key")].mapPoints.Any(p => p.StartsWith("GasInput"))));
        List<string> taken = asked.Where(c => Accepted(c).Any(mine)).ToList();
        Check("no stock job's part test takes one of them", taken.Count == 0, Join(taken));

        // ---- the Serenade's two modes
        string[] modes = { "ACTTsJetModeStock", "ACTTsJetModePerformance" };
        Check("the Serenade alone has two modes in its menu, on and off, and not loose or broken", all.Where(n => (cos[n].aInteractions ?? new string[0]).Intersect(modes).Any()).SequenceEqual(new[] { "ItmTsSerenade", "ItmTsSerenadeOff" }) && modes.All(cos["ItmTsSerenade"].aInteractions.Contains));
        Check("  each is offered in the other one", modes.All(m => DataHandler.dictInteractions.ContainsKey(m)) && DataHandler.dictCTs[DataHandler.dictInteractions[modes[0]].CTTestThem].aReqs.Contains("IsTsJetPerformance") && DataHandler.dictCTs[DataHandler.dictInteractions[modes[1]].CTTestThem].aForbids.Contains("IsTsJetPerformance"));
        Check("  the mark that keeps the choice is one the game carries over when a part is taken out, broken or mended", conds["IsTsJetPerformance"].bPersists);

        // ---- the Chimera
        foreach (string f in JetForms)
        {
            JsonCondOwner co = cos["ItmRCSCluster04" + f];
            string[] was = chimera[co.strName];
            List<string> apart = was.Select((l, i) => l == co.aStartingConds[i] ? null : Head(l)).Where(l => l != null).ToList();
            Check(co.strName + ": only its exhaust factor and price are changed, and its description says it is electric", was.Length == co.aStartingConds.Length && apart.All(l => l == "StatThrustExhaustV" || l == "StatBasePrice") && apart.Count == (f.StartsWith("Dmg") ? 1 : 2) && co.strDesc.Contains("heats its own gas") && co.strDesc.Contains("228 kW"), Join(apart));
            double price = Amount(co, "StatBasePrice");
            Check("  $" + price + (f.StartsWith("Dmg") ? "" : ", factor " + Amount(co, "StatThrustExhaustV")), price == (f.StartsWith("Dmg") ? 1400 : 7000) && (f.StartsWith("Dmg") || Amount(co, "StatThrustExhaustV") == 1.35));
        }

        // ---- shops
        Func<string, List<string>> sells = n => loot.Where(l => l.Key.EndsWith("Inv", StringComparison.Ordinal) && (l.Value.aCOs ?? new string[0]).Concat(l.Value.aLoots ?? new string[0]).Any(x => x.Split('|').Any(p => Head(p) == n))).Select(l => l.Key).OrderBy(n2 => n2, StringComparer.Ordinal).ToList();
        foreach (object h in heads)
        {
            List<string> at = sells("ItmTs" + get(h, "Key") + "Loose");
            if ((string)get(h, "Key") == "PeroxideJet") { Check("the Cob is sold where the peroxide intake and tank are, and not where the stock jets are (" + at.Count + " lists)", at.Count > 0 && at.SequenceEqual(sells("ItmTsPeroxideIntakeLoose")) && at.SequenceEqual(sells("ItmTsPeroxideTankLoose")) && !at.Intersect(sells("ItmRCSCluster03Loose")).Any(), Join(at)); continue; }
            Check(get(h, "Key") + " is sold where the stock jet it is made from is (" + at.Count + " lists)" + (num(h, "Own") == 1 ? ", and the heaters with it" : ""), at.Count > 0 && at.SequenceEqual(sells("Itm" + get(h, "Stock") + "Loose")) && (num(h, "Own") > 1 || heaters.All(i => at.All(sells("ItmTs" + get(i, "Key") + "Loose").Contains))), Join(at));
        }
        string[] scrap = (string[])parts.GetMethod("ScrapLines", any).Invoke(null, null);
        Check("K-Leg's Scrap Kiosk gets the damaged ones and no working one", scrap.SelectMany(x => x.Split('|')).Select(Head).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(all.Where(n => n.EndsWith("DmgLoose"))), Join(scrap));
    }
}
