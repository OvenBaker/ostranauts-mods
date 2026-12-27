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
    private const double AcidKg = 0.0980785, Life = 25.0;          // kg a mole; kg of acid for a unit of strength, written out again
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
    private static double Worn(IEnumerable<CondOwner> jets) { return jets.Sum(j => Damage(j) * Strong_(j) * Life); }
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
        Check("25 kg of acid for a unit of strength", (double)model.GetField("KgPerStrength", Any).GetRawConstantValue() == Life);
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
        string[] hooks = { "DrawnPatch", "ManeuverPatch", "CoursePatch", "TripPatch", "VesselPatch" };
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
            Burning(); NotBurning(); HotGas(); Breaking(); Telling(); Cures(); Scooping();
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
            Check("a minute at full thrust, " + (step < 0.1 ? "sixty frames" : step + " s") + (step < 0.1 ? " a second" : " a step") + ": " + (kg - KgIn(b)).ToString("0") + " kg of gas with " + gone.ToString("0.000") + " kg of acid, all of it on the jets, each losing the same part of its life",
                gone > 1.0 && Alike(Worn(all), gone, 1e-6) && all.All(j => Alike(Damage(j), gone / (Life * 5.25), 1e-6)), Worn(all) + " of " + gone + "; " + string.Join(" ", all.Select(j => Damage(j).ToString("R")).ToArray()));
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
        CondOwner clean = Sour(0.1, "N2", 100.0), sour = Sour(0.1, "N2", 900.0, "H2SO4", 100.0);
        Push(3.0); bool none = Damage(jet) == 0.0 && Mols(clean) < 100.0;
        for (int i = 0; i < 3; i++) Push(1.0);
        was = 100.0 * AcidKg - AcidIn(sour);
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
                double used; Fly(3600.0, step, 200.0, out used, tankless);
                each.Add(was - AcidIn(b));
                Check("a plotted burn of 200 kg in an hour, " + step + " s a step: its " + each.Last().ToString("0.000") + " kg of acid on the jets", each.Last() > 1.0 && Alike(Worn(two), each.Last(), 1e-6), Worn(two).ToString());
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

    private static object Trip()
    {
        Type fly = typeof(Ostranauts.Ships.Commands.FlyTo);
        object trip = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(fly), dto = Activator.CreateInstance(fly.GetNestedType("TripFuelDTO", Any));
        dto.GetType().GetField("FuelCost").SetValue(dto, 100.0);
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
        Sea(20000.0); jet = Jet("ItmRCSCluster01"); b = Sour(0.787, "N2", 9000.0, "H2SO4", 1000.0);
        BepInEx.Configuration.ConfigEntry<bool> flag = new BepInEx.Configuration.ConfigFile(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ts-acid-test-" + System.Diagnostics.Process.GetCurrentProcess().Id + ".cfg"), false).Bind("Jets", "AcidWear", false);
        FieldInfo setting = torch.GetType("Torchship.Plugin", true).GetField("AcidWear", Any);
        setting.SetValue(null, flag); Push(1.0); bool off = Damage(jet) == 0.0 && AcidRow(ship.aRCSDistros[0]) == (100 * AcidIn(b) / KgIn(b)).ToString("0.00") + "%"; flag.Value = true; Push(1.0);
        Check("the setting off: no wear, and the intake gives the share without the warning; on again: wear", off && Damage(jet) > 0.0);
        setting.SetValue(null, null);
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
        Check("four Cobs whose peroxide is half their gas: they wear half as fast as the S-Lifts beside them, and it all adds up", Alike(Damage(cobs[0]), Damage(cold[0]) / 2, 1e-5) && Alike(Worn(cold.Concat(cobs)), had - AcidIn(b), 1e-6), Damage(cobs[0]) + " " + Damage(cold[0]));
        had = AcidIn(b); double before = Worn(cold.Concat(cobs));
        WatchTests.Set(ship, "nLoadState", Ship.Loaded.Edit);
        object trip = Trip(); trip.GetType().GetMethod("ApplyTripFuel", Any).Invoke(trip, new object[] { 0.5 });
        Check("  and on a computer pilot's trip", had - AcidIn(b) > 1.0 && Alike(Worn(cold.Concat(cobs)) - before, had - AcidIn(b), 1e-5), (Worn(cold.Concat(cobs)) - before) + " of " + (had - AcidIn(b)));
        // ---- heated: the same rate
        double[] worn = new double[2];
        for (int i = 0; i < 2; i++)
        {
            Sea(20000.0);
            CondOwner battery2 = Store(i == 0 ? 0.0 : 80.0), head = Head(2, battery2);
            b = Sour(0.787, "N2", 9000.0, "H2SO4", 1000.0); Second(); had = AcidIn(b);
            Push(1.0); worn[i] = Damage(head);
            Check("a Serenade " + (i == 0 ? "cold" : "hot") + ": " + (100 * worn[i]).ToString("0.00") + "% for " + (had - AcidIn(b)).ToString("0.000") + " kg", Alike(Worn(new[] { head }), had - AcidIn(b), 1e-6) && worn[i] > 0.0, Row(head, "Heat"));
        }
        Check("  the same hot as cold", Alike(worn[0], worn[1], 1e-6), worn[0] + " " + worn[1]);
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
                float step = (float)(dose * Life / Rate); int burns = 0;
                string job = null;
                while (job == null && burns++ < 200) { Push(step); job = Breaks(jet); }
                double left = jet.GetCondAmount("StatDamage");
                string into = Becomes(job);
                bool ok = into == kind + "Dmg" && DataHandler.dictCOs.ContainsKey(into) && left >= 0.0 && left < life * 1e-6 && burns >= (dose < 1 ? 99 : 1) && burns <= (dose < 1 ? 102 : 2);
                if (!ok) wrong.Add(kind + " at " + dose + ": " + burns + " burns, " + job + " to " + into + ", " + left + " left of " + life);
            }
        Check("each of the " + kinds.Count + " gas jets, " + string.Join(", ", kinds.ToArray()) + ", worn through a hundredth at a time, in one burn, and in one ten thousand times too big: it lasts its 25 kg a unit, the game's own check breaks it into its own damaged form, and nothing is left over to go on to that", kinds.Count >= 11 && wrong.Count == 0, string.Join("; ", wrong.ToArray()));

        // At its end and not yet broken, it is left alone; damaged jets are not in the game's list.
        Sea(20000.0);
        CondOwner one = Jet("ItmRCSCluster01"), two = Jet("ItmRCSCluster01");
        one.mapConds["StatDamage"].fCount = 5.99;
        Sour(1e3, "H2SO4", 1e6);
        for (int i = 0; i < 20; i++) Push(1.0);
        double end = one.GetCondAmount("StatDamage");
        Check("a jet at its end waits there for the game to break it, while the other goes on wearing", end >= 6.0 && end < 6.0 + 1e-7 && Damage(two) > 0.2 && Damage(two) < 1.0, end + " " + Damage(two));
    }

    private static CondOwner Person(string id) { CondOwner p = Part("ItmBattery02", 90, 90); WatchTests.Set(p, "_strID", id); WatchTests.Set(p, "aMyShips", new HashSet<string>()); p.mapConds["IsHuman"] = Cond("IsHuman", 1.0); return p; }

    private static void Telling()
    {
        const string first = "Sulphuric acid in the jet gas is eating the jets. Clean the gas with a gas extractor, or vent the tank and refill it.";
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
        j = set(2); Sour(0.787, "N2", 13000.0, "H2SO4", 0.1); Push(1.0);
        Check("a trace of acid, under a hundredth of a percent: wear, but nothing said yet", Said.Count == 0 && Damage(j[0]) > 0.0);
        j = set(2); Sour(0.787, Raw(13000)); for (int i = 0; i < 10; i++) Push(1.0);
        Check("the first acid burnt: one line, \"" + string.Join(" / ", Said.ToArray()) + "\"", Said.SequenceEqual(new[] { first }));
        j = set(2); Sour(0.787, Raw(13000)); Push(1.0);
        Check("  and not again in that save", Said.Count == 0);
        // Half, and the end.
        Action<CondOwner[], double, int> burn = (jets2, kg, burns) => { for (int i = 0; i < burns; i++) Push((float)(kg / burns / (Rate * jets2.Length))); };
        string called = DataHandler.dictCOs["ItmRCSCluster01"].strNameFriendly;
        j = set(1); foreach (CondOwner x in j) x.strNameFriendly = called;
        Sour(1e4, "H2SO4", 1e6); burn(j, 12.0, 12);
        bool quiet = Said.Count == 0; burn(j, 1.0, 1);
        string half = "Acid in the jet gas has worn " + called + " to half its life. Restore it, and burn clean gas.", end = "Acid in the jet gas has broken " + called + ". Repair it, and burn clean gas.";
        Check("one jet at half its life, one line: \"" + string.Join(" / ", Said.ToArray()) + "\"", quiet && Said.SequenceEqual(new[] { half }), Damage(j[0]).ToString());
        burn(j, 11.0, 11); quiet = Said.Count == 1; burn(j, 1.1, 1); burn(j, 5.0, 5);
        Check("  and when it breaks, one more: \"" + Said.Last() + "\"", quiet && Said.SequenceEqual(new[] { half, end }), string.Join(" / ", Said.ToArray()));
        j = set(4); Sour(1e4, "H2SO4", 1e6); burn(j, 52.0, 52); burn(j, 50.0, 50);
        Check("four at once: \"" + string.Join("\", \"", Said.ToArray()) + "\"", Said.SequenceEqual(new[] { "Acid in the jet gas has worn 4 jets to half their life. Restore them, and burn clean gas.", "Acid in the jet gas has broken 4 jets. Repair them, and burn clean gas." }));
        // Somebody else's.
        CrewSim.aPatchesApplied.Clear();
        j = set(1); WatchTests.Set(CrewSim.coPlayer, "_objShip", null); Sour(1e4, "H2SO4", 1e6); burn(j, 30.0, 30);
        Check("another's ship: the same wear, and not a word", Said.Count == 0 && Damage(j[0]) >= 1.0 && CrewSim.aPatchesApplied.Count == 0, string.Join(" / ", Said.ToArray()));
        j = set(1); ship.IsAIShip = true; Sour(1e4, "H2SO4", 1e6); burn(j, 30.0, 30);
        bool riding = Said.Count == 0; CrewSim.coPlayer.GetShipsOwned().Add("MINE"); Push(1.0);
        CondOwner fresh = Jet("ItmRCSCluster01"); Push(1.0);
        Check("aboard a ship a computer pilot flies: not a word; aboard one the player owns: told", riding && Said.SequenceEqual(new[] { first }) && Damage(fresh) > 0.0, riding + " " + string.Join(" / ", Said.ToArray()));
        CrewSim.coPlayer = null; CrewSim.aPatchesApplied = null;

        // ---- before it hurts
        Sea(20000.0); CondOwner intake, b = Sour(out intake, 0.787, Raw(13000)), good, plain = Sour(out good, 0.787, "N2", 13000.0);
        MethodInfo rows = torch.GetType("Torchship.Coolant", true).GetMethod("Rows", Any, null, new[] { typeof(CondOwner) }, null);
        Func<CondOwner, List<string>> shown = c => { System.Collections.IEnumerable all = (System.Collections.IEnumerable)rows.Invoke(null, new object[] { c }); return all == null ? new List<string>() : all.Cast<object>().Select(r => r.GetType().GetField("Label").GetValue(r) + ": " + ((Func<string>)r.GetType().GetField("Value").GetValue(r))()).ToList(); };
        Check("a stock intake on a sour bottle: \"" + string.Join(", ", shown(intake).ToArray()) + "\"; on a clean one, no line", shown(intake).SequenceEqual(new[] { "Acid: 0.79%: WEARS THE JETS. Clean the gas, or vent it" }) && shown(good).Count == 0, string.Join(", ", shown(good).ToArray()));
        Type module = typeof(Ostranauts.UI.MegaToolTip.DataModules.GasModule);
        Func<CondOwner, string, string> line = (c, gas) =>
        {
            object m = typeof(WatchTests).GetMethod("Alive", Any).MakeGenericMethod(module).Invoke(null, null);
            module.GetField("_co", Any).SetValue(m, c);
            return (string)module.GetMethod("UpdateGasString", Any).Invoke(m, new object[] { "StatGasPp" + gas, "StatGasMol" + gas });
        };
        Check("the bottle's own gas list: H2SO4 \"" + line(b, "H2SO4") + "\", CO2 \"" + line(b, "CO2") + "\"", line(b, "H2SO4").StartsWith("0.79% |  4.46 kg |  ", StringComparison.Ordinal) && !line(b, "CO2").Contains("%") && !line(plain, "N2").Contains("%"));
        b.mapConds["IsRoom"] = Cond("IsRoom", 1.0);
        Check("  a room's is left as it is", !line(b, "H2SO4").Contains("%"));
    }

    /// <summary>A part's "Acid" line in its info panel, or null if it has none.</summary>
    private static string AcidRow(CondOwner of)
    {
        System.Collections.IEnumerable all = (System.Collections.IEnumerable)torch.GetType("Torchship.Coolant", true).GetMethod("Rows", Any, null, new[] { typeof(CondOwner) }, null).Invoke(null, new object[] { of });
        if (all != null) foreach (object r in all) if ((string)r.GetType().GetField("Label").GetValue(r) == "Acid") return ((Func<string>)r.GetType().GetField("Value").GetValue(r))();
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
            Check("fed through a coupler: the acid from the bottle beyond it wears the jet, and the intake says \"" + says + "\"", had - AcidIn(far) > 0.05 && Alike(Worn(new[] { jet }), had - AcidIn(far), 1e-6) && says == "0.79%: WEARS THE JETS. Clean the gas, or vent it", had - AcidIn(far) + " " + Worn(new[] { jet }));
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
        Sea(20000.0); jet = Jet("ItmRCSCluster01"); Sour(1e3, "H2SO4", 1e6); Push(10.0);
        double worn = Damage(jet); jet.AddCondAmount("StatDamage", -jet.GetCondAmount("StatDamage")); Push(10.0);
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
        Func<string, string> row = label => { foreach (object r in (System.Collections.IEnumerable)scoops.GetMethod("Rows", Any).Invoke(null, new object[] { scoop })) if ((string)r.GetType().GetField("Label").GetValue(r) == label) return ((Func<string>)r.GetType().GetField("Value").GetValue(r))(); return null; };
        Action<object, double> second = (a, s) => scoops.GetMethod("Run", Any).Invoke(null, new object[] { scoop, state, a, s });
        object beach = airOf(137.6, 4.9, 0.5, 0.2, 336.0);         // about Long Beach
        double kg = 0.0;
        for (int i = 0; i < 60; i++) { second(beach, 1.0); kg += (double)stateT.GetField("Kg", Any).GetValue(state); }
        double ratio = Mol(into, "H2SO4") / Mol(into, "CO2");
        Check("the scoop over Long Beach, a minute at 100 m/s: " + kg.ToString("0") + " kg, the acid in it by its share of the air, all of it in the tank and off nothing else, and no smoke", Alike(KgIn(into), kg, 1e-6) && Alike(ratio, 0.5 / 137.6, 1e-6) && Mol(into, "Smoke") == 0.0 && Mol(into, "H2SO4") > 0.0, KgIn(into) + " " + kg + " " + ratio);
        Check("  its panel: \"Acid: " + row("Acid") + "\"", row("Acid") == "0.79%: WEARS THE JETS. Climb above it, or clean the gas", row("Acid"));
        scoop.mapConds["IsOff"] = Cond("IsOff", 1.0); second(beach, 1.0);
        Check("  it says so with the mouth shut or no power too, before any is taken in", row("Acid").StartsWith("0.79%: WEARS", StringComparison.Ordinal) && row("Catch") == "no power", row("Catch"));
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
        double can = sour * 0.787 / 13.2;
        foreach (KeyValuePair<string, double> s in new Dictionary<string, double> { { "Halberd, 24.8 t dry, 70.0 t wet", 12 }, { "RF-72m, 65.5 t dry, 123.6 t wet", 11 }, { "Argute Rapid Courier, 7.2 t dry and wet", 28 } })
            Console.WriteLine("      " + s.Key + ", strength " + s.Value + ": " + (sour / Life / s.Value * 100).ToString("0") + "% a Bulk Tank, " + (Life * s.Value / sour).ToString("0.0") + " of them; " + (can / Life / s.Value * 100).ToString("0.0") + "% a canister, " + (Life * s.Value / can).ToString("0") + " of them");
        states.Remove(scoop);
    }
}
