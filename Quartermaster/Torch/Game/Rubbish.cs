using System;
using System.Collections.Generic;
using UnityEngine;

namespace Quartermaster
{
    /// <summary>
    /// Loose rubbish on the player's own ships goes to a garbage furnace (Hauling/TrashToFurnace). A furnace is anything with the
    /// condition IsAsWasteFurnace, which Able Spacer's carries; without one aboard nothing here does anything. The trips are
    /// restocking trips with a furnace for a rack: the same bags, reserved room and re-plans. What a kept-stocked container
    /// lists is not rubbish, whatever the game calls it. Nobody starts the furnace's burn, and nothing here takes a thing out
    /// of a furnace again.
    /// </summary>
    internal static class Rubbish
    {
        internal const string Mark = "IsAsWasteFurnace";
        /// <summary>The game's own marks for rubbish: scrap trash, gangue, ice gangue, empty packaging, cigarette ends.</summary>
        private static readonly string[] Kinds = { "IsTrash", "IsCategoryTrash", "IsIceTrash" };

        // The furnaces seen at the last look round, and the steps from each to everywhere, worked out when first asked for.
        private static readonly List<CondOwner> Furnaces = new List<CondOwner>();
        private static readonly Dictionary<string, Dictionary<long, int>> Floods = new Dictionary<string, Dictionary<long, int>>();

        internal static bool On { get { return Plugin.TrashToFurnace.Value; } }

        /// <summary>A garbage furnace, in whatever state.</summary>
        internal static bool Furnace(CondOwner co) { return co != null && co.HasCond(Mark); }

        /// <summary>In a furnace, or in something that is.</summary>
        internal static bool Binned(CondOwner co)
        {
            if (co == null || (co.coStackHead ?? co).objCOParent == null) return false;
            return Furnace(Hauls.Root(co));
        }

        /// <summary>A furnace crew may bring rubbish to: fitted, undamaged, and on a ship of the player's.</summary>
        internal static bool Open(CondOwner co)
        {
            return co != null && On && Furnace(co) && !co.bDestroyed && co.objContainer != null && co.objCOParent == null && co.tf != null && co.ship != null
                && co.HasCond("IsInstalled") && !co.HasCond("IsDamaged") && !co.HasCond("IsLocked") && !co.HasCond("IsPlaceholder") && Scout.Ours(co.ship);
        }

        internal static void Forget()
        {
            Furnaces.Clear();
            Floods.Clear();
        }

        internal static void Found(CondOwner furnace) { if (Open(furnace)) Furnaces.Add(furnace); }

        internal static bool Any { get { return Furnaces.Count > 0; } }

        /// <summary>Rubbish, and nothing else: no quest item in the stack, and nothing inside it.</summary>
        internal static bool Is(CondOwner co)
        {
            if (co == null || co.bDestroyed || !Array.Exists(Kinds, co.HasCond)) return false;
            foreach (CondOwner u in (co.coStackHead ?? co).StackAsList)
                if (u != null && ((u.objContainer != null && u.objContainer.ContainedCOs.Count > 0) || Quest(u.strCODef, u.strName, u.mapConds != null ? u.mapConds.Keys : null))) return false;
            return true;
        }

        /// <summary>
        /// A quest item, by the game's own naming: "plot_" in its name, or a condition that starts IsPlot or Plot_ (in any
        /// case), or the videotape a story starts from. Not IsPlot_Meat_Significant alone: every scrap of the meat trade has
        /// that one, its empty packaging included. The same rule as Able Spacer's furnace (Furnace.Quest), which neither mod can
        /// ask the other for.
        /// </summary>
        internal static bool Quest(string def, string name, IEnumerable<string> conds)
        {
            foreach (string n in new[] { def, name }) if (n != null && n.IndexOf("plot_", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (conds != null)
                foreach (string c in conds)
                    if (c != null && c != "IsPlot_Meat_Significant" && (c == "IsVideotape" || c.StartsWith("IsPlot", StringComparison.OrdinalIgnoreCase) || c.StartsWith("Plot_", StringComparison.OrdinalIgnoreCase))) return true;
            return false;
        }

        /// <summary>The open furnaces there is a way to from a spot, the shortest walk first. Room is not looked at.</summary>
        internal static List<CondOwner> From(Vector3 at)
        {
            List<CondOwner> all = new List<CondOwner>();
            Dictionary<CondOwner, float> far = new Dictionary<CondOwner, float>();
            foreach (CondOwner c in Furnaces)
            {
                if (c == null || far.ContainsKey(c) || !Open(c)) continue;
                Dictionary<long, int> steps;
                if (!Floods.TryGetValue(c.strID, out steps)) Floods[c.strID] = steps = Salvage.Walk(c.ship, new List<Vector2> { c.GetPos("use") });
                float d = Salvage.Steps(steps, at);
                if (d == float.MaxValue) continue;
                far[c] = d;
                all.Add(c);
            }
            all.Sort((a, b) => far[a].CompareTo(far[b]));
            return all;
        }

        /// <summary>
        /// Lying where it is to be left: a forbidden zone, or a trade zone that is not a haul zone as well. (A haul zone may be
        /// both, and rubbish is taken out of those.)
        /// </summary>
        internal static bool Kept(Ship ship, CondOwner item)
        {
            Vector3 at = item.tf.position;
            Tile tile = ship.GetTileAtWorldCoords1(at.x, at.y, false);
            return tile != null && tile.jZone != null && Kept(tile.jZone.aTileConds);
        }

        internal static bool Kept(string[] zone)
        {
            if (zone == null) return false;
            return Array.IndexOf(zone, "IsZoneForbid") >= 0 || (Array.IndexOf(zone, "IsZoneBarter") >= 0 && Array.IndexOf(zone, "IsZoneStockpile") < 0);
        }

        /// <summary>
        /// Rubbish jobs after all the others, for when nearest job first is off. Jobs that have failed stay behind them, as they
        /// do there: a full haul zone would otherwise keep crew from the very rubbish that fills it.
        /// </summary>
        internal static void Last(CondOwner crew, List<Task2> jobs)
        {
            if (!jobs.Exists(t => t != null && t.strInteraction == Actions.Trash)) return;
            List<Task2> first = new List<Task2>(), ours = new List<Task2>(), failed = new List<Task2>();
            foreach (Task2 t in jobs)
            {
                bool named = t != null && crew != null && t.GetOwnership(crew.strID) == Task2.Allowed.Owned;
                (!named && t != null && t.fLastCheck > 0.0 ? failed : !named && t != null && t.strInteraction == Actions.Trash ? ours : first).Add(t);
            }
            jobs.Clear();
            jobs.AddRange(first);
            jobs.AddRange(ours);
            jobs.AddRange(failed);
        }
    }
}
