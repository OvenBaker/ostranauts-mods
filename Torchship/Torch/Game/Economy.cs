using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Torchship
{
    /// <summary>Fusion fuel prices. Everything that prices these by the kilogram asks here.</summary>
    [HarmonyPatch(typeof(GasContainer), "GetGasPrice")]
    internal static class FuelPricePatch
    {
        private static void Postfix(string gas, ref float __result)
        {
            try
            {
                if (gas == null || !Plugin.FuelPrices.Value) return;
                if (gas == "He3") __result = Plugin.PriceHe3.Value;
                else if (gas == "H2") __result = Plugin.PriceHeavyWater.Value;
            }
            catch (Exception) { }
        }
    }

    /// <summary>
    /// When the game wrecks a ship it drains each fuel tank by a random share, none to all. Helium-3 is
    /// held cold and boils off once the ship is dead, so here most tanks keep very little and a few that
    /// stayed sealed keep most of it. Heavy water is left to the game's rule.
    /// </summary>
    [HarmonyPatch(typeof(Ship), "BreakIn")]
    internal static class WreckHeliumPatch
    {
        private const string He3 = "StatSolidHe3";

        private static void Prefix(Ostranauts.Core.Models.DictionaryArray<string, CondOwner> ___mapICOs, out Dictionary<CondOwner, double> __state)
        {
            __state = null;
            try
            {
                if (!Plugin.WreckHelium.Value || ___mapICOs == null) return;
                __state = new Dictionary<CondOwner, double>();
                foreach (CondOwner co in ___mapICOs.Values)
                {
                    if (co == null || !co.HasCond("IsAirtight") || !co.HasCond(He3)) continue;
                    __state[co] = co.GetCondAmount(He3);
                }
            }
            catch (Exception e) { __state = null; Report.Once("Wreck helium survey failed", e); }
        }

        private static void Postfix(Ship __instance, Dictionary<CondOwner, double> __state)
        {
            if (__state == null) return;
            try
            {
                int sealedTanks = 0, tanks = 0;
                foreach (KeyValuePair<CondOwner, double> kv in __state)
                {
                    CondOwner co = kv.Key;
                    if (co == null || co.bDestroyed || kv.Value <= 0.0) continue;
                    bool kept = UnityEngine.Random.value < Plugin.SealedOdds.Value;
                    float low = kept ? Plugin.SealedLeast.Value : 0f;
                    float high = kept ? 1f : Plugin.VentedMost.Value;
                    double want = kv.Value * UnityEngine.Random.Range(Mathf.Min(low, high), high);
                    double change = want - co.GetCondAmount(He3);
                    co.AddCondAmount(He3, change);
                    TorchDrive.FuelChanged(__instance, change);
                    tanks++;
                    if (kept) sealedTanks++;
                }
                if (tanks > 0)
                    Plugin.Log.LogInfo("Wreck " + __instance.strRegID + ": " + tanks + " helium-3 tank(s) left, " + sealedTanks + " still sealed.");
            }
            catch (Exception e) { Report.Once("Wreck helium failed", e); }
        }
    }

    /// <summary>
    /// The refuel kiosk only fills. Here the helium-3 and heavy water rows can also be dragged below what
    /// is aboard, and the station buys the difference back at a share of its selling price.
    /// </summary>
    internal static class FuelBuyback
    {
        internal static readonly List<GUIStationRow> Rows = new List<GUIStationRow>();

        internal static bool Sells(GUIStationRow row)
        {
            return Plugin.FuelBuyback.Value > 0f && row != null && Rows.Contains(row);
        }

        [HarmonyPatch(typeof(GUIStationRefuel), "SetupFields")]
        internal static class Mark
        {
            private static void Postfix(GUIStationRefuel __instance)
            {
                try
                {
                    Rows.Clear();
                    Traverse t = Traverse.Create(__instance);
                    GUIStationRow he = t.Field("rowFuelHe3").GetValue<GUIStationRow>();
                    GUIStationRow d = t.Field("rowFuelH2").GetValue<GUIStationRow>();
                    if (he != null) Rows.Add(he);
                    if (d != null) Rows.Add(d);
                }
                catch (Exception e) { Report.Once("Fuel buy-back setup failed", e); }
            }
        }

        [HarmonyPatch(typeof(GUIStationRow), "OnSliderChanged")]
        internal static class Slide
        {
            private static bool Prefix(GUIStationRow __instance, Slider ___slider, object ___txtPurchased, object ___txtTotal)
            {
                try
                {
                    if (!Sells(__instance) || __instance.nType != 0 || ___slider == null || !(__instance.fMax > 0f)) return true;
                    __instance.fPurchased = __instance.fMax * ___slider.value - __instance.fOnBoard;
                    float price = __instance.fPurchased < 0f ? __instance.fPrice * Plugin.FuelBuyback.Value : __instance.fPrice;
                    __instance.fTotal = __instance.fPurchased * price;
                    Traverse.Create(___txtPurchased).Property("text").SetValue(__instance.fPurchased.ToString("#.00"));
                    Traverse.Create(___txtTotal).Property("text").SetValue(__instance.fTotal.ToString("#.00"));
                    if (__instance.fTotal > __instance.fTotalLast) GUIStationRefuel.bPlayAEUp = true;
                    else if (__instance.fTotal < __instance.fTotalLast) GUIStationRefuel.bPlayAEDown = true;
                    __instance.fTotalLast = __instance.fTotal;
                    return false;
                }
                catch (Exception e) { Report.Once("Fuel buy-back slider failed", e); return true; }
            }
        }

        /// <summary>
        /// Takes sold fuel out of the tanks before the game's own routine runs, which only knows how to
        /// fill. The credit goes through the game's ledger as a negative charge on the same line.
        /// </summary>
        [HarmonyPatch(typeof(GUIStationRefuel), "OnSubmit")]
        [HarmonyPriority(Priority.First)]
        internal static class Sell
        {
            private static void Prefix(GUIStationRefuel __instance, Ship ___ship)
            {
                try
                {
                    if (___ship == null || Plugin.FuelBuyback.Value <= 0f || Rows.Count == 0) return;
                    Traverse t = Traverse.Create(__instance);
                    GUIStationRow he = t.Field("rowFuelHe3").GetValue<GUIStationRow>();
                    GUIStationRow d = t.Field("rowFuelH2").GetValue<GUIStationRow>();
                    bool selling = (he != null && he.fPurchased < 0f) || (d != null && d.fPurchased < 0f);
                    if (!selling) return;
                    // If the rest of the bill cannot be paid the game refuses the whole order; then nothing is sold either.
                    CondOwner self = __instance.COSelf;
                    Interaction ia = self == null ? null : self.GetInteractionCurrent();
                    CondOwner buyer = ia == null ? null : ia.objThem;
                    if (buyer == null || self.ship == null) { Cancel(he); Cancel(d); return; }
                    string port = self.ship.strRegID + DataHandler.GetString("GUI_REFUEL_PORT_SUFFIX");
                    float total = t.Method("GetTotal", port, buyer.strID, ___ship.strRegID).GetValue<float>();
                    if ((double)total > buyer.GetCondAmount("StatUSD")) return;
                    Drain(___ship, he, "TIsCanisterLHe02Installed", "StatSolidHe3");
                    // 1.1.0.7 fills both D2O tank sizes through TIsCanisterLHInstalled; before it there was only the one (TIsCanisterLH02Installed).
                    Drain(___ship, d, DataHandler.dictCTs != null && DataHandler.dictCTs.ContainsKey("TIsCanisterLHInstalled") ? "TIsCanisterLHInstalled" : "TIsCanisterLH02Installed", "StatLiqD2O");
                }
                catch (Exception e) { Report.Once("Fuel buy-back sale failed", e); }
            }

            private static void Cancel(GUIStationRow row)
            {
                if (row != null && row.fPurchased < 0f) { row.fPurchased = 0f; row.fTotal = 0f; }
            }

            private static void Drain(Ship ship, GUIStationRow row, string trigger, string cond)
            {
                if (row == null || !(row.fPurchased < 0f)) return;
                double want = -row.fPurchased, taken = 0.0;
                foreach (CondOwner tank in ship.GetICOs1(DataHandler.GetCondTrigger(trigger), true, false, true))
                {
                    if (tank == null) continue;
                    double has = tank.GetCondAmount(cond);
                    double take = Math.Min(has, want - taken);
                    if (take <= 0.0) continue;
                    tank.AddCondAmount(cond, -take);
                    taken += take;
                    if (taken >= want) break;
                }
                TorchDrive.FuelChanged(ship, -taken);
                // Paid for what actually left the tanks, and nothing left for the game's fill loop to do.
                if (row.fPurchased != 0f) row.fTotal = (float)(row.fTotal * (taken / want));
                row.fPurchased = 0f;
            }
        }
    }
}
