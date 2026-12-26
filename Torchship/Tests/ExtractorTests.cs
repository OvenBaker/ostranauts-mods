using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

// The oxygen extractor and the gas extractor as made: forms, marks, figures, footprints, points, power, panel, menu, jobs
// and shops. The sums are in ExtractorModel (tools/torch-tests.sh); they are run, saved and placed in ExtractorRun.cs. Part of EquipmentTests.
internal static partial class EquipmentTests
{
    private static bool Extractor(string n) { return n.StartsWith("ItmTsOxygen", StringComparison.Ordinal) || n.StartsWith("ItmTsExtractor", StringComparison.Ordinal); }

    private static void ExtractorChecks(Assembly dll, Dictionary<string, JsonCond> conds, List<string> asked)
    {
        Console.WriteLine("Oxygen extractor and gas extractor");
        const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Dictionary<string, JsonCondOwner> cos = DataHandler.dictCOs;
        Dictionary<string, Loot> loot = DataHandler.dictLoot;
        Type model = dll.GetType("Torchship.ExtractorModel", true), parts = dll.GetType("Torchship.ExtractorParts", true);
        const string scrubber = "ItmAtmoScrubber02";
        string[] forms = { "", "Off", "OffLoose", "Dmg", "DmgLoose" }, gases = { "N2", "O2", "CO2", "CH4", "NH3", "Off" };
        List<string> every = new[] { "ItmTsOxygen", "ItmTsExtractor" }.SelectMany(s => forms.Select(f => s + f)).ToList();
        Check("their forms are these ten and no others, counted", every.OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(cos.Keys.Where(Extractor).OrderBy(n => n, StringComparer.Ordinal)) && Field<int>(parts, "Made") == 10);
        foreach (string stem in new[] { "ItmTsOxygen", "ItmTsExtractor" })
        {
            bool gas = stem == "ItmTsExtractor";
            string key = stem.Substring(5), mark = gas ? "IsTsExtractor" : "IsTsOxygen";
            object fig = model.GetField(gas ? "Gas" : "Oxygen", any).GetValue(null);
            Func<string, double> figure = n => Convert.ToDouble(fig.GetType().GetField(n, any).GetValue(fig));
            string tiles = gas ? "o..##.##o##o##.o.." : "o##o";
            foreach (string f in forms)
            {
                JsonCondOwner co = cos[stem + f];
                JsonItemDef it = DataHandler.dictItemDefs[co.strItemDef];
                bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg"), working = !loose && !dmg;
                List<string> undefined = Conds(co).Select(Head).Where(c => !conds.ContainsKey(c)).ToList();
                bool marked = Has(co, "IsTsExtractorAny") && Has(co, mark) && !Has(co, gas ? "IsTsOxygen" : "IsTsExtractor") && Has(co, "IsInstalled") == !loose && Has(co, "IsDamaged") == dmg && Has(co, "IsKang") == !gas && !Has(co, "IsAtmoScrubber02")
                    && !Conds(co).Any(c => c.StartsWith("StatHeat", StringComparison.Ordinal) || c.StartsWith("StatSolidTemp", StringComparison.Ordinal) || c.StartsWith("IsReadyHeat", StringComparison.Ordinal))
                    && Conds(co).Select(Head).Distinct().Count() == Conds(co).Length && undefined.Count == 0 && Has(co, "IsPowered") == (f == "") && Has(co, "IsReadyPumpAir") == (f == "") && Has(co, "IsOff") == (Has(cos[scrubber + f], "IsOff"));
                bool figures = Amount(co, "StatMass") == figure("Mass") && (dmg || Amount(co, "StatBasePrice") == figure("Price")) && Amount(co, "StatInstallProgressMax") == figure("Install") && Amount(co, "StatDamageMax") == (dmg ? Amount(cos[scrubber + f], "StatDamageMax") : figure("Damage"));
                int w = it.nCols, h = it.aSocketAdds.Length / it.nCols;
                bool size = w == (gas ? loose ? 2 : 3 : 1) && h == (gas ? loose ? 4 : 6 : loose ? 3 : 4) && it.aSocketReqs.Length == (w + 2) * (h + 2) && it.aSocketForbids.Length == (w + 2) * (h + 2);
                bool deck = loose ? it.aSocketAdds.All(t => t == "TILItemAdds") : it.aSocketAdds.Length == tiles.Length && Enumerable.Range(0, tiles.Length).All(i =>
                {
                    int border = (i / w + 1) * (w + 2) + i % w + 1;
                    return it.aSocketAdds[i] == (tiles[i] == '#' ? "TILFixtureAdds" : "Blank") && it.aSocketForbids[border] == (tiles[i] == '#' ? "TILObstruction" : "Blank") && it.aSocketReqs[border] == (tiles[i] == '.' ? "Blank" : "TILFloor");
                }) && it.aSocketReqs.Count(t => t != "Blank") == tiles.Count(c => c != '.') && it.aSocketForbids.Count(t => t != "Blank") == tiles.Count(c => c == '#');
                bool looks = it.strImg == stem + (f == "OffLoose" ? "Loose" : f == "Off" ? "" : f) && it.strImgNorm == stem + (loose ? "Loosen" : "n");
                string[] acts = co.aInteractions ?? new string[0], commands = co.aUpdateCommands ?? new string[0];
                bool menu = acts.Count(a => a.StartsWith("ACTTsProduct", StringComparison.Ordinal)) == (gas && working ? 12 : 0) && acts.Contains("ACTTsRegulatorFit") == working && acts.Contains("ACTTsRegulatorRemove") == working
                    && acts.Contains("GUITs" + key) == !loose && !acts.Any(a => a.Contains("AtmoScrubber"));
                bool works = (co.jsonPI == "Ts" + key) == working && !commands.Any(c => c.StartsWith("Heater", StringComparison.Ordinal)) && (commands.Contains("GasRespire2,Ts" + key + ",Panel A")) == (f == "")
                    && !commands.Concat(co.mapGUIPropMaps ?? new string[0]).Any(c => c.Contains("AtmoScrubber")) && co.mapChargeProfiles == null
                    && (loose ? Join(co.mapPoints) == "[use,0,0]" : working ? Join(co.mapPoints) == (gas ? "[use,-16,8, GasInput,-16,40, GasOutput,16,8, GasOutputB,16,-8, GasOutputWaste,-16,-40, PowerA,-16,-24]" : "[use,0,-8, GasInput,0,24, GasOutput,0,-24, PowerA,0,-8]") : co.mapPoints.Length == 2);
                Check(stem + f + ": " + w + "x" + h + (loose ? " packed" : ", solid on its case alone") + ", marked, its own figures, pictures, points, menu and power", marked && figures && size && deck && looks && menu && works,
                    (marked ? "" : "marks ") + (figures ? "" : "figures ") + (size ? "" : "size ") + (deck ? "" : "tiles ") + (looks ? "" : "looks ") + (menu ? "" : "menu ") + (works ? "" : "works ") + Join(undefined) + Join(Conds(co)) + Join(acts) + Join(commands) + Join(co.mapPoints) + " " + it.strImg + " " + it.strImgNorm + " " + co.jsonPI);
            }
            Console.WriteLine("      " + fig.GetType().GetField("Called", any).GetValue(fig) + ": " + string.Join(" / ", new[] { figure("Mass"), figure("Price"), Amount(cos[stem + "Dmg"], "StatBasePrice"), figure("Install"), figure("Repair"), figure("Damage") }.Select(v => v.ToString("0.##")).ToArray()) + "  (kg, $, $ damaged, install, repair, toughness)");
            string desc = cos[stem].strDesc;
            Check("  its description says that without a pressure valve it fills until the vessel bursts, and that it vents to the room", desc.Contains("unless a pressure valve is fitted") && desc.Contains("bursts") && desc.Contains("room"), desc);

            List<string> all = forms.Select(f => stem + f).ToList();
            var jobs = DataHandler.dictInstallables.Values.Where(j => j.strActionCO != null && all.Contains(j.strActionCO)).ToList();
            int theirs = DataHandler.dictInstallables.Values.Count(j => j.strActionCO != null && forms.Any(f => j.strActionCO == scrubber + f));
            Check("  the stock scrubber's " + theirs + " jobs, every name its own; it goes in, comes out, breaks and is mended", jobs.Count == theirs && jobs.Any(j => j.strActionCO == stem + "OffLoose" && j.strStartInstall == stem + "Off")
                && jobs.Any(j => j.strActionCO == stem && Join(j.aLootCOs) == "[" + stem + "OffLoose]") && jobs.Any(j => j.strActionCO == stem + "DmgLoose" && Join(j.aLootCOs) == "[" + stem + "OffLoose]")
                && jobs.SelectMany(j => new[] { j.strActionCO, j.strStartInstall }.Concat(j.aLootCOs ?? new string[0])).Where(c => !string.IsNullOrEmpty(c) && c.StartsWith("Itm", StringComparison.Ordinal)).All(c => c.StartsWith(stem, StringComparison.Ordinal) && cos.ContainsKey(c)),
                jobs.Count + ": " + string.Join("; ", jobs.Select(j => j.strActionCO + " > " + j.strStartInstall + " " + Join(j.aLootCOs)).ToArray()));

            JsonPowerInfo pi = DataHandler.dictPowerInfo["Ts" + key], spi = DataHandler.dictPowerInfo["AtmoScrubber02"];
            Check("  it draws " + (gas ? 4500 : 1000) + " W, switched on and off by power as the stock scrubber is", Math.Abs(pi.fAmount * 3.6e6 - (gas ? 4500.0 : 1000.0)) < 1e-6 && pi.strUsePowerCT == spi.strUsePowerCT && Join(pi.aInputPts) == Join(spi.aInputPts)
                && new[] { pi.strIntPowerOn, pi.strIntPowerOff }.All(n => n.Contains("Ts" + key) && DataHandler.dictInteractions.ContainsKey(n)));
            JsonGasRespire gr = DataHandler.dictGasRespires["Ts" + key], sgr = DataHandler.dictGasRespires["AtmoScrubber02"];
            Check("  the game's own pump on it moves no gas itself and keeps the stock scrubber's clock, test and sound", gr.aGases.Length == 0 && gr.fSignalCheckRate == 1f && gr.strSignalCTMain == sgr.strSignalCTMain && gr.strAudioEmitterAir == sgr.strAudioEmitterAir
                && gr.strPtA == "GasInput" && gr.strPtB == "GasOutput" && gr.strCTA == (gas ? "TIsTsExtractorFeed" : sgr.strCTA));
            Dictionary<string, string> panel, was;
            Check("  its control panel is the stock scrubber's knob and sensor input", DataHandler.dictInteractions.ContainsKey("GUITs" + key) && DataHandler.dictGUIPropMaps.TryGetValue("TsExtractor", out panel) && DataHandler.dictGUIPropMaps.TryGetValue("AtmoScrubber02", out was)
                && panel["strGUIPrefab"] == was["strGUIPrefab"] && panel["strValidCOTrigger01"] == was["strValidCOTrigger01"] && was["strFriendlyName"] == "Contaminants AtmoScrubber" && cos[stem].mapGUIPropMaps.Contains("TsExtractor"));
            foreach (string t in new[] { "TIsRTAO2Installed", "TIsAirtightShipCan", "TIsAirPump02Installed", "TIsRCSValidInput", "TIsCanister", "TIsAirtightNoHuman" }.Where(DataHandler.dictCTs.ContainsKey))
                if (Accepted(t).Any(n => n.StartsWith(stem, StringComparison.Ordinal))) Check("  the game's test " + t + " does not take it", false);
            Check("  no stock job's part test takes it", !asked.Any(c => Accepted(c).Any(n => n.StartsWith(stem, StringComparison.Ordinal))));
        }

        string[] lost = loot.Values.Where(l => l != null && l.aLoots != null).SelectMany(l => l.aLoots.SelectMany(x => x.Split('|')).Select(Head).Where(n => n.Contains("Ts") && !loot.ContainsKey(n))).Distinct().ToArray();
        Check("no list anywhere names a list of ours that is not there; one that breaks drops what the stock scrubber does", lost.Length == 0
            && new[] { "ItmTsOxygen", "ItmTsExtractor" }.All(s => Join(loot[s + "Damage"].aLoots) == "[" + s + "Components=1.0x1]" && Join(loot[s + "Components"].aCOs) == Join(loot[scrubber + "Components"].aCOs)), Join(lost));
        Check("the gas extractor's inlet takes a vessel and never a room", DataHandler.dictCTs["TIsTsExtractorFeed"].aForbids.Contains("IsRoom") && DataHandler.dictCTs["TIsTsExtractorFeed"].aReqs.Contains("IsAirtight"));
        // As made it carries no mark, and is on A oxygen, B nitrogen.
        List<string> wrong = new List<string>();
        foreach (string p in new[] { "A", "B" })
            for (int i = 0; i < 6; i++)
            {
                string a = "ACTTsProduct" + p + gases[i], m = "IsTsExtract" + p + gases[i];
                bool first = gases[i] == (p == "A" ? "O2" : "N2");
                JsonInteraction ia = DataHandler.dictInteractions[a];
                CondTrigger t = DataHandler.dictCTs[ia.CTTestThem];
                if (conds.ContainsKey(m) == first || !first && !conds[m].bPersists) wrong.Add(m);
                if (!Accepted(ia.CTTestThem).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(first ? new[] { "ItmTsExtractor", "ItmTsExtractorOff" } : new string[0])) wrong.Add(a + " as made: " + Join(Accepted(ia.CTTestThem)));
                if (first ? gases.Count(g => t.aForbids.Contains("IsTsExtract" + p + g)) != 5 : !t.aReqs.Contains(m)) wrong.Add(a + "'s test");
            }
        Check("each product has one menu item at a time, for the gas it is on, sound and fitted; the choice is a mark the game keeps through saves and every change of form; as made, A oxygen and B nitrogen", wrong.Count == 0, Join(wrong));
        Check("  which says what it is on and what comes next: \"" + DataHandler.dictInteractions["ACTTsProductAO2"].strTitle + "\"", DataHandler.dictInteractions["ACTTsProductAO2"].strTitle == "Product A: Oxygen (next: carbon dioxide)" && DataHandler.dictInteractions["ACTTsProductBOff"].strTitle == "Product B: Off (next: nitrogen)");
        Check("the valve's mark is one the game keeps through saves and every change of form", conds["IsTsRegulator300kPa"].bPersists);

        Func<string, string[]> named = n => loot.Values.Where(l => l != null && (l.aLoots ?? new string[0]).Any(x => x.Split('|').Any(p => Head(p) == n))).Select(l => l.strName).OrderBy(n2 => n2, StringComparer.Ordinal).ToArray();
        string[] scrubbers = loot.Values.Where(l => l != null && l.strName != null && l.strName.EndsWith("Inv", StringComparison.Ordinal) && (l.aLoots ?? new string[0]).Any(x => x.Split('|').Any(p => Head(p) == scrubber + "OffLoose" || Head(p) == "ItmAtmoScrubber01OffLoose"))).Select(l => l.strName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Check("the oxygen extractor is sold in the " + scrubbers.Length + " lists that name a stock scrubber, and the gas extractor in all of them but Kang's own counter", scrubbers.Length > 10 && scrubbers.Contains("ItmTraderSanDiegoKangInv")
            && named("ItmTsOxygenOffLoose").SequenceEqual(scrubbers) && named("ItmTsExtractorOffLoose").SequenceEqual(scrubbers.Where(n => n != "ItmTraderSanDiegoKangInv")) && Field<int>(parts, "Sold") == scrubbers.Length, Join(scrubbers) + Join(named("ItmTsOxygenOffLoose")));
    }
}
