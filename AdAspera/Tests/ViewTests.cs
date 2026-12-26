using System;
using System.IO;
using System.Linq;
using System.Reflection;

// 15. Planet views (Ad Aspera 0.16.0). Alone: orbit-tests.sh views
//     The arithmetic behind the picture, from the DLL. What the game draws with it can only be seen in the game.
//     15.1 The pictures are in the DLL. 15.2 Coming down: the planet only grows, nothing jumps, each view gives way to the next
//     where neither shows an edge. 15.3 The light: from the sun's side, dark on the other, and a lit ring with the sun behind.
//     15.4 Air and light (0.17.0), on the game's own bodies and air: no jump at any height or hour, no change at the height
//     where the game swaps its lights, each world's own colours. 15.5 Moonlight and bare sunlight. 15.7 No sunlight in the ship editor.
internal static class ViewTests
{
    internal static void Run(Assembly mod, Action<bool, string> check)
    {
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
        Console.WriteLine("Planet views: size, hand-over and light.");
        Type scene = mod.GetType("AdAspera.PlanetScene", true), bodyType = scene.GetNestedType("Body", any);
        MethodInfo lay = scene.GetMethod("Lay", any), light = scene.GetMethod("Light", any), rings = scene.GetMethod("Rings", any), stale = scene.GetMethod("Stale", any);
        Func<object, string, double> f = (s, n) => (double)scene.GetField(n, any).GetValue(s);
        Func<object, string, object> of = (b, n) => bodyType.GetField(n, any).GetValue(b);
        const double pixel = 1.0 / 1920;
        foreach (object b in (Array)scene.GetField("Bodies", any).GetValue(null))
        {
            string name = (string)of(b, "Name");
            foreach (string picture in new[] { "Globe", "Low" })
                using (var s = mod.GetManifestResourceStream((string)of(b, picture))) check(s != null && s.Length > 20000, name + ": the picture should be in the DLL: " + picture);
            bool air = (double)of(b, "AirKm") > 0, ground = (bool)of(b, "Ground");
            string images = Path.Combine(Environment.GetEnvironmentVariable("GAME"), "Ostranauts_Data/StreamingAssets/images");
            foreach (string stock in ((string[])of(b, "Clouds")).Concat((string[])of(b, "Rocks")).Concat(new[] { (string)of(b, "Sky") })) check(File.Exists(Path.Combine(images, stock)), name + ": the game should have " + stock);
            JsonSpawnBodyOrbit its = Worlds().FirstOrDefault(x => x.strName == name);
            check(its != null && Math.Abs(its.fRadiusKM - (double)of(b, "RadiusKm")) < 1 && (of(b, "Parent") == null || (its.strNameParent ?? "Sol") == (string)of(b, "Parent")) && (its.strParallax != null && its.strGravParallax != null || of(b, "Parent") != null), name + ": the game should have this world, at this size, with backdrops of its own unless it is one we add");
            double LowR = (double)of(b, "LowR"), LowCy = (double)of(b, "LowCy");
            foreach (double aspect in new[] { 16.0 / 9, 16.0 / 10, 4.0 / 3, 21.0 / 9 })
                foreach (bool real in new[] { false, true })
                {
                    string at = name + ", screen " + aspect.ToString("0.00") + (real ? ", real heights" : "") + ": ";
                    double half = 0.5 * Math.Sqrt(1 + 1 / (aspect * aspect)), low = (double)of(b, real ? "RealHazeLow" : "HazeLow");
                    object was = null; int shrink = 0, jump = 0, gap = 0, bad = 0, back = 0;
                    for (double km = 6e6; km > Math.Min(1, 0.002 * (double)of(b, "RadiusKm")); km *= 0.998)
                    {
                        object s = lay.Invoke(null, new object[] { b, km, aspect, real, 1.0, 0.0, 0.5 });
                        double R = f(s, "R"), Cy = f(s, "Cy"), blend = f(s, "LowBlend"), veil = f(s, "Veil"), cloud = f(s, "Cloud");
                        if (double.IsNaN(R + Cy + blend + veil + cloud)) bad++;
                        if (was != null)
                        {
                            if (R < f(was, "R") - 1e-12) shrink++;
                            if (Math.Abs((Cy + R) - (f(was, "Cy") + f(was, "R"))) > 0.01 || Math.Abs(blend - f(was, "LowBlend")) > 0.05 || Math.Abs(veil - f(was, "Veil")) > 0.05 || Math.Abs(cloud - f(was, "Cloud")) > 0.05) jump++;
                            if (blend < f(was, "LowBlend") - 1e-9 || veil < f(was, "Veil") - 1e-9 || cloud < f(was, "Cloud") - 1e-9) back++;
                        }
                        // The low-orbit picture has sides: they must be off the screen at every heading for as long as it can be seen.
                        if (blend > 0 && veil < 0.9 && 0.5 / LowR * R < half - 0.02) gap++;
                        if (cloud > 0 && blend < 1) bad++;
                        if (km <= low && (cloud < 1 || veil < 1)) bad++;
                        was = s;
                    }
                    check(shrink == 0, at + "the planet should only grow on the way down (" + shrink + ")");
                    check(jump == 0, at + "nothing should jump (" + jump + ")");
                    check(back == 0, at + "no view should come back once left (" + back + ")");
                    check(gap == 0, at + "the low-orbit picture's sides should never show (" + gap + ")");
                    check(bad == 0, at + "each view should have taken over in time (" + bad + ")");
                }
            float[] shade = new float[3], glow = new float[4];
            Func<object, double, double, double, double[]> see = (s, rho, x, y) => { light.Invoke(s, new object[] { b, pixel, rho, x, y, shade, glow }); return new double[] { shade[1], glow[3], shade[0], shade[2] }; };
            foreach (double km in new[] { 100000.0, 11300, 1200, 448 }.Select(v => v * (double)of(b, "RadiusKm") / 6052))
            {
                object side = lay.Invoke(null, new object[] { b, km, 1.78, false, 1.0, 0.0, 0.0 }), noon = lay.Invoke(null, new object[] { b, km, 1.78, false, 1.0, 0.0, 1.0 }), night = lay.Invoke(null, new object[] { b, km, 1.78, false, 1.0, 0.0, -1.0 });
                string at = name + " from " + km + " km: ";
                check(see(side, 0.9, 1, 0)[0] > 1.8 * see(side, 0.9, -1, 0)[0], at + "the side towards the sun should be the bright one");
                check(see(noon, 0.3, 0, 1)[0] > 0.9, at + "it should be bright with the sun behind the ship");
                check(see(night, 0.3, 0, 1)[0] < 0.15 && see(night, 0.3, 0, 1)[0] > 0.06, at + "night should be dark, but not black");
                double[] r = (double[])rings.Invoke(side, new object[] { b, pixel });
                int order = 0;
                for (int i = 1; i < r.Length; i++) if (!(r[i] > r[i - 1])) order++;
                check(order == 0 && r[0] == 0 && r[r.Length - 1] > 1, at + "the rings should go outwards");
                check(see(noon, r[r.Length - 1], 1, 0)[1] == 0, at + "the glow should end before the drawing does");
                if (!air) check(see(noon, 1.0, 1, 0)[1] == 0 && see(night, 1.0, 1, 0)[1] == 0, at + "a world without air should have no glow round it");
                else {
                double alt = km * 6052 / (double)of(b, "RadiusKm"), ring = alt > 50000 ? 0.6 : alt > 5000 ? 0.25 : 0.15;        // close in, the planet hides more of the lit haze
                check(see(night, 1.0, 1, 0)[1] > ring && see(night, 1.0, -1, 0)[1] > ring, at + "with the sun behind it the planet should wear a whole ring");
                }
                int steps = 0; double before = -1;
                for (double a = 0; a <= Math.PI; a += 0.01) { double v = see(side, 0.95, Math.Cos(a), Math.Sin(a))[0]; if (before >= 0 && (v > before + 1e-6 || before - v > 0.03)) steps++; before = v; }
                check(steps == 0, at + "day should fade into night without a step (" + steps + ")");
                check(!(bool)stale.Invoke(side, new[] { side }) && (bool)stale.Invoke(side, new[] { noon }) && (bool)stale.Invoke(side, new object[] { null }), at + "the light should be worked out again when the sun has moved, and only then");
            }
        }
        // 15.8 A moon's planet behind it: every moon has one, and is met as a dot, far enough from the planet for that to be a whole globe.
        int moons = 0;
        foreach (object b in (Array)scene.GetField("Bodies", any).GetValue(null))
        {
            object planet = scene.GetMethod("Behind", any).Invoke(null, new[] { b });
            JsonSpawnBodyOrbit its = Worlds().First(x => x.strName == (string)of(b, "Name"));
            string parent = its.strNameParent ?? "Sol";
            check((planet != null) == (parent != "Sol") && (planet == null || (string)of(planet, "Name") == parent), its.strName + ": its planet, and only a planet, should be drawn behind it");
            if (planet == null) continue;
            moons++;
            JsonSpawnBodyOrbit over = Worlds().First(x => x.strName == parent);
            double r = (double)of(b, "RadiusKm"), reach = (double)of(b, "Reach") * r, big = (double)of(planet, "RadiusKm");
            double orbit = Math.Pow(6.674e-11 * over.fMassKG * Math.Pow(its.fOrbitalPeriodYears * 31557600.0 / (2 * Math.PI), 2), 1 / 3.0) / 1000;      // km
            check(reach < 0.8 * orbit, its.strName + ": it should not take over right across to its planet (" + reach.ToString("0") + " of " + orbit.ToString("0") + " km)");
            check(f(lay.Invoke(null, new object[] { b, reach, 2.39, false, 1.0, 0.0, 0.5 }), "R") < 0.006, its.strName + ": it should come into view as a dot");
            object back = lay.Invoke(null, new object[] { planet, orbit - reach - big, 1.33, false, 1.0, 0.0, 0.5 });
            check(f(back, "LowBlend") == 0 && f(back, "Veil") == 0 && f(back, "R") < 0.35, its.strName + ": the planet behind should be a whole globe");
        }
        check(moons >= 25, "there should be moons (" + moons + ")");
        SaturnsRings(scene, lay, check, any);
        Lumps(scene, lay, check, any);
        Lights(mod, check);
    }

    private static JsonSpawnBodyOrbit[] Worlds()
    {
        string data = Path.Combine(Environment.GetEnvironmentVariable("GAME"), "Ostranauts_Data/StreamingAssets/data/star_systems/star_system.json");
        return LitJson.JsonMapper.ToObject<JsonStarSystemSave[]>(File.ReadAllText(data))[0].aSpawnBodies;
    }

    // 15.9 Lumpy moons: the outline follows the mask and covers it, and evens out into ground without a jump before the close-up view shows.
    private static void Lumps(Type scene, MethodInfo lay, Action<bool, string> check, BindingFlags any)
    {
        MethodInfo outline = scene.GetMethod("Outline", any), swell = scene.GetMethod("Swell", any);
        Func<Func<double, double, double>, double[]> of = m => (double[])outline.Invoke(null, new object[] { m });
        double[] ball = of((x, y) => x * x + y * y < 0.64 ? 1 : 0), bean = of((x, y) => x * x / 0.81 + y * y / 0.25 < 1 ? 1 : 0), low = of((x, y) => y > 0 && x * x + y * y < 0.81 || x * x + y * y < 0.09 ? 1 : 0);
        check(ball.All(o => o >= 0.8 && o < 0.82) && Math.Abs((double)swell.Invoke(null, new object[] { ball }) - 1.235) < 0.02, "a ball should have a ball's outline, at its true size");
        check(Math.Abs(bean[0] - 0.91) < 0.01 && Math.Abs(bean[bean.Length / 4] - 0.51) < 0.01, "an oval should be long one way and short the other");
        check(low[low.Length / 4] > 0.89 && low[3 * low.Length / 4] < 0.33, "down in the picture should be down in the outline");
        int lumps = 0;
        foreach (object b in (Array)scene.GetField("Bodies", any).GetValue(null))
        {
            string shape = (string)b.GetType().GetField("Shape", any).GetValue(b), name = (string)b.GetType().GetField("Name", any).GetValue(b);
            if (shape == null) continue;
            lumps++;
            using (var s = scene.Assembly.GetManifestResourceStream(shape)) check(s != null && s.Length > 5000, name + ": its mask should be in the DLL");
            double was = 0, r = (double)b.GetType().GetField("RadiusKm", any).GetValue(b); int back = 0, jump = 0, early = 0;
            for (double km = 100 * r; km > 0.002 * r; km *= 0.998)
            {
                object s = lay.Invoke(null, new object[] { b, km, 1.33, false, 1.0, 0.0, 0.5 });
                double even = (double)scene.GetProperty("Even", any).GetValue(s, null);
                if (even < was) back++;
                if (even - was > 0.01) jump++;
                if ((double)scene.GetField("LowBlend", any).GetValue(s) > 0 && even < 1) early++;
                was = even;
            }
            check(back == 0 && jump == 0 && early == 0 && was == 1, name + ": it should even out smoothly, and be done before the close-up view (" + back + ", " + jump + ", " + early + ")");
        }
        check(lumps == 15, "there should be lumpy moons (" + lumps + ")");
    }

    // 15.7 Saturn's rings: whole, in front below and behind above, lit, and crossed by the planet's shadow only on the far side from the sun.
    private static void SaturnsRings(Type scene, MethodInfo lay, Action<bool, string> check, BindingFlags any)
    {
        object b = scene.GetMethod("For", any).Invoke(null, new object[] { "Saturn" });
        MethodInfo at = scene.GetMethod("RingAt", any);
        Func<object, double, double, double[]> see = (s, rho, t) => { object[] a = { b, rho, t, 0.0, 0.0, 0.0 }; at.Invoke(s, a); return new[] { (double)a[3], (double)a[4], (double)a[5] }; };
        Func<double, double, double, object> sun = (x, y, phase) => lay.Invoke(null, new object[] { b, 200000.0, 1.78, false, x, y, phase });
        object noon = sun(1, 0, 0.98), side = sun(1, 0, 0.0), behind = sun(1, 0, -0.98);
        check(Math.Abs(see(noon, 2, 0)[0] - see(noon, 2, 2 * Math.PI)[0]) < 1e-9 && Enumerable.Range(0, 360).All(i => { double[] p = see(noon, 2, i * Math.PI / 180); double r = Math.Sqrt(p[0] * p[0] + p[1] * p[1]); return r <= 2.0001 && r > 0.4; }), "the rings should be a closed oval");
        check(Enumerable.Range(0, 180).All(i => see(noon, 1.3, i * Math.PI / 180)[2] > 0.9), "with the sun behind the ship the near half of the rings should be bright");
        Func<object, double> dark = s => Enumerable.Range(0, 720).Count(i => see(s, 1.5, i * Math.PI / 360)[2] < 0.15) / 720.0;
        check(dark(side) > 0.1 && dark(side) < 0.35 && dark(noon) < 0.35, "the planet should throw its shadow on part of the rings, and only part");
        check(see(side, 1.5, 0)[2] > 0.35, "but not on the side towards the sun");
        int step = 0; double was = -1;
        for (double c = 1; c >= -1; c -= 0.002) { double v = see(sun(0.3, 0.95, c), 2.0, 0.4)[2]; if (was >= 0 && Math.Abs(v - was) > 0.08) step++; was = v; }
        check(step == 0, "the rings' light should change smoothly as the ship goes round (" + step + ")");
        check(see(behind, 2.2, 0)[2] > 0.3, "some light should come through them from behind");
    }

    private static void Lights(Assembly mod, Action<bool, string> check)
    {
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
        Console.WriteLine("Air and light: tint, sunset, moonlight.");
        Type air = mod.GetType("AdAspera.AirLight", true), light = air.GetNestedType("Light", any);
        MethodInfo at = air.GetMethod("At", any);
        var airs = (System.Collections.IDictionary)air.GetField("Airs", any).GetValue(null);
        Func<object, string, object> of = (l, n) => light.GetField(n, any).GetValue(l);
        var shine = (Func<double, double, double, double>)Delegate.CreateDelegate(typeof(Func<double, double, double, double>), air.GetMethod("Shine", any));
        var bare = (Func<double, double[]>)Delegate.CreateDelegate(typeof(Func<double, double[]>), air.GetMethod("Bare", any));
        Type table = typeof(Func<BodyOrbit, double, JsonAtmosphere, JsonAtmosphere>);
        var tables = new[] { (Func<BodyOrbit, double, JsonAtmosphere, JsonAtmosphere>)Delegate.CreateDelegate(table, mod.GetType("AdAspera.SmoothAir", true).GetMethod("At", any)),
            (Func<BodyOrbit, double, JsonAtmosphere, JsonAtmosphere>)Delegate.CreateDelegate(table, mod.GetType("AdAspera.RealAirPatch", true).GetMethod("Real", any)) };
        foreach (string name in airs.Keys)
            for (int real = 0; real < 2; real++)
            {
                JsonSpawnBodyOrbit b = Worlds().First(x => x.strName == name);
                BodyOrbit bo = new BodyOrbit(b.strName, 0, 0, 0, 0, 1, b.fRadiusKM, b.fMassKG, 0, null) { aAtmospheres = b.aAtmosphericValues };
                var how = tables[real];
                Func<double, double> kPa = h => { double d = (bo.fRadiusKM + h) / 149597872.0; JsonAtmosphere a = how(bo, d, bo.GetAtmosphereAtDistance(d)); return a == null ? 0 : a.GetTotalKPA(); };
                Func<double, double, double[]> see = (km, sine) =>
                {
                    object l = at.Invoke(null, new object[] { airs[name], bo.fRadiusKM, km, sine, kPa });
                    double[] sun = (double[])of(l, "Sun"), fill = (double[])of(l, "Fill"); double s = (double)of(l, "SunStrength"), f = (double)of(l, "FillStrength") * (double)of(l, "Thick");
                    return new[] { s * sun[0], s * sun[1], s * sun[2], f * fill[0], f * fill[1], f * fill[2], (double)of(l, "Thick"), s };
                };
                string where = name + (real == 1 ? ", real heights: " : ": ");
                double top = b.fParallaxRadiusKM - bo.fRadiusKM, step = bo.fRadiusKM * 2e-5;
                int jump = 0, bad = 0;
                foreach (double sine in new[] { 1.0, 0.5, 0.2, 0.05, 0.0, -0.05, -0.15, -0.3 })
                {
                    double[] was = null;
                    for (double km = Math.Min(3 * top, 1500); km > 1; km -= Math.Max(0.1, step))
                    {
                        double[] now = see(km, sine);
                        if (now.Any(v => double.IsNaN(v) || v < 0 || v > 3)) bad++;
                        if (was != null) for (int i = 0; i < 7; i++) if (Math.Abs(now[i] - was[i]) > 0.12) { jump++; break; }
                        was = now;
                    }
                }
                check(jump == 0, where + "the light should not jump on the way down (" + jump + ")");
                check(bad == 0, where + "the light should always be a colour (" + bad + ")");
                int flick = 0;
                foreach (double km in new[] { top * 2, top, top * 0.3 })
                {
                    double[] was = null;
                    for (double sine = 1; sine >= -1; sine -= 0.0005)
                    {
                        double[] now = see(km, sine);
                        if (was != null && Enumerable.Range(0, 6).Any(i => Math.Abs(now[i] - was[i]) > 0.12)) flick++;
                        if (was != null && now[7] > was[7] + 1e-9) flick++;
                        was = now;
                    }
                    check(was[7] < 1e-6 && was[3] < 1e-6, where + "midnight should be dark at " + km + " km");
                }
                check(flick == 0, where + "the sun should set smoothly, and only once (" + flick + ")");
                double[] swap = see(top, 0.5);
                if (name == "Venus" || name == "Earth" || name == "Mars")          // the others have one light throughout
                    check(swap[6] < 0.01, where + "where the game swaps its lights the ones for thick air should still be out (" + top + " km, " + swap[6].ToString("0.000") + ")");
                double level = 1; for (double km = 1; km < top; km += 0.25) if (kPa(km) <= (double)air.GetField("Ref", any).GetValue(airs[name])) { level = km; break; }
                double[] noon = see(level, 1.0), late = see(level, 0.1);
                bool cold = name == "Uranus" || name == "Neptune";
                check(cold ? noon[2] > noon[0] : noon[0] > noon[2], where + "overhead sun should have the world's colour");
                check(name == "Mars" || cold ? late[2] > late[0] : late[0] / late[2] > 1.5 * noon[0] / noon[2], where + "a low sun should be deeper in colour, and blue on Mars");
                check(noon[7] > (name == "Titan" ? 0.55 : 0.9), where + "the midday sun should be about as bright as the game's");
            }
        object moonless = at.Invoke(null, new object[] { null, 1737.0, 100.0, 0.3, null });
        check((double)of(moonless, "SunStrength") == 1 && (double)of(moonless, "Thick") == 0 && ((double[])of(moonless, "Sun")).All(v => v == 1), "a world without air should leave sunlight alone");
        check((double)of(at.Invoke(null, new object[] { null, 1737.0, 100.0, -0.6, null }), "SunStrength") == 0, "and cast a full shadow");

        // 15.6 The softened cloud pictures.
        var enlarge = (Func<byte[], int, int, int, byte[]>)Delegate.CreateDelegate(typeof(Func<byte[], int, int, int, byte[]>), mod.GetType("AdAspera.Enlarge", true).GetMethod("Repeating", any));
        byte[] flat = new byte[8 * 6 * 4], dot = new byte[8 * 6 * 4];
        for (int i = 0; i < 48; i++) { flat[4 * i] = 200; flat[4 * i + 1] = 100; flat[4 * i + 2] = 50; flat[4 * i + 3] = 180; }
        dot[0] = 200; dot[1] = 100; dot[2] = 50; dot[3] = 255;                         // one solid point in the corner of clear, black nothing
        byte[] bigFlat = enlarge(flat, 8, 6, 3), bigDot = enlarge(dot, 8, 6, 3);
        check(bigFlat.Length == 24 * 18 * 4 && Enumerable.Range(0, 24 * 18).All(i => Math.Abs(bigFlat[4 * i] - 200) <= 1 && Math.Abs(bigFlat[4 * i + 2] - 50) <= 1 && Math.Abs(bigFlat[4 * i + 3] - 180) <= 1), "an even picture should stay even when enlarged");
        check(Enumerable.Range(0, 24 * 18).All(i => bigDot[4 * i + 3] < 3 || Math.Abs(bigDot[4 * i] - 200) <= 2), "cloud should keep its colour where it thins, with no dark rim");
        Func<int, int, int> solid = (x, y) => bigDot[4 * ((y + 18) % 18 * 24 + (x + 24) % 24) + 3];
        check(solid(1, 1) > 150 && Enumerable.Range(1, 5).All(i => solid(1 + i, 1) == solid(1 - i, 1) && solid(1, 1 + i) == solid(1, 1 - i)) && solid(-1, 1) > 0, "it should spread evenly, and over the edge to the other side");

        // 15.5
        check(shine(0.76, 1 + 448 / 6052.0, 1) > 0.4 && shine(0.76, 1 + 448 / 6052.0, 1) < 0.7, "Venus from low over noon should throw back about half of sunlight");
        check(shine(0.76, 1.07, -1) < 1e-9 && shine(0.12, 384400 / 1737.0, 1) < 1e-4, "nothing from a dark side, nor from the Moon seen from Earth");
        check(shine(0.5, 1070400 / 69812.0, 1) > 0.0015 && shine(0.5, 421700 / 69812.0, 1) > 0.008, "a little from Jupiter at Ganymede, more at Io");
        double[] white = bare(0), stock = bare(1);
        check(Math.Abs(white[0] - white[2]) < 1e-9 && Math.Abs(stock[2] / stock[0] - 80 / 127.0) < 0.001 && Math.Abs(stock[1] / stock[0] - 1) < 1e-9, "bare sunlight should run from white to the game's yellow");

        // 15.7 The ship editor (0.22.1). The game sets its ship down by the middle of the sun, so there must be no sunlight there.
        MethodInfo bearing = mod.GetType("AdAspera.Sun", true).GetMethod("Bearing", any);
        var hull = (Ship)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Ship));
        typeof(Ship).GetFields(any).First(x => x.FieldType == typeof(ShipSitu) && x.Name.Contains("objSS")).SetValue(hull, System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(ShipSitu)));
        hull.objSS.vPosx = -0.0009; hull.objSS.vPosy = -0.0013;
        StarSystem was2 = CrewSim.system; bool editing = CrewSim.bShipEdit;
        try
        {
            CrewSim.system = (StarSystem)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(StarSystem));
            CrewSim.system.aBOs = new System.Collections.Generic.Dictionary<string, BodyOrbit> { { "Sol", (BodyOrbit)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(BodyOrbit)) } };
            object[] ask = { hull, 0.0, 0.0, 0.0 };
            CrewSim.bShipEdit = false;
            check((bool)bearing.Invoke(null, ask) && Math.Abs((double)ask[3] - Math.Sqrt(0.0009 * 0.0009 + 0.0013 * 0.0013)) < 1e-9, "in play a ship should find the sun, however close");
            CrewSim.bShipEdit = true;
            check(!(bool)bearing.Invoke(null, ask) && (double)ask[3] == 0.0, "in the ship editor there should be no sun to find");
        }
        finally { CrewSim.system = was2; CrewSim.bShipEdit = editing; }
    }
}
