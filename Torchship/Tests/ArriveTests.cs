// The Approach module flown outside the game by the same means as Cruise, of whose checks this is a part (CruiseTests.cs says what is
// the game's own and what is stood in for): to stations and ships in orbit and in the air of Venus, on gas and on rotors, with
// Ad Aspera's carried gravity, its two readings of the air and its RealLift; letting go, refusing, and saving.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Ostranauts.ShipGUIs.Utilities;
using SolarSystem;
using Torchship;
using Torchship.NavMods;
using UnityEngine;

internal static partial class CruiseTests
{
    private static readonly Kind Station = new Kind { Name = "a station", Dry = 5e6, Wet = 5e6, Cols = 120, Rows = 120 };

    /// <summary>A world with something to go to, so many metres off along the horizon and up. how: held by the body where it is, held in orbit, or loose.</summary>
    private static World Bound(Kind kind, double upKm, double alongM, double upM, string how, double speed, double lean = 0, int mode = 0, params Kind[] tow)
    {
        World w = new World(kind, upKm, 0, speed, lean, mode, "Venus", 0.7, tow);
        if (!DataHandler.dictCOOverlays.ContainsKey(ArriveChip.Item)) { int sold; ArriveChip.Make(out sold); }
        board = Thing(ArriveChip.Item);
        double r = w.Body.fRadiusKM * 1000 + upKm * 1000;
        Ship t = w.Make("H-STN", Station, upKm + upM / 1000, 0, how == "loose" ? speed : 0, 0, 0.7 + alongM / r);
        if (how == "held") t.objSS.LockToBO(w.Body);
        else if (how == "orbit") t.objSS.LockToBOOrbit(w.Body);
        w.Feel();
        NavPOI cross = Blank<NavPOI>();
        Set(cross, "_ship", t);
        typeof(GUIOrbitDraw).GetProperty("CrossHairTarget", Any).SetValue(null, cross, null);
        return w;
    }

    private static Ship Goal { get { return sky.dictShips["H-STN"]; } }
    private static double Gap(World w) { return (w.Ship.objSS.GetDistance(Goal.objSS) - CollisionManager.GetCollisionDistanceAU(w.Ship, Goal)) / Metre; }
    private static double Slip(World w)
    {
        double x = (w.Ship.objSS.vVelX - Goal.objSS.vVelX) / Metre, y = (w.Ship.objSS.vVelY - Goal.objSS.vVelY) / Metre;
        return Math.Sqrt(x * x + y * y);
    }

    private sealed class Way { internal double Time, SaidTime, SaidDv, Gas, Least = 1e12, Fastest, Lowest = 1e12, Off, Slip; internal string Phases = ""; internal bool There, Calm; public override string ToString() { return Time.ToString("0") + " s (said " + SaidTime.ToString("0") + "), " + Off.ToString("0.0") + " m out at " + Slip.ToString("0.00") + " m/s, " + Phases; } }

    /// <summary>Engages and flies until it lets go.</summary>
    private static Way Go(World w, double speed, double km, double step, double limit = 3000)
    {
        Way y = new Way();
        ArriveSet set = new ArriveSet { Speed = speed, StopKm = km };
        Arrive.Keep(w.Nav, set);
        double gas = extras[w.Ship].Gas, was = Gap(w);
        string why = Arrive.Engage(w.Nav, Goal);
        if (why != null) { y.Phases = "refused: " + why; return y; }
        ArriveShown shown = Arrive.Shown(w.Nav, false, false);
        Ship.EngineMode mode = Cruise.Mode(w.Nav);
        double a, b;
        Vector2 g;
        BodyOrbit by;
        ArriveLaw.Reckon(set, Arrive.See(w.Ship, Goal, 1.0, ref mode, out a, out b, out g, out by), out y.SaidTime, out y.SaidDv);
        ArrivePhase last = ArrivePhase.None;
        extras[w.Ship].Jump = 0;
        for (; y.Time < limit;)
        {
            double dt = Frame(step);
            Arriving c = Arrive.From(w.Nav);
            w.Tick(dt);
            y.Time += dt;
            double gap = Gap(w);
            y.Least = Math.Min(y.Least, gap);
            y.Lowest = Math.Min(y.Lowest, w.Up);
            y.Fastest = Math.Max(y.Fastest, (was - gap) / dt);
            was = gap;
            if (c != null && c.Last.Phase != last && c.Last.Phase != ArrivePhase.None) { last = c.Last.Phase; y.Phases += (y.Phases == "" ? "" : " ") + last; }
            if (Arrive.From(w.Nav) == null) { y.There = true; break; }
        }
        y.Off = Gap(w) - km * 1000;
        y.Slip = Slip(w);
        y.Gas = gas - extras[w.Ship].Gas;
        y.Calm = extras[w.Ship].Jump < 0.31;
        return y;
    }

    private static double Circles(double upKm) { BodyOrbit b = sky.aBOs["Venus"]; double r = b.fRadiusKM * 1000 + upKm * 1000; b.UpdateTime(StarSystem.fEpoch); return Math.Sqrt(sky.GetGravAccel(b, new ShipSitu { vPosx = b.dXReal + r * Metre, vPosy = b.dYReal }).magnitude / Metre * r); }

    private static void Arriving_()
    {
        Console.WriteLine("Approach in orbit, on gas");
        double round = Circles(5000);
        foreach (string how in new[] { "orbit", "loose" })
            foreach (double step in new[] { Play, 16.0 / 30 })
            {
                World w = Bound(Squall, 5000, 200000, 15000, how, round, 80);
                extras[w.Ship].Gas = 1e5;
                w.Open = true;
                Way y = Go(w, 300, 1, step);
                Check("200 km to a station " + (how == "orbit" ? "held in its orbit" : "going round by itself") + ", at 300 m/s" + (step == Play ? "" : ", at 16x"), y.There && Math.Abs(y.Off) < 3 && y.Slip < 0.3 && y.Least > 940 && y.Fastest < 306 && y.Phases == "Turn Close Brake Stop" && y.Calm, y.ToString());
                Check("  as long as it said", Math.Abs(y.Time - y.SaidTime) < 0.08 * y.Time);
                for (int i = 0; i < 60; i++) w.Tick(Play);
                Check("  then it lets go, says so once, and the game's station keeping has her", Arrive.From(w.Nav) == null && Kept(w) && log.Count == 1 && log[0] == "Approach is off: stopped beside h-stn, station keeping is on." && !w.Memory.ContainsKey(Arrive.OnKey), string.Join(" / ", log));
                for (int i = 0; i < 600 / step; i++) w.Tick(Frame(step));
                Check("  and ten minutes on has her there still", Math.Abs(Gap(w) - 1000) < 5 && Slip(w) < 1.0, (Gap(w) - 1000).ToString("0.0") + " m out, " + Slip(w).ToString("0.00") + " m/s");
                Check("  STOP stays lit while she lies there, and ENGAGE is dark", Lamps(w) == "Stop, dark", Lamps(w));
            }
        {
            World w = Bound(Squall, 5000, 3000, 0, "orbit", round, 0, 0, Tow);
            extras[w.Ship].Gas = 1e5;
            double was = Gap(w);
            Way y = Go(w, 50, 12, 16.0 / 30);
            Check("with a ship in tow and nearer than the distance set, she backs off to 12 km", y.There && Math.Abs(y.Off) < 5 && y.Slip < 0.3 && y.Least > was - 30, y + "; from " + was.ToString("0") + " m, never nearer than " + y.Least.ToString("0"));
            w = Bound(Tricorn, 5000, 60000, 0, "orbit", round, 180);
            extras[w.Ship].Gas = 1e5; extras[w.Ship].Sputter = 0.6f;
            y = Go(w, 200, 2.5, Play);
            Check("a light ship on worn thrusters, tail first: 60 km, to 2.5 km", y.There && Math.Abs(y.Off) < 3 && y.Slip < 0.3 && y.Least > 2400, y.ToString());
        }

        Type ad = typeof(AdAspera.OrbitFrame).Assembly.GetType("AdAspera.Plugin", true);
        foreach (string off in new[] { "CarriedGravity", "AccurateStep", "both" })
        {
            foreach (string o in new[] { "CarriedGravity", "AccurateStep" }) if (off == o || off == "both") Setting(ad, o, false);
            World w = Bound(Squall, 400, 150000, 5000, "orbit", Circles(400), 80);
            extras[w.Ship].Gas = 1e5;
            Way y = Go(w, 250, 1, 16.0 / 30);
            Check("low over Venus with Ad Aspera's " + (off == "both" ? "CarriedGravity and AccurateStep" : off) + " off, at 16x", y.There && Math.Abs(y.Off) < 3 && y.Slip < 0.3 && y.Least > 940 && y.Calm, y.ToString());
            foreach (string o in new[] { "CarriedGravity", "AccurateStep" }) Setting(ad, o, true);
        }

        foreach (bool lift in new[] { false, true })
            foreach (bool thin in new[] { false, true })
            {
                Lifting(lift); Real(thin);
                Console.WriteLine("Approach in the air of Venus, on rotors: RealLift " + (lift ? "on" : "off") + ", RealHeights " + (thin ? "on" : "off"));
                foreach (Kind kind in new[] { Squall, Boomerang })
                    foreach (double step in new[] { Play, 16.0 / 30 })
                    {
                        World w = Bound(kind, 50, 30000, 200, "held", 0, 20, 3).Trim();
                        w.Open = true;
                        w.Memory["slidThrottle"] = "1";
                        Way y = Go(w, 100, 1, step);
                        Check(kind.Name + ", 30 km along to a floating station at 100 m/s" + (step == Play ? "" : ", at 16x"), y.There && Math.Abs(y.Off) < 5 && y.Slip < 0.5 && y.Least > 940 && y.Lowest > 49700 && y.Calm, y + "; lowest " + y.Lowest.ToString("0") + " m; " + w.Crew);
                        double up = w.Up;
                        for (int i = 0; i < 20 / step; i++) w.Tick(Frame(step));
                        Check("  and the game's station keeping holds her up there, the throttle open", Kept(w) && Math.Abs(w.Up - up) < 8 && Math.Abs(Gap(w) - 1000) < 10 && log.Count == 1 && w.Calm, (w.Up - up).ToString("0.0") + " m in 20 s, " + (Gap(w) - 1000).ToString("0.0") + " m out; " + Lamps(w) + "; " + w.Crew + "; " + log.LastOrDefault());
                    }
                {
                    World w = Bound(Squall, 50, 9000, 8000, "held", 0, 0, 3).Trim();
                    Way y = Go(w, 150, 2, Play);
                    Check("  and 8 km up to one", y.There && Math.Abs(y.Off) < 5 && y.Slip < 0.5 && y.Lowest > 49700, y.ToString());
                    foreach (Kind kind in new[] { Squall, Boomerang })
                    {
                        w = Bound(kind, 50, 60000, 500, "held", 0, 0, 3).Trim();
                        y = Go(w, 400, 1, 16.0 / 30);
                        Check("  and " + kind.Name + " 60 km at 400 m/s, wings and all, at 16x", y.There && Math.Abs(y.Off) < 5 && y.Slip < 0.5 && y.Least > 940 && y.Lowest > 49500 && y.Calm, y + "; fastest " + y.Fastest.ToString("0") + ", lowest " + y.Lowest.ToString("0") + " m; " + w.Crew);
                    }
                    w = Bound(Squall, 50, 9000, 0, "held", 0, 0, 3).Trim();
                    y = Go(w, 150, 2, Play);
                    double from = w.Up;
                    for (int i = 0; i < 300; i++) w.Tick(Play);
                    Check("  with the throttle low, station keeping is turned on all the same, and she sinks: that is the pilot's to set", y.There && Kept(w) && w.Up < from - 20, (w.Up - from).ToString("0") + " m in 10 s");
                    w = Bound(Squall, 58, 9000, -8000, "held", 0, 0, 3).Trim();
                    y = Go(w, 150, 2, Play);
                    Check("  and 8 km down to one", y.There && Math.Abs(y.Off) < 5 && y.Slip < 0.5 && y.Least > 1900, y.ToString());
                }
            }
        Lifting(false); Real(false);
    }

    /// <summary>The game's station keeping is on, beside the target, and the console says so to its switch.</summary>
    private static bool Kept(World w) { return keeper != null && keeper.ActiveCommandName == "HoldStationAutoPilot" && ReferenceEquals(w.Ship.shipStationKeepingTarget, Goal) && w.Memory["chkStationKeeping"] == "True"; }

    private static string Lamps(World w) { ArriveShown s = Arrive.Shown(w.Nav, false, false); return s.Phase + ", " + (s.On ? "lit" : "dark"); }

    private static void Leaves(string what, Action<World> how, string says, bool thrustLeft = false)
    {
        World w = Bound(Squall, 5000, 50000, 0, "orbit", Circles(5000), 20);
        CrewSim.coPlayer = Aboard(w.Ship);
        string why = Arrive.Engage(w.Nav, Goal);
        if (why != null) throw new Exception(why);
        for (int i = 0; i < 150; i++) w.Tick(Play);
        log.Clear(); crewLog.Clear(); alarm.Clear(); extras[w.Ship].Jump = 0;
        how(w);
        for (int i = 0; i < 90; i++) w.Tick(Play);
        string said = string.Join(" / ", log);
        Check(what, Arrive.From(w.Nav) == null && said == "Approach is off: " + says.ToLowerInvariant() + "." && crewLog.SequenceEqual(log) && !w.Memory.ContainsKey(Arrive.OnKey) && (thrustLeft || w.Ship.objSS.vAccRCS.magnitude == 0f && w.Calm), said);
        CrewSim.coPlayer = null;
    }

    private static void ArriveLets()
    {
        Console.WriteLine("Approach lets go, and says so once");
        Leaves("ENGAGE pressed again", w => Arrive.Drop(Arrive.From(w.Nav), "SWITCHED OFF", true), "SWITCHED OFF");
        Leaves("a thrust key", w => w.Ship.Maneuver(0f, 0.3f, 0f, 0, 0.03f, Ship.EngineMode.RCS), "HAND ON THE CONTROLS", true);
        Leaves("station keeping", w => pilots.Add(w.Ship.strRegID), "AUTOPILOT HAS THE SHIP", true);
        Leaves("Flight Plan's RUN", w => { Flights.Keep(w.Nav, Plan.Read("0 90 0 1;1 10 0 1")); if (Start(w) != null) throw new Exception("no plan"); }, "FLIGHT PLAN RUNNING", true);
        Leaves("the console without power", w => Give(w.Nav, "IsOff", 1), "CONSOLE HAS NO POWER");
        Leaves("the module taken out", w => { fitted = false; Arrive.Look(); }, "MODULE REMOVED");
        Leaves("the module damaged", w => { Give(board, "IsDamaged", 1); Arrive.Look(); }, "MODULE DAMAGED");
        Leaves("the target gone", w => { Goal.bDestroyed = true; sky.dictShips.Remove("H-STN"); }, "TARGET LOST");
        Leaves("docking", w => w.Dock(w.Make("H-NEW", Myna, 5000.03, 0, Circles(5000), 20, 0.7)), "SHIP DOCKED");
        Leaves("a jump of hours", w => Arrive.Step(3600), "CANNOT FLY THROUGH A TIME SKIP");
        {
            World w = Bound(Squall, 5000, 50000, 0, "orbit", Circles(5000), 20);
            Arrive.Engage(w.Nav, Goal);
            for (int i = 0; i < 60; i++) w.Tick(Play);
            Ship old = Goal;
            sky.dictShips.Remove("H-STN");
            Ship again = w.Make("H-STN", Station, 5000, 0, 0, 0, 0.7 + 50000 / (w.Body.fRadiusKM * 1000 + 5e6));
            typeof(Ship).GetFields(Any).First(f => f.FieldType == typeof(ShipSitu) && f.Name.Contains("objSS")).SetValue(again, old.objSS);
            old.bDestroyed = true;
            for (int i = 0; i < 60; i++) w.Tick(Play);
            Check("a target the game makes anew, as it does when she is loaded in full, is still the target", Arrive.From(w.Nav) != null && ReferenceEquals(Arrive.From(w.Nav).Target, again) && log.Count == 0);
            GUIFFWD skip = Alive<GUIFFWD>();
            object[] a = { skip, "clear" };
            typeof(ArriveNoSkipPatch).GetMethod("Postfix", Any).Invoke(null, a);
            Check("the skip screen refuses every skip, and says why", ((string)a[1]).Contains("APPROACH IS ON (H-US)") && Field(typeof(GUIFFWD), "boCollision").GetValue(skip) != null);
            Check("Cruise will not engage over it", Cruise.Engage(w.Nav) == "APPROACH IS ON");
        }

        Console.WriteLine("Approach will not engage");
        {
            World w = Bound(Squall, 50, 9000, 0, "held", 0, 0, 3).Trim();
            Check("with nothing under the crosshair, on itself, or on what is docked to it", Arrive.Engage(w.Nav, null) == "NO SHIP OR STATION UNDER THE CROSSHAIR" && !Arrive.Reachable(w.Ship, w.Ship));
            Cruise.Engage(w.Nav);
            Check("while Cruise is on", Arrive.Engage(w.Nav, Goal) == "CRUISE IS ON");
            Cruise.Drop(w.On, "SWITCHED OFF", true);
            pilots.Add(w.Ship.strRegID);
            Check("with an autopilot on", Arrive.Engage(w.Nav, Goal) == "AUTOPILOT IS ON");
            pilots.Clear();
            w.Ship.objSS.bBOLocked = true;
            Check("held by a station", Arrive.Engage(w.Nav, Goal) == "SHIP HELD: UNDOCK FIRST");
            w.Ship.objSS.bBOLocked = false;
            extras[w.Ship].Mass *= 200;
            Check("too heavy to stand still there", Arrive.Engage(w.Nav, Goal) == "NOT THRUST ENOUGH TO STAND STILL THERE");
            extras[w.Ship].Mass /= 200;
            Check("  and does once there is nothing in the way", Arrive.Engage(w.Nav, Goal) == null && Arrive.Engage(w.Nav, Goal) == "ANOTHER APPROACH IS ON");
        }

        Console.WriteLine("Approach saved and loaded while engaged");
        {
            World w = Bound(Squall, 5000, 50000, 0, "orbit", Circles(5000), 20);
            extras[w.Ship].Gas = 1e5;
            Arrive.Keep(w.Nav, new ArriveSet { Speed = 250, StopKm = 3.4 });
            Arrive.Engage(w.Nav, Goal);
            for (int i = 0; i < 900; i++) w.Tick(Play);
            Arrive.Saving(w.Nav, false);
            string kept = w.Memory[Arrive.OnKey];
            Arrive.Saving(w.Nav, true);
            bool gone = !w.Memory.ContainsKey(Arrive.OnKey);
            Clear();
            w.Memory[Arrive.OnKey] = kept;
            w.Ship.aNavs.Add(w.Nav);
            CrewSim.coPlayer = Aboard(w.Ship);
            w.Move(Play);
            Arrive.Look();
            CrewSim.coPlayer = null;
            Check("where it is going goes into the save alone, and it is on again after the load", gone && kept == "H-STN" && Arrive.From(w.Nav) != null && !w.Memory.ContainsKey(Arrive.OnKey));
            double t = 0;
            for (; t < 2000 && Arrive.From(w.Nav) != null; t += Play) w.Tick(Play);
            Check("  and gets there, by what was set", Math.Abs(Gap(w) - 3400) < 3 && Slip(w) < 0.3, Gap(w).ToString("0") + " m after " + t.ToString("0") + " s");
        }
    }

    private static void Clear() { ((List<Arriving>)typeof(Arrive).GetField("All", Any).GetValue(null)).Clear(); }

    private static void ArriveBoard()
    {
        Console.WriteLine("The Approach module as a thing");
        int sold, cruise;
        string was = Of("NavModCruise");
        CruiseChip.Make(out cruise);
        string why = ArriveChip.Make(out sold);
        Check("it is made", why == null, why ?? "");
        Check("sold wherever Cruise is, and Cruise as before", sold == cruise && sold > 10 && Of("NavModCruise") == was, sold + " kiosks");
        JsonCOOverlay c = DataHandler.dictCOOverlays[ArriveChip.Item], d = DataHandler.dictCOOverlays[ArriveChip.Item + "Dmg"];
        Check("worn out it becomes its own damaged form, and mended its own whole one", new[] { c, d }.All(o => o.GetModeSwitch("ItmNavModMobo") == ArriveChip.Item && o.GetModeSwitch("ItmNavModMoboDmg") == ArriveChip.Item + "Dmg"));
        int other;
        ApproachChip.Make(out other);
        Check("it and Approach View are two things, with a panel each", DataHandler.dictGUIPropMaps[ArriveChip.Panel]["strGUIPrefab"] == "NavModApproach" && DataHandler.dictGUIPropMaps[ApproachChip.Panel]["strGUIPrefab"] == "NavModApproachView" && DataHandler.dictCOOverlays[ApproachChip.Item].strNameShort == "Approach View" && c.strNameShort == "Approach");
        Check("not Polaris's; 440 whole and 90 damaged", new[] { c, d }.All(o => DataHandler.dictLoot[o.strCondLoot].aCOs[0] == "-IsPolaris=1.0x1.0") && DataHandler.dictLoot[c.strCondLoot].aCOs[1] == "StatBasePrice=1.0x440" && DataHandler.dictLoot[d.strCondLoot].aCOs[1] == "StatBasePrice=1.0x90");
        foreach (string f in new[] { c.strImg, c.strImgNorm, d.strImg, d.strImgNorm })
        {
            byte[] png = Equipment.OurPicture(f + ".png") ? Equipment.Art(f.Substring(AirDataChip.Folder.Length) + ".png") : null;
            Check(f + ".png is built in, 16 by 16", png != null && png.Length > 24 && png[1] == 'P' && png[19] == 16 && png[23] == 16);
        }
    }
}
