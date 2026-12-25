using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

// The atmosphere scoop and the 4x4 bulk tank as made: forms, marks, figures, footprints, points, power, actions, jobs and
// shops. What the scoop does is in ScoopModel (tools/torch-tests.sh); nothing here runs it. Part of EquipmentTests.
internal static partial class EquipmentTests
{
    private static void ScoopChecks(Assembly dll, Dictionary<string, JsonCond> conds, List<string> asked)
    {
        Console.WriteLine("Atmosphere scoop and the 4x4 bulk tank");
        const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Dictionary<string, JsonCondOwner> cos = DataHandler.dictCOs;
        Dictionary<string, Loot> loot = DataHandler.dictLoot;
        Func<string, JsonItemDef> laid = n => DataHandler.dictItemDefs[cos[n].strItemDef];
        Type model = dll.GetType("Torchship.ScoopModel", true), parts = dll.GetType("Torchship.ScoopParts", true);
        object fig = model.GetField("Part", any).GetValue(null);
        Func<string, double> figure = n => Convert.ToDouble(fig.GetType().GetField(n, any).GetValue(fig));
        string[] forms = { "", "Off", "Loose", "Dmg", "DmgLoose" };
        const string stem = "ItmTsScoop";
        List<string> all = forms.Select(f => stem + f).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Check("the scoop's forms are these five and no others, counted", all.SequenceEqual(cos.Keys.Where(n => n.StartsWith(stem, StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal)) && Field<int>(parts, "Made") == 5);
        foreach (string f in forms)
        {
            JsonCondOwner co = cos[stem + f];
            JsonItemDef it = laid(stem + f);
            bool loose = f.EndsWith("Loose"), dmg = f.StartsWith("Dmg"), working = !loose && !dmg;
            List<string> undefined = Conds(co).Select(Head).Where(c => !conds.ContainsKey(c)).ToList();
            bool marked = Has(co, "IsTsScoop") && Has(co, "IsInstalled") == !loose && Has(co, "IsDamaged") == dmg && !Has(co, "IsKang") && !Has(co, "IsRCSReg") && !Has(co, "IsNonHighlightable")
                && Conds(co).Select(Head).Distinct().Count() == Conds(co).Length && undefined.Count == 0 && Has(co, "IsPowered") == (f == "") && Has(co, "IsOff") == (f != "");
            bool figures = Amount(co, "StatMass") == figure("Mass") && (dmg || Amount(co, "StatBasePrice") == figure("Price")) && Amount(co, "StatInstallProgressMax") == figure("Install") && Amount(co, "StatDamageMax") > 0;
            int w = it.nCols, h = it.aSocketAdds.Length / it.nCols;
            bool size = w == 4 && h == (loose ? 3 : 5) && it.aSocketForbids.Length == (w + 2) * (h + 2) && it.aSocketReqs.Length == (w + 2) * (h + 2);
            bool deck = loose ? it.aSocketAdds.All(t => t == "TILItemAdds")
                : it.aSocketAdds.All(t => t == "TIL2DeckAdds") && it.aSocketReqs.Where(t => t != "Blank").Count() == 20 && it.aSocketReqs.Where(t => t != "Blank").All(t => t == "TILFloor")
                  && it.aSocketForbids.Where(t => t != "Blank").Count() == 21 && it.aSocketForbids.Count(t => t == "TIL2DeckForbids") == 20 && it.aSocketForbids[6 * 6 + 3] == "TILObstruction";
            bool looks = it.strImg == stem + (f == "" ? "On" : f == "Off" ? "" : f) && it.strImgNorm == stem + (loose ? "Loosen" : "n") && it.aLights != null && it.aLights.Length == 0;
            string[] acts = co.aInteractions ?? new string[0];
            bool works = (co.jsonPI == "TsScoop") == !(loose || dmg) && acts.Contains("ACTTsScoopOpen") == working && acts.Contains("ACTTsScoopShut") == working
                && (working ? Join(co.mapPoints) == "[use,8,-48, LOS,8,-48, Power,8,-32, TsScoopOut,-8,-48]" : loose ? co.mapPoints == null : Join(co.mapPoints) == "[use,8,-48, LOS,8,-48]");
            Check(stem + f + ": " + w + "x" + h + (loose ? " packed" : " through the deck") + ", marked, no thruster intake, its own figures, pictures, points and lever", marked && figures && size && deck && looks && works,
                (marked ? "" : "marks ") + (figures ? "" : "figures ") + (size ? "" : "size ") + (deck ? "" : "tiles ") + (looks ? "" : "looks ") + (works ? "" : "works ") + Join(undefined) + Join(Conds(co)) + Join(acts) + Join(co.mapPoints) + " " + co.jsonPI + " " + it.strImg);
        }
        Console.WriteLine("      Atmosphere Scoop (placeholders): " + string.Join(" / ", new[] { figure("Mass"), figure("Price"), Amount(cos[stem + "Dmg"], "StatBasePrice"), figure("Install"), figure("Repair"), figure("Damage") }.Select(v => v.ToString("0.##")).ToArray()) + "; " + fig.GetType().GetField("Source", any).GetValue(fig));
        var jobs = DataHandler.dictInstallables.Values.Where(j => j.strActionCO != null && all.Contains(j.strActionCO)).ToList();
        int theirs = DataHandler.dictInstallables.Values.Count(j => j.strActionCO != null && forms.Any(f => j.strActionCO == "ItmRCSDistro02" + f));
        Check(stem + ": the Kang's " + theirs + " jobs, every name its own; it goes in, comes out, breaks and is mended", jobs.Count == theirs && jobs.Any(j => j.strActionCO == stem + "Loose" && j.strStartInstall == stem + "Off")
            && jobs.Any(j => j.strActionCO == stem && Join(j.aLootCOs) == "[" + stem + "Loose]") && jobs.Any(j => j.strActionCO == stem + "DmgLoose" && Join(j.aLootCOs) == "[" + stem + "Loose]")
            && jobs.SelectMany(j => new[] { j.strActionCO, j.strStartInstall }.Concat(j.aLootCOs ?? new string[0])).Where(c => !string.IsNullOrEmpty(c)).All(c => c.StartsWith(stem, StringComparison.Ordinal) && cos.ContainsKey(c)), jobs.Count + "");
        JsonPowerInfo pi = DataHandler.dictPowerInfo["TsScoop"], kang = DataHandler.dictPowerInfo["RCSDistro02"];
        Check("it draws the stock CO2 scrubber's 3,960 W at most, switched on and off by power as the Kang is, no turbo", Math.Abs(pi.fAmount * 3.6e6 - 3960.0) < 1e-6 && pi.strUsePowerCT == kang.strUsePowerCT && Join(pi.aInputPts) == Join(kang.aInputPts) && pi.strOverrideCond == null
            && new[] { pi.strIntPowerOn, pi.strIntPowerOff }.All(n => n.Contains("TsScoop") && DataHandler.dictInteractions.ContainsKey(n)));
        Func<string, string> them = a => DataHandler.dictInteractions[a].CTTestThem;
        Check("Shut Mouth is offered on a fitted scoop, on or off; Open Mouth on none as made, since none starts shut by hand", them("ACTTsScoopOpen") != null && them("ACTTsScoopShut") != null
            && DataHandler.dictCTs[them("ACTTsScoopOpen")].aReqs.Contains("IsOverrideOff") && DataHandler.dictCTs[them("ACTTsScoopShut")].aForbids.Contains("IsOverrideOff")
            && Accepted(them("ACTTsScoopOpen")).Count == 0 && Accepted(them("ACTTsScoopShut")).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(new[] { stem, stem + "Off" }), Join(Accepted(them("ACTTsScoopShut"))) + Join(Accepted(them("ACTTsScoopOpen"))));
        Check("the game keeps IsOverrideOff through a change of form (the mouth lever stays where it was put)", conds["IsOverrideOff"].bPersists);
        Check("it is in none of the game's lists of thruster intakes, and no stock job's part test takes it", !Accepted("TIsRCSDistroInstalledOn").Any(n => n.StartsWith(stem)) && !asked.Any(c => Accepted(c).Any(n => n.StartsWith(stem, StringComparison.Ordinal))));
        Check("no pump, vessel or kiosk test of the game's takes it", new[] { "TIsRTAO2Installed", "TIsAirtightShipCan", "TIsAirPump02Installed", "TIsRTAN2Installed", "TIsRCSValidInput", "TIsCanister" }.Where(DataHandler.dictCTs.ContainsKey).All(t => !Accepted(t).Any(n => n.StartsWith(stem, StringComparison.Ordinal))));
        List<string> shops = loot.Where(l => l.Value.aLoots != null && l.Value.aLoots.Any(x => x.Split('|').Any(p => Head(p) == "ItmTsTank4x4N2Loose"))).Select(l => l.Key).ToList();
        Check("sold, loose, in every list that sells the 4x4 tank (" + shops.Count + "), and only there", shops.Count > 0 && shops.All(s => loot[s].aLoots.Count(x => x.Split('|').Any(p => Head(p) == stem + "Loose")) == 1)
            && loot.Where(l => l.Value.aLoots != null && l.Value.aLoots.Any(x => x.Split('|').Any(p => Head(p) == stem + "Loose"))).All(l => shops.Contains(l.Key)), Join(shops));
        Check("the 4x4 is sold wherever the 3x5 is", loot.Where(l => l.Value.aLoots != null && l.Value.aLoots.Any(x => x.Split('|').Any(p => Head(p) == "ItmTsTank3x5N2Loose"))).All(l => shops.Contains(l.Key)));

        Console.WriteLine("The 4x4 bulk tank, wholly under the deck (the author: \"No head.\")");
        JsonItemDef big = DataHandler.dictItemDefs["ItmCanisterN2Big"];
        Check("the stock 7x7's walkable ring is as read: TILSubfloorAdds adds IsSubTile only, and TILSubfloorForbids keeps off another thing under the floor",
            big.aSocketAdds.Contains("TILSubfloorAdds") && big.aSocketForbids.Contains("TILSubfloorForbids") && Join(loot["TILSubfloorAdds"].aCOs) == "[IsSubTile=1.0x1]" && Join(loot["TILSubfloorForbids"].aCOs) == "[IsSubTile=1.0x1]");
        foreach (string gas in new[] { "O2", "N2", "CO2", "Gas" })
            foreach (string f in new[] { "", "Dmg", "Loose", "DmgLoose" })
            {
                string n = "ItmTsTank4x4" + gas + f;
                JsonItemDef it = laid(n);
                bool loose = f.EndsWith("Loose");
                bool ok = it.nCols == 4 && it.aSocketAdds.Length == 16 && it.aSocketReqs.Length == 36 && it.aSocketForbids.Length == 36;
                if (loose) ok = ok && it.aSocketAdds.All(t => t == "TILItemAdds");
                else ok = ok && it.aSocketAdds.All(t => t == "TILSubfloorAdds") && it.aSocketReqs.Count(t => t == "TILFloor") == 16 && it.aSocketReqs.Count(t => t == "Blank") == 20
                    && it.aSocketForbids.Count(t => t == "TILSubfloorForbids") == 16 && it.aSocketForbids.Count(t => t == "Blank") == 20;
                Check(n + (loose ? ": 4x4 loose" : ": all 16 tiles under the floor and walkable, no head, no obstruction"), ok, Join(it.aSocketAdds) + Join(it.aSocketForbids));
            }
        Check("it weighs " + Amount(cos["ItmTsTank4x4N2"], "StatMass") + " kg empty and holds 13.2 m3 at 41.4 MPa", Amount(cos["ItmTsTank4x4N2"], "StatVolume") == 13.2 && Amount(cos["ItmTsTank4x4N2"], "StatGasPressureMax") == 41400.0 && Amount(cos["ItmTsTank4x4N2"], "StatMass") == 1307);
    }
}
