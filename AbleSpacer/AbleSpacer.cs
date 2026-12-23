using System.Reflection;
// Able Spacer: daily life aboard. Crew find something sensible to do when the work runs out,
// long rests are planned hour by hour, and people have only so much body and mind to spend in a day.
// On a work shift with nothing on the task list, stock crew stand idle. With Able Spacer, an idle
// crew member on your ship picks up a standing duty instead, unless they would rather slack off:
//  - Exercise: anyone whose muscles are wasting in micro-g works out first, on a free treadmill or
//    FLEX trainer.
//  - Watch: one person sits a watch at a powered nav console. While someone is on watch, trouble
//    is noticed at once: a hull hit, a fire breaking out, or the ship losing air drops the game out
//    of fast-forward and the watchstander calls it out. With nobody on watch, things go as they do.
//  - Study: at a terminal or from a textbook aboard, on what the ship needs: first a skill nobody
//    aboard has, then anything else they lack. Terminals teach (the Study section near the end of
//    this file, which was the Night School mod); Take a Seat puts them in a chair.
// Upkeep needs nothing new: tick "Restore" for a crew member in the roster and the stock game has
// them maintain worn gear when they are idle.
using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AbleSpacer
{
    [BepInPlugin(Guid, "Able Spacer", Version)]
    [BepInDependency(School.OldGuid, BepInDependency.DependencyFlags.SoftDependency)]     // an old Night School loads first, so it can be seen
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.ablespacer";
        public const string Version = "0.11.29";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, Watch, Study, Exercise, RestMeals, RestPlan, Player, Naps, RestPlaces, ReservesOn, OutfitsOn, Shoes, UniformSheet, ExerciseAtGear, ManualMark, RestShowers, Fitness, Ambitions;
        internal static ConfigEntry<float> ShowerReserve;
        internal static ConfigEntry<bool> SuitSafety;
        internal static ConfigEntry<float> SuitCautionO2, SuitCautionCO2, SuitEvaCautionCO2, SuitGoOutMinutes, SuitLowAirMinutes, SuitResealMinutes;
        internal static ConfigEntry<int> SuitShortTripTiles, SuitBriefCrossingTiles;
        internal static ConfigEntry<float> HelmetHoldMinutes, SlackChance, WatchHours, LeakRate, ExerciseHours, UpkeepRate, LabourHours, StudyHours;
        internal static ConfigEntry<int> RestBlock;
        internal static ConfigEntry<bool> GLoad, CaptainPaysMedical, InterruptsSkip, RestToilet, RestTiredness;
        internal static ConfigEntry<float> GLoadStrength, GLoadFood;
        internal static ConfigEntry<bool> TeachesPiloting, WatchSeated, SkipRefusedStudy;
        internal static ConfigEntry<float> PilotingHours, SimulatorRate;
        internal static ConfigEntry<bool> BurnAlarm, BurnSafePlaces, BurnOnSkip;
        internal static ConfigEntry<float> BurnAlarmLead, BurnDressLead;
        internal static ConfigEntry<bool> EvaLockers, AirlockSuitUp, ToolRacks, FurnacesSold, ShowToolsOnRack, ToolRackKeepsPlaces;
        internal static ConfigEntry<bool> RepairInStorage, SkipDisposables, StrangersBringTheirOwn, KnowThemselves, SeeTraining, GazeOut, GazeWhenIdle;
        internal static ConfigEntry<float> FirstSightBonus;
        internal static ConfigEntry<float> EvaChangeMinutes, RestoreBatteriesBelow, ShoulderLampReach, FurnaceEnergyPerKg;
        internal static ConfigEntry<bool> ShoulderLampsSold, ShoulderLampAuto, HalvorsonWorkLampsSold;
        private static readonly HashSet<string> Reported = new HashSet<string>();
        private float next;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "Idle crew on a work shift pick up a standing duty.");
            Watch = Config.Bind("Duties", "Watch", true, "One idle crew member sits a watch at a powered nav console, and trouble is noticed while they do.");
            Study = Config.Bind("Duties", "Study", true, "Idle crew study at a terminal or from a textbook aboard.");
            SkipRefusedStudy = Config.Bind("Duties", "SkipRefusedStudy", true, "The game's own idle choices often send someone low on meaning or contact to a terminal or textbook, only for the game to refuse them there (\"Wants Meaning\"), and then choose the same again a minute later. With this on, the game's own idle choices leave study out while it would refuse it, for crew of yours on auto-task, so they choose something else. Your own orders to study are untouched. Off: as stock.");
            Exercise = Config.Bind("Duties", "Exercise", true, "Crew take their daily exercise on a free treadmill or FLEX trainer without being told.");
            Ambitions = Config.Bind("Duties", "Ambitions", true, "Everyone has one private ambition: a skill to learn, or to get Fit or Strong. They pursue it in their own time, and on shift once the ship's needs are seen to. Off: nobody has one.");
            Fitness = Config.Bind("Duties", "FitnessTraining", true, "Getting Fit or Strong can be someone's ambition, worked at inside the same daily exercise hours. Off: ambitions are skills only, and exercise is only against atrophy.");
            GLoad = Config.Bind("Duties", "WeightCounts", true, "Weight underfoot counts. Muscles waste in proportion to how far below 1 g the ship is, and not at all at 1 g. Above 1 g the load works wasting off and slowly builds strength (never fitness: that takes a treadmill).");
            GLoadStrength = Config.Bind("Duties", "WeightStrength", 0.1f, new ConfigDescription(
                "Strength training gained per hour for each g above 1. An hour on the strength trainer is worth about 1.",
                new AcceptableValueRange<float>(0f, 1f)));
            GLoadFood = Config.Bind("Duties", "WeightAppetite", 0.5f, new ConfigDescription(
                "Extra hunger for each g above 1 while someone is awake, as a share of normal: 0.5 means half again per extra g. Carrying your own weight costs energy.",
                new AcceptableValueRange<float>(0f, 2f)));
            ExerciseHours = Config.Bind("Duties", "ExerciseHours", 1f, new ConfigDescription(
                "The most exercise anyone takes in a day, in hours, and the length of one session. One hour holds micro-g atrophy level. Doubled, in two sessions, for someone whose atrophy already shows.",
                new AcceptableValueRange<float>(0f, 4f)));
            RestMeals = Config.Bind("LongRest", "Meals", true, "During a long rest (fast-forward), crew eat and drink from the ship's own food and water as they get hungry and thirsty. The stock game has them eat nothing.");
            RestPlan = Config.Bind("LongRest", "Activities", true, "Plan each person's long rest by their roster, in short blocks, one thing at a time: daily exercise while a machine is free, then on work hours maintenance while the ship has damage, then study of what the ship needs. Asleep, nothing. Shown in each hour on the screen and paid out by time spent. Replaces the stock credit for every hour, sleep included, for anyone who was studying or exercising when the rest began.");
            Naps = Config.Bind("LongRest", "Naps", true, "Anyone with no sleep hours on the roster, your own character included, sleeps when tired: straight away in a rest of four hours or more if they have been up twelve hours, and whenever they pass sixteen. They sleep until rested, in a bed if there is one, and do nothing else meanwhile.");
            RestPlaces = Config.Bind("LongRest", "Places", true, "After a long rest, people are where their last activity left them: by a bed if they slept, at the terminal if they studied, at the machine if they exercised. Only ever somewhere pressurised aboard their own ship; after maintenance they stay where they were.");
            UpkeepRate = Config.Bind("LongRest", "UpkeepRate", 50f, new ConfigDescription(
                "Damage one crew member repairs in an hour of maintenance during a long rest. At 50, a badly worn ship (about 1,100 points, floors and walls included) takes around 22 crew-hours in all. The stock game's figure grows with the square of the rest's length.",
                new AcceptableValueRange<float>(1f, 500f)));
            if (Mathf.Approximately(UpkeepRate.Value, 80f) || Mathf.Approximately(UpkeepRate.Value, 30f)) UpkeepRate.Value = 50f;      // earlier test builds
            RestBlock = Config.Bind("LongRest", "BlockMinutes", 30, new ConfigDescription("Length of a block in the long-rest plan: 30 or 15 minutes.", new AcceptableValueList<int>(15, 30)));
            Player = Config.Bind("Duties", "Player", true, "Your own character picks up standing duties too while auto-task is on and they have had nothing to do for a couple of minutes, whatever the roster says. They never slack. In a long rest, a character with no work hours on the roster is planned as working eight hours a day.");
            OutfitsOn = Config.Bind("Outfits", "Enabled", true, "Lockers and clothing can be claimed, and crew change by what is ahead: pressure suit on duty, suit off when off duty, and no changing while suit work is waiting. Suits go back to the locker they came from. Replaces the stock habit of stripping the suit off the moment the air is good.");
            HelmetHoldMinutes = Config.Bind("Outfits", "HelmetHoldMinutes", 1f, new ConfigDescription("Game minutes a helmet stays on after its wearer comes back into breathable air from an airless room or from outside, so someone crossing one pressurised room between two airless ones does not take it off and put it back on. After that it comes off in good air (unless they are walking out again, an emergency is on, or you ordered it on). Kept short. Not for a pressure suit with an O2 bottle fitted: sealed, its vent burns the bottle.",
                new AcceptableValueRange<float>(0f, 10f)));
            SuitSafety = Config.Bind("Suits", "SafetyChecks", true, "Nobody is sealed in a suit that cannot keep them alive, and no O2 bottle is wasted. Before the mod puts a helmet on it checks the suit: air trapped from a breathable room is enough for an air emergency or a short trip into airless space (a crossing, a walk outside or onto a docked wreck, see ShortTripTiles); work in airless space needs an O2 bottle with GoOutMinutes of air in it for that suit (and, for an EVA suit, the battery for as long). While a helmet is on, the air inside it is watched: at the caution levels below it comes off in good air, or they turn back for good air. Off: helmets go on and off as before 0.11.7, unchecked.");
            SuitCautionO2 = Config.Bind("Suits", "CautionO2", 18.5f, new ConfigDescription("Oxygen inside a sealed helmet, in kPa, below which the suit's air counts as running low. The game's oxygen debt starts building under about 18.25 kPa and its first hypoxia comes at about 17; trapped room air falls about 0.4 kPa a minute, so 18.5 leaves some three minutes. Not used for a pressure suit while its bottle feeds it (its vent and feed swing the helmet's oxygen between about 17 and 30 kPa every few seconds).", new AcceptableValueRange<float>(15f, 21f)));
            SuitCautionCO2 = Config.Bind("Suits", "CautionCO2", 0.8f, new ConfigDescription("Carbon dioxide inside a sealed helmet, in kPa, at or above which the suit's air counts as running low, for trapped air (no bottle feeding the suit, or an EVA suit switched off) and for a pressure suit. Trapped air with nothing clearing it gains about 0.45 kPa a minute: 0.8 comes about 1.7 minutes after sealing on room air, and the game's first CO2 poisoning about 3.5 minutes after, so whoever turns back here has as long to get back as they took to get there. A pressure suit fed by its bottle vents its helmet from 0.3. A working EVA suit is judged by EvaCautionCO2 instead.", new AcceptableValueRange<float>(0.3f, 3f)));
            SuitEvaCautionCO2 = Config.Bind("Suits", "EvaCautionCO2", 1.1f, new ConfigDescription("Carbon dioxide inside the helmet of a working EVA suit (switched on, its bottle feeding), in kPa, at or above which it is called out, and only while it is still rising or the wearer's CO2 poisoning is building. While the suit's scrubber works it clears the helmet every second (it holds about 0.01 kPa), so a reading this high means it is not keeping up. At 1.1, with the suit holding oxygen at 20 kPa, the game's CO2 poisoning starts to build; with the scrubber stopped altogether CO2 rises about 0.45 kPa a minute (hard work does not change the game's breathing) and the first, mild poisoning follows about a minute after. A level that holds steady below this does no harm. The game's own poisoning, at any level, is called at once.", new AcceptableValueRange<float>(0.3f, 3f)));
            SuitGoOutMinutes = Config.Bind("Suits", "GoOutMinutes", 60f, new ConfigDescription("Minutes of air, for the suit worn, needed before work in airless space (a job outside, in an airless room or on a wreck, or a long walk out). An EVA suit only breathes from its bottle (about 0.022 mol a minute: a full small bottle is about 19 hours, 25% about 4.6 hours) and its battery runs about 8 hours; a pressure suit vents its helmet every few seconds and gets only about 11 minutes from a full small bottle, so at the default it is never sent to work in airless space. Below it they swap in the emptiest bottle that will do, or do not go.", new AcceptableValueRange<float>(0f, 600f)));
            SuitLowAirMinutes = Config.Bind("Suits", "LowAirMinutes", 10f, new ConfigDescription("Out of good air and not just passing through, a sealed wearer whose bottle (or EVA battery) has this many minutes left for their suit turns back for good air, and suit air low is called out.", new AcceptableValueRange<float>(0f, 120f)));
            SuitShortTripTiles = Config.Bind("Suits", "ShortTripTiles", 30, new ConfigDescription("A short trip, made on trapped air without a bottle: a walk through airless space (an airless room aboard, outside the hull, onto a docked wreck) that is not to start a job there and has at most this many tiles left in airless air. Starting work in airless space, or a longer walk, needs GoOutMinutes.", new AcceptableValueRange<int>(0, 200)));
            SuitBriefCrossingTiles = Config.Bind("Suits", "BriefCrossingTiles", 6, new ConfigDescription("A stretch of bad air this short on the way to a job (a pumped-down airlock or vestibule) needs no suit at all: a few seconds of rough air. In the game, hard vacuum gives gasping and ebullism at once (a little pain, gone soon after) and hypoxia from about 10 seconds; a person walks about 4 tiles a second, 2 in zero g, so 6 tiles and two doors stay well inside that. Someone with a helmet on their suit may still put it on. Longer stretches up to ShortTripTiles need a sealed suit; beyond that, an EVA suit.", new AcceptableValueRange<int>(0, 30)));
            SuitResealMinutes = Config.Bind("Suits", "ResealMinutes", 1f, new ConfigDescription("Game minutes a helmet taken off to air the suit stays off before it may be sealed again on fresh air (in a long emergency, without a bottle).", new AcceptableValueRange<float>(0f, 10f)));
            UniformSheet = Config.Bind("Outfits", "UniformSheet", true, "The PDA's duties screen has a uniform sheet under the duties grid: for each person, what they wear off duty, on duty, on watch, for work outside and in an emergency. AUTO leaves a situation to the outfit rules. Off: no sheet, and choices already made on it are ignored.");
            EvaLockers = Config.Bind("Outfits", "EvaLockersSold", true, "The EVA suit locker is sold wherever the Rack 1x2 is (the Rakow trader and the furnishings kiosks), two at a time. Off: not sold; lockers already aboard keep working. Takes effect when the game starts.");
            EvaChangeMinutes = Config.Bind("Outfits", "EvaChangeMinutes", 2f, new ConfigDescription("Game minutes the outfit rules take to put on or take off an EVA suit that comes from, or goes to, anywhere but the hook of an EVA suit locker. At an EVA locker, as for clothes and pressure suits anywhere, a change takes 20 seconds. 0: 20 seconds everywhere, as before.",
                new AcceptableValueRange<float>(0f, 10f)));
            AirlockSuitUp = Config.Bind("Outfits", "AirlockSuitUp", true, "When the game itself has someone on auto-task put their helmet on to take them through an airlock to a job (\"getting a space suit and helmet before using airlock\"), the job follows with no \"Unable to comply ... cannot open airlock without space helmet\" in the action log: the game wrote that after the helmet was already on, left over from its check before, and gave them the job a moment later anyway. The helmet also stays on from then until they set off (at most 2 game minutes), so they are not found bareheaded at the door again. Off: as stock.");
            ToolRacks = Config.Bind("Furniture", "ToolRacksSold", true, "The tool rack (a steel tool cupboard that takes tools only) is sold wherever the Bulkhead Bin 3x is (the Rakow trader and the furnishings kiosks), two at a time. Off: not sold; racks already aboard keep working. Takes effect when the game starts.");
            FurnacesSold = Config.Bind("Furniture", "GarbageFurnacesSold", true, "The garbage furnace (a shredder and electric furnace for an outer wall: told to Burn, it destroys what is in its hopper for good and vents the gas outside) is sold wherever the Bulkhead Bin 2x is, two at a time. Off: not sold; furnaces already aboard keep working. Takes effect when the game starts.");
            FurnaceEnergyPerKg = Config.Bind("Furniture", "FurnaceEnergyPerKg", 0.1f, new ConfigDescription("Power a garbage furnace takes for each kilogram it burns, in kWh, on top of 0.3 to heat up. It draws 36 kW, so at 0.1 a full stack of gangue (45 kg) takes 4.8 kWh and 8 minutes; a full Ship Battery holds 81 kWh. Boiling rock would really take about 3. Read when a burn is started.", new AcceptableValueRange<float>(0f, 3f)));
            ShowToolsOnRack = Config.Bind("Furniture", "ShowToolsOnRack", true, "The tools on a fitted tool rack's shelf are drawn on the rack, each with its own picture at half the size it lies on the deck, in its place on the shelf and turned as it is turned in the rack's window; the tools on the wall board, seen edge-on from above, are not drawn. Only over a rack picture with an empty shelf: the pictures built in so far have tools painted on, and the tools are drawn once pictures with an empty shelf are installed. Off: nothing drawn. A change takes effect as each rack's shelf next changes.");
            ToolRackKeepsPlaces = Config.Bind("Furniture", "ToolRackKeepsPlaces", true, "When a tool rack is fitted, taken down, or damaged, the tools on its wall board and on its shelf keep their places. Off: as for any container in the game, they are packed again from the top left, and shelf tools may land on the board.");
            Shoes = Config.Bind("Outfits", "Shoes", true, "Shoes follow gravity: on and worn while the ship has weight underfoot (a surface station, or a long burn), off and stowed on the float. Never with a suit.");
            ExerciseAtGear = Config.Bind("Duties", "ExerciseAtMachine", true, "Anyone exercising walks to the machine first. The stock game lets a workout start from up to 2.5 tiles away, even through a wall.");
            RepairInStorage = Config.Bind("Upkeep", "RepairInStorage", true, "Your crew repair and restore things kept in racks, lockers and bins on your own ships, where they are. The stock game only works on things lying loose or fitted, so anything put away stays broken or worn until it is taken out. Never things someone is carrying or wearing (or in a bag they carry), and never stackable things in storage (loose conduit, floor grates, thin walls, cargo webs, disposable batteries), where one job would fix one of the stack. Takes effect when the game starts. Off: as stock.");
            GazeOut = Config.Bind("Sights", "GazeOut", true, "A whole window wall with open space outside it has a Gaze Out action: three minutes at it lifts the mood as much as admiring a planter does, with the same half hour before either works again. The first time someone sees a sight (a world from orbit or up close, the Boneyard, an asteroid field, open space) counts for more, and does not wait for the half hour. Each person remembers what they have seen, and has always seen the world they come from. Off: as stock. Turning it on takes effect when the game starts.");
            GazeWhenIdle = Config.Bind("Sights", "GazeWhenIdle", true, "Crew on auto-task with nothing better to do go to a window by themselves: to see something new, or, last of all, for the view. Never instead of a job, a watch or the exercise they need, nor during a burn or an emergency. Off: only when you tell them to.");
            FirstSightBonus = Config.Bind("Sights", "FirstSightBonus", 3f, new ConfigDescription("How many times as much the first look at a sight does for the mood as an ordinary view.", new AcceptableValueRange<float>(1f, 10f)));
            KnowThemselves = Config.Bind("Crew", "KnowThemselves", true, "Act as one of your crew and look at them, and you see all their own skills, traits and training. In the stock game only the character you began with knows themself; everyone else's own skills are \"???\" to them. What others have not told your character stays hidden from your character. Off: as stock.");
            SeeTraining = Config.Bind("Crew", "SeeTraining", true, "Your own character always sees how your crew's training is coming along. In the stock game each step (5%, 10%, 25% ...) is a secret of its own, forgotten again at the next step. Off: as stock.");
            StrangersBringTheirOwn = Config.Bind("Upkeep", "StrangersBringTheirOwn", true, "People who are not your crew no longer take tools or parts lying about or stowed on your ships for work elsewhere, and your crew are no longer given deliveries of parts for their repairs. In the stock game station staff take what they need from any docked ship. Robbery, shakedowns and trade are as before, and so is anyone working on something aboard your ship. Off: as stock.");
            SkipDisposables = Config.Bind("Upkeep", "SkipDisposableBatteries", true, "Nobody restores wear on disposable batteries, wherever they are. Off: as stock. Takes effect when the game starts.");
            RestoreBatteriesBelow = Config.Bind("Upkeep", "RestoreBatteriesBelow", 0f, new ConfigDescription(
                "Crew on auto-task restore a worn hand-held battery (disposable, Gott, Halvorson, Weber or EVA suit) only when its condition is under this many percent. 0: never. Wear matters: a battery at 40% condition holds 40% of its charge. A broken battery is still repaired, you can still order a restore yourself, and ship batteries are not affected. The stock game restores them from 95%.",
                new AcceptableValueRange<float>(0f, 95f)));
            ShoulderLampsSold = Config.Bind("Lamps", "ShoulderLampsSold", true, "The two shoulder lamps, which clip to any space suit, are sold at the supply kiosks that sell the Phoebus work lamp: two to four of Gott's small one, one or two of Halvorson's bigger one. Off: not sold; lamps you have keep working. Takes effect when the game starts.");
            ShoulderLampAuto = Config.Bind("Lamps", "ShoulderLampAuto", true, "Crew on auto-task, your own character included, switch on the shoulder lamp on their suit as their helmet is sealed, and off as it comes off. Only at those two moments, so a switch you throw in between stands. Never for anyone with auto-task off.");
            ShoulderLampReach = Config.Bind("Lamps", "ShoulderLampReach", 8f, new ConfigDescription("How far a Gott shoulder lamp lights, in tiles; Halvorson's reaches a quarter further (10 at 8). An EVA suit's own headlight reaches 12, a work lamp in the hand 9.", new AcceptableValueRange<float>(4f, 12f)));
            HalvorsonWorkLampsSold = Config.Bind("Lamps", "HalvorsonWorkLampsSold", true, "The Halvorson work lamp, a floodlight that runs on a Halvorson welder's rechargeable battery, is sold beside the Phoebus work lamp with a battery in it. Off: not sold; lamps you have keep working. Takes effect when the game starts.");
            ManualMark = Config.Bind("Crew bar", "ManualMark", true, "Writes MANUAL on the crew bar portrait of anyone whose auto-task is off.");
            RestShowers = Config.Bind("LongRest", "Showers", true, "With the Ship's Water mod and a working shower aboard: during a long rest, crew shower when they get dirty, drawing on the ship's water tanks like any other shower.");
            ShowerReserve = Config.Bind("LongRest", "ShowerReserve", 10f,
                new ConfigDescription("Litres of tank water kept back per crew member for drinking. In a long rest nobody showers if it would take the tanks below this.", new AcceptableValueRange<float>(0f, 500f)));
            ReservesOn = Config.Bind("Reserves", "Enabled", true, "People have a physical and a mental reserve. Hard labour spends the body, fastest in an EVA suit; study and long watches spend the mind. Rest, meals and sleep restore the body; company, TV, a drink and free time restore the mind. Shown as status lines (Worn Out, Spent, Mentally Tired, Frazzled) and used to choose what idle crew do. Frazzled stops all study, the player's orders included (\"Too Frazzled\"), until the mind is back to Mentally Tired. Takes effect when the game starts.");
            LabourHours = Config.Bind("Reserves", "LabourHours", 6f, new ConfigDescription("Hours of hard labour in an EVA suit that empty a fresh physical reserve. A pressure suit lasts half as long again, and shirtsleeves twice as long.", new AcceptableValueRange<float>(1f, 48f)));
            StudyHours = Config.Bind("Reserves", "StudyHours", 8f, new ConfigDescription("Hours of study that empty a fresh mental reserve.", new AcceptableValueRange<float>(1f, 48f)));
            SlackChance = Config.Bind("Duties", "SlackChance", 0.15f, new ConfigDescription(
                "Chance that an idle crew member can't be bothered and does their own thing instead. Rolled each time they run out of work.",
                new AcceptableValueRange<float>(0f, 1f)));
            WatchHours = Config.Bind("Watch", "Hours", 0.25f, new ConfigDescription(
                "Length of one stint on watch, in game hours. They take another if there is still nothing else to do.",
                new AcceptableValueRange<float>(0.05f, 4f)));
            LeakRate = Config.Bind("Watch", "LeakRate", 0.02f, new ConfigDescription(
                "Fraction of the ship's air lost per game minute that the watch calls out as a leak. 0.02 = 2% a minute. Cycling an airlock loses far less.",
                new AcceptableValueRange<float>(0.002f, 0.5f)));
            InterruptsSkip = Config.Bind("Watch", "InterruptsTimeSkip", true, "A fast-forward is worked through an hour at a time. In an hour when someone on your ship would be standing watch (on a work hour by the roster, awake, with a nav console to sit at), trouble the watch would notice stops the skip at the end of that hour and they call it out as in play. With Ad Aspera Per Ostra installed, that includes a device breaking down or shutting down in the heat and a compartment getting dangerously hot or cold; those are call-outs for attention only (no emergency, no emergency dress or helmets), and the same room or device is not called out again in later skips until it has moved 3 K further or come back inside the limits. In an hour nobody is on watch, nothing stops it. Off: skips always run their full length.");
            TeachesPiloting = Config.Bind("Watch", "TeachesPiloting", true, "Standing watch teaches spaceship piloting to anyone who lacks it, your own character included. Time actually spent on watch counts, in play and in a long rest. With a qualified pilot of your company aboard, on duty and awake at the same time, the trainee is under instruction and every hour on watch counts in full. Otherwise they practise on the nav console's simulator and an hour counts for less (see SimulatorRate). When the counted hours reach PilotingHours they gain the skill, as if they had studied it. Off: the watch teaches nothing, and progress so far is kept.");
            PilotingHours = Config.Bind("Watch", "PilotingHours", 120f, new ConfigDescription(
                "Hours on watch under instruction that make a pilot. Without an instructor it takes this many hours divided by SimulatorRate: at the defaults, 120 hours instructed or 480 on the simulator alone, or any mix of the two.",
                new AcceptableValueRange<float>(10f, 2000f)));
            SimulatorRate = Config.Bind("Watch", "SimulatorRate", 0.25f, new ConfigDescription(
                "How much an hour on watch counts with no instructor on duty, as a fraction of an instructed hour. 0.25 means four hours on the simulator are worth one under instruction. 0 means nobody learns without an instructor.",
                new AcceptableValueRange<float>(0f, 1f)));
            WatchSeated = Config.Bind("Watch", "StaySeated", true, "The watchkeeper walks to the nav station, is seated in its chair as the watch starts, and stays in it from one stint to the next, getting up only when the watch ends or something else takes them away. Off: the game's own nav check, which walks them round behind the chair and seats them again at every stint (Hours) and stands them up after each.");
            RestToilet = Config.Bind("LongRest", "Toilet", true, "During a long rest (fast-forward), crew use a toilet aboard when they need to, with the game's own effects on them and on the toilet (so a mod that plumbs toilets, such as Ship's Water, sees the flush). With no working toilet aboard they finish the rest needing one.");
            RestTiredness = Config.Bind("LongRest", "Tiredness", true, "During a long rest the game counts each waking hour's tiredness twice: once in the hour's roster effect and again in the hourly tiredness that keeps running. This takes the second one back, so a waking hour in a rest tires as much as one in play (about 1 point) and a normal roster leaves people rested. Sleep hours are not changed: they already restore what real sleep does. Off: as stock.");
            CaptainPaysMedical = Config.Bind("Crew", "CaptainPaysMedical", true, "When one of your crew uses a medical kiosk's paid treatments (first aid, removing a scar or chronic ailment), the bill is yours: the price comes out of your own character's money, and they see the treatments you can afford. The stock game makes them pay from their own pocket, which they can never fill. Off: as stock.");
            BurnAlarm = Config.Bind("Burn", "Alarm", true, "Before the drive starts, stops or turns on a plotted course, the nav station sounds a burn alarm: a line in the message log and the nav console's warning tone, once per burn. Thrust put on by hand is alarmed as it starts. Off: no alarm, though crew still take their places if SafePlaces is on.");
            BurnAlarmLead = Config.Bind("Burn", "AlarmLeadMinutes", 5f, new ConfigDescription(
                "Game minutes of warning before a planned change of thrust. A course engaged with less than this to go sounds the alarm at once. The burn itself is never delayed.",
                new AcceptableValueRange<float>(0f, 60f)));
            BurnDressLead = Config.Bind("Burn", "DressLeadMinutes", 30f, new ConfigDescription(
                "Game minutes before a planned burn that the uniform sheet's BURN column comes into force, so there is time to change and still get to a seat. It stays in force until the burn ends.",
                new AcceptableValueRange<float>(0f, 240f)));
            BurnOnSkip = Config.Bind("Burn", "ShowOnSkipWindow", true, "The fast-forward window gets a BURN row under the crew, in the same six hour columns: the ship's peak acceleration in each hour from its plotted course, in g, empty while coasting. An hour in which the drive starts, stops or changes by 1 g or more is picked out, with the minute it happens. Hours past the chosen skip are shown faded. Display only: the skip is unchanged.");
            BurnSafePlaces = Config.Bind("Burn", "SafePlaces", true, "When the burn alarm sounds, or thrust comes on without warning, crew who are free to go take the safest place aboard: a strap chair, then any chair, then a bunk if they are tired enough to sleep. They stay seated until the thrust has been steady a little while, and for as long as the g is more than they could work in standing. The watchkeeper sits it out at the nav station. Your own character only moves with auto-task on. Off: nobody moves.");
            School.Bind(Config);
            Routine.Sheet = Config.Bind("Routine", "Sheet", true, "The PDA's duties screen has a routine sheet beside the uniform sheet (switch between them with the selector at its top left): for each person, whether they may be handed the watch (WATCH), whether they train to get Fit or Strong beyond the exercise against wasting everyone does (FITNESS), and what they study (STUDY: AUTO, NONE or a subject). The defaults change nothing. Off: no sheet, and choices made on it are ignored.");
            Routine.TrainingHours = Config.Bind("Routine", "TrainingHours", 1f, new ConfigDescription(
                "Extra exercise a day, in hours, for someone set to FIT or STRONG on the routine sheet, on top of ExerciseHours, spent on the treadmill (FIT) or the strength trainer (STRONG). It stops early when their body reserve runs low. Exercise against wasting is always done whatever the sheet says.",
                new AcceptableValueRange<float>(0f, 4f)));
            School.CarryOver(Config);
            School.ReviseRate();          // after the carry-over, so a Night School 2.5 is caught too
            School.CheckOld();
            new Harmony(Guid).PatchAll();
            CrewSim.OnGameFinishedLoading.AddListener(Strangers.Loaded);
            Log.LogInfo("Able Spacer " + Version + " loaded.");
        }

        private void Update()
        {
            SchoolTerminals.Tick();
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            try { ToolShelf.Tidy(); }
            catch (Exception e) { Once("Tidying a tool rack failed", e); }
            try { Strangers.Tick(); }
            catch (Exception e) { Once("Striking off deliveries to other people's storage failed", e); }
            if (!Enabled.Value || !Duties.Made) return;
            try { Duties.Assign(); }
            catch (Exception e) { Once("Handing out duties failed", e); }
            try { Watchkeeping.Check(); }
            catch (Exception e) { Once("Keeping watch failed", e); }
            try { Burns.Tick(); }
            catch (Exception e) { Once("Watching for burns failed", e); }
            try { Piloting.Sweep(); }
            catch (Exception e) { Once("Counting watch hours toward piloting failed", e); }
            try { Outfits.Sweep(); }
            catch (Exception e) { Once("Changing outfits failed", e); }
            try { Weight.Sweep(); }
            catch (Exception e) { Once("Counting weight underfoot failed", e); }
            try { Reserves.Sweep(); }
            catch (Exception e) { Once("Tracking reserves failed", e); }
            try { Reading.Sweep(); }
            catch (Exception e) { Once("Reading on watch failed", e); }
            try { LongRest.AfterRest(); }
            catch (Exception e) { Once("Placing crew after the long rest failed", e); }
            try { LongRest.CareLeftOver(); }
            catch (Exception e) { Once("Long-rest care afterwards failed", e); }
            try { Watchkeeping.CallOutAfterSkip(); }
            catch (Exception e) { Once("Calling out after the long rest failed", e); }
        }

        internal static void Once(string what, Exception e)
        {
            if (Reported.Add(what)) Log.LogError(what + ": " + e);
        }
    }

    internal static class Duties
    {
        internal const string WatchIa = "BWStandWatch";
        internal static bool Made;
        internal static readonly Dictionary<CondOwner, float> Idle = new Dictionary<CondOwner, float>();
        internal static readonly Dictionary<Ship, CondOwner> Watchers = new Dictionary<Ship, CondOwner>();
        private static readonly System.Random Dice = new System.Random();
        private static CondTrigger navs, materials, unused;

        internal static readonly string[] Subjects =
        {
            "Admin", "EngConstruction", "EngCivil", "EngCombat", "EngElectronic", "EngExcavation",
            "EngMechanical", "EngRobotics", "EngSoftware", "EngSpaceship", "Hacking",
        };

        private static T Copy<T>(T of) where T : class
        {
            return (T)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(of, null);
        }

        /// <summary>The watch itself: the stock nav check, sat for a whole stint.</summary>
        internal static void Make()
        {
            if (Made || DataHandler.dictInteractions == null) return;
            try
            {
                JsonInteraction check;
                if (!DataHandler.dictInteractions.TryGetValue("ACTNavStationCheck", out check) || check == null) return;
                JsonInteraction watch = Copy(check);
                watch.strName = WatchIa;
                watch.strTitle = "Stand Watch";
                watch.strDesc = "[us] [keeps] watch at [them].";
                watch.CTTestThem = "TIsNavStationNotOff";
                watch.LootCTsThem = null;
                watch.fDuration = Plugin.WatchHours.Value;
                if (Plugin.WatchSeated.Value)
                {
                    // The stock nav check is a one-minute action: walk to the spot behind the chair, sit there (on the
                    // console's edge) until its minute is up, be placed in the chair as it completes, and "DoneUsing"
                    // puts them back behind it. Stretched to a stint, Seat moved them into the chair on arrival, and the
                    // game, finding them away from that spot when the stint's time came, walked them back to it, every
                    // stint, so the stint never ran out. Now: they stand at the console (as the game's own nav console
                    // use does) until seated, the stint is then settled in the chair (see Settle), it ends with them
                    // still in it and the next follows on (StintDone); the mod stands them up when the watch ends (EndPost).
                    watch.strAnim = "Use";
                    watch.aInverse = null;
                    // Stints now run their course, so the stock check's end-of-check rewards (meaning, achievement,
                    // a story to tell) would land every stint. They never did before (no stint ever finished), so
                    // they are left out rather than changing how the watch feels.
                    watch.LootCTsUs = null;
                    watch.aLootItms = null;
                }
                DataHandler.dictInteractions[WatchIa] = watch;
                Words.Parse(watch, watch.strDesc);
                // The stock workout starts from anywhere within 2.5 tiles of the machine, walls or not, so
                // people exercise in the next room. They walk to the machine first.
                // A stock workout only ends when they are too tired or too hot to go on. These end one because
                // the day's hour is done: the same tidy-up (machine to standby, no longer exercising), said kindly.
                foreach (string kind in new[] { "Treadmill", "StrengthTrainer" })
                {
                    JsonInteraction tired;
                    if (!DataHandler.dictInteractions.TryGetValue("ACTDenyExercise" + kind + "Tired", out tired) || tired == null) continue;
                    JsonInteraction done = Copy(tired);
                    done.strName = "ASExerciseDone" + kind;
                    done.strTitle = "Workout Done";
                    done.strDesc = "[us] [finishes] a workout. [them] goes on standby.";
                    done.strBubble = null;
                    done.strCancelInteraction = null;
                    DataHandler.dictInteractions[done.strName] = done;
                    Words.Parse(done, done.strDesc);
                }
                foreach (string start in new[] { "ACTExcerciseSimple", "ACTExcerciseSimpleAIReserveSuccess" })
                {
                    JsonInteraction ia;
                    if (Plugin.ExerciseAtGear.Value && DataHandler.dictInteractions.TryGetValue(start, out ia) && ia != null) ia.fTargetPointRange = 0f;
                }
                Made = true;
                Plugin.Log.LogInfo("Defined the watch.");
            }
            catch (Exception e) { Plugin.Once("Defining the watch failed", e); }
        }

        internal static bool Ours(CondOwner co)
        {
            CondOwner player = CrewSim.coPlayer;
            if (co == null || player == null || co == player || co.HasCond("IsPlayer") || !co.HasCond("IsHuman")) return false;
            if (co.ship == null || co.ship.strRegID == null || !player.OwnsShip(co.ship.strRegID)) return false;
            return co.Company != null && co.Company == player.Company;
        }

        private static bool Busy(CondOwner co)
        {
            return co.aQueue != null && co.aQueue.Count > 0;
        }

        /// <summary>A moment after the stock game finds them nothing to do (it may still find them upkeep), give them a duty.</summary>
        private static double playerIdleSince = -1.0;

        // The game says "there is work for them" whenever a job exists in a duty they hold, whether or not
        // they can actually get to it or do it. Someone left standing on that account for ten game minutes
        // is given a duty anyway: the job, if it ever becomes doable, still takes them off it.
        private const double StuckAfter = 600.0;
        private static readonly Dictionary<CondOwner, double> Waiting = new Dictionary<CondOwner, double>();

        /// <summary>True while work the game claims is waiting should still hold them back from a duty.</summary>
        private static bool HeldForWork(CondOwner co)
        {
            if (!WorkWaiting(co)) { Waiting.Remove(co); return false; }
            double epoch = StarSystem.fEpoch, since;
            if (!Waiting.TryGetValue(co, out since) || epoch < since) { if (Waiting.Count > 200) Waiting.Clear(); Waiting[co] = epoch; return true; }
            if (epoch - since < StuckAfter) return true;
            Waiting.Remove(co);
            Plugin.Log.LogInfo(co.strNameFriendly + " has had work listed for ten minutes that nobody could start; given a duty meanwhile.");
            return false;
        }

        /// <summary>Your own character on auto-task: after two game minutes with nothing queued, a duty. No roster needed.</summary>
        private static void PlayerTick()
        {
            CondOwner p = CrewSim.coPlayer;
            bool free = Plugin.Player.Value && p != null && !p.bDestroyed && p.bAlive && !p.HasCond("IsAIManual") && !p.HasCond("IsInCombat")
                && !Busy(p) && !LongRest.Active() && p.ship != null && p.ship.strRegID != null && p.OwnsShip(p.ship.strRegID);
            if (!free) { playerIdleSince = -1.0; if (p != null && Busy(p)) Waiting.Remove(p); return; }
            double epoch = StarSystem.fEpoch;
            if (playerIdleSince < 0.0 || epoch < playerIdleSince) { playerIdleSince = epoch; return; }
            if (epoch - playerIdleSince < 120.0) return;
            playerIdleSince = -1.0;
            if (HeldForWork(p)) return;
            Pick(p);
        }

        internal static void Assign()
        {
            try { PlayerTick(); }
            catch (Exception e) { Plugin.Once("Finding the player something to do failed", e); }
            try { Seat(); }
            catch (Exception e) { Plugin.Once("Keeping the watch seat failed", e); }
            try { Track(); }
            catch (Exception e) { Plugin.Once("Following handed-out activities failed", e); }
            try { Relieve(); }
            catch (Exception e) { Plugin.Once("Relieving someone for work failed", e); }
            try { Leisure(); }
            catch (Exception e) { Plugin.Once("Finding someone their own pursuit failed", e); }
            float now = Time.unscaledTime;
            foreach (CondOwner co in new List<CondOwner>(Idle.Keys))
            {
                if (now - Idle[co] < 1.5f) continue;
                Idle.Remove(co);
                if (co != null && Busy(co)) Waiting.Remove(co);      // they found something real: the clock starts again next time
                if (co == null || co.bDestroyed || !Ours(co) || Busy(co) || !co.HasCond("IsShiftWork")) continue;
                if (co.HasCond("IsAIManual")) continue;                              // auto-task is off: they are yours to direct
                if (HeldForWork(co)) continue;                                       // there is a job for them: the game is only between picks
                if (Dice.NextDouble() < Plugin.SlackChance.Value) continue;          // not today
                Pick(co);
            }
        }

        /// <summary>
        /// On shift with nothing to do, the ship comes first: exercise if their muscles are wasting, a watch,
        /// then whatever the captain has told them to work at, then a skill nobody aboard has. Their own
        /// ambition fills what is left, and now and then jumps the queue.
        /// </summary>
        private static void Pick(CondOwner co)
        {
            // A burn is coming or under way: only the watch is handed out; everyone else is seen to by the burn rules.
            if (Burns.Holds(co)) return;
            if (Burns.Moving(co.ship))
            {
                CondOwner was;
                if (Plugin.Watch.Value && Watchers.TryGetValue(co.ship, out was) && was == co) TryWatch(co);
                return;
            }
            // The routine sheet's three settings each change one step and leave the order alone: WATCH NO skips the
            // watch (in TryWatch), FIT or STRONG adds training on its machine, STUDY sets or stops the study.
            string want = Ambition.Get(co), told = Ambition.Directive(co);
            string track = Routine.TrackMachine(co);
            string machine = track ?? Ambition.Machine(told) ?? Ambition.Machine(want);
            bool can = Plugin.Exercise.Value && Reserves.CanExercise(co) && Exercised.Allowed(co);
            if (can && Exercised.Needed(co, false) && TryExercise(co, machine, false)) return;
            if (Plugin.Watch.Value && Reserves.CanWatch(co) && TryWatch(co)) return;
            // The uniform sheet asks for something else on duty: they change before anything else is handed them.
            if (Outfits.ChangeFirst(co)) return;
            if (Sights.Go(co, true)) return;                     // a few minutes, once: something they have never seen
            if (told != null && Pursue(co, told)) return;
            if (track != null && TrainTrack(co, track)) return;
            bool train = Ambition.Machine(want) != null;
            if (train && Dice.NextDouble() < 0.25 && Pursue(co, want)) return;
            if (StudyNow(co, want)) return;
            if (train && Pursue(co, want)) return;
            Sights.Go(co, false);
        }

        /// <summary>Work at one thing, a skill or a kind of training, if they are up to it and the ship has the means.</summary>
        private static bool Pursue(CondOwner co, string want)
        {
            if (want == null) return false;
            string machine = Ambition.Machine(want);
            if (machine != null)
                return Plugin.Exercise.Value && Reserves.CanExercise(co) && Exercised.Allowed(co) && Exercised.Training(co, machine) && TryExercise(co, machine, true);
            if (!Plugin.Study.Value || !Reserves.CanStudy(co) || Routine.NoStudy(co)) return false;
            if (Targeted(co)) return true;           // the routine sheet's STUDY subject before any other
            queued = false;
            TryStudy(co, Ambition.Skill(want), true, true);
            return queued;
        }

        /// <summary>Their STUDY subject from the routine sheet, if they have one and it can be studied now; logs once an hour if it cannot.</summary>
        private static bool Targeted(CondOwner co)
        {
            string target = Routine.Target(co);
            if (target == null) return false;
            queued = false;
            TryStudy(co, target, true, true);
            string label = "STUDY " + Routine.Label(Routine.StudyCol, target);
            if (queued) { Routine.Note(co, "study|" + target, label + ": given study of it"); return true; }
            Routine.Unable(co, "study|" + target, label + " not possible now (no free terminal or book for it aboard, or study backed off): the mod's own choice this time");
            return false;
        }

        /// <summary>Study as the mod hands it on shift: none on STUDY NONE, their STUDY subject first, else the mod's own choice.</summary>
        private static bool StudyNow(CondOwner co, string want)
        {
            if (!Plugin.Study.Value || !Reserves.CanStudy(co)) return false;
            if (Routine.NoStudy(co)) { Routine.Note(co, "nostudy", "STUDY NONE: not given study"); return false; }
            if (Targeted(co)) return true;
            queued = false;
            TryStudy(co, Ambition.Skill(want), false, false);
            return queued;
        }

        /// <summary>Training toward FIT or STRONG on its own machine, inside the day's allowance and the body reserve.</summary>
        private static bool TrainTrack(CondOwner co, string machine)
        {
            if (machine == null || !Plugin.Exercise.Value || !Reserves.CanExercise(co) || !Exercised.Allowed(co) || !Exercised.Training(co, machine)) return false;
            if (!TryExercise(co, machine, true)) return false;
            Routine.Note(co, "train|" + machine, "FITNESS " + Routine.Label(Routine.FitnessCol, Routine.Track(co)) + ": given training on the " + (machine == "Treadmill" ? "treadmill" : "strength trainer"));
            return true;
        }

        /// <summary>
        /// Off shift and at a loose end. The time is theirs: their own ambition, or what the captain asked for,
        /// depending on what they make of the captain and the kind of person they are. Nothing else is asked of them.
        /// </summary>
        private static void OwnTime(CondOwner co)
        {
            string want = Ambition.Get(co), told = Ambition.Directive(co);
            if (Burns.Holds(co) || Burns.Moving(co.ship)) return;    // a burn: their place is a seat
            if (Outfits.ChangeFirst(co)) return;                 // the uniform sheet asks for a change first
            if (!Routine.Fresh(co))
            {
                // Their own time, with the routine sheet: training toward FIT or STRONG, then their STUDY subject,
                // then their own pursuits as always (which respect STUDY). Never the watch.
                string track = Routine.TrackMachine(co);
                ownTime = true;
                try
                {
                    if (track != null && TrainTrack(co, track)) return;
                    if (Plugin.Study.Value && Reserves.CanStudy(co) && Targeted(co)) return;
                }
                finally { ownTime = false; }
            }
            if (want == null && told == null) return;
            double heed = Ambition.Heed(co);
            bool orders = told != null && Dice.NextDouble() < heed;
            ownTime = true;
            try
            {
                if (Pursue(co, orders ? told : want)) return;
                if (orders || heed > 0.0) Pursue(co, orders ? want : told);
            }
            finally { ownTime = false; }
        }

        internal static readonly Dictionary<CondOwner, float> Loose = new Dictionary<CondOwner, float>();     // off shift, wandering -> since
        private static readonly Dictionary<CondOwner, double> Asked = new Dictionary<CondOwner, double>();     // last looked at their ambition, game time

        private static void Leisure()
        {
            if (Loose.Count == 0) return;
            float now = Time.unscaledTime;
            foreach (CondOwner co in new List<CondOwner>(Loose.Keys))
            {
                if (now - Loose[co] < 1.5f) continue;
                Loose.Remove(co);
                if (co == null || co.bDestroyed || !Ours(co) || co.HasCond("IsShiftWork") || co.HasCond("IsAIManual") || co.HasCond("IsInCombat")) continue;
                if (LongRest.Active() || AtLeisure(co)) continue;
                double last;
                if (Asked.TryGetValue(co, out last) && StarSystem.fEpoch - last < 900.0 && StarSystem.fEpoch >= last) continue;     // not every stroll
                Asked[co] = StarSystem.fEpoch;
                if (Sights.Go(co, true)) continue;
                OwnTime(co);
                if (!AtLeisure(co) && (!Busy(co) || OnlyWandering(co))) Sights.Go(co, false);
            }
        }

        internal static bool Queue(CondOwner co, CondOwner target, string name)
        {
            string cat = Category(name);
            if (cat != null && BackedOff(co, cat)) return false;
            if (cat != null && Avoided(co, cat, target)) return false;
            // The game's own refusal to study when meaning is low ("Wants Meaning"): known before they walk over.
            if (cat == Study && WantsMeaning(co)) { Fail(co, cat, name, "wants meaning (the game's own refusal to study)", false, null); return false; }
            Interaction ia = DataHandler.GetInteraction(name, null, false);
            if (ia == null) return false;
            ia.objUs = co;
            ia.objThem = target;
            // Already in the seat from the stint before: the next one starts from there, with no walk round to the back of it.
            bool settled = name == WatchIa && Plugin.WatchSeated.Value && SeatedAt(co, target);
            if (name == WatchIa && !Plugin.WatchSeated.Value && Seated(co, target)) ia.fTargetPointRange = Math.Max(ia.fTargetPointRange, 2f);
            if (!ia.Triggered(co, target, false, false, true, false, null)) return false;
            if (settled) Settle(ia);
            if (!co.QueueInteraction(target, ia, false, false)) return false;
            queued = true;
            if (!ownTime) Given[co] = Time.unscaledTime;       // off shift there is no work to be relieved for
            if (cat != null) Handed[co] = new Hand { Cat = cat, Name = name, Target = target, At = StarSystem.fEpoch };
            return true;
        }

        // ---- what the mod hands out, by category, and how long it is left alone ----
        //
        // Categories of idle-time activity this mod hands out, every one in exactly one:
        //   Study    - ACTStudySkill<subject> (any subject, at any terminal or textbook), and the game's study stages after it
        //   Exercise - ACTExcercise... on any treadmill or FLEX trainer (need, training, or an order taken as standing)
        //   Watch    - BWStandWatch at a nav station
        //   View     - BWGazeOut at a window with open space outside
        // Other leisure (television, wandering, admiring things) is the game's own, never handed out by this mod.
        //
        // One decision per person per second, in this order; nothing lower ever undoes what is above it:
        //   1. your direct orders (a "Change:" order, auto-task off: left alone)
        //   2. a burn alarm sending them to a seat (once per alarm)
        //   3. an emergency called out by the watch (dress for it)
        //   4. real work they can actually reach (the job list, less anything on a wreck not docked, or outside under thrust)
        //   5. a change of dress you have just asked for on the uniform sheet (once per click)
        //   6. what they are already doing, if this mod handed it to them: left alone until it ends by itself
        //   7. for anyone idle: exercise against wasting, the watch, a change of dress the sheet asks for, a sight
        //      they have never seen, your standing order, their ambition, study, the view; skipping any category backed off for them; if all are, the game's own idle.
        //      The routine sheet changes single steps, never the order: WATCH NO skips the watch, FIT or STRONG adds
        //      training after your standing order, STUDY NONE drops study, a STUDY subject is studied first.
        internal const string Study = "Study", Exercise = "Exercise", Watch = "Watch", View = "View";
        private const double QuickEnd = 90.0;                   // game seconds: ended sooner than this by itself, it failed

        private class Hand { public string Cat, Name, Why; public CondOwner Target; public double At; public float Missing = -1f; public bool Ours, Object; }
        private class Back { public double Until, Set; public int Strikes; public string Why, Shape; }

        private static readonly Dictionary<CondOwner, Hand> Handed = new Dictionary<CondOwner, Hand>();
        private static readonly Dictionary<string, Back> Backs = new Dictionary<string, Back>();          // "person|category"
        private static readonly Dictionary<string, KeyValuePair<string, double>> Avoid = new Dictionary<string, KeyValuePair<string, double>>();   // "person|category" -> the object that failed, when
        private static readonly Dictionary<CondOwner, double> Slept = new Dictionary<CondOwner, double>();
        private static readonly Dictionary<string, double> Said = new Dictionary<string, double>();

        internal static string Category(string name)
        {
            if (name == null) return null;
            if (name == WatchIa) return Watch;
            if (name == Sights.GazeIa) return View;
            if (name.StartsWith("ACTExcercise", StringComparison.Ordinal)) return Exercise;
            if (name.StartsWith("ACTStudySkill", StringComparison.Ordinal)) return Study;
            return null;
        }

        /// <summary>Why the game would refuse them study right now, with its own refusals for meaning and contact; null if it would not.</summary>
        internal static string StudyRefusal(CondOwner co)
        {
            if (WantsMeaning(co)) return "wants meaning";
            JsonInteraction deny;
            if (DataHandler.dictInteractions == null || !DataHandler.dictInteractions.TryGetValue("ACTStudySkillDenyContact", out deny) || deny == null || string.IsNullOrEmpty(deny.CTTestUs)) return null;
            CondTrigger ct = DataHandler.GetCondTrigger(deny.CTTestUs);
            return ct != null && ct.Triggered(co, null, false) ? "wants contact" : null;
        }

        private static bool WantsMeaning(CondOwner co)
        {
            JsonInteraction deny;
            CondTrigger ct;
            if (DataHandler.dictInteractions == null || !DataHandler.dictInteractions.TryGetValue("ACTStudySkillDenyMeaning", out deny) || deny == null || string.IsNullOrEmpty(deny.CTTestUs)) return false;
            ct = DataHandler.GetCondTrigger(deny.CTTestUs);
            return ct != null && ct.Triggered(co, null, false);
        }

        /// <summary>What their circumstances are: a change (shift, burn) ends a back-off early.</summary>
        private static string Shape(CondOwner co)
        {
            return (co.HasCond("IsShiftWork") ? "S" : "s") + (Burns.Dressing(co.ship) ? "B" : "b");
        }

        private static bool BackedOff(CondOwner co, string cat)
        {
            Back b;
            string key = co.strID + "|" + cat;
            if (!Backs.TryGetValue(key, out b)) return false;
            double now = StarSystem.fEpoch, slept;
            bool changed = b.Shape != Shape(co) || (Slept.TryGetValue(co, out slept) && slept > b.Set) || now < b.Set;
            if (changed) { Backs.Remove(key); return false; }       // a new shift, a sleep, a burn begun or ended: a fresh start
            return now < b.Until;
        }

        private static bool Avoided(CondOwner co, string cat, CondOwner target)
        {
            KeyValuePair<string, double> a;
            if (target == null || !Avoid.TryGetValue(co.strID + "|" + cat, out a)) return false;
            if (StarSystem.fEpoch - a.Value > 1800.0 || StarSystem.fEpoch < a.Value) { Avoid.Remove(co.strID + "|" + cat); return false; }
            return a.Key == target.strID;
        }

        /// <summary>
        /// It failed. About the thing (in use, broken, unpowered, could not get to it): that one is avoided and
        /// another of the kind may be tried, once. About the person, or unknown: the whole category is off for
        /// them for 10 game minutes, then 30, then an hour if it keeps failing.
        /// </summary>
        private static void Fail(CondOwner co, string cat, string name, string why, bool aboutObject, CondOwner target)
        {
            string key = co.strID + "|" + cat;
            if (aboutObject && target != null && !Avoid.ContainsKey(key))
            {
                Avoid[key] = new KeyValuePair<string, double>(target.strID, StarSystem.fEpoch);
                Plugin.Log.LogInfo("Duties: " + co.strName + " " + cat + " (" + name + " at " + target.strName + ") failed: " + why + "; another one may be tried");
                return;
            }
            Back b;
            if (!Backs.TryGetValue(key, out b)) Backs[key] = b = new Back();
            b.Strikes++;
            double minutes = b.Strikes <= 1 ? 10.0 : b.Strikes == 2 ? 30.0 : 60.0;
            b.Set = StarSystem.fEpoch; b.Until = b.Set + minutes * 60.0; b.Why = why; b.Shape = Shape(co);
            Avoid.Remove(key);
            Plugin.Log.LogInfo("Duties: " + co.strName + " " + cat + " (" + name + ") failed: " + why + "; no " + cat + " offered for " + minutes.ToString("0") + " game minutes");
        }

        /// <summary>This mod itself stops something it handed out (work, a burn, an emergency, a change you asked for). Logged.</summary>
        internal static void EndedByMod(CondOwner co, string reason)
        {
            Hand h;
            if (co == null || !Handed.TryGetValue(co, out h) || h == null) return;
            h.Ours = true;
            string key = co.strID + "|" + reason;
            double at;
            if (Said.TryGetValue(key, out at) && StarSystem.fEpoch - at < 600.0 && StarSystem.fEpoch >= at) return;
            if (Said.Count > 300) Said.Clear();
            Said[key] = StarSystem.fEpoch;
            Plugin.Log.LogInfo("Duties: " + co.strName + " stops " + h.Cat + " (" + h.Name + ") after " + (StarSystem.fEpoch - h.At).ToString("0") + " s: " + reason);
        }

        /// <summary>The game said why (one of its "Deny" replies): kept for the log, and to judge whose fault it was.</summary>
        internal static void Refused(CondOwner co, Interaction ia)
        {
            Hand h;
            if (co == null || ia == null || ia.strName == null || !Handed.TryGetValue(co, out h)) return;
            string n = ia.strName;
            if (n.IndexOf("Deny", StringComparison.Ordinal) < 0 && n.IndexOf("Fail", StringComparison.Ordinal) < 0) return;
            h.Why = (ia.strTitle ?? n) + " (" + n + ")";
            h.Object = n.IndexOf("InUse", StringComparison.Ordinal) >= 0 || n.IndexOf("Damaged", StringComparison.Ordinal) >= 0
                || n.IndexOf("Power", StringComparison.Ordinal) >= 0 || n.IndexOf("Broken", StringComparison.Ordinal) >= 0;
        }

        internal static void Noted(CondOwner co, string why)
        {
            Hand h;
            if (co != null && Handed.TryGetValue(co, out h) && h.Why == null) h.Why = why;
        }

        /// <summary>Every second: has what we handed out ended, and did it run its course?</summary>
        private static void Track()
        {
            double now = StarSystem.fEpoch;
            foreach (string key in new List<string>(Backs.Keys))
            {
                CondOwner who;
                int bar = key.IndexOf('|');
                if (bar > 0 && DataHandler.mapCOs != null && DataHandler.mapCOs.TryGetValue(key.Substring(0, bar), out who) && who != null
                    && (who.HasCond("Sleeping") || who.HasCond("SleepingComfortable"))) Slept[who] = now;
            }
            foreach (CondOwner co in new List<CondOwner>(Handed.Keys))
            {
                Hand h = Handed[co];
                if (co == null || co.bDestroyed || h == null) { Handed.Remove(co); continue; }
                if (co.HasCond("Sleeping") || co.HasCond("SleepingComfortable")) Slept[co] = now;
                bool still = false;
                if (co.aQueue != null) foreach (Interaction q in co.aQueue) if (q != null && Category(q.strName) == h.Cat) { still = true; break; }
                if (still) { h.Missing = -1f; continue; }
                if (h.Missing < 0f) { h.Missing = Time.unscaledTime; continue; }
                if (Time.unscaledTime - h.Missing < 2f) continue;      // a moment between one stage and the next
                Handed.Remove(co);
                double ran = now - h.At;
                if (h.Ours || ran < 0.0) continue;
                string key = co.strID + "|" + h.Cat;
                if (ran >= QuickEnd) { Backs.Remove(key); Avoid.Remove(key); continue; }      // ran its course: a success
                bool far = h.Target != null && h.Target.tf != null && co.tf != null && Vector2.Distance(co.tf.position, h.Target.tf.position) > 3f && h.Why == null;
                string why = h.Why ?? (far ? "never got there" : "ended after " + ran.ToString("0") + " s, the game gave no reason");
                Fail(co, h.Cat, h.Name, why, h.Object || far, h.Target);
            }
        }

        private static bool ownTime, queued;
        private static readonly Dictionary<CondOwner, float> Given = new Dictionary<CondOwner, float>();   // on a duty we handed out -> last looked
        internal static readonly MethodInfo HandleCancels = AccessTools.Method(typeof(CondOwner), "AIHandleCancels");

        /// <summary>Real work they could take, by the game's own reckoning, or a job it is already picking for them.</summary>
        internal static bool WorkWaiting(CondOwner co)
        {
            WorkManager work = CrewSim.objInstance != null ? CrewSim.objInstance.workManager : null;
            if (work == null) return false;
            if (work.HasPendingWorkClaim(co)) return true;
            // Work in their duties that they could actually get to: not on a wreck that is not docked, not outside under thrust.
            return work.HasPotentialWork(co) && Outfits.ReachableWork(co);
        }

        /// <summary>Doing, or about to do, one of the duties this mod hands out.</summary>
        internal static bool AtLeisure(CondOwner co)
        {
            if (OurDuty(co.GetInteractionCurrent())) return true;
            if (co.aQueue != null) foreach (Interaction q in co.aQueue) if (OurDuty(q)) return true;
            return false;
        }

        /// <summary>
        /// Busy only with duties this mod handed out (study, a workout, and the watch if asked), nothing else:
        /// those give way to a change of dress.
        /// </summary>
        internal static bool OnlyOurs(CondOwner co, bool watchToo)
        {
            if (co.aQueue == null || co.aQueue.Count == 0) return false;
            foreach (Interaction q in co.aQueue)
            {
                if (q == null) continue;
                if (!OurDuty(q) || (!watchToo && q.strName == WatchIa)) return false;
            }
            return true;
        }

        /// <summary>Doing nothing but wander about: as good as idle.</summary>
        internal static bool OnlyWandering(CondOwner co)
        {
            if (co.aQueue == null || co.aQueue.Count == 0) return false;
            foreach (Interaction q in co.aQueue) if (q != null && q.strName != "Wander") return false;
            return true;
        }

        private static bool OurDuty(Interaction ia)
        {
            if (ia == null || ia.strName == null) return false;
            string n = ia.strName;
            return n == WatchIa || n == Sights.GazeIa || n.StartsWith("ACTExcercise", StringComparison.Ordinal) || n.StartsWith("ACTStudySkill", StringComparison.Ordinal);
        }

        /// <summary>
        /// Duties fill idle time; they never hold anyone back from a job. Every few seconds, anyone on a duty
        /// we handed out is checked: if work has turned up that they could take, the duty is dropped.
        /// </summary>
        private static void Relieve()
        {
            if (Given.Count == 0) return;
            float now = Time.unscaledTime;
            foreach (CondOwner co in new List<CondOwner>(Given.Keys))
            {
                if (co == null || co.bDestroyed || co.aQueue == null) { Given.Remove(co); continue; }
                bool ours = false;
                foreach (Interaction q in co.aQueue) if (OurDuty(q)) { ours = true; break; }
                if (!ours) { if (now - Given[co] > 5f) Given.Remove(co); continue; }      // a moment's grace: the walk there comes first
                if (now - Given[co] < 3f) continue;
                Given[co] = now;
                if (co.HasCond("IsAIManual") || !WorkWaiting(co)) continue;
                EndedByMod(co, "real work they can reach is waiting");
                foreach (Interaction q in co.aQueue) if (q != null) q.bCancel = true;
                if (HandleCancels != null) HandleCancels.Invoke(co, null);
                Given.Remove(co);
            }
        }

        internal static bool OnWatch(CondOwner co)
        {
            if (co == null || co.bDestroyed) return false;
            Interaction now = co.GetInteractionCurrent();
            if (now != null && now.strName == WatchIa) return true;
            if (co.aQueue != null) foreach (Interaction q in co.aQueue) if (q != null && q.strName == WatchIa) return true;
            return false;
        }

        private static readonly Dictionary<CondOwner, CondOwner> Posts = new Dictionary<CondOwner, CondOwner>();   // watchkeeper -> nav station
        private static readonly HashSet<CondOwner> Sat = new HashSet<CondOwner>();
        private static readonly Dictionary<CondOwner, double> Rose = new Dictionary<CondOwner, double>();   // seated with no stint running -> since when
        private const double SeatWait = 45.0;       // game seconds a watchkeeper keeps the seat waiting for the next stint

        /// <summary>True while this person is sitting at this nav station from a stint just ended.</summary>
        private static bool Seated(CondOwner co, CondOwner nav)
        {
            CondOwner post;
            return Sat.Contains(co) && Posts.TryGetValue(co, out post) && post == nav;
        }

        private static float nextAdopt;

        /// <summary>
        /// Someone of ours on a stint the mod does not know of (a game just loaded: the list of posts is not saved)
        /// keeps that post from now on, so they are seated and stay seated as if the mod had handed it out. Every
        /// few seconds; nothing is handed to anyone here.
        /// </summary>
        private static void Adopt()
        {
            if (!Plugin.WatchSeated.Value || Time.unscaledTime < nextAdopt) return;
            nextAdopt = Time.unscaledTime + 5f;
            CondOwner player = CrewSim.coPlayer;
            List<Ship> ships = CrewSim.GetAllLoadedShips();
            if (player == null || ships == null) return;
            foreach (Ship ship in ships)
            {
                if (ship == null || ship.bDestroyed) continue;
                foreach (CondOwner co in ship.GetPeople(false))
                {
                    if (co == null || co.bDestroyed || Posts.ContainsKey(co) || (co != player && !Ours(co))) continue;
                    Interaction now = co.GetInteractionCurrent();
                    if (now == null || now.strName != WatchIa || now.objThem == null || now.objThem.ship != co.ship) continue;
                    CondOwner other;
                    if (Watchers.TryGetValue(ship, out other) && other != null && other != co && Keeping(other)) continue;
                    Posts[co] = now.objThem;
                    Watchers[ship] = co;
                    Plugin.Log.LogInfo("Watch: " + co.strName + " is on watch at " + now.objThem.strName + " (taken up again after a load).");
                }
            }
        }

        /// <summary>In the chair of the nav station where they keep the watch, on a stint or between two.</summary>
        internal static bool KeepsSeat(CondOwner co)
        {
            CondOwner nav;
            return co != null && Posts.TryGetValue(co, out nav) && SeatedAt(co, nav);
        }

        /// <summary>In the chair of the nav station they keep the post at, right now.</summary>
        private static bool SeatedAt(CondOwner co, CondOwner nav)
        {
            CondOwner post;
            return co != null && co.tf != null && nav != null && nav.tf != null && Posts.TryGetValue(co, out post) && post == nav
                && Vector2.Distance(co.tf.position, nav.GetPos("sit", false)) < 0.4f;
        }

        /// <summary>
        /// A stint with them in the chair: nowhere to walk to and the sitting pose. Being placed in the chair (by
        /// the game or by Seat) makes the game forget where they were walking to, so the next step of an action with
        /// a spot to reach walks them back to it (behind the chair). Without the spot, each step starts where they
        /// sit and the game's placing keeps them there; this is how the game's own nav console use works once seated.
        /// </summary>
        internal static void Settle(Interaction ia)
        {
            if (ia == null) return;
            ia.strTargetPoint = null;
            if (ia.strAnim == "Sitting") return;
            ia.strAnim = "Sitting";
            CondOwner co = ia.objUs;
            if (co != null && !co.bDestroyed && co.GetInteractionCurrent() == ia) co.RefreshAnim();
        }

        /// <summary>Out of the watch seat for good: the standing pose back for when they are idle (a stint leaves the sitting one).</summary>
        private static void StandPose(CondOwner co, CondOwner nav)
        {
            if (co == null || co.bDestroyed || !co.bAlive || co.strIdleAnim != "Sitting") return;
            bool left = nav == null || nav.tf == null || co.tf == null || Vector2.Distance(co.tf.position, nav.GetPos("sit", false)) >= 0.4f;
            bool busy = co.aQueue != null && co.aQueue.Count > 0;
            if (!left && !busy) return;           // still in the chair with nothing to do (asleep there, say): left as they are
            co.strIdleAnim = co.Pathfinder != null ? co.Pathfinder.GetAnimFor("Idle") : "Idle";
            co.RefreshAnim();
        }

        private static void Put(CondOwner co, Vector2 at)
        {
            Vector3 pos = co.tf.position;
            co.tf.position = new Vector3(at.x, at.y, pos.z);
            Pathfinder pf = co.Pathfinder;
            if (pf != null) { pf.ReacquireTILCurrent(); pf.tilDest = null; pf.UpdateManual(); }
        }

        /// <summary>
        /// The watch's own action seats them: it places them on the nav station's seat as a stint starts (the
        /// game's own placing, as its Sit does). This keeps the post: they stay in the seat between one stint and
        /// the next instead of being walked round to the back of it, and the post is given up (with the list of
        /// who is keeping watch) when the watch really ends. With Watch, StaySeated (see Settle) the stint itself
        /// no longer walks them back; this also settles a stint found in the chair, should the hook on the
        /// game's placing (WatchSettles) be missing. Run every second from Assign.
        /// </summary>
        internal static void Seat()
        {
            if (LongRest.Active()) return;
            try { Adopt(); }
            catch (Exception e) { Plugin.Once("Finding watchkeepers after a load failed", e); }
            if (Posts.Count == 0) return;
            foreach (CondOwner co in new List<CondOwner>(Posts.Keys))
            {
                CondOwner nav = Posts[co];
                string ended = Ended(co, nav);
                if (ended != null) { EndPost(co, nav, ended); continue; }
                Interaction now = co.GetInteractionCurrent();
                bool on = now != null && now.strName == WatchIa && now.objThem == nav;
                Vector2 use = nav.GetPos("use", false), sit = nav.GetPos("sit", false), at = co.tf.position;
                if (on)
                {
                    Rose.Remove(co);
                    if (Vector2.Distance(at, sit) <= 0.4f)
                    {
                        Sat.Add(co);                   // in the chair already
                        if (Plugin.WatchSeated.Value) Settle(now);
                    }
                    else if (Vector2.Distance(at, use) < 0.6f)
                    {
                        // Arrived behind the chair with the stint running. The game would leave them there (sitting,
                        // on the console's edge) for a whole stint and only then place them in the chair: into the
                        // seat now, facing the console. With StaySeated the stint is settled there too, so the game
                        // does not walk them back behind the chair when its time comes.
                        Put(co, sit);
                        Vector3 turn = co.tf.eulerAngles;
                        turn.z = nav.tf.rotation.eulerAngles.z;
                        co.tf.eulerAngles = turn;
                        Sat.Add(co);
                        if (Plugin.WatchSeated.Value) Settle(now);
                    }
                    continue;
                }
                // Between one stint and the next they keep the seat. They get up when no further stint has
                // been taken after a short wait, off shift, or as soon as they have been sent somewhere else.
                bool queued = false;
                if (co.aQueue != null) foreach (Interaction q in co.aQueue) if (q != null && q.strName == WatchIa && q.objThem == nav) { queued = true; break; }
                if (queued) { Rose.Remove(co); continue; }
                if (Sat.Contains(co))
                {
                    bool inSeat = Vector2.Distance(at, sit) < 0.4f;
                    double since;
                    if (!Rose.TryGetValue(co, out since)) { Rose[co] = since = StarSystem.fEpoch; }
                    bool busy = now != null || (co.aQueue != null && co.aQueue.Count > 0);
                    bool shift = co == CrewSim.coPlayer || co.HasCond("IsShiftWork");
                    if (inSeat && !busy && shift && StarSystem.fEpoch - since < SeatWait && StarSystem.fEpoch >= since) continue;
                    EndPost(co, nav, busy ? "given something else to do" : !shift ? "off shift" : !inSeat ? "out of the seat" : "no further stint taken");
                    continue;
                }
                EndPost(co, nav, "no stint running or queued");
            }
        }

        /// <summary>Why this watch is over whatever they are doing, or null.</summary>
        private static string Ended(CondOwner co, CondOwner nav)
        {
            if (co == null || co.bDestroyed || co.tf == null) return "gone";
            if (!co.bAlive) return "dead";
            if (nav == null || nav.bDestroyed || nav.tf == null || !nav.HasCond("IsInstalled")) return "the nav station is gone";
            if (nav.HasCond("IsOff")) return "the nav station is switched off";
            if (co.ship == null || nav.ship != co.ship) return "left the ship";
            if (co != CrewSim.coPlayer && !Ours(co)) return "no longer one of the crew";
            if (co.HasCond("Unconscious") || co.HasCond("Sleeping") || co.HasCond("SleepingComfortable") || co.HasCond("SleepingMedical")) return "asleep";
            return null;
        }

        /// <summary>The post given up: off the list of who keeps watch, and on their feet behind the seat if they were sitting idle in it.</summary>
        private static void EndPost(CondOwner co, CondOwner nav, string why)
        {
            bool sat = Sat.Remove(co);
            Rose.Remove(co);
            Posts.Remove(co);
            foreach (Ship ship in new List<Ship>(Watchers.Keys)) if (Watchers[ship] == co && !OnWatch(co)) Watchers.Remove(ship);
            try
            {
                if (sat && co != null && !co.bDestroyed && co.bAlive && co.tf != null && nav != null && !nav.bDestroyed && nav.tf != null && co.ship == nav.ship
                    && co.GetInteractionCurrent() == null && (co.aQueue == null || co.aQueue.Count == 0)
                    && Vector2.Distance(co.tf.position, nav.GetPos("sit", false)) < 0.4f)
                    Put(co, nav.GetPos("use", false));
                if (Plugin.WatchSeated.Value) StandPose(co, nav);
            }
            catch (Exception e) { Plugin.Once("Standing up from the watch seat failed", e); }
            if (co != null) Plugin.Log.LogInfo("Watch: " + co.strName + " is off watch: " + why + ".");
        }

        /// <summary>In the nav station seat as the keeper of the watch, on a stint or between two.</summary>
        internal static bool InSeat(CondOwner co)
        {
            CondOwner nav;
            if (co == null || co.tf == null || !Sat.Contains(co) || !Posts.TryGetValue(co, out nav) || nav == null || nav.tf == null) return false;
            return Vector2.Distance(co.tf.position, nav.GetPos("sit", false)) < 0.4f;
        }

        /// <summary>Whoever keeps the post on this ship (on a stint or waiting in the seat for the next), or null.</summary>
        internal static CondOwner Keeper(Ship ship)
        {
            if (ship == null) return null;
            foreach (KeyValuePair<CondOwner, CondOwner> kv in Posts) if (kv.Key != null && kv.Key.ship == ship && Keeping(kv.Key)) return kv.Key;
            return null;
        }

        /// <summary>On watch, about to be, or keeping the seat between stints.</summary>
        internal static bool Keeping(CondOwner co) { return co != null && (OnWatch(co) || Posts.ContainsKey(co)); }

        /// <summary>
        /// A stint has run its course with them in the chair. If they would be handed the next one anyway, it is
        /// queued now, behind the one ending, so it starts where they sit. Left to the idle hand-out instead, the
        /// game's own idle choice comes first and has them up for some random pastime every stint. The same tests
        /// as the hand-out (Pick) in its order, less the slack roll: someone mid-watch is not starting anything.
        /// </summary>
        internal static void StintDone(Interaction ia)
        {
            CondOwner co = ia.objUs, nav = ia.objThem;
            if (co == null || nav == null || co.bDestroyed || co.ship == null || !Plugin.Watch.Value || LongRest.Active() || !SeatedAt(co, nav)) return;
            if (co.HasCond("IsAIManual") || co.HasCond("IsInCombat")) return;          // auto-task off: the watch ends with this stint
            if (co == CrewSim.coPlayer ? !Plugin.Player.Value : (!Ours(co) || !co.HasCond("IsShiftWork"))) return;
            if (WorkWaiting(co) || Burns.Holds(co)) return;
            if (Burns.Moving(co.ship))
            {
                CondOwner was;
                if (!Watchers.TryGetValue(co.ship, out was) || was != co) return;
            }
            else
            {
                if (Plugin.Exercise.Value && Reserves.CanExercise(co) && Exercised.Allowed(co) && Exercised.Needed(co, false)) return;    // the workout comes first
                if (!Reserves.CanWatch(co)) return;
            }
            string key = co.strID + "|" + Watch;
            Backs.Remove(key); Avoid.Remove(key);          // a stint run to its end is a success, as Track would count it
            TryWatch(co);
        }

        private static bool TryWatch(CondOwner co)
        {
            Ship ship = co.ship;
            CondOwner watcher;
            if (Watchers.TryGetValue(ship, out watcher) && watcher != co && OnWatch(watcher) && watcher.ship == ship) return false;
            if (navs == null) navs = new CondTrigger("BwNavs", new[] { "IsNavStation", "IsInstalled" }, new[] { "IsOff" }, null, null);
            List<CondOwner> stations = ship.GetCOs(navs, true, false, false);
            if (stations == null || stations.Count == 0) return false;
            // WATCH NO on the routine sheet: never handed the watch, here or anywhere else.
            if (!Routine.Stands(co)) { Routine.Note(co, "nowatch", "WATCH NO: not given the watch"); return false; }
            // The uniform sheet may ask for something else on watch: they change first, then take the seat.
            // Nothing else is handed to them meanwhile, so the change is what they do next.
            if (Uniform.DressFor(co, Uniform.BurnDress(co) ? "Burn" : "Watch")) return true;
            // Something to read on watch: their textbook, fetched once from a locker (see Reading). Not by someone
            // already in the chair between two stints: the book is fetched before the watch, not in the middle of it.
            if (!(Plugin.WatchSeated.Value && KeepsSeat(co)) && Reading.FetchFirst(co, stations)) return true;
            // Keeping the post already: that console first, so the next stint is not taken at another one.
            CondOwner post;
            if (Posts.TryGetValue(co, out post) && post != null && stations.Contains(post) && stations[0] != post)
            {
                stations = new List<CondOwner>(stations);
                stations.Remove(post);
                stations.Insert(0, post);
            }
            foreach (CondOwner nav in stations)
            {
                if (nav == null) continue;
                if (Queue(co, nav, WatchIa))
                {
                    // One watch to a ship: anyone else still keeping a post aboard gives it up.
                    foreach (KeyValuePair<CondOwner, CondOwner> kv in new List<KeyValuePair<CondOwner, CondOwner>>(Posts))
                        if (kv.Key != co && kv.Key != null && (kv.Value == nav || kv.Key.ship == ship)) EndPost(kv.Key, kv.Value, "someone else has the watch");
                    Posts[co] = nav;
                    Watchers[ship] = co;
                    return true;
                }
            }
            return false;
        }

        private static CondTrigger gear;

        /// <summary>The game's own workout, on the nearest free treadmill or FLEX trainer.</summary>
        private static bool TryExercise(CondOwner co, string machine, bool only)
        {
            if (gear == null) gear = DataHandler.GetCondTrigger("TIsExerciseGearInstalledOnNotActiveNotReserved");
            if (gear == null) return false;
            CondOwner best = null;
            float bestD = float.MaxValue;
            foreach (CondOwner g in co.ship.GetCOs(gear, true, false, false))
            {
                if (g == null) continue;
                float d = co.tf != null && g.tf != null ? Vector2.Distance(co.tf.position, g.tf.position) : 0f;
                // The machine their ambition calls for: the only one that will do, or simply preferred.
                bool theirs = machine == null || (g.strCODef != null && g.strCODef.IndexOf(machine, StringComparison.Ordinal) >= 0);
                if (!theirs) { if (only) continue; d += 1000f; }
                if (d < bestD) { bestD = d; best = g; }
            }
            return best != null && Queue(co, best, "ACTExcerciseSimpleAIReserve");
        }

        internal static bool Skilled(CondOwner co, string key)
        {
            CondTrigger ct;
            return DataHandler.dictCTs != null && DataHandler.dictCTs.TryGetValue("TIsSkilled" + key, out ct) && ct != null && ct.Triggered(co, null, false);
        }

        /// <summary>Held by someone else (in a pocket or a bag): not theirs to study from.</summary>
        internal static bool HeldByOther(CondOwner item, CondOwner co)
        {
            for (CondOwner p = item.objCOParent; p != null; p = p.objCOParent)
                if (p.HasCond("IsHuman")) return p != co;
            return false;
        }

        /// <summary>Somewhere aboard they could study this.</summary>
        internal static bool Material(CondOwner co, string subject)
        {
            if (co == null || co.ship == null || subject == null) return false;
            if (materials == null) materials = new CondTrigger("BwStudy", new[] { "IsStudyMaterial" }, null, null, null);
            foreach (CondOwner m in co.ship.GetCOs(materials, true, false, false))
                if (m != null && m.HasCond("IsStudyMaterial" + subject) && !HeldByOther(m, co)) return true;
            return false;
        }

        /// <summary>The subject that makes most sense for them, with somewhere aboard to study it; null if none.</summary>
        internal static string Choose(CondOwner co, out CondOwner material)
        {
            material = null;
            Ship ship = co.ship;
            if (ship == null) return null;
            // The routine sheet: no study on STUDY NONE; their STUDY subject if there is anything aboard to study it from.
            if (Routine.NoStudy(co)) return null;
            string target = Routine.Target(co);
            if (target != null)
            {
                if (materials == null) materials = new CondTrigger("BwStudy", new[] { "IsStudyMaterial" }, null, null, null);
                foreach (CondOwner m in ship.GetCOs(materials, true, false, false))
                    if (m != null && m.HasCond("IsStudyMaterial" + target) && !HeldByOther(m, co)) { material = m; return target; }
                Routine.Unable(co, "study|" + target, "STUDY " + Routine.Label(Routine.StudyCol, target) + ": nothing aboard to study it from; the mod's own choice this time");
            }
            List<string> lacking = new List<string>();
            foreach (string s in Subjects) if (!Skilled(co, s)) lacking.Add(s);
            if (lacking.Count == 0) return null;
            List<CondOwner> crew = new List<CondOwner>();
            foreach (CondOwner p in ship.GetPeople(false)) if (p != null && p.Company == co.Company) crew.Add(p);
            List<string> gaps = new List<string>();
            foreach (string s in lacking)
            {
                bool someone = false;
                foreach (CondOwner p in crew) if (p != co && Skilled(p, s)) { someone = true; break; }
                if (!someone) gaps.Add(s);
            }
            if (materials == null) materials = new CondTrigger("BwStudy", new[] { "IsStudyMaterial" }, null, null, null);
            List<CondOwner> found = ship.GetCOs(materials, true, false, false);
            List<string> mine = new List<string>();
            string own = Ambition.Skill(Ambition.Get(co));
            if (own != null && lacking.Contains(own)) mine.Add(own);
            foreach (List<string> pool in new[] { gaps, mine, lacking })
            {
                List<string> order = new List<string>(pool);
                for (int i = order.Count - 1; i > 0; i--) { int j = Dice.Next(i + 1); string t = order[i]; order[i] = order[j]; order[j] = t; }
                foreach (string s in order)
                    foreach (CondOwner m in found)
                        if (m != null && m.HasCond("IsStudyMaterial" + s) && !HeldByOther(m, co)) { material = m; return s; }
            }
            return null;
        }

        /// <summary>Study what the ship lacks, then their own ambition, then anything; "ahead" puts the ambition first, "only" makes it all.</summary>
        private static void TryStudy(CondOwner co, string own, bool ahead, bool only)
        {
            Ship ship = co.ship;
            List<string> lacking = new List<string>();
            foreach (string s in Subjects) if (!Skilled(co, s)) lacking.Add(s);
            if (lacking.Count == 0) return;
            List<string> mine = new List<string>();
            if (own != null && lacking.Contains(own)) mine.Add(own);

            // What the ship needs first: a skill nobody of ours aboard has.
            List<CondOwner> crew = new List<CondOwner>();
            foreach (CondOwner p in ship.GetPeople(false)) if (p != null && p.Company == co.Company) crew.Add(p);
            List<string> gaps = new List<string>();
            foreach (string s in lacking)
            {
                bool someone = false;
                foreach (CondOwner p in crew) if (p != co && Skilled(p, s)) { someone = true; break; }
                if (!someone) gaps.Add(s);
            }

            if (materials == null) materials = new CondTrigger("BwStudy", new[] { "IsStudyMaterial" }, null, null, null);
            if (unused == null) unused = DataHandler.GetCondTrigger("TIsStudyMaterialUnused");
            List<CondOwner> found = ship.GetCOs(materials, true, false, false);
            foreach (List<string> pool in only ? new[] { mine } : ahead ? new[] { mine, gaps, lacking } : new[] { gaps, mine, lacking })
            {
                List<string> order = new List<string>(pool);
                for (int i = order.Count - 1; i > 0; i--) { int j = Dice.Next(i + 1); string t = order[i]; order[i] = order[j]; order[j] = t; }
                foreach (string s in order)
                {
                    CondOwner best = null;
                    float bestD = float.MaxValue;
                    foreach (CondOwner m in found)
                    {
                        if (m == null || !m.HasCond("IsStudyMaterial" + s) || HeldByOther(m, co)) continue;
                        if (unused != null && !unused.Triggered(m, null, false)) continue;
                        if (m.HasCond("IsInUse") && m.HasCond("IsTerminal")) continue;      // one student to a terminal (Study section)
                        float d = co.tf != null && m.tf != null ? Vector2.Distance(co.tf.position, m.tf.position) : 0f;
                        if (d < bestD) { bestD = d; best = m; }
                    }
                    if (best != null && Queue(co, best, "ACTStudySkill" + s)) return;
                }
            }
        }
    }

    /// <summary>
    /// One private ambition each: a skill to learn ("Skill:EngElectronic"), or to get "Fit" or "Strong". Chosen
    /// by the person from what they have already put most work into, kept on them in the save, never shown,
    /// and replaced with a new one when it is achieved.
    /// </summary>
    internal static class Ambition
    {
        private const string Key = "AbleSpacer", Field = "ambition";

        internal static string Skill(string want) { return want != null && want.StartsWith("Skill:", StringComparison.Ordinal) ? want.Substring(6) : null; }
        internal static string Machine(string want) { return want == "Fit" ? "Treadmill" : want == "Strong" ? "StrengthTrainer" : null; }

        private static bool Achieved(CondOwner co, string want)
        {
            if (want == "Fit") return co.HasCond("IsFit") || !Plugin.Fitness.Value;
            if (want == "Strong") return co.HasCond("IsStrong") || !Plugin.Fitness.Value;
            string skill = Skill(want);
            return skill == null || Duties.Skilled(co, skill);
        }

        internal static string Get(CondOwner co)
        {
            if (co == null || !Plugin.Ambitions.Value) return null;
            Dictionary<string, string> map = null;
            string want = null;
            if (co.mapGUIPropMaps != null && co.mapGUIPropMaps.TryGetValue(Key, out map) && map != null) map.TryGetValue(Field, out want);
            if (!string.IsNullOrEmpty(want) && !Achieved(co, want)) return want;
            string next = Choose(co);
            if (next == null) return null;
            if (co.mapGUIPropMaps == null) co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            if (map == null) co.mapGUIPropMaps[Key] = map = new Dictionary<string, string>();
            map[Field] = next;
            return next;
        }

        /// <summary>What the captain last set them to work at, until it is achieved. It sits beside the ambition and does not replace it.</summary>
        internal static string Directive(CondOwner co)
        {
            if (co == null || !Plugin.Ambitions.Value || co.mapGUIPropMaps == null) return null;
            Dictionary<string, string> map; string told;
            if (!co.mapGUIPropMaps.TryGetValue(Key, out map) || map == null || !map.TryGetValue("directive", out told) || string.IsNullOrEmpty(told)) return null;
            if (!Achieved(co, told)) return told;
            map.Remove("directive");
            return null;
        }

        /// <summary>An order from you to study a subject or use a machine becomes standing: they come back to it unasked.</summary>
        internal static void Told(CondOwner co, string want)
        {
            if (co == null || want == null || !Plugin.Ambitions.Value || Achieved(co, want) || Directive(co) == want) return;
            if (co.mapGUIPropMaps == null) co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            Dictionary<string, string> map;
            if (!co.mapGUIPropMaps.TryGetValue(Key, out map) || map == null) co.mapGUIPropMaps[Key] = map = new Dictionary<string, string>();
            map["directive"] = want;
            try { co.LogMessage(co.strName + " takes that as standing orders.", "Neutral", co.strName); }
            catch (Exception) { }
        }

        private static readonly string[] Warm = { "RELFriend", "RELClose", "RELLover", "RELPartner" }, Cold = { "RELEnemy", "RELNemesis" };

        /// <summary>
        /// How likely they are to spend their own time on the captain's orders over their own ambition: what
        /// they make of the captain, and the kind of person they are. Your own character always does.
        /// </summary>
        internal static double Heed(CondOwner co)
        {
            CondOwner captain = CrewSim.coPlayer;
            if (co == null || captain == null) return 0.0;
            if (co == captain) return 1.0;
            double heed = 0.35;
            Relationship rel = co.socUs != null ? co.socUs.GetRelationship(captain.strName) : null;
            if (rel != null && rel.aRelationships != null)
            {
                bool warm = false, cold = false;
                foreach (string r in rel.aRelationships)
                {
                    if (Array.IndexOf(Warm, r) >= 0) warm = true;
                    if (Array.IndexOf(Cold, r) >= 0) cold = true;
                }
                if (cold) heed -= 0.35; else if (warm) heed += 0.25;
            }
            if (co.HasCond("IsLoyal")) heed += 0.2;
            if (co.HasCond("IsDiligent")) heed += 0.15;
            if (co.HasCond("IsAmbitious")) heed -= 0.1;
            if (co.HasCond("IsStubborn")) heed -= 0.1;
            if (co.HasCond("IsSelfish")) heed -= 0.2;
            if (co.HasCond("IsTreacherous")) heed -= 0.3;
            return Math.Max(0.0, Math.Min(0.9, heed));
        }

        /// <summary>Whatever they are furthest along with; a little of the person decides between equals.</summary>
        private static string Choose(CondOwner co)
        {
            int seed = 17;
            foreach (char c in co.strName ?? "") seed = unchecked(seed * 31 + c);
            System.Random lean = new System.Random(seed);
            string best = null;
            double bestScore = double.MinValue;
            List<KeyValuePair<string, double>> all = new List<KeyValuePair<string, double>>();
            foreach (string s in Duties.Subjects)
                if (!Duties.Skilled(co, s)) all.Add(new KeyValuePair<string, double>("Skill:" + s, co.GetCondAmount("StatTraining" + s)));
            if (Plugin.Fitness.Value)
            {
                if (!co.HasCond("IsFit")) all.Add(new KeyValuePair<string, double>("Fit", co.GetCondAmount(co.HasCond("IsUnfit") ? "StatTrainingUnfit" : "StatTrainingFit")));
                if (!co.HasCond("IsStrong")) all.Add(new KeyValuePair<string, double>("Strong", co.GetCondAmount(co.HasCond("IsFeeble") ? "StatTrainingFeeble" : "StatTrainingStrong")));
            }
            foreach (KeyValuePair<string, double> one in all)
            {
                double score = one.Value + lean.NextDouble() * 5.0;
                if (score > bestScore) { bestScore = score; best = one.Key; }
            }
            return best;
        }
    }

    /// <summary>
    /// Your order to study a subject, or to use the treadmill or the trainer, is also noted as a standing one.
    /// The game sends someone with nothing to do for a wander. Off shift, that is the moment for their own pursuit.</summary>
    [HarmonyPatch(typeof(CondOwner), "QueueInteraction", new[] { typeof(CondOwner), typeof(Interaction), typeof(bool), typeof(bool) })]
    internal static class AtALooseEnd
    {
        private static void Ordered(CondOwner co, Interaction ia, string n)
        {
            CondOwner captain = CrewSim.coPlayer;
            if (captain == null || (co != captain && (co.Company == null || co.Company != captain.Company))) return;
            if (n.StartsWith("ACTStudySkill", StringComparison.Ordinal))
            {
                string subject = n.Substring("ACTStudySkill".Length);
                if (Array.IndexOf(Duties.Subjects, subject) >= 0) Ambition.Told(co, "Skill:" + subject);
            }
            else if (Plugin.Fitness.Value && (n == "ACTExcerciseSimple" || n == "ACTExcerciseTreadmillStart" || n == "ACTExcerciseStrengthTrainerStart"))
            {
                string def = ia.objThem != null ? ia.objThem.strCODef : null;
                if (def == null) return;
                if (def.IndexOf("Treadmill", StringComparison.Ordinal) >= 0) Ambition.Told(co, "Fit");
                else if (def.IndexOf("StrengthTrainer", StringComparison.Ordinal) >= 0) Ambition.Told(co, "Strong");
            }
        }

        private static void Postfix(CondOwner __instance, Interaction objInteraction)
        {
            if (objInteraction == null || __instance == null || !Plugin.Enabled.Value || !Plugin.Ambitions.Value) return;
            string n = objInteraction.strName;
            if (n == null) return;
            if (objInteraction.bManual && n.StartsWith("ACT", StringComparison.Ordinal))
            {
                try { Ordered(__instance, objInteraction, n); }
                catch (Exception e) { Plugin.Once("Noting an order failed", e); }
                return;
            }
            if (n.Length != 6 || n != "Wander") return;
            if (__instance.HasCond("IsShiftWork") || Duties.Loose.ContainsKey(__instance)) return;
            Duties.Loose[__instance] = Time.unscaledTime;
        }
    }

    /// <summary>
    /// Weight underfoot. The game wastes muscle at one rate whatever the ship is doing; here a ship under
    /// thrust, or sat on a surface, counts. Below 1 g wasting is scaled by how much weight is missing. Above
    /// 1 g every hour is load-bearing work: wasting comes off, and strength training creeps up. Fitness does not.
    /// </summary>
    internal static class Weight
    {
        internal const double RecoverPerG = 0.05;      // wasting worked off per hour for each g above 1: a labourer's hour at 2 g
        private static readonly Dictionary<CondOwner, double> Seen = new Dictionary<CondOwner, double>();

        internal static double G(CondOwner co)
        {
            if (!Plugin.GLoad.Value || co == null || co.ship == null) return 0.0;
            double g = co.ship.Gravity;
            return double.IsNaN(g) || g < 0.0 ? 0.0 : Math.Min(g, 10.0);
        }

        /// <summary>The share of the game's wasting that still applies at this weight.</summary>
        internal static double Wasting(double g) { return Plugin.GLoad.Value ? Math.Max(0.0, 1.0 - g) : 1.0; }

        internal static double Over(double g) { return Math.Max(0.0, g - 1.0); }

        /// <summary>Hours under load, paid: wasting off, strength on.</summary>
        internal static void Pay(CondOwner co, double g, double hours) { Pay(co, g, hours, Asleep(co) ? 0.0 : hours); }

        private static bool Asleep(CondOwner co) { return co != null && (co.HasCond("Sleeping") || co.HasCond("SleepingComfortable") || co.HasCond("SleepingMedical")); }

        /// <summary>"awake" is how many of the hours they were up: only those make them hungrier.</summary>
        internal static void Pay(CondOwner co, double g, double hours, double awake)
        {
            double over = Over(g) * hours;
            if (co == null || over <= 0.0) return;
            // The game adds one point of hunger an hour, times the person's own rate.
            double hungry = Plugin.GLoadFood.Value * Over(g) * Math.Max(0.0, awake) * Math.Max(0.0, co.GetCondAmount("StatFoodRate"));
            if (hungry > 0.0) co.AddCondAmount("StatFood", hungry);
            bool wasted = !co.HasCond("DcAtrophy01");
            double atrophy = co.GetCondAmount("StatAtrophy");
            if (atrophy > 0.0) co.AddCondAmount("StatAtrophy", -Math.Min(atrophy, RecoverPerG * over));
            if (co.HasCond("IsStrong")) return;
            double gain = Plugin.GLoadStrength.Value * over * (wasted ? 0.5 : 1.0);      // the game halves training for someone whose atrophy shows
            if (gain > 0.0) co.AddCondAmount(co.HasCond("IsFeeble") ? "StatTrainingFeeble" : "StatTrainingStrong", gain);
        }

        /// <summary>Ordinary play: once a second, whatever game time has passed.</summary>
        internal static void Sweep()
        {
            if (!Plugin.GLoad.Value || LongRest.Active()) return;
            CondOwner player = CrewSim.coPlayer;
            List<Ship> ships = CrewSim.GetAllLoadedShips();
            if (player == null || ships == null) return;
            double epoch = StarSystem.fEpoch;
            if (Seen.Count > 500) Seen.Clear();
            foreach (Ship ship in ships)
            {
                if (ship == null) continue;
                foreach (CondOwner co in ship.GetPeople(false))
                {
                    if (co == null || !co.bAlive || (co != player && (co.Company == null || co.Company != player.Company))) continue;
                    double at;
                    bool known = Seen.TryGetValue(co, out at);
                    Seen[co] = epoch;
                    double hours = known ? (epoch - at) / 3600.0 : 0.0;
                    if (hours <= 0.0 || hours > 0.5) continue;          // a gap (loading, a long rest): paid elsewhere or not at all
                    Pay(co, G(co), hours);
                }
            }
        }
    }

    /// <summary>
    /// How long each person has exercised today, counted from the game's own workout blocks. (Until 0.11.2 the
    /// patch attribute sat on Weight by mistake, so nothing was counted in play and the daily allowance never ran out.)
    /// </summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class Exercised
    {
        private const double BlockHours = 0.0027;
        private const string Key = "AbleSpacer";
        private const double Gap = 4.0 * 3600.0;        // this long off the machine and the next workout is a new session
        internal const double NeedStart = 1.2, NeedDone = 0.05;   // StatAtrophy: half a day's wasting starts a workout; none left ends it
        private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        private static long Day() { return (long)Math.Floor(StarSystem.fEpoch / 86400.0); }

        private static double Read(CondOwner co, string key)
        {
            Dictionary<string, string> map; string v; double d;
            if (co == null || co.mapGUIPropMaps == null || !co.mapGUIPropMaps.TryGetValue(Key, out map) || map == null) return 0.0;
            return map.TryGetValue(key, out v) && double.TryParse(v, System.Globalization.NumberStyles.Float, Inv, out d) ? d : 0.0;
        }

        private static void Write(CondOwner co, double day, double hours, double last, double run)
        {
            if (co.mapGUIPropMaps == null) co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            Dictionary<string, string> map;
            if (!co.mapGUIPropMaps.TryGetValue(Key, out map) || map == null) co.mapGUIPropMaps[Key] = map = new Dictionary<string, string>();
            map["exDay"] = day.ToString("0", Inv);
            map["exHours"] = hours.ToString("0.####", Inv);
            map["exLast"] = last.ToString("0", Inv);
            map["exRun"] = run.ToString("0.####", Inv);
        }

        /// <summary>Hours exercised today. Kept on the person, so it is in the save.</summary>
        internal static double Today(CondOwner co)
        {
            return co != null && (long)Read(co, "exDay") == Day() ? Read(co, "exHours") : 0.0;
        }

        private static bool Fresh(CondOwner co)
        {
            double last = Read(co, "exLast");
            return last <= 0.0 || StarSystem.fEpoch - last >= Gap || StarSystem.fEpoch < last;
        }

        internal static double Atrophy(CondOwner co) { return co != null ? co.GetCondAmount("StatAtrophy") : 0.0; }

        /// <summary>The day's allowance: the configured hours, doubled for someone whose atrophy already shows, plus TrainingHours for a FIT or STRONG choice on the routine sheet.</summary>
        internal static double Cap(CondOwner co) { return Plugin.ExerciseHours.Value * (Atrophy(co) >= 10.0 ? 2.0 : 1.0) + Routine.Extra(co); }

        /// <summary>Has allowance left today, and is either rested from the last session or still inside it.</summary>
        internal static bool Allowed(CondOwner co)
        {
            if (co == null || Today(co) >= Cap(co)) return false;
            return Fresh(co) || Read(co, "exRun") < Plugin.ExerciseHours.Value + Routine.Extra(co);
        }

        /// <summary>Their muscles call for it: the game's own atrophy figure.</summary>
        internal static bool Needed(CondOwner co, bool going) { return Atrophy(co) >= (going ? NeedDone : NeedStart); }

        /// <summary>Training is their FITNESS choice, their ambition, or what they were told to work at, and this machine serves it. Never a need.</summary>
        internal static bool Training(CondOwner co, string kind)
        {
            if (co == null || !Reserves.CanTrain(co)) return false;
            string track = Routine.TrackMachine(co);          // FIT or STRONG on the routine sheet
            if (track != null && (kind == null || kind == track)) return true;
            string own = Ambition.Machine(Ambition.Get(co)), told = Ambition.Machine(Ambition.Directive(co));
            if (own == null && told == null) return false;
            return kind == null || kind == own || kind == told;
        }

        /// <summary>After a long rest: what the last day of it held.</summary>
        internal static void Set(CondOwner co, double hoursToday)
        {
            if (co == null) return;
            Write(co, Day(), hoursToday, hoursToday > 0.0 ? StarSystem.fEpoch : Read(co, "exLast"), hoursToday > 0.0 ? hoursToday : Read(co, "exRun"));
        }

        private static void Postfix(Interaction __instance, bool isCancelIa)
        {
            try
            {
                if (isCancelIa || __instance == null || __instance.objUs == null) return;
                string n = __instance.strName;
                if (n == null || !n.StartsWith("ACTExcercise", StringComparison.Ordinal) || n.IndexOf("Do", StringComparison.Ordinal) < 0) return;
                CondOwner co = __instance.objUs;
                double run = Fresh(co) ? 0.0 : Read(co, "exRun");
                Write(co, Day(), Today(co) + BlockHours, StarSystem.fEpoch, run + BlockHours);
            }
            catch (Exception e) { Plugin.Once("Counting exercise failed", e); }
        }
    }

    /// <summary>
    /// Stock 1.1.0.7: every repair and restore job (installables_repair, installables_undamage) tests its item
    /// with TIsRepairableNotContained or TIsUndamageableNotContained, both of which forbid IsInContainer, so
    /// nothing kept in a rack, locker or bin is ever worked on. Auto-task lists those items all the same
    /// (CondOwner.ProcessAutoTasks gathers sub-objects) and the job's test then turns them down.
    /// Here the two tests let stored things through, except what is carried (IsCarried: on a person, or in a
    /// bag they carry) and stackable things in storage (IsInContainer and IsStacking together), where one job
    /// would work on one item of a stack. Data only: no per-check patch. The tests know nothing of who works where, so whose
    /// storage it is gets asked when the jobs are listed (Strangers).
    /// </summary>
    internal static class StorageRepair
    {
        internal const string StackedInStorage = "TAsStackedInStorage";
        private const string Repairable = "TIsRepairableNotContained", Restorable = "TIsUndamageableNotContained";
        private static bool made;

        internal static void Make()
        {
            if (made || DataHandler.dictCTs == null) return;
            made = true;
            try
            {
                bool store = Plugin.RepairInStorage.Value, disp = Plugin.SkipDisposables.Value;
                if (!store && !disp) return;
                if (store)
                {
                    CondTrigger stacked = new CondTrigger(StackedInStorage, new[] { "IsInContainer", "IsStacking" }, null, null, null);
                    stacked.bNOT = true; // passes unless both are present
                    DataHandler.dictCTs[StackedInStorage] = stacked;
                }
                foreach (string name in new[] { Repairable, Restorable })
                {
                    CondTrigger ct;
                    if (!DataHandler.dictCTs.TryGetValue(name, out ct) || ct == null)
                    {
                        Plugin.Log.LogWarning("Repair in storage: " + name + " unavailable in this game version; left as it is.");
                        continue;
                    }
                    List<string> forbids = new List<string>(ct.aForbids ?? new string[0]);
                    List<string> triggers = new List<string>(ct.aTriggers ?? new string[0]);
                    if (store && forbids.Remove("IsInContainer"))
                    {
                        if (!forbids.Contains("IsCarried")) forbids.Add("IsCarried");
                        if (!triggers.Contains(StackedInStorage)) triggers.Add(StackedInStorage);
                    }
                    if (disp && name == Restorable && !forbids.Contains("IsBatteryDisp01")) forbids.Add("IsBatteryDisp01");
                    ct.aForbids = forbids.ToArray();
                    ct.aTriggers = triggers.ToArray();
                    ct.PostInit();
                }
                Plugin.Log.LogInfo("Repair in storage: " + (store ? "on" : "off") + "; disposable batteries " + (disp ? "skipped" : "as stock") + ".");
            }
            catch (Exception e) { Plugin.Once("Repair in storage failed", e); }
        }
    }

    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    internal static class DataRead
    {
        private static void Postfix() { StorageRepair.Make(); Duties.Make(); Reserves.Make(); Reserves.Refusal.Make(); Lamps.Define(); EvaLocker.Define(); ToolRack.Define(); Furnace.Define(); Outfits.Make(); Piloting.Make(); School.Make(); Reading.Make(); Sights.Make(); }
    }

    /// <summary>
    /// Log lines and descriptions with [us] and [verbs] in them only read properly if the game has parsed
    /// them, which it does once, before this mod adds its own. This parses ours, and teaches it our verbs.
    /// </summary>
    internal static class Words
    {
        private static readonly MethodInfo Prepare =
            AccessTools.Method(typeof(DataHandler), "PrepareInflectedString", new[] { typeof(object), typeof(string) });
        private static readonly string[][] Verbs =
        {
            new[] { "changes", "change" }, new[] { "keeps", "keep" }, new[] { "claims", "claim" },
            new[] { "gives", "give" }, new[] { "swaps", "swap" }, new[] { "needs", "need" }, new[] { "finishes", "finish" }, new[] { "has", "have" }, new[] { "is", "are" }, new[] { "fetches", "fetch" }, new[] { "works", "work" }, new[] { "gazes", "gaze" },
        };

        internal static void Parse(object owner, string text)
        {
            try
            {
                if (string.IsNullOrEmpty(text) || Prepare == null) return;
                if (DataHandler.dictVerbs != null)
                    foreach (string[] verb in Verbs) if (!DataHandler.dictVerbs.ContainsKey(verb[0])) DataHandler.dictVerbs[verb[0]] = verb;
                if (!GrammarUtils.inflectedStrings.ContainsKey(text)) Prepare.Invoke(null, new[] { owner, text });
            }
            catch (Exception e) { Plugin.Once("Preparing a log line failed", e); }
        }
    }

    /// <summary>
    /// The claim gate: a job in airless space is not offered to anyone the mod manages who is not in an EVA suit
    /// or is backed off from such work. Their job waiting sends them to change instead (Outfits.Decide).
    /// </summary>
    [HarmonyPatch(typeof(WorkManager), "PrepareTaskCandidate")]
    internal static class SuitWorkGate
    {
        private static bool Prefix(CondOwner co, Task2 task, ref Ostranauts.WorkManager.Models.TaskCandidate __result)
        {
            try
            {
                if (Outfits.RefuseClaim(co, task)) { __result = null; return false; }
            }
            catch (Exception e) { Plugin.Once("Checking a job for an EVA suit failed", e); }
            return true;
        }
    }

    /// <summary>
    /// The game's own suit-up for an airlock (see Outfits, "the game's own suit-up"): noted when it is set, for the job
    /// it is for. Looked up by name (a private routine); without it the game's refusal after the suit-up stands.
    /// </summary>
    [HarmonyPatch]
    internal static class SuitUpNoted
    {
        private static MethodBase TargetMethod() { return AccessTools.Method(typeof(WorkManager), "HandleSuitRequirement"); }

        private static bool Prepare()
        {
            bool found = TargetMethod() != null;
            if (!found) Plugin.Log.LogWarning("WorkManager.HandleSuitRequirement unavailable: the game's stale refusal after its own suit-up for an airlock is left as it is.");
            return found;
        }

        private static void Postfix(CondOwner co, Task2 task, Task2 __result)
        {
            try { if (__result != null) Outfits.SuitUpStarted(co, task); }
            catch (Exception e) { Plugin.Once("Noting the game's own suit-up for an airlock failed", e); }
        }
    }

    /// <summary>The job handed back after the game's own suit-up: skipped when the game could only refuse it with a stale reason.</summary>
    [HarmonyPatch(typeof(WorkManager), "ClaimTaskDirect")]
    internal static class SuitUpHandBack
    {
        private static bool Prefix(WorkManager __instance, Interaction iact)
        {
            try { return !Outfits.HandBack(__instance, iact); }
            catch (Exception e) { Plugin.Once("Handing back a job after the game's own suit-up failed", e); return true; }
        }
    }

    /// <summary>The stock game has found someone nothing to do on their work shift.</summary>
    [HarmonyPatch(typeof(WorkManager), "IdleAdd")]
    internal static class IdleNoted
    {
        private static void Postfix(CondOwner co)
        {
            if (co != null && Plugin.Enabled.Value && !Duties.Idle.ContainsKey(co)) Duties.Idle[co] = Time.unscaledTime;
        }
    }

    /// <summary>
    /// Whenever the game itself places a watchkeeper in the nav station's chair (the stint's placing, as a step of
    /// it counts down), the stint is settled there: see Duties.Settle. Looked up by name; without it, Duties.Seat
    /// settles them within a second.
    /// </summary>
    [HarmonyPatch]
    internal static class WatchSettles
    {
        private static MethodBase TargetMethod() { return AccessTools.Method(typeof(Interaction), "Teleport"); }

        private static bool Prepare()
        {
            bool found = TargetMethod() != null;
            if (!found) Plugin.Log.LogWarning("Interaction.Teleport unavailable: the watch seat is settled by the once-a-second check instead.");
            return found;
        }

        private static void Postfix(Interaction __instance)
        {
            try
            {
                if (__instance == null || __instance.strName != Duties.WatchIa || !Plugin.Enabled.Value || !Plugin.WatchSeated.Value) return;
                Duties.Settle(__instance);
            }
            catch (Exception e) { Plugin.Once("Settling into the watch seat failed", e); }
        }
    }

    /// <summary>
    /// The game's own idle choice of study, left out while the game would only refuse it at the terminal (its "Wants
    /// Meaning" and contact refusals): it then chooses its next best, as if it had known. Only in the person's own
    /// turn, which is where the game makes that choice (never a menu or an order of yours), and only for crew of
    /// yours on auto-task. This mod's own study hand-outs check the same first.
    /// </summary>
    [HarmonyPatch(typeof(Interaction), "Triggered", new[] { typeof(CondOwner), typeof(CondOwner), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(List<string>) })]
    internal static class StockStudyRefused
    {
        private static readonly FieldInfo InTurn = AccessTools.Field(typeof(CondOwner), "_assigningEndTurnWork");
        private static readonly Dictionary<CondOwner, double> Said = new Dictionary<CondOwner, double>();

        private static bool Prepare()
        {
            if (InTurn == null) Plugin.Log.LogWarning("CondOwner._assigningEndTurnWork unavailable: the game's own choice of study is left as stock.");
            return InTurn != null;
        }

        private static void Postfix(Interaction __instance, CondOwner objUs, CondOwner objThem, ref bool __result)
        {
            if (!__result || __instance == null || !__instance.bOpener || __instance.bManual || objUs == null) return;
            string n = __instance.strName;
            if (n == null || !n.StartsWith("ACTStudySkill", StringComparison.Ordinal)) return;
            try
            {
                if (!Plugin.Enabled.Value || !Plugin.SkipRefusedStudy.Value || objUs.HasCond("IsAIManual") || !Duties.Ours(objUs)) return;
                if (!(bool)InTurn.GetValue(objUs)) return;
                string why = Duties.StudyRefusal(objUs);
                if (why == null) return;
                __result = false;
                double at;
                if (Said.TryGetValue(objUs, out at) && StarSystem.fEpoch - at < 600.0 && StarSystem.fEpoch >= at) return;
                if (Said.Count > 100) Said.Clear();
                Said[objUs] = StarSystem.fEpoch;
                Plugin.Log.LogInfo("Study: the game's own idle choices leave out study for " + objUs.strName + " while it would refuse them (" + why + ")" + (objThem != null ? ", at " + (objThem.strNameFriendly ?? objThem.strName) : "") + " (said once in 10 game minutes)");
            }
            catch (Exception e) { Plugin.Once("Leaving out study the game would refuse failed", e); }
        }
    }

    /// <summary>A stint at the nav station run to its end with the watchkeeper in the chair: the next one follows on (Duties.StintDone).</summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class WatchRenewed
    {
        private static void Postfix(Interaction __instance, bool isCancelIa)
        {
            try
            {
                if (isCancelIa || __instance == null || __instance.strName != Duties.WatchIa || !Plugin.Enabled.Value || !Plugin.WatchSeated.Value || !Duties.Made) return;
                Duties.StintDone(__instance);
            }
            catch (Exception e) { Plugin.Once("Taking the next stint of the watch failed", e); }
        }
    }

    /// <summary>Hits on a ship with someone on watch are called out at once.</summary>
    [HarmonyPatch(typeof(Ostranauts.Ships.DamageSystem), "DamageRayRandom")]
    internal static class HullHit
    {
        private static readonly System.Reflection.FieldInfo ShipField = AccessTools.Field(typeof(Ostranauts.Ships.DamageSystem), "_ship");

        private static void Postfix(Ostranauts.Ships.DamageSystem __instance)
        {
            try
            {
                Ship ship = ShipField != null ? ShipField.GetValue(__instance) as Ship : null;
                if (ship != null) Watchkeeping.Raise(ship, "the hull has been hit", "a hit on the hull (DamageSystem.DamageRayRandom)", true);
            }
            catch (Exception e) { Plugin.Once("Calling out a hit failed", e); }
        }
    }

    /// <summary>The watch's damage-control eye: fires and falling air.</summary>
    internal static class Watchkeeping
    {
        private class Seen { public int Fires; public double Air, Stored, Epoch; }
        private static readonly Dictionary<Ship, float> Quiet = new Dictionary<Ship, float>();
        private static readonly Dictionary<Ship, float> QuietAir = new Dictionary<Ship, float>();
        private static readonly Dictionary<Ship, Seen> Last = new Dictionary<Ship, Seen>();
        private static CondTrigger fires, cans;
        private static float nextLook;

        internal static CondOwner Watcher(Ship ship)
        {
            CondOwner w;
            if (ship == null || !Duties.Watchers.TryGetValue(ship, out w) || w == null) return null;
            return Duties.OnWatch(w) && w.ship == ship ? w : null;
        }

        internal static void Raise(Ship ship, string what, string detail, bool air)
        {
            Raise(ship, what, Watcher(ship), detail, air);
        }

        /// <summary>
        /// The call-out itself, by a named watchkeeper: the one on watch now, or the one on watch in the hour a
        /// fast-forward was stopped. The in-game line is the call-out alone; the BepInEx log also gets what was
        /// seen (detail: where, and the values against the limits), so a call-out can be traced afterwards.
        ///
        /// Two kinds. An air emergency (air): something that threatens the air people breathe or the hull (a hit
        /// on the hull, air being lost, a fire) raises the emergency: emergency dress, helmets, burn seats given
        /// up. An attention call-out (not air): a room too hot or too cold, a device broken down or shut down in
        /// the heat, anything else someone should look at; the same call-out, and play drops to normal speed,
        /// but no emergency is raised, so nobody changes, seals a helmet or leaves a burn seat for it.
        /// </summary>
        internal static void Raise(Ship ship, string what, CondOwner w, string detail, bool air)
        {
            if (w == null || w.bDestroyed || !w.bAlive || !Plugin.Enabled.Value || !Plugin.Watch.Value) return;
            // One call-out at a time. An attention call-out never holds back an air emergency just after it.
            float until;
            if (QuietAir.TryGetValue(ship, out until) && Time.unscaledTime < until) return;
            if (!air && Quiet.TryGetValue(ship, out until) && Time.unscaledTime < until) return;
            Quiet[ship] = Time.unscaledTime + 20f;
            if (air) QuietAir[ship] = Time.unscaledTime + 20f;
            bool already = Uniform.Emergency(ship);
            CrewSim.ResetTimeScale();
            w.LogMessage(w.strNameFriendly + " on watch: " + what + ".", "Bad", w.strID, null);
            if (air)
            {
                Uniform.Raise(ship);
                Plugin.Log.LogInfo("Watch: air emergency " + (already ? "re-armed" : "raised") + " on " + ship.strRegID + " by " + w.strName + " (on watch): " + what
                    + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")") + "; it lasts 15 game minutes from now.");
            }
            else
                Plugin.Log.LogInfo("Watch: call-out on " + ship.strRegID + " by " + w.strName + " (on watch): " + what
                    + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")") + "; for attention only: no emergency raised, no emergency dress or helmets.");
        }

        private static readonly Dictionary<CondOwner, float> LowSaid = new Dictionary<CondOwner, float>();

        /// <summary>
        /// "Suit air low" (or "helmet CO2 high", when it is the CO2) for one person sealed in a suit whose air is
        /// running out: called out by whoever is on watch (or by the person, with nobody on watch), play drops to
        /// normal speed, and the log says what was read. Made for anyone, auto-task off included: it is
        /// information, not an action. It does not raise the ship's air emergency, which would seal everyone
        /// else's helmet for one person's suit. Once in two real minutes per person.
        /// </summary>
        internal static void SuitAirLow(CondOwner co, string detail)
        {
            try
            {
                if (co == null || co.bDestroyed || !co.bAlive || !Plugin.Enabled.Value) return;
                float at;
                if (LowSaid.TryGetValue(co, out at) && Time.unscaledTime - at < 120f && Time.unscaledTime >= at) return;
                LowSaid[co] = Time.unscaledTime;
                string what = detail != null && (detail.StartsWith("CO2", StringComparison.Ordinal) || detail.IndexOf("DcCO2Poisoning", StringComparison.Ordinal) >= 0) ? "helmet CO2 high" : "suit air low";
                CondOwner w = co.ship != null ? Watcher(co.ship) : null;
                CrewSim.ResetTimeScale();
                if (w != null && w != co) w.LogMessage(w.strNameFriendly + " on watch: " + what + ", " + co.strNameFriendly + ".", "Bad", w.strID, null);
                else co.LogMessage(co.strNameFriendly + ": " + what + ".", "Bad", co.strID, null);
                Plugin.Log.LogInfo("Watch: " + what + ", " + co.strName + (w != null && w != co ? " (called out by " + w.strName + " on watch)" : "") + ": " + detail + "; no ship-wide emergency raised for one suit.");
            }
            catch (Exception e) { Plugin.Once("Calling out suit air failed", e); }
        }

        /// <summary>
        /// "Bad air" for one person with no suit standing in air not fit to breathe (on a wreck whose room is losing
        /// pressure, say): called out like suit air low, once in two real minutes per person, no ship-wide emergency.
        /// </summary>
        internal static void AirBad(CondOwner co, string detail)
        {
            try
            {
                if (co == null || co.bDestroyed || !co.bAlive || !Plugin.Enabled.Value) return;
                float at;
                if (LowSaid.TryGetValue(co, out at) && Time.unscaledTime - at < 120f && Time.unscaledTime >= at) return;
                LowSaid[co] = Time.unscaledTime;
                CondOwner w = co.ship != null ? Watcher(co.ship) : null;
                CrewSim.ResetTimeScale();
                if (w != null && w != co) w.LogMessage(w.strNameFriendly + " on watch: bad air around " + co.strNameFriendly + ", no suit.", "Bad", w.strID, null);
                else co.LogMessage(co.strNameFriendly + ": bad air here, no suit.", "Bad", co.strID, null);
                Plugin.Log.LogInfo("Watch: bad air around " + co.strName + ", who has no suit" + (w != null && w != co ? " (called out by " + w.strName + " on watch)" : "") + ": " + detail + "; making for good air.");
            }
            catch (Exception e) { Plugin.Once("Calling out bad air failed", e); }
        }

        /// <summary>Ad Aspera Per Ostra's finding for an hour of a skip: the call-out, then " | " and what it saw, for the log.</summary>
        internal static void Split(string found, out string what, out string detail)
        {
            what = found; detail = null;
            if (string.IsNullOrEmpty(found)) return;
            int bar = found.IndexOf(" | ", StringComparison.Ordinal);
            if (bar < 0) return;
            what = found.Substring(0, bar);
            detail = found.Substring(bar + 3);
        }

        internal static void Check()
        {
            if (!Plugin.Watch.Value) return;
            if (Time.unscaledTime < nextLook) return;            // every three seconds: the air look walks the ship's tanks
            nextLook = Time.unscaledTime + 3f;
            if (fires == null) fires = DataHandler.GetCondTrigger("TIsFireNotExtinguished");
            foreach (Ship ship in new List<Ship>(Duties.Watchers.Keys))
            {
                if (ship == null || ship.bDestroyed) { Duties.Watchers.Remove(ship); Last.Remove(ship); continue; }
                if (Watcher(ship) == null) { Last.Remove(ship); continue; }
                Seen now = Look(ship, StarSystem.fEpoch);
                Seen seen;
                if (Last.TryGetValue(ship, out seen))
                {
                    string detail;
                    string what = Trouble(seen, now, out detail);
                    if (what != null) Raise(ship, what, detail, true);       // fire or air being lost: always an air emergency
                }
                Last[ship] = now;
            }
        }

        /// <summary>What the watch sees: fires burning and the air aboard.</summary>
        private static Seen Look(Ship ship, double epoch)
        {
            if (fires == null) fires = DataHandler.GetCondTrigger("TIsFireNotExtinguished");
            int burning = fires != null ? ship.GetCOs(fires, true, false, false).Count : 0;
            double air = 0.0;
            if (ship.aRooms != null)
                foreach (Room r in ship.aRooms)
                {
                    if (r == null || r.Void || r.CO == null || r.CO.GasContainer == null || r.CO.GasContainer.mapGasMols1 == null) continue;
                    double n;
                    if (r.CO.GasContainer.mapGasMols1.TryGetValue("StatGasMolTotal", out n) && n > 0.0) air += n;
                }
            // And what is in the ship's tanks and canisters: air pumped out of a room into a tank (an airlock
            // or a vestibule pumped down on purpose) has not been lost.
            double stored = 0.0;
            try
            {
                if (cans == null) cans = DataHandler.GetCondTrigger("TIsAirtightShipCan");
                List<CondOwner> held = cans != null ? ship.GetCOs(cans, true, false, true) : null;
                if (held != null)
                    foreach (CondOwner c in held)
                    {
                        if (c == null || c.GasContainer == null || c.GasContainer.mapGasMols1 == null) continue;
                        double n;
                        if (c.GasContainer.mapGasMols1.TryGetValue("StatGasMolTotal", out n) && n > 0.0) stored += n;
                    }
            }
            catch (Exception e) { Plugin.Once("Reading the ship's tanks for the watch failed", e); }
            return new Seen { Fires = burning, Air = air, Stored = stored, Epoch = epoch };
        }

        /// <summary>What the watch would call out between two looks, or null.</summary>
        /// <summary>
        /// What the watch would call out between two looks, or null. Both tests are of change between the two
        /// looks, never of how the ship stands: more fires burning than before, or air leaving the rooms faster
        /// than the leak rate (less what went into the tanks). A room kept in vacuum, or cold, calls nothing out.
        /// </summary>
        private static string Trouble(Seen before, Seen now, out string detail)
        {
            detail = null;
            if (now.Fires > before.Fires) { detail = "fires burning aboard: " + before.Fires + " at the last look, " + now.Fires + " now"; return "fire aboard"; }
            double minutes = (now.Epoch - before.Epoch) / 60.0;
            // Air gone from the rooms, less what went into the tanks. A room that stays in vacuum adds nothing
            // either time, so a steady vacuum never calls anything out.
            double lost = (before.Air - now.Air) - Math.Max(0.0, now.Stored - before.Stored);
            if (before.Air > 1.0 && minutes > 0.0 && lost / before.Air / minutes > Plugin.LeakRate.Value)
            {
                detail = "air in the rooms " + before.Air.ToString("0") + " to " + now.Air.ToString("0") + " mol, tanks " + before.Stored.ToString("0") + " to " + now.Stored.ToString("0")
                    + " mol, over " + minutes.ToString("0.0") + " min: " + (lost / before.Air / minutes * 100.0).ToString("0.00") + "% a minute against the limit of " + (Plugin.LeakRate.Value * 100.0).ToString("0.00") + "%";
                return "we are losing air";
            }
            return null;
        }

        // ---- the watch in a fast-forward ----

        private class CallOut { public Ship Ship; public CondOwner Watcher; public string What, Detail; public double Epoch; public int Hour; public bool Air; }
        private static CallOut pending;
        private static CondTrigger skipNavs;

        /// <summary>
        /// Who keeps the watch in this hour of a fast-forward (0 = the first), or null. The same people who take
        /// the watch in play (your crew, and your own character if they take duties), on a work hour by the
        /// roster the skip screen uses, not asleep by the long-rest plan, with a nav console aboard to sit at.
        /// While the watch teaches piloting, someone still learning it takes the watch ahead of a qualified pilot.
        /// </summary>
        internal static CondOwner SkipWatcher(Ship ship, int hour)
        {
            CondOwner first = null;
            if (ship == null || !Plugin.Enabled.Value || !Plugin.Watch.Value) return null;
            if (skipNavs == null) skipNavs = new CondTrigger("BwSkipNavs", new[] { "IsNavStation", "IsInstalled" }, new[] { "IsOff" }, null, null);
            List<CondOwner> stations = ship.GetCOs(skipNavs, true, false, false);
            if (stations == null || stations.Count == 0) return null;
            int now = StarSystem.nUTCHour;
            foreach (CondOwner co in ship.GetPeople(false))
            {
                if (co == null || co.bDestroyed || !co.bAlive || co.ship != ship || co.Company == null) continue;
                bool takesDuties = Duties.Ours(co) || (co == CrewSim.coPlayer && Plugin.Player.Value && !co.HasCond("IsAIManual"));
                if (!takesDuties) continue;
                if (!Routine.Stands(co)) continue;                 // WATCH NO on the routine sheet
                if (co.HasCond("Sleeping") || co.HasCond("SleepingComfortable") || co.HasCond("SleepingMedical")) continue;
                JsonShift shift = co.Company.GetShift(now + hour, co);        // as the skip screen asks: the game wraps its own day
                if (shift == null || shift.nID != 2) continue;
                LongRest.Plan plan;
                if (LongRest.Plans.TryGetValue(co, out plan) && plan != null && plan.Hours != null && hour < plan.Hours.Length && plan.Hours[hour] == "Sleep") continue;
                if (!Piloting.Teaching() || Piloting.Learner(co)) return co;
                if (first == null) first = co;
            }
            return first;
        }

        /// <summary>
        /// Works out where a fast-forward of this many hours stops. Each hour is worked through (by Ad Aspera Per
        /// Ostra, if installed) and, if the watch is kept in it, checked for trouble. Returns the hours to skip:
        /// all of them, or up to and including the first hour in which the watch saw something.
        /// </summary>
        internal static int SkipHours(Ship ship, int hours)
        {
            pending = null;
            if (ship == null || hours <= 0) return hours;
            Seen start = Look(ship, StarSystem.fEpoch);
            int stop = hours;
            Func<int, string, bool> afterHour = (h, found) =>
            {
                CondOwner w = SkipWatcher(ship, h - 1);
                if (w == null) return false;
                string detail;
                string what = Trouble(start, Look(ship, start.Epoch + h * 3600.0), out detail);
                bool air = what != null;                 // fire or air being lost: an air emergency
                // What Ad Aspera Per Ostra saw (a room too hot or too cold, a device broken down or shut down in
                // the heat) is for attention only.
                if (what == null && !string.IsNullOrEmpty(found)) Split(found, out what, out detail);
                if (what == null) return false;
                stop = h;
                pending = new CallOut { Ship = ship, Watcher = w, What = what, Detail = detail, Epoch = StarSystem.fEpoch + h * 3600.0, Hour = h, Air = air };
                return true;
            };
            // Ad Aspera Per Ostra works through the hours itself and asks after each one. Found by name, so
            // neither mod needs the other: AdAspera.TimeSkip.Run(Ship, int, Func<int, string, bool>) returns
            // the hours it worked through, or -1 if it did none, in which case the watch looks on its own.
            int worked = -1;
            try
            {
                Type link = AccessTools.TypeByName("AdAspera.TimeSkip");
                MethodInfo run = link != null ? link.GetMethod("Run", BindingFlags.Public | BindingFlags.Static, null,
                    new[] { typeof(Ship), typeof(int), typeof(Func<int, string, bool>) }, null) : null;
                if (run != null) worked = Convert.ToInt32(run.Invoke(null, new object[] { ship, hours, afterHour }));
            }
            catch (Exception e) { Plugin.Once("Asking Ad Aspera Per Ostra to work through the skip failed", e); worked = -1; }
            if (worked < 0)
                for (int h = 1; h <= hours; h++)
                    if (afterHour(h, null)) break;
            return Math.Max(1, Math.Min(hours, stop));
        }

        internal static void Forget() { pending = null; }

        /// <summary>What stopped the skip, for the log: the call-out, what was seen, the hour and who was on watch.</summary>
        internal static string PendingCause()
        {
            CallOut c = pending;
            if (c == null) return "no cause recorded";
            return "in hour " + c.Hour + " " + (c.Watcher != null ? c.Watcher.strName : "nobody") + " on watch saw (" + (c.Air ? "air emergency" : "attention call-out") + "): " + c.What
                + (string.IsNullOrEmpty(c.Detail) ? "" : " (" + c.Detail + ")");
        }

        /// <summary>Once a stopped fast-forward is over, the watchkeeper calls out what they saw.</summary>
        internal static void CallOutAfterSkip()
        {
            if (pending == null || LongRest.Active()) return;
            CallOut c = pending;
            pending = null;
            if (StarSystem.fEpoch < c.Epoch - 60.0) return;         // the skip did not run after all
            Raise(c.Ship, c.What, c.Watcher, (string.IsNullOrEmpty(c.Detail) ? "" : c.Detail + "; ") + "seen in hour " + c.Hour + " of the skip", c.Air);
        }
    }

    /// <summary>
    /// Piloting learned on watch. Watchstanding is mostly waiting, and the nav console can run a simulator, so
    /// anyone of yours who lacks the piloting skill learns it by standing watch, the way real crews qualify: hours
    /// logged on watch, under instruction when they can be. An hour actually spent on watch counts in full if a
    /// qualified pilot of the same company is aboard, on duty and awake at the same time; otherwise it counts at
    /// the simulator rate. At the configured number of counted hours they gain the skill.
    ///
    /// Progress is shown as the stock game shows study toward a skill: a hidden training stat holding the
    /// percentage, and a "Training: Spaceship Piloting n%" status line that steps up through the same bands as
    /// "Training: Spaceship Engineering". The game has those for the studied skills only, so they are made here
    /// from the Spaceship Engineering ones. Completing it applies what the stock 100% step applies: the 100% line
    /// and the skill itself, with the skill's own effect on the piloting stat.
    /// </summary>
    internal static class Piloting
    {
        internal const string Skill = "SkillOpsSpaceship", Stat = "StatTrainingOpsSpaceship", Band = "DcTrainingOpsSpaceship";
        internal const string Taught = "StatAsPilotTaught", Sim = "StatAsPilotSim";      // watch hours stood each way, for the log
        private const string Like = "EngSpaceship";
        // The stock training bands: the line shown from each percentage up.
        private static readonly string[] Steps = { "", "01", "05", "10", "25", "50", "75", "85", "90", "95", "98", "99" };
        private static readonly double[] From = { 0.00027, 1, 5, 10, 25, 50, 75, 85, 90, 95, 98, 99 };
        private static bool made;
        private static readonly Dictionary<CondOwner, double> Since = new Dictionary<CondOwner, double>();   // on watch -> last counted, game time
        private static readonly Dictionary<CondOwner, int> Noted = new Dictionary<CondOwner, int>();        // last 25 counted hours logged

        private static JsonCond Copy(JsonCond of) { return (JsonCond)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(of, null); }

        internal static void Make()
        {
            if (made || DataHandler.dictConds == null) return;
            try
            {
                JsonCond stat;
                if (!DataHandler.dictConds.TryGetValue("StatTraining" + Like, out stat) || stat == null) return;
                List<KeyValuePair<string, JsonCond>> lines = new List<KeyValuePair<string, JsonCond>>();
                List<string> steps = new List<string>(Steps) { "100" };
                foreach (string step in steps)
                {
                    JsonCond like;
                    if (!DataHandler.dictConds.TryGetValue("DcTraining" + Like + step, out like) || like == null) return;
                    string pct = step == "" ? "0" : step.TrimStart('0');
                    JsonCond c = Copy(like);
                    Traverse t = Traverse.Create(c);
                    t.Property("strName").SetValue(Band + step);
                    t.Property("strNameFriendly").SetValue("Training: Spaceship Piloting " + pct + "%");
                    string desc = step == "" ? "[us] [is] training to become skilled in spaceship piloting."
                        : step == "100" ? "Well done! [us] [has] completed training Spaceship Piloting to 100%!"
                        : "[us] [has] trained Spaceship Piloting over " + pct + "%.";
                    t.Property("strDesc").SetValue(desc);
                    t.Property("strTrackCond").SetValue(Stat);
                    lines.Add(new KeyValuePair<string, JsonCond>(Band + step, c));
                }
                foreach (KeyValuePair<string, JsonCond> kv in lines) { DataHandler.dictConds[kv.Key] = kv.Value; Words.Parse(kv.Value, kv.Value.strDesc); Known.Show("DcTraining" + Like + kv.Key.Substring(Band.Length), kv.Key); }
                Hidden(stat, Stat, "Training: Spaceship Piloting", "The amount of training progress [us] [has] made to learn spaceship piloting.");
                Hidden(stat, Taught, "Watch Hours Under Instruction", "Hours [us] [has] stood watch with a pilot on duty to teach [us].");
                Hidden(stat, Sim, "Watch Hours on the Simulator", "Hours [us] [has] stood watch practising on the nav console's simulator.");
                made = true;
                Plugin.Log.LogInfo("Defined piloting training on watch.");
            }
            catch (Exception e) { Plugin.Once("Defining piloting training failed", e); }
        }

        private static void Hidden(JsonCond like, string name, string friendly, string desc)
        {
            JsonCond c = Copy(like);
            Traverse t = Traverse.Create(c);
            t.Property("strName").SetValue(name);
            t.Property("strNameFriendly").SetValue(friendly);
            t.Property("strDesc").SetValue(desc);
            t.Property("nDisplaySelf").SetValue(0);
            t.Property("nDisplayOther").SetValue(0);
            DataHandler.dictConds[name] = c;
        }

        /// <summary>The watch is teaching piloting at all.</summary>
        internal static bool Teaching()
        {
            return made && Plugin.Enabled.Value && Plugin.Watch.Value && Plugin.TeachesPiloting.Value;
        }

        /// <summary>Still has piloting to learn.</summary>
        internal static bool Learner(CondOwner co)
        {
            return co != null && !co.bDestroyed && co.bAlive && co.HasCond("IsHuman") && !co.HasCond(Skill);
        }

        private static bool Asleep(CondOwner co)
        {
            return co.HasCond("Sleeping") || co.HasCond("SleepingComfortable") || co.HasCond("SleepingMedical") || co.HasCond("Unconscious");
        }

        /// <summary>Someone else of the trainee's company with the skill, aboard the same ship.</summary>
        private static bool Qualified(CondOwner co, CondOwner trainee, Ship ship)
        {
            return co != null && co != trainee && !co.bDestroyed && co.bAlive && co.ship == ship && co.HasCond("IsHuman")
                && co.Company != null && co.Company == trainee.Company && co.HasCond(Skill);
        }

        /// <summary>
        /// In play: a pilot is there to teach. Crew must be on a work hour by their roster (the game's
        /// IsShiftWork) and awake. Your own character keeps no roster the mod reads in play, so they teach
        /// whenever they are aboard and awake.
        /// </summary>
        private static bool Instructed(CondOwner trainee, Ship ship)
        {
            foreach (CondOwner co in ship.GetPeople(false))
            {
                if (!Qualified(co, trainee, ship) || Asleep(co)) continue;
                if (co == CrewSim.coPlayer || co.HasCond("IsShiftWork")) return true;
            }
            return false;
        }

        /// <summary>
        /// In an hour of a long rest (0 = the first): a pilot is there to teach. Awake as the rest begins and not
        /// asleep in that hour by the long-rest plan, as the watchkeeper is judged; crew also on a work hour by the
        /// roster the skip screen uses. Your own character needs only to be awake.
        /// </summary>
        private static bool InstructedInHour(CondOwner trainee, Ship ship, int hour)
        {
            int now = StarSystem.nUTCHour;
            foreach (CondOwner co in ship.GetPeople(false))
            {
                if (!Qualified(co, trainee, ship) || Asleep(co)) continue;
                LongRest.Plan plan;
                if (LongRest.Plans.TryGetValue(co, out plan) && plan != null && plan.Hours != null && hour < plan.Hours.Length && plan.Hours[hour] == "Sleep") continue;
                if (co == CrewSim.coPlayer) return true;
                if (co.Company == null) continue;
                JsonShift shift = co.Company.GetShift(now + hour, co);        // as the skip screen asks
                if (shift != null && shift.nID == 2) return true;
            }
            return false;
        }

        /// <summary>Live play: whoever is on watch now has the time since the last look counted.</summary>
        internal static void Sweep()
        {
            if (!Teaching() || LongRest.Active()) { Since.Clear(); return; }
            double epoch = StarSystem.fEpoch;
            HashSet<CondOwner> seen = new HashSet<CondOwner>();
            foreach (Ship ship in new List<Ship>(Duties.Watchers.Keys))
            {
                if (ship == null || ship.bDestroyed) continue;
                CondOwner w = Watchkeeping.Watcher(ship);
                if (w == null || !Learner(w)) continue;
                Interaction now = w.GetInteractionCurrent();
                if (now == null || now.strName != Duties.WatchIa) continue;      // walking there, or between stints: not yet on watch
                seen.Add(w);
                double last;
                if (!Since.TryGetValue(w, out last) || epoch < last || epoch - last > 1800.0) { Since[w] = epoch; continue; }   // a gap is not watch time
                double hours = (epoch - last) / 3600.0;
                if (hours <= 0.0) continue;
                Since[w] = epoch;
                Credit(w, hours, Instructed(w, ship));
            }
            foreach (CondOwner co in new List<CondOwner>(Since.Keys)) if (!seen.Contains(co)) Since.Remove(co);
        }

        /// <summary>A long rest of this many hours: each hour's watchkeeper, if still learning, has the hour counted.</summary>
        internal static void CreditSkip(Ship ship, int hours)
        {
            Since.Clear();
            if (!Teaching() || ship == null || hours <= 0) return;
            Dictionary<CondOwner, int[]> tally = new Dictionary<CondOwner, int[]>();      // person -> { instructed, simulator }
            for (int h = 0; h < hours; h++)
            {
                CondOwner w = Watchkeeping.SkipWatcher(ship, h);
                if (w == null || !Learner(w)) continue;
                int[] t;
                if (!tally.TryGetValue(w, out t)) tally[w] = t = new int[2];
                t[InstructedInHour(w, ship, h) ? 0 : 1]++;
            }
            foreach (KeyValuePair<CondOwner, int[]> kv in tally)
            {
                if (kv.Value[0] > 0) Credit(kv.Key, kv.Value[0], true);
                if (kv.Value[1] > 0) Credit(kv.Key, kv.Value[1], false);
            }
        }

        /// <summary>Counts hours on watch toward the skill, and grants it when the hours are made up.</summary>
        internal static void Credit(CondOwner co, double hours, bool taught)
        {
            if (!Teaching() || !Learner(co) || hours <= 0.0) return;
            double rate = taught ? 1.0 : Math.Max(0.0, Math.Min(1.0, (double)Plugin.SimulatorRate.Value));
            double need = Math.Max(1.0, (double)Plugin.PilotingHours.Value);
            co.AddCondAmount(taught ? Taught : Sim, hours);
            double counted = hours * rate;
            if (counted <= 0.0) return;
            double pct = co.GetCondAmount(Stat) + counted / need * 100.0;
            if (pct >= 100.0) { Qualify(co, need); return; }
            co.SetCondAmount(Stat, pct);
            Show(co, pct);
            int bucket = (int)Math.Floor(pct / 100.0 * need / 25.0);
            int was;
            if (!Noted.TryGetValue(co, out was)) { Noted[co] = bucket; return; }
            if (bucket <= was) return;
            Noted[co] = bucket;
            Plugin.Log.LogInfo(co.strNameFriendly + " has " + (pct / 100.0 * need).ToString("0") + " of " + need.ToString("0") + " counted hour(s) toward piloting ("
                + co.GetCondAmount(Taught).ToString("0.#") + " h on watch under instruction, " + co.GetCondAmount(Sim).ToString("0.#") + " h on the simulator).");
        }

        /// <summary>The one training line for this percentage, as the stock bands step.</summary>
        private static void Show(CondOwner co, double pct)
        {
            int at = -1;
            for (int i = 0; i < From.Length; i++) if (pct >= From[i]) at = i;
            for (int i = 0; i < Steps.Length; i++)
            {
                string name = Band + Steps[i];
                bool has = co.GetCondAmount(name) > 0.0;
                if (i != at && has) co.ZeroCondAmount(name);
            }
            if (at >= 0 && co.GetCondAmount(Band + Steps[at]) <= 0.0) co.AddCondAmount(Band + Steps[at], 1.0);
        }

        /// <summary>What the stock 100% step applies: the 100% line and the skill. The counters are then cleared.</summary>
        private static void Qualify(CondOwner co, double need)
        {
            double taught = co.GetCondAmount(Taught), sim = co.GetCondAmount(Sim);
            foreach (string step in Steps) if (co.GetCondAmount(Band + step) > 0.0) co.ZeroCondAmount(Band + step);
            co.AddCondAmount(Band + "100", 1.0);
            co.AddCondAmount(Skill, 1.0);
            co.ZeroCondAmount(Stat);
            co.ZeroCondAmount(Taught);
            co.ZeroCondAmount(Sim);
            Noted.Remove(co);
            Since.Remove(co);
            Plugin.Log.LogInfo(co.strNameFriendly + " is now a qualified pilot after " + (taught + sim).ToString("0.#") + " h on watch: "
                + taught.ToString("0.#") + " h under instruction, " + sim.ToString("0.#") + " h on the simulator (" + need.ToString("0") + " counted hours needed).");
        }
    }

    /// <summary>
    /// The watch in a fast-forward. As the skip starts, and before the game moves the clock, the hours are
    /// worked through one by one (see Watchkeeping.SkipHours). If the watch sees trouble in an hour it is kept,
    /// the skip is cut to end there: the screen's rows are planned again for the shorter skip and its length is
    /// set before the game uses it, so everything the game does at the end of a skip (needs, pay, the one roll
    /// for sudden death and for a random event per person) happens once, for the hours actually skipped. Any
    /// fault leaves the skip as it was. Runs before Ad Aspera Per Ostra's own skip hook, which then sees the
    /// skip already worked through.
    /// </summary>
    [HarmonyPatch(typeof(GUIFFWD), "FFWD")]
    internal static class SkipWatch
    {
        private static readonly FieldInfo TimeDelta = AccessTools.Field(typeof(GUIFFWD), "fTimeDelta");
        private static readonly FieldInfo Rows = AccessTools.Field(typeof(GUIFFWD), "tfCrew");

        [HarmonyPriority(Priority.High)]
        private static void Prefix(GUIFFWD __instance)
        {
            try
            {
                if (!Plugin.Enabled.Value || TimeDelta == null || Rows == null || __instance == null || __instance.COSelf == null) return;
                int hours = Mathf.RoundToInt((float)TimeDelta.GetValue(__instance) / 3600f);
                LongRest.SkipStart(hours);
                Ship ship = __instance.COSelf.ship;
                int ran = Cut(__instance, ship, hours);
                // The hours actually skipped, each with its watchkeeper, count toward piloting.
                try { Piloting.CreditSkip(ship, ran); }
                catch (Exception e) { Plugin.Once("Counting watch hours toward piloting in the long rest failed", e); }
                // And their reading on watch, if they had a book to hand.
                try { Reading.CreditSkip(ship, ran); }
                catch (Exception e) { Plugin.Once("Counting reading on watch in the long rest failed", e); }
            }
            catch (Exception e) { Plugin.Once("The watch in a long rest failed", e); }
        }

        /// <summary>Cuts the skip short if the watch sees trouble. Returns the hours that will be skipped.</summary>
        private static int Cut(GUIFFWD __instance, Ship ship, int hours)
        {
            try
            {
                if (!Plugin.InterruptsSkip.Value || !Plugin.Watch.Value) return hours;
                int stop = Watchkeeping.SkipHours(ship, hours);
                if (stop >= hours || stop < 1) return hours;
                Transform rows = Rows.GetValue(__instance) as Transform;
                if (rows == null) return hours;
                List<GUIFFWDRow> list = new List<GUIFFWDRow>();
                foreach (Transform t in rows) { GUIFFWDRow row = t != null ? t.GetComponent<GUIFFWDRow>() : null; if (row != null && row.CO != null) list.Add(row); }
                int changed = 0;
                try
                {
                    foreach (GUIFFWDRow row in list) { row.SetCrew(row.CO, stop); changed++; }
                    TimeDelta.SetValue(__instance, GUIFFWD.FFWDTIMEUNIT * stop);
                    LongRest.SkipStart(stop);
                    Plugin.Log.LogInfo("The watch stopped the long rest after " + stop + " of " + hours + " hour(s): " + Watchkeeping.PendingCause() + ".");
                    return stop;
                }
                catch (Exception e)
                {
                    Plugin.Once("Cutting the long rest short failed; it runs its full length", e);
                    Watchkeeping.Forget();
                    for (int i = 0; i < changed; i++) try { list[i].SetCrew(list[i].CO, hours); } catch (Exception) { }
                    try { TimeDelta.SetValue(__instance, GUIFFWD.FFWDTIMEUNIT * hours); } catch (Exception) { }
                    LongRest.SkipStart(hours);
                    return hours;
                }
            }
            catch (Exception e) { Plugin.Once("Cutting the long rest short failed", e); }
            return hours;
        }
    }
}

namespace AbleSpacer
{
    /// <summary>
    /// Long rests (fast-forward). The game catches up everyone's needs over the skipped hours in one
    /// go, but the only things anyone does in that time are sleep, study and exercise, and those only
    /// if they were already at it when the rest began, and then for every hour of it. Nobody eats or
    /// drinks. Here each person's hours are planned in short blocks by their roster: on work hours
    /// they exercise (up to an hour a day, if their muscles are wasting and a machine is free) and
    /// study what the ship needs; on free hours they may exercise; asleep, nothing. The plan shows
    /// in each hour on the screen and is paid out by the time actually spent. And once their needs
    /// have caught up, they eat and drink from the ship's stores.
    /// </summary>
    internal static class LongRest
    {
        internal class Plan
        {
            public string Subject;                 // what they study, or null
            public string OwnSubject;              // their ambition, when it is a skill the ship has the means for
            public int OwnBlocks;
            public string Gear;                    // "Treadmill" / "StrengthTrainer", or null
            public int StudyBlocks, ExerciseBlocks, UpkeepBlocks, NapHours, SleptOnWork, Showers, ExerciseLastDay = -1;
            public double HygieneEnd = -1.0;
            public bool Bed, Slept, Abed;
            public bool Asleep;                           // already asleep as the rest began
            public double Body = -1.0, Mind = -1.0;       // reserves at the end of the rest
            public double G, WastingRate;                 // weight underfoot through the rest; the game's hourly wasting for them
            public int Span;                              // hours rested
            public bool Bonus, OwnBonus;                  // book and terminal together for Subject / OwnSubject (Study on)
            public int WatchHours, ReadHours;             // hours they keep the watch; of those, hours they read on it
            public string ReadSubject;                    // what they read on watch, or null
            public readonly HashSet<CondOwner> Claimed = new HashSet<CondOwner>();   // the terminal and book their bonus uses
            public readonly HashSet<int> Booked = new HashSet<int>();     // exercise slots, hour * 8 + block
            public string[] Hours;
        }

        internal static readonly Dictionary<CondOwner, Plan> Plans = new Dictionary<CondOwner, Plan>();
        private static CondTrigger hungry, thirsty, food, water, gear;
        private static readonly System.Reflection.MethodInfo ActiveGetter = AccessTools.PropertyGetter(typeof(GUIFFWD), "Active");
        private static readonly System.Reflection.MethodInfo Scaled = AccessTools.Method(typeof(Interaction), "ApplyLootCT");
        private static readonly System.Reflection.FieldInfo HourCells = AccessTools.Field(typeof(GUIFFWDRow), "aHours");

        internal static bool Active()
        {
            try { return ActiveGetter != null && (bool)ActiveGetter.Invoke(null, null); }
            catch { return false; }
        }

        internal static bool Ours(CondOwner co)
        {
            CondOwner player = CrewSim.coPlayer;
            if (co == null || player == null || !co.HasCond("IsHuman") || co.HasCond("IsDead")) return false;
            if (co.ship == null || co.ship.strRegID == null || !player.OwnsShip(co.ship.strRegID)) return false;
            return co == player || (co.Company != null && co.Company == player.Company);
        }

        private static int BlocksPerHour() { return Plugin.RestBlock.Value <= 15 ? 4 : 2; }

        /// <summary>The same answer every time for the same person, hour and block, so the plan does not flicker as the slider moves.</summary>
        private static bool Slacks(CondOwner co, int hour, int block)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in co.strID ?? "") h = h * 31 + c;
                h = h * 31 + hour * 8 + block;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0x7fffffff) % 1000 < (int)(Plugin.SlackChance.Value * 1000f);
            }
        }

        /// <summary>Works out what this person does in each hour of a rest this long.</summary>
        internal static double RepairPerHour { get { return Plugin.UpkeepRate.Value; } }
        internal static readonly Dictionary<Ship, double> UpkeepDone = new Dictionary<Ship, double>();     // hours, awaiting payout
        private static CondTrigger damaged, beds;

        /// <summary>Installed parts that are worn, worst first.</summary>
        private static List<CondOwner> Worn(Ship ship)
        {
            if (damaged == null) damaged = new CondTrigger("BwDamaged", new[] { "StatDamage", "IsInstalled" }, null, null, null);
            List<CondOwner> worn = new List<CondOwner>();
            foreach (CondOwner part in ship.GetCOs(damaged, true, false, true))
                if (part != null && !part.GetIsLikeNew() && part.GetCondAmount("StatDamage") > 0.0) worn.Add(part);
            worn.Sort((a, b) => a.GetDamageState().CompareTo(b.GetDamageState()));
            return worn;
        }

        /// <summary>Damage on the ship that maintenance would go to.</summary>
        private static double Damage(Ship ship)
        {
            double total = 0.0;
            foreach (CondOwner part in Worn(ship)) total += part.GetCondAmount("StatDamage");
            return total;
        }

        /// <summary>The long rest's repairs: what the planned maintenance hours cover, and no more.</summary>
        internal static string Repair(Ship ship)
        {
            double hours;
            UpkeepDone.TryGetValue(ship, out hours);
            UpkeepDone.Remove(ship);
            double budget = hours * RepairPerHour, spent = 0.0;
            int parts = 0;
            if (budget > 0.0)
                foreach (CondOwner part in Worn(ship))
                {
                    if (budget <= 0.0) break;
                    double d = part.GetCondAmount("StatDamage");
                    double fix = Math.Min(d, budget);
                    if (fix >= d) part.ZeroCondAmount("StatDamage"); else part.AddCondAmount("StatDamage", -fix);
                    budget -= fix; spent += fix; parts++;
                    if (part.Item != null) part.Item.VisualizeOverlays(false);
                }
            if (parts == 0) return "No repairs done.";
            return "Repaired " + spent.ToString("0.#") + " damage on " + parts + " parts in " + hours.ToString("0.#") + " hours of maintenance.";
        }

        internal static Plan Make(CondOwner co, int hours, string already)
        {
            Plans.Remove(co);
            if (!Plugin.RestPlan.Value || !Ours(co) || co.Company == null || hours <= 0) return null;
            Plan plan = new Plan { Hours = new string[hours] };
            int per = BlocksPerHour(), minutes = 60 / per;

            if (Plugin.Study.Value)
            {
                // What they were already studying, if anything; otherwise what the ship needs.
                if (already != null && !Duties.Skilled(co, already)) plan.Subject = already;
                else { CondOwner material; plan.Subject = Duties.Choose(co, out material); }
            }
            int machines = 0;
            if (Plugin.Exercise.Value && Plugin.ExerciseHours.Value > 0f)
            {
                if (gear == null) gear = new CondTrigger("BwGear", new[] { "IsExerciseGear", "IsInstalled" }, new[] { "IsDamaged" }, null, null);
                foreach (CondOwner g in co.ship.GetCOs(gear, true, false, false))
                {
                    if (g == null || g.strCODef == null) continue;
                    machines++;
                    if (plan.Gear == null) plan.Gear = g.strCODef.IndexOf("Treadmill", StringComparison.Ordinal) >= 0 ? "Treadmill" : "StrengthTrainer";
                }
            }
            // FIT or STRONG on the routine sheet: their machine, and TrainingHours more a day on it.
            string track = plan.Gear != null ? Routine.TrackMachine(co) : null;
            if (track != null) plan.Gear = track;
            int trainQuota = track != null ? Mathf.RoundToInt((float)Routine.Extra(co) * per) : 0;
            int exerciseQuota = Mathf.RoundToInt(Plugin.ExerciseHours.Value * per);
            // Repairs still to be covered once the others' planned maintenance is counted.
            double repairs = Damage(co.ship);
            foreach (KeyValuePair<CondOwner, Plan> other in Plans)
                if (other.Key != null && other.Key.ship == co.ship) repairs -= other.Value.UpkeepBlocks * RepairPerHour / per;

            int now = StarSystem.nUTCHour;
            // Your own character with no work hours on the roster: their first eight waking hours a day count as work.
            bool noRoster = false;
            if (co == CrewSim.coPlayer && Plugin.Player.Value)
            {
                noRoster = true;
                for (int h = 0; h < 24; h++)
                {
                    JsonShift js = co.Company.GetShift(h, co);
                    if (js != null && js.nID == 2) { noRoster = false; break; }
                }
            }
            int workedToday = 0;
            // Naps, for anyone the roster gives no sleep: hours awake run up by one an hour and sleep takes them off.
            bool naps = Plugin.Naps.Value, napping = false;
            if (naps)
                for (int h = 0; h < 24; h++)
                {
                    JsonShift js = co.Company.GetShift(h, co);
                    if (js != null && js.nID == 1) { naps = false; break; }
                }
            double awake = co.GetCondAmount("StatSleep");
            // Already asleep as the rest begins: the game counts their sleep itself, every hour. Leave it to it.
            bool asleep = co.HasCond("Sleeping") || co.HasCond("SleepingComfortable") || co.HasCond("SleepingMedical");
            if (asleep) naps = false;
            plan.Asleep = asleep;
            {
                if (beds == null) beds = new CondTrigger("BwBeds", new[] { "IsInstalled" }, new[] { "IsDamaged" }, null, null);
                foreach (CondOwner b in co.ship.GetCOs(beds, true, false, false))
                    if (b != null && b.strCODef != null && b.strCODef.IndexOf("Bed", StringComparison.Ordinal) >= 0) { plan.Bed = true; break; }
            }
            double perNap = plan.Bed ? 3.75 : 3.5;
            double body, mind;
            Reserves.Get(co, out body, out mind);
            bool reserves = Plugin.ReservesOn.Value;
            int exerciseToday = 0, day = -1, exDay = -1;
            bool abed = false, going = false;
            double atro = Exercised.Atrophy(co), atroRate = 0.1 * Math.Max(0.0, co.GetCondAmount("StatAtrophyRate"));
            plan.G = Weight.G(co); plan.WastingRate = atroRate; plan.Span = hours;
            atroRate *= Weight.Wasting(plan.G);
            double offLoad = Weight.RecoverPerG * Weight.Over(plan.G);
            bool training = Exercised.Training(co, plan.Gear);
            string told = Ambition.Directive(co);
            // FIT or STRONG trains in work hours too, as in play, where idle duty time is handed it.
            bool ordered = plan.Gear != null && (Ambition.Machine(told) == plan.Gear || track != null);
            if (Plugin.Study.Value)
            {
                // Orders come first on shift. Their own time goes to their ambition, or to the orders if they are the sort to.
                string own = Ambition.Skill(Ambition.Get(co)), toldSkill = Ambition.Skill(told);
                bool canTold = toldSkill != null && Duties.Material(co, toldSkill), canOwn = own != null && Duties.Material(co, own);
                if (canTold) plan.Subject = toldSkill;
                plan.OwnSubject = canTold && (Ambition.Heed(co) >= 0.5 || !canOwn) ? toldSkill : canOwn ? own : null;
                // The routine sheet: STUDY NONE plans no study of the mod's choosing (a subject they were already
                // studying as the rest began carries on through work hours); a STUDY subject with material aboard is
                // studied on shift and in their own time, ahead of ambition and standing orders.
                if (Routine.NoStudy(co)) { if (plan.Subject != already) plan.Subject = null; plan.OwnSubject = null; }
                else
                {
                    string target = Routine.Target(co);
                    if (target != null && Duties.Material(co, target))
                    {
                        if (already == null || Duties.Skilled(co, already)) plan.Subject = target;
                        plan.OwnSubject = target;
                    }
                }
            }
            // Book and terminal together, as in play: only if both are aboard for that subject at the start, and not
            // already taken by someone planned before them (one student to a terminal, one reader to a book).
            if (School.Active)
            {
                plan.Bonus = plan.Subject != null && BothAboard(co, plan.Subject, plan);
                plan.OwnBonus = plan.OwnSubject != null && (plan.OwnSubject == plan.Subject ? plan.Bonus : BothAboard(co, plan.OwnSubject, plan));
            }
            // Reading on watch: the subject they would read, decided as the rest begins (Reading.CreditSkip pays it).
            plan.ReadSubject = Reading.SkipSubject(co);
            // The mind's Frazzled hold, as in play: study stops below StudyFloor and starts again only from StudyStart;
            // a session already under way carries on until the floor.
            bool frazzled = reserves && (co.GetCondAmount("BwMindSpent") > 0.0 || mind < Reserves.StudyFloor);
            bool studying = already != null && !frazzled;
            // In the table now, so the watch for each hour can be worked out with this plan's sleep in it.
            Plans[co] = plan;
            for (int h = 0; h < hours; h++)
            {
                if (h / 24 != day) { day = h / 24; workedToday = 0; }
                if ((now + h) / 24 != exDay)
                {
                    exerciseToday = exDay < 0 ? Mathf.RoundToInt((float)(Exercised.Today(co) * per)) : 0;
                    exDay = (now + h) / 24;
                }
                atro = Math.Max(0.0, atro + atroRate - offLoad);
                JsonShift shift = co.Company.GetShift((now + h) % 25, co);       // the game's day has 25 hours (0 to 24), as the skip screen counts them
                int kind = shift != null ? shift.nID : 0;          // 0 free, 1 sleep, 2 work
                // Asleep through an hour the roster calls work: the game still charges them the hour's work.
                if (asleep) { plan.Slept = true; if (kind == 2) plan.SleptOnWork++; Reserves.Step(ref body, ref mind, Reserves.Doing.Sleep, 1.0, co); studying = false; continue; }
                if (naps)
                {
                    if (!napping && ((h == 0 && hours >= 4 && awake >= 12.0) || awake >= 16.0)) napping = true;
                    if (napping)
                    {
                        awake -= perNap;
                        plan.NapHours++; plan.Slept = true;
                        if (kind == 2) plan.SleptOnWork++;
                        plan.Hours[h] = "Sleep";
                        if (awake <= 0.0) { awake = 0.0; napping = false; }
                        Reserves.Step(ref body, ref mind, Reserves.Doing.Sleep, 1.0, co);
                        studying = false;
                        continue;
                    }
                }
                if (kind == 1)
                {
                    // A sleep hour on the roster. The game takes 3.5 hours off their tiredness for it whatever
                    // they do, so nothing more is paid here: this only says how they spend it. Up eight hours or
                    // more, they turn in and stay in until rested; otherwise it is their own time.
                    if (!abed && awake >= 8.0) abed = true;
                    awake = Math.Max(0.0, awake - 3.5);
                    if (abed)
                    {
                        plan.Slept = true;
                        plan.Hours[h] = "Sleep";
                        Reserves.Step(ref body, ref mind, Reserves.Doing.Sleep, 1.0, co);
                        studying = false;
                        if (awake <= 0.0) abed = false;
                        continue;
                    }
                    kind = 0;                                       // not sleepy: off duty
                }
                else { abed = false; awake += 1.0; }
                if (noRoster && kind == 0 && workedToday < 8) { kind = 2; workedToday++; }
                // Their hour on watch: on duty with no work, nothing else planned (no maintenance, study or exercise).
                // The watch's own drain on the mind, and reading on it at WatchReadingRate if they have their book
                // and are not frazzled; the training for the reading is paid by Reading.CreditSkip.
                if (Watchkeeping.SkipWatcher(co.ship, h) == co)
                {
                    if (reserves) { if (mind < Reserves.StudyFloor) frazzled = true; else if (mind >= Reserves.StudyStart) frazzled = false; }
                    bool reads = plan.ReadSubject != null && !frazzled;
                    Reserves.Step(ref body, ref mind, Reserves.Doing.Watch, 1.0, co);
                    if (reads)
                    {
                        plan.ReadHours++;
                        mind = Math.Max(0.0, mind - 100.0 / Math.Max(1f, Plugin.StudyHours.Value) * Reading.Share());
                    }
                    plan.WatchHours++;
                    studying = false;
                    plan.Hours[h] = reads ? "Watch, reading" : "Watch";
                    continue;
                }
                int study = 0, exercise = 0, upkeep = 0, own = 0;
                for (int b = 0; b < per; b++)
                {
                    int slot = h * 8 + b;
                    double span = 1.0 / per;
                    if (reserves) { if (mind < Reserves.StudyFloor) frazzled = true; else if (mind >= Reserves.StudyStart) frazzled = false; }
                    bool canStudy = !reserves || (!frazzled && (studying || mind >= Reserves.StudyStart));
                    studying = false;
                    bool wants = atro >= (going ? Exercised.NeedDone : Exercised.NeedStart) || (training && (kind == 0 || (ordered && kind == 2)) && body >= Reserves.TrainFloor);
                    going = false;
                    if (plan.Gear != null && wants && exerciseToday < exerciseQuota * (atro >= 10.0 ? 2 : 1) + trainQuota && (!reserves || body >= Reserves.ExerciseFloor))
                    {
                        int taken = 0;
                        foreach (KeyValuePair<CondOwner, Plan> other in Plans)
                            if (other.Key != null && other.Key.ship == co.ship && other.Value.Booked.Contains(slot)) taken++;
                        if (taken < machines)
                        {
                            plan.Booked.Add(slot);
                            exercise++; exerciseToday++; going = true;
                            atro = Math.Max(0.0, atro - LiveAtrophyPerHour / per);
                            Reserves.Step(ref body, ref mind, Reserves.Doing.Exercise, span, co);
                            continue;
                        }
                    }
                    bool working = kind == 2 && (co == CrewSim.coPlayer || !Slacks(co, h, b));
                    if (working && repairs > 0.0 && (!reserves || body >= Reserves.LabourFloor))
                    {
                        upkeep++; repairs -= RepairPerHour / per;
                        Reserves.Step(ref body, ref mind, Reserves.Doing.Labour, span, co);
                    }
                    else if (working && plan.Subject != null && canStudy)
                    {
                        study++; studying = true;
                        Reserves.Step(ref body, ref mind, Reserves.Doing.Study, span, co);
                    }
                    else if (kind == 0 && plan.OwnSubject != null && canStudy)
                    {
                        own++; studying = true;
                        Reserves.Step(ref body, ref mind, Reserves.Doing.Study, span, co);
                    }
                    else Reserves.Step(ref body, ref mind, kind == 2 ? Reserves.Doing.Idle : Reserves.Doing.Downtime, span, co);
                }
                plan.StudyBlocks += study;
                plan.OwnBlocks += own;
                study += own;
                plan.UpkeepBlocks += upkeep;
                plan.ExerciseBlocks += exercise;
                plan.ExerciseLastDay = exerciseToday;
                string text = "";
                if (exercise > 0) text = "Exercise " + exercise * minutes + "m";
                if (upkeep > 0) text += (text.Length > 0 ? ", " : "") + "Upkeep " + upkeep * minutes + "m";
                if (study > 0) text += (text.Length > 0 ? ", " : "") + "Study " + study * minutes + "m";
                plan.Hours[h] = text.Length > 0 ? text : (kind == 0 ? "Off duty" : null);
            }
            if (!asleep) Wash(co, plan, hours);
            plan.Body = body; plan.Mind = mind;
            Plans[co] = plan;
            return plan;
        }

        // ---- showers (the Ship's Water mod) ----
        private const double LiveGrimePerHour = 37.0;       // an hour on the machine
        private const double DirtyAt = 48.0;                // the game's "Dirty"
        private static CondTrigger plumbing;
        private static MethodInfo showerLitres;
        private static bool showerLitresLooked;

        /// <summary>What one shower takes from the tanks, as the Ship's Water mod has it set; 6 L if it cannot be asked.</summary>
        private static double ShowerLitres()
        {
            if (!showerLitresLooked)
            {
                showerLitresLooked = true;
                Type balance = AccessTools.TypeByName("ShipsWater.Balance");
                if (balance != null) showerLitres = AccessTools.Method(balance, "ShowerLitres");
            }
            try { if (showerLitres != null) return Convert.ToDouble(showerLitres.Invoke(null, null)); }
            catch (Exception) { }
            return 6.0;
        }

        /// <summary>A shower aboard that is installed, sound and has water behind it, and the litres in the ship's water tanks.</summary>
        private static CondOwner Shower(Ship ship, out double litres)
        {
            litres = 0.0;
            CondOwner shower = null;
            if (plumbing == null) plumbing = new CondTrigger("AsPlumbing", new[] { "IsInstalled" }, new[] { "IsDamaged" }, null, null);
            foreach (CondOwner c in ship.GetCOs(plumbing, true, false, false))
            {
                if (c == null) continue;
                if (c.HasCond("IsShower01") && c.HasCond("IsShowerReady")) shower = c;
                else if (c.HasCond("IsWaterTankSmall") || c.HasCond("IsWaterTankMedium") || c.HasCond("IsWaterTankLarge")) litres += c.GetCondAmount("StatLiqH2O");
            }
            return shower;
        }

        /// <summary>
        /// Walks the plan's hours counting grime, and has them shower when they get dirty: awake, a working
        /// shower aboard, and enough in the tanks that drinking water is not touched. The water itself is
        /// charged by the Ship's Water mod, the same as any shower.
        /// </summary>
        private static void Wash(CondOwner co, Plan plan, int hours)
        {
            if (!Plugin.RestShowers.Value || co.ship == null) return;
            double litres;
            if (Shower(co.ship, out litres) == null) return;
            double each = ShowerLitres();
            int crew = 0, spoken = 0;
            foreach (CondOwner who in co.ship.GetPeople(false)) if (who != null && Ours(who)) crew++;
            foreach (KeyValuePair<CondOwner, Plan> other in Plans)
                if (other.Key != null && other.Key != co && other.Key.ship == co.ship) spoken += other.Value.Showers;
            double keep = Plugin.ShowerReserve.Value * Math.Max(1, crew);
            double grime = co.GetCondAmount("StatHygiene");
            double perHour = 1.0 + (co.HasCond("IsWearingEVASuit") || co.HasCond("IsWearingPressureSuit") ? 0.75 : 0.0);
            for (int h = 0; h < hours && h < plan.Hours.Length; h++)
            {
                string did = plan.Hours[h];
                grime += perHour;
                if (did != null)
                {
                    int at = did.IndexOf("Exercise ", StringComparison.Ordinal);
                    if (at >= 0)
                    {
                        int end = did.IndexOf('m', at);
                        int mins;
                        if (end > at && int.TryParse(did.Substring(at + 9, end - at - 9), out mins)) grime += LiveGrimePerHour * mins / 60.0;
                    }
                }
                if (did == "Sleep" || (did != null && did.StartsWith("Watch", StringComparison.Ordinal)) || grime < DirtyAt) continue;
                if (litres - (spoken + plan.Showers + 1) * each < keep) continue;        // what is left is for drinking
                plan.Showers++;
                grime = 0.0;
                plan.Hours[h] = did == null || did == "Off duty" ? "Shower" : did + ", Shower";
            }
            plan.HygieneEnd = grime;
        }

        /// <summary>
        /// Whether they will be asleep for every hour of this rest by the nap rule (nothing on the roster says
        /// when they sleep, and they are tired enough to start at once and not be done before the end). Returns
        /// the kind of sleep (in a bed or not), or null.
        /// </summary>
        internal static string SleepsThrough(CondOwner co, int hours)
        {
            if (!Plugin.RestPlan.Value || !Plugin.Naps.Value || !Ours(co) || co.Company == null || hours <= 0) return null;
            if (co.HasCond("Sleeping") || co.HasCond("SleepingComfortable") || co.HasCond("SleepingMedical")) return null;
            for (int h = 0; h < 24; h++)
            {
                JsonShift js = co.Company.GetShift(h, co);
                if (js != null && js.nID == 1) return null;
            }
            double awake = co.GetCondAmount("StatSleep");
            if (!((hours >= 4 && awake >= 12.0) || awake >= 16.0)) return null;
            bool bed = false;
            if (beds == null) beds = new CondTrigger("BwBeds", new[] { "IsInstalled" }, new[] { "IsDamaged" }, null, null);
            foreach (CondOwner b in co.ship.GetCOs(beds, true, false, false))
                if (b != null && b.strCODef != null && b.strCODef.IndexOf("Bed", StringComparison.Ordinal) >= 0) { bed = true; break; }
            if (awake - (bed ? 3.75 : 3.5) * (hours - 1) <= 0.0) return null;          // rested before the end: they get up and do things
            return bed ? "SleepingComfortable" : "Sleeping";
        }

        /// <summary>They slept the rest through: afterwards, bed is where they belong.</summary>
        internal static void ToBed(CondOwner co)
        {
            Plan plan;
            if (Plans.TryGetValue(co, out plan)) plan.Abed = true;
        }

        /// <summary>Writes the plan into the row's hour cells, under the shift.</summary>
        internal static void Show(GUIFFWDRow row, Plan plan)
        {
            if (plan == null || HourCells == null) return;
            Array cells = HourCells.GetValue(row) as Array;
            if (cells == null) return;
            for (int h = 0; h < plan.Hours.Length && h < cells.Length; h++)
            {
                if (plan.Hours[h] == null) continue;
                object cell = cells.GetValue(h);
                if (cell == null) continue;
                System.Reflection.PropertyInfo text = cell.GetType().GetProperty("text");
                if (text == null) continue;
                string had = text.GetValue(cell, null) as string ?? "";
                string mine = "<i>" + plan.Hours[h] + "</i>";
                // The cell reads "Idle" under the shift when the game has nothing for the hour: that is where the plan goes.
                text.SetValue(cell, had.IndexOf("<i>Idle</i>", StringComparison.Ordinal) >= 0 ? had.Replace("<i>Idle</i>", mine) : had.TrimEnd('\n') + "\n" + mine + "\n", null);
            }
        }

        /// <summary>The rest has run: pay out the plan by the time spent. Returns a line for the report.</summary>
        internal static string PayOut(CondOwner co)
        {
            Plan plan;
            if (co == null || !Plans.TryGetValue(co, out plan)) return null;
            Plans.Remove(co);
            double bodyBefore, mindBefore;
            Reserves.Get(co, out bodyBefore, out mindBefore);
            if (Plugin.ReservesOn.Value && plan.Body >= 0.0) Reserves.Put(co, plan.Body, plan.Mind);
            if (plan.Slept) SleptIn.Add(co);
            if (plan.Abed) LastDid[co] = "Sleep";
            for (int h = plan.Hours.Length - 1; h >= 0; h--)
            {
                string did = plan.Hours[h];
                if (did == null) continue;
                if (did == "Off duty") break;                       // their own time: left wherever they were
                if (did.StartsWith("Watch", StringComparison.Ordinal)) break;     // the watch: the duties carry on as in play
                // The last thing listed in the last planned hour.
                LastDid[co] = did.StartsWith("Sleep", StringComparison.Ordinal) ? "Sleep"
                    : did.IndexOf("Study", StringComparison.Ordinal) >= 0 ? (plan.Subject ?? "Upkeep")
                    : did.IndexOf("Upkeep", StringComparison.Ordinal) >= 0 ? "Upkeep" : "Exercise";
                break;
            }
            if (Scaled == null || !co.bAlive) return null;
            if (plan.UpkeepBlocks > 0 && co.ship != null)
            {
                double h;
                UpkeepDone.TryGetValue(co.ship, out h);
                UpkeepDone[co.ship] = h + plan.UpkeepBlocks / (double)BlocksPerHour();
            }
            float per = BlocksPerHour();
            List<string> done = new List<string>();
            if (plan.SleptOnWork > 0)
            {
                // The game added an hour's "Working" tiredness for each hour the roster called work, though
                // they slept through it. Take that part back.
                double back = Math.Min(co.GetCondAmount("StatSleep"), 1.1 * plan.SleptOnWork);
                if (back > 0.0) co.AddCondAmount("StatSleep", -back);
            }
            if (plan.NapHours > 0)
            {
                // The game has already counted these hours as time awake; take that back along with what the sleep restores.
                double off = Math.Min(co.GetCondAmount("StatSleep"), plan.NapHours * ((plan.Bed ? 3.75 : 3.5) + 1.0));
                if (off > 0.0) co.AddCondAmount("StatSleep", -off);
                if (plan.Bed) Pay(co, "Tick1HourSleepComfortably", plan.NapHours);
                done.Add(plan.NapHours + "h Sleep");
            }
            if (plan.UpkeepBlocks > 0) done.Add(Hours(plan.UpkeepBlocks / per) + " Maintenance");
            if (plan.Showers > 0 && co.ship != null)
            {
                double litres;
                CondOwner shower = Shower(co.ship, out litres);
                if (shower != null)
                {
                    // The Ship's Water mod charges the tanks, and fills the waste tank, for each use it finds noted on the stall.
                    shower.AddCondAmount("StatShowerPending", plan.Showers);
                    double now = co.GetCondAmount("StatHygiene");
                    if (plan.HygieneEnd >= 0.0 && now > plan.HygieneEnd) co.AddCondAmount("StatHygiene", plan.HygieneEnd - now);
                    done.Add(plan.Showers + (plan.Showers == 1 ? " Shower" : " Showers"));
                }
            }
            if (plan.ExerciseBlocks > 0 && plan.Gear != null && Pay(co, "Tick1HourExercise" + plan.Gear, plan.ExerciseBlocks / per))
            {
                // The game's hourly figure takes off about half what an hour of real exercise does; make up the difference.
                double atrophy = co.GetCondAmount("StatAtrophy");
                double more = Math.Min(atrophy, (LiveAtrophyPerHour - 1.188) * plan.ExerciseBlocks / per);
                if (more > 0.0) co.AddCondAmount("StatAtrophy", -more);
                // The same goes for the sweat: an hour on the machine leaves you as grubby in a long rest as it
                // does in ordinary play, about three times the game's hourly figure.
                double grime = (LiveHygienePerHour - 12.0) * plan.ExerciseBlocks / per;
                if (grime > 0.0) co.AddCondAmount("StatHygiene", grime);
            }
            if (Plugin.GLoad.Value && plan.Span > 0)
            {
                // The game has just added its flat hourly wasting. Take back the share that weight underfoot spares them.
                double spared = Math.Min(co.GetCondAmount("StatAtrophy"), plan.WastingRate * (1.0 - Weight.Wasting(plan.G)) * plan.Span);
                if (spared > 0.0) co.AddCondAmount("StatAtrophy", -spared);
                Weight.Pay(co, plan.G, plan.Span, Math.Max(0, plan.Span - plan.NapHours));
            }
            if (plan.ExerciseLastDay >= 0) Exercised.Set(co, plan.ExerciseLastDay / (double)per);
            if (plan.ExerciseBlocks > 0 && plan.Gear != null)
                done.Add(Hours(plan.ExerciseBlocks / per) + (plan.Gear == "Treadmill" ? " Fitness Training" : " Strength Training"));
            if (School.Active)
                Studied(co, plan, per, mindBefore, done);
            else
            {
                // Study switched off: the game's own hourly figure, for the hours planned.
                if (plan.OwnBlocks > 0 && plan.OwnSubject != null)
                {
                    Interaction ia = DataHandler.GetInteraction("Tick1HourStudy" + plan.OwnSubject, null, false);
                    if (Pay(co, "Tick1HourStudy" + plan.OwnSubject, plan.OwnBlocks / per))
                        done.Add(Hours(plan.OwnBlocks / per) + " " + (ia != null ? ia.strTitle : "Study"));
                }
                if (plan.StudyBlocks > 0 && plan.Subject != null)
                {
                    Interaction ia = DataHandler.GetInteraction("Tick1HourStudy" + plan.Subject, null, false);
                    if (Pay(co, "Tick1HourStudy" + plan.Subject, plan.StudyBlocks / per))
                        done.Add(Hours(plan.StudyBlocks / per) + " " + (ia != null ? ia.strTitle : "Study"));
                }
            }
            return done.Count > 0 ? string.Join(", ", done.ToArray()) : null;
        }

        /// <summary>
        /// The rest's study, with Study on: exactly what the same hours give in play. Rate percent of the subject an
        /// hour, times BothBonus only where book and terminal were both there for it as the rest began. The hours are
        /// the plan's own (never sleep, maintenance, exercise or the watch), and the mind was charged for them in the
        /// plan. The game's own hourly study credit was kept out when the plan was made (RestPlanned); its effect on
        /// moods is kept. One log line per person.
        /// </summary>
        private static void Studied(CondOwner co, Plan plan, float per, double mindBefore, List<string> done)
        {
            double hours = 0.0, gained = 0.0;
            List<string> what = new List<string>();
            string[] subjects = { plan.Subject, plan.OwnSubject };
            int[] blocks = { plan.StudyBlocks, plan.OwnBlocks };
            bool[] bonus = { plan.Bonus, plan.OwnBonus };
            Dictionary<string, double> bySubject = new Dictionary<string, double>();
            for (int i = 0; i < 2; i++)
            {
                if (blocks[i] <= 0 || subjects[i] == null) continue;
                double h = blocks[i] / (double)per;
                hours += h;
                double before = co.GetCondAmount("StatTraining" + subjects[i]);
                if (!Duties.Skilled(co, subjects[i]))
                {
                    double x = bonus[i] ? Math.Max(1.0, (double)School.BothBonus.Value) : 1.0;
                    co.AddCondAmount("StatTraining" + subjects[i], School.StudyRate.Value * x * h);
                }
                gained += co.GetCondAmount("StatTraining" + subjects[i]) - before;
                Moods(co, subjects[i], (float)h);
                double had;
                bySubject.TryGetValue(subjects[i], out had);
                bySubject[subjects[i]] = had + h;
                SchoolSubject s = School.ByKey(subjects[i]);
                string name = (s != null ? s.Name : subjects[i]) + (bonus[i] ? " (book and terminal)" : "");
                if (!what.Contains(name)) what.Add(name);
            }
            foreach (KeyValuePair<string, double> kv in bySubject)
            {
                SchoolSubject s = School.ByKey(kv.Key);
                done.Add(Hours((float)kv.Value) + " " + (s != null ? s.Name : kv.Key) + " Training");
            }
            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
            Plugin.Log.LogInfo("Study: " + co.strName + " studied " + hours.ToString("0.##", inv) + " h in the long rest"
                + (what.Count > 0 ? " (" + string.Join(", ", what.ToArray()) + ")" : "") + ", +" + gained.ToString("0.##", inv) + "%"
                + (Plugin.ReservesOn.Value && plan.Mind >= 0.0 ? "; mind " + mindBefore.ToString("0", inv) + " -> " + plan.Mind.ToString("0", inv) : "")
                + (plan.WatchHours > 0 ? "; " + plan.WatchHours + " h on watch" + (plan.ReadHours > 0 ? ", " + plan.ReadHours + " h reading" : "") : ""));
        }

        /// <summary>The game's hourly study effect on moods, without its training.</summary>
        private static void Moods(CondOwner co, string subject, float hours)
        {
            Interaction ia = DataHandler.GetInteraction("Tick1HourStudy" + subject, null, false);
            Loot moods = DataHandler.GetLoot("CTTick1HourStudyMoodsUs");
            if (ia == null || moods == null || Scaled == null || moods.strName == "Blank") return;
            ia.objUs = co;
            ia.objThem = co;
            Scaled.Invoke(ia, new object[] { moods, null, co, co, hours });
        }

        private static CondTrigger studyStuff;

        /// <summary>
        /// Book and terminal for this subject both aboard as the rest begins and free for them: a terminal that
        /// teaches it, and the textbook (carried, or aboard and not in someone else's pocket), neither already
        /// taken by someone else's plan. Claimed for them if so.
        /// </summary>
        private static bool BothAboard(CondOwner co, string subject, Plan plan)
        {
            if (!School.Active || subject == null || School.BothBonus.Value <= 1f || co.ship == null) return false;
            if (studyStuff == null) studyStuff = new CondTrigger("AsStudyStuff", new[] { "IsStudyMaterial" }, null, null, null);
            string cond = "IsStudyMaterial" + subject;
            CondOwner terminal = null, book = null;
            foreach (CondOwner b in co.GetCOs(true, studyStuff))
                if (Reading.IsBook(b) && b.HasCond(cond) && !ClaimedByOther(b, co)) { book = b; break; }
            foreach (CondOwner m in co.ship.GetCOs(studyStuff, true, false, true))
            {
                if (m == null || m.bDestroyed || !m.HasCond(cond) || ClaimedByOther(m, co)) continue;
                if (m.HasCond("IsTerminal")) { if (terminal == null) terminal = m; }
                else if (book == null && Reading.IsBook(m) && !Duties.HeldByOther(m, co)) book = m;
                if (terminal != null && book != null) break;
            }
            if (terminal == null || book == null) return false;
            plan.Claimed.Add(terminal);
            plan.Claimed.Add(book);
            return true;
        }

        private static bool ClaimedByOther(CondOwner thing, CondOwner co)
        {
            foreach (KeyValuePair<CondOwner, Plan> other in Plans)
                if (other.Key != null && other.Key != co && other.Key.ship == co.ship && other.Value.Claimed.Contains(thing)) return true;
            return false;
        }

        // ---- where people are afterwards ----
        private static readonly Dictionary<CondOwner, string> LastDid = new Dictionary<CondOwner, string>();
        private static readonly HashSet<CondOwner> SleptIn = new HashSet<CondOwner>();
        private static bool wasActive;
        private static CondTrigger fittings, bedFree;

        /// <summary>Once the rest is over, put each person where their last activity left them.</summary>
        internal static void AfterRest()
        {
            bool active = Active();
            if (active) { wasActive = true; return; }
            if (!wasActive) return;
            wasActive = false;
            Dictionary<CondOwner, string> last = new Dictionary<CondOwner, string>(LastDid);
            LastDid.Clear();
            HashSet<CondOwner> taken = new HashSet<CondOwner>();
            if (bedFree == null) bedFree = DataHandler.GetCondTrigger("TIsBedFree");
            foreach (CondOwner slept in new List<CondOwner>(SleptIn))
            {
                try
                {
                    if (slept == null || slept.bDestroyed || !slept.bAlive || slept.tf == null || slept.ship == null) continue;
                    if (slept.HasCond("IsAIManual")) continue;                       // left as you put them
                    string did;
                    last.TryGetValue(slept, out did);
                    if (did != "Sleep")
                    {
                        // Slept earlier and has been up since: dressed for whatever they are on now.
                        Outfits.AfterSleep(slept, false);
                        continue;
                    }
                    // Still their time to sleep. With a free bed aboard, that is where they slept: suit off and
                    // put away first, whatever work is waiting. With none, they slept where they stood, as they were.
                    CondOwner bed = null;
                    float near = float.MaxValue;
                    if (bedFree != null)
                        foreach (CondOwner b in slept.ship.GetCOs(bedFree, true, false, false))
                        {
                            if (b == null || b.tf == null || taken.Contains(b)) continue;
                            Vector2 at = b.GetPos("use", false);
                            if (!Breathable(slept.ship, at)) continue;
                            float d = Vector2.Distance(slept.tf.position, b.tf.position);
                            if (d < near) { near = d; bed = b; }
                        }
                    if (bed == null) continue;
                    taken.Add(bed);
                    Outfits.AfterSleep(slept, true);
                    if (Plugin.RestPlaces.Value)
                    {
                        Vector2 use = bed.GetPos("use", false);
                        Vector3 pos = slept.tf.position;
                        slept.tf.position = new Vector3(use.x, use.y, pos.z);
                        Pathfinder pf = slept.Pathfinder;
                        if (pf != null) { pf.ReacquireTILCurrent(); pf.tilDest = null; pf.UpdateManual(); }
                    }
                    // If they are still tired enough, they carry on sleeping, the game's own way.
                    Interaction sleep = DataHandler.GetInteraction("SeekSleepSimple", null, false);
                    if (sleep != null && !Busy(slept))
                    {
                        sleep.objUs = slept; sleep.objThem = bed;
                        if (sleep.Triggered(slept, bed, false, false, true, false, null)) slept.QueueInteraction(bed, sleep, false, false);
                    }
                }
                catch (Exception e) { Plugin.Once("Settling someone after the long rest failed", e); }
            }
            SleptIn.Clear();
            if (!Plugin.RestPlaces.Value) return;
            foreach (KeyValuePair<CondOwner, string> kv in last)
            {
                CondOwner co = kv.Key;
                if (co == null || co.bDestroyed || !co.bAlive || co.tf == null || co.ship == null || Busy(co)) continue;
                if (co.HasCond("IsAIManual")) continue;                              // left where you put them
                if (kv.Value == "Sleep") continue;                                   // settled above
                CondOwner spot = Spot(co, kv.Value, taken);
                if (spot == null) continue;
                Vector2 use = spot.GetPos("use", false);
                if (!Breathable(co.ship, use)) continue;
                taken.Add(spot);
                Vector3 pos = co.tf.position;
                co.tf.position = new Vector3(use.x, use.y, pos.z);
                Pathfinder pf = co.Pathfinder;
                if (pf != null)
                {
                    pf.ReacquireTILCurrent();
                    pf.tilDest = null;
                    pf.UpdateManual();
                }
            }
        }

        private static bool Busy(CondOwner co) { return co.aQueue != null && co.aQueue.Count > 0; }

        /// <summary>A pressurised room aboard: never a spot in vacuum or thin air.</summary>
        private static bool Breathable(Ship ship, Vector2 at)
        {
            Room room = ship.GetRoomAtWorldCoords1(at, false);
            return room != null && !room.Void && room.CO != null && room.CO.GetCondAmount("StatGasPressure") >= 50.0;
        }

        /// <summary>The fitting their last activity used, if it is installed, in one piece and not taken. Nothing for maintenance.</summary>
        private static CondOwner Spot(CondOwner co, string did, HashSet<CondOwner> taken)
        {
            if (did == null || did == "Upkeep") return null;
            if (fittings == null) fittings = new CondTrigger("BwFittings", new[] { "IsInstalled" }, new[] { "IsDamaged" }, null, null);
            CondOwner best = null;
            float bestD = float.MaxValue;
            foreach (CondOwner f in co.ship.GetCOs(fittings, true, false, false))
            {
                if (f == null || f.tf == null || f.strCODef == null || taken.Contains(f)) continue;
                bool fits;
                if (did == "Sleep") fits = f.strCODef.IndexOf("Bed", StringComparison.Ordinal) >= 0;
                else if (did == "Exercise") fits = f.HasCond("IsExerciseGear");
                else fits = f.HasCond("IsStudyMaterial" + did);          // a subject
                if (!fits) continue;
                float d = Vector2.Distance(co.tf.position, f.tf.position);
                if (d < bestD) { bestD = d; best = f; }
            }
            return best;
        }

        private const double LiveAtrophyPerHour = 2.44;     // 0.0066 a block, 370 blocks an hour
        private const double LiveHygienePerHour = 37.0;     // 0.1 a block, 370 blocks an hour

        private static string Hours(float h) { return h.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "h"; }

        /// <summary>The game's own hourly effect for this activity, scaled to the hours spent.</summary>
        private static bool Pay(CondOwner co, string hourly, float hours)
        {
            Interaction ia = DataHandler.GetInteraction(hourly, null, false);
            if (ia == null || ia.LootCTsUs == null) return false;
            ia.objUs = co;
            ia.objThem = co;
            Scaled.Invoke(ia, new object[] { ia.LootCTsUs, null, co, co, hours });
            return true;
        }

        // ---- care through the rest: meals, drinks, the toilet, tiredness ----
        private static int skipHours, skipFrom;
        private static readonly Dictionary<CondOwner, double> CareDue = new Dictionary<CondOwner, double>();      // person -> tiredness to take back
        internal static int CareCount { get { return CareDue.Count; } }

        /// <summary>The rest about to run: its length and the hour it starts.</summary>
        internal static void SkipStart(int hours) { skipHours = hours; skipFrom = StarSystem.nUTCHour; }

        /// <summary>
        /// The rest's per-person effects are being applied: note them for care once their needs have caught up,
        /// with the tiredness to take back. The game's hourly tiredness keeps running through a rest for anyone
        /// awake as it begins (+1 an hour), and each waking roster hour adds its own +1 (+1.1 on work), so a waking
        /// hour counts twice. A sleep hour's -3.5 already allows for the +1: net -2.5, the same as sleep in play.
        /// Taken back: 1 for each hour they were awake by the roster and not asleep by the plan (nap hours are
        /// already settled in PayOut), and nothing for anyone asleep as it began.
        /// </summary>
        internal static void NoteCare(CondOwner co)
        {
            if (co == null || !Ours(co) || co.Company == null) return;
            double back = 0.0;
            Plan plan;
            Plans.TryGetValue(co, out plan);
            bool asleep = plan != null ? plan.Asleep : (co.HasCond("Sleeping") || co.HasCond("SleepingComfortable") || co.HasCond("SleepingMedical"));
            if (Plugin.RestTiredness.Value && !asleep && co.GetTicker("SleepSimpleAwake") != null)
                for (int h = 0; h < skipHours; h++)
                {
                    JsonShift js = co.Company.GetShift(skipFrom + h, co);       // as the skip screen asks
                    if (js != null && js.nID == 1) continue;
                    if (plan != null && plan.Hours != null && h < plan.Hours.Length && plan.Hours[h] == "Sleep") continue;
                    back += 1.0;
                }
            CareDue[co] = back;
        }

        /// <summary>Straight after the game has caught their needs up: eat, drink, use the toilet, and the double-counted tiredness comes off.</summary>
        internal static void Care(CondOwner co)
        {
            double back;
            if (co == null || !CareDue.TryGetValue(co, out back)) return;
            CareDue.Remove(co);
            if (!co.bAlive || co.bDestroyed) return;
            if (back > 0.0)
            {
                double off = Math.Min(co.GetCondAmount("StatSleep"), back);
                if (off > 0.0) co.AddCondAmount("StatSleep", -off);
            }
            Feed(co);
            try
            {
                int visits = Toilet(co);
                if (visits > 0) Plugin.Log.LogInfo(co.strNameFriendly + " used the toilet " + visits + " time(s) during the long rest.");
            }
            catch (Exception e) { Plugin.Once("Long-rest toilet failed", e); }
        }

        /// <summary>Anyone the game was still catching up when the rest ended is seen to now.</summary>
        internal static void CareLeftOver()
        {
            if (CareDue.Count == 0 || Active()) return;
            foreach (CondOwner co in new List<CondOwner>(CareDue.Keys))
                try { Care(co); }
                catch (Exception e) { Plugin.Once("Long-rest care failed", e); CareDue.Remove(co); }
        }

        private static CondTrigger canGo, toilets;

        /// <summary>
        /// Visits to a toilet aboard while they need one (the game's own test, TCanDefecate), each one the stock
        /// success path: the effects of SeekDefecation, Defecation and DefecationFinish on them, and
        /// DefecationFinish's effects on the toilet (where a plumbing mod puts its flush). No working toilet, no visit.
        /// </summary>
        private static int Toilet(CondOwner co)
        {
            if (!Plugin.RestToilet.Value || Scaled == null || co.ship == null) return 0;
            if (canGo == null) canGo = DataHandler.GetCondTrigger("TCanDefecate");
            if (toilets == null) toilets = DataHandler.GetCondTrigger("TIsToilet");
            if (canGo == null || toilets == null) return 0;
            if (!canGo.Triggered(co, null, false)) return 0;
            CondOwner toilet = null;
            foreach (CondOwner t in co.ship.GetCOs(toilets, true, false, false))
                if (t != null && !t.bDestroyed && !t.HasCond("IsDamaged")) { toilet = t; break; }
            if (toilet == null) return 0;
            string[] chain = { "SeekDefecation", "Defecation", "DefecationFinish" };
            int visits = 0;
            for (int guard = 0; guard < 6 && canGo.Triggered(co, null, false); guard++)
            {
                double before = co.GetCondAmount("StatDefecate");
                foreach (string name in chain)
                {
                    Interaction ia = DataHandler.GetInteraction(name, null, false);
                    if (ia == null) continue;
                    ia.objUs = co;
                    ia.objThem = toilet;
                    if (ia.LootCTsUs != null) Scaled.Invoke(ia, new object[] { ia.LootCTsUs, null, co, toilet, 1f });
                    if (ia.LootCTsThem != null) Scaled.Invoke(ia, new object[] { ia.LootCTsThem, null, toilet, co, 1f });
                }
                visits++;
                if (co.GetCondAmount("StatDefecate") >= before) break;        // it did nothing: stop rather than loop
            }
            return visits;
        }

        /// <summary>Their needs have just caught up with the hours skipped: they eat and drink as they would have.</summary>
        internal static void Feed(CondOwner co)
        {
            if (!Plugin.RestMeals.Value || !Ours(co) || co.ship == null) return;
            if (hungry == null) hungry = DataHandler.GetCondTrigger("TCanEatHungry");
            if (thirsty == null) thirsty = DataHandler.GetCondTrigger("TCanDrinkThirsty");
            if (food == null) food = DataHandler.GetCondTrigger("TIsFood");
            if (water == null) water = DataHandler.GetCondTrigger("TIsWater");
            int meals = Consume(co, hungry, food, true);
            int drinks = Consume(co, thirsty, water, false);
            if (meals > 0 || drinks > 0)
                Plugin.Log.LogInfo(co.strNameFriendly + " had " + meals + " meal(s) and " + drinks + " drink(s) during the long rest.");
        }

        private static int Consume(CondOwner co, CondTrigger need, CondTrigger what, bool eating)
        {
            if (need == null || what == null) return 0;
            // Satiety from earlier meals would have worn off over the hours skipped: only the last one counts.
            double satiety = co.GetCondAmount("StatSatiety");
            int had = 0;
            for (int guard = 0; guard < 40 && need.Triggered(co, null, false); guard++)
            {
                CondOwner item = Pick(co, what, eating);
                if (item == null) break;
                string ia = !eating ? "SeekDrinkAllowWater" : (item.HasCond("IsFoodPrepared") ? "SeekFoodAllowDirectPrepared" : "SeekFoodAllowDirect");
                Interaction act = DataHandler.GetInteraction(ia, null, false);
                if (act == null) break;
                act.objUs = item;
                act.objThem = co;
                string want = eating ? "StatFood" : "StatHydration";
                double before = co.GetCondAmount("StatSatiety"), needBefore = co.GetCondAmount(want);
                act.ApplyEffects(null, false);
                had++;
                if (eating) co.SetCondAmount("StatSatiety", satiety + Math.Max(0.0, co.GetCondAmount("StatSatiety") - before));
                if (co.GetCondAmount(want) >= needBefore) break;          // it did them no good: stop rather than loop
            }
            return had;
        }

        /// <summary>What they would reach for: provisions from the fridge, then other ready meals, then packaged food; any water.</summary>
        private static CondOwner Pick(CondOwner co, CondTrigger what, bool eating)
        {
            CondOwner best = null;
            int bestRank = int.MaxValue;
            foreach (CondOwner item in co.ship.GetCOs(what, true, false, true))
            {
                if (item == null || item.bDestroyed || Duties.HeldByOther(item, co)) continue;
                if (item.strNameFriendly != null && item.strNameFriendly.IndexOf("(Spoiled)", StringComparison.Ordinal) >= 0) continue;
                int rank = 3;
                if (eating)
                {
                    bool fridge = item.objCOParent != null && item.objCOParent.HasCond("IsFridge01");
                    if (item.HasCond("IsFoodPrepared")) rank = fridge ? 0 : 1;
                    else rank = fridge ? 1 : 2;
                }
                if (rank < bestRank) { bestRank = rank; best = item; }
            }
            return best;
        }
    }

    /// <summary>
    /// While the screen works out a row, the marks of a session in progress are set aside, so the
    /// stock game does not credit study or exercise for every hour of the rest; the plan does it by
    /// the roster instead. The marks are put back straight after.
    /// </summary>
    [HarmonyPatch(typeof(GUIFFWDRow), "SetCrew")]
    internal static class RestPlanned
    {
        private static readonly string[] Workouts = { "IsExercisingCardio", "IsExercisingCardioHot", "IsExercisingStrength", "IsExercisingStrengthHot" };

        private static string lent;         // a sleeping mark lent for the length of the planning

        private static void Prefix(CondOwner co, int nHours, out List<KeyValuePair<string, double>> __state)
        {
            __state = null;
            try
            {
                if (!Plugin.Enabled.Value || !Plugin.RestPlan.Value || !LongRest.Ours(co)) return;
                __state = new List<KeyValuePair<string, double>>();
                List<string> marks = new List<string>(Workouts);
                foreach (string s in Duties.Subjects) marks.Add("IsSkillStudying" + s);
                foreach (string m in marks)
                {
                    double had = co.GetCondAmount(m);
                    if (had <= 0.0) continue;
                    __state.Add(new KeyValuePair<string, double>(m, had));
                    co.ZeroCondAmount(m);
                }
                // Someone who will sleep the whole rest through is put to the game as asleep, so it counts the
                // sleep itself and does not have them making speeches in the meantime.
                lent = null;
                string how = LongRest.SleepsThrough(co, nHours);
                if (how != null) { co.SetCondAmount(how, 1.0); lent = how; }
            }
            catch (Exception e) { Plugin.Once("Setting aside sessions for the long rest failed", e); }
        }

        private static void Postfix(GUIFFWDRow __instance, CondOwner co, int nHours, List<KeyValuePair<string, double>> __state)
        {
            string already = null;
            try
            {
                if (__state != null)
                    foreach (KeyValuePair<string, double> m in __state)
                    {
                        co.SetCondAmount(m.Key, m.Value);
                        if (m.Key.StartsWith("IsSkillStudying", StringComparison.Ordinal)) already = m.Key.Substring("IsSkillStudying".Length);
                    }
            }
            catch (Exception e) { Plugin.Once("Restoring sessions after planning failed", e); }
            try { if (Plugin.Enabled.Value) LongRest.Show(__instance, LongRest.Make(co, nHours, already)); }
            catch (Exception e) { Plugin.Once("Planning the long rest failed", e); LongRest.Plans.Remove(co); }
            try { if (lent != null) { co.ZeroCondAmount(lent); lent = null; LongRest.ToBed(co); } }
            catch (Exception e) { Plugin.Once("Taking back the sleeping mark failed", e); }
        }
    }

    /// <summary>The game's own long-rest repair is replaced by what the planned maintenance covers.</summary>
    [HarmonyPatch(typeof(GUIFFWD), "UndamageParts")]
    internal static class RestRepairs
    {
        private static bool Prefix(GUIFFWD __instance, ref string __result)
        {
            try
            {
                if (!Plugin.Enabled.Value || !Plugin.RestPlan.Value) return true;
                CondOwner self = __instance.COSelf;
                if (self == null || self.ship == null) return true;
                __result = LongRest.Repair(self.ship);
                return false;
            }
            catch (Exception e) { Plugin.Once("Long-rest repairs failed", e); return true; }
        }
    }

    [HarmonyPatch(typeof(GUIFFWDRow), "ApplyEffects")]
    internal static class RestPaid
    {
        private static void Prefix(GUIFFWDRow __instance, out double[] __state)
        {
            __state = null;
            try { __state = School.Snapshot(__instance.CO); }
            catch (Exception e) { Plugin.Once("Noting training before the long rest failed", e); }
        }

        private static void Postfix(GUIFFWDRow __instance, ref string __result, double[] __state)
        {
            try
            {
                if (Plugin.Enabled.Value)
                {
                    try { LongRest.NoteCare(__instance.CO); }
                    catch (Exception e) { Plugin.Once("Noting long-rest care failed", e); }
                    string did = LongRest.PayOut(__instance.CO);
                    if (did != null) __result = string.IsNullOrEmpty(__result) || __result == "None" ? did : __result + ", " + did;
                }
            }
            catch (Exception e) { Plugin.Once("Paying out the long rest failed", e); }
            // Skill milestones reached in the rest, by the plan or by the stock hourly credit.
            try { School.Reward(__instance.CO, __state); }
            catch (Exception e) { Plugin.Once("Skill milestones after the long rest failed", e); }
        }
    }

    /// <summary>
    /// Meals, drinks, the toilet and tiredness for the hours of a long rest. The game catches each person's needs
    /// up over the skipped hours in one call per person, after their shift change; up to 0.10.3 meals ran at
    /// that shift change, before the hunger and thirst of the rest had been added, so people ate one rest late.
    /// Now it all runs straight after that call, with the rest's needs in place. If the game still has
    /// catching up to finish for someone, theirs runs once the rest is over instead.
    /// </summary>
    [HarmonyPatch(typeof(CondOwner), "UpdateManualDeferred")]
    internal static class RestMeals
    {
        private static void Postfix(CondOwner __instance, bool completeEndTurnOnly)
        {
            if (!completeEndTurnOnly || LongRest.CareCount == 0) return;
            try { if (Plugin.Enabled.Value && LongRest.Active() && !__instance.HasEndTurnContinuation) LongRest.Care(__instance); }
            catch (Exception e) { Plugin.Once("Long-rest meals failed", e); }
        }
    }
}

namespace AbleSpacer
{
    /// <summary>
    /// Two reserves a person spends in a day. The body: hard labour, worst in an EVA suit. The mind:
    /// study, long watches, fiddly work outside. Being low on one does not stop the other, and sleep
    /// is only one of the ways back: the body recovers with any rest, the mind with real downtime.
    /// Kept on the person (so it is saved), shown as status lines, and read when choosing duties.
    /// </summary>
    internal static class Reserves
    {
        internal enum Doing { Sleep, Labour, Exercise, Study, Watch, Downtime, Idle }
        internal const double TrainFloor = 60.0, ExerciseFloor = 20.0, LabourFloor = 10.0, StudyFloor = 15.0, StudyStart = 35.0, WatchFloor = 10.0;
        private const string Key = "AbleSpacer";
        private const string Tired = "BwBodyTired", Spent = "BwBodySpent", Drained = "BwMindTired", Frazzled = "BwMindSpent";
        private static bool made;
        internal static readonly string[] Lines = { Tired, Spent, Drained, Frazzled };
        private static readonly string[] LabourDuties = { "Repair", "Construct", "Demolish", "Patch", "Restore", "Haul", "Firefight", "Priority" };

        internal static void Make()
        {
            if (made || DataHandler.dictConds == null) return;
            try
            {
                JsonCond like;
                if (!DataHandler.dictConds.TryGetValue("DcAtrophy02", out like) || like == null) return;
                Define(like, Tired, "Worn Out", "[us] [has] put in hard physical work today and [is] slowing down.", "Badish");
                Define(like, Spent, "Physically Spent", "[us] [has] nothing left for heavy work until [us] [has] rested.", "Bad");
                Define(like, Drained, "Mentally Tired", "[us] [has] been concentrating for hours. Study is not sinking in the way it did.", "Badish");
                Define(like, Frazzled, "Frazzled", "[us] [needs] time off: company, a screen, a drink, anything but more thinking.", "Bad");
                made = true;
            }
            catch (Exception e) { Plugin.Once("Defining the reserve status lines failed", e); }
        }

        private static void Define(JsonCond like, string name, string friendly, string desc, string color)
        {
            JsonCond c = (JsonCond)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(like, null);
            Traverse t = Traverse.Create(c);
            t.Property("strName").SetValue(name);
            t.Property("strNameFriendly").SetValue(friendly);
            t.Property("strDesc").SetValue(desc);
            t.Property("strColor").SetValue(color);
            t.Property("nDisplayOther").SetValue(1);
            t.Property("bRemoveAll").SetValue(true);
            DataHandler.dictConds[name] = c;
            Known.Show(null, name);
            Words.Parse(c, desc);
        }

        internal static void Get(CondOwner co, out double body, out double mind)
        {
            body = 100.0; mind = 100.0;
            Dictionary<string, string> map;
            if (co == null || co.mapGUIPropMaps == null || !co.mapGUIPropMaps.TryGetValue(Key, out map) || map == null) return;
            string v;
            if (map.TryGetValue("body", out v)) double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out body);
            if (map.TryGetValue("mind", out v)) double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out mind);
        }

        internal static void Put(CondOwner co, double body, double mind)
        {
            if (co == null) return;
            if (co.mapGUIPropMaps == null) co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            Dictionary<string, string> map;
            if (!co.mapGUIPropMaps.TryGetValue(Key, out map) || map == null) co.mapGUIPropMaps[Key] = map = new Dictionary<string, string>();
            body = Math.Max(0.0, Math.Min(100.0, body)); mind = Math.Max(0.0, Math.Min(100.0, mind));
            map["body"] = body.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            map["mind"] = mind.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            map["at"] = StarSystem.fEpoch.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
            if (!made) return;
            Line(co, Spent, body < LabourFloor);
            Line(co, Tired, body >= LabourFloor && body < 35.0);
            // Frazzled holds until the mind is back to the Mentally Tired line, so study is not stopped and
            // started again around one figure. While it holds, the game refuses study (see Refusal).
            bool was = co.GetCondAmount(Frazzled) > 0.0;
            bool frazzled = mind < StudyFloor || (was && mind < StudyStart);
            Line(co, Frazzled, frazzled);
            Line(co, Drained, !frazzled && mind < StudyStart);
            if (frazzled != was) Refusal.Changed(co, frazzled, mind);
        }

        /// <summary>
        /// Study refused while Frazzled: a reply of the game's own kind ("Too Frazzled"), offered wherever the
        /// game offers "Wants Meaning", so it stops a session at the next stage and turns new study away, the
        /// player's own orders included. Named in the game's pattern, so the Study back-off reads it as about
        /// the person. The test is the Frazzled status line itself (condition BwMindSpent).
        /// </summary>
        internal static class Refusal
        {
            internal const string Name = "ACTStudySkillDenyMentalFatigue", Test = "TAsFrazzled";
            private static bool made;
            private static readonly Dictionary<string, double> Said = new Dictionary<string, double>();

            internal static void Make()
            {
                if (made || !Plugin.ReservesOn.Value || DataHandler.dictInteractions == null || DataHandler.dictCTs == null) return;
                try
                {
                    JsonInteraction meaning;
                    if (!DataHandler.dictInteractions.TryGetValue("ACTStudySkillDenyMeaning", out meaning) || meaning == null) return;
                    DataHandler.dictCTs[Test] = new CondTrigger(Test, new[] { Frazzled }, null, null, null);
                    JsonInteraction deny = (JsonInteraction)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(meaning, null);
                    deny.strName = Name;
                    deny.strTitle = "Too Frazzled";
                    deny.strDesc = "[us] [is] too frazzled to take anything in from [them] right now, and [needs] time off first.";
                    deny.CTTestUs = Test;
                    deny.fForcedChance = 1f;        // once it applies, no other reply (a side question, a challenge) can stand in for it
                    DataHandler.dictInteractions[Name] = deny;
                    Words.Parse(deny, deny.strDesc);
                    string entry = Name + ",[us],[them]";
                    int hooked = 0;
                    foreach (JsonInteraction ia in DataHandler.dictInteractions.Values)
                    {
                        if (ia == null || ia.aInverse == null || ia == deny) continue;
                        int at = Array.FindIndex(ia.aInverse, x => x != null && x.StartsWith("ACTStudySkillDenyMeaning,", StringComparison.Ordinal));
                        if (at < 0 || Array.IndexOf(ia.aInverse, entry) >= 0) continue;
                        List<string> list = new List<string>(ia.aInverse);
                        list.Insert(at, entry);
                        ia.aInverse = list.ToArray();
                        hooked++;
                    }
                    made = true;
                    Plugin.Log.LogInfo("Defined the \"Too Frazzled\" refusal to study, offered by " + hooked + " study interactions.");
                }
                catch (Exception e) { Plugin.Once("Defining the refusal to study when frazzled failed", e); }
            }

            /// <summary>Logged when someone becomes Frazzled and stops studying, and when they are fit to study again.</summary>
            internal static void Changed(CondOwner co, bool frazzled, double mind)
            {
                string key = co.strID + (frazzled ? "|on" : "|off");
                double at;
                if (Said.TryGetValue(key, out at) && StarSystem.fEpoch - at < 600.0 && StarSystem.fEpoch >= at) return;
                if (Said.Count > 300) Said.Clear();
                Said[key] = StarSystem.fEpoch;
                Plugin.Log.LogInfo("Reserves: " + co.strName + (frazzled
                    ? " is frazzled (mind " + mind.ToString("0") + "): no study until it is back to " + StudyStart.ToString("0")
                    : " has recovered enough to study again (mind " + mind.ToString("0") + ")"));
            }
        }

        private static void Line(CondOwner co, string cond, bool on)
        {
            bool has = co.GetCondAmount(cond) > 0.0;
            if (on && !has) co.SetCondAmount(cond, 1.0);
            else if (!on && has) co.ZeroCondAmount(cond);
        }

        private static double Body(CondOwner co) { double b, m; Get(co, out b, out m); return b; }
        private static double Mind(CondOwner co) { double b, m; Get(co, out b, out m); return m; }
        /// <summary>Fresh enough to work out for its own sake, not because they must.</summary>
        internal static bool CanTrain(CondOwner co) { return !Plugin.ReservesOn.Value || Body(co) >= TrainFloor; }
        internal static bool CanExercise(CondOwner co) { return !Plugin.ReservesOn.Value || Body(co) >= ExerciseFloor; }
        internal static bool CanWatch(CondOwner co) { return !Plugin.ReservesOn.Value || Mind(co) >= WatchFloor; }
        internal static bool CanStudy(CondOwner co) { return !Plugin.ReservesOn.Value || Mind(co) >= StudyStart; }

        /// <summary>How much suit they are carrying: 1 for an EVA suit, about two thirds for a pressure suit, half in shirtsleeves.</summary>
        private static double SuitLoad(CondOwner co)
        {
            if (co == null) return 0.5;
            if (co.HasCond("IsWearingEVASuit")) return 1.0;
            if (co.HasCond("IsWearingPressureSuit")) return 0.667;
            return 0.5;
        }

        /// <summary>Moves both reserves for this many hours of an activity.</summary>
        internal static void Step(ref double body, ref double mind, Doing doing, double hours, CondOwner co)
        {
            double suit = SuitLoad(co);
            bool suited = suit > 0.5;
            double ease = suit >= 1.0 ? 0.5 : (suited ? 0.75 : 1.0);         // rest is worth less in a suit
            double labour = 100.0 / Math.Max(1f, Plugin.LabourHours.Value);    // an hour of EVA labour
            double study = 100.0 / Math.Max(1f, Plugin.StudyHours.Value);
            double db, dm;
            switch (doing)
            {
                case Doing.Sleep: db = 20.0 * ease; dm = 8.0; break;
                case Doing.Labour: db = -labour * suit; dm = suit >= 1.0 ? -4.0 : -1.0; break;
                case Doing.Exercise: db = -10.0; dm = 5.0; break;
                case Doing.Study: db = 4.0 * ease; dm = -study; break;
                case Doing.Watch: db = 5.0 * ease; dm = -5.0; break;
                case Doing.Downtime: db = 8.0 * ease; dm = 15.0; break;
                default: db = 6.0 * ease; dm = 4.0; break;
            }
            body = Math.Max(0.0, Math.Min(100.0, body + db * hours));
            mind = Math.Max(0.0, Math.Min(100.0, mind + dm * hours));
        }

        /// <summary>What they are doing right now, judged from what the game has them doing.</summary>
        private static Doing Now(CondOwner co)
        {
            if (co.HasCond("Sleeping") || co.HasCond("SleepingComfortable") || co.HasCond("SleepingMedical") || co.HasCond("Unconscious")) return Doing.Sleep;
            Interaction ia = co.GetInteractionCurrent();
            string n = ia != null ? ia.strName ?? "" : "";
            if (n.StartsWith("ACTExcercise", StringComparison.Ordinal)) return Doing.Exercise;
            if (n.StartsWith("ACTStudySkill", StringComparison.Ordinal)) return Doing.Study;
            if (n == Duties.WatchIa || n.StartsWith("ACTNavStation", StringComparison.Ordinal) || n.StartsWith("TASKCourseCorrection", StringComparison.Ordinal)) return Doing.Watch;
            if (ia != null && ia.strDuty != null && Array.IndexOf(LabourDuties, ia.strDuty) >= 0) return Doing.Labour;
            if (n.StartsWith("ACTTV", StringComparison.Ordinal) || n.StartsWith("SOC", StringComparison.Ordinal) || n.StartsWith("SeekSocial", StringComparison.Ordinal)
                || n.StartsWith("SeekDrink", StringComparison.Ordinal) || n.StartsWith("SeekFood", StringComparison.Ordinal) || n.StartsWith("ACTChairSit", StringComparison.Ordinal)
                || n.IndexOf("Arcade", StringComparison.Ordinal) >= 0 || n.IndexOf("Chat", StringComparison.Ordinal) >= 0)
                return Doing.Downtime;
            return co.HasCond("IsShiftFree") ? Doing.Downtime : Doing.Idle;
        }

        /// <summary>Live play: every person of yours, wherever they are loaded, by what they are doing.</summary>
        internal static void Sweep()
        {
            if (!Plugin.ReservesOn.Value || !made || LongRest.Active()) return;
            CondOwner player = CrewSim.coPlayer;
            List<Ship> ships = CrewSim.GetAllLoadedShips();
            if (player == null || ships == null) return;
            double epoch = StarSystem.fEpoch;
            foreach (Ship ship in ships)
            {
                if (ship == null) continue;
                foreach (CondOwner co in ship.GetPeople(false))
                {
                    if (co == null || !co.bAlive || (co != player && (co.Company == null || co.Company != player.Company))) continue;
                    double body, mind, at = epoch;
                    Get(co, out body, out mind);
                    Dictionary<string, string> map;
                    string v;
                    if (co.mapGUIPropMaps != null && co.mapGUIPropMaps.TryGetValue(Key, out map) && map != null && map.TryGetValue("at", out v))
                        double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out at);
                    double hours = (epoch - at) / 3600.0;
                    if (hours < 0.0) hours = 0.0;
                    if (hours > 0.5) hours = 0.0;          // a gap (loading, a long rest): not time spent doing this
                    Step(ref body, ref mind, Now(co), hours, co);
                    Put(co, body, mind);
                }
            }
        }
    }
}

namespace AbleSpacer
{
    /// <summary>Which fittings the outfit rules use as lockers. Apart from Outfits, which needs Harmony to load, so the tests can ask.</summary>
    internal static class Stowage
    {
        /// <summary>
        /// A fitted bulkhead bin or rack (not the Titan munitions depot), or an EVA suit locker. Never the tool rack: it
        /// takes tools only, and is not a locker for clothes, suits or bottles.
        /// </summary>
        internal static bool IsLockerDef(string name)
        {
            if (EvaLocker.IsInstalledDef(name)) return true;
            if (ToolRack.IsAnyDef(name)) return false;
            return name != null && (name.StartsWith("ItmStorageBin", StringComparison.Ordinal) || name.StartsWith("ItmRack", StringComparison.Ordinal))
                && name.IndexOf("Loose", StringComparison.Ordinal) < 0 && name.IndexOf("Titan", StringComparison.Ordinal) < 0;
        }
    }

    /// <summary>
    /// Outfits. Three states of dress: off duty (no suit), on duty (pressure suit, helmet stowed but
    /// to hand) and EVA (the stock game suits people up for a job that needs it). Lockers (bulkhead
    /// bins and racks) and clothing can be claimed; a claim keeps other crew's automatic grabs off.
    /// Crew change when the work ahead allows: never while a job in vacuum is waiting. A suit goes
    /// back to the locker it came from.
    /// </summary>
    internal static class Outfits
    {
        internal const string ClaimIa = "ASClaim", ReleaseIa = "ASRelease", ChangeIa = "ASChange", Claimed = "IsAsClaimed";
        internal const string OrderDuty = "ASOrderDuty", OrderEva = "ASOrderEva", OrderOff = "ASOrderOff";
        private const string Key = "AbleSpacer";
        private static readonly string[] WornSlots = { "head_out", "shirt_out", "shirt_mid", "shirt_in", "pants_out", "pants_mid", "pants_in" };
        internal static bool Made;
        private static float next;
        private static CondTrigger stores;
        internal static readonly Dictionary<CondOwner, string> Pending = new Dictionary<CondOwner, string>();   // person -> "Duty" / "Off"
        private static readonly System.Random Dice = new System.Random();
        private static readonly Dictionary<CondOwner, double> Tried = new Dictionary<CondOwner, double>();
        private static readonly Dictionary<CondOwner, KeyValuePair<string, double>> Settled = new Dictionary<CondOwner, KeyValuePair<string, double>>();   // the dress a suit last went on or off for, and when
        private static readonly Dictionary<CondOwner, double> Prompt = new Dictionary<CondOwner, double>();      // the uniform sheet was changed for them: when
        private static readonly Dictionary<CondOwner, string> SheetMode = new Dictionary<CondOwner, string>();   // the mode the sheet last had them dressed for, for the log
        private static readonly Dictionary<string, double> Noted = new Dictionary<string, double>();           // "person|reason" -> when it was last logged
        private static readonly Dictionary<CondOwner, float> Heading = new Dictionary<CondOwner, float>();      // held off a duty to change first: since when (real time)
        private static readonly Dictionary<CondOwner, float> GaveUp = new Dictionary<CondOwner, float>();
        private const double PromptLasts = 1800.0;
        private static readonly Dictionary<string, double> Unwearable = new Dictionary<string, double>();   // helmet -> when it would not go on or ride on the suit          // game seconds a sheet change counts as fresh

        private static T Copy<T>(T of) where T : class { return (T)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(of, null); }

        private static bool IsLockerDef(string name) { return Stowage.IsLockerDef(name); }

        /// <summary>
        /// Everything in a locker, bags and suits and what is in them included: a rack's or bin's shelf, or an EVA
        /// locker's compartments. Never null.
        /// </summary>
        private static List<CondOwner> Inside(CondOwner store)
        {
            if (store == null) return new List<CondOwner>();
            if (store.objContainer != null) return store.objContainer.GetCOs(true, null) ?? new List<CondOwner>();
            return EvaLocker.Inside(store);
        }

        private static bool IsWearSlot(string slot)
        {
            return slot != null && (slot.StartsWith("shirt_", StringComparison.Ordinal) || slot.StartsWith("pants_", StringComparison.Ordinal) || slot == "head_out");
        }

        internal static void Make()
        {
            if (Made || DataHandler.dictInteractions == null || DataHandler.dictCOs == null || DataHandler.dictCTs == null || DataHandler.dictConds == null) return;
            try
            {
                JsonCond like;
                if (DataHandler.dictConds.TryGetValue("DcAtrophy02", out like) && like != null)
                {
                    JsonCond c = Copy(like);
                    Traverse t = Traverse.Create(c);
                    t.Property("strName").SetValue(Claimed);
                    t.Property("strNameFriendly").SetValue("Claimed");
                    t.Property("strDesc").SetValue("Somebody has claimed this as theirs.");
                    t.Property("strColor").SetValue("Neutral");
                    t.Property("nDisplaySelf").SetValue(0);
                    t.Property("nDisplayOther").SetValue(0);
                    DataHandler.dictConds[Claimed] = c;
                }
                if (like != null)
                    foreach (string sit in Uniform.Situations)
                    {
                        JsonCond u = Copy(like);
                        Traverse ut = Traverse.Create(u);
                        ut.Property("strName").SetValue(Uniform.Cond(sit));
                        ut.Property("strNameFriendly").SetValue("Uniform: " + sit);
                        ut.Property("strDesc").SetValue("What this person wears, by the ship's uniform sheet.");
                        ut.Property("strColor").SetValue("Neutral");
                        ut.Property("nDisplaySelf").SetValue(0);
                        ut.Property("nDisplayOther").SetValue(0);
                        DataHandler.dictConds[Uniform.Cond(sit)] = u;
                    }
                DataHandler.dictCTs["TAsUnclaimed"] = new CondTrigger("TAsUnclaimed", null, new[] { Claimed }, null, null);
                DataHandler.dictCTs["TAsClaimed"] = new CondTrigger("TAsClaimed", new[] { Claimed }, null, null, null);

                JsonInteraction equip;
                if (!DataHandler.dictInteractions.TryGetValue("EquipItem", out equip) || equip == null) return;
                JsonInteraction claim = Copy(equip);
                claim.strName = ClaimIa; claim.strTitle = "Claim as Mine"; claim.strDesc = "[us] [claims] [them].";
                claim.strTooltip = "Marks this as yours. Other crew leave it alone unless you tell them otherwise.";
                claim.aInverse = null; claim.CTTestThem = "TAsUnclaimed"; claim.bOpener = true;
                DataHandler.dictInteractions[ClaimIa] = claim;
                JsonInteraction release = Copy(claim);
                release.strName = ReleaseIa; release.strTitle = "Release Claim"; release.strDesc = "[us] [gives] up the claim on [them].";
                release.strTooltip = "Puts this back in common use."; release.CTTestThem = "TAsClaimed";
                DataHandler.dictInteractions[ReleaseIa] = release;
                JsonInteraction change = Copy(equip);
                change.strName = ChangeIa; change.strTitle = "Change"; change.strDesc = "[us] [changes] at [them].";
                change.aInverse = null; change.CTTestThem = null; change.bOpener = false; change.fDuration = 0.0056;      // twenty seconds
                DataHandler.dictInteractions[ChangeIa] = change;
                JsonInteraction swap = Copy(change);
                swap.strName = SwapIa; swap.strTitle = "Swap O2 Bottle"; swap.strDesc = "[us] [swaps] the O2 bottle in [us.their] suit at [them].";
                swap.fDuration = 0.0028;      // ten seconds
                DataHandler.dictInteractions[SwapIa] = swap;
                Words.Parse(swap, "[us] [swaps] an O2 bottle at [them].");
                swap.strDesc = "[us] [swaps] an O2 bottle at [them].";
                JsonInteraction self;
                if (DataHandler.dictInteractions.TryGetValue("AIModeDisable", out self) && self != null)
                {
                    string[][] orders =
                    {
                        new[] { OrderDuty, "Change: Duty Outfit", "Pressure suit on, helmet on its clip. Walks to wherever the kit is kept." },
                        new[] { OrderEva, "Change: EVA Suit", "EVA suit and helmet on, ready to go outside. Walks to wherever the kit is kept." },
                        new[] { OrderOff, "Change: Off-Duty Clothes", "Suit put away, own clothes on. Walks to wherever they are kept." },
                    };
                    foreach (string[] o in orders)
                    {
                        JsonInteraction order = Copy(self);
                        order.strName = o[0]; order.strTitle = o[1]; order.strDesc = "[us] [is] going to change."; order.strTooltip = o[2];
                        DataHandler.dictInteractions[o[0]] = order;
                        Words.Parse(order, order.strDesc);
                    }
                }
                foreach (JsonInteraction ours in new[] { claim, release, change })
                {
                    Words.Parse(ours, ours.strDesc);
                    Words.Parse(ours, ours.strTooltip);
                }

                int lockers = 0, garments = 0;
                foreach (KeyValuePair<string, JsonCondOwner> kv in DataHandler.dictCOs)
                {
                    JsonCondOwner def = kv.Value;
                    if (def == null) continue;
                    bool locker = IsLockerDef(kv.Key) && (def.strContainerCT != null || EvaLocker.IsInstalledDef(kv.Key));
                    bool garment = def.mapSlotEffects != null && def.mapSlotEffects.Length > 0
                        && (IsWearSlot(def.mapSlotEffects[0]) || def.mapSlotEffects[0] == "shoeL" || def.mapSlotEffects[0] == "shoeR");
                    if (!locker && !garment) continue;
                    List<string> ias = new List<string>(def.aInteractions ?? new string[0]);
                    if (!ias.Contains(ClaimIa)) { ias.Add(ClaimIa); ias.Add(ReleaseIa); }
                    def.aInteractions = ias.ToArray();
                    if (locker) lockers++; else garments++;
                }
                Made = true;
                Plugin.Log.LogInfo("Outfits: " + lockers + " kinds of locker and " + garments + " kinds of clothing can be claimed.");
            }
            catch (Exception e) { Plugin.Once("Setting up outfits failed", e); }
        }

        // ---- claims ----
        private static string Note(CondOwner co, string key)
        {
            Dictionary<string, string> map;
            string v;
            return co != null && co.mapGUIPropMaps != null && co.mapGUIPropMaps.TryGetValue(Key, out map) && map != null && map.TryGetValue(key, out v) ? v : null;
        }

        private static void Note(CondOwner co, string key, string value)
        {
            if (co.mapGUIPropMaps == null) co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            Dictionary<string, string> map;
            if (!co.mapGUIPropMaps.TryGetValue(Key, out map) || map == null) co.mapGUIPropMaps[Key] = map = new Dictionary<string, string>();
            if (value == null) map.Remove(key); else map[key] = value;
        }

        internal static string Owner(CondOwner thing) { return thing != null && thing.GetCondAmount(Claimed) > 0.0 ? Note(thing, "owner") : null; }

        /// <summary>Whose it is, counting the locker it sits in: null if it is in common use.</summary>
        internal static string OwnerOf(CondOwner thing)
        {
            string own = Owner(thing);
            if (own != null) return own;
            for (CondOwner p = thing != null ? thing.objCOParent : null; p != null; p = p.objCOParent)
            {
                if (p.HasCond("IsHuman")) return null;
                own = Owner(p);
                if (own != null) return own;
            }
            return null;
        }

        internal static bool Allowed(CondOwner who, CondOwner thing)
        {
            string own = OwnerOf(thing);
            return own == null || (who != null && own == who.strID);
        }

        internal static void Claim(CondOwner who, CondOwner thing)
        {
            if (who == null || thing == null) return;
            if (Note(thing, "base") == null) Note(thing, "base", thing.strNameFriendly ?? "");
            Note(thing, "owner", who.strID);
            thing.SetCondAmount(Claimed, 1.0);
            string first = (who.strNameFriendly ?? "").Split(' ')[0];
            thing.strNameFriendly = Note(thing, "base") + " (" + first + ")";
        }

        private static CondTrigger everything;

        /// <summary>
        /// The game marks whatever a person has on them as "carried", and refuses to let anyone else pick such
        /// a thing up. The mark has to follow the facts: on for what is on a person, off for what is not. A suit
        /// put in a locker must not leave its battery and pockets still marked as carried.
        /// </summary>
        private static void Carried(CondOwner thing)
        {
            if (thing.objCOParent == null && thing.coStackHead == null) { if (thing.HasCond("IsCarried")) thing.ZeroCondAmount("IsCarried"); return; }
            CondOwner root = thing.RootParent();
            bool held = root != null && root != thing && root.IsHumanOrRobot;
            bool marked = thing.HasCond("IsCarried");
            if (held && !marked) thing.SetCondAmount("IsCarried", 1.0);
            else if (!held && marked) thing.ZeroCondAmount("IsCarried");
        }

        /// <summary>Straight after moving something on or off a person: it and everything in it.</summary>
        internal static void Recarry(CondOwner item)
        {
            Carried(item);
            List<CondOwner> inside = item.GetCOs(true, null);
            if (inside != null) foreach (CondOwner c in inside) if (c != null) Carried(c);
        }

        /// <summary>
        /// The game saves who claimed a thing but not the name we gave it, so after loading a save the
        /// "(Name)" is gone. This puts it back on anything aboard that is claimed, worn items included.
        /// </summary>
        private static void Relabel(Ship ship)
        {
            if (everything == null) everything = new CondTrigger("AsEverything", null, null, null, null);
            List<CondOwner> all = ship.GetCOs(everything, true, false, true) ?? new List<CondOwner>();
            foreach (CondOwner person in ship.GetPeople(false))                 // and what people are wearing and carrying
                if (person != null) { List<CondOwner> on = person.GetCOs(true, null); if (on != null) all.AddRange(on); }
            foreach (CondOwner thing in all)
            {
                if (thing == null || thing.IsHumanOrRobot) continue;
                Carried(thing);
                if (thing.mapGUIPropMaps == null) continue;
                string own = Note(thing, "owner"), was = Note(thing, "base");
                // Where you put a thing is where it lives: if it is sitting in a locker other than the one
                // noted as its home, you moved it, and that locker is its home now.
                string home = Note(thing, "home");
                if (home != null || own != null)
                {
                    CondOwner sits = Holder(thing);
                    // An EVA locker is home only to the suits on its hooks (and what rides on them): a pressure suit left
                    // on its shelf while its wearer is out keeps its own home.
                    if (sits != null && sits.strID != home && (Owner(sits) != null || !KeptStocked(sits)) && (!EvaLocker.IsInstalledDef(sits.strCODef) || EvaLocker.OnHook(thing))) Note(thing, "home", sits.strID);
                }
                if (Note(thing, "evaShelf") != null && EvaLocker.ShelfBay(thing) < 0) Note(thing, "evaShelf", null);
                if (own == null || was == null) continue;
                CondOwner who;
                if (!DataHandler.mapCOs.TryGetValue(own, out who) || who == null) continue;
                string label = was + " (" + (who.strNameFriendly ?? "").Split(' ')[0] + ")";
                if (thing.strNameFriendly != label) thing.strNameFriendly = label;
                if (!thing.HasCond(Claimed)) thing.SetCondAmount(Claimed, 1.0);
            }
        }

        internal static void Release(CondOwner thing)
        {
            if (thing == null) return;
            string was = Note(thing, "base");
            if (was != null) thing.strNameFriendly = was;
            Note(thing, "owner", null);
            thing.ZeroCondAmount(Claimed);
        }

        // ---- what is what ----
        private static bool IsSuit(CondOwner item) { return item != null && (item.HasCond("IsEVASuit") || item.HasCond("IsPSSuit")); }
        private static bool IsHelmet(CondOwner item) { return item != null && (item.HasCond("IsEVAHelmet") || item.HasCond("IsPSHelmet")); }

        private static string SlotFor(CondOwner item)
        {
            if (item == null || item.mapSlotEffects == null) return null;
            foreach (string slot in item.mapSlotEffects.Keys) if (IsWearSlot(slot)) return slot;
            return null;
        }

        private static List<CondOwner> Worn(CondOwner co)
        {
            List<CondOwner> worn = new List<CondOwner>();
            if (co.compSlots == null) return worn;
            foreach (string name in WornSlots)
            {
                Slot slot = co.compSlots.GetSlot(name);
                if (slot == null || slot.aCOs == null) continue;
                foreach (CondOwner item in slot.aCOs) if (item != null && !worn.Contains(item)) worn.Add(item);
            }
            return worn;
        }

        private static bool Safe(Ship ship, Vector2 at)
        {
            string why;
            return Safe(ship, at, out why);
        }

        /// <summary>
        /// Breathable where they stand. The spot is looked up across everything docked together: the ship a
        /// person is counted as aboard is not always the one their feet are on, at a station least of all.
        /// </summary>
        private static bool Safe(Ship ship, Vector2 at, out string why)
        {
            why = null;
            if (ship == null) { why = "no ship"; return false; }
            Room room = ship.GetRoomAtWorldCoords1(at, true);
            if (room == null) { why = "no compartment found at " + at.x.ToString("0.0") + "," + at.y.ToString("0.0") + " from " + ship.strRegID; return false; }
            return AirFit(room, out why);
        }

        /// <summary>The test behind Safe, for a room already found: not open to space, 50 kPa and 17 kPa of oxygen.</summary>
        private static bool AirFit(Room room, out string why)
        {
            why = null;
            if (room == null) { why = "no compartment"; return false; }
            if (room.Void) { why = "open to space"; return false; }
            if (room.CO == null) { why = "compartment has no air record"; return false; }
            double p = room.CO.GetCondAmount("StatGasPressure");
            if (p < 50.0) { why = "pressure " + p.ToString("0.0") + " kPa"; return false; }
            // The stock survival check counts air with less than 17 kPa of oxygen as having none.
            double o2 = room.CO.GetCondAmount("StatGasPpO2");
            if (o2 < 17.0) { why = "oxygen " + o2.ToString("0.0") + " kPa"; return false; }
            return true;
        }

        /// <summary>
        /// The room a thing is in, found the way the game finds it. A person: the room the game keeps for them as
        /// they walk (Pathfinder sets currentRoom from the tile underfoot). An installed fitting: the room whose list
        /// it was entered in when the ship's rooms were built (Ship.CreateRooms and Ship.AddCO, through
        /// Tile.AddToRoom). Failing those, the game's own fallback in Tile.AddToRoom: the tile under it, and if that
        /// tile has no room (a fitting hung on a wall stands on the wall tile, and a 2x2 one's centre is on a tile
        /// corner that rounds onto whichever tile is beside it), the tile at its "use" point, where people stand
        /// to use it. The tile lookups go through the ship's own grid (Ship.GetTileAtWorldCoords1), which is the
        /// one the game uses for everything aboard, under way or not. Null if none of these finds a room.
        /// </summary>
        internal static Room RoomOf(CondOwner thing)
        {
            if (thing == null || thing.bDestroyed) return null;
            Room kept = Current(thing.currentRoom) ? thing.currentRoom : null;
            if (kept != null && thing.IsHumanOrRobot) return kept;
            Ship ship = thing.ship;
            if (ship == null) return kept;
            if (thing.HasCond("IsInstalled"))
            {
                Room listed = Listing(ship, thing);
                if (listed != null) return listed;
            }
            if (thing.tf != null)
            {
                Tile t = ship.GetTileAtWorldCoords1(thing.tf.position.x, thing.tf.position.y, true);
                if (t != null && Current(t.room)) return t.room;
                Vector2 use = thing.GetPos("use", false);
                t = ship.GetTileAtWorldCoords1(use.x, use.y, true);
                if (t != null && Current(t.room)) return t.room;
            }
            return kept;
        }

        private static bool Current(Room r) { return r != null && r.CO != null && !r.CO.bDestroyed; }

        /// <summary>The room, aboard this ship or one docked with it, whose list of fittings holds this one.</summary>
        private static Room Listing(Ship ship, CondOwner thing)
        {
            Room r = Listed(ship, thing);
            if (r != null) return r;
            IReadOnlyList<Ship> docked = null;
            try { docked = ship.GetAllDockedShips(); } catch (Exception) { docked = null; }
            if (docked != null)
                foreach (Ship s in docked)
                    if (s != null && s != ship && (r = Listed(s, thing)) != null) return r;
            return null;
        }

        private static Room Listed(Ship ship, CondOwner thing)
        {
            if (ship == null || ship.aRooms == null) return null;
            foreach (Room r in ship.aRooms)
                if (Current(r) && r.aCos != null && r.aCos.Contains(thing)) return r;
            return null;
        }

        private static readonly HashSet<string> Unplaced = new HashSet<string>();

        /// <summary>A room that cannot be found for a thing is noted in the log once per thing, not on every decision.</summary>
        private static void NoteUnplaced(CondOwner thing, string use)
        {
            if (thing == null || thing.strID == null || !Unplaced.Add(thing.strID + "|" + use)) return;
            string at = thing.tf != null ? thing.tf.position.x.ToString("0.0") + "," + thing.tf.position.y.ToString("0.0") : "?";
            Plugin.Log.LogInfo("Outfits: cannot tell which compartment " + thing.strName + " (" + thing.strID.Substring(0, Math.Min(8, thing.strID.Length)) + ") at " + at + " on " + (thing.ship != null ? thing.ship.strRegID : "no ship") + " is in; " + use);
        }

        /// <summary>The air where a thing stands is fit to change in; known is false if its room cannot be found.</summary>
        private static bool SafeAt(CondOwner thing, out string why, out bool known)
        {
            Room room = RoomOf(thing);
            known = room != null;
            if (room == null) { why = "no compartment found"; return false; }
            return AirFit(room, out why);
        }

        private static bool SafeHere(CondOwner co) { string why; return SafeHere(co, out why); }

        /// <summary>The air where a person stands is fit to change in: their own room as the game keeps it, else the spot underfoot.</summary>
        private static bool SafeHere(CondOwner co, out string why)
        {
            bool known;
            if (SafeAt(co, out why, out known)) return true;
            return !known && co.ship != null && co.tf != null && Safe(co.ship, co.tf.position, out why);
        }

        // ---- helmets: on for airless space, off again in good air ----
        private const double HelmetPressure = 50.0;   // kPa: the stock harm thresholds are 16 (gasping) and 3 (ebullism)
        private const double HelmetO2 = 20.0;         // kPa: the stock "Norm O2" threshold, below which the helmet's own feed starts
        private const double HelmetCO2 = 3.0;         // kPa: the stock "unsafe" CO2 level
        private const double HelmetSmoke = 0.2;       // kPa: the stock "unsafe" smoke level
        private static readonly Dictionary<CondOwner, double> Airless = new Dictionary<CondOwner, double>();   // last seen in air not fit to breathe

        /// <summary>
        /// The air of the room they are actually standing in is fit to breathe without a helmet, by the game's
        /// own harm thresholds: total pressure well above where gasping starts, oxygen at the game's "Norm O2"
        /// level, carbon dioxide and smoke below the game's "unsafe" levels, and the room not open to space.
        /// </summary>
        private static bool Breathes(CondOwner co, out string why, out double p, out double o2)
        {
            why = null; p = 0.0; o2 = 0.0;
            Room room = RoomOf(co);
            if (room == null) { why = "no compartment here (outside?)"; return false; }
            if (room.Void) { why = "open to space"; return false; }
            if (room.CO == null) { why = "compartment has no air record"; return false; }
            p = room.CO.GetCondAmount("StatGasPressure");
            o2 = room.CO.GetCondAmount("StatGasPpO2");
            if (p < HelmetPressure) { why = "pressure " + p.ToString("0.0") + " kPa, under " + HelmetPressure.ToString("0") ; return false; }
            if (o2 < HelmetO2) { why = "oxygen " + o2.ToString("0.0") + " kPa, under " + HelmetO2.ToString("0"); return false; }
            double co2 = room.CO.GetCondAmount("StatGasPpCO2"), smoke = room.CO.GetCondAmount("StatGasPpSmoke");
            if (co2 >= HelmetCO2) { why = "CO2 " + co2.ToString("0.00") + " kPa"; return false; }
            if (smoke >= HelmetSmoke) { why = "smoke " + smoke.ToString("0.00") + " kPa"; return false; }
            return true;
        }

        /// <summary>
        /// Where they are walking right now, if a helmet is needed there, or null: the thing their current action
        /// is aimed at, or the end of the walk they are on, is on another ship, in a room not fit to breathe or
        /// open to space, or out in space; or a tile on the way there is. Only what they are doing now counts, not
        /// jobs further down their list, and not the mere existence of work on a wreck.
        ///
        /// sure: only what is known counts (to put a helmet ON, the room must be found and be bad, or the spot be
        /// off the ship or out in space). Otherwise a place whose room cannot be found counts too (to keep one on:
        /// if unsure, it stays on). The text says what was found: the thing, its room and the room's air.
        /// </summary>
        private static string HeadingOut(CondOwner co, bool sure)
        {
            bool crossing;
            return HeadingOut(co, sure, out crossing);
        }

        /// <summary>The same; crossing is true when the only reason is the way there (a walk through an airless room aboard to good air).</summary>
        private static string HeadingOut(CondOwner co, bool sure, out bool crossing)
        {
            crossing = false;
            string where;
            Interaction now = co.GetInteractionCurrent();
            CondOwner aim = now != null && now.strName != ChangeIa ? now.objThem : null;
            if (aim != null)
            {
                int b = Bound(co, aim, out where);
                if (b > 0 || (b < 0 && !sure)) return "headed for " + where;
            }
            Pathfinder pf = co.Pathfinder;
            Tile dest = pf != null ? pf.tilDest : null;
            if (dest == null) return null;
            if (dest.tf != null && co.tf != null && Vector2.Distance(dest.tf.position, co.tf.position) > 0.5f
                && dest.coProps != null && dest.coProps != aim)
            {
                int b = Bound(co, dest.coProps, out where);
                if (b > 0 || (b < 0 && !sure)) return "the end of the walk, " + where;
            }
            // The way there: a walk to good air that crosses an airless room (a pumped-down vestibule).
            List<Tile> path = pf.currentPath;
            if (path != null)
                for (int i = 0; i < path.Count && i < 80; i++)
                {
                    Tile t = path[i];
                    if (t == null) continue;
                    int b = TileAir(t, out where);
                    if (b > 0 || (b < 0 && !sure)) { crossing = where == null || where.IndexOf("out in space", StringComparison.Ordinal) < 0; return "the way there, " + where; }
                }
            return null;
        }

        /// <summary>
        /// Whether a helmet is needed at a thing they are going to: 1 yes, known (on another ship, or its room was
        /// found and is not fit to breathe, or it is out in space); 0 no (its room was found, with good air);
        /// -1 cannot tell (no room found). A floor tile (the game's "TIL") is judged by the tile itself.
        /// </summary>
        private static int Bound(CondOwner co, CondOwner target, out string where)
        {
            where = null;
            if (target == null || target == co || target.tf == null || target.ship == null) return 0;
            Tile tile = target.GetComponent<Tile>();
            if (tile != null && target.ship == co.ship) return TileAir(tile, out where);
            string name = target.strName + " (" + Short(target.strID) + ")";
            Room room = RoomOf(target);
            if (target.ship != co.ship)
            {
                // Another ship: judged by its own compartment's air when that can be found (a docked station or
                // ship with good air needs no helmet; the way across is still checked tile by tile).
                string bad;
                if (room != null && AirFit(room, out bad)) return 0;
                where = name + " on " + target.ship.strRegID + ", another ship" + (room != null && room.CO != null ? ", compartment " + Short(room.CO.strID) + " at " + room.CO.GetCondAmount("StatGasPressure").ToString("0.0") + " kPa" : "");
                return 1;
            }
            if (room == null) { NoteUnplaced(target, "for helmets: kept on if already on, never put on for it"); where = name + ": compartment not found"; return -1; }
            return RoomAir(room, name, out where);
        }

        /// <summary>The same for a tile: its own room as the game keeps it, else the room at its spot; no room and not part of the ship is open space.</summary>
        private static int TileAir(Tile t, out string where)
        {
            where = null;
            string name = "tile at " + (t.tf != null ? t.tf.position.x.ToString("0.0") + "," + t.tf.position.y.ToString("0.0") : "?");
            Room room = Current(t.room) ? t.room : null;
            if (room == null && t.coProps != null && t.coProps.ship != null && t.tf != null) room = t.coProps.ship.GetRoomAtWorldCoords1(t.tf.position, true);
            if (room == null)
            {
                if (!t.bShipTile) { where = name + ", out in space (not part of the ship)"; return 1; }
                where = name + ": compartment not found";
                return -1;
            }
            return RoomAir(room, name, out where);
        }

        private static int RoomAir(Room room, string name, out string where)
        {
            where = null;
            if (room.CO == null) { where = name + ": the compartment has no air record"; return -1; }
            string bad;
            if (AirFit(room, out bad)) return 0;
            where = name + " in compartment " + Short(room.CO.strID) + " at " + room.CO.GetCondAmount("StatGasPressure").ToString("0.0") + " kPa, O2 "
                + room.CO.GetCondAmount("StatGasPpO2").ToString("0.0") + " kPa (" + bad + ")";
            return 1;
        }

        private static string Short(string id) { return string.IsNullOrEmpty(id) ? "?" : id.Substring(0, Math.Min(8, id.Length)); }

        /// <summary>
        /// Every decision tick, for each of your people in a suit with auto-task on: the helmet goes on before
        /// airless space and comes off again in good air, whoever put it on, without stopping what they are doing.
        /// On only for air not fit to breathe where they stand, a walk known to lead somewhere without air (see
        /// HeadingOut), or an air emergency called by the watch. It stays on for those, while a change to the EVA
        /// suit you ordered is under way, when the sheet asks for EVA dress in the situation in force (other than
        /// EVA work, where it means the suit, not the helmet), while they may be walking out (if unsure, it stays
        /// on), and for a short hold after coming in. A pressure suit with a bottle fitted keeps it on in good air
        /// only for walking out: sealed, its vent burns the bottle, so neither the emergency, the hold nor the sheet
        /// keeps it on. Off means onto the suit's clip, or into a pocket or bag. With auto-task off the mod never
        /// touches it.
        /// </summary>
        private static void Helmets(CondOwner co)
        {
            if (co.compSlots == null || co.HasCond("IsInCombat") || co.HasCond("IsAIManual")) return;
            string why; double p, o2;
            bool good = Breathes(co, out why, out p, out o2);
            double now = StarSystem.fEpoch, since;
            if (!good) Airless[co] = now;
            bool on = HelmetOn(co);
            CondOwner suit = SuitOn(co);
            // To put it on, only a walk known to lead to bad air; to keep it on, one that might.
            bool crossing = false;
            string going = good ? HeadingOut(co, !on, out crossing) : null;
            // No suit at all and the air here gone bad (a wreck's room losing pressure, a door opened to vacuum):
            // all they can do is run for good air, ahead of everything but your direct orders, and it is called out.
            // Not while already walking to good air (a brief crossing of a pumped-down vestibule, say).
            if (!good && suit == null && Plugin.SuitSafety.Value)
            {
                if (!WalkingToGoodAir(co))
                {
                    Watchkeeping.AirBad(co, why);
                    HeadForAir(co, "the air here is not breathable and they have no suit (" + why + ")");
                }
                return;
            }
            SuitKit kit = SuitCheck(co);
            if (on) { if (!Sealed.ContainsKey(co)) Sealed[co] = now; }
            else { Sealed.Remove(co); Co2Seen.Remove(co); }
            // The suit's own air, watched whatever the helmet is on for: running low, it comes off in good air
            // (to be sealed again later on fresh air if still needed), or they turn back for good air.
            if (on && Plugin.SuitSafety.Value && suit != null)
            {
                string low = AirLow(co, kit, good, now);
                if (low != null)
                {
                    if (good)
                    {
                        if (LowerHelmet(co))
                        {
                            Aired[co] = now;
                            Sealed.Remove(co);
                            Why(co, "takes the helmet off to air the suit: " + low, " (room " + p.ToString("0") + " kPa, O2 " + o2.ToString("0.0") + " kPa)");
                        }
                        else Why(co, "cannot take the helmet off to air the suit (no clip or room to carry it): " + low);
                        return;
                    }
                    // Out of good air with no bottle sustaining the suit: one they carry goes in now, since sustained
                    // air is what they need here; else they turn back.
                    if (!kit.Sustains && FetchBottle(co, kit, true, "needs sustained air out of good air: " + low, 1.0, true)) return;
                    Watchkeeping.SuitAirLow(co, low);
                    HeadForAir(co, low);
                    return;
                }
            }
            bool psBottle = Plugin.SuitSafety.Value && suit != null && !kit.Eva && kit.Bottle != null;
            if (!on)
            {
                bool alarm = Uniform.Emergency(co.ship);
                if (suit == null || (good && going == null && !alarm)) return;
                bool have = false;
                List<CondOwner> carried = co.GetCOs(true, null);
                if (carried != null) foreach (CondOwner item in carried) if (item != null && IsHelmet(item) && !item.HasCond("IsDamaged")) { have = true; break; }
                if (!have) return;
                string job = null;
                int tiles = -1;
                string purpose;
                if (!good) purpose = "air";
                else if (going == null) purpose = "emergency";
                else
                {
                    job = LongJob(co);
                    tiles = ExposedTiles(co, crossing);
                    purpose = job == null && tiles >= 0 && tiles <= Plugin.SuitShortTripTiles.Value ? "short" : "long";
                }
                // A pressure suit's bottle is kept out of it when trapped air will do: sealed, its vent would burn it.
                if (psBottle && (purpose == "emergency" || purpose == "short") && PullBottle(co, kit, purpose == "short" ? "a short trip on trapped air" : "an air emergency in good air"))
                    kit = SuitCheck(co);
                // In bad air, sustained air is what they need: a bottle they carry goes into the suit at once.
                if (purpose == "air" && Plugin.SuitSafety.Value && !kit.Sustains && !kit.Damaged && FetchBottle(co, kit, true, "the air here is not breathable", 1.0, true))
                    kit = SuitCheck(co);
                string no;
                if (!MaySeal(co, kit, purpose, tiles, now, out no))
                {
                    // A brief crossing (a few tiles of a pumped-down airlock) needs no suit: they go on unsealed.
                    if (purpose == "short" && tiles >= 0 && tiles <= Plugin.SuitBriefCrossingTiles.Value)
                    { Why(co, "crosses a few tiles of bad air unsealed: " + no, " (" + tiles + " tiles)"); return; }
                    NotSealed(co, kit, purpose, going, job, tiles, no);
                    return;
                }
                if (HelmetUp(co))
                {
                    Sealed[co] = now;
                    Why(co, "puts the helmet on: " + (!good ? "the air here is not breathable" : going == null ? "an air emergency is in force" : purpose == "short" ? (crossing ? "crossing an airless room" : "a short trip into airless space") : job != null ? "going to work in airless space" : "a long walk in airless space"),
                        (!good ? " (" + why + ")" : going != null ? " (" + going + (job != null ? "; job: " + job : "") + ")" : "") + "; " + AirNote(kit, purpose, tiles));
                }
                return;
            }
            string keep = null, detail = null, order;
            bool spare = false;     // a pressure suit's bottle spared: the helmet comes off where it would have stayed on
            if (!good) { keep = "the air here is not breathable"; detail = " (" + why + ")"; }
            else if (Ordered.TryGetValue(co, out order) && order == "EVA") keep = "changing into the EVA suit you ordered";
            else if (going != null) { keep = "walking out"; detail = " (" + going + ")"; }
            else if (SuitingUp(co, now, out string upFor)) { keep = "the game put it on to take them through an airlock to a job"; detail = " (" + upFor + ")"; }
            else if (Uniform.Emergency(co.ship)) { if (psBottle) spare = true; else keep = "an air emergency is in force"; }
            else if (Airless.TryGetValue(co, out since) && now >= since && now - since < Plugin.HelmetHoldMinutes.Value * 60.0)
            { if (psBottle) spare = true; else { keep = "just came in from airless space (hold)"; detail = " (" + (now - since).ToString("0") + " s ago)"; } }
            else if (!psBottle)
            {
                bool duty = OnDuty(co), waiting = duty && SuitWorkWaiting(co);
                string situation = Uniform.Situation(co, duty, waiting);
                if (situation != "EvaWork" && Uniform.Get(co, situation) == Uniform.Eva) { keep = "the uniform sheet asks for EVA dress"; detail = " (" + Uniform.Title(situation) + ")"; }
            }
            if (keep != null) { Why(co, "keeps the helmet on: " + keep, detail); return; }
            if (LowerHelmet(co))
            {
                Why(co, "takes the helmet off in good air" + (spare ? ": a pressure suit sealed with a bottle fitted vents it away" : ""), " (" + p.ToString("0") + " kPa, O2 " + o2.ToString("0.0") + " kPa" + (psBottle ? "; " + BottleText(kit) : "") + ")");
                // Back in from airless space: an EVA suit whose bottle or battery could not do GoOutMinutes of work
                // gets the emptiest bottle aboard that can (live play only). Not for a pressure suit: a bottle goes
                // into one only when sustained air is needed.
                if (Plugin.SuitSafety.Value && Airless.TryGetValue(co, out since) && now >= since && now - since < 600.0 && kit.Suit != null && kit.Eva && !kit.Damaged && (!kit.Sustains || kit.Minutes < Plugin.SuitGoOutMinutes.Value))
                    FetchBottle(co, kit, false, "back in from airless space", Plugin.SuitGoOutMinutes.Value);
            }
            else Why(co, "keeps the helmet on: could not clip it to the suit or carry it");
        }

        // ---- the game's own suit-up for an airlock ----
        //
        // How the game does it (WorkManager, the same in 1.1.0.4, 1.1.0.7 and 1.1.0.13): looking for work for someone on
        // auto-task (ClaimNextTask), it tests a job once as if their helmet were on (IsAirtightFake) and once as they
        // are. A door with a pressure difference across it (an airlock to vacuum, a pumped-down vestibule) opens only
        // for someone airtight, so when only the first test passes, HandleSuitRequirement finds them a helmet (and a
        // suit if need be), sets the pledge AIEquipSpaceSuitAndHelmet ("getting a space suit and helmet before using
        // airlock") and leaves the job listed, its interaction holding the failed test's reasons. With the helmet on,
        // the pledge (PledgeWearSuit.Do) hands that interaction to ClaimTaskDirect, which builds a second task for it:
        // AddTask refuses it as a copy of the one still listed, so ClaimTaskDirect writes those reasons, from before the
        // helmet went on, to the action log as a refusal ("Unable to comply. Cannot reach X. Y cannot open airlock
        // without space helmet."), marks the task red, and nudges them (AINudge). The next search, helmet on, gives them
        // the job. (Someone with no suit on gets one first, and the pledge hands back as soon as it is on, before the
        // helmet: then the next search suits them up again, for the helmet, and the same refusal is written twice.)
        // Here that hand-back is skipped when it could only be refused that way, with the same nudge, so the job
        // follows as before without the stale refusal. From the helmet going on until the walk out is planned the
        // helmet is kept on (Helmets), so the next search does not find them bareheaded again.
        private class SuitUp { public Task2 Task; public double At; public bool HandedBack; }
        private static readonly Dictionary<CondOwner, SuitUp> SuitUps = new Dictionary<CondOwner, SuitUp>();
        private const double SuitUpHold = 120.0;      // game seconds at most that the helmet is kept on for it
        private static readonly FieldInfo ListedTasks = AccessTools.Field(typeof(WorkManager), "dictTasks2");
        private static readonly FieldInfo ActiveTasks = AccessTools.Field(typeof(WorkManager), "aTasksActive");

        /// <summary>The game has set its own suit-up for an airlock, for this job.</summary>
        internal static void SuitUpStarted(CondOwner co, Task2 task)
        {
            if (co == null || task == null || !Plugin.AirlockSuitUp.Value) return;
            if (SuitUps.Count > 100) SuitUps.Clear();
            SuitUps[co] = new SuitUp { Task = task, At = StarSystem.fEpoch };
        }

        /// <summary>
        /// The pledge handing the job back after the game's own suit-up: true to skip the game's ClaimTaskDirect, which
        /// could only refuse it as a copy of the task still listed. Only with auto-task on, and the helmet on (or the
        /// suit on and a helmet there for the game to fetch next); they are nudged to look for work at once, as the game
        /// does after its refusal.
        /// </summary>
        internal static bool HandBack(WorkManager wm, Interaction iact)
        {
            if (!Plugin.AirlockSuitUp.Value || wm == null || iact == null) return false;
            CondOwner co = iact.objUs, them = iact.objThem;
            SuitUp s;
            if (co == null || them == null || !SuitUps.TryGetValue(co, out s) || s.HandedBack || s.Task == null || s.Task.GetIA() != iact) return false;
            if (co.HasCond("IsAIManual")) { SuitUps.Remove(co); return false; }
            double now = StarSystem.fEpoch, bare;
            bool sealedUp = co.HasCond("IsAirtight");
            if (!sealedUp)
            {
                // The pledge hands back as soon as a suit it fetched is on, before the helmet: the next search sets the
                // suit-up again, for the helmet. Skipped that way only if a helmet is there for the game to find, and
                // once in five game minutes (a helmet that never goes on is the game's to refuse).
                SuitUps.Remove(co);
                bool again = PledgeWearSuit.ctWearingSuit.Triggered(co) && PledgeWearSuit.FindItem(co, PledgeWearSuit.ctHelmet) != null
                    && !(BareSkips.TryGetValue(co, out bare) && now >= bare && now - bare < 300.0);
                if (!again || !Listed(wm, iact))
                {
                    Plugin.Log.LogInfo("Outfits: " + co.strName + ": the game's own suit-up for an airlock did not get their helmet on; its refusal stands");
                    return false;
                }
                if (BareSkips.Count > 100) BareSkips.Clear();
                BareSkips[co] = now;
            }
            else if (!Listed(wm, iact)) return false;
            else { s.HandedBack = true; s.At = now; }
            wm.taskUpstream = null;
            JsonTicker nudge = new JsonTicker { strName = "AINudge", bQueue = true, fPeriod = 0.0, nClampMax = 1 };
            co.SetTickerTimeLeft(nudge, nudge.fPeriod);
            co.AddTicker(nudge);
            Plugin.Log.LogInfo("Outfits: " + co.strName + (sealedUp ? " has the helmet on" : " has the suit on, the helmet to follow,") + " to go through an airlock (the game's own suit-up) for "
                + (iact.strTitle ?? iact.strName) + " at " + them.strName + ": the job is taken up by their next look for work, without the game's stale refusal");
            return true;
        }

        private static readonly Dictionary<CondOwner, double> BareSkips = new Dictionary<CondOwner, double>();   // hand-back skipped with the helmet still to go on: when

        /// <summary>The game's AddTask would refuse a task for this interaction as a copy of one listed or under way.</summary>
        private static bool Listed(WorkManager wm, Interaction iact)
        {
            string id = iact.objThem.strID, duty = iact.strDuty, name = iact.strName;
            if (id == null || name == null || duty == null || Array.IndexOf(JsonCompanyRules.aDutiesNew, duty) < 0) return false;
            Dictionary<string, List<Task2>> lists = ListedTasks != null ? ListedTasks.GetValue(wm) as Dictionary<string, List<Task2>> : null;
            List<Task2> list;
            if (lists != null && lists.TryGetValue(duty, out list) && list != null)
                foreach (Task2 t in list) if (t != null && t.strTargetCOID == id && t.strInteraction == name) return true;
            List<Task2> active = ActiveTasks != null ? ActiveTasks.GetValue(wm) as List<Task2> : null;
            if (active != null) foreach (Task2 t in active) if (t != null && t.strTargetCOID == id && t.strInteraction == name) return true;
            return false;
        }

        /// <summary>
        /// The game itself is putting their helmet on, or has just put it on, to take them through an airlock to a job:
        /// it stays on until the walk there is planned or they are there (at most SuitUpHold); from then on the walk's
        /// own air decides. Ends as soon as they are doing anything else.
        /// </summary>
        private static bool SuitingUp(CondOwner co, double now, out string what)
        {
            what = null;
            SuitUp s;
            if (!Plugin.AirlockSuitUp.Value || !SuitUps.TryGetValue(co, out s)) return false;
            Task2 task = s.Task;
            if (task == null || now < s.At || now - s.At > SuitUpHold) { SuitUps.Remove(co); return false; }
            Interaction cur = co.GetInteractionCurrent();
            if (cur != null && cur.strName == task.strInteraction && cur.objThem != null && cur.objThem.strID == task.strTargetCOID)
            {
                Pathfinder pf = co.Pathfinder;
                if (pf == null || (pf.currentPath != null && pf.currentPath.Count > 0) || AtTarget(co, cur)) { SuitUps.Remove(co); return false; }
            }
            else if (cur != null && !(cur.strName != null && (cur.strName.StartsWith("QuickWait", StringComparison.Ordinal) || cur.strName == "EquipItem")))
            { SuitUps.Remove(co); return false; }
            CondOwner them = null;
            if (task.strTargetCOID != null && DataHandler.mapCOs != null) DataHandler.mapCOs.TryGetValue(task.strTargetCOID, out them);
            what = (task.strName ?? task.strInteraction) + (them != null ? " at " + them.strName : "") + (s.HandedBack ? "" : "; the helmet going on");
            return true;
        }

        private static bool AtTarget(CondOwner co, Interaction ia)
        {
            if (ia.strTargetPoint == null || ia.strTargetPoint == Interaction.POINT_REMOTE || co.tf == null) return true;
            Vector2 at = ia.objThem.GetPos(ia.strTargetPoint);
            return Vector2.Distance(at, co.tf.position) <= Math.Max(ia.fTargetPointRange, 1f) + 1f;
        }

        // ---- suit safety: nobody sealed in a suit that cannot keep them alive, and no bottle wasted ----
        //
        // How the game does it (1.1.0.4 data and code): putting a helmet on makes the wearer airtight, and the air of
        // the room they stand in is carved off into their own 0.125 m3 of gas (CondOwner, IsAirtight: CarveNewGas-
        // ContainerFromRoom); taking it off merges it back. They breathe that: 0.045 x ppO2 x 0.001 m3 a second of
        // oxygen turned into CO2 (gasrespires HumanO2), so trapped air loses about 0.42 kPa of O2 and gains as much
        // CO2 a minute. The game's oxygen debt starts under about 18.25 kPa (respiration against the 4-second Oxygen
        // ticker) and CO2 poisoning under way from about 1.15 kPa (where its CO2 term, 0.0121 x ppCO2^2 a second
        // on StatCO2Poison, overtakes the oxygen's 0.0000365 x ppO2^2 taken off it; 1.10 with the EVA suit's feed
        // holding O2 at 20 kPa; the first poisoning at 0.5), so on trapped room air with nothing clearing it
        // the first harm is CO2 poisoning at about 3.5 minutes (hypoxia about 9, deep hypoxia about 19).
        //
        // The suit feeds the helmet from the bottle in its pocket (pocket_EVAO2) whenever its oxygen is under the
        // game's "Norm O2" of 20 kPa. An EVA suit (HelmetO2, only while switched on) has a CO2 scrubber (HelmetCO2:
        // fVol 0.125 m3, the helmet's own volume, fConvRate 1, every second while the suit is worn and not off; its
        // IsReadyPumpAir is fixed, not switched by level) that takes all the helmet's CO2 each second it runs, so a
        // working one holds it under 0.01 kPa. It runs only when it finds both ends (GasPump.Respire2: the wearer,
        // and the room where they stand, else something airtight in the suit, which is the O2 bottle: where no
        // room is found the CO2 goes into the bottle, and saves show bottles holding some). Breathing does not
        // depend on effort in the game (HumanO2 has one rate; Ad Aspera's exercise breathing leaves suits alone).
        // Yet in play (1.1.0.13, mining an asteroid) a switched-on EVA suit with its bottle at 70% read 1.02 kPa,
        // so the scrubber can stop clearing for minutes, for reasons not known; hence a working EVA suit is called
        // out by EvaCautionCO2 and a rising reading (Co2Trend), not by the trapped-air timing. Its bottle only
        // replaces what is breathed: about 0.022 mol a minute, a full small bottle (25.47 mol) for about 19 hours;
        // its battery (0.82, drawn at 0.0000278 a second) runs about 8 hours.
        //
        // A pressure suit (HelmetO2Unpowered, no power) has no scrubber: its HelmetVent pumps 0.02 m3 of the
        // helmet's gas (16% of everything in it, nitrogen and oxygen too) out each second CO2
        // is between 0.3 and 3 kPa, and its feed then refills oxygen from the bottle with overshoot. That costs
        // about 2 mol a minute, and below about 3 mol the unpowered feed cannot keep up: a full small bottle gives
        // about 11 minutes. The vent's charge profile (chargeprofiles HelmetVent) needs an O2 bottle in the suit,
        // full or empty: with no bottle the vent never runs and trapped air lasts as above; with a spent bottle
        // fitted it dumps the trapped air and hypoxia comes within about a minute. A damaged suit feeds nothing.
        // The sealed wearer's own StatGasPpO2 and StatGasPpCO2 are the helmet's air, and are what is watched here.
        private const double BottleFull = 25.47;            // mol: a full O2 Bottle (ItmCanisterO2Small), if a bottle does not say
        private const double EvaMolPerMin = 0.022, EvaDeadMol = 0.3;     // EVA suit: breathed only; the feed keeps up to the last few tenths
        private const double PsMolPerMin = 2.0, PsDeadMol = 3.0;         // pressure suit: vented; under about 3 mol the feed falls behind
        private const double EvaPowerPerMin = 0.0000278 * 60.0;          // EVA suit draw (powerinfos EVA01ASuit, EVA11Suit: fAmount a second)
        private const double ShortTripMinutes = 3.0;                     // a bottle left in a pressure suit for a short trip must give this
        private static CondTrigger bottleCT, battCT;
        private static readonly Dictionary<CondOwner, double> Sealed = new Dictionary<CondOwner, double>();      // helmet on since
        private static readonly Dictionary<CondOwner, double> Aired = new Dictionary<CondOwner, double>();       // taken off to air the suit
        private static readonly Dictionary<CondOwner, double> Headed = new Dictionary<CondOwner, double>();      // sent for good air
        private static readonly Dictionary<CondOwner, double> Fitted = new Dictionary<CondOwner, double>();      // a bottle swapped in
        private static readonly Dictionary<CondOwner, double> BottleTried = new Dictionary<CondOwner, double>();
        private static readonly Dictionary<CondOwner, KeyValuePair<CondOwner, CondOwner>> BottleFor = new Dictionary<CondOwner, KeyValuePair<CondOwner, CondOwner>>();   // bottle, and the locker it is in
        internal const string SwapIa = "ASSwapBottle";
        private static readonly string[] Harm = { "DcOxygen02", "DcOxygen03", "DcCO2Poisoning01", "DcCO2Poisoning02", "DcCO2Poisoning02a", "DcCO2Poisoning03", "DcCO2Poisoning04", "DcCO2Poisoning05", "DcCO2Poisoning06", "DcCO2Poisoning07" };
        private static readonly string[] Passing = { "Walk", "Wait", "QuickWait", "QuickWaitWork", ChangeIa, SwapIa };

        private class SuitKit
        {
            public CondOwner Suit, Bottle;
            public double Mol, Fill, Power = 1.0, Minutes, PowerMinutes = double.MaxValue;
            public bool Feeds, Damaged, Eva;
            /// <summary>The bottle can keep them in air: it feeds, with minutes left for this suit above what its feed cannot deliver.</summary>
            public bool Sustains { get { return Feeds && Minutes > 0.0; } }
        }

        private static CondTrigger BottleCT() { if (bottleCT == null) bottleCT = DataHandler.GetCondTrigger("TIsFitContainerEVABottle"); return bottleCT; }

        private static double Full(CondOwner bottle)
        {
            double r = bottle != null ? bottle.GetCondAmount("StatRef") : 0.0;
            return r > 0.0 ? r : BottleFull;
        }

        /// <summary>Minutes of air this much oxygen gives in this kind of suit (see the notes above).</summary>
        private static double MinutesOf(bool eva, double mol)
        {
            return eva ? Math.Max(0.0, (mol - EvaDeadMol) / EvaMolPerMin) : Math.Max(0.0, (mol - PsDeadMol) / PsMolPerMin);
        }

        private static string Min(double minutes)
        {
            if (minutes >= 120.0) return (minutes / 60.0).ToString("0.0") + " h";
            return minutes.ToString(minutes < 10.0 ? "0.0" : "0") + " min";
        }

        /// <summary>The suit they wear: its bottle (the fullest in it), how full, minutes of air in it for this suit, whether it can feed the helmet, its battery if an EVA suit.</summary>
        private static SuitKit SuitCheck(CondOwner co)
        {
            SuitKit k = new SuitKit { Suit = SuitOn(co) };
            if (k.Suit == null) return k;
            k.Damaged = k.Suit.HasCond("IsDamaged");
            k.Eva = k.Suit.HasCond("IsEVASuit");
            List<CondOwner> held = k.Suit.GetCOs(true, BottleCT());
            if (held != null)
                foreach (CondOwner b in held)
                {
                    if (b == null || b.HasCond("IsDamaged")) continue;
                    double mol = b.GetCondAmount("StatGasMolO2");
                    if (k.Bottle == null || mol > k.Mol) { k.Bottle = b; k.Mol = mol; }
                }
            k.Fill = k.Bottle != null ? Math.Max(0.0, k.Mol / Full(k.Bottle)) : 0.0;
            if (k.Eva)
            {
                if (battCT == null) battCT = DataHandler.GetCondTrigger("TIsFitContainerEVABattery");
                double best = 0.0, charge = 0.0;
                List<CondOwner> batts = k.Suit.GetCOs(true, battCT);
                if (batts != null)
                    foreach (CondOwner b in batts)
                    {
                        double max = b != null ? b.GetCondAmount("StatPowerMax") : 0.0;
                        if (max > 0.0) { best = Math.Max(best, b.GetCondAmount("StatPower") / max); charge = Math.Max(charge, b.GetCondAmount("StatPower")); }
                    }
                bool off = k.Suit.HasCond("IsOff");
                k.Power = off ? 0.0 : best;
                k.PowerMinutes = off ? 0.0 : charge / EvaPowerPerMin;
            }
            // The bottle feeds the helmet: not from a damaged suit, nor from an EVA suit that is switched off.
            k.Feeds = k.Bottle != null && k.Mol > 0.1 && !k.Damaged && !(k.Eva && k.Suit.HasCond("IsOff"));
            k.Minutes = k.Feeds ? MinutesOf(k.Eva, k.Mol) : 0.0;
            return k;
        }

        /// <summary>The air trapped in their helmet, as the game keeps it on them while they are airtight.</summary>
        private static bool InsideAir(CondOwner co, out double o2, out double co2)
        {
            o2 = 0.0; co2 = 0.0;
            if (!co.HasCond("IsAirtight") || co.GasContainer == null || co.HasCond("IsGasContCarving")) return false;
            o2 = co.GetCondAmount("StatGasPpO2");
            co2 = co.GetCondAmount("StatGasPpCO2");
            return true;
        }

        /// <summary>
        /// The next real thing they are to do, if it is work in airless space, or null: past any walking and
        /// waiting at the head of their queue, an action that is a job (the game's "Work" kind, or one on the job
        /// list) at something needing a helmet (another ship without good air, an airless room, outside, or a
        /// place whose room cannot be found). Walking through or to a place is not work; starting a job there is.
        /// </summary>
        private static string LongJob(CondOwner co)
        {
            try
            {
                List<Interaction> q = co.aQueue;
                if (q == null) return null;
                for (int i = 0; i < q.Count && i < 8; i++)
                {
                    Interaction ia = q[i];
                    if (ia == null || Array.IndexOf(Passing, ia.strName) >= 0) continue;
                    CondOwner t = ia.objThem;
                    if (t == null || t == co) return null;
                    bool work = ia.strActionGroup == "Work";
                    if (!work)
                    {
                        CrewSim sim = CrewSim.objInstance;
                        work = sim != null && sim.workManager != null && sim.workManager.GetTask(t.strID, ia.strName) != null;
                    }
                    if (!work) return null;
                    string where;
                    if (Bound(co, t, out where) == 0) return null;
                    return ia.strName + " at " + (where ?? t.strName);
                }
            }
            catch (Exception e) { Plugin.Once("Reading someone's next job failed", e); }
            return null;
        }

        /// <summary>
        /// Tiles of the walk left that are in airless air: for a crossing (the walk ends in good air), up to the
        /// last airless tile on the way; otherwise the whole walk. -1 if unknown.
        /// </summary>
        private static int ExposedTiles(CondOwner co, bool crossing)
        {
            Pathfinder pf = co.Pathfinder;
            List<Tile> path = pf != null ? pf.currentPath : null;
            if (path == null) return -1;
            if (!crossing) return path.Count;
            int last = -1;
            for (int i = 0; i < path.Count && i < 400; i++)
            {
                Tile t = path[i];
                if (t == null) continue;
                string where;
                if (TileAir(t, out where) != 0) last = i + 1;
            }
            return last < 0 ? (path.Count <= 400 ? 0 : -1) : last;
        }

        /// <summary>
        /// Walking through airless space on a short trip: on a walk, and not to start a job in airless space.
        /// The bottle's minutes do not turn them back then; the helmet's own air does.
        /// </summary>
        private static bool OnShortTrip(CondOwner co)
        {
            Pathfinder pf = co.Pathfinder;
            return pf != null && pf.currentPath != null && pf.currentPath.Count > 0 && LongJob(co) == null;
        }

        private class Co2Reading { public double At, Co2, Poison; }
        private static readonly Dictionary<CondOwner, List<Co2Reading>> Co2Seen = new Dictionary<CondOwner, List<Co2Reading>>();

        /// <summary>
        /// The helmet's CO2 noted (one reading in 5 seconds, kept a minute, from this sealing only) and how it has
        /// moved since a reading at least 15 seconds old: "still rising (...)", "CO2 poisoning building (...)", or
        /// null if neither (or too soon to tell). A scrubber that has stopped lets CO2 rise about 0.1 kPa in 15 s.
        /// </summary>
        private static string Co2Trend(CondOwner co, double co2, double now)
        {
            double since;
            if (!Sealed.TryGetValue(co, out since)) since = now;
            List<Co2Reading> seen;
            if (!Co2Seen.TryGetValue(co, out seen)) { seen = new List<Co2Reading>(); Co2Seen[co] = seen; }
            seen.RemoveAll(r => r.At > now || r.At < since || now - r.At > 60.0);
            double poison = co.GetCondAmount("StatCO2Poison");
            if (seen.Count == 0 || now - seen[seen.Count - 1].At >= 5.0) seen.Add(new Co2Reading { At = now, Co2 = co2, Poison = poison });
            Co2Reading then = null;
            foreach (Co2Reading r in seen) if (now - r.At >= 15.0) then = r;
            if (then == null) return null;
            string span = " in " + (now - then.At).ToString("0") + " s";
            if (co2 - then.Co2 >= 0.05) return "still rising (+" + (co2 - then.Co2).ToString("0.00") + " kPa" + span + ")";
            if (poison > then.Poison + 0.0001) return "CO2 poisoning building (" + then.Poison.ToString("0.000") + " to " + poison.ToString("0.000") + span + ")";
            return null;
        }

        /// <summary>
        /// Why the air in their sealed suit is running low, or null. The game's own harm (hypoxia, CO2 poisoning)
        /// at once; else the helmet's oxygen or CO2 past the caution levels (oxygen not for a pressure suit its
        /// bottle feeds, whose vent swings it every few seconds; CO2 in a working EVA suit only at EvaCautionCO2
        /// and while still rising or poisoning is building; neither for 20 seconds after a bottle went in);
        /// out of good air and not passing through on a short trip, also a bottle or EVA battery with LowAirMinutes
        /// or less left for this suit. If the helmet's air cannot be read, sealed with no bottle sustaining it
        /// counts as low after 100 seconds (when trapped air reaches the CO2 caution).
        /// </summary>
        private static string AirLow(CondOwner co, SuitKit k, bool good, double now)
        {
            foreach (string h in Harm) if (co.HasCond(h)) return "they are already harmed (" + h + ")";
            double o2, co2, fitted;
            bool grace = Fitted.TryGetValue(co, out fitted) && now >= fitted && now - fitted < 20.0;
            if (InsideAir(co, out o2, out co2))
            {
                // A working EVA suit (on, bottle feeding) scrubs its helmet: called out only above EvaCautionCO2 while
                // CO2 is still rising or poisoning building, so a level it holds steady is not. Trapped air and
                // pressure suits keep the caution timed from sealing.
                if (k.Eva && k.Sustains)
                {
                    string trend = Co2Trend(co, co2, now);
                    if (!grace && trend != null && co2 >= Plugin.SuitEvaCautionCO2.Value) return "CO2 in the helmet " + co2.ToString("0.00") + " kPa, at or over " + Plugin.SuitEvaCautionCO2.Value.ToString("0.00") + " and " + trend + ": the EVA suit's scrubber is not clearing it";
                }
                else if (!grace && co2 >= Plugin.SuitCautionCO2.Value) return "CO2 in the helmet " + co2.ToString("0.00") + " kPa, at or over " + Plugin.SuitCautionCO2.Value.ToString("0.00") + (k.Sustains ? "" : " (on trapped air)");
                bool swings = !k.Eva && k.Sustains;
                if (!grace && !swings && o2 < Plugin.SuitCautionO2.Value) return "oxygen in the helmet " + o2.ToString("0.0") + " kPa, under " + Plugin.SuitCautionO2.Value.ToString("0.0") + (k.Sustains ? "" : k.Bottle != null && !k.Eva ? " (the pressure suit's spent bottle lets its vent dump the air)" : " (on trapped air)");
            }
            else if (!k.Sustains)
            {
                double since;
                if (Sealed.TryGetValue(co, out since) && now - since > 100.0) return "sealed " + (now - since).ToString("0") + " s with no bottle sustaining it (the helmet's air could not be read)";
            }
            if (!good)
            {
                if (k.Eva && k.Bottle != null && !k.Feeds && !k.Damaged) return "the EVA suit is switched off (flat battery?): its bottle and CO2 scrubber are not working";
                if (k.Sustains && !OnShortTrip(co))
                {
                    if (k.Minutes <= Plugin.SuitLowAirMinutes.Value) return "O2 bottle at " + (k.Fill * 100.0).ToString("0") + "%, " + Min(k.Minutes) + " of air in this " + (k.Eva ? "EVA" : "pressure") + " suit, at or under " + Min(Plugin.SuitLowAirMinutes.Value);
                    if (k.Eva && k.PowerMinutes <= Plugin.SuitLowAirMinutes.Value) return "the EVA suit's battery has " + Min(k.PowerMinutes) + " left (it runs the O2 feed and the CO2 scrubber), at or under " + Min(Plugin.SuitLowAirMinutes.Value);
                }
            }
            return null;
        }

        /// <summary>
        /// May the helmet be sealed now, for this purpose? air: the air here is bad, so only a bottle that sustains
        /// the suit helps. emergency: an air emergency in good air, on trapped air, but not straight after airing
        /// it, and not in a pressure suit with a bottle fitted (its vent would burn it while the room is good).
        /// short: a short trip into airless space, on trapped air; a pressure suit still holding a bottle needs
        /// ShortTripMinutes in it, since its vent would dump the trapped air. long: work in airless space or a
        /// long walk there, which needs GoOutMinutes of air for this suit, an undamaged suit, and for an EVA suit
        /// the battery for as long.
        /// </summary>
        private static bool MaySeal(CondOwner co, SuitKit k, string purpose, int tiles, double now, out string no)
        {
            no = null;
            if (!Plugin.SuitSafety.Value) return true;
            if (k.Suit == null) { no = "no suit on"; return false; }
            if (k.Damaged) { no = "the suit is damaged (" + k.Suit.strName + ")"; return false; }
            double aired;
            switch (purpose)
            {
                case "air":
                    if (k.Sustains) return true;
                    no = BottleText(k) + ", and sealing would only trap the bad air";
                    return false;
                case "emergency":
                    if (!k.Eva && k.Bottle != null)
                    { no = "a pressure suit sealed with an O2 bottle fitted vents it away (" + BottleText(k) + "), and there was no room to carry the bottle instead; the room's air is good, so the helmet goes on only if it turns bad"; return false; }
                    if (!k.Sustains && Aired.TryGetValue(co, out aired) && now >= aired && now - aired < Plugin.SuitResealMinutes.Value * 60.0)
                    { no = "airing the suit (" + (now - aired).ToString("0") + " s of " + (Plugin.SuitResealMinutes.Value * 60.0).ToString("0") + ")"; return false; }
                    return true;
                case "short":
                    if (k.Eva || k.Bottle == null) return true;
                    if (k.Sustains && k.Minutes >= ShortTripMinutes) return true;
                    no = "the pressure suit's O2 bottle is nearly spent (" + BottleText(k) + ") and could not be taken out: with it fitted the suit's vent would dump the trapped air";
                    return false;
                default:
                    if (!k.Sustains || k.Minutes < Plugin.SuitGoOutMinutes.Value)
                    { no = BottleText(k) + "; work in airless space needs " + Min(Plugin.SuitGoOutMinutes.Value) + (k.Eva ? "" : " (a full small bottle is about " + Min(MinutesOf(false, BottleFull)) + " in a pressure suit)"); return false; }
                    if (k.Eva && k.PowerMinutes < Plugin.SuitGoOutMinutes.Value)
                    { no = "the EVA suit's battery has " + Min(k.PowerMinutes) + " (" + (k.Power * 100.0).ToString("0") + "%; it runs the O2 feed and the CO2 scrubber); work in airless space needs " + Min(Plugin.SuitGoOutMinutes.Value); return false; }
                    return true;
            }
        }

        private static string BottleText(SuitKit k)
        {
            if (k.Bottle == null) return "no O2 bottle in the suit";
            if (!k.Feeds) return "the O2 bottle cannot feed the helmet (" + (k.Mol <= 0.1 ? "empty" : k.Damaged ? "suit damaged" : "suit switched off") + ")";
            return "the O2 bottle is at " + (k.Fill * 100.0).ToString("0") + "%, " + Min(k.Minutes) + " of air in this " + (k.Eva ? "EVA" : "pressure") + " suit";
        }

        /// <summary>For the log: what they are sealed on.</summary>
        private static string AirNote(SuitKit k, string purpose, int tiles)
        {
            if (!Plugin.SuitSafety.Value) return "suit checks off";
            string trip = purpose == "short" ? " (a short trip, " + tiles + " tiles in airless air)" : "";
            if (k.Sustains) return "O2 bottle " + (k.Fill * 100.0).ToString("0") + "%, " + Min(k.Minutes) + " of air" + (k.Eva ? ", battery " + Min(k.PowerMinutes) : "") + trip;
            return "on trapped room air, no bottle feeding it" + trip + "; watched, turned back or aired before it runs low";
        }

        /// <summary>Tiles left on the walk they are on, or -1.</summary>
        private static int PathLeft(CondOwner co)
        {
            Pathfinder pf = co.Pathfinder;
            return pf != null && pf.currentPath != null ? pf.currentPath.Count : -1;
        }

        /// <summary>
        /// The O2 bottle out of a pressure suit and into something they carry (not the suit or its pockets), so
        /// that trapped air serves: a pressure suit sealed with any bottle in it, full or spent, vents the helmet.
        /// False, and nothing moved, if there is nowhere to put it. Live play only.
        /// </summary>
        private static bool PullBottle(CondOwner co, SuitKit k, string why)
        {
            try
            {
                if (k == null || k.Suit == null || k.Eva || k.Bottle == null || co.HasCond("IsAIManual")) return false;
                List<CondOwner> held = k.Suit.GetCOs(true, BottleCT());
                if (held == null || held.Count == 0) return false;
                List<CondOwner> on = co.GetCOs(true, null);
                if (on == null) return false;
                foreach (CondOwner b in held)
                {
                    if (b == null) continue;
                    CondOwner into = null;
                    foreach (CondOwner box in on)
                    {
                        if (box == null || box == b || box == k.Suit || box.objContainer == null || Within(box, k.Suit) || Within(box, b) || IsHelmet(box) || IsSuit(box) || box.HasCond("IsLiquid")) continue;
                        if (box.objContainer.CanFit(b, false, false, true)) { into = box; break; }
                    }
                    if (into == null) { Why(co, "cannot take the O2 bottle out of the pressure suit (nowhere to carry it) for " + why); return false; }
                    double mol = b.GetCondAmount("StatGasMolO2");
                    b.RemoveFromCurrentHome(true);
                    if (into.objContainer.AddCO(b) != null)
                    {
                        // It would not go in after all: back into the suit.
                        if (k.Suit.AddCO(b, true, true, false) != null) co.AddCO(b, false, true, true);
                        Recarry(b);
                        Why(co, "could not stow the O2 bottle from the pressure suit in " + into.strName);
                        return false;
                    }
                    Recarry(b);
                    Why(co, "takes the O2 bottle out of the pressure suit into " + into.strName + " for " + why + ": sealed, the suit's vent would burn it", " (" + (mol / Full(b) * 100.0).ToString("0") + "%, " + Min(MinutesOf(false, mol)) + " in a pressure suit)");
                }
                return true;
            }
            catch (Exception e) { Plugin.Once("Taking a bottle out of a pressure suit failed", e); return false; }
        }

        /// <summary>The suit check said no: say why, and fix what can be fixed, or stop them going.</summary>
        private static void NotSealed(CondOwner co, SuitKit k, string purpose, string going, string job, int tiles, string no)
        {
            if (purpose == "air")
            {
                Why(co, "does not seal the helmet: " + no);
                HeadForAir(co, "the air here is not breathable and the suit has none to give");
                return;
            }
            if (purpose == "emergency") { Why(co, "stays unsealed in the emergency for now: " + no); return; }
            string what = going != null ? " (" + going + (job != null ? "; job: " + job : tiles >= 0 ? "; " + tiles + " tiles in airless air" : "") + ")" : null;
            Interaction cur = co.GetInteractionCurrent();
            bool yours = cur != null && cur.bManual;
            // Work mode: a job in airless space is done in an EVA suit. Not in one: they turn round to change (the
            // job waiting sends them, and the claim gate keeps them off it meanwhile), or, with no EVA suit free,
            // are backed off from such work. In one that fails its own check and nothing aboard fixes it: backed off.
            if (purpose == "long" && job != null && !yours && Plugin.OutfitsOn.Value)
            {
                string backed;
                if (!k.Eva)
                {
                    if (EvaBackedOff(co, out backed)) Why(co, "leaves the job: " + backed, what);
                    else if (FindSuit(co, "IsEVASuit") == null) BackOffEva(co, "suit", "no EVA suit free for them aboard (work in airless space is done in one)");
                    else Why(co, "turns round to change into an EVA suit first: work in airless space is done in one", what);
                    StopWalk(co, "work in airless space: EVA suit first");
                    next = 0f;      // the change is looked at within the second
                    return;
                }
                if (FetchBottle(co, k, true, "kit check before going: " + no, Plugin.SuitGoOutMinutes.Value)) return;
                BackOffEva(co, "kit", "the EVA suit's kit check failed and nothing aboard fixes it: " + no);
                StopWalk(co, "kit check failed");
                return;
            }
            // A short trip in a pressure suit with a spent bottle that would not come out: a bottle that will do the
            // trip replaces it (the spent one is left at the locker). Work: one with GoOutMinutes for this suit.
            double need = purpose == "short" ? ShortTripMinutes : Plugin.SuitGoOutMinutes.Value;
            if (FetchBottle(co, k, true, "kit check before going: " + no, need)) return;
            if (yours)
            {
                if (HelmetUp(co)) { Sealed[co] = StarSystem.fEpoch; Why(co, "puts the helmet on for your order although the kit check failed: " + no, what); }
                return;
            }
            Why(co, "does not go: kit check failed: " + no, what);
            StopWalk(co, "kit check failed");
        }

        private static void StopWalk(CondOwner co, string why)
        {
            try
            {
                Duties.EndedByMod(co, why);
                if (co.aQueue != null) foreach (Interaction q in co.aQueue) if (q != null && !q.bManual) q.bCancel = true;
                if (Duties.HandleCancels != null) Duties.HandleCancels.Invoke(co, null);
            }
            catch (Exception e) { Plugin.Once("Stopping someone walking out failed", e); }
        }

        /// <summary>On a walk that ends in a room with good air.</summary>
        private static bool WalkingToGoodAir(CondOwner co)
        {
            Pathfinder pf = co.Pathfinder;
            string bad;
            return pf != null && pf.tilDest != null && pf.currentPath != null && pf.currentPath.Count > 0 && Current(pf.tilDest.room) && AirFit(pf.tilDest.room, out bad);
        }

        /// <summary>
        /// Off to good air, ahead of everything but your direct orders: the nearest room aboard (or on a ship docked
        /// with it) that is fit to breathe. Once in 30 game seconds at most; not while already walking to one.
        /// </summary>
        private static void HeadForAir(CondOwner co, string why)
        {
            try
            {
                if (co == null || co.ship == null || co.tf == null || co.HasCond("IsAIManual")) return;
                Interaction cur = co.GetInteractionCurrent();
                if (cur != null && cur.bManual) return;
                double now = StarSystem.fEpoch, last;
                if (Headed.TryGetValue(co, out last) && now >= last && now - last < 30.0) return;
                Pathfinder pf = co.Pathfinder;
                string bad;
                if (pf != null && pf.tilDest != null && Current(pf.tilDest.room) && AirFit(pf.tilDest.room, out bad)) return;
                List<Ship> ships = new List<Ship> { co.ship };
                try { foreach (Ship d in co.ship.GetAllDockedShips()) if (d != null && !ships.Contains(d)) ships.Add(d); } catch (Exception) { }
                Tile best = null;
                float bestD = float.MaxValue;
                foreach (Ship s in ships)
                {
                    if (s == null || s.aRooms == null) continue;
                    foreach (Room r in s.aRooms)
                    {
                        if (!Current(r) || !AirFit(r, out bad)) continue;
                        Tile t = r.GetRandomWalkableTile();
                        if (t == null || t.tf == null) continue;
                        float d = Vector2.Distance(t.tf.position, co.tf.position);
                        if (d < bestD) { best = t; bestD = d; }
                    }
                }
                Headed[co] = now;
                if (best == null) { Why(co, "has nowhere aboard with good air to make for: " + why); return; }
                Duties.EndedByMod(co, "suit air: making for good air");
                bool sent = co.AIIssueOrder(null, null, false, best, best.tf.position.x, best.tf.position.y);
                Why(co, sent ? "makes for good air: " + why : "could not be sent to good air: " + why, " (compartment " + Short(best.room != null && best.room.CO != null ? best.room.CO.strID : null) + ", " + bestD.ToString("0") + " m)");
            }
            catch (Exception e) { Plugin.Once("Sending someone to good air failed", e); }
        }

        /// <summary>
        /// An O2 bottle with at least need minutes of air for their suit (and more than theirs) into the suit: the
        /// emptiest that will do, so part-used bottles get finished and full ones kept. One they carry is swapped in
        /// at once; else (unless carriedOnly) the emptiest suitable one in a locker, bin or bag aboard (not in anyone's
        /// suit or pockets, not claimed by someone else, in breathable air), the nearer of two alike, fetched with a
        /// short swap at that locker (the old one is left there). urgent puts the fetch first. True if a bottle was
        /// swapped or sent for. Live play only: the long-rest planner never calls this.
        /// </summary>
        private static bool FetchBottle(CondOwner co, SuitKit k, bool urgent, string why, double need, bool carriedOnly = false)
        {
            try
            {
                if (co == null || co.ship == null || co.tf == null || k == null || k.Suit == null || k.Damaged || co.HasCond("IsAIManual") || !Plugin.SuitSafety.Value) return false;
                KeyValuePair<CondOwner, CondOwner> pend;
                if (!carriedOnly && BottleFor.TryGetValue(co, out pend) && co.aQueue != null)
                    foreach (Interaction q in co.aQueue) if (q != null && q.strName == SwapIa) return true;
                double now = StarSystem.fEpoch, last;
                double have = k.Feeds ? k.Mol : 0.0;
                // One they carry first, whatever lockers hold.
                CondOwner carried = null;
                double carriedMol = double.MaxValue;
                List<CondOwner> mine = co.GetCOs(true, BottleCT());
                if (mine != null)
                    foreach (CondOwner b in mine)
                    {
                        if (b == null || b.HasCond("IsDamaged") || Within(b, k.Suit)) continue;
                        double mol = b.GetCondAmount("StatGasMolO2");
                        if (mol <= have + 0.1 || MinutesOf(k.Eva, mol) < need) continue;
                        if (mol < carriedMol) { carried = b; carriedMol = mol; }
                    }
                if (carried != null)
                {
                    bool done = SwapInto(co, k, carried, null, why);
                    if (done) Fitted[co] = now;
                    return done;
                }
                if (carriedOnly) return false;
                if (BottleTried.TryGetValue(co, out last) && now >= last && now - last < 120.0) return false;
                BottleTried[co] = now;
                // One aboard.
                CondOwner best = null, box = null;
                double bestMol = double.MaxValue;
                float bestD = float.MaxValue;
                List<CondOwner> aboard = co.ship.GetCOs(BottleCT(), true, false, false);
                if (aboard != null)
                    foreach (CondOwner b in aboard)
                    {
                        if (b == null || b.bDestroyed || b.HasCond("IsDamaged") || !Allowed(co, b) || Duties.HeldByOther(b, co)) continue;
                        double mol = b.GetCondAmount("StatGasMolO2");
                        if (mol <= have + 0.1 || MinutesOf(k.Eva, mol) < need) continue;
                        CondOwner parent = b.objCOParent;
                        if (parent == null || parent.objContainer == null || parent.tf == null || parent.HasCond("IsHuman") || IsSuit(parent) || Furnace.Holds(b)) continue;
                        if (b.RootParent() != null && b.RootParent().HasCond("IsHuman")) continue;
                        if (InSuit(b)) continue;                        // a spare suit's own bottle, on a hook or a shelf, stays with that suit
                        CondOwner place = EvaLocker.LockerOf(parent) ?? parent;     // a bottle on an EVA locker's clip: fetched at the locker
                        string bad; bool known;
                        if (!SafeAt(place, out bad, out known) && known) continue;
                        float d = Vector2.Distance(place.tf.position, co.tf.position);
                        if (mol < bestMol - 0.25 || (Math.Abs(mol - bestMol) <= 0.25 && d < bestD)) { best = b; box = place; bestMol = mol; bestD = d; }
                    }
                if (best == null)
                {
                    Why(co, "finds no O2 bottle aboard with " + Min(need) + " of air for this " + (k.Eva ? "EVA" : "pressure") + " suit (" + why + ")",
                        ": " + BottleText(k) + (k.Eva || MinutesOf(false, BottleFull) >= need ? "" : "; a full small bottle is about " + Min(MinutesOf(false, BottleFull)) + " in a pressure suit"));
                    return false;
                }
                Interaction ia = DataHandler.GetInteraction(SwapIa, null, false);
                if (ia == null) return false;
                ia.objUs = co; ia.objThem = box;
                if (!co.QueueInteraction(box, ia, urgent, urgent)) { Why(co, "could not be sent for an O2 bottle at " + box.strName); return false; }
                BottleFor[co] = new KeyValuePair<CondOwner, CondOwner>(best, box);
                Why(co, "goes for an O2 bottle (" + why + "): " + best.strName + " with " + (bestMol / Full(best) * 100.0).ToString("0") + "% in " + box.strName,
                    ", " + Min(MinutesOf(k.Eva, bestMol)) + " in this suit, the emptiest aboard with the " + Min(need) + " needed (theirs: " + BottleText(k) + ")");
                return true;
            }
            catch (Exception e) { Plugin.Once("Fetching an O2 bottle failed", e); return false; }
        }

        /// <summary>Inside a suit, at any depth: its bottle compartment, or a pocket of it.</summary>
        private static bool InSuit(CondOwner item)
        {
            for (CondOwner p = item.objCOParent; p != null; p = p.objCOParent) if (IsSuit(p)) return true;
            return false;
        }

        /// <summary>Directly in this box, or, for an EVA locker, on one of its clips or shelves.</summary>
        private static bool InBox(CondOwner item, CondOwner box)
        {
            if (item == null || box == null) return false;
            if (item.objCOParent == box) return true;
            return EvaLocker.Is(box) && EvaLocker.LockerOf(item.objCOParent) == box;
        }

        /// <summary>Into a box: its own inside, or, for an EVA locker, its clips. What would not go in is given back.</summary>
        private static CondOwner BoxAdd(CondOwner box, CondOwner item)
        {
            if (box == null || item == null) return item;
            if (box.objContainer != null) return box.objContainer.AddCO(item);
            CondOwner rest = item;
            foreach (CondOwner pocket in EvaLocker.Boxes(box, item, -1, -1))
            {
                rest = pocket.objContainer.AddCO(rest);
                if (rest == null) break;
            }
            return rest;
        }

        /// <summary>
        /// At an EVA locker, in the change itself: the emptiest bottle on its clips with need minutes of air for this suit
        /// (and more than theirs) is swapped in there and then, and theirs goes on the clip it came from. No walk and no
        /// second visit. False if the clips have none that will do.
        /// </summary>
        private static bool ClipSwap(CondOwner co, SuitKit k, CondOwner locker, double need, string why)
        {
            if (!Plugin.SuitSafety.Value || k == null || k.Suit == null || k.Damaged || co.HasCond("IsAIManual")) return false;
            double have = k.Feeds ? k.Mol : 0.0;
            CondOwner best = null, clip = null;
            double bestMol = double.MaxValue;
            foreach (KeyValuePair<CondOwner, CondOwner> bc in EvaLocker.ClipBottles(locker))
            {
                CondOwner b = bc.Key;
                if (b.bDestroyed || b.HasCond("IsDamaged") || !Allowed(co, b) || Duties.HeldByOther(b, co)) continue;
                double mol = b.GetCondAmount("StatGasMolO2");
                if (mol <= have + 0.1 || MinutesOf(k.Eva, mol) < need) continue;
                if (mol < bestMol) { best = b; clip = bc.Value; bestMol = mol; }
            }
            if (best == null) return false;
            bool done = SwapInto(co, k, best, clip, why);
            if (done) Fitted[co] = StarSystem.fEpoch;
            return done;
        }

        /// <summary>At the locker: the fetched bottle goes into their suit, theirs into the locker.</summary>
        internal static void Swapped(CondOwner co, CondOwner box)
        {
            KeyValuePair<CondOwner, CondOwner> pend;
            if (co == null || !BottleFor.TryGetValue(co, out pend)) return;
            BottleFor.Remove(co);
            try
            {
                CondOwner b = pend.Key;
                if (b == null || b.bDestroyed || !InBox(b, pend.Value) || (box != null && box != pend.Value)) { Why(co, "found the O2 bottle gone from the locker"); return; }
                SuitKit k = SuitCheck(co);
                if (k.Suit == null) return;
                if (SwapInto(co, k, b, pend.Value, "at " + pend.Value.strName)) Fitted[co] = StarSystem.fEpoch;
            }
            catch (Exception e) { Plugin.Once("Swapping an O2 bottle failed", e); }
        }

        private static bool SwapInto(CondOwner co, SuitKit k, CondOwner fresh, CondOwner box, string why)
        {
            CondOwner old = k.Bottle;
            if (old == null && k.Suit != null)
            {
                List<CondOwner> any = k.Suit.GetCOs(true, BottleCT());
                if (any != null && any.Count > 0) old = any[0];            // a damaged one
            }
            if (old != null) old.RemoveFromCurrentHome(true);
            fresh.RemoveFromCurrentHome(true);
            CondOwner left = k.Suit.AddCO(fresh, true, true, false);
            if (left != null)
            {
                // It would not go in: everything back as it was.
                if (old != null && k.Suit.AddCO(old, true, true, false) != null) co.AddCO(old, false, true, true);
                if (box != null && BoxAdd(box, fresh) != null) co.AddCO(fresh, false, true, true);
                else if (box == null) co.AddCO(fresh, false, true, true);
                Recarry(fresh);
                Why(co, "could not fit the O2 bottle into " + k.Suit.strName);
                return false;
            }
            ClearEva(co, "kit", "an O2 bottle was swapped into the suit");
            if (old != null)
            {
                CondOwner rest = box != null ? BoxAdd(box, old) : old;
                if (rest != null) { rest = co.AddCO(rest, false, true, true); Recarry(old); }
                if (rest != null && co.ship != null) co.ship.AddCO(rest, false);
            }
            Plugin.Log.LogInfo("Outfits: " + co.strName + " swaps an O2 bottle into " + k.Suit.strName + " (" + why + "): " + (fresh.GetCondAmount("StatGasMolO2") / Full(fresh) * 100.0).ToString("0") + "% in (" + Min(MinutesOf(k.Eva, fresh.GetCondAmount("StatGasMolO2"))) + " of air in this suit), "
                + (old != null ? (k.Fill * 100.0).ToString("0") + "% out" + (box != null ? ", left in " + box.strName : ", carried") : "none out"));
            return true;
        }

        /// <summary>Someone with auto-task off, sealed: their suit's air is read and, running low, called out. Nothing else.</summary>
        private static void WatchOnly(CondOwner co)
        {
            if (!Plugin.SuitSafety.Value || co.compSlots == null || !HelmetOn(co)) { Sealed.Remove(co); Co2Seen.Remove(co); return; }
            double now = StarSystem.fEpoch;
            if (!Sealed.ContainsKey(co)) Sealed[co] = now;
            string why; double p, o2;
            bool good = Breathes(co, out why, out p, out o2);
            SuitKit kit = SuitCheck(co);
            if (kit.Suit == null) return;
            string low = AirLow(co, kit, good, now);
            if (low != null) Watchkeeping.SuitAirLow(co, low + (good ? " (good air here: taking the helmet off would do)" : " (" + why + ")"));
        }

        /// <summary>Off the head, there and then: onto the suit's clip, else into anything they carry with room.</summary>
        private static bool LowerHelmet(CondOwner co)
        {
            if (ClipHelmet(co)) return true;
            CondOwner helmet = null;
            foreach (CondOwner item in Worn(co)) if (IsHelmet(item)) { helmet = item; break; }
            if (helmet == null) return false;
            List<CondOwner> on = co.GetCOs(true, null);
            if (on == null) return false;
            foreach (CondOwner box in on)
            {
                if (box == null || box == helmet || box.objContainer == null || Within(box, helmet) || IsHelmet(box) || box.HasCond("IsLiquid")) continue;
                if (!box.objContainer.CanFit(helmet, false, false, true)) continue;
                helmet.RemoveFromCurrentHome(true);
                bool put = box.objContainer.AddCO(helmet) == null;
                if (!put) co.AddCO(helmet, true, false, true);
                Recarry(helmet);
                if (put) return true;
            }
            return false;
        }

        /// <summary>A job waiting somewhere without air, or aboard a ship that is not ours, that is this person's or nobody's yet.</summary>
        private static bool SuitWorkWaiting(CondOwner co)
        {
            string where;
            return SuitWork(co, out where);
        }

        /// <summary>
        /// Suit work they could actually go and do now. A job counts only if it is aboard the ship they are on
        /// or a ship docked to it; a wreck that is not docked is out of reach, whatever the job list says. With
        /// the ship under thrust, nothing outside the hull or on another ship counts: nobody goes outside under
        /// a burn. Jobs in an airless room aboard still count.
        /// </summary>
        /// <summary>
        /// Some job in the list they could get to now: aboard the ship they are on or one docked to it, and, under
        /// thrust, not outside the hull or on another ship. Jobs on a wreck that is not docked do not count.
        /// </summary>
        internal static bool ReachableWork(CondOwner co)
        {
            CrewSim sim = CrewSim.objInstance;
            if (sim == null || sim.workManager == null || co == null || co.ship == null) return false;
            List<Task2> tasks = sim.workManager.GetAllTasks();
            if (tasks == null) return false;
            bool thrust = Burns.UnderThrust(co.ship);
            foreach (Task2 task in tasks)
            {
                if (task == null) continue;
                if (task.aOwnerIDs != null && task.aOwnerIDs.Length > 0 && Array.IndexOf(task.aOwnerIDs, co.strID) < 0) continue;
                Interaction ia = task.GetIA();
                CondOwner target = ia != null ? ia.objThem : null;
                if (target == null || target.tf == null || target.ship == null) return true;      // nothing to judge by: count it
                Ship there = target.ship;
                bool reach = there == co.ship;
                if (!reach) { try { reach = co.ship.IsDockedWith(there); } catch (Exception) { reach = false; } }
                if (!reach) continue;
                if (thrust)
                {
                    if (there != co.ship) continue;
                    Room room = RoomOf(target);
                    if (room == null || room.Void) continue;
                }
                return true;
            }
            return false;
        }

        /// <summary>
        /// Work in airless space waiting for this person (work mode, an EVA suit): a job they have claimed, or one on
        /// the list they could claim (allowed to them, in a duty their roster has on), whose place or way there
        /// needs one (see JobNeed). An unclaimed job counts only while nobody else aboard with that duty is already
        /// in an EVA suit or changing into one, unless they are in an EVA suit themselves: one person goes into work
        /// mode for a trickle of jobs, not the whole crew, but nobody already in it is put out of it by another.
        /// For someone in an EVA suit, such work last seen waiting less than ten game minutes ago still counts
        /// (between one job and the next, and after the last of it), so EVA WORK stays in force. Nothing while
        /// they are backed off from such work, or for anyone on auto-task off. Worked out once a frame per person.
        /// </summary>
        private static bool SuitWork(CondOwner co, out string where)
        {
            NeedMemo m = Needs(co);
            where = m.EvaWhere;
            return m.Eva;
        }

        /// <summary>A job waiting for them in good air across a short stretch of airless air: they need a sealed suit to get there, not an EVA suit.</summary>
        internal static bool CrossingWork(CondOwner co)
        {
            if (co == null || !Made || !Plugin.SuitSafety.Value) return false;
            return Needs(co).Crossing;
        }

        private class NeedMemo { public int Frame; public bool Eva, Crossing, Tail; public string EvaWhere; }
        private static readonly Dictionary<CondOwner, NeedMemo> NeedMemos = new Dictionary<CondOwner, NeedMemo>();
        private static readonly Dictionary<CondOwner, double> EvaWorked = new Dictionary<CondOwner, double>();     // suit work last seen waiting for them
        private static readonly Dictionary<CondOwner, string> EvaWorkedWhere = new Dictionary<CondOwner, string>();   // and where it was
        private const double EvaTail = 600.0;      // seconds suit work still counts after it was last seen waiting, for someone in the EVA suit

        private static NeedMemo Needs(CondOwner co)
        {
            NeedMemo m;
            int frame = Time.frameCount;
            if (co != null && NeedMemos.TryGetValue(co, out m) && m.Frame == frame) return m;
            m = new NeedMemo { Frame = frame };
            if (co != null && co.ship != null)
            {
                try { NeedsNow(co, m); }
                catch (Exception e) { Plugin.Once("Judging jobs in airless space failed", e); }
                if (NeedMemos.Count > 200) NeedMemos.Clear();
                NeedMemos[co] = m;
                if (m.Eva && !m.Tail) { EvaWorked[co] = StarSystem.fEpoch; EvaWorkedWhere[co] = m.EvaWhere; }
            }
            return m;
        }

        private static void NeedsNow(CondOwner co, NeedMemo m)
        {
            string backed;
            if (EvaBackedOff(co, out backed)) return;
            CrewSim sim = CrewSim.objInstance;
            if (sim == null || sim.workManager == null || co.ship == null) return;
            List<Task2> tasks = sim.workManager.GetAllTasks();
            if (tasks == null) return;
            bool thrust = Burns.UnderThrust(co.ship);
            bool manual = co.HasCond("IsAIManual");
            JsonCompanyRules jr = null;
            try { if (co.Company != null && co.Company.mapRoster != null) co.Company.mapRoster.TryGetValue(co.strID, out jr); } catch (Exception) { jr = null; }
            Dictionary<string, bool> taken = null;      // per duty: someone else aboard already in work mode for it
            int suited = -1;                            // in an EVA suit themselves (1) or not (0); -1 not looked at yet
            foreach (Task2 task in tasks)
            {
                if (task == null) continue;
                Task2.Allowed own = task.GetOwnership(co.strID);
                if (own == Task2.Allowed.Forbidden) continue;
                Interaction ia = task.GetIA();
                CondOwner target;
                bool claimed = ia != null;
                if (claimed)
                {
                    if (ia.objUs != null && ia.objUs != co) continue;           // someone else's job
                    target = ia.objThem;
                }
                else
                {
                    // Not claimed yet (the game drops a job's action until someone claims it): judged by its target.
                    if (manual && own != Task2.Allowed.Owned) continue;
                    if (!DutyOn(jr, task.strDuty)) continue;
                    target = null;
                    if (task.strTargetCOID != null && DataHandler.mapCOs != null) DataHandler.mapCOs.TryGetValue(task.strTargetCOID, out target);
                }
                string where;
                int need = JobNeed(co, target, thrust, out where);
                if (need == 0) continue;
                if (need == 1) { m.Crossing = true; continue; }
                if (m.Eva) continue;
                if (!claimed)
                {
                    // Already in an EVA suit: they are in work mode themselves, and someone else suited aboard does
                    // not take the waiting work off them (two suited people would otherwise each leave it to the other).
                    if (suited < 0) suited = WornSuitMode(co) == "EVA" ? 1 : 0;
                    if (suited == 0)
                    {
                        if (taken == null) taken = new Dictionary<string, bool>();
                        bool other;
                        string duty = task.strDuty ?? "";
                        if (!taken.TryGetValue(duty, out other)) taken[duty] = other = OtherInWorkMode(co, jr == null ? null : task.strDuty);
                        if (other) continue;
                    }
                }
                m.Eva = true;
                m.EvaWhere = where;
            }
            // Between one job and the next (a rock mined, the next not claimed yet) and for ten minutes after the
            // last of it, the work still counts for someone in the EVA suit, so EVA WORK stays in force rather than
            // flicking back to ON DUTY. Not refreshed by itself: only work actually waiting starts the ten minutes.
            if (!m.Eva && !manual && !thrust)
            {
                double at, now = StarSystem.fEpoch;
                if (EvaWorked.TryGetValue(co, out at) && now >= at && now - at < EvaTail && (suited > 0 || (suited < 0 && WornSuitMode(co) == "EVA")))
                {
                    string was;
                    EvaWorkedWhere.TryGetValue(co, out was);
                    m.Eva = m.Tail = true;
                    m.EvaWhere = (was ?? "work in airless space") + ", last waiting " + Min((now - at) / 60.0) + " ago";
                }
            }
        }

        /// <summary>The same test, true for work mode (an EVA suit): used by the claim gate.</summary>
        private static bool SuitNeeded(CondOwner co, CondOwner target, bool thrust, out string where)
        {
            return JobNeed(co, target, thrust, out where) == 2;
        }

        /// <summary>
        /// What a job at this target asks of the suit, judged by the air, not by whose ship it is on. 0: nothing,
        /// the work and the way there are in good air (a stretch of bad air on the way of at most BriefCrossingTiles
        /// counts as good: a few seconds of rough air); 1: the work is in good air but the way there crosses up to
        /// ShortTripTiles of bad air, so a sealed suit for the crossing (a pressure suit will do); 2: work mode, an EVA
        /// suit: the work itself is outside a hull, in a room not fit to breathe or open to space, or where its room
        /// cannot be found, or the way there is longer through bad air, or cannot be worked out. Only aboard the ship
        /// they are on or one docked to it. With thrust true, nothing outside, in bad air or on another ship counts.
        /// </summary>
        private static int JobNeed(CondOwner co, CondOwner target, bool thrust, out string where)
        {
            where = null;
            if (target == null || target.tf == null || target.ship == null || co.ship == null || co.tf == null) return 0;
            Ship there = target.ship;
            bool reach = there == co.ship;
            if (!reach) { try { reach = co.ship.IsDockedWith(there); } catch (Exception) { reach = false; } }
            if (!reach) return 0;                                         // not docked: out of reach for now
            string place;
            int bad = JobPlace(co, target, out place);
            if (thrust && (there != co.ship || bad != 0)) return 0;      // nobody goes outside or across under thrust
            if (bad != 0) { where = place; return 2; }
            string how;
            int tiles = RouteBadTiles(co, target, out how);
            if (tiles < 0) { where = target.strName + " in good air, but " + how; NoteRoute(co, target, where); return 2; }
            if (tiles <= Plugin.SuitBriefCrossingTiles.Value) return 0;
            where = target.strName + " in good air, across " + tiles + " tiles of bad air";
            return tiles <= Plugin.SuitShortTripTiles.Value ? 1 : 2;
        }

        /// <summary>The air where the work is done: 0 breathable, 1 not (outside a hull, a room under the limits or open to space), -1 its room not found (counted as bad, logged once).</summary>
        private static int JobPlace(CondOwner co, CondOwner target, out string where)
        {
            where = null;
            string name = target.strName + (target.ship != co.ship ? " on " + target.ship.strRegID : "");
            Tile tile = target.GetComponent<Tile>();
            if (tile != null) { int t = TileAir(tile, out where); if (where != null && target.ship != co.ship) where += " on " + target.ship.strRegID; return t; }
            Room room = RoomOf(target);
            if (room == null)
            {
                NoteUnplaced(target, "for jobs: work there is done in an EVA suit");
                where = name + ": compartment not found (outside the hull?)";
                return -1;
            }
            return RoomAir(room, name, out where);
        }

        private static readonly Dictionary<string, KeyValuePair<double, KeyValuePair<int, string>>> Routes = new Dictionary<string, KeyValuePair<double, KeyValuePair<int, string>>>();
        private static readonly Dictionary<CondOwner, Ostranauts.Pathing.JumpPointSearch> Searches = new Dictionary<CondOwner, Ostranauts.Pathing.JumpPointSearch>();
        private static readonly Dictionary<string, double> RouteSaid = new Dictionary<string, double>();

        /// <summary>
        /// Tiles of air not fit to breathe on the way from where they stand to the job: the game's own path search
        /// (a jump-point search of its own, so their walk is untouched), through the ships docked together, with
        /// airlocks as the game allows them, to the nearest walkable tile within two of the target; doors are not
        /// counted, a tile whose room cannot be found is. -1 if no way can be found, with why. Kept a game minute.
        /// </summary>
        private static int RouteBadTiles(CondOwner co, CondOwner target, out string how)
        {
            how = null;
            double now = StarSystem.fEpoch;
            string key = co.strID + "|" + target.strID;
            KeyValuePair<double, KeyValuePair<int, string>> kept;
            if (Routes.TryGetValue(key, out kept) && now >= kept.Key && now - kept.Key < 60.0) { how = kept.Value.Value; return kept.Value.Key; }
            int bad = -1;
            try { bad = RouteNow(co, target, out how); }
            catch (Exception e) { Plugin.Once("Finding the way to a job failed", e); bad = -1; how = "finding the way there failed"; }
            if (Routes.Count > 400) Routes.Clear();
            Routes[key] = new KeyValuePair<double, KeyValuePair<int, string>>(now, new KeyValuePair<int, string>(bad, how));
            return bad;
        }

        private static int RouteNow(CondOwner co, CondOwner target, out string how)
        {
            how = null;
            Pathfinder pf = co.Pathfinder;
            if (pf == null) { how = "they cannot walk"; return -1; }
            Tile from = co.ship.GetTileAtWorldCoords1(co.tf.position.x, co.tf.position.y, true);
            if (from == null) { how = "where they stand is not part of a ship"; return -1; }
            PathResult probe = new PathResult(true);
            Tile to = null;
            float tx = target.tf.position.x, ty = target.tf.position.y;
            for (int r = 0; r <= 2 && to == null; r++)
                for (int dx = -r; dx <= r && to == null; dx++)
                    for (int dy = -r; dy <= r && to == null; dy++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        Tile t = co.ship.GetTileAtWorldCoords1(tx + dx, ty + dy, true);
                        if (t != null && t.IsWalkable(co, probe)) to = t;
                    }
            if (to == null) { how = "no tile to stand on near it was found"; return -1; }
            Ostranauts.Pathing.JumpPointSearch s;
            if (!Searches.TryGetValue(co, out s) || s == null)
            {
                if (Searches.Count > 100) Searches.Clear();
                Searches[co] = s = new Ostranauts.Pathing.JumpPointSearch();
            }
            s.coUs = co; s.pf = pf; s.coDest = target;
            PathResult path = s.GetPath(to, co.HasAirlockPermission(false), from);
            if (path == null || !path.HasPath || path.Tiles == null) { how = "no way there was found"; return -1; }
            int bad = 0;
            foreach (Tile t in path.Tiles)
            {
                if (t == null || t.IsPortal) continue;
                string w;
                if (TileAir(t, out w) != 0) bad++;
            }
            return bad;
        }

        private static void NoteRoute(CondOwner co, CondOwner target, string what)
        {
            string key = co.strID + "|" + target.strID;
            double at, now = StarSystem.fEpoch;
            if (RouteSaid.TryGetValue(key, out at) && now >= at && now - at < 3600.0) return;
            if (RouteSaid.Count > 300) RouteSaid.Clear();
            RouteSaid[key] = now;
            Plugin.Log.LogInfo("Outfits: " + co.strName + ": the job at " + what + ": counted as work in airless space (an EVA suit), to be safe");
        }

        /// <summary>The duty is one their roster has on (any priority the game works to); true if it cannot be read.</summary>
        private static bool DutyOn(JsonCompanyRules jr, string duty)
        {
            if (jr == null || jr.aDutyLvls == null || duty == null) return true;
            int i = Array.IndexOf(JsonCompanyRules.aDutiesNew, duty);
            if (i < 0 || i >= jr.aDutyLvls.Length) return true;
            return jr.aDutyLvls[i] >= JsonCompanyRules.nPriorityMin && jr.aDutyLvls[i] <= JsonCompanyRules.nPriorityMax;
        }

        /// <summary>Someone else aboard on auto-task, with that duty on, is in an EVA suit or on their way to change into one.</summary>
        private static bool OtherInWorkMode(CondOwner co, string duty)
        {
            try
            {
                foreach (CondOwner o in co.ship.GetPeople(false))
                {
                    if (o == null || o == co || !o.bAlive || o.HasCond("IsAIManual") || o.Company == null || o.Company != co.Company) continue;
                    string pend;
                    bool eva = WornSuitMode(o) == "EVA" || (Pending.TryGetValue(o, out pend) && pend == "EVA");
                    if (!eva) continue;
                    string backed;
                    if (EvaBackedOff(o, out backed)) continue;
                    if (duty != null)
                    {
                        JsonCompanyRules jr = null;
                        if (o.Company.mapRoster != null) o.Company.mapRoster.TryGetValue(o.strID, out jr);
                        if (!DutyOn(jr, duty)) continue;
                    }
                    return true;
                }
            }
            catch (Exception) { }
            return false;
        }

        // ---- work mode: work in airless space is done in an EVA suit ----
        //
        // Nobody the mod manages claims a job in airless space unless they are in an EVA suit (the claim gate on the
        // game's job search, below); the job waiting sends them to change instead (Decide). If the change cannot be
        // made, they are backed off from such work, per reason: 10 game minutes, then 30, then an hour while it keeps
        // failing; cleared when the reason goes (an EVA suit free again, the EVA suit's kit check passing after a
        // bottle or battery swap), when the uniform sheet is changed for them, or by loading a game.
        private class EvaBack { public double Until; public int Level; public string Reason; }
        private static readonly Dictionary<CondOwner, Dictionary<string, EvaBack>> EvaBacks = new Dictionary<CondOwner, Dictionary<string, EvaBack>>();
        private static readonly double[] EvaBackSteps = { 600.0, 1800.0, 3600.0 };
        private static readonly Dictionary<CondOwner, double> GateSaid = new Dictionary<CondOwner, double>();

        private static bool HasHelmet(CondOwner co)
        {
            List<CondOwner> carried = co.GetCOs(true, null);
            if (carried != null) foreach (CondOwner item in carried) if (item != null && IsHelmet(item) && !item.HasCond("IsDamaged")) return true;
            return false;
        }

        /// <summary>Backed off from work in airless space now, and why.</summary>
        internal static bool EvaBackedOff(CondOwner co, out string why)
        {
            why = null;
            Dictionary<string, EvaBack> mine;
            if (co == null || !EvaBacks.TryGetValue(co, out mine)) return false;
            double now = StarSystem.fEpoch;
            foreach (EvaBack b in mine.Values)
                if (b != null && now < b.Until && now >= b.Until - EvaBackSteps[EvaBackSteps.Length - 1] - 1.0)
                { why = b.Reason + " (backed off for " + Min((b.Until - now) / 60.0) + " more)"; return true; }
            return false;
        }

        /// <summary>Back them off from work in airless space for this reason: longer each time it fails again. One log line per back-off.</summary>
        private static void BackOffEva(CondOwner co, string kind, string reason)
        {
            if (co == null) return;
            double now = StarSystem.fEpoch;
            Dictionary<string, EvaBack> mine;
            if (!EvaBacks.TryGetValue(co, out mine)) EvaBacks[co] = mine = new Dictionary<string, EvaBack>();
            EvaBack b;
            if (mine.TryGetValue(kind, out b) && b != null && now < b.Until && now >= b.Until - EvaBackSteps[EvaBackSteps.Length - 1] - 1.0) return;   // already backed off
            int level = b != null && now >= b.Until && now - b.Until < 7200.0 ? Math.Min(b.Level + 1, EvaBackSteps.Length - 1) : 0;
            mine[kind] = new EvaBack { Until = now + EvaBackSteps[level], Level = level, Reason = reason };
            NeedMemos.Remove(co);
            Plugin.Log.LogInfo("Outfits: " + co.strName + " leaves work in airless space for " + (EvaBackSteps[level] / 60.0).ToString("0") + " game minutes: " + reason);
        }

        /// <summary>The back-off is over: for one reason, or all (kind null).</summary>
        private static void ClearEva(CondOwner co, string kind, string why)
        {
            Dictionary<string, EvaBack> mine;
            if (co == null || !EvaBacks.TryGetValue(co, out mine)) return;
            double now = StarSystem.fEpoch;
            foreach (string k in new List<string>(mine.Keys))
            {
                if (kind != null && k != kind) continue;
                EvaBack b = mine[k];
                if (b != null && now < b.Until) Plugin.Log.LogInfo("Outfits: " + co.strName + " may take work in airless space again: " + why + " (was: " + b.Reason + ")");
                mine.Remove(k);
            }
            if (mine.Count == 0) EvaBacks.Remove(co);
            NeedMemos.Remove(co);
        }

        /// <summary>Each sweep: a back-off whose reason has gone is cleared.</summary>
        private static void EvaClearCheck(CondOwner co)
        {
            Dictionary<string, EvaBack> mine;
            if (!EvaBacks.TryGetValue(co, out mine)) return;
            double now = StarSystem.fEpoch;
            EvaBack b;
            if (mine.TryGetValue("suit", out b) && b != null && now < b.Until && (WornSuitMode(co) == "EVA" || FindSuit(co, "IsEVASuit") != null))
                ClearEva(co, "suit", "an EVA suit is free for them");
            if (mine.TryGetValue("kit", out b) && b != null && now < b.Until)
            {
                SuitKit k = SuitCheck(co);
                string no;
                if (k.Suit != null && k.Eva && MaySeal(co, k, "long", -1, now, out no)) ClearEva(co, "kit", "the EVA suit's kit check passes now (" + BottleText(k) + ")");
            }
            // Long expired: the next failure starts again at ten minutes.
            if (EvaBacks.TryGetValue(co, out mine))
            {
                foreach (string k in new List<string>(mine.Keys)) if (mine[k] == null || now - mine[k].Until > 7200.0) mine.Remove(k);
                if (mine.Count == 0) EvaBacks.Remove(co);
            }
        }

        /// <summary>
        /// The claim gate: the game's job search offers this person a job. Refused if the work is in airless space
        /// (see SuitNeeded) and they are backed off from such work or not in an EVA suit. Not for anyone on
        /// auto-task off, nor for jobs you ordered, nor with suit safety or outfits off.
        /// </summary>
        internal static bool RefuseClaim(CondOwner co, Task2 task)
        {
            if (!Made || !Plugin.Enabled.Value || !Plugin.OutfitsOn.Value || !Plugin.SuitSafety.Value || co == null || task == null || co.ship == null) return false;
            if (co.HasCond("IsAIManual") || task.bManual || LongRest.Active()) return false;
            Interaction ia = task.GetIA();
            CondOwner target = ia != null ? ia.objThem : null;
            if (target == null && task.strTargetCOID != null && DataHandler.mapCOs != null) DataHandler.mapCOs.TryGetValue(task.strTargetCOID, out target);
            string where;
            int need = JobNeed(co, target, false, out where);
            if (need == 0) return false;
            string why;
            bool backed = EvaBackedOff(co, out why);
            if (!backed && (WornSuitMode(co) == "EVA" || (need == 1 && SuitOn(co) != null && HasHelmet(co)))) return false;
            double now = StarSystem.fEpoch, said;
            if (!GateSaid.TryGetValue(co, out said) || now - said > 600.0 || now < said)
            {
                GateSaid[co] = now;
                Plugin.Log.LogInfo("Outfits: " + co.strName + " does not take the job " + (task.strName ?? task.strInteraction) + " on " + where + ": "
                    + (backed ? why : need == 1 ? "the way there crosses bad air and they have no suit and helmet on; changing first" : "work in airless space is done in an EVA suit" + (FindSuit(co, "IsEVASuit") != null ? "; changing into one first" : "")));
            }
            return true;
        }

        /// <summary>Lockers and bins aboard that this person may use, nearest first; their own before common ones.</summary>
        private static List<CondOwner> Stores(CondOwner co)
        {
            if (stores == null) stores = new CondTrigger("AsStores", new[] { "IsInstalled" }, new[] { "IsDamaged" }, null, null);
            List<CondOwner> found = new List<CondOwner>();
            // Lockers aboard your own ships, wherever the person is standing: someone on a wreck next door still keeps their kit at home.
            List<CondOwner> aboard = new List<CondOwner>();
            CondOwner captain = CrewSim.coPlayer;
            List<Ship> loaded = CrewSim.GetAllLoadedShips();
            if (captain != null && loaded != null)
                foreach (Ship ship in loaded)
                    if (ship != null && ship.strRegID != null && captain.OwnsShip(ship.strRegID)) aboard.AddRange(ship.GetCOs(stores, true, false, false));
            foreach (CondOwner c in aboard)
            {
                if (c == null || c.tf == null || (c.objContainer == null && !EvaLocker.Is(c)) || !IsLockerDef(c.strCODef)) continue;
                string own = Owner(c);
                if (own != null && own != co.strID) continue;
                if (own == null && KeptStocked(c)) continue;          // Quartermaster keeps that one stocked: not a wardrobe
                // Nobody changes in an airless room: a rack in a pumped-down airlock is no wardrobe until it has air again.
                // If its room cannot be found at all, it is used as before this test: the air where the person
                // stands is still tested when they come to change (Change, and the test before walking there).
                string bad; bool known;
                if (!SafeAt(c, out bad, out known))
                {
                    if (!known) NoteUnplaced(c, "its air is not tested, only the air where the person changes");
                    else { Why(co, "cannot change at " + c.strName + ": it stands where " + "the air is not fit to change in", " (" + bad + ")"); continue; }
                }
                found.Add(c);
            }
            Vector2 at = co.tf.position;
            found.Sort((a, b) =>
            {
                bool ma = Owner(a) != null, mb = Owner(b) != null;
                if (ma != mb) return ma ? -1 : 1;
                return Vector2.Distance(at, a.tf.position).CompareTo(Vector2.Distance(at, b.tf.position));
            });
            return found;
        }

        private static CondOwner ById(CondOwner co, string id)
        {
            if (id == null) return null;
            foreach (CondOwner c in Stores(co)) if (c.strID == id) return c;
            return null;
        }

        /// <summary>A pressure suit for duty: their own claimed one nearest, else one in common stores.</summary>
        private static CondOwner DutySuit(CondOwner co) { return FindSuit(co, "IsPSSuit"); }

        private static CondOwner FindSuit(CondOwner co, string kind) { return FindSuit(co, kind, null); }

        /// <summary>The same, favouring suits of one sort (with g support, or without) over where they are and whose they are.</summary>
        private static CondOwner FindSuit(CondOwner co, string kind, Func<CondOwner, bool> prefer)
        {
            CondOwner best = null;
            float bestD = float.MaxValue;
            bool bestMine = false, bestLiked = false, bestLeft = false;
            foreach (CondOwner store in Stores(co))
                foreach (CondOwner item in Inside(store))
                {
                    if (item == null || !item.HasCond(kind) || item.HasCond("IsDamaged") || !Allowed(co, item)) continue;
                    // A suit someone left on an EVA locker's shelf while they went out is theirs to change back into: first
                    // for them, and not taken by anyone else.
                    string left = EvaLocker.ShelfBay(item) >= 0 ? Note(item, "evaShelf") : null;
                    CondOwner leaver;
                    if (left != null && left != co.strID && (!DataHandler.mapCOs.TryGetValue(left, out leaver) || leaver == null || !leaver.bAlive)) left = null;     // nobody to wait for
                    if (left != null && left != co.strID) continue;
                    bool leftHere = left != null;
                    bool mine = OwnerOf(item) == co.strID;
                    bool liked = prefer == null || prefer(item);
                    float d = Vector2.Distance(co.tf.position, store.tf.position);
                    if (best == null || (liked && !bestLiked) || (liked == bestLiked && ((leftHere && !bestLeft) || (leftHere == bestLeft && ((mine && !bestMine) || (mine == bestMine && d < bestD))))))
                    { best = item; bestD = d; bestMine = mine; bestLiked = liked; bestLeft = leftHere; }
                }
            return best;
        }

        private static CondOwner Holder(CondOwner item)
        {
            for (CondOwner p = item.objCOParent; p != null; p = p.objCOParent) if (p.tf != null && IsLockerDef(p.strCODef)) return p;
            return null;
        }

        // ---- deciding ----
        internal static void Sweep()
        {
            if (!Plugin.OutfitsOn.Value || !Made || Time.unscaledTime < next || LongRest.Active()) return;
            next = Time.unscaledTime + 5f;
            CondOwner player = CrewSim.coPlayer;
            List<Ship> ships = CrewSim.GetAllLoadedShips();
            if (player == null || ships == null) return;
            bool home = false;
            foreach (Ship ship in ships) if (ship != null && ship.strRegID != null && player.OwnsShip(ship.strRegID)) { home = true; break; }
            if (!home) return;
            foreach (Ship ship in ships)
            {
                if (ship == null || ship.strRegID == null) continue;
                bool ours = player.OwnsShip(ship.strRegID);
                if (ours)
                {
                    try { Relabel(ship); }
                    catch (Exception e) { Plugin.Once("Restoring claim labels failed", e); }
                }
                foreach (CondOwner co in ship.GetPeople(false))
                {
                    if (co == null || !co.bAlive || co.tf == null) continue;
                    if (co != player && (co.Company == null || co.Company != player.Company)) continue;
                    // Auto-task switched on or off: noted in the log, so what the mod did for them can be traced.
                    bool manual = co.HasCond("IsAIManual"), was;
                    if (!Manual.TryGetValue(co, out was) || was != manual)
                    {
                        Manual[co] = manual;
                        Plugin.Log.LogInfo("Outfits: " + co.strName + " has auto-task " + (manual ? "off: their dress and helmet are left to you" : "on"));
                    }
                    // Auto-task off: nothing is done for them, but a sealed suit running low is still called out.
                    if (manual)
                    {
                        try { WatchOnly(co); }
                        catch (Exception e) { Plugin.Once("Watching a suit's air failed", e); }
                    }
                    // The helmet: on for airless space, off again in good air, whatever they are doing. Not for
                    // anyone with auto-task off: you dress them.
                    if (!manual)
                    {
                        try { Helmets(co); }
                        catch (Exception e) { Plugin.Once("Putting on or taking off a helmet failed", e); }
                    }
                    // Away from your own ships (aboard a wreck, say), only an order from you is acted on.
                    if (!ours && !Ordered.ContainsKey(co) && !(!co.HasCond("IsAIManual") && NeedsEva(co))) continue;
                    if (co.aInteractions != null)
                        foreach (string order in new[] { OrderDuty, OrderEva, OrderOff })
                            if (!co.aInteractions.Contains(order)) co.aInteractions.Add(order);
                    if (co.HasCond("IsAIManual") && !Ordered.ContainsKey(co))            // you dress yourself, unless you have told them to change
                    {
                        foreach (string sit in Uniform.Situations)
                            if (Uniform.Get(co, sit) != Uniform.Auto) { Why(co, "has auto-task off, so the uniform sheet is not applied to them"); break; }
                        continue;
                    }
                    try { EvaClearCheck(co); }
                    catch (Exception e) { Plugin.Once("Clearing a back-off from outside work failed", e); }
                    try { Decide(co); }
                    catch (Exception e) { Plugin.Once("Deciding an outfit failed", e); }
                }
            }
        }

        internal static readonly Dictionary<CondOwner, string> Ordered = new Dictionary<CondOwner, string>();    // told to change: "Duty" / "EVA" / "Off"
        private static readonly Dictionary<CondOwner, bool> Manual = new Dictionary<CondOwner, bool>();        // auto-task off when last seen
        private static readonly Dictionary<CondOwner, KeyValuePair<string, bool>> Held = new Dictionary<CondOwner, KeyValuePair<string, bool>>();   // what they were told to wear, and the shift it was for

        /// <summary>You told them to change. It goes ahead whatever the shift, whether or not they are on auto-task.</summary>
        internal static void Order(CondOwner co, string mode)
        {
            if (co == null || !Made) return;
            Ordered[co] = mode;
            Held.Remove(co);
            Tried.Remove(co);
            Settled.Remove(co);
            next = 0f;                                              // look at it now, not in five seconds
        }

        /// <summary>
        /// You changed their row on the uniform sheet: that is your order too. Whatever was holding a change
        /// back (an earlier order standing until the shift changes, a fruitless locker visit, a recent suit
        /// change, a locker that turned their suit away) is forgotten, and they are looked at straight away.
        /// For the next half hour a duty this mod handed them (study, a workout, the watch) gives way to it.
        /// </summary>
        internal static void SheetChanged(CondOwner co)
        {
            if (co == null || !Made) return;
            ClearEva(co, null, "the uniform sheet was changed");
            EvaWorked.Remove(co);
            EvaWorkedWhere.Remove(co);
            Held.Remove(co);
            Tried.Remove(co);
            Settled.Remove(co);
            Heading.Remove(co);
            GaveUp.Remove(co);
            List<CondOwner> on = co.GetCOs(true, null);
            if (on != null && Refused.Count > 0)
            {
                HashSet<string> ids = new HashSet<string>();
                foreach (CondOwner item in on) if (item != null && item.strID != null) ids.Add(item.strID);
                foreach (string key in new List<string>(Refused.Keys))
                {
                    int bar = key.IndexOf('|');
                    if (bar > 0 && ids.Contains(key.Substring(0, bar))) Refused.Remove(key);
                }
            }
            string me = co.strID + "|";
            foreach (string key in new List<string>(Noted.Keys)) if (key.StartsWith(me, StringComparison.Ordinal)) Noted.Remove(key);
            Prompt[co] = StarSystem.fEpoch;
            next = 0f;
        }

        private static bool Prompted(CondOwner co)
        {
            double at;
            if (!Prompt.TryGetValue(co, out at)) return false;
            if (StarSystem.fEpoch - at < PromptLasts && StarSystem.fEpoch >= at) return true;
            Prompt.Remove(co);
            return false;
        }

        private static bool Due(CondOwner co, string reason)
        {
            double at;
            return !Noted.TryGetValue(co.strID + "|" + reason, out at) || StarSystem.fEpoch - at >= 3600.0 || StarSystem.fEpoch < at;
        }

        /// <summary>Logs why a choice cannot be met, once an hour of game time for each person and reason.</summary>
        private static void Why(CondOwner co, string reason, string detail = null)
        {
            string key = co.strID + "|" + reason;
            if (detail != null) reason += detail;
            double at;
            if (Noted.TryGetValue(key, out at) && StarSystem.fEpoch - at < 3600.0 && StarSystem.fEpoch >= at) return;
            if (Noted.Count > 500) Noted.Clear();
            Noted[key] = StarSystem.fEpoch;
            Plugin.Log.LogInfo("Outfits: " + co.strName + " " + reason);
        }

        private static bool SettledHold(CondOwner co, string mode)
        {
            KeyValuePair<string, double> settled;
            return Settled.TryGetValue(co, out settled) && settled.Key != mode && StarSystem.fEpoch - settled.Value < 600.0 && StarSystem.fEpoch >= settled.Value;
        }

        private static bool TriedHold(CondOwner co)
        {
            double tried;
            return Tried.TryGetValue(co, out tried) && StarSystem.fEpoch - tried < 600.0 && StarSystem.fEpoch >= tried;
        }

        /// <summary>
        /// Before handing someone a duty: true while they should change first, because the uniform sheet asks
        /// for something they are not wearing in the situation they are in. Nothing is handed to them, so the
        /// change is the next thing they do. Three minutes at most; if it cannot be made, the duty goes ahead
        /// and this does not ask again for ten.
        /// </summary>
        internal static bool ChangeFirst(CondOwner co)
        {
            try
            {
                if (!Plugin.OutfitsOn.Value || !Made || co == null || co.tf == null || co.HasCond("IsAIManual") || LongRest.Active()) return false;
                bool duty = OnDuty(co), waiting = duty && SuitWorkWaiting(co);
                string situation = Uniform.Situation(co, duty, waiting);
                if (situation == "Watch" || Uniform.Get(co, situation) == Uniform.Auto) { Heading.Remove(co); return false; }
                string mode = Uniform.Mode(co, duty, waiting);
                if (Held.ContainsKey(co) || TriedHold(co) || SettledHold(co, mode) || Dressed(co, mode)) { Heading.Remove(co); return false; }
                float now = Time.unscaledTime, t;
                if (GaveUp.TryGetValue(co, out t) && now - t < 600f) return false;
                if (!Heading.TryGetValue(co, out t)) Heading[co] = t = now;
                if (now - t >= 180f) { Heading.Remove(co); GaveUp[co] = now; return false; }
                next = 0f;                                          // the change is looked at within the second
                return true;
            }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// On shift with jobs waiting aboard a ship that is not yours, or in bad air, and not in an EVA suit
        /// though there is one for them: the pressure suit is for duty aboard, the EVA suit for work outside.
        /// </summary>
        private static bool NeedsEva(CondOwner co)
        {
            if (!OnDuty(co) || !SuitWorkWaiting(co)) return false;
            CondOwner suit = SuitOn(co);
            return (suit == null || !suit.HasCond("IsEVASuit")) && FindSuit(co, "IsEVASuit") != null;
        }

        private static void Decide(CondOwner co)
        {
            string order;
            Ordered.TryGetValue(co, out order);
            bool duty = OnDuty(co);
            // Suit work only holds a change back for someone on shift: off duty, it is not theirs to do.
            bool waiting = order == null && duty && SuitWorkWaiting(co);
            List<CondOwner> lockers = Stores(co);
            // The stock game strips the suit the moment the air is good. Hold that off while we are in charge:
            // that is, while there is somewhere to stow a suit, or suit work is waiting.
            // Work outside calls for the EVA suit: fetched before the work goes on, and kept until that work is done.
            int evaChoice = Uniform.Get(co, "EvaWork");
            // Only when outside work is the situation in force: not in an emergency, not under a burn.
            bool fetch = waiting && Uniform.Situation(co, duty, waiting) == "EvaWork" && !Burns.Dressing(co.ship) && NeedsEva(co) && (evaChoice == Uniform.Auto || evaChoice == Uniform.Eva);
            // Work mode: outside work waiting and not in an EVA suit, with none free for them: backed off from that
            // work (the claim gate keeps them off it) rather than sent to a lock they would be turned back from.
            if (waiting && !fetch && Plugin.SuitSafety.Value && WornSuitMode(co) != "EVA" && Uniform.Situation(co, duty, waiting) == "EvaWork" && !Burns.Dressing(co.ship) && FindSuit(co, "IsEVASuit") == null)
            {
                BackOffEva(co, "suit", "no EVA suit free for them aboard (work in airless space is done in one)");
                return;
            }
            bool urgent = order != null || fetch;
            bool ours = lockers.Count > 0 || waiting;
            if (ours) { if (co.GetCondAmount("IsSeekUnwearCooldown") <= 0.0) co.SetCondAmount("IsSeekUnwearCooldown", 1.0); }
            else if (co.GetCondAmount("IsSeekUnwearCooldown") > 0.0) co.ZeroCondAmount("IsSeekUnwearCooldown");

            // What the sheet asks of them now, for the log: a line when that changes, and why when it cannot be met.
            string situation = Uniform.Situation(co, duty, waiting);
            int kind = Uniform.Get(co, situation);
            bool sheet = order == null && kind != Uniform.Auto;
            string modeWhy;
            string sheetMode = Uniform.Mode(co, duty, waiting, out modeWhy);
            if (waiting && Uniform.Get(co, "EvaWork") == Uniform.Auto && modeWhy.StartsWith("AUTO, outside work", StringComparison.Ordinal))
            {
                string where;
                if (SuitWork(co, out where) && where != null) modeWhy += " on " + where;
            }
            // One line whenever what they are dressed for changes: the situation, the sheet's cell (or AUTO), the
            // mode, and why.
            string was;
            SheetMode.TryGetValue(co, out was);
            if (order == null && was != sheetMode)
                Plugin.Log.LogInfo("Uniform: " + co.strName + " " + Uniform.Title(situation) + " (" + Uniform.Labels[kind] + "): dressed for " + sheetMode + ": " + modeWhy + (was != null ? " (was " + was + ")" : ""));
            if (order == null) SheetMode[co] = sheetMode;
            bool prompt = order == null && Prompted(co);
            // A change you asked for on the sheet waits while they are at work: no wider than that.
            Func<string, string, bool> cannot = (reason, detail) =>
            {
                string line = "cannot wear " + Uniform.Labels[kind] + " for " + Uniform.Title(situation) + " yet: " + reason;
                if (sheet && Due(co, line) && (lockers.Count == 0 || !Dressed(co, sheetMode))) Why(co, line, detail);      // only when it matters: not dressed for it
                return true;
            };

            // An order is carried out from wherever they are: the change itself happens at the locker, in the ship's air.
            if (co.HasCond("IsInCombat")) { cannot("in a fight", null); return; }
            // Held in a seat for a burn: the seat comes first; only an order of yours moves them.
            if (order == null && Burns.Holds(co)) { cannot("in a safe place for a burn", null); return; }
            if (!urgent && !SafeHere(co)) { cannot("the air where they stand is not fit to change in", null); return; }

            // What you told them to wear stands until their shift changes: nobody quietly changes back. A change
            // on the uniform sheet since then replaces it (the click clears it).
            KeyValuePair<string, bool> held;
            if (order == null && Held.TryGetValue(co, out held))
            {
                if (held.Value == duty) { cannot("keeping the outfit you ordered until their shift changes", " (" + held.Key + ")"); return; }
                Held.Remove(co);
            }
            bool alarm = Uniform.Emergency(co.ship);
            string mode = order ?? sheetMode;
            // Back from work in airless space: the EVA suit stays on ten minutes after the last of it was waiting,
            // so a trickle of jobs does not have them change in and out.
            double worked;
            if (order == null && !alarm && mode != "EVA" && WornSuitMode(co) == "EVA" && EvaWorked.TryGetValue(co, out worked) && StarSystem.fEpoch >= worked && StarSystem.fEpoch - worked < 600.0)
            { cannot("work in airless space was waiting less than ten minutes ago: stays in the EVA suit", null); return; }
            // Called out by the watch: helmets go on over whatever suit is worn, and stay on.
            // (With suit safety on, the helmet is left to Helmets(), which checks the suit's air first.)
            if (alarm && order == null && SuitOn(co) != null && !HelmetOn(co) && !Plugin.SuitSafety.Value) HelmetUp(co);

            // The helmet needs no locker: in good air it comes off and goes on the suit's own clip, there and
            // then, whatever they are doing. With suit work waiting it stays on, unless they are off doing
            // something else (a workout, a watch, their books).
            // It never comes off someone who is on their way out: anything they are doing or about to do that
            // is off this ship or in bad air, or a walk that ends there, and it stays exactly as it is. Nor in
            // the middle of other work: only when they are idle or at one of their own pursuits.
            // Helmets on and off are done every tick by Helmets(), whatever they are doing: not here.

            // Suit work waiting holds a change back, unless the sheet has its own choice for EVA work other
            // than the EVA suit: then that is what they change into, like any other choice on the sheet.
            bool waitHolds = waiting && (evaChoice == Uniform.Auto || evaChoice == Uniform.Eva);
            // A duty this mod handed out (study, a workout) is no reason to wait: after a change on the sheet,
            // or when called out, it is dropped for the change. After a change on the sheet a watch is too.
            bool leisure = Duties.OnlyOurs(co, prompt);
            bool preempt = urgent || ((prompt || alarm) && leisure);
            bool free = co.aQueue == null || co.aQueue.Count == 0 || Duties.OnlyWandering(co);
            if (!urgent)
            {
                if (!ours) { cannot("no locker aboard they may use", null); return; }
                if (waitHolds) { cannot("suit work is waiting", null); return; }
                if (Outbound(co)) { cannot("on their way off the ship", null); return; }
                if (!free && !preempt) { cannot("busy with something that is not one of this mod's duties; they change when it is done", " (" + Doing(co) + ")"); return; }
            }
            if (co.HasCond("Sleeping") || co.HasCond("SleepingComfortable")) { cannot("asleep", null); return; }
            // Already on their way to change: leave them to it.
            Interaction doing = co.GetInteractionCurrent();
            if (doing != null && doing.strName == ChangeIa) return;
            if (co.aQueue != null) foreach (Interaction q in co.aQueue) if (q != null && q.strName == ChangeIa) return;
            // One try every ten minutes when a visit achieved nothing, so nobody paces to a locker and back.
            if (TriedHold(co))
            {
                if (order != null) { Ordered.Remove(co); co.LogMessage(co.strNameFriendly + " cannot finish changing: nowhere to put something, or nothing to put on.", "Badish", co.strID, null); }
                else if (fetch || (SuitOn(co) == null && CrossingWork(co))) BackOffEva(co, "change", "a visit to a locker for the EVA suit achieved nothing (no room to stow what comes off, or the suit or helmet would not go on)");
                else cannot("a locker visit a few minutes ago achieved nothing; tries again ten minutes after it", null);
                return;
            }

            // Someone who has just changed suits for one thing does not change back for ten minutes unless
            // told to, called out, or sent outside: suit work that comes and goes between jobs is no reason
            // to strip and re-dress. A change on the sheet clears this.
            if (order == null && !fetch && !alarm && SettledHold(co, mode)) { cannot("changed suits less than ten minutes ago", null); return; }

            Kit kit = Plan(co, mode, lockers);
            foreach (string note in kit.Notes)
                if (sheet || note.StartsWith("has no helmet", StringComparison.Ordinal) || note.StartsWith("cannot carry", StringComparison.Ordinal)) Why(co, note);
            CondOwner at = null;
            // What goes back anywhere but an EVA locker first: clothes in the way of a suit hanging there come off at
            // their own locker, before the walk to it.
            foreach (KeyValuePair<CondOwner, CondOwner> put in kit.Stow) if (!EvaLocker.Is(put.Value)) { at = put.Value; break; }
            if (at == null) foreach (KeyValuePair<CondOwner, CondOwner> put in kit.Stow) { at = put.Value; break; }
            if (at == null) foreach (CondOwner item in kit.Wear) { at = Holder(item); if (at != null) break; }
            if (at == null) foreach (CondOwner item in kit.Under) { at = Holder(item); if (at != null) break; }
            if (at == null)
            {
                // Nothing left that needs a locker.
                if ((fetch && WornSuitMode(co) != "EVA") || (SuitOn(co) == null && CrossingWork(co))) { BackOffEva(co, "change", "no way to get into an EVA suit at a locker they may use" + (kit.Notes.Count > 0 ? " (" + kit.Notes[0] + ")" : "")); return; }
                if (alarm && SuitOn(co) != null && !HelmetOn(co) && !Plugin.SuitSafety.Value) HelmetUp(co);   // with suit safety on, Helmets() seals after its checks
                if (order != null) { Ordered.Remove(co); Held[co] = new KeyValuePair<string, bool>(order, duty); }
                Prompt.Remove(co);
                return;
            }
            Interaction ia = DataHandler.GetInteraction(ChangeIa, null, false);
            if (ia == null) return;
            if ((preempt || free) && co.aQueue != null && co.aQueue.Count > 0)
            {
                Duties.EndedByMod(co, order != null ? "your order to change" : fetch ? "sent for an EVA suit for outside work" : alarm ? "an emergency: changing" : prompt ? "a change of dress you asked for on the sheet" : "a change of dress while wandering");
                // Your order comes before whatever they were in the middle of: that is dropped, and picked up again after.
                foreach (Interaction q in co.aQueue) if (q != null) q.bCancel = true;
                if (Duties.HandleCancels != null) Duties.HandleCancels.Invoke(co, null);
            }
            Prompt.Remove(co);
            ia.objUs = co; ia.objThem = at;
            ia.bManual = order != null;
            double seconds = ChangeSeconds(kit, at);
            ia.fDuration = seconds / 3600.0;
            ia.fDurationOrig = ia.fDuration;
            Pending[co] = mode;
            Tried[co] = StarSystem.fEpoch;
            bool queued = co.QueueInteraction(at, ia, false, false);
            Plugin.Log.LogInfo("Outfits: " + co.strName + " (" + mode + (order != null ? ", ordered" : "") + ") goes to " + at.strName + ": " + Describe(kit)
                + (seconds > ChangeSecondsQuick ? " (" + (seconds / 60.0).ToString("0.#") + " min: an EVA suit off or onto a shelf)" : "") + (queued ? "" : " [could not be queued]"));
            if (!queued) Pending.Remove(co);
        }

        private const double ChangeSecondsQuick = 20.0;

        /// <summary>
        /// How long the change at this locker takes: 20 seconds, as for clothes and pressure suits, unless an EVA suit
        /// comes off a shelf here or goes onto one (anywhere but an EVA locker's hook): then EvaChangeMinutes. At 0, 20
        /// seconds everywhere. This is the outfit rules' own change; dressing someone by hand is the game's.
        /// </summary>
        private static double ChangeSeconds(Kit kit, CondOwner at)
        {
            float minutes = Plugin.EvaChangeMinutes.Value;
            if (minutes <= 0f || at == null) return ChangeSecondsQuick;
            bool slow = false;
            foreach (KeyValuePair<CondOwner, CondOwner> put in kit.Stow)
                if (put.Value == at && put.Key.HasCond("IsEVASuit") && !EvaLocker.Is(at)) slow = true;
            foreach (CondOwner item in kit.Wear)
                if (item.HasCond("IsEVASuit") && Holder(item) == at && EvaLocker.HookBay(item) < 0) slow = true;
            return slow ? Math.Max(ChangeSecondsQuick, minutes * 60.0) : ChangeSecondsQuick;
        }

        private static string Describe(Kit kit)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (KeyValuePair<CondOwner, CondOwner> put in kit.Stow) sb.Append(" stow ").Append(put.Key.strName).Append(" in ").Append(put.Value.strName).Append(';');
            foreach (CondOwner item in kit.Wear) sb.Append(" wear ").Append(item.strName).Append(" from ").Append(Holder(item) != null ? Holder(item).strName : "?").Append(';');
            foreach (CondOwner item in kit.Under) sb.Append(" under ").Append(item.strName).Append(" from ").Append(Holder(item) != null ? Holder(item).strName : "?").Append(';');
            return sb.Length > 0 ? sb.ToString() : " nothing";
        }

        /// <summary>Helmet from the suit's clip, or wherever else on them it is, onto the head.</summary>
        private static bool HelmetUp(CondOwner co)
        {
            foreach (CondOwner item in co.GetCOs(true, null))
            {
                if (item == null || !IsHelmet(item) || item.HasCond("IsDamaged")) continue;
                CondOwner was = item.objCOParent;
                item.RemoveFromCurrentHome(true);
                if (co.compSlots.SlotItem("head_out", item, true)) { Recarry(item); return true; }
                if (was != null && was.objContainer != null) was.objContainer.AddCO(item);
                Recarry(item);
            }
            return false;
        }

        private static string Doing(CondOwner co)
        {
            Interaction now = co.GetInteractionCurrent();
            return now != null && now.strName != null ? now.strName : "something queued";
        }

        private static bool Unoccupied(CondOwner co)
        {
            return (co.aQueue == null || co.aQueue.Count == 0) && co.GetInteractionCurrent() == null;
        }

        private static bool Elsewhere(CondOwner co, CondOwner target)
        {
            if (target == null || target == co || target.tf == null || target.ship == null) return false;
            if (target.ship != co.ship) return true;
            // Its room by the game's own route; a room that cannot be found counts as airless (keep the helmet on).
            string bad; bool known;
            if (SafeAt(target, out bad, out known)) return false;
            if (!known) NoteUnplaced(target, "counted as airless for helmets");
            return true;
        }

        /// <summary>
        /// Heading somewhere a helmet is needed: something they are doing or have queued is on another ship
        /// or in bad air, or the walk they are on ends there. The airlock on the way still reads as good air,
        /// which is exactly when a helmet must not come off.
        /// </summary>
        private static bool Outbound(CondOwner co)
        {
            Interaction now = co.GetInteractionCurrent();
            if (now != null && Elsewhere(co, now.objThem)) return true;
            if (co.aQueue != null) foreach (Interaction q in co.aQueue) if (q != null && Elsewhere(co, q.objThem)) return true;
            Pathfinder pf = co.Pathfinder;
            if (pf != null && pf.tilDest != null && pf.tilDest.coProps != null && Elsewhere(co, pf.tilDest.coProps)) return true;
            return false;
        }

        private static bool OnDuty(CondOwner co)
        {
            // The player keeps no roster: on duty while there is work they could take, or while they are fresh.
            if (co == CrewSim.coPlayer) return co.GetCondAmount("StatSleep") < 14.0 || Duties.WorkWaiting(co) || SuitWorkWaiting(co);
            return co.HasCond("IsShiftWork");
        }

        /// <summary>The mode that keeps the suit they have on: EVA, G (a pressure suit with g support) or PS; null if none.</summary>
        internal static string WornSuitMode(CondOwner co)
        {
            CondOwner suit = SuitOn(co);
            if (suit == null) return null;
            if (suit.HasCond("IsEVASuit")) return "EVA";
            return Uniform.GSupport(suit) ? "G" : "PS";
        }

        internal static bool HelmetOn(CondOwner co)
        {
            foreach (CondOwner item in Worn(co)) if (IsHelmet(item)) return true;
            return false;
        }

        internal static CondOwner SuitOn(CondOwner co)
        {
            foreach (CondOwner item in Worn(co)) if (IsSuit(item)) return item;
            return null;
        }

        /// <summary>
        /// Helmet off the head and onto the suit: its clip point first, then any pocket with room. A helmet
        /// carried this way is the first place the game looks when they next need one.
        /// </summary>
        private static bool ClipHelmet(CondOwner co)
        {
            CondOwner suit = SuitOn(co), helmet = null;
            foreach (CondOwner item in Worn(co)) if (IsHelmet(item)) { helmet = item; break; }
            if (suit == null || helmet == null) return false;
            List<CondOwner> into = new List<CondOwner>();
            foreach (CondOwner part in suit.GetCOs(true, null))
            {
                if (part == null || part == helmet || part.objContainer == null || part.objCOParent != suit) continue;
                if (part.strCODef != null && part.strCODef.StartsWith("PocketClip", StringComparison.Ordinal)) into.Insert(0, part); else into.Add(part);
            }
            if (suit.objContainer != null) into.Add(suit);
            foreach (CondOwner box in into)
            {
                if (!box.objContainer.CanFit(helmet, false, false, true)) continue;
                helmet.RemoveFromCurrentHome(true);
                bool clipped = box.objContainer.AddCO(helmet) == null;
                if (!clipped) co.AddCO(helmet, true, false, true);          // it would not go after all: back on
                Recarry(helmet);
                return clipped;
            }
            return false;
        }

        // ---- what should change, and where ----
        private class Kit
        {
            internal readonly List<KeyValuePair<CondOwner, CondOwner>> Stow = new List<KeyValuePair<CondOwner, CondOwner>>();   // item -> locker
            internal readonly List<CondOwner> Wear = new List<CondOwner>();
            internal readonly List<CondOwner> Under = new List<CondOwner>();    // clothes to go on under a suit, if its slots leave room
            internal readonly List<string> Notes = new List<string>();          // why something asked for is not in the plan, for the log
            internal readonly Dictionary<CondOwner, int> Bay = new Dictionary<CondOwner, int>();    // which bay of an EVA locker a thing is stowed in
            internal int BayOf(CondOwner item) { int b; return Bay.TryGetValue(item, out b) ? b : -1; }
        }

        private static readonly HashSet<string> Clash = new HashSet<string>();   // "suit kind|garment kind" that cannot be worn together

        private static bool KeptStocked(CondOwner locker) { return locker.mapGUIPropMaps != null && locker.mapGUIPropMaps.ContainsKey("Quartermaster"); }
        private static bool Named(CondOwner locker) { return locker.mapGUIPropMaps != null && locker.mapGUIPropMaps.ContainsKey("Rename"); }

        /// <summary>
        /// There is a free space in this locker the item's shape will go in: on its shelf, or in a bag in it.
        /// The game's own room check only adds up free squares, so a suit could pass it in a rack with no
        /// gap its size, come off, fail to go in, and go straight back on. A locker that would not take
        /// the item is not offered it again for ten minutes.
        /// </summary>
        private static bool Fits(CondOwner item, CondOwner locker) { return Fits(item, locker, -1); }

        private static bool Fits(CondOwner item, CondOwner locker, int bay)
        {
            double when;
            if (EvaLocker.Is(locker))
            {
                // An EVA locker: an EVA suit on a free hook, a helmet on a free shelf (a pressure suit only in a change at a
                // bay, see ShelveFor). Clothes and shoes have no place in it.
                if (Refused.TryGetValue(item.strID + "|" + locker.strID, out when) && StarSystem.fEpoch - when < 600.0 && StarSystem.fEpoch >= when) return false;
                foreach (CondOwner box in EvaLocker.Boxes(locker, item, bay, LastBay(item))) if (Space(box.objContainer, item)) return true;
                return false;
            }
            if (locker.objContainer == null || !locker.objContainer.CanFit(item, false, true, true)) return false;
            if (Refused.TryGetValue(item.strID + "|" + locker.strID, out when) && StarSystem.fEpoch - when < 600.0 && StarSystem.fEpoch >= when) return false;
            if (Space(locker.objContainer, item)) return true;
            foreach (CondOwner inside in locker.objContainer.GetCOs(true, null))
                if (inside != null && inside != item && inside.objContainer != null && inside.objCOParent == locker && !inside.HasCond("IsLiquid") && !IsSuit(inside) && Space(inside.objContainer, item)) return true;
            return false;
        }

        private static bool Space(Container box, CondOwner item)
        {
            PairXY xy;
            return box.AllowedCO(item) && box.CanAddSimple(item, out xy);
        }

        private static readonly Dictionary<string, double> Refused = new Dictionary<string, double>();   // "item|locker" -> when it would not go in

        private static bool Holds(CondOwner locker, CondOwner except, Func<CondOwner, bool> what)
        {
            if (locker == null) return false;
            List<CondOwner> held = locker.GetCOs(true, null);
            if (held == null) return false;
            foreach (CondOwner inside in held)
                if (inside != null && inside != except && what(inside)) return true;
            return false;
        }

        /// <summary>
        /// Where this goes when it comes off, the first of these with room. A suit or helmet: back where it
        /// came from; a locker that holds their other suit gear; their own locker; a locker that holds suits;
        /// a common locker nobody has named. Clothes and shoes: back where they came from; their own locker;
        /// a locker that holds clothes; an unnamed common one. Kept-stocked racks are never used.
        /// </summary>
        private static CondOwner PlaceFor(CondOwner co, CondOwner item, List<CondOwner> lockers)
        {
            string noted = Note(item, "home");
            if (noted != null)
            {
                foreach (CondOwner c in lockers) if (c.strID == noted && Fits(item, c)) return c;
                bool known = false;
                foreach (CondOwner c in lockers) if (c.strID == noted) known = true;
                if (!known) Note(item, "home", null);              // gone, or not somewhere clothes belong
            }
            bool hard = IsSuit(item) || IsHelmet(item);
            Func<CondOwner, bool> alike = hard
                ? (Func<CondOwner, bool>)(x => IsSuit(x) || IsHelmet(x))
                : (x => (SlotFor(x) != null && !IsSuit(x) && !IsHelmet(x)) || x.HasCond("IsShoe"));
            if (hard)
                foreach (CondOwner c in lockers)
                    if (Fits(item, c) && Holds(c, item, x => alike(x) && OwnerOf(x) == co.strID)) return c;
            foreach (CondOwner c in lockers) if (Owner(c) == co.strID && Fits(item, c)) return c;
            foreach (CondOwner c in lockers) if (Fits(item, c) && Holds(c, item, alike)) return c;
            foreach (CondOwner c in lockers) if (!Named(c) && Fits(item, c)) return c;
            return null;                                            // nowhere suitable has room: it stays on
        }

        /// <summary>True when there is nothing to put on or take off for this mode: dressed for it, or as near as the ship's kit allows.</summary>
        internal static bool Dressed(CondOwner co, string mode)
        {
            try
            {
                if (!Plugin.OutfitsOn.Value || !Made || co == null || co.tf == null) return true;
                List<CondOwner> lockers = Stores(co);
                if (lockers.Count == 0) return true;
                Kit kit = Plan(co, mode, lockers);
                foreach (CondOwner item in kit.Wear) if (IsSuit(item) || IsHelmet(item)) return false;      // a helmet to fetch counts too
                foreach (KeyValuePair<CondOwner, CondOwner> put in kit.Stow) if (IsSuit(put.Key)) return false;
                return true;
            }
            catch (Exception) { return true; }
        }

        private static Kit Plan(CondOwner co, string mode, List<CondOwner> lockers)
        {
            Kit kit = new Kit();
            List<CondOwner> worn = Worn(co);
            CondOwner suit = SuitOn(co);
            bool suitedAfter = suit != null;
            if (mode == "Duty" || mode == "EVA" || mode == "PS" || mode == "G")
            {
                string kind = mode == "EVA" ? "IsEVASuit" : "IsPSSuit";
                // The uniform sheet can ask for a pressure suit of one sort: with g support, or the plain working one.
                Func<CondOwner, bool> prefer = mode == "G" ? (Func<CondOwner, bool>)Uniform.GSupport : mode == "PS" ? (Func<CondOwner, bool>)(x => !Uniform.GSupport(x)) : null;
                CondOwner want = null;
                string sort = mode == "EVA" ? "EVA suit" : mode == "G" ? "pressure suit with g support" : mode == "PS" ? "plain pressure suit" : "pressure suit";
                if (suit == null || !suit.HasCond(kind))
                {
                    want = FindSuit(co, kind, prefer);
                    if (want == null) kit.Notes.Add("has no " + (mode == "EVA" ? "EVA suit" : "pressure suit") + " aboard in a locker they may use");
                    else if (prefer != null && !prefer(want)) kit.Notes.Add("has no " + sort + " aboard they may use; wears " + want.strName + " instead");
                }
                else if (prefer != null && !prefer(suit))
                {
                    // Suited, but in the other sort: change only if the sort asked for is to be had.
                    want = FindSuit(co, kind, prefer);
                    if (want != null && !prefer(want)) want = null;
                    if (want == null) kit.Notes.Add("has no " + sort + " aboard they may use; keeps " + suit.strName + " on");
                }
                // The other suit goes back first. With nowhere to put it, the change is not started: it stays on.
                // Into an EVA suit off a locker's hook, the pressure suit goes on that bay's shelf if it is free.
                if (want != null && (suit == null || ShelveFor(kit, co, suit, want) || Put(kit, co, suit, lockers)))
                {
                    kit.Wear.Add(want);
                    suitedAfter = true;
                    if (suit != null) HookFor(kit, suit, want);
                    CondOwner from = Holder(want);
                    if (from != null && EvaLocker.Is(from)) ClearFor(kit, co, want, suit, lockers);
                }
                else if (want != null) kit.Notes.Add("cannot take off " + suit.strName + " for " + want.strName + ": no locker they may use has a gap it fits");
                // Whatever suit they will be in, its helmet comes too: carried on the suit, or worn for outside.
                CondOwner target = null;
                foreach (CondOwner item in kit.Wear) if (IsSuit(item)) target = item;
                bool swap = target != null && suit != null;
                if (target == null) target = suit;
                if (target != null) HelmetFor(kit, co, mode, target, swap ? suit : null, lockers);
            }
            else
            {
                // A suit with nowhere to go stays on, and clothes go under it as usual.
                if (suit != null)
                {
                    suitedAfter = !Put(kit, co, suit, lockers);
                    if (suitedAfter) kit.Notes.Add("cannot take off " + suit.strName + ": no locker they may use has a gap it fits, so it stays on");
                }
                else
                {
                    foreach (CondOwner item in worn) if (IsHelmet(item)) Put(kit, co, item, lockers);
                    suitedAfter = false;
                }
            }
            {
                // Clothes: a top and something on the legs. Off duty they are the outfit. Under a suit they go on
                // too, where the suit leaves the slots free.
                CondOwner over = null;
                if (suitedAfter)
                {
                    over = suit;
                    foreach (CondOwner item in kit.Wear) if (IsSuit(item)) over = item;
                }
                List<CondOwner> into = suitedAfter ? kit.Under : kit.Wear;
                bool top = false, legs = false;
                foreach (CondOwner item in worn)
                {
                    string slot = SlotFor(item);
                    if (slot == null || IsHelmet(item) || IsSuit(item)) continue;
                    if (slot.StartsWith("shirt_", StringComparison.Ordinal)) top = true;
                    if (slot.StartsWith("pants_", StringComparison.Ordinal) || item.HasCond("IsJumpsuit")) legs = true;
                }
                if (!top || !legs)
                    foreach (bool mineOnly in new[] { true, false })
                        foreach (CondOwner store in lockers)
                            foreach (CondOwner item in Inside(store))
                            {
                                string slot = SlotFor(item);
                                if (item == null || slot == null || IsSuit(item) || IsHelmet(item) || !Allowed(co, item)) continue;
                                if (mineOnly && OwnerOf(item) != co.strID) continue;
                                if (over != null && Clash.Contains(over.strCODef + "|" + item.strCODef)) continue;
                                bool isTop = slot.StartsWith("shirt_", StringComparison.Ordinal), isLegs = slot.StartsWith("pants_", StringComparison.Ordinal);
                                if (isTop && !top) { into.Add(item); top = true; if (item.HasCond("IsJumpsuit")) legs = true; }
                                else if (isLegs && !legs) { into.Add(item); legs = true; }
                            }
                // Dressing for g: legwear that helps under g goes on as well (compression leggings fit under a
                // pressure suit). Whatever is in its slot comes off when it is put on.
                if (mode == "G")
                {
                    bool helped = false;
                    foreach (CondOwner item in worn) if (!IsSuit(item) && Uniform.GHelp(item)) helped = true;
                    foreach (CondOwner item in into) if (Uniform.GHelp(item)) helped = true;
                    if (!helped)
                        foreach (bool mineOnly in new[] { true, false })
                        {
                            if (helped) break;
                            foreach (CondOwner store in lockers)
                            {
                                if (helped) break;
                                foreach (CondOwner item in Inside(store))
                                {
                                    string slot = SlotFor(item);
                                    if (item == null || slot == null || !slot.StartsWith("pants_", StringComparison.Ordinal) || IsSuit(item) || !Allowed(co, item)) continue;
                                    if (mineOnly && OwnerOf(item) != co.strID) continue;
                                    if (over != null && Clash.Contains(over.strCODef + "|" + item.strCODef)) continue;
                                    if (!Uniform.GHelp(item)) continue;
                                    into.RemoveAll(x => SlotFor(x) == slot);
                                    into.Add(item);
                                    helped = true;
                                    break;
                                }
                            }
                        }
                }
            }
            if (Plugin.Shoes.Value)
            {
                List<CondOwner> on = ShoesOn(co);
                if (!ShoesWanted(co, suitedAfter)) foreach (CondOwner shoe in on) Put(kit, co, shoe, lockers);
                else
                {
                    bool left = false, right = false;
                    foreach (CondOwner shoe in on) { if (Left(shoe)) left = true; else right = true; }
                    foreach (bool mineOnly in new[] { true, false })
                        foreach (CondOwner store in lockers)
                            foreach (CondOwner item in Inside(store))
                            {
                                if (item == null || !item.HasCond("IsShoe") || !Allowed(co, item) || kit.Wear.Contains(item)) continue;
                                if (mineOnly && OwnerOf(item) != co.strID) continue;
                                bool l = Left(item);
                                if (l && !left) { kit.Wear.Add(item); left = true; }
                                else if (!l && !right) { kit.Wear.Add(item); right = true; }
                            }
                }
            }
            return kit;
        }

        private static Dictionary<string, string> suitHelmets;

        /// <summary>
        /// The helmet made for a suit, read from the game's own "suit plus helmet" loot (OutfitPS03 with
        /// OutfitHelmet02, OutfitPS04 with OutfitHelmetPS04, OutfitEVA01A with OutfitHelmet03, and so on).
        /// </summary>
        private static string HelmetDefFor(CondOwner suit)
        {
            if (suit == null || suit.strCODef == null) return null;
            if (suitHelmets == null)
            {
                suitHelmets = new Dictionary<string, string>();
                const string tail = "FullPlusHelmet";
                if (DataHandler.dictLoot != null)
                    foreach (KeyValuePair<string, Loot> kv in DataHandler.dictLoot)
                    {
                        if (kv.Key == null || !kv.Key.EndsWith(tail, StringComparison.Ordinal) || kv.Value == null || kv.Value.aLoots == null) continue;
                        foreach (string line in kv.Value.aLoots)
                        {
                            if (line == null || !line.StartsWith("OutfitHelmet", StringComparison.Ordinal)) continue;
                            int eq = line.IndexOf('=');
                            suitHelmets[kv.Key.Substring(0, kv.Key.Length - tail.Length)] = eq > 0 ? line.Substring(0, eq) : line;
                            break;
                        }
                    }
            }
            string def = suit.strCODef, helmet;
            foreach (string end in new[] { "Off", "Dmg" }) if (def.EndsWith(end, StringComparison.Ordinal)) def = def.Substring(0, def.Length - end.Length);
            if (suitHelmets.TryGetValue(def, out helmet)) return helmet;
            if (suitHelmets.TryGetValue(def + "A", out helmet)) return helmet;
            return null;
        }

        private static bool Within(CondOwner item, CondOwner outer)
        {
            for (CondOwner p = item.objCOParent; p != null; p = p.objCOParent) if (p == outer) return true;
            return false;
        }

        /// <summary>The suit has a clip or a pocket the helmet would go in, as ClipHelmet would put it.</summary>
        private static bool CanCarry(CondOwner suit, CondOwner helmet)
        {
            List<CondOwner> parts = suit.GetCOs(true, null);
            if (parts != null)
                foreach (CondOwner part in parts)
                    if (part != null && part != helmet && part.objContainer != null && part.objCOParent == suit && part.objContainer.CanFit(helmet, false, false, true)) return true;
            return suit.objContainer != null && suit.objContainer.CanFit(helmet, false, false, true);
        }

        /// <summary>
        /// The helmet for the suit they will be wearing. A helmet already with them counts: on their head or
        /// clipped to a suit that stays on, in their hands or pockets, or clipped to the suit they are about to
        /// fetch. One worn with, or clipped to, a suit that is going back to its locker goes with that suit.
        /// Otherwise one is fetched from a locker they may use: the one made for that suit first, then one of
        /// the same sort (pressure suit or EVA), their own before common ones, the suit's own locker before
        /// another, nearest first. It is carried on the suit unless it is going on their head (outside work,
        /// an emergency); a helmet that has nowhere on the suit to ride is left where it is.
        /// </summary>
        private static void HelmetFor(Kit kit, CondOwner co, string mode, CondOwner target, CondOwner leaving, List<CondOwner> lockers)
        {
            List<CondOwner> on = co.GetCOs(true, null) ?? new List<CondOwner>();
            bool goes = false;
            foreach (CondOwner item in on)
            {
                if (item == null || !IsHelmet(item) || item.HasCond("IsDamaged")) continue;
                if (leaving != null && (Within(item, leaving) || Worn(co).Contains(item))) { goes = true; continue; }     // goes away with the suit that comes off
                return;
            }
            if (target != SuitOn(co))
            {
                List<CondOwner> inside = target.GetCOs(true, null);
                if (inside != null) foreach (CondOwner item in inside) if (item != null && IsHelmet(item) && !item.HasCond("IsDamaged")) return;
            }
            bool eva = target.HasCond("IsEVASuit");
            string made = HelmetDefFor(target);
            CondOwner home = Holder(target);
            CondOwner best = null;
            int bestScore = -1;
            float bestD = float.MaxValue;
            foreach (CondOwner store in lockers)
            {
                List<CondOwner> held = Inside(store);
                if (held == null) continue;
                float d = Vector2.Distance(co.tf.position, store.tf.position);
                foreach (CondOwner item in held)
                {
                    if (item == null || !IsHelmet(item) || item.HasCond("IsDamaged") || !Allowed(co, item) || kit.Wear.Contains(item)) continue;
                    if (leaving != null && Within(item, leaving)) continue;
                    double when;
                    if (Unwearable.TryGetValue(item.strID, out when) && StarSystem.fEpoch - when < 3600.0 && StarSystem.fEpoch >= when) continue;
                    int score = (made != null && item.strCODef == made ? 8 : 0) + ((eva ? item.HasCond("IsEVAHelmet") : item.HasCond("IsPSHelmet")) ? 4 : 0)
                        + (OwnerOf(item) == co.strID ? 2 : 0) + (store == home ? 1 : 0);
                    if (score > bestScore || (score == bestScore && d < bestD)) { best = item; bestScore = score; bestD = d; }
                }
            }
            if (best == null && goes) return;                       // theirs goes in the locker with the old suit: fetched from there next
            if (best == null) { kit.Notes.Add("has no helmet for " + target.strName + " in any locker they may use; goes without"); return; }
            bool onHead = mode == "EVA" || Uniform.Emergency(co.ship);
            if (!onHead && !CanCarry(target, best)) { kit.Notes.Add("cannot carry " + best.strName + " on " + target.strName + ": no clip or pocket with room; left in its locker"); return; }
            kit.Wear.Add(best);
        }

        /// <summary>Plans putting it away; false when no locker has room for it.</summary>
        private static bool Put(Kit kit, CondOwner co, CondOwner item, List<CondOwner> lockers)
        {
            foreach (KeyValuePair<CondOwner, CondOwner> put in kit.Stow) if (put.Key == item) return true;      // already planned
            CondOwner place = PlaceFor(co, item, lockers);
            if (place != null) kit.Stow.Add(new KeyValuePair<CondOwner, CondOwner>(item, place));
            return place != null;
        }

        /// <summary>The bay of an EVA locker this thing last hung in, noted when it came off the hook; -1 if none.</summary>
        private static int LastBay(CondOwner item)
        {
            int b;
            string noted = Note(item, "evaBay");
            return noted != null && int.TryParse(noted, out b) ? b : -1;
        }

        /// <summary>
        /// Changing into an EVA suit off an EVA locker's hook: the pressure suit coming off goes on the shelf of the same
        /// bay, if it is free, and waits there for its wearer. False if it cannot (it then goes where it always would).
        /// </summary>
        private static bool ShelveFor(Kit kit, CondOwner co, CondOwner suit, CondOwner want)
        {
            if (suit == null || want == null || !suit.HasCond("IsPSSuit") || !want.HasCond("IsEVASuit")) return false;
            int bay = EvaLocker.HookBay(want);
            CondOwner locker = bay >= 0 ? want.objCOParent.objCOParent : null;
            if (locker == null || !EvaLocker.ShelfFree(locker, bay, suit) || !Fits(suit, locker, bay)) return false;
            kit.Stow.Add(new KeyValuePair<CondOwner, CondOwner>(suit, locker));
            kit.Bay[suit] = bay;
            return true;
        }

        /// <summary>Out of an EVA suit into the pressure suit waiting on a bay's shelf: the EVA suit goes on that bay's hook if it is free.</summary>
        private static void HookFor(Kit kit, CondOwner suit, CondOwner want)
        {
            if (suit == null || want == null || !suit.HasCond("IsEVASuit")) return;
            int bay = EvaLocker.ShelfBay(want);
            if (bay < 0) return;
            foreach (KeyValuePair<CondOwner, CondOwner> put in kit.Stow)
                if (put.Key == suit && put.Value == want.objCOParent.objCOParent) { kit.Bay[suit] = bay; return; }
        }

        /// <summary>
        /// An EVA locker has no room for clothes. Whatever the suit to be put on there would push off (a shirt, trousers,
        /// a backpack) is put away first, at its own locker, so the suit is not left on its hook for want of somewhere to
        /// put them.
        /// </summary>
        private static void ClearFor(Kit kit, CondOwner co, CondOwner want, CondOwner suit, List<CondOwner> lockers)
        {
            if (want.mapSlotEffects == null || co.compSlots == null) return;
            foreach (string key in want.mapSlotEffects.Keys)
            {
                Slot slot = co.compSlots.GetSlot(key);
                if (slot == null || slot.bHoldSlot || slot.aCOs == null || key == "drag") continue;
                foreach (CondOwner blocker in slot.aCOs)
                {
                    if (blocker == null || blocker == suit || blocker == want || IsHelmet(blocker)) continue;
                    if (!Put(kit, co, blocker, lockers)) kit.Notes.Add("cannot take off " + blocker.strName + " to make way for " + want.strName + ": no locker they may use has a gap it fits");
                }
            }
        }

        // ---- changing, at the locker ----
        /// <summary>
        /// At a locker, they do what can be done at that locker: put away what belongs in it, and put on what
        /// is in it. Anything kept elsewhere is another visit. With no locker given (waking from a long rest,
        /// when the walking is taken as read) everything is done at once.
        /// </summary>
        internal static void Change(CondOwner co, CondOwner at)
        {
            string want;
            if (co == null) return;
            if (!Pending.TryGetValue(co, out want)) { Plugin.Log.LogInfo("Outfits: " + co.strName + " finished a change with nothing pending"); return; }
            Pending.Remove(co);
            string why = null;
            if (co.compSlots == null || !SafeHere(co, out why))
            {
                Plugin.Log.LogInfo("Outfits: " + co.strName + " cannot change here: " + (why ?? "no slots"));
                if (Ordered.Remove(co)) co.LogMessage(co.strNameFriendly + " will not change here: the air is not fit to breathe.", "Badish", co.strID, null);
                return;
            }
            List<CondOwner> lockers = Stores(co);
            bool off = want == "Off";
            Kit kit = Plan(co, want, lockers);
            bool did = false;
            // A helmet goes on the head here only in an emergency or for someone already on their way out;
            // otherwise it rides on the suit, and goes on as they walk into airless space (see Helmets).
            // With suit safety on it rides the clip here, and Helmets() seals it within seconds if the suit can keep them alive.
            bool head = !Plugin.SuitSafety.Value && ((Uniform.Emergency(co.ship) && !co.HasCond("IsAIManual")) || (want == "EVA" && HeadingOut(co, true) != null));
            CondOwner suitBefore = SuitOn(co);
            foreach (KeyValuePair<CondOwner, CondOwner> put in kit.Stow)
            {
                if (at != null && put.Value != at) continue;
                if (IsSuit(put.Key)) ClipHelmet(co);                // the helmet goes away with its suit
                if (!StowInto(co, put.Key, put.Value, kit.BayOf(put.Key))) continue;
                did = true;
                // A helmet that would not go on the suit's clip goes in the same locker, if there is a gap for it.
                if (IsSuit(put.Key) && SuitOn(co) == null)
                    foreach (CondOwner item in Worn(co))
                        if (IsHelmet(item) && Fits(item, put.Value)) { StowInto(co, item, put.Value); break; }
            }
            foreach (CondOwner item in kit.Wear)
            {
                if (at != null && Holder(item) != at) continue;
                if (IsSuit(item) && SuitOn(co) != null) continue;   // the other suit is still on: its locker comes first
                if (IsHelmet(item) && SuitOn(co) == null) continue; // helmet after suit
                CondOwner came = IsHelmet(item) ? Holder(item) : null;
                if (!PutOn(co, item, at)) { if (IsHelmet(item)) Unwearable[item.strID] = StarSystem.fEpoch; continue; }
                did = true;
                // A helmet fetched for a suit rides on the suit's clip, not on the head: sealed in, they would
                // breathe the suit's own bottle. On the head only for outside work or an emergency.
                if (IsHelmet(item) && !head && !ClipHelmet(co))
                {
                    if (want == "EVA") { Plugin.Log.LogInfo("Outfits: " + co.strName + " could not clip " + item.strName + " to the EVA suit: kept on"); continue; }
                    bool back = came != null && StowInto(co, item, came);
                    Unwearable[item.strID] = StarSystem.fEpoch;
                    Plugin.Log.LogInfo("Outfits: " + co.strName + " could not clip " + item.strName + " to the suit: " + (back ? "put back" : "left on"));
                }
            }
            if (head && SuitOn(co) != null && !HelmetOn(co) && HelmetUp(co)) did = true;
            foreach (CondOwner item in kit.Under)
            {
                if (at != null && Holder(item) != at) continue;
                CondOwner over = SuitOn(co);
                if (PutOn(co, item, null, false)) did = true;
                else if (over != null) Clash.Add(over.strCODef + "|" + item.strCODef);      // that suit leaves no room for it: not tried again
            }
            Plugin.Log.LogInfo("Outfits: " + co.strName + " at " + (at != null ? at.strName : "(anywhere)") + " (" + want + "): planned" + Describe(kit) + " -> " + (did ? "changed" : "nothing done here"));
            if (off && Variety(co, at)) did = true;
            if (did) Tried.Remove(co);                              // more to do elsewhere: straight on to the next locker
            // Dressed for outside work in an EVA suit: a bottle with GoOutMinutes of air for it, swapped in from a locker if need be.
            if (did && want == "EVA" && Plugin.SuitSafety.Value && !co.HasCond("IsAIManual"))
            {
                SuitKit sk = SuitCheck(co);
                if (sk.Suit != null && sk.Eva && !sk.Damaged && (!sk.Sustains || sk.Minutes < Plugin.SuitGoOutMinutes.Value)
                    && !(EvaLocker.Is(at) && ClipSwap(co, sk, at, Plugin.SuitGoOutMinutes.Value, "dressed for outside work at " + at.strName)))
                    FetchBottle(co, sk, false, "dressed for outside work", Plugin.SuitGoOutMinutes.Value);
            }
            if (SuitOn(co) != suitBefore) Settled[co] = new KeyValuePair<string, double>(want, StarSystem.fEpoch);
        }

        /// <summary>
        /// After sleeping through part of a long rest. In bed: suit put away and their own clothes on, whatever
        /// is waiting; nobody with a bed to go to sleeps in a suit. Up again since: dressed for what they are on.
        /// The walking to lockers is taken as read.
        /// </summary>
        internal static void AfterSleep(CondOwner co, bool inBed)
        {
            if (!Plugin.OutfitsOn.Value || !Made || co == null || co.bDestroyed || !co.bAlive || co.tf == null || co.ship == null) return;
            if (co.HasCond("IsAIManual") || Stores(co).Count == 0) return;
            if (!inBed && OnDuty(co) && SuitWorkWaiting(co)) return;
            Pending[co] = inBed ? "Off" : Uniform.Mode(co, OnDuty(co), false);
            Change(co, null);
        }

        /// <summary>
        /// Into this locker. Suits and helmets go on the shelf; clothes and shoes go into a bag in the locker
        /// if there is one, since a bin has few slots. If it will not go, it goes back on.
        /// </summary>
        private static bool StowInto(CondOwner co, CondOwner item, CondOwner place, int bay = -1)
        {
            if (place == null) return false;
            bool eva = EvaLocker.Is(place);
            if (!eva && place.objContainer == null) return false;
            bool hard = IsSuit(item) || IsHelmet(item);
            List<CondOwner> into = new List<CondOwner>();
            if (eva) into.AddRange(EvaLocker.Boxes(place, item, bay, LastBay(item)));     // its hook, shelf or clip
            else
            {
                foreach (CondOwner inside in place.objContainer.GetCOs(true, null))
                    if (inside != null && inside != item && inside.objContainer != null && inside.objCOParent == place && !inside.HasCond("IsLiquid") && !IsSuit(inside) && Allowed(co, inside)) into.Add(inside);
                if (hard) into.Insert(0, place); else into.Add(place);
            }
            item.RemoveFromCurrentHome(true);
            foreach (CondOwner box in into)
                if (box.objContainer.AddCO(item) == null)
                {
                    // An EVA locker is home only to what hangs on its hooks. What waits on a shelf is marked as waiting for this person.
                    if (!eva || EvaLocker.OnHook(item)) Note(item, "home", place.strID);
                    if (eva && item.HasCond("IsPSSuit") && EvaLocker.ShelfBay(item) >= 0) Note(item, "evaShelf", co.strID);
                    Recarry(item);
                    Plugin.Log.LogInfo("Outfits: " + co.strName + " stows " + item.strName + " in " + place.strName + (box != place ? " (in " + box.strName + ")" : ""));
                    return true;
                }
            co.AddCO(item, true, false, true);
            Recarry(item);
            Refused[item.strID + "|" + place.strID] = StarSystem.fEpoch;
            Plugin.Log.LogInfo("Outfits: " + co.strName + " could not stow " + item.strName + " in " + place.strName + ": no room");
            return false;
        }

        /// <summary>
        /// Puts it on. The game decides which of the item's slots takes it. If something they are wearing is
        /// in the way (a suit wants the slots their clothes are in), that comes off first and goes in the
        /// locker they are at, or wherever it belongs if they are not at one.
        /// </summary>
        private static bool PutOn(CondOwner co, CondOwner item, CondOwner at, bool clear = true)
        {
            CondOwner from = Holder(item), inside = item.objCOParent;
            int hookBay = EvaLocker.HookBay(item);
            if (from != null && EvaLocker.IsInstalledDef(from.strCODef) && !EvaLocker.OnHook(item)) from = null;      // off an EVA locker's shelf: its home stays where it was
            List<string> keys = new List<string>();
            if (item.mapSlotEffects != null) foreach (string key in item.mapSlotEffects.Keys) keys.Add(key);
            item.RemoveFromCurrentHome(true);
            bool on = Slotted(co, item, keys);
            if (!on && clear)
            {
                // Clear the way: whatever is in the slots it could go in.
                List<CondOwner> lockers = null;
                foreach (string key in keys)
                {
                    Slot slot = co.compSlots.GetSlot(key);
                    if (slot == null || slot.aCOs == null) continue;
                    foreach (CondOwner blocker in new List<CondOwner>(slot.aCOs))
                    {
                        if (blocker == null || blocker == item) continue;
                        if (lockers == null) lockers = Stores(co);
                        CondOwner place = at != null && Fits(blocker, at) ? at : PlaceFor(co, blocker, lockers);
                        bool away = place != null && (at == null || place == at) && StowInto(co, blocker, place);
                        Plugin.Log.LogInfo("Outfits: " + co.strName + " takes off " + blocker.strName + " (slot " + key + ") to make way for " + item.strName + ": " + (away ? "stowed" : "nowhere here to put it"));
                    }
                }
                on = Slotted(co, item, keys);
            }
            Plugin.Log.LogInfo("Outfits: " + co.strName + " puts on " + item.strName + " (slots " + string.Join(",", keys.ToArray()) + "): " + (on ? "on" : "would not go on"));
            if (on)
            {
                if (from != null) Note(item, "home", from.strID);
                if (hookBay >= 0) Note(item, "evaBay", hookBay.ToString());
                Note(item, "evaShelf", null);
                Recarry(item);
                return true;
            }
            if (inside != null && inside.objContainer != null) inside.objContainer.AddCO(item);
            Recarry(item);
            return false;
        }

        private static bool Slotted(CondOwner co, CondOwner item, List<string> keys)
        {
            foreach (string key in keys)
            {
                Slot slot = co.compSlots.GetSlot(key);
                if (slot == null || slot.bHoldSlot) continue;                  // worn, not held in the hand
                if (co.compSlots.SlotItem(key, item, false)) return true;
            }
            return false;
        }

        // ---- shoes ----
        private static List<CondOwner> ShoesOn(CondOwner co)
        {
            List<CondOwner> on = new List<CondOwner>();
            if (co.compSlots == null) return on;
            foreach (Slot slot in co.compSlots.GetSlotsDepthFirst(true))
            {
                if (slot == null || slot.aCOs == null || (slot.strName != "shoeL" && slot.strName != "shoeR")) continue;
                foreach (CondOwner item in slot.aCOs) if (item != null && item.HasCond("IsShoe") && !on.Contains(item)) on.Add(item);
            }
            return on;
        }

        private static bool Left(CondOwner shoe)
        {
            if (shoe.mapSlotEffects != null) foreach (string slot in shoe.mapSlotEffects.Keys) return slot == "shoeL";
            return false;
        }

        private static bool Suited(CondOwner co) { return co.HasCond("IsWearingEVASuit") || co.HasCond("IsWearingPressureSuit"); }

        private const double ShoeGrav = 0.05;                  // G: below this they are on the float
        private static readonly Dictionary<string, double[]> Weight = new Dictionary<string, double[]>();   // ship -> { state, since }

        /// <summary>
        /// Whether the ship has settled weight underfoot. It has to hold for a minute to count, and be gone
        /// for ten to stop counting, so a burn or a puff of RCS does not send everyone to the lockers.
        /// </summary>
        private static bool UnderGravity(Ship ship)
        {
            if (ship == null || ship.strRegID == null) return false;
            bool now = ship.Gravity >= ShoeGrav;
            double t = StarSystem.fEpoch;
            double[] w;
            if (!Weight.TryGetValue(ship.strRegID, out w) || t < w[2]) { w = new[] { now ? 1.0 : 0.0, now ? 1.0 : 0.0, t }; Weight[ship.strRegID] = w; }
            if ((w[1] > 0.5) != now) { w[1] = now ? 1.0 : 0.0; w[2] = t; }             // w[1]: last reading, w[2]: since when
            if ((w[0] > 0.5) != now && t - w[2] >= (now ? 60.0 : 600.0)) w[0] = now ? 1.0 : 0.0;
            return w[0] > 0.5;
        }

        /// <summary>Shoes are for weight and for clothes: on the float nobody bothers, and a suit has its own boots.</summary>
        private static bool ShoesWanted(CondOwner co, bool suited)
        {
            return !suited && UnderGravity(co.ship);
        }

        /// <summary>Off duty, now and then a change of top from among their own, if one is kept in the locker they are at.</summary>
        private static bool Variety(CondOwner co, CondOwner at)
        {
            string day = ((long)Math.Floor(StarSystem.fEpoch / 86400.0)).ToString();
            if (Note(co, "changed") == day) return false;
            List<CondOwner> options = new List<CondOwner>();
            foreach (CondOwner store in Stores(co))
            {
                if (at != null && store != at) continue;
                foreach (CondOwner item in Inside(store))
                {
                    string slot = SlotFor(item);
                    if (item == null || slot == null || !slot.StartsWith("shirt_", StringComparison.Ordinal) || IsSuit(item) || OwnerOf(item) != co.strID) continue;
                    options.Add(item);
                }
            }
            if (options.Count == 0) return false;
            Note(co, "changed", day);
            if (Dice.NextDouble() > 0.5) return false;
            CondOwner pick = options[Dice.Next(options.Count)];
            CondOwner from = Holder(pick);
            Slot there = co.compSlots.GetSlot(SlotFor(pick));
            if (there != null && there.aCOs != null)
                foreach (CondOwner worn in new List<CondOwner>(there.aCOs)) if (worn != null && !StowInto(co, worn, from)) return false;
            return PutOn(co, pick, at);
        }
    }

    /// <summary>
    /// The EVA suit locker. Made at load from the stock Rack 1x2's own definitions, renamed: its four forms (fitted,
    /// loose, damaged, loose and damaged), their pictures, the install, uninstall, dismantle, repair and upkeep jobs,
    /// the tests those jobs use, and the damage that turns it into its damaged form. So it stands where the rack
    /// stands, costs and weighs about what the rack does, and goes in, comes out, breaks and is mended the same way.
    /// In place of the rack's open shelves it has three bays, each made of small compartments, the way an EVA suit has
    /// its battery and bottle compartments (the game's "pockets"): a hook that takes one EVA suit (two squares by one,
    /// so nothing else, and no suit turned on its side), a one-square shelf for anything solid, and a clip for one O2
    /// bottle. Passive: no power. The game's hauling only fills containers, and the locker itself is not one, so stock
    /// hauling never fills it; a dropped item with no floor free nearby can land on a shelf, as it would in a rack.
    /// </summary>
    internal static class EvaLocker
    {
        internal const string Name = "ItmAsEvaLocker01";
        private const string Theirs = "Rack1x201", Ours = "AsEvaLocker01";
        internal const string Mark = "IsAsEvaLocker";
        private const string TheirMark = "IsRack1x2";
        internal const string HookCo = "PocketAsEvaHook01", ShelfCo = "PocketAsEvaShelf01", ClipCo = "PocketAsEvaClip01";
        private const string HookFit = "TIsAsFitEvaHook", PocketsLoot = "ItmPocketsAsEvaLocker01";
        internal static readonly string[] Hooks = { "pocket_asEvaHook1", "pocket_asEvaHook2", "pocket_asEvaHook3" };
        internal static readonly string[] Shelves = { "pocket_asEvaShelf1", "pocket_asEvaShelf2", "pocket_asEvaShelf3" };
        internal static readonly string[] Clips = { "pocket_asEvaClip1", "pocket_asEvaClip2", "pocket_asEvaClip3" };
        private static readonly string[] Forms = Refit.Forms;
        private const double Price = 945.0, DamagedPrice = 210.0, Mass = 15.0;
        private const string Desc = "Rakow's \"Replete\"-series suit locker: an upright alloy frame with three bays, each a padded hook that holds one EVA suit ready to step into, a small shelf, and a clip for a spare O2 bottle. A suit off its hook goes on in a fraction of the time it takes to unfold one off a shelf.";
        private const float BayX = 44f, Row = 20f;      // layout units: 16 a square, 4 between compartments, 12 between bays
        private static readonly Refit Kit = new Refit(Name, Theirs, Ours, TheirMark, Mark, "IsRack", "the Rack 1x2", "rack");
        private static readonly Dictionary<string, string> StandIn = Kit.StandIn;   // our picture -> the rack's, until ours is drawn
        private static JsonCondOwner made;
        internal static int Sold, Jobs;

        private static T Copy<T>(T of) where T : class { return Refit.Copy(of); }
        private static readonly FieldInfo JobActions = Refit.JobActions;

        /// <summary>Fitted, working or damaged: the forms that hold things where they stand.</summary>
        internal static bool IsInstalledDef(string name) { return name == Name || name == Name + "Dmg"; }
        internal static bool IsAnyDef(string name) { return name != null && name.StartsWith(Name, StringComparison.Ordinal); }
        /// <summary>A working EVA locker, fitted: the one the outfit rules use.</summary>
        internal static bool Is(CondOwner co) { return co != null && co.strCODef == Name; }

        private static string Mine(string name) { return Kit.Mine(name); }
        private static string[] Mine(string[] names) { return Kit.Mine(names); }
        private static string Head(string line) { return Refit.Head(line); }
        private static string Pic(string stock) { return Kit.Pic(stock); }

        // ---- the compartments ----
        private static CondOwner Pocket(CondOwner locker, string slot)
        {
            if (locker == null || locker.compSlots == null) return null;
            Slot s = locker.compSlots.GetSlot(slot);
            if (s == null || s.aCOs == null) return null;
            foreach (CondOwner p in s.aCOs) if (p != null && p.objContainer != null) return p;
            return null;
        }

        /// <summary>Which bay (0 to 2) a compartment is, if it is one of this kind in a working locker; else -1.</summary>
        private static int BayOf(CondOwner pocket, string[] kind)
        {
            if (pocket == null || pocket.slotNow == null || !Is(pocket.objCOParent)) return -1;
            return Array.IndexOf(kind, pocket.slotNow.strName);
        }
        internal static int HookBay(CondOwner item) { return item == null ? -1 : BayOf(item.objCOParent, Hooks); }
        internal static int ShelfBay(CondOwner item) { return item == null ? -1 : BayOf(item.objCOParent, Shelves); }

        /// <summary>On a hook, or riding on something that is (a helmet clipped to a hanging suit).</summary>
        internal static bool OnHook(CondOwner item)
        {
            for (CondOwner p = item != null ? item.objCOParent : null; p != null; p = p.objCOParent)
                if (BayOf(p, Hooks) >= 0) return true;
            return false;
        }

        /// <summary>The working locker a compartment belongs to, or null.</summary>
        internal static CondOwner LockerOf(CondOwner pocket) { return pocket != null && pocket.slotNow != null && Is(pocket.objCOParent) ? pocket.objCOParent : null; }

        /// <summary>Everything in a locker: its compartments, what is in them, and what rides on that. Never null.</summary>
        internal static List<CondOwner> Inside(CondOwner locker)
        {
            List<CondOwner> all = locker != null ? locker.GetCOs(true, null) : null;
            return all ?? new List<CondOwner>();
        }

        /// <summary>The shelf of this bay has room for the thing.</summary>
        internal static bool ShelfFree(CondOwner locker, int bay, CondOwner item)
        {
            if (bay < 0 || bay >= Shelves.Length || item == null) return false;
            CondOwner shelf = Pocket(locker, Shelves[bay]);
            PairXY xy;
            return shelf != null && shelf.objContainer.AllowedCO(item) && shelf.objContainer.CanAddSimple(item, out xy);
        }

        /// <summary>
        /// The compartments the outfit rules would put a thing in, in order: an EVA suit on a hook (the bay asked for,
        /// then the one it last hung on, then the rest); a pressure suit only on the shelf of the bay asked for, where
        /// its wearer is changing into that bay's EVA suit; a helmet on a shelf; an O2 bottle on a clip. Nothing else is
        /// put here by the rules: clothes and shoes go to racks and lockers as before.
        /// </summary>
        internal static List<CondOwner> Boxes(CondOwner locker, CondOwner item, int bay, int lastBay)
        {
            List<CondOwner> boxes = new List<CondOwner>();
            if (!Is(locker) || item == null) return boxes;
            string[] kind = null;
            if (item.HasCond("IsEVASuit")) kind = Hooks;
            else if (item.HasCond("IsPSSuit"))
            {
                if (bay >= 0 && bay < Shelves.Length) Add(boxes, Pocket(locker, Shelves[bay]));
                return boxes;
            }
            else if (item.HasCond("IsEVAHelmet") || item.HasCond("IsPSHelmet")) kind = Shelves;
            else if (item.HasCond("IsVesselO2") && item.HasCond("IsHandheld")) kind = Clips;
            if (kind == null) return boxes;
            if (bay >= 0 && bay < kind.Length) Add(boxes, Pocket(locker, kind[bay]));
            if (lastBay >= 0 && lastBay < kind.Length) Add(boxes, Pocket(locker, kind[lastBay]));
            foreach (string s in kind) Add(boxes, Pocket(locker, s));
            return boxes;
        }
        private static void Add(List<CondOwner> list, CondOwner p) { if (p != null && !list.Contains(p)) list.Add(p); }

        /// <summary>The O2 bottles on its clips, with the clip each is on.</summary>
        internal static List<KeyValuePair<CondOwner, CondOwner>> ClipBottles(CondOwner locker)
        {
            List<KeyValuePair<CondOwner, CondOwner>> found = new List<KeyValuePair<CondOwner, CondOwner>>();
            foreach (string s in Clips)
            {
                CondOwner clip = Pocket(locker, s);
                if (clip == null) continue;
                List<CondOwner> held = clip.objContainer.GetCOs(true, null);
                if (held != null) foreach (CondOwner b in held) if (b != null && b.objCOParent == clip && b.HasCond("IsVesselO2")) found.Add(new KeyValuePair<CondOwner, CondOwner>(b, clip));
            }
            return found;
        }

        // ---- the definitions ----
        /// <summary>Makes it all once the game has read its data: before it turns jobs into actions, and before any save is read. Data only: the loading thread.</summary>
        internal static void Define()
        {
            try
            {
                if (DataHandler.dictCOs == null || DataHandler.dictItemDefs == null || DataHandler.dictInstallables == null || DataHandler.dictCTs == null
                    || DataHandler.dictLoot == null || DataHandler.dictInteractions == null || DataHandler.dictSlots == null || DataHandler.dictConds == null
                    || DataHandler.dictSlotEffects == null) return;
                JsonCondOwner have;
                if (made != null && DataHandler.dictCOs.TryGetValue(Name, out have) && ReferenceEquals(have, made)) return;
                string why = Make(Plugin.EvaLockers.Value);
                if (why != null) { Plugin.Log.LogWarning("The EVA suit locker is unavailable: " + why); return; }
                made = DataHandler.dictCOs[Name];
                foreach (JsonInteraction ia in Kit.Switches) Words.Parse(ia, ia.strDesc);
                Plugin.Log.LogInfo("EVA suit locker: " + Name + " made from the Rack 1x2, with " + Jobs + " jobs; "
                    + (Plugin.EvaLockers.Value ? "sold by " + Sold + " traders that sell racks." : "not sold (EvaLockersSold is off)."));
            }
            catch (Exception e) { Plugin.Once("Making the EVA suit locker failed", e); }
        }

        /// <summary>
        /// Makes the locker in the game's data (DataHandler's dictionaries), from the Rack 1x2's; with sell, puts it on the
        /// stock lists of the traders that sell racks. Null when done; otherwise why nothing was changed.
        /// </summary>
        internal static string Make(bool sell)
        {
            Dictionary<string, JsonCondOwner> cos = DataHandler.dictCOs;
            Dictionary<string, JsonItemDef> items = DataHandler.dictItemDefs;
            Dictionary<string, JsonInstallable> jobs = DataHandler.dictInstallables;
            Dictionary<string, CondTrigger> cts = DataHandler.dictCTs;
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            Dictionary<string, JsonInteraction> ias = DataHandler.dictInteractions;
            if (cos.ContainsKey(Name)) return Name + " is already in the game's data (another mod?)";

            // What it is made from: the rack's four forms and their pictures, the suit's bottle compartment, the clip point's slot.
            string why = Kit.ReadForms();
            if (why != null) return why;
            JsonCondOwner pocketLike;
            if (!cos.TryGetValue("PocketEVAO201", out pocketLike) || pocketLike == null) return "the EVA suit's bottle compartment (PocketEVAO201) is not in the game's data";
            JsonSlot slotLike;
            if (!DataHandler.dictSlots.TryGetValue("pocket_clip01", out slotLike) || slotLike == null) return "the slot pocket_clip01 is not in the game's data";
            JsonCond markLike = Kit.MarkLike();
            if (markLike == null) return "the condition " + TheirMark + " is not in the game's data";
            foreach (string t in new[] { "TIsFitContainerSolid", "TIsFitContainerEVABottle" })
                if (!cts.ContainsKey(t)) return "the container test " + t + " is not in the game's data";
            if (!DataHandler.dictSlotEffects.ContainsKey("Blank")) return "the slot effect Blank is not in the game's data";

            // The jobs: the rack's, retargeted, and the tests they use.
            List<JsonInstallable> newJobs = new List<JsonInstallable>();
            Dictionary<string, CondTrigger> newCts = new Dictionary<string, CondTrigger>(StringComparer.Ordinal);
            why = Kit.CopyJobs(newJobs, newCts);
            if (why != null) return why;

            // The compartments: the slots they sit in, the test for the hook, and the three kinds.
            Dictionary<string, JsonSlot> newSlots = new Dictionary<string, JsonSlot>(StringComparer.Ordinal);
            string[][] kinds = { Hooks, Shelves, Clips };
            string[] slotNames = { "EVA Suit Hook", "Locker Shelf", "O2 Bottle Clip" };
            // Clips, then hooks, then shelves: anything the game adds to the locker without saying where (dropped beside
            // it with no floor free, or moved across when it is installed or taken out) is offered to its compartments
            // in the order of their depth, so a bottle finds a clip and a suit a hook before anything tries a shelf.
            int[] depths = { slotLike.nDepth - 1, slotLike.nDepth, slotLike.nDepth - 2 };
            for (int k = 0; k < kinds.Length; k++)
                foreach (string s in kinds[k])
                {
                    if (DataHandler.dictSlots.ContainsKey(s)) return "the slot " + s + " is already in the game's data";
                    newSlots[s] = new JsonSlot
                    {
                        strName = s, strNameFriendly = slotNames[k], strHitboxImage = slotLike.strHitboxImage, strIconImage = slotLike.strIconImage,
                        nItems = 1, nDepth = depths[k], fAlignX = 0f, fAlignY = 0f, bAlignSlot = false, bHoldSlot = false, bCarried = slotLike.bCarried, bAllowStacks = false, bHide = false,
                    };
                }
            CondTrigger hookFit = new CondTrigger(HookFit, new[] { "IsEVASuit" }, new[] { "IsInstalled" }, null, null);
            string[][] pockets =
            {
                new[] { HookCo, "EVA Suit Hook", "Hook", "A padded yoke and strap in an EVA suit locker. It takes one EVA suit, hung the right way up and ready to step into.", HookFit, "2", "1" },
                new[] { ShelfCo, "Locker Shelf", "Shelf", "A small shelf in an EVA suit locker: room for a helmet, a folded pressure suit, or anything else that fits.", "TIsFitContainerSolid", "1", "1" },
                new[] { ClipCo, "O2 Bottle Clip", "Clip", "A sprung clip in an EVA suit locker that holds one spare O2 bottle.", "TIsFitContainerEVABottle", "1", "1" },
            };
            Dictionary<string, JsonCondOwner> newCos = new Dictionary<string, JsonCondOwner>(StringComparer.Ordinal);
            for (int k = 0; k < pockets.Length; k++)
            {
                string[] p = pockets[k];
                if (cos.ContainsKey(p[0])) return p[0] + " is already in the game's data";
                JsonCondOwner pocket = Copy(pocketLike);
                if (JobActions != null) JobActions.SetValue(pocket, null);
                pocket.strName = p[0]; pocket.strCODef = null;
                pocket.strNameFriendly = p[1]; pocket.strNameShort = p[2]; pocket.strDesc = p[3];
                pocket.strContainerCT = p[4];
                pocket.nContainerWidth = int.Parse(p[5]); pocket.nContainerHeight = int.Parse(p[6]);
                pocket.strLoot = null;
                pocket.strAudioEmitter = null;
                pocket.aInteractions = new string[0];
                pocket.aStartingConds = new[] { "IsContainer=1.0x1", "IsSystem=1.0x1" };
                List<string> fx = new List<string>();
                foreach (string s in kinds[k]) { fx.Add(s); fx.Add("Blank"); }
                pocket.mapSlotEffects = fx.ToArray();
                newCos[pocket.strName] = pocket;
            }
            List<string> pocketLoot = new List<string>();
            foreach (string[] p in pockets) for (int i = 0; i < Hooks.Length; i++) pocketLoot.Add(p[0] + "=1.0x1");
            List<string> slotsWeHave = new List<string>(Clips);
            slotsWeHave.AddRange(Hooks);
            slotsWeHave.AddRange(Shelves);
            Dictionary<string, Vector3> layout = new Dictionary<string, Vector3>(StringComparer.Ordinal);
            for (int b = 0; b < Hooks.Length; b++)
            {
                layout[Hooks[b]] = new Vector3(b * BayX, 0f, 0f);             // the hook across the top of the bay
                layout[Shelves[b]] = new Vector3(b * BayX, -Row, 0f);          // under it, the shelf on the left
                layout[Clips[b]] = new Vector3(b * BayX + Row, -Row, 0f);      // and the bottle clip on the right
            }

            // The locker in its four forms, and its pictures.
            Dictionary<string, JsonItemDef> newItems = new Dictionary<string, JsonItemDef>(StringComparer.Ordinal);
            StandIn.Clear();
            foreach (string f in Forms)
            {
                JsonCondOwner stock = Kit.Like[f];
                JsonCondOwner mine = Copy(stock);
                if (JobActions != null) JobActions.SetValue(mine, null);
                mine.strName = Mine(stock.strName);
                mine.strCODef = null;
                mine.strItemDef = mine.strName;
                mine.strNameFriendly = (stock.strNameFriendly ?? "Rack 1x2").Replace("Rack 1x2", "EVA Suit Locker");
                mine.strNameShort = "EVA Locker";
                mine.strDesc = Desc;
                bool damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                List<string> conds = new List<string>();
                foreach (string c in stock.aStartingConds ?? new string[0])
                {
                    string head = Head(c);
                    if (head == "IsContainer" || head == "IsRack") continue;         // no inside of its own, and not a rack (a room of racks is a cargo hold)
                    if (head == TheirMark) conds.Add(Mark + "=1.0x1");
                    else if (head == "StatBasePrice") conds.Add("StatBasePrice=1.0x" + (damaged ? DamagedPrice : Price).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                    else if (head == "StatMass") conds.Add("StatMass=1.0x" + Mass.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
                    else conds.Add(c);
                }
                mine.aStartingConds = conds.ToArray();
                mine.strContainerCT = null;
                mine.nContainerHeight = 0;
                mine.nContainerWidth = 0;
                mine.aSlotsWeHave = slotsWeHave.ToArray();
                mine.dictSlotsLayout = new Dictionary<string, Vector3>(layout);
                mine.strLoot = PocketsLoot;
                mine.aInteractions = (string[])(stock.aInteractions ?? new string[0]).Clone();
                mine.aUpdateCommands = Mine(stock.aUpdateCommands);
                mine.mapPoints = stock.mapPoints != null ? (string[])stock.mapPoints.Clone() : null;
                mine.mapSlotEffects = stock.mapSlotEffects != null ? (string[])stock.mapSlotEffects.Clone() : null;
                mine.strPortraitImg = Pic(stock.strPortraitImg);
                newCos[mine.strName] = mine;
                newItems[mine.strName] = Kit.CopyItem(f, mine.strName);
            }

            // Its damage, as the rack's: the loot its "Destructable" names, the switch that loot runs, and what that leaves.
            Dictionary<string, Loot> newLoot = new Dictionary<string, Loot>(StringComparer.Ordinal);
            Dictionary<string, JsonInteraction> newIas = new Dictionary<string, JsonInteraction>(StringComparer.Ordinal);
            why = Kit.CopyDamage(newCos.Values, newLoot, newIas);
            if (why != null) return why;
            if (loot.ContainsKey(PocketsLoot)) return "the loot " + PocketsLoot + " is already in the game's data";
            newLoot[PocketsLoot] = new Loot { strName = PocketsLoot, strType = "item", aCOs = pocketLoot.ToArray(), aLoots = new string[0] };
            foreach (Loot l in newLoot.Values)
                foreach (string line in l.aCOs)
                {
                    string head = Head(line);
                    if (l.strType == "item" && head != null && !cos.ContainsKey(head) && !newCos.ContainsKey(head)) return "the loot " + l.strName + " would give " + head + ", which does not exist";
                }

            // The mark it is known by.
            JsonCond mark = Copy(markLike);
            mark.strName = Mark;
            mark.strNameFriendly = "EVA Suit Locker";
            mark.strDesc = "[us] [is] an EVA suit locker.";

            // All there: put it in.
            DataHandler.dictConds[Mark] = mark;
            foreach (KeyValuePair<string, JsonSlot> s in newSlots) DataHandler.dictSlots[s.Key] = s.Value;
            cts[HookFit] = hookFit;
            foreach (KeyValuePair<string, CondTrigger> t in newCts) cts[t.Key] = t.Value;
            foreach (KeyValuePair<string, JsonItemDef> i in newItems) items[i.Key] = i.Value;
            foreach (KeyValuePair<string, JsonCondOwner> c in newCos) cos[c.Key] = c.Value;
            Kit.Switches.Clear();
            foreach (KeyValuePair<string, JsonInteraction> i in newIas) { ias[i.Key] = i.Value; Kit.Switches.Add(i.Value); }
            foreach (KeyValuePair<string, Loot> l in newLoot) loot[l.Key] = l.Value;
            foreach (JsonInstallable job in newJobs) jobs[job.strName] = job;
            Jobs = newJobs.Count;

            // Sold wherever the Rack 1x2 is: a trader's stock list that names it, or a random rack it can be.
            Sold = sell ? Kit.Sell() : 0;
            return null;
        }

        /// <summary>One of the locker's pictures, the first time the game asks for it (on the main thread): see Refit.Picture.</summary>
        internal static void Picture(string asked, bool norm) { Kit.Picture(asked, norm); }
    }

    /// <summary>
    /// A new fitting made at load from a stock one's own definitions, renamed: its four forms (fitted, loose, damaged,
    /// loose and damaged) and their pictures, the install, uninstall, dismantle, repair and upkeep jobs, the tests those
    /// jobs use, and the damage that turns it into its damaged form, with the stock pictures standing in for any of ours
    /// not drawn. What makes it its own (its inside, its name, price and mass) is up to the fitting. The EVA suit locker
    /// is made this way from the Rack 1x2, the tool rack from the Bulkhead Bin 3x.
    /// </summary>
    internal sealed class Refit
    {
        internal static readonly string[] Forms = { "", "Loose", "Dmg", "DmgLoose" };
        /// <summary>Ours ("ItmAsEvaLocker01"); the part of every stock name swapped for ours ("Rack1x201" to "AsEvaLocker01").</summary>
        internal readonly string Name, Theirs, Ours;
        /// <summary>The stock form mark, ours in its place, and a stock condition to copy ours from if theirs is missing.</summary>
        internal readonly string TheirMark, Mark, MarkFallback;
        /// <summary>For messages: "the Rack 1x2", "rack".</summary>
        private readonly string called, kind;
        internal readonly Dictionary<string, string> StandIn = new Dictionary<string, string>(StringComparer.Ordinal);   // our picture -> the stock one, until ours is drawn
        internal readonly Dictionary<string, JsonCondOwner> Like = new Dictionary<string, JsonCondOwner>();      // the stock forms, by form
        internal readonly Dictionary<string, JsonItemDef> LikeItem = new Dictionary<string, JsonItemDef>();     // and their pictures
        internal readonly List<JsonInteraction> Switches = new List<JsonInteraction>();   // the damage switches made, for their log lines

        // Plain reflection, not Harmony's, so the checks in tools/ablespacer-tests.sh run without BepInEx's loader.
        private static readonly MethodInfo Clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
        internal static T Copy<T>(T of) where T : class { return (T)Clone.Invoke(of, null); }
        internal static readonly FieldInfo JobActions = typeof(JsonCondOwner).GetField("mapJobActions", BindingFlags.Instance | BindingFlags.NonPublic);

        internal Refit(string name, string theirs, string ours, string theirMark, string mark, string markFallback, string called, string kind)
        {
            Name = name; Theirs = theirs; Ours = ours; TheirMark = theirMark; Mark = mark; MarkFallback = markFallback; this.called = called; this.kind = kind;
        }

        internal string Mine(string name) { return name == null ? null : name.Replace(Theirs, Ours); }
        internal string[] Mine(string[] names)
        {
            if (names == null) return null;
            string[] mine = new string[names.Length];
            for (int i = 0; i < names.Length; i++) mine[i] = Mine(names[i]);
            return mine;
        }
        private string[] Marked(string[] conds)
        {
            if (conds == null) return null;
            string[] mine = new string[conds.Length];
            for (int i = 0; i < conds.Length; i++) mine[i] = conds[i] == TheirMark ? Mark : conds[i];
            return mine;
        }
        internal static string Head(string line) { if (line == null) return null; int eq = line.IndexOf('='); return eq >= 0 ? line.Substring(0, eq) : line; }

        /// <summary>The name a picture of ours goes by: "containers/ItmRack1x201Dmg02Loose" to "ItmAsEvaLocker01DmgLoose".</summary>
        internal string Pic(string stock)
        {
            string theirs = "Itm" + Theirs;
            if (string.IsNullOrEmpty(stock) || stock.IndexOf(theirs, StringComparison.Ordinal) < 0) return stock;
            string mine = stock.Substring(stock.LastIndexOf('/') + 1).Replace(theirs, Name).Replace("Dmg02", "Dmg");
            StandIn[mine + ".png"] = stock + ".png";
            return mine;
        }

        /// <summary>The stock forms and their picture definitions, into Like and LikeItem. Null when all are there; otherwise why not.</summary>
        internal string ReadForms()
        {
            Like.Clear(); LikeItem.Clear();
            foreach (string f in Forms)
            {
                JsonCondOwner c; JsonItemDef i;
                if (!DataHandler.dictCOs.TryGetValue("Itm" + Theirs + f, out c) || c == null) return called + "'s form Itm" + Theirs + f + " is not in the game's data";
                if (c.strItemDef == null || !DataHandler.dictItemDefs.TryGetValue(c.strItemDef, out i) || i == null) return c.strName + " has no picture in the game's data";
                Like[f] = c; LikeItem[f] = i;
            }
            return null;
        }

        /// <summary>The condition ours is copied from: the stock mark, or the fallback. Null if neither is in the game's data.</summary>
        internal JsonCond MarkLike()
        {
            JsonCond like;
            if (DataHandler.dictConds.TryGetValue(TheirMark, out like) && like != null) return like;
            if (DataHandler.dictConds.TryGetValue(MarkFallback, out like) && like != null) return like;
            return null;
        }

        /// <summary>A copy of one stock form's picture definition under our name: the same footprint and place rules, our pictures.</summary>
        internal JsonItemDef CopyItem(string form, string name)
        {
            JsonItemDef stock = LikeItem[form];
            JsonItemDef item = Copy(stock);
            item.strName = name;
            item.strImg = Pic(stock.strImg);
            item.strImgNorm = Pic(stock.strImgNorm);
            item.strImgDamaged = Pic(stock.strImgDamaged);
            item.aSocketAdds = (string[])(stock.aSocketAdds ?? new string[0]).Clone();
            item.aSocketReqs = (string[])(stock.aSocketReqs ?? new string[0]).Clone();
            item.aSocketForbids = (string[])(stock.aSocketForbids ?? new string[0]).Clone();
            return item;
        }

        /// <summary>
        /// Every stock job on the stock forms, retargeted to ours, and the tests they use: a test with the stock name in
        /// it becomes a copy under ours that asks for our mark in place of theirs. Null when done; otherwise why not.
        /// ReadForms first.
        /// </summary>
        internal string CopyJobs(List<JsonInstallable> newJobs, Dictionary<string, CondTrigger> newCts)
        {
            Dictionary<string, JsonInstallable> jobs = DataHandler.dictInstallables;
            Dictionary<string, CondTrigger> cts = DataHandler.dictCTs;
            HashSet<string> theirForms = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonCondOwner c in Like.Values) theirForms.Add(c.strName);
            foreach (JsonInstallable ji in jobs.Values)
            {
                if (ji == null || ji.strName == null || ji.strActionCO == null || !theirForms.Contains(ji.strActionCO)) continue;
                JsonInstallable job = ji.Clone();
                job.strName = Mine(ji.strName);
                if (job.strName == ji.strName) job.strName = Ours + ji.strName;
                if (jobs.ContainsKey(job.strName)) return "the job " + job.strName + " is already in the game's data";
                job.strActionCO = Mine(ji.strActionCO);
                job.strStartInstall = Mine(ji.strStartInstall);
                job.CTUs = Mine(ji.CTUs);
                job.CTAllowUs = Mine(ji.CTAllowUs);
                job.CTThem = Mine(ji.CTThem);
                job.aInputs = Mine(ji.aInputs);
                job.aLootCOs = Mine(ji.aLootCOs);
                job.strLootOut = Mine(ji.strLootOut);
                job.strFinishInteraction = Mine(ji.strFinishInteraction);
                job.strInteractionName = null;
                List<string> tests = new List<string> { job.CTUs, job.CTAllowUs, job.CTThem };
                if (job.aInputs != null) foreach (string input in job.aInputs) tests.Add(Head(input));
                foreach (string t in tests)
                {
                    if (t == null) continue;
                    if (t.IndexOf(Ours, StringComparison.Ordinal) < 0) { if (!cts.ContainsKey(t)) return job.strName + " tests " + t + ", which is not in the game's data"; continue; }
                    if (newCts.ContainsKey(t)) continue;
                    if (cts.ContainsKey(t)) return "the test " + t + " is already in the game's data";
                    CondTrigger stock;
                    string theirs = t.Replace(Ours, Theirs);
                    if (!cts.TryGetValue(theirs, out stock) || stock == null) return job.strName + " would test " + theirs + ", which is not in the game's data";
                    CondTrigger mine = stock.Clone();
                    mine.strName = t;
                    mine.aReqs = Marked(stock.aReqs);
                    mine.aForbids = Marked(stock.aForbids);
                    newCts[t] = mine;
                }
                if (job.aLootCOs != null)
                    foreach (string n in job.aLootCOs)
                        if (n != null && n.IndexOf(Ours, StringComparison.Ordinal) < 0 && !DataHandler.dictCOs.ContainsKey(n)) return job.strName + " would give " + n + ", which is not in the game's data";
                if (job.strLootOut != null && job.strLootOut.IndexOf(Ours, StringComparison.Ordinal) < 0 && !DataHandler.dictLoot.ContainsKey(job.strLootOut))
                    return job.strName + " would give " + job.strLootOut + ", which is not in the game's data";
                newJobs.Add(job);
            }
            if (newJobs.Count == 0) return called + " has no jobs in the game's data to copy";
            return null;
        }

        /// <summary>
        /// Our forms' damage, as the stock one's: the loot each "Destructable" names, the switch that loot runs, and what
        /// that leaves; and a self-reference loot list for each form (for trade and the console's spawn). Null when done.
        /// </summary>
        internal string CopyDamage(IEnumerable<JsonCondOwner> ours, Dictionary<string, Loot> newLoot, Dictionary<string, JsonInteraction> newIas)
        {
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            foreach (JsonCondOwner mine in ours)
            {
                if (mine.aUpdateCommands == null) continue;
                foreach (string cmd in mine.aUpdateCommands)
                {
                    string[] parts = cmd != null ? cmd.Split(',') : null;
                    if (parts == null || parts.Length < 3 || parts[0] != "Destructable") continue;
                    string why = CopyLoot(parts[2], loot, DataHandler.dictInteractions, newLoot, newIas, 0);
                    if (why != null) return why;
                }
            }
            foreach (string f in Forms)
            {
                string n = Name + f;
                if (!loot.ContainsKey(n) && !newLoot.ContainsKey(n)) newLoot[n] = new Loot { strName = n, strType = "item", aCOs = new[] { n + "=1.0x1" }, aLoots = new string[0] };
            }
            return null;
        }

        /// <summary>A copy of the stock loot of that name under ours, and of any switch it runs and the loot that leaves. Null when done.</summary>
        private string CopyLoot(string name, Dictionary<string, Loot> loot, Dictionary<string, JsonInteraction> ias, Dictionary<string, Loot> newLoot, Dictionary<string, JsonInteraction> newIas, int depth)
        {
            if (name == null || name.IndexOf(Ours, StringComparison.Ordinal) < 0 || newLoot.ContainsKey(name)) return null;      // the game's own (ACTMechDestroy) or done
            if (depth > 4) return "the " + kind + "'s damage loot goes deeper than expected at " + name;
            if (loot.ContainsKey(name)) return "the loot " + name + " is already in the game's data";
            Loot stock;
            string theirs = name.Replace(Ours, Theirs);
            if (!loot.TryGetValue(theirs, out stock) || stock == null) return "the " + kind + "'s loot " + theirs + " is not in the game's data";
            Loot mine = new Loot { strName = name, strType = stock.strType, aCOs = Mine(stock.aCOs ?? new string[0]), aLoots = Mine(stock.aLoots ?? new string[0]) };
            newLoot[name] = mine;
            foreach (string[] list in new[] { mine.aCOs, mine.aLoots })
                foreach (string line in list)
                {
                    string head = Head(line);
                    if (head == null || head.IndexOf(Ours, StringComparison.Ordinal) < 0) continue;
                    if (stock.strType == "interaction")
                    {
                        if (newIas.ContainsKey(head)) continue;
                        if (ias.ContainsKey(head)) return "the interaction " + head + " is already in the game's data";
                        JsonInteraction ia;
                        if (!ias.TryGetValue(head.Replace(Ours, Theirs), out ia) || ia == null) return "the " + kind + "'s interaction " + head.Replace(Ours, Theirs) + " is not in the game's data";
                        JsonInteraction copy = ia.Clone();
                        copy.strName = head;
                        copy.objLootModeSwitch = Mine(ia.objLootModeSwitch);
                        copy.objLootModeSwitchThem = Mine(ia.objLootModeSwitchThem);
                        newIas[head] = copy;
                        string why = CopyLoot(copy.objLootModeSwitch, loot, ias, newLoot, newIas, depth + 1);
                        if (why == null) why = CopyLoot(copy.objLootModeSwitchThem, loot, ias, newLoot, newIas, depth + 1);
                        if (why != null) return why;
                    }
                    else if (stock.strType != "item")
                    {
                        string why = CopyLoot(head, loot, ias, newLoot, newIas, depth + 1);
                        if (why != null) return why;
                    }
                    // an item loot naming one of our forms: that form is made with the rest
                }
            return null;
        }

        /// <summary>
        /// Puts our loose form, two at a time, on every trader's stock list that can give the stock loose form: one that
        /// names it, or names a random pick it can be (a random rack, a random bin). Returns how many lists.
        /// </summary>
        internal int Sell()
        {
            string theirs = "Itm" + Theirs + "Loose", loose = Name + "Loose";
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            int sold = 0;
            foreach (KeyValuePair<string, Loot> l in loot)
            {
                if (l.Value == null || l.Key == null || !l.Key.EndsWith("Inv", StringComparison.Ordinal)) continue;
                if (!Gives(loot, l.Value, theirs, 0) || Gives(loot, l.Value, loose, 3)) continue;
                List<string> stock = new List<string>(l.Value.aLoots ?? new string[0]) { loose + "=1.0x2" };
                l.Value.aLoots = stock.ToArray();
                sold++;
            }
            return sold;
        }

        /// <summary>The loot list can give that thing: it names it, or one of its picks is a list that can (three deep at most).</summary>
        private static bool Gives(Dictionary<string, Loot> loot, Loot list, string thing, int depth)
        {
            foreach (string[] lines in new[] { list.aLoots, list.aCOs })
                if (lines != null)
                    foreach (string line in lines)
                        foreach (string pick in (line ?? "").Split('|'))
                        {
                            string head = Head(pick);
                            if (head == thing) return true;
                            Loot sub;
                            if (depth < 3 && head != null && loot.TryGetValue(head, out sub) && sub != null && sub != list && sub.strType == "item" && Gives(loot, sub, thing, depth + 1)) return true;
                        }
            return false;
        }

        /// <summary>
        /// One of our pictures, the first time the game asks for it (on the main thread): a PNG of that name in
        /// BepInEx/plugins/AbleSpacer, then one built into the mod, then the stock fitting's own. A normal map of ours
        /// with no file of its own, under a picture that has one, is left flat.
        /// </summary>
        internal void Picture(string asked, bool norm)
        {
            if (asked == null || !asked.StartsWith(Name, StringComparison.Ordinal) || DataHandler.dictImages == null) return;
            Texture2D had;
            if (DataHandler.dictImages.TryGetValue(asked, out had) && had != null) return;
            byte[] data = Art(asked);
            Texture2D tex = null;
            if (data != null)
            {
                tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                tex.LoadImage(data);
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                if (norm) tex = ShaderSetup.NormalPNGtoDXTnm(tex);
                tex.name = asked;
            }
            else
            {
                string stock;
                if (!StandIn.TryGetValue(asked, out stock)) return;
                // The stock normal map stands in only under the stock picture: under new art it would show the stock shapes.
                if (norm && asked.EndsWith("n.png", StringComparison.Ordinal) && Art(asked.Substring(0, asked.Length - 5) + ".png") != null) stock = "blank.png";
                tex = DataHandler.LoadPNG(stock, norm);
            }
            if (tex != null) DataHandler.dictImages[asked] = tex;
        }

        internal static byte[] Art(string asked)
        {
            try
            {
                string file = System.IO.Path.Combine(System.IO.Path.Combine(Paths.PluginPath, "AbleSpacer"), asked);
                if (System.IO.File.Exists(file)) return System.IO.File.ReadAllBytes(file);
            }
            catch (Exception e) { Plugin.Once("Reading a picture from BepInEx/plugins/AbleSpacer failed", e); }
            using (System.IO.Stream s = typeof(Refit).Assembly.GetManifestResourceStream(asked))
            {
                if (s == null) return null;
                byte[] data = new byte[s.Length];
                s.Read(data, 0, data.Length);
                return data;
            }
        }
    }

    /// <summary>
    /// The tool rack: a heavy steel tool cupboard on the bulkhead. Made at load from the stock Bulkhead Bin 3x's own
    /// definitions, as the EVA suit locker is from the Rack 1x2, so it hangs where the bin hangs (three squares of
    /// wall, standing out over the floor) and goes in, comes out, breaks and is mended the same way. Since 0.11.22 it
    /// stands like a rack: the row over the floor is a fixture nobody can stand on or walk through (the racks' own tile
    /// marks), it cannot go over another fixture, a wall light or anything lying there, and the floor in front of it,
    /// where crew stand to use it, must be clear floor. Passive. It holds twelve squares, a Rack 1x4's, and costs and
    /// weighs what that rack does: the wall board, its own grid of four squares by two, flat against the wall where
    /// tools hang (seen edge-on from above, so not drawn), and below it, standing out over the floor, a shelf four
    /// squares by one: one compartment (a "pocket", as the EVA locker's bays are) whose tools are drawn lying on it, at
    /// half the size they lie on the deck (see ToolShelf). Both take tools and nothing else
    /// (TIsAsFitToolRack): anything carrying a condition one of the game's tool tests asks for (Mortorq, screwdriver
    /// heads, boring, soldering, welding, structure and wire cutting, buffing, mining, fire extinguishing), the work
    /// lamp, and a prying tool sold as a tool (the crowbar, not a sword). Never a container in itself, so a toolbox
    /// cannot turn it into general storage. Every form carries IsAsToolRack, so another mod can know it by its data. It
    /// is not a bin (no IsStorageBin: it does not furnish quarters) and not a locker for the outfit rules.
    /// </summary>
    internal static class ToolRack
    {
        internal const string Name = "ItmAsToolRack01";
        internal const string Mark = "IsAsToolRack";
        internal const string Fit = "TIsAsFitToolRack", Tool = "TIsAsTool", Prying = "TIsAsToolPrying";
        private const string Theirs = "StorageBin3x101", Ours = "AsToolRack01", TheirMark = "IsStorageBin3x1";
        /// <summary>The shelf: one compartment three squares by one, in its own slot; the loot that gives it to a new rack.</summary>
        internal const string ShelfSlot = "pocket_asToolShelf", ShelfCo = "PocketAsToolShelf02", PocketsLoot = "ItmPocketsAsToolRack01";
        /// <summary>
        /// 0.11.20's top shelf: three one-square compartments in these slots. Kept in the data, hidden, and taking nothing,
        /// only so a rack saved by 0.11.20 loads with them and their tools (the game drops a saved compartment whose slot
        /// is gone, and what is in it); the tools are then moved to the shelf and the old compartments taken away.
        /// </summary>
        internal static readonly string[] OldShelves = { "pocket_asToolShelf1", "pocket_asToolShelf2", "pocket_asToolShelf3" };
        internal const string OldShelfCo = "PocketAsToolShelf01", OldFit = "TIsAsFitToolShelfOld";
        /// <summary>
        /// What makes something a tool: the conditions the game's tool tests ask for (TIsToolMortorq, TIsToolSoldering,
        /// TIsToolWelding, TIsToolStructureCutter, TIsToolBuffing, TIsToolBoring, TIsToolMining, TIsToolFireExtinguisher,
        /// and the screwdriver, wire cutter and pliers the game names), and the work lamp's. Any of them will do.
        /// </summary>
        internal static readonly string[] ToolConds =
        {
            "IsToolMortorq", "IsToolFlathead", "IsToolPhilips", "IsToolPliers", "IsToolWireCutter", "IsToolStructureCutter", "IsToolSoldering",
            "IsToolWelding", "IsToolBuffing", "IsToolBoring", "IsToolMining", "IsToolDrillMining02", "IsToolFireExtinguisher", "IsWorkLamp01", Lamps.WorkMark,
        };
        /// <summary>The Rack 1x4's price and mass, as it holds as much; damaged in the proportion it had before (290 to 1,080).</summary>
        private const double Price = 1300.0, DamagedPrice = 349.0, Mass = 28.0;
        private const string Desc = "Rakow's \"Vanilla\"-series bulkhead tool rack: a steel board on the wall with a hook for every tool, and a deep shelf below it for the ones in use. It takes tools and nothing else, so the welder is where you left it.";
        private static readonly Refit Kit = new Refit(Name, Theirs, Ours, TheirMark, Mark, "IsStorageBin", "the Bulkhead Bin 3x", "bin");
        private static readonly Dictionary<string, string> StandIn = Kit.StandIn;   // our picture -> the bin's, until ours is drawn
        private static JsonCondOwner made;
        internal static int Sold, Jobs;

        // ---- its shape: everything about it is here ----
        /// <summary>The wall board in squares: four columns of two rows (a Rack 1x4's room with the shelf). Not drawn.</summary>
        internal const int BoardCols = 4, BoardRows = 2;
        /// <summary>The shelf in squares: four across, one deep.</summary>
        internal const int ShelfCols = 4, ShelfRows = 1;
        /// <summary>
        /// Where the shelf lies on the fitted pictures, in their pixels counted from the top left: the pictures are 48 by
        /// 32, the top 16 rows over the wall and the bottom 16 over the floor in front of it. The shelf is the part over
        /// the floor inside the cupboard's edges: x 3 to 44 (inside the sides, x 1-2 and 45-46) and y 16 to 26 (above
        /// the front lip, row 27), 42 by 11. Its four places split the 42 as evenly as whole pixels allow, the odd pixel
        /// to the two outer ones: x 3-13, 14-23, 24-33, 34-44 (11, 10, 10, 11 wide), each 11 deep. PlaceX holds their
        /// left edges and the shelf's right edge (exclusive). Art brief: art/TOOL-RACK-BOARD-BRIEF.md.
        /// </summary>
        internal const int PicW = 48, PicH = 32, ShelfX = 3, ShelfY = 16, ShelfW = 42, PlaceH = 11;
        internal static readonly int[] PlaceX = { 3, 14, 24, 34, 45 };
        /// <summary>A tool on the shelf is drawn at this many of the rack picture's pixels a square: half the game's 16.</summary>
        internal const int DrawnPerSquare = 8, GamePerSquare = 16;

        // ---- where it stands: the fitted forms' tiles, in the game's socket grids (the item's squares with a border of one) ----
        /// <summary>
        /// The marks the front row puts on its tiles, as a rack's do (IsFixture and IsObstruction: nobody stands or walks
        /// there); what that row may not go over: what a rack may not (TILObstruction: a fixture, an obstruction, anything
        /// lying there) and what the bin may not (TILWallObstruction: another bin's front, a wall light), together, in a
        /// list of our own; and the floor in front, where crew stand to use it: clear floor, as along a rack's side.
        /// </summary>
        internal const string FrontAdds = "TILFixtureAdds", FrontForbids = "TILAsToolRackForbids", RackForbids = "TILObstruction", BinForbids = "TILWallObstruction";
        internal const string AccessReqs = "TILFloor", AccessForbids = "TILObstruction";
        /// <summary>How the window lays it out, in the game's layout units (16 a square): the wall board at the top, the shelf under it.</summary>
        private const float ShelfGap = 4f;

        /// <summary>Which part of a rack a container is.</summary>
        internal enum Part { None, Board, Shelf, OldShelf }

        /// <summary>The rack (any form) this container is part of, and which part: its wall board (its own grid), its shelf, or one of 0.11.20's shelf compartments. Null for anything else.</summary>
        internal static CondOwner RackOf(Container c, out Part part)
        {
            part = Part.None;
            CondOwner co = c != null ? c.CO : null;
            if (co == null) return null;
            if (IsAnyDef(co.strCODef)) { part = Part.Board; return co; }
            CondOwner rack = co.objCOParent;
            if (rack == null || co.slotNow == null || !IsAnyDef(rack.strCODef)) return null;
            if (co.slotNow.strName == ShelfSlot) part = Part.Shelf;
            else if (Array.IndexOf(OldShelves, co.slotNow.strName) >= 0) part = Part.OldShelf;
            else return null;
            return rack;
        }

        /// <summary>Any of its four forms, fitted or loose, working or damaged.</summary>
        internal static bool IsAnyDef(string name) { return name != null && name.StartsWith(Name, StringComparison.Ordinal); }
        /// <summary>Fitted, working or damaged: the forms whose shelf is drawn.</summary>
        internal static bool IsInstalledDef(string name) { return name == Name || name == Name + "Dmg"; }

        // ---- the shelf ----
        private static CondOwner Pocket(CondOwner rack, string slot)
        {
            if (rack == null || rack.compSlots == null) return null;
            Slot s = rack.compSlots.GetSlot(slot);
            if (s == null || s.aCOs == null) return null;
            foreach (CondOwner p in s.aCOs) if (p != null && p.objContainer != null) return p;
            return null;
        }

        /// <summary>The rack's shelf compartment, or null (a rack saved before 0.11.21 until it is given one).</summary>
        internal static CondOwner Shelf(CondOwner rack) { return Pocket(rack, ShelfSlot); }

        /// <summary>One of 0.11.20's shelf compartments still on the rack (0 to 2), or null.</summary>
        internal static CondOwner OldShelf(CondOwner rack, int i) { return i >= 0 && i < OldShelves.Length ? Pocket(rack, OldShelves[i]) : null; }

        /// <summary>
        /// A rack from a save made before 0.11.21 has no shelf (0.11.18 and 0.11.19 had none, 0.11.20 three small
        /// compartments): the game makes a thing's compartments only when the thing is new. Gives it one. True if made.
        /// </summary>
        internal static bool EnsureShelf(CondOwner rack)
        {
            if (rack == null || rack.bDestroyed || rack.compSlots == null || !IsAnyDef(rack.strCODef)) return false;
            Slot s = rack.compSlots.GetSlot(ShelfSlot);
            if (s == null || s.aCOs == null) return false;
            foreach (CondOwner p in s.aCOs) if (p != null) return false;
            CondOwner pocket = DataHandler.GetCondOwner(ShelfCo);
            if (pocket == null) return false;
            if (!rack.compSlots.SlotItem(ShelfSlot, pocket)) { pocket.Destroy(); return false; }
            Plugin.Log.LogInfo("Tool rack " + rack.strID + ": made before 0.11.21, given its shelf.");
            return true;
        }

        /// <summary>
        /// A rack saved by 0.11.20 still has that version's three small shelf compartments: their tools go on the shelf
        /// (its first free place), else are put down beside the rack, and the old compartments are taken away. Returns how
        /// many tools were moved.
        /// </summary>
        internal static int MoveOldShelf(CondOwner rack)
        {
            if (rack == null || rack.bDestroyed || rack.compSlots == null) return 0;
            CondOwner shelf = Shelf(rack);
            int moved = 0;
            for (int i = 0; i < OldShelves.Length; i++)
            {
                CondOwner old = OldShelf(rack, i);
                if (old == null) continue;
                foreach (CondOwner t in Held(old))
                {
                    t.RemoveFromCurrentHome();
                    PairXY at;
                    if (shelf != null && shelf.objContainer.AllowedCO(t) && shelf.objContainer.CanAddSimple(t, out at))
                    {
                        shelf.objContainer.AddCOSimple(t, at);
                        Plugin.Log.LogInfo("Tool rack " + rack.strID + ": " + t.strName + " moved from 0.11.20's top shelf to the shelf.");
                    }
                    else
                    {
                        Plugin.Log.LogWarning("Tool rack " + rack.strID + ": " + t.strName + " (" + t.strID + ") from 0.11.20's top shelf has no room on the shelf; put down beside it.");
                        rack.DropCO(t, false, rack.ship);
                    }
                    moved++;
                }
                old.RemoveFromCurrentHome(true);
                old.Destroy();
            }
            if (shelf != null && moved > 0) shelf.objContainer.Redraw();
            return moved;
        }

        // ---- keeping places when it is fitted, taken down or damaged ----
        /// <summary>Where each tool was: its square on the wall board, or on the shelf.</summary>
        internal sealed class Places
        {
            internal readonly Dictionary<string, PairXY> Board = new Dictionary<string, PairXY>(StringComparer.Ordinal);
            internal readonly Dictionary<string, PairXY> Shelf = new Dictionary<string, PairXY>(StringComparer.Ordinal);
        }

        private static List<CondOwner> Held(CondOwner holder)
        {
            List<CondOwner> held = new List<CondOwner>();
            if (holder == null || holder.objContainer == null) return held;
            foreach (CondOwner t in new List<CondOwner>(holder.objContainer.ContainedCOs))
                if (t != null && !t.bDestroyed && t.objCOParent == holder && t.coStackHead == null) held.Add(t);
            return held;
        }

        internal static Places Record(CondOwner rack)
        {
            Places p = new Places();
            foreach (CondOwner t in Held(rack)) p.Board[t.strID] = t.pairInventoryXY;
            foreach (CondOwner t in Held(Shelf(rack))) p.Shelf[t.strID] = t.pairInventoryXY;
            return p.Board.Count + p.Shelf.Count > 0 ? p : null;
        }

        private static CondOwner Find(string id)
        {
            CondOwner co;
            return id != null && DataHandler.mapCOs != null && DataHandler.mapCOs.TryGetValue(id, out co) && co != null && !co.bDestroyed ? co : null;
        }

        /// <summary>The tool is somewhere this rack could have put it: on it (board or any shelf) or on the deck.</summary>
        private static bool OnRackOrDeck(CondOwner rack, CondOwner t)
        {
            CondOwner p = t.objCOParent;
            if (p == null || p == rack) return true;
            Part part;
            return p.objContainer != null && RackOf(p.objContainer, out part) == rack;
        }

        /// <summary>
        /// After the game has moved a rack's tools into its new form (each packed again from the top left, shelf tools on
        /// the board if there is room, and a tool that no longer fits put down beside it), puts each back in its square:
        /// on the board or on the shelf. Only tools of this rack that are on it or on the deck are moved.
        /// </summary>
        internal static int Restore(CondOwner rack, Places p)
        {
            Container board = rack != null ? rack.objContainer : null;
            CondOwner shelfCo = Shelf(rack);
            Container shelf = shelfCo != null ? shelfCo.objContainer : null;
            if (board == null || p == null) return 0;
            List<KeyValuePair<CondOwner, KeyValuePair<Container, PairXY>>> moves = new List<KeyValuePair<CondOwner, KeyValuePair<Container, PairXY>>>();
            foreach (KeyValuePair<string, PairXY> kv in p.Shelf) Want(rack, kv.Key, shelf, shelfCo, kv.Value, moves);
            foreach (KeyValuePair<string, PairXY> kv in p.Board) Want(rack, kv.Key, board, rack, kv.Value, moves);
            if (moves.Count == 0) return 0;
            foreach (var m in moves) m.Key.RemoveFromCurrentHome();       // all off first, so none is in another's place
            foreach (var m in moves)
            {
                CondOwner t = m.Key;
                Container into = m.Value.Key;
                PairXY want = m.Value.Value;
                PairXY wh = Ostranauts.Inventory.GUIInventoryItem.GetWidthHeightForCO(t);
                Ostranauts.Inventory.GridLayout g = into != null ? into.gridLayout : null;
                if (g != null && want.IsValid() && want.x + wh.x <= g.gridMaxX && want.y + wh.y <= g.gridMaxY && g.IsGridRectangleUnoccupied(want.x, want.y, want.x + wh.x, want.y + wh.y, t.strID))
                    into.AddCOSimple(t, want);
                else Home(rack, t);
            }
            board.Redraw();
            if (shelf != null) shelf.Redraw();
            return moves.Count;
        }

        private static void Want(CondOwner rack, string id, Container into, CondOwner holder, PairXY at, List<KeyValuePair<CondOwner, KeyValuePair<Container, PairXY>>> moves)
        {
            CondOwner t = Find(id);
            if (t == null || (holder != null && t.objCOParent == holder && t.pairInventoryXY.x == at.x && t.pairInventoryXY.y == at.y)) return;
            if (OnRackOrDeck(rack, t)) moves.Add(new KeyValuePair<CondOwner, KeyValuePair<Container, PairXY>>(t, new KeyValuePair<Container, PairXY>(into, at)));
        }

        /// <summary>A tool with nowhere it was: the board's first free place, then the shelf, else beside the rack.</summary>
        private static void Home(CondOwner rack, CondOwner t)
        {
            CondOwner left = rack.AddCO(t, false, true, true);
            if (left != null)
            {
                Plugin.Log.LogWarning("Tool rack " + rack.strID + ": no room left for " + left.strName + " (" + left.strID + "); put down beside it.");
                rack.DropCO(left, false, rack.ship);
            }
        }

        /// <summary>
        /// Tools lying outside the board, as in a rack saved by 0.11.19, whose grid was three by three: each goes to the
        /// board's first free place, then the shelf, else beside the rack. Returns how many.
        /// </summary>
        internal static int Strays(CondOwner rack)
        {
            Container board = rack != null ? rack.objContainer : null;
            if (board == null) return 0;
            int moved = 0;
            foreach (CondOwner t in Held(rack))
            {
                PairXY at = t.pairInventoryXY, wh = Ostranauts.Inventory.GUIInventoryItem.GetWidthHeightForCO(t);
                if (at.IsValid() && at.x + wh.x <= board.gridLayout.gridMaxX && at.y + wh.y <= board.gridLayout.gridMaxY) continue;
                t.RemoveFromCurrentHome();
                Home(rack, t);
                moved++;
                Plugin.Log.LogInfo("Tool rack " + rack.strID + ": " + t.strName + " lay outside its board (a rack from 0.11.19, three by three); moved to " + (t.objCOParent == rack ? "the board" : t.objCOParent != null ? "the shelf" : "beside it") + ".");
            }
            if (moved > 0) board.Redraw();
            return moved;
        }

        // ---- the definitions ----
        /// <summary>Makes it all once the game has read its data, as the EVA suit locker is made. Data only: the loading thread.</summary>
        internal static void Define()
        {
            try
            {
                if (DataHandler.dictCOs == null || DataHandler.dictItemDefs == null || DataHandler.dictInstallables == null || DataHandler.dictCTs == null
                    || DataHandler.dictLoot == null || DataHandler.dictInteractions == null || DataHandler.dictConds == null || DataHandler.dictSlots == null
                    || DataHandler.dictSlotEffects == null) return;
                JsonCondOwner have;
                if (made != null && DataHandler.dictCOs.TryGetValue(Name, out have) && ReferenceEquals(have, made)) return;
                string why = Make(Plugin.ToolRacks.Value);
                if (why != null) { Plugin.Log.LogWarning("The tool rack is unavailable: " + why); return; }
                made = DataHandler.dictCOs[Name];
                foreach (JsonInteraction ia in Kit.Switches) Words.Parse(ia, ia.strDesc);
                CondTrigger tool;
                DataHandler.dictCTs.TryGetValue(Tool, out tool);
                Plugin.Log.LogInfo("Tool rack: " + Name + " made from the Bulkhead Bin 3x, with " + Jobs + " jobs, a wall board of " + BoardCols + " by " + BoardRows + " and a shelf of " + ShelfCols + " by " + ShelfRows
                    + ", taking tools only (" + (tool != null ? string.Join(", ", tool.aReqs) : "?") + ", or a crowbar); "
                    + (Plugin.ToolRacks.Value ? "sold by " + Sold + " traders that sell the bin." : "not sold (ToolRacksSold is off)."));
            }
            catch (Exception e) { Plugin.Once("Making the tool rack failed", e); }
        }

        /// <summary>
        /// Makes the tool rack in the game's data (DataHandler's dictionaries), from the Bulkhead Bin 3x's; with sell, puts
        /// it on the stock lists of the traders that sell the bin. Null when done; otherwise why nothing was changed.
        /// </summary>
        internal static string Make(bool sell)
        {
            Dictionary<string, JsonCondOwner> cos = DataHandler.dictCOs;
            Dictionary<string, CondTrigger> cts = DataHandler.dictCTs;
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            if (cos.ContainsKey(Name)) return Name + " is already in the game's data (another mod?)";

            // What it is made from: the bin's four forms and their pictures, its mark, the tests the tool test builds on,
            // and for the shelf the EVA suit's bottle compartment and the clip point's slot (as the EVA locker's bays).
            string why = Kit.ReadForms();
            if (why != null) return why;
            JsonCond markLike = Kit.MarkLike();
            if (markLike == null) return "the condition " + TheirMark + " is not in the game's data";
            foreach (string t in new[] { "TIsFitContainerSolid", "TIsPryingTool" })
                if (!cts.ContainsKey(t)) return "the test " + t + " is not in the game's data";
            foreach (string t in new[] { Fit, Tool, Prying, OldFit })
                if (cts.ContainsKey(t)) return "the test " + t + " is already in the game's data";
            JsonCondOwner pocketLike;
            if (!cos.TryGetValue("PocketEVAO201", out pocketLike) || pocketLike == null) return "the EVA suit's bottle compartment (PocketEVAO201) is not in the game's data";
            JsonSlot slotLike;
            if (!DataHandler.dictSlots.TryGetValue("pocket_clip01", out slotLike) || slotLike == null) return "the slot pocket_clip01 is not in the game's data";
            if (!DataHandler.dictSlotEffects.ContainsKey("Blank")) return "the slot effect Blank is not in the game's data";
            foreach (string s in OldShelves) if (DataHandler.dictSlots.ContainsKey(s)) return "the slot " + s + " is already in the game's data";
            if (DataHandler.dictSlots.ContainsKey(ShelfSlot)) return "the slot " + ShelfSlot + " is already in the game's data";
            foreach (string c in new[] { ShelfCo, OldShelfCo }) if (cos.ContainsKey(c)) return c + " is already in the game's data";
            if (loot.ContainsKey(PocketsLoot)) return "the loot " + PocketsLoot + " is already in the game's data";
            // Where it stands: the racks' and the bin's own tile lists.
            if (loot.ContainsKey(FrontForbids)) return "the tile list " + FrontForbids + " is already in the game's data";
            foreach (string l in new[] { FrontAdds, RackForbids, BinForbids, AccessReqs, AccessForbids, "TILWall" })
            {
                Loot have;
                if (!loot.TryGetValue(l, out have) || have == null || have.strType != "condition" || have.aCOs == null || have.aCOs.Length == 0) return "the tile list " + l + " is not in the game's data";
            }
            // Only the tool conditions this game has: the game cannot describe a test asking for a condition it does not know.
            List<string> tools = new List<string>();
            foreach (string c in ToolConds) if (DataHandler.dictConds.ContainsKey(c)) tools.Add(c);
            if (tools.Count == 0) return "none of the tool conditions (" + string.Join(", ", ToolConds) + ") is in the game's data";

            // The jobs: the bin's, retargeted, and the tests they use.
            List<JsonInstallable> newJobs = new List<JsonInstallable>();
            Dictionary<string, CondTrigger> newCts = new Dictionary<string, CondTrigger>(StringComparer.Ordinal);
            why = Kit.CopyJobs(newJobs, newCts);
            if (why != null) return why;

            // The shelf: its slot, and the compartment that goes in it. And 0.11.20's three, hidden, taking nothing.
            Dictionary<string, JsonSlot> newSlots = new Dictionary<string, JsonSlot>(StringComparer.Ordinal);
            List<string> slotNames = new List<string> { ShelfSlot };
            slotNames.AddRange(OldShelves);
            foreach (string s in slotNames)
            {
                bool old = s != ShelfSlot;
                newSlots[s] = new JsonSlot
                {
                    strName = s, strNameFriendly = old ? "Top Shelf (0.11.20)" : "Shelf", strHitboxImage = slotLike.strHitboxImage, strIconImage = slotLike.strIconImage,
                    nItems = 1, nDepth = slotLike.nDepth, fAlignX = 0f, fAlignY = 0f, bAlignSlot = false, bHoldSlot = false, bCarried = slotLike.bCarried, bAllowStacks = false, bHide = old,
                };
            }
            Dictionary<string, JsonCondOwner> newCos = new Dictionary<string, JsonCondOwner>(StringComparer.Ordinal);
            string[][] pockets =
            {
                new[] { ShelfCo, "Shelf", "A tool rack's shelf, standing out from the wall under its board: room for four tools laid side by side.", Fit, ShelfCols.ToString(), ShelfRows.ToString() },
                new[] { OldShelfCo, "Top Shelf", "A place on the top shelf of a tool rack of an older pattern. Its tools are moved to the rack's shelf.", OldFit, "1", "1" },
            };
            foreach (string[] p in pockets)
            {
                JsonCondOwner pocket = Refit.Copy(pocketLike);
                if (Refit.JobActions != null) Refit.JobActions.SetValue(pocket, null);
                pocket.strName = p[0]; pocket.strCODef = null;
                pocket.strNameFriendly = p[1]; pocket.strNameShort = "Shelf";
                pocket.strDesc = p[2];
                pocket.strContainerCT = p[3];
                pocket.nContainerWidth = int.Parse(p[4]); pocket.nContainerHeight = int.Parse(p[5]);
                pocket.strLoot = null;
                pocket.strAudioEmitter = null;
                pocket.aInteractions = new string[0];
                pocket.aStartingConds = new[] { "IsContainer=1.0x1", "IsSystem=1.0x1" };
                List<string> fx = new List<string>();
                if (p[0] == ShelfCo) { fx.Add(ShelfSlot); fx.Add("Blank"); }
                else foreach (string s in OldShelves) { fx.Add(s); fx.Add("Blank"); }
                pocket.mapSlotEffects = fx.ToArray();
                newCos[p[0]] = pocket;
            }
            Dictionary<string, Vector3> layout = new Dictionary<string, Vector3>(StringComparer.Ordinal);
            layout["self"] = Vector3.zero;                                                       // the wall board at the top
            layout[ShelfSlot] = new Vector3(0f, -(BoardRows * 16f + ShelfGap), 0f);              // the shelf under it, column under column

            // The rack in its four forms, and its pictures.
            Dictionary<string, JsonItemDef> newItems = new Dictionary<string, JsonItemDef>(StringComparer.Ordinal);
            StandIn.Clear();
            foreach (string f in Refit.Forms)
            {
                JsonCondOwner stock = Kit.Like[f];
                JsonCondOwner mine = Refit.Copy(stock);
                if (Refit.JobActions != null) Refit.JobActions.SetValue(mine, null);
                mine.strName = Kit.Mine(stock.strName);
                mine.strCODef = null;
                mine.strItemDef = mine.strName;
                mine.strNameFriendly = (stock.strNameFriendly ?? "Bulkhead Bin 3x").Replace("Bulkhead Bin 3x", "Tool Rack");
                mine.strNameShort = "Tool Rack";
                mine.strDesc = Desc;
                bool damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                List<string> conds = new List<string>();
                foreach (string c in stock.aStartingConds ?? new string[0])
                {
                    string head = Refit.Head(c);
                    if (head == "IsStorageBin") continue;                 // not a bin: it does not count as a cabin's storage
                    if (head == TheirMark) conds.Add(Mark + "=1.0x1");
                    else if (head == "StatBasePrice") conds.Add("StatBasePrice=1.0x" + (damaged ? DamagedPrice : Price).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                    else if (head == "StatMass") conds.Add("StatMass=1.0x" + Mass.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
                    else conds.Add(c);
                }
                mine.aStartingConds = conds.ToArray();
                mine.strContainerCT = Fit;                              // the wall board: its own grid, four by two, for tools only
                mine.nContainerWidth = BoardCols;
                mine.nContainerHeight = BoardRows;
                mine.aSlotsWeHave = slotNames.ToArray();                // and the shelf under it (and 0.11.20's, hidden)
                mine.dictSlotsLayout = new Dictionary<string, Vector3>(layout);
                mine.strLoot = PocketsLoot;
                mine.aInteractions = (string[])(stock.aInteractions ?? new string[0]).Clone();
                mine.aUpdateCommands = Kit.Mine(stock.aUpdateCommands);
                mine.mapPoints = stock.mapPoints != null ? (string[])stock.mapPoints.Clone() : null;
                mine.mapSlotEffects = stock.mapSlotEffects != null ? (string[])stock.mapSlotEffects.Clone() : null;
                mine.strPortraitImg = Kit.Pic(stock.strPortraitImg);
                JsonItemDef item = Kit.CopyItem(f, mine.strName);
                if (f == "" || f == "Dmg")
                {
                    why = Stand(item);
                    if (why != null) return why;
                    mine.mapPoints = UsePoint(mine.mapPoints);
                }
                newCos[mine.strName] = mine;
                newItems[mine.strName] = item;
            }

            // Its damage, as the bin's.
            Dictionary<string, Loot> newLoot = new Dictionary<string, Loot>(StringComparer.Ordinal);
            Dictionary<string, JsonInteraction> newIas = new Dictionary<string, JsonInteraction>(StringComparer.Ordinal);
            why = Kit.CopyDamage(newCos.Values, newLoot, newIas);
            if (why != null) return why;
            newLoot[PocketsLoot] = new Loot { strName = PocketsLoot, strType = "item", aCOs = new[] { ShelfCo + "=1.0x1" }, aLoots = new string[0] };
            newLoot[FrontForbids] = new Loot { strName = FrontForbids, strType = "condition", aCOs = Either(loot[RackForbids], loot[BinForbids]), aLoots = new string[0] };
            foreach (Loot l in newLoot.Values)
                foreach (string line in l.aCOs)
                {
                    string head = Refit.Head(line);
                    if (l.strType == "item" && head != null && !cos.ContainsKey(head) && !newCos.ContainsKey(head)) return "the loot " + l.strName + " would give " + head + ", which does not exist";
                }

            // The mark it is known by.
            JsonCond mark = Refit.Copy(markLike);
            mark.strName = Mark;
            mark.strNameFriendly = "Tool Rack";
            mark.strDesc = "[us] [is] a tool rack.";

            // All there: put it in.
            DataHandler.dictConds[Mark] = mark;
            foreach (KeyValuePair<string, JsonSlot> s in newSlots) DataHandler.dictSlots[s.Key] = s.Value;
            foreach (KeyValuePair<string, CondTrigger> t in newCts) cts[t.Key] = t.Value;
            // What it takes. Each test is read by the next as that one is made, so they go in in this order.
            cts[Prying] = new CondTrigger(Prying, new[] { "IsCategoryTools" }, null, new[] { "TIsPryingTool" }, null);       // a crowbar, not a sword
            CondTrigger tool = new CondTrigger(Tool, tools.ToArray(), null, new[] { Prying }, null);
            tool.bAND = false;                                                                                               // any one of them
            cts[Tool] = tool;
            cts[Fit] = new CondTrigger(Fit, null, new[] { "IsContainer" }, new[] { "TIsFitContainerSolid", Tool }, null);  // as a bin takes it, and a tool, and no toolbox
            cts[OldFit] = new CondTrigger(OldFit, new[] { Mark }, new[] { Mark }, null, null);                             // asks for and forbids the same: nothing
            foreach (KeyValuePair<string, JsonItemDef> i in newItems) DataHandler.dictItemDefs[i.Key] = i.Value;
            foreach (KeyValuePair<string, JsonCondOwner> c in newCos) cos[c.Key] = c.Value;
            Kit.Switches.Clear();
            foreach (KeyValuePair<string, JsonInteraction> i in newIas) { DataHandler.dictInteractions[i.Key] = i.Value; Kit.Switches.Add(i.Value); }
            foreach (KeyValuePair<string, Loot> l in newLoot) loot[l.Key] = l.Value;
            foreach (JsonInstallable job in newJobs) DataHandler.dictInstallables[job.strName] = job;
            Jobs = newJobs.Count;

            // Sold wherever the Bulkhead Bin 3x is: a trader's stock list that names it, or a random bin it can be.
            Sold = sell ? Kit.Sell() : 0;
            return null;
        }

        /// <summary>
        /// A fitted form's tiles, made to stand like a rack (its picture definition, a copy of the bin's: three squares
        /// wide, the wall row over the wall and the front row over the floor). The front row's squares get a rack's
        /// marks (nobody stands or walks there), may not go over what a rack or the bin may not, and the floor in front,
        /// where crew stand to use it, must be clear floor. The wall row still needs a wall. Null when done; otherwise why
        /// not (the bin is not laid out as expected).
        /// </summary>
        internal static string Stand(JsonItemDef item)
        {
            int cols = item.nCols, w = cols + 2;
            string[] adds = item.aSocketAdds, reqs = item.aSocketReqs, forbids = item.aSocketForbids;
            if (cols != 3 || adds == null || reqs == null || forbids == null || adds.Length != cols * 2 || reqs.Length != w * 4 || forbids.Length != w * 4)
                return "the Bulkhead Bin 3x's tiles (" + item.strName + ") are not three squares by two";
            for (int k = 1; k <= cols; k++)
            {
                if (reqs[w + k] != "TILWall" || reqs[2 * w + k] != AccessReqs)
                    return "the Bulkhead Bin 3x (" + item.strName + ") no longer needs a wall behind it and a floor under its front";
                adds[cols + k - 1] = FrontAdds;         // the front row: a fixture, as a rack's squares
                forbids[2 * w + k] = FrontForbids;      // not over a fixture, anything lying there, another bin's front or a wall light
                reqs[3 * w + k] = AccessReqs;           // the floor in front, where crew stand to use it: floor, and clear
                forbids[3 * w + k] = AccessForbids;
            }
            return null;
        }

        /// <summary>The use point, where crew stand: on the floor square in front of the middle of the front row (the bin's own).</summary>
        internal const string Use = "use,0,-24";

        private static string[] UsePoint(string[] points)
        {
            List<string> list = new List<string>();
            foreach (string p in points ?? new string[0]) if (p != null && !p.StartsWith("use,", StringComparison.Ordinal)) list.Add(p);
            list.Insert(0, Use);
            return list.ToArray();
        }

        /// <summary>The conditions of two tile lists together, each once, in order.</summary>
        private static string[] Either(Loot a, Loot b)
        {
            List<string> all = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (Loot l in new[] { a, b })
                foreach (string c in l.aCOs)
                    if (c != null && seen.Add(Refit.Head(c))) all.Add(c);
            return all.ToArray();
        }

        /// <summary>One of the rack's pictures, the first time the game asks for it (on the main thread): see Refit.Picture.</summary>
        internal static void Picture(string asked, bool norm) { Kit.Picture(asked, norm); }
    }

    /// <summary>
    /// The tools on a fitted rack's shelf, drawn on its picture lying where they are on the shelf. The shelf stands out
    /// over the floor in front of the wall, so seen from above it is what shows; the wall board is flat against the
    /// wall, seen edge-on, and its tools are not drawn. Each tool is shown with its own picture (its sprite as it lies
    /// on the deck, the game's own material, so lit and shaded as the game draws it), all of one scale: 8 pixels of the
    /// rack's picture a square, half the game's 16, so a tool's whole sprite is drawn at half its size (16 by 16 as 8 by
    /// 8, 32 by 16 as 16 by 8, a 16 by 32 tool turned flat as 16 by 8), turned as it is turned in the rack's window, and
    /// centred in the place or places it takes. The four places on the shelf are 11, 10, 10 and 11 pixels wide and 11
    /// deep (ToolRack.PlaceX); a tool's own pixels at that scale are half a pixel of the rack's, and it is centred to
    /// that half pixel. No tool is fitted to its place: only one too large for it at that scale (none of the stock
    /// tools; a tool from another mod with an outsize picture) is made smaller, in proportion, to stay within it. The
    /// pictures are children of the rack, a hair in front of it and one step after it in the drawing order, so they move
    /// and turn with it, are hidden with it, and go when it goes (taken down, damaged into a new form, unloaded). Drawn
    /// again only when the shelf's contents change (a tool put on or taken off, including as a game loads, or a tool's
    /// own picture changing, such as a drill with a battery put in): no work each frame. Only over a picture of ours
    /// with an empty shelf: the pictures of 0.11.18 have tools painted on, and drawing over them would put two tools in
    /// a place.
    /// </summary>
    internal static class ToolShelf
    {
        internal const string Holder = "AsToolRackShelf";
        private const string Gone = "AsToolRackShelfGone", QuadPrefix = "AsTool ";
        private const float Lift = 0.01f;       // in front of the rack, in its own units (its depth is not scaled)
        /// <summary>The fitted pictures with tools painted on (0.11.18's cupboard and the tie-down board not chosen), by MD5.</summary>
        internal static readonly string[] Painted =
        {
            "1edb9d614a336501d055132f232d91a4", "336677f706e1cfaf450ca43bde7b77ea",     // res/ItmAsToolRack01.png, ItmAsToolRack01Dmg.png
            "358fd20c2eb1a7bd9e10d6922cd28927", "5dde0fee8b45568880c3731f521db829",     // art/tool-rack/alt-tiedown/
        };
        private static readonly Dictionary<string, bool> EmptyShelves = new Dictionary<string, bool>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>(StringComparer.Ordinal);
        private static readonly Dictionary<Material, Material> Source = new Dictionary<Material, Material>();    // our copy -> the tool's own material
        private static readonly HashSet<string> Told = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<CondOwner, float> Pending = new Dictionary<CondOwner, float>();     // racks to tidy, and since when

        /// <summary>
        /// Where a tool's picture goes on the shelf, in the rack picture's pixels from its top left. col, row: the shelf
        /// square its top left square is on; w, h: the squares it takes as it lies (turned or not); spriteW, spriteH: its
        /// whole picture (not turned); turned: lying across (a quarter turn either way). x, y, drawnW, drawnH: the box it
        /// fills as it lies, at 8 pixels a square (half its picture's size), centred in its places to half a pixel (one
        /// of its own pixels at that scale), made smaller only if it would not fit them. False if it does not lie wholly
        /// on the shelf. Pure: tested outside the game.
        /// </summary>
        internal static bool Place(int col, int row, int w, int h, int spriteW, int spriteH, bool turned, out float x, out float y, out float drawnW, out float drawnH)
        {
            x = y = drawnW = drawnH = 0f;
            if (col < 0 || row < 0 || w < 1 || h < 1 || col + w > ToolRack.ShelfCols || row + h > ToolRack.ShelfRows || spriteW < 1 || spriteH < 1) return false;
            int boxX = ToolRack.PlaceX[col], boxW = ToolRack.PlaceX[col + w] - boxX;
            int boxY = ToolRack.ShelfY + row * ToolRack.PlaceH, boxH = h * ToolRack.PlaceH;
            int fw = turned ? spriteH : spriteW, fh = turned ? spriteW : spriteH;
            double k = (double)ToolRack.DrawnPerSquare / ToolRack.GamePerSquare;
            k = Math.Min(k, Math.Min((double)boxW / fw, (double)boxH / fh));        // an outsize picture, made to fit; never larger
            drawnW = (float)(fw * k);
            drawnH = (float)(fh * k);
            x = boxX + Half((boxW - drawnW) / 2.0);
            y = boxY + Half((boxH - drawnH) / 2.0);
            return true;
        }

        /// <summary>Down to the half pixel (a tool's own pixel at 8 a square).</summary>
        private static float Half(double v) { return (float)(Math.Floor(v * 2.0 + 1e-6) / 2.0); }

        /// <summary>A picture file with tools painted on: one of ours from before the empty shelf. Pure.</summary>
        internal static bool IsPainted(byte[] png)
        {
            if (png == null) return false;
            using (System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create())
            {
                byte[] h = md5.ComputeHash(png);
                System.Text.StringBuilder sb = new System.Text.StringBuilder(32);
                foreach (byte b in h) sb.Append(b.ToString("x2"));
                return Array.IndexOf(Painted, sb.ToString()) >= 0;
            }
        }

        /// <summary>That picture of ours (a fitted form's) is there and has an empty shelf to draw on.</summary>
        private static bool EmptyShelf(string picture)
        {
            bool empty;
            if (EmptyShelves.TryGetValue(picture, out empty)) return empty;
            byte[] png = Refit.Art(picture + ".png");
            empty = png != null && !IsPainted(png);
            EmptyShelves[picture] = empty;
            Plugin.Log.LogInfo("Tool rack: " + picture + ".png " + (png == null ? "is not there (the bin's picture stands in): no tools drawn on it."
                : empty ? "has an empty shelf: the tools on a fitted rack's shelf are drawn on it." : "has tools painted on: the tools on a fitted rack's shelf are drawn once a picture with an empty shelf is installed (art/TOOL-RACK-BOARD-BRIEF.md)."));
            return empty;
        }

        /// <summary>Why a rack's shelf is not drawn, or null if it is.</summary>
        private static string NotDrawn(CondOwner rack, Renderer rend)
        {
            if (!Plugin.ShowToolsOnRack.Value) return "off";
            if (!ToolRack.IsInstalledDef(rack.strCODef)) return "not fitted";
            if (rack.Item == null || rend == null || rend.sharedMaterial == null) return "no picture yet";
            MeshFilter mf = rack.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return "no mesh";
            string pic = rack.Item.ImgOverride;
            if (string.IsNullOrEmpty(pic) || !EmptyShelf(pic)) return "painted";
            Texture tex = rend.sharedMaterial.HasProperty("_MainTex") ? rend.sharedMaterial.GetTexture("_MainTex") : null;
            if (tex == null || tex.width != ToolRack.PicW || tex.height != ToolRack.PicH)
            {
                if (Told.Add("size " + pic)) Plugin.Log.LogWarning("Tool rack: " + pic + ".png is " + (tex != null ? tex.width + " x " + tex.height : "missing") + ", not " + ToolRack.PicW + " x " + ToolRack.PicH + ": no tools drawn on it.");
                return "size";
            }
            return null;
        }

        /// <summary>A container's contents changed: if it is part of a rack, tidy the rack if it needs it, and if it is the shelf, draw it again.</summary>
        internal static void Changed(Container c)
        {
            ToolRack.Part part;
            CondOwner rack = ToolRack.RackOf(c, out part);
            if (rack == null) return;
            if (NeedsTidy(rack)) Tidy(rack);
            if (part == ToolRack.Part.Shelf) Redraw(rack);
        }

        /// <summary>
        /// A rack with no shelf (made before 0.11.21), one still with 0.11.20's three small shelf compartments, or a tool
        /// lying outside its wall board (a 0.11.19 rack's third row).
        /// </summary>
        private static bool NeedsTidy(CondOwner rack)
        {
            if (rack.bDestroyed || rack.compSlots == null) return false;
            if (ToolRack.Shelf(rack) == null) return true;
            for (int i = 0; i < ToolRack.OldShelves.Length; i++) if (ToolRack.OldShelf(rack, i) != null) return true;
            Container board = rack.objContainer;
            if (board == null) return false;
            foreach (CondOwner t in board.ContainedCOs)
            {
                if (t == null || t.coStackHead != null || t.objCOParent != rack) continue;
                PairXY at = t.pairInventoryXY, wh = Ostranauts.Inventory.GUIInventoryItem.GetWidthHeightForCO(t);
                if (!at.IsValid() || at.x + wh.x > board.gridLayout.gridMaxX || at.y + wh.y > board.gridLayout.gridMaxY) return true;
            }
            return false;
        }

        /// <summary>A tool's own picture changed: if it lies on a rack's shelf and is drawn with another, draw the shelf again.</summary>
        internal static void PictureChanged(Item item)
        {
            CondOwner t = item != null ? item.CO : null;
            ToolRack.Part part = ToolRack.Part.None;
            CondOwner rack = t != null && t.objCOParent != null ? ToolRack.RackOf(t.objCOParent.objContainer, out part) : null;
            if (rack == null || part != ToolRack.Part.Shelf || !ToolRack.IsInstalledDef(rack.strCODef) || rack.tf == null) return;
            Transform holder = rack.tf.Find(Holder);
            if (holder == null) { Redraw(rack); return; }
            Transform q = holder.Find(QuadPrefix + t.strID);
            Renderer theirs = item.rend;
            MeshRenderer mr = q != null ? q.GetComponent<MeshRenderer>() : null;
            Material was;
            if (mr != null && theirs != null && mr.sharedMaterial != null && Source.TryGetValue(mr.sharedMaterial, out was) && was == theirs.sharedMaterial) return;
            Redraw(rack);
        }

        /// <summary>The rack was shown or hidden: its tools with it.</summary>
        internal static void Shown(CondOwner rack, bool shown)
        {
            if (rack == null || rack.tf == null || !ToolRack.IsInstalledDef(rack.strCODef)) return;
            Transform holder = rack.tf.Find(Holder);
            if (holder != null && holder.gameObject.activeSelf != shown) holder.gameObject.SetActive(shown);
        }

        /// <summary>Gone at once as far as anyone looking can tell (renamed, hidden, detached), destroyed at the end of the frame.</summary>
        private static void Drop(Transform t)
        {
            t.name = Gone;
            t.gameObject.SetActive(false);
            t.SetParent(null, false);
            UnityEngine.Object.Destroy(t.gameObject);
        }

        /// <summary>Draws a rack's shelf as it is now: one picture for each tool on it, none for an empty shelf or a rack that is not drawn.</summary>
        internal static void Redraw(CondOwner rack)
        {
            if (rack == null || rack.bDestroyed || rack.tf == null) return;
            Transform holder = rack.tf.Find(Holder);
            Renderer rend = rack.Item != null ? rack.Item.rend : null;
            string why = NotDrawn(rack, rend);
            if (why != null)
            {
                if (holder != null) Drop(holder);
                return;
            }
            List<KeyValuePair<CondOwner, PairXY>> tools = new List<KeyValuePair<CondOwner, PairXY>>();
            CondOwner shelf = ToolRack.Shelf(rack);
            Container sc = shelf != null ? shelf.objContainer : null;
            if (sc != null)
                foreach (CondOwner t in new List<CondOwner>(sc.ContainedCOs))
                {
                    if (t == null || t.bDestroyed || t.coStackHead != null || t.objCOParent != shelf) continue;
                    PairXY at = t.pairInventoryXY, wh = Ostranauts.Inventory.GUIInventoryItem.GetWidthHeightForCO(t);
                    if (!at.IsValid() || at.x + wh.x > sc.gridLayout.gridMaxX || at.y + wh.y > sc.gridLayout.gridMaxY) continue;     // off its grid: not drawn
                    tools.Add(new KeyValuePair<CondOwner, PairXY>(t, at));
                }
            if (tools.Count == 0 && holder == null) return;
            if (holder == null)
            {
                GameObject h = new GameObject(Holder);
                h.layer = rack.gameObject.layer;
                holder = h.transform;
                holder.SetParent(rack.tf, false);
            }
            // One unit of the holder is one pixel of the rack's picture, its middle at the picture's middle: the rack's own
            // unit spans the whole picture, so this is the same size across and down, and a tool turned in it is not skewed.
            holder.localPosition = new Vector3(0f, 0f, -Lift);
            holder.localRotation = Quaternion.identity;
            holder.localScale = new Vector3(1f / ToolRack.PicW, 1f / ToolRack.PicH, 1f);
            if (holder.gameObject.activeSelf != rend.enabled) holder.gameObject.SetActive(rend.enabled);
            int queue = rend.sharedMaterial.renderQueue + 1;
            int n = 0;
            foreach (KeyValuePair<CondOwner, PairXY> tp in tools)
            {
                CondOwner t = tp.Key;
                Item it = t.Item;
                Renderer tr = it != null ? it.rend : null;
                Material theirs = tr != null ? tr.sharedMaterial : null;
                Texture tex = theirs != null && theirs.HasProperty("_MainTex") ? theirs.GetTexture("_MainTex") : null;
                if (tex == null || it.bHasSpriteSheet || (it.jid != null && it.jid.objAnimation != null))
                {
                    if (Told.Add("pic " + t.strName)) Plugin.Log.LogInfo("Tool rack: " + t.strName + " has no single picture to draw on the shelf (a sprite sheet or animation); left out.");
                    continue;
                }
                PairXY wh = Ostranauts.Inventory.GUIInventoryItem.GetWidthHeightForCO(t);
                bool turned = MathUtils.IsRotationVertical(it.fLastRotation);
                float x, y, dw, dh;
                if (!Place(tp.Value.x, tp.Value.y, wh.x, wh.y, tex.width, tex.height, turned, out x, out y, out dw, out dh)) continue;
                Transform q = n < holder.childCount ? holder.GetChild(n) : NewQuad(holder, rack, rend);
                if (q == null) break;
                n++;
                q.name = QuadPrefix + t.strID;
                q.localPosition = new Vector3(x + dw / 2f - ToolRack.PicW / 2f, ToolRack.PicH / 2f - (y + dh / 2f), 0f);
                q.localRotation = Quaternion.Euler(0f, 0f, it.fLastRotation);
                q.localScale = turned ? new Vector3(dh, dw, 1f) : new Vector3(dw, dh, 1f);
                MeshRenderer mr = q.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = Mat(theirs, queue);
                if (!q.gameObject.activeSelf) q.gameObject.SetActive(true);
            }
            for (int i = holder.childCount - 1; i >= n; i--) Drop(holder.GetChild(i));
        }

        private static Transform NewQuad(Transform holder, CondOwner rack, Renderer rend)
        {
            MeshFilter rackMesh = rack.GetComponent<MeshFilter>();
            if (rackMesh == null || rackMesh.sharedMesh == null) return null;
            GameObject g = new GameObject(QuadPrefix);
            g.layer = rack.gameObject.layer;
            g.transform.SetParent(holder, false);
            g.AddComponent<MeshFilter>().sharedMesh = rackMesh.sharedMesh;      // the game's own quad, as the rack's
            MeshRenderer mr = g.AddComponent<MeshRenderer>();
            mr.sortingLayerID = rend.sortingLayerID;
            mr.sortingOrder = rend.sortingOrder;
            mr.shadowCastingMode = rend.shadowCastingMode;
            mr.receiveShadows = rend.receiveShadows;
            return g.transform;
        }

        /// <summary>A copy of the tool's own material, showing its whole picture, drawn just after the rack.</summary>
        private static Material Mat(Material theirs, int queue)
        {
            string key = theirs.GetInstanceID() + "|" + queue;
            Material m;
            if (Mats.TryGetValue(key, out m) && m != null) return m;
            m = new Material(theirs) { name = "AsToolOnRack " + theirs.name };
            foreach (string p in new[] { "_MainTex", "_BumpMap", "_DmgTex" })
                if (m.HasProperty(p)) { m.SetTextureScale(p, Vector2.one); m.SetTextureOffset(p, Vector2.zero); }
            m.renderQueue = queue;
            Mats[key] = m;
            Source[m] = theirs;
            return m;
        }

        /// <summary>Asks for a rack to be tidied (a shelf given, 0.11.20's shelf emptied onto it, tools outside the board moved) once its ship has loaded.</summary>
        private static void Tidy(CondOwner rack) { if (!Pending.ContainsKey(rack)) Pending[rack] = Time.unscaledTime; }

        /// <summary>Once a second: tidies the racks asked for, two seconds on and once their ship has fully loaded.</summary>
        internal static void Tidy()
        {
            if (Pending.Count == 0) return;
            List<CondOwner> due = new List<CondOwner>();
            List<CondOwner> gone = new List<CondOwner>();
            foreach (KeyValuePair<CondOwner, float> kv in Pending)
            {
                CondOwner r = kv.Key;
                if (r == null || r.bDestroyed) { gone.Add(r); continue; }
                if (Time.unscaledTime - kv.Value < 2f || r.ship == null || r.ship.LoadState != Ship.Loaded.Full) continue;
                due.Add(r);
            }
            foreach (CondOwner r in gone) Pending.Remove(r);
            foreach (CondOwner r in due)
            {
                Pending.Remove(r);
                ToolRack.EnsureShelf(r);
                ToolRack.MoveOldShelf(r);
                ToolRack.Strays(r);
                Redraw(r);
            }
        }
    }

    /// <summary>The EVA locker's and the tool rack's pictures, as the game loads them.</summary>
    [HarmonyPatch(typeof(DataHandler), "LoadPNG", new[] { typeof(string), typeof(bool), typeof(bool) })]
    internal static class EvaLockerPictures
    {
        private static void Prefix(string strFileName, bool bNorm)
        {
            try { EvaLocker.Picture(strFileName, bNorm); }
            catch (Exception e) { Plugin.Once("Making one of the EVA locker's pictures failed", e); }
            try { ToolRack.Picture(strFileName, bNorm); }
            catch (Exception e) { Plugin.Once("Making one of the tool rack's pictures failed", e); }
            try { Furnace.Picture(strFileName, bNorm); }
            catch (Exception e) { Plugin.Once("Making one of the garbage furnace's pictures failed", e); }
            try { Lamps.Picture(strFileName, bNorm); }
            catch (Exception e) { Plugin.Once("Making one of the lamps' pictures failed", e); }
        }
    }

    /// <summary>
    /// Opening a fitted locker shows its nine compartments in three bays, laid out as an EVA suit's are; opening a fitted
    /// tool rack shows its shelf under its board. The game opens the compartments of anything with a layout, but only
    /// when the thing holding them may itself be shown loose in an inventory, and a fitted fixture may not (it would
    /// show on the ground beside you, to be picked up), so for a fitted locker or rack the compartments are opened here,
    /// the way the game opens a suit's.
    /// </summary>
    [HarmonyPatch(typeof(Ostranauts.Inventory.GUIInventory), "SpawnInventoryWindow")]
    internal static class EvaLockerWindows
    {
        private static void Postfix(Ostranauts.Inventory.GUIInventory __instance, CondOwner CO, Ostranauts.Inventory.GUIInventoryWindow __result)
        {
            try
            {
                if (__result == null || CO == null || __instance == null || CO.compSlots == null) return;
                bool rack = ToolRack.IsInstalledDef(CO.strCODef);
                if (!rack && !EvaLocker.IsInstalledDef(CO.strCODef)) return;
                if (rack) { ToolRack.EnsureShelf(CO); ToolRack.MoveOldShelf(CO); }                 // a rack saved before it had its shelf
                if (Ostranauts.Inventory.GUIInventory.CTOpenInv.Triggered(CO)) return;           // the game opens them itself
                bool added = false;
                foreach (Slot slot in CO.GetSlots(false))
                {
                    if (slot == null || slot.aCOs == null || slot.bHide) continue;
                    foreach (CondOwner pocket in slot.aCOs)
                    {
                        if (pocket == null || pocket.objContainer == null || !Ostranauts.Inventory.GUIInventory.CTOpenInv.Triggered(pocket)) continue;
                        bool open = false;
                        foreach (Ostranauts.Inventory.GUIInventoryWindow w in __instance.activeWindows) if (w != null && w.CO == pocket) { open = true; break; }
                        if (open) continue;
                        Vector3 at;
                        if (CO.dictSlotsLayout != null && CO.dictSlotsLayout.TryGetValue(slot.strName, out at))
                        {
                            Ostranauts.Inventory.GUIInventoryWindow w = __instance.SpawnInventoryWindow(pocket, Ostranauts.Inventory.InventoryWindowType.Container, __result, at);
                            if (w != null) w.ToggleTab(false);
                        }
                        else __instance.SpawnInventoryWindow(pocket, Ostranauts.Inventory.InventoryWindowType.Container, __result);
                        added = true;
                    }
                }
                if (added) __result.ResetBorder();
            }
            catch (Exception e) { Plugin.Once("Opening an EVA locker's or tool rack's compartments failed", e); }
        }
    }

    /// <summary>A tool put on or taken off a rack's shelf (by hand, by a job, or as a game loads): the shelf is drawn again. Any part of a rack: tidied if it needs it.</summary>
    [HarmonyPatch(typeof(Container), "AddCOSimple")]
    internal static class ToolShelfAdded
    {
        private static void Postfix(Container __instance)
        {
            try { ToolShelf.Changed(__instance); }
            catch (Exception e) { Plugin.Once("Drawing the tools on a tool rack failed", e); }
        }
    }

    [HarmonyPatch(typeof(Container), "RemoveCOSimple")]
    internal static class ToolShelfRemoved
    {
        private static void Postfix(Container __instance)
        {
            try { ToolShelf.Changed(__instance); }
            catch (Exception e) { Plugin.Once("Drawing the tools on a tool rack failed", e); }
        }
    }

    /// <summary>A tool's own picture changing on the shelf (a drill with its battery in or out): drawn again if it shows another.</summary>
    [HarmonyPatch(typeof(Item), "SetAlt", new[] { typeof(string), typeof(string), typeof(string), typeof(string), typeof(JsonItemAnimation) })]
    internal static class ToolShelfPicture
    {
        private static void Postfix(Item __instance)
        {
            try { ToolShelf.PictureChanged(__instance); }
            catch (Exception e) { Plugin.Once("Drawing the tools on a tool rack failed", e); }
        }
    }

    /// <summary>A fitted rack shown or hidden: the tools drawn on it with it.</summary>
    [HarmonyPatch(typeof(CondOwner), "Visible", MethodType.Setter)]
    internal static class ToolShelfShown
    {
        private static void Postfix(CondOwner __instance, bool value)
        {
            try { if (__instance != null && !__instance.bDestroyed && ToolRack.IsInstalledDef(__instance.strCODef)) ToolShelf.Shown(__instance, value); }
            catch (Exception e) { Plugin.Once("Showing the tools on a tool rack failed", e); }
        }
    }

    /// <summary>
    /// A tool rack fitted, taken down, or damaged is a new thing in the game (its other form), and the game moves its
    /// contents across as it would any container's: packed again from the top left, the shelf's on the board if there
    /// is room. Its tools are put back where they were: board tools in their squares, shelf tools in theirs.
    /// </summary>
    [HarmonyPatch(typeof(CondOwner), "ModeSwitch", new[] { typeof(CondOwner), typeof(Vector3) })]
    internal static class ToolRackModeSwitch
    {
        private static void Prefix(CondOwner __instance, CondOwner coNew, out ToolRack.Places __state)
        {
            __state = null;
            try
            {
                if (Plugin.ToolRackKeepsPlaces.Value && __instance != null && coNew != null && ToolRack.IsAnyDef(__instance.strCODef) && ToolRack.IsAnyDef(coNew.strCODef))
                    __state = ToolRack.Record(__instance);
            }
            catch (Exception e) { Plugin.Once("Noting where a tool rack's tools are failed", e); }
        }

        private static void Postfix(CondOwner coNew, ToolRack.Places __state)
        {
            if (coNew == null || coNew.bDestroyed || !ToolRack.IsAnyDef(coNew.strCODef)) return;
            try
            {
                int moved = __state != null ? ToolRack.Restore(coNew, __state) : 0;
                if (moved > 0) Plugin.Log.LogInfo("Tool rack " + coNew.strID + " (" + coNew.strCODef + "): " + moved + " tools put back where they were.");
                ToolRack.MoveOldShelf(coNew);       // a 0.11.20 rack's old shelf compartments come across into the new form's hidden slots
                ToolShelf.Redraw(coNew);
            }
            catch (Exception e) { Plugin.Once("Putting a tool rack's tools back in their places failed", e); }
        }
    }

    /// <summary>Claiming, releasing, and the change itself, when those actions finish.</summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class OutfitActions
    {
        private static void Postfix(Interaction __instance, bool isCancelIa)
        {
            try
            {
                if (isCancelIa || __instance == null || !Plugin.OutfitsOn.Value) return;
                string n = __instance.strName;
                if (n == Outfits.ClaimIa) Outfits.Claim(__instance.objUs, __instance.objThem);
                else if (n == Outfits.ReleaseIa) Outfits.Release(__instance.objThem);
                else if (n == Outfits.ChangeIa) Outfits.Change(__instance.objUs, __instance.objThem);
                else if (n == Outfits.SwapIa) Outfits.Swapped(__instance.objUs, __instance.objThem);
            }
            catch (Exception e) { Plugin.Once("An outfit action failed", e); }
        }
    }

    /// <summary>
    /// Other people's claimed gear is left alone by anyone acting on their own. Your own character under
    /// your direct control may take what you tell them to.
    /// </summary>
    [HarmonyPatch(typeof(CondOwner), "QueueInteraction")]
    internal static class ClaimsRespected
    {
        private static bool Prefix(CondOwner __instance, CondOwner objTarget, Interaction objInteraction, ref bool __result)
        {
            try
            {
                if (!Plugin.OutfitsOn.Value || !Outfits.Made || objInteraction == null || objTarget == null || __instance == null) return true;
                string n = objInteraction.strName;
                if (n == null || !(n.StartsWith("Equip", StringComparison.Ordinal) || n.StartsWith("PickupItem", StringComparison.Ordinal))) return true;
                if (__instance.HasCond("IsAIManual")) return true;          // under your hand: what you order, they take
                if (Outfits.Allowed(__instance, objTarget)) return true;
                __result = false;
                return false;
            }
            catch (Exception e) { Plugin.Once("Checking a claim failed", e); return true; }
        }
    }

    /// <summary>MANUAL on the crew bar portrait of anyone with auto-task off, so it shows without selecting them.</summary>
    [HarmonyPatch(typeof(Ostranauts.UI.CrewBar.GUICrewCard), "Update")]
    internal static class ManualMarked
    {
        private static readonly FieldInfo Co = AccessTools.Field(typeof(Ostranauts.UI.CrewBar.GUICrewCard), "_co");
        private static readonly FieldInfo Img = AccessTools.Field(typeof(Ostranauts.UI.CrewBar.GUICrewCard), "_portraitImg");
        private static readonly FieldInfo Name = AccessTools.Field(typeof(Ostranauts.UI.CrewBar.GUICrewCard), "_txtName");
        private static readonly Dictionary<int, GameObject> Marks = new Dictionary<int, GameObject>();

        private static void Postfix(Ostranauts.UI.CrewBar.GUICrewCard __instance)
        {
            try
            {
                if (!Plugin.ManualMark.Value || Co == null || Img == null || Name == null || __instance == null) return;
                CondOwner co = Co.GetValue(__instance) as CondOwner;
                bool show = co != null && !co.bDestroyed && co.HasCond("IsAIManual");
                GameObject mark;
                int id = __instance.GetInstanceID();
                if (!Marks.TryGetValue(id, out mark) || mark == null)
                {
                    if (!show) return;
                    UnityEngine.UI.RawImage img = Img.GetValue(__instance) as UnityEngine.UI.RawImage;
                    TMPro.TMP_Text name = Name.GetValue(__instance) as TMPro.TMP_Text;
                    if (img == null || name == null) return;
                    mark = UnityEngine.Object.Instantiate(name.gameObject, img.transform);
                    mark.name = "AbleSpacerManual";
                    TMPro.TMP_Text text = mark.GetComponent<TMPro.TMP_Text>();
                    text.text = "MANUAL";
                    text.color = new Color(1f, 0.75f, 0.25f);
                    text.enableAutoSizing = false;
                    text.fontSize = name.fontSize * 0.8f;
                    text.fontStyle = TMPro.FontStyles.Bold;
                    text.alignment = TMPro.TextAlignmentOptions.Bottom;
                    text.enableWordWrapping = false;
                    text.raycastTarget = false;
                    RectTransform rt = mark.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(1f, 0f);
                    rt.pivot = new Vector2(0.5f, 0f);
                    rt.anchoredPosition = new Vector2(0f, 3f);
                    rt.sizeDelta = new Vector2(0f, text.fontSize * 1.5f);
                    Marks[id] = mark;
                }
                if (mark.activeSelf != show) mark.SetActive(show);
            }
            catch (Exception e) { Plugin.Once("Marking manual crew on the crew bar failed", e); }
        }
    }

    /// <summary>The three "Change:" entries on a crew member's own menu are orders, not actions: nothing is queued for them here.</summary>
    [HarmonyPatch(typeof(RadialContextMenuObject), "ProcessInteraction", new[] { typeof(Interaction) })]
    internal static class OutfitOrdered
    {
        private static bool Prefix(Interaction interaction)
        {
            try
            {
                if (interaction == null || interaction.strName == null || !Plugin.OutfitsOn.Value) return true;
                string mode = interaction.strName == Outfits.OrderDuty ? "Duty" : interaction.strName == Outfits.OrderEva ? "EVA" : interaction.strName == Outfits.OrderOff ? "Off" : null;
                if (mode == null) return true;
                Outfits.Order(interaction.objUs ?? CrewSim.GetSelectedCrew(), mode);
                return false;
            }
            catch (Exception e) { Plugin.Once("Ordering a change of outfit failed", e); return true; }
        }
    }

    /// <summary>The game's own refusals ("Wants Meaning", in use, and so on) of something this mod handed out: noted for the log and the back-off.</summary>
    [HarmonyPatch(typeof(CondOwner), "QueueInteraction", new[] { typeof(CondOwner), typeof(Interaction), typeof(bool), typeof(bool) })]
    internal static class DutyRefused
    {
        private static void Postfix(CondOwner __instance, Interaction objInteraction)
        {
            try
            {
                if (__instance == null || objInteraction == null || !Plugin.Enabled.Value) return;
                Duties.Refused(__instance, objInteraction);
            }
            catch (Exception e) { Plugin.Once("Noting a refusal failed", e); }
        }
    }

    /// <summary>
    /// The game's workout repeats until the person is too tired or hot to continue, so one session ran to
    /// exhaustion. When the day's exercise is done, or their body has had enough, the next repeat is swapped
    /// for a proper finish. Not for anyone exercising under your own hand.
    /// </summary>
    [HarmonyPatch(typeof(CondOwner), "QueueInteraction", new[] { typeof(CondOwner), typeof(Interaction), typeof(bool), typeof(bool) })]
    internal static class WorkoutEnds
    {
        private static void Prefix(CondOwner __instance, CondOwner objTarget, ref Interaction objInteraction)
        {
            try
            {
                if (!Plugin.Enabled.Value || !Plugin.Exercise.Value || objInteraction == null || __instance == null || objTarget == null) return;
                string n = objInteraction.strName;
                if (n == null || !n.StartsWith("ACTExcercise", StringComparison.Ordinal) || n.IndexOf("Do", StringComparison.Ordinal) < 0) return;
                if (objInteraction.bManual || __instance.HasCond("IsAIManual")) return;
                CondOwner player = CrewSim.coPlayer;
                if (player == null || (__instance != player && (__instance.Company == null || __instance.Company != player.Company))) return;
                string kind = n.IndexOf("Treadmill", StringComparison.Ordinal) >= 0 ? "Treadmill" : "StrengthTrainer";
                if (Exercised.Allowed(__instance) && Reserves.CanExercise(__instance)
                    && (Exercised.Needed(__instance, true) || Exercised.Training(__instance, kind))) return;
                Duties.Noted(__instance, !Exercised.Allowed(__instance) ? "the day's exercise is done" : !Reserves.CanExercise(__instance) ? "too worn out to go on" : "no wasting left and not training on " + kind);
                Interaction done = DataHandler.GetInteraction("ASExerciseDone" + kind, null, false);
                if (done == null) return;
                done.objUs = __instance;
                done.objThem = objTarget;
                objInteraction = done;
            }
            catch (Exception e) { Plugin.Once("Ending a workout failed", e); }
        }
    }

    /// <summary>
    /// The uniform sheet: what each person wears in each situation. It sits under the duties grid in the
    /// PDA and works the same way: a row for each person, a column for each situation, click a cell to
    /// step through the choices. AUTO leaves it to the outfit rules as they were.
    ///
    /// Situations: off duty, on duty, on watch, work that needs a suit outside, a burn (from the dressing lead before a planned one until it ends; AUTO there means the situation underneath), and an emergency, which is
    /// a call-out from whoever is on watch (a hull strike, a fire, falling air) and lasts fifteen minutes
    /// past the last one. The choices are kept on the person as hidden conditions, so they are saved.
    /// </summary>
    internal static class Uniform
    {
        internal static readonly string[] Situations = { "OffDuty", "OnDuty", "Watch", "EvaWork", "Burn", "Emergency" };
        internal static readonly string[] Headings = { "OFF DUTY", "ON DUTY", "WATCH", "EVA WORK", "BURN", "EMERGENCY" };
        internal static readonly string[] Labels = { "AUTO", "CIVVIES", "P-SUIT", "G-SUIT", "EVA" };
        internal const int Auto = 0, Civvies = 1, PSuit = 2, GSuit = 3, Eva = 4;
        private const double EmergencyLasts = 900.0;        // game seconds after the last call-out

        private static readonly Dictionary<Ship, double> Alarms = new Dictionary<Ship, double>();
        private static readonly Dictionary<CondOwner, float> Heading = new Dictionary<CondOwner, float>();     // changing for a watch: since when
        private static readonly Dictionary<CondOwner, float> GaveUp = new Dictionary<CondOwner, float>();      // could not change for one: when
        private static readonly Dictionary<string, bool> Supports = new Dictionary<string, bool>();

        internal static string Cond(string situation) { return "StatAsUniform" + situation; }

        /// <summary>The situation as the sheet's column heading calls it, for the log.</summary>
        internal static string Title(string situation)
        {
            int i = Array.IndexOf(Situations, situation);
            return i >= 0 ? Headings[i].ToLowerInvariant() : situation;
        }

        /// <summary>A cell was clicked: the watch's own change-first timer starts again too.</summary>
        internal static void Forget(CondOwner co) { if (co != null) { Heading.Remove(co); GaveUp.Remove(co); } }

        internal static int Get(CondOwner co, string situation)
        {
            if (co == null || !Plugin.UniformSheet.Value) return Auto;
            int k = (int)Math.Round(co.GetCondAmount(Cond(situation)));
            if (k < 0 || k >= Labels.Length) return Auto;
            // Work in airless space is only done in an EVA suit: EVA WORK offers AUTO and EVA, and anything else
            // kept from an earlier version is read as AUTO and rewritten.
            if (situation == "EvaWork" && k != Auto && k != Eva)
            {
                co.ZeroCondAmount(Cond(situation));
                Plugin.Log.LogInfo("Uniform: " + co.strName + " eva work was " + Labels[k] + " on the sheet: now AUTO (outside work is always done in an EVA suit)");
                return Auto;
            }
            return k;
        }

        internal static void Set(CondOwner co, string situation, int kind)
        {
            if (co == null) return;
            string cond = Cond(situation);
            if (kind <= 0 || kind >= Labels.Length) co.ZeroCondAmount(cond);
            else co.SetCondAmount(cond, kind);
        }

        internal static void Raise(Ship ship) { if (ship != null) Alarms[ship] = StarSystem.fEpoch; }

        internal static bool Emergency(Ship ship)
        {
            double at;
            if (ship == null || !Alarms.TryGetValue(ship, out at)) return false;
            double since = StarSystem.fEpoch - at;
            if (since >= 0.0 && since < EmergencyLasts) return true;
            Alarms.Remove(ship);
            return false;
        }

        /// <summary>True for a pressure suit that helps its wearer under g: the game says so in what wearing it does.</summary>
        internal static bool GSupport(CondOwner suit)
        {
            if (suit == null || suit.strCODef == null) return false;
            bool yes;
            if (Supports.TryGetValue(suit.strCODef, out yes)) return yes;
            yes = GHelp(suit);
            if (!yes) try
            {
                System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(suit.strCODef, @"PS(\d+)");
                Loot worn;
                if (m.Success && DataHandler.dictLoot != null && DataHandler.dictLoot.TryGetValue("CONDPressureSuit" + m.Groups[1].Value, out worn) && worn != null && worn.aCOs != null)
                    foreach (string line in worn.aCOs)
                        if (line != null && line.StartsWith("ThreshStatGrav=", StringComparison.Ordinal)) { yes = true; break; }
            }
            catch (Exception) { }
            Supports[suit.strCODef] = yes;
            return yes;
        }

        private static readonly Dictionary<string, bool> Helps = new Dictionary<string, bool>();

        /// <summary>
        /// True for anything worn that raises g tolerance, read from the game's data: what putting it on
        /// gives the wearer, either the tolerance itself or a condition that carries it.
        /// </summary>
        internal static bool GHelp(CondOwner item)
        {
            if (item == null || item.strCODef == null || item.mapSlotEffects == null) return false;
            bool yes;
            if (Helps.TryGetValue(item.strCODef, out yes)) return yes;
            yes = false;
            try
            {
                foreach (JsonSlotEffects effect in item.mapSlotEffects.Values)
                {
                    JsonInteraction ia;
                    if (effect == null || string.IsNullOrEmpty(effect.strIASlot) || !DataHandler.dictInteractions.TryGetValue(effect.strIASlot, out ia) || ia == null) continue;
                    if (Raises(ia.LootCondsThem, true)) { yes = true; break; }
                }
            }
            catch (Exception) { }
            Helps[item.strCODef] = yes;
            return yes;
        }

        private static bool Raises(string loot, bool deeper)
        {
            Loot l;
            if (string.IsNullOrEmpty(loot) || DataHandler.dictLoot == null || !DataHandler.dictLoot.TryGetValue(loot, out l) || l == null || l.aCOs == null) return false;
            foreach (string line in l.aCOs)
            {
                if (string.IsNullOrEmpty(line) || line[0] == '-') continue;
                int eq = line.IndexOf('=');
                string cond = eq > 0 ? line.Substring(0, eq) : line;
                if (cond == "ThreshStatGrav") return true;
                JsonCond jc;
                if (deeper && DataHandler.dictConds.TryGetValue(cond, out jc) && jc != null && jc.aPer != null)
                    foreach (string per in jc.aPer) if (Raises(per, false)) return true;
            }
            return false;
        }

        /// <summary>The BURN column applies to them now: a burn is near or under way, and the sheet has a choice for it.</summary>
        internal static bool BurnDress(CondOwner co)
        {
            try { return co != null && Get(co, "Burn") != Auto && Burns.Dressing(co.ship); }
            catch (Exception) { return false; }
        }

        internal static string Situation(CondOwner co, bool duty, bool suitWork)
        {
            if (Emergency(co.ship)) return "Emergency";
            if (BurnDress(co)) return "Burn";               // AUTO for a burn: whatever the situation underneath calls for
            if (Duties.Keeping(co) || Heading.ContainsKey(co)) return "Watch";
            if (duty && suitWork && !Burns.Dressing(co.ship)) return "EvaWork";     // nobody goes outside under a burn
            return duty ? "OnDuty" : "OffDuty";
        }

        /// <summary>The outfit to be in now: the sheet's choice for the situation, or what the outfit rules always did.</summary>
        internal static string Mode(CondOwner co, bool duty, bool suitWork)
        {
            string why;
            return Mode(co, duty, suitWork, out why);
        }

        /// <summary>
        /// The same, with the reason for the log. Under a burn (BURN in force: the ship under thrust of 1 g or
        /// more, or within the dressing lead of a planned burn) nobody is put into a different suit except by
        /// the BURN cell itself: someone already suited keeps that suit (in an emergency the helmet goes up
        /// over it), and on AUTO someone unsuited dresses as the situation underneath calls for, never for
        /// outside work.
        /// </summary>
        internal static string Mode(CondOwner co, bool duty, bool suitWork, out string why)
        {
            bool burn = Burns.Dressing(co.ship);
            if (burn) suitWork = false;                         // nobody goes outside under a burn
            string situation = Situation(co, duty, suitWork);
            int kind = Get(co, situation);
            string mode = null;
            switch (kind)
            {
                case Civvies: mode = "Off"; break;
                case PSuit: mode = "PS"; break;
                case GSuit: mode = "G"; break;
                case Eva: mode = "EVA"; break;
            }
            if (mode != null) why = "the sheet's " + Labels[kind] + " for " + Title(situation);
            else if (situation == "Emergency") { mode = "Duty"; why = "AUTO for an emergency: a pressure suit"; }
            else if (duty && suitWork) { mode = "EVA"; why = "AUTO, outside work waiting"; }
            else if (duty) { mode = "Duty"; why = "AUTO, on duty"; }
            else { mode = "Off"; why = "AUTO, off duty"; }
            // A job in good air across a stretch of bad air: a sealed suit to get there, so not their own clothes.
            if (duty && mode == "Off" && !burn && situation != "Emergency" && Outfits.CrossingWork(co))
            { mode = "Duty"; why += "; but a job waiting across a stretch of bad air needs a suit and helmet to get there"; }
            if (burn && situation != "Burn")
            {
                // Under a burn only the BURN cell changes a suit for another, or takes one off.
                string worn = Outfits.WornSuitMode(co);
                if (worn != null && worn != mode && !(mode == "Duty" && worn != "EVA"))
                {
                    why = "under a burn: keeps the suit on (" + why + " would mean " + mode + ")";
                    mode = worn;
                }
                else why += ", under a burn";
            }
            return mode;
        }

        /// <summary>
        /// Before a watch: true while this person should go and change first. It gives them three minutes,
        /// and if the change cannot be made it lets the watch go ahead and does not ask again for ten.
        /// </summary>
        internal static bool DressFor(CondOwner co, string situation)
        {
            try
            {
                int kind = Get(co, situation);
                if (kind == Auto) { Heading.Remove(co); return false; }
                string mode = kind == Civvies ? "Off" : kind == PSuit ? "PS" : kind == GSuit ? "G" : "EVA";
                if (Outfits.Dressed(co, mode)) { Heading.Remove(co); return false; }
                float now = Time.unscaledTime, t;
                if (GaveUp.TryGetValue(co, out t) && now - t < 600f) return false;
                if (!Heading.TryGetValue(co, out t)) { Heading[co] = now; return true; }
                if (now - t < 180f) return true;
                Heading.Remove(co);
                GaveUp[co] = now;
                return false;
            }
            catch (Exception) { return false; }
        }
    }

    /// <summary>One cell of the uniform sheet: click to step forward through the choices, right-click back.</summary>
    internal class UniformCell : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler
    {
        internal CondOwner Who;
        internal string Situation;
        internal TMPro.TMP_Text Label;
        internal UnityEngine.UI.Image Back;

        internal void Show()
        {
            int kind = Uniform.Get(Who, Situation);
            if (Label != null) Label.text = Uniform.Labels[kind];
            if (Back != null)
            {
                float f = kind == Uniform.Auto ? 0.25f : 0.9f;
                Back.color = new Color(JsonCompanyRules.clrDuty.r * f, JsonCompanyRules.clrDuty.g * f, JsonCompanyRules.clrDuty.b * f);
            }
        }

        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e)
        {
            if (Who == null) return;
            int n = Uniform.Labels.Length;
            int step = e != null && e.button == UnityEngine.EventSystems.PointerEventData.InputButton.Right ? n - 1 : 1;
            int to = (Uniform.Get(Who, Situation) + step) % n;
            if (Situation == "EvaWork") to = Uniform.Get(Who, Situation) == Uniform.Auto ? Uniform.Eva : Uniform.Auto;   // outside work: always an EVA suit
            Uniform.Set(Who, Situation, to);
            Show();
            try
            {
                Plugin.Log.LogInfo("Uniform: " + Who.strName + " " + Uniform.Title(Situation) + " set to " + Uniform.Labels[to] + " on the sheet");
                Uniform.Forget(Who);
                Outfits.SheetChanged(Who);
            }
            catch (Exception ex) { Plugin.Once("Acting on the uniform sheet failed", ex); }
        }
    }

    /// <summary>
    /// Fits the uniform sheet under the duties grid. The grid's own list is shortened to the upper half of
    /// the screen and the sheet is made from copies of the grid's header, list, rows and cells, so it looks
    /// and scrolls the same.
    /// </summary>
    [HarmonyPatch(typeof(GUIDuties), "Init")]
    internal static class UniformSheet
    {
        /// <summary>
        /// The lower half of the duties screen holds the uniform sheet and the routine sheet, one at a time: both are
        /// built in the same place, and the name cell at the left of their header switches between them.
        /// </summary>
        private static void Postfix(GUIDuties __instance, CondOwner coSelf)
        {
            try
            {
                bool uniform = Plugin.OutfitsOn.Value && Plugin.UniformSheet.Value, routine = Routine.Sheet != null && Routine.Sheet.Value;
                if (!Plugin.Enabled.Value || (!uniform && !routine) || __instance == null || coSelf == null || coSelf.Company == null) return;
                Transform root = __instance.transform;
                if (root.Find("asUniformHeader") != null || root.Find("asRoutineHeader") != null) return;
                RectTransform header = root.Find("pnlHeader") as RectTransform, list = root.Find("pnlList") as RectTransform;
                GUIDutiesRow rowPrefab = Resources.Load<GUIDutiesRow>("GUIShip/GUIDuties/GUIDutiesRow");
                GUIDutiesItem cellPrefab = Resources.Load<GUIDutiesItem>("GUIShip/GUIDuties/GUIDutiesItem");
                TMPro.TMP_Text columnPrefab = Resources.Load<TMPro.TMP_Text>("GUIShip/GUIDuties/txtColumn");
                if (header == null || list == null || rowPrefab == null || cellPrefab == null || columnPrefab == null) return;

                // The duties list gives up its lower half.
                float top = list.anchorMax.y, bottom = list.anchorMin.y, split = bottom + (top - bottom) * 0.52f;
                float headerHeight = header.anchorMax.y - header.anchorMin.y, gap = top < header.anchorMin.y ? header.anchorMin.y - top : 0.004f;
                list.anchorMin = new Vector2(list.anchorMin.x, split);
                List<CondOwner> crew = new List<CondOwner>();
                foreach (CondOwner c in coSelf.Company.GetCrewMembers()) if (c != null && !c.bDestroyed) crew.Add(c);

                SheetSelector pick = null;
                List<TMPro.TMP_Text> names = new List<TMPro.TMP_Text>();
                GameObject uh = null, ul = null, rh = null, rl = null;
                if (uniform)
                {
                    TMPro.TMP_Text name;
                    Build(root, header, list, rowPrefab, cellPrefab, columnPrefab, split, gap, headerHeight, bottom, "asUniform", "UNIFORM", Uniform.Headings, crew,
                        (go, who, i) =>
                        {
                            UniformCell cell = go.AddComponent<UniformCell>();
                            cell.Who = who; cell.Situation = Uniform.Situations[i];
                            Transform back = go.transform.Find("pnlColor"), text = go.transform.Find("Text");
                            cell.Back = back != null ? back.GetComponent<UnityEngine.UI.Image>() : null;
                            cell.Label = text != null ? text.GetComponent<TMPro.TMP_Text>() : null;
                            if (cell.Label != null) { cell.Label.enableAutoSizing = true; cell.Label.fontSizeMin = 6f; cell.Label.enableWordWrapping = false; }
                            cell.Show();
                        }, out uh, out ul, out name);
                    if (name != null) names.Add(name);
                }
                if (routine)
                {
                    TMPro.TMP_Text name;
                    Build(root, header, list, rowPrefab, cellPrefab, columnPrefab, split, gap, headerHeight, bottom, "asRoutine", "ROUTINE", Routine.Headings, crew,
                        (go, who, i) =>
                        {
                            RoutineCell cell = go.AddComponent<RoutineCell>();
                            cell.Who = who; cell.Slot = i;
                            Transform back = go.transform.Find("pnlColor"), text = go.transform.Find("Text");
                            cell.Back = back != null ? back.GetComponent<UnityEngine.UI.Image>() : null;
                            cell.Label = text != null ? text.GetComponent<TMPro.TMP_Text>() : null;
                            if (cell.Label != null)
                            {
                                cell.Label.enableAutoSizing = true; cell.Label.fontSizeMin = 5f; cell.Label.enableWordWrapping = false;
                                // The label spans its whole cell, so a subject's full name fits in the wide STUDY column.
                                RectTransform lr = cell.Label.rectTransform;
                                lr.anchorMin = new Vector2(0f, 0f); lr.anchorMax = new Vector2(1f, 1f);
                                lr.offsetMin = new Vector2(3f, 0f); lr.offsetMax = new Vector2(-3f, 0f);
                            }
                            RoutineCell.All.Add(cell);
                            cell.Show();
                        }, out rh, out rl, out name, Routine.Widths);
                    if (name != null) names.Add(name);
                }
                if (uniform && routine)
                {
                    // The two sheets share the space: the name cell of each header becomes the selector. Nothing else in
                    // the copied headers takes clicks (their pictures and headings are display only), so no layout
                    // element drawn over the name can swallow the click, and no canvas group stops it.
                    foreach (GameObject h in new[] { uh, rh })
                    {
                        if (h == null) continue;
                        foreach (UnityEngine.UI.Graphic g in h.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                            if (g != null && !names.Contains(g as TMPro.TMP_Text)) g.raycastTarget = false;
                        foreach (CanvasGroup cg in h.GetComponentsInChildren<CanvasGroup>(true)) if (cg != null) cg.blocksRaycasts = true;
                    }
                    foreach (TMPro.TMP_Text t in names)
                    {
                        t.raycastTarget = true;
                        t.enableAutoSizing = true;
                        t.fontSizeMin = 6f;
                        t.richText = true;
                        SheetSelector sel = t.gameObject.AddComponent<SheetSelector>();
                        sel.UniformHeader = uh; sel.UniformList = ul; sel.RoutineHeader = rh; sel.RoutineList = rl;
                        sel.Names = names.ToArray();
                        pick = sel;
                    }
                    if (pick != null) pick.Apply();
                }
                Plugin.Log.LogInfo("Fitted under the duties grid: " + (uniform && routine ? "the uniform and routine sheets, switched at their top left" : uniform ? "the uniform sheet" : "the routine sheet") + ".");
            }
            catch (Exception e) { Plugin.Once("Fitting the uniform and routine sheets failed", e); }
        }

        /// <summary>One sheet: a copy of the grid's header with these headings, and a copy of its list with a row of cells per person.</summary>
        private static void Build(Transform root, RectTransform header, RectTransform list, GUIDutiesRow rowPrefab, GUIDutiesItem cellPrefab, TMPro.TMP_Text columnPrefab,
            float split, float gap, float headerHeight, float bottom, string prefix, string title, string[] headings, List<CondOwner> crew,
            Action<GameObject, CondOwner, int> fill, out GameObject headerGo, out GameObject listGo, out TMPro.TMP_Text nameText, float[] widths = null)
        {
            headerGo = null; listGo = null; nameText = null;
            RectTransform myHeader = UnityEngine.Object.Instantiate(header.gameObject, root).GetComponent<RectTransform>();
            myHeader.name = prefix + "Header";
            headerGo = myHeader.gameObject;
            myHeader.anchorMin = new Vector2(header.anchorMin.x, split - gap - headerHeight);
            myHeader.anchorMax = new Vector2(header.anchorMax.x, split - gap);
            Transform name = myHeader.Find("txtName");
            nameText = name != null ? name.GetComponent<TMPro.TMP_Text>() : null;
            if (nameText != null) nameText.text = title;
            Transform columns = myHeader.Find("pnlItems");
            if (columns == null) return;
            for (int i = columns.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(columns.GetChild(i).gameObject);
            Even(columns);
            for (int i = 0; i < headings.Length; i++)
            {
                TMPro.TMP_Text t = UnityEngine.Object.Instantiate(columnPrefab, columns);
                t.text = headings[i];
                t.enableAutoSizing = true;
                t.fontSizeMin = 6f;
                Widen(t.gameObject, widths, i);
            }

            RectTransform myList = UnityEngine.Object.Instantiate(list.gameObject, root).GetComponent<RectTransform>();
            myList.name = prefix + "List";
            listGo = myList.gameObject;
            myList.anchorMin = new Vector2(list.anchorMin.x, bottom);
            myList.anchorMax = new Vector2(list.anchorMax.x, split - gap - headerHeight - gap);
            Transform content = myList.Find("scrollMask/pnlContent");
            if (content == null) return;
            for (int i = content.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(content.GetChild(i).gameObject);

            foreach (CondOwner who in crew)
            {
                GUIDutiesRow row = UnityEngine.Object.Instantiate(rowPrefab, content);
                row.name = prefix + "Row";
                Transform rowName = row.transform.Find("txtName");
                TMPro.TMP_Text rowText = rowName != null ? rowName.GetComponent<TMPro.TMP_Text>() : null;
                if (rowText != null) rowText.text = who.strNameFriendly ?? who.strName;
                Transform cells = row.transform.Find("pnlItems");
                UnityEngine.Object.DestroyImmediate(row);            // the row's own script is for duty priorities
                if (cells == null) continue;
                Even(cells);
                for (int i = 0; i < headings.Length; i++)
                {
                    GUIDutiesItem made = UnityEngine.Object.Instantiate(cellPrefab, cells);
                    GameObject go = made.gameObject;
                    UnityEngine.Object.DestroyImmediate(made);       // likewise the cell's: ours steps through its own choices
                    Widen(go, widths, i);
                    fill(go, who, i);
                }
            }
        }

        /// <summary>
        /// Unequal columns: header heading and row cell get the same share of the strip, by flexible width, from
        /// nothing, so the shares are exactly the weights whatever the cell's own preferred size.
        /// </summary>
        private static void Widen(GameObject go, float[] widths, int i)
        {
            if (widths == null || i >= widths.Length || go == null) return;
            UnityEngine.UI.LayoutElement le = go.GetComponent<UnityEngine.UI.LayoutElement>() ?? go.AddComponent<UnityEngine.UI.LayoutElement>();
            le.minWidth = 0f;
            le.preferredWidth = 0f;
            le.flexibleWidth = widths[i];
        }

        /// <summary>Header and rows share out their width the same way, so the columns line up whatever the labels.</summary>
        private static void Even(Transform strip)
        {
            UnityEngine.UI.HorizontalLayoutGroup group = strip.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            if (group == null) return;
            group.childControlWidth = true;
            group.childForceExpandWidth = true;
        }
    }

    /// <summary>
    /// The captain pays for the crew's treatment at a medical kiosk. In the stock game the kiosk's paid services
    /// are checked against, and taken from, the money of whoever stands at it, and a hired hand has none of the
    /// captain's money and no way to be given any; so a crew member could never be treated. Here, for a member
    /// of the player's own company who is not the player, the same price is checked against and taken from the
    /// player character's money instead. Recognised by name: the kiosk's paid options are the interactions
    /// ENCOKLGMedService... and ENCMedService..., and their price records share those names. Nothing else a crew
    /// member buys is touched, and the player's own use of the kiosk is as stock.
    /// </summary>
    internal static class CaptainPays
    {
        /// <summary>The kiosk option being carried out just now, for the log line.</summary>
        internal static Interaction Doing;

        internal static bool Medical(string name)
        {
            return !string.IsNullOrEmpty(name) && (name.StartsWith("ENCOKLGMedService", StringComparison.Ordinal) || name.StartsWith("ENCMedService", StringComparison.Ordinal));
        }

        /// <summary>The player character, when this person is someone else in the player's company; otherwise null.</summary>
        internal static CondOwner Captain(CondOwner co)
        {
            if (!Plugin.CaptainPaysMedical.Value || co == null) return null;
            CondOwner captain = CrewSim.coPlayer;
            if (captain == null || co == captain || captain.Company == null || captain.Company.mapRoster == null) return null;
            if (co.Company != captain.Company || !captain.Company.mapRoster.ContainsKey(co.strID)) return null;
            return captain;
        }
    }

    /// <summary>Can they afford it: for crew at the medical kiosk, the captain's money is what counts.</summary>
    [HarmonyPatch(typeof(Interaction), "ValidateLedger")]
    internal static class CaptainPaysCheck
    {
        private static void Prefix(Interaction __instance, ref CondOwner us)
        {
            try
            {
                if (__instance == null || !CaptainPays.Medical(__instance.strName) || !CaptainPays.Medical(__instance.strLedgerDef)) return;
                CondOwner captain = CaptainPays.Captain(us);
                if (captain != null) us = captain;
            }
            catch (Exception e) { Plugin.Once("Checking the captain's money for a crew treatment failed", e); }
        }
    }

    /// <summary>Remembers which kiosk option is being carried out, so the payment can say what it was for.</summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class CaptainPaysTreatment
    {
        private static void Prefix(Interaction __instance)
        {
            CaptainPays.Doing = __instance != null && CaptainPays.Medical(__instance.strName) ? __instance : null;
        }

        private static void Postfix() { CaptainPays.Doing = null; }
    }

    /// <summary>The charge itself: a crew member's medical kiosk bill is paid by the captain, exactly as if he had used it himself.</summary>
    [HarmonyPatch(typeof(Ledger), "AddLI", new[] { typeof(string), typeof(CondOwner), typeof(CondOwner) })]
    internal static class CaptainPaysCharge
    {
        private static void Prefix(string strLedgerDef, ref CondOwner coPayor, ref CondOwner coPayee)
        {
            try
            {
                if (!CaptainPays.Medical(strLedgerDef)) return;
                CondOwner patient = coPayor;
                CondOwner captain = CaptainPays.Captain(patient);
                if (captain == null) return;
                JsonLedgerDef def = DataHandler.GetLedgerDef(strLedgerDef);
                if (def == null) return;
                // A treatment is bought for oneself, so payer and payee are the same person. Paid to nobody else,
                // the payee must move with the payer, or the patient would be handed the captain's money.
                if (coPayee == patient && !def.bPayATC && string.IsNullOrEmpty(def.strPSpecOrCtPayee)) coPayee = captain;
                coPayor = captain;
                Interaction doing = CaptainPays.Doing;
                string what = doing != null ? doing.strName : strLedgerDef;
                Plugin.Log.LogInfo((captain.strNameFriendly ?? captain.strName) + " paid $" + Math.Abs(def.fAmount).ToString("N0")
                    + " for " + (patient.strNameFriendly ?? patient.strName) + "'s treatment at the medical kiosk (" + what + ").");
            }
            catch (Exception e) { Plugin.Once("Charging the captain for a crew treatment failed", e); }
        }
    }
}

namespace AbleSpacer
{
    /// <summary>
    /// The burn alarm, for other mods. Found by name, so nothing needs to reference Able Spacer:
    /// AbleSpacer.BurnAlarm.On(Ship) or On(string regId) is true from the moment the burn alarm sounds on
    /// one of the player's ships until the thrust it warned of has settled; SecondsToBurn(Ship) is the time
    /// to the next scheduled change of main thrust on a plotted course, or -1 if none is known.
    /// </summary>
    public static class BurnAlarm
    {
        public static bool On(Ship ship)
        {
            try { return Burns.AlarmOn(ship); }
            catch (Exception) { return false; }
        }

        public static bool On(string regId)
        {
            try { return Burns.AlarmOn(regId); }
            catch (Exception) { return false; }
        }

        public static double SecondsToBurn(Ship ship)
        {
            try { return Burns.SecondsTo(ship); }
            catch (Exception) { return -1.0; }
        }
    }

    /// <summary>
    /// Burns. Read from the course the ship is flying (the stock NavData, which Torchship's plotter fills the
    /// same way): each plan point carries the drive's acceleration for the stretch ending there, and the game
    /// runs it smoothly from point to point. Wherever it changes by the stock knock-down floor or more (the
    /// game knocks standing people off their feet when the felt g changes by more than 1 g from one setting
    /// to the next, in either direction), that is a burn starting, stopping or turning. Five game minutes
    /// before one (at once for a course just engaged) the nav station sounds the burn alarm, and the crew who
    /// are free to go take the safest place aboard: a strap chair, then any chair, then, for someone tired
    /// enough to sleep, a bunk. Thrust that comes with no plan (the throttle by hand) is caught as it happens.
    /// They stay put until the thrust has been steady a little while; if the g is then more than they can work
    /// in on their feet (the onset of the game's own G-LOC risk condition for them, standing), they stay put
    /// while it lasts, getting up only for the needs that end a seat in the stock game.
    /// </summary>
    internal static class Burns
    {
        internal const double KnockFloor = 1.0;                      // Ship.Gravity setter: a change of more than 1 g knocks down
        private const double ToG = 1.0 / 6.684587E-12 / 9.81;        // the game's own AU/s² to g
        private const double Settle = 30.0;                          // game seconds of steady thrust before anyone gets up
        private const double SteadyBand = 0.1;                       // g of change from one look to the next that is not steady
        private const double MaxRamp = 600.0;                        // a plan stretch longer than this is a slow change: hold no longer
        private const double Hysteresis = 0.1;                       // g below their limit before someone kept down gets up

        private class Change { public double Start, End, From, To; }

        private class State
        {
            public object Plan;
            public List<Change> Changes = new List<Change>();
            public readonly List<double> Alarmed = new List<double>();
            public double Thrust = -1.0, SteadySince, HoldUntil, AlarmAt = -1.0, LoggedG = -1.0, LoggedAt = -1.0;
            public bool Moving, Fresh = true;
        }

        private class Sent { public CondOwner Place; public string Kind; public double At; public bool Arrived; public Ship Ship; }

        private static readonly Dictionary<Ship, State> Ships = new Dictionary<Ship, State>();
        private static readonly Dictionary<CondOwner, Sent> Placed = new Dictionary<CondOwner, Sent>();
        private static readonly Dictionary<string, double> Failed = new Dictionary<string, double>();
        private static readonly Dictionary<string, double> Said = new Dictionary<string, double>();
        private static readonly HashSet<CondOwner> WatchSat = new HashSet<CondOwner>();
        private static CondTrigger strapFree, chairFree, bedFree, sleepy, sitOk;
        private static bool skipping;
        private static float nextSweep;
        private static double prone = -1.0, secure = -1.0, sitting = -1.0;
        private const string Key = "AbleSpacer", SatNote = "burnSat";

        // ---- for other code ----

        internal static bool AlarmOn(Ship ship)
        {
            State s;
            return ship != null && Plugin.BurnAlarm.Value && Ships.TryGetValue(ship, out s) && s.Moving;
        }

        internal static bool AlarmOn(string regId)
        {
            if (regId == null) return false;
            foreach (KeyValuePair<Ship, State> kv in Ships)
                if (kv.Key != null && kv.Key.strRegID == regId) return Plugin.BurnAlarm.Value && kv.Value.Moving;
            return false;
        }

        internal static double SecondsTo(Ship ship)
        {
            State s;
            if (ship == null || !Ships.TryGetValue(ship, out s)) return -1.0;
            Change c = Next(s, StarSystem.fEpoch);
            return c == null ? -1.0 : Math.Max(0.0, c.Start - StarSystem.fEpoch);
        }

        /// <summary>The uniform sheet's BURN situation: from the dressing lead before a planned change, through the burn.</summary>
        internal static bool Dressing(Ship ship)
        {
            State s;
            if (ship == null || !Ships.TryGetValue(ship, out s)) return false;
            if (s.Moving || s.Thrust >= KnockFloor) return true;
            Change c = Next(s, StarSystem.fEpoch);
            return c != null && c.Start - StarSystem.fEpoch <= Plugin.BurnDressLead.Value * 60.0;
        }

        /// <summary>The ship is under any thrust at all, as last seen (steady or not): nobody goes outside.</summary>
        internal static bool UnderThrust(Ship ship)
        {
            State s;
            if (ship == null || !Ships.TryGetValue(ship, out s)) return false;
            return s.Moving || s.Thrust > 0.01;
        }

        /// <summary>Sent to a safe place for a burn and not let go yet.</summary>
        internal static bool Holds(CondOwner co) { return co != null && Placed.ContainsKey(co); }

        /// <summary>The ship's crew are going to, or keeping, their safe places: nothing else is handed out.</summary>
        internal static bool Moving(Ship ship)
        {
            State s;
            return ship != null && Plugin.BurnSafePlaces.Value && Ships.TryGetValue(ship, out s) && s.Moving;
        }

        // ---- every second ----

        internal static void Tick()
        {
            if (LongRest.Active()) { skipping = true; return; }
            if (skipping) { skipping = false; AfterSkip(); }
            CondOwner player = CrewSim.coPlayer;
            List<Ship> ships = CrewSim.GetAllLoadedShips();
            if (player == null || ships == null) return;
            double now = StarSystem.fEpoch;
            HashSet<Ship> seen = new HashSet<Ship>();
            foreach (Ship ship in ships)
            {
                if (ship == null || ship.bDestroyed || ship.strRegID == null || ship.objSS == null || !player.OwnsShip(ship.strRegID)) continue;
                if (ship.LoadState < Ship.Loaded.Edit) continue;
                seen.Add(ship);
                State s;
                if (!Ships.TryGetValue(ship, out s)) Ships[ship] = s = new State();
                try { Step(ship, s, now); }
                catch (Exception e) { Plugin.Once("Watching a ship for burns failed", e); }
            }
            foreach (Ship gone in new List<Ship>(Ships.Keys)) if (!seen.Contains(gone)) Ships.Remove(gone);
            foreach (CondOwner co in new List<CondOwner>(Placed.Keys))
            {
                Sent p = Placed[co];
                if (co == null || co.bDestroyed || !co.bAlive || p.Ship == null || co.ship != p.Ship || !seen.Contains(p.Ship))
                {
                    try { if (co != null && !co.bDestroyed) Release(co, p, null); }
                    catch (Exception) { }
                    Placed.Remove(co);
                }
            }
            foreach (CondOwner co in new List<CondOwner>(WatchSat))
                if (co == null || co.bDestroyed || co.ship == null || !seen.Contains(co.ship)) { try { Unsit(co); } catch (Exception) { WatchSat.Remove(co); } }
            if (Time.unscaledTime >= nextSweep)
            {
                nextSweep = Time.unscaledTime + 10f;
                try { SweepSeats(seen); }
                catch (Exception e) { Plugin.Once("Tidying watch seats after a burn failed", e); }
            }
        }

        private static double Thrust(Ship ship)
        {
            Vector2 a = ship.objSS.vAccIn;
            double g = Math.Sqrt((double)a.x * a.x + (double)a.y * a.y) * ToG;
            return double.IsNaN(g) || double.IsInfinity(g) ? 0.0 : g;
        }

        private static void Step(Ship ship, State s, double now)
        {
            double thrust = Thrust(ship);
            bool fresh = s.Fresh;
            if (fresh || s.Thrust < 0.0) { s.Thrust = thrust; s.SteadySince = now; s.Fresh = false; s.Moving = false; }
            double jump = Math.Abs(thrust - s.Thrust);
            if (jump > SteadyBand) s.SteadySince = now;

            object plan = ship.objSS.HasNavData() ? ship.objSS.NavData : null;
            if (!ReferenceEquals(plan, s.Plan))
            {
                s.Plan = plan;
                s.Changes = plan != null ? Read(ship.objSS.NavData, s.Thrust, now) : new List<Change>();
            }
            if (fresh) foreach (Change c in s.Changes) if (c.Start <= now) Mark(s, c.Start);      // already under way when first seen
            s.Thrust = thrust;

            Change next = Next(s, now);
            if (next != null && next.Start - now <= Plugin.BurnAlarmLead.Value * 60.0)
            {
                Mark(s, next.Start);
                Raise(ship, s, now, Math.Max(0.0, next.Start - now), "the plotted course", next);
                s.HoldUntil = Math.Max(s.HoldUntil, Math.Min(next.End, next.Start + MaxRamp));
            }
            else if (jump >= KnockFloor && !s.Moving)
            {
                Raise(ship, s, now, 0.0, "thrust that came with no warning", null);
                s.HoldUntil = Math.Max(s.HoldUntil, now);
            }
            if (s.Moving && now >= s.HoldUntil && now - s.SteadySince >= Settle)
            {
                s.Moving = false;
                Plugin.Log.LogInfo("Burns: " + ship.strRegID + " thrust steady at " + F(thrust) + " g (felt " + F(Felt(ship)) + " g); the alarm is over.");
            }
            for (int i = s.Alarmed.Count - 1; i >= 0; i--) if (now - s.Alarmed[i] > 86400.0) s.Alarmed.RemoveAt(i);
            Crew(ship, s, now, thrust);
        }

        private static bool Alarmed(State s, double start)
        {
            foreach (double a in s.Alarmed) if (Math.Abs(a - start) < 90.0) return true;
            return false;
        }

        private static void Mark(State s, double start) { if (!Alarmed(s, start)) s.Alarmed.Add(start); }

        /// <summary>The next change of thrust on the course not yet alarmed, or one still under way.</summary>
        private static Change Next(State s, double now)
        {
            foreach (Change c in s.Changes)
            {
                if (c.End < now - 1.0 || (c.Start < now - 30.0 && Alarmed(s, c.Start))) continue;
                if (Alarmed(s, c.Start)) continue;
                return c;
            }
            return null;
        }

        /// <summary>
        /// For the skip window: hour by hour from now, the course's peak acceleration in g (0 for a coast or no
        /// course), and the game seconds into the hour of the first change of thrust the alarm would sound for
        /// (-1 if none). Read from the course itself, as the alarm reads it.
        /// </summary>
        internal static void Hours(Ship ship, double now, double[] peak, double[] change)
        {
            for (int h = 0; h < peak.Length; h++) { peak[h] = 0.0; change[h] = -1.0; }
            if (ship == null || ship.objSS == null || !ship.objSS.HasNavData()) return;
            Ostranauts.ShipGUIs.Utilities.NavData plan = ship.objSS.NavData;
            List<Ostranauts.ShipGUIs.Utilities.NavDataPoint> pts = plan != null ? plan.GetNavDataPoints() : null;
            if (pts == null || pts.Count < 2) return;
            for (int h = 0; h < peak.Length; h++)
            {
                double a = now + h * 3600.0, b = a + 3600.0;
                // The game runs the acceleration in straight lines from point to point, so the most in any stretch is at its ends.
                double m = Math.Max(At(pts, a), At(pts, b));
                foreach (Ostranauts.ShipGUIs.Utilities.NavDataPoint p in pts)
                    if (p != null && p.ArrivalTime > a && p.ArrivalTime < b && p.ArrivalTime <= pts[pts.Count - 1].ArrivalTime) { double x, y; Acc(p, out x, out y); m = Math.Max(m, Math.Sqrt(x * x + y * y)); }
                peak[h] = m;
            }
            foreach (Change c in Read(plan, Thrust(ship), now))
            {
                if (c.Start < now) continue;
                int h = (int)Math.Floor((c.Start - now) / 3600.0);
                if (h >= 0 && h < change.Length && change[h] < 0.0) change[h] = c.Start - now - h * 3600.0;
            }
        }

        /// <summary>The course's acceleration in g at a moment: between its points as the game runs it, nothing outside the course.</summary>
        private static double At(List<Ostranauts.ShipGUIs.Utilities.NavDataPoint> pts, double t)
        {
            if (t < pts[0].ArrivalTime || t > pts[pts.Count - 1].ArrivalTime) return 0.0;
            for (int i = 1; i < pts.Count; i++)
            {
                if (pts[i] == null || t > pts[i].ArrivalTime) continue;
                double ax, ay, bx, by;
                Acc(pts[i - 1], out ax, out ay);
                Acc(pts[i], out bx, out by);
                double span = pts[i].ArrivalTime - pts[i - 1].ArrivalTime;
                double f = span > 0.0 ? Math.Max(0.0, Math.Min(1.0, (t - pts[i - 1].ArrivalTime) / span)) : 1.0;
                double x = ax + (bx - ax) * f, y = ay + (by - ay) * f;
                return Math.Sqrt(x * x + y * y);
            }
            return 0.0;
        }

        /// <summary>The course's changes of main thrust: stretches where its acceleration moves by the knock-down floor or more.</summary>
        private static List<Change> Read(Ostranauts.ShipGUIs.Utilities.NavData plan, double nowG, double now)
        {
            List<Change> found = new List<Change>();
            List<Ostranauts.ShipGUIs.Utilities.NavDataPoint> pts = plan != null ? plan.GetNavDataPoints() : null;
            if (pts == null || pts.Count < 2) return found;
            double px, py;
            Acc(pts[0], out px, out py);
            double first = Math.Sqrt(px * px + py * py);
            // A course just engaged that opens at a thrust the ship is not yet at (Torchship opens on the first burn).
            if (pts[0].ArrivalTime >= now - 120.0 && Math.Abs(first - nowG) >= KnockFloor)
                found.Add(new Change { Start = pts[0].ArrivalTime, End = pts[0].ArrivalTime, From = nowG, To = first });
            for (int i = 1; i < pts.Count; i++)
            {
                double ax, ay;
                Acc(pts[i], out ax, out ay);
                double d = Math.Sqrt((ax - px) * (ax - px) + (ay - py) * (ay - py));
                if (d >= KnockFloor)
                    found.Add(new Change { Start = pts[i - 1].ArrivalTime, End = pts[i].ArrivalTime, From = Math.Sqrt(px * px + py * py), To = Math.Sqrt(ax * ax + ay * ay) });
                px = ax; py = ay;
            }
            // At the end of the course the drive stops.
            double last = Math.Sqrt(px * px + py * py);
            if (last >= KnockFloor)
            {
                double end = pts[pts.Count - 1].ArrivalTime;
                found.Add(new Change { Start = end, End = end, From = last, To = 0.0 });
            }
            return found;
        }

        private static void Acc(Ostranauts.ShipGUIs.Utilities.NavDataPoint p, out double x, out double y)
        {
            x = y = 0.0;
            if (p == null || p.ObjSS == null) return;
            x = p.ObjSS.vAccIn.x * ToG; y = p.ObjSS.vAccIn.y * ToG;
            if (double.IsNaN(x) || double.IsNaN(y)) x = y = 0.0;
        }

        private static double Felt(Ship ship)
        {
            double g = ship.Gravity;
            return double.IsNaN(g) || g < 0.0 ? 0.0 : g;
        }

        private static string F(double v) { return v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture); }

        /// <summary>The alarm: once per burn, a line in the crew's message log from the nav station, and the nav console's warning tone.</summary>
        private static void Raise(Ship ship, State s, double now, double seconds, string source, Change c)
        {
            bool first = !s.Moving;
            s.Moving = true;
            Plugin.Log.LogInfo("Burns: " + ship.strRegID + (first ? " burn alarm: " : " burn alarm already on: ") + "thrust change in " + seconds.ToString("0") + " s"
                + (c != null ? " (" + F(c.From) + " g to " + F(c.To) + " g)" : " (now " + F(s.Thrust) + " g)") + ", from " + source
                + (Plugin.BurnAlarm.Value ? "" : "; alarm switched off, crew still move"));
            if (!first) return;
            s.AlarmAt = now;
            if (!Plugin.BurnAlarm.Value) return;
            CondOwner player = CrewSim.coPlayer;
            CondOwner nav = null;
            if (ship.aNavs != null) foreach (CondOwner n in ship.aNavs) if (n != null && !n.bDestroyed) { nav = n; break; }
            string who = nav != null && !string.IsNullOrEmpty(nav.strNameFriendly) ? nav.strNameFriendly : (!string.IsNullOrEmpty(ship.publicName) ? ship.publicName : ship.strRegID);
            string line = who + ": Burn alarm.";
            foreach (CondOwner co in ship.GetPeople(false))
            {
                if (co == null || co.bDestroyed || !co.bAlive || player == null) continue;
                if (co != player && (co.Company == null || co.Company != player.Company)) continue;
                try { co.LogMessage(line, "Bad", nav != null ? nav.strID : co.strID, null); }
                catch (Exception e) { Plugin.Once("Writing the burn alarm to the log failed", e); }
            }
            if (player != null && player.ship == ship)
            {
                try { if (AudioManager.am != null) AudioManager.am.PlayAudioEmitter("ShipUIBtnNSProxWarn", false, false); }
                catch (Exception e) { Plugin.Once("Sounding the burn alarm failed", e); }
                if (seconds > 0.0) CrewSim.ResetTimeScale();         // as the watch does: nobody gets to a seat at high speed
            }
        }

        // ---- the crew ----

        private static void Crew(Ship ship, State s, double now, double thrust)
        {
            bool burning = thrust >= KnockFloor;
            bool any = false;
            foreach (Sent p in Placed.Values) if (p.Ship == ship) { any = true; break; }
            if (!s.Moving && !burning && !any) { WatchSeat(ship, null, false); return; }
            if (!Plugin.BurnSafePlaces.Value)
            {
                if (any) ReleaseShip(ship, "safe places switched off");
                WatchSeat(ship, null, false);
                return;
            }
            CondOwner watcher = Watchkeeping.Watcher(ship) ?? Duties.Keeper(ship);
            if (Uniform.Emergency(ship))
            {
                // A call-out from the watch: people must be free to act.
                if (any) ReleaseShip(ship, "an emergency has been called");
                WatchSeat(ship, null, false);
                return;
            }
            WatchSeat(ship, watcher, true);
            double g = Felt(ship);
            List<CondOwner> crew = new List<CondOwner>();
            Dictionary<CondOwner, double> limits = new Dictionary<CondOwner, double>();
            foreach (CondOwner co in ship.GetPeople(false))
            {
                if (!Eligible(co, ship, watcher)) continue;
                crew.Add(co);
                limits[co] = Limit(co);
            }
            crew.Sort((a, b) => limits[a].CompareTo(limits[b]));          // the least able first: they get the best seats
            foreach (CondOwner co in new List<CondOwner>(Placed.Keys))
                if (Placed[co].Ship == ship && !limits.ContainsKey(co)) { Release(co, Placed[co], "no longer free to be held (asleep, on watch, auto-task off or gone)"); }

            List<CondOwner> places = null;
            HashSet<CondOwner> taken = null;
            bool kept = false;
            foreach (CondOwner co in crew)
            {
                double lim = limits[co];
                Sent p;
                Placed.TryGetValue(co, out p);
                bool down = burning && g >= lim - (p != null ? Hysteresis : 0.0);
                if (!s.Moving && !down)
                {
                    if (p != null) Release(co, p, "steady at " + F(g) + " g, which they can work in standing (up to " + F(lim) + " g)");
                    continue;
                }
                if (!s.Moving && down)
                {
                    kept = true;
                    if (p != null && p.Arrived) Say(co, "kept", "Burns: " + co.strName + " kept in their place: " + F(g) + " g is more than they can work in standing (" + F(lim) + " g)", 1800.0);
                }
                if (Safe(co)) { if (p != null) p.Arrived = true; continue; }
                if (p != null)
                {
                    if (p.Arrived) { Placed.Remove(co); p = null; }                     // up for a need: sent back once it is seen to
                    else if (Heading(co, p.Place)) continue;
                    else if (now - p.At < 20.0 && now >= p.At) continue;
                    else
                    {
                        Failed[co.strID + "|" + p.Place.strID] = now;
                        Say(co, "lost", "Burns: " + co.strName + " did not get to " + p.Place.strName + "; trying elsewhere", 600.0);
                        Placed.Remove(co);
                        p = null;
                    }
                }
                string why = Busy(co);
                if (why != null) { Say(co, "busy", "Burns: " + co.strName + " not sent to a safe place yet: " + why, 600.0); continue; }
                if (places == null) { places = Places(ship); taken = Taken(ship); }
                string kind;
                CondOwner best = Choose(co, places, taken, now, out kind);
                if (best == null) { Say(co, "none", "Burns: " + co.strName + " has no safe place: no free chair" + (Sleepy(co) ? " or bunk" : "") + " aboard they can reach", 600.0); continue; }
                if (Send(co, best, kind, ship, now)) taken.Add(best);
                else Failed[co.strID + "|" + best.strID] = now;
            }
            if (kept && (Math.Abs(g - s.LoggedG) > 0.25 || now - s.LoggedAt > 3600.0 || now < s.LoggedAt))
            {
                s.LoggedG = g; s.LoggedAt = now;
                Plugin.Log.LogInfo("Burns: " + ship.strRegID + " steady at " + F(g) + " g: anyone who cannot work in that standing keeps their place.");
            }
        }

        private static bool Eligible(CondOwner co, Ship ship, CondOwner watcher)
        {
            if (co == null || co.bDestroyed || !co.bAlive || co.tf == null || co.ship != ship || !co.HasCond("IsHuman")) return false;
            if (co.HasCond("IsAIManual")) return false;                       // auto-task off: the alarm is their warning, nothing more
            if (co != CrewSim.coPlayer && !Duties.Ours(co)) return false;
            if (co == watcher || Duties.Keeping(co)) return false;            // the nav station seat is theirs
            if (Asleep(co)) return false;                                      // asleep: already safe
            Room room = ship.GetRoomAtWorldCoords1(co.tf.position, false);
            if (room == null || room.Void) return false;                       // outside, or somewhere without a room
            return true;
        }

        private static bool Asleep(CondOwner co)
        {
            return co.HasCond("Unconscious") || co.HasCond("Sleeping") || co.HasCond("SleepingComfortable") || co.HasCond("SleepingMedical");
        }

        /// <summary>Somewhere the game will not knock them down: seated, or asleep.</summary>
        private static bool Safe(CondOwner co) { return co.HasCond("SittingSecure") || co.HasCond("Sitting") || co.HasCond("Unconscious"); }

        private static bool Heading(CondOwner co, CondOwner place)
        {
            Interaction now = co.GetInteractionCurrent();
            if (now != null && now.objThem == place) return true;
            if (co.aQueue != null) foreach (Interaction q in co.aQueue) if (q != null && q.objThem == place) return true;
            return false;
        }

        /// <summary>Why they cannot be sent just now, or null. They finish these first; the stock game's own seated needs come first too.</summary>
        private static string Busy(CondOwner co)
        {
            if (co.HasCond("IsInCombat")) return "in a fight";
            if (co.HasCond("Prone")) return "knocked down, getting up";
            Interaction now = co.GetInteractionCurrent();
            if (now != null && now.strName == Outfits.ChangeIa) return "finishing a change of dress";
            if (co.aQueue != null) foreach (Interaction q in co.aQueue) if (q != null && q.strName == Outfits.ChangeIa) return "finishing a change of dress";
            if (now != null && now.bManual) return "doing something you ordered (" + now.strName + ")";
            if (now != null && now.strName != null)
            {
                string n = now.strName;
                foreach (string need in new[] { "Food", "Drink", "Eat", "Defecat", "Urinat", "Vomit" })
                    if (n.IndexOf(need, StringComparison.Ordinal) >= 0) return "seeing to a need (" + n + ")";
            }
            if (sitOk == null) sitOk = DataHandler.GetCondTrigger("TNoDiscomfortsSitting");
            if (sitOk != null && !sitOk.Triggered(co, null, false)) return "a need too pressing to sit through";
            return null;
        }

        private static bool Sleepy(CondOwner co)
        {
            if (sleepy == null) sleepy = DataHandler.GetCondTrigger("TIsSleepy");
            return sleepy != null && sleepy.Triggered(co, null, false);
        }

        private static List<CondOwner> Places(Ship ship)
        {
            if (strapFree == null) strapFree = DataHandler.GetCondTrigger("TIsChairStrapFree");
            if (chairFree == null) chairFree = DataHandler.GetCondTrigger("TIsChairFree");
            if (bedFree == null) bedFree = DataHandler.GetCondTrigger("TIsBedFree");
            List<CondOwner> all = new List<CondOwner>();
            foreach (CondTrigger ct in new[] { strapFree, chairFree, bedFree })
            {
                if (ct == null) continue;
                foreach (CondOwner c in ship.GetCOs(ct, true, false, false))
                {
                    if (c == null || c.bDestroyed || c.tf == null || c.HasCond("IsDamaged") || !c.HasCond("IsInstalled") || all.Contains(c)) continue;
                    Room room = ship.GetRoomAtWorldCoords1(c.GetPos("use", false), false);
                    if (room == null || room.Void) continue;
                    all.Add(c);
                }
            }
            return all;
        }

        /// <summary>Places already spoken for: ours, and any chair someone is sitting in.</summary>
        private static HashSet<CondOwner> Taken(Ship ship)
        {
            HashSet<CondOwner> taken = new HashSet<CondOwner>();
            foreach (Sent p in Placed.Values) if (p.Place != null) taken.Add(p.Place);
            foreach (CondOwner co in ship.GetPeople(false))
            {
                if (co == null || co.bDestroyed) continue;
                Interaction now = co.GetInteractionCurrent();
                if (now != null && now.objThem != null && (co.HasCond("Sitting") || co.HasCond("SittingSecure") || co.HasCond("Sleeping") || co.HasCond("SleepingComfortable"))) taken.Add(now.objThem);
            }
            return taken;
        }

        private static int Rank(CondOwner place)
        {
            if (place.HasCond("IsChair")) return place.HasCond("IsHarness") ? 0 : 1;
            return 2;                                                         // a bunk
        }

        /// <summary>The best place still free: strap chair, then chair, then (if they could sleep) a bunk; their own first, then the nearest.</summary>
        private static CondOwner Choose(CondOwner co, List<CondOwner> places, HashSet<CondOwner> taken, double now, out string kind)
        {
            kind = null;
            bool sleepy = Sleepy(co);
            CondOwner best = null;
            int bestRank = int.MaxValue;
            float bestD = float.MaxValue;
            foreach (CondOwner place in places)
            {
                if (taken.Contains(place)) continue;
                int rank = Rank(place);
                if (rank == 2 && !sleepy) continue;                           // lying awake in a bunk gives nothing in the game
                if (!Outfits.Allowed(co, place)) continue;                    // someone else's
                double at;
                if (Failed.TryGetValue(co.strID + "|" + place.strID, out at) && now - at < 600.0 && now >= at) continue;
                bool own = Outfits.OwnerOf(place) == co.strID;
                float d = Vector2.Distance(co.tf.position, place.tf.position) - (own ? 10000f : 0f);
                if (rank < bestRank || (rank == bestRank && d < bestD)) { best = place; bestRank = rank; bestD = d; }
            }
            if (best != null) kind = bestRank == 0 ? "strap chair" : bestRank == 1 ? "chair" : "bunk";
            return best;
        }

        private static bool Send(CondOwner co, CondOwner place, string kind, Ship ship, double now)
        {
            string name = kind == "strap chair" ? "ACTChairSitSecure" : kind == "chair" ? "ACTChairSit" : "SeekSleepSimple";
            Interaction ia = DataHandler.GetInteraction(name, null, false);
            if (ia == null) return false;
            ia.objUs = co;
            ia.objThem = place;
            if (!ia.Triggered(co, place, false, false, true, false, null))
            {
                Say(co, "refused", "Burns: " + co.strName + " cannot use " + place.strName + " (" + name + " refused)", 600.0);
                return false;
            }
            if (co.aQueue != null && co.aQueue.Count > 0)
            {
                Duties.EndedByMod(co, "burn alarm: sent to a " + kind);
                foreach (Interaction q in co.aQueue) if (q != null) q.bCancel = true;
                if (Duties.HandleCancels != null) Duties.HandleCancels.Invoke(co, null);
            }
            if (!co.QueueInteraction(place, ia, false, false))
            {
                Say(co, "refused", "Burns: " + co.strName + " could not be sent to " + place.strName, 600.0);
                return false;
            }
            Placed[co] = new Sent { Place = place, Kind = kind, At = now, Ship = ship };
            Plugin.Log.LogInfo("Burns: " + co.strName + " goes to " + place.strName + " (" + kind + ")" + (Outfits.OwnerOf(place) == co.strID ? ", their own" : ""));
            return true;
        }

        /// <summary>Let go: out of a chair we put them in (the game's own getting up). A sleeper is left asleep.</summary>
        private static void Release(CondOwner co, Sent p, string why)
        {
            Placed.Remove(co);
            if (co == null || co.bDestroyed || p == null) return;
            if (p.Kind != "bunk" && co.aQueue != null)
            {
                bool any = false;
                foreach (Interaction q in co.aQueue)
                    if (q != null && q.objThem == p.Place && q.strName != null && (q.strName.StartsWith("ACTChairSit", StringComparison.Ordinal) || q.strName.StartsWith("ACTSeekSecurityChair", StringComparison.Ordinal)))
                    { q.bCancel = true; any = true; }
                if (any && Duties.HandleCancels != null) Duties.HandleCancels.Invoke(co, null);
            }
            if (why != null) Plugin.Log.LogInfo("Burns: " + co.strName + " released: " + why);
        }

        private static void ReleaseShip(Ship ship, string why)
        {
            foreach (CondOwner co in new List<CondOwner>(Placed.Keys))
                if (Placed[co].Ship == ship) Release(co, Placed[co], why);
        }

        private static void Say(CondOwner co, string what, string line, double every)
        {
            string key = co.strID + "|" + what;
            double at, now = StarSystem.fEpoch;
            if (Said.TryGetValue(key, out at) && now - at < every && now >= at) return;
            if (Said.Count > 500) Said.Clear();
            Said[key] = now;
            Plugin.Log.LogInfo(line);
        }

        // ---- tolerance ----

        private static double Bonus(string loot, double fallback)
        {
            try
            {
                Loot l;
                if (DataHandler.dictLoot == null || !DataHandler.dictLoot.TryGetValue(loot, out l) || l == null || l.aCOs == null) return fallback;
                foreach (string line in l.aCOs)
                {
                    if (line == null || !line.StartsWith("ThreshStatGrav=", StringComparison.Ordinal)) continue;
                    int x = line.LastIndexOf('x');
                    double v;
                    if (x > 0 && double.TryParse(line.Substring(x + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) return v;
                }
            }
            catch (Exception) { }
            return fallback;
        }

        /// <summary>
        /// The most g this person can work in on their feet: where the game's own G-LOC risk condition (DcGrav03,
        /// which brings the G-LOC warning, cramps and fatigue) starts for them, with whatever their posture adds taken off.
        /// </summary>
        internal static double Limit(CondOwner co)
        {
            if (prone < 0.0) { prone = Bonus("CONDPronePer", 0.75); secure = Bonus("CONDSittingSecurePer", 0.25); sitting = Bonus("CONDSittingPer", 0.125); }
            CondRule rule = co != null ? co.GetCondRule("StatGrav") : null;
            if (rule == null || rule.aThresholds == null || rule.aThresholds.Length == 0) return 4.0;
            double onset = rule.aThresholds.Length > 2 ? rule.aThresholds[2].fMin : 4.0;
            foreach (CondRuleThresh t in rule.aThresholds) if (t != null && t.strLootNew == "CONDDcGrav03") { onset = t.fMin; break; }
            double mod = rule.Modifier;
            if (co.HasCond("Prone")) mod -= prone;
            if (co.HasCond("SittingSecure")) mod -= secure;
            if (co.HasCond("Sitting")) mod -= sitting;
            return Math.Max(0.5, onset * Math.Max(0.05, mod));
        }

        // ---- the watchkeeper's seat ----

        private static void Note(CondOwner co, bool on)
        {
            if (co.mapGUIPropMaps == null) { if (!on) return; co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>(); }
            Dictionary<string, string> map;
            if (!co.mapGUIPropMaps.TryGetValue(Key, out map) || map == null) { if (!on) return; co.mapGUIPropMaps[Key] = map = new Dictionary<string, string>(); }
            if (on) map[SatNote] = "1"; else map.Remove(SatNote);
        }

        private static bool Noted(CondOwner co)
        {
            Dictionary<string, string> map;
            return co != null && co.mapGUIPropMaps != null && co.mapGUIPropMaps.TryGetValue(Key, out map) && map != null && map.ContainsKey(SatNote);
        }

        /// <summary>
        /// The watch seats its keeper at the nav station without the game's "Sitting" condition, so a burn could
        /// knock them out of it. Through a burn they are given it, as the stock nav station seat gives it; it is
        /// taken back when the burn is over or they leave the watch.
        /// </summary>
        private static void WatchSeat(Ship ship, CondOwner watcher, bool on)
        {
            foreach (CondOwner co in new List<CondOwner>(WatchSat))
            {
                if (co == null || co.bDestroyed) { WatchSat.Remove(co); continue; }
                if (co.ship != ship) continue;
                if (on && co == watcher && InWatchSeat(co)) continue;
                Unsit(co);
            }
            if (!on || watcher == null || watcher.bDestroyed || WatchSat.Contains(watcher)) return;
            if (!InWatchSeat(watcher) || watcher.HasCond("Sitting") || watcher.HasCond("SittingSecure")) return;
            watcher.AddCondAmount("Sitting", 1.0);
            Note(watcher, true);
            WatchSat.Add(watcher);
            Plugin.Log.LogInfo("Burns: " + watcher.strName + " sits the burn out in the watch seat.");
        }

        /// <summary>On a stint at the nav station (the stint places them in its seat), or in the seat between stints.</summary>
        private static bool InWatchSeat(CondOwner co)
        {
            Interaction now = co.GetInteractionCurrent();
            return (now != null && now.strName == Duties.WatchIa) || Duties.InSeat(co);
        }

        private static void Unsit(CondOwner co)
        {
            WatchSat.Remove(co);
            if (co == null || co.bDestroyed) return;
            if (co.HasCond("Sitting")) co.ZeroCondAmount("Sitting");
            Note(co, false);
        }

        /// <summary>A watch seat left marked by a save or a skip, on someone no longer keeping it.</summary>
        private static void SweepSeats(HashSet<Ship> ships)
        {
            foreach (Ship ship in ships)
                foreach (CondOwner co in ship.GetPeople(false))
                    if (co != null && !WatchSat.Contains(co) && Noted(co)) Unsit(co);
        }

        /// <summary>
        /// A long rest knocks nobody down and runs none of this. Afterwards everything starts afresh from the
        /// ship as it is: whoever we had seated is let go, changes the skip went past are not alarmed, and anyone
        /// the burn now under way is too much for is sent to a seat by the usual rule.
        /// </summary>
        private static void AfterSkip()
        {
            foreach (CondOwner co in new List<CondOwner>(Placed.Keys))
                try { Release(co, Placed[co], null); } catch (Exception) { Placed.Remove(co); }
            Placed.Clear();
            foreach (CondOwner co in new List<CondOwner>(WatchSat)) try { Unsit(co); } catch (Exception) { WatchSat.Remove(co); }
            Failed.Clear();
            foreach (State s in Ships.Values) { s.Fresh = true; s.Moving = false; s.HoldUntil = 0.0; }
            Plugin.Log.LogInfo("Burns: long rest over; burn watching starts afresh.");
        }
    }
}

namespace AbleSpacer
{
    /// <summary>Keeps the skip window's BURN row out of sight while the window shows its report instead of the plan.</summary>
    internal class BurnRowView : MonoBehaviour
    {
        internal CanvasGroup Follow, Own;

        private void Update()
        {
            try { if (Follow != null && Own != null && Own.alpha != Follow.alpha) Own.alpha = Follow.alpha; }
            catch (Exception) { }
        }
    }

    /// <summary>
    /// The fast-forward window's BURN row. A copy of the stock crew row (its script removed), on the window itself
    /// beneath the crew list, which gives up a row's height to it. It is not among the crew rows the game counts
    /// and applies the skip to: those are whatever sits in the crew list. Each hour cell shows the ship's peak
    /// acceleration in that hour of its plotted course, in g, empty on a coast; an hour with a change of thrust
    /// the burn alarm would sound for is coloured as the game colours bad news, with the minute it comes. All six
    /// hours are shown, those past the chosen skip faded. Display only.
    /// </summary>
    [HarmonyPatch(typeof(GUIFFWD), "SetSlider")]
    internal static class SkipBurnRow
    {
        private const string Name = "asBurnRow";
        private const float Height = 68f, Gap = 4f;
        private static readonly FieldInfo Prefab = AccessTools.Field(typeof(GUIFFWD), "prefabCrewRow");
        private static readonly FieldInfo Slider = AccessTools.Field(typeof(GUIFFWD), "sldHours");
        private static readonly FieldInfo SliderGroup = AccessTools.Field(typeof(GUIFFWD), "cgSlider");

        private static void Postfix(GUIFFWD __instance)
        {
            try
            {
                if (__instance == null) return;
                Transform root = __instance.transform;
                Transform row = root.Find(Name);
                if (!Plugin.Enabled.Value || !Plugin.BurnOnSkip.Value)
                {
                    if (row != null) row.gameObject.SetActive(false);
                    return;
                }
                if (row == null) row = Make(__instance, root);
                if (row == null) return;
                row.gameObject.SetActive(true);
                Fill(__instance, row);
            }
            catch (Exception e) { Plugin.Once("Showing burns on the skip window failed", e); }
        }

        private static Transform Make(GUIFFWD window, Transform root)
        {
            GameObject prefab = Prefab != null ? Prefab.GetValue(window) as GameObject : null;
            RectTransform list = root.Find("scrCrew") as RectTransform, header = root.Find("pnlFFWDCrewHeader") as RectTransform;
            if (prefab == null || list == null || header == null) return null;
            GameObject go = UnityEngine.Object.Instantiate(prefab, root);
            go.name = Name;
            GUIFFWDRow script = go.GetComponent<GUIFFWDRow>();
            if (script != null) UnityEngine.Object.DestroyImmediate(script);        // the row's own script is for a crew member
            foreach (UnityEngine.UI.LayoutElement le in go.GetComponents<UnityEngine.UI.LayoutElement>()) le.ignoreLayout = true;
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt == null) { UnityEngine.Object.Destroy(go); return null; }
            // The crew list gives up a row's height at its foot; the row sits there, as wide as the column headings.
            float bottom = list.anchorMin.y;
            list.offsetMin = new Vector2(list.offsetMin.x, list.offsetMin.y + Height + Gap);
            rt.anchorMin = new Vector2(header.anchorMin.x, bottom);
            rt.anchorMax = new Vector2(header.anchorMax.x, bottom);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(0f, Height);
            rt.anchoredPosition = new Vector2(0f, Gap * 0.5f);
            CanvasGroup own = go.GetComponent<CanvasGroup>() ?? go.AddComponent<CanvasGroup>();
            own.interactable = false;
            own.blocksRaycasts = false;
            BurnRowView view = go.AddComponent<BurnRowView>();
            view.Own = own;
            view.Follow = SliderGroup != null ? SliderGroup.GetValue(window) as CanvasGroup : null;
            Plugin.Log.LogInfo("Burns: BURN row fitted to the skip window.");
            return go.transform;
        }

        private static TMPro.TMP_Text Text(Transform row, string child)
        {
            Transform t = row.Find(child);
            return t != null ? t.GetComponent<TMPro.TMP_Text>() : null;
        }

        private static void Fill(GUIFFWD window, Transform row)
        {
            TMPro.TMP_Text legend = Text(row, "txtCrew"), mood = Text(row, "txtMood");
            if (legend != null) legend.text = "BURN";
            if (mood != null) mood.text = "";
            UnityEngine.UI.Slider slider = Slider != null ? Slider.GetValue(window) as UnityEngine.UI.Slider : null;
            int chosen = slider != null ? Mathf.RoundToInt(slider.value) : 6;
            Ship ship = window.COSelf != null ? window.COSelf.ship : null;
            double[] peak = new double[6], change = new double[6];
            try { Burns.Hours(ship, StarSystem.fEpoch, peak, change); }
            catch (Exception e) { Plugin.Once("Reading the course for the skip window failed", e); for (int i = 0; i < 6; i++) { peak[i] = 0.0; change[i] = -1.0; } }
            string bad = "#" + ColorUtility.ToHtmlStringRGB(DataHandler.GetColor("Bad"));
            for (int h = 0; h < 6; h++)
            {
                TMPro.TMP_Text cell = Text(row, "txtHour" + (h + 1));
                if (cell == null) continue;
                string text = "";
                if (peak[h] >= 0.05) text = peak[h].ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " g";
                if (change[h] >= 0.0)
                {
                    int minute = Mathf.Clamp((int)Math.Floor(change[h] / 60.0), 0, 59);
                    text = "<color=" + bad + (h >= chosen ? "66" : "") + ">" + (text.Length > 0 ? text : "0.0 g") + "\n<size=75%>:" + minute.ToString("00") + "</size></color>";
                }
                else if (h >= chosen && text.Length > 0) text = "<alpha=#66>" + text;
                cell.richText = true;
                cell.text = text;
            }
        }
    }
}

namespace AbleSpacer
{
    // ==== Study: this was the Night School mod (0.1.6), merged into Able Spacer in 0.11.0 ====
    //  - Station terminals teach the civilian syllabus (everything but Combat Engineering and Hacking).
    //  - A terminal on your own ship teaches Business Administration and any subject whose lesson file
    //    has been moved onto it (a data file on a Renbao R014 card, moved with the PDA's Storage screen;
    //    files move, they do not copy). Lesson cards are the only way to Combat Engineering and Hacking
    //    at a terminal. A textbook teaches its own subject anywhere, as in the stock game.
    //  - One student to a terminal: the game's own "in use" mark is kept on a terminal while someone studies at it.
    //  - Book and terminal together, for the same subject, teach faster (BothBonus).
    //  - A study session keeps to the subject it started with (the stock game drifts back to the first
    //    subject on its list after every block), and NPCs pick a subject they do not know yet.
    //  - Study is held to a set rate per hour, the same at a terminal and from a textbook.
    //  - Reaching 25, 50, 75 and 100% of a skill through study eases the lack of meaning, once each.
    // How long anyone can study is up to the mind reserve (Reserves): Frazzled stops study.
    // Every saved name is Night School's own (DataNsLesson*, ItmNsCard*, the "NightSchool" property map),
    // so lesson files, cards and terminals in existing saves carry on.

    internal class SchoolSubject
    {
        public string Key, Name, File, About;
        public bool Station, Sold;
    }

    /// <summary>The subjects, the lesson files and cards, the settings, and the changes to the game's study data.</summary>
    internal static class School
    {
        internal const string OldGuid = "com.badmojo.ostranauts.nightschool";
        internal const string BuiltIn = "Admin";
        internal const string FileStem = "DataNsLesson", CardStem = "ItmNsCard";
        internal const string Key = "NightSchool";        // Night School's property map on terminals and cards: kept for saves
        internal static bool Made, StandDown;

        internal static ConfigEntry<bool> Enabled, CarriedOver;
        internal static ConfigEntry<int> RateRevision;
        internal const float OldRate = 2.5f, NewRate = 1.25f;      // Rate's default up to 0.11.3, and from 0.11.4
        internal static ConfigEntry<float> LessonPrice, HackingPrice, CombatPrice, KioskChance, FixerChance, DerelictChance, StudyRate, MeaningPerMilestone, BothBonus, WatchReadingRate;

        /// <summary>The study features are on: switched on, and no old Night School running alongside.</summary>
        internal static bool Active { get { return !StandDown && Enabled != null && Enabled.Value; } }

        internal static readonly SchoolSubject[] All =
        {
            new SchoolSubject { Key = "Admin", Name = "Business Administration", File = "LIFE_SKILLS_DEMO.BIN", Station = true, Sold = false,
                About = "A demonstration module of the life-skills course every station school runs: budgets, contracts, rent, tax, and filling in forms the way the office wants them filled in." },
            new SchoolSubject { Key = "EngConstruction", Name = "Construction Engineering", File = "LESSONS_CONSTRUCTION.BIN", Station = true, Sold = true,
                About = "A self-paced course in pressurised construction: framing, fasteners, seals, load paths and reading a build plan." },
            new SchoolSubject { Key = "EngCivil", Name = "Civil Engineering", File = "LESSONS_CIVIL.BIN", Station = true, Sold = true,
                About = "A self-paced course in habitat infrastructure: water, waste, air handling and the services a station runs on." },
            new SchoolSubject { Key = "EngElectronic", Name = "Electrical Engineering", File = "LESSONS_ELECTRICAL.BIN", Station = true, Sold = true,
                About = "A self-paced course in shipboard power: circuits, conduit, batteries, breakers and fault finding." },
            new SchoolSubject { Key = "EngExcavation", Name = "Excavation", File = "LESSONS_EXCAVATION.BIN", Station = true, Sold = true,
                About = "A self-paced course in working rock in low gravity: drilling, charges, spoil handling and staying alive near both." },
            new SchoolSubject { Key = "EngMechanical", Name = "Mechanical Engineering", File = "LESSONS_MECHANICAL.BIN", Station = true, Sold = true,
                About = "A self-paced course in machinery: pumps, motors, bearings, tolerances and maintenance schedules." },
            new SchoolSubject { Key = "EngRobotics", Name = "Robotics Engineering", File = "LESSONS_ROBOTICS.BIN", Station = true, Sold = true,
                About = "A self-paced course in robots: actuators, sensors, control boards and the firmware that ties them together." },
            new SchoolSubject { Key = "EngSoftware", Name = "Software Engineering", File = "LESSONS_SOFTWARE.BIN", Station = true, Sold = true,
                About = "A self-paced course in programming: languages, data, debugging and the systems ship software runs on." },
            new SchoolSubject { Key = "EngSpaceship", Name = "Spaceship Engineering", File = "LESSONS_SPACESHIP.BIN", Station = true, Sold = true,
                About = "A self-paced course in how a ship holds together: hull, life support, propulsion and the regulations that cover all three." },
            new SchoolSubject { Key = "EngCombat", Name = "Combat Engineering", File = "LESSONS_COMBAT_ENG.BIN", Station = false, Sold = false,
                About = "A military course in combat engineering: breaching, demolition, field fortification and damage control under fire. Not the sort of thing a station school hands out." },
            new SchoolSubject { Key = "Hacking", Name = "Hacking", File = "LESSONS_INTRUSION.BIN", Station = false, Sold = false,
                About = "An underground course in getting into systems that would rather you did not: locks, PDAs, robots and the habits of the people who secure them." },
        };

        // ---- settings ----

        internal static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("Study", "Enabled", true, "Terminals teach, lesson files open subjects on them, one student to a terminal, book and terminal together teach faster, study sessions keep to their subject, study is held to Rate, and skill milestones ease the lack of meaning. Off: terminals keep whatever subjects they last had and nothing here runs. The Frazzled limit on study belongs to Reserves.");
            LessonPrice = Num(config, "Price", 9000f, 0f, 100000f, "What a lesson card is worth while it holds a lesson: about a month of a crew member's wages. A blank card is worth what any R014 card is. Takes effect when the game starts.");
            HackingPrice = Num(config, "HackingPrice", 80000f, 0f, 1000000f, "What a Hacking lesson card is worth. Far more than the PDA and robot cracker files (10,000 and 12,000), since the skill does what they do, for good.");
            CombatPrice = Num(config, "CombatPrice", 15000f, 0f, 1000000f, "What a Combat Engineering lesson card is worth: military training, never sold openly.");
            KioskChance = Num(config, "KioskChance", 0.3f, 0f, 1f, "Chance that a station supply kiosk stocks a given civilian lesson card. Takes effect when the game starts.");
            FixerChance = Num(config, "FixerChance", 0.25f, 0f, 1f, "Chance that the fixer on K-Leg has a Hacking lesson card in stock. Black market, priced to match. Takes effect when the game starts.");
            DerelictChance = Num(config, "DerelictChance", 0.2f, 0f, 1f, "Chance that a terminal on a derelict or another crew's ship still holds a lesson file when you first come across it. Combat Engineering and Hacking lessons turn up here, and Hacking also at K-Leg's fixer.");
            StudyRate = Num(config, "Rate", NewRate, 0.5f, 10f, "Training gained per hour of study, in percent of a skill, at a terminal or from a textbook, in play and in a long rest alike: each 20-second stage of study is brought to this (up or down from the stock step), and a long rest pays it for the hours its plan gives to study. 80 hours to a skill at 1.25 (about 53 with book and terminal together, 160 hours of reading on watch). The stock game gives 1.8 an hour played out (about 56 hours to a skill), and in a long rest 2.5 for every hour, sleep included, for anyone studying as it began.");
            MeaningPerMilestone = Num(config, "MeaningPerMilestone", 10f, 0f, 60f, "How much a person's lack of meaning eases, once each, when study takes a skill to 25, 50, 75 and 100%. The game's meaning bands are 60 wide. 0: none.");
            WatchReadingRate = Num(config, "WatchReadingRate", 0.5f, 0f, 1f, "Reading on watch: a watchkeeper with the textbook for a subject they are learning to hand (carried, or within a tile and a half of the nav station) reads between checks, at this share of the study rate, and spends the mind at the same share of the study drain on top of the watch's own. Piloting on watch counts as before. Someone who studies (not STUDY NONE on the routine sheet) fetches their book from a locker before the watch, their STUDY focus first. 0: no reading on watch.");
            BothBonus = Num(config, "BothBonus", 1.5f, 1f, 3f, "Book and terminal together: studying at a terminal with the textbook for the same subject in hand or within a tile of the terminal, or reading the textbook within a tile of a free terminal that teaches the subject, learns this many times as fast (1.5 at the default Rate: 1.875 an hour, about 53 hours to a skill). The mind is spent at the same rate. 1: no bonus.");
            CarriedOver = config.Bind("Study", "NightSchoolSettingsCarriedOver", false, "Set by the mod once it has copied your settings from the old Night School file. Set to false to copy them again at the next start.");
            RateRevision = config.Bind("Study", "RateRevision", 0, "Set by the mod. 1: Rate has been checked against the 0.11.4 change of default (2.5 to 1.25). Leave it alone.");
        }

        /// <summary>
        /// Once, after the Night School carry-over: Rate's default went from 2.5 to 1.25 in 0.11.4. A config file still
        /// holding the old default (written by an earlier 0.11.x, or carried over from Night School) is moved to the new
        /// one; any other value was chosen by the player and is kept. Recorded in RateRevision so it never runs again.
        /// </summary>
        internal static void ReviseRate()
        {
            try
            {
                if (RateRevision.Value >= 1) return;
                if (Mathf.Approximately(StudyRate.Value, OldRate))
                {
                    StudyRate.Value = NewRate;
                    Plugin.Log.LogInfo("Study: Rate was the old default of 2.5; set to the new default of 1.25 (80 hours of study to a skill). Set it back in the config file if you want the old pace.");
                }
                RateRevision.Value = 1;
            }
            catch (Exception e) { Plugin.Once("Revising the study rate failed", e); }
        }

        private static ConfigEntry<float> Num(ConfigFile config, string key, float value, float min, float max, string about)
        {
            return config.Bind("Study", key, value, new ConfigDescription(about, new AcceptableValueRange<float>(min, max)));
        }

        /// <summary>
        /// Once: the player's own values from Night School's settings file, if there is one. The file is left
        /// where it is. Night School's sections were General (Enabled), Lessons (the prices and chances) and
        /// Study (Rate, and TerminalWear, which is retired).
        /// </summary>
        internal static void CarryOver(ConfigFile config)
        {
            try
            {
                if (CarriedOver.Value) return;
                string path = System.IO.Path.Combine(Paths.ConfigPath, OldGuid + ".cfg");
                if (!System.IO.File.Exists(path)) return;
                Dictionary<string, string> old = new Dictionary<string, string>();
                string section = "";
                foreach (string raw in System.IO.File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                    if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal)) { section = line.Substring(1, line.Length - 2).Trim(); continue; }
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    old[section + "." + line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
                List<string> moved = new List<string>();
                string v;
                bool b;
                if (old.TryGetValue("General.Enabled", out v) && bool.TryParse(v, out b) && b != Enabled.Value) { Enabled.Value = b; moved.Add("Enabled=" + b); }
                Take(old, "Lessons.Price", LessonPrice, moved, 1500f, 9000f);          // Night School's own fix-up of its 0.1.0 price
                Take(old, "Lessons.HackingPrice", HackingPrice, moved, 25000f, 80000f);  // and of its 0.1.3 Hacking price
                Take(old, "Lessons.CombatPrice", CombatPrice, moved, float.NaN, 0f);
                Take(old, "Lessons.KioskChance", KioskChance, moved, float.NaN, 0f);
                Take(old, "Lessons.FixerChance", FixerChance, moved, float.NaN, 0f);
                Take(old, "Lessons.DerelictChance", DerelictChance, moved, float.NaN, 0f);
                Take(old, "Study.Rate", StudyRate, moved, OldRate, NewRate);          // Night School's default was 2.5: the new default here
                CarriedOver.Value = true;
                Plugin.Log.LogInfo("Study: read Night School's settings file; " + (moved.Count > 0 ? "carried over " + string.Join(", ", moved.ToArray()) : "all its values were the defaults")
                    + ". Its TerminalWear setting is retired. The old file is left in place and is no longer read.");
            }
            catch (Exception e) { Plugin.Once("Carrying over Night School's settings failed", e); }
        }

        private static void Take(Dictionary<string, string> old, string key, ConfigEntry<float> to, List<string> moved, float stale, float fresh)
        {
            string v;
            float f;
            if (!old.TryGetValue(key, out v) || !float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f)) return;
            if (!float.IsNaN(stale) && Mathf.Approximately(f, stale)) f = fresh;
            if (Mathf.Approximately(f, to.Value)) return;
            to.Value = f;      // BepInEx holds it to the setting's range
            moved.Add(key.Substring(key.IndexOf('.') + 1) + "=" + to.Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// An old Night School (before 0.2.0, when it became an empty stub) would patch the same things. If
        /// one is loaded, the study features here stand down for the session.
        /// </summary>
        internal static void CheckOld()
        {
            try
            {
                BepInEx.PluginInfo info;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(OldGuid, out info) || info == null || info.Metadata == null) return;
                if (info.Metadata.Version >= new Version(0, 2, 0)) return;
                StandDown = true;
                Plugin.Log.LogWarning("Night School " + info.Metadata.Version + " is installed, and Night School is now part of Able Spacer. Able Spacer's study features are off for this session so the two do not both run. Replace NightSchool.dll with the 0.2.0 stub, or delete it.");
            }
            catch (Exception e) { Plugin.Once("Checking for an old Night School failed", e); }
        }

        // ---- data ----

        internal static double Price(SchoolSubject s)
        {
            if (s.Key == "Hacking") return HackingPrice.Value;
            if (s.Key == "EngCombat") return CombatPrice.Value;
            return LessonPrice.Value;
        }

        internal static SchoolSubject ByKey(string key)
        {
            foreach (SchoolSubject s in All) if (s.Key == key) return s;
            return null;
        }

        /// <summary>The subject a lesson file teaches, from its name; null for any other file.</summary>
        internal static SchoolSubject OfFile(CondOwner file)
        {
            if (file == null) return null;
            string name = file.strName;
            if (name == null || !name.StartsWith(FileStem, StringComparison.Ordinal)) return null;
            return ByKey(name.Substring(FileStem.Length));
        }

        private static T Copy<T>(T of) where T : class
        {
            return (T)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(of, null);
        }

        private static string[] Without(string[] had, params string[] drop)
        {
            List<string> keep = new List<string>();
            foreach (string c in had ?? new string[0])
                if (c != null && !Array.Exists(drop, d => c.StartsWith(d + "=", StringComparison.Ordinal))) keep.Add(c);
            return keep.ToArray();
        }

        private static string[] With(string[] had, params string[] add)
        {
            List<string> all = new List<string>(had ?? new string[0]);
            foreach (string a in add) if (!all.Contains(a)) all.Add(a);
            return all.ToArray();
        }

        /// <summary>Data only, once the game has read its own. Night School's definitions, unchanged.</summary>
        internal static void Make()
        {
            if (Made || !Active) return;
            if (DataHandler.dictCOs == null || DataHandler.dictCTs == null || DataHandler.dictInteractions == null
                || DataHandler.dictCOOverlays == null || DataHandler.dictLoot == null) return;
            try
            {
                // Lesson files: data files like the game's own, each with something to read when run.
                JsonInteraction readMe;
                DataHandler.dictInteractions.TryGetValue("TEMPDataGeneric", out readMe);
                foreach (SchoolSubject s in All)
                {
                    string file = FileStem + s.Key;
                    DataHandler.dictCOOverlays[file] = new JsonCOOverlay
                    {
                        strName = file,
                        strNameFriendly = s.File,
                        strDesc = "Lesson files for " + s.Name + ". Move them onto a terminal you own and it can teach the subject.",
                        strCOBase = "DataFile",
                        strCondLoot = "CNDOLDatafileBIN",
                    };
                    if (readMe != null)
                    {
                        JsonInteraction run = Copy(readMe);
                        run.strName = file;
                        run.strTitle = s.File;
                        run.strDesc = s.About + "\n\nLoaded onto a terminal, it lets the terminal teach " + s.Name
                            + ". Moving the file off the terminal takes the subject with it.";
                        DataHandler.dictInteractions[file] = run;
                    }
                }

                // Lesson cards: an R014 data card with one lesson on it.
                JsonCondOwner card;
                if (DataHandler.dictCOs.TryGetValue("ItmDataCard01", out card) && card != null)
                {
                    foreach (SchoolSubject s in All)
                    {
                        if (s.Key == BuiltIn) continue;
                        JsonCondOwner mine = Copy(card);
                        mine.strName = CardStem + s.Key;
                        mine.strNameFriendly = "Lesson Card: " + s.Name;
                        mine.strNameShort = "Lesson Card";
                        mine.strDesc = "A Renbao R014 data card holding a course in " + s.Name
                            + ". Move the lesson file onto a terminal you own with your PDA's Storage screen, and the terminal can teach it.";
                        mine.aStartingConds = With(Without(card.aStartingConds, "StatBasePrice"), "StatBasePrice=1.0x" + Mathf.RoundToInt((float)Price(s)));
                        DataHandler.dictCOs[mine.strName] = mine;
                    }
                }

                // Terminals keep their files in a data slot, as data cards and the nav station do. The
                // off and loose versions have it too, so switching off or uninstalling keeps the files.
                // The subjects themselves are set while playing.
                foreach (string t in new[] { "ItmTerminal01", "ItmTerminal01Off", "ItmTerminal01Loose" })
                {
                    JsonCondOwner term;
                    if (!DataHandler.dictCOs.TryGetValue(t, out term) || term == null) continue;
                    term.aSlotsWeHave = With(term.aSlotsWeHave, "data");
                    if (t == "ItmTerminal01")
                    {
                        term.aStartingConds = Without(term.aStartingConds, "IsStudyMaterialEngSoftware");
                        List<string> ias = new List<string>(term.aInteractions ?? new string[0]);
                        foreach (SchoolSubject s in All)
                            if (DataHandler.dictInteractions.ContainsKey("ACTStudySkill" + s.Key) && !ias.Contains("ACTStudySkill" + s.Key))
                                ias.Add("ACTStudySkill" + s.Key);
                        term.aInteractions = ias.ToArray();
                    }
                }

                // A session keeps to its subject: each subject's next stage needs that subject chosen.
                CondTrigger canStudy;
                DataHandler.dictCTs.TryGetValue("TCanStudy", out canStudy);
                if (canStudy != null)
                {
                    foreach (SchoolSubject s in All)
                    {
                        JsonInteraction allow;
                        if (!DataHandler.dictInteractions.TryGetValue("ACTStudySkill" + s.Key + "Allow", out allow) || allow == null) continue;
                        CondTrigger ct = canStudy.Clone();
                        ct.strName = "NsStudying" + s.Key;
                        ct.aReqs = With(canStudy.aReqs, "IsSkillStudying" + s.Key);
                        DataHandler.dictCTs[ct.strName] = ct;
                        allow.CTTestUs = ct.strName;
                    }
                }

                // Civilian lessons at station supply kiosks.
                int kiosks = 0;
                string chance = KioskChance.Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
                foreach (KeyValuePair<string, Loot> l in DataHandler.dictLoot)
                {
                    if (l.Value == null || l.Key.IndexOf("SupplyKiosk", StringComparison.Ordinal) < 0 || !l.Key.EndsWith("Inv", StringComparison.Ordinal)) continue;
                    List<string> has = new List<string>(l.Value.aCOs ?? new string[0]);
                    foreach (SchoolSubject s in All)
                        if (s.Sold && DataHandler.dictCOs.ContainsKey(CardStem + s.Key) && !has.Exists(h => h.StartsWith(CardStem + s.Key + "=", StringComparison.Ordinal)))
                            has.Add(CardStem + s.Key + "=" + chance + "x1");
                    l.Value.aCOs = has.ToArray();
                    kiosks++;
                }

                // The black market: K-Leg's fixer sometimes has a Hacking lesson.
                Loot fixer;
                if (DataHandler.dictLoot.TryGetValue("ItmOKLGFixer", out fixer) && fixer != null && DataHandler.dictCOs.ContainsKey(CardStem + "Hacking"))
                {
                    List<string> has = new List<string>(fixer.aCOs ?? new string[0]);
                    if (!has.Exists(h => h.StartsWith(CardStem + "Hacking=", StringComparison.Ordinal)))
                        has.Add(CardStem + "Hacking=" + FixerChance.Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "x1");
                    fixer.aCOs = has.ToArray();
                }

                Made = true;
                Plugin.Log.LogInfo("Study: defined " + All.Length + " lesson files and " + (All.Length - 1) + " lesson cards; terminals teach; lessons stocked at " + kiosks + " supply kiosks.");
            }
            catch (Exception e) { Plugin.Once("Defining the lessons failed", e); }
        }

        // ---- meaning at milestones ----

        private static readonly double[] Milestones = { 25.0, 50.0, 75.0, 100.0 };

        /// <summary>Each subject's training, before something that may add to it.</summary>
        internal static double[] Snapshot(CondOwner co)
        {
            if (co == null || !Active) return null;
            double[] had = new double[All.Length];
            for (int i = 0; i < All.Length; i++) had[i] = co.GetCondAmount("StatTraining" + All[i].Key);
            return had;
        }

        /// <summary>
        /// After study: each milestone (25, 50, 75, 100%) newly passed since the snapshot eases the lack of
        /// meaning once. The highest milestone rewarded is kept on the person, per subject, so a reload or a
        /// wobble in the counter cannot reward it twice; the first time a subject is seen, milestones already
        /// behind them count as rewarded, so nothing is paid out for study done before this version.
        /// </summary>
        internal static void Reward(CondOwner co, double[] before)
        {
            if (co == null || before == null || !Active || before.Length != All.Length) return;
            Dictionary<string, string> map = null;
            for (int i = 0; i < All.Length; i++)
            {
                double now = co.GetCondAmount("StatTraining" + All[i].Key);
                if (now <= before[i]) continue;
                if (map == null)
                {
                    if (co.mapGUIPropMaps == null) co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
                    if (!co.mapGUIPropMaps.TryGetValue(Key, out map) || map == null) co.mapGUIPropMaps[Key] = map = new Dictionary<string, string>();
                }
                string mk = "ms" + All[i].Key;
                string v;
                int done;
                if (!map.TryGetValue(mk, out v) || !int.TryParse(v, out done))
                    done = (int)(Math.Floor(Math.Min(before[i], 100.0) / 25.0) * 25.0);
                int reached = done;
                foreach (double m in Milestones) if (now >= m - 1e-6 && m > done) reached = (int)m;
                int steps = (reached - done) / 25;
                map[mk] = reached.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (steps <= 0) continue;
                double ease = MeaningPerMilestone.Value * steps;
                double lack = co.GetCondAmount("StatMeaning");
                ease = Math.Min(ease, Math.Max(0.0, lack));
                if (ease > 0.0) co.AddCondAmount("StatMeaning", -ease);
                Plugin.Log.LogInfo("Study: " + co.strName + " reached " + reached + "% in " + All[i].Name + "; meaning eased by " + ease.ToString("0.#"));
            }
        }
    }

    /// <summary>Keeps every terminal's subjects and storage, and every lesson card's name and value, up to date.</summary>
    internal static class SchoolTerminals
    {
        private static CondTrigger terminals, cards, files;
        private static readonly System.Random Dice = new System.Random();
        private static float next;

        /// <summary>Every 3 seconds, whatever Able Spacer's other switches say.</summary>
        internal static void Tick()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 3f;
            if (!School.Active || !School.Made) return;
            try { Sweep(); }
            catch (Exception e) { Plugin.Once("Updating terminals failed", e); }
        }

        private static void Sweep()
        {
            if (CrewSim.coPlayer == null) return;
            List<Ship> ships = CrewSim.GetAllLoadedShips();
            if (ships == null) return;
            if (terminals == null) terminals = new CondTrigger("NsTerminals", new[] { "IsTerminal" }, null, null, null);
            if (cards == null) cards = new CondTrigger("NsCards", new[] { "IsDataCard" }, null, null, null);
            if (files == null) files = new CondTrigger("NsFiles", new[] { "IsDataItem" }, null, null, null);
            foreach (Ship ship in ships)
            {
                if (ship == null) continue;
                // The ship's own standing: docking to a station does not make a ship part of it. Some stations
                // are several ships (K-Leg's bar is its own), so their sub-stations count too.
                bool station = ship.IsStation(true) || ship.IsSubStation();
                bool mine = !station && ship.strRegID != null && CrewSim.coPlayer.OwnsShip(ship.strRegID);
                HashSet<CondOwner> taken = Occupied(ship);
                foreach (CondOwner term in ship.GetCOs(terminals, true, false, true))
                {
                    if (term == null || term.strCODef == null || !term.strCODef.StartsWith("ItmTerminal01", StringComparison.Ordinal)) continue;
                    Keep(term, station, mine);
                    // One student to a terminal: the game's own "in use" mark, which its "Material Already In Use"
                    // reply reads. Set as a session starts (SchoolStudying), and cleared here once nobody is at it,
                    // however the session ended.
                    Set(term, "IsInUse", taken.Contains(term));
                }
                if (station) continue;
                foreach (CondOwner card in ship.GetCOs(cards, true, false, true)) Label(card);
            }
        }

        /// <summary>The terminals someone aboard is studying at right now, or has a study stage queued for.</summary>
        private static HashSet<CondOwner> Occupied(Ship ship)
        {
            HashSet<CondOwner> taken = new HashSet<CondOwner>();
            List<CondOwner> people = ship.GetPeople(false);
            if (people == null) return taken;
            foreach (CondOwner p in people)
            {
                if (p == null || p.aQueue == null) continue;
                foreach (Interaction q in p.aQueue)
                    if (q != null && q.objThem != null && q.strName != null && q.strName.StartsWith("ACTStudySkill", StringComparison.Ordinal)
                        && InSession(q.strName) && q.objThem.HasCond("IsTerminal"))
                        taken.Add(q.objThem);
            }
            return taken;
        }

        /// <summary>
        /// A stage of a session under way: not the opening choice ("Study ..."), which is where the game's in-use
        /// reply is given, so a student is never turned away by their own mark; not a refusal or the stop.
        /// </summary>
        internal static bool InSession(string n)
        {
            if (n == "ACTStudySkill" || n == "ACTStudySkillStop" || n.IndexOf("Deny", StringComparison.Ordinal) >= 0) return false;
            return School.ByKey(n.Substring("ACTStudySkill".Length)) == null;
        }

        private static void Keep(CondOwner term, bool station, bool mine)
        {
            HashSet<string> teaches = new HashSet<string>();
            if (station)
            {
                // A station's terminal runs the civilian syllabus, and is not one of your storage devices.
                foreach (SchoolSubject s in School.All) if (s.Station) teaches.Add(s.Key);
                Set(term, "IsComputer", false);
            }
            else
            {
                CondOwner store = Store(term);
                if (store != null && !mine && !Seen(term)) Seed(store);
                Mark(term);
                teaches.Add(School.BuiltIn);
                foreach (CondOwner file in term.GetCOs(true, files))
                {
                    SchoolSubject s = School.OfFile(file);
                    if (s != null) teaches.Add(s.Key);
                }
                // Listed on the PDA's Storage screen while it is on, so files can be moved to and from it.
                Set(term, "IsComputer", store != null);
            }
            Set(term, "IsStudyMaterial", true);
            foreach (SchoolSubject s in School.All) Set(term, "IsStudyMaterial" + s.Key, teaches.Contains(s.Key));
        }

        /// <summary>The terminal's data store, made if it has a data slot and nothing in it.</summary>
        private static CondOwner Store(CondOwner co)
        {
            if (co.compSlots == null) return null;
            Slot slot = co.compSlots.GetSlot("data");
            if (slot == null) return null;
            if (slot.aCOs != null) foreach (CondOwner had in slot.aCOs) if (had != null) return had;
            CondOwner store = DataHandler.GetCondOwner("DataStore");
            if (store == null) return null;
            if (!co.compSlots.SlotItem("data", store, true))
            {
                store.Destroy();
                return null;
            }
            return store;
        }

        /// <summary>A terminal met on a derelict or another crew's ship may still hold a lesson.</summary>
        private static void Seed(CondOwner store)
        {
            if (Dice.NextDouble() >= School.DerelictChance.Value) return;
            List<SchoolSubject> pool = new List<SchoolSubject>();
            foreach (SchoolSubject s in School.All) if (s.Key != School.BuiltIn) pool.Add(s);
            SchoolSubject pick = pool[Dice.Next(pool.Count)];
            CondOwner file = DataHandler.GetCondOwner(School.FileStem + pick.Key);
            if (file != null && store.AddCO(file, false, true, true) != null) file.Destroy();
        }

        private static bool Seen(CondOwner co)
        {
            Dictionary<string, string> map;
            return co.mapGUIPropMaps != null && co.mapGUIPropMaps.TryGetValue(School.Key, out map) && map != null && map.ContainsKey("seen");
        }

        private static void Mark(CondOwner co)
        {
            if (Seen(co)) return;
            if (co.mapGUIPropMaps == null) co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            Dictionary<string, string> map;
            if (!co.mapGUIPropMaps.TryGetValue(School.Key, out map) || map == null) co.mapGUIPropMaps[School.Key] = map = new Dictionary<string, string>();
            map["seen"] = "1";
        }

        /// <summary>
        /// A data card is named and valued by what is on it. A new lesson card that came without its
        /// file (a kiosk may hand over just the card) gets it the first time it is seen.
        /// </summary>
        private static void Label(CondOwner card)
        {
            if (card == null || card.strCODef == null) return;
            SchoolSubject on = null;
            foreach (CondOwner file in card.GetCOs(true, files))
            {
                on = School.OfFile(file);
                if (on != null) break;
            }
            bool lessonCard = card.strCODef.StartsWith(School.CardStem, StringComparison.Ordinal);
            if (on == null && lessonCard && !Seen(card))
            {
                on = School.ByKey(card.strCODef.Substring(School.CardStem.Length));
                CondOwner store = Store(card);
                CondOwner file = on != null && store != null ? DataHandler.GetCondOwner(School.FileStem + on.Key) : null;
                if (file == null || store.AddCO(file, false, true, true) != null)
                {
                    if (file != null) file.Destroy();
                    on = null;
                }
            }
            if (lessonCard) Mark(card);
            if (!lessonCard && on == null) return;      // an ordinary card that never held a lesson

            JsonCondOwner plain;
            DataHandler.dictCOs.TryGetValue("ItmDataCard01", out plain);
            string name = on != null ? "Lesson Card: " + on.Name : (plain != null ? plain.strNameFriendly : "Renbao R014 Data Card");
            if (card.strNameFriendly != name) card.strNameFriendly = name;
            double blank = 31.0;
            if (plain != null && plain.aStartingConds != null)
                foreach (string c in plain.aStartingConds)
                    if (c != null && c.StartsWith("StatBasePrice=", StringComparison.Ordinal))
                        double.TryParse(c.Substring(c.LastIndexOf('x') + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out blank);
            double value = on != null ? School.Price(on) : blank;
            if (Math.Abs(card.GetCondAmount("StatBasePrice") - value) > 0.5) card.SetCondAmount("StatBasePrice", value);
        }

        internal static void Set(CondOwner co, string cond, bool on)
        {
            bool has = co.GetCondAmount(cond) > 0.0;
            if (on && !has) co.SetCondAmount(cond, 1.0);
            else if (!on && has) co.ZeroCondAmount(cond);
        }
    }

    /// <summary>
    /// Study sessions keep to their subject, NPCs choose what to learn, each stage is brought to the set
    /// rate, and milestones reached ease the lack of meaning. Study no longer costs meaning or contact.
    /// </summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class SchoolStudying
    {
        private static readonly System.Random Dice = new System.Random();
        // One stage of study is the 20-second block (ACTStudySkillCont, ContSide or ContChallenge, 0.00556 h each);
        // the steps between blocks take no time, and the game carries any overshoot into the next interaction,
        // so a session is 180 stages an hour. The 10-second "Preparing to Study" runs once, at the start.
        // Night School 0.1.6 counted a stage as 30 seconds, so its top-up came to about 3.75% an hour, not 2.5.
        internal const double StageHours = 0.00556;
        private const double StockStep = 0.01;             // the stock training step per stage (TUpStatTraining 0.005 x2)
        private static readonly Dictionary<string, double> Said = new Dictionary<string, double>();
        private static CondTrigger bookCt;

        private static void Prefix(Interaction __instance, bool isCancelIa, out double[] __state)
        {
            __state = null;
            try
            {
                if (isCancelIa || !School.Active || !School.Made || __instance == null) return;
                string name = __instance.strName;
                if (name == null || !name.StartsWith("ACTStudySkill", StringComparison.Ordinal)) return;
                CondOwner student = __instance.objUs, material = __instance.objThem;
                if (student == null || material == null) return;
                if (name.EndsWith("Allow", StringComparison.Ordinal)) __state = School.Snapshot(student);

                if (name == "ACTStudySkill")
                {
                    // Free choice (how NPCs study): something this material teaches that they do not know yet.
                    List<SchoolSubject> open = new List<SchoolSubject>();
                    foreach (SchoolSubject s in School.All)
                        if (material.HasCond("IsStudyMaterial" + s.Key) && !Duties.Skilled(student, s.Key)) open.Add(s);
                    if (open.Count > 0) Choose(student, open[Dice.Next(open.Count)].Key);
                    return;
                }
                // A chosen subject ("Study Hacking").
                string key = name.Substring("ACTStudySkill".Length);
                if (School.ByKey(key) != null) Choose(student, key);
            }
            catch (Exception e) { Plugin.Once("Choosing a study subject failed", e); }
        }

        private static void Postfix(Interaction __instance, bool isCancelIa, double[] __state)
        {
            try
            {
                if (isCancelIa || !School.Active || !School.Made || __instance == null) return;
                string name = __instance.strName;
                if (name == Reading.FetchIa) { Reading.Fetched(__instance.objUs); return; }
                if (name == "ACTStudySkillDenyInUse" && __instance.objUs != null && __instance.objThem != null && __instance.objThem.HasCond("IsTerminal"))
                    Note(__instance.objUs, "|inuse|" + __instance.objThem.strID, null);
                if (name == null || !name.StartsWith("ACTStudySkill", StringComparison.Ordinal) || !name.EndsWith("Allow", StringComparison.Ordinal)) return;
                CondOwner student = __instance.objUs;
                if (student == null) return;
                string subject = name.Substring("ACTStudySkill".Length, name.Length - "ACTStudySkill".Length - "Allow".Length);
                if (School.ByKey(subject) != null)
                {
                    CondOwner material = __instance.objThem;
                    // A terminal is one student's while they are at it: the game's own in-use mark (cleared by the sweep).
                    if (material != null && material.HasCond("IsTerminal") && material.GetCondAmount("IsInUse") <= 0.0) material.SetCondAmount("IsInUse", 1.0);
                    // Each stage pays the stock step. Bring it to the set rate per hour, times the bonus for
                    // having book and terminal together: the whole stage's progress is Rate x bonus x stage length.
                    if (!student.HasCond("Skill" + subject))
                    {
                        double bonus = Both(student, material, subject) ? Math.Max(1.0, School.BothBonus.Value) : 1.0;
                        // Below the stock step (Rate under 1.8, as at the default 1.25) the difference is taken back.
                        double more = School.StudyRate.Value * bonus * StageHours - StockStep;
                        if (more < 0.0) more = -Math.Min(-more, Math.Max(0.0, student.GetCondAmount("StatTraining" + subject)));
                        if (more != 0.0) student.AddCondAmount("StatTraining" + subject, more);
                    }
                    // Each stage adds one to "studying"; keep it at one so stopping clears it.
                    if (student.GetCondAmount("IsSkillStudying" + subject) > 1.0) student.SetCondAmount("IsSkillStudying" + subject, 1.0);
                }
                School.Reward(student, __state);
            }
            catch (Exception e) { Plugin.Once("Study effects failed", e); }
        }

        /// <summary>
        /// Book and terminal together for this subject. At a terminal: the textbook in the student's own
        /// inventory or hands, or anywhere within a tile and a half of the terminal (on the floor, a desk, a
        /// locker beside it) and not in someone else's pocket. Reading a textbook: a terminal that teaches the
        /// subject within a tile and a half of the reader and not in use by anyone else. The book is not
        /// marked as in use for a terminal session.
        /// </summary>
        private static bool Both(CondOwner student, CondOwner material, string subject)
        {
            if (material == null || School.BothBonus.Value <= 1.0f || student.ship == null) return false;
            if (bookCt == null) bookCt = new CondTrigger("NsBookFor", new[] { "IsStudyMaterial" }, null, null, null);
            bool atTerminal = material.HasCond("IsTerminal");
            string cond = "IsStudyMaterial" + subject;
            bool found = false;
            if (atTerminal)
            {
                foreach (CondOwner b in student.GetCOs(true, bookCt))
                    if (b != null && !b.HasCond("IsTerminal") && b.HasCond(cond)) { found = true; break; }
                if (!found && material.tf != null)
                    foreach (CondOwner b in student.ship.GetCOs(bookCt, true, false, true))
                    {
                        if (b == null || b.HasCond("IsTerminal") || !b.HasCond(cond) || b.tf == null || Duties.HeldByOther(b, student)) continue;
                        if (b.strCODef != null && b.strCODef.StartsWith("ItmTerminal", StringComparison.Ordinal)) continue;
                        if (Vector2.Distance(b.tf.position, material.tf.position) <= 1.5f) { found = true; break; }
                    }
            }
            else if (student.tf != null)
            {
                foreach (CondOwner t in student.ship.GetCOs(bookCt, true, false, true))
                {
                    if (t == null || !t.HasCond("IsTerminal") || !t.HasCond(cond) || t.HasCond("IsInUse") || t.tf == null) continue;
                    if (Vector2.Distance(t.tf.position, student.tf.position) <= 1.5f) { found = true; break; }
                }
            }
            if (found) Note(student, subject, atTerminal ? "studying at a terminal with the textbook to hand" : "reading the textbook beside a terminal that teaches it");
            return found;
        }

        private static void Note(CondOwner co, string subject, string how)
        {
            string key = co.strID + "|" + subject;
            double at;
            if (Said.TryGetValue(key, out at) && StarSystem.fEpoch - at < 3600.0 && StarSystem.fEpoch >= at) return;
            if (Said.Count > 300) Said.Clear();
            Said[key] = StarSystem.fEpoch;
            if (how == null) { Plugin.Log.LogInfo("Study: " + co.strName + " was turned away from a terminal: someone else is studying at it"); return; }
            SchoolSubject s = School.ByKey(subject);
            Plugin.Log.LogInfo("Study: " + co.strName + " is " + how + " (" + (s != null ? s.Name : subject) + "): book and terminal together, x"
                + School.BothBonus.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
        }

        private static void Choose(CondOwner student, string key)
        {
            foreach (SchoolSubject s in School.All)
                if (s.Key != key && student.GetCondAmount("IsSkillStudying" + s.Key) > 0.0) student.ZeroCondAmount("IsSkillStudying" + s.Key);
            student.SetCondAmount("IsSkillStudying" + key, 1.0);
        }
    }
}

namespace AbleSpacer
{
    /// <summary>
    /// The routine sheet: three independent questions per person.
    ///   WATCH   - YES (default) or NO. NO: the mod never hands them the watch (it stays a duty-time pick for the rest).
    ///   FITNESS - KEEP (default): exercise only against wasting, as always (nobody can be switched off that). FIT or
    ///             STRONG: also TrainingHours a day toward the game's Fit (treadmill) or Strong (strength trainer) trait.
    ///   STUDY   - AUTO (default: the mod's own choice of subject), NONE (the mod hands them no study, no reading on
    ///             watch, no book fetching), or one subject: their study target everywhere.
    /// Kept on the person in the save, in the "AbleSpacer" property map, a key only when not the default:
    /// "rtWatch" = "No"; "rtFitness" = "Fit" | "Strong"; "rtStudy" = "None" | the game's subject name (EngSoftware...).
    /// Older test-build keys ("rtSet", "rt1".."rt4" from 0.11.2; "rtFocus", "rtAlso" from 0.11.3) are cleared when
    /// first seen; a 0.11.3 FIT or STRONG becomes FITNESS and a 0.11.3 subject becomes STUDY.
    /// </summary>
    internal static class Routine
    {
        internal const int WatchCol = 0, FitnessCol = 1, StudyCol = 2, Count = 3;
        internal static readonly string[] Headings = { "WATCH", "FITNESS", "STUDY" };
        internal static readonly float[] Widths = { 1f, 1.2f, 2.4f };       // STUDY widest, for full subject names
        internal const string No = "No", Fit = "Fit", Strong = "Strong", None = "None";
        private static readonly string[] Keys = { "rtWatch", "rtFitness", "rtStudy" };
        private static readonly string[] Old = { "rtSet", "rt1", "rt2", "rt3", "rt4" };
        private const string Key = "AbleSpacer";
        internal static ConfigEntry<bool> Sheet;
        internal static ConfigEntry<float> TrainingHours;
        private static readonly Dictionary<string, double> Said = new Dictionary<string, double>();
        private static CondTrigger materials, gear;
        private class Kit { public float At; public bool Treadmill, Trainer; }
        private static readonly Dictionary<Ship, Kit> Kits = new Dictionary<Ship, Kit>();

        private static bool On { get { return Sheet != null && Sheet.Value; } }

        private static Dictionary<string, string> Map(CondOwner co, bool make)
        {
            Dictionary<string, string> map;
            if (co == null) return null;
            if (co.mapGUIPropMaps == null) { if (!make) return null; co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>(); }
            if (!co.mapGUIPropMaps.TryGetValue(Key, out map) || map == null) { if (!make) return null; co.mapGUIPropMaps[Key] = map = new Dictionary<string, string>(); }
            Tidy(map);
            return map;
        }

        /// <summary>Clears the test builds' keys, carrying a 0.11.3 FOCUS or ALSO over where it maps plainly.</summary>
        private static void Tidy(Dictionary<string, string> map)
        {
            foreach (string k in Old) map.Remove(k);
            foreach (string k in new[] { "rtFocus", "rtAlso" })
            {
                string v;
                if (!map.TryGetValue(k, out v)) continue;
                map.Remove(k);
                if (v == Fit || v == Strong) { if (!map.ContainsKey("rtFitness")) map["rtFitness"] = v; }
                else if (v != null && Array.IndexOf(Duties.Subjects, v) >= 0 && !map.ContainsKey("rtStudy")) map["rtStudy"] = v;
            }
        }

        /// <summary>The stored value of a column, null for its default (or with the sheet switched off).</summary>
        private static string Raw(CondOwner co, int col)
        {
            if (!On || col < 0 || col >= Count) return null;
            Dictionary<string, string> map = Map(co, false);
            string v;
            return map != null && map.TryGetValue(Keys[col], out v) && !string.IsNullOrEmpty(v) ? v : null;
        }

        /// <summary>Writes one column; null is its default, which removes the key.</summary>
        internal static void Set(CondOwner co, int col, string value)
        {
            if (co == null || col < 0 || col >= Count) return;
            Dictionary<string, string> map = Map(co, value != null);
            if (map == null) return;
            if (value == null) map.Remove(Keys[col]); else map[Keys[col]] = value;
        }

        /// <summary>Everything at its default: the mod behaves exactly as it did before the sheet.</summary>
        internal static bool Fresh(CondOwner co) { return Raw(co, WatchCol) == null && Raw(co, FitnessCol) == null && Raw(co, StudyCol) == null; }

        /// <summary>WATCH: may be handed the watch (YES, the default).</summary>
        internal static bool Stands(CondOwner co) { return Raw(co, WatchCol) != No; }

        /// <summary>STUDY NONE: the mod hands them no study at all.</summary>
        internal static bool NoStudy(CondOwner co) { return Raw(co, StudyCol) == None; }

        /// <summary>STUDY set to a subject they have not yet learned; null on AUTO or NONE. A learned subject returns the cell to AUTO.</summary>
        internal static string Target(CondOwner co)
        {
            string s = Raw(co, StudyCol);
            if (s == null || s == None || Array.IndexOf(Duties.Subjects, s) < 0) return null;
            if (!Duties.Skilled(co, s)) return s;
            Set(co, StudyCol, null);
            Plugin.Log.LogInfo("Routine: " + co.strName + " has learned " + Label(StudyCol, s) + ": STUDY back to AUTO");
            return null;
        }

        /// <summary>FITNESS FIT or STRONG, while the trait is not yet theirs (gained, the cell returns to KEEP); null for KEEP or with FitnessTraining off.</summary>
        internal static string Track(CondOwner co)
        {
            if (!Plugin.Fitness.Value) return null;
            string t = Raw(co, FitnessCol);
            if (t != Fit && t != Strong) return null;
            if (!co.HasCond(t == Fit ? "IsFit" : "IsStrong")) return t;
            Set(co, FitnessCol, null);
            Plugin.Log.LogInfo("Routine: " + co.strName + " is " + t + " now: FITNESS back to KEEP");
            return null;
        }

        internal static string MachineOf(string track) { return track == Fit ? "Treadmill" : track == Strong ? "StrengthTrainer" : null; }

        /// <summary>The machine their FIT or STRONG trains on, if one is installed and working aboard; otherwise null (maintenance only, logged once an hour).</summary>
        internal static string TrackMachine(CondOwner co)
        {
            string track = co != null ? Track(co) : null;
            if (track == null || co.ship == null) return null;
            Kit kit;
            float now = Time.unscaledTime;
            if (!Kits.TryGetValue(co.ship, out kit) || kit == null || now - kit.At > 5f || now < kit.At)
            {
                if (Kits.Count > 50) Kits.Clear();
                kit = new Kit { At = now };
                if (gear == null) gear = new CondTrigger("RtGear", new[] { "IsExerciseGear", "IsInstalled" }, new[] { "IsDamaged" }, null, null);
                foreach (CondOwner g in co.ship.GetCOs(gear, true, false, false))
                {
                    if (g == null || g.strCODef == null) continue;
                    if (g.strCODef.IndexOf("Treadmill", StringComparison.Ordinal) >= 0) kit.Treadmill = true;
                    else if (g.strCODef.IndexOf("StrengthTrainer", StringComparison.Ordinal) >= 0) kit.Trainer = true;
                }
                Kits[co.ship] = kit;
            }
            if (track == Fit ? kit.Treadmill : kit.Trainer) return MachineOf(track);
            Unable(co, "machine|" + track, "FITNESS " + Label(FitnessCol, track) + ": no working " + (track == Fit ? "treadmill" : "strength trainer") + " aboard, so maintenance exercise only");
            return null;
        }

        /// <summary>Extra exercise hours a day: TrainingHours while FIT or STRONG can be trained aboard, else 0.</summary>
        internal static double Extra(CondOwner co)
        {
            return TrainingHours != null && TrackMachine(co) != null ? Math.Max(0.0, (double)TrainingHours.Value) : 0.0;
        }

        /// <summary>Subjects they could study by some means aboard (or at the station they are docked to), most progress first.</summary>
        internal static List<string> Learnable(CondOwner co)
        {
            List<string> found = new List<string>();
            if (co == null || co.ship == null) return found;
            if (materials == null) materials = new CondTrigger("RtStudy", new[] { "IsStudyMaterial" }, null, null, null);
            List<CondOwner> have = co.ship.GetCOs(materials, true, true, false);
            foreach (string s in Duties.Subjects)
            {
                if (Duties.Skilled(co, s)) continue;
                foreach (CondOwner m in have) if (m != null && m.HasCond("IsStudyMaterial" + s) && !Duties.HeldByOther(m, co)) { found.Add(s); break; }
            }
            found.Sort((a, b) =>
            {
                int c = co.GetCondAmount("StatTraining" + b).CompareTo(co.GetCondAmount("StatTraining" + a));
                return c != 0 ? c : Array.IndexOf(Duties.Subjects, a).CompareTo(Array.IndexOf(Duties.Subjects, b));
            });
            return found;
        }

        /// <summary>What clicking steps through in this column; null stands for the default.</summary>
        internal static List<string> Cycle(CondOwner co, int col)
        {
            List<string> all = new List<string> { null };
            if (col == WatchCol) all.Add(No);
            else if (col == FitnessCol)
            {
                if (Plugin.Fitness.Value)
                {
                    if (!co.HasCond("IsFit")) all.Add(Fit);
                    if (!co.HasCond("IsStrong")) all.Add(Strong);
                }
            }
            else
            {
                all.Add(None);
                foreach (string s in Learnable(co)) all.Add(s);
                string here = Target(co);
                if (here != null && !all.Contains(here)) all.Add(here);      // kept even if it cannot be studied aboard just now
            }
            return all;
        }

        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { "Admin", "BUSINESS ADMIN" }, { "EngConstruction", "CONSTRUCTION ENG." }, { "EngCivil", "CIVIL ENG." }, { "EngCombat", "COMBAT ENG." },
            { "EngElectronic", "ELECTRICAL ENG." }, { "EngExcavation", "EXCAVATION" }, { "EngMechanical", "MECHANICAL ENG." }, { "EngRobotics", "ROBOTICS ENG." },
            { "EngSoftware", "SOFTWARE ENG." }, { "EngSpaceship", "SPACESHIP ENG." }, { "Hacking", "HACKING" },
        };

        internal static string Label(int col, string value)
        {
            if (col == WatchCol) return value == No ? "NO" : "YES";
            if (col == FitnessCol) return value == Fit ? "FIT" : value == Strong ? "STRONG" : "KEEP";
            if (value == null) return "AUTO";
            if (value == None) return "NONE";
            string name;
            return Names.TryGetValue(value, out name) ? name : value.ToUpperInvariant();
        }

        /// <summary>What the cell shows: the value in use (a learned subject or gained trait shows as its default).</summary>
        internal static string Shown(CondOwner co, int col)
        {
            if (col == WatchCol) return Raw(co, WatchCol);
            if (col == FitnessCol) return Track(co);
            return NoStudy(co) ? None : Target(co);
        }

        /// <summary>The column whose activity they are at right now (WATCH, FITNESS or STUDY), or -1 for anything else.</summary>
        internal static int Doing(CondOwner co)
        {
            if (co == null || co.bDestroyed) return -1;
            if (Duties.Keeping(co)) return WatchCol;
            Interaction ia = co.GetInteractionCurrent();
            if (ia == null && co.aQueue != null && co.aQueue.Count > 0) ia = co.aQueue[0];
            string n = ia != null ? ia.strName : null;
            if (n == null) return -1;
            if (n.StartsWith("ACTExcercise", StringComparison.Ordinal)) return FitnessCol;
            if (n.StartsWith("ACTStudySkill", StringComparison.Ordinal)) return StudyCol;
            return -1;
        }

        /// <summary>A routine choice changed what they were handed: logged, at most every ten minutes per person and reason.</summary>
        internal static void Note(CondOwner co, string id, string what)
        {
            if (co == null) return;
            string key = co.strID + "|" + id;
            double at;
            if (Said.TryGetValue(key, out at) && StarSystem.fEpoch - at < 600.0 && StarSystem.fEpoch >= at) return;
            if (Said.Count > 400) Said.Clear();
            Said[key] = StarSystem.fEpoch;
            Plugin.Log.LogInfo("Routine: " + co.strName + ": " + what);
        }

        /// <summary>A routine choice could not be met: logged at most once an hour per person and reason.</summary>
        internal static void Unable(CondOwner co, string id, string why)
        {
            if (co == null) return;
            string key = co.strID + "|no|" + id;
            double at;
            if (Said.TryGetValue(key, out at) && StarSystem.fEpoch - at < 3600.0 && StarSystem.fEpoch >= at) return;
            if (Said.Count > 400) Said.Clear();
            Said[key] = StarSystem.fEpoch;
            Plugin.Log.LogInfo("Routine: " + co.strName + ": " + why);
        }
    }

    /// <summary>
    /// Reading on watch. A watchkeeper still learning a subject, with its textbook to hand (carried, or within a
    /// tile and a half of the nav station), reads between checks. It is book study at WatchReadingRate of the
    /// study rate, and spends the mind at the same share of the study drain, on top of the watch's own. Piloting
    /// on watch counts exactly as before. Nobody frazzled reads. Before a watch, someone whose routine includes
    /// study fetches their book from a locker aboard, once (not again for thirty minutes), so a failed fetch
    /// never holds up the watch. The book stays with them afterwards.
    /// </summary>
    internal static class Reading
    {
        internal const string FetchIa = "ASFetchBook";
        private static bool made;
        private static CondTrigger books;
        private static readonly Dictionary<CondOwner, double> Since = new Dictionary<CondOwner, double>();
        private static readonly Dictionary<CondOwner, CondOwner> Pending = new Dictionary<CondOwner, CondOwner>();
        private static readonly Dictionary<CondOwner, double> Tried = new Dictionary<CondOwner, double>();
        private static readonly Dictionary<string, double> Said = new Dictionary<string, double>();

        private static bool On { get { return School.Active && School.WatchReadingRate != null && School.WatchReadingRate.Value > 0f; } }

        internal static void Make()
        {
            if (made || DataHandler.dictInteractions == null) return;
            try
            {
                JsonInteraction equip;
                if (!DataHandler.dictInteractions.TryGetValue("EquipItem", out equip) || equip == null) return;
                JsonInteraction fetch = (JsonInteraction)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(equip, null);
                fetch.strName = FetchIa; fetch.strTitle = "Fetch Book"; fetch.strDesc = "[us] [fetches] something to read from [them].";
                fetch.aInverse = null; fetch.CTTestThem = null; fetch.bOpener = false; fetch.fDuration = 0.0014;      // five seconds
                DataHandler.dictInteractions[FetchIa] = fetch;
                Words.Parse(fetch, fetch.strDesc);
                made = true;
            }
            catch (Exception e) { Plugin.Once("Defining the book fetch failed", e); }
        }

        private static CondTrigger Books()
        {
            if (books == null) books = new CondTrigger("RdBooks", new[] { "IsStudyMaterial" }, new[] { "IsTerminal" }, null, null);
            return books;
        }

        internal static bool IsBook(CondOwner b)
        {
            return b != null && !b.bDestroyed && !b.HasCond("IsTerminal") && (b.strCODef == null || !b.strCODef.StartsWith("ItmTerminal", StringComparison.Ordinal));
        }

        /// <summary>Their textbook for this subject, carried or lying within reach of the seat; null if none.</summary>
        private static CondOwner ToHand(CondOwner co, string subject, CondOwner nav)
        {
            string cond = "IsStudyMaterial" + subject;
            foreach (CondOwner b in co.GetCOs(true, Books())) if (IsBook(b) && b.HasCond(cond)) return b;
            if (nav == null || nav.tf == null || co.ship == null) return null;
            Vector2 seat = nav.GetPos("sit", false);
            foreach (CondOwner b in co.ship.GetCOs(Books(), true, false, true))
            {
                if (!IsBook(b) || !b.HasCond(cond) || b.tf == null || Duties.HeldByOther(b, co)) continue;
                if (Vector2.Distance(b.tf.position, seat) <= 1.5f || Vector2.Distance(b.tf.position, nav.tf.position) <= 1.5f) return b;
            }
            return null;
        }

        /// <summary>The subjects they would read, in order: none on STUDY NONE; their STUDY focus first; then their ambition, then anything they lack.</summary>
        private static List<string> Wanted(CondOwner co)
        {
            List<string> order = new List<string>();
            if (Routine.NoStudy(co)) return order;                   // STUDY NONE: nothing read, nothing fetched
            string target = Routine.Target(co);
            if (target != null) order.Add(target);
            string own = Ambition.Skill(Ambition.Get(co));
            if (own != null && !Duties.Skilled(co, own)) order.Add(own);
            foreach (string s in Duties.Subjects) if (!order.Contains(s) && !Duties.Skilled(co, s)) order.Add(s);
            return order;
        }

        private static bool Able(CondOwner co)
        {
            return On && co != null && co.bAlive && co.HasCond("IsHuman") && co.GetCondAmount("BwMindSpent") <= 0.0;
        }

        /// <summary>What they read on this watch: a subject with its book to hand, or null.</summary>
        internal static string Subject(CondOwner co, CondOwner nav)
        {
            if (!Able(co)) return null;
            foreach (string s in Wanted(co)) if (ToHand(co, s, nav) != null) return s;
            return null;
        }

        /// <summary>Credits this much reading: training at the reduced rate, the mind spent likewise, milestones as for any study.</summary>
        private static void Credit(CondOwner co, string subject, double hours, bool mind)
        {
            if (hours <= 0.0 || subject == null || Duties.Skilled(co, subject)) return;
            double share = Math.Max(0.0, Math.Min(1.0, (double)School.WatchReadingRate.Value));
            double[] before = School.Snapshot(co);
            co.AddCondAmount("StatTraining" + subject, School.StudyRate.Value * share * hours);
            School.Reward(co, before);
            if (mind && Plugin.ReservesOn.Value)
            {
                double body, m;
                Reserves.Get(co, out body, out m);
                Reserves.Put(co, body, m - 100.0 / Math.Max(1f, Plugin.StudyHours.Value) * share * hours);
            }
        }

        /// <summary>Live play, every second: the watchkeeper on a stint reads if they can.</summary>
        internal static void Sweep()
        {
            if (!On || LongRest.Active()) { Since.Clear(); return; }
            double epoch = StarSystem.fEpoch;
            HashSet<CondOwner> seen = new HashSet<CondOwner>();
            foreach (Ship ship in new List<Ship>(Duties.Watchers.Keys))
            {
                if (ship == null || ship.bDestroyed) continue;
                CondOwner w = Watchkeeping.Watcher(ship);
                if (w == null) continue;
                Interaction now = w.GetInteractionCurrent();
                if (now == null || now.strName != Duties.WatchIa) continue;
                string subject = Subject(w, now.objThem);
                if (subject == null) continue;
                seen.Add(w);
                double last;
                if (!Since.TryGetValue(w, out last) || epoch < last || epoch - last > 1800.0) { Since[w] = epoch; Say(w, subject); continue; }
                double hours = (epoch - last) / 3600.0;
                Since[w] = epoch;
                Credit(w, subject, hours, true);
            }
            foreach (CondOwner co in new List<CondOwner>(Since.Keys)) if (!seen.Contains(co)) Since.Remove(co);
        }

        /// <summary>Reading's share of the study rate (and of its drain on the mind).</summary>
        internal static double Share() { return On ? Math.Max(0.0, Math.Min(1.0, (double)School.WatchReadingRate.Value)) : 0.0; }

        /// <summary>What they would read on a watch in a long rest starting now, with their book to hand at a nav station aboard; null if nothing.</summary>
        internal static string SkipSubject(CondOwner co)
        {
            if (!On || co == null || co.ship == null) return null;
            List<CondOwner> navs = co.ship.GetCOs(new CondTrigger("RdNavs", new[] { "IsNavStation", "IsInstalled" }, new[] { "IsOff" }, null, null), true, false, false);
            foreach (CondOwner nav in navs) { string s = Subject(co, nav); if (s != null) return s; }
            return navs.Count == 0 ? Subject(co, null) : null;
        }

        /// <summary>
        /// A long rest: each hour's watchkeeper reads, at the same reduced rate, if they have their book to hand as it
        /// starts. With a long-rest plan for them, the plan's reading hours and subject are used (it stops the reading
        /// while they are frazzled, and charges the mind for it); without one, every watch hour counts.
        /// </summary>
        internal static void CreditSkip(Ship ship, int hours)
        {
            Since.Clear();
            if (!On || ship == null || hours <= 0) return;
            Dictionary<CondOwner, int> tally = new Dictionary<CondOwner, int>();
            for (int h = 0; h < hours; h++)
            {
                CondOwner w = Watchkeeping.SkipWatcher(ship, h);
                if (w == null) continue;
                int n;
                tally.TryGetValue(w, out n);
                tally[w] = n + 1;
            }
            if (tally.Count == 0) return;
            List<CondOwner> navs = ship.GetCOs(new CondTrigger("RdNavs", new[] { "IsNavStation", "IsInstalled" }, new[] { "IsOff" }, null, null), true, false, false);
            foreach (KeyValuePair<CondOwner, int> kv in tally)
            {
                string subject = null;
                int read = kv.Value;
                LongRest.Plan plan;
                if (LongRest.Plans.TryGetValue(kv.Key, out plan) && plan != null)
                {
                    subject = plan.ReadSubject;
                    read = Math.Min(read, plan.ReadHours);
                }
                else
                {
                    foreach (CondOwner nav in navs) { subject = Subject(kv.Key, nav); if (subject != null) break; }
                    if (subject == null && navs.Count == 0) subject = Subject(kv.Key, null);
                }
                if (subject == null || read <= 0) continue;
                // The mind is left to the long-rest plan, which works out the whole rest's reserves itself.
                Credit(kv.Key, subject, read, false);
                Plugin.Log.LogInfo("Study: " + kv.Key.strName + " read " + subject + " through " + read + " of " + kv.Value + " hour(s) on watch in the long rest");
            }
        }

        private static void Say(CondOwner co, string subject)
        {
            string key = co.strID + "|" + subject;
            double at;
            if (Said.TryGetValue(key, out at) && StarSystem.fEpoch - at < 3600.0 && StarSystem.fEpoch >= at) return;
            if (Said.Count > 200) Said.Clear();
            Said[key] = StarSystem.fEpoch;
            Plugin.Log.LogInfo("Study: " + co.strName + " reads " + subject + " on watch");
        }

        /// <summary>
        /// Before taking the watch: true if they have just been sent to fetch their book. Only from a locker or other
        /// container aboard, not on STUDY NONE, their STUDY focus's book first, not when frazzled, and once in thirty
        /// game minutes, so the watch is never held up by a fetch that fails.
        /// </summary>
        internal static bool FetchFirst(CondOwner co, List<CondOwner> navs)
        {
            try
            {
                if (!Able(co) || !made || co.ship == null) return false;
                if (Pending.ContainsKey(co) && co.aQueue != null) foreach (Interaction q in co.aQueue) if (q != null && q.strName == FetchIa) return true;
                double last;
                if (Tried.TryGetValue(co, out last) && StarSystem.fEpoch - last < 1800.0 && StarSystem.fEpoch >= last) return false;
                List<string> wanted = Wanted(co);
                if (wanted.Count == 0) return false;
                // A STUDY subject on the routine sheet: its book first, if there is one to fetch; then as the list goes.
                string focus = Routine.Target(co);
                List<List<string>> rounds = new List<List<string>>();
                if (focus != null) rounds.Add(new List<string> { focus });
                rounds.Add(wanted);
                foreach (List<string> round in rounds)
                {
                    foreach (string s in round)
                        foreach (CondOwner nav in navs) if (ToHand(co, s, nav) != null) return false;      // already has something to read
                    if (Fetch(co, round)) return true;
                    if (round.Count == 1 && round[0] == focus && round != wanted)
                        Routine.Unable(co, "fetch|" + focus, "STUDY " + Routine.Label(Routine.StudyCol, focus) + ": no book for it to fetch for the watch; the mod's own choice this time");
                }
                Tried[co] = StarSystem.fEpoch;
            }
            catch (Exception e) { Plugin.Once("Fetching a book for the watch failed", e); }
            return false;
        }

        private static readonly List<CondOwner> One = new List<CondOwner>();

        /// <summary>Somewhere about them to put it right now (hands, pockets, a bag), by the game's own check.</summary>
        private static bool CanCarry(CondOwner co, CondOwner item)
        {
            One.Clear();
            One.Add(item);
            try { return co.CanTakeItemsSimulated(One); }
            catch (Exception) { return true; }           // unsure: try, as before
            finally { One.Clear(); }
        }

        /// <summary>Sends them to fetch the first free book for one of these subjects from a locker aboard; true if they went.</summary>
        private static bool Fetch(CondOwner co, List<string> wanted)
        {
            foreach (string s in wanted)
                foreach (CondOwner b in co.ship.GetCOs(Books(), true, false, false))
                {
                    if (!IsBook(b) || !b.HasCond("IsStudyMaterial" + s) || Duties.HeldByOther(b, co)) continue;
                    CondOwner box = b.objCOParent;
                    if (box == null || box.objContainer == null || box.tf == null || box.HasCond("IsHuman") || Furnace.Holds(b)) continue;    // only from a locker, bin or bag
                    if (b.HasCond("IsInUse") || b.GetCondAmount("IsStudyUsedShort") > 0.0) continue;                         // someone is reading it
                    // Hands and pockets full (a suit with no pockets, the bag left in a locker): no walk to fetch it.
                    if (!CanCarry(co, b)) { Plugin.Log.LogInfo("Study: " + co.strName + " has no room to carry " + b.strName + ": no book fetched for the watch"); continue; }
                    Interaction ia = DataHandler.GetInteraction(FetchIa, null, false);
                    if (ia == null) return false;
                    ia.objUs = co; ia.objThem = box;
                    Tried[co] = StarSystem.fEpoch;
                    if (!co.QueueInteraction(box, ia, false, false)) return false;
                    Pending[co] = b;
                    Plugin.Log.LogInfo("Study: " + co.strName + " fetches " + b.strName + " from " + box.strName + " to read on watch");
                    return true;
                }
            return false;
        }

        /// <summary>At the locker: the book into their hands or pockets; if it will not go, back where it was.</summary>
        internal static void Fetched(CondOwner co)
        {
            CondOwner book;
            if (co == null || !Pending.TryGetValue(co, out book)) return;
            Pending.Remove(co);
            try
            {
                if (book == null || book.bDestroyed || Duties.HeldByOther(book, co) || book.RootParent() == co) return;
                CondOwner box = book.objCOParent;
                if (book.tf != null && co.tf != null && Vector2.Distance(book.tf.position, co.tf.position) > 3f) return;
                book.RemoveFromCurrentHome(true);
                CondOwner left = co.AddCO(book, false, true, true);
                if (left != null && box != null && box.objContainer != null) box.objContainer.AddCO(left);
                Outfits.Recarry(book);
                Plugin.Log.LogInfo("Study: " + co.strName + (left == null ? " has " : " had no room for ") + book.strName);
            }
            catch (Exception e) { Plugin.Once("Taking a book from a locker failed", e); }
        }
    }

    /// <summary>One cell of the routine sheet: click to step forward through its column's choices, right-click back. Lit while its activity is what they are doing.</summary>
    internal class RoutineCell : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler
    {
        internal CondOwner Who;
        internal int Slot;          // the column: Routine.WatchCol, FitnessCol or StudyCol
        internal TMPro.TMP_Text Label;
        internal UnityEngine.UI.Image Back;
        internal static readonly List<RoutineCell> All = new List<RoutineCell>();
        private float next;

        private void OnDestroy() { All.Remove(this); }

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            try { Show(); } catch (Exception) { }
        }

        internal void Show()
        {
            if (Who == null) return;
            string value = Routine.Shown(Who, Slot);
            if (Label != null) Label.text = Routine.Label(Slot, value);
            if (Back == null) return;
            bool live = Routine.Doing(Who) == Slot;
            // As the uniform sheet: dim for the default, full for a choice; brighter still for the activity in force now.
            float f = live ? 1.6f : value == null ? 0.25f : 0.75f;
            Color c = JsonCompanyRules.clrDuty;
            Back.color = new Color(Mathf.Min(1f, c.r * f), Mathf.Min(1f, c.g * f), Mathf.Min(1f, c.b * f));
            if (Label != null) Label.fontStyle = live ? TMPro.FontStyles.Bold : TMPro.FontStyles.Normal;
        }

        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e)
        {
            if (Who == null) return;
            try
            {
                List<string> options = Routine.Cycle(Who, Slot);
                if (options.Count == 0) return;
                int at = options.IndexOf(Routine.Shown(Who, Slot));
                bool back = e != null && e.button == UnityEngine.EventSystems.PointerEventData.InputButton.Right;
                int to = at < 0 ? 0 : (at + (back ? options.Count - 1 : 1)) % options.Count;
                Routine.Set(Who, Slot, options[to]);
                foreach (RoutineCell cell in All) if (cell != null && cell.Who == Who) cell.Show();
                Plugin.Log.LogInfo("Routine: " + Who.strName + " " + Routine.Headings[Slot] + " set to " + Routine.Label(Slot, options[to]) + (options[to] == null ? " (the default)" : ""));
            }
            catch (Exception ex) { Plugin.Once("Acting on the routine sheet failed", ex); }
        }
    }

    /// <summary>The lower sheet's name cell: UNIFORM and ROUTINE side by side, the shown one lit; a click shows the other.</summary>
    internal class SheetSelector : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler
    {
        internal static bool ShowRoutine;
        internal GameObject UniformHeader, UniformList, RoutineHeader, RoutineList;
        internal TMPro.TMP_Text[] Names;

        internal void Apply()
        {
            if (UniformHeader != null) UniformHeader.SetActive(!ShowRoutine);
            if (UniformList != null) UniformList.SetActive(!ShowRoutine);
            if (RoutineHeader != null) RoutineHeader.SetActive(ShowRoutine);
            if (RoutineList != null) RoutineList.SetActive(ShowRoutine);
            string text = ShowRoutine ? "<alpha=#66>UNIFORM<alpha=#FF> <b>ROUTINE</b>" : "<b>UNIFORM</b> <alpha=#66>ROUTINE";
            if (Names != null) foreach (TMPro.TMP_Text t in Names) if (t != null) t.text = text;
        }

        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e)
        {
            ShowRoutine = !ShowRoutine;
            Apply();
        }
    }
}
