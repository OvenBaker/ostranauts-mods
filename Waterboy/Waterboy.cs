// Waterboy: buy water at a station's resupply kiosk, on the same screen as O2 and N2.
// The stock game gives no way to put water back in a sink: the item text says to throw the
// unit away and buy a new one. The kiosk already has a line that does nothing ("blackwater",
// always zero), and already totals it, bills it and takes payment for it. This mod gives that
// line a job.
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Waterboy
{
    [BepInPlugin(Guid, "Waterboy", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.waterboy";
        public const string Version = "0.2.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, Flasks;
        internal static ConfigEntry<float> Price;
        private static readonly HashSet<string> Reported = new HashSet<string>();

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "Sell water at station resupply kiosks.");
            Price = Config.Bind("General", "PricePerLitre", 20f,
                new ConfigDescription("What a station charges for a litre of water. A sink holds 6 L. 0 = free.", new AcceptableValueRange<float>(0f, 1000f)));
            Flasks = Config.Bind("General", "Flasks", true,
                "Also fill flasks, pouches and bottles aboard that are empty or hold only water. Off: sinks only.");
            new Harmony(Guid).PatchAll();
            Log.LogInfo("Waterboy " + Version + " loaded.");
        }

        internal static void Once(string what, Exception e)
        {
            if (Reported.Add(what)) Log.LogError(what + ": " + e);
        }
    }

    internal static class Water
    {
        internal const string RowKey = "rowLifeBlack";
        internal const string LabelKey = "GUI_REFUEL_SERVICE_BLACKWATER";
        internal const string Label = "Potable Water (L)";
        private const string Unit = "LiquidWater";
        internal const float LitresPerUnit = 0.25f;
        private const int UnitsPerSlot = 2;                 // the game stacks water rations two to a slot
        private const string LiquidOnly = "TIsFitContainerLiquid";

        private static CondTrigger sinks, containers;

        /// <summary>Everything on this ship that water can go into: sinks first, then loose containers.</summary>
        internal static List<CondOwner> Stores(Ship ship)
        {
            List<CondOwner> found = new List<CondOwner>();
            if (ship == null) return found;
            if (sinks == null) sinks = new CondTrigger("WbSinks", new[] { "IsSink", "IsInstalled" }, null, null, null);
            foreach (CondOwner s in ship.GetCOs(sinks, false, false, true))
                if (s != null && s.objContainer != null && WaterOnly(s, false)) found.Add(s);
            if (!Plugin.Flasks.Value) return found;
            if (containers == null) containers = new CondTrigger("WbContainers", new[] { "IsContainer" }, null, null, null);
            foreach (CondOwner c in ship.GetCOs(containers, true, false, true))
                if (c != null && !c.HasCond("IsSink") && !found.Contains(c) && WaterOnly(c, true)) found.Add(c);
            return found;
        }

        /// <summary>A container that is empty or has nothing but water in it, and (for loose ones) is made for liquids.</summary>
        private static bool WaterOnly(CondOwner co, bool mustBeLiquidContainer)
        {
            Container box = co.objContainer;
            if (box == null || box.gridLayout == null) return false;
            if (mustBeLiquidContainer && (box.ctAllowed == null || box.ctAllowed.strName != LiquidOnly)) return false;
            foreach (CondOwner inside in box.GetCOs(true))
                if (inside != null && !inside.HasCond("IsWater")) return false;
            return true;
        }

        private static int Capacity(CondOwner co) { return co.objContainer.gridLayout.gridMaxSpace * UnitsPerSlot; }

        private static int Held(CondOwner co)
        {
            int units = 0;
            foreach (CondOwner inside in co.objContainer.GetCOs(true))
                if (inside != null) units += Math.Max(1, inside.StackCount);
            return units;
        }

        /// <summary>Litres aboard and litres the ship could hold.</summary>
        internal static void Measure(Ship ship, out float aboard, out float room)
        {
            int held = 0, cap = 0;
            foreach (CondOwner s in Stores(ship)) { held += Held(s); cap += Capacity(s); }
            aboard = held * LitresPerUnit;
            room = Math.Max(held, cap) * LitresPerUnit;
        }

        /// <summary>Puts this many litres aboard, fullest-first order not mattering: sinks, then the rest.</summary>
        internal static float Deliver(Ship ship, float litres)
        {
            int want = Mathf.RoundToInt(litres / LitresPerUnit), put = 0;
            foreach (CondOwner store in Stores(ship))
            {
                for (int guard = 0; guard < 400 && put < want; guard++)
                {
                    CondOwner water = DataHandler.GetCondOwner(Unit);
                    if (water == null) return put * LitresPerUnit;
                    CondOwner left = store.objContainer.AddCO(water);
                    if (left != null) { left.Destroy(); break; }       // full
                    put++;
                }
                if (put >= want) break;
            }
            return put * LitresPerUnit;
        }
    }

    /// <summary>The kiosk's spare line becomes the water line: what is aboard, what would fit, and a slider to buy.</summary>
    [HarmonyPatch(typeof(GUIStationRefuel), "SetupFields")]
    internal static class KioskRow
    {
        private static readonly FieldInfo Row = AccessTools.Field(typeof(GUIStationRefuel), Water.RowKey);
        private static readonly MethodInfo Update = AccessTools.Method(typeof(GUIStationRefuel), "UpdateFields");

        private static void Prefix()
        {
            try
            {
                if (!Plugin.Enabled.Value) return;
                if (GUIStationRefuel.dictPrices != null) GUIStationRefuel.dictPrices[Water.RowKey] = Plugin.Price.Value;
                if (DataHandler.dictStrings != null) DataHandler.dictStrings[Water.LabelKey] = Water.Label;
            }
            catch (Exception e) { Plugin.Once("Pricing water failed", e); }
        }

        private static void Postfix(GUIStationRefuel __instance, Ship objShip)
        {
            try
            {
                if (!Plugin.Enabled.Value || Row == null || objShip == null) return;
                GUIStationRow row = Row.GetValue(__instance) as GUIStationRow;
                if (row == null) return;
                float aboard, room;
                Water.Measure(objShip, out aboard, out room);
                Action refresh = Update == null ? (Action)null : () => Update.Invoke(__instance, null);
                row.Init(Water.Label, Plugin.Price.Value, 5000f, 0f, aboard, room, 0f, refresh);
                if (refresh != null) refresh();
            }
            catch (Exception e) { Plugin.Once("Setting up the water line failed", e); }
        }
    }

    /// <summary>
    /// The kiosk bills and takes payment for the line itself. What it does not do is deliver
    /// anything, so note what was bought before it runs and put the water aboard after, if it was paid for.
    /// </summary>
    [HarmonyPatch(typeof(GUIStationRefuel), "OnSubmit")]
    internal static class KioskPaid
    {
        private static readonly FieldInfo Row = AccessTools.Field(typeof(GUIStationRefuel), Water.RowKey);
        private static readonly FieldInfo ShipField = AccessTools.Field(typeof(GUIStationRefuel), "ship");

        internal struct Order { public Ship Ship; public float Litres, Cost; public double Funds; public CondOwner Payer; }

        private static void Prefix(GUIStationRefuel __instance, out Order __state)
        {
            __state = new Order();
            try
            {
                if (!Plugin.Enabled.Value || Row == null || ShipField == null) return;
                GUIStationRow row = Row.GetValue(__instance) as GUIStationRow;
                Ship ship = ShipField.GetValue(__instance) as Ship;
                if (row == null || ship == null || row.fPurchased <= 0f) return;
                Interaction current = __instance.COSelf != null ? __instance.COSelf.GetInteractionCurrent() : null;
                CondOwner payer = current != null ? current.objThem : null;
                __state = new Order { Ship = ship, Litres = row.fPurchased, Cost = row.fTotal, Payer = payer, Funds = payer != null ? payer.GetCondAmount("StatUSD") : 0.0 };
            }
            catch (Exception e) { Plugin.Once("Reading the water order failed", e); }
        }

        private static readonly MethodInfo Setup = AccessTools.Method(typeof(GUIStationRefuel), "SetupFields");

        private static void Postfix(GUIStationRefuel __instance, Order __state)
        {
            try
            {
                if (__state.Ship == null || __state.Litres <= 0f) return;
                // The kiosk refuses the whole bill if it cannot be paid. Paid means money left the account.
                bool paid = __state.Cost <= 0f || (__state.Payer != null && __state.Payer.GetCondAmount("StatUSD") < __state.Funds - 0.001);
                if (!paid) return;
                float put = Water.Deliver(__state.Ship, __state.Litres);
                Plugin.Log.LogInfo("Delivered " + put.ToString("0.##") + " L of " + __state.Litres.ToString("0.##") + " L bought for " + __state.Ship.strRegID);
                if (__state.Payer != null)
                    __state.Payer.LogMessage("Took on " + put.ToString("0.##") + " L of water.", "Neutral", __state.Payer.strID);
                // The kiosk redrew its figures before the water went aboard; redraw them again.
                if (Setup != null) Setup.Invoke(__instance, new object[] { __state.Ship });
            }
            catch (Exception e) { Plugin.Once("Delivering water failed", e); }
        }
    }
}
