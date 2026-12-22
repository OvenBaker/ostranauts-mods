using System;
using System.Collections.Generic;

namespace AdAspera
{
    /// <summary>
    /// The arithmetic of a gas vessel in an insulating jacket with a small heat pump on it, apart from the game, so it
    /// can be tested without it. The vessel's bare surface (convection with the air, radiation to the walls) is replaced
    /// by one conductance; the heat pump takes heat out of the vessel's outer body and gives it, with the electricity it
    /// used, to what is around it, by the rule the coolers follow.
    /// </summary>
    public static class JacketModel
    {
        /// <summary>The plates run this far beyond the two sides, and the lift counts as at least MinLift: the coolers' figures.</summary>
        public const double PlateDrop = 10.0, MinLift = 20.0, MostCop = 12.0;

        /// <summary>Joules moved for each joule of electricity, between two plate temperatures: the coolers' rule.</summary>
        public static double Cop(double share, double cold, double hot)
        {
            return Math.Min(MostCop, share * cold / Math.Max(MinLift, hot - cold));
        }

        /// <summary>The same for a head holding a vessel at outer in surroundings at around.</summary>
        public static double HeadCop(double share, double outer, double around)
        {
            return Cop(share, Math.Max(1.0, outer - PlateDrop), around + PlateDrop);
        }

        /// <summary>
        /// The temperature a station fill leaves a vessel at: the set point if its head is running, the station doing the
        /// chilling; otherwise its own, warmed to the room's (reference) if it is colder.
        /// </summary>
        public static double FillTemperature(bool running, double setPoint, double now, double reference)
        {
            return running ? setPoint : Math.Max(now, reference);
        }

        /// <summary>
        /// Whether a station is really putting gas into this vessel, from its pending changes in moles. The game's kiosk adds
        /// nothing at all, or a slider's rounding, to the first vessel of every row, bought or not; that conditions no gas.
        /// The least is about 5 grams, half the smallest amount the kiosk shows.
        /// </summary>
        public static bool Delivered(IEnumerable<double> pending)
        {
            foreach (double mols in pending) if (Math.Abs(mols) > 0.2) return true;
            return false;
        }

        public struct Result
        {
            /// <summary>Joules into the vessel through the jacket (from what is around it), out of it by the head, and electricity used.</summary>
            public double Leak, Cooled, Electric;
            /// <summary>The outer body's temperature afterwards.</summary>
            public double Outer;
        }

        /// <summary>
        /// One step of dt seconds. outer and capacity: the vessel's outer body. around and aroundCapacity: the air, the
        /// structure or the hull it stands in (infinity for something too big to notice). head: watts of cooling the
        /// head can give, 0 when it is not running.
        /// </summary>
        public static Result Step(double outer, double capacity, double around, double aroundCapacity, double conductance, double head, double setPoint, double share, double dt)
        {
            Result r = new Result { Outer = outer };
            if (!(capacity > 0.0) || !(around > 0.0) || !(dt > 0.0)) return r;
            double both = double.IsInfinity(aroundCapacity) ? capacity : capacity * aroundCapacity / (capacity + aroundCapacity);
            if (both > 0.0 && conductance > 0.0) r.Leak = (around - outer) * both * (1.0 - Math.Exp(-conductance * dt / both));
            r.Outer += r.Leak / capacity;
            if (head > 0.0 && r.Outer > setPoint)
            {
                r.Cooled = Math.Min(head * dt, (r.Outer - setPoint) * capacity);
                r.Electric = r.Cooled / HeadCop(share, r.Outer, around);
                r.Outer -= r.Cooled / capacity;
            }
            return r;
        }
    }
}
