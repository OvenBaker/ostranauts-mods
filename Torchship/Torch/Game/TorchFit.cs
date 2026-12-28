using System;
using System.Collections.Generic;
using HarmonyLib;

namespace Torchship
{
    /// <summary>
    /// Reads a ship's reactor as the plant model wants it: what is fitted, what each part is rated at, how
    /// healthy it is, and which feeders and heads the engineer has switched out.
    ///
    /// The game knows a reactor part by a tag on it (IsFusionLaserArray and the rest), so another mod's part
    /// is found with no code of ours. A part's rating is one more value on it, and a part without one is a
    /// stock part:
    ///   feeder     StatICPelletRate   1     laser head   StatICIgnition   1     cryo pump   StatICCooling   1
    ///   capacitor  StatICHeads        2     regulator    StatICFeeders    2
    ///   core       StatICCycle        1     core         StatICCoils      1
    /// Feeders, heads and pumps count for less as they wear, as the stock reactor already has them do.
    ///
    /// Switching a part out is the plant's own saved choice, kept on the reactor by the part's id. The game's
    /// own "off" mark is not used: the stock reactor clears it on its lasers every tick.
    ///
    /// Not yet used by the drive: groundwork for design R19 (docs/FUSION-PLANT-R19.md).
    /// </summary>
    internal static class TorchFit
    {
        internal const string SwitchedOutKey = "aaSwitchedOut";      // on the reactor's own saved values: ids, comma separated
        internal const string RateKey = "aaRate";                    // the rate lever, 0 to 3

        internal struct Reading
        {
            public PlantFit Fit;                                      // what is switched in and working
            public int FeedersFitted, LasersFitted, PumpsFitted, CapacitorsFitted, RegulatorsFitted, PumpsWorking, Generators;
            public List<CondOwner> Feeders, Lasers;                   // every one fitted, in the game's order, switched in or not
        }

        internal const string RailCore = "IsTsRailCore";            // on a rail reactor's chamber, which is its core

        /// <summary>This reactor is a rail plant's: it has its own model, panels and safety.</summary>
        internal static bool OnRail(CondOwner reactor)
        {
            try { return reactor != null && reactor.HasCond(RailCore); }
            catch (Exception) { return false; }
        }

        internal const string RingCore = "IsTsRingCore";            // on a ring reactor, which is its own core

        /// <summary>This reactor is a ring: its own model, panels, second fuel and safety, and a lever that stops anywhere.</summary>
        internal static bool OnRing(CondOwner reactor)
        {
            try { return reactor != null && reactor.HasCond(RingCore); }
            catch (Exception) { return false; }
        }

        private static double Rating(CondOwner part, string stat, double stock)
        {
            try { double v = part.GetCondAmount(stat); return v > 0.0 ? v : stock; }
            catch (Exception) { return stock; }
        }

        /// <summary>1 for a new part, falling to 0 as it is damaged; the stock reactor's own measure.</summary>
        private static double Health(CondOwner part)
        {
            try
            {
                double max = part.GetCondAmount("StatDamageMax");
                if (!(max > 0.0)) return 1.0;
                double h = 1.0 - part.GetCondAmount("StatDamage") / max;
                return double.IsNaN(h) ? 1.0 : Math.Max(0.0, Math.Min(1.0, h));
            }
            catch (Exception) { return 1.0; }
        }

        private static List<CondOwner> Parts(FusionIC core, string list)
        {
            try { return Traverse.Create(core).Field(list).GetValue<List<CondOwner>>() ?? new List<CondOwner>(); }
            catch (Exception) { return new List<CondOwner>(); }
        }

        internal static HashSet<string> SwitchedOut(CondOwner reactor)
        {
            HashSet<string> ids = new HashSet<string>();
            Dictionary<string, string> map;
            string text;
            if (reactor != null && reactor.mapGUIPropMaps != null && reactor.mapGUIPropMaps.TryGetValue(TorchPanel.Key, out map)
                && map != null && map.TryGetValue(SwitchedOutKey, out text) && !string.IsNullOrEmpty(text))
                foreach (string id in text.Split(',')) if (id.Length > 0) ids.Add(id);
            return ids;
        }

        internal static Reading Read(FusionIC core, CondOwner reactor)
        {
            if (OnRing(reactor)) return new Reading { Fit = PlantFit.Ring(), Feeders = new List<CondOwner>(), Lasers = new List<CondOwner>() };
            Reading r = new Reading();
            r.Feeders = Parts(core, "aPellets"); r.Lasers = Parts(core, "aLasers");
            List<CondOwner> pumps = Parts(core, "aCryos"), caps = Parts(core, "aCaps"), regs = Parts(core, "aFuelRegs");
            r.FeedersFitted = r.Feeders.Count; r.LasersFitted = r.Lasers.Count; r.PumpsFitted = pumps.Count;
            r.CapacitorsFitted = caps.Count; r.RegulatorsFitted = regs.Count;

            HashSet<string> off = SwitchedOut(reactor);
            List<double> feed = new List<double>(), heads = new List<double>();
            foreach (CondOwner f in r.Feeders) if (f != null && !off.Contains(f.strID)) { double v = Rating(f, "StatICPelletRate", 1.0) * Health(f); if (v > 0.0) feed.Add(v); }
            foreach (CondOwner l in r.Lasers) if (l != null && !off.Contains(l.strID)) { double v = Rating(l, "StatICIgnition", 1.0) * Health(l); if (v > 0.0) heads.Add(v); }
            PlantFit fit = new PlantFit();
            fit.Feeders = feed.ToArray(); fit.Lasers = heads.ToArray();
            foreach (CondOwner c in caps) if (c != null) fit.HeadsPowered += Rating(c, "StatICHeads", 2.0);
            foreach (CondOwner g in regs) if (g != null) fit.FeedersSupplied += Rating(g, "StatICFeeders", 2.0);
            foreach (CondOwner p in pumps) if (p != null) { double v = Rating(p, "StatICCooling", 1.0) * Health(p); fit.Cooling += v; if (v > 0.0) r.PumpsWorking++; }
            r.Generators = Parts(core, "aMHDs").Count;
            if (reactor != null) { fit.Cycle = Rating(reactor, "StatICCycle", 1.0); fit.Coils = Rating(reactor, "StatICCoils", 1.0); }
            fit.OnRail = OnRail(reactor);
            if (fit.OnRail)
            {
                Rail.State rail = Rail.StateOf(core);
                if (rail != null) { fit.RailSections = rail.Line.Sections; fit.RailWorst = rail.Line.Sound ? rail.Line.Worst : 0.0; }
            }
            r.Fit = fit;
            return r;
        }
    }
}
