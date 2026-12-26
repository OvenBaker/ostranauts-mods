// Peroxide in the gas stream of jets that take hot gas (peroxide jets here): the game's own Ship.Maneuver, RemoveGasMass, GetRCSRemain, GetRCSMax, RefuelRCS, GetRCSCans,
// SyncFuel, delta-v sums and hand-flying autopilot (AIShipManager.AIIntercept2), hooked by the real Harmony. Stood in for: adding
// a part to a ship (its few lines about jets and intakes are copied here), what a gas canister holds, sound, wear and chance.
// Part of PeroxideRun, on its deck.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using UnityEngine;

internal static partial class PeroxideRun
{
    private static Type jets;
    private const double AU = 149597872000.0, Rate = 0.728f, Unit = 100.0 * 5.26077E-09f;       // thrust: AU kg/s2 for each kg/s at factor 1

    private static class JetStubs
    {
        internal static bool Alone(ref IReadOnlyList<Ship> __result) { __result = new List<Ship>(); return false; }
        internal static bool Mass(GasContainer __instance, ref double __result) { __result = Held(__instance); return false; }
        internal static bool Take(GasContainer __instance, double __0, ref double __result)
        {
            double m = Held(__instance);
            __result = Math.Max(0.0, Math.Min(m, __0));
            __instance.mapGasMols1["StatGasMolN2"] = (m - __result) / N2;
            ship.AddFluidMass(-__result);
            return false;
        }
        internal static bool NoItem(ref Item __result) { __result = null; return false; }
        internal static bool Low(int __0, ref int __result) { __result = __0; return false; }
        internal static bool Zero(ref float __result) { __result = 0f; return false; }
        internal static bool Free(ref double __result) { __result = 0.0; return false; }
        internal static bool Stop(Ship __instance) { __instance.objSS.vAccRCS = Vector2.zero; return false; }
    }
    private const double N2 = 0.028013398870825768;
    private static double Held(GasContainer g) { double m; return g.mapGasMols1.TryGetValue("StatGasMolN2", out m) ? m * N2 : 0.0; }
    private delegate float DeltaFn();
    private static readonly DeltaFn Delta = () => 0.1f;

    private static readonly FieldInfo fThrusters = typeof(Ship).GetField("aRCSThrusters", Any), fCount = typeof(Ship).GetField("fRCSCount", Any), fExhaust = typeof(Ship).GetField("fRCSExhaustV", Any), fRaw = typeof(Ship).GetField("nRCSCountRaw", Any), fDistros = typeof(Ship).GetField("nRCSDistroCount", Any);
    private static List<CondOwner> Thrusters { get { return (List<CondOwner>)fThrusters.GetValue(ship); } }
    private static bool hooked;             // our hooks are in

    /// <summary>What the game does with a jet or an intake that is added or taken away (Ship.AddCO, RemoveCO), then our hook.</summary>
    private static void Count(CondOwner co, bool there)
    {
        bool on = !co.HasCond("IsOff");
        int sign = there ? 1 : -1;
        if (on && co.HasCond("IsRCSCluster"))
        {
            if (there) Thrusters.Add(co); else Thrusters.Remove(co);
            fRaw.SetValue(ship, Thrusters.Count);
            fCount.SetValue(ship, (float)fCount.GetValue(ship) + sign * (float)co.GetCondAmount("StatThrustStrength"));
            fExhaust.SetValue(ship, (float)fExhaust.GetValue(ship) + sign * (float)co.GetCondAmount("StatThrustExhaustV"));
        }
        if (on && co.HasCond("IsRCSReg"))
        {
            if (there) ship.aRCSDistros.Add(co); else ship.aRCSDistros.Remove(co);
            fDistros.SetValue(ship, ship.aRCSDistros.Count);
        }
        if (hooked) jets.GetNestedType(there ? "AddPatch" : "RemovePatch", Any).GetMethod("Postfix", Any).Invoke(null, new object[] { ship, co });
    }

    private static void Afloat(double mass)
    {
        Deck.Clear(); Said.Clear();
        ship = EmptyShip();
        fThrusters.SetValue(ship, new List<CondOwner>());
        ship.aRCSDistros = new List<CondOwner>();
        Flies();
        WatchTests.Set(ship, "_mass", mass);
        WatchTests.Set(ship, "_fluidMass", 0.0);
    }

    /// <summary>What a bare ship needs to be flown.</summary>
    private static void Flies()
    {
        WatchTests.Set(ship, "<objSS>k__BackingField", System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(ShipSitu)));
        WatchTests.Set(ship, "fShallowRotorStrength", 0f);
        foreach (FieldInfo f in typeof(Ship).GetFields(Any)) if (f.Name.IndexOf("fFuelEfficiencyMod", StringComparison.OrdinalIgnoreCase) >= 0 && !f.IsLiteral) f.SetValue(f.IsStatic ? null : ship, Convert.ChangeType(1.0, f.FieldType));
    }

    private static int place;
    private static CondOwner Jet(string kind = "ItmTsPeroxideJet") { CondOwner co = Part(kind, 10 + place++ % 80, 20); Count(co, true); return co; }

    /// <summary>An intake with a tank of peroxide on it, or of nitrogen; kg below 0 for none.</summary>
    private static CondOwner Intake(double kg, bool gas, string kind = null)
    {
        int x = 5 + 3 * (place++ % 25), y = 30 + 5 * (place / 25 % 10);
        kind = kind ?? (gas ? "ItmRCSDistro02" : "ItmTsPeroxideIntake");
        // So that its first bottle is on the tile right of and above x, y: the Compressore's is at its foot.
        CondOwner co = Part(kind, kind.StartsWith("ItmTsPeroxideIntake") ? x : x + 0.5, kind.StartsWith("ItmTsHeaterCompressore") ? y + 2.0 : y + 0.5), t = null;
        if (kg >= 0.0)
        {
            t = Part(gas ? "ItmRTAN2" : "ItmTsPeroxideTank", x + 1, y + 1);
            if (gas)
            {
                GasContainer g = WatchTests.Alive<GasContainer>();
                g.mapGasMols1 = new Dictionary<string, double> { { "StatGasMolN2", kg / N2 } };
                WatchTests.Set(t, "_gasContainerComponentReference", g);
                t.mapConds["StatGasPressure"] = Cond("StatGasPressure", 1.0); t.mapConds["StatGasTemp"] = Cond("StatGasTemp", 293.0);
            }
            else t.mapConds[Fuel].fCount = kg;
            Stand(t, new Vector2(x + 1, y + 1));
            ship.AddFluidMass(kg);
        }
        Stand(co, new Vector2(x, y));
        Count(co, true);
        tankOf[co] = t;
        return co;
    }
    private static readonly Dictionary<CondOwner, CondOwner> tankOf = new Dictionary<CondOwner, CondOwner>();
    private static double In(CondOwner intake) { CondOwner t = tankOf[intake]; return t.GasContainer != null ? Held(t.GasContainer) : t.GetCondAmount(Fuel); }

    /// <summary>One order straight ahead for this long. The thrust that came of it, in units of a stock jet's.</summary>
    private static double Push(double dt, double x = 0.0, double y = 1.0)
    {
        ship.objSS.vAccRCS = Vector2.zero;
        ship.Maneuver((float)x, (float)y, 0f, 0, (float)dt);
        return ship.objSS.vAccRCS.magnitude * (float)ship.Mass / (Unit * Rate);
    }

    private static string Bits(params double[] v) { return string.Join(" ", v.Select(d => BitConverter.DoubleToInt64Bits(d).ToString("x")).ToArray()); }

    /// <summary>Stock ships of every sort, flown at random: every number the game gives, bit for bit.</summary>
    private static List<string> StockFlights()
    {
        List<string> all = new List<string>();
        System.Random r = new System.Random(11);
        place = 0;
        for (int n = 0; n < 60; n++)
        {
            Afloat(3000 + r.NextDouble() * 60000);
            for (int i = r.Next(6); i >= 0; i--) { CondOwner j = Part("ItmRCSCluster01", 10 + i, 20); j.mapConds["StatThrustStrength"].fCount = 1 + r.Next(3); j.mapConds["StatThrustExhaustV"].fCount = 1 + r.Next(3) * 0.3; Count(j, true); }
            for (int i = r.Next(4); i > 0; i--) Intake(r.Next(4) == 0 ? 0.0 : r.NextDouble() * 60, true);
            WatchTests.Set(ship, "fShallowRCSRemass", ship.GetRCSRemain() * (0.5 + r.NextDouble()));
            if (r.Next(3) == 0) ship.SyncFuel();
            for (int s = 0; s < 30; s++)
            {
                ship.Maneuver((float)(r.NextDouble() - 0.5), (float)(r.NextDouble() - 0.5), (float)(r.NextDouble() - 0.5), 0, (float)(r.NextDouble() * 2));
                double drawn = r.Next(5) == 0 ? ship.RemoveGasMass((float)r.NextDouble()) : 0.0, over = r.Next(9) == 0 ? ship.RefuelRCS((float)r.NextDouble() * 5) : 0.0;
                if (r.Next(12) == 0 && Thrusters.Count > 0) Count(Thrusters[0], false);
                all.Add(Bits(ship.objSS.vAccRCS.x, ship.objSS.vAccRCS.y, ship.objSS.fW, drawn, over, ship.RCSCount, ship.RCSAccelMax, ship.RCSAccelMaxUndocked, ship.DeltaVRemainingRCS, ship.DeltaVMaxRCS, ship.GetRCSRemain(), ship.GetRCSMax(), ship.GetRCSCans().Count, ship.Mass, (float)fExhaust.GetValue(ship)));
            }
        }
        return all;
    }

    private static void Jets(Harmony stubs)
    {
        jets = torch.GetType("Torchship.GasStream", true);
        Console.WriteLine("Peroxide in the gas stream, in the game's own flying code");
        Action<MethodBase, string> stub = (m, name) => { if (m == null) throw new Exception("no such routine for " + name); stubs.Patch(m, new HarmonyMethod(typeof(JetStubs).GetMethod(name, Any)) { priority = Priority.Last }); };
        stub(typeof(Ship).GetMethods(Any).Single(m => m.Name == "GetAllDockedShips"), "Alone");
        stub(AccessTools.PropertyGetter(typeof(GasContainer), "Mass"), "Mass");
        stub(typeof(GasContainer).GetMethods(Any).Single(m => m.Name == "RemoveGasMass"), "Take");
        stub(typeof(Ostranauts.Trading.MarketManager).GetMethods(Any).Single(m => m.Name == "GetCargoMassForShip"), "Free");
        stub(AccessTools.PropertyGetter(typeof(CondOwner), "Item"), "NoItem");
        stub(typeof(MathUtils).GetMethods(Any).Single(m => m.Name == "Rand" && m.ReturnType == typeof(int)), "Low");
        stub(typeof(MathUtils).GetMethods(Any).Single(m => m.Name == "Rand" && m.ReturnType == typeof(float)), "Zero");
        stub(typeof(Ship).GetMethod("StopManeuver", Any), "Stop");
        stub(AccessTools.Method(typeof(AIShipManager), "CalculateAISteeringInput"), "Zero");
        foreach (MethodInfo m in typeof(Ship).GetMethods(Any).Where(m => m.Name == "WearManeuver")) stubs.Patch(m, new HarmonyMethod(typeof(Stubs).GetMethod("Skip", Any)));
        foreach (MethodInfo m in typeof(AudioManager).GetMethods(Any).Where(m => m.Name.EndsWith("AudioEmitter", StringComparison.Ordinal) && m.ReturnType == typeof(void))) stubs.Patch(m, new HarmonyMethod(typeof(Stubs).GetMethod("Skip", Any)));
        AudioManager.am = WatchTests.Alive<AudioManager>();
        WatchTests.mono_add_internal_call("UnityEngine.Time::get_deltaTime", Marshal.GetFunctionPointerForDelegate(Delta));
        typeof(CrewSim).GetField("fTimeCoeffPause", Any).SetValue(null, 1f);
        typeof(Ship).GetField("ctRCSGasInput", Any).SetValue(null, DataHandler.dictCTs["TIsRCSValidInput"]);

        List<string> before = StockFlights();
        Harmony mods = new Harmony("test.jets");
        string[] hooks = { "AddPatch", "RemovePatch", "ManeuverPatch", "DrawPatch", "RemainPatch", "MaxPatch", "DeltaVPatch", "DeltaVMaxPatch", "PanelRemain", "PanelDeltaV", "SavePatch", "RecordPatch", "KioskPatch", "TakePatch", "StealPatch", "PowerPatch" };
        Check("every hook of the jets is listed here", new HashSet<string>(jets.GetNestedTypes(Any).Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0).Select(t => t.Name)).SetEquals(hooks));
        foreach (string h in hooks)
        {
            string bad = null; int n = 0;
            try { n = mods.CreateClassProcessor(jets.GetNestedType(h, Any)).Patch().Count; } catch (Exception e) { bad = (e.InnerException ?? e).Message; }
            Check("Harmony fits " + h + " to its routine", bad == null && n == 1, bad ?? n.ToString());
        }
        Type electro = torch.GetType("Torchship.Electrojets", true);
        string[] more = { "PlotPatch", "CoursePatch", "ReadPatch", "WritePatch", "PanelHeaters" };
        Check("every hook of the electrojets is listed here", new HashSet<string>(electro.GetNestedTypes(Any).Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0).Select(t => t.Name)).SetEquals(more));
        foreach (string h in more)
        {
            string bad = null; int n = 0;
            try { n = mods.CreateClassProcessor(electro.GetNestedType(h, Any)).Patch().Count; } catch (Exception e) { bad = (e.InnerException ?? e).Message; }
            Check("Harmony fits " + h + " to its routine", bad == null && n == 1, bad ?? n.ToString());
        }
        hooked = true;
        List<string> after = StockFlights();
        int apart = before.Zip(after, (a, b) => a == b ? 0 : 1).Sum();
        Check("60 stock ships flown at random, " + before.Count + " orders, without our hooks and with them: every number the game gives is the same to the last bit", before.Count == 1800 && before.Count == after.Count && apart == 0, apart + " differ");
        Placing();
        Piped();
        JetScenes();
        Electros(electro);
    }

    private static double Strength { get { return ship.RCSCount; } }

    private static void JetScenes()
    {
        place = 0;
        // ---- peroxide only
        Afloat(7000.0);
        Jet(); Jet();
        CondOwner p = Intake(500.0, false);
        Frame();
        double thrust = Push(1.0);
        Check("two Cobs on one intake: 6.3 S-Lifts' thrust, 2.548 kg/s, off the ship's mass", Near(thrust, 6.3, 1e-5) && Near(In(p), 500.0 - 3.5 * Rate, 1e-6) && Near(ship.Mass, 7000.0 + In(p), 1e-9), thrust + " " + In(p) + " " + ship.Mass);
        Check("  the game's own sums agree: acceleration, kilograms, delta-v", Near(ship.RCSAccelMax * ship.Mass / (Unit * Rate), 6.3, 1e-5) && Near(ship.GetRCSRemain(), In(p), 1e-9) && ship.GetRCSMax() == 1094.0 && Near(ship.DeltaVRemainingRCS * ship.Mass / Unit / (1.8 * In(p)), 1.0, 1e-6), ship.GetRCSRemain() + " " + ship.GetRCSMax());
        Check("  no gas canister to the game, and nitrogen for the jets all comes back", ship.GetRCSCans().Count == 0 && ship.RefuelRCS(100f) == 100f && In(p) < 499.0);

        // ---- both
        Afloat(20000.0);
        for (int i = 0; i < 3; i++) Jet("ItmRCSCluster01");
        Jet(); Jet();
        CondOwner g = Intake(50.0, true); p = Intake(500.0, false);
        Frame();
        thrust = Push(1.0);
        Check("three S-Lifts and two Cobs: 3 + 6.3, the one lot on gas and the other on peroxide, at 0.728 kg/s a unit", Near(thrust, 9.3, 1e-5) && Near(In(g), 50.0 - 3 * Rate, 1e-5) && Near(In(p), 500.0 - 3.5 * Rate, 1e-5), thrust + " " + In(g) + " " + In(p));
        Check("  strength 6.5, and an acceleration to match", Strength == 6.5 && Near(ship.RCSAccelMax * ship.Mass / (Unit * Rate), 9.3, 1e-5));
        Check("  propellant is the kilograms of both", Near(ship.GetRCSRemain(), In(g) + In(p), 1e-9) && ship.GetRCSMax() > 1094.0);
        double half = Push(0.5, 0.3, 0.2);
        Check("  a gentler order: the same share", Near(half, 9.3 * Math.Sqrt(0.13), 1e-4), half.ToString());
        // To the last drop: what the delta-v said is what came.
        double said = ship.DeltaVRemainingRCS * ship.Mass / (Unit * Rate), came = 0.0, least = 99.0; int steps = 0;
        List<double> levels = new List<double>();
        while (steps++ < 100000) { double t = Push(1.0); if (t < 0.01 && ship.GetRCSRemain() < 0.03) break; came += t; if (levels.Count == 0 || Math.Abs(levels[levels.Count - 1] - t) > 1e-3) levels.Add(t); least = Math.Min(least, t); }
        Check("  flown until both are dry, what came is the delta-v it showed at the start (within the last hundredth of a kilogram)", Near(came / said, 1.0, 1e-3), came + " of " + said);
        Check("  its thrust on the way: both, one step with the gas running out, then peroxide alone, one step with that running out", levels.Count == 4 && Near(levels[0], 9.3, 1e-4) && Near(levels[2], 6.3, 1e-4), string.Join(", ", levels.Select(l => l.ToString("0.000")).ToArray()));
        Check("  dry, the ship shows every jet and no propellant, as a stock ship does", Strength == 6.5 && ship.GetRCSRemain() < 0.03);

        // ---- one kind runs out in the middle of a step
        foreach (bool gasShort in new[] { true, false })
        {
            Afloat(20000.0);
            for (int i = 0; i < 3; i++) Jet("ItmRCSCluster01");
            Jet(); Jet();
            g = Intake(gasShort ? 1.0 : 50.0, true); p = Intake(gasShort ? 500.0 : 1.0, false);
            Frame();
            thrust = Push(1.0);
            double hot = Math.Sqrt(1.0 + 1.0 / (3.5 * Rate) * 2.24), want = gasShort ? (1.0 + 3.5 * Rate * 1.8) / Rate : 3 + 3.5 * hot;
            Check((gasShort ? "gas" : "peroxide") + " for only part of a step: " + (gasShort ? "the thrust of what each kind got, and no more drawn from the other" : "gas makes up the rest of the stream, which is the cooler for it"), Near(thrust, want, 1e-4) && In(gasShort ? g : p) < 1e-6 && Near(In(gasShort ? p : g), gasShort ? 500.0 - 3.5 * Rate : 51.0 - 6.5 * Rate, 1e-5), thrust + " for " + want);
            Time(1.0); Frame();
            Check("  the strength and acceleration the game sees are the other's alone", Strength == (gasShort ? 3.5 : 6.5) && Near(ship.RCSAccelMax * ship.Mass / (Unit * Rate), gasShort ? 6.3 : 6.5, 1e-5), Strength.ToString());
            Check("  and it flies on alone", Near(Push(1.0), gasShort ? 6.3 : 6.5, 1e-4));
        }

        // ---- anything else that draws propellant by the kilogram
        Afloat(20000.0);
        for (int i = 0; i < 3; i++) Jet("ItmRCSCluster01");
        Jet(); Jet();
        g = Intake(10.0, true); p = Intake(500.0, false);
        Frame();
        float whole = ship.RemoveGasMass(10f), some = ship.RemoveGasMass(100f);
        Check("10 kg asked is 4.6 of gas and 5.4 of peroxide; of the next 100 the gas gives its last 5.4 and peroxide the rest", Near(whole, 10.0, 1e-5) && Near(some, 100.0, 1e-4) && In(g) < 0.011 && Near(In(p) + In(g), 400.0, 1e-4), whole + " " + some + " " + In(p));

        // ---- what an intake can feed
        Afloat(20000.0);
        for (int i = 0; i < 4; i++) Jet();
        g = Intake(200.0, true); p = Intake(500.0, false);
        Frame();
        thrust = Push(1.0);
        double mixed = Math.Sqrt(1.0 + 2.24 / 2);
        Check("four Cobs on one intake, with gas: the peroxide of two, gas for the rest, and all four at " + mixed.ToString("0.000"), Near(thrust, 7 * mixed, 1e-4) && Near(500.0 - In(p), 3.5 * Rate, 1e-5) && Near(200.0 - In(g), 3.5 * Rate, 1e-5), thrust.ToString());
        Check("  the panel and the console: \"" + Row(Thrusters[0], "Heat") + "\", \"" + Words() + "\"", Row(Thrusters[0], "Heat") == "1.45 times plain gas: too little hot gas" && Words() == "jet gas x1.45");
        thrust = Push(1.0, 0.0, 0.5);
        Check("  at half thrust: the same mixture, half of each", Near(thrust, 3.5 * mixed, 1e-4) && Near(500.0 - In(p), 5.25 * Rate, 1e-5) && Near(200.0 - In(g), 5.25 * Rate, 1e-5), thrust.ToString());
        thrust = Push(1.0, 1.0, 1.0) / Math.Sqrt(2);
        Check("  forward and sideways at once: the same, twice of each", Near(thrust, 7 * mixed, 1e-4) && Near(500.0 - In(p), 12.25 * Rate, 1e-5) && Near(200.0 - In(g), 12.25 * Rate, 1e-5), thrust.ToString());
        Count(g, false); Time(1.0); Frame();
        Check("  no gas: strength 3.5 of the 7, which is what the intake can feed", Near(Strength, 3.5, 1e-5) && Near(Push(1.0), 6.3, 1e-4) && Near(ship.GetRCSRemain(), In(p), 1e-9), Strength.ToString());
        Intake(100.0, false); Frame();
        Check("  a second intake: all four", Near(Push(1.0), 12.6, 1e-4) && Strength == 7.0);

        // ---- peroxide and only stock jets
        Afloat(20000.0);
        Jet("ItmRCSCluster01"); Jet("ItmRCSCluster01"); CondOwner miura = Jet("ItmRCSCluster04");
        g = Intake(50.0, true); p = Intake(500.0, false);
        Frame();
        thrust = Push(1.0);
        Check("only stock jets: they fly on gas alone, the peroxide is no propellant, and its intake says \"" + Row(p, "Feeding") + "\"", Near(thrust, 3.25, 1e-4) && In(p) == 500.0 && Near(ship.GetRCSRemain(), In(g), 1e-9) && ship.GetRCSMax() < 1094.0 && Row(p, "Feeding") == "nothing: no jet aboard takes hot gas", thrust + " " + ship.GetRCSRemain());
        Count(miura, false); Frame();
        Check("  without the Chimera the ship is not one of ours at all", Near(Push(1.0), 2.0, 1e-5) && Row(p, "Feeding") == "nothing: no jet aboard takes hot gas" && In(p) == 500.0 && Near(ship.GetRCSRemain(), In(g), 1e-9));

        // ---- one kind without an intake, or with it off
        Afloat(20000.0);
        Jet("ItmRCSCluster01"); Jet("ItmRCSCluster01"); CondOwner ours = Jet();
        g = Intake(50.0, true); p = Intake(500.0, false);
        Frame();
        Count(p, false); CondOwner off = Intake(-1.0, false, "ItmTsPeroxideIntakeOff"); Frame();
        thrust = Push(1.0);
        Check("the peroxide intake off: all three on gas, nothing from the tank, and its peroxide not counted", Near(thrust, 3.75, 1e-5) && In(p) == 500.0 && Strength == 3.75 && Near(ship.GetRCSRemain(), In(g), 1e-9), thrust + " " + ship.GetRCSRemain());
        Count(p, true); Count(g, false); Frame();
        thrust = Push(1.0);
        Check("the gas intake off: the jet for hot gas alone", Near(thrust, 3.15, 1e-5) && Strength == 1.75 && Near(ship.GetRCSRemain(), In(p), 1e-9), thrust.ToString());
        Count(p, false);
        Check("no intake at all: nothing", Push(1.0) == 0.0);
        Count(g, true); Count(ours, false); Frame();
        Check("the last part of ours gone: the ship is stock again", Strength == 2.0 && (float)fExhaust.GetValue(ship) == 2f && Near(Push(1.0), 2.0, 1e-5));

        // ---- several of each
        Afloat(40000.0);
        for (int i = 0; i < 4; i++) { CondOwner w = Jet("ItmRCSCluster01"); if (i > 1) { Count(w, false); w.mapConds["StatThrustStrength"].fCount = 3.0; w.mapConds["StatThrustExhaustV"].fCount = 1.3; Count(w, true); } }
        for (int i = 0; i < 3; i++) Jet();
        CondOwner g1 = Intake(1.0, true), g2 = Intake(50.0, true), p1 = Intake(3.0, false), p2 = Intake(0.0, false), p3 = Intake(300.0, false);
        Frame();
        thrust = Push(1.0);
        Check("several of each: stock jets of two sorts, each its own thrust, three for hot gas, five intakes, the two that have peroxide giving half each", Near(thrust, 2 + 6 * 1.3 + 9.45, 1e-4) && In(g1) < 1e-6 && Near(In(g2), 51.0 - 8 * Rate, 1e-5) && Near(In(p1), 3.0 - 2.625 * Rate, 1e-5) && Near(In(p3), 300.0 - 2.625 * Rate, 1e-5), thrust + " " + In(g2) + " " + In(p1) + " " + In(p3));
        CondOwner second = Part("ItmTsPeroxideIntake", 0, 0);
        second.tf.position = p3.tf.position; Count(second, true); Frame();
        Check("  two intakes on one tank count it once", Near(ship.GetRCSRemain(), In(g2) + In(p1) + In(p3), 1e-5) && Near(ship.GetRCSMax() - 3 * 1094.0, 2 * GasMax(tankOf[g1]), 1e-6), ship.GetRCSRemain() + " " + ship.GetRCSMax());

        // ---- where only gas is meant
        foreach (string hook in new[] { "KioskPatch", "TakePatch", "StealPatch" })
        {
            Type t = jets.GetNestedType(hook, Any);
            object[] state = { false };
            t.GetMethod("Prefix", Any).Invoke(null, state);
            double shown = ship.GetRCSRemain(), most = ship.GetRCSMax(), had = In(p3), took = ship.RemoveGasMass(5f);
            t.GetMethod("Finalizer", Any).Invoke(null, new object[] { state[0], null });
            Check(hook + ": gas alone is shown, filled and taken", Near(shown, In(g2) + 5.0, 1e-5) && Near(most, 2 * GasMax(tankOf[g1]), 1e-6) && took == 5.0 && In(p3) == had && ship.GetRCSRemain() > had, shown + " " + most + " " + took);
        }
        CondOwner[] cans = ship.GetRCSCans().ToArray();
        Check("the canisters the station's gas row fills are the two of gas; filling them puts nothing in a peroxide tank", cans.Length == 2 && cans.All(c => !c.HasCond("IsTsPeroxideTank")) && ship.RefuelRCS(1f) == 0f && In(p3) == tankOf[p3].GetCondAmount(Fuel) && tankOf[p3].GasContainer == null);
        System.Collections.IList row = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(torch.GetType("Torchship.StationFill+Tank", true)));
        peroxide.GetMethod("Fillable", Any).Invoke(null, new object[] { ship, row });
        Check("the peroxide row lists each tank once", row.Count == 3, row.Count.ToString());
        object plan = torch.GetType("Torchship.StationFill", true).GetMethod("Make", Any).Invoke(null, new object[] { ship });
        Func<string, List<CondOwner>> sells = r => ((System.Collections.IEnumerable)plan.GetType().GetField(r, Any).GetValue(plan)).Cast<object>().Select(t => (CondOwner)t.GetType().GetField("Co", Any).GetValue(t)).ToList();
        Check("the whole kiosk: the gas row has the two canisters, the peroxide row the three tanks, and no other row has a peroxide tank", sells("Rcs").SequenceEqual(cans) && sells("H2O2").Count == 3 && new[] { "O2", "N2", "Rcs", "NH3" }.All(r => sells(r).All(c => !c.HasCond("IsTsPeroxideTank"))), sells("Rcs").Count + " " + sells("H2O2").Count);

        Records();
        Shared();
        Draws();
        Braking();
    }
    private static double GasMax(CondOwner can) { return GasContainer.GetGasMass("N2", can.GetCondAmount("StatGasPressureMax") * can.GetCondAmount("StatVolume") / 293.0 / 0.008314000442624092); }

    /// <summary>The ship put away as the game does it: the figures in its file (Ship.GetJSON), with our hook on them, then read back (InitShip).</summary>
    private static JsonShip PutAway()
    {
        JsonShip file = (JsonShip)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(JsonShip));
        jets.GetNestedType("SavePatch", Any).GetMethod("Prefix", Any).Invoke(null, new object[] { ship, false });
        file.fShallowMass = ship.Mass; file.fShallowRCSRemass = ship.GetRCSRemain(); file.fShallowRCSRemassMax = ship.GetRCSMax(); file.nRCSCount = ship.RCSCount; file.nRCSExhaustV = (float)fExhaust.GetValue(ship);
        jets.GetNestedType("SavePatch", Any).GetMethod("Postfix", Any).Invoke(null, new object[] { ship, file });
        jets.GetNestedType("SavePatch", Any).GetMethod("Finalizer", Any).Invoke(null, new object[] { ship, true, null });
        ship.fShallowRCSRemass = file.fShallowRCSRemass; ship.fShallowRCSRemassMax = file.fShallowRCSRemassMax;
        return file;
    }

    private static void Records()
    {
        foreach (string sort in new[] { "peroxide only", "both", "both, with the gas gone before the end", "stock only" })
        {
            Afloat(20000.0);
            bool gas = sort != "peroxide only", ours = sort != "stock only";
            if (gas) for (int i = 0; i < 3; i++) Jet("ItmRCSCluster01");
            if (ours) { Jet(); Jet(); }
            CondOwner g = gas ? Intake(sort.Length > 10 ? 10.0 : 50.0, true) : null, p = ours ? Intake(500.0, false) : null;
            Frame();
            double gasWas = gas ? In(g) : 0.0, perWas = ours ? In(p) : 0.0;
            JsonShip file = PutAway();
            ship.SyncFuel();
            Check("saved and loaded, " + sort + ": nothing is lost", Near(gas ? In(g) : 0.0, gasWas, 1e-5) && Near(ours ? In(p) : 0.0, perWas, 1e-6));
            // As a record: the file's figures are all there is.
            WatchTests.Set(ship, "fShallowMass", ship.Mass);
            WatchTests.Set(ship, "nLoadState", Ship.Loaded.Shallow);
            fCount.SetValue(ship, file.nRCSCount); fExhaust.SetValue(ship, file.nRCSExhaustV);
            double jetsOn = (gas ? 3 : 0) + (ours ? 3.5 : 0);
            bool same = Near(ship.RCSAccelMax * ship.Mass / (Unit * Rate), jetsOn, 1e-5) && Near(ship.DeltaVRemainingRCS * ship.Mass / Unit, gasWas + perWas, 1e-3);
            double came = 0.0;
            for (int i = 0; i < 6; i++) came += Push(1.0);
            double left = ship.fShallowRCSRemass;
            WatchTests.Set(ship, "nLoadState", Ship.Loaded.Full);
            Frame();
            ship.SyncFuel();
            double used = (gas ? gasWas - In(g) : 0.0) + (ours ? perWas - In(p) : 0.0);
            Check("  held as a record: every jet cold, and the kilograms of both", same, ship.RCSAccelMax.ToString());
            Check("  six seconds flown as a record come out of its tanks when it is loaded: " + (gas ? (gasWas - In(g)).ToString("0.0") + " kg of gas " : "") + (ours ? (perWas - In(p)).ToString("0.0") + " kg of peroxide" : ""), Near(used, came * Rate, 1e-2) && (gas ? In(g) : 0.0) >= 0.0, used + " for " + came * Rate + ", left " + left);
        }
    }

    /// <summary>Wall, generator, tank, intake: one tank, all four ways round.</summary>
    private static void Shared()
    {
        for (int q = 0; q < 4; q++)
        {
            Set(q, 800.0, 0.0, 0.0, 0.0, false);
            double cos = q == 0 ? 1 : q == 2 ? -1 : 0, sin = q == 1 ? 1 : q == 3 ? -1 : 0;
            Func<double, double, Vector2> at = (right, up) => new Vector2((float)(50 + cos * right - sin * up), (float)(50 + sin * right + cos * up));
            fThrusters.SetValue(ship, new List<CondOwner>()); ship.aRCSDistros = new List<CondOwner>();
            Flies();
            WatchTests.Set(ship, "_mass", 7000.0);
            CondOwner intake = Part("ItmTsPeroxideIntake", at(-1, -2.5).x, at(-1, -2.5).y, q);
            foreach (int[] on in new[] { new[] { 0, -3 }, new[] { -1, -3 }, new[] { -2, -3 }, new[] { -1, -2 }, new[] { -2, -2 } }) Stand(intake, at(on[0], on[1]));
            Count(intake, true); CondOwner jet = Part("ItmTsPeroxideJet", 70, 70, q); Stand(jet, new Vector2(70, 70)); Count(jet, true);
            Gap(1.0);
            double fuel = tank.GetCondAmount(Fuel), weight = Weight, sum = 0.0;
            for (int i = 0; i < 60; i++) { Gap(1.0); sum += Push(1.0); }
            Check("turned " + 90 * q + ": wall, generator, tank, intake: a minute of both takes 0.6 kg for the one and 76.4 kg for the other from the one tank, and off the ship's mass", Near(fuel - tank.GetCondAmount(Fuel), 0.6 + 60 * 1.75 * Rate, 1e-3) && Near(weight - Weight, fuel - tank.GetCondAmount(Fuel), 1e-6) && Near(sum, 189.0, 1e-3) && On, (fuel - tank.GetCondAmount(Fuel)) + " " + sum);
            System.Collections.IList row = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(torch.GetType("Torchship.StationFill+Tank", true)));
            peroxide.GetMethod("Fillable", Any).Invoke(null, new object[] { ship, row });
            Check("  and the station's peroxide row has it once", row.Count == 1);
            if (q > 0) continue;
            Console.WriteLine("      the intake shows: " + string.Join("; ", Shown(intake).ToArray()));
            Console.WriteLine("      the jet shows: " + string.Join("; ", Shown(jet).ToArray()));
            Check("the intake says what it feeds and what is left, the jet what that gives it", Row(intake, "Feeding") == "1 jet, before ordinary gas" && Row(intake, "Peroxide") == tank.GetCondAmount(Fuel).ToString("#,0") + " kg" && Row(jet, "Heat") == "1.80 times plain gas");
            Action<string> both = why => Check("  or why not: \"" + why + "\"", Row(intake, "Feeding") == why && (why == "no power" || why == "switched off" || Row(jet, "Heat") == "cold: nothing aboard makes hot gas"), Row(intake, "Feeding") + " / " + Row(jet, "Heat"));
            double had = tank.GetCondAmount(Fuel);
            tank.mapConds[Fuel].fCount = 0.0; both("tank empty"); tank.mapConds[Fuel].fCount = had;
            tank.mapConds["IsDamaged"] = Cond("IsDamaged", 1.0); both("tank broken"); tank.mapConds.Remove("IsDamaged");
            string under = Key(at(0, -2).x, at(0, -2).y);
            List<CondOwner> here = Deck[under]; Deck.Remove(under); both("no tank on its inlet"); Deck[under] = here;
            intake.mapConds["IsOff"] = Cond("IsOff", 1.0); both("no power");
            Action<string> hand = to =>
            {
                Interaction ia = (Interaction)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Interaction));
                ia.strName = "ACTTsPeroxIntake" + to; typeof(Interaction).GetProperty("objThem").SetValue(ia, intake, null);
                Harmony marks = new Harmony("test.marks");      // the game's own also tells the portraits, which are not here
                marks.Patch(AccessTools.Method(typeof(CondOwner), "SetCondAmount"), new HarmonyMethod(typeof(PeroxideRun).GetMethod("Mark", Any)));
                try { peroxide.GetMethod("Done", Any).Invoke(null, new object[] { ia }); } finally { marks.UnpatchSelf(); }
            };
            hand("Off"); both("switched off");
            hand("On"); Check("  switched on again by hand, the game's mark is gone", !intake.HasCond("IsOverrideOff"));
            intake.mapConds["IsSignalOff"] = Cond("IsSignalOff", 1.0); both("switched off");
            intake.mapConds.Remove("IsOff"); intake.mapConds.Remove("IsSignalOff");
            Count(jet, false); Check("  or \"" + Row(intake, "Feeding") + "\"", Row(intake, "Feeding") == "nothing: no jet aboard takes hot gas", Row(intake, "Feeding"));
        }
    }

    private static bool Mark(CondOwner __instance, string strName, double dAmount) { if (dAmount > 0.0) __instance.mapConds[strName] = Cond(strName, dAmount); else __instance.mapConds.Remove(strName); return false; }

    /// <summary>The intake's electricity, through the game's own Powered.UsePower.</summary>
    private static void Draws()
    {
        Afloat(7000.0);
        Jet(); CondOwner p = Intake(500.0, false);
        battery = Part("ItmBattery02", 60, 60); battery.mapConds[Stored].fCount = 10.0;
        Powered b = Works(battery, "TsPeroxideIntake"), w = Works(p, "TsPeroxideIntake");
        w.jsonPI = (JsonPowerInfo)typeof(object).GetMethod("MemberwiseClone", Any).Invoke(w.jsonPI, null);
        w.jsonPI.strIntPowerOn = w.jsonPI.strIntPowerOff = null;
        conduit.aConnectedPowerCOs = new List<Powered> { b };
        Vector2 inlet = p.GetPos("Power"); socket = Key(inlet.x, inlet.y);
        grid = null; Built.Clear();
        Func<bool, double> second = fire => { Time(1.0); if (fire) Push(1.0); double had = battery.GetCondAmount(Stored); usePower.Invoke(w, new object[] { p, w.jsonPI.fAmount }); WatchTests.Set(w, "fUpdateLast", now); return (had - battery.GetCondAmount(Stored)) * 3.6e6; };
        double burning = second(true), idle = second(false), again = second(true);
        Check("the intake draws 50 W in a second with a burn in it and 0.1 W in one without", Near(burning, 50.0, 1e-6) && Near(idle, 0.1, 1e-6) && Near(again, 50.0, 1e-6), burning + " " + idle);
    }

    /// <summary>
    /// The game's own hand-flying autopilot coming to a stop at a point, with one kind running out in the middle of the braking:
    /// how fast the ship goes by that point, and how far past it gets.
    /// </summary>
    private static void Braking()
    {
        Console.WriteLine("      the game's hand-flying autopilot stopping at a point 20 km off; two S-Lifts and two jets for hot gas:");
        double worst = 0.0;
        foreach (double mass in new[] { 7830.0, 15000.0, 30000.0, 60000.0 })
            foreach (string sort in new[] { "both to the end", "peroxide out halfway through braking", "gas out halfway through braking" })
            {
                Afloat(mass);
                Jet("ItmRCSCluster01"); Jet("ItmRCSCluster01"); Jet(); Jet();
                CondOwner g = Intake(1e5, true), p = Intake(1e5, false);
                WatchTests.Set(ship, "_mass", mass - 2e5);
                Frame();
                double top = 0.0, past = 0.0, by = 0.0, v = 0.0; bool cut = false;
                ship.objSS.vPosx = 0.0; ship.objSS.vPosy = -20000.0 / AU;
                for (int i = 0; i < 6000; i++)
                {
                    AIShipManager.AIIntercept2(ship, 0.0, 0.0, 0.0, 0.0);
                    double y = ship.objSS.vPosy * AU, was = v;
                    ship.objSS.vVelY += ship.objSS.vAccRCS.y * 0.1f; ship.objSS.vVelX += ship.objSS.vAccRCS.x * 0.1f;
                    v = ship.objSS.vVelY * AU;
                    ship.objSS.vPosy += ship.objSS.vVelY * 0.1; ship.objSS.vPosx += ship.objSS.vVelX * 0.1;
                    top = Math.Max(top, v);
                    if (y < 0 && ship.objSS.vPosy * AU >= 0 && by == 0.0) by = v;
                    past = Math.Max(past, ship.objSS.vPosy * AU);
                    if (!cut && sort[0] != 'b' && top > 50 && v < top / 2)
                    {
                        cut = true;
                        if (sort[0] == 'p') tankOf[p].mapConds[Fuel].fCount = 0.0; else tankOf[g].GasContainer.mapGasMols1["StatGasMolN2"] = 0.0;
                    }
                }
                Console.WriteLine("        " + mass.ToString("#,0") + " kg, " + sort + ": top " + top.ToString("0") + " m/s, passes the point at " + by.ToString("0.0") + " m/s, gets " + past.ToString("0") + " m past it");
                if (sort[0] != 'b') worst = Math.Max(worst, past);
            }
        Check("it stops within 20 m of the point at worst", worst < 20.0, worst.ToString());
    }
}
