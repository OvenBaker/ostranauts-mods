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

        /// <summary>Acid that uses up the whole life of one unit of a jet's strength, kg. An S-Lift is 1. On trial: every gas jet, stock or ours, hot or cold.</summary>
        internal const double KgPerStrength = 25.0;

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

        /// <summary>The part of a jet's life this much acid through it uses up.</summary>
        internal static double Wear(double kg, double strength) { return kg > 0.0 && strength > 0.0 ? kg / (KgPerStrength * strength) : 0.0; }

        // ---------------------------------------------------------------- what the player reads

        internal static bool Clean(double share) { return !(share >= Least); }
        internal static string Percent(double share) { return (share * 100.0).ToString("0.00") + "%"; }

        /// <summary>wears: whether it does the jets any harm (the setting AcidWear).</summary>
        internal static string Outside(double share, bool wears) { return Clean(share) ? "none outside" : Percent(share) + (wears ? ": WEARS THE JETS. Climb above it, or clean the gas" : ""); }
        internal static string Inside(double share, bool wears) { return Clean(share) ? "none" : Percent(share) + (wears ? ": WEARS THE JETS. Clean the gas, or vent it" : ""); }

        internal const string First = "Sulphuric acid in the jet gas is eating the jets. Clean the gas with a gas extractor, or vent the tank and refill it.";
        /// <summary>called: the one jet's name; many: how many there are, when more than one.</summary>
        internal static string Half(string called, int many) { return "Acid in the jet gas has worn " + (many > 1 ? many + " jets to half their life. Restore them, and burn clean gas." : called + " to half its life. Restore it, and burn clean gas."); }
        internal static string Broken(string called, int many) { return "Acid in the jet gas has broken " + (many > 1 ? many + " jets. Repair them, and burn clean gas." : called + ". Repair it, and burn clean gas."); }
    }
}
