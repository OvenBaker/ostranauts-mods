using System;

namespace Torchship
{
    /// <summary>One size of cooling sleeve: the tank footprint it goes over, that tank's volume, and the figures that follow.</summary>
    internal sealed class SleeveSize
    {
        internal readonly string Key;       // "1x2": part of every name
        internal readonly int W, H;
        internal readonly double Volume;    // m3, of the tank it is made for
        internal readonly string Fits;      // in words, for the description
        internal readonly string Power;     // where its electricity comes in: the centre of one of its tiles

        internal SleeveSize(string key, int w, int h, double volume, string fits, string power)
        {
            Key = key; W = w; H = h; Volume = volume; Fits = fits; Power = power;
        }

        /// <summary>The jacket's surface: Ad Aspera's for a vessel of that volume (a sphere's), m2.</summary>
        internal double Area { get { return 4.836 * Math.Pow(Volume, 2.0 / 3.0); } }
        /// <summary>The surface against the stock canister's.</summary>
        internal double Surface { get { return Math.Pow(Volume / TankModel.CanisterVolume, 2.0 / 3.0); } }
        internal double Conductance { get { return SleeveModel.Conductance(Volume); } }

        // Placeholders: the head is the stock air pump (11 kg, $2,050, damaged $510); the jacket 5 kg and $100 a square
        // metre, about what a stock canister costs for its surface ($410 for 4.1 m2). Work: the stock air pump's, by the
        // square root of the size against the canister, as the tanks' work goes.
        internal double Mass { get { return Math.Round(11.0 + SleeveModel.JacketMass * Area); } }
        internal double Price { get { return Math.Round((2050.0 + SleeveModel.JacketPrice * Area) / 10.0) * 10.0; } }
        internal double DamagedPrice { get { return Math.Round(Price * 510.0 / 2050.0); } }
        internal double Work(double pump) { return Math.Round(pump * Math.Sqrt(Volume / TankModel.CanisterVolume)); }
    }

    /// <summary>
    /// The cooling sleeve's figures, and the sums for the cold flood. The heat itself is Ad Aspera's (JacketModel): the
    /// sleeve only says what is on which tank.
    /// </summary>
    internal static class SleeveModel
    {
        /// <summary>W/K through a sound jacket on the stock canister: 79 W at 180 K in a 293 K room. By surface for the rest.</summary>
        internal const double CanisterConductance = 0.7;
        /// <summary>Watts of cooling the head gives at most, the same for every size. Placeholder.</summary>
        internal const double HeadWatts = 500.0;
        internal const double Chill = 180.0, Deep = 130.0;      // the two set points, K; Chill unless told otherwise
        /// <summary>
        /// The rated draw: 500 W of cooling at 180 K from a 293 K room, by Ad Aspera's heat-pump rule. What it is really
        /// charged is worked out each second, and is more than this when it is pulling down towards 130 K.
        /// </summary>
        internal const double RatedWatts = 782.0;
        internal const double JacketMass = 5.0, JacketPrice = 100.0;

        internal static readonly SleeveSize[] Sizes =
        {
            new SleeveSize("1x1", 1, 1, 0.787, "a 1x1 canister of the ordinary kind", "PowerA,0,0"),
            new SleeveSize("1x2", 1, 2, 1.75, "a 1x2 canister", "PowerA,0,-8"),
            new SleeveSize("1x3", 1, 3, 2.5, "a 1x3 long tank", "PowerA,0,0"),
            new SleeveSize("2x2", 2, 2, 3.9, "a 2x2 standing tank", "PowerA,-8,-8"),
        };

        internal static double Conductance(double volume)
        {
            return CanisterConductance * Math.Pow(volume / TankModel.CanisterVolume, 2.0 / 3.0);
        }

        /// <summary>Two parts of this footprint lie along each other: turned the same way, or half round. A square one always does.</summary>
        internal static bool Along(int w, int h, double turnA, double turnB)
        {
            if (w == h) return true;
            double d = Math.Abs(turnA - turnB) % 180.0;
            return d < 10.0 || d > 170.0;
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
