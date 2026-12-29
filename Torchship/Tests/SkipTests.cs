// The same plan flown twice from the same start round Earth: tick by tick as in play, and through one skip. The ship's step,
// the choice of body, the pull, the bodies' motion and the docked group are the game's own code with Ad Aspera's hooks
// fitted; the hooks are fitted by the real Harmony. Stood in for: Ship.Maneuver's thrust (steady mass, endless gas: the game's own
// needs a built ship), and what the ship's step does besides moving it (wear, sparks, skills, air). No reactor: the
// torch through a skip is not tried here. Also: the module, made from the game's own data.
using System;
using System.Collections.Generic;
using Ostranauts.Utils.Models;
using Ostranauts.ShipGUIs.Utilities;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BepInEx.Configuration;
using Torchship;
using Torchship.NavMods;
using HarmonyLib;
using SolarSystem;
using UnityEngine;

internal static class SkipTests
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const double Epoch = 65627498854.0278, Metre = 1.0 / 149597872000.0;
    // The clock is a double near 6.6e10 and moves in steps of 7.6 millionths of a second. A tick it cannot hold exactly is rounded
    // the same way every time, and Earth moves 30 km a second: an hour of 0.05 s ticks puts the ship kilometres out. Real frames are uneven.
    private const double Frame = 1.0 / 16;
    private static int bad, ran;
    private static double push = 0.5 * Metre;       // full thrust: half a metre a second each second

    private static void Check(string what, bool ok, string saw = "")
    {
        ran++;
        if (!ok) bad++;
        Console.WriteLine((ok ? "  ok    " : "  FAIL  ") + what + (saw == "" ? "" : "   (" + saw + ")"));
    }

    private static class Stubs
    {
        // Ship.Maneuver with its thrust reduced to a steady push; the turning half is the game's, line for line.
        public static bool Maneuver(Ship __instance, float fX, float fY, float fR, float fDeltaTime)
        {
            ShipSitu s = __instance.objSS;
            if (Math.Abs(fX) + Math.Abs(fY) + Math.Abs(fR) <= 1E-05f) { s.vAccRCS = Vector2.zero; s.fA = 0f; }
            else
            {
                float cos = (float)Math.Cos(s.fRot), sin = (float)Math.Sin(s.fRot);
                s.vAccRCS.x = (float)((fX * cos - fY * sin) * push);
                s.vAccRCS.y = (float)((fX * sin + fY * cos) * push);
                float num = fR * fDeltaTime;
                if (Math.Abs(s.fW) > 1E-07 && s.fW * (s.fW + num) < 0f) s.fW = 0f;
                else { s.fW += num; s.fA = num / fDeltaTime; }
            }
            if (s._dockGroup != null) s._dockGroup.SyncShipInput(s);
            return false;
        }
        public static bool Least(ref float __result, float __0) { __result = __0; return false; }
        public static bool LeastD(ref double __result, double __0) { __result = __0; return false; }
        public static bool None(ref CondOwner __result) { __result = null; return false; }
        public static bool Skip() { return false; }
        public static bool No(ref bool __result) { __result = false; return false; }
        public static bool Mass(ref double __result) { __result = 1e5; return false; }
        public static bool Ship0(ref string __result) { __result = ""; return false; }
    }

    private static T Blank<T>() { return (T)FormatterServices.GetUninitializedObject(typeof(T)); }

    private sealed class World
    {
        public StarSystem Sys;
        public Ship Ship, Other;
        public Flight Flight;
        public BodyOrbit Earth;

        public World(string plan, double heightKm, bool docked, double spin)
        {
            StarSystem.fEpoch = Epoch;
            Sys = Blank<StarSystem>();
            Set(Sys, "aBOs", new Dictionary<string, BodyOrbit>());
            Set(Sys, "dictShips", Activator.CreateInstance(typeof(StarSystem).GetField("dictShips", Any).FieldType));
            Set(Sys, "_dockingGroups", new List<Ship>());
            Set(Sys, "_updatedGroups", Activator.CreateInstance(typeof(StarSystem).GetField("_updatedGroups", Any).FieldType));
            Set(Sys, "fGravAccelConstant", 2E-44f);
            BodyOrbit sun = new BodyOrbit("Sol", 0.0001f, 0.0001f, 0.0, 0.0, 1.0, 695510.0, 1.9891E+30f, 24.47f, null);
            Earth = new BodyOrbit("Earth", (double)(1f - 0.0167f), (double)(1f + 0.0167f), -11.2f, 0.0167f, 1.0, 6371.0, 5.97e24f, 0.0, sun);
            BodyOrbit luna = new BodyOrbit("Luna", 0.00257 * (1 - 0.0549), 0.00257 * (1 + 0.0549), 80.0, 0.0549, 0.074794521, 1737.0, 7.34e22f, 0.0, Earth);
            sun.boChildren = new List<BodyOrbit> { Earth };
            Earth.boChildren = new List<BodyOrbit> { luna };
            foreach (BodyOrbit b in new[] { sun, Earth, luna }) { Sys.aBOs[b.strName] = b; b.UpdateTime(Epoch); }
            Set(Sys, "boStar", sun);
            CrewSim.system = Sys;

            double r = (6371 + heightKm) * 1000 * Metre;
            double v = Math.Sqrt(2E-44f * Earth.fMass / r);
            Ship = Make("H-US", r, v, spin);
            if (docked)
            {
                Other = Make("H-THEM", r + 40 * Metre, v, spin);
                DockGroup g = new DockGroup();
                g.AddShip(Ship);
                g.AddShip(Other);
            }
            Flight = new Flight { Ship = Ship, Run = new Runner(Plan.Read(plan)) };
            List<Flight> all = (List<Flight>)typeof(Flights).GetField("All", Any).GetValue(null);
            all.Clear();
            all.Add(Flight);
        }

        private static void Set(object o, string field, object v) { o.GetType().GetField(field, Any).SetValue(o, v); }

        private Ship Make(string id, double r, double v, double spin)
        {
            Ship s = Blank<Ship>();
            s.strRegID = id;
            s.aWPs = new List<WaypointShip>();
            FieldInfo situ = typeof(Ship).GetFields(Any).First(f => f.FieldType == typeof(ShipSitu) && f.Name.Contains("objSS"));
            situ.SetValue(s, new ShipSitu());
            s.objSS.vPosx = Earth.dXReal + r; s.objSS.vPosy = Earth.dYReal;
            s.objSS.vVelX = Earth.dVelX; s.objSS.vVelY = Earth.dVelY + v;
            s.objSS.fW = (float)spin;
            Sys.dictShips[id] = s;
            return s;
        }

        /// <summary>StarSystem.Update, the parts that move things.</summary>
        public void Tick(double dt)
        {
            Skips.Clear();
            Flights.Step(Sys, dt);
            AdAspera.OrbitFrame.Open();
            StarSystem.fEpoch += dt;
            foreach (BodyOrbit b in Sys.aBOs.Values) b.UpdateTime(StarSystem.fEpoch);
            List<Ship> docking = (List<Ship>)typeof(StarSystem).GetField("_dockingGroups", Any).GetValue(Sys);
            docking.Clear();
            foreach (Ship s in Sys.dictShips.Values)
            {
                typeof(StarSystem).GetMethod("UpdateShip", Any).Invoke(Sys, new object[] { dt, s });
                if (s.HasDockGroup) docking.Add(s);
            }
            typeof(StarSystem).GetMethod("UpdateDockingGroups", Any).Invoke(Sys, new object[] { dt });
            AdAspera.OrbitFrame.Close();
        }

        public double[] State()
        {
            ShipSitu s = Ship.objSS;
            return new[] { (s.vPosx - Earth.dXReal) / Metre, (s.vPosy - Earth.dYReal) / Metre, (s.vVelX - Earth.dVelX) / Metre, (s.vVelY - Earth.dVelY) / Metre, s.fRot, s.fW };
        }
    }

    private static double Off(double[] a, double[] b, int i) { double x = a[i] - b[i], y = a[i + 1] - b[i + 1]; return Math.Sqrt(x * x + y * y); }

    private static void Same(string what, string plan, double seconds, double heightKm, bool docked, double spin, double metres, double speed, bool finished = true)
    {
        World w = new World(plan, heightKm, docked, spin);
        int n = (int)Math.Round(seconds / Frame);
        for (int i = 0; i < n; i++) w.Tick(Frame);
        double[] live = w.State();
        bool doneLive = w.Flight.Run.Done;
        double sep = w.Other == null ? 0 : w.Ship.objSS.GetDistance(w.Other.objSS) / Metre;
        w = new World(plan, heightKm, docked, spin);
        w.Tick(seconds);
        double[] skip = w.State();
        double turn = Math.IEEERemainder(live[4] - skip[4], 2 * Math.PI) * 180 / Math.PI;
        double place = Off(live, skip, 0), v = Off(live, skip, 2);
        bool other = w.Other == null || Math.Abs(w.Ship.objSS.GetDistance(w.Other.objSS) / Metre - sep) < 1;
        Check(what, place < metres && v < speed && Math.Abs(turn) < 0.1 && Math.Abs(live[5] - skip[5]) < 1e-5 && doneLive == finished && w.Flight.Run.Done == finished && other,
            "apart " + place.ToString("0.0") + " m, " + v.ToString("0.0000") + " m/s, " + turn.ToString("0.000") + " deg" + (doneLive == finished && w.Flight.Run.Done == finished ? "" : "; finished: play " + doneLive + ", skip " + w.Flight.Run.Done) + (other ? "" : "; docked ship out of place"));
        Check("  the last point of the trail is where the ship is", w.Ship.objSS.aPathRecent.Count > 0 && Math.Sqrt(Math.Pow(w.Ship.objSS.aPathRecent[0].Item2.X - w.Ship.objSS.vPosx, 2) + Math.Pow(w.Ship.objSS.aPathRecent[0].Item2.Y - w.Ship.objSS.vPosy, 2)) / Metre < 60 * 35000);
        Check("  clock and bodies are where the game left them", StarSystem.fEpoch == Epoch + seconds && w.Earth.dTimeCalcLast == StarSystem.fEpoch);
    }

    private static void Hook(Harmony h, Type type, string name, string stub)
    {
        foreach (MethodInfo m in type.GetMethods(Any | BindingFlags.DeclaredOnly).Where(m => m.Name == name && !m.IsAbstract))
            h.Patch(m, new HarmonyMethod(typeof(Stubs).GetMethod(stub)) { priority = Priority.Last });
    }

    private static int Main(string[] args)
    {
        Console.WriteLine("The module, made from the game's own data");
        Harmony h = new Harmony("tests");
        h.Patch(AccessTools.Method(typeof(MathUtils), "Rand", new[] { typeof(float), typeof(float), typeof(MathUtils.RandType), typeof(string) }), new HarmonyMethod(typeof(Stubs).GetMethod("Least")));   // Unity's dice
        h.Patch(AccessTools.Method(typeof(MathUtils), "Rand", new[] { typeof(double), typeof(double), typeof(MathUtils.RandType), typeof(string) }), new HarmonyMethod(typeof(Stubs).GetMethod("LeastD")));
        Module(args[0]);

        Assembly ad = typeof(AdAspera.OrbitFrame).Assembly;
        Type plugin = ad.GetType("AdAspera.Plugin", true);
        foreach (string s in new[] { "CarriedGravity", "AccurateStep", "OrbitFresh" }) Setting(plugin, s, true);
        plugin.GetField("Log", Any).SetValue(null, new BepInEx.Logging.ManualLogSource("tests"));
        foreach (string c in new[] { "RailVelocityPatch", "CarryShipPatch", "CarryGroupsPatch", "CarryGroupPatch", "CarryStepPatch" }) h.CreateClassProcessor(ad.GetType("AdAspera." + c, true)).Patch();
        // Every hook of ours: a routine that is missing or changed shape stops here. The panel's and the skip screen's too.
        int hooks = 0;
        foreach (Type t in typeof(Flights).Assembly.GetTypes().Where(t => t.Namespace == Torchship.Plugin.NavModules && t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0)) { h.CreateClassProcessor(t).Patch(); hooks++; }
        Console.WriteLine("Hooks");
        Check(hooks + " hooks fit the game's routines", hooks == 30, hooks.ToString());
        Hook(h, typeof(Ship), "Maneuver", "Maneuver");
        foreach (string s in new[] { "DamageOverTime", "Sparks", "UpdateCrewSkills", "UpdateGravAndAtmo", "GravApplyCrew", "PostUpdate", "LogAdd", "AccrueTowGroupLoad", "set_Gravity" }) Hook(h, typeof(Ship), s, "Skip");
        Hook(h, typeof(Ship), "get_Mass", "Mass");
        Hook(h, typeof(Ship), "get_Reactor", "None");
        Hook(h, typeof(Ship), "IsStation", "No");
        Hook(h, typeof(Ship), "GetReactorGPMValue", "Ship0");
        Hook(h, typeof(DockGroup), "CalculateAverageLiftDrag", "Skip");
        CrewSim.bPoolShipUpdates = true;

        Console.WriteLine("Play and skip end in the same place");
        const string far = "0 90 0 1;1 120 0 1;2 1800 0 1;0 -200 0 1;1 60 3 0.5;2 600 0 1;1 45 1 1";
        Same("seven steps in an hour, 2000 km up", far, 3600, 2000, false, 0.0, 500, 0.5);
        Same("the same with 0.1 rad/s of spin to stop first", far, 3600, 2000, false, 0.1, 500, 0.5);
        Same("the same with a ship docked alongside", far, 3600, 2000, true, 0.0, 500, 0.5);
        Same("a skip that ends in the middle of a burn", "2 1200 0 1;1 4800 0 0.2", 3600, 2000, false, 0.0, 500, 0.5, false);
        Same("a plan over early, the rest of six hours coasting", "0 30 0 1;1 30 0 1", 21600, 20000, false, 0.0, 2000, 0.5);

        Console.WriteLine("Skip, then play on");
        {
            World w = new World("2 1200 0 1;1 4800 0 0.2", 2000, false, 0.0);
            w.Tick(3600);
            for (int i = 0; i < 72000 && !w.Flight.Run.Done; i++) w.Tick(Frame);
            World x = new World("2 1200 0 1;1 4800 0 0.2", 2000, false, 0.0);
            for (int i = 0; i < 144000 && !x.Flight.Run.Done; i++) x.Tick(Frame);
            Check("a burn begun in a skip finishes on time in play", w.Flight.Run.Done && x.Flight.Run.Done && Off(w.State(), x.State(), 0) < 1000, Off(w.State(), x.State(), 0).ToString("0") + " m apart");
        }

        Console.WriteLine("The last tick of a burn counts, and then the thrust is off");
        foreach (double by in new[] { Frame, 10.0, 600.0 })
        {
            World w = new World("1 10 0 1", 2000, false, 0.0);
            for (double t = 0; t < 10; t += by) w.Tick(by);
            double[] burnt = w.State();
            w.Tick(Frame);
            World c = new World("2 10 0 1", 2000, false, 0.0);
            for (double t = 0; t < 10; t += by) c.Tick(by);
            double dv = Off(burnt, c.State(), 2);
            Check("10 s at 0.5 m/s2 is 5 m/s, flown " + by + " s at a time", (by > 10 || Math.Abs(dv - 5) < 0.02) && w.Ship.objSS.vAccRCS == Vector2.zero && Flights.On(w.Ship) == null, dv.ToString("0.000") + " m/s");
        }

        Console.WriteLine("Looking ahead");
        {
            World w = new World(far, 2000, false, 0.0);
            double[] before = w.State();
            double e = StarSystem.fEpoch;
            BodyOrbit hit;
            Forecasts(h);
            double t = Skips.Look(w.Sys, w.Flight, 21600, out hit);
            Check("a plan that stays clear is clear", t < 0 && hit == null, t.ToString());
            Check("  and looking moved nothing", before.SequenceEqual(w.State()) && StarSystem.fEpoch == e && w.Flight.Run.At == -1);

            Console.WriteLine("The path on the map");
            w = new World(far, 2000, false, 0.0);
            before = w.State();
            List<BodyOrbit> all = Skips.Bodies(w.Sys);
            Check("round Earth it is seen from Earth", Skips.Main(w.Sys, all, w.Ship.objSS) == w.Earth);
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            Track path = new Track(new Forecast.Flyer(w.Flight.Run.Copy(), Skips.CraftOf(w.Ship), Skips.Torch(w.Ship), Skips.FieldOf(w.Sys, all, w.Ship, e, null), 0.004, 0.25));
            int stretches = 0;
            while (!path.Finished) { path.Step(double.MaxValue); stretches++; }
            while (path.Reach < 3600) { path.Step(3600); stretches++; }
            double took = clock.Elapsed.TotalMilliseconds;
            foreach (BodyOrbit b in all) b.UpdateTime(e);
            Check("working it out moved nothing", before.SequenceEqual(w.State()) && StarSystem.fEpoch == e && w.Flight.Run.At == -1);
            double worst = 0, bend = 0;
            for (int i = 1; i <= 3600 * 16; i++)
            {
                w.Tick(Frame);
                if (i % (16 * 60) != 0) continue;
                Track.Point p;
                if (!path.At(i * Frame, out p)) { worst = 1e9; break; }
                worst = Math.Max(worst, Math.Sqrt(Math.Pow(p.X - w.Ship.objSS.vPosx, 2) + Math.Pow(p.Y - w.Ship.objSS.vPosy, 2)) / Metre);
                bend = Math.Max(bend, Math.Abs(Math.IEEERemainder(p.Theta - w.Ship.objSS.fRot, 2 * Math.PI)));
            }
            Check("flown in play, the ship keeps to the path", worst < 500 && bend < 0.05, worst.ToString("0") + " m off at most in an hour, " + path.Points.Count + " points, " + stretches + " stretches, " + took.ToString("0") + " ms");

            w = new World("0 180 0 1;1 2000 0 1", 2000, false, 0.0);
            t = Skips.Look(w.Sys, w.Flight, 21600, out hit);
            Check("a braking burn is seen to end in Earth", t > 0 && hit == w.Earth, t.ToString("0") + " s");
            double when = t;
            w.Tick(21600);
            double r = w.Ship.objSS.GetDistance(w.Earth.dXReal, w.Earth.dYReal) / Metre / 1000;
            Check("flown anyway, it stops at the surface and the plan ends", w.Flight.Run.Fault != null && r < 6372 && r > 6000, r.ToString("0") + " km from the centre");
        }
        Later(h);
        Console.WriteLine(bad == 0 ? ran + " checks, all good" : bad + " of " + ran + " FAILED");
        return bad == 0 ? 0 : 1;
    }

    private static CondOwner console;
    private static bool Console_(ref CondOwner __result) { __result = console; return false; }

    private static double Apart(MapThen.Place p, ShipSitu s) { return Math.Sqrt(Math.Pow(p.X - s.vPosx, 2) + Math.Pow(p.Y - s.vPosy, 2)) / Metre; }

    private static object[] All(ShipSitu s)
    {
        return typeof(ShipSitu).GetFields(Any).Where(f => !f.IsStatic).Select(f => f.GetValue(s)).ToArray();
    }

    /// <summary>The map at a later time: where it puts each ship, against where the game takes it, and that the drawing leaves no trace.</summary>
    private static void Later(Harmony h)
    {
        Console.WriteLine("Where the map puts ships at a later time");
        foreach (double height in new[] { 400.0, 2000.0, 20000.0 })
        {
            World w = new World("", height, false, 0.0);
            double from = StarSystem.fEpoch;
            double[] ask = { 600, 3600, 6 * 3600 };
            MapThen.Place[] said = ask.Select(t => MapThen.Later(w.Ship, from + t)).ToArray();
            Vector2 pull = w.Ship.objSS.vAccEx;
            w.Ship.objSS.vAccEx = w.Sys.GetGravAccel(w.Earth, w.Ship.objSS);         // as the game keeps it in play
            Point game = w.Ship.objSS.GetPredictedPosition(600);
            w.Ship.objSS.vAccEx = pull;
            MapThen.Quiet();
            Check("asking moved nothing", StarSystem.fEpoch == from && w.Earth.dTimeCalcLast == from);
            string saw = "";
            double worst = 0;
            for (int i = 1; i <= ask[ask.Length - 1] / Frame; i++)
            {
                w.Tick(Frame);
                int n = Array.IndexOf(ask, i * Frame);
                if (n < 0) continue;
                double off = Apart(said[n], w.Ship.objSS), theirs = Math.Sqrt(Math.Pow(game.X - w.Ship.objSS.vPosx, 2) + Math.Pow(game.Y - w.Ship.objSS.vPosy, 2)) / Metre;
                worst = Math.Max(worst, off / ask[n]);
                saw += (n == 0 ? "the game's own guess is " + (theirs / 1000).ToString("0") + " km out in 10 minutes; ours " : ", ") + (off / 1000).ToString("0.00") + " km in " + ask[n] / 60 + " min";
            }
            Check("coasting " + height + " km up", worst < 1.0, saw);
        }
        {
            World w = new World("", 2000, true, 0.0);
            // On a rail that turns with it, as a ship fixed beside a planet is.
            World x = new World("", 2000, false, 0.0);
            x.Ship.objSS.LockToBO(x.Earth);
            x.Ship.objSS.fOrbitW = 1e-4;
            x.Ship.objSS.fOrbitTimeLast = StarSystem.fEpoch;
            MapThen.Place p = MapThen.Later(x.Ship, StarSystem.fEpoch + 3600);
            StarSystem.fEpoch += 3600;
            x.Ship.objSS.UpdateTime(StarSystem.fEpoch, true);
            Check("one on a rail is where the rail takes it", Apart(p, x.Ship.objSS) < 1 && Math.Abs(Math.IEEERemainder(p.Theta - x.Ship.objSS.fRot, 2 * Math.PI)) < 1e-3, Apart(p, x.Ship.objSS).ToString("0.000") + " m, " + (p.Theta - x.Ship.objSS.fRot));
        }

        Console.WriteLine("The map drawn at a later time");
        h.Patch(AccessTools.Method(typeof(GUIOrbitDraw), "COSelfBase"), new HarmonyMethod(typeof(SkipTests).GetMethod("Console_", Any)));
        {
            const string plan = "0 90 0 1;1 120 0 1;2 1500 0 1";
            World w = new World(plan, 2000, false, 0.0);
            Ship them = null;
            {
                // A second ship, 300 km further round, and a third on a rail.
                MethodInfo make = typeof(World).GetMethod("Make", Any);
                double r = (6371 + 2300) * 1000 * Metre;
                them = (Ship)make.Invoke(w, new object[] { "H-FREE", r, Math.Sqrt(2E-44f * w.Earth.fMass / r), 0.0 });
            }
            Ship rail = (Ship)typeof(World).GetMethod("Make", Any).Invoke(w, new object[] { "H-RAIL", 0.0002, 0.0, 0.0 });
            rail.objSS.LockToBO(w.Earth);
            rail.objSS.fOrbitW = 1e-5;
            console = Blank<CondOwner>();
            typeof(UnityEngine.Object).GetField("m_CachedPtr", Any).SetValue(console, new IntPtr(1));
            console.ship = w.Ship;
            GUIOrbitDraw gui = Blank<GUIOrbitDraw>();
            typeof(UnityEngine.Object).GetField("m_CachedPtr", Any).SetValue(gui, new IntPtr(2));
            List<ShipDraw> draws = new List<ShipDraw>();
            foreach (Ship s in new[] { w.Ship, them, rail }) draws.Add(new ShipDraw(s) { SignalVisibility = s == them ? Ostranauts.Ships.Sensors.SignalVisibility.Partial : Ostranauts.Ships.Sensors.SignalVisibility.Visible });
            typeof(GUIOrbitDraw).GetField("aShipDraws", Any).SetValue(gui, draws);
            typeof(GUIOrbitDraw).GetField("aStellarObjectGroups", Any).SetValue(gui, new Dictionary<string, StellarObjectGroup>());

            // The path as MapPath would have it, worked out to the end of the plan and no further.
            double from = StarSystem.fEpoch;
            List<BodyOrbit> all = Skips.Bodies(w.Sys);
            Track path = new Track(new Forecast.Flyer(w.Flight.Run.Copy(), Skips.CraftOf(w.Ship), Skips.Torch(w.Ship), Skips.FieldOf(w.Sys, all, w.Ship, from, null), 0.004, 0.25));
            while (!path.Finished) path.Step(double.MaxValue);
            foreach (BodyOrbit b in all) b.UpdateTime(from);
            Type sheet = typeof(MapPath).GetNestedType("Sheet", Any);
            object one = Activator.CreateInstance(sheet, true);
            foreach (KeyValuePair<string, object> f in new Dictionary<string, object> { { "Ship", w.Ship }, { "Track", path }, { "Start", from }, { "Body", w.Earth }, { "Plan", plan } }) sheet.GetField(f.Key, Any).SetValue(one, f.Value);
            typeof(MapPath).GetField("shown", Any).SetValue(null, one);

            const double ahead = 3600;
            NavPOI poi = Blank<NavPOI>();
            poi.SensorOffset = new Point(0, 0);
            typeof(NavPOI).GetField("_ship", Any).SetValue(poi, them);
            gui.follow = poi;
            double sx, sy;
            gui.fTimeFuture = 1f;
            MapThen.Time(gui);
            Check("at the present the map is the game's own", !MapThen.On(gui) && !MapThen.Failed);
            gui.fTimeFuture = (float)ahead;
            MapThen.Time(gui);
            Check("with time ahead it is ours", MapThen.On(gui) && Math.Abs((double)typeof(GUIOrbitDraw).GetField("dEpoch", Any).GetValue(gui) - from - ahead) < 1e-3);
            poi.GetSXY(out sx, out sy);
            MapThen.Place place = MapThen.Later(them, from + ahead);
            Check("what it follows is asked for at that time", Math.Abs(sx - place.X) + Math.Abs(sy - place.Y) < 1e-12, ((Math.Abs(sx - place.X) + Math.Abs(sy - place.Y)) / Metre).ToString("0.000") + " m");
            MapThen.Quiet();
            poi.GetSXY(out sx, out sy);
            Check("and by anyone else, now", sx == them.objSS.vPosx && sy == them.objSS.vPosy);

            Ship[] ships = { w.Ship, them, rail };
            FieldInfo guess = typeof(ShipDraw).GetField("_posTimeStamp", Any);
            guess.SetValue(draws[1], from + 3);
            object[][] was = ships.Select(s => All(s.objSS)).ToArray();
            double[] earth = { w.Earth.dXReal, w.Earth.dYReal, w.Earth.dVelX, w.Earth.dVelY, w.Earth.dTimeCalcLast };
            MapThen.Set(gui);
            double clock = StarSystem.fEpoch;
            double[][] drawn = ships.Select(s => new[] { s.objSS.vPosx, s.objSS.vPosy }).ToArray();
            foreach (Ship s in ships) s.objSS.TimeAdvance(0.0, true);           // as the map does to each before it draws it
            bool still = ships.Select((s, i) => s.objSS.vPosx == drawn[i][0] && s.objSS.vPosy == drawn[i][1]).All(b => b);
            w.Earth.UpdateTime(StarSystem.fEpoch);
            MapThen.Restore();
            Check("the clock is set for the drawing", Math.Abs(clock - from - ahead) < 1e-3 && StarSystem.fEpoch == from);
            Check("the game's own touch before it draws a ship does not move it", still);
            string left = "";
            for (int i = 0; i < ships.Length; i++)
            {
                object[] a = was[i], b = All(ships[i].objSS);
                for (int k = 0; k < a.Length; k++) if (!Equals(a[k], b[k])) left += ships[i].strRegID + " " + typeof(ShipSitu).GetFields(Any).Where(f => !f.IsStatic).ElementAt(k).Name + " ";
            }
            Check("and not a figure on any ship is different after", left == "", left);
            Check("nor on the bodies, nor the faint contact's guess", w.Earth.dXReal == earth[0] && w.Earth.dYReal == earth[1] && Math.Abs(w.Earth.dVelX - earth[2]) < 1e-15 && w.Earth.dTimeCalcLast == earth[4] && (double)guess.GetValue(draws[1]) == from + 3);

            for (int i = 1; i <= ahead / Frame; i++) w.Tick(Frame);
            string[] who = { "this ship, by its plan and then coasting", "a free ship", "one on a rail" };
            for (int i = 0; i < ships.Length; i++)
            {
                double off = Math.Sqrt(Math.Pow(drawn[i][0] - ships[i].objSS.vPosx, 2) + Math.Pow(drawn[i][1] - ships[i].objSS.vPosy, 2)) / Metre;
                Check("an hour later, " + who[i] + " is where the map drew it", off < 3000, (off / 1000).ToString("0.00") + " km off");
            }
            MapThen.Close();
        }
    }

    // The look ahead asks the ship for its thrust.
    private static void Forecasts(Harmony h)
    {
        h.Patch(AccessTools.PropertyGetter(typeof(Ship), "RCSAccelMax"), new HarmonyMethod(typeof(SkipTests).GetMethod("Thrust", Any)));
        h.Patch(AccessTools.PropertyGetter(typeof(Ship), "RCSCount"), new HarmonyMethod(typeof(SkipTests).GetMethod("Count", Any)));
    }
    private static bool Thrust(ref double __result) { __result = push; return false; }
    private static bool Count(ref float __result) { __result = 4f; return false; }

    private static void Setting(Type plugin, string name, bool on)
    {
        FieldInfo f = plugin.GetField(name, Any);
        if (f == null) throw new Exception("Ad Aspera has no setting " + name);
        object e = FormatterServices.GetUninitializedObject(f.FieldType);
        f.FieldType.GetField("_typedValue", Any).SetValue(e, on);
        f.SetValue(null, e);
    }

    private static void Read<T>(string root, string kind, Dictionary<string, T> into)
    {
        foreach (string f in Directory.GetFiles(Path.Combine(root, kind), "*.json", SearchOption.AllDirectories)) DataHandler.JsonToData(f, into);
    }

    private static void Module(string data)
    {
        DataHandler.dictCOs = new Dictionary<string, JsonCondOwner>();
        DataHandler.dictItemDefs = new Dictionary<string, JsonItemDef>();
        DataHandler.dictLoot = new Dictionary<string, Loot>();
        DataHandler.dictCOOverlays = new Dictionary<string, JsonCOOverlay>();
        DataHandler.dictGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
        DataHandler.dictDataCOs = new Dictionary<string, Ostranauts.Trading.DataCO>();
        Dictionary<string, JsonGUIPropMap> maps = new Dictionary<string, JsonGUIPropMap>();
        Read(data, "condowners", DataHandler.dictCOs);
        Read(data, "items", DataHandler.dictItemDefs);
        Read(data, "loot", DataHandler.dictLoot);
        Read(data, "cooverlays", DataHandler.dictCOOverlays);
        Read(data, "guipropmaps", maps);
        foreach (KeyValuePair<string, JsonGUIPropMap> m in maps) DataHandler.dictGUIPropMaps[m.Key] = DataHandler.ConvertStringArrayToDict(m.Value.dictGUIPropMap);
        string stockWas = string.Join(",", DataHandler.dictCOOverlays["ItmNavModCoursePlot"].mapModeSwitches);
        int kiosks = DataHandler.dictLoot.Values.Count(l => l.strName.StartsWith("ItmSupplyKiosk") && (l.aCOs ?? new string[0]).Concat(l.aLoots ?? new string[0]).Any(s => s.StartsWith("ItmNavModCoursePlot=")));
        int sold;
        string why = Chip.Make(out sold);
        Check("it is made", why == null, why ?? "");
        Check("every kiosk that stocks Course Plot may stock it, and Polaris's own counter", sold == kiosks + 1 && sold > 10 && DataHandler.dictLoot["ItmTraderSanDiegoPolarisInv"].aLoots.Contains(Chip.Item + "=0.5x1"), sold + " of " + kiosks + " and one");
        JsonCOOverlay c = DataHandler.dictCOOverlays[Chip.Item], d = DataHandler.dictCOOverlays[Chip.Item + "Dmg"];
        Check("its damaged form and its board name it, not Course Plot", !(string.Join(",", c.mapModeSwitches) + string.Join(",", d.mapModeSwitches)).Contains("CoursePlot") && c.GetModeSwitch("ItmNavModMobo") == Chip.Item && c.GetModeSwitch("ItmNavModMoboDmg") == Chip.Item + "Dmg");
        Check("Course Plot itself is unchanged", string.Join(",", DataHandler.dictCOOverlays["ItmNavModCoursePlot"].mapModeSwitches) == stockWas && DataHandler.dictGUIPropMaps["NavModCoursePlot"]["strGUIPrefab"] == "NavModCoursePlot");
        Check("its panel goes where Course Plot's would", DataHandler.dictGUIPropMaps[Chip.Panel]["strGUIPrefab"] == Chip.Panel && DataHandler.dictGUIPropMaps[Chip.Panel]["strDefaultPos"] == DataHandler.dictGUIPropMaps["NavModCoursePlot"]["strDefaultPos"]);
        Check("it has a price", DataHandler.dictLoot[c.strCondLoot].aCOs[0] == "StatBasePrice=1.0x340");
        Check("the traders' register has it", DataHandler.dictDataCOs.ContainsKey(Chip.Item) && !DataHandler.dictDataCOs.ContainsKey("ItmNavModMobo"));
        Func<int> count = () => DataHandler.dictLoot["ItmSupplyKioskInv"].aCOs.Length + DataHandler.dictLoot["ItmSupplyKioskInv"].aLoots.Length;
        int lines = count();
        Chip.Make(out sold);
        Check("made twice, sold once", count() == lines);
    }
}
