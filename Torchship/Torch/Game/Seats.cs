using System;
using System.Collections.Generic;
using HarmonyLib;
using Ostranauts.UI.Quickbar.Models;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The two seats of a tandem nav console, side by side. The rule: the left is the watch's, and whoever is ordered to use
    /// the console takes the right; one person to a seat.
    ///
    /// The left seat's points are the console's "use" and "sit", so the game's own check for course corrections and Able
    /// Spacer's watch sit there as they do at a stock console, and know nothing of the right one. The right seat has points
    /// of its own ("use2", "sit2") and its own Use and Sit (ConsoleParts.SecondSeat). Once seated, using the console is the
    /// game's own GUINavStationAllow, by which its code knows who is flying. The game lets any number of people act on one
    /// console at once, so neither person's action touches the other's.
    ///
    /// What the game's own steps get wrong with two seats is put right here: where to stand up, which way to face, and who
    /// may sit down.
    /// </summary>
    internal static class Seats
    {
        private const string Using = "GUINavStationAllow";
        private const float InIt = 0.4f;        // tiles

        internal static ConsoleKind Of(CondOwner nav)
        {
            ConsoleKind kind = ConsoleParts.KindOf(nav);
            return kind != null && kind.Seats > 1 ? kind : null;
        }

        private static float Away(CondOwner who, CondOwner nav, string point) { return Vector2.Distance(who.tf.position, nav.GetPos(point)); }

        /// <summary>The point behind the seat they are at. The game stands people up at "use", which is behind the left one.</summary>
        internal static string Behind(CondOwner who, CondOwner nav, ConsoleKind kind)
        {
            return ConsoleModel.Point(ConsoleModel.Stand, ConsoleModel.SeatOf(kind.Seats, p => Away(who, nav, p)));
        }

        internal static bool Seated(CondOwner who, CondOwner nav, ConsoleKind kind)
        {
            for (int s = 1; s <= kind.Seats; s++) if (Away(who, nav, ConsoleModel.Point(ConsoleModel.Sit, s)) < InIt) return true;
            return false;
        }

        /// <summary>Who else is in the seat for using the console, whatever they are doing there; null when it is free for them.</summary>
        internal static CondOwner InTheWay(CondOwner who, CondOwner nav)
        {
            if (nav.ship == null) return null;
            string seat = ConsoleModel.Point(ConsoleModel.Sit, ConsoleModel.UseSeat);
            foreach (CondOwner co in nav.ship.GetPeople(true))
                if (co != null && co != who && co.tf != null && Away(co, nav, seat) < InIt) return co;
            return null;
        }

        /// <summary>
        /// The menu. The game lets someone already using a nav console choose Use again, to bring its screen back, but knows
        /// only its own Use by name. And with the seat taken, ours says so and cannot be chosen.
        /// </summary>
        internal static void Menu(CondOwner who, CondOwner nav, List<AvailableActionDTO> actions)
        {
            ConsoleKind kind = Of(nav);
            if (kind == null || who == null || who.tf == null) return;
            foreach (AvailableActionDTO a in actions)
            {
                if (!a.Matches(kind.UseAction)) continue;
                Interaction now = who.GetInteractionCurrent();
                if (now != null && now.strName == Using) a.IsClickable = true;
                if (InTheWay(who, nav) == null) continue;
                a.IsClickable = false;
                a.Ia.strTitle += " (Seat Taken)";
            }
        }
    }

    /// <summary>Getting up from the right seat, they stand behind that one.</summary>
    [HarmonyPatch(typeof(Interaction), "Teleport")]
    internal static class SeatStand
    {
        private static void Prefix(Interaction __instance)
        {
            if (__instance.strTeleport != ConsoleModel.Stand) return;
            try
            {
                ConsoleKind kind = Seats.Of(__instance.objThem);
                if (kind != null && __instance.objUs != null) __instance.strTeleport = Seats.Behind(__instance.objUs, __instance.objThem, kind);
            }
            catch (Exception e) { Report.Once("Getting up from the tandem console's right seat failed", e); }
        }
    }

    /// <summary>The game turns people to the middle of what they are using. In a seat to one side of it, they face the desk.</summary>
    [HarmonyPatch(typeof(CondOwner), "LookAt")]
    internal static class SeatFace
    {
        private static void Postfix(CondOwner __instance, CondOwner objTarget)
        {
            try
            {
                ConsoleKind kind = Seats.Of(objTarget);
                if (kind != null && __instance.Pathfinder != null && Seats.Seated(__instance, objTarget, kind)) __instance.tf.rotation = objTarget.tf.rotation;
            }
            catch (Exception e) { Report.Once("Facing the tandem console's desk failed", e); }
        }
    }

    /// <summary>
    /// Two sent to use the console at once: the first there has the seat. The game tests each step as the one before it
    /// ends (Interaction.GetReply, the only caller here that asks with bStats), and the second stays on their feet.
    /// </summary>
    [HarmonyPatch(typeof(Interaction), "Triggered", new[] { typeof(CondOwner), typeof(CondOwner), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(List<string>) })]
    internal static class SeatTaken
    {
        private static void Postfix(Interaction __instance, CondOwner objUs, CondOwner objThem, bool bStats, ref bool __result)
        {
            if (!__result || !bStats || objUs == null || objUs.tf == null) return;
            try
            {
                ConsoleKind kind = Seats.Of(objThem);
                if (kind == null || __instance.strName != kind.SitAction) return;
                CondOwner other = Seats.InTheWay(objUs, objThem);
                if (other == null) return;
                __result = false;
                objUs.LogMessage(other.FriendlyName + " is in the right-hand seat.", "Bad", objUs.strName);
            }
            catch (Exception e) { Report.Once("Looking for someone in the tandem console's right seat failed", e); }
        }
    }

    [HarmonyPatch(typeof(CrewSim), "GetAvailActionsForCO")]
    internal static class SeatMenu
    {
        private static void Postfix(CondOwner coUs, CondOwner coTarget, List<AvailableActionDTO> __result)
        {
            try { if (__result != null) Seats.Menu(coUs, coTarget, __result); }
            catch (Exception e) { Report.Once("The tandem console's Use could not be set in the menu", e); }
        }
    }
}
