using System;

namespace AdAspera.Torch
{
    /// <summary>The four rates the plant runs at. Nothing between them.</summary>
    internal enum TorchRate { Standby = 0, Quarter = 1, Half = 2, Full = 3 }

    /// <summary>What is switched in for the next burn: feeders, laser heads and what supports them, and the pumps that are working.</summary>
    internal struct PlantFit
    {
        public int Lasers, Capacitors, Feeders, Regulators, Pumps;

        public PlantFit(int feeders, int lasers, int pumps, int capacitors = -1, int regulators = -1)
        {
            Feeders = feeders; Lasers = lasers; Pumps = pumps;
            Capacitors = capacitors >= 0 ? capacitors : (lasers + 1) / 2;      // one bank carries two heads
            Regulators = regulators >= 0 ? regulators : (feeders + 1) / 2;     // one regulator supplies two feeders
        }
    }

    /// <summary>One beat of the eight: which feeder fired, and which head struck its pellet a second time (-1 for none). Feeder -1 is a silent beat.</summary>
    internal struct PlantBeat { public int Feeder, Second; }

    /// <summary>What the plant delivers at one rate. Rates per second; nothing here knows the ship.</summary>
    internal struct PlantOutput
    {
        public bool Valid;                 // every switched-in feeder has a powered head to light it
        public int PoweredLasers;          // heads the capacitors can carry
        public double Paired;              // share of pellets struck twice, 0 to 1
        public double PelletRate;          // pellets a second
        public double He3, HeavyWater;     // kg a second drawn from the tanks
        public double MassLost;            // kg a second leaving the ship: the pellet, and the oxygen cracked off the heavy water
        public double ExhaustSpeed;        // m/s
        public double Thrust;              // newtons
        public double PrimaryLoad, SecondaryLoad, CryoLoad;     // share of the working pumps' cooling; 1 = all of it. No pumps: infinity.
        public PlantBeat[] Order;          // eight beats
    }

    /// <summary>The figures the plant is built on. Gareth's design R18 (2026-12-15), which keeps R16's arithmetic. All of it is tuning, none of it physics to be defended to a decimal.</summary>
    internal sealed class PlantConfig
    {
        public double PelletsPerFeeder = 95.0 / 60.0;      // a second, at FULL
        public double PelletHe3 = 0.030, PelletDeuterium = 0.020, PelletHeavyWater = 0.100;     // kg; 80 g of each 100 g of heavy water is oxygen, put overboard
        public double SpeedQuarter = 1.0e7, SpeedHalf = 1.1e7, SpeedFull = 1.2e7;               // m/s from a pellet struck once
        public double SecondStrike = 0.30;                 // more from a pellet struck twice
        public double SecondStrikeTime = 0.0;              // how much longer a twice-struck pellet's cycle takes. R18: none. (0.5 is the retune tried 2026-12-15.)
        public double PrimaryHeat = 0.80, SecondaryHeat = 0.40;     // pumps' worth per feeder at FULL; the second for a fully paired stream
        public double StandbyInterval = 540.0;             // seconds between cold shots, whatever is fitted
        public double StandbyHeat = 0.04;                  // pumps' worth; a placeholder
        public bool SharedSecondary = true;                // a lone extra head serves both streams when it has time to; false keeps it to stream A

        public static readonly PlantConfig Default = new PlantConfig();
    }

    /// <summary>
    /// The fusion plant as a machine with four settings. Given what is switched in and the rate selected, it says
    /// what comes out: thrust, fuel from each tank, heat against the pumps, and the firing order over eight beats.
    /// One function for hand flight, plotting, time skips and the simulator, so they cannot disagree.
    /// </summary>
    internal static class TorchPlant
    {
        public static PlantOutput Evaluate(PlantFit fit, TorchRate rate, PlantConfig cfg)
        {
            PlantOutput o = new PlantOutput();
            int m = (int)rate;
            int powered = Math.Max(0, Math.Min(fit.Lasers, 2 * fit.Capacitors));
            int lit = Math.Max(0, Math.Min(fit.Feeders, Math.Min(powered, 2 * fit.Regulators)));        // feeders that can run
            int spare = Math.Min(lit, powered - lit);                                                   // heads left over for second strikes
            o.PoweredLasers = powered;
            o.Valid = lit == fit.Feeders && lit > 0;
            o.Order = new PlantBeat[8];
            int step = m == 0 ? 8 : (m == 1 ? 4 : (m == 2 ? 2 : 1));
            int shots = 0, pairs = 0;
            for (int i = 0; i < 8; i++)
            {
                o.Order[i].Feeder = -1; o.Order[i].Second = -1;
                if (i % step != 0 || !o.Valid) continue;
                int a = shots++ % lit, b = -1;
                if (m != 0 && spare > 0)
                {
                    if (spare == lit) b = lit + a;                                          // a head of its own for each stream
                    else if (a == 0 || (cfg.SharedSecondary && step >= 2)) b = lit;         // one head between two streams: it needs two beats to recover
                }
                if (b >= 0) pairs++;
                o.Order[i].Feeder = a; o.Order[i].Second = b;
            }
            if (!o.Valid) { o.CryoLoad = 0.0; return o; }

            if (m == 0)
            {
                // One cold shot for the whole plant, struck once, exhaust closed.
                o.PelletRate = 1.0 / cfg.StandbyInterval;
                o.He3 = o.PelletRate * cfg.PelletHe3; o.HeavyWater = o.PelletRate * cfg.PelletHeavyWater;
                o.MassLost = o.He3 + o.HeavyWater;
                o.PrimaryLoad = fit.Pumps > 0 ? cfg.StandbyHeat / fit.Pumps : double.PositiveInfinity;
                o.CryoLoad = o.PrimaryLoad;
                return o;
            }

            double share = m == 1 ? 0.25 : (m == 2 ? 0.5 : 1.0);
            o.Paired = shots > 0 ? pairs / (double)shots : 0.0;
            double slow = 1.0 / (1.0 + cfg.SecondStrikeTime * o.Paired);
            o.PelletRate = lit * share * slow * cfg.PelletsPerFeeder;
            o.He3 = o.PelletRate * cfg.PelletHe3; o.HeavyWater = o.PelletRate * cfg.PelletHeavyWater;
            o.MassLost = o.He3 + o.HeavyWater;
            o.ExhaustSpeed = (m == 1 ? cfg.SpeedQuarter : (m == 2 ? cfg.SpeedHalf : cfg.SpeedFull)) * (1.0 + cfg.SecondStrike * o.Paired);
            o.Thrust = o.PelletRate * (cfg.PelletHe3 + cfg.PelletDeuterium) * o.ExhaustSpeed;          // the oxygen leaves cold and pushes nothing
            double primary = cfg.PrimaryHeat * lit * share * slow, secondary = cfg.SecondaryHeat * lit * share * o.Paired * slow;
            if (fit.Pumps > 0) { o.PrimaryLoad = primary / fit.Pumps; o.SecondaryLoad = secondary / fit.Pumps; o.CryoLoad = o.PrimaryLoad + o.SecondaryLoad; }
            else { o.PrimaryLoad = o.SecondaryLoad = o.CryoLoad = double.PositiveInfinity; }
            return o;
        }

        /// <summary>Acceleration in g for a ship of this mass, now. It rises as the tanks empty: thrust does not change.</summary>
        public static double Gees(PlantOutput o, double massKg) { return massKg > 0.0 ? o.Thrust / massKg / 9.80665 : 0.0; }
    }
}
