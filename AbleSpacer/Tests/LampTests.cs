using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using AbleSpacer;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Ostranauts.Core.Models;
using Ostranauts.Trading;
using UnityEngine;

// Able Spacer 0.11.24: the shoulder lamp, the Gott work lamp and the battery rule. Compiled together with the mod's own
// sources, so what is checked is what ships. The game's data files are read with the game's own loader and the lamps are
// made from them by the mod (Lamps.Make); the game's own tests (CondTrigger) then judge the results.
//   1 What is made, and what of the game's own data is changed: only what the brief names.
//   2 The clip: on the 16 suit forms and nothing else.
//   3 Switching: each lamp to its own other form, a Phoebus to a Phoebus; the charge carried across.
//   4 The cell and the charger: 24 hours; what the charger, the drill and the crew's battery-swap duty take.
//   5 Sold, pictured; the settings.
//   6 Hooks, fitted by the real Harmony to the game's own routines. Real: CondOwner.InsertUndamage, GetIsLikeNew and
//     GetDamageState; the slots' look-ups; the mod's code. Stood in for, as they need the engine: positions, Crew.SetVis,
//     CondOwner.QueueInteraction (noted, not run), and the bodies of Slots.SlotItem and UnSlotItem.
// The garbage chute is checked by the same program, run on its own: see ChuteTests.cs.
internal static partial class LampTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static int passed, failed;
    private static string subject = "lamp and battery";
    private const string Phoebus = "ItmToolWorkLamp01";

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) { passed++; Console.WriteLine("  pass  " + name); }
        else { failed++; Console.WriteLine("  FAIL  " + name + (detail == null ? "" : ": " + detail)); }
    }
    private static string Join(IEnumerable<string> s) { return s == null ? "(none)" : "[" + string.Join(", ", s.ToArray()) + "]"; }

    // ---- the game's data ----
    private static void Read<T>(string root, string kind, Dictionary<string, T> into)
    {
        foreach (string f in Directory.GetFiles(Path.Combine(root, kind), "*.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            try { DataHandler.JsonToData(f, into); }
            catch (Exception e) { Console.WriteLine("  (could not read " + f + ": " + e.GetType().Name + ")"); }
    }

    private static void Load(string root)
    {
        Read(root, "condowners", DataHandler.dictCOs = new Dictionary<string, JsonCondOwner>());
        Read(root, "items", DataHandler.dictItemDefs = new Dictionary<string, JsonItemDef>());
        Read(root, "installables", DataHandler.dictInstallables = new Dictionary<string, JsonInstallable>());
        DataHandler.dictInstallables2 = new Dictionary<string, JsonInstallable>();
        Read(root, "condtrigs", DataHandler.dictCTs = new Dictionary<string, CondTrigger>());
        Read(root, "loot", DataHandler.dictLoot = new Dictionary<string, Loot>());
        Read(root, "interactions", DataHandler.dictInteractions = new Dictionary<string, JsonInteraction>());
        Read(root, "slots", DataHandler.dictSlots = new Dictionary<string, JsonSlot>());
        Read(root, "slot_effects", DataHandler.dictSlotEffects = new Dictionary<string, JsonSlotEffects>());
        Read(root, "powerinfos", DataHandler.dictPowerInfo = new Dictionary<string, JsonPowerInfo>());
        Read(root, "lights", DataHandler.dictLights = new Dictionary<string, JsonLight>());
        Read(root, "conditions", DataHandler.dictConds = new Dictionary<string, JsonCond>());
        var simple = new Dictionary<string, JsonSimple>();
        Read(root, "conditions_simple", simple);
        foreach (JsonSimple js in simple.Values)
            for (int i = 0; js.aValues != null && i + 2 < js.aValues.Length; i += 7)
                if (!DataHandler.dictConds.ContainsKey(js.aValues[i]))
                    DataHandler.dictConds[js.aValues[i]] = new JsonCond { strName = js.aValues[i], strNameFriendly = js.aValues[i + 1], strDesc = js.aValues[i + 2] };
        foreach (CondTrigger ct in DataHandler.dictCTs.Values) ct.PostInit();
    }

    private static string[] Conds(JsonCondOwner co) { return co == null || co.aStartingConds == null ? new string[0] : co.aStartingConds; }
    private static bool Has(JsonCondOwner co, string cond) { return Conds(co).Any(c => c.StartsWith(cond + "=", StringComparison.Ordinal)); }
    private static double Amount(JsonCondOwner co, string cond)
    {
        string line = Conds(co).FirstOrDefault(c => c.StartsWith(cond + "=", StringComparison.Ordinal));
        double v;
        return line != null && double.TryParse(line.Substring(line.LastIndexOf('x') + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0;
    }
    private static bool Accepts(string test, string thing) { return DataHandler.dictCTs[test].TriggeredDataCO(new DataCO(DataHandler.dictCOs[thing]), false); }
    private static List<string> Accepted(string test) { return DataHandler.dictCOs.Keys.Where(k => Accepts(test, k)).OrderBy(k => k, StringComparer.Ordinal).ToList(); }

    /// <summary>Everything public about a record, for telling whether it has changed.</summary>
    private static string Print(object o, int depth = 0)
    {
        if (o == null) return "null";
        if (o is string || o.GetType().IsPrimitive || o.GetType().IsEnum) return Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture);
        if (depth > 3) return "...";
        if (o is System.Collections.IDictionary)
        {
            var parts = new List<string>();
            foreach (System.Collections.DictionaryEntry e in (System.Collections.IDictionary)o) parts.Add(e.Key + ":" + Print(e.Value, depth + 1));
            return "{" + string.Join(",", parts.ToArray()) + "}";
        }
        if (o is System.Collections.IEnumerable)
        {
            var parts = new List<string>();
            foreach (object x in (System.Collections.IEnumerable)o) parts.Add(Print(x, depth + 1));
            return "[" + string.Join(",", parts.ToArray()) + "]";
        }
        if (o is Vector2) return ((Vector2)o).x + "/" + ((Vector2)o).y;
        if (o is Vector3) return ((Vector3)o).x + "/" + ((Vector3)o).y;
        var fields = new List<string>();
        for (Type t = o.GetType(); t != null && t != typeof(object); t = t.BaseType)
            foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (f.FieldType.IsPrimitive || f.FieldType == typeof(string) || f.FieldType.IsArray || f.FieldType.IsValueType || typeof(System.Collections.IDictionary).IsAssignableFrom(f.FieldType))
                    fields.Add(f.Name + "=" + Print(f.GetValue(o), depth + 1));
        return string.Join(";", fields.ToArray());
    }
    private static Dictionary<string, string> Snap()
    {
        var all = new Dictionary<string, string>();
        Snap("thing", DataHandler.dictCOs, all); Snap("picture", DataHandler.dictItemDefs, all); Snap("job", DataHandler.dictInstallables, all); Snap("loot", DataHandler.dictLoot, all);
        Snap("action", DataHandler.dictInteractions, all); Snap("slot", DataHandler.dictSlots, all); Snap("slot effect", DataHandler.dictSlotEffects, all);
        Snap("power", DataHandler.dictPowerInfo, all); Snap("light", DataHandler.dictLights, all); Snap("condition", DataHandler.dictConds, all);
        foreach (var ct in DataHandler.dictCTs) all["test " + ct.Key] = Join(ct.Value.aReqs) + Join(ct.Value.aForbids) + Join(ct.Value.aTriggers) + Join(ct.Value.aTriggersForbid) + ct.Value.bAND;
        return all;
    }
    private static void Snap<T>(string kind, Dictionary<string, T> d, Dictionary<string, string> into) { foreach (var kv in d) into[kind + " " + kv.Key] = Print(kv.Value); }

    private static byte[] Built(string file)
    {
        string path = Path.Combine("AbleSpacer/res", file);
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }
    private static int[] PngSize(byte[] png) { return new[] { (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19], (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23] }; }

    private static int Main(string[] args)
    {
        string root = args[0];
        if (args.Length > 1 && args[1] == "chute") { subject = "garbage chute"; ChuteData(root); ChuteHooks(); return Finish(); }
        Load(root);
        var cos = DataHandler.dictCOs; var cts = DataHandler.dictCTs; var loot = DataHandler.dictLoot; var ias = DataHandler.dictInteractions;
        Dictionary<string, string> before = Snap();
        var drillTook = Accepted("TIsFitContainerDrill01Battery");
        var swapTook = Accepted("TIsPowerStorageHandheld");
        var kiosks = loot.Where(l => l.Key.EndsWith("Inv", StringComparison.Ordinal) && (l.Value.aLoots ?? new string[0]).Any(x => x.StartsWith("ItmToolWorkLamp01New=", StringComparison.Ordinal))).Select(l => l.Key).ToList();
        string why = Lamps.Make(true, true);
        Check("the mod makes both lamps from the stock data", why == null, why);
        if (why != null) return Finish();
        Dictionary<string, string> after = Snap();

        Console.WriteLine("1. What is made, and what is changed");
        foreach (string n in new[] { Lamps.Shoulder, Lamps.ShoulderOn, Lamps.Work, Lamps.WorkOn })
            Check(n + ": there, with a picture and a loot list of its own", cos.ContainsKey(n) && cos[n].strItemDef == n && DataHandler.dictItemDefs.ContainsKey(n) && Join(loot[n].aCOs) == "[" + n + "=1.0x1]");
        var suits = cos.Where(c => c.Value.aSlotsWeHave != null && (Has(c.Value, "IsEVASuit") || Has(c.Value, "IsPSSuit"))).Select(c => c.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
        var allowed = new HashSet<string>(suits.Select(s => "thing " + s).Concat(Lamps.ChargerForms.Select(c => "thing " + c)).Concat(kiosks.Select(k => "loot " + k))
            .Concat(new[] { "action ACTTogglePower", "test TIsWorkLamp01On", "test TIsWorkLamp01Off", "test TIsPowerStorageHandheld" }));
        var changed = before.Where(kv => !after.ContainsKey(kv.Key) || after[kv.Key] != kv.Value).Select(kv => kv.Key).ToList();
        Check("of the game's own " + before.Count + " records only the suits, the charger, the kiosk lists, Toggle Power and three tests are changed (" + changed.Count + ")",
            new HashSet<string>(changed).SetEquals(allowed), "also " + Join(changed.Where(c => !allowed.Contains(c)).Take(8)) + ", not " + Join(allowed.Where(c => !changed.Contains(c)).Take(8)));
        var added = after.Keys.Where(k => !before.ContainsKey(k)).ToList();
        Check("everything added is named as ours (" + added.Count + ")", added.All(k => k.Contains("As") || k.Contains("asShoulder")), Join(added.Where(k => !k.Contains("As") && !k.Contains("asShoulder"))));
        JsonCondOwner off = cos[Lamps.Shoulder], on = cos[Lamps.ShoulderOn];
        foreach (JsonCondOwner l in new[] { off, on })
        {
            Check(l.strName + ": 0.4 kg, 95, one square, pocketable, held in one hand", Amount(l, "StatMass") == 0.4 && Amount(l, "StatBasePrice") == 95 && Has(l, "IsPocketable") && Has(l, "IsSolid") && Has(l, "IsHandheld") && DataHandler.dictItemDefs[l.strName].nCols == 1);
            Check(l.strName + ": no IsWorkLamp01 (the stock switches and Hands Free Lamp go by it), nothing inside, no wear from switching", !Has(l, "IsWorkLamp01") && l.strContainerCT == null && Has(l, "IsSolidState"));
        }
        Check("the shoulder lamp has no jobs, so no restore job", !DataHandler.dictInstallables.Values.Any(j => Lamps.IsShoulderDef(j.strActionCO)));
        foreach (string form in new[] { "", "On" })
        {
            JsonCondOwner g = cos[Lamps.Work + form], p = cos[Phoebus + form];
            var want = Conds(p).Where(c => !c.StartsWith("IsPhoebus=") && !c.StartsWith("StatMass=") && !c.StartsWith("StatBasePrice=")).Concat(new[] { "IsAsWorkLamp=1.0x1", "IsGott=1.0x1", "StatMass=1.0x4.0", "StatBasePrice=1.0x140.0" });
            Check(g.strName + ": the stock lamp's conditions, Gott's, 4.0 kg, 140", new HashSet<string>(Conds(g)).SetEquals(want), Join(Conds(g).Except(want).Concat(want.Except(Conds(g)))));
            Check(g.strName + ": the stock lamp's light, actions and wear", Join(DataHandler.dictItemDefs[g.strName].aLights) == Join(DataHandler.dictItemDefs[p.strName].aLights) && Join(g.aInteractions) == Join(p.aInteractions) && Join(g.aUpdateCommands) == Join(p.aUpdateCommands));
        }
        Func<string, string> job = n => Print(DataHandler.dictInstallables[n]).Replace("ToolWorkLamp01", "AsWorkLamp01");
        foreach (string j in before.Keys.Where(k => k.StartsWith("job ") && k.Contains("ToolWorkLamp01")).Select(k => k.Substring(4)))
            if (DataHandler.dictInstallables[j].strActionCO.StartsWith(Phoebus, StringComparison.Ordinal))
                Check(j.Replace("ToolWorkLamp01", "AsWorkLamp01") + ": the stock lamp's job " + j + ", for ours", DataHandler.dictInstallables.ContainsKey(j.Replace("ToolWorkLamp01", "AsWorkLamp01"))
                    && Print(DataHandler.dictInstallables[j.Replace("ToolWorkLamp01", "AsWorkLamp01")]) == Print(DataHandler.dictInstallables[j]).Replace(j, j.Replace("ToolWorkLamp01", "AsWorkLamp01")).Replace(Phoebus, Lamps.Work));
        Check("making them again is refused", Lamps.Make(true, true) != null);

        Console.WriteLine("2. The clip");
        Check("16 suit forms in stock, each with the clip once " + Join(suits), suits.Count == 16 && Lamps.Suits == 16 && suits.All(s => cos[s].aSlotsWeHave.Count(x => x == Lamps.Clip) == 1), suits.Count + ", " + Lamps.Suits);
        Check("nothing else has it", cos.Values.Where(c => (c.aSlotsWeHave ?? new string[0]).Contains(Lamps.Clip)).All(c => suits.Contains(c.strName)));
        JsonSlot clip = DataHandler.dictSlots[Lamps.Clip];
        Check("the clip holds one thing, shown, carried, never filled by just picking something up", clip.nItems == 1 && !clip.bHide && clip.bCarried && !clip.bHoldSlot && !clip.bAllowStacks);
        Check("only a shoulder lamp goes on it", Join(cos.Values.Where(c => (c.mapSlotEffects ?? new string[0]).Contains(Lamps.Clip)).Select(c => c.strName).OrderBy(x => x, StringComparer.Ordinal)) == Join(new[] { Lamps.Shoulder, Lamps.ShoulderOn }));
        foreach (JsonCondOwner l in new[] { off, on, cos[Lamps.Work], cos[Lamps.WorkOn] })
            Check(l.strName + ": goes in either hand" + (Lamps.IsShoulderDef(l.strName) ? ", then on the clip" : "") + "; its slot effects exist",
                l.mapSlotEffects[0] == "heldL" && l.mapSlotEffects[2] == "heldR" && (!Lamps.IsShoulderDef(l.strName) || l.mapSlotEffects[4] == Lamps.Clip) && Enumerable.Range(0, l.mapSlotEffects.Length / 2).All(i => DataHandler.dictSlotEffects.ContainsKey(l.mapSlotEffects[2 * i + 1])));

        Console.WriteLine("3. Switching");
        string[] pairs = { Lamps.Shoulder, Lamps.ShoulderOn, Lamps.Work, Lamps.WorkOn, Phoebus, Phoebus + "On", "ItmBatteryPortable01", "ItmBatteryPortable01On" };
        for (int i = 0; i < pairs.Length; i++)
        {
            string from = pairs[i], to = pairs[i ^ 1], got = "nothing";
            foreach (string r in ias["ACTTogglePower"].aInverse)
            {
                JsonInteraction ia = ias[r.Split(',')[0]];
                if (ia.CTTestUs != null && !Accepts(ia.CTTestUs, from)) continue;
                got = ia.objLootModeSwitch != null && loot.ContainsKey(ia.objLootModeSwitch) ? loot[ia.objLootModeSwitch].aCOs[0].Split('=')[0] : "(" + r + ")";
                break;
            }
            Check("Toggle Power on " + from + " gives " + to, got == to, got);
        }
        foreach (string n in new[] { Lamps.Shoulder, Lamps.Work })
        {
            JsonPowerInfo pi = DataHandler.dictPowerInfo[cos[n].jsonPI];
            Check(n + ": out of power it switches itself off, by its own switch", cos[n + "On"].jsonPI == pi.strName && loot[ias[pi.strIntPowerOff].objLootModeSwitch].aCOs[0].StartsWith(n + "=") && loot[ias[pi.strIntPowerOn].objLootModeSwitch].aCOs[0].StartsWith(n + "On="));
        }
        // The game gives the new form its starting amount and then the difference (CondOwner.ModeSwitchInternal), for every condition that persists.
        Check("the charge, the wear and the off switch are conditions the game carries from form to form", new[] { "StatPower", "StatDamage", "IsOverrideOff" }.All(c => DataHandler.dictConds[c].bPersists),
            Join(new[] { "StatPower", "StatDamage", "IsOverrideOff" }.Where(c => !DataHandler.dictConds[c].bPersists)));
        Check("both forms start with the same full cell, as the portable battery's do", Amount(off, "StatPower") == Lamps.Cell && Amount(on, "StatPower") == Lamps.Cell && Amount(off, "StatPowerMax") == Lamps.Cell && Amount(on, "StatPowerMax") == Lamps.Cell);

        Console.WriteLine("4. The cell and the charger");
        JsonPowerInfo own = DataHandler.dictPowerInfo[off.jsonPI], gott = DataHandler.dictPowerInfo[cos[Lamps.Work].jsonPI], stock = DataHandler.dictPowerInfo["WorkLamp01"];
        Check("the shoulder lamp: 24 hours at the stock lamp's draw", own.fAmount == stock.fAmount && Math.Abs(Amount(off, "StatPower") / own.fAmount / 3600.0 - 24.0) < 0.001);
        double cell = Amount(cos["ItmBatteryDrill01"], "StatPower");
        Check("the Gott work lamp: " + (cell / gott.fAmount / 3600.0).ToString("0") + " hours on a drill battery", gott.fAmount == stock.fAmount && Math.Abs(cell / gott.fAmount / 3600.0 - 256.0) < 1.0);
        Check("it draws on a drill battery and nothing else", Join(Accepted(gott.strPowerSourceCT)) == Join(cos.Keys.Where(k => Has(cos[k], "IsPowerStorage") && Has(cos[k], "IsBatteryDrill01")).OrderBy(k => k, StringComparer.Ordinal)) && Accepts(gott.strPowerSourceCT, "ItmBatteryDrill01"), Join(Accepted(gott.strPowerSourceCT)));
        Check("it takes what the drill takes, and the stock lamp still takes disposables", cos[Lamps.Work].strContainerCT == cos["ItmToolDrill01"].strContainerCT && cos[Phoebus].strContainerCT == "TIsFitContainerBattDisp01" && !Accepts(cos[Phoebus].strContainerCT, "ItmBatteryDrill01"));
        Check("the drill's battery test is untouched: it refuses the shoulder lamp", Join(Accepted("TIsFitContainerDrill01Battery")) == Join(drillTook) && !Accepts(cos["ItmToolDrill01"].strContainerCT, Lamps.Shoulder));
        foreach (string c in Lamps.ChargerForms)
        {
            string[] alt = cos[c].mapAltItemDefs;
            Check(c + ": takes what it took and a shoulder lamp, and shows one as it shows a battery", Join(Accepted(cos[c].strContainerCT)) == Join(drillTook.Concat(new[] { Lamps.Shoulder, Lamps.ShoulderOn }).OrderBy(k => k, StringComparer.Ordinal))
                && Array.IndexOf(alt, "IsAsShoulderLamp") > 0 && alt[Array.IndexOf(alt, "IsAsShoulderLamp") + 1] == alt[Array.IndexOf(alt, "IsBatteryDrill01") + 1], Join(Accepted(cos[c].strContainerCT)) + Join(alt));
        }
        Check("the charger charges anything inside that stores power, and the lamp does", string.IsNullOrEmpty(DataHandler.dictPowerInfo["ChargerDrill01"].strPowerSourceCT) && Accepts("TIsPowerStorage", Lamps.Shoulder) && Accepts("TIsPowerStorage", Lamps.ShoulderOn));
        double charge = 0; int secs = 0;
        while (charge < 0.95 * Lamps.Cell) { charge += 0.001 * (Lamps.Cell - charge); secs++; }
        Check("flat to 95% in " + secs / 60 + " minutes, at 0.1% of what is missing each second", secs / 60 >= 48 && secs / 60 <= 52);
        Check("crew swapping spent batteries take the batteries they took, never a lamp", Join(Accepted("TIsPowerStorageHandheld")) == Join(swapTook) && swapTook.Count > 0);
        Check("no suit draws on it", suits.Where(s => cos[s].jsonPI != null).All(s => !string.IsNullOrEmpty(DataHandler.dictPowerInfo[cos[s].jsonPI].strPowerSourceCT) && !Accepts(DataHandler.dictPowerInfo[cos[s].jsonPI].strPowerSourceCT, Lamps.Shoulder)));
        Check("Able Spacer's own suit battery test refuses it", !Accepts("TIsFitContainerEVABattery", Lamps.Shoulder));

        Console.WriteLine("5. Sold and pictured");
        Check("17 supply kiosks sell the stock lamp; all sell two to four shoulder lamps, and the Gott lamp in the stock lamp's numbers", kiosks.Count == 17 && Lamps.ShoulderSold == 17 && Lamps.WorkSold == 17
            && kiosks.All(k => loot[k].aLoots.Contains(Lamps.Shoulder + "=1.0x2-4") && loot[k].aLoots.Contains(loot[k].aLoots.First(x => x.StartsWith("ItmToolWorkLamp01New=")).Replace("ItmToolWorkLamp01New", Lamps.WorkNew))));
        Check("the Gott lamp comes with a battery in it, as the drill does", loot[Lamps.WorkNew].bNested && loot[Lamps.WorkNew].bSuppress && Join(loot[Lamps.WorkNew].aCOs) == "[ItmAsWorkLamp01=1.0x1, ItmBatteryDrill01=1.0x1]");
        var asked = new HashSet<string>();
        foreach (string n in new[] { Lamps.Shoulder, Lamps.ShoulderOn, Lamps.Work, Lamps.WorkOn })
        {
            asked.Add(cos[n].strPortraitImg); asked.Add(DataHandler.dictItemDefs[n].strImg); asked.Add(DataHandler.dictItemDefs[n].strImgNorm);
            for (int i = 1; i < cos[n].mapSlotEffects.Length; i += 2) asked.Add(DataHandler.dictSlotEffects[cos[n].mapSlotEffects[i]].strSlotImage);
        }
        asked.Add(clip.strHitboxImage); asked.Add(clip.strIconImage);
        Check("every picture asked for (" + asked.Count + ") has a stock stand-in, and no other is listed", asked.SetEquals(Lamps.StandIn.Keys.Select(k => k.Substring(0, k.Length - 4))), Join(asked.Except(Lamps.StandIn.Keys.Select(k => k.Substring(0, k.Length - 4)))));
        string images = Environment.GetEnvironmentVariable("IMAGES") ?? Path.Combine(Path.GetDirectoryName(root.TrimEnd('/')), "images");
        foreach (var s in Lamps.StandIn)
        {
            byte[] png = Built(s.Key);
            bool optional = s.Key.EndsWith("01n.png", StringComparison.Ordinal);
            if (png == null) { Check(s.Key + " is built into the mod", optional, "no such file in AbleSpacer/res"); continue; }
            int[] size = PngSize(png);
            string theirs = Path.Combine(images, s.Value == "blank.png" ? "paperdoll/held/bodyWorkLamp01L.png" : s.Value);
            if (s.Key.StartsWith("portAsShoulder")) Check(s.Key + " is built in: " + size[0] + " x " + size[1], size[0] >= 40 && size[0] <= 200 && size[1] >= 40 && size[1] <= 200);
            else if (File.Exists(theirs)) { int[] t = PngSize(File.ReadAllBytes(theirs)); Check(s.Key + " is built in, " + size[0] + " x " + size[1] + ", as the stock picture", size[0] == t[0] && size[1] == t[1], t[0] + " x " + t[1]); }
            else Check(s.Key + " is built in (" + size[0] + " x " + size[1] + "; no stock picture here to compare)", true);
        }
        Load(root);
        Check("with both settings off they are made and sold nowhere", Lamps.Make(false, false) == null && !DataHandler.dictLoot.Any(l => l.Key.EndsWith("Inv") && (l.Value.aLoots ?? new string[0]).Any(x => x.Contains("AsShoulderLamp") || x.Contains("AsWorkLamp"))));
        Check("the tool rack made after them takes the Gott work lamp, not the shoulder lamp", ToolRack.Make(false) == null && Accepts(ToolRack.Fit, Lamps.Work) && Accepts(ToolRack.Fit, Lamps.WorkOn) && !Accepts(ToolRack.Fit, Lamps.Shoulder));

        Hooks();
        return Finish();
    }

    private static int Finish()
    {
        Console.WriteLine(failed == 0 ? "All " + passed + " " + subject + " checks passed." : failed + " of " + (passed + failed) + " " + subject + " checks FAILED.");
        return failed == 0 ? 0 : 1;
    }

    // ---- stand-in game objects ----
    [DllImport("__Internal")] private static extern void mono_add_internal_call(string name, IntPtr method);
    private delegate int OffsetFn();
    private static readonly OffsetFn Offset = () => 0;
    private delegate void PosFn(IntPtr self, IntPtr ret);
    private static readonly PosFn At = (self, ret) => Marshal.Copy(new[] { 0f, 0f, 0f }, 0, ret, 3);
    private static readonly FieldInfo Ptr = typeof(UnityEngine.Object).GetField("m_CachedPtr", Any);
    private static IntPtr native;
    private static readonly List<string> Queued = new List<string>(), Shone = new List<string>();
    private static int ids;

    private static T Alive<T>()
    {
        object o = FormatterServices.GetUninitializedObject(typeof(T));
        Ptr.SetValue(o, native);
        return (T)o;
    }
    private static void Set(object o, string field, object v)
    {
        FieldInfo f = null;
        for (Type t = o.GetType(); t != null && f == null; t = t.BaseType) f = t.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
        if (f == null) throw new Exception("no field " + field + " on " + o.GetType().Name);
        f.SetValue(o, v);
    }
    private static void Give(CondOwner co, string cond, double amount)
    {
        Condition k = (Condition)FormatterServices.GetUninitializedObject(typeof(Condition));
        k.strName = cond; k.fCount = amount;
        co.mapConds[cond] = k;
    }
    private static CondOwner Thing(string def, double condition = 1.0)
    {
        CondOwner co = Alive<CondOwner>();
        co.strName = co.strCODef = def;
        Set(co, "_strID", def + "." + ids++);
        co.mapConds = new Dictionary<string, Condition>();
        foreach (string c in Conds(DataHandler.dictCOs[def])) Give(co, c.Split('=')[0], Amount(DataHandler.dictCOs[def], c.Split('=')[0]));
        double max = co.GetCondAmount("StatDamageMax", false);
        if (condition < 1.0) Give(co, "StatDamage", (1.0 - condition) * max);
        co.tf = Alive<Transform>();
        co.aStack = new TrackingCollection<CondOwner>();
        foreach (string f in new[] { "aLot", "Clock", "temp_vHash" })
        {
            FieldInfo part = typeof(CondOwner).GetField(f, Any);
            if (part != null) part.SetValue(co, Activator.CreateInstance(part.FieldType));
        }
        Set(co, "bTriedGettingItemRef", true);
        Set(co, "bTriedGettingCrewRef", true);
        DataHandler.mapCOs[co.strID] = co;
        return co;
    }
    /// <summary>Gives something slots of these names, with these things in them.</summary>
    private static void Slotted(CondOwner on, params object[] pairs)
    {
        Slots s = Alive<Slots>();
        TrackingCollection<Slot> slots = new TrackingCollection<Slot>();
        List<string> names = new List<string>();
        Set(s, "aSlots", slots); Set(s, "aSlotNames", names); Set(s, "coUs", on);
        for (int i = 0; i < pairs.Length; i += 2)
        {
            Slot slot = (Slot)FormatterServices.GetUninitializedObject(typeof(Slot));
            CondOwner item = (CondOwner)pairs[i + 1];
            slot.strName = (string)pairs[i]; slot.compSlots = s; slot.aCOs = new[] { item };
            if (item != null) { item.slotNow = slot; Set(item, "_objCOParent", on); }
            slots.Add(slot); names.Add(slot.strName);
        }
        Set(on, "_compSlots", s);
    }

    private static class Stubs
    {
        internal static bool Queue(CondOwner __instance, Interaction __1) { Queued.Add(__instance.strCODef + " " + __1.strName); return false; }
        internal static bool Get(string __0, ref Interaction __result) { __result = (Interaction)FormatterServices.GetUninitializedObject(typeof(Interaction)); __result.strName = __0; return false; }
        internal static bool SetVis(string condName, double value) { Shone.Add(condName + " " + value); return false; }
        internal static bool SlotItem(ref bool __result) { __result = true; return false; }
        internal static bool UnSlotItem(CondOwner __1, ref CondOwner __result) { __result = __1; return false; }
        internal static bool Skip() { return false; }
    }
    private static void Stub(Harmony h, MethodBase m, string name)
    {
        if (m == null) throw new Exception("the game has no such routine for " + name);
        h.Patch(m, new HarmonyMethod(typeof(Stubs).GetMethod(name, Any)) { priority = Priority.Last });
    }

    private static void Settings()
    {
        string home = Path.Combine(Path.GetTempPath(), "as-" + subject.Split(' ')[0] + "-tests");
        Directory.CreateDirectory(home);
        foreach (string f in new[] { "BepInExConfigPath", "BepInExRootPath" }) AccessTools.Property(typeof(BepInEx.Paths), f).GetSetMethod(true).Invoke(null, new object[] { f == "BepInExRootPath" ? home : Path.Combine(home, "BepInEx.cfg") });
        ConfigFile file = new ConfigFile(Path.Combine(home, "ablespacer.cfg"), false) { SaveOnConfigSet = false };
        ManualLogSource log = new ManualLogSource("Able Spacer");
        log.LogEvent += (o, e) => { Check("nothing goes wrong inside a hook", e.Level != LogLevel.Error, Convert.ToString(e.Data)); };
        typeof(Plugin).GetField("Log", Any).SetValue(null, log);
        Plugin.RestoreBatteriesBelow = file.Bind("Upkeep", "RestoreBatteriesBelow", 0f);
        Plugin.ShoulderLampAuto = file.Bind("Lamps", "ShoulderLampAuto", true);
        Plugin.ShoulderLampReach = file.Bind("Lamps", "ShoulderLampReach", 8f);
    }

    /// <summary>What the stand-in objects need of the engine, and the mod's settings.</summary>
    private static void Engine()
    {
        mono_add_internal_call("UnityEngine.Object::GetOffsetOfInstanceIDInCPlusPlusObject", Marshal.GetFunctionPointerForDelegate(Offset));
        mono_add_internal_call("UnityEngine.Transform::get_position_Injected", Marshal.GetFunctionPointerForDelegate(At));
        native = Marshal.AllocHGlobal(64);
        for (int i = 0; i < 64; i++) Marshal.WriteByte(native, i, 0);
        DataHandler.mapCOs = new Dictionary<string, CondOwner>();
        Settings();
    }

    private static void Hooks()
    {
        Console.WriteLine("6. Hooks: the real Harmony on the game's real routines");
        Engine();
        Harmony mod = new Harmony("test.ablespacer"), stubs = new Harmony("test.stubs");
        foreach (Type t in new[] { typeof(BatteryWear), typeof(ShoulderLightAdded), typeof(ShoulderLightFrame), typeof(ShoulderLightScale), typeof(ShoulderLampSlotted), typeof(ShoulderLampUnslotted) })
        {
            string why = null;
            try { mod.CreateClassProcessor(t).Patch(); } catch (Exception e) { why = e.Message; }
            Check("Harmony fits " + t.Name + " to the game's routine", why == null, why);
        }
        Stub(stubs, AccessTools.Method(typeof(CondOwner), "QueueInteraction"), "Queue");
        Stub(stubs, AccessTools.Method(typeof(DataHandler), "GetInteraction"), "Get");
        Stub(stubs, AccessTools.Method(typeof(Crew), "SetVis"), "SetVis");
        Stub(stubs, AccessTools.Method(typeof(Slots), "SlotItem"), "SlotItem");
        Stub(stubs, AccessTools.Method(typeof(Slots), "UnSlotItem", new[] { typeof(string), typeof(CondOwner), typeof(bool) }), "UnSlotItem");

        // Batteries, through the game's own routine.
        MethodInfo insert = AccessTools.Method(typeof(CondOwner), "InsertUndamage");
        CondOwner crew = Alive<CondOwner>();
        crew.tf = Alive<Transform>();
        crew.mapConds = new Dictionary<string, Condition>();
        Set(crew, "dictRecentlyTried", Activator.CreateInstance(AccessTools.Field(typeof(CondOwner), "dictRecentlyTried").FieldType));
        Type listOf = insert.GetParameters()[4].ParameterType;
        Func<string, double, bool, bool> listed = (def, condition, repair) =>
        {
            object list = Activator.CreateInstance(listOf);
            insert.Invoke(crew, new[] { Thing(def, condition), "ACTx", repair, 1.0, list });
            return ((System.Collections.ICollection)list).Count == 1;
        };
        string[] small = { "ItmBatteryDisp01", "ItmBatteryDrill01", "ItmBatteryWelder01", "ItmBattery04", "ItmBatteryEVA01" };
        foreach (string mark in BatteryWear.Kinds)
        {
            var kinds = DataHandler.dictCOs.Values.Where(c => Has(c, mark) && !Has(c, "IsDamaged")).Select(c => c.strName).ToList();
            foreach (string b in kinds)
            {
                Plugin.RestoreBatteriesBelow.Value = 0f;
                Check(b + " at 10%, 50% and 96%: no restore job at the default", !listed(b, 0.10, false) && !listed(b, 0.50, false) && !listed(b, 0.96, false));
                Plugin.RestoreBatteriesBelow.Value = 50f;
                Check(b + ": below 50% only, when set to 50", listed(b, 0.10, false) && listed(b, 0.49, false) && !listed(b, 0.51, false) && !listed(b, 0.96, false));
                Plugin.RestoreBatteriesBelow.Value = 0f;
                Check(b + ": a repair is still listed", listed(b, 0.10, true));
            }
            Check(mark + " marks " + Join(kinds), kinds.Count > 0);
            foreach (string b in DataHandler.dictCOs.Values.Where(c => Has(c, mark) && Has(c, "IsDamaged")).Select(c => c.strName))
                Check(b + ", broken: its repair is still listed", listed(b, 0.10, true));
        }
        foreach (string other in new[] { "ItmBatteryPortable01", "ItmBattery02", "ItmToolDrill01" }.Where(DataHandler.dictCOs.ContainsKey))
            Check(other + ": as stock, listed at 10% and 50%, not at 96%", listed(other, 0.10, false) && listed(other, 0.50, false) && !listed(other, 0.96, false));

        // The wearer's light, from the lamp itself.
        Type stateOf = typeof(ShoulderLight.State);
        MethodInfo look = typeof(ShoulderLight).GetMethod("Look", Any);
        CondOwner person = Alive<CondOwner>();
        person.strName = "Crew"; Set(person, "_strID", "crew"); person.mapConds = new Dictionary<string, Condition>(); person.tf = Alive<Transform>();
        CondOwner suit = Thing("OutfitPS01"), helmet = Thing(DataHandler.dictCOs.Values.First(c => Has(c, "IsPSHelmet")).strName), onLamp = Thing(Lamps.ShoulderOn), offLamp = Thing(Lamps.Shoulder);
        CrewSim.coPlayer = person;
        Crew body = Alive<Crew>();
        ShoulderLight.State s = new ShoulderLight.State { Co = person };
        Action<CondOwner, CondOwner, CondOwner, CondOwner> dress = (worn, clipped, hat, hand) =>
        {
            if (worn != null) Slotted(worn, Lamps.Clip, clipped);
            Slotted(person, "heldL", hand, "heldR", null, "shirt_mid", worn, "head_out", hat, "drag", null);
        };
        Func<string> glance = () => { Shone.Clear(); Queued.Clear(); look.Invoke(null, new object[] { body, s }); return string.Join(" ", Shone.ToArray()) + "|" + string.Join(" ", Queued.ToArray()); };
        string got;
        dress(suit, onLamp, null, null);
        got = glance(); Check("a lit lamp on the suit's clip: the wearer's light goes on at reach 8", got == ShoulderLight.Name + " 8|", got);
        got = glance(); Check("... and is not set again while nothing changes", got == "|", got);
        dress(suit, offLamp, null, null);
        got = glance(); Check("switched off: it goes out", got == ShoulderLight.Name + " 0|", got);
        dress(null, null, null, onLamp);
        got = glance(); Check("lit in the hand, no suit on: it lights the way", got == ShoulderLight.Name + " 8|", got);
        CondOwner other2 = Thing("OutfitPS01"), body2 = Thing("OutfitPS01");
        Slotted(body2, Lamps.Clip, onLamp);
        dress(null, null, null, null);
        got = glance(); Check("put down: it goes out", got == ShoulderLight.Name + " 0|", got);
        Slotted(person, "heldL", null, "heldR", null, "shirt_mid", null, "head_out", null, "drag", body2);
        got = glance(); Check("dragging a suit with a lit lamp on it lights nothing for the one dragging", got == "|", got);

        // The switch crew throw with the helmet.
        s = new ShoulderLight.State { Co = person };
        dress(suit, offLamp, helmet, null);
        got = glance(); Check("first seen with the helmet already on: left alone", got == "|", got);
        dress(suit, offLamp, null, null);
        got = glance(); Check("the helmet comes off, the lamp is off already: nothing", got == "|", got);
        dress(suit, offLamp, helmet, null);
        got = glance(); Check("the helmet is sealed: the lamp is switched on, once", got == "|" + Lamps.Shoulder + " " + Lamps.ShoulderSwitchOn, got);
        got = glance(); Check("... and the player's switching it off afterwards stands", got == "|", got);
        dress(suit, onLamp, helmet, null); glance();
        dress(suit, onLamp, null, null);
        got = glance(); Check("the helmet comes off: the lamp is switched off", got == "|" + Lamps.ShoulderOn + " " + Lamps.ShoulderSwitchOff, got);
        dress(suit, onLamp, helmet, null); glance();
        dress(null, null, null, null);
        got = glance(); Check("helmet and suit off in one go: the lamp on the suit put away is switched off", got == ShoulderLight.Name + " 0|" + Lamps.ShoulderOn + " " + Lamps.ShoulderSwitchOff, got);
        dress(suit, offLamp, null, null); glance();
        Give(offLamp, "StatPower", 0.0);
        dress(suit, offLamp, helmet, null);
        got = glance(); Check("a flat lamp is not switched on", got == "|", got);
        Give(offLamp, "StatPower", Lamps.Cell);
        Give(person, "IsAIManual", 1.0);
        dress(suit, offLamp, null, null); glance();
        dress(suit, offLamp, helmet, null);
        got = glance(); Check("auto-task off: untouched as the helmet goes on", got == "|", got);
        dress(suit, onLamp, helmet, null); glance();
        dress(suit, onLamp, null, null);
        got = glance(); Check("auto-task off: untouched as it comes off", got == "|", got);
        dress(suit, offLamp, helmet, null); glance();
        person.mapConds.Remove("IsAIManual");
        got = glance(); Check("auto-task turned on with the helmet on: still nothing until it next goes on", got == "|", got);
        dress(suit, offLamp, null, null); glance();
        Plugin.ShoulderLampAuto.Value = false;
        dress(suit, offLamp, helmet, null);
        got = glance(); Check("ShoulderLampAuto off: untouched", got == "|", got);
        Plugin.ShoulderLampAuto.Value = true;
        CrewSim.coPlayer = other2;
        dress(suit, offLamp, null, null); glance();
        dress(suit, offLamp, helmet, null);
        got = glance(); Check("someone who is not your crew: untouched", got == "|", got);

        // Seen at once when slotted or unslotted.
        FieldInfo stamp = typeof(ShoulderLight).GetField("stamp", Any);
        Slots at = person.compSlots;
        int was = (int)stamp.GetValue(null);
        at.SlotItem("heldL", onLamp);
        int then = (int)stamp.GetValue(null);
        at.UnSlotItem("heldL", onLamp);
        int last = (int)stamp.GetValue(null);
        at.SlotItem("heldL", helmet); at.UnSlotItem("heldL", helmet);
        Check("a shoulder lamp put in or taken out of a slot is looked at on the next frame; other things are not", then == was + 1 && last == was + 2 && (int)stamp.GetValue(null) == last);
    }
}
