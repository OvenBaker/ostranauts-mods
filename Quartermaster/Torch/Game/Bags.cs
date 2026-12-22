using System;
using System.Collections.Generic;
using HarmonyLib;
using Quartermaster.Model;
using UnityEngine;

namespace Quartermaster
{
    /// <summary>
    /// Things go into the bag first (Hauling/UseBags). When a crew member is handed something, the game tries both hands and
    /// then the drag slot, and a second thing to drag makes them drop the first: a bag is never reached for anything that can
    /// be dragged. Here a haul's pick-up, a restocking pick-up or a piece of mined ore goes straight into a bag in a hand or on
    /// the back when the model says all of it fits (Loadout.Take), by the container's own AddCO, which tests its filter,
    /// joins stacks and finds the squares, as for a thing the player puts in by hand. Anything else is handed over as before.
    /// </summary>
    internal static class Bags
    {
        private sealed class Handing
        {
            internal Interaction IA;
            internal CondOwner Crew;
            /// <summary>The thing being picked up and the bag it is for. Both null while mining: each piece is judged as it comes.</summary>
            internal CondOwner Item, Bag;
            /// <summary>It would go only by knocking out what is dragged: not handed over at all.</summary>
            internal bool Refuse;
            internal int Frame;
        }

        private static Handing now;

        /// <summary>
        /// The pick-up under way, whoever hands what over: the game may not knock out what this crew member drags for it
        /// (DragKept). This does not rest on the bag step having worked. Every pick-up is planned not to need it.
        /// </summary>
        private static Handing picking;

        /// <summary>Trips in a row whose things did not go in the bag they were meant for. At three, bags are left alone until the game is restarted.</summary>
        private static int misses;
        internal const int MostMisses = 3;
        internal static bool Broken { get { return misses >= MostMisses; } }

        /// <summary>Whether pick-ups are to be planned for bags at all.</summary>
        internal static bool On { get { return Off == null; } }

        /// <summary>Why bags are left out of all trips, or null.</summary>
        internal static string Off
        {
            get
            {
                if (!Plugin.UseBags.Value) return "UseBags is off";
                if (Broken) return "things kept missing the bag: bags are left out until the game is restarted";
                return Plugin.Patched.Contains(typeof(BagHandOver)) ? null : "the bag hook could not be fitted to the game";
            }
        }

        internal static void Worked() { misses = 0; }

        /// <summary>Something meant for a bag is somewhere else: said once a trip, and the trip goes on without bags.</summary>
        internal static void Missed(string trip, string crew, string what, string where)
        {
            misses++;
            Plugin.Log.LogWarning("Haul " + trip + ", " + crew + ": " + what + " did not go in the bag it was meant for (it went to: " + where + "). The rest of this trip is planned without bags."
                + (Broken ? " That is " + MostMisses + " trips in a row: bags are left out of all trips until the game is restarted." : ""));
        }

        /// <summary>A planned pick-up is about to be carried out.</summary>
        internal static void Picking(Interaction ia, CondOwner crew) { picking = new Handing { IA = ia, Crew = crew, Frame = Time.frameCount }; }

        /// <summary>Slots.SlotItem is about to run: true if it would knock out what is dragged to make room, during a planned pick-up.</summary>
        internal static bool WouldSwap(Slots slots, string key, CondOwner co, bool auto)
        {
            Handing h = picking;
            if (h == null || key != "drag" || co == null || slots == null) return false;
            if (h.Frame != Time.frameCount) { picking = null; return false; }
            if (h.Crew == null || h.Crew.compSlots != slots) return false;
            Slot drag = slots.GetSlot("drag");
            if (drag == null || drag.compSlots != slots || drag.aCOs == null || Array.IndexOf(drag.aCOs, co) >= 0) return false;
            bool taken = false;
            foreach (CondOwner o in drag.aCOs) if (o != null) taken = true;
            return taken && drag.OpenSpaces(co, auto) < co.StackCount && !drag.CanFit(co, auto, false, false, false);      // the game's own test for it
        }

        /// <summary>The next hand-over of this thing to this crew member, inside this action, goes into the bag.</summary>
        internal static void Next(Interaction ia, CondOwner crew, CondOwner item, CondOwner bag)
        {
            if (ia == null || crew == null || item == null || bag == null || !Plugin.Patched.Contains(typeof(BagHandOver))) return;
            now = new Handing { IA = ia, Crew = crew, Item = item.coStackHead ?? item, Bag = bag, Frame = Time.frameCount };
        }

        // Every piece fetched on each crew member's restocking trip under way, so that later ones may join them in the bag.
        private static readonly Dictionary<string, Dictionary<string, int>> Fetched = new Dictionary<string, Dictionary<string, int>>();

        /// <summary>A restocking pick-up is about to be carried out: the same rule its trip was counted by (Hauls.CanTake).</summary>
        internal static void Fetching(Interaction ia)
        {
            if (ia == null || !Actions.Fetches(ia.strName) || !On || !Plugin.Planner.Value || ia.objUs == null || ia.objThem == null) return;
            Picking(ia, ia.objUs);
            CondOwner item = ia.objThem.coStackHead ?? ia.objThem;
            string who = ia.objUs.strID ?? "";
            Dictionary<string, int> trip;
            if (!Fetched.TryGetValue(who, out trip)) Fetched[who] = trip = new Dictionary<string, int>();
            if (!Jobs.Fetching(ia.objUs)) trip.Clear();         // the first of a new trip
            Fill f = Live.Of(ia.objUs, trip).Take(Loadout.Fresh(Live.Item(item)).Tag(1));
            foreach (CondOwner u in item.StackAsList) if (u != null && u.strID != null) trip[u.strID] = 0;
            if (f.Bag != null && f.Left == 0) Next(ia, ia.objUs, item, f.Bag.Source as CondOwner);
            else if (f.Swap && Plugin.Patched.Contains(typeof(BagHandOver)))
                now = new Handing { IA = ia, Crew = ia.objUs, Item = item, Refuse = true, Frame = Time.frameCount };
        }

        /// <summary>A mining action is about to hand over its ore.</summary>
        internal static void Mining(Interaction ia, CondOwner crew)
        {
            now = new Handing { IA = ia, Crew = crew, Frame = Time.frameCount };
        }

        /// <summary>The whole of a pick-up is over, the reply that hands the thing over included (Interaction.ApplyChain).</summary>
        internal static void Done(Interaction ia)
        {
            if (now != null && now.IA == ia) now = null;
            if (picking != null && picking.IA == ia) picking = null;
        }

        /// <summary>
        /// A mining action's own effects are over. Only that: ApplyEffects also ends for a pick-up, whose reply hands the thing
        /// over afterwards, and ending the hand-over there is what kept everything out of the bag in 0.5.5.
        /// </summary>
        internal static void Mined(Interaction ia) { if (now != null && now.IA == ia && now.Item == null) now = null; }

        /// <summary>CondOwner.AddCO is about to run. True to let it; false if the thing is in the bag.</summary>
        internal static bool HandOver(CondOwner crew, ref CondOwner co, bool equip, ref CondOwner result)
        {
            Handing h = now;
            if (h == null) return true;
            if (h.Frame != Time.frameCount) { now = null; return true; }       // an action that broke off
            if (equip || crew != h.Crew || co == null || co.bDestroyed || co.coStackHead != null) return true;
            bool mined = h.Item == null;
            CondOwner bag = h.Bag;
            now = null;                         // the container may hand things on to what is inside it, by this same routine
            try
            {
                if (mined)
                {
                    if (!co.HasCond("IsMineral") && !co.HasCond("IsIce")) return true;
                    Fill f = Live.Of(crew, null).Take(Loadout.Fresh(Live.Item(co)), true);
                    bag = f.Bag != null && f.Left == 0 ? f.Bag.Source as CondOwner : null;
                }
                else if (co != h.Item) { now = h; return true; }
                if (h.Refuse) { result = co; return false; }        // the game puts it back: "No room in inventory"
                if (bag == null || bag.bDestroyed || bag.objContainer == null) return true;
                result = bag.objContainer.AddCO(co);
                if (result == null) return false;
                // The bag would not have it after all. Mined ore goes on by the game's order; a pick-up is not made to drop
                // what is dragged: the game puts it back where it lay.
                if (!mined) return false;
                co = result;
                result = null;
                return true;
            }
            finally { if (mined) now = h; }
        }
    }

    [HarmonyPatch(typeof(CondOwner), "AddCO", new[] { typeof(CondOwner), typeof(bool), typeof(bool), typeof(bool) })]
    internal static class BagHandOver
    {
        private static bool Prefix(CondOwner __instance, ref CondOwner objCO, bool bEquip, ref CondOwner __result)
        {
            try { return Bags.HandOver(__instance, ref objCO, bEquip, ref __result); }
            catch (Exception e)
            {
                Plugin.Once("Putting something in a bag failed", e);
                return objCO == null || objCO.objCOParent == null;      // already in it: nothing left to hand over
            }
        }
    }

    /// <summary>
    /// During a planned pick-up the drag slot does not swap: the thing goes on to a bag by the game's own overflow, or back where
    /// it lay. In the stock game what was dragged falls to the ground.
    /// </summary>
    [HarmonyPatch(typeof(Slots), "SlotItem", new[] { typeof(string), typeof(CondOwner), typeof(bool) })]
    internal static class DragKept
    {
        private static bool Prefix(Slots __instance, string strSlot, CondOwner co, bool bAuto, ref bool __result)
        {
            try
            {
                if (!Bags.WouldSwap(__instance, strSlot, co, bAuto)) return true;
                __result = false;
                return false;
            }
            catch (Exception e) { Plugin.Once("Keeping what is dragged failed", e); return true; }
        }
    }

    /// <summary>Ore handed to a miner of the player's company goes in the pack while it has room, not from the drag slot to the ground.</summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class MinedIntoBags
    {
        private static void Prefix(Interaction __instance)
        {
            try
            {
                if (__instance.strLootItmAddUs == null || !Mined.Mines(__instance.strName) || !Bags.On) return;
                CondOwner crew = __instance.objUs, player = CrewSim.coPlayer;
                if (crew == null || !crew.IsHumanOrRobot || player == null || crew.Company == null || crew.Company != player.Company) return;
                Bags.Mining(__instance, crew);
            }
            catch (Exception e) { Plugin.Once("Putting mined ore in a bag failed", e); }
        }

        private static void Postfix(Interaction __instance) { Bags.Mined(__instance); }
    }
}
