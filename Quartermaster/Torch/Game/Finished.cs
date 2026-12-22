using System;
using System.Collections.Generic;
using HarmonyLib;
using Quartermaster.Model;
using UnityEngine;
using Work = global::WorkManager;

namespace Quartermaster
{
    /// <summary>
    /// Stock fault (Hauling/DropFinished). A haul job goes when the thing it names is picked up. The pieces of a stack can
    /// each have a job, and the stack is carried whole on one of them: the others stay on the list, naming pieces that now
    /// lie in the haul zone. The game never asks whether a thing is home already. It looks for a stack in the zone with room
    /// for it, and if that one cannot be walked to the job fails, red and with no reason given, for ever. Here such a job is
    /// taken off the list when somebody's look for work comes to it.
    /// </summary>
    [HarmonyPatch(typeof(Work), "PrepareTaskCandidate")]
    internal static class FinishedHauls
    {
        private static int dropped;
        private static float since = -1f;

        // First, so that no other check on the job (a suit for it, say) turns it away and leaves it on the list.
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Work __instance, CondOwner co, Task2 task, ref Ostranauts.WorkManager.Models.TaskCandidate __result)
        {
            try
            {
                if (!Plugin.DropFinished.Value || !Plugin.Enabled.Value || !Home(co, task) || task.bManual) return true;
                __instance.RemoveTask(task);        // the look runs over a copy of the list, and passes over a job with no candidate
                dropped++;
                if (since < 0f || Time.unscaledTime - since > 60f)
                {
                    Plugin.Log.LogInfo("Haul jobs taken off the list, their things already lying in a haul zone that takes them: " + dropped + " since the last such line. Now: " + task.strName + ".");
                    since = Time.unscaledTime;
                    dropped = 0;
                }
                __result = null;
                return false;
            }
            catch (Exception e) { Plugin.Once("Checking for a finished haul job failed", e); return true; }
        }

        /// <summary>A haul job for something that already lies where a haul would take it.</summary>
        internal static bool Home(CondOwner crew, Task2 task)
        {
            if (task == null || task.strInteraction != "ACTHaulItem" || task.strTargetCOID == null) return false;
            CondOwner co;
            return DataHandler.mapCOs.TryGetValue(task.strTargetCOID, out co) && Home(crew, co);
        }

        /// <summary>Whether this, or the stack it is a piece of, already lies where a haul would take it.</summary>
        internal static bool Home(CondOwner crew, CondOwner co)
        {
            if (crew == null || crew.ship == null || co == null || co.bDestroyed) return false;
            CondOwner head = co.coStackHead ?? co;
            if (head.objCOParent != null)
            {
                // Thrown away already: nobody is to fetch it out again.
                if (Rubbish.Binned(co)) return true;
                // In a container or on somebody. Hauls go into containers standing in a zone too (Hauling/Reserve), so what is in one is home.
                if (!Hauls.Reserving) return false;
                head = Hauls.Root(head);
                if (head == null || head.objCOParent != null || head.objContainer == null || head.IsHumanOrRobot) return false;
            }
            if (head.ship == null || head.tf == null) return false;
            Tile tile = head.ship.GetTileAtWorldCoords1(head.tf.position.x, head.tf.position.y, false);
            if (tile == null) return false;
            // The zones the game itself would haul to for this crew member: not a station's or anyone else's.
            List<JsonZone> zones = crew.ship.GetZones("IsZoneStockpile", crew, true);
            if (zones == null || zones.Count == 0) return false;
            List<Yard> yards = new List<Yard>(zones.Count);
            foreach (JsonZone z in zones)
                if (z != null && z.aTiles != null && Array.IndexOf(z.aTileConds, "IsZoneForbid") < 0)      // no planned haul goes to one of those
                    yards.Add(new Yard
                    {
                        Here = z.strRegID == head.ship.strRegID && Array.IndexOf(z.aTiles, tile.Index) >= 0,
                        Takes = Takes(z, co), Kinds = z.categoryConds == null ? 0 : z.categoryConds.Length
                    });
            return FinishedHaul.Already(yards);
        }

        private static bool Takes(JsonZone zone, CondOwner item)
        {
            if (zone.categoryConds == null || zone.categoryConds.Length == 0) return true;
            foreach (string c in zone.categoryConds) if (item.HasCond(c)) return true;
            return false;
        }
    }

    /// <summary>
    /// Stock fault (Hauling/CancelStacks). Only the top piece of a stack can be clicked or painted over: the game switches
    /// the others' colliders off. Cancelling takes the top piece's jobs and leaves any on the pieces under it, which show
    /// again when the stack is moved. Cancelling a piece here cancels the whole stack's jobs. The PDA's job list still
    /// removes one job at a time, since it shows every one.
    /// </summary>
    [HarmonyPatch(typeof(Work), "RemoveTask", new[] { typeof(string) })]
    internal static class StackCancelled
    {
        private static bool busy;

        private static void Postfix(Work __instance, string strCOID)
        {
            if (busy || strCOID == null) return;
            try
            {
                if (!Plugin.CancelStacks.Value || !Plugin.Enabled.Value) return;
                CondOwner co;
                if (!DataHandler.mapCOs.TryGetValue(strCOID, out co) || co == null || co.bDestroyed) return;
                CondOwner head = co.coStackHead ?? co;
                if (head.StackCount < 2) return;
                busy = true;
                foreach (CondOwner piece in head.StackAsList)
                    if (piece != null && piece != co && !string.IsNullOrEmpty(piece.strID)) __instance.RemoveTask(piece.strID);
            }
            catch (Exception e) { Plugin.Once("Cancelling the jobs of a whole stack failed", e); }
            finally { busy = false; }
        }
    }
}
