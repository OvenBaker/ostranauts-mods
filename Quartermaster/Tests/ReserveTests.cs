using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using Ostranauts.Core.Models;
using Ostranauts.Inventory;
using Quartermaster;
using Quartermaster.Model;
using UnityEngine;

// Hauling/Reserve at work: whole haul and restocking trips, from the job to the last put-down, on a small paper ship.
// Compiled with the mod's own sources and run by HookTests.cs, on top of what it stands in for.
//
// Real: Harmony and every hook of the mod named in Fit(); Interaction.ApplyChain; Task2.AssignHaulZone; CondOwner.AddCO, Slot and Container room;
// WorkManager.PrepareTaskCandidate and ResumeTask, CondOwner.AIIssueOrder and CrewSim.PaintOrder; all of the mod's code.
// Stood in for: the queue (add, clear, and doing the first action, walking included), the job list, the ship's look-ups of
// tiles and what lies in a zone, the fit test (one thing to a tile, inside the zone asked about), route checks (a list of
// tiles there is no way to), and CondOwner.DropCO, written after the game's (CondOwner.cs:6699): a stack of the kind nearby,
// else the first tile that fits within reach, inside the zone stood in unless told to ignore zones, else back to the crew
// member. The clock moves ten game seconds for every action done.
internal static partial class HaulTests
{
    private const int Wide = 12, High = 6;
    private static bool world;
    private static readonly List<Task2> Waiting = new List<Task2>(), Claimed = new List<Task2>();
    private static readonly List<CondOwner> Deck = new List<CondOwner>(), Boxes = new List<CondOwner>();
    private static readonly List<Ship> docked = new List<Ship>();
    /// <summary>Tiles a route check finds no way to, and tiles it does but the walk there comes to nothing.</summary>
    private static readonly HashSet<int> NoWay = new HashSet<int>(), Barred = new HashSet<int>();
    private static readonly List<string> Drops = new List<string>();
    private static readonly List<Interaction> Made = new List<Interaction>();
    private static readonly Dictionary<string, int> Picked = new Dictionary<string, int>();
    private static int pickUps;

    private static class Sim
    {
        internal static bool Queue(CondOwner __instance, CondOwner objTarget, Interaction objInteraction, ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            objInteraction.objUs = __instance;
            objInteraction.objThem = objTarget;
            __instance.aQueue.Add(objInteraction);
            __result = true;
            if (__instance.aQueue.Count > 1 || objInteraction.strName == "Walk" || Reachable(__instance, objTarget)) return false;
            __instance.ClearInteraction(objInteraction);
            __result = false;
            return false;
        }

        internal static bool Clear(CondOwner __instance, Interaction objInteraction, bool __runOriginal)
        {
            if (!__runOriginal || !__instance.aQueue.Remove(objInteraction)) return false;
            foreach (Task2 t in Claimed.Where(x => x.GetIA() == objInteraction).ToList()) CrewSim.objInstance.workManager.UnclaimTask(t);
            return false;
        }

        internal static bool CancelAll(CondOwner __instance, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            foreach (Interaction ia in __instance.aQueue) ia.bCancel = true;
            return false;
        }

        internal static bool CancelCurrent(CondOwner __instance, bool __runOriginal)
        {
            if (__runOriginal && __instance.aQueue.Count > 0) __instance.aQueue[0].bCancel = true;
            return false;
        }

        /// <summary>The walk that is to go wrong, counted down.</summary>
        internal static int Walks;

        internal static bool Get(string __0, ref Interaction __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (__0 == "Walk" && Walks > 0 && --Walks == 0) throw new Exception("made up");
            __result = Act(__0, null, null);
            Made.Add(__result);
            return false;
        }

        internal static bool Reply(Interaction __instance, ref Interaction __result, bool __runOriginal)
        {
            if (!world || !__runOriginal) return __runOriginal;
            if (__instance.strName == "PickupItemStack" || Actions.Fetches(__instance.strName)) __result = Act("PickupItemStackAllow", __instance.objThem, __instance.objUs);
            return false;
        }

        // What the game's own actions do besides handing over (HookTests' stand-in for ApplyEffects runs after this).
        internal static bool Do(Interaction __instance, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            CondOwner us = __instance.objUs;
            if (__instance.strName == "Walk") { Vector3 v = __instance.objThem.tf.position; Place(us, v.x, v.y); }
            if (__instance.strName == "PickupItemStackAllow")
            {
                pickUps++;
                Deck.Remove(us.coStackHead ?? us);
                foreach (CondOwner u in us.StackAsList) { int n; Picked.TryGetValue(u.strID, out n); Picked[u.strID] = n + 1; }
            }
            if (Actions.Fetches(__instance.strName)) CrewSim.objInstance.workManager.CompleteTask(__instance.strName, us.strID, __instance.objThem.strID);
            if (__instance.strName == "DropItemStack" || __instance.strName == "DropItem")
            {
                CondOwner x = __instance.objThem.coStackHead ?? __instance.objThem;
                if (__instance.strName == "DropItem") x.PopHeadFromStack(); else Off(x);
                CondOwner rest = us.DropCO(x, false, null, 0f, 0f, true, null, 2, false);
                foreach (int far in new[] { 4, 6, 8 }) if (rest != null) rest = us.DropCO(rest, false, null, 0f, 0f, true, null, far, true);
                if (rest != null) Lie(rest, us.tf.position);
            }
            return true;
        }

        internal static bool Home(CondOwner __instance, ref Ship __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = theShip;
            Off(__instance);
            return false;
        }

        internal static bool Pop(CondOwner __instance, ref CondOwner __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = null;
            CondOwner x = __instance;
            List<CondOwner> rest = x.StackAsList.Where(u => u != x).ToList();
            Slot slot = x.slotNow;
            CondOwner box = x.objCOParent;
            int[] at = slot == null && box != null ? Square(box, x.strID) : null;
            Off(x);
            typeof(Stubs).GetMethod("Pile", Any).Invoke(null, new object[] { rest });
            x.aStack.Clear();
            x.coStackHead = null;
            Set(x, "_objCOParent", null);
            if (rest.Count == 0) return false;
            CondOwner head = rest[rest.Count - 1];
            __result = head;
            if (slot != null) typeof(Stubs).GetMethod("Hold", Any).Invoke(null, new object[] { slot, head });
            else if (at != null) box.objContainer.AddCOSimple(head, new PairXY(at[0], at[1]));
            return false;
        }

        internal static bool Drop(CondOwner __instance, CondOwner objCO, Func<int[], int[]> sortingProvider, int maxDropRange, bool ignoreZones, ref CondOwner __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            Off(objCO);
            __result = null;
            int cx = (int)__instance.tf.position.x, cy = (int)__instance.tf.position.y;
            JsonZone stood = theShip.aTiles[cy * Wide + cx].jZone;
            int[] tiles = Enumerable.Range(0, Wide * High).Where(i => Math.Abs(i % Wide - cx) <= maxDropRange && Math.Abs(i / Wide - cy) <= maxDropRange
                && (ignoreZones || stood == null || theShip.aTiles[i].jZone == stood)).ToArray();
            if (sortingProvider != null) tiles = sortingProvider(tiles) ?? tiles;
            foreach (CondOwner o in Deck.Where(d => d.coStackHead == null && tiles.Contains(On(d))).ToList())
            {
                int n = Math.Min(o.CanStackOnItem(objCO), objCO.StackCount);
                if (n <= 0) continue;
                Vector3 v = o.tf.position;
                CondOwner rest = (CondOwner)typeof(Stubs).GetMethod("Join", Any).Invoke(null, new object[] { o, objCO, n });
                CondOwner head = o.coStackHead ?? o;
                Deck.Remove(o);
                Lie(head, v);
                if (rest == null) return false;
                objCO = rest;
            }
            foreach (int i in tiles)
                if (Free(i, objCO)) { Lie(objCO, new Vector3(i % Wide, i / Wide, 0f)); return false; }
            __result = __instance.AddCO(objCO, false, true, true);
            return false;
        }

        internal static bool Fit(Vector3 at, JsonZone zone, ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            int i = (int)at.y * Wide + (int)at.x;
            __result = Free(i, null) && (zone == null || zone.aTiles.Contains(i));
            return false;
        }

        internal static bool TryFit(JsonZone jz, ref Vector3 vFits, ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            int i = jz.aTiles.Where(t => Free(t, null)).DefaultIfEmpty(-1).First();
            __result = i >= 0;
            if (__result) vFits = new Vector3(i % Wide, i / Wide, 0f);
            return false;
        }

        internal static bool Coords(int nIndex, ref Vector2 __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = new Vector2(nIndex % Wide, nIndex / Wide);
            return false;
        }

        internal static bool IndexAt(float fX, float fY, ref int __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = fX < 0 || fY < 0 || fX >= Wide || fY >= High ? -1 : (int)fY * Wide + (int)fX;
            return false;
        }

        internal static bool InZone(JsonZone jz, ref List<CondOwner> __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = Deck.Where(d => jz.aTiles.Contains(On(d))).ToList();
            return false;
        }

        internal static bool Containers(JsonZone jz, ref List<CondOwner> __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = Boxes.Where(d => jz.aTiles.Contains(On(d))).ToList();
            return false;
        }

        internal static bool Where2(CondOwner __instance, ref Vector2 __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = new Vector2(__instance.tf.position.x, __instance.tf.position.y);
            return false;
        }

        internal static bool Way(Tile __0, ref PathResult __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = new PathResult();
            if (__0 != null && !NoWay.Contains(__0.Index)) Set(__result, "aTiles", new List<Tile> { __0 });
            return false;
        }

        internal static bool No(ref bool __result, bool __runOriginal) { if (!__runOriginal) return false; __result = false; return false; }
        internal static bool Say(string strMsg, bool __runOriginal) { if (!__runOriginal) return false; Said.Add(strMsg); return false; }

        internal static bool Add(Task2 task, ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = (DataHandler.mapCOs.ContainsKey(task.strTargetCOID) || (DataHandler.dictCOSaves != null && DataHandler.dictCOSaves.ContainsKey(task.strTargetCOID)))
                && !Waiting.Concat(Claimed).Any(t => t.strTargetCOID == task.strTargetCOID && t.strInteraction == task.strInteraction);
            if (__result) Waiting.Add(task);
            return false;
        }

        internal static bool Unclaim(Task2 task, bool __runOriginal)
        {
            if (!world || !__runOriginal) return __runOriginal;
            if (Claimed.Remove(task)) { Waiting.Add(task); task.SetIA(null); }
            return true;
        }

        internal static bool Batch(Task2 task, Interaction iact, CondOwner coTarget, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            iact.objThem = coTarget;
            task.SetIA(iact);
            Waiting.Remove(task);
            if (!Claimed.Contains(task)) Claimed.Add(task);
            return false;
        }

        internal static bool Remove(Task2 task, bool __runOriginal)
        {
            if (!world || !__runOriginal) return __runOriginal;
            Claimed.Remove(task);
            Waiting.Remove(task);
            return true;
        }

        internal static bool RemoveAll3(string strInteraction, string strCOID, bool __runOriginal)
        {
            if (!world || !__runOriginal) return __runOriginal;
            Claimed.RemoveAll(t => t.strTargetCOID == strCOID && t.strInteraction == strInteraction);
            Waiting.RemoveAll(t => t.strTargetCOID == strCOID && t.strInteraction == strInteraction);
            return true;
        }

        internal static bool Complete(string strIA, string strTarget, bool __runOriginal)
        {
            if (!world || !__runOriginal) return __runOriginal;
            Claimed.RemoveAll(t => t.strTargetCOID == strTarget && t.strInteraction == strIA);
            Waiting.RemoveAll(t => t.strTargetCOID == strTarget && t.strInteraction == strIA);
            return false;
        }

        internal static bool Find(string strCOID, string strInteraction, ref Task2 __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = Waiting.Concat(Claimed).FirstOrDefault(t => t.strTargetCOID == strCOID && t.strInteraction == strInteraction);
            return false;
        }

        internal static bool Has(string strCOID, ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = Waiting.Concat(Claimed).Any(t => t.strTargetCOID == strCOID);
            return false;
        }

        internal static bool AllOf(string strCOID, ref List<Task2> __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = Waiting.Concat(Claimed).Where(t => t.strTargetCOID == strCOID).ToList();
            return false;
        }

        internal static bool At(Vector3 vPos, ref List<CondOwner> __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = Deck.Where(d => On(d) == (int)vPos.y * Wide + (int)vPos.x).ToList();
            return false;
        }

        /// <summary>Nothing here is the outline of something to be built; Unity cannot be asked outside the game.</summary>
        internal static Placeholder None(Component co) { return null; }

        internal static IEnumerable<CodeInstruction> NoOutlines(IEnumerable<CodeInstruction> code)
        {
            foreach (CodeInstruction c in code)
            {
                MethodInfo m = c.operand as MethodInfo;
                if (m != null && m.Name == "GetComponent" && m.ReturnType == typeof(Placeholder)) { c.opcode = System.Reflection.Emit.OpCodes.Call; c.operand = typeof(Sim).GetMethod("None", Any); }
                yield return c;
            }
        }

        internal static bool Docked(ref IReadOnlyList<Ship> __result, bool __runOriginal) { if (!__runOriginal) return false; __result = docked; return false; }
        internal static bool Yes(ref bool __result, bool __runOriginal) { if (!world || !__runOriginal) return __runOriginal; __result = true; return false; }

        internal static bool All(ref List<Task2> __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = Waiting.Concat(Claimed).ToList();
            return false;
        }

        internal static bool Logged(object message) { Plugin.Once("The game complained: " + message, new Exception(Environment.StackTrace)); return false; }
        internal static bool Load() { return false; }
        internal static bool Nothing() { return false; }
        /// <summary>What lies on the ship, as Jobs.Clear asks for it.
        /// Asked to look inside things too (Guns.Sample), it goes through the containers that are not locked, with the game's own test.</summary>
        internal static bool Lying(CondTrigger objCondTrig, bool bSubObjects, bool bAllowLocked, ref List<CondOwner> __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            __result = Deck.Where(d => d.coStackHead == null).ToList();
            if (!bSubObjects) return false;
            foreach (CondOwner b in Boxes) if (bAllowLocked || !b.HasCond("IsLocked")) __result.AddRange(b.objContainer.GetCOs(bAllowLocked, null) ?? new List<CondOwner>());
            __result = __result.Where(c => objCondTrig == null || objCondTrig.Triggered(c)).ToList();
            return false;
        }
    }

    private static bool Reachable(CondOwner crew, CondOwner co) { int i = On(Held(co)); return i == On(crew) || (!NoWay.Contains(i) && !Barred.Contains(i)); }
    /// <summary>Whoever carries it, or the thing itself where it lies.</summary>
    private static CondOwner Held(CondOwner co) { return Hauls.Root(co) ?? co.coStackHead ?? co; }
    private static int On(CondOwner co) { return (int)co.tf.position.y * Wide + (int)co.tf.position.x; }

    private static bool Free(int i, CondOwner mine)
    {
        return i >= 0 && i < Wide * High && !theShip.aTiles[i].IsWall && !Deck.Any(d => d != mine && On(d) == i) && !Boxes.Any(b => On(b) == i);
    }

    private static int[] Square(CondOwner box, string id)
    {
        string[,] g = box.objContainer.gridLayout.gridID;
        for (int x = 0; x < g.GetLength(0); x++) for (int y = 0; y < g.GetLength(1); y++) if (g[x, y] == id) return new[] { x, y };
        return null;
    }

    /// <summary>Out of whatever holds it.</summary>
    private static void Off(CondOwner x)
    {
        CondOwner box = x.slotNow == null ? x.objCOParent : null;
        if (box != null && box.objContainer != null)
        {
            foreach (CondOwner u in x.StackAsList) ((TrackingCollection<CondOwner>)box.objContainer.GetType().GetField("aCOs", Any).GetValue(box.objContainer)).Remove(u);
            string[,] g = box.objContainer.gridLayout.gridID;
            for (int i = 0; i < g.GetLength(0); i++) for (int j = 0; j < g.GetLength(1); j++) if (g[i, j] == x.strID) g[i, j] = null;
        }
        typeof(Stubs).GetMethod("Take", Any).Invoke(null, new object[] { x });
        foreach (CondOwner u in x.StackAsList) Set(u, "_objCOParent", null);
        Deck.Remove(x);
    }

    private static void Lie(CondOwner co, Vector3 v)
    {
        Place(co, v.x, v.y);
        if (!Deck.Contains(co)) Deck.Add(co);
        Drops.Add(co.strCODef + " x" + co.StackCount + " @" + On(co));
    }

    // ---- setting up ----

    private static readonly List<MethodBase> simmed = new List<MethodBase>();

    private static void Fit(Harmony mod, Harmony sim)
    {
        foreach (Type t in new[] { typeof(HaulSteer), typeof(HaulStepCleared), typeof(HaulResumed), typeof(HaulResumedOffShift), typeof(HaulSpots), typeof(HaulOrdered), typeof(HaulPainting), typeof(HaulPainted), typeof(HaulPlanned), typeof(ActionDone), typeof(NoOverflow) })
        {
            try { mod.CreateClassProcessor(t).Patch(); }
            catch (Exception e) { while (e.InnerException != null) e = e.InnerException; Console.WriteLine("  FAIL  cannot fit " + t.Name + ": " + e.GetType().Name + " " + e.Message); failed++; }
            Plugin.Patched.Add(t);
        }
        Action<MethodBase, string> stub = (m, name) =>
        {
            if (m == null) throw new Exception("the game has no such routine for " + name);
            // Before HookTests' stand-ins where both are on one routine, after the mod's own hooks.
            try { sim.Patch(m, new HarmonyMethod(typeof(Sim).GetMethod(name, Any)) { priority = Priority.VeryLow }); }
            catch (Exception e) { while (e.InnerException != null) e = e.InnerException; Console.WriteLine("  FAIL  cannot stand in for " + m.DeclaringType.Name + "." + m.Name + ": " + e.GetType().Name + " " + e.Message); failed++; }
        };
        stub(AccessTools.Method(typeof(CondOwner), "QueueInteraction"), "Queue");
        stub(AccessTools.Method(typeof(CondOwner), "ClearInteraction"), "Clear");
        stub(AccessTools.Method(typeof(CondOwner), "AICancelAll"), "CancelAll");
        stub(AccessTools.Method(typeof(CondOwner), "AICancelCurrent"), "CancelCurrent");
        stub(AccessTools.Method(typeof(DataHandler), "GetInteraction"), "Get");
        stub(AccessTools.Method(typeof(Interaction), "GetReply"), "Reply");
        stub(AccessTools.Method(typeof(Interaction), "ApplyEffects"), "Do");
        stub(AccessTools.Method(typeof(CondOwner), "RemoveFromCurrentHome"), "Home");
        stub(AccessTools.Method(typeof(CondOwner), "PopHeadFromStack"), "Pop");
        stub(AccessTools.Method(typeof(CondOwner), "DropCO"), "Drop");
        stub(AccessTools.Method(typeof(Hauls).GetNestedType("Places", Any), "Fits"), "Fit");
        stub(AccessTools.Method(typeof(TileUtils), "TryFitItem", new[] { typeof(Item), typeof(Ship), typeof(JsonZone), typeof(Vector3).MakeByRefType() }), "TryFit");
        stub(AccessTools.Method(typeof(Ship), "GetWorldCoordsAtTileIndex1"), "Coords");
        stub(AccessTools.Method(typeof(Ship), "GetTileIndexAtWorldCoords"), "IndexAt");
        stub(AccessTools.Method(typeof(Ship), "GetCOsInZone", new[] { typeof(JsonZone), typeof(CondTrigger), typeof(bool), typeof(bool) }), "InZone");
        stub(AccessTools.Method(typeof(Ship), "GetHaulDestContainers"), "Containers");
        stub(AccessTools.Method(typeof(CondOwner), "GetPos"), "Where2");
        stub(AccessTools.Method(typeof(Pathfinder), "CheckGoal"), "Way");
        stub(AccessTools.Method(typeof(Pathfinder), "SetGoal2"), "Way");
        stub(AccessTools.Method(typeof(CondOwner), "HasAirlockPermission"), "No");
        stub(AccessTools.Method(typeof(Tile), "IsFloatTile"), "No");
        stub(AccessTools.Method(typeof(CondOwner), "LogMessage"), "Say");
        stub(AccessTools.Method(typeof(Debug), "Log", new[] { typeof(object) }), "Logged");
        stub(AccessTools.Method(typeof(WorkManager), "AddTask"), "Add");
        stub(AccessTools.Method(typeof(WorkManager), "GetAllTasksForCOID"), "AllOf");
        foreach (string name in new[] { "ResumeTask", "PrepareTaskCandidate" })
            sim.Patch(AccessTools.Method(typeof(WorkManager), name), null, null, new HarmonyMethod(typeof(Sim).GetMethod("NoOutlines", Any)));
        stub(AccessTools.Method(typeof(WorkManager), "IdleRemove"), "Nothing");
        stub(AccessTools.Method(typeof(Ship), "GetCOs", new[] { typeof(CondTrigger), typeof(bool), typeof(bool), typeof(bool) }), "Lying");
        stub(AccessTools.Method(typeof(Ship), "GetAllDockedShips"), "Docked");
        stub(AccessTools.Method(typeof(Interaction), "Triggered", new[] { typeof(CondOwner), typeof(CondOwner), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(List<string>) }), "Yes");
        stub(AccessTools.Method(typeof(CondOwner), "AddCondAmount"), "Nothing");
        stub(AccessTools.Method(typeof(CondOwner), "ZeroCondAmount"), "Nothing");
        stub(AccessTools.Method(typeof(Pathfinder), "ResetMemory"), "Nothing");
        stub(AccessTools.Method(typeof(Pathfinder), "Reset"), "Nothing");
        stub(AccessTools.Method(typeof(Pathfinder), "VisualisePath"), "Nothing");
        stub(AccessTools.Method(typeof(GUIPDA), "AddTask"), "Nothing");
        stub(AccessTools.Method(typeof(CrewSim), "FindCOsAtWorldPosition"), "At");
        stub(AccessTools.Method(typeof(WorkManager), "UnclaimTask", new[] { typeof(Task2) }), "Unclaim");
        stub(AccessTools.Method(typeof(WorkManager), "ClaimBatchTask"), "Batch");
        stub(AccessTools.Method(typeof(WorkManager), "RemoveTask", new[] { typeof(Task2) }), "Remove");
        stub(AccessTools.Method(typeof(WorkManager), "RemoveTask", new[] { typeof(string), typeof(string), typeof(string) }), "RemoveAll3");
        stub(AccessTools.Method(typeof(WorkManager), "CompleteTask"), "Complete");
        stub(AccessTools.Method(typeof(WorkManager), "FailTask", new[] { typeof(Task2), typeof(CondOwner), typeof(CondOwner), typeof(string), typeof(string) }), "Nothing");
        stub(AccessTools.Method(typeof(WorkManager), "GetTask"), "Find");
        stub(AccessTools.Method(typeof(WorkManager), "COIDHasTasks"), "Has");
        stub(AccessTools.Method(typeof(WorkManager), "GetAllTasks"), "All");
        stub(AccessTools.Method(typeof(WorkManager), "LoadTasksFromSave"), "Load");
        stub(AccessTools.Method(typeof(WorkManager), "TintTask", new[] { typeof(Task2), typeof(Color) }), "Nothing");
        world = true;
    }

    private static WorkManager Aboard()
    {
        Fresh();
        Hauls.Book.Clear();
        ((Rests)Field(null, typeof(Hauls), "Downs")).Clear();
        Waiting.Clear(); Claimed.Clear(); Deck.Clear(); Boxes.Clear(); NoWay.Clear(); Barred.Clear(); Drops.Clear();
        pickUps = 0;
        Picked.Clear();
        StarSystem.fEpoch += 100000.0;
        Plugin.Reserve.Value = true;
        WorkManager work = Alive<WorkManager>();
        Set(work, "aNonIdleCrewIDs", new List<CondOwner>());
        DataHandler.dictInteractions = new Dictionary<string, JsonInteraction> { { Actions.StoreJob, new JsonInteraction { strName = Actions.StoreJob, fTargetPointRange = 1f } }, { Actions.Fetch, new JsonInteraction { strName = Actions.Fetch } }, { Actions.Trash, new JsonInteraction { strName = Actions.Trash } } };
        typeof(Actions).GetField("made", Any).SetValue(null, true);
        Set(work, "dictTasks2", new Dictionary<string, List<Task2>> { { "Haul", Waiting } });
        Set(work, "aTasksActive", Claimed);
        CrewSim.guiPDA = Alive<GUIPDA>();
        CrewSim sim = Alive<CrewSim>();
        sim.workManager = work;
        CrewSim.objInstance = sim;
        CrewSim.system = (StarSystem)FormatterServices.GetUninitializedObject(typeof(StarSystem));
        CrewSim.system.dictShips = new Dictionary<string, Ship> { { "T", theShip } };
        Set(theShip, "nLoadState", Ship.Loaded.Full);
        theShip.aTiles = new List<Tile>();
        for (int i = 0; i < Wide * High; i++)
        {
            CondOwner props = Alive<CondOwner>();
            props.aStack = new TrackingCollection<CondOwner>();
            Set(props, "_objShip", theShip);
            Set(props, "_strID", "tile" + i);
            Place(props, i % Wide, i / Wide);
            Tile t = Alive<Tile>();
            Set(t, "nIndex", i);
            Set(t, "_coProps", props);
            t.tf = props.tf;
            t.bPassable = true;
            theShip.aTiles.Add(t);
            TileAt[new Vector3(i % Wide, i / Wide, 0f)] = t;
        }
        CrewSim.coPlayer = Owner(Alive<CondOwner>());
        return work;
    }

    /// <summary>The ship is theirs.</summary>
    private static CondOwner Owner(CondOwner co)
    {
        Set(co, "aMyShips", new HashSet<string> { "T" });
        return co;
    }

    private static JsonZone Zone(string name, int[] tiles, params string[] kinds)
    {
        JsonZone z = new JsonZone { strName = name, strRegID = "T", aTiles = tiles, aTileConds = new[] { "IsZoneStockpile" }, categoryConds = kinds };
        foreach (int i in tiles) theShip.aTiles[i].jZone = z;
        zones.Add(z);
        return z;
    }

    private static CondOwner Body(CondOwner co, int x = 0, int y = 0)
    {
        co.aQueue = new List<Interaction>();
        co.bAlive = true;
        co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
        Set(co, "mapCondRules", new Dictionary<string, CondRule>());
        Set(co, "_pfComponentReference", Alive<Pathfinder>());
        Set(co, "bTriedGettingPfRef", true);
        Place(co, x, y);
        return co;
    }

    private static CondOwner Hand(int x = 0, int y = 0, int free = 6)
    {
        CondOwner pack;
        return Body(Hauler(free, out pack), x, y);
    }

    private static CondOwner LyingAt(string def, int count, int tile, bool job = true)
    {
        CondOwner co = Loose(def, count);
        foreach (CondOwner u in co.StackAsList) { Item it = Alive<Item>(); it.nWidthInTiles = it.nHeightInTiles = 1; Set(u, "_itemComponentReference", it); }
        Lie(co, new Vector3(tile % Wide, tile / Wide, 0f));
        if (job) Waiting.Add(Job(co));
        return co;
    }

    private static CondOwner Box(string def, int w, int h, int tile, string stocks = null)
    {
        Thing t = Make(def);
        t.Pack = new Pack { W = w, H = h, Used = new bool[w, h], Stacking = true, Owner = t };
        CondOwner co = Live2(t, new Dictionary<Thing, CondOwner>());
        co.objContainer.ctAllowed = null;
        Item it = Alive<Item>();
        it.nWidthInTiles = it.nHeightInTiles = 1;
        Set(co, "_itemComponentReference", it);
        co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
        Place(co, tile % Wide, tile / Wide);
        Boxes.Add(co);
        if (stocks != null)
        {
            co.mapGUIPropMaps["Quartermaster"] = new Dictionary<string, string> { { "strTypes", stocks }, { "strNames", stocks } };
            Dictionary<string, List<CondOwner>> wanted = (Dictionary<string, List<CondOwner>>)Field(null, typeof(Jobs), "Wanted");
            foreach (string s in stocks.Split('|')) { if (!wanted.ContainsKey(s)) wanted[s] = new List<CondOwner>(); wanted[s].Add(co); }
        }
        return co;
    }

    private static int Inside(CondOwner box) { return ((TrackingCollection<CondOwner>)box.objContainer.GetType().GetField("aCOs", Any).GetValue(box.objContainer)).Sum(c => c.StackCount); }

    // ---- running ----

    /// <summary>The game's work hand-out: an open trip first, else the first waiting job this crew member is offered.</summary>
    /// <param name="told">The player gives them the job, auto-task off or not.</param>
    private static bool Work(CondOwner crew, bool shift = true, bool told = false)
    {
        WorkManager work = CrewSim.objInstance.workManager;
        object next = AccessTools.Method(typeof(CondOwner), shift ? "GetWork" : "GetMove2").Invoke(crew, null);
        bool held = next.GetType().Name.Contains("Nothing");             // the mod's answer in place of the game's: no work for now
        if (crew.aQueue.Count > 0 || !shift || held || (!told && crew.HasCond("IsAIManual"))) return crew.aQueue.Count > 0;
        foreach (Task2 t in Waiting.ToList())
        {
            CondOwner co = DataHandler.mapCOs[t.strTargetCOID];
            if (!Offered(work, crew, t) || !Waiting.Contains(t)) continue;
            Interaction ia = DataHandler.GetInteraction(t.strInteraction);
            work.ClaimBatchTask(t, ia, co);
            if (Actions.Fetches(t.strInteraction)) { crew.QueueInteraction(co, ia); return true; }
            // The mod's own hook on the game's routine, as Harmony would call it; the game's own trip is not stood in for.
            AccessTools.Method(typeof(HaulPlanned), "Prefix").Invoke(null, new object[] { crew, t, false });
            return crew.aQueue.Count > 0;
        }
        return false;
    }

    /// <summary>The first action in the queue is done, or cleared if there is no way to it.</summary>
    private static void Turn(CondOwner crew)
    {
        frame++;
        clock += 1.1f;
        StarSystem.fEpoch += 10.0;
        foreach (Interaction ia in crew.aQueue.Where(i => i.bCancel).ToList()) crew.ClearInteraction(ia);
        if (crew.aQueue.Count > 0)
        {
            Interaction ia = crew.aQueue[0];
            if (!Reachable(crew, ia.objThem)) crew.ClearInteraction(ia);
            else
            {
                Vector3 v = Held(ia.objThem).tf.position;
                Place(crew, v.x, v.y);
                if (ia.strName == "Walk" || ia.strName == Actions.StoreJob) AccessTools.Method(typeof(Interaction), "ApplyEffects").Invoke(ia, new object[] { null, false });
                else ia.ApplyChain(null);
                if (crew.aQueue.Contains(ia)) crew.ClearInteraction(ia);
            }
        }
        Hauls.Pulse();
    }

    /// <summary>The crew work until nothing is left to do, or for so many actions. How many it took.</summary>
    private static int Shift(int most, params CondOwner[] crew)
    {
        int n = 0, idle = 0;
        while (n < most && idle < 4)
        {
            bool any = false;
            foreach (CondOwner c in crew)
            {
                if (c.aQueue.Count == 0) Work(c);
                if (c.aQueue.Count == 0) continue;
                any = true;
                n++;
                Turn(c);
            }
            idle = any ? 0 : idle + 1;
            if (!any) { frame++; clock += 1.1f; StarSystem.fEpoch += 10.0; Hauls.Pulse(); }
        }
        return n;
    }

    private static Hauls.Trip Of(CondOwner crew)
    {
        Hauls.Trip t;
        ((Dictionary<string, Hauls.Trip>)Field(null, typeof(Hauls), "Trips")).TryGetValue(crew.strID, out t);
        return t;
    }

    private static string Scene() { return string.Join(", ", Deck.Select(d => d.strCODef.Replace("Itm", "") + " x" + d.StackCount + " @" + On(d)).ToArray()) + "; jobs " + Waiting.Count + "+" + Claimed.Count + "; pick-ups " + pickUps + "; " + string.Join(" / ", Said.Skip(Math.Max(0, Said.Count - 3)).ToArray()); }

    private const string Hyd = "ItmMineral11", Sil = "ItmMineral04";

    /// <summary>Nothing kept, no job held, no note, no trip.</summary>
    private static bool Clean(params CondOwner[] crew)
    {
        return Hauls.Book.Count == 0 && Claimed.Count == 0 && crew.All(c => Of(c) == null && !c.mapGUIPropMaps.ContainsKey("QmTrip"));
    }

    private static void Reserving()
    {
        Trips2();
        Plans();
        Nowhere();
        Ends();
        Interrupted();
        Told();
        Restocking();
        Throwing();
        Loading();
        MinersOre();
        Saves();
        Off2();
        Anyhow();
        world = false;
    }

    private static void Trips2()
    {
        Console.WriteLine("4. Reserve: spots");
        Aboard();
        CondOwner a = Hand();
        int[] yard = { 50, 51, 52, 53 };
        Zone("yard", yard);
        CondOwner x = LyingAt(Hyd, 2, 3), y = LyingAt(Sil, 1, 4), z = LyingAt(Ore3, 1, 5);
        int n = Shift(100, a);
        Check("one trip: three things to three spots in the zone", yard.Contains(On(x)) && yard.Contains(On(y)) && yard.Contains(On(z)) && pickUps == 3 && Waiting.Count == 0, n + " actions; " + Scene());
        Check("... and nothing is kept, held or noted after it", Clean(a));

        // Two haulers and one spot each can see.
        Aboard();
        a = Hand();
        CondOwner b = Hand(0, 1);
        Zone("yard", new[] { 50, 51 });
        x = LyingAt(Hyd, 1, 3);
        y = LyingAt(Sil, 1, 27);
        Plugin.Load.Value = 1;
        Work(a);
        Work(b);
        List<Claim> kept = Hauls.Book.All(Of(a).Id).Concat(Hauls.Book.All(Of(b).Id)).ToList();
        Check("two haulers, two free tiles: each is sent to one of its own", kept.Count == 2 && kept[0].Tile != kept[1].Tile, string.Join(", ", kept.Select(c => c.Key).ToArray()));
        CondOwner third = LyingAt(Ore3, 1, 30, false);
        CondOwner idle = Hand(0, 2), five = Loose2(Hyd, 5), six = Loose2(Hyd, 6);
        Check("... and a third hauler is offered no spot for a third thing", Job(third).AssignHaulZone(idle, third) == null);
        Check("... but is for more of the same kind, up to a full stack", Job(five).AssignHaulZone(idle, five) != null && Job(six).AssignHaulZone(idle, six) == null);
        Check("... a look for a spot that is for no hauler is left as the game has it", theShip.GetHaulDestTile(zones[0], third) != null && new Task2().AssignHaulZoneTile(zones[0], third));
        Zone("far", new[] { 60 });
        Task2 on = Job(third);
        Check("... with a second zone, it is offered that one", on.AssignHaulZone(idle, third) != null && on.nTile == 60 && on.strTileShip == "T", "tile " + on.nTile);
        zones.RemoveAt(1);
        Shift(100, a, b);
        Check("... both are put down in the zone, on tiles of their own", new[] { 50, 51 }.Contains(On(x)) && new[] { 50, 51 }.Contains(On(y)) && On(x) != On(y) && Clean(a, b), Scene());

        Aboard();
        a = Hand();
        b = Hand(0, 1);
        Zone("yard", new[] { 50 });
        x = LyingAt(Hyd, 1, 3);
        y = LyingAt(Sil, 1, 27);
        n = Shift(300, a, b);
        Check("two haulers and one spot: one thing is put there, the other is never picked up", pickUps == 1 && Deck.Count(d => On(d) == 50) == 1 && Waiting.Count == 1 && Clean(a, b), n + " actions; " + Scene());
        Plugin.Load.Value = 8;

        // Taken before they get there.
        Aboard();
        a = Hand();
        Zone("yard", new[] { 50, 51 });
        x = LyingAt(Hyd, 1, 3);
        Work(a);
        Turn(a);
        int first = Of(a).Loads[0].To.Index;
        LyingAt(Sil, 1, first, false);
        n = Shift(100, a);
        Check("the spot is taken on arrival: the next free one in the same zone", On(x) == (first == 50 ? 51 : 50) && pickUps == 1 && Clean(a), n + " actions; " + Scene());

        Aboard();
        a = Hand();
        Zone("yard", new[] { 50 });
        Zone("hold", new[] { 60, 61 });
        x = LyingAt(Hyd, 1, 3);
        Work(a);
        Turn(a);
        LyingAt(Sil, 1, Of(a).Loads[0].To.Index, false);
        n = Shift(100, a);
        Check("... the zone full: the next zone, and nothing beside the first", new[] { 60, 61 }.Contains(On(x)) && pickUps == 1 && Drops.Count(d => d.StartsWith(Hyd)) == 2 && Clean(a), n + " actions; " + Scene());

        Aboard();
        a = Hand();
        Zone("yard", new[] { 50, 51 });
        CondOwner bin = Box("ItmBackpack01", 2, 1, 51);
        x = LyingAt(Hyd, 1, 3);
        Work(a);
        Turn(a);
        LyingAt(Sil, 1, 50, false);
        n = Shift(100, a);
        Check("... or a container standing in the zone", Inside(bin) == 1 && Hauls.Root(x) == bin && Waiting.Count == 0 && Clean(a), n + " actions; " + Scene());

        Waiting.Add(Job(x));
        Check("... a haul job on what is in there is off the list at the next look", !Work(a) && Waiting.Count == 0 && pickUps == 1 && Inside(bin) == 1);

        // Only part of it goes in.
        Aboard();
        a = Hand();
        Zone("yard", new[] { 50, 51 });
        bin = Box("ItmBackpack01", 1, 1, 51);
        bin.AddCO(Loose(Hyd, 2), false, true, false);
        x = LyingAt(Hyd, 4, 3);
        LyingAt(Sil, 1, 50, false);
        Work(a);
        Turn(a);
        bin.AddCO(Loose(Hyd, 2), false, true, false);
        n = Shift(100, a);
        Check("... which has filled up a little since: all of the stack goes elsewhere, none of it left without a job", pickUps == 1 && Clean(a) && Waiting.Count == 1 && x.StackAsList.Count + Inside(bin) == 8, n + " actions; in it " + Inside(bin) + "; " + Scene());

        Aboard();
        a = Hand();
        Zone("yard", new[] { 50, 51 });
        bin = Box("ItmBackpack01", 2, 2, 51, Ore3);
        x = LyingAt(Hyd, 1, 3);
        Work(a);
        Turn(a);
        LyingAt(Sil, 1, 50, false);
        Shift(100, a);
        Check("... but not a kept-stocked one", Inside(bin) == 0 && !new[] { 50, 51 }.Contains(On(x)), Scene());

        // The stack at the spot grew.
        Aboard();
        a = Hand();
        Zone("yard", new[] { 50, 51 });
        CondOwner pile = LyingAt(Hyd, 3, 50, false);
        x = LyingAt(Hyd, 3, 3);
        Work(a);
        Turn(a);
        LyingAt(Hyd, 2, 20, false);
        CondOwner more = Loose(Hyd, 2);
        typeof(Stubs).GetMethod("Join", Any).Invoke(null, new object[] { pile, more, 2 });
        Deck.Remove(pile);
        Lie(more, new Vector3(50 % Wide, 50 / Wide, 0f));
        Shift(100, a);
        // The game tops up a stack of the kind within reach before it looks for a free tile, whatever tile it is given.
        Check("the stack there has filled up since: what does not fit on it goes to the free tile, and nothing outside the zone",
            Deck.Where(d => d.strCODef == Hyd && On(d) != 20).Sum(d => d.StackCount) == 8 && Deck.Count(d => On(d) == 50 || On(d) == 51) == 2 && pickUps == 1 && Clean(a), Scene());

        // Zone taken away.
        Aboard();
        a = Hand();
        JsonZone gone = Zone("yard", new[] { 50 });
        Zone("hold", new[] { 60 });
        x = LyingAt(Hyd, 1, 3);
        Work(a);
        Turn(a);
        zones.Remove(gone);
        theShip.aTiles[50].jZone = null;
        Shift(100, a);
        Check("the zone was removed on the way: another", On(x) == 60 && Clean(a), Scene());
    }

    /// <summary>What the trace says of bags, and a plan that goes wrong half-way.</summary>
    private static void Plans()
    {
        Console.WriteLine("4b. Reserve: what the plan says, and one that goes wrong");
        System.Text.StringBuilder log = (System.Text.StringBuilder)Field(null, typeof(HaulLog), "Buffer");
        Func<int, Action<CondOwner>, string> plan = (free, make) =>
        {
            Aboard();
            CondOwner c = Hand(0, 0, free);
            Zone("yard", new[] { 50, 51, 52 });
            LyingAt(Hyd, 2, 3);
            if (make != null) make(c);
            Plugin.Trace.Value = HaulTrace.Steps;
            log.Length = 0;
            typeof(HaulLog).GetField("flushed", Any).SetValue(null, clock);       // kept in memory for now
            Work(c);
            Turn(c);
            Plugin.Trace.Value = HaulTrace.Off;
            string all = log.ToString();
            log.Length = 0;
            return all;
        };
        Func<string, string, bool> both = (all, why) => all.Split('\n').Count(l => (l.Contains("\"ev\":\"plan\"") || l.Contains("\"ev\":\"pick\"")) && l.Contains("\"nobag\":\"") && l.Contains(why)) == 2;
        string said = plan(6, null);
        Check("a bag that is used: nothing said of not using it", said.Contains("\"ev\":\"plan\"") && !said.Contains("nobag"), said);
        said = plan(6, c => ((CondOwner)Live.Of(c, null).Bags()[0].Source).AddCO(Loose(Hyd, 3), false, true, false));
        Check("ore of the kind the miner has in the bag (trip 5c55): the plan and the pick-up say it would join their own", both(said, "of their own in"), said);
        said = plan(0, null);
        Check("a full bag: both say so", both(said, "has no room for it"), said);
        Plugin.UseBags.Value = false;
        said = plan(6, null);
        Plugin.UseBags.Value = true;
        Check("UseBags off: both say so", both(said, "UseBags is off"), said);

        Aboard();
        CondOwner a = Hand();
        Zone("yard", new[] { 50, 51, 52 });
        LyingAt(Hyd, 1, 3);
        LyingAt(Sil, 1, 5);
        Sim.Walks = 3;                  // one to see that there is such an action, one for each of the two drops
        HashSet<string> errors = (HashSet<string>)Field(null, typeof(Plugin), "Reported");
        errors.Clear();
        Work(a);
        Check("a plan that goes wrong at its last step leaves nothing behind: no room kept, no step queued, the extra job free, the job itself for the game",
            Sim.Walks == 0 && errors.Count == 1 && a.aQueue.Count == 0 && Of(a) == null && Hauls.Book.Count == 0 && ((IDictionary)Field(null, typeof(Hauls), "Steps")).Count == 0
            && Waiting.Count == 1 && Claimed.Count == 1 && Claimed[0].GetIA() != null && Claimed[0].GetIA().strName == "ACTHaulItem", string.Join(", ", errors.ToArray()) + "; " + Scene());
        errors.Clear();
    }

    private static CondOwner Loose2(string def, int count)
    {
        CondOwner co = LyingAt(def, count, 71, false);
        Deck.Remove(co);
        return co;
    }

    private static void Nowhere()
    {
        Console.WriteLine("5. Reserve: nowhere left");
        Aboard();
        CondOwner a = Hand(), b = Hand(0, 1);
        Zone("yard", new[] { 50 });
        CondOwner x = LyingAt(Hyd, 1, 3);
        Work(a);
        Turn(a);
        LyingAt(Sil, 1, 50, false);
        int n = Shift(400, a);
        Check("a full zone: set down once, on free deck beside it", pickUps == 1 && x.objCOParent == null && theShip.aTiles[On(x)].jZone == null && Math.Abs(On(x) % Wide - 2) + Math.Abs(On(x) / Wide - 4) == 1, n + " actions; " + Scene());
        Check("... its haul job is left on it, and nothing is kept", Waiting.Count == 1 && Waiting[0].strTargetCOID == x.strID && Waiting[0].strInteraction == "ACTHaulItem" && Clean(a));
        // Room at once: it still has its five minutes.
        CondOwner sil = Deck.First(d => d.strCODef == Sil);
        Deck.Remove(sil);
        double since = StarSystem.fEpoch;
        clock += 200f;
        Check("... nobody picks it straight up again", !Work(a) && !Work(b));
        StarSystem.fEpoch += 300;
        n = Shift(100, a);
        Check("... after five game minutes, with room again, it goes home", On(x) == 50 && pickUps == 2 && Waiting.Count == 0 && Clean(a, b), n + " actions; " + Scene());

        // Every piece of it rests, and so does the stack that one of them is in, for everybody and as an extra on a trip too.
        Aboard();
        a = Hand();
        b = Hand(0, 1);
        Zone("yard", new[] { 50 });
        x = LyingAt(Hyd, 2, 3);
        Work(a);
        Turn(a);
        LyingAt(Sil, 1, 50, false);
        Shift(400, a);
        Deck.Remove(Deck.First(d => d.strCODef == Sil));
        Waiting.Clear();
        List<CondOwner> both = x.StackAsList.ToList();
        Check("a stack set down: every piece of it is left alone", both.Count == 2 && both.All(u => Hauls.SetDown(u)));
        CondOwner late = Loose(Hyd, 2);
        typeof(Stubs).GetMethod("Join", Any).Invoke(null, new object[] { x, late, 2 });
        Vector3 there = x.tf.position;
        Deck.Remove(x);
        CondOwner top = x.coStackHead ?? x;
        Lie(top, there);
        CondOwner fresh = top.StackAsList.First(u => !both.Contains(u));
        Waiting.Add(Job(fresh));
        clock += 200f;
        Check("... and the whole stack others have joined since, whichever piece the job names", top.StackCount == 4 && Hauls.SetDown(fresh) && !Work(a) && !Work(b), Scene());
        CondOwner near = LyingAt(Hyd, 1, 4);
        Work(b);
        Check("... nor is it gathered by a trip for something beside it", Of(b) != null && Of(b).Loads.Count == 1 && Of(b).Loads[0].Item == near, Scene());

        // Set down beside a stack of its kind that has room for some of it: the game puts those there.
        Aboard();
        a = Hand();
        Zone("yard", new[] { 50 });
        CondOwner pile = LyingAt(Hyd, 2, 50, false);
        x = LyingAt(Hyd, 3, 3, false);
        List<CondOwner> pieces = x.StackAsList.ToList();
        Waiting.Add(Job(pieces[pieces.Count - 1]));      // the top piece, which goes on the other stack
        Work(a);
        Turn(a);
        typeof(Stubs).GetMethod("Join", Any).Invoke(null, new object[] { pile, Loose(Hyd, 2), 2 });
        Deck.Remove(pile);
        Lie(pile.coStackHead ?? pile, new Vector3(50 % Wide, 50 / Wide, 0f));
        Shift(60, a);
        List<CondOwner> out2 = pieces.Where(u => theShip.aTiles[On(u.coStackHead ?? u)].jZone == null).ToList();
        Check("set down in two parts, one on a stack in the zone: the haul job is on the part that is not home, whichever piece had it",
            out2.Count == 1 && Waiting.Count == 1 && Waiting[0].strTargetCOID == out2[0].strID && Clean(a), out2.Count + " outside; " + Scene());

        // Every walk fails though the route check says there is a way.
        Aboard();
        a = Hand();
        int[] yard = { 48, 49, 50, 51, 52, 53, 54, 55 };
        Zone("yard", yard);
        foreach (int i in yard) Barred.Add(i);
        Plugin.Trace.Value = HaulTrace.Trips;
        x = LyingAt(Hyd, 1, 3);
        n = Shift(400, a);
        Plugin.Trace.Value = HaulTrace.Off;
        Check("walks failing for ever: three more spots, then it is given up and set down", pickUps == 1 && theShip.aTiles[On(x)].jZone == null && x.objCOParent == null && n < 20 && Waiting.Count == 1 && Clean(a), n + " actions; " + Scene());
        Check("... with every reason", Said.Count(m => m.Contains("gives up on a place for") && m.Split(new[] { "no way there" }, StringSplitOptions.None).Length == 5) == 1, Said.FirstOrDefault(m => m.Contains("gives up")));

        // Nor can the deck be walked to.
        Aboard();
        a = Hand();
        Zone("yard", new[] { 50 });
        x = LyingAt(Hyd, 1, 3);
        Work(a);
        Turn(a);
        for (int i = 0; i < Wide * High; i++) Barred.Add(i);
        n = Shift(400, a);
        Check("... no way anywhere: set down where they stand", pickUps == 1 && x.objCOParent == null && n < 20 && Clean(a), n + " actions; " + Scene());

        // Standing in the full zone itself, with no way out of it.
        Aboard();
        a = Hand();
        Zone("yard", new[] { 50 });
        x = LyingAt(Hyd, 1, 3);
        Work(a);
        for (int i = 0; i < 2; i++) Turn(a);
        LyingAt(Sil, 1, 50, false);
        for (int i = 0; i < Wide * High; i++) Barred.Add(i);
        n = Shift(400, a);
        Check("... not even from inside the zone: set down beside them, outside it, not handed back to them for ever",
            pickUps == 1 && x.objCOParent == null && theShip.aTiles[On(x)].jZone == null && n < 20 && Clean(a), n + " actions; " + Scene());

        // In play, left alone with a zone that is full for good.
        Aboard();
        a = Hand();
        b = Hand(0, 1);
        Zone("yard", new[] { 50 });
        LyingAt(Sil, 1, 50, false);
        for (int i = 2; i < 9; i++) LyingAt(Hyd, 1, i);
        n = Shift(2000, a, b);
        Check("seven things, a zone that is full, two haulers: nobody picks anything up", pickUps == 0 && n == 0 && Waiting.Count == 7, n + " actions; " + Scene());
    }

    private static void Ends()
    {
        Console.WriteLine("6. Reserve: every way a trip can end lets go of its room and its jobs");
        Action<string, Action<CondOwner>, int, bool> way = (what, make, game, carries) =>
        {
            Aboard();
            CondOwner a = Hand();
            Zone("yard", new[] { 50, 51, 52 });
            CondOwner x = LyingAt(Hyd, 1, 3), y = LyingAt(Sil, 1, 5);
            Work(a);
            Turn(a);
            bool had = Hauls.Book.Count == 2 && Claimed.Count == 2;
            make(a);
            for (int i = 0; i < game / 10 + 2; i++)
            {
                frame++;
                clock += 1.1f;
                StarSystem.fEpoch += 10;
                foreach (Interaction ia in a.aQueue.Where(q => q.bCancel).ToList()) a.ClearInteraction(ia);
                Hauls.Pulse();
            }
            Check(what, had && Hauls.Book.Count == 0 && Claimed.Count == 0 && Waiting.Count == 2 && (Hauls.Root(x) == a) == carries, Scene());
        };
        way("dead", a => a.bAlive = false, 0, true);
        way("gone from the ship", a => Set(a, "_objShip", null), 0, true);
        way("taken out of the game, with what they carried", a => Ptr.SetValue(a, IntPtr.Zero), 0, false);
        way("knocked out: at once, not after ten minutes", a => { a.mapConds["Unconscious"] = a.mapConds["IsHuman"]; a.AICancelAll(); }, 0, true);
        way("given an order and kept busy for ten game minutes", a => a.AICancelAll(), 600, true);
        way("never getting anywhere for ten game minutes", a => { }, 600, true);
        way("a fault in following it", a =>
        {
            foreach (Hauls.Load l in Of(a).Loads) foreach (Hauls.Step st in new[] { l.Pick, l.Walk, l.Drop }) if (!st.Done) st.Cut = true;
            a.aQueue.Clear();
            a.tf = null;
        }, 0, true);
    }

    private static void Interrupted()
    {
        Console.WriteLine("7. Reserve: broken off, and finished");
        Func<bool, CondOwner> half = manual =>
        {
            Aboard();
            CondOwner a = Hand();
            if (manual) a.mapConds["IsAIManual"] = a.mapConds["IsHuman"];
            Zone("yard", new[] { 50, 51, 52 });
            LyingAt(Hyd, 1, 3);
            LyingAt(Sil, 1, 5);
            Work(a, true, manual);
            Turn(a);
            return a;
        };
        Action<CondOwner, int> wait = (who, game) =>
        {
            for (int i = 0; i < game / 10; i++) { frame++; clock += 1.1f; StarSystem.fEpoch += 10; Hauls.Pulse(); }
        };
        Action<CondOwner> order = who => { who.AICancelAll(); foreach (Interaction ia in who.aQueue.ToList()) who.ClearInteraction(ia); Hauls.Pulse(); };
        Func<string, bool> home = kind => Deck.Any(d => d.strCODef == kind && new[] { 50, 51, 52 }.Contains(On(d)));

        CondOwner c = half(false);
        order(c);
        Check("an order: its room and its job are kept", Hauls.Book.Count == 1 && Claimed.Count == 1 && Of(c).Suspended > 0, Scene());
        Shift(100, c);
        Check("... idle again, they put it away, then fetch the other", home(Hyd) && home(Sil) && pickUps == 2 && Clean(c), Scene());

        c = half(false);
        order(c);
        wait(c, 30000);
        Check("asleep for hours: nothing is kept for them", Hauls.Book.Count == 0 && Claimed.Count == 0 && Of(c) != null, Scene());
        Work(c, false);
        Check("... awake and off shift, what they carry is put away before anything else", c.aQueue.Count == 2, Scene());
        for (int i = 0; i < 5; i++) Turn(c);
        Check("... and it is", home(Hyd) && Clean(c), Scene());
        Check("... and with nothing on them they are left to their needs", !Work(c, false));

        // Sleep first, and only at home.
        c = half(false);
        order(c);
        Dictionary<string, CondTrigger> cts = DataHandler.dictCTs;
        DataHandler.dictCTs = Cts;
        c.jsShiftLast = new JsonShift(1, "sleep", "", Color.white);
        c.mapConds["StatSleep"] = c.mapConds["DcSleep03"] = c.mapConds["IsHuman"];
        Check("sleepy, in their sleep shift: bed first", !Work(c, false) && Of(c).Suspended > 0);
        c.mapConds.Remove("DcSleep03");
        Check("... not sleepy: what they carry first", Work(c, false) && Of(c).Suspended <= 0);
        DataHandler.dictCTs = cts;
        c = half(false);
        order(c);
        c.mapConds["Sleeping"] = c.mapConds["IsHuman"];
        Check("asleep: nothing is taken up", !Work(c, false) && c.aQueue.Count == 0);
        c.mapConds.Remove("Sleeping");
        // The player's ship has gone, with the haul zone; theShip is a stranger's now.
        List<JsonZone> yards = zones.ToList();
        Action away = () => { zones.Clear(); Set(CrewSim.coPlayer, "aMyShips", new HashSet<string> { "elsewhere" }); };
        Action back = () => { zones.AddRange(yards); Owner(CrewSim.coPlayer); };
        away();
        Check("on a ship with none of the player's docked to it: it waits, and is not set down there", !Work(c, false) && Of(c) != null && Hauls.Root(Of(c).Loads[0].Item) == c);
        Check("... off shift they are left to their needs, and on shift to the game's work, however often they are asked",
            Enumerable.Range(0, 5).All(i => { wait(c, 10); return !Hauls.Busy(c, false) && !Hauls.Busy(c); }) && c.aQueue.Count == 0 && Of(c).Goes == 0);
        wait(c, 700);
        Check("... after ten game minutes its room and its job are anyone's, and they still have it", Hauls.Book.Count == 0 && Claimed.Count == 0 && Of(c).Dormant && Hauls.Root(Of(c).Loads[0].Item) == c, Scene());
        back();
        Set(c, "_objShip", null);
        Set(c, "_objShip", theShip);        // as walking through an airlock: off one ship and on the other in the same instant
        Hauls.Pulse();
        Shift(100, c);
        Check("... home again, it is put away", home(Hyd) && home(Sil) && Clean(c), Scene());

        c = half(false);
        yards = zones.ToList();
        while (Of(c).Loads.Any(l => l.State == Hauls.State.Waiting)) Turn(c);
        away();
        foreach (Interaction ia in c.aQueue.ToList()) c.ClearInteraction(ia);     // no way there any more: the game gives up on each step
        Hauls.Pulse();
        Check("the ship leaves without them in the middle of a trip: it waits, and nothing is set down there", Of(c) != null && Of(c).Suspended > 0 && Of(c).Stop == "away" && Of(c).Loads.All(l => l.Downs == 0) && c.aQueue.Count == 0 && Deck.Count == 0 && !Hauls.Busy(c), Scene());
        back();
        Shift(100, c);
        Check("... and home again, it is put away", home(Hyd) && home(Sil) && pickUps == 2 && Clean(c), Scene());

        // The last resort is for where the thing can still be brought home from.
        foreach (string where in new[] { "one of the player's ships", "a ship docked to one", "a ship with a haul zone, none of the player's docked" })
        {
            c = half(false);
            yards = zones.ToList();
            order(c);
            Of(c).Loads.RemoveAll(l => l.State != Hauls.State.Carried);
            foreach (int t in new[] { 50, 51, 52 }) LyingAt(Sil, 1, t, false);
            if (where != "one of the player's ships") Set(CrewSim.coPlayer, "aMyShips", new HashSet<string> { "elsewhere" });
            if (where == "a ship docked to one") { Ship mine = (Ship)FormatterServices.GetUninitializedObject(typeof(Ship)); mine.strRegID = "elsewhere"; docked.Add(mine); zones.Clear(); }
            bool taken = Work(c, false);
            for (int i = 0; i < 10; i++) Turn(c);
            docked.Clear();
            Owner(CrewSim.coPlayer);
            Check("nowhere in a zone for it, on " + where + ": set down outside it", taken && Deck.Any(d => d.strCODef == Hyd && !new[] { 50, 51, 52 }.Contains(On(d))) && Waiting.Any(w => w.strStatus.StartsWith("No room in a haul zone")), Scene());
        }

        // Something breaks it off every time it is taken up.
        c = half(false);
        CondOwner hyd = DataHandler.mapCOs[Of(c).Loads[0].ItemId], sil = Of(c).Loads[1].Item;
        Task2 its = Of(c).Loads[0].Job;
        order(c);
        Action<CondOwner> thrice = who =>
        {
            int ups = 0;
            double from = StarSystem.fEpoch;
            Plugin.Trace.Value = HaulTrace.Trips;
            for (int i = 0; i < 100 && Of(who).Until <= 0; i++)
            {
                if (Work(who)) { ups++; order(who); }
                else wait(who, 10);
            }
            Plugin.Trace.Value = HaulTrace.Off;
            Check("a walk called off every time: picked up again three times, twenty game seconds apart, then it lets go of its room and its job", ups == 3 && StarSystem.fEpoch - from <= 60
                && Hauls.Book.Count == 0 && Claimed.Count == 0 && Of(who).Dormant && Said.Count(m => m.Contains("broken off each of the 3 times")) == 1, ups + " times in " + (StarSystem.fEpoch - from) + " s; " + Scene());
        };
        thrice(c);
        Check("... its job says who has it", Waiting.Contains(its) && its.strStatus.StartsWith("Carried by "), its.strStatus);
        Check("... off shift they see to their needs", !Work(c, false) && c.aQueue.Count == 0);
        double until = Of(c).Until;
        Hauls.Trip first = Of(c);
        Check("... on shift they are given other work at once: the other thing's haul job", Work(c) && Of(c) != first && Of(c).Loads.Count == 1 && Of(c).Loads[0].Item == sil && Of(c).Before == first);
        Check("... with both in the note for a save", TripNote.Read(c.mapGUIPropMaps["QmTrip"]).Items.Count == 2);
        for (int i = 0; i < 3; i++) Turn(c);
        Check("... which they finish, still carrying the first", home(Sil) && Hauls.Root(hyd) == c && Of(c) == first && StarSystem.fEpoch < until && TripNote.Read(c.mapGUIPropMaps["QmTrip"]).Items.Count == 1, Scene());
        while (StarSystem.fEpoch < until) { if (Work(c)) break; wait(c, 10); }
        Check("... for ten game minutes it is not tried again", StarSystem.fEpoch >= until, Scene());
        Work(c);
        Check("... then it is", Of(c) == first && first.Suspended <= 0 && c.aQueue.Count == 2);
        Shift(100, c);
        Check("... and put away", home(Hyd) && Waiting.Count == 0 && Clean(c), Scene());

        c = half(false);
        Turn(c);
        for (int i = 0; i < 2; i++) { order(c); wait(c, 20); Work(c); }
        Check("(both carried, picked up again twice)", Of(c).Goes == 2 && Hauls.Root(Of(c).Loads[0].Item) == c && Hauls.Root(Of(c).Loads[1].Item) == c);
        for (int i = 0; i < 2; i++) Turn(c);
        for (int i = 0; i < 2; i++) { order(c); wait(c, 20); Work(c); }
        Check("... one put down in between: the count starts afresh", Of(c) != null && Of(c).Goes == 2 && Of(c).Until <= 0 && pickUps == 2, Scene());
        Shift(100, c);
        Check("... and the other gets there", home(Hyd) && home(Sil) && Clean(c), Scene());

        // The same with something for a rack, a haul begun meanwhile, and a save in the middle of that.
        ((IDictionary)Field(null, typeof(Jobs), "Wanted")).Clear();
        Aboard();
        c = Hand();
        Zone("yard", new[] { 50, 51, 52 });
        CondOwner rack = Box("ItmBackpack01", 2, 2, 40, Driver), tool = LyingAt(Driver, 1, 3, false);
        Wanted2(tool);
        Work(c);
        Turn(c);
        order(c);
        thrice(c);
        LyingAt(Hyd, 1, 5);
        Work(c);
        Turn(c);
        Check("(a haul under way, something for a rack set aside)", Of(c).For == Purpose.Haul && Of(c).Before != null && Of(c).Before.For == Purpose.Restock && pickUps == 2);
        Firm(c);
        SaveAndLoad(c);
        Check("... saved and loaded: both are waiting, each for its own kind of place", Of(c) != null && Of(c).For == Purpose.Haul && Of(c).Loads.Count == 1 && Of(c).Before != null && Of(c).Before.For == Purpose.Restock);
        Shift(100, c);
        Check("... the one goes to the zone, the other to the rack", home(Hyd) && Hauls.Root(tool) == rack && Clean(c), Scene());
        CrewSim.coPlayer = null;
        ((IDictionary)Field(null, typeof(Jobs), "Wanted")).Clear();

        // Auto-task.
        c = half(false);
        c.mapConds["IsAIManual"] = c.mapConds["IsHuman"];
        Hauls.Pulse();
        frame++; clock += 1.1f; Hauls.Pulse();
        Check("auto-task off mid-trip: the rest is taken off", !c.aQueue.Any(i => i.strName == "DropItemStack") && Hauls.Root(DataHandler.mapCOs[Of(c).Loads[0].ItemId]) == c, string.Join(", ", c.aQueue.Select(i => i.strName).ToArray()));
        for (int i = 0; i < 4; i++) Turn(c);
        wait(c, 1000);
        Check("... said once", Said.Count(m => m.Contains("still carries 2 things from a haul")) == 1, string.Join(" / ", Said.ToArray()));
        Check("... and not picked up again", !Work(c) && !Work(c, false) && pickUps == 2, Scene());
        c.mapConds.Remove("IsAIManual");
        Shift(100, c);
        Check("... until auto-task is back on", home(Hyd) && home(Sil) && Clean(c), Scene());

        c = half(true);
        Check("a haul given by hand with auto-task off: that one thing", Of(c).Loads.Count == 1 && Of(c).ByHand);
        for (int i = 0; i < 4; i++) Turn(c);
        Check("... is finished", home(Hyd) && pickUps == 1 && Clean(c) && !Said.Any(m => m.Contains("still carries")), Scene());

        // Knocked out just as a put-down has failed: nothing new is planned for them.
        c = half(false);
        foreach (int tile in new[] { 50, 51, 52 }) LyingAt(Ore3, 1, tile, false);
        for (int i = 0; i < 2; i++) Turn(c);
        c.mapConds["Unconscious"] = c.mapConds["IsHuman"];
        c.AICancelAll();
        for (int i = 0; i < 3; i++) Turn(c);
        Check("knocked out as a put-down fails: nothing more is queued for them, and their jobs are free", c.aQueue.Count == 0 && Hauls.Book.Count == 0 && Claimed.Count == 0, Scene());

        // The piece the job names has gone home without the rest.
        Aboard();
        c = Hand();
        Zone("yard", new[] { 50, 51 });
        CondOwner x = LyingAt(Hyd, 3, 3, false);
        Waiting.Add(Job(x));
        Work(c);
        Turn(c);
        x.PopHeadFromStack();
        Lie(x, new Vector3(50 % Wide, 50 / Wide, 0f));
        c.mapConds["Unconscious"] = c.mapConds["IsHuman"];
        order(c);
        wait(c, 20);
        Check("knocked out with part of a load put away: the job is on a piece they still have", Claimed.Count == 0 && Waiting.Count == 1
            && Hauls.Root(DataHandler.mapCOs[Waiting[0].strTargetCOID]) == c, Scene());

        // Walking for ever.
        c = half(false);
        Barred.Clear();
        int gone = 0;
        for (int i = 0; i < 40 && Of(c) != null; i++)
        {
            wait(c, 700);           // the action at the front never ends
            foreach (Interaction ia in c.aQueue.Where(q => q.bCancel).ToList()) c.ClearInteraction(ia);
            if (c.aQueue.Count == 0) { Work(c, false); gone++; }
        }
        Check("steps that never end: given up after a few goes of ten minutes", Of(c) == null && gone <= 8 && Hauls.Book.Count == 0 && Claimed.Count == 0, gone + " goes; " + Scene());

        // Something else waits in the queue meanwhile.
        c = half(false);
        Interaction before = Act("Talk", c, c), after = Act("Sleep", c, c);
        c.aQueue.Insert(0, before);
        c.aQueue.Add(after);
        wait(c, 700);
        Check("... only the trip's own steps are called off, not what is queued before or behind them", c.aQueue.Count == 7 && !before.bCancel && !after.bCancel && c.aQueue.Count(i => i.bCancel) == 5 && Of(c).Dormant,
            string.Join(", ", c.aQueue.Select(i => i.strName + (i.bCancel ? " off" : "")).ToArray()));
    }

    /// <summary>What a thing left alone for a while says, and what the player can do about it.</summary>
    private static void Told()
    {
        Console.WriteLine("7b. Reserve: things left alone, and what the player tells them");
        CondOwner a = null, b = null, x = null;
        WorkManager work = null;
        // x is set down for want of room, and there is room again.
        Action<int> down = count =>
        {
            work = Aboard();
            a = Hand();
            b = Hand(0, 1);
            a.mapConds["IsPlayer"] = b.mapConds["IsPlayer"] = a.mapConds["IsHuman"];
            Zone("yard", new[] { 50 });
            x = LyingAt(Hyd, count, 3);
            Work(a);
            Turn(a);
            LyingAt(Sil, 1, 50, false);
            Shift(100, a);
            Deck.Remove(Deck.First(d => d.strCODef == Sil));
        };
        Action<int> paint = tile => AccessTools.Method(typeof(CrewSim), "PaintOrder").Invoke(CrewSim.objInstance, new object[] { new Vector2(tile % Wide, tile / Wide), new JsonInstallable { strName = "Haul" } });
        down(2);
        Check("set down for want of room: its job says so, and by whom", Waiting.Count == 1 && Waiting[0].strStatus == "No room in a haul zone, waiting. Set down here by " + a.strNameFriendly + ".", Waiting[0].strStatus);
        LyingAt(Sil, 1, 50, false);
        Check("... and nobody takes it, nor writes over that", !Work(a) && !Work(b) && Waiting[0].strStatus.StartsWith("No room in a haul zone, waiting."), Waiting[0].strStatus);
        Deck.Remove(Deck.First(d => d.strCODef == Sil));
        paint(On(x));
        Check("painted with the Haul tool: no second job, its line is the game's again, and it is for the taking", Waiting.Count == 1 && Waiting[0].strStatus == "" && !Hauls.SetDown(x) && !Hauls.Painting, Waiting[0].strStatus);
        Shift(100, b);
        Check("... and is put away", On(x) == 50 && x.StackCount == 2 && pickUps == 2 && Waiting.Count == 0 && Clean(a, b), Scene());

        down(2);
        Waiting.Clear();
        paint(On(x));
        Shift(100, b);
        Check("its job cancelled and painted afresh: the same", On(x) == 50 && Waiting.Count == 0 && Clean(a, b), Scene());

        down(2);
        work.ResumeTask(b, Waiting[0].strTargetCOID);
        Check("Resume Task(s) from its menu: that crew member hauls it, at once", Of(b) != null && Of(b).Loads.Count == 1 && b.aQueue.Select(i => i.strName).SequenceEqual(new[] { "PickupItemStack", "Walk", "DropItemStack" }) && Claimed.Count == 1,
            string.Join(", ", b.aQueue.Select(i => i.strName).ToArray()));
        Shift(100, b);
        Check("... and it is put away", On(x) == 50 && pickUps == 2 && Waiting.Count == 0 && Clean(a, b), Scene());

        down(1);
        LyingAt(Sil, 1, 50, false);
        work.ResumeTask(b, Waiting[0].strTargetCOID);
        Check("... with no room yet: they stay where they are, and the job says why", b.aQueue.Count == 0 && Of(b) == null && Waiting.Count == 1 && Waiting[0].strStatus.Contains("could not find a zone"), Waiting[0].strStatus);

        down(1);
        Plugin.Reserve.Value = false;
        work.ResumeTask(b, Waiting[0].strTargetCOID);
        Check("... with Reserve off: what the game does (its own action, which moves nothing)", b.aQueue.Count == 1 && b.aQueue[0].strName == "ACTHaulItem");
        Plugin.Reserve.Value = true;

        // Ordered in the middle of something else.
        work = Aboard();
        a = Hand();
        b = Hand(0, 1);
        a.mapConds["IsPlayer"] = b.mapConds["IsPlayer"] = a.mapConds["IsHuman"];
        Zone("yard", new[] { 50, 51, 52, 53 });
        x = LyingAt(Hyd, 1, 3);
        CondOwner y = LyingAt(Sil, 1, 5);
        Work(a);
        Turn(a);
        CondOwner z = LyingAt(Ore3, 1, 30);
        Task2 told = Waiting[0];
        work.ResumeTask(a, z.strID);
        Check("ordered in the middle of a trip: that thing first", Of(a).Loads.Count >= 1 && Of(a).Loads[0].Item == z && Of(a).Before != null && a.aQueue.First(i => !i.bCancel).objThem == z && Claimed.Contains(told));
        int n = Shift(100, a);
        Check("... then the rest of what they had", new[] { x, y, z }.All(o => On(o) >= 50 && On(o) <= 53 && o.objCOParent == null) && pickUps == 3 && Waiting.Count == 0 && Clean(a, b), n + " actions; " + Scene());

        work = Aboard();
        a = Hand();
        b = Hand(0, 1);
        a.mapConds["IsPlayer"] = b.mapConds["IsPlayer"] = a.mapConds["IsHuman"];
        Zone("yard", new[] { 50, 51, 52, 53 });
        x = LyingAt(Hyd, 1, 3);
        y = LyingAt(Sil, 1, 5);
        Work(a);
        Turn(a);
        work.ResumeTask(a, y.strID);
        Check("ordered to take the next thing of their own trip: that, by itself, its job theirs", Of(a).Loads.Count == 1 && Of(a).Loads[0].Item == y && Claimed.Count == 1 && Waiting.Count == 1 && Waiting[0].strTargetCOID == x.strID, Scene());
        Shift(100, a);
        Check("... and both get there", On(x) >= 50 && On(y) >= 50 && pickUps == 2 && Waiting.Count == 0 && Clean(a), Scene());

        x = LyingAt(Ore3, 1, 3);
        Work(a);
        work.ResumeTask(b, x.strID);
        Check("ordered to take what another is on the way to: the other lets it be", Of(b).Loads[0].Item == x && Claimed.Count == 1 && Claimed[0].GetIA() == Of(b).Loads[0].Pick.IA, Scene());
        Turn(a);
        Shift(100, a, b);
        Check("... and one of them brings it", On(x) >= 50 && pickUps == 3 && Waiting.Count == 0 && Clean(a, b), Scene());

        // Why it was set down, in the other cases.
        Aboard();
        a = Hand();
        int[] yard = { 48, 49, 50, 51, 52, 53, 54, 55 };
        Zone("yard", yard);
        foreach (int i in yard) Barred.Add(i);
        LyingAt(Hyd, 1, 3);
        Shift(100, a);
        Check("no way to the zone: its job says that", Waiting.Count == 1 && Waiting[0].strStatus.StartsWith("No way to a haul zone, waiting."), Waiting[0].strStatus);
    }

    // ---- racks ----

    private static Task2 Wanted2(CondOwner co)
    {
        Task2 t = new Task2 { strDuty = "Haul", strInteraction = Actions.Fetch, strTargetCOID = co.strID, strName = "QmJob" + co.strID };
        CondOwner rack = (CondOwner)typeof(Jobs).GetMethod("Dest", Any).Invoke(null, new object[] { co, null });
        if (rack == null) return null;              // as Jobs.Look: no job where there is no room
        Waiting.Add(t);
        typeof(Jobs).GetMethod("Send", Any).Invoke(null, new object[] { co, rack });
        return t;
    }

    private static void Restocking()
    {
        Console.WriteLine("8. Reserve: restocking");
        IDictionary wanted = (IDictionary)Field(null, typeof(Jobs), "Wanted");
        Action begin = () => { Aboard(); wanted.Clear(); };
        begin();
        CondOwner a = Hand(), b = Hand(0, 1);
        CondOwner rack = Box("ItmBackpack01", 2, 1, 40, Driver);
        List<CondOwner> tools = Enumerable.Range(3, 5).Select(i => LyingAt(Driver, 1, i, false)).ToList();
        int limit = tools[0].nStackLimit, jobs = tools.Count(t => Wanted2(t) != null);
        Check("five things for a rack with room for two: two jobs", limit == 1 && jobs == 2, jobs + " jobs, stack limit " + limit);
        int n = Shift(200, a, b);
        Check("... both end in the rack, in one trip", Inside(rack) == 2 && pickUps == 2 && Clean(a, b) && Waiting.Count == 0, n + " actions; " + Scene());
        Check("... and there is room for no more", tools.All(t => Hauls.Root(t) == rack || Wanted2(t) == null));

        // Painted with the Haul tool too.
        begin();
        a = Hand();
        rack = Box("ItmBackpack01", 2, 1, 40, Driver);
        Zone("yard", new[] { 50 });
        CondOwner both = LyingAt(Driver, 1, 3);
        Wanted2(both);
        Interaction fetch = DataHandler.GetInteraction(Actions.Fetch);
        CrewSim.objInstance.workManager.ClaimBatchTask(Waiting.First(t => t.strInteraction == Actions.Fetch), fetch, both);
        a.QueueInteraction(both, fetch);
        Shift(100, a);
        Check("something painted with the Haul tool as well: once in the rack it stays there", Hauls.Root(both) == rack && pickUps == 1 && Waiting.Count == 0 && Clean(a), Scene());

        // On the way to it when the game was saved: the job is made again after loading, and somebody else takes it on a trip.
        begin();
        a = Hand();
        b = Hand(0, 1);
        rack = Box("ItmBackpack01", 2, 2, 40, Driver);
        both = LyingAt(Driver, 1, 3, false);
        CondOwner next = LyingAt(Driver, 1, 5, false);
        Wanted2(next);
        Wanted2(both);
        Work(a);
        Turn(a);
        Check("(two things on one trip)", Of(a).Loads.Count == 2 && Of(a).Loads[1].Item == both);
        b.QueueInteraction(both, DataHandler.GetInteraction(Actions.Fetch));
        Turn(b);
        Shift(5, b);
        Shift(100, a, b);
        Check("somebody who was on the way to fetch it already brings it, and it is not taken out of the rack again", Hauls.Root(both) == rack && Hauls.Root(next) == rack && pickUps == 2 && Waiting.Count == 0 && Clean(a, b), Scene());

        // The rack fills up on the way.
        begin();
        a = Hand();
        rack = Box("ItmBackpack01", 1, 1, 40, Driver);
        CondOwner other = Box("ItmBackpack01", 1, 1, 60, Driver);
        CondOwner x = LyingAt(Driver, 1, 3, false);
        Wanted2(x);
        Work(a);
        Turn(a);
        CondOwner bound = Of(a).Loads[0].To.Box, not = bound == rack ? other : rack;
        bound.AddCO(Loose(Driver), false, true, false);
        n = Shift(200, a);
        Check("the rack is full on arrival: the other one", Hauls.Root(x) == not && pickUps == 1 && Clean(a), n + " actions; " + Scene());

        begin();
        a = Hand();
        rack = Box("ItmBackpack01", 1, 1, 40, Driver);
        x = LyingAt(Driver, 1, 3, false);
        Wanted2(x);
        Work(a);
        Turn(a);
        rack.AddCO(Loose(Driver), false, true, false);
        n = Shift(200, a);
        Check("... with no other, it is set down on the deck, once, and nothing is kept", x.objCOParent == null && Deck.Contains(x) && pickUps == 1 && Inside(rack) == 1 && Clean(a) && n < 10, n + " actions; " + Scene());
        ((TrackingCollection<CondOwner>)rack.objContainer.GetType().GetField("aCOs", Any).GetValue(rack.objContainer)).Clear();
        rack.objContainer.gridLayout.gridID[0, 0] = null;
        Check("... and left alone for five game minutes", Hauls.SetDown(x));

        // Its list was changed on the way.
        begin();
        a = Hand();
        rack = Box("ItmBackpack01", 2, 2, 40, Driver);
        x = LyingAt(Driver, 1, 3, false);
        Wanted2(x);
        Work(a);
        Turn(a);
        rack.mapGUIPropMaps.Clear();
        Shift(200, a);
        Check("no longer kept stocked with it: not put in", Inside(rack) == 0 && Deck.Contains(x) && Clean(a), Scene());

        // Full pockets.
        begin();
        a = Hand(0, 0, 0);
        a.AddCO(Loose(Ore), false, true, true);         // dragging: hands, pack and drag slot are full
        rack = Box("ItmBackpack01", 2, 2, 40, Driver);
        x = LyingAt(Driver, 1, 3, false);
        Task2 job = Wanted2(x);
        n = Shift(200, a);
        Check("no free hand: the job is not even offered to them", n == 0 && pickUps == 0 && Waiting.Contains(job));
        CrewSim.objInstance.workManager.ClaimBatchTask(job, DataHandler.GetInteraction(Actions.Fetch), x);
        a.QueueInteraction(x, job.GetIA());
        n = Shift(200, a);
        Check("... handed to them all the same, they leave it lying, say why, and the job stays for others", pickUps == 0 && Fell.Count == 0 && Deck.Contains(x) && Waiting.Contains(job) && Said.Any(m => m.Contains("has no free hand to fetch")) && n <= 1, n + " actions; " + Scene());
        b = Hand(0, 1);
        Shift(200, a, b);
        Check("... and somebody with a free hand does it", Hauls.Root(x) == rack && Clean(a, b), Scene());

        // Joining their own.
        begin();
        a = Hand();
        CondOwner own = Loose(Hyd, 2);
        a.compSlots.GetSlot("heldR").aCOs[0] = null;
        a.AddCO(own, false, true, true);
        rack = Box("ItmBackpack01", 2, 2, 40, Hyd);
        x = LyingAt(Hyd, 2, 3, false);
        Wanted2(x);
        Shift(200, a);
        Check("of a stack that is partly theirs, only what was fetched goes in the rack", Inside(rack) == 2 && Hauls.Root(own) == a && (own.coStackHead ?? own).StackCount == 2 && Clean(a), "in the rack " + Inside(rack) + "; own x" + (own.coStackHead ?? own).StackCount + "; " + Scene());

        // By hand.
        begin();
        a = Hand();
        a.mapConds["IsAIManual"] = a.mapConds["IsHuman"];
        rack = Box("ItmBackpack01", 2, 2, 40, Driver);
        for (int i = 3; i < 6; i++) Wanted2(LyingAt(Driver, 1, i, false));
        Work(a, true, true);
        for (int i = 0; i < 3; i++) Turn(a);
        Check("auto-task off: the one thing they were given, and no extras", Inside(rack) == 1 && pickUps == 1 && Of(a) == null && Claimed.Count == 0, Scene());

        // A stockpile zone is a fair place to restock from.
        begin();
        a = Hand();
        Zone("yard", new[] { 3, 4 });
        rack = Box("ItmBackpack01", 2, 2, 40, Driver);
        x = LyingAt(Driver, 1, 3, false);
        Wanted2(x);
        Shift(200, a);
        Check("something lying in a haul zone is still fetched for a rack", Hauls.Root(x) == rack, Scene());

        // A rack nobody can walk to.
        begin();
        a = Hand();
        rack = Box("ItmBackpack01", 2, 2, 40, Driver);
        NoWay.Add(40);
        x = LyingAt(Driver, 1, 3, false);
        Wanted2(x);
        n = Shift(200, a);
        Check("no way to the rack: nothing is picked up, and it is not tried over and over", pickUps == 0 && n <= 2 && Hauls.Book.All("").Count <= 1 && Claimed.Count == 0, n + " actions; " + Scene());
        wanted.Clear();
    }

    // ---- rubbish ----

    private const string Gangue = "ItmMiningTrash", Scrap = "ItmScrapTrash";

    /// <summary>A garbage furnace, as Able Spacer's data marks it.</summary>
    private static CondOwner Burner(int w, int h, int tile, params string[] conds)
    {
        CondOwner f = Box("ItmBackpack01", w, h, tile);
        foreach (string c in new[] { Rubbish.Mark, "IsInstalled" }.Concat(conds)) f.mapConds[c] = f.mapConds.Values.First();
        return f;
    }

    /// <summary>The part of the regular look round that is about rubbish; how many jobs for it there are then.</summary>
    private static int LookRound()
    {
        Rubbish.Forget();
        foreach (CondOwner b in Boxes) if (Rubbish.On) Rubbish.Found(b);
        List<Ship> ships = (List<Ship>)Field(null, typeof(Jobs), "Ships");
        ships.Clear(); ships.Add(theShip);
        if (Rubbish.Any) typeof(Jobs).GetMethod("Clear", Any).Invoke(null, new object[] { CrewSim.objInstance.workManager });
        return Waiting.Concat(Claimed).Count(t => t.strInteraction == Actions.Trash);
    }

    private static void Empty(CondOwner box)
    {
        ((TrackingCollection<CondOwner>)box.objContainer.GetType().GetField("aCOs", Any).GetValue(box.objContainer)).Clear();
        string[,] g = box.objContainer.gridLayout.gridID;
        for (int i = 0; i < g.GetLength(0); i++) for (int j = 0; j < g.GetLength(1); j++) g[i, j] = null;
    }

    /// <summary>A fitted gun with a grid of w by h, taking what the game's test of that name passes.</summary>
    private static CondOwner Gun(string takes, int w, int h, int tile)
    {
        CondOwner g = Box("ItmBackpack01", w, h, tile);
        foreach (string c in new[] { "IsShipWeapon", "IsInstalled" }) g.mapConds[c] = g.mapConds.Values.First();
        g.objContainer.ctAllowed = DataHandler.GetCondTrigger(takes);
        g.aInteractions = new List<string> { "Inventory" };
        return g;
    }

    /// <summary>The part of the regular look round that is about guns; the loading jobs there are then.</summary>
    private static List<Task2> GunRound()
    {
        Guns.Forget();
        foreach (CondOwner b in Boxes) if (Guns.Is(b)) Guns.Found(b);
        Guns.Load(CrewSim.objInstance.workManager);
        return Waiting.Concat(Claimed).Where(t => t.strInteraction != null && t.strInteraction.StartsWith(Guns.Reload)).ToList();
    }

    /// <summary>One stack out of a container (the game's own routine for it moves things on screen, which needs the engine).</summary>
    private static void TakeOut(CondOwner box)
    {
        TrackingCollection<CondOwner> held = (TrackingCollection<CondOwner>)box.objContainer.GetType().GetField("aCOs", Any).GetValue(box.objContainer);
        CondOwner stack = held.First(c => c.coStackHead == null);
        held.Remove(stack);
        string[,] g = box.objContainer.gridLayout.gridID;
        for (int x = 0; x < g.GetLength(0); x++) for (int y = 0; y < g.GetLength(1); y++) if (g[x, y] == stack.strID) g[x, y] = null;
    }

    /// <summary>What the game's LOAD job comes to: a stack out of the store and into the gun, and the job is over. What did not fit, or null.</summary>
    private static CondOwner Loaded(CondOwner gun, CondOwner from, string what)
    {
        TakeOut(from);
        CondOwner left = gun.AddCO(Loose(what, 20), false, true, false);
        Waiting.RemoveAll(t => t.strTargetCOID == gun.strID); Claimed.RemoveAll(t => t.strTargetCOID == gun.strID);
        return left;
    }

    private static void Loading()
    {
        const string Shells = "ItmAmmo20mm", Takes = "TIsFitAmmo20mm";
        Console.WriteLine("8d. Guns kept loaded");
        Action begin = () =>
        {
            Aboard();
            ((IDictionary)Field(null, typeof(Jobs), "Wanted")).Clear();
            // The game makes the action for each sort of ammunition from this one, with a list of its own.
            DataHandler.dictLoot = new Dictionary<string, Loot> { { "Blank", new Loot { strName = "Blank" } }, { Guns.Reload + Takes, new Loot { strName = "Blank" } } };
            DataHandler.dictInteractions[Guns.Reload] = new JsonInteraction { strName = Guns.Reload, strTitle = "Reload", strDesc = "[us] [is] going to reload [them].", strDuty = "Haul", bHumanOnly = true };
        };
        Func<CondOwner, string> why = g => Inside(g) + " in the gun, jobs " + string.Join(", ", Waiting.Select(t => t.strName).ToArray());

        begin();
        CondOwner gun = Gun(Takes, 3, 3, 10), rack = Box("ItmBackpack01", 4, 4, 40, Shells);
        for (int i = 0; i < 11; i++) rack.AddCO(Loose(Shells, 20), false, true, false);
        Check("(a rack with eleven stacks of 20 mm)", Inside(rack) == 220, Inside(rack).ToString());
        Check("a gun is offered Keep Stocked, and left alone until it is chosen", GunRound().Count == 0 && gun.aInteractions.Contains(Actions.Keep) && !gun.aInteractions.Contains(Actions.Stop) && !gun.aInteractions.Contains(Actions.Store), why(gun));
        Racks.Keep(null, gun);
        List<Task2> jobs = GunRound();
        Check("chosen on an empty gun: one of the game's own loading jobs, for the ammunition in the rack", jobs.Count == 1 && jobs[0].strInteraction == Guns.Reload + Takes && jobs[0].strDuty == "Haul" && !jobs[0].bManual && Guns.First(jobs[0]), why(gun));
        Check("... still one at the next look, and Stop Stocking offered now", GunRound().Count == 1 && gun.aInteractions.Contains(Actions.Stop) && !gun.aInteractions.Contains(Actions.Store));
        Check("... its name passes the game's own test for a loading job", jobs[0].strName.IndexOf("ACTReloadItem") == 0);
        int trips = 0;
        int over = 0;
        while (GunRound().Count == 1 && trips < 30) { if (Loaded(gun, rack, Shells) != null) over++; trips++; }
        Check("... nine trips and it is full at 180, and there are no more", trips == 9 && over == 0 && Inside(gun) == 180 && Inside(rack) == 40 && Waiting.Count == 0, trips + " trips; " + why(gun));
        Check("nothing goes back from the gun to the rack", !Racks.Marked(gun) && Racks.Types(gun) == null && !Racks.Can(gun));
        TakeOut(gun);
        Check("a stack fired off: a job again", GunRound().Count == 1, why(gun));
        Racks.Stop(null, gun);
        Check("Stop Stocking takes the job off", GunRound().Count == 0 && !gun.aInteractions.Contains(Actions.Stop), why(gun));

        Action<string, Action> none = (what, change) =>
        {
            begin();
            gun = Gun(Takes, 3, 3, 10); rack = Box("ItmBackpack01", 4, 4, 40, Shells);
            rack.AddCO(Loose(Shells, 20), false, true, false);
            Racks.Keep(null, gun);
            bool before = GunRound().Count == 1;
            change();
            Check(what + ": the job goes", before && GunRound().Count == 0, before + "; " + why(gun));
        };
        none("no ammunition left aboard", () => Empty(rack));
        none("only in a locked store", () => rack.mapConds["IsLocked"] = rack.mapConds.Values.First());
        none("only the wrong sort", () => { Empty(rack); rack.AddCO(Loose("ItmAmmo9mm", 5), false, true, false); });
        none("only in another gun", () => { Empty(rack); Gun(Takes, 3, 3, 50).AddCO(Loose(Shells, 20), false, true, false); });
        none("the gun is damaged", () => gun.mapConds["IsDamaged"] = gun.mapConds.Values.First());
        none("KeepGunsLoaded off", () => Plugin.KeepGunsLoaded.Value = false);
        Check("... and the choice is not offered", !gun.aInteractions.Contains(Actions.Keep));
        Plugin.KeepGunsLoaded.Value = true;

        begin();
        gun = Gun(Takes, 3, 3, 10); rack = Box("ItmBackpack01", 4, 4, 40, Shells);
        rack.AddCO(Loose(Shells, 20), false, true, false);
        Waiting.Add(new Task2 { strDuty = "Haul", strInteraction = Guns.Reload + Takes, strName = Guns.Reload + Takes, strTargetCOID = gun.strID });
        Check("a loading job the player painted on a gun not kept loaded is left alone", GunRound().Count == 1 && !Guns.First(Waiting[0]));
        Racks.Keep(null, gun);
        Check("... and kept loaded too, there is still one", GunRound().Count == 1, why(gun));

        begin();
        gun = Gun(Takes, 3, 3, 10);
        LyingAt(Shells, 20, 41, false);
        Racks.Keep(null, gun);
        Check("ammunition lying loose does as well", GunRound().Count == 1, why(gun));
        Task2 taken = Waiting[0];
        Waiting.Clear(); Claimed.Add(taken); taken.SetIA(DataHandler.GetInteraction(taken.strInteraction));
        Deck.Clear();
        Check("somebody is on the way with the last of it: their job is not taken from under them", GunRound().Count == 1 && Claimed.Contains(taken));
    }

    private static void Throwing()
    {
        Console.WriteLine("8c. Rubbish to the garbage furnace");
        IDictionary wanted = (IDictionary)Field(null, typeof(Jobs), "Wanted");
        Action begin = () => { Aboard(); wanted.Clear(); };

        // What is rubbish, in the game's own data.
        List<string> rubbish = new List<string>(), stays = new List<string>();
        foreach (JsonCondOwner j in Cos.Values.Where(c => c.strType == "Item" && (c.aStartingConds ?? new string[0]).Any(m => new[] { "IsTrash", "IsCategoryTrash", "IsIceTrash" }.Contains(m.Split('=')[0]))))
            (Rubbish.Quest(j.strName, j.strName, j.aStartingConds.Select(m => m.Split('=')[0])) ? stays : rubbish).Add(j.strName);
        Check("kinds of rubbish in the game's data; quest items among them are not", new[] { Gangue, Scrap, "ItmIceTrash01", "ItmDocumentMeatPackaging" }.All(rubbish.Contains) && stays.All(q => q.StartsWith("Plot_")) && stays.Count > 0, string.Join(", ", rubbish.ToArray()) + "; stays: " + string.Join(", ", stays.ToArray()));

        begin();
        CondOwner a = Hand(), fire = Burner(3, 3, 40);
        CondOwner x = LyingAt(Gangue, 4, 3, false), y = LyingAt(Scrap, 2, 4, false), tool = LyingAt(Driver, 1, 5, false);
        int jobs = LookRound(), again = LookRound();
        Check("two lots of rubbish and a tool lying about: a job for each lot, once, and none for the tool", jobs == 2 && again == 2 && Waiting.All(t => t.strTargetCOID != tool.strID), jobs + ", then " + again);
        int n = Shift(200, a);
        Check("... both go to the furnace in one trip, every piece", Hauls.Root(x) == fire && Hauls.Root(y) == fire && Inside(fire) == 6 && pickUps == 2 && Clean(a) && Waiting.Count == 0 && On(tool) == 5, n + " actions; in it " + Inside(fire) + "; " + Scene());
        Check("... and that is the end of it: no job, no work", LookRound() == 0 && Shift(20, a) == 0 && Inside(fire) == 6);
        Waiting.Add(Job(x));
        Check("... a haul job left over on what is in there is dropped, not done", !Work(a) && Waiting.Count == 0 && Hauls.Root(x) == fire, Scene());

        // Mining rubbish hauled to the zone first.
        begin();
        a = Hand();
        Zone("yard", new[] { 50, 51 });
        fire = Burner(3, 3, 40);
        x = LyingAt(Gangue, 5, 3);
        Check("with a haul job on it already it is left to that job", LookRound() == 0);
        Shift(200, a);
        Check("... which takes it to the zone", new[] { 50, 51 }.Contains(On(x)) && x.objCOParent == null, Scene());
        jobs = LookRound();
        Shift(200, a);
        Check("... and from the zone it goes to the furnace, once", jobs == 1 && Hauls.Root(x) == fire && pickUps == 2 && LookRound() == 0 && Clean(a), Scene());

        // Which furnace.
        begin();
        a = Hand();
        CondOwner near = Burner(1, 1, 27), far = Burner(2, 2, 11);
        x = LyingAt(Gangue, 1, 3, false);
        LookRound();
        Shift(100, a);
        Check("two furnaces: the nearer", Hauls.Root(x) == near, Scene());
        y = LyingAt(Scrap, 1, 3, false);
        LookRound();
        Shift(100, a);
        Check("... that one full: the other", Hauls.Root(y) == far && Inside(near) == 1, Scene());
        begin();
        a = Hand();
        near = Burner(1, 1, 27); far = Burner(1, 1, 6);
        foreach (int wall in new[] { 14, 15, 16, 26, 28, 38, 39, 40 }) theShip.aTiles[wall].bPassable = false;       // a bulkhead round the first, with no door
        x = LyingAt(Gangue, 1, 3, false);
        LookRound();
        Shift(100, a);
        Check("nearest by walking: one behind a bulkhead does not count as near", Hauls.Root(x) == far, Scene());

        // No furnace that will do.
        Action<string, Action, Func<CondOwner>> none = (name, set, of) =>
        {
            begin();
            CondOwner c = Hand();
            CondOwner f = of();
            CondOwner g = LyingAt(Gangue, 3, 3, false);
            set();
            int said = Said.Count, made = LookRound();
            int did = Shift(50, c);
            Check(name + ": no job, nothing said, nothing moved", made == 0 && did == 0 && Waiting.Count == 0 && Said.Count == said && On(g) == 3 && Hauls.Book.Count == 0, made + " jobs, " + did + " actions; " + Scene());
        };
        none("no furnace aboard", () => { }, () => null);
        none("a damaged furnace", () => { }, () => Burner(3, 3, 40, "IsDamaged"));
        none("one lying loose", () => { }, () => { CondOwner f = Burner(3, 3, 40); f.mapConds.Remove("IsInstalled"); return f; });
        none("somebody else's ship", () => Set(CrewSim.coPlayer, "aMyShips", new HashSet<string>()), () => Burner(3, 3, 40));
        none("TrashToFurnace off", () => Plugin.TrashToFurnace.Value = false, () => Burner(3, 3, 40));
        Plugin.TrashToFurnace.Value = true;
        none("a full furnace", () => { }, () => { CondOwner f = Burner(1, 1, 40); f.AddCO(Loose(Driver), false, true, false); return f; });
        none("no way to the furnace on foot", () => { foreach (int wall in new[] { 28, 39, 41, 52 }) theShip.aTiles[wall].bPassable = false; theShip.aTiles[40].bPassable = false; }, () => Burner(3, 3, 40));
        none("rubbish in a zone that is off limits", () => theShip.aTiles[3].jZone = new JsonZone { strName = "keep out", strRegID = "T", aTiles = new[] { 3 }, aTileConds = new[] { "IsZoneForbid" }, categoryConds = new string[0] }, () => Burner(3, 3, 40));

        // The burn makes room.
        begin();
        a = Hand();
        fire = Burner(1, 1, 40);
        x = LyingAt(Gangue, 15, 3, false); y = LyingAt(Scrap, 3, 4, false);
        LookRound();
        Shift(200, a);
        Check("room for one stack: one goes, the other stays lying", Inside(fire) == (Hauls.Root(x) == fire ? 15 : 3) && Deck.Count == 1 && Waiting.Count == 0 && Clean(a), Scene());
        bool gangueFirst = Hauls.Root(x) == fire;
        Check("... nobody goes round in circles meanwhile", LookRound() == 0 && Shift(50, a) == 0 && pickUps == 1);
        Empty(fire);
        LookRound();
        Shift(200, a);
        Check("... burned: the other goes too", Hauls.Root(gangueFirst ? y : x) == fire && pickUps == 2 && Clean(a), Scene());

        // It fills up on the way.
        begin();
        a = Hand();
        fire = Burner(1, 1, 40);
        x = LyingAt(Gangue, 2, 3, false);
        LookRound();
        Work(a);
        Turn(a);
        fire.AddCO(Loose(Driver), false, true, false);
        n = Shift(200, a);
        Check("the furnace is full on arrival: it is set down, once, and left alone a while", x.objCOParent == null && Deck.Contains(x) && pickUps == 1 && Clean(a) && n < 10 && LookRound() == 0, n + " actions; " + Scene());
        begin();
        a = Hand();
        fire = Burner(3, 3, 40);
        x = LyingAt(Gangue, 2, 3, false);
        LookRound();
        Work(a);
        Turn(a);
        fire.mapConds["IsDamaged"] = fire.mapConds.Values.First();
        Shift(200, a);
        Check("it is damaged on the way: nothing is put in", Inside(fire) == 0 && Deck.Contains(x) && Clean(a), Scene());

        // What must not go in.
        begin();
        a = Hand();
        fire = Burner(3, 3, 40);
        CondOwner clue = LyingAt("Plot_Whodunnit_VictimDNA", 1, 3, false), mixed = LyingAt(Gangue, 3, 4, false);
        mixed.StackAsList.First(u => u != mixed).mapConds["IsPlotSomething"] = mixed.mapConds.Values.First();
        CondOwner carried = Loose(Gangue, 2);
        a.compSlots.GetSlot("heldR").aCOs[0] = null;
        a.AddCO(carried, false, true, true);
        Check("a quest item, a stack with one in it, and what somebody is carrying: no jobs", LookRound() == 0, Scene());

        // Kept Stocked: a list comes before rubbish.
        begin();
        a = Hand();
        fire = Burner(3, 3, 27);
        CondOwner rack = Box("ItmBackpack01", 2, 2, 40, Gangue);
        x = LyingAt(Gangue, 2, 3, false);
        Check("gangue a container is kept stocked with is not rubbish", LookRound() == 0 && Wanted2(x) != null);
        Shift(200, a);
        Check("... and goes to that container", Hauls.Root(x) == rack && Inside(fire) == 0, Scene());

        // The furnace is nobody's store.
        begin();
        fire = Burner(3, 3, 40);
        fire.aInteractions = new List<string> { "Inventory" };
        fire.mapConds["IsStorageFurniture"] = fire.mapConds.Values.First();
        fire.mapGUIPropMaps["Quartermaster"] = new Dictionary<string, string> { { "strTypes", Driver }, { "strNames", Driver } };
        Check("a furnace cannot be kept stocked, even with a list on it from an older version", !Racks.Can(fire) && Racks.Types(fire) == null && !Racks.Marked(fire) && !Racks.Takes(fire, Loose(Driver)) && Racks.Takes(fire, Loose(Gangue)));

        // By hand, and saves.
        begin();
        a = Hand();
        a.mapConds["IsAIManual"] = a.mapConds["IsHuman"];
        fire = Burner(3, 3, 40);
        for (int i = 3; i < 6; i++) LyingAt(Gangue, 15, i, false);
        LookRound();
        Check("auto-task off: nobody takes the jobs", Shift(50, a) == 0 && pickUps == 0 && Waiting.Count == 3);
        Work(a, true, true);
        for (int i = 0; i < 3; i++) Turn(a);
        Check("... told to: the one thing, and no extras", Inside(fire) == 15 && pickUps == 1 && Of(a) == null && Claimed.Count == 0, Scene());

        begin();
        a = Hand();
        Firm(a);
        fire = Burner(3, 3, 40);
        x = LyingAt(Gangue, 2, 3, false); y = LyingAt(Scrap, 1, 60, false);
        LookRound();
        Work(a);
        Turn(a);
        Check("(half way, one lot in hand)", Hauls.Root(x) == a || Hauls.Root(y) == a, Scene());
        SaveAndLoad(a);
        LookRound();
        Shift(200, a);
        LookRound();
        Shift(200, a);
        Check("saved and loaded half way: both still end in the furnace, picked up once each", Hauls.Root(x) == fire && Hauls.Root(y) == fire && pickUps == 2 && Waiting.Count == 0 && Clean(a), Scene());

        // Two of them at it, more than one trip each.
        begin();
        a = Hand();
        CondOwner b = Hand(0, 1);
        fire = Burner(3, 3, 40);
        List<CondOwner> lots = new[] { 3, 5, 7, 9, 28, 30, 50, 55 }.Select(i => LyingAt(i % 2 == 0 ? Scrap : Gangue, i % 2 == 0 ? 3 : 15, i, false)).ToList();
        int round = 0;
        while (round++ < 6) { LookRound(); Shift(300, a, b); }
        Check("eight lots, two haulers: everything goes in, each picked up once", lots.All(l => Hauls.Root(l) == fire) && pickUps == 8 && Clean(a, b) && Waiting.Count == 0, Scene());

        Plugin.Reserve.Value = false;
        begin();
        Plugin.Reserve.Value = false;
        a = Hand();
        fire = Burner(3, 3, 40);
        x = LyingAt(Gangue, 4, 3, false);
        LookRound();
        Shift(200, a);
        Check("with Reserve off it still goes, once", Hauls.Root(x) == fire && pickUps == 1 && LookRound() == 0, Scene());
        Plugin.Reserve.Value = true;
        wanted.Clear();
        CrewSim.coPlayer = null;
    }

    // ---- mined ore ----

    private static CondOwner Miner(out CondOwner ore)
    {
        Aboard();
        CondOwner a = Hand();
        ore = Loose(Hyd, 3);
        foreach (CondOwner u in ore.StackAsList) { Item it = Alive<Item>(); it.nWidthInTiles = it.nHeightInTiles = 1; Set(u, "_itemComponentReference", it); }
        a.AddCO(ore, false, true, true);
        CrewSim.coPlayer = Owner(a);
        return a;
    }

    private static string Off(CondOwner a, CondOwner ore)
    {
        CondOwner head = ore.coStackHead ?? ore;
        return Hauls.Unload(a, new List<Mined.Pile> { new Mined.Pile { Head = head, Units = head.StackAsList.Select(u => u.strID).ToList(), Whole = true } }, "full", () => { });
    }

    private static void MinersOre()
    {
        Console.WriteLine("8b. Reserve: mined ore");
        CondOwner ore, a = Miner(out ore), other = Hand(0, 1);
        Zone("yard", new[] { 50, 51 });
        CondOwner sil = LyingAt(Sil, 1, 3);
        Work(other);
        string bad = Off(a, ore);
        Check("their spot is not the one a haul on its way is going to", bad == null && Of(a).Loads[0].To.Index != Of(other).Loads[0].To.Index && Hauls.Book.Count == 2, bad);
        Shift(100, a, other);
        Check("... and both get there", On(ore) != On(sil) && new[] { 50, 51 }.Contains(On(ore)) && new[] { 50, 51 }.Contains(On(sil)) && Clean(a, other), Scene());

        a = Miner(out ore);
        Zone("yard", new[] { 50 });
        Off(a, ore);
        LyingAt(Sil, 1, 50, false);
        int n = Shift(100, a);
        Check("no room left on arrival: they keep it, say so, and it is not set down anywhere", Said.Any(m => m.Contains("the haul zone has no room for it")) && Hauls.Root(ore) == a && Drops.Count == 1 && Clean(a) && n < 6, n + " actions; " + Scene());
        Check("... and with nowhere to go they are not sent at all", Off(a, ore) != null && a.aQueue.Count == 0 && Clean(a));

        a = Miner(out ore);
        Zone("yard", new[] { 50 });
        Zone("hold", new[] { 60 });
        Off(a, ore);
        LyingAt(Sil, 1, Of(a).Loads[0].To.Index, false);
        Shift(100, a);
        Check("... or another zone has room", new[] { 50, 60 }.Contains(On(ore)) && ore.objCOParent == null && Clean(a), Scene());
        CrewSim.coPlayer = null;
    }

    // ---- saves ----

    private static CondOwner HalfWay(bool manual = false)
    {
        Aboard();
        CondOwner a = Hand();
        if (manual) a.mapConds["IsAIManual"] = a.mapConds["IsHuman"];
        Zone("yard", new[] { 50, 51, 52 });
        LyingAt(Hyd, 2, 3);
        LyingAt(Sil, 1, 5);
        Work(a, true, manual);
        Turn(a);
        Firm(a);
        return a;
    }

    private static void Firm(params CondOwner[] crew)
    {
        CrewSim.coPlayer = Owner(crew[0]);
        JsonCompany firm = (JsonCompany)FormatterServices.GetUninitializedObject(typeof(JsonCompany));
        firm.mapRoster = crew.ToDictionary(c => c.strID, c => (JsonCompanyRules)null);
        Set(crew[0], "objCompany", firm);
    }

    /// <summary>What a save keeps: claimed jobs are lost; the notes go through the game's own way of writing them.</summary>
    private static void SaveAndLoad(params CondOwner[] crew)
    {
        Claimed.Clear();
        foreach (CondOwner a in crew)
        {
            foreach (string k in a.mapGUIPropMaps.Keys.ToList())
                a.mapGUIPropMaps[k] = DataHandler.ConvertStringArrayToDict(DataHandler.ConvertDictToStringArray(a.mapGUIPropMaps[k]));
            List<Interaction> was = a.aQueue;
            a.aQueue = was.Select(ia => Act(ia.strName, a, ia.objThem)).ToList();
        }
        AccessTools.Method(typeof(Plugin), "Loaded").Invoke(null, null);
    }

    private static void Saves()
    {
        Console.WriteLine("9. Reserve: saves");
        CondOwner a = HalfWay();
        CondOwner carried = Of(a).Loads[0].Item, not = Of(a).Loads[1].Item;
        Check("a trip under way leaves a note on its hauler", a.mapGUIPropMaps.ContainsKey("QmTrip"));
        SaveAndLoad(a);
        Check("loaded: what was not picked up is a plain haul job again, and what is carried has its own", Waiting.Count == 2 && Waiting.All(t => t.strInteraction == "ACTHaulItem") && Waiting.Any(t => t.strTargetCOID == not.strID) && Of(a) != null, Scene());
        Shift(100, a);
        Check("... and all of it is put away", new[] { 50, 51, 52 }.Contains(On(carried)) && new[] { 50, 51, 52 }.Contains(On(not)) && carried.StackCount == 2 && pickUps == 2 && Waiting.Count == 0 && Clean(a), Scene());

        a = HalfWay();
        carried = Of(a).Loads[0].Item;
        a.AICancelAll();
        foreach (Interaction ia in a.aQueue.ToList()) a.ClearInteraction(ia);
        Hauls.Pulse();
        a.aQueue.Add(Act("Sleep", a, a));
        SaveAndLoad(a);
        Check("saved while something else has them busy: that is not cancelled", a.aQueue.Count == 1 && !a.aQueue[0].bCancel && Of(a) != null);
        a.aQueue.Clear();
        Shift(100, a);
        Check("... and the load goes on afterwards", new[] { 50, 51, 52 }.Contains(On(carried)) && Clean(a), Scene());

        a = HalfWay();
        carried = Of(a).Loads[0].Item;
        foreach (int tile in new[] { 50, 51, 52 }) LyingAt(Ore3, 1, tile, false);
        while (Of(a).Replans == 0) Turn(a);
        SaveAndLoad(a);
        Check("saved just after a re-plan: the steps in the saved queue are taken off, not left to put it down wherever", a.aQueue.Count > 0 && a.aQueue.All(i => i.bCancel), Scene());

        a = HalfWay();
        carried = Of(a).Loads[0].Item;
        Interaction talk = Act("Talk", a, a);
        a.aQueue.Insert(0, talk);
        a.aQueue.Add(Act("Walk", a, theShip.aTiles[7].coProps));
        SaveAndLoad(a);
        Check("something of their own in the queue is left there, first or last; the trip's steps are not", a.aQueue.Count == 7 && a.aQueue.Count(i => !i.bCancel) == 2 && !a.aQueue[0].bCancel && !a.aQueue[6].bCancel,
            string.Join(", ", a.aQueue.Select(i => i.strName + (i.bCancel ? " off" : "")).ToArray()));

        a = HalfWay();
        not = Of(a).Loads[1].Item;
        DataHandler.mapCOs.Remove(not.strID);
        DataHandler.dictCOSaves = new Dictionary<string, JsonCondOwnerSave> { { not.strID, null } };
        SaveAndLoad(a);
        Check("what was not picked up is on a ship that is not there yet: its haul job waits for it", Waiting.Any(t => t.strTargetCOID == not.strID && t.strInteraction == "ACTHaulItem"), Scene());
        DataHandler.mapCOs[not.strID] = not;
        DataHandler.dictCOSaves = null;
        Shift(100, a);
        Check("... and is done once it is", new[] { 50, 51, 52 }.Contains(On(not)) && Waiting.Count == 0 && Clean(a), Scene());

        a = HalfWay(true);
        carried = Of(a).Loads[0].Item;
        SaveAndLoad(a);
        Shift(20, a);
        Check("one given by hand, with auto-task off, is finished and no more", new[] { 50, 51, 52 }.Contains(On(carried)) && pickUps == 1 && Clean(a), Scene());

        a = HalfWay();
        a.mapGUIPropMaps.Clear();                       // as a save from 0.5.6 has it
        SaveAndLoad(a);
        Check("a save from 0.5.6 has no note and starts nothing", Of(a) == null && Hauls.Book.Count == 0 && a.aQueue.All(i => !i.bCancel));

        a = HalfWay();
        foreach (Hauls.Load l in Of(a).Loads) foreach (string id in l.Units) DataHandler.mapCOs.Remove(id);
        SaveAndLoad(a);
        Check("a note for things that no longer exist is dropped", Of(a) == null && Waiting.Count == 0 && !a.mapGUIPropMaps.ContainsKey("QmTrip"));

        a = HalfWay();
        Plugin.Reserve.Value = false;
        SaveAndLoad(a);
        Check("loaded with Reserve off: nothing is taken up", Of(a) == null && !a.mapGUIPropMaps.ContainsKey("QmTrip"));
        CrewSim.coPlayer = null;
    }

    /// <summary>
    /// Ships made up at random, three crew, everything going wrong: spots taken, walks that fail, orders, knock-outs, auto-task
    /// off and on, zones and racks taken away. Whatever happens, nothing is lost, dropped twice in a row or carried in circles,
    /// and once things calm down no room is kept and no job is held for anybody.
    /// </summary>
    private static void Anyhow()
    {
        Console.WriteLine("11. Reserve: at random");
        string[] kinds = { Hyd, Sil, Ore, Ore3, Driver };
        IDictionary wanted = (IDictionary)Field(null, typeof(Jobs), "Wanted");
        HashSet<string> errors = (HashSet<string>)Field(null, typeof(Plugin), "Reported");       // what a hook caught
        string wrong = null;
        int runs = 0, all = 0, most = 0, ends = 0, left = 0, from = 1, to2 = 400, off = 0, down = 0, gave = 0, saves = 0, told = 0, tired = 0;
        // To look into one: QM_SEEDS=57-57 QM_TRACE=/some/folder, then tools/haul-trace.py on the file it leaves there.
        string range = Environment.GetEnvironmentVariable("QM_SEEDS"), trace = Environment.GetEnvironmentVariable("QM_TRACE");
        if (range != null) { from = int.Parse(range.Split('-')[0]); to2 = int.Parse(range.Split('-')[1]); }
        if (trace != null) AccessTools.Property(typeof(BepInEx.Paths), "BepInExRootPath").GetSetMethod(true).Invoke(null, new object[] { trace });
        Plugin.Trace.Value = trace != null ? HaulTrace.Steps : HaulTrace.Trips;
        for (int seed = from; seed <= to2 && wrong == null; seed++, runs++)
        {
            System.Random rnd = new System.Random(seed);
            DataHandler.mapCOs.Clear();
            Aboard();
            wanted.Clear();
            errors.Clear();
            int before = saves, had = 0, asked = told;
            List<CondOwner> crew = new List<CondOwner> { Hand(0, 0), Hand(0, 1, 2), Hand(0, 2, 0) };
            Firm(crew.ToArray());
            List<int> tiles = Enumerable.Range(24, 48).OrderBy(q => rnd.Next()).ToList();
            int zoned = 0;
            for (int z = rnd.Next(1, 4); z > 0; z--)
            {
                int size = rnd.Next(1, 6);
                Zone("z" + z, tiles.Skip(zoned).Take(size).ToArray(), rnd.Next(3) == 0 ? new[] { "IsNothingLikeIt" } : new string[0]);
                zoned += size;
            }
            for (int b = rnd.Next(0, 3); b > 0; b--) Box("ItmBackpack01", rnd.Next(1, 3), rnd.Next(1, 3), tiles[rnd.Next(2) == 0 ? rnd.Next(zoned) : zoned++], rnd.Next(2) == 0 ? kinds[rnd.Next(kinds.Length)] : null);
            List<CondOwner> things = new List<CondOwner>();
            foreach (int at in Enumerable.Range(3, 21).OrderBy(q => rnd.Next()).Take(rnd.Next(2, 12)))
            {
                string kind = kinds[rnd.Next(kinds.Length)];
                int count = rnd.Next(1, 4);
                CondOwner x = LyingAt(kind, kind == Driver ? 1 : count, at, false);     // tools do not stack
                things.AddRange(x.StackAsList);
                if (Wanted2(x) == null) Waiting.Add(Job(x));
            }
            things = things.Distinct().ToList();
            Dictionary<CondOwner, int> jinx = crew.ToDictionary(c => c, c => 0);
            foreach (CondOwner c in crew) c.mapConds["IsPlayer"] = c.mapConds["IsHuman"];
            Func<string> state = () => "seed " + seed + ": " + Scene() + "; room kept: " + string.Join(", ", Hauls.Book.All("").Concat(crew.Where(c => Of(c) != null).SelectMany(c => Hauls.Book.All(Of(c).Id))).Select(c => c.Key).ToArray());
            try
            {
                had = zones.Count;
                int bad = rnd.Next(0, 90);
                for (int step = 0; step < 150; step++)
                {
                    foreach (CondOwner c in crew)
                    {
                        if (c.aQueue.Count == 0) Work(c, rnd.Next(4) != 0);
                        if (jinx[c]-- > 0 && c.aQueue.Count > 0 && c.aQueue[0].strName == "Walk") c.AICancelAll();
                        Turn(c);
                    }
                    if (step >= 90 || rnd.Next(100) >= bad) continue;
                    CondOwner who = crew[rnd.Next(crew.Count)];
                    switch (rnd.Next(13))
                    {
                        case 0: who.AICancelAll(); break;
                        case 1: who.mapConds["Unconscious"] = who.mapConds["IsHuman"]; who.AICancelAll(); break;
                        case 2: who.mapConds.Remove("Unconscious"); break;
                        case 3: who.mapConds["IsAIManual"] = who.mapConds["IsHuman"]; break;
                        case 4: who.mapConds.Remove("IsAIManual"); break;
                        case 5:
                            for (int q = rnd.Next(1, 12); q > 0; q--) { Barred.Add(tiles[rnd.Next(tiles.Count)]); NoWay.Add(tiles[rnd.Next(tiles.Count)]); }
                            break;
                        case 6:
                            int to = tiles[rnd.Next(Math.Max(1, zoned))];
                            if (Free(to, null)) LyingAt(kinds[rnd.Next(kinds.Length)], 1, to, false);
                            break;
                        case 7:
                            if (zones.Count > 1) { foreach (int q in zones[0].aTiles) theShip.aTiles[q].jZone = null; zones.RemoveAt(0); }
                            break;
                        case 8:
                            StarSystem.fEpoch += 700; clock += 100;
                            break;
                        case 9:
                            // The restocking jobs are dropped by the game, their action not being there yet, and made again (Jobs.Look).
                            List<CondOwner> fetch = Waiting.Where(t => t.strInteraction == Actions.Fetch).Select(t => DataHandler.mapCOs[t.strTargetCOID]).ToList();
                            Waiting.RemoveAll(t => t.strInteraction == Actions.Fetch);
                            SaveAndLoad(crew.ToArray());
                            foreach (CondOwner x in fetch) Wanted2(x);
                            saves++;
                            break;
                        case 10:
                            List<Task2> hauls = Waiting.Concat(Claimed).Where(t => t.strInteraction == "ACTHaulItem" && Deck.Contains(DataHandler.mapCOs[t.strTargetCOID])).ToList();
                            if (hauls.Count == 0 || who.mapConds.ContainsKey("Unconscious")) break;
                            CrewSim.objInstance.workManager.ResumeTask(who, hauls[rnd.Next(hauls.Count)].strTargetCOID);
                            told++;
                            break;
                        case 11:
                            if (Deck.Count == 0) break;
                            CondOwner on = Deck[rnd.Next(Deck.Count)];
                            AccessTools.Method(typeof(CrewSim), "PaintOrder").Invoke(CrewSim.objInstance, new object[] { new Vector2(on.tf.position.x, on.tf.position.y), new JsonInstallable { strName = "Haul" } });
                            told++;
                            break;
                        case 12: jinx[who] = rnd.Next(5, 60); break;
                    }
                }
                foreach (CondOwner c in crew) { c.mapConds.Remove("Unconscious"); c.mapConds.Remove("IsAIManual"); }
                all += Shift(3000, crew.ToArray());
                foreach (CondOwner c in crew) for (int i = 0; i < 80; i++) { frame++; clock += 1.1f; StarSystem.fEpoch += 10; Hauls.Pulse(); }
                all += Shift(3000, crew.ToArray());
            }
            catch (Exception e) { wrong = state() + " " + e; break; }
            if (errors.Count > 0) wrong = "seed " + seed + ": " + errors.First() + ": " + Said.FirstOrDefault(m => m.StartsWith(errors.First()));
            else if (Hauls.Book.All("").Count > Waiting.Count(t => t.strInteraction == Actions.Fetch)) wrong = "room kept for no job, " + state();
            else if (Hauls.Book.Count > Hauls.Book.All("").Count || Claimed.Count > 0) wrong = "not all let go, " + state();
            else if (crew.Any(c => c.mapGUIPropMaps.ContainsKey("QmTrip") != (Of(c) != null))) wrong = "note, " + state();
            else if (Waiting.GroupBy(t => t.strTargetCOID + t.strInteraction).Any(g => g.Count() > 1)) wrong = "a job twice, " + state();
            else if (zones.Count == had && Deck.Any(d => things.Contains(d) && !wanted.Contains(d.strCODef) && !FinishedHauls.Home(crew[0], d) && !d.StackAsList.Any(u => Waiting.Any(t => t.strTargetCOID == u.strID)))) wrong = "lying outside with no job, " + state();
            else if (Boxes.Any(b => b.objContainer.ContainedCOs.Any(u => Deck.Contains(u) || crew.Any(c => c.GetCOsSafe(true).Contains(u))))) wrong = "in two places, " + state();
            else if (things.Any(u => { CondOwner root = Held(u); return !crew.Contains(root) && !Boxes.Contains(root) && !Deck.Contains(root); })) wrong = "lost, " + state();
            int loads = saves - before, top = Picked.Values.DefaultIfEmpty(0).Max();
            most = Math.Max(most, top);
            if (wrong == null && top > 6 * (1 + loads) + told - asked) wrong = "one thing picked up " + top + " times, " + state();
            off += Said.Count(m => m.Contains("still carried; put away when"));
            down += Said.Count(m => m.Contains("put down outside a zone"));
            gave += Said.Count(m => m.Contains("gives up on a place"));
            tired += Said.Count(m => m.Contains("broken off each of the 3 times"));
            left += things.Count(u => crew.Contains(Held(u)));
            ends += things.Count(u => !crew.Contains(Held(u)));
        }
        wanted.Clear();
        CrewSim.coPlayer = null;
        HaulLog.Flush();
        Plugin.Trace.Value = HaulTrace.Off;
        Check("four hundred ships at random", wrong == null, wrong ?? runs + " runs, " + ends + " things put away or left lying, " + left + " still carried at the end; " + all + " actions after things calmed down; "
            + off + " trips broken off, " + tired + " left alone after three goes, " + gave + " times given up, " + told + " orders and paintings, " + saves + " saves loaded, " + down + " trips with something set down outside; one thing picked up at most " + most + " times");
    }

    private static void Off2()
    {
        Console.WriteLine("10. Reserve off: as 0.5.6");
        Aboard();
        Plugin.Reserve.Value = false;
        CondOwner a = Hand();
        Zone("yard", new[] { 50, 51, 52 });
        CondOwner x = LyingAt(Hyd, 2, 3), y = LyingAt(Sil, 1, 5);
        Work(a);
        Check("a trip keeps no room and leaves no note", Of(a) != null && !Of(a).Reserve && Hauls.Book.Count == 0 && a.mapGUIPropMaps.Count == 0);
        Hauls.Book.Take(new Claim { Trip = "x", Item = "x", Reg = "T", Tile = 50, Cells = new List<int> { 50 }, Thing = new Thing { Def = Ore3, Count = 1 } });
        Task2 job = Job(x);
        Check("the game's own look for a spot is as it was", job.AssignHaulZone(a, x) != null && job.nTile == 50);
        Hauls.Book.Clear();
        Shift(100, a);
        Check("... and the trip is carried out", new[] { 50, 51, 52 }.Contains(On(x)) && new[] { 50, 51, 52 }.Contains(On(y)) && Waiting.Count == 0 && Of(a) == null, Scene());

        Aboard();
        Plugin.Reserve.Value = false;
        a = Hand();
        CondOwner rack = Box("ItmBackpack01", 2, 1, 40, Driver);
        List<CondOwner> tools = Enumerable.Range(3, 4).Select(i => LyingAt(Driver, 1, i, false)).ToList();
        int jobs = tools.Count(t => Wanted2(t) != null);
        int n = Shift(100, a);
        Check("restocking the old way still counts what is on its way, and fills the rack", jobs == 2 && Inside(rack) == 2 && Hauls.Book.Count == 0 && Of(a) == null, n + " actions; " + Scene());
        ((IDictionary)Field(null, typeof(Jobs), "Wanted")).Clear();
        Plugin.Reserve.Value = true;
    }
}
