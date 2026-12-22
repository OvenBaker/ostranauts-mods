using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Ostranauts.WorkManager;
using Quartermaster.Model;
using UnityEngine;
using Work = global::WorkManager;

namespace Quartermaster
{
    /// <summary>
    /// Crew on auto-task who mine take the ore to the haul zone (Mining/UnloadOre). Mining a deposit hands each piece to the
    /// miner, and nothing in the game makes them put it down again. The pieces are noted on the miner as the game hands
    /// them over; when the game is about to give the miner work, the note is looked at, and if they are due (Unloading.Decide)
    /// they make a haul trip with only the putting-down half (Hauls.Unload) before that work.
    /// </summary>
    internal static class Mined
    {
        /// <summary>A stack on the miner, and the mined pieces on top of it. Count short of the whole stack: the rest is not mined.</summary>
        internal sealed class Pile
        {
            internal CondOwner Head;
            internal List<string> Units;
            internal bool Whole;
        }

        // The note is on the crew member and saved with them: the ids of the pieces, which the game keeps through a save.
        private const string MapKey = "QmMined", Ids = "ids";
        private static readonly FieldInfo Claims = AccessTools.Field(typeof(Work), "_claimJobs");
        private static readonly FieldInfo Jobs = AccessTools.Field(typeof(Work), "dictTasks2");
        private static readonly Dictionary<string, int> Empty = new Dictionary<string, int>();
        private static readonly Patience Patience = new Patience();
        private static readonly HashSet<string> OffDuty = new HashSet<string>();
        private static bool? fitted;

        /// <summary>The hooks a trip needs. Without them it would drop things where the miner stands, so it is not begun.</summary>
        private static bool Fitted
        {
            get
            {
                if (fitted == null)
                {
                    fitted = Claims != null && Jobs != null && Plugin.Patched.Contains(typeof(HaulStep)) && Plugin.Patched.Contains(typeof(HaulSteer))
                        && Plugin.Patched.Contains(typeof(HaulStepCleared)) && Plugin.Patched.Contains(typeof(MinedHandedOver)) && Plugin.Patched.Contains(typeof(ActionDone));
                    if (!fitted.Value) Plugin.Log.LogWarning("Taking mined ore to the haul zone unavailable: the game has changed under it.");
                }
                return fitted.Value;
            }
        }

        // ---- what was mined ----

        /// <summary>An action that mines, by the test the game's own Mine tool uses.</summary>
        internal static bool Mines(string action) { return action != null && action.Contains("ACTMine"); }

        /// <summary>
        /// A mining action has handed over its ore. The game marks each piece it hands over, after stowing it, with the action
        /// and the rock it came from: those now on the miner are theirs to put away. Pieces that fell to the rock are not on them.
        /// </summary>
        internal static void HandedOver(CondOwner crew, string action, string rock, string rockNow)
        {
            HashSet<string> had = Noted(crew);
            HashSet<string> now = new HashSet<string>();
            foreach (CondOwner co in crew.GetCOsSafe(true))
            {
                if (co == null || co.bDestroyed || string.IsNullOrEmpty(co.strID)) continue;
                if (had.Contains(co.strID)) { now.Add(co.strID); continue; }
                if (co.strSourceInteract != action || (co.strSourceCO != rock && co.strSourceCO != rockNow)) continue;
                if (co.HasCond("IsMineral") || co.HasCond("IsIce")) now.Add(co.strID);
            }
            Note(crew, had, now);
        }

        private static HashSet<string> Noted(CondOwner crew)
        {
            HashSet<string> ids = new HashSet<string>();
            Dictionary<string, string> map;
            string all;
            if (crew.mapGUIPropMaps != null && crew.mapGUIPropMaps.TryGetValue(MapKey, out map) && map != null && map.TryGetValue(Ids, out all) && !string.IsNullOrEmpty(all))
                foreach (string id in all.Split('|')) if (id.Length > 0) ids.Add(id);
            return ids;
        }

        private static void Note(CondOwner crew, HashSet<string> had, HashSet<string> now)
        {
            if (had.SetEquals(now) || crew.mapGUIPropMaps == null) return;
            if (now.Count == 0) { crew.mapGUIPropMaps.Remove(MapKey); return; }
            string[] ids = new string[now.Count];
            now.CopyTo(ids);
            crew.mapGUIPropMaps[MapKey] = new Dictionary<string, string> { { Ids, string.Join("|", ids) } };
        }

        /// <summary>The noted pieces still on the crew member, by stack. A piece that has left them is forgotten: if it comes back, it is not mined ore.</summary>
        private static List<Pile> Piles(CondOwner crew)
        {
            List<Pile> piles = new List<Pile>();
            HashSet<string> had = Noted(crew);
            if (had.Count == 0) return piles;
            HashSet<string> now = new HashSet<string>();
            List<CondOwner> heads = new List<CondOwner>();
            foreach (string id in had)
            {
                CondOwner u;
                if (!DataHandler.mapCOs.TryGetValue(id, out u) || u == null || u.bDestroyed || Hauls.Root(u) != crew) continue;
                now.Add(id);
                CondOwner head = u.coStackHead ?? u;
                if (!heads.Contains(head)) heads.Add(head);
            }
            Note(crew, had, now);
            foreach (CondOwner head in heads)
            {
                List<string> stack = new List<string>();
                foreach (CondOwner u in head.StackAsList) stack.Add(u != null ? u.strID ?? "" : "");
                int n = Unloading.OnTop(stack, now);
                if (n > 0) piles.Add(new Pile { Head = head, Units = stack.GetRange(stack.Count - n, n), Whole = n == stack.Count });
            }
            return piles;
        }

        // ---- when ----

        /// <summary>
        /// The game is about to hand this idle crew member work (CondOwner.GetWork, only on a work shift and after needs and
        /// emergencies). True if they are off to the haul zone with their ore instead; the job found for them goes back on the list.
        /// </summary>
        internal static bool Unload(CondOwner crew)
        {
            if (!Plugin.UnloadOre.Value || crew == null || crew.strID == null || crew.mapGUIPropMaps == null || !crew.mapGUIPropMaps.ContainsKey(MapKey)) return false;
            if (!Fitted || crew.ship == null || crew.aQueue == null || crew.aQueue.Count > 0 || Hauls.Under(crew)) return false;
            List<Pile> piles = Piles(crew);     // for anyone: what they put down by hand is forgotten here
            if (piles.Count == 0 || crew.HasCond("IsAIManual")) return false;
            Work work = CrewSim.objInstance != null ? CrewSim.objInstance.workManager : null;
            if (work == null || crew.Company == null || CrewSim.coPlayer == null || crew.Company != CrewSim.coPlayer.Company) return false;

            bool searched;
            Next next = Coming(work, crew, out searched);
            if (next == Next.Waiting || next == Next.Urgent) return false;
            int empties = 0;
            if (next == Next.Nothing) { Empty.TryGetValue(crew.strID, out empties); if (searched) empties++; }
            Empty[crew.strID] = empties;
            if (Patience.Waiting(crew.strID, Time.unscaledTime)) return false;

            int pieces = 0;
            foreach (Pile p in piles) pieces += p.Units.Count;
            bool full = next == Next.Mining && Unloading.NoRoom(Live.Of(crew, null), Live.Item(piles[0].Head)) != null;
            Unload due = Unloading.Decide(true, pieces, next, full, next != Next.Mining && More(work, crew), empties);
            if (due == Model.Unload.No) return false;
            if (!Duty(crew, "Haul"))
            {
                // Carrying things to a haul zone is always the Haul duty's work in the game.
                if (OffDuty.Add(crew.strID)) Plugin.Log.LogInfo("Mined ore: " + Hauls.Name(crew) + " keeps what they mined, as their Haul duty is off.");
                return false;
            }
            string bad = Hauls.Unload(crew, piles, due == Model.Unload.Full ? "full" : "run-out", () => work.CancelClaim(crew));
            if (bad == null) { Empty.Remove(crew.strID); return true; }
            Kept(crew, bad);
            return false;
        }

        /// <summary>What the game's search for work has come up with, read before the game takes it (WorkManager.TryTakeClaimResult).</summary>
        private static Next Coming(Work work, CondOwner crew, out bool searched)
        {
            searched = false;
            Dictionary<CondOwner, WorkClaimJob> claims = Claims.GetValue(work) as Dictionary<CondOwner, WorkClaimJob>;
            WorkClaimJob claim;
            if (claims == null) return Next.Waiting;
            if (!claims.TryGetValue(crew, out claim)) return work.HasPotentialWork(crew) ? Next.Waiting : Next.Nothing;
            if (!claim.IsDone) return Next.Waiting;
            searched = true;
            Task2 task = claim.Result.Value;
            if (task == null) return Next.Nothing;
            if (task.strInteraction == "QuickWait" || !work.IsClaimStillValid(crew, task)) return Next.Waiting;
            if (task.bManual || task.strDuty == "Priority" || task.strDuty == "Firefight" || (task.strName != null && task.strName.StartsWith("ACTReloadItem", StringComparison.Ordinal))) return Next.Urgent;
            if (Mines(task.strInteraction)) return Next.Mining;
            return task.GetOwnership(crew.strID) == Task2.Allowed.Owned ? Next.Urgent : Next.Other;
        }

        /// <summary>
        /// Whether a mining job this crew member may take is on the list, on a ship they can get at, and was not refused in the
        /// last half minute (the game stamps a job each time someone tries it and cannot do it).
        /// </summary>
        private static bool More(Work work, CondOwner crew)
        {
            Dictionary<string, List<Task2>> all = Jobs.GetValue(work) as Dictionary<string, List<Task2>>;
            if (all == null) return false;
            double lately = 30.0 * Math.Max(1f, Time.timeScale);
            HashSet<Ship> near = new HashSet<Ship> { crew.ship };
            foreach (Ship s in crew.ship.GetAllDockedShips()) if (s != null) near.Add(s);
            foreach (KeyValuePair<string, List<Task2>> duty in all)
            {
                if (duty.Value == null || duty.Value.Count == 0 || !Duty(crew, duty.Key)) continue;
                foreach (Task2 t in duty.Value)
                {
                    CondOwner rock;
                    if (t == null || !Mines(t.strInteraction) || t.strTargetCOID == null || t.GetOwnership(crew.strID) == Task2.Allowed.Forbidden) continue;
                    if (StarSystem.fEpoch - t.fLastCheck <= lately) continue;
                    if (DataHandler.mapCOs.TryGetValue(t.strTargetCOID, out rock) && rock != null && !rock.bDestroyed && near.Contains(rock.ship)) return true;
                }
            }
            return false;
        }

        /// <summary>The roster has them on this duty, at any level.</summary>
        private static bool Duty(CondOwner crew, string duty)
        {
            int level = crew.Company.GetDutyLevel(crew, duty);
            return level >= JsonCompanyRules.nPriorityMin && level <= JsonCompanyRules.nPriorityMax;
        }

        // ---- nowhere to put it ----

        /// <summary>The ore stays with them and they carry on working. Looked at again in a minute; said once, until some is put away.</summary>
        private static void Kept(CondOwner crew, string why)
        {
            if (!Patience.Kept(crew.strID, why, Time.unscaledTime)) return;
            string say = why == "no-zone" ? "there is no haul zone on your ship that takes it"
                : why == "dest-full" ? "the haul zone has no room for it" : "there is no way to the haul zone";
            Racks.Say(crew, Hauls.Name(crew) + " keeps the ore they mined: " + say + ".", "Badish");
            Plugin.Log.LogInfo("Mined ore: " + Hauls.Name(crew) + " keeps what they mined and carries on: " + say + ". Tried again quietly every minute.");
        }

        /// <summary>A trip with mined ore is over. Some of it still on them, with nobody having called it off: not again for a minute.</summary>
        /// <param name="kept">Why what is still on them could not be put away.</param>
        internal static void Ended(CondOwner crew, int put, int carried, string why, string kept)
        {
            if (crew == null || crew.strID == null) return;
            if (put > 0) Patience.PutAway(crew.strID);
            if (carried == 0 || why == "order" || why == "auto-off" || why == "superseded") return;
            if (put > 0) Patience.Wait(crew.strID, Time.unscaledTime);
            else Kept(crew, kept);
        }
    }

    /// <summary>A mining action hands over its ore inside Interaction.ApplyEffects: note which pieces the miner has got.</summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class MinedHandedOver
    {
        internal sealed class Got { internal CondOwner Crew; internal string Action, Rock; }

        private static void Prefix(Interaction __instance, out Got __state)
        {
            __state = null;
            if (__instance.strLootItmAddUs == null || !Mined.Mines(__instance.strName) || !Plugin.UnloadOre.Value) return;
            CondOwner crew = __instance.objUs, player = CrewSim.coPlayer;
            if (crew == null || __instance.objThem == null || !crew.IsHumanOrRobot || player == null || crew.Company == null || crew.Company != player.Company) return;
            if (__instance.strChainStart != null) __state = new Got { Crew = crew, Action = __instance.strChainStart, Rock = __instance.objThem.strID };
        }

        private static void Postfix(Interaction __instance, Got __state)
        {
            if (__state == null || __state.Crew == null || __state.Crew.bDestroyed) return;
            try { Mined.HandedOver(__state.Crew, __state.Action, __state.Rock, __instance.objThem != null ? __instance.objThem.strID : null); }
            catch (Exception e) { Plugin.Once("Noting mined ore failed", e); }
        }
    }
}
