using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// What the cooling sleeves do. Once a second, with the fittings, each installed sound sleeve looks for the tank it
    /// covers: a vessel of its size, centred where it is and lying the same way. That tank is given a jacket in Ad Aspera
    /// (TankJackets), which works out the heat; a tank whose sleeve has gone, broken or lost its tank loses it. Nothing is
    /// remembered between sessions: which tank a sleeve is on is where the two stand.
    /// </summary>
    internal static class Sleeves
    {
        private static CondTrigger sound;
        /// <summary>The vessels given a jacket, by ship.</summary>
        private static readonly Dictionary<Ship, HashSet<CondOwner>> Worn = new Dictionary<Ship, HashSet<CondOwner>>();

        /// <summary>The sound sleeves fitted on a ship, and Ad Aspera's number for its parts when they were looked up.</summary>
        private sealed class Fitted
        {
            internal int Parts;
            internal List<CondOwner> Sleeves;
        }
        private static readonly ConditionalWeakTable<Ship, Fitted> Lists = new ConditionalWeakTable<Ship, Fitted>();

        /// <summary>
        /// Finding them searches the whole ship, tens of thousands of parts on a station, so it is done again only when a
        /// sleeve (or a cooler or radiator) has been fitted, taken off, broken or switched, or the ship's rooms rebuilt.
        /// </summary>
        private static List<CondOwner> On(Ship ship)
        {
            int parts = AdAspera.Radiators.Parts(ship);
            Fitted f;
            if (Lists.TryGetValue(ship, out f) && f.Parts == parts) return f.Sleeves;
            if (sound == null) sound = new CondTrigger { strName = "TIsTsSleeveSound", aReqs = new[] { SleeveParts.AnySleeve, "IsInstalled" }, aForbids = new[] { "IsDamaged" }, bAND = true };
            f = new Fitted { Parts = parts, Sleeves = ship.GetICOs1(sound, false, false, false) };
            Lists.Remove(ship);
            Lists.Add(ship, f);
            return f.Sleeves;
        }

        internal static void Step(Ship ship)
        {
            HashSet<CondOwner> had, now = new HashSet<CondOwner>();
            Worn.TryGetValue(ship, out had);
            List<CondOwner> sleeves = On(ship);
            if (sleeves != null)
                foreach (CondOwner sleeve in sleeves)
                {
                    if (sleeve == null || sleeve.bDestroyed) continue;
                    SleeveSize size = SizeOf(sleeve);
                    CondOwner tank = size == null ? null : Under(sleeve, size);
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

        internal static SleeveSize SizeOf(CondOwner sleeve)
        {
            foreach (SleeveSize s in SleeveModel.Sizes) if (sleeve.HasCond(SleeveParts.Mark(s))) return s;
            return null;
        }

        private static CondOwner Under(CondOwner sleeve, SleeveSize size)
        {
            Vector2 at = sleeve.tf.position;
            CondOwner tank = Fittings.VesselAt(sleeve.ship, at);
            if (tank == null || tank.tf == null || !Takes(size, tank)) return null;
            if (((Vector2)tank.tf.position - at).sqrMagnitude > 0.09f) return null;
            return SleeveModel.Along(size.W, size.H, sleeve.tf.rotation.eulerAngles.z, tank.tf.rotation.eulerAngles.z) ? tank : null;
        }

        /// <summary>A tank of this footprint: ours by its size mark, or for the 1x1 a stock 787-litre canister, whatever state it is in.</summary>
        internal static bool Takes(SleeveSize size, CondOwner tank)
        {
            return size.Key == "1x1" ? IsCanister(tank.strCODef) : tank.HasCond(Equipment.AnyTank + size.Key);
        }

        internal static bool IsCanister(string def)
        {
            if (def == null) return false;
            foreach (Designation d in TankModel.Designations)
                foreach (string f in Family.Forms)
                    if (def == d.StockFamily + f) return true;
            return false;
        }

        /// <summary>One of the sleeve's actions has been carried out. False if it is not one of them.</summary>
        internal static bool Done(string name, CondOwner sleeve)
        {
            switch (name)
            {
                case SleeveParts.DeepAction: sleeve.SetCondAmount(SleeveParts.DeepMark, 1.0); break;
                case SleeveParts.ChillAction: sleeve.ZeroCondAmount(SleeveParts.DeepMark); break;
                case SleeveParts.OffAction: sleeve.SetCondAmount("IsOverrideOff", 1.0); break;
                case SleeveParts.OnAction: sleeve.ZeroCondAmount("IsOverrideOff"); break;
                default: return false;
            }
            return true;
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
            AdAspera.TankJackets.Fit(tank, sleeve, SleeveModel.Conductance(tank.GetCondAmount("StatVolume")), SleeveModel.HeadWatts, sleeve.HasCond(SleeveParts.DeepMark) ? SleeveModel.Deep : SleeveModel.Chill);
        }
        private static void DoIdle(CondOwner sleeve) { AdAspera.TankJackets.Idle(sleeve); }
        private static void DoClear(CondOwner tank) { AdAspera.TankJackets.Clear(tank); }
        private static double DoFill(CondOwner tank, double now)
        {
            return AdAspera.TankJackets.On(tank) == null ? now : AdAspera.TankJackets.FillTemperature(tank);
        }
    }
}
