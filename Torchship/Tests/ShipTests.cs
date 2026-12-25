using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using LitJson;
using Ostranauts.Trading;

// Torchship 0.4.0, stage A milestone 4: the first ship variations, built by the mod's own code (from the built DLL)
// from the game's own stock ship templates, read with the game's own loader (DataHandler.JsonToData), as at load.
// Nothing here runs the game. What it cannot reach offline is the spawn itself (Ship.InitShip needs Unity's scene).
//   1 The counter: K-Leg's salvage counter stocks our parts, lines added and nothing else changed.
//   2 The variations: every recipe builds; each is its base, less what it takes out, plus what it puts in, with what it
//     moves in its new place under its own id; its rooms are the base's but where the recipe says the changes make
//     others; each is written to a ship file and read back with the game's loader (DataHandler.JsonToData), unchanged.
//   3 The stock templates: every one byte for byte as before (the game's own JSON writer, before and after).
//   4 The lists: every list changed parses; before and after shares; every other entry keeps its share.
//   5 All or nothing: a missing base, a changed base, a missing part, a list without the base: left out alone.
//   6 Old saves: nothing in the stock data names a variation, and no added part's id is a stock one.
// It also writes, for tools/ship-variations.py: the parts as made (a mod-style data folder), each variation, and cases of
// the coolant rules worked out by the mods' own code (CoolantCases.cs).
internal static class ShipTests
{
    private static int passed, failed;
    private static Type sv;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) { passed++; Console.WriteLine("  pass  " + name); }
        else { failed++; Console.WriteLine("  FAIL  " + name + (detail == null ? "" : ": " + detail)); }
    }

    private static object Call(string method, params object[] args)
    {
        MethodInfo m = sv.GetMethods(BindingFlags.Static | BindingFlags.NonPublic).First(x => x.Name == method && x.GetParameters().Length == args.Length);
        return m.Invoke(null, args);
    }
    private static T Get<T>(Type t, string field) { return (T)t.GetField(field, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null); }

    private static string Json(object o) { return JsonMapper.ToJson(o); }

    // ---------------------------------------------------------------- the roll

    /// <summary>A line's picks as the game rolls them: one number, the picks' chances added in order, the first reached wins.</summary>
    private static List<KeyValuePair<string, double>> Effective(List<LootUnit> line)
    {
        List<KeyValuePair<string, double>> got = new List<KeyValuePair<string, double>>();
        float cum = 0f;
        foreach (LootUnit u in line)
        {
            double lo = Math.Min(1.0, cum), hi = Math.Min(1.0, (double)(cum + u.fChance));
            got.Add(new KeyValuePair<string, double>(u.strName, Math.Max(0.0, hi - lo)));
            cum += u.fChance;
        }
        return got;
    }

    private static FieldInfo coUnits = typeof(Loot).GetField("aCOLootUnits", BindingFlags.Instance | BindingFlags.NonPublic);
    private static FieldInfo otherUnits = typeof(Loot).GetField("aOtherLootUnits", BindingFlags.Instance | BindingFlags.NonPublic);

    private static Dictionary<string, double> Shares(Loot l)
    {
        Dictionary<string, double> s = new Dictionary<string, double>();
        foreach (List<LootUnit> line in (List<List<LootUnit>>)coUnits.GetValue(l))
            foreach (KeyValuePair<string, double> p in Effective(line)) s[p.Key] = (s.ContainsKey(p.Key) ? s[p.Key] : 0.0) + p.Value;
        return s;
    }

    private static string LootText(Loot l) { return string.Join("\n", l.aCOs ?? new string[0]) + "\n--\n" + string.Join("\n", l.aLoots ?? new string[0]); }

    private static int Main(string[] args)
    {
        if (args.Length < 3) { Console.WriteLine("usage: ship-tests.exe <Torchship.dll> <StreamingAssets/data>[:<more>] <output folder> [refuse]"); return 2; }
        Assembly dll = Assembly.LoadFrom(args[0]);
        sv = dll.GetType("Torchship.ShipVariations", true);
        Type equipment = dll.GetType("Torchship.Equipment", true);
        string[] roots = args[1].Split(':');
        string outDir = args[2];
        bool refuse = args.Length > 3 && args[3] == "refuse";

        EquipmentTests.Load(roots);
        Dictionary<string, double> weights = EquipmentTests.AdAspera(args[0]);
        DataHandler.dictCOOverlays = new Dictionary<string, JsonCOOverlay>();
        EquipmentTests.Read(roots, "cooverlays", DataHandler.dictCOOverlays);
        DataHandler.dictRoomSpec = new Dictionary<string, Ostranauts.Ships.Rooms.RoomSpec>();
        DataHandler.dictRoomSpecsTemp = new Dictionary<string, JsonRoomSpec>();
        EquipmentTests.Read(roots, "rooms", DataHandler.dictRoomSpecsTemp);   // the game's RoomSpec needs Unity to parse: the mod reads the data
        DataHandler.dictShips = new Dictionary<string, JsonShip>();
        string shipFolder = roots.Select(r => Path.Combine(r, "ships")).First(Directory.Exists);
        DateTime t0 = DateTime.Now;
        EquipmentTests.Read(roots, "ships", DataHandler.dictShips);
        Console.WriteLine("Read " + DataHandler.dictShips.Count + " ship templates from " + shipFolder + " in " + (DateTime.Now - t0).TotalSeconds.ToString("0", Inv) + " s, "
            + DataHandler.dictRoomSpecsTemp.Count + " room kinds, " + DataHandler.dictLoot.Count + " loot lists");

        string recipe = (string)Call("RecipeText");
        Check("the recipe is built into the DLL", recipe != null);
        if (recipe == null) return Finish();
        List<object> recipes = ((System.Collections.IEnumerable)Call("Read", recipe)).Cast<object>().ToList();
        Type rt = sv.GetNestedType("Recipe", BindingFlags.NonPublic);
        Func<object, string, object> F = (o, f) => o.GetType().GetField(f, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(o);
        List<string> names = recipes.Select(r => (string)F(r, "Name")).ToList();
        Console.WriteLine("The recipe has " + names.Count + " variations: " + string.Join(", ", names.ToArray()));

        // Before: every stock template and every list, as the game's own JSON writer writes them.
        Dictionary<string, string> shipsBefore = DataHandler.dictShips.ToDictionary(kv => kv.Key, kv => Json(kv.Value));
        int shipCount = DataHandler.dictShips.Count;

        string why = (string)equipment.GetMethod("Make", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { true });
        Dictionary<string, string> lootBefore = DataHandler.dictLoot.ToDictionary(kv => kv.Key, kv => LootText(kv.Value));
        if (refuse)
        {
            Console.WriteLine("Expecting the parts, and so every variation, to be refused on this data.");
            Check("the tanks are refused (" + why + ")", why != null);
            string w = (string)Call("Make", recipe);
            Check("the variations are refused, with the reason: " + w, w != null && Get<int>(sv, "Made") == 0);
            Check("no ship template was added or changed", DataHandler.dictShips.Count == shipCount && DataHandler.dictShips.All(kv => shipsBefore.ContainsKey(kv.Key) && shipsBefore[kv.Key] == Json(kv.Value)));
            Check("no loot list was changed", DataHandler.dictLoot.All(kv => lootBefore.ContainsKey(kv.Key) && lootBefore[kv.Key] == LootText(kv.Value)));
            return Finish();
        }
        Check("the mod makes its parts from the stock data", why == null, why);
        if (why != null) return Finish();

        // ---------------------------------------------------------------- the parts, for the tool
        string parts = Path.Combine(outDir, "parts", "data");
        Dictionary<string, IEnumerable<KeyValuePair<string, object>>> dump = new Dictionary<string, IEnumerable<KeyValuePair<string, object>>>
        {
            { "condowners", DataHandler.dictCOs.Where(kv => kv.Key.StartsWith("ItmTs", StringComparison.Ordinal)).Select(kv => new KeyValuePair<string, object>(kv.Key, kv.Value)) },
            { "items", DataHandler.dictItemDefs.Where(kv => kv.Key.StartsWith("ItmTs", StringComparison.Ordinal)).Select(kv => new KeyValuePair<string, object>(kv.Key, kv.Value)) },
            { "powerinfos", DataHandler.dictPowerInfo.Where(kv => kv.Key.StartsWith("Ts", StringComparison.Ordinal)).Select(kv => new KeyValuePair<string, object>(kv.Key, kv.Value)) },
            { "installables", DataHandler.dictInstallables.Where(kv => kv.Value != null && kv.Value.strActionCO != null && kv.Value.strActionCO.StartsWith("ItmTs", StringComparison.Ordinal)).Select(kv => new KeyValuePair<string, object>(kv.Key, kv.Value)) },
        };
        foreach (KeyValuePair<string, IEnumerable<KeyValuePair<string, object>>> d in dump)
        {
            Directory.CreateDirectory(Path.Combine(parts, d.Key));
            File.WriteAllText(Path.Combine(parts, d.Key, "torchship.json"), Json(d.Value.Select(kv => kv.Value).ToArray()));
        }
        Directory.CreateDirectory(Path.Combine(parts, "loot"));
        File.WriteAllText(Path.Combine(parts, "loot", "torchship.json"), Json(DataHandler.dictLoot.Where(kv => kv.Key.StartsWith("TILTs", StringComparison.Ordinal) || kv.Key.StartsWith("ItmTs", StringComparison.Ordinal))
            .Select(kv => new Dictionary<string, object> { { "strName", kv.Key }, { "strType", kv.Value.strType }, { "aCOs", kv.Value.aCOs ?? new string[0] }, { "aLoots", kv.Value.aLoots ?? new string[0] } }).ToArray()));
        // Our tests, and the room rules' canister test with our tanks in it, so the tool names rooms as the game will.
        Directory.CreateDirectory(Path.Combine(parts, "condtrigs"));
        File.WriteAllText(Path.Combine(parts, "condtrigs", "torchship.json"), Json(DataHandler.dictCTs.Where(kv => kv.Key.StartsWith("TIsTs", StringComparison.Ordinal) || kv.Key == "TIsCanister")
            .Select(kv => new Dictionary<string, object> { { "strName", kv.Key }, { "aReqs", kv.Value.aReqs }, { "aForbids", kv.Value.aForbids }, { "aTriggers", kv.Value.aTriggers }, { "aTriggersForbid", kv.Value.aTriggersForbid }, { "bAND", kv.Value.bAND }, { "bNOT", kv.Value.bNOT } }).ToArray()));
        // The stock gas vessels as Ad Aspera weighs them, so the tool's masses are the mod's.
        File.WriteAllText(Path.Combine(outDir, "parts", "ad-aspera-weights.json"), Json(weights));
        Console.WriteLine("Wrote the parts as made to " + parts);
        string cases = CoolantCases.Write(Path.Combine(outDir, "parts", "coolant-cases.json"));
        Check("coolant links, views and heat pump loads worked out for the tool to agree with", cases == null, cases);
        File.WriteAllText(Path.Combine(outDir, "parts.ready"), "");       // torchship-tests.sh starts what needs only the parts

        Console.WriteLine("What a swapped stock cooler hands on, and when a ship is gone over");
        EquipmentTests.CarriedOver(dll, Check);
        MethodInfo spawn = typeof(Ship).GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Single(m => m.Name == "InitShip");
        Type hook = dll.GetType("Torchship.Migration", true).GetNestedType("ShipSpawned", BindingFlags.NonPublic);
        Check("the swap is hung on Ship.InitShip, the one there is, before and after it", hook != null && hook.GetCustomAttributes(false).Length > 0 && spawn.GetParameters().Any(p => p.ParameterType == typeof(Ship.Loaded))
            && new[] { "Prefix", "Postfix" }.All(m => hook.GetMethod(m, BindingFlags.Static | BindingFlags.NonPublic).GetParameters().Any(p => p.Name == "__state" && (p.ParameterType == typeof(Ship.Loaded) || p.ParameterType == typeof(Ship.Loaded).MakeByRefType()))), null);

        // ---------------------------------------------------------------- 1. the counter
        Console.WriteLine("1. K-Leg's salvage counter");
        Loot counter = DataHandler.dictLoot[Get<string>(sv, "Counter") ?? "ItmOKLGSupplyKioskInv"];
        string[] counterBefore = (string[])counter.aLoots.Clone();
        string cw = (string)Call("StockCounter");
        Check("the counter is stocked", cw == null, cw);
        string[] added = counter.aLoots.Skip(counterBefore.Length).ToArray();
        Check("lines are only added: every stock line is as it was, in its place", counter.aLoots.Take(counterBefore.Length).SequenceEqual(counterBefore) && added.Length == Get<int>(sv, "CounterLines") && added.Length > 0);
        bool linesOk = true;
        foreach (string line in added)
        {
            double sum = 0;
            foreach (string pick in line.Split('|'))
            {
                string n = pick.Substring(0, pick.IndexOf('='));
                string c = pick.Substring(pick.IndexOf('=') + 1);
                sum += double.Parse(c.Substring(0, c.IndexOf('x')), Inv);
                if (!DataHandler.dictLoot.ContainsKey(n) || !DataHandler.dictCOs.ContainsKey(n) || !n.EndsWith("Loose", StringComparison.Ordinal)) linesOk = false;
            }
            if (sum > 1.0 + 1e-9) linesOk = false;
            Console.WriteLine("      added: " + line);
        }
        Check("each line names loose parts of ours that exist, with chances adding to no more than 1", linesOk);
        Check("the game parses them (the list was re-assigned)", ((List<List<LootUnit>>)otherUnits.GetValue(counter)).Count == counter.aLoots.Length
            && ((List<List<LootUnit>>)otherUnits.GetValue(counter)).Any(u => u.Any(x => x.strName.StartsWith("ItmTsTank"))));
        Check("most of it is damaged (taken off wrecks), with a few working fittings and hoses: two lines of fittings, one of hoses a length", added.Count(l => l.Contains("Dmg")) >= added.Length - 5 && added.Count(l => !l.Contains("Dmg")) == 5);
        Check("stocking it twice is refused", (string)Call("StockCounter") != null && counter.aLoots.Length == counterBefore.Length + added.Length);
        lootBefore[counter.strName] = LootText(counter);

        // ---------------------------------------------------------------- 2. the variations
        Console.WriteLine("2. The variations");
        string mw = (string)Call("Make", recipe);
        List<string> notes = Get<List<string>>(sv, "Notes");
        foreach (string n in notes) Console.WriteLine("      " + n);
        Check("every variation is added", mw == null && Get<int>(sv, "Made") == names.Count && notes.All(n => !n.Contains(" left out")), mw);
        Directory.CreateDirectory(Path.Combine(outDir, "variations"));
        foreach (object r in recipes)
        {
            string name = (string)F(r, "Name"), bas = (string)F(r, "Base");
            JsonShip v, b;
            if (!DataHandler.dictShips.TryGetValue(name, out v) || !DataHandler.dictShips.TryGetValue(bas, out b)) { Check(name + " is in the game's templates", false); continue; }
            System.Collections.IList rem = (System.Collections.IList)F(r, "Remove"), mov = (System.Collections.IList)F(r, "Move"), add = (System.Collections.IList)F(r, "Add"), set = (System.Collections.IList)F(r, "Set");
            Func<object, string> pn = p => (string)F(p, "Name");
            Func<object, double> px = p => (double)F(p, "X"), py = p => (double)F(p, "Y"), pr = p => (double)F(p, "Rot");
            Func<object, List<KeyValuePair<string, double>>> pc = p => (List<KeyValuePair<string, double>>)F(p, "Conds");
            Console.WriteLine("    " + name + " (from " + bas + "): " + rem.Count + " out, " + mov.Count + " moved, " + add.Count + " in, " + set.Count + " set");
            Check(name + ": its own template name and model, the base's maker, year and drive", v.strName == name && v.model == (string)F(r, "Model") && v.make == b.make && v.year == b.year && v.nCols == b.nCols && v.nRows == b.nRows && v.vShipPos == b.vShipPos);
            Check(name + ": parts = base - taken out + put in", v.aItems.Length == b.aItems.Length - rem.Count + add.Count, v.aItems.Length + " vs " + b.aItems.Length + " - " + rem.Count + " + " + add.Count);
            bool putIn = true;
            // Where a panel names another part, the id of the one standing there: where the recipe puts it, or at the place it gives.
            Func<string, string> idOf = n =>
            {
                string[] spot = n.Split('@');
                object o = spot.Length > 1 ? null : add.Cast<object>().Single(a => pn(a) == spot[0]);
                double x = o != null ? px(o) : double.Parse(spot[1].Split(',')[0], Inv), y = o != null ? py(o) : double.Parse(spot[1].Split(',')[1], Inv);
                return v.aItems.Single(i => i.strName == spot[0] && Math.Abs(i.fX - x) < 0.01 && Math.Abs(i.fY - y) < 0.01).strID;
            };
            foreach (object p in add)
            {
                JsonItem it = v.aItems.FirstOrDefault(i => i.strName == pn(p) && Math.Abs(i.fX - px(p)) < 0.01 && Math.Abs(i.fY - py(p)) < 0.01 && Math.Abs(i.fRotation - pr(p)) < 0.01);
                List<KeyValuePair<string, string>> panel = (List<KeyValuePair<string, string>>)F(p, "Panel");
                Dictionary<string, string> got = it == null || it.aGPMSettings == null ? new Dictionary<string, string>() : DataHandler.ConvertStringArrayToDict(it.aGPMSettings.Single(m => m.strName == "Panel A").dictGUIPropMap);
                if (it == null || pc(p).Any(c => it.GetCondAmountOverride(c.Key) != c.Value) || got.Count != panel.Count || panel.Any(k => got[k.Key] != (k.Value == "@self" ? it.strID : k.Value.StartsWith("@") ? idOf(k.Value.Substring(1)) : k.Value))) { putIn = false; Console.WriteLine("      missing or wrong: " + pn(p) + " at " + px(p) + "," + py(p)); }
            }
            Check(name + ": every part put in is there, at its place and turn, with its settings", putIn);
            bool takenOut = true;
            foreach (object p in rem)
            {
                int inBase = b.aItems.Count(i => i.strName == pn(p) && Math.Abs(i.fX - px(p)) < 0.01 && Math.Abs(i.fY - py(p)) < 0.01);
                int inVar = v.aItems.Count(i => i.strName == pn(p) && Math.Abs(i.fX - px(p)) < 0.01 && Math.Abs(i.fY - py(p)) < 0.01);
                if (inBase != 1 || inVar != 0) takenOut = false;
            }
            Check(name + ": every part taken out was in the base, and is gone", takenOut);
            bool movedOk = true;
            foreach (object p in mov)
            {
                double tx = (double)F(p, "ToX"), ty = (double)F(p, "ToY"), tr = (double)F(p, "ToRot");
                JsonItem was = b.aItems.Single(i => i.strName == pn(p) && Math.Abs(i.fX - px(p)) < 0.01 && Math.Abs(i.fY - py(p)) < 0.01 && Math.Abs(i.fRotation - pr(p)) < 0.01);
                JsonItem now = v.aItems.Single(i => i.strID == was.strID);
                JsonItem home = now.Clone(), orig = was.Clone();
                home.fX = orig.fX; home.fY = orig.fY; home.fRotation = orig.fRotation;
                if (Math.Abs(now.fX - tx) > 0.01 || Math.Abs(now.fY - ty) > 0.01 || Math.Abs(now.fRotation - tr) > 0.01 || Json(home) != Json(orig)) { movedOk = false; Console.WriteLine("      not moved as asked: " + pn(p) + " at " + px(p) + "," + py(p)); }
            }
            if (mov.Count > 0) Check(name + ": every part moved is in its new place, the same part otherwise (id, settings, contents)", movedOk);
            HashSet<string> baseIds = new HashSet<string>(b.aItems.Select(i => i.strID));
            Check(name + ": every part's id is unique; the new ones are not the base's", v.aItems.Select(i => i.strID).Distinct().Count() == v.aItems.Length && v.aItems.Skip(b.aItems.Length - rem.Count).All(i => !baseIds.Contains(i.strID)));
            List<object> after = ((System.Collections.IEnumerable)F(r, "After")).Cast<object>().ToList();
            bool rooms = v.aRooms.Length == b.aRooms.Length + after.Count(a => (int)F(a, "From") < 0);
            int fresh0 = b.aRooms.Length;
            for (int i = 0; rooms && i < b.aRooms.Length; i++)
                if (!after.Any(a => (int)F(a, "From") == i))
                    rooms = v.aRooms[i].strID == b.aRooms[i].strID && v.aRooms[i].bVoid == b.aRooms[i].bVoid && v.aRooms[i].roomSpec == b.aRooms[i].roomSpec && v.aRooms[i].aTiles.SequenceEqual(b.aRooms[i].aTiles);
            foreach (object a in after)
            {
                int from = (int)F(a, "From");
                JsonRoom to = v.aRooms[from < 0 ? fresh0++ : from];
                rooms &= to.roomSpec == (string)F(a, "Kind") && to.aTiles.SequenceEqual((int[])F(a, "Tiles")) && (from < 0 ? !to.bVoid && !baseIds.Contains(to.strID) && b.aRooms.All(x => x.strID != to.strID) : to.strID == b.aRooms[from].strID && to.bVoid == b.aRooms[from].bVoid);
            }
            Check(name + ": " + (after.Count == 0 ? "the same rooms, of the same kinds, on the same tiles" : "the rooms the recipe expects (" + after.Count + " changed or new), the others as they were"), rooms);
            int[] engines = name == "Myna Long-haul Refit" ? new[] { 3 } : name == "Halberd Long-haul Refit" ? new[] { 7, 8 } : new int[0];
            if (engines.Length > 0) Check(name + ": the engine room" + (engines.Length > 1 ? "s" : "") + " whose stock canister ours replaces stay" + (engines.Length > 1 ? "" : "s") + " Engineering",
                engines.All(i => b.aRooms[i].roomSpec == "Engineering" && v.aRooms[i].roomSpec == "Engineering"));
            Check(name + ": no tile is in two rooms, and no two rooms share an id", v.aRooms.SelectMany(x => x.aTiles).GroupBy(t => t).All(g => g.Count() == 1) && v.aRooms.Select(x => x.strID).Distinct().Count() == v.aRooms.Length);
            double dm = v.fShallowMass - b.fShallowMass, dv = v.aRooms.Sum(x => x.roomValue) - b.aRooms.Sum(x => x.roomValue);
            double want = add.Cast<object>().Sum(p => (double)Call("Mass", pn(p))) - rem.Cast<object>().Sum(p => (double)Call("Mass", pn(p)));
            Check(name + ": mass changes by what is put in less what is taken out (" + dm.ToString("+0.#;-0.#", Inv) + " kg)", Math.Abs(dm - want) < 0.01);
            Console.WriteLine("      mass " + b.fShallowMass.ToString("0", Inv) + " -> " + v.fShallowMass.ToString("0", Inv) + " kg; room value " + b.aRooms.Sum(x => x.roomValue).ToString("0", Inv) + " -> " + v.aRooms.Sum(x => x.roomValue).ToString("0", Inv)
                + " (" + dv.ToString("+0;-0", Inv) + "); per room: " + string.Join(", ", Enumerable.Range(0, b.aRooms.Length).Where(i => Math.Abs(v.aRooms[i].roomValue - b.aRooms[i].roomValue) > 0.001)
                .Select(i => b.aRooms[i].roomSpec + " " + (v.aRooms[i].roomValue - b.aRooms[i].roomValue).ToString("+0;-0", Inv)).ToArray()));
            Check(name + ": its own description", !string.IsNullOrEmpty(v.description) && v.description != b.description);

            // ---------------------------------------------------------------- 3. the game's loader
            string file = Path.Combine(outDir, "variations", name + ".json");
            string text = Json(new[] { v });
            File.WriteAllText(file, text);
            Dictionary<string, JsonShip> back = new Dictionary<string, JsonShip>();
            DataHandler.JsonToData(file, back);
            Check(name + ": written as a ship file and read back by the game's loader (DataHandler.JsonToData), unchanged", back.ContainsKey(name) && Json(new[] { back[name] }) == text);
            Check(name + ": the game's template lookup finds it (DataHandler.GetShip)", DataHandler.GetShip(name) == v);
            string cv = Json(new[] { v.Clone() }), cb = Json(new[] { b.Clone() }), jb = Json(new[] { b });
            int at = 0; while (at < Math.Min(cv.Length, text.Length) && cv[at] == text[at]) at++;
            Check(name + ": the game's own copy of it (JsonShip.Clone, as StarSystem.SpawnShip makes) is the same as the base's copy is to the base", (cv == text) == (cb == jb),
                "clone differs at " + at + ": " + (at < text.Length ? text.Substring(Math.Max(0, at - 60), Math.Min(120, text.Length - Math.Max(0, at - 60))) : "") + " / " + (at < cv.Length ? cv.Substring(Math.Max(0, at - 60), Math.Min(120, cv.Length - Math.Max(0, at - 60))) : ""));
        }

        // ---------------------------------------------------------------- 4. the stock templates
        Console.WriteLine("3. The stock templates");
        List<string> changed = shipsBefore.Where(kv => !DataHandler.dictShips.ContainsKey(kv.Key) || Json(DataHandler.dictShips[kv.Key]) != kv.Value).Select(kv => kv.Key).ToList();
        Check("every stock template (" + shipsBefore.Count + ") is byte for byte as it was", changed.Count == 0, string.Join(", ", changed.ToArray()));
        Check("the only templates added are the variations", DataHandler.dictShips.Count == shipCount + names.Count && names.All(DataHandler.dictShips.ContainsKey));

        // ---------------------------------------------------------------- 5. the lists
        Console.WriteLine("4. The lists");
        List<string> listsChanged = Get<List<string>>(sv, "ListsChanged");
        List<string> differ = DataHandler.dictLoot.Where(kv => !lootBefore.ContainsKey(kv.Key) || lootBefore[kv.Key] != LootText(kv.Value)).Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
        Check("the lists changed are exactly the ones the variations join", differ.SequenceEqual(listsChanged.OrderBy(k => k, StringComparer.Ordinal)), "changed " + string.Join(", ", differ.ToArray()) + "; meant " + string.Join(", ", listsChanged.ToArray()));
        string[] untouchable = DataHandler.dictLoot.Keys.Where(k => k == "RandomShipOld" || k.StartsWith("RandomShipBrokerSpecialOffer", StringComparison.Ordinal) || k.StartsWith("CGEnc", StringComparison.Ordinal) || k.StartsWith("RandomCareer", StringComparison.Ordinal)).ToArray();
        Check("the old-ship list K-Leg's tow tug draws from, the special offers and character creation are untouched (" + untouchable.Length + " lists)", untouchable.Length > 0 && untouchable.All(k => !differ.Contains(k)));
        Dictionary<string, Loot> beforeLoot = new Dictionary<string, Loot>();
        foreach (string l in listsChanged)
        {
            string[] parts2 = lootBefore[l].Split(new[] { "\n--\n" }, StringSplitOptions.None);
            beforeLoot[l] = new Loot { strName = l, strType = DataHandler.dictLoot[l].strType, aCOs = parts2[0].Length == 0 ? new string[0] : parts2[0].Split('\n'), aLoots = parts2[1].Length == 0 ? new string[0] : parts2[1].Split('\n') };
        }
        foreach (string l in listsChanged)
        {
            Dictionary<string, double> s0 = Shares(beforeLoot[l]), s1 = Shares(DataHandler.dictLoot[l]);
            List<string> ours = s1.Keys.Where(k => names.Contains(k)).ToList();
            List<string> bases = recipes.Where(r => ours.Contains((string)F(r, "Name"))).Select(r => (string)F(r, "Base")).Distinct().ToList();
            Func<Loot, double> raw = x => ((List<List<LootUnit>>)coUnits.GetValue(x)).Sum(line => line.Sum(u => (double)u.fChance));
            Console.WriteLine("    " + l + " (" + s0.Count + " picks; chances add to " + raw(beforeLoot[l]).ToString("0.####", Inv) + ", after " + raw(DataHandler.dictLoot[l]).ToString("0.####", Inv)
                + (raw(beforeLoot[l]) > 1.0001 ? "; past 1 is never reached" : "") + "):");
            foreach (string bh in bases)
            {
                Console.WriteLine("      " + bh + ": " + s0[bh].ToString("0.######", Inv) + " -> " + s1[bh].ToString("0.######", Inv));
                foreach (object r in recipes.Where(r => (string)F(r, "Base") == bh && ours.Contains((string)F(r, "Name"))))
                    Console.WriteLine("      " + (string)F(r, "Name") + ": 0 -> " + s1[(string)F(r, "Name")].ToString("0.######", Inv));
                double together = s1[bh] + ours.Where(o => recipes.Any(r => (string)F(r, "Name") == o && (string)F(r, "Base") == bh)).Sum(o => s1[o]);
                Check(l + ": " + bh + " and its variations together have " + bh + "'s share as it was", Math.Abs(together - s0[bh]) < 1e-6, together + " vs " + s0[bh]);
            }
            List<string> moved = s0.Keys.Where(k => !bases.Contains(k) && (!s1.ContainsKey(k) || Math.Abs(s1[k] - s0[k]) > 1e-6)).ToList();
            Check(l + ": every other pick keeps its share", moved.Count == 0, string.Join(", ", moved.ToArray()));
            Check(l + ": the game parses the variations' picks", ((List<List<LootUnit>>)coUnits.GetValue(DataHandler.dictLoot[l])).Any(line => line.Any(u => names.Contains(u.strName))));
        }
        // Lists that pull a changed one in (a region's broker list naming K-Leg's): shown, not changed.
        foreach (KeyValuePair<string, Loot> kv in DataHandler.dictLoot.Where(kv => kv.Value.aLoots != null && kv.Value.aLoots.Any(x => listsChanged.Contains(x.Split('=')[0]))).OrderBy(kv => kv.Key, StringComparer.Ordinal))
            Console.WriteLine("      (" + kv.Key + " draws from " + string.Join(", ", kv.Value.aLoots.Where(x => listsChanged.Contains(x.Split('=')[0])).ToArray()) + ")");

        // ---------------------------------------------------------------- 6. all or nothing
        Console.WriteLine("5. All or nothing");
        object first = recipes[0];
        string firstBase = (string)F(first, "Base");
        Func<string, string, string, string> one = (src, from, to) =>
        {
            JsonData root = JsonMapper.ToObject(src);
            JsonData v0 = root["variations"][0];
            JsonData only = new JsonData(); only.SetJsonType(JsonType.Array); only.Add(v0);
            root["variations"] = only;
            string s = root.ToJson();
            return from == null ? s : s.Replace(from, to);
        };
        Func<string, string> build = src =>
        {
            object r = ((System.Collections.IEnumerable)Call("Read", src)).Cast<object>().First();
            object[] a = { r, null };
            MethodInfo m = sv.GetMethod("Build", BindingFlags.Static | BindingFlags.NonPublic);
            object got = m.Invoke(null, a);
            return got == null ? (string)a[1] : null;
        };
        string firstName = (string)F(first, "Name");
        string fresh = one(recipe, "\"name\":\"" + firstName + "\"", "\"name\":\"" + firstName + " Test\"");
        Check("a fresh copy of the first variation builds", build(fresh) == null, build(fresh));
        string r1 = build(fresh.Replace("\"base\":\"" + firstBase + "\"", "\"base\":\"No Such Hull\""));
        Check("a missing base: refused, saying so (" + r1 + ")", r1 != null && r1.Contains("No Such Hull"));
        JsonShip stock = DataHandler.dictShips[firstBase];
        object rec = ((System.Collections.IEnumerable)Call("Read", fresh)).Cast<object>().First();
        object rem0 = ((System.Collections.IList)F(rec, "Remove")).Count > 0 ? ((System.Collections.IList)F(rec, "Remove"))[0] : ((System.Collections.IList)F(rec, "Add"))[0];
        double mx = (double)F(rem0, "X"), my = (double)F(rem0, "Y");
        JsonItem near = stock.aItems.FirstOrDefault(i => Math.Abs(i.fX - mx) <= 1.0 && Math.Abs(i.fY - my) <= 1.0 && string.IsNullOrEmpty(i.strParentID) && string.IsNullOrEmpty(i.strSlotParentID));
        if (near != null)
        {
            float was = near.fX;
            near.fX += 1f;
            string r2 = build(fresh);
            near.fX = was;
            Check("a base changed where the variation is fitted (" + near.strName + " moved a tile): refused (" + r2 + ")", r2 != null && r2.Contains("changed"));
        }
        JsonRoom room0 = stock.aRooms[0];
        int[] tiles = room0.aTiles;
        room0.aTiles = tiles.Take(tiles.Length - 1).ToArray();
        string r3 = build(fresh);
        room0.aTiles = tiles;
        Check("a base whose rooms changed: refused (" + r3 + ")", r3 != null && r3.Contains("rooms"));
        string firstAdd = (string)F(((System.Collections.IList)F(rec, "Add"))[0], "Name");
        string r4 = build(fresh.Replace("\"name\":\"" + firstAdd + "\"", "\"name\":\"ItmTsNoSuchPart\""));
        Check("a part not in the game's data: refused (" + r4 + ")", r4 != null && r4.Contains("ItmTsNoSuchPart"));
        Check("after those, the stock template is as it was", Json(stock) == shipsBefore[firstBase]);
        // A variation that moves parts and makes rooms: the same refusals for a part to move and for rooms that do not fit.
        int hullAt = recipes.FindIndex(r => ((System.Collections.IList)F(r, "Move")).Count > 0 && ((System.Collections.ICollection)F(r, "After")).Count > 0);
        Func<Action<JsonData>, string> altered = change =>
        {
            JsonData root = JsonMapper.ToObject(recipe), only = new JsonData(), v0 = root["variations"][hullAt];
            only.SetJsonType(JsonType.Array); only.Add(v0);
            root["variations"] = only;
            v0["name"] = (string)v0["name"] + " Test";
            change(v0);
            return root.ToJson();
        };
        Check("a fresh copy of " + names[hullAt] + " (it moves parts and changes rooms) builds", build(altered(v0 => { })) == null, build(altered(v0 => { })));
        string r5 = build(altered(v0 => v0["move"][0]["x"] = 99));
        Check("a part to move that is not there: refused (" + r5 + ")", r5 != null && r5.Contains("99"));
        string r6 = build(altered(v0 => v0["shape"]["after"][0]["tiles"][0] = 999999));
        Check("a room with a tile outside the grid: refused (" + r6 + ")", r6 != null && r6.Contains("rooms"));
        int madeBefore = DataHandler.dictShips.Count;
        string lostList = fresh.Replace("\"list\":\"", "\"list\":\"NoSuchList");
        mw = (string)Call("Make", lostList);
        notes = Get<List<string>>(sv, "Notes");
        Check("a variation joining a list that is missing is left out whole, saying why", mw == null && notes.Count == 1 && notes[0].Contains("left out") && notes[0].Contains("NoSuchList") && DataHandler.dictShips.Count == madeBefore, string.Join("; ", notes.ToArray()));
        Dictionary<string, string> lootNow = DataHandler.dictLoot.ToDictionary(kv => kv.Key, kv => LootText(kv.Value));
        mw = (string)Call("Make", recipe);
        notes = Get<List<string>>(sv, "Notes");
        Check("making them twice adds nothing and changes no list", notes.Count == names.Count && notes.All(n => n.Contains("already in the game's data")) && DataHandler.dictShips.Count == madeBefore
            && DataHandler.dictLoot.All(kv => lootNow[kv.Key] == LootText(kv.Value)));

        // ---------------------------------------------------------------- 7. old saves
        Console.WriteLine("6. Old saves");
        List<string> named = new List<string>();
        foreach (string root in roots)
            foreach (string f in Directory.GetFiles(root, "*.json", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(f);
                foreach (string n in names) if (text.Contains("\"" + n + "\"") || text.Contains(n + "=")) named.Add(n + " in " + f);
            }
        Check("no stock data file names a variation, so no save made before this version can", named.Count == 0, string.Join("; ", named.Take(5).ToArray()));
        HashSet<string> stockIds = new HashSet<string>(shipsBefore.Keys.SelectMany(k => DataHandler.dictShips[k].aItems ?? new JsonItem[0]).Select(i => i.strID).Where(i => i != null));
        Check("no added part's id is one a stock template uses", recipes.All(r => Enumerable.Range(0, ((System.Collections.IList)F(r, "Add")).Count).All(i => !stockIds.Contains((string)Call("Id", (string)F(r, "Name"), i)))));
        return Finish();
    }

    private static int Finish()
    {
        Console.WriteLine(failed == 0 ? "All " + passed + " ship checks passed." : failed + " of " + (passed + failed) + " ship checks FAILED.");
        return failed == 0 ? 0 : 1;
    }
}
