// Acid in the jet gas wearing the jets: the game's own Ship.Maneuver, RemoveGasMass, SyncFuel, plotted course (NavData.TimeAdvance),
// computer pilot's trip (FlyTo.ApplyTripFuel), gas (GasContainer.RemoveGasMass and Run) and breaking (DestCheck.DamageCheck), with
// Torchship's code as built hooked in by the real Harmony. Stood in for: what ExtractorRun and PeroxideJetRun stand in for, and the
// job a breaking part gives itself, which is made with its tests alone and only noted. Part of PeroxideRun, on its deck.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

internal static partial class PeroxideRun
{
    private const double AcidKg = 0.0980785, Life = 0.65;          // kg a mole; kg of acid for a unit of strength, written out again
    private static Type acid;
    private static string queued;

    private static class AcidStubs
    {
        internal static bool Queue(Interaction __1, ref bool __result) { queued = __1.strName; __result = true; return false; }
        /// <summary>The job of that name, if there is one, with the tests it has in the data: the rest of it wants the game's screens.</summary>
        internal static bool Job(string __0, ref Interaction __result)
        {
            JsonInteraction of;
            __result = null;
            if (!DataHandler.dictInteractions.TryGetValue(__0, out of)) return false;
            __result = (Interaction)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Interaction));
            __result.strName = __0;
            __result.CTTestUs = DataHandler.GetCondTrigger(of.CTTestUs); __result.CTTestThem = DataHandler.GetCondTrigger(of.CTTestThem);
            return false;
        }
        internal static bool Crew(ref CondOwner __result) { __result = CrewSim.coPlayer; return false; }
    }

    private static double Damage(CondOwner jet) { return jet.GetCondAmount("StatDamage") / jet.GetCondAmount("StatDamageMax"); }
    private static double Strong_(CondOwner jet) { return jet.HasCond("StatThrustStrength") ? jet.GetCondAmount("StatThrustStrength") : 1.0; }
    /// <summary>The acid that the wear on the ship's jets stands for, kg.</summary>
    private static double Worn(IEnumerable<CondOwner> jets) { return jets.Sum(j => Damage(j) * Strong_(j) * Life / Luck(j)); }
    /// <summary>How fast acid goes at this part.</summary>
    private static double Luck(CondOwner co) { return (double)torch.GetType("Torchship.AcidModel", true).GetMethod("Luck", Any).Invoke(null, new object[] { co.strID }); }
    private static double AcidIn(CondOwner bottle) { return Mol(bottle, "H2SO4") * AcidKg; }
    private static double KgIn(CondOwner bottle) { return Gases.Sum(g => GasContainer.GetGasMass(g, Mol(bottle, g))); }

    /// <summary>A stock intake with a bottle on it that holds real gas, in moles.</summary>
    private static CondOwner Sour(double volume, params object[] gas) { CondOwner intake; return Sour(out intake, volume, gas); }
    private static CondOwner Sour(out CondOwner intake, double volume, params object[] gas)
    {
        intake = Intake(-1.0, true);
        Vector2 at = new Vector2(intake.tf.position.x + 0.5f, intake.tf.position.y + 0.5f);
        CondOwner b = Holds(Part("ItmTsTank1x2Gas", at.x, at.y), volume, 293.0, 41400.0, gas);
        Stand(b, at);
        return b;
    }
    /// <summary>Long Beach's air: 0.79% acid by weight.</summary>
    private static object[] Raw(double mols) { return new object[] { "CO2", mols * 0.9616, "N2", mols * 0.0349, "H2SO4", mols * 0.0035 }; }

    private static void Acids(Harmony stubs)
    {
        acid = torch.GetType("Torchship.Acid", true);
        Console.WriteLine("Acid in the jet gas, in the game's own flying and gas code");
        Type model = torch.GetType("Torchship.AcidModel", true);
        Check("650 g of acid for a unit of strength", (double)model.GetField("KgPerStrength", Any).GetRawConstantValue() == Life);
        // Real gas from here on.
        foreach (MethodBase m in new MethodBase[] { typeof(GasContainer).GetMethods(Any).Single(x => x.Name == "RemoveGasMass"), AccessTools.PropertyGetter(typeof(GasContainer), "Mass"), typeof(GasContainer).GetMethods(Any).Single(x => x.Name == "AddGasMols") })
            stubs.Unpatch(m, HarmonyPatchType.Prefix, "test.stubs");
        Harmony mods = new Harmony("test.acid"), stand = new Harmony("test.acid.stand");
        Func<Type, string, HarmonyMethod> with = (t, name) => new HarmonyMethod(t.GetMethod(name, Any)) { priority = Priority.First };
        stand.Patch(AccessTools.Method(typeof(CondOwner), "AddCondAmount", new[] { typeof(string), typeof(double), typeof(double), typeof(float) }), with(typeof(ExtractorStubs), "Adds"));
        stand.Patch(typeof(GasContainer).GetMethods(Any).Single(m => m.Name == "CheckPressureDifference" && !m.IsStatic), with(typeof(ExtractorStubs), "Calm"));
        stand.Patch(typeof(CondOwner).GetMethods(Any).Single(m => m.Name == "QueueInteraction"), with(typeof(AcidStubs), "Queue"));
        stand.Patch(AccessTools.Method(typeof(CrewSim), "GetSelectedCrew"), with(typeof(AcidStubs), "Crew"));
        stand.Patch(AccessTools.Method(typeof(DataHandler), "GetInteraction"), with(typeof(AcidStubs), "Job"));
        stand.Patch(typeof(MathUtils).GetMethods(Any).Single(m => m.Name == "Rand" && m.ReturnType == typeof(double)), with(typeof(PeroxideRun), "Least"));       // the break is certain; the game rolls for it all the same
        List<string> plain = Flights(false);
        string[] hooks = { "DrawnPatch", "WearPatch", "ManeuverPatch", "CoursePatch", "TripPatch" };
        Check("every hook of the acid is listed here", new HashSet<string>(acid.GetNestedTypes(Any).Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0).Select(t => t.Name)).SetEquals(hooks));
        foreach (string h in hooks)
        {
            string bad = null; int n = 0;
            try { n = mods.CreateClassProcessor(acid.GetNestedType(h, Any)).Patch().Count; } catch (Exception e) { bad = (e.InnerException ?? e).Message; }
            Check("Harmony fits " + h + " to its routine", bad == null && n == 1, bad ?? n.ToString());
        }
        CrewSim.coPlayer = null; CrewSim.aPatchesApplied = null;
        try
        {
            Callers();
            List<string> after = Flights(true);
            Check("30 ships on real gas, clean and sour, flown at random without our hooks and with them: every number the game gives is the same to the last bit, " + plain.Count + " orders", plain.Count == 600 && plain.SequenceEqual(after), plain.Zip(after, (a, b) => a == b ? 0 : 1).Sum() + " differ");
            Burning(); NotBurning(); HotGas(); Heaters_(); Breaking(); Falling(); Telling(); Secret(); Cures(); Scooping();
        }
        finally { stand.UnpatchSelf(); mods.UnpatchSelf(); CrewSim.coPlayer = null; CrewSim.aPatchesApplied = null; }
    }

    /// <summary>Everything in the game that takes a ship's jet gas, found in its code: a new caller has to be looked at.</summary>
    private static void Callers()
    {
        int token = typeof(Ship).GetMethods(Any).Single(m => m.Name == "RemoveGasMass").MetadataToken;
        List<string> found = new List<string>();
        foreach (Type t in typeof(Ship).Assembly.GetTypes())
            foreach (MethodBase m in t.GetMethods(Any | BindingFlags.DeclaredOnly).Cast<MethodBase>().Concat(t.GetConstructors(Any | BindingFlags.DeclaredOnly)))
            {
                byte[] il = null;
                try { MethodBody b = m.GetMethodBody(); il = b == null ? null : b.GetILAsByteArray(); } catch (Exception) { }
                for (int i = 0; il != null && i + 4 < il.Length; i++) if ((il[i] == 0x28 || il[i] == 0x6F) && BitConverter.ToInt32(il, i + 1) == token) { found.Add(t.Name + "." + m.Name); break; }
            }
        string[] burns = { "FlyTo.ApplyTripFuel", "NavData.TimeAdvance", "Ship.Maneuver" }, others = { "PirateShakeDown.StealFuel", "Ship.SyncFuel", "TakeFuel.RunCommand" };
        List<string> rest = found.Where(f => !f.StartsWith("GUIStarSystemMonitor", StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal).ToList();
        Check("the game takes jet gas in these places and no others: burns (" + string.Join(", ", burns) + "), the rest not (" + string.Join(", ", others) + ", and its debugging screen)", rest.SequenceEqual(burns.Concat(others).OrderBy(f => f, StringComparer.Ordinal)), string.Join(", ", found.ToArray()));
    }

    private static List<string> Flights(bool ours)
    {
        List<string> all = new List<string>();
        System.Random r = new System.Random(5);
        place = 0;
        for (int n = 0; n < 30; n++)
        {
            Sea(5000 + r.NextDouble() * 60000);
            for (int i = r.Next(5); i >= 0; i--) Jet("ItmRCSCluster0" + (1 + r.Next(3)));
            double sour = n % 2 * r.NextDouble() * 0.01;
            CondOwner a = Sour(0.787, "N2", 500 + r.NextDouble() * 5000, "H2SO4", 5000 * sour), b = Sour(0.1, "CO2", 100 + r.NextDouble() * 500, "O2", 50.0);
            for (int s = 0; s < 20; s++)
            {
                ship.Maneuver((float)(r.NextDouble() - 0.5), (float)(r.NextDouble() - 0.5), (float)(r.NextDouble() - 0.5), 0, (float)(r.NextDouble() * 2));
                all.Add(Bits(ship.objSS.vAccRCS.x, ship.objSS.vAccRCS.y, ship.objSS.fW, ship.RCSCount, ship.RCSAccelMax, ship.GetRCSRemain(), ship.Mass, Mols(a), Mols(b), Mol(a, "H2SO4")));
            }
            if (ours && n % 2 == 0 && Thrusters.Any(j => j.GetCondAmount("StatDamage") != 0.0)) Check("clean gas wears nothing", false);
        }
        return all;
    }

    private static void Burning()
    {
        // ---- by hand: the acid that left, on every jet by its strength, whatever the steps
        List<double> each = new List<double>();
        foreach (double step in new[] { 1.0 / 60, 0.25, 1.0, 15.0, 60.0 })
        {
            Sea(20000.0);
            CondOwner[] all = { Jet("ItmRCSCluster01"), Jet("ItmRCSCluster01"), Jet("ItmRCSCluster02"), Jet("ItmRCSCluster03") };       // 1, 1, 1.5, 1.75
            CondOwner b = Sour(0.787, Raw(13000));
            double had = AcidIn(b), kg = KgIn(b);
            for (double t = 0; t < 60.0 - 1e-6; t += step) Push(step);
            double gone = had - AcidIn(b);
            each.Add(gone);
            Check("a minute at full thrust, " + (step < 0.1 ? "sixty frames" : step + " s") + (step < 0.1 ? " a second" : " a step") + ": " + (kg - KgIn(b)).ToString("0") + " kg of gas with " + gone.ToString("0.000") + " kg of acid, all of it on the jets, each by its strength and its luck",
                gone > 1.0 && Alike(Worn(all), gone, 1e-6) && all.All(j => Alike(Damage(j), gone * Luck(j) / (Life * 5.25), 1e-6)), Worn(all) + " of " + gone + "; " + string.Join(" ", all.Select(j => Damage(j).ToString("R")).ToArray()));
        }
        Check("  the same total whatever the step", each.All(g => Alike(g, each[0], 1e-4)), string.Join(", ", each.Select(g => g.ToString("R")).ToArray()));

        // ---- a gentle order, turning only, and a ship held against drag: by what is burnt
        Sea(20000.0);
        CondOwner jet = Jet("ItmRCSCluster01"), bottle = Sour(0.787, Raw(13000));
        double was = AcidIn(bottle);
        ship.Maneuver(0f, 0f, 0.3f, 0, 2f); ship.Maneuver(0.1f, 0f, 0f, 0, 2f);
        Check("turning, and a tenth of thrust sideways: what they burnt", Alike(Worn(new[] { jet }), was - AcidIn(bottle), 1e-6) && Damage(jet) > 0.0);

        // ---- more than one vessel, the first clean
        Sea(20000.0);
        jet = Jet("ItmRCSCluster01");
        CondOwner clean = Sour(0.1, "N2", 100.0), sour = Sour(0.1, "N2", 900.0, "H2SO4", 10.0);
        Push(3.0); bool none = Damage(jet) == 0.0 && Mols(clean) < 100.0;
        for (int i = 0; i < 3; i++) Push(1.0);
        was = 10.0 * AcidKg - AcidIn(sour);
        Check("two bottles, the first clean: no wear until it is empty, then the second's acid", none && Mols(clean) < 1e-6 && was > 0.0 && Alike(Worn(new[] { jet }), was, 1e-6), none + " " + was + " " + Worn(new[] { jet }));

        // ---- gas on its way into the vessel
        Sea(20000.0);
        jet = Jet("ItmRCSCluster01"); sour = Sour(0.1, "N2", 900.0);
        sour.GasContainer.mapDGasMols["StatGasMolH2SO4"] = 100.0; sour.GasChanged = true;
        Push(1.0);
        Check("acid put in since the vessel was last looked at counts", Alike(Worn(new[] { jet }), 100.0 * AcidKg - AcidIn(sour), 1e-6) && Damage(jet) > 0.0);

        // ---- a course the console flies, at any speed of time
        Harmony h = new Harmony("test.acid.courses");
        h.Patch(AccessTools.Method(typeof(AIShipManager), "GetAIShipByRegID"), new HarmonyMethod(typeof(CourseStubs).GetMethod("NoPilot", Any)));
        try
        {
            each.Clear();
            foreach (double step in new[] { 0.1, 1.0, 60.0, 600.0, 3600.0 })
            {
                Sea(20000.0); ship.aNavs = new List<CondOwner>(); ship.strRegID = "TEST";
                CondOwner[] two = { Jet("ItmRCSCluster01"), Jet("ItmRCSCluster02") };
                CondOwner b = Sour(0.787, Raw(13000));
                was = AcidIn(b);
                double used; Fly(3600.0, step, 80.0, out used, tankless);
                each.Add(was - AcidIn(b));
                Check("a plotted burn of 80 kg in an hour, " + step + " s a step: its " + each.Last().ToString("0.000") + " kg of acid on the jets", each.Last() > 0.5 && Alike(Worn(two), each.Last(), 1e-6), Worn(two).ToString());
            }
            Check("  the same total at every speed", each.All(g => Alike(g, each[0], 1e-3)), string.Join(", ", each.Select(g => g.ToString("R")).ToArray()));
        }
        finally { h.UnpatchSelf(); }

        // ---- a computer pilot's trip, for a ship that is loaded but not in full
        Sea(20000.0); jet = Jet("ItmRCSCluster01"); sour = Sour(0.787, Raw(13000)); was = AcidIn(sour);
        WatchTests.Set(ship, "nLoadState", Ship.Loaded.Edit);
        object trip = Trip();
        MethodInfo pay = trip.GetType().GetMethod("ApplyTripFuel", Any);
        pay.Invoke(trip, new object[] { 0.25 }); pay.Invoke(trip, new object[] { 0.5 });
        Check("a computer pilot's trip, half of 100 kg paid: by the same rule", was - AcidIn(sour) > 0.3 && Alike(Worn(new[] { jet }), was - AcidIn(sour), 1e-6), (was - AcidIn(sour)) + " " + Worn(new[] { jet }));
        WatchTests.Set(ship, "nLoadState", Ship.Loaded.Shallow); ship.fShallowRCSRemass = 100.0; double worn = Damage(jet);
        pay.Invoke(trip, new object[] { 1.0 }); ship.Maneuver(0f, 1f, 0f, 0, 1f);
        Check("a ship held only as a record burns by its record, and nothing wears", ship.fShallowRCSRemass < 51.0 && Damage(jet) == worn, ship.fShallowRCSRemass.ToString());
    }
    private static CondOwner tankless { get { CondOwner c = Intake(0.0, true); Count(c, false); return c; } }      // for Fly, which measures a bottle of its own kind

    private static object Trip(double kg = 100.0)
    {
        Type fly = typeof(Ostranauts.Ships.Commands.FlyTo);
        object trip = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(fly), dto = Activator.CreateInstance(fly.GetNestedType("TripFuelDTO", Any));
        dto.GetType().GetField("FuelCost").SetValue(dto, kg);
        fly.GetField("_tripFuelDTO", Any).SetValue(trip, dto);
        fly.BaseType.GetProperty("ShipUs").GetSetMethod(true).Invoke(trip, new object[] { ship });
        return trip;
    }

    private static void NotBurning()
    {
        Sea(20000.0);
        CondOwner jet = Jet("ItmRCSCluster01"), b = Sour(0.787, "N2", 9000.0, "H2SO4", 1000.0);
        double had = AcidIn(b);
        ship.RemoveGasMass(20f);                                                         // as a transfer, theft and the debugging screen call it
        bool taken = AcidIn(b) < had; had = AcidIn(b);
        WatchTests.Set(ship, "fShallowRCSRemass", ship.GetRCSRemain() - 20.0); ship.SyncFuel();       // brought in line with its record
        bool synced = AcidIn(b) < had; had = AcidIn(b);
        ship.Maneuver(0f, 0f, 0f, 2, 1f); ship.Maneuver(0f, 0f, 0f, 0, 1f);
        Check("gas taken by a transfer, by theft, or to match the ship's record, and the jets' noise alone: acid goes, nothing wears", taken && synced && AcidIn(b) == had && Damage(jet) == 0.0, taken + " " + synced + " " + Damage(jet));
        Push(1.0);
        Check("  and the next burn does", Damage(jet) > 0.0);
    }

    private static void HotGas()
    {
        // ---- peroxide carries none; the ordinary gas of a mixed stream does
        Sea(20000.0);
        CondOwner[] cold = { Jet("ItmRCSCluster01"), Jet("ItmRCSCluster01") }, cobs = { Jet(), Jet() };
        CondOwner b = Sour(0.787, "N2", 9000.0, "H2SO4", 1000.0); Intake(500.0, false); Frame();
        double had = AcidIn(b);
        Push(1.0);
        Check("two S-Lifts on sour gas beside two Cobs on peroxide: the S-Lifts wear, by all of it, and the Cobs do not", Alike(Worn(cold), had - AcidIn(b), 1e-6) && Damage(cold[0]) > 0.0 && cobs.All(j => Damage(j) == 0.0), Worn(cold) + " " + Worn(cobs));
        Sea(20000.0);
        cold = new[] { Jet("ItmRCSCluster01"), Jet("ItmRCSCluster01") }; cobs = new[] { Jet(), Jet(), Jet(), Jet() };        // 7 of strength on an intake for 3.5
        b = Sour(0.787, "N2", 9000.0, "H2SO4", 1000.0); Intake(500.0, false); Frame();
        had = AcidIn(b);
        Push(1.0);
        Check("four Cobs whose peroxide is half their gas: they wear half as fast as the S-Lifts beside them, and it all adds up", Alike(Damage(cobs[0]) / Luck(cobs[0]), Damage(cold[0]) / Luck(cold[0]) / 2, 1e-5) && Alike(Worn(cold.Concat(cobs)), had - AcidIn(b), 1e-6), Damage(cobs[0]) + " " + Damage(cold[0]));
        had = AcidIn(b); double before = Worn(cold.Concat(cobs));
        WatchTests.Set(ship, "nLoadState", Ship.Loaded.Edit);
        object trip = Trip(2.0); trip.GetType().GetMethod("ApplyTripFuel", Any).Invoke(trip, new object[] { 0.5 });
        Check("  and on a computer pilot's trip", had - AcidIn(b) > 0.1 && Alike(Worn(cold.Concat(cobs)) - before, had - AcidIn(b), 1e-5), (Worn(cold.Concat(cobs)) - before) + " of " + (had - AcidIn(b)));
        // ---- a jet that heats its own gas: twice the wear, while it does
        double[] worn = new double[3];
        for (int i = 0; i < 3; i++)
        {
            Sea(20000.0);
            CondOwner battery2 = Store(i == 0 ? 0.0 : 80.0), head = Head(2, battery2), kiln = i < 2 ? null : Four(battery2);
            b = Sour(1.0, "N2", 9000.0, "H2SO4", 300.0); Second(); had = AcidIn(b);
            Push(1.0); worn[i] = Worn(new[] { head }) / (had - AcidIn(b));
            Check("a Serenade " + new[] { "without power", "heating its own gas", "whose gas comes hot from a kiln, its own heater idle" }[i] + ": " + worn[i].ToString("0.000") + " times the ordinary wear (\"" + Heat(head) + "\")", Alike(worn[i], i == 1 ? 2.0 : 1.0, 1e-5), Heat(head));
        }
        // ---- the stock Chimera: twice with power, and always on a computer pilot's ship, where it is always hot
        foreach (string how in new[] { "without power", "with power", "a computer pilot's" })
        {
            Sea(20000.0);
            CondOwner head = Head(0, Store(how == "with power" ? 80.0 : 0.0));
            if (how[0] == 'a') { ship.strRegID = "TEST"; ship.IsAIShip = true; }
            b = Sour(1.0, "N2", 9000.0, "H2SO4", 300.0); Second(); had = AcidIn(b);
            Push(1.0); double times = Worn(new[] { head }) / (had - AcidIn(b));
            Check("a Chimera, " + how + ": " + times.ToString("0.000"), Alike(times, how == "without power" ? 1.0 : 2.0, 1e-5));
        }
    }

    /// <summary>What a gas heater's wear stands for, kg of acid: its strength is what it can bring to full heat, and it goes twice as fast as a cold jet.</summary>
    private static double Boiled(CondOwner h, double kw) { return Damage(h) * kw / (Rate * Gas1 * 2.0625) * Life / 2 / Luck(h); }

    private static void Heaters_()
    {
        foreach (string kind in new[] { "Barrel", "Module", "Kiln", "Orochi", "Compressore" })
        {
            double kw = new Dictionary<string, double> { { "Barrel", 700 }, { "Module", 900 }, { "Kiln", 1700 }, { "Orochi", 1050 }, { "Compressore", 350 } }[kind];
            List<double> got = new List<double>();
            foreach (string how in new[] { "on", "unpowered", "off" })
            {
                Sea(20000.0);
                CondOwner jiko = Fed(), h = Heats(kind, -1.0, Store(how == "unpowered" ? 0.0 : 80.0)), b = Sour(1.0, "N2", 9000.0, "H2SO4", 100.0);
                if (how == "off") { Count(h, false); h.mapConds["IsOff"] = Cond("IsOff", 1.0); Count(h, true); }
                Second(); double had = AcidIn(b);
                Push(1.0);
                got.Add(Boiled(h, kw) / (had - AcidIn(b)));
                if (!Alike(Worn(new[] { jiko }), had - AcidIn(b), 1e-5)) got.Add(double.NaN);        // the jet it feeds goes at the cold rate, hot or not
            }
            Check("the " + kind + " heating a Jiko's gas wears by all the acid in it, and the Jiko at the cold rate; without power, or switched off, the heater does not wear", got.Count == 3 && Alike(got[0], 1.0, 1e-4) && got[1] == 0.0 && got[2] == 0.0, string.Join(" ", got.Select(g => g.ToString()).ToArray()));
        }
        {
            Sea(20000.0);
            CondOwner store = Store(80.0), barrel = Two(store), kiln = Four(store), s = Jet("ItmRCSCluster01"), j = Fed(), b = Sour(1.0, "N2", 9000.0, "H2SO4", 100.0); Second(); double had = AcidIn(b);
            Push(1.0);
            double half = (had - AcidIn(b)) / 2;
            Check("a barrel and a kiln, with a Jiko and an S-Lift: only the Jiko's gas passes them, shared by their kilowatts", Alike(Boiled(barrel, 700), half * 700 / 2400, 1e-4) && Alike(Boiled(kiln, 1700), half * 1700 / 2400, 1e-4) && Alike(Worn(new[] { s }), half, 1e-4) && Alike(Worn(new[] { j }), half, 1e-4), Boiled(barrel, 700) + " " + Boiled(kiln, 1700) + " " + half);
            Sea(20000.0);
            store = Store(80.0); kiln = Four(store); j = Fed(); Intake(500.0, false); b = Sour(1.0, "N2", 9000.0, "H2SO4", 100.0); Second();
            Push(1.0);
            Check("all its gas from peroxide: neither the kiln nor the Jiko wears", Damage(kiln) == 0.0 && Damage(j) == 0.0, Damage(kiln) + " " + Damage(j));
        }
        List<string> wrong = new List<string>();
        foreach (string kind in new[] { "Barrel", "Module", "Kiln", "Orochi", "Compressore" })
            foreach (double step in new[] { 0.05, 1000.0 })
            {
                Sea(1e6); CrewSim.coPlayer = null;
                CondOwner h = Heats(kind, -1.0, Store(1e6)); Fed().mapConds["StatDamageMax"].fCount = 0.0; Sour(1e6, "N2", 1e8, "H2SO4", 1e7); Second();
                double life = h.GetCondAmount("StatDamageMax"); int n = 0; string job = null;
                while (job == null && n++ < 500) { Push(step); job = Breaks(h); }
                string into = Becomes(job);
                if (into != "ItmTsHeater" + kind + "Dmg" || !DataHandler.dictCOs.ContainsKey(into) || h.GetCondAmount("StatDamage") > life * 1e-6 || h.GetCondAmount("StatDamage") < 0.0 || step > 1 && n != 1 || step < 1 && n < 5) wrong.Add(kind + " " + step + ": " + n + " " + job + " " + into);
            }
        Check("each of the five heaters, worn through slowly and in one enormous burn: the game's own check breaks it into its own damaged form, with nothing over", wrong.Count == 0, string.Join("; ", wrong.ToArray()));
    }

    /// <summary>The game's own check of a worn part, from its own definition: what it then does to itself, or null.</summary>
    private static string Breaks(CondOwner jet)
    {
        string line = DataHandler.dictCOs[jet.strCODef].aUpdateCommands.First(c => c.StartsWith("Destructable,StatDamage,", StringComparison.Ordinal));
        DestCheck check = new DestCheck();
        check.SetData(line.Split(','), jet);
        queued = null;
        check.DamageCheck(jet);
        return queued;
    }
    /// <summary>What a job changes a part into.</summary>
    private static string Becomes(string job) { JsonInteraction ia; Loot l; return job != null && DataHandler.dictInteractions.TryGetValue(job, out ia) && ia.objLootModeSwitch != null && DataHandler.dictLoot.TryGetValue(ia.objLootModeSwitch, out l) ? Head(l.aCOs[0]) : null; }
    private static string Head(string line) { return line.Split('=')[0]; }

    private static void Breaking()
    {
        List<string> kinds = DataHandler.dictCOs.Where(c => { string[] s = (c.Value.aStartingConds ?? new string[0]).Select(Head).ToArray(); return s.Contains("IsRCSCluster") && s.Contains("IsInstalled") && !s.Contains("IsOff") && !s.Contains("IsDamaged"); }).Select(c => c.Key).OrderBy(n => n, StringComparer.Ordinal).ToList();
        List<string> wrong = new List<string>();
        foreach (string kind in kinds)
            foreach (double dose in new[] { 0.01, 1.0, 1e4 })                            // a hundredth of its life a burn, all of it, and ten thousand times that
            {
                Sea(20000.0); CrewSim.coPlayer = null;
                CondOwner jet = Jet(kind), b; Frame();
                double life = jet.GetCondAmount("StatDamageMax"), strong = Strong_(jet);
                b = Sour(1e6, "H2SO4", 1e9);
                float step = (float)(dose * Life / Rate / Luck(jet)); int burns = 0;
                string job = null;
                while (job == null && burns++ < 200) { Push(step); job = Breaks(jet); }
                double left = jet.GetCondAmount("StatDamage");
                string into = Becomes(job);
                bool ok = into == kind + "Dmg" && DataHandler.dictCOs.ContainsKey(into) && left >= 0.0 && left < life * 1e-6 && burns >= (dose < 1 ? 99 : 1) && burns <= (dose < 1 ? 102 : 2);
                if (!ok) wrong.Add(kind + " at " + dose + ": " + burns + " burns, " + job + " to " + into + ", " + left + " left of " + life);
            }
        Check("each of the " + kinds.Count + " gas jets, " + string.Join(", ", kinds.ToArray()) + ", worn through a hundredth at a time, in one burn, and in one ten thousand times too big: it lasts its 650 g a unit by its luck, the game's own check breaks it into its own damaged form, and nothing is left over to go on to that", kinds.Count >= 11 && wrong.Count == 0, string.Join("; ", wrong.ToArray()));

        // At its end and not yet broken, it is left alone; damaged jets are not in the game's list.
        Sea(20000.0);
        CondOwner one = Jet("ItmRCSCluster01"), two = Jet("ItmRCSCluster01");
        one.mapConds["StatDamage"].fCount = 5.99;
        Sour(1e3, "H2SO4", 1e6);
        for (int i = 0; i < 20; i++) Push(0.02);
        double end = one.GetCondAmount("StatDamage");
        Check("a jet at its end waits there for the game to break it, while the other goes on wearing", end >= 6.0 && end < 6.0 + 1e-7 && Damage(two) > 0.2 && Damage(two) < 1.0, end + " " + Damage(two));
    }

    // ---------------------------------------------------------------- jets that break part way

    private static double[] when;                   // the second each jet of the ship broke at
    private static List<CondOwner> fleet;

    /// <summary>What the game does in the next frame: parts at their end break, and are no longer the ship's.</summary>
    private static void Settle(double at)
    {
        foreach (CondOwner j in fleet.Where(j => Thrusters.Contains(j)).ToList()) if (Breaks(j) != null) { Count(j, false); when[fleet.IndexOf(j)] = at; }
        Frame();
    }
    private static CondOwner Set_(int jets, string kind = "ItmRCSCluster01", double volume = 1000.0)
    {
        Sea(20000.0); ship.aNavs = new List<CondOwner>(); ship.strRegID = "TEST"; CrewSim.coPlayer = null;
        int from = ids; ids = 5000;                 // the same jets, with the same luck, every time
        fleet = Enumerable.Range(0, jets).Select(i => Jet(kind)).ToList();
        ids = Math.Max(from, 6000);
        when = fleet.Select(j => 0.0).ToArray();
        return Sour(volume, Raw(1e6));
    }

    private static void Falling()
    {
        // ---- by hand or an autopilot: twelve S-Lifts at full thrust on raw gas, at every length of step, the game breaking them in between
        const double raw = 0.0035 * AcidKg / (0.9616 * 0.04401 + 0.0349 * 0.0280134 + 0.0035 * AcidKg);
        List<string> wrong = new List<string>();
        double worstGas = 0.0, worstTime = 0.0;
        foreach (double seconds in new[] { 100.0, 150.0, 230.0, 400.0 })
            foreach (double step in new[] { 0.05, 1.0, 10.0, 50.0, 1e9 })
            {
                CondOwner b = Set_(12); double had = KgIn(b), sour = AcidIn(b), thrust = 12.0;
                double[] due = fleet.Select(j => Life / raw / Rate / Luck(j)).ToArray();         // when each is due, s
                for (double t = 0.0; t < seconds - 1e-6; )
                {
                    double dt = Math.Min(step, seconds - t);
                    int firing = Thrusters.Count; double was = KgIn(b), got = Push(dt);
                    t += dt;
                    if (Math.Abs(got - firing) > 1e-4 || Math.Abs(was - KgIn(b) - firing * Rate * dt) > 1e-3 * firing * dt * Rate) wrong.Add(step + " s steps at " + t + ": push " + got + " of " + firing + " jets for " + (was - KgIn(b)) + " kg");
                    Settle(t);
                }
                for (int i = 0; i < 12; i++)
                {
                    bool broken = when[i] > 0.0;
                    if (broken != due[i] < seconds - 0.01 && Math.Abs(due[i] - seconds) > 0.1) wrong.Add(step + " s steps, " + seconds + " s: jet " + i + (broken ? " broke" : " did not break") + ", due at " + due[i]);
                    if (broken) worstTime = Math.Max(worstTime, step < 2 ? Math.Abs(when[i] - due[i]) : 0.0);
                    else if (!Alike(Damage(fleet[i]), seconds / due[i], 1e-3)) wrong.Add(step + " s steps, " + seconds + " s: jet " + i + " at " + Damage(fleet[i]) + " and not " + seconds / due[i]);
                }
                worstGas = Math.Max(worstGas, step < 0.1 ? Math.Abs(had - KgIn(b) - Rate * due.Sum(d => Math.Min(d, seconds))) : 0.0);
            }
        Check("twelve S-Lifts flat out on raw Long Beach gas for 100, 150, 230 and 400 s, in steps from a twentieth of a second to one of the whole: the same jets break and the rest are worn the same, the push and the gas are those of the jets that fire (within " + worstTime.ToString("0.00") + " s, " + worstGas.ToString("0.0") + " kg)", wrong.Count == 0 && worstTime <= 1.01 && worstGas < 5.0, string.Join("; ", wrong.Take(8).ToArray()));

        // ---- the last one gone
        CondOwner last = Set_(2); for (int i = 0; i < 300; i++) { Push(1.0); Settle(i); }
        double kg = KgIn(last), pushed = Push(1.0);
        Check("with every jet broken: no push, and no gas drawn", Thrusters.Count == 0 && pushed == 0.0 && KgIn(last) == kg, pushed + " " + (kg - KgIn(last)));

        // ---- a plotted course of the player's, long enough to break them all
        Harmony h = new Harmony("test.acid.courses");
        h.Patch(AccessTools.Method(typeof(AIShipManager), "GetAIShipByRegID"), new HarmonyMethod(typeof(CourseStubs).GetMethod("NoPilot", Any)));
        h.Patch(typeof(Ship).GetMethods(Any).Single(m => m.Name == "StopManeuver"), new HarmonyMethod(typeof(CourseStubs).GetMethod("Note", Any)));
        h.Patch(typeof(Ship).GetMethods(Any).Single(m => m.Name == "LogAdd"), new HarmonyMethod(typeof(CourseStubs).GetMethod("Note", Any)));
        if (DataHandler.dictStrings == null) DataHandler.dictStrings = new Dictionary<string, string>();
        DataHandler.dictStrings["NAV_LOG_AP_DISABLED"] = DataHandler.dictStrings["OBJV_NAV_AUTOPILOT_DESC"] = "stopped";
        try
        {
            wrong.Clear(); double[] first = null; List<string> spent = new List<string>();
            foreach (double step in new[] { 0.5, 5.0, 60.0, 3600.0, 21600.0 })
            {
                CondOwner b = Set_(12); double had = KgIn(b), used;
                string how = Fly(21600.0, step, 5000.0, out used, tankless, n => Settle(n + 1));
                used = had - KgIn(b); Settle(1e6);
                double[] worn = fleet.Select((j, i) => when[i] > 0.0 ? 1.0 : Damage(j)).ToArray();
                if (first == null) first = worn;
                spent.Add(used.ToString("0") + " kg at " + step + " s");
                double most = fleet.Max(j => Luck(j)), breaks = 12 * Life / raw / most;
                if (how != "ended" || when.Count(w => w > 0.0) != 1 || !worn.Zip(first, (x, y) => Alike(x, y, 1e-6)).All(x => x) || used < breaks * 0.999 || used > breaks + 5000.0 * step / 21600.0 + 1.0) wrong.Add(step + " s: " + how + ", " + when.Count(w => w > 0.0) + " broken, " + used + " kg, " + string.Join(" ", worn.Select(w => w.ToString("0.000")).ToArray()));
            }
            Check("a plotted six-hour burn of 5,000 kg of raw gas, enough for the twelve four times over, in steps of half a second to one time skip of six hours: every time one jet breaks, the console ends the course there as the game does with a jet gone, and the eleven are worn alike (" + string.Join(", ", spent.ToArray()) + ")", wrong.Count == 0, string.Join("; ", wrong.ToArray()));

            // ---- a computer pilot flies its course to the end whatever breaks, as the game has it
            wrong.Clear(); first = null;
            foreach (double part in new[] { 900.0, 1400.0, 5000.0 })
            {
                first = null;
                foreach (double step in new[] { 2.0, 60.0, 3600.0, 21600.0 })
                {
                    CondOwner b = Set_(12); ship.IsAIShip = true; double had = KgIn(b), used;
                    string how = Fly(21600.0, step, part, out used, tankless, n => Settle(n + 1)); Settle(1e6);
                    double[] worn = fleet.Select((j, i) => when[i] > 0.0 ? 1.0 : Damage(j)).ToArray();
                    if (first == null) first = worn;
                    if (how != "flown" || !Alike(had - KgIn(b), part, 1e-3) || !worn.Zip(first, (x, y) => Math.Abs(x - y) < 0.01).All(x => x)) wrong.Add(part + " kg, " + step + " s: " + how + " " + (had - KgIn(b)) + " " + string.Join(" ", worn.Select(w => w.ToString("0.000")).ToArray()));
                }
                if (part < 1000 && (first.All(w => w == 1.0) || first.All(w => w < 1.0))) wrong.Add("nothing to see at " + part);
            }
            Check("a computer pilot's course on 900, 1,400 and 5,000 kg: flown to its end on the gas set for it, those left taking the share of those that break, and the same jets broken at every step from 2 s to six hours", wrong.Count == 0, string.Join("; ", wrong.ToArray()));

            // ---- a course that counts on heat, and the heater that gives it breaks
            wrong.Clear();
            foreach (double step in new[] { 0.5, 60.0, 3600.0 })
            {
                CondOwner b = Set_(6, "ItmTsJiko"), store = Store(1e6), kiln = Four(store), barrel = Four(store); Second(); Second();
                WatchTests.Set(kiln, "_strID", "first"); WatchTests.Set(barrel, "_strID", "second"); foreach (CondOwner x in fleet) x.mapConds["StatDamageMax"].fCount *= 10.0;      // the kilns go first
                double used; string how = Fly(3600.0, step, 3000.0, out used, tankless, n => { if (Breaks(kiln) != null) Count(kiln, false); if (Breaks(barrel) != null) Count(barrel, false); Settle(n + 1); });
                int gone = new[] { kiln, barrel }.Count(k => Damage(k) >= 1.0 || Breaks(k) != null || !((List<CondOwner>)electro.GetMethod("Fitted", Any).Invoke(null, new object[] { ship })).Contains(k));
                if (how != "ended" || gone != 1 || Thrusters.Count != 6 || fleet.Any(j => Damage(j) >= 1.0)) wrong.Add(step + " s: " + how + ", " + gone + " heaters gone, " + Thrusters.Count + " jets, " + used + " kg, " + Damage(kiln) + " " + Damage(barrel) + " " + string.Join(" ", fleet.Select(j => Damage(j).ToString("0.00")).ToArray()));
            }
            Check("a course plotted hot for six Jikos on two kilns: when the first kiln breaks there is not the heat for it, and it ends there at any step, with one kiln and all six jets left", wrong.Count == 0, string.Join("; ", wrong.ToArray()));
        }
        finally { h.UnpatchSelf(); }

        // ---- a mixture of everything, at random: no exception, nothing past its end, no wear on what is broken
        wrong.Clear(); System.Random r = new System.Random(9);
        for (int n = 0; n < 60; n++)
        {
            CondOwner b = Set_(1 + r.Next(5), r.Next(2) == 0 ? "ItmRCSCluster01" : "ItmTsJiko"), store = Store(1e6);
            fleet.Add(Head(r.Next(HeadNames.Length), store)); fleet.Add(Jet()); when = new double[fleet.Count];
            List<CondOwner> hot = new List<CondOwner>(); for (int i = r.Next(3); i > 0; i--) hot.Add(r.Next(2) == 0 ? Two(store) : Four(store));
            if (r.Next(2) == 0) Intake(50.0 * r.NextDouble(), false);
            Second(); Dictionary<CondOwner, double> gone = new Dictionary<CondOwner, double>();
            for (int s = 0; s < 40; s++)
            {
                double dt = Math.Pow(10, r.NextDouble() * 5 - 2), was = KgIn(b), firing = Thrusters.Sum(j => Strong_(j));
                double got = Push(dt);
                if (double.IsNaN(got) || got < 0.0 || got > firing * 2.1 || was - KgIn(b) > firing * Rate * dt * 1.001) wrong.Add("ship " + n + ": " + got + " from " + firing);
                foreach (CondOwner c in fleet.Concat(hot)) if (Damage(c) > 1.0 + 1e-8 || gone.ContainsKey(c) && Damage(c) != gone[c]) wrong.Add("ship " + n + ": " + c.strCODef + " at " + Damage(c));
                foreach (CondOwner c in hot) if (!gone.ContainsKey(c) && Breaks(c) != null) { Count(c, false); gone[c] = Damage(c); }
                Settle(s + 1);
                for (int i = 0; i < fleet.Count; i++) if (when[i] == s + 1) gone[fleet[i]] = Damage(fleet[i]);
                Second();
            }
        }
        Check("60 ships of mixed jets and heaters, with peroxide or without, 40 burns each of a hundredth of a second to a quarter of an hour, breaking as they go: nothing goes wrong, no push without gas, and what is broken wears no more", wrong.Count == 0, string.Join("; ", wrong.Take(6).ToArray()));
    }

    private static CondOwner Person(string id) { CondOwner p = Part("ItmBattery02", 90, 90); WatchTests.Set(p, "_strID", id); WatchTests.Set(p, "aMyShips", new HashSet<string>()); p.mapConds["IsHuman"] = Cond("IsHuman", 1.0); return p; }

    private static void Telling()
    {
        const string warning = "Warning: Abnormal wear rate on the RCS thrusters.", hot = "Warning: Abnormal wear rate on the gas heaters.";
        CrewSim.aPatchesApplied = new List<string>();
        Func<int, CondOwner[]> set = n =>
        {
            Sea(20000.0); ship.strRegID = "MINE";
            CrewSim.coPlayer = Person("player");
            CondOwner[] all = Enumerable.Range(0, n).Select(i => Jet("ItmRCSCluster01")).ToArray();
            Said.Clear();
            return all;
        };
        CondOwner[] j = set(2); Sour(0.787, "N2", 13000.0); Push(1.0);
        Check("clean gas: nothing said", Said.Count == 0);
        j = set(2); Sour(0.787, Raw(13000)); for (int i = 0; i < 10; i++) Push(1.0);
        Check("the first acid burnt: wear, and nothing said, nor marked in the save", Said.Count == 0 && Damage(j[0]) > 0.0 && CrewSim.aPatchesApplied.Count == 0, string.Join(" / ", Said.ToArray()));
        // A third, and the end. part: of the life of the first of them.
        Action<CondOwner[], double> burn = (jets2, part) => { for (int i = 0; i < 20; i++) Push((float)(part / 20 * Life / Rate / Luck(jets2[0]))); };
        string called = DataHandler.dictCOs["ItmRCSCluster01"].strNameFriendly;
        StarSystem.fEpoch = 1e6;
        j = set(1); foreach (CondOwner x in j) x.strNameFriendly = called;
        Sour(1e4, "H2SO4", 1e6); burn(j, 0.32);
        bool quiet = Said.Count == 0; burn(j, 0.04);
        Check("one jet at a third of its life, one line: \"" + string.Join(" / ", Said.ToArray()) + "\"", quiet && Said.SequenceEqual(new[] { warning }), Damage(j[0]).ToString());
        burn(j, 0.62); quiet = Said.Count == 1; burn(j, 0.04); burn(j, 0.3);
        Check("  and when it breaks, nothing more", quiet && Damage(j[0]) >= 1.0 && Said.SequenceEqual(new[] { warning }), string.Join(" / ", Said.ToArray()));

        j = set(2); foreach (CondOwner x in j) { x.strNameFriendly = called; x.AddCondAmount("StatDamage", 0.3 * x.GetCondAmount("StatDamageMax")); }
        j[1].AddCondAmount("StatDamage", 0.3 * j[1].GetCondAmount("StatDamageMax")); Sour(1e4, "H2SO4", 1e6); burn(j, 0.02); quiet = Said.Count == 0; burn(j, 0.03);
        Check("one worn to 30% by something else, that acid takes past a third: warned; another worn past it before, no cause for one", quiet && Said.SequenceEqual(new[] { warning }) && Damage(j[0]) < 0.36, string.Join(" / ", Said.ToArray()));
        j = set(1); j[0].AddCondAmount("StatDamage", 0.4 * j[0].GetCondAmount("StatDamageMax")); Sour(1e4, "H2SO4", 1e6); burn(j, 0.3);
        Check("  that one alone: not a word", Said.Count == 0 && Damage(j[0]) > 0.6, string.Join(" / ", Said.ToArray()));
        j = set(1); foreach (CondOwner x in j) x.strNameFriendly = called; Sour(1e4, "H2SO4", 1e6); Push((float)(2 * Life / Rate / Luck(j[0])));
        Check("a fresh jet taken past a third and to its end in one step: not a word", Said.Count == 0 && Damage(j[0]) >= 1.0, string.Join(" / ", Said.ToArray()));
        j = set(12); Sour(1000.0, Raw(1e6)); double at = 0.0; while (Said.Count == 0 && at < 100.0) { Push(0.05); at += 0.05; }
        double soon = Life / 0.0078657 / Rate / j.Max(x => Luck(x)) / 3;
        Check("twelve fresh S-Lifts flat out on raw Long Beach gas: warned after " + at.ToString("0.0") + " s, when the weakest is a third gone", Math.Abs(at - soon) < 0.1 && Said.SequenceEqual(new[] { warning }), soon.ToString());

        // One warning an hour, while crew restore them as they go.
        j = set(3); foreach (CondOwner x in j) x.strNameFriendly = called; Sour(1e4, "H2SO4", 1e6);
        List<int> told = new List<int>();
        for (int t = 0; t < 180; t++)
        {
            StarSystem.fEpoch = 2e6 + 60 * t; int was = Said.Count;
            burn(j, 0.6 * Luck(j[0]) / j.Max(x => Luck(x)));
            if (Said.Count > was) told.Add(t);
            foreach (CondOwner x in j) x.mapConds["StatDamage"].fCount = 0.0;
        }
        Check("jets worn past a third and restored every minute for three hours: told at minutes " + string.Join(", ", told.Select(t => t.ToString()).ToArray()), told.SequenceEqual(new[] { 0, 60, 120 }) && Said.All(l => l == warning), Said.Count.ToString());

        // Several at the same moment, and heaters.
        j = set(4); foreach (CondOwner x in j) WatchTests.Set(x, "_strID", "twins");
        Sour(1e4, "H2SO4", 1e6); burn(j, 0.6); burn(j, 0.6);
        Check("four at a third, and then broken, at once: \"" + string.Join("\", \"", Said.ToArray()) + "\"", Said.SequenceEqual(new[] { warning }) && j.All(x => Damage(x) >= 1.0));
        Sea(1e6); ship.strRegID = "MINE"; CrewSim.coPlayer = Person("player"); Said.Clear();
        CondOwner cells = Store(1e6), kiln = Four(cells), other = Four(cells); kiln.strNameFriendly = other.strNameFriendly = "Obuya Kiln"; j = new[] { kiln, other }.OrderByDescending(x => Luck(x)).ToArray();
        for (int i = 0; i < 6; i++) Jet("ItmTsShire").strNameFriendly = "Shire"; foreach (CondOwner x in Thrusters) x.mapConds["StatDamageMax"].fCount = 1e9; fleet = Thrusters.ToList();
        Sour(1e4, "N2", 1e6, "H2SO4", 1e4); Second();
        // Shires heat their own gas as well; on two kilns the stream passes the kilns first.
        for (int i = 0; i < 4000 && Damage(j[0]) < 1.0; i++) { Push(0.01); if (i % 50 == 0) Second(); }
        Check("gas heaters, up to the first break: \"" + string.Join("\", \"", Said.ToArray()) + "\"", Said.SequenceEqual(new[] { hot }) && Damage(j[0]) >= 1.0, string.Join(" / ", Said.ToArray()) + " " + Damage(kiln) + " " + Damage(other));
        Sea(1e6); ship.strRegID = "MINE"; CrewSim.coPlayer = Person("player"); Said.Clear();
        kiln = Four(Store(1e6)); CondOwner jiko = Fed(); foreach (CondOwner x in new[] { kiln, jiko }) x.mapConds["StatDamage"].fCount = 0.33 * x.GetCondAmount("StatDamageMax");
        Sour(1e4, "N2", 1e6, "H2SO4", 1e4); Second(); Push(1.0);
        Check("both over the line in one step: \"" + string.Join("\", \"", Said.ToArray()) + "\"", Said.SequenceEqual(new[] { "Warning: Abnormal wear rate on the RCS thrusters and the gas heaters." }), Damage(kiln) + " " + Damage(jiko));
        // Somebody else's.
        CrewSim.aPatchesApplied.Clear();
        j = set(1); WatchTests.Set(CrewSim.coPlayer, "_objShip", null); Sour(1e4, "H2SO4", 1e6); burn(j, 1.2);
        Check("another's ship: the same wear, and not a word", Said.Count == 0 && Damage(j[0]) >= 1.0 && CrewSim.aPatchesApplied.Count == 0, string.Join(" / ", Said.ToArray()));
        j = set(1); ship.IsAIShip = true; Sour(1e4, "H2SO4", 1e6); burn(j, 1.2);
        bool riding = Said.Count == 0; CrewSim.coPlayer.GetShipsOwned().Add("MINE"); Push(1.0);
        CondOwner fresh = Jet("ItmRCSCluster01"); burn(new[] { fresh }, 0.5);
        Check("aboard a ship a computer pilot flies: not a word; aboard one the player owns: told", riding && Said.Count > 0 && Said[0] == warning && Damage(fresh) > 0.33, riding + " " + string.Join(" / ", Said.ToArray()));
        CrewSim.coPlayer = null; CrewSim.aPatchesApplied = null;

        // ---- before it hurts
        Sea(20000.0); CondOwner intake, b = Sour(out intake, 0.787, Raw(13000)), good, plain = Sour(out good, 0.787, "N2", 13000.0);
        MethodInfo rows = torch.GetType("Torchship.Coolant", true).GetMethod("Rows", Any, null, new[] { typeof(CondOwner) }, null);
        Func<CondOwner, List<string>> shown = c => { System.Collections.IEnumerable all = (System.Collections.IEnumerable)rows.Invoke(null, new object[] { c }); return all == null ? new List<string>() : all.Cast<object>().Select(r => r.GetType().GetField("Label").GetValue(r) + ": " + Value(r)).ToList(); };
        Check("a stock intake on a sour bottle: \"" + string.Join(", ", shown(intake).ToArray()) + "\"; on a clean one, no line", shown(intake).SequenceEqual(new[] { "Acid: 0.79%" }) && shown(good).Count == 0, string.Join(", ", shown(good).ToArray()));
        Type module = typeof(Ostranauts.UI.MegaToolTip.DataModules.GasModule);
        Func<CondOwner, string, string> line = (c, gas) =>
        {
            object m = typeof(WatchTests).GetMethod("Alive", Any).MakeGenericMethod(module).Invoke(null, null);
            module.GetField("_co", Any).SetValue(m, c);
            return (string)module.GetMethod("UpdateGasString", Any).Invoke(m, new object[] { "StatGasPp" + gas, "StatGasMol" + gas });
        };
        Check("the bottle: \"" + string.Join(", ", shown(b).ToArray()) + "\"; a clean one, no line", shown(b).SequenceEqual(new[] { "Acid: 0.79%" }) && shown(plain).Count == 0, string.Join(", ", shown(plain).ToArray()));
        Check("  the game's own line for it as the game writes it: \"" + line(b, "H2SO4") + "\"", line(b, "H2SO4").StartsWith("4.46 kg |  ", StringComparison.Ordinal), line(b, "H2SO4"));
        b.mapConds["IsRoom"] = Cond("IsRoom", 1.0);
        Check("  a room has no line", shown(b).Count == 0);
    }

    /// <summary>The player is not told what wears the jets: every text in the mod's code, and every text of its parts in the game's data.</summary>
    private static void Secret()
    {
        HashSet<string> texts = new HashSet<string>(StringComparer.Ordinal); int unread = 0;
        foreach (Type t in torch.GetTypes())
            foreach (MethodBase m in t.GetMethods(Any | BindingFlags.DeclaredOnly).Cast<MethodBase>().Concat(t.GetConstructors(Any | BindingFlags.DeclaredOnly)))
            {
                if (m.GetMethodBody() == null) continue;
                try { foreach (KeyValuePair<System.Reflection.Emit.OpCode, object> i in PatchProcessor.ReadMethodBody(m)) if (i.Value is string) texts.Add((string)i.Value); }
                catch (Exception)
                {
                    // Harmony will not read a method of a generic class, or one whose types are not here: look for its strings by hand.
                    unread++;
                    byte[] il = m.GetMethodBody().GetILAsByteArray();
                    for (int i = 0; i + 4 < il.Length; i++) if (il[i] == 0x72 && il[i + 4] == 0x70) try { texts.Add(m.Module.ResolveString(BitConverter.ToInt32(il, i + 1))); } catch (Exception) { }
                }
            }
        int code = texts.Count;
        foreach (JsonCondOwner c in DataHandler.dictCOs.Values.Where(c => c.strName.StartsWith("ItmTs", StringComparison.Ordinal))) foreach (string s in new[] { c.strNameFriendly, c.strNameShort, c.strDesc }) if (s != null) texts.Add(s);
        // The counters at Titan Shipyards are overlays, not parts, so their names and descriptions are looked for by themselves.
        List<string> counters = new List<string>();
        foreach (object c in (Array)torch.GetType("Torchship.YardModel", true).GetField("Counters", Any).GetValue(null))
            foreach (string of in new[] { "Name", "Desc" }) if (c.GetType().GetField(of, Any).GetValue(c) != null) counters.Add((string)c.GetType().GetField(of, Any).GetValue(c));      // those at Port Yangshan have none yet
        Check("the names and descriptions of Titan Shipyards' two counters are among the texts read here", counters.Count == 4 && counters.All(s => s.Length > 0 && texts.Contains(s)), string.Join(" | ", counters.Where(s => !texts.Contains(s)).ToArray()));
        Func<string, string, bool> has = (s, words) => System.Text.RegularExpressions.Regex.IsMatch(s, words, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        List<string> acids = texts.Where(s => has(s, "acid|H2SO4|sul(ph|f)ur|corro|contaminated|impur|sour gas")).OrderBy(s => s, StringComparer.Ordinal).ToList();
        string[] known = {
            "Acid", "H2SO4", "StatGasMolH2SO4",
            "Sulphuric acid in the air outside, by weight of what the scoop would bottle.", "Sulphuric acid in the gas this intake draws, by weight.", "Sulphuric acid in the gas in this vessel, by weight.",
            "Gas the scoop is bottling now. It takes a share of the air crossing its 4 m2 mouth, about 3.9% of it in cold air and 3.1% in warm, so more speed and thicker air bring more. Smoke is knocked out and goes overboard; everything else is kept, sulphuric acid too. Too hot: the scoop has shut its mouth until the rammed air cools. No vessel: none stands on its outlet, and what it takes in goes back out with the cooling air. Vessel full: it is at its rating." };
        Check(code + " texts in the mod's code and " + (texts.Count - code) + " more of its parts: acid is in these and no others, and none of them speaks of jets, wear or a cure", code > 1000 && texts.Count > code && acids.SequenceEqual(known.OrderBy(s => s, StringComparer.Ordinal)) && !acids.Any(s => has(s, @"\bjets?\b|thruster|RCS|\bwear|\bworn|heater|\bburn|damage|\bbreak|broken|clean|\bvent|climb|extractor|waste")),
            unread + " read by hand; " + string.Join(" | ", acids.Except(known).Concat(known.Except(acids)).ToArray()));
    }

    /// <summary>A part's "Acid" line in its info panel, or null if it has none.</summary>
    private static string AcidRow(CondOwner of)
    {
        System.Collections.IEnumerable all = (System.Collections.IEnumerable)torch.GetType("Torchship.Coolant", true).GetMethod("Rows", Any, null, new[] { typeof(CondOwner) }, null).Invoke(null, new object[] { of });
        if (all != null) foreach (object r in all) if ((string)r.GetType().GetField("Label").GetValue(r) == "Acid") return Value(r);
        return null;
    }

    private static void Cures()
    {
        // ---- the gas extractor
        Harmony ex = new Harmony("test.acid.extractor");
        ex.CreateClassProcessor(torch.GetType("Torchship.Extractors+StepPatch", true)).Patch();
        ex.Patch(AccessTools.PropertyGetter(typeof(CondOwner), "Item"), new HarmonyMethod(typeof(ExtractorStubs).GetMethod("ItemOf", Any)) { priority = Priority.First });
        ex.Patch(typeof(Item).GetMethods(Any).Single(m => m.Name == "SetAlt" && m.GetParameters().Length > 1), new HarmonyMethod(typeof(ExtractorStubs).GetMethod("Alt", Any)));
        HarmonyMethod inRoom = new HarmonyMethod(typeof(ExtractorStubs).GetMethod("InRoom", Any)) { priority = Priority.First };
        ex.Patch(typeof(Ship).GetMethods(Any).Single(m => m.Name == "GetCOsAtWorldCoords1"), null, inRoom);
        ex.Patch(typeof(Ship).GetMethods(Any).Single(m => m.Name == "GetAllDockedShips"), new HarmonyMethod(typeof(ExtractorStubs).GetMethod("Alone", Any)));
        ex.Patch(typeof(Ship).GetMethods(Any).Single(m => m.Name == "GetCOByID"), new HarmonyMethod(typeof(ExtractorStubs).GetMethod("Find", Any)));
        double co2, waste, had, inRoomWas;
        object[] product;
        try
        {
            Cabin(1e4, 0);
            CondOwner x = Machine(true), feed = Bottled(0, 0, 0.787, Raw(8000)), a = Bottled(2, 2, 0.787), b = Bottled(2, 3, 0.787), rest = Bottled(0, 5, 0.1);
            SetTo(x, 'A', "CO2"); had = Mol(feed, "H2SO4"); inRoomWas = Mol(cabin, "H2SO4");
            Goes(1100);
            co2 = Mol(a, "CO2"); waste = Mol(rest, "H2SO4");
            Check("a canister of Long Beach air through the gas extractor, set to carbon dioxide and nitrogen: no acid in either product, all of it in the waste, none in the room", Mol(a, "H2SO4") == 0.0 && Mol(b, "H2SO4") == 0.0 && Alike(waste, had, 1e-5) && Mol(cabin, "H2SO4") == inRoomWas && co2 > 7600, co2 + " " + waste + " of " + had);
            product = new object[] { "CO2", co2, "H2SO4", Mol(a, "H2SO4") };
            Cabin(1e4, 0); x = Machine(true); feed = Bottled(0, 0, 0.787, Raw(8000)); Bottled(2, 2, 0.787); Bottled(2, 3, 0.787); SetTo(x, 'A', "CO2");
            Goes(1100);
            Check("  with no vessel on its waste ring the acid goes into the room: " + (Mol(cabin, "H2SO4") * GasR * 295.0 / 1e4 * 1000).ToString("0") + " Pa in 10,000 m3, " + (Mol(cabin, "H2SO4") * GasR * 295.0 / 60).ToString("0.0") + " kPa in a cabin of 60", Alike(Mol(cabin, "H2SO4"), had, 1e-5));
        }
        finally { ex.UnpatchSelf(); cabin = null; Items.Clear(); }
        Sea(20000.0);
        CondOwner jet = Jet("ItmRCSCluster01"), clean = Sour(0.787, product);
        for (int i = 0; i < 100; i++) Push(1.0);
        Check("  its carbon dioxide burnt for 100 s: no wear", Damage(jet) == 0.0 && Mol(clean, "CO2") < co2);

        // ---- venting and refilling
        Sea(20000.0);
        jet = Jet("ItmRCSCluster01"); CondOwner tank2 = Sour(0.787, Raw(8000));
        foreach (string g in Gases) tank2.GasContainer.mapDGasMols["StatGasMol" + g] = -Mol(tank2, g);          // as a pump to the outside takes the last of it
        tank2.GasChanged = true; tank2.GasContainer.Run();
        double over = ship.RefuelRCS(300f);
        for (int i = 0; i < 100; i++) Push(1.0);
        Check("vented empty and refilled at the kiosk with 300 kg of nitrogen: no wear in 100 s", over == 0.0 && KgIn(tank2) > 200.0 && Damage(jet) == 0.0, over + " " + KgIn(tank2) + " " + Damage(jet));

        // ---- through one of our couplers, and seen on the intake
        foreach (string t in new[] { "FittingLookup", "FittingThrusterDraw", "FittingThrusterGauge", "FittingThrusterMax", "FittingThrusterCans" }) ex.CreateClassProcessor(torch.GetType("Torchship." + t, true)).Patch();
        ex.Patch(typeof(Ship).GetMethods(Any).Single(m => m.Name == "GetAllDockedShips"), new HarmonyMethod(typeof(ExtractorStubs).GetMethod("Alone", Any)));
        try
        {
            Sea(20000.0);
            jet = Jet("ItmRCSCluster01");
            CondOwner intake = Intake(-1.0, true);
            Vector2 on = new Vector2(intake.tf.position.x + 0.5f, intake.tf.position.y + 0.5f), beside = on + new Vector2(1f, 0f);
            CondOwner cross = Part("ItmTsCouplerCross", on.x, on.y); Stand(cross, on);
            CondOwner far = Holds(Part("ItmTsTank1x2Gas", beside.x, beside.y), 0.787, 293.0, 41400.0, Raw(8000)); Stand(far, beside);
            foreach (int i in new[] { 1, 2, 3 }) Set(cross, "IsTsTapOpen" + i, 1.0);
            had = AcidIn(far); Push(10.0);
            string says = AcidRow(intake);
            Check("fed through a coupler: the acid from the bottle beyond it wears the jet, and the intake says \"" + says + "\"", had - AcidIn(far) > 0.05 && Alike(Worn(new[] { jet }), had - AcidIn(far), 1e-6) && says == "0.79%", had - AcidIn(far) + " " + Worn(new[] { jet }));
            foreach (int i in new[] { 1, 2, 3 }) Set(cross, "IsTsTapOpen" + i, 0.0);
            Check("  its taps shut: no line", AcidRow(intake) == null, AcidRow(intake));
        }
        finally { ex.UnpatchSelf(); }

        // ---- mending: the game's jobs, on every jet
        List<string> wrong = new List<string>();
        List<JsonInstallable> jobs = DataHandler.dictInstallables.Values.Where(i => i.strJobType == "repair" && i.strActionCO != null).ToList();
        foreach (string kind in DataHandler.dictCOs.Where(c => { string[] s = (c.Value.aStartingConds ?? new string[0]).Select(Head).ToArray(); return s.Contains("IsRCSCluster") && s.Contains("IsInstalled") && !s.Contains("IsOff") && !s.Contains("IsDamaged"); }).Select(c => c.Key))
        {
            if (!jobs.Any(i => i.strActionCO == kind && i.strProgressStat == "StatDamage")) wrong.Add(kind + " cannot be restored");
            if (!jobs.Any(i => i.strActionCO == kind + "Dmg" && i.strProgressStat == "StatRepairProgress" && i.aLootCOs != null && i.aLootCOs.Contains(kind))) wrong.Add(kind + "Dmg cannot be repaired");
        }
        Check("the game has a job to restore each worn jet, and one to repair each broken one back into itself", wrong.Count == 0, string.Join("; ", wrong.ToArray()));
        Sea(20000.0); jet = Jet("ItmRCSCluster01"); Sour(1e3, "H2SO4", 1e6); Push(0.4);
        double worn = Damage(jet); jet.AddCondAmount("StatDamage", -jet.GetCondAmount("StatDamage")); Push(0.4);
        Check("restored, it is as new, and acid wears it again at the same rate", worn > 0.2 && Alike(Damage(jet), worn, 1e-3), worn + " " + Damage(jet));
    }

    private static double PriceOf(string gas) { return double.Parse(DataHandler.dictLoot["GasPrices"].aCOs.First(l => Head(l) == gas).Split('x')[1], System.Globalization.CultureInfo.InvariantCulture); }

    private static void Scooping()
    {
        Type scoops = torch.GetType("Torchship.Scoops", true), modelT = torch.GetType("Torchship.ScoopModel", true), airT = modelT.GetNestedType("Air", Any), stateT = scoops.GetNestedType("State", Any);
        Func<double, double, double, double, double, object> airOf = (co2, n2, h2so4, smoke, k) =>
        {
            object a = Activator.CreateInstance(airT, true);
            airT.GetField("TempK", Any).SetValue(a, k); airT.GetField("DrivingK", Any).SetValue(a, k + 4.0); airT.GetField("Speed", Any).SetValue(a, 100.0);
            foreach (KeyValuePair<string, double> g in new Dictionary<string, double> { { "CO2", co2 }, { "N2", n2 }, { "H2SO4", h2so4 }, { "Smoke", smoke } }) airT.GetMethod("With", Any).Invoke(a, new object[] { g.Key, g.Value });
            return a;
        };
        System.Collections.IDictionary states = (System.Collections.IDictionary)scoops.GetField("States", Any).GetValue(null);
        Sea(20000.0);
        CondOwner scoop = Part("ItmTsScoop", 50, 50); foreach (string off in new[] { "IsOff", "IsOverrideOff" }) scoop.mapConds.Remove(off);
        Vector2 outlet = scoop.GetPos("TsScoopOut");
        CondOwner into = Holds(Part("ItmTsTank1x2Gas", outlet.x, outlet.y), 13.2, 293.0, 41400.0);
        Stand(into, outlet);
        object state = Activator.CreateInstance(stateT, true); states[scoop] = state;
        Func<string, string> row = label => { foreach (object r in (System.Collections.IEnumerable)scoops.GetMethod("Rows", Any).Invoke(null, new object[] { scoop })) if ((string)r.GetType().GetField("Label").GetValue(r) == label) return Value(r); return null; };
        Action<object, double> second = (a, s) => scoops.GetMethod("Run", Any).Invoke(null, new object[] { scoop, state, a, s });
        object beach = airOf(137.6, 4.9, 0.5, 0.2, 336.0);         // about Long Beach
        double kg = 0.0;
        for (int i = 0; i < 60; i++) { second(beach, 1.0); kg += (double)stateT.GetField("Kg", Any).GetValue(state); }
        double ratio = Mol(into, "H2SO4") / Mol(into, "CO2");
        Check("the scoop over Long Beach, a minute at 100 m/s: " + kg.ToString("0") + " kg, the acid in it by its share of the air, all of it in the tank and off nothing else, and no smoke", Alike(KgIn(into), kg, 1e-6) && Alike(ratio, 0.5 / 137.6, 1e-6) && Mol(into, "Smoke") == 0.0 && Mol(into, "H2SO4") > 0.0, KgIn(into) + " " + kg + " " + ratio);
        Check("  its panel: \"Acid: " + row("Acid") + "\"", row("Acid") == "0.79%", row("Acid"));
        Check("  \"Airspeed: " + row("Airspeed") + "\", \"Ram temp: " + row("Ram temp") + "\"", row("Airspeed") == "100 m/s" && row("Ram temp") == "340.00K" && row("Catch").EndsWith(" kg/s"), row("Catch"));
        object fast = airOf(137.6, 4.9, 0.5, 0.2, 336.0); airT.GetField("DrivingK", Any).SetValue(fast, 493.0); second(fast, 1.0);
        Check("  rammed too hot: \"Mouth: " + row("Mouth") + "\", \"Catch: " + row("Catch") + "\", " + row("Ram temp"), row("Mouth") == "SHUT: HOT AIR" && row("Catch") == "too hot" && row("Ram temp") == "493.00K");
        object still = airOf(137.6, 4.9, 0.5, 0.2, 336.0); airT.GetField("Speed", Any).SetValue(still, 0.0); airT.GetField("DrivingK", Any).SetValue(still, 336.0); second(still, 1.0);
        Check("  standing still: no airspeed, and no ram temperature", row("Airspeed") == "no airspeed" && row("Catch") == "no airspeed" && row("Ram temp") == "-", row("Airspeed") + " " + row("Ram temp"));
        scoop.mapConds["IsOff"] = Cond("IsOff", 1.0); second(beach, 1.0);
        Check("  it says so with the mouth shut or no power too, before any is taken in", row("Acid") == "0.79%" && row("Catch") == "no power", row("Catch"));
        scoop.mapConds.Remove("IsOff");
        double was = Mol(into, "H2SO4"); second(airOf(60.0, 2.2, 0.0, 0.0, 210.0), 60.0);
        Check("  above the acid: \"Acid: " + row("Acid") + "\", and none comes in", row("Acid") == "none outside" && Mol(into, "H2SO4") == was && KgIn(into) > kg);
        for (int i = 0; i < 20; i++) second(beach, 60.0);
        double all = KgIn(into), sour = AcidIn(into);
        Check("  the tank fills to its rating and no further: " + all.ToString("#,0") + " kg with " + sour.ToString("0.0") + " kg of acid, some of it from above the clouds", Kpa(into) <= 41400.0 * 1.0001 && row("Catch") == "vessel full" && all > 9000, Kpa(into) + " " + row("Catch"));
        // The figures for the author: a Bulk Tank filled at Long Beach and nowhere else.
        into = Holds(into, 13.2, 293.0, 41400.0); for (int i = 0; i < 40; i++) second(beach, 60.0);
        sour = AcidIn(into);
        Console.WriteLine("      a Bulk Tank of Long Beach air: " + KgIn(into).ToString("#,0") + " kg, " + sour.ToString("0.0") + " kg of acid, its acid worth $" + (sour * PriceOf("H2SO4")).ToString("#,0") + " in the game's table, and the same weight of carbon dioxide $" + (sour * PriceOf("CO2")).ToString("#,0"));
        states.Remove(scoop);
    }
}
