using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Quartermaster.Model;
using UnityEngine;

namespace Quartermaster
{
    /// <summary>
    /// "Haul Valuables" on loose mining spoil (ore, loose regolith, gangue, ice): one look over the rock it lies on, and an
    /// ordinary haul job, the same as painting Haul makes, for every loose mineral or piece of ice worth at least the least price.
    /// Asteroids are ships to the game, marked derelict, so it is offered where Mark for Salvage is: on a rock or a
    /// wreck, never on your own ships, on a station or on a ship that is somebody's.
    /// </summary>
    internal static class Spoil
    {
        /// <summary>A mineral or a piece of ice (a separate sort to the game) lying loose: not a rock face, not in a container, not in anyone's hands, and the head of its stack.</summary>
        private static bool Loose(CondOwner co)
        {
            return co != null && !co.bDestroyed && co.tf != null && co.objCOParent == null && co.coStackHead == null && co.slotNow == null
                && !string.IsNullOrEmpty(co.strID) && (co.HasCond("IsMineral") || co.HasCond("IsIce")) && WorkManager.CTHaul.Triggered(co);
        }

        /// <summary>
        /// Puts the order on this thing's menu, or takes it off, as the menu is being made. So it is never left behind on
        /// ore that has since been carried aboard. Not saved: the game rebuilds the list on load.
        /// </summary>
        internal static void Offer(CondOwner co)
        {
            if (co == null || co.aInteractions == null) return;
            bool has = co.aInteractions.Contains(Actions.Valuables);
            bool want = Plugin.HaulValuables.Value && Loose(co) && Strip.Wreck(co.ship) && Actions.Ready();
            if (want && !has) co.aInteractions.Add(Actions.Valuables);
            else if (!want && has) co.aInteractions.Remove(Actions.Valuables);
        }

        internal static void Order(CondOwner crew, CondOwner spoil)
        {
            WorkManager work = CrewSim.objInstance != null ? CrewSim.objInstance.workManager : null;
            if (work == null || crew == null || spoil == null || !Strip.Wreck(spoil.ship)) return;
            Ship rock = spoil.ship;
            double least = Plugin.ValuablesMinPrice.Value;
            HashSet<string> sought = Sought();

            int marked = 0, waste = 0, spoken = 0, zoned = 0, refused = 0;
            Dictionary<string, int> kinds = new Dictionary<string, int>();
            List<CondOwner> lying = rock.GetCOs(WorkManager.CTHaul, false, false, false);
            if (lying == null) return;
            foreach (CondOwner co in lying)
            {
                if (!Loose(co)) continue;
                int count = Math.Max(1, co.StackCount);
                switch (Valuables.Judge(co.GetCondAmount("StatBasePrice"), least, work.COIDHasTasks(co.strID) || sought.Contains(co.strID), Zoned(rock, co)))
                {
                    case Pick.Waste: waste += count; continue;
                    case Pick.Spoken: spoken += count; continue;
                    case Pick.Zoned: zoned += count; continue;
                }
                Task2 task = new Task2();
                task.strDuty = "Haul";
                task.strInteraction = "ACTHaulItem";
                task.strTargetCOID = co.strID;
                task.strName = "HaulJob" + co.strID;            // the name the game's own haul tool gives it
                if (!work.AddTask(task)) { refused += count; continue; }
                marked += count;
                string name = string.IsNullOrEmpty(co.strNameFriendly) ? co.strName : co.strNameFriendly;
                int n;
                kinds.TryGetValue(name, out n);
                kinds[name] = n + count;
            }

            StringBuilder said = new StringBuilder(marked > 0 ? "Marked " + marked + " to haul: " : "Nothing more here to haul");
            List<string> names = new List<string>(kinds.Keys);
            names.Sort((a, b) => kinds[b] != kinds[a] ? kinds[b].CompareTo(kinds[a]) : string.CompareOrdinal(a, b));
            for (int i = 0; i < names.Count; i++) said.Append(i > 0 ? ", " : "").Append(kinds[names[i]]).Append(" x ").Append(names[i]);
            said.Append(".");
            if (waste > 0) said.Append(" ").Append(waste).Append(" left as waste.");
            if (spoken > 0) said.Append(" ").Append(spoken).Append(" already spoken for.");
            if (zoned > 0) said.Append(" ").Append(zoned).Append(" left in a zone.");
            Racks.Say(crew, said.ToString(), marked > 0 ? "Neutral" : "Badish");
            Plugin.Log.LogInfo("Haul Valuables on " + rock.strRegID + ", least price " + least + ": " + said + (refused > 0 ? " " + refused + " refused by the game." : ""));
        }

        /// <summary>Already in a haul zone, or in a trade or forbidden zone, which hauling is kept out of.</summary>
        private static bool Zoned(Ship ship, CondOwner co)
        {
            if (Jobs.OffLimits(ship, co)) return true;
            Vector3 at = co.tf.position;
            Tile tile = ship.GetTileAtWorldCoords1(at.x, at.y, false);
            JsonZone zone = tile != null ? tile.jZone : null;
            return zone != null && zone.aTileConds != null && Array.IndexOf(zone.aTileConds, "IsZoneStockpile") >= 0;
        }

        /// <summary>What your crew have an action waiting on, such as a pick-up you ordered by hand: theirs already.</summary>
        private static HashSet<string> Sought()
        {
            HashSet<string> ids = new HashSet<string>();
            CondOwner player = CrewSim.coPlayer;
            List<CondOwner> crew = player != null && player.Company != null ? player.Company.GetCrewMembers() : null;
            if (crew == null) return ids;
            foreach (CondOwner member in crew)
            {
                if (member == null || member.aQueue == null) continue;
                foreach (Interaction ia in member.aQueue)
                    if (ia != null && ia.objThem != null && !string.IsNullOrEmpty(ia.objThem.strID)) ids.Add(ia.objThem.strID);
            }
            return ids;
        }
    }

    /// <summary>The game is about to list what can be done with a thing: put Haul Valuables on it, or take it off, first.</summary>
    [HarmonyPatch(typeof(CrewSim), "GetAvailActionsForCO")]
    internal static class SpoilOffered
    {
        private static void Prefix(CondOwner coTarget)
        {
            try { Spoil.Offer(coTarget); }
            catch (Exception e) { Plugin.Once("Offering Haul Valuables failed", e); }
        }
    }
}
