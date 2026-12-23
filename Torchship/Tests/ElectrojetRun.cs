// The electrojets flying, the stock Chimera with them: their heaters on the game's own power network (Powered.GatherPower, TransmitPower,
// QueryPower), the game's own Ship.Maneuver and plotted course (NavData.TimeAdvance), and the ship's file. Part of PeroxideRun, on
// its deck, with the stand-ins of PeroxideJetRun.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Ostranauts.ShipGUIs.Utilities;
using UnityEngine;

internal static partial class PeroxideRun
{
    private static Type electro;
    private static readonly string[] HeadNames = { "ItmRCSCluster04", "ItmTsElectrojetCompact", "ItmTsElectrojetStd", "ItmTsElectrojetLarge" };
    private static readonly double[] Strong = { 1.25, 0.5, 1.0, 1.5 }, Hot = { 1.35, 1.5, 1.5, 1.75 };
    /// <summary>kW at full thrust, worked out here on its own.</summary>
    private static double Kw(int i) { return Rate * Strong[i] * 1.04 * 293.0 * (Hot[i] * Hot[i] - 1.0); }

    /// <summary>A head, its sockets on tiles joined to these.</summary>
    private static CondOwner Head(int i, params CondOwner[] sources)
    {
        CondOwner co = Part(HeadNames[i], 10 + place++ % 80, 20);
        Works(co, HeadNames[i].Substring(3));
        Tile t = Laid("IsPowerPath");
        t.aConnectedPowerCOs = sources.Select(s => (Powered)typeof(CondOwner).GetField("pwr", Any).GetValue(s)).ToList();
        foreach (string p in co.jsonPIPoints()) { Vector2 at = co.GetPos(p); grid[Key(at.x, at.y)] = t; }
        Count(co, true);
        return co;
    }
    /// <summary>A heating intake with this much nitrogen on it, its socket joined to these.</summary>
    private static CondOwner Warmer(double kg, params CondOwner[] sources)
    {
        CondOwner co = Intake(kg, true, "ItmTsElectrojetIntake");
        Works(co, "TsElectrojetIntake");
        Tile t = Laid("IsPowerPath");
        t.aConnectedPowerCOs = sources.Select(b => (Powered)typeof(CondOwner).GetField("pwr", Any).GetValue(b)).ToList();
        foreach (string p in co.jsonPIPoints()) { Vector2 at = co.GetPos(p); grid[Key(at.x, at.y)] = t; Inside.Add(Key(at.x, at.y)); }
        return co;
    }
    private static CondOwner Piped() { return Jet("ItmTsElectrojetPiped"); }
    private static string[] jsonPIPoints(this CondOwner co) { return DataHandler.dictPowerInfo[co.strCODef.Substring(3)].aInputPts; }

    /// <summary>A stock 81 kWh battery with this much in it.</summary>
    private static CondOwner Store(double kWh) { CondOwner co = Part("ItmBattery02", 70, 70); co.mapConds.Remove("IsPowerGen"); co.mapConds[Stored].fCount = kWh; Works(co, "Battery02"); return co; }
    private static CondOwner Maker(double kWh) { CondOwner co = Store(kWh); co.mapConds["IsPowerGen"] = Cond("IsPowerGen", 1.0); co.mapConds["StatPowerMax"].fCount = 0.0; return co; }
    private static void Sea(double mass) { Afloat(mass); grid = new Dictionary<string, Tile>(); }
    /// <summary>A second goes by, and our once-a-second look with it.</summary>
    private static void Second() { Time(1.0); Frame(); }
    private static double Mean { get { return (float)fExhaust.GetValue(ship) / Thrusters.Count; } }

    private static void Electros(Type t)
    {
        electro = t;
        Console.WriteLine("The electrojets, in the game's own flying and power code");
        const double full = 80.96, floor = 8.096;
        place = 0;
        // ---- each alone
        for (int i = 0; i < 4; i++)
        {
            Sea(8000.0);
            CondOwner b = Store(full), h = Head(i, b), g = Intake(200.0, true);
            Check(HeadNames[i] + ": before its first burn: \"" + Row(h, "Last burn") + "\"", Row(h, "Last burn") == "none yet");
            Second();
            double at = b.GetCondAmount(Stored), gas = In(g), thrust = Push(1.0), kWh = at - b.GetCondAmount(Stored);
            Check("  hot: " + (Strong[i] * Hot[i]).ToString("0.###") + " S-Lifts' thrust, " + Kw(i).ToString("0.0") + " kW from the battery, its own share of gas", Near(thrust, Strong[i] * Hot[i], 1e-5) && Near(kWh * 3600.0, Kw(i), 1e-3) && Near(gas - In(g), Rate * Strong[i], 1e-5), thrust + " " + kWh * 3600.0);
            Check("  the info panel: \"" + Row(h, "Heater") + "\", \"" + Row(h, "Last burn") + "\"", Row(h, "Heater") == "hot" && Row(h, "Last burn") == Kw(i).ToString("#,0") + " kW");
            Check("  the game's own acceleration and delta-v are the hot ones", Near(ship.RCSAccelMax * ship.Mass / (Unit * Rate), Strong[i] * Hot[i], 1e-5) && Near(ship.DeltaVRemainingRCS * ship.Mass / Unit / (Hot[i] * In(g)), 1.0, 1e-6));
            at = b.GetCondAmount(Stored); Push(0.5, 0.0, 0.4);
            Check("  two fifths of the thrust for half a second: a fifth of the energy, and the panel shows two fifths of the power", Near((at - b.GetCondAmount(Stored)) * 3600.0, Kw(i) * 0.2, 1e-3) && Row(h, "Last burn") == (Kw(i) * 0.4).ToString("#,0") + " kW", Row(h, "Last burn"));
            at = b.GetCondAmount(Stored); for (int s = 0; s < 60; s++) Second();
            Check("  a minute without a burn: nothing drawn", b.GetCondAmount(Stored) == at);
            // No power to speak of.
            b.mapConds[Stored].fCount = floor + 0.001; Second();
            gas = In(g); at = b.GetCondAmount(Stored); thrust = Push(1.0);
            Check("  with the battery at its last tenth: cold, " + Strong[i] + " of thrust for the same gas, nothing drawn, and it says so", Near(thrust, Strong[i], 1e-5) && Near(gas - In(g), Rate * Strong[i], 1e-5) && b.GetCondAmount(Stored) == at && Row(h, "Heater") == "cold: not enough power" && Row(h, "Last burn") == "0.0 kW", thrust + " " + Row(h, "Heater"));
            Check("  and so do the game's sums", Near(ship.RCSAccelMax * ship.Mass / (Unit * Rate), Strong[i], 1e-5));
        }

        // ---- the battery's own readout, which adds up what it is told over its last seconds and divides by them
        {
            Harmony h = new Harmony("test.recorder");
            h.Patch(AccessTools.Method(typeof(Ostranauts.Utils.PowerUsageRecorder), "RecordChange"), new HarmonyMethod(typeof(CourseStubs).GetMethod("Record", Any)) { priority = Priority.First });
            Sea(8000.0);
            CondOwner b = Store(full); Head(2, b); Intake(200.0, true); Second();
            CourseStubs.Sum = 0.0; for (int s = 0; s < 60; s++) Push(1.0 / 60);
            Check("a second's burn in sixty frames is told to the battery's own readout as one second at " + Kw(2).ToString("0") + " kW, not sixty", Near(-CourseStubs.Sum * 3600.0, Kw(2), 0.1), (-CourseStubs.Sum * 3600.0).ToString());
            h.UnpatchSelf();
        }

        // ---- where the power comes from
        {
            Sea(8000.0);
            CondOwner h = Head(2), g = Intake(200.0, true); Second();
            Check("joined to nothing: cold", Near(Push(1.0), 1.0, 1e-5));
            Sea(8000.0);
            CondOwner core = Maker(34e6);     // as the game fills a running reactor
            CondOwner b = Store(50.0);
            Head(3, core, b); g = Intake(200.0, true); Second();
            double sum = 0.0; for (int s = 0; s < 60; s++) { Second(); core.mapConds[Stored].fCount = 34e6; sum += Push(1.0); }
            Check("a running reactor on the network: hot for a minute, and the battery beside it is not touched", Near(sum, 60 * 1.5 * 1.75, 1e-3) && b.GetCondAmount(Stored) == 50.0, sum.ToString());
            Sea(8000.0);
            CondOwner rtg = Maker(0.004167);
            Head(0, rtg); Intake(200.0, true); Second();
            Check("an RTG alone, with its 15 kW: cold", Near(Push(1.0), 1.25, 1e-5));
            Sea(8000.0);
            CondOwner one = Store(20.0), two = Store(60.0);
            Head(2, one, two); Intake(200.0, true); Second(); Push(1.0);
            Check("two batteries: the fuller one gives, as the game has it", one.GetCondAmount(Stored) == 20.0 && Near((60.0 - two.GetCondAmount(Stored)) * 3600.0, Kw(2), 1e-3));
        }

        // ---- a battery runs out under way
        {
            Sea(20000.0);
            CondOwner b = Store(floor + 3.0);
            for (int i = 0; i < 4; i++) Head(i, b);
            CondOwner g = Intake(5000.0, true);
            Second();
            double power = Enumerable.Range(0, 4).Sum(i => Kw(i)), strong = Strong.Sum(), mean = Hot.Average(), came = 0.0, cold = 0.0; int changes = 0; double last = strong * mean, least = 99.0;
            for (int s = 0; s < 600; s++)
            {
                if (s % 10 == 0) Second(); else Time(0.0);
                double t2 = Push(0.1);
                if (Math.Abs(t2 - last) > 1e-3) changes++;
                last = t2; came += t2 * 0.1; cold += strong * 0.1; least = Math.Min(least, b.GetCondAmount(Stored));
            }
            Check("all four on one battery with 3 kWh to spare, a minute at full thrust: hot at the game's plain mean, " + mean.ToString("0.000") + ", then cold at " + strong + ", the last tenth left alone", Near(last, strong, 1e-3) && least >= floor && least < floor + 0.4, last + " " + least);
            double hotFor = (floor + 3.0 - b.GetCondAmount(Stored)) * 3600.0 / power;
            Check("  " + hotFor.ToString("0.0") + " s of heat were paid for, and no more came than that", came <= cold + strong * (mean - 1.0) * (hotFor + 0.11) && came >= cold + strong * (mean - 1.0) * (hotFor - 1.0), came + " " + cold);
            Check("  it changes over once, a head or more at a time, and stays cold", changes <= 4, changes.ToString());
            // A little comes back: not enough, then enough.
            b.mapConds[Stored].fCount = floor + power * 4.9 / 3600.0; Second();
            Check("  with 4.9 seconds' worth put back they stay cold", Near(Mean, 1.0, 1e-6));
            b.mapConds[Stored].fCount = floor + power * 5.1 / 3600.0; Second();
            Check("  with 5.1 they come on", Near(Mean, mean, 1e-6), Mean.ToString());
        }

        // ---- in one bank with stock and peroxide jets
        {
            Sea(20000.0);
            CondOwner b = Store(full);
            Jet("ItmRCSCluster01"); Jet("ItmRCSCluster03"); Head(2, b); Head(2, b);
            CondOwner g = Intake(300.0, true);
            Second();
            double thrust = Push(1.0), mean = (1 + 1.25 + 1.5 + 1.5) / 4;
            Check("an S-Lift, a CL-03 and two standard ones: strength 4.75 at the plain mean of the four, " + mean + ", as the game has it", Near(thrust, 4.75 * mean, 1e-4), thrust.ToString());
            Check("  and only the two heaters are paid for", Near((full - b.GetCondAmount(Stored)) * 3600.0, 2 * Kw(2), 1e-2), ((full - b.GetCondAmount(Stored)) * 3600.0).ToString());
            Jet(); Jet(); CondOwner p = Intake(400.0, false);
            Second();
            double at = b.GetCondAmount(Stored), kgs = In(p), gas = In(g);
            thrust = Push(1.0);
            Check("with two peroxide jets besides: each kind its own thrust, propellant and power", Near(thrust, 4.75 * mean + 3.6, 1e-4) && Near(kgs - In(p), 2 * Rate, 1e-5) && Near(gas - In(g), 4.75 * Rate, 1e-5) && Near((at - b.GetCondAmount(Stored)) * 3600.0, 2 * Kw(2), 1e-2), thrust.ToString());
            Check("  delta-v is what is left of both", Near(ship.DeltaVRemainingRCS * ship.Mass / Unit, In(g) * mean + In(p) * 1.8, 1e-2));
            tankOf[g].GasContainer.mapGasMols1["StatGasMolN2"] = 0.0; Second(); at = b.GetCondAmount(Stored);
            Check("  the gas gone: the peroxide jets alone, and no power drawn", Near(Push(1.0), 3.6, 1e-4) && b.GetCondAmount(Stored) == at);
        }

        // ---- a computer pilot's ship
        {
            Sea(8000.0);
            CondOwner b = Store(floor), h = Head(0, b), g = Intake(200.0, true);
            ship.strRegID = "TEST"; WatchTests.Set(ship, "bAIShip", true);
            Second();
            double at = b.GetCondAmount(Stored), thrust = Push(1.0);
            Check("a computer pilot's Chimera: hot with an empty battery, at 1.35, and nothing drawn", Near(thrust, 1.25 * 1.35, 1e-5) && b.GetCondAmount(Stored) == at && Row(h, "Heater") == "hot", thrust.ToString());
            CondOwner full2 = Store(full); CondOwner ours = Head(2, full2); Second();
            thrust = Push(1.0);
            Check("  and a head of ours beside it: cold with a full one", Near(thrust, 2.25 * (1.35 + 1.0) / 2, 1e-5) && full2.GetCondAmount(Stored) == full && Row(ours, "Heater") == "cold: a computer pilot has the ship", thrust + " " + Row(ours, "Heater"));
            WatchTests.Set(ship, "bAIShip", false); Second(); Second();
            Check("  once it is not, both go by their power", Near(Push(1.0), 2.25 * (1.0 + 1.5) / 2, 1e-5));
        }

        Piping();
        Files();
        Courses();
    }

    /// <summary>Heads whose gas is heated at an intake. The sample ones: strength 1, 1.6 hot; an intake with heat for 3, and 1% of its draw into the room.</summary>
    private static void Piping()
    {
        Console.WriteLine("Heads whose gas is heated at an intake");
        const double full = 80.96, floor = 8.096;
        double each = Rate * 1.04 * 293.0 * (1.6 * 1.6 - 1.0), most = 3 * each * 1.01;        // kW a head of strength 1, and an intake at its limit
        {
            Sea(8000.0);
            CondOwner b = Store(full), h = Piped(), i = Warmer(200.0, b);
            Second(); warmth = 0.0;
            double thrust = Push(1.0), kWh = full - b.GetCondAmount(Stored);
            Check("one head and its intake: 1.6 S-Lifts' thrust for one's gas, " + (each * 1.01).ToString("0") + " kW at the intake, a hundredth of it into the room", Near(thrust, 1.6, 1e-5) && Near(200.0 - In(i), Rate, 1e-5) && Near(kWh * 3600.0, each * 1.01, 1e-2) && Near(warmth, each * 10.0, 1.0), thrust + " " + kWh * 3600.0 + " " + warmth);
            Check("  the panels: head \"" + Row(h, "Gas") + "\"; intake \"" + Row(i, "Heater") + "\", \"" + Row(i, "Heats for") + "\", \"" + Row(i, "Last burn") + "\"", Row(h, "Gas") == "hot" && Row(i, "Heater") == "hot" && Row(i, "Heats for") == "1 of 3" && Row(i, "Last burn") == (each * 1.01).ToString("#,0") + " kW");
            Check("  acceleration and delta-v are the hot ones", Near(ship.RCSAccelMax * ship.Mass / (Unit * Rate), 1.6, 1e-5) && Near(ship.DeltaVRemainingRCS * ship.Mass / Unit / (1.6 * In(i)), 1.0, 1e-6));
            double at = b.GetCondAmount(Stored); for (int s = 0; s < 60; s++) Second();
            Check("  a minute without a burn: nothing drawn", b.GetCondAmount(Stored) == at);
            b.mapConds[Stored].fCount = floor + 0.001; Second();
            thrust = Push(1.0);
            Check("  the battery at its last tenth: cold, and both say so", Near(thrust, 1.0, 1e-5) && Row(h, "Gas") == "cold: Heating Intake, not enough power" && Row(i, "Heater") == "cold: not enough power" && Row(i, "Last burn") == "0.0 kW", thrust + " " + Row(h, "Gas") + " " + Row(i, "Last burn"));
            b.mapConds[Stored].fCount = full; Second(); Count(i, false); Second();
            CondOwner k = Intake(100.0, true); Second();
            Check("  its intake off, a Kang feeding it: cold", Near(Push(1.0), 1.0, 1e-5) && Row(h, "Gas") == "cold: no working Heating Intake", Row(h, "Gas"));
        }
        {
            // The limit, and a second intake.
            Sea(20000.0);
            CondOwner b = Store(full); List<CondOwner> hs = new List<CondOwner>(); for (int n = 0; n < 5; n++) hs.Add(Piped());
            CondOwner i = Warmer(300.0, b); Second();
            double thrust = Push(1.0), kW = (full - b.GetCondAmount(Stored)) * 3600.0;
            Check("five heads on one intake: three fifths of the heat each, 5 x 1.36, and it draws its limit, " + most.ToString("0") + " kW", Near(thrust, 5 * 1.36, 1e-4) && Near(kW, most, 0.05) && Row(hs[0], "Gas") == "hot, 60% of it: too few intakes" && Row(i, "Heats for") == "5 of 3", thrust + " " + kW + " " + Row(hs[0], "Gas"));
            CondOwner j = Warmer(300.0, b); Second(); double at = b.GetCondAmount(Stored);
            thrust = Push(1.0); kW = (at - b.GetCondAmount(Stored)) * 3600.0;
            Check("  with a second intake all of them fully hot, the two sharing the work", Near(thrust, 8.0, 1e-4) && Near(kW, 5 * each * 1.01, 0.05) && Row(i, "Last burn") == Row(j, "Last burn"), thrust + " " + kW);
        }
        {
            // Beside other jets: whose gas goes where, and what the readout says of it.
            Sea(20000.0);
            CondOwner b = Store(full); CondOwner sl = Jet("ItmRCSCluster01"), h = Piped(), h2 = Piped();
            CondOwner k = Intake(40.0, true), i = Warmer(100.0, b); Second();
            double thrust = Push(1.0), mean = (1 + 1.6 + 1.6) / 3;
            Check("with an S-Lift and a Kang: the plain mean of the three, " + mean + "; the two heads burn from their own intake, the S-Lift from the Kang", Near(thrust, 3 * mean, 1e-4) && Near(100.0 - In(i), 2 * Rate, 1e-4) && Near(40.0 - In(k), Rate, 1e-4), thrust + " " + In(i) + " " + In(k));
            foreach (bool hotFirst in new[] { true, false })
            {
                Sea(20000.0);
                b = Store(full); Jet("ItmRCSCluster01"); Piped(); Piped(); k = Intake(hotFirst ? 90.0 : 10.0, true); i = Warmer(60.0, b); Second();
                double said = ship.DeltaVRemainingRCS * ship.Mass / (Unit * Rate), came = 0.0, all = ship.GetRCSRemain(); int n = 0;
                List<double> levels = new List<double>();
                while (n++ < 5000 && ship.GetRCSRemain() > 0.02) { double t = Push(0.25) * 0.25; came += t; if (n % 4 == 0) Second(); if (levels.Count == 0 || Math.Abs(levels[levels.Count - 1] - t * 4) > 1e-3) levels.Add(t * 4); }
                Check("  " + (hotFirst ? "the hot gas gone first" : "the Kang's gas gone first, the S-Lift then on the hot intake's") + ": burnt to the end, what came is what the delta-v said (" + (all / (3 * Rate)).ToString("0") + " s)", Near(came / said, 1.0, 1e-3) && Near(levels[0], 3 * mean, 1e-3) && (!hotFirst || Near(levels[levels.Count - 2], 3.0, 1e-3)), came + " of " + said + ": " + string.Join(", ", levels.Select(l => l.ToString("0.000")).ToArray()));
            }
            Sea(20000.0);
            b = Store(full); h = Piped(); Head(2, b); Jet(); i = Warmer(100.0, b); CondOwner p = Intake(300.0, false); Second();
            thrust = Push(1.0); double kw2 = (full - b.GetCondAmount(Stored)) * 3600.0;
            Check("with a standard one and a peroxide jet: each its own heat, propellant and thrust", Near(thrust, 1.6 + 1.5 + 1.8, 1e-4) && Near(kw2, each * 1.01 + Kw(2), 0.05) && Near(100.0 - In(i), 2 * Rate, 1e-4) && Near(300.0 - In(p), Rate, 1e-4), thrust + " " + kw2);
            Sea(8000.0);
            b = Store(full); i = Warmer(100.0, b); Jet("ItmRCSCluster01"); Second();
            Check("the intake with no head of its own: an ordinary intake, nothing drawn", Near(Push(1.0), 1.0, 1e-5) && b.GetCondAmount(Stored) == full && Row(i, "Heater") == "cold: no jet aboard is made for it", Row(i, "Heater"));
            Sea(8000.0);
            b = Store(full); h = Piped(); i = Warmer(0.0, b); Second();
            Check("  and with a head but no gas it says so", Row(i, "Heater") == "cold: no gas" && Row(h, "Gas") == "cold: Heating Intake, no gas", Row(i, "Heater"));
            Sea(8000.0);
            b = Store(full); h = Piped(); i = Warmer(100.0, b); ship.strRegID = "TEST"; WatchTests.Set(ship, "bAIShip", true); Second();
            Check("a computer pilot's: cold, nothing drawn", Near(Push(1.0), 1.0, 1e-5) && b.GetCondAmount(Stored) == full && Row(h, "Gas") == "cold: a computer pilot has the ship");
            Sea(20000.0);
            b = Store(full); Piped(); Jet("ItmRCSCluster01"); k = Intake(100.0, true); i = Warmer(100.0, b); Second();
            double gas = ship.GetRCSRemain(), accel = ship.RCSAccelMax;
            PutAway(); ship.SyncFuel();
            Check("saved and loaded: no gas is lost, and it is as hot as it was", Near(ship.GetRCSRemain(), gas, 1e-4) && ship.RCSAccelMax == accel, ship.GetRCSRemain() + " " + gas);
        }
    }

    private static JsonItem Listed(string name) { JsonItem i = (JsonItem)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(JsonItem)); i.strName = name; return i; }

    private static void Files()
    {
        Func<bool, double, int, string[], double> summed = (stock, had, raw, items) =>
        {
            JsonShip file = (JsonShip)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(JsonShip));
            file.nRCSCountRaw = raw; file.nRCSExhaustV = (float)had; file.aItems = items.Select(Listed).ToArray();
            return (double)electro.GetMethod("Summed", Any).Invoke(null, new object[] { file, stock });
        };
        string[] tug = { "ItmRCSCluster04", "ItmBattery02", "ItmRCSCluster04", "ItmRCSDistro02", "ItmRCSCluster04Loose", "ItmRCSCluster04Off" }, tombolo = Enumerable.Repeat("ItmRCSCluster03", 4).Concat(new[] { "ItmRCSCluster04", "ItmRCSCluster04" }).ToArray();
        Check("a ship held as a record: two Chimeras are 2.7 in all, not 4; with four CL-03s 7.7, not 9", Near(summed(false, 4, 2, tug), 2.7, 1e-9) && Near(summed(false, 9, 6, tombolo), 7.7, 1e-9), summed(false, 4, 2, tug) + " " + summed(false, 9, 6, tombolo));
        Check("  and its file keeps the game's own 4 and 9, whatever it was at", summed(true, 2.7, 2, tug) == 4.0 && summed(true, 7.7, 6, tombolo) == 9.0);
        Check("  a ship without one, one with peroxide jets, or one whose jets do not add up is left as it is", double.IsNaN(summed(false, 2, 2, new[] { "ItmRCSCluster01", "ItmRCSCluster01" })) && double.IsNaN(summed(false, 4, 2, new[] { "ItmRCSCluster04", "ItmTsPeroxideJet" })) && double.IsNaN(summed(false, 4, 3, tug)));
        // A fitted Chimera in a save.
        CondOwner co = Part("ItmRCSCluster04", 5, 5);
        co.mapConds["StatThrustExhaustV"].fCount = 2.0; co.mapConds["StatBasePrice"].fCount = 12370.0;
        JsonCondOwnerSave save = new JsonCondOwnerSave { aConds = new[] { "IsMiura=1.0x1", "StatThrustExhaustV=1.0x2", "StatBasePrice=1.0x12370", "StatDamage=1.0x1.5" } };
        electro.GetNestedType("ReadPatch", Any).GetMethod("Postfix", Any).Invoke(null, new object[] { co, save });
        Check("a Chimera read from a save made before: factor 1.35, $5,500", Near(co.GetCondAmount("StatThrustExhaustV"), 1.35, 1e-6) && Near(co.GetCondAmount("StatBasePrice"), 5500.0, 1e-3), co.GetCondAmount("StatThrustExhaustV") + " " + co.GetCondAmount("StatBasePrice"));
        save.aConds = new[] { "IsMiura=1.0x1", "StatThrustExhaustV=1.0x1.35", "StatBasePrice=1.0x5500", "StatDamage=1.0x1.5" };
        electro.GetNestedType("WritePatch", Any).GetMethod("Postfix", Any).Invoke(null, new object[] { co, save });
        Check("  and written as the game's own: factor 2, $12,370, the rest untouched", EquipmentTests.AmountIn(save.aConds, "StatThrustExhaustV") == 2.0 && EquipmentTests.AmountIn(save.aConds, "StatBasePrice") == 12370.0 && save.aConds[0] == "IsMiura=1.0x1" && save.aConds[3] == "StatDamage=1.0x1.5", string.Join(" ", save.aConds));

        // Put away hot, brought back: nothing gained or lost.
        foreach (bool both in new[] { false, true })
        {
            Sea(20000.0);
            CondOwner b = Store(80.96), g; Head(2, b); Head(0, b); if (both) { Jet(); Jet(); }
            g = Intake(100.0, true); CondOwner p = both ? Intake(300.0, false) : null;
            Second();
            double gas = In(g), per = both ? In(p) : 0.0, accel = ship.RCSAccelMax;
            PutAway(); ship.SyncFuel();
            Check("saved and loaded" + (both ? ", with peroxide jets" : "") + ": no propellant is lost, and the heaters are as they were", Near(In(g), gas, 1e-4) && (!both || Near(In(p), per, 1e-4)) && ship.RCSAccelMax == accel, In(g) + " " + (both ? In(p) : 0.0));
        }
    }

    private static class CourseStubs
    {
        internal static string Ended;
        internal static double Sum;
        internal static void Record(double currentPowerDrain) { Sum += currentPowerDrain; }
        internal static bool NoPilot(ref Ostranauts.Ships.AIPilots.AIShip __result) { __result = null; return false; }
        internal static bool Note() { Ended = "ended"; return false; }
    }

    /// <summary>A course of three hours' burn, or this long, worked out at this mean exhaust factor, flown in steps of this many seconds by the game's own NavData.TimeAdvance.</summary>
    private static string Fly(double burn, double each, double kg, out double gasUsed, CondOwner g, Action<int> before = null)
    {
        NavData nav = new NavData(ship);
        double start = 1e6, had = ship.GetRCSRemain(), gas = In(g);
        for (int i = 0; i < 2; i++)
        {
            ShipSitu at = new ShipSitu(); at.vVelX = 0.0; at.vVelY = i * 1e-9;
            nav.AddNavDataPoint(new NavDataPoint(start + i * burn, at, had - i * kg, 0.0, 0.0, ship.RCSCount));
        }
        ship.objSS.NavData = nav;
        CourseStubs.Ended = null;
        StarSystem.fEpoch = start; Time(start - now);
        int n = 0;
        while (StarSystem.fEpoch < start + burn - 1e-6 && CourseStubs.Ended == null)
        {
            if (before != null) before(n);
            StarSystem.fEpoch = Math.Min(start + burn, StarSystem.fEpoch + each); Time(StarSystem.fEpoch - now);
            nav.TimeAdvance(ship.objSS); n++;
        }
        ship.objSS.NavData = null;
        gasUsed = gas - In(g);
        return CourseStubs.Ended ?? "flown";
    }

    private static void Courses()
    {
        Harmony h = new Harmony("test.courses");
        h.Patch(AccessTools.Method(typeof(AIShipManager), "GetAIShipByRegID"), new HarmonyMethod(typeof(CourseStubs).GetMethod("NoPilot", Any)));
        h.Patch(typeof(Ship).GetMethods(Any).Single(m => m.Name == "StopManeuver"), new HarmonyMethod(typeof(CourseStubs).GetMethod("Note", Any)));
        h.Patch(typeof(Ship).GetMethods(Any).Single(m => m.Name == "LogAdd"), new HarmonyMethod(typeof(CourseStubs).GetMethod("Note", Any)));
        if (DataHandler.dictStrings == null) DataHandler.dictStrings = new Dictionary<string, string>();
        DataHandler.dictStrings["NAV_LOG_AP_DISABLED"] = DataHandler.dictStrings["OBJV_NAV_AUTOPILOT_DESC"] = "stopped";
        const double kg = 100.0;
        double mean = (1.5 + 1.0) / 2, share = 0.5, energy = kg * share * 1.04 * 293.0 * (1.5 * 1.5 - 1.0) / 3600.0;
        double used; CondOwner b = null, g = null, head = null;
        Action<double> set = kWh =>
        {
            Sea(20000.0); ship.aNavs = new List<CondOwner>(); ship.strRegID = "TEST";
            b = Store(kWh); head = Head(2, b); Jet("ItmRCSCluster01"); g = Intake(1000.0, true);
            Second(); Second();
        };
        foreach (double each in new[] { 0.1, 1.0, 60.0, 68.0 })
        {
            set(80.96);
            string end = Fly(kg / (2 * Rate), each, kg, out used, g);
            Check("a plotted burn of 100 kg, a standard one and an S-Lift, in steps of " + each + " s: flown, 100 kg gone and " + energy.ToString("0.00") + " kWh for the one's half of it", end == "flown" && Near(used, kg, 0.02) && Near(80.96 - b.GetCondAmount(Stored), energy, 0.002), end + " " + used + " " + (80.96 - b.GetCondAmount(Stored)));
        }
        Check("  the panel shows its power on the way: " + Row(head, "Last burn"), Near(double.Parse(Row(head, "Last burn").Replace(" kW", "")), Kw(2), 3.0), Row(head, "Last burn"));
        // The power goes halfway.
        foreach (double each in new[] { 1.0, 20.0 })
        {
            set(80.96);
            string end = Fly(kg / (2 * Rate), each, kg, out used, g, n => { if (n * each >= 40.0 && b.GetCondAmount(Stored) > 9) b.mapConds[Stored].fCount = 8.1; });
            double step = each * 2 * Rate, fair = 40.0 * 2 * Rate + step + step * (mean - 1.0) / 1.0;
            Check("the power gone after 40 s, in steps of " + each + " s: the course ends at once with the game's alarm, and the step it had already flown costs the gas of a cold one, " + fair.ToString("0.0") + " kg in all", end == "ended" && Near(used, fair, 0.05), end + " " + used);
            Check("  and the heater is off", Row(head, "Heater") == "cold: not enough power");
        }
        // Plotted cold.
        set(8.1);
        string cold = Fly(kg / (2 * Rate), 1.0, kg, out used, g, n => { if (n == 5) { b.mapConds[Stored].fCount = 80.0; Second(); } });
        Check("plotted cold: flown cold to the end, though there is power by then, with nothing drawn", cold == "flown" && Near(used, kg, 0.02) && b.GetCondAmount(Stored) == 80.0, cold + " " + used + " " + b.GetCondAmount(Stored));
        // Heated at an intake: an S-Lift and a sample head, 50 kg each.
        double warm = kg / 2 * 1.04 * 293.0 * (1.6 * 1.6 - 1.0) * 1.01 / 3600.0;
        CondOwner hot = null;
        Action<double> pipe = held =>
        {
            Sea(20000.0); ship.aNavs = new List<CondOwner>(); ship.strRegID = "TEST";
            b = Store(80.96); head = Piped(); Jet("ItmRCSCluster01"); g = Intake(1000.0, true); hot = Warmer(held, b);
            Second(); Second();
        };
        foreach (double each in new[] { 0.1, 1.0, 68.0 })
        {
            pipe(500.0);
            string end = Fly(kg / (2 * Rate), each, kg, out used, g);
            Check("a plotted burn with a head on a hot intake, in steps of " + each + " s: flown, half the gas from each intake, " + warm.ToString("0.00") + " kWh", end == "flown" && Near(used, kg / 2, 0.02) && Near(500.0 - In(hot), kg / 2, 0.02) && Near(80.96 - b.GetCondAmount(Stored), warm, 0.002), end + " " + used + " " + (500.0 - In(hot)) + " " + (80.96 - b.GetCondAmount(Stored)));
        }
        pipe(20.0);
        cold = Fly(kg / (2 * Rate), 1.0, kg, out used, g);
        double heat = 20.0 * 1.04 * 293.0 * (1.6 * 1.6 - 1.0) * 1.01 / 3600.0;
        Check("  with only 20 kg on the hot intake the course ends there, those 20 paid for", cold == "ended" && In(hot) < 0.01 && Near(80.96 - b.GetCondAmount(Stored), heat, 0.002) && used < 25.0, cold + " " + used + " " + In(hot) + " " + (80.96 - b.GetCondAmount(Stored)) + " " + heat);
        // Stock ships.
        Sea(20000.0); ship.aNavs = new List<CondOwner>(); Jet("ItmRCSCluster01"); g = Intake(1000.0, true); Second();
        cold = Fly(kg / Rate, 1.0, kg, out used, g);
        Check("a stock ship's course is the game's alone", cold == "flown" && Near(used, kg, 0.02), cold + " " + used);
        h.UnpatchSelf();
    }
}
