using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace AbleSpacer
{
    /// <summary>
    /// What is the player's, and who works for them. Two faults come from the game never asking:
    ///
    /// Repairs in storage (StorageRepair, ours) open the game's repair tests to things in containers for everybody. Station
    /// staff do upkeep on their own station (CondOwner.ProcessAutoTasks, on any ship the person owns), so they set about the
    /// broken goods inside its kiosks. Those jobs are now listed for the player's own crew on the player's own ships only, and
    /// never for a trader's stock. Deliveries already listed for such goods are struck off (Clear).
    ///
    /// Stock: anyone at work looks for a tool on every docked ship (Interaction.ValidateGiveUseRemoveContracts), the
    /// player's included, and walks off with it. And when their repair lacks a part, the game lists its delivery
    /// (Interaction.QueueMissingInputDeliveries) on the one list of jobs there is, which only the player's crew work from
    /// (WorkManager.CanClaim): so the player's parts are carried off to mend somebody else's station. With
    /// Upkeep/StrangersBringTheirOwn neither happens for work that is not on one of the player's ships. What is taken from a
    /// person (robbery, shakedowns, trade) goes another way and is left alone; so are guests' food and drink.
    /// </summary>
    internal static class Strangers
    {
        /// <summary>
        /// One of the player's own: the character, someone in the company, or a robot that owns a ship with them. Owning a ship
        /// together is not enough for a person: whoever had a derelict before may still count as its owner.
        /// </summary>
        internal static bool Crew(CondOwner co)
        {
            CondOwner player = CrewSim.coPlayer;
            if (co == null || player == null) return false;
            if (co == player || (co.Company != null && co.Company == player.Company)) return true;
            if (!co.HasCond("IsRobot")) return false;
            foreach (string id in player.GetShipsOwned()) if (co.OwnsShip(id)) return true;
            return false;
        }

        /// <summary>On a ship the player owns. A thing in a container is where the container is.</summary>
        internal static bool Aboard(CondOwner co)
        {
            if (co == null || CrewSim.coPlayer == null) return false;
            Ship ship = co.ship;
            if (ship == null) { CondOwner root = co.RootParent(); ship = root != null ? root.ship : null; }
            return ship != null && CrewSim.coPlayer.OwnsShip(ship.strRegID);
        }

        /// <summary>In a kiosk, or with anyone else who trades.</summary>
        private static bool Stock(CondOwner co)
        {
            for (CondOwner c = co.objCOParent; c != null; c = c.objCOParent) if (c.HasCond("IsTraderNPC") || c.HasCond("IsKiosk")) return true;
            return false;
        }

        /// <summary>Kept in something that is not the player's, or is for sale: no repair there is any business of the crew's.</summary>
        internal static bool NotOurStorage(CondOwner item) { return item != null && item.HasCond("IsInContainer") && (!Aboard(item) || Stock(item)); }

        /// <summary>Whether this person may be given a repair or restore job on this thing, as far as storage goes.</summary>
        internal static bool MayMend(CondOwner who, CondOwner item)
        {
            return !Plugin.RepairInStorage.Value || item == null || !item.HasCond("IsInContainer") || (Crew(who) && !NotOurStorage(item));
        }

        /// <summary>Somebody else's hand at work that is not on the player's ship.</summary>
        internal static bool Outside(CondOwner who, CondOwner work)
        {
            return Plugin.StrangersBringTheirOwn.Value && CrewSim.coPlayer != null && who != null && !Crew(who) && !Aboard(work);
        }

        // ---- deliveries listed before this was put right ----
        private const string Deliver = "ACTFeedItem";
        private const float Every = 10f;
        private static float next;

        internal static void Loaded() { next = 0f; }

        internal static void Tick()
        {
            if (Time.unscaledTime < next || CrewSim.objInstance == null || CrewSim.objInstance.workManager == null || CrewSim.coPlayer == null) return;
            next = Time.unscaledTime + Every;
            int gone = Clear(CrewSim.objInstance.workManager);
            if (gone > 0) Plugin.Log.LogInfo("Struck off " + gone + " delivery job(s) for broken goods in somebody else's storage, such as a kiosk's stock.");
        }

        /// <summary>Takes deliveries to things in other people's storage off the crew's hands and off the list. How many were listed.</summary>
        internal static int Clear(WorkManager work)
        {
            if (CrewSim.coPlayer.Company != null)
                foreach (CondOwner crew in CrewSim.coPlayer.Company.GetCrewMembers())
                {
                    if (crew == null || crew.aQueue == null) continue;
                    foreach (Interaction ia in new List<Interaction>(crew.aQueue))
                    {
                        if (ia == null || ia.strName == null || !ia.strName.StartsWith(Deliver, StringComparison.Ordinal) || !NotOurStorage(ia.objThem)) continue;
                        // The part they were about to fetch for it, first: that step takes the delivery with it.
                        string key = ia.strName + ia.objThem.strID;
                        Interaction fetch = crew.aQueue.Find(q => q != null && q.aDependents != null && q.aDependents.Contains(key));
                        if (fetch != null) crew.ClearInteraction(fetch);
                        if (crew.aQueue.Contains(ia)) crew.ClearInteraction(ia);
                    }
                }
            int gone = 0;
            foreach (Task2 task in work.GetAllTasks())
            {
                CondOwner to;
                if (task == null || task.strInteraction == null || task.strTargetCOID == null || !task.strInteraction.StartsWith(Deliver, StringComparison.Ordinal)) continue;
                if (!DataHandler.mapCOs.TryGetValue(task.strTargetCOID, out to) || !NotOurStorage(to)) continue;
                work.RemoveTask(task);
                gone++;
            }
            return gone;
        }

        // ---- tools ----
        /// <summary>The stranger whose tools are being looked for just now.</summary>
        internal static CondOwner Looking;

        /// <summary>Takes what lies on the player's ships out of what a stranger may use. What they already hold stays.</summary>
        internal static void Withhold(CondOwner who, List<CondOwner> found)
        {
            found.RemoveAll(c => c != null && c != who && !c.IsInside(who) && Aboard(c));
        }

        /// <summary>
        /// Whether a stranger's job still lacks parts, by the game's own count. It then waits, as it does when there are none to be
        /// had: with no delivery listed for the player's crew.
        /// </summary>
        internal static bool Lacks(string inputs, CondOwner on)
        {
            if (inputs == null || on == null || Count == null) return false;
            List<CondTrigger> parts = DataHandler.GetLoot(inputs).GetCTLoot(null);
            Count.Invoke(null, new object[] { on, parts });
            return parts.Count > 0;
        }

        private static readonly System.Reflection.MethodInfo Count = AccessTools.Method(typeof(Interaction), "CountStoredInputs");
        internal static System.Collections.IEnumerator Nothing() { yield break; }
    }

    [HarmonyPatch(typeof(CondOwner), "InsertUndamage")]
    internal static class MendOwnStorage
    {
        private static bool Prefix(CondOwner __instance, CondOwner co)
        {
            try { return Strangers.MayMend(__instance, co); }
            catch (Exception e) { Plugin.Once("Checking whose storage a repair is in failed", e); return true; }
        }
    }

    [HarmonyPatch(typeof(Interaction), "ValidateGiveUseRemoveContracts")]
    internal static class StrangersTools
    {
        private static void Prefix(CondOwner objUs, CondOwner objThem)
        {
            Strangers.Looking = null;
            try { if (Strangers.Outside(objUs, objThem)) Strangers.Looking = objUs; }
            catch (Exception e) { Plugin.Once("Checking who is looking for a tool failed", e); }
        }

        private static void Finalizer() { Strangers.Looking = null; }
    }

    [HarmonyPatch(typeof(Interaction), "CheckItemsAvailableSync")]
    internal static class StrangersToolsFound
    {
        private static void Prefix(List<CondOwner> aCOsAvail)
        {
            if (Strangers.Looking == null || aCOsAvail == null) return;
            try { Strangers.Withhold(Strangers.Looking, aCOsAvail); }
            catch (Exception e) { Plugin.Once("Keeping a stranger from the ship's tools failed", e); }
        }
    }

    [HarmonyPatch(typeof(Interaction), "ValidateRequiredInputsSync")]
    internal static class StrangersParts
    {
        private static bool Prefix(Interaction __instance, CondOwner objUs, CondOwner objThem, bool bFetchItems, ref bool __result)
        {
            try
            {
                if (!bFetchItems || !Strangers.Outside(objUs, objThem) || !Strangers.Lacks(__instance.strLootItmInputs, objThem)) return true;
                __result = false;
                return false;
            }
            catch (Exception e) { Plugin.Once("Keeping a stranger's deliveries off the job list failed", e); return true; }
        }
    }

    [HarmonyPatch(typeof(Interaction), "ValidateRequiredInputsDeferred")]
    internal static class StrangersPartsDeferred
    {
        private static bool Prefix(Interaction __instance, IteratorResult<bool> result, CondOwner objUs, CondOwner objThem, bool bFetchItems, ref System.Collections.IEnumerator __result)
        {
            try
            {
                if (!bFetchItems || !Strangers.Outside(objUs, objThem) || !Strangers.Lacks(__instance.strLootItmInputs, objThem)) return true;
                result.Value = false;
                __result = Strangers.Nothing();
                return false;
            }
            catch (Exception e) { Plugin.Once("Keeping a stranger's deliveries off the job list failed", e); return true; }
        }
    }
}
