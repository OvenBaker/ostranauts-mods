using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// Sulphuric acid in the gas a ship's jets burn: how much of a gas is acid, what burning it does to a jet, and what the
    /// player is told. No game types here, so tools/torch-tests.sh checks all of it; Game/Acid.cs does it in the game, and
    /// the notes are in docs/ACID.md.
    /// </summary>
    internal static class AcidModel
    {
        /// <summary>The game's name for it.</summary>
        internal const string Gas = "H2SO4";

        /// <summary>Acid that is the life of one unit of strength of an ordinary jet on cold gas, kg. An S-Lift is 1. About 1,000 kg of raw Long Beach air breaks a set of twelve of them (the author, 27 December 2026).</summary>
        internal const double KgPerStrength = 0.65;
        /// <summary>How much faster it goes where the gas is heated, since the acid boils on the heater: in a jet whose own heater is working, and in a gas heater.</summary>
        internal const double Heated = 2.0;
        /// <summary>One jet or heater goes up to this much faster or slower than the ordinary, so that a set does not fail all at once.</summary>
        internal const double Spread = 0.5;
        /// <summary>How much of its life acid has to have brought a part to before the player is warned: 33%, they are not told why (the author, 27 December 2026).</summary>
        internal const double WarnAt = 1.0 / 3.0;
        /// <summary>A ship warns at most this often, s. Crew who restore the jets as they go would have it repeat for ever.</summary>
        internal const double WarnEvery = 3600.0;

        /// <summary>Gas with less acid than this, by weight, is shown and spoken of as clean. It wears the jets all the same.</summary>
        internal const double Least = 0.0001;

        /// <summary>The share of a gas that is acid, by weight. mols: moles of each gas, its name after this many letters; more: moles still to be added or taken, or null.</summary>
        internal static double Share(IDictionary<string, double> mols, IDictionary<string, double> more = null, int letters = 0)
        {
            double acid = 0.0, all = 0.0;
            foreach (KeyValuePair<string, double> g in mols)
            {
                double n = g.Value, change;
                if (more != null && more.TryGetValue(g.Key, out change)) n += change;
                Add(g.Key, n, letters, ref acid, ref all);
            }
            if (more != null) foreach (KeyValuePair<string, double> g in more) if (!mols.ContainsKey(g.Key)) Add(g.Key, g.Value, letters, ref acid, ref all);
            return all > 0.0 ? acid / all : 0.0;
        }

        private static void Add(string name, double n, int letters, ref double acid, ref double all)
        {
            if (!(n > 0.0)) return;
            string gas = letters > 0 ? name.Substring(letters) : name;
            double kg = n * ScoopModel.Molar(gas);
            all += kg;
            if (gas == Gas) acid += kg;
        }

        /// <summary>
        /// How fast acid goes at this part, 1 being the ordinary: from half to one and a half, evenly, 1 over many. It comes from the
        /// part's id, which it keeps through a save, a break and a repair.
        /// </summary>
        internal static double Luck(string id)
        {
            if (string.IsNullOrEmpty(id)) return 1.0;
            ulong h = 14695981039346656037UL;
            unchecked
            {
                foreach (char c in id) h = (h ^ c) * 1099511628211UL;
                h ^= h >> 33; h *= 0xff51afd7ed558ccdUL; h ^= h >> 33; h *= 0xc4ceb9fe1a85ec53UL; h ^= h >> 33;
            }
            return 1.0 - Spread + 2.0 * Spread * ((h >> 11) / 9007199254740992.0);
        }

        /// <summary>The part of its life a kilogram of acid costs. strength: a jet's own; a gas heater's, what it can bring to full heat (Brings).</summary>
        internal static double PerKg(double strength, bool heated, double luck) { return strength > 0.0 ? luck * (heated ? Heated : 1.0) / (KgPerStrength * strength) : 0.0; }

        /// <summary>The strength of jets a gas heater of this rating (kW) can bring to full heat.</summary>
        internal static double Brings(double kw) { return kw / (JetStream.Heat(JetStream.Limit) * JetStream.Rate); }

        /// <summary>A jet or a gas heater in a burn.</summary>
        internal sealed class Part
        {
            internal double Takes;              // the ordinary gas a jet had, kg; a heater's rating, kW
            internal double PerKg;              // of its life, for a kilogram of acid
            internal double Left;               // of its life, 0 to 1; 0 waits for the game to break it
            internal bool Hot;                  // a jet: its gas comes through the ship's gas heaters
            internal double Used;               // of its life, by this burn
            internal bool Broke;
        }

        /// <summary>
        /// What the ship does when a part breaks in the middle of a step. Order: a jet that breaks burns no more, and the rest go on as
        /// they were. Trip: the gas is set beforehand, so the rest take over its share. Course: the player's console ends a plotted course
        /// when the ship has fewer jets than it was plotted for, so the step's wear ends with the first jet.
        /// </summary>
        internal enum Flown { Order, Trip, Course }

        /// <summary>
        /// Puts the acid of one step on the jets and on the heaters the gas came through, part by part as they break, so that one long
        /// step does what many short ones do. need: the kW the stream took. Answers whether a course ends here.
        /// </summary>
        internal static bool Burn(double kg, IList<Part> jets, IList<Part> heaters, double need, Flown how)
        {
            double all = 0.0;
            foreach (Part j in jets) all += j.Takes;
            if (!(kg > 0.0) || !(all > 0.0)) return false;
            if (how == Flown.Course) foreach (Part j in jets) if (j.Takes > 0.0 && !(j.Left > 0.0)) return true;
            for (double left = 1.0; left > 0.0; )
            {
                double firing = 0.0, stream = 0.0, kw = 0.0;
                foreach (Part j in jets) if (j.Left > 0.0) { firing += j.Takes; if (j.Hot) stream += j.Takes; }
                foreach (Part h in heaters) if (h.Left > 0.0) kw += h.Takes;
                if (!(firing > 0.0)) break;
                double each = kg / (how == Flown.Trip ? firing : all), part = left;         // acid for a kilogram of gas, over the whole step; how much of the step this goes on for
                Part first = null;
                Action<Part, double> until = (p, acid) => { double t = acid * p.PerKg > 0.0 ? p.Left / (acid * p.PerKg) : double.MaxValue; if (t <= part) { part = t; first = p; } };
                Action<Part, double> wear = (p, acid) => { double d = Math.Min(p.Left, part * acid * p.PerKg); p.Used += d; p.Left -= d; if (p == first || p.Left < 1e-12) { p.Used += p.Left; p.Left = 0.0; p.Broke = true; } };
                foreach (Action<Part, double> go in new[] { until, wear })
                {
                    foreach (Part j in jets) if (j.Left > 0.0) go(j, j.Takes * each);
                    if (kw > 0.0) foreach (Part h in heaters) if (h.Left > 0.0) go(h, stream * each * h.Takes / kw);
                }
                left = first == null ? 0.0 : left - part;
                if (how != Flown.Course) continue;
                foreach (Part j in jets) if (j.Broke) return true;
                kw = 0.0; bool lost = false;
                foreach (Part h in heaters) if (h.Left > 0.0) kw += h.Takes; else lost |= h.Broke;
                if (lost && kw < need * (1.0 - 1e-9)) return true;                          // counted on heat it no longer has
            }
            return false;
        }

        // ---------------------------------------------------------------- what the player reads

        internal static bool Clean(double share) { return !(share >= Least); }
        internal static string Percent(double share) { return (share * 100.0).ToString("0.00") + "%"; }

        internal static string Outside(double share) { return Clean(share) ? "none outside" : Percent(share); }

        // Nothing here, in a tooltip or in a description says what wears the parts or how to stop it: that is for the player to find out
        // (the author, 27 December 2026). A test goes through every text of the mod for it.

        /// <summary>Whether a burn has brought a part over the line at which the player is warned. One it broke is told as broken.</summary>
        internal static bool Warns(Part p) { double worn = 1.0 - p.Left; return !p.Broke && worn >= WarnAt && worn - p.Used < WarnAt; }
        internal static string Warning(bool jets, bool heaters)
        {
            return "Warning: Abnormal wear rate on " + (jets ? "the RCS thrusters" : "") + (jets && heaters ? " and " : "") + (heaters ? "the gas heaters" : "") + ".";
        }
        /// <summary>called: the one part's name; broke: how many did, just now; left, of: how many work now, of how many fitted.</summary>
        internal static string Broken(string called, int broke, int left, int of, bool heaters)
        {
            string kind = heaters ? "gas heater" : "jet";
            return (broke > 1 ? broke + " " + kind + "s have" : called + " has") + " broken down: " + (left > 0 ? left + " of " + of : "no") + " " + kind + "s left.";
        }
    }
}
