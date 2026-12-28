using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using Ostranauts.UI.Quickbar.Models;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The two seats of a tandem nav console, side by side. The console can be used from either, by an action for each
    /// (ConsoleParts.SeatActions); one person to a seat.
    ///
    /// The left seat's points are the console's "use" and "sit", so the game's own check for course corrections and Able
    /// Spacer's watch sit there as they do at a stock console, and know nothing of the right one, "use2" and "sit2". Once
    /// seated, using the console is the game's own GUINavStationAllow, by which its code knows who is flying and who is at the
    /// guns. The game lets any number of people act on one console at once, so neither person's action touches the other's.
    ///
    /// A watch always has the left seat (the author: "They're on duty, they take the first seat"). Whoever is using the console
    /// from it moves over to the right as the watchkeeper sits down.
    ///
    /// What the game's own steps get wrong with two seats is put right here: where to stand up, which way to face, who may
    /// sit down, and the screen being made anew for the second person.
    /// </summary>
    internal static class Seats
    {
        private const string Using = "GUINavStationAllow";
        internal const string Check = "ACTNavStationCheck", Watch = "BWStandWatch";     // the game's check, and Able Spacer's watch
        internal const string AbleSpacer = "com.badmojo.ostranauts.ablespacer";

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
            for (int s = 1; s <= kind.Seats; s++) if (ConsoleModel.In(Away(who, nav, ConsoleModel.Point(ConsoleModel.Sit, s)))) return true;
            return false;
        }

        /// <summary>Who else is in this seat, whatever they are doing there; null when it is free for them, or theirs already.</summary>
        internal static CondOwner InTheWay(CondOwner who, CondOwner nav, int seat)
        {
            if (nav.ship == null) return null;
            string point = ConsoleModel.Point(ConsoleModel.Sit, seat);
            return ConsoleModel.Holder(nav.ship.GetPeople(true), who, p => p.tf == null ? double.MaxValue : Away(p, nav, point));
        }

        /// <summary>The seat this step of using the console sits someone down in; 0 for any other step.</summary>
        internal static int SeatFor(ConsoleKind kind, string action)
        {
            for (int s = 1; s <= kind.Seats; s++) if (action == kind.SitAction(s)) return s;
            return 0;
        }

        // ---------------------------------------------------------------- the watch, which has the left seat

        internal static bool IsWatch(string action) { return action == Watch || action == Check; }

        /// <summary>Someone in this seat besides these two, by where people are.</summary>
        private static CondOwner Occupant(CondOwner nav, int seat, CondOwner but, CondOwner nor)
        {
            if (nav.ship == null) return null;
            string point = ConsoleModel.Point(ConsoleModel.Sit, seat);
            foreach (CondOwner p in nav.ship.GetPeople(true))
                if (p != null && p != but && p != nor && p.tf != null && ConsoleModel.In(Away(p, nav, point))) return p;
            return null;
        }

        /// <summary>What becomes of the left seat if this person sits down in it for a watch, and who is in it now.</summary>
        internal static ConsoleModel.WatchSeat ForWatch(CondOwner who, CondOwner nav, ConsoleKind kind, out CondOwner left)
        {
            left = Occupant(nav, ConsoleModel.Left, who, null);
            if (left == null) return ConsoleModel.WatchSeat.Free;
            Interaction now = left.GetInteractionCurrent();
            bool uses = now != null && now.objThem == nav && (now.strName == Using || now.strName == kind.SitAction(ConsoleModel.Left));
            return ConsoleModel.ForWatch(true, uses, Occupant(nav, ConsoleModel.Right, who, left) != null);
        }

        /// <summary>No watch to be had at this console for this person. Never for someone in the seat already, nor at a console with one seat.</summary>
        internal static bool Refuses(CondOwner who, CondOwner nav)
        {
            CondOwner left;
            ConsoleKind kind = Of(nav);
            return kind != null && !ConsoleModel.In(Away(who, nav, ConsoleModel.Sit)) && ForWatch(who, nav, kind, out left) == ConsoleModel.WatchSeat.Refused;
        }

        internal static string WhyNot(CondOwner who, CondOwner nav)
        {
            CondOwner left = Occupant(nav, ConsoleModel.Left, who, null);
            return left != null && Occupant(nav, ConsoleModel.Right, who, left) != null ? "Both seats are taken." : (left != null ? left.FriendlyName : "Someone") + " is in the left seat.";
        }

        /// <summary>Puts someone at one of the console's points, facing it, as the game does (Interaction.Teleport).</summary>
        private static void Place(CondOwner who, CondOwner nav, string point)
        {
            Vector3 at = nav.GetPos(point);
            at.z = who.tf.position.z;
            who.tf.position = at;
            Pathfinder pf = who.Pathfinder;
            if (pf != null) { pf.ReacquireTILCurrent(); pf.tilDest = null; pf.UpdateManual(); }
            who.tf.rotation = nav.tf.rotation;
        }

        /// <summary>
        /// The watchkeeper is about to be placed in the left seat for the first time in this watch (the game has not logged it
        /// yet). Whoever is using the console from it moves over: where they are, and nothing else, so what they are doing, the
        /// screen and the flight go on. False if the seats have filled up since the watchkeeper set out: they stay on their feet.
        /// </summary>
        internal static bool TakesWatch(Interaction ia)
        {
            if (ia.bCancel) return false;
            if (ia.bLogged) return true;
            CondOwner who = ia.objUs, nav = ia.objThem, left;
            ConsoleKind kind = Of(nav);
            if (kind == null || who == null || who.tf == null) return true;
            ConsoleModel.WatchSeat seat = ForWatch(who, nav, kind, out left);
            if (seat == ConsoleModel.WatchSeat.Free) return true;
            if (seat == ConsoleModel.WatchSeat.MoveOver)
            {
                Interaction now = left.GetInteractionCurrent();
                if (now.strName != Using) now.strTeleport = ConsoleModel.Point(ConsoleModel.Sit, ConsoleModel.Right);      // still sitting down
                Place(left, nav, ConsoleModel.Point(ConsoleModel.Sit, ConsoleModel.Right));
                left.LogMessage(left.FriendlyName + " moves over to the right seat: " + who.FriendlyName + " has the watch.", "Neutral", left.strName);
                return true;
            }
            who.LogMessage(WhyNot(who, nav), "Bad", who.strName);
            if (ConsoleModel.In(Away(who, nav, ConsoleModel.Sit))) Place(who, nav, ConsoleModel.Stand);      // Able Spacer had put them there itself
            ia.bLogged = true;      // so the game does not write that they keep the watch
            SeatWatch.Ended(who);
            who.AICancelCurrent();
            return false;
        }

        /// <summary>
        /// Someone using the console chooses the seat they are in. They are where they were sent, so they stay in it and go on
        /// with what they are doing, and the screen comes back if it was closed. The game would cancel what they are doing
        /// first, which has them get up and sit down again.
        /// </summary>
        internal static bool Stays(CondOwner who, CondOwner nav, Interaction order)
        {
            ConsoleKind kind = order == null ? null : Of(nav);
            if (kind == null || who == null || who.tf == null || who.HasCond("Stunned")) return false;
            int seat = Array.FindIndex(new[] { ConsoleModel.Left, ConsoleModel.Right }, s => order.strName == kind.UseAction(s)) + 1;
            Interaction now = who.GetInteractionCurrent();
            if (seat == 0 || now == null || now.strName != Using || now.objThem != nav || now.bCancel) return false;
            if (!ConsoleModel.In(Away(who, nav, ConsoleModel.Point(ConsoleModel.Sit, seat)))) return false;
            if (CrewSim.GetSelectedCrew() == who) CrewSim.RaiseUI(now.strRaiseUIThem, nav);
            return true;
        }

        /// <summary>
        /// The menu. The game lets someone already using a nav console choose Use again, to bring its screen back, but knows
        /// only its own Use by name; here either seat's can be chosen, their own for that and the other to move across. A seat
        /// someone else is in says so, and cannot be.
        /// </summary>
        internal static void Menu(CondOwner who, CondOwner nav, List<AvailableActionDTO> actions)
        {
            ConsoleKind kind = Of(nav);
            if (kind == null || who == null || who.tf == null) return;
            Interaction now = who.GetInteractionCurrent();
            for (int s = 1; s <= kind.Seats; s++)
            {
                AvailableActionDTO a = actions.Find(x => x.Matches(kind.UseAction(s)));
                if (a == null) continue;
                if (now != null && now.strName == Using) a.IsClickable = true;
                if (InTheWay(who, nav, s) == null) continue;
                a.IsClickable = false;
                a.Ia.strTitle += " (Seat Taken)";
            }
        }
    }

    /// <summary>Getting up from the right seat, they stand behind that one. And sitting down to a watch, they are given the left (Seats.TakesWatch).</summary>
    [HarmonyPatch(typeof(Interaction), "Teleport")]
    internal static class SeatStand
    {
        private static bool Prefix(Interaction __instance)
        {
            bool watch = Seats.IsWatch(__instance.strName) && __instance.strTeleport == ConsoleModel.Sit;
            if (!watch && __instance.strTeleport != ConsoleModel.Stand) return true;
            try
            {
                if (watch) return Seats.Of(__instance.objThem) == null || Seats.TakesWatch(__instance);
                ConsoleKind kind = Seats.Of(__instance.objThem);
                if (kind != null && __instance.objUs != null) __instance.strTeleport = Seats.Behind(__instance.objUs, __instance.objThem, kind);
            }
            catch (Exception e) { Report.Once("Changing places at the tandem console failed", e); }
            return true;
        }
    }

    /// <summary>An order to use the seat they are using the console from already (Seats.Stays).</summary>
    [HarmonyPatch(typeof(CondOwner), "AIIssueOrder")]
    internal static class SeatAgain
    {
        private static bool Prefix(CondOwner __instance, CondOwner coTarget, Interaction objInt, ref bool __result)
        {
            try
            {
                if (!Seats.Stays(__instance, coTarget, objInt)) return true;
                __result = true;
                return false;
            }
            catch (Exception e) { Report.Once("Bringing back the tandem console's screen failed", e); return true; }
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
    /// Nobody sits down on someone else. For using the console the game tests each step as the one before it ends
    /// (Interaction.GetReply, the only caller here that asks with bStats): two sent to one seat, and the second stays on their
    /// feet. For a watch it tests before it is taken, where Able Spacer goes on to the next console without a word, and
    /// again on the way there, where the game says why.
    /// </summary>
    [HarmonyPatch(typeof(Interaction), "Triggered", new[] { typeof(CondOwner), typeof(CondOwner), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(List<string>) })]
    internal static class SeatTaken
    {
        private static void Postfix(Interaction __instance, CondOwner objUs, CondOwner objThem, bool bStats, ref bool __result)
        {
            if (!__result || objUs == null || objUs.tf == null) return;
            bool watch = Seats.IsWatch(__instance.strName);
            if (!watch && !bStats) return;
            try
            {
                ConsoleKind kind = Seats.Of(objThem);
                if (kind == null) return;
                if (watch)
                {
                    if (!Seats.Refuses(objUs, objThem)) return;
                    __result = false;
                    if (__instance.bVerboseTrigger) __instance.AddFailReason("main", Seats.WhyNot(objUs, objThem));
                    if (objUs.aQueue != null && objUs.aQueue.Contains(__instance)) SeatWatch.Ended(objUs);
                    return;
                }
                int seat = Seats.SeatFor(kind, __instance.strName);
                CondOwner other = seat == 0 ? null : Seats.InTheWay(objUs, objThem, seat);
                if (other == null) return;
                __result = false;
                objUs.LogMessage(other.FriendlyName + " is in the " + ConsoleModel.Side(seat).ToLowerInvariant() + " seat.", "Bad", objUs.strName);
            }
            catch (Exception e) { Report.Once("Looking for someone in the tandem console's seat failed", e); }
        }
    }

    /// <summary>
    /// The game's check for course corrections is a job on the list, tested by another way than Triggered. It is not offered
    /// while there is no seat for it, so it is neither tried and failed over and over nor counted as work waiting, and
    /// it stays on the list for when there is.
    /// </summary>
    [HarmonyPatch(typeof(WorkManager), "CollectTasks")]
    internal static class SeatCheck
    {
        private static void Postfix(CondOwner co, List<Task2> __result)
        {
            try
            {
                if (__result == null || co == null || co.tf == null) return;
                __result.RemoveAll(t =>
                {
                    CondOwner nav;
                    return t != null && t.strInteraction == Seats.Check && t.strTargetCOID != null && DataHandler.mapCOs.TryGetValue(t.strTargetCOID, out nav) && nav != null && Seats.Refuses(co, nav);
                });
            }
            catch (Exception e) { Report.Once("Holding back the course check at the tandem console failed", e); }
        }
    }

    /// <summary>
    /// Able Spacer gets a person ready for the watch (their dress for it, a book) before it asks for the seat. With no
    /// console that would have them they would dress for a watch they cannot have, change back, and start again. So it is told there
    /// is none to be had, as it is when a ship has no console. By name; without it the watch is still refused at the seat.
    ///
    /// And one sent off and then refused has not failed at it: told so, it does not keep them from the watch for ten game
    /// minutes, then thirty, then an hour, as it does when a duty ends as soon as it is begun.
    /// </summary>
    [HarmonyPatch]
    internal static class SeatWatch
    {
        private static MethodBase TargetMethod() { return AccessTools.Method(AccessTools.TypeByName("AbleSpacer.Duties"), "TryWatch"); }

        private static bool Prepare()
        {
            if (!Chainloader.PluginInfos.ContainsKey(Seats.AbleSpacer)) return false;
            bool found = AccessTools.TypeByName("AbleSpacer.Duties") != null && TargetMethod() != null;
            if (!found) Plugin.Log.LogWarning("Able Spacer's way of handing out the watch has changed: crew may dress for a watch at a tandem console that has no seat for them.");
            return found;
        }

        private static MethodInfo ended;
        internal static void Ended(CondOwner who)
        {
            if (!Chainloader.PluginInfos.ContainsKey(Seats.AbleSpacer)) return;
            if (ended == null) ended = AccessTools.Method(AccessTools.TypeByName("AbleSpacer.Duties"), "EndedByMod", new[] { typeof(CondOwner), typeof(string) });
            if (ended != null) ended.Invoke(null, new object[] { who, "no seat free at the console" });
        }

        private static bool Prefix(CondOwner co, ref bool __result)
        {
            try
            {
                if (co == null || co.tf == null || co.ship == null) return true;
                List<CondOwner> navs = co.ship.GetCOs(DataHandler.GetCondTrigger("TIsStationNavOn"), true, false, false);
                if (navs == null || navs.Count == 0) return true;
                foreach (CondOwner nav in navs) if (nav != null && !Seats.Refuses(co, nav)) return true;
                __result = false;
                return false;
            }
            catch (Exception e) { Report.Once("Looking for a free watch seat failed", e); return true; }
        }
    }

    /// <summary>
    /// The game opens the console's screen as someone sits down to use it, whoever you are playing. With the other person's
    /// already open on this console it would be closed and made anew, on panel 1. It is the same screen, so it stays.
    /// </summary>
    [HarmonyPatch(typeof(CrewSim), "RaiseUI")]
    internal static class SeatScreen
    {
        private static bool Prefix(string strCOGUIKey, CondOwner coSelf)
        {
            try
            {
                var open = CrewSim.tplCurrentUI;
                return CrewSim.goUI == null || open == null || open.Item1 != strCOGUIKey || open.Item2 != coSelf || Seats.Of(coSelf) == null || strCOGUIKey != "Panel A";
            }
            catch (Exception e) { Report.Once("Keeping the tandem console's screen open failed", e); return true; }
        }
    }

    [HarmonyPatch(typeof(CrewSim), "GetAvailActionsForCO")]
    internal static class SeatMenu
    {
        private static void Postfix(CondOwner coUs, CondOwner coTarget, List<AvailableActionDTO> __result)
        {
            try { if (__result != null) Seats.Menu(coUs, coTarget, __result); }
            catch (Exception e) { Report.Once("The tandem console's actions could not be set in the menu", e); }
        }
    }
}
