using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// What the cooling sleeves do. Once a second, with the fittings, each installed sound sleeve looks for the
    /// canister on its tile. That one is given a jacket in Ad Aspera (TankJackets), which works out the heat; one whose
    /// sleeve has gone or broken, or that has gone from under it, loses it. Nothing is
    /// remembered between sessions: which canister a sleeve is on is where the two stand.
    /// </summary>
    internal static class Sleeves
    {
        private static readonly KeptList fitted = new KeptList(new CondTrigger { strName = "TIsTsSleeveFitted", aReqs = new[] { SleeveParts.AnySleeve, "IsInstalled" }, aForbids = new string[0], bAND = true });
        /// <summary>The vessels given a jacket, by ship.</summary>
        private static readonly Dictionary<Ship, HashSet<CondOwner>> Worn = new Dictionary<Ship, HashSet<CondOwner>>();

        internal static void Step(Ship ship)
        {
            HashSet<CondOwner> had, now = new HashSet<CondOwner>();
            Worn.TryGetValue(ship, out had);
            foreach (CondOwner sleeve in fitted.On(ship))
            {
                if (sleeve.HasCond("IsDamaged")) continue;
                CondOwner tank = Fittings.VesselAt(sleeve.ship, sleeve.tf.position, Takes);
                if (tank != null && now.Add(tank)) SleeveHeat.Fit(tank, sleeve); else SleeveHeat.Idle(sleeve);
            }
            if (had != null)
                foreach (CondOwner tank in had)
                    if (!now.Contains(tank)) SleeveHeat.Clear(tank);
            if (now.Count > 0) Worn[ship] = now; else if (had != null) Worn.Remove(ship);
        }

        /// <summary>Ships no longer loaded are forgotten.</summary>
        internal static void Forget(HashSet<Ship> live)
        {
            if (Worn.Count == 0) return;
            List<Ship> gone = new List<Ship>();
            foreach (Ship s in Worn.Keys) if (!live.Contains(s)) gone.Add(s);
            foreach (Ship s in gone) Worn.Remove(s);
        }

        /// <summary>What the game's figure for a full load of manoeuvring gas leaves out: the cold of the sleeved tanks on its intakes. In kg.</summary>
        internal static double GaugeExtra(Ship ship)
        {
            if (Worn.Count == 0) return 0.0;
            double extra = 0.0;
            HashSet<CondOwner> seen = new HashSet<CondOwner>(), worn;
            foreach (CondOwner co in ship.GetRCSCans())
                if (co != null && co.ship != null && Worn.TryGetValue(co.ship, out worn) && worn.Contains(co) && seen.Add(co))
                    extra += SleeveModel.GaugeExtra(co.GetCondAmount("StatVolume"), co.GetCondAmount("StatGasPressureMax"), co.GetCondAmount("StatGasTemp"), StationFill.MN2);
            return extra;
        }

        /// <summary>The tiles a kind of thing takes up if it is a canister or a tank, by its definition; 0 for anything else, a carried bottle too.</summary>
        internal static int VesselTiles(string def)
        {
            int tiles;
            if (def == null) return 0;
            if (sizes.TryGetValue(def, out tiles)) return tiles;
            JsonCondOwner co = DataHandler.GetCondOwnerDef(def);
            JsonItemDef item;
            bool airtight = false;
            double volume = 0.0;
            if (co != null && co.aStartingConds != null) foreach (string line in co.aStartingConds)
            {
                string head = TankModel.Head(line);
                if (head == "IsAirtight") airtight = true; else if (head == "StatVolume") volume = TankModel.Amount(line);
            }
            if (airtight && volume >= SleeveModel.LeastVolume && co.strItemDef != null && DataHandler.dictItemDefs.TryGetValue(co.strItemDef, out item) && item != null && item.aSocketAdds != null) tiles = item.aSocketAdds.Length;
            sizes[def] = tiles;
            return tiles;
        }
        private static readonly Dictionary<string, int> sizes = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>What a sleeve goes over: a gas canister that stands on one tile, stock or not, fitted or loose, whatever is in it.</summary>
        private static bool Takes(CondOwner co) { return VesselTiles(co.strCODef) == 1; }

        /// <summary>
        /// Whether a sleeve is kept off a tile by what is there: a larger tank is, and no canister. (Things do stand on the
        /// deck over the edge of the stock tanks that are built into it; a canister there takes a sleeve like any other.)
        /// </summary>
        internal static bool Refused(IEnumerable<string> here)
        {
            bool larger = false;
            foreach (string def in here)
            {
                int tiles = VesselTiles(def);
                if (tiles == 1) return false;
                larger |= tiles > 1;
            }
            return larger;
        }

        /// <summary>After the game's Item.CheckFit: a sleeve is refused on a larger tank, and a larger tank over a sleeve that has no canister.</summary>
        internal static void Fit(Item item, Vector3 vCenter, Ship ship, List<Tile> grid, ref bool result)
        {
            if (!result || item == null || ship == null || FittingParts.Made == 0) return;
            CondOwner co = item.GetComponent<CondOwner>();
            if (co == null) return;
            bool sleeve = co.HasCond(SleeveParts.AnySleeve) && co.HasCond("IsInstalled");
            if (!sleeve && VesselTiles(co.strCODef) < 2) return;
            int w = item.nWidthInTiles, h = item.nHeightInTiles;
            for (int j = 0; j < h; j++)
                for (int k = 0; k < w; k++)
                {
                    Vector2 at = new Vector2(vCenter.x - (w / 2f - 0.5f) + k, vCenter.y + (h / 2f - 0.5f) - j);
                    List<string> here = new List<string>();
                    if (!sleeve)
                    {
                        Tile t = ship.GetTileAtWorldCoords1(at.x, at.y, true);
                        if (t == null || t.coProps == null || !t.coProps.HasCond(SleeveParts.Tile)) continue;
                        here.Add(co.strCODef);
                    }
                    List<CondOwner> cos = new List<CondOwner>();
                    ship.GetCOsAtWorldCoords1(at, null, true, false, cos);
                    // A tank waiting to be installed counts as the tank it will be.
                    foreach (CondOwner c in cos) if (c != null && c != co) here.Add(c.strPlaceholderInstallFinish ?? c.strCODef);
                    if (!Refused(here)) continue;
                    result = false;
                    Hoses.Unfit(grid, (j + 1) * (w + 2) + (k + 1));
                }
        }

        /// <summary>One of the sleeve's actions has been carried out. False if it is not one of them.</summary>
        internal static bool Done(string name, CondOwner sleeve)
        {
            switch (name)
            {
                case SleeveParts.MildAction: Mark(sleeve, SleeveParts.MildMark); break;
                case SleeveParts.ChillAction: Mark(sleeve, null); break;
                case SleeveParts.DeepAction: Mark(sleeve, SleeveParts.DeepMark); break;
                case SleeveParts.OffAction: sleeve.SetCondAmount("IsOverrideOff", 1.0); break;
                case SleeveParts.OnAction: sleeve.ZeroCondAmount("IsOverrideOff"); break;
                default: return false;
            }
            return true;
        }

        /// <summary>One set point at a time: 180 K has no mark.</summary>
        private static void Mark(CondOwner sleeve, string mark)
        {
            foreach (string m in new[] { SleeveParts.MildMark, SleeveParts.DeepMark })
                if (m == mark) sleeve.SetCondAmount(m, 1.0); else sleeve.ZeroCondAmount(m);
        }
    }

    /// <summary>The sleeve is for one-tile canisters: kept off the tiles of anything larger, whichever goes down first.</summary>
    [HarmonyPatch(typeof(Item), "CheckFit")]
    internal static class SleeveFit
    {
        private static void Postfix(Item __instance, Vector3 vCenter, Ship objShip, List<Tile> aGridSprites, ref bool __result)
        {
            try { Sleeves.Fit(__instance, vCenter, objShip, aGridSprites, ref __result); }
            catch (Exception e) { Report.Once("The cooling sleeve's fit check failed", e); }
        }
    }

    /// <summary>
    /// The calls into Ad Aspera, each behind a door of its own: an Ad Aspera too old to have TankJackets fails here, is
    /// reported once, and leaves everything else working.
    /// </summary>
    internal static class SleeveHeat
    {
        internal static void Fit(CondOwner tank, CondOwner sleeve)
        {
            try { DoFit(tank, sleeve); }
            catch (Exception e) { Report.Once("The cooling sleeve could not reach Ad Aspera", e); }
        }
        internal static void Idle(CondOwner sleeve)
        {
            try { DoIdle(sleeve); }
            catch (Exception e) { Report.Once("The cooling sleeve could not reach Ad Aspera", e); }
        }
        internal static void Clear(CondOwner tank)
        {
            try { DoClear(tank); }
            catch (Exception e) { Report.Once("The cooling sleeve could not reach Ad Aspera", e); }
        }

        /// <summary>The temperature a station fill leaves this vessel at: only a sleeved one is asked about; now, for the rest.</summary>
        internal static double FillTemperature(CondOwner tank, double now)
        {
            try { return DoFill(tank, now); }
            catch (Exception e) { Report.Once("The cooling sleeve could not reach Ad Aspera", e); return now; }
        }

        private static void DoFit(CondOwner tank, CondOwner sleeve)
        {
            AdAspera.TankJackets.Fit(tank, sleeve, SleeveModel.Conductance(tank.GetCondAmount("StatVolume")), SleeveModel.HeadWatts, SleeveModel.RatedWatts, SleeveModel.SetPoint(sleeve.HasCond(SleeveParts.MildMark), sleeve.HasCond(SleeveParts.DeepMark)));
        }
        private static void DoIdle(CondOwner sleeve) { AdAspera.TankJackets.Idle(sleeve); }
        private static void DoClear(CondOwner tank) { AdAspera.TankJackets.Clear(tank); }
        private static double DoFill(CondOwner tank, double now)
        {
            return AdAspera.TankJackets.On(tank) == null ? now : AdAspera.TankJackets.FillTemperature(tank);
        }
    }
}
