using System;

namespace AdAspera.Torch
{
    /// <summary>The four rates the plant runs at. Nothing between them.</summary>
    internal enum TorchRate { Standby = 0, Quarter = 1, Half = 2, Full = 3 }

    /// <summary>
    /// What is switched in for the next burn, as capacities, not as a count of particular parts. Each part
    /// carries a rating, and a part of the stock game is worth 1: a feeder's pellet rate, a laser head's
    /// ignition power, the heads a capacitor can power, the feeders a regulator can supply (stock: 2 each),
    /// a pump's cooling. A better part from another mod declares a bigger number and everything here follows.
    /// </summary>
    internal struct PlantFit
    {
        public double[] Feeders;           // pellet-rate rating of each feeder switched in
        public double[] Lasers;            // ignition power of each head switched in, in the order they are powered
        public double HeadsPowered;        // heads the capacitors can carry between them
        public double FeedersSupplied;     // feeders the regulators can supply between them
        public double Cooling;             // the working pumps' cooling, added up
        public double Cycle;               // how fast the core turns its whole pulse cycle over: 1 for the stock core (0 reads as 1). A fast-cycling field raises it; the heat rises with it.
        public double Coils;               // how well the core's field turns the burn into thrust: 1 for the stock core (0 reads as 1)

        /// <summary>A plant of stock parts, by count.</summary>
        public static PlantFit Stock(int feeders, int lasers, int pumps, int capacitors = -1, int regulators = -1)
        {
            PlantFit f = new PlantFit();
            f.Feeders = Ones(feeders); f.Lasers = Ones(lasers);
            f.HeadsPowered = 2.0 * (capacitors >= 0 ? capacitors : (lasers + 1) / 2);
            f.FeedersSupplied = 2.0 * (regulators >= 0 ? regulators : (feeders + 1) / 2);
            f.Cooling = pumps;
            return f;
        }

        private static double[] Ones(int n) { double[] a = new double[Math.Max(0, n)]; for (int i = 0; i < a.Length; i++) a[i] = 1.0; return a; }
    }

    /// <summary>One beat of the eight: which feeder fired (-1 for a silent beat) and how many heads struck its pellet.</summary>
    internal struct PlantBeat { public int Feeder, Heads; }

    /// <summary>What the plant delivers at one rate. Rates per second; nothing here knows the ship.</summary>
    internal struct PlantOutput
    {
        public bool Valid;                 // every feeder switched in is supplied and has a powered head to light it
        public int FeedersRunning, HeadsLit;
        public double Ignition;            // ignition power per running feeder: 1 is one stock head each
        public double PelletRate;          // pellets a second
        public double He3, HeavyWater;     // kg a second drawn from the tanks
        public double MassLost;            // kg a second leaving the ship: the pellet, and the oxygen cracked off the heavy water
        public double ExhaustSpeed;        // m/s
        public double Thrust;              // newtons
        public double BaseLoad, HeadLoad, CryoLoad;     // share of the cooling in use; 1 = all of it. No cooling: infinity.
        public PlantBeat[] Order;          // eight beats
    }

    /// <summary>
    /// The figures the plant is built on. The four rates, the pellet and STANDBY are Gareth's design R18.
    /// The laser rule is his of 2026-12-15: no second pulse; more heads on a feeder are more ignition power
    /// and a cleaner, hotter burn, with diminishing returns, and each one adds the same heat.
    /// All of it is tuning.
    /// </summary>
    internal sealed class PlantConfig
    {
        public double PelletsPerFeeder = 95.0 / 60.0;      // a second, at FULL, for a feeder rated 1
        public double PelletHe3 = 0.030, PelletDeuterium = 0.020, PelletHeavyWater = 0.100;     // kg; 80 g of each 100 g of heavy water is oxygen, put overboard
        public double SpeedQuarter = 1.0e7, SpeedHalf = 1.1e7, SpeedFull = 1.2e7;               // m/s at ignition power 1: a higher rate burns cleaner
        public double IgnitionGain = 0.60;                 // the most that extra ignition power can add to exhaust speed
        public double IgnitionHalving = 1.0;               // each this much more power closes half of what is left to that ceiling
        public double IgnitionTime = 0.0;                  // how much longer a pellet's cycle takes per unit of extra power. None, as tuned.
        public double BaseHeat = 1.40, HeadHeat = 0.80;    // cooling a feeder rated 1 needs at FULL, and what each unit of extra ignition power adds
        public double StandbyInterval = 540.0;             // seconds between cold shots, whatever is fitted
        public double StandbyHeat = 0.04;                  // a placeholder

        public static readonly PlantConfig Default = new PlantConfig();

        /// <summary>How much faster the exhaust leaves for this ignition power. 1 at power 1; 1.30 at 2; never more than 1 + IgnitionGain.</summary>
        public double Burn(double ignition)
        {
            if (!(ignition > 1.0)) return 1.0;
            return 1.0 + IgnitionGain * (1.0 - Math.Pow(0.5, (ignition - 1.0) / IgnitionHalving));
        }
    }

    /// <summary>
    /// The fusion plant as a machine with four settings. Given what is switched in and the rate selected, it says
    /// what comes out: thrust, fuel from each tank, heat against the cooling, and the firing order over eight beats.
    /// One function for hand flight, plotting, time skips and the simulator, so they cannot disagree.
    /// </summary>
    internal static class TorchPlant
    {
        public static PlantOutput Evaluate(PlantFit fit, TorchRate rate, PlantConfig cfg)
        {
            PlantOutput o = new PlantOutput();
            int m = (int)rate;
            int feeders = fit.Feeders != null ? fit.Feeders.Length : 0, heads = fit.Lasers != null ? fit.Lasers.Length : 0;
            int lit = Math.Min(heads, (int)Math.Floor(fit.HeadsPowered + 1e-9));
            int supplied = Math.Min(feeders, (int)Math.Floor(fit.FeedersSupplied + 1e-9));
            o.HeadsLit = Math.Max(0, lit);
            o.FeedersRunning = Math.Max(0, Math.Min(supplied, lit));         // a feeder with no head of its own cannot be lit
            o.Valid = feeders > 0 && o.FeedersRunning == feeders;
            o.Order = new PlantBeat[8];
            for (int i = 0; i < 8; i++) { o.Order[i].Feeder = -1; o.Order[i].Heads = 0; }
            if (!o.Valid) return o;

            double power = 0.0, feed = 0.0;
            for (int i = 0; i < lit; i++) power += Math.Max(0.0, fit.Lasers[i]);
            for (int i = 0; i < feeders; i++) feed += Math.Max(0.0, fit.Feeders[i]);
            o.Ignition = power / feeders;

            // The firing order: feeders take turns; the heads are shared out as evenly as they go, the odd ones to the earlier feeders.
            int step = m == 0 ? 8 : (m == 1 ? 4 : (m == 2 ? 2 : 1)), shots = 0;
            for (int i = 0; i < 8; i += step)
            {
                int a = m == 0 ? 0 : shots % feeders;
                o.Order[i].Feeder = a;
                o.Order[i].Heads = m == 0 ? 1 : lit / feeders + (a < lit % feeders ? 1 : 0);
                shots++;
            }

            if (m == 0)
            {
                // One cold shot for the whole plant, one head, exhaust closed.
                o.PelletRate = 1.0 / cfg.StandbyInterval;
                o.He3 = o.PelletRate * cfg.PelletHe3; o.HeavyWater = o.PelletRate * cfg.PelletHeavyWater;
                o.MassLost = o.He3 + o.HeavyWater;
                o.BaseLoad = fit.Cooling > 0.0 ? cfg.StandbyHeat / fit.Cooling : double.PositiveInfinity;
                o.CryoLoad = o.BaseLoad;
                return o;
            }

            double share = (m == 1 ? 0.25 : (m == 2 ? 0.5 : 1.0)) * (fit.Cycle > 0.0 ? fit.Cycle : 1.0);
            double extra = Math.Max(0.0, o.Ignition - 1.0), slow = 1.0 / (1.0 + cfg.IgnitionTime * extra);
            o.PelletRate = feed * share * slow * cfg.PelletsPerFeeder;
            o.He3 = o.PelletRate * cfg.PelletHe3; o.HeavyWater = o.PelletRate * cfg.PelletHeavyWater;
            o.MassLost = o.He3 + o.HeavyWater;
            o.ExhaustSpeed = (m == 1 ? cfg.SpeedQuarter : (m == 2 ? cfg.SpeedHalf : cfg.SpeedFull)) * cfg.Burn(o.Ignition) * (fit.Coils > 0.0 ? fit.Coils : 1.0);
            o.Thrust = o.PelletRate * (cfg.PelletHe3 + cfg.PelletDeuterium) * o.ExhaustSpeed;          // the oxygen leaves cold and pushes nothing
            double baseHeat = cfg.BaseHeat * feed * share * slow, headHeat = cfg.HeadHeat * extra * feed * share * slow;
            if (fit.Cooling > 0.0) { o.BaseLoad = baseHeat / fit.Cooling; o.HeadLoad = headHeat / fit.Cooling; o.CryoLoad = o.BaseLoad + o.HeadLoad; }
            else { o.BaseLoad = o.HeadLoad = o.CryoLoad = double.PositiveInfinity; }
            return o;
        }

        /// <summary>Acceleration in g for a ship of this mass, now. It rises as the tanks empty: thrust does not change.</summary>
        public static double Gees(PlantOutput o, double massKg) { return massKg > 0.0 ? o.Thrust / massKg / 9.80665 : 0.0; }

        public const double SafetyGees = 2.0;       // what the torch safety holds a ship to, as in the stock game

        /// <summary>
        /// The rate the plant actually runs at: the highest, no higher than the one selected, that keeps a ship of
        /// this mass within the acceleration allowed, stepping down as the tanks empty.
        ///
        /// With the safety on, that is 2 g at most, whatever the crew can take, and a rate the cooling cannot hold
        /// is passed over as well. With it off, only the limit given applies and nothing is held back for heat:
        /// off is off. It never steps below QUARTER while burning: there is no gentler torch than that.
        /// </summary>
        public static TorchRate Allowed(PlantFit fit, TorchRate selected, double massKg, double limitGees, bool safety, PlantConfig cfg)
        {
            if (selected == TorchRate.Standby) return TorchRate.Standby;
            double limit = safety ? Math.Min(limitGees, SafetyGees) : limitGees;
            for (int m = (int)selected; m > (int)TorchRate.Quarter; m--)
            {
                PlantOutput o = Evaluate(fit, (TorchRate)m, cfg);
                if (Gees(o, massKg) <= limit && (!safety || o.CryoLoad <= 1.0 + 1e-9)) return (TorchRate)m;
            }
            return TorchRate.Quarter;
        }

        /// <summary>True if, with the safety on, this rate may be selected at all: the cooling holds it. (Acceleration is handled by stepping down, not by refusing.)</summary>
        public static bool Holds(PlantFit fit, TorchRate rate, PlantConfig cfg)
        {
            return rate == TorchRate.Standby || Evaluate(fit, rate, cfg).CryoLoad <= 1.0 + 1e-9;
        }
    }
}
