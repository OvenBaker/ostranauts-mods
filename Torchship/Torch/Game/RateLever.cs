// The firing rates the torch has, and the lever that sets them, for a flight plan's torch steps and for other mods.
//
// It was TorchLever until 0.28.0. FlightPlan.dll, whose modules are ours since then, looks for that name before it does anything,
// and stays off without it: so the old mod left in the plugins folder cannot run beside this one. Do not bring the name back.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Torchship
{
    /// <summary>
    /// What a flight plan or another mod needs to run the torch as the pilot would. Flight Plan's torch steps offer whatever is in Rates, so a
    /// rate added to TorchRate, with its place in TorchDrive.LeverAt, RateFor and RateName, appears there by itself.
    /// </summary>
    public static class RateLever
    {
        /// <summary>
        /// Every rate this ship's torch fires at, lowest first. A laser plant has the three of Rates(); a rail plant has one, ON, at the
        /// top of the lever's travel; a ring's lever stops anywhere, and has three marks. A ship without a reactor of ours to read is given the three.
        /// </summary>
        public static IList<KeyValuePair<string, double>> Rates(Ship ship)
        {
            if (TorchFit.OnRing(ship != null ? ship.Reactor : null))
            {
                // Its lever stops anywhere from the lowest of these to the end; these are the marks on it.
                List<KeyValuePair<string, double>> marks = new List<KeyValuePair<string, double>>();
                foreach (double lever in new[] { RingModel.Least, RingModel.Economical, RingModel.Most }) marks.Add(new KeyValuePair<string, double>(TorchDrive.RateName(TorchPlant.RingRate(lever)), RingModel.ToSlide(lever)));
                return marks;
            }
            if (!TorchFit.OnRail(ship != null ? ship.Reactor : null)) return Rates();
            return new List<KeyValuePair<string, double>> { new KeyValuePair<string, double>(TorchDrive.RateName(TorchRate.Full, true), TorchDrive.LeverAt(TorchRate.Full)) };
        }

        /// <summary>What this ship's torch safety holds it to, in g, whether or not it is switched on now.</summary>
        public static double SafetyGees(Ship ship)
        {
            CondOwner reactor = ship != null ? ship.Reactor : null;
            return TorchFit.OnRail(reactor) ? RailModel.SafetyGees : (TorchFit.OnRing(reactor) ? RingModel.SafetyGees : TorchPlant.SafetyGees);
        }

        /// <summary>Every rate that fires on a laser plant, lowest first: its name on the console and where the lever rests for it (0 to 1). For a particular ship ask Rates(ship).</summary>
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
