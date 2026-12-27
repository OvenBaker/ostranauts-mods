using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The atmosphere scoop: the pure sums and rules, and its figures. A duct through the deck to a 4 m2 mouth on the
    /// hull's underside, with a compressor that bottles a share of the air crossing the mouth and is cooled by the rest
    /// of it. No game types here, so tools/torch-tests.sh checks all of it; Game/ScoopParts.cs makes the part and
    /// Game/Scoops.cs runs it.
    ///
    /// The rule (one, simple): the catch is a share of the mass of air crossing the mouth, and the share is set by the
    /// temperature of the air reaching the coolers, ram heating included, on a straight line through the two levels the
    /// workshop worked out (3.9% at 226 K, the 80 kPa level on Venus; 3.1% at 336 K, Long Beach). So the catch follows the
    /// air's density and the ship's airspeed, and colder air cools better. At those two levels it comes to about 283 and
    /// 274 kg for every kilometre flown, the 275 to 290 the workshop recommended.
    /// </summary>
    internal static class ScoopModel
    {
        /// <summary>The mouth, m2 (the author's figure).</summary>
        internal const double Mouth = 4.0;

        // The share bottled: a straight line through the workshop's two worked levels (vault, "Gas you did not buy",
        // Arithmetic), by the temperature of the cooling air. Kept within these bounds whatever the air.
        internal const double ColdK = 226.0, ColdShare = 0.039, WarmK = 336.0, WarmShare = 0.031;
        internal const double LeastShare = 0.005, MostShare = 0.05;

        /// <summary>The mouth shuts when the ram-heated air passes this (Ad Aspera's ceiling for a cooler's radiator), K.</summary>
        internal const double HotK = 450.0;
        /// <summary>And opens again below this, K: a little below, so it does not chatter at the edge. Placeholder.</summary>
        internal const double ReopenK = 440.0;
        /// <summary>Below this airspeed nothing comes in, m/s: docked, held to a station, or hovering.</summary>
        internal const double LeastSpeed = 1.0;
        /// <summary>The bottled gas leaves the last cooler at about room temperature, K. Placeholder.</summary>
        internal const double DeliveredK = 293.0;

        /// <summary>
        /// Gases the scoop leaves out: smoke, which goes overboard with the cooling air. It keeps the air's sulphuric acid
        /// (the author, 27 December 2026), and burnt as jet gas that wears the jets (AcidModel).
        /// </summary>
        internal static readonly string[] Left = { "Smoke" };

        // The draw. The physics wants 15 to 18 MW; in the game it draws 5,500 W, the author's figure for a big machine
        // running a long train of compressors and coolers (the stock CO2 AtmoScrubber draws 3,960 W, the air pump 273.6 W,
        // 540 W on turbo), and the megawatts stay inside the machine. It draws that only in a second in which it bottled
        // something; otherwise a trickle, as Ad Aspera idles a pump.
        internal const double Watts = 5500.0, IdleWatts = 10.0;

        // Figures. The price and the draw are the author's (25 December 2026: "it's specialist equipment. I'd go to about
        // 80k"); the mass a placeholder for "a big, heavy piece of equipment", about 60 kg a tile over its twenty tiles.
        // Work stays the stock Kang intake's by floor area (500 work for four tiles, so five times that for twenty) and
        // toughness twice the Kang's: neither follows mass or price anywhere in the mod.
        internal static readonly PartFigures Part = new PartFigures("Scoop", "Atmosphere Scoop", 1200, 80000, 2500, 1500, 10,
            "price and power the author's; mass a placeholder for a big, heavy machine; work the stock Kang's by floor area (x5), toughness twice the Kang's");

        internal const int W = 4, H = 5, PackedH = 3;

        /// <summary>The share of the passing air bottled, by the temperature of the air reaching the coolers.</summary>
        internal static double Share(double coolerK)
        {
            if (double.IsNaN(coolerK)) return 0.0;
            double s = ColdShare + (coolerK - ColdK) * (WarmShare - ColdShare) / (WarmK - ColdK);
            return Math.Max(LeastShare, Math.Min(MostShare, s));
        }

        /// <summary>Whether the mouth is shut by overspeed now, given whether it was: shut above HotK, open again below ReopenK.</summary>
        internal static bool Hot(double drivingK, bool was)
        {
            return was ? !(drivingK < ReopenK) : drivingK > HotK;
        }

        /// <summary>The air outside, as Ad Aspera gives it: each gas's own pressure (kPa), its temperature, the temperature it presents when rammed, and the airspeed.</summary>
        internal sealed class Air
        {
            internal readonly Dictionary<string, double> Kpa = new Dictionary<string, double>(StringComparer.Ordinal);
            internal double TempK, DrivingK, Speed;
            internal Air With(string gas, double kpa) { Kpa[gas] = kpa; return this; }
            internal double Pressure { get { double p = 0.0; foreach (double v in Kpa.Values) p += Math.Max(0.0, v); return p; } }
            /// <summary>kg/m3, as the game sums it (GasContainer.GetGasDensity).</summary>
            internal double Density
            {
                get
                {
                    if (!(TempK > 0.0)) return 0.0;
                    double d = 0.0;
                    foreach (KeyValuePair<string, double> g in Kpa) d += Math.Max(0.0, g.Value) * Molar(g.Key) / (FittingModel.R * TempK);
                    return d;
                }
            }
        }

        /// <summary>kg per mol, as the game's GasContainer.GetGasMass.</summary>
        internal static double Molar(string gas)
        {
            switch (gas)
            {
                case "H2": return 0.0020159;
                case "He2": return 0.008005204;
                case "CH4": return 0.016043;
                case "NH3": return 0.017031;
                case "H2O": return 0.0180153;
                case "N2": return 0.0280134;
                case "O2": return 0.0319988;
                case "CO2": return 0.04401;
                case "H2SO4": return 0.0980785;
                case "CO": return 0.02801;
                case "Smoke": return 0.0980785;
                default: return 0.0;
            }
        }

        /// <summary>Why a scoop takes nothing in, before the vessel on its outlet is looked at.</summary>
        internal enum Stop { None, NoAir, NoAirspeed, HotAir }

        /// <summary>How much of what it would bottle from this air is acid, by weight.</summary>
        internal static double Acid(Air air)
        {
            if (air == null) return 0.0;
            Dictionary<string, double> kept = new Dictionary<string, double>(air.Kpa, StringComparer.Ordinal);
            foreach (string gas in Left) kept.Remove(gas);
            return AcidModel.Share(kept);
        }

        /// <summary>What crosses the mouth and what is kept, each second.</summary>
        internal sealed class Catch
        {
            internal Stop Why;
            internal bool Hot;                  // the overspeed has the mouth shut
            internal double Share;              // of the passing air, bottled
            internal double Crossing;           // kg/s through the mouth
            internal double Kg;                 // kg/s bottled
            internal readonly Dictionary<string, double> Mols = new Dictionary<string, double>(StringComparer.Ordinal);       // mol/s of each gas bottled
            internal double TotalMols { get { double n = 0.0; foreach (double m in Mols.Values) n += m; return n; } }
        }

        /// <summary>What the scoop takes in each second from this air, with the mouth open and power on. wasHot: the overspeed had it shut a moment ago.</summary>
        internal static Catch Take(Air air, bool wasHot)
        {
            Catch c = new Catch();
            if (air == null || !(air.Pressure > 0.0) || !(air.TempK > 0.0)) { c.Why = Stop.NoAir; return c; }
            double driving = Math.Max(air.TempK, double.IsNaN(air.DrivingK) ? air.TempK : air.DrivingK);
            c.Hot = Hot(driving, wasHot);
            if (c.Hot) { c.Why = Stop.HotAir; return c; }
            if (!(air.Speed >= LeastSpeed)) { c.Why = Stop.NoAirspeed; return c; }
            c.Share = Share(driving);
            double sweep = Mouth * air.Speed / (FittingModel.R * air.TempK);     // mol/s of gas crossing for each kPa of it
            foreach (KeyValuePair<string, double> g in air.Kpa)
            {
                if (!(g.Value > 0.0)) continue;
                double crossing = g.Value * sweep;
                c.Crossing += crossing * Molar(g.Key);
                if (Array.IndexOf(Left, g.Key) >= 0) continue;
                double kept = crossing * c.Share;
                c.Mols[g.Key] = kept;
                c.Kg += kept * Molar(g.Key);
            }
            return c;
        }

        /// <summary>Moles a vessel still takes before it reaches its rating, at its present temperature.</summary>
        internal static double Room(FittingModel.Vessel v)
        {
            if (v == null || !(v.Volume > 0.0) || !(v.Rating > 0.0)) return 0.0;
            return Math.Max(0.0, v.Rating * v.Volume / (FittingModel.R * Math.Max(1.0, v.Temp)) - v.Total);
        }

        /// <summary>
        /// The moles of each gas that go into the vessel over this many seconds: the catch, cut off at the vessel's rating.
        /// Nothing goes past it; what is left over goes out with the cooling air.
        /// </summary>
        internal static Dictionary<string, double> Deliver(Catch c, double seconds, FittingModel.Vessel into)
        {
            Dictionary<string, double> give = new Dictionary<string, double>(StringComparer.Ordinal);
            if (c == null || c.Why != Stop.None || !(seconds > 0.0) || into == null) return give;
            double want = c.TotalMols * seconds, room = Room(into);
            if (!(want > 0.0) || !(room > 0.0)) return give;
            double part = Math.Min(1.0, room / want);
            foreach (KeyValuePair<string, double> g in c.Mols) if (g.Value > 0.0) give[g.Key] = g.Value * seconds * part;
            return give;
        }

        /// <summary>kg of these moles.</summary>
        internal static double Kg(Dictionary<string, double> mols)
        {
            double kg = 0.0;
            if (mols != null) foreach (KeyValuePair<string, double> g in mols) kg += g.Value * Molar(g.Key);
            return kg;
        }

        /// <summary>kg bottled for every kilometre flown in this air (0 when nothing is).</summary>
        internal static double PerKm(Air air)
        {
            Catch c = Take(air, false);
            return c.Why == Stop.None && air.Speed > 0.0 ? c.Kg / air.Speed * 1000.0 : 0.0;
        }
    }
}
