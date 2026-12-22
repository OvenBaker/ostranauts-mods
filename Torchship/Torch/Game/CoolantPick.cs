using System;
using System.Collections.Generic;
using HarmonyLib;
using Ostranauts.UI.MegaToolTip;
using Ostranauts.UI.Quickbar.Models;

namespace Torchship
{
    /// <summary>
    /// Which radiator a wall cooler runs on, picked by hand from its menu: an action for each radiator in reach, named by
    /// where it stands, and the way back to automatic. A crew member walks to the cooler and sets it, as with any panel. The
    /// radiator lights up, the way the game lights what is selected, while its cooler is selected or its action is pointed at.
    /// </summary>
    internal static class CoolantPick
    {
        private static CondOwner lit;
        private static GUIQuickActionButton pointed;

        /// <summary>The cooler's menu is being made: add a line for each radiator it can have.</summary>
        private static void Add(CondOwner crew, CondOwner co, List<AvailableActionDTO> menu)
        {
            // Only where its own control panel is offered: a crew member the game is asking something else, or who cannot act, gets no more.
            AvailableActionDTO panel = menu.Find(a => a.Matches("GUICooler"));
            if (panel == null) return;
            bool automatic;
            List<Coolant.Offer> offers = Coolant.Offers(co, out automatic);
            if (offers == null) return;
            for (int i = automatic ? 0 : 1; i <= Math.Min(CoolantParts.Picks, offers.Count); i++)
            {
                Interaction ia = DataHandler.GetInteraction(CoolantParts.PickAction + (i == 0 ? "Auto" : i.ToString()));
                if (ia == null) return;
                ia.objUs = crew;
                ia.objThem = co;
                ia.bManual = true;
                if (i > 0)
                {
                    ia.obj3rd = offers[i - 1].Radiator;     // saved with the action, so it survives a save on the way there
                    ia.strTitle = offers[i - 1].Title;
                }
                if (ia.Triggered(crew, co, false, true)) menu.Add(new AvailableActionDTO(ia, false) { IsClickable = panel.IsClickable });
            }
        }

        /// <summary>One of them has been carried out.</summary>
        internal static void Done(Interaction ia)
        {
            if (ia.strName == CoolantParts.PickAction + "Auto") Coolant.Pick(ia.objThem, null);
            else if (ia.obj3rd != null) Coolant.Pick(ia.objThem, ia.obj3rd);
        }

        /// <summary>Every frame: light the radiator that is pointed at in a cooler's menu, or the selected cooler's own.</summary>
        internal static void Tick()
        {
            CondOwner selected = GUIMegaToolTip.Selected, want = null;
            Interaction ia = pointed != null && pointed.isActiveAndEnabled ? pointed.IA : null;
            if (ia != null) want = ia.obj3rd;
            else pointed = null;
            if (want == null && selected != null) want = Coolant.Linked(selected);
            if (want == selected) want = null;                  // the game lights that one itself
            if (want == lit && (lit == null || lit.Highlight)) return;
            if (lit != null && lit != want && lit != selected && !lit.bDestroyed) lit.SetHighlight(0f);
            lit = want;
            if (lit != null) lit.SetHighlight(1f);
        }

        [HarmonyPatch(typeof(CrewSim), "GetAvailActionsForCO")]
        internal static class Menu
        {
            private static void Postfix(CondOwner coUs, CondOwner coTarget, List<AvailableActionDTO> __result)
            {
                try { if (coUs != null && coTarget != null && __result != null && coTarget.HasCond(CoolantParts.AnyPart)) Add(coUs, coTarget, __result); }
                catch (Exception e) { Report.Once("A cooler's menu has no radiators to pick from", e); }
            }
        }

        [HarmonyPatch(typeof(GUIQuickActionButton), "OnPointerEnter")]
        internal static class Pointed
        {
            private static void Postfix(GUIQuickActionButton __instance)
            {
                if (__instance.IA != null && __instance.IA.strName != null && __instance.IA.strName.StartsWith(CoolantParts.PickAction, StringComparison.Ordinal)) pointed = __instance;
            }
        }

        [HarmonyPatch(typeof(GUIQuickActionButton), "OnPointerExit")]
        internal static class Left
        {
            private static void Postfix(GUIQuickActionButton __instance) { if (pointed == __instance) pointed = null; }
        }
    }
}
