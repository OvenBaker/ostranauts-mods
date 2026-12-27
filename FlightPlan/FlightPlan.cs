// Flight Plan: a nav console module that flies a short list of steps the pilot has written: turn so many degrees, fire
// the thrusters for so many seconds, wait, light the torch for so many seconds. It is a timer with a hand on the
// controls, not an autopilot: it never looks at where the ship is going, and never puts anything right.
//
//  - Torch/PlanModel.cs: the steps, the runner that turns them into thrust tick by tick, and the look ahead. No game code.
//  - Torch/Game/Flights.cs: plans being flown: when they start and stop, and each tick of ordinary play.
//  - Torch/Game/Skips.cs: the same through a super fast-forward, which the game takes in one step of hours.
//  - Torch/Game/Chip.cs: the module as a thing: its definition, its price, who sells it.
//  - Torch/Game/PlanPanel.cs: its panel on the nav console.
//
// And a second module, Air Data, which only reads: height, climb, speed through the air, and the air outside.
//
//  - Torch/AirModel.cs: its sums. No game code.
//  - Torch/Game/AirData.cs, AirChip.cs, AirPanel.cs: what it reads from the game, the module as a thing, its panel. Pictures in res/.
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
        public const string Version = "0.1.2";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Shops;

        private void Awake()
        {
            Log = Logger;
            Shops = Config.Bind("General", "Shops", true, "Kiosks that sell the Course Plot module may also have the Flight Plan and Air Data modules. Off = nobody sells them; modules already bought keep working. Read when the game starts.");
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
