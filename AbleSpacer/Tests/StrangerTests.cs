// Checks on whose storage gets repairs, and what strangers may take (Torch/Game/Strangers.cs). The hooks are fitted by the
// real Harmony to the game's own InsertUndamage, ValidateGiveUseRemoveContracts, ValidateTakeContract, ValidateRequiredInputs
// and QueueMissingInputDeliveries, which run for real with a real list of jobs (WorkManager). Stood in for: people, things and
// ships are bare objects; what is found on the ships is handed over; the walk to a tool is not tried (the picker is stopped
// where it starts, and what it was given to pick from is looked at); no signs or PDA rows are drawn.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using HarmonyLib;
using UnityEngine;
using AbleSpacer;
using Ostranauts.Core.Models;

internal static partial class LampTests
{
    private static readonly List<List<CondOwner>> Offered = new List<List<CondOwner>>();
    private static List<CondOwner> onShips = new List<CondOwner>();

    private static class StrangerStubs
    {
        internal static bool Found(ref List<CondOwner> __result) { __result = new List<CondOwner>(onShips); return false; }
        internal static bool Visit() { return false; }
        internal static bool Steps(ref System.Collections.IEnumerator __result) { __result = new object[0].GetEnumerator(); return false; }
        internal static bool Pick(List<CondOwner> aCOsAvail, ref List<CondOwner> __result) { Offered.Add(new List<CondOwner>(aCOsAvail)); __result = new List<CondOwner>(); return false; }
        internal static bool Clear(CondOwner __instance, Interaction objInteraction) { __instance.aQueue.Remove(objInteraction); if (objInteraction.aDependents != null) __instance.aQueue.RemoveAll(q => objInteraction.aDependents.Contains(q.strName + q.objThem.strID)); return false; }
        internal static bool Dice(float __0, ref float __result) { __result = __0; return false; }
        internal static bool Dice2(double __0, ref double __result) { __result = __0; return false; }
        internal static bool Skip() { return false; }
        internal static bool NoSign(ref GameObject __result) { __result = null; return false; }
        internal static bool NoIcon(ref string __result) { __result = ""; return false; }
    }

    private static void StrangerHooks(string root)
    {
        Console.WriteLine("S1. Whose storage is repaired: the real Harmony on the game's real routines");
        Engine();
        mono_add_internal_call("UnityEngine.Component::GetComponentFastPath_Injected", Marshal.GetFunctionPointerForDelegate(NoPart));
        ToolRack.Make(false);
        Harmony mod = new Harmony("test.strangers"), stubs = new Harmony("test.strangers.stubs");
        foreach (Type t in new[] { typeof(MendOwnStorage), typeof(StrangersTools), typeof(StrangersToolsFound), typeof(StrangersParts), typeof(StrangersPartsDeferred), typeof(BatteryWear), typeof(FurnaceNotMended) })
        {
            string why = null;
            try { mod.CreateClassProcessor(t).Patch(); } catch (Exception e) { why = e.Message; }
            Check("Harmony fits " + t.Name + " to the game's routine", why == null, why);
        }
        Action<MethodBase, string> stub = (m, name) =>
        {
            if (m == null) throw new Exception("the game has no such routine for " + name);
            stubs.Patch(m, new HarmonyMethod(typeof(StrangerStubs).GetMethod(name, Any)) { priority = Priority.Last });
        };
        stub(AccessTools.Method(typeof(Ship), "GetCOs", new[] { typeof(CondTrigger), typeof(bool), typeof(bool), typeof(bool) }), "Found");
        stub(AccessTools.Method(typeof(Ship), "VisitCOs", new[] { typeof(CondOwnerVisitor), typeof(bool), typeof(bool), typeof(bool) }), "Visit");
        stub(AccessTools.Method(typeof(Ship), "VisitCOsDeferred"), "Steps");
        stub(AccessTools.Method(typeof(UnityEngine.Debug), "Log", new[] { typeof(object) }), "Skip");
        foreach (MethodInfo m in typeof(MathUtils).GetMethods(Any).Where(m => m.Name == "Rand" && m.ReturnType != typeof(int))) stub(m, m.ReturnType == typeof(float) ? "Dice" : "Dice2");
        stub(AccessTools.Method(typeof(CondOwner), "ClearInteraction"), "Clear");
        stub(AccessTools.Method(typeof(Interaction), "CheckItemsAvailableSync"), "Pick");
        stub(AccessTools.Method(typeof(Interaction), "CheckItemsAvailableDeferred"), "Steps");
        if (AccessTools.Method(typeof(GUIPDA), "AddTask") != null) stub(AccessTools.Method(typeof(GUIPDA), "AddTask"), "Skip");
        if (AccessTools.Method(typeof(GUIPDA), "RemoveTask") != null) stub(AccessTools.Method(typeof(GUIPDA), "RemoveTask"), "Skip");
        stub(AccessTools.Method(typeof(WorkManager), "ActivateSignFromPool"), "NoSign");
        stub(AccessTools.Method(typeof(Task2), "SetConstructionSign"), "Skip");
        stub(AccessTools.Method(typeof(Task2), "GetIconName"), "NoIcon");
        stub(AccessTools.Method(typeof(Task2), "UpdateTint"), "Skip");
        if (AccessTools.Method(typeof(WorkManager), "CustomACTFeedItem") != null) stub(AccessTools.Method(typeof(WorkManager), "CustomACTFeedItem"), "Skip"); // not in 1.1.0.4
        stub(AccessTools.PropertyGetter(typeof(Component), "gameObject"), "NoSign");

        var file = Plugin.RestoreBatteriesBelow.ConfigFile;
        Plugin.RepairInStorage = file.Bind("Upkeep", "RepairInStorage", true);
        Plugin.StrangersBringTheirOwn = file.Bind("Upkeep", "StrangersBringTheirOwn", true);
        Plugin.SkipDisposables = file.Bind("Upkeep", "SkipDisposableBatteries", true);
        StorageRepair.Make();
        Func<string, Ship> ship = id => { Ship s = (Ship)FormatterServices.GetUninitializedObject(typeof(Ship)); Set(s, "strRegID", id); return s; };
        Ship mine = ship("O-MINE"), station = ship("OKLG"), theirs = ship("O-THEM");
        JsonCompany us = new JsonCompany { mapRoster = new Dictionary<string, JsonCompanyRules>() }, law = new JsonCompany { mapRoster = new Dictionary<string, JsonCompanyRules>() };
        Func<string, JsonCompany, Ship, string[], CondOwner> person = (name, company, on, owns) =>
        {
            CondOwner c = Alive<CondOwner>();
            c.strName = c.strCODef = c.strNameFriendly = name; Set(c, "_strID", name); c.mapConds = new Dictionary<string, Condition>(); c.tf = Alive<Transform>();
            Give(c, "IsHuman", 1.0);
            Set(c, "dictRecentlyTried", Activator.CreateInstance(AccessTools.Field(typeof(CondOwner), "dictRecentlyTried").FieldType));
            Set(c, "aMyShips", new HashSet<string>(owns)); Set(c, "objCompany", company); Set(c, "_objShip", on);
            c.aQueue = new List<Interaction>(); Lot(c); c.aStack = new TrackingCollection<CondOwner>(); Set(c, "_hasSubCOs", false);
            Set(c, "temp_vHash", new CondOwnerVisitorAddToHashSet());
            if (company != null) company.mapRoster[name] = null;
            DataHandler.mapCOs[name] = c;
            return c;
        };
        CondOwner player = person("Player", us, mine, new[] { "O-MINE" }), mate = person("Mate", us, station, new[] { "O-MINE" });
        CondOwner officer = person("Officer", law, station, new[] { "OKLG" }), pirate = person("Pirate", null, theirs, new[] { "O-THEM" });
        CondOwner before = person("Former owner", null, mine, new[] { "O-MINE" }), robot = person("Robot", null, mine, new[] { "O-MINE" });
        robot.mapConds.Remove("IsHuman"); Give(robot, "IsRobot", 1.0);
        CrewSim.coPlayer = player;
        Func<string, Ship, CondOwner> thing = (def, on) => { CondOwner c = Thing(def); Set(c, "_objShip", on); Lot(c); return c; };
        Func<CondOwner, CondOwner, CondOwner> into = (item, holder) => { Set(item, "_objCOParent", holder); Give(item, "IsInContainer", 1.0); return item; };
        const string Broken = "ItmChair01DmgLoose", Bin = "ItmStorageBin01", Kiosk = "ItmKioskGenericScrap01", Driver = "ItmToolScrewDriver01", Pack = "ItmBackpack01";
        foreach (string def in new[] { Broken, Kiosk, Driver, Pack }) if (!DataHandler.dictCOs.ContainsKey(def)) throw new Exception("the game has no " + def);
        string box = DataHandler.dictCOs.ContainsKey(Bin) ? Bin : Pack;

        MethodInfo insert = AccessTools.Method(typeof(CondOwner), "InsertUndamage");
        Func<CondOwner, CondOwner, bool> jobs = (who, item) =>
        {
            int n = 0;
            foreach (bool repair in new[] { true, false })
            {
                Give(item, "StatDamage", 0.6 * item.GetCondAmount("StatDamageMax", false));
                object made = Activator.CreateInstance(insert.GetParameters()[4].ParameterType);
                insert.Invoke(who, new[] { item, "ACTx", repair, 1.0, made });
                n += ((System.Collections.ICollection)made).Count;
            }
            if (n == 1) throw new Exception("a repair without a restore, or the other way round");
            return n == 2;
        };
        CondOwner sold = into(thing(Broken, station), thing(Kiosk, station)), kept = into(thing(Broken, mine), thing(box, mine)), lost = into(thing(Broken, station), thing(box, station));
        CondOwner loose = thing(Broken, station), mineLoose = thing(Broken, mine), resale = into(thing(Broken, mine), thing(Kiosk, mine));
        CondOwner deep = into(thing(Broken, null), into(thing(Pack, null), thing(box, mine))), deepSold = into(thing(Broken, null), into(thing(Pack, null), thing(Kiosk, station)));
        CheckAll("station staff get no repair or restore job for a kiosk's stock, nor for anything else in storage", !jobs(officer, sold), !jobs(officer, lost), !jobs(officer, deepSold), !jobs(officer, kept));
        CheckAll("... and as before for what lies about or is fitted", jobs(officer, loose));
        CheckAll("the player, the crew and a robot of theirs mend what is stored on the player's ship, in a bag in a bin too", jobs(player, kept), jobs(mate, kept), jobs(robot, kept), jobs(mate, deep));
        CheckAll("... not what is stored elsewhere, and never a trader's stock, not even aboard", !jobs(mate, lost), !jobs(mate, sold), !jobs(player, resale));
        CheckAll("... and loose things as before", jobs(mate, mineLoose), jobs(mate, loose));
        CheckAll("someone who had the ship before the player is not crew", !jobs(before, kept) && jobs(before, mineLoose));
        CrewSim.coPlayer = null;
        CheckAll("before there is a player, nobody mends what is stored", !jobs(officer, sold) && jobs(officer, loose));
        CrewSim.coPlayer = player;
        Plugin.RepairInStorage.Value = false;
        CheckAll("with RepairInStorage off the hook stands aside (the game's own test keeps stored things out)", jobs(officer, sold));
        Plugin.RepairInStorage.Value = true;

        Console.WriteLine("S2. Tools: what a stranger at work is offered");
        CondOwner driver = thing(Driver, mine), stowed = into(thing(Driver, null), thing(box, mine)), stationDriver = thing(Driver, station), own = thing(Driver, mine), bag = thing(Pack, mine), inBag = into(thing(Driver, mine), bag);
        MethodInfo use = AccessTools.Method(typeof(Interaction), "ValidateGiveUseRemoveContracts"), take = AccessTools.Method(typeof(Interaction), "ValidateTakeContract");
        Func<CondOwner, CondOwner, List<CondOwner>> offered = (who, on) =>
        {
            Interaction ia = (Interaction)FormatterServices.GetUninitializedObject(typeof(Interaction));
            ia.strName = "ACTMend"; ia.bGetItemBefore = true; Set(ia, "strLootCTsUse", "CTToolStructureCutter"); ia.aSeekItemsForContract = new List<CondOwner>();
            Offered.Clear(); onShips = new List<CondOwner> { driver, stowed, stationDriver, own, bag, inBag };
            use.Invoke(ia, new object[] { who, on, false });
            if (Offered.Count != 3) throw new Exception("the game looked for tools " + Offered.Count + " times");
            return Offered[2];
        };
        Set(own, "_objCOParent", officer); Set(bag, "_objCOParent", officer);
        CondOwner floor = thing(Broken, station), aboard = thing(Broken, mine);
        List<CondOwner> got = offered(officer, floor);
        CheckAll("station staff mending their station are not offered the player's screwdriver, lying or stowed", !got.Contains(driver), !got.Contains(stowed));
        CheckAll("... but still their station's, and what they hold or have in a bag they wear, even standing on the player's ship", got.Contains(stationDriver), got.Contains(own), got.Contains(inBag));
        CheckAll("... nor is a pirate working on their own ship", !offered(pirate, thing(Broken, theirs)).Contains(driver));
        CheckAll("the crew are offered it wherever they work", offered(mate, floor).Contains(driver), offered(player, floor).Contains(stowed), offered(robot, floor).Contains(driver));
        CheckAll("someone working on something aboard the player's ship may use what is there", offered(officer, aboard).Contains(driver));
        Interaction rob = (Interaction)FormatterServices.GetUninitializedObject(typeof(Interaction));
        rob.strName = "Shakedown"; Set(rob, "strLootCTsTake", "CTToolStructureCutter"); Offered.Clear();
        CondOwner victim = person("Victim", us, mine, new[] { "O-MINE" });
        Slotted(victim, "heldL", thing(Driver, mine)); Set(victim, "_hasSubCOs", true);
        take.Invoke(rob, new object[] { pirate, victim, false });
        CheckAll("a robber still gets to pick from everything their victim has", Offered.Count == 1 && Offered[0].Count == victim.GetCOs(false).Count && Offered[0].Count > 0);
        Set(victim, "_objShip", station); Offered.Clear(); take.Invoke(rob, new object[] { pirate, victim, false });
        CheckAll("... away from the player's ship too", Offered.Count == 1 && Offered[0].Count > 0);
        CheckAll("a pirate at work aboard the player's ship may use the tools lying there, on doors, goods or people", offered(pirate, aboard).Contains(driver), offered(pirate, player).Contains(driver));
        // Everything a robbery, a boarding, a shakedown or a fight is made of, followed from its pledge through every answer.
        var raids = new HashSet<string>(); var next = new Queue<string>();
        foreach (string pledges in System.IO.Directory.GetFiles(System.IO.Path.Combine(root, "pledges"), "*.json"))
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(System.IO.File.ReadAllText(pledges), "\\{[^{}]*\\}"))
                if (System.Text.RegularExpressions.Regex.IsMatch(m.Value, "\"strName\"\\s*:\\s*\"[^\"]*(Combat|Robbery|Shakedown|Fight)[^\"]*\""))
                    foreach (System.Text.RegularExpressions.Match n in System.Text.RegularExpressions.Regex.Matches(m.Value, "\"([A-Za-z0-9_]+)\"")) next.Enqueue(n.Groups[1].Value);
        foreach (var kv in DataHandler.dictInteractions) if (kv.Value.strActionGroup == "Fight") next.Enqueue(kv.Key);
        while (next.Count > 0)
        {
            string n = next.Dequeue(); JsonInteraction ia;
            if (!DataHandler.dictInteractions.TryGetValue(n, out ia) || !raids.Add(n)) continue;
            foreach (string a in ia.aInverse ?? new string[0]) next.Enqueue(a.Split(',')[0]);
        }
        var fetching = raids.Where(n => (DataHandler.dictInteractions[n].aLootItms ?? new string[0]).Select(l => l.Split(',')).Any(l => l[0] == "Input" || (l.Length > 2 && l[0].ToLower() != "take" && l[2].Trim().ToLower() == "true"))).ToList();
        CheckAll("no action of a robbery, boarding, shakedown or fight looks for a tool or a part, so none comes near these hooks (" + raids.Count + " actions)", raids.Count > 50 && raids.Any(n => n.Contains("Robbery")) && fetching.Count == 0, raids.Count + " " + Join(fetching));
        Plugin.StrangersBringTheirOwn.Value = false;
        CheckAll("StrangersBringTheirOwn off: as stock", offered(officer, floor).Contains(driver));
        Plugin.StrangersBringTheirOwn.Value = true;
        CheckAll("nothing is remembered between one look and the next", Strangers.Looking == null);

        Console.WriteLine("S3. Parts: deliveries on the crew's list");
        CrewSim.objInstance = Alive<CrewSim>();
        CrewSim.guiPDA = Alive<GUIPDA>();
        WorkManager work = Alive<WorkManager>();
        CrewSim.objInstance.workManager = work;
        Set(work, "dictTasks2", JsonCompanyRules.aDutiesNew.ToDictionary(d => d, d => new List<Task2>()));
        Set(work, "dictTasks2ByCOID", new Dictionary<string, List<Task2>>()); Set(work, "aTasksActive", new List<Task2>());
        // The wording of a delivery is worked out from this one's (1.1.0.4 does so inside the routine itself).
        FieldInfo words = AccessTools.Field(typeof(GrammarUtils), "inflectedStrings");
        if (words.GetValue(null) == null) words.SetValue(null, Activator.CreateInstance(words.FieldType));
        object line = Activator.CreateInstance(words.FieldType.GetGenericArguments()[1]);
        FieldInfo tokens = AccessTools.Field(line.GetType(), "tokens");
        tokens.SetValue(line, Activator.CreateInstance(tokens.FieldType));
        ((System.Collections.IDictionary)words.GetValue(null))[DataHandler.dictInteractions["ACTFeedItem"].strDesc] = line;
        DataHandler.dictLoot["TestParts"] = new Loot { strName = "TestParts", strType = "trigger", aCOs = new[] { "TIsScrapSteel=1.0x2" } };
        MethodInfo needs = AccessTools.Method(typeof(Interaction), "ValidateRequiredInputsSync"), needsSlowly = AccessTools.Method(typeof(Interaction), "ValidateRequiredInputsDeferred");
        Func<CondOwner, CondOwner, bool, bool> ready = (who, on, slowly) =>
        {
            Interaction ia = (Interaction)FormatterServices.GetUninitializedObject(typeof(Interaction));
            ia.strName = "ACTMend"; Set(ia, "strLootItmInputs", "TestParts"); Set(ia, "mapFails", new Dictionary<string, List<string>>());
            if (!slowly) return (bool)needs.Invoke(ia, new object[] { who, on, false, true });
            IteratorResult<bool> r = new IteratorResult<bool>();
            var steps = (System.Collections.IEnumerator)needsSlowly.Invoke(ia, new object[] { r, who, on, false, true });
            while (steps.MoveNext()) { }
            return r.Value;
        };
        foreach (bool slowly in new[] { false, true })
        {
            string way = slowly ? " (step by step)" : "";
            CheckAll("staff short of parts for their station wait, and nothing is put on the crew's list" + way, !ready(officer, floor, slowly) && work.GetAllTasks().Count == 0);
            CheckAll("the crew's own repair still lists its two deliveries" + way, !ready(mate, aboard, slowly) && work.GetAllTasks().Count == 2 && work.GetAllTasks().All(t => t.strInteraction == "ACTFeedItemTIsScrapSteel" && t.strTargetCOID == aboard.strID), work.GetAllTasks().Count.ToString());
            foreach (Task2 t in work.GetAllTasks()) work.RemoveTask(t);
        }
        CondOwner steel = Thing("ItmScrapSteel"); Lot(steel);
        CondOwner steel2 = Thing(steel.strCODef); Lot(steel2);
        Lot(floor, steel, steel2);
        CheckAll("staff with the parts already in place go ahead", ready(officer, floor, false), ready(officer, floor, true));
        Lot(floor);
        Plugin.StrangersBringTheirOwn.Value = false;
        CheckAll("StrangersBringTheirOwn off: as stock, the deliveries go on the crew's list", !ready(officer, floor, false) && work.GetAllTasks().Count == 2);
        Plugin.StrangersBringTheirOwn.Value = true;
        foreach (Task2 t in work.GetAllTasks()) work.RemoveTask(t);

        Console.WriteLine("S4. Deliveries already listed");
        Action<string, CondOwner> list = (ia, to) => { if (!work.AddTask(new Task2 { strName = ia, strInteraction = ia, strTargetCOID = to.strID, strDuty = "Haul" }, 5)) throw new Exception("not listed"); };
        CondOwner cooler = into(thing(Broken, station), sold.objCOParent);
        for (int i = 0; i < 5; i++) { list("ACTFeedItemTIsScrapSteel", sold); list("ACTFeedItemTIsScrapSteel", cooler); }
        list("ACTFeedItemTIsScrapSteel", kept); list("ACTFeedItemTIsScrapSteel", floor); list("ACTHaulItem", lost);
        Func<string, CondOwner, Interaction> act = (name, on) => { Interaction ia = (Interaction)FormatterServices.GetUninitializedObject(typeof(Interaction)); ia.strName = name; ia.objThem = on; return ia; };
        Interaction fetch = act("PickupItem", driver), feed = act("ACTFeedItemTIsScrapSteel", sold), feedOurs = act("ACTFeedItemTIsScrapSteel", kept), walk = act("Walk", driver);
        fetch.aDependents = new List<string> { feed.strName + sold.strID };
        mate.aQueue = new List<Interaction> { fetch, feed, feedOurs, walk };
        int gone = Strangers.Clear(work);
        CheckAll("all ten deliveries to the kiosk's stock are struck off", gone == 10 && !work.COIDHasTasks(sold.strID) && !work.COIDHasTasks(cooler.strID));
        CheckAll("... and nothing else: not one for a thing in the player's bin, one for something lying about, or a haul job", work.GetAllTasks().Count == 3 && work.COIDHasTasks(kept.strID) && work.COIDHasTasks(floor.strID) && work.COIDHasTasks(lost.strID));
        CheckAll("a crew member on the way with a part drops that errand, and only that", mate.aQueue.SequenceEqual(new[] { feedOurs, walk }));
        CheckAll("a second time there is nothing left to do", Strangers.Clear(work) == 0);
    }

    private static void Lot(CondOwner co, params CondOwner[] parts)
    {
        FieldInfo f = typeof(CondOwner).GetField("aLot", Any);
        var held = (System.Collections.IEnumerable)Activator.CreateInstance(f.FieldType);
        foreach (CondOwner p in parts) ((ICollection<CondOwner>)held).Add(p);
        f.SetValue(co, held);
    }
    private static void CheckAll(string name, params bool[] all) { Check(name, all.All(x => x), "parts " + string.Join(" ", all.Select(x => x ? "ok" : "NO"))); }
    private static void CheckAll(string name, bool ok, string more) { Check(name, ok, more); }
}
