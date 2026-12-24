using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Ostranauts.Trading;

// The peroxide generator, its tank, its recovery condenser and the peroxide intake as made: forms, marks, figures, jobs, shops. Where they stand is in
// StandChecks, what they do in PeroxideRun.cs. Part of EquipmentTests.
internal static partial class EquipmentTests
{
    private static void PeroxideChecks(Assembly dll, List<string> shops, Dictionary<string, JsonCond> conds, List<string> asked)
    {
        Console.WriteLine("Peroxide generator, tank, condenser and intake");
        const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Dictionary<string, JsonCondOwner> cos = DataHandler.dictCOs;
        Dictionary<string, Loot> loot = DataHandler.dictLoot;
        Type model = dll.GetType("Torchship.PeroxideModel", true), parts = dll.GetType("Torchship.PeroxideParts", true);
        string[] machine = { "Off", "On", "OffLoose", "Dmg", "DmgLoose" }, vessel = { "", "Loose", "Dmg", "DmgLoose" }, switched = { "Off", "", "Loose", "Dmg", "DmgLoose" };
        // Packed: the size of the loose forms. Mended: what a repair makes, where that is not the form it is installed as.
        var kinds = new[]
        {
            new { Name = "Generator", Mark = "IsTsPeroxideGen", Size = "2x3", Packed = "2x3", Forms = machine, From = "ItmCooler01", Mended = "Off" }, new { Name = "Tank", Mark = "IsTsPeroxideTank", Size = "1x1", Packed = "1x1", Forms = vessel, From = "ItmRTAN2", Mended = "" },
            new { Name = "Condenser", Mark = "IsTsPeroxideCond", Size = "1x2", Packed = "1x2", Forms = machine, From = "ItmCooler01", Mended = "Off" },
            new { Name = "Intake", Mark = "IsTsPeroxideIntake", Size = "2x2", Packed = "2x1", Forms = switched, From = "ItmRCSDistro02", Mended = "" },
        };
        List<string> all = kinds.SelectMany(k => k.Forms.Select(f => "Itm" + k.Mark.Substring(2) + f)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Check("the forms are these " + all.Count + " and no others", all.SequenceEqual(cos.Keys.Where(n => n.StartsWith("ItmTsPeroxide", StringComparison.Ordinal) && !n.StartsWith("ItmTsPeroxideJet", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal)) && Field<int>(parts, "Made") == all.Count);
        Console.WriteLine("      figures (placeholders): part, kg, $, $ damaged, install/uninstall work, repair work, toughness; source");
        foreach (var k in kinds)
        {
            string stem = "Itm" + k.Mark.Substring(2);
            object fig = model.GetField(k.Name, any).GetValue(null);
            Func<string, double> figure = n => Convert.ToDouble(fig.GetType().GetField(n, any).GetValue(fig));
            string working = k.Forms[0], packed = k.Forms.First(f => f.EndsWith("Loose"));
            foreach (string f in k.Forms)
            {
                JsonCondOwner co = cos[stem + f];
                JsonItemDef it = DataHandler.dictItemDefs[co.strItemDef];
                bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg"), on = f == "On", gen = k.Name == "Generator", intake = k.Name == "Intake", fed = intake && !loose && !dmg;
                List<string> undefined = Conds(co).Select(Head).Where(c => !conds.ContainsKey(c)).ToList();
                bool marked = Has(co, k.Mark) && Has(co, "IsTsPeroxide") == !loose && Has(co, "IsInstalled") == !loose && Has(co, "IsDamaged") == dmg && Has(co, "IsTsCoolant") == (!loose && k.Name == "Condenser")
                    && Conds(co).Select(Head).Distinct().Count() == Conds(co).Length && undefined.Count == 0;
                bool plain = !new[] { "IsAirtight", "StatVolume", "IsRTA", "IsVesselN2", "IsVessel01", "IsCooler", "IsReadyHeat", "StatSolidTemp", "StatHeatArea", "StatTsPeroxide", "StatPower", "StatPowerMax", "IsRYO", "IsKang" }.Any(c => Has(co, c)) && Has(co, "IsPowered") == (fed && f == "") && Has(co, "IsSignalable") == fed && !Conds(co).Any(c => c.StartsWith("StatGas"))
                    && (co.aUpdateCommands ?? new string[0]).All(c => c.StartsWith("Destructable,") || fed && c == "Electrical,Electrical") && !(co.aInteractions ?? new string[0]).Any(a => a.StartsWith("GUI") && a != "GUIRenameItem");
                bool works = new[] { "IsPowerGen", "IsReadyRecharge", "IsPowerRecalc" }.All(c => Has(co, c) == (gen && on)) && (co.jsonPI == "TsPeroxideGen") == (gen && on) && (co.jsonPI == null) == !(gen && on || fed) && (co.jsonPI == "TsPeroxideIntake") == fed && !(co.mapPoints ?? new string[0]).Any(p => p.Contains("GasInput") || p.StartsWith("Power") && p != "PowerOutput,8,0" && !fed) && (co.mapPoints ?? new string[0]).Any(p => p == "PowerOutput,8,0") == (gen && (on || f == "Off"))
                    && (co.aInteractions ?? new string[0]).Contains("ACTTsPeroxStart") == (gen && f == "Off") && (co.aInteractions ?? new string[0]).Contains("ACTTsPeroxStop") == (gen && on);
                bool figures = Amount(co, "StatMass") == figure("Mass") && Amount(co, "StatBasePrice") > 0 && (dmg || Amount(co, "StatBasePrice") == figure("Price")) && Amount(co, "StatInstallProgressMax") == figure("Install") && Amount(co, "StatUninstallProgressMax") == figure("Install") && Amount(co, "StatDamageMax") > 0;
                bool looks = it.nCols + "x" + it.aSocketAdds.Length / it.nCols == (loose ? k.Packed : k.Size) && it.aSocketForbids.Length == (it.nCols + 2) * (it.aSocketAdds.Length / it.nCols + 2) && it.aLights != null && it.aLights.Length == 0
                    && it.strImg == stem + (f == "Off" ? "" : f == "OffLoose" ? "Loose" : intake && f == "" ? "On" : f) && co.strPortraitImg == it.strImg && it.strImgNorm == stem + (loose ? "Loosen" : "n");
                Check(stem + f + ": " + (loose ? k.Packed : k.Size) + ", marked, " + (gen && on ? "a producer to the game" : fed ? "wired as the Kang" : "no works of the stock part's") + ", its own figures and pictures, no lights but a list of them", marked && plain && works && figures && looks,
                    (marked ? "" : "marks ") + (plain ? "" : "not plain ") + (works ? "" : "works ") + (figures ? "" : "figures ") + (looks ? "" : "looks ") + Join(undefined) + Join(Conds(co)) + Join(co.aInteractions) + Join(co.aUpdateCommands) + Join(co.mapPoints) + co.jsonPI + " " + it.strImg + " " + it.strImgNorm);
            }
            var jobs = DataHandler.dictInstallables.Values.Where(j => j.strActionCO != null && k.Forms.Any(f => j.strActionCO == stem + f)).ToList();
            int theirs = DataHandler.dictInstallables.Values.Count(j => j.strActionCO != null && k.Forms.Any(f => j.strActionCO == k.From + f));
            List<string> missing = jobs.SelectMany(j => new[] { j.strActionCO, j.strStartInstall }.Concat(j.aLootCOs ?? new string[0]).Where(c => !string.IsNullOrEmpty(c) && (!cos.ContainsKey(c) || !c.StartsWith(stem)))
                .Concat(new[] { j.CTThem, j.CTUs, j.CTAllowUs }.Concat((j.aInputs ?? new string[0]).Select(Head)).Concat(j.aToolCTsUse ?? new string[0]).Where(c => c != null && !DataHandler.dictCTs.ContainsKey(c)))).ToList();
            Check(stem + ": the stock part's " + theirs + " jobs, every name its own; it goes in, comes out, breaks and is mended, fitted and loose", jobs.Count == theirs && missing.Count == 0 && jobs.Any(j => j.strActionCO == stem + packed && j.strStartInstall == stem + working)
                && jobs.Any(j => j.strActionCO == stem + working && Join(j.aLootCOs) == "[" + stem + packed + "]") && jobs.Any(j => j.strActionCO == stem + "Dmg" && Join(j.aLootCOs) == "[" + stem + k.Mended + "]") && jobs.Any(j => j.strActionCO == stem + "DmgLoose" && Join(j.aLootCOs) == "[" + stem + packed + "]"), jobs.Count + " " + Join(missing));
            Check(stem + ": mended with " + Join(jobs.First(j => j.strName.EndsWith("Repair")).aInputs), jobs.Where(j => j.strName.EndsWith("Repair")).All(j => j.aInputs.Length > 0));
            Check(stem + ": worn out, each form becomes its damaged form", k.Forms.Where(f => !f.StartsWith("Dmg")).All(f =>
            {
                string cmd = (cos[stem + f].aUpdateCommands ?? new string[0]).FirstOrDefault(x => x.StartsWith("Destructable,")), list = cmd == null ? null : cmd.Split(',')[2], act = list != null && loot.ContainsKey(list) ? Head(loot[list].aCOs[0]) : null;
                string to = act != null && DataHandler.dictInteractions.ContainsKey(act) ? DataHandler.dictInteractions[act].objLootModeSwitch : null;
                return to != null && Head(loot[to].aCOs[0]) == stem + "Dmg" + (f.EndsWith("Loose") ? "Loose" : "");
            }));
            Console.WriteLine("      " + (string)fig.GetType().GetField("Called", any).GetValue(fig) + ": " + string.Join(" / ", new[] { figure("Mass"), figure("Price"), Amount(cos[stem + "Dmg"], "StatBasePrice"), figure("Install"), figure("Repair"), figure("Damage") }.Select(v => v.ToString("0.##")).ToArray()) + "; " + fig.GetType().GetField("Source", any).GetValue(fig));
        }
        JsonCond fuel = conds["StatTsPeroxide"];
        Check("the peroxide in a tank is saved with it and carried through every change of form (bPersists), and no gas to the game", fuel.bPersists && conds["StatLiqD2O"].bPersists && !fuel.strName.StartsWith("StatGas") && DataHandler.dictGasRespires.Values.All(g => !LitJson.JsonMapper.ToJson(g).Contains("Peroxide")));
        JsonPowerInfo pi = DataHandler.dictPowerInfo["TsPeroxideGen"], rtg = DataHandler.dictPowerInfo["RTG01"];
        Check("its power entry is the stock RTG's but for the amount, which gives nothing worth having over a year", pi.strRechargeCT == rtg.strRechargeCT && pi.strUsePowerCT == rtg.strUsePowerCT && pi.fAmount > 0 && pi.fAmount * 3.2e7 < 1e-4 && pi.aInputPts.Length == rtg.aInputPts.Length);
        foreach (string a in new[] { "ACTTsPeroxStart", "ACTTsPeroxStop" })
        {
            CondTrigger ct = DataHandler.dictCTs[DataHandler.dictInteractions[a].CTTestThem];
            string form = a.EndsWith("Start") ? "Off" : "On";
            Check(a + " is offered on the generator that is " + (form == "Off" ? "stopped" : "running") + " and on nothing else", Join(Accepted(ct.strName)) == "[ItmTsPeroxideGen" + form + "]", Join(Accepted(ct.strName)));
        }
        List<string> taken = asked.Where(c => Accepted(c).Any(n => n.StartsWith("ItmTsPeroxide", StringComparison.Ordinal))).ToList();
        Check("no stock job's part test takes one of them", taken.Count == 0, Join(taken));
        string[] gasTests = { "TIsRTAO2Installed", "TIsAirtightShipCan", "TIsAirPump02Installed", "TIsRTAN2Installed", "TIsRCSValidInput" };
        Check("no pump, thruster or kiosk row of the game's takes one of them for one of its own, the test for a jet's gas canister too", gasTests.Where(DataHandler.dictCTs.ContainsKey).All(t => !Accepted(t).Any(n => n.StartsWith("ItmTsPeroxide", StringComparison.Ordinal))));
        // The intake against the stock one.
        Func<string, JsonItemDef> laid = n => DataHandler.dictItemDefs[cos[n].strItemDef];
        foreach (string[] p in new[] { new[] { "ItmTsPeroxideIntake", "ItmRCSDistro02" } })
            Check(p[0] + ": every form asks for, claims and keeps clear the tiles " + p[1] + " does", new[] { "", "Loose", "Dmg", "DmgLoose" }.All(f => laid(p[0] + f).aSocketAdds.SequenceEqual(laid(p[1] + f).aSocketAdds) && laid(p[0] + f).aSocketReqs.SequenceEqual(laid(p[1] + f).aSocketReqs) && laid(p[0] + f).aSocketForbids.SequenceEqual(laid(p[1] + f).aSocketForbids)));
        JsonCondOwner jet = cos["ItmTsPeroxideJet"];
        Check("the peroxide jet is the part 0.13.0 had, but for its heat, which is the gas's: 50 kg, $8,140, strength 1, on the CL-03's tiles", Amount(jet, "StatMass") == 50 && Amount(jet, "StatBasePrice") == 8140 && Amount(jet, "StatInstallProgressMax") == 1200 && Amount(jet, "StatDamageMax") == 15 && Amount(jet, "StatThrustStrength") == 1 && Amount(jet, "StatThrustExhaustV") == 1 && new[] { "", "Loose", "Dmg", "DmgLoose" }.All(f => laid("ItmTsPeroxideJet" + f).aSocketAdds.SequenceEqual(laid("ItmRCSCluster03" + f).aSocketAdds)));
        string[] hand = { "ACTTsPeroxIntakeOff", "ACTTsPeroxIntakeOn" };
        Func<string, string, bool> offered = (act, off) => { CondTrigger t = DataHandler.dictCTs[DataHandler.dictInteractions[act].CTTestThem]; return t.aReqs.Contains("IsTsPeroxideIntake") && (off == "req" ? t.aReqs : t.aForbids).Contains("IsOverrideOff"); };
        Check("the intake is switched off and on by hand while it is fitted and whole, on the game's own mark, which is saved", new[] { "", "Off", "Loose", "Dmg", "DmgLoose" }.All(f => hand.All(a => (cos["ItmTsPeroxideIntake" + f].aInteractions ?? new string[0]).Contains(a) == (f == "" || f == "Off"))) && offered(hand[0], "forbid") && offered(hand[1], "req") && conds["IsOverrideOff"].bPersists);
        Check("  and it says that peroxide goes first, and how to stop that", cos["ItmTsPeroxideIntake"].strDesc.Contains("burn it before ordinary gas; switch the intake off and they burn ordinary gas only"));
        Check("the intake that is off or damaged is in no list of the game's; the one that is on is", Has(cos["ItmTsPeroxideIntakeDmg"], "IsOff") && Has(cos["ItmTsPeroxideIntakeOff"], "IsOff") && Accepted("TIsRCSDistroInstalledOn").Contains("ItmTsPeroxideIntake") && !Accepted("TIsRCSDistroInstalledOn").Contains("ItmTsPeroxideIntakeOff"));
        Check("the intake's tank stands where the Kang's canister does, and its power comes in where the Kang's does", Join(cos["ItmTsPeroxideIntake"].mapPoints).Replace("TsFeed", "GasInput01") == Join(cos["ItmRCSDistro02"].mapPoints) && Join(cos["ItmTsPeroxideIntakeOff"].mapPoints) == Join(cos["ItmTsPeroxideIntake"].mapPoints));
        JsonPowerInfo draws = DataHandler.dictPowerInfo["TsPeroxideIntake"], kang = DataHandler.dictPowerInfo["RCSDistro02"];
        Check("it draws 50 W and is switched on and off by power as the Kang is", Math.Abs(draws.fAmount * 3.6e6 - 50.0) < 1e-6 && draws.strUsePowerCT == kang.strUsePowerCT && draws.bAllowExtPower == kang.bAllowExtPower && Join(draws.aInputPts) == Join(kang.aInputPts)
            && new[] { draws.strIntPowerOn, draws.strIntPowerOff }.All(n => n.Contains("TsPeroxideIntake") && DataHandler.dictInteractions.ContainsKey(n)));
        string[] forSale = all.Where(n => n.EndsWith("Loose") && !n.Contains("Dmg")).ToArray();
        Check("every list that sells the fittings sells all four, working, the tank empty", shops.Count > 0 && shops.All(s => forSale.All(n => loot[s].aLoots.Count(x => x.Split('|').Any(p => Head(p) == n)) == 1)));
        string[] scrap = (string[])parts.GetMethod("ScrapLines", any).Invoke(null, null);
        Check("K-Leg's Scrap Kiosk gets every damaged one and no working one", scrap.SelectMany(x => x.Split('|')).Select(Head).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(all.Where(n => n.EndsWith("DmgLoose"))), Join(scrap));
    }
}
