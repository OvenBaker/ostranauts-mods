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
    private static readonly string[] HeadNames = { "ItmRCSCluster04", "ItmTsSaettaNeedle", "ItmTsSerenade", "ItmTsShire", "ItmTsNue", "ItmTsNuePro" };
    private static readonly double[] Strong = { 1.25, 1.6, 1.5, 4.5, 1.5, 1.5 }, Own = { 1.35, 1.4, 1.6, 1.35, 1.5, 1.5 }, Nozzle = { 1, 1, 1, 1, 1, 1.1 }, Leaks = { 0.01, 0.0033, 0.0033, 0.0033, 0.006, 0.006 };
    private static readonly double[] Hot = Own.Select((o, i) => o * Nozzle[i]).ToArray();
    private const double Top = 1.75;           // no heater takes gas further
    private const double Barrel = 1.005, Kiln = 1.0033, Drum = 1.005;      // what a standing heater draws for each kW of heat in the gas; the rest goes into its room
    private const double Gas1 = 1.04 * 293.0;          // kJ/kg for each unit of factor squared
    /// <summary>What a head's own heater draws at full thrust, kW, worked out here on its own: for the gas, and for its room on top.</summary>
    private static double Kw(int i) { return Rate * Strong[i] * Gas1 * (Own[i] * Own[i] - 1.0) * (1.0 + Leaks[i]); }
    /// <summary>The console's words, and what they should be for gas of this factor: rounded down.</summary>
    private static string Gas(double factor) { return "jet gas x" + Down(factor); }
    private static string Down(double factor) { return (Math.Floor(factor * 100 + 1e-4) / 100).ToString("0.00"); }
    private static string Words() { return (string)torch.GetType("Torchship.Electrojets", true).GetMethod("Told", Any).Invoke(null, new object[] { ship }); }

    /// <summary>A head, its sockets on tiles joined to these.</summary>
    private static CondOwner Head(int i, params CondOwner[] sources)
    {
        CondOwner co = Part(HeadNames[i], 10 + place++ % 80, 20);
        Works(co, HeadNames[i].Substring(3));
        Tile t = Laid("IsPowerPath");
        t.aConnectedPowerCOs = sources.Select(s => (Powered)typeof(CondOwner).GetField("pwr", Any).GetValue(s)).ToList();
        foreach (string p in co.jsonPIPoints()) { Vector2 at = co.GetPos(p); grid[Key(at.x, at.y)] = t; }
        Vector2 use = co.GetPos("use"); Inside.Add(Key(use.x, use.y));
        Count(co, true);
        return co;
    }
    /// <summary>A heater, its socket joined to these; the Compressore, which is an intake, with this much nitrogen on it.</summary>
    private static CondOwner Heats(string kind, double kg, params CondOwner[] sources)
    {
        bool intake = kind == "Compressore"; string name = "ItmTsHeater" + kind;
        CondOwner co = intake ? Intake(kg, true, name) : Part(name, 5 + 3 * (place++ % 25), 12);
        Works(co, name.Substring(3));
        Tile t = Laid("IsPowerPath");
        t.aConnectedPowerCOs = sources.Select(b => (Powered)typeof(CondOwner).GetField("pwr", Any).GetValue(b)).ToList();
        foreach (string p in co.jsonPIPoints()) { Vector2 at = co.GetPos(p); grid[Key(at.x, at.y)] = t; Inside.Add(Key(at.x, at.y)); }
        if (!intake) Count(co, true);
        return co;
    }
    /// <summary>A barrel of 700 kW, and a kiln of 1,700.</summary>
    private static CondOwner Two(params CondOwner[] sources) { return Heats("Barrel", 0, sources); }
    private static CondOwner Four(params CondOwner[] sources) { return Heats("Kiln", 0, sources); }
    private static bool Rowed(CondOwner co, string label) { return Shown(co).Any(r => r.StartsWith(label + "=")); }
    private static CondOwner Fed() { return Jet("ItmTsJiko"); }
    /// <summary>A jet's two rows on its heat as one: what it gets out of its gas, and what keeps that from being more if anything does.</summary>
    private static string Heat(CondOwner jet) { string by = Row(jet, "Limited by"); return Row(jet, "Heat") + (by == "nothing" || by == "-" ? "" : ": " + by); }
    /// <summary>A factor as a jet's panel has it.</summary>
    private static string Says(double factor) { return Down(factor) + " times plain gas"; }
    /// <summary>The Jiko's factor at this share of its heat.</summary>
    private static double At(double share) { return Math.Sqrt(1.0 + 2.0625 * share); }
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
        for (int i = 0; i < HeadNames.Length; i++)
        {
            Sea(8000.0);
            CondOwner b = Store(full), h = Head(i, b), g = Intake(200.0, true);
            Second(); warmth = 0.0;
            double at = b.GetCondAmount(Stored), gas = In(g), thrust = Push(1.0), kWh = at - b.GetCondAmount(Stored);
            Check("  hot: " + (Strong[i] * Hot[i]).ToString("0.###") + " S-Lifts' thrust, " + Kw(i).ToString("0.0") + " kW from the battery, its own share of gas; " + Leaks[i] * 100 + "% of its heat into the room", Near(warmth, Kw(i) * 1000.0 * Leaks[i] / (1.0 + Leaks[i]), 1.0) && Near(thrust, Strong[i] * Hot[i], 1e-5) && Near(kWh * 3600.0, Kw(i), 1e-3) && Near(gas - In(g), Rate * Strong[i], 1e-5), thrust + " " + kWh * 3600.0);
            Check(HeadNames[i] + "'s panel: \"" + Heat(h) + "\"; nothing on the console, no jet aboard waiting for hot gas", Heat(h) == Says(Hot[i]) && Words() == null, Heat(h) + " " + Words());
            Check("  the game's own acceleration and delta-v are the hot ones", Near(ship.RCSAccelMax * ship.Mass / (Unit * Rate), Strong[i] * Hot[i], 1e-5) && Near(ship.DeltaVRemainingRCS * ship.Mass / Unit / (Hot[i] * In(g)), 1.0, 1e-6));
            at = b.GetCondAmount(Stored); thrust = Push(0.5, 0.0, 0.4);
            Check("  two fifths of the thrust: as hot, for two fifths of the power", Near(thrust, 0.4 * Strong[i] * Hot[i], 1e-5) && Near((at - b.GetCondAmount(Stored)) * 7200.0, 0.4 * Kw(i), 1e-2), thrust.ToString());
            at = b.GetCondAmount(Stored); thrust = Push(0.5, 1.0, 1.0) / Math.Sqrt(2);
            Check("  forward and sideways at once: as hot, for twice the power, " + (2 * Kw(i)).ToString("0") + " kW, and the panels say the same as before", Near(thrust, Strong[i] * Hot[i], 1e-5) && Near((at - b.GetCondAmount(Stored)) * 7200.0, 2 * Kw(i), 1e-2) && Heat(h) == Says(Hot[i]), thrust + " " + (at - b.GetCondAmount(Stored)) * 7200.0);
            at = b.GetCondAmount(Stored); for (int s = 0; s < 60; s++) Second();
            Check("  a minute without a burn: nothing drawn", b.GetCondAmount(Stored) == at);
            // No power to speak of.
            b.mapConds[Stored].fCount = floor + 0.001; Second();
            gas = In(g); at = b.GetCondAmount(Stored); thrust = Push(1.0);
            Check("  with the battery at its last tenth: " + (Nozzle[i] > 1 ? "only its nozzle's gain left" : "cold") + ", " + Strong[i] * Nozzle[i] + " of thrust for the same gas, nothing drawn, and it says so", Near(thrust, Strong[i] * Nozzle[i], 1e-5) && Near(gas - In(g), Rate * Strong[i], 1e-5) && b.GetCondAmount(Stored) == at && Heat(h) == (Nozzle[i] > 1 ? Says(Nozzle[i]) : "cold") + ": not enough power", thrust + " " + Heat(h));
            Check("  and so do the game's sums", Near(ship.RCSAccelMax * ship.Mass / (Unit * Rate), Strong[i] * Nozzle[i], 1e-5));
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
            Check("joined to nothing: cold", Near(Push(1.0), 1.5, 1e-5));
            Sea(8000.0);
            CondOwner core = Maker(34e6);     // as the game fills a running reactor
            CondOwner b = Store(50.0);
            Head(3, core, b); g = Intake(200.0, true); Second();
            double sum = 0.0; for (int s = 0; s < 60; s++) { Second(); core.mapConds[Stored].fCount = 34e6; sum += Push(1.0); }
            Check("a running reactor on the network: hot for a minute, and the battery beside it is not touched", Near(sum, 60 * Strong[3] * Hot[3], 1e-3) && b.GetCondAmount(Stored) == 50.0, sum.ToString());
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
            CondOwner b = Store(floor + 6.0);
            for (int i = 0; i < HeadNames.Length; i++) Head(i, b);
            CondOwner g = Intake(5000.0, true);
            Second();
            double power = Enumerable.Range(0, HeadNames.Length).Sum(i => Kw(i)), strong = Strong.Sum(), mean = Strong.Select((s, i) => s * Hot[i]).Sum() / Strong.Sum(), least1 = Strong.Select((s, i) => s * Nozzle[i]).Sum() / Strong.Sum(), came = 0.0, cold = 0.0; int changes = 0; double last = strong * mean, least = 99.0;
            for (int s = 0; s < 600; s++)
            {
                if (s % 10 == 0) Second(); else Time(0.0);
                double t2 = Push(0.1);
                if (Math.Abs(t2 - last) > 1e-3) changes++;
                last = t2; came += t2 * 0.1; cold += strong * least1 * 0.1; least = Math.Min(least, b.GetCondAmount(Stored));
            }
            Check("one of each on one battery with 6 kWh to spare, a minute at full thrust: hot at their mean by strength, " + mean.ToString("0.000") + ", then cold at " + strong * least1 + ", the last tenth left alone", Near(last, strong * least1, 1e-3) && least >= floor && least < floor + power / 3600.0, last + " " + least);
            double hotFor = (floor + 6.0 - b.GetCondAmount(Stored)) * 3600.0 / power;
            Check("  " + hotFor.ToString("0.0") + " s of heat were paid for, and no more came than that", came <= cold + strong * (mean - least1) * (hotFor + 0.11) && came >= cold + strong * (mean - least1) * (hotFor - 1.0), came + " " + cold);
            Check("  it changes over once, a head or more at a time, and stays cold", changes <= 6, changes.ToString());
            // A little comes back: not enough, then enough.
            b.mapConds[Stored].fCount = floor + power * 4.9 / 3600.0; Second();
            Check("  with 4.9 seconds' worth put back they stay cold", Near(Mean, least1, 1e-6));
            b.mapConds[Stored].fCount = floor + power * 5.1 / 3600.0; Second();
            Check("  with 5.1 they come on", Near(Mean, mean, 1e-6), Mean.ToString());
        }

        // ---- in one bank with stock jets, then with peroxide
        {
            Sea(20000.0);
            CondOwner b = Store(full);
            Jet("ItmRCSCluster01"); Jet("ItmRCSCluster03"); Head(2, b); Head(2, b);
            CondOwner g = Intake(300.0, true);
            Second();
            double thrust = Push(1.0), mean = (1 + 1.75 * 1.25 + 3 * Hot[2]) / 5.75;
            Check("an S-Lift, a CL-03 and two Serenades: strength 5.75 at their mean by strength, " + mean.ToString("0.000") + ": each its own thrust", Near(thrust, 5.75 * mean, 1e-4), thrust.ToString());
            Check("  and only the two heaters are paid for", Near((full - b.GetCondAmount(Stored)) * 3600.0, 2 * Kw(2), 1e-2), ((full - b.GetCondAmount(Stored)) * 3600.0).ToString());
            CondOwner p = Intake(400.0, false);
            Second();
            double at = b.GetCondAmount(Stored), kgs = In(p), gas = In(g), stock = 1 + 1.75 * 1.25;
            thrust = Push(1.0);
            Check("with a peroxide intake: the two burn peroxide alone at 1.8, their heaters add nothing and draw nothing; the stock ones burn gas", Near(thrust, stock + 3 * 1.8, 1e-4) && Near(kgs - In(p), 3 * Rate, 1e-5) && Near(gas - In(g), 2.75 * Rate, 1e-5) && at == b.GetCondAmount(Stored), thrust + " " + (at - b.GetCondAmount(Stored)) * 3600.0);
            Check("  delta-v is what is left of both", Near(ship.DeltaVRemainingRCS * ship.Mass / Unit, In(g) * stock / 2.75 + In(p) * 1.8, 1e-2));
            tankOf[g].GasContainer.mapGasMols1["StatGasMolN2"] = 0.0; Second();
            Check("  the gas gone: those two alone", Near(Push(1.0), 3 * 1.8, 1e-4));
            // Peroxide for two among four, and electricity on top.
            Sea(20000.0);
            b = Store(full); for (int i = 0; i < 8; i++) Head(2, b); g = Intake(300.0, true); p = Intake(400.0, false); Second();
            thrust = Push(1.0); double took = 12 * Rate * Gas1 * (2.0625 - 2.24 * 3.5 / 12) * (1.0 + Leaks[2]);
            Check("eight Serenades on one peroxide intake: seven parts in 24 of the stream are peroxide, and with that heat their own bring it to 1.75, for " + took.ToString("#,0") + " kW", Near(thrust, 12 * 1.75, 1e-4) && Near(400.0 - In(p), 3.5 * Rate, 1e-5) && Near((full - b.GetCondAmount(Stored)) * 3600.0, took, 0.1), thrust + " " + (full - b.GetCondAmount(Stored)) * 3600.0);
        }

        // ---- the Serenade's two modes
        {
            Sea(8000.0);
            CondOwner b = Store(full), h = Head(2, b), g = Intake(200.0, true); Second();
            Action<string> choose = m =>
            {
                Interaction ia = (Interaction)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Interaction));
                ia.objThem = h; ia.strName = "ACTTsJetMode" + m;
                torch.GetType("Torchship.EquipmentActions", true).GetMethod("Postfix", Any).Invoke(null, new object[] { ia, false });
            };
            Harmony marks = new Harmony("test.modes");
            marks.Patch(AccessTools.Method(typeof(CondOwner), "SetCondAmount"), new HarmonyMethod(typeof(PeroxideRun).GetMethod("Mark", Any)));
            bool stockSaid = Row(h, "Mode") == "stock";
            choose("Performance"); choose("Performance"); Second(); warmth = 0.0;
            double at = b.GetCondAmount(Stored), thrust = Push(1.0), gas = 1.5 * Rate * Gas1 * 2.0625, drew = (at - b.GetCondAmount(Stored)) * 3600.0;
            Check("a Serenade set to performance: 1.75 on its own heater, " + (gas * 1.01).ToString("0") + " kW, a hundredth of it into the room, " + (warmth / 1000).ToString("0.0") + " kW; its panel says so", stockSaid && Row(h, "Mode") == "performance" && Near(thrust, 1.5 * 1.75, 1e-5) && Near(drew, gas * 1.01, 0.01) && Near(warmth, gas * 10.0, 1.0) && Heat(h) == Says(1.75), thrust + " " + drew + " " + warmth);
            Four(b); Second(); warmth = 0.0; at = b.GetCondAmount(Stored); thrust = Push(1.0);
            Check("  with a kiln aboard: no more than that, and its own heater rests", Near(thrust, 1.5 * 1.75, 1e-5) && Near((at - b.GetCondAmount(Stored)) * 3600.0, gas * Kiln, 0.01) && Near(warmth, gas * 3.3, 1.0));
            choose("Stock"); Second();
            Check("  set back to stock: as it was", Row(h, "Mode") == "stock" && !h.HasCond("IsTsJetPerformance"));
            Check("  no other jet has the row", Enumerable.Range(0, HeadNames.Length).Where(i => i != 2).All(i => !Rowed(Head(i, b), "Mode")));
            marks.UnpatchSelf();
        }

        // ---- a computer pilot's ship
        {
            Sea(8000.0);
            CondOwner b = Store(floor), h = Head(0, b), g = Intake(200.0, true);
            ship.strRegID = "TEST"; WatchTests.Set(ship, "bAIShip", true);
            Second();
            double at = b.GetCondAmount(Stored), thrust = Push(1.0);
            Check("a computer pilot's Chimera: hot with an empty battery, at 1.35, and nothing drawn", Near(thrust, 1.25 * 1.35, 1e-5) && b.GetCondAmount(Stored) == at && Heat(h) == Says(1.35), thrust.ToString());
            CondOwner full2 = Store(full); CondOwner ours = Head(2, full2); Second();
            thrust = Push(1.0);
            Check("  and a head of ours beside it: cold with a full one", Near(thrust, 1.25 * 1.35 + 1.5, 1e-5) && full2.GetCondAmount(Stored) == full && Heat(ours) == "cold: computer is flying", thrust + " " + Heat(ours));
            WatchTests.Set(ship, "bAIShip", false); Second(); Second();
            Check("  once it is not, both go by their power", Near(Push(1.0), 1.25 + 1.5 * Hot[2], 1e-5));
        }

        Heaters();
        Pairs();
        Warmed();
        Files();
        Courses();
    }

    /// <summary>Heads with no heater of their own, and the ship's heaters. The Jiko: strength 1, 1.75 hot; a barrel of 700 kW, a kiln of 1,700, a Compressore of 350.</summary>
    private static void Heaters()
    {
        Console.WriteLine("Fed heads, and heaters shared by the ship");
        const double full = 80.96, floor = 8.096;
        double each = Rate * Gas1 * 2.0625, thrust, at;        // kW for strength 1
        Func<double, double> half = kw => At(kw / (4 * each));       // the factor of four heads on this many kW
        CondOwner b, h, u, i, k;
        Func<CondOwner, double> drew = c => (full - c.GetCondAmount(Stored)) * 3600.0;
        {
            Sea(8000.0);
            b = Store(full); u = Two(b); h = Fed(); k = Intake(200.0, true);
            Second(); warmth = 0.0;
            thrust = Push(1.0);
            Check("one head, a barrel and a Kang: 1.75 S-Lifts' thrust for one's gas, " + (each * Barrel).ToString("0") + " kW at the barrel, half a percent of it into its room", Near(thrust, Top, 1e-5) && Near(200.0 - In(k), Rate, 1e-5) && Near(drew(b), each * Barrel, 1e-2) && Near(warmth, each * 5.0, 0.5), thrust + " " + drew(b) + " " + warmth);
            Check("  the panels: head \"" + Heat(h) + "\"; unit \"" + Row(u, "Heater") + "\", \"" + Row(u, "Ship's heaters") + "\", \"" + Row(u, "Last burn") + "\"; console \"" + Words() + "\"", Heat(h) == Says(Top) && Row(u, "Heater") == "hot" && Row(u, "Ship's heaters") == "700 kW" && Row(u, "Jets can use") == "458 kW" && Row(u, "Last burn") == (each * Barrel).ToString("#,0") + " kW" && Words() == "jet gas x1.75");
            Check("  acceleration and delta-v are the hot ones", Near(ship.RCSAccelMax * ship.Mass / (Unit * Rate), Top, 1e-5) && Near(ship.DeltaVRemainingRCS * ship.Mass / Unit / (Top * In(k)), 1.0, 1e-6));
            at = b.GetCondAmount(Stored); Push(0.5, 0.0, 0.4);
            Check("  two fifths of the thrust for half a second: a fifth of the energy", Near((at - b.GetCondAmount(Stored)) * 3600.0, each * Barrel * 0.2, 1e-2));
            at = b.GetCondAmount(Stored); for (int s = 0; s < 60; s++) Second();
            Check("  a minute without a burn: nothing drawn", b.GetCondAmount(Stored) == at);
            b.mapConds[Stored].fCount = floor + 0.001; Second();
            thrust = Push(1.0);
            Check("  the battery at its last tenth: cold, and all say so", Near(thrust, 1.0, 1e-5) && Heat(h) == "cold: no power for the heaters" && Row(u, "Heater") == "cold: not enough power" && Row(u, "Last burn") == "0.0 kW" && Words() == "jet gas x1.00, 1 heater off", thrust + " " + Heat(h) + " " + Words());
            b.mapConds[Stored].fCount = full; Second(); bool hot = Near(Push(1.0), Top, 1e-5);
            Count(u, false); Frame();
            Check("  charged again: hot. The unit switched off: cold", hot && Near(Push(1.0), 1.0, 1e-5) && Heat(h) == "cold: nothing makes hot gas", Heat(h));
            Check("  and with no heater left: \"" + Words() + "\"", Words() == "jet gas x1.00");
            CondOwner broken = Part("ItmTsHeaterBarrelDmg", 50, 12), off = Part("ItmTsHeaterBarrelOff", 53, 12); Count(broken, true); Count(off, true); Second();
            Check("  a broken unit and one that is off give nothing: \"" + Words() + "\", and the broken one says so", Near(Push(1.0), 1.0, 1e-5) && Words() == "jet gas x1.00, 2 heaters off" && Row(broken, "Heater") == "broken" && Row(off, "Heater") == "off", Words() + " " + Row(broken, "Heater"));
            Two(b); Second();
            Check("  with a good one beside them: \"" + Words() + "\"", Near(Push(1.0), Top, 1e-5) && Words() == "jet gas x1.75, 2 heaters off", Words());
            Count(broken, false); Count(off, false); Second();
            Check("  the two taken out: \"" + Words() + "\"", Words() == "jet gas x1.75", Words());
        }
        {
            // Too few, then enough.
            Sea(20000.0);
            b = Store(full); List<CondOwner> hs = new List<CondOwner>(); for (int n = 0; n < 4; n++) hs.Add(Fed());
            k = Intake(1000.0, true); u = Two(b); Second();
            thrust = Push(1.0);
            Check("four heads on 700 kW: " + half(700).ToString("0.000") + " each, and the barrel draws its limit and its room's half percent", Near(thrust, 4 * half(700), 1e-4) && Near(drew(b), 700 * Barrel, 0.05) && Words() == Gas(half(700)) && Heat(hs[0]) == Says(half(700)) + ": too few heaters", thrust + " " + drew(b) + " " + Heat(hs[0]));
            i = Heats("Compressore", 100.0, b); Second(); at = b.GetCondAmount(Stored);
            thrust = Push(1.0); double kW = (at - b.GetCondAmount(Stored)) * 3600.0;
            Check("  with a Compressore as well: \"" + Words() + "\", " + half(1050).ToString("0.000") + ", the barrel doing two thirds of it", Near(thrust, 4 * half(1050), 1e-4) && Near(kW, 1050 * Barrel, 0.05) && Words() == Gas(half(1050)) && Near(double.Parse(Row(u, "Last burn").Replace(" kW", "")), 700 * Barrel, 0.51) && Near(double.Parse(Row(i, "Last burn").Replace(" kW", "")), 350 * Drum, 0.51), thrust + " " + kW + " " + Words());
            Four(b); Second(); at = b.GetCondAmount(Stored);
            thrust = Push(1.0); kW = (at - b.GetCondAmount(Stored)) * 3600.0;
            Check("  and a kiln: all fully hot, and no more is drawn than their gas takes", Near(thrust, 4 * Top, 1e-4) && Near(kW, 4 * each * (1050 * Barrel + 1700 * Kiln) / 2750, 0.05) && Words() == "jet gas x1.75", thrust + " " + kW + " " + Words());
            Check("  the Compressore is an intake like the Kang: the gas on both is the ship's", Near(ship.GetRCSRemain(), In(k) + In(i), 1e-2));
            Sea(20000.0);
            b = Store(full); hs.Clear(); for (int n = 0; n < 4; n++) hs.Add(Fed()); Intake(1000.0, true); Four(b); Second(); bool few = Words() != "jet gas x1.75";
            Count(hs[0], false); Count(hs[1], false); Second();
            Check("two of four switched off: the two left have full heat", few && Near(Push(1.0), 2 * Top, 1e-4) && Words() == "jet gas x1.75", Words());
        }
        for (int q = 0; q < 4; q++)
        {
            // The Orochi in the Hydra's place: a bottle at each of its three inputs, found by the game's own routines.
            Sea(20000.0); b = Store(full); Fed();
            u = Part("ItmTsHeaterOrochi", 40, 40, q); Works(u, "TsHeaterOrochi");
            Tile t = Laid("IsPowerPath"); t.aConnectedPowerCOs = new List<Powered> { (Powered)typeof(CondOwner).GetField("pwr", Any).GetValue(b) };
            grid[Key(40, 40)] = t; Inside.Add(Key(40, 40));
            string[] inputs = u.mapPoints.Keys.Where(p => p.StartsWith("GasInput")).ToArray();
            foreach (string p in inputs)
            {
                CondOwner can = Part("ItmRTAN2", u.GetPos(p).x, u.GetPos(p).y);
                GasContainer inside = WatchTests.Alive<GasContainer>(); inside.mapGasMols1 = new Dictionary<string, double> { { "StatGasMolN2", 30.0 / N2 } };
                WatchTests.Set(can, "_gasContainerComponentReference", inside); can.mapConds["StatGasPressure"] = Cond("StatGasPressure", 1.0); can.mapConds["StatGasTemp"] = Cond("StatGasTemp", 293.0);
                Stand(can, u.GetPos(p)); ship.AddFluidMass(30.0);
            }
            Count(u, true); Second();
            double had = ship.GetRCSRemain(); thrust = Push(1.0);
            Check("an Orochi turned " + 90 * q + ", with 30 kg at each of its three inputs: the ship has 90, burns it at 1.75 and " + (each * Drum).ToString("0") + " kW, all from the one part", inputs.Length == 3 && Near(had, 90.0, 1e-3) && Near(thrust, Top, 1e-4) && Near(90.0 - ship.GetRCSRemain(), Rate, 1e-3) && Near(drew(b), each * Drum, 0.05), had + " " + thrust + " " + drew(b));
        }
        {
            // Heat paid for against heat in the gas, worked back from the thrust.
            System.Random r = new System.Random(7); double worst = 0.0;
            for (int n = 0; n < 60; n++)
            {
                Sea(20000.0); b = Store(full); int heads = 1 + r.Next(6); for (int j = 0; j < heads; j++) Fed();
                k = Intake(1000.0, true); double two = r.Next(3), four = r.Next(3) == 0 ? 1 : 0, small = r.Next(2), all = 700 * two + 1700 * four + 350 * small, over = all > 0 ? (700 * two * Barrel + 1700 * four * Kiln + 350 * small * Drum) / all : 1;
                for (int j = 0; j < two; j++) Two(b); if (four > 0) Four(b); if (small > 0) Heats("Compressore", 0.0, b);
                Second(); double much = 0.1 + 0.9 * r.NextDouble(); thrust = Push(0.5, 0.0, much);
                double f = thrust / (heads * much), gas = 1000.0 - In(k);
                worst = Math.Max(worst, Math.Abs(gas * Gas1 * (f * f - 1.0) * over - drew(b)));
            }
            Check("60 ships of 1 to 6 heads and any heaters, at any thrust: the energy drawn is what the speed of their gas takes, and what warms the rooms (worst " + worst.ToString("0.000") + " kJ)", worst < 0.2);
        }
        {
            // Two units on batteries of their own, one of them flat, then failing in a burn.
            Sea(20000.0);
            b = Store(full); CondOwner flat = Store(floor); for (int n = 0; n < 4; n++) Fed(); Intake(1000.0, true); Two(b); u = Two(flat); Second();
            thrust = Push(1.0);
            Check("two units on batteries of their own, one flat: \"" + Words() + "\"", Near(thrust, 4 * half(700), 1e-4) && flat.GetCondAmount(Stored) == floor && Row(u, "Heater") == "cold: not enough power" && Words() == Gas(half(700)) + ", 1 heater off", Words());
            flat.mapConds[Stored].fCount = full; Second(); bool all = Near(Push(1.0), 4 * half(1400), 1e-4);
            flat.mapConds[Stored].fCount = floor; thrust = Push(1.0);
            Check("  charged: all of it. Flat again in the middle of a burn: half at once", all && Words() == Gas(half(700)) + ", 1 heater off" && thrust < 4 * half(700) + 0.01 && thrust > 4 * half(700) - 0.05, thrust + " " + Words());
        }
        foreach (string stock in new[] { "ItmRCSCluster01", "ItmRCSCluster02", "ItmRCSCluster03" })
        {
            Sea(8000.0);
            b = Store(full); i = Heats("Compressore", 100.0, b); u = Four(b); h = Jet(stock); Second();
            double strong = h.GetCondAmount("StatThrustStrength"), exhaust = h.GetCondAmount("StatThrustExhaustV");
            thrust = Push(1.0);
            Check(stock + " with two heaters aboard: its own thrust, nothing drawn, no words on the console", Near(thrust, strong * exhaust, 1e-4) && b.GetCondAmount(Stored) == full && Row(u, "Heater") == "cold: no jet for hot gas" && Words() == null, thrust + " " + Row(u, "Heater"));
        }
        {
            Sea(20000.0);
            b = Store(full); Jet("ItmRCSCluster01"); Fed(); Fed(); k = Intake(100.0, true); Four(b); Second();
            double mean = (1 + Top + Top) / 3, said = ship.DeltaVRemainingRCS * ship.Mass / (Unit * Rate), came = 0.0;
            thrust = Push(1.0);
            Check("with an S-Lift: the plain mean of the three, " + mean + ", and heat for the two heads' share of the gas alone", Near(thrust, 3 * mean, 1e-4) && Near(drew(b), 2 * each * Kiln, 0.05) && Near(100.0 - In(k), 3 * Rate, 1e-4), thrust + " " + drew(b));
            came = thrust; int n = 0; while (n++ < 5000 && ship.GetRCSRemain() > 0.02) { came += Push(0.25) * 0.25; if (n % 4 == 0) Second(); }
            Check("  burnt to the end, what came is what the delta-v said", Near(came / said, 1.0, 1e-3), came + " of " + said);
            Sea(20000.0);
            b = Store(full); h = Fed(); CondOwner std = Head(2, b); k = Intake(100.0, true); Two(b); Second();
            thrust = Push(1.0); double level = 700 / (2.5 * Rate * Gas1), top = 700 * Barrel + 1.5 * Rate * Gas1 * (2.0625 - level) * (1.0 + Leaks[2]);
            Check("with a Serenade on 700 kW: the gas comes to both at " + Math.Sqrt(1 + level).ToString("0.000") + ", and the Serenade's own heater brings its share to 1.75, drawing only what is missing", Near(thrust, Math.Sqrt(1 + level) + 1.5 * Top, 1e-4) && Near(drew(b), top, 0.05) && Heat(std) == Says(Top) && Heat(h) == Says(Math.Sqrt(1 + level)) + ": too few heaters", thrust + " " + drew(b) + " " + Heat(std) + " " + Heat(h));
            at = b.GetCondAmount(Stored); thrust = Push(1.0, 1.0, 1.0) / Math.Sqrt(2); Second();
            Check("  forward and sideways at once: as hot, for twice the power", Near(thrust, Math.Sqrt(1 + level) + 1.5 * Top, 1e-4) && Near((at - b.GetCondAmount(Stored)) * 3600.0, 2 * top, 0.05), thrust + " " + (at - b.GetCondAmount(Stored)) * 3600.0);
            CondOwner p = Intake(300.0, false); Second(); at = b.GetCondAmount(Stored);
            thrust = Push(1.0);
            Check("  with a peroxide intake too: 1.8 for both, and no heater draws anything", Near(thrust, 2.5 * 1.8, 1e-4) && at == b.GetCondAmount(Stored) && Near(300.0 - In(p), 2.5 * Rate, 1e-4) && Words() == "jet gas x1.80", thrust + " " + Words());
            // Beside stronger stock jets: each gives its own thrust and no other's, hot, half hot and cold.
            foreach (string stock in new[] { "ItmRCSCluster03", "ItmRCSCluster02" })
                foreach (int fed in new[] { 1, 4 })
                {
                    Sea(20000.0);
                    b = Store(full); double alone = 0.0; for (int j = 0; j < 4; j++) { h = Jet(stock); alone += h.GetCondAmount("StatThrustStrength") * h.GetCondAmount("StatThrustExhaustV"); }
                    for (int j = 0; j < fed; j++) Fed();
                    k = Intake(3000.0, true); i = Heats("Compressore", 0.0, b); Second();
                    double part = Math.Min(1.0, 350 / (fed * each)), some = Push(1.0), kws = drew(b);
                    Four(b); Second();
                    double hot = Push(1.0), told = ship.DeltaVRemainingRCS * ship.Mass / (Unit * Rate), flown = 0.0;
                    for (int s = 0; s < 40; s++) { Second(); b.mapConds[Stored].fCount = full; flown += Push(1.0); }
                    bool sums = Near((told - ship.DeltaVRemainingRCS * ship.Mass / (Unit * Rate)) / flown, 1.0, 1e-3);
                    b.mapConds[Stored].fCount = floor; Second(); double none = Push(1.0);
                    Check("four " + stock + ", " + alone + " by themselves, and " + fed + " fed: " + some.ToString("0.000") + " on 350 kW, " + hot.ToString("0.000") + " with enough, " + none.ToString("0.000") + " cold; the stock ones gain nothing", Near(some, alone + fed * At(part), 1e-3) && Near(hot, alone + fed * Top, 1e-3) && Near(none, alone + fed, 1e-3) && Near(kws, 350 * Drum, 0.05) && sums, kws + " " + sums);
                }
            Sea(20000.0);
            b = Store(full); Head(0, b); Head(0, b); for (int j = 0; j < 4; j++) Jet("ItmRCSCluster03"); Intake(100.0, true); Second();
            Check("Chimeras and CL-03s with no head of ours: the game's own plain mean", Near(Push(1.0), 9.5 * (2 * 1.35 + 4 * 1.25) / 6, 1e-4));
            Sea(8000.0);
            b = Store(full); h = Fed(); Intake(100.0, true); u = Two(b); ship.strRegID = "TEST"; WatchTests.Set(ship, "bAIShip", true); Second();
            Check("a computer pilot's: cold, nothing drawn", Near(Push(1.0), 1.0, 1e-5) && b.GetCondAmount(Stored) == full && Heat(h) == "cold: computer is flying" && Row(u, "Heater") == "cold: computer flying");
            Sea(20000.0);
            b = Store(full); Fed(); Fed(); Fed(); Jet("ItmRCSCluster01"); Intake(100.0, true); Heats("Compressore", 100.0, b); Second();
            double gas = ship.GetRCSRemain(), accel = ship.RCSAccelMax;
            PutAway(); ship.SyncFuel();
            Check("saved and loaded: no gas is lost, and it is as hot as it was", Near(ship.GetRCSRemain(), gas, 1e-4) && ship.RCSAccelMax == accel, ship.GetRCSRemain() + " " + gas);
        }
    }

    /// <summary>A part at this place, turned so, its sockets joined to this; in the ship's count unless it is not to be.</summary>
    private static CondOwner Sits(string name, double x, double y, int q, params CondOwner[] sources)
    {
        CondOwner co = Part(name, x, y, q);
        if (!name.EndsWith("Dmg"))
        {
            Works(co, "TsSaetta" + (name.Contains("Needle") ? "Needle" : "Spike"));
            Tile t = Laid("IsPowerPath");
            t.aConnectedPowerCOs = sources.Select(s => (Powered)typeof(CondOwner).GetField("pwr", Any).GetValue(s)).ToList();
            foreach (string p in DataHandler.dictPowerInfo["TsSaettaNeedle"].aInputPts) { Vector2 at = co.GetPos(p); grid[Key(at.x, at.y)] = t; }
        }
        Count(co, true);
        return co;
    }

    /// <summary>The Saettas side by side, and the Nue Pro's gain.</summary>
    private static void Pairs()
    {
        Console.WriteLine("Saettas in pairs, and the Nue Pro on hot gas");
        const double full = 80.96, floor = 8.096; const string N = "ItmTsSaettaNeedle", S = "ItmTsSaettaSpike";
        CondOwner b = null, n, s, g = null;
        Func<double> drew = () => (full - b.GetCondAmount(Stored)) * 3600.0;
        Func<double, double> cost = f => Rate * Gas1 * (f * f - 1.0);               // kW for strength 1
        Action sea = () => { Sea(20000.0); b = Store(full); g = Intake(1000.0, true); };
        for (int q = 0; q < 4; q++)
        {
            int c = q == 0 ? 1 : q == 2 ? -1 : 0, k = q == 1 ? 1 : q == 3 ? -1 : 0;
            Func<string, double, double, int, CondOwner> put = (kind, along, off, turn) => Sits(kind, 30 + c * along - k * off, 30 + k * along + c * off, turn, b);
            sea(); n = put(N, 0, 0, q); s = put(S, 2, 0, q); Second();
            double thrust = Push(1.0);
            Check("turned " + 90 * q + ": a needle and a spike two tiles apart, 1.47 each, for the " + (3.2 * cost(1.4)).ToString("0") + " kW that 1.4 takes; the panels: \"" + Row(n, "Pair") + "\", \"" + Row(s, "Pair") + "\"", Near(thrust, 3.2 * 1.47, 1e-5) && Near(drew(), 3.2 * cost(1.4) * 1.0033, 0.01) && Near(1000.0 - In(g), 3.2 * Rate, 1e-4) && Heat(n) == Says(1.47) && Row(n, "Pair") == "yes, with a Bellandi Saetta S" && Row(s, "Pair") == "yes, with a Bellandi Saetta N", thrust + " " + drew());
            Count(s, false); Second();
            Check("  the spike taken out: 1.4, \"" + Row(n, "Pair") + "\"; put back on the other side: 1.47", Near(Push(1.0), 1.6 * 1.4, 1e-5) && Row(n, "Pair") == "no" && Again(put(S, -2, 0, q), 3.2 * 1.47));
            List<string> wrong = new List<string>();
            Action<string, string, double, double, int, double> no = (what, kind, along, off, turn, want) => { sea(); put(N, 0, 0, q); put(kind, along, off, turn); Second(); double got = Push(1.0); if (!Near(got, want, 1e-5)) wrong.Add(what + " " + got); };
            no("damaged", S + "Dmg", 2, 0, q, 1.6 * 1.4); no("off", S + "Off", 2, 0, q, 1.6 * 1.4); no("same kind", N, 2, 0, q, 3.2 * 1.4);
            no("one apart", S, 1, 0, q, 3.2 * 1.4); no("three apart", S, 3, 0, q, 3.2 * 1.4); no("four apart", S, 4, 0, q, 3.2 * 1.4); no("a tile out of line", S, 2, 1, q, 3.2 * 1.4);
            no("behind it", S, 0, 2, q, 3.2 * 1.4); no("facing away", S, 2, 0, (q + 2) % 4, 3.2 * 1.4); no("facing sideways", S, 2, 0, (q + 1) % 4, 3.2 * 1.4);
            Check("  nothing from one that is damaged, off, of the same kind, one, three or four tiles along, out of line, behind, or facing another way", wrong.Count == 0, string.Join("; ", wrong.ToArray()));
        }
        // One of the two without power, then none.
        sea(); CondOwner flat = Store(floor);
        n = Sits(N, 30, 30, 0, b); s = Sits(S, 32, 30, 0, flat); Second();
        Check("the spike without power: it is cold, and both still have the nozzles' gain: \"" + Row(n, "Pair") + "\", \"" + Heat(s) + "\"", Near(Push(1.0), 1.6 * (1.47 + 1.05), 1e-5) && Row(n, "Pair").StartsWith("yes") && Row(s, "Pair").StartsWith("yes") && Heat(s) == Says(1.05) + ": not enough power", Row(n, "Pair") + " " + Heat(s));
        flat.mapConds[Stored].fCount = full; Second();
        Check("  charged: both hot", Near(Push(1.0), 3.2 * 1.47, 1e-5));
        flat.mapConds[Stored].fCount = floor; b.mapConds[Stored].fCount = floor; Second();
        Check("  no power at all: 1.05 each and nothing drawn", Near(Push(1.0), 3.2 * 1.05, 1e-5) && b.GetCondAmount(Stored) == floor && flat.GetCondAmount(Stored) == floor);
        // Rows.
        foreach (int many in new[] { 3, 4 })
        {
            sea(); List<CondOwner> row = Enumerable.Range(0, many).Select(i => Sits(i % 2 == 0 ? S : N, 30 + 2 * i, 30, 0, b)).ToList(); Second();
            Check(many + " in a row, spike and needle in turn: 1.47 each, one between two no more than that", Near(Push(1.0), many * 1.6 * 1.47, 1e-4) && row.All(co => Heat(co) == Says(1.47)));
        }
        // Fed.
        sea(); n = Sits(N, 30, 30, 0, b); s = Sits(S, 32, 30, 0, b); CondOwner pro = Head(5, b); Four(b); Second();
        double thrust2 = Push(1.0), level = 1700 / (4.7 * Rate * Gas1), own = Rate * Gas1 * (2.0625 - level) * (3.2 * 1.0033 + 1.5 * 1.006), shared = 1700 * Kiln;
        Check("on gas from a kiln: 1.75 all three, and 1.8375 with the pair's gain, 1.925 with the Nue Pro's, their heaters paying for what they add", Near(thrust2, 3.2 * 1.8375 + 1.5 * 1.925, 1e-4) && Near(drew(), own + shared, 0.1) && Words() == Gas(Math.Sqrt(1 + level)), thrust2 + " " + drew() + " for " + (own + shared) + " " + Words());
        CondOwner p = Intake(500.0, false); Intake(500.0, false); Second(); double at = b.GetCondAmount(Stored);
        thrust2 = Push(1.0);
        Check("  on peroxide: 1.89 and 1.98, and nothing drawn", Near(thrust2, 3.2 * 1.89 + 1.5 * 1.98, 1e-4) && at == b.GetCondAmount(Stored) && Words() == "jet gas x1.80", thrust2 + " " + Words());
        b.mapConds[Stored].fCount = floor; Second();
        Check("  on peroxide without power: the same", Near(Push(1.0), 3.2 * 1.89 + 1.5 * 1.98, 1e-4) && Heat(n) == Says(1.89), Heat(n));
        // To the last drop, and through a save.
        Sea(20000.0); b = Store(full); g = Intake(40.0, true); Sits(N, 30, 30, 0, b); Sits(S, 32, 30, 0, b); Second();
        double said = ship.DeltaVRemainingRCS * ship.Mass / (Unit * Rate), came = 0.0, accel = ship.RCSAccelMax; PutAway(); ship.SyncFuel();
        bool kept = ship.RCSAccelMax == accel && Near(In(g), 40.0, 1e-4);
        for (int i = 0; i < 400 && ship.GetRCSRemain() > 0.02; i++) { came += Push(0.25) * 0.25; if (i % 4 == 0) Second(); }
        Check("a pair saved and loaded is as it was, and burnt to the end gives the delta-v it showed", kept && Near(came / said, 1.0, 1e-3), came + " of " + said);
    }
    private static bool Again(CondOwner co, double thrust) { Second(); return Near(Push(1.0), thrust, 1e-5); }

    /// <summary>A 3x4 room with 14 wall tiles, by Ad Aspera's own Give and Step, while four fed heads fire for five minutes in steps this long. The air and the walls at the end and the hottest the air was, K.</summary>
    private static double[] Warm(double each)
    {
        Type thermal = typeof(AdAspera.Radiators).Assembly.GetType("AdAspera.RoomThermal", true);
        Sea(20000.0);
        CondOwner b = Store(80.96); for (int n = 0; n < 4; n++) Fed();
        Intake(5000.0, true); Four(b); Second();
        CondOwner co = Part("ItmBattery02", 1, 1); co.mapConds = new Dictionary<string, Condition>();
        foreach (KeyValuePair<string, double> c in new Dictionary<string, double> { { "StatGasTemp", 293.0 }, { "StatSolidTemp", 293.0 }, { "StatGasPressure", 101.3 }, { "StatVolume", 12 * 0.256 } }) co.mapConds[c.Key] = Cond(c.Key, c.Value);
        GasContainer gas = WatchTests.Alive<GasContainer>();
        gas.mapGasMols1 = new Dictionary<string, double> { { "StatGasMolTotal", 101.3 * 12 * 0.256 / (0.008314 * 293.0) } };
        WatchTests.Set(co, "_gasContainerComponentReference", gas);
        Room was = room;
        room = (Room)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Room));
        WatchTests.Set(room, "coRoom", co); room.aTiles = Enumerable.Range(0, 12).Select(n => space).ToList();
        object plan = thermal.GetMethod("Geometry", Any).Invoke(null, new object[] { ship }), walls = Activator.CreateInstance(thermal.GetNestedType("RoomGeo", Any), true);
        walls.GetType().GetField("Boundary", Any).SetValue(walls, 14);
        ((System.Collections.IDictionary)plan.GetType().GetField("Geo", Any).GetValue(plan))[co.strID] = walls;
        ((System.Collections.IDictionary)plan.GetType().GetField("ById", Any).GetValue(plan))[co.strID] = room;
        MethodInfo step = thermal.GetMethod("Step", Any);
        Action run = () => { double t = co.mapConds["StatGasTemp"].fCount; co.mapConds["StatGasTemp"].fCount += gas.fDGasTemp; co.mapConds["StatGasPressure"].fCount *= (t + gas.fDGasTemp) / t; gas.fDGasTemp = 0.0; };
        double hottest = 0.0, air = 0.0, deck = 0.0, since = 0.0; realHeat = true;
        try
        {
            for (int n = 0; n < Math.Round(300.0 / each); n++)
            {
                b.mapConds[Stored].fCount = 1e4;
                Push(each); run();
                air = co.mapConds["StatGasTemp"].fCount; deck = co.mapConds["StatSolidTemp"].fCount; hottest = Math.Max(hottest, air);
                since += each;
                if (since > 60.0) since = 0.0;                      // a time skip, to Ad Aspera
                else if (since > 0.999) { step.Invoke(null, new object[] { gas, co, since }); run(); since = 0.0; }
            }
        }
        finally { realHeat = false; room = was; }
        return new[] { air - 293.0, deck - 293.0, hottest - 293.0 };
    }

    private static void Warmed()
    {
        Console.WriteLine("The room a heater stands in, by Ad Aspera's own sums");
        Type plugin = typeof(AdAspera.Radiators).Assembly.GetType("AdAspera.Plugin", true);
        Action<string, object> set = (name, value) =>
        {
            FieldInfo f = plugin.GetField(name, Any); object entry = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(f.FieldType);
            f.FieldType.GetField("_typedValue", Any).SetValue(entry, value); f.SetValue(null, entry);
        };
        // As Ad Aspera has them when nobody has changed them, but for the sun.
        set("WallsEnabled", true); set("Convection", 8f); set("StructureHeat", 10f); set("HullEmittance", 0.03f); set("DecksRadiate", true); set("InteriorWallU", 1f); set("SunEnabled", false); set("AtmoEnabled", false);
        peroxide.GetNestedType("Sky", Any).GetField("walled", Any).SetValue(null, plugin.GetField("WallsEnabled", Any).GetValue(null));
        double[] real = Warm(0.1);
        Check("a sealed 3x4 room with a kiln at full draw, 5.6 kW of it lost there, for five minutes in tenths of a second: the air " + real[0].ToString("0.0") + " K warmer, the walls " + real[1].ToString("0.0"), real[0] > 55 && real[0] < 62 && real[1] > 7 && real[1] < 9, real[0] + " " + real[1]);
        foreach (double each in new[] { 1.0, 10.0, 60.0, 100.0, 300.0 })
        {
            double[] now = Warm(each);
            Check("  in steps of " + each + " s: the same within 4 K, " + now[0].ToString("0.0") + " and " + now[1].ToString("0.0") + ", never hotter than " + now[2].ToString("0.0"), Near(now[0], real[0], 4.0) && Near(now[1], real[1], 0.2) && now[2] < real[2] + 4.0, now[0] + " " + now[1] + " " + now[2]);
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
        Check("  a ship without one, or one whose jets do not add up, is left as it is", double.IsNaN(summed(false, 2, 2, new[] { "ItmRCSCluster01", "ItmRCSCluster01" })) && double.IsNaN(summed(false, 4, 3, tug)));
        double mixed = summed(false, 0, 3, new[] { "ItmRCSCluster04", "ItmRCSCluster03", "ItmTsJiko" });
        Check("  with a head of ours too: by strength, that head cold", Near(mixed, (1.25 * 1.35 + 1.75 * 1.25 + 1.0) / 4 * 3, 1e-9), mixed.ToString());
        // The peroxide jet of 0.13.0 in a save.
        Sea(20000.0);
        Func<string, string, JsonCondOwnerSave> kept = (name, factor) => new JsonCondOwnerSave { strCODef = name, aConds = new[] { "IsInstalled=1.0x1", "StatThrustStrength=1.0x1", "StatThrustExhaustV=1.0x" + factor, "StatDamage=1.0x7.5" } };
        JsonShip saved = (JsonShip)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(JsonShip));
        Action read = () => { saved.fShallowRCSRemass = 700; saved.fShallowRCSRemassMax = 1200; ship.json = saved; jets.GetNestedType("RecordPatch", Any).GetMethod("Prefix", Any).Invoke(null, new object[] { ship }); };
        Func<int, double> says = n => EquipmentTests.AmountIn(saved.aCOs[n].aConds, "StatThrustExhaustV");
        saved.aCOs = new[] { kept("ItmTsPeroxideJet", "1.8"), kept("ItmTsPeroxideJetLoose", "1.8"), kept("ItmRCSCluster03", "1.25"), new JsonCondOwnerSave { strCODef = "ItmTsPeroxideJetDmg", aConds = new[] { "IsDamaged=1.0x1" } }, null };
        read();
        Check("a peroxide jet in a save of 0.13.0 stays one, with its wear: cold to the game now, 1.0 and not 1.8; no other part is touched", saved.aCOs[0].strCODef == "ItmTsPeroxideJet" && says(0) == 1.0 && says(1) == 1.0 && says(2) == 1.25 && saved.aCOs[0].aConds.Length == 4 && EquipmentTests.AmountIn(saved.aCOs[0].aConds, "StatDamage") == 7.5);
        Check("  its ship's propellant is taken as full, so that nothing is drawn from the tanks for that version's figure", saved.fShallowRCSRemass == 1200);
        read();
        Check("  once only: a jet saved by this version leaves the record alone", saved.fShallowRCSRemass == 700);
        ship.json = null;
        // One beside a Serenade on a gas heater, with no peroxide aboard; then cold.
        {
            CondOwner b = Store(80.96), jet = Jet(); Head(2, b); Intake(100.0, true); Four(b); Second();
            Check("a Cob on a kiln alone, a Serenade beside it: 1.75 both", Near(Push(1.0), 3.25 * Top, 1e-4) && Heat(jet) == Says(Top), Heat(jet));
            b.mapConds[Stored].fCount = 8.096; Second();
            Check("  with no power: both cold at 1.0, and it still fires", Near(Push(1.0), 3.25, 1e-4) && Heat(jet) == "cold: no power for the heaters", Heat(jet));
        }
        // A fitted Chimera in a save.
        CondOwner co = Part("ItmRCSCluster04", 5, 5);
        co.mapConds["StatThrustExhaustV"].fCount = 2.0; co.mapConds["StatBasePrice"].fCount = 12370.0;
        JsonCondOwnerSave save = new JsonCondOwnerSave { aConds = new[] { "IsMiura=1.0x1", "StatThrustExhaustV=1.0x2", "StatBasePrice=1.0x12370", "StatDamage=1.0x1.5" } };
        electro.GetNestedType("ReadPatch", Any).GetMethod("Postfix", Any).Invoke(null, new object[] { co, save });
        Check("a Chimera read from a save made before: factor 1.35, $7,000", Near(co.GetCondAmount("StatThrustExhaustV"), 1.35, 1e-6) && Near(co.GetCondAmount("StatBasePrice"), 7000.0, 1e-3), co.GetCondAmount("StatThrustExhaustV") + " " + co.GetCondAmount("StatBasePrice"));
        save.aConds = new[] { "IsMiura=1.0x1", "StatThrustExhaustV=1.0x1.35", "StatBasePrice=1.0x7000", "StatDamage=1.0x1.5" };
        electro.GetNestedType("WritePatch", Any).GetMethod("Postfix", Any).Invoke(null, new object[] { co, save });
        Check("  and written as the game's own: factor 2, $12,370, the rest untouched", EquipmentTests.AmountIn(save.aConds, "StatThrustExhaustV") == 2.0 && EquipmentTests.AmountIn(save.aConds, "StatBasePrice") == 12370.0 && save.aConds[0] == "IsMiura=1.0x1" && save.aConds[3] == "StatDamage=1.0x1.5", string.Join(" ", save.aConds));

        // A peroxide jet of 0.13.0, which had less thrust and cost less.
        foreach (string form in new[] { "", "Loose", "Dmg" })
        {
            co = Part("ItmTsPeroxideJet" + form, 5, 5); JsonCondOwner now1 = DataHandler.dictCOs["ItmTsPeroxideJet" + form];
            if (form != "Dmg") co.mapConds["StatThrustStrength"].fCount = 1.0;
            co.mapConds["StatBasePrice"].fCount = 8140.0;
            electro.GetNestedType("ReadPatch", Any).GetMethod("Postfix", Any).Invoke(null, new object[] { co, save });
            Check("a peroxide jet read from a save of 0.13.0" + (form == "" ? "" : ", " + form) + ": this version's thrust and price", (form == "Dmg" || Near(co.GetCondAmount("StatThrustStrength"), 1.75, 1e-6)) && Near(co.GetCondAmount("StatBasePrice"), EquipmentTests.AmountIn(now1.aStartingConds, "StatBasePrice"), 1e-3), co.GetCondAmount("StatThrustStrength") + " " + co.GetCondAmount("StatBasePrice"));
        }

        // Put away hot, brought back: nothing gained or lost.
        foreach (bool both in new[] { false, true })
        {
            Sea(20000.0);
            CondOwner b = Store(80.96), g; Head(2, b); Head(0, b); if (both) { Jet(); Jet(); }
            g = Intake(100.0, true); CondOwner p = both ? Intake(300.0, false) : null;
            Second();
            double gas = In(g), per = both ? In(p) : 0.0, accel = ship.RCSAccelMax;
            PutAway(); ship.SyncFuel();
            Check("saved and loaded" + (both ? ", with peroxide" : "") + ": no propellant is lost, and the heaters are as they were", Near(In(g), gas, 1e-4) && (!both || Near(In(p), per, 1e-4)) && ship.RCSAccelMax == accel, In(g) + " " + (both ? In(p) : 0.0));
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
        const double kg = 125.0;
        double mean = (1.5 * Hot[2] + 1.0) / 2.5, share = 0.6, energy = kg * share * Gas1 * (Hot[2] * Hot[2] - 1.0) * (1.0 + Leaks[2]) / 3600.0;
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
            string end = Fly(kg / (2.5 * Rate), each, kg, out used, g);
            Check("a plotted burn of 125 kg, a Serenade and an S-Lift, in steps of " + each + " s: flown, 125 kg gone and " + energy.ToString("0.00") + " kWh for the one's three fifths of it", end == "flown" && Near(used, kg, 0.02) && Near(80.96 - b.GetCondAmount(Stored), energy, 0.002), end + " " + used + " " + (80.96 - b.GetCondAmount(Stored)));
        }
        // The power goes halfway.
        foreach (double each in new[] { 1.0, 20.0 })
        {
            set(80.96);
            string end = Fly(kg / (2.5 * Rate), each, kg, out used, g, n => { if (n * each >= 40.0 && b.GetCondAmount(Stored) > 9) b.mapConds[Stored].fCount = 8.1; });
            double step = each * 2.5 * Rate, fair = 40.0 * 2.5 * Rate + step + step * (mean - 1.0) / 1.0;
            Check("the power gone after 40 s, in steps of " + each + " s: the course ends at once with the game's alarm, and the step it had already flown costs the gas of a cold one, " + fair.ToString("0.0") + " kg in all", end == "ended" && Near(used, fair, 0.05), end + " " + used);
            Check("  and the heater is off", Heat(head) == "cold: not enough power");
        }
        // Plotted cold.
        set(8.1);
        string cold = Fly(kg / (2.5 * Rate), 1.0, kg, out used, g, n => { if (n == 5) { b.mapConds[Stored].fCount = 80.0; Second(); } });
        Check("plotted cold: flown cold to the end, though there is power by then, with nothing drawn", cold == "flown" && Near(used, kg, 0.02) && b.GetCondAmount(Stored) == 80.0, cold + " " + used + " " + b.GetCondAmount(Stored));
        // Fed heads: an S-Lift and two of them on 350 kW, so partly hot.
        double some = 350 / (2 * Rate * Gas1 * 2.0625), warm = kg * 2 / 3 * Gas1 * 2.0625 * some * Drum / 3600.0, fedMean = (1 + 2 * At(some)) / 3;
        CondOwner unit = null;
        Action feed = () =>
        {
            Sea(20000.0); ship.aNavs = new List<CondOwner>(); ship.strRegID = "TEST";
            b = Store(80.96); head = Fed(); Fed(); Jet("ItmRCSCluster01"); g = Intake(1000.0, true); unit = Heats("Compressore", 0.0, b);
            Second(); Second();
        };
        foreach (double each in new[] { 0.1, 1.0, 45.0 })
        {
            feed();
            string end = Fly(kg / (3 * Rate), each, kg, out used, g);
            Check("a plotted burn with two fed heads short of heat, in steps of " + each + " s: flown, 125 kg gone, " + warm.ToString("0.00") + " kWh", end == "flown" && Near(used, kg, 0.02) && Near(80.96 - b.GetCondAmount(Stored), warm, 0.002), end + " " + used + " " + (80.96 - b.GetCondAmount(Stored)));
        }
        feed();
        cold = Fly(kg / (3 * Rate), 1.0, kg, out used, g, n => { if (n == 20) Count(unit, false); });
        double owed = 20 * 3 * Rate + 3 * Rate * (1 + (fedMean - 1.0) / 1.0);
        Check("  the heater switched off after 20 s: the course ends at once, its last step costing the gas of cold jets, " + owed.ToString("0.0") + " kg in all", cold == "ended" && Near(used, owed, 0.05), cold + " " + used);
        feed();
        cold = Fly(kg / (3 * Rate), 1.0, kg, out used, g, n => { if (n == 0) Two(b); });
        Check("  a heater added after it was plotted: flown and paid for as plotted", cold == "flown" && Near(used, kg, 0.02) && Near(80.96 - b.GetCondAmount(Stored), warm, 0.002), cold + " " + used + " " + (80.96 - b.GetCondAmount(Stored)));
        // By strength: a CL-03 beside a fed one, the power gone on the way.
        Sea(20000.0); ship.aNavs = new List<CondOwner>(); ship.strRegID = "TEST";
        b = Store(80.96); Fed(); Jet("ItmRCSCluster03"); g = Intake(1000.0, true); Two(b); Second(); Second();
        cold = Fly(kg / (2.75 * Rate), 1.0, kg, out used, g, n => { if (n == 20) b.mapConds[Stored].fCount = 8.1; });
        double coldSum = 1.75 * 1.25 + 1.0; owed = 21 * 2.75 * Rate + 2.75 * Rate * 0.75 / coldSum;
        Check("  a CL-03 beside a fed one, the power gone after 20 s: ended, its last step costing what the two would burn cold, " + owed.ToString("0.0") + " kg in all", cold == "ended" && Near(used, owed, 0.05), cold + " " + used);
        // On peroxide: a CL-03 beside a fed one, plotted at 1.8 with peroxide to spare, then with too little.
        foreach (double kgs in new[] { 200.0, 10.0 })
        {
            Sea(20000.0); ship.aNavs = new List<CondOwner>(); ship.strRegID = "TEST";
            Fed(); Jet("ItmRCSCluster03"); g = Intake(1000.0, true); CondOwner p = Intake(kgs, false); Second(); Second();
            cold = Fly(kg / (2.75 * Rate), 1.0, kg, out used, g);
            double peroxide = kgs - In(p);
            Check("  the same on peroxide, " + kgs + " kg of it: " + (kgs > 100 ? "flown, 45 kg of it and 80 of gas" : "it runs out, and the course ends there with the game's alarm"), kgs > 100 ? cold == "flown" && Near(peroxide, kg / 2.75, 0.02) && Near(used, kg * 1.75 / 2.75, 0.02) : cold == "ended" && Near(peroxide, 10, 0.011) && used < 22, cold + " " + peroxide + " " + used);
        }
        // A pair of Saettas; then one of them switched off on the way.
        foreach (bool parted in new[] { false, true })
        {
            Sea(20000.0); ship.aNavs = new List<CondOwner>(); ship.strRegID = "TEST";
            b = Store(80.96); Sits("ItmTsSaettaNeedle", 30, 30, 0, b); CondOwner other = Sits("ItmTsSaettaSpike", 32, 30, 0, b); g = Intake(1000.0, true); Second(); Second();
            cold = Fly(kg / (3.2 * Rate), 1.0, kg, out used, g, n => { if (parted && n == 20) b.mapConds[Stored].fCount = 8.1; });
            double took = kg * Gas1 * (1.4 * 1.4 - 1.0) * 1.0033 / 3600.0;
            Check("  a pair of Saettas" + (parted ? ", the power gone after 20 s: ended" : ": flown, 125 kg gone and " + took.ToString("0.00") + " kWh"), parted ? cold == "ended" && used < 22 * 3.2 * Rate : cold == "flown" && Near(used, kg, 0.02) && Near(80.96 - b.GetCondAmount(Stored), took, 0.002), cold + " " + used + " " + (80.96 - b.GetCondAmount(Stored)));
        }
        // Stock ships.
        Sea(20000.0); ship.aNavs = new List<CondOwner>(); Jet("ItmRCSCluster01"); g = Intake(1000.0, true); Second();
        cold = Fly(kg / Rate, 1.0, kg, out used, g);
        Check("a stock ship's course is the game's alone", cold == "flown" && Near(used, kg, 0.02), cold + " " + used);
        h.UnpatchSelf();
    }
}
