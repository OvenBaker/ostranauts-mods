using System;
using HarmonyLib;

namespace Torchship
{
    /// <summary>
    /// A fitted part that works has the normal map of its worn picture once it is more than half worn, and its own again when it
    /// has been mended to less than 0.4 of the way; between the two it keeps the one it has, so it cannot flicker. The worn picture
    /// itself the game lays over the part's own as it wears (Item.VisualizeOverlays, by strImgDamaged), so only the normal is ours to change.
    ///
    /// It goes by the game's own call for showing a part's wear: made when a part is made or read from a save, when its damage
    /// has changed, and when it is mended or changes form; not every frame. A part starts with its own normal, so one read from a save
    /// between the two marks has that. CoolantParts.Form and ConsoleParts say which parts have a worn one.
    /// </summary>
    [HarmonyPatch(typeof(Item), "VisualizeOverlays")]
    internal static class WornNormals
    {
        internal const double On = 0.5, Off = 0.4;

        private static readonly AccessTools.FieldRef<Item, string> Shown = AccessTools.FieldRefAccess<Item, string>("strImgNormOverride");

        private static void Postfix(Item __instance)
        {
            JsonItemDef own = __instance.jid;
            string worn;
            if (own == null || own.strName == null || !Equipment.WornNormal.TryGetValue(own.strName, out worn)) return;
            try { Show(__instance, own, worn); }
            catch (Exception e) { Report.Once("Changing a worn part's normal map failed", e); }
        }

        private static void Show(Item item, JsonItemDef own, string worn)
        {
            CondOwner co = item.CO;
            if (co == null || item.rend == null) return;
            string now = Shown(item);
            bool has = now == worn;
            if (item.ImgOverride != own.strImg || !has && now != own.strImgNorm) return;        // something else has dressed it: left alone
            double max = co.GetCondAmount("StatDamageMax"), share = max > 0.0 ? co.GetCondAmount("StatDamage") / max : 0.0;
            if (!has && share > On) item.SetAlt(own.strImg, worn, own.strImgDamaged, own.strDmgColor);
            else if (has && share < Off) item.SetAlt(null, null);
        }
    }
}
