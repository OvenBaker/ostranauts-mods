// Plans being flown: starting, stopping, and each tick of ordinary play.
//
// The plan flies just before the game moves the solar system (StarSystem.Update), once for each move and for exactly
// the time of that move, so it does not matter whether the nav console is open, what the frame rate is or how fast
// time is running. It gives its orders through the game's own Ship.Maneuver and the reactor's own lever, so gas, fuel,
// wear, noise and other mods' changes to thrust are all as if the pilot had done it.
//
// The nav console calls Ship.Maneuver itself every frame it is open, with nothing pressed most of the time, which
// would stop the plan's burn. While a plan runs those idle calls are dropped. A call with something pressed, from the
// pilot or from another autopilot, stops the plan and goes through.
using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using SolarSystem;
using UnityEngine;

namespace FlightPlan
{
    internal sealed class Flight
    {
        internal Ship Ship;
        internal CondOwner Nav;         // the console whose module is flying
        internal Runner Run;

        /// <summary>Gives the orders for the stretch of dt seconds about to be flown.</summary>
        internal void Fly(double dt, Action beforeLever)
        {
            ShipSitu at = Ship.objSS;
            Order o = Run.Tick(dt, at.fRot, at.fW);
            if (o.SetSpin) at.fW = (float)o.Spin;
            if (!double.IsNaN(o.Lever))
            {
                if (beforeLever != null) beforeLever();
                SetLever(o.Lever);
            }
            at.vAccRCS = Vector2.zero;
            at.fA = 0f;
            Flights.Ours = true;
            try { Ship.Maneuver((float)o.X, (float)o.Y, (float)o.R, 0, (float)dt); }
            finally { Flights.Ours = false; }
        }

        internal double Lever()
        {
            return Torchship.TorchLever.Get(Ship);
        }

        internal void SetLever(double v) { Torchship.TorchLever.Set(Ship, v); }

        /// <summary>Why the plan must stop now, or null. The lever at 0 during a torch step is a safety or the pilot shutting it down: the step runs out its time.</summary>
        internal string Trouble()
        {
            ShipSitu at = Ship.objSS;
            if (Flights.Held(Ship)) return "STOPPED: SHIP HELD";
            if (at.HasNavData()) return "STOPPED: AUTOPILOT";
            double lever = Lever();
            if (lever > 0.01 && !(Run.Lit && Run.Now != null && Math.Abs(lever - Run.Now.Rate) < 0.01)) return "STOPPED: TORCH LEVER MOVED";
            return null;
        }
    }

    internal static class Flights
    {
        internal const string PlanKey = "fpPlan", RunKey = "fpRun", SayKey = "fpSay";
        /// <summary>A step of the solar system longer than this is a skip, not play: at 16x a frame would have to last two seconds.</summary>
        internal const double SkipFrom = 30.0;

        internal static bool Ours;
        private static readonly List<Flight> All = new List<Flight>();
        private static StarSystem system;
        private static float nextLook;

        internal static Flight On(Ship ship)
        {
            for (int i = 0; i < All.Count; i++) if (ReferenceEquals(All[i].Ship, ship)) return All[i];
            return null;
        }

        internal static Flight From(CondOwner nav)
        {
            for (int i = 0; i < All.Count; i++) if (ReferenceEquals(All[i].Nav, nav)) return All[i];
            return null;
        }

        internal static bool Any { get { return All.Count > 0; } }

        // ------------------------------------------------------------- the console's memory

        internal static Dictionary<string, string> Memory(CondOwner nav)
        {
            Dictionary<string, string> map;
            return nav != null && nav.mapGUIPropMaps != null && nav.mapGUIPropMaps.TryGetValue("Panel A", out map) ? map : null;
        }

        private static string Recall(CondOwner nav, string key)
        {
            Dictionary<string, string> map = Memory(nav);
            string v;
            return map != null && map.TryGetValue(key, out v) ? v : null;
        }

        internal static List<Step> PlanOf(CondOwner nav) { return Plan.Read(Recall(nav, PlanKey)); }
        internal static string Said(CondOwner nav) { return Recall(nav, SayKey) ?? ""; }

        internal static void Keep(CondOwner nav, List<Step> steps)
        {
            Dictionary<string, string> map = Memory(nav);
            if (map != null) { map[PlanKey] = Plan.Write(steps); map.Remove(SayKey); }
        }

        /// <summary>The game is about to save this console: put down how far its plan has got.</summary>
        internal static void Saving(CondOwner nav)
        {
            if (All.Count == 0) return;
            Flight f = From(nav);
            Dictionary<string, string> map = f == null ? null : Memory(nav);
            if (map != null) map[RunKey] = f.Run.Write();
        }

        // ------------------------------------------------------------- starting and stopping

        /// <summary>Held to a station, a body or an orbit of its own: it will not move whatever it fires. A coasting ship's own orbit does not count.</summary>
        internal static bool Held(Ship ship)
        {
            if (Fixed(ship.objSS)) return true;
            DockGroup g = ship.DockGroup;
            if (g == null) return false;
            if (Fixed(g.Anchor)) return true;
            foreach (DockGroupMember m in g.DockedShips) if (m != null && (m.IsMooringTarget || (m.Ship != null && Fixed(m.Ship.objSS)))) return true;
            return false;
        }

        private static bool Fixed(ShipSitu s) { return s != null && (s.bIsBO || s.bBOLocked); }

        /// <summary>Starts the plan on a console. Null if it is running, else why not, in the panel's words.</summary>
        internal static string Start(CondOwner nav)
        {
            Ship ship = nav == null ? null : nav.ship;
            if (ship == null || ship.objSS == null) return "NO SHIP";
            List<Step> steps = PlanOf(nav);
            if (steps.Count == 0) return "NO STEPS";
            if (On(ship) != null) return "ANOTHER PLAN IS RUNNING";
            if (Held(ship)) return "SHIP HELD: UNDOCK FIRST";
            if (ship.objSS.HasNavData() || AIShipManager.GetAIShipByRegID(ship.strRegID) != null) return "AUTOPILOT IS ON";
            Flight f = new Flight { Ship = ship, Nav = nav, Run = new Runner(steps) };
            if (f.Lever() > 0.01) return "TORCH IS LIT";
            if (ship.Reactor == null) foreach (Step s in steps) if (s.Kind == StepKind.Torch) return "NO TORCH ABOARD";
            Begin(f);
            Dictionary<string, string> map = Memory(nav);
            if (map != null) map.Remove(SayKey);
            return null;
        }

        private static void Begin(Flight f)
        {
            All.Add(f);         // first, so the ship cannot be put back on rails
            if (f.Ship.objSS.bOrbitLocked) f.Ship.UnlockFromOrbit();
        }

        /// <summary>Stops a plan. The thrusters stop, and the torch if this plan lit it.</summary>
        internal static void Stop(Flight f, string why, bool pilotHasTorch = false)
        {
            if (!All.Remove(f)) return;
            Dictionary<string, string> map = Memory(f.Nav);
            if (map != null) { map.Remove(RunKey); map[SayKey] = why; }
            if (f.Run.Lit && !pilotHasTorch) f.SetLever(0.0);
            f.Run.Lit = false;
            Ours = true;
            try { f.Ship.Maneuver(0f, 0f, 0f, 0, 0.01f); }
            finally { Ours = false; }
            f.Ship.LogAdd("Flight plan: " + why.ToLowerInvariant() + ".", StarSystem.fEpoch, true);
        }

        // ------------------------------------------------------------- each tick

        /// <summary>Before the game moves the solar system on by dt.</summary>
        internal static void Before(StarSystem sys, double dt)
        {
            Skips.Clear();
            if (!ReferenceEquals(sys, system)) { system = sys; All.Clear(); nextLook = 0f; }        // another save
            if (!(dt > 0.0)) return;
            if (Time.unscaledTime >= nextLook || dt >= SkipFrom) { nextLook = Time.unscaledTime + 1f; Look(); }
            Step(sys, dt);
        }

        /// <summary>Every plan flies its next dt.</summary>
        internal static void Step(StarSystem sys, double dt)
        {
            for (int i = All.Count - 1; i >= 0; i--)
            {
                Flight f = All[i];
                // Finished during the last tick: not stopped until now, so the game has had that tick's thrust.
                if (f.Run.Done) { Stop(f, f.Run.Fault ?? "PLAN COMPLETE"); continue; }
                string why = f.Trouble();
                if (why != null) { Stop(f, why, f.Lever() > 0.01 && why.IndexOf("LEVER", StringComparison.Ordinal) > 0); continue; }
                if (f.Ship.objSS.bOrbitLocked) f.Ship.UnlockFromOrbit();
                if (dt >= SkipFrom) Skips.Fly(sys, f, dt);
                else f.Fly(dt, null);
            }
        }

        /// <summary>Once a second: plans whose module or console has gone are stopped, and plans a loaded save was flying are taken up again.</summary>
        private static void Look()
        {
            for (int i = All.Count - 1; i >= 0; i--)
            {
                Flight f = All[i];
                if (f.Ship == null || f.Ship.bDestroyed || f.Ship.objSS == null || f.Nav == null || f.Nav.bDestroyed) All.RemoveAt(i);
                else if (!ReferenceEquals(f.Nav.ship, f.Ship) || !Chip.In(f.Nav)) Stop(f, "STOPPED: MODULE LOST");
            }
            if (CrewSim.coPlayer == null || CrewSim.coPlayer.ship == null) return;
            Resume(CrewSim.coPlayer.ship);
            foreach (Ship s in CrewSim.coPlayer.ship.GetAllDockedShips()) Resume(s);
        }

        private static void Resume(Ship ship)
        {
            if (ship == null || ship.objSS == null || ship.aNavs == null || On(ship) != null) return;
            foreach (CondOwner nav in ship.aNavs)
            {
                string at = Recall(nav, RunKey);
                if (string.IsNullOrEmpty(at)) continue;
                Runner run = Runner.Read(PlanOf(nav), at);
                Memory(nav).Remove(RunKey);
                if (run == null || !Chip.In(nav)) continue;
                Begin(new Flight { Ship = ship, Nav = nav, Run = run });
                return;
            }
        }

        /// <summary>Something calls for thrust on a ship. False to drop the call.</summary>
        internal static bool Asked(Ship ship, float x, float y, float r)
        {
            if (Ours || All.Count == 0) return true;
            Flight f = On(ship);
            if (f == null) return true;
            if (Math.Abs(x) + Math.Abs(y) + Math.Abs(r) <= 1E-05f) return false;
            Stop(f, "STOPPED: HAND ON THE CONTROLS");
            return true;
        }
    }

    [HarmonyPatch(typeof(StarSystem), "Update", new Type[] { typeof(double) })]
    internal static class TickPatch
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(StarSystem __instance, double fTimeDelta)
        {
            try { Flights.Before(__instance, fTimeDelta); }
            catch (Exception e) { Report.Once("Flying a plan failed", e); }
        }
    }

    [HarmonyPatch(typeof(Ship), "Maneuver")]
    internal static class HandsPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Ship __instance, float fX, float fY, float fR)
        {
            try { return Flights.Asked(__instance, fX, fY, fR); }
            catch (Exception e) { Report.Once("Watching the controls failed", e); return true; }
        }
    }

    // The game puts a coasting ship on rails, where thrust does nothing, whenever it is not thrusting: during a wait, or
    // for the length of a skip. Not a ship with a plan running.
    [HarmonyPatch(typeof(Ship), "CanFollowOrbit")]
    internal static class NoRailsPatch
    {
        private static void Postfix(Ship __instance, ref bool __result) { if (__result && Flights.Any && Flights.On(__instance) != null) __result = false; }
    }

    [HarmonyPatch(typeof(DockGroup), "CanFollowOrbit")]
    internal static class NoGroupRailsPatch
    {
        private static void Postfix(DockGroup __instance, ref bool __result)
        {
            if (!__result || !Flights.Any) return;
            foreach (DockGroupMember m in __instance.DockedShips) if (m != null && Flights.On(m.Ship) != null) { __result = false; return; }
        }
    }

    [HarmonyPatch(typeof(Ship), "LockToOrbit")]
    internal static class NoLockPatch
    {
        private static bool Prefix(Ship __instance, ref BodyOrbit __result)
        {
            if (!Flights.Any || Flights.On(__instance) == null) return true;
            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(CondOwner), "GetJSONSave")]
    internal static class SavePatch
    {
        private static void Prefix(CondOwner __instance)
        {
            try { Flights.Saving(__instance); }
            catch (Exception e) { Report.Once("Saving a running plan failed", e); }
        }
    }
}
