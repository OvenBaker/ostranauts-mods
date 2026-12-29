// Flight Plan: a nav console module that flies a short list of steps the pilot has written: turn so many degrees, fire
// the thrusters for so many seconds, wait, light the torch for so many seconds. It is a timer with a hand on the
// controls, not an autopilot: it never looks at where the ship is going, and never puts anything right.
//
//  - Torch/PlanModel.cs: the steps, the runner that turns them into thrust tick by tick, and the look ahead. No game code.
//  - Torch/Game/Flights.cs: plans being flown: when they start and stop, and each tick of ordinary play.
//  - Torch/Game/Skips.cs: the same through a super fast-forward, which the game takes in one step of hours.
//  - Torch/Game/Chip.cs: the module as a thing: its definition, its price, who sells it.
//  - Torch/Game/PlanPanel.cs: its panel on the nav console.
//  - Torch/Game/MapPath.cs: the plan on the nav map, and the words in its corner.
//  - Torch/Game/MapThen.cs: the whole map as it will be at the time slider's time, on every nav console.
//
// And Cruise, a second module for flying in air: it holds the altitude and airspeed the ship has when it is engaged, by thrust
// and by the lie of her nose.
//
//  - Torch/CruiseModel.cs: its sums: the thrust that holds the ship, the keys, the panel's layout. No game code.
//  - Torch/CruiseTrim.cs: the angle of the nose at which level flight takes the least thrust, and the turn to it. No game code.
//  - Torch/Game/Cruise.cs: engaging, letting go, and each tick.
//  - Torch/Game/AirAhead.cs: the air's push in the step to come, asked of Ad Aspera while its RealLift is on, and its push at another angle.
//  - Torch/Game/CruiseChip.cs, CruisePanel.cs: the module as a thing, with its pictures (res/), and its panel.
//
// Requires Torchship, whose firing rates the torch steps set (Torchship.TorchLever), and so Ad Aspera, whose orbit work
// a plan flown through a skip steps through (AdAspera.OrbitFrame).
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace FlightPlan
{
    [BepInPlugin(Guid, "Flight Plan", Version)]
    [BepInDependency("com.badmojo.ostranauts.torchship", "0.10.1")]
    [BepInDependency("com.badmojo.ostranauts.adaspera", "0.14.1")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.flightplan";
        public const string Version = "0.4.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Shops;

        private void Awake()
        {
            Log = Logger;
            Shops = Config.Bind("General", "Shops", true, "Kiosks that sell the Course Plot module may also have the Flight Plan module. Off = nobody sells it; modules already bought keep working. Read when the game starts.");
            // Test builds from before these two ways in may have the right version and not the classes.
            try { Ways(); }
            catch (Exception e) { Log.LogError("Flight Plan is off: it needs a newer build of Torchship and Ad Aspera Per Ostra. " + e.Message); return; }
            new Harmony(Guid).PatchAll();
            Log.LogInfo("Flight Plan " + Version + " loaded.");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Ways()
        {
            List<TorchRate> rates = new List<TorchRate>();
            foreach (KeyValuePair<string, double> r in Torchship.TorchLever.Rates()) rates.Add(new TorchRate(r.Key, r.Value));
            if (rates.Count > 0) Plan.TorchRates = rates.ToArray();
            AdAspera.OrbitFrame.Close();
        }
    }

    internal static class Report
    {
        private static readonly HashSet<string> Seen = new HashSet<string>();

        internal static void Once(string what, Exception e)
        {
            if (!Seen.Add(what)) return;
            if (Plugin.Log != null) Plugin.Log.LogError(what + " (reported once): " + e);
            else Console.WriteLine(what + " (reported once): " + e);
        }
    }
}
