// The peroxide generator running: Torchship's own code as built, hooked by the real Harmony into the game's own Powered (Run,
// Recharge, UsePower, GatherPower), over steps of any length. Stood in for: the ship and its things are bare objects made from
// the mod's definitions, placed on a small deck kept here; which form a part is swapped to is only noted; what the condenser's
// radiator sheds is a number set here (the sum itself is checked in Torch/Tests). The Ship's Water mod is stood in for by the
// few lines below, written for this; with SHIPSWATER_DLL set to the real one's path, its routine is looked up there too. Run by
// tools/torchship-tests.sh.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace ShipsWater
{
    internal class Plugin : BepInEx.BaseUnityPlugin { }
    internal static class Balance
    {
        internal const string Holds = "StatTestCapacity";
        internal static bool Fails;
        internal static float TankCapacity(CondOwner tank) { if (Fails) throw new Exception("no settings"); return (float)tank.GetCondAmount(Holds); }
    }
}

internal static partial class PeroxideRun
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Fuel = "StatTsPeroxide", Stored = "StatPower";
    private static int passed, failed;
    private static Assembly torch;
    private static Type peroxide;

    private static void Check(string what, bool ok, string why = null)
    {
        if (ok) passed++; else failed++;
        Console.WriteLine((ok ? "  pass  " : "  FAIL  ") + what + (ok || why == null ? "" : ": " + why));
    }
    private static bool Near(double a, double b, double by = 1e-9) { return Math.Abs(a - b) <= by; }

    // ---------------------------------------------------------------- the deck

    private static readonly Dictionary<string, List<CondOwner>> Deck = new Dictionary<string, List<CondOwner>>();
    private static readonly HashSet<string> Inside = new HashSet<string>();        // tiles of the sealed room
    private static readonly HashSet<string> Built = new HashSet<string>();         // tiles with something in the way
    private static readonly List<Powered> Network = new List<Powered>();
    private static Tile conduit, wall, space;
    private static Dictionary<string, Tile> grid;                                   // real tiles, for the scene that lays its own conduits; else null
    private static string socket;                                                   // the tile the conduit runs to
    private static Room room;
    private static Ship ship;
    private static Condowner.Utils.Clock clock;
    private static double now, shed, warmth;
    private static bool realHeat;           // Ad Aspera's own Give runs too
    private static readonly List<string> Said = new List<string>(), Told = new List<string>();
    private static bool aside;                                                      // the log is kept in Told, not judged

    private static string Key(double x, double y) { return Math.Round(x) + "," + Math.Round(y); }
    private static bool Meets(CondOwner co, CondTrigger ct) { return ct == null || ct.aReqs.All(co.HasCond) && !(ct.aForbids ?? new string[0]).Any(co.HasCond); }

    private static class Stubs
    {
        internal static bool Here(Vector2 __0, CondTrigger __1, List<CondOwner> __4) { List<CondOwner> at; if (Deck.TryGetValue(Key(__0.x, __0.y), out at)) __4.AddRange(at.Where(c => Meets(c, __1))); return false; }
        internal static bool RoomAt(Vector2 __0, ref Room __result) { __result = Inside.Contains(Key(__0.x, __0.y)) ? room : null; return false; }
        internal static bool TileAt(float __0, float __1, ref Tile __result) { string k = Key(__0, __1); if (grid != null) { grid.TryGetValue(k, out __result); return false; } __result = Built.Contains(k) ? wall : k == socket ? conduit : null; return false; }
        internal static bool Index(Vector2 __0, ref int __result) { __result = (100 - (int)Math.Round(__0.y)) * 100 + (int)Math.Round(__0.x); return false; }
        internal static bool Listed(object __instance, ref List<CondOwner> __result) { CondTrigger t = (CondTrigger)__instance.GetType().GetField("test", Any).GetValue(__instance); __result = Aboard().Where(c => Meets(c, t)).ToList(); return false; }
        internal static bool Every(CondTrigger __0, ref List<CondOwner> __result) { __result = Aboard().Where(c => Meets(c, __0)).ToList(); return false; }
        internal static bool Ships(ref IEnumerable<Ship> __result) { __result = new List<Ship> { ship }; return false; }
        internal static bool Swap(CondOwner __0, string __1, ref CondOwner __result)
        {
            __0.strCODef = __1;
            __0.mapConds["IsPowerGen"] = Cond("IsPowerGen", __1.EndsWith("On") ? 1 : 0);
            __result = __0;
            return false;
        }
        internal static bool Sheds(ref double __result, ref string limit, ref Room room) { __result = shed; limit = "test"; room = null; return false; }
        internal static bool Warm(double __2) { warmth += __2; return realHeat; }
        internal static bool Gas(GasContainer __instance, string __0, double __1) { double had; __instance.mapGasMols1.TryGetValue("StatGasMol" + __0, out had); __instance.mapGasMols1["StatGasMol" + __0] = had + __1; return false; }
        internal static bool Gassy(GasContainer ____gasContainerComponentReference, ref GasContainer __result) { __result = ____gasContainerComponentReference; return false; }
        internal static bool Skip() { return false; }
        internal static bool Log(string strMsg) { Said.Add(strMsg); return false; }
    }

    private static IEnumerable<CondOwner> Aboard() { return Deck.Values.SelectMany(l => l).Distinct(); }

    private static Condition Cond(string name, double amount)
    {
        Condition c = (Condition)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Condition));
        c.strName = name; c.fCount = amount; c.fClampMax = float.MaxValue;
        foreach (FieldInfo f in typeof(Condition).GetFields(Any)) if (!f.IsStatic && f.GetValue(c) == null && f.FieldType == typeof(List<string>)) f.SetValue(c, new List<string>());
        return c;
    }

    /// <summary>A tile whose properties are these marks, for the game's own search along the conduits.</summary>
    private static Tile Laid(params string[] marks)
    {
        Tile t = WatchTests.Alive<Tile>();
        CondOwner props = WatchTests.Alive<CondOwner>();
        props.mapConds = marks.ToDictionary(m => m, m => Cond(m, 1.0));
        props.mapInfo = new Dictionary<string, string>();
        WatchTests.Set(props, "_objShip", ship);
        t.aConnectedPowerCOs = new List<Powered>();
        t.coProps = props;
        return t;
    }

    /// <summary>Lays conduits on these tiles, counted from the generator's left wall tile to its right and outwards, stands the battery at the last of them, and has the game work out what is connected.</summary>
    private static void Lay(int quarter, params int[][] path)
    {
        int rx = quarter == 0 ? 1 : quarter == 2 ? -1 : 0, ry = quarter == 1 ? 1 : quarter == 3 ? -1 : 0;
        Func<int, int, int[]> at = (right, up) => new[] { 50 + rx * right - ry * up, 50 + ry * right + rx * up };
        HashSet<string> conduits = new HashSet<string>(path.Select(p => at(p[0], p[1])).Select(p => Key(p[0], p[1])));
        HashSet<string> walls = new HashSet<string>(Enumerable.Range(-3, 8).Select(x => at(x, 0)).Select(p => Key(p[0], p[1])));
        grid = new Dictionary<string, Tile>();
        Tile empty = Laid();
        ship.nRows = 100;
        ship.aTiles = Enumerable.Repeat(empty, 100 * 100).ToList();
        ship.aPwrTiles = new List<Tile>(); ship.aPwrTilesOff = new List<Tile>();
        for (int x = 40; x <= 60; x++)
            for (int y = 40; y <= 60; y++)
            {
                string k = Key(x, y);
                Tile t = Laid((walls.Contains(k) ? new[] { "IsWall" } : new string[0]).Concat(conduits.Contains(k) ? DataHandler.dictLoot["TILPowerConduit"].GetAllLootNames().ToArray() : new string[0]).ToArray());
                t.Index = (100 - y) * 100 + x;
                ship.aTiles[t.Index] = grid[k] = t;
            }
        int[] end = at(path[path.Length - 1][0], path[path.Length - 1][1]);
        battery.tf.position = new Vector3(0f, 0f, 0f);
        Vector2 outlet = battery.GetPos("PowerOutput");
        battery.tf.position = new Vector3(end[0] - outlet.x, end[1] - outlet.y, 0f);
        Stand(battery, new Vector2(80, 80));                                // aboard, off the deck looked at here
        foreach (CondOwner co in Aboard()) if (co != gen) co.mapConds.Remove("IsPowerGen");
        TileUtils.GetPoweredTiles(ship);
    }

    // ---------------------------------------------------------------- the Ship's Water mod

    private const string Litres = "StatLiqH2O";
    private static Type waters;

    /// <summary>As when the game has just started, with this mod there or none.</summary>
    private static void Start(Type mod)
    {
        const string guid = "com.ostranauts.shipswater";
        BepInEx.Bootstrap.Chainloader.PluginInfos.Remove(guid);
        if (mod != null)
        {
            BepInEx.PluginInfo info = (BepInEx.PluginInfo)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(BepInEx.PluginInfo));
            WatchTests.Set(info, "<Instance>k__BackingField", System.Runtime.Serialization.FormatterServices.GetUninitializedObject(mod));
            BepInEx.Bootstrap.Chainloader.PluginInfos[guid] = info;
        }
        waters.GetField("looked", Any).SetValue(null, false);
        waters.GetField("capacity", Any).SetValue(null, null);
        Told.Clear();
    }

    /// <summary>A tank as that mod makes them, somewhere aboard: what it holds, what it can, and any marks more or less.</summary>
    private static CondOwner WaterTank(double held, double most, string more = null, string less = null)
    {
        CondOwner co = Part("ItmRTAN2", 80 + ids, 80);
        foreach (string mark in new[] { "IsVesselWater", more }) if (mark != null) co.mapConds[mark] = Cond(mark, 1.0);
        if (less != null) co.mapConds.Remove(less);
        co.mapConds[Litres] = Cond(Litres, held);
        co.mapConds[ShipsWater.Balance.Holds] = Cond(ShipsWater.Balance.Holds, most);
        Stand(co, co.tf.position);
        return co;
    }

    private static void Water(double full, double flat, double most)
    {
        waters = torch.GetType("Torchship.WaterTanks", true);
        const double rate = 0.01 * 0.2 * 0.58;          // litres a second at a fifth
        string into = "4.2 kg/h into the ship's tanks", over = "4.2 kg/h lost";
        Func<string> rows = () => { string a = Row(condenser, "Water"), b = Row(gen, "Water"); return a == b ? a : a + " and " + b; };
        // The same hour with and without the mod: fuel, power, oxygen and heat must not know the difference.
        Func<string> hour = () => { for (int i = 0; i < 100; i++) Gap(1.0); Gap(3500.0); return tank.GetCondAmount(Fuel) + " " + Stores + " " + O2 + " " + warmth + " " + Weight; };

        aside = true;
        Start(null); Set(0, full, flat, 0.0, most); Gap(1.0);
        CondOwner one = WaterTank(5.0, 200.0);
        string plain = hour();
        Check("without the Ship's Water mod: \"" + over + "\", nothing goes into anything, and not a word in the log", rows() == over && one.GetCondAmount(Litres) == 5.0 && Told.Count == 0, rows() + " " + string.Join("; ", Told.ToArray()));

        Start(typeof(ShipsWater.Plugin)); Set(0, full, flat, 0.0, most); Gap(1.0);
        one = WaterTank(5.0, 200.0);
        string with = hour();
        Check("with it: \"" + into + "\", 4.2 L in the hour", rows() == into && Near(one.GetCondAmount(Litres), 5.0 + 3600 * rate, 1e-9) && Told.Count == 0, rows() + " " + one.GetCondAmount(Litres));
        Check("  and the generator, its fuel, power, oxygen, heat and the ship's mass are the same as without", with == plain, with + " / " + plain);

        // The mod with its routine under another name.
        var made = AppDomain.CurrentDomain.DefineDynamicAssembly(new AssemblyName("Renamed"), System.Reflection.Emit.AssemblyBuilderAccess.Run).DefineDynamicModule("Renamed");
        var other = made.DefineType("ShipsWater.Balance", TypeAttributes.Class | TypeAttributes.Public);
        var il = other.DefineMethod("Capacity", MethodAttributes.Static | MethodAttributes.Public, typeof(float), new[] { typeof(CondOwner) }).GetILGenerator();
        il.Emit(System.Reflection.Emit.OpCodes.Ldc_R4, 200f); il.Emit(System.Reflection.Emit.OpCodes.Ret);
        other.CreateType();
        var plugin = made.DefineType("ShipsWater.Plugin", TypeAttributes.Class | TypeAttributes.Public, typeof(BepInEx.BaseUnityPlugin));
        Start(plugin.CreateType()); Set(0, full, flat, 0.0, most); Gap(1.0);
        one = WaterTank(5.0, 200.0);
        with = hour();
        Check("with the mod but its TankCapacity renamed: overboard, one line in the log, and all else the same", rows() == over && one.GetCondAmount(Litres) == 5.0 && Told.Count == 1 && Told[0].Contains("TankCapacity") && with == plain, rows() + " " + string.Join("; ", Told.ToArray()));

        Start(typeof(ShipsWater.Plugin)); Set(0, full, flat, 0.0, most); Gap(1.0);
        one = WaterTank(5.0, 200.0);
        ShipsWater.Balance.Fails = true;
        with = hour();
        ShipsWater.Balance.Fails = false;
        Check("with TankCapacity failing: the same", rows() == over && one.GetCondAmount(Litres) == 5.0 && Told.Count == 1 && with == plain, rows() + " " + Told.Count);
        aside = false;

        // Which tanks, and how much.
        Start(typeof(ShipsWater.Plugin)); Set(0, full, flat, 0.0, most); Gap(1.0); Gap(1.0);
        Check("no tank aboard: \"" + rows() + "\"", rows() == over + ": no tank");
        CondOwner[] not = { WaterTank(0.0, 200.0, "IsDamaged"), WaterTank(0.0, 200.0, null, "IsInstalled"), WaterTank(0.0, 200.0, "IsVesselWasteWater", "IsVesselWater") };
        Gap(3600.0);
        Check("a broken tank, a loose one and one for waste water get nothing and do not count", rows() == over + ": no tank" && not.All(t => t.GetCondAmount(Litres) == 0.0), rows());
        CondOwner brim = WaterTank(200.0, 200.0), more = WaterTank(300.0, 200.0);
        Gap(3600.0);
        Check("a full one, and one with more in it than it holds, are left as they are: \"" + rows() + "\"", rows() == over + ": tanks full" && brim.GetCondAmount(Litres) == 200.0 && more.GetCondAmount(Litres) == 300.0);
        CondOwner part = WaterTank(199.5, 200.0), roomy = WaterTank(0.0, 10.0);
        Gap(1000.0);
        Check("one with half a litre of room is filled first, and the next takes the rest", Near(part.GetCondAmount(Litres), 200.0, 1e-9) && Near(roomy.GetCondAmount(Litres), 1000 * rate - 0.5, 1e-9) && rows() == into, part.GetCondAmount(Litres) + " " + roomy.GetCondAmount(Litres));
        double burnt = tank.GetCondAmount(Fuel);
        Gap(36000.0);
        Check("a step of ten hours fills the last of them on the way, exactly, and burns the same", Near(roomy.GetCondAmount(Litres), 10.0, 1e-9) && Near(burnt - tank.GetCondAmount(Fuel), 360.0, 1e-9), roomy.GetCondAmount(Litres).ToString());
        Gap(1.0);
        Check("  after which they are full", rows() == over + ": tanks full", rows());
        roomy.AddCondAmount(Litres, -1.0);
        for (int i = 0; i < 60; i++) Gap(1.0);
        Check("  and when someone drinks, it goes in again, a second at a time", rows() == into && Near(roomy.GetCondAmount(Litres), 9.0 + 60 * rate, 1e-9), rows() + " " + roomy.GetCondAmount(Litres));
        double had = roomy.GetCondAmount(Litres);
        shed = 0.0; Gap(1000.0);
        Check("  and with nothing recovered, nothing goes in", rows() == "-" && roomy.GetCondAmount(Litres) == had, rows());
        shed = most; had = roomy.GetCondAmount(Litres);
        peroxide.GetNestedType("SkippedShip", Any).GetMethod("Prefix", Any).Invoke(null, new object[] { ship });
        for (int i = 0; i < 5; i++) peroxide.GetNestedType("SkippedStep", Any).GetMethod("Postfix", Any).Invoke(null, null);
        peroxide.GetNestedType("SkippedShip", Any).GetMethod("Postfix", Any).Invoke(null, null);
        Check("in a time skip it goes in with the oxygen", Near(roomy.GetCondAmount(Litres) - had, 300 * rate, 1e-9), (roomy.GetCondAmount(Litres) - had).ToString());
        double weight = 0.0;
        { object[] w = { ship, weight }; peroxide.GetNestedType("MassPatch", Any).GetMethod("Postfix", Any).Invoke(null, w); weight = (double)w[1]; }
        Check("the water in the tanks is left out of the ship's mass, as that mod leaves it", Near(weight, tank.GetCondAmount(Fuel), 1e-9), weight.ToString());

        string real = Environment.GetEnvironmentVariable("SHIPSWATER_DLL");
        if (string.IsNullOrEmpty(real)) Console.WriteLine("  (SHIPSWATER_DLL is not set: the real Ship's Water not looked at)");
        else
        {
            aside = true; Told.Clear();
            Func<CondOwner, float> asks = null;
            string why = null;
            try { asks = (Func<CondOwner, float>)waters.GetMethod("Find", Any).Invoke(null, new object[] { Assembly.LoadFrom(real) }); } catch (Exception e) { why = (e.InnerException ?? e).ToString(); }
            aside = false;
            Check("the real Ship's Water has its TankCapacity where we look", asks != null && Told.Count == 0, why ?? string.Join("; ", Told.ToArray()));
            float litres = -1f;
            try { CondOwner plainTank = WaterTank(0.0, 0.0); plainTank.mapConds["StatVolume"] = Cond("StatVolume", 0.2); litres = asks(plainTank); } catch (Exception e) { why = (e.InnerException ?? e).ToString(); }
            Check("  and it answers: a tank of no size it knows holds its volume, 200 L", litres == 200f, why ?? litres.ToString());
            Type p = asks == null ? null : asks.Method.DeclaringType.Assembly.GetType("ShipsWater.Plugin", false);
            object[] ids = p == null ? new object[0] : p.GetCustomAttributes(typeof(BepInEx.BepInPlugin), false);
            Check("  and its plugin goes by the name we look for", ids.Length == 1 && ((BepInEx.BepInPlugin)ids[0]).GUID == (string)waters.GetField("Mod", Any).GetRawConstantValue());
        }
        Start(null);
    }

    private static int ids;
    private static CondOwner Part(string kind, double x, double y, int quarter = 0)
    {
        CondOwner co = EquipmentTests.Live(kind, "p" + ++ids);
        co.tf = WatchTests.Alive<Transform>();
        co.tf.position = new Vector3((float)x, (float)y, 0f);
        co.tf.rotation = new Quaternion(0f, 0f, (float)Math.Sin(quarter * Math.PI / 4), (float)Math.Cos(quarter * Math.PI / 4));
        WatchTests.Set(co, "_objShip", ship);
        co.Clock = clock;
        co.mapPoints = new Dictionary<string, Vector2>();
        foreach (string p in DataHandler.dictCOs[kind].mapPoints ?? new string[0]) { string[] s = p.Split(','); co.mapPoints[s[0]] = new Vector2(float.Parse(s[1]), float.Parse(s[2])); }
        foreach (string c in new[] { Stored, Fuel, "IsPowerGen" }) if (!co.mapConds.ContainsKey(c)) co.mapConds[c] = Cond(c, 0.0);
        return co;
    }
    private static void Stand(CondOwner co, Vector2 at) { List<CondOwner> l; string k = Key(at.x, at.y); if (!Deck.TryGetValue(k, out l)) Deck[k] = l = new List<CondOwner>(); l.Add(co); }

    private static Powered Works(CondOwner co, string power, string recharge = null)
    {
        Powered p = WatchTests.Alive<Powered>();
        p.co = co;
        p.jsonPI = DataHandler.dictPowerInfo[power];
        WatchTests.Set(p, "fMaxStored", -1.0);
        WatchTests.Set(p, "fUpdateLast", now);
        if (recharge != null) WatchTests.Set(p, "ctRecharge", DataHandler.dictCTs[recharge]);
        WatchTests.Set(co, "pwr", p);
        return p;
    }

    // ---------------------------------------------------------------- one set: generator, tank, condenser and a vessel for its oxygen, a battery and a lamp

    private static CondOwner gen, tank, condenser, vessel, battery, lamp;
    private static Powered genPower, lampPower;
    private const double VesselSpace = 50.0;        // kg of oxygen it takes

    private static void Set(int quarter, double fuel, double inBattery, double watts, double radiator, bool withCondenser = true, int left = -1)
    {
        Deck.Clear(); Inside.Clear(); Built.Clear(); Network.Clear(); Said.Clear();
        now = 1e6; Time(0.0); peroxide.GetField("next", Any).SetValue(null, 0.0); warmth = 0.0; shed = radiator;
        double cos = quarter == 0 ? 1 : quarter == 2 ? -1 : 0, sin = quarter == 1 ? 1 : quarter == 3 ? -1 : 0;
        Func<double, double, Vector2> at = (right, up) => new Vector2((float)(50 + cos * right - sin * up), (float)(50 + sin * right + cos * up));       // from the left wall tile
        ship = EmptyShip();
        Vector2 middle = at(0.5, 0.0);
        gen = Part("ItmTsPeroxideGenOn", middle.x, middle.y, quarter);
        Stand(gen, at(0, 0)); Stand(gen, at(0, -1)); Stand(gen, at(1, -1));
        tank = Part("ItmTsPeroxideTank", at(0, -2).x, at(0, -2).y, quarter);
        tank.mapConds[Fuel].fCount = fuel;
        Stand(tank, at(0, -2));
        foreach (int x in new[] { -2, -1, 0, 1, 2 }) foreach (int y in new[] { -1, -2, -3 }) Inside.Add(Key(at(x, y).x, at(x, y).y));
        ship.aTiles = Enumerable.Repeat(space, 100 * 100).ToList();
        for (int x = -3; x < 10; x++) ship.aTiles[(100 - (int)Math.Round(at(x, 0).y)) * 100 + (int)Math.Round(at(x, 0).x)] = wall;
        if (withCondenser)
        {
            Stand(Part("ItmTsRadiator3w450", at(5, 0.5).x, at(5, 0.5).y, quarter), at(5, 0));
            Vector2 mid = at(left, -0.5);
            condenser = Part("ItmTsPeroxideCondOn", mid.x, mid.y, quarter);
            Stand(condenser, at(left, 0)); Stand(condenser, at(left, -1));
            vessel = Part("ItmTsTank1x2O2", at(left, -2).x, at(left, -2).y, quarter);
            GasContainer gas = WatchTests.Alive<GasContainer>();
            gas.mapGasMols1 = new Dictionary<string, double>();
            WatchTests.Set(vessel, "_gasContainerComponentReference", gas);
            vessel.mapConds["StatVolume"].fCount = 1.0; vessel.mapConds["StatGasTemp"] = Cond("StatGasTemp", 300.0);
            vessel.mapConds["StatGasPressureMax"].fCount = VesselSpace / 0.0319988 * 0.008314 * 300.0;
            Stand(vessel, at(left, -2));
        }
        battery = Part("ItmBattery02", 60, 60);
        battery.mapConds[Stored].fCount = inBattery;
        lamp = Part("ItmBattery02", 61, 60);          // any thing will do: only its power entry matters
        lamp.mapConds[Stored].fCount = 0.0;
        JsonPowerInfo draw = (JsonPowerInfo)typeof(object).GetMethod("MemberwiseClone", Any).Invoke(DataHandler.dictPowerInfo["TsPeroxideGen"], null);
        draw.strName = "TestLamp"; draw.fAmount = watts / 3.6e6; draw.aInputPts = new[] { "socket" }; draw.bAllowExtPower = true; draw.strIntPowerOn = draw.strIntPowerOff = null;
        DataHandler.dictPowerInfo["TestLamp"] = draw;
        genPower = Works(gen, "TsPeroxideGen", DataHandler.dictPowerInfo["TsPeroxideGen"].strRechargeCT);
        Powered b = Works(battery, "TsPeroxideGen");
        lampPower = Works(lamp, "TestLamp");
        conduit.aConnectedPowerCOs = new List<Powered> { genPower, b };
        Vector2 output = gen.GetPos("PowerOutput");
        socket = Key(output.x, output.y);
        lamp.mapPoints["socket"] = new Vector2((output.x - 61f) * 16f, (output.y - 60f) * 16f);
    }

    private static Ship EmptyShip()
    {
        Ship s = (Ship)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Ship));
        s.nCols = 100;
        WatchTests.Set(s, "nLoadState", Ship.Loaded.Full);
        WatchTests.Set(s, "_fluidMass", 5000.0);
        return s;
    }
    private static double Weight { get { return (double)typeof(Ship).GetField("_fluidMass", Any).GetValue(ship); } }

    private static void Time(double seconds) { now += seconds; WatchTests.Set(clock, "_epochAtAnchor", now); }

    private static double used;             // kWh the lamp has had
    private static readonly MethodInfo run = typeof(Powered).GetMethod("Run", Any), usePower = typeof(Powered).GetMethod("UsePower", Any);

    private static void Runs(Powered p)
    {
        double from = (double)typeof(Powered).GetField("fUpdateLast", Any).GetValue(p);
        if (!(now - from >= 1.0)) return;
        if (p == lampPower)
        {
            // The game's own draw; the lamp stores nothing, so what it could not get is what the network could not give.
            double before = battery.GetCondAmount(Stored) + gen.GetCondAmount(Stored), made = tank.GetCondAmount(Fuel);
            usePower.Invoke(p, new object[] { lamp, p.jsonPI.fAmount * (now - from) });
            made = (made - tank.GetCondAmount(Fuel)) * 0.1;                // what the generator caught up on first
            used += before + made - battery.GetCondAmount(Stored) - gen.GetCondAmount(Stored);
        }
        else run.Invoke(p, null);
        WatchTests.Set(p, "fUpdateLast", now);
    }

    /// <summary>A gap this long, then everything takes its turn, in the order asked, as the game's frame would have it; then a frame of ours.</summary>
    private static void Gap(double seconds, bool lampFirst = false)
    {
        Time(seconds);
        if (lampFirst) { Runs(lampPower); Runs(genPower); } else { Runs(genPower); Runs(lampPower); }
        Frame();
    }
    private static void Frame() { peroxide.GetMethod("Tick", Any).Invoke(null, null); }
    private static double Stores { get { return battery.GetCondAmount(Stored) + gen.GetCondAmount(Stored); } }
    private static bool On { get { return gen.strCODef.EndsWith("On"); } }
    private static double O2 { get { double m; return vessel.GasContainer.mapGasMols1.TryGetValue("StatGasMolO2", out m) ? m * 0.03199880197644234 : 0.0; } }
    private static IEnumerable<string> Shown(CondOwner co)
    {
        foreach (object row in (System.Collections.IEnumerable)peroxide.GetMethod("Rows", Any).Invoke(null, new object[] { co }))
            yield return row.GetType().GetField("Label").GetValue(row) + "=" + Value(row);
    }
    /// <summary>What a row says now. Whatever it says has to fit beside its label (RowBox).</summary>
    private static string Value(object row)
    {
        string label = (string)row.GetType().GetField("Label").GetValue(row), text = ((Func<string>)row.GetType().GetField("Value").GetValue(row))();
        if (!RowBox.Fits(label, text)) Check("the row \"" + label + ": " + text + "\" fits the info panel", false);
        return text;
    }
    private static string Row(CondOwner co, string label) { return Shown(co).First(r => r.StartsWith(label + "=")).Substring(label.Length + 1); }

    private static int Main(string[] args)
    {
        torch = Assembly.LoadFrom(args[0]);
        peroxide = torch.GetType("Torchship.Peroxide", true);
        Console.WriteLine("The peroxide generator running, in the game's own power code");
        WatchTests.Engine();
        WatchTests.Home("ts-peroxide-run");
        WatchTests.mono_add_internal_call("UnityEngine.Time::get_realtimeSinceStartup", Marshal.GetFunctionPointerForDelegate(Realtime));
        EquipmentTests.Load(args[1].Split(':'));
        EquipmentTests.AdAspera(args[0]);
        string why = (string)torch.GetType("Torchship.Equipment", true).GetMethod("Make", Any).Invoke(null, new object[] { true });
        Check("the mod makes its parts", why == null, why);
        ManualLogSource log = new ManualLogSource("Torchship");
        log.LogEvent += (o, e) => { if (aside) Told.Add(Convert.ToString(e.Data)); else if ((e.Level & (LogLevel.Error | LogLevel.Fatal)) != 0) Check("nothing goes wrong inside a hook", false, Convert.ToString(e.Data)); };
        torch.GetType("Torchship.Plugin", true).GetField("Log", Any).SetValue(null, log);
        JsonUserSettings kelvin = (JsonUserSettings)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(JsonUserSettings));
        kelvin.strTemperatureUnit = "K";
        DataHandler.dictSettings = new Dictionary<string, JsonUserSettings> { ["UserSettings"] = kelvin };

        Harmony mods = new Harmony("test.mods"), stubs = new Harmony("test.stubs");
        foreach (string t in new[] { "Peroxide+RunPatch", "Peroxide+GatherPatch", "Peroxide+MassPatch", "Peroxide+WreckPatch", "Peroxide+SkippedShip", "Peroxide+SkippedStep", "OurRow+Built", "OurRow+Clear", "OurRow+Totals", "OurRow+Owed" })
        {
            string bad = null;
            int n = 0;
            try { n = mods.CreateClassProcessor(torch.GetType("Torchship." + t, true)).Patch().Count; } catch (Exception e) { bad = (e.InnerException ?? e).Message; }
            Check("Harmony fits " + t + " to its routine", bad == null && n == 1, bad ?? n.ToString());
        }
        Type sky = peroxide.GetNestedType("Sky", Any);
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(sky.TypeHandle);
        Check("Ad Aspera's own sunlight, outside air and room heat are found", (bool)sky.GetField("Known", Any).GetValue(null), (string)sky.GetField("Missing", Any).GetValue(null));

        Action<MethodBase, string> stub = (m, name) => { if (m == null) throw new Exception("no such routine for " + name); stubs.Patch(m, new HarmonyMethod(typeof(Stubs).GetMethod(name, Any)) { priority = Priority.Last }); };
        stub(typeof(Ship).GetMethods(Any).Single(m => m.Name == "GetCOsAtWorldCoords1"), "Here");
        stub(AccessTools.Method(typeof(Ship), "GetRoomAtWorldCoords1"), "RoomAt");
        stub(AccessTools.Method(typeof(Ship), "GetTileAtWorldCoords1"), "TileAt");
        stub(AccessTools.Method(typeof(Ship), "GetTileIndexAtWorldCoords1"), "Index");
        stub(AccessTools.Method(typeof(Ship), "GetICOs1"), "Every");
        stub(AccessTools.Method(typeof(Ship), "GetCOs", new[] { typeof(CondTrigger), typeof(bool), typeof(bool), typeof(bool) }), "Every");
        stub(AccessTools.Method(typeof(StarSystem), "GetAllLoadedShips"), "Ships");
        stub(AccessTools.Method(torch.GetType("Torchship.KeptList", true), "On"), "Listed");
        stub(AccessTools.Method(peroxide, "Become"), "Swap");
        stub(AccessTools.Method(peroxide, "Shed"), "Sheds");
        stub(AccessTools.Method(typeof(AdAspera.Radiators).Assembly.GetType("AdAspera.Equipment", true), "Give"), "Warm");
        stub(typeof(GasContainer).GetMethods(Any).Single(m => m.Name == "AddGasMols"), "Gas");
        stub(AccessTools.Method(typeof(Ostranauts.Utils.PowerUsageRecorder), "RecordChange"), "Skip");
        stub(AccessTools.Method(typeof(Powered), "UpdatePowerUI"), "Skip");
        stub(AccessTools.PropertyGetter(typeof(CondOwner), "GasContainer"), "Gassy");
        stub(AccessTools.Method(typeof(CondOwner), "UpdateCondRecords"), "Skip");
        stub(AccessTools.Method(typeof(CondOwner), "LogMessage"), "Log");
        MethodInfo add = AccessTools.Method(typeof(Ship), "AddFluidMass");
        torch.GetType("Torchship.TorchDrive", true).GetField("_addFluidMass", Any).SetValue(null, Delegate.CreateDelegate(typeof(Action<Ship, double>), add));
        CrewSim.system = (StarSystem)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(StarSystem));

        clock = (Condowner.Utils.Clock)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Condowner.Utils.Clock));
        WatchTests.Set(clock, "_isDisposed", true);        // it then gives the time it was last set to
        wall = WatchTests.Alive<Tile>(); space = WatchTests.Alive<Tile>();
        conduit = Laid("IsPowerPath");
        conduit.bPassable = space.bPassable = true;
        foreach (string p in new[] { "IsWall", "IsShipTileOrSub" }) WatchTests.Set(wall, "<" + p + ">k__BackingField", true);
        room = (Room)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Room));

        try { Scenes(); Extracting(); Jets(stubs); Acids(stubs); }
        catch (Exception e) { Exception x = e; while (x is TargetInvocationException && x.InnerException != null) x = x.InnerException; Check("the scenes ran", false, x.ToString()); }
        Console.WriteLine(failed == 0 ? "All " + passed + " peroxide checks passed." : failed + " of " + (passed + failed) + " peroxide checks FAILED.");
        return failed == 0 ? 0 : 1;
    }
    private delegate float FloatFn();
    private static readonly FloatFn Realtime = () => (float)(now % 1e5);

    private static void Scenes()
    {
        const double full = 1094.0, flat = 0.0, most = 0.2 * 0.01 * 2.12e6;
        // ---- a second at a time
        for (int q = 0; q < 4; q++)
        {
            Set(q, full, flat, 0.0, 0.17 * 21200.0); used = 0.0;
            Gap(1.0);                                                       // the first turn sets its clock
            double from = Stores, fuel = tank.GetCondAmount(Fuel), weight = Weight, oxygen = O2;
            for (int i = 0; i < 3600; i++) Gap(1.0);
            Check("turned " + 90 * q + ": an hour, a second at a time, into a flat battery: 3.6 kWh in it, 36 kg out of the tank and off the ship's mass", Near(Stores - from, 3.6, 1e-6) && Near(fuel - tank.GetCondAmount(Fuel), 36.0, 1e-6) && Near(weight - Weight, 36.0, 1e-6),
                (Stores - from) + " kWh, " + (fuel - tank.GetCondAmount(Fuel)) + " kg, " + (weight - Weight) + " kg");
            Check("  and the condenser beside it, at 17%, put 2.57 kg of oxygen into the vessel in front of it", Near(O2 - oxygen, 36.0 * 0.17 * 0.42, 1e-3), (O2 - oxygen).ToString());
            Check("  and is lit", condenser.strCODef.EndsWith("On"));
            Check("  260 W into the room", Near(warmth, 260.0 * 3600.0, 1.0), warmth.ToString());
        }
        for (int q = 0; q < 4; q++)
            foreach (int x in new[] { 2, 3, -2 })
            {
                Set(q, full, flat, 0.0, 0.17 * 21200.0, true, x);
                for (int i = 0; i < 60; i++) Gap(1.0);
                Check("turned " + 90 * q + ", the condenser " + (x == 2 ? "on the generator's right" : x == 3 ? "a tile off on its right" : "a tile off on its left") + ": not joined, says so, takes nothing and is not lit",
                    O2 == 0.0 && !condenser.strCODef.EndsWith("On") && Row(condenser, "Generator") == "not joined" && Row(condenser, "Recovered") == "-" && Row(gen, "Recovered") == "0%: no condenser" && tank.GetCondAmount(Fuel) < full - 0.5, Row(condenser, "Generator") + "; " + O2);
            }
        Set(0, full, flat, 0.0, 0.17 * 21200.0); Gap(1.0); Gap(1.0);
        Console.WriteLine("      the generator shows: " + string.Join("; ", Shown(gen).ToArray()));
        Console.WriteLine("      the condenser shows: " + string.Join("; ", Shown(condenser).ToArray()));
        Console.WriteLine("      the tank shows: " + string.Join("; ", Shown(tank).ToArray()));

        // ---- where its power leaves: the game's own search along the conduits
        for (int q = 0; q < 4; q++)
            foreach (string run in new[] { "behind the cable box", "in the left wall tile alone", "along the wall, through both" })
            {
                Set(q, full, flat, 0.0, 0.0, false);
                Lay(q, run[0] == 'b' ? new[] { new[] { 1, 0 }, new[] { 1, 1 }, new[] { 1, 2 }, new[] { 1, 3 } } : run[0] == 'i' ? new[] { new[] { 0, 0 }, new[] { 0, 1 }, new[] { 0, 2 }, new[] { 0, 3 } }
                    : new[] { new[] { 2, 0 }, new[] { 1, 0 }, new[] { 0, 0 }, new[] { -1, 0 }, new[] { -2, 0 }, new[] { -3, 0 } });
                Gap(1.0);
                double from = battery.GetCondAmount(Stored), fuel = tank.GetCondAmount(Fuel);
                for (int i = 0; i < 600; i++) Gap(1.0);
                double got = battery.GetCondAmount(Stored) - from;
                bool none = run[0] == 'i';
                Check("turned " + 90 * q + ", a conduit " + run + ": " + (none ? "the battery gets nothing, it says there is no conduit, and it burns the same" : "ten minutes put 0.6 kWh into the battery"),
                    Near(got, none ? 0.0 : 0.6, 1e-6) && Near(fuel - tank.GetCondAmount(Fuel), 6.0, 1e-6) && On && Row(gen, "Generator") == "running" && Row(gen, "Conduit") == (none ? "none: power is lost" : "connected"), got + " kWh, " + Row(gen, "Generator") + ", " + Row(gen, "Conduit"));
                grid = null;
            }

        // ---- one long gap, in either order
        foreach (double gap in new[] { 90.0, 1200.0, 1800.0, 3600.0, 36000.0 })
            foreach (bool lampFirst in new[] { false, true })
            {
                Set(0, full, flat, 1000.0, most); used = 0.0;
                Gap(1.0, lampFirst);
                double from = Stores + used, fuel = tank.GetCondAmount(Fuel);
                Gap(gap, lampFirst);
                for (int i = 0; i < 2000; i++) Gap(1.0, lampFirst);
                double burnt = fuel - tank.GetCondAmount(Fuel), made = burnt * 0.1, had = Stores + used - from;
                // The gap is one share-out of what the battery takes; what little it cannot take in the time is lost, and nothing is gained.
                Check("a gap of " + gap + " s with a 1 kW lamp and a flat battery, " + (lampFirst ? "the lamp" : "the generator") + " first: " + burnt.ToString("0") + " kg burnt, and its power all got there", Near(burnt, (gap + 2000) * 0.01, 1e-6) && had <= made + 1e-6 && had >= made * 0.999, had + " of " + made + " kWh");
            }

        // ---- the tank runs dry partway
        Set(0, 18.01, flat, 0.0, most); used = 0.0;
        Gap(1.0); Gap(1.0);
        double left = tank.GetCondAmount(Fuel), start = Stores;
        Gap(7200.0);
        Check("the tank runs dry partway through two hours: it makes what was left in it", tank.GetCondAmount(Fuel) == 0.0 && Near(Stores - start, left * 0.1, 1e-6), (Stores - start) + " from " + left);
        for (int i = 0; i < 3 && On; i++) Gap(1.0);
        Check("  then it stops, and says why", !On && Row(gen, "Generator") == "tank empty" && Row(gen, "Output") == "0 W", string.Join("; ", Shown(gen).ToArray()));
        double after = Stores;
        for (int i = 0; i < 5; i++) Gap(4000.0);
        Check("  and stopped, it gives nothing, however long", Near(Stores, after, 1e-6), after + " " + Stores + " gen " + gen.GetCondAmount(Stored));

        // ---- nothing to take it
        Set(0, full, 80.96, 0.0, 0.0); used = 0.0;
        Gap(1.0);
        for (int i = 0; i < 600; i++) Gap(1.0);
        Check("batteries full: it burns the same, and keeps two or three seconds' worth", Near(full - tank.GetCondAmount(Fuel), 6.0, 0.011) && gen.GetCondAmount(Stored) <= 0.00301 && Near(battery.GetCondAmount(Stored), 80.96, 1e-6), gen.GetCondAmount(Stored) + " " + battery.GetCondAmount(Stored));
        Gap(5000.0); Gap(1.0); Gap(1.0);
        Check("  after a long gap too", gen.GetCondAmount(Stored) <= 0.00301 && Near(battery.GetCondAmount(Stored), 80.96, 1e-6), gen.GetCondAmount(Stored).ToString());
        conduit.aConnectedPowerCOs = new List<Powered> { genPower };
        used = 0.0; WatchTests.Set(lampPower, "fUpdateLast", now);
        lampPower.jsonPI.fAmount = 3000.0 / 3.6e6;
        for (int i = 0; i < 3600; i++) Gap(1.0, i % 2 == 0);
        Check("no battery at all: a 3 kW load runs on it", Near(used, 3.0, 1e-3), used.ToString());
        lampPower.jsonPI.fAmount = 5000.0 / 3.6e6; used = 0.0;
        for (int i = 0; i < 3600; i++) Gap(1.0, i % 2 == 0);
        Check("  and a 5 kW load gets 3.6 kW and no more", used <= 3.6 + 0.0031 && used > 3.59, used.ToString());

        // ---- the receiver fills partway
        Set(0, full, flat, 0.0, 1e6); used = 0.0;
        Gap(1.0);
        Gap(72000.0);                                                       // 720 kg, 20%: 60.5 kg of oxygen for a vessel that takes 50
        Check("the oxygen vessel fills partway through twenty hours: full to its rating, the rest overboard", Near(O2, VesselSpace, 0.01), O2.ToString());
        Gap(1.0);
        Check("  and says so; the share stays at a fifth however much is shed", Row(condenser, "Oxygen").EndsWith("lost: vessel full") && Row(condenser, "Recovered").StartsWith("20%"), Row(condenser, "Oxygen") + "; " + Row(condenser, "Recovered"));

        Water(full, flat, most);

        // ---- why it will not run
        foreach (string trouble in new[] { "exhaust blocked", "exhaust blocked by a room", "no tank", "tank broken", "the right outside tile covered" })
        {
            Set(0, full, flat, 0.0, 0.0);
            Gap(1.0);
            if (trouble == "exhaust blocked") Built.Add("50,51");
            if (trouble == "exhaust blocked by a room") Inside.Add("50,51");
            if (trouble == "no tank") Deck.Remove("50,48");
            if (trouble == "tank broken") tank.mapConds["IsDamaged"] = Cond("IsDamaged", 1.0);
            if (trouble[0] == 't' && trouble.EndsWith("covered")) Built.Add("51,51");
            double had = tank.GetCondAmount(Fuel);
            for (int i = 0; i < 4; i++) Gap(1.0);
            bool stops = !trouble.EndsWith("covered");
            Check(trouble + ": " + (stops ? "it stops, says so and burns nothing" : "it runs on"), On == !stops && (tank.GetCondAmount(Fuel) == had) == stops && Row(gen, "Generator") == (stops ? trouble.Replace(" by a room", "") : "running"), Row(gen, "Generator"));
        }

        // ---- a time skip
        Set(0, full, flat, 0.0, 0.17 * 21200.0);
        Gap(1.0);
        double fuel0 = tank.GetCondAmount(Fuel), oxygen0 = O2, power0 = Stores, warm0 = warmth;
        peroxide.GetNestedType("SkippedShip", Any).GetMethod("Prefix", Any).Invoke(null, new object[] { ship });
        for (int i = 0; i < 480; i++) peroxide.GetNestedType("SkippedStep", Any).GetMethod("Postfix", Any).Invoke(null, null);
        peroxide.GetNestedType("SkippedShip", Any).GetMethod("Postfix", Any).Invoke(null, null);
        Check("a time skip of eight hours, a minute at a time before the clock moves: 288 kg burnt, 20.6 kg of oxygen, the room warmed", Near(fuel0 - tank.GetCondAmount(Fuel), 288.0, 1e-6) && Near(O2 - oxygen0, 288 * 0.17 * 0.42, 1e-3) && Near(warmth - warm0, 260.0 * 28800, 1.0) && Stores == power0, (fuel0 - tank.GetCondAmount(Fuel)) + " " + (O2 - oxygen0) + " " + (warmth - warm0) + " " + (Stores - power0));
        Gap(28800.0);
        Check("  when the clock has moved the battery gets its 28.8 kWh, once", Near(fuel0 - tank.GetCondAmount(Fuel), 288.0, 1e-6) && Near(Stores - power0, 28.8, 1e-6), (Stores - power0) + " kWh, " + (fuel0 - tank.GetCondAmount(Fuel)) + " kg");
        Gap(1.0);
        Check("  and it runs on from there", Near(fuel0 - tank.GetCondAmount(Fuel), 288.01, 1e-6));

        // ---- loaded from a save: a fresh account, whatever the clock says
        Set(0, 500.0, 10.0, 0.0, 0.0);
        now += 1e7; Time(0.0);
        WatchTests.Set(genPower, "fUpdateLast", now - 1.0);                 // as Powered.Start leaves it
        Runs(genPower);
        Check("a ship loaded long after it was saved: nothing burnt and nothing made for the time away", tank.GetCondAmount(Fuel) == 500.0 && Stores == 10.0, tank.GetCondAmount(Fuel) + " " + Stores);
        Gap(1.0);
        Check("  and it runs on", Near(tank.GetCondAmount(Fuel), 499.99, 1e-9));

        // ---- any mixture
        System.Random r = new System.Random(5);
        double worst = 0.0; int bad = 0;
        for (int round = 0; round < 150; round++)
        {
            Set(r.Next(4), r.Next(3) == 0 ? r.NextDouble() * 30 : full, r.NextDouble() * 82, r.NextDouble() * 6000, r.NextDouble() * 6000, r.Next(3) > 0);
            Gap(1.0); used = 0.0;
            double from = Stores, fuel = tank.GetCondAmount(Fuel), weight = Weight;
            for (int i = 0; i < 40; i++) Gap(r.Next(5) == 0 ? r.NextDouble() * 9000 : 1 + r.NextDouble() * 20, r.Next(2) == 0);
            double gained = Stores - from + used - (fuel - tank.GetCondAmount(Fuel)) * 0.1;
            worst = Math.Max(worst, gained);
            if (gained > 1e-6 || !Near(fuel - tank.GetCondAmount(Fuel), weight - Weight, 1e-6) || tank.GetCondAmount(Fuel) < 0) bad++;
        }
        Check("150 mixtures of steps, loads, batteries and fuel: never a joule more than was burnt for, and the ship's mass keeps step", bad == 0, bad + ", worst " + worst + " kWh");

        // ---- the ship's mass, wrecks, the kiosk
        Set(0, 800.0, flat, 0.0, 0.0);
        object[] mass = { ship, 1000.0 };
        peroxide.GetNestedType("MassPatch", Any).GetMethod("Postfix", Any).Invoke(null, mass);
        Check("weighing the ship counts the peroxide", (double)mass[1] == 1800.0, mass[1].ToString());
        MethodInfo fill = peroxide.GetMethod("Fill", Any);
        double heavy = Weight;
        fill.Invoke(null, new object[] { tank, 294.0 });
        Check("a kiosk's fill goes into the tank and onto the ship's mass", tank.GetCondAmount(Fuel) == 1094.0 && Weight == heavy + 294.0);
    }
}
