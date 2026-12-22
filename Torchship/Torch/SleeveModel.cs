using System;

namespace Torchship
{
    /// <summary>
    /// The cooling sleeve's figures, and the sums for the cold flood. The heat itself is Ad Aspera's (JacketModel): the
    /// sleeve only says what is on which tank.
    /// </summary>
    internal static class SleeveModel
    {
        /// <summary>W/K through a sound jacket on the stock canister: 79 W at 180 K in a 293 K room.</summary>
        internal const double CanisterConductance = 0.7;
        /// <summary>Watts of cooling the head gives at most, while the tank is warm. Placeholder.</summary>
        internal const double HeadWatts = 2000.0;
        internal const double Mild = 230.0, Chill = 180.0, Deep = 130.0;      // the set points, K; Chill unless told otherwise

        /// <summary>The set point a sleeve's marks ask for. It never carries both; if a save says so, the milder one.</summary>
        internal static double SetPoint(bool mild, bool deep) { return mild ? Mild : deep ? Deep : Chill; }
        /// <summary>
        /// The rated draw, the most the head's motor uses: the author's figure (22 December 2026, "1000w"). As the tank
        /// gets colder the same power moves less heat. What it is really charged is worked out each second.
        /// </summary>
        internal const double RatedWatts = 1000.0;
        // Placeholders: the head is the stock air pump (11 kg, $2,050, damaged $510); the jacket 5 kg and $100 a square metre
        // over the canister's 4.1 m2. Damaged, the pump's share. Its work is the stock air pump's.
        internal const double Mass = 32.0, Price = 2460.0, DamagedPrice = 612.0;
        /// <summary>The least volume, m3, of a vessel that counts as a canister or a tank: a carried bottle or oxygen candle has 0.03 at most.</summary>
        internal const double LeastVolume = 0.1;

        /// <summary>By surface, for a canister of another volume that a mod might add.</summary>
        internal static double Conductance(double volume)
        {
            return CanisterConductance * Math.Pow(volume / TankModel.CanisterVolume, 2.0 / 3.0);
        }

        /// <summary>
        /// What a station fill to this rating holds and what is in it now, in kg: the room for gas counted at the
        /// temperature the fill leaves it at (fill), what is aboard at the temperature it is (now).
        /// </summary>
        internal static void Quote(double volume, double rating, double pressure, double now, double fill, double molar, out double cap, out double aboard)
        {
            cap = volume * rating / StationR / now * molar;
            aboard = pressure / rating * cap;
            if (fill != now) cap *= now / fill;
        }
        /// <summary>
        /// What the manoeuvring-gas gauge should add for a sleeved tank: the game counts a full one at 293 K; a colder one
        /// is full with more in it. Nothing at 293 K or above. In kg.
        /// </summary>
        internal static double GaugeExtra(double volume, double rating, double temperature, double molar)
        {
            return temperature > 1.0 && temperature < 293.0 ? volume * rating / StationR * molar * (1.0 / temperature - 1.0 / 293.0) : 0.0;
        }

        internal const double StationR = 0.008314000442624092;      // the kiosk's own constant, kPa m3 / (mol K)

        /// <summary>
        /// How much of a pump's step may go in: all of it, or the share that brings the delivery just to the ceiling. A
        /// big pump on a full canister can move more in one step than a small room takes. pressure and volume: the
        /// delivery's now; step and arriving: the moles the pump would add, and their temperature. gamma: 1.4 into a vessel (gas forced in heats), 1 into a room.
        /// </summary>
        internal static double StepShare(double ceiling, double pressure, double volume, double step, double arriving, double gamma)
        {
            if (double.IsInfinity(ceiling) || double.IsNaN(ceiling) || !(volume > 0.0) || !(step > 0.0) || !(arriving > 0.0)) return 1.0;
            double room = (ceiling - pressure) * volume / (FittingModel.R * arriving * gamma);
            return Math.Max(0.0, Math.Min(1.0, room / step));
        }
    }
}
