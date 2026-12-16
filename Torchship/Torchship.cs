using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// Torchship: a fusion drive for Ostranauts that runs at fixed firing rates and reads its performance
    /// from the parts fitted. Fuel has weight. The reactor panel and nav console get a rate lever and
    /// isolation switches, and the reactor gains an engineering screen.
    ///
    /// It began inside Ad Aspera Per Ostra (0.12 to 0.18) and was made its own mod on 16 December 2026.
    /// It needs nothing from Ad Aspera and neither needs the other.
    /// </summary>
    [BepInPlugin(Guid, Title, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.torchship";
        public const string Title = "Torchship";
        public const string Version = "0.1.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> TraceTorch, NewTorch, TorchPanelOn, TorchLiner, TorchRates, TorchNoWake;
        internal static ConfigEntry<float> TorchIdle, TorchThrust, TorchTopG, TubeGlow;

        private readonly List<ConfigEntryBase> entries = new List<ConfigEntryBase>();
        private bool live;

        private ConfigEntry<float> Num(string section, string key, float value, float min, float max, string description)
        {
            ConfigEntry<float> entry = Config.Bind(section, key, value,
                new ConfigDescription(description, new AcceptableValueRange<float>(min, max)));
            entries.Add(entry);
            return entry;
        }

        private ConfigEntry<bool> Flag(string section, string key, bool value, string description)
        {
            ConfigEntry<bool> entry = Config.Bind(section, key, value, description);
            entries.Add(entry);
            return entry;
        }

        private void Awake()
        {
            Log = Logger;
            bool first = !File.Exists(Config.ConfigFilePath);

            TorchPanelOn = Flag("Torch", "EngineeringScreen", true,
                "The reactor panel has a second screen, reached by the tab on its right, showing what the drive is doing.");
            NewTorch = Flag("Torch", "Enabled", true,
                "Torchship is on. Your own ships fly on its fusion drive: fuel has weight, thrust and economy come from the feeders, laser heads and cooling pumps fitted, and a burn costs what the rocket equation says, by hand or on a plotted course. Other ships are not affected. Each save chooses for itself (console: torchship true, or torchship false); off here = no save uses it and the game's own drive runs. Change it docked with no course plotted; takes effect at the next start.");
            TorchNoWake = Flag("Torch", "NoWakeLock", true,
                "The game's no-wake rule: within about 300 km of any station the torch is switched off and cannot be switched on. Off = the NO WAKE ZONE lamp still lights, but the torch stays yours to fire. The stock rule has no override, and where two stations' zones overlap over a planet a ship without rotors can be left with nothing that will hold it up.");
            TorchRates = Flag("Torch", "FixedRates", true,
                "The new drive runs at four fixed rates (STANDBY, QUARTER, HALF, FULL) and reads its performance from the parts fitted: design R19. Off = the continuous drive of earlier builds. Change it docked with no course plotted; takes effect at the next start.");
            TorchThrust = Num("Torch", "ThrustPerFeederMN", 1.4f, 0.2f, 4f,
                "Thrust at rated output for each working pellet feeder with a laser to match, in meganewtons. Fuel flow rises with it, so it changes how hard a ship can burn, not how far its tanks take it. 1.4 gives a two-feeder ship about 3 g fully fuelled. The game's own drive is about 1.85. ");
            TorchLiner = Flag("Torch", "LinerWear", true,
                "Burning wears the reactor's liner: about 0.8% of a liner an hour at rated output, and faster when extra lasers drive each pellet harder. It goes onto the game's own wall figure, so the game's warning lamps, its damage past half and its liner replacement at a station all apply.");
            TorchTopG = Num("Torch", "ThrottleTopG", 6f, 1f, 20f,
                "The acceleration, in g, that full throttle asks for with the torch safety off. The throttle and the course plot's limiter set the g you want; the drive gives that, or all it has at the ship's present mass if that is less. ");
            TubeGlow = Num("Torch", "TubeGlow", 1f, 0f, 2f,
                "How strongly the engineering screen's tube glows. 1 is as built, 0 is bare line work, 2 is the most.");
            TorchIdle = Num("Torch", "IdleHe3PerDay", 4.8f, 0f, 500f,
                "Helium-3 a running reactor uses per day just to keep its cycle turning, in kg, with heavy water in the usual proportion. 4.8 is what the game's own reactor uses at idle. ");
            TraceTorch = Flag("Torch", "Trace", true,
                "Record what the game's own fusion drive does (controls, fuel, thrust and courses, with what changed each) to BepInEx/Torchship-trace.log. It changes nothing in the game. For working on the drive; turn off when not needed. Takes effect at the next start.");

            if (first) Inherit();

            // An Ad Aspera from before the drive was split off carries the same drive. Two of them on one
            // ship would each bill the fuel, so this one stands down and says so.
            if (AccessTools.TypeByName("AdAspera.Torch.TorchDrive") != null)
            {
                Log.LogWarning(Title + " " + Version + " is standing down: the installed Ad Aspera Per Ostra still has this drive built in. Update Ad Aspera to 0.19.0 or later.");
                return;
            }

            Harmony harmony = new Harmony(Guid);
            TorchDrive.Install(harmony);
            TorchTrace.Install(harmony);
            TorchPanel.Install(harmony);
            TorchControls.Install(harmony);
            TorchSwitch.Install(harmony);
            try { harmony.CreateClassProcessor(typeof(RefuelMatch)).Patch(); }
            catch (Exception e) { Log.LogError("Part unavailable (RefuelMatch): the game has changed under it. " + e.Message); }
            live = true;
            Log.LogInfo(Title + " " + Version + " loaded.");
        }

        /// <summary>
        /// First run only: take over the settings this drive had while it lived in Ad Aspera, so a player
        /// who had tuned it there keeps what they chose.
        /// </summary>
        private void Inherit()
        {
            try
            {
                string old = Path.Combine(Paths.ConfigPath, "com.badmojo.ostranauts.adaspera.cfg");
                if (!File.Exists(old)) return;
                Dictionary<string, string> had = new Dictionary<string, string>();
                bool inTorch = false;
                foreach (string raw in File.ReadAllLines(old))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    if (line[0] == '[') { inTorch = line == "[Torch]"; continue; }
                    int eq = line.IndexOf('=');
                    if (!inTorch || eq <= 0) continue;
                    had[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
                int taken = 0;
                foreach (ConfigEntryBase entry in entries)
                {
                    string key = entry.Definition.Key == "Enabled" ? "NewDrive" : entry.Definition.Key, value;
                    if (!had.TryGetValue(key, out value)) continue;
                    entry.SetSerializedValue(value);
                    taken++;
                }
                if (taken > 0) Log.LogInfo("Took over " + taken + " drive settings from Ad Aspera's file.");
            }
            catch (Exception e) { Log.LogWarning("Ad Aspera's drive settings could not be read; defaults are used. " + e.Message); }
        }

        private void Update()
        {
            if (!live) return;
            try { TorchDrive.Sweep(); } catch (Exception e) { Report.Once("Torch thrust hold failed", e); }
            try { TorchSwitch.Tick(); } catch (Exception e) { Report.Once("New game drive choice failed", e); }
        }
    }

    internal static class Report
    {
        private static readonly HashSet<string> Seen = new HashSet<string>();

        internal static void Once(string what, Exception e)
        {
            if (!Seen.Add(what)) return;
            Plugin.Log.LogError(what + " (reported once): " + e);
        }
    }

    /// <summary>On the refuel screen's heavy water row: how much heavy water the helium you will leave with can use.</summary>
    [HarmonyPatch(typeof(GUIStationRefuel), "UpdateFields")]
    internal static class RefuelMatch
    {
        private static void Postfix(GUIStationRefuel __instance)
        {
            try
            {
                if (!TorchSwitch.On) return;
                Traverse t = Traverse.Create(__instance);
                GUIStationRow he = t.Field("rowFuelHe3").GetValue<GUIStationRow>();
                GUIStationRow d = t.Field("rowFuelH2").GetValue<GUIStationRow>();
                if (he == null || d == null) return;
                double match = Math.Max(0.0, he.fOnBoard + he.fPurchased) * TorchConfig.Default.D2OPerHe3;
                string label = DataHandler.GetString("GUI_REFUEL_SERVICE_D2O") + " (match " + match.ToString("N0") + ")";
                Traverse.Create(d).Field("txtService").Property("text").SetValue(label);
            }
            catch (Exception e) { Report.Once("Fuel match label failed", e); }
        }
    }
}
