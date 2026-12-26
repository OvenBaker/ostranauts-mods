// The two extractors running: the game's own gas pump (GasPump.Update) and gas (GasContainer.Run), with Torchship's code as
// built hooked into them by the real Harmony, on a deck with real rooms and vessels; then where they go, by the game's own
// placing. Stood in for: the walls' strain from pressure (GasContainer.CheckPressureDifference), pictures (Item.SetAlt), and a
// save or a change of form, where the few lines of the game's that carry a part's conditions over are copied here.
// Part of PeroxideRun, on its deck.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

internal static partial class PeroxideRun
{
    private static Type extractors;
    private static readonly string[] Gases = { "CH4", "CO2", "H2", "H2O", "H2SO4", "He2", "N2", "NH3", "O2", "CO", "Smoke" };
    private static readonly string[] MenuGases = { "N2", "O2", "CO2", "CH4", "NH3", "Off" };
    private const double GasR = 0.008314000442624092, O2Kg = 0.031998;
    private static CondOwner cabin, outside;            // the room everything stands in, and the open air
    private static Vector2 corner;                      // the machine's top left tile, and which way it is turned
    private static int faces;
    private static double strain;

    private static class ExtractorStubs
    {
        internal static bool ItemOf(CondOwner __instance, ref Item __result) { Items.TryGetValue(__instance, out __result); return false; }
        internal static bool Adds(CondOwner __instance, string __0, double __1) { if (__1 != 0.0 && !double.IsNaN(__1)) Set(__instance, __0, Math.Max(0.0, __instance.GetCondAmount(__0) + __1)); return false; }
        internal static bool Alt(Item __instance, string strImg) { WatchTests.Set(__instance, "strImgOverride", strImg ?? __instance.jid.strImg); return false; }
        internal static bool Calm() { return false; }
        internal static void InRoom(Vector2 __0, CondTrigger __1, List<CondOwner> __4) { if (cabin != null && Meets(cabin, __1)) __4.Add(cabin); }
        internal static bool Alone(ref IReadOnlyList<Ship> __result) { __result = new List<Ship>(); return false; }
        internal static bool Find(string __0, ref CondOwner __result) { __result = Aboard().FirstOrDefault(c => c.strID == __0); return false; }
    }

    // ---------------------------------------------------------------- the deck

    /// <summary>A condition at this much. As in the game, one at nothing is gone; but a gas figure stays, as the gas container keeps hold of it.</summary>
    private static void Set(CondOwner co, string cond, double amount)
    {
        Condition c;
        if (amount == 0.0 && !cond.StartsWith("StatGas", StringComparison.Ordinal) && cond != "StatVolume") { co.mapConds.Remove(cond); return; }
        if (!co.mapConds.TryGetValue(cond, out c)) { co.mapConds[cond] = c = Cond(cond, 0.0); c.bPersists = DataHandler.dictConds.ContainsKey(cond) && DataHandler.dictConds[cond].bPersists; }
        c.fCount = amount;
    }

    /// <summary>Gives a thing the game's own gas container, with this in it, brought to its pressure by the game's own step.</summary>
    private static CondOwner Holds(CondOwner co, double volume, double temp, double rating, params object[] gas)
    {
        foreach (string g in Gases) { Set(co, "StatGasMol" + g, 0.0); Set(co, "StatGasPp" + g, 0.0); }
        Set(co, "StatGasPressure", 0.0); Set(co, "StatVolume", volume); Set(co, "StatGasTemp", temp);
        if (rating > 0.0) Set(co, "StatGasPressureMax", rating);
        foreach (string gone in new[] { "IsGasRequiresInit", "IsGasMolChanged", "IsGasContCarving", "IsGasRequiresCleaning" }) co.mapConds.Remove(gone);
        GasContainer g0 = WatchTests.Alive<GasContainer>();
        g0.mapGasMols1 = new Dictionary<string, double> { { "StatGasMolTotal", 0.0 } }; g0.mapDGasMols = new Dictionary<string, double>();
        WatchTests.Set(g0, "co", co); WatchTests.Set(g0, "bRequiresInit", false);
        g0.CachedBorderCOs = new Dictionary<Vector2, List<CondOwner>>();
        WatchTests.Set(co, "_gasContainerComponentReference", g0);
        co.mapInfo = new Dictionary<string, string>();
        g0.RefreshGasConditionCache();
        for (int i = 0; i < gas.Length; i += 2) g0.mapDGasMols["StatGasMol" + gas[i]] = Convert.ToDouble(gas[i + 1]);
        co.GasChanged = true;
        g0.Run();
        return co;
    }
    private static object[] Air(double volume, double o2 = 21.0, double n2 = 80.0) { return new object[] { "O2", o2 * volume / GasR / 295.0, "N2", n2 * volume / GasR / 295.0 }; }

    /// <summary>A ship with one room of ordinary air, this big.</summary>
    private static void Cabin(double volume, int quarter, params object[] air)
    {
        Deck.Clear(); Inside.Clear(); Built.Clear(); Said.Clear(); Items.Clear(); grid = null; cabin = null;
        now = 1e6; Time(0.0); faces = quarter; corner = new Vector2(50, 50);
        ship = EmptyShip(); WatchTests.Set(ship, "_fluidMass", 0.0);
        CondOwner r = Part("Compartment", 50, 50);
        cabin = Holds(r, volume, 295.0, 0.0, air.Length > 0 ? air : Air(volume));
    }
    /// <summary>The deck tile a machine's tile is on, counted from its top left one, right and down.</summary>
    private static Vector2 Tile(double right, double down)
    {
        int c = faces == 0 ? 1 : faces == 2 ? -1 : 0, s = faces == 1 ? 1 : faces == 3 ? -1 : 0;
        return new Vector2((float)(corner.x + c * right + s * down), (float)(corner.y + s * right - c * down));
    }

    private static CondOwner Bottled(double right, double down, double volume, params object[] gas)
    {
        Vector2 at = Tile(right, down);
        CondOwner v = Holds(Part("ItmTsTank1x2Gas", at.x, at.y), volume, 295.0, 41400.0, gas);
        Stand(v, at);
        return v;
    }

    private static GasPump pump;
    private static CondOwner Machine(bool gas, string form = "")
    {
        Vector2 mid = gas ? Tile(1.0, 2.5) : Tile(0.0, 1.5);
        return Runs(Part((gas ? "ItmTsExtractor" : "ItmTsOxygen") + form, mid.x, mid.y, faces));
    }
    /// <summary>Sets a machine going as the game does when it is put in: its pump, from its own definition.</summary>
    private static CondOwner Runs(CondOwner co)
    {
        foreach (string c in co.mapConds.Keys.ToArray()) if (co.mapConds[c].fCount == 0.0) co.mapConds.Remove(c);
        co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>> { { "Panel A", new Dictionary<string, string>(DataHandler.dictGUIPropMaps["TsExtractor"]) } };
        co.mapInfo = new Dictionary<string, string>();
        Item it = WatchTests.Alive<Item>(); it.jid = DataHandler.dictItemDefs[DataHandler.dictCOs[co.strCODef].strItemDef];
        WatchTests.Set(it, "strImgOverride", it.jid.strImg);
        Items[co] = it;
        string line = DataHandler.dictCOs[co.strCODef].aUpdateCommands.FirstOrDefault(c => c.StartsWith("GasRespire2,", StringComparison.Ordinal));
        pump = null;
        if (line == null) return co;
        JsonGasRespire gr = DataHandler.dictGasRespires[line.Split(',')[1]];
        pump = WatchTests.Alive<GasPump>();
        foreach (var f in new Dictionary<string, object> { { "co", co }, { "gr", gr }, { "ctA", DataHandler.dictCTs[gr.strCTA] }, { "ctB", DataHandler.dictCTs[gr.strCTB] }, { "ctSignalMain", DataHandler.dictCTs[gr.strSignalCTMain] },
            { "bRespire", true }, { "strCOKey", line.Split(',')[2] }, { "fTimeOfLastSignalCheck", now }, { "bUpdateRemote", true }, { "_lastActivePump", -1e9 }, { "_lastActivePumpAir", -1e9 } }) WatchTests.Set(pump, f.Key, f.Value);
        return co;
    }
    private static string[] settings;
    private static string[] Settings { get { return settings ?? (settings = DataHandler.dictConds.Keys.Where(k => k.StartsWith("IsTsRegulator", StringComparison.Ordinal)).ToArray()); } }

    private static readonly MethodInfo pumpFrame = typeof(GasPump).GetMethod("Update", Any);
    /// <summary>This much game time in frames of this length: the pump's own Update.</summary>
    private static void Goes(double seconds, double frame = 1.0) { for (double t = 0; t < seconds - 1e-9; t += frame) { Time(frame); pumpFrame.Invoke(pump, null); } }

    private static double Mol(CondOwner c, string gas) { return c.GetCondAmount("StatGasMol" + gas); }
    private static double Kpa(CondOwner c) { return c.GetCondAmount("StatGasPressure"); }
    private static double Mols(CondOwner c) { return Gases.Sum(g => Mol(c, g)); }
    private static string Lamp(CondOwner co) { return Items[co].ImgOverride.Substring(co.HasCond("IsTsExtractor") ? "ItmTsExtractor".Length : "ItmTsOxygen".Length); }
    private static string RowOf(CondOwner co, string label)
    {
        foreach (object row in (System.Collections.IEnumerable)extractors.GetMethod("Rows", Any).Invoke(null, new object[] { co }))
            if ((string)row.GetType().GetField("Label").GetValue(row) == label) return ((Func<string>)row.GetType().GetField("Value").GetValue(row))();
        return null;
    }
    private static void Valve(CondOwner co, string setting) { foreach (string s in Settings) Set(co, s, s == "IsTsRegulator" + setting ? 1.0 : 0.0); }
    private static bool Alike(double got, double want, double rel = 1e-9) { return Math.Abs(got - want) <= Math.Abs(want) * rel + 1e-9; }

    /// <summary>The menu items on offer for a product, and picking the one there is.</summary>
    private static string[] Offered(CondOwner co, char product)
    {
        return DataHandler.dictCOs[co.strCODef].aInteractions.Where(a => a.StartsWith("ACTTsProduct" + product, StringComparison.Ordinal) && DataHandler.dictCTs[DataHandler.dictInteractions[a].CTTestThem].Triggered(co, null, false)).ToArray();
    }
    private static void Picks(CondOwner co, char product)
    {
        Interaction ia = (Interaction)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Interaction));
        ia.strName = Offered(co, product).Single(); ia.objThem = co;
        extractors.GetMethod("Done", Any).Invoke(null, new object[] { ia });
    }
    private static void SetTo(CondOwner co, char product, string gas) { for (int i = 0; i < 6 && !Offered(co, product)[0].EndsWith(product + gas, StringComparison.Ordinal); i++) Picks(co, product); }

    /// <summary>A save and a load, or a change of form: a new thing of that form, with what the game carries over (every condition for a save, CondOwner.GetJSONSave; the lasting ones for a change, CondOwner.ModeSwitch).</summary>
    private static CondOwner Again(CondOwner was, string form, bool saved)
    {
        Dictionary<string, double> kept = was.mapConds.Values.Where(c => saved || c.bPersists).ToDictionary(c => c.strName, c => c.fCount);
        CondOwner co = Runs(Part(form, was.tf.position.x, was.tf.position.y, faces));
        if (saved) co.mapConds.Clear();
        foreach (KeyValuePair<string, double> k in kept) Set(co, k.Key, k.Value);
        return co;
    }

    // ---------------------------------------------------------------- the scenes

    private static void Extracting()
    {
        Console.WriteLine("The oxygen extractor and the gas extractor, in the game's own pump and gas");
        extractors = torch.GetType("Torchship.Extractors", true);
        Harmony mods = new Harmony("test.extractors"), stand = new Harmony("test.extracting");
        foreach (string t in new[] { "Extractors+StepPatch", "FittingLookup", "FittingRespire" })
        {
            string bad = null; int n = 0;
            try { n = mods.CreateClassProcessor(torch.GetType("Torchship." + t, true)).Patch().Count; } catch (Exception e) { bad = (e.InnerException ?? e).Message; }
            Check("Harmony fits " + t + " to its routine", bad == null && n == 1, bad ?? n.ToString());
        }
        Func<string, HarmonyMethod> with = name => new HarmonyMethod(typeof(ExtractorStubs).GetMethod(name, Any));
        stand.Patch(AccessTools.PropertyGetter(typeof(CondOwner), "Item"), with("ItemOf"));
        stand.Patch(AccessTools.Method(typeof(CondOwner), "AddCondAmount", new[] { typeof(string), typeof(double), typeof(double), typeof(float) }), with("Adds"));
        stand.Patch(typeof(Item).GetMethods(Any).Single(m => m.Name == "SetAlt" && m.GetParameters().Length > 1), with("Alt"));
        stand.Patch(typeof(GasContainer).GetMethods(Any).Single(m => m.Name == "CheckPressureDifference" && !m.IsStatic), with("Calm"));
        // The room comes after whatever stands on the tile, as the game lists it, and before a fitting gives its own answer.
        HarmonyMethod room = with("InRoom"); room.priority = Priority.First;
        stand.Patch(typeof(Ship).GetMethods(Any).Single(m => m.Name == "GetCOsAtWorldCoords1"), null, room);
        stand.Patch(typeof(Ship).GetMethods(Any).Single(m => m.Name == "GetAllDockedShips"), with("Alone"));
        stand.Patch(typeof(Ship).GetMethods(Any).Single(m => m.Name == "GetCOByID"), with("Find"));
        try { OxygenScenes(); GasScenes(); FittingScenes(); RandomScenes(); }
        finally { stand.UnpatchSelf(); mods.UnpatchSelf(); cabin = null; Items.Clear(); }
    }

    private static void OxygenScenes()
    {
        const double gram = 0.001 / O2Kg;
        for (int q = 0; q < 4; q++)
        {
            Cabin(1e6, q);
            CondOwner ox = Machine(false), full = Bottled(0, 3, 0.2);
            double had = Mol(cabin, "O2"), n2 = Mol(cabin, "N2");
            Goes(3600);
            bool room = Alike(Mol(full, "O2"), 3600 * gram, 1e-3) && Mols(full) == Mol(full, "O2") && Alike(had - Mol(cabin, "O2"), Mol(full, "O2"), 1e-6) && Mol(cabin, "N2") == n2 && Lamp(ox) == "On";
            string said = RowOf(ox, "Doing");
            CondOwner mixed = Bottled(0, 0, 1.0, "O2", 400.0, "N2", 1200.0, "CO2", 60.0);
            had = Mol(full, "O2"); double cabinHad = Mol(cabin, "O2");
            Goes(600);
            Check("oxygen extractor, turned " + 90 * q + ": an hour of cabin air puts 3.6 kg of oxygen, and nothing else, in the bottle on its ring (\"" + said + "\"); a bottle stood at its nozzle is drawn from instead, at 4 g/s, and only its oxygen",
                room && Alike(Mol(full, "O2") - had, 600 * 4 * gram, 1e-6) && Alike(400.0 - Mol(mixed, "O2"), 600 * 4 * gram, 1e-6) && Mol(mixed, "N2") == 1200.0 && Mol(mixed, "CO2") == 60.0 && Mol(cabin, "O2") == cabinHad,
                room + " " + Mol(full, "O2") + " " + had + " " + Mol(mixed, "O2") + " " + Lamp(ox) + " " + said);
        }
        // The same hour in a small room, a second at a time, in frames, and in fast time.
        double[] got = new[] { 1.0, 0.25, 7.5, 30.0, 90.0, 3600.0 }.Select(frame => { Cabin(60.0, 0); Machine(false); CondOwner b = Bottled(0, 3, 0.2); Goes(3600, frame); return Mol(b, "O2"); }).ToArray();
        Check("a small room drawn down for an hour: the same total at a second a step, four steps a second, and in fast time to an hour a step", got[0] > 20.0 && got.All(g => Alike(g, got[0], 1e-6)), string.Join(", ", got.Select(g => g.ToString("R")).ToArray()));

        Cabin(60.0, 0); CondOwner m = Machine(false);
        double all = Mols(cabin), oxygen = Mol(cabin, "O2");
        Goes(1000);
        Check("no vessel at either end: it takes from the room and gives back to the room, runs green, and the air is as it was", Lamp(m) == "On" && Alike(Mols(cabin), all, 1e-9) && Alike(Mol(cabin, "O2"), oxygen, 1e-9), Lamp(m) + " " + Mol(cabin, "O2") + " " + oxygen);
        CondOwner source = Bottled(0, 0, 0.1, "O2", 5.0, "N2", 5.0);
        Goes(600);
        Check("a bottle at the nozzle and none on the ring: its oxygen goes into the room, all but the last tenth of a kPa, and then it stops, its lamp out: \"" + RowOf(m, "Doing") + "\"", source.GetCondAmount("StatGasPpO2") < 0.1 && Mol(source, "O2") > 0.0 && Mol(source, "N2") == 5.0 && Lamp(m) == "" && RowOf(m, "Doing") == "no oxygen at its intake" && Alike(Mol(cabin, "O2") + Mol(source, "O2"), oxygen + 5.0, 1e-9), Mol(source, "O2") + " " + Lamp(m));
        Cabin(60.0, 0, "N2", 2000.0); m = Machine(false); Bottled(0, 3, 0.2);
        Goes(60);
        Check("no oxygen in the room: nothing moves and the lamp is out", Lamp(m) == "" && RowOf(m, "Doing") == "no oxygen at its intake" && Mol(cabin, "N2") == 2000.0, RowOf(m, "Doing"));

        Cabin(1e6, 0); m = Machine(false); CondOwner into = Bottled(0, 3, 0.001);
        Bottled(0, 0, 50.0, "O2", 100000.0);
        Goes(3600);
        Check("no valve: it does not know the bottle is full and presses on past its rating (" + (Kpa(into) / 41400.0).ToString("0.0") + " times it)", Kpa(into) > 41400.0 * 2.0 && Lamp(m) == "On", Kpa(into).ToString());
        foreach (string setting in new[] { "300kPa", "5MPa", "Rating" })
        {
            string key = Settings.FirstOrDefault(s => string.Equals(s, "IsTsRegulator" + setting, StringComparison.OrdinalIgnoreCase));
            if (key == null) { Check("the valve has the setting " + setting, false, string.Join(" ", Settings)); continue; }
            double most = setting == "300kPa" ? 300.0 : setting == "5MPa" ? 5000.0 : 41400.0;
            foreach (double frame in new[] { 1.0, 90.0 })
            {
                Cabin(1e6, 0); m = Machine(false); into = Bottled(0, 3, 0.01); source = Bottled(0, 0, 50.0, "O2", 100000.0);
                Valve(m, key.Substring("IsTsRegulator".Length));
                Goes(18000, frame);
                bool there = Kpa(into) <= most * (1 + 1e-9) && Kpa(into) > most * 0.97 && Lamp(m) == "Stop" && RowOf(m, "Doing").StartsWith("STOPPED", StringComparison.Ordinal) && Alike(100000.0 - Mol(source, "O2"), Mol(into, "O2"), 1e-6);
                double was = Kpa(into);
                into.GasContainer.mapDGasMols["StatGasMolO2"] = -Mol(into, "O2") / 2; into.GasChanged = true; into.GasContainer.Run();
                Goes(frame, frame);
                Check("with a pressure valve at " + setting + ", steps of " + frame + " s: it stops at " + was.ToString("0") + " kPa, amber, and goes on when the bottle is drawn from", there && Lamp(m) == "On", was + " " + Lamp(m) + " " + RowOf(m, "Doing"));
            }
        }

        // The knob, the sensor, and a time skip.
        Cabin(1e6, 0); m = Machine(false); into = Bottled(0, 3, 0.2);
        Action<string> knob = k => { m.mapGUIPropMaps["Panel A"]["nKnobBus"] = k; pump.bUpdateRemote = true; };
        Func<double> gives = () => { double before = Mol(into, "O2"); Goes(10); return Mol(into, "O2") - before; };
        knob("0"); double off = gives(); string saidOff = RowOf(m, "Doing"); knob("2"); double on = gives(); knob("1"); double auto = gives();
        Check("the panel's knob: off gives nothing (\"" + saidOff + "\"), on runs, and auto with no sensor picked runs", off == 0.0 && saidOff == "switched off" && Alike(on, 10 * gram, 1e-3) && Alike(auto, 10 * gram, 1e-3), off + " " + on + " " + auto);
        CondOwner sensor = Part("ItmBattery02", 70, 70); Stand(sensor, new Vector2(70, 70));
        m.mapGUIPropMaps["Panel A"]["strInput01"] = sensor.strID; pump.bUpdateRemote = true;
        double quiet = gives(); string waits = RowOf(m, "Doing"); Set(sensor, "IsReadyPumpAir", 1.0); double alarm = gives(); Set(sensor, "IsReadyPumpAir", 0.0); double calm = gives();
        Check("a wall sensor picked: it runs while the sensor calls, and waits while it does not (\"" + waits + "\")", quiet == 0.0 && calm == 0.0 && Alike(alarm, 10 * gram, 1e-3) && waits == "waiting for its sensor" && Lamp(m) == "", quiet + " " + alarm + " " + calm);
        knob("2"); gives();
        double held = Mol(into, "O2"); Time(7200.0); pump.CatchUp(); pumpFrame.Invoke(pump, null);
        Check("a time skip as the game takes it (GasPump.CatchUp): nothing moves, as with a stock pump, and it goes on after", Mol(into, "O2") == held && Alike(gives(), 10 * gram, 1e-3), (Mol(into, "O2") - held).ToString());
    }

    private static void GasScenes()
    {
        for (int q = 0; q < 4; q++)
        {
            Cabin(1e6, q);
            CondOwner x = Machine(true), feed = Bottled(0, 0, 1.0, "N2", 6000.0, "O2", 3000.0, "CO2", 900.0, "H2SO4", 100.0), a = Bottled(2, 2, 0.5), b = Bottled(2, 3, 0.5), waste = Bottled(0, 5, 0.5);
            double air = Mols(cabin);
            Goes(100);
            Check("gas extractor, turned " + 90 * q + ": 800 mol in 100 s, the oxygen in the upper bottle on its right, the nitrogen in the lower, the rest in the bottle at the bottom (\"" + RowOf(x, "Products") + "\"; \"" + RowOf(x, "Doing") + "\"), and the room's air untouched",
                Alike(Mols(feed), 9200.0, 1e-6) && Alike(Mols(a), 240.0, 1e-6) && Alike(Mol(a, "O2"), 240.0, 1e-6) && Alike(Mols(b), 480.0, 1e-6) && Alike(Mol(b, "N2"), 480.0, 1e-6) && Alike(Mol(waste, "CO2"), 72.0, 1e-6) && Alike(Mol(waste, "H2SO4"), 8.0, 1e-6)
                && Mols(cabin) == air && Lamp(x) == "On", Mols(feed) + " " + Mols(a) + " " + Mols(b) + " " + Mols(waste) + " " + Lamp(x));
        }
        CondOwner m, from, upper, lower, rest;
        Cabin(500.0, 0); m = Machine(true); double had = Mols(cabin);
        Goes(60);
        Check("no vessel on its inlet: it stands idle, lamp out, and takes nothing from the room: \"" + RowOf(m, "Doing") + "\"", Lamp(m) == "" && Mols(cabin) == had && RowOf(m, "Doing") == "no vessel on its inlet", RowOf(m, "Doing"));
        from = Bottled(0, 0, 1.0, "N2", 60.0, "O2", 30.0, "CO2", 10.0);
        Goes(5); bool green = Lamp(m) == "On"; Goes(60);
        Check("no vessel on any outlet: products and waste go into the room, and an empty inlet vessel stops it: \"" + RowOf(m, "Doing") + "\"", green && Mols(from) < 1e-5 && Alike(Mols(cabin), had + 100.0, 1e-9) && Lamp(m) == "" && RowOf(m, "Doing") == "the inlet vessel is empty", Mols(from) + " " + RowOf(m, "Doing"));
        double[] fast = new[] { 1.0, 0.25, 60.0, 600.0 }.Select(frame => { Cabin(500.0, 0); Machine(true); Bottled(0, 0, 10.0, "N2", 9000.0, "O2", 1000.0); CondOwner p = Bottled(2, 2, 1.0); Goes(600, frame); return Mol(p, "O2"); }).ToArray();
        Check("ten minutes gives the same total at a second a step, four a second, and in fast time to ten minutes a step", Alike(fast[0], 480.0, 1e-6) && fast.All(f => Alike(f, fast[0], 1e-6)), string.Join(", ", fast.Select(f => f.ToString("R")).ToArray()));

        // The products' menu: all the way round, on each, one item offered at a time.
        Cabin(500.0, 0); m = Machine(true);
        List<string> round = new List<string>();
        for (int i = 0; i < 7; i++) { string[] offer = Offered(m, 'A'); round.Add(offer.Length == 1 ? offer[0].Substring("ACTTsProductA".Length) : offer.Length + " offered"); Picks(m, 'A'); }
        Check("product A's menu: one item at a time, " + string.Join(", ", round.ToArray()) + "; product B's stays where it was", round.SequenceEqual(new[] { "O2", "CO2", "CH4", "NH3", "Off", "N2", "O2" }) && Offered(m, 'B').SequenceEqual(new[] { "ACTTsProductBN2" }));
        Cabin(500.0, 0); m = Machine(true); SetTo(m, 'B', "O2");
        from = Bottled(0, 0, 1.0, "N2", 600.0, "O2", 300.0); upper = Bottled(2, 2, 0.5); lower = Bottled(2, 3, 0.5); rest = Bottled(0, 5, 0.5);
        Goes(10);
        Check("the same gas on both: all of it to A", Alike(Mol(upper, "O2"), 80.0 / 3.0, 1e-6) && Mols(lower) == 0.0 && Alike(Mol(rest, "N2"), 160.0 / 3.0, 1e-6), Mols(upper) + " " + Mols(lower) + " " + Mols(rest));
        SetTo(m, 'A', "Off"); SetTo(m, 'B', "Off"); had = Mols(rest); double hadA = Mols(upper);
        Goes(10);
        Check("both off: all of it to the waste ring", Alike(Mols(rest) - had, 80.0, 1e-6) && Mols(upper) == hadA && Mols(lower) == 0.0 && RowOf(m, "Products") == "A off, B off", RowOf(m, "Products"));

        // Saves and changes of form.
        Cabin(500.0, 0); m = Machine(true); SetTo(m, 'A', "CH4"); SetTo(m, 'B', "NH3"); Valve(m, "300kPa");
        Func<CondOwner, bool> same = c => (string)RowOf(c, "Products") == "A methane, B ammonia" && c.HasCond("IsTsRegulator300kPa");
        CondOwner loaded = Again(m, "ItmTsExtractor", true), dark = Again(loaded, "ItmTsExtractorOff", false), packed = Again(dark, "ItmTsExtractorOffLoose", false), broken = Again(packed, "ItmTsExtractorDmgLoose", false), mended = Again(broken, "ItmTsExtractorOffLoose", false), fitted = Again(mended, "ItmTsExtractorOff", false), lit = Again(fitted, "ItmTsExtractor", false);
        Check("set to methane and ammonia with a valve on: the same after a save and load, off, unscrewed, broken, mended, refitted and switched on", new[] { m, loaded, dark, packed, broken, mended, fitted, lit }.All(same) && Offered(lit, 'A').SequenceEqual(new[] { "ACTTsProductACH4" }) && Offered(packed, 'A').Length == 0 && Offered(dark, 'B').Length == 1,
            string.Join("; ", new[] { m, loaded, dark, packed, broken, mended, fitted, lit }.Select(c => RowOf(c, "Products") + " " + c.HasCond("IsTsRegulator300kPa")).ToArray()));
        from = Bottled(0, 0, 1.0, "CH4", 100.0, "NH3", 200.0, "CO2", 500.0); upper = Bottled(2, 2, 10.0); lower = Bottled(2, 3, 10.0); rest = Bottled(0, 5, 10.0);
        Goes(10);
        Check("  and it sorts by them", Alike(Mol(upper, "CH4"), 10.0, 1e-6) && Alike(Mols(upper), 10.0, 1e-6) && Alike(Mol(lower, "NH3"), 20.0, 1e-6) && Alike(Mol(rest, "CO2"), 50.0, 1e-6), Mols(upper) + " " + Mols(lower) + " " + Mols(rest));
        CondOwner o2 = Machine(false); Valve(o2, "300kPa");
        Check("the oxygen extractor keeps its valve the same way", Again(Again(o2, "ItmTsOxygenOffLoose", false), "ItmTsOxygen", false).HasCond("IsTsRegulator300kPa"));

        // One valve for the three outlets.
        foreach (int which in new[] { 0, 1, 2 })
        {
            Cabin(500.0, 0); m = Machine(true); Valve(m, "300kPa");
            from = Bottled(0, 0, 1.0, "N2", 4000.0, "O2", 4000.0, "CO2", 4000.0);
            CondOwner[] outs = { Bottled(2, 2, which == 0 ? 0.1 : 50.0), Bottled(2, 3, which == 1 ? 0.1 : 50.0), Bottled(0, 5, which == 2 ? 0.1 : 50.0) };
            Goes(600);
            double moved = 12000.0 - Mols(from), into = outs.Sum(o => Mols(o));
            string name = new[] { "product A", "product B", "waste" }[which], doing = RowOf(m, "Doing");
            Goes(60);
            Check("a valve at 300 kPa and " + name + "'s bottle full: all three stop, amber, \"" + doing + "\"; the others are nowhere near it", Lamp(m) == "Stop" && doing == "STOPPED: " + name + " is at the valve's setting" && Kpa(outs[which]) <= 300.0 * (1 + 1e-9) && Kpa(outs[which]) > 290.0
                && outs.Where((o, i) => i != which).All(o => Kpa(o) < 5.0) && Alike(moved, into, 1e-6), string.Join(", ", outs.Select(Kpa).Select(k => k.ToString("0.0")).ToArray()) + " " + Lamp(m) + " " + doing);
        }
        Cabin(50.0, 0); m = Machine(true); Valve(m, "150kPa"); Bottled(0, 0, 5.0, "N2", 50000.0);
        Goes(3600);
        Check("a valve at 150 kPa with no vessel on the outlets: it guards the room, and stops there (" + Kpa(cabin).ToString("0.0") + " kPa)", Kpa(cabin) <= 150.0 * (1 + 1e-9) && Kpa(cabin) > 149.0 && Lamp(m) == "Stop", Kpa(cabin) + " " + Lamp(m));
    }

    /// <summary>Through Torchship's own fittings: a coupler on the inlet, a vent target under an outlet, open and shut.</summary>
    private static void FittingScenes()
    {
        Cabin(500.0, 0);
        CondOwner m = Machine(true);
        Vector2 inlet = Tile(0, 0), waste = Tile(0, 5);
        CondOwner cross = Part("ItmTsCouplerCross", inlet.x, inlet.y); Stand(cross, inlet);
        foreach (int i in new[] { 1, 2, 3 }) Set(cross, "IsTsTapOpen" + i, i == 1 ? 1.0 : 0.0);
        CondOwner west = Bottled(-1, 0, 1.0, "N2", 500.0, "O2", 500.0), east = Bottled(1, 0, 1.0, "N2", 500.0, "O2", 500.0);
        CondOwner vent = Part("ItmTsVentTarget", waste.x, waste.y, 2); Stand(vent, waste);
        double air = Mols(cabin);
        Goes(10);
        Check("a coupler on its inlet, one tap open: it draws from the bottle on that port alone, and gives to the room", Alike(Mols(west), 920.0, 1e-6) && Mols(east) == 1000.0 && Alike(Mols(cabin), air + 80.0, 1e-6), Mols(west) + " " + Mols(east) + " " + (Mols(cabin) - air) + " " + RowOf(m, "Doing"));
        west.GasContainer.mapDGasMols["StatGasMolCO2"] = 1000.0; west.GasChanged = true; west.GasContainer.Run();
        double before = Mols(west); air = Mols(cabin);
        Goes(10);
        Check("a vent target under the waste ring that has no outside behind it: nothing moves and no gas is lost: \"" + RowOf(m, "Doing") + "\"", Mols(west) == before && Mols(cabin) == air && RowOf(m, "Doing") == "waste leads nowhere" && Lamp(m) == "", Mols(west) + " " + before + " " + RowOf(m, "Doing"));
        // The outside, two tiles past the vent target.
        Vector2 past = vent.GetPos("TsOutside");
        outside = Holds(Part("Compartment", past.x, past.y), 1e51, 3.0, 0.0);
        Room was = PeroxideRun.room;
        PeroxideRun.room = new_Room(outside);
        Inside.Add(Key(past.x, past.y));
        Goes(10);
        double lost = 80.0 * 1000.0 / before;
        Check("  and with the ship's outside behind it: the waste goes overboard and the products stay", Alike(before - Mols(west), 80.0, 1e-6) && Alike(Mols(cabin) - air, 80.0 - lost, 1e-6) && Lamp(m) == "On", (before - Mols(west)) + " " + (Mols(cabin) - air) + " " + RowOf(m, "Doing"));
        PeroxideRun.room = was;
    }
    private static Room new_Room(CondOwner co)
    {
        Room r = (Room)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Room));
        foreach (FieldInfo f in typeof(Room).GetFields(Any)) if (f.FieldType == typeof(CondOwner) && !f.IsStatic) f.SetValue(r, co); else if (f.FieldType == typeof(bool) && f.Name.IndexOf("void", StringComparison.OrdinalIgnoreCase) >= 0) f.SetValue(r, true);
        return r;
    }

    /// <summary>Moles in, moles out: any mixture, sizes, settings, vessels there or not, and steps.</summary>
    private static void RandomScenes()
    {
        System.Random rnd = new System.Random(20);
        List<string> wrong = new List<string>();
        int stopped = 0, ran = 0, empty = 0;
        for (int run = 0; run < 400; run++)
        {
            bool gas = run % 2 == 0;
            Cabin(20.0 + rnd.NextDouble() * 500.0, rnd.Next(4));
            CondOwner m = Machine(gas);
            object[] mix = Gases.Where(g => rnd.Next(2) == 0).SelectMany(g => new object[] { g, Math.Pow(10.0, rnd.NextDouble() * 6.0 - 2.0) }).ToArray();
            List<CondOwner> there = new List<CondOwner> { cabin };
            CondOwner source = null;
            if (gas || rnd.Next(3) > 0) there.Add(source = Bottled(0, 0, 0.5 + rnd.NextDouble() * 5.0, mix));
            CondOwner[] outs = (gas ? new[] { new[] { 2, 2 }, new[] { 2, 3 }, new[] { 0, 5 } } : new[] { new[] { 0, 3 } }).Select(p => rnd.Next(4) == 0 ? null : Bottled(p[0], p[1], 0.02 + rnd.NextDouble() * 5.0)).ToArray();
            there.AddRange(outs.Where(o => o != null));
            string[] on = { "O2", "N2" };
            if (gas) { on = new[] { MenuGases[rnd.Next(6)], MenuGases[rnd.Next(6)] }; SetTo(m, 'A', on[0]); SetTo(m, 'B', on[1]); }
            string setting = rnd.Next(2) == 0 ? null : Settings[rnd.Next(Settings.Length)];
            if (setting != null) Valve(m, setting.Substring("IsTsRegulator".Length));
            Dictionary<string, double> before = Gases.ToDictionary(g => g, g => there.Sum(c => Mol(c, g)));
            double frame = Math.Pow(10.0, rnd.NextDouble() * 3.0 - 0.5);
            Goes(frame * 40, frame);
            foreach (string g in Gases) { double after = there.Sum(c => Mol(c, g)); if (!Alike(after, before[g], 1e-9)) wrong.Add("run " + run + ": " + g + " " + before[g] + " to " + after); }
            if (there.Any(c => Gases.Any(g => Mol(c, g) < 0.0))) wrong.Add("run " + run + ": less than nothing");
            if (outs[0] != null && Mols(outs[0]) != Mol(outs[0], gas ? on[0] == "Off" ? "O2" : on[0] : "O2")) wrong.Add("run " + run + ": A is not pure");
            if (gas && outs[1] != null && Mols(outs[1]) != (on[1] == "Off" ? 0.0 : Mol(outs[1], on[1]))) wrong.Add("run " + run + ": B is not pure");
            double most = setting == null ? double.PositiveInfinity : SettingOf(setting);
            if (outs.Any(o => o != null && Kpa(o) > most * (1.0 + 1e-6))) wrong.Add("run " + run + ": past the valve's " + most + " kPa: " + outs.Where(o => o != null).Max(o => Kpa(o)));
            if (Lamp(m) == "Stop") { stopped++; if (setting == null) wrong.Add("run " + run + ": stopped with no valve"); } else if (Lamp(m) == "On") ran++; else empty++;
        }
        Check("400 set up at random, half of each: rooms, vessels there or not, mixtures, products, valves, turns and steps from a third of a second to five minutes: every gas adds up to what it was, products are pure, no valve is passed (" + ran + " still running, " + stopped + " stopped by the valve, " + empty + " out of gas)",
            wrong.Count == 0 && ran > 50 && stopped > 30 && empty > 20, wrong.Count + ": " + string.Join("; ", wrong.Take(6).ToArray()));
    }
    private static double SettingOf(string cond)
    {
        Type stops = torch.GetType("Torchship.FittingModel", true);
        foreach (object s in (Array)stops.GetField("Stops", Any).GetValue(null)) if ("IsTsRegulator" + s.GetType().GetField("Key", Any).GetValue(s) == cond) return (double)s.GetType().GetMethod("Setting", Any).Invoke(s, new object[] { 41400.0 });
        return double.NaN;
    }

    // ---------------------------------------------------------------- where they go

    /// <summary>Their tiles, written out again: # solid, o left open for a bottle, . not its own; and the tile with the socket.</summary>
    private static readonly Dictionary<string, object[]> Extracts = new Dictionary<string, object[]> { { "Oxygen", new object[] { "o/#/#/o", 0, 2 } }, { "Extractor", new object[] { "o../##./##o/##o/##./o..", 0, 4 } } };

    private static void Extracted()
    {
        foreach (KeyValuePair<string, object[]> s in Extracts)
        {
            string name = "ItmTs" + s.Key; string[] rows = ((string)s.Value[0]).Split('/');
            int w = rows[0].Length, h = rows.Length, bottles = 0, solid = 0; List<string> wrong = new List<string>();
            for (int q = 0; q < 4; q++)
            {
                Action<string, bool> must = (what, ok) => { if (!ok) wrong.Add("turned " + 90 * q + ": " + what); };
                Hull(q, false);
                Laying part = Ready(name, 2, -2);
                must("does not go in", Fits(part));
                // Whatever stands in and round it: only its own case minds.
                for (int r = -1; r <= h; r++)
                    for (int c = -1; c <= w; c++)
                    {
                        bool own = r >= 0 && r < h && c >= 0 && c < w && rows[r][c] == '#';
                        Stamp(At(2 + c, -2 - r), "TILFixtureAdds", 1);
                        must("a fixture at " + c + "," + r, Fits(part) == !own);
                        Stamp(At(2 + c, -2 - r), "TILFixtureAdds", -1);
                        if (own) solid++;
                    }
                // Bottles first and then the machine, and the other way about.
                List<Laying> stood = new List<Laying>();
                for (int r = 0; r < h; r++) for (int c = 0; c < w; c++) if (rows[r][c] == 'o') stood.Add(Ready("ItmRTAN2", 2 + c, -2 - r));
                foreach (Laying b in stood) { must("no bottle before it", Fits(b)); Lay(b, true); }
                must("does not go in round its bottles", Fits(part));
                foreach (Laying b in stood) Lay(b, false);
                Lay(part, true);
                must("goes in twice", !Fits(part));
                foreach (Laying b in stood) { must("no bottle after it", Fits(b)); Lay(b, true); bottles++; }
                CondOwner co = Part(name, Spot(part.X, part.Y).x, Spot(part.X, part.Y).y, q);
                Func<string, string> point = p => { Vector2 v = co.GetPos(p); return Key(v.x, v.y); };
                Func<int, int, string> tile = (c, r) => { Vector2 v = Spot(2 + c, -2 - r); return Key(v.x, v.y); };
                List<string> ends = co.mapPoints.Keys.Where(p => p.StartsWith("Gas", StringComparison.Ordinal)).Select(point).ToList(), open = new List<string>();
                for (int r = 0; r < h; r++) for (int c = 0; c < w; c++)
                    {
                        if (rows[r][c] == 'o') open.Add(tile(c, r));
                        must("walkable at " + c + "," + r, rows[r][c] == 'o' || At(2 + c, -2 - r).bPassable == (rows[r][c] != '#'));
                    }
                must("its rings are not on its open tiles", ends.OrderBy(e => e).SequenceEqual(open.OrderBy(e => e)));
                must("its power at " + point("PowerA"), point("PowerA") == tile((int)s.Value[1], (int)s.Value[2]));
                must("no conduit there", Fits(Ready("ItmConduit00", 2 + (int)s.Value[1], -2 - (int)s.Value[2])));
                Lay(part, false);
                must("not out and in again with its bottles standing", Fits(part));
            }
            Check(name + " (" + s.Value[0] + "), turned four ways: solid on its " + solid / 4 + " case tiles alone; a bottle goes on each of its " + bottles / 4 + " open tiles, before it or after, and one stands on every ring; a conduit reaches its socket; it comes out and goes back round its bottles", wrong.Count == 0, string.Join("; ", wrong.Take(8).ToArray()));
        }
    }
}
