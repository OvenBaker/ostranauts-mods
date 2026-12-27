using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Ostranauts.UI.Quickbar.Models;
using UnityEngine;

namespace Larder
{
    /// <summary>
    /// Discard Leftovers, on a fitted fridge of yours: what has spoiled; that and what should be eaten soon; or all the food
    /// in it that spoils. Each is in the menu only while there is something for it, with the number of meals. What is thrown
    /// out is gone, as the wrapper of a meal is in the stock game. Packaged meals and snacks never spoil and are left.
    /// </summary>
    internal static class Leftovers
    {
        internal const string Stem = "LdDiscard", Spoiled = Stem + "Spoiled", Soon = Stem + "Soon", All = Stem + "All", Fitted = "TIsLdFridgeFitted";
        internal static readonly string[] Choices = { Spoiled, Soon, All };
        internal const double Hours = 30.0 / 3600.0;
        private const string Like = "Inventory", Says = "[us] [clears] out [them].";
        private static readonly string[] Titles = { "Discard Leftovers: Spoiled", "Discard Leftovers: Eat Soon", "Discard Leftovers: All" };
        private static readonly string[] Tips =
        {
            "Throw out what has spoiled. Everything else stays.",
            "Throw out what is marked Eat Soon, and what has spoiled.",
            "Throw out every provisions meal and street food in it, fresh ones too. Packaged meals and snacks stay.",
        };

        internal static void Make()
        {
            if (!Plugin.DiscardLeftovers.Value || DataHandler.dictInteractions == null) return;
            try
            {
                JsonInteraction like;
                if (!DataHandler.dictInteractions.TryGetValue(Like, out like) || like == null)
                {
                    Plugin.Log.LogWarning("Discarding leftovers: the game's way of opening a fridge is not as expected; left out.");
                    return;
                }
                DataHandler.dictCTs[Fitted] = new CondTrigger { strName = Fitted, aReqs = new[] { "IsFridge01", "IsInstalled" } };
                for (int i = 0; i < Choices.Length; i++)
                {
                    JsonInteraction ia = Stock.Copy(like);
                    ia.strName = Choices[i];
                    ia.strTitle = Titles[i];
                    ia.strTooltip = Tips[i];
                    ia.strDesc = Says;
                    ia.strRaiseUI = null;
                    ia.fDuration = Hours;
                    ia.CTTestUs = "TIsHumanAwake";
                    ia.CTTestThem = Fitted;
                    ia.bNoRemember = true;                // nobody takes it up by themselves
                    DataHandler.dictInteractions[ia.strName] = ia;
                }
                foreach (JsonCondOwner def in DataHandler.dictCOs.Values)
                    if (def != null && Starts(def, "IsFridge01") && Starts(def, "IsInstalled"))
                        def.aInteractions = (def.aInteractions ?? new string[0]).Union(Choices).ToArray();
            }
            catch (Exception e) { Plugin.Once("Making leftovers discardable failed", e); }
            try { Words(DataHandler.dictInteractions[Spoiled]); }
            catch (Exception e) { Plugin.Once("Preparing the log line for discarding leftovers failed", e); }
        }

        private static bool Starts(JsonCondOwner def, string cond) { return def.aStartingConds != null && def.aStartingConds.Any(c => c != null && c.StartsWith(cond + "=", StringComparison.Ordinal)); }

        /// <summary>The log line is put through the game's own grammar, which has to be told the verb.</summary>
        private static void Words(JsonInteraction ia)
        {
            MethodInfo prepare = AccessTools.Method(typeof(DataHandler), "PrepareInflectedString", new[] { typeof(object), typeof(string) });
            if (prepare == null) return;
            if (DataHandler.dictVerbs != null && !DataHandler.dictVerbs.ContainsKey("clears")) DataHandler.dictVerbs["clears"] = new[] { "clears", "clear" };
            if (!GrammarUtils.inflectedStrings.ContainsKey(Says)) prepare.Invoke(null, new object[] { ia, Says });
        }

        internal static bool Goes(string choice, Keeping.State state)
        {
            return choice == All || state == Keeping.State.Spoiled || (choice == Soon && state == Keeping.State.Soon);
        }

        /// <summary>Every single meal in the fridge this choice would throw out, those inside a stack too.</summary>
        internal static List<CondOwner> Picked(CondOwner fridge, string choice)
        {
            if (fridge == null || fridge.bDestroyed || fridge.objContainer == null) return new List<CondOwner>();
            return fridge.objContainer.GetCOs(true).Where(f => f != null && !f.bDestroyed && Stock.Perishable(f) && Goes(choice, Keeping.Of(f))).ToList();
        }

        internal static bool Offered(CondOwner fridge)
        {
            return Plugin.Enabled.Value && Plugin.DiscardLeftovers.Value && fridge != null && Keeping.Mine(fridge.ship);
        }

        internal static void Clear(CondOwner who, CondOwner fridge, string choice)
        {
            if (!Offered(fridge) || fridge.objContainer == null) return;
            foreach (CondOwner f in fridge.objContainer.GetCOs(true)) Keeping.Touch(f);          // as old as it is now
            HashSet<CondOwner> going = new HashSet<CondOwner>(Picked(fridge, choice));
            int thrown = 0;
            foreach (CondOwner head in going.Select(f => f.coStackHead ?? f).Distinct().ToList()) thrown += Take(head, going);
            if (thrown == 0) return;
            string what = choice == Spoiled ? " spoiled" : "";
            if (who != null) who.LogMessage("Threw out " + thrown + what + (thrown == 1 ? " meal." : " meals."), "Neutral", who.strID);
            Plugin.Log.LogInfo("Discarded " + thrown + " meals from a fridge (" + choice + ").");
        }

        /// <summary>
        /// Takes the marked meals out of one stack and destroys them. A stack can hold both kinds, as meals of different ages
        /// stack while both are fresh: the rest go back in the same slot, the way the game takes one off the top.
        /// </summary>
        private static int Take(CondOwner head, HashSet<CondOwner> going)
        {
            List<CondOwner> all = head.StackAsList, gone = all.Where(going.Contains).ToList(), stay = all.Where(f => !going.Contains(f)).ToList();
            CondOwner holder = head.objCOParent;
            if (gone.Count == 0 || holder == null || holder.objContainer == null) return 0;
            PairXY at = head.pairInventoryXY;
            head.RemoveFromCurrentHome(true);
            if (stay.Count > 0)
            {
                foreach (CondOwner f in gone) { f.aStack.Clear(); f.coStackHead = null; }
                CondOwner left = CondOwner.StackFromList(stay);
                left.tf.position = holder.tf.position;
                holder.objContainer.AddCOSimple(left, at);
                foreach (CondOwner f in gone) f.Destroy();
            }
            else head.Destroy();                          // and everything stacked under it
            holder.objContainer.Redraw();
            return gone.Count;
        }
    }

    /// <summary>The menu offers each only while there is something for it to throw out, and says how much.</summary>
    [HarmonyPatch(typeof(CrewSim), "GetAvailActionsForCO")]
    internal static class LeftoversOffered
    {
        private static void Postfix(CondOwner coTarget, List<AvailableActionDTO> __result)
        {
            try
            {
                if (__result == null || !__result.Any(Ours)) return;
                bool offered = Leftovers.Offered(coTarget);
                foreach (AvailableActionDTO a in __result.Where(Ours).ToList())
                {
                    int n = offered ? Leftovers.Picked(coTarget, a.Ia.strName).Count : 0;
                    if (n == 0) __result.Remove(a);
                    else a.Ia.strTitle += " (" + n + ")";
                }
            }
            catch (Exception e) { Plugin.Once("Looking for leftovers in a fridge failed", e); }
        }

        private static bool Ours(AvailableActionDTO a) { return a != null && a.Ia != null && Array.IndexOf(Leftovers.Choices, a.Ia.strName) >= 0; }
    }

    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class LeftoversCleared
    {
        private static void Postfix(Interaction __instance, bool isCancelIa)
        {
            try
            {
                if (!isCancelIa && __instance != null && Array.IndexOf(Leftovers.Choices, __instance.strName) >= 0) Leftovers.Clear(__instance.objUs, __instance.objThem, __instance.strName);
            }
            catch (Exception e) { Plugin.Once("Throwing out leftovers failed", e); }
        }
    }
}
