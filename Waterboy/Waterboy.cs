// Waterboy: buy water at a station's resupply kiosk, on the same screen as O2 and N2.
// The stock game gives no way to put water back in a sink: the item text says to throw the
// unit away and buy a new one. This adds a line of its own to the kiosk. The kiosk's unused
// "blackwater" line is left alone: that is sewage, and the game may yet give it a purpose.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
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
        public const string Version = "0.3.0";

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

    /// <summary>The kiosk screen's own parts, reached by name since they are private.</summary>
    internal static class Kiosk
    {
        internal static readonly ConditionalWeakTable<GUIStationRefuel, GUIStationRow> Rows = new ConditionalWeakTable<GUIStationRefuel, GUIStationRow>();
        private static readonly Type T = typeof(GUIStationRefuel);
        internal static readonly FieldInfo List = AccessTools.Field(T, "tfList"), After = AccessTools.Field(T, "rowLifeN2"),
            ShipField = AccessTools.Field(T, "ship"), Grand = AccessTools.Field(T, "txtTotal"), LifeTotal = AccessTools.Field(T, "rowLifeTotal");
        internal static readonly MethodInfo Update = AccessTools.Method(T, "UpdateFields"), Setup = AccessTools.Method(T, "SetupFields"),
            Total = AccessTools.Method(T, "GetTotal");
        private static readonly string[] Subtotals = { "rowFuelTotal", "rowLifeTotal", "rowPowerTotal", "rowDockTotal", "rowFinesTotal" };

        internal static GUIStationRow Row(GUIStationRefuel gui)
        {
            GUIStationRow row;
            return gui != null && Rows.TryGetValue(gui, out row) && row != null ? row : null;
        }

        internal static float Sum(GUIStationRefuel gui)
        {
            float sum = 0f;
            foreach (string name in Subtotals)
            {
                FieldInfo f = AccessTools.Field(T, name);
                GUIStationRow r = f != null ? f.GetValue(gui) as GUIStationRow : null;
                if (r != null) sum += r.fTotal;
            }
            return sum;
        }
    }

    /// <summary>Add a water line to the kiosk, under nitrogen.</summary>
    [HarmonyPatch(typeof(GUIStationRefuel), "Awake")]
    internal static class KioskBuilt
    {
        private static void Postfix(GUIStationRefuel __instance)
        {
            try
            {
                if (!Plugin.Enabled.Value || Kiosk.Row(__instance) != null) return;
                Transform list = Kiosk.List != null ? Kiosk.List.GetValue(__instance) as Transform : null;
                GUIStationRow after = Kiosk.After != null ? Kiosk.After.GetValue(__instance) as GUIStationRow : null;
                GameObject original = Resources.Load("GUIShip/GUIStationRow") as GameObject;
                if (list == null || original == null) return;
                GameObject made = UnityEngine.Object.Instantiate(original, list);
                made.name = "rowWaterboy";
                if (after != null) made.transform.SetSiblingIndex(after.transform.GetSiblingIndex() + 1);
                GUIStationRow row = made.GetComponent<GUIStationRow>();
                if (row != null) Kiosk.Rows.Add(__instance, row);
            }
            catch (Exception e) { Plugin.Once("Adding the water line failed", e); }
        }
    }

    /// <summary>Fill in the water line: what is aboard, what would fit, and a slider to buy.</summary>
    [HarmonyPatch(typeof(GUIStationRefuel), "SetupFields")]
    internal static class KioskRow
    {
        // Cleared first: the kiosk works out fines as "everything owed less what it can account for",
        // and a stale figure on this line would be read as a fine.
        private static void Prefix(GUIStationRefuel __instance)
        {
            try
            {
                GUIStationRow row = Kiosk.Row(__instance);
                if (row != null) { row.fTotal = 0f; row.fPurchased = 0f; }
            }
            catch (Exception e) { Plugin.Once("Clearing the water line failed", e); }
        }

        private static void Postfix(GUIStationRefuel __instance, Ship objShip)
        {
            try
            {
                GUIStationRow row = Kiosk.Row(__instance);
                if (row == null) return;
                float aboard = 0f, room = 0f;
                if (objShip != null && Plugin.Enabled.Value) Water.Measure(objShip, out aboard, out room);
                Action refresh = Kiosk.Update == null ? (Action)null : () => Kiosk.Update.Invoke(__instance, null);
                row.Init(Water.Label, Plugin.Price.Value, 5000f, 0f, aboard, room, 0f, refresh);
                if (refresh != null) refresh();
            }
            catch (Exception e) { Plugin.Once("Setting up the water line failed", e); }
        }
    }

    /// <summary>Count the water line in the life support subtotal and the grand total.</summary>
    [HarmonyPatch(typeof(GUIStationRefuel), "UpdateFields")]
    internal static class KioskTotals
    {
        private static void Postfix(GUIStationRefuel __instance)
        {
            try
            {
                GUIStationRow row = Kiosk.Row(__instance);
                if (row == null || row.fTotal == 0f) return;
                GUIStationRow life = Kiosk.LifeTotal != null ? Kiosk.LifeTotal.GetValue(__instance) as GUIStationRow : null;
                if (life != null) life.Init(1, life.strService, life.fTotal + row.fTotal);
                TMPro.TMP_Text grand = Kiosk.Grand != null ? Kiosk.Grand.GetValue(__instance) as TMPro.TMP_Text : null;
                if (grand != null) grand.text = Kiosk.Sum(__instance).ToString("#.00");
            }
            catch (Exception e) { Plugin.Once("Totalling the water line failed", e); }
        }
    }

    /// <summary>What the kiosk checks your funds against includes the water.</summary>
    [HarmonyPatch(typeof(GUIStationRefuel), "GetTotal")]
    internal static class KioskOwed
    {
        private static void Postfix(GUIStationRefuel __instance, ref float __result)
        {
            GUIStationRow row = Kiosk.Row(__instance);
            if (row != null) __result += row.fTotal;
        }
    }

    /// <summary>
    /// On submit: if the whole order can be paid, put the water on the bill as its own entry so the
    /// kiosk pays it with the rest, then put the water aboard once the money has gone.
    /// </summary>
    [HarmonyPatch(typeof(GUIStationRefuel), "OnSubmit")]
    internal static class KioskPaid
    {
        internal struct Order { public Ship Ship; public float Litres, Cost; public double Funds; public CondOwner Payer; }

        private static void Prefix(GUIStationRefuel __instance, out Order __state)
        {
            __state = new Order();
            try
            {
                GUIStationRow row = Kiosk.Row(__instance);
                Ship ship = Kiosk.ShipField != null ? Kiosk.ShipField.GetValue(__instance) as Ship : null;
                if (row == null || ship == null || row.fPurchased <= 0f || __instance.COSelf == null || __instance.COSelf.ship == null) return;
                Interaction current = __instance.COSelf.GetInteractionCurrent();
                CondOwner payer = current != null ? current.objThem : null;
                if (payer == null || Kiosk.Total == null) return;
                string port = __instance.COSelf.ship.strRegID + DataHandler.GetString("GUI_REFUEL_PORT_SUFFIX");
                double funds = payer.GetCondAmount("StatUSD");
                float owed = (float)Kiosk.Total.Invoke(__instance, new object[] { port, payer.strID, ship.strRegID });
                if (owed > funds) return;       // the kiosk will refuse the whole order; leave the line showing
                __state = new Order { Ship = ship, Litres = row.fPurchased, Cost = row.fTotal, Payer = payer, Funds = funds };
                // From the line to the bill: the kiosk's own loop pays every unpaid entry for this ship.
                Ledger.AddLI(new LedgerLI(port, payer.strID, row.fTotal, Water.Label, ship.strRegID));
                row.fTotal = 0f;
            }
            catch (Exception e) { Plugin.Once("Billing the water failed", e); }
        }

        private static void Postfix(GUIStationRefuel __instance, Order __state)
        {
            try
            {
                if (__state.Ship == null || __state.Litres <= 0f) return;
                bool paid = __state.Cost < 0.005f || (__state.Payer != null && __state.Payer.GetCondAmount("StatUSD") < __state.Funds - 0.001);
                if (!paid) return;
                float put = Water.Deliver(__state.Ship, __state.Litres);
                Plugin.Log.LogInfo("Delivered " + put.ToString("0.##") + " L of " + __state.Litres.ToString("0.##") + " L bought for " + __state.Ship.strRegID);
                if (__state.Payer != null)
                    __state.Payer.LogMessage("Took on " + put.ToString("0.##") + " L of water.", "Neutral", __state.Payer.strID);
                // The kiosk redrew its figures before the water went aboard; redraw them again.
                if (Kiosk.Setup != null) Kiosk.Setup.Invoke(__instance, new object[] { __state.Ship });
            }
            catch (Exception e) { Plugin.Once("Delivering water failed", e); }
        }
    }
}
