using System;
using System.Collections.Generic;

namespace AdAspera
{
    /// <summary>
    /// The refuel kiosk's gas, apart from the game: what a vessel takes, and how a fill leaves it. No vessel ever holds
    /// less after Accept than it did before.
    /// </summary>
    internal static class StationModel
    {
        /// <summary>
        /// The kilograms the kiosk's loops give a vessel: its room or what is left of the purchase, whichever is less. In
        /// place of a bare minimum, which for a vessel over its rating is less than nothing: the game took that gas out,
        /// bought or not, and gave it to the next vessel in the row or to nobody.
        /// </summary>
        internal static float Takes(float room, float left)
        {
            return left >= 0f && room < 0f ? 0f : Math.Min(room, left);
        }

        /// <summary>
        /// Whether a station is really putting gas into this vessel, from its pending changes in moles. The game's kiosk adds
        /// nothing at all, or a slider's rounding, to the first vessel of every row, bought or not; that conditions no gas.
        /// The least is about 5 grams, half the smallest amount the kiosk shows.
        /// </summary>
        internal static bool Delivered(IEnumerable<double> pending)
        {
            foreach (double mols in pending) if (mols > 0.2) return true;
            return false;
        }

        /// <summary>
        /// How a vessel that was given gas is left. It is warmed to the room's temperature (reference) if it is colder, unless
        /// it is filled cold, but no further than what it already held allows at its rating; and it keeps no more than its
        /// rating at that temperature (at), or what it already held if that is more. before and now: moles in it before the
        /// fill and after; full: moles times kelvin at its rating. keep: the share of its gas it keeps.
        /// </summary>
        internal static void Settle(double before, double now, double temp, double reference, double full, bool cold, out double at, out double keep)
        {
            at = temp;
            if (temp < reference && !cold) at = before > 0.0 ? Math.Min(reference, Math.Max(temp, full / before)) : reference;
            double most = Math.Max(full / at, before);
            keep = now > most ? most / now : 1.0;
        }
    }
}
