using System;
using System.Collections.Generic;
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
    /// It also sets the price of fusion fuel, what helium a wreck still holds, and what a kiosk pays for
    /// fuel sold back. Its new equipment (stage A) adds four sizes of gas tank, designations, marking for station
    /// fill and regional kiosk prices, gas fittings (couplers, priority couplers, the splitter, the switching
    /// connector, the pressure valve, the vent target, the suit-bottle refiller) and the L-pump, and refits of stock
    /// ships fitted with them, built at load from the player's own templates. Stage B adds wall coolers, hull radiators
    /// joined to them through the walls, the radiator pump and the ammonia evaporator, and (0.12.0) the peroxide
    /// generator with its tank and recovery condenser, (0.13.0) the peroxide intake for jets,
    /// and (0.15.0) the electrojets, the stock Chimera among them. The two-panel nav console (0.9.0)
    /// and the tandem one, with two seats (0.10.0), are made the same way, from the stock console. The Air Data module
    /// (0.23.0, until then in Flight Plan) is a nav console module that shows the air the scoop works in; Approach
    /// View (0.27.0) one that draws the way to the target; Flight Plan and Cruise (0.29.0, until then a mod of their own) fly,
    /// and Approach (0.29.0) flies to a stop beside another ship.
    ///
    /// It needs Ad Aspera Per Ostra (the author, 22 Dec 2026: "AdAspera is a dependency"): its tanks' weights are set
    /// beside those Ad Aspera gives the stock gas vessels, and its wall coolers and hull radiators (stage B) are run by
    /// Ad Aspera's cooler, through the way in that 0.13.0 added (AdAspera.Radiators).
    /// </summary>
    [BepInPlugin(Guid, Title, Version)]
    [BepInDependency("com.badmojo.ostranauts.adaspera", "0.15.0")]
    [BepInDependency(Seats.AbleSpacer, BepInDependency.DependencyFlags.SoftDependency)]     // loads first, so its watch can be found (Seats)
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.torchship";
        public const string Title = "Torchship";
        public const string Version = "0.29.0";

        internal const string NavModules = "Torchship.NavMods";       // the namespace of the nav modules that were Flight Plan's

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> TraceTorch, NewTorch, TorchPanelOn, TorchLiner, TorchRates, TorchNoWake;
        internal static ConfigEntry<float> TorchIdle, TorchThrust, TorchTopG, TubeGlow;
        internal static ConfigEntry<string> LimiterList;
        internal static ConfigEntry<bool> FuelPrices, WreckHelium, TwoPanel, Tandem, Wide, BerthLimits;
        internal static ConfigEntry<int> WideSize;
        internal static ConfigEntry<float> PriceHe3, PriceHeavyWater, PricePeroxide, PriceDeuterium, SealedOdds, VentedMost, SealedLeast, FuelBuyback;
        internal static ConfigEntry<bool> PilotEntry, PilotAvoid;
        internal static ConfigEntry<float> PilotEntryKm, PilotEntryRealKm, PilotMargin, PilotSunAU;
        internal static ConfigEntry<string> PricesO2, PricesN2, PricesNH3, PricesPeroxide, PricesHe3, PricesHeavyWater;

        private bool live;

        private ConfigEntry<float> Num(string section, string key, float value, float min, float max, string description)
        {
            ConfigEntry<float> entry = Config.Bind(section, key, value,
                new ConfigDescription(description, new AcceptableValueRange<float>(min, max)));
            return entry;
        }

        private ConfigEntry<bool> Flag(string section, string key, bool value, string description)
        {
            ConfigEntry<bool> entry = Config.Bind(section, key, value, description);
            return entry;
        }

        private void Awake()
        {
            Log = Logger;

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
                "Burning wears the reactor's liner: about 0.7% of a liner an hour at rated output, and faster when extra lasers drive each pellet harder. It goes onto the game's own wall figure, so the game's warning lamps, its damage past half and its liner replacement at a station all apply.");
            LimiterList = Config.Bind("Torch", "LimiterPositions", LimiterScale.DefaultText,
                "The marks engraved on the course limiter's scale, in g, lowest first: 2 to 10 values, each from 0.1 to 20. The nav console's limiter is a lever that moves smoothly from the lowest mark at the bottom to the highest at the top, the marks evenly spaced; between two marks the limit runs straight from one to the next. A course is plotted to stay within the limit the lever stands at (the torch safety still holds it to 2 g). The highest mark is also the most the plant is ever asked for by hand with the safety off. Anything that cannot be read gives the standard list.");
            TorchTopG = Num("Torch", "ThrottleTopG", 6f, 1f, 20f,
                "Kept for the continuous drive (FixedRates off), whose throttle and course limiter run from nothing to this many g. On the fixed-rate drive it is read only to carry a limit set before 0.1.6 over to the limiter: the old setting times this, kept to the limiter's scale. ");
            TubeGlow = Num("Torch", "TubeGlow", 1f, 0f, 2f,
                "How strongly the engineering screen's tube glows. 1 is as built, 0 is bare line work, 2 is the most.");
            TorchIdle = Num("Torch", "IdleHe3PerDay", 4.8f, 0f, 500f,
                "Helium-3 a running reactor uses per day just to keep its cycle turning, in kg, with heavy water in the usual proportion. 4.8 is what the game's own reactor uses at idle. ");
            TraceTorch = Flag("Torch", "Trace", true,
                "Record what the game's own fusion drive does (controls, fuel, thrust and courses, with what changed each) to BepInEx/Torchship-trace.log. It changes nothing in the game. For working on the drive; turn off when not needed. Takes effect at the next start.");

            FuelPrices = Flag("Economy", "FuelPrices", true,
                "Use the prices below for helium-3 and heavy water. Off = the game's own prices (7.73 and 2.43 per kg).");
            PriceHe3 = Num("Economy", "PriceHe3", 10.0f, 0.1f, 100f,
                "Price of helium-3 fuel per kg, at the refuel kiosk and in what a tank's contents are worth.");
            PriceHeavyWater = Num("Economy", "PriceHeavyWater", 0.55f, 0.01f, 100f,
                "Price of heavy water per kg. The game prices it as hydrogen, so this also sets the hydrogen price.");
            PricePeroxide = Num("Economy", "PricePeroxide", (float)PeroxideModel.Price, 0.01f, 100f,
                "Price of 90% peroxide per kg at the refuel kiosk, before the region's factor (PricesPeroxide). Below about 1.76 the oxygen and water a recovery condenser gets back are worth more than the peroxide (about 2.08 where the Ship's Water mod sells water at its standard price).");
            PriceDeuterium = Num("Economy", "PriceDeuterium", (float)Deuterium.Price, 0.01f, 100f,
                "Price of liquid deuterium per kg at the refuel kiosk, before the region's factor (PricesHeavyWater, the same as heavy water's). For a ring reactor.");
            FuelBuyback = Num("Economy", "FuelBuyback", 0.8f, 0f, 1f,
                "A station's refuel kiosk buys helium-3 and heavy water back out of your tanks at this share of its selling price. Drag the row's slider below what you have aboard to sell. 0 = stations do not buy fuel back.");
            WreckHelium = Flag("Economy", "WreckHelium", false,
                "Helium-3 boils off aboard a wreck. Most tanks found on one are nearly empty; a few stayed sealed and hold half or more. Off = the game's rule: any amount from none to full.");
            SealedOdds = Num("Economy", "SealedOdds", 0.33f, 0f, 1f,
                "Chance that a helium-3 tank on a wreck stayed sealed.");
            VentedMost = Num("Economy", "VentedMost", 0.2f, 0f, 1f,
                "The most a tank that did not stay sealed still holds, as a share of what it held. Each holds a random amount from none up to this.");
            SealedLeast = Num("Economy", "SealedLeast", 0.5f, 0f, 1f,
                "The least a sealed tank still holds, as a share of what it held. Each holds a random amount from this up to all of it.");

            TwoPanel = Flag("Console", "TwoPanelConsole", true,
                "The Two-Panel Nav Console is sold, by San Diego's Polaris trader and now and then elsewhere, and found on some newly made ships. Off = neither; one already in your save keeps working. Takes effect at the next start.");

            Tandem = Flag("Console", "TandemConsole", true,
                "San Diego's Polaris trader sells the Tandem Nav Console. Off = it is not sold; one you already have keeps working. Takes effect at the next start.");

            Wide = Flag("Console", "WideConsole", true,
                "Supply kiosks that stock navigation modules sometimes sell the Zhuangzi Wide Nav Console. Off = it is not sold; one you already have keeps working. Takes effect at the next start.");
            WideSize = Config.Bind("Console", "WideModuleSize", ConsoleModel.Kinds[2].Drawn, new ConfigDescription(
                "The size modules are drawn at on the Zhuangzi Wide Nav Console, in percent: 80, 90 or 100. Raise it if 80 is hard to read on your screen. The larger they are, the fewer fit. Its modules are arranged again to suit when the console is next opened, and any with no room go to the edit tray.",
                new AcceptableValueList<int>(ConsoleModel.Sizes)));

            BerthLimits = Flag("Drydocks", "BerthSizeLimits", true,
                "A drydock refuses a ship of a larger class than it is built for: " + DockModel.Huygens.Name + " takes ships up to Titanmax, " + DockModel.Mars.Name + " up to Ceresmax. Off = any ship that fits between the walls may berth. A ship already berthed is never affected. Takes effect at once.");

            PilotEntry = Flag("Pilot", "EntryPoints", true,
                "With a qualified pilot at the nav console (Spaceship Operations), a torch ship's nav map shows an entry point straight above every station that lies inside a planet's air, outside the no-wake zones: plot to it, arrive at rest above the station, and drop in from there. Without a pilot it is not shown.");
            PilotEntryKm = Num("Pilot", "EntryHeightKm", 50f, 0f, 5000f,
                "How far above the top of the planet's air data an entry point stands at least, in km. It always stands at least 50 km above the station's no-wake zone, so over Mars it is higher. Used when Ad Aspera's RealHeights is off.");
            PilotEntryRealKm = Num("Pilot", "EntryAboveRealAirKm", 3f, 0f, 5000f,
                "The same while Ad Aspera's RealHeights is on, above the band of air the nav map draws. Entry points then stand on both sides of a station, just outside its no-wake zone, not straight above it. Real air starts suddenly, so a drop from higher up arrives faster and brakes harder: over Venus about 4 g from 3 km, 7 from 50 and 19 from 280.");
            PilotAvoid = Flag("Pilot", "AvoidBodies", true,
                "With a qualified pilot at the nav console, a torch course that would pass too close to a planet, moon or the Sun is plotted round it, in one continuous course that never stops on the way. If no way round can be found, no course is plotted. Without a pilot, courses are plotted straight as before.");
            PilotMargin = Num("Pilot", "KeepOutMargin", 0.10f, 0f, 2f,
                "How far clear of a planet or moon a pilot's course stays: its solid radius or the top of its air, whichever is higher, plus this share. 0.10 = 10%.");
            PilotSunAU = Num("Pilot", "SunKeepOutAU", 0.2f, 0f, 1f,
                "How far from the Sun's centre a pilot's course stays, in AU. A course that starts or ends closer than this keeps to just inside its own end's distance instead.");

            PricesO2 = Config.Bind("RegionalPrices", "PricesO2", RegionPrice.DefaultO2,
                "The refuel kiosk's oxygen price at each region's stations: the game's price times this factor, given as REGION=factor separated by commas. Regions, with what each station orbits or stands on: OKLG (1036 Ganymed), EJDR (Luna), HQCH (Mercury), VNCA (Venus), MTRS (Mars), MHNG and MSUZ (the Sun), MVOL (Deimos), BCER (Ceres), JFTS (Ganymede), JPTN (Europa), SVIR (Titan). The region is the station's own if it is one, else the game's nearest traffic control. A region not named pays the game's price. Each factor 0.1 to 10. Placeholders for play tuning.");
            PricesN2 = Config.Bind("RegionalPrices", "PricesN2", RegionPrice.DefaultN2,
                "Nitrogen price factor by region, for both the N2 and the RCS rows. Same form as PricesO2. Placeholders for play tuning.");
            PricesNH3 = Config.Bind("RegionalPrices", "PricesNH3", RegionPrice.DefaultNH3,
                "Ammonia price factor by region, for the kiosk's ammonia row. Same form as PricesO2. Placeholders for play tuning.");
            PricesPeroxide = Config.Bind("RegionalPrices", "PricesPeroxide", RegionPrice.DefaultH2O2,
                "Peroxide price factor by region, for the kiosk's peroxide row: times PricePeroxide. Same form as PricesO2. Placeholders for play tuning.");
            PricesHe3 = Config.Bind("RegionalPrices", "PricesHe3", RegionPrice.DefaultHe3,
                "Helium-3 price factor by region. Same form as PricesO2. Empty = one price everywhere (the game's, or PriceHe3 above).");
            PricesHeavyWater = Config.Bind("RegionalPrices", "PricesHeavyWater", RegionPrice.DefaultD2O,
                "Heavy water price factor by region. Same form as PricesO2. Empty = one price everywhere.");

            Harmony harmony = new Harmony(Guid);
            TorchDrive.Install(harmony);
            TorchTrace.Install(harmony);
            TorchPanel.Install(harmony);
            TorchControls.Install(harmony);
            try { RailPanels.Install(harmony); } catch (Exception e) { Log.LogError("The rail reactor has no panels of its own: " + e.Message); }
            RingPanels.StateOf = Ring.StateOf; RingPanels.SetLever = Ring.SetLever; RingPanels.SetSafety = Ring.SetSafety;
            try { RingPanels.Install(harmony); } catch (Exception e) { Log.LogError("The ring reactor has no panels of its own: " + e.Message); }
            TorchSwitch.Install(harmony);
            Pilot.Install(harmony);
            Intercept.Install(harmony);
            CourseOpen.Install(harmony);
            foreach (Type type in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
            {
                if (type.Namespace == NavModules || type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { harmony.CreateClassProcessor(type).Patch(); }
                catch (Exception e) { Log.LogError("Part unavailable (" + type.Name + "): the game has changed under it. " + e.Message); }
            }
            // Flight Plan's and Cruise's go on after all of ours, as they did when they were a mod that loaded after this one.
            Harmony later = new Harmony(Guid + ".navmodules");
            List<NavMods.TorchRate> rates = new List<NavMods.TorchRate>();
            foreach (KeyValuePair<string, double> r in RateLever.Rates()) rates.Add(new NavMods.TorchRate(r.Key, r.Value));
            if (rates.Count > 0) NavMods.Plan.TorchRates = rates.ToArray();
            foreach (Type type in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
            {
                if (type.Namespace != NavModules || type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { later.CreateClassProcessor(type).Patch(); }
                catch (Exception e) { Log.LogError("Part unavailable (" + type.Name + "): the game has changed under it. " + e.Message); }
            }
            KeptList.Watch();
            try { Coolant.Install(); } catch (Exception e) { Log.LogError("Wall coolers have no radiators: " + e.Message); }
            live = true;
            Log.LogInfo(Title + " " + Version + " loaded.");
        }

        private void Update()
        {
            if (!live) return;
            try { TorchDrive.Sweep(); } catch (Exception e) { Report.Once("Torch thrust hold failed", e); }
            try { TorchSwitch.Tick(); } catch (Exception e) { Report.Once("New game drive choice failed", e); }
            try { Fittings.Tick(); } catch (Exception e) { Report.Once("Torchship's fittings failed", e); }
            try { Migration.Tick(); } catch (Exception e) { Report.Once("Swapping stock coolers failed", e); }
            try { Deuterium.Tick(); } catch (Exception e) { Report.Once("Liquid deuterium's boil-off failed", e); }
            try { Ring.Tick(); } catch (Exception e) { Report.Once("The ring reactor's alarm failed", e); }
            try { Peroxide.Tick(); } catch (Exception e) { Report.Once("Torchship's peroxide parts failed", e); }
            try { HeaterPipes.Tick(); } catch (Exception e) { Report.Once("Drawing the pipes between heaters failed", e); }
            try { DrydockDeck.Tick(); } catch (Exception e) { Report.Once("The drydock's deck lamps failed", e); }
            try { CoolantPick.Tick(); } catch (Exception e) { Report.Once("Lighting a cooler's radiator failed", e); }
            try { Hoses.Update(); } catch (Exception e) { Report.Once("Torchship's hoses failed", e); }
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
                if (TorchFit.OnRing(Traverse.Create(__instance).Field("ship").GetValue<Ship>()?.Reactor)) return;       // a ring burns none of it
                double match = Math.Max(0.0, he.fOnBoard + he.fPurchased) * TorchConfig.Default.D2OPerHe3;
                string label = DataHandler.GetString("GUI_REFUEL_SERVICE_D2O") + " (match " + match.ToString("N0") + ")";
                Traverse.Create(d).Field("txtService").Property("text").SetValue(label);
            }
            catch (Exception e) { Report.Once("Fuel match label failed", e); }
        }
    }
}
