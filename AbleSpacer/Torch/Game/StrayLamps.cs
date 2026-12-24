using System;
using System.Collections.Generic;
using HarmonyLib;
using Ostranauts.Core.Models;

namespace AbleSpacer
{
    /// <summary>
    /// Work lamps left in a slot that is no longer in the game. A mod that clips a lamp to a suit adds a slot for it
    /// (Hands Free Lamp's is "beltlamp"); people aboard stations end up wearing them too. With that mod gone the game makes
    /// the lamp, cannot slot it (Ship.SpawnItems: SlotItem fails, "continue"), and leaves it drawn at its wearer's place on
    /// their own ship's grid, whichever ship is on the screen: lamps hanging in space. Here, once a ship's things are made,
    /// such a lamp goes into a pocket, a clip or a bag its wearer has on, or, with no room for it, is taken out of the game.
    /// Only a work lamp, only in a slot the game's data does not have: with the mod back, nothing here applies.
    /// </summary>
    [HarmonyPatch(typeof(Ship), "SpawnItems")]
    internal static class StrayLamps
    {
        private static readonly AccessTools.FieldRef<Ship, DictionaryArray<string, CondOwner>> Aboard = AccessTools.FieldRefAccess<Ship, DictionaryArray<string, CondOwner>>("mapICOs");

        /// <summary>A work lamp, saved in a slot there is no longer any such thing as.</summary>
        internal static bool Stray(string item, string slot)
        {
            return !string.IsNullOrEmpty(slot) && item != null && item.IndexOf("WorkLamp", StringComparison.Ordinal) >= 0
                && DataHandler.dictSlots != null && DataHandler.dictSlots.Count > 0 && !DataHandler.dictSlots.ContainsKey(slot);
        }

        private static void Postfix(Ship __instance, List<JsonItem> aItemsPlusCrew, bool bTemplateOnly)
        {
            if (bTemplateOnly || aItemsPlusCrew == null) return;
            int kept = 0, gone = 0;
            try
            {
                DictionaryArray<string, CondOwner> aboard = Aboard(__instance);
                foreach (JsonItem i in aItemsPlusCrew)
                {
                    if (i == null || i.strSlotParentID == null || i.strName == null || i.strName.IndexOf("WorkLamp", StringComparison.Ordinal) < 0) continue;
                    CondOwner lamp, suit;
                    if (aboard.ContainsKey(i.strID) || !DataHandler.mapCOs.TryGetValue(i.strID, out lamp) || lamp == null || lamp.bDestroyed) continue;
                    if (lamp.objCOParent != null || lamp.jCOS == null || !Stray(i.strName, lamp.jCOS.strSlotName)) continue;
                    if (aboard.ContainsKey(i.strSlotParentID) && aboard.TryGetValue(i.strSlotParentID, out suit) && suit != null && Stow(suit, lamp)) { aboard[lamp.strID] = lamp; kept++; }
                    else { lamp.Destroy(); gone++; }
                }
            }
            catch (Exception e) { Plugin.Once("Putting away work lamps left by a removed mod failed", e); }
            if (kept + gone > 0) Plugin.Log.LogInfo("Work lamps in a slot no mod provides any more, aboard " + __instance.strRegID + ": " + kept + " put in a pocket or bag, " + gone + " removed.");
        }

        /// <summary>Into the suit's pockets, or failing that into anything else its wearer has on; never a hand.</summary>
        private static bool Stow(CondOwner suit, CondOwner lamp)
        {
            if (suit.AddCO(lamp, false, true, false) == null) return true;
            CondOwner wearer = suit.objCOParent;
            if (wearer == null) return false;
            foreach (Slot s in wearer.GetSlots(false))
                if (s != null && !s.bHoldSlot && s.AddCO(lamp, false, true, false) == null) return true;
            return false;
        }
    }
}
