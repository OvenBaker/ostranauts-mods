using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Ostranauts.Trading;
using Quartermaster.Model;

// Quartermaster 0.5.2: what Haul Valuables takes and leaves (Torch/Valuables.cs), checked outside the game on every
// mineral in the game's own data, read with the game's own loader and judged loose by the game's own test for haulable
// things. Not run here: the order itself (Torch/Game/Spoil.cs), which needs a live ship.
internal static class ValuablesTests
{
    private const double Default = 50;          // Mining/ValuablesMinPrice
    private static int passed, failed;

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) { passed++; Console.WriteLine("  pass  " + name + (detail == null ? "" : " (" + detail + ")")); }
        else { failed++; Console.WriteLine("  FAIL  " + name + (detail == null ? "" : ": " + detail)); }
    }

    private static void Read<T>(string folder, Dictionary<string, T> into)
    {
        if (!Directory.Exists(folder)) return;
        foreach (string f in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            DataHandler.JsonToData(f, into);
    }

    private static int Main(string[] args)
    {
        if (args.Length < 1) { Console.WriteLine("usage: valuables-tests.exe <StreamingAssets/data>"); return 2; }
        Dictionary<string, JsonCondOwner> cos = new Dictionary<string, JsonCondOwner>();
        Dictionary<string, CondTrigger> cts = new Dictionary<string, CondTrigger>();
        DataHandler.dictConds = new Dictionary<string, JsonCond>();
        Read(Path.Combine(args[0], "condowners"), cos);
        Read(Path.Combine(args[0], "condtrigs"), cts);
        DataHandler.dictCOs = cos;
        DataHandler.dictCTs = cts;

        Console.WriteLine("Haul Valuables: the game's own minerals at the default least price, " + Default);
        if (!cos.ContainsKey("ItmMineral01")) { Console.WriteLine("  skip  this copy of the data has no mining items"); return 0; }
        CondTrigger haul = DataHandler.GetCondTrigger("TIsValidHaulSource");
        List<string> takes = new List<string>(), leaves = new List<string>(), faces = new List<string>();
        foreach (JsonCondOwner j in cos.Values)
        {
            if (j == null || j.aStartingConds == null) continue;
            DataCO co = new DataCO(j);
            if (!co.HasCond("IsMineral")) continue;
            if (!haul.TriggeredDataCO(co, false)) { faces.Add(j.strName); continue; }
            double price = co.GetCondAmount("StatBasePrice");
            bool take = Valuables.Judge(price, Default, false, false) == Pick.Haul;
            (take ? takes : leaves).Add(j.strName);
            Console.WriteLine("        " + (take ? "takes " : "leaves") + "  " + price.ToString("#,0").PadLeft(8) + "  " + j.strNameFriendly + " (" + j.strName + ")");
        }
        string[] ores = { "ItmMineral01", "ItmMineral02", "ItmMineral03", "ItmMineral04", "ItmMineral05", "ItmMineral06", "ItmMineral07", "ItmMineral08", "ItmMineral09", "ItmMineral10", "ItmMineral11", "ItmMineral79" };
        Check("takes the twelve ores and nothing else", new HashSet<string>(takes).SetEquals(ores), string.Join(" ", takes.ToArray()));
        Check("leaves gangue and loose regolith and nothing else", new HashSet<string>(leaves).SetEquals(new[] { "ItmMiningTrash", "ItmMineralStone01" }), string.Join(" ", leaves.ToArray()));
        Check("rock faces and floors are minerals too, but the game's own haul test passes them over", faces.Count > 0 && faces.All(f => new DataCO(cos[f]).HasCond("IsInstalled")), faces.Count + " kinds");
        Check("water ice is not a mineral to the game, so the order passes it over", !cos.ContainsKey("ItmIce01") || !new DataCO(cos["ItmIce01"]).HasCond("IsMineral"));

        Console.WriteLine("The rule");
        Check("at the least price it is taken, just under it is not", Valuables.Judge(50, 50, false, false) == Pick.Haul && Valuables.Judge(49.99, 50, false, false) == Pick.Waste);
        Check("a least price of 0 takes gangue", Valuables.Judge(2, 0, false, false) == Pick.Haul);
        Check("a thing with a job is left to it", Valuables.Judge(450, 50, true, false) == Pick.Spoken);
        Check("a thing in a zone is left there", Valuables.Judge(450, 50, false, true) == Pick.Zoned);
        Check("waste is waste, job or zone or not", Valuables.Judge(2, 50, true, true) == Pick.Waste);

        Console.WriteLine("The menu hook");
        MethodInfo[] menus = typeof(CrewSim).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance).Where(m => m.Name == "GetAvailActionsForCO").ToArray();
        Check("the game has one GetAvailActionsForCO, with a coTarget", menus.Length == 1 && menus[0].GetParameters().Any(p => p.Name == "coTarget" && p.ParameterType == typeof(CondOwner)));

        Console.WriteLine("Valuables checks: " + passed + " passed, " + failed + " failed.");
        return failed == 0 ? 0 : 1;
    }
}
