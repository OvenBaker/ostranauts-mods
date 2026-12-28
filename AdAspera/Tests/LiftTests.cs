// RealLift, flown outside the game round a real Venus. The bodies come from the game's own star system file; the ship's step, the
// choice of body, its pull and the docked group are the game's own code, with Ad Aspera's hooks fitted by the real Harmony. Stood in
// for: a ship's mass, and what the ship's step does besides moving it (wear, sparks, skills). Run by tools/lift-tests.sh.
//  1. The law by itself: its two ends are the game's, no angle pushes harder than side on, nose up lifts and nose down sinks
//     whichever way she flies, and it never gives a ship speed.
//  2. In the game's step: level flight holds at every clock rate, letting go, nose level, side on, held ships, skips.
//  3. The switch: off, the game's own figures to the bit.
//  4. Docked ships. 5. Beside a cloud city on hold station. 6. What it costs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using AdAspera;
using HarmonyLib;
using SolarSystem;
using UnityEngine;

internal static class LiftTests
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const double Epoch = 65627498854.0278, Km = 149597872.0, Metre = 1.0 / 149597872000.0, GameMetre = 6.684587E-12, G = 9.81, Rad = Math.PI / 180;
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
    private static void Setting(string name, object to)
    {
        FieldInfo f = typeof(Plugin).GetField(name, Any), v = f.FieldType.GetField("_typedValue", Any);
        object e = FormatterServices.GetUninitializedObject(f.FieldType);
        v.SetValue(e, Convert.ChangeType(to, v.FieldType));
        f.SetValue(null, e);
    }

    // ------------------------------------------------------------- ships

    private sealed class Kind { internal string Name; internal double Mass, Points; internal int Cols, Rows; }
    private static readonly Kind
        Tug = new Kind { Name = "a 51 t tug", Mass = 51151, Points = 3700, Cols = 56, Rows = 78 },
        Squall = new Kind { Name = "Squall", Mass = 5273, Points = 11300, Cols = 26, Rows = 31 },
        Racer = new Kind { Name = "Air Racer", Mass = 2215, Points = 8050, Cols = 21, Rows = 19 },
        Brick = new Kind { Name = "a 50 t hull with no wings", Mass = 50000, Points = 0, Cols = 56, Rows = 78 };
    private static readonly Kind[] Kinds = { Tug, Squall, Racer, Brick };

    private static readonly Dictionary<Ship, double> masses = new Dictionary<Ship, double>(), felt = new Dictionary<Ship, double>(), seen = new Dictionary<Ship, double>();
    private static StarSystem sky;
    private static BodyOrbit venus;

    private static class Stubs
    {
        internal static bool Mass(Ship __instance, ref double __result) { __result = masses[__instance]; return false; }
        internal static bool Feel(Ship __instance, double value) { felt[__instance] = value; return false; }
        internal static bool Skip() { return false; }
        // Ship.UpdateGravAndAtmo, the parts that matter: no more than three times a second, and then the ship's lift and drag.
        internal static bool Air(Ship __instance, BodyOrbit boGrav, Vector2 ptPORGrav)
        {
            double was;
            if (boGrav == null || (seen.TryGetValue(__instance, out was) && StarSystem.fEpoch - was < 0.33000001311302185)) return false;
            seen[__instance] = StarSystem.fEpoch;
            LiftDrag.Invoke(__instance, new object[] { ptPORGrav });
            return false;
        }
    }
    private static readonly MethodInfo LiftDrag = typeof(Ship).GetMethod("CalculateLiftDrag", Any), One = typeof(StarSystem).GetMethod("UpdateShip", Any), Groups = typeof(StarSystem).GetMethod("UpdateDockingGroups", Any);

    private static void Hooks()
    {
        Harmony h = new Harmony("tests");
        foreach (string m in new[] { "Log", "LogWarning", "LogError" })
            foreach (MethodInfo x in typeof(UnityEngine.Debug).GetMethods(Any | BindingFlags.DeclaredOnly).Where(x => x.Name == m)) h.Patch(x, new HarmonyMethod(typeof(Stubs).GetMethod("Skip", Any)));
        var says = new BepInEx.Logging.ManualLogSource("tests");
        says.LogEvent += (o, e) => { if (e.Level == BepInEx.Logging.LogLevel.Error || e.Level == BepInEx.Logging.LogLevel.Warning) Check("nothing goes wrong inside the mod", false, Convert.ToString(e.Data)); };
        typeof(Plugin).GetField("Log", Any).SetValue(null, says);
        foreach (string s in new[] { "AtmoEnabled", "CarriedGravity", "AccurateStep", "OrbitFresh", "RealLift" }) Setting(s, true);
        Setting("RealHeights", false);
        int ours = 0;
        foreach (Type t in typeof(Plugin).Assembly.GetTypes().Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0))
            if (t.Name.StartsWith("RealLift") || new[] { "RailVelocityPatch", "CarryShipPatch", "CarryGroupsPatch", "CarryGroupPatch", "CarryStepPatch", "CarryNavPatch", "RealAirPatch", "RealDensityPatch" }.Contains(t.Name))
            { h.CreateClassProcessor(t).Patch(); if (t.Name.StartsWith("RealLift")) ours++; }
        Check("RealLift's hooks fit the game's routines", ours == 6, ours.ToString());
        Action<string, string> stub = (m, s) => { foreach (MethodInfo x in typeof(Ship).GetMethods(Any | BindingFlags.DeclaredOnly).Where(x => x.Name == m && (s != "Air" || x.GetParameters().Length > 0))) h.Patch(x, new HarmonyMethod(typeof(Stubs).GetMethod(s, Any)) { priority = Priority.Last }); };
        stub("get_Mass", "Mass"); stub("set_Gravity", "Feel"); stub("UpdateGravAndAtmo", "Air");
        foreach (string s in new[] { "DamageOverTime", "Sparks", "UpdateCrewSkills", "GravApplyCrew", "PostUpdate", "AccrueTowGroupLoad" }) stub(s, "Skip");
        CrewSim.bPoolShipUpdates = true;
    }

    private static void Sky(string data)
    {
        var all = new Dictionary<string, JsonStarSystemSave>();
        foreach (string f in Directory.GetFiles(Path.Combine(data, "star_systems"), "*.json", SearchOption.AllDirectories)) DataHandler.JsonToData(f, all);
        StarSystem.fEpoch = Epoch;
        sky = Blank<StarSystem>();
        foreach (string f in new[] { "aBOs", "dictBOHierarchy", "dictShips", "_dockingGroups", "_updatedGroups" }) Set(sky, f, Activator.CreateInstance(typeof(StarSystem).GetField(f, Any).FieldType));
        Set(sky, "fGravAccelConstant", 2E-44f);
        MethodInfo spawn = typeof(StarSystem).GetMethod("SpawnBO", Any);
        foreach (JsonSpawnBodyOrbit b in all["NewGame"].aSpawnBodies) spawn.Invoke(sky, new object[] { b });
        foreach (BodyOrbit b in sky.aBOs.Values) if (b.boParent == null) Set(sky, "boStar", b);
        CrewSim.system = sky;
        venus = sky.aBOs["Venus"];
    }

    private const double Up = 6102.2, Angle = 0.7;       // where the cloud cities hang: km from the middle of Venus

    private static void Begin()
    {
        masses.Clear(); felt.Clear(); seen.Clear();
        StarSystem.fEpoch = Epoch;
        foreach (BodyOrbit b in sky.aBOs.Values) b.UpdateTime(Epoch);
        sky.dictShips.Clear();
    }

    /// <summary>nose: degrees above the horizon ahead. along: m/s, anticlockwise on the map; minus the other way, and the nose with it.</summary>
    private static Ship Make(string id, Kind k, double along, double nose, double rise = 0, double km = Up)
    {
        Ship s = Blank<Ship>();
        s.strRegID = id;
        s.aWPs = new List<WaypointShip>();
        s.aNavs = new List<CondOwner>();
        Set(s, "aDocked", new Dictionary<string, Ship>());
        typeof(Ship).GetFields(Any).First(f => f.FieldType == typeof(ShipSitu) && f.Name.Contains("objSS")).SetValue(s, new ShipSitu());
        Set(s, "nCols", k.Cols); Set(s, "nRows", k.Rows);
        Set(s, "fAeroCoefficient", (float)k.Points);
        masses[s] = k.Mass;
        double c = Math.Cos(Angle), n = Math.Sin(Angle), way = along < 0 ? -1 : 1;
        s.objSS.vPosx = venus.dXReal + km / Km * c; s.objSS.vPosy = venus.dYReal + km / Km * n;
        s.objSS.vVelX = venus.dVelX + (rise * c - along * n) * Metre; s.objSS.vVelY = venus.dVelY + (rise * n + along * c) * Metre;
        s.objSS.fRot = (float)(Angle + (way > 0 ? nose * -Rad : Math.PI + nose * Rad));      // nose ahead along the horizon at Angle, or Angle + half a turn; up is towards Angle
        s.objSS.strBOPORShip = "Venus";
        sky.dictShips[id] = s;
        Stubs.Air(s, venus, sky.GetGravAccel(venus, s.objSS));
        return s;
    }

    private static void Move(double dt)
    {
        OrbitFrame.Open();
        StarSystem.fEpoch += dt;
        foreach (BodyOrbit b in sky.aBOs.Values) b.UpdateTime(StarSystem.fEpoch);
        var docking = (List<Ship>)typeof(StarSystem).GetField("_dockingGroups", Any).GetValue(sky);
        docking.Clear();
        foreach (Ship s in sky.dictShips.Values) { One.Invoke(sky, new object[] { dt, s }); if (s.HasDockGroup) docking.Add(s); }
        if (docking.Count > 0) Groups.Invoke(sky, new object[] { dt });
        OrbitFrame.Close();
    }

    private static double X(Ship s) { return (s.objSS.vPosx - venus.dXReal) / Metre; }
    private static double Y(Ship s) { return (s.objSS.vPosy - venus.dYReal) / Metre; }
    private static double VX(Ship s) { return (s.objSS.vVelX - venus.dVelX) / Metre; }
    private static double VY(Ship s) { return (s.objSS.vVelY - venus.dVelY) / Metre; }
    private static double R(Ship s) { return Math.Sqrt(X(s) * X(s) + Y(s) * Y(s)); }
    private static double Rise(Ship s) { return (X(s) * VX(s) + Y(s) * VY(s)) / R(s); }
    private static double Along(Ship s) { return (X(s) * VY(s) - Y(s) * VX(s)) / R(s); }
    private static double Lift(Ship s) { return (X(s) * s.objSS.vAccLift.x + Y(s) * s.objSS.vAccLift.y) / R(s) / Metre / G; }     // g, upwards
    private static double Drag(Ship s) { return s.objSS.vAccDrag.magnitude / Metre / G; }
    /// <summary>To the bit. Unity's own == calls two vectors the same when they are within 0.00001, and everything here is far smaller.</summary>
    private static bool Same(Vector2 a, Vector2 b) { return a.x == b.x && a.y == b.y; }
    private static bool None(Vector2 a) { return a.x == 0f && a.y == 0f; }
    private static double Rho { get { return GasContainer.GetGasDensity(venus.GetAtmosphereAtDistance(Up / Km)); } }

    // ------------------------------------------------------------- 1

    private static void Law()
    {
        Console.WriteLine("The law");
        foreach (Kind k in Kinds)
        {
            HullAir.Hull h = HullAir.Of(k.Cols, k.Rows, k.Points, 0);
            double size = (k.Cols + k.Rows) * 0.32 / 2, side = size * Mathf.Lerp(3f, 15f, (float)(size - 3) / 50f), front = side / Math.Max(1.0, k.Points / 100);
            double hard = 0, gain = double.NegativeInfinity, flip = 0; int wrong = 0;
            for (double a = -180; a <= 180; a += 0.5)
            {
                h.Rot = (a - 90) * Rad;                     // going along +x, nose a degrees above it
                double fx, fy, m, fx2, fy2; HullAir.Force(h, 0, 2, 100, 0, out fx, out fy, out m);
                double q = 0.5 * 2 * 100 * 100;
                hard = Math.Max(hard, Math.Sqrt(fx * fx + fy * fy) / (q * side));
                gain = Math.Max(gain, fx);
                bool up = (a > 0.4 && a < 89.6) || (a > -179.6 && a < -90.4), down = (a < -0.4 && a > -89.6) || (a > 90.4 && a < 179.6);     // tail first, a lifted nose is a dropped tail
                if (k.Points > 0 && ((up && !(fy > 0)) || (down && !(fy < 0)))) wrong++;
                h.Rot = -h.Rot; HullAir.Force(h, 0, 2, -100, 0, out fx2, out fy2, out m);
                flip = Math.Max(flip, Math.Max(Math.Abs(fx + fx2), Math.Abs(fy - fy2)) / q);
            }
            double x, y, s; h.Rot = -Math.PI / 2; HullAir.Force(h, 0, 2, 100, 0, out x, out y, out s);
            double nose = -x / 1e4, off = Math.Abs(y) / 1e4; h.Rot = 0; HullAir.Force(h, 0, 2, 100, 0, out x, out y, out s);
            Check(k.Name + ": nose first and side on are the game's own drag, with no lift", Math.Abs(nose / front - 1) < 1e-6 && Math.Abs(-x / 1e4 / side - 1) < 1e-6 && off < 1e-9 && Math.Abs(y) / 1e4 < 1e-9, front.ToString("0.0") + " and " + side.ToString("0.0") + " m2");
            Check("  no angle pushes harder than side on, none pushes her along, and either way round is the same", hard < 1.0001 && gain < 0 && flip < 1e-9 && wrong == 0, "at most " + hard.ToString("0.000") + " of it");
        }
        // The game's step gets the mean; the true path comes from steps a hundred times finer.
        foreach (Kind k in Kinds)
            foreach (double v in new[] { 100.0, 300, 2000 })
            {
                double worst = 0;
                foreach (double dt in new[] { 0.017, 0.27, 0.53, 1.6 })
                {
                    HullAir.Hull[] h = { HullAir.Of(k.Cols, k.Rows, k.Points, -80 * Rad) };
                    double a, b, c, d, ux = v, uy = -5, sx = v, sy = -5;
                    HullAir.Mean(h, 1, k.Mass, 2.16, ux, uy, 3, -8, 0.05, dt, out a, out b, out c, out d);
                    ux += (a + c + 3) * dt; uy += (b + d - 8) * dt;
                    int n = 20000;
                    for (int i = 0; i < n; i++)
                    {
                        double fx, fy, s; HullAir.Force(h[0], 0.05 * dt * i / n, 2.16, sx, sy, out fx, out fy, out s);
                        fx /= k.Mass; fy /= k.Mass; double z = Math.Sqrt(fx * fx + fy * fy); if (z > 2000) { fx *= 2000 / z; fy *= 2000 / z; }
                        sx += (fx + 3) * dt / n; sy += (fy - 8) * dt / n;
                    }
                    worst = Math.Max(worst, Math.Sqrt((ux - sx) * (ux - sx) + (uy - sy) * (uy - sy)) / v);
                }
                Check(k.Name + " at " + v + " m/s: a step at any clock rate ends at the speed it should", worst < 0.06, "at most " + (worst * 100).ToString("0.0") + "% out");
            }
    }

    // ------------------------------------------------------------- 2

    /// <summary>The nose-up angle and the thrust along the nose, m/s2, that fly her level.</summary>
    private static void Trim(Kind k, double v, out double nose, out double thrust)
    {
        double pull = sky.GetGravAccel(venus, sky.dictShips.Values.First().objSS).magnitude / Metre - v * v / (Up * 1000), lo = 0, hi = 45, d = 0;
        for (int i = 0; i < 60; i++)
        {
            nose = (lo + hi) / 2;
            HullAir.Hull h = HullAir.Of(k.Cols, k.Rows, k.Points, (nose - 90) * Rad);
            double fx, fy, s; HullAir.Force(h, 0, Rho, v, 0, out fx, out fy, out s);
            d = -fx / k.Mass;
            if (fy / k.Mass + d * Math.Tan(nose * Rad) < pull) lo = nose; else hi = nose;
        }
        nose = hi; thrust = d / Math.Cos(nose * Rad);
    }

    private static void Push(Ship s, double g)      // along the nose
    {
        s.objSS.vAccRCS = new Vector2((float)(-Math.Sin(s.objSS.fRot) * g * Metre), (float)(Math.Cos(s.objSS.fRot) * g * Metre));
    }

    private static void Flying()
    {
        Console.WriteLine("In the game's own step, where the cloud cities hang (" + Rho.ToString("0.00") + " kg/m3)");
        foreach (object[] c in new[] { new object[] { Tug, 200.0 }, new object[] { Squall, 100.0 }, new object[] { Racer, 70.0 }, new object[] { Racer, 300.0 } })
        {
            Kind k = (Kind)c[0]; double v = (double)c[1], nose, thrust;
            Begin(); Make("T", k, v, 0); Trim(k, v, out nose, out thrust);
            foreach (double way in new[] { 1.0, -1.0 })
                foreach (double dt in new[] { 1.0 / 60, 1.0 / 30, 16.0 / 30 })
                {
                    Begin();
                    Ship s = Make("H", k, v * way, nose);
                    double off = 0, was = R(s), level = (sky.GetGravAccel(venus, s.objSS).magnitude / Metre - v * v / was) / G;
                    for (double t = 0; t < 60; t += dt)
                    {
                        // The horizon turns under her as she goes round.
                        s.objSS.fRot = (float)(Math.Atan2(Y(s), X(s)) + (way > 0 ? -nose * Rad : Math.PI + nose * Rad));
                        Push(s, thrust); Move(dt);
                        off = Math.Max(off, Math.Abs(Along(s) - v * way) / v);
                    }
                    Check(k.Name + ", " + v + " m/s " + (way > 0 ? "one way" : "the other") + ", steps of " + dt.ToString("0.000") + " s: level flight for a minute", off < 0.02 && Math.Abs(R(s) - was) < 30 && Math.Abs(felt[s] - level) < 0.02,
                        "nose up " + nose.ToString("0.0") + ", thrust " + (thrust / G).ToString("0.00") + " g, lift " + Lift(s).ToString("0.00") + ", drag " + Drag(s).ToString("0.00") + "; " + (R(s) - was).ToString("0") + " m, felt " + felt[s].ToString("0.00"));
                    if (dt < 0.02 && way > 0)
                    {
                        s.objSS.vAccRCS = Vector2.zero; double v0 = Along(s); Move(dt);
                        Check("  let go: braking " + ((v0 - Along(s)) / dt / G).ToString("0.00") + " g, felt " + felt[s].ToString("0.00"), felt[s] < 1.0 || v >= 300);
                    }
                }
        }
        foreach (Kind k in Kinds)
        {
            Begin();
            Ship level = Make("L", k, 200, 0), side = Make("S", k, 200, 90);
            HullAir.Hull h = HullAir.Of(k.Cols, k.Rows, k.Points, 0);
            double q = 0.5 * Rho * 200 * 200 / k.Mass / G;
            Check(k.Name + " at 200 m/s, nose level: no lift, and the game's drag; side on, the game's drag", Math.Abs(Lift(level)) < 1e-3 && Math.Abs(Drag(level) / (q * h.Front) - 1) < 1e-3 && Math.Abs(Lift(side)) < 1e-3 && Math.Abs(Drag(side) / (q * h.Side) - 1) < 1e-3, Drag(level).ToString("0.00") + " and " + Drag(side).ToString("0.00") + " g");
        }
        // Sudden, hard and long.
        foreach (Kind k in Kinds)
        {
            Begin();
            Ship s = Make("H", k, 300, 0, -20);
            s.objSS.fW = 0.5f;                              // tumbling, at 16x and a poor frame rate
            double fast = 0; bool ok = true;
            for (double t = 0; t < 40; t += 1.0) { Move(1.0); double u = Math.Sqrt(Rise(s) * Rise(s) + Along(s) * Along(s)); fast = Math.Max(fast, u); ok &= !double.IsNaN(u); }
            Check(k.Name + " tumbling at 300 m/s, a second a step: never thrown about", ok && fast < 330, "at most " + fast.ToString("0") + " m/s, " + Math.Sqrt(Rise(s) * Rise(s) + Along(s) * Along(s)).ToString("0") + " at the end");
            Begin();
            s = Make("H", k, 100, 0, 0, 6352);
            Move(3600);
            Check("  an hour in one step does not break her", !double.IsNaN(R(s) + Along(s)) && Math.Abs(Along(s)) < 40000, (R(s) / 1000 - Up).ToString("0") + " km from there, " + Drag(s).ToString("0.00") + " g");
        }
        Begin();
        Ship held = Make("H", Tug, 200, 45);
        bool blew = Drag(held) > 1;
        held.objSS.bBOLocked = true;
        LiftDrag.Invoke(held, new object[] { Vector2.zero });
        Check("a ship tied up at a station feels no air", blew && None(held.objSS.vAccDrag) && None(held.objSS.vAccLift));
        Begin();
        Ship high = Make("H", Tug, 200, 45, 0, 7000);
        for (int i = 0; i < 30; i++) Move(0.1);
        Check("above the air there is none", None(high.objSS.vAccDrag) && None(high.objSS.vAccLift));
        // Out of the air, what it was must not stay with her.
        Begin();
        Ship climb = Make("H", Tug, 200, 45, 0, 6100);
        Move(0.1);
        climb.objSS.vPosx = venus.dXReal + 7000 / Km; climb.objSS.vPosy = venus.dYReal;
        Move(0.1);
        Check("leaving the air, the push goes at once", None(climb.objSS.vAccDrag));
    }

    // ------------------------------------------------------------- 3

    private static void Switch()
    {
        Console.WriteLine("The switch");
        Setting("RealLift", false);
        foreach (Kind k in Kinds)
        {
            Begin();
            Ship s = Make("H", k, 200, 14);
            Vector2 pull = sky.GetGravAccel(venus, s.objSS);
            ShipSitu copy = new ShipSitu(); copy.CopyFrom(s.objSS, false); copy.strBOPORShip = "Venus";
            double size = (k.Cols + k.Rows) * 0.32 / 2.0; float wide = Mathf.Lerp(3f, 15f, (float)(size - 3.0) / 50f), n = k.Points == 0 ? 1f : (float)k.Points;
            copy.CalculateLiftDrag((double)n / k.Mass, size * wide / Math.Max(1.0, n / 100f), size * wide, k.Mass, pull);
            Check(k.Name + ": off, the game's own figures to the bit", Same(copy.vAccLift, s.objSS.vAccLift) && Same(copy.vAccDrag, s.objSS.vAccDrag) && !None(s.objSS.vAccDrag), "drag " + Drag(s).ToString("0.00") + " g at 14 degrees" + (Same(copy.vAccDrag, s.objSS.vAccDrag) ? "" : "; " + (copy.vAccDrag.magnitude / s.objSS.vAccDrag.magnitude).ToString("R") + " of it"));
            double was = Drag(s);
            Setting("RealLift", true);
            seen.Clear(); Move(1e-4); Move(1e-4);          // taken up when the game next works its own out, within a third of a second
            double now = Drag(s);
            Setting("RealLift", false);
            Move(1e-4); seen.Clear(); Move(1e-4);
            Check("  on and off again in flight", (k == Brick || now < 0.5 * was) && now > 0 && Math.Abs(Drag(s) / was - 1) < 0.02, now.ToString("0.00") + " g on, " + Drag(s).ToString("0.00") + " off");
        }
        Setting("RealLift", true);
    }

    // ------------------------------------------------------------- 4

    private static void Docked()
    {
        Console.WriteLine("Docked");
        Begin();
        Ship a = Make("A", Squall, 100, 5), b = Make("B", Tug, 100, 5);
        b.objSS.fRot += (float)(Math.PI / 2);
        LiftDrag.Invoke(b, new object[] { sky.GetGravAccel(venus, b.objSS) });
        DockGroup g = new DockGroup(); g.AddShip(a); g.AddShip(b);
        Set(a, "aDocked", new Dictionary<string, Ship> { { "B", b } }); Set(b, "aDocked", new Dictionary<string, Ship> { { "A", a } });
        double ax, ay, s1, bx, by; HullAir.Force(HullAir.Of(Squall.Cols, Squall.Rows, Squall.Points, a.objSS.fRot), 0, Rho, VX(a), VY(a), out ax, out ay, out s1);
        HullAir.Force(HullAir.Of(Tug.Cols, Tug.Rows, Tug.Points, b.objSS.fRot), 0, Rho, VX(a), VY(a), out bx, out by, out s1);
        double wx = (ax + bx) / (Squall.Mass + Tug.Mass), wy = (ay + by) / (Squall.Mass + Tug.Mass);
        Move(1.0 / 60);
        double hx = (a.objSS.vAccLift.x + a.objSS.vAccDrag.x) / Metre, hy = (a.objSS.vAccLift.y + a.objSS.vAccDrag.y) / Metre;
        Check("two ships take their hulls' push together, over their mass together", Math.Abs(hx - wx) + Math.Abs(hy - wy) < 0.05 * (Math.Abs(wx) + Math.Abs(wy)), hx.ToString("0.00") + ", " + hy.ToString("0.00") + " m/s2; worked out " + wx.ToString("0.00") + ", " + wy.ToString("0.00"));
        Check("  the same for both, and what the crew feel is that", Same(a.objSS.vAccLift, b.objSS.vAccLift) && Same(a.objSS.vAccDrag, b.objSS.vAccDrag) && Math.Abs(felt[a] - Math.Sqrt(hx * hx + hy * hy) / G) < 0.01 && felt[a] == felt[b], felt[a].ToString("0.00") + " g");
        double v1 = VX(a), v2 = VY(a);
        for (int i = 0; i < 20; i++) Move(16.0 / 30);
        Check("  ten seconds at 16x: still one, and slowed", !double.IsNaN(R(a)) && Math.Abs(a.objSS.vVelX - b.objSS.vVelX) < 1e-20 && Math.Abs(Along(a)) < 100, Along(a).ToString("0") + " m/s");
        Vector2 drag = a.objSS.vAccDrag;
        g.TimeAdvance(0.0);
        Check("  with no time passing nothing changes", Same(a.objSS.vAccDrag, drag) && (g.Anchor.vAccDrag - drag).magnitude < 1e-4f * drag.magnitude);
        g.UndockShip(a);
        Move(0.1);
        Check("  apart, each its own", !Same(a.objSS.vAccDrag, b.objSS.vAccDrag));
    }

    private static readonly MethodInfo Moment = typeof(RealLiftAir).GetMethod("Alone", Any);

    /// <summary>A course with nothing left of it: the game's own answer is that it does not move her.</summary>
    private static Ostranauts.ShipGUIs.Utilities.NavData Over()
    {
        var nav = Blank<Ostranauts.ShipGUIs.Utilities.NavData>();
        Set(nav, "_navPoints", new List<Ostranauts.ShipGUIs.Utilities.NavDataPoint> { Blank<Ostranauts.ShipGUIs.Utilities.NavDataPoint>() });
        return nav;
    }

    private static DockGroup Join(Ship a, Ship b, bool moored)
    {
        DockGroup g = new DockGroup(); g.AddShip(a); g.AddShip(b, moored);
        Set(a, "aDocked", new Dictionary<string, Ship> { { b.strRegID, b } }); Set(b, "aDocked", new Dictionary<string, Ship> { { a.strRegID, a } });
        return g;
    }

    /// <summary>Coming and going: what the first version got wrong, found in Astra's review.</summary>
    private static void Edges()
    {
        Console.WriteLine("Coming and going");
        Begin();
        Ship a = Make("A", Tug, 100, 90);
        Set(a, "aDocked", new Dictionary<string, Ship>());
        Ship b = Blank<Ship>();                                 // as the game loads a ship it has let go: her last push in the save, and never told of the air
        b.strRegID = "B"; b.aWPs = new List<WaypointShip>(); b.aNavs = new List<CondOwner>();
        Set(b, "aDocked", new Dictionary<string, Ship>());
        ShipSitu sb = new ShipSitu(); sb.CopyFrom(a.objSS, false); sb.strBOPORShip = "Venus"; sb.vAccDrag = a.objSS.vAccDrag; sb.vAccLift = a.objSS.vAccLift;
        typeof(Ship).GetFields(Any).First(f => f.FieldType == typeof(ShipSitu) && f.Name.Contains("objSS")).SetValue(b, sb);
        masses[b] = Tug.Mass; seen[b] = double.MaxValue; sky.dictShips["B"] = b;
        bool had = !None(sb.vAccDrag);
        Move(0.1);
        Check("a ship let go and out of play keeps none of the push she had", had && None(sb.vAccDrag) && None(sb.vAccLift));

        foreach (double dt in new[] { 1.0 / 30, 16.0 / 30 })
        {
            Begin();
            a = Make("A", Racer, 100, 90); b = Make("B", Racer, 100, 90);
            DockGroup g = Join(a, b, true);
            double x = X(a) - X(b), y = Y(a) - Y(b), far = 0;
            for (double t = 0; t < 10; t += dt) { Move(dt); far = Math.Max(far, Math.Sqrt(Math.Pow(X(a) - X(b) - x, 2) + Math.Pow(Y(a) - Y(b) - y, 2))); }
            Check("moored, side on at 100 m/s, steps of " + dt.ToString("0.000") + " s: ten seconds and they are still together", far < 0.5 && Math.Abs(Along(a)) < 60, far.ToString("0.000") + " m apart, at " + Along(a).ToString("0") + " m/s");
        }

        Begin();
        a = Make("H", Tug, 0, 0, 1000, 6300);
        a.objSS.vAccRCS = new Vector2((float)(12 * Metre * Math.Cos(Angle)), (float)(12 * Metre * Math.Sin(Angle)));
        a.objSS.fRot = (float)(Angle - Math.PI / 2);
        bool air = Drag(a) > 0;
        Move(3600);
        Check("an hour's skip begun climbing out of the air does not drag her all the way", Drag(a) < 0.001, (air ? "" : "no air where she began; ") + Drag(a).ToString("0.00000") + " g");

        foreach (Kind k in new[] { Racer, Tug })
        {
            Begin();
            a = Make("H", k, 200, 90); Move(16.0 / 30); double free = Along(a);
            Begin();
            a = Make("H", k, 200, 90); a.objSS.NavData = Over(); Move(16.0 / 30);
            Check(k.Name + ": the step in which a plotted course ends is flown like any other", Math.Abs(Along(a) - free) < 0.01 && free > 0, Along(a).ToString("0.0") + " m/s, " + free.ToString("0.0") + " without one");
        }

        Begin();
        a = Make("A", Racer, 100, 0); a.objSS.fW = 0.25f; Move(16.0 / 30); double alone = Rise(a);
        Begin();
        a = Make("A", Racer, 100, 0); b = Make("B", Racer, 100, 0); a.objSS.fW = b.objSS.fW = 0.25f;
        DockGroup turning = Join(a, b, false); turning.Anchor.fW = 0.25f;
        Move(16.0 / 30);
        Check("two of a kind turning together fly as one does", Math.Abs(Rise(a) - alone) < 0.2, Rise(a).ToString("0.0") + " m/s of climb, " + alone.ToString("0.0") + " alone");

        // A tow on a plotted course: the game has put her at the end of the step before the air is read.
        Begin();
        double gap = 16.0 / 30;
        StarSystem.fEpoch += gap;
        foreach (BodyOrbit o in sky.aBOs.Values) o.UpdateTime(StarSystem.fEpoch);
        a = Make("A", Racer, 100, 30); b = Make("B", Racer, 100, 30);
        Moment.Invoke(null, new object[] { a, 0.0, 0.0 }); double one = Drag(a);
        DockGroup tow = Join(a, b, false); a.objSS.NavData = Over();
        tow.Anchor.strBOPORShip = "Venus";
        tow.TimeAdvance(gap);
        Check("a tow on a plotted course feels the air where she is", Math.Abs(Drag(a) / one - 1) < 0.001, Drag(a).ToString("0.000") + " g, " + one.ToString("0.000") + " alone");

        // The hold's known push beside a city, by herself and docked.
        MethodInfo held = typeof(HoldStation).GetMethod("HeldUp", Any);
        double[] known = new double[2];
        for (int i = 0; i < 2; i++)
        {
            Begin();
            a = Make("A", Tug, 37, 90);
            Ship city = Make("C", Tug, 37, 0); city.objSS.bIsBO = true;
            if (i == 1) { b = Make("B", Tug, 37, 90); Join(a, b, false); }
            sky.dictShips.Remove("C");
            Move(1.0 / 60);
            object[] args = { a.objSS, city, 0.0, 0.0 };
            held.Invoke(null, args);
            double px = (double)args[2] - a.objSS.vAccEx.x / Metre, py = (double)args[3] - a.objSS.vAccEx.y / Metre;
            known[i] = px * -Math.Sin(Angle) + py * Math.Cos(Angle);        // along the horizon, where only the air pushes
        }
        Check("hold station knows the air's push, docked or not", known[0] < -4 && Math.Abs(known[1] / known[0] - 1) < 0.02, known[0].ToString("0.0") + " and " + known[1].ToString("0.0") + " m/s2");
    }

    // ------------------------------------------------------------- 5

    /// <summary>The hold's own law beside a cloud city: 37 m/s of air, the ship turning slowly round, thrust as a second's worth of rotors.</summary>
    private static void City()
    {
        Console.WriteLine("Holding beside a cloud city, which goes through the air at 37 m/s");
        foreach (Kind k in new[] { Tug, Squall, Racer })
            foreach (double dt in new[] { 1.0 / 30, 16.0 / 30 })
            {
                HoldLaw law = new HoldLaw();
                double[] io = new double[13];
                HullAir.Hull[] h = new HullAir.Hull[1];
                double x = 5, y = -5, vx = 0.5, vy = 0, ax = 0, ay = 0, g = 8.73, fx = 0, fy = 0, worst = 0;
                for (double t = 0; t < 400; t += dt)
                {
                    io[0] = x; io[1] = y; io[2] = vx; io[3] = vy; io[4] = ax; io[5] = ay; io[6] = 30; io[7] = 1; io[11] = fx; io[12] = fy - g;
                    law.Step(dt, io);
                    ax = io[8]; ay = io[9];
                    h[0] = HullAir.Of(k.Cols, k.Rows, k.Points, t * 0.02);
                    double a, b, c, d; HullAir.Mean(h, 1, k.Mass, 2.16, vx + 37.1, vy, ax, ay - g, 0.02, dt, out a, out b, out c, out d);
                    fx = a + c; fy = b + d;
                    x += vx * dt + (ax + fx) * dt * dt / 2; y += vy * dt + (ay + fy - g) * dt * dt / 2;
                    vx += (ax + fx) * dt; vy += (ay + fy - g) * dt;
                    if (t > 60) worst = Math.Max(worst, Math.Sqrt(vx * vx + vy * vy));
                }
                Check(k.Name + ", steps of " + dt.ToString("0.000") + " s, turning all the while", worst < (dt < 0.1 ? 0.05 : 0.6) && Math.Sqrt(x * x + y * y) < 60, "never faster than " + worst.ToString("0.00") + " m/s past it, " + Math.Sqrt(x * x + y * y).ToString("0") + " m off");
            }
    }

    // ------------------------------------------------------------- 6

    private static void Cost()
    {
        HullAir.Hull[] h = { HullAir.Of(56, 78, 3700, 0.3) };
        double a, b, c, d, sum = 0; int n = 200000;
        Stopwatch w = Stopwatch.StartNew();
        for (int i = 0; i < n; i++) { HullAir.Mean(h, 1, 51151, 2.16, 200, i % 7, 1, -8, 0, 1.0 / 60, out a, out b, out c, out d); sum += a; }
        double play = w.Elapsed.TotalMilliseconds / n * 1000;
        w = Stopwatch.StartNew(); HullAir.Mean(h, 1, 2215, 2.16, 300, 1, 1, -8, 0, 36000, out a, out b, out c, out d); double skip = w.Elapsed.TotalMilliseconds;
        Console.WriteLine("Cost: " + play.ToString("0.00") + " microseconds a ship a frame; " + skip.ToString("0.0") + " ms for ten hours in one step");
        Check("it costs next to nothing", play < 20 && skip < 50 && !double.IsNaN(sum));
    }

    private static int Main(string[] args)
    {
        Hooks();
        Sky(args[0]);
        Law(); Flying(); Switch(); Docked(); Edges(); City(); Cost();
        Console.WriteLine(bad == 0 ? ran + " checks, all good" : bad + " of " + ran + " FAILED");
        return bad == 0 ? 0 : 1;
    }
}
