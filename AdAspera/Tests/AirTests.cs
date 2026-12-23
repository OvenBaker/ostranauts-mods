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

        // 14.5 The nav map's band, and a drop from Torchship's entry point: 3 km over the top of the air, straight down, no engines.
        var rings = (Func<string, double, JsonAtmosphere[], JsonAtmosphere[]>)Delegate.CreateDelegate(typeof(Func<string, double, JsonAtmosphere[], JsonAtmosphere[]>), mod.GetType("AdAspera.MapAirPatch", true).GetMethod("Rings", any));
        MethodInfo below = model.GetMethod("Below", any);
        Func<string, double> topOf = b => (double)below.Invoke(find.Invoke(null, new object[] { b }), new object[] { 1e-6 });
        foreach (string name in known)
        {
            JsonSpawnBodyOrbit b = sys.aSpawnBodies.First(x => x.strName == name);
            JsonAtmosphere[] r = rings(name, b.fRadiusKM, b.aAtmosphericValues);
            var solid = r.Where(x => { object[] a = { x, 0.0 }; ours.Invoke(null, a); return (double)a[1] > 0; }).ToArray();
            check(Math.Abs(solid.Max(x => x.fMaxAltitude) - b.fRadiusKM - topOf(name)) < 0.1, name + ": the map's band should end at the top of the air");
            check(r.Zip(r.Skip(1), (x, y) => y.fMaxAltitude > x.fMaxAltitude).All(x => x), name + ": the map's rings should go up in order");
            check(r.Max(x => x.fMicrometeoroidChance) == b.aAtmosphericValues.Max(x => x.fMicrometeoroidChance), name + ": micrometeoroid rings should stay");
            Console.WriteLine("  " + name + ": the map's band of air ends " + topOf(name).ToString("0") + " km up (the game's: " + (b.aAtmosphericValues.Where(x => x.GetTotalKPA() > 0).Max(x => x.fMaxAltitude) - b.fRadiusKM).ToString("0") + ")");
        }
        foreach (string name in new[] { "Venus", "Mars" })
            foreach (double dragPerMass in new[] { 33.6 / 55596, 30.0 / 5273 })
            {
                JsonSpawnBodyOrbit b = sys.aSpawnBodies.First(x => x.strName == name);
                double floor = name == "Venus" ? 50.2 : 1.5, km = topOf(name) + 3, v2 = 0, most = 0, fast = 0;
                while (km > floor)
                {
                    double d = Math.Min(2000, 0.5 * air(name, km)[2] * v2 * v2 * dragPerMass), rr = (b.fRadiusKM + km) * 1000;
                    most = Math.Max(most, d / 9.81); v2 += (G * b.fMassKG / rr / rr - d) * 0.05; km -= v2 * 0.05 / 1000; fast = Math.Max(fast, v2);
                }
                Console.WriteLine("  Drop from " + (topOf(name) + 3).ToString("0") + " km over " + name + ", drag " + dragPerMass.ToString("0.0e0") + " m2/kg: top speed " + fast.ToString("0") + " m/s, " + most.ToString("0.0") + " g at most, arrives at " + v2.ToString("0") + " m/s");
                check(most < 4.2, name + ": a drop from the entry point peaks at " + most.ToString("0.0") + " g");
            }

        // 14.6 The game's heights (RealHeights off): smooth, the game's own at its own heights, and Torchship's drop from 50 km over the top.
        var smooth = (Func<BodyOrbit, double, JsonAtmosphere, JsonAtmosphere>)Delegate.CreateDelegate(typeof(Func<BodyOrbit, double, JsonAtmosphere, JsonAtmosphere>), mod.GetType("AdAspera.SmoothAir", true).GetMethod("At", any));
        var smoothEdge = (Func<BodyOrbit, double, double>)Delegate.CreateDelegate(typeof(Func<BodyOrbit, double, double>), mod.GetType("AdAspera.SmoothAir", true).GetMethod("Edge", any));
        Func<BodyOrbit, double, JsonAtmosphere> sm = (bo, km) => { double d = (bo.fRadiusKM + km) / KmPerAU; return smooth(bo, d, bo.GetAtmosphereAtDistance(d)); };
        foreach (string name in known)
        {
            BodyOrbit bo = body0(sys.aSpawnBodies.First(b => b.strName == name));
            JsonAtmosphere[] a = bo.aAtmospheres;
            int last = Array.FindLastIndex(a, x => x.GetTotalKPA() > 0), rises = 0, steps = 0, thicker = 0;
            for (int i = 0; i < last; i++)
                check(Math.Abs(sm(bo, a[i].fMaxAltitude - bo.fRadiusKM).GetTotalKPA() / a[i].GetTotalKPA() - 1) < 0.01, name + ": smooth air should be the game's own at its own height " + i);
            double end = a[last].fMaxAltitude - bo.fRadiusKM, was = sm(bo, 0).GetTotalKPA();
            for (double km = 0.25; km < end - 0.3; km += 0.25)
            {
                double p = sm(bo, km).GetTotalKPA();
                if (p > was * 1.0001) rises++;
                if (p < was * 0.90) steps++;
                if (p > bo.GetAtmosphereAtDistance((bo.fRadiusKM + km) / KmPerAU).GetTotalKPA() * 1.001) thicker++;
                was = p;
            }
            double left = GasContainer.GetGasDensity(sm(bo, end - 0.01));
            double from = smoothEdge(bo, 0) * KmPerAU - bo.fRadiusKM;
            Console.WriteLine("  " + name + ", smooth at the game's heights: ends " + end.ToString("0") + " km up at " + left.ToString("0.0e0") + " kg/m3 (the game: " + GasContainer.GetGasDensity(a[last]).ToString("0.0e0") + "); coasting ships let go at " + from.ToString("0") + " km");
            check(rises == 0 && steps == 0 && thicker == 0, name + ": smooth air rises " + rises + ", steps " + steps + ", thicker than the game's " + thicker);
            check(left < 1.1e-5 && sm(bo, end + 1).GetTotalKPA() == 0f, name + ": smooth air should run out to next to nothing at the top");
            check(from > 0 && from <= end && Math.Abs(sm(bo, from).GetTotalKPA() - 0.05) < 0.002, name + ": the edge for coasting ships should be at 0.05 kPa");
        }
        venus = body0(v);
        foreach (var s in new[] { new { N = "J-SLA (55.6 t)", K = 33.6 / 55596 }, new { N = "Squall", K = 30.0 / 5273 }, new { N = "Sundancer", K = 12.0 / 1073 }, new { N = "Squall + 20 t", K = 30.0 / 25273 } })
        {
            double km = 400, vel = 0, most = 0, fast = 0;
            while (km > 50.2)
            {
                double d = Math.Min(2000, 0.5 * GasContainer.GetGasDensity(sm(venus, km)) * vel * vel * s.K), r = (v.fRadiusKM + km) * 1000;
                most = Math.Max(most, d / 9.81); vel += (G * v.fMassKG / r / r - d) * 0.05; km -= vel * 0.05 / 1000; fast = Math.Max(fast, vel);
            }
            Console.WriteLine("  Smooth air, drop from 400 km over Venus, " + s.N + ": top speed " + fast.ToString("0") + " m/s, " + most.ToString("0.0") + " g at most, arrives at " + vel.ToString("0") + " m/s");
            check(most < 4.0, s.N + ": a drop from 400 km in smooth air peaks at " + most.ToString("0.0") + " g");
        }
        foreach (var s in ships)
        {
            double high = 0, own = 0;
            for (double km = 50; km < 350; km += 0.25)
            {
                double r = (v.fRadiusKM + km) * 1000.0, need = Math.Max(0.1, G * v.fMassKG / (r * r) / (s.S * 1000.0 / s.M));
                if (rotor(sm(venus, km).GetTotalKPA() / 100.0, 0.7) >= need) high = km;
                if (Math.Min(1.5, venus.GetAtmosphereAtDistance((v.fRadiusKM + km) / KmPerAU).GetTotalKPA() / 100.0) >= need) own = km;
            }
            Console.WriteLine("  Smooth air, " + s.N + ": rotors in auto hold it up to " + high.ToString("0") + " km above Venus (the game: " + own.ToString("0") + ")");
            check(Math.Abs(high - own) < 16, s.N + ": ceiling " + high.ToString("0") + " against the game's " + own.ToString("0"));
        }
    }
}
