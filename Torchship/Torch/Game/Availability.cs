using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>Where Torchship's equipment turns up besides the shops that sell gas canisters: in the lists that gave stock coolers.</summary>
    internal static class Availability
    {
        /// <summary>
        /// The two loot lists through which the game gives a loose stock cooler, and what they give now: a cooler and the
        /// radiator that goes with it. The furnishings kiosks and the damaged parts in the scrap kiosks all name these lists
        /// and not the part, so a kiosk that sold six coolers sells six pairs.
        /// </summary>
        internal static readonly KeyValuePair<string, string[]>[] CoolerLists =
        {
            new KeyValuePair<string, string[]>("ItmCooler01OffLoose", new[] { "ItmTsCoolerStdOffLoose=1.0x1", "ItmTsRadiator5w450Loose=1.0x1" }),
            new KeyValuePair<string, string[]>("ItmCooler01DmgLoose", new[] { "ItmTsCoolerStdDmgLoose=1.0x1", "ItmTsRadiator5w450DmgLoose=1.0x1" }),
        };

        /// <summary>Called once the equipment is made.</summary>
        internal static void Define()
        {
            try
            {
                List<string> missing = new List<string>();
                foreach (KeyValuePair<string, string[]> l in CoolerLists)
                {
                    Loot list;
                    if (DataHandler.dictLoot.TryGetValue(l.Key, out list) && list != null) list.aCOs = l.Value;
                    else missing.Add(l.Key);
                }
                if (missing.Count > 0) Plugin.Log.LogWarning("These lists are not in the game's data, so stock coolers are still in them: " + string.Join(", ", missing.ToArray()) + ".");
            }
            catch (Exception e) { Report.Once("Putting Torchship's equipment in the game's lists failed", e); }
        }
    }
}
