// The Approach module as a thing, by Testudo: made as Cruise's is, from the game's Course Plot module, and sold beside it, but
// not by Polaris. Its panel is on the console's right, over the place of Mooring Control and Flight Dynamics.
//
// Its item is ItmNavModApproach and its panel NavModApproach; Approach View's are the same with View after them. A save holds
// the item's name and a console's layout the panel's: neither may change.
using System;
using HarmonyLib;

namespace Torchship.NavMods
{
    internal static class ArriveChip
    {
        internal const string Panel = "NavModApproach", Item = "Itm" + Panel, Dmg = "Dmg", Place = "0.65|0.4|0.9|0.6";
        private const string Words = "A hot-swappable control module by Testudo. Fits the Polaris \"Standard Navigation Console\" (PSNC) and others like it.\n\n"
            + "Takes the ship to whatever ship or station is under the crosshair, at the speed you set, and stops it at the distance you set. Then it turns on the console's station keeping, which goes by your throttle, and lets go. "
            + "Runs on thrusters or lift rotors, whichever the engine mode says. Touch the controls and it lets go. It will not go nearer than 1 km, does not look at what is in the way, and does not ask whether there is gas enough. Testudo recommends asking.";

        internal static bool In(CondOwner nav, bool damagedToo) { return Chip.Has(nav, Panel, damagedToo); }

        /// <summary>Makes the module. Null, or why it could not be.</summary>
        internal static string Make(out int sold)
        {
            return CruiseChip.Make(new CruiseChip.Board { Panel = Panel, Place = Place, Words = Words, Name = "Testudo Navigation Approach Module", Short = "Approach", Price = 440, DmgPrice = 90, Shops = "arrive" }, out sold);
        }
    }

    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    internal static class ArriveChipPatch
    {
        private static void Postfix()
        {
            try
            {
                int sold;
                string why = ArriveChip.Make(out sold);
                if (why != null) Plugin.Log.LogWarning("The Approach module is unavailable: " + why + ".");
                else Plugin.Log.LogInfo("Approach module made; sold by " + sold + " traders.");
            }
            catch (Exception e) { Report.Once("Making the Approach module failed", e); }
        }
    }
}
