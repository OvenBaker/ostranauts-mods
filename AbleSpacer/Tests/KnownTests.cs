// Checks on what is known about whom (Torch/Game/Known.cs). The hooks are fitted by the real Harmony to the game's own
// StatusModule.GetConditions, which runs for real on bare people, with the game's own conditions and lists; and to
// GUISocialStatus.SetData, whose text boxes cannot be made here: the hooks round it are run, and what the routine would find
// is looked at from inside.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using UnityEngine;
using AbleSpacer;
using Ostranauts.Core.Models;
using StatusModule = Ostranauts.UI.MegaToolTip.DataModules.StatusModule;

internal static partial class LampTests
{
    private static string inside;
    private static bool blowUp;

    private static class KnownStubs
    {
        internal static bool Sheet(CondOwner coUs, CondOwner coThem, bool bFirstPerson)
        {
            CondOwner to = coThem != null ? coThem : CrewSim.coPlayer;
            Relationship r = to != null && to != coUs ? to.socUs.GetRelationship(coUs.strName) : null;
            inside = (coUs == CrewSim.coPlayer ? "all" : "told") + ":" + (r == null ? "" : string.Join(" ", r.aReveals.OrderBy(x => x, StringComparer.Ordinal)));
            if (blowUp) throw new InvalidOperationException("as asked");
            return false;
        }
        internal static bool Selected(ref CondOwner __result) { __result = chosen; return false; }
        internal static bool Old(ref bool __result) { __result = true; return false; }
    }
    private static CondOwner chosen;

    private static void KnownHooks()
    {
        Console.WriteLine("K1. The game's lists of what is shown at all");
        Engine();
        Func<string, HashSet<string>> on = list => new HashSet<string>(DataHandler.dictLoot[list].aCOs.Select(l => l.Split('=')[0]));
        string[] all = { "CONDSocialGUIFilterDCs", "CONDSocialGUIFilterDCsMTT", "CONDSocialGUIFilterDCStatBars", "CONDSocialGUIFilter", "CONDSocialGUIFilterSkills" };
        var before = all.ToDictionary(l => l, on);
        Harmony mod = new Harmony("test.known"), stubs = new Harmony("test.known.stubs");
        Action<MethodBase, string> stub = (m, name) =>
        {
            if (m == null) throw new Exception("the game has no such routine for " + name);
            stubs.Patch(m, new HarmonyMethod((typeof(KnownStubs).GetMethod(name, Any) ?? typeof(StrangerStubs).GetMethod(name, Any))) { priority = Priority.Last });
        };
        foreach (MethodInfo m in typeof(MathUtils).GetMethods(Any).Where(m => m.Name == "Rand" && m.ReturnType != typeof(int))) stub(m, m.ReturnType == typeof(float) ? "Dice" : "Dice2");
        stub(AccessTools.Method(typeof(UnityEngine.Debug), "Log", new[] { typeof(object) }), "Skip");
        stub(AccessTools.Method(typeof(Words), "Parse"), "Skip");
        Piloting.Make(); Reserves.Make();
        string[] steps = DataHandler.dictConds.Keys.Where(k => k.StartsWith(Piloting.Band)).ToArray();
        CheckAll("piloting training is listed beside the other training, all 12 steps up to 99% (at 100% the skill itself shows, as the game has it)", steps.Length == 13 && steps.Count(on("CONDSocialGUIFilter").Contains) == 12 && !on("CONDSocialGUIFilter").Contains(Piloting.Band + "100"), steps.Length.ToString());
        CheckAll("Worn Out, Physically Spent, Mentally Tired and Frazzled are listed under Status", Reserves.Lines.Length == 4 && Reserves.Lines.All(l => DataHandler.dictConds.ContainsKey(l) && on("CONDSocialGUIFilterDCs").Contains(l)));
        CheckAll("nothing else on the lists is changed, and nothing is on two of them", all.All(l => before[l].IsSubsetOf(on(l))) && all.Sum(l => on(l).Count - before[l].Count) == 16);
        int size = all.Sum(l => DataHandler.dictLoot[l].aCOs.Length);
        foreach (string l in Reserves.Lines) Known.Show(null, l);
        CheckAll("asked again, no line is listed twice", all.Sum(l => DataHandler.dictLoot[l].aCOs.Length) == size);

        Console.WriteLine("K2. Who sees what: the real Harmony on the game's real routine");
        foreach (Type t in new[] { typeof(KnownOnPanel), typeof(KnownOnSocialScreen) })
        {
            string why = null;
            try { mod.CreateClassProcessor(t).Patch(); } catch (Exception e) { why = e.Message; }
            Check("Harmony fits " + t.Name + " to the game's routine", why == null, why);
        }
        stub(AccessTools.Method(typeof(CrewSim), "GetSelectedCrew"), "Selected");
        stub(AccessTools.Method(typeof(GUIStatus), "StatusIsOld"), "Old");
        stub(AccessTools.Method(typeof(GUISocialStatus), "SetData"), "Sheet");
        var file = Plugin.RestoreBatteriesBelow.ConfigFile;
        Plugin.KnowThemselves = file.Bind("Crew", "KnowThemselves", true);
        Plugin.SeeTraining = file.Bind("Crew", "SeeTraining", true);

        JsonCompany us = new JsonCompany { mapRoster = new Dictionary<string, JsonCompanyRules>() }, them = new JsonCompany { mapRoster = new Dictionary<string, JsonCompanyRules>() };
        string skill = "SkillEngMechanical", pilot = Piloting.Band + "25", fit = "DcTrainingFit50", tired = Reserves.Lines[2];
        string trait = DataHandler.dictLoot["CONDSocialGUIFilter"].aCOs.Select(l => l.Split('=')[0]).First(c => c.StartsWith("Is") && DataHandler.dictConds.ContainsKey(c) && DataHandler.dictConds[c].nDisplaySelf == 2 && DataHandler.dictConds[c].nDisplayOther == 1);
        Func<string, JsonCompany, CondOwner> person = (name, company) =>
        {
            CondOwner c = Alive<CondOwner>();
            c.strName = c.strCODef = name; Set(c, "_strID", name); c.mapConds = new Dictionary<string, Condition>(); Set(c, "objCompany", company);
            foreach (string k in new[] { skill, trait, pilot, fit, tired })
            {
                Condition cond = (Condition)FormatterServices.GetUninitializedObject(typeof(Condition));
                cond.strName = k; cond.fCount = 1; cond.strNameFriendly = DataHandler.dictConds[k].strNameFriendly;
                cond.nDisplaySelf = DataHandler.dictConds[k].nDisplaySelf; cond.nDisplayOther = DataHandler.dictConds[k].nDisplayOther;
                c.mapConds[k] = cond;
            }
            c.socUs = Alive<Social>();
            Set(c.socUs, "dictPeople", new Dictionary<string, Relationship>());
            return c;
        };
        CondOwner player = person("Player", us), skylar = person("Skylar", us), mate = person("Mate", us), officer = person("Officer", them);
        CondOwner[] people = { player, skylar, mate, officer };
        FieldInfo known = AccessTools.Field(typeof(Social), "dictPeople");
        foreach (CondOwner a in people) foreach (CondOwner b in people) if (a != b)
        {
            Relationship r = (Relationship)FormatterServices.GetUninitializedObject(typeof(Relationship));
            r.aReveals = new List<string>(); r.aRelationships = new List<string>();
            ((Dictionary<string, Relationship>)known.GetValue(a.socUs))[b.strName] = r;
        }
        Func<CondOwner, CondOwner, List<string>> told = (viewer, of) => viewer.socUs.GetRelationship(of.strName).aReveals;
        CrewSim.coPlayer = player;
        MethodInfo read = AccessTools.Method(typeof(StatusModule), "GetConditions");
        Func<CondOwner, CondOwner, HashSet<string>> sees = (viewer, of) =>
        {
            chosen = viewer;
            StatusModule panel = Alive<StatusModule>();
            Set(panel, "_dictWoundConds", Activator.CreateInstance(AccessTools.Field(typeof(StatusModule), "_dictWoundConds").FieldType));
            var got = (List<string>)read.Invoke(panel, new object[] { of });
            if (CrewSim.coPlayer != player) throw new Exception("the player's character was not put back");
            return new HashSet<string>(got.Where(x => x != "_NewLine"));
        };
        string[] everything = { skill, trait, pilot, fit, tired };
        CheckAll("your own character sees all of themself, piloting training and tiredness included", sees(player, player).SetEquals(everything), string.Join(" ", sees(player, player)));
        CheckAll("acting as Skylar, Skylar sees all of themself", sees(skylar, skylar).SetEquals(everything), string.Join(" ", sees(skylar, skylar)));
        HashSet<string> crew = sees(player, skylar);
        CheckAll("your character sees Skylar's training, and still not the skill, trait or tiredness they never mentioned", crew.Contains(pilot) && crew.Contains(fit) && !crew.Contains(skill) && !crew.Contains(trait) && !crew.Contains(tired) && crew.Any(x => x.EndsWith("???")), string.Join(" ", crew));
        CheckAll("... and it is not written down as something Skylar told you", told(player, skylar).Count == 0);
        told(player, skylar).AddRange(new[] { skill, fit });
        crew = sees(player, skylar);
        CheckAll("what Skylar did tell you is shown, and stays told", crew.Contains(skill) && !crew.Contains(trait) && told(player, skylar).SequenceEqual(new[] { skill, fit }), string.Join(" ", told(player, skylar)));
        CheckAll("one crew member looking at another is as stock: only what they were told", !sees(skylar, mate).Overlaps(everything));
        CheckAll("a stranger's training stays their own business", !sees(player, officer).Overlaps(everything));
        Plugin.KnowThemselves.Value = false;
        CheckAll("KnowThemselves off: as stock, Skylar knows nothing of themself", !sees(skylar, skylar).Overlaps(everything));
        Plugin.KnowThemselves.Value = true; Plugin.SeeTraining.Value = false;
        CheckAll("SeeTraining off: as stock, only what was told", sees(player, mate).All(x => x.EndsWith("???")));
        Plugin.SeeTraining.Value = true;

        Console.WriteLine("K3. The social screen");
        GUISocialStatus side = Alive<GUISocialStatus>();
        Func<CondOwner, CondOwner, CondOwner, bool, string> found = (acting, shown, other, first) => { chosen = acting; inside = null; side.SetData(shown, other, first); return CrewSim.coPlayer == player ? inside : "not put back"; };
        CheckAll("acting as Skylar, Skylar's own side shows all", found(skylar, skylar, mate, true).StartsWith("all:"), inside);
        CheckAll("... and the other side what Skylar has been told", found(skylar, mate, skylar, false) == "told:", inside);
        string training = string.Join(" ", new[] { pilot, fit }.OrderBy(x => x, StringComparer.Ordinal));
        CheckAll("your character talking to a crew member sees their training", found(player, mate, player, false) == "told:" + training && told(player, mate).Count == 0, inside);
        CheckAll("your character's own side is as stock", found(player, player, mate, true).StartsWith("all:") && found(player, player, null, true).StartsWith("all:"));
        CheckAll("a stranger's side is as stock", found(player, officer, player, false) == "told:");
        CheckAll("someone else's side while you act as another is as stock", found(player, skylar, mate, true) == "told:");
        blowUp = true;
        bool threw = false; chosen = skylar;
        try { side.SetData(skylar, mate, true); } catch (InvalidOperationException) { threw = true; }
        CheckAll("if the screen fails half-way, your character is still put back", threw && CrewSim.coPlayer == player);
        threw = false; chosen = player;
        try { side.SetData(mate, player, false); } catch (InvalidOperationException) { threw = true; }
        CheckAll("... and so is what they had been told", threw && told(player, mate).Count == 0);
        blowUp = false;
    }
}
