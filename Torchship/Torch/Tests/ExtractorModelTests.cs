// The two extractors' pure model (Torchship/Torch/ExtractorModel.cs): what a step takes, how it is sorted, and when a
// pressure valve cuts or stops it. Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using System.Linq;
using Torchship;

internal static partial class TorchTests
{
    private static ExtractorModel.Outlet Bottle(double kpa, double volume, double ceiling = double.PositiveInfinity)
    {
        return new ExtractorModel.Outlet { Into = new object(), Kpa = kpa, Volume = volume, Ceiling = ceiling };
    }
    private static Dictionary<string, double> Gas(params object[] of)
    {
        Dictionary<string, double> g = new Dictionary<string, double>(StringComparer.Ordinal);
        for (int i = 0; i < of.Length; i += 2) g[(string)of[i]] = Convert.ToDouble(of[i + 1]);
        return g;
    }
    private static int PickOf(string key) { return Array.FindIndex(ExtractorModel.Picks, p => p.Key == key); }

    private static void ExtractorChecks()
    {
        Console.WriteLine("Oxygen extractor: how much it takes");
        double gram = 0.001 / FittingModel.Molar("O2");
        Near("from cabin air, oxygen at 21 kPa, in a big room: 1 g in a second", ExtractorModel.Take(1e6, 21.0, 1.0, false), gram, 1e-6);
        Near("  half of it at half the pressure", ExtractorModel.Take(1e6, 10.5, 1.0, false), gram / 2, 1e-6);
        Near("  4 g/s from 84 kPa up", ExtractorModel.Take(1e6, 84.0, 1.0, false), 4 * gram, 1e-6);
        Near("  and no more from a full bottle", ExtractorModel.Take(1e4, 41400.0, 1.0, false), 4 * gram, 1e-9);
        True("none where there is none, or no time", ExtractorModel.Take(0.0, 0.0, 1.0, false) == 0.0 && ExtractorModel.Take(10.0, 21.0, 0.0, false) == 0.0 && ExtractorModel.Take(10.0, 0.0, 1.0, false) == 0.0);
        Near("the open air outside does not run down: an hour is 3600 seconds' worth", ExtractorModel.Take(5.0, 21.0, 3600.0, true), 3600 * gram, 1e-12);
        foreach (double[] at in new[] { new[] { 40.0, 21.0 }, new[] { 200.0, 900.0 }, new[] { 3.0, 85.0 } })
        {
            // Taken a second at a time, the pressure falling with what is left, against one long step.
            double left = at[0], once = ExtractorModel.Take(at[0], at[1], 1800.0, false);
            for (int i = 0; i < 18000; i++) left -= ExtractorModel.Take(left, at[1] * left / at[0], 0.1, false);
            Near(at[0] + " mol at " + at[1] + " kPa: half an hour in one step takes what 18,000 short steps do", once, at[0] - left, 1e-9);
            double all = ExtractorModel.Take(at[0], at[1], 1e9, false);
            True("  and however long, never more than there is", all <= at[0] && all > at[0] * 0.999999);
        }

        Console.WriteLine("Gas extractor: sorting");
        FittingModel.Vessel air = new FittingModel.Vessel(1.0, 300.0).With("N2", 60.0).With("O2", 30.0).With("CO2", 10.0);
        Dictionary<string, double>[] to = ExtractorModel.Sort(air, PickOf("O2"), PickOf("N2"), 1.0);
        Near("8 mol in a second, whatever is in it", to.Sum(s => ExtractorModel.Sum(s)), 8.0, 1e-12);
        True("  A all the oxygen, B all the nitrogen, waste the rest", to[0].Keys.SequenceEqual(new[] { "O2" }) && to[1].Keys.SequenceEqual(new[] { "N2" }) && to[2].Keys.SequenceEqual(new[] { "CO2" }));
        Near("  in the feed's own proportions", to[0]["O2"] / to[1]["N2"], 0.5, 1e-12);
        to = ExtractorModel.Sort(air, PickOf("O2"), PickOf("O2"), 1.0);
        True("the same gas on both: all of it to A, none to B", Math.Abs(to[0]["O2"] - 2.4) < 1e-12 && to[1].Count == 0 && to[2].Count == 2);
        to = ExtractorModel.Sort(air, PickOf("Off"), PickOf("Off"), 1.0);
        True("both off: all of it to waste", to[0].Count == 0 && to[1].Count == 0 && Math.Abs(ExtractorModel.Sum(to[2]) - 8.0) < 1e-12);
        Near("a long step takes what is there and no more", ExtractorModel.Sort(air, 0, 1, 1e6).Sum(s => ExtractorModel.Sum(s)), 100.0, 1e-12);
        True("an empty feed gives nothing", ExtractorModel.Sort(new FittingModel.Vessel(1.0, 300.0), 0, 1, 10.0).All(s => s.Count == 0) && ExtractorModel.Sort(new FittingModel.Vessel(1.0, 300.0).With("N2", 0.0), 0, 1, 10.0).All(s => s.Count == 0));
        True("a new one gives A oxygen, B nitrogen; the menu goes nitrogen, oxygen, carbon dioxide, methane, ammonia, off, and round",
            ExtractorModel.Picks[ExtractorModel.First[0]].Key == "O2" && ExtractorModel.Picks[ExtractorModel.First[1]].Key == "N2"
            && string.Join(" ", ExtractorModel.Picks.Select(p => p.Key).ToArray()) == "N2 O2 CO2 CH4 NH3 Off" && ExtractorModel.Next(5) == 0 && Enumerable.Range(0, 5).All(i => ExtractorModel.Next(i) == i + 1));

        Console.WriteLine("Both: the pressure valve");
        Dictionary<string, double>[] some = { Gas("O2", 2.0), Gas("N2", 5.0), Gas("CO2", 1.0) };
        ExtractorModel.Step free = ExtractorModel.Deliver(some, new[] { Bottle(1e6, 1.0), Bottle(0, 1.0), Bottle(0, 1.0) }, 300.0);
        True("no valve: all of it goes, into a vessel at any pressure", free.Stopped < 0 && !free.Valve && Math.Abs(free.Mols - 8.0) < 1e-12);
        foreach (int full in new[] { 0, 1, 2 })
        {
            ExtractorModel.Outlet[] outs = Enumerable.Range(0, 3).Select(i => Bottle(i == full ? 1000.0 : 0.0, 10.0, 1000.0)).ToArray();
            ExtractorModel.Step s = ExtractorModel.Deliver(some, outs, 300.0);
            True("a valve, " + ExtractorModel.Outlets[full] + " at its setting: nothing moves at all, and that outlet is named", s.Out == null && s.Mols == 0.0 && s.Valve && s.Stopped == full);
        }
        ExtractorModel.Step near = ExtractorModel.Deliver(some, new[] { Bottle(0, 10.0, 1000.0), Bottle(999.0, 10.0, 1000.0), Bottle(0, 10.0, 1000.0) }, 300.0);
        double share = near.Mols / 8.0, up = near.Out[1]["N2"] * FittingModel.R * 300.0 * 1.4 / 10.0;
        True("near its setting the whole step is cut by one share, so the products stay in proportion", share > 0.0 && share < 1.0 && Math.Abs(near.Out[0]["O2"] / 2.0 - share) < 1e-12 && Math.Abs(near.Out[2]["CO2"] - share) < 1e-12);
        Near("  and lands on the setting, with the gas pressed in still hot", 999.0 + up, 1000.0, 1e-9);
        ExtractorModel.Outlet same = Bottle(999.0, 10.0, 1000.0);
        ExtractorModel.Step both = ExtractorModel.Deliver(some, new[] { same, same, Bottle(0, 10.0, 1000.0) }, 300.0);
        Near("two outlets leading to one vessel count together", 999.0 + (both.Out[0]["O2"] + both.Out[1]["N2"]) * FittingModel.R * 300.0 * 1.4 / 10.0, 1000.0, 1e-9);
        True("an outlet with no gas to give does not stop it, however full its vessel, nor does one leading nowhere",
            ExtractorModel.Deliver(new[] { Gas("O2", 2.0), Gas(), Gas("CO2", 1.0) }, new[] { Bottle(0, 1.0, 1000.0), Bottle(9999.0, 1.0, 1000.0), Bottle(0, 1.0, 1000.0) }, 300.0).Mols == 3.0
            && ExtractorModel.Deliver(new[] { Gas("O2", 2.0), Gas(), Gas("CO2", 1.0) }, new[] { Bottle(0, 1.0), null, Bottle(0, 1.0) }, 300.0).Mols == 3.0);
        ExtractorModel.Step nowhere = ExtractorModel.Deliver(some, new[] { Bottle(0, 1.0), Bottle(0, 1.0), null }, 300.0);
        True("an outlet with gas and nothing to put it into: nothing moves, and it is not the valve", nowhere.Out == null && nowhere.Stopped == 2 && !nowhere.Valve);

        Console.WriteLine("Both: moles in are moles out, for any mixture, rate, step and setting");
        Random rnd = new Random(20);
        string[] gases = { "N2", "O2", "CO2", "CH4", "NH3", "H2O", "CO", "He2", "H2", "H2SO4", "Smoke" };
        double worst = 0.0, over = 0.0; int stopped = 0, cut = 0, whole = 0; bool pure = true, never = true, onePart = true;
        for (int run = 0; run < 20000; run++)
        {
            FittingModel.Vessel feed = new FittingModel.Vessel(0.5 + rnd.NextDouble() * 20.0, 150.0 + rnd.NextDouble() * 400.0);
            foreach (string g in gases) if (rnd.Next(3) > 0) feed.Mols[g] = Math.Pow(10.0, rnd.NextDouble() * 8.0 - 4.0);
            int a = rnd.Next(6), b = rnd.Next(6);
            double seconds = Math.Pow(10.0, rnd.NextDouble() * 6.0 - 2.0);
            Dictionary<string, double>[] streams = ExtractorModel.Sort(feed, a, b, seconds);
            double took = streams.Sum(s => ExtractorModel.Sum(s));
            worst = Math.Max(worst, feed.Total > ExtractorModel.Trace ? Math.Abs(took / Math.Min(feed.Total, 8.0 * seconds) - 1.0) : 0.0);
            foreach (string g in gases)
            {
                double each = streams.Sum(s => { double m; return s.TryGetValue(g, out m) ? m : 0.0; });
                if (each > feed.Of(g) * (1.0 + 1e-12)) never = false;
                int in0 = streams.Count(s => s.ContainsKey(g));
                if (in0 > 1) pure = false;
            }
            if (streams[0].Keys.Any(k => k != ExtractorModel.Picks[a].Key) || streams[1].Keys.Any(k => k != ExtractorModel.Picks[b].Key)) pure = false;
            bool valve = rnd.Next(2) == 0;
            double setting = valve ? FittingModel.Stops[rnd.Next(FittingModel.Stops.Length)].Setting(41400.0) : double.PositiveInfinity;
            ExtractorModel.Outlet[] outs = Enumerable.Range(0, 3).Select(i => Bottle(Math.Pow(10.0, rnd.NextDouble() * 5.0), 0.1 + rnd.NextDouble() * 13.0, setting)).ToArray();
            ExtractorModel.Step step = ExtractorModel.Deliver(streams, outs, feed.Temp);
            if (step.Out == null) { stopped++; if (!valve) never = false; continue; }
            double part = took > 0.0 ? step.Mols / took : 1.0;
            if (part < 1.0 - 1e-12) { cut++; if (!valve) never = false; } else whole++;
            for (int i = 0; i < 3; i++)
            {
                foreach (KeyValuePair<string, double> g in step.Out[i]) if (Math.Abs(g.Value - streams[i][g.Key] * part) > 1e-9 * streams[i][g.Key] + 1e-15) onePart = false;
                double mine = ExtractorModel.Sum(step.Out[i]);
                if (valve && mine > ExtractorModel.Trace) over = Math.Max(over, (outs[i].Kpa + mine * FittingModel.R * feed.Temp / outs[i].Volume) / setting);
            }
        }
        True("20,000 of them (" + whole + " whole, " + cut + " cut by the valve, " + stopped + " stopped by it): what comes out is what was taken, to one part in 10^12", worst < 1e-12 && whole > 1000 && cut > 500 && stopped > 500);
        True("  no gas more than the feed had of it, each in one stream alone, and the products pure", never && pure);
        True("  a cut step is one share of every gas", onePart);
        True("  and with a valve no outlet's vessel is taken past the setting", over <= 1.0 + 1e-9);
    }
}
