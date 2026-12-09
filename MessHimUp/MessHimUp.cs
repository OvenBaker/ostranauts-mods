// Mess Him Up: one command puts a crew member into a fight with someone and lets the game's own
// combat AI pick every move, so a brawl does not have to be clicked through blow by blow.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MessHimUp
{
    [BepInPlugin(Guid, "Mess Him Up", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.messhimup";
        public const string Version = "0.1.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, Defend, TakeOver, NoPause;
        private static readonly HashSet<string> Reported = new HashSet<string>();
        private float next;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true,
                "Offer the command on people. Off: nothing is offered, and fights already handed over are dropped.");
            Defend = Config.Bind("General", "Defend", false,
                "Let the fighter also choose to block or dodge. Off: attacks, takedowns and getting back up only.");
            TakeOver = Config.Bind("General", "TakeOver", true,
                "Giving the fighter any other order from the right-click menu, including walking somewhere, calls the fight off.");
            NoPause = Config.Bind("General", "NoPause", true,
                "While the crew member you have selected is in a handed-over fight, the game does not pause after each of their moves or each attack on them.");
            new Harmony(Guid).PatchAll();
            Log.LogInfo("Mess Him Up " + Version + " loaded.");
        }

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            try { Brawl.Offer(); }
            catch (Exception e) { Once("Offering the command failed", e); }
        }

        internal static void Once(string what, Exception e)
        {
            if (Reported.Add(what)) Log.LogError(what + ": " + e);
        }
    }

    /// <summary>
    /// The standing instruction to fight one person. The game runs a character's pledges whenever
    /// they have nothing queued, which is exactly when the next move is wanted. The game's own
    /// combat pledge cannot be used for this: it removes itself from whoever the player has selected.
    /// </summary>
    public class PledgeBrawl : Pledge2
    {
        private int stuck;
        private double last;

        public override bool IsEmergency() { return false; }
        public override bool Finished() { return false; }

        public override IEnumerator Do(IteratorResult result)
        {
            CondOwner us = Us, them = Them;
            if (us == null) yield break;
            double now = StarSystem.fEpoch;
            // Left over from long ago (knocked out, or a save from another day): not a fight any more.
            bool stale = last > 0.0 && now - last > 600.0;
            last = now;
            string why = stale ? "" : Brawl.Over(us, them);
            if (why == null && !Plugin.Enabled.Value) why = "";
            if (why != null)
            {
                Brawl.End(us, this, why);
                yield break;
            }
            Interaction move = null;
            try { move = Brawl.Move(us, them); }
            catch (Exception e) { Plugin.Once("Choosing a move failed", e); }
            bool queued = move != null && move.objUs != null && move.objUs.QueueInteraction(move.objThem, move);
            if (queued) { stuck = 0; result.Value = true; yield break; }
            // Nothing possible this turn: too tired, no way through. Give it a while, then stop.
            if (++stuck > 40) Brawl.End(us, this, us.ShortName + " cannot get at " + them.ShortName + " and gives up.");
        }
    }

    internal static class Brawl
    {
        internal const string PledgeName = "MhuBrawl";
        internal const string PledgeType = "mhubrawl";
        internal const string Him = "ACTMhuHim", Her = "ACTMhuHer", Them = "ACTMhuThem", It = "ACTMhuIt", Off = "ACTMhuCallOff";
        private static readonly string[] Commands = { Him, Her, Them, It };

        private static CondTrigger down;
        private static bool made;

        private static readonly MethodInfo Prepare =
            AccessTools.Method(typeof(DataHandler), "PrepareInflectedString", new[] { typeof(object), typeof(string) });

        /// <summary>Makes the pledge and the menu actions, if the game's data is loaded and they are missing.</summary>
        internal static bool Ready()
        {
            if (DataHandler.dictInteractions == null || DataHandler.dictPledges == null) return false;
            if (made && DataHandler.dictInteractions.ContainsKey(Off) && DataHandler.dictPledges.ContainsKey(PledgeName)) return true;
            JsonInteraction order;
            if (!DataHandler.dictInteractions.TryGetValue("ACTCancelTaskThem", out order) || order == null) return false;

            FieldInfo types = AccessTools.Field(typeof(PledgeFactory), "dictTypes");
            Dictionary<string, Type> known = types != null ? types.GetValue(null) as Dictionary<string, Type> : null;
            if (known == null) return false;
            known[PledgeType] = typeof(PledgeBrawl);
            DataHandler.dictPledges[PledgeName] = new JsonPledge
            {
                strName = PledgeName, strNameFriendly = "Mess him up", strType = PledgeType,
                strIATrigger = "PLGCombatTrigger", nPriority = 10
            };

            const string tip = "Hands this fight to the crew member: they keep attacking, choosing their own moves, until the target is down or gives up. Any other order calls it off.";
            Add(Command(order, Him, "Mess Him Up", tip));
            Add(Command(order, Her, "Mess Her Up", tip));
            Add(Command(order, Them, "Mess Them Up", tip));
            Add(Command(order, It, "Mess It Up", tip));
            JsonInteraction off = Command(order, Off, "Call Off the Fight", "Stops the crew member attacking. What happens next is up to the other party.");
            off.strDesc = "[us] [backs] off from [them].";
            off.CTTestThem = null;
            Add(off);
            made = true;
            return true;
        }

        private static JsonInteraction Command(JsonInteraction order, string name, string title, string tip)
        {
            JsonInteraction mine = order.Clone();
            mine.strName = name;
            mine.strTitle = title;
            mine.strDesc = "[us] [goes] for [them].";
            mine.strTooltip = tip;
            mine.strActionGroup = "Fight";
            mine.strColor = "StatusRed";
            mine.CTTestUs = "TIsHumanAwake";
            mine.CTTestThem = "TIsValidMeleeTarget";
            mine.bHumanOnly = true;             // only whoever the player has selected, and never picked by idle AI
            mine.aInverse = new string[0];
            return mine;
        }

        private static void Add(JsonInteraction mine)
        {
            DataHandler.dictInteractions[mine.strName] = mine;
            try
            {
                if (Prepare == null) return;
                if (!string.IsNullOrEmpty(mine.strDesc)) Prepare.Invoke(null, new object[] { mine, mine.strDesc });
                if (!string.IsNullOrEmpty(mine.strTooltip)) Prepare.Invoke(null, new object[] { mine, mine.strTooltip });
            }
            catch (Exception e) { Plugin.Once("Preparing an action's text failed", e); }
        }

        /// <summary>The fight this crew member has been handed, against this person or anyone.</summary>
        internal static PledgeBrawl Find(CondOwner us, CondOwner them = null)
        {
            if (us == null || us.dictPledges == null) return null;
            foreach (List<Pledge2> tier in us.dictPledges.Values)
                for (int i = 0; i < tier.Count; i++)
                {
                    PledgeBrawl b = tier[i] as PledgeBrawl;
                    if (b != null && (them == null || b.Them == them)) return b;
                }
            return null;
        }

        /// <summary>
        /// Keeps the right command on everyone the selected crew member could reach: the command to
        /// start on people they are not fighting, the one to stop on the person they are.
        /// </summary>
        internal static void Offer()
        {
            if (CrewSim.objInstance == null || !Ready()) return;
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew == null || crew.ship == null) return;
            PledgeBrawl mine = Plugin.Enabled.Value ? Find(crew) : null;
            CondOwner target = mine != null ? mine.Them : null;
            List<CondOwner> people = crew.ship.GetPeople(true);
            for (int i = 0; i < people.Count; i++)
            {
                CondOwner p = people[i];
                if (p == null || p.aInteractions == null) continue;
                string want = !Plugin.Enabled.Value || p == crew ? null : p == target ? Off : p.IsRobot ? It : p.HasCond("IsMale") ? Him : p.HasCond("IsFemale") ? Her : Them;
                Set(p, Off, want == Off);
                for (int c = 0; c < Commands.Length; c++) Set(p, Commands[c], want == Commands[c]);
            }
        }

        private static void Set(CondOwner p, string name, bool on)
        {
            bool has = p.aInteractions.Contains(name);
            if (on && !has) p.aInteractions.Add(name);
            else if (!on && has) p.aInteractions.Remove(name);
        }

        internal static void Start(CondOwner us, CondOwner them)
        {
            if (us == null || them == null || us == them || !Ready()) return;
            PledgeBrawl old = Find(us);
            if (old != null) us.RemovePledge(old);
            Pledge2 pledge = PledgeFactory.Factory(us, DataHandler.dictPledges[PledgeName], them);
            if (pledge == null) { Plugin.Log.LogWarning("Could not hand over the fight: the pledge was refused."); return; }
            us.AddPledge(pledge);
            Say(us, us.ShortName + " goes for " + them.ShortName + ".", "Bad");
            Plugin.Log.LogInfo(us.strName + " set on " + them.strName);
        }

        internal static void End(CondOwner us, PledgeBrawl brawl, string why)
        {
            if (us == null) return;
            if (brawl == null) brawl = Find(us);
            if (brawl == null) return;
            us.RemovePledge(brawl);
            if (!string.IsNullOrEmpty(why)) Say(us, why, "Neutral");
        }

        /// <summary>Why the fight is finished, or null if it is not.</summary>
        internal static string Over(CondOwner us, CondOwner them)
        {
            if (them == null || them.ship == null || them.ship.LoadState <= Ship.Loaded.Shallow) return us.ShortName + " has lost sight of the target.";
            if (down == null) down = DataHandler.GetCondTrigger("TIsCombatNeutralized");
            if (down != null && down.Triggered(us)) return "";
            if (!them.bAlive) return them.ShortName + " is dead.";
            if (down != null && down.Triggered(them)) return them.ShortName + " is done. " + us.ShortName + " stops.";
            return null;
        }

        /// <summary>The next move, chosen the way the game's own combat AI chooses when it decides to fight.</summary>
        internal static Interaction Move(CondOwner us, CondOwner them)
        {
            Interaction fight = DataHandler.GetInteraction(us.IsRobot ? "PLGCombatRobotFight" : "PLGCombatFight");
            if (fight == null) return null;
            List<string> moves = new List<string>(fight.aInverse ?? new string[0]);
            if (Plugin.Defend.Value)
            {
                moves.Add("ACTCombatBlock,[us],[them]");
                moves.Add("ACTCombatDodge,[us],[them]");
            }
            if (us.aAttackIAs != null)
                foreach (string attack in us.aAttackIAs) moves.Insert(0, attack + ",[us],[them]");
            fight.aInverse = moves.ToArray();
            fight.objUs = us;
            fight.objThem = them;
            return fight.GetReply();
        }

        internal static void Say(CondOwner crew, string text, string colour)
        {
            if (crew != null) crew.LogMessage(text, colour, crew.strID);
        }

        internal static IEnumerator Nothing() { yield break; }
    }

    /// <summary>Make the actions as soon as the game has read its own, so a save holding a fight loads cleanly.</summary>
    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    internal static class Early
    {
        private static void Postfix()
        {
            try { Brawl.Ready(); }
            catch (Exception e) { Plugin.Once("Setting up at load failed", e); }
        }
    }

    /// <summary>The pledge is asked for by name when a save is read; make sure it is there.</summary>
    [HarmonyPatch(typeof(DataHandler), "GetPledge")]
    internal static class PledgeAsked
    {
        private static void Prefix(string strName)
        {
            try { if (strName == Brawl.PledgeName) Brawl.Ready(); }
            catch (Exception e) { Plugin.Once("Restoring the pledge failed", e); }
        }
    }

    /// <summary>Carry out the two commands, and let any other order from the menu call the fight off.</summary>
    [HarmonyPatch(typeof(RadialContextMenuObject), "ProcessInteraction", new[] { typeof(Interaction) })]
    internal static class Clicked
    {
        private static bool Prefix(Interaction interaction)
        {
            try
            {
                if (interaction == null || interaction.strName == null) return true;
                CondOwner us = interaction.objUs ?? CrewSim.GetSelectedCrew();
                string name = interaction.strName;
                if (name.StartsWith("ACTMhu"))
                {
                    if (name == Brawl.Off) Brawl.End(us, null, us != null ? us.ShortName + " backs off." : null);
                    else if (Plugin.Enabled.Value) Brawl.Start(us, interaction.objThem);
                    Brawl.Offer();
                    return false;
                }
                if (Plugin.TakeOver.Value && us != null && Brawl.Find(us) != null)
                    Brawl.End(us, null, us.ShortName + " breaks off.");
            }
            catch (Exception e) { Plugin.Once("Handling a menu order failed", e); }
            return true;
        }
    }

    /// <summary>
    /// While a crew member has been set on someone, the game's own combat AI stays out of it for
    /// them: it would otherwise weigh up fear and morale and might have them back away or run.
    /// </summary>
    [HarmonyPatch(typeof(PledgeCombat), "Do")]
    internal static class StockStaysOut
    {
        private static bool Prefix(PledgeCombat __instance, ref IEnumerator __result)
        {
            try
            {
                if (Brawl.Find(__instance.Us) == null) return true;
                __result = Brawl.Nothing();
                return false;
            }
            catch (Exception e) { Plugin.Once("Standing the game's combat AI down failed", e); return true; }
        }
    }

    [HarmonyPatch(typeof(PledgeCombat), "IsEmergency")]
    internal static class StockStaysOutEmergency
    {
        private static bool Prefix(PledgeCombat __instance, ref bool __result)
        {
            try
            {
                if (Brawl.Find(__instance.Us) == null) return true;
                __result = false;
                return false;
            }
            catch (Exception e) { Plugin.Once("Standing the game's combat AI down failed", e); return true; }
        }
    }

    /// <summary>
    /// The game pauses after every fight move the selected crew member finishes, and on every
    /// attack coming at them. That is what makes a fight a click per blow. Not while the fight
    /// has been handed over.
    /// </summary>
    [HarmonyPatch]
    internal static class NoPauses
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(CrewSim), "TriggerAutoPause");
            yield return AccessTools.Method(typeof(CrewSim), "ScheduleAutoPause");
        }

        private static bool Prefix()
        {
            try { return !(Plugin.NoPause.Value && Plugin.Enabled.Value && Brawl.Find(CrewSim.GetSelectedCrew()) != null); }
            catch (Exception e) { Plugin.Once("Holding off the pause failed", e); return true; }
        }
    }
}
