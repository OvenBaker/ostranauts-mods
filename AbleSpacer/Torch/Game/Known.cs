using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace AbleSpacer
{
    /// <summary>
    /// What is known about whom, on the two screens that say so: the panel for whatever is selected (StatusModule) and the
    /// social screen (GUISocialStatus).
    ///
    /// Stock: both show all there is to know about oneself for one person only, the character the game was begun with
    /// (co == CrewSim.coPlayer). Anyone else acted as is shown to themselves by what they have been told about themselves,
    /// which is nothing, so their own skills are "???". With Crew/KnowThemselves the crew member acted as is that one person
    /// for as long as the screen is being filled in, and no longer.
    ///
    /// Stock too: every step of training ("Training: Fit 25%") is a fact of its own to have been told, and forgotten when the
    /// next one takes its place. With Crew/SeeTraining the player's own character sees their crew's training lines. They are
    /// lent to what the character knows while the screen is filled in and taken back after, so nothing is written to a save.
    /// </summary>
    internal static class Known
    {
        private const string Training = "DcTraining";
        // The lists of what the screens show at all, and under which heading. A line on none of them is dropped without a word.
        private static readonly string[] Sheets = { "CONDSocialGUIFilterDCs", "CONDSocialGUIFilterDCsMTT", "CONDSocialGUIFilterDCStatBars", "CONDSocialGUIFilter", "CONDSocialGUIFilterSkills" };

        /// <summary>Puts a line of ours wherever a stock line like it is shown; with none to go by, under Status.</summary>
        internal static void Show(string like, string ours)
        {
            if (DataHandler.dictLoot == null) return;
            foreach (string sheet in Sheets)
            {
                Loot list;
                if (!DataHandler.dictLoot.TryGetValue(sheet, out list) || list == null || list.aCOs == null) continue;
                if (!(like == null ? sheet == Sheets[0] : list.aCOs.Any(l => Named(l, like))) || list.aCOs.Any(l => Named(l, ours))) continue;
                list.aCOs = list.aCOs.Concat(new[] { ours + "=1.0x1" }).ToArray();
            }
        }

        private static bool Named(string line, string name) { return line != null && line.StartsWith(name + "=", StringComparison.Ordinal); }

        /// <summary>What was changed for one filling-in of a screen, to be put back after it.</summary>
        internal sealed class Loan
        {
            internal CondOwner Player;
            internal List<string> Told, Lent;
        }

        /// <param name="who">The person shown.</param>
        /// <param name="viewer">Whose view of them it is; the same person when they look at themselves.</param>
        internal static Loan Lend(CondOwner who, CondOwner viewer)
        {
            CondOwner player = CrewSim.coPlayer;
            if (who == null || viewer == null || player == null || who == player || who.Company == null || who.Company != player.Company) return null;
            if (who == viewer)
            {
                if (!Plugin.KnowThemselves.Value) return null;
                CrewSim.coPlayer = who;
                return new Loan { Player = player };
            }
            if (!Plugin.SeeTraining.Value || viewer != player || player.socUs == null || who.mapConds == null) return null;
            Relationship theirs = player.socUs.GetRelationship(who.strName);
            if (theirs == null || theirs.aReveals == null) return null;
            List<string> lent = who.mapConds.Keys.Where(c => c.StartsWith(Training, StringComparison.Ordinal) && !theirs.aReveals.Contains(c)).ToList();
            if (lent.Count == 0) return null;
            theirs.aReveals.AddRange(lent);
            return new Loan { Told = theirs.aReveals, Lent = lent };
        }

        internal static void Return(Loan loan)
        {
            if (loan == null) return;
            if (loan.Player != null) CrewSim.coPlayer = loan.Player;
            if (loan.Lent != null) foreach (string c in loan.Lent) loan.Told.Remove(c);
        }
    }

    [HarmonyPatch(typeof(Ostranauts.UI.MegaToolTip.DataModules.StatusModule), "GetConditions")]
    internal static class KnownOnPanel
    {
        private static void Prefix(CondOwner co, out Known.Loan __state)
        {
            __state = null;
            try { __state = Known.Lend(co, CrewSim.GetSelectedCrew()); }
            catch (Exception e) { Plugin.Once("Showing what is known about someone failed", e); }
        }

        private static void Finalizer(Known.Loan __state) { Known.Return(__state); }
    }

    [HarmonyPatch(typeof(GUISocialStatus), "SetData")]
    internal static class KnownOnSocialScreen
    {
        // First person: the side of the screen that is oneself. The other side is the other person as one sees them.
        private static void Prefix(CondOwner coUs, CondOwner coThem, bool bFirstPerson, out Known.Loan __state)
        {
            __state = null;
            try
            {
                if (!bFirstPerson) __state = Known.Lend(coUs, coThem != null ? coThem : CrewSim.coPlayer);
                else if (coUs == CrewSim.GetSelectedCrew()) __state = Known.Lend(coUs, coUs);
            }
            catch (Exception e) { Plugin.Once("Showing what is known about someone failed", e); }
        }

        private static void Finalizer(Known.Loan __state) { Known.Return(__state); }
    }
}
