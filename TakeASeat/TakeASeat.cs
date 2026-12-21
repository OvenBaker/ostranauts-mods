// Take a Seat: use the chair.
// In the stock game nobody sits to study at a terminal or to watch TV: they walk to the device and
// stand. Chairs are only for sitting in. This sends someone who is about to study or watch to a
// free chair in reach of the device, seats them in it, and keeps them seated for the session.
// With no free chair in reach, they stand as before.
using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace TakeASeat
{
    [BepInPlugin(Guid, "Take a Seat", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.takeaseat";
        public const string Version = "0.1.8";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, Terminals, TVs;
        internal static ConfigEntry<float> TerminalReach, TVReach;
        private static readonly HashSet<string> Reported = new HashSet<string>();
        private float next;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "Sit in a nearby chair to study at a terminal or watch TV.");
            Terminals = Config.Bind("General", "Terminals", true, "Sit to study at a terminal.");
            TVs = Config.Bind("General", "TVs", true, "Sit to watch TV.");
            TerminalReach = Config.Bind("Reach", "Terminal", 0.9f, new ConfigDescription(
                "How far, in tiles, a chair's seat may be from the spot in front of a terminal. Studying keeps you within one tile of it, so more than 1 would have you get up after each block.",
                new AcceptableValueRange<float>(0.3f, 1f)));
            TVReach = Config.Bind("Reach", "TV", 3.9f, new ConfigDescription(
                "How far, in tiles, a chair's seat may be from the spot in front of a TV, in the same room. Watching keeps you within four tiles of it.",
                new AcceptableValueRange<float>(0.5f, 4f)));
            new Harmony(Guid).PatchAll();
            Log.LogInfo("Take a Seat " + Version + " loaded.");
        }

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            if (!Enabled.Value) return;
            try { Seats.Tidy(); }
            catch (Exception e) { Once("Freeing chairs failed", e); }
        }

        private static string lastSaid;
        private static int said;

        /// <summary>A line in the log for working out what went wrong: not the same line twice running, and not without end.</summary>
        internal static void Say(string what)
        {
            if (what == lastSaid || said > 400) return;
            lastSaid = what; said++;
            Log.LogInfo(what);
        }

        internal static void Once(string what, Exception e)
        {
            if (Reported.Add(what)) Log.LogError(what + ": " + e);
        }
    }

    internal enum Kind { None, Terminal, TV }

    /// <summary>Who is heading for which chair, who is sitting in which, and freeing chairs when they are done.</summary>
    internal static class Seats
    {
        internal const string PointPrefix = "TaS:";
        internal const string SeatPrefix = "TaSeat:";        // the seat itself, for stages that follow once they are in it
        internal static readonly Dictionary<CondOwner, CondOwner> Heading = new Dictionary<CondOwner, CondOwner>();
        internal static readonly Dictionary<CondOwner, CondOwner> Seated = new Dictionary<CondOwner, CondOwner>();
        internal static readonly Dictionary<string, CondOwner> ById = new Dictionary<string, CondOwner>();
        private static readonly Dictionary<CondOwner, int> Idle = new Dictionary<CondOwner, int>();
        private static CondTrigger freeChair;

        /// <summary>What a session at this device is, judged from the interaction's name.</summary>
        internal static Kind KindOf(string interaction, CondOwner device)
        {
            if (interaction == null || device == null) return Kind.None;
            if (interaction.StartsWith("ACTStudySkill", StringComparison.Ordinal) && device.HasCond("IsTerminal"))
                return Plugin.Terminals.Value ? Kind.Terminal : Kind.None;
            if ((interaction.StartsWith("ACTTVWatch", StringComparison.Ordinal) || interaction.StartsWith("ACTTVChannel", StringComparison.Ordinal))
                && device.strCODef != null && device.strCODef.StartsWith("ItmTV01", StringComparison.Ordinal))
                return Plugin.TVs.Value ? Kind.TV : Kind.None;
            return Kind.None;
        }

        /// <summary>
        /// A stage over in a moment: the game's refusal to study ("Wants Meaning", "In Use" and the like) or a change
        /// of channel. Nobody walks to a chair for one; someone already seated stays seated through it.
        /// </summary>
        internal static bool Brief(string interaction)
        {
            return interaction != null && (interaction.StartsWith("ACTStudySkillDeny", StringComparison.Ordinal) || interaction.StartsWith("ACTTVChannel", StringComparison.Ordinal));
        }

        internal static bool InSession(Interaction ia)
        {
            return ia != null && KindOf(ia.strName, ia.objThem) != Kind.None;
        }

        /// <summary>The best free chair for this person at this device, or null.</summary>
        internal static CondOwner Find(CondOwner who, CondOwner device, Kind kind)
        {
            Ship ship = device.ship;
            if (ship == null || who == null || who.ship != ship) return null;
            if (freeChair == null) freeChair = DataHandler.GetCondTrigger("TIsChairFree");
            if (freeChair == null) return null;
            Vector2 spot = device.GetPos("use", false);
            Room room = ship.GetRoomAtWorldCoords1(spot, false);
            float reach = kind == Kind.Terminal ? Plugin.TerminalReach.Value : Plugin.TVReach.Value;
            Vector2 from = who.tf != null ? (Vector2)who.tf.position : spot;
            CondOwner best = null;
            float bestScore = float.MaxValue;
            foreach (CondOwner chair in ship.GetCOs(freeChair, true, false, false))
            {
                if (chair == null || Taken(chair)) continue;
                Vector2 seat = chair.GetPos("sit", false);
                float d = Vector2.Distance(seat, spot);
                if (d > reach) continue;
                if (room != null && ship.GetRoomAtWorldCoords1(seat, false) != room) continue;
                // At a terminal, the chair nearest the screen; at a TV, the nearest to walk to.
                float score = kind == Kind.Terminal ? d : Vector2.Distance(seat, from);
                if (score < bestScore) { bestScore = score; best = chair; }
            }
            return best;
        }

        private static bool Taken(CondOwner chair)
        {
            foreach (CondOwner c in Heading.Values) if (c == chair) return true;
            foreach (CondOwner c in Seated.Values) if (c == chair) return true;
            return false;
        }

        /// <summary>Seat them: the same move the game makes when you sit in a chair.</summary>
        internal static bool Sit(CondOwner who, CondOwner chair)
        {
            if (who == null || chair == null || who.tf == null || chair.tf == null) return false;
            if (chair.GetCondAmount("IsOccupied") > 0.0 || chair.HasCond("IsDamaged"))
            {
                Plugin.Say(who.strName + " cannot sit in " + chair.strName + ": " + (chair.HasCond("IsDamaged") ? "damaged" : "marked occupied"));
                return false;
            }
            Vector3 seat = chair.GetPos("sit", false);
            Vector3 pos = who.tf.position;
            // They walk onto the seat themselves, the way the game's own Sit does. Nobody is moved here: a
            // person put somewhere by hand is put straight back by the game's pathfinding.
            if (Vector2.Distance(seat, pos) > 0.7f)
            {
                Plugin.Say(who.strName + " is not on " + chair.strName + " yet: " + Vector2.Distance(seat, pos).ToString("0.00") + " tiles from the seat");
                return false;
            }
            Plugin.Say(who.strName + " sits in " + chair.strName);
            Vector3 turn = who.tf.eulerAngles;
            turn.z = chair.tf.rotation.eulerAngles.z;
            who.tf.eulerAngles = turn;
            chair.SetCondAmount("IsOccupied", 1.0);
            Seated[who] = chair;
            Idle.Remove(who);
            return true;
        }

        internal static void Stand(CondOwner who)
        {
            CondOwner chair;
            if (who != null && Seated.TryGetValue(who, out chair))
            {
                if (chair != null && chair.GetCondAmount("IsOccupied") > 0.0) chair.ZeroCondAmount("IsOccupied");
                Seated.Remove(who);
            }
            Idle.Remove(who);
        }

        /// <summary>Frees the chair once the session is over or they have moved off it.</summary>
        internal static void Tidy()
        {
            if (Seated.Count == 0 && Heading.Count == 0) return;
            foreach (CondOwner who in new List<CondOwner>(Seated.Keys))
            {
                CondOwner chair = Seated[who];
                if (who == null || chair == null || who.tf == null || chair.tf == null || who.HasCond("IsDead"))
                {
                    Stand(who);
                    continue;
                }
                if (Vector2.Distance(chair.GetPos("sit", false), who.tf.position) > 0.8f)
                {
                    Interaction doing = who.GetInteractionCurrent();
                    Plugin.Say(who.strName + " is off the seat (" + Vector2.Distance(chair.GetPos("sit", false), who.tf.position).ToString("0.00") + " tiles), doing " + (doing != null ? doing.strName + " at point " + doing.strTargetPoint : "nothing"));
                    Stand(who);
                    continue;
                }
                bool busy = InSession(who.GetInteractionCurrent());
                if (!busy && who.aQueue != null) foreach (Interaction q in who.aQueue) if (InSession(q)) { busy = true; break; }
                int idle;
                Idle.TryGetValue(who, out idle);
                idle = busy ? 0 : idle + 1;
                if (idle >= 4) { Plugin.Say(who.strName + " gets up: session over"); Stand(who); }          // two seconds with no session: they are done
                else Idle[who] = idle;
            }
            foreach (CondOwner who in new List<CondOwner>(Heading.Keys))
            {
                // On the seat and at their session: sitting, from now, not from the end of the first stage.
                CondOwner goal = Heading[who];
                if (who != null && goal != null && who.tf != null && goal.tf != null && InSession(who.GetInteractionCurrent())
                    && Vector2.Distance(goal.GetPos("sit", false), who.tf.position) <= 0.7f && Sit(who, goal))
                {
                    Heading.Remove(who);
                    continue;
                }
                bool still = false;
                if (who != null)
                {
                    if (InSession(who.GetInteractionCurrent())) still = true;
                    else if (who.aQueue != null) foreach (Interaction q in who.aQueue) if (InSession(q)) { still = true; break; }
                }
                if (!still) Heading.Remove(who);
            }
        }
    }

    /// <summary>On starting a session at a terminal or TV, head for a free chair in reach of it.</summary>
    [HarmonyPatch(typeof(CondOwner), "QueueInteraction")]
    internal static class HeadForChair
    {
        private static void Prefix(CondOwner __instance, CondOwner objTarget, Interaction objInteraction)
        {
            try
            {
                if (!Plugin.Enabled.Value || objInteraction == null || __instance == null) return;
                Kind kind = Seats.KindOf(objInteraction.strName, objTarget);
                if (kind == Kind.None) return;
                if (objInteraction.strTargetPoint != "use")
                {
                    Plugin.Say(__instance.strName + " " + objInteraction.strName + " has point " + (objInteraction.strTargetPoint ?? "none") + ": left alone");
                    return;            // only walks to the device
                }
                // The game has its own way of putting someone on a seat: an action can name a spot to be placed
                // on as it starts, which is how its own Sit works. Every stage of the session is given the chair's
                // seat as that spot, and enough reach that being on the seat counts as being at the device, so
                // nobody walks back and forth between stages.
                CondOwner chair;
                if (!Seats.Seated.TryGetValue(__instance, out chair) || chair == null)
                {
                    if (!Seats.Heading.TryGetValue(__instance, out chair) || chair == null)
                    {
                        if (Seats.Brief(objInteraction.strName))
                        {
                            Plugin.Say(__instance.strName + " " + objInteraction.strName + ": over in a moment, done standing");
                            return;
                        }
                        chair = Seats.Find(__instance, objTarget, kind);
                        if (chair == null) { Plugin.Say(__instance.strName + " " + objInteraction.strName + ": no free chair in reach of " + objTarget.strName); return; }   // stand, as the game does
                        Seats.Heading[__instance] = chair;
                        Plugin.Say(__instance.strName + " " + objInteraction.strName + ": will sit in " + chair.strName);
                    }
                }
                Seats.ById[chair.strID] = chair;
                float apart = Vector2.Distance(chair.GetPos("sit", false), objTarget.GetPos("use", false));
                objInteraction.strTeleport = Seats.SeatPrefix + chair.strID;
                objInteraction.fTargetPointRange = Mathf.Max(objInteraction.fTargetPointRange, Mathf.Ceil(apart) + 1.5f);
                // Already in the chair: nowhere to walk to. A chair's tile is not one the game lets anyone stand
                // on, so any walk it works out from there begins by stepping off the chair. With no spot to
                // reach, the game skips the walk altogether and the next stage starts where they sit.
                CondOwner sat;
                if (Seats.Seated.TryGetValue(__instance, out sat) && sat == chair && __instance.tf != null
                    && Vector2.Distance(chair.GetPos("sit", false), __instance.tf.position) <= 0.8f)
                    objInteraction.strTargetPoint = null;
            }
            catch (Exception e) { Plugin.Once("Choosing a chair failed", e); }
        }
    }

    /// <summary>
    /// The next stage of a session is not always queued the ordinary way: the game also takes it straight from
    /// the stage that just ended and works out a walk for it there and then. Whichever way it comes, someone
    /// already in the chair has nowhere to walk to.
    /// </summary>
    [HarmonyPatch]
    internal static class StaySeated
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            foreach (string name in new[] { "CheckWalk", "CheckWalkDeferred" })
            {
                System.Reflection.MethodInfo m = AccessTools.Method(typeof(CondOwner), name);
                if (m != null) yield return m;
            }
        }

        private static void Prefix(CondOwner __instance, Interaction objInteraction)
        {
            try
            {
                if (!Plugin.Enabled.Value || __instance == null || objInteraction == null || objInteraction.strTargetPoint != "use") return;
                CondOwner chair;
                if (!Seats.Seated.TryGetValue(__instance, out chair) || chair == null || __instance.tf == null) return;
                if (!Seats.InSession(objInteraction)) return;
                if (Vector2.Distance(chair.GetPos("sit", false), __instance.tf.position) > 0.8f) return;
                Seats.ById[chair.strID] = chair;
                objInteraction.strTeleport = Seats.SeatPrefix + chair.strID;
                objInteraction.strTargetPoint = null;
            }
            catch (Exception e) { Plugin.Once("Staying seated failed", e); }
        }
    }

    /// <summary>A target point naming a chair is that chair's own "use" spot, whatever device asks.</summary>
    [HarmonyPatch(typeof(CondOwner), "GetPos", new[] { typeof(string), typeof(bool) })]
    internal static class ChairPoint
    {
        private static bool Prefix(CondOwner __instance, string strPointName, bool bIgnoreParent, ref Vector2 __result)
        {
            if (strPointName == null) return true;
            bool seat = strPointName.StartsWith(Seats.SeatPrefix, StringComparison.Ordinal);
            if (!seat && !strPointName.StartsWith(Seats.PointPrefix, StringComparison.Ordinal)) return true;
            CondOwner chair;
            if (Seats.ById.TryGetValue(strPointName.Substring((seat ? Seats.SeatPrefix : Seats.PointPrefix).Length), out chair) && chair != null && chair.tf != null)
                __result = chair.GetPos(seat ? "sit" : "use", false);
            else
                __result = __instance.GetPos("use", bIgnoreParent);         // chair gone: the device's own spot
            return false;
        }
    }

    /// <summary>Arriving to start the session: sit down. Session over: the chair is freed by the tidy-up.</summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class SitDown
    {
        private static void Prefix(Interaction __instance, bool isCancelIa)
        {
            try
            {
                if (isCancelIa || !Plugin.Enabled.Value || __instance == null) return;
                CondOwner who = __instance.objUs;
                CondOwner chair;
                if (who == null || !Seats.Heading.TryGetValue(who, out chair)) return;
                if (!Seats.InSession(__instance)) return;
                Seats.Heading.Remove(who);
                Seats.Sit(who, chair);
            }
            catch (Exception e) { Plugin.Once("Sitting down failed", e); }
        }
    }

    /// <summary>Seated, a session's stages play the sitting pose rather than standing ones.</summary>
    [HarmonyPatch(typeof(Interaction), "GetAnim")]
    internal static class SittingPose
    {
        private static void Prefix(Interaction __instance, CondOwner co)
        {
            try
            {
                if (!Plugin.Enabled.Value || __instance == null) return;
                CondOwner who = __instance.objUs;
                if (who == null || (co != null && co != who) || !Seats.Seated.ContainsKey(who)) return;
                if (!Seats.InSession(__instance)) return;
                __instance.strAnim = "Sitting";
                __instance.strIdleAnim = "Sitting";
            }
            catch (Exception e) { Plugin.Once("Sitting pose failed", e); }
        }
    }
}
