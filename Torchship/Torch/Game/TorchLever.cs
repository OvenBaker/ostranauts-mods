// For other mods: the firing rates the torch has, and the lever that sets them.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Torchship
{
    /// <summary>
    /// What another mod needs to run the torch as the pilot would. Flight Plan's torch steps offer whatever is in Rates, so a
    /// rate added to TorchRate, with its place in TorchDrive.LeverAt, RateFor and RateName, appears there by itself.
    /// </summary>
    public static class TorchLever
    {
        /// <summary>Every rate that fires, lowest first: its name on the console and where the lever rests for it (0 to 1).</summary>
        public static IList<KeyValuePair<string, double>> Rates()
        {
            List<KeyValuePair<string, double>> all = new List<KeyValuePair<string, double>>();
            foreach (TorchRate r in Enum.GetValues(typeof(TorchRate)))
                if (r != TorchRate.Standby) all.Add(new KeyValuePair<string, double>(TorchDrive.RateName(r), TorchDrive.LeverAt(r)));
            all.Sort((a, b) => a.Value.CompareTo(b.Value));
            return all;
        }

        /// <summary>Where a ship's lever is. 0 is standby, and a ship without a reactor.</summary>
        public static double Get(Ship ship)
        {
            double v;
            return ship != null && double.TryParse(ship.GetReactorGPMValue("slidCycle"), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0.0;
        }

        /// <summary>Moves a ship's lever, as the console's does. The no-wake lock and the reactor's own safeties still have the last word.</summary>
        public static void Set(Ship ship, double lever)
        {
            if (ship != null) ship.SetReactorGPMValue("slidCycle", lever.ToString("0.####", CultureInfo.InvariantCulture));
        }
    }
}
