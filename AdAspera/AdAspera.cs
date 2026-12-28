using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Ostranauts.UI.MegaToolTip.DataModules;
using Ostranauts.UI.MegaToolTip.DataModules.SubElements;
using UnityEngine;
using Vectrosity;
using UnityEngine.UI;

namespace AdAspera
{
    /// <summary>
    /// Ad Aspera Per Ostra: realistic gas, heat and sunlight for Ostranauts. (Formerly "Gas Physics".)
    ///
    /// 1. Room to room: gas flows by total pressure difference at a rate set by the opening, and
    ///    each room's pressure changes by flow / its own volume. A small room equalises quickly;
    ///    a large one barely notices one opening. With no pressure difference the two rooms still
    ///    swap gas slowly, so composition and temperature mix over time.
    /// 2. Anything involving vacuum, a missing hull section or a leaking vessel is left to the game.
    /// 3. Pressure vessels (canisters, bottles): gas drawn out cools what is left behind, gas
    ///    pushed in heats the contents, and the contents exchange heat with their surroundings by
    ///    convection to the room's air and by radiation to the room's structure.
    /// 4. Rooms have a structure temperature. Air exchanges heat with it, shared walls conduct
    ///    between neighbouring rooms, and the outer hull radiates to space.
    ///
    /// 5. Ship batteries lose a share of every kWh moved in or out as heat. They are fan cooled,
    ///    so they need air around them: in thin air or vacuum they can only radiate, and a deep
    ///    recharge will cook them.
    ///
    /// 6. Sunlight warms the outer walls that face the sun and are not shaded by the ship itself,
    ///    by a docked ship or by a planet or moon. Strength falls with distance from the sun.
    ///
    /// 7. Crew outside the hull are warmed by direct sunlight unless something shades them. A
    ///    cooled suit carries the heat away up to a limit, at a cost in suit battery.
    ///
    /// 8. Coolers are heat pumps. One that vents outside rejects heat through a radiator, so what
    ///    it can cool depends on the radiator's temperature and on whether the sun is on it.
    ///
    /// 9. Muscles waste by gravity: full rate weightless, none from about Mars gravity up.
    ///
    /// 10. Orbits: anything on a fixed orbit reports its true velocity, and a coasting ship's fitted orbit uses
    ///     the gravity that actually pulls ships (see Rails). A free ship is carried along with the body that
    ///     pulls it, as everything on rails near that body is (see Carry). The hold-station autopilot flies
    ///     with thrust and holds position (see HoldLaw).
    ///
    /// 11. Traffic: ships that fly on lift rotors alone are launched and sent only where their rotors can hold them
    ///     up, and fly on them when they fly by hand (see Rotors, HandLaw); AI ships the game has taken out of play at
    ///     a station stay beside it (see Parked).
    ///
    /// Code only: no new items and nothing extra stored in the save.
    /// </summary>
    [BepInPlugin(Guid, Title, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.adaspera";
        public const string Title = "Ad Aspera Per Ostra";
        public const string Version = "0.23.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> FlowEnabled, ThermalEnabled;
        internal static ConfigEntry<float> DoorFlow, DoorMixing, Gamma, Convection, Emissivity, HullTemp, BurstMargin, ShellHeat, ShellCoupling;
        internal static ConfigEntry<bool> TankWeights;
        internal static ConfigEntry<bool> WallsEnabled, DecksRadiate, HeatView;
        internal static ConfigEntry<float> HullEmittance, InteriorWallU, StructureHeat;
        internal static ConfigEntry<bool> SunEnabled, SunLight, SunAirLight;
        internal static ConfigEntry<float> SpaceSunWarmth, SpaceSunBrightness, Moonlight;
        internal static ConfigEntry<float> SolarRatio;
        internal static ConfigEntry<bool> AtmoEnabled;
        internal static ConfigEntry<float> HullAirU, BrakingHeat, RotorThinAir;
        internal static ConfigEntry<bool> RealHeights, RealLift;
        internal static ConfigEntry<bool> PlanetViews;
        internal static ConfigEntry<bool> CrewEnabled, CrewOthers, SuitHeat, GravityAtrophy;
        internal static ConfigEntry<float> AtrophyFreeG;
        internal static ConfigEntry<float> SuitAbsorb, BodyArea, SuitCooling, CoolingPower, BodyHeating;
        internal static ConfigEntry<bool> CoolersEnabled, HeatersEnabled, RadiatorClearance;
        internal static ConfigEntry<float> HeaterOutput;
        internal static ConfigEntry<float> CoolerCapacity, CoolerEfficiency, RadiatorTemp, RadiatorAbsorb;
        internal static ConfigEntry<bool> BatteriesEnabled;
        internal static ConfigEntry<float> BatteryLoss, BatteryFanCooling, BatterySpecificHeat, BatteryDamageTemp, BatteryCookTime;
        internal static ConfigEntry<bool> BatteryRunaway, BatteryCutout, BatterySalvagedCharge;
        internal static ConfigEntry<float> BatteryCutoutTemp, BatteryReconnectTemp, BatteryCutoutFailure, BatteryCutoutFailureWorn, BatteryFanLimit, BatteryFanPassive;
        internal static ConfigEntry<float> BatteryLeakRate, BatteryLeakHot, BatteryLeakRunaway, BatteryLeakOdds, BatteryVentTemp, BatteryVentTime, BatteryIgniteTemp, BatteryBurnTime;

        internal static ConfigEntry<bool> EquipmentEnabled, AntennasEnabled, HotEquipment;
        internal static ConfigEntry<float> HotWearTemp, HotTripTemp, HotWearRate, HotSmallest, HotCritical;
        internal static ConfigEntry<float> EquipmentShare, EquipmentLargest, IdleDraw, AntennaStandby, AntennaMargin, AntennaIndoor, RadiatorArea;
        internal static ConfigEntry<float> VentDraw, TreadmillDraw, TrainerDraw, ExertionHeat, ScrubberCycle, ScrubberIdle, ExerciseBreathing, WeightBreathing;
        internal static ConfigEntry<bool> LogEnabled, SunMarkers, BounceEnabled, SuitScrubber, SuitCO2Log;
        internal static ConfigEntry<float> SunIconX, SunIconY, BounceStrength, BounceLamps, BounceReach;
        internal static ConfigEntry<float> LogInterval;
        internal static ConfigEntry<KeyCode> TuneKey;
        internal static ConfigEntry<bool> SkipSimulate;
        internal static ConfigEntry<bool> OrbitFresh, OrbitGravity, OrbitRelease, HoldStation, CarriedGravity, AccurateStep;
        internal static ConfigEntry<bool> RotorShipsStayInAir, RotorHandFlying, ParkedShips;
        internal static Plugin Instance;

        private ConfigEntry<float> Num(string section, string key, float value, float min, float max, string description)
        {
            ConfigEntry<float> entry = Config.Bind(section, key, value,
                new ConfigDescription(description, new AcceptableValueRange<float>(min, max)));
            Tuner.Entries.Add(entry);
            return entry;
        }

        private ConfigEntry<bool> Flag(string section, string key, bool value, string description)
        {
            ConfigEntry<bool> entry = Config.Bind(section, key, value, description);
            Tuner.Entries.Add(entry);
            return entry;
        }

        private void Awake()
        {
            Log = Logger;
            Instance = this;
            Config.SaveOnConfigSet = false;       // the tuning window saves when it closes
            TuneKey = Config.Bind("Tuning", "Key", KeyCode.F8,
                "Key that opens and closes the in-game tuning window.");
            FlowEnabled = Flag("Flow", "Enabled", true,
                "Room-to-room flow by pressure difference and volume. Off = the game's own exchange.");
            DoorFlow = Num("Flow", "DoorFlow", 3f, 0.1f, 20f,
                "Flow capacity of one open door, in cubic metres of gas per second. Vents and damaged walls pass their usual fraction of this. A room tile holds 0.256 cubic metres.");
            DoorMixing = Num("Flow", "DoorMixing", 0.3f, 0f, 3f,
                "How fast two rooms at equal pressure swap gas through one open door, in cubic metres per second. Sets how quickly composition and temperature even out.");
            ThermalEnabled = Flag("Thermal", "Enabled", true,
                "Pressure vessels cool when emptied, heat when filled, and drift back to room temperature.");
            Gamma = Num("Thermal", "Gamma", 1.4f, 1f, 1.67f,
                "Heat capacity ratio used for expansion cooling and compression heating. 1.0 disables the effect; 1.4 is air.");
            Convection = Num("Thermal", "Convection", 8f, 0f, 50f,
                "Heat transfer between a vessel and the room's air, in watts per square metre per kelvin at one atmosphere. It falls with the room's pressure and is zero in vacuum.");
            ShellHeat = Num("Thermal", "ShellHeat", 950f, 0f, 2000f,
                "Heat capacity of a vessel's shell, in joules per kilogram per kelvin of the vessel's empty weight. Carbon composite over a light liner is about 950; steel is about 490. The shell soaks up the heat of a fill and the chill of a drain, then passes it to the room. 0 = the gas alone, with no shell.");
            // 0.11.8 test builds used steel's 490; the tanks are composite now.
            if (Mathf.Approximately(ShellHeat.Value, 490f)) ShellHeat.Value = 950f;
            TankWeights = Flag("Thermal", "TankWeights", true,
                "Gas bottles and canisters weigh what a composite vessel of their size and rating would: the 3 L oxygen bottle 2 kg (the game says 11), the 787 L canisters 230 kg (70 to 115), the 40 m3 nitrogen tank 4.0 t (1.5 t). That tank is built into the deck: the vessel alone would be 6.7 t, less about 2.7 t of deck framing it stands in for (a first figure, which may change). Off = the game's weights. Takes effect on the next start.");
            ShellCoupling = Num("Thermal", "ShellCoupling", 100f, 1f, 1000f,
                "Heat transfer between the gas inside a vessel and its shell, in watts per square metre per kelvin. Higher = the gas follows the shell faster after a fill or drain.");
            Emissivity = Num("Thermal", "Emissivity", 0.8f, 0f, 1f,
                "How well a vessel's surface radiates heat, 0 to 1. Radiation works in vacuum too.");
            HullTemp = Num("Thermal", "HullTemp", 280f, 3f, 350f,
                "Only used when the sun cannot be found. Normally a vessel outside a sealed room radiates to, and newly built hull starts at, the temperature a bare hull settles to in sunlight at the ship's distance from the sun: 278 K at 1 AU, about 205 K at 1.85 AU.");
            BurstMargin = Num("Thermal", "BurstMargin", 1.1f, 1f, 3f,
                "How far over its rated pressure a canister, bottle or tank can go before it is damaged. The game's own limit is the rated pressure itself, and its canisters are sold full to exactly that at 293 K, so with gas that follows room temperature they would fail in any warm room. 1.1 lets a full canister reach about 49 C (322 K) and leaves 10% for deliberate overfilling; 1.0 is the game's limit.");
            WallsEnabled = Flag("Walls", "Enabled", true,
                "Rooms have a structure (walls, deck, fittings) with its own temperature. Air exchanges heat with it, shared walls conduct between rooms, and the hull radiates to space.");
            HullEmittance = Num("Walls", "HullEmittance", 0.03f, 0f, 1f,
                "Effective emittance of the insulated outer hull, 0 to 1. Real multi-layer insulation is about 0.01 to 0.05; a bare painted wall is about 0.9. Higher = colder ships.");
            InteriorWallU = Num("Walls", "InteriorWallU", 1.0f, 0f, 20f,
                "Heat conducted through a wall shared by two rooms, in watts per square metre per kelvin. Higher = neighbouring rooms even out faster.");
            StructureHeat = Num("Walls", "StructureHeat", 10f, 0.5f, 100f,
                "Heat capacity of a room's structure, in kilojoules per kelvin per floor tile. An arbitrary figure, to be tuned for play. Higher = temperatures change more slowly and heaters feel more sluggish; lower = rooms respond faster but a hot tank swings them further. The air itself is about 0.2.");
            HeatView = Flag("Walls", "HeatView", true,
                "The PDA's heat view colours walls and floors by the temperature of the structure, where the game colours them by the room's air, and it is brought up to date every two seconds while it is showing. Equipment and loose things still show air.");
            DecksRadiate = Flag("Walls", "DecksRadiate", true,
                "Count the deck and overhead of every room as outer hull. Off = only outer side walls lose heat.");
            SunEnabled = Flag("Sun", "Enabled", true,
                "Sunlight warms outer walls that face the sun and are not in shadow. Off = the hull only ever loses heat.");
            SunLight = Flag("Sun", "MatchLight", true,
                "The game's own sun lighting comes from where the sun really is, and goes out in a planet's shadow. Off = the game's fixed sun direction.");
            SunAirLight = Flag("Sun", "AirLight", true,
                "Air colours the sunlight on your ship: warm yellow in the clouds of Venus, orange when the sun is low, and so on for each world. The light changes smoothly on the way down, and fades at sunset. Off = the game's own light colours, with a sudden change where its scene changes. Needs MatchLight on.");
            SpaceSunWarmth = Num("Sun", "SpaceSunWarmth", 0.35f, 0f, 1.5f,
                "The colour of bare sunlight in space. 0 = pure white, 1 = the game's yellow, more = yellower still. The brightness stays the same. The light under a planet's air starts from this colour too. Needs AirLight on.");
            SpaceSunBrightness = Num("Sun", "SpaceSunBrightness", 1f, 0.25f, 2.5f,
                "How bright sunlight on your ship is, in space and under air. 1 = as bright as the game's. Only the picture: it does not change how much sunlight heats the hull. Needs AirLight on.");
            Moonlight = Num("Sun", "Moonlight", 1f, 0f, 3f,
                "Sunlight thrown back onto your ship by a planet or moon close by, in its own colour. 1 = roughly as strong as it would be, 0 = none. Needs MatchLight on.");
            AtmoEnabled = Flag("Atmosphere", "Enabled", true,
                "A ship inside a planet's atmosphere trades heat with the air outside: through its hull, and off its radiators, which also stop radiating to cold space. Moving fast through air heats both. Off = every ship is treated as being in vacuum. Stations are not affected.");
            RealHeights = Flag("Atmosphere", "RealHeights", false,
                "How deep each planet's air is. Off = as deep as the game has it (350 km over Venus). On = as deep as measured, which is far less for Venus (about 118 km), Earth, Mars and Titan: ships start to brake much lower and much harder, rotor ships cannot climb as high, and a drop from high up can kill the crew. Venus, Earth, Mars, Titan and the giant planets are covered. The nav map's band of air follows. Either way the air thins smoothly with height. Best changed before a game is loaded.");
            RealLift = Flag("Atmosphere", "RealLift", false,
                "Air pushes on a tilted hull. On = with the nose above your direction of travel the air lifts the ship, more so with aerodynamic walls, and a small tilt costs little drag; nose level there is no lift and the rotors carry you; side on is as hard a brake as ever. Off = the game's own: a small tilt costs a great deal of drag, heavy ships get no lift, and light winged ships get theirs with the nose level. For ships you can see; the rest fly without air either way.");
            RotorThinAir = Num("Atmosphere", "RotorThinAir", 0.3f, 0.2f, 1f,
                "How well lift rotors hold up in air thinner than 100 kPa, while RealHeights is on: efficiency is the pressure over 100 kPa raised to this power. Lower = more lift high up. At 0.3 rotor ships reach roughly 100 km above Venus. 1 = the game's own rule, which at real heights stops them at about 70 km.");
            PlanetViews = Flag("Planets", "TrueViews", true,
                "Planets are drawn as they would look from where you are: growing as you come closer, lit from where the sun really is, with a lit ring of haze on the night side, Saturn's rings, a view of the clouds or ground from low orbit, and haze that closes in as you go down into drifting clouds. Only the picture changes. Off = the game's own pictures.");
            HullAirU = Num("Atmosphere", "HullAirU", 2f, 0f, 20f,
                "How much heat the hull passes to or from outside air, in watts per square metre per kelvin at one atmosphere. Hull insulation is made for vacuum and works poorly with gas in it, so this is far more than the hull loses to space. It scales down with outside pressure. Higher = the ship follows the outside temperature faster.");
            BrakingHeat = Num("Atmosphere", "BrakingHeat", 1f, 0f, 5f,
                "Air heating from speed. Air brought to rest against the hull is hotter than the air around it, by about 0.4 K at 30 m/s, 425 K at 1 km/s and far more above that. 1 = as worked out, 0 = speed does not heat anything, higher = harsher.");
            SolarRatio = Num("Sun", "SolarRatio", 1.0f, 0f, 5f,
                "How strongly the hull's outer surface absorbs sunlight compared with how well it radiates heat. About 0.25 for white paint, 1 for grey, 3 or more for bare metal. Higher = sunlit walls gain more. The gain also scales with HullEmittance, since the same insulation that keeps heat in keeps the sun out.");
            GravityAtrophy = Flag("Crew", "GravityAtrophy", true,
                "Muscles waste by the gravity a person is actually in: at the full rate when weightless, slower under a body's pull or a long burn, and not at all above AtrophyFreeG. Off = the game's flat rate everywhere.");
            AtrophyFreeG = Num("Crew", "AtrophyFreeG", 0.38f, 0.05f, 1f,
                "Gravity, in G, at and above which muscles stop wasting. 0.38 is Mars. Nobody has measured this between weightless and 1 G; 1.0 with the same curve is the harsh reading.");
            CrewEnabled = Flag("Crew", "Enabled", true,
                "Crew outside the hull are warmed by direct sunlight. Shade from the ship, a docked ship or station, or a planet stops it. Needs Sun enabled.");
            CrewOthers = Flag("Crew", "Others", false,
                "Also apply sunlight to people who are not your crew. Off = only you and your crew.");
            SuitHeat = Flag("Crew", "SuitHeat", true,
                "In thin air or vacuum, an EVA suit with its cooling off traps the wearer's own body heat: body temperature climbs at the game's own rate (15 K per hour times insulation) with no automatic recovery. Off = the game's behaviour, where body temperature recovers by itself even in vacuum. Works without Sun enabled.");
            SuitAbsorb = Num("Crew", "SuitAbsorb", 0.2f, 0f, 1f,
                "Share of the sunlight falling on an EVA suit that it absorbs. About 0.2 for a white suit. Someone outside without a suit absorbs 0.7.");
            BodyArea = Num("Crew", "BodyArea", 1.0f, 0.2f, 2f,
                "Area a person presents to the sun, in square metres.");
            SuitCooling = Num("Crew", "SuitCooling", 600f, 0f, 3000f,
                "Most sun heat a cooled suit can carry away, in watts. Anything above this warms the wearer.");
            CoolingPower = Num("Crew", "CoolingPower", 0.2f, 0f, 1f,
                "Extra electricity the suit's cooling loop draws from the suit battery, in watts per watt of sun heat it carries away. The suit's normal draw is 100 W.");
            BodyHeating = Num("Crew", "BodyHeating", 0.025f, 0f, 0.2f,
                "How fast uncooled sun heat raises body temperature, in kelvin per hour per watt. The game's own recovery pulls body temperature back at 15 K per hour, so about 600 W of uncooled heat is break-even. (The physical figure for a 70 kg body is about 0.015.)");
            HeatersEnabled = Flag("Heaters", "Enabled", true,
                "A heater gives out the heat of the electricity it draws (3,960 W for the standard heater), the same in any size of room. Off = the game's heater, which is several times stronger in a small room and weaker in a large one.");
            HeaterOutput = Num("Heaters", "Output", 1f, 0.1f, 5f,
                "Heat a heater gives out, as a multiple of the electricity it draws. 1 = a plain electric heater.");
            CoolersEnabled = Flag("Coolers", "Enabled", true,
                "Coolers work as heat pumps: heat taken from the cold side, plus the electricity used, has to go out of the hot side. A hot side that faces outside is a radiator, which sheds less when the sun is on it. Off = the game's cooler, where heat sent outside simply vanishes.");
            CoolerCapacity = Num("Coolers", "PlateCapacity", 3000f, 0f, 10000f,
                "Heat a cooler's cold plate takes out of a room, in watts, at one atmosphere. It is the same in any size of room. Less in thin air.");
            CoolerEfficiency = Num("Coolers", "IdealShare", 0.5f, 0.1f, 1f,
                "How close the cooler comes to a perfect heat pump, 0 to 1. Power drawn = heat moved x (hot side temperature - cold plate temperature) / cold plate temperature / this. So the hotter the radiator has to run, the more power it takes. The cooler never draws less than the game's standard 274 W.");
            RadiatorTemp = Num("Coolers", "RadiatorMaxTemp", 450f, 300f, 700f,
                "Hottest a cooler's outside radiator can run, in kelvin. The radiator runs only as hot as it needs to shed the load; if even this is not enough, the cooler moves less heat.");
            RadiatorAbsorb = Num("Coolers", "RadiatorAbsorb", 0.2f, 0f, 1f,
                "Share of the sunlight falling on a radiator that it absorbs. The radiator has to run hotter to shed it, which costs power, until it reaches RadiatorMaxTemp.");
            RadiatorArea = Num("Coolers", "RadiatorArea", 3f, 0.5f, 10f,
                "Size of a cooler's outside radiator, as a multiple of the stock 2 square metres. A bigger radiator sheds the same heat at a lower temperature, which costs less power.");
            RadiatorClearance = Flag("Coolers", "RadiatorClearance", true,
                "A radiator needs a clear view of space. Your own hull, docked ships and other radiators within 10 tiles in front of it take some of that view away. Up to a quarter blocked costs nothing. Past that it sheds less and runs hotter, down to half its view when it faces a wall all round. It does not apply on the ground, where radiators are on the upper hull. Off = every radiator sees all of space.");
            EquipmentEnabled = Flag("Equipment", "Enabled", true,
                "Installed equipment warms the room it sits in by the electricity it draws. In a sealed room with no air the heat goes into the room's walls and deck; equipment open to space or mounted on the outside of the hull warms nothing indoors. Heaters, coolers, batteries and reactor parts are handled separately.");
            EquipmentShare = Num("Equipment", "Share", 1f, 0f, 1f,
                "Share of a device's electricity that ends up as heat in its room, 0 to 1.");
            EquipmentLargest = Num("Equipment", "Largest", 10000f, 0f, 1000000f,
                "Devices rated above this many watts are left to the game's own heat rule. This keeps reactor parts, field coils, laser arrays and the cargo AI, which draw tens or hundreds of kilowatts, from cooking their room.");
            VentDraw = Num("Equipment", "VentDraw", 5f, 0f, 300f,
                "What a powered air vent draws, in watts. The game charges an auto or power vent 274 W, the same as an air pump, for a pressure sensor and a louvre. The heat it gives its room follows the draw.");
            TreadmillDraw = Num("Equipment", "TreadmillDraw", 1000f, 0f, 4000f,
                "What a treadmill draws while someone is on it, in watts. The game charges 3,960 W, as much as a heater; real ones run at about 700 to 1,500 W.");
            TrainerDraw = Num("Equipment", "TrainerDraw", 100f, 0f, 4000f,
                "What a strength trainer draws while in use, in watts. The game charges 3,960 W; a resistance machine only powers its electronics.");
            ExertionHeat = Num("Equipment", "ExertionHeat", 700f, 0f, 2000f,
                "Heat a person working out on a treadmill or strength trainer gives the room, in watts, on top of what the machine draws.");
            ExerciseBreathing = Num("Crew", "ExerciseBreathing", 6f, 1f, 12f,
                "How much harder someone breathes while working out on a treadmill or strength trainer: oxygen used and CO2 given off, as a multiple of rest. The game has everyone breathe at one rate whatever they are doing. 1 = the game's behaviour.");
            WeightBreathing = Num("Crew", "WeightBreathing", 0.5f, 0f, 2f,
                "Extra breathing for each g above 1 while someone is up and about, as a share of rest: 0.5 means half again per extra g, so 1.6 times at 2.2 g. Nothing extra while asleep, or inside a sealed suit. 0 = off.");
            SuitScrubber = Flag("Crew", "SuitScrubber", true,
                "A worn EVA suit's CO2 scrubber soaks the CO2 from its wearer's helmet into its own filter, at the game's own rate, wherever the wearer stands (suits that also filter CO, acid, ammonia and smoke do the same with those). The game's scrubber passes what it takes to the compartment where the wearer stands, or to a bottle or canister lying there, and where it finds neither (between ships, or on a tile no compartment covers) it stops altogether while the wearer keeps breathing out. Off = the game's own.");
            ScrubberIdle = Num("Equipment", "ScrubberIdle", 0.1f, 0f, 1f,
                "Share of its full rate a scrubber draws while waiting on its sensor: fans, sensors and a warm bed. 0.1 is about 400 W for the large scrubber. Air pumps idle at IdleDraw.");
            ScrubberCycle = Num("Equipment", "ScrubberCycle", 300f, 0f, 3600f,
                "Once its sensor sets a scrubber going, it runs for at least this many seconds before it will stop, so it works in steady cycles and does not flicker on and off at the alarm's threshold. 0 = the game's behaviour.");
            HotEquipment = Flag("Equipment", "HotRoomsHurt", true,
                "Powered equipment suffers in a hot room. Above WearTemp it wears faster the hotter the room is; at TripTemp it shuts itself down and stays off until the room has cooled 10 degrees. Air vents, heaters, coolers, batteries, reactor parts and anything on a station are not affected.");
            HotWearTemp = Num("Equipment", "WearTemp", 333f, 280f, 600f,
                "Room temperature, in kelvin, above which running equipment starts to wear. 333 is 60 C.");
            HotTripTemp = Num("Equipment", "TripTemp", 358f, 290f, 700f,
                "Room temperature, in kelvin, at which running equipment shuts itself down. 358 is 85 C, the usual upper limit for industrial electronics.");
            HotCritical = Num("Equipment", "CriticalMargin", 10f, 0f, 100f,
                "Equipment the ship most depends on is built to take more: nav consoles, the RCS distributor and lift rotors start to wear, and shut down, this many degrees higher than everything else.");
            HotWearRate = Num("Equipment", "WearPerHour", 0.1f, 0f, 2f,
                "Share of a device's life lost per hour of running in a room at TripTemp. Less in a cooler room, down to nothing at WearTemp.");
            HotSmallest = Num("Equipment", "HotSmallestWatts", 200f, 0f, 10000f,
                "Devices rated below this many watts are not affected by a hot room. Keeps doors, beds and other small fittings working.");
            IdleDraw = Num("Equipment", "IdleDraw", 10f, 0f, 500f,
                "Power a heater, cooler, scrubber or air pump draws while switched on but not working, in watts. The game charges the full rate all the time.");
            AntennasEnabled = Flag("Antennas", "Enabled", true,
                "Transponder antennas use only the power the link needs: one transmits, any others stand by as spares, and transmit power rises with the square of the distance to traffic control. Off = the game's flat full draw for every antenna.");
            AntennaStandby = Num("Antennas", "Standby", 150f, 0f, 2000f,
                "Power an antenna draws for its electronics however little it transmits, in watts. Spare antennas draw this too.");
            AntennaMargin = Num("Antennas", "Margin", 10f, 1f, 100f,
                "Transmit power as a multiple of the bare minimum for the link. At 1, full rated power is reached at the edge of traffic control's range (10 million km); at 10, at about a third of that.");
            AntennaIndoor = Num("Antennas", "IndoorHeat", 0.1f, 0f, 1f,
                "Share of an antenna's draw that becomes heat in the nearest sealed room. The rest leaves as radio or is shed by the antenna itself.");
            SunMarkers = Flag("Display", "SunMarkers", true,
                "In the PDA's heat view, trace the outer walls the sun is landing on and show a sun indicator: a ray for the sun's direction, a ring when a planet or moon is in the way, and a ground line with the sun's height when landed.");
            SunIconX = Num("Display", "SunIconX", 0.9f, 0f, 1f,
                "Where the sun indicator sits across the screen, 0 = left edge, 1 = right edge.");
            SunIconY = Num("Display", "SunIconY", 0.82f, 0f, 1f,
                "Where the sun indicator sits down the screen, 0 = top edge, 1 = bottom edge.");
            // Up to 0.11.5 the indicator sat top centre. A config still holding that old default moves with it.
            if (Mathf.Approximately(SunIconX.Value, 0.5f) && Mathf.Approximately(SunIconY.Value, 0.12f))
            {
                SunIconX.Value = 0.9f;
                SunIconY.Value = 0.82f;
            }
            BounceEnabled = Flag("Bounce", "Enabled", false,
                "EXPERIMENTAL. Where sunlight comes in through a gap in a hull and lands on a wall, the lit spot softly lights the compartment around it, in the colour of the surface it landed on. Uses the game's own lamps. Needs Sun MatchLight on. Off by default: try it and watch the frame rate.");
            BounceStrength = Num("Bounce", "Strength", 0.5f, 0f, 3f,
                "How bright the reflected light is, as a share of the sun's own light, before the surface's colour is applied. A dark hull reflects little whatever this is set to.");
            BounceLamps = Num("Bounce", "MostLamps", 12f, 0f, 48f,
                "The most reflected-light lamps in the scene at once. The widest beams get them first. Lower = cheaper.");
            BounceReach = Num("Bounce", "Reach", 7f, 3f, 16f,
                "How far the reflected light reaches from where the beam lands, in tiles, for a narrow beam. Wider beams reach a little further. Bigger = more of the screen to draw.");
            LogEnabled = Flag("Debug", "Log", false,
                "Measure only: every few seconds write what each device on your ship drew, room and battery temperatures, sun, heaters and coolers to BepInEx\\AdAsperaLog.jsonl. Changes nothing in the game.");
            LogInterval = Num("Debug", "LogInterval", 5f, 1f, 60f,
                "Game seconds between log samples.");
            SuitCO2Log = Flag("Debug", "SuitCO2Log", true,
                "Measure only: while anyone sealed in a suit has more than 0.8 kPa of CO2 in their helmet, every 10 game seconds write what their suit's air pumps found and moved, where they stand and their helmet air to BepInEx\\AdAsperaLog.jsonl, with one line in the BepInEx log. It only writes when something is wrong. Changes nothing in the game.");
            BatteriesEnabled = Flag("Batteries", "Enabled", true,
                "Installed ship batteries warm up as they charge and discharge, and are damaged if they overheat.");
            BatteryLoss = Num("Batteries", "Loss", 0.05f, 0f, 0.3f,
                "Share of the energy moved in or out of a battery that turns into heat inside it, 0 to 1. Recharging at a station does not count: the station is assumed to cool the battery.");
            BatteryFanCooling = Num("Batteries", "FanCooling", 150f, 0f, 500f,
                "Heat a battery's fans shed to the room's air, in watts per kelvin at one atmosphere. It falls in proportion to air pressure and is zero in vacuum.");
            BatterySpecificHeat = Num("Batteries", "SpecificHeat", 1.0f, 0.1f, 5f,
                "Heat capacity of a battery, in kilojoules per kilogram per kelvin. Higher = it warms more slowly.");
            BatteryDamageTemp = Num("Batteries", "DamageTemp", 363f, 300f, 600f,
                "Battery temperature, in kelvin, above which it takes damage (363 K = 90 C).");
            BatteryCookTime = Num("Batteries", "CookTime", 300f, 0f, 3600f,
                "Seconds for a battery held 30 K above DamageTemp to be destroyed. Damage is faster the hotter it gets. 0 = overheating does no damage.");
            BatteryFanLimit = Num("Batteries", "FanLimit", 373f, 300f, 1000f,
                "Battery temperature, in kelvin, above which its fans have failed (373 K = 100 C).");
            BatteryFanPassive = Num("Batteries", "FanPassive", 0.15f, 0f, 1f,
                "Share of FanCooling that still reaches the room's air once the fans have failed, 0 to 1.");
            BatteryCutout = Flag("Batteries", "Cutout", true,
                "A battery that gets too hot disconnects itself: it neither charges nor supplies power until it has cooled. The cutout can fail, more often on a battery in poor condition.");
            BatteryCutoutTemp = Num("Batteries", "CutoutTemp", 348f, 300f, 600f,
                "Battery temperature, in kelvin, at which it disconnects (348 K = 75 C).");
            BatteryReconnectTemp = Num("Batteries", "ReconnectTemp", 333f, 280f, 600f,
                "Battery temperature, in kelvin, below which a disconnected battery reconnects (333 K = 60 C).");
            BatteryCutoutFailure = Num("Batteries", "CutoutFailure", 0.001f, 0f, 1f,
                "Chance that the cutout fails to open on a battery in perfect condition, each time it overheats, 0 to 1.");
            BatteryCutoutFailureWorn = Num("Batteries", "CutoutFailureWorn", 0.35f, 0f, 1f,
                "Extra chance of failure on a battery with no condition left. It grows with the cube of the wear: half worn adds an eighth of this.");
            BatterySalvagedCharge = Flag("Batteries", "SalvagedCharge", true,
                "A wrecked battery keeps its charge through being wrecked and repaired. One found already wrecked, as on a derelict, is flat four times in ten, full three times in twenty, and otherwise holds 8% to 80%; the game hands those back full.");
            BatteryRunaway = Flag("Batteries", "Runaway", true,
                "An overheated battery leaks its charge as heat, then vents its oxygen into the room, then burns. Each stage depends only on the battery's temperature, so cooling it stops it.");
            BatteryLeakRate = Num("Batteries", "LeakRate", 0.2f, 0f, 2f,
                "Leaking: share of the energy in a battery that turns to heat per hour once it has reached VentTemp. It rises evenly from nothing at DamageTemp. 0 = no leak.");
            BatteryLeakHot = Num("Batteries", "LeakHot", 3f, 1f, 20f,
                "Leaking: how many times stronger the leak is when a battery cooks hot. How badly it cooks is settled each time it overheats.");
            BatteryLeakRunaway = Num("Batteries", "LeakRunaway", 10f, 1f, 50f,
                "Leaking: how many times stronger the leak is in a runaway.");
            BatteryLeakOdds = Num("Batteries", "LeakOdds", 1f, 0f, 3f,
                "Leaking: scales the chance that an overheating battery cooks hot or runs away. At 1 a battery in perfect condition cooks hot 3 times in 10 and runs away 1 in 10; nearly scrap, 4 in 10 each. 0 = always a slow cook.");
            BatteryVentTemp = Num("Batteries", "VentTemp", 413f, 330f, 900f,
                "Battery temperature, in kelvin, at which its relief valve opens and it vents oxygen and smoke into the room (413 K = 140 C).");
            BatteryVentTime = Num("Batteries", "VentTime", 600f, 30f, 7200f,
                "Seconds for a venting battery to lose nearly all of its oxygen, and with it its charge.");
            BatteryIgniteTemp = Num("Batteries", "IgniteTemp", 453f, 350f, 1200f,
                "Battery temperature, in kelvin, at which it catches fire (453 K = 180 C, where lithium melts).");
            BatteryBurnTime = Num("Batteries", "BurnTime", 600f, 30f, 7200f,
                "Seconds for a burning battery to turn nearly all of the energy left in it into heat.");
            SkipSimulate = Flag("TimeSkip", "Simulate", true,
                "Hours skipped with fast-forward count as hours played for what this mod models: rooms, walls, tanks, equipment heat, heaters and coolers, air moving between rooms, and wear on equipment running in a hot room. Worked through in one-minute steps. Off = temperatures are left as they were across a skip and nothing wears, as before 0.12.1.");
            OrbitFresh = Flag("Orbits", "FreshVelocity", true,
                "Anything moving on a fixed orbit (planets, moons, stations, and your ship when the game holds it to an orbit while you coast) reports its true velocity at this moment, worked out from its orbit. The game measures it over the last second and refreshes it only every second and a half, so near a planet it can be several m/s out and jumps in steps: relative speed to a station flickers, and leaving the orbit can kick the ship. Off = the game's own.");
            OrbitGravity = Flag("Orbits", "ConsistentGravity", true,
                "When the game puts a coasting ship on a fixed orbit, it works the orbit out with gravity about 1.6% stronger than the gravity that actually pulls ships, so the ship drifts from the path it was flying. On = the orbit uses the same strength. The game does this for your coasting ship (or the docked group it is in) and, during super fast-forward on game 1.1.0.7, for every free coasting ship, AI ships and drifting derelicts included. The gravity that pulls ships, and how stations, planets and derelict fields move, are unchanged. Off = the game's own.");
            OrbitRelease = Flag("Orbits", "CleanRelease", true,
                "When a ship comes off a fixed orbit (you fire thrusters after coasting, you undock from a station, or a super fast-forward ends), it leaves with the orbit's true velocity at that moment, worked out fresh, never a value left over from earlier. A docked group leaves as one: every ship in it gets the same velocity. Ships held in a derelict field are not affected. Off = the game's own.");
            HoldStation = Flag("Orbits", "HoldStation", true,
                "The nav station's hold-station autopilot flies with thrust: it matches the target's speed, then holds the ship where that left it, correcting with the RCS (and gas) as needed and coasting while it is within a couple of metres. The game's sets your velocity to the target's outright, does nothing within about 1.5 m/s, and lets the ship wander. Only your own ship: AI ships keep the game's. Off = the game's own.");
            CarriedGravity = Flag("Orbits", "CarriedGravity", true,
                "A ship flying free is pulled only by the body that pulls it hardest, but that body is itself falling round the sun (and a moon round its planet too), carrying its stations and everything else on a fixed orbit along with it. The game does not carry the ship, so near a body it is pushed steadily away from anything orbiting with it: about 6 mm/s2 near Earth, 11 near Venus, 25 near Titan, 110 near Ganymede. Ships slide away from stations and off their orbits, and hold-station spends much of its gas fighting it. On = a free ship is carried along with the body it flies round, exactly as the body moves, so near a planet or moon it behaves as if the body stood still. The pull itself, the gravity felt aboard, plotted courses, and everything on a fixed orbit (stations, derelict fields, docked ships) are unchanged. Off = the game's own.");
            AccurateStep = Flag("Orbits", "AccurateStep", true,
                "The game steps a free ship with one pull held fixed for the whole frame, taken from where the ship was at the start of the frame to where the planet will be at its end. The longer the frame, the worse that is: at 16x a ship alongside a station in low orbit slides a couple of hundred km off it in an hour, and hold-station burns gas against it. On = each frame is stepped with the pull worked out properly over it (the same gravity, the same thrust), so a ship stays with a station at any time speed. Only free ships near a planet or moon; anything on a fixed orbit, docked, or on a plotted course, and the gravity felt aboard, are unchanged. Off = the game's own.");
            RotorShipsStayInAir = Flag("Traffic", "RotorShipsStayInAir", true,
                "Ships that fly on lift rotors alone, with no thrusters (the Sundancer, and about a third of the scavengers at the Venus cloud stations), are kept where their rotors can hold them up. The game launched some of them hundreds of km above the clouds, where they simply fell, and sent others on jobs up to the orbital station or its derelicts, where they arrived with nothing to fly on and were lost with their pilots. On = such a ship launches beside its home station when its launch spot is too high for its rotors, and turns down jobs where the air is too thin for them. Ships with thrusters are unchanged. Off = the game's own.");
            RotorHandFlying = Flag("Traffic", "RotorHandFlying", true,
                "When a ship with lift rotors and no thrusters flies without a plotted course (pulling away from a station, dodging another ship, closing on a target), the game flies it on the thrusters it does not have, so it gets no thrust at all and falls, even in thick air. On = it flies on its rotors, with the game's own piloting, wherever the air lets them work. Ships with thrusters are unchanged. Off = the game's own.");
            ParkedShips = Flag("Traffic", "ParkedShips", true,
                "When an AI ship docks at a station and leaves play, the game hides it but keeps moving it under gravity, so at a station in the air or on the ground it falls through the planet and is flung out into space. On = it stays beside the station it docked at until the game brings it back into play. Nothing is stored in the save: its spot is worked out afresh each moment from the station, so ships already flung away in a save come back. Off = the game's own.");
            GameObject host = new GameObject("AdAsperaTuner");
            host.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(host);
            host.AddComponent<Tuner>();
            host.AddComponent<SunView>();
            host.AddComponent<Bounce>();
            Config.Save();
            // Each hook is applied on its own, so that one the game no longer has (after an update)
            // costs only that part of the mod and says which.
            Harmony harmony = new Harmony(Guid);
            int failed = 0;
            foreach (Type type in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { harmony.CreateClassProcessor(type).Patch(); }
                catch (Exception e)
                {
                    failed++;
                    Log.LogError("Part unavailable (" + type.Name + "): the game has changed under it. " + e.Message);
                }
            }
            Log.LogInfo(Title + " " + Version + " loaded" + (failed > 0 ? " with " + failed + " part(s) unavailable." : "."));
        }
    }

    /// <summary>Reports a fault once per place it happens, so a broken part cannot flood the log every tick.</summary>
    internal static class Report
    {
        private static readonly HashSet<string> Seen = new HashSet<string>();

        internal static void Once(string what, Exception e)
        {
            if (!Seen.Add(what)) return;
            Plugin.Log.LogError(what + " (reported once): " + e);
        }
    }

    /// <summary>Room-to-room exchange.</summary>
    [HarmonyPatch(typeof(GasExchange), "CalcMoleDiff")]
    internal static class RoomFlowPatch
    {
        private const double R = 0.0083140004426240921;     // the game's gas constant: kPa m3 / (mol K)
        private const string Total = "StatGasMolTotal";

        private static readonly MethodInfo AddGasPuff = AccessTools.Method(typeof(GasExchange), "AddGasPuff");
        private static readonly MethodInfo PlayAudio = AccessTools.Method(typeof(GasExchange), "PlayAudio");
        private static readonly MethodInfo StopAudio = AccessTools.Method(typeof(GasExchange), "StopAudio");
        private static readonly List<string> Keys = new List<string>();

        // During a time skip only this exchange between two sealed rooms runs: the game's own leaks to
        // vacuum and open space are not something the skip models, so they are left out rather than run stock.
        private static bool Stock { get { return !TimeSkip.Active; } }

        private static bool Prefix(GasExchange __instance, double fVolA, double fVolB, CondOwner coA, bool roomAIsVoid,
            CondOwner coB, bool roomBIsVoid, float fWall, double fTime, Vector2 ___ptA, Vector2 ___ptB, AudioSource ___srcLow)
        {
            try
            {
                if (!Plugin.FlowEnabled.Value) return Stock;
                // Only two real, pressurisable rooms. Vacuum, open space and vessels stay stock.
                if (coA == null || coB == null || roomAIsVoid || roomBIsVoid) return Stock;
                if (!(fVolA > 0.0) || !(fVolB > 0.0) || double.IsInfinity(fVolA) || double.IsInfinity(fVolB)) return Stock;
                if (!(fWall > 0f) || !(fTime > 0.0)) return Stock;
                if (!coA.HasCond("IsRoom") || !coB.HasCond("IsRoom")) return Stock;
                GasContainer gcA = coA.GasContainer, gcB = coB.GasContainer;
                if (gcA == null || gcB == null || gcA.IsVoid || gcB.IsVoid) return Stock;

                Dictionary<string, double> molsA = gcA.mapGasMols1, molsB = gcB.mapGasMols1;
                double nA = Get(molsA, Total), nB = Get(molsB, Total);
                if (nA < 0.0 || nB < 0.0 || nA + nB <= 0.0) return Stock;
                double tA = GasExchange.GetStatGasTemp(coA), tB = GasExchange.GetStatGasTemp(coB);
                double pA = nA * R * tA / fVolA, pB = nB * R * tB / fVolB;

                // Two volumes joined by an opening settle with a time constant of
                // (their reduced volume) / (the opening's capacity).
                double reduced = fVolA * fVolB / (fVolA + fVolB);
                double flowShare = 1.0 - Math.Exp(-fTime * Plugin.DoorFlow.Value * fWall / reduced);
                double mixShare = 1.0 - Math.Exp(-fTime * Plugin.DoorMixing.Value * fWall / reduced);

                // Bulk flow: from the higher pressure room, carrying that room's mix and temperature.
                bool aHigh = pA >= pB;
                double tHigh = aHigh ? tA : tB;
                double nHigh = aHigh ? nA : nB;
                double bulk = Math.Abs(pA - pB) / (R * tHigh * (1.0 / fVolA + 1.0 / fVolB)) * flowShare;
                if (bulk > nHigh) bulk = nHigh;
                if (double.IsNaN(bulk) || bulk < 0.0) bulk = 0.0;

                Keys.Clear();
                foreach (KeyValuePair<string, double> kv in molsA) if (kv.Key != Total) Keys.Add(kv.Key);
                foreach (KeyValuePair<string, double> kv in molsB) if (kv.Key != Total && !molsA.ContainsKey(kv.Key)) Keys.Add(kv.Key);

                // Mixing: equal amounts swap both ways, so each gas moves by its difference in share.
                // The swap is between the two airs as the bulk flow leaves them, so nothing is moved twice in a long step.
                double leftA = aHigh ? nA - bulk : nA + bulk, leftB = aHigh ? nB + bulk : nB - bulk;
                double nReduced = leftA > 0.0 && leftB > 0.0 ? leftA * leftB / (leftA + leftB) : 0.0;
                double outOfA = 0.0, intoA = 0.0;
                foreach (string key in Keys)
                {
                    double a = Get(molsA, key), b = Get(molsB, key);
                    double xA = nA > 0.0 ? a / nA : 0.0, xB = nB > 0.0 ? b / nB : 0.0;
                    // Positive = leaves A for B.
                    double flow = aHigh ? bulk * xA : -bulk * xB;
                    double move = flow + (nReduced > 0.0 ? nReduced * ((a - flow) / leftA - (b + flow) / leftB) * mixShare : 0.0);
                    if (double.IsNaN(move) || move == 0.0) continue;
                    if (move > a) move = a;
                    if (move < -b) move = -b;
                    AddDelta(gcA, coA, molsA, key, -move);
                    AddDelta(gcB, coB, molsB, key, move);
                    if (move > 0.0) outOfA += move; else intoA -= move;
                }

                // Temperature: the bulk flow arrives at the source room's temperature, and the
                // mixing swap carries heat both ways.
                double dTA, dTB;
                Exchange.Heat(nA, tA, nB, tB, aHigh, bulk, mixShare, out dTA, out dTB);
                if (!double.IsNaN(dTA)) gcA.fDGasTemp += dTA;
                if (!double.IsNaN(dTB)) gcB.fDGasTemp += dTB;

                if (!TimeSkip.Active) Effects(__instance, ___ptA, ___ptB, ___srcLow, outOfA, intoA, fWall, fTime);
                gcA.Run();
                gcB.Run();
                return false;
            }
            catch (Exception e)
            {
                Report.Once("Room flow failed, falling back to the game's exchange", e);
                return Stock;
            }
        }

        private static double Get(Dictionary<string, double> map, string key)
        {
            double v;
            return map.TryGetValue(key, out v) ? v : 0.0;
        }

        // Queue a change the way the game does: into the container's pending changes, never
        // taking more than it holds.
        private static void AddDelta(GasContainer gc, CondOwner co, Dictionary<string, double> mols, string key, double delta)
        {
            double pending;
            gc.mapDGasMols.TryGetValue(key, out pending);
            pending += delta;
            double have = Get(mols, key);
            if (pending < -have) pending = -have;
            gc.mapDGasMols[key] = pending;
            if (pending != 0.0) co.GasChanged = true;
        }

        // The game's own gas puffs and rushing-air sound, driven by how much actually moved.
        private static void Effects(GasExchange exchange, Vector2 ptA, Vector2 ptB, AudioSource srcLow, double outOfA, double intoA, float fWall, double fTime)
        {
            try
            {
                bool moving = outOfA > 0.1 || intoA > 0.1;
                float volume = 1f;
                if (outOfA > 0.1)
                {
                    AddGasPuff.Invoke(exchange, new object[] { new Vector4(ptA.x, ptA.y, ptB.x, ptB.y) });
                    volume = (float)outOfA / 200f / (fWall * fWall);
                }
                if (intoA > 0.1)
                {
                    AddGasPuff.Invoke(exchange, new object[] { new Vector4(ptB.x, ptB.y, ptA.x, ptA.y) });
                    volume = (float)intoA / 200f / (fWall * fWall);
                }
                if (srcLow == null) return;
                if (moving) PlayAudio.Invoke(exchange, new object[] { Mathf.Clamp(1.16f - fWall, 0f, 1f), Mathf.Clamp(volume, 0f, 1f), fTime / 2.0 });
                else StopAudio.Invoke(exchange, new object[] { fTime / 2.0 });
            }
            catch (Exception)
            {
                // Sound and puffs are dressing; never let them stop the air moving.
            }
        }
    }

    /// <summary>
    /// The PDA's heat view, made to show the structure. The game colours every item by the
    /// hottest of its own temperatures and its room's air, so walls and floors only ever showed
    /// air. Here a wall shows the structure temperature of the rooms it bounds (the mean, where it
    /// stands between two), and a floor that of its room. Rooms the mod does not keep a structure
    /// temperature for (stations, compartments open to space) are left as the game draws them.
    /// The game also only redraws the view when something is built or broken, so while the heat
    /// view is up it is redrawn every two seconds.
    /// </summary>
    [HarmonyPatch(typeof(Item), "VisualizeOverlays")]
    internal static class HeatViewPatch
    {
        private static float refreshed = -10f;

        private static bool Showing()
        {
            GUIPDA pda = GUIPDA.instance;
            return pda != null && pda.pdaVisualisers != null && pda.pdaVisualisers.OverlayVariable == "_Heat";
        }

        private static bool Kept(Room room, out double temp)
        {
            temp = 0.0;
            if (room == null || room.Void || room.CO == null) return false;
            temp = room.CO.GetCondAmount(RoomThermal.StructureStat);
            return temp > 1.0;
        }

        /// <summary>The structure temperature this wall or floor should show, if the mod keeps one for it.</summary>
        private static bool Structure(CondOwner co, out double temp)
        {
            temp = 0.0;
            Ship ship = co.ship;
            if (ship == null || co.tf == null || co.strCODef == null) return false;
            bool wall = co.HasCond("IsWall"), floor = !wall && co.strCODef.StartsWith("ItmFloor", StringComparison.Ordinal);
            if (!wall && !floor) return false;
            Tile tile = ship.GetTileAtWorldCoords1(co.tf.position.x, co.tf.position.y, true);
            if (tile == null) return false;
            double t;
            if (floor) return Kept(tile.room, out temp);
            if (tile.aAdjRooms == null || ship.aRooms == null) return false;
            double sum = 0.0;
            int n = 0;
            foreach (string id in tile.aAdjRooms)
                foreach (Room room in ship.aRooms)
                    if (room != null && room.CO != null && room.CO.strID == id) { if (Kept(room, out t)) { sum += t; n++; } break; }
            if (n == 0) return false;
            temp = sum / n;
            return true;
        }

        private static void Postfix(Item __instance, ref float ____fOverlayAmount, ref float ____fShaderOverlayLastFrame, MaterialPropertyBlock ____mpb, float ____fOverlayMode)
        {
            try
            {
                if (!Plugin.WallsEnabled.Value || !Plugin.HeatView.Value || ____fOverlayMode == 0f || ____mpb == null || !Showing()) return;
                CondOwner co = __instance.CO;
                double temp;
                if (co == null || __instance.rend == null || !Structure(co, out temp)) return;
                float amount = GUIPDA.instance.pdaVisualisers.InverseLerp((float)temp);
                if (Mathf.Abs(amount - ____fOverlayAmount) < 0.001f) return;
                ____fOverlayAmount = amount;
                ____fShaderOverlayLastFrame = amount;
                __instance.rend.GetPropertyBlock(____mpb);
                ____mpb.SetFloat("_OverlayAmount", amount);
                __instance.rend.SetPropertyBlock(____mpb);
            }
            catch (Exception e) { Report.Once("Showing structure temperature in the heat view failed", e); }
        }

        /// <summary>Called every frame; redraws the view for the selected crew member's ship and what it is docked to, every two seconds.</summary>
        internal static void Refresh()
        {
            if (Time.unscaledTime - refreshed < 2f || CrewSim.objInstance == null) return;
            refreshed = Time.unscaledTime;
            if (!Plugin.WallsEnabled.Value || !Plugin.HeatView.Value || !Showing()) return;
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew == null || crew.ship == null) return;
            crew.ship.VisualizeOverlays(false);
            IReadOnlyList<Ship> docked = crew.ship.GetAllDockedShips();
            if (docked != null) foreach (Ship other in docked) if (other != null) other.VisualizeOverlays(false);
        }
    }


    /// <summary>
    /// Pressure vessels. Runs just before the game applies a container's pending changes, which
    /// catches every way gas enters or leaves one (pumps, scrubbers, breathing, leaks) in one place.
    /// </summary>
    [HarmonyPatch(typeof(GasContainer), "Run")]
    internal static class VesselThermalPatch
    {
        private const string Total = "StatGasMolTotal";

        private class State
        {
            public bool Checked, IsVessel, IsRoom;
            public double NextRelax, LastRelax;
        }

        private static readonly ConditionalWeakTable<GasContainer, State> States = new ConditionalWeakTable<GasContainer, State>();

        private static void Prefix(GasContainer __instance, CondOwner ___co, bool ___bRequiresInit)
        {
            try
            {
                if (!Plugin.ThermalEnabled.Value) return;
                CondOwner co = ___co;
                if (___bRequiresInit || co == null || co.ship == null) return;
                State state = States.GetOrCreateValue(__instance);
                if (!state.Checked)
                {
                    state.Checked = true;
                    // A sealed container with a rated pressure and a real volume, and not a room.
                    state.IsRoom = co.HasCond("IsRoom");
                    state.IsVessel = co.GetCondAmount("StatGasPressureMax") > 0.0 && co.HasCond("IsAirtight")
                        && !state.IsRoom && co.GetCondAmount("StatVolume") > 0.0;
                    if (state.IsVessel) TankWeights.Apply(co);
                }
                if (state.IsRoom)
                {
                    if (!Plugin.WallsEnabled.Value) return;
                    double epoch = co.Clock.Epoch;
                    if (epoch < state.NextRelax) return;
                    double elapsed = state.LastRelax > 0.0 ? epoch - state.LastRelax : 0.0;
                    state.LastRelax = epoch;
                    state.NextRelax = epoch + 1.0;
                    if (elapsed > 0.0 && elapsed <= Heat.LongestStep) RoomThermal.Step(__instance, co, elapsed);
                    return;
                }
                if (!state.IsVessel) return;
                // Only vessels standing in the world: ones carried, worn or slotted keep stock behaviour.
                if (co.objCOParent != null || co.Crew != null || co.HasCond("IsGasRequiresInit")) return;

                if (StationRefuelPatch.Filling)
                {
                    // A station fill: the station delivers conditioned gas, so no compression heating,
                    // and the result is settled once the fill is finished.
                    if (co.GasChanged && StationModel.Delivered(__instance.mapDGasMols.Values) && !StationRefuelPatch.Touched.Contains(__instance))
                    {
                        double had;
                        StationRefuelPatch.Before[__instance] = __instance.mapGasMols1.TryGetValue(Total, out had) ? had : 0.0;
                        StationRefuelPatch.Touched.Add(__instance);
                        TankJackets.ChillAtStation(__instance, co);      // only one with a cooling head running
                    }
                    return;
                }
                if (co.GasChanged) Adiabatic(__instance, co);

                double now = co.Clock.Epoch;
                if (now >= state.NextRelax)
                {
                    double dt = state.LastRelax > 0.0 ? now - state.LastRelax : 0.0;
                    state.LastRelax = now;
                    state.NextRelax = now + 1.0;
                    if (dt > 0.0 && dt <= Heat.LongestStep) HeatExchange(__instance, co, dt);
                }
            }
            catch (Exception e)
            {
                Report.Once("Vessel thermal step failed", e);
            }
        }

        /// <summary>For a time skip: true for a vessel standing in the world that this patch has already been looking after.</summary>
        internal static bool SkipVessel(GasContainer gc, CondOwner co)
        {
            State state;
            if (gc == null || co == null || !States.TryGetValue(gc, out state) || !state.Checked || !state.IsVessel) return false;
            return co.objCOParent == null && co.Crew == null && !co.HasCond("IsGasRequiresInit") && co.ship != null;
        }

        /// <summary>For a time skip: the vessel's exchange with its room over dt seconds, exactly as in play.</summary>
        internal static void SkipStep(GasContainer gc, CondOwner co, double dt) { HeatExchange(gc, co, dt); }

        // Gas leaving does work on its way out, so what stays behind cools. Gas forced in is
        // compressed, so the contents end up warmer than a plain blend of old and new.
        private static void Adiabatic(GasContainer gc, CondOwner co)
        {
            double gamma = Plugin.Gamma.Value;
            if (!(gamma > 1.0)) return;
            double n;
            if (!gc.mapGasMols1.TryGetValue(Total, out n) || n < 0.0) return;
            double dn = 0.0;
            foreach (KeyValuePair<string, double> kv in gc.mapDGasMols) if (kv.Key != Total) dn += kv.Value;
            if (double.IsNaN(dn) || Math.Abs(dn) < 1e-9) return;
            double t = co.GetCondAmount("StatGasTemp") + gc.fDGasTemp;      // after the game's own blending
            if (!(t > 1.0)) return;

            double extra;
            if (dn < 0.0)
            {
                if (n + dn <= 1e-9 || n <= 1e-9) return;                    // emptied: nothing left to cool
                extra = t * Math.Pow((n + dn) / n, gamma - 1.0) - t;
            }
            else
            {
                // Gas pushed in brings its flow work with it: the heating scales with the temperature of
                // the gas arriving, not with the vessel's own (already warmed) contents. The game has
                // just blended the arriving gas in by moles, so its temperature can be recovered from
                // the blend. Using the vessel's own temperature here compounded on every step and
                // overheated a filling tank (about 485 K instead of 410 K from empty at room temperature).
                double before = co.GetCondAmount("StatGasTemp");
                double arriving = n > 1e-9 && before > 1.0 ? (t * (n + dn) - n * before) / dn : t;
                if (double.IsNaN(arriving) || arriving < 1.0 || arriving > 2000.0) arriving = t;
                extra = (gamma - 1.0) * dn * arriving / (n + dn);
            }
            if (double.IsNaN(extra) || double.IsInfinity(extra)) return;
            // Keep the result physical whatever the inputs were.
            double result = Math.Max(20.0, Math.Min(2000.0, t + extra));
            gc.fDGasTemp += result - t;
        }

        // Heat flows between the vessel's gas and its surroundings through the vessel's surface:
        // convection to the room's air (weaker in thin air, none in vacuum) and radiation to the
        // room's structure (which works in vacuum too). How fast the gas follows depends on how
        // much gas there is to heat: a full tank takes hours, a nearly empty one minutes.
        // The heat the vessel gives up goes into the room, and the other way round.
        // Shell temperature is kept on the vessel as the game's solid temperature, which the heat view already shows.
        internal const string ShellStat = "StatSolidTemp";

        /// <summary>
        /// Reactor fuel and coolant tanks hold their contents at a few kelvin. They are vacuum flasks: the
        /// cold stays inside and the outer wall sits at whatever the room is. The game starts them at 4 K,
        /// which taken at face value made a tonne and a half of steel a heat sink that froze the room.
        /// </summary>
        private static bool Flask(CondOwner co)
        {
            string name = co.strCODef ?? "";
            return name.IndexOf("CanisterLH", StringComparison.Ordinal) >= 0
                || co.HasCond("StatSolidHe3") || co.HasCond("StatLiqD2O") || co.HasCond("StatLiqHe");
        }

        private static void HeatExchange(GasContainer gc, CondOwner co, double dt)
        {
            if (co.tf == null) return;
            if (Flask(co))
            {
                // Its outer wall simply follows the room, taking nothing from it.
                Room around = co.ship == null ? null : co.ship.GetRoomAtWorldCoords1(co.tf.position, false);
                if (around != null && !around.Void && around.CO != null)
                {
                    double wall = Plugin.WallsEnabled.Value ? RoomThermal.StructureTemp(around.CO) : around.CO.GetCondAmount("StatGasTemp");
                    if (wall > 1.0) co.SetCondAmount(ShellStat, wall);
                }
                return;
            }
            double volume = co.GetCondAmount("StatVolume");
            if (!(volume > 0.0)) return;
            double area = 4.836 * Math.Pow(volume, 2.0 / 3.0);     // surface of a sphere of that volume, m2
            double n;
            gc.mapGasMols1.TryGetValue(Total, out n);
            bool gas = n > 1e-6;
            double t = co.GetCondAmount("StatGasTemp") + gc.fDGasTemp;
            if (gas && !(t > 1.0)) return;
            double gasCapacity = gas ? n * Heat.Cv : 0.0;

            Room room = co.ship.GetRoomAtWorldCoords1(co.tf.position, false);
            bool inRoom = room != null && !room.Void && room.CO != null && room.CO.GasContainer != null;
            bool walls = inRoom && Plugin.WallsEnabled.Value;

            // The shell: the vessel's empty weight. Gas trades heat with the shell, and the shell
            // with the room. Without a shell (setting 0, or no weight) the gas meets the room directly.
            double shellCapacity = Math.Max(0.0, Plugin.ShellHeat.Value) * co.GetCondAmount("StatMass");
            bool shell = shellCapacity > 1.0;
            double ts = 0.0;
            if (shell)
            {
                ts = co.GetCondAmount(ShellStat);
                if (!(ts > 1.0))
                {
                    // First sight of this vessel (or a save from before shells): the shell starts at the gas temperature.
                    ts = gas ? t : (walls ? RoomThermal.StructureTemp(room.CO) : RoomThermal.Ambient(co.ship));
                    if (!(ts > 1.0)) return;
                }
                if (gas)
                {
                    double g = Math.Max(0.0, Plugin.ShellCoupling.Value) * area;
                    double q = Heat.Exchange(ts, shellCapacity, t, gasCapacity, g, dt);      // joules into the gas
                    t += q / gasCapacity;
                    gc.fDGasTemp += q / gasCapacity;
                    ts -= q / shellCapacity;
                }
            }
            else if (!gas) return;

            // What faces the room: the shell if there is one, otherwise the gas itself.
            double outer = shell ? ts : t;
            double capacity = shell ? shellCapacity : gasCapacity;
            double gained = 0.0;            // kelvin the outer body gains from the room

            // A jacket another mod has put on it takes the place of the bare surface (TankJackets).
            TankJackets.Jacket jacket = TankJackets.On(co);
            if (jacket != null) gained = jacket.Step(room, inRoom, outer, capacity, dt);

            // Convection with the room's air.
            if (inRoom && jacket == null)
            {
                CondOwner roomCo = room.CO;
                GasContainer roomGc = roomCo.GasContainer;
                double roomPressure = roomCo.GetCondAmount("StatGasPressure");
                double roomT = roomCo.GetCondAmount("StatGasTemp") + roomGc.fDGasTemp;
                double roomN;
                roomGc.mapGasMols1.TryGetValue(Total, out roomN);
                if (roomPressure > 1.0 && roomT > 1.0 && roomN > 1e-6)
                {
                    double g = Heat.Convection(roomPressure) * area;
                    if (walls)
                    {
                        double q = Heat.Exchange(roomT, roomN * Heat.Cv, outer, capacity, g, dt);      // joules into the vessel
                        outer += q / capacity;
                        gained += q / capacity;
                        roomGc.fDGasTemp -= q / (roomN * Heat.Cv);
                    }
                    else
                    {
                        double step = (roomT - outer) * (1.0 - Math.Exp(-g * dt / capacity));
                        outer += step;
                        gained += step;
                    }
                }
            }

            // Radiation: to the room's structure if it has one, otherwise to the nominal hull temperature.
            double emissivity = Mathf.Clamp01(Plugin.Emissivity.Value);
            if (emissivity > 0.0 && jacket == null)
            {
                if (walls)
                {
                    double structure = RoomThermal.StructureTemp(room.CO);
                    double structureCapacity = RoomThermal.StructureCapacity(room, co.ship);
                    double g = Heat.Radiative(emissivity, outer, structure) * area;
                    double q = Heat.Exchange(structure, structureCapacity, outer, capacity, g, dt);
                    gained += q / capacity;
                    room.CO.SetCondAmount(RoomThermal.StructureStat, structure - q / structureCapacity);
                }
                else
                {
                    double surroundings = RoomThermal.Ambient(co.ship);
                    if (surroundings > 1.0)
                    {
                        double g = Heat.Radiative(emissivity, outer, surroundings) * area;
                        double step = (surroundings - outer) * (1.0 - Math.Exp(-g * dt / capacity));
                        if (!double.IsNaN(step)) gained += step;
                    }
                }
            }

            if (double.IsNaN(gained) || double.IsInfinity(gained)) gained = 0.0;
            if (shell)
            {
                ts += gained;
                if (ts > 1.0 && !double.IsNaN(ts)) co.SetCondAmount(ShellStat, Math.Max(3.0, Math.Min(2000.0, ts)));
            }
            else gc.fDGasTemp += gained;
        }
    }

    /// <summary>
    /// Realistic empty weights for gas vessels. A vessel's wall has to grow with pressure times volume,
    /// so the game's weights (an 11 kg three-litre bottle beside a 70 kg canister holding 260 times as
    /// much gas at twice the pressure) are replaced with composite weights: today's composite for the
    /// bottle, a midrange figure for the canisters, and better future fibre for the 40 m3 tank. Definitions are changed once the game data is read;
    /// vessels already in a save are corrected when the mod first sees them.
    /// The 40 m3 tank is built into the deck. As a vessel alone it comes to 6.7 t; about 2.7 t of that (55 kg a tile over its
    /// 49 tiles) comes off for the deck framing it stands in for. The game has nothing to subtract it from: the tank needs
    /// floor on all 49 tiles, the floor stays when it is fitted, and floor is only 6.5 kg a tile (318.5 kg). That the hull it
    /// displaces should count is the author's ruling (22 Dec 2026: "6.7t is too much"); 55 kg a tile, and so 4.0 t, is a
    /// proposal they have not checked.
    /// </summary>
    internal static class TankWeights
    {
        private static readonly Dictionary<string, double> Weights = new Dictionary<string, double>();

        static TankWeights()
        {
            foreach (string n in new[] { "ItmCanisterO2Small", "ItmCanisterO2SmallDmg" }) Weights[n] = 2.0;
            foreach (string n in new[] { "ItmCanister01", "ItmCanister01Loose" }) Weights[n] = 230.0;
            foreach (string g in new[] { "O2", "N2", "CO2" })
                foreach (string v in new[] { "", "Dmg", "DmgLoose", "Loose" }) Weights["ItmRTA" + g + v] = 230.0;
            foreach (string n in new[] { "ItmCanisterN2Big", "ItmCanisterN2BigLoose" }) Weights[n] = 4000.0;
        }

        internal static void Definitions()
        {
            if (!Plugin.TankWeights.Value || DataHandler.dictCOs == null) return;
            int changed = 0;
            foreach (KeyValuePair<string, double> kv in Weights)
            {
                JsonCondOwner def;
                if (!DataHandler.dictCOs.TryGetValue(kv.Key, out def) || def == null || def.aStartingConds == null) continue;
                for (int i = 0; i < def.aStartingConds.Length; i++)
                {
                    if (def.aStartingConds[i] == null || !def.aStartingConds[i].StartsWith("StatMass=")) continue;
                    def.aStartingConds[i] = "StatMass=1.0x" + kv.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    changed++;
                }
            }
            Plugin.Log.LogInfo("Set realistic empty weights on " + changed + " gas vessel definitions.");
        }

        internal static void Apply(CondOwner co)
        {
            if (!Plugin.TankWeights.Value || co == null || co.strCODef == null) return;
            double kg;
            if (!Weights.TryGetValue(co.strCODef, out kg)) return;
            // AddMass carries the change up to whatever holds the vessel (a suit, a crew member's encumbrance).
            double change = kg - co.GetCondAmount("StatMass");
            if (Math.Abs(change) > 0.01) co.AddMass(change, true);
        }
    }

    /// <summary>
    /// The game describes its CO2 scrubber as a lithium hydroxide unit that eats a cartridge per crew member
    /// per day, but it runs as a regenerable one: it draws kilowatts, pumps the CO2 out of its outlet and
    /// never wears its cartridge. The descriptions are brought into line with what it does.
    /// </summary>
    internal static class ScrubberText
    {
        private const string Unit = "The Kang CDR Series atmosphere scrubber, commonly found on ships as part of the life support system. Cabin air is drawn through a sorbent cartridge that soaks up CO2. When the cycle runs, the cartridge is heated to drive the CO2 back out, and it is pumped to the outlet for a canister to collect. Between cycles the unit idles on its fans.";
        private const string Cartridge = "A sorbent cartridge for shipboard atmosphere scrubbers. It soaks up CO2 from cabin air and gives it up again when the scrubber heats it, so one cartridge serves cycle after cycle.";

        internal static void Definitions()
        {
            if (!Plugin.EquipmentEnabled.Value || DataHandler.dictCOs == null) return;
            int changed = 0;
            foreach (KeyValuePair<string, JsonCondOwner> kv in DataHandler.dictCOs)
            {
                if (kv.Key == null || kv.Value == null) continue;
                if (kv.Key.StartsWith("ItmAtmoScrubber01", StringComparison.Ordinal)) { kv.Value.strDesc = Unit; changed++; }
                else if (kv.Key.StartsWith("ItmFilterCO201", StringComparison.Ordinal)) { kv.Value.strDesc = Cartridge; changed++; }
            }
            Plugin.Log.LogInfo("Rewrote " + changed + " CO2 scrubber and cartridge descriptions.");
        }
    }

    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    internal static class TankWeightsRead
    {
        private static void Postfix()
        {
            try { TankWeights.Definitions(); }
            catch (Exception e) { Report.Once("Tank weights failed", e); }
            try { ScrubberText.Definitions(); }
            catch (Exception e) { Report.Once("Scrubber descriptions failed", e); }
            try { SuitScrubberList(); }
            catch (Exception e) { Report.Once("Suit scrubber list failed", e); }
        }

        /// <summary>Names the suit scrubbers found in the game's data, so a game update that changes them shows in the log.</summary>
        private static void SuitScrubberList()
        {
            if (!Plugin.SuitScrubber.Value || DataHandler.dictGasRespires == null) return;
            List<string> names = new List<string>();
            foreach (KeyValuePair<string, JsonGasRespire> kv in DataHandler.dictGasRespires)
                if (SuitScrubberPatch.IsSuitScrubber(kv.Value)) names.Add(kv.Key);
            names.Sort(StringComparer.Ordinal);
            Plugin.Log.LogInfo(names.Count == 0 ? "Found no suit CO2 scrubbers in the game's data: SuitScrubber does nothing."
                : "Suit CO2 scrubbers keep what they take in their filter, wherever the wearer stands: " + string.Join(", ", names.ToArray()) + ".");
        }
    }

    /// <summary>Shared heat-transfer arithmetic.</summary>
    internal static class Heat
    {
        public const double Sigma = 5.670374e-8;        // Stefan-Boltzmann, W / (m2 K4)
        public const double Cv = 20.8;                  // heat capacity of gas, J / (mol K)
        public const double Atmosphere = 101.3;         // kPa
        // A gap longer than this between steps is a time skip: temperatures are left as they were.
        public const double LongestStep = 60.0;

        /// <summary>Convection coefficient at this air pressure, W / (m2 K).</summary>
        public static double Convection(double pressure)
        {
            if (!(pressure > 0.0)) return 0.0;
            return Plugin.Convection.Value * Math.Sqrt(Math.Min(pressure, 2.0 * Atmosphere) / Atmosphere);
        }

        /// <summary>Radiation between two temperatures, as a conductance per square metre, W / (m2 K).</summary>
        public static double Radiative(double emissivity, double a, double b)
        {
            double mean = 0.5 * (a + b);
            return 4.0 * emissivity * Sigma * mean * mean * mean;
        }

        /// <summary>
        /// Heat, in joules, that flows from body A into body B over dt seconds through a link of
        /// conductance g (W/K), given each body's temperature and heat capacity (J/K). Exact for
        /// two bodies, so it cannot overshoot however long the step.
        /// </summary>
        public static double Exchange(double tA, double cA, double tB, double cB, double g, double dt)
        {
            if (!(cA > 0.0) || !(cB > 0.0) || !(g > 0.0) || !(dt > 0.0)) return 0.0;
            double inverse = 1.0 / cA + 1.0 / cB;
            double q = (tA - tB) * (1.0 - Math.Exp(-g * inverse * dt)) / inverse;
            return double.IsNaN(q) || double.IsInfinity(q) ? 0.0 : q;
        }
    }

    /// <summary>
    /// The air outside a ship that is inside a planet's atmosphere, from the game's own altitude tables:
    /// the same pressure, temperature and density the game uses for drag and for rooms open to the outside.
    /// Worked out once a second for each ship.
    /// </summary>
    internal static class Outside
    {
        internal sealed class State
        {
            public double Epoch = -1e30;
            public bool Any;                // there is air out there worth counting
            public double Pressure;         // kPa
            public double Temp;             // K, the air itself
            public double Density;          // kg / m3
            public double Speed;            // m / s through the air; 0 unless the game is applying drag
            public double Film;             // W / (m2 K) between a surface and the air, wind included
            public double Driving;          // K, the temperature the air presents to a surface: hotter than the air when moving fast
            public double Sink;             // K, what an outer surface radiates to: deep space in vacuum, the air's temperature under a thick sky
            public double Skin;             // K, the hull's outer skin: Sink in still air, hotter when fast air is heating it
            public string Body = "";
        }

        private const double Cp = 1000.0;           // J / (kg K), near enough for CO2, nitrogen and air
        private const double Stanton = 0.002;       // share of the passing air's heat a surface takes up
        private const double Recovery = 0.85;       // share of the air's speed that turns to heat at the surface
        private const double SkinEmissivity = 0.8;
        private const double HottestFlow = 3000.0;  // K: past this the surface sheds by glowing as fast as it is heated
        private const double SpaceTemp = 3.0;
        private const double MetresPerAU = 1.0 / 6.6845869117759804E-12;

        private static readonly ConditionalWeakTable<Ship, State> States = new ConditionalWeakTable<Ship, State>();
        private static readonly State None = new State();

        internal static State For(Ship ship)
        {
            if (ship == null) return None;
            State s = States.GetOrCreateValue(ship);
            double now = StarSystem.fEpoch;
            if (now >= s.Epoch && now - s.Epoch < 1.0) return s;
            s.Epoch = now;
            s.Any = false; s.Pressure = 0.0; s.Speed = 0.0; s.Density = 0.0; s.Film = 0.0; s.Temp = SpaceTemp; s.Driving = SpaceTemp; s.Sink = SpaceTemp; s.Skin = SpaceTemp; s.Body = "";
            try
            {
                ShipSitu situ = ship.objSS;
                if (!Plugin.AtmoEnabled.Value || situ == null || CrewSim.system == null) return s;
                if (situ.bIsBO || ship.IsGroundStation()) return s;         // stations look after themselves
                BodyOrbit body = CrewSim.system.GetNearestBO(situ, now, false);
                if (body == null) return s;
                double distance = (double)situ.GetRadiusAU() + situ.GetDistance(body.dXReal, body.dYReal);
                JsonAtmosphere air = body.GetAtmosphereAtDistance(distance);
                if (air == null) return s;
                double pressure = air.GetTotalKPA();
                if (!(pressure > 1e-6) || !(air.fTemp > 1f)) return s;     // air this thin still heats a fast ship
                s.Any = true;
                s.Pressure = pressure;
                s.Temp = air.fTemp;
                s.Density = Math.Max(0.0, GasContainer.GetGasDensity(air));
                s.Body = body.strName ?? "";
                // Speed through the air counts only while the game itself is applying drag: a ship held to a
                // station or to the ground has a velocity on paper that means nothing here.
                if (!situ.bBOLocked && !situ.bOrbitLocked && situ.vAccDrag.sqrMagnitude > 0f)
                    s.Speed = (situ.vVel - body.vVel).magnitude * MetresPerAU;
                if (double.IsNaN(s.Speed) || s.Speed < 0.0) s.Speed = 0.0;
                double rise = Plugin.BrakingHeat.Value * Recovery * s.Speed * s.Speed / (2.0 * Cp);
                s.Driving = Math.Max(s.Temp, Math.Min(HottestFlow, s.Temp + rise));
                s.Film = Heat.Convection(pressure) + Stanton * s.Density * s.Speed * Cp;
                double thick = Math.Min(1.0, pressure / Heat.Atmosphere);
                s.Sink = SpaceTemp + (s.Temp - SpaceTemp) * thick;
                // The outer skin sits where what the fast air gives it equals what it glows away. In thin air
                // the insulation under it still works, so this skin is what the ship inside is exposed to.
                s.Skin = s.Sink;
                if (s.Driving > s.Temp + 1.0 && s.Film > 0.0)
                {
                    double lo = s.Sink, hi = s.Driving, sink4 = s.Sink * s.Sink * s.Sink * s.Sink;
                    for (int i = 0; i < 30; i++)
                    {
                        double mid = 0.5 * (lo + hi);
                        if (s.Film * (s.Driving - mid) > SkinEmissivity * Heat.Sigma * (mid * mid * mid * mid - sink4)) lo = mid; else hi = mid;
                    }
                    s.Skin = lo;
                }
            }
            catch (Exception e)
            {
                s.Any = false;
                Report.Once("Outside air could not be read", e);
            }
            return s;
        }
    }

    /// <summary>
    /// The game's air at the game's heights, thinning smoothly. The game keeps the pressure at a few heights and draws a
    /// straight line between each two, so half way up a layer the air is far too thick and the pressure falls in kinks. Here
    /// it falls by a constant factor per km from one of the game's heights to the next, as real air does, and is the game's
    /// own at each. Most planets' air ends in the game in a wall to a ship at orbital speed: their top layer
    /// thins out to next to nothing at the same height instead. Temperature and the mix of gases are the game's.
    /// </summary>
    internal static class SmoothAir
    {
        internal const double RotorPower = 0.7;
        private const double TopDensity = 1e-5;      // kg/m3: at most this at the very top, about 0.02 g to an 85 t ship at orbital speed
        private const double KmPerAU = 149597872.0;

        internal static JsonAtmosphere At(BodyOrbit bo, double distance, JsonAtmosphere stock)
        {
            JsonAtmosphere[] a = bo == null ? null : bo.aAtmospheres;
            if (a == null || stock == null) return stock;
            double was = stock.GetTotalKPA(), r = distance * KmPerAU;
            if (!(was > 0.0)) return stock;
            int i = 0;
            while (i < a.Length && r > a[i].fMaxAltitude) i++;
            if (i == 0 || i >= a.Length) return stock;
            double p0 = a[i - 1].GetTotalKPA(), p1 = a[i].GetTotalKPA();
            if (!(p0 > 0.0)) return stock;
            double f = Math.Max(0.0, Math.Min(1.0, (r - a[i - 1].fMaxAltitude) / (a[i].fMaxAltitude - a[i - 1].fMaxAltitude)));
            bool top = i == a.Length - 1 || !(a[i + 1].GetTotalKPA() > 0f);
            if (!(p1 > 0.0)) return Scaled(stock, 0f);       // above the last height with any gas
            if (top) p1 = Math.Min(p1, p1 * TopDensity / Math.Max(1e-30, GasContainer.GetGasDensity(a[i])));
            return Scaled(stock, (float)(p0 * Math.Pow(p1 / p0, f) / was));
        }

        private static JsonAtmosphere Scaled(JsonAtmosphere s, float k)
        {
            return new JsonAtmosphere
            {
                strName = s.strName, fMaxAltitude = s.fMaxAltitude, fTemp = s.fTemp, fMicrometeoroidChance = s.fMicrometeoroidChance,
                fCO2 = s.fCO2 * k, fCH4 = s.fCH4 * k, fNH3 = s.fNH3 * k, fN2 = s.fN2 * k, fH2SO4 = s.fH2SO4 * k, fO2 = s.fO2 * k,
                fH2O = s.fH2O * k, fH2 = s.fH2 * k, fHe2 = s.fHe2 * k, fCO = s.fCO * k, fSmoke = s.fSmoke * k
            };
        }

        /// <summary>
        /// Where a coasting ship comes off its fixed orbit: 0.05 kPa, as the game has it, in this air. Worked out here because
        /// the game keeps its own answer from whichever air it first asked in.
        /// </summary>
        internal static double Edge(BodyOrbit bo, double stock)
        {
            JsonAtmosphere[] a = bo.aAtmospheres;
            if (a == null || a.Length == 0 || bo.strName == null) return stock;
            lock (Edges)
            {
                double au;
                if (Edges.TryGetValue(bo.strName, out au)) return au;
                double lo = bo.fRadiusKM, hi = a[a.Length - 1].fMaxAltitude;
                if (!(Pressure(bo, lo) >= 0.05)) return Edges[bo.strName] = stock;
                for (int i = 0; i < 40; i++)
                {
                    double mid = 0.5 * (lo + hi);
                    if (Pressure(bo, mid) >= 0.05) lo = mid; else hi = mid;
                }
                return Edges[bo.strName] = lo / KmPerAU;
            }
        }

        private static readonly Dictionary<string, double> Edges = new Dictionary<string, double>();

        /// <summary>The pressure this far from the centre. At sets it whatever reading it is given to share out, so any layer's gases will do.</summary>
        private static double Pressure(BodyOrbit bo, double km)
        {
            JsonAtmosphere[] a = bo.aAtmospheres;
            int i = 0;
            while (i < a.Length && km > a[i].fMaxAltitude) i++;
            if (i >= a.Length) return 0.0;
            return At(bo, km / KmPerAU, a[i].GetTotalKPA() > 0f ? a[i] : a[Math.Max(0, i - 1)]).GetTotalKPA() * (a[i].GetTotalKPA() > 0f ? 1.0 : 0.0);
        }
    }

    /// <summary>What RealHeights hands the game in place of its own reading: the density is the measured one, whatever the gas mix.</summary>
    internal sealed class RealAirSample : JsonAtmosphere { internal double Density; }

    /// <summary>
    /// RealHeights. BodyOrbit.GetAtmosphereAtDistance is where drag, open rooms, rotors, the AI and the console all read the air.
    /// With RealHeights off its answer is smoothed (SmoothAir). On, it is replaced with the measured pressure and temperature at that height (AirModel), shared out among the
    /// gases as the game mixes them there, or as in its topmost layer with gas above that. Bodies AirModel does not know
    /// (another mod's) keep their own tables. Nothing is written to the bodies, so nothing goes into a save.
    /// </summary>
    [HarmonyPatch(typeof(BodyOrbit), "GetAtmosphereAtDistance")]
    internal static class RealAirPatch
    {
        private const double Breathable = 1e-7;      // kPa: below this open rooms are in vacuum, and only the density counts

        internal static bool On { get { return Plugin.RealHeights != null && Plugin.RealHeights.Value; } }

        private static void Postfix(BodyOrbit __instance, double distance, ref JsonAtmosphere __result)
        {
            try { __result = On ? Real(__instance, distance, __result) : SmoothAir.At(__instance, distance, __result); }
            catch (Exception e) { Report.Once("The air at a height could not be worked out, the game's own is used", e); }
        }

        internal static JsonAtmosphere Real(BodyOrbit bo, double distance, JsonAtmosphere stock)
        {
            JsonAtmosphere[] layers = bo == null ? null : bo.aAtmospheres;
            if (layers == null || layers.Length == 0 || stock == null) return stock;
            AirModel model = AirModel.For(bo.strName);
            if (model == null) return stock;
            AirModel.Sample s = model.At(distance * 149597872.0 - bo.fRadiusKM);
            RealAirSample air = new RealAirSample { fTemp = stock.fTemp, fMicrometeoroidChance = stock.fMicrometeoroidChance, Density = s.Density };
            if (!(s.Pressure > Breathable)) { air.fTemp = 2.72548f; return air; }
            JsonAtmosphere mix = stock;
            float total = mix.GetTotalKPA();
            for (int i = layers.Length - 1; i >= 0 && !(total > 0f); i--)
            {
                mix = layers[i];
                total = mix == null ? 0f : mix.GetTotalKPA();
            }
            if (!(total > 0f)) return stock;
            float k = (float)(s.Pressure / total);
            air.fTemp = (float)s.Temp;
            air.fCO2 = mix.fCO2 * k; air.fCH4 = mix.fCH4 * k; air.fNH3 = mix.fNH3 * k; air.fN2 = mix.fN2 * k;
            air.fH2SO4 = mix.fH2SO4 * k; air.fO2 = mix.fO2 * k; air.fH2O = mix.fH2O * k; air.fH2 = mix.fH2 * k;
            air.fHe2 = mix.fHe2 * k; air.fCO = mix.fCO * k; air.fSmoke = mix.fSmoke * k;
            return air;
        }
    }

    /// <summary>RealHeights: the measured density, for drag and lift.</summary>
    [HarmonyPatch(typeof(GasContainer), "GetGasDensity", new Type[] { typeof(JsonAtmosphere) })]
    internal static class RealDensityPatch
    {
        private static bool Prefix(JsonAtmosphere jAtmo, ref double __result)
        {
            RealAirSample air = jAtmo as RealAirSample;
            if (air == null) return true;
            __result = air.Density;
            return false;
        }
    }

    /// <summary>
    /// RealHeights: where a coasting ship comes off its fixed orbit, and the lowest one it is given. The game takes 0.05 kPa,
    /// which in real air is far below where a ship at orbital speed is already slowing, and a ship held to an orbit feels
    /// no drag. So the edge is where the air first counts.
    /// </summary>
    [HarmonyPatch(typeof(BodyOrbit), "RadiusAtmo", MethodType.Getter)]
    internal static class RealAirEdgePatch
    {
        private static readonly Dictionary<string, double> Edges = new Dictionary<string, double>();

        private static void Postfix(BodyOrbit __instance, ref double __result)
        {
            __result = RealAirPatch.On ? Edge(__instance, __result) : SmoothAir.Edge(__instance, __result);
        }

        internal static double Edge(BodyOrbit bo, double stock)
        {
            if (bo.strName == null || bo.aAtmospheres == null || bo.aAtmospheres.Length == 0) return stock;
            AirModel model = AirModel.For(bo.strName);
            if (model == null) return stock;
            double km;
            lock (Edges)
                if (!Edges.TryGetValue(bo.strName, out km)) Edges[bo.strName] = km = model.FeltBelow();
            return (bo.fRadiusKM + km) / 149597872.0;
        }
    }

    /// <summary>For other mods: where a body's air ends, while RealHeights is on.</summary>
    public static class AirTop
    {
        /// <summary>The top of this body's air as a distance from its centre, km. 0 when RealHeights is off or does not know the body.</summary>
        public static double Km(BodyOrbit bo)
        {
            if (!RealAirPatch.On || bo == null || bo.aAtmospheres == null || bo.aAtmospheres.Length == 0) return 0.0;
            AirModel model = AirModel.For(bo.strName);
            return model == null ? 0.0 : bo.fRadiusKM + model.Below(AirModel.Thin);
        }
    }

    /// <summary>
    /// RealHeights: the band of air the nav map draws round a planet. The game draws one ring for each layer of the planet's own
    /// table, shaded by density. While it does, it is given rings of the real air, one for each tenfold drop in density, up to
    /// AirTop. Layers with micrometeoroids (Earth's) keep their own ring. The planet's own table is put back straight after.
    /// </summary>
    [HarmonyPatch(typeof(GUIOrbitDraw), "AddOrbital")]
    internal static class MapAirPatch
    {
        private static void Prefix(BodyOrbit bo, out JsonAtmosphere[] __state)
        {
            __state = null;
            if (!RealAirPatch.On || bo == null || bo.aAtmospheres == null) return;
            try
            {
                JsonAtmosphere[] rings = Rings(bo.strName, bo.fRadiusKM, bo.aAtmospheres);
                if (rings == null) return;
                __state = bo.aAtmospheres;
                bo.aAtmospheres = rings;
            }
            catch (Exception e) { Report.Once("Real air could not be drawn on the nav map", e); }
        }

        private static void Finalizer(BodyOrbit bo, JsonAtmosphere[] __state)
        {
            if (__state != null) bo.aAtmospheres = __state;
        }

        internal static JsonAtmosphere[] Rings(string body, double radiusKm, JsonAtmosphere[] own)
        {
            AirModel model = AirModel.For(body);
            if (model == null || own.Length == 0) return null;
            List<JsonAtmosphere> rings = new List<JsonAtmosphere>();
            double low = 0.0, dense = model.At(0.0).Density;
            for (double edge = Math.Pow(10.0, Math.Ceiling(Math.Log10(dense)) - 1.0); edge > AirModel.Thin * 0.5; edge /= 10.0)
            {
                double high = model.Below(edge);
                if (!(high > low)) continue;
                rings.Add(new RealAirSample { strName = "Real" + rings.Count, fMaxAltitude = (float)(radiusKm + high), Density = model.At(0.5 * (low + high)).Density });
                low = high;
            }
            double top = radiusKm + low;
            foreach (JsonAtmosphere a in own)
                if (a != null && a.fMaxAltitude > top) rings.Add(new RealAirSample { strName = a.strName, fMaxAltitude = a.fMaxAltitude, fMicrometeoroidChance = a.fMicrometeoroidChance });
            return rings.ToArray();
        }
    }

    /// <summary>Rotors in thin air (Rotors.Power). The game's figure is the outside pressure over 100 kPa, from 0 to 1.5.</summary>
    [HarmonyPatch(typeof(Ship), "CurrentRotorEfficiency", MethodType.Getter)]
    internal static class RotorThinAirPatch
    {
        private static void Postfix(ref float __result)
        {
            __result = (float)AirModel.Rotor(__result, Rotors.Power);
        }
    }

    /// <summary>
    /// A room's structure: its walls, deck and fittings, with one temperature and far more heat
    /// capacity than the air. The temperature is kept in the game's own solid-temperature stat on
    /// the room.
    /// </summary>
    internal static class RoomThermal
    {
        public const string StructureStat = "StatSolidTemp";
        private const string Total = "StatGasMolTotal";
        private const double WallArea = 0.64;       // one wall tile: 0.4 m wide by 1.6 m high
        private const double DeckArea = 0.32;       // one floor tile, deck plus overhead: 2 x 0.4 m x 0.4 m
        private const double SpaceTemp = 3.0;

        internal class RoomGeo
        {
            public int Boundary, Exterior;
            public readonly Dictionary<string, int> Shared = new Dictionary<string, int>();
        }

        internal struct Face
        {
            public float X, Y;          // the outer wall tile
            public int NX, NY;          // which way the face looks
            public string Room;
        }

        internal class ShipGeo
        {
            public bool Dirty = true;       // survey needed: first sight, or rooms, plan or docking changed
            public int Rooms = -1;
            public int Surveys;
            public readonly List<Face> Faces = new List<Face>();
            public readonly Dictionary<string, double> SunArea = new Dictionary<string, double>();
            public int FaceHash, LitHash;
            public double LitAngle = 1000.0, SunAngle, SunFlux, SunDistance, SunEpoch = -1.0;
            public string SunNote = "";
            public readonly Dictionary<string, RoomGeo> Geo = new Dictionary<string, RoomGeo>();
            public readonly Dictionary<string, Room> ById = new Dictionary<string, Room>();
        }

        internal static readonly ConditionalWeakTable<Ship, ShipGeo> Ships = new ConditionalWeakTable<Ship, ShipGeo>();
        private static readonly List<string> Ids = new List<string>();

        // Which walls bound which rooms. The game already records, on every wall and door tile,
        // the sealed rooms that touch it: one room means the other side is space, two means a
        // shared wall. Rebuilt only when the hull changes (see the survey hooks) or the room count does.
        private static ShipGeo Geometry(Ship ship)
        {
            ShipGeo g = Ships.GetOrCreateValue(ship);
            int rooms = ship.aRooms != null ? ship.aRooms.Count : 0;
            if (!g.Dirty && rooms == g.Rooms) return g;
            g.Dirty = false;
            g.Surveys++;
            g.Rooms = rooms;
            g.Geo.Clear();
            g.ById.Clear();
            g.Faces.Clear();
            int hash = 17;
            if (ship.aRooms != null)
                foreach (Room r in ship.aRooms)
                    if (r != null && r.CO != null) g.ById[r.CO.strID] = r;
            if (ship.aTiles == null) return g;
            foreach (Tile tile in ship.aTiles)
            {
                if (tile == null || !(tile.IsWall || tile.IsPortal) || tile.aAdjRooms == null || tile.aAdjRooms.Count == 0) continue;
                Ids.Clear();
                foreach (string id in tile.aAdjRooms)
                    if (id != null && !Ids.Contains(id)) Ids.Add(id);
                foreach (string id in Ids)
                {
                    RoomGeo rg = Get(g, id);
                    rg.Boundary++;
                    if (Ids.Count == 1)
                    {
                        rg.Exterior++;
                        // Faces of this outer wall that look out on open space.
                        if (tile.tf != null)
                        {
                            Vector3 at = tile.tf.position;
                            for (int d = 0; d < 4; d++)
                            {
                                Tile beyond = ship.GetTileAtWorldCoords1(at.x + DirX[d], at.y + DirY[d], true);
                                if (beyond != null && beyond.IsShipTileOrSub) continue;
                                g.Faces.Add(new Face { X = at.x, Y = at.y, NX = DirX[d], NY = DirY[d], Room = id });
                                unchecked { hash = hash * 31 + Mathf.RoundToInt(at.x) * 7919 + Mathf.RoundToInt(at.y) * 104729 + d; }
                            }
                        }
                        continue;
                    }
                    foreach (string other in Ids)
                    {
                        if (other == id) continue;
                        int count;
                        rg.Shared.TryGetValue(other, out count);
                        rg.Shared[other] = count + 1;
                    }
                }
            }
            g.FaceHash = hash;
            return g;
        }

        private static readonly int[] DirX = { 1, 0, -1, 0 };
        private static readonly int[] DirY = { 0, 1, 0, -1 };

        /// <summary>The hull has changed: survey this ship again next time it is needed.</summary>
        internal static void Invalidate(Ship ship)
        {
            Resurvey(ship);
            Radiators.Changed(ship);
        }

        private static void Resurvey(Ship ship)
        {
            ShipGeo g;
            if (ship != null && Ships.TryGetValue(ship, out g)) g.Dirty = true;
        }

        /// <summary>
        /// The same, and a new survey for everything docked to it, since each can face or shade the others. Their own parts
        /// have not changed; the radiators look at the numbers of the whole group.
        /// </summary>
        internal static void InvalidateGroup(Ship ship)
        {
            if (ship == null) return;
            Invalidate(ship);
            try
            {
                IReadOnlyList<Ship> docked = ship.GetAllDockedShips();
                if (docked != null)
                    for (int i = 0; i < docked.Count; i++) Resurvey(docked[i]);
            }
            catch (Exception) { }
        }

        private static RoomGeo Get(ShipGeo g, string id)
        {
            RoomGeo rg;
            if (!g.Geo.TryGetValue(id, out rg)) g.Geo[id] = rg = new RoomGeo();
            return rg;
        }

        /// <summary>
        /// What a bare hull settles to in sunlight at this ship's distance from the sun: a grey body
        /// lit on one side and radiating all round, 278 K at 1 AU, falling with the square root of
        /// distance. Eclipses are ignored: they pass too quickly to cool a hull through.
        /// </summary>
        public static double Ambient(Ship ship)
        {
            try
            {
                if (ship != null)
                {
                    ShipGeo g = Ships.GetOrCreateValue(ship);
                    if (g.SunEpoch < 0.0) Sun.Update(ship, g, 0.0);
                    if (g.SunDistance > 0.01)
                        return Math.Max(3.0, Math.Pow(Sun.FluxAtOneAU / (4.0 * Heat.Sigma), 0.25) / Math.Sqrt(g.SunDistance));
                }
            }
            catch (Exception) { }
            return Plugin.HullTemp.Value;
        }

        /// <summary>The room's structure temperature, starting from its air temperature the first time.</summary>
        public static double StructureTemp(CondOwner roomCo)
        {
            double t = roomCo.GetCondAmount(StructureStat);
            if (t > 1.0) return t;
            t = roomCo.GetCondAmount("StatGasTemp");
            if (!(t > 50.0)) t = Ambient(roomCo.ship);
            roomCo.SetCondAmount(StructureStat, t);
            return t;
        }

        /// <summary>Heat capacity of the room's structure, J / K.</summary>
        public static double StructureCapacity(Room room, Ship ship)
        {
            int tiles = room.aTiles != null ? room.aTiles.Count : 0;
            RoomGeo rg;
            int boundary = Geometry(ship).Geo.TryGetValue(room.CO.strID, out rg) ? rg.Boundary : 0;
            return Math.Max(1.0, Plugin.StructureHeat.Value * 1000.0 * (tiles + 0.5 * boundary));
        }

        /// <summary>One thermal step for a room: air with structure, structure with neighbours, hull to space.</summary>
        public static void Step(GasContainer gc, CondOwner co, double dt)
        {
            Ship ship = co.ship;
            ShipGeo g = Geometry(ship);
            Room room;
            if (!g.ById.TryGetValue(co.strID, out room) || room == null || room.Void || room.aTiles == null) return;
            int tiles = room.aTiles.Count;
            if (tiles <= 0) return;
            RoomGeo rg = Get(g, co.strID);

            double structure = StructureTemp(co);
            double capacity = StructureCapacity(room, ship);

            // Air with structure: convection over the deck, overhead and walls.
            double n;
            gc.mapGasMols1.TryGetValue(Total, out n);
            double air = co.GetCondAmount("StatGasTemp") + gc.fDGasTemp;
            double pressure = co.GetCondAmount("StatGasPressure");
            if (n > 1e-6 && air > 1.0 && pressure > 0.0)
            {
                double inside = tiles * DeckArea + rg.Boundary * WallArea;
                double q = Heat.Exchange(structure, capacity, air, n * Heat.Cv, Heat.Convection(pressure) * inside, dt);
                gc.fDGasTemp += q / (n * Heat.Cv);
                structure -= q / capacity;
            }

            // Hull to space: outer walls, and the deck and overhead if counted as hull.
            double outside = rg.Exterior * WallArea + (Plugin.DecksRadiate.Value ? tiles * DeckArea : 0.0);
            double emittance = Mathf.Clamp01(Plugin.HullEmittance.Value);
            // Inside an atmosphere it radiates to the sky it can see, not to deep space, and trades heat
            // with the air through insulation that was made for vacuum.
            Outside.State sky = Outside.For(ship);
            double sink = sky.Any ? sky.Skin : SpaceTemp;
            if (outside > 0.0 && emittance > 0.0)
            {
                double conductance = Heat.Radiative(emittance, structure, sink) * outside;
                structure += (sink - structure) * (1.0 - Math.Exp(-conductance * dt / capacity));
            }
            if (sky.Any && outside > 0.0 && sky.Film > 0.0)
            {
                double wall = Plugin.HullAirU.Value * Math.Min(1.0, sky.Pressure / Heat.Atmosphere);
                if (wall > 0.0)
                {
                    double through = 1.0 / (1.0 / wall + 1.0 / sky.Film) * outside;
                    structure += (sky.Driving - structure) * (1.0 - Math.Exp(-through * dt / capacity));
                }
            }

            // Sunlight on outer walls. The insulation that limits heat loss limits the gain the same way.
            if (Plugin.SunEnabled.Value && emittance > 0.0)
            {
                Sun.Update(ship, g, co.Clock.Epoch);
                double lit;
                if (g.SunFlux > 0.0 && g.SunArea.TryGetValue(co.strID, out lit) && lit > 0.0)
                    structure += emittance * Plugin.SolarRatio.Value * g.SunFlux * lit * dt / capacity;
            }

            // Shared walls: conduction to each neighbour's structure. Each pair is handled once,
            // by whichever room has the lower id.
            double u = Plugin.InteriorWallU.Value;
            if (u > 0.0)
            {
                foreach (KeyValuePair<string, int> shared in rg.Shared)
                {
                    if (string.CompareOrdinal(co.strID, shared.Key) >= 0) continue;
                    Room other;
                    if (!g.ById.TryGetValue(shared.Key, out other) || other == null || other.Void || other.CO == null) continue;
                    double otherT = StructureTemp(other.CO);
                    double otherCapacity = StructureCapacity(other, ship);
                    double q = Heat.Exchange(structure, capacity, otherT, otherCapacity, u * shared.Value * WallArea, dt);
                    structure -= q / capacity;
                    other.CO.SetCondAmount(StructureStat, otherT + q / otherCapacity);
                }
            }

            if (double.IsNaN(structure) || structure < SpaceTemp) structure = SpaceTemp;
            co.SetCondAmount(StructureStat, structure);
        }
    }

    [HarmonyPatch(typeof(Powered), "Run")]
    internal static class PoweredRunPatch
    {
        private static void Postfix(Powered __instance)
        {
            try
            {
                if (Plugin.BatteriesEnabled.Value) BatteryThermal.Step(__instance);
                if (Plugin.AntennasEnabled.Value) AntennaPanel.Ensure(__instance.co);
            }
            catch (Exception e)
            {
                Report.Once("Battery or antenna panel step failed", e);
            }
        }
    }

    /// <summary>
    /// Every device's power use passes through here. Antennas are cut to what the link needs, idle
    /// heaters and coolers to a trickle, and what installed equipment draws is added to its room as heat.
    /// </summary>
    [HarmonyPatch(typeof(Powered), "UsePower")]
    internal static class PowerUsePatch
    {
        private static readonly System.Reflection.MethodInfo ShutDown = AccessTools.Method(typeof(Powered), "ShutDown");

        private static bool Prefix(Powered __instance, CondOwner coUs, ref double fAmount, double ___fUpdateLast)
        {
            if (!(fAmount > 0.0) || coUs == null) return true;
            try
            {
                // After a time skip the game charges the whole gap in one go. The electricity is still
                // charged, but no heat is given: the ship's thermal state is taken to have held steady.
                bool skip = coUs.Clock != null && coUs.Clock.Epoch - ___fUpdateLast > 5.0;
                if (!CoolerPatch.TopUp)
                {
                    // Too hot to run: the device drops out exactly as the game drops one that has lost power,
                    // and is not let back on until the room has cooled.
                    if (!skip && ShutDown != null && Equipment.TooHot(__instance, coUs, fAmount))
                    {
                        ShutDown.Invoke(__instance, new object[] { coUs });
                        return false;
                    }
                    fAmount = Equipment.Adjust(__instance, coUs, fAmount, skip);
                }
            }
            catch (Exception e)
            {
                Report.Once("Equipment power step failed", e);
            }
            if (fAmount > 0.0 && Plugin.LogEnabled.Value) Recorder.Drew(coUs, fAmount);
            return true;
        }
    }

    /// <summary>Equipment heat, antenna power and idle draw.</summary>
    internal static class Equipment
    {
        private const string Total = "StatGasMolTotal";
        private const double AtcRangeAU = 0.06684587;        // the game's own limit for traffic control

        internal class Info
        {
            public bool Checked, Antenna, Skip, Installed, Primary;
            public bool Mechanical;       // louvres and the like: nothing in them for heat to hurt
            public bool Critical;         // flight and life support: built to a higher rating
            public bool Gym;              // treadmill or strength trainer
            public GasPump[] Pumps;       // scrubbers and air pumps: the parts that say whether it is doing anything
            public double Watts;
            public Room Room;
            public double RoomEpoch = -1e30;
            public double CasingEpoch = -1e30;
        }
        private class Sender { public string Id; public double Epoch; }

        internal static readonly ConditionalWeakTable<CondOwner, Info> Infos = new ConditionalWeakTable<CondOwner, Info>();
        private static readonly Dictionary<string, Sender> Senders = new Dictionary<string, Sender>();
        // Heat given to each room, for the readings and the log.
        private static readonly Dictionary<string, double> Acc = new Dictionary<string, double>();
        internal static readonly Dictionary<string, double> Watts = new Dictionary<string, double>();
        private static double rolled = -1.0;
        internal static double AtcKm = -1.0, AntennaWatts;

        internal static double Adjust(Powered pwr, CondOwner co, double kWh, bool skip)
        {
            if (co.ship == null || co.tf == null) return kWh;
            Info info = Classify(co);
            double rated = pwr != null && pwr.jsonPI != null ? pwr.jsonPI.fAmount * 3.6e6 : 0.0;      // watts

            if (info.Antenna)
            {
                if (!Plugin.AntennasEnabled.Value || !(rated > 0.0)) return kWh;
                double now = StarSystem.fEpoch;
                string key = co.ship.strRegID ?? "";
                Sender sender;
                if (!Senders.TryGetValue(key, out sender)) { sender = new Sender { Id = co.strID, Epoch = now }; Senders[key] = sender; }
                if (sender.Id == co.strID || now - sender.Epoch > 5.0 || now < sender.Epoch) { sender.Id = co.strID; sender.Epoch = now; }
                double standby = Math.Min(rated, Plugin.AntennaStandby.Value);
                double watts = standby;
                info.Primary = sender.Id == co.strID;
                if (info.Primary)
                {
                    double frac = 1.0;
                    CondOwner crew = CrewSim.GetSelectedCrew();
                    bool mine = crew != null && crew.ship == co.ship;
                    Ship atc = AIShipManager.ShipATCLast;
                    if (atc != null && atc.objSS != null && co.ship.objSS != null)
                    {
                        double d = co.ship.objSS.GetDistance(atc.objSS);
                        frac = Math.Min(1.0, Plugin.AntennaMargin.Value * (d / AtcRangeAU) * (d / AtcRangeAU));
                        if (mine) AtcKm = d * 149597872.0;
                    }
                    watts = standby + (rated - standby) * frac;
                    if (mine) AntennaWatts = watts;
                }
                info.Watts = watts;
                kWh *= watts / rated;
                if (!skip && Plugin.AntennaIndoor.Value > 0f && !(co.ship.objSS != null && co.ship.objSS.bIsBO)) Give(NearRoom(co, info), co.ship, kWh * 3.6e6 * Plugin.AntennaIndoor.Value);
                return kWh;
            }

            CoolerPatch.Reading hvac;
            if (CoolerPatch.Readings.TryGetValue(co, out hvac))
            {
                double worked = hvac.SkipSeconds, drew = hvac.SkipKwh, asked = kWh;
                hvac.SkipSeconds = hvac.SkipKwh = 0.0;
                // A heater or cooler that is switched on but has nothing to do.
                if (rated > 0.0 && !(hvac.Electric > 0.0)) kWh *= Math.Min(1.0, Plugin.IdleDraw.Value / rated);
                // The gap a time skip leaves: by what it did through the skip, not by what it is doing at the end of it.
                if (skip && worked > 0.0 && rated > 0.0)
                {
                    double gap = asked * 3.6e6 / rated;
                    kWh = Exchange.Charge(gap, drew, worked, kWh / gap);
                }
                return kWh;
            }

            // A vent is a sensor and a louvre: it draws a few watts, not an air pump's worth.
            if (info.Mechanical && rated > Plugin.VentDraw.Value) kWh *= Plugin.VentDraw.Value / rated;

            // A scrubber or air pump that is switched on but has nothing to do: waiting on its sensor, or with
            // nothing to move. The game charges the full rate all the time; here it idles, as heaters and coolers do.
            if (rated > Plugin.IdleDraw.Value && info.Pumps != null && info.Pumps.Length > 0 && _pumped != null && _pumpedAir != null && co.Clock != null)
            {
                double last = 0.0;
                foreach (GasPump pump in info.Pumps)
                    if (pump != null) last = Math.Max(last, Math.Max(_pumped(pump), _pumpedAir(pump)));
                double since = co.Clock.Epoch - last;
                if (since > 5.0 || since < 0.0)
                {
                    bool scrubber = co.strName != null && co.strName.IndexOf("AtmoScrubber", StringComparison.Ordinal) >= 0;
                    kWh *= scrubber ? Math.Max(Plugin.ScrubberIdle.Value, Math.Min(1.0, Plugin.IdleDraw.Value / rated)) : Plugin.IdleDraw.Value / rated;
                }
            }

            // Exercise machines: the game charges one in use as much as a heater. The machine draws far less;
            // the heat in the room is mostly the person on it.
            double sweat = 0.0;
            if (info.Gym && rated > 0.0 && co.strName != null && co.strName.IndexOf("Active", StringComparison.Ordinal) >= 0)
            {
                double seconds = kWh * 3.6e6 / rated;
                double draw = co.strName.IndexOf("Treadmill", StringComparison.Ordinal) >= 0 ? Plugin.TreadmillDraw.Value : Plugin.TrainerDraw.Value;
                if (rated > draw) kWh *= draw / rated;
                sweat = Plugin.ExertionHeat.Value * seconds;      // joules
            }

            // Compatibility, Ship's Water: its recycler is left switched on at its full 5.8 kW whether or not
            // it has water to treat, since the mod tracks "running" itself and the game only knows on and off.
            // While it is not running it idles, as a heater or cooler with nothing to do does.
            if (rated > Plugin.IdleDraw.Value && co.HasCond("IsWaterRecycler") && !co.HasCond("IsWaterRecyclerRunning"))
                kWh *= Plugin.IdleDraw.Value / rated;

            // A cooling head another mod has put on a vessel draws what it is using (TankJackets).
            kWh = TankJackets.Draw(co, rated, kWh);

            if (!skip) Wear(pwr, co, info, kWh);


            // Stations are left alone: they are assumed to have their own cooling plant.
            bool station = co.ship.objSS != null && co.ship.objSS.bIsBO;
            if (!skip && Plugin.EquipmentEnabled.Value && info.Installed && !info.Skip && !station && rated <= Plugin.EquipmentLargest.Value)
                Give(OwnRoom(co, info), co.ship, kWh * 3.6e6 * Plugin.EquipmentShare.Value + sweat);
            return kWh;
        }

        /// <summary>
        /// The game marks a few devices (scrubbers among them) as a surface at 800 C and warms the room by
        /// what such a plate would radiate, on a signal that has nothing to do with whether the device is
        /// running. Where the electricity a device draws already goes into its room here, that rule is
        /// dropped and the casing shows a temperature that follows the room and the load.
        /// True when this device is handled here and the game's rule should not run.
        /// </summary>
        internal static bool Casing(CondOwner co)
        {
            if (!Plugin.EquipmentEnabled.Value || co == null || co.ship == null || co.tf == null || co.HasCond("IsHeater")) return false;
            Powered pwr = co.Pwr;
            double rated = pwr != null && pwr.jsonPI != null ? pwr.jsonPI.fAmount * 3.6e6 : 0.0;
            if (!(rated > 0.0) || rated > Plugin.EquipmentLargest.Value) return false;
            Info info = Classify(co);
            if (!info.Installed || info.Skip || info.Antenna) return false;
            if (co.ship.objSS != null && co.ship.objSS.bIsBO) return false;          // stations keep the game's rule, as they do for equipment heat
            double now = StarSystem.fEpoch;
            if (now - info.CasingEpoch < 2.0 && now >= info.CasingEpoch) return true;
            info.CasingEpoch = now;
            double around = Around(co, info);
            if (around > 1.0)
            {
                double rise = co.HasCond("IsPowered") && !co.HasCond("IsOff") ? Math.Min(40.0, rated / 100.0) : 0.0;
                co.SetCondAmount("StatSolidTemp", around + rise);
            }
            return true;
        }

        private static readonly AccessTools.FieldRef<GasPump, double> _pumped = PumpField("_lastActivePump"), _pumpedAir = PumpField("_lastActivePumpAir");
        private static AccessTools.FieldRef<GasPump, double> PumpField(string name)
        {
            try { return AccessTools.Field(typeof(GasPump), name) != null ? AccessTools.FieldRefAccess<GasPump, double>(name) : null; }
            catch (Exception) { return null; }
        }

        private static readonly string[] CriticalNames = { "StationNav", "RCSDistro", "HeavyLiftRotor" };

        private static Info Classify(CondOwner co)
        {
            Info info = Infos.GetOrCreateValue(co);
            if (!info.Checked)
            {
                info.Checked = true;
                string name = co.strName ?? "";
                info.Antenna = co.HasCond("IsAntennaXPDR");
                info.Installed = co.HasCond("IsInstalled");
                info.Mechanical = name.IndexOf("ItmVent", StringComparison.Ordinal) >= 0;
                info.Pumps = co.GetComponents<GasPump>();
                info.Gym = name.IndexOf("ItmTreadmill", StringComparison.Ordinal) >= 0 || name.IndexOf("ItmStrengthTrainer", StringComparison.Ordinal) >= 0;
                info.Critical = co.HasCond("IsNavStation") || co.HasCond("IsPowerObjective");
                foreach (string part in CriticalNames)
                    if (name.IndexOf(part, StringComparison.Ordinal) >= 0) info.Critical = true;
                info.Skip = co.HasCond("IsPowerStorage") || co.HasCond("IsFusionCoreModule")
                    || name.IndexOf("Fusion", StringComparison.Ordinal) >= 0 || name.IndexOf("Reactor", StringComparison.Ordinal) >= 0;
            }
            return info;
        }

        /// <summary>Whether a hot room applies to this device at all: real, running, heat-making equipment aboard a ship.</summary>
        private static bool Suffers(Powered pwr, CondOwner co, Info info, out double rated)
        {
            rated = pwr != null && pwr.jsonPI != null ? pwr.jsonPI.fAmount * 3.6e6 : 0.0;
            if (!Plugin.HotEquipment.Value || co.ship == null || co.tf == null) return false;
            if (!info.Installed || info.Skip || info.Antenna || info.Mechanical) return false;
            if (rated < Plugin.HotSmallest.Value || CoolerPatch.Readings.TryGetValue(co, out _)) return false;
            return !(co.ship.objSS != null && co.ship.objSS.bIsBO);
        }

        /// <summary>The temperature a device sits in: the room's air, or its walls and deck where there is no air.</summary>
        private static double Around(CondOwner co, Info info)
        {
            Room room = OwnRoom(co, info);
            if (room == null || room.Void || room.CO == null) return 0.0;
            bool air = room.CO.GetCondAmount("StatGasPressure") > 1.0;
            return air || !Plugin.WallsEnabled.Value ? room.CO.GetCondAmount("StatGasTemp") : RoomThermal.StructureTemp(room.CO);
        }

        /// <summary>True while the device must stay off: its room is at the trip temperature, or it has tripped and the room has not yet cooled 10 degrees.</summary>
        internal static bool TooHot(Powered pwr, CondOwner co, double kWh)
        {
            Info info = Classify(co);
            double rated;
            if (!Suffers(pwr, co, info, out rated)) return false;
            double t = Around(co, info), trip = Plugin.HotTripTemp.Value + (info.Critical ? Plugin.HotCritical.Value : 0f);
            if (!(t > 1.0)) return false;
            bool running = co.HasCond("IsPowered");
            if (running ? t < trip : t < trip - 10.0) return false;
            if (running)
            {
                CondOwner crew = CrewSim.GetSelectedCrew();
                if (crew != null && crew.ship == co.ship)
                    crew.LogMessage(co.strNameFriendly + " has shut down: the compartment is too hot for it.", "Bad", co.strID);
            }
            return true;
        }

        /// <summary>Wear from running hot: nothing at WearTemp, rising evenly to WearPerHour at TripTemp.</summary>
        private static void Wear(Powered pwr, CondOwner co, Info info, double kWh)
        {
            double rated;
            if (!Suffers(pwr, co, info, out rated) || !(rated > 0.0)) return;
            double margin = info.Critical ? Plugin.HotCritical.Value : 0f;
            double low = Plugin.HotWearTemp.Value + margin, high = Math.Max(low + 1.0, Plugin.HotTripTemp.Value + margin);
            double t = Around(co, info);
            if (!(t > low)) return;
            double max = co.GetCondAmount("StatDamageMax");
            if (!(max > 0.0)) return;
            double seconds = Math.Min(60.0, kWh * 3.6e6 / rated);
            double share = Math.Min(1.0, (t - low) / (high - low));
            double damage = max * Plugin.HotWearRate.Value * share * seconds / 3600.0;
            if (damage > 0.0) co.AddCondAmount("StatDamage", damage);
        }

        private static Room OwnRoom(CondOwner co, Info info)
        {
            double now = StarSystem.fEpoch;
            if (now - info.RoomEpoch > 30.0 || now < info.RoomEpoch)
            {
                info.RoomEpoch = now;
                info.Room = co.ship.GetRoomAtWorldCoords1(co.tf.position, false);
            }
            return info.Room;
        }

        /// <summary>The sealed room an outside-mounted device backs onto, if any, within three tiles.</summary>
        private static Room NearRoom(CondOwner co, Info info)
        {
            double now = StarSystem.fEpoch;
            if (now - info.RoomEpoch > 30.0 || now < info.RoomEpoch)
            {
                info.RoomEpoch = now;
                info.Room = null;
                Vector2 at = co.tf.position;
                for (int step = 0; step <= 3 && info.Room == null; step++)
                    for (int d = 0; d < (step == 0 ? 1 : 8) && info.Room == null; d++)
                    {
                        float dx = d == 0 || d == 4 || d == 5 ? 1f : (d == 1 || d == 6 || d == 7 ? -1f : 0f);
                        float dy = d == 2 || d == 4 || d == 6 ? 1f : (d == 3 || d == 5 || d == 7 ? -1f : 0f);
                        Room room = co.ship.GetRoomAtWorldCoords1(new Vector2(at.x + dx * step, at.y + dy * step), false);
                        if (room != null && !room.Void && room.CO != null) info.Room = room;
                    }
            }
            return info.Room;
        }

        /// <summary>Puts heat into a sealed room: its air, or its structure when there is no air.</summary>
        internal static void Give(Room room, Ship ship, double joules)
        {
            if (!(joules > 0.0) || room == null || room.Void || room.CO == null || room.CO.GasContainer == null) return;
            GasContainer gc = room.CO.GasContainer;
            double n;
            gc.mapGasMols1.TryGetValue(Total, out n);
            if (n > 1e-6 && room.CO.GetCondAmount("StatGasPressure") > 1.0) gc.fDGasTemp += joules / (n * Heat.Cv);
            else if (Plugin.WallsEnabled.Value)
                room.CO.SetCondAmount(RoomThermal.StructureStat, RoomThermal.StructureTemp(room.CO) + joules / RoomThermal.StructureCapacity(room, ship));
            else return;
            string id = room.CO.strID;
            if (id == null) return;
            double had;
            Acc.TryGetValue(id, out had);
            Acc[id] = had + joules;
        }

        /// <summary>Turns the heat given over the last few seconds into watts per room.</summary>
        internal static void Roll()
        {
            double now = StarSystem.fEpoch;
            if (rolled < 0.0 || now < rolled) { rolled = now; Acc.Clear(); return; }
            double dt = now - rolled;
            if (dt < 5.0) return;
            rolled = now;
            Watts.Clear();
            foreach (KeyValuePair<string, double> kv in Acc) Watts[kv.Key] = kv.Value / dt;
            Acc.Clear();
        }
    }

    /// <summary>
    /// Debug aid, running only while the debug log is on. If the game stops drawing frames for
    /// twenty seconds, writes what every thread was doing at that moment to
    /// BepInEx\AdAsperaStall.txt, so a freeze leaves something to read. Changes nothing in the game.
    /// </summary>
    internal static class Watchdog
    {
        private const long Limit = 20000;       // milliseconds without a frame
        private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
        private static long last;
        private static volatile bool watching;
        private static System.Threading.Thread thread, main;

        internal static void Beat()
        {
            System.Threading.Interlocked.Exchange(ref last, Clock.ElapsedMilliseconds);
            watching = Plugin.LogEnabled.Value;
            if (!watching || thread != null) return;
            main = System.Threading.Thread.CurrentThread;
            thread = new System.Threading.Thread(Watch) { IsBackground = true, Name = "AdAspera stall watch" };
            thread.Start();
        }

        private static void Watch()
        {
            bool told = false;
            while (true)
            {
                System.Threading.Thread.Sleep(1000);
                long quiet = Clock.ElapsedMilliseconds - System.Threading.Interlocked.Read(ref last);
                if (quiet < Limit) { told = false; continue; }
                if (told || !watching) continue;
                told = true;
                try { Write(quiet); } catch (Exception) { }
            }
        }

        private static void Write(long quiet)
        {
            var text = new System.Text.StringBuilder();
            text.Append("==== ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append(": no frame for ").Append(quiet / 1000).Append(" s. Ad Aspera ").Append(Plugin.Version).Append('\n');
            try
            {
                MethodInfo all = typeof(System.Threading.Thread).GetMethod("Mono_GetStackTraces", BindingFlags.NonPublic | BindingFlags.Static);
                var traces = all != null ? all.Invoke(null, null) as Dictionary<System.Threading.Thread, System.Diagnostics.StackTrace> : null;
                if (traces == null) text.Append("This runtime cannot report other threads.\n");
                else
                    foreach (KeyValuePair<System.Threading.Thread, System.Diagnostics.StackTrace> kv in traces)
                    {
                        if (kv.Key == System.Threading.Thread.CurrentThread) continue;
                        text.Append("-- thread ").Append(kv.Key.ManagedThreadId).Append(kv.Key == main ? " (main)" : "").Append(' ').Append(kv.Key.Name).Append('\n');
                        text.Append(kv.Value != null ? kv.Value.ToString() : "(nothing)\n");
                    }
            }
            catch (Exception e) { text.Append("Could not read the threads: ").Append(e).Append('\n'); }
            System.IO.File.AppendAllText(System.IO.Path.Combine(Paths.BepInExRootPath, "AdAsperaStall.txt"), text.ToString());
        }
    }

    /// <summary>
    /// Debug log: one JSON line per sample to BepInEx\AdAsperaLog.jsonl, for the ship the selected
    /// crew member is on and anything docked to it. Changes nothing in the game.
    /// </summary>
    internal static class Recorder
    {
        private class Draw { public CondOwner Co; public double KWh; }
        private static readonly Dictionary<string, Draw> Draws = new Dictionary<string, Draw>();
        private static readonly System.Text.StringBuilder B = new System.Text.StringBuilder(8192);
        private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
        private static double last = -1.0;
        private static bool started;
        private const long MaxBytes = 20L * 1024 * 1024;

        private static string File { get { return System.IO.Path.Combine(Paths.BepInExRootPath, "AdAsperaLog.jsonl"); } }

        internal static void Drew(CondOwner co, double kWh)
        {
            string id = co.strID;
            if (id == null) return;
            Draw d;
            if (!Draws.TryGetValue(id, out d)) { d = new Draw { Co = co }; Draws[id] = d; }
            d.KWh += kWh;
        }

        internal static string N(double v) { return double.IsNaN(v) || double.IsInfinity(v) ? "0" : v.ToString("0.###", Inv); }
        internal static string Q(string v)
        {
            if (v == null) return "\"\"";
            return "\"" + v.Replace("\\", "\\\\").Replace("\"", "'").Replace("\n", " ").Replace("\r", " ") + "\"";
        }
        private static string RoomId(Room room)
        {
            if (room == null || room.CO == null) return "none";
            if (room.Void) return "void";
            string id = room.CO.strID;
            return id != null && id.Length > 8 ? id.Substring(0, 8) : (id ?? "none");
        }
        private static string RoomOf(CondOwner co)
        {
            if (co == null || co.ship == null || co.tf == null) return "none";
            return RoomId(co.ship.GetRoomAtWorldCoords1(co.tf.position, false));
        }

        internal static void Tick()
        {
            if (!Plugin.LogEnabled.Value) { if (Draws.Count > 0) Draws.Clear(); last = -1.0; return; }
            double now = StarSystem.fEpoch;
            if (last < 0.0 || now < last) { last = now; Draws.Clear(); return; }
            double dt = now - last;
            if (dt < Plugin.LogInterval.Value) return;
            last = now;

            CondOwner crew = CrewSim.GetSelectedCrew();
            Ship ship = crew != null ? crew.ship : null;
            if (ship == null) { Draws.Clear(); return; }
            IReadOnlyList<Ship> docked = ship.GetAllDockedShips();

            B.Length = 0;
            if (!started)
            {
                started = true;
                B.Append("{\"session\":").Append(Q(DateTime.Now.ToString("s", Inv))).Append(",\"ver\":").Append(Q(Plugin.Version)).Append(",\"cfg\":{");
                bool firstCfg = true;
                foreach (ConfigEntryBase e in Tuner.Entries)
                {
                    if (!firstCfg) B.Append(',');
                    firstCfg = false;
                    B.Append(Q(e.Definition.Section + "." + e.Definition.Key)).Append(':').Append(Q(Convert.ToString(e.BoxedValue, Inv)));
                }
                B.Append("}}\n");
            }

            B.Append("{\"t\":").Append(N(now)).Append(",\"dt\":").Append(N(dt)).Append(",\"ship\":").Append(Q(ship.strRegID))
                .Append(",\"model\":").Append(Q(ship.make + " " + ship.model)).Append(",\"docked\":[");
            if (docked != null)
                for (int i = 0, n = 0; i < docked.Count; i++)
                    if (docked[i] != null) { if (n++ > 0) B.Append(','); B.Append(Q(docked[i].strRegID)); }
            B.Append(']');

            RoomThermal.ShipGeo geo;
            bool haveGeo = RoomThermal.Ships.TryGetValue(ship, out geo);
            B.Append(",\"fps\":").Append(N(Time.unscaledDeltaTime > 0.0001f ? 1.0 / Time.unscaledDeltaTime : 0.0)).Append(",\"bounce\":{\"lamps\":").Append(Bounce.Lamps).Append(",\"rays\":").Append(Bounce.Rays).Append(",\"ms\":").Append(N(Bounce.SurveyMs)).Append('}');
            // Memory, in megabytes: what the game's own code holds, the heap set aside for it, and everything Unity has reserved.
            B.Append(",\"mem\":{\"used\":").Append(N(UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576.0))
                .Append(",\"heap\":").Append(N(UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong() / 1048576.0))
                .Append(",\"all\":").Append(N(UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / 1048576.0)).Append('}');
            {
                Outside.State sky = Outside.For(ship);
                if (sky.Any) B.Append(",\"air\":{\"body\":").Append(Q(sky.Body)).Append(",\"kpa\":").Append(N(sky.Pressure)).Append(",\"temp\":").Append(N(sky.Temp))
                    .Append(",\"speed\":").Append(N(sky.Speed)).Append(",\"felt\":").Append(N(sky.Driving)).Append(",\"skin\":").Append(N(sky.Skin)).Append(",\"film\":").Append(N(sky.Film)).Append('}');
            }
            if (haveGeo) B.Append(",\"sun\":{\"note\":").Append(Q(geo.SunNote)).Append(",\"flux\":").Append(N(geo.SunFlux)).Append(",\"au\":").Append(N(geo.SunDistance)).Append('}');

            B.Append(",\"atc\":{\"km\":").Append(N(Equipment.AtcKm)).Append(",\"antw\":").Append(N(Equipment.AntennaWatts)).Append('}');
            B.Append(",\"crew\":{\"room\":").Append(Q(RoomOf(crew))).Append(",\"body\":").Append(N(crew.GetCondAmount("StatSolidTemp")));
            CrewSunPatch.Reading sun;
            if (CrewSunPatch.Readings.TryGetValue(crew, out sun)) B.Append(",\"note\":").Append(Q(sun.Note)).Append(",\"absorbed\":").Append(N(sun.Absorbed));
            B.Append('}');

            B.Append(",\"rooms\":[");
            if (ship.aRooms != null)
            {
                int n = 0;
                foreach (Room room in ship.aRooms)
                {
                    if (room == null || room.CO == null || room.Void) continue;
                    CondOwner rc = room.CO;
                    double lit = 0.0;
                    if (haveGeo) geo.SunArea.TryGetValue(rc.strID, out lit);
                    if (n++ > 0) B.Append(',');
                    B.Append("{\"id\":").Append(Q(RoomId(room))).Append(",\"tiles\":").Append(room.aTiles != null ? room.aTiles.Count : 0)
                        .Append(",\"air\":").Append(N(rc.GetCondAmount("StatGasTemp"))).Append(",\"kpa\":").Append(N(rc.GetCondAmount("StatGasPressure")))
                        .Append(",\"struct\":").Append(N(rc.GetCondAmount(RoomThermal.StructureStat))).Append(",\"sunm2\":").Append(N(lit));
                    double eqw;
                    Equipment.Watts.TryGetValue(rc.strID ?? "", out eqw);
                    B.Append(",\"eqw\":").Append(N(eqw)).Append('}');
                }
            }
            B.Append(']');

            // What each device asked for since the last sample, as average watts.
            B.Append(",\"dev\":[");
            {
                int n = 0;
                foreach (KeyValuePair<string, Draw> kv in Draws)
                {
                    CondOwner co = kv.Value.Co;
                    if (co == null || co.ship == null) continue;
                    bool ours = co.ship == ship;
                    if (!ours && docked != null)
                        for (int i = 0; i < docked.Count; i++) if (docked[i] == co.ship) { ours = true; break; }
                    if (!ours) continue;
                    if (n++ > 0) B.Append(',');
                    B.Append("{\"n\":").Append(Q(co.strName)).Append(",\"ship\":").Append(Q(co.ship.strRegID)).Append(",\"room\":").Append(Q(RoomOf(co)))
                        .Append(",\"w\":").Append(N(kv.Value.KWh * 3.6e6 / dt)).Append('}');
                }
            }
            B.Append(']');

            // Thermostats, heaters and coolers with their panel settings and links, to trace who is listening to whom.
            B.Append(",\"ctl\":[");
            {
                int n = 0;
                foreach (KeyValuePair<string, Draw> kv in Draws)
                {
                    CondOwner co = kv.Value.Co;
                    if (co == null || co.ship != ship) continue;
                    CoolerPatch.Reading hv;
                    bool thermo = co.HasCond("IsAlarmTemp");
                    if (!thermo && !CoolerPatch.Readings.TryGetValue(co, out hv)) continue;
                    if (n++ > 0) B.Append(',');
                    string id = co.strID ?? "";
                    B.Append("{\"n\":").Append(Q(co.strName)).Append(",\"id\":").Append(Q(id.Length > 8 ? id.Substring(0, 8) : id)).Append(",\"room\":").Append(Q(RoomOf(co)));
                    if (thermo) B.Append(",\"state\":").Append(Q(co.HasCond("IsBlue") ? "cold" : (co.HasCond("IsRed") ? "warm" : "fine")));
                    B.Append(",\"on\":").Append(co.HasCond("IsOverrideOn") ? "\"override on\"" : (co.HasCond("IsOverrideOff") ? "\"override off\"" : "\"auto\""));
                    B.Append(",\"maps\":{");
                    if (co.mapGUIPropMaps != null)
                    {
                        int m = 0;
                        foreach (KeyValuePair<string, Dictionary<string, string>> map in co.mapGUIPropMaps)
                        {
                            if (map.Value == null) continue;
                            foreach (KeyValuePair<string, string> e in map.Value)
                            {
                                if (m++ > 0) B.Append(',');
                                string v = e.Value ?? "";
                                B.Append(Q(map.Key + "." + e.Key)).Append(':').Append(Q(v.Length > 40 ? v.Substring(0, 40) : v));
                            }
                        }
                    }
                    B.Append("}}");
                }
            }
            Draws.Clear();
            B.Append(']');

            B.Append(",\"batt\":[");
            {
                int n = 0;
                for (int i = 0; i < BatteryThermal.Known.Count; i++)
                {
                    Powered p = BatteryThermal.Known[i];
                    if (p == null || p.co == null || p.co.ship != ship) continue;
                    BatteryThermal.State state;
                    if (!BatteryThermal.States.TryGetValue(p, out state)) continue;
                    if (n++ > 0) B.Append(',');
                    B.Append("{\"room\":").Append(Q(RoomOf(p.co))).Append(",\"kwh\":").Append(p.co.GetCondAmount("StatPower").ToString("0.#####", Inv))
                        .Append(",\"max\":").Append(N(p.co.GetCondAmount("StatPowerMax"))).Append(",\"temp\":").Append(N(state.Temp)).Append('}');
                }
            }
            B.Append(']');

            B.Append(",\"hvac\":[");
            {
                int n = 0;
                for (int i = 0; i < CoolerPatch.Known.Count; i++)
                {
                    CondOwner c = CoolerPatch.Known[i];
                    if (c == null || c.ship != ship) continue;
                    CoolerPatch.Reading r;
                    if (!CoolerPatch.Readings.TryGetValue(c, out r)) continue;
                    if (n++ > 0) B.Append(',');
                    B.Append("{\"kind\":").Append(Q(r.IsHeater ? "heater" : "cooler")).Append(",\"n\":").Append(Q(c.strName)).Append(",\"room\":").Append(Q(RoomOf(c)))
                        .Append(",\"note\":").Append(Q(r.Note)).Append(",\"cooling\":").Append(N(r.Cooling)).Append(",\"shed\":").Append(N(r.Shed))
                        .Append(",\"elec\":").Append(N(r.Electric)).Append(",\"hot\":").Append(N(r.HotTemp)).Append(",\"sun\":").Append(N(r.SunLoad)).Append(",\"view\":").Append(N(r.View)).Append(",\"boiled\":").Append(N(r.Boiled)).Append('}');
                }
            }
            B.Append("]}\n");
            Append(B.ToString());
        }

        /// <summary>Adds lines to the log file, starting a fresh file (the old one kept as .old) once it passes 20 MB.</summary>
        internal static void Append(string text)
        {
            string path = File;
            try
            {
                System.IO.FileInfo info = new System.IO.FileInfo(path);
                if (info.Exists && info.Length > MaxBytes)
                {
                    string old = path + ".old";
                    if (System.IO.File.Exists(old)) System.IO.File.Delete(old);
                    System.IO.File.Move(path, old);
                    started = false;
                }
            }
            catch (Exception) { }
            System.IO.File.AppendAllText(path, text);
        }
    }

    /// <summary>
    /// Gives transponder antennas the game's plain on/off control panel, which they lack. The knob
    /// sets the game's own override flag, so an antenna switched off stays off and a backup takes over.
    /// </summary>
    internal static class AntennaPanel
    {
        private const string Action = "GUIAdAsperaAntenna", PanelKey = "Panel A";
        private static readonly ConditionalWeakTable<CondOwner, object> Done = new ConditionalWeakTable<CondOwner, object>();
        private static bool failed;

        internal static void Ensure(CondOwner co)
        {
            if (failed || co == null) return;
            object seen;
            if (Done.TryGetValue(co, out seen)) return;
            Done.Add(co, Done);                       // checked once per item, antenna or not
            try
            {
                if (!co.HasCond("IsAntennaXPDR") || !co.HasCond("IsInstalled") || co.aInteractions == null || co.mapGUIPropMaps == null) return;
                if (!DataHandler.dictInteractions.ContainsKey(Action))
                {
                    JsonInteraction src;
                    if (!DataHandler.dictInteractions.TryGetValue("GUISensor", out src) || src == null) { failed = true; return; }
                    JsonInteraction mine = src.Clone();
                    mine.strName = Action;
                    mine.CTTestThem = "TIsXPDRAnt";       // any installed transponder antenna
                    DataHandler.dictInteractions[Action] = mine;
                }
                if (!co.mapGUIPropMaps.ContainsKey(PanelKey))
                {
                    Dictionary<string, string> map = DataHandler.GetGUIPropMap("SensorUI");
                    if (map == null) { failed = true; return; }
                    map["strTitle"] = "Antenna";
                    map["strFriendlyName"] = "Antenna";
                    co.mapGUIPropMaps[PanelKey] = map;
                }
                if (!co.aInteractions.Contains(Action)) co.aInteractions.Add(Action);
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Could not add the antenna control panel: " + e);
            }
        }
    }


    /// <summary>
    /// A station refill. Battery charge written by the station is not counted as heat. Gas is
    /// delivered conditioned: no compression heating, and each vessel ends up at room temperature
    /// holding no more than its rated pressure at that temperature. (The game fills to rated
    /// pressure at whatever temperature the gas happens to be, so a vessel still cold from being
    /// drained would otherwise be overfilled and go over its rating as it warmed.) A vessel already
    /// over its rating is given nothing and loses nothing.
    /// </summary>
    [HarmonyPatch(typeof(GUIStationRefuel), "OnSubmit")]
    internal static class StationRefuelPatch
    {
        private const string Total = "StatGasMolTotal";
        private const double R = 0.008314;              // kPa m3 / (mol K)
        internal static bool Filling;
        internal static readonly List<GasContainer> Touched = new List<GasContainer>();
        internal static readonly Dictionary<GasContainer, double> Before = new Dictionary<GasContainer, double>();       // moles each held before
        private static readonly List<string> Keys = new List<string>();

        /// <summary>
        /// The game works out what each gas vessel takes as Mathf.Min(its room, what is left), and a vessel over its rating
        /// has less than no room: StationModel.Takes stands in. Only where the amount goes on to AddGasMols: the fuel, reactor
        /// lining and battery rows are left as they are.
        /// </summary>
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            MethodInfo min = AccessTools.Method(typeof(Mathf), "Min", new[] { typeof(float), typeof(float) }), takes = AccessTools.Method(typeof(StationModel), "Takes");
            List<CodeInstruction> all = new List<CodeInstruction>(code);
            int found = 0;
            CodeInstruction last = null;
            foreach (CodeInstruction i in all)
            {
                MethodInfo m = i.operand as MethodInfo;
                if (m == null) continue;
                if (m == min) last = i;
                else if (m.Name == "AddGasMols" && last != null) { last.operand = takes; found++; last = null; }
                else if (m.Name == "AddCondAmount") last = null;
            }
            if (found != 3 && Plugin.Log != null) Plugin.Log.LogWarning("The refuel kiosk's fill has changed: " + found + " of its 3 gas rows are kept from taking gas out of a tank over its rating.");
            return all;
        }

        private static void Prefix()
        {
            BatteryThermal.ExternalFill++;
            Touched.Clear();
            Before.Clear();
            Filling = true;
        }

        private static void Finalizer()
        {
            try
            {
                for (int i = 0; i < Touched.Count; i++) Settle(Touched[i]);
            }
            catch (Exception e)
            {
                Report.Once("Station fill settle failed", e);
            }
            finally
            {
                Touched.Clear();
                Before.Clear();
                Filling = false;
            }
        }

        /// <summary>Room temperature where the vessel stands, never less than the game's standard 293 K.</summary>
        internal static double Reference(CondOwner co)
        {
            double reference = 293.0;
            if (co.ship == null || co.tf == null) return reference;
            Room room = co.ship.GetRoomAtWorldCoords1(co.tf.position, false);
            if (room != null && !room.Void && room.CO != null && room.CO.GetCondAmount("StatGasPressure") > 1.0)
                reference = Math.Max(reference, room.CO.GetCondAmount("StatGasTemp"));
            return reference;
        }

        private static void Settle(GasContainer gc)
        {
            if (gc == null) return;
            CondOwner co = gc.GetComponent<CondOwner>();
            if (co == null || co.ship == null || co.tf == null) return;
            double volume = co.GetCondAmount("StatVolume");
            double rated = co.GetCondAmount("StatGasPressureMax");
            double temp = co.GetCondAmount("StatGasTemp") + gc.fDGasTemp;
            if (!(volume > 0.0) || !(rated > 0.0) || !(temp > 1.0)) return;

            double n, before, at, keep;
            if (!gc.mapGasMols1.TryGetValue(Total, out n)) n = 0.0;
            Before.TryGetValue(gc, out before);
            StationModel.Settle(before, n, temp, Reference(co), rated * volume / R, TankJackets.FilledCold(co), out at, out keep);      // one with a cooling head running is filled at its set point
            if (at != temp) gc.fDGasTemp += at - temp;
            if (!(n > 0.0)) { gc.Run(); return; }
            if (keep < 1.0)
            {
                Keys.Clear();
                foreach (KeyValuePair<string, double> kv in gc.mapGasMols1) if (kv.Key != Total) Keys.Add(kv.Key);
                foreach (string key in Keys)
                {
                    double have = gc.mapGasMols1[key];
                    if (!(have > 0.0)) continue;
                    double change;
                    gc.mapDGasMols.TryGetValue(key, out change);
                    gc.mapDGasMols[key] = change - have * (1.0 - keep);
                }
                co.GasChanged = true;
            }
            gc.Run();           // still inside the fill, so this is not treated as expansion
        }
    }


    /// <summary>
    /// What is in a battery stays in it when it is wrecked, and is still there when it is repaired: an electronic fault
    /// kills a battery without touching its charge, and a new board brings it back.
    ///
    /// The game does carry the charge across for a battery wrecked in play. A wreck that was made as a wreck, as one
    /// found on a derelict is, has no charge on record, and the game then hands the repaired battery back full. Nobody
    /// knows what is in a wreck that has sat on a derelict: here four in ten are flat, three in twenty are full, and the
    /// rest hold somewhere from 8% to 80%, settled by the wreck itself so it is the same however often you look.
    /// </summary>
    [HarmonyPatch(typeof(CondOwner), "ModeSwitch", new[] { typeof(CondOwner), typeof(Vector3) })]
    internal static class BatteryRepaired
    {
        private const string Key = "AaBattery", Charge = "charge";

        private static bool Wreck(CondOwner co) { return co.HasCond("IsDamaged") && co.HasCond("IsPowerStorage"); }
        private static bool Live(CondOwner co) { return !co.HasCond("IsDamaged") && co.HasCond("IsPowerStorage") && co.GetCondAmount("StatPowerMax") >= 5.0; }

        private static void Postfix(CondOwner __instance, CondOwner coNew)
        {
            try
            {
                if (!Plugin.BatterySalvagedCharge.Value || __instance == null || coNew == null) return;
                if (Live(__instance) && Wreck(coNew))
                {
                    // Wrecked in play: note what it held. The note goes with it through being pulled out and put back.
                    if (coNew.mapGUIPropMaps == null) return;
                    coNew.mapGUIPropMaps[Key] = new Dictionary<string, string>
                        { { Charge, __instance.GetCondAmount("StatPower").ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) } };
                    return;
                }
                if (!Wreck(__instance) || !Live(coNew)) return;
                double holds = coNew.GetCondAmount("StatPowerMax"), charge;
                Dictionary<string, string> note;
                string said;
                if (coNew.mapGUIPropMaps != null && coNew.mapGUIPropMaps.TryGetValue(Key, out note) && note != null && note.TryGetValue(Charge, out said)
                    && double.TryParse(said, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out charge))
                    coNew.mapGUIPropMaps.Remove(Key);
                else if (__instance.HasCond("IsInstalled") && __instance.GetCondAmount("StatPower") > 0.0)
                    // Wrecked in play before the note existed. A wreck in its mounting has no charge of its own, so any
                    // it shows is what the game carried over from the battery it was: remember that.
                    charge = __instance.GetCondAmount("StatPower");
                else
                {
                    uint h = 2166136261;
                    foreach (char c in coNew.strID ?? "") h = (h ^ c) * 16777619;
                    double u = (h % 10007) / 10007.0, v = ((h / 10007) % 9973) / 9973.0;
                    // Four in ten are flat, three in twenty are full, and the rest hold somewhere from 8% to 80%.
                    charge = u < 0.40 ? 0.0 : u < 0.55 ? holds : holds * (0.08 + 0.72 * v);
                }
                coNew.SetCondAmount("StatPower", Math.Max(0.0, Math.Min(holds, charge)));
            }
            catch (Exception e) { Report.Once("Settling a repaired battery's charge failed", e); }
        }
    }

    /// <summary>A failing battery is not stopped by wrecking it. See BatteryThermal.HoldTogether.</summary>
    [HarmonyPatch(typeof(Destructable), "DamageCheck")]
    internal static class BatteryWreck
    {
        private static void Prefix(CondOwner ___co)
        {
            try { BatteryThermal.HoldTogether(___co); }
            catch (Exception e) { Report.Once("Holding a failing battery together failed", e); }
        }
    }

    /// <summary>
    /// Installed ship batteries. Each has its own temperature. A share of every kWh that goes in
    /// or out becomes heat in the battery; its fans pass that heat to the room's air, and its
    /// case radiates to the room's structure. Above the damage temperature it takes damage.
    /// Too hot, it leaks its charge as heat, vents its oxygen, and burns.
    /// The temperature is kept in the item's solid-temperature stat, which anything else may change.
    /// </summary>
    internal static class BatteryThermal
    {
        private const string Total = "StatGasMolTotal";
        private const double MinCapacityKWh = 5.0;      // ship batteries only, not tool or suit cells
        private const double JoulesPerKWh = 3.6e6;
        private const double DamageSpan = 30.0;         // kelvin over the limit at which CookTime applies
        // 2 Li + O2 -> Li2O2 at 2.96 V moves two electrons per O2: 6.3 mol of oxygen per kWh stored.
        private const double OxygenPerKWh = 6.3;
        private const double SmokePerKWh = 0.3;         // electrolyte vapour carried out with it, mol
        private const double FireEvery = 20.0;          // game seconds between attempts to light the room

        internal enum Stage { Normal, Leaking, Venting, Burning }

        internal static int ExternalFill;

        internal class State
        {
            public bool Checked, IsBattery;
            public double Temp, LastPower, LastEpoch, Mass, Area;
            public int Fill;
            public double Shown;            // the temperature last written to the item, to notice anyone else changing it
            public double Stranded;         // kWh still inside after damage took away the capacity that held it
            public double NextFire;
            public Stage Stage;
            public bool Open;               // the cutout has disconnected the battery
            public bool Stuck;              // the cutout failed this time; it stays failed until the battery has cooled
            public bool Burned;             // it has been on fire since it last had nothing in it
            public double Severity;         // how badly it is cooking this time: a multiple of the leak, settled when it overheats; 0 = not overheated
        }

        internal static readonly ConditionalWeakTable<Powered, State> States = new ConditionalWeakTable<Powered, State>();
        internal static readonly List<Powered> Known = new List<Powered>();

        public static void Step(Powered powered)
        {
            CondOwner co = powered.co;
            if (co == null || co.ship == null || co.tf == null) return;
            State state = States.GetOrCreateValue(powered);
            if (!state.Checked)
            {
                state.Checked = true;
                state.IsBattery = co.HasCond("IsPowerStorage") && co.HasCond("IsInstalled")
                    && co.GetCondAmount("StatPowerMax") >= MinCapacityKWh
                    // An AI cargo unit stores power but is not a battery: the game marks it as an 800 C plate
                    // that warms its room, and read as a battery that mark is a cell far past its fire point.
                    && !co.HasCond("IsAICargo") && co.GetComponent<Heater>() == null;
                state.Mass = co.GetCondAmount("StatMass");
                state.Area = co.GetCondAmount("StatHeatArea");
                if (!(state.Area > 0.0)) state.Area = 2.0;
                if (state.IsBattery)
                {
                    Known.RemoveAll(p => p == null);        // drop batteries the game has since destroyed
                    Known.Add(powered);
                }
            }
            if (!state.IsBattery || !(state.Mass > 0.0)) return;

            // Surroundings.
            Room room = co.ship.GetRoomAtWorldCoords1(co.tf.position, false);
            bool inRoom = room != null && !room.Void && room.CO != null && room.CO.GasContainer != null;
            bool walls = inRoom && Plugin.WallsEnabled.Value;
            CondOwner roomCo = inRoom ? room.CO : null;
            GasContainer roomGc = inRoom ? roomCo.GasContainer : null;
            double roomT = 0.0, roomN = 0.0, roomPressure = 0.0;
            if (inRoom)
            {
                roomPressure = roomCo.GetCondAmount("StatGasPressure");
                roomT = roomCo.GetCondAmount("StatGasTemp") + roomGc.fDGasTemp;
                roomGc.mapGasMols1.TryGetValue(Total, out roomN);
            }

            double epoch = co.Clock.Epoch;
            double power = co.GetCondAmount("StatPower");
            double max = co.GetCondAmount("StatPowerMax");
            bool runaway = Plugin.BatteryRunaway.Value;

            // Anything else may cool or heat a battery by setting its solid temperature: another mod's
            // coolant, the game itself. If the value is not the one written here last, take it.
            double seen = co.GetCondAmount("StatSolidTemp");
            if (seen > 3.0 && seen <= 3000.0 && (state.Shown > 0.0 ? Math.Abs(seen - state.Shown) > 0.05 : !(state.Temp > 1.0) && seen > 50.0))
                state.Temp = seen;

            // Damage from any cause shrinks what a battery can hold. The charge that no longer fits
            // does not vanish: it is stranded inside, and comes out as heat when the battery is hot.
            double holds = powered.PowerStoredMax;
            if (runaway && state.LastEpoch > 0.0 && state.Fill == ExternalFill && state.LastPower > holds + 1e-6)
            {
                state.Stranded += state.LastPower - holds;
                state.LastPower = holds;
            }
            if (power > holds) { power = holds; co.SetCondAmount("StatPower", power); }
            double dt = epoch - state.LastEpoch;
            bool first = !(state.LastEpoch > 0.0);
            // After a station fill, a long jump in time or a first sighting, only catch up: no heat.
            bool counted = !first && state.Fill == ExternalFill && dt > 0.0 && dt <= 5.0;
            double moved = Math.Abs(power - state.LastPower);
            state.LastPower = power;
            state.LastEpoch = epoch;
            state.Fill = ExternalFill;

            if (!(state.Temp > 1.0))
            {
                if (roomT > 50.0 && roomPressure > 1.0) state.Temp = roomT;
                else if (walls) state.Temp = RoomThermal.StructureTemp(roomCo);
                else state.Temp = RoomThermal.Ambient(co.ship);
            }
            if (first || !(dt > 0.0) || dt > Heat.LongestStep) { Show(co, state.Temp); return; }

            double capacity = Math.Max(1.0, state.Mass * Plugin.BatterySpecificHeat.Value * 1000.0);
            double t = state.Temp;

            // Losses. A jump of more than 5% of capacity in a second is not ordinary charging.
            if (counted && moved <= 0.05 * max * Math.Max(1.0, dt))
                t += moved * Mathf.Clamp01(Plugin.BatteryLoss.Value) * JoulesPerKWh / capacity;

            // Runaway. Each stage is set by the temperature alone, so a battery that is cooled recovers.
            state.Stage = Stage.Normal;
            double leakAt = Plugin.BatteryDamageTemp.Value;
            double ventAt = Math.Max(leakAt + 1.0, Plugin.BatteryVentTemp.Value);
            double burnAt = Math.Max(ventAt + 1.0, Plugin.BatteryIgniteTemp.Value);
            if (!(t > leakAt)) state.Severity = 0.0;        // cooled: next time is a fresh throw
            if (runaway && t > leakAt)
            {
                state.Stage = t >= burnAt ? Stage.Burning : t >= ventAt ? Stage.Venting : Stage.Leaking;
                // How badly it cooks is settled once, as it overheats, and nothing says which it was: it shows in how
                // fast the temperature climbs. Most cook slowly, and a battery cut off from its load cools again. Some
                // cook hot and need cooling. A few run away. A worn battery is likelier to do the worse things.
                if (!(state.Severity > 0.0))
                {
                    double worn = 1.0 - Math.Max(0.0, Math.Min(1.0, co.GetDamageState()));
                    double odds = Math.Max(0.0, Plugin.BatteryLeakOdds.Value);
                    double away = Math.Min(1.0, (0.10 + 0.30 * worn * worn) * odds);
                    double slow = Math.Max(0.0, 1.0 - Math.Min(1.0, (0.40 + 0.40 * worn) * odds));
                    double roll = UnityEngine.Random.value;
                    state.Severity = roll < away ? Math.Max(1.0, Plugin.BatteryLeakRunaway.Value) : roll < 1.0 - slow ? Math.Max(1.0, Plugin.BatteryLeakHot.Value) : 1.0;
                }

                // Venting: the oxygen goes overboard, into the room if there is one. The charge it
                // would have delivered goes with it, as oxygen and not as heat.
                // All of it vents, not only what the battery could still deliver: charge stranded by damage is oxygen in
                // the cell like the rest. A battery hot enough to vent has usually cooked itself until most of its charge
                // is stranded, and venting only the deliverable part let almost nothing out.
                if (state.Stage != Stage.Leaking && power + state.Stranded > 0.0)
                {
                    double all = power + state.Stranded;
                    double vented = all * (1.0 - Math.Exp(-3.0 * dt / Math.Max(1.0, Plugin.BatteryVentTime.Value)));
                    double fromCharge = vented * power / all;
                    state.Stranded = Math.Max(0.0, state.Stranded - (vented - fromCharge));
                    power -= fromCharge;
                    if (fromCharge > 0.0) co.AddCondAmount("StatPower", -fromCharge);
                    state.LastPower = power;
                    if (inRoom)
                    {
                        double mols = vented * OxygenPerKWh;
                        roomGc.AddGasMols("O2", mols, false);
                        roomGc.AddGasMols("Smoke", vented * SmokePerKWh, false);
                        if (roomN + mols > 1e-6 && roomT > 1.0) roomGc.fDGasTemp += mols * (t - roomT) / (roomN + mols);
                        roomCo.GasChanged = true;
                    }
                }

                // Leaking and burning: energy inside turns to heat, stranded charge first.
                double inside = state.Stranded + power;
                if (inside > 0.0)
                {
                    double perSecond = state.Stage == Stage.Burning
                        ? 3.0 / Math.Max(1.0, Plugin.BatteryBurnTime.Value)
                        : Plugin.BatteryLeakRate.Value * state.Severity / 3600.0 * Math.Min(1.0, (t - leakAt) / (ventAt - leakAt));
                    double released = inside * (1.0 - Math.Exp(-perSecond * dt));
                    double fromStranded = Math.Min(state.Stranded, released);
                    state.Stranded -= fromStranded;
                    double fromCharge = Math.Min(power, released - fromStranded);
                    if (fromCharge > 0.0)
                    {
                        power -= fromCharge;
                        co.AddCondAmount("StatPower", -fromCharge);
                        state.LastPower = power;
                    }
                    t += released * JoulesPerKWh / capacity;
                }

                // A burning battery lights the room if there is air to burn in. It needs none itself.
                if (state.Stage == Stage.Burning && inRoom && roomPressure > 1.0 && epoch >= state.NextFire)
                {
                    state.NextFire = epoch + FireEvery;
                    try { if (CrewSim.vfxFire != null) CrewSim.vfxFire.AddFireAt(co); }
                    catch (Exception e) { Report.Once("Lighting a battery fire failed", e); }
                }
            }

            // Fans: forced air, so the heat carried scales with how much air there is.
            if (inRoom && roomPressure > 0.0 && roomT > 1.0 && roomN > 1e-6)
            {
                double g = Plugin.BatteryFanCooling.Value * Math.Min(1.0, roomPressure / Heat.Atmosphere);
                if (t > Plugin.BatteryFanLimit.Value) g *= Mathf.Clamp01(Plugin.BatteryFanPassive.Value);      // fans dead: still air only
                double q = Heat.Exchange(roomT, roomN * Heat.Cv, t, capacity, g, dt);       // joules into the battery
                t += q / capacity;
                roomGc.fDGasTemp -= q / (roomN * Heat.Cv);
            }

            // Case radiation: works with or without air.
            double emissivity = Mathf.Clamp01(Plugin.Emissivity.Value);
            if (emissivity > 0.0)
            {
                if (walls)
                {
                    double structure = RoomThermal.StructureTemp(roomCo);
                    double structureCapacity = RoomThermal.StructureCapacity(room, co.ship);
                    double g = Heat.Radiative(emissivity, t, structure) * state.Area;
                    double q = Heat.Exchange(structure, structureCapacity, t, capacity, g, dt);
                    t += q / capacity;
                    roomCo.SetCondAmount(RoomThermal.StructureStat, structure - q / structureCapacity);
                }
                else
                {
                    double surroundings = RoomThermal.Ambient(co.ship);
                    if (surroundings > 1.0)
                    {
                        double g = Heat.Radiative(emissivity, t, surroundings) * state.Area;
                        t += (surroundings - t) * (1.0 - Math.Exp(-g * dt / capacity));
                    }
                }
            }

            if (double.IsNaN(t) || double.IsInfinity(t)) t = state.Temp;
            t = Math.Max(3.0, Math.Min(3000.0, t));
            state.Temp = t;
            Show(co, t);

            // Cutout. One throw of the dice each time the battery overheats; cooling down resets it.
            if (!Plugin.BatteryCutout.Value) { state.Open = false; state.Stuck = false; }
            else if (t <= Plugin.BatteryReconnectTemp.Value) { state.Open = false; state.Stuck = false; }
            else if (t >= Plugin.BatteryCutoutTemp.Value && !state.Open && !state.Stuck)
            {
                double worn = 1.0 - Math.Max(0.0, Math.Min(1.0, co.GetDamageState()));
                double fails = Plugin.BatteryCutoutFailure.Value + Plugin.BatteryCutoutFailureWorn.Value * worn * worn * worn;
                if (UnityEngine.Random.value < fails) state.Stuck = true;
                else state.Open = true;
            }

            // Overheating.
            double limit = Plugin.BatteryDamageTemp.Value;
            double cook = Plugin.BatteryCookTime.Value;
            double damageMax = co.GetCondAmount("StatDamageMax");
            // What is still inside it: charge it can deliver, and charge stranded by damage.
            double within = state.Stranded + co.GetCondAmount("StatPower");
            if (state.Stage == Stage.Burning) state.Burned = true;
            if (cook > 0.0 && t > limit && damageMax > 0.0)
            {
                double damage = damageMax * (t - limit) / DamageSpan / cook * Math.Min(dt, 60.0);
                // At full damage the game swaps a battery for its wreck, a different item with nothing in it, and
                // whatever was going on stops there. So a battery that is failing with energy still inside is held
                // just short of that until the energy is spent: it leaks, vents and burns out first, and the wreck is
                // what is left afterwards. Damage from anything else is held the same way: see HoldTogether.
                if (runaway && within > Spent)
                    damage = Math.Max(0.0, Math.Min(damage, damageMax * HeldAt - co.GetCondAmount("StatDamage")));
                if (damage > 0.0) co.AddCondAmount("StatDamage", damage);
                // A damaged battery holds less; the game trims a full one to fit. That is not discharge:
                // with Runaway on, the next step finds the charge that no longer fits and strands it.
                double trimmed = powered.PowerStoredMax;
                if (!runaway && state.LastPower > trimmed) state.LastPower = trimmed;
            }
            // Burnt out: it caught fire and there is nothing left in it. That is the end of it, hot or not.
            if (runaway && state.Burned && within <= Spent && damageMax > 0.0)
            {
                state.Burned = false;
                double rest = damageMax - co.GetCondAmount("StatDamage");
                if (rest > 0.0) co.AddCondAmount("StatDamage", rest);
            }
        }

        private const double Spent = 0.05;              // kWh left inside, below which a failing battery has burnt out
        private const double HeldAt = 0.95;             // the share of full damage a battery is held at while it still has energy to lose

        /// <summary>
        /// Before the game decides whether a thing is wrecked. A battery that is hot and failing with energy still inside
        /// cannot be made a wreck by damage from any source, a wrench included: its damage is held just short of the
        /// limit, so it stays a battery and goes on failing. Once it has burnt out, or cooled, it wrecks like anything else.
        /// </summary>
        internal static void HoldTogether(CondOwner co)
        {
            if (co == null || !Plugin.BatteryRunaway.Value) return;
            Powered powered = co.GetComponent<Powered>();
            State state;
            if (powered == null || !States.TryGetValue(powered, out state) || !state.IsBattery || state.Stage == Stage.Normal) return;
            if (state.Stranded + co.GetCondAmount("StatPower") <= Spent) return;
            double max = co.GetCondAmount("StatDamageMax"), now = co.GetCondAmount("StatDamage");
            if (max > 0.0 && now > max * HeldAt) co.AddCondAmount("StatDamage", max * HeldAt - now);
        }

        private static void Show(CondOwner co, double t)
        {
            if (co.mapInfo != null) co.mapInfo["Temp"] = MathUtils.GetTemperatureString(t);
            // The game's PDA heat overlay colours each item by this value.
            co.SetCondAmount("StatSolidTemp", t);
            State state;
            if (co.Pwr != null && States.TryGetValue(co.Pwr, out state)) state.Shown = co.GetCondAmount("StatSolidTemp");
        }

        /// <summary>True while this battery's cutout has it disconnected.</summary>
        public static bool IsOpen(CondOwner co)
        {
            State state;
            return co != null && co.Pwr != null && States.TryGetValue(co.Pwr, out state) && state.Open && Plugin.BatteriesEnabled.Value && Plugin.BatteryCutout.Value;
        }

        /// <summary>What the battery is doing, if this is a battery the mod is tracking.</summary>
        public static string Describe(CondOwner co)
        {
            State state;
            if (co == null || co.Pwr == null || !States.TryGetValue(co.Pwr, out state) || !state.IsBattery) return "-";
            switch (state.Stage)
            {
                case Stage.Leaking: return "LEAKING";
                case Stage.Venting: return "VENTING";
                case Stage.Burning: return "BURNING";
                default:
                    if (state.Open) return "DISCONNECTED, too hot";
                    return state.Stranded > 0.01 ? "damaged, " + state.Stranded.ToString("0.0") + " kWh trapped" : "normal";
            }
        }

        /// <summary>The battery's temperature, if this is a battery the mod is tracking.</summary>
        public static bool TryGetTemp(CondOwner co, out double temp)
        {
            temp = 0.0;
            if (co == null) return false;
            Powered powered = co.Pwr;
            State state;
            if (powered == null || !States.TryGetValue(powered, out state) || !state.IsBattery || !(state.Temp > 1.0)) return false;
            temp = state.Temp;
            return true;
        }
    }

    /// <summary>A battery whose cutout is open gives no power and takes no charge.</summary>
    [HarmonyPatch]
    internal static class BatteryCutoutPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Powered), "GatherPower");
            yield return AccessTools.Method(typeof(Powered), "QueryPower");
        }

        private static void Prefix(ref List<CondOwner> aCOs)
        {
            if (aCOs == null || BatteryThermal.Known.Count == 0) return;
            try
            {
                List<CondOwner> kept = null;
                for (int i = 0; i < aCOs.Count; i++)
                {
                    if (!BatteryThermal.IsOpen(aCOs[i])) { if (kept != null) kept.Add(aCOs[i]); continue; }
                    if (kept == null) { kept = new List<CondOwner>(aCOs.Count); for (int k = 0; k < i; k++) kept.Add(aCOs[k]); }
                }
                if (kept != null) aCOs = kept;
            }
            catch (Exception e) { Report.Once("Battery cutout (supply) failed", e); }
        }
    }

    [HarmonyPatch(typeof(Powered), "PowerRechargeAmount", MethodType.Getter)]
    internal static class BatteryCutoutChargePatch
    {
        private static void Postfix(Powered __instance, ref double __result)
        {
            if (__result > 0.0 && BatteryThermal.Known.Count > 0 && BatteryThermal.IsOpen(__instance.CO)) __result = 0.0;
        }
    }

    /// <summary>
    /// In-game tuning window: every number and switch in the config, live, plus readings for the
    /// selected crew member's room and the batteries on their ship. Changes take effect at once
    /// and are written to the config file when the window closes.
    /// </summary>
    internal class Tuner : MonoBehaviour
    {
        internal static readonly List<ConfigEntryBase> Entries = new List<ConfigEntryBase>();

        private readonly Dictionary<ConfigEntryBase, string> text = new Dictionary<ConfigEntryBase, string>();
        private bool open;
        private Rect window = new Rect(20f, 20f, 520f, 760f);
        private Vector2 scroll;
        private GUIStyle header, note;
        private string tip = "";

        private void OnGUI()
        {
            Event e = Event.current;
            if (e != null && e.type == EventType.KeyDown && e.keyCode != KeyCode.None && e.keyCode == Plugin.TuneKey.Value)
            {
                open = !open;
                e.Use();
                if (!open) Save();
            }
            if (!open) return;
            if (header == null)
            {
                header = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
                note = new GUIStyle(GUI.skin.label) { wordWrap = true };
            }
            float scale = Mathf.Max(1f, Screen.height / 1080f);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            window.height = Mathf.Min(760f, Screen.height / scale - 40f);
            window = GUILayout.Window(0x6A5F11, window, Draw, Plugin.Title + " " + Plugin.Version + " tuning  (" + Plugin.TuneKey.Value + " closes)");
            GUI.matrix = old;
        }

        private void Update()
        {
            Watchdog.Beat();
            try { Equipment.Roll(); } catch (Exception) { }
            try { HeatViewPatch.Refresh(); } catch (Exception e) { Report.Once("Refreshing the heat view failed", e); }
            try { Recorder.Tick(); }
            catch (Exception e) { Plugin.Log.LogError("Log sample failed, logging switched off: " + e); Plugin.LogEnabled.Value = false; }
        }

        private void OnApplicationQuit()
        {
            Save();
        }

        private static void Save()
        {
            try { Plugin.Instance.Config.Save(); }
            catch (Exception e) { Plugin.Log.LogError("Could not save config: " + e); }
        }

        private static string Format(float value)
        {
            return value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }

        private void Draw(int id)
        {
            scroll = GUILayout.BeginScrollView(scroll);
            string section = null;
            foreach (ConfigEntryBase entry in Entries)
            {
                if (entry.Definition.Section != section)
                {
                    section = entry.Definition.Section;
                    GUILayout.Space(6f);
                    GUILayout.Label(section, header);
                }
                GUILayout.BeginHorizontal();
                GUILayout.Label(new GUIContent(entry.Definition.Key, entry.Description.Description), GUILayout.Width(120f));
                ConfigEntry<float> number = entry as ConfigEntry<float>;
                ConfigEntry<bool> flag = entry as ConfigEntry<bool>;
                if (number != null)
                {
                    AcceptableValueRange<float> range = entry.Description.AcceptableValues as AcceptableValueRange<float>;
                    float min = range != null ? range.MinValue : 0f, max = range != null ? range.MaxValue : 1f;
                    float value = number.Value;
                    float slid = GUILayout.HorizontalSlider(value, min, max, GUILayout.Width(200f));
                    string shown;
                    if (!text.TryGetValue(entry, out shown)) shown = Format(value);
                    if (slid != value)
                    {
                        number.Value = slid;
                        shown = Format(number.Value);
                    }
                    string typed = GUILayout.TextField(shown, GUILayout.Width(70f));
                    if (typed != shown)
                    {
                        float parsed;
                        if (float.TryParse(typed, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out parsed)
                            && parsed >= min && parsed <= max)
                            number.Value = parsed;
                        shown = typed;
                    }
                    text[entry] = shown;
                    float standard = (float)entry.DefaultValue;
                    if (number.Value != standard)
                    {
                        if (GUILayout.Button(new GUIContent("std " + Format(standard), "Back to the standard value."), GUILayout.Width(80f)))
                        {
                            number.Value = standard;
                            text[entry] = Format(standard);
                        }
                    }
                }
                else if (flag != null)
                {
                    flag.Value = GUILayout.Toggle(flag.Value, flag.Value ? " on" : " off");
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6f);
            GUILayout.Label("Readings", header);
            try { Readings(); }
            catch (Exception e) { GUILayout.Label("Readings unavailable: " + e.Message, note); }
            GUILayout.EndScrollView();

            if (Event.current.type == EventType.Repaint) tip = GUI.tooltip ?? "";
            GUILayout.Label(tip, note, GUILayout.Height(64f));
            GUI.DragWindow();
        }

        private void Readings()
        {
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew == null || crew.ship == null || crew.tf == null)
            {
                GUILayout.Label("No crew member selected.");
                return;
            }
            Room room = crew.ship.GetRoomAtWorldCoords1(crew.tf.position, false);
            if (room == null || room.CO == null) GUILayout.Label("Room: none");
            else if (room.Void) GUILayout.Label("Room: open to space");
            else
            {
                CondOwner rc = room.CO;
                int tiles = room.aTiles != null ? room.aTiles.Count : 0;
                GUILayout.Label("Room (" + tiles + " tiles): air " + rc.GetCondAmount("StatGasTemp").ToString("0.0") + " K, "
                    + rc.GetCondAmount("StatGasPressure").ToString("0.0") + " kPa; structure "
                    + rc.GetCondAmount(RoomThermal.StructureStat).ToString("0.0") + " K");
            }
            RoomThermal.ShipGeo geo;
            if (RoomThermal.Ships.TryGetValue(crew.ship, out geo) && geo.SunEpoch >= 0.0)
            {
                double lit = 0.0, total = 0.0;
                if (room != null && room.CO != null) geo.SunArea.TryGetValue(room.CO.strID, out lit);
                foreach (KeyValuePair<string, double> kv in geo.SunArea) total += kv.Value;
                GUILayout.Label("Sun: " + geo.SunNote + ", " + geo.SunDistance.ToString("0.00") + " AU, "
                    + geo.SunFlux.ToString("0") + " W/m2, from " + (geo.SunAngle * 180.0 / Math.PI).ToString("0") + " deg on the deck plan (0 = right, 90 = up)");
                GUILayout.Label("Hull surveys of this ship so far: " + geo.Surveys);
                GUILayout.Label("Sunlit hull (walls in flight, upper hull on the ground): this room " + lit.ToString("0.0") + " m2, whole ship " + total.ToString("0.0")
                    + " m2; outer wall " + (geo.Faces.Count * 0.64).ToString("0") + " m2");
            }
            {
                double eq = 0.0, eqAll = 0.0;
                if (room != null && room.CO != null && room.CO.strID != null) Equipment.Watts.TryGetValue(room.CO.strID, out eq);
                if (crew.ship.aRooms != null)
                    foreach (Room other in crew.ship.aRooms)
                    {
                        double w;
                        if (other != null && other.CO != null && other.CO.strID != null && Equipment.Watts.TryGetValue(other.CO.strID, out w)) eqAll += w;
                    }
                GUILayout.Label("Equipment heat: this room " + eq.ToString("0") + " W, whole ship " + eqAll.ToString("0") + " W");
                if (Plugin.AntennasEnabled.Value && Equipment.AtcKm >= 0.0)
                    GUILayout.Label("Antenna: primary drawing " + Equipment.AntennaWatts.ToString("0") + " W, traffic control " + Equipment.AtcKm.ToString("#,0") + " km away");
            }
            CrewSunPatch.Reading sun;
            if (CrewSunPatch.Readings.TryGetValue(crew, out sun))
                GUILayout.Label("Crew: " + sun.Note + (sun.Lit ? ", absorbing " + sun.Absorbed.ToString("0") + " W, suit carries away " + sun.Cooled.ToString("0")
                    + " W for " + sun.Electric.ToString("0") + " W of battery" : "") + (sun.Trapped ? "; suit cooling off, body heat building" : "") + "; body " + crew.GetCondAmount("StatSolidTemp").ToString("0.00") + " K");
            bool any = false;
            for (int i = BatteryThermal.Known.Count - 1; i >= 0; i--)
            {
                Powered p = BatteryThermal.Known[i];
                if (p == null || p.co == null) { BatteryThermal.Known.RemoveAt(i); continue; }
                if (p.co.ship != crew.ship) continue;
                BatteryThermal.State state;
                if (!BatteryThermal.States.TryGetValue(p, out state)) continue;
                any = true;
                GUILayout.Label(p.co.strNameFriendly + ": " + state.Temp.ToString("0.0") + " K, charge "
                    + (p.PowerStoredPercent * 100.0).ToString("0") + "%, condition " + (p.co.GetDamageState() * 100.0).ToString("0") + "%"
                    + (Plugin.BatteryRunaway.Value ? ", " + BatteryThermal.Describe(p.co) : ""));
            }
            if (!any) GUILayout.Label("Batteries: none seen on this ship yet.");
            for (int i = CoolerPatch.Known.Count - 1; i >= 0; i--)
            {
                CondOwner c = CoolerPatch.Known[i];
                if (c == null) { CoolerPatch.Known.RemoveAt(i); continue; }
                if (c.ship != crew.ship) continue;
                CoolerPatch.Reading cr;
                if (!CoolerPatch.Readings.TryGetValue(c, out cr)) continue;
                if (cr.IsHeater)
                {
                    GUILayout.Label("Heater: " + cr.Note + ", giving " + cr.Shed.ToString("0") + " W of heat for " + cr.Electric.ToString("0") + " W");
                    continue;
                }
                GUILayout.Label("Cooler: " + cr.Note + ", cooling " + cr.Cooling.ToString("0") + " W, shedding " + cr.Shed.ToString("0")
                    + " W" + (cr.Outside ? ", sun on radiator " + cr.SunLoad.ToString("0") + " W" : "") + ", hot side " + cr.HotTemp.ToString("0") + " K, drawing " + cr.Electric.ToString("0") + " W");
            }
        }
    }

    /// <summary>
    /// Where the sun is for a ship, how strong it is there, whether a planet or moon is in the
    /// way, and which outer wall faces it actually reaches. Everything lies in the orbital plane,
    /// so decks and overheads are edge-on to the sun and only side walls catch it.
    /// </summary>
    internal static class Sun
    {
        public const double FluxAtOneAU = 1361.0;       // W / m2
        private const double WallArea = 0.64;           // matches RoomThermal
        private const double UpperDeck = 0.16;          // top face of one floor tile: 0.4 m x 0.4 m
        private const double Redraw = 2.0 * Math.PI / 180.0;

        /// <summary>Set only while a time skip is worked through: the ship's distance from the sun, AU, at the step being worked.</summary>
        internal static double SkipDistance = double.NaN;

        public static void Update(Ship ship, RoomThermal.ShipGeo g, double epoch)
        {
            if (epoch >= g.SunEpoch && epoch - g.SunEpoch < 1.0) return;
            g.SunEpoch = epoch;
            g.SunFlux = 0.0;
            double wx, wy, r;
            string shade;
            if (!Direction(ship, out wx, out wy, out r, out shade))
            {
                g.SunNote = "no sun found";
                return;
            }
            g.SunDistance = r;
            g.SunAngle = Math.Atan2(wy, wx);
            if (shade != null)
            {
                g.SunNote = "in the shadow of " + shade;
                return;
            }
            g.SunFlux = FluxAtOneAU / (r * r);
            g.SunNote = "lit";

            // On the ground the upper hull faces the sky, so the sun falls on that and not on the walls.
            double height;
            string ground;
            if (Grounded(ship, out height, out ground))
            {
                g.SunArea.Clear();
                g.LitAngle = 1000.0;        // redo the wall shadows once it is flying again
                g.SunNote = "on " + ground + ", sun " + (Math.Asin(Math.Max(-1.0, Math.Min(1.0, height))) * 180.0 / Math.PI).ToString("0") + " deg above the horizon";
                if (height > 0.0 && Plugin.DecksRadiate.Value && ship.aRooms != null)
                    foreach (Room room in ship.aRooms)
                        if (room != null && !room.Void && room.CO != null && room.aTiles != null)
                            g.SunArea[room.CO.strID] = room.aTiles.Count * UpperDeck * height;
                return;
            }

            // Which faces the light reaches. Only redone when the sun has moved round the ship or the hull has changed.
            int layout = g.FaceHash;
            IReadOnlyList<Ship> docked = ship.GetAllDockedShips();
            if (docked != null)
                for (int i = 0; i < docked.Count; i++)
                    if (docked[i] != null)
                        unchecked { layout = layout * 31 + Mathf.RoundToInt(docked[i].vShipPos.x) * 13 + Mathf.RoundToInt(docked[i].vShipPos.y) * 17 + docked[i].nCols; }
            double moved = Math.Abs(Math.Atan2(Math.Sin(g.SunAngle - g.LitAngle), Math.Cos(g.SunAngle - g.LitAngle)));
            if (layout == g.LitHash && g.LitAngle < 100.0 && moved < Redraw) return;
            g.LitHash = layout;
            g.LitAngle = g.SunAngle;
            Shadows(ship, g, docked, wx, wy);
        }

        /// <summary>Direction to the sun on the ship's deck plan (unit vector) and its distance in AU. False if there is no sun to find.</summary>
        public static bool Bearing(Ship ship, out double wx, out double wy, out double r)
        {
            wx = wy = r = 0.0;
            // The game's ship editor sets its ship down at the middle of the sun, where sunlight would cook it.
            if (CrewSim.bShipEdit) return false;
            StarSystem system = CrewSim.system;
            BodyOrbit sol;
            if (ship == null || system == null || system.aBOs == null || ship.objSS == null
                || !system.aBOs.TryGetValue("Sol", out sol) || sol == null) return false;
            double vx = sol.dXReal - ship.objSS.vPosx, vy = sol.dYReal - ship.objSS.vPosy;
            r = Math.Sqrt(vx * vx + vy * vy);
            if (!(r > 1e-6)) return false;
            double ux = vx / r, uy = vy / r;
            // In a time skip the distance is where the ship will be at that moment of the skip; the direction stays.
            if (TimeSkip.Active && SkipDistance > 1e-6) r = SkipDistance;
            // Into the deck plan: undo the ship's heading, then the turn (in degrees) its plan has been given.
            Deck(ship, ux, uy, out wx, out wy);
            return true;
        }

        /// <summary>A direction in space, as it lies on the ship's deck plan.</summary>
        internal static void Deck(Ship ship, double x, double y, out double wx, out double wy)
        {
            double turn = -ship.objSS.fRot - ship.nGridRotation * Math.PI / 180.0;
            wx = x * Math.Cos(turn) - y * Math.Sin(turn);
            wy = x * Math.Sin(turn) + y * Math.Cos(turn);
        }

        /// <summary>
        /// Direction to the sun on the ship's deck plan (unit vector), its distance in AU, and the
        /// name of any planet or moon that is in the way. False if there is no sun to find.
        /// </summary>
        public static bool Direction(Ship ship, out double wx, out double wy, out double r, out string shade)
        {
            shade = null;
            if (!Bearing(ship, out wx, out wy, out r)) return false;
            StarSystem system = CrewSim.system;
            BodyOrbit sol = system.aBOs["Sol"];
            double px = ship.objSS.vPosx, py = ship.objSS.vPosy;
            double rx = sol.dXReal - px, ry = sol.dYReal - py, here = Math.Sqrt(rx * rx + ry * ry);      // r may be a time skip's distance
            double ux = rx / here, uy = ry / here;

            // Eclipse: a planet or moon between the ship and the sun, or the night side of one we sit on.
            foreach (BodyOrbit bo in system.aBOs.Values)
            {
                if (bo == null || bo == sol || bo.IsPlaceholder() || bo.IsAsteroidField || !(bo.fRadiusKM > 2.0)) continue;   // stations are bodies of 1 km or less
                double bx = bo.dXReal - px, by = bo.dYReal - py;
                double radius = bo.fRadius;
                if (bx * bx + by * by <= radius * radius * 1.0002)
                {
                    // On or in the body: lit only on the day side.
                    if (-bx * (sol.dXReal - bo.dXReal) + -by * (sol.dYReal - bo.dYReal) <= 0.0) { shade = bo.strName; break; }
                    continue;
                }
                double along = bx * ux + by * uy;                  // how far towards the sun the body lies
                if (along <= 0.0 || along >= here) continue;
                double offX = bx - along * ux, offY = by - along * uy;
                if (offX * offX + offY * offY < radius * radius) { shade = bo.strName; break; }
            }
            if (shade == null)
            {
                // Sitting on a body with the sun below the horizon.
                double height;
                string ground;
                if (Grounded(ship, out height, out ground) && height <= 0.0) shade = ground;
            }
            return true;
        }

        /// <summary>
        /// Whether direct sunlight reaches a point beside the ship: false if it is under a deck,
        /// or if a ray towards the sun (wx, wy on the deck plan) meets the ship or anything docked.
        /// </summary>
        public static bool Exposed(Ship ship, Vector3 at, double wx, double wy)
        {
            Tile here = ship.GetTileAtWorldCoords1(at.x, at.y, true);
            if (here != null && here.IsShipTileOrSub) return false;
            float minX, maxX, minY, maxY;
            Box(ship, out minX, out maxX, out minY, out maxY);
            IReadOnlyList<Ship> docked = ship.GetAllDockedShips();
            if (docked != null)
                for (int i = 0; i < docked.Count; i++)
                {
                    if (docked[i] == null) continue;
                    float a, b, c, d;
                    Box(docked[i], out a, out b, out c, out d);
                    minX = Math.Min(minX, a); maxX = Math.Max(maxX, b); minY = Math.Min(minY, c); maxY = Math.Max(maxY, d);
                }
            double major = Math.Max(Math.Abs(wx), Math.Abs(wy));
            if (!(major > 1e-9)) return false;
            double sx = wx / major, sy = wy / major, x = at.x, y = at.y;
            for (int step = 0; step < 2000; step++)
            {
                x += sx; y += sy;
                if (x < minX || x > maxX || y < minY || y > maxY) return true;
                Tile tile = ship.GetTileAtWorldCoords1((float)x, (float)y, true);
                if (tile != null && tile.IsShipTileOrSub) return false;
            }
            return true;
        }

        private const double SurfaceKM = 10.0;      // surface stations sit 1.5 km up; the nearest others are tens of km

        /// <summary>
        /// Whether the ship is on the surface of a body: a ground station, or docked to one. If so,
        /// gives how high the sun is (1 = overhead, 0 = on the horizon, negative = night) and the
        /// body's name. The upper hull is taken to face straight up, away from the body's centre.
        /// </summary>
        public static bool Grounded(Ship ship, out double sunHeight, out string body)
        {
            sunHeight = 0.0;
            body = null;
            if (ship == null || ship.objSS == null) return false;
            // The game's own "ground station" class is unreliable: OKLG, Europa and parts of Ganymede sit on
            // the surface with no class at all. So a ship counts as landed when it is, or is docked to, a
            // station that rests within a few km of a body's surface.
            Ship station = ship.objSS.bIsBO || ship.IsGroundStation() ? ship : null;
            if (station == null)
            {
                IReadOnlyList<Ship> docked = ship.GetAllDockedShips();
                if (docked != null)
                    for (int i = 0; i < docked.Count; i++)
                        if (docked[i] != null && docked[i].objSS != null && (docked[i].objSS.bIsBO || docked[i].IsGroundStation())) { station = docked[i]; break; }
            }
            if (station == null) return false;
            StarSystem system = CrewSim.system;
            BodyOrbit sol;
            if (system == null || system.aBOs == null || !system.aBOs.TryGetValue("Sol", out sol) || sol == null) return false;
            double px = ship.objSS.vPosx, py = ship.objSS.vPosy;
            BodyOrbit under = null;
            double nearest = double.MaxValue;
            foreach (BodyOrbit bo in system.aBOs.Values)
            {
                if (bo == null || bo == sol || bo.IsPlaceholder() || bo.IsAsteroidField || !(bo.fRadiusKM > 2.0)) continue;   // stations are bodies of 1 km or less
                double dx = px - bo.dXReal, dy = py - bo.dYReal;
                double gap = Math.Sqrt(dx * dx + dy * dy) - bo.fRadius;      // distance above its surface
                if (gap < nearest) { nearest = gap; under = bo; }
            }
            if (under == null || nearest * 149597872.0 > SurfaceKM) return false;      // an orbiting station
            double ux = px - under.dXReal, uy = py - under.dYReal;
            double ul = Math.Sqrt(ux * ux + uy * uy);
            double sx = sol.dXReal - px, sy = sol.dYReal - py;
            double sl = Math.Sqrt(sx * sx + sy * sy);
            if (!(ul > 0.0) || !(sl > 0.0)) return false;
            sunHeight = (ux * sx + uy * sy) / (ul * sl);
            body = under.strName;
            string scene = station.strParallax;
            if (scene != null && (scene.IndexOf("Sub", StringComparison.OrdinalIgnoreCase) >= 0 || scene.IndexOf("Underwater", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                sunHeight = -1.0;                       // docks below the surface never see the sun
                body = under.strName + " (under cover)";
            }
            return true;
        }

        /// <summary>Whether a point on a landed ship or station is under a roof, as far as that can be told.</summary>
        public static bool UnderDeck(Ship ship, Vector3 at)
        {
            // Landed, the sun comes from above, and the game has no roofs. Standing on a floor is not
            // enough: landing pads and open yards are floor too. A spot counts as roofed when walls
            // close it in on at least three of four sides within a dozen tiles.
            Tile here = ship.GetTileAtWorldCoords1(at.x, at.y, true);
            if (here == null || !here.IsShipTileOrSub) return false;
            int closed = 0;
            for (int d = 0; d < 4; d++)
            {
                float dx = d == 0 ? 1f : d == 1 ? -1f : 0f, dy = d == 2 ? 1f : d == 3 ? -1f : 0f;
                for (int step = 1; step <= 12; step++)
                {
                    Tile t = ship.GetTileAtWorldCoords1(at.x + dx * step, at.y + dy * step, true);
                    if (t == null || !t.IsShipTileOrSub) break;             // open ground that way
                    if (t.IsWall || t.IsPortal) { closed++; break; }
                }
            }
            return closed >= 3;
        }

        private static void Shadows(Ship ship, RoomThermal.ShipGeo g, IReadOnlyList<Ship> docked, double wx, double wy)
        {
            g.SunArea.Clear();
            // The box that holds this ship and everything docked to it: beyond it nothing can cast a shadow.
            float minX, maxX, minY, maxY;
            Box(ship, out minX, out maxX, out minY, out maxY);
            if (docked != null)
                for (int i = 0; i < docked.Count; i++)
                {
                    if (docked[i] == null) continue;
                    float a, b, c, d;
                    Box(docked[i], out a, out b, out c, out d);
                    minX = Math.Min(minX, a); maxX = Math.Max(maxX, b); minY = Math.Min(minY, c); maxY = Math.Max(maxY, d);
                }
            // Step one tile at a time along whichever axis the light travels fastest.
            double major = Math.Max(Math.Abs(wx), Math.Abs(wy));
            if (!(major > 1e-9)) return;
            double sx = wx / major, sy = wy / major;

            for (int i = 0; i < g.Faces.Count; i++)
            {
                RoomThermal.Face f = g.Faces[i];
                double facing = f.NX * wx + f.NY * wy;
                if (facing <= 0.01) continue;                       // looks away from the sun
                double x = f.X + f.NX, y = f.Y + f.NY;              // the open tile in front of the face
                bool blocked = false;
                for (int step = 0; step < 2000; step++)
                {
                    x += sx; y += sy;
                    if (x < minX || x > maxX || y < minY || y > maxY) break;
                    Tile tile = ship.GetTileAtWorldCoords1((float)x, (float)y, true);
                    if (tile != null && tile.IsShipTileOrSub) { blocked = true; break; }
                }
                if (blocked) continue;
                double area;
                g.SunArea.TryGetValue(f.Room, out area);
                g.SunArea[f.Room] = area + WallArea * facing;
            }
        }

        private static void Box(Ship ship, out float minX, out float maxX, out float minY, out float maxY)
        {
            minX = ship.vShipPos.x - 0.5f;
            maxX = ship.vShipPos.x + ship.nCols - 0.5f;
            maxY = ship.vShipPos.y + 0.5f;
            minY = ship.vShipPos.y - ship.nRows + 0.5f;
        }
    }

    /// <summary>
    /// Markers for sunlight in the PDA's heat view, drawn the way the power view draws its paths.
    /// Outer wall faces the sun reaches are traced with a line, brighter the more squarely it
    /// lands. A sun indicator at a fixed place on screen gives the direction the light travels,
    /// a ring when a planet or moon is in the way, and, landed, a ground line with the ray drawn
    /// at the sun's height above the horizon. Nothing here changes the simulation.
    /// </summary>
    internal class SunView : MonoBehaviour
    {
        private struct Edge { public Vector3 A, B; public int Band; }

        private const int Bands = 3;
        private const int MostPoints = 6000;
        private static readonly Color Amber = new Color(1f, 0.78f, 0.35f, 1f);

        private readonly List<Edge> edges = new List<Edge>();
        private readonly VectorLine[] lines = new VectorLine[Bands];
        private bool linesFailed;
        private float surveyed = -10f;
        private int surveyKey;
        private double surveyAngle = 1000.0;

        // What the indicator shows, refreshed with the survey.
        private bool have, landed;
        private double wx, wy, au, height;
        private string shade, body;

        private Texture2D sunTex, ringTex, dotTex;
        private GUIStyle label;

        private static bool HeatView()
        {
            if (!Plugin.SunEnabled.Value || !Plugin.SunMarkers.Value) return false;
            GUIPDA pda = GUIPDA.instance;
            if (pda == null || pda.pdaVisualisers == null) return false;
            return pda.pdaVisualisers.OverlayVariable == "_Heat";
        }

        private void LateUpdate()
        {
            try
            {
                CondOwner crew = CrewSim.GetSelectedCrew();
                Ship ship = crew != null ? crew.ship : null;
                if (ship == null || !HeatView())
                {
                    have = false;
                    Clear();
                    return;
                }
                if (Time.unscaledTime - surveyed > 0.5f || Time.unscaledTime < surveyed)
                {
                    surveyed = Time.unscaledTime;
                    Survey(ship);
                }
                Draw();
            }
            catch (Exception e)
            {
                Report.Once("Sun markers failed", e);
            }
        }

        private void Survey(Ship ship)
        {
            have = Sun.Direction(ship, out wx, out wy, out au, out shade);
            landed = Sun.Grounded(ship, out height, out body);
            bool walls = have && shade == null && !landed;
            if (!walls)
            {
                edges.Clear();
                surveyKey = 0;
                surveyAngle = 1000.0;
                return;
            }
            // Only redo the walk over the hull when the light has moved round or the hulls in view have changed.
            int key = 17;
            IEnumerable<Ship> loaded = CrewSim.GetAllLoadedShips();
            if (loaded != null)
                foreach (Ship s in loaded)
                    if (Counts(s))
                        unchecked { key = key * 31 + (s.aTiles != null ? s.aTiles.Count : 0) * 7 + Mathf.RoundToInt(s.vShipPos.x) * 13 + Mathf.RoundToInt(s.vShipPos.y) * 17 + (s.aRooms != null ? s.aRooms.Count : 0); }
            unchecked { key = key * 31 + (CrewSim.blocks != null ? CrewSim.blocks.Count : 0); }     // a wall taken out or put in
            double angle = Math.Atan2(wy, wx);
            double moved = Math.Abs(Math.Atan2(Math.Sin(angle - surveyAngle), Math.Cos(angle - surveyAngle)));
            if (key == surveyKey && surveyAngle < 100.0 && moved < 2.0 * Math.PI / 180.0) return;
            surveyKey = key;
            surveyAngle = angle;
            edges.Clear();
            if (loaded == null) return;
            foreach (Ship s in loaded)
                if (Counts(s)) Walk(s);
        }

        /// <summary>Ships worth tracing: loaded far enough to have tiles, and not a station (too big, and not ours to cool).</summary>
        private static bool Counts(Ship s)
        {
            return s != null && s.aTiles != null && s.LoadState >= Ship.Loaded.Edit && (s.objSS == null || !s.objSS.bIsBO);
        }

        private static readonly int[] DirX = { 1, 0, -1, 0 };
        private static readonly int[] DirY = { 0, 1, 0, -1 };

        private void Walk(Ship ship)
        {
            float minX = ship.vShipPos.x - 0.5f, maxX = ship.vShipPos.x + ship.nCols - 0.5f;
            float maxY = ship.vShipPos.y + 0.5f, minY = ship.vShipPos.y - ship.nRows + 0.5f;
            IReadOnlyList<Ship> docked = ship.GetAllDockedShips();
            if (docked != null)
                for (int i = 0; i < docked.Count; i++)
                {
                    Ship d = docked[i];
                    if (d == null) continue;
                    minX = Math.Min(minX, d.vShipPos.x - 0.5f); maxX = Math.Max(maxX, d.vShipPos.x + d.nCols - 0.5f);
                    maxY = Math.Max(maxY, d.vShipPos.y + 0.5f); minY = Math.Min(minY, d.vShipPos.y - d.nRows + 0.5f);
                }
            double major = Math.Max(Math.Abs(wx), Math.Abs(wy));
            if (!(major > 1e-9)) return;
            double sx = wx / major, sy = wy / major;
            foreach (Tile tile in ship.aTiles)
            {
                if (tile == null || tile.tf == null || !(tile.IsWall || tile.IsPortal)) continue;
                Vector3 at = tile.tf.position;
                for (int d = 0; d < 4; d++)
                {
                    double facing = DirX[d] * wx + DirY[d] * wy;
                    if (facing <= 0.05) continue;                                   // looks away from the sun
                    Tile beyond = ship.GetTileAtWorldCoords1(at.x + DirX[d], at.y + DirY[d], true);
                    if (beyond != null && beyond.IsShipTileOrSub) continue;         // not an outside face
                    double x = at.x + DirX[d], y = at.y + DirY[d];
                    bool blocked = false;
                    for (int step = 0; step < 2000; step++)
                    {
                        x += sx; y += sy;
                        if (x < minX || x > maxX || y < minY || y > maxY) break;
                        Tile t = ship.GetTileAtWorldCoords1((float)x, (float)y, true);
                        if (t != null && t.IsShipTileOrSub) { blocked = true; break; }
                    }
                    if (blocked) continue;
                    // The face is the tile's edge on that side.
                    float cx = at.x + 0.5f * DirX[d], cy = at.y + 0.5f * DirY[d];
                    float tx = -0.5f * DirY[d], ty = 0.5f * DirX[d];
                    edges.Add(new Edge
                    {
                        A = new Vector3(cx - tx, cy - ty, at.z),
                        B = new Vector3(cx + tx, cy + ty, at.z),
                        Band = facing > 0.8 ? 2 : facing > 0.45 ? 1 : 0
                    });
                }
            }
        }

        private bool Ready()
        {
            // A loaded save or a new scene takes the old lines with it; make them again.
            if (lines[0] != null && lines[0].rectTransform == null)
                for (int i = 0; i < Bands; i++) lines[i] = null;
            if (lines[0] != null) return true;
            if (linesFailed) return false;
            try
            {
                GameObject original = Resources.Load<GameObject>("prefabPwrLine");
                GameObject canvas = CrewSim.CanvasManager != null ? CrewSim.CanvasManager.goCanvasWorldGUI : null;
                if (canvas == null) return false;                // not in a game yet
                if (original == null) { linesFailed = true; return false; }
                for (int i = 0; i < Bands; i++)
                {
                    VectorLine line = UnityEngine.Object.Instantiate(original).GetComponent<VectorObject2D>().vectorLine;
                    Color c = Amber;
                    c.a = i == 2 ? 1f : i == 1 ? 0.7f : 0.4f;
                    line.color = c;
                    line.lineWidth = 2f + i;
                    line.texture = null;
                    line.points2.Clear();
                    line.SetCanvas(canvas, false);
                    line.rectTransform.gameObject.name = "AdAsperaSunEdge" + i;
                    lines[i] = line;
                }
                return true;
            }
            catch (Exception e)
            {
                linesFailed = true;
                Report.Once("Sun edge lines could not be made", e);
                return false;
            }
        }

        private void Clear()
        {
            for (int i = 0; i < Bands; i++)
                if (lines[i] != null && lines[i].rectTransform != null && lines[i].points2.Count > 0)
                {
                    lines[i].points2.Clear();
                    lines[i].Draw();
                }
        }

        private void Draw()
        {
            if (edges.Count == 0) { Clear(); return; }
            if (!Ready()) return;
            Camera cam = CrewSim.objInstance != null ? CrewSim.objInstance.camMain : null;
            GameObject gui = CrewSim.CanvasManager != null ? CrewSim.CanvasManager.goCanvasGUI : null;
            Canvas canvas = gui != null ? gui.GetComponent<Canvas>() : null;
            if (cam == null || canvas == null) return;
            float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            for (int i = 0; i < Bands; i++) lines[i].points2.Clear();
            float w = Screen.width, h = Screen.height;
            for (int i = 0; i < edges.Count; i++)
            {
                Edge e = edges[i];
                Vector3 a = cam.WorldToScreenPoint(e.A), b = cam.WorldToScreenPoint(e.B);
                if ((a.x < 0f && b.x < 0f) || (a.x > w && b.x > w) || (a.y < 0f && b.y < 0f) || (a.y > h && b.y > h)) continue;   // off screen
                List<Vector2> pts = lines[e.Band].points2;
                if (pts.Count >= MostPoints) continue;
                pts.Add(new Vector2(a.x, a.y) / scale);
                pts.Add(new Vector2(b.x, b.y) / scale);
            }
            for (int i = 0; i < Bands; i++) lines[i].Draw();
        }

        // ---- the indicator ----

        private void OnGUI()
        {
            if (!have || Event.current == null || Event.current.type != EventType.Repaint) return;
            try { Indicator(); }
            catch (Exception e) { Report.Once("Sun indicator failed", e); }
        }

        private void Indicator()
        {
            if (sunTex == null) MakeTextures();
            float k = Mathf.Max(1f, Screen.height / 1080f);
            float size = 40f * k;
            Vector2 c = new Vector2(Plugin.SunIconX.Value * Screen.width, Plugin.SunIconY.Value * Screen.height);
            bool dark = shade != null;
            Color old = GUI.color;

            GUI.color = dark ? new Color(Amber.r, Amber.g, Amber.b, 0.35f) : Amber;
            GUI.DrawTexture(new Rect(c.x - size * 0.5f, c.y - size * 0.5f, size, size), sunTex);
            GUI.color = Amber;
            if (dark) GUI.DrawTexture(new Rect(c.x - size * 0.7f, c.y - size * 0.7f, size * 1.4f, size * 1.4f), ringTex);

            string text;
            if (landed)
            {
                // Seen from the side: the ground under the sun, and the ray at the sun's height above it.
                float ground = c.y + size * 1.5f;
                Line(new Vector2(c.x - size * 1.2f, ground), new Vector2(c.x + size * 1.2f, ground), 2f * k);
                double up = Math.Asin(Math.Max(-1.0, Math.Min(1.0, height)));
                if (!dark)
                {
                    float lean = (float)(Math.PI / 2.0 - up);                // 0 = straight down, the surface normal
                    Vector2 dir = new Vector2(Mathf.Sin(lean), Mathf.Cos(lean));
                    float reach = Mathf.Min(size * 2.4f, dir.y > 0.05f ? (ground - c.y) / dir.y : size * 2.4f);
                    Ray(c + dir * size * 0.62f, c + dir * reach, k);
                    // The upper hull lies flat under the sky, so it takes the sun's strength times the sine of its height.
                    text = (up * 180.0 / Math.PI).ToString("0") + "° above the horizon\n"
                        + (Sun.FluxAtOneAU / (au * au) * Math.Max(0.0, height)).ToString("#,0") + " W/m² on the upper hull";
                }
                else text = "night";
                if (body != null) text += "\n" + body;
            }
            else if (dark)
            {
                text = "eclipsed\n" + shade;
            }
            else
            {
                // On the deck plan: the way the light travels, away from the sun. Screen y runs down.
                Vector2 dir = new Vector2((float)-wx, (float)wy);
                Ray(c + dir * size * 0.62f, c + dir * size * 1.7f, k);
                text = (Sun.FluxAtOneAU / (au * au)).ToString("#,0") + " W/m²";
            }

            if (label == null)
                label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold, wordWrap = false };
            label.fontSize = Mathf.RoundToInt(12f * k);
            Rect box = new Rect(c.x - 150f * k, c.y + size * (landed ? 1.65f : dark ? 0.85f : 1.9f), 300f * k, 64f * k);
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(box.x + k, box.y + k, box.width, box.height), text, label);
            GUI.color = Amber;
            GUI.Label(box, text, label);
            GUI.color = old;
        }

        /// <summary>A ray with an arrowhead at its far end.</summary>
        private void Ray(Vector2 from, Vector2 to, float k)
        {
            Line(from, to, 2f * k);
            Vector2 back = (from - to).normalized;
            Vector2 side = new Vector2(-back.y, back.x);
            Line(to, to + (back + side * 0.6f) * 8f * k, 2f * k);
            Line(to, to + (back - side * 0.6f) * 8f * k, 2f * k);
        }

        private void Line(Vector2 a, Vector2 b, float width)
        {
            Vector2 d = b - a;
            float length = d.magnitude;
            if (!(length > 0.01f)) return;
            Matrix4x4 old = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, length, width), dotTex);
            GUI.matrix = old;
        }

        private void MakeTextures()
        {
            dotTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            dotTex.SetPixel(0, 0, Color.white);
            dotTex.Apply();
            const int n = 64;
            sunTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            ringTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - n * 0.5f, dy = y + 0.5f - n * 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / (n * 0.5f);              // 0 at the centre, 1 at the edge
                    // The sun: a disc, with eight short rays round it.
                    float disc = Mathf.Clamp01((0.42f - r) * 16f);
                    float turn = Mathf.Atan2(dy, dx) * 8f / (2f * Mathf.PI);
                    float off = Mathf.Abs(turn - Mathf.Round(turn)) * 2f * Mathf.PI / 8f * r * (n * 0.5f);   // pixels from the nearest ray's line
                    float ray = r > 0.56f && r < 0.94f ? Mathf.Clamp01(1.6f - off) : 0f;
                    sunTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Max(disc, ray)));
                    // The ring: an outline circle.
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.88f) * (n * 0.5f) / 1.6f);
                    ringTex.SetPixel(x, y, new Color(1f, 1f, 1f, ring));
                }
            sunTex.Apply();
            ringTex.Apply();
        }
    }

    /// <summary>
    /// EXPERIMENTAL. Reflected sunlight inside a hull. Where a sunbeam comes in through a gap,
    /// crosses floor and lands on a wall, a soft lamp is placed at that spot so the compartment
    /// round it is lit by the reflection, in the colour of what the beam landed on. The lamps are
    /// the game's own, raised and flattened so they give an even wash, with a feathered edge.
    /// The game clips them by walls itself. Only redone when the sun moves round or a hull changes.
    /// </summary>
    internal class Bounce : MonoBehaviour
    {
        private class Spot
        {
            public Ship Ship;
            public double X, Y, R, G, B;
            public float Z;
            public int Rays;
        }

        private class Lamp
        {
            public Visibility Vis;
            public Transform Holder;
        }

        private static readonly System.Reflection.FieldInfo HeightField = AccessTools.Field(typeof(Visibility), "fLightZ");
        private static readonly System.Reflection.FieldInfo FalloffField = AccessTools.Field(typeof(Visibility), "nLightFalloff");
        private static readonly System.Reflection.FieldInfo RendererField = AccessTools.Field(typeof(Visibility), "mr");

        private readonly List<Spot> spots = new List<Spot>();
        private readonly List<Lamp> lamps = new List<Lamp>();
        private readonly Dictionary<int, Color> shades = new Dictionary<int, Color>();
        private Texture2D feather;
        private float surveyed = -10f;
        private int surveyKey;
        private double surveyAngle = 1000.0;
        private float lastStrength = -1f, lastReach = -1f, lastMost = -1f;

        internal static int Lamps, Rays;
        internal static double SurveyMs;

        private void LateUpdate()
        {
            try
            {
                bool on = Plugin.SunEnabled.Value && Plugin.SunLight.Value && Plugin.BounceEnabled.Value;
                CondOwner crew = on ? CrewSim.GetSelectedCrew() : null;
                Ship ship = crew != null ? crew.ship : null;
                if (ship == null) { Drop(0); surveyKey = 0; return; }
                if (Time.unscaledTime - surveyed < 1f && Time.unscaledTime >= surveyed) return;
                surveyed = Time.unscaledTime;

                double wx, wy, au, height;
                string shade, body;
                bool lit = Sun.Direction(ship, out wx, out wy, out au, out shade) && shade == null && !Sun.Grounded(ship, out height, out body);
                if (!lit) { Drop(0); surveyKey = 0; return; }

                int key = 17;
                IEnumerable<Ship> loaded = CrewSim.GetAllLoadedShips();
                if (loaded == null) { Drop(0); return; }
                foreach (Ship s in loaded)
                    if (Counts(s))
                        unchecked { key = key * 31 + s.aTiles.Count * 7 + Mathf.RoundToInt(s.vShipPos.x) * 13 + Mathf.RoundToInt(s.vShipPos.y) * 17 + (s.aRooms != null ? s.aRooms.Count : 0); }
                unchecked { key = key * 31 + (CrewSim.blocks != null ? CrewSim.blocks.Count : 0); }     // a door opening or closing changes what stops light
                double angle = Math.Atan2(wy, wx);
                double moved = Math.Abs(Math.Atan2(Math.Sin(angle - surveyAngle), Math.Cos(angle - surveyAngle)));
                bool tuned = lastStrength != Plugin.BounceStrength.Value || lastReach != Plugin.BounceReach.Value || lastMost != Plugin.BounceLamps.Value;
                if (key == surveyKey && surveyAngle < 100.0 && moved < 2.0 * Math.PI / 180.0 && !tuned && Alive()) return;
                surveyKey = key;
                surveyAngle = angle;
                lastStrength = Plugin.BounceStrength.Value; lastReach = Plugin.BounceReach.Value; lastMost = Plugin.BounceLamps.Value;

                System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
                spots.Clear();
                Rays = 0;
                Blocks();
                foreach (Ship s in loaded)
                    if (Counts(s)) Walk(s, wx, wy);
                spots.Sort((a, b) => b.Rays.CompareTo(a.Rays));
                Place();
                SurveyMs = watch.Elapsed.TotalMilliseconds;
            }
            catch (Exception e)
            {
                Report.Once("Reflected sunlight failed", e);
            }
        }

        private static bool Counts(Ship s)
        {
            return s != null && s.aTiles != null && s.gameObject != null && s.LoadState >= Ship.Loaded.Edit && (s.objSS == null || !s.objSS.bIsBO);
        }

        /// <summary>False if a lamp has gone with its ship, so the lot is laid out again.</summary>
        private bool Alive()
        {
            for (int i = 0; i < lamps.Count; i++)
                if (lamps[i].Vis == null || lamps[i].Holder == null) return false;
            return true;
        }

        // What stops light, taken from the game's own list: the same blocks its lamps are clipped by.
        // Glass is left out, as the game leaves it out, and an open door has no block at all.
        private readonly Dictionary<long, List<Block>> solid = new Dictionary<long, List<Block>>();
        private readonly Stack<List<Block>> spare = new Stack<List<Block>>();
        private readonly HashSet<long> glass = new HashSet<long>();

        private static long Cell(int x, int y) { return ((long)x << 32) ^ (uint)y; }

        private void Blocks()
        {
            foreach (List<Block> list in solid.Values) { list.Clear(); spare.Push(list); }
            solid.Clear();
            glass.Clear();
            if (CrewSim.blocks == null) return;
            foreach (Block block in CrewSim.blocks)
            {
                if (block == null) continue;
                if (block.bIsGlass)
                {
                    glass.Add(Cell(Mathf.FloorToInt(block.x), Mathf.FloorToInt(block.y)));
                    continue;
                }
                int x0 = Mathf.FloorToInt(block.x - block.rx), x1 = Mathf.FloorToInt(block.x + block.rx);
                int y0 = Mathf.FloorToInt(block.y - block.ry), y1 = Mathf.FloorToInt(block.y + block.ry);
                if (x1 - x0 > 8 || y1 - y0 > 8) continue;              // nothing that size is a wall or a door
                for (int x = x0; x <= x1; x++)
                    for (int y = y0; y <= y1; y++)
                    {
                        long key = Cell(x, y);
                        List<Block> list;
                        if (!solid.TryGetValue(key, out list))
                        {
                            list = spare.Count > 0 ? spare.Pop() : new List<Block>(2);
                            solid[key] = list;
                        }
                        list.Add(block);
                    }
            }
        }

        private bool Stops(double x, double y)
        {
            List<Block> list;
            if (!solid.TryGetValue(Cell((int)Math.Floor(x), (int)Math.Floor(y)), out list)) return false;
            for (int i = 0; i < list.Count; i++)
            {
                Block b = list[i];
                if (Math.Abs(x - b.x) <= b.rx && Math.Abs(y - b.y) <= b.ry) return true;
            }
            return false;
        }

        /// <summary>
        /// Sends parallel rays across the ship from the sun's side and notes where one crosses floor
        /// and then meets something solid. Windows and open doors let the light through.
        /// </summary>
        private void Walk(Ship ship, double wx, double wy)
        {
            float minX = ship.vShipPos.x - 0.5f, maxX = ship.vShipPos.x + ship.nCols - 0.5f;
            float maxY = ship.vShipPos.y + 0.5f, minY = ship.vShipPos.y - ship.nRows + 0.5f;
            double cx = (minX + maxX) * 0.5, cy = (minY + maxY) * 0.5;
            double reach = 0.5 * Math.Sqrt((maxX - minX) * (maxX - minX) + (maxY - minY) * (maxY - minY)) + 1.0;
            double dx = -wx, dy = -wy;              // the way the light travels
            double px = -dy, py = dx;               // across the beam
            const double across = 0.5, along = 0.25;
            for (double k = -reach; k <= reach; k += across)
            {
                double x = cx + px * k - dx * reach, y = cy + py * k - dy * reach;
                Tile last = null, floor = null;
                bool lastOutside = true;
                int crossed = 0;
                Rays++;
                for (double t = 0.0; t <= 2.0 * reach; t += along, x += dx * along, y += dy * along)
                {
                    if (x < minX || x > maxX || y < minY || y > maxY) { if (crossed > 0) break; continue; }
                    if (Stops(x, y))
                    {
                        // Solid. If the ray reached it across floor, that is a beam landing inside the hull.
                        if (crossed > 0 && floor != null && floor.tf != null && Own(ship, floor))
                        {
                            Tile hit = ship.GetTileAtWorldCoords1((float)x, (float)y, true);
                            Land(ship, floor, hit != null && hit.coProps != null ? hit : floor);
                        }
                        break;
                    }
                    Tile tile = ship.GetTileAtWorldCoords1((float)x, (float)y, true);
                    if (tile == last && !lastOutside) continue;
                    last = tile;
                    if (tile == null || !tile.IsShipTileOrSub)
                    {
                        lastOutside = true;
                        crossed = 0;                // out the far side of an open deck: nothing to land on
                        floor = null;
                        continue;
                    }
                    lastOutside = false;
                    if (tile.IsPortal) continue;                     // a door with nothing stopping light is open: the light carries on
                    if (tile.IsWall)
                    {
                        // A wall with no block of its own still stops light unless it is glass.
                        if (glass.Contains(Cell((int)Math.Floor(x), (int)Math.Floor(y)))) continue;
                        if (crossed > 0 && floor != null && floor.tf != null && Own(ship, floor)) Land(ship, floor, tile);
                        break;
                    }
                    crossed++;
                    floor = tile;
                }
            }
        }

        private static bool Own(Ship ship, Tile tile)
        {
            Vector3 at = tile.tf.position;
            return ship.GetTileAtWorldCoords1(at.x, at.y, false) == tile;
        }

        private void Land(Ship ship, Tile floor, Tile wall)
        {
            Vector3 at = floor.tf.position;
            Color surface = Shade(wall);
            Color deck = Shade(floor);
            double r = (surface.r * 2.0 + deck.r) / 3.0, g = (surface.g * 2.0 + deck.g) / 3.0, b = (surface.b * 2.0 + deck.b) / 3.0;
            for (int i = 0; i < spots.Count; i++)
            {
                Spot s = spots[i];
                if (s.Ship != ship) continue;
                double sx = s.X / s.Rays - at.x, sy = s.Y / s.Rays - at.y;
                if (sx * sx + sy * sy > 3.5 * 3.5) continue;
                s.X += at.x; s.Y += at.y; s.R += r; s.G += g; s.B += b; s.Rays++;
                return;
            }
            spots.Add(new Spot { Ship = ship, X = at.x, Y = at.y, Z = at.z, R = r, G = g, B = b, Rays = 1 });
        }

        /// <summary>The average colour of a tile's own picture: what it would reflect. Grey if it cannot be read.</summary>
        private Color Shade(Tile tile)
        {
            Color fallback = new Color(0.4f, 0.4f, 0.4f, 1f);
            try
            {
                CondOwner co = tile != null ? tile.coProps : null;
                Item item = co != null ? co.Item : null;
                Renderer rend = item != null ? item.rend : null;
                Material mat = rend != null ? rend.sharedMaterial : null;
                Texture tex = mat != null && mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                if (tex == null) return fallback;
                int id = tex.GetInstanceID();
                Color known;
                if (shades.TryGetValue(id, out known)) return known;
                // Shrink the picture to a few pixels on the graphics card and read those back: works whether or not the game kept a readable copy.
                RenderTexture small = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32);
                RenderTexture before = RenderTexture.active;
                Graphics.Blit(tex, small);
                RenderTexture.active = small;
                Texture2D read = new Texture2D(8, 8, TextureFormat.RGBA32, false);
                read.ReadPixels(new Rect(0, 0, 8, 8), 0, 0);
                read.Apply();
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(small);
                Color[] px = read.GetPixels();
                UnityEngine.Object.Destroy(read);
                float r = 0f, g = 0f, b = 0f, a = 0f;
                for (int i = 0; i < px.Length; i++) { r += px[i].r * px[i].a; g += px[i].g * px[i].a; b += px[i].b * px[i].a; a += px[i].a; }
                known = a > 0.01f ? new Color(r / a, g / a, b / a, 1f) : fallback;
                shades[id] = known;
                return known;
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        private void Place()
        {
            // One ray alone is as likely a slip past a wall's corner as a real gap, so it takes two.
            spots.RemoveAll(sp => sp.Rays < 2);
            int want = Math.Min(spots.Count, Mathf.RoundToInt(Plugin.BounceLamps.Value));
            Color sun = SunLightPatch.Colour;
            float strength = Plugin.BounceStrength.Value;
            int made = 0;
            for (int i = 0; i < want; i++)
            {
                Spot s = spots[i];
                if (s.Ship == null || s.Ship.gameObject == null) continue;
                float width = Mathf.Clamp01(s.Rays / 6f);                    // rays are half a tile apart: a beam three tiles wide is "full"
                Color c = new Color(
                    sun.r * (float)(s.R / s.Rays) * strength * width,
                    sun.g * (float)(s.G / s.Rays) * strength * width,
                    sun.b * (float)(s.B / s.Rays) * strength * width, 1f);
                if (c.r + c.g + c.b < 0.01f) continue;
                Lamp lamp = made < lamps.Count ? lamps[made] : null;
                if (lamp != null && (lamp.Vis == null || lamp.Holder == null)) { Scrap(lamp); lamp = null; }
                if (lamp == null)
                {
                    lamp = Make(s.Ship);
                    if (lamp == null) break;
                    if (made < lamps.Count) lamps[made] = lamp; else lamps.Add(lamp);
                }
                if (lamp.Holder.parent != s.Ship.gameObject.transform) lamp.Holder.SetParent(s.Ship.gameObject.transform);
                lamp.Holder.position = new Vector3((float)(s.X / s.Rays), (float)(s.Y / s.Rays), s.Z);
                lamp.Vis.LightColor = c;
                lamp.Vis.Radius = Mathf.Min(16f, Plugin.BounceReach.Value + Mathf.Min(8, s.Rays) * 0.4f);
                lamp.Vis.bRedraw = true;
                if (lamp.Vis.GO != null && !lamp.Vis.GO.activeSelf) lamp.Vis.GO.SetActive(true);
                made++;
            }
            Drop(made);
            Lamps = made;
        }

        private Lamp Make(Ship ship)
        {
            if (Visibility.visTemplate == null) return null;
            if (feather == null) feather = Feather();
            Transform holder = new GameObject("AdAsperaBounce").transform;
            holder.SetParent(ship.gameObject.transform);
            Visibility vis = UnityEngine.Object.Instantiate(Visibility.visTemplate);
            vis.GO.name = "AdAsperaBounce";
            vis.Parent = holder;
            vis.tfParent = holder;
            vis.transform.localPosition = Vector3.zero;
            vis.ptOffset = default(Vector2);
            // High and flat: an even wash and not a hot spot. See the stock notes on the light shader.
            if (HeightField != null) HeightField.SetValue(vis, 1f);
            if (FalloffField != null) FalloffField.SetValue(vis, 1);
            MeshRenderer mr = RendererField != null ? RendererField.GetValue(vis) as MeshRenderer : null;
            if (mr != null) mr.material.SetTexture("_CookieTex", feather);
            CrewSim.aLights.Add(vis);
            vis.GO.SetActive(true);
            return new Lamp { Vis = vis, Holder = holder };
        }

        /// <summary>Switches off and removes every lamp from this one on.</summary>
        private void Drop(int keep)
        {
            for (int i = lamps.Count - 1; i >= keep; i--)
            {
                Scrap(lamps[i]);
                lamps.RemoveAt(i);
            }
            if (keep == 0) Lamps = 0;
        }

        private static void Scrap(Lamp lamp)
        {
            try
            {
                if (lamp.Vis != null)
                {
                    CrewSim.aLights.Remove(lamp.Vis);
                    UnityEngine.Object.Destroy(lamp.Vis.gameObject);
                }
                if (lamp.Holder != null) UnityEngine.Object.Destroy(lamp.Holder.gameObject);
            }
            catch (Exception) { }
        }

        /// <summary>A round patch that fades to nothing at its rim, so the lamp has no hard edge.</summary>
        private static Texture2D Feather()
        {
            const int n = 64;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - n * 0.5f, dy = y + 0.5f - n * 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / (n * 0.5f);
                    float a = Mathf.Clamp01(1f - r);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                }
            tex.Apply();
            return tex;
        }
    }

    /// <summary>
    /// The game lights ships with a sun that always sits up and to the left of the ship's heading.
    /// This turns that light to where the sun really is on the deck plan, and puts it out when a
    /// planet or moon is in the way. The lights themselves are the game's own.
    /// </summary>
    [HarmonyPatch(typeof(ParallaxController), "Update")]
    internal static class SunLightPatch
    {
        private const float StockBearing = 135f;        // the game's sun lights sit at (-250, 250)
        private static float lastAngle = 1000f;
        private static bool lastDark, wasOn, shaded, tinted;
        internal static Color Colour = new Color(1f, 0.95f, 0.85f, 1f);
        private static int lastBlocking = -1;
        private static float shadeChecked = -10f;
        private static Ship shadeShip;

        private static void Postfix(HashSet<Visibility> ___aLightsSuns)
        {
            try
            {
                if (___aLightsSuns == null || CrewSim.goSun == null) return;
                foreach (Visibility first in ___aLightsSuns)
                {
                    if (first != null && !tinted) Colour = first.LightColor;       // what the bounce lamps reflect
                    break;
                }
                bool on = Plugin.SunEnabled.Value && Plugin.SunLight.Value;
                if (!on)
                {
                    if (wasOn) { SunColour.Restore(___aLightsSuns); SunColour.Moon(null, false, false); Apply(___aLightsSuns, false, true); tinted = false; }      // hand the lights back as the game had them
                    wasOn = false;
                    return;
                }
                CondOwner crew = CrewSim.GetSelectedCrew();
                Ship ship = crew != null ? crew.ship : null;
                double wx, wy, r;
                if (!Sun.Bearing(ship, out wx, out wy, out r)) return;
                // Which way the light falls is cheap and has to follow the ship as it turns. Whether a
                // planet is in the way means walking every body in the system, so that is checked less often.
                if (ship != shadeShip || Time.unscaledTime - shadeChecked > 0.5f || Time.unscaledTime < shadeChecked)
                {
                    string shade;
                    shadeShip = ship;
                    shadeChecked = Time.unscaledTime;
                    shaded = Sun.Direction(ship, out wx, out wy, out r, out shade) && shade != null;
                }
                wasOn = true;
                float angle = (float)(Math.Atan2(wy, wx) * 180.0 / Math.PI) - StockBearing;
                CrewSim.goSun.transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
                bool dark = shaded;
                bool turned = Mathf.Abs(Mathf.DeltaAngle(angle, lastAngle)) > 0.2f;
                // The game only redraws lamps within a few tiles of a wall, door or window that changes. The sun
                // is hundreds of tiles off, so its beam would keep its old shape until the ship next turned.
                int blocking = CrewSim.blocks != null ? CrewSim.blocks.Count : 0;
                bool opened = blocking != lastBlocking;
                lastBlocking = blocking;
                bool changed = turned || dark != lastDark || opened;
                if (changed)
                {
                    lastAngle = angle;
                    lastDark = dark;
                }
                // Every frame, so lights made for a new backdrop follow too.
                if (Plugin.SunAirLight.Value && SunColour.Suns(___aLightsSuns)) { tinted = true; SunColour.Step(ship, ___aLightsSuns, turned || opened); }
                else
                {
                    if (tinted) { SunColour.Restore(___aLightsSuns); tinted = false; changed = true; }
                    SunColour.WorkNow(ship);
                    Apply(___aLightsSuns, dark, changed);
                }
                SunColour.Moon(ship, SunColour.Suns(___aLightsSuns), opened);
            }
            catch (Exception e)
            {
                Report.Once("Sun light step failed", e);
            }
        }

        private static void Apply(HashSet<Visibility> lights, bool dark, bool redraw)
        {
            foreach (Visibility light in lights)
            {
                if (light == null || light.GO == null) continue;
                if (light.GO.activeSelf == dark) light.GO.SetActive(!dark);
                if (redraw) light.bRedraw = true;
            }
        }
    }

    /// <summary>
    /// The hull survey is only redone when the game rebuilds a ship's rooms (a compartment sealed,
    /// breached, built or removed), turns its deck plan, or docks or undocks it.
    /// </summary>
    [HarmonyPatch(typeof(Ship), "CreateRooms")]
    internal static class RoomsRebuiltPatch
    {
        // A rebuild made in play replaces every room with a new one. The game carries the air
        // over; the walls' temperature has to be carried here, tile by tile, or the new rooms
        // would start at whatever their air happens to be (near nothing, in a vented room).
        // Remembered per deck tile, so a compartment that was open to space for a while (and so
        // was no room at all) gets its walls back as they were when it is sealed again.
        private sealed class Kept { public double Temp; }
        private static readonly ConditionalWeakTable<Tile, Kept> Walls = new ConditionalWeakTable<Tile, Kept>();

        private static void Prefix(Ship __instance, out bool __state)
        {
            __state = false;        // whether the ship had rooms with a wall temperature before this rebuild
            try
            {
                if (__instance == null || __instance.aRooms == null) return;
                foreach (Room r in __instance.aRooms)
                {
                    if (r == null || r.CO == null || r.aTiles == null || r.Void) continue;
                    double t = RoomThermal.StructureTemp(r.CO);
                    if (!(t > 1.0)) continue;
                    __state = true;
                    foreach (Tile tile in r.aTiles)
                        if (tile != null) Walls.GetOrCreateValue(tile).Temp = t;
                }
            }
            catch (Exception e) { Report.Once("Could not note wall temperatures before a room rebuild", e); }
        }

        private static void Postfix(Ship __instance, bool __state)
        {
            try
            {
                // A ship being generated or loaded has no rooms yet: leave it to start from its air.
                if (__state && __instance != null && __instance.aRooms != null)
                    foreach (Room r in __instance.aRooms)
                    {
                        if (r == null || r.CO == null || r.aTiles == null || r.Void) continue;
                        if (r.CO.GetCondAmount(RoomThermal.StructureStat) > 1.0) continue;      // loaded from a save
                        // Deck that was in no room before is new construction: it comes in at
                        // the temperature bare hull has out here.
                        double sum = 0.0, cold = RoomThermal.Ambient(__instance); int count = 0;
                        foreach (Tile tile in r.aTiles)
                        {
                            if (tile == null) continue;
                            Kept k;
                            sum += Walls.TryGetValue(tile, out k) && k.Temp > 1.0 ? k.Temp : cold;
                            count++;
                        }
                        if (count > 0) r.CO.SetCondAmount(RoomThermal.StructureStat, sum / count);
                    }
            }
            catch (Exception e) { Report.Once("Could not carry wall temperatures across a room rebuild", e); }
            RoomThermal.InvalidateGroup(__instance);
        }
    }

    [HarmonyPatch(typeof(Ship), "RotateCW")]
    internal static class PlanTurnedPatch
    {
        private static void Postfix(Ship __instance) { RoomThermal.InvalidateGroup(__instance); }
    }

    [HarmonyPatch(typeof(Ship), "Dock", new Type[] { typeof(Ship), typeof(bool), typeof(string), typeof(string) })]
    internal static class DockedPatch
    {
        private static void Postfix(Ship __instance, Ship dockingTarget)
        {
            RoomThermal.InvalidateGroup(__instance);
            RoomThermal.InvalidateGroup(dockingTarget);
        }
    }

    [HarmonyPatch(typeof(Ship), "Undock")]
    internal static class UndockedPatch
    {
        private static void Prefix(Ship __instance, Ship objShip)
        {
            // Before they part, while each still knows who it is docked to.
            RoomThermal.InvalidateGroup(__instance);
            RoomThermal.InvalidateGroup(objShip);
        }

        private static void Postfix(Ship __instance, Ship objShip)
        {
            RoomThermal.Invalidate(__instance);
            RoomThermal.Invalidate(objShip);
        }
    }

    /// <summary>
    /// The game damages a vessel once its pressure is more than its rating (plus 150 kPa) above
    /// the room's. Stock canisters are full to exactly their rating at 293 K, which was harmless
    /// while their gas never changed temperature. Now that it follows the room, a full canister
    /// in a room at 297 K is already over. This gives vessels a margin above their rating, as
    /// real cylinders have, so overpressure is still a hazard but an ordinary warm room is not.
    /// Walls and doors keep the game's limit.
    /// </summary>
    [HarmonyPatch(typeof(GasContainer), "CheckPressureDifference", new Type[] { typeof(GasContainer), typeof(GasContainer), typeof(Vector2), typeof(CondOwner) })]
    internal static class BurstMarginPatch
    {
        private static bool Prefix(GasContainer a, GasContainer b, CondOwner coContainer)
        {
            try
            {
                if (coContainer == null || a == null || b == null || !Plugin.ThermalEnabled.Value) return true;
                double margin = Plugin.BurstMargin.Value;
                if (!(margin > 1.0)) return true;
                double rated = coContainer.GetCondAmount("StatGasPressureMax", false);
                if (!(rated > 0.0)) return true;
                CondOwner roomCo = b.GetComponent<CondOwner>();
                if (roomCo == null) return true;
                double difference = Math.Abs(coContainer.GetCondAmount("StatGasPressure") - roomCo.GetCondAmount("StatGasPressure"));
                return difference > rated * margin + 150.0;      // within the margin: no damage
            }
            catch (Exception e)
            {
                Report.Once("Burst margin check failed", e);
                return true;
            }
        }
    }

    /// <summary>
    /// The item info panel (the one that lists a selected item's gas temperature and contents) gains
    /// rows for what this mod tracks: battery temperature, what a heater or cooler is doing, and an
    /// antenna's role and draw. The rows are built from the panel's own row prefab.
    /// </summary>
    internal static class InfoRows
    {
        internal class Row
        {
            public NumbElement Element;
            public string Label, Help;
            public Func<string> Value;
        }

        private static readonly ConditionalWeakTable<NumberModule, List<Row>> Shown = new ConditionalWeakTable<NumberModule, List<Row>>();
        private static bool warned;
        private const string Key = "AdAspera";          // stands in for a condition name; never looked up

        private static string Watts(double w) { return w.ToString("#,0") + " W"; }

        /// <summary>The rows for one item, or none.</summary>
        private static List<Row> For(CondOwner co)
        {
            List<Row> rows = Stock(co);
            IEnumerable<Radiators.Row> more = Radiators.Rows == null ? null : Radiators.Rows(co);
            if (more != null)
                foreach (Radiators.Row row in more) rows.Add(new Row { Label = row.Label, Help = row.Help, Value = row.Value });
            return rows;
        }

        private static List<Row> Stock(CondOwner co)
        {
            List<Row> rows = new List<Row>();
            TankJackets.Jacket jacket = TankJackets.On(co) ?? TankJackets.Of(co);
            if (jacket != null)
            {
                foreach (string[] line in TankJackets.Lines(jacket))
                {
                    string label = line[0];
                    rows.Add(new Row { Label = label, Help = line[1], Value = () => TankJackets.Read(jacket, label, MathUtils.GetTemperatureString, Watts) });
                }
                return rows;
            }
            double temp;
            if (Plugin.BatteriesEnabled.Value && BatteryThermal.TryGetTemp(co, out temp))
            {
                rows.Add(new Row
                {
                    Label = "Temperature",
                    Help = "The battery warms as it charges and discharges. Its fans shed the heat to the room's air, so it runs hot in thin air and cooks in vacuum. Damage starts at " + MathUtils.GetTemperatureString(Plugin.BatteryDamageTemp.Value) + ".",
                    Value = () => { double t; return BatteryThermal.TryGetTemp(co, out t) ? MathUtils.GetTemperatureString(t) : "-"; }
                });
                if (Plugin.BatteryRunaway.Value)
                    rows.Add(new Row
                    {
                        Label = "State",
                        Help = "At " + MathUtils.GetTemperatureString(Plugin.BatteryCutoutTemp.Value) + " a battery disconnects itself until it has cooled to "
                            + MathUtils.GetTemperatureString(Plugin.BatteryReconnectTemp.Value) + ". The cutout rarely fails, but more often on a battery in poor condition. Hotter still, it fails in stages. LEAKING from " + MathUtils.GetTemperatureString(Plugin.BatteryDamageTemp.Value)
                            + ": its charge drains away as heat inside it. VENTING from " + MathUtils.GetTemperatureString(Plugin.BatteryVentTemp.Value)
                            + ": it dumps its oxygen and smoke into the room, and the charge goes with it. BURNING from " + MathUtils.GetTemperatureString(Plugin.BatteryIgniteTemp.Value)
                            + ": everything left in it comes out as heat. It carries its own oxygen, so vacuum does not put it out. Only cooling it does.",
                        Value = () => BatteryThermal.Describe(co)
                    });
                return rows;
            }

            CoolerPatch.Reading hv;
            if (CoolerPatch.Readings.TryGetValue(co, out hv))
            {
                if (hv.IsHeater)
                {
                    rows.Add(new Row { Label = "Heating", Help = "Heat going into the room now. A heater gives out the power it draws.",
                        Value = () => hv.Shed > 0.0 ? Watts(hv.Shed) : "idle" });
                }
                else
                {
                    rows.Add(new Row { Label = "Cooling", Help = "Heat being taken out of the room now.",
                        Value = () => hv.Cooling > 0.0 ? Watts(hv.Cooling) : (string.IsNullOrEmpty(hv.Note) ? "idle" : hv.Note) });
                    rows.Add(new Row { Label = "Power", Help = "Electricity drawn now. The hotter the radiator has to run, the more each watt of cooling costs.",
                        Value = () => Watts(hv.Electric > 0.0 ? hv.Electric : Plugin.IdleDraw.Value) });
                    rows.Add(new Row { Label = "Radiator", Help = "How hot the outside radiator is running to shed the heat. Sunlight on it has to be shed too, and the figure says how much that is. Docked on the ground the radiator is on the upper hull, so shades built on the deck do not cover it. At its limit the cooler moves less heat.",
                        Value = () => !hv.Outside || !(hv.Cooling > 0.0) ? "-" : MathUtils.GetTemperatureString(hv.HotTemp)
                            + (hv.Note != null && hv.Note.IndexOf("limit", StringComparison.Ordinal) >= 0 ? " (limit)" : (hv.SunLoad >= 0.5 ? " (sun adds " + Watts(hv.SunLoad) + ")" : "")) });
                    if (Plugin.RadiatorClearance.Value)
                        rows.Add(new Row { Label = "View", Help = "How much of its view of space the radiator has lost to your own hull, docked ships and other radiators within 10 tiles in front of it. A blocked radiator sheds less, so it runs hotter, and the cooler draws more power because of that.",
                            Value = () => !hv.Outside ? "-" : hv.View < 0.995 ? ((1.0 - hv.View) * 100.0).ToString("0") + "% lost" : "clear" });
                }
                rows.Add(new Row { Label = "Duty", Help = "Share of roughly the last ten minutes spent working. Near 100% means this unit cannot keep up alone.",
                    Value = () => (hv.Duty * 100.0).ToString("0") + "%" });
                return rows;
            }

            Equipment.Info eq;
            if (Plugin.AntennasEnabled.Value && co.HasCond("IsAntennaXPDR") && co.HasCond("IsInstalled"))
            {
                rows.Add(new Row { Label = "Role", Help = "One antenna is the primary. Any others are backups, and one takes over if the primary stops.",
                    Value = () => co.HasCond("IsOff") ? "off" : (Equipment.Infos.TryGetValue(co, out eq) && eq.Watts > 0.0 ? (eq.Primary ? "primary" : "backup") : "-") });
                rows.Add(new Row { Label = "Power", Help = "Average electricity drawn. It rises with distance from traffic control.",
                    Value = () => !co.HasCond("IsOff") && Equipment.Infos.TryGetValue(co, out eq) && eq.Watts > 0.0 ? Watts(eq.Watts) : "-" });
            }
            return rows;
        }

        [HarmonyPatch(typeof(NumberModule), "SetData")]
        internal static class Build
        {
            private static readonly System.Reflection.FieldInfo Marked = AccessTools.Field(typeof(ModuleBase), "_IsMarkedForDestroy");

            private static void Postfix(NumberModule __instance, CondOwner co, Transform ____tfNumbContainer, GameObject ____numberElement)
            {
                try
                {
                    if (co == null || ____tfNumbContainer == null || ____numberElement == null) return;
                    List<Row> rows = For(co);
                    if (rows.Count == 0) return;
                    Condition like = DataHandler.GetCond("StatGasTemp");
                    Color colour = like != null ? DataHandler.GetColor(like.strColor) : Color.white;
                    foreach (Row row in rows)
                    {
                        row.Element = UnityEngine.Object.Instantiate(____numberElement, ____tfNumbContainer).GetComponent<NumbElement>();
                        if (row.Element == null) continue;
                        row.Element.SetData(row.Label, Key, row.Value(), row.Help, colour);
                        row.Element.ForceMeshUpdate();
                    }
                    Shown.Remove(__instance);
                    Shown.Add(__instance, rows);
                    if (Marked != null) Marked.SetValue(__instance, false);     // the panel drops this section when the item has no stats of its own
                    LayoutRebuilder.ForceRebuildLayoutImmediate(__instance.transform as RectTransform);
                    LayoutRebuilder.ForceRebuildLayoutImmediate(__instance.transform.parent as RectTransform);
                }
                catch (Exception e)
                {
                    if (!warned) { warned = true; Plugin.Log.LogError("Info panel rows failed (reported once): " + e); }
                }
            }
        }

        [HarmonyPatch(typeof(NumberModule), "OnUpdateUI")]
        internal static class Refresh
        {
            private static void Postfix(NumberModule __instance)
            {
                try
                {
                    List<Row> rows;
                    if (!Shown.TryGetValue(__instance, out rows)) return;
                    Condition like = DataHandler.GetCond("StatGasTemp");
                    Color colour = like != null ? DataHandler.GetColor(like.strColor) : Color.white;
                    foreach (Row row in rows)
                        if (row.Element != null) row.Element.SetData(row.Label, Key, row.Value(), row.Help, colour);
                }
                catch (Exception e)
                {
                    if (!warned) { warned = true; Plugin.Log.LogError("Info panel rows failed (reported once): " + e); }
                }
            }
        }
    }

    /// <summary>
    /// Sunlight on crew outside the hull. Runs after the game's own body-temperature step.
    /// Someone in a sealed room, under a deck, behind the hull or in a planet's shadow gets none.
    /// A cooled suit carries sun heat away up to its limit and pays for it from the suit battery;
    /// what it cannot carry away warms the wearer, against the game's own temperature recovery.
    /// </summary>
    [HarmonyPatch(typeof(BodyTemp), "Exposure")]
    internal static class CrewSunPatch
    {
        internal class Reading { public bool Lit, Trapped; public double Absorbed, Cooled, Electric; public string Note = ""; }
        internal static readonly ConditionalWeakTable<CondOwner, Reading> Readings = new ConditionalWeakTable<CondOwner, Reading>();
        private const double BareAbsorb = 0.7;

        private static void Prefix(CondOwner ___coUs, out double __state)
        {
            __state = ___coUs != null ? ___coUs.GetCondAmount("StatSolidTemp") : 0.0;
        }

        private static void Postfix(double fHoursPassed, CondOwner ___coUs, double __state)
        {
            try
            {
                CondOwner co = ___coUs;
                if (co == null) return;
                Reading r = Readings.GetOrCreateValue(co);
                r.Lit = false; r.Absorbed = r.Cooled = r.Electric = 0.0; r.Note = "off"; r.Trapped = false;
                if (!Plugin.CrewEnabled.Value || co.ship == null || co.tf == null) return;
                if (!Plugin.CrewOthers.Value && !co.HasCond("IsPlayer") && !co.HasCond("IsPlayerCrew")) { r.Note = "not your crew"; return; }
                double hours = Math.Min(fHoursPassed, 0.25);
                if (!(hours > 0.0)) return;

                Vector3 at = co.tf.position;
                Room room = co.ship.GetRoomAtWorldCoords1(at, true);

                // A suit with its cooling off, in thin air: body heat has nowhere to go. The game adds
                // this heat itself but then cancels it with an automatic recovery; here it is kept.
                if (Plugin.SuitHeat.Value && __state > 1.0 && co.HasCond("IsWearingEVASuit") && !co.HasCond("IsWearingSuitCooled"))
                {
                    double pressure = room != null && room.CO != null ? room.CO.GetCondAmount("StatGasPressure") : 0.0;
                    double thin = 1.0 - Math.Min(1.0, Math.Max(0.0, pressure / Heat.Atmosphere));
                    double insulation = Math.Min(1.0, Math.Max(0.0, co.GetCondAmount("StatBodyInsulation")));
                    double gain = co.GetCondAmount("StatPassiveRewarmTemp") * insulation * thin * hours;
                    if (gain > 0.0)
                    {
                        double now = co.GetCondAmount("StatSolidTemp");
                        double floor = __state + gain;
                        if (now < floor) co.AddCondAmount("StatSolidTemp", floor - now);
                        if (co.mapInfo != null) co.mapInfo["Body Temp"] = MathUtils.GetTemperatureString(co.GetCondAmount("StatSolidTemp"));
                        r.Trapped = true;
                    }
                }
                if (!Plugin.SunEnabled.Value) { r.Note = "sun off"; return; }

                if (room != null && !room.Void) { r.Note = "indoors"; return; }
                double wx, wy, dist;
                string shade;
                if (!Sun.Direction(co.ship, out wx, out wy, out dist, out shade)) { r.Note = "no sun found"; return; }
                if (shade != null) { r.Note = "in the shadow of " + shade; return; }
                double up;
                string ground;
                bool landed = Sun.Grounded(co.ship, out up, out ground);
                if (landed ? Sun.UnderDeck(co.ship, at) : !Sun.Exposed(co.ship, at, wx, wy)) { r.Note = landed ? "under a roof" : "shaded by the hull"; return; }

                bool suited = co.HasCond("IsWearingEVASuit");
                double absorbed = Sun.FluxAtOneAU / (dist * dist) * Plugin.BodyArea.Value * (suited ? Plugin.SuitAbsorb.Value : BareAbsorb);
                double cooled = co.HasCond("IsWearingSuitCooled") ? Math.Min(absorbed, Plugin.SuitCooling.Value) : 0.0;
                r.Lit = true; r.Absorbed = absorbed; r.Note = "in direct sun";

                // The cooling loop works harder: extra draw on the suit's own battery. No charge, no cooling.
                if (cooled > 0.0 && Plugin.CoolingPower.Value > 0f)
                {
                    double watts = cooled * Plugin.CoolingPower.Value;
                    if (Draw(co, watts * hours / 1000.0)) r.Electric = watts;
                    else cooled = 0.0;
                }
                r.Cooled = cooled;

                double excess = absorbed - cooled;
                if (excess > 0.0 && Plugin.BodyHeating.Value > 0f)
                {
                    co.AddCondAmount("StatSolidTemp", excess * Plugin.BodyHeating.Value * hours);
                    if (co.mapInfo != null) co.mapInfo["Body Temp"] = MathUtils.GetTemperatureString(co.GetCondAmount("StatSolidTemp"));
                }
            }
            catch (Exception e)
            {
                Report.Once("Crew sunlight step failed", e);
            }
        }

        /// <summary>Takes energy (kWh) from the battery fitted in the worn suit. False if there is none with charge.</summary>
        private static bool Draw(CondOwner crew, double kWh)
        {
            CondTrigger isSuitBattery = DataHandler.GetCondTrigger("TIsPowerStorageEVA");
            if (isSuitBattery == null) return false;
            List<CondOwner> batteries = crew.GetCOs(true, isSuitBattery);
            if (batteries == null) return false;
            for (int i = 0; i < batteries.Count; i++)
            {
                CondOwner battery = batteries[i];
                // Only a battery fitted in a powered item (the suit), not a spare in a pocket.
                if (battery == null || battery.objCOParent == null || battery.objCOParent.Pwr == null) continue;
                double charge = battery.GetCondAmount("StatPower");
                if (!(charge > 0.0)) continue;
                battery.AddCondAmount("StatPower", -Math.Min(charge, kWh));
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Heaters and coolers, both of which are the game's Heater component. A cooler has a cold and
    /// a hot side: the heat taken out, plus the electricity used, must leave by the hot side, into
    /// the room there if it is a sealed room, otherwise through a radiator whose temperature is
    /// solved for and which has to shed any sunlight falling on it as well. A heater has one side
    /// and gives out the electricity it draws. Other one-sided heat sources are left to the game.
    /// </summary>
    /// <summary>
    /// A scrubber on a sensor works only while the alarm is tripped, so at the threshold it starts and
    /// stops every few seconds. Here a scrubber that has been set going finishes a cycle: for a few minutes
    /// it runs as if switched on by hand, then goes back to listening to its sensor.
    /// </summary>
    [HarmonyPatch(typeof(GasPump), "Respire2")]
    internal static class ScrubberCyclePatch
    {
        private class Cycle { public double Start = -1e30; }
        internal class Call { public bool Forced; public double Before; }
        private static readonly ConditionalWeakTable<GasPump, Cycle> Cycles = new ConditionalWeakTable<GasPump, Cycle>();
        private static readonly AccessTools.FieldRef<GasPump, double> Last = Field("_lastActivePump");
        internal static readonly AccessTools.FieldRef<GasPump, CondOwner> Owner = OwnerField();

        private static AccessTools.FieldRef<GasPump, double> Field(string name)
        {
            try { return AccessTools.Field(typeof(GasPump), name) != null ? AccessTools.FieldRefAccess<GasPump, double>(name) : null; }
            catch (Exception) { return null; }
        }
        private static AccessTools.FieldRef<GasPump, CondOwner> OwnerField()
        {
            try { return AccessTools.Field(typeof(GasPump), "co") != null ? AccessTools.FieldRefAccess<GasPump, CondOwner>("co") : null; }
            catch (Exception) { return null; }
        }

        private static void Prefix(GasPump __instance, out Call __state)
        {
            __state = null;
            try
            {
                double hold = Plugin.ScrubberCycle.Value;
                if (!(hold > 0.0) || Last == null || Owner == null) return;
                CondOwner co = Owner(__instance);
                if (co == null || co.Clock == null || co.Pwr == null || co.strName == null || co.strName.IndexOf("AtmoScrubber", StringComparison.Ordinal) < 0) return;
                __state = new Call { Before = Last(__instance) };
                Cycle cycle;
                if (!Cycles.TryGetValue(__instance, out cycle)) return;
                double into = co.Clock.Epoch - cycle.Start;
                if (into < 0.0 || into >= hold) return;
                if (!co.HasCond("IsPowered") || co.HasCond("IsOverrideOff") || co.HasCond("IsOverrideOn") || co.HasCond("IsSignalOff")) return;
                co.AddCondAmount("IsOverrideOn", 1.0);
                __state.Forced = true;
            }
            catch (Exception e) { Report.Once("Scrubber cycle start failed", e); }
        }

        private static void Postfix(GasPump __instance, Call __state)
        {
            if (__state == null) return;
            try
            {
                CondOwner co = Owner(__instance);
                if (co == null) return;
                if (__state.Forced) co.ZeroCondAmount("IsOverrideOn");
                double now = Last(__instance);
                // Set going by its sensor after standing idle: a new cycle starts here.
                if (!__state.Forced && now > __state.Before && now - __state.Before > 10.0) Cycles.GetOrCreateValue(__instance).Start = now;
            }
            catch (Exception e) { Report.Once("Scrubber cycle end failed", e); }
        }

        private static Exception Finalizer(GasPump __instance, Call __state, Exception __exception)
        {
            // Never leave the hand override on if the game's routine threw.
            try { if (__exception != null && __state != null && __state.Forced && Owner != null) { CondOwner co = Owner(__instance); if (co != null) co.ZeroCondAmount("IsOverrideOn"); } }
            catch (Exception) { }
            return __exception;
        }
    }

    /// <summary>
    /// The game has everyone breathe at one rate. Someone working out breathes several times harder: more
    /// oxygen in, more CO2 out, and more of whatever else is in the air.
    /// </summary>
    [HarmonyPatch(typeof(GasPump), "Respire2")]
    internal static class BreathPatch
    {
        private static void Prefix(GasPump __instance, ref float fCoeff)
        {
            try
            {
                if (ScrubberCyclePatch.Owner == null) return;
                CondOwner co = ScrubberCyclePatch.Owner(__instance);
                if (co == null || !co.HasCond("IsHuman")) return;
                Interaction doing = co.GetInteractionCurrent();
                string name = doing != null ? doing.strName : null;
                float harder = Plugin.ExerciseBreathing.Value;
                // A workout is as hard as the person makes it, whatever they weigh: at 2 g they walk where at
                // 1 g they would run. So exercise sets the rate by itself and weight adds nothing to it.
                if (harder > 1f && name != null && name.StartsWith("ACTExcercise", StringComparison.Ordinal) && name.IndexOf("Do", StringComparison.Ordinal) >= 0)
                {
                    fCoeff *= harder;
                    return;
                }
                // Carrying your own weight costs breath in proportion to it. Suits are left as the game has them.
                float per = Plugin.WeightBreathing.Value;
                if (per > 0f && co.ship != null && !co.HasCond("IsAirtight") && !co.HasCond("Sleeping") && !co.HasCond("SleepingComfortable") && !co.HasCond("SleepingMedical"))
                {
                    double g = co.ship.Gravity;
                    if (g > 1.0 && g < 20.0) fCoeff *= (float)(1.0 + per * (g - 1.0));
                }
            }
            catch (Exception e) { Report.Once("Exercise breathing failed", e); }
        }
    }

    /// <summary>
    /// EVA suit scrubbers: the game's HelmetCO2 and HelmetCO2Contam, which GasPump.Respire2 runs every second a suit is
    /// on someone and switched on. Each second it takes every bit of the listed gases out of the wearer's helmet (its
    /// fVol, 0.125 m3, is the helmet's own volume) and gives it to whatever it finds where the wearer stands: something
    /// airtight lying there (a bottle or canister on the floor), else the compartment there on the suit's ship or one
    /// docked to it. Its last resort, the suit's own airtight contents (CondOwner.GetCOsEarlyOut), never answers: that
    /// call's visitor keeps the first item it meets and never hands it on, so the list it returns holds only a null
    /// (1.1.0.4 to 1.1.0.13; tools/orbit-tests.sh section 11). Where no compartment is found the scrubber therefore
    /// does nothing at all, and the helmet fills with the wearer's breath. Here a suit on someone takes the game's own
    /// amount out of that person's helmet and keeps it, as a real suit's lithium hydroxide or metal-oxide bed does,
    /// wherever they stand. It goes nowhere else, so the game's own run is skipped and nothing is scrubbed twice.
    /// </summary>
    [HarmonyPatch(typeof(GasPump), "Respire2")]
    internal static class SuitScrubberPatch
    {
        internal const double R = 0.008314000442624092;      // the game's gas constant, kPa m3 per mol K
        internal static readonly AccessTools.FieldRef<GasPump, JsonGasRespire> Gr = Ref<JsonGasRespire>("gr");
        internal static readonly AccessTools.FieldRef<GasPump, CondTrigger> CtA = Ref<CondTrigger>("ctA"), CtB = Ref<CondTrigger>("ctB"),
            CtSignalMain = Ref<CondTrigger>("ctSignalMain"), CtSignalA = Ref<CondTrigger>("ctSignalA");
        internal static readonly AccessTools.FieldRef<GasPump, string> RemoteId = Ref<string>("strRemoteID");
        internal static readonly AccessTools.FieldRef<GasPump, bool> IsRespire = Ref<bool>("bRespire");
        private static readonly AccessTools.FieldRef<GasPump, double> LastPump = Ref<double>("_lastActivePump"), LastAir = Ref<double>("_lastActivePumpAir");

        private static AccessTools.FieldRef<GasPump, T> Ref<T>(string name)
        {
            try { return AccessTools.Field(typeof(GasPump), name) != null ? AccessTools.FieldRefAccess<GasPump, T>(name) : null; }
            catch (Exception) { return null; }
        }

        private static bool Ready
        {
            get { return ScrubberCyclePatch.Owner != null && Gr != null && CtA != null && CtSignalMain != null && CtSignalA != null && RemoteId != null && LastPump != null && LastAir != null; }
        }

        /// <summary>A suit scrubber: it takes gases from the person in the suit and gives each one back as it is (a filter, not
        /// a converter), with no condition on where it puts them and no charge of its own. HelmetCO2 and HelmetCO2Contam.</summary>
        internal static bool IsSuitScrubber(JsonGasRespire gr)
        {
            if (gr == null || gr.strCTA != "TIsAirtightHumanDeadOrAlive" || gr.aGases == null || gr.aGases.Length == 0) return false;
            if (!string.IsNullOrEmpty(gr.strSignalCTB) || !string.IsNullOrEmpty(gr.strChargeProfileUse)) return false;
            foreach (JsonGasRespireData g in gr.aGases)
                if (g == null || string.IsNullOrEmpty(g.strGasIn) || g.strGasIn != g.strGasOut) return false;
            return true;
        }

        /// <summary>The person a suit is on (worn, or in hand: the game runs its pumps whenever it is slotted), or null.</summary>
        internal static CondOwner Wearer(CondOwner suit)
        {
            if (suit == null || suit.slotNow == null) return null;
            CondOwner person = suit.objCOParent;
            return person != null && person.HasCond("IsHuman") ? person : null;
        }

        /// <summary>
        /// The game's own sum for one gas (GasPump.Respire2): conversion rate x partial pressure x the pump's volume x the
        /// seconds since its last run (x turbo), over R T, and never more than is there. With the helmet's own volume that is
        /// all of it each second.
        /// </summary>
        internal static double Moles(float convRate, double partialKPa, float vol, float coeff, float turbo, double tempK, double have)
        {
            double n = (double)convRate * partialKPa * (double)(vol * coeff * turbo) / (R * tempK);
            if (n > have) n = have;
            if (double.IsNaN(n)) n = 0.0;
            return n;
        }

        private static bool Prefix(GasPump __instance, float fCoeff, out SuitWatch.Before __state)
        {
            __state = null;
            try
            {
                if (!Ready) return true;
                CondOwner suit = ScrubberCyclePatch.Owner(__instance);
                JsonGasRespire gr = Gr(__instance);
                if (suit == null || !IsSuitScrubber(gr)) return true;
                CondOwner wearer = Wearer(suit);
                if (wearer == null) return true;
                __state = SuitWatch.Begin(__instance, suit, wearer);
                if (!Plugin.SuitScrubber.Value) return true;
                // Never set on a suit; left to the game if a mod ever does.
                if (RemoteId(__instance) != null || suit.HasCond("IsReverseOn")) return true;
                double moved = Scrub(__instance, suit, gr, wearer, fCoeff);
                if (__state != null) __state.Absorbed = moved;
                return false;
            }
            catch (Exception e)
            {
                Report.Once("Suit scrubber failed", e);
                return true;
            }
        }

        private static void Postfix(GasPump __instance, SuitWatch.Before __state)
        {
            if (__state == null) return;
            try { SuitWatch.End(__instance, __state); }
            catch (Exception e) { Report.Once("Suit CO2 log failed", e); }
        }

        /// <summary>GasPump.Respire2 for a suit on someone, with the wearer as the gas's source and the suit's filter as where it
        /// goes. The game's switch, signals, sum and side effects; returns the moles taken.</summary>
        private static double Scrub(GasPump pump, CondOwner suit, JsonGasRespire gr, CondOwner wearer, float fCoeff)
        {
            bool forced = suit.HasCond("IsOverrideOn");
            bool on = forced || (!suit.HasCond("IsOverrideOff") && CtSignalMain(pump).Triggered(suit, null, false));
            if (!on) return 0.0;
            // The game's source test (TIsAirtightHumanDeadOrAlive): no helmet on, nothing to clear.
            CondTrigger ctA = CtA(pump);
            if (ctA == null || !ctA.Triggered(wearer, null, false)) return 0.0;
            if (!CtSignalA(pump).Triggered(wearer, null, false) && !forced) return 0.0;
            float turbo = suit.HasCond("IsTurboOn") ? (float)suit.GetCondAmount("IsTurbo") : 1f;
            LastPump(pump) = suit.Clock.Epoch;
            GasContainer gc = wearer.GasContainer;
            if (gc == null) return 0.0;
            double pressure = Math.Max(0.01, wearer.GetCondAmount("StatGasPressure"));
            double temp = Math.Max(0.01, wearer.GetCondAmount("StatGasTemp"));
            double total = 0.0;
            foreach (JsonGasRespireData g in gr.aGases)
            {
                int i = FluidStrings.moleculeNames.IndexOf(g.strGasIn);
                if (i < 0 || i >= FluidStrings.mol.Count) continue;
                string key = FluidStrings.mol[i];
                double partial = wearer.GetCondAmount(FluidStrings.pps[i]);
                double n = Moles(g.fConvRate, partial, gr.fVol, fCoeff, turbo, temp, wearer.GetCondAmount(key));
                if (!gc.IsVoid)
                {
                    double pending;
                    gc.mapDGasMols.TryGetValue(key, out pending);
                    gc.mapDGasMols[key] = pending - n;
                    if (gc.mapDGasMols[key] != 0.0)
                    {
                        wearer.GasChanged = true;
                        LastAir(pump) = suit.Clock.Epoch;
                    }
                    gc.Run();
                }
                // The game's stat effect on the suit, as it applies it (none for the stock suits).
                Loot loot = g.GetLoot();
                if (loot != null) loot.ApplyCondLoot(suit, (float)((double)g.fStatRate * n * (partial / pressure * (pressure / Math.Max(0.01, (double)g.fGasPressTotalRef)))));
                total += n;
            }
            return total;
        }
    }

    /// <summary>The suit's other pumps (its oxygen feed, a pressure suit's vent), watched for the CO2 log only. Changes nothing.</summary>
    [HarmonyPatch(typeof(GasPump), "Pump")]
    internal static class SuitPumpWatchPatch
    {
        private static void Prefix(GasPump __instance, out SuitWatch.Before __state)
        {
            __state = null;
            try
            {
                if (!Plugin.SuitCO2Log.Value || ScrubberCyclePatch.Owner == null) return;
                CondOwner suit = ScrubberCyclePatch.Owner(__instance);
                CondOwner wearer = SuitScrubberPatch.Wearer(suit);
                if (wearer != null) __state = SuitWatch.Begin(__instance, suit, wearer);
            }
            catch (Exception e) { Report.Once("Suit CO2 log failed", e); }
        }

        private static void Postfix(GasPump __instance, SuitWatch.Before __state)
        {
            if (__state == null) return;
            try { SuitWatch.End(__instance, __state); }
            catch (Exception e) { Report.Once("Suit CO2 log failed", e); }
        }
    }

    /// <summary>
    /// The suit CO2 log (Debug, SuitCO2Log). While someone sealed in a suit has more than 0.8 kPa of CO2 in their helmet,
    /// every 10 game seconds: where they stand and what the suit's ship has there, their helmet air, the suit's switches
    /// and contents, and for each of the suit's air pumps what it found as source and destination and what its last run
    /// moved in that person's helmet. Measures only.
    /// </summary>
    internal static class SuitWatch
    {
        internal const double Threshold = 0.8, Every = 10.0;
        internal class Before { public CondOwner Wearer; public double Co2, O2, Absorbed = -1.0; }
        private class Run { public double At = -1.0, Co2, O2, Absorbed = -1.0; }
        private class Stamp { public double At = -1e30; }
        private static readonly ConditionalWeakTable<GasPump, Run> Runs = new ConditionalWeakTable<GasPump, Run>();
        private static readonly ConditionalWeakTable<CondOwner, Stamp> Logged = new ConditionalWeakTable<CondOwner, Stamp>();
        private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
        private static readonly AccessTools.FieldRef<GasPump, bool> IsPump = PumpFlag();

        private static AccessTools.FieldRef<GasPump, bool> PumpFlag()
        {
            try { return AccessTools.Field(typeof(GasPump), "bPump") != null ? AccessTools.FieldRefAccess<GasPump, bool>("bPump") : null; }
            catch (Exception) { return null; }
        }

        private static bool High(CondOwner wearer)
        {
            return wearer.HasCond("IsAirtight") && wearer.GetCondAmount("StatGasPpCO2") > Threshold;
        }

        /// <summary>Before one of the suit's pumps runs: writes the log if it is due, and notes the helmet's gas while it is high.</summary>
        internal static Before Begin(GasPump pump, CondOwner suit, CondOwner wearer)
        {
            if (!Plugin.SuitCO2Log.Value || !High(wearer)) return null;
            double now = StarSystem.fEpoch;
            Stamp last = Logged.GetOrCreateValue(wearer);
            if (now < last.At || now - last.At >= Every)
            {
                last.At = now;
                // A fault in the log must never stop the scrubber it is watching.
                try { Write(suit, wearer, now); }
                catch (Exception e) { Report.Once("Suit CO2 log failed", e); }
            }
            return new Before { Wearer = wearer, Co2 = wearer.GetCondAmount("StatGasMolCO2"), O2 = wearer.GetCondAmount("StatGasMolO2") };
        }

        internal static void End(GasPump pump, Before b)
        {
            Run r = Runs.GetOrCreateValue(pump);
            r.At = StarSystem.fEpoch;
            r.Co2 = b.Wearer.GetCondAmount("StatGasMolCO2") - b.Co2;
            r.O2 = b.Wearer.GetCondAmount("StatGasMolO2") - b.O2;
            r.Absorbed = b.Absorbed;
        }

        private static string F(double v) { return double.IsNaN(v) || double.IsInfinity(v) ? "0" : v.ToString("0.######", Inv); }
        private static string Short(string id) { return id == null ? "" : (id.Length > 8 ? id.Substring(0, 8) : id); }

        /// <summary>What something is, in a few words: a person, a compartment, or an item and the gas in it.</summary>
        internal static string Describe(CondOwner co)
        {
            if (co == null) return "nothing";
            string ship = co.ship != null ? co.ship.strRegID : "no ship";
            if (co.HasCond("IsHuman")) return "person " + co.strName + " on " + ship;
            if (co.HasCond("IsRoom"))
            {
                GasContainer gc = co.GasContainer;
                bool open = gc != null && gc.IsVoid;
                return "compartment " + Short(co.strID) + " on " + ship + (open ? " (open to space)" : " (" + co.GetCondAmount("StatGasPressure").ToString("0.#", Inv) + " kPa)");
            }
            string where = co.objCOParent != null ? "in " + co.objCOParent.strName : "on " + ship;
            string gas = co.GasContainer != null ? ", " + co.GetCondAmount("StatGasPressure").ToString("0", Inv) + " kPa, CO2 " + F(co.GetCondAmount("StatGasMolCO2")) + " mol" : "";
            return co.strName + " (" + Short(co.strID) + ") " + where + gas;
        }

        /// <summary>What the game's GasPump.Respire2 finds as source and destination for this pump, by its own calls in its own
        /// order (bAllowExtern lookup at the point, the pump's owner, then its contents through GetCOsEarlyOut).</summary>
        internal static void GameEnds(CondOwner co, JsonGasRespire gr, CondTrigger ctA, CondTrigger ctB, out CondOwner a, out CondOwner b)
        {
            a = b = null;
            if (co == null || co.ship == null || gr == null) return;
            a = First(co, gr.bAllowExternA, gr.strPtA, ctA);
            b = a;
            if (gr.strPtA != gr.strPtB || gr.strCTA != gr.strCTB) b = First(co, gr.bAllowExternB, gr.strPtB, ctB);
        }

        private static CondOwner First(CondOwner co, bool outside, string point, CondTrigger ct)
        {
            List<CondOwner> found = new List<CondOwner>();
            if (outside) co.ship.GetCOsAtWorldCoords1(co.GetPos(point), ct, true, false, found);
            if (ct != null && ct.Triggered(co, null, false) && found.IndexOf(co) < 0) found.Add(co);
            if (ct == null || ct.aReqs == null || Array.IndexOf(ct.aReqs, "IsHuman") < 0)
            {
                List<CondOwner> inside = co.GetCOsEarlyOut(false, ct);
                if (inside != null) found.AddRange(inside);
            }
            return found.Count > 0 ? found[0] : null;
        }

        private static void Write(CondOwner suit, CondOwner wearer, double now)
        {
            bool fix = Plugin.SuitScrubber.Value;
            Vector3 pos = wearer.tf != null ? wearer.tf.position : Vector3.zero;
            System.Text.StringBuilder s = new System.Text.StringBuilder(1024);
            s.Append("{\"t\":").Append(Recorder.N(now)).Append(",\"kind\":\"suitco2\",\"ver\":").Append(Recorder.Q(Plugin.Version))
                .Append(",\"who\":").Append(Recorder.Q(wearer.strName)).Append(",\"ship\":").Append(Recorder.Q(wearer.ship != null ? wearer.ship.strRegID : "none"))
                .Append(",\"x\":").Append(F(pos.x)).Append(",\"y\":").Append(F(pos.y));

            // What the suit's ship has at that spot: the game's scrubber looks it up there.
            string here = "suit has no ship";
            if (suit.ship != null)
            {
                Tile tile = suit.ship.GetTileAtWorldCoords1(pos.x, pos.y, true);
                Room room = suit.ship.GetRoomAtWorldCoords1(pos, true);
                here = tile == null ? "no tile of " + suit.ship.strRegID + " or a ship docked to it" : (room == null || room.CO == null ? "a tile of " + suit.ship.strRegID + " in no compartment" : Describe(room.CO));
            }
            s.Append(",\"here\":").Append(Recorder.Q(here));
            s.Append(",\"helmet\":{\"co2\":").Append(F(wearer.GetCondAmount("StatGasPpCO2"))).Append(",\"o2\":").Append(F(wearer.GetCondAmount("StatGasPpO2")))
                .Append(",\"kpa\":").Append(F(wearer.GetCondAmount("StatGasPressure"))).Append(",\"temp\":").Append(F(wearer.GetCondAmount("StatGasTemp")))
                .Append(",\"co2mol\":").Append(F(wearer.GetCondAmount("StatGasMolCO2"))).Append('}');

            s.Append(",\"suit\":{\"n\":").Append(Recorder.Q(suit.strName)).Append(",\"ship\":").Append(Recorder.Q(suit.ship != null ? suit.ship.strRegID : "none"))
                .Append(",\"slot\":").Append(Recorder.Q(suit.slotNow != null ? suit.slotNow.strName : "")).Append(",\"conds\":\"");
            int c = 0;
            foreach (string cond in new[] { "IsPowered", "IsReadyPumpAir", "IsSlotted", "IsOff", "IsOverrideOn", "IsOverrideOff", "IsDamaged", "IsTurboOn", "IsReverseOn" })
                if (suit.HasCond(cond)) s.Append(c++ > 0 ? " " : "").Append(cond);
            s.Append("\",\"holds\":[");
            List<CondOwner> held = suit.GetCOs(true);
            c = 0;
            if (held != null)
                foreach (CondOwner item in held)
                {
                    if (item == null) continue;
                    s.Append(c++ > 0 ? "," : "").Append(Recorder.Q(Describe(item) + (item.HasCond("StatPowerMax") ? ", charge " + F(item.GetCondAmount("StatPower")) + " of " + F(item.GetCondAmount("StatPowerMax")) : "")));
                }
            s.Append("]},\"fix\":").Append(fix ? "true" : "false");

            string scrubLine = "";
            s.Append(",\"pumps\":[");
            c = 0;
            foreach (GasPump pump in suit.GetComponents<GasPump>())
            {
                JsonGasRespire gr = SuitScrubberPatch.Gr != null ? SuitScrubberPatch.Gr(pump) : null;
                if (gr == null) continue;
                bool respire = SuitScrubberPatch.IsRespire != null && SuitScrubberPatch.IsRespire(pump);
                bool pumped = IsPump != null && IsPump(pump);
                CondTrigger main = SuitScrubberPatch.CtSignalMain != null ? SuitScrubberPatch.CtSignalMain(pump) : null;
                CondTrigger ctA = SuitScrubberPatch.CtA != null ? SuitScrubberPatch.CtA(pump) : null;
                CondTrigger ctB = SuitScrubberPatch.CtB != null ? SuitScrubberPatch.CtB(pump) : null;
                CondOwner a = null, b = null;
                if (pumped)
                {
                    Ostranauts.Core.Models.Tuple<CondOwner, CondOwner> ends = pump.GetActors();
                    if (ends != null) { a = ends.Item1; b = ends.Item2; }
                }
                else GameEnds(suit, gr, ctA, ctB, out a, out b);
                bool scrubber = respire && SuitScrubberPatch.IsSuitScrubber(gr);
                Run run;
                Runs.TryGetValue(pump, out run);
                s.Append(c++ > 0 ? "," : "").Append("{\"n\":").Append(Recorder.Q(gr.strName)).Append(",\"kind\":").Append(Recorder.Q(pumped ? "pump" : "respire"))
                    .Append(",\"signal\":").Append(main != null && main.Triggered(suit, null, false) ? "true" : "false");
                if (scrubber && fix) s.Append(",\"from\":").Append(Recorder.Q(Describe(wearer))).Append(",\"to\":\"the suit's filter\"");
                else s.Append(",\"from\":").Append(Recorder.Q(Describe(a))).Append(",\"to\":").Append(Recorder.Q(Describe(b)));
                if (scrubber) s.Append(",\"game_from\":").Append(Recorder.Q(Describe(a))).Append(",\"game_to\":").Append(Recorder.Q(Describe(b)));
                if (run != null && run.At >= 0.0)
                {
                    s.Append(",\"ago\":").Append(F(now - run.At)).Append(",\"dco2\":").Append(F(run.Co2)).Append(",\"do2\":").Append(F(run.O2));
                    if (run.Absorbed >= 0.0) s.Append(",\"absorbed\":").Append(F(run.Absorbed));
                }
                s.Append('}');
                if (scrubber)
                    scrubLine = "; " + gr.strName + (fix ? " (Ad Aspera's)" : " (the game's)") + " last took " + (run != null && run.At >= 0.0 ? F(-run.Co2) + " mol CO2" : "nothing yet")
                        + "; the game's own lookup finds " + Describe(a) + " -> " + Describe(b);
            }
            s.Append("]}\n");
            Recorder.Append(s.ToString());
            Plugin.Log.LogInfo("Suit CO2: " + wearer.strName + " has " + wearer.GetCondAmount("StatGasPpCO2").ToString("0.00", Inv) + " kPa CO2 and "
                + wearer.GetCondAmount("StatGasPpO2").ToString("0.0", Inv) + " kPa O2 in the helmet at " + F(Math.Round(pos.x, 1)) + "," + F(Math.Round(pos.y, 1))
                + " on " + (wearer.ship != null ? wearer.ship.strRegID : "no ship") + " (" + here + ")" + scrubLine + ". Details in AdAsperaLog.jsonl.");
        }
    }

    /// <summary>Devices whose draw already warms their room do not also heat it as a red-hot plate.</summary>
    [HarmonyPatch(typeof(Heater), "Update")]
    internal static class HotPlatePatch
    {
        private static bool Prefix(CondOwner ___coUs, bool ___bUpdateRemote, string ___strSubPoint, string ___strAddPoint)
        {
            if (___bUpdateRemote) return true;        // let the game read the device's settings first
            // Two-sided ones are coolers, which have their own model.
            if (!string.IsNullOrEmpty(___strSubPoint) && !string.IsNullOrEmpty(___strAddPoint) && ___strSubPoint != "ignore" && ___strAddPoint != "ignore") return true;
            try { return !Equipment.Casing(___coUs); }
            catch (Exception e) { Report.Once("Equipment casing step failed", e); return true; }
        }
    }

    [HarmonyPatch(typeof(Heater), "Heat")]
    internal static class CoolerPatch
    {
        internal class Reading
        {
            public string Note = "";
            public double Cooling, Electric, Shed, SunLoad, HotTemp, Duty, Boiled;
            public double Want, Plate;      // what it asked of an outside radiator in its last step (W), and its cold plate (K)
            public double View = 1.0;       // share of space its radiator can see
            public double SkipKwh, SkipSeconds;     // what it drew in the time skip just worked through, and how long that was; charged once, when the game charges the gap
            public bool Outside, IsHeater, AtLimit;
        }

        internal static readonly ConditionalWeakTable<CondOwner, Reading> Readings = new ConditionalWeakTable<CondOwner, Reading>();
        internal static readonly List<CondOwner> Known = new List<CondOwner>();
        internal static bool TopUp;       // true while a cooler is charging its extra electricity
        private const string Total = "StatGasMolTotal";
        private const double CoolestAir = 250.0;

        /// <summary>Share of recent time spent working: a running average over about ten minutes.</summary>
        private static void Worked(CondOwner co, double dt)
        {
            Reading r;
            if (!(dt > 0.0) || !Readings.TryGetValue(co, out r)) return;
            double on = (r.IsHeater ? r.Shed : r.Cooling) > 0.0 ? 1.0 : 0.0;
            r.Duty += (on - r.Duty) * Math.Min(1.0, dt / 600.0);
        }

        private static bool Prefix(double fTimePassed, CondOwner ___coUs, string ___strSubPoint, string ___strAddPoint,
            string ___strSignalCond, string ___strRemoteID)
        {
            if (___coUs == null || ___coUs.ship == null) return true;
            bool twoSided = !string.IsNullOrEmpty(___strSubPoint) && !string.IsNullOrEmpty(___strAddPoint)
                && ___strSubPoint != "ignore" && ___strAddPoint != "ignore";
            try
            {
                if (twoSided)
                {
                    if (!Plugin.CoolersEnabled.Value && (Radiators.Detached == null || Radiators.Detached(___coUs) == null)) return true;
                    Step(___coUs, fTimePassed, ___strSubPoint, ___strAddPoint, ___strSignalCond, ___strRemoteID);
                    Worked(___coUs, fTimePassed);
                    return false;
                }
                // One-sided: only the heater itself. Other things that give off heat this way are left to the game.
                if (!Plugin.HeatersEnabled.Value || !___coUs.HasCond("IsHeater")) return true;
                HeaterStep(___coUs, fTimePassed, ___strAddPoint, ___strSignalCond, ___strRemoteID);
                Worked(___coUs, fTimePassed);
                return false;
            }
            catch (Exception e)
            {
                Report.Once("Heater or cooler step failed, falling back to the game's", e);
                return true;
            }
        }

        internal static bool IsOn(CondOwner co, string signal, string remoteId)
        {
            if (co.HasCond("IsOverrideOn")) return true;
            if (co.HasCond("IsOverrideOff")) return false;
            if (remoteId == null || remoteId == co.strID) return signal != null && co.HasCond(signal);
            CondOwner remote = co.ship.GetCOByID(remoteId);
            return remote != null && signal != null && remote.HasCond(signal);
        }

        /// <summary>
        /// A plain electric heater: the electricity it draws comes out as heat in its room, whatever
        /// the room's size. With no air to warm, the heat goes into the room's structure.
        /// </summary>
        private static void HeaterStep(CondOwner co, double dt, string point, string signal, string remoteId)
        {
            Reading r;
            if (!Readings.TryGetValue(co, out r))
            {
                r = Readings.GetOrCreateValue(co);
                Known.RemoveAll(c => c == null);
                Known.Add(co);
            }
            r.IsHeater = true;
            r.Cooling = r.Electric = r.Shed = r.SunLoad = r.HotTemp = 0.0;
            if (co.mapInfo != null) co.mapInfo.Remove("Status");
            if (!IsOn(co, signal, remoteId) || !(dt > 0.0))
            {
                if (co.mapInfo != null) co.mapInfo["Status"] = "Idle";
                r.Note = "idle";
                return;
            }
            Vector2 at = !string.IsNullOrEmpty(point) && point != "ignore" ? co.GetPos(point) : (Vector2)co.tf.position;
            Room room = co.ship.GetRoomAtWorldCoords1(at, false);
            if (room == null || room.Void) room = co.ship.GetRoomAtWorldCoords1(co.tf.position, false);
            double electric = co.Pwr != null && co.Pwr.jsonPI != null ? co.Pwr.jsonPI.fAmount * 3.6e6 : 0.0;       // watts
            double heat = electric * Plugin.HeaterOutput.Value;
            r.Electric = electric;
            if (co.mapInfo != null) co.mapInfo["Status"] = "Heating";
            if (room == null || room.Void || room.CO == null || room.CO.GasContainer == null || !(heat > 0.0))
            {
                r.Note = "no room to heat";
                return;
            }
            double n;
            room.CO.GasContainer.mapGasMols1.TryGetValue(Total, out n);
            double pressure = room.CO.GetCondAmount("StatGasPressure");
            if (n > 1e-6 && pressure > 1.0)
            {
                room.CO.GasContainer.fDGasTemp += heat * dt / (n * Heat.Cv);
                r.Note = "heating the air";
            }
            else if (Plugin.WallsEnabled.Value)
            {
                double capacity = RoomThermal.StructureCapacity(room, co.ship);
                room.CO.SetCondAmount(RoomThermal.StructureStat, RoomThermal.StructureTemp(room.CO) + heat * dt / capacity);
                r.Note = "no air: heating the walls";
            }
            else r.Note = "no air to heat";
            r.Shed = heat;
        }

        /// <summary>A step of a time skip: notes what this one drew in it (watts; NaN: as its step left its reading), or the idle draw if nothing.</summary>
        internal static void Drew(CondOwner co, double watts, double rated, double dt)
        {
            Reading r = Readings.GetOrCreateValue(co);
            if (double.IsNaN(watts)) watts = r.Electric;
            if (!(watts > 0.0)) watts = Math.Min(rated, Plugin.IdleDraw.Value);
            r.SkipKwh += watts * dt / 3.6e6;
            r.SkipSeconds += dt;
        }

        /// <summary>A new time skip begins: nothing is owed from an earlier one.</summary>
        internal static void NewSkip(CondOwner co)
        {
            Reading r;
            if (Readings.TryGetValue(co, out r)) r.SkipKwh = r.SkipSeconds = 0.0;
        }

        /// <summary>A time skip leaves this cooler off for now: it puts nothing on a radiator it shares.</summary>
        internal static void Rest(CondOwner co)
        {
            Reading r;
            if (Readings.TryGetValue(co, out r)) r.Want = 0.0;
        }

        /// <summary>What the other coolers on this one's radiator asked of it in their last steps, or null for a radiator of its own.</summary>
        private static HeatPump.Load[] Sharing(Radiators.HotSide apart)
        {
            if (apart == null || apart.Sharing == null) return null;
            List<HeatPump.Load> loads = new List<HeatPump.Load>();
            Reading r;
            foreach (CondOwner other in apart.Sharing)
                if (other != null && Readings.TryGetValue(other, out r) && r.Want > 0.0) loads.Add(new HeatPump.Load { Want = r.Want, Plate = r.Plate });
            return loads.ToArray();
        }

        /// <summary>
        /// One cooler step. In a time skip (skip true) the cooler is taken to be running whatever its signal says,
        /// moves no more than most joules out of the cold room, and is charged nothing here: TimeSkip notes what it drew
        /// (Drew), and the game's charge for the gap is set to that (Equipment.Adjust).
        /// </summary>
        internal static void Step(CondOwner co, double dt, string coldPoint, string hotPoint, string signal, string remoteId,
            bool skip = false, double most = double.PositiveInfinity)
        {
            Reading r;
            if (!Readings.TryGetValue(co, out r))
            {
                r = Readings.GetOrCreateValue(co);
                Known.RemoveAll(c => c == null);
                Known.Add(co);
            }
            r.Cooling = r.Electric = r.Shed = r.SunLoad = r.HotTemp = r.Boiled = r.Want = 0.0;
            r.View = 1.0;
            r.Outside = r.AtLimit = false;

            bool on = skip || IsOn(co, signal, remoteId);
            if (co.mapInfo != null) co.mapInfo.Remove("Status");
            if (!on || !(dt > 0.0))
            {
                if (co.mapInfo != null) co.mapInfo["Status"] = "Idle";
                r.Note = "idle";
                return;
            }

            Ship ship = co.ship;
            // A cooler whose radiator stands apart from it, on a link another mod keeps. Null for the stock kind.
            Radiators.HotSide apart = Radiators.Detached == null ? null : Radiators.Detached(co);
            Radiators.Place radiator = apart == null ? null : apart.Radiator;
            if (apart != null && radiator == null && apart.Boil == null)
            {
                r.Note = apart.Missing ?? "no radiator";
                if (co.mapInfo != null) co.mapInfo["Status"] = r.Note;
                return;
            }
            Vector2 coldAt = co.GetPos(coldPoint), hotAt = radiator != null ? radiator.Middle : co.GetPos(hotPoint);
            Room cold = ship.GetRoomAtWorldCoords1(coldAt, false);
            if (cold == null || cold.Void || cold.CO == null || cold.CO.GasContainer == null)
            {
                if (co.mapInfo != null) co.mapInfo["Status"] = "Idle";
                r.Note = "no room on the cold side";
                return;
            }
            GasContainer coldGas = cold.CO.GasContainer;
            double n, airT = cold.CO.GetCondAmount("StatGasTemp") + coldGas.fDGasTemp, pressure = cold.CO.GetCondAmount("StatGasPressure");
            coldGas.mapGasMols1.TryGetValue(Total, out n);
            if (!(n > 1e-6) || !(airT > CoolestAir))
            {
                if (co.mapInfo != null) co.mapInfo["Status"] = "Idle";
                r.Note = !(n > 1e-6) ? "no air on the cold side" : "cold side already very cold";
                return;
            }
            double airCapacity = n * Heat.Cv;
            bool dump = apart != null && apart.Dump && apart.Boil != null;
            double rating = apart == null ? Plugin.CoolerCapacity.Value : dump ? 2.0 * apart.Plate : apart.Plate;
            double want = rating * Math.Min(1.0, pressure / Heat.Atmosphere);
            want = Math.Min(want, (airT - CoolestAir) * airCapacity / dt);          // never drag the air below the plate
            if (skip) want = Math.Min(want, Math.Max(0.0, most) / dt);
            double share = Math.Min(1.0, Math.Max(0.05, Plugin.CoolerEfficiency.Value));
            double plate = HeatPump.Plate(airT);        // the cold plate runs a little below the air
            double cop;

            // Boiling needs no radiator, and one that is there stands idle in a dump.
            bool boilOnly = dump || apart != null && radiator == null;
            Room hot = boilOnly ? null : ship.GetRoomAtWorldCoords1(hotAt, false);
            double standardWatts = co.Pwr != null && co.Pwr.jsonPI != null ? co.Pwr.jsonPI.fAmount * 3.6e6 : 0.0;
            if (hot == cold)
            {
                // Both sides in one room: it moves heat in a circle and only adds its own electricity.
                coldGas.fDGasTemp += standardWatts * dt / airCapacity;
                r.Electric = standardWatts;
                r.Note = "both sides in the same room";
                if (co.mapInfo != null) co.mapInfo["Status"] = "Idle";
                return;
            }
            bool indoors = hot != null && !hot.Void && hot.CO != null && hot.CO.GasContainer != null;
            double cooling;
            if (boilOnly)
            {
                cooling = 0.0;
                cop = 1.0;
                r.Note = "boiling it off";
            }
            else if (indoors)
            {
                // Room to room: the hot room's air has to be there to take the heat.
                double hotN;
                hot.CO.GasContainer.mapGasMols1.TryGetValue(Total, out hotN);
                double hotPressure = hot.CO.GetCondAmount("StatGasPressure");
                cooling = hotN > 1e-6 ? want * Math.Min(1.0, hotPressure / Heat.Atmosphere) : 0.0;
                double hotSide = hot.CO.GetCondAmount("StatGasTemp") + HeatPump.PlateDrop;      // the hot plate runs a little above that room's air
                cop = HeatPump.Cop(share, plate, hotSide);
                r.HotTemp = hotSide;
                double shed = cooling * (1.0 + 1.0 / cop);
                if (cooling > 0.0) hot.CO.GasContainer.fDGasTemp += shed * dt / (hotN * Heat.Cv);
                r.Shed = shed;
                r.Note = "venting into the next room";
            }
            else
            {
                // Outside: a radiator. What it sheds, less the sunlight it soaks up, is all it can pass on.
                r.Outside = true;
                double area = apart != null ? apart.Area : co.GetCondAmount("StatHeatArea");
                if (apart == null && !(area > 0.0)) area = 2.0;
                area *= Plugin.RadiatorArea.Value;
                double sunLoad = 0.0;
                string note = "radiator in shade";
                if (Plugin.SunEnabled.Value)
                {
                    double wx, wy, dist;
                    string shade;
                    if (Sun.Direction(ship, out wx, out wy, out dist, out shade))
                    {
                        double up;
                        string ground;
                        if (shade != null) note = "radiator in the shadow of " + shade;
                        else if (Sun.Grounded(ship, out up, out ground))
                        {
                            // Landed: the radiator is on the upper hull, open to the sky all day.
                            sunLoad = Plugin.RadiatorAbsorb.Value * Sun.FluxAtOneAU / (dist * dist) * area * Math.Max(0.0, up);
                            note = "radiator on the upper hull, in sun";
                        }
                        else
                        {
                            double nx = radiator != null ? radiator.Facing.x : hotAt.x - coldAt.x, ny = radiator != null ? radiator.Facing.y : hotAt.y - coldAt.y;
                            double len = Math.Sqrt(nx * nx + ny * ny);
                            double facing = len > 1e-6 ? (nx * wx + ny * wy) / len : 0.0;
                            if (facing > 0.01 && Sun.Exposed(ship, new Vector3(hotAt.x, hotAt.y, 0f), wx, wy))
                            {
                                sunLoad = Plugin.RadiatorAbsorb.Value * Sun.FluxAtOneAU / (dist * dist) * area * facing;
                                note = "radiator in sun";
                            }
                        }
                    }
                }
                r.View = Radiators.View(ship, radiator ?? Radiators.Of(co, coldAt, hotAt));
                if (r.View < 1.0) note += ", " + ((1.0 - r.View) * 100.0).ToString("0") + "% of its view blocked";
                // In an atmosphere the radiator also sheds into the air, by how fast that air is moving past,
                // and the sky it glows at is no colder than that air. Air hotter than the radiator heats it.
                Outside.State sky = Outside.For(ship);
                double sink = 0.0, film = 0.0, outT = 0.0;
                if (sky.Any)
                {
                    sink = sky.Sink;
                    film = sky.Film * area;
                    outT = sky.Driving;
                    note += ", in " + sky.Temp.ToString("0") + " K air";
                }
                HeatPump.Balance b = HeatPump.Solve(want, share, plate, apart != null ? apart.Limit : Plugin.RadiatorTemp.Value, area, r.View, sunLoad, sink, film, outT, Sharing(apart));
                r.Want = want;
                r.Plate = plate;
                cop = b.Cop;
                cooling = b.Cooling;
                double net = b.Net, th = b.Hot;
                r.Shed = cooling * (1.0 + 1.0 / cop);
                r.SunLoad = sunLoad;
                r.HotTemp = th;
                r.Note = net <= 0.0 ? (sky.Any && outT >= th ? "air outside too hot for the radiator" : "radiator swamped by the sun") : (cooling < want - 1.0 ? note + ", at its limit" : note);
                r.AtLimit = cooling < want - 1.0;
            }

            // What the radiator cannot take is boiled away, with the standard draw's heat where the work done does not use
            // it. The boiling liquid is colder than the plate, so this needs no lift and no more electricity.
            double needed = cooling / cop;
            if (apart != null && apart.Boil != null && cooling < want - 1.0)
            {
                double load = want - cooling, idle = Math.Max(0.0, standardWatts - needed);
                double took = apart.Boil((load + idle) * dt) / ((load + idle) * dt);
                if (took > 0.0)
                {
                    cooling += load * took;
                    r.Boiled = (load + idle) * took;
                }
            }

            if (cooling > 0.0) coldGas.fDGasTemp -= cooling * dt / airCapacity;
            r.Cooling = cooling;

            // Electricity: the game already charges the standard draw; add what the work needs beyond it.
            double standard = standardWatts;
            r.Electric = Math.Max(standard, needed);
            if (needed > standard && co.Pwr != null && !skip)
            {
                TopUp = true;
                try { co.Pwr.UserPowerExt((needed - standard) * dt / 3.6e6); }
                finally { TopUp = false; }
            }

            if (co.mapInfo != null) co.mapInfo["Status"] = cooling > 0.0 ? "Cooling" : "Idle";
        }
    }

    /// <summary>
    /// The game wastes everyone's muscles at one rate wherever they are. Here the rate follows the gravity
    /// of the ship or station they are aboard, which the game already works out: thrust under way, the
    /// body's own pull at a ground station, nothing in orbit. Full rate at zero, falling as the square of
    /// what is left to none at AtrophyFreeG. Only gains are scaled; exercise and drugs take off what they always did.
    /// </summary>
    [HarmonyPatch(typeof(CondOwner), "AddCondAmount", new Type[] { typeof(string), typeof(double), typeof(double), typeof(float) })]
    internal static class GravityAtrophyPatch
    {
        internal static double Factor(double g)
        {
            double free = Plugin.AtrophyFreeG.Value;
            if (g <= 0.0 || free <= 0.0) return 1.0;
            if (g >= free) return 0.0;
            double left = 1.0 - g / free;
            return left * left;
        }

        private static void Prefix(CondOwner __instance, string strName, ref double fAmount)
        {
            if (fAmount <= 0.0 || strName == null || strName.Length != 11 || strName != "StatAtrophy") return;
            try
            {
                if (!Plugin.GravityAtrophy.Value || __instance == null || __instance.ship == null) return;
                fAmount *= Factor(__instance.ship.Gravity);
            }
            catch (Exception) { }
        }
    }

    /// <summary>
    /// Time skips (the game's fast-forward, one to six hours). The game itself leaves heat and wear out of a
    /// skip; here the skipped hours are worked through before the game moves the clock, in one-minute steps,
    /// so rooms end the skip at the temperature they would have reached and running equipment wears as it
    /// would have. What is worked through, all of it this mod's own model:
    ///  - air moving and mixing between two sealed rooms (this mod's exchange; the game's leaks to vacuum stay out),
    ///  - each room's air, walls, hull loss, sunlight and outside air, and conduction through shared walls,
    ///  - tanks and canisters trading heat with their room,
    ///  - installed equipment that was running when the skip began, at the draw it was charged: its heat in
    ///    its room, its shutdown at TripTemp and its wear above WearTemp, as in play,
    ///  - heaters and coolers at their real output, switched by the thermostat they are wired to, which is
    ///    checked every step against the room it senses (see Wire). Anything wired to another kind of source
    ///    stays as it was when the skip began; switched on by hand runs flat out, switched off stays off,
    ///  - the sun's distance, from the ship's course, every five minutes of skipped time (see SunFrom).
    /// Left out: batteries (their heat and runaway), breathing, scrubbers and pumps, fires and leaks, the
    /// sun's direction across the deck plan, eclipses and outside air (as they were when the skip began).
    /// The electricity is still charged by the game in one go after the skip, so none is charged here.
    ///
    /// Link with Able Spacer, which does not depend on this mod nor this mod on it: Able Spacer looks this
    /// class up by name ("AdAspera.TimeSkip") and calls Run, with a callback after each hour that may stop
    /// the skip there (its watch). Without Able Spacer this mod's own hook below runs the whole skip, and
    /// nothing interrupts it. Run marks the skip as done, so the work is never done twice.
    /// </summary>
    public static class TimeSkip
    {
        /// <summary>Step length, in seconds. The fastest thing in the model, air with its walls, takes about 20 s
        /// to settle, but every exchange is worked out exactly for the step, so it cannot overshoot; what
        /// sets the step is the hot-room wear rule, which counts at most 60 s per charge, and the heaters'
        /// and coolers' hold on their room, which is coarser the longer the step. 60 s keeps both as in play.</summary>
        public const double Step = 60.0;
        private const double ColdLimit = 273.15;     // K: a room with air below freezing is out of safe limits
        private const double ThinAir = 50.0;         // kPa: below this a room's temperature is not watched: Able Spacer's breathable floor, far above a pumped-down airlock
        private const double Drift = 3.0;            // K: how far a room must have moved the wrong way since the skip began to be news

        private const int SunEvery = 5;              // steps: the sun's distance is brought up to date every five minutes of skipped time

        /// <summary>
        /// The ship's distance from the sun at this many seconds into the skip, for the sunlight on its hull and radiators.
        /// From its plotted course where it has one (the same course the skip itself moves it along), otherwise from
        /// where it is now and its velocity. A ship held to a station or a body stays where it is. The direction of the
        /// sun across the deck plan, and so which faces are lit, and any eclipse stay as they were when the skip began.
        /// </summary>
        private static void SunFrom(Ship ship, double seconds)
        {
            ShipSitu ss = ship.objSS;
            if (ss == null || ss.bBOLocked || ss.bOrbitLocked || ss.bIsBO || CrewSim.system == null || CrewSim.system.aBOs == null) return;
            BodyOrbit sol;
            if (!CrewSim.system.aBOs.TryGetValue("Sol", out sol) || sol == null) return;
            double x = ss.vPosx + ss.vVelX * seconds, y = ss.vPosy + ss.vVelY * seconds;
            if (ss.HasNavData())
            {
                ShipSitu at = null;
                try { at = ss.NavData.GetShipSituAtTime(StarSystem.fEpoch + seconds, false); }
                catch (Exception) { at = null; }
                if (at != null) { x = at.vPosx; y = at.vPosy; }
            }
            double dx = sol.dXReal - x, dy = sol.dYReal - y, r = Math.Sqrt(dx * dx + dy * dy);
            if (!(r > 1e-6) || double.IsNaN(r)) return;
            Sun.SkipDistance = r;
            RoomThermal.ShipGeo g;
            if (RoomThermal.Ships.TryGetValue(ship, out g)) g.SunEpoch = -1.0;       // work the sunlight out again at the new distance
        }

        /// <summary>
        /// What the watch has already called out, kept for the session: per ship and room ("|hot" or "|cold"), the
        /// room's temperature at the call-out; per ship and device ("|trip"), its room's temperature when it shut
        /// down in the heat. A room still out of limits is news again only once it has moved Drift further the
        /// wrong way from that value, or after it has come back inside the limits (which clears the entry).
        /// </summary>
        private static readonly Dictionary<string, double> Called = new Dictionary<string, double>();
        private static string calledKey;
        private static double calledAt;

        /// <summary>True while skipped time is being worked through.</summary>
        internal static bool Active;
        private static double doneEpoch = double.NaN;
        private static Ship doneShip;

        private static readonly MethodInfo DoGas = AccessTools.Method(typeof(GasExchange), "DoGas");
        private static readonly MethodInfo ShutDown = AccessTools.Method(typeof(Powered), "ShutDown");
        private static readonly AccessTools.FieldRef<Powered, bool> UsesPower = Ref<Powered, bool>("bUsesPower");
        private static readonly AccessTools.FieldRef<Powered, CondTrigger> UsePowerCT = Ref<Powered, CondTrigger>("ctUsePower");
        private static readonly AccessTools.FieldRef<Heater, string> HeaterSignal = Ref<Heater, string>("strSignalCond");
        private static readonly AccessTools.FieldRef<Heater, string> HeaterRemote = Ref<Heater, string>("strRemoteID");
        private static readonly AccessTools.FieldRef<Heater, string> HeaterSub = Ref<Heater, string>("strSubPoint");
        private static readonly AccessTools.FieldRef<Heater, string> HeaterAdd = Ref<Heater, string>("strAddPoint");

        private static AccessTools.FieldRef<T, F> Ref<T, F>(string name) where T : class
        {
            try { return AccessTools.Field(typeof(T), name) != null ? AccessTools.FieldRefAccess<T, F>(name) : null; }
            catch (Exception) { return null; }
        }

        private class Device
        {
            public CondOwner Co; public Powered Pwr; public double Rated;
            public bool Tripped, TrippedSeen, Broken;
        }

        private class Hvac
        {
            public CondOwner Co; public bool Cooler;
            public string Signal, Remote, Cold, Hot;
            public Room Room;           // the room it heats, or the cold side of a cooler
            public Thermostat Source;   // the thermostat it follows, or null
            public int Wants;           // with a thermostat: -1 runs on "too cold", 0 on "fine", +1 on "too warm"
            public bool On;             // without one: whether it runs, as it was when the skip began
        }

        /// <summary>
        /// A thermostat followed through the skip: the room it senses, its trip points and its state. The game's own
        /// thermostat reads "too cold" below 296 K and "too warm" from 299 K, with no margin; Signals, when installed,
        /// stores a midpoint, a deadband (the full width) and a reset margin on the item, under "Panel A".
        /// </summary>
        private class Thermostat
        {
            public CondOwner Co; public Room Room; public bool Silent;
            public double Set = 297.5, Range = 3.0, Reset = 0.0;
            public int State;           // -1 too cold, 0 fine, +1 too warm

            public void Decide()
            {
                if (Silent || Room == null || Room.CO == null) return;
                double t = Room.CO.GetCondAmount("StatGasTemp");
                double low = Set - Range * 0.5, high = Set + Range * 0.5;
                if (t < low) State = -1;
                else if (t >= high) State = 1;
                else if (State < 0) State = t < low + Reset ? -1 : 0;
                else if (State > 0) State = t > high - Reset ? 1 : 0;
                else State = 0;
            }
        }

        /// <summary>A room watched through the skip: its temperature when the skip began (NaN while it has too little air
        /// to matter) and whether anyone lives or works in it (a bunk, a seat or a nav station in it, or someone in it).</summary>
        private class Watched { public Room Room; public double T0; public bool Lived; }

        /// <summary>
        /// Works through up to hours of skipped time on this ship, an hour at a time. After each hour,
        /// afterHour (if given) is told the hour (1 = the first) and what went wrong in it ("" for nothing),
        /// and returning true stops the work there. Returns the hours worked through, or -1 if none were
        /// (switched off, nothing to do, or a fault), in which case the skip goes ahead as the game has it.
        /// Never throws.
        /// </summary>
        public static int Run(Ship ship, int hours, Func<int, string, bool> afterHour)
        {
            if (ship == null || hours <= 0) return -1;
            if (doneShip == ship && doneEpoch == StarSystem.fEpoch) return -1;      // already worked through for this skip
            doneShip = ship;
            doneEpoch = StarSystem.fEpoch;
            if (Plugin.SkipSimulate == null || !Plugin.SkipSimulate.Value) return -1;
            if (ship.objSS != null && ship.objSS.bIsBO) return -1;                  // stations look after themselves
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            int done = 0;
            Active = true;
            try
            {
                List<Room> rooms = new List<Room>();
                List<Watched> watched = new List<Watched>();
                bool anyLived = false;
                if (ship.aRooms != null)
                    foreach (Room r in ship.aRooms)
                        if (r != null && !r.Void && r.CO != null && r.CO.GasContainer != null)
                        {
                            rooms.Add(r);
                            Watched w = new Watched { Room = r, T0 = WithAir(r) ? r.CO.GetCondAmount("StatGasTemp") : double.NaN, Lived = IsLived(ship, r) };
                            anyLived |= w.Lived;
                            watched.Add(w);
                        }
                if (!anyLived) foreach (Watched w in watched) w.Lived = true;        // cannot tell which rooms are lived in: watch them all
                // A room called out in an earlier skip that has come back inside the limits since is forgotten.
                foreach (Watched w in watched)
                {
                    if (double.IsNaN(w.T0) || w.Room.CO == null) continue;
                    string id = (ship.strRegID ?? "?") + "|" + (w.Room.CO.strID ?? "?");
                    if (w.T0 <= Plugin.HotWearTemp.Value) Called.Remove(id + "|hot");
                    if (w.T0 >= ColdLimit) Called.Remove(id + "|cold");
                }
                List<Device> devices = new List<Device>();
                List<Hvac> hvacs = new List<Hvac>();
                List<GasExchange> exchanges = new List<GasExchange>();
                List<KeyValuePair<GasContainer, CondOwner>> vessels = new List<KeyValuePair<GasContainer, CondOwner>>();
                Dictionary<CondOwner, Thermostat> thermostats = new Dictionary<CondOwner, Thermostat>();
                CondTrigger all = DataHandler.GetCondTrigger("Blank");
                foreach (CondOwner co in ship.GetCOs(all, true, false, false))
                {
                    if (co == null || co.bDestroyed || co.ship != ship) continue;
                    try { Gather(co, ship, devices, hvacs, exchanges, vessels, thermostats); }
                    catch (Exception e) { Report.Once("A time skip passed over something it could not read", e); }
                }

                foreach (Hvac v in hvacs) CoolerPatch.NewSkip(v.Co);
                int steps = (int)Math.Round(3600.0 / Step);
                for (int h = 1; h <= hours; h++)
                {
                    for (int i = 0; i < steps; i++)
                    {
                        if (i % SunEvery == 0) SunFrom(ship, ((h - 1) * steps + i) * Step);
                        foreach (Thermostat th in thermostats.Values) th.Decide();
                        Tick(rooms, devices, hvacs, exchanges, vessels);
                    }
                    done = h;
                    string found = Findings(ship, devices, watched);
                    if (afterHour != null)
                    {
                        bool stop;
                        try { stop = afterHour(h, found); }
                        catch (Exception e) { Report.Once("A time skip's hourly check failed", e); stop = false; }
                        if (stop)
                        {
                            // Stopped: what was found is called out, so remembered (unless the stop was for something else of Able Spacer's own).
                            if (calledKey != null && found.Length > 0) Called[calledKey] = calledAt;
                            break;
                        }
                    }
                }
                // Whatever a hot room shut down stays down: the game lets it back on once the room has cooled.
                return done;
            }
            catch (Exception e)
            {
                Report.Once("Working through a time skip failed; the rest of it is left to the game", e);
                return done > 0 ? done : -1;
            }
            finally
            {
                Active = false;
                Sun.SkipDistance = double.NaN;
                try { RoomThermal.ShipGeo g; if (RoomThermal.Ships.TryGetValue(ship, out g)) g.SunEpoch = -1.0; } catch (Exception) { }
                watch.Stop();
                Plugin.Log.LogInfo("Time skip: " + done + " hour(s) worked through in " + watch.ElapsedMilliseconds + " ms.");
            }
        }

        private static readonly AccessTools.FieldRef<global::Sensor, string> SensorPoint = Ref<global::Sensor, string>("strPoint");
        private static int signalsLoaded = -1;

        /// <summary>Whether the Signals mod is loaded, found by name so that this mod does not depend on it.</summary>
        private static bool SignalsLoaded()
        {
            if (signalsLoaded < 0)
            {
                bool found = false;
                try
                {
                    foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                        if (a.GetName().Name == "Signals" && a.GetType("Signals.Sig", false) != null) { found = true; break; }
                }
                catch (Exception) { }
                signalsLoaded = found ? 1 : 0;
            }
            return signalsLoaded == 1;
        }

        private static string Prop(Dictionary<string, string> map, string key)
        {
            string v;
            return map != null && map.TryGetValue(key, out v) ? v : null;
        }

        private static double Num(Dictionary<string, string> map, string key, double fallback)
        {
            double v;
            string s = Prop(map, key);
            return s != null && double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        /// <summary>
        /// What a heater or cooler listens to. Its wiring is in its own "Panel A" settings: the source's id under
        /// strInput01 and the condition it asks the source for under strCondMonitor01 (the game's: DcGasTemp01,
        /// too cold, for a heater; DcGasTemp03, too warm, for a cooler). Signals adds a picked signal under sigPick
        /// (and rewrites the live question, so the saved settings are read here, not the live fields). A thermostat
        /// source is followed step by step; one without power says nothing, so its listeners stay off. Any other
        /// source (a gas alarm, the nav station, a door, a signal box) cannot be worked out in a skip: the device
        /// stays as it was when the skip began. With no source, it also stays as it was.
        /// </summary>
        private static void Wire(Hvac v, Ship ship, Dictionary<CondOwner, Thermostat> thermostats)
        {
            CondOwner co = v.Co;
            v.On = co.HasCond("IsOverrideOn") || CoolerPatch.IsOn(co, v.Signal, v.Remote);
            if (co.HasCond("IsOverrideOn")) return;
            Dictionary<string, string> map = null;
            if (co.mapGUIPropMaps != null) co.mapGUIPropMaps.TryGetValue("Panel A", out map);
            string input = Prop(map, "strInput01");
            if (string.IsNullOrEmpty(input) || input == co.strID) return;
            CondOwner src = ship.GetCOByID(input);
            if (src == null || !src.HasCond("IsAlarmTemp")) return;
            bool signals = SignalsLoaded();
            string pick = signals ? Prop(map, "sigPick") : null;
            int wants;
            if (!string.IsNullOrEmpty(pick))
            {
                if (pick == "cold") wants = -1; else if (pick == "warm") wants = 1; else if (pick == "fine") wants = 0; else return;
            }
            else
            {
                string cond = Prop(map, "strCondMonitor01");
                if (cond == "DcGasTemp01") wants = -1; else if (cond == "DcGasTemp03") wants = 1; else return;
            }
            Thermostat th;
            if (!thermostats.TryGetValue(src, out th))
            {
                th = new Thermostat { Co = src };
                global::Sensor sensor = src.GetComponent<global::Sensor>();
                th.Silent = sensor == null || !src.HasCond("IsPowered") || SensorPoint == null;
                if (!th.Silent)
                {
                    th.Room = ship.GetRoomAtWorldCoords1(src.GetPos(SensorPoint(sensor)), false);
                    if (th.Room == null || th.Room.Void || th.Room.CO == null) th.Silent = true;
                }
                th.State = src.HasCond("IsBlue") ? -1 : (src.HasCond("IsRed") ? 1 : 0);
                if (signals)
                {
                    Dictionary<string, string> tmap = null;
                    if (src.mapGUIPropMaps != null) src.mapGUIPropMaps.TryGetValue("Panel A", out tmap);
                    th.Set = Math.Max(273.0, Math.Min(323.0, Num(tmap, "sigSet", th.Set)));
                    th.Range = Math.Max(1.0, Math.Min(20.0, Num(tmap, "sigRange", th.Range)));
                    th.Reset = Math.Max(0.0, Math.Min(th.Range * 0.5, Num(tmap, "sigReset", th.Reset)));
                }
                thermostats[src] = th;
            }
            v.Source = th;
            v.Wants = wants;
        }

        private static void Gather(CondOwner co, Ship ship, List<Device> devices, List<Hvac> hvacs, List<GasExchange> exchanges,
            List<KeyValuePair<GasContainer, CondOwner>> vessels, Dictionary<CondOwner, Thermostat> thermostats)
        {
            GasExchange ge = co.GetComponent<GasExchange>();
            if (ge != null) exchanges.Add(ge);
            GasContainer gc = co.GasContainer;
            if (gc != null && !co.HasCond("IsRoom") && VesselThermalPatch.SkipVessel(gc, co)) vessels.Add(new KeyValuePair<GasContainer, CondOwner>(gc, co));
            if (!co.HasCond("IsInstalled") || co.tf == null) return;
            Heater heater = co.GetComponent<Heater>();
            if (heater != null && !heater.bUpdateRemote && HeaterSignal != null)
            {
                string sub = HeaterSub(heater), add = HeaterAdd(heater);
                bool cooler = !string.IsNullOrEmpty(sub) && !string.IsNullOrEmpty(add) && sub != "ignore" && add != "ignore";
                if (cooler ? Plugin.CoolersEnabled.Value || Radiators.Detached != null && Radiators.Detached(co) != null : Plugin.HeatersEnabled.Value && co.HasCond("IsHeater"))
                {
                    if (co.HasCond("IsOverrideOff")) return;
                    Hvac v = new Hvac { Co = co, Cooler = cooler, Signal = HeaterSignal(heater), Remote = HeaterRemote(heater), Cold = sub, Hot = add };
                    Wire(v, ship, thermostats);
                    Vector2 at = cooler ? co.GetPos(sub) : (!string.IsNullOrEmpty(add) && add != "ignore" ? co.GetPos(add) : (Vector2)co.tf.position);
                    v.Room = ship.GetRoomAtWorldCoords1(at, false);
                    if (!cooler && (v.Room == null || v.Room.Void)) v.Room = ship.GetRoomAtWorldCoords1(co.tf.position, false);
                    if (v.Room == null || v.Room.Void || v.Room.CO == null || v.Room.CO.GasContainer == null) return;
                    hvacs.Add(v);
                    return;
                }
                if (cooler || co.HasCond("IsHeater")) return;        // a heater or cooler this mod is not running: left to the game
                // Anything else with a heater part (a scrubber's hot plate) is ordinary equipment below.
            }
            Powered pwr = co.Pwr;
            if (pwr == null || pwr.jsonPI == null || co.HasCond("IsPowerStorage")) return;
            if (!Running(pwr, co)) return;
            devices.Add(new Device { Co = co, Pwr = pwr, Rated = pwr.jsonPI.fAmount * 3.6e6, Broken = Broken(co) });
        }

        /// <summary>Whether the device is drawing power now, by the same test the game makes every second.</summary>
        private static bool Running(Powered pwr, CondOwner co)
        {
            if (co.HasCond("IsOverrideOff") || co.HasCond("IsSignalOff") || !co.HasCond("IsPowered")) return false;
            if (UsesPower != null && !UsesPower(pwr)) return false;
            CondTrigger ct = UsePowerCT != null ? UsePowerCT(pwr) : null;
            return ct == null || ct.Triggered(co);
        }

        private static bool Broken(CondOwner co)
        {
            double max = co.GetCondAmount("StatDamageMax");
            return max > 0.0 && co.GetCondAmount("StatDamage") >= max;
        }

        /// <summary>Enough air in the room for its temperature to matter to someone in it.</summary>
        private static bool WithAir(Room r)
        {
            return r != null && r.CO != null && r.CO.GetCondAmount("StatGasPressure") >= ThinAir;
        }

        private static readonly string[] LivedIn = { "IsBed01", "IsBed02", "IsBedMedical", "IsChair", "IsNavStation" };

        /// <summary>Someone lives or works in the room: a bunk, a seat or a nav station is fitted in it, or someone is in it.</summary>
        private static bool IsLived(Ship ship, Room r)
        {
            try
            {
                if (r.aCos != null)
                    foreach (CondOwner c in r.aCos)
                        if (c != null && !c.bDestroyed)
                            foreach (string cond in LivedIn) if (c.HasCond(cond)) return true;
                List<CondOwner> people = ship.GetPeopleInRoom(r);
                return people != null && people.Count > 0;
            }
            catch (Exception) { return false; }
        }

        /// <summary>A room for the log: its kind, if the game has named it, and the start of its id.</summary>
        internal static string RoomName(Room r)
        {
            if (r == null || r.CO == null) return "no compartment";
            string id = r.CO.strID ?? "?";
            if (id.Length > 8) id = id.Substring(0, 8);
            string kind = null;
            try { var spec = r.GetRoomSpec(); if (spec != null && !spec.IsBlank) kind = spec.strNameFriendly; } catch (Exception) { kind = null; }
            return (string.IsNullOrEmpty(kind) ? "compartment" : kind) + " " + id;
        }

        /// <summary>The room a device stands in: the tile under it, or failing that the tile where it is used from.</summary>
        private static Room RoomOfDevice(CondOwner co)
        {
            try
            {
                if (co == null || co.ship == null || co.tf == null) return null;
                Room r = co.ship.GetRoomAtWorldCoords1(co.tf.position, false);
                if (r == null) { Vector2 use = co.GetPos("use", false); r = co.ship.GetRoomAtWorldCoords1(use, false); }
                return r;
            }
            catch (Exception) { return null; }
        }

        private static string DeviceDetail(CondOwner co, string what)
        {
            Room r = RoomOfDevice(co);
            string where = RoomName(r);
            if (r != null && r.CO != null) where += " at " + r.CO.GetCondAmount("StatGasTemp").ToString("0.0") + " K";
            return (co.strName ?? "?") + " " + what + " in " + where + " (wear from " + Plugin.HotWearTemp.Value.ToString("0") + " K, shutdown from " + Plugin.HotTripTemp.Value.ToString("0") + " K)";
        }

        private static void Tick(List<Room> rooms, List<Device> devices, List<Hvac> hvacs, List<GasExchange> exchanges,
            List<KeyValuePair<GasContainer, CondOwner>> vessels)
        {
            double dt = Step;
            // Air between rooms. Each exchange runs its rooms' pending changes itself.
            if (DoGas != null)
                foreach (GasExchange ge in exchanges)
                    if (ge != null) DoGas.Invoke(ge, new object[] { dt });

            // Equipment that was running: its heat and its wear, and its shutdown in a hot room.
            if (Plugin.EquipmentEnabled.Value || Plugin.HotEquipment.Value)
                foreach (Device d in devices)
                {
                    if (d.Co == null || d.Co.bDestroyed || !(d.Rated > 0.0)) continue;
                    double kWh = d.Rated * dt / 3.6e6;
                    bool hot = Equipment.TooHot(d.Pwr, d.Co, kWh);
                    if (hot)
                    {
                        if (!d.Tripped && ShutDown != null) ShutDown.Invoke(d.Pwr, new object[] { d.Co });
                        d.Tripped = true;
                        continue;
                    }
                    d.Tripped = false;
                    Equipment.Adjust(d.Pwr, d.Co, kWh, false);
                }

            // Heaters and coolers, each at its real output while it runs. Nothing holds a room to its setpoint:
            // a cooler moves what its plate and radiator can shed at that moment, and a heater gives its rating.
            foreach (Hvac v in hvacs)
            {
                if (v.Co == null || v.Co.bDestroyed || v.Room == null || v.Room.CO == null) continue;
                bool on = v.Source != null ? !v.Source.Silent && v.Source.State == v.Wants : v.On;
                double rated = v.Co.Pwr != null && v.Co.Pwr.jsonPI != null ? v.Co.Pwr.jsonPI.fAmount * 3.6e6 : 0.0;
                if (!on) { if (v.Cooler) CoolerPatch.Rest(v.Co); CoolerPatch.Drew(v.Co, 0.0, rated, dt); continue; }
                if (v.Cooler) { CoolerPatch.Step(v.Co, dt, v.Cold, v.Hot, v.Signal, v.Remote, true); CoolerPatch.Drew(v.Co, double.NaN, rated, dt); continue; }
                double watts = rated * Plugin.HeaterOutput.Value;
                if (watts > 0.0) Equipment.Give(v.Room, v.Co.ship, watts * dt);
                CoolerPatch.Drew(v.Co, rated, rated, dt);
            }

            // Tanks with their rooms.
            if (Plugin.ThermalEnabled.Value)
                foreach (KeyValuePair<GasContainer, CondOwner> kv in vessels)
                {
                    if (kv.Key == null || kv.Value == null || kv.Value.bDestroyed) continue;
                    VesselThermalPatch.SkipStep(kv.Key, kv.Value, dt);
                    kv.Key.Run();
                }

            // Rooms: air with walls, walls with neighbours and the hull, then make it all count.
            foreach (Room r in rooms)
            {
                if (r == null || r.CO == null || r.CO.GasContainer == null) continue;
                if (Plugin.WallsEnabled.Value) RoomThermal.Step(r.CO.GasContainer, r.CO, dt);
                r.CO.GasContainer.Run();
            }
        }

        /// <summary>What went wrong in the hour just worked through: a device broken or shut down by heat, or a room gone out of limits.</summary>
        /// <summary>
        /// What went wrong in the hour just worked through: a device broken or shut down by heat, or a room gone out
        /// of limits. Only change counts, never how the ship stood when the skip began: a device already broken is
        /// not news (and one already off is not watched at all), and a room counts only if it holds air enough to
        /// matter (ThinAir) and is now out of limits having moved at least Drift kelvin the wrong way since the skip
        /// began, whether it started inside the limits or already outside them. Cold counts only in a room someone
        /// lives or works in. A room in vacuum, or one that starts the skip at 273 K and stays there, is not news.
        /// The finding is the call-out, then " | " and what was seen, for the log (Able Spacer splits the two).
        /// </summary>
        private static string Findings(Ship ship, List<Device> devices, List<Watched> watched)
        {
            string found = "";
            calledKey = null;
            string reg = ship != null ? ship.strRegID ?? "?" : "?";
            foreach (Device d in devices)
            {
                if (d.Co == null) continue;
                bool broken = Broken(d.Co);
                if (broken && !d.Broken && found.Length == 0)
                    found = (d.Co.strNameFriendly ?? "a device") + " has broken down | " + DeviceDetail(d.Co, "broke down (damage " + d.Co.GetCondAmount("StatDamage").ToString("0.##") + " of " + d.Co.GetCondAmount("StatDamageMax").ToString("0.##") + ")");
                d.Broken = broken;
            }
            foreach (Device d in devices)
            {
                if (d.Co == null) continue;
                // A device shut down by heat before, and called out then, is news again only once its room is
                // Drift hotter than it was then, or after its room has come back under the wear limit.
                Room dr = RoomOfDevice(d.Co);
                double dt = dr != null && dr.CO != null ? dr.CO.GetCondAmount("StatGasTemp") : double.NaN;
                string key = reg + "|" + (d.Co.strID ?? "?") + "|trip", note = "";
                double last;
                if (Called.TryGetValue(key, out last) && !double.IsNaN(dt) && dt <= Plugin.HotWearTemp.Value) { Called.Remove(key); }
                bool repeat = Called.TryGetValue(key, out last) && (double.IsNaN(dt) || dt - last < Drift);
                if (Called.TryGetValue(key, out last) && !repeat) note = "; called out before at " + last.ToString("0.0") + " K";
                if (found.Length == 0 && d.Tripped && !d.TrippedSeen && !repeat)
                {
                    found = (d.Co.strNameFriendly ?? "a device") + " has shut down in the heat | " + DeviceDetail(d.Co, "shut down in the heat") + note;
                    if (!double.IsNaN(dt)) { calledKey = key; calledAt = dt; }
                }
                d.TrippedSeen = d.Tripped;
            }
            foreach (Watched w in watched)
            {
                Room r = w.Room;
                if (r == null || r.CO == null) continue;
                string hotKey = reg + "|" + (r.CO.strID ?? "?") + "|hot", coldKey = reg + "|" + (r.CO.strID ?? "?") + "|cold";
                if (!WithAir(r)) continue;
                double t = r.CO.GetCondAmount("StatGasTemp"), p = r.CO.GetCondAmount("StatGasPressure");
                // Back inside the limits: a call-out about it is forgotten.
                if (t <= Plugin.HotWearTemp.Value) Called.Remove(hotKey);
                if (t >= ColdLimit) Called.Remove(coldKey);
                if (found.Length > 0) continue;
                if (double.IsNaN(w.T0)) { w.T0 = t; continue; }          // air came back to it in the skip: watched from now
                // Measured from the start of the skip, or, once the watch has called this room out, from the
                // value at that call-out, whichever skip it was in.
                double hotFrom, coldFrom;
                bool hotSeen = Called.TryGetValue(hotKey, out hotFrom), coldSeen = Called.TryGetValue(coldKey, out coldFrom);
                if (!hotSeen) hotFrom = w.T0;
                if (!coldSeen) coldFrom = w.T0;
                bool hot = t > Plugin.HotWearTemp.Value && t - hotFrom >= Drift;
                bool cold = w.Lived && t > 1.0 && t < ColdLimit && coldFrom - t >= Drift;
                if (!hot && !cold) continue;
                bool seen = hot ? hotSeen : coldSeen;
                double from = hot ? hotFrom : coldFrom;
                found = (hot ? "a compartment is getting dangerously hot" : "a compartment is getting dangerously cold")
                    + " | " + RoomName(r) + (w.Lived ? " (lived in)" : "") + " at " + p.ToString("0.0") + " kPa went from " + from.ToString("0.0") + " K " + (seen ? "when the watch last called it out" : "at the start of the skip") + " to " + t.ToString("0.0") + " K"
                    + (hot ? " (hot limit " + Plugin.HotWearTemp.Value.ToString("0.0") : " (cold limit " + ColdLimit.ToString("0.00")) + " K, counted after " + Drift.ToString("0") + " K the wrong way, rooms under " + ThinAir.ToString("0") + " kPa not watched)";
                calledKey = hot ? hotKey : coldKey;
                calledAt = t;
            }
            return found;
        }
    }

    /// <summary>
    /// The skip itself. Runs as the game starts the skip and before it moves the clock: the hours on the
    /// screen are worked through here unless Able Spacer has already done it (and perhaps cut the skip short).
    /// Any fault leaves the skip as the game has it.
    /// </summary>
    [HarmonyPatch(typeof(GUIFFWD), "FFWD")]
    internal static class TimeSkipPatch
    {
        private static readonly AccessTools.FieldRef<GUIFFWD, float> TimeDelta = Field();

        private static AccessTools.FieldRef<GUIFFWD, float> Field()
        {
            try { return AccessTools.FieldRefAccess<GUIFFWD, float>("fTimeDelta"); }
            catch (Exception) { return null; }
        }

        [HarmonyPriority(Priority.Low)]
        private static void Prefix(GUIFFWD __instance)
        {
            try
            {
                if (TimeDelta == null || __instance == null || __instance.COSelf == null) return;
                int hours = Mathf.RoundToInt(TimeDelta(__instance) / 3600f);
                TimeSkip.Run(__instance.COSelf.ship, hours, null);
            }
            catch (Exception e) { Report.Once("Time skip hook failed", e); }
        }
    }

    /// <summary>
    /// Orbits. The game moves planets, moons, stations, your own coasting ship (or docked group of ships), and
    /// under super fast-forward every free coasting ship, along fixed ellipses, and steers free ships by gravity.
    /// Four slips in where the two meet:
    ///  - A body on an ellipse has no velocity of its own: the game takes the distance it moved in the last
    ///    second and keeps that figure for a second and a half. Near a planet that is several m/s out, and it
    ///    changes in steps. Rails works the velocity out from the same formula the game uses for the
    ///    position, at the same moment (FreshVelocity).
    ///  - The orbit fitted to a coasting ship uses the true gravitational constant, but ships are pulled by
    ///    the game's own figure, which is about 1.6% weaker (it is stored as a float so small that only a
    ///    handful of bits are left). OrbitGravityPatch makes the fit use the game's figure (ConsistentGravity).
    ///    Fitted: the player's coasting ship, or the docked group it is in (1.1.0.7: through the group's anchor);
    ///    and in 1.1.0.7, for the length of a super fast-forward, every free coasting ship and docked group, AI
    ///    ships and drifting derelicts included (GUIFFWD.LockFreeShipsToTempOrbits, through CreateOrbitBO).
    ///    Never fitted: stations, planets, and derelicts held in a derelict field (BO-locked, a fixed offset or
    ///    a turn round a body), which keep exactly the game's motion.
    ///  - A ship leaving an orbit takes the orbit's velocity as it stands. OrbitReleasePatch, GroupReleasePatch
    ///    (a docked group, 1.1.0.7) and UndockReleasePatch give it the velocity worked out fresh (CleanRelease).
    ///  - Free flight is pulled by one body but not carried along with it, as everything on rails near it is:
    ///    Carry adds the body's own motion to a free ship's step (CarriedGravity).
    ///  - Free flight is stepped with one pull held for the whole frame, from the ship's start place to the body's
    ///    end place: Accurate makes the step velocity Verlet (AccurateStep).
    /// Positions are worked out exactly as the game does, to the last bit, so nothing in a save moves.
    /// </summary>
    internal static class Rails
    {
        /// <summary>Orbit solves made, for the tests.</summary>
        internal static long Solves;

        /// <summary>
        /// The game's anomaly solver (BodyOrbit.SolveBigE) step for step, so the anomaly comes out the same to the
        /// last bit, carrying along how fast its answer moves with the mean anomaly. The game stops Newton's method
        /// once the residual is under 1e-6, so its answer is not quite the true anomaly, and the body moves at the
        /// rate of that answer, not of the true one: up to about 1e-4 of its speed apart on eccentric orbits.
        /// The velocity follows the game's answer, so it is the velocity of where the body really is.
        /// </summary>
        internal static double Solve(double meanAnomaly, double eccentricity, out double rate)
        {
            Solves++;
            double num, d;
            if (eccentricity < 0.8) { num = meanAnomaly; d = 1.0; }
            else { num = Math.PI; d = 0.0; }
            for (int i = 0; i < 10; i++)
            {
                double sin = Math.Sin(num), cos = Math.Cos(num);
                double num2 = num - eccentricity * sin - meanAnomaly;
                if (Math.Abs(num2) < 1E-06)
                {
                    rate = d;
                    return Wrap(num, meanAnomaly);
                }
                double num5 = 1.0 - eccentricity * cos;
                double d5 = eccentricity * sin * d;
                if (Math.Abs(num5) < 1E-10)
                {
                    num5 = ((num5 >= 0.0) ? 1E-10 : (-1E-10));
                    d5 = 0.0;
                }
                double d2 = d - eccentricity * cos * d - 1.0;
                d = d - (d2 * num5 - num2 * d5) / (num5 * num5);
                num -= num2 / num5;
            }
            // Not settled in ten steps. With a mean anomaly in the usual 0 to 2 pi this does not happen; from a
            // negative one (a backwards period) and e >= 0.8 it can, and the game's position then jumps about from
            // one moment to the next. Its rate means nothing there: NaN tells Own to use Kepler's own instead.
            rate = double.NaN;
            return Wrap(num, meanAnomaly);
        }

        private static double Wrap(double num, double meanAnomaly)
        {
            double num3 = Math.Floor(meanAnomaly / (Math.PI * 2.0));
            double num4 = num % (Math.PI * 2.0);
            if (num4 < 0.0)
            {
                num4 += Math.PI * 2.0;
            }
            return num4 + Math.PI * 2.0 * num3;
        }

        /// <summary>
        /// Where a body is relative to its parent at time t, and how fast it is moving relative to it, in AU and
        /// AU per second. The position is the game's formula step for step (BodyOrbit.UpdateTime and
        /// ConvertTrackToReal); the velocity is its derivative: the mean anomaly moves at 2 pi / period, and the
        /// anomaly the game solves for at that times the rate Solve carries along. Costs a few multiplications
        /// per solver step on top of the position. False when the orbit has no period (the game cannot place it either).
        /// </summary>
        internal static bool Own(BodyOrbit bo, double t, bool corrected, out double x, out double y, out double vx, out double vy)
        {
            x = y = vx = vy = 0.0;
            double period = bo.fPeriod;
            if (period == 0.0 || double.IsNaN(period) || double.IsInfinity(period)) return false;
            double mean = Math.PI * 2.0 * ((t + bo.fPeriodShift) % period) / period;
            double slope = 1.0;
            double anomaly = corrected ? Solve(mean, bo.fEcc, out slope) : mean;
            double cosE = Math.Cos(anomaly), sinE = Math.Sin(anomaly);
            double trackX = bo.fAxis1 / 2.0 * cosE;
            double trackY = bo.fAxis2 / 2.0 * (double)bo.nOrbitDirection * sinE;
            double dx = trackX - (bo.fAxis1 / 2.0 - bo.fPerh);
            double c, s;
            Turn(bo.fAngle, out c, out s);
            x = dx * c - trackY * s;
            y = dx * s + trackY * c;
            if (corrected)
            {
                // Kepler's own rate for this anomaly. The game's answer moves within a few thousandths of it; where
                // the solver wandered on its way (it can, from a negative mean anomaly with e >= 0.8) its rate can
                // be anything, and Kepler's is used instead.
                double k = 1.0 - bo.fEcc * cosE;
                if (Math.Abs(k) < 1E-10) k = k >= 0.0 ? 1E-10 : -1E-10;
                double kepler = 1.0 / k;
                if (double.IsNaN(slope) || double.IsInfinity(slope) || Math.Abs(slope / kepler - 1.0) > 0.1) slope = kepler;
            }
            double rate = Math.PI * 2.0 / period * slope;
            double trackVX = -(bo.fAxis1 / 2.0) * sinE * rate;
            double trackVY = bo.fAxis2 / 2.0 * (double)bo.nOrbitDirection * cosE * rate;
            vx = trackVX * c - trackVY * s;
            vy = trackVX * s + trackVY * c;
            return true;
        }

        /// <summary>
        /// Solve with the second derivative as well: the game's anomaly to the last bit (the same steps as Solve), how
        /// fast it moves with the mean anomaly (rate) and how fast that changes (rate2), both of the game's answer
        /// step for step. NaN rates where Solve gives NaN.
        /// </summary>
        internal static double Solve2(double meanAnomaly, double eccentricity, out double rate, out double rate2)
        {
            Solves++;
            double num, d, d2;
            if (eccentricity < 0.8) { num = meanAnomaly; d = 1.0; }
            else { num = Math.PI; d = 0.0; }
            d2 = 0.0;
            for (int i = 0; i < 10; i++)
            {
                double sin = Math.Sin(num), cos = Math.Cos(num);
                double num2 = num - eccentricity * sin - meanAnomaly;
                if (Math.Abs(num2) < 1E-06)
                {
                    rate = d;
                    rate2 = d2;
                    return Wrap(num, meanAnomaly);
                }
                double k = 1.0 - eccentricity * cos;
                double num5 = k;
                double g1 = eccentricity * sin * d;                                     // d(num5)/dM
                double g2 = eccentricity * cos * d * d + eccentricity * sin * d2;       // d2(num5)/dM2
                if (Math.Abs(num5) < 1E-10)
                {
                    num5 = ((num5 >= 0.0) ? 1E-10 : (-1E-10));
                    g1 = g2 = 0.0;
                }
                double f1 = d * k - 1.0;                                                // d(num2)/dM
                double f2 = d2 * k + eccentricity * sin * d * d;                        // d2(num2)/dM2
                double top = f1 * num5 - num2 * g1;
                double q1 = top / (num5 * num5);
                double q2 = (f2 * num5 - num2 * g2) / (num5 * num5) - 2.0 * g1 * top / (num5 * num5 * num5);
                d -= q1;
                d2 -= q2;
                num -= num2 / num5;
            }
            rate = rate2 = double.NaN;
            return Wrap(num, meanAnomaly);
        }

        /// <summary>
        /// Own, one derivative further: where a body is relative to its parent at time t, its velocity and its
        /// acceleration (AU, AU/s, AU/s2), all of the game's own position formula. The acceleration is the second
        /// derivative of that formula, worked through the game's anomaly solver step for step (Solve2), with
        /// Kepler's own where Own falls back to Kepler's rate. Not used by the game's own loop: the carried gravity
        /// takes the body's exact positions and velocities (see Carry), and this says what they add up to.
        /// </summary>
        internal static bool Own2(BodyOrbit bo, double t, bool corrected, out double x, out double y, out double vx, out double vy, out double ax, out double ay)
        {
            x = y = vx = vy = ax = ay = 0.0;
            double period = bo.fPeriod;
            if (period == 0.0 || double.IsNaN(period) || double.IsInfinity(period)) return false;
            double mean = Math.PI * 2.0 * ((t + bo.fPeriodShift) % period) / period;
            double slope = 1.0, slope2 = 0.0;
            double anomaly = corrected ? Solve2(mean, bo.fEcc, out slope, out slope2) : mean;
            double cosE = Math.Cos(anomaly), sinE = Math.Sin(anomaly);
            double trackX = bo.fAxis1 / 2.0 * cosE;
            double trackY = bo.fAxis2 / 2.0 * (double)bo.nOrbitDirection * sinE;
            double dx = trackX - (bo.fAxis1 / 2.0 - bo.fPerh);
            double c, s;
            Turn(bo.fAngle, out c, out s);
            x = dx * c - trackY * s;
            y = dx * s + trackY * c;
            if (corrected)
            {
                double k = 1.0 - bo.fEcc * cosE;
                if (Math.Abs(k) < 1E-10) k = k >= 0.0 ? 1E-10 : -1E-10;
                double kepler = 1.0 / k;
                if (double.IsNaN(slope) || double.IsInfinity(slope) || Math.Abs(slope / kepler - 1.0) > 0.1 || double.IsNaN(slope2) || double.IsInfinity(slope2))
                {
                    slope = kepler;
                    slope2 = -bo.fEcc * sinE * kepler * kepler * kepler;
                }
            }
            double n = Math.PI * 2.0 / period;
            double rate = n * slope, rate2 = n * n * slope2;
            double trackVX = -(bo.fAxis1 / 2.0) * sinE * rate;
            double trackVY = bo.fAxis2 / 2.0 * (double)bo.nOrbitDirection * cosE * rate;
            vx = trackVX * c - trackVY * s;
            vy = trackVX * s + trackVY * c;
            double trackAX = -(bo.fAxis1 / 2.0) * (cosE * rate * rate + sinE * rate2);
            double trackAY = bo.fAxis2 / 2.0 * (double)bo.nOrbitDirection * (-sinE * rate * rate + cosE * rate2);
            ax = trackAX * c - trackAY * s;
            ay = trackAX * s + trackAY * c;
            return true;
        }

        /// <summary>A body's acceleration at time t in the game's frame: its own plus its parent's and so on up to the star.</summary>
        internal static bool AccelAt(BodyOrbit bo, double t, bool corrected, out double ax, out double ay)
        {
            ax = ay = 0.0;
            for (int depth = 0; bo != null; depth++, bo = bo.boParent)
            {
                if (depth > 16) return false;
                double x, y, vx, vy, ox, oy;
                if (!Own2(bo, t, corrected, out x, out y, out vx, out vy, out ox, out oy)) return false;
                ax += ox;
                ay += oy;
            }
            return true;
        }

        private struct CosSin { public double Cos, Sin; }
        [ThreadStatic] private static Dictionary<double, CosSin> turns;     // one per thread: the game also places orbits on a worker thread (BoPredictionGrid)

        /// <summary>
        /// The cosine and sine of an orbit's tilt (fAngle, degrees), as the game's ConvertTrackToReal works them out
        /// on every call. An orbit's tilt never changes, so they are kept by angle: two fewer trigonometric calls
        /// per position. A ship's orbit gets a new tilt each time one is fitted, so the store is emptied past 4096.
        /// </summary>
        private static void Turn(double degrees, out double c, out double s)
        {
            CosSin cs;
            if (turns == null) turns = new Dictionary<double, CosSin>();
            if (!turns.TryGetValue(degrees, out cs))
            {
                double angle = degrees * (Math.PI / 180.0);
                cs.Cos = Math.Cos(angle);
                cs.Sin = Math.Sin(angle);
                if (turns.Count >= 4096) turns.Clear();
                turns[degrees] = cs;
            }
            c = cs.Cos;
            s = cs.Sin;
        }

        /// <summary>
        /// A body's velocity at time t in the game's frame (the sun's), its own plus its parent's and so on up,
        /// worked out from the orbits alone without touching any stored state. One orbit solve per level.
        /// </summary>
        internal static bool VelocityAt(BodyOrbit bo, double t, bool corrected, out double vx, out double vy)
        {
            vx = vy = 0.0;
            for (int depth = 0; bo != null; depth++, bo = bo.boParent)
            {
                if (depth > 16) return false;
                double x, y, ox, oy;
                if (!Own(bo, t, corrected, out x, out y, out ox, out oy)) return false;
                vx += ox;
                vy += oy;
            }
            return true;
        }

        /// <summary>
        /// BodyOrbit.UpdateTime in place of the game's. The position is placed exactly as the game places it, and
        /// the velocity always describes the same moment as the position: it is written whenever the position is
        /// worked out, and worked out on its own when asked for at a moment whose position is already in place.
        /// The game's second-and-a-half refresh and its two extra positions (and its parents', twice over) are not
        /// needed. False = leave this call to the game.
        /// </summary>
        internal static bool Update(BodyOrbit bo, double t, bool corrected, bool calcV)
        {
            if (bo.dTimeCalcLast != t)
            {
                double x, y, vx, vy;
                if (!Own(bo, t, corrected, out x, out y, out vx, out vy)) return false;
                BodyOrbit parent = bo.boParent;
                if (parent != null)
                {
                    parent.UpdateTime(t, corrected, false);
                    double px, py;
                    if (parent.dVelCalcLast == t && parent.dTimeCalcLast == t) { px = parent.dVelX; py = parent.dVelY; }
                    else if (!VelocityAt(parent, t, corrected, out px, out py)) return false;
                    x += parent.dXReal;
                    y += parent.dYReal;
                    vx += px;
                    vy += py;
                }
                bo.dXReal = x;
                bo.dYReal = y;
                bo.dTimeCalcLast = t;
                bo.dVelX = vx;
                bo.dVelY = vy;
                bo.dVelCalcLast = t;
                return true;
            }
            if (calcV && bo.dVelCalcLast != t)
            {
                double vx, vy;
                if (!VelocityAt(bo, t, corrected, out vx, out vy)) return false;
                bo.dVelX = vx;
                bo.dVelY = vy;
                bo.dVelCalcLast = t;
            }
            return true;
        }

        /// <summary>
        /// Gives a ship that has just come off an orbit the orbit's true velocity now: the body's velocity worked
        /// out fresh, plus the turn of the ship's place around it if the hold was a turning one (w, radians per
        /// second, and the ship's offset from the body). Only if the ship is free now, and only if the figure is
        /// within 1.5 km/s of what it has (anything further means something else has set its velocity).
        /// </summary>
        internal static void Release(ShipSitu situ, BodyOrbit bo, double w)
        {
            if (situ == null || bo == null || situ.bOrbitLocked || situ.bBOLocked || situ.bIsBO) return;
            double vx, vy;
            if (!VelocityAt(bo, StarSystem.fEpoch, true, out vx, out vy)) return;
            vx -= w * situ.vBOOffsety;
            vy += w * situ.vBOOffsetx;
            if (double.IsNaN(vx) || double.IsNaN(vy)) return;
            double ex = vx - situ.vVelX, ey = vy - situ.vVelY;
            if (ex * ex + ey * ey > 1E-16) return;
            situ.vVelX = vx;
            situ.vVelY = vy;
        }

        /// <summary>
        /// A docked group just let off its orbit (1.1.0.7): the group moves as one body, its anchor, and the game
        /// gives every member the anchor's velocity. The anchor gets the orbit's true velocity now (as Release), and
        /// each member the game moves with it (members listed by the caller: not a mooring target, not held to a
        /// body, not still on an orbit) gets that same figure, so no member moves against another. Positions are not
        /// touched. False if the anchor's velocity was left as it was (then nothing is changed).
        /// </summary>
        internal static bool ReleaseGroup(ShipSitu anchor, IList<ShipSitu> members, BodyOrbit bo, double w)
        {
            if (anchor == null || bo == null) return false;
            double ox = anchor.vVelX, oy = anchor.vVelY;
            Release(anchor, bo, w);
            double vx = anchor.vVelX, vy = anchor.vVelY;
            if (vx == ox && vy == oy) return false;
            if (members != null)
                foreach (ShipSitu m in members)
                {
                    if (m == null || ReferenceEquals(m, anchor) || m.bBOLocked || m.bIsBO || m.bOrbitLocked) continue;
                    m.vVelX = vx;
                    m.vVelY = vy;
                }
            return true;
        }
    }

    /// <summary>FreshVelocity: every BodyOrbit.UpdateTime goes through Rails.Update. Any fault hands it back to the game for good.</summary>
    [HarmonyPatch(typeof(BodyOrbit), "UpdateTime")]
    internal static class RailVelocityPatch
    {
        private static bool broken;

        private static bool Prefix(BodyOrbit __instance, double dTime, bool bCorrectTimes, bool bCalcV)
        {
            if (broken || Plugin.OrbitFresh == null || !Plugin.OrbitFresh.Value || __instance == null) return true;
            try { return !Rails.Update(__instance, dTime, bCorrectTimes, bCalcV); }
            catch (Exception e)
            {
                broken = true;
                Report.Once("Orbit velocity failed, the game's own is back in use", e);
                return true;
            }
        }
    }

    /// <summary>
    /// ConsistentGravity: the two places that fit an orbit to a ship use the strength that actually
    /// pulls ships (StarSystem.fGravAccelConstant, in AU, turned into metres with the same AU these methods use)
    /// in place of the true gravitational constant: BodyOrbit.CreateBOFromShip (CreateBOFromSitu in 1.1.0.7),
    /// the orbit put on a coasting ship, and IsEscaping, which picks the body for it to orbit.
    /// In 1.1.0.4 both are reached only from Ship.LockToOrbit, for the player's own ship. In 1.1.0.7 both are
    /// reached through the new BodyOrbit.CreateOrbitBO, which holds no constant of its own and so needs no patch;
    /// it is called by Ship.LockToOrbit (the player's ship, or its docked group's anchor; never an AI ship) and by
    /// super fast-forward (GUIFFWD), which puts every free coasting ship and docked group, AI ships and drifting
    /// derelicts included, on an orbit for the length of the skip and lets it go after. Either way the orbit
    /// stands in for the path the ship was coasting on, which the game's own gravity sets, so it uses that gravity.
    /// The game uses the true constant in two more places, both left alone: GetOrbitW, the turn rate given to
    /// derelicts held round a body (when a derelict field is spawned, and when a derelict is let go after
    /// undocking) and used for micrometeoroid odds, so derelict fields keep exactly the game's motion; and
    /// GravRadius, a map ring and sensor range.
    /// </summary>
    [HarmonyPatch]
    internal static class OrbitGravityPatch
    {
        private const double TrueG = 6.6740800386266841E-11;
        private const double MetresPerAU = 149597863936.0;
        private static readonly AccessTools.FieldRef<StarSystem, float> Constant = Field();
        private static double game;

        private static AccessTools.FieldRef<StarSystem, float> Field()
        {
            try { return AccessTools.FieldRefAccess<StarSystem, float>("fGravAccelConstant"); }
            catch (Exception) { return null; }
        }

        private static IEnumerable<MethodBase> TargetMethods()
        {
            // CreateBOFromShip in 1.1.0.4; 1.1.0.7 renames it CreateBOFromSitu and IsEscaping takes a ShipSitu.
            foreach (string name in new[] { "CreateBOFromShip", "CreateBOFromSitu", "IsEscaping" })
                foreach (MethodInfo m in typeof(BodyOrbit).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                    if (m.Name == name) yield return m;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, MethodBase original)
        {
            MethodInfo g = AccessTools.Method(typeof(OrbitGravityPatch), "G");
            int found = 0;
            foreach (CodeInstruction ci in code)
            {
                // IsEscaping holds it negated (-G M / r), the others as it is.
                bool negated = ci.opcode == OpCodes.Ldc_R8 && ci.operand is double && (double)ci.operand == -TrueG;
                if (negated || (ci.opcode == OpCodes.Ldc_R8 && ci.operand is double && (double)ci.operand == TrueG))
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = g;
                    found++;
                    yield return ci;
                    if (negated) yield return new CodeInstruction(OpCodes.Neg);
                    continue;
                }
                yield return ci;
            }
            if (Plugin.Log != null && found != 1)
                Plugin.Log.LogWarning("ConsistentGravity: expected one gravity constant in " + original.Name + ", found " + found + ".");
        }

        /// <summary>G in m^3 per kg per s^2 as the fitted orbits should see it: the game's own unless the setting is off.</summary>
        internal static double G()
        {
            if (Plugin.OrbitGravity != null && !Plugin.OrbitGravity.Value) return TrueG;
            return Game();
        }

        /// <summary>The game's own figure as it pulls ships, in AU^3 per kg per s^2 (a float, about 1.96e-44).</summary>
        internal static float Raw()
        {
            try
            {
                StarSystem sys = CrewSim.system;
                if (sys != null && Constant != null)
                {
                    float f = Constant(sys);
                    if (f > 0f) return f;
                }
            }
            catch (Exception) { }
            return 1.961818E-44f;
        }

        /// <summary>The strength that pulls ships, in m^3 per kg per s^2 (about 6.57e-11).</summary>
        internal static double Game()
        {
            if (game > 0.0) return game;
            double k = 1.961818E-44f;       // the game's value, should it not be readable
            try
            {
                StarSystem sys = CrewSim.system;
                if (sys != null && Constant != null)
                {
                    float f = Constant(sys);
                    if (f > 0f) { k = f; game = k * MetresPerAU * MetresPerAU * MetresPerAU; }
                }
            }
            catch (Exception) { }
            return k * MetresPerAU * MetresPerAU * MetresPerAU;
        }
    }

    /// <summary>CleanRelease, coming off a coasting orbit: Ship.UnlockFromOrbit, by any route (thrusting, the docking screen, a collision, docking).</summary>
    [HarmonyPatch(typeof(Ship), "UnlockFromOrbit")]
    internal static class OrbitReleasePatch
    {
        private static void Prefix(Ship __instance, out BodyOrbit __state)
        {
            __state = null;
            try
            {
                if (Plugin.OrbitRelease == null || !Plugin.OrbitRelease.Value || __instance == null || CrewSim.system == null) return;
                ShipSitu ss = __instance.objSS;
                if (ss == null || !ss.bOrbitLocked || ss.bBOLocked || ss.bIsBO) return;
                if (GroupReleasePatch.Rides(ss)) return;        // the docked group's release gives it its velocity
                __state = CrewSim.system.GetBO(ss.strBOPORShip);
            }
            catch (Exception e) { Report.Once("Orbit release failed", e); }
        }

        private static void Postfix(Ship __instance, BodyOrbit __state)
        {
            if (__state == null) return;
            try { Rails.Release(__instance.objSS, __state, __instance.objSS.fOrbitW); }
            catch (Exception e) { Report.Once("Orbit release failed", e); }
        }
    }

    /// <summary>
    /// CleanRelease, a docked group coming off an orbit (1.1.0.7, DockGroup.ReleaseOrbit). A docked group rides an
    /// orbit through its anchor, a stand-in at the group's centre of mass (or the player's ship's place) that the
    /// members are carried round at fixed offsets; each member is given the anchor's velocity. The group is let go
    /// here by every route: a member's Ship.UnlockFromOrbit (thrust, docking screen, collision), thrust from any
    /// member (DockGroup.SyncShipInput), and the end of a super fast-forward. The anchor gets the orbit's true
    /// velocity and every member the game moves with it gets the same (Rails.ReleaseGroup). Only a release that
    /// places the group at this moment (updatePositions, the game's default) is touched: one that leaves positions
    /// where they were (the game's own tidy-up when an AI ship joins a group) is left as the game does it.
    /// 1.1.0.4 has no ReleaseOrbit (docked groups are never put on an orbit there), and this part is skipped.
    /// </summary>
    [HarmonyPatch]
    internal static class GroupReleasePatch
    {
        private static readonly Type Group = AccessTools.TypeByName("SolarSystem.DockGroup");
        private static readonly Type Member = AccessTools.TypeByName("SolarSystem.DockGroupMember");
        private static readonly MethodInfo Target = Group == null ? null : AccessTools.Method(Group, "ReleaseOrbit");
        private static readonly FieldInfo AnchorField = Group == null ? null : AccessTools.Field(Group, "Anchor");
        private static readonly FieldInfo ShipsField = Group == null ? null : AccessTools.Field(Group, "DockedShips");
        private static readonly PropertyInfo MemberShip = Member == null ? null : AccessTools.Property(Member, "Ship");
        private static readonly PropertyInfo MemberMoored = Member == null ? null : AccessTools.Property(Member, "IsMooringTarget");
        private static readonly FieldInfo SituGroup = AccessTools.Field(typeof(ShipSitu), "_dockGroup");
        private static bool live;

        internal sealed class Held { public ShipSitu Anchor; public BodyOrbit Bo; public double W; public List<ShipSitu> Members; }

        private static bool Prepare()
        {
            live = Target != null && AnchorField != null && ShipsField != null && MemberShip != null && MemberMoored != null && SituGroup != null;
            return live;
        }

        private static MethodBase TargetMethod() { return Target; }

        private static ShipSitu AnchorOf(object group)
        {
            return group == null ? null : AnchorField.GetValue(group) as ShipSitu;
        }

        /// <summary>
        /// True if this ship's place is held by its docked group's anchor on the same orbit, so the group's release
        /// sets its velocity (Ship.UnlockFromOrbit lets the group go first). False in 1.1.0.4, or if this part is off.
        /// </summary>
        internal static bool Rides(ShipSitu ss)
        {
            if (!live || ss == null) return false;
            try
            {
                ShipSitu anchor = AnchorOf(SituGroup.GetValue(ss));
                return anchor != null && !ReferenceEquals(anchor, ss) && anchor.bOrbitLocked && !anchor.bBOLocked && !anchor.bIsBO && anchor.strBOPORShip == ss.strBOPORShip;
            }
            catch (Exception) { return false; }
        }

        private static void Prefix(object __instance, string boName, bool updatePositions, out Held __state)
        {
            __state = null;
            try
            {
                if (Plugin.OrbitRelease == null || !Plugin.OrbitRelease.Value || !updatePositions || string.IsNullOrEmpty(boName) || CrewSim.system == null) return;
                ShipSitu anchor = AnchorOf(__instance);
                if (anchor == null || !anchor.bOrbitLocked || anchor.bBOLocked || anchor.bIsBO || anchor.strBOPORShip != boName) return;
                BodyOrbit bo = CrewSim.system.GetBO(boName);       // before the game may remove it
                if (bo == null) return;
                List<ShipSitu> members = new List<ShipSitu>();
                System.Collections.IEnumerable ships = ShipsField.GetValue(__instance) as System.Collections.IEnumerable;
                if (ships != null)
                    foreach (object m in ships)
                    {
                        if (m == null || (bool)MemberMoored.GetValue(m, null)) continue;
                        Ship ship = MemberShip.GetValue(m, null) as Ship;
                        if (ship != null && ship.objSS != null) members.Add(ship.objSS);
                    }
                __state = new Held { Anchor = anchor, Bo = bo, W = anchor.fOrbitW, Members = members };
            }
            catch (Exception e) { Report.Once("Docked group release failed", e); }
        }

        private static void Postfix(Held __state)
        {
            if (__state == null) return;
            try { Rails.ReleaseGroup(__state.Anchor, __state.Members, __state.Bo, __state.W); }
            catch (Exception e) { Report.Once("Docked group release failed", e); }
        }
    }

    /// <summary>CleanRelease, undocking from a station: the ship rode the station's orbit and is let go here (Ship.Undock).</summary>
    [HarmonyPatch(typeof(Ship), "Undock")]
    internal static class UndockReleasePatch
    {
        internal sealed class Held { public BodyOrbit Bo; public double W; }

        private static void Prefix(Ship __instance, out Held __state)
        {
            __state = null;
            try
            {
                if (Plugin.OrbitRelease == null || !Plugin.OrbitRelease.Value || __instance == null || CrewSim.system == null) return;
                ShipSitu ss = __instance.objSS;
                if (ss == null || !ss.bBOLocked || ss.bIsBO || ss.bOrbitLocked) return;
                BodyOrbit bo = CrewSim.system.GetBO(ss.strBOPORShip);
                if (bo != null) __state = new Held { Bo = bo, W = ss.fOrbitW };
            }
            catch (Exception e) { Report.Once("Undock release failed", e); }
        }

        private static void Postfix(Ship __instance, Held __state)
        {
            if (__state == null) return;
            try { Rails.Release(__instance.objSS, __state.Bo, __state.W); }
            catch (Exception e) { Report.Once("Undock release failed", e); }
        }
    }

    /// <summary>
    /// CarriedGravity. A free-flying ship is pulled by one body, the one that pulls it hardest, and nothing else.
    /// That body is not standing still: it rides its own orbit, and its parent's, up to the sun, and everything
    /// on rails near it (stations, derelict fields, a ship held to an orbit) is carried along with it. The free
    /// ship is not, so in the body's frame it feels a steady push equal and opposite to the body's own
    /// acceleration: about 6 mm/s2 near Earth, 11 near Venus, 25 near Titan and 110 near Ganymede (the moon's
    /// turn round its planet plus the planet's round the sun). Ships slide off stations and orbits, and a
    /// hold-station spends most of its gas against it.
    ///
    /// Each step the game gives a free ship the stock pull, this adds the body's own motion over the same step:
    /// its velocity change, v(t1) - v(t0), and the matching place change, x(t1) - x(t0) - v(t0) dt, with the
    /// body's places exactly as the game puts them (Rails.Own, the game's formula to the bit, summed up the
    /// parent chain as the game sums it) and its velocities the exact derivative of that (Rails.Own). That is
    /// the body's acceleration integrated over the step exactly, so a ship at rest relative to the body, with
    /// nothing else on it, stays at rest relative to it at any step length. The step error the game's
    /// integrator makes with the pull itself is AccurateStep's business (Accurate), which shares these hooks. Where the star is the strongest body nothing is
    /// added (the star's own small circle is ignored: about 6e-7 m/s2).
    ///
    /// Which ships: exactly those the stock pull is applied to, at the same step, and no others.
    ///  - StarSystem.UpdateShip, the branch for a ship that is not a body, not held to a body and not on an
    ///    orbit: it adds the pull to vAccEx and calls ShipSitu.TimeAdvance(fTimeDelta). Armed here.
    ///  - StarSystem.UpdateDockingGroups: a docked group's anchor that is free gets the pull and its
    ///    DockGroup.TimeAdvance(fTimeDelta) steps it (1.1.0.7 skips the step if a member follows a plotted
    ///    course). Armed there. Members are placed from the anchor afterwards.
    ///  - Inside ShipSitu.TimeAdvance the pull counts only if the step is not taken by a plotted course
    ///    (NavData.TimeAdvance returning true), the ship is not on rails, accelerations are not ignored and
    ///    bIgnoreGrav is off (AI ships holding, waiting or dodging set it; so does a ship paused by the AI).
    ///    The same tests decide whether anything is carried, after the fact (NavStepPatch says whether the
    ///    course took the step).
    ///  - Never: stations and planets (bodies), ships docked to a station or held in a derelict field (held to
    ///    a body), ships held to an orbit (the player's coasting ship, super fast-forward's temporary orbits),
    ///    stellar objects (never pulled by the game), paused frames (no step), and any other caller of
    ///    TimeAdvance (map projections, the docking screen, nav planning, the fast-forward collision look-ahead).
    /// Loaded or shallow-loaded, player or AI: the game pulls them all alike, and so this.
    /// Checks before anything is carried: the body's place at the end of the step must be exactly where the game
    /// has it (dTimeCalcLast and dXReal, to the bit), so a body placed some other way is left to the game.
    /// Cost: per body per frame one orbit solve per level of its chain (planet: 2, moon: 3), kept and shared by
    /// every ship near it; per ship a name lookup and four additions. Nothing is added to the pull the game
    /// shows or the gravity felt aboard (vAccEx is not touched).
    /// </summary>
    internal static class Carry
    {
        /// <summary>The body a ship is pulled by, by name (the game's strBOPORShip). The tests put their own here.</summary>
        internal static Func<string, BodyOrbit> Lookup = name => CrewSim.system != null ? CrewSim.system.GetBO(name) : null;

        private static bool framed, inGroups, broken, carryOn, accurateOn;
        private static double frameStart;
        private static ShipSitu armed, moving;
        private static double armedDt;
        private static BodyOrbit movingBo;
        private static bool navTook;
        private static double startX, startY;

        /// <summary>Steps carried, for the tests.</summary>
        internal static long Carried;

        /// <summary>Whether the frame hooks open at all: either CarriedGravity or AccurateStep (the steps share them).</summary>
        internal static bool Enabled()
        {
            return !broken && (On(Plugin.CarriedGravity) || On(Plugin.AccurateStep));
        }

        private static bool On(ConfigEntry<bool> e) { return e != null && e.Value; }

        internal static void Fail(Exception e)
        {
            broken = true;
            EndFrame();
            Report.Once("Carried gravity and the accurate step failed and are off until the game restarts", e);
        }

        /// <summary>StarSystem.Update begins: the clock reads the start of the step. The carry only (the tests' 0.12.8).</summary>
        internal static void BeginFrame(double epochBefore) { BeginFrame(epochBefore, true, false); }

        /// <summary>StarSystem.Update begins, with which of the two fixes to apply this frame.</summary>
        internal static void BeginFrame(double epochBefore, bool carry, bool accurate)
        {
            carryOn = carry;
            accurateOn = accurate;
            framed = carry || accurate;
            inGroups = false;
            frameStart = epochBefore;
            armed = moving = null;
            movingBo = null;
        }

        internal static void EndFrame()
        {
            framed = inGroups = false;
            armed = moving = null;
            movingBo = null;
        }

        internal static bool Framed { get { return framed; } }
        /// <summary>The clock at the start of the step, while Framed.</summary>
        internal static double Start { get { return frameStart; } }
        internal static void Groups(bool on) { inGroups = on && framed; }
        internal static bool InGroups { get { return inGroups; } }

        /// <summary>The next TimeAdvance of this situ, over dt, is the one the game has just put the pull into.</summary>
        internal static void Arm(ShipSitu situ, double dt)
        {
            armed = framed && situ != null && dt > 0.0 ? situ : null;
            armedDt = dt;
        }

        internal static void Disarm() { armed = null; }

        /// <summary>ShipSitu.TimeAdvance starts. True if this is the armed step and the pull is applied in it.</summary>
        internal static bool Before(ShipSitu situ, double fTime, bool ignoreAccel)
        {
            if (armed == null || !ReferenceEquals(situ, armed)) return false;
            armed = null;
            if (fTime != armedDt || !(fTime > 0.0) || ignoreAccel || situ.bIgnoreGrav) return false;
            if (situ.bIsBO || situ.bBOLocked || situ.bOrbitLocked) return false;
            string name = situ.strBOPORShip;
            BodyOrbit bo = string.IsNullOrEmpty(name) ? null : Lookup(name);
            if (bo == null || bo.boParent == null) return false;       // the star, or nothing: as the game
            moving = situ;
            movingBo = bo;
            navTook = false;
            startX = situ.vPosx;
            startY = situ.vPosy;
            return true;
        }

        /// <summary>NavData.TimeAdvance has run for this situ: true means the plotted course took the step.</summary>
        internal static void NavStep(ShipSitu situ, bool took)
        {
            if (took && moving != null && ReferenceEquals(situ, moving)) navTook = true;
        }

        /// <summary>ShipSitu.TimeAdvance has ended: carry the ship with its body if the pull was applied.</summary>
        internal static void After(ShipSitu situ, double fTime, bool state)
        {
            if (!state) return;
            BodyOrbit bo = movingBo;
            bool took = navTook;
            moving = null;
            movingBo = null;
            navTook = false;
            if (took || bo == null || !framed) return;
            if ((situ.bBOLocked || situ.bIsBO || situ.bOrbitLocked) && situ.strBOPORShip != null) return;
            double t1 = StarSystem.fEpoch;
            if (carryOn)
            {
                double dx, dy, dvx, dvy;
                if (Step(bo, frameStart, t1, fTime, out dx, out dy, out dvx, out dvy))
                {
                    situ.vPosx += dx;
                    situ.vPosy += dy;
                    situ.vVelX += dvx;
                    situ.vVelY += dvy;
                    Carried++;
                }
            }
            if (accurateOn) Accurate.Apply(situ, bo, startX, startY, frameStart, t1, fTime);
        }

        private sealed class Slot { public double T = double.NaN, X, Y, VX, VY; public bool Ok; }
        private sealed class Slots { public readonly Slot A = new Slot(), B = new Slot(); public bool LastA; }
        private static readonly ConditionalWeakTable<BodyOrbit, Slots> cache = new ConditionalWeakTable<BodyOrbit, Slots>();

        /// <summary>
        /// A body's place and velocity at time t in the game's frame. The place is the game's to the bit: its own
        /// place plus its parent's, as BodyOrbit.UpdateTime (and Rails.Update) add them. The two latest times are
        /// kept per body, so the end of one frame is the start of the next and every ship near it shares them.
        /// </summary>
        internal static bool State(BodyOrbit bo, double t, int depth, out double x, out double y, out double vx, out double vy)
        {
            x = y = vx = vy = 0.0;
            if (bo == null || depth > 16) return false;
            Slots s = cache.GetValue(bo, k => new Slots());
            Slot hit = s.A.T == t ? s.A : (s.B.T == t ? s.B : null);
            if (hit == null)
            {
                hit = s.LastA ? s.B : s.A;                                  // the one not used last goes
                double ox, oy, ovx, ovy;
                bool ok = Rails.Own(bo, t, true, out ox, out oy, out ovx, out ovy);
                if (ok && bo.boParent != null)
                {
                    double px, py, pvx, pvy;
                    ok = State(bo.boParent, t, depth + 1, out px, out py, out pvx, out pvy);
                    ox += px;
                    oy += py;
                    ovx += pvx;
                    ovy += pvy;
                }
                hit.T = t;
                hit.X = ox; hit.Y = oy; hit.VX = ovx; hit.VY = ovy;
                hit.Ok = ok && !double.IsNaN(ox + oy + ovx + ovy) && !double.IsInfinity(ox + oy + ovx + ovy);
            }
            s.LastA = ReferenceEquals(hit, s.A);
            x = hit.X; y = hit.Y; vx = hit.VX; vy = hit.VY;
            return hit.Ok;
        }

        /// <summary>
        /// What the body's motion adds to a ship's step from t0 to t1 taken over dt (the game's fTimeDelta): place
        /// x(t1) - x(t0) - v(t0) dt and velocity v(t1) - v(t0). False (nothing added) unless the body stands at t1
        /// exactly where the game put it.
        /// </summary>
        internal static bool Step(BodyOrbit bo, double t0, double t1, double dt, out double dx, out double dy, out double dvx, out double dvy)
        {
            dx = dy = dvx = dvy = 0.0;
            if (bo == null || bo.boParent == null || !(dt > 0.0) || !(t1 >= t0) || bo.dTimeCalcLast != t1) return false;
            double x1, y1, vx1, vy1, x0, y0, vx0, vy0;
            // The start first: it is the end of the last frame, already kept, and the end then takes the other slot.
            if (!State(bo, t0, 0, out x0, out y0, out vx0, out vy0)) return false;
            if (!State(bo, t1, 0, out x1, out y1, out vx1, out vy1)) return false;
            if (x1 != bo.dXReal || y1 != bo.dYReal) return false;
            dx = (x1 - x0) - vx0 * dt;
            dy = (y1 - y0) - vy0 * dt;
            dvx = vx1 - vx0;
            dvy = vy1 - vy0;
            if (double.IsNaN(dx + dy + dvx + dvy) || double.IsInfinity(dx + dy + dvx + dvy)) { dx = dy = dvx = dvy = 0.0; return false; }
            return true;
        }
    }

    /// <summary>
    /// AccurateStep. The game steps a free ship with one pull held constant over the whole step: the pull from where
    /// the ship was at the start of the step to where the body will be at its end (StarSystem.Update moves every
    /// body to the new time before any ship), then ShipSitu.TimeAdvance moves the ship by v dt + a dt^2/2 and its
    /// velocity by a dt. The velocity half is only first order, and the body has moved its whole step (about 16 km
    /// for Earth at 16x and 30 fps) between the two places the pull is taken from. At 1x and 60 fps that is a few
    /// km an hour off a station alongside; at 16x and 30 fps about 200 km near Earth or Venus, and most of the gas
    /// hold-station burns.
    ///
    /// This makes the step velocity Verlet (leapfrog) with the same pull law: the place moves with the pull at the
    /// ship's start place from the body's start place, and the velocity with the mean of that and the pull at the
    /// ship's end place from the body's end place. Second order, the same for any step length, no sub-steps. It is
    /// done as a correction after the game's own step: the game's pull (worked out again from the same figures, to
    /// the bit, and checked against what vAccEx holds) is taken out and the Verlet pull put in. Thrust, torch, lift,
    /// drag and anything else in the step are the game's to rounding, so a burn gives the same delta-v. With
    /// CarriedGravity the end place is the carried one (Verlet in the body's frame); without it, Verlet in the sun's.
    ///
    /// Which ships: exactly those CarriedGravity takes (the armed free-ship step, see Carry), and the body must be
    /// placed at the step's end exactly as the game has it. Nothing on rails, held, docked, on a plotted course or
    /// pulled by the star. The pull the game shows and the gravity felt aboard (Ship.Gravity, from thrust, lift and
    /// drag only) are untouched.
    ///
    /// Cost: three pull evaluations per ship step (the game's, to check, and the two Verlet ones): a power and two
    /// square roots, well under a microsecond. Nothing at all for a ship pulled by the star.
    /// </summary>
    internal static class Accurate
    {
        /// <summary>
        /// Longest step it takes on, as a share of the orbit's turn rate (step times sqrt(GM/r^3)): 0.1 rad, a
        /// sixtieth of an orbit, where Verlet is still good to a few parts in a thousand of the pull. A normal frame
        /// never comes near it (low orbit round Earth turns 0.0011 rad/s, so 16x at a 3 fps hitch, 5.3 s, is
        /// 0.006). Longer steps (a super fast-forward of hours, a jump in time) are left to the game, as they were:
        /// no better formula rescues one step of hours, and no sub-steps are ever taken, so a hitch cannot spiral.
        /// </summary>
        internal const double MaxTurn = 0.1;

        /// <summary>Steps corrected, and steps left to the game as too long, for the tests.</summary>
        internal static long Stepped, TooLong;

        /// <summary>The armed step of a free ship has run: put the Verlet pull in place of the game's.</summary>
        internal static bool Apply(ShipSitu situ, BodyOrbit bo, double x0, double y0, double t0, double t1, double dt)
        {
            if (situ == null || bo == null || bo.boParent == null || !(dt > 0.0) || !(t1 >= t0) || bo.dTimeCalcLast != t1) return false;
            double b0x, b0y, b1x, b1y, v;
            if (!Carry.State(bo, t0, 0, out b0x, out b0y, out v, out v)) return false;
            if (!Carry.State(bo, t1, 0, out b1x, out b1y, out v, out v)) return false;
            if (b1x != bo.dXReal || b1y != bo.dYReal) return false;
            float k = OrbitGravityPatch.Raw();
            // StarSystem.GetGravAccel, the pull the game has just used.
            float gx = Convert.ToSingle(bo.dXReal - x0);
            float gy = Convert.ToSingle(bo.dYReal - y0);
            float d2 = gx * gx + gy * gy;
            if (d2 == 0f) return false;
            float f = (float)((double)k * bo.fMass * Math.Pow(d2, -1.5));
            float sx = gx * f, sy = gy * f;
            // It must be what the step was given (vAccEx holds it, on top of anything already there, normally nothing).
            float tol = 1e-4f * (Math.Abs(sx) + Math.Abs(sy));
            if (!(Math.Abs(situ.vAccEx.x - sx) <= tol && Math.Abs(situ.vAccEx.y - sy) <= tol)) return false;
            double px = situ.vPosx, py = situ.vPosy, vx = situ.vVelX, vy = situ.vVelY;
            int r = Correct((double)k * bo.fMass, x0, y0, b0x, b0y, b1x, b1y, sx, sy, dt, ref px, ref py, ref vx, ref vy);
            if (r == 1) TooLong++;
            if (r != 0) return false;
            situ.vPosx = px;
            situ.vPosy = py;
            situ.vVelX = vx;
            situ.vVelY = vy;
            Stepped++;
            return true;
        }

        /// <summary>
        /// The correction itself, on its own for the tests. gm: the game's G times the body's mass (AU^3/s^2). (x0, y0):
        /// the ship's place at the start of the step; (b0x, b0y), (b1x, b1y): the body's at the start and end; (sx, sy):
        /// the pull the game applied; (px, py, vx, vy): the ship after the game's step (and the carry), corrected in
        /// place. 0 = corrected; 1 = step too long for the orbit (left as it is); 2 = nothing sensible (left).
        /// </summary>
        internal static int Correct(double gm, double x0, double y0, double b0x, double b0y, double b1x, double b1y,
                                    double sx, double sy, double dt, ref double px, ref double py, ref double vx, ref double vy)
        {
            double rx = x0 - b0x, ry = y0 - b0y;
            double r2 = rx * rx + ry * ry;
            if (!(r2 > 0.0) || !(gm > 0.0)) return 2;
            double r = Math.Sqrt(r2);
            double w2 = gm / (r2 * r);                                  // the orbit's turn rate, squared
            if (!(w2 * dt * dt <= MaxTurn * MaxTurn)) return 1;
            double ax = -rx * w2, ay = -ry * w2;                         // the pull at the start
            double h = 0.5 * dt * dt;
            double nx = px + (ax - sx) * h, ny = py + (ay - sy) * h;
            double ex = nx - b1x, ey = ny - b1y;
            double e2 = ex * ex + ey * ey;
            if (!(e2 > 0.0)) return 2;
            double e = Math.Sqrt(e2);
            double w2e = gm / (e2 * e);
            double bx = -ex * w2e, by = -ey * w2e;                       // the pull at the end
            double nvx = vx + (0.5 * (ax + bx) - sx) * dt, nvy = vy + (0.5 * (ay + by) - sy) * dt;
            if (double.IsNaN(nx + ny + nvx + nvy) || double.IsInfinity(nx + ny + nvx + nvy)) return 2;
            px = nx; py = ny; vx = nvx; vy = nvy;
            return 0;
        }
    }

    /// <summary>CarriedGravity: the start and end of the game's step for ships and bodies (StarSystem.Update).</summary>
    [HarmonyPatch(typeof(StarSystem), "Update", new Type[] { typeof(double) })]
    internal static class CarryFramePatch
    {
        private static void Prefix()
        {
            try
            {
                if (Carry.Enabled())
                    Carry.BeginFrame(StarSystem.fEpoch, Plugin.CarriedGravity != null && Plugin.CarriedGravity.Value,
                        Plugin.AccurateStep != null && Plugin.AccurateStep.Value);
                else Carry.EndFrame();
            }
            catch (Exception e) { Carry.Fail(e); }
        }

        private static Exception Finalizer(Exception __exception)
        {
            Carry.EndFrame();
            return __exception;
        }
    }

    /// <summary>CarriedGravity: a ship's own step (StarSystem.UpdateShip). The free-ship branch is told apart inside the step.</summary>
    [HarmonyPatch(typeof(StarSystem), "UpdateShip")]
    internal static class CarryShipPatch
    {
        private static void Prefix(double fTimeDelta, Ship ship)
        {
            if (!Carry.Framed) return;
            try { Carry.Arm(ship != null ? ship.objSS : null, fTimeDelta); }
            catch (Exception e) { Carry.Fail(e); }
        }

        private static Exception Finalizer(Exception __exception)
        {
            Carry.Disarm();
            return __exception;
        }
    }

    /// <summary>CarriedGravity: docked groups (StarSystem.UpdateDockingGroups), whose anchor is stepped under the pull.</summary>
    [HarmonyPatch(typeof(StarSystem), "UpdateDockingGroups")]
    internal static class CarryGroupsPatch
    {
        private static void Prefix() { Carry.Groups(true); }

        private static Exception Finalizer(Exception __exception)
        {
            Carry.Groups(false);
            Carry.Disarm();
            return __exception;
        }
    }

    /// <summary>CarriedGravity: one docked group's step (DockGroup.TimeAdvance, SolarSystem.DockGroup in both 1.1.0.4 and 1.1.0.7).</summary>
    [HarmonyPatch]
    internal static class CarryGroupPatch
    {
        private static readonly Type Group = AccessTools.TypeByName("SolarSystem.DockGroup");
        private static readonly MethodInfo Target = Group == null ? null : AccessTools.Method(Group, "TimeAdvance", new Type[] { typeof(double) });
        private static readonly FieldInfo AnchorField = Group == null ? null : AccessTools.Field(Group, "Anchor");

        private static bool Prepare() { return Target != null && AnchorField != null; }
        private static MethodBase TargetMethod() { return Target; }

        private static void Prefix(object __instance, double timeDelta)
        {
            if (!Carry.InGroups) return;
            try { Carry.Arm(AnchorField.GetValue(__instance) as ShipSitu, timeDelta); }
            catch (Exception e) { Carry.Fail(e); }
        }

        private static Exception Finalizer(Exception __exception)
        {
            if (Carry.InGroups) Carry.Disarm();
            return __exception;
        }
    }

    /// <summary>CarriedGravity: the step itself (ShipSitu.TimeAdvance). Does nothing unless armed for this very situ.</summary>
    [HarmonyPatch(typeof(ShipSitu), "TimeAdvance")]
    internal static class CarryStepPatch
    {
        private static void Prefix(ShipSitu __instance, double fTime, bool bIgnoreAccel, out bool __state)
        {
            __state = false;
            if (!Carry.Framed) return;
            try { __state = Carry.Before(__instance, fTime, bIgnoreAccel); }
            catch (Exception e) { Carry.Fail(e); }
        }

        private static void Postfix(ShipSitu __instance, double fTime, bool __state)
        {
            if (!__state) return;
            try { Carry.After(__instance, fTime, __state); }
            catch (Exception e) { Carry.Fail(e); }
        }
    }

    /// <summary>CarriedGravity: whether a plotted course took the step (NavData.TimeAdvance), in which case the pull was not applied.</summary>
    [HarmonyPatch(typeof(Ostranauts.ShipGUIs.Utilities.NavData), "TimeAdvance")]
    internal static class CarryNavPatch
    {
        private static void Postfix(ShipSitu situUs, bool __result)
        {
            if (__result) Carry.NavStep(situUs, true);
        }
    }

    /// <summary>
    /// The hold-station law, on its own so the tests can fly it: everything in metres and seconds, in the
    /// sun's frame, relative to the ship being held on. The game's autopilot works on velocity alone, bang-bang
    /// on one axis, and sets the other axis's velocity to the target's outright, free; within about 1.5 m/s it
    /// does nothing, so the ship wanders off. This one flies with thrust only:
    ///  - Match: brake the relative velocity to nothing, then take the place reached as the place to hold.
    ///  - Hold: a velocity loop inside a position loop round that place, with what pushes the ship off it
    ///    (the sun's pull, which carries the planet and its stations but is not applied to a free ship, about
    ///    6 mm/s2 near Earth, gone with CarriedGravity; the tide over the gap; and the game's step error, which
    ///    grows with the frame: it pulls the ship towards where the planet will be at the end of the step, about
    ///    20 mm/s2 at 16x and 30 fps in low orbit, gone with AccurateStep) measured each frame from the
    ///    change in relative velocity less the ship's own thrust, and thrust against. Inside a small box it
    ///    coasts, and fires again only once the ship is heading out of a larger one, as a real thruster with a
    ///    minimum impulse would; it aims upwind of the place so the drift carries it across the whole box.
    ///  - Held up (0.22.0): beside something that hangs in place in a body's gravity, a cloud city, the ship alone falls.
    ///    That pull is worked out (Pull) and handed in, and thrust against in full from the first frame; what is measured is
    ///    only what is left over. No coasting then, and no aiming upwind.
    /// Gains shrink with the step so a long frame at 16x cannot make it overshoot (velocity gain times step at
    /// most 0.35, position gain a quarter of the velocity gain), and every wanted acceleration is then cut to
    /// what the thrusters can give, so too little thrust means drift, never a swing.
    /// </summary>
    internal sealed class HoldLaw
    {
        internal const double KvTop = 0.5, KvStep = 0.35, KpTop = 0.1, VMax = 5.0;
        internal const double MatchV = 0.05;                            // m/s: matched, hold here
        internal const double CoastE = 0.5, CoastV = 0.03;              // coast inside this (m, m/s) of the aim point
        internal const double WakeE = 2.0, WakeV = 1.0, Look = 1.0;     // fire again once heading 2 m out (1 s ahead), or at 1 m/s
        internal const double Upwind = 1.2, DBounce = 1E-03;            // against a push of 1 mm/s2 or more, aim 1.2 m upwind and bounce
        internal const double CoastD = 0.05;                            // no coasting against more than this push (m/s2)
        internal const double ObsTau = 5.0, ObsStep = 0.5, ObsMax = 2.0, Jump = 10.0, MaxDt = 10.0;

        internal bool Anchored, Coasting, Primed;
        internal double Matching;                                       // s spent matching
        internal double AnchorX, AnchorY, LastPx, LastPy, LastVx, LastVy, Dx, Dy;

        /// <summary>Forget everything: the next step starts by matching velocity again.</summary>
        internal void Reset()
        {
            Anchored = Coasting = Primed = false;
            Dx = Dy = Matching = 0.0;
        }

        /// <summary>
        /// What a body's gravity does to the ship that it does not do to the thing it holds on, in m/s2: gravity in full beside
        /// something that hangs there or stands on the ground, nothing beside something in orbit, which falls as the ship
        /// does. gm in m3/s2; x, y the ship from the body's centre (m); vx, vy the velocity of the thing held on round it (m/s).
        /// </summary>
        internal static void Pull(double gm, double x, double y, double vx, double vy, out double ax, out double ay)
        {
            ax = ay = 0.0;
            double r = Math.Sqrt(x * x + y * y);
            if (!(gm > 0.0) || !(r > 0.0) || (vx * vx + vy * vy) * r > 0.25 * gm) return;      // half of orbit speed and up: in orbit
            ax = -gm * x / (r * r * r);
            ay = -gm * y / (r * r * r);
        }

        /// <summary>
        /// One frame. io in: [0,1] position (m) and [2,3] velocity (m/s) relative to the target, [4,5] the thrust
        /// acceleration the ship had over the step just ended (m/s2), [6] the acceleration of full thrust on one
        /// axis (m/s2), [7] the share of it allowed (0 to 1), [11,12] the push known beforehand (Pull, m/s2). Out: [8,9] acceleration wanted (m/s2, before the
        /// cut to what is available), [10] 1 when coasting.
        /// </summary>
        internal void Step(double dt, double[] io)
        {
            io[8] = io[9] = 0.0;
            io[10] = 0.0;
            double px = io[0], py = io[1], vx = io[2], vy = io[3], ax = io[4], ay = io[5];
            double hx = io[11], hy = io[12];
            bool held = hx != 0.0 || hy != 0.0;
            double room = io[6] * io[7];
            if (!(dt > 0.0) || double.IsNaN(px + py + vx + vy + ax + ay + room + hx + hy) || double.IsInfinity(px + py + vx + vy + ax + ay + room + hx + hy))
            {
                Reset();
                return;
            }
            if (dt > MaxDt) Reset();
            if (Primed)
            {
                // A jump the step cannot explain (a time skip, a push off a dock, a velocity set from outside):
                // start again from matching.
                double reach = 0.5 * (Math.Max(room, 0.0) + ObsMax + Math.Sqrt(hx * hx + hy * hy)) * dt * dt;
                double qx = px - LastPx - LastVx * dt, qy = py - LastPy - LastVy * dt;
                double mx = (vx - LastVx) / dt - ax, my = (vy - LastVy) / dt - ay;
                mx -= hx; my -= hy;
                if (Math.Sqrt(qx * qx + qy * qy) > Jump + reach || Math.Sqrt(mx * mx + my * my) * dt > 5.0 + ObsMax * dt)
                    Reset();
                else
                {
                    // What pushed the ship relative to the target, besides its own thrust, filtered over ObsTau.
                    double ix = mx - Dx, iy = my - Dy, im = Math.Sqrt(ix * ix + iy * iy);
                    if (im > ObsStep) { ix *= ObsStep / im; iy *= ObsStep / im; }
                    double k = dt / (ObsTau + dt);
                    Dx += k * ix;
                    Dy += k * iy;
                    double dm = Math.Sqrt(Dx * Dx + Dy * Dy);
                    if (dm > ObsMax) { Dx *= ObsMax / dm; Dy *= ObsMax / dm; }
                }
            }
            Primed = true;
            LastPx = px; LastPy = py; LastVx = vx; LastVy = vy;

            double kv = Math.Min(KvTop, KvStep / dt), kp = Math.Min(KpTop, kv / 4.0);
            double tx = Dx + hx, ty = Dy + hy;                       // all that pushes it
            double d = Math.Sqrt(tx * tx + ty * ty);
            double v = Math.Sqrt(vx * vx + vy * vy);
            if (!Anchored)
            {
                io[8] = -kv * vx - tx;
                io[9] = -kv * vy - ty;
                // Matched; or, against a push that swings faster than a long frame lets it follow, near enough.
                Matching += dt;
                if (v < MatchV || (Matching > 30.0 && v < 5.0 * MatchV))
                {
                    Anchored = true;
                    Coasting = false;
                    AnchorX = px;
                    AnchorY = py;
                }
                return;
            }
            if (Coasting)
            {
                double ox = px - AnchorX + vx * Look, oy = py - AnchorY + vy * Look;
                if (Math.Sqrt(ox * ox + oy * oy) > WakeE || v > WakeV || d > CoastD) Coasting = false;
                else { io[10] = 1.0; return; }
            }
            // Along the push (u) and across it. Against a steady push the hold aims upwind of the place, and from
            // downwind it asks only the speed that the push will take off by the time the ship gets there, so it
            // can coast up to the aim point, stop there, and fall back across the box (a bounce: what it spends is
            // what the push takes, and nothing for stopping and starting).
            bool bounce = d >= DBounce && !held;
            double ux = 0.0, uy = 0.0;
            if (d > 0.0) { ux = tx / d; uy = ty / d; }
            double up = held ? 0.0 : Upwind * Math.Min(1.0, d / DBounce);
            double ex = px - (AnchorX - ux * up), ey = py - (AnchorY - uy * up);
            double ea = ex * ux + ey * uy, va = vx * ux + vy * uy;
            double epx = ex - ea * ux, epy = ey - ea * uy, vpx = vx - va * ux, vpy = vy - va * uy;
            double ep = Math.Sqrt(epx * epx + epy * epy), vp = Math.Sqrt(vpx * vpx + vpy * vpy);
            double brake = Math.Max(0.5 * room - d, 0.1 * room);
            double ka = ea > 0.0 && bounce ? Math.Sqrt(2.0 * d * ea) : kp * Math.Abs(ea);
            double sa = Math.Abs(ea) > 0.0 ? Math.Min(Math.Min(ka, Math.Sqrt(2.0 * Math.Max(brake, 0.0) * Math.Abs(ea))), VMax) / Math.Abs(ea) : 0.0;
            double sp = ep > 0.0 ? Math.Min(Math.Min(kp * ep, Math.Sqrt(2.0 * Math.Max(brake, 0.0) * ep)), VMax) / ep : 0.0;
            double wa = -ea * sa;                                   // along speed wanted
            double wpx = -epx * sp, wpy = -epy * sp;                // across
            double cx = wa * ux + wpx, cy = wa * uy + wpy;
            double gx = vx - cx, gy = vy - cy;
            if (d <= CoastD)
            {
                double ax0 = px - AnchorX, ay0 = py - AnchorY;
                bool inside = Math.Sqrt(ax0 * ax0 + ay0 * ay0) <= WakeE - 0.25;
                bool settled = bounce
                    ? inside && ep < CoastE && vp < CoastV && ea > -CoastE && Math.Sqrt(gx * gx + gy * gy) < CoastV
                    : Math.Sqrt(ex * ex + ey * ey) < CoastE && v < CoastV;
                if (settled)
                {
                    Coasting = true;
                    io[10] = 1.0;
                    return;
                }
            }
            io[8] = -kv * gx - tx;
            io[9] = -kv * gy - ty;
        }
    }

    /// <summary>
    /// HoldStation: the nav station's station-keeping autopilot (HoldStationAutoPilot) on the player's own ship
    /// flies HoldLaw through Ship.Maneuver, the same call, engine mode and throttle as the game's, so gas use,
    /// thruster damage and sound are the game's. Its turn towards the target is the game's, unchanged. Only a
    /// command whose pilot is the player's autopilot (AIType.Auto) is taken: police ships borrow the same
    /// class for a shakedown (ShakeDown.ReApproachTarget, a fresh copy each frame) and keep the game's. The
    /// game's checks that end it (target gone, docked, hidden, ship held by a station) are left to the game.
    /// </summary>
    internal static class HoldStation
    {
        private const double MetresPerAU = 149597872000.0;  // the game's AU, 149597872 km (Ship.Maneuver's rotor thrust)

        private sealed class Held
        {
            public readonly HoldLaw Law = new HoldLaw();
            public readonly double[] Io = new double[13];
            public Ostranauts.Ships.Commands.CommandStatus Running;
        }

        private static readonly ConditionalWeakTable<Ostranauts.Ships.Commands.HoldStationAutoPilot, Held> held = new ConditionalWeakTable<Ostranauts.Ships.Commands.HoldStationAutoPilot, Held>();
        private static readonly AccessTools.FieldRef<Ostranauts.Ships.Commands.HoldStationAutoPilot, Ostranauts.Ships.AIPilots.Interfaces.IAICharacter> Pilot =
            AccessTools.FieldRefAccess<Ostranauts.Ships.Commands.HoldStationAutoPilot, Ostranauts.Ships.AIPilots.Interfaces.IAICharacter>("_ai");
        private static readonly AccessTools.FieldRef<Ostranauts.Ships.Commands.HoldStationAutoPilot, double> LastThrust = AccessTools.FieldRefAccess<Ostranauts.Ships.Commands.HoldStationAutoPilot, double>("_timeStampLastThrust");
        private static readonly AccessTools.FieldRef<Ostranauts.Ships.Commands.HoldStationAutoPilot, int> EngineMode = AccessTools.FieldRefAccess<Ostranauts.Ships.Commands.HoldStationAutoPilot, int>("_engineMode");
        private static readonly AccessTools.FieldRef<Ostranauts.Ships.Commands.HoldStationAutoPilot, float> Throttle = AccessTools.FieldRefAccess<Ostranauts.Ships.Commands.HoldStationAutoPilot, float>("_throttleSld");
        private static readonly AccessTools.FieldRef<Ship, double> FuelEff = FuelField();

        private static AccessTools.FieldRef<Ship, double> FuelField()
        {
            try { return AccessTools.FieldRefAccess<Ship, double>("fFuelEfficiencyMod"); }
            catch (Exception) { return null; }
        }

        /// <summary>The frame's command, or null to leave this one to the game.</summary>
        internal static Ostranauts.Ships.Commands.CommandStatus Run(Ostranauts.Ships.Commands.HoldStationAutoPilot cmd)
        {
            var ai = Pilot(cmd);
            if (ai == null || ai.AIType != AIType.Auto) return null;
            Ship us = cmd.ShipUs;
            if (us == null || us.objSS == null || us.LoadState <= Ship.Loaded.Shallow || CrewSim.system == null) return null;
            Ship target = us.shipStationKeepingTarget;
            if (target == null || target.objSS == null)
            {
                Quiet(us);
                return null;
            }
            if (target.bDestroyed)
            {
                // As the game: take the ship of that registration now, without the docked checks.
                Ship again = CrewSim.system.GetShipByRegID(target.strRegID);
                if (again == null || again.objSS == null)
                {
                    Quiet(us);
                    return null;
                }
                us.shipStationKeepingTarget = again;
                target = again;
            }
            else if (us.objSS.bBOLocked || target.HideFromSystem || us.IsDockedWith(target))
            {
                Quiet(us);
                return null;
            }
            Held h = held.GetValue(cmd, k => new Held());
            if (h.Running == null) h.Running = new Ostranauts.Ships.Commands.CommandStatus(Ostranauts.Ships.Commands.CommandCode.Running, cmd);

            GUIOrbitDraw od = null;
            GUIDockSys ds = null;
            if (CrewSim.goUI != null)
            {
                od = CrewSim.goUI.GetComponent<GUIOrbitDraw>();
                ds = CrewSim.goUI.GetComponent<GUIDockSys>();
            }
            Dictionary<string, string> map = od != null ? od.GetPropMap() : null;
            // The player flying by hand, and for two seconds after: theirs. The hold then starts afresh where they left it.
            if ((od != null && od.PlayerThrusting) || (ds != null && ds.PlayerThrusting))
            {
                LastThrust(cmd) = StarSystem.fEpoch;
                h.Law.Reset();
                return h.Running;
            }
            if (StarSystem.fEpoch - LastThrust(cmd) < 2.0)
            {
                h.Law.Reset();
                return h.Running;
            }
            if (map != null)
            {
                string value;
                EngineMode(cmd) = !map.TryGetValue("nKnobEngineMode", out value) ? 1 : int.Parse(value);
                Throttle(cmd) = map.TryGetValue("slidThrottle", out value) ? float.Parse(value) : 0.25f;
            }
            float cap = MathUtils.ExpMap(Throttle(cmd));
            Ship.EngineMode mode = (Ship.EngineMode)EngineMode(cmd);
            ShipSitu me = us.objSS, it = target.objSS;

            // The game's turn towards the target, as it is.
            float c = Mathf.Cos(me.fRot), s = Mathf.Sin(me.fRot);
            float tx = (float)(it.vPosx - me.vPosx), ty = (float)(it.vPosy - me.vPosy);
            float turn = Mathf.Atan2(tx * c + ty * s, -tx * s + ty * c) * (-0.2f + -0.3f / Time.timeScale) - me.fW * 0.3f;
            float lim = 1f / Time.timeScale;
            turn = MathUtils.Clamp(turn, -lim, lim);
            bool still = Mathf.Abs(turn) <= 0.05f && me.fW == 0f;

            float dt = CrewSim.TimeElapsedScaled();
            if (dt <= 0f) return h.Running;
            if (me.bOrbitLocked || me.HasNavData() || me.vAccIn.x != 0f || me.vAccIn.y != 0f)
            {
                // Held to an orbit or flying a plotted course, thrust does nothing (the game's too); under the main
                // drive the hold does not fight it. Turn only, and start afresh once free.
                h.Law.Reset();
                if (still) us.Maneuver(0f, 0f, 0f, 0, 1E-10f);
                else us.Maneuver(0f, 0f, turn * cap, 0, dt, mode);
                return h.Running;
            }

            double full = Authority(us, mode);
            double[] io = h.Io;
            io[0] = (me.vPosx - it.vPosx) * MetresPerAU;
            io[1] = (me.vPosy - it.vPosy) * MetresPerAU;
            io[2] = (me.vVelX - it.vVelX) * MetresPerAU;
            io[3] = (me.vVelY - it.vVelY) * MetresPerAU;
            io[4] = me.vAccRCS.x * MetresPerAU;
            io[5] = me.vAccRCS.y * MetresPerAU;
            io[6] = full;
            io[7] = cap;
            HeldUp(me, target, out io[11], out io[12]);
            h.Law.Step(dt, io);
            bool coast = io[10] != 0.0;
            if (coast && still)
            {
                us.Maneuver(0f, 0f, 0f, 0, 1E-10f);
                return h.Running;
            }
            float fx = 0f, fy = 0f;
            if (!coast && full > 0.0 && cap > 0f)
            {
                double wx = io[8] / full, wy = io[9] / full;
                double sx = wx * c + wy * s, sy = -wx * s + wy * c;     // into the ship's frame, as the game's
                double big = Math.Max(Math.Abs(sx), Math.Abs(sy));
                if (big > cap) { sx *= cap / big; sy *= cap / big; }
                if (!double.IsNaN(sx) && !double.IsNaN(sy)) { fx = (float)sx; fy = (float)sy; }
            }
            us.Maneuver(fx, fy, turn * cap, 0, dt, mode);
            return h.Running;
        }

        /// <summary>The body's pull on the ship beside a station that does not fall with it: HoldLaw.Pull, m/s2. Nothing beside a free ship.</summary>
        private static void HeldUp(ShipSitu me, Ship target, out double ax, out double ay)
        {
            ax = ay = 0.0;
            ShipSitu it = target.objSS;
            BodyOrbit bo;
            if (!it.bIsBO && !it.bBOLocked && !target.IsGroundStation()) return;
            if (string.IsNullOrEmpty(me.strBOPORShip) || CrewSim.system.aBOs == null || !CrewSim.system.aBOs.TryGetValue(me.strBOPORShip, out bo) || bo == null) return;
            HoldLaw.Pull(OrbitGravityPatch.Raw() * bo.fMass * MetresPerAU * MetresPerAU * MetresPerAU, (me.vPosx - bo.dXReal) * MetresPerAU, (me.vPosy - bo.dYReal) * MetresPerAU,
                (it.vVelX - bo.dVelX) * MetresPerAU, (it.vVelY - bo.dVelY) * MetresPerAU, out ax, out ay);
            // The cities go round Venus at 37 m/s and its air stands still: up to half a g on a 50 t ship side on, more on a light one. Docked, she has the group's.
            if (RealLiftAir.On) { ax += (me.vAccLift.x + me.vAccDrag.x) * MetresPerAU; ay += (me.vAccLift.y + me.vAccDrag.y) * MetresPerAU; }
        }

        /// <summary>
        /// Metres per second squared that full thrust on one axis gives, as Ship.Maneuver works it out: RCS
        /// (scaled by the pilot's fuel efficiency, which the game applies to the thrust as well as the gas) and,
        /// in ROTOR or MIXED, lift rotors; AUTO picks as Maneuver does. Mass includes docked ships.
        /// </summary>
        private static double Authority(Ship us, Ship.EngineMode mode)
        {
            float lift = us.LiftRotorsThrustStrength;
            float eff = us.CurrentRotorEfficiency;
            if (mode == Ship.EngineMode.AUTO) mode = (lift > 0f && eff > 0f) ? Ship.EngineMode.MIXED : Ship.EngineMode.RCS;
            double a = 0.0;
            if (mode == Ship.EngineMode.ROTOR || mode == Ship.EngineMode.MIXED)
            {
                double mass = us.Mass;
                IReadOnlyList<Ship> docked = us.GetAllDockedShips();
                if (docked != null) foreach (Ship d in docked) if (d != null) mass += d.Mass;
                if (mass <= 0.0) mass = 0.01;
                a += lift * eff / 149597872.0 / mass;
            }
            if (mode == Ship.EngineMode.RCS || mode == Ship.EngineMode.MIXED)
            {
                double fuel = 1.0;
                if (FuelEff != null) { try { fuel = FuelEff(us); } catch (Exception) { fuel = 1.0; } }
                a += us.RCSAccelMax * fuel;
            }
            a *= MetresPerAU;
            return double.IsNaN(a) || double.IsInfinity(a) || a < 0.0 ? 0.0 : a;
        }

        /// <summary>Ends any thrust the hold left set, as the game's own coast does, once, when it stops.</summary>
        private static void Quiet(Ship us)
        {
            if (us.objSS.vAccRCS.x != 0f || us.objSS.vAccRCS.y != 0f) us.Maneuver(0f, 0f, 0f, 0, 1E-10f);
        }
    }

    /// <summary>HoldStation: the station-keeping autopilot's frame, for the player's ship. Any fault hands it back to the game for good.</summary>
    [HarmonyPatch(typeof(Ostranauts.Ships.Commands.HoldStationAutoPilot), "RunCommand")]
    internal static class HoldStationPatch
    {
        private static bool broken;

        private static bool Prefix(Ostranauts.Ships.Commands.HoldStationAutoPilot __instance, ref Ostranauts.Ships.Commands.CommandStatus __result)
        {
            if (broken || Plugin.HoldStation == null || !Plugin.HoldStation.Value || __instance == null) return true;
            try
            {
                Ostranauts.Ships.Commands.CommandStatus r = HoldStation.Run(__instance);
                if (r == null) return true;
                __result = r;
                return false;
            }
            catch (Exception e)
            {
                broken = true;
                Report.Once("Hold station failed, the game's own is back in use", e);
                return true;
            }
        }
    }

    /// <summary>
    /// Traffic: ships that fly on lift rotors alone (rotors and no RCS thrusters: the Sundancer, about a third of the
    /// scavengers the Venus cloud stations send out) and where those rotors can hold them up. In Ship.Maneuver's ROTOR
    /// mode full throttle gives strength x efficiency / 149597872 / mass AU/s2 (the mass with any docked ships), and
    /// the efficiency is the outside pressure over 100 kPa, at most 1.5 (Ship.CurrentRotorEfficiency, read from the
    /// ship's void room). Rotors can hold a ship at a place when that is at least the pull of the body there, with the
    /// game's own gravity figure (OrbitGravityPatch.Raw). The outside pressure is the nearest body's air at the ship's
    /// radius plus its distance from the body's centre, as StarSystem.IsInAtmo and the AI's own checks read it. For a
    /// Sundancer (strength 450, 1,073 kg) that reaches up to about 195 km above Venus (2 kPa); the cloud stations sit at
    /// 50 km in about 150 kPa, and the orbital station hundreds of km above any air.
    /// </summary>
    internal static class Rotors
    {
        private const double KmPerAU = 149597872.0;          // Ship.Maneuver divides by 149597870f, which is this

        /// <summary>
        /// The power for AirModel.Rotor. At the game's heights, one that leaves rotor ships about the ceilings they had in the
        /// game's thicker air (Squall over Venus: 165 km in the game, 161 so; 131 by the game's own rule).
        /// </summary>
        internal static double Power { get { return RealAirPatch.On ? Plugin.RotorThinAir.Value : SmoothAir.RotorPower; } }

        /// <summary>Lift rotor efficiency in outside air of this pressure, as Ship.CurrentRotorEfficiency works it out.</summary>
        internal static float Efficiency(double kPa)
        {
            float raw = Mathf.Clamp((float)kPa / 100f, 0f, 1.5f);
            return (float)AirModel.Rotor(raw, Power);
        }

        /// <summary>Acceleration at full throttle (AU/s2), as Ship.Maneuver gives it in ROTOR mode.</summary>
        internal static double Accel(float strength, float efficiency, double mass)
        {
            if (!(mass > 0.0)) mass = 0.01;                      // Maneuver's floor
            return (double)(strength * efficiency) / KmPerAU / mass;
        }

        /// <summary>A body's pull (AU/s2) at this distance (AU) from its centre, with gravity figure k (AU3/kg/s2).</summary>
        internal static double Pull(double k, double bodyMass, double distance)
        {
            return distance > 0.0 ? k * bodyMass / (distance * distance) : double.PositiveInfinity;
        }

        /// <summary>The outside pressure (kPa) a ship of this radius (AU) reads at this distance (AU) from the body's centre.</summary>
        internal static double OutsideKPa(BodyOrbit bo, double distance, double radius)
        {
            if (bo == null) return 0.0;
            JsonAtmosphere air = bo.GetAtmosphereAtDistance(radius + distance);
            return air != null ? air.GetTotalKPA() : 0.0;
        }

        /// <summary>Whether rotors of this strength can hold a ship of this mass and radius at (x, y) against the body's pull.</summary>
        internal static bool CanHold(float strength, double mass, double radius, BodyOrbit bo, double x, double y, double k)
        {
            if (bo == null || !(strength > 0f)) return false;
            double dx = x - bo.dXReal, dy = y - bo.dYReal;
            double d = Math.Sqrt(dx * dx + dy * dy);
            return Accel(strength, Efficiency(OutsideKPa(bo, d, radius)), mass) >= Pull(k, bo.fMass, d);
        }

        /// <summary>Rotors and no thrust from thrusters (none fitted gives 0, or 0/0 with no mass).</summary>
        internal static bool Only(float strength, double rcsAccelMax)
        {
            return strength > 0f && !(rcsAccelMax > 0.0);
        }

        internal static bool Only(Ship ship)
        {
            return ship != null && Only(ship.LiftRotorsThrustStrength, ship.RCSAccelMax);
        }

        /// <summary>The mass Ship.Maneuver divides the thrust by: the ship's and every ship docked to it.</summary>
        internal static double Mass(Ship ship)
        {
            double mass = ship.Mass;
            IReadOnlyList<Ship> docked = ship.GetAllDockedShips();
            if (docked != null) foreach (Ship d in docked) if (d != null) mass += d.Mass;
            return mass;
        }

        /// <summary>Whether this ship's rotors could hold it where that situ is (a place, or a target's).</summary>
        internal static bool CanHold(Ship ship, ShipSitu at)
        {
            BodyOrbit bo = CrewSim.system.GetNearestBO(at, StarSystem.fEpoch, false);
            return CanHold(ship.LiftRotorsThrustStrength, Mass(ship), ship.objSS.GetRadiusAU(), bo, at.vPosx, at.vPosy, OrbitGravityPatch.Raw());
        }

        internal static bool On(ConfigEntry<bool> e) { return e != null && e.Value; }
    }

    /// <summary>
    /// RotorShipsStayInAir, the launch. AIShipManager.SpawnScavs picks a spot 70 to 870 km from a random station and calls
    /// SpawnAI(AIType, x, y, bool), which builds the pilot (ScavPilot.CreateAIShip puts the ship just above its home
    /// station, moving with it) and then moves the ship to that spot, keeping the station's velocity. Round a cloud
    /// station that spot can be hundreds of km above the air, nearly at rest: a ship with no thrusters just falls. If
    /// its rotors could not hold it at the spot, it goes back exactly where its pilot had put it: the station brought to
    /// this moment, its velocity, ShipSitu.PlaceOrbitPosition and AIShip.RandomizeSpawnPosition, as CreateAIShip does.
    /// </summary>
    [HarmonyPatch(typeof(AIShipManager), "SpawnAI", new Type[] { typeof(AIType), typeof(double), typeof(double), typeof(bool) })]
    internal static class RotorLaunchPatch
    {
        private static bool broken;

        private static void Postfix(Ostranauts.Ships.AIPilots.AIShip __result)
        {
            if (broken || !Rotors.On(Plugin.RotorShipsStayInAir) || __result == null) return;
            try
            {
                Ship ship = __result.Ship;
                if (ship == null || ship.objSS == null || CrewSim.system == null || !Rotors.Only(ship)) return;
                if (Rotors.CanHold(ship, ship.objSS)) return;
                Ship home = CrewSim.system.GetShipByRegID(__result.HomeStation);
                if (home == null || home.objSS == null) return;
                ShipSitu hs = home.objSS;
                hs.TimeAdvance(0.0);
                ship.objSS.vVelX = hs.vVelX;
                ship.objSS.vVelY = hs.vVelY;
                ship.objSS.PlaceOrbitPosition(hs);
                Ostranauts.Ships.AIPilots.AIShip.RandomizeSpawnPosition(ship, hs.strBOPORShip);
                Plugin.Log.LogInfo("Traffic: " + ship.strRegID + " flies on rotors alone and could not be held up at its launch spot; launched beside " + home.strRegID + " instead.");
            }
            catch (Exception e)
            {
                broken = true;
                Report.Once("Rotor ship launch check failed, the game's own is back in use", e);
            }
        }
    }

    /// <summary>
    /// RotorShipsStayInAir, the jobs. TargetNewIfNone picks a scavenger's next job: GenerateNavData plots a course to a
    /// target on rails (a station, a derelict in a field), GetNeededFuel weighs one that is not. Both let a ship with
    /// rotors that is in the air go anywhere (GetNeededFuel answers with its gas, GenerateNavData only refuses a plot in
    /// the air when the ship has no rotors), and ScavPilot.GetTarget's fuel check never says no to a ship with no
    /// thrusters (it compares NaN). So a Sundancer could plot up to the orbital station or its derelicts, arrive, and
    /// have nothing to fly on. A job where its rotors could not hold it is refused here, as the game refuses one it
    /// cannot reach (no plot, or -1); the game then picks another. Every other ship and job is the game's.
    /// </summary>
    internal static class RotorJobs
    {
        private static bool broken;

        internal static bool Refuses(Ostranauts.Ships.Commands.TargetNewIfNone cmd, Ostranauts.Ships.TargetData target)
        {
            if (broken || !Rotors.On(Plugin.RotorShipsStayInAir) || cmd == null || target == null || target.Situ == null || CrewSim.system == null) return false;
            try
            {
                Ship us = cmd.ShipUs;
                if (us == null || us.objSS == null || !Rotors.Only(us)) return false;
                return !Rotors.CanHold(us, target.Situ);
            }
            catch (Exception e)
            {
                broken = true;
                Report.Once("Rotor ship job check failed, the game's own is back in use", e);
                return false;
            }
        }
    }

    /// <summary>RotorShipsStayInAir: a course to a target on rails (TargetNewIfNone.GenerateNavData, private).</summary>
    [HarmonyPatch(typeof(Ostranauts.Ships.Commands.TargetNewIfNone), "GenerateNavData")]
    internal static class RotorPlotPatch
    {
        private static bool Prefix(Ostranauts.Ships.Commands.TargetNewIfNone __instance, Ostranauts.Ships.TargetData target, ref Ostranauts.ShipGUIs.Utilities.NavData __result)
        {
            if (!RotorJobs.Refuses(__instance, target)) return true;
            __result = null;
            return false;
        }
    }

    /// <summary>RotorShipsStayInAir: the fuel for a target not on rails (TargetNewIfNone.GetNeededFuel, private; below 0 = unreachable).</summary>
    [HarmonyPatch(typeof(Ostranauts.Ships.Commands.TargetNewIfNone), "GetNeededFuel")]
    internal static class RotorFuelPatch
    {
        private static bool Prefix(Ostranauts.Ships.Commands.TargetNewIfNone __instance, Ostranauts.Ships.TargetData target, ref double __result)
        {
            if (!RotorJobs.Refuses(__instance, target)) return true;
            __result = -1.0;
            return false;
        }
    }

    /// <summary>
    /// RotorHandFlying: the game's hand-flying law, AIShipManager.AIIntercept2 (behind FlyToManual, Undock, HaulShip and
    /// collision evasion), with the acceleration the ship has passed in. The game reads it from Ship.RCSAccelMax, which is
    /// nothing for a ship with no thrusters, so its throttle comes out 0/0 and Maneuver, in RCS mode, stops at once.
    /// Every decision here is the game's, in its own number types and order: aim short of the target by the trim; with
    /// over 5 m/s of drift across the line of sight, add a push 45 degrees off it, to the side that cancels the drift
    /// (turned as the game's MathUtils.RotateAngleCCW and CW turn, which use the new x for y); plan with half of the
    /// acceleration, itself at most 28.4 m/s2; inside the stopping distance (plus 1.25 x speed x timeDiff) brake along the
    /// relative velocity; against the ATC situ's speed limit, brake or coast; inside the stopping distance, double the
    /// throttle (at most full). Out: the thrust in the sun's frame as a share of full (its length is the throttle), and the
    /// aim the game steers by. Given an acceleration equal to a ship's RCSAccelMax, the thrust is the game's (the tests
    /// check it against a line-for-line copy of AIIntercept2).
    /// </summary>
    internal static class HandLaw
    {
        private const double SpeedCap = 1.9016982118751132E-10;        // 28.4 m/s2
        private const double DefaultMaxSpeed = 5.013440329548757E-09;  // 750 m/s
        private const double Drift = 3.34229345588799E-11;             // 5 m/s across the line of sight
        private const double Moving = 6.68458691177598E-11;            // 10 m/s
        private const float Half = 0.5f;
        private static readonly double Cos45 = Math.Cos(45.0 * Math.PI / 180.0), Sin45 = Math.Sin(45.0 * Math.PI / 180.0);

        internal static void Decide(double px, double py, double vx, double vy, double cx, double cy, double cvx, double cvy, double trim,
                                    bool atc, double atcVX, double atcVY, double maxSpeed, double timeDiff, double accel,
                                    out float thrustX, out float thrustY, out float aimX, out float aimY)
        {
            if (maxSpeed == 0.0) maxSpeed = DefaultMaxSpeed;
            double relVX = cvx - vx, relVY = cvy - vy;
            float ox = (float)(cx - px), oy = (float)(cy - py);
            float tx = ox, ty = oy;
            Resize(ref tx, ref ty, (float)trim);
            ox -= tx;
            oy -= ty;
            double sx = ox, sy = oy;
            Resize(ref sx, ref sy, 1.0);
            double across = sx * relVY - sy * relVX;
            if (across > Drift)
            {
                sx = sx * Cos45 - sy * Sin45;
                sy = sx * Sin45 + sy * Cos45;
            }
            else if (across < -Drift)
            {
                sx = sx * Cos45 + sy * Sin45;
                sy = -sx * Sin45 + sy * Cos45;
            }
            else sx = sy = 0.0;
            double speed = Math.Sqrt(relVX * relVX + relVY * relVY);
            float range = (float)Math.Sqrt(ox * ox + oy * oy);
            double plan = accel <= SpeedCap ? accel : SpeedCap;
            plan = (double)Half * plan;
            double stop = speed * speed / (2.0 * plan);
            double lead = speed * timeDiff * 1.25;
            if (speed > Moving && (double)range < stop + lead)
            {
                ox = (float)relVX;
                oy = (float)relVY;
                sx = sy = 0.0;
            }
            else if (atc)
            {
                double ux = atcVX - vx, uy = atcVY - vy;
                double over = Math.Sqrt(ux * ux + uy * uy);
                if (over > maxSpeed)
                {
                    float ax = (float)ux * 149597870f, ay = (float)uy * 149597870f;
                    float bx = ox * 149597870f, by = oy * 149597870f;
                    Unit(ref ax, ref ay);
                    Unit(ref bx, ref by);
                    float dot = ax * bx + ay * by;
                    if (dot < 0f)
                    {
                        if (over > maxSpeed * 1.25)
                        {
                            ox = (float)relVX;
                            oy = (float)relVY;
                        }
                        else if ((double)Math.Abs(dot + 1f) < 0.0001)
                        {
                            ox = oy = 0f;
                            sx = sy = 0.0;
                        }
                        else ox = oy = 0f;
                    }
                }
            }
            float power = (float)(plan / accel);
            if ((double)range < stop && power < 1f) power = Math.Min(1f, power / Half);
            float wx = ox + (float)sx, wy = oy + (float)sy;
            Resize(ref wx, ref wy, power);
            thrustX = wx;
            thrustY = wy;
            aimX = ox;
            aimY = oy;
        }

        /// <summary>MathUtils.SetLength, floats.</summary>
        private static void Resize(ref float u, ref float v, float length)
        {
            float n = u * u + v * v;
            if (n == 0f) return;
            float k = length / (float)Math.Sqrt(n);
            u *= k;
            v *= k;
        }

        /// <summary>MathUtils.SetLength, doubles.</summary>
        private static void Resize(ref double u, ref double v, double length)
        {
            double n = u * u + v * v;
            if (n == 0.0) return;
            double k = length / Math.Sqrt(n);
            u *= k;
            v *= k;
        }

        /// <summary>MathUtils.NormalizeVector: a short vector is first divided by its length, then Unity's normalized.</summary>
        private static void Unit(ref float x, ref float y)
        {
            float m = (float)Math.Sqrt(x * x + y * y);
            if (m < 1E-05f) { x /= m; y /= m; }
            m = (float)Math.Sqrt(x * x + y * y);
            if (m > 1E-05f) { x /= m; y /= m; }
            else x = y = 0f;
        }
    }

    /// <summary>
    /// RotorHandFlying: flies a ship by hand on its rotors. Only a ship whose thrusters give nothing (RCSAccelMax not over
    /// 0) and whose rotors work where it is; every other ship flies the game's own AIIntercept2. The acceleration is the
    /// rotors' at the efficiency Maneuver will use: the ship's own (a loaded ship reads it from its void room), or, for a
    /// ship with no rooms (every unloaded AI ship; Ship.CurrentRotorEfficiency then reads 0), the outside air where it is,
    /// which RotorEfficiencyPatch hands Maneuver for that one call. The thrust goes into the ship's frame with the same
    /// angle Maneuver turns it back with; the turn is the game's (CalculateAISteeringInput), the step its own
    /// (TimeElapsedScaled, at most 0.125 s), and the call Maneuver in ROTOR mode, as the player's rotor flight uses.
    /// </summary>
    internal static class HandFlying
    {
        private static Ship armed;
        private static float armedEfficiency;

        /// <summary>The efficiency to hand Ship.CurrentRotorEfficiency, while Fly is inside Maneuver for this very ship.</summary>
        internal static bool Supplies(Ship ship, out float efficiency)
        {
            efficiency = armedEfficiency;
            return armed != null && ReferenceEquals(ship, armed);
        }

        /// <summary>True if it flew the ship; false leaves the step to the game.</summary>
        internal static bool Fly(Ship ship, double chaseX, double chaseY, double chaseVX, double chaseVY, double trim, ShipSitu atc, double maxSpeed, double timeDiff)
        {
            ShipSitu me = ship.objSS;
            if (me == null || me.bIsBO || CrewSim.system == null) return false;
            if (ship.RCSAccelMax > 0.0) return false;
            float lift = ship.LiftRotorsThrustStrength;
            if (!(lift > 0f)) return false;
            float eff = ship.CurrentRotorEfficiency;
            bool supply = !(eff > 0f);
            if (supply)
            {
                BodyOrbit bo = CrewSim.system.GetNearestBO(me, StarSystem.fEpoch, false);
                if (bo == null) return false;
                double dx = me.vPosx - bo.dXReal, dy = me.vPosy - bo.dYReal;
                eff = Rotors.Efficiency(Rotors.OutsideKPa(bo, Math.Sqrt(dx * dx + dy * dy), me.GetRadiusAU()));
                if (!(eff > 0f)) return false;
            }
            double accel = Rotors.Accel(lift, eff, Rotors.Mass(ship));
            if (!(accel > 0.0) || double.IsInfinity(accel)) return false;
            float tx, ty, ax, ay;
            HandLaw.Decide(me.vPosx, me.vPosy, me.vVelX, me.vVelY, chaseX, chaseY, chaseVX, chaseVY, trim,
                atc != null, atc != null ? atc.vVelX : 0.0, atc != null ? atc.vVelY : 0.0, maxSpeed, timeDiff, accel,
                out tx, out ty, out ax, out ay);
            float c = Mathf.Cos(me.fRot), s = Mathf.Sin(me.fRot);
            float fx = tx * c + ty * s, fy = -tx * s + ty * c;
            float steer = AIShipManager.CalculateAISteeringInput(ax, ay, s, c, me.fW);
            float dt = Mathf.Min(CrewSim.TimeElapsedScaled(), 0.125f);
            if (supply)
            {
                armed = ship;
                armedEfficiency = eff;
            }
            try { ship.Maneuver(fx, fy, steer, 0, dt, Ship.EngineMode.ROTOR); }
            finally { armed = null; }
            return true;
        }
    }

    /// <summary>RotorHandFlying: AIShipManager.AIIntercept2. A ship it does not take is the game's, untouched.</summary>
    [HarmonyPatch(typeof(AIShipManager), "AIIntercept2")]
    internal static class RotorFlyingPatch
    {
        private static bool broken;

        private static bool Prefix(Ship shipInterceptor, double chaseX, double chaseY, double chaseVX, double chaseVY, double fTrim, ShipSitu shipATC, double maxSpeed, double timeDiff)
        {
            if (broken || !Rotors.On(Plugin.RotorHandFlying) || shipInterceptor == null) return true;
            try { return !HandFlying.Fly(shipInterceptor, chaseX, chaseY, chaseVX, chaseVY, fTrim, shipATC, maxSpeed, timeDiff); }
            catch (Exception e)
            {
                broken = true;
                Report.Once("Rotor hand-flying failed, the game's own is back in use", e);
                return true;
            }
        }
    }

    /// <summary>RotorHandFlying: Ship.CurrentRotorEfficiency, replaced only inside HandFlying's own Maneuver call for that ship.</summary>
    [HarmonyPatch]
    internal static class RotorEfficiencyPatch
    {
        private static MethodBase TargetMethod() { return AccessTools.PropertyGetter(typeof(Ship), "CurrentRotorEfficiency"); }

        private static void Postfix(Ship __instance, ref float __result)
        {
            float eff;
            if (HandFlying.Supplies(__instance, out eff)) __result = eff;
        }
    }

    /// <summary>
    /// ParkedShips. CrewSim.DockAndDespawn takes an AI ship that docks at a station out of play: it hides it (HideFromSystem,
    /// which also turns its collisions off), names the station in strAIDespawnedAt and moves the crew across. It neither
    /// docks it nor holds it, so StarSystem.UpdateShip goes on stepping it as a free ship under gravity: at a station in the
    /// air or on the ground it falls through the planet and is flung out (saves show hidden ships inside Venus and leaving
    /// at up to 1,216 km/s). When the game brings it back (AIShip.FindShipForFaction, ResetShipState, then the pilot's
    /// CreateAIShip places it beside its station) that no longer matters, but until then it flies about the system.
    /// After each such step the ship is put at a fixed spot beside the station: the station's place, brought to this moment
    /// as CreateAIShip does, plus the two radii and 10 m (the gap ShipSitu.PlaceOrbitPosition leaves), straight out from
    /// the body the station goes round, with the station's velocity. Nothing is remembered: the spot is worked out again at
    /// every step from the station, so it cannot drift, it survives saving and loading, and a ship already flung away in a
    /// save is back on its first step. None of the game's lock flags is used: they are saved, the AI will not fly a ship
    /// held to a body, and PlaceOrbitPosition does nothing to one. Only hidden ships the game put away at a station that is
    /// on rails; hidden ships with no station named (shop stock and the like), docked ones and any held to an orbit or a
    /// body are the game's.
    /// </summary>
    internal static class Parked
    {
        internal const float Gap = 6.684587E-11f;            // 10 m, as PlaceOrbitPosition
        private const double FarKm = 100.0;                   // worth a line in the log when put back from further than this
        private const double KmPerAU = 149597872.0;

        /// <summary>The spot: reach (AU) from the station's place, straight out from the body's centre (or along +x with no body).</summary>
        internal static void Spot(double sx, double sy, bool body, double bx, double by, double reach, out double x, out double y)
        {
            double ux = 1.0, uy = 0.0;
            if (body)
            {
                double dx = sx - bx, dy = sy - by, n = Math.Sqrt(dx * dx + dy * dy);
                if (n > 0.0) { ux = dx / n; uy = dy / n; }
            }
            x = sx + ux * reach;
            y = sy + uy * reach;
        }

        /// <summary>Brings the station's situ to this moment and puts the ship's beside it, moving with it.</summary>
        internal static void Place(ShipSitu ship, ShipSitu station, BodyOrbit body)
        {
            station.TimeAdvance(0.0);
            double reach = (double)(station.GetRadiusAU() + ship.GetRadiusAU() + Gap);
            double x, y;
            Spot(station.vPosx, station.vPosy, body != null, body != null ? body.dXReal : 0.0, body != null ? body.dYReal : 0.0, reach, out x, out y);
            ship.vPosx = x;
            ship.vPosy = y;
            ship.vVelX = station.vVelX;
            ship.vVelY = station.vVelY;
        }

        /// <summary>After the game's step of a ship: holds it if it is one the game has put away at a station.</summary>
        internal static void Hold(Ship ship)
        {
            if (!ship.HideFromSystem || string.IsNullOrEmpty(ship.strAIDespawnedAt)) return;
            ShipSitu me = ship.objSS;
            if (me == null || me.bIsBO || me.bBOLocked || me.bOrbitLocked || ship.bDocked) return;
            Ship station = CrewSim.system.GetShipByRegID(ship.strAIDespawnedAt);
            if (station == null || station.bDestroyed || station.objSS == null) return;
            ShipSitu st = station.objSS;
            if (!st.bIsBO && !st.bBOLocked) return;
            // A station on its own rails names that orbit; the body it goes round is the orbit's parent. One held to a body names the body.
            BodyOrbit bo = string.IsNullOrEmpty(st.strBOPORShip) ? null : CrewSim.system.GetBO(st.strBOPORShip);
            if (bo != null && st.bIsBO) bo = bo.boParent;
            double x0 = me.vPosx, y0 = me.vPosy;
            Place(me, st, bo);
            double km = Math.Sqrt((me.vPosx - x0) * (me.vPosx - x0) + (me.vPosy - y0) * (me.vPosy - y0)) * KmPerAU;
            if (km > FarKm)
                Plugin.Log.LogInfo("Traffic: " + ship.strRegID + ", out of play since docking at " + station.strRegID + ", was " + km.ToString("F0") + " km away from it; put back beside it.");
        }
    }

    /// <summary>ParkedShips: after StarSystem.UpdateShip (and the orbit work round its step), for every ship.</summary>
    [HarmonyPatch(typeof(StarSystem), "UpdateShip")]
    internal static class ParkedShipPatch
    {
        private static bool broken;

        private static void Postfix(Ship ship)
        {
            if (broken || ship == null || !Rotors.On(Plugin.ParkedShips) || CrewSim.system == null) return;
            try { Parked.Hold(ship); }
            catch (Exception e)
            {
                broken = true;
                Report.Once("Holding ships out of play beside their station failed, the game's own is back in use", e);
            }
        }
    }
}
