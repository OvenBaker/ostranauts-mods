// The heat of whole ships against the author's balance sheet, whose sums (run, ship and the figures "heat adds up") are written
// in another language by another hand. The answers were worked out there and written down here. Part of TorchTests.
using System;
using System.Collections.Generic;
using System.Globalization;
using Torchship;

internal static partial class TorchTests
{
    // Jets: S-Lift, Washburne, CL-03, Chimera, Jiko, Saetta N, Saetta S, Serenade, Nue, Nue Pro, Shire, Cob | heaters: barrel, module, kiln, Orochi, Compressore
    // | peroxide intakes | the Serenades' mode, Stock or Performance, and + with power, - without
    // | push, factor of the stream, kW from the ship's heaters, kW from the jets' own, kW into the rooms, kg/s of peroxide, kg/s of gas
    private static readonly string[] Rigs =
    {
        "4 4 2 0 0 1 0 0 2 0 1 3 | 0 1 0 0 0 | 0 | P+ | 33.4207006 1.132572793 900 1993.697029 13.32529132 0 20.2748",
        "0 3 0 0 0 0 0 2 0 0 0 0 | 0 0 0 0 1 | 0 | S+ | 9.3 1.235278778 350 1022.61124 5.124617092 0 5.46",
        "0 0 0 0 0 0 0 0 0 2 2 0 | 2 0 0 0 0 | 0 | S+ | 19.29023551 1.235278778 1400 2474.027774 17.41038278 0 8.736",
        "2 0 0 0 0 1 0 4 0 0 0 0 | 0 0 3 0 3 | 0 | P- | 9.6 1 0 0 0 0 6.9888",
        "1 3 0 0 0 3 0 2 0 0 1 1 | 1 0 0 0 3 | 0 | P+ | 27.05682773 1.249589396 1750 2842.237872 24.82232157 0 14.2324",
        "4 4 0 0 0 0 0 4 0 4 0 1 | 2 2 0 0 0 | 0 | S+ | 33.95506574 1.431466136 3200 2697.717687 28.54438725 0 17.29",
        "0 0 1 0 1 0 0 2 0 0 0 0 | 0 0 2 2 3 | 0 | P+ | 9.1875 1.75 1830.14832 0 7.535740487 0 4.186",
        "1 0 1 0 2 0 3 3 0 0 1 1 | 0 0 0 0 0 | 0 | P- | 20.7375 1 0 0 0 0 14.7784",
        "0 0 0 0 0 4 2 1 0 1 1 0 | 0 0 0 3 1 | 0 | S+ | 30.08254191 1.386598551 3500 3624.08929 30.48357246 0 12.4488",
        "0 0 1 0 0 0 0 1 3 0 0 0 | 2 0 0 0 0 | 1 | P+ | 12.86352454 1.779337423 1143.8427 0 5.7192135 2.548 3.094",
        "2 0 0 0 0 1 0 0 1 0 0 0 | 2 0 2 0 0 | 0 | S+ | 7.425 1.75 1418.364948 0 5.383876948 0 3.7128",
        "4 0 0 1 2 0 0 0 0 2 0 0 | 3 1 0 3 2 | 3 | P+ | 15.2275 1.8 0 228.075302 2.28075302 3.64 3.822",
        "0 0 2 3 1 0 1 0 0 2 0 0 | 0 0 0 0 0 | 0 | S+ | 17.6275 1 0 1856.851848 12.95801579 0 9.3548",
        "0 2 2 0 0 0 1 2 0 1 1 0 | 0 3 0 0 2 | 3 | P+ | 26.41999903 1.799534793 45.753708 0 0.22876854 7.644 4.8048",
        "3 0 0 3 0 1 0 0 2 0 0 2 | 0 0 0 0 2 | 0 | S+ | 19.51484336 1.178798402 700 1856.851848 16.45801579 0 10.8108",
        "0 4 0 1 0 2 0 0 1 4 1 4 | 0 1 0 3 0 | 0 | P+ | 43.36830124 1.34995357 4050 3793.911929 39.868883 0 21.4396",
        "0 0 2 3 2 1 0 0 2 0 1 4 | 0 0 0 0 0 | 3 | P+ | 39.01003636 1.516392929 0 2224.60687 13.29662457 7.644 10.8108",
        "4 0 1 4 0 0 0 0 1 2 0 2 | 0 0 0 0 0 | 1 | S- | 22.86663524 1.407124728 0 0 0 2.548 11.102",
        "1 4 0 0 0 0 0 4 3 2 2 0 | 1 0 0 0 1 | 0 | P+ | 41.96680388 1.100166107 1050 6187.078654 47.79957798 0 21.476",
        "0 0 0 3 0 2 0 0 0 0 0 0 | 0 0 0 3 3 | 0 | S+ | 10.6625 1.75 1464.118656 684.225906 14.16285234 0 5.0596",
        "0 0 4 0 0 3 2 0 0 1 0 2 | 0 0 0 0 3 | 0 | S+ | 28.31133475 1.167944379 1050 2119.644509 13.36787244 0 14.56",
        "0 0 0 4 0 0 4 0 4 0 1 0 | 0 0 0 0 0 | 0 | S+ | 30.785 1 0 4760.104862 26.31294638 0 15.9432",
        "4 2 1 0 0 0 2 0 1 0 2 0 | 0 2 3 1 3 | 1 | P+ | 33.03934776 1.762908595 4666.878216 0 18.83863173 2.548 13.7956",
        "0 0 1 0 0 0 0 0 2 4 2 0 | 0 0 0 0 3 | 0 | P+ | 30.40271588 1.123813521 1050 4137.798974 25.64300998 0 14.378",
        "0 0 0 0 0 0 4 0 0 1 0 0 | 0 0 0 1 0 | 0 | S- | 8.05 1 0 0 0 0 5.7512",
        "2 0 0 0 0 0 0 1 0 0 1 0 | 1 3 0 0 0 | 0 | S+ | 12.5 1.75 2745.22248 0 13.7261124 0 5.824",
        "0 3 2 4 0 0 2 4 0 0 2 1 | 0 3 1 0 3 | 2 | S+ | 50.06488027 1.737074442 5450 1094.277267 34.08353308 5.096 18.8916",
        "0 4 2 3 0 0 0 0 0 3 1 4 | 2 0 0 0 0 | 0 | P+ | 37.85330504 1.180862077 1400 2753.125393 24.03876405 0 21.294",
        "1 0 3 0 0 1 4 0 0 0 2 0 | 0 2 1 0 0 | 0 | S+ | 36.49224646 1.388554258 3500 3345.843883 25.65128481 0 16.926",
        "4 0 3 0 0 0 3 0 1 0 2 0 | 0 0 3 3 3 | 0 | P+ | 37.3375 1.75 7000.317324 0 28.47548434 0 17.8724",
        "0 1 0 0 2 1 1 0 0 4 0 1 | 0 0 0 1 0 | 2 | S+ | 24.7990837 1.605088985 1050 992.2602791 10.27169985 5.096 5.4236",
        "0 4 0 3 0 0 4 0 2 0 0 0 | 0 1 0 2 2 | 0 | S+ | 26.9125 1.665640764 3700 1285.074458 27.84281176 0 13.9412",
        "0 3 4 3 0 1 4 0 2 2 0 3 | 0 1 0 0 0 | 0 | S- | 36.34 1 0 0 0 0 25.116",
        "0 4 2 0 2 2 0 0 0 0 0 2 | 2 2 0 0 0 | 0 | P+ | 24.34194489 1.630353617 3200 287.1071617 16.94745363 0 13.2496",
        "3 2 0 1 0 0 0 0 0 1 2 0 | 0 0 3 2 3 | 0 | P- | 17.6 1 0 0 0 0 12.922",
        "0 0 2 0 0 1 0 1 0 0 2 0 | 3 0 0 0 0 | 0 | P+ | 24.17520263 1.335047152 2100 2408.857558 21.30326272 0 11.3568",
        "0 0 0 0 0 0 1 2 1 0 1 0 | 3 2 2 3 0 | 0 | P- | 10.6 1 0 0 0 0 7.7168",
        "4 2 0 0 2 4 0 3 0 0 0 0 | 0 3 0 0 3 | 2 | P+ | 29.6272518 1.777306341 2699.468772 0 13.49734386 5.096 9.3912",
        "2 0 0 3 0 0 0 0 0 3 0 3 | 0 1 3 3 0 | 2 | S+ | 25.28009948 1.786039165 1258.22697 684.225906 11.94117229 5.096 6.188",
        "0 3 0 0 0 0 1 0 0 0 2 0 | 1 0 0 0 3 | 0 | S+ | 21.10000123 1.320688246 1750 1982.882516 15.2935123 0 10.9928",
        "0 0 2 0 4 0 0 0 1 0 0 0 | 3 1 0 0 0 | 2 | S+ | 14.275 1.8 0 0 0 4.004 2.548",
        "0 3 0 0 0 0 2 3 3 1 0 0 | 0 0 0 0 0 | 0 | P+ | 25.63 1 0 4404.168744 32.82068206 0 13.2496",
        "0 2 0 0 4 0 0 0 1 0 0 3 | 0 3 3 0 1 | 0 | S+ | 21.5125 1.75 4918.52361 0 19.36027453 0 10.01",
        "0 4 0 0 2 0 3 0 1 0 2 2 | 3 0 3 1 2 | 0 | P+ | 41.60500274 1.714545952 8950 416.9038625 37.56613965 0 19.5104",
        "0 0 0 0 0 3 0 0 0 0 2 2 | 0 2 0 3 0 | 3 | S+ | 30.80289759 1.780514312 3111.252144 0 15.55626072 7.644 4.9504",
        "2 0 3 0 1 2 0 2 2 0 0 3 | 3 0 0 0 1 | 2 | S+ | 34.98866676 1.652186682 2450 679.1665666 15.08921154 5.096 11.4296",
        "0 0 0 2 0 0 2 0 4 0 2 0 | 0 0 2 0 0 | 0 | P+ | 33.92295702 1.357248077 3400 4404.116821 33.19552163 0 15.0696",
        "4 0 3 0 0 2 4 3 0 0 0 2 | 1 0 2 2 0 | 0 | S+ | 41.70802654 1.608721868 6200 1484.227373 30.11795033 0 19.5468",
        "0 0 1 2 0 0 0 2 0 4 0 0 | 2 0 0 0 0 | 2 | P+ | 22.73699271 1.789009658 915.07416 456.150604 9.13687684 5.096 4.55",
        "2 2 0 0 1 3 0 0 0 0 1 3 | 0 0 2 0 3 | 0 | S+ | 30.43301264 1.513282023 4450 1593.680053 21.72914417 0 14.9604",
        "4 0 0 3 0 0 0 3 0 2 0 0 | 0 0 0 3 0 | 0 | P+ | 22.7125 1.700967129 3150 965.754006 24.9570951 0 11.102",
        "2 0 0 1 1 0 1 0 0 0 0 0 | 0 3 0 1 0 | 0 | S+ | 8.2375 1.75 1189.596408 228.075302 8.22873506 0 4.2588",
        "0 0 0 3 0 1 4 2 4 0 0 0 | 0 1 0 0 1 | 0 | P+ | 32.4260022 1.153888291 1250 5203.72182 40.21733195 0 15.106",
        "1 0 0 0 0 2 0 2 0 0 0 4 | 0 0 3 0 1 | 0 | S+ | 23.69053249 1.691504641 5450 276.8814112 19.49370866 0 10.3376",
        "0 0 1 0 0 0 3 2 2 1 0 0 | 0 0 1 3 0 | 1 | S+ | 24.1539299 1.76437188 4026.326304 0 17.73243915 2.548 7.6804",
        "0 0 0 0 0 0 2 0 0 0 1 0 | 1 1 0 3 1 | 1 | S+ | 13.65134609 1.772902089 1921.655736 0 9.60827868 2.548 3.0576",
        "0 0 0 4 0 0 0 1 0 1 0 0 | 0 0 0 0 3 | 0 | P+ | 12.2625 1.605534484 1050 1234.912448 16.953902 0 5.824",
        "0 0 0 0 0 2 0 0 0 0 1 0 | 0 2 0 0 3 | 3 | P+ | 13.86 1.8 0 0 0 5.6056 0",
        "0 1 2 3 0 4 0 0 0 0 0 0 | 3 0 0 0 3 | 0 | P+ | 21.9875 1.75 2928.237312 684.225906 21.48344562 0 11.0292",
        "0 3 0 4 3 2 2 0 3 0 0 2 | 0 0 2 0 0 | 0 | S+ | 38.91576444 1.371437425 3400 3454.86909 31.91842368 0 19.5832",
    };

    private static void RigChecks()
    {
        Console.WriteLine("Whole ships, against the author's balance sheet");
        string[] keys = { "Jiko", "SaettaNeedle", "SaettaSpike", "Serenade", "Nue", "NuePro", "Shire", "PeroxideJet" };
        double worst = 0.0; string where = "";
        foreach (string line in Rigs)
        {
            string[] part = line.Split('|');
            Func<int, double[]> numbers = n => Array.ConvertAll(part[n].Trim().Split(' '), x => double.Parse(x, CultureInfo.InvariantCulture));
            double[] jets = numbers(0), kinds = numbers(1), want = numbers(4);
            bool hard = part[3].Contains("P"), power = part[3].Contains("+");
            List<JetStream.Jet> all = new List<JetStream.Jet>(); List<double> leaks = new List<double>();
            for (int n = 0; n < jets[0]; n++) { all.Add(new JetStream.Jet { Strength = 1, Cold = 1, Gain = 1, Own = 1 }); leaks.Add(0); }
            for (int n = 0; n < jets[1]; n++) { all.Add(new JetStream.Jet { Strength = 1.5, Cold = 0.9, Gain = 1, Own = 1 }); leaks.Add(0); }
            for (int n = 0; n < jets[2]; n++) { all.Add(new JetStream.Jet { Strength = 1.75, Cold = 1.25, Gain = 1, Own = 1 }); leaks.Add(0); }
            // As many Saettas have the gain as can stand beside one of the other kind.
            double needles = jets[5], spikes = jets[6], twoN = Math.Min(needles, 2 * spikes), twoS = Math.Min(spikes, 2 * needles);
            for (int k = 3; k < jets.Length; k++)
                for (int n = 0; n < jets[k]; n++)
                {
                    ElectrojetModel.Head h = k == 3 ? ElectrojetModel.Chimera : Array.Find(ElectrojetModel.Ours, x => x.Key == keys[k - 4]);
                    bool up = hard && h.Hard > 0.0, pair = h.Twin != null && n < (k == 5 ? twoN : twoS);
                    all.Add(new JetStream.Jet { Strength = h.Strength, Cold = 1, Own = !power ? 1 : up ? h.Hard : h.Own, Gain = h.Gain * (pair ? ElectrojetModel.Paired : 1), Takes = h.Takes });
                    leaks.Add(up ? h.HardLeak : h.Leak);
                }
            double kw = 0.0, lost = 0.0;
            for (int k = 0; k < kinds.Length; k++) { kw += kinds[k] * ElectrojetModel.Heaters[k].Kw; lost += kinds[k] * ElectrojetModel.Heaters[k].Kw * ElectrojetModel.Heaters[k].Leak; }
            JetStream s = new JetStream { Jets = all.ToArray(), Kw = power ? kw : 0.0, Gas = 1e4, Peroxide = 1e4, Flow = double.Parse(part[2], CultureInfo.InvariantCulture) * PeroxideModel.IntakeStrength * JetStream.Rate };
            JetStream.Fired f = s.Full();
            double own = 0.0, warms = kw > 0.0 ? f.Common * lost / kw : 0.0;
            for (int i = 0; i < f.Own.Length; i++) { own += f.Own[i]; warms += f.Own[i] * leaks[i]; }
            double[] got = { f.Push / JetStream.Rate, f.Arrives, f.Common, own, warms, f.Peroxide, f.Gas };
            for (int i = 0; i < got.Length; i++) { double by = Math.Abs(got[i] - want[i]) / Math.Max(1.0, Math.Abs(want[i])); if (by > worst || double.IsNaN(by)) { worst = double.IsNaN(by) ? 99 : by; where = "number " + i + " of " + line; } }
        }
        True(Rigs.Length + " ships of any jets, heaters and peroxide intakes: the same push, stream, draws, heat into the rooms and propellant (worst apart by " + worst.ToString("0.0e0") + ")" + (worst < 1e-5 ? "" : ": " + where), worst < 1e-5);
    }
}
