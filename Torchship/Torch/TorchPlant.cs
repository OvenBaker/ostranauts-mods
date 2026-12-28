using System;

namespace Torchship
{
    /// <summary>
    /// The four rates the plant runs at. Nothing between them. A rail plant (PlantFit.OnRail) has two of them: Standby, and Full, which its
    /// lever calls ON. A ring's lever (PlantFit.OnRing) stops anywhere from 0.4 to 2: its rates are that in thousandths, 400 to 2000,
    /// and Full means its end. TorchPlant.RingLever and RingRate turn one into the other.
    /// </summary>
    public enum TorchRate { Standby = 0, Quarter = 1, Half = 2, Full = 3 }

    /// <summary>
    /// What is switched in for the next burn, as capacities, not as a count of particular parts. Each part
    /// carries a rating, and a part of the stock game is worth 1: a feeder's pellet rate, a laser head's
    /// ignition power, the heads a capacitor can power, the feeders a regulator can supply (stock: 2 each),
    /// a pump's cooling. A better part from another mod declares a bigger number and everything here follows.
    /// </summary>
    public struct PlantFit
    {
        public double[] Feeders;           // pellet-rate rating of each feeder switched in
        public double[] Lasers;            // ignition power of each head switched in, in the order they are powered
        public double HeadsPowered;        // heads the capacitors can carry between them
        public double FeedersSupplied;     // feeders the regulators can supply between them
        public double Cooling;             // the working pumps' cooling, added up
        public double Cycle;               // how fast the core turns its whole pulse cycle over: 1 for the stock core (0 reads as 1). A fast-cycling field raises it; the heat rises with it.
        public double Coils;               // how well the core's field turns the burn into thrust: 1 for the stock core (0 reads as 1)

        public bool OnRail;                // a rail plant (RailModel), not a laser one. It has one setting, on, and its own torch safety.
        public int RailSections;           // sections in the line, the crossing among them
        public double RailWorst;           // the worst section's condition, 1 new. 0: the rail is broken or wrongly laid, and will not fire.

        public bool OnRing;                // a ring plant (RingModel). Its second fuel is liquid deuterium, and its lever stops anywhere.
        public bool RingFloor;             // while a course is worked out: never below its lowest setting, so the course's peak shows what the ship would pull

        /// <summary>What this plant's torch safety holds a ship to, in g.</summary>
        public double SafetyGees { get { return OnRail ? RailModel.SafetyGees : (OnRing ? RingModel.SafetyGees : TorchPlant.SafetyGees); } }

        /// <summary>A ring plant. Its heat never holds the drive back, so its cooling is only marked as there.</summary>
        public static PlantFit Ring() { PlantFit f = Stock(0, 0, 0); f.OnRing = true; f.Cooling = 1.0; return f; }

        /// <summary>A rail plant with a sound rail, its target feeder and its regulator.</summary>
        public static PlantFit Rail(int sections, double worst, double pumps)
        {
            PlantFit f = Stock(1, 0, 0, 0, 1);
            f.OnRail = true; f.RailSections = sections; f.RailWorst = worst; f.Cooling = pumps;
            return f;
        }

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
    public struct PlantBeat { public int Feeder, Heads; }

    /// <summary>What the plant delivers at one rate. Rates per second; nothing here knows the ship.</summary>
    public struct PlantOutput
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
    /// The speeds and the laser rule are his of 2026-12-24 (docs/SULAIMAN-REBALANCE.md): a second head on a feeder
    /// releases a quarter more energy, for a quarter more heat; a third does nothing.
    /// All of it is tuning. The pellet here is the one source for the fuel split: TorchConfig takes its shares from it.
    /// </summary>
    public sealed class PlantConfig
    {
        public double PelletsPerFeeder = 95.0 / 60.0;      // a second, at FULL, for a feeder rated 1
        public double PelletHe3 = 0.030, PelletDeuterium = 0.020, PelletHeavyWater = 0.100;     // kg; 80 g of each 100 g of heavy water is oxygen, put overboard
        public double SpeedQuarter = 1.20e7, SpeedHalf = 1.32e7, SpeedFull = 1.44e7;            // m/s at ignition power 1: a higher rate burns cleaner
        public int HeadsPerFeeder = 2;                     // the most heads a feeder takes, and the most ignition power that counts on it
        public double HeadEnergy = 0.25;                   // how much more energy a pellet releases for each unit of extra ignition power
        public double IgnitionTime = 0.0;                  // how much longer a pellet's cycle takes per unit of extra power. None, as tuned.
        public double BaseHeat = 1.40, HeadHeat = 0.35;    // cooling a feeder rated 1 needs at FULL, and what each unit of extra ignition power adds
        public double StandbyInterval = 540.0;             // seconds between cold shots, whatever is fitted
        public double StandbyHeat = 0.04;                  // a placeholder

        public static readonly PlantConfig Default = new PlantConfig();

        // The fuel split, by mass, as the pellet has it.
        public double He3Share { get { return PelletHe3 / (PelletHe3 + PelletDeuterium); } }                    // of what burns
        public double HeavyWaterPerHe3 { get { return PelletHeavyWater / PelletHe3; } }
        public double OxygenPerHe3 { get { return (PelletHeavyWater - PelletDeuterium) / PelletHe3; } }
        public double MassPerHe3 { get { return (PelletHe3 + PelletHeavyWater) / PelletHe3; } }                 // leaving the ship

        /// <summary>Ignition power beyond the one head a feeder needs, as far as it counts.</summary>
        public double Extra(double ignition) { return Math.Max(0.0, Math.Min(ignition, HeadsPerFeeder) - 1.0); }

        /// <summary>How much faster the exhaust leaves for this ignition power: as the square root of the energy released. 1 at power 1; 1.118 at 2 and above.</summary>
        public double Burn(double ignition) { return Math.Sqrt(1.0 + HeadEnergy * Extra(ignition)); }
    }

    /// <summary>
    /// The fusion plant as a machine with four settings. Given what is switched in and the rate selected, it says
    /// what comes out: thrust, fuel from each tank, heat against the cooling, and the firing order over eight beats.
    /// One function for hand flight, plotting, time skips and the simulator, so they cannot disagree.
    /// </summary>
    public static class TorchPlant
    {
        public static PlantOutput Evaluate(PlantFit fit, TorchRate rate, PlantConfig cfg)
        {
            if (fit.OnRail) return Rail(fit, rate, cfg);
            if (fit.OnRing) return Ring(rate);
            PlantOutput o = new PlantOutput();
            int m = (int)rate;
            int feeders = fit.Feeders != null ? fit.Feeders.Length : 0, heads = fit.Lasers != null ? fit.Lasers.Length : 0;
            int lit = Math.Min(Math.Min(heads, cfg.HeadsPerFeeder * feeders), (int)Math.Floor(fit.HeadsPowered + 1e-9));     // heads beyond two to a feeder stay dark
            int supplied = Math.Min(feeders, (int)Math.Floor(fit.FeedersSupplied + 1e-9));
            o.HeadsLit = Math.Max(0, lit);
            o.FeedersRunning = Math.Max(0, Math.Min(supplied, lit));         // a feeder with no head of its own cannot be lit
            o.Valid = feeders > 0 && o.FeedersRunning == feeders;
            o.Order = new PlantBeat[8];
            for (int i = 0; i < 8; i++) { o.Order[i].Feeder = -1; o.Order[i].Heads = 0; }
            if (!o.Valid) return o;

            double power = 0.0, feed = 0.0;
            for (int a = 0; a < feeders; a++)
            {
                double on = 0.0;
                for (int i = a; i < lit; i += feeders) on += Math.Max(0.0, fit.Lasers[i]);
                power += Math.Min(on, cfg.HeadsPerFeeder);
            }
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

            if (m == 0) { Standby(ref o, fit, cfg); return o; }

            double share = (m == 1 ? 0.25 : (m == 2 ? 0.5 : 1.0)) * (fit.Cycle > 0.0 ? fit.Cycle : 1.0);
            double extra = cfg.Extra(o.Ignition), slow = 1.0 / (1.0 + cfg.IgnitionTime * extra);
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

        /// <summary>One cold shot for the whole plant, exhaust closed.</summary>
        private static void Standby(ref PlantOutput o, PlantFit fit, PlantConfig cfg)
        {
            o.PelletRate = 1.0 / cfg.StandbyInterval;
            o.He3 = o.PelletRate * cfg.PelletHe3; o.HeavyWater = o.PelletRate * cfg.PelletHeavyWater;
            o.MassLost = o.He3 + o.HeavyWater;
            o.BaseLoad = fit.Cooling > 0.0 ? cfg.StandbyHeat / fit.Cooling : double.PositiveInfinity;
            o.CryoLoad = o.BaseLoad;
        }

        /// <summary>The rail plant: standby, or all of it. It has no quarter and no half, so asked for either it gives nothing.</summary>
        private static PlantOutput Rail(PlantFit fit, TorchRate rate, PlantConfig cfg)
        {
            PlantOutput o = new PlantOutput();
            o.Order = new PlantBeat[8];
            for (int i = 0; i < 8; i++) o.Order[i].Feeder = -1;
            double effective = RailModel.Effective(fit.RailSections, fit.RailWorst);
            o.Valid = effective > 0.0 && fit.Feeders != null && fit.Feeders.Length > 0 && fit.FeedersSupplied >= 1.0 - 1e-9;
            if (!o.Valid) return o;
            if (rate == TorchRate.Standby) { Standby(ref o, fit, cfg); return o; }
            if (rate != TorchRate.Full) { o.Valid = false; return o; }
            o.FeedersRunning = 1;
            o.PelletRate = RailModel.ShotsPerSecond;
            o.He3 = RailModel.He3PerHour / 3600.0; o.HeavyWater = o.He3 * cfg.HeavyWaterPerHe3;
            o.MassLost = o.He3 + o.HeavyWater;
            o.ExhaustSpeed = RailModel.Exhaust(effective);
            o.Thrust = RailModel.Thrust(effective);
            o.BaseLoad = o.CryoLoad = fit.Cooling > 0.0 ? RailModel.Heat / fit.Cooling : double.PositiveInfinity;
            return o;
        }

        /// <summary>Where a ring's lever stands for a rate, 0 or 0.4 to 2, and the rate for a place on it.</summary>
        public static double RingLever(TorchRate rate) { return rate == TorchRate.Standby ? 0.0 : ((int)rate < 100 ? RingModel.Most : (int)rate / 1000.0); }
        public static TorchRate RingRate(double lever) { return lever >= RingModel.Least - 1e-9 ? (TorchRate)(int)Math.Floor(Math.Min(lever, RingModel.Most) * 1000.0 + 1e-6) : TorchRate.Standby; }
        /// <summary>A course steps a ring's lever down in stretches this many thousandths apart, not without end.</summary>
        public const int RingStep = 20;

        /// <summary>The ring at one place of its lever, holding at Standby. HeavyWater is the second fuel, deuterium here. Its warmth is the room's business (Ring.cs), so none is counted.</summary>
        private static PlantOutput Ring(TorchRate rate)
        {
            RingSetting at = RingModel.Setting(RingLever(rate));
            PlantOutput o = new PlantOutput();
            o.Order = new PlantBeat[8];
            for (int i = 0; i < 8; i++) o.Order[i].Feeder = -1;
            o.Valid = true;
            o.He3 = at.He3 / 3600.0; o.HeavyWater = o.He3 * RingModel.DeuteriumPerHe3; o.MassLost = o.He3 + o.HeavyWater;
            o.Thrust = at.Thrust * 1e6; o.ExhaustSpeed = at.Exhaust * 1000.0;
            return o;
        }

        public const double G0 = 9.80665;

        /// <summary>Acceleration in g for a ship of this mass, now. It rises as the tanks empty: thrust does not change.</summary>
        public static double Gees(PlantOutput o, double massKg) { return massKg > 0.0 ? o.Thrust / massKg / G0 : 0.0; }

        public const double SafetyGees = 2.0;       // what the torch safety holds a ship to, as in the stock game. A plant may have its own: ask PlantFit.SafetyGees.

        /// <summary>
        /// The rate the plant actually runs at: the highest, no higher than the one selected, that keeps a ship of
        /// this mass within the acceleration allowed, stepping down as the tanks empty.
        ///
        /// With the safety on, that is the plant's own figure at most (2 g; 3 g on a rail plant), whatever the crew can take, and a rate the cooling cannot hold
        /// is passed over as well. With it off, only the limit given applies and nothing is held back for heat:
        /// off is off. It never steps below QUARTER while burning: there is no gentler torch than that. A rail plant
        /// has nothing between all and nothing, so where it may not run at all it is held on STANDBY.
        /// </summary>
        public static TorchRate Allowed(PlantFit fit, TorchRate selected, double massKg, double limitGees, bool safety, PlantConfig cfg)
        {
            if (selected == TorchRate.Standby) return TorchRate.Standby;
            double limit = safety ? Math.Min(limitGees, fit.SafetyGees) : limitGees;
            if (fit.OnRail)
            {
                PlantOutput on = Evaluate(fit, TorchRate.Full, cfg);
                return on.Thrust > 0.0 && Gees(on, massKg) <= limit * (1.0 + 1e-9) && (!safety || on.CryoLoad <= 1.0 + 1e-9) ? TorchRate.Full : TorchRate.Standby;
            }
            if (fit.OnRing)
            {
                // It eases back along its lever to what keeps under the limit, and holds if even its lowest setting is too much.
                double lever = Math.Min(RingLever(selected), RingModel.LeverFor(limit * massKg * G0 / 1e6));
                return RingRate(fit.RingFloor ? Math.Max(lever, RingModel.Least) : lever);
            }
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
