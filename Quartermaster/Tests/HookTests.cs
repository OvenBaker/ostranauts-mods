using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Ostranauts.Core.Models;
using Ostranauts.Inventory;
using Quartermaster;
using Quartermaster.Model;
using UnityEngine;

// Quartermaster: the hooks that hand things over, fitted by the real Harmony to the game's real routines and run
// outside the game. This file is compiled together with the mod's own sources, so what is patched in is what ships.
//
// Real: Harmony's patching; Interaction.ApplyChain (main action, then its reply); CondOwner.AddCO; Slot.AddCO, OpenSpaces and
// CanFit; Container.AddCO, AllowedCO and CanAddSimple with the grid; the container filters; and all of the mod's code.
// Stood in for, because they need the engine: Interaction.ApplyEffects (does what the game's does for a give and for mined
// ore, by the same AddCO calls), GetReply (returns the reply it is given), ApplyLogging, Slots.SlotItem (the game's rule, its
// drag swap included, without the pictures), CondOwner.StackCO and Container.AddCOSimple (without moving game objects), the
// job list's removals, and the ship's zone and tile look-ups. Why it exists: in 0.5.5 a hook on ApplyEffects ended the
// hand-over before the reply made it, and nothing ever reached a bag; checks on the model alone could not see that.
// Whole trips, on a small paper ship, are in ReserveTests.cs.
internal static class HookMain
{
    private static int Main(string[] args) { return HaulTests.Hooks(args); }
}

internal static partial class HaulTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

    // ---- the stand-in world ----

    /// <summary>The replies ApplyChain is to go on to.</summary>
    private static readonly Dictionary<Interaction, Interaction> Reply = new Dictionary<Interaction, Interaction>();
    /// <summary>Things handed over by a mining action.</summary>
    private static readonly Dictionary<Interaction, List<CondOwner>> Yield = new Dictionary<Interaction, List<CondOwner>>();
    /// <summary>What the drag slot knocked onto the ground.</summary>
    private static readonly List<CondOwner> Fell = new List<CondOwner>();
    /// <summary>What the game put back for want of room.</summary>
    private static readonly List<CondOwner> PutBack = new List<CondOwner>();
    private static readonly List<string> Order = new List<string>(), Removed = new List<string>(), Unclaimed = new List<string>(), Said = new List<string>();
    private static readonly Dictionary<IntPtr, Vector3> Pos = new Dictionary<IntPtr, Vector3>();
    private static readonly Dictionary<Vector3, Tile> TileAt = new Dictionary<Vector3, Tile>();
    private static List<JsonZone> zones = new List<JsonZone>();
    private static bool bagRefuses;
    private static int frame = 1;
    private static Ship theShip;

    private delegate int FrameFn();
    private delegate float TimeFn();
    private delegate void PosFn(IntPtr self, IntPtr ret);
    private static readonly FrameFn Frame = () => frame;
    private static float clock = 100f;
    private static readonly TimeFn Clock = () => clock;
    private static readonly PosFn At = (self, ret) =>
    {
        Vector3 v;
        Pos.TryGetValue(self, out v);
        Marshal.Copy(new[] { v.x, v.y, v.z }, 0, ret, 3);
    };

    private static void Place(CondOwner co, float x, float y)
    {
        IntPtr p = Marshal.AllocHGlobal(64);
        for (int i = 0; i < 64; i++) Marshal.WriteByte(p, i, 0);
        Transform t = (Transform)FormatterServices.GetUninitializedObject(typeof(Transform));
        Ptr.SetValue(t, p);
        Pos[p] = new Vector3(x, y, 0f);
        co.tf = t;
        foreach (CondOwner m in co.aStack) m.tf = t;
    }

    private static void Conds(CondOwner co, JsonCondOwner j)
    {
        co.mapConds = new Dictionary<string, Condition>();
        foreach (string c in j.aStartingConds ?? new string[0])
        {
            string n = c.Split('=')[0];
            Condition k = (Condition)FormatterServices.GetUninitializedObject(typeof(Condition));
            k.strName = n;
            double amount;
            k.fCount = double.TryParse(c.Substring(c.LastIndexOf('x') + 1).Split('-')[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out amount) ? amount : 1.0;
            co.mapConds[n] = k;
        }
    }

    /// <summary>Finishes the stand-ins Game() makes: conditions, filters, friendly names, holders, stack members with ids.</summary>
    private static CondOwner Live2(Thing t, Dictionary<Thing, CondOwner> map)
    {
        CondOwner root = Game(t, map);
        foreach (KeyValuePair<Thing, CondOwner> kv in map) Finish(kv.Key, kv.Value, map);
        return root;
    }

    private static void Finish(Thing t, CondOwner co, Dictionary<Thing, CondOwner> map)
    {
        if (co.mapConds != null) return;
        JsonCondOwner j = (JsonCondOwner)t.Source;
        Conds(co, j);
        co.strNameFriendly = j.strNameFriendly ?? j.strName;
        Set(co, "bTriedGettingCrewRef", true);
        Set(co, "_objShip", theShip);
        Set(co, "_objCOParent", t.Parent != null && map.ContainsKey(t.Parent) ? map[t.Parent] : null);
        if (co.objContainer != null && j.strContainerCT != null) co.objContainer.ctAllowed = Cts[j.strContainerCT];
        if (t.Pack != null)
            foreach (KeyValuePair<Thing, int[]> kv in t.Pack.At)
                for (int x = 0; x < kv.Key.W; x++)
                    for (int y = 0; y < kv.Key.H; y++) co.objContainer.gridLayout.gridID[kv.Value[0] + x, kv.Value[1] + y] = kv.Key.Id;
        int n = 0;
        foreach (CondOwner m in co.aStack)
        {
            Set(m, "_strID", t.Id + "." + n++);
            m.strName = co.strName;
            m.strCODef = co.strCODef;
            m.strNameFriendly = co.strNameFriendly;
            m.nStackLimit = co.nStackLimit;
            m.aStack = new TrackingCollection<CondOwner>();
            m.mapSlotEffects = co.mapSlotEffects;
            m.coStackHead = co;
            Set(m, "bTriedGettingItemRef", true);
            Set(m, "bTriedGettingCrewRef", true);
            Set(m, "_objShip", theShip);
            Conds(m, j);
            // As the game leaves it: a holder on every piece of a stack in a container, on the top piece only in a hand.
            Set(m, "_objCOParent", t.In == null && t.Parent != null && map.ContainsKey(t.Parent) ? map[t.Parent] : null);
            DataHandler.mapCOs[m.strID] = m;
        }
        DataHandler.mapCOs[co.strID] = co;
    }

    private static CondOwner Loose(string def, int count = 1, string id = null)
    {
        Thing t = Make(def, count);
        if (id != null) t.Id = id;
        Dictionary<Thing, CondOwner> m = new Dictionary<Thing, CondOwner>();
        CondOwner co = Live2(t, m);
        Place(co, 0, 0);
        return co;
    }

    private static Interaction Act(string name, CondOwner us, CondOwner them)
    {
        Interaction ia = (Interaction)FormatterServices.GetUninitializedObject(typeof(Interaction));
        ia.strName = name;
        ia.objUs = us;
        ia.objThem = them;
        return ia;
    }

    /// <summary>A pick-up as the game has it: the main action by the crew member, and the reply by the thing that gives itself.</summary>
    private static Interaction PickUp(string name, CondOwner crew, CondOwner item)
    {
        Interaction ia = Act(name, crew, item);
        Reply[ia] = Act("PickupItemStackAllow", item, crew);
        return ia;
    }

    private static string Where(CondOwner co)
    {
        CondOwner h = co.coStackHead ?? co;
        return h.slotNow != null ? h.slotNow.strName : h.objCOParent != null ? h.objCOParent.strName : "ground";
    }

    // ---- what is stood in for ----

    // This Harmony (HarmonyX, which BepInEx carries) runs every prefix even when an earlier one has said to skip the routine,
    // so each of these asks first.
    private static class Stubs
    {
        internal static bool Effects(Interaction __instance, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            Order.Add("effects " + __instance.strName);
            List<CondOwner> ore;
            if (Yield.TryGetValue(__instance, out ore))
                foreach (CondOwner o in ore)
                {
                    CondOwner rest = __instance.objUs.AddCO(o, false, true, true);      // Interaction.ApplyEffects, strLootItmAddUs
                    if (rest != null) Fell.Add(rest);
                }
            if (__instance.strName == "PickupItemStackAllow")
            {
                CondOwner x = __instance.objUs.coStackHead ?? __instance.objUs;         // GetSingleOrStack(whole)
                Take(x);
                CondOwner rest = __instance.objThem.AddCO(x, false, true, true);        // ... aLootItemGiveContract
                if (rest != null) PutBack.Add(rest);
            }
            return false;
        }

        private static void Take(CondOwner x)                                           // RemoveFromCurrentHome
        {
            if (x.slotNow != null)
            {
                for (int i = 0; i < x.slotNow.aCOs.Length; i++) if (x.slotNow.aCOs[i] == x) x.slotNow.aCOs[i] = null;
                x.slotNow = null;
            }
            Set(x, "_objCOParent", null);
        }

        internal static bool GetReply(Interaction __instance, ref Interaction __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            Reply.TryGetValue(__instance, out __result);
            return false;
        }

        internal static bool Skip(bool __runOriginal)
        {
            if (!__runOriginal) return false; return false; }

        internal static bool SlotItem(Slots __instance, string strSlot, CondOwner co, bool bAuto, ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = false;
            JsonSlotEffects e;
            if (!co.mapSlotEffects.TryGetValue(strSlot, out e)) return false;
            if (e.strSlotPrimary != strSlot) { __result = __instance.SlotItem(e.strSlotPrimary, co, bAuto); return false; }
            Slot slot = __instance.GetSlot(strSlot);
            if (slot == null) return false;
            if (slot.compSlots != __instance) { __result = slot.compSlots.SlotItem(strSlot, co, bAuto); return false; }
            if (slot.OpenSpaces(co, bAuto) < co.StackCount)
            {
                if (slot.strName != "drag") return false;
                if (!slot.CanFit(co, bAuto, false, false, false))
                {
                    CondOwner old = slot.aCOs[0];
                    slot.aCOs[0] = null;
                    old.slotNow = null;
                    Set(old, "_objCOParent", null);
                    Fell.Add(old);
                }
            }
            CondOwner at = slot.aCOs[0];
            if (at == null) { Hold(slot, co); __result = true; return false; }
            if (at.bSlotLocked || at.CanStackOnItem(co) < co.StackCount) return false;
            slot.aCOs[0] = null;
            at.slotNow = null;
            Set(at, "_objCOParent", null);
            Join(at, co, co.StackCount);
            Hold(slot, co);
            __result = true;
            return false;
        }

        private static void Hold(Slot slot, CondOwner co)
        {
            slot.aCOs[0] = co;
            co.slotNow = slot;
            Set(co, "_objCOParent", slot.compSlots.GetType().GetField("coUs", Any).GetValue(slot.compSlots));      // the top piece only
        }

        /// <summary>The top n pieces of x onto t: what comes last is on top, as CondOwner.StackCO builds it. Returns what is left.</summary>
        private static CondOwner Join(CondOwner t, CondOwner x, int n)
        {
            List<CondOwner> mine = t.StackAsList, his = x.StackAsList;
            List<CondOwner> all = new List<CondOwner>(mine);
            all.AddRange(his.GetRange(his.Count - n, n));
            CondOwner holder = t.objCOParent;
            Pile(all);
            foreach (CondOwner u in all) Set(u, "_objCOParent", holder);
            List<CondOwner> rest = his.GetRange(0, his.Count - n);
            Pile(rest);
            return rest.Count > 0 ? rest[rest.Count - 1] : null;
        }

        private static void Pile(List<CondOwner> all)
        {
            if (all.Count == 0) return;
            CondOwner head = all[all.Count - 1];
            foreach (CondOwner u in all) { u.aStack.Clear(); u.coStackHead = u == head ? null : head; }
            foreach (CondOwner u in all) if (u != head) head.aStack.Add(u);
        }

        internal static bool StackCO(CondOwner __instance, CondOwner objCO, ref CondOwner __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            CondOwner t = __instance.coStackHead ?? __instance;
            __result = objCO;
            if (objCO == null) return false;
            int n = t.CanStackOnItem(objCO);
            if (n == 0) return false;
            if (t.slotNow != null && t.slotNow.compSlots.SlotItem(t.slotNow.strName, objCO, true)) { __result = null; return false; }
            CondOwner bag = t.objCOParent;
            string was = t.strID;
            __result = Join(t, objCO, n);
            CondOwner head = t.coStackHead ?? t;
            if (bag != null && bag.objContainer != null)
            {
                TrackingCollection<CondOwner> inside = (TrackingCollection<CondOwner>)bag.objContainer.GetType().GetField("aCOs", Any).GetValue(bag.objContainer);
                inside.Remove(t);
                inside.Insert(head);
                string[,] g = bag.objContainer.gridLayout.gridID;
                for (int x = 0; x < g.GetLength(0); x++) for (int y = 0; y < g.GetLength(1); y++) if (g[x, y] == was) g[x, y] = head.strID;
            }
            return false;
        }

        internal static bool AddCOSimple(Container __instance, CondOwner objCO, PairXY pairXY, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            ((TrackingCollection<CondOwner>)__instance.GetType().GetField("aCOs", Any).GetValue(__instance)).Insert(objCO);
            foreach (CondOwner u in objCO.StackAsList) Set(u, "_objCOParent", __instance.CO);
            PairXY wh = GUIInventoryItem.GetWidthHeightForCO(objCO);
            for (int x = 0; x < wh.x; x++) for (int y = 0; y < wh.y; y++) __instance.gridLayout.gridID[pairXY.x + x, pairXY.y + y] = objCO.strID;
            return false;
        }

        internal static bool Refusing(CondOwner objCO, ref CondOwner __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (!bagRefuses) return true;
            __result = objCO;
            return false;
        }

        internal static bool RemoveJob(Task2 task, bool __runOriginal)
        {
            if (!__runOriginal) return false; Removed.Add(task.strName); return false; }
        internal static bool RemoveJobs(string strDuty, string strInteraction, string strCOID, bool __runOriginal)
        {
            if (!__runOriginal) return false; Removed.Add("jobs on " + strCOID); return false; }
        internal static bool Unclaim(Task2 task, bool __runOriginal)
        {
            if (!__runOriginal) return false; Unclaimed.Add(task.strName); return false; }
        internal static bool Reserved(ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return false; __result = false; return false; }
        internal static bool Zones(ref List<JsonZone> __result, bool __runOriginal)
        {
            if (!__runOriginal) return false; __result = new List<JsonZone>(zones); return false; }
        internal static bool TileThere(float __0, float __1, ref Tile __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            TileAt.TryGetValue(new Vector3(__0, __1, 0f), out __result);
            return false;
        }

        internal static bool Candidate(CondOwner __0, Task2 __1, ref Ostranauts.WorkManager.Models.TaskCandidate __result, bool __runOriginal)
        {
            if (world || !__runOriginal) return __runOriginal;
            Order.Add("offered " + __1.strName);
            __result = new Ostranauts.WorkManager.Models.TaskCandidate();
            return false;
        }
    }

    private static void Stub(Harmony h, MethodBase m, string name)
    {
        if (m == null) throw new Exception("the game has no such routine for " + name);
        h.Patch(m, new HarmonyMethod(typeof(Stubs).GetMethod(name, Any)) { priority = Priority.Last });
    }

    // ---- the mod ----

    private static void Settings()
    {
        // BepInEx's own folders, which its loader sets: a folder of this run's own, beside the test, so that runs side by side do not share one.
        string home = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "hooks-" + System.Diagnostics.Process.GetCurrentProcess().Id);
        Directory.CreateDirectory(home);
        AppDomain.CurrentDomain.ProcessExit += (o, e) => { try { Directory.Delete(home, true); } catch (IOException) { } };
        foreach (string f in new[] { "BepInExConfigPath", "BepInExRootPath" }) AccessTools.Property(typeof(BepInEx.Paths), f).GetSetMethod(true).Invoke(null, new object[] { f == "BepInExRootPath" ? home : Path.Combine(home, "BepInEx.cfg") });
        ConfigFile file = new ConfigFile(Path.Combine(home, "quartermaster.cfg"), false) { SaveOnConfigSet = false };
        ManualLogSource log = new ManualLogSource("Quartermaster");
        log.LogEvent += (o, e) => Said.Add(e.Data != null ? e.Data.ToString() : "");
        typeof(Plugin).GetField("Log", Any).SetValue(null, log);
        Plugin.UseBags = file.Bind("Hauling", "UseBags", true);
        Plugin.Planner = file.Bind("Hauling", "Planner", true);
        Plugin.Reserve = file.Bind("Hauling", "Reserve", true);
        Plugin.GatherShare = file.Bind("Trips", "GatherShare", 0.5f);
        Plugin.GatherLeast = file.Bind("Trips", "GatherLeast", 8f);
        Plugin.GatherMost = file.Bind("Trips", "GatherMost", 40f);
        Plugin.Enabled = file.Bind("General", "Enabled", true);
        Plugin.DropFinished = file.Bind("Hauling", "DropFinished", true);
        Plugin.CancelStacks = file.Bind("Hauling", "CancelStacks", true);
        Plugin.TrashToFurnace = file.Bind("Hauling", "TrashToFurnace", true);
        Plugin.KeepGunsLoaded = file.Bind("Hauling", "KeepGunsLoaded", true);
        if (Plugin.Enabled == null) Plugin.Enabled = file.Bind("General", "Enabled", true);
        Plugin.UnloadOre = file.Bind("Mining", "UnloadOre", false);
        Plugin.FullLoads = file.Bind("Trips", "FullLoads", false);
        Plugin.Load = file.Bind("Trips", "Load", 8);
        Plugin.MostJobs = file.Bind("General", "MostJobs", 12);
        Plugin.Trace = file.Bind("Hauling", "Trace", HaulTrace.Off);
        Plugin.GiveWay = file.Bind("Compatibility", "GiveWay", Plugin.Way.Never);
    }

    private static object Field(object o, Type t, string name) { return t.GetField(name, Any).GetValue(o); }

    /// <summary>A trip with these loads, as Hauls.Plan leaves one, without the queue.</summary>
    private static Hauls.Trip Trip(CondOwner crew, List<CondOwner> items)
    {
        Hauls.Trip t = new Hauls.Trip { Id = "test", Crew = crew, CrewId = crew.strID, ShipId = "T" };
        for (int i = 0; i < items.Count; i++)
        {
            CondOwner co = items[i];
            Interaction ia = PickUp("PickupItemStack", crew, co);
            Hauls.Load l = new Hauls.Load
            {
                Index = i, Item = co, ItemId = co.strID, Name = Hauls.Name(co), Count = co.StackCount, Units = co.StackAsList.Select(u => u.strID).ToList(),
                Job = new Task2 { strDuty = "Haul", strInteraction = "ACTHaulItem", strTargetCOID = co.strID, strName = "HaulJob" + co.strID }
            };
            l.Pick = new Hauls.Step { Trip = t, Load = l, Kind = Hauls.Kind.Pick, IA = ia };
            ((Dictionary<Interaction, Hauls.Step>)Field(null, typeof(Hauls), "Steps"))[ia] = l.Pick;
            t.Loads.Add(l);
        }
        ((Dictionary<string, Hauls.Trip>)Field(null, typeof(Hauls), "Trips"))[crew.strID] = t;
        return t;
    }

    /// <summary>The pick-ups of a trip, each through the game's ApplyChain. A step the trip has taken off its queue is not run.</summary>
    private static void Run(Hauls.Trip t)
    {
        foreach (Hauls.Load l in t.Loads)
        {
            frame++;
            if (!l.Pick.Cut) l.Pick.IA.ApplyChain(null);
        }
    }

    private static void Fresh()
    {
        Fell.Clear(); PutBack.Clear(); Order.Clear(); Removed.Clear(); Unclaimed.Clear(); Said.Clear(); Yield.Clear(); Reply.Clear();
        ((Dictionary<Interaction, Hauls.Step>)Field(null, typeof(Hauls), "Steps")).Clear();
        ((Dictionary<string, Hauls.Trip>)Field(null, typeof(Hauls), "Trips")).Clear();
        ((Dictionary<string, float>)Field(null, typeof(Hauls), "Rest")).Clear();
        bagRefuses = false;
        zones = new List<JsonZone>();
        TileAt.Clear();
        Bags.Worked();
        frame++;
        clock += 1000f;
    }

    /// <summary>Bryan as the trace has him: drill in one hand, pack in the other, this many squares of it free.</summary>
    private static CondOwner Hauler(int free, out CondOwner pack)
    {
        Thing bag, b = Bryan(out bag);
        Put(b, Make(Drill2), "heldR");
        for (int i = 0; i < 16 - free; i++) Stow(bag, Make(Driver));
        Dictionary<Thing, CondOwner> map = new Dictionary<Thing, CondOwner>();
        CondOwner crew = Live2(b, map);
        crew.mapConds["IsHuman"] = crew.mapConds.Values.First();
        Place(crew, 0, 0);
        pack = map[bag];
        return crew;
    }

    private static int Pieces(IEnumerable<CondOwner> all, string where) { return all.SelectMany(c => (c.coStackHead ?? c).StackAsList).Distinct().Count(u => Where(u) == where); }

    internal static int Hooks(string[] args)
    {
        string data = args[0];
        DataHandler.dictConds = new Dictionary<string, JsonCond>();
        Read(Path.Combine(data, "condowners"), Cos);
        Read(Path.Combine(data, "slots"), SlotDefs);
        Read(Path.Combine(data, "slot_effects"), Effects);
        Read(Path.Combine(data, "items"), Items);
        Read(Path.Combine(data, "condtrigs"), Cts);
        DataHandler.dictCTs = Cts;
        DataHandler.dictCOs = Cos;
        DataHandler.mapCOs = new Dictionary<string, CondOwner>();
        HeldFirst = (Comparison<Slot>)Delegate.CreateDelegate(typeof(Comparison<Slot>), typeof(Slots).GetMethod("SortSlotHeldFirst", BindingFlags.NonPublic | BindingFlags.Static));

        Console.WriteLine("Hooks: the real Harmony on the game's real routines");
        if (!Standalone()) { Console.WriteLine("  FAIL  no stand-in game objects here"); return 1; }
        mono_add_internal_call("UnityEngine.Time::get_frameCount", Marshal.GetFunctionPointerForDelegate(Frame));
        mono_add_internal_call("UnityEngine.Time::get_unscaledTime", Marshal.GetFunctionPointerForDelegate(Clock));
        mono_add_internal_call("UnityEngine.Transform::get_position_Injected", Marshal.GetFunctionPointerForDelegate(At));
        theShip = (Ship)FormatterServices.GetUninitializedObject(typeof(Ship));
        theShip.strRegID = "T";
        Settings();

        Harmony mod = new Harmony("test.quartermaster"), stubs = new Harmony("test.stubs");
        Type[] fitted = { typeof(HaulStep), typeof(MinedIntoBags), typeof(BagHandOver), typeof(DragKept), typeof(FinishedHauls), typeof(WhoCanCarry), typeof(StackCancelled) };
        foreach (Type t in fitted) { mod.CreateClassProcessor(t).Patch(); Plugin.Patched.Add(t); }
        Stub(stubs, AccessTools.Method(typeof(Interaction), "ApplyEffects"), "Effects");
        Stub(stubs, AccessTools.Method(typeof(Interaction), "GetReply"), "GetReply");
        Stub(stubs, AccessTools.Method(typeof(Interaction), "ApplyLogging"), "Skip");
        Stub(stubs, AccessTools.Method(typeof(Slots), "SlotItem"), "SlotItem");
        Stub(stubs, AccessTools.Method(typeof(CondOwner), "StackCO"), "StackCO");
        Stub(stubs, AccessTools.Method(typeof(Container), "AddCOSimple"), "AddCOSimple");
        Stub(stubs, AccessTools.Method(typeof(Container), "AddCO"), "Refusing");
        Stub(stubs, AccessTools.Method(typeof(Container), "Redraw", new Type[0]), "Skip");
        Stub(stubs, AccessTools.Method(typeof(WorkManager), "RemoveTask", new[] { typeof(Task2) }), "RemoveJob");
        Stub(stubs, AccessTools.Method(typeof(WorkManager), "RemoveTask", new[] { typeof(string), typeof(string), typeof(string) }), "RemoveJobs");
        Stub(stubs, AccessTools.Method(typeof(WorkManager), "UnclaimTask", new[] { typeof(Task2) }), "Unclaim");
        Stub(stubs, AccessTools.Method(typeof(WorkManager), "CompleteTask"), "Skip");
        Stub(stubs, AccessTools.Method(typeof(WorkManager), "IdleAdd"), "Skip");
        Stub(stubs, AccessTools.Method(typeof(WorkManager), "IsReservedByOtherClaim"), "Reserved");
        Stub(stubs, AccessTools.Method(typeof(WorkManager), "PrepareTaskCandidate"), "Candidate");
        Stub(stubs, AccessTools.Method(typeof(Ship), "GetZones"), "Zones");
        Stub(stubs, AccessTools.Method(typeof(Ship), "GetTileAtWorldCoords1"), "TileThere");
        Check("Harmony fits the mod's hooks to the game's routines outside the game", mod.GetPatchedMethods().Count() >= 6, string.Join(", ", mod.GetPatchedMethods().Select(m => m.DeclaringType.Name + "." + m.Name).ToArray()));

        HandOvers();
        Bryans4542();
        Loops();
        Fit(mod, stubs);
        Reserving();
        Console.WriteLine(failed == 0 ? "All " + passed + " hook checks passed." : failed + " of " + (passed + failed) + " hook checks FAILED.");
        return failed == 0 ? 0 : 1;
    }

    private static void HandOvers()
    {
        Console.WriteLine("1. One thing each way");
        Fresh();
        CondOwner pack, crew = Hauler(6, out pack), ore = Loose(Ore, 3);
        Hauls.Trip t = Trip(crew, new List<CondOwner> { ore });
        Run(t);
        Check("the order is the game's: the pick-up's own effects, then its reply's, which hands the thing over",
            Order.SequenceEqual(new[] { "effects PickupItemStack", "effects PickupItemStackAllow" }), string.Join(" > ", Order.ToArray()));
        Check("a haul pick-up goes in the pack", Where(ore) == pack.strName && !t.NoBags && t.Loads[0].State == Hauls.State.Carried, Where(ore));
        Check("... on a real square of the pack's grid", pack.objContainer.gridLayout.gridID.Cast<string>().Count(x => x == ore.strID) == 1);

        // The 0.5.5 fault, put back: a hook that ends the hand-over as any action's own effects end.
        Fresh();
        crew = Hauler(6, out pack);
        ore = Loose(Ore, 3);
        Harmony old = new Harmony("test.055");
        old.Patch(AccessTools.Method(typeof(Interaction), "ApplyEffects"), null, new HarmonyMethod(typeof(HaulTests).GetMethod("As055", Any)));
        t = Trip(crew, new List<CondOwner> { ore });
        Run(t);
        old.UnpatchSelf();
        Check("with the 0.5.5 fault put back it does not: this check sees that fault", Where(ore) == "drag" && t.NoBags, Where(ore));

        Fresh();
        crew = Hauler(6, out pack);
        CondOwner web = Loose(Ore2, 2), web2 = Loose(Ore2, 1);
        frame++;
        PickUp(Actions.Fetch, crew, web).ApplyChain(null);
        // What the end of the first pick-up's own effects notes in play (Jobs.Fetched, not run here): it is on them, on its way to a rack.
        ((Dictionary<string, List<string>>)Field(null, typeof(Jobs), "Carrying"))[crew.strID] = new List<string> { web.strID };
        frame++;
        PickUp(Actions.Fetch, crew, web2).ApplyChain(null);
        Check("a restocking pick-up goes in the pack", Where(web) == pack.strName && Where(web2) == pack.strName, Where(web) + ", " + Where(web2));

        Fresh();
        crew = Hauler(0, out pack);
        CondOwner a = Loose(Ore, 1), b = Loose(Ore2, 1);
        frame++;
        PickUp(Actions.Fetch, crew, a).ApplyChain(null);
        frame++;
        PickUp(Actions.Fetch, crew, b).ApplyChain(null);
        Check("pack full: the first is dragged, a second kind is put back where it lay, and what is dragged stays", Where(a) == "drag" && PutBack.Contains(b) && Fell.Count == 0, Where(a) + ", put back " + PutBack.Count);

        Fresh();
        crew = Hauler(2, out pack);
        CrewSim.coPlayer = crew;
        JsonCompany firm = (JsonCompany)FormatterServices.GetUninitializedObject(typeof(JsonCompany));
        Set(crew, "objCompany", firm);
        List<CondOwner> mined = new List<CondOwner> { Loose(Ore), Loose(Ore2), Loose(Ore), Loose(Ore3), Loose(Ore2) };
        Interaction mine = Act("ACTMineTestDepositReward", crew, Loose(Ore));
        mine.strLootItmAddUs = "x";
        Yield[mine] = mined;
        frame++;
        mine.ApplyChain(null);
        Check("mined ore: two kinds in the pack's two squares, stacked, the third dragged, nothing on the rock",
            Pieces(mined, pack.strName) == 4 && Where(mined[3]) == "drag" && Fell.Count == 0, string.Join(", ", mined.Select(Where).ToArray()));
        frame++;
        CondOwner later = Loose(Ore3 == Ore2 ? Ore : "ItmMineral04");
        crew.AddCO(later, false, true, true);
        Check("outside a planned pick-up or mining, the game's own order is as it was, its swap included", Where(later) == "drag" && Fell.Contains(mined[3]), Where(later));
        CrewSim.coPlayer = null;
    }

    private static void As055()
    {
        typeof(Bags).GetField("now", Any).SetValue(null, null);
    }

    // ---- Bryan's trip 4542 ----

    private const string Lying4542 = "C1 H1 H1 C1 S1 C1 S1 H1 H1 S1 H1 H1 H1 V1 H1 C3 I1 S1 S1";

    private static List<CondOwner> Ore4542()
    {
        Dictionary<char, string> kind = new Dictionary<char, string> { { 'S', "ItmMineral04" }, { 'H', "ItmMineral11" }, { 'C', "ItmMineral03" }, { 'V', "ItmMineral79" }, { 'I', "ItmIce01" } };
        return Lying4542.Split(' ').Select(x => Loose(kind[x[0]], x[1] - '0')).ToList();
    }

    private static CondOwner Bryan4542(out CondOwner pack)
    {
        // His right hand was empty by then, and four squares of the pack were free.
        CondOwner crew = Hauler(4, out pack);
        Slot hand = crew.compSlots.GetSlot("heldR");
        hand.aCOs[0].slotNow = null;
        hand.aCOs[0] = null;
        return crew;
    }

    private static void Bryans4542()
    {
        Console.WriteLine("2. Trip 4542 of 22 December 2026: 19 things; in play 12 were scattered on the rock");
        Fresh();
        CondOwner pack, crew = Bryan4542(out pack);
        List<CondOwner> ore = Ore4542();
        Hauls.Trip t = Trip(crew, ore);
        Run(t);
        Check("the bag working: all 19 things (21 pieces) carried, nothing dropped", Fell.Count == 0 && PutBack.Count == 0 && ore.All(o => Where(o) != "ground") && !t.NoBags,
            Pieces(ore, pack.strName) + " pieces in the pack, " + Pieces(ore, "heldR") + " in hand, " + Pieces(ore, "drag") + " dragged");

        Fresh();
        crew = Bryan4542(out pack);
        ore = Ore4542();
        bagRefuses = true;
        t = Trip(crew, ore);
        Run(t);
        Check("the bag refusing everything: nothing is knocked onto the rock", Fell.Count == 0, Fell.Count + " fell; " + ore.Count(o => Where(o) != "ground") + " things carried by hand and drag, " + t.Loads.Count(l => l.State == Hauls.State.Skipped) + " left where they lay");
        Check("... the trip stops counting on bags after the first, and says so once", t.NoBags && Said.Count(s => s.Contains("did not go in the bag")) == 1, Said.FirstOrDefault(s => s.Contains("did not go")));
        Check("... and still carries what hands and the drag slot hold", ore.Count(o => Where(o) == "heldR" || Where(o) == "drag") >= 2);

        // The last line of defence, by itself: the hand-over lost, both hands full and something dragged already.
        Fresh();
        crew = Hauler(1, out pack);
        CondOwner dragged = Loose(Ore, 2), next = Loose(Ore2, 1), third = Loose(Ore3, 1);
        crew.AddCO(dragged, false, true, true);
        Harmony lost = new Harmony("test.055c");
        lost.Patch(AccessTools.Method(typeof(Interaction), "ApplyEffects"), null, new HarmonyMethod(typeof(HaulTests).GetMethod("As055", Any)));
        t = Trip(crew, new List<CondOwner> { next, third });
        Run(t);
        lost.UnpatchSelf();
        Check("with something dragged and the hand-over lost, the drag slot does not swap and the game's own overflow finds the pack",
            Where(dragged) == "drag" && Where(next) == pack.strName && Where(third) == "ground" && Fell.Count == 0, Where(dragged) + ", " + Where(next) + ", " + Where(third));

        // The fault of 0.5.5 again, on the whole trip.
        Fresh();
        crew = Bryan4542(out pack);
        ore = Ore4542();
        Harmony old = new Harmony("test.055b");
        old.Patch(AccessTools.Method(typeof(Interaction), "ApplyEffects"), null, new HarmonyMethod(typeof(HaulTests).GetMethod("As055", Any)));
        t = Trip(crew, ore);
        Run(t);
        old.UnpatchSelf();
        Check("the hand-over lost, as in 0.5.5: nothing scattered now", Fell.Count == 0, Fell.Count + " fell");

        for (int i = 0; i < Bags.MostMisses; i++) Bags.Missed("x", "x", "x", "x");
        Check("three trips in a row whose bag did not take: bags are left out until a restart", !Bags.On);
        Bags.Worked();
    }

    // ---- going round in circles ----

    private static JsonZone Yard(int tile, params string[] kinds)
    {
        JsonZone z = new JsonZone { strName = "ship trade", strRegID = "T", aTiles = new[] { tile }, aTileConds = new[] { "IsZoneStockpile", "IsZoneBarter" }, categoryConds = kinds };
        return z;
    }

    private static void Lies(CondOwner co, float x, float y, JsonZone z, int index)
    {
        Place(co, x, y);
        Tile t = (Tile)FormatterServices.GetUninitializedObject(typeof(Tile));
        Ptr.SetValue(t, native);
        Set(t, "nIndex", index);
        t.jZone = z;
        TileAt[new Vector3(x, y, 0f)] = t;
    }

    private static Task2 Job(CondOwner co) { return new Task2 { strDuty = "Haul", strInteraction = "ACTHaulItem", strTargetCOID = co.strID, strName = "HaulJob" + co.strID }; }

    private static bool Offered(WorkManager work, CondOwner crew, Task2 job)
    {
        MethodInfo m = AccessTools.Method(typeof(WorkManager), "PrepareTaskCandidate");
        return m.Invoke(work, new object[] { crew, job, new List<string> { "T" }, new Dictionary<string, List<CondOwner>>() }) != null;
    }

    private static void Loops()
    {
        Console.WriteLine("3. Trips af5e to 89d4: one piece picked up 60 times");
        const string H = "ItmMineral11";
        WorkManager work = Alive<WorkManager>();
        CrewSim sim = Alive<CrewSim>();
        sim.workManager = work;
        CrewSim.objInstance = sim;
        CrewSim.system = (StarSystem)FormatterServices.GetUninitializedObject(typeof(StarSystem));
        MethodInfo settle = typeof(Hauls).GetMethod("Settle", Any), finish = typeof(Hauls).GetMethod("Finish", Any), gather = typeof(Hauls).GetMethod("Gather", Any);

        // Two pieces of hydrates in one stack, each with a job; someone else carries the stack.
        Fresh();
        CondOwner pack, skylar = Hauler(0, out pack), bryan = Hauler(6, out pack);
        CondOwner two = Loose(H, 2), under = two.aStack[0];
        Run(Trip(skylar, new List<CondOwner> { two }));
        Check("(the game marks no holder on the piece under the top: it looks as if it lay loose)", Where(two) == "drag" && under.objCOParent == null && Hauls.OnSomeone(under));
        Order.Clear();
        Check("a job on a piece under a stack someone carries is not offered to anyone", !Offered(work, bryan, Job(under)) && !Offered(work, skylar, Job(under)));
        Hauls.Trip late = Trip(bryan, new List<CondOwner> { under });
        Run(late);
        Check("... and if it was handed out before, the stack is not taken out of their hands", Where(under) == "drag" && Hauls.Root(under) == skylar && late.Loads[0].State == Hauls.State.Skipped && late.Loads[0].Why == "item-taken", late.Loads[0].Why);

        // (a) A drop that joins a stack.
        Fresh();
        skylar = Hauler(0, out pack);
        two = Loose(H, 2);
        under = two.aStack[0];
        Hauls.Trip t = Trip(skylar, new List<CondOwner> { two });
        Run(t);
        JsonZone zone = Yard(7);
        zones.Add(zone);
        CondOwner pile = Loose(H, 2);
        Lies(pile, 3, 4, zone, 7);
        Slot drag = skylar.compSlots.GetSlot("drag");
        drag.aCOs[0] = null;
        two.slotNow = null;
        Set(two, "_objCOParent", null);
        pile.StackCO(two);                      // the drop joins the pile: the newcomers are on top
        CondOwner head = pile.coStackHead ?? pile;
        Lies(head, 3, 4, zone, 7);
        settle.Invoke(null, new object[] { t });
        Check("(a) put down onto a stack in the zone counts as put away", t.Loads[0].State == Hauls.State.Down && !t.Loads[0].Back && Removed.Contains("HaulJob" + two.strID), t.Loads[0].Landed);
        Check("... and every piece's own job goes with it", Removed.Contains("jobs on " + under.strID) && Removed.Contains("jobs on " + two.strID));
        finish.Invoke(null, new object[] { t, null, true });
        Check("... none is given back, and nothing is left alone for it", Unclaimed.Count == 0 && !Said.Any(s => s.Contains("nothing was put away")));

        // (b) A job on a piece under the top of a stack in the zone.
        Order.Clear();
        Removed.Clear();
        Check("(b) a job on a piece under the top of a stack in the zone is dropped at the look, before it is offered",
            under.coStackHead != null && !Offered(work, bryan, Job(under)) && Order.Count == 0 && Removed.SequenceEqual(new[] { "HaulJob" + under.strID }), "offered: " + Order.Count + ", removed: " + string.Join(" ", Removed.ToArray()) + "; " + Said.LastOrDefault());
        CondOwner outside = Loose(H, 1);
        Lies(outside, 9, 9, null, 90);
        Check("... one outside is offered", Offered(work, bryan, Job(outside)));

        // (c) The planner itself, first thing and extras.
        Fresh();
        zones.Add(zone);
        Lies(head, 3, 4, zone, 7);
        Lies(outside, 9, 9, null, 90);
        Task2 job = Job(under);
        job.SetIA(Act("ACTHaulItem", bryan, under));
        bool said = false;
        bool ours = Hauls.Plan(bryan, job, ref said);
        Check("(c) handed one that lies in the zone all the same, the planner makes no trip and leaves none to the game",
            ours && said && !Hauls.Under(bryan) && Removed.Contains(job.strName) && Reply.Count == 0);
        JsonZone wide = Yard(8), narrow = Yard(9, "IsCategoryOre");
        CondOwner near = Loose(H, 1), there = Loose(H, 1), inStack = Loose(H, 3), handed = Loose(H, 1);
        Lies(near, 10, 9, null, 91);
        Lies(there, 3, 5, wide, 8);
        Lies(inStack, 11, 9, null, 92);
        Run(Trip(skylar = Hauler(0, out pack), new List<CondOwner> { handed }));
        Dictionary<string, List<Task2>> all = new Dictionary<string, List<Task2>>();
        all["Haul"] = new List<Task2> { Job(near), Job(there), Job(under), Job(handed), Job(inStack.aStack[0]), Job(inStack.aStack[1]) };
        Set(work, "dictTasks2", all);
        List<Thing> got = new List<Thing>();
        gather.Invoke(null, new object[] { work, bryan, job, outside, null, got, new Dictionary<Thing, Task2>(), 0f, 0f });
        Check("... nor does it take one along: only the loose one and, once, the stack with two jobs under its top",
            got.Count == 2 && got.Any(x => x.Source == (object)near) && got.Any(x => x.Source == (object)inStack && x.Count == 3), string.Join(", ", got.Select(x => x.Label).ToArray()) + "; " + Said.LastOrDefault());
        zones.Clear();
        zones.Add(narrow);
        zones.Add(wide);
        Check("... one in a zone for everything, with a zone for its kind elsewhere, still has a haul to do", !FinishedHauls.Home(bryan, there));
        zones.Remove(narrow);
        Check("... without one it does not, whatever other stacks lie in its zone", FinishedHauls.Home(bryan, there));

        // (d) Giving jobs back.
        foreach (string why in new[] { "order", null })
        {
            Fresh();
            zones.Add(zone);
            CondOwner lying = Loose(H, 1), loose = Loose(H, 1);
            Lies(lying, 3, 4, zone, 7);
            Lies(loose, 9, 9, null, 90);
            t = Trip(bryan, new List<CondOwner> { lying, loose });
            t.Stop = why;
            finish.Invoke(null, new object[] { t, why, false });
            Check("(d) " + (why == null ? "a trip that ends" : "an interrupted trip") + " gives back the job on what lies outside and not on what lies in the zone",
                Removed.SequenceEqual(new[] { "HaulJob" + lying.strID }) && Unclaimed.Contains("HaulJob" + loose.strID));
        }

        // The guard.
        Fresh();
        bryan = Hauler(6, out pack);
        CondOwner stuck = Loose(H, 1);
        Lies(stuck, 9, 9, null, 90);
        t = Trip(bryan, new List<CondOwner> { stuck });
        Run(t);
        t.Loads[0].Why = "own-stack";           // whatever keeps it from being put down
        finish.Invoke(null, new object[] { t, null, true });
        CondOwner other = Hauler(6, out pack);
        Set(stuck, "_objCOParent", null);
        stuck.slotNow = null;
        Check("a trip that put nothing down is not begun again at once, by anyone", !Offered(work, bryan, Job(stuck)) && !Offered(work, other, Job(stuck)) && Said.Count(s => s.Contains("nothing was put away")) == 1, Said.LastOrDefault());
        clock += 61f;
        Check("... after a minute it may be", Offered(work, bryan, Job(stuck)));
        CrewSim.objInstance = null;

        new Harmony("test.finishwork").CreateClassProcessor(typeof(FinishWorkCommand)).Patch();
        string typed = " FinishWork ", help = "help finishwork", listed = "help", echo = "echo finishwork";
        Check("console: finishwork is answered, and with no game loaded does nothing", ConsoleResolver.ResolveString(ref typed) && typed.EndsWith("No game is loaded."), typed);
        Check("... help finishwork explains it", ConsoleResolver.ResolveString(ref help) && help.Contains("save first"), help);
        Check("... help lists it after the game's own", ConsoleResolver.ResolveString(ref listed) && listed.Contains("addcond") && listed.EndsWith("\nfinishwork"), listed);
        Check("... every other command is the game's", ConsoleResolver.ResolveString(ref echo) && echo == "echo finishwork\nfinishwork", echo);
    }
}
