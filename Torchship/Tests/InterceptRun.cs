// Courses to ships flying free, plotted and flown outside the game. The sky is made from the game's own star system file; the plot is
// the game's own, from the button on the console down (NavModCoursePlot.PlanTrip and FlyToPath), with Torchship's drive, course round
// bodies and moving target fitted by the real Harmony; both ships are then flown by the game's own StarSystem.UpdateShip with Ad
// Aspera's orbit work. Stood in for: the ship's weight, tanks and reactor as fitted (the author's J-SLA at each of the plots replayed),
// the console's sliders, and what a ship's step does besides moving it. The figures printed are where the ship is when its course ends,
// measured from where the target really is by then. Run by tools/torchship-tests.sh.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using BepInEx.Logging;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using Ostranauts.ShipGUIs.Utilities;
using Ostranauts.Ships.AIPilots;
using Ostranauts.Ships.Commands;
using SolarSystem;
using Torchship;
using UnityEngine;

internal static class InterceptRun
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const double AU = 149597870700.0, Epoch = 65629743656.313858;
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

    // ------------------------------------------------------------- stand-ins

    [DllImport("__Internal")] private static extern void mono_add_internal_call(string name, IntPtr method);
    private delegate int IntFn();
    private delegate float FloatFn();
    private static readonly IntFn Zero = () => 0;
    private static readonly FloatFn Clock = () => 100f;
    private static IntPtr native;
    private static T Alive<T>() { object o = Blank<T>(); typeof(UnityEngine.Object).GetField("m_CachedPtr", Any).SetValue(o, native); return (T)o; }

    private static double mass, limitG, coast, rcs = 6.7e-12, gas;
    private static bool fitted = true, ring, rail;        // ring, rail: the ship has the Valadares ring reactor or the beamline, not the two lasers and two feeders
    private static UnityEngine.UI.Slider limitSlide;
    private static bool posts;                                  // the stations are there
    private static bool opened;                                 // the sliders are the engine's own, not stood in for
    private static bool seat = true, mate;                      // the player, and another crew member, is at the console
    private static bool gone;                                   // the autopilot has let go
    private static int warned;                                  // messages shown at the console
    private static System.Collections.IEnumerator waiting;      // what the console has asked the engine to do later

    private static class Stubs
    {
        internal static bool Skip() { return false; }
        internal static bool No(ref bool __result) { __result = false; return false; }
        internal static bool Yes(ref bool __result) { __result = true; return false; }
        internal static bool Mass(ref double __result) { __result = mass; return false; }
        internal static bool Limit(ref double __result) { __result = limitG; return false; }
        internal static bool Slide(UnityEngine.UI.Slider __instance, ref float __result) { if (opened) return true; __result = ReferenceEquals(__instance, limitSlide) ? 0.5f : (float)coast; return false; }
        internal static bool Jets(ref double __result) { __result = rcs; return false; }
        internal static bool Gas(ref double __result) { __result = gas; return false; }
        internal static bool Use(float fMassNeeded, ref float __result) { gas -= fMassNeeded; __result = fMassNeeded; return false; }
        /// <summary>The engine's Slider.Set without its drawing: kept within the ends, and told of only if it changed.</summary>
        internal static bool Put(UnityEngine.UI.Slider __instance, float input, bool sendCallback, ref float ___m_Value)
        {
            float v = Mathf.Clamp(input, __instance.minValue, __instance.maxValue);
            if (v == ___m_Value) return false;
            ___m_Value = v;
            if (sendCallback) __instance.onValueChanged.Invoke(v);
            return false;
        }
        internal static bool Post(Ship __instance, ref bool __result) { __result = posts && __instance.objSS.bIsBO; return false; }
        internal static bool Built(string strRegID, BodyOrbit bo, Ship.TypeClassification classification, ref Ship __result)
        {
            Ship s = Make(strRegID, new Spot());
            s.Classification = classification;
            s.objSS.bIsBO = true; s.objSS.strBOPORShip = bo.strName;
            __result = s;
            return false;
        }
        /// <summary>Last, and heeding what was made of it before: the mod answers this too.</summary>
        internal static bool Seat(ref bool __result, bool __runOriginal) { if (__runOriginal) __result = seat; return false; }
        internal static bool Mate(ref bool __result) { __result = mate; return false; }
        internal static bool Gone() { gone = true; return false; }
        internal static bool Warned() { warned++; return false; }
        internal static bool Later(System.Collections.IEnumerator routine) { waiting = routine; return false; }
        internal static bool Unfitted(ref bool __result) { __result = false; return fitted; }
    }
    private static void Stub(Harmony h, Type t, string name, string with, Type[] args = null)
    {
        int n = 0;
        foreach (MethodInfo m in t.GetMethods(Any | BindingFlags.DeclaredOnly).Where(m => m.Name == name && (args == null || m.GetParameters().Select(p => p.ParameterType).SequenceEqual(args)))) { h.Patch(m, new HarmonyMethod(typeof(Stubs).GetMethod(with, Any)) { priority = Priority.First }); n++; }
        if (n == 0) throw new Exception("no such routine: " + t.Name + "." + name);
    }

    // ------------------------------------------------------------- the sky

    private static StarSystem sky;
    private static JsonSpawnStation[] stations;
    private static void Sky(string data)
    {
        Dictionary<string, JsonStarSystemSave> all = new Dictionary<string, JsonStarSystemSave>();
        foreach (string f in Directory.GetFiles(Path.Combine(data, "star_systems"), "*.json", SearchOption.AllDirectories)) DataHandler.JsonToData(f, all);
        sky = Blank<StarSystem>();
        foreach (string f in new[] { "aBOs", "dictBOHierarchy", "dictShips", "_dockingGroups", "_updatedGroups" }) Set(sky, f, Activator.CreateInstance(typeof(StarSystem).GetField(f, Any).FieldType));
        Set(sky, "fGravAccelConstant", 2E-44f);
        MethodInfo spawn = typeof(StarSystem).GetMethod("SpawnBO", Any);
        foreach (JsonSpawnBodyOrbit b in all["NewGame"].aSpawnBodies) spawn.Invoke(sky, new object[] { b });
        foreach (BodyOrbit b in sky.aBOs.Values) if (b.boParent == null) Set(sky, "boStar", b);
        CrewSim.system = sky;
        stations = all["NewGame"].aSpawnStations;
        At(Epoch);
    }

    private static void At(double t)
    {
        StarSystem.fEpoch = t;
        foreach (BodyOrbit b in sky.aBOs.Values) b.UpdateTime(t);
    }

    private static readonly MethodInfo One = typeof(StarSystem).GetMethod("UpdateShip", Any), Groups = typeof(StarSystem).GetMethod("UpdateDockingGroups", Any);

    /// <summary>StarSystem.Update, the parts that move things.</summary>
    private static void Move(double dt)
    {
        AdAspera.OrbitFrame.Open();
        At(StarSystem.fEpoch + dt);
        List<Ship> docking = (List<Ship>)typeof(StarSystem).GetField("_dockingGroups", Any).GetValue(sky);
        docking.Clear();
        foreach (Ship s in sky.dictShips.Values) { One.Invoke(sky, new object[] { dt, s }); if (s.HasDockGroup) docking.Add(s); }
        if (docking.Count > 0) Groups.Invoke(sky, new object[] { dt });
        AdAspera.OrbitFrame.Close();
    }

    // ------------------------------------------------------------- the ships and the console

    private struct Spot { public double X, Y, Vx, Vy; }        // metres, m/s, the game's frame
    private static Spot By(string body, double km1, double km2, double kms1, double kms2) { BodyOrbit b = sky.aBOs[body]; return new Spot { X = b.dXReal * AU + km1 * 1e3, Y = b.dYReal * AU + km2 * 1e3, Vx = b.dVelX * AU + kms1 * 1e3, Vy = b.dVelY * AU + kms2 * 1e3 }; }
    private static Spot Round(string body, double km, double angle, double share = 1.0)
    {
        BodyOrbit b = sky.aBOs[body];
        Spot s = By(body, km * Math.Cos(angle), km * Math.Sin(angle), 0, 0);
        ShipSitu at = new ShipSitu(false) { vPosx = s.X / AU, vPosy = s.Y / AU };
        double v = Math.Sqrt(sky.GetGravAccel(b, at).magnitude * AU * km * 1e3) * share / 1e3;       // of the speed that would keep it there
        return By(body, km * Math.Cos(angle), km * Math.Sin(angle), -v * Math.Sin(angle), v * Math.Cos(angle));
    }

    private static Ship Make(string id, Spot s)
    {
        Ship ship = Blank<Ship>();
        ship.strRegID = id;
        ship.aWPs = new List<WaypointShip>(); ship.aNavs = new List<CondOwner>();
        Set(ship, "aDocked", new Dictionary<string, Ship>());
        Set(ship, "nLoadState", Ship.Loaded.Full); Set(ship, "nCols", 40); Set(ship, "nRows", 20); Set(ship, "fFuelEfficiencyMod", 1.0); Set(ship, "fRCSCount", 4f);
        ShipSitu at = new ShipSitu { vPosx = s.X / AU, vPosy = s.Y / AU, vVelX = s.Vx / AU, vVelY = s.Vy / AU };
        at.SetSize(13);
        Set(ship, "<objSS>k__BackingField", at);
        sky.dictShips[id] = ship;
        return ship;
    }

    private static Ship us, them;
    private static NavModCoursePlot console;
    private static readonly MethodInfo Plan = AccessTools.Method(typeof(NavModCoursePlot), "PlanTrip");

    private static void Scene(double epoch, Func<Spot> mine, Func<Spot> theirs, double tons, double he, double d2o, double g, double share)
    {
        At(epoch);
        sky.dictShips.Clear();
        us = Make("J-SLA", mine());
        them = theirs == null ? null : Make("TARGET", theirs());
        mass = tons * 1000.0; limitG = g; coast = share; gas = 2000.0;
        us.bFusionReactorRunning = true;
        TorchDrive.Forget();
        PlantFit fit = ring ? PlantFit.Ring() : (rail ? PlantFit.Rail(7, 1.0, 6.0) : PlantFit.Stock(2, 2, 6));
        int parts = ring ? 0 : 2;
        TorchHardware hw = TorchHardware.From(parts, 99, parts, 99, ring ? 0 : 6, true, TorchDrive.Cfg).OnPlant(fit, TorchRate.Full, TorchDrive.PlantCfg);
        TorchDrive.Rec rec = new TorchDrive.Rec { Ours = true, CheckedAt = float.PositiveInfinity, FuelAt = float.PositiveInfinity, He = he, D2O = d2o, Plant = fit, Hw = hw, CapPlot = 1.0, CapHand = 1.0 };
        rec.Rated = TorchModel.RatedThrust(hw, TorchDrive.Cfg); rec.HeRate = TorchLedger.He3Rate(hw, TorchDrive.CfgOf(rec)); rec.MassRate = TorchModel.MassRate(hw, TorchDrive.Cfg);
        ((System.Collections.IDictionary)typeof(TorchDrive).GetField("Recs", Any).GetValue(null))[us] = rec;
        CondOwner desk = Alive<CondOwner>();
        desk.ship = us;
        us.aNavs.Add(desk);
        console = Alive<NavModCoursePlot>();
        Set(console, "COSelf", desk); Set(console, "_guiOrbitDraw", Alive<GUIOrbitDraw>());
        console.slidCrsLim = limitSlide = Alive<UnityEngine.UI.Slider>(); Set(console, "slidCrsCoast", Alive<UnityEngine.UI.Slider>());
        if (them != null) GUIOrbitDraw.CrossHairTarget = Point(them);
    }

    private static NavPOI Point(Ship s) { NavPOI p = Blank<NavPOI>(); Set(p, "_ship", s); return p; }

    private static double planMs;
    private static NavData Plotted;
    private static NavData Plot()
    {
        System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
        NavData route = (NavData)Plan.Invoke(console, null);
        planMs = w.Elapsed.TotalMilliseconds;
        return Plotted = route;
    }

    private struct End { public double Km, Ms, Hours, OffKm; public bool None; public override string ToString() { return None ? "no course" : Km.ToString("#,0") + " km off, at " + Ms.ToString("#,0.0") + " m/s, after " + Hours.ToString("0.0") + " h"; } }

    /// <summary>Flies the course and the target together to the course's end. off: where from the target the course should have gone, metres.</summary>
    private static End Fly(NavData route, double step, double offX = 0, double offY = 0)
    {
        if (route == null) return new End { None = true };
        us.objSS.NavData = route;
        double end = route.Destination.ArrivalTime, start = StarSystem.fEpoch;
        while (StarSystem.fEpoch < end) Move(Math.Min(step, end - StarSystem.fEpoch));
        ShipSitu a = us.objSS, b = them.objSS;
        double x = (a.vPosx - b.vPosx) * AU, y = (a.vPosy - b.vPosy) * AU;
        return new End
        {
            Km = Math.Sqrt(x * x + y * y) / 1e3, OffKm = Math.Sqrt((x - offX) * (x - offX) + (y - offY) * (y - offY)) / 1e3,
            Ms = Math.Sqrt((a.vVelX - b.vVelX) * (a.vVelX - b.vVelX) + (a.vVelY - b.vVelY) * (a.vVelY - b.vVelY)) * AU, Hours = (end - start) / 3600.0
        };
    }

    /// <summary>One case as the game plots it and as this mod now does, each flown to its end.</summary>
    private static End Case(string what, Action scene, double step, double stop = 300.0, double within = 9.0)
    {
        fitted = false; scene(); NavData old = Plot(); double was = planMs; End before = Fly(old, step);
        fitted = true; scene(); NavData route = Plot(); double ms = planMs; End after = Fly(route, step);
        Console.WriteLine("  " + what);
        Console.WriteLine("        before: " + before);
        Console.WriteLine("        after:  " + after + "; worked out in " + ms.ToString("0") + " ms, was " + was.ToString("0"));
        Check(what + ": ends at the stopping distance and with the target's velocity", !after.None && Math.Abs(after.Km - stop) <= within && after.Ms < 10.0, after.ToString());
        return after;
    }

    // ------------------------------------------------------------- the cases

    private static void Recorded()
    {
        Console.WriteLine("The author's own plots, from the trace of 28 December");
        object[][] plots =
        {
            new object[] { "the first, 8.6 hours", 65629743656.313858, 78485541762.533, -74888781690.458527, 19573.53, 64840.14, -2144293.0, 198688.0, 118.88, 10241.2, 44086.6, 3.0, 0.7038628 },
            new object[] { "the second", 65629772866.535942, 77055835745.736572, -74040158659.744629, 8994.38, 26035.69, -2186732.0, 204007.0, 113.8, 9060.0, 40150.0, 3.0, 0.7038628 },
            new object[] { "the third", 65629773962.117058, 77069744606.5076, -74011749164.4421, 19030.18, 25751.76, -2188325.0, 204210.0, 113.6, 9010.0, 39980.0, 1.117027, 1.0 },
            new object[] { "the last", 65629774286.185188, 77076259794.650742, -74003413283.484161, 20437.41, 25714.44, -2188796.0, 204270.0, 113.5, 9002.9, 39958.7, 1.117027, 1.0 },
        };
        foreach (object[] p in plots)
        {
            Func<int, double> n = i => (double)p[i];
            Case((string)p[0], () => Scene(n(1), () => new Spot { X = n(2), Y = n(3), Vx = n(4), Vy = n(5) }, () => By("Venus", n(6), n(7), -1.453, 0.184), n(8), n(9), n(10), n(11), n(12)), 5.0);
        }
    }

    private static void Others()
    {
        Console.WriteLine("Other targets");
        Action<string, double, Func<Spot>, Func<Spot>, double, double, double> go = (what, step, mine, theirs, g, share, tons) => Case(what, () => Scene(Epoch, mine, theirs, tons, 10000, 42000, g, share), step);
        go("3.8 days away, in a high orbit of Mars", 5.0, () => By("Mars", -1.35e8, 9.0e7, 3, -2), () => Round("Mars", 60000, 1.0), 1.0, 0.85, 119);
        go("3.8 days away, low round Mars", 5.0, () => By("Mars", -1.35e8, 9.0e7, 3, -2), () => Round("Mars", 4200, 1.0), 1.0, 0.85, 119);
        go("low round Mars, 5 million km away", 5.0, () => By("Mars", -4.0e6, 3.0e6, 3, -2), () => Round("Mars", 4200, 2.0), 1.0, 0.8, 119);
        go("low round Venus, from round Venus", 1.0, () => Round("Venus", 90000, 4.0), () => Round("Venus", 7000, 2.0), 0.5, 0.8, 119);
        go("on an eccentric orbit of Venus, from round Venus", 1.0, () => Round("Venus", 90000, 4.0), () => Round("Venus", 30000, 2.0, 0.65), 0.5, 0.8, 119);
        go("passing Venus closely on the way", 2.0, () => By("Venus", 4.0e6, 2.0e6, 2, 3), () => By("Venus", -150000, 14000, 9.0, 0), 1.0, 0.8, 119);
        go("in deep space, nearest to the sun", 5.0, () => By("Sol", 0.9 * AU / 1e3, 0.95 * AU / 1e3, -15, 14), () => By("Sol", 0.88 * AU / 1e3, 0.99 * AU / 1e3, -17, 15), 0.7, 0.8, 119);
    }

    /// <summary>A target flying a course of its own, plotted for it by the game's own planner and flown by the game, as a computer pilot's is.</summary>
    private static void OnCourse()
    {
        Console.WriteLine("A target on a course of its own");
        foreach (bool ends in new[] { true, false })
        {
            // Its course is ours to lay here; what matters is that the game flies it along it. Its end is on Venus's high ground or far off.
            Action scene = () =>
            {
                Scene(Epoch, () => By("Venus", 700000, -200000, 1, 1), () => By("Venus", -900000, 300000, 2, -1), 119, 10000, 42000, 1.0, 0.8);
                Ship mine = us, other = them;
                double far = ends ? 1 : 12;
                Lay(other, By("Venus", -900000 + 250000 * far, 300000 - 60000 * far, 0, 0), ends ? 9000 : 90000);
                us = mine; them = other;
            };
            End e = Case(ends ? "its course ends while ours is under way: it then falls" : "still on its course when ours ends", scene, 2.0);
        }
    }

    /// <summary>Gives a ship a course to a spot by a time: the waypoints of a smooth push there, as the game keeps them.</summary>
    private static void Lay(Ship ship, Spot to, double seconds)
    {
        NavData d = new NavData(ship);
        ShipSitu a = ship.objSS;
        double bvx = sky.aBOs["Venus"].dVelX, bvy = sky.aBOs["Venus"].dVelY, dx = to.X / AU - a.vPosx, dy = to.Y / AU - a.vPosy;
        for (int i = 0; i <= 60; i++)
        {
            double u = i / 60.0, s = u * u * (3 - 2 * u), v = 6 * u * (1 - u) / seconds, k = u * (1 - u) * (1 - u) * seconds, kv = (1 - u) * (1 - 3 * u);
            ShipSitu p = new ShipSitu(false)
            {
                vPosx = a.vPosx + dx * s + a.vVelX * k + bvx * seconds * s, vPosy = a.vPosy + dy * s + a.vVelY * k + bvy * seconds * s,
                vVelX = (dx + bvx * seconds) * v + a.vVelX * kv, vVelY = (dy + bvy * seconds) * v + a.vVelY * kv
            };
            d.AddNavDataPoint(new NavDataPoint(StarSystem.fEpoch + u * seconds, p));
        }
        a.NavData = d;
    }

    /// <summary>The ring's lever goes on past its economical mark, where thrust rises more slowly than the fuel it takes.</summary>
    private static void Ringed()
    {
        Console.WriteLine("A ship with the Valadares ring reactor (167 t dry, 180 t wet)");
        ring = true;
        foreach (double g in new[] { 1.0, 3.0 })
        {
            string how = g == 1.0 ? "below the economical mark, at 1 g" : "past the economical mark, at the 2 g of its torch safety";
            Case("the author's first target, " + how, () => Scene(Epoch, () => By("Venus", -4405, 94349, -3, 40), () => By("Venus", -2144293, 198688, -1.453, 0.184), 180, 7990, 4990, g, 0.7), 5.0);
            Case("low round Mars, 5 million km away, " + how, () => Scene(Epoch, () => By("Mars", -4.0e6, 3.0e6, 3, -2), () => Round("Mars", 4200, 2.0), 180, 7990, 4990, g, 0.8), 5.0);
            // The fuel, worked out again from the waypoints alone: what pushes this weight this hard, at that setting's own exhaust speed.
            List<NavDataPoint> p = Plotted.GetNavDataPoints();
            double kg = 180000.0, he = 0.0, most = 0.0, billed = (p[0].TorchFuelLevel - p[p.Count - 1].TorchFuelLevel) * TorchDrive.ForShip(us).HeRate;
            for (int i = 1; i < p.Count; i++)
            {
                double dt = p[i].ArrivalTime - p[i - 1].ArrivalTime, dvx = (p[i].VelX - p[i - 1].VelX) * AU, dvy = (p[i].VelY - p[i - 1].VelY) * AU, force = Math.Sqrt(dvx * dvx + dvy * dvy) / dt * kg / 1e6;
                if (force < 0.1) continue;
                double lever = RingModel.LeverFor(force), used = RingModel.Setting(lever, false).He3 / 3600.0 * dt;
                most = Math.Max(most, lever); he += used; kg -= used * RingModel.FuelPerHe3;
            }
            Check("  its lever at most at " + most.ToString("0.00") + ", its helium-3 as billed", (g == 1.0 ? most < 1.0 : most > 1.5) && Math.Abs(he - billed) < 0.01 * billed, he.ToString("0") + " kg, billed " + billed.ToString("0"));
        }
        ring = false;
    }

    private static void Railed()
    {
        Console.WriteLine("A ship with the Great Gong, the beamline (100 t dry, 120 t wet)");
        rail = true;
        Case("the author's first target, by beamline", () => Scene(Epoch, () => By("Venus", -4405, 94349, -3, 40), () => By("Venus", -2144293, 198688, -1.453, 0.184), 120, 6000, 14000, 8.0, 0.7), 5.0);
        Case("low round Mars, 5 million km away, by beamline", () => Scene(Epoch, () => By("Mars", -4.0e6, 3.0e6, 3, -2), () => Round("Mars", 4200, 2.0), 120, 6000, 14000, 8.0, 0.8), 5.0);
        rail = false;
    }

    /// <summary>Holds a ship on its orbit as the game does (Ship.LockToOrbit): to an orbit of its own, named after it.</summary>
    private static void Hold(Ship ship, ShipSitu anchor)
    {
        ship.strRegID = "H-" + ship.strRegID;
        BodyOrbit bo = BodyOrbit.CreateOrbitBO(anchor ?? ship.objSS, ship.strRegID, 60000.0);
        if (bo == null) throw new Exception("could not be held on an orbit");
        bo = sky.AddBO(bo, bo.boParent);
        if (anchor != null) anchor.LockToOrbit(bo);
        ship.objSS.LockToOrbit(bo);
    }

    private static void Orbits()
    {
        Console.WriteLine("Ships held on an orbit");
        Action<string, double, Func<Spot>, Func<Spot>, double, double> go = (what, step, mine, theirs, g, share) =>
            Case(what, () => { Scene(Epoch, mine, theirs, 119, 10000, 42000, g, share); Hold(them, null); }, step);
        go("9,000 km from Venus's middle", 5.0, () => By("Venus", -4405, 3.0e6, -3, 4), () => Round("Venus", 9000, 2.0), 1.0, 0.8);
        go("30,000 km from it", 5.0, () => By("Venus", -4405, 3.0e6, -3, 4), () => Round("Venus", 30000, 2.0), 1.0, 0.8);
        go("on a long orbit of Mars, 3.8 days away", 5.0, () => By("Mars", -1.35e8, 9.0e7, 3, -2), () => Round("Mars", 12000, 1.0, 0.85), 1.0, 0.85);
        go("round the Sun", 5.0, () => By("Venus", 9.0e6, 0, 0, 5), () => By("Venus", 2.0e7, 5.0e6, 0.4, -0.3), 1.0, 0.9);
        Case("on the thrusters, 6,000 km away", () => { Scene(Epoch, () => Round("Venus", 60000, 1.0), () => Round("Venus", 60000, 1.1), 119, 10000, 42000, 1.0, 0.8); us.bFusionReactorRunning = false; Hold(them, null); }, 1.0, 1.0, 1.0);
        Case("docked to a ship that is held there", () =>
        {
            Scene(Epoch, () => By("Venus", -4405, 3.0e6, -3, 4), () => Round("Venus", 15000, 2.0), 119, 10000, 42000, 1.0, 0.8);
            Ship with = Make("WITH", Round("Venus", 15000, 2.0));
            DockGroup g = new DockGroup(); g.AddShip(them); g.AddShip(with);
            Hold(with, g.Anchor);
        }, 5.0);
        double x, y, vx, vy;
        Scene(Epoch, () => By("Venus", -4405, 3.0e6, -3, 4), () => Round("Venus", 9000, 2.0), 119, 10000, 42000, 1.0, 0.8);
        them.objSS.LockToBOOrbit(sky.aBOs["Venus"]); them.objSS.bBOLocked = false; them.objSS.bOrbitLocked = true;      // turned round a body as the game turns one, and held as a ship is
        TargetPath path = new TargetPath(them, Epoch);
        for (int i = 0; i < 4000; i++) Move(5.0);
        path.At(StarSystem.fEpoch, out x, out y, out vx, out vy);
        double off = them.objSS.GetDistance(x, y) * AU / 1e3;
        Check("one carried round a body at a steady turn is followed round it", off < 1.0 && TargetPath.Moves(them, "Venus"), off.ToString("0.000") + " km apart after 5.6 h");
    }

    /// <summary>What the time slider draws for the target of the course shown.</summary>
    private static void Slider()
    {
        Console.WriteLine("The time slider");
        Scene(Epoch, () => By("Venus", -4405, 94349, -3, 40), () => By("Venus", -2144293, 198688, -1.453, 0.184), 118.88, 10241, 44086, 3.0, 0.7);
        NavData route = Plot();
        double x, y, end = route.Destination.ArrivalTime, half = 0.5 * (Epoch + end), hx, hy;
        bool told = Intercept.Expected(route, half, out hx, out hy) & Intercept.Expected(route, end, out x, out y);
        double gap = Math.Sqrt(Math.Pow(x - route.Destination.ObjSS.vPosx, 2) + Math.Pow(y - route.Destination.ObjSS.vPosy, 2)) * AU / 1e3;
        Check("the target's ghost and the course's end meet", told && Math.Abs(gap - 300) < 3, gap.ToString("0.0") + " km apart");
        Intercept.Expected(route, end + 7200, out x, out y);
        ShipSitu on = route.GetShipSituAtTime(end, true);
        gap = Math.Sqrt(Math.Pow(x - on.vPosx - on.vVelX * 7200, 2) + Math.Pow(y - on.vPosy - on.vVelY * 7200, 2)) * AU / 1e3;
        Check("  and stay together past it", Math.Abs(gap - 300) < 3, gap.ToString("0.0") + " km apart two hours on");
        Check("  another course's target is left to the game", !Intercept.Expected(new NavData(us), half, out x, out y));
        us.objSS.NavData = route;
        while (StarSystem.fEpoch < half) Move(Math.Min(5.0, half - StarSystem.fEpoch));
        gap = them.objSS.GetDistance(hx, hy) * AU / 1e3;
        Check("half way there the target is where the slider put it", gap < 5, gap.ToString("0.00") + " km apart");
        Check("  still shown", Intercept.Expected(route, end, out x, out y));
        them.objSS.vPosx += 4.0e5 * 1e3 / AU;
        Check("  a target that has gone another way is left to the game", !Intercept.Expected(route, end, out x, out y));
    }

    private static void Jets()
    {
        Console.WriteLine("On the thrusters, the reactor off");
        double stop = 0;
        Action<double> scene = km => { Scene(Epoch, () => Round("Venus", 60000, 1.0), () => { Spot s = Round("Venus", 60000, 1.0); s.X += km * 800; s.Y += km * 600; s.Vx += 40; s.Vy -= 25; return s; }, 119, 10000, 42000, 1.0, 0.8); us.bFusionReactorRunning = false; stop = CollisionManager.GetCollisionDistanceAU(them.objSS, us.objSS) * 2.0 * AU / 1e3; };
        scene(6000);
        Case("6,000 km away, round Venus", () => scene(6000), 1.0, stop, Math.Max(1.0, stop * 0.03));
        Case("500 km away, round Venus", () => scene(500), 1.0, stop, Math.Max(1.0, stop * 0.03));
    }

    private static void Shown()
    {
        Console.WriteLine("Beside the target");
        Action scene = () => Scene(Epoch, () => By("Venus", -4405, 94349, -3, 40), () => By("Venus", -2144293, 198688, -1.453, 0.184), 118.88, 10241, 44086, 3.0, 0.7);
        scene();
        GUIOrbitDraw.CrossHairTarget.fOffsetSX = 5.0e6 / AU; GUIOrbitDraw.CrossHairTarget.fOffsetSY = -2.0e6 / AU;
        End e = Fly(Plot(), 5.0, 5.0e6, -2.0e6);
        Check("the crosshair moved 5,385 km from it: the course goes there, 300 km short", Math.Abs(e.OffKm - 300) < 9 && e.Ms < 10, e.OffKm.ToString("0.0") + " km from there, " + e.Km.ToString("0") + " km from it");
        scene();
        GUIOrbitDraw.CrossHairTarget.SensorOffset = new Ostranauts.Utils.Models.Point(-9.0e7 / AU, 4.0e7 / AU);
        e = Fly(Plot(), 5.0, -9.0e7, 4.0e7);
        Check("a faint contact, drawn 98,000 km from where it is: the course goes to where it is drawn, moving as it moves", Math.Abs(e.OffKm - 300) < 9 && e.Ms < 10, e.OffKm.ToString("0.0") + " km from there");
    }

    private static void Oddly()
    {
        Console.WriteLine("Two docked together, and one about to hit the ground");
        Case("two ships docked together, adrift", () =>
        {
            Scene(Epoch, () => Round("Venus", 90000, 4.0), () => Round("Venus", 30000, 2.0, 0.8), 119, 10000, 42000, 0.5, 0.8);
            Ship with = Make("WITH", Round("Venus", 30000, 2.0, 0.8));
            DockGroup g = new DockGroup(); g.AddShip(them); g.AddShip(with);
        }, 1.0);
        Scene(Epoch, () => Round("Venus", 90000, 4.0), () => By("Venus", 20000, 0, 0, 0), 119, 10000, 42000, 0.5, 0.8);
        Dictionary<string, double> when = sky.aBOs.Values.ToDictionary(b => b.strName, b => b.dTimeCalcLast);
        TargetPath p = new TargetPath(them, Epoch);
        double x, y, vx, vy;
        p.At(Epoch + 1800.0, out x, out y, out vx, out vy);
        Check("working a path out leaves the clock and every body where they were", StarSystem.fEpoch == Epoch && sky.aBOs.Values.All(b => b.dTimeCalcLast == when[b.strName]));
        p.At(Epoch + 40 * 3600.0, out x, out y, out vx, out vy);
        Scene(Epoch, () => Round("Venus", 90000, 4.0), () => Round("Mars", 4200, 2.0), 119, 10000, 42000, 0.5, 0.8);
        TargetPath low = new TargetPath(them, Epoch);
        Check("a course that would be 5 seconds late low round Mars will do, one that would be 20 late is refused, and on the thrusters one 10 late",
            !Intercept.Misses(low, Epoch, 9000, 9005, true) && Intercept.Misses(low, Epoch, 9000, 9020, true) && Intercept.Misses(low, Epoch, 9000, 9010, false) && !Intercept.Misses(low, Epoch, 9000, 9000.05, false));
        BodyOrbit venus = sky.aBOs["Venus"]; venus.UpdateTime(Epoch + 40 * 3600.0);
        double deep = Math.Sqrt((x - venus.dXReal) * (x - venus.dXReal) + (y - venus.dYReal) * (y - venus.dYReal)) / venus.fRadius;
        Check("one falling straight down is taken to stay where it strikes, and to move with the planet", deep > 0.9 && deep <= 1.0 && vx == venus.dVelX, deep.ToString("0.000") + " radii from the middle");
        At(Epoch);
    }

    /// <summary>What the console asked for later, done: half a second's wait and then the plot.</summary>
    private static void HalfASecond() { System.Collections.IEnumerator w = waiting; waiting = null; while (w != null && w.MoveNext()) { } }

    /// <summary>The nav console opened anew: its sliders at the ends they are made with, and the crosshair on the sun until something is picked.</summary>
    private static void Open(string limit, string share, string top)
    {
        console = Alive<NavModCoursePlot>();
        Set(console, "COSelf", us.aNavs[0]); Set(console, "_guiOrbitDraw", Alive<GUIOrbitDraw>());
        Dictionary<string, string> kept = new Dictionary<string, string> { { "fCrsLim", limit }, { "fCrsCoast", share }, { "fCrsLimMax", top } };
        Set(console, "dictPropMap", kept);
        MethodInfo moved = AccessTools.Method(typeof(NavModCoursePlot), "OnDriftSliderChanged");
        NavModCoursePlot plot = console;
        Func<UnityEngine.UI.Slider> slider = () =>
        {
            UnityEngine.UI.Slider s = Alive<UnityEngine.UI.Slider>();
            Set(s, "m_MinValue", 0f); Set(s, "m_MaxValue", 1f); Set(s, "m_Value", 1f);
            s.onValueChanged = new UnityEngine.UI.Slider.SliderEvent();
            s.onValueChanged.AddListener(v => moved.Invoke(plot, new object[] { 0 }));       // as NavModCoursePlot.Awake does
            return s;
        };
        console.slidCrsLim = slider(); Set(console, "slidCrsCoast", slider());
        GUIOrbitDraw.CrossHairTarget = new NavPOI(0.0, 0.0);
        opened = true; warned = 0; waiting = null;
        AccessTools.Method(typeof(NavModCoursePlot), "Init").Invoke(console, null);
        Set(console, "Modstate", Enum.Parse(Field(typeof(NavModBase), "Modstate").FieldType, "Enabled"));
    }

    private static void Opened()
    {
        Console.WriteLine("The console opened during a course");
        MethodInfo hears = AccessTools.Method(typeof(NavModCoursePlot), "OnNavModMessage");
        Action update = () => hears.Invoke(console, new object[] { NavModMessageType.UpdateUI, null });
        UnityEngine.UI.Slider share = null;
        try
        {
            Scene(Epoch, () => Round("Mars", 400000, 4.0), () => Round("Mars", 60000, 1.0), 119, 10000, 42000, 1.0, 0.8);
            NavData route = Plot();
            Check("there is a course to fly", route != null && ReferenceEquals(us.shipScanTarget, them));
            if (route == null) return;
            us.objSS.NavData = route;
            ShipSitu goal = us.shipSituTarget;
            Func<bool> left = () => ReferenceEquals(console.NavPlan, route) && ReferenceEquals(us.objSS.NavData, route) && ReferenceEquals(us.shipScanTarget, them) && ReferenceEquals(us.shipSituTarget, goal);
            Func<string> saw = () => (waiting == null ? "" : "a plot is started; ") + (console.NavPlan == null ? "no plan; " : ReferenceEquals(console.NavPlan, route) ? "" : "another plan; ") + (us.shipScanTarget == null ? "no target ship; " : "") + warned + " messages";
            Action flown = () => { us.shipScanTarget = them; us.shipSituTarget = goal; console.NavPlan = route; warned = 0; };

            Open("0.7", "0.6", "1");
            share = (UnityEngine.UI.Slider)Field(typeof(NavModCoursePlot), "slidCrsCoast").GetValue(console);
            bool none = waiting == null;
            HalfASecond();
            Check("opening it plots nothing: the course flown is the plan shown, the ship keeps its target, and nothing is said", none && left() && warned == 0, saw());
            Check("  the sliders are where they were left", console.slidCrsLim.value == 0.7f && share.value == 0.6f);

            Open("0.7", "0.6", "0.5");
            HalfASecond();
            flown();
            update();
            none = waiting == null;
            HalfASecond();
            Check("nor does the torch safety bringing the limiter down at the first update", none && left() && warned == 0 && console.slidCrsLim.value == 0.5f, saw());

            flown();
            GUIOrbitDraw.CrossHairTarget = Point(them);
            share = (UnityEngine.UI.Slider)Field(typeof(NavModCoursePlot), "slidCrsCoast").GetValue(console);
            share.value = 0.9f;
            none = waiting == null;
            HalfASecond();
            NavData made = console.NavPlan;
            Check("a slider moved by the player plots again, as before", !none && made != null && !ReferenceEquals(made, route) && ReferenceEquals(us.objSS.NavData, route), saw());

            flown();
            GUIOrbitDraw.CrossHairTarget = new NavPOI(0.0, 0.0);
            share.value = 0.8f;
            none = waiting == null;
            HalfASecond();
            Check("  but with nothing in the crosshair it plots nothing: the course flown stays shown, and nothing is said", none && left() && warned == 0, saw());
            console.NavPlan = made;
            GUIOrbitDraw.CrossHairTarget = Point(them);
            ((Dictionary<string, string>)Field(typeof(NavModCoursePlot), "dictPropMap").GetValue(console))["fCrsLimMax"] = "0.3";
            update();
            none = waiting == null;
            HalfASecond();
            Check("  and so does a lower limit on a plan not being flown", !none && console.NavPlan != null && !ReferenceEquals(console.NavPlan, made), saw());
        }
        finally { opened = false; waiting = null; }
    }

    // ------------------------------------------------------------- the autopilot's own legs

    /// <summary>Hands the ship to the game's autopilot, as the console's ENGAGE does.</summary>
    private static AIShip Engage(NavData route)
    {
        us.objSS.NavData = route;
        gone = false;
        AIShip ai = new AIShip("OKLG", AIType.Auto, us);
        ai.AddCommandLoot("FlyToAutoPilot", new[] { "0.0002" });
        return ai;
    }

    /// <summary>Flies on under the autopilot until it lets go. Gives the legs flown after the one begun with.</summary>
    private static List<NavData> FlyOn(AIShip ai, double step, Action<double> meanwhile = null)
    {
        List<NavData> legs = new List<NavData>();
        NavData last = us.objSS.NavData;
        double from = StarSystem.fEpoch;
        while (!gone && legs.Count < 5 && StarSystem.fEpoch - from < 10 * 86400)
        {
            Move(step);
            if (meanwhile != null) meanwhile(StarSystem.fEpoch - from);
            ai.RunAI();
            NavData now = us.objSS.NavData;
            if (now != null && !ReferenceEquals(now, last)) { legs.Add(now); last = now; }
        }
        return legs;
    }

    private static double Hours(NavData d) { return (d.Destination.ArrivalTime - d.Origin.ArrivalTime) / 3600; }

    private static void Onward()
    {
        Console.WriteLine("Another crew member at the console when a torch course ends: the autopilot flies on by itself");
        Func<double> apart = () => us.objSS.GetDistance(us.shipSituTarget) * AU / 1e3;
        Func<double> slip = () => Math.Sqrt(Math.Pow(us.objSS.vVelX - us.shipSituTarget.vVelX, 2) + Math.Pow(us.objSS.vVelY - us.shipSituTarget.vVelY, 2)) * AU;
        try
        {
            // It hands over by the game's own rule, within three times the distance at which the ships would touch, still braking. An entry point is reached by the first course.
            foreach (string kind in new[] { "a free ship round Venus", "a free ship in deep space", "a free ship that is pushed off its way during the course", "a ship held on an orbit", "a station", "an entry point" })
            {
                seat = true; mate = false;
                bool deep = kind.EndsWith("space");
                posts = kind == "an entry point";
                if (deep) Scene(Epoch, () => By("Sol", 0.9 * AU / 1e3, 0.95 * AU / 1e3, -15, 14), () => By("Sol", 0.9 * AU / 1e3 - 2e5, 0.95 * AU / 1e3 + 3e5, -16, 14), 119, 10000, 42000, 1.0, 0.8);
                else Scene(Epoch, () => Round("Venus", 400000, 4.0), kind == "an entry point" ? (Func<Spot>)null : () => Round("Venus", 60000, 1.0), 119, 10000, 42000, 1.0, 0.8);
                if (kind == "a ship held on an orbit") Hold(them, null);
                if (kind == "a station") { them.objSS.LockToBO(sky.aBOs["Venus"]); them.objSS.bIsBO = true; }
                if (kind == "an entry point")
                {
                    if (Posts.Count == 0) Post();
                    foreach (Ship p in Posts) sky.dictShips[p.strRegID] = p;
                    Pilot.EntryMarker m = Laid(50f)["VCBR ENTRY"];
                    GUIOrbitDraw.CrossHairTarget = new NavPOI(m.Situ.vPosx, m.Situ.vPosy) { stellarObj = m };
                }
                NavData route = Plot();
                if (route == null) { Check(kind, false, "no course"); continue; }
                AIShip ai = Engage(route);
                seat = false; mate = true;
                bool pushed = false;
                List<NavData> legs = FlyOn(ai, 5.0, t => { if (!pushed && kind.Contains("pushed") && t > 1800) { pushed = true; them.objSS.vVelX += 5000 / AU; } });
                if (us.shipSituTarget != null) us.shipSituTarget.UpdateTime(StarSystem.fEpoch);
                double near = CollisionManager.GetCollisionDistanceAU(us.objSS, us.shipSituTarget ?? us.objSS) * AU / 1e3;
                string saw = "after " + Hours(route).ToString("0.0") + " h, further legs of " + string.Join(", ", legs.Select(d => Hours(d).ToString("0.00") + " h").ToArray()) + "; " + (us.shipSituTarget == null ? "no target" : apart().ToString("#,0.00") + " km off (touching at " + near.ToString("0.00") + "), " + slip().ToString("0.0") + " m/s") + (gone ? "" : "; still flying");
                Check("to " + kind + ": it goes on to the target and hands over beside it", gone && us.shipSituTarget != null && (posts ? legs.Count == 0 && apart() < 2 && slip() < 100 : legs.Count == (pushed ? 2 : 1) && apart() < 3.01 * near && slip() < 35) && us.objSS.NavData == null, saw);
            }

            Console.WriteLine("No further leg to be had");
            posts = false;
            {
                // It is falling into Mars, and will have struck by the time the ship could be there.
                seat = true; mate = false;
                Scene(Epoch, () => Round("Mars", 90000, 4.0), () => Round("Mars", 6000, 2.0, 0.3), 119, 10000, 42000, 1.0, 0.8);
                Plot();
                Ship goal = us.shipScanTarget;
                seat = false; mate = true;
                AIShip ai = Engage(null);
                for (int i = 0; i < 3 && !gone; i++) ai.RunAI();
                Check("the autopilot lets go where the ship is, and its target is kept", gone && us.objSS.NavData == null && goal != null && ReferenceEquals(us.shipScanTarget, goal), us.objSS.NavData == null ? "no course" : Hours(us.objSS.NavData).ToString("0") + " h course");
            }

            Console.WriteLine("A target lost to the middle of the sun, as 0.25.1 could leave one in a save");
            foreach (bool torch in new[] { true, false })
            {
                seat = true; mate = false;
                Plugin.PilotAvoid.Value = false;        // which refuses the torch course
                Scene(Epoch, () => Round("Mars", 400000, 4.0), () => Round("Mars", 60000, 1.0), 119, 10000, 42000, 1.0, 0.8);
                NavData route = Plot();
                AIShip ai = Engage(route);
                us.shipScanTarget = null; us.shipSituTarget = new ShipSitu();
                us.bFusionReactorRunning = torch;
                seat = false; mate = true;
                ai.RunAI();
                bool flies = ReferenceEquals(us.objSS.NavData, route);
                List<NavData> legs = FlyOn(ai, 5.0);
                Check("the course is flown to its end, and the autopilot lets go there" + (torch ? ", by torch" : ", on the thrusters"), flies && gone && legs.Count == 0, legs.Count == 0 ? "" : "sets off on a course of " + Hours(legs[0]).ToString("0") + " h");
            }
        }
        finally { seat = true; mate = posts = false; Plugin.PilotAvoid.Value = true; }
    }

    // ------------------------------------------------------------- entry points

    private static readonly List<Ship> Posts = new List<Ship>();

    /// <summary>The game's own stations round the planets with air, placed by the game's own routines.</summary>
    private static void Post()
    {
        foreach (JsonSpawnStation s in stations.Where(s => new[] { "Venus", "Mars", "Titan" }.Contains(s.strNameParent)))
        {
            s.aStartingConds = null; s.aFactions = null;
            sky.SpawnStationFromJSON(s);
            Posts.Add(sky.dictShips[s.strName]);
        }
    }

    private static Dictionary<string, Pilot.EntryMarker> Laid(float height)
    {
        Plugin.PilotEntryKm.Value = height;
        typeof(Pilot).GetField("_refreshedAt", Any).SetValue(null, -999f);
        typeof(Pilot).GetMethod("Refresh", Any).Invoke(null, null);
        return (Dictionary<string, Pilot.EntryMarker>)typeof(Pilot).GetField("Markers", Any).GetValue(null);
    }

    private static double Up(ShipSitu s, string body) { BodyOrbit b = sky.aBOs[body]; return s.GetDistance(b.dXReal, b.dYReal) * AU / 1e3; }
    private static double Bearing(ShipSitu s, string body) { BodyOrbit b = sky.aBOs[body]; return Math.Atan2(s.vPosy - b.dYReal, s.vPosx - b.dXReal) * 180 / Math.PI; }

    /// <summary>Km to the nearest station with a no-wake zone. VORB is left out: it is in orbit, and only passes.</summary>
    private static double Nearest(ShipSitu s) { return Posts.Where(p => !p.IsNotAFullStation && !p.strRegID.StartsWith("VORB")).Min(p => { p.objSS.UpdateTime(StarSystem.fEpoch); return p.objSS.GetDistance(s); }) * AU / 1e3; }

    /// <summary>What the reactor's own no-wake test makes of where the ship is.</summary>
    private static bool Barred()
    {
        FusionIC core = Alive<FusionIC>();
        CondOwner co = Alive<CondOwner>();
        co.ship = us; Set(co, "Clock", Activator.CreateInstance(typeof(CondOwner).GetField("Clock").FieldType));
        co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>> { { "Panel A", new Dictionary<string, string>() } };
        Set(core, "co", co);
        typeof(FusionIC).GetMethod("CheckNWZ", Any).Invoke(core, null);
        return co.mapGUIPropMaps["Panel A"]["bNWZ"] == "true";
    }

    private static void Entries()
    {
        Console.WriteLine("Entry points above the stations, Ad Aspera's RealHeights off");
        posts = true;
        try
        {
            sky.dictShips.Clear();
            At(Epoch);
            Post();
            Dictionary<string, Pilot.EntryMarker> laid = Laid(50f);
            Check("one for each station in the air of Venus and Mars; Titan's are above its air, and have none", laid.Count == 17 && laid.Values.Count(m => m.Body == "Venus") == 13 && laid.Values.Count(m => m.Body == "Mars") == 4, laid.Count + " points");
            double off = 0, turn = 0;
            foreach (Pilot.EntryMarker m in laid.Values)
            {
                Ship under = sky.dictShips[m.strID.Replace(" ENTRY", "")];
                foreach (double later in new[] { 0.0, 7200.0 })
                {
                    under.objSS.UpdateTime(Epoch + later); m.Situ.UpdateTime(Epoch + later);
                    double d = Math.Abs(Math.IEEERemainder(Bearing(m.Situ, m.Body) - Bearing(under.objSS, m.Body), 360.0));
                    if (later > 0) turn = Math.Max(turn, d); else off = Math.Max(off, d);
                }
                under.objSS.UpdateTime(Epoch); m.Situ.UpdateTime(Epoch);
            }
            Check("each straight above its own station, now and two hours on", off < 0.001 && turn < 0.001, off.ToString("0.000") + " and " + turn.ToString("0.000") + " degrees off at most");
            Func<Dictionary<string, Pilot.EntryMarker>, string, string> heights = (all, body) => string.Join(", ", all.Values.Where(m => m.Body == body).Select(m => Up(m.Situ, body).ToString("0.0")).Distinct().ToArray());
            Check("over Venus where they were, 6,452 km from the middle, to 200 m", heights(laid, "Venus") == "6452.2", heights(laid, "Venus"));
            Check("over Mars raised out of the no-wake zones", heights(laid, "Mars") == "3741.5" && Math.Abs(laid.Values.Where(m => m.Body == "Mars").Min(m => Nearest(m.Situ)) - 350) < 0.1, heights(laid, "Mars") + " km from the middle, the nearest " + laid.Values.Where(m => m.Body == "Mars").Min(m => Nearest(m.Situ)).ToString("0.0") + " km from a station");
            Check("  a greater height asked for is kept", heights(Laid(500f), "Mars") == "4100.0" && heights(Laid(500f), "Venus") == "6902.0", heights(Laid(500f), "Mars"));
            Plugin.TorchNoWake.Value = false;
            Check("  and with the no-wake lock off they stand in the same places", heights(Laid(50f), "Mars") == "3741.5" && heights(Laid(50f), "Venus") == "6452.2");
            Plugin.TorchNoWake.Value = true;

            FieldInfo locks = typeof(Pilot).GetField("_lock", Any);
            object real = locks.GetValue(null);
            NavPOI back = null;
            locks.SetValue(null, (Action<GUIOrbitDraw, NavPOI>)((map, poi) => back = poi));
            MethodInfo reopen = typeof(Pilot).GetMethod("ReopenPost", Any);
            reopen.Invoke(null, new object[] { null, "MTRS ENTRY" });
            double x = 0, y = 0;
            if (back != null) back.GetSXY(out x, out y);
            Check("a console left with one in the crosshair opens on it where it is now", back != null && laid["MTRS ENTRY"].Situ.GetDistance(x, y) * AU < 1);
            back = null;
            reopen.Invoke(null, new object[] { null, "SVIR_Shipyard ENTRY" });
            Check("  and on nothing if there is no such point any more", back == null);
            locks.SetValue(null, real);

            foreach (string at in new[] { "MTRS", "MTRS_SUB", "MLAB", "MTAM_LZ", "VCBR", "VENC_GRN" })
            foreach (double far in new[] { 40000.0, 5.0e6 })
            foreach (bool locked in new[] { true, false })
            {
                if (!locked && (far > 1e6 || at != "MTRS" && at != "VCBR")) continue;
                Plugin.TorchNoWake.Value = locked;
                string body = at[0] == 'M' ? "Mars" : "Venus";
                Scene(Epoch, () => Round(body, far, 2.0), null, 119, 10000, 42000, 1.0, 0.8);
                foreach (Ship p in Posts) sky.dictShips[p.strRegID] = p;
                Pilot.EntryMarker m = Laid(50f)[at + " ENTRY"];
                GUIOrbitDraw.CrossHairTarget = new NavPOI(m.Situ.vPosx, m.Situ.vPosy) { stellarObj = m };
                NavData route = Plot();
                string what = "a course to " + m.strID + " from " + far.ToString("#,0") + " km" + (locked ? "" : ", with the no-wake lock off,") + " ends on it, at rest over the station and in no zone";
                if (route == null) { Check(what, false, "no course"); continue; }
                us.objSS.NavData = route;
                double end = route.Destination.ArrivalTime, through = 0;
                while (StarSystem.fEpoch < end) { double dt = Math.Min(2.0, end - StarSystem.fEpoch); Move(dt); if (sky.IsWithinNoWakeRangeOfAnyStation(us.objSS, StarSystem.fEpoch)) through += dt; }
                m.Situ.UpdateTime(end);
                double miss = us.objSS.GetDistance(m.Situ) * AU / 1e3, slip = Math.Sqrt(Math.Pow(us.objSS.vVelX - m.Situ.vVelX, 2) + Math.Pow(us.objSS.vVelY - m.Situ.vVelY, 2)) * AU;
                bool zone = sky.IsWithinNoWakeRangeOfAnyStation(us.objSS, end), barred = Barred();
                Check(what, miss < 1 && slip < 1 && !zone && !barred, miss.ToString("0.00") + " km off, " + slip.ToString("0.00") + " m/s, " + Nearest(us.objSS).ToString("0.0") + " km from a station" + (zone ? ", in a zone" : "") + (barred ? ", torch barred" : "") + (through > 0 ? ", " + through + " s in a zone on the way" : ""));
                if (!locked || far > 1e6) continue;
                us.objSS.NavData = null;
                Move(0.01);
                us.objSS.ResetAccelerations();
                while (StarSystem.fEpoch < end + 600 && !sky.IsWithinNoWakeRangeOfAnyStation(us.objSS, StarSystem.fEpoch)) Move(1.0);
                double falls = StarSystem.fEpoch - end;
                Check("  left there with the torch off, it falls for a few minutes before it is in the zone", falls > 105, falls.ToString("0") + " s");
            }
        }
        finally { posts = false; Plugin.TorchNoWake.Value = true; }
    }

    // ------------------------------------------------------------- what must not change

    private static string Written(NavData route)
    {
        if (route == null) return "none";
        System.Text.StringBuilder b = new System.Text.StringBuilder();
        foreach (NavDataPoint p in route.GetNavDataPoints())
            foreach (double v in new[] { p.ArrivalTime, p.ObjSS.vPosx, p.ObjSS.vPosy, p.VelX, p.VelY, p.ObjSS.vAccIn.x, p.ObjSS.vAccIn.y, p.ObjSS.vAccRCS.x, p.ObjSS.vAccRCS.y, p.ObjSS.fRot, p.FuelLevel, p.TorchCycle, p.TorchFuelLevel }) b.Append(BitConverter.DoubleToInt64Bits(v).ToString("x")).Append(' ');
        return b.ToString();
    }

    private static Dictionary<string, string> Fixed()
    {
        Dictionary<string, string> made = new Dictionary<string, string>();
        foreach (bool torch in new[] { true, false })
        foreach (string kind in new[] { "a station", "a ship held on an orbit", "a body", "a bare point", "an entry point" })
        {
            Scene(Epoch, () => By("Venus", 80000, -90000, 1, 2), kind == "a station" || kind == "a ship held on an orbit" ? () => Round("Venus", 20000, 2.5) : (Func<Spot>)null, 119, 10000, 42000, 1.0, 0.8);
            us.bFusionReactorRunning = torch;
            if (kind == "a station") them.objSS.LockToBO(sky.aBOs["Venus"]);
            if (kind == "a ship held on an orbit") { them.objSS.bOrbitLocked = true; them.objSS.strBOPORShip = "Venus"; them.objSS.vBOOffsetx = them.objSS.vPosx - sky.aBOs["Venus"].dXReal; them.objSS.vBOOffsety = them.objSS.vPosy - sky.aBOs["Venus"].dYReal; }
            if (kind == "a body") GUIOrbitDraw.CrossHairTarget = new NavPOI(sky.aBOs["Luna"]);
            if (kind == "a bare point") GUIOrbitDraw.CrossHairTarget = new NavPOI(sky.aBOs["Venus"].dXReal - 3e-4, sky.aBOs["Venus"].dYReal + 2e-4);
            if (kind == "an entry point")
            {
                Spot s = By("Venus", -6500, 1500, 0, 0);
                ShipSitu at = new ShipSitu { vPosx = s.X / AU, vPosy = s.Y / AU };
                at.LockToBO(sky.aBOs["Venus"]);
                NavPOI p = new NavPOI(at.vPosx, at.vPosy); p.stellarObj = new Pilot.EntryMarker { strID = "ENTRY", Situ = at, Body = "Venus" };
                GUIOrbitDraw.CrossHairTarget = p;
            }
            string how = torch ? ", by torch" : ", on the thrusters";
            made[kind + how] = Written(Plot());
            if (kind == "a ship held on an orbit") continue;
            mate = true; seat = false;
            Engage(null).RunAI();
            made[kind + how + ", plotted by the autopilot itself"] = Written(us.objSS.NavData);
            mate = false; seat = true;
        }
        return made;
    }

    private static int Main(string[] args)
    {
        native = Marshal.AllocHGlobal(64);
        for (int i = 0; i < 64; i++) Marshal.WriteByte(native, i, 0);
        mono_add_internal_call("UnityEngine.Object::GetOffsetOfInstanceIDInCPlusPlusObject", Marshal.GetFunctionPointerForDelegate(Zero));
        mono_add_internal_call("UnityEngine.Time::get_realtimeSinceStartup", Marshal.GetFunctionPointerForDelegate(Clock));
        mono_add_internal_call("UnityEngine.Time::get_frameCount", Marshal.GetFunctionPointerForDelegate(Zero));
        ManualLogSource says = new ManualLogSource("tests");
        says.LogEvent += (o, e) => { if ((e.Level & (LogLevel.Error | LogLevel.Fatal | LogLevel.Warning)) != 0) Check("nothing goes wrong inside a mod", false, Convert.ToString(e.Data)); };
        Plugin.Log = says;
        string home = Path.Combine(Path.GetTempPath(), "ts-intercept-run");
        Directory.CreateDirectory(home);
        foreach (string f in new[] { "BepInExConfigPath", "BepInExRootPath" }) AccessTools.Property(typeof(BepInEx.Paths), f).GetSetMethod(true).Invoke(null, new object[] { f == "BepInExRootPath" ? home : Path.Combine(home, "BepInEx.cfg") });
        var file = new BepInEx.Configuration.ConfigFile(Path.Combine(home, "intercept.cfg"), false) { SaveOnConfigSet = false };
        Plugin.NewTorch = file.Bind("Test", "NewTorch", true); Plugin.TorchRates = file.Bind("Test", "TorchRates", true); Plugin.TorchNoWake = file.Bind("Test", "TorchNoWake", true); Plugin.TorchLiner = file.Bind("Test", "TorchLiner", true);
        Plugin.TorchThrust = file.Bind("Test", "TorchThrust", 1.4f); Plugin.TorchIdle = file.Bind("Test", "TorchIdle", 4.8f); Plugin.TorchTopG = file.Bind("Test", "TorchTopG", 6f); Plugin.LimiterList = file.Bind("Test", "LimiterList", LimiterScale.DefaultText);
        Plugin.PilotAvoid = file.Bind("Test", "PilotAvoid", true); Plugin.PilotEntry = file.Bind("Test", "PilotEntry", true); Plugin.PilotEntryKm = file.Bind("Test", "PilotEntryKm", 50f); Plugin.PilotEntryRealKm = file.Bind("Test", "PilotEntryRealKm", 3f);
        Plugin.PilotMargin = file.Bind("Test", "PilotMargin", 0.1f); Plugin.PilotSunAU = file.Bind("Test", "PilotSunAU", 0.05f);

        Harmony stubs = new Harmony("test.stubs"), mods = new Harmony("test.mods");
        foreach (string m in new[] { "Log", "LogWarning", "LogError" }) Stub(stubs, typeof(Debug), m, "Skip", new[] { typeof(object) });
        Assembly ad = typeof(AdAspera.OrbitFrame).Assembly;
        Type other = ad.GetType("AdAspera.Plugin", true);
        other.GetField("Log", Any).SetValue(null, says);
        foreach (string s in new[] { "CarriedGravity", "AccurateStep", "OrbitFresh" }) other.GetField(s, Any).SetValue(null, file.Bind("Ad Aspera", s, true));
        foreach (string c in new[] { "RailVelocityPatch", "CarryShipPatch", "CarryGroupsPatch", "CarryGroupPatch", "CarryStepPatch" }) mods.CreateClassProcessor(ad.GetType("AdAspera." + c, true)).Patch();
        Sky(args[0]);

        foreach (string s in new[] { "DamageOverTime", "Sparks", "UpdateCrewSkills", "GravApplyCrew", "PostUpdate", "get_Reactor", "set_Gravity", "UpdateGravAndAtmo", "GetReactorGPMValue", "SetReactorGPMValue", "Maneuver", "AddFluidMass", "SetThrust" }) Stub(stubs, typeof(Ship), s, "Skip");
        stubs.Patch(AccessTools.PropertyGetter(typeof(Ship), "NavPlayerManned"), new HarmonyMethod(typeof(Stubs).GetMethod("Seat", Any)) { priority = Priority.Last }); Stub(stubs, typeof(Ship), "get_NavAIManned", "Mate"); Stub(stubs, typeof(Ship), "IsStation", "Post"); Stub(stubs, typeof(Ship), "get_SkilledPilot", "Yes"); Stub(stubs, typeof(Ship), "get_IsAIShip", "Yes");
        foreach (string s in new[] { "get_Mass", "get_MassWithDockedShips" }) Stub(stubs, typeof(Ship), s, "Mass");
        Stub(stubs, typeof(Ship), "get_RCSAccelMax", "Jets"); Stub(stubs, typeof(Ship), "GetRCSRemain", "Gas"); Stub(stubs, typeof(Ship), "RemoveGasMass", "Use");
        Stub(stubs, typeof(GUIOrbitDraw), "ClearDebugDraws", "Skip"); Stub(stubs, typeof(GUIOrbitDraw), "CGClampWarning", "Warned", new[] { typeof(string), typeof(bool) });
        Stub(stubs, typeof(UnityEngine.UI.Slider), "get_value", "Slide");
        Stub(stubs, typeof(UnityEngine.UI.Slider), "UpdateVisuals", "Skip");
        Stub(stubs, typeof(UnityEngine.UI.Slider), "Set", "Put"); Stub(stubs, typeof(MonoBehaviour), "StartCoroutine", "Later", new[] { typeof(System.Collections.IEnumerator) });
        Stub(stubs, typeof(NavModCoursePlot), "UpdateUI", "Skip");
        Stub(stubs, typeof(StarSystem), "SpawnStation", "Built"); Stub(stubs, typeof(Ship), "ToggleVis", "Skip");
        Stub(stubs, typeof(TorchLimiter), "PlanG", "Limit"); Stub(stubs, typeof(TorchDrive), "Count", "Skip"); Stub(stubs, typeof(Pilot), "Showing", "Yes");
        Stub(stubs, typeof(BaseCharacter), "AssignCaptain", "Skip"); Stub(stubs, typeof(FlyToAutoPilot), "RequirementsMet", "Yes"); Stub(stubs, typeof(Ship), "LogAdd", "Skip"); Stub(stubs, typeof(AIShipManager), "UnregisterShip", "Gone"); Stub(stubs, typeof(AIShipManager), "PrioritizeShip", "Skip");
        CrewSim.bPoolShipUpdates = true;

        TorchDrive.Install(mods);
        Check("the drive is fitted", (bool)typeof(TorchDrive).GetField("_on", Any).GetValue(null));
        Pilot.Install(mods);
        Dictionary<string, string> without = Fixed();
        Intercept.Install(mods);
        CourseOpen.Install(mods);
        Dictionary<string, string> with = Fixed();
        Console.WriteLine("Targets that are not flying free");
        foreach (string k in without.Keys) Check("a course to " + k + " is the one plotted before, to the last figure", without[k] != "none" && with[k] == without[k], without[k] == "none" ? "no course" : "");
        stubs.Patch(AccessTools.Method(typeof(TargetPath), "Moves"), new HarmonyMethod(typeof(Stubs).GetMethod("Unfitted", Any)));

        string only = args.Length > 1 ? args[1] : "";
        foreach (KeyValuePair<string, Action> t in new Dictionary<string, Action> { { "recorded", Recorded }, { "others", Others }, { "course", OnCourse }, { "ring", Ringed }, { "rail", Railed }, { "orbits", Orbits }, { "slider", Slider }, { "jets", Jets }, { "shown", Shown }, { "oddly", Oddly }, { "opened", Opened }, { "entries", Entries }, { "onward", Onward } })
            if (only == "" || only == t.Key) t.Value();
        Console.WriteLine(bad == 0 ? "All " + ran + " interception checks passed." : bad + " of " + ran + " interception checks FAILED.");
        return bad == 0 ? 0 : 1;
    }
}
