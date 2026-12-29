using System;
using System.Text.RegularExpressions;

namespace Torchship
{
    /// <summary>
    /// How a part's short name reads inside a sentence. The game puts "the" before a thing's name and makes its first letter small,
    /// whatever it is: "the valadares Ring Reactor", "the ring Section". A maker's or a model's name keeps its capital, and with it the
    /// rest of the name as it is written; any other part is written small throughout: "the ring section".
    /// </summary>
    internal static class SpokenNames
    {
        /// <summary>Makers and models that stand in our parts' short names. Add a new one here; the equipment tests list every name as it is spoken.</summary>
        private static readonly string[] Proper = { RingName.Maker, RailName.Part, "Osei-Brandt", "Halcyon-Reyes", "Bellandi", "Obuya", "Tsukuyo", "Kang", "Miura", "Zhuangzi", "Polaris", "Minsheng" };
        private static readonly Regex Capital = new Regex(@"\b[A-Z](?=[a-z])", RegexOptions.CultureInvariant);

        internal static bool IsProper(string name)
        {
            foreach (string p in Proper) if (Regex.IsMatch(name, @"\b" + Regex.Escape(p) + @"\b", RegexOptions.CultureInvariant)) return true;
            return false;
        }

        internal static string Of(string name) { return string.IsNullOrEmpty(name) || IsProper(name) ? name : Capital.Replace(name, m => m.Value.ToLowerInvariant()); }
    }
}
