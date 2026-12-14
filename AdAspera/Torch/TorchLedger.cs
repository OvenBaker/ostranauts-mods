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
