// The item info panel's rows: every text each can show, at its longest, has to fit beside its label (RowBox).
// Run with tools/torch-tests.sh, from the repository: it reads the rows' labels out of the code. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Torchship;

internal static partial class TorchTests
{
    /// <summary>As MathUtils.GetTemperatureString writes it, in the wider of the player's two units.</summary>
    private static string Longest(double kelvin)
    {
        string k = kelvin.ToString("n2") + "K", c = (kelvin - 273.15).ToString("n2") + "C";
        return RowBox.Width(k) > RowBox.Width(c) ? k : c;
    }

    /// <summary>Every row by its label, and all it can say, with figures as long as they can get.</summary>
    private static Dictionary<string, string[]> RowTexts()
    {
        const string no = RowText.Nothing;
        string hot = Longest(99999.0);
        string[] sizes = CoolantModel.Radiators.Select(r => RowText.Size(r.Triangles, Longest(r.Limit))).ToArray();
        string[] picks = ExtractorModel.Picks.Select(p => p.Called).ToArray();
        string[] links = { RowText.None, RowText.NoCooler, RowText.Link(8, 8, false, true), RowText.Link(16, 16, true, true), RowText.Link(16, 16, true, false), RowText.Links(12, 8, 8, false, true), RowText.Links(12, 16, 16, true, true), RowText.Links(12, 16, 16, true, false) };
        string[] limits = { RowText.NoCondenser, RowText.NoRadiator, RowText.PumpOff, RowText.NoSums, RowText.Indoors, RowText.InSun, RowText.InWarmAir, RowText.Blocked, RowText.AtLimit, RowText.TheMost };
        string[] outlets = ExtractorModel.Outlets.Concat(new[] { RowText.Outlet }).ToArray();
        double oxygen = PeroxideModel.Most * PeroxideModel.Burn * PeroxideModel.Oxygen * 3600.0, water = PeroxideModel.Most * PeroxideModel.Burn * PeroxideModel.Water * 3600.0;
        string tank = RowText.Left(PeroxideModel.TankFull, PeroxideModel.Hours(PeroxideModel.TankFull));
        return new Dictionary<string, string[]>
        {
            { "Mouth", new[] { RowText.Shut, RowText.ShutHot, RowText.Open } },
            { "Catch", new[] { no, RowText.MouthShut, RowText.NoPower, RowText.NoAir, RowText.TooHot, RowText.NoAirspeed, RowText.NoVessel, RowText.VesselFull, RowText.Catch(9999.9) } },
            { "Acid", new[] { no, AcidModel.Outside(0.0), AcidModel.Percent(1.0) } },
            { "Airspeed", new[] { RowText.NoAirspeed, RowText.Speed(99999.0) } },
            { "Ram temp", new[] { no, hot } },
            { "Vessel", new[] { RowText.NoneOnOutlet, RowText.Filled(41400.0, 41400.0) } },

            { "Hull radiator", sizes.Concat(new[] { RowText.None }).ToArray() },
            { "Size", sizes },
            { "Stands", new[] { no, CoolantModel.Where(-16.0, -16.0), CoolantModel.Where(16.0, 16.0), CoolantModel.Where(0.0, 0.0) } },
            { "Picked", new[] { RowText.ByHand, RowText.Automatic, RowText.OutOfReach } },
            { "Shared with", new[] { RowText.Others(0), RowText.Others(1), RowText.Others(99) } },
            { "Link", links },
            { "Coolers", new[] { RowText.HasCondenser, RowText.Coolers(0, 0), RowText.Coolers(99, 99) } },
            { "Radiator temperature", new[] { no, Longest(1000.0) } },
            { "View", new[] { no, RowText.Lost(1.0), RowText.Lost(0.0) } },
            { "Setting", new[] { RowText.SwitchOff, RowText.Auto, RowText.Dump } },
            { "Ammonia", new[] { RowText.None, RowText.Ammonia(99999.0) } },
            { "Boiling", new[] { RowText.AnHour(9999.9) } },

            { "Generator", new[] { RowText.NotJoined, RowText.Running, RowText.Stopped, RowText.Ready, RowText.ExhaustBlocked, RowText.NoTank, RowText.TankBroken, RowText.TankEmpty } },
            { "Recovered", limits.Select(l => RowText.Recovered(PeroxideModel.Most, l)).Concat(new[] { no }).ToArray() },
            { "Oxygen", new[] { no, RowText.Kept(oxygen, RowText.Vessel), RowText.Lost(oxygen, RowText.NoVessel), RowText.Lost(oxygen, RowText.VesselFull), RowText.Lost(oxygen, RowText.OtherGas) } },
            { "Water", new[] { no, RowText.Kept(water, RowText.ShipsTanks), RowText.Lost(water, ""), RowText.Lost(water, RowText.NoWaterTank), RowText.Lost(water, RowText.TanksFull) } },
            { "Output", new[] { RowText.Output(PeroxideModel.FullWatts, PeroxideModel.FullWatts) } },
            { "Conduit", new[] { RowText.Connected, RowText.NoConduit } },
            { "Peroxide", new[] { RowText.NoTank, tank } },
            { "Holds", new[] { tank } },
            { "Feeding", new[] { RowText.NothingToFeed, RowText.SwitchedOff, RowText.NoPower, RowText.NoTankOnInlet, RowText.TankBroken, RowText.TankEmpty, RowText.Feeds(1), RowText.Feeds(99) } },

            { "Product A", picks },
            { "Product B", picks },
            { "Doing", outlets.SelectMany(o => new[] { RowText.Nowhere(o), RowText.Full(o) }).Concat(new[] { no, RowText.SwitchedOff, RowText.NoPower, RowText.NoSensor, RowText.NothingAtIntake, RowText.NoOxygen, RowText.NoInlet, RowText.InletEmpty,
                RowText.Taking(true, 4.0), RowText.Taking(false, 4.0), RowText.Sorting(99.9) }).ToArray() },

            { "Heat", new[] { RowText.Off, RowText.Push(1.0), RowText.Push(1.98), RowText.Watts(999999.0) } },          // a jet's and a radiator's
            { "Limited by", new[] { no, RowText.NotLimited, RowText.ComputerPilot, RowText.ShortOfPower, RowText.LittleHotGas, RowText.NoHotGas, RowText.HeatersShort, RowText.FewHeaters, RowText.HeatersOff(1), RowText.HeatersOff(99) } },
            { "Mode", new[] { RowText.Performance, RowText.Stock } },
            { "Pair", ElectrojetModel.Ours.Where(h => h.Twin != null).Select(h => RowText.Twin(h.Called)).Concat(new[] { RowText.No }).ToArray() },
            { "Heater", new[] { RowText.Broken, RowText.Off, RowText.Hot, RowText.ColdNoJet, RowText.ColdPilot, RowText.ColdPower } },
            { "Ship's heaters", new[] { RowText.Kw(99999.0) } },
            { "Jets can use", new[] { RowText.Kw(99999.0) } },
            { "Last burn", new[] { RowText.Drew(-1.0), RowText.Drew(9.9), RowText.Drew(99999.0) } },
        };
    }

    /// <summary>The rows the game itself makes for a condition of ours, copied from its own liquids: the amount to three places, and its unit.</summary>
    private static readonly Dictionary<string, string> Liquids = new Dictionary<string, string>
    {
        { "Peroxide (Liquid)", (PeroxideModel.TankFull - 0.001).ToString("0.###") + "kg" },
        { "Liquid Deuterium", 9999.999.ToString("0.###") + "kg" },           // a full tank holds 6,500
    };

    private static void RowChecks()
    {
        Console.WriteLine("Info panel rows: every text beside its label, by the widths in the game's font");
        // The text the author saw run over, and the one row that is all label and little value.
        True("the scoop's old airspeed line is found too long, by about 30", !RowBox.Fits("Airspeed", "612 m/s, air at the coolers 493 K") && Math.Abs(RowBox.Width("612 m/s, air at the coolers 493 K") - RowBox.Room("Airspeed") - 29.6) < 1.0);
        Dictionary<string, string[]> rows = RowTexts();
        foreach (KeyValuePair<string, string> l in Liquids) rows.Add(l.Key, new[] { l.Value });
        List<string> over = new List<string>();
        double least = double.MaxValue; string tightest = null;
        foreach (KeyValuePair<string, string[]> row in rows)
            foreach (string text in row.Value)
            {
                double spare = RowBox.Room(row.Key) - RowBox.Width(text);
                if (!RowBox.Fits(row.Key, text)) over.Add(row.Key + ": " + text + " (" + spare.ToString("0.0") + " spare)");
                if (spare < least) { least = spare; tightest = row.Key + ": " + text; }
            }
        True(rows.Count + " rows, " + rows.Sum(r => r.Value.Length) + " texts, all fit; the tightest, with " + least.ToString("0.0") + " to spare, is \"" + tightest + "\"" + string.Join("", over.Select(o => "\n        TOO LONG " + o).ToArray()), over.Count == 0);

        // The table above is every row there is. A row is made by Row("label", help, () => value), and its value takes its words from RowText; a condition or a gas it asks about is not shown.
        List<string> made = new List<string>(), own = new List<string>();
        foreach (string file in Directory.GetFiles("Torchship/Torch/Game", "*.cs"))
        {
            string code = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(code, "\\bShown\\(b, liquid, \\w+, \"([^\"]*)\"")) made.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(code, "\\bRow\\(\"((?:[^\"\\\\]|\\\\.)*)\""))
            {
                made.Add(m.Groups[1].Value);
                int i = code.IndexOf("() =>", m.Index, StringComparison.Ordinal), depth = 1;
                foreach (Match t in Regex.Matches(code.Substring(i + 5), "(\\b(?:HasCond|Of)\\()?\"(?:[^\"\\\\]|\\\\.)*\"|[()]"))
                {
                    if (t.Value == "(" || t.Groups[1].Success) depth++; else if (t.Value == ")") depth--; else own.Add(m.Groups[1].Value + ": " + t.Value);
                    if (depth == 0) break;
                }
            }
        }
        True("they are the rows the code makes (" + made.Distinct().Count() + " labels in " + made.Count + " places)" + Differ(made.Distinct(), rows.Keys), made.Count > 40 && new HashSet<string>(made).SetEquals(rows.Keys));
        True("no row writes words of its own outside RowText" + string.Join("", own.Select(o => "; " + o).ToArray()), own.Count == 0);
        List<string> words = typeof(RowText).GetFields(BindingFlags.Static | BindingFlags.NonPublic).Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()).ToList();
        string[] all = rows.Values.SelectMany(v => v).ToArray(), missed = words.Where(w => !all.Any(t => t.Contains(w))).ToArray();
        True("all " + words.Count + " of its words are among the texts measured" + string.Join("", missed.Select(w => "; not " + w).ToArray()), words.Count > 60 && missed.Length == 0);
    }

    private static string Differ(IEnumerable<string> made, IEnumerable<string> known)
    {
        string a = string.Join(", ", made.Except(known).ToArray()), b = string.Join(", ", known.Except(made).ToArray());
        return (a == "" ? "" : "; not measured: " + a) + (b == "" ? "" : "; not made: " + b);
    }
}
