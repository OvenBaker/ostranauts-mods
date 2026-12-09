// Waterboy: refill sinks and water containers from station water while docked.
// The stock game gives no way to put water back in a sink: the item text says to throw the
// unit away and buy a new one.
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
        public const string Version = "0.1.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, Flasks;
        internal static ConfigEntry<float> Price;
        private static readonly HashSet<string> Reported = new HashSet<string>();
        private float next;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "Offer the refill actions on sinks while docked at a station.");
            Price = Config.Bind("General", "PricePerLitre", 20f,
                new ConfigDescription("What the station charges for a litre of water. A sink holds 6 L. 0 = free.", new AcceptableValueRange<float>(0f, 1000f)));
            Flasks = Config.Bind("General", "Flasks", true,
                "Refill All also fills flasks, pouches and bottles aboard that are empty or hold only water.");
            new Harmony(Guid).PatchAll();
            Log.LogInfo("Waterboy " + Version + " loaded.");
        }

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            try { Water.Offer(); }
            catch (Exception e) { Once("Offering the refill failed", e); }
        }

        internal static void Once(string what, Exception e)
        {
            if (Reported.Add(what)) Log.LogError(what + ": " + e);
        }
    }

    internal static class Water
    {
        internal const string One = "ACTWbRefill", All = "ACTWbRefillAll";
        private const string Unit = "LiquidWater";
        private const double LitresPerUnit = 0.25;
        private const string LiquidOnly = "TIsFitContainerLiquid";

        private static bool made;
        private static CondTrigger sinks, containers;
        private static readonly MethodInfo Prepare =
            AccessTools.Method(typeof(DataHandler), "PrepareInflectedString", new[] { typeof(object), typeof(string) });

        internal static bool Ready()
        {
            if (DataHandler.dictInteractions == null) return false;
            if (made && DataHandler.dictInteractions.ContainsKey(All)) return true;
            JsonInteraction panel;
            if (!DataHandler.dictInteractions.TryGetValue("GUISensor", out panel) || panel == null) return false;
            Add(Make(panel, One, "Refill Water", "[us] [is] refilling [them] from the station's water.",
                "Fills this sink from the station you are docked at. The station charges by the litre."));
            Add(Make(panel, All, "Refill All Water", "[us] [is] having the ship's water refilled.",
                "Fills every sink aboard from the station you are docked at, and any flask, pouch or bottle aboard that is empty or holds only water. The station charges by the litre."));
            made = true;
            return true;
        }

        // Walk up to the thing and do something to it, with nothing opened afterwards.
        private static JsonInteraction Make(JsonInteraction panel, string name, string title, string desc, string tip)
        {
            JsonInteraction mine = panel.Clone();
            mine.strName = name;
            mine.strTitle = title;
            mine.strDesc = desc;
            mine.strTooltip = tip;
            mine.aInverse = new string[0];
            mine.CTTestThem = "TIsLootSpawnOK";
            mine.strDuty = null;
            return mine;
        }

        private static void Add(JsonInteraction mine)
        {
            DataHandler.dictInteractions[mine.strName] = mine;
            try
            {
                if (Prepare == null) return;
                if (!string.IsNullOrEmpty(mine.strDesc)) Prepare.Invoke(null, new object[] { mine, mine.strDesc });
                if (!string.IsNullOrEmpty(mine.strTooltip)) Prepare.Invoke(null, new object[] { mine, mine.strTooltip });
            }
            catch (Exception e) { Plugin.Once("Preparing an action's text failed", e); }
        }

        /// <summary>The station this ship is docked at, if it is at one. A station's own sinks are not yours to fill.</summary>
        internal static Ship Supplier(Ship ship)
        {
            if (ship == null || ship.IsStation(true) || !ship.IsDocked()) return null;
            IReadOnlyList<Ship> docked = ship.GetAllDockedShips();
            if (docked == null) return null;
            for (int i = 0; i < docked.Count; i++)
                if (docked[i] != null && docked[i].IsStation(true)) return docked[i];
            return null;
        }

        private static List<CondOwner> Sinks(Ship ship)
        {
            if (sinks == null) sinks = new CondTrigger("WbSinks", new[] { "IsSink", "IsInstalled" }, null, null, null);
            return ship.GetCOs(sinks, false, false, true);
        }

        /// <summary>Puts the actions on the ship's sinks while it is at a station, and takes them off when it leaves.</summary>
        internal static void Offer()
        {
            if (CrewSim.objInstance == null || !Ready()) return;
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew == null || crew.ship == null) return;
            bool on = Plugin.Enabled.Value && Supplier(crew.ship) != null;
            List<CondOwner> list = Sinks(crew.ship);
            for (int i = 0; i < list.Count; i++)
            {
                CondOwner sink = list[i];
                if (sink == null || sink.aInteractions == null) continue;
                Set(sink, One, on);
                Set(sink, All, on);
            }
        }

        private static void Set(CondOwner co, string action, bool on)
        {
            bool has = co.aInteractions.Contains(action);
            if (on && !has) co.aInteractions.Add(action);
            else if (!on && has) co.aInteractions.Remove(action);
        }

        internal static void Refill(CondOwner crew, CondOwner sink, bool everything)
        {
            if (sink == null || sink.ship == null) return;
            Ship station = Supplier(sink.ship);
            if (station == null) { Say(crew, "No station to draw water from. Dock first.", "Badish"); return; }

            List<CondOwner> targets = new List<CondOwner>();
            if (!everything) targets.Add(sink);
            else
            {
                targets.AddRange(Sinks(sink.ship));
                if (Plugin.Flasks.Value)
                {
                    if (containers == null) containers = new CondTrigger("WbContainers", new[] { "IsContainer" }, null, null, null);
                    foreach (CondOwner c in sink.ship.GetCOs(containers, true, false, true))
                        if (c != null && !targets.Contains(c) && !c.HasCond("IsSink") && WaterOnly(c)) targets.Add(c);
                }
            }

            CondOwner payer = CrewSim.coPlayer ?? crew;
            double price = Math.Max(0f, Plugin.Price.Value) * LitresPerUnit;
            double funds = payer != null ? payer.GetCondAmount("StatUSD") : 0.0;
            int units = 0, filled = 0;
            bool broke = false;
            foreach (CondOwner target in targets)
            {
                if (target == null || target.objContainer == null) continue;
                int before = units;
                for (int guard = 0; guard < 400; guard++)
                {
                    if (price > 0.0 && (units + 1) * price > funds + 1e-6) { broke = true; break; }
                    CondOwner water = DataHandler.GetCondOwner(Unit);
                    if (water == null) break;
                    CondOwner left = target.objContainer.AddCO(water);
                    if (left != null) { left.Destroy(); break; }       // full
                    units++;
                }
                if (units > before) filled++;
                if (broke) break;
            }

            double cost = units * price;
            if (cost > 0.0 && payer != null) payer.AddCondAmount("StatUSD", -cost);
            string litres = (units * LitresPerUnit).ToString("0.##") + " L";
            if (units == 0) Say(crew, broke ? "Not enough money for water." : "Nothing needed water.", broke ? "Badish" : "Neutral");
            else Say(crew, "Took on " + litres + " of water" + (filled > 1 ? " across " + filled + " containers" : "")
                + (cost > 0.0 ? " for $" + cost.ToString("0.00") : "") + (broke ? ". The money ran out before everything was full." : "."), "Neutral");
            Plugin.Log.LogInfo("Refilled " + units + " units into " + filled + " containers at " + station.strRegID + ", cost " + cost.ToString("0.00"));
        }

        /// <summary>A container made for liquids that is empty or has nothing but water in it.</summary>
        private static bool WaterOnly(CondOwner co)
        {
            Container box = co.objContainer;
            if (box == null || box.ctAllowed == null || box.ctAllowed.strName != LiquidOnly) return false;
            foreach (CondOwner inside in box.GetCOs(true))
                if (inside != null && !inside.HasCond("IsWater")) return false;
            return true;
        }

        private static void Say(CondOwner crew, string text, string colour)
        {
            if (crew != null) crew.LogMessage(text, colour, crew.strID);
        }
    }

    /// <summary>When one of the mod's actions is carried out, do what it stands for.</summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class ActionDone
    {
        private static void Postfix(Interaction __instance, bool isCancelIa)
        {
            try
            {
                if (isCancelIa || __instance == null || __instance.strName == null) return;
                string name = __instance.strName;
                if (name.Length < 6 || name[3] != 'W' || name[4] != 'b') return;
                if (name == Water.One) Water.Refill(__instance.objUs, __instance.objThem, false);
                else if (name == Water.All) Water.Refill(__instance.objUs, __instance.objThem, true);
            }
            catch (Exception e) { Plugin.Once("A refill failed", e); }
        }
    }
}
