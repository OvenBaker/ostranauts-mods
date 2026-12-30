// Cruise, flown outside the game round a real Venus. The bodies come from the game's own star system file; the ship's step, the
// choice of body, its pull, lift, drag, the docked group and Ship.Maneuver itself are the game's own code, with Ad Aspera's hooks
// on the air, the rotors and the step fitted by the real Harmony. Stood in for: a ship's mass (the saved mass with Ad Aspera's
// tanks), its tank of jet gas, how its rotors spin up, the void room that holds the outside air, and what the ship's step does
// besides moving it (wear, sparks, skills). Also: the board, made from the game's own data and put through the game's own tests
// for the console, the hand and the workbench. The panel's own code is run on parts that only remember what was done to them. Not tried here: how it is
// drawn, which needs the engine. Run by
// tools/flightplan-tests.sh.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using Torchship;
using Torchship.NavMods;
using HarmonyLib;
using Ostranauts.Inventory;
using Ostranauts.Core.Models;
using SolarSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal static partial class CruiseTests
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const double Epoch = 65627498854.0278, Km = 149597872.0, Metre = 1.0 / Cruise.Metres;
    private static int bad, ran;

    private static void Check(string what, bool ok, string saw = "")
    {
        ran++;
        if (!ok) bad++;
        Console.WriteLine((ok ? "  ok    " : "  FAIL  ") + what + (saw == "" ? "" : "   (" + saw + ")"));
    }

    private static T Blank<T>() { return (T)FormatterServices.GetUninitializedObject(typeof(T)); }

    private static FieldInfo Field(Type t, string name)
    {
        for (; t != null; t = t.BaseType) { FieldInfo f = t.GetField(name, Any | BindingFlags.DeclaredOnly); if (f != null) return f; }
        throw new Exception("no field " + name);
    }
    private static void Set(object o, string field, object v) { Field(o.GetType(), field).SetValue(o, v); }

    private static void Read<T>(string root, string kind, Dictionary<string, T> into)
    {
        foreach (string f in Directory.GetFiles(Path.Combine(root, kind), "*.json", SearchOption.AllDirectories)) DataHandler.JsonToData(f, into);
    }

    private static void Setting(Type plugin, string name, object to)
    {
        FieldInfo f = plugin.GetField(name, Any);
        if (f == null) throw new Exception("Ad Aspera has no setting " + name);
        object e = FormatterServices.GetUninitializedObject(f.FieldType);
        FieldInfo v = f.FieldType.GetField("_typedValue", Any);
        v.SetValue(e, Convert.ChangeType(to, v.FieldType));
        f.SetValue(null, e);
    }

    // ------------------------------------------------------------- a thing Unity would take for alive

    [DllImport("__Internal")] private static extern void mono_add_internal_call(string name, IntPtr method);
    private delegate int OffsetFn();
    private static readonly OffsetFn Offset = () => 0;
    private static readonly FieldInfo Ptr = typeof(UnityEngine.Object).GetField("m_CachedPtr", Any);
    private static IntPtr native;
    private static int ids;

    private static T Alive<T>() { object o = Blank<T>(); Ptr.SetValue(o, native); return (T)o; }

    private static void Give(CondOwner co, string cond, double amount)
    {
        Condition k = Blank<Condition>();
        k.strName = cond; k.fCount = amount;
        co.mapConds[cond] = k;
    }

    // ------------------------------------------------------------- ships

    /// <summary>A real ship, from the game's own files. None of these has a reactor, so there is no reactor fuel and it is as heavy wet as dry.</summary>
    private sealed class Kind
    {
        internal string Name;
        internal double Dry, Wet, Cargo, Wings, Gas;       // kg; Wings is the lift of its aerodynamic walls, in the game's figure
        internal int Cols, Rows, Distros;
        internal float Rotors, Jets;                // strength of its lift rotors, count of its thrusters
        internal double Twist;                      // what its rotors put on it while they run: they cancel in pairs
        internal string Says { get { return Name + " (" + (Dry / 1000).ToString("0.0") + " t dry, " + (Wet / 1000).ToString("0.0") + " t wet)"; } }
    }

    private static readonly Kind
        Squall = new Kind { Name = "Squall", Dry = 5778.4, Wet = 5778.4, Wings = 11300, Gas = 749, Cols = 26, Rows = 31, Distros = 2, Rotors = 900, Jets = 6 },
        Tricorn = new Kind { Name = "Tricorn", Dry = 1856.5, Wet = 1856.5, Wings = 2600, Gas = 375, Cols = 15, Rows = 16, Distros = 1, Rotors = 900, Jets = 2, Twist = 1.0 },
        Sundancer = new Kind { Name = "Sundancer", Dry = 1073.2, Wet = 1073.2, Wings = 1000, Cols = 17, Rows = 12, Rotors = 450 },
        Boomerang = new Kind { Name = "Boomerang", Dry = 2864.2, Wet = 2864.2, Wings = 8350, Gas = 375, Cols = 24, Rows = 15, Distros = 1, Rotors = 900, Jets = 2 },
        Myna = new Kind { Name = "Myna Mk. I", Dry = 12697, Wet = 18511, Cargo = 6000, Cols = 40, Rows = 20, Rotors = 225, Twist = 0.5 },
        Tow = new Kind { Name = "Myna Mk. I", Dry = 12697, Wet = 18511, Cols = 40, Rows = 20 };      // the same with no rotor

    private sealed class Extra { internal Kind Kind; internal double Gas, Kpa, Grip, Seen = double.NegativeInfinity, Mass; internal bool Turning; internal float Sputter = 1f; internal double G, Jump, Felt; }
    private static readonly Dictionary<Ship, Extra> extras = new Dictionary<Ship, Extra>();
    private static readonly List<string> log = new List<string>(), crewLog = new List<string>(), alarm = new List<string>();
    private static readonly HashSet<string> pilots = new HashSet<string>();
    private static Ostranauts.Ships.AIPilots.AIShip keeper;         // the game's station keeping, when it has the ship
    private static float step;                                      // the frame's length, for it
    private static float Speed() { return step > 0.1f ? 16f : 1f; }
    private delegate float SpeedFn();
    private static readonly SpeedFn Runs = Speed;
    private static bool fitted = true;
    private static CondOwner board;

    private static class Stubs
    {
        internal static bool Mass(Ship __instance, ref double __result) { __result = extras[__instance].Mass; return false; }
        internal static bool Grip(Ship __instance, ref float __result) { __result = (float)extras[__instance].Grip; return false; }
        internal static bool Twist(Ship __instance, ref float __result) { Extra e = extras[__instance]; __result = e.Turning ? (float)e.Kind.Twist : 0f; return false; }
        internal static bool Gas(Ship __instance, float fMassNeeded, ref float __result)
        {
            Extra e = extras[__instance];
            __result = (float)Math.Min(fMassNeeded, e.Gas);
            e.Gas -= __result;
            __result *= e.Sputter;
            return false;
        }
        internal static bool Left(Ship __instance, ref double __result) { __result = extras[__instance].Gas; return false; }
        // Rotors speed up when the ship is told to do something, and idle when it is not (Rotor.OnPlayerManeuver).
        internal static void Told(Ship __instance, float fX, float fY, float fR, Ship.EngineMode engineMode)
        {
            Extra e;
            if (extras.TryGetValue(__instance, out e)) e.Turning = engineMode != Ship.EngineMode.RCS && Math.Abs(fX) + Math.Abs(fY) + Math.Abs(fR) > 1e-5f;
        }
        internal static bool Air(Ship __instance, BodyOrbit boGrav, BodyOrbit boAtmo, Vector2 ptPORGrav)
        {
            Extra e = extras[__instance];
            if (boGrav == null || StarSystem.fEpoch - e.Seen < 0.33000001311302185) return false;
            e.Seen = StarSystem.fEpoch;
            BodyOrbit b = boAtmo ?? boGrav;
            JsonAtmosphere a = b.GetAtmosphereAtDistance((double)__instance.objSS.GetRadiusAU() + __instance.objSS.GetDistance(b.dXReal, b.dYReal));
            e.Kpa = a.GetTotalKPA();
            e.Grip = Math.Max(0.0, Math.Min(1.5, e.Kpa / 100.0));       // Ship.CurrentRotorEfficiency; Ad Aspera's hook does the rest
            LiftDrag.Invoke(__instance, new object[] { ptPORGrav });
            return false;
        }
        // Ship.Gravity, set once a step: what the crew feel, g. The game knocks down whoever stands when it changes by more than 1.
        internal static bool Feel(Ship __instance, double value)
        {
            Extra e = extras[__instance];
            e.Jump = Math.Max(e.Jump, Math.Abs(value - e.G));
            e.Felt = Math.Max(e.Felt, value);
            e.G = value;
            return false;
        }
        internal static bool Skip() { return false; }
        internal static bool No(ref bool __result) { __result = false; return false; }
        internal static bool Least(ref float __result, float __0) { __result = __0; return false; }
        internal static bool LeastD(ref double __result, double __0) { __result = __0; return false; }
        internal static bool Log(string strEntry) { log.Add(strEntry); return false; }
        internal static bool Crew(string strMsg) { crewLog.Add(strMsg); return false; }
        internal static bool Alarm(string strMessageName) { alarm.Add(strMessageName); return false; }
        internal static bool Pilot(string shipId, ref Ostranauts.Ships.AIPilots.AIShip __result) { __result = pilots.Contains(shipId) ? Blank<Ostranauts.Ships.AIPilots.AIShip>() : keeper != null && keeper.Ship.strRegID == shipId ? keeper : null; return false; }
        /// <summary>AIShipManager.AddAIToShip less its lists of all the ships there are: the game's own autopilot, run by Tick.</summary>
        internal static bool Hire(Ship ship, JsonAIShipSave jSave, ref Ostranauts.Ships.AIPilots.AIShip __result)
        {
            keeper = __result = new Ostranauts.Ships.AIPilots.AIShip(jSave, ship);
            keeper.AddCommandLoot(jSave.strActiveCommand, jSave.strActiveCommandPayload);
            return false;
        }
        /// <summary>The pilot is aboard, as Ad Aspera's station keeping wants. No loaded ship is stood up for anything else.</summary>
        internal static bool Loaded(ref Ship.Loaded __result) { __result = keeper != null ? Ship.Loaded.Full : Ship.Loaded.Shallow; return false; }
        internal static bool Clock(ref float __result) { __result = step; return false; }
        internal static bool Within(CondOwner __instance, CondTrigger objCondTrig, ref List<CondOwner> __result)
        {
            __result = __instance.objContainer != null ? Inside(__instance.objContainer).Where(c => objCondTrig == null || objCondTrig.Triggered(c)).ToList() : fitted ? new List<CondOwner> { board } : new List<CondOwner>();
            return false;
        }
        // Container.AddCOSimple and RemoveCOSimple without moving anything on screen.
        internal static bool Into(Container __instance, CondOwner objCO, PairXY pairXY)
        {
            Inside(__instance).Insert(objCO);
            CruiseTests.Set(objCO, "_objCOParent", __instance.CO);
            Give(objCO, "IsInContainer", 1);
            __instance.gridLayout.gridID[pairXY.x, pairXY.y] = objCO.strID;
            return false;
        }
        internal static bool OutOf(Container __instance, CondOwner objCO)
        {
            Inside(__instance).Remove(objCO);
            CruiseTests.Set(objCO, "_objCOParent", null);
            objCO.mapConds.Remove("IsInContainer");
            __instance.gridLayout.Remove(objCO.strID);
            return false;
        }
    }

    private static readonly MethodInfo LiftDrag = typeof(Ship).GetMethod("CalculateLiftDrag", Any);

    // ------------------------------------------------------------- the world

    private static StarSystem sky;
    private static readonly System.Random dice = new System.Random(7);

    private static void Sky(string data)
    {
        Dictionary<string, JsonStarSystemSave> all = new Dictionary<string, JsonStarSystemSave>();
        Read(data, "star_systems", all);
        StarSystem.fEpoch = Epoch;
        sky = Blank<StarSystem>();
        foreach (string f in new[] { "aBOs", "dictBOHierarchy", "dictShips", "_dockingGroups", "_updatedGroups" }) Set(sky, f, Activator.CreateInstance(typeof(StarSystem).GetField(f, Any).FieldType));
        Set(sky, "fGravAccelConstant", 2E-44f);
        MethodInfo spawn = typeof(StarSystem).GetMethod("SpawnBO", Any);
        foreach (JsonSpawnBodyOrbit b in all["NewGame"].aSpawnBodies) spawn.Invoke(sky, new object[] { b });
        foreach (BodyOrbit b in sky.aBOs.Values) if (b.boParent == null) Set(sky, "boStar", b);
        CrewSim.system = sky;
        foreach (BodyOrbit b in sky.aBOs.Values) b.UpdateTime(Epoch);
    }

    private sealed class World
    {
        internal Ship Ship;
        internal readonly List<Ship> Others = new List<Ship>();
        internal CondOwner Nav;
        internal BodyOrbit Body;
        internal bool Open;         // the console's screen is up, and calls for nothing every frame as the game's does

        /// <summary>lean: the nose from straight up, degrees, plus anticlockwise; so with a plus speed, which is anticlockwise too, 90 is nose first and -90 tail first.</summary>
        internal World(Kind kind, double upKm, double rise, double along, double lean, int mode = 3, string body = "Venus", double angle = 0.7, params Kind[] tow)
        {
            ((List<Cruising>)typeof(Cruise).GetField("All", Any).GetValue(null)).Clear();
            ((List<Flight>)typeof(Flights).GetField("All", Any).GetValue(null)).Clear();
            Clear();
            extras.Clear(); log.Clear(); crewLog.Clear(); alarm.Clear(); pilots.Clear(); keeper = null;
            fitted = true;
            board = Thing(CruiseChip.Item);
            StarSystem.fEpoch = Epoch;
            foreach (BodyOrbit b in sky.aBOs.Values) b.UpdateTime(Epoch);
            Body = sky.aBOs[body];
            sky.dictShips.Clear();
            Ship = Make("H-US", kind, upKm, rise, along, lean, angle);
            for (int i = 0; i < tow.Length; i++) Others.Add(Make("H-TOW" + i, tow[i], upKm + 0.03, rise, along, lean, angle));
            if (tow.Length > 0) Dock(Others.ToArray());
            Nav = Alive<CondOwner>();
            Nav.strName = "ItmStationNav";
            Set(Nav, "_strID", "nav." + ids++);
            Nav.mapConds = new Dictionary<string, Condition>();
            Nav.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>> { { "Panel A", new Dictionary<string, string> { { "nKnobEngineMode", mode.ToString() }, { "slidThrottle", "0.1" } } } };
            Set(Nav, NavShip, Ship);
            DataHandler.mapCOs = new Dictionary<string, CondOwner> { { Nav.strID, Nav } };
            // As the game leaves a ship that has been here a while: its body known, its air felt.
            Feel();
        }

        private static string NavShip { get { return typeof(CondOwner).GetFields(Any).First(f => f.FieldType == typeof(Ship)).Name; } }

        internal void Dock(params Ship[] with)
        {
            DockGroup g = Ship.objSS._dockGroup;
            if (g == null) { g = new DockGroup(); g.AddShip(Ship); }
            Dictionary<string, Ship> docked = (Dictionary<string, Ship>)Field(typeof(Ship), "aDocked").GetValue(Ship);
            foreach (Ship o in sky.dictShips.Values) Set(o, "CachedAllDockedShips", null);     // as the game does
            foreach (Ship o in with) { docked[o.strRegID] = o; ((Dictionary<string, Ship>)Field(typeof(Ship), "aDocked").GetValue(o))[Ship.strRegID] = Ship; g.AddShip(o); }
        }

        internal Ship Make(string id, Kind kind, double upKm, double rise, double along, double lean, double angle)
        {
            Ship s = Blank<Ship>();
            s.strRegID = id;
            s.aWPs = new List<WaypointShip>();
            s.aNavs = new List<CondOwner>();
            Set(s, "aDocked", new Dictionary<string, Ship>());
            typeof(Ship).GetFields(Any).First(f => f.FieldType == typeof(ShipSitu) && f.Name.Contains("objSS")).SetValue(s, new ShipSitu());
            s.objSS.SetSize(Math.Max(kind.Cols, kind.Rows) / 3);
            Set(s, "nCols", kind.Cols); Set(s, "nRows", kind.Rows);
            Set(s, "fShallowRotorStrength", kind.Rotors);
            Set(s, "fRCSCount", kind.Jets); Set(s, "nRCSDistroCount", kind.Distros);
            Set(s, "fFuelEfficiencyMod", 1.0);
            Set(s, "fAeroCoefficient", (float)(1.0 + kind.Wings));
            extras[s] = new Extra { Kind = kind, Mass = kind.Wet + kind.Cargo, Gas = kind.Gas };
            double r = Body.fRadiusKM / Km + s.objSS.GetRadiusAU() + upKm / Km, c = Math.Cos(angle), n = Math.Sin(angle);
            s.objSS.vPosx = Body.dXReal + r * c; s.objSS.vPosy = Body.dYReal + r * n;
            s.objSS.vVelX = Body.dVelX + (rise * c - along * n) * Metre; s.objSS.vVelY = Body.dVelY + (rise * n + along * c) * Metre;
            s.objSS.fRot = (float)(angle - Math.PI / 2 + lean * Math.PI / 180);
            s.objSS.strBOPORShip = Body.strName;
            sky.dictShips[id] = s;
            return s;
        }

        internal void Feel()
        {
            foreach (Ship s in sky.dictShips.Values)
            {
                extras[s].Seen = double.NegativeInfinity;
                Vector2 pull = sky.GetGravAccel(Body, s.objSS);
                Stubs.Air(s, Body, null, pull);
            }
            DockGroup g = Ship.objSS._dockGroup;
            if (g != null) typeof(DockGroup).GetMethod("CalculateAverageLiftDrag", Any).Invoke(g, null);
            ShipSitu at = g != null ? g.Anchor : Ship.objSS;
            foreach (Extra e in extras.Values) { e.G = (at.vAccLift + at.vAccDrag + at.vAccRCS).magnitude / 6.684587E-12f / 9.81f; e.Jump = e.Felt = 0; }
        }

        /// <summary>StarSystem.Update, the parts that move things, with Cruise's own step before it.</summary>
        internal void Tick(double dt)
        {
            Cruise.Step(sky, dt);
            Arrive.Step(dt);
            Skips.Clear();
            Flights.Step(sky, dt);
            Move(dt);
            if (keeper != null) { step = (float)dt; keeper.RunAI(); }
            else if (Open) Ship.Maneuver(0f, 0f, 0f, 0, (float)dt, (Ship.EngineMode)3);
        }

        internal void Move(double dt)
        {
            AdAspera.OrbitFrame.Open();
            StarSystem.fEpoch += dt;
            foreach (BodyOrbit b in sky.aBOs.Values) b.UpdateTime(StarSystem.fEpoch);
            List<Ship> docking = (List<Ship>)typeof(StarSystem).GetField("_dockingGroups", Any).GetValue(sky);
            docking.Clear();
            foreach (Ship s in sky.dictShips.Values)
            {
                One.Invoke(sky, new object[] { dt, s });
                if (s.HasDockGroup) docking.Add(s);
            }
            if (docking.Count > 0) Groups.Invoke(sky, new object[] { dt });
            AdAspera.OrbitFrame.Close();
        }

        private static readonly MethodInfo One = typeof(StarSystem).GetMethod("UpdateShip", Any), Groups = typeof(StarSystem).GetMethod("UpdateDockingGroups", Any);

        /// <summary>The pilot already has her in level flight, thrust and all; without this she coasts.</summary>
        internal World Trim()
        {
            ShipSitu at = Ship.objSS;
            Vector2 pull = sky.GetGravAccel(Body, at), air = at._dockGroup != null ? at._dockGroup.Anchor.vAccLift + at._dockGroup.Anchor.vAccDrag : at.vAccLift + at.vAccDrag;
            double k = Along * Along / R * Metre;
            Vector2 push = new Vector2((float)(-pull.x - air.x - k * X / R), (float)(-pull.y - air.y - k * Y / R));
            foreach (Ship s in sky.dictShips.Values) s.objSS.vAccRCS = push;
            if (at._dockGroup != null) at._dockGroup.Anchor.vAccRCS = push;
            Feel();
            return this;
        }
        internal double Level { get { return -(sky.GetGravAccel(Body, Ship.objSS).magnitude / Metre - Along * Along / R) / -9.81; } }     // g: what those aboard feel in level flight
        internal string Crew { get { Extra e = extras[Ship]; return "felt at most " + e.Felt.ToString("0.00") + " g, changing by at most " + e.Jump.ToString("0.00") + " a step"; } }
        internal bool Calm { get { return extras[Ship].Jump < 0.31; } }
        internal double Felt { get { return extras[Ship].Felt; } }

        internal void Engage() { string why = Cruise.Engage(Nav); if (why != null) throw new Exception("not engaged: " + why); }
        internal Cruising On { get { return Cruise.On(Ship); } }
        internal Dictionary<string, string> Memory { get { return Nav.mapGUIPropMaps["Panel A"]; } }

        private double X { get { return (Ship.objSS.vPosx - Body.dXReal) / Metre; } }
        private double Y { get { return (Ship.objSS.vPosy - Body.dYReal) / Metre; } }
        private double VX { get { return (Ship.objSS.vVelX - Body.dVelX) / Metre; } }
        private double VY { get { return (Ship.objSS.vVelY - Body.dVelY) / Metre; } }
        private double R { get { return Math.Sqrt(X * X + Y * Y); } }
        internal double Up { get { return R - Cruise.Ground(Ship, Body); } }        // m
        internal double Rise { get { return (X * VX + Y * VY) / R; } }
        internal double Along { get { return (X * VY - Y * VX) / R; } }
        internal double Lean { get { return CruiseLaw.Lean(X, Y, Ship.objSS.fRot) * 180 / Math.PI; } }
        internal string Lines { get { return string.Join(" | ", CruisePanel.Lines(Ship, On)); } }
    }

    /// <summary>A frame's worth of time, uneven as real frames are.</summary>
    private static double Frame(double about) { return about * (0.7 + 0.6 * dice.NextDouble()); }

    /// <summary>The largest errors over a stretch.</summary>
    private struct Worst
    {
        internal double High, Fast, Lean;
        internal double Gas, Jump, Felt;
        public override string ToString() { return "at most " + High.ToString("0.0000") + " m, " + Fast.ToString("0.00000") + " m/s and " + Lean.ToString("0.0000") + " deg out; felt at most " + Felt.ToString("0.00") + " g, changing by at most " + Jump.ToString("0.00") + " a step"; }
    }

    /// <summary>The angle Cruise has its nose at: its own to choose, unless it is told to keep the one it was engaged at.</summary>
    private static double Held(World w, double lean) { return Cruise.Trims && w.On != null ? w.On.Set.Angle * 180 / Math.PI : lean; }

    private static double Off(double a, double b) { return Math.Abs(Math.IEEERemainder(a - b, 360)); }

    // ------------------------------------------------------------- the trim

    private static double Pushing(World w) { return w.Ship.objSS.vAccRCS.magnitude / Metre / 9.81; }                       // g
    private static double Orders(World w) { return Math.Abs(w.On.Last.X) + Math.Abs(w.On.Last.Y); }
    private static string Bars(World w) { return Math.Abs(w.On.Last.Y).ToString("0.000") + "/" + Math.Abs(w.On.Last.X).ToString("0.000"); }
    private static string Nose(double lean) { double up = 90 - lean; return up.ToString("0.0"); }        // degrees above the horizon, going the plus way

    /// <summary>Flies for so long. When the nose last moved, how far she strayed, and what she burnt.</summary>
    private struct Flown { internal double Still, Low, High, Slow, Gas; }
    private static Flown Fly(World w, double seconds, double step, double up, double along)
    {
        Flown f = new Flown();
        double gas = extras[w.Ship].Gas, was = w.Lean;
        for (double t = 0; t < seconds;)
        {
            double dt = Frame(step);
            w.Tick(dt);
            t += dt;
            f.Low = Math.Max(f.Low, up - w.Up); f.High = Math.Max(f.High, w.Up - up); f.Slow = Math.Max(f.Slow, along - w.Along);
            if (Off(w.Lean, was) > 0.02) { f.Still = t; was = w.Lean; }
        }
        f.Gas = gas - extras[w.Ship].Gas;
        return f;
    }

    private static void Trimming()
    {
        Console.WriteLine("The angle it finds, against flying at every one: degrees above the horizon, g of thrust, bars forward/side");
        foreach (bool lift in new[] { true, false })
        foreach (bool on in new[] { false, true })
        {
            Lifting(lift); Real(on);
            foreach (Kind kind in new[] { Squall, Boomerang, Tricorn, Heavy })
            foreach (double up in new[] { 50.0, 68 })
            foreach (double v in new[] { 60.0, 200 })
            {
                World w = new World(kind, up, 0, v, 90).Trim();
                w.Engage();
                Cruise.Trims = false;
                Hold(w, 2, Play, 0, 0, 0);
                string before = Pushing(w).ToString("0.00") + " g, " + Bars(w);
                Cruise.Trims = true;
                Flown f = Fly(w, 120, Play, up * 1000, v);
                double found = w.Lean, takes = Orders(w), full = Pushing(w) / Math.Max(1e-9, Math.Sqrt(w.On.Last.X * w.On.Last.X + w.On.Last.Y * w.On.Last.Y)), least = 1e9, best = 0;
                bool gentle = w.Calm;
                string after = Pushing(w).ToString("0.00") + " g, " + Bars(w);
                Cruise.Trims = false;
                for (double nose = -89; nose < 90; nose += Math.Abs(nose) < 20 ? 0.25 : 1)
                {
                    World b = new World(kind, up, 0, v, 90 - nose).Trim();
                    b.Engage();
                    Worst e = Hold(b, 2, Play, up * 1000, v, 90 - nose);
                    if (e.High < 0.5 && e.Fast < 0.5 && Orders(b) < least) { least = Orders(b); best = nose; }
                }
                Cruise.Trims = true;
                Check(kind.Says + ", " + up + " km, " + v + " m/s, RealLift " + (lift ? "on" : "off") + ", " + Air, takes * full < least * full + 0.021 && f.Low < 0.5 && f.High < 0.5 && f.Slow < 0.5 && gentle,
                    "nose level " + before + "; trimmed to " + Nose(found) + " in " + f.Still.ToString("0") + " s: " + after + "; the best of all is " + best.ToString("0.00") + ", " + ((takes - least) * full).ToString("0.000") + " g of orders less");
            }
        }

        Console.WriteLine("Turned to face the way she goes: time, height and speed lost, gas over level flight, what the crew feel");
        foreach (bool lift in new[] { true, false })
        foreach (bool on in new[] { false, true })
        {
            Lifting(lift); Real(on);
            foreach (Ship.EngineMode mode in new[] { Ship.EngineMode.ROTOR, Ship.EngineMode.AUTO })
            foreach (Kind kind in new[] { Squall, Boomerang, Heavy })
            {
                if (mode == Ship.EngineMode.AUTO && kind == Heavy) continue;        // she has no thrusters
                foreach (double v in new[] { 60.0, 200 })
                foreach (double lean in new[] { 0.0, -90 })
                foreach (double step in new[] { Play, 16.0 / 30 })
                {
                    double up = on && v > 100 ? 68 : 50;
                    World w = new World(kind, up, 0, v, lean, (int)mode).Trim();
                    // Side on in the thickest air no thrust she has would hold her speed: the air brakes her whatever is done.
                    double air = (w.Ship.objSS.vAccLift + w.Ship.objSS.vAccDrag).magnitude / Metre / 9.81;
                    w.Engage();
                    Flown f = Fly(w, 90, step, up * 1000, v);
                    double steady = extras[w.Ship].Gas;
                    Hold(w, 60, step, 0, 0, 0);
                    steady = (steady - extras[w.Ship].Gas) / 60;
                    bool round = Math.Cos((w.Lean - 90) * Math.PI / 180) > 0.5, able = !(kind == Squall && v == 200 && !on);
                    if (lean == 0 && !able) continue;
                    Check(kind.Says + ", " + v + " m/s at " + up + " km, from " + (lean == 0 ? "side on" : "tail first") + ", " + mode + ", RealLift " + (lift ? "on" : "off") + ", " + Air + (step == Play ? "" : ", at 16x"),
                        round == able && f.Low < 1 && f.High < 1 && f.Slow < 5 && w.Calm && w.Felt < 1.0,
                        (round ? f.Still.ToString("0") + " s" : "stays tail first, " + Nose(w.Lean)) + "; " + f.Low.ToString("0.00") + " m, " + f.Slow.ToString("0.0") + " m/s; " + (f.Gas - 90 * steady).ToString("0.0") + " kg; " + w.Crew);
                }
            }
        }
        Real(false);

        Console.WriteLine("Left as she lies");
        Lifting(true);
        foreach (double[] k in new[] { new[] { 0.0, 35 }, new[] { 5.0, -120 }, new[] { 0.0, 180 } })
        {
            World w = new World(Squall, 50, 0, k[0], k[1]).Trim();
            w.Engage();
            Hold(w, 300, Play, 0, 0, 0);
            Check(k[0] == 0 ? "at a hover, nose " + k[1] + " degrees from straight up" : "at " + k[0] + " m/s, going tail first", Off(w.Lean, k[1]) < 0.05, w.Lean.ToString("0.00"));
        }
        {
            World w = new World(Boomerang, 50, 0, 200, -90, 0).Trim();
            extras[w.Ship].Gas = 60;
            w.Engage();
            Hold(w, 60, Play, 0, 0, 0);
            Check("tail first at 200 m/s with 60 kg of gas aboard, on gas and rotors: the turn would take more than a tenth of it", Off(w.Lean, -90) < 10, Nose(w.Lean) + " degrees, " + extras[w.Ship].Gas.ToString("0.0") + " kg left");
            w.Memory["nKnobEngineMode"] = "3";
            Hold(w, 60, Play, 0, 0, 0);
            Check("  set to rotors alone, which turn her for nothing, she comes round", Off(w.Lean, 90) < 10, Nose(w.Lean) + " degrees");
        }

        Console.WriteLine("An hour at 50 km, on gas and rotors: gas used, against keeping the nose where it was at ENGAGE");
        foreach (bool lift in new[] { true, false })
        foreach (Kind kind in new[] { Squall, Boomerang })
        foreach (double v in new[] { 60.0, 200 })
        foreach (double nose in new[] { 0.0, 10, 180 })
        {
            Lifting(lift);
            double[] used = new double[2];
            double moved = 0;
            string at = "";
            for (int t = 0; t < 2; t++)
            {
                Cruise.Trims = t == 1;
                World w = new World(kind, 50, 0, v, 90 - nose, 0) { Open = true }.Trim();
                extras[w.Ship].Gas = 1e6;       // so that neither runs dry
                w.Engage();
                Fly(w, 120, 0.1, 50000, v);
                double lean = w.Lean;
                Hold(w, 3480, 0.1, 50000, v, lean);
                used[t] = 1e6 - extras[w.Ship].Gas;
                if (t == 1) { moved = Off(w.Lean, lean); at = Nose(w.Lean); }
            }
            Check(kind.Says + ", " + v + " m/s, RealLift " + (lift ? "on" : "off") + ", engaged " + (nose == 180 ? "tail first" : nose == 0 ? "nose level" : "nose " + nose + " degrees up"), used[1] < used[0] + (nose == 180 ? 0.1 * kind.Gas : 1) && moved < 0.1,
                used[0].ToString("0") + " kg kept, " + used[1].ToString("0") + " trimmed to " + at + "; the nose moved " + moved.ToString("0.000") + " degrees after the first two minutes");
        }

        Console.WriteLine("RealLift switched in flight");
        foreach (double step in new[] { Play, 16.0 / 30 })
        foreach (double v in new[] { 60.0, 200 })
        {
            Lifting(true);
            World w = new World(Squall, 50, 0, v, 90).Trim();
            w.Engage();
            string says = "";
            bool good = true;
            for (int i = 0; i < 4; i++)
            {
                Lifting(i % 2 == 0);
                Flown f = Fly(w, 60, step, 50000, v);
                says += (i == 0 ? "" : ", ") + (i % 2 == 0 ? "on " : "off ") + Nose(w.Lean) + " (" + Math.Max(f.Low, f.High).ToString("0.00") + " m)";
                good &= f.Low < 1 && f.High < 1 && (i % 2 == 0 ? 90 - w.Lean > 0.5 : Math.Abs(90 - w.Lean) < 0.6);
            }
            Check(v + " m/s" + (step == Play ? "" : ", at 16x") + ": she goes from the one angle to the other", good && w.Calm, says + "; " + w.Crew);
        }

        Console.WriteLine("Climbing, going down and changing speed, trimmed all the way");
        Lifting(true);
        foreach (bool on in new[] { false, true })
        foreach (double step in new[] { Play, 16.0 / 30 })
        foreach (Kind kind in new[] { Squall, Boomerang })
        {
            Real(on);
            World w = new World(kind, 50, 0, 60, 90).Trim();
            w.Engage();
            Hold(w, 60, step, 0, 0, 0);
            double past, quick;
            string says = "";
            bool good = true;
            foreach (int[] c in new[] { new[] { 0, 5 }, new[] { 1, 14 }, new[] { 0, -8 }, new[] { 0, 3 }, new[] { 1, -20 }, new[] { 1, 10 } })
            {
                for (int i = 0; i < Math.Abs(c[1]); i++) Cruise.Tune(w.On, c[0], true, Math.Sign(c[1]), false);
                double t = Until(w, Cruise.AltitudeKm(w.On) * 1000, w.On.Set.Speed, step, 1500, out past, out quick);
                good &= t > 0 && past < 2 && calm;
                says += (says == "" ? "" : "; ") + Cruise.AltitudeKm(w.On).ToString("0") + " km " + w.On.Set.Speed.ToString("0") + " m/s " + t.ToString("0") + " s, " + crew.Replace("felt at most ", "").Replace("changing by at most ", "").Replace(" a step", "");
            }
            Check(kind.Says + ", " + Air + (step == Play ? "" : ", at 16x"), good, says);
        }
        Real(false);

        Console.WriteLine("At the most speed her thrust will bear: set to 1500 m/s at 150 km, an hour and a half, the last hour looked at");
        foreach (bool lift in new[] { false, true })
        foreach (bool on in new[] { false, true })
        foreach (Kind kind in new[] { Squall, Boomerang })
        foreach (double lean in new[] { 90.0, -80 })
        {
            Lifting(lift); Real(on);
            World w = new World(kind, 150, 0, 900, lean);
            w.Engage();
            w.On.Set.Speed = 1500;
            double low = 1e9, high = 0, slow = 1e9, fast = 0, moved = 0;
            for (double t = 0; t < 5400;)
            {
                double dt = Frame(0.1), was = w.Lean;
                w.Tick(dt);
                t += dt;
                if (t < 1800) continue;
                low = Math.Min(low, w.Up); high = Math.Max(high, w.Up); slow = Math.Min(slow, w.Along); fast = Math.Max(fast, w.Along);
                moved += Off(w.Lean, was);
            }
            Check(kind.Says + ", RealLift " + (lift ? "on" : "off") + ", " + Air + (lean < 0 ? ", from tail first" : ""), high - low < 500 && moved < 5 && (on || fast - slow < 20), "between " + (low / 1000).ToString("0.00") + " and " + (high / 1000).ToString("0.00") + " km, " + slow.ToString("0") + " and " + fast.ToString("0") + " m/s; nose " + Nose(w.Lean) + ", which moved " + moved.ToString("0.0") + " degrees in all; bars " + Bars(w));
        }
        Real(false);
        Lifting(true);

        Console.WriteLine("From 60 to 200 m/s and back at 50 km: the nose against the best angle for the speed of the moment");
        Lifting(true);
        foreach (double step in new[] { Play, 16.0 / 30 })
        foreach (Kind kind in new[] { Squall, Boomerang, Heavy })
        {
            World w = new World(kind, 50, 0, 60, 90).Trim();
            w.Engage();
            Fly(w, 60, step, 50000, 60);
            double off = 0, more = 0, quick = 0, back = 0, high = 0;
            foreach (double v in new[] { 200.0, 60 })
            {
                w.On.Set.Speed = v;
                double best = w.Lean, far = w.Lean;
                for (double t = 0, next = 5; t < 110;)
                {
                    double dt = Frame(step), was = w.Lean;
                    w.Tick(dt);
                    t += dt;
                    double by = w.Lean - was;
                    quick = Math.Max(quick, Math.Abs(by) / dt);
                    far = v > 100 ? Math.Max(far, w.Lean) : Math.Min(far, w.Lean);
                    back = Math.Max(back, Math.Abs(w.Lean - far));
                    high = Math.Max(high, Math.Abs(w.Up - 50000));
                    if (t < next) continue;
                    next += 5;
                    Func<double, double> work = a =>
                    {
                        double up, on, c = Math.Cos(a * Math.PI / 180), s = Math.Sin(a * Math.PI / 180);
                        Vector2 pull = sky.GetGravAccel(w.Body, w.Ship.objSS);
                        AirAhead.Lying(w.Ship, w.Body, pull, a * Math.PI / 180, w.Along, 0, out up, out on);
                        double lift = pull.magnitude / Metre - w.Along * w.Along / (6.05e6 + 5e4) - up;
                        return (Math.Abs(lift * s + on * c) + Math.Abs(lift * c - on * s)) / 9.81;
                    };
                    double least = 1e9;
                    for (double a = 5; a <= 92; a += 0.05) { double k = work(a); if (k < least) { least = k; best = a; } }
                    off = Math.Max(off, Math.Abs(w.Lean - best));
                    more = Math.Max(more, work(w.Lean) - least);
                }
            }
            Check(kind.Says + (step == Play ? "" : ", at 16x"), more < 0.2 && back < 0.5 && high < 1 && w.Calm && quick < 7, "at most " + off.ToString("0.0") + " degrees off, which costs at most " + more.ToString("0.00") + " g; the nose turned at up to " + quick.ToString("0.0") + " degrees a second, never more than " + back.ToString("0.00") + " back the other way; " + high.ToString("0.00") + " m out; " + w.Crew);
        }

        Console.WriteLine("Too heavy for her thrust with the nose level");
        foreach (double[] k in new[] { new[] { 300.0, 200, 200 }, new[] { 260.0, 200, 200 }, new[] { 240.0, 60, 200 }, new[] { 240.0, 120, 200 } })
        {
            Kind weak = new Kind { Name = "the 51 t hull with " + k[0] + " of rotor", Dry = 51151, Wet = 51151, Wings = 3700, Cols = 56, Rows = 78, Rotors = (float)k[0] };
            string says = "";
            double[] end = new double[2];
            for (int t = 0; t < 2; t++)
            {
                Cruise.Trims = t == 1;
                World w = new World(weak, 50, 0, k[1], 90);
                w.Engage();
                w.On.Set.Speed = k[2];
                double low = 1e9, fast = 0;
                for (double c = 0; c < 1800;) { double dt = Frame(0.1); w.Tick(dt); c += dt; low = Math.Min(low, w.Up); fast = Math.Max(fast, w.Along); }
                end[t] = w.Up;
                says += (t == 0 ? "nose kept: " : "; trimmed: ") + (w.Up / 1000).ToString("0.00") + " km and " + w.Along.ToString("0") + " m/s after half an hour, lowest " + (low / 1000).ToString("0.00") + ", nose " + Nose(w.Lean) + ", fastest " + fast.ToString("0") + ", bars " + Bars(w);
            }
            Check(weak.Says + ", engaged at " + k[1] + " m/s, set to " + k[2], Math.Abs(end[1] - 50000) < 1, says);
        }

        Console.WriteLine("On the way round, tail first at 60 m/s");
        foreach (double step in new[] { Play, 4.0 / 30, 16.0 / 30, 16.0 / 10 })
        {
            Lifting(true);
            World w = new World(Squall, 50, 0, 60, -90).Trim();
            w.Engage();
            double most = 0, back = 0, over = 0, was = w.Lean, gone = 0;
            List<double> on = new List<double>();
            for (double t = 0; t < 180;)
            {
                double dt = Frame(step);
                w.Tick(dt);
                t += dt;
                double by = Math.IEEERemainder(w.Lean - was, 360);
                was = w.Lean;
                gone += by;
                on.Add(gone);
                most = Math.Max(most, Math.Abs(by) / dt);
            }
            double far = on.Select(g => g * Math.Sign(gone)).Aggregate(0.0, (a, g) => { back = Math.Max(back, a - g); return Math.Max(a, g); });
            over = far - Math.Abs(gone);
            Check((step / Play).ToString("0") + " times the usual step: one turn, no overshoot, no hunting", Math.Abs(gone) > 160 && over < 0.1 && back < 0.1 && most < 7.5, Math.Abs(gone).ToString("0.0") + " degrees, " + over.ToString("0.000") + " too far, " + back.ToString("0.000") + " back, at most " + most.ToString("0.0") + " a second");
        }
        foreach (string how in new[] { "switched off", "the module taken out", "a turn key", "a thrust key" })
        {
            World w = new World(Squall, 50, 0, 60, -90).Trim();
            w.Engage();
            Hold(w, 15, Play, 0, 0, 0);
            double spin = w.Ship.objSS.fW * 180 / Math.PI;
            bool key = how.EndsWith("key");
            if (how == "switched off") Cruise.Drop(w.On, "SWITCHED OFF", true);
            else if (!key) { fitted = false; Cruise.Look(); }
            else w.Ship.Maneuver(0f, how == "a turn key" ? 0f : 0.1f, how == "a turn key" ? 0.1f : 0f, 0, 0.03f, Ship.EngineMode.ROTOR);
            bool off = w.On == null;
            double t = 0;
            for (; t < 3; t += Play) w.Tick(Play);
            double left = w.Ship.objSS.fW * 180 / Math.PI;
            Check(how + " half way round: " + (key ? "she is the pilot's at once" : "the turn is stopped as well"), off && Math.Abs(spin) > 4 && (key || Math.Abs(left) < 0.05) && ((List<Cruising>)typeof(Cruise).GetField("All", Any).GetValue(null)).Count == 0, "turning at " + spin.ToString("0.0") + " degrees a second, " + left.ToString("0.00") + " after");
        }
        {
            World w = new World(Squall, 50, 0, 60, -90).Trim();
            w.Engage();
            Hold(w, 15, Play, 0, 0, 0);
            Cruise.Saving(w.Nav, false);
            string kept = w.Memory[Cruise.OnKey];
            ((List<Cruising>)typeof(Cruise).GetField("All", Any).GetValue(null)).Clear();
            w.Ship.aNavs.Add(w.Nav);
            CondOwner crew = Alive<CondOwner>();
            Set(crew, typeof(CondOwner).GetFields(Any).First(q => q.FieldType == typeof(Ship)).Name, w.Ship);
            CrewSim.coPlayer = crew;
            w.Move(Play);
            Cruise.Look();
            CrewSim.coPlayer = null;
            bool on = w.On != null;
            Flown f = Fly(w, 90, Play, 50000, 60);
            Check("saved half way round and loaded, she finishes the turn", on && Off(w.Lean, 76.2) < 1 && f.Low < 1 && w.Calm, Nose(w.Lean) + " degrees, " + f.Low.ToString("0.00") + " m lost; " + w.Crew);
        }
        {
            Kind dead = new Kind { Name = "a dead Squall", Dry = 5778.4, Wet = 5778.4, Wings = 11300, Cols = 26, Rows = 31 };
            World w = new World(dead, 68, 0, 60, -40);
            w.Ship.objSS.fW = 0.05f;
            w.Engage();
            Hold(w, 20, Play, 0, 0, 0);
            Check("a ship with nothing to turn or push with is asked for nothing impossible", w.On != null && !double.IsNaN(w.Lean + w.Up) && Off(w.Lean, w.On.Set.Angle * 180 / Math.PI) < 15, "spinning on at " + (w.Ship.objSS.fW * 180 / Math.PI).ToString("0.0") + " degrees a second");
        }

        Console.WriteLine("What it costs the computer");
        foreach (bool lift in new[] { true, false })
        foreach (bool pair in new[] { false, true })
        {
            Lifting(lift);
            World w = pair ? new World(Squall, 50, 0, 60, -90, 3, "Venus", 0.7, Tricorn).Trim() : new World(Squall, 50, 0, 60, -90).Trim();
            w.Engage();
            Hold(w, 5, Play, 0, 0, 0);
            System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
            List<double> took = new List<double>();
            for (int i = 0; i < 1200; i++) { watch.Restart(); Cruise.Step(sky, Play); watch.Stop(); took.Add(watch.Elapsed.TotalMilliseconds); w.Move(Play); }
            took.Sort();
            Check((pair ? "docked" : "alone") + ", RealLift " + (lift ? "on" : "off"), took[1140] < 10, took.Average().ToString("0.00") + " ms a frame, " + took[600].ToString("0.00") + " in the usual one, " + took[1194].ToString("0.0") + " in one with a look round");
        }

        foreach (double lean in new[] { 90.0, -90, 180 })
        {
            Kind weak = new Kind { Name = "the 51 t hull with 320 of rotor", Dry = 51151, Wet = 51151, Wings = 3700, Cols = 56, Rows = 78, Rotors = 320 };
            World w = new World(weak, 50, 0, 0, lean);
            w.Engage();
            double low = 1e9;
            for (double c = 0; c < 900;) { double dt = Frame(0.1); w.Tick(dt); c += dt; low = Math.Min(low, w.Up); }
            Check(weak.Says + ", at a hover, engaged " + (lean == 180 ? "nose straight down" : "nose level") + ": both axes together bear her", Math.Abs(w.Up - 50000) < 1 && (lean == 180 || Math.Cos(w.Lean * Math.PI / 180) > 0), "lowest " + (low / 1000).ToString("0.00") + " km, back at " + (w.Up / 1000).ToString("0.00") + ", nose " + Nose(w.Lean) + ", bars " + Bars(w));
        }

        Console.WriteLine("With another ship docked, trimmed as one");
        foreach (bool lift in new[] { true, false })
        foreach (double lean in new[] { 90.0, -90 })
        foreach (double step in new[] { Play, 16.0 / 30 })
        {
            Lifting(lift);
            World w = new World(Squall, 50, 0, 60, lean, 3, "Venus", 0.7, Tricorn).Trim();
            ShipSitu a = w.Ship.objSS, b = w.Others[0].objSS;
            double apart = Math.Sqrt((a.vPosx - b.vPosx) * (a.vPosx - b.vPosx) + (a.vPosy - b.vPosy) * (a.vPosy - b.vPosy)) / Metre, turned = b.fRot - a.fRot;
            w.Engage();
            Hold(w, 2, step, 0, 0, 0);
            double before = Pushing(w);
            Flown f = Fly(w, 90, step, 50000, 60), after = Fly(w, 60, step, 50000, 60);       // turning, the ship goes round the middle of the two, so her own height changes on the way
            double now = Math.Sqrt((a.vPosx - b.vPosx) * (a.vPosx - b.vPosx) + (a.vPosy - b.vPosy) * (a.vPosy - b.vPosy)) / Metre;
            Check(Squall.Says + " and " + Tricorn.Says + ", RealLift " + (lift ? "on" : "off") + (lean < 0 ? ", tail first" : "") + (step == Play ? "" : ", at 16x"), Math.Cos((w.Lean - 90) * Math.PI / 180) > 0.5 && f.Low < 40 && f.High < 40 && after.Low < 1 && after.High < 1 && w.Calm && Math.Abs(now - apart) < 0.1 && Math.Abs(Math.IEEERemainder(b.fRot - a.fRot - turned, 2 * Math.PI)) < 0.001,
                "nose " + Nose(w.Lean) + ", " + before.ToString("0.00") + " g before and " + Pushing(w).ToString("0.00") + " after, " + f.Low.ToString("0.00") + " m lower on the way and " + after.Low.ToString("0.00") + " after, " + now.ToString("0.00") + " m apart (" + apart.ToString("0.00") + "); " + w.Crew);
        }
        Lifting(false);
    }

    private static Worst Hold(World w, double seconds, double step, double up, double along, double lean, double after = 0)
    {
        Worst e = new Worst();
        double gas = extras[w.Ship].Gas;
        for (double t = 0; t < seconds;)
        {
            double dt = Frame(step);
            w.Tick(dt);
            t += dt;
            if (t < after) continue;
            e.High = Math.Max(e.High, Math.Abs(w.Up - up));
            e.Fast = Math.Max(e.Fast, Math.Abs(w.Along - along));
            e.Lean = Math.Max(e.Lean, Off(w.Lean, Held(w, lean)));
        }
        e.Gas = gas - extras[w.Ship].Gas;
        e.Jump = extras[w.Ship].Jump; e.Felt = extras[w.Ship].Felt;
        return e;
    }

    private const double Play = 1.0 / 30;

    private static bool real;
    private static string Air { get { return "RealHeights " + (real ? "on" : "off"); } }
    private static void Real(bool on) { real = on; Setting(typeof(AdAspera.OrbitFrame).Assembly.GetType("AdAspera.Plugin", true), "RealHeights", on); }

    private static bool lifting;
    private static void Lifting(bool on) { lifting = on; Setting(typeof(AdAspera.OrbitFrame).Assembly.GetType("AdAspera.Plugin", true), "RealLift", on); }

    // ------------------------------------------------------------- flying

    private static void Holding()
    {
        Console.WriteLine("Left alone, the same ship in the same air");
        {
            World w = new World(Squall, 50, 0, 60, -45);
            Hold(w, 10, Play, 0, 0, 0);
            // Lying at 45 degrees, with RealLift the air she falls through also pushes her along.
            Check(lifting ? "she falls and is pushed along by the air: it is Cruise that holds her" : "she falls, slows and is turned by nothing: it is Cruise that holds her", w.Rise < -20 && (lifting ? Math.Abs(w.Along - 60) > 5 : w.Along < 50), "after 10 s " + (50000 - w.Up).ToString("0") + " m down, falling at " + (-w.Rise).ToString("0") + " m/s, " + w.Along.ToString("0") + " m/s along");
        }
        foreach (bool on in new[] { false, true })
        {
            Real(on);
            Console.WriteLine("An hour at Long Beach's height, 50 km over Venus, on rotors, RealHeights " + (real ? "on" : "off"));
            foreach (double lean in new[] { 0.0, -90, 180, 45 })
                foreach (double v in new[] { 0.0, 60 })
                {
                    World w = new World(Squall, 50, 0, v, lean) { Open = true }.Trim();
                    w.Engage();
                    Worst e = Hold(w, 3600, Play, 50000, v, lean);
                    Check(Squall.Says + ", nose " + (lean == 0 ? "up" : lean == 180 ? "down" : lean == 45 ? "at 45 degrees" : "along the horizon") + ", " + (v == 0 ? "hover" : v + " m/s"), w.On != null && e.High < 0.5 && e.Fast < 0.1 && e.Lean < 0.05 && e.Gas == 0 && w.Calm && e.Felt < 1.16, e.ToString());
                    if (lean == 0 && v == 0 && !real) Console.WriteLine("        panel: " + w.Lines + ", thrust " + w.On.Last.Y.ToString("0.000") + " forward " + w.On.Last.X.ToString("0.000") + " side");
                }
            foreach (Kind k in new[] { Tricorn, Sundancer, Boomerang })
            {
                World w = new World(k, 50, 0, 60, -45).Trim();
                w.Engage();
                Worst e = Hold(w, 3600, Play, 50000, 60, -45);
                Check(k.Says + (k.Twist != 0 ? ", an odd rotor turning her all the while" : "") + ", 60 m/s", w.On != null && e.High < 0.5 && e.Fast < 0.1 && e.Lean < 0.2, e.ToString());
            }
        }
        Real(false);
    }

    private static void Clocks()
    {
        Console.WriteLine("Any clock rate: ten minutes at 50 km and 60 m/s, " + Air + ", in steps of");
        foreach (double[] k in new[] { new[] { 1.0, 60 }, new[] { 1.0, 30 }, new[] { 2.0, 30 }, new[] { 4.0, 30 }, new[] { 8.0, 30 }, new[] { 16.0, 30 }, new[] { 16.0, 10 } })
        {
            World w = new World(Squall, 50, 0, 60, -30) { Open = true }.Trim();
            w.Engage();
            Worst e = Hold(w, 600, k[0] / k[1], 50000, 60, -30);
            Check(k[0] + "x at " + k[1] + " frames a second", w.On != null && e.High < 2 && e.Fast < 1 && e.Lean < (k[0] / k[1] > 1 ? 2.5 : k[0] / k[1] > 0.3 ? 0.5 : 0.2), e.ToString());        // in long steps the nose is a little behind where it is sent, for as long as it turns
        }
    }

    /// <summary>Flies until it is as set and has been for a minute. How long it took, how far past it went, how fast it changed height.</summary>
    private static string crew;
    private static bool calm;
    private static double Until(World w, double up, double along, double step, double most, out double past, out double quick)
    {
        double from = Math.Sign(up - w.Up), t = 0, good = 0;
        past = quick = 0;
        while (t < most && good < 60)
        {
            double dt = Frame(step);
            w.Tick(dt);
            t += dt;
            past = Math.Max(past, from * (w.Up - up));
            quick = Math.Max(quick, Math.Abs(w.Rise));
            good = Math.Abs(w.Up - up) < 5 && Math.Abs(w.Along - along) < 1 ? good + dt : 0;
        }
        crew = w.Crew;
        calm = w.Calm && w.Felt < 1.16;
        extras[w.Ship].Jump = extras[w.Ship].Felt = 0;
        return good >= 60 ? t - 60 : -1;
    }

    private static void Changing()
    {
        Console.WriteLine("Changes, " + Squall.Says + ", " + Air);
        double past, quick;
        foreach (double step in new[] { Play, 16.0 / 30, 1.6 })
        {
            string at = step == Play ? "" : step < 1 ? ", at 16x" : ", at 16x and 10 frames a second";
            World w = new World(Squall, 50, 0, 60, -20).Trim();
            w.Engage();
            for (int i = 0; i < 5; i++) Cruise.Tune(w.On, 0, true, 1, false);
            Hold(w, 40, step, 0, 0, 0);
            if (step == Play) Console.WriteLine("        panel, climbing: " + w.Lines + ", thrust " + w.On.Last.Y.ToString("0.000") + " forward " + w.On.Last.X.ToString("0.000") + " side");
            if (step == Play) Check("on the way up the airspeed shown is the part that is held, and off it is what ENGAGE would take", w.Lines.Split('|')[3].Trim() == "60.0 m/s" && w.Rise > 49 && CruisePanel.Lines(w.Ship, null)[3] == "60.0 m/s", w.Lines);
            double t = Until(w, 55000, 60, step, 1200, out past, out quick);
            Check("5 km up" + at, t > 0 && past < 2 && quick <= 50.5 && calm, (t + 40).ToString("0") + " s, at most " + quick.ToString("0.0") + " m/s, " + past.ToString("0.00") + " m past it; " + crew);
            for (int i = 0; i < 10; i++) Cruise.Tune(w.On, 0, true, -1, false);
            t = Until(w, 45000, 60, step, 1200, out past, out quick);
            Check("10 km down again" + at, t > 0 && past < 2 && quick <= 50.5 && calm, t.ToString("0") + " s, at most " + quick.ToString("0.0") + " m/s, " + past.ToString("0.00") + " m past it; " + crew);
            for (int i = 0; i < 4; i++) Cruise.Tune(w.On, 1, true, 1, false);
            t = Until(w, 45000, 100, step, 1200, out past, out quick);
            Worst e = Hold(w, 300, step, 45000, 100, -20);
            Check("60 to 100 m/s" + at, t > 0 && e.High < 2 && e.Fast < 1 && calm, t.ToString("0") + " s; " + crew);
            for (int i = 0; i < 10; i++) Cruise.Tune(w.On, 1, true, -1, false);
            t = Until(w, 45000, 0, step, 1200, out past, out quick);
            e = Hold(w, 300, step, 45000, 0, -20);
            Check("to a stop" + at, t > 0 && e.High < 2 && e.Fast < 1 && calm, t.ToString("0") + " s; " + crew);
        }

        Console.WriteLine("Engaged coasting, with no thrust on: level, climbing, diving, and turning, " + Air);
        foreach (double step in new[] { Play, 16.0 / 30 })
        foreach (double[] k in new[] { new[] { 50, 0, 60.0 }, new[] { 68, 0, 200.0 }, new[] { 60, -180, 620.0 }, new[] { 60, -300, 0.0 }, new[] { 60, -60, 0.0 }, new[] { 50, 200, 0.0 }, new[] { 55, 150, 100.0 }, new[] { 90, -100, -400.0 }, new[] { 70, -60, 60.0 } })
        {
            World w = new World(Squall, k[0], k[1], k[2], -90 * Math.Sign(k[2]));
            w.Ship.objSS.fW = 0.4f;
            double before = extras[w.Ship].G;
            World alone = null;
            double lone = 0;
            double[] frames = Enumerable.Range(0, 60).Select(i => Frame(step)).ToArray();       // the same for both
            // With RealLift what the air does hangs on how she lies, and stopping her turn is Cruise's business. So the ship left alone is turned as Cruise turns her.
            List<float> nose = new List<float>(), turn = new List<float>();
            Cruise.Trims = false;
            w.Engage();
            foreach (double f in frames) { nose.Add(w.Ship.objSS.fRot); Cruise.Step(sky, f); turn.Add(w.Ship.objSS.fW); w.Move(f); }
            double kept = extras[w.Ship].Jump;
            Cruise.Trims = true;
            w = new World(Squall, k[0], k[1], k[2], -90 * Math.Sign(k[2]));
            alone = w;
            for (int i = 0; i < frames.Length; i++)
            {
                if (lifting) { alone.Ship.objSS.fRot = nose[i]; alone.Ship.objSS.fW = turn[i]; }
                alone.Tick(frames[i]);
            }
            lone = Math.Max(extras[alone.Ship].Jump, kept);         // or on Cruise without the trim: what the trim adds must not throw anybody either
            w = new World(Squall, k[0], k[1], k[2], -90 * Math.Sign(k[2]));
            w.Ship.objSS.fW = 0.4f;
            w.Engage();
            double slowest = 1e9, level = -1, levelAt = 0, later = 0, lightest = 1e9;
            double low = 1e9, high = 0, t = 0, along = k[2], good = 0;
            int n = 0;
            while (t < 3600 && good < 60)
            {
                double dt = n < 60 ? frames[n++] : Frame(step);
                w.Tick(dt);
                t += dt;
                low = Math.Min(low, w.Up); high = Math.Max(high, w.Up);
                slowest = Math.Min(slowest, w.Along * Math.Sign(along + 1e-9));
                if (level < 0 && w.Rise * k[1] <= 0) { level = t; levelAt = w.Up / 1000; }
                if (level >= 0 && t > level + 6) later = Math.Max(later, extras[w.Ship].G);
                if (level < 0 && t > 6) lightest = Math.Min(lightest, extras[w.Ship].G);
                good = Math.Abs(w.Up - k[0] * 1000) < 5 && Math.Abs(w.Along - along) < 1 ? good + dt : 0;
            }
            Check(k[0] + " km, " + k[1] + " m/s of climb, " + k[2] + " along" + (step == Play ? "" : ", at 16x") + ": back to the height and speed it was engaged at", good >= 60 && Off(w.Lean, Held(w, -90 * Math.Sign(k[2]))) < 0.05 && extras[w.Ship].Jump < (before <= 5 ? 0.8 : lifting ? Math.Max(0.8, lone + 0.05) : 1.25 * lone) && w.Felt < Math.Max(before, k[1] < 0 ? 1.95 : 1.16) + 0.01,
                (k[1] == 0 ? "" : "level after " + level.ToString("0") + " s and " + Math.Abs(k[0] - levelAt).ToString("0.00") + " km, back after ") + (t - 60).ToString("0") + " s, " + (k[0] - low / 1000).ToString("0.00") + " km below and " + (high / 1000 - k[0]).ToString("0.00") + " above on the way, " + (Math.Abs(along) - slowest).ToString("0") + " m/s lost at first; before ENGAGE they felt " + before.ToString("0.00") + " g from the air, after it " + w.Crew + (w.Calm ? "" : " (left alone " + lone.ToString("0.00") + ")"));
            if (k[1] == 0) continue;
            Check("  six seconds after she is level the harder pull is over", level >= 0 && later < 1.16 && !w.On.Levelling, "at most " + later.ToString("0.00") + " g from then on" + (k[1] > 0 && lightest < 9 ? "; at least " + lightest.ToString("0.00") + " while she was still climbing" : ""));
            if (k[1] != -300) continue;
            extras[w.Ship].Jump = extras[w.Ship].Felt = 0;
            for (int i = 0; i < 2; i++) Cruise.Tune(w.On, 0, true, -1, false);
            t = Until(w, Cruise.AltitudeKm(w.On) * 1000, along, step, 1200, out past, out quick);
            Check("  and going lower, tuned after that, is as gentle as ever", t > 0 && calm, "to " + Cruise.AltitudeKm(w.On).ToString("0") + " km; " + crew);
        }
    }

    // ------------------------------------------------------------- Ad Aspera's RealLift

    private static readonly Kind Heavy = new Kind { Name = "a 51 t hull with 3,700 points of wing", Dry = 51151, Wet = 51151, Wings = 3700, Cols = 56, Rows = 78, Rotors = 7200 };      // the one in Ad Aspera's LIFT.md, with eight of the Squall's pairs of rotors and no reactor fuel

    /// <summary>What Cruise reckoned the air would do in this step, against what it did, m/s2.</summary>
    private static double Reckoned(World w, double dt)
    {
        Cruise.Step(sky, dt);
        ShipSitu s = w.Ship.objSS._dockGroup != null ? w.Ship.objSS._dockGroup.Anchor : w.Ship.objSS;
        Vector2 rcs = w.Ship.objSS.vAccRCS;
        double x, y;
        AirAhead.Push(w.Ship, dt, rcs.x / Metre, rcs.y / Metre, sky.GetGravAccelPoint(w.Body, w.Ship.objSS.vPosx - w.Body.dVelX * dt, w.Ship.objSS.vPosy - w.Body.dVelY * dt), w.Ship.objSS.fW, out x, out y);
        Vector2 seen = s.vAccLift + s.vAccDrag;
        w.Move(dt);
        return ((s.vAccLift + s.vAccDrag - seen).magnitude) / Metre;
    }

    private static void Lifted()
    {
        Console.WriteLine("Ad Aspera's RealLift: Cruise knows the push of the step to come");
        Lifting(true);
        Check("Ad Aspera's routines are where Cruise looks for them", AirAhead.Found);
        foreach (double step in new[] { Play, 16.0 / 30 })
        {
            double worst = 0, most = 0;
            foreach (Kind[] tow in new[] { new Kind[0], new[] { Tow } })
                foreach (double[] k in new[] { new[] { 50, 0, 60, -80.0 }, new[] { 68, -100, 200, -90.0 }, new[] { 60, 60, 0, 30.0 }, new[] { 50, -20, -300, 80.0 } })
                {
                    World w = new World(Squall, k[0], k[1], k[2], k[3], 3, "Venus", 0.7, tow);
                    w.Ship.objSS.fW = 0.2f;
                    w.Engage();
                    w.Tick(step);
                    for (int i = 0; i < 40; i++) { worst = Math.Max(worst, Reckoned(w, Frame(step))); most = Math.Max(most, extras[w.Ship].G); }
                }
            Check("alone and docked, diving, climbing and turning" + (step == Play ? "" : ", at 16x"), worst < 0.05, "at most " + worst.ToString("0.0000") + " m/s2 out, in up to " + most.ToString("0") + " g");
        }

        foreach (bool lift in new[] { false, true })
        {
            // Beside the same ship lying the same way at every moment with no thrust: nobody may be thrown, at 1 g in a step, whom the air
            // would have left standing. Where the air alone throws them, how much worse or better Cruise makes it is told, not judged.
            Lifting(lift);
            double calm = 0, over = 0, worst = 0, best = 0;
            int thrown = 0, left = 0, fresh = 0, saved = 0, turned = 0, round = 0, n = 0;
            string which = "", most = "";
            System.Random any = new System.Random(27);
            Func<double, double, double> from = (a, b) => a + (b - a) * any.NextDouble();
            for (; n < 400; n++)
            {
                Real(n % 2 == 1);
                double step = n % 4 < 2 ? Play : 16.0 / 30;
                Kind kind = new[] { Squall, Boomerang, Tricorn, Sundancer, Heavy }[any.Next(5)];
                double climb = n % 8 < 4 ? 200 : 5;       // half of them near enough level to be trimmed at once
                double[] k = { from(45, 110), from(-climb, climb), from(-400, 400), from(-180, 180), from(-0.3, 0.3) };
                Func<World> make = () => { World m = new World(kind, k[0], k[1], k[2], k[3]); m.Ship.objSS.fW = (float)k[4]; return m; };
                double[] frames = Enumerable.Range(0, step == Play ? 1500 : 94).Select(q => Frame(step)).ToArray();     // 50 s
                List<float> nose = new List<float>(), turn = new List<float>();
                World w = make();
                w.Engage();
                double lay = w.Lean;
                foreach (double f in frames) w.Tick(f);
                double jump = extras[w.Ship].Jump, swung = Off(w.Lean, lay);
                if (swung > 5) turned++;
                if (swung > 90) round++;
                // The one beside her lies as Cruise would hold her without the trim, so that what the trim does is laid at Cruise's door.
                Cruise.Trims = false;
                w = make();
                w.Engage();
                foreach (double f in frames) { nose.Add(w.Ship.objSS.fRot); Cruise.Step(sky, f); turn.Add(w.Ship.objSS.fW); w.Move(f); }
                Cruise.Trims = true;
                w = make();
                for (int q = 0; q < frames.Length / 5; q++) { w.Ship.objSS.fRot = nose[q]; w.Ship.objSS.fW = turn[q]; w.Tick(frames[q]); }
                double lone = extras[w.Ship].Jump;
                if (jump > 1) thrown++;
                if (lone > 1) left++;
                if (lone > 1 && jump <= 1) saved++;
                string at = kind.Name + (real ? ", RealHeights on" : "") + (step == Play ? "" : ", at 16x") + ", " + string.Join(" ", k.Select(z => z.ToString("0.0"))) + ": " + jump.ToString("0.00") + " g a step against " + lone.ToString("0.00");
                if (lone <= 1 && jump > 1) { fresh++; which += "; " + at; }
                if (lone <= 1) { calm = Math.Max(calm, jump); if (jump - lone > over) { over = jump - lone; most = at; } } else { worst = Math.Max(worst, jump - lone); best = Math.Max(best, lone - jump); }
            }
            Real(false);
            Check("engaged " + n + " times at random, any ship, height, speed, lie and turn, RealLift " + (lift ? "on" : "off") + ": nobody is thrown whom the air would have left standing", fresh == 0 && turned > 100,
                "she turned more than 5 degrees " + turned + " times and more than 90 " + round + " times; thrown " + thrown + " times, " + left + " without Cruise, " + fresh + " newly and " + saved + " spared; where the air throws nobody at most " + calm.ToString("0.00") + " g a step, " + over.ToString("0.00") + " more than the air alone at most (" + most + "); where it does, up to " + worst.ToString("0.00") + " g a step more and " + best.ToString("0.00") + " less" + which);
        }

        Console.WriteLine("Switched on and off in flight");
        foreach (bool on in new[] { false, true })
        {
            Real(on);
            foreach (double step in new[] { Play, 16.0 / 30 })
                foreach (double[] k in new[] { new[] { 50, 60, 80.0 }, new[] { 68, 200, 85.0 }, new[] { 50, 60, 20.0 }, new[] { 50, 60, -80.0 } })
                {
                    Lifting(false);
                    World w = new World(Squall, k[0], 0, k[1], k[2]).Trim();
                    w.Engage();
                    Hold(w, 60, step, 0, 0, 0);
                    Worst e = new Worst();
                    for (int i = 0; i < 6; i++)
                    {
                        Lifting(i % 2 == 0);
                        Worst n = Hold(w, 20.05, step, k[0] * 1000, k[1], k[2]);
                        e.High = Math.Max(e.High, n.High); e.Fast = Math.Max(e.Fast, n.Fast); e.Jump = n.Jump; e.Felt = n.Felt; e.Lean = Math.Max(e.Lean, n.Lean);
                    }
                    Check(k[0] + " km, " + k[1] + " m/s, nose " + (90 - k[2]) + " degrees up, " + Air + (step == Play ? "" : ", at 16x"), w.On != null && w.Calm && e.High < 20 && e.Fast < 5, e.ToString());
                }
        }

        Console.WriteLine("Level flight at 50 and 68 km: the bars and the thrust, RealLift off and on");
        Cruise.Trims = false;       // the engaged angle kept, to see what each takes
        foreach (bool on in new[] { false, true })
        {
            Real(on);
            foreach (Kind kind in new[] { Squall, Boomerang, Heavy })
                foreach (double up in new[] { 50.0, 68 })
                    foreach (double v in new[] { 60.0, 200 })
                    {
                        string line = "";
                        bool good = true;
                        foreach (double nose in new[] { 0.0, 5, 10, 20 })
                        {
                            double[] g = new double[2];
                            for (int l = 0; l < 2; l++)
                            {
                                Lifting(l == 1);
                                World w = new World(kind, up, 0, v, 90 - nose).Trim();
                                w.Engage();
                                Hold(w, 120, Play, 0, 0, 0);
                                Worst e = Hold(w, 60, Play, up * 1000, v, 90 - nose);
                                CruiseOrder o = w.On.Last;
                                g[l] = w.Ship.objSS.vAccRCS.magnitude / Metre / 9.81;
                                bool held = e.High < 1 && e.Fast < 0.5;
                                line += (l == 0 ? (nose == 0 ? "" : "; ") + nose + " deg: " : " -> ") + g[l].ToString("0.00") + " g, " + Math.Abs(o.Y).ToString("0.00") + "/" + Math.Abs(o.X).ToString("0.00") + (held ? "" : " NOT HELD (" + w.Lines + ")");
                                if (l == 1 && !held && kind != Heavy) good = false;
                            }
                            if (nose >= 5 && (nose == 5 || v == 60 || kind == Heavy) && !(g[1] < g[0] + 0.001)) good = false;        // light ships with big wings at 200 m/s: past a few degrees the air lifts more than they weigh, and Cruise has to hold them down
                        }
                        Check(kind.Says + ", " + up + " km, " + v + " m/s, " + Air + " (thrust, bars forward/side)", good, line);
                    }
        }
        Cruise.Trims = true;
        Real(false);
        Lifting(false);
    }

    private static readonly Kind Laden = new Kind { Name = "Myna Mk. I", Dry = 12697, Wet = 18511, Cargo = 16000, Cols = 40, Rows = 20, Rotors = 225, Twist = 0.5 };      // more than she can hold up at any angle

    private static void Weak()
    {
        foreach (bool on in new[] { false, true })
        {
            Real(on);
            int set = on ? 60 : 68;         // with the thinner air of RealHeights her one rotor holds her at 64 km at the most, however light
            Console.WriteLine("Short of thrust: " + Myna.Says + " with one lift rotor, full of reactor fuel and with " + Laden.Cargo / 1000 + " t of cargo, at " + set + " km, RealHeights " + (real ? "on" : "off"));
            World w = new World(Laden, set, 0, 40, 0);
            w.Engage();
            double t = 0, fastest = 0, firstMax = 1;
            for (; t < 5400;)
            {
                double dt = Frame(0.1), was = w.Up;
                w.Tick(dt);
                t += dt;
                if (t > 60 && t < 120) firstMax = Math.Min(firstMax, Math.Max(Math.Abs(w.On.Last.X), Math.Abs(w.On.Last.Y)));
                fastest = Math.Max(fastest, -w.Rise);
                if (Math.Abs(t - 120) < dt / 2) Console.WriteLine("        panel, two minutes on: " + w.Lines + ", thrust " + w.On.Last.Y.ToString("0.000") + " forward " + w.On.Last.X.ToString("0.000") + " side");
            }
            double end = w.Up;
            Check("it stays engaged, still set to what it was, and nothing is said about it", w.On != null && w.Lines.StartsWith(set + ".00 km | ") && w.Lines.Split('|')[2].Trim() == "40.0 m/s" && log.Count + crewLog.Count + alarm.Count == 0, w.Lines);
            Check("all the thrust goes to the height", firstMax > 0.98, firstMax.ToString("0.000"));
            Hold(w, 300, 0.1, 0, 0, 0);
            Check("it sinks until the air holds it, and stays there without bobbing", end < set * 1000 - 1000 && Math.Abs(w.Up - end) < 30 && Math.Abs(w.Rise) < 0.2, (end / 1000).ToString("0.00") + " km after an hour and a half, sinking at most " + fastest.ToString("0") + " m/s, " + extras[w.Ship].Kpa.ToString("0") + " kPa; " + w.Crew);
            Check("  with nobody thrown", w.Calm && w.Felt < 1.16);
            extras[w.Ship].Mass = Myna.Dry;
            t = Until(w, set * 1000, 40, Play, 3600, out double past, out double quick);
            Check("  the cargo and the fuel gone, she climbs to " + set + " km and goes on at 40 m/s, with no key pressed", t > 0 && past < 5 && calm && log.Count + crewLog.Count + alarm.Count == 0, t.ToString("0") + " s; " + w.Lines + "; " + crew);
        }
        Real(false);

        Console.WriteLine("Short of thrust along: a speed the air will not let her have");
        {
            World w = new World(Tricorn, 45, 0, 60, 0);     // nose up: one axis for each
            w.Engage();
            for (int i = 0; i < 200; i++) Cruise.Tune(w.On, 1, true, 1, false);
            Hold(w, 1200, Play, 0, 0, 0);
            double v = w.Along;
            Worst e = Hold(w, 60, Play, 45000, v, 0);
            Check(Tricorn.Says + " set to " + w.On.Set.Speed + " m/s: the height is held and she goes as fast as she can, at full thrust", e.High < 15 && w.On != null && Flat(w) && v > 60 && v < 1999, v.ToString("0") + " m/s; " + e.High.ToString("0.0") + " m out");
        }
    }

    /// <summary>Giving all there is, but for the tenth kept in hand for the height.</summary>
    private static bool Flat(World w) { return Math.Max(Math.Abs(w.On.Last.X), Math.Abs(w.On.Last.Y)) > 0.85; }

    private static void Jets()
    {
        Console.WriteLine("On gas, " + Air);
        foreach (int mode in new[] { 1, 2, 0 })
        {
            World w = new World(Squall, 50, 0, 20, 10, mode) { Open = true }.Trim();
            w.Engage();
            // The rotors stop turning her once they stop; the gas is the game's own charge.
            Worst e = Hold(w, 40, Play, 50000, 20, 10);
            Check(Squall.Says + (mode == 1 ? ", thrusters alone" : mode == 2 ? ", mixed" : ", auto") + ": 40 s at 50 km and 20 m/s", w.On != null && e.High < 0.5 && e.Fast < 0.2 && e.Lean < 0.05 && e.Gas > 0, e + ", " + e.Gas.ToString("0.0") + " kg of gas");
        }
        {
            World w = new World(Squall, 50, 0, 0, 0, 1).Trim();
            w.Engage();
            Worst e = Hold(w, 30, Play, 50000, 0, 0);
            double per = e.Gas / 30, least = 0.728 * 6 * 8.73 / (0.728 * 6 * 100 * 5.26077E-09 / Squall.Wet * Cruise.Metres);
            Check("nose up it burns what holding her weight takes and no more", per < least * 1.02 && per > least * 0.98, per.ToString("0.00") + " kg a second");
            extras[w.Ship].Gas = 0;
            Hold(w, 5, Play, 0, 0, 0);
            Check("out of gas: still engaged, falling honestly", w.On != null && w.Rise < -20, w.Rise.ToString("0") + " m/s");
            extras[w.Ship].Gas = 1e6;
            double past, quick, t = Until(w, 50000, 0, Play, 600, out past, out quick);
            Check("  with gas again she goes back up", t > 0, t.ToString("0") + " s");
        }
        {
            World w = new World(Squall, 50, 0, 20, 10, 1);
            extras[w.Ship].Gas = 1e6;
            extras[w.Ship].Sputter = 0.6f;
            w.Engage();
            Hold(w, 60, Play, 0, 0, 0);
            Worst e = Hold(w, 60, Play, 50000, 20, 10);
            Check("thrusters that give 60% of their figure: found out, and held", e.High < 1 && e.Fast < 0.2, e + "; reckoned at " + w.On.Jets.ToString("0.000"));
        }
    }

    private static void Wings()
    {
        Console.WriteLine("Wings at speed: " + Boomerang.Says + " and " + Squall.Says + ", " + Air);
        foreach (Kind k in new[] { Boomerang, Squall })
            foreach (double[] c in new[] { new[] { 68.0, 100 }, new[] { 68.0, 200 }, new[] { 100.0, 150 }, new[] { 100.0, 500 }, new[] { 150.0, 1500 } })
            {
                World w = new World(k, c[0], 0, c[1], -80).Trim();         // nose 10 degrees above the way she goes
                w.Engage();
                Worst e = Hold(w, 5, Play, c[0] * 1000, c[1], -80);
                double fastest = 0, slowest = 0;
                Worst then = new Worst();
                for (int i = 0; i < 360; i++)
                {
                    Worst b = Hold(w, 5, Play, c[0] * 1000, c[1], -80);
                    then.High = Math.Max(then.High, b.High); then.Fast = Math.Max(then.Fast, b.Fast); then.Lean = Math.Max(then.Lean, b.Lean);
                    fastest = Math.Max(fastest, w.Along);
                    slowest = Math.Min(slowest, w.Along);
                }
                e.High = Math.Max(e.High, then.High); e.Fast = Math.Max(e.Fast, then.Fast); e.Lean = Math.Max(e.Lean, then.Lean);
                double lift = w.Ship.objSS.vAccLift.magnitude / Metre, drag = w.Ship.objSS.vAccDrag.magnitude / Metre;
                bool kept = Math.Abs(w.Up - c[0] * 1000) < 1 && Math.Abs(w.Along - c[1]) < 0.5;
                Check(k.Name + " at " + c[0] + " km and " + c[1] + " m/s for half an hour", w.On != null && (kept || (Flat(w) && fastest < c[1] + 1 && slowest > -1)),
                    (kept ? (e.High < 1 && e.Fast < 0.5 ? "" : "less until she is trimmed: ") + e.ToString() : "short of thrust, giving all she has: at the end " + w.Along.ToString("0") + " m/s along, " + (w.Up / 1000).ToString("0.00") + " km up, never faster than " + fastest.ToString("0") + (slowest < 0 ? ", " + (-slowest).ToString("0.0") + " backwards" : "")) + "; lift " + lift.ToString("0.0") + ", drag " + drag.ToString("0.0") + " m/s2");
            }
    }

    private static void Company()
    {
        Console.WriteLine("With another ship docked, " + Air);
        World w = new World(Squall, 50, 0, 30, 20, 3, "Venus", 0.7, Tow) { Open = true }.Trim();
        w.Engage();
        double was = w.Ship.objSS.GetDistance(w.Others[0].objSS) / Metre;
        Worst turn = Hold(w, 120, Play, 50000, 30, 20), e = Hold(w, 1680, Play, 50000, 30, 20);      // trimmed first: the two go round the middle of them both, and she lies 68 m from it
        double gap = w.Ship.objSS.GetDistance(w.Others[0].objSS) / Metre;
        Check("half an hour with " + Tow.Says + " in tow", w.On != null && turn.High < 68 && turn.Jump < 0.31 && e.High < 2 && e.Fast < 0.2 && e.Lean < 0.05 && Math.Abs(gap - was) < 3, turn.High.ToString("0.0") + " m out while she was trimmed, then " + e + ", the two still " + gap.ToString("0.0") + " m apart");
        e = Hold(w, 600, 16.0 / 30, 50000, 30, 20);
        Check("  and ten minutes at 16x", w.On != null && e.High < 3 && e.Fast < 0.5 && e.Lean < 0.1, e.ToString());
        extras[w.Others[0]].Mass *= 1.3;
        e = Hold(w, 120, Play, 50000, 30, 20);
        Check("  cargo loaded into her meanwhile makes no odds", e.High < 3, e.ToString());
        w.Others[0].Maneuver(0.5f, 0f, 0f, 0, 0.03f, Ship.EngineMode.RCS);
        Check("  a hand on the other ship's controls lets go too: they move as one", w.On == null, log.LastOrDefault());
    }

    // ------------------------------------------------------------- letting go

    private static void Lets(string what, Action<World> how, string says, bool alarmed, bool thrustLeft = false, double up = 50)
    {
        World w = new World(Squall, up, 0, 30, 20) { Open = false };
        CrewSim.coPlayer = Aboard(w.Ship);
        w.Engage();
        Hold(w, 5, Play, 0, 0, 0);
        log.Clear(); alarm.Clear();
        how(w);
        for (int i = 0; i < 5; i++) w.Tick(Play);
        double t = 5 * Play;
        if (!thrustLeft) for (; t < 30 && w.Ship.objSS.vAccRCS.magnitude > 0f; t += Play) w.Tick(Play);
        bool gentle = thrustLeft || w.Calm;
        string said = string.Join(" / ", log), should = "Cruise is off: " + says.ToLowerInvariant() + ".";
        bool off = w.On == null, once = log.Count == 1 && crewLog.SequenceEqual(log) && w.Memory.Keys.All(k => !k.StartsWith("cr"));
        Check(what, off && said == should && once && gentle && (thrustLeft || w.Ship.objSS.vAccRCS.magnitude == 0f), said + (thrustLeft ? "" : "; its thrust gone in " + t.ToString("0.0") + " s, " + w.Crew) + (once ? "" : "; ship's log " + log.Count + ", crew's " + crewLog.Count));
        CrewSim.coPlayer = null;
    }

    private static CondOwner Aboard(Ship ship)
    {
        CondOwner crew = Alive<CondOwner>();
        crew.strName = "crew";
        Set(crew, typeof(CondOwner).GetFields(Any).First(f => f.FieldType == typeof(Ship)).Name, ship);
        return crew;
    }

    private static void Hand(bool down, World w)
    {
        GUIOrbitDraw od = Alive<GUIOrbitDraw>();
        Set(od, "<PlayerThrusting>k__BackingField", down);
        foreach (Type t in new[] { typeof(GUIOrbitDraw), typeof(GUIData) }) foreach (FieldInfo f in t.GetFields(Any | BindingFlags.DeclaredOnly)) if (f.FieldType == typeof(CondOwner) && f.Name.ToLowerInvariant().Contains("coself")) f.SetValue(od, w.Nav);
        typeof(GUIOrbitDraw).GetField("_instance", Any).SetValue(null, down ? od : null);
    }

    private static void LettingGo()
    {
        Console.WriteLine("It lets go, and says so once");
        Lets("OFF", w => Cruise.Drop(w.On, "SWITCHED OFF", true), "SWITCHED OFF", false);
        Lets("a thrust key", w => w.Ship.Maneuver(0f, 0.3f, 0f, 0, 0.03f, Ship.EngineMode.ROTOR), "HAND ON THE CONTROLS", false, true);
        Lets("a turn key", w => w.Ship.Maneuver(0f, 0f, 0.3f, 0, 0.03f, Ship.EngineMode.ROTOR), "HAND ON THE CONTROLS", false, true);
        Lets("a key with the throttle at 0, which orders nothing", w => { Hand(true, w); w.Tick(Play); Hand(false, w); }, "HAND ON THE CONTROLS", false, true);
        Lets("docking", w => w.Dock(w.Make("H-NEW", Myna, 50.03, 0, 30, 20, 0.7)), "SHIP DOCKED", true);
        Lets("mooring, or docking to something fixed", w => { Ship s = w.Make("H-STN", Myna, 50.03, 0, 30, 20, 0.7); w.Dock(s); w.Ship.objSS._dockGroup.DockedShips.Last().Ship.objSS.bBOLocked = true; }, "SHIP DOCKED OR MOORED", true, true);
        Lets("station keeping, or the hold thrust button", w => pilots.Add(w.Ship.strRegID), "AUTOPILOT HAS THE SHIP", false, true);
        Lets("Flight Plan's RUN", w => { Flights.Keep(w.Nav, Plan.Read("0 90 0 1;1 10 0 1")); if (Start(w) != null) throw new Exception("no plan"); }, "FLIGHT PLAN RUNNING", false, true);
        Lets("a plan that begins with a wait", w => { Flights.Keep(w.Nav, Plan.Read("2 60 0 1")); if (Start(w) != null) throw new Exception("no plan"); }, "FLIGHT PLAN RUNNING", false, true);
        Lets("the console without power", w => Give(w.Nav, "IsOff", 1), "CONSOLE HAS NO POWER", true);
        Lets("  or put in its dead form by the game, a new thing under the same name", w =>
        {
            CondOwner dead = Alive<CondOwner>();
            Set(dead, "_strID", w.Nav.strID);
            dead.mapGUIPropMaps = w.Nav.mapGUIPropMaps;
            DataHandler.mapCOs[w.Nav.strID] = dead;
            w.Nav.bDestroyed = true;
        }, "CONSOLE HAS NO POWER", true);
        Lets("the module taken out", w => { fitted = false; Cruise.Look(); }, "MODULE REMOVED", true);
        Lets("the module damaged", w => { Give(board, "IsDamaged", 1); Cruise.Look(); }, "MODULE DAMAGED", true);
        Lets("over another body", w => w.Ship.objSS.strBOPORShip = "Earth", "NEARER EARTH NOW", true, false, 2000);       // far out, where that happens: the air of another world is not where this one's was
        Lets("out of reach of any planet", w => w.Ship.objSS.strBOPORShip = "Sol", "NO PLANET TO HOLD TO", true);
        Lets("the console carried off to another ship", w => Set(w.Nav, typeof(CondOwner).GetFields(Any).First(f => f.FieldType == typeof(Ship)).Name, w.Make("H-ELSE", Myna, 60, 0, 30, 20, 0.7)), "CONSOLE REMOVED", true);
        Lets("a jump of hours", w => { double was = w.Rise; w.On.Ship = w.Ship; Cruise.Step(sky, 3600); }, "CANNOT HOLD THROUGH A TIME SKIP", true, true);

        World x = new World(Squall, 50, 0, 30, 20);
        x.Engage();
        x.Dock(x.Make("H-WAS", Myna, 50.03, 0, 30, 20, 0.7));
        x.On.Alongside.Add("H-WAS");
        x.Tick(Play);
        bool held = x.On != null;
        x.Ship.objSS._dockGroup.UndockShip(x.Others.Count > 0 ? x.Others[0] : sky.dictShips["H-WAS"]);
        ((Dictionary<string, Ship>)Field(typeof(Ship), "aDocked").GetValue(x.Ship)).Clear();
        Hold(x, 5, Play, 0, 0, 0);
        Check("undocking does not make it let go", held && x.On != null);

        Console.WriteLine("It will not engage");
        World n = new World(Squall, 50, 0, 30, 20);
        n.Ship.objSS.bBOLocked = true;
        Check("held by a station", Cruise.Engage(n.Nav) == "SHIP HELD: UNDOCK FIRST");
        n.Ship.objSS.bBOLocked = false;
        pilots.Add(n.Ship.strRegID);
        Check("with an autopilot on", Cruise.Engage(n.Nav) == "AUTOPILOT IS ON");
        pilots.Clear();
        n.Ship.objSS.strBOPORShip = "Sol";
        Check("with no planet", Cruise.Engage(n.Nav) == "NO PLANET TO HOLD TO");
        n.Ship.objSS.strBOPORShip = "Venus";
        Flights.Keep(n.Nav, Plan.Read("2 60 0 1"));
        Start(n);
        Check("while a flight plan runs", Cruise.Engage(n.Nav) == "FLIGHT PLAN IS RUNNING");
        Flights.Stop(Flights.On(n.Ship), "STOPPED");
        Check("  and does once there is nothing in the way", Cruise.Engage(n.Nav) == null && n.On != null && Cruise.Engage(n.Nav) == "ANOTHER CRUISE IS ON");
        log.Clear(); crewLog.Clear();
        CrewSim.coPlayer = Aboard(n.Ship);
        Cruise.Refuse(n.Ship, "AUTOPILOT IS ON");
        CrewSim.coPlayer = null;
        Check("  the reason goes in the ship's log and the crew's, once", log.Count == 1 && log[0] == "Cruise did not engage: autopilot is on." && crewLog.SequenceEqual(log), string.Join(" / ", crewLog));

        Console.WriteLine("It engages whatever thrust there is, in every engine mode, and tries");
        Kind none = new Kind { Name = "a Squall with no thrusters and no rotors", Dry = 5778.4, Wet = 5778.4, Wings = 11300, Cols = 26, Rows = 31 };
        Kind dry = new Kind { Name = "a Squall out of gas, her rotors gone", Dry = 5778.4, Wet = 5778.4, Wings = 11300, Cols = 26, Rows = 31, Distros = 2, Jets = 6 };
        Kind heavy = new Kind { Name = "a Squall with 2,000 t of cargo", Dry = 5778.4, Wet = 5778.4, Cargo = 2e6, Wings = 11300, Gas = 749, Cols = 26, Rows = 31, Distros = 2, Rotors = 900, Jets = 6 };
        foreach (Kind k in new[] { none, dry, heavy, Sundancer })
        {
            List<string> bad = new List<string>();
            double low = double.PositiveInfinity, high = 0;
            foreach (Ship.EngineMode mode in Enum.GetValues(typeof(Ship.EngineMode)))
            {
                World f = new World(k, 50, 0, 60, -20, (int)mode);
                string why = Cruise.Engage(f.Nav);
                CruiseSet set = f.On == null ? new CruiseSet() : f.On.Set;
                bool power = ReferenceEquals(k, Sundancer) && mode != Ship.EngineMode.RCS;
                Hold(f, power && lifting ? 45 : 30, Play, 0, 0, 0);       // with RealLift the air throws so light a ship 150 m down before Cruise has her
                double fell = 50000 - f.Up;
                low = Math.Min(low, fell); high = Math.Max(high, fell);
                if (why != null || f.On == null || f.On.Set.Radius != set.Radius || f.On.Set.Speed != set.Speed || f.On.Set.Way != set.Way || log.Count + crewLog.Count + alarm.Count > 0 || !(power ? Math.Abs(fell) < 1 : fell > 100)) bad.Add(mode + ": " + (why ?? "engaged") + ", fell " + fell.ToString("0"));
            }
            Check((ReferenceEquals(k, Sundancer) ? k.Says + ", which has rotors alone" : k.Name), bad.Count == 0, bad.Count > 0 ? string.Join("; ", bad) : "never refused, still on after " + (lifting && ReferenceEquals(k, Sundancer) ? "three quarters of a minute" : "half a minute") + " with nothing said, " + low.ToString("0") + " to " + high.ToString("0") + " m lower");
        }
        {
            World f = new World(none, 50, 0, 60, -20);
            f.Engage();
            Hold(f, 30, Play, 0, 0, 0);
            double least = f.Up;
            Set(f.Ship, "fShallowRotorStrength", 900f);
            double t = Until(f, 50000, 60, Play, 1800, out double past, out double quick);
            Check("  given rotors on the way down, she goes back up by herself", t > 0 && log.Count + crewLog.Count + alarm.Count == 0, "from " + (least / 1000).ToString("0.00") + " km in " + t.ToString("0") + " s");
        }
        n = new World(Squall, 50, 0, 30, 20);
        n.Engage();

        Console.WriteLine("The skip screen");
        GUIFFWD skip = Alive<GUIFFWD>();
        object[] a = { skip, "Checking flight path...ALL CLEAR\n" };
        MethodInfo no = typeof(CruiseNoSkipPatch).GetMethod("Postfix", Any);
        no.Invoke(null, a);
        Check("with Cruise on it refuses every skip, and says why", ((string)a[1]).Contains("CRUISE IS ON (H-US)") && Field(typeof(GUIFFWD), "boCollision").GetValue(skip) == n.Body && (double)Field(typeof(GUIFFWD), "fCollisionTime").GetValue(skip) == 0.0, ((string)a[1]).Trim());
        Cruise.Drop(n.On, "SWITCHED OFF", true);
        skip = Alive<GUIFFWD>();
        a = new object[] { skip, "clear" };
        no.Invoke(null, a);
        Check("with it off the screen is the game's own", (string)a[1] == "clear" && Field(typeof(GUIFFWD), "boCollision").GetValue(skip) == null);
    }

    private static string Start(World w) { return Flights.Start(w.Nav); }

    private static void Saved()
    {
        Console.WriteLine("Saved and loaded while engaged");
        World w = new World(Squall, 50, 0, 60, -20);
        w.Engage();
        Cruise.Tune(w.On, 0, false, 1, false);
        Cruise.Tune(w.On, 1, false, -1, false);
        Hold(w, 120, Play, 0, 0, 0);
        CruiseSet set = w.On.Set;
        Cruise.Saving(w.Nav, false);
        string kept = w.Memory[Cruise.OnKey];
        Cruise.Saving(w.Nav, true);
        Check("what is held goes into the save, and nowhere else", !w.Memory.ContainsKey(Cruise.OnKey), kept);
        CultureInfo here = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        CruiseSet back;
        bool same = CruiseSet.Read(set.Write(), out back) && back.Radius == set.Radius && back.Speed == set.Speed && back.Way == set.Way && back.Angle == set.Angle && back.Body == set.Body;
        CultureInfo.CurrentCulture = here;
        Check("  the same to the last digit, whatever the computer's decimal comma", same);
        // A load: nothing is on, the console has the words.
        ((List<Cruising>)typeof(Cruise).GetField("All", Any).GetValue(null)).Clear();
        w.Memory[Cruise.OnKey] = kept;
        w.Ship.aNavs.Add(w.Nav);
        CondOwner crew = Alive<CondOwner>();
        Set(crew, typeof(CondOwner).GetFields(Any).First(f => f.FieldType == typeof(Ship)).Name, w.Ship);
        CrewSim.coPlayer = crew;
        w.Move(Play);           // a frame before the console is found
        Cruise.Look();
        CrewSim.coPlayer = null;
        Check("engaged again on loading", w.On != null && !w.Memory.ContainsKey(Cruise.OnKey));
        Hold(w, 30, Play, 0, 0, 0);
        Worst e = Hold(w, 300, Play, 50100, 59, -20);
        Check("  and holds the same height, speed and angle", e.High < 1 && e.Fast < 0.1 && e.Lean < 0.05, e.ToString());
        foreach (string s in new[] { "", null, "1|2|3", "x|0|1|0|Venus", "6100000|-5|1|0|Venus", "6100000|5|0|0|Venus", "NaN|5|1|0|Venus", "6100000|5|1|0|" }) if (CruiseSet.Read(s, out back)) Check("a spoilt line is not flown: " + s, false);
        Check("spoilt lines are not flown", true);
    }

    private static void Keys()
    {
        Console.WriteLine("The keys");
        Func<double, double, bool> near = (a, b) => Math.Abs(a - b) < 1e-9;
        Check("altitude: a tenth of a km, a whole one with the outer keys, and with one held down", near(CruiseKeys.Altitude(49.83, false, 1, false), 49.9) && near(CruiseKeys.Altitude(49.83, false, -1, false), 49.8) && near(CruiseKeys.Altitude(49.9, false, 1, false), 50) && near(CruiseKeys.Altitude(49.83, true, 1, false), 50) && near(CruiseKeys.Altitude(50, true, -1, false), 49) && near(CruiseKeys.Altitude(50, false, 1, true), 51));
        Check("  never below 100 m", near(CruiseKeys.Altitude(0.15, false, -1, false), 0.1) && near(CruiseKeys.Altitude(0.1, true, -1, false), 0.1));
        Check("airspeed: one, or to the next ten", near(CruiseKeys.Speed(61.4, false, 1, false), 62) && near(CruiseKeys.Speed(61.4, true, -1, false), 60) && near(CruiseKeys.Speed(60, true, 1, false), 70) && near(CruiseKeys.Speed(0.4, false, -1, false), 0) && near(CruiseKeys.Speed(0, true, -1, false), 0));
        World w = new World(Squall, 50, 0, 0.5, -30);
        w.Engage();
        Check("next to nothing is a hover", w.On.Set.Speed == 0 && w.On.Set.Way == -1, w.Lines);
        w = new World(Squall, 50, 0, -0.2, -30);
        w.Engage();
        w.On.Set.Speed = 20;
        Hold(w, 60, Play, 0, 0, 0);
        Check("  from which a speed goes the way the nose leans", w.Along * Math.Sin(-30) != 0 && Math.Sign(w.Along) == w.On.Set.Way && Math.Abs(Math.Abs(w.Along) - 20) < 0.5, w.Along.ToString("0.0"));
        w = new World(Squall, 0.05, -3, 0, 0);
        w.Engage();
        Hold(w, 60, Play, 0, 0, 0);
        Check("engaged 50 m up and sinking she goes no lower than she must", Math.Abs(w.Up - 100) < 1, w.Up.ToString("0") + " m");
        foreach (double[] k in new[] { new[] { 3, 250, Play }, new[] { 3, 250, 16.0 / 30 }, new[] { 1, 150, Play }, new[] { 1, 250, Play } })
        {
            w = new World(Squall, k[0], -k[1], 0, 0);
            w.Engage();
            double low = 1e9, air = extras[w.Ship].G;
            bool eased = false;
            for (double t = 0; t < 120; t += k[2])
            {
                if (!eased && t >= 4) { eased = true; extras[w.Ship].Jump = extras[w.Ship].Felt = 0; }
                w.Tick(k[2]);
                low = Math.Min(low, w.Up);
            }
            Check("a dive at " + k[0] + " km and " + k[1] + " m/s is stopped before the ground" + (k[2] == Play ? "" : ", at 16x"), low > 40 && w.Calm && w.Felt < 2.5, low.ToString("0") + " m at the lowest; the air was at " + air.ToString("0.0") + " g before ENGAGE; from 4 s after it they " + w.Crew);
        }
    }

    // ------------------------------------------------------------- the panel

    private static void Places()
    {
        Console.WriteLine("The panel");
        List<KeyValuePair<string, Layout.Box>> all = new List<KeyValuePair<string, Layout.Box>>();
        Action<string, Layout.Box> put = (n, b) => all.Add(new KeyValuePair<string, Layout.Box>(n, b));
        put("title", CruiseLayout.Title); put("set", CruiseLayout.Set); put("now", CruiseLayout.Now); put("hazard", CruiseLayout.Hazard);
        for (int r = 0; r < 2; r++)
        {
            put("label " + r, CruiseLayout.Label(r)); put("bar label " + r, CruiseLayout.BarLabel(r)); put("bar " + r, CruiseLayout.Bar(r));
            for (int i = 0; i < 2; i++) put("window " + r + i, CruiseLayout.Well(r, i));
            for (int i = 0; i < 4; i++) put("key " + r + i, CruiseLayout.Press(r, i));
        }
        string wrong = "";
        for (int i = 0; i < all.Count; i++)
        {
            Layout.Box p = all[i].Value;
            if (p.X0 < (i == 0 ? 0 : 0.05f) || p.Y0 < 0.03f || p.X1 > (i == 0 ? 1 : 0.955f) || p.Y1 > 0.99f || p.X1 <= p.X0 || p.Y1 <= p.Y0) wrong += all[i].Key + " is off the edge ";
            for (int j = i + 1; j < all.Count; j++) { Layout.Box q = all[j].Value; if (p.X0 < q.X1 - 1e-5f && q.X0 < p.X1 - 1e-5f && p.Y0 < q.Y1 - 1e-5f && q.Y0 < p.Y1 - 1e-5f) wrong += all[i].Key + " over " + all[j].Key + " "; }
        }
        Layout.Box h = CruiseLayout.Hazard, g = CruiseLayout.Engage;
        Check("nothing overlaps, runs off or lies on a screw; the engage key is inside its stripes", wrong == "" && g.X0 > h.X0 && g.X1 < h.X1 && g.Y0 > h.Y0 && g.Y1 < h.Y1, wrong);
        float a, b2;
        CruiseLayout.Lit(0, out a, out b2);
        bool none = a == b2;
        CruiseLayout.Lit(-1, out a, out b2);
        float s0, s1;
        CruiseLayout.Lit(0.01, out s0, out s1);
        Check("a thrust bar is as long as the order, out from the middle, a sliver for very little and nothing at none", none && s0 == 0.5f && s1 > 0.52f && s1 < 0.53f && Math.Abs(a - 0.03f) < 1e-4 && b2 == 0.5f);
        World w = new World(Squall, 50, 0, 60, -20).Trim();
        string off = w.Lines;
        w.Engage();
        w.Tick(Play);
        Check("off, the set figures are dashes; on, they are what it took", off == "- | 50.00 km | - | 60.0 m/s" && w.Lines == "50.00 km | 50.00 km | 60.0 m/s | 60.0 m/s", off + " then " + w.Lines);
        CruiseOrder o = w.On.Last;
        double c = Math.Cos(w.Ship.objSS.fRot);
        double got = w.Ship.objSS.vAccRCS.magnitude / Metre, full = 900.0 * ((Ship)w.Ship).CurrentRotorEfficiency / Km * Cruise.Metres / Squall.Wet;
        Check("the bars show what the ship was really given", Math.Abs(got - full * Math.Sqrt(o.X * o.X + o.Y * o.Y)) < 0.01 * got, got.ToString("0.00") + " m/s2 from " + o.Y.ToString("0.0000") + " forward, " + o.X.ToString("0.0000") + " side");
        Printed();
    }

    // What a panel would do to the parts on it, written down instead of drawn.
    private static class Parts
    {
        internal static readonly List<object> Written = new List<object>(), Tinted = new List<object>();
        internal static bool Text(object __instance, string __0) { Written.Add(__instance); Field(__instance.GetType(), "m_text").SetValue(__instance, __0); return false; }
        internal static bool Tint(object __instance, Color __0) { Tinted.Add(__instance); Field(__instance.GetType(), "m_fontColor").SetValue(__instance, __0); return false; }
        internal static bool Press(object __instance, bool __0) { Field(__instance.GetType(), "m_IsOn").SetValue(__instance, __0); return false; }
        internal static bool Skip() { return false; }
        internal static bool Zero(ref Vector2 __result) { __result = new Vector2(); return false; }
        internal static bool None(ref Transform __result) { __result = null; return false; }
    }

    private static T Of<T>(object on, string field) { return (T)Field(on.GetType(), field).GetValue(on); }
    private static TMP_Text[,] Figures(int a, int b) { TMP_Text[,] t = new TMP_Text[a, b]; for (int i = 0; i < a * b; i++) t[i / b, i % b] = Alive<TextMeshProUGUI>(); return t; }

    /// <summary>The two panels' own code, run on parts that remember what was done to them: nothing printed on a panel is ever written to.</summary>
    private static void Printed()
    {
        Harmony h = new Harmony("parts");
        Action<Type, string, string> stub = (t, m, s) => h.Patch(AccessTools.DeclaredMethod(t, m), new HarmonyMethod(typeof(Parts).GetMethod(s, Any)));
        stub(typeof(TMP_Text), "set_text", "Text");
        stub(typeof(TMP_Text), "set_color", "Tint");
        stub(typeof(Toggle), "set_isOn", "Press");
        stub(typeof(Component), "get_transform", "None");
        stub(typeof(TMP_Text), "get_transform", "None");
        h.Patch(AccessTools.Method(typeof(Panels), "Place", new[] { typeof(Transform), typeof(Layout.Box) }), new HarmonyMethod(typeof(Parts).GetMethod("Skip", Any)));
        foreach (string a in new[] { "anchorMin", "anchorMax" }) { stub(typeof(RectTransform), "get_" + a, "Zero"); stub(typeof(RectTransform), "set_" + a, "Skip"); }
        try
        {
            World w = new World(Squall, 50, 0, 60, -20).Trim();
            CruisePanel p = Alive<CruisePanel>();
            Set(p, "COSelf", w.Nav);
            TMP_Text[,] figures = Figures(2, 2);
            Toggle key = Alive<Toggle>();
            Set(p, "values", figures); Set(p, "engage", key); Set(p, "lit", new[] { Alive<RectTransform>(), Alive<RectTransform>() }); Set(p, "wired", true);
            Parts.Written.Clear(); Parts.Tinted.Clear();
            List<string> saw = new List<string>();
            Func<object, string, Toggle, bool, bool> shows = (panel, state, button, on) =>
            {
                panel.GetType().GetMethod("Show", Any).Invoke(panel, null);
                bool lit = Of<bool>(button, "m_IsOn");
                saw.Add(state + ": " + (lit ? "lit" : "dark"));
                return lit == on;
            };
            bool good = shows(p, "off", key, false);
            w.Engage();
            w.Tick(Play);
            good &= shows(p, "on", key, true);
            extras[w.Ship].Mass *= 200;
            Hold(w, 20, Play, 0, 0, 0);
            good &= shows(p, "falling for want of thrust", key, true) && figures[0, 0].text == "50.00 km" && figures[0, 1].text != "50.00 km";
            Cruise.Drop(w.On, "SWITCHED OFF", true);
            good &= shows(p, "off again", key, false);
            Check("Cruise's button is dark when off and lit when on", good, string.Join("; ", saw));
            Check("only its four windows are ever written to, and nothing on it changes colour", Parts.Written.Count >= 8 && Parts.Written.All(x => figures.Cast<object>().Contains(x)) && Parts.Tinted.Count == 0, Parts.Written.Count + " times");

            w = new World(Squall, 50, 0, 60, -20).Trim();
            PlanPanel q = Alive<PlanPanel>();
            Set(q, "COSelf", w.Nav);
            Toggle run = Alive<Toggle>();
            TMP_Text[,] labels = Figures(2, Layout.Rows), values = Figures(2, Layout.Rows);
            TMP_Text head = Alive<TextMeshProUGUI>(), foot = Alive<TextMeshProUGUI>();
            Set(q, "labels", labels); Set(q, "values", values); Set(q, "alone", new bool[2, Layout.Rows]); Set(q, "head", head); Set(q, "foot", foot); Set(q, "run", run);
            Set(q, "plan", new List<Step>()); Set(q, "open", -1); Set(q, "look", -1); Set(q, "wired", true);
            Parts.Written.Clear(); saw.Clear();
            good = shows(q, "no plan", run, false);
            List<Step> plan = Plan.Read("0 90 0 1;1 10 0 1;2 60 0 1");
            Set(q, "plan", plan);
            good &= shows(q, "ready", run, false);
            for (int i = 0; i < 3; i++) { Set(q, "open", i); good &= shows(q, "step " + (i + 1), run, false); }
            Set(q, "open", -1);
            Flights.Keep(w.Nav, plan);
            if (Start(w) != null) throw new Exception("no plan");
            good &= shows(q, "running", run, true) && head.text.StartsWith("RUNNING");
            Flights.Stop(Flights.From(w.Nav), "STOPPED");
            good &= shows(q, "stopped", run, false) && foot.text == "STOPPED";
            Check("Flight Plan's button is dark when idle and lit while the plan runs", good, string.Join("; ", saw));
            List<object> screen = labels.Cast<object>().Concat(values.Cast<object>()).Concat(new object[] { head, foot }).ToList();
            Check("only the lines on its screen are ever written to", Parts.Written.Count > 30 && Parts.Written.All(screen.Contains), Parts.Written.Count + " times");
        }
        finally { h.UnpatchSelf(); }

        // A lit key has two halves, dark and lit, and one word is given to both.
        List<CodeInstruction> print = PatchProcessor.GetOriginalInstructions(AccessTools.Method(typeof(Panels), "Print"));
        List<int> texts = Enumerable.Range(1, print.Count - 1).Where(i => print[i].operand is MethodInfo && ((MethodInfo)print[i].operand).Name == "set_text").ToList();
        Check("both halves of a lit key are printed with the one word it is given", texts.Count == 1 && print[texts[0] - 1].opcode.Name == "ldarg.1");
        foreach (KeyValuePair<Type, string> k in new Dictionary<Type, string> { { typeof(CruisePanels), "ENGAGE" }, { typeof(Panels), "RUN" } })
        {
            // A sound panel and a damaged one are put together by the same routine, which does not look at which it is until all the print is on.
            MethodInfo m = AccessTools.Method(k.Key, "Lay");
            List<CodeInstruction> lay = PatchProcessor.GetOriginalInstructions(m);
            int works = Array.FindIndex(m.GetParameters(), g => g.Name == "works");
            Func<CodeInstruction, string, bool> calls = (c, n) => c.operand is MethodInfo && ((MethodInfo)c.operand).Name == n;
            int last = lay.FindLastIndex(c => calls(c, "Word") || calls(c, "Text") || calls(c, "Print") || calls(c, "set_text")), key = lay.FindIndex(c => calls(c, "Print"));
            int asks = lay.FindIndex(c => c.opcode.Name == "ldarg." + works);
            Check("the " + k.Value + " key says that, and a damaged panel has the same words on it as a sound one", key > 0 && k.Value.Equals(lay[key - 1].operand) && lay.Count(c => calls(c, "Print")) == 1 && works == 2 + (k.Value == "RUN" ? 0 : 1) && asks > last, "last print at " + last + ", first asked at " + asks + " of " + lay.Count);
        }
    }

    // ------------------------------------------------------------- the board

    /// <summary>One of these as the game would make it: the base's conditions, then the overlay's name, windows and price.</summary>
    private static CondOwner Thing(string name)
    {
        JsonCOOverlay over;
        DataHandler.dictCOOverlays.TryGetValue(name, out over);
        JsonCondOwner j = DataHandler.dictCOs[over == null ? name : over.strCOBase];
        CondOwner co = Alive<CondOwner>();
        co.strName = co.strCODef = name;
        Set(co, "_strID", name + "." + ids++);
        co.mapConds = new Dictionary<string, Condition>();
        foreach (string c in j.aStartingConds) Give(co, c.Split('=')[0], double.Parse(c.Substring(c.LastIndexOf('x') + 1)));
        co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
        if (over != null) co.mapGUIPropMaps["NavMod"] = DataHandler.dictGUIPropMaps[over.mapGUIPropMaps[1]];
        co.tf = Alive<Transform>();
        co.aStack = new TrackingCollection<CondOwner>();
        co.nStackLimit = 1;
        foreach (string f in new[] { "bTriedGettingItemRef", "bTriedGettingCrewRef" }) Set(co, f, true);
        return co;
    }

    private static TrackingCollection<CondOwner> Inside(Container c) { return (TrackingCollection<CondOwner>)typeof(Container).GetField("aCOs", Any).GetValue(c); }
    private static bool Passes(string test, CondOwner co) { return DataHandler.GetCondTrigger(test).Triggered(co); }

    private static Dictionary<string, JsonInstallable> jobs;
    private static Dictionary<string, JsonInteraction> acts;

    /// <summary>The game's own data, as when it has just been read.</summary>
    private static void Fresh(string data)
    {
        DataHandler.dictCOs = new Dictionary<string, JsonCondOwner>();
        DataHandler.dictItemDefs = new Dictionary<string, JsonItemDef>();
        DataHandler.dictLoot = new Dictionary<string, Loot>();
        DataHandler.dictCOOverlays = new Dictionary<string, JsonCOOverlay>();
        DataHandler.dictGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
        DataHandler.dictDataCOs = new Dictionary<string, Ostranauts.Trading.DataCO>();
        DataHandler.dictCTs = new Dictionary<string, CondTrigger>();
        DataHandler.dictConds = new Dictionary<string, JsonCond>();
        DataHandler.mapCOs = new Dictionary<string, CondOwner>();
        Dictionary<string, JsonGUIPropMap> maps = new Dictionary<string, JsonGUIPropMap>();
        jobs = new Dictionary<string, JsonInstallable>();
        acts = new Dictionary<string, JsonInteraction>();
        Read(data, "condowners", DataHandler.dictCOs);
        Read(data, "items", DataHandler.dictItemDefs);
        Read(data, "loot", DataHandler.dictLoot);
        Read(data, "cooverlays", DataHandler.dictCOOverlays);
        Read(data, "guipropmaps", maps);
        Read(data, "condtrigs", DataHandler.dictCTs);
        Read(data, "conditions", DataHandler.dictConds);
        Read(data, "installables", jobs);
        Read(data, "interactions", acts);
        foreach (KeyValuePair<string, JsonGUIPropMap> m in maps) DataHandler.dictGUIPropMaps[m.Key] = DataHandler.ConvertStringArrayToDict(m.Value.dictGUIPropMap);
    }

    private static string Of(string part)
    {
        return string.Join("\n", DataHandler.dictLoot.Values.OrderBy(l => l.strName, StringComparer.Ordinal).Select(l => l.strName + ": " + string.Join(" ", (l.aCOs ?? new string[0]).Concat(l.aLoots ?? new string[0]).Where(x => x.Contains(part)).ToArray())).Where(x => x.Contains(part)).ToArray());
    }

    private static void Board(string data)
    {
        Console.WriteLine("The board, made from the game's own data");
        Fresh(data);
        int sold, kiosks;
        Chip.Make(out kiosks);
        string planWas = Of("NavModFlightPlan");
        const string item = CruiseChip.Item, stock = "ItmNavModCoursePlot";
        string why = CruiseChip.Make(out sold);
        Check("it is made", why == null, why ?? "");
        Check("sold where Flight Plan is, as often, but not at Polaris's own counter", sold == kiosks - 1 && sold > 10 && Of("NavModCruise").Replace("Cruise", "FlightPlan").Split('\n').Where(l => l.Contains("Kiosk")).SequenceEqual(planWas.Split('\n').Where(l => l.Contains("Kiosk"))) && Of("NavModFlightPlan") == planWas, sold + " kiosks");
        JsonCOOverlay c = DataHandler.dictCOOverlays[item], d = DataHandler.dictCOOverlays[item + "Dmg"];
        Check("worn out it becomes its own damaged form, and mended its own whole one", new[] { c, d }.All(o => o.GetModeSwitch("ItmNavModMobo") == item && o.GetModeSwitch("ItmNavModMoboDmg") == item + "Dmg"));
        Check("Course Plot and the Transponder are unchanged", DataHandler.dictCOOverlays[stock].GetModeSwitch("ItmNavModMobo") == stock && DataHandler.dictCOOverlays[stock].strImg == "navmod/" + stock && DataHandler.dictGUIPropMaps["NavModTransponder"]["strGUIPrefab"] == "NavModTransponder");
        Check("its panel is its own", DataHandler.dictGUIPropMaps[CruiseChip.Panel]["strGUIPrefab"] == CruiseChip.Panel && DataHandler.dictGUIPropMaps[CruiseChip.Panel]["strGUIPrefabDmg"] == CruiseChip.Panel + "Dmg");
        Func<string, float[]> at = s => s.Split('|').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        Func<string, string, string> under = (set, place) => string.Join(" ", DataHandler.dictLoot[set].aCOs.Select(x => x.Split('=')[0].Substring(3)).Where(m =>
        {
            float[] p = at(DataHandler.dictGUIPropMaps["NavModConfig"][m]), q = at(place);
            return p[0] < q[2] && q[0] < p[2] && p[1] < q[3] && q[1] < p[3];
        }).ToArray());
        string mine = DataHandler.dictGUIPropMaps[CruiseChip.Panel]["strDefaultPos"], below = "0|0|0.25|0.2";
        Check("on a stock console made for air its place is empty, and there is as much again below it for Air Data", under("ItmNavStationModsAtmo", mine) == "" && under("ItmNavStationModsAtmo", below) == "");
        Check("  on a stock torch ship it is part of the torch drive's, on a pod of the sensors'", under("ItmNavStationModsTorchShip", mine) == "NavModTorchDrive" && under("ItmNavStationModsPod", mine) == "NavModSensorsMFD");
        Func<string, string> price = n => DataHandler.dictLoot[DataHandler.dictCOOverlays[n].strCondLoot].aCOs[1];
        Check("it is not Polaris's", new[] { item, item + "Dmg" }.All(n => DataHandler.dictLoot[DataHandler.dictCOOverlays[n].strCondLoot].aCOs[0] == "-IsPolaris=1.0x1.0"));
        Check("380 whole and 80 damaged", price(item) == "StatBasePrice=1.0x380" && price(item + "Dmg") == "StatBasePrice=1.0x80");
        Check("the traders' register has it", DataHandler.dictDataCOs.ContainsKey(item) && DataHandler.dictDataCOs.ContainsKey(item + "Dmg"));
        string was = Of("NavModCruise");
        CruiseChip.Make(out sold);
        Check("made twice, sold once", Of("NavModCruise") == was);
        foreach (string f in new[] { c.strImg, c.strImgNorm, d.strImg, d.strImgNorm })
        {
            byte[] png = Equipment.OurPicture(f + ".png") ? Equipment.Art(f.Substring(AirDataChip.Folder.Length) + ".png") : null;
            Check(f + ".png is built in, 16 by 16", png != null && png.Length > 24 && png[1] == 'P' && png[19] == 16 && png[23] == 16);
        }
        Check("nobody else's picture is answered for", !Equipment.OurPicture("navmod/ItmNavModCoursePlot.png") && !Equipment.OurPicture(null));

        Console.WriteLine("In and out of the console, and the workbench, by the game's own tests");
        JsonCondOwner desk = DataHandler.dictCOs["ItmStationNav"];
        CondOwner nav = Thing("ItmStationNav");
        Container box = Alive<Container>();
        Set(box, "aCOs", new TrackingCollection<CondOwner>());
        Set(box, "co", nav);
        box.gridLayout = new Ostranauts.Inventory.GridLayout(desk.nContainerWidth, desk.nContainerHeight);
        box.ctAllowed = DataHandler.GetCondTrigger(desk.strContainerCT);
        Set(nav, "objContainer", box);
        string pick = acts["PickupItem"].CTTestThem, drop = acts["DropItem"].CTTestThem;
        foreach (string n in new[] { item, item + "Dmg" })
        {
            bool broken = n != item;
            CondOwner one = Thing(n), like = Thing(broken ? stock + "Dmg" : stock);
            JsonCondOwner b = DataHandler.dictCOs[DataHandler.dictCOOverlays[n].strCOBase];
            if (!broken) Check("a shop puts it down and trades in it, by the game's own tests", Passes("TIsLootSpawnOK", one) && Passes("TIsBarter", one));
            Check((broken ? "damaged" : "whole") + ", loose: it can be picked up", b.aInteractions.Contains("PickupItem") && Passes(pick, one));
            Check("  the console takes it: allowed, room for it", box.AllowedCO(one) && box.CanFit(one, false, false, false));
            Check("  put in by the game's own routine, nothing is left over", box.AddCO(one) == null && Inside(box).Contains(one) && one.objCOParent == nav);
            Check("  its panel comes up: " + (broken ? "the damaged one, and not as working" : "working"), CruiseChip.In(nav, true) && CruiseChip.In(nav, false) == !broken);
            Check("  in the console: no job touches it, and it can be picked up out of it", !Passes("TCanBeDismantled", one) && !Passes("TIsUndamageableNotContained", one) && !Passes("TIsRepairableNotContained", one) && Passes(pick, one));
            box.RemoveCOSimple(one);
            Check("  taken out by the game's own routine", Inside(box).Count == 0 && !CruiseChip.In(nav, true) && one.objCOParent == null);
            Give(one, "IsCarried", 1);
            Check("  carried, it can be put down", Passes(drop, one));
            one.mapConds.Remove("IsCarried");
            Give(one, "StatDamage", 1);
            Give(like, "StatDamage", 1);
            Func<CondOwner, string> bench = o => string.Join(", ", jobs.Values.Where(j => j.strActionCO == b.strName && j.CTThem != null && Passes(j.CTThem, o)).Select(j => j.strName).ToArray());
            Check("  on the bench, worn: " + (broken ? "mended" : "restored or taken apart") + ", by the same jobs as Course Plot", bench(one).Contains(broken ? "Repair" : "Undamage") && (broken || bench(one).Contains("Dismantle")) && bench(one) == bench(like), bench(one));
        }
        CondOwner[] full = Enumerable.Range(0, desk.nContainerWidth * desk.nContainerHeight).Select(i => Thing(item)).ToArray();
        Check("a full console takes no more", full.All(x => box.AddCO(x) == null) && !box.CanFit(Thing(item), false, false, false));
    }

    // ------------------------------------------------------------- fitting it together

    private static void Hooks()
    {
        Harmony h = new Harmony("tests");
        Action<Type, string, string> stub = (t, m, s) => { int n = 0; foreach (MethodInfo x in t.GetMethods(Any | BindingFlags.DeclaredOnly).Where(x => x.Name == m && !x.IsAbstract && (s != "Air" || x.GetParameters().Length > 0))) { h.Patch(x, new HarmonyMethod(typeof(Stubs).GetMethod(s, Any)) { priority = Priority.Last }); n++; } if (n == 0) throw new Exception("no " + t.Name + "." + m); };
        h.Patch(AccessTools.Method(typeof(MathUtils), "Rand", new[] { typeof(float), typeof(float), typeof(MathUtils.RandType), typeof(string) }), new HarmonyMethod(typeof(Stubs).GetMethod("Least", Any)));     // Unity's dice
        h.Patch(AccessTools.Method(typeof(MathUtils), "Rand", new[] { typeof(double), typeof(double), typeof(MathUtils.RandType), typeof(string) }), new HarmonyMethod(typeof(Stubs).GetMethod("LeastD", Any)));
        foreach (string m in new[] { "Log", "LogWarning", "LogError" }) stub(typeof(Debug), m, "Skip");
        Assembly ad = typeof(AdAspera.OrbitFrame).Assembly;
        Type plugin = ad.GetType("AdAspera.Plugin", true);
        BepInEx.Logging.ManualLogSource says = new BepInEx.Logging.ManualLogSource("tests");
        says.LogEvent += (o, e) => { if (e.Level == BepInEx.Logging.LogLevel.Error || e.Level == BepInEx.Logging.LogLevel.Warning) Check("nothing goes wrong inside a mod", false, Convert.ToString(e.Data)); };
        plugin.GetField("Log", Any).SetValue(null, says);
        Plugin.Log = says;
        foreach (string s in new[] { "AtmoEnabled", "CarriedGravity", "AccurateStep", "OrbitFresh", "HoldStation" }) Setting(plugin, s, true);
        Setting(plugin, "RealHeights", false);
        Setting(plugin, "RealLift", false);
        Setting(plugin, "RotorThinAir", 0.3);
        foreach (string c in new[] { "RailVelocityPatch", "CarryShipPatch", "CarryGroupsPatch", "CarryGroupPatch", "CarryStepPatch", "RealAirPatch", "RealDensityPatch", "RealAirEdgePatch", "RotorThinAirPatch", "RealLiftOwnPatch", "RealLiftShipPatch", "RealLiftStepPatch", "RealLiftCoursePatch", "RealLiftGroupPatch", "RealLiftMeanPatch", "HoldStationPatch" }) h.CreateClassProcessor(ad.GetType("AdAspera." + c, true)).Patch();
        int hooks = 0;
        foreach (Type t in typeof(Cruise).Assembly.GetTypes().Where(t => t.Namespace == Torchship.Plugin.NavModules && t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0)) { h.CreateClassProcessor(t).Patch(); if (t.Name.StartsWith("Cruise")) hooks++; }
        Check("Cruise's hooks fit the game's routines", hooks == 9, hooks.ToString());

        stub(typeof(Ship), "get_Mass", "Mass");
        stub(typeof(Ship), "get_CurrentRotorEfficiency", "Grip");
        stub(typeof(Ship), "GetRotorMomentum", "Twist");
        stub(typeof(Ship), "RemoveGasMass", "Gas");
        stub(typeof(Ship), "GetRCSRemain", "Left");
        stub(typeof(Ship), "UpdateGravAndAtmo", "Air");
        h.Patch(AccessTools.Method(typeof(Ship), "Maneuver"), null, new HarmonyMethod(typeof(Stubs).GetMethod("Told", Any)));
        foreach (string s in new[] { "DamageOverTime", "Sparks", "UpdateCrewSkills", "GravApplyCrew", "PostUpdate", "AccrueTowGroupLoad", "get_Reactor" }) stub(typeof(Ship), s, "Skip");
        stub(typeof(Ship), "set_Gravity", "Feel");
        stub(typeof(Ship), "IsStation", "No");
        stub(typeof(Ship), "LogAdd", "Log");
        stub(typeof(CondOwner), "LogMessage", "Crew");
        stub(typeof(GUIOrbitDraw), "CGClampWarning", "Alarm");
        stub(typeof(CondOwner), "GetCOsSafe", "Within");
        stub(typeof(Container), "AddCOSimple", "Into");
        stub(typeof(Container), "RemoveCOSimple", "OutOf");
        stub(typeof(Container), "Redraw", "Skip");
        h.Patch(AccessTools.Method(typeof(AIShipManager), "GetAIShipByRegID"), new HarmonyMethod(typeof(Stubs).GetMethod("Pilot", Any)));
        h.Patch(AccessTools.Method(typeof(AIShipManager), "AddAIToShip", new[] { typeof(Ship), typeof(AIType), typeof(string), typeof(JsonAIShipSave), typeof(bool) }), new HarmonyMethod(typeof(Stubs).GetMethod("Hire", Any)));
        stub(typeof(Ostranauts.Ships.AIPilots.BaseCharacter), "AssignCaptain", "Skip");
        stub(typeof(CrewSim), "TimeElapsedScaled", "Clock");
        stub(typeof(Ship), "get_LoadState", "Loaded");
        CrewSim.bPoolShipUpdates = true;
    }

    private static int Main(string[] args)
    {
        mono_add_internal_call("UnityEngine.Object::GetOffsetOfInstanceIDInCPlusPlusObject", Marshal.GetFunctionPointerForDelegate(Offset));
        mono_add_internal_call("UnityEngine.Time::get_timeScale", Marshal.GetFunctionPointerForDelegate(Runs));
        native = Marshal.AllocHGlobal(64);
        for (int i = 0; i < 64; i++) Marshal.WriteByte(native, i, 0);
        Hooks();
        Board(args[0]);
        Sky(args[0]);
        string[] both = { "clocks", "changing", "jets", "wings", "company" };       // Ad Aspera's two readings of the air
        string only = args.Length > 1 ? args[1] : "";
        Lifting(args.Length > 2 && args[2] == "lift");
        foreach (KeyValuePair<string, Action> t in new Dictionary<string, Action> { { "places", Places }, { "lift", Lifted }, { "keys", Keys }, { "holding", Holding }, { "clocks", Clocks }, { "changing", Changing }, { "trim", Trimming }, { "weak", Weak }, { "jets", Jets }, { "wings", Wings }, { "company", Company }, { "go", LettingGo }, { "saved", Saved }, { "arrive", Arriving_ }, { "arrivelets", ArriveLets }, { "arriveboard", ArriveBoard } })
            if (only == "" || only == t.Key) { Real(false); t.Value(); if (Array.IndexOf(both, t.Key) >= 0) { Real(true); t.Value(); } }
        Console.WriteLine(bad == 0 ? ran + " checks, all good" : bad + " of " + ran + " FAILED");
        return bad == 0 ? 0 : 1;
    }
}
