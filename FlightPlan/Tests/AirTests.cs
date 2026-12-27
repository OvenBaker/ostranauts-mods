// The Air Data module, outside the game. The bodies are made from the game's own star system file by the game's own code, and
// its figures are held against sums done by hand, the game's own air table and Ad Aspera's reading of the same ship. The board is
// made from the game's own data and put through the game's own tests for the console, the hand and the workbench. Stood in for:
// moving a thing's picture about when it goes into a container. Not tried here: the drawing of the panel, which needs the engine.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using BepInEx.Configuration;
using FlightPlan;
using HarmonyLib;
using Ostranauts.Inventory;
using Ostranauts.Core.Models;
using SolarSystem;
using UnityEngine;

internal static class AirTests
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const double Au = AirModel.KmPerAu, Metre = 1.0 / AirModel.MetresPerAu, Epoch = 65627498854.0278;
    private static int bad, ran;

    private static void Check(string what, bool ok, string saw = "")
    {
        ran++;
        if (!ok) bad++;
        Console.WriteLine((ok ? "  ok    " : "  FAIL  ") + what + (saw == "" ? "" : "   (" + saw + ")"));
    }

    private static bool Near(double a, double b, double by) { return Math.Abs(a - b) <= by; }
    private static T Blank<T>() { return (T)FormatterServices.GetUninitializedObject(typeof(T)); }

    private static void Set(object o, string field, object v)
    {
        FieldInfo f = null;
        for (Type t = o.GetType(); t != null && f == null; t = t.BaseType) f = t.GetField(field, Any | BindingFlags.DeclaredOnly);
        if (f == null) throw new Exception("no field " + field + " on " + o.GetType().Name);
        f.SetValue(o, v);
    }

    private static void Read<T>(string root, string kind, Dictionary<string, T> into)
    {
        foreach (string f in Directory.GetFiles(Path.Combine(root, kind), "*.json", SearchOption.AllDirectories)) DataHandler.JsonToData(f, into);
    }

    // ------------------------------------------------------------- the sky

    private static StarSystem sky;
    private static JsonStarSystemSave made;

    private static void Sky(string data)
    {
        Dictionary<string, JsonStarSystemSave> all = new Dictionary<string, JsonStarSystemSave>();
        Read(data, "star_systems", all);
        made = all["NewGame"];
        StarSystem.fEpoch = Epoch;
        sky = Blank<StarSystem>();
        foreach (string f in new[] { "aBOs", "dictBOHierarchy", "dictShips" }) Set(sky, f, Activator.CreateInstance(typeof(StarSystem).GetField(f, Any).FieldType));
        Set(sky, "fGravAccelConstant", 2E-44f);
        MethodInfo spawn = typeof(StarSystem).GetMethod("SpawnBO", Any);
        foreach (JsonSpawnBodyOrbit b in made.aSpawnBodies) spawn.Invoke(sky, new object[] { b });
        CrewSim.system = sky;
        foreach (BodyOrbit b in sky.aBOs.Values) b.UpdateTime(Epoch);
    }

    private static BodyOrbit Bo(string name) { return sky.aBOs[name]; }

    /// <summary>A ship this far above a body's radius, at this angle round it, moving so against it (m/s: outward, along).</summary>
    private static Ship At(BodyOrbit b, double upKm, double outward = 0, double along = 0, double angle = 0.7)
    {
        Ship s = Blank<Ship>();
        typeof(Ship).GetFields(Any).First(f => f.FieldType == typeof(ShipSitu) && f.Name.Contains("objSS")).SetValue(s, new ShipSitu());
        double r = (b.fRadiusKM + upKm) / Au, c = Math.Cos(angle), n = Math.Sin(angle);
        s.objSS.vPosx = b.dXReal + r * c; s.objSS.vPosy = b.dYReal + r * n;
        s.objSS.vVelX = b.dVelX + (outward * c - along * n) * Metre; s.objSS.vVelY = b.dVelY + (outward * n + along * c) * Metre;
        return s;
    }

    private static AirReading Of(Ship s, string body)
    {
        AirReading a;
        BodyOrbit b;
        if (!AirData.Read(s, out a, out b)) throw new Exception("no reading");
        if (b.strName != body) Check("the air is taken from " + body, false, b.strName);
        return a;
    }

    private static string Say(AirReading a) { return a.AltitudeKm.ToString("0.00") + " km, " + a.Climb.ToString("0.0") + " m/s up, " + a.Airspeed.ToString("0.0") + " m/s, " + a.Kpa.ToString("0.000") + " kPa, " + a.TempK.ToString("0.0") + " K, " + a.AboveAirKm.ToString("0.00") + " km above the air"; }

    private static void Heights()
    {
        Console.WriteLine("Known heights, sums done by hand from the game's table");
        // The game takes the air a ship's size further out than its middle, so a ship is put that much lower here.
        double size = new ShipSitu().GetRadiusAU() * Au;
        foreach (object[] k in new[] {
            new object[] { "Venus", 50.0, 148.75, 340.5 }, new object[] { "Venus", 7.5, 6974.5, 696.5 },
            new object[] { "Titan", 22.5, 65.0, 67.5 }, new object[] { "Jupiter", 125.0, 1800.0, 313.0 }, new object[] { "Jupiter", 60.0, 3500.0, 426.0 } })
        {
            AirReading a = Of(At(Bo((string)k[0]), (double)k[1] - size), (string)k[0]);
            Check(k[0] + " at " + k[1] + " km: " + k[2] + " kPa, " + k[3] + " K", Near(a.Kpa, (double)k[2], (double)k[2] * 1e-3) && Near(a.TempK, (double)k[3], 0.1) && Near(a.AltitudeKm + size, (double)k[1], 0.01), Say(a));
        }

        Console.WriteLine("Every height: the same air as the game's own table gives");
        List<string> airy = new List<string>();
        foreach (BodyOrbit b in sky.aBOs.Values)
        {
            AirBody mine = AirData.Of(b);
            if (b.aAtmospheres == null || b.aAtmospheres.Length == 0)
            {
                double p, t;
                mine.At(b.fRadiusKM + 1, out p, out t);
                if (p != 0 || !double.IsNaN(mine.EdgeKm)) Check(b.strName + " has no air and no edge", false);
                continue;
            }
            airy.Add(b.strName);
            double worst = 0, warm = 0, top = b.aAtmospheres.Last().fMaxAltitude;
            for (int i = 0; i <= 5000; i++)
            {
                double km = b.fRadiusKM + (top - b.fRadiusKM) * 1.05 * i / 5000, p, t;
                mine.At(km, out p, out t);
                JsonAtmosphere g = b.GetAtmosphereAtDistance(km / Au);
                worst = Math.Max(worst, Math.Abs(p - g.GetTotalKPA()) / Math.Max(0.05, p));
                if (p > 0) warm = Math.Max(warm, Math.Abs(t - g.fTemp));
            }
            Check(b.strName + ": pressure and temperature", worst < 2e-3 && warm < 0.5, "at worst " + (worst * 100).ToString("0.000") + "% and " + warm.ToString("0.000") + " K out");

            double e = mine.EdgeKm, step = 0.05;        // km: the game's own table works in floats
            bool under = b.GetAtmosphereAtDistance((e - step) / Au).GetTotalKPA() >= AirModel.Line, over = b.GetAtmosphereAtDistance((e + step) / Au).GetTotalKPA() < AirModel.Line;
            for (double km = e + step; km < top; km += 1) over &= b.GetAtmosphereAtDistance(km / Au).GetTotalKPA() < AirModel.Line;
            Check("  its edge: air below, none anywhere above", under && over, (e - b.fRadiusKM).ToString("0.0") + " km up; the game's RadiusAtmo says " + (b.RadiusAtmo * Au - b.fRadiusKM).ToString("0.0"));
            AirReading below = Of(At(b, e - b.fRadiusKM - size - 2, angle: 2), b.strName), above = Of(At(b, e - b.fRadiusKM - size + 2, angle: 2), b.strName);
            Check("  2 km either side of it reads -2 and +2", Near(below.AboveAirKm, -2, 0.05) && Near(above.AboveAirKm, 2, 0.05), below.AboveAirKm.ToString("0.000") + ", " + above.AboveAirKm.ToString("0.000"));
        }
        Check("bodies with air: " + string.Join(", ", airy.ToArray()), airy.Count == 8);
        Check("edges by hand: Venus 345.83, Titan 457.89, Jupiter 588", Near(AirData.Of(Bo("Venus")).EdgeKm - 6052, 345.833, 0.01) && Near(AirData.Of(Bo("Titan")).EdgeKm - 2575, 457.895, 0.01) && Near(AirData.Of(Bo("Jupiter")).EdgeKm - 69812, 588, 0.01));
    }

    // ------------------------------------------------------------- motion

    private static void Motion()
    {
        Console.WriteLine("Climb rate and airspeed");
        Assembly ad = typeof(AdAspera.OrbitFrame).Assembly;
        Type plugin = ad.GetType("AdAspera.Plugin", true);
        plugin.GetField("Log", Any).SetValue(null, Said());
        Setting(plugin, "AtmoEnabled", true);
        Setting(plugin, "BrakingHeat", 1.0);
        Setting(plugin, "Convection", 10.0);
        foreach (object[] k in new[] { new object[] { "Venus", 60.0, -120.0, 900.0 }, new object[] { "Titan", 80.0, 35.0, 200.0 }, new object[] { "Saturn", 300.0, -700.0, 21000.0 }, new object[] { "Luna", 100.0, -3.0, 1600.0 } })
        {
            BodyOrbit b = Bo((string)k[0]);
            Ship s = At(b, (double)k[1], (double)k[2], (double)k[3]);
            AirReading a = Of(s, b.strName);
            // A short step either way along its path, the body moved by the game's own code: how much further off is it?
            const double dt = 0.5;
            Func<double, double> off = t =>
            {
                b.UpdateTime(Epoch + t);
                double d = s.objSS.GetDistance(b.dXReal, b.dYReal);
                double x = s.objSS.vPosx + s.objSS.vVelX * t - b.dXReal, y = s.objSS.vPosy + s.objSS.vVelY * t - b.dYReal;
                return Math.Sqrt(x * x + y * y);
            };
            double stepped = (off(dt) - off(-dt)) / (2 * dt) / Metre;
            b.UpdateTime(Epoch);
            Check(b.strName + ", " + k[1] + " km up: the climb rate is what a second's step makes it", Near(a.Climb, stepped, 0.5) && Near(a.Climb, (double)k[2], 0.5), a.Climb.ToString("0.00") + " against " + stepped.ToString("0.00") + " m/s");
            if (b.strName == "Luna") { Check("  no air: height and climb stand, the rest is blank", double.IsNaN(a.Airspeed) && double.IsNaN(a.Kpa) && double.IsNaN(a.TempK) && double.IsNaN(a.AboveAirKm) && Near(a.AltitudeKm, 100, 0.01), Say(a)); continue; }
            s.objSS.vAccDrag = new Vector2(1e-12f, 0f);
            object o = ad.GetType("AdAspera.Outside", true).GetMethod("For", Any).Invoke(null, new object[] { s });
            double speed = (double)o.GetType().GetField("Speed").GetValue(o), kpa = (double)o.GetType().GetField("Pressure").GetValue(o), driving = (double)o.GetType().GetField("Driving").GetValue(o);
            Check("  airspeed, pressure and temperature agree with Ad Aspera's", Near(a.Airspeed, speed, speed * 1e-3 + 0.1) && Near(a.Kpa, kpa, kpa * 1e-3), a.Airspeed.ToString("0.0") + " against " + speed.ToString("0.0") + " m/s, " + a.Kpa.ToString("0.00") + " against " + kpa.ToString("0.00") + " kPa");
            bool hot;
            string[] line = AirPanel.Lines(s, out hot);
            Check("  the ram line is Ad Aspera's own figure, amber from 440 K", AirData.HasRam && Near(AirData.RamK(s, b), driving, 1e-6) && hot == driving >= 440, line[AirLayout.Ram] + (hot ? " amber" : ""));
        }

        Console.WriteLine("Any clock rate: after a jump of a day the figures are as they were");
        {
            Ship s = At(Bo("Venus"), 60, -50, 300);
            AirReading a = Of(s, "Venus");
            StarSystem.fEpoch = Epoch + 86400;
            foreach (BodyOrbit b in sky.aBOs.Values) b.UpdateTime(StarSystem.fEpoch);
            AirReading c = Of(At(Bo("Venus"), 60, -50, 300), "Venus");
            StarSystem.fEpoch = Epoch;
            foreach (BodyOrbit b in sky.aBOs.Values) b.UpdateTime(Epoch);
            Check("no figure comes from the difference between frames", Near(a.Climb, c.Climb, 0.2) && Near(a.Airspeed, c.Airspeed, 0.2) && Near(a.AltitudeKm, c.AltitudeKm, 0.01), Say(c));
        }
    }

    private static BepInEx.Logging.ManualLogSource Said()
    {
        BepInEx.Logging.ManualLogSource log = new BepInEx.Logging.ManualLogSource("tests");
        log.LogEvent += (o, e) => { if (e.Level == BepInEx.Logging.LogLevel.Error || e.Level == BepInEx.Logging.LogLevel.Warning) Check("nothing goes wrong inside Ad Aspera", false, Convert.ToString(e.Data)); };
        return log;
    }

    private static void Setting(Type plugin, string name, object to)
    {
        FieldInfo f = plugin.GetField(name, Any);
        object e = FormatterServices.GetUninitializedObject(f.FieldType);
        FieldInfo v = f.FieldType.GetField("_typedValue", Any);
        v.SetValue(e, Convert.ChangeType(to, v.FieldType));
        f.SetValue(null, e);
    }

    // ------------------------------------------------------------- which body, and held ships

    private static string Lines(Ship s) { bool hot; return string.Join(" | ", AirPanel.Lines(s, out hot)); }

    private static void Bodies()
    {
        Console.WriteLine("Which body, and a ship that is held");
        BodyOrbit jupiter = Bo("Jupiter"), metis = Bo("Metis");
        double toward = Math.Atan2(metis.dYReal - jupiter.dYReal, metis.dXReal - jupiter.dXReal);
        Ship under = At(jupiter, 100, angle: toward), far = At(jupiter, 100, angle: toward + Math.PI);
        AirReading a;
        BodyOrbit b;
        AirData.Read(under, out a, out b);
        Vector2 pull = Vector2.zero;
        BodyOrbit atmo = null, strongest = sky.GetGreatestGravBO(under.objSS, Epoch, ref pull, ref atmo);
        Check("100 km up at Jupiter right under Metis the game itself takes the air from Metis, which has none", b == metis && atmo == metis && strongest == jupiter && double.IsNaN(a.Kpa), Lines(under));
        Check("  on the far side it is Jupiter's", Near(Of(far, "Jupiter").Kpa, 3500, 4), Lines(far));

        JsonSpawnStation lb = made.aSpawnStations.First(x => x.strName == "VNCA");
        BodyOrbit venus = Bo("Venus"), city = new BodyOrbit(lb.strName, lb.fPeriapsisAU, lb.fApoapsisAU, lb.fDegreesCW, lb.fEccentricity, lb.fOrbitalPeriodYears, lb.fRadiusKM, lb.fMassKG, 0.0, venus) { nDrawFlagsBody = 1 };
        sky.AddBO(city, venus);
        city.UpdateTime(Epoch);
        Ship docked = Blank<Ship>();
        typeof(Ship).GetFields(Any).First(f => f.FieldType == typeof(ShipSitu) && f.Name.Contains("objSS")).SetValue(docked, new ShipSitu());
        docked.objSS.vPosx = city.dXReal; docked.objSS.vPosy = city.dYReal; docked.objSS.vVelX = city.dVelX; docked.objSS.vVelY = city.dVelY;
        docked.objSS.bBOLocked = true;
        a = Of(docked, "Venus");
        Check("held at Long Beach: Venus's air about 50 km up, no climb, no airspeed", Near(a.AltitudeKm, 50.25, 0.2) && a.Kpa > 130 && a.Kpa < 160 && Near(a.Climb, 0, 0.5) && double.IsNaN(a.Airspeed), Lines(docked));
        docked.objSS.BOGreatestGrav = docked.objSS.BOClosest = venus;
        Check("  the same once the game has fixed its body", Near(Of(docked, "Venus").Kpa, a.Kpa, 1e-9));
        foreach (string held in new[] { "bIsBO", "bBOLocked", "bOrbitLocked" })
        {
            Ship s = At(venus, 60, 0, 400);
            Set(s.objSS, held, true);
            Check("  " + held + ": no airspeed", double.IsNaN(Of(s, "Venus").Airspeed));
        }
        Ship free = At(venus, 60, 0, 400), anchor = At(venus, 60, 0, 0);
        DockGroup g = Blank<DockGroup>();
        Set(free.objSS, "_dockGroup", g);
        FieldInfo anchorField = typeof(DockGroup).GetFields(Any).First(f => f.FieldType == typeof(ShipSitu) && f.Name.ToLowerInvariant().Contains("anchor"));
        anchorField.SetValue(g, anchor.objSS);
        Check("docked to a ship flying free: its airspeed stands", Near(Of(free, "Venus").Airspeed, 400, 0.5), Lines(free));
        anchor.objSS.bBOLocked = true;
        Check("  docked to one that is held: no airspeed", double.IsNaN(Of(free, "Venus").Airspeed));

        Console.WriteLine("What the windows say");
        Check("no ship: dashes, never noughts", Lines(null) == "- | - | - | - | - | - | - | -", Lines(null));
        Ship diver = At(venus, 60, -180, 620);
        diver.objSS.vAccDrag = new Vector2(1e-12f, 0f);
        string dive = Lines(diver), above = Lines(At(venus, 360, 12.34, 7000)), luna = Lines(At(Bo("Luna"), 100, 0, 1600));
        Check("a dive at Venus", dive.StartsWith("60.00 km | -180 m/s | 64") && dive.Contains(" m/s | -285.83 km | Venus | 91.44 kPa | 269.00K | 44"), dive);
        Check("just above the air: dashes for the air alone", above.StartsWith("360.00 km | +12.3 m/s | - | +14") && above.EndsWith("| Venus | - | - | -"), above);
        Check("a moon with no air", luna == "100.00 km | 0.0 m/s | - | - | Luna | - | - | -" || luna == "100.00 km | -0.0 m/s | - | - | Luna | - | - | -", luna);
    }

    // ------------------------------------------------------------- the board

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

    private static class Stubs
    {
        // Container.AddCOSimple and RemoveCOSimple without moving anything on screen.
        internal static bool Into(Container __instance, CondOwner objCO, PairXY pairXY)
        {
            Inside(__instance).Insert(objCO);
            Set(objCO, "_objCOParent", __instance.CO);
            Give(objCO, "IsInContainer", 1);
            __instance.gridLayout.gridID[pairXY.x, pairXY.y] = objCO.strID;
            return false;
        }
        internal static bool OutOf(Container __instance, CondOwner objCO)
        {
            Inside(__instance).Remove(objCO);
            Set(objCO, "_objCOParent", null);
            objCO.mapConds.Remove("IsInContainer");
            __instance.gridLayout.Remove(objCO.strID);
            return false;
        }
        internal static bool Skip() { return false; }
        internal static bool Within(CondOwner __instance, CondTrigger objCondTrig, ref List<CondOwner> __result) { __result = Inside(__instance.objContainer).Where(c => objCondTrig == null || objCondTrig.Triggered(c)).ToList(); return false; }
    }

    private static TrackingCollection<CondOwner> Inside(Container c) { return (TrackingCollection<CondOwner>)typeof(Container).GetField("aCOs", Any).GetValue(c); }
    private static bool Passes(string test, CondOwner co) { return DataHandler.GetCondTrigger(test).Triggered(co); }

    private static void Board(string data)
    {
        Console.WriteLine("The board, made from the game's own data");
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
        Dictionary<string, JsonInstallable> jobs = new Dictionary<string, JsonInstallable>();
        Dictionary<string, JsonInteraction> acts = new Dictionary<string, JsonInteraction>();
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

        const string item = AirChip.Item, stock = "ItmNavModFlightDynamics";
        string stockWas = string.Join(",", DataHandler.dictCOOverlays[stock].mapModeSwitches) + DataHandler.dictCOOverlays[stock].strImg;
        Func<string, int> kiosks = n => DataHandler.dictLoot.Values.Count(l => l.strName.StartsWith("ItmSupplyKiosk") && (l.aCOs ?? new string[0]).Concat(l.aLoots ?? new string[0]).Any(s => s.StartsWith(n + "=")));
        int sold, plan;
        string why = AirChip.Make(true, out sold) ?? Chip.Make(true, out plan);
        Check("it is made", why == null, why ?? "");
        Check("every kiosk that stocks Course Plot may stock it, as with Flight Plan", sold > 10 && sold == kiosks("ItmNavModCoursePlot") && kiosks(item) == sold && kiosks(Chip.Item) == sold, sold + " kiosks");
        JsonCOOverlay c = DataHandler.dictCOOverlays[item], d = DataHandler.dictCOOverlays[item + "Dmg"];
        Check("worn out it becomes its own damaged form, and mended its own whole one", new[] { c, d }.All(o => o.GetModeSwitch("ItmNavModMobo") == item && o.GetModeSwitch("ItmNavModMoboDmg") == item + "Dmg"));
        Check("Flight Dynamics itself is unchanged", string.Join(",", DataHandler.dictCOOverlays[stock].mapModeSwitches) + DataHandler.dictCOOverlays[stock].strImg == stockWas && DataHandler.dictGUIPropMaps["NavModFlightDynamics"]["strGUIPrefab"] == "NavModFlightDynamics");
        Check("its panel goes where Flight Dynamics' would", DataHandler.dictGUIPropMaps[AirChip.Panel]["strGUIPrefab"] == AirChip.Panel && DataHandler.dictGUIPropMaps[AirChip.Panel]["strGUIPrefabDmg"] == AirChip.Panel + "Dmg" && DataHandler.dictGUIPropMaps[AirChip.Panel]["strDefaultPos"] == DataHandler.dictGUIPropMaps["NavModFlightDynamics"]["strDefaultPos"], DataHandler.dictGUIPropMaps[AirChip.Panel]["strDefaultPos"]);
        Func<string, double> price = n => double.Parse(DataHandler.dictLoot[DataHandler.dictCOOverlays[n].strCondLoot].aCOs.First(x => x.StartsWith("StatBasePrice=")).Split('x')[1]);
        Check("280 whole and 60 damaged, between Course Plot's and Flight Plan's", price(item) == 280 && price(item + "Dmg") == 60 && price("ItmNavModCoursePlot") < 280 && price(Chip.Item) > 280 && price("ItmNavModCoursePlotDmg") < 60 && price(Chip.Item + "Dmg") > 60, "Course Plot " + price("ItmNavModCoursePlot") + "/" + price("ItmNavModCoursePlotDmg") + ", Flight Plan " + price(Chip.Item) + "/" + price(Chip.Item + "Dmg"));
        Check("the traders' register has it", DataHandler.dictDataCOs.ContainsKey(item) && DataHandler.dictDataCOs.ContainsKey(item + "Dmg"));
        int lines = DataHandler.dictLoot["ItmSupplyKioskInv"].aCOs.Length;
        AirChip.Make(true, out sold);
        Check("made twice, sold once", DataHandler.dictLoot["ItmSupplyKioskInv"].aCOs.Length == lines);

        foreach (string f in new[] { c.strImg, c.strImgNorm, d.strImg, d.strImgNorm })
        {
            byte[] png = AirChip.Picture(f + ".png");
            Check(f + ".png is built in, 16 by 16", png != null && png.Length > 24 && png[1] == 'P' && png[19] == 16 && png[23] == 16);
        }
        Check("nobody else's picture is answered for", AirChip.Picture("navmod/ItmNavModFlightDynamics.png") == null && AirChip.Picture(null) == null);
        Assembly built = Assembly.ReflectionOnlyLoadFrom(Path.GetFullPath("out/FlightPlan.dll"));
        Check("  and the built mod holds all four", new[] { "", "n", "Dmg", "Dmgn" }.All(e => built.GetManifestResourceNames().Contains(item + e + ".png")));

        Console.WriteLine("In and out of the console, and the workbench, by the game's own tests");
        mono_add_internal_call("UnityEngine.Object::GetOffsetOfInstanceIDInCPlusPlusObject", Marshal.GetFunctionPointerForDelegate(Offset));
        native = Marshal.AllocHGlobal(64);
        for (int i = 0; i < 64; i++) Marshal.WriteByte(native, i, 0);
        Harmony h = new Harmony("air");
        Action<Type, string, string> stub = (t, m, s) => { foreach (MethodInfo x in t.GetMethods(Any | BindingFlags.DeclaredOnly).Where(x => x.Name == m)) h.Patch(x, new HarmonyMethod(typeof(Stubs).GetMethod(s, Any))); };
        stub(typeof(Container), "AddCOSimple", "Into");
        stub(typeof(Container), "RemoveCOSimple", "OutOf");
        stub(typeof(Container), "Redraw", "Skip");
        stub(typeof(CondOwner), "GetCOsSafe", "Within");
        JsonCondOwner desk = DataHandler.dictCOs["ItmStationNav"];
        CondOwner nav = Thing("ItmStationNav"), crate = Thing("ItmStationNav");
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
            string kind = broken ? "damaged" : "whole";
            CondOwner board = Thing(n), like = Thing(broken ? stock + "Dmg" : stock);
            JsonCondOwner b = DataHandler.dictCOs[DataHandler.dictCOOverlays[n].strCOBase];
            Check(kind + ", loose: it can be picked up", b.aInteractions.Contains("PickupItem") && Passes(pick, board));
            Check("  the console takes it: allowed, room for it", box.AllowedCO(board) && box.CanFit(board, false, false, false));
            Check("  put in by the game's own routine, nothing is left over", box.AddCO(board) == null && Inside(box).Contains(board) && board.objCOParent == nav);
            Check("  its panel comes up: " + (broken ? "the damaged one, and not as working" : "working"), Chip.Has(nav, AirChip.Panel, true) && Chip.Has(nav, AirChip.Panel, false) == !broken && !Chip.In(nav));
            Check("  in the console: no job touches it, and it can be picked up out of it", !Passes("TCanBeDismantled", board) && !Passes("TIsUndamageableNotContained", board) && !Passes("TIsRepairableNotContained", board) && Passes(pick, board));
            Check("  taken out by the game's own routine", Out(box, board) && Inside(box).Count == 0 && !Chip.Has(nav, AirChip.Panel, true) && board.objCOParent == null);
            Check("  carried, it can be put down", Carried(drop, board));
            Give(board, "StatDamage", 1);
            Give(like, "StatDamage", 1);
            string bench = string.Join(", ", jobs.Values.Where(j => j.strActionCO == b.strName && j.CTThem != null && Passes(j.CTThem, board)).Select(j => j.strName).ToArray());
            Check("  on the bench, worn: " + (broken ? "mended" : "restored or taken apart") + ", and by the same jobs as Flight Dynamics", bench.Contains(broken ? "Repair" : "Undamage") && (broken || bench.Contains("Dismantle")) && bench == string.Join(", ", jobs.Values.Where(j => j.strActionCO == b.strName && j.CTThem != null && Passes(j.CTThem, like)).Select(j => j.strName).ToArray()), bench);
        }
        CondOwner[] full = Enumerable.Range(0, desk.nContainerWidth * desk.nContainerHeight).Select(i => Thing(item)).ToArray();
        Check("a full console takes no more", full.All(x => box.AddCO(x) == null) && !box.CanFit(Thing(item), false, false, false));

        DataHandler.dictLoot = new Dictionary<string, Loot>();
        Read(data, "loot", DataHandler.dictLoot);
        AirChip.Make(false, out sold);
        Check("with the shops setting off it is made and sold nowhere", sold == 0 && kiosks(item) == 0 && DataHandler.dictCOOverlays.ContainsKey(item));
    }

    private static bool Out(Container box, CondOwner co) { box.RemoveCOSimple(co); return true; }
    private static bool Carried(string test, CondOwner co)
    {
        Give(co, "IsCarried", 1);
        bool ok = Passes(test, co);
        co.mapConds.Remove("IsCarried");
        return ok;
    }

    private static void Places()
    {
        Console.WriteLine("The panel");
        List<KeyValuePair<string, Layout.Box>> all = new List<KeyValuePair<string, Layout.Box>> { new KeyValuePair<string, Layout.Box>("title", AirLayout.Title) };
        for (int i = 0; i < AirLayout.Labels.Length; i++) { all.Add(new KeyValuePair<string, Layout.Box>("label " + AirLayout.Labels[i], AirLayout.Label(i))); all.Add(new KeyValuePair<string, Layout.Box>("window " + AirLayout.Labels[i], AirLayout.Well(i))); }
        string wrong = "";
        for (int i = 0; i < all.Count; i++)
        {
            Layout.Box p = all[i].Value;
            if (p.X0 < (i == 0 ? 0 : 0.05f) || p.Y0 < 0.03f || p.X1 > (i == 0 ? 1 : 0.95f) || p.Y1 > 0.99f || p.X1 <= p.X0 || p.Y1 <= p.Y0) wrong += all[i].Key + " is off the edge ";
            for (int j = i + 1; j < all.Count; j++) { Layout.Box q = all[j].Value; if (p.X0 < q.X1 - 1e-5f && q.X0 < p.X1 - 1e-5f && p.Y0 < q.Y1 - 1e-5f && q.Y0 < p.Y1 - 1e-5f) wrong += all[i].Key + " over " + all[j].Key + " "; }
        }
        Check("nothing overlaps, runs off or lies on a screw", wrong == "" && AirLayout.Labels.Length == 2 * AirLayout.Rows, wrong);
        Check("the ram temperature is the last window, so leaving it out leaves no gap", AirLayout.Labels[AirLayout.Ram] == "Ram Temp" && AirLayout.Ram == AirLayout.Labels.Length - 1);
    }

    private static int Main(string[] args)
    {
        Harmony h = new Harmony("tests");
        h.Patch(AccessTools.Method(typeof(MathUtils), "Rand", new[] { typeof(float), typeof(float), typeof(MathUtils.RandType), typeof(string) }), new HarmonyMethod(typeof(AirTests).GetMethod("Least", Any)));     // Unity's dice
        h.Patch(AccessTools.Method(typeof(MathUtils), "Rand", new[] { typeof(double), typeof(double), typeof(MathUtils.RandType), typeof(string) }), new HarmonyMethod(typeof(AirTests).GetMethod("LeastD", Any)));
        foreach (string m in new[] { "Log", "LogWarning", "LogError" }) foreach (MethodInfo x in typeof(Debug).GetMethods().Where(x => x.Name == m)) h.Patch(x, new HarmonyMethod(typeof(AirTests).GetMethod("Quiet", Any)));
        JsonUserSettings kelvin = Blank<JsonUserSettings>();
        kelvin.strTemperatureUnit = "K";
        DataHandler.dictSettings = new Dictionary<string, JsonUserSettings> { ["UserSettings"] = kelvin };
        Sky(args[0]);
        Heights();
        Motion();
        Bodies();
        Places();
        Board(args[0]);
        Console.WriteLine(bad == 0 ? ran + " checks, all good" : bad + " of " + ran + " FAILED");
        return bad == 0 ? 0 : 1;
    }

    private static bool Quiet() { return false; }
    private static bool Least(ref float __result, float __0) { __result = __0; return false; }
    private static bool LeastD(ref double __result, double __0) { __result = __0; return false; }
}
