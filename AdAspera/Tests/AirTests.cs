using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

// 14. Real air (Ad Aspera 0.15.0). Alone: orbit-tests.sh air
//     The game's own star system data and BodyOrbit, with the mod's code from the DLL.
//     14.1 The measured profiles: always thinner going up, no steps, and the rows themselves come back.
//     14.2 What the game is handed: the gases add up to the measured pressure in the game's own mix, the density is the
//          measured one, and a body the mod does not know keeps the game's own air.
//     14.3 Stations: every one not on the ground or in the clouds stays clear of the air at the lowest point of its orbit.
//     14.4 Lift rotors: the game's own at and above 100 kPa, no step there, and how high the game's rotor ships can hover.
internal static class AirTests
{
    private const double KmPerAU = 149597872.0, G = 6.674080038626684E-11;

    internal static void Run(Assembly mod, Action<bool, string> check)
    {
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
        Console.WriteLine("Real air: measured profiles in place of the game's straight lines.");
        Type model = mod.GetType("AdAspera.AirModel", true), sampleType = model.GetNestedType("Sample", any);
        MethodInfo find = model.GetMethod("For", any), at = model.GetMethod("At", any);
        FieldInfo pressure = sampleType.GetField("Pressure", any), temp = sampleType.GetField("Temp", any), density = sampleType.GetField("Density", any);
        Func<string, double, double[]> air = (body, km) =>
        {
            object s = at.Invoke(find.Invoke(null, new object[] { body }), new object[] { km });
            return new[] { (double)pressure.GetValue(s), (double)temp.GetValue(s), (double)density.GetValue(s) };
        };
        var real = (Func<BodyOrbit, double, JsonAtmosphere, JsonAtmosphere>)Delegate.CreateDelegate(typeof(Func<BodyOrbit, double, JsonAtmosphere, JsonAtmosphere>),
            mod.GetType("AdAspera.RealAirPatch", true).GetMethod("Real", any));
        var edge = (Func<BodyOrbit, double, double>)Delegate.CreateDelegate(typeof(Func<BodyOrbit, double, double>), mod.GetType("AdAspera.RealAirEdgePatch", true).GetMethod("Edge", any));
        var rotor = (Func<double, double, double>)Delegate.CreateDelegate(typeof(Func<double, double, double>), model.GetMethod("Rotor", any));
        MethodInfo ours = mod.GetType("AdAspera.RealDensityPatch", true).GetMethod("Prefix", any);

        string data = Path.Combine(Environment.GetEnvironmentVariable("GAME"), "Ostranauts_Data/StreamingAssets/data/star_systems/star_system.json");
        JsonStarSystemSave sys = LitJson.JsonMapper.ToObject<JsonStarSystemSave[]>(File.ReadAllText(data))[0];
        Func<JsonSpawnBodyOrbit, BodyOrbit> body0 = b => new BodyOrbit(b.strName, 0, 0, 0, 0, 1, b.fRadiusKM, b.fMassKG, 0, null) { aAtmospheres = b.aAtmosphericValues };
        string[] known = { "Venus", "Earth", "Mars", "Jupiter", "Saturn", "Uranus", "Neptune", "Titan" };

        // 14.1
        foreach (string name in known)
        {
            double[] was = air(name, 0);
            int up = 0, step = 0;
            for (double km = 0.05; km < 2000; km += 0.05)
            {
                double[] now = air(name, km);
                if (now[0] > was[0] || now[2] > was[2]) up++;
                if (was[2] > 1e-12 && now[2] < was[2] * 0.97) step++;
                if (double.IsNaN(now[0] + now[1] + now[2]) || now[1] < 40 || now[1] > 1100) up++;
                was = now;
            }
            check(up == 0, name + ": the air should thin steadily with height (" + up + " places)");
            check(step == 0, name + ": the air should have no steps (" + step + ")");
        }
        check(Math.Abs(air("Venus", 50)[0] - 100) < 1e-6 && Math.Abs(air("Earth", 20)[2] - 0.0889) < 1e-9 && Math.Abs(air("Jupiter", 150)[1] - 165) < 1e-6, "a row should come back as it stands");

        // 14.2
        foreach (string name in known)
        {
            BodyOrbit bo = body0(sys.aSpawnBodies.First(b => b.strName == name));
            int off = 0, mix = 0, dense = 0;
            for (double km = 1; km < 1500; km += 7)
            {
                double d = (bo.fRadiusKM + km) / KmPerAU;
                double[] a = air(name, d * KmPerAU - bo.fRadiusKM);
                JsonAtmosphere stock = bo.GetAtmosphereAtDistance(d), got = real(bo, d, stock);
                if (a[0] > 1.1e-7 && Math.Abs(got.GetTotalKPA() / a[0] - 1) > 1e-4) off++;
                if (a[0] < 0.9e-7 && got.GetTotalKPA() != 0f) off++;
                if (stock.GetTotalKPA() > 0 && got.GetTotalKPA() > 0 && Math.Abs(got.fCO2 / got.GetTotalKPA() - stock.fCO2 / stock.GetTotalKPA()) > 1e-4) mix++;
                object[] args = { got, 0.0 };
                if ((bool)ours.Invoke(null, args) || Math.Abs((double)args[1] - a[2]) > 1e-9 * a[2]) dense++;
            }
            check(off == 0, name + ": the gases should add up to the measured pressure (" + off + ")");
            check(mix == 0, name + ": the gas mix should be the game's (" + mix + ")");
            check(dense == 0, name + ": the density should be the measured one (" + dense + ")");
        }
        BodyOrbit venus = body0(sys.aSpawnBodies.First(b => b.strName == "Venus"));
        venus.strName = "Another mod's planet";
        JsonAtmosphere kept = venus.GetAtmosphereAtDistance(6100 / KmPerAU);
        check(ReferenceEquals(real(venus, 6100 / KmPerAU, kept), kept) && edge(venus, 5.0) == 5.0, "a body the mod does not know should keep the game's own air");
        object[] plain = { kept, 0.0 };
        check((bool)ours.Invoke(null, plain), "the game's own air should keep the game's own density");

        // 14.3
        double sun = sys.aSpawnBodies.First(b => b.strName == "Sol").fMassKG;
        Console.WriteLine("  Lowest point of each station that orbits a body with air, and where that air starts to slow a ship:");
        int seen = 0;
        foreach (JsonSpawnStation st in sys.aSpawnStations)
        {
            JsonSpawnBodyOrbit b = sys.aSpawnBodies.FirstOrDefault(x => x.strName == st.strNameParent);
            if (b == null || find.Invoke(null, new object[] { b.strName }) == null || st.Orbit == JsonSpawnStation.OrbitType.GROUND) continue;
            double low = st.fPeriapsisAU, years = st.Orbit == JsonSpawnStation.OrbitType.GEO ? b.fRotationPeriodDays * 86400.0 / 31556926.0 : st.fOrbitalPeriodYears;
            if (st.Orbit != JsonSpawnStation.OrbitType.EX) low = Math.Pow(years, 2.0 / 3.0) * Math.Pow(b.fMassKG / sun, 1.0 / 3.0) * (1 - st.fEccentricity);
            double km = low * KmPerAU - b.fRadiusKM;
            BodyOrbit bo = body0(b);
            double top = edge(bo, 0) * KmPerAU - b.fRadiusKM;
            bool cloud = b.strName == "Venus" && km < 60;          // the cloud stations are meant to be in the air
            Console.WriteLine("    " + st.strName + " (" + b.strName + "): " + km.ToString("0") + " km; air from " + top.ToString("0") + " km" + (cloud ? "; cloud station" : "") + "; density there " + air(b.strName, km)[2].ToString("0.0e0"));
            if (cloud) continue;
            seen++;
            check(km > top + 50, st.strName + " dips to " + km.ToString("0") + " km, into or near the air of " + b.strName + " (" + top.ToString("0") + " km)");
        }
        check(seen >= 5, "only " + seen + " orbiting stations were found");

        // 14.4
        check(rotor(1.0, 0.3) == 1.0 && rotor(1.5, 0.3) == 1.5 && rotor(9, 0.3) == 1.5 && rotor(0, 0.3) == 0 && Math.Abs(rotor(0.9999999, 0.3) - 1) < 1e-6, "rotors should be the game's own from 100 kPa up, with no step below it");
        check(rotor(0.4, 1.0) == 0.4, "a power of 1 should be the game's own rule");
        JsonSpawnBodyOrbit v = sys.aSpawnBodies.First(b => b.strName == "Venus");
        var ships = new[] { new { N = "Squall", S = 900.0, M = 5273.0 }, new { N = "Ostrich A8R", S = 1350.0, M = 4938.0 }, new { N = "Sundancer", S = 450.0, M = 1073.0 }, new { N = "Squall + 20 t", S = 900.0, M = 25273.0 } };
        foreach (var s in ships)
        {
            double high = 0;
            for (double km = 0; km < 300; km += 0.25)
            {
                double r = (v.fRadiusKM + km) * 1000.0;
                if (s.S * 1000.0 / s.M * rotor(air("Venus", km)[0] / 100.0, 0.3) >= G * v.fMassKG / (r * r)) high = km;
            }
            Console.WriteLine("  " + s.N + " can hover up to " + high.ToString("0") + " km above Venus");
            check(high > 70 && high < 125, s.N + "'s ceiling over Venus is " + high.ToString("0") + " km");
        }
    }
}
