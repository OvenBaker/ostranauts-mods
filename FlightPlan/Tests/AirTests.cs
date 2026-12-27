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
using Ostranauts.ShipGUIs.NavStation;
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

    /// <summary>The size of the ships here, in km: ten tiles long, as the game counts it.</summary>
    private const double Size = 0.2;
    private static ShipSitu Situ() { ShipSitu s = new ShipSitu(); s.SetSize(10); return s; }

    /// <summary>A ship this far above a body's radius, at this angle round it, moving so against it (m/s: outward, along).</summary>
    private static Ship At(BodyOrbit b, double upKm, double outward = 0, double along = 0, double angle = 0.7)
    {
        Ship s = Blank<Ship>();
        typeof(Ship).GetFields(Any).First(f => f.FieldType == typeof(ShipSitu) && f.Name.Contains("objSS")).SetValue(s, Situ());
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
        double size = Size;
        foreach (object[] k in new[] {
            new object[] { "Venus", 50.0, 148.75, 340.5 }, new object[] { "Venus", 7.5, 6974.5, 696.5 },
            new object[] { "Titan", 22.5, 65.0, 67.5 }, new object[] { "Jupiter", 125.0, 1800.0, 313.0 }, new object[] { "Jupiter", 60.0, 3500.0, 426.0 } })
        {
            AirReading a = Of(At(Bo((string)k[0]), (double)k[1] - size), (string)k[0]);
            Check(k[0] + " at " + k[1] + " km: " + k[2] + " kPa, " + k[3] + " K", Near(a.Kpa, (double)k[2], (double)k[2] * 1e-3) && Near(a.TempK, (double)k[3], 0.1) && Near(a.AltitudeKm + 2 * size, (double)k[1], 0.01), Say(a));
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

    private static double Share(AirShare[] m, string gas) { return m.Where(x => x.Gas == gas).Sum(x => x.Share) * 100; }

    private static void Mixes()
    {
        Console.WriteLine("What the air is made of, shares by hand from the game's table");
        double size = Size;
        // Between two rows each gas goes its own straight way: at 50 km on Venus CO2 is half way from 190 to 96 of 148.75 kPa.
        foreach (object[] k in new[] {
            new object[] { "Venus", 50.0, "CO2 96.134, N2 3.529, H2SO4 0.336" }, new object[] { "Venus", 60.0, "CO2 96.232, N2 3.494, H2SO4 0.273" }, new object[] { "Venus", 80.0, "CO2 96.514, N2 3.486" },
            new object[] { "Titan", 22.5, "N2 93.000, CH4 7.000" }, new object[] { "Jupiter", 125.0, "NH3 100.000" }, new object[] { "Earth", 10.0, "N2 79.010, O2 20.950, CO2 0.040" } })
        {
            AirReading a = Of(At(Bo((string)k[0]), (double)k[1] - size), (string)k[0]);
            string[] want = ((string)k[2]).Split(new[] { ", " }, StringSplitOptions.None);
            Check(k[0] + " at " + k[1] + " km: " + k[2], a.Mix.Length == want.Length && Enumerable.Range(0, want.Length).All(i => want[i].Split(' ')[0] == a.Mix[i].Gas && Near(double.Parse(want[i].Split(' ')[1]), a.Mix[i].Share * 100, 0.002)), string.Join(", ", a.Mix.Select(m => m.Gas + " " + (m.Share * 100).ToString("0.000")).ToArray()));
        }
        BodyOrbit venus = Bo("Venus");
        string acid = string.Join(", ", new[] { 48.0, 52, 60, 64, 67, 69 }.Select(km => km + " km: " + Lines(At(venus, km - size)).Split('|')[AirLayout.Mix].Split(',').Last().Trim()).ToArray());
        Check("climbing out of Venus's acid cloud can be read off the panel", acid == "48 km: H2SO4 0.25%, 52 km: H2SO4 0.50%, 60 km: H2SO4 0.27%, 64 km: H2SO4 0.14%, 67 km: H2SO4 0.04%, 69 km: -", acid);
        AirReading edge = Of(At(venus, 345.5 - size), "Venus"), past = Of(At(venus, 346.2 - size), "Venus");
        Check("named down to the 0.05 kPa edge, dashes past it", edge.Mix != null && past.Mix == null);

        // If the game ever has air of four gases, three lines are no longer enough. Its gases are read off its own class, so a new one counts too.
        PropertyInfo[] gases = typeof(JsonAtmosphere).GetProperties().Where(f => f.PropertyType == typeof(float) && !new[] { "fTemp", "fMaxAltitude", "fMicrometeoroidChance" }.Contains(f.Name)).ToArray();
        Check("the names are the game's gases", new HashSet<string>(gases.Select(g => g.Name.Substring(1))).SetEquals(AirModel.Gases), string.Join(", ", gases.Select(g => g.Name).ToArray()));
        foreach (BodyOrbit b in sky.aBOs.Values.Where(b => b.aAtmospheres != null && b.aAtmospheres.Length > 0))
        {
            int most = 0;
            double out1 = 0, edgeKm = AirData.Of(b).EdgeKm;
            // Every row and the middle of every gap, where both rows' gases are there, and each kilometre besides.
            List<double> at = b.aAtmospheres.Select(l => (double)l.fMaxAltitude).ToList();
            at.AddRange(at.Zip(at.Skip(1), (x, y) => (x + y) / 2).ToArray());
            for (double km = b.fRadiusKM; km <= edgeKm; km++) at.Add(km);
            foreach (double km in at.Where(x => x <= edgeKm))
            {
                JsonAtmosphere g = b.GetAtmosphereAtDistance(km / Au);
                Dictionary<string, double> has = gases.ToDictionary(x => x.Name.Substring(1), x => (double)(float)x.GetValue(g, null));
                most = Math.Max(most, has.Values.Count(x => x > 0));
                AirShare[] m = AirData.Of(b).Mix(km);
                foreach (AirShare x in m) out1 = Math.Max(out1, Math.Abs(x.Share - has[x.Gas] / has.Values.Sum()));
                if (!m.SequenceEqual(m.OrderByDescending(x => x.Share)) || (has.Values.Count(x => x > 0) <= 3 && !Near(m.Sum(x => x.Share), 1, 1e-9))) out1 = 1;
            }
            Check(b.strName + ": never more than three gases above the edge pressure, and the shares are the game's", most <= AirModel.Shown && out1 < 1e-3, most + " at most, " + at.Count(x => x <= edgeKm) + " heights");
        }
    }

    /// <summary>What stock's Target Data writes under Point of Ref for this ship, by its own code.</summary>
    private static string[] TargetData(Ship s, string body)
    {
        s.objSS.strBOPORShip = body;
        CondOwner desk = Alive<CondOwner>();
        Set(desk, "_objShip", s);
        NavModTargetData stock = Alive<NavModTargetData>();
        Set(stock, "COSelf", desk);
        FieldInfo temp = typeof(NavModTargetData).GetField("tempData", Any);
        Array lines = Array.CreateInstance(temp.FieldType.GetElementType(), 15);
        for (int i = 0; i < lines.Length; i++) lines.SetValue(Activator.CreateInstance(temp.FieldType.GetElementType(), true), i);
        temp.SetValue(stock, lines);
        typeof(NavModTargetData).GetMethod("SetPointOfReferenceUI", Any).Invoke(stock, new object[] { false });
        return new[] { 1, 2, 3 }.Select(i => { object l = lines.GetValue(i); return (string)l.GetType().GetField("Data").GetValue(l); }).ToArray();
    }

    private static void Agree()
    {
        Console.WriteLine("Beside stock's Target Data, run on the same ship");
        Harmony h = new Harmony("target");
        foreach (MethodInfo m in typeof(Ship).GetMethods(Any).Where(m => m.Name == "IsDocked" && m.GetParameters().Length == 0)) h.Patch(m, new HarmonyMethod(typeof(AirTests).GetMethod("NotDocked", Any)));
        typeof(GUIOrbitDraw).GetField("_instance", Any).SetValue(null, Alive<GUIOrbitDraw>());
        foreach (object[] k in new[] { new object[] { "Venus", 50.0, 0.0, 37.0 }, new object[] { "Venus", 60.0, -180.0, 620.0 }, new object[] { "Titan", 80.0, 35.0, 1900.0 }, new object[] { "Jupiter", 300.0, -700.0, 21000.0 }, new object[] { "Venus", 0.1, 0.0, 5.0 } })
        {
            Ship s = At(Bo((string)k[0]), (double)k[1], (double)k[2], (double)k[3], (string)k[0] == "Jupiter" ? 4.0 : 0.7);
            foreach (double tiles in new[] { 10.0, 60 })
            {
                s.objSS.SetSize((int)tiles);
                string[] td = TargetData(s, (string)k[0]), ours = Lines(s).Split(new[] { " | " }, StringSplitOptions.None);
                Check(k[0] + ", " + k[1] + " km, size " + s.objSS.Size + " m: ALTITUDE is its RNG and AIRSPEED its VREL", ours[0] == td[0] && Same(ours[1], td[2]) && Same(ours[4], td[1]), "RNG " + td[2] + ", VREL " + td[1] + "; ours " + ours[1] + ", " + ours[4]);
            }
        }
        typeof(GUIOrbitDraw).GetField("_instance", Any).SetValue(null, null);
    }

    /// <summary>The same words, the last digit at most one out: Target Data rounds its distance to a float on the way.</summary>
    private static bool Same(string a, string b)
    {
        string[] x = a.Split(' '), y = b.Split(' ');
        return x.Length == 2 && y.Length == 2 && x[1] == y[1] && Near(double.Parse(x[0]), double.Parse(y[0]), 0.0101);
    }
    private static bool NotDocked(ref bool __result) { __result = false; return false; }

    // ------------------------------------------------------------- motion

    /// <summary>Ad Aspera with the settings its reading of the air needs, as it is before Flight Plan loads.</summary>
    private static void AdAsperaOn()
    {
        Assembly ad = typeof(AdAspera.OrbitFrame).Assembly;
        Type plugin = ad.GetType("AdAspera.Plugin", true);
        plugin.GetField("Log", Any).SetValue(null, Said());
        Setting(plugin, "AtmoEnabled", true);
        Setting(plugin, "BrakingHeat", 1.0);
        Setting(plugin, "Convection", 10.0);
    }

    private static void Motion()
    {
        Console.WriteLine("Climb rate and airspeed");
        Assembly ad = typeof(AdAspera.OrbitFrame).Assembly;
        double size = Size;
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
            if (b.strName == "Luna") { Check("  no air: height and climb stand, the rest is blank", double.IsNaN(a.Airspeed) && double.IsNaN(a.Kpa) && double.IsNaN(a.TempK) && double.IsNaN(a.AboveAirKm) && Near(a.AltitudeKm, 100 - size, 0.01) && a.Mix == null, Say(a)); continue; }
            s.objSS.vAccDrag = new Vector2(1e-12f, 0f);
            object o = ad.GetType("AdAspera.Outside", true).GetMethod("For", Any).Invoke(null, new object[] { s });
            double speed = (double)o.GetType().GetField("Speed").GetValue(o), kpa = (double)o.GetType().GetField("Pressure").GetValue(o), driving = (double)o.GetType().GetField("Driving").GetValue(o);
            Check("  airspeed, pressure and temperature agree with Ad Aspera's", Near(a.Airspeed, speed, speed * 1e-3 + 0.1) && Near(a.Kpa, kpa, kpa * 1e-3), a.Airspeed.ToString("0.0") + " against " + speed.ToString("0.0") + " m/s, " + a.Kpa.ToString("0.00") + " against " + kpa.ToString("0.00") + " kPa");
            bool hot;
            string gases;
            string[] line = AirPanel.Lines(s, out hot, out gases);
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

    private static string Lines(Ship s)
    {
        bool hot;
        string gases;
        string[] l = AirPanel.Lines(s, out hot, out gases), n = gases.Split('\n'), p = l[AirLayout.Mix].Split('\n');
        if (n.Length != 3 || p.Length != 3) Check("the mix has three lines", false);
        l[AirLayout.Mix] = string.Join(", ", n.Select((g, i) => g == "-" ? "-" : g + " " + p[i]).ToArray());
        return string.Join(" | ", l);
    }

    private static void Bodies()
    {
        Console.WriteLine("Which body, and a ship that is held");
        BodyOrbit jupiter = Bo("Jupiter"), metis = Bo("Metis");
        double toward = Math.Atan2(metis.dYReal - jupiter.dYReal, metis.dXReal - jupiter.dXReal);
        Ship under = At(jupiter, 100, angle: toward), far = At(jupiter, 90, angle: toward + Math.PI);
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
        typeof(Ship).GetFields(Any).First(f => f.FieldType == typeof(ShipSitu) && f.Name.Contains("objSS")).SetValue(docked, Situ());
        docked.objSS.vPosx = city.dXReal; docked.objSS.vPosy = city.dYReal; docked.objSS.vVelX = city.dVelX; docked.objSS.vVelY = city.dVelY;
        docked.objSS.bBOLocked = true;
        a = Of(docked, "Venus");
        Check("held at Long Beach: Venus's air about 50 km up, no climb, no airspeed", Near(a.AltitudeKm, 50.05, 0.01) && a.Kpa > 130 && a.Kpa < 160 && Near(a.Climb, 0, 0.5) && double.IsNaN(a.Airspeed), Lines(docked));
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
        Check("no ship: dashes, never noughts", Lines(null) == "- | - | - | - | - | - | - | - | -, -, -", Lines(null));
        Ship diver = At(venus, 60, -180, 620);
        diver.objSS.vAccDrag = new Vector2(1e-12f, 0f);
        string dive = Lines(diver), above = Lines(At(venus, 360, 12.34, 7000)), luna = Lines(At(Bo("Luna"), 100, 0, 1600));
        Check("a dive at Venus", dive == "Venus | 59.80 km | -285.63 km | -180 m/s | " + MathUtils.GetDistUnits(Of(diver, "Venus").Airspeed * Metre) + "/s | 445.16K | 91.23 kPa | 268.03K | CO2 96%, N2 3.5%, H2SO4 0.27%", dive);
        Check("just above the air: dashes for the air alone", above == "Venus | 359.80 km | +14.37 km | +12.3 m/s | - | - | - | - | -, -, -", above);
        Check("a moon with no air", luna == "Luna | 99.80 km | - | 0.0 m/s | - | - | - | - | -, -, -", luna);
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
        for (int side = 0; side < 2; side++) { Layout.Box m = AirLayout.MixPart(side == 1); if (m.X0 < 0 || m.X1 > 1 || m.Y0 < 0 || m.Y1 > 1) wrong += "mix off its window "; }
        Check("nothing overlaps, runs off or lies on a screw", wrong == "" && AirLayout.Mix == AirLayout.Labels.Length - 1, wrong);
        Check("the ram temperature is the last on its side, so leaving it out leaves no hole", AirLayout.Labels[AirLayout.Ram] == "Ram Temp" && AirLayout.Ram == AirLayout.Rows - 1);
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
        mono_add_internal_call("UnityEngine.Object::GetOffsetOfInstanceIDInCPlusPlusObject", Marshal.GetFunctionPointerForDelegate(Offset));
        native = Marshal.AllocHGlobal(64);
        for (int i = 0; i < 64; i++) Marshal.WriteByte(native, i, 0);
        AdAsperaOn();
        Sky(args[0]);
        Heights();
        Mixes();
        Motion();
        Agree();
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
