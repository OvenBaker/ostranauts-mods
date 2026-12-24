// Checks on who hands out study and exercise (GamePicks in AbleSpacer.cs): the game's own idle choices leave both out for the
// player's crew on auto-task, and nothing else is touched. The hooks are fitted by the real Harmony to the game's own
// Interaction.Triggered and CondOwner.QueueInteraction. Stood in for: people and ships are bare objects, and the game's own
// answer to "may they do this?" is always yes, so that every no is the mod's.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using HarmonyLib;
using UnityEngine;
using AbleSpacer;

internal static partial class LampTests
{
    private static class PickStubs
    {
        internal static bool Yes(ref bool __result) { __result = true; return false; }
        internal static bool Queued(CondOwner __instance, Interaction objInteraction, ref bool __result) { __instance.aQueue.Add(objInteraction); __result = true; return false; }
        internal static bool Make(string strName, ref Interaction __result) { __result = Act(strName); return false; }
    }

    private delegate float ClockFn();
    private static readonly ClockFn Still = () => 1f;

    /// <summary>An action by the game's own data, as the game's idle choice looks at it.</summary>
    private static Interaction Act(string name)
    {
        Interaction ia = (Interaction)FormatterServices.GetUninitializedObject(typeof(Interaction));
        ia.strName = name; ia.bOpener = DataHandler.dictInteractions[name].bOpener;
        return ia;
    }

    private static void PickHooks()
    {
        Console.WriteLine("P1. What the game may pick for idle crew: the real Harmony on the game's real routines");
        Engine();
        mono_add_internal_call("UnityEngine.Component::GetComponentFastPath_Injected", Marshal.GetFunctionPointerForDelegate(NoPart));
        mono_add_internal_call("UnityEngine.Time::get_unscaledTime", Marshal.GetFunctionPointerForDelegate(Still));
        Harmony mod = new Harmony("test.picks"), stubs = new Harmony("test.picks.stubs");
        MethodInfo asks = AccessTools.Method(typeof(Interaction), "Triggered", new[] { typeof(CondOwner), typeof(CondOwner), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(List<string>) });
        MethodInfo queue = AccessTools.Method(typeof(CondOwner), "QueueInteraction", new[] { typeof(CondOwner), typeof(Interaction), typeof(bool), typeof(bool) });
        foreach (Type t in new[] { typeof(GamePicks), typeof(AtALooseEnd) })
        {
            string why = null;
            try { mod.CreateClassProcessor(t).Patch(); } catch (Exception e) { why = e.Message; }
            Check("Harmony fits " + t.Name + " to the game's routine", why == null, why);
        }
        CheckAll("... and the game's own mark for a person's turn is there", asks != null && Harmony.GetPatchInfo(asks).Postfixes.Any(p => p.PatchMethod.DeclaringType == typeof(GamePicks)));
        Action<MethodBase, string> stub = (m, name) => stubs.Patch(m, new HarmonyMethod(typeof(PickStubs).GetMethod(name, Any)) { priority = Priority.Last });
        stub(asks, "Yes"); stub(queue, "Queued");
        stub(AccessTools.Method(typeof(DataHandler), "GetInteraction"), "Make");
        stubs.Patch(AccessTools.Method(typeof(UnityEngine.Debug), "Log", new[] { typeof(object) }), new HarmonyMethod(typeof(StrangerStubs).GetMethod("Skip", Any)));

        var file = Plugin.RestoreBatteriesBelow.ConfigFile;
        Plugin.Enabled = file.Bind("General", "Enabled", true);
        Plugin.Study = file.Bind("Duties", "Study", true);
        Plugin.Exercise = file.Bind("Duties", "Exercise", true);
        Plugin.Player = file.Bind("Duties", "Player", true);
        Plugin.Ambitions = file.Bind("Duties", "Ambitions", true);
        Plugin.Fitness = file.Bind("Duties", "FitnessTraining", true);
        Plugin.WatchSeated = file.Bind("Watch", "Seated", true);
        Plugin.SkipRefusedStudy = file.Bind("Duties", "SkipRefusedStudy", true);
        Plugin.KeepGamePicksOut = file.Bind("Duties", "KeepGamePicksOut", true);

        Func<string, Ship> ship = id => { Ship s = (Ship)FormatterServices.GetUninitializedObject(typeof(Ship)); Set(s, "strRegID", id); return s; };
        Ship mine = ship("O-MINE"), station = ship("OKLG");
        JsonCompany us = new JsonCompany { mapRoster = new Dictionary<string, JsonCompanyRules>() }, law = new JsonCompany { mapRoster = new Dictionary<string, JsonCompanyRules>() };
        FieldInfo turn = AccessTools.Field(typeof(CondOwner), "_assigningEndTurnWork");
        Func<string, JsonCompany, Ship, CondOwner> person = (name, company, on) =>
        {
            CondOwner c = Alive<CondOwner>();
            c.strName = c.strCODef = c.strNameFriendly = name; Set(c, "_strID", name); c.mapConds = new Dictionary<string, Condition>(); c.tf = Alive<Transform>();
            Give(c, "IsHuman", 1.0); Set(c, "aMyShips", new HashSet<string> { "O-MINE" }); Set(c, "objCompany", company); Set(c, "_objShip", on);
            c.aQueue = new List<Interaction>(); turn.SetValue(c, true);
            return c;
        };
        CondOwner player = person("Player", us, mine), skylar = person("Skylar", us, mine), ashore = person("Ashore", us, station), officer = person("Officer", law, station), guest = person("Guest", law, mine);
        CrewSim.coPlayer = player;
        CondOwner desk = person("Desk", null, mine);
        Func<CondOwner, string, bool> picks = (who, name) => Act(name).Triggered(who, desk);

        // Everything the game's idle choice could ever take: it starts something, is not for the selected person only, and no attack.
        string[] all = DataHandler.dictInteractions.Values.Where(i => i.bOpener && !i.bHumanOnly).Select(i => i.strName).ToArray();
        string[] study = all.Where(n => n.StartsWith("ACTStudySkill")).ToArray(), sweat = all.Where(n => n.StartsWith("ACTExcercise")).ToArray();
        CheckAll("the game can pick " + study.Length + " kinds of study and " + sweat.Length + " of exercise", study.Length == 12 && sweat.SequenceEqual(new[] { "ACTExcerciseSimpleAIReserve" }), string.Join(" ", study.Concat(sweat)));
        string[] left = all.Where(n => !picks(skylar, n)).ToArray();
        CheckAll("crew on auto-task: all of those are left out, and not one of the other " + (all.Length - 13) + " things it can pick", left.OrderBy(n => n).SequenceEqual(study.Concat(sweat).OrderBy(n => n)), string.Join(" ", left));
        const string Admin = "ACTStudySkillAdmin", Gym = "ACTExcerciseSimpleAIReserve";
        Func<CondOwner, bool> free = who => picks(who, Admin) && picks(who, Gym);
        Func<CondOwner, bool> held = who => !picks(who, Admin) && !picks(who, Gym);
        CheckAll("your own character the same, on auto-task", held(player));
        CheckAll("crew off your ships, station staff and a stranger aboard: as stock", free(ashore), free(officer), free(guest));
        Give(skylar, "IsAIManual", 1.0); Give(player, "IsAIManual", 1.0);
        CheckAll("auto-task off: as stock", free(skylar), free(player));
        skylar.mapConds.Remove("IsAIManual"); player.mapConds.Remove("IsAIManual");

        Console.WriteLine("P2. What is not a pick of the game's");
        turn.SetValue(skylar, false); CheckAll("outside their own turn, menus and orders: untouched", free(skylar)); turn.SetValue(skylar, true);
        Interaction order = Act(Admin); order.bManual = true; CheckAll("your own order, even in their turn", order.Triggered(skylar, desk));
        Interaction chosen = Act(Admin); skylar.aQueue.Add(chosen); CheckAll("what is already in their queue may start", chosen.Triggered(skylar, desk)); skylar.aQueue.Clear();
        CheckAll("a session under way goes on", new[] { "ACTStudySkillAdminAllow", "ACTStudySkillCont", "ACTStudySkillAllowCont", "ACTExcerciseSimpleAIReserveSuccess", "ACTExcerciseTreadmillDo" }.All(n => picks(skylar, n)));
        CheckAll("what the mod hands out goes through in their turn too: study and a workout", Duties.Queue(skylar, desk, "ACTStudySkillEngSoftware") && Duties.Queue(skylar, desk, Gym) && string.Join(" ", skylar.aQueue.Select(q => q.strName)) == "ACTStudySkillEngSoftware " + Gym);
        CheckAll("... and the game's picks are left out again right after", !Duties.Handing && held(skylar)); skylar.aQueue.Clear();

        Console.WriteLine("P3. Settings");
        Plugin.Study.Value = false; CheckAll("the mod's study off: study is the game's again, exercise is not", picks(skylar, Admin) && !picks(skylar, Gym)); Plugin.Study.Value = true;
        Plugin.Exercise.Value = false; CheckAll("the mod's exercise off: the other way round", !picks(skylar, Admin) && picks(skylar, Gym)); Plugin.Exercise.Value = true;
        Plugin.Player.Value = false; CheckAll("Player off: your own character's idle time is the game's", free(player) && held(skylar)); Plugin.Player.Value = true;
        Plugin.Enabled.Value = false; CheckAll("the mod off: as stock", free(skylar)); Plugin.Enabled.Value = true;
        Plugin.KeepGamePicksOut.Value = false;
        CheckAll("KeepGamePicksOut off: as stock", free(skylar));
        string wants = DataHandler.dictCTs[DataHandler.dictInteractions["ACTStudySkillDenyMeaning"].CTTestUs].aReqs.Concat(DataHandler.dictCTs[DataHandler.dictInteractions["ACTStudySkillDenyMeaning"].CTTestUs].aTriggers ?? new string[0]).FirstOrDefault();
        foreach (string c in DataHandler.dictConds.Keys.Where(k => k.StartsWith("DcMeaning"))) Give(skylar, c, 1.0);
        CheckAll("... except study the game would refuse them (SkipRefusedStudy), as before", !picks(skylar, Admin) && picks(skylar, Gym), wants);
        Plugin.SkipRefusedStudy.Value = false; CheckAll("... and that has its own setting still", free(skylar)); Plugin.SkipRefusedStudy.Value = true;
        foreach (string c in skylar.mapConds.Keys.Where(k => k.StartsWith("DcMeaning")).ToArray()) skylar.mapConds.Remove(c);
        Plugin.KeepGamePicksOut.Value = true;

        Console.WriteLine("P4. Orders leave nothing standing");
        skylar.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>> { { "AbleSpacer", new Dictionary<string, string> { { "ambition", "Skill:EngSoftware" }, { "directive", "Skill:Admin" } } } };
        string want = Ambition.Get(skylar);
        CheckAll("a standing order from an older save is dropped, the ambition stays", want == "Skill:EngSoftware" && string.Join(" ", skylar.mapGUIPropMaps["AbleSpacer"].Keys) == "ambition", want);
        skylar.QueueInteraction(desk, order);
        CheckAll("told to study something else: it is queued, and nothing is kept", skylar.aQueue.Count == 1 && string.Join(" ", skylar.mapGUIPropMaps["AbleSpacer"].Values) == "Skill:EngSoftware");
    }
}
