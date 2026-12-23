using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Ostranauts.Trading;

// The peroxide generator, its tank and its recovery condenser as made: forms, marks, figures, jobs, shops. Where they stand is in
// StandChecks, what they do in PeroxideRun.cs. Part of EquipmentTests.
internal static partial class EquipmentTests
{
    private static void PeroxideChecks(Assembly dll, List<string> shops, Dictionary<string, JsonCond> conds, List<string> asked)
    {
        Console.WriteLine("Peroxide generator, tank and condenser");
        const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Dictionary<string, JsonCondOwner> cos = DataHandler.dictCOs;
        Dictionary<string, Loot> loot = DataHandler.dictLoot;
        Type model = dll.GetType("Torchship.PeroxideModel", true), parts = dll.GetType("Torchship.PeroxideParts", true);
        string[] machine = { "Off", "On", "OffLoose", "Dmg", "DmgLoose" }, vessel = { "", "Loose", "Dmg", "DmgLoose" };
        var kinds = new[] { new { Name = "Generator", Mark = "IsTsPeroxideGen", Size = "2x3", Forms = machine, From = "ItmCooler01" }, new { Name = "Tank", Mark = "IsTsPeroxideTank", Size = "1x1", Forms = vessel, From = "ItmRTAN2" }, new { Name = "Condenser", Mark = "IsTsPeroxideCond", Size = "1x2", Forms = machine, From = "ItmCooler01" } };
        List<string> all = kinds.SelectMany(k => k.Forms.Select(f => "Itm" + k.Mark.Substring(2) + f)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Check("the forms are these " + all.Count + " and no others", all.SequenceEqual(cos.Keys.Where(n => n.StartsWith("ItmTsPeroxide", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal)) && Field<int>(parts, "Made") == all.Count);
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
                bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg"), on = f == "On", gen = k.Name == "Generator";
                List<string> undefined = Conds(co).Select(Head).Where(c => !conds.ContainsKey(c)).ToList();
                bool marked = Has(co, k.Mark) && Has(co, "IsTsPeroxide") == !loose && Has(co, "IsInstalled") == !loose && Has(co, "IsDamaged") == dmg && Has(co, "IsTsCoolant") == (!loose && k.Name == "Condenser")
                    && Conds(co).Select(Head).Distinct().Count() == Conds(co).Length && undefined.Count == 0;
                bool plain = !new[] { "IsAirtight", "StatVolume", "IsRTA", "IsVesselN2", "IsVessel01", "IsCooler", "IsPowered", "IsReadyHeat", "IsSignalable", "StatSolidTemp", "StatHeatArea", "StatTsPeroxide", "StatPower", "StatPowerMax" }.Any(c => Has(co, c)) && !Conds(co).Any(c => c.StartsWith("StatGas"))
                    && (co.aUpdateCommands ?? new string[0]).All(c => c.StartsWith("Destructable,")) && !(co.aInteractions ?? new string[0]).Any(a => a.StartsWith("GUI") && a != "GUIRenameItem");
                bool works = new[] { "IsPowerGen", "IsReadyRecharge", "IsPowerRecalc" }.All(c => Has(co, c) == (gen && on)) && (co.jsonPI == "TsPeroxideGen") == (gen && on) && (co.jsonPI == null) == !(gen && on) && (co.mapPoints ?? new string[0]).Any(p => p == "PowerOutput,8,0") == (gen && (on || f == "Off"))
                    && co.aInteractions.Contains("ACTTsPeroxStart") == (gen && f == "Off") && co.aInteractions.Contains("ACTTsPeroxStop") == (gen && on);
                bool figures = Amount(co, "StatMass") == figure("Mass") && Amount(co, "StatBasePrice") > 0 && (dmg || Amount(co, "StatBasePrice") == figure("Price")) && Amount(co, "StatInstallProgressMax") == figure("Install") && Amount(co, "StatUninstallProgressMax") == figure("Install") && Amount(co, "StatDamageMax") > 0;
                bool looks = it.nCols + "x" + it.aSocketAdds.Length / it.nCols == k.Size && it.aSocketForbids.Length == (it.nCols + 2) * (it.aSocketAdds.Length / it.nCols + 2) && it.aLights != null && it.aLights.Length == 0
                    && it.strImg == stem + (f == "Off" ? "" : f == "OffLoose" ? "Loose" : f) && co.strPortraitImg == it.strImg && it.strImgNorm == stem + (loose ? "Loosen" : "n");
                Check(stem + f + ": " + k.Size + ", marked, " + (gen && on ? "a producer to the game" : "no works of the stock part's") + ", its own figures and pictures, no lights but a list of them", marked && plain && works && figures && looks,
                    (marked ? "" : "marks ") + (plain ? "" : "not plain ") + (works ? "" : "works ") + (figures ? "" : "figures ") + (looks ? "" : "looks ") + Join(undefined) + Join(Conds(co)) + Join(co.aInteractions) + Join(co.aUpdateCommands) + Join(co.mapPoints) + co.jsonPI + " " + it.strImg + " " + it.strImgNorm);
            }
            var jobs = DataHandler.dictInstallables.Values.Where(j => j.strActionCO != null && k.Forms.Any(f => j.strActionCO == stem + f)).ToList();
            int theirs = DataHandler.dictInstallables.Values.Count(j => j.strActionCO != null && k.Forms.Any(f => j.strActionCO == k.From + f));
            List<string> missing = jobs.SelectMany(j => new[] { j.strActionCO, j.strStartInstall }.Concat(j.aLootCOs ?? new string[0]).Where(c => !string.IsNullOrEmpty(c) && (!cos.ContainsKey(c) || !c.StartsWith(stem)))
                .Concat(new[] { j.CTThem, j.CTUs, j.CTAllowUs }.Concat((j.aInputs ?? new string[0]).Select(Head)).Concat(j.aToolCTsUse ?? new string[0]).Where(c => c != null && !DataHandler.dictCTs.ContainsKey(c)))).ToList();
            Check(stem + ": the stock part's " + theirs + " jobs, every name its own; it goes in, comes out, breaks and is mended, fitted and loose", jobs.Count == theirs && missing.Count == 0 && jobs.Any(j => j.strActionCO == stem + packed && j.strStartInstall == stem + working)
                && jobs.Any(j => j.strActionCO == stem + working && Join(j.aLootCOs) == "[" + stem + packed + "]") && jobs.Any(j => j.strActionCO == stem + "Dmg" && Join(j.aLootCOs) == "[" + stem + working + "]") && jobs.Any(j => j.strActionCO == stem + "DmgLoose" && Join(j.aLootCOs) == "[" + stem + packed + "]"), jobs.Count + " " + Join(missing));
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
        string[] gasTests = { "TIsRTAO2Installed", "TIsAirtightShipCan", "TIsAirPump02Installed", "TIsRTAN2Installed" };
        Check("no pump, thruster or kiosk row of the game's takes the tank or the generator for one of its own", gasTests.Where(DataHandler.dictCTs.ContainsKey).All(t => !Accepted(t).Any(n => n.StartsWith("ItmTsPeroxide", StringComparison.Ordinal))));
        string[] forSale = all.Where(n => n.EndsWith("Loose") && !n.Contains("Dmg")).ToArray();
        Check("every list that sells the fittings sells all three, working, the tank empty", shops.Count > 0 && shops.All(s => forSale.All(n => loot[s].aLoots.Count(x => x.Split('|').Any(p => Head(p) == n)) == 1)));
        string[] scrap = (string[])parts.GetMethod("ScrapLines", any).Invoke(null, null);
        Check("K-Leg's Scrap Kiosk gets every damaged one and no working one", scrap.SelectMany(x => x.Split('|')).Select(Head).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(all.Where(n => n.EndsWith("DmgLoose"))), Join(scrap));
    }
}
