// The rail reactor on a deck and running: Torchship's own code as built, hooked by the real Harmony into the game's own reactor
// routine (FusionIC.Run, Fusion, ShutDown) and its own fit check (Item.CheckFit). Stood in for: the ship and its things are bare
// objects made from the parts' definitions, placed on a small deck kept here; conditions are added and taken off by the few lines
// below in place of CondOwner's, which wants a screen; a part's change of form (Off, Battery, Running, and a reload) is done here
// the way the game does it, by a new thing given the lasting conditions and the panel settings of the old. What the batteries are
// asked for is only counted. Run by tools/torchship-tests.sh.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

internal static class RailRun
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Stem = "ItmTsRail";
    private static int passed, failed, looks, ids;
    private static Assembly torch;
    private static Type rail, drive;

    private static void Check(string what, bool ok, string why = null)
    {
        if (ok) passed++; else failed++;
        Console.WriteLine((ok ? "  pass  " : "  FAIL  ") + what + (ok || why == null ? "" : ": " + why));
    }
    private static bool Near(double a, double b, double by) { return Math.Abs(a - b) <= by; }

    // ---------------------------------------------------------------- the ship

    private static readonly List<CondOwner> Aboard = new List<CondOwner>();
    private static readonly Dictionary<CondOwner, FusionIC> Cores = new Dictionary<CondOwner, FusionIC>();
    private static readonly Dictionary<string, HashSet<string>> Deck = new Dictionary<string, HashSet<string>>();       // the marks on each tile
    private static Ship ship;
    private static Condowner.Utils.Clock clock;
    private static double now, drawn, thrust, mass;
    private static readonly List<string> Told = new List<string>();

    private static string Key(double x, double y) { return Math.Round(x) + "," + Math.Round(y); }
    private static bool Meets(CondOwner co, CondTrigger ct) { return ct == null || (ct.aReqs ?? new string[0]).All(co.mapConds.ContainsKey) && !(ct.aForbids ?? new string[0]).Any(co.mapConds.ContainsKey); }
    private static JsonItemDef Laid(CondOwner co) { return DataHandler.dictItemDefs[DataHandler.dictCOs[co.strCODef].strItemDef]; }
    private static readonly Dictionary<CondOwner, int> Quarter = new Dictionary<CondOwner, int>();       // turns clockwise

    /// <summary>Whether a thing covers this place, by its own footprint: what the game's look straight down through the deck finds.</summary>
    private static bool Covers(CondOwner co, Vector2 at)
    {
        JsonItemDef it = Laid(co);
        int w = it.nCols, h = it.aSocketAdds.Length / it.nCols;
        if (Quarter[co] % 2 == 1) { int t = w; w = h; h = t; }
        return Math.Abs(at.x - co.tf.position.x) < w / 2.0 && Math.Abs(at.y - co.tf.position.y) < h / 2.0;
    }

    private static class Stubs
    {
        internal static bool Here(Vector2 __0, CondTrigger __1, List<CondOwner> __4) { looks++; __4.AddRange(Aboard.Where(c => Meets(c, __1) && Covers(c, __0))); return false; }
        internal static bool Ours(ref bool __result) { __result = true; return false; }
        internal static bool Tanks(CondTrigger __0, string __1, ref List<CondOwner> __result) { __result = Aboard.Where(c => c.strCODef == __1 && Meets(c, __0)).ToList(); return false; }
        internal static bool Draws(double __0) { drawn += __0; return false; }
        internal static bool Push(double __0) { thrust = __0; return false; }
        internal static bool Weighs(ref double __result) { __result = mass; return false; }
        internal static bool Skip() { return false; }
        internal static bool Nothing(ref Interaction __result) { __result = null; return false; }
        internal static bool First(ref CondOwner __result) { __result = Aboard.FirstOrDefault(Cores.ContainsKey); return false; }
        internal static bool Adds(CondOwner __instance, string __0, double __1)
        {
            if (__1 == 0.0 || double.IsNaN(__1)) return false;
            Condition c;
            if (!__instance.mapConds.TryGetValue(__0, out c)) __instance.mapConds[__0] = c = Cond(__0, 0.0);
            c.fCount = Math.Max(0.0, c.fCount + __1);
            if (c.fCount <= 0.0) __instance.mapConds.Remove(__0);
            return false;
        }
        internal static bool NotSo(ref bool __result) { __result = false; return false; }
        internal static FusionIC CoreIn(Component c) { FusionIC f; return Cores.TryGetValue((CondOwner)c, out f) ? f : null; }
        internal static Powered NoPower(Component c) { return null; }
        /// <summary>The engine finds a thing's parts for it; here they are looked up.</summary>
        internal static IEnumerable<CodeInstruction> Parts(IEnumerable<CodeInstruction> code)
        {
            foreach (CodeInstruction i in code)
            {
                MethodInfo m = i.operand as MethodInfo;
                if (m != null && m.Name == "GetComponent" && m.IsGenericMethod)
                {
                    Type t = m.GetGenericArguments()[0];
                    MethodInfo mine = typeof(Stubs).GetMethod(t == typeof(FusionIC) ? "CoreIn" : "NoPower", Any);
                    yield return new CodeInstruction(OpCodes.Call, mine) { labels = i.labels };
                }
                else yield return i;
            }
        }
        // For the fit check: the deck's tiles by the marks on them.
        internal static bool TileAt(float __0, float __1, ref Tile __result) { __result = TileOf(Key(__0, __1)); return false; }
        internal static bool Marked(CondTrigger __instance, CondOwner __0, ref bool __result) { __result = Meets(__0, __instance); return false; }
    }

    private static Condition Cond(string name, double amount)
    {
        Condition c = (Condition)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Condition));
        c.strName = name; c.fCount = amount; c.fClampMax = float.MaxValue;
        JsonCond def;
        if (DataHandler.dictConds.TryGetValue(name, out def)) c.bPersists = def.bPersists;
        return c;
    }

    // Tiles count from the top left, x to the right and y down, as the drawing has them; the ship's own y runs up.
    private static CondOwner Place(string kind, double x, double y, int quarter = 0)
    {
        CondOwner co = EquipmentTests.Live(kind, "r" + ++ids);
        co.mapConds.Remove("StatDamage"); co.mapConds.Remove("IsOverrideOn");
        co.tf = WatchTests.Alive<Transform>();
        co.tf.position = new Vector3((float)x, (float)y, 0f);
        co.tf.rotation = new Quaternion(0f, 0f, (float)Math.Sin(-quarter * Math.PI / 4), (float)Math.Cos(-quarter * Math.PI / 4));
        WatchTests.Set(co, "_objShip", ship); WatchTests.Set(co, "bTriedGettingItemRef", true);
        co.Clock = clock;
        co.mapPoints = new Dictionary<string, Vector2>();
        foreach (string p in DataHandler.dictCOs[kind].mapPoints ?? new string[0]) { string[] s = p.Split(','); co.mapPoints[s[0]] = new Vector2(float.Parse(s[1]), float.Parse(s[2])); }
        Quarter[co] = ((quarter % 4) + 4) % 4;
        Aboard.Add(co);
        ship.bCheckFusion = true;
        return co;
    }
    private static void Take(CondOwner co) { co.bDestroyed = true; Aboard.Remove(co); ship.bCheckFusion = true; }

    private static CondOwner core, breech;
    private static readonly List<CondOwner> Sections = new List<CondOwner>();       // S1 first
    private static int heading;

    /// <summary>A place by its distance along the rail from the chamber's middle (towards the breech is less than nothing) and across it, on a reactor facing any of four ways.</summary>
    private static Vector2 At(double along, double across)
    {
        double a = -heading * Math.PI / 2;
        return new Vector2((float)Math.Round(100 + Math.Cos(a) * along - Math.Sin(a) * across, 3), (float)Math.Round(100 + Math.Sin(a) * along + Math.Cos(a) * across, 3));
    }
    private static CondOwner Put(string kind, double along, double across, int turn = 0) { Vector2 v = At(along, across); return Place(kind, v.x, v.y, heading + turn); }

    /// <summary>A whole reactor: this many sections, the crossing at this place (S1 is 0), and the stock parts in their sockets.</summary>
    private static void Build(int quarter, int sections = 7, int crossing = 3, int pumps = 5, double tons = 350.0)
    {
        Aboard.Clear(); Cores.Clear(); Quarter.Clear(); Sections.Clear(); Told.Clear();
        heading = quarter; now = 1e6; Time(0); drawn = thrust = 0.0; mass = tons * 1000.0;
        ship = (Ship)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Ship));
        ship.strRegID = "TEST-" + ++ids;
        WatchTests.Set(ship, "nLoadState", Ship.Loaded.Full);
        WatchTests.Set(ship, "<objSS>k__BackingField", System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(ShipSitu)));
        core = Put(Stem + "ChamberOff", 0, 0);
        Wake(core, new Dictionary<string, string>());
        for (int i = 0; i < sections; i++) Sections.Add(Put(Stem + (i == crossing ? "Crossing" : "Section"), -4 - 3 * (sections - 1 - i), 0));
        breech = Put(Stem + "Breech", -4 - 3 * sections, 0);
        // Where these are is not the matter here (the fit check below is): each covers its socket.
        Put("ItmFusionFuelRegulator01", -4 - 3 * sections, 3);
        double[][] at = { new[] { -1.0, 1 }, new[] { 1.0, 1 }, new[] { -1.0, -1 }, new[] { 1.0, -1 }, new[] { 2.0, 1 } };
        for (int i = 0; i < pumps; i++) Put("ItmFusionCryoPump01", at[i][0], at[i][1]);
        Put("ItmFusionPelletFeeder01", 2, 0); Put("ItmFusionMHDGenerator01", 2, -1);
        Place("ItmCanisterLHe01", 200, 200);
        Set(Place("ItmCanisterLH02", 210, 200), "StatLiqD2O", 20000.0); Set(Place("ItmCanisterLHe02", 220, 200), "StatSolidHe3", 20000.0);
    }

    /// <summary>Gives a chamber its reactor routine, fresh, as when the game has just made it.</summary>
    private static void Wake(CondOwner co, Dictionary<string, string> panel)
    {
        FusionIC f = WatchTests.Alive<FusionIC>();
        WatchTests.Set(f, "co", co);
        WatchTests.Set(f, "fReactantD", -1.0); WatchTests.Set(f, "fReactantHe3", -1.0);
        WatchTests.Set(f, "aeAlarm", WatchTests.Alive<AudioEmitter>());
        Powered p = WatchTests.Alive<Powered>();
        p.co = co;
        DataHandler.dictPowerInfo.TryGetValue(DataHandler.dictCOs[co.strCODef].jsonPI, out p.jsonPI);
        WatchTests.Set(co, "pwr", p);
        co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>> { { "Panel A", panel } };
        co.mapInfo = new Dictionary<string, string>();
        foreach (string k in new[] { "knobBus", "knobPump", "knobRatio", "slidFlow", "slidCycle" }) if (!panel.ContainsKey(k)) panel[k] = "0";
        Cores[co] = f;
        typeof(FusionIC).GetMethod("Init", Any).Invoke(f, null);
    }

    /// <summary>The same chamber in another form, or read back from a save: a new thing, with the conditions that last and the panel's settings.</summary>
    private static void Become(string form)
    {
        CondOwner was = core;
        Dictionary<string, string> panel = new Dictionary<string, string>(was.mapGUIPropMaps["Panel A"]);
        Aboard.Remove(was); Cores.Remove(was); was.bDestroyed = true;
        core = Put(Stem + "Chamber" + form, 0, 0);
        foreach (var c in was.mapConds) if (c.Value.bPersists && !core.mapConds.ContainsKey(c.Key) && c.Key != "IsReadyFusionIgnition") core.mapConds[c.Key] = Cond(c.Key, c.Value.fCount);
        Wake(core, panel);
    }

    private static double Get(CondOwner co, string cond) { Condition c; return co.mapConds.TryGetValue(cond, out c) ? c.fCount : 0.0; }
    private static void Set(CondOwner co, string cond, double v) { co.mapConds.Remove(cond); if (v > 0.0) co.mapConds[cond] = Cond(cond, v); }
    private static void Time(double seconds) { now += seconds; StarSystem.fEpoch = now; WatchTests.Set(clock, "_epochAtAnchor", now); }
    private static readonly MethodInfo Runs = typeof(FusionIC).GetMethod("Run", Any);
    private static void Turn(double seconds = 0.27)
    {
        Time(seconds);
        realtime += 3f;
        Runs.Invoke(Cores[core], new object[] { seconds });
        // The game answers these two marks with the chamber's change of form.
        CondOwner was = core;
        if (core.mapConds.ContainsKey("IsReadyFusionIgnition")) Become("Ignition");
        else if (core.mapConds.ContainsKey("IsOverrideOff") && core.strCODef != Stem + "ChamberOff") { Become("Off"); core.mapConds.Remove("IsShuttingDown"); }
        if (core != was) { Time(0.27); Runs.Invoke(Cores[core], new object[] { 0.27 }); }
    }
    private static void Pass(double seconds) { for (double t = 0; t < seconds; t += 0.27) Turn(); }
    private static float realtime = 100f;

    private static string Panel(string key) { string v; return core.mapGUIPropMaps["Panel A"].TryGetValue(key, out v) ? v : null; }
    private static void Panel(string key, string v) { core.mapGUIPropMaps["Panel A"][key] = v; }
    private static object State { get { return rail.GetMethods(Any).Single(m => m.Name == "StateOf" && m.GetParameters()[0].ParameterType == typeof(FusionIC)).Invoke(null, new object[] { Cores[core] }); } }
    private static T Of<T>(object o, string name)
    {
        FieldInfo f = o.GetType().GetField(name, Any);
        return (T)(f != null ? f.GetValue(o) : o.GetType().GetProperty(name, Any).GetValue(o, null));
    }
    private static object Line { get { return Of<object>(State, "Line"); } }
    private static string Faults { get { return Of<object>(Line, "Faults").ToString(); } }
    private static double Charge { get { return Get(core, "StatICCapA"); } }
    private static bool Lit { get { return (bool)typeof(FusionIC).GetField("bIgnition", Any).GetValue(Cores[core]); } }
    private static bool Fire() { return (bool)rail.GetMethod("Fire", Any).Invoke(null, new object[] { core }); }

    private static void BusOn()
    {
        core.mapConds.Remove("IsOverrideOff");
        if (core.strCODef != Stem + "ChamberBatt") Become("Batt");
        Panel("knobBus", "2");
    }
    private static void Prime()
    {
        BusOn(); Panel("knobPump", "2");
        foreach (string k in new[] { "chkCryo", "chkCoilFwd", "chkCoilRear", "chkFuelReg", "chkPellet", "chkMHDOn", "aaRailCharge" }) Panel(k, "true");
    }
    /// <summary>The whole start-up, by the panel's own switches.</summary>
    private static void StartUp()
    {
        Prime(); Pass(60);
        Fire(); Pass(6); Pass(20);
        Panel("chkIgnition", "true"); Turn(); Turn();
        Pass(30);
    }
    private static void Throttle(bool on) { Panel("knobRatio", on ? "1" : "0"); Panel("slidCycle", on ? "1" : "0"); }

    // ---------------------------------------------------------------- the runs

    private static void Lighting()
    {
        Console.WriteLine("Starting it, in the game's own reactor routine");
        for (int q = 0; q < 4; q++)
        {
            Build(q); Turn();
            Check("turned " + 90 * q + ": seven sections, a crossing in the middle and a breech are found, and nothing is wrong", Faults == "None" && Of<int>(Line, "Sections") == 7 && Of<bool[]>(Line, "Crossing")[3] && Of<bool>(Line, "Sound"), Faults + " " + Of<int>(Line, "Sections"));
            Check("  the regulator on the breech counts, with the five pumps, the feeder and the generator", new[] { "aFuelRegs", "aCryos", "aPellets", "aMHDs" }.Select(l => ((List<CondOwner>)typeof(FusionIC).GetField(l, Any).GetValue(Cores[core])).Count).SequenceEqual(new[] { 1, 5, 1, 1 }));
            StartUp();
            Check("  pumped, charged, proved and lit", Lit && core.strCODef == Stem + "ChamberIgnition" && ship.bFusionReactorRunning && Get(core, "StatICCoreTemp") > 0.7, core.strCODef + " " + Get(core, "StatICCoreTemp"));
        }

        Build(0); Turn();
        Check("cold, with the bus open: full of air, no charge", Near(Get(core, "StatICPressureA"), 1.0, 0.01) && Charge == 0.0);
        BusOn(); Panel("aaRailCharge", "true"); Pass(10);
        Check("it will not charge full of air", Charge == 0.0, Charge.ToString());
        Panel("knobPump", "2"); drawn = 0.0; Pass(60);
        Check("pumped, both spaces are below the red and it charges full by itself", Get(core, "StatICPressureA") < 0.12 && Charge == 1.0, Get(core, "StatICPressureA") + " " + Charge);
        Check("  for the plan's 0.68 kWh, and the pumps' few Wh", Near(drawn, 0.678, 0.02), drawn.ToString());
        Panel("chkCoilFwd", "true"); Panel("chkCoilRear", "true"); Panel("chkCryo", "true"); drawn = 0.0; Pass(60);
        Check("a minute with the coils switched on and cold costs the batteries no more than their pumps do", drawn < 0.1, drawn + " kWh");
        Panel("aaRailCharge", "false"); Pass(3); Panel("aaRailCharge", "true"); Turn(); Turn();
        Check("  the load meter reads what is asked of them: most of its scale while the rail charges", Of<double>(State, "Load") > 0.35 && Of<double>(State, "Load") <= 1.0, Of<double>(State, "Load").ToString());
        Pass(40);
        Check("  and next to nothing once it is full", Of<double>(State, "Load") < 0.02, Of<double>(State, "Load").ToString());
        Panel("chkIgnition", "true"); Turn(); Turn();
        Check("thrown before the test shot and the rest, the igniter shuts it all down and nothing is lit", !Lit && Panel("knobBus") == "0" && core.strCODef == Stem + "ChamberOff", Panel("knobBus") + " " + core.strCODef);
        Pass(5);
        Check("  and the charge has gone", Charge == 0.0, Charge.ToString());

        Build(0); Prime(); Pass(60);
        object s = State;
        Check("a test shot is refused with none charged and taken when all are", Fire());
        double at = now;
        Turn(); Turn(); Turn();
        double through = Of<double>(s, "Passed");
        Check("  the slug is in the rail, faster as it goes, and the sections behind it are empty", through > 0.05 && through < 3 && Of<bool>(s, "Shooting") && Charge < 1.0 && (double)s.GetType().GetMethod("Cell", Any).Invoke(s, new object[] { 6 }) == 1.0, through.ToString());
        while (Of<bool>(s, "Shooting") && now - at < 10) Turn();
        Check("  out of the chamber end after the slowed time of a seven-section shot, and the rail is proved", Near(now - at, 2.0 * 7 * 0.96 / 600000.0 * 100000.0, 0.3) && Panel("chkAlign") == "true", (now - at).ToString());
        Panel("chkIgnition", "true"); Turn(); Turn();
        Check("lit too soon, before the rail has charged again: it does not light", !Lit);
        foreach (string k in new[] { "chkCryo", "chkCoilFwd", "chkCoilRear", "chkFuelReg", "chkPellet" })
        {
            Build(0); StartUp();
            bool lit = Lit; double wall = Get(core, "StatICABLWall");
            Panel(k, "false"); Turn(); Turn();
            Check("lit, then " + k.Substring(3) + " switched off: out, and the core unhurt", lit && !Lit && Panel("knobBus") == "0" && Get(core, "StatICABLWall") - wall < 0.01, lit + " " + Lit + " " + (Get(core, "StatICABLWall") - wall));
        }
        Build(0); StartUp();
        Check("lit with its generator on, it asks the batteries for nothing", Lit && Of<double>(State, "Load") == 0.0, Of<double>(State, "Load").ToString());
        Panel("chkIgnition", "false");
        BusOn(); Panel("knobBus", "0"); Turn(); Turn();
        Check("opening the bus puts it out", !Lit && !ship.bFusionReactorRunning);
        Pass(3);
        Check("  and what was pumped out stays out for a while", Get(core, "StatICPressureA") < 0.12, Get(core, "StatICPressureA").ToString());
        Turn(7200.0);
        Check("  but not for hours", Get(core, "StatICPressureA") > 0.9, Get(core, "StatICPressureA").ToString());
    }

    private static void Flying()
    {
        Console.WriteLine("Under thrust");
        Build(0); StartUp();
        CondOwner he = Aboard.Single(c => c.strCODef == "ItmCanisterLHe02");
        Throttle(true); Pass(10);
        Check("350 t: full thrust, 3.15 MN", Near(thrust, 3.15e6, 100.0), thrust.ToString());
        double had = Get(he, "StatSolidHe3"), from = now;
        Pass(360);
        Check("  400 kg of helium-3 an hour", Near((had - Get(he, "StatSolidHe3")) / (now - from) * 3600.0, 400.0, 1.0), ((had - Get(he, "StatSolidHe3")) / (now - from) * 3600.0).ToString());
        Check("  the core at its working point, held there by five pumps", Near(Get(core, "StatICCoreTemp"), 0.725, 0.002), Get(core, "StatICCoreTemp").ToString());
        Check("  no stock figure left on the parts that stand in: the breech draws nothing and is not switched off", !breech.mapConds.ContainsKey("StatPower") && !breech.mapConds.ContainsKey("IsOverrideOff") && Sections.All(x => !x.mapConds.ContainsKey("StatPower")));
        double wear = Sections.Average(x => Get(x, "StatDamage") / Get(x, "StatDamageMax"));
        double expect = 1.5844382307706396E-08 * (now - from + 10) / 2;
        Check("  every section worn, at ten times a stock laser's rate", Sections.All(x => Get(x, "StatDamage") > 0) && wear > expect * 0.7 && wear < expect * 1.3, wear + " " + expect);

        looks = 0; Pass(27);
        Check("  and in a hundred turns the ship is not searched once", looks == 0, looks.ToString());

        // A save and a reload mid-burn.
        double worn = Get(Sections[0], "StatDamage"), out1 = Get(core, "TsNone");
        Become("Ignition");
        drive.GetMethod("Forget", Any).Invoke(null, null);
        Turn(); Turn(); Pass(3);
        Check("saved and loaded again under thrust: lit, thrusting, its vacuum and wear kept", Lit && Near(thrust, 3.15e6, 100.0) && Get(core, "StatTsRailBoreDrawn") > 0.9 && Get(Sections[0], "StatDamage") >= worn, thrust + " " + Get(core, "StatTsRailBoreDrawn"));

        // A long step: the same fuel and wear as the seconds it stands for.
        foreach (CondOwner x in Sections) Set(x, "StatDamage", 0.0);
        had = Get(he, "StatSolidHe3");
        Turn(3600.0);
        Check("an hour in one step: 400 kg, still lit", Lit && Near(had - Get(he, "StatSolidHe3"), 400.0, 1.0), (had - Get(he, "StatSolidHe3")).ToString());
        wear = Sections.Average(x => Get(x, "StatDamage") / Get(x, "StatDamageMax"));
        Check("  and an hour's wear", wear > 1.58e-08 * 3600 * 0.15 && wear < 1.59e-08 * 3600, wear.ToString());

        Throttle(false); Pass(5);
        Check("off: no thrust, still lit", thrust == 0.0 && Lit);

        // Too light, and cooling short.
        mass = 100000.0; Throttle(true); Pass(3);
        Check("100 t: over 3 g, so the safety gives nothing at all and puts the lever back", thrust == 0.0 && Panel("slidCycle") == "0", thrust + " " + Panel("slidCycle"));
        mass = 107100.0; Throttle(true); Pass(4);
        Check("107.1 t: just inside 3 g, full thrust", Near(thrust, 3.15e6, 100.0), thrust.ToString());
        Throttle(false); Pass(4);
        Build(0, 7, 3, 3); StartUp(); Throttle(true); Pass(5);
        Check("three pumps, short of the 3.7 it needs, the safety on: lit but no thrust", Lit && thrust == 0.0, thrust.ToString());
        Panel("aaTorchSafetyOff", "1"); Throttle(true); Pass(5);
        double hot = Get(core, "StatICCoreTemp");
        Pass(10);
        Check("  safety off: thrust, and the core heats", Near(thrust, 3.15e6, 100.0) && Get(core, "StatICCoreTemp") > hot + 0.05, thrust + " " + hot + " " + Get(core, "StatICCoreTemp"));
    }

    /// <summary>Lit and under thrust, something happens to the rail.</summary>
    private static void Breaks(string what, string fault, Action happens, int broken)
    {
        Build(0); StartUp(); Throttle(true); Pass(5);
        bool was = Lit && thrust > 3e6;
        happens(); Turn();
        Check(what + ", lit and under thrust: out in that turn, " + fault, was && !Lit && !ship.bFusionReactorRunning && Faults == fault, "lit before " + was + ", after " + Lit + ", " + Faults);
        Check("  the panel is told which: " + (broken < 0 ? "none" : "S" + (broken + 1)), Of<int>(Line, "Broken") == broken, Of<int>(Line, "Broken").ToString());
        Prime(); Pass(60);
        double limit = fault.Contains("Breech") ? 0.0 : broken >= 0 ? broken / 7.0 : 1.0;
        Check("  it charges as far as that and no farther, and will neither fire nor light", Near(Charge, limit, 0.001) && !Fire(), Charge.ToString());
        Panel("chkAlign", "true"); Panel("chkIgnition", "true"); Turn(); Turn();
        Check("  even with the igniter thrown", !Lit);
    }

    private static void Swap(int i, string kind, double off = 0.0, int turn = 0)
    {
        double along = -4 - 3 * (Sections.Count - 1 - i);
        Take(Sections[i]);
        if (kind != null) Sections[i] = Put(Stem + kind, along, off, turn);
    }

    private static void Faulty()
    {
        Console.WriteLine("What can be wrong with a rail (section 5 of the plan)");
        Breaks("section 3 broken", "Section", () => Swap(2, "SectionDmg"), 2);
        Breaks("section 3 taken out", "Section", () => Swap(2, null), 2);
        Breaks("section 3 a tile out of line", "Section", () => Swap(2, "Section", 1.0), 2);
        Breaks("section 3 laid across the line", "Section", () => Swap(2, "Section", 0.0, 1), 2);
        Breaks("the breech broken", "Breech", () => { Take(breech); breech = Put(Stem + "BreechDmg", -25, 0); }, -1);
        Breaks("the breech facing away", "Breech", () => { Take(breech); breech = Put(Stem + "Breech", -25, 0, 2); }, -1);
        Breaks("the breech taken out", "Breech", () => Take(breech), -1);
        Breaks("no crossing", "Crossing", () => Swap(3, "Section"), -1);
        Breaks("two crossings", "Crossing", () => Swap(4, "Crossing"), -1);
        Breaks("the crossing off the middle", "Crossing", () => { Swap(3, "Section"); Swap(1, "Crossing"); }, -1);
        Build(0); StartUp(); Swap(6, "Section", 0.0, 2); Turn();
        Check("a section laid end for end works as well as any", Lit && Faults == "None", Faults);
        foreach (int n in new[] { 4, 5, 6, 8, 10, 11 })
        {
            Build(0, n, n / 2); StartUp();
            bool may = n >= 5 && n <= 10;
            Throttle(true); Pass(6);
            Check(n + " sections: " + (may ? "lights, " + (thrust / 1e6).ToString("0.000") + " MN" : "will not light, RAIL"), may ? Lit && Faults == "None" && thrust > 2.9e6 : !Lit && Faults.Contains("Length"), Faults + " " + Lit + " " + thrust);
        }
        Build(0); Set(Sections[4], "StatDamage", 2.4); StartUp(); Throttle(true); Pass(6);
        Check("one section at 60%: it runs, and all seven work as hard as that one", Lit && Near(Of<double>(Line, "Worst"), 0.6, 1e-3) && thrust < 3.0e6 && thrust > 2.4e6, thrust.ToString());
        Build(0); foreach (CondOwner x in Aboard.Where(c => c.strCODef == "ItmFusionFuelRegulator01").ToList()) Take(x);
        StartUp();
        Check("with no fuel regulator on the breech it does not light", !Lit);
        Check("nothing went wrong inside a hook", Told.Count == 0, string.Join("; ", Told.Take(3).ToArray()));
    }

    /// <summary>A stock laser plant beside all this: the hooks leave its routine alone.</summary>
    private static void Laser()
    {
        Console.WriteLine("A stock core is left alone");
        Build(0); foreach (CondOwner x in Aboard.Where(c => c.strCODef.StartsWith(Stem)).ToList()) Take(x);
        Cores.Clear();
        core = Place("ItmFusionReactorCore01Batt", 100, 100); Wake(core, new Dictionary<string, string> { { "knobBus", "2" }, { "knobPump", "2" } });
        Time(0.27); Runs.Invoke(Cores[core], new object[] { 0.27 });
        Check("its turn is the game's own: no rail read, its lists and its pressure the game's", State == null && core.mapConds.Keys.All(k => !k.Contains("TsRail")), string.Join(",", core.mapConds.Keys.Where(k => k.Contains("TsRail")).ToArray()));
    }

    // ---------------------------------------------------------------- putting it down

    private static readonly Dictionary<string, Tile> Tiles = new Dictionary<string, Tile>();
    private static Powered battery;             // on the reactor's supply, wherever it is asked for
    private static Tile TileOf(string key)
    {
        HashSet<string> marks;
        if (!Deck.TryGetValue(key, out marks)) return null;
        Tile t;
        if (!Tiles.TryGetValue(key, out t))
        {
            Tiles[key] = t = WatchTests.Alive<Tile>();
            t.coProps = WatchTests.Alive<CondOwner>();
            t.aConnectedPowerCOs = new List<Powered>();
        }
        t.aConnectedPowerCOs.Clear();
        if (battery != null) t.aConnectedPowerCOs.Add(battery);
        t.coProps.mapConds = marks.ToDictionary(m => m, m => Cond(m, 1.0));
        return t;
    }

    /// <summary>A part ready to be put down, turned this many quarters clockwise by the game's own turning of its tile lists.</summary>
    private static Item Held(string kind, int quarter)
    {
        JsonItemDef d = DataHandler.dictItemDefs[DataHandler.dictCOs[kind].strItemDef];
        Item it = WatchTests.Alive<Item>();
        int w = d.nCols, h = d.aSocketAdds.Length / d.nCols;
        Func<string[], List<Loot>> lists = names => names.Select(n => DataHandler.GetLoot(n)).ToList();
        it.aSocketAdds = lists(d.aSocketAdds); it.aSocketReqs = lists(d.aSocketReqs); it.aSocketForbids = lists(d.aSocketForbids);
        for (int i = 0; i < ((quarter % 4) + 4) % 4; i++)
        {
            it.aSocketReqs = TileUtils.RotateTilesCW(it.aSocketReqs, w + 2); it.aSocketForbids = TileUtils.RotateTilesCW(it.aSocketForbids, w + 2); it.aSocketAdds = TileUtils.RotateTilesCW(it.aSocketAdds, w);
            int t = w; w = h; h = t;
        }
        it.nWidthInTiles = w; it.nHeightInTiles = h;
        return it;
    }
    private static bool Fits(Item it, Vector2 middle) { return it.CheckFit(new Vector3(middle.x, middle.y, 0f), ship); }
    private static void Lay(Item it, Vector2 middle)
    {
        for (int y = 0; y < it.nHeightInTiles; y++)
            for (int x = 0; x < it.nWidthInTiles; x++)
                Deck[Key(middle.x - (it.nWidthInTiles - 1) / 2.0 + x, middle.y + (it.nHeightInTiles - 1) / 2.0 - y)].UnionWith(it.aSocketAdds[y * it.nWidthInTiles + x].GetLootNames());
    }

    private static void NewDeck()
    {
        Deck.Clear(); Tiles.Clear();
        for (int x = 40; x <= 160; x++) for (int y = 40; y <= 160; y++) Deck[Key(x, y)] = new HashSet<string> { "IsFloor", "IsFloorSealed" };
    }
    /// <summary>The middle of a part whose top left tile on the drawing (31 by 9) is this and which takes up this much of it, on a deck turned with the reactor.</summary>
    private static Vector2 OnDrawing(int col, int row, int w, int h) { return At(col + (w - 1) / 2.0 - 26.0, 5.0 - (row + (h - 1) / 2.0)); }

    private static void Fitting()
    {
        Console.WriteLine("Putting the approved layout down, part by part, by the game's own fit check");
        // Kind, top left tile as drawn, quarter turns, and the size it takes up as drawn.
        var layout = new List<object[]> { new object[] { Stem + "ChamberOff", 24, 4, 0 }, new object[] { Stem + "Breech", 0, 4, 0 } };
        for (int i = 0; i < 7; i++) layout.Add(new object[] { Stem + (i == 3 ? "Crossing" : "Section"), 3 + 3 * i, 5, 0 });
        layout.Add(new object[] { "ItmFusionFuelRegulator01", 0, 0, 0 });
        foreach (int[] p in new[] { new[] { 24, 2, 0 }, new[] { 26, 2, 0 }, new[] { 25, 6, 2 }, new[] { 27, 6, 2 }, new[] { 28, 3, 1 } }) layout.Add(new object[] { "ItmFusionCryoPump01Off", p[0], p[1], p[2] });
        layout.Add(new object[] { "ItmFusionPelletFeeder01Off", 28, 5, 1 });
        layout.Add(new object[] { "ItmFusionMHDGenerator01Off", 28, 6, 1 });
        ship = (Ship)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Ship));
        WatchTests.Set(ship, "aDocksys", new List<CondOwner>());
        for (int q = 0; q < 4; q++)
        {
            heading = q; NewDeck();
            Vector2 hole = At(0, 0);
            Check("turned " + 90 * q + ": the chamber will not go on a whole floor: it wants its hole", !Fits(Held(Stem + "ChamberOff", q), hole));
            Deck[Key(hole.x, hole.y)].Clear();
            Item reg = Held("ItmFusionFuelRegulator01", q);
            Check("  nor a regulator on bare deck", !Fits(reg, OnDrawing(0, 0, 3, 5)));
            List<string> bad = new List<string>();
            foreach (object[] p in layout)
            {
                string kind = (string)p[0];
                Item drawnSo = Held(kind, (int)p[3]), it = Held(kind, q + (int)p[3]);
                Vector2 middle = OnDrawing((int)p[1], (int)p[2], drawnSo.nWidthInTiles, drawnSo.nHeightInTiles);
                if (!Fits(it, middle)) { bad.Add(kind + " at " + p[1] + "," + p[2]); continue; }
                Lay(it, middle);
                if (Fits(it, middle)) bad.Add(kind + " twice in one place");
            }
            Check("  all " + layout.Count + " parts of the layout go down where the drawing has them, and none on top of another", bad.Count == 0, string.Join("; ", bad.ToArray()));
            int sealedNow = Deck[Key(hole.x, hole.y)].Contains("IsFloorSealed") ? 1 : 0;
            Check("  the chamber closes the hole in the floor", sealedNow == 1);
        }
        // Every place and every way round a stock part can be put against a chamber and a breech.
        int took = 0;
        List<string> strays = new List<string>();
        for (int q = 0; q < 4; q++)
        {
            heading = q; NewDeck();
            Vector2 hole = At(0, 0), end = At(-25, 0);
            Deck[Key(hole.x, hole.y)].Clear();
            Lay(Held(Stem + "ChamberOff", q), hole); Lay(Held(Stem + "Breech", q), end); Lay(Held(Stem + "Section", q), At(-4, 0));
            HashSet<string> sockets = new HashSet<string>(new[] { At(-1, 1), At(1, 1), At(-1, -1), At(1, -1), At(2, 1), At(2, 0), At(2, -1), At(-25, 1), At(-25, -1) }.Select(v => Key(v.x, v.y)));
            HashSet<string> used = new HashSet<string>();
            foreach (string kind in new[] { "ItmFusionCryoPump01Off", "ItmFusionPelletFeeder01Off", "ItmFusionFuelRegulator01", "ItmFusionMHDGenerator01Off" })
                for (int r = 0; r < 4; r++)
                {
                    Item it = Held(kind, r);
                    double hx = (it.nWidthInTiles - 1) / 2.0, hy = (it.nHeightInTiles - 1) / 2.0;
                    for (int x = 60; x <= 140; x++)
                        for (int y = 60; y <= 140; y++)
                        {
                            Vector2 middle = new Vector2((float)(x + hx), (float)(y - hy));
                            if (!Fits(it, middle)) continue;
                            took++;
                            // The tile it plugs in on is the one that asks for a core's tile.
                            for (int i = 0; i < it.aSocketReqs.Count; i++)
                                if (it.aSocketReqs[i].GetLootNames().Contains("IsFusionReactorCoreFixture"))
                                {
                                    int w = it.nWidthInTiles + 2;
                                    string plug = Key(middle.x - hx - 1 + i % w, middle.y + hy + 1 - i / w);
                                    if (sockets.Contains(plug)) used.Add(plug); else strays.Add(kind + " " + r + " at " + plug);
                                }
                        }
                }
            Check("turned " + 90 * q + ": stock parts plug into all nine sockets and nowhere else", used.Count == 9 && strays.Count == 0, used.Count + " " + string.Join("; ", strays.Take(4).ToArray()));
        }
        Check("  (" + took + " ways in all)", took > 100);
        NewDeck(); heading = 0;
        Lay(Held(Stem + "Crossing", 0), At(0, 0));
        Check("a crossing can be walked over and nothing can be put on it; a section can do neither", !Deck[Key(At(0, 0).x, At(0, 0).y)].Contains("IsObstruction") && !Fits(Held("ItmFusionPelletFeeder01Loose", 0), At(0, 0))
            && DataHandler.dictLoot["TILFixtureAdds"].GetLootNames().Contains("IsObstruction"));
    }

    // ---------------------------------------------------------------- setting up

    private delegate float FloatFn();
    private delegate float RangeFn(float a, float b);
    // ---------------------------------------------------------------- by hand, at the panel

    private static object panel, face;
    /// <summary>The mod's own start-up panel at this reactor, less its pictures: what it reads and what its levers do.</summary>
    private static void Sit()
    {
        Type t = torch.GetType("Torchship.RailStartPanel", true), f = torch.GetType("Torchship.StartFace", true);
        panel = typeof(WatchTests).GetMethod("Alive", Any).MakeGenericMethod(t).Invoke(null, null);
        foreach (string list in new[] { "batteries" }) t.GetField(list, Any).SetValue(panel, Activator.CreateInstance(t.GetField(list, Any).FieldType));
        face = Activator.CreateInstance(f, Any, null, new object[] { "" }, null);
        t.GetField("face", Any).SetValue(panel, face);
        WatchTests.Set(panel, "dictPropMap", new Dictionary<string, string>()); WatchTests.Set(panel, "strCOKey", "Panel A");
        Look();
    }
    private static void At()
    {
        WatchTests.Set(panel, "strCoSelfID", core.strID); WatchTests.Set(panel, "coSelfTemp", core);
    }
    private static object Scene { get { return face.GetType().GetField("Now", Any).GetValue(face); } }
    private static void Look() { At(); panel.GetType().GetMethod("Read", Any).Invoke(panel, null); panel.GetType().GetMethod("Move", Any).Invoke(panel, new object[] { 0.27f }); }
    private static void Press(string control)
    {
        At();
        panel.GetType().GetMethod("Press", Any).Invoke(panel, new object[] { face.GetType().GetField(control, Any).GetRawConstantValue() });
        // The game takes the core out of its cold form as its supply comes on.
        if (control == "Bus" && Panel("knobBus") == "2" && core.strCODef != Stem + "ChamberBatt") Become("Batt");
        Look();
    }
    private static bool Shows(string what) { return Of<bool>(Scene, what); }
    private static int Done { get { MethodInfo m = Scene.GetType().GetMethod("Done", Any); return Enumerable.Range(0, 10).Count(i => (bool)m.Invoke(Scene, new object[] { i })); } }
    private static int RefusedStep { get { return Of<int>(face, "refused"); } }

    private static void Hands()
    {
        Console.WriteLine("Starting it by hand, on the mod's own panel");
        WatchTests.Set(CrewSim.objInstance, "fTimeCoeffPause", 1f);
        CondOwner store = Place("ItmCanisterLHe01", 230, 200);
        battery = WatchTests.Alive<Powered>(); battery.co = store; WatchTests.Set(battery, "fMaxStored", 80.0);
        Build(0); Turn(); Sit();
        Check("cold: nothing done, both spaces full of air, and the ship's own weight, tanks and pull at full thrust", Done == 0 && !Shows("On") && Near(Of<double>(Scene, "Bore"), 1.0, 0.01) && Near(Of<double>(Scene, "Tonnes"), 350.0, 0.1) && Near(Of<double>(Scene, "Pull"), 3.15e6 / 350000.0 / 9.80665, 0.01));
        Press("Purge"); Press("Charge");
        Check("with the bus open no other lever moves, and step 1 is pointed to", Panel("knobPump") == "0" && Panel("aaRailCharge") != "true" && RefusedStep == 0);
        Press("Bus");
        Check("bus closed, as the game's knob does it: the off mark is gone from the core and its setting is written", Panel("knobBus") == "2" && !core.mapConds.ContainsKey("IsOverrideOff") && Shows("On"));
        Set(store, "StatPower", 60.0); Look();
        Check("  and the first meter reads the battery on its supply, the second nothing", Near(Of<double>(Scene, "Battery1"), 0.75, 1e-6) && Of<double>(Scene, "Battery2") == 0.0, Of<double>(Scene, "Battery1").ToString());
        Turn(); foreach (string k in new[] { "Purge", "Cryo", "Coils", "Regulator", "Charge" }) Press(k);
        Check("five more levers thrown: the game's own settings follow", Panel("knobPump") == "2" && new[] { "chkCryo", "chkCoilFwd", "chkCoilRear", "chkFuelReg", "aaRailCharge" }.All(k => Panel(k) == "true"));
        Press("Shot"); Check("a test shot too soon is refused, and its own lamp says so", RefusedStep == 6 && !Of<bool>(State, "Shooting"));
        Press("Cap"); Press("Ignite");
        Check("so is the igniter, and unlike the stock panel nothing is shut down for it", RefusedStep == 9 && Panel("chkIgnition") != "true" && Panel("knobBus") == "2");
        Pass(60); Look();
        Check("a minute later six steps are done", Done == 6 && Of<double>(Scene, "Charged") == 1.0, Done.ToString());
        Press("Shot"); Turn(); Turn(); Look();
        double at = Of<double>(Scene, "Passed");
        Check("the test shot is fired and its slug is on the panel", at > 0.0 && at < 7.0, at.ToString());
        Pass(4); Look(); Check("  and the rail is proved", Shows("Proved") && Of<double>(Scene, "Passed") < 0.0);
        Press("Target"); Press("Generator"); Pass(30); Look();
        Check("target and generator in, the rail charged again: ready", Done == 9 && Of<bool>(Scene, "Ready"), Done.ToString());
        Press("Ignite"); Turn(); Turn(); Look(); bool early = Shows("Able"); Pass(30); Look();
        Check("lit, all ten steps done, the generator carrying the ship", Lit && Done == 10 && Shows("Lit") && Shows("Generating") && Of<double>(Scene, "Load") == 0.0, Done + " " + Shows("Generating"));
        Check("  and able to thrust once its core is warm", !early && Shows("Able"));
        Press("Thrust"); Pass(3); Look();
        Check("THRUST: the enable and the lever go over together and she is under way", Panel("knobRatio") == "1" && Panel("slidCycle") == "1" && thrust > 0.0 && Shows("Firing") && Shows("Thrust"), thrust.ToString());
        Press("Thrust"); Pass(1); Look();
        Check("  and off", Panel("slidCycle") == "0" && !Shows("Firing") && Shows("Lit"));
        mass = 90000.0; Pass(1); Look();
        Press("Thrust"); Check("at 90 t she is too light, and the lever stays where it is", Shows("TooLight") && Panel("slidCycle") == "0");
        Press("Guard"); Press("Safety"); Pass(1); Look();
        Check("the safety off is the reactor's own setting, the nav console's too, and the limit is the crew's 8 g", Panel("aaTorchSafetyOff") == "1" && Of<double>(Scene, "Limit") == 8.0 && !Shows("TooLight"));
        var console = new Dictionary<string, string> { { "bTorchSafety", "true" } };
        CondOwner desk = WatchTests.Alive<CondOwner>(); desk.ship = ship;
        torch.GetType("Torchship.RailPanels", true).GetMethod("NavInitPre", Any).Invoke(null, new object[] { desk, console });
        Check("  and the nav console opens on it as the reactor has it, not as it last had it itself", console["bTorchSafety"] == "false");
        Press("Thrust"); Pass(1); Look(); Check("  and she flies at 3.6 g", Shows("Firing") && Near(Of<double>(Scene, "Pull"), 3.57, 0.02), Of<double>(Scene, "Pull").ToString());
        Press("Guard"); Pass(1); Look();
        Check("shutting its cap puts the safety back on, and that takes the thrust off", Panel("aaTorchSafetyOff") == "0" && !Shows("Firing") && Shows("Lit"));
        mass = 350000.0; Panel("bNWZ", "true"); Press("Thrust");
        Check("inside a station's no-wake zone THRUST does not move", Panel("slidCycle") == "0"); Panel("bNWZ", "false");
        Press("Cap"); Turn(); Turn(); Look();
        Check("shutting the igniter's cap puts it out and everything back to rest", !Lit && !Shows("On") && Done <= 1 && !Shows("CapUp") && new[] { "chkCryo", "chkCoilFwd", "chkFuelReg", "chkPellet", "chkMHDOn", "chkIgnition", "aaRailCharge" }.All(k => Panel(k) == "false"), Done.ToString());

        Build(0); Turn(); StartUp(); Sit();
        Check("the panel opened on a reactor already lit shows it lit, with the igniter's cap up", Shows("Lit") && Shows("CapUp") && Done == 10);
        Build(0); Turn(); Sit(); Press("Bus"); Set(core, "IsOff", 1.0);
        for (int i = 0; i < 30; i++) { At(); panel.GetType().GetMethod("Move", Any).Invoke(panel, new object[] { 0.27f }); }
        bool held = Panel("knobBus") == "2";
        for (int i = 0; i < 10; i++) { At(); panel.GetType().GetMethod("Move", Any).Invoke(panel, new object[] { 0.27f }); }
        Check("closed on a ship with no power, the bus drops out again after ten seconds", held && Panel("knobBus") == "0");
    }

    // ---------------------------------------------------------------- the look of wear

    private static readonly List<Item> Painted = new List<Item>();
    private static int refreshes;

    private static class WearStubs
    {
        /// <summary>In place of the game's own refresh, which wants its screens and a shader; the mod's hook behind it still runs.</summary>
        internal static bool Refresh() { refreshes++; return false; }
        internal static void Paint(Item __instance) { Painted.Add(__instance); }
        internal static bool Made(ref Material __result) { __result = null; return false; }
        internal static bool Skip() { return false; }
    }

    /// <summary>Gives a part its picture as the game does when it has just made it (Item.SetData), then asks for its wear to be shown, as the game does once the part's conditions are on it.</summary>
    private static Item Dress(CondOwner co, bool show = true)
    {
        JsonItemDef d = Laid(co);
        Item it = WatchTests.Alive<Item>();
        it.jid = d; it.rend = WatchTests.Alive<Renderer>();
        WatchTests.Set(it, "strImgOverride", d.strImg); WatchTests.Set(it, "strImgNormOverride", d.strImgNorm); WatchTests.Set(it, "strImgDamagedOverride", d.strImgDamaged);
        WatchTests.Set(it, "_co", co); WatchTests.Set(co, "_itemComponentReference", it);
        if (show) it.VisualizeOverlays();
        return it;
    }

    private static string Normal(Item it) { return (string)typeof(Item).GetField("strImgNormOverride", Any).GetValue(it); }
    private static string Under(Item it) { return (string)typeof(Item).GetField("strImgDamagedOverride", Any).GetValue(it); }
    private static void Worn(CondOwner co, double share) { Set(co, "StatDamage", share * Get(co, "StatDamageMax")); }

    private static readonly Dictionary<CondOwner, Destructable> Checks = new Dictionary<CondOwner, Destructable>();
    /// <summary>A part worn this far, seen by the game's own check of its damage, which it makes whenever the damage has changed and which asks for the wear to be shown again.</summary>
    private static void Hurt(CondOwner co, double share)
    {
        Worn(co, share);
        Destructable d;
        if (!Checks.TryGetValue(co, out d))
        {
            d = WatchTests.Alive<Destructable>();
            WatchTests.Set(d, "co", co); d.aChecks = new List<DestCheck>();
            d.SetData(DataHandler.dictCOs[co.strCODef].aUpdateCommands.First(c => c.StartsWith("Destructable,StatDamage,")).Split(','));
            Checks[co] = d;
        }
        d.DamageCheck();
    }

    private static void Wearing()
    {
        Console.WriteLine("Wear, on the parts' pictures");
        Harmony stand = new Harmony("test.wear");
        stand.Patch(AccessTools.Method(typeof(Item), "VisualizeOverlays"), new HarmonyMethod(typeof(WearStubs).GetMethod("Refresh", Any)));
        stand.Patch(AccessTools.Method(typeof(DataHandler), "GetMaterial"), new HarmonyMethod(typeof(WearStubs).GetMethod("Made", Any)));
        stand.Patch(AccessTools.PropertySetter(typeof(Renderer), "sharedMaterial"), new HarmonyMethod(typeof(WearStubs).GetMethod("Skip", Any)));
        MethodInfo alt = typeof(Item).GetMethods(Any).Single(m => m.Name == "SetAlt" && m.GetParameters().Length > 1);
        stand.Patch(alt, null, new HarmonyMethod(typeof(WearStubs).GetMethod("Paint", Any)));
        try
        {
            Build(0);
            const string Wide = "ItmTsStationNavWide";
            string[] fitted = { Stem + "Breech", Stem + "Section", Stem + "Crossing", Stem + "ChamberOff", Stem + "ChamberBatt", Stem + "ChamberIgnition", Wide, Wide + "Off" };
            List<string> bad = new List<string>();
            foreach (string f in fitted)
            {
                string pic = f.StartsWith(Stem + "Chamber") ? Stem + "Chamber" : f.StartsWith(Wide) ? Wide : f, n = pic + "n", w = pic + "Wornn";
                CondOwner co = Place(f, 300 + 10 * bad.Count, 300);
                Item it = Dress(co);
                Action<double, string> at = (share, want) =>
                {
                    Hurt(co, share);
                    if (Normal(it) != want || it.ImgOverride != pic || Under(it) != pic + "Worn") bad.Add(f + " at " + share + ": " + it.ImgOverride + " " + Normal(it) + " " + Under(it));
                };
                if (Normal(it) != n) bad.Add(f + " new: " + Normal(it));
                at(0.3, n); at(0.45, n); at(0.5, n); at(0.51, w); at(0.9, w); at(0.45, w); at(0.4, w); at(0.51, w); at(0.45, w); at(0.39, n); at(0.45, n); at(0.6, w); at(0.0, n);
            }
            Check("each fitted working form of the rail and of the wide nav console: its worn normal above 0.5, its own again below 0.4, whichever it had between; its picture its own throughout, with the worn one, never the broken one, to show through it", bad.Count == 0, string.Join("; ", bad.Take(4).ToArray()));

            CondOwner part = Place(Stem + "Section", 400, 300);
            Item look = Dress(part);
            Painted.Clear(); refreshes = 0;
            for (int i = 0; i < 200; i++) { Worn(part, 0.55 + 0.001 * (i % 40)); look.VisualizeOverlays(); }
            Check("  asked two hundred times at more than half worn, it is painted once", refreshes == 200 && Painted.Count == 1, refreshes + " " + Painted.Count);

            // As a save is read: a new thing is made with its definition's pictures, its conditions are put back on it, then its wear is shown.
            foreach (string f in new[] { "Section", "ChamberIgnition" })
            {
                CondOwner was = Place(Stem + f, 410, 300), back = Place(Stem + f, 420, 300);
                Worn(was, 0.7);
                Item fresh = Dress(back, false);
                bool first = Normal(fresh) == Laid(back).strImgNorm;
                foreach (var c in was.mapConds) if (c.Value.bPersists) back.mapConds[c.Key] = Cond(c.Key, c.Value.fCount);
                fresh.VisualizeOverlays();
                Check(Stem + f + " saved at 0.7 and read back has its worn normal before anything else happens to it", first && was.mapConds["StatDamage"].bPersists && Normal(fresh) == Stem + (f == "Section" ? f : "Chamber") + "Wornn", Normal(fresh));
            }
            var made = PatchProcessor.GetOriginalInstructions(typeof(DataHandler).GetMethods(Any).Where(m => m.Name == "GetCondOwner").OrderByDescending(m => m.GetParameters().Length).First());
            Func<string, Type, int> call = (name, on) => made.FindIndex(i => i.operand is MethodInfo && ((MethodInfo)i.operand).Name == name && ((MethodInfo)i.operand).DeclaringType == on);
            Check("  and the game does it in that order: its conditions put back, then its wear shown", call("SetData", typeof(CondOwner)) >= 0 && call("VisualizeOverlays", typeof(Item)) > call("SetData", typeof(CondOwner)), call("SetData", typeof(CondOwner)) + " " + call("VisualizeOverlays", typeof(Item)));

            // The broken and crated forms, and anything else, are left as they are.
            bad.Clear();
            foreach (string f in new[] { Stem + "SectionDmg", Stem + "ChamberDmg", Stem + "SectionLoose", Stem + "BreechDmgLoose", Wide + "Dmg", Wide + "Loose", Wide + "DmgLoose", "ItmTsStationNav2", "ItmTsStationNavTandem", "ItmFusionLaserArray01", "ItmTsTank1x2O2" })
            {
                CondOwner co = Place(f, 430, 300);
                Item it = Dress(co);
                Painted.Clear();
                Worn(co, 0.9); it.VisualizeOverlays(); Worn(co, 0.1); it.VisualizeOverlays();
                if (Painted.Count != 0 || it.ImgOverride != Laid(co).strImg || Normal(it) != Laid(co).strImgNorm) bad.Add(f + " " + Normal(it));
            }
            Check("broken and crated ones, the two-panel and tandem consoles, the stock laser and a tank keep their own normals however worn", bad.Count == 0, string.Join("; ", bad.ToArray()));
            CondOwner other = Place(Stem + "Breech", 440, 300);
            Item dressed = Dress(other);
            dressed.SetAlt("SomeoneElses", "SomeoneElsesn", "blank");
            Painted.Clear(); Worn(other, 0.9); dressed.VisualizeOverlays();
            Check("one that something else has given a picture is left in it", Painted.Count == 0 && dressed.ImgOverride == "SomeoneElses");

            // Thrust wears the rail, and that alone brings the normal.
            Build(0); Turn();
            CondOwner s1 = Sections[0], s2 = Sections[1];
            Item i1 = Dress(s1), i2 = Dress(s2);
            Worn(s1, 0.4999); Worn(s2, 0.1); i1.VisualizeOverlays(); i2.VisualizeOverlays();
            bool before = Normal(i1) == Stem + "Sectionn";
            for (int i = 0; i < 20; i++) rail.GetMethod("Wear", Any).Invoke(null, new object[] { core, 400.0 * 10 });
            Check("a section at the edge of half worn gets its worn normal from thrust's own wear, and its neighbour at a tenth does not", before && Get(s1, "StatDamage") / Get(s1, "StatDamageMax") > 0.5 && Normal(i1) == Stem + "SectionWornn" && Normal(i2) == Stem + "Sectionn", Normal(i1) + " " + Normal(i2) + " " + Get(s1, "StatDamage") / Get(s1, "StatDamageMax"));
            Check("  and nothing went wrong inside the hook", Told.Count == 0, string.Join("; ", Told.Take(3).ToArray()));
        }
        finally { stand.UnpatchSelf(); }
    }

    private static readonly System.Random dice = new System.Random(20261226);
    private static readonly RangeFn Range = (a, b) => a + (b - a) * (float)dice.NextDouble();
    private static readonly FloatFn Chance = () => (float)dice.NextDouble(), Realtime = () => realtime, Frame = () => 0.27f, Speed = () => 1f;

    private static int Main(string[] args)
    {
        torch = Assembly.LoadFrom(args[0]);
        rail = torch.GetType("Torchship.Rail", true); drive = torch.GetType("Torchship.TorchDrive", true);
        Console.WriteLine("The rail reactor, in the game's own reactor routine");
        WatchTests.Engine();
        string home = WatchTests.Home("ts-rail-run");
        WatchTests.mono_add_internal_call("UnityEngine.Time::get_realtimeSinceStartup", Marshal.GetFunctionPointerForDelegate(Realtime));
        WatchTests.mono_add_internal_call("UnityEngine.Time::get_deltaTime", Marshal.GetFunctionPointerForDelegate(Frame));
        WatchTests.mono_add_internal_call("UnityEngine.Time::get_timeScale", Marshal.GetFunctionPointerForDelegate(Speed));
        WatchTests.mono_add_internal_call("UnityEngine.Random::Range", Marshal.GetFunctionPointerForDelegate(Range));
        WatchTests.mono_add_internal_call("UnityEngine.Random::get_value", Marshal.GetFunctionPointerForDelegate(Chance));
        EquipmentTests.Load(args[1].Split(':'));
        EquipmentTests.AdAspera(args[0]);
        string why = (string)torch.GetType("Torchship.Equipment", true).GetMethod("Make", Any).Invoke(null, new object[] { true });
        Check("the mod makes its parts", why == null, why);
        ManualLogSource log = new ManualLogSource("Torchship");
        log.LogEvent += (o, e) => { if ((e.Level & (LogLevel.Error | LogLevel.Fatal | LogLevel.Warning)) != 0) { Told.Add(Convert.ToString(e.Data)); Console.WriteLine("      log: " + Convert.ToString(e.Data)); } };
        Type plugin = torch.GetType("Torchship.Plugin", true);
        plugin.GetField("Log", Any).SetValue(null, log);
        var file = new BepInEx.Configuration.ConfigFile(System.IO.Path.Combine(home, "rail.cfg"), false) { SaveOnConfigSet = false };
        foreach (string k in new[] { "NewTorch", "TorchRates", "TorchNoWake", "TorchLiner" }) plugin.GetField(k, Any).SetValue(null, file.Bind("Test", k, true));
        plugin.GetField("TorchThrust", Any).SetValue(null, file.Bind("Test", "TorchThrust", 1.4f));
        plugin.GetField("TorchIdle", Any).SetValue(null, file.Bind("Test", "TorchIdle", 4.8f));
        plugin.GetField("TorchTopG", Any).SetValue(null, file.Bind("Test", "TorchTopG", 6f));
        plugin.GetField("LimiterList", Any).SetValue(null, file.Bind("Test", "LimiterList", (string)torch.GetType("Torchship.LimiterScale", true).GetField("DefaultText", Any).GetValue(null)));

        Harmony mods = new Harmony("test.mods"), stubs = new Harmony("test.stubs");
        Action<MethodBase, string> stub = (m, name) => { if (m == null) throw new Exception("no such routine for " + name); stubs.Patch(m, new HarmonyMethod(typeof(Stubs).GetMethod(name, Any)) { priority = Priority.Last }); };
        Action<MethodBase> parts = m => stubs.Patch(m, transpiler: new HarmonyMethod(typeof(Stubs).GetMethod("Parts", Any)));
        parts(AccessTools.Method(typeof(FusionIC), "ShutDown")); parts(AccessTools.Method(drive, "Core")); parts(rail.GetMethods(Any).Single(m => m.Name == "StateOf" && m.GetParameters()[0].ParameterType == typeof(CondOwner)));
        Type desk = torch.GetType("Torchship.RailStartPanel", true);
        parts(AccessTools.Method(desk, "Read")); parts(AccessTools.Method(desk, "Open", new[] { typeof(CondOwner), typeof(bool) }));
        stub(typeof(Ship).GetMethods(Any).Single(m => m.Name == "GetCOsAtWorldCoords1"), "Here");
        stub(AccessTools.PropertyGetter(typeof(Ship), "Reactor"), "First");
        stub(AccessTools.Method(typeof(CondOwner), "AddCondAmount", new[] { typeof(string), typeof(double), typeof(double), typeof(float) }), "Adds");
        stub(AccessTools.Method(typeof(CODicts), "GetTriggeredCOListByType"), "Tanks");
        stub(AccessTools.Method(typeof(Powered), "UserPowerExt"), "Draws");
        stub(AccessTools.Method(typeof(Ship), "SetThrust"), "Push");
        stub(AccessTools.PropertyGetter(typeof(Ship), "Mass"), "Weighs"); stub(AccessTools.PropertyGetter(typeof(Ship), "MassWithDockedShips"), "Weighs");
        stub(AccessTools.Method(typeof(Ship), "AddFluidMass"), "Skip");
        stub(AccessTools.Method(typeof(Debug), "LogWarning", new[] { typeof(object) }), "Skip");
        stub(AccessTools.Method(typeof(Ship), "UnlockFromOrbit"), "Skip");
        stub(AccessTools.Method(typeof(CrewSim), "UnlockAchievement"), "Skip");
        stub(AccessTools.Method(typeof(DataHandler), "GetInteraction"), "Nothing");
        stub(AccessTools.Method(drive, "IsOurs"), "Ours");
        stub(AccessTools.Method(typeof(Ship), "GetTileAtWorldCoords1"), "TileAt");
        stub(AccessTools.Method(typeof(Ship), "IsDocked"), "NotSo");
        stub(typeof(CondTrigger).GetMethods(Any).Single(m => m.Name == "Triggered" && m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == typeof(CondOwner) && m.DeclaringType == typeof(CondTrigger)), "Marked");
        CrewSim.objInstance = WatchTests.Alive<CrewSim>();
        CrewSim.objInstance.coDicts = (CODicts)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(CODicts));
        Ostranauts.Inventory.GUIInventory.instance = (Ostranauts.Inventory.GUIInventory)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Ostranauts.Inventory.GUIInventory));

        string bad = null;
        int n = 0;
        try { n = mods.CreateClassProcessor(rail).Patch().Count; } catch (Exception e) { bad = e.ToString(); }
        Check("Harmony fits the rail to the reactor's routine", bad == null && n == 1, bad ?? n.ToString());
        bad = null; n = 0;
        try { n = mods.CreateClassProcessor(torch.GetType("Torchship.WornNormals", true)).Patch().Count; } catch (Exception e) { bad = e.ToString(); }
        Check("and the worn normal to the game's own refresh of a part's wear", bad == null && n == 1, bad ?? n.ToString());
        drive.GetMethod("Install", Any).Invoke(null, new object[] { mods });
        bad = null;
        try { torch.GetType("Torchship.RailPanels", true).GetMethod("Install", Any).Invoke(null, new object[] { mods }); } catch (Exception e) { bad = e.ToString(); }
        Check("Harmony fits the rail reactor's panels to the game's", bad == null, bad);
        Check("and the drive", (bool)drive.GetField("_on", Any).GetValue(null));

        clock = (Condowner.Utils.Clock)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Condowner.Utils.Clock));
        WatchTests.Set(clock, "_isDisposed", true);        // it then gives the time it was last set to
        try { Fitting(); Lighting(); Flying(); Faulty(); Laser(); Hands(); Wearing(); }
        catch (Exception e) { Exception x = e; while (x is TargetInvocationException && x.InnerException != null) x = x.InnerException; Check("the scenes ran", false, x.ToString()); }
        Console.WriteLine(failed == 0 ? "All " + passed + " rail reactor checks passed." : failed + " of " + (passed + failed) + " rail reactor checks FAILED.");
        return failed == 0 ? 0 : 1;
    }
}
