using System;

namespace AdAspera.Torch
{
    /// <summary>
    /// Fuel sums for burns inside rated output, where the drive spends mass in proportion to thrust. The
    /// game keeps its fuel account in "seconds remaining"; these put that on a physical footing: one
    /// second is one second at rated output, and a burn costs what the rocket equation says it does.
    /// </summary>
    public static class TorchLedger
    {
        /// <summary>Effective exhaust velocity over everything that leaves the ship, m/s.</summary>
        public static double ExhaustVelocity(TorchHardware h, TorchConfig cfg)
        {
            double rate = TorchModel.MassRate(h, cfg);
            return rate <= 0.0 ? 0.0 : TorchModel.RatedThrust(h, cfg) / rate;
        }

        /// <summary>Helium-3 drawn per second at rated output, kg/s.</summary>
        public static double He3Rate(TorchHardware h, TorchConfig cfg)
        {
            return TorchModel.MassRate(h, cfg) / cfg.MassPerHe3;
        }

        /// <summary>How long the tanks last at rated output, s. Whichever fuel runs out first decides.</summary>
        public static double RatedSeconds(double he3, double d2o, double he3Rate, TorchConfig cfg)
        {
            if (he3Rate <= 0.0) return 0.0;
            return Math.Max(0.0, Math.Min(he3 / he3Rate, d2o / (he3Rate * cfg.D2OPerHe3)));
        }

        /// <summary>Mass spent changing speed by deltaV from wet mass m, kg. Holds however the burn is throttled inside rated output.</summary>
        public static double MassForDeltaV(double m, double deltaV, double exhaustVelocity)
        {
            if (exhaustVelocity <= 0.0 || deltaV <= 0.0 || m <= 0.0) return 0.0;
            return m * (1.0 - Math.Exp(-deltaV / exhaustVelocity));
        }

        /// <summary>
        /// Mass spent holding acceleration a (m/s2) for a time from wet mass m, kg, at any output up to the
        /// mechanical limit. Inside rated output this is the rocket equation; above it the feed penalty
        /// makes each newton dearer, and the sum is stepped through as the ship lightens.
        /// </summary>
        public static double MassForHeldBurn(double m, double a, double seconds, double ratedThrust, double massRate, TorchConfig cfg)
        {
            if (!(m > 0.0) || !(a > 0.0) || !(seconds > 0.0) || !(ratedThrust > 0.0) || !(massRate > 0.0)) return 0.0;
            if (a * m / ratedThrust <= cfg.RatedX) return MassForDeltaV(m, a * seconds, ratedThrust / massRate);
            const int steps = 64;
            double h = seconds / steps, at = m;
            for (int i = 0; i < steps && at > 0.0; i++)
            {
                double k1 = Burn(at, a, ratedThrust, massRate, cfg);
                double k2 = Burn(at - 0.5 * h * k1, a, ratedThrust, massRate, cfg);
                double k3 = Burn(at - 0.5 * h * k2, a, ratedThrust, massRate, cfg);
                double k4 = Burn(at - h * k3, a, ratedThrust, massRate, cfg);
                at -= h / 6.0 * (k1 + 2.0 * k2 + 2.0 * k3 + k4);
            }
            return m - Math.Max(0.0, at);
        }

        private static double Burn(double m, double a, double ratedThrust, double massRate, TorchConfig cfg)
        {
            if (m <= 0.0) return 0.0;
            double x = Math.Min(a * m / ratedThrust, cfg.MechanicalX);
            return massRate * TorchModel.Feed(x, cfg);
        }

        /// <summary>Mass spent holding a thrust for a time, kg, with the feed penalty above rated output.</summary>
        public static double MassForOutput(double thrust, double seconds, double ratedThrust, double massRate, TorchConfig cfg)
        {
            if (!(thrust > 0.0) || !(seconds > 0.0) || !(ratedThrust > 0.0)) return 0.0;
            double x = Math.Min(thrust / ratedThrust, cfg.MechanicalX);
            return massRate * TorchModel.Feed(x, cfg) * seconds;
        }

        /// <summary>Heat to shed at output x, as a share of what the pumps and vented oxygen can carry. Above 1 the core warms.</summary>
        public static double HeatLoad(TorchHardware h, double x, TorchConfig cfg)
        {
            if (h.UsePlant) { double load = h.AtRate.CryoLoad; return double.IsInfinity(load) ? (x > 0.0 ? 3.0 : 0.0) : load * Math.Max(0.0, x); }
            double y = TorchModel.Feed(x, cfg);
            double carry = Math.Min(cfg.CoolPerPump * h.Pumps, cfg.CoolPerFeed * h.Feeders * y);
            double heat = TorchModel.Heat(h, x, cfg);
            if (carry <= 0.0) return heat > 0.0 ? 3.0 : 0.0;
            return heat / carry;
        }

        // ---- the same heat, by where it comes from, and the energy behind it. Nothing here is a new rule:
        // each is a term the model already computes, or follows from its stream speed and pellet feed.

        /// <summary>Heat that follows the pellet feed: neutrons and pulsed-field heating in the coils. Pump units.</summary>
        public static double CoilHeat(TorchHardware h, double x, TorchConfig cfg)
        {
            return x <= 0.0 ? 0.0 : h.Feeders * cfg.HeatFeed * TorchModel.Feed(x, cfg);
        }

        /// <summary>Heat that follows the burn: X-rays landing on the liner. Pump units.</summary>
        public static double XRayHeat(TorchHardware h, double x, TorchConfig cfg)
        {
            if (x <= 0.0) return 0.0;
            return h.Feeders * cfg.HeatDrive * TorchModel.Energy(h) * x * x / TorchModel.Feed(x, cfg);
        }

        /// <summary>What the pumps and the vented oxygen can carry at output x. Pump units.</summary>
        public static double Cooling(TorchHardware h, double x, TorchConfig cfg)
        {
            return Math.Min(cfg.CoolPerPump * h.Pumps, cfg.CoolPerFeed * h.Feeders * TorchModel.Feed(x, cfg));
        }

        /// <summary>
        /// Highest output up to cap at which the heat load stays within "limit" (1 = exactly what the cooling
        /// carries). The engineer's heat limit: below 1 it holds the drive back early, above 1 it lets the core warm.
        /// </summary>
        public static double OutputForHeat(TorchHardware h, double cap, double limit, TorchConfig cfg)
        {
            if (cap <= 0.0 || limit <= 0.0 || TorchModel.Energy(h) <= 0.0) return 0.0;
            if (HeatLoad(h, cap, cfg) <= limit * (1.0 + 1e-12)) return cap;
            double lo = 0.0, hi = cap;
            for (int i = 0; i < 60; i++)
            {
                double mid = 0.5 * (lo + hi);
                if (HeatLoad(h, mid, cfg) <= limit * (1.0 + 1e-12)) lo = mid; else hi = mid;
            }
            return lo < 1e-6 ? 0.0 : lo;
        }

        /// <summary>Power carried off by the fusion stream at output x, W: half the stream's mass flow times its speed squared.</summary>
        public static double StreamPower(TorchHardware h, double x, TorchConfig cfg)
        {
            if (x <= 0.0) return 0.0;
            double e = TorchModel.Energy(h), y = TorchModel.Feed(x, cfg);
            return 0.5 * cfg.RatedThrustPerFeeder * cfg.DirectedVelocity * h.Feeders * e * x * x / y;
        }

        /// <summary>Pellets fired per second across all feeders at output x. Below rated the drive skips whole pulses; overdrive feeds extra.</summary>
        public static double Pulses(TorchHardware h, double x, TorchConfig cfg)
        {
            return x <= 0.0 ? 0.0 : cfg.PulseRate * h.Feeders * TorchModel.Feed(x, cfg);
        }

        /// <summary>Energy one pellet puts into the stream, J. The same at any throttle inside rated; less in overdrive, where pellets are spent faster than they burn.</summary>
        public static double PelletEnergy(TorchHardware h, double x, TorchConfig cfg)
        {
            double n = Pulses(h, x, cfg);
            return n <= 0.0 ? 0.0 : StreamPower(h, x, cfg) / n;
        }

        /// <summary>Mass spent holding a thrust for a time, kg.</summary>
        public static double MassForThrust(double thrust, double seconds, double exhaustVelocity)
        {
            if (exhaustVelocity <= 0.0 || thrust <= 0.0 || seconds <= 0.0) return 0.0;
            return thrust * seconds / exhaustVelocity;
        }

        /// <summary>Speed change the fuel aboard can deliver from wet mass m, m/s.</summary>
        public static double DeltaVAvailable(double m, double he3, double d2o, double exhaustVelocity, TorchConfig cfg)
        {
            double usable = Math.Max(0.0, Math.Min(he3, d2o / cfg.D2OPerHe3)) * cfg.MassPerHe3;
            if (exhaustVelocity <= 0.0 || usable <= 0.0 || m <= usable) return 0.0;
            return exhaustVelocity * Math.Log(m / (m - usable));
        }
    }
}
