// The Approach View module outside the game, in the same program as the Air Data module's checks (AirDataTests.cs), with its sky,
// ships and board. The sums are held against a ship stepped along by hand and against stock's Target Data and Ship.Maneuver run
// on the same ship; the picture is checked stroke by stroke. Not tried here: the drawing of the panel, which needs the engine
// (tools/approach-preview.sh shows what is drawn on it).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using Ostranauts.ShipGUIs.Utilities;
using Torchship;
using UnityEngine;

internal static partial class AirDataTests
{
    private static void Approach(string data)
    {
        ApproachSums();
        Harmony hulls = Hulls();
        ApproachBesideStock();
        ApproachDown(data);
        ApproachPush();
        hulls.UnpatchSelf();
        ApproachPicture();
        ApproachBoard(data);
    }

    // ------------------------------------------------------------- the sums

    private static void ApproachSums()
    {
        Console.WriteLine("Approach View: the sums, against a ship stepped along by hand");
        System.Random dice = new System.Random(7);
        double worstMiss = 0, worstStop = 0; int passes = 0, stops = 0, wrongSide = 0, cannot = 0;
        for (int i = 0; i < 400; i++)
        {
            double far = 300 + dice.NextDouble() * 50000, a = dice.NextDouble() * 2 * Math.PI, contact = 20 + dice.NextDouble() * 200, pull = i % 2 == 0 ? 0 : dice.NextDouble() * 9, g = dice.NextDouble() * 2 * Math.PI;
            ApproachSight s = new ApproachSight { Name = "X", Dx = far * Math.Cos(a), Dy = far * Math.Sin(a), Contact = contact, Push = 1 + dice.NextDouble() * 11, Gx = pull * Math.Cos(g), Gy = pull * Math.Sin(g), Facing = dice.NextDouble() * 9 - 4 };
            double v = 1 + dice.NextDouble() * 300, off = a + (dice.NextDouble() - 0.5) * 1.6;
            s.Vx = v * Math.Cos(off); s.Vy = v * Math.Sin(off);
            ApproachReading r = ApproachModel.Read(s);
            // Straight on, untouched: the least distance she comes to, in small steps.
            double least = double.MaxValue, lx = 0, ly = 0, dt = far / v / 20000;
            for (int n = 0; n < 24000; n++) { double x = s.Dx - s.Vx * dt * n, y = s.Dy - s.Vy * dt * n, d = Math.Sqrt(x * x + y * y); if (d < least) { least = d; lx = x; ly = y; } }
            worstMiss = Math.Max(worstMiss, Math.Abs(Math.Max(0, least - contact) - r.Miss)); passes++;
            // To the right of the target as she looks at it: the target is then to her left.
            if (least > 5 && (s.Vx * ly - s.Vy * lx > 0) != (r.Pass > 0)) wrongSide++;
            if (double.IsInfinity(r.Brake)) { cannot++; continue; }
            // The push turned so that, with the pull, it slows her in a straight line: where does she stop, along the line to the target?
            double bx = s.Vx / v, by = s.Vy / v, aside = s.Gx * by - s.Gy * bx, on = s.Gx * bx + s.Gy * by, back = Math.Sqrt(s.Push * s.Push - aside * aside);
            double px = -back * bx - aside * by, py = -back * by + aside * bx, vx = s.Vx, vy = s.Vy, gone = 0, step = 1e-3 * v / Math.Max(0.01, back - on);
            if (Math.Abs(Math.Sqrt(px * px + py * py) - s.Push) > 1e-6) { Check("the push is all of it and no more", false); return; }
            while (vx * bx + vy * by > 0) { double ax = px + s.Gx, ay = py + s.Gy; gone += ((vx + ax * step / 2) * s.Dx + (vy + ay * step / 2) * s.Dy) / far * step; vx += ax * step; vy += ay * step; }
            worstStop = Math.Max(worstStop, Math.Abs(gone - r.Brake) / Math.Max(1, r.Brake)); stops++;
        }
        Check("how wide she passes: " + passes + " courses", worstMiss < 5 && wrongSide == 0, "worst " + worstMiss.ToString("0.00") + " m out, " + wrongSide + " on the wrong side");
        Check("where braking must start, with and without a pull: " + stops + " stops", stops > 200 && worstStop < 0.01, "worst " + (worstStop * 100).ToString("0.00") + "% out; " + cannot + " cannot stop");
        string eta = string.Join(", ", new[] { 0.4, 59.9, 60, 88, 3599.9, 3600, 86399, 86400, 1.1e6, 365.25 * 86400, 1e10, 6e12, double.NaN }.Select(ApproachModel.Long).ToArray());
        Check("times as written", eta == "0 S, 59 S, 1M 00S, 1M 28S, 59M 59S, 1H 00M, 23H 59M, 1D 00H, 12D 17H, 1.0 Y, 317 Y, 190129 Y, -", eta);
        Check("ETA is range over closing speed, however she slides, and a dash if she is not closing", Near(ApproachModel.Read(new ApproachSight { Name = "X", Dy = 1050, Vy = 10, Vx = 40, Contact = 50 }).Eta, 100, 1e-9)
            && double.IsNaN(ApproachModel.Read(new ApproachSight { Name = "X", Dy = 1050, Vy = -10, Contact = 50 }).Eta) && double.IsNaN(ApproachModel.Read(new ApproachSight { Name = "X", Dy = 1050, Contact = 50 }).Eta));
        ApproachReading hold = ApproachModel.Read(new ApproachSight { Name = "X", Dy = 1000, Contact = 50, Push = 3 });
        Check("lying still: range and bearing, and no track, miss or brake mark", hold.Any && hold.Range == 950 && double.IsNaN(hold.Miss) && double.IsNaN(hold.Brake) && !hold.Wide && !hold.Late);
        ApproachReading weak = ApproachModel.Read(new ApproachSight { Name = "X", Dy = 1000, Vy = 5, Gy = 9, Contact = 50, Push = 3 });
        Check("falling on it with less push than pull: never", double.IsInfinity(weak.Brake) && weak.Late && ApproachModel.Far(weak.Brake) == "NEVER");
        ApproachReading leaving = ApproachModel.Read(new ApproachSight { Name = "X", Dy = 1000, Vy = -5, Contact = 50, Push = 3 });
        Check("going away: a minus, and nothing to brake for", leaving.Closing == -5 && double.IsNaN(leaving.Brake) && !leaving.Wide);
        Check("nothing under the crosshair: nothing", !ApproachModel.Read(new ApproachSight()).Any);
        string scale = string.Join(" ", new[] { 0.7, 4, 9, 10, 26, 99, 950, 1430, 8400, 25000, 123456, 6e8, 3e11 }.Select(m => (m / ApproachModel.Mark(m)).ToString("0.0")).ToArray());
        Check("the scale has two to five marks at any range", new[] { 0.7, 1.99, 2.01, 5.01, 9.99, 10, 1430, 8400, 123456, 3e11 }.All(m => m / ApproachModel.Mark(m) >= 1.99 && m / ApproachModel.Mark(m) <= 5.001), scale);
        string far1 = string.Join(", ", new[] { 0.04, 9.94, 9.96, 48.7, 999.4, 999.6, 8400, 9996, 51300, 384400e3, 1.5e9, 3e11 }.Select(ApproachModel.Far).ToArray());
        Check("distances as written", far1 == "0.0 M, 9.9 M, 10 M, 49 M, 999 M, 1.00 KM, 8.40 KM, 10.0 KM, 51.3 KM, 384400 KM, 1.50 GM, 2.01 AU", far1);
        string fast = string.Join(", ", new[] { -0.04, 0.2, -5.12, 99.96, 260, 7000, 123456 }.Select(ApproachModel.Fast).ToArray());
        Check("speeds as written", fast == "0.0 M/S, 0.2 M/S, -5.1 M/S, 100 M/S, 260 M/S, 7.00 KM/S, 123 KM/S", fast);
    }

    // ------------------------------------------------------------- beside the game's own code

    private static NavPOI Aim(Ship at)
    {
        NavPOI p = Blank<NavPOI>();
        Set(p, "_ship", at);
        p.SensorOffset = new Ostranauts.Utils.Models.Point(0, 0);
        return p;
    }

    private static void ApproachBesideStock()
    {
        Console.WriteLine("Approach View beside stock's Target Data, run on the same ships");
        GUIOrbitDraw gui = Alive<GUIOrbitDraw>();
        typeof(GUIOrbitDraw).GetField("_instance", Any).SetValue(null, gui);
        Set(gui, "dictPropMap", new Dictionary<string, string>());
        BodyOrbit venus = Bo("Venus");
        System.Random dice = new System.Random(3);
        double range = 0, crossing = 0, bearing = 0; int bad = 0;
        for (int i = 0; i < 60; i++)
        {
            Ship me = At(venus, 20000, 0, 3000), it = At(venus, 20000 + (dice.NextDouble() - 0.5) * 400, dice.NextDouble() * 200 - 100, 3000 + dice.NextDouble() * 200 - 100, 0.7 + (dice.NextDouble() - 0.5) * 0.01);
            it.strRegID = "T"; me.objSS.fRot = (float)(dice.NextDouble() * 6.2);
            GUIOrbitDraw.CrossHairTarget = i % 6 == 0 ? new NavPOI(venus) : Aim(it);
            CondOwner desk = Alive<CondOwner>();
            Set(desk, "_objShip", me);
            NavModTargetData stock = Alive<NavModTargetData>();
            Set(stock, "COSelf", desk);
            FieldInfo temp = typeof(NavModTargetData).GetField("tempData", Any);
            Array lines = Array.CreateInstance(temp.FieldType.GetElementType(), 15);
            for (int k = 0; k < 15; k++) lines.SetValue(Activator.CreateInstance(temp.FieldType.GetElementType(), true), k);
            temp.SetValue(stock, lines);
            Set(stock, "_dataIndex", 10);
            typeof(NavModTargetData).GetMethod("SetStringsVRelShip", Any).Invoke(stock, new object[] { false });
            double vcrs = Said(lines, 11), rng = gui.dRNG * AirDataModel.MetresPerAu, brg = gui.fBRG;
            ApproachReading r = ApproachModel.Read(ApproachEye.Look(me, GUIOrbitDraw.CrossHairTarget, null, null));
            if (!r.Any) { bad++; continue; }
            range = Math.Max(range, Math.Abs(r.Range - rng) / Math.Max(1000, rng));
            crossing = Math.Max(crossing, Math.Abs(r.Crossing - vcrs) - Math.Abs(vcrs) * 0.006);
            double turn = Math.Abs(r.Bearing - brg) % 360; bearing = Math.Max(bearing, Math.Min(turn, 360 - turn));
        }
        Check("60 targets: range is its RNG, crossing its VCRS with the same sign, bearing its BRG as plus and minus", bad == 0 && range < 1e-3 && crossing < 0.02 && bearing < 0.01, "worst " + (range * 100).ToString("0.000") + "%, " + crossing.ToString("0.000") + " m/s, " + bearing.ToString("0.0000") + " degrees");
        GUIOrbitDraw.CrossHairTarget = new NavPOI(1.0, 1.0);
        Check("an empty point of the map is no target, nor is the ship herself", ApproachEye.Look(At(venus, 200), GUIOrbitDraw.CrossHairTarget, null, null).Name == null);
        typeof(GUIOrbitDraw).GetField("_instance", Any).SetValue(null, null);
    }

    /// <summary>A speed Target Data wrote, in m/s.</summary>
    private static double Said(Array lines, int i)
    {
        object l = lines.GetValue(i);
        string[] w = ((string)l.GetType().GetField("Data").GetValue(l)).Replace("/s", "").Split(' ');
        double v = double.Parse(w[0], System.Globalization.CultureInfo.InvariantCulture);
        return w[1] == "m" ? v : w[1] == "km" ? v * 1e3 : v * 1e9;
    }

    private static void ApproachDown(string data)
    {
        Console.WriteLine("Approach View: which targets do not fall with the ship, so that down matters");
        // Every station of the game's own sky, put there by the game's own routines, each with a ship 5 km beside it, still against it.
        List<string> falls = new List<string>(), floats = new List<string>();
        double worst = 0;
        Sky(data);
        Harmony h = new Harmony("stations");
        foreach (MethodInfo m in typeof(StarSystem).GetMethods(Any).Where(m => m.Name == "SpawnStation")) h.Patch(m, new HarmonyMethod(typeof(Hull).GetMethod("Station", Any)));
        foreach (JsonSpawnStation j in made.aSpawnStations)
        {
            Hull.Last = null;
            sky.SpawnStationFromJSON(j);
            Ship it = Hull.Last;
            if (it == null) continue;
            it.objSS.UpdateTime(Epoch);
            BodyOrbit way = sky.GetBO(it.objSS.strBOPORShip); way.UpdateTime(Epoch);
            it.objSS.vVelX = way.dVelX; it.objSS.vVelY = way.dVelY;
            Ship me = At(Bo("Luna"), 100);
            me.objSS.vPosx = it.objSS.vPosx + 5 / Au; me.objSS.vPosy = it.objSS.vPosy; me.objSS.vVelX = way.dVelX; me.objSS.vVelY = way.dVelY;
            ApproachSight sight = ApproachEye.Look(me, Aim(it), null, null);
            ApproachReading r = ApproachModel.Read(sight);
            double pull = Math.Sqrt(sight.Gx * sight.Gx + sight.Gy * sight.Gy);
            (r.Ground ? falls : floats).Add(j.strName + " (" + j.strNameParent + " " + j.Orbit + ", " + pull.ToString("0.00") + ")");
            if (!r.Ground) continue;
            // Down on the dial, turned back to the map, is toward the body.
            Vector2 g; BodyOrbit by = OutsideAir.Puller(me.objSS, out g);
            double line = Math.Atan2(sight.Dy, sight.Dx) - r.Down, want = Math.Atan2(by.dYReal - me.objSS.vPosy, by.dXReal - me.objSS.vPosx), out1 = Math.Abs(Math.IEEERemainder(line - want, 2 * Math.PI));
            worst = Math.Max(worst, out1 * 180 / Math.PI);
        }
        h.UnpatchSelf();
        Console.WriteLine("        ground shown: " + string.Join(", ", falls.ToArray()));
        Console.WriteLine("        not shown:    " + string.Join(", ", floats.ToArray()));
        Check("the cities in Venus's air and the ground stations of Mars show it", falls.Any(x => x.StartsWith("VNCA ")) && falls.Any(x => x.Contains("(Mars")), falls.Count + " of " + (falls.Count + floats.Count));
        Check("  and down on the dial is toward the body", falls.Count > 0 && worst < 0.5, "worst " + worst.ToString("0.000") + " degrees out");
        BodyOrbit luna = Bo("Luna");
        ApproachReading both = ApproachModel.Read(ApproachEye.Look(At(luna, 100, 0, 1600), Aim(Named(At(luna, 101, 0, 1600))), null, null)), land = ApproachModel.Read(ApproachEye.Look(At(luna, 100, -20, 0), new NavPOI(luna), null, null));
        Check("two ships round Luna fall together, and it is not shown", both.Any && !both.Ground);
        Check("aimed at Luna itself it is, dead ahead, with the height and climb the Air Data module gives", land.Ground && Near(land.Down, 0, 1e-3) && Near(land.HeightKm, 99.8, 0.05) && Near(land.Climb, -20, 0.1), land.HeightKm.ToString("0.0") + " km, " + land.Climb.ToString("0.0") + " m/s");
    }
    private static Ship Named(Ship s) { s.strRegID = "T"; return s; }

    private static class Hull
    {
        internal static double Weight = 20000; internal static float Grip; internal static double Gas;
        internal static bool Mass(ref double __result) { __result = Weight; return false; }
        internal static bool Efficiency(ref float __result) { __result = Grip; return false; }
        internal static bool Remain(ref double __result) { __result = Gas; return false; }
        internal static bool Docked(ref IReadOnlyList<Ship> __result) { __result = new Ship[0]; return false; }
        internal static bool Burn(ref float __result, object[] __args) { __result = Gas > 0 ? Convert.ToSingle(__args[0]) : 0f; return false; }
        internal static bool Skip() { return false; }
        internal static Ship Last;
        internal static bool Station(string strRegID, BodyOrbit bo, ref Ship __result)
        {
            __result = Last = At(Bo("Luna"), 100);
            Last.strRegID = strRegID; Last.objSS.bIsBO = true; Last.objSS.strBOPORShip = bo.strName;
            return false;
        }
    }

    /// <summary>A hull's weight, air, gas and company as set here: the game reads them off parts that need the engine.</summary>
    private static Harmony Hulls()
    {
        Harmony h = new Harmony("push");
        Action<MethodInfo, string> on = (m, to) => h.Patch(m, new HarmonyMethod(typeof(Hull).GetMethod(to, Any)));
        on(AccessTools.PropertyGetter(typeof(Ship), "Mass"), "Mass");
        on(AccessTools.PropertyGetter(typeof(Ship), "CurrentRotorEfficiency"), "Efficiency");
        on(AccessTools.Method(typeof(Ship), "GetRCSRemain"), "Remain");
        foreach (MethodInfo m in typeof(Ship).GetMethods(Any).Where(m => m.Name == "GetAllDockedShips")) on(m, "Docked");
        foreach (MethodInfo m in typeof(Ship).GetMethods(Any).Where(m => m.Name == "RemoveGasMass")) on(m, "Burn");
        foreach (string m in new[] { "UpdateDockedShips", "StopManeuver", "GetRotorMomentum" }) foreach (MethodInfo x in typeof(Ship).GetMethods(Any).Where(x => x.Name == m && x.ReturnType == typeof(void))) on(x, "Skip");
        return h;
    }

    private static void ApproachPush()
    {
        Console.WriteLine("Approach View: the push it reckons with, beside Ship.Maneuver's own");
        string wrong = ""; int tried = 0;
        foreach (double mass in new[] { 9000.0, 60000 }) foreach (bool pilot in new[] { false, true }) foreach (float lift in new[] { 0f, 900000f }) foreach (float grip in new[] { 0f, 0.8f }) foreach (double gas in new[] { 0.0, 50 })
        for (int mode = 0; mode <= 3; mode++)
        {
            Ship s = At(Bo("Venus"), 50);
            Hull.Weight = mass; Hull.Grip = grip; Hull.Gas = gas;
            Set(s, "fRCSCount", 8f); Set(s, "nRCSDistroCount", 1); Set(s, "fShallowRotorStrength", lift); Set(s, "fFuelEfficiencyMod", pilot ? 0.75 : 1.0); Set(s, "aActiveHeavyLiftRotors", new List<CondOwner>());
            s.objSS.fRot = 1f;
            s.objSS.vAccRCS = Vector2.zero;
            s.Maneuver(0f, 1f, 0f, 0, 0.5f, (Ship.EngineMode)mode);
            double game = Math.Sqrt((double)s.objSS.vAccRCS.x * s.objSS.vAccRCS.x + (double)s.objSS.vAccRCS.y * s.objSS.vAccRCS.y) * AirDataModel.MetresPerAu;
            double ours = ApproachEye.Push(s, new Dictionary<string, string> { ["nKnobEngineMode"] = mode.ToString() });
            tried++;
            if (!Near(game, ours, 1e-3 * Math.Max(1, game))) wrong += " mode " + mode + ", lift " + lift * grip + ", gas " + gas + ": " + ours.ToString("0.000") + " for " + game.ToString("0.000") + ";";
        }
        Check(tried + " ships in every engine mode, with and without rotors, air, gas and a trained pilot", wrong == "", wrong);
    }

    // ------------------------------------------------------------- the picture

    private static void ApproachPicture()
    {
        Console.WriteLine("Approach View: the picture");
        System.Random dice = new System.Random(5);
        int off = 0, most = 0, reds = 0; string where = "";
        for (int i = 0; i < 20000; i++)
        {
            double far = Math.Pow(10, dice.NextDouble() * 11), a = dice.NextDouble() * 7, v = Math.Pow(10, dice.NextDouble() * 6 - 2), pull = i % 3 == 0 ? dice.NextDouble() * 20 : 0;
            ApproachSight s = new ApproachSight { Name = i % 5 == 0 ? "A VERY LONG NAME FOR AN ASTEROID" : i % 5 == 1 ? "?" : "OKLG", Dx = far, Dy = far * (dice.NextDouble() - 0.5), Vx = v * Math.Cos(a), Vy = v * Math.Sin(a), Facing = a * 3, Contact = Math.Pow(10, dice.NextDouble() * 7), Push = dice.NextDouble() * 12, Gx = pull, Gy = -pull / 2, HeightKm = dice.NextDouble() * 9999, Climb = v };
            TubePen fair = new TubePen(), red = new TubePen();
            ApproachReading r = ApproachModel.Read(s);
            ApproachSheet.Write(fair, red, r, s.Name, true);
            most = Math.Max(most, fair.Strokes.Count + red.Strokes.Count);
            if ((r.Wide || r.Late) != (red.Strokes.Count > 0)) reds++;
            foreach (TubePen.Line l in fair.Strokes.Concat(red.Strokes))
                foreach (float[] p in new[] { new[] { l.Ax, l.Ay }, new[] { l.Bx, l.By } })
                    if (!(p[0] >= 6 && p[0] <= ApproachSheet.Wide - 6 && p[1] >= 6 && p[1] <= ApproachSheet.High - 6)) { off++; where = p[0].ToString("0") + ", " + p[1].ToString("0") + " at range " + r.Range.ToString("0.0"); }
        }
        Check("20,000 approaches: every stroke is on the glass", off == 0, off == 0 ? "" : off + " off it, the last " + where);
        Check("  red when she will miss or cannot stop, and never else", reds == 0, reds + " wrong");
        Check("  never more than one mesh can hold", most * 3 * 2 * 8 < 64000, most + " strokes at most");
        Check("every letter it writes is one the beam knows", "?° NO TARGETRANGECLOSINGCROSSINGBEARINGMISSBRAKE ATHEIGHTCLIMBGROUNDDIVNEVERETA H D Y M KM GM AU M/S-.0123456789".All(TubePen.Knows));
        byte[] plate = Equipment.Art("NavModApproachView.png");
        Check("its plate is built in, 512 by 768", plate != null && plate[1] == 'P' && plate[18] == 2 && plate[19] == 0 && plate[22] == 3 && plate[23] == 0);
        new Harmony("approach").CreateClassProcessor(typeof(ApproachPanelPatch)).Patch();
        Check("its hook fits the game's console, beside the Air Data module's", Harmony.GetPatchInfo(AccessTools.Method(typeof(GUIOrbitDraw), "LoadModules")).Prefixes.Count == 2);
    }

    // ------------------------------------------------------------- the board

    private static void ApproachBoard(string data)
    {
        Console.WriteLine("Approach View: the board, made from the game's own data");
        Fresh(data);
        const string item = ApproachChip.Item, stock = "ItmNavModSensorsMFD";
        string was = LitJson.JsonMapper.ToJson(DataHandler.dictCOOverlays[stock]);
        int sold, one;
        AirDataChip.Make(out one);
        string why = ApproachChip.Make(out sold);
        Check("it is made", why == null, why ?? "");
        Func<string, string[]> sellers = n => DataHandler.dictLoot.Values.Where(l => l.strName.EndsWith("Inv") && (l.aLoots ?? new string[0]).Any(s => s.StartsWith(n + "="))).Select(l => l.strName).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Check("sold by every kiosk that stocks Course Plot, and not at Polaris's counter: " + sold, sold == 16 && sellers(item).SequenceEqual(sellers("ItmNavModCoursePlot")) && !sellers(item).Contains("ItmTraderSanDiegoPolarisInv"));
        JsonCOOverlay c = DataHandler.dictCOOverlays[item], d = DataHandler.dictCOOverlays[item + "Dmg"];
        Check("worn out it becomes its own damaged form, and mended its own whole one", new[] { c, d }.All(o => o.GetModeSwitch("ItmNavModMoboScreen") == item && o.GetModeSwitch("ItmNavModMoboScreenDmg") == item + "Dmg"));
        Check("the stock module is unchanged", LitJson.JsonMapper.ToJson(DataHandler.dictCOOverlays[stock]) == was && DataHandler.dictGUIPropMaps["NavModSensorsMFD"]["strDefaultPos"] == "0|0|0.25|0.4");
        string[] place = DataHandler.dictGUIPropMaps[ApproachChip.Panel]["strDefaultPos"].Split('|'), beside = DataHandler.dictGUIPropMaps["NavModTargetData"]["strDefaultPos"].Split('|');
        Check("its panel stands against Target Data's, as tall", place[2] == beside[0] && place[1] == beside[1] && place[3] == beside[3] && DataHandler.dictGUIPropMaps[ApproachChip.Panel]["strGUIPrefab"] == ApproachChip.Panel && DataHandler.dictGUIPropMaps[ApproachChip.Panel]["strGUIPrefabDmg"] == ApproachChip.Panel + "Dmg", string.Join("|", place));
        Check("the traders' register has it", DataHandler.dictDataCOs.ContainsKey(item) && DataHandler.dictDataCOs.ContainsKey(item + "Dmg"));
        int lines = DataHandler.dictLoot["ItmSupplyKioskInv"].aLoots.Length;
        ApproachChip.Make(out sold);
        Check("made twice, sold once", DataHandler.dictLoot["ItmSupplyKioskInv"].aLoots.Length == lines);
        foreach (string f in new[] { c.strImg, c.strImgNorm, d.strImg, d.strImgNorm })
        {
            byte[] png = Equipment.OurPicture(f + ".png") ? Equipment.Art(f.Substring(AirDataChip.Folder.Length) + ".png") : null;
            Check(f + ".png is built in, 16 by 16", png != null && png.Length > 24 && png[1] == 'P' && png[19] == 16 && png[23] == 16);
        }
        Assembly built = Assembly.ReflectionOnlyLoadFrom(Path.GetFullPath("out/Torchship.dll"));
        Check("  and the built mod holds them and the plate", new[] { item + ".png", item + "n.png", item + "Dmg.png", item + "Dmgn.png", "NavModApproachView.png" }.All(built.GetManifestResourceNames().Contains));

        foreach (string n in new[] { item, item + "Dmg" })
        {
            CondOwner board = Thing(n);
            // The overlay's own marks and price, as the game's own lines are read: a minus takes away.
            foreach (string eq in DataHandler.dictLoot[DataHandler.dictCOOverlays[n].strCondLoot].aCOs)
            {
                string mark = eq.TrimStart('-').Split('=')[0];
                double by = double.Parse(eq.Substring(eq.LastIndexOf('x') + 1), System.Globalization.CultureInfo.InvariantCulture) * (eq[0] == '-' ? -1 : 1), has = board.mapConds.ContainsKey(mark) ? board.mapConds[mark].fCount : 0;
                board.mapConds.Remove(mark);
                if (has + by > 0) Give(board, mark, has + by);
            }
            Check((n == item ? "whole" : "damaged") + ": it carries Zhuangzi's mark and not Polaris's, and Polaris's counter does not buy it", board.mapConds.ContainsKey("IsZhuangzi") && !board.mapConds.ContainsKey("IsPolaris") && !Passes("TIsBarterSanDiegoPolarisBuy", board), "$" + board.mapConds["StatBasePrice"].fCount);
            Check("  a console of any maker takes it, and it can be picked up and traded", Passes("TIsFitContainerNavMod", board) == Passes("TIsFitContainerNavMod", Thing(stock)) && Passes(DataHandler.dictCOs["ItmStationNav"].strContainerCT, board) && Passes(acts["PickupItem"].CTTestThem, board) && Passes("TIsBarter", board));
        }
    }
}
