using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Ostranauts.UI.MegaToolTip;
using Ostranauts.UI.MegaToolTip.DataModules;
using Ostranauts.UI.MegaToolTip.DataModules.SubElements;
using Quartermaster.Model;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Quartermaster
{
    /// <summary>
    /// Quartermaster: racks that are kept stocked.
    /// Tell a container to "keep stocked" and it remembers the kinds of item inside it. From then
    /// on, loose items of those kinds on your ship (and on ships docked to it) get a job on the
    /// Haul duty: a crew member picks the item up, carries it to the rack and puts it inside.
    /// The game's own haul zones go on working as before, except that a kept-stocked container is
    /// no longer used as overflow for things it was not asked to hold.
    /// </summary>
    [BepInPlugin(Guid, "Quartermaster", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.quartermaster";
        public const string Version = "0.6.3";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, Docked;
        internal static ConfigEntry<float> Interval;
        internal static ConfigEntry<int> MostJobs, Load;
        internal static ConfigEntry<float> GatherShare, GatherLeast, GatherMost;
        internal static ConfigEntry<bool> DropFinished, CancelStacks, TrashToFurnace, KeepGunsLoaded;
        internal static ConfigEntry<bool> PeekEnabled, PeekNested;
        internal static ConfigEntry<int> PeekReach, PeekLines;
        internal static ConfigEntry<float> SalvageNear;
        internal static ConfigEntry<bool> SalvageTool, CheckBins, SalvagePristine;
        internal static ConfigEntry<int> CheckReach;
        internal static ConfigEntry<bool> NearestFirst, FullLoads, SearchDocked, FindInstalled;
        internal static ConfigEntry<bool> PrimaryAirlock;
        internal static ConfigEntry<bool> Planner, KeepHaulJobs, UseBags, Reserve;
        internal static ConfigEntry<bool> MiningSides, HaulValuables, UnloadOre;
        internal static ConfigEntry<float> ValuablesMinPrice;
        internal static ConfigEntry<HaulTrace> Trace;
        internal enum Way { Auto, Always, Never }
        internal static ConfigEntry<Way> GiveWay;
        private static bool? givesWay;

        /// <summary>
        /// True when another mod is changing how crew pick or batch their work, and this one should leave that to it.
        /// Two mods reordering the same list of jobs, or each topping up the same haul trip, fight. So the two things
        /// here that change the game's own choices (nearest job first, fuller haul trips) stand down, and everything
        /// that only adds something of its own carries on. Worked out once, the first time it matters, by which time
        /// every mod has loaded.
        /// </summary>
        internal static bool GivingWay
        {
            get
            {
                if (GiveWay.Value == Way.Always) return true;
                if (GiveWay.Value == Way.Never) return false;
                if (givesWay == null) givesWay = Others();
                return givesWay.Value;
            }
        }

        private static bool Others()
        {
            List<string> found = new List<string>();
            try
            {
                // By name: the mods known to do the same job.
                foreach (BepInEx.PluginInfo info in BepInEx.Bootstrap.Chainloader.PluginInfos.Values)
                {
                    if (info == null || info.Metadata == null || info.Metadata.GUID == Guid) continue;
                    string id = ((info.Metadata.GUID ?? "") + " " + (info.Metadata.Name ?? "")).ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "").Replace(".", "");
                    if (id.Contains("smartorders") || id.Contains("smarterhauling")) found.Add(info.Metadata.Name ?? info.Metadata.GUID);
                }
                // By deed: anyone else who has patched the routines that choose and batch work, whatever they are called.
                foreach (System.Reflection.MethodBase m in Harmony.GetAllPatchedMethods())
                {
                    if (m == null || m.DeclaringType != typeof(WorkManager)) continue;
                    string n = m.Name;
                    if (n.IndexOf("Collect", StringComparison.Ordinal) < 0 && n.IndexOf("Candidate", StringComparison.Ordinal) < 0 && n.IndexOf("Claim", StringComparison.Ordinal) < 0
                        && n.IndexOf("Batch", StringComparison.Ordinal) < 0 && n.IndexOf("Sort", StringComparison.Ordinal) < 0 && n.IndexOf("Next", StringComparison.Ordinal) < 0
                        && n.IndexOf("Assign", StringComparison.Ordinal) < 0 && n.IndexOf("Pick", StringComparison.Ordinal) < 0) continue;
                    HarmonyLib.Patches patches = Harmony.GetPatchInfo(m);
                    if (patches == null) continue;
                    foreach (string owner in patches.Owners)
                        if (owner != Guid && !owner.StartsWith("com.badmojo.", StringComparison.Ordinal) && !found.Contains(owner)) found.Add(owner);
                }
            }
            catch (Exception e) { Log.LogWarning("Could not check for other mods that change crew work: " + e.Message); }
            if (found.Count == 0) return false;
            Log.LogInfo("Giving way to " + string.Join(", ", found.ToArray()) + ": nearest job first, fuller haul trips and planned haul trips are left to it. Everything else here carries on. "
                + "To keep them, set GiveWay to Never under Compatibility.");
            return true;
        }
        internal static ConfigEntry<KeyboardShortcut> SearchKey, SalvageKey;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true,
                "Create restocking jobs. Off: racks keep their lists but nothing is hauled to them.");
            Docked = Config.Bind("General", "Docked", true,
                "Also collect loose items from ships docked to yours, such as a wreck you are salvaging. Stations are never collected from.");
            Interval = Config.Bind("General", "Interval", 5f,
                new ConfigDescription("Seconds between looks for loose items to put away.", new AcceptableValueRange<float>(1f, 60f)));
            CheckBins = Config.Bind("Wrecks", "CheckContainers", true,
                "When a crew member walks into a compartment on a ship that is not yours, the unlocked containers in it are looked into. After that, anything in them that one of your kept-stocked containers wants is fetched like a loose item. Locked containers show nothing until unlocked. Containers on your own ships are never emptied.");
            CheckReach = Config.Bind("Wrecks", "CheckReach", 6,
                new ConfigDescription("Where there is no closed compartment to walk into (a breached hull, open space), how many tiles away a crew member can be and still look into a container they can see.", new AcceptableValueRange<int>(1, 30)));
            MostJobs = Config.Bind("General", "MostJobs", 12,
                new ConfigDescription("The most restocking jobs waiting at once. More are added as these are done.", new AcceptableValueRange<int>(1, 100)));

            Load = Config.Bind("Trips", "Load", 8,
                new ConfigDescription("The most items or stacks a crew member collects in one trip, if they can carry them. On haul trips with UseBags (under Hauling) on, single pieces gathered into one stack count once. 1 = one trip per item.", new AcceptableValueRange<int>(1, 30)));
            GatherShare = Config.Bind("Trips", "GatherShare", 0.4f,
                new ConfigDescription("How far from the first item a crew member looks for more to collect, as a share of the walk from that item to where it is going. A 100-tile carry searches 40 tiles round; a 12-tile carry, 5.", new AcceptableValueRange<float>(0f, 2f)));
            GatherLeast = Config.Bind("Trips", "GatherLeast", 3f,
                new ConfigDescription("The search never shrinks below this many tiles of walking, however short the carry.", new AcceptableValueRange<float>(0f, 100f)));
            GatherMost = Config.Bind("Trips", "GatherMost", 60f,
                new ConfigDescription("The search never grows beyond this many tiles of walking, however long the carry.", new AcceptableValueRange<float>(1f, 500f)));

            PeekEnabled = Config.Bind("Contents", "Enabled", true,
                "Point at a container to see what is in it, listed under its name beside the cursor. Only containers your selected crew member has a line of sight to.");
            PeekReach = Config.Bind("Contents", "Reach", 0,
                new ConfigDescription("How many tiles away the selected crew member can be and still see inside. 0 = any distance, as long as they can see the container.", new AcceptableValueRange<int>(0, 100)));
            PeekLines = Config.Bind("Contents", "Lines", 12,
                new ConfigDescription("The most lines listed for one container. The rest are counted.", new AcceptableValueRange<int>(3, 40)));
            PeekNested = Config.Bind("Contents", "Nested", true,
                "Also list what is inside a bag, box or toolkit that is in the container, one level down.");

            FullLoads = Config.Bind("Trips", "FullLoads", true,
                "On the game's own hauling to stockpile zones, keep adding nearby items to a trip until hands, pockets and any dolly are full, looking further the longer the carry is, and into other rooms. Off: the game's limit of the same room and eight tiles.");
            SearchKey = Config.Bind("Search", "Key", new KeyboardShortcut(KeyCode.F, KeyCode.LeftControl),
                "Opens and closes the item search box.");
            SearchDocked = Config.Bind("Search", "Docked", false,
                "The search box starts with docked ships included. It can be switched in the box either way.");
            FindInstalled = Config.Bind("Find", "InstalledEquipment", true,
                "The search box has a \"fitted equipment too\" tick, off each time the box opens: ticked, it also finds things installed aboard (signal boxes, alarms, pumps, lockers, beds, doors and the like), marked as installed, and walls, floors and conduits when their own name is typed, one line per kind. Off here: no tick, only things you can pick up.");
            GiveWay = Config.Bind("Compatibility", "GiveWay", Way.Auto,
                "Auto: if another mod changes how crew pick or batch their work (Smart Orders, Smarter Hauling, or anything that patches the same routines), nearest job first and fuller haul trips are left to it; the log says so. Always: leave them to others regardless. Never: keep them on.");
            NearestFirst = Config.Bind("Jobs", "NearestFirst", true,
                "Within each duty, crew take the job that is the shortest walk away; jobs that were tried and could not be done come after the rest. Off: the game's own order, which is the order the jobs were created in.");
            SalvageTool = Config.Bind("Salvage", "Tool", true,
                "Adds a Salvage tool (SALV) to the PDA's job tools: paint it like Uninstall, and each thing is uninstalled and then hauled.");
            SalvagePristine = Config.Bind("Salvage", "PristineChoice", false,
                "Adds a fourth choice to Salvage Parts on an ordered build: Pristine, which takes only parts the game itself calls pristine. Off by default, since few parts on a wreck are.");
            SalvageKey = Config.Bind("Salvage", "Key", new KeyboardShortcut(KeyCode.U, KeyCode.LeftControl),
                "Picks up the Salvage tool without opening the PDA, then steps through what it marks: equipment, conduits, everything, and put down. The mode is written under the cursor.");
            PrimaryAirlock = Config.Bind("Airlocks", "PrimaryRemovable", true,
                "The Primary Exterior Airlock can be uninstalled and installed again, like the secondary, as long as its ship keeps another exterior airlock; the last exterior airlock on a ship cannot be taken off. Off: the primary is fitted for good, as in the stock game (one already loose can still be installed). Read when the game starts.");
            Planner = Config.Bind("Hauling", "Planner", true,
                "Haul trips to stockpile zones are planned the way picking things up really fills hands, the drag slot and bags: nothing is taken along that would not fit, or that would make the crew member drop what they are dragging, and each thing is walked to a spot of its own in the zone and put down there. Restocking trips count what fits the same way. Off: the game's own haul trips.");
            UseBags = Config.Bind("Hauling", "UseBags", true,
                "Things picked up on haul and restocking trips, and ore as it is mined, go into a bag in a hand or on the back first, while it takes them and has room; the hands and the drag slot come after. Trips are planned to fill the bag, up to the weight that would slow the crew member to half speed. In the stock game anything that can be dragged never goes in a bag. Off: hands and the drag slot first, as in the stock game.");
            Reserve = Config.Bind("Hauling", "Reserve", true,
                "Planned haul and restocking trips keep room for what is on its way: two haulers are never sent to one spot, and a rack or container is never sent more than fits. The spot is looked at again on arrival. If it is taken, the hauler goes on to the next free spot, zone or container; if there is none, the thing is set down on the nearest free deck outside the zone with its haul job left on it. A trip broken off by an order, sleep or a saved game is finished when the hauler is next idle on auto-task. Needs Planner.");
            KeepHaulJobs = Config.Bind("Hauling", "KeepHaulJobs", true,
                "Stock fault fix: a haul job let go part-way through a trip (an order, an emergency, sleep) stays a haul job. In the stock game it comes back as a plain pick-up, and the next crew member picks the thing up and keeps it. Also mends jobs saved in that state.");
            DropFinished = Config.Bind("Hauling", "DropFinished", true,
                "Stock fault fix: a haul job for something already lying in a haul zone that takes it is taken off the list when crew look for work. In the stock game it stays, red, and is tried for ever. A job stays if a more particular zone (one with categories) takes the thing too. Off: such jobs stay.");
            CancelStacks = Config.Bind("Hauling", "CancelStacks", true,
                "Stock fault fix: cancelling the jobs of a stack (the Cancel tool, or Cancel Task(s) on its menu) cancels those of every piece in it. In the stock game only the top piece's go. Off: the top piece only.");
            KeepGunsLoaded = Config.Bind("Hauling", "KeepGunsLoaded", true,
                "Keep Stocked is offered on your ships' guns and launchers. A gun set to it is kept loaded by crew on the Haul duty, from the ammunition loose or in unlocked storage aboard, kept-stocked racks included, before their other hauling: a stack at a time, whenever a whole stack has a place in it. Off: the choice is not offered and guns already set to it are left alone.");
            TrashToFurnace = Config.Bind("Hauling", "TrashToFurnace", true,
                "With a garbage furnace aboard (Able Spacer has one), crew on the Haul duty take loose rubbish on your own ships to the nearest furnace with room, after their other hauling: scrap trash, gangue, ice gangue, empty meat packaging and cigarette ends, in a haul zone or anywhere else. Nobody starts the burn; you do. Gangue sells for 2 each: turn this off to keep it, or put it on a container's Keep Stocked list. Off, or with no furnace: nothing happens.");
            Trace = Config.Bind("Hauling", "Trace", HaulTrace.Steps,
                "What is written about haul trips. Off: nothing. Trips: one line per trip in LogOutput.log, and each trip's plan and end in BepInEx\\QuartermasterHauls.jsonl. Steps: every pick-up, walk and drop in that file as well.");
            MiningSides = Config.Bind("Mining", "OtherSides", true,
                "Stock fault fix: when the place the game picks to stand by a rock face (anything mineable) cannot be walked to, or the game finds none, as it does for anyone inside a ship by an asteroid, the crew member works it from another side they can walk to, the shortest walk first. Off: the game's own pick only, and crew inside the ship cannot take mining jobs on an asteroid.");
            HaulValuables = Config.Bind("Mining", "HaulValuables", true,
                "Adds Haul Valuables to the menu of loose ore, ice, regolith and gangue on an asteroid or a derelict: everything of that sort lying there that is worth hauling gets an ordinary haul job. Off: not offered.");
            ValuablesMinPrice = Config.Bind("Mining", "ValuablesMinPrice", 50f,
                new ConfigDescription("What one piece has to be worth, at the game's base price, for Haul Valuables to take it. A stack counts by the price of one piece. At 50 every ore and water ice come, and gangue (2), loose regolith (35) and methane ice (20) stay. 0 = everything.", new AcceptableValueRange<float>(0f, 200000f)));
            UnloadOre = Config.Bind("Mining", "UnloadOre", true,
                "Crew on auto-task who mine put the ore they mined in your haul zone: before the next mining job when they have no room for another piece, and when no mining job is left for them. Needs the Haul duty. Only what they mined themselves. With no haul zone or no room in it they keep the ore and carry on. Off: they keep it, as in the stock game.");
            SalvageNear = Config.Bind("Salvage", "Near", 0.3f,
                new ConfigDescription("How much Salvage Parts favours parts close to your builds over sounder ones further off: the share of condition a part at the far end of the wreck has to make up to be picked ahead of one right beside the builds. 0 = soundest first, wherever it is. 1 = nearest first.", new AcceptableValueRange<float>(0f, 1f)));

            // Each hook is applied on its own, so that one the game no longer has (after an update)
            // costs only that part of the mod and says which.
            Harmony harmony = new Harmony(Guid);
            int failed = 0;
            foreach (Type type in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { harmony.CreateClassProcessor(type).Patch(); Patched.Add(type); }
                catch (Exception e)
                {
                    failed++;
                    Log.LogError("Part unavailable (" + type.Name + "): the game has changed under it. " + e.Message);
                }
            }
            CrewSim.OnGameFinishedLoading.AddListener(Loaded);
            Log.LogInfo("Quartermaster " + Version + " loaded" + (failed > 0 ? " with " + failed + " part(s) unavailable." : "."));
        }

        /// <summary>A save has loaded or a new game has begun, the last ship included.</summary>
        private static void Loaded()
        {
            try { Hauls.Loaded(); }
            catch (Exception e) { Once("Taking up saved haul trips failed", e); }
        }

        private float looked = -100f;

        private void OnGUI()
        {
            try { Search.Draw(); }
            catch (Exception e) { Once("Drawing the search box failed", e); }
            try { Strip.Draw(); }
            catch (Exception e) { Once("Drawing the salvage mode failed", e); }
        }

        private void Update()
        {
            try { if (SearchKey.Value.IsDown()) Search.Toggle(); }
            catch (Exception e) { Once("Reading the search key failed", e); }
            try { if (SalvageTool.Value && SalvageKey.Value.IsDown() && !CrewSim.Typing) Strip.Toggle(); }
            catch (Exception e) { Once("Reading the search key failed", e); }
            if (!Jobs.Hurry() && Time.unscaledTime - looked < Interval.Value && Time.unscaledTime >= looked) return;
            looked = Time.unscaledTime;
            try { Jobs.Look(); }
            catch (Exception e) { Once("Looking for items to put away failed", e); }
        }

        private void LateUpdate()
        {
            try { Strip.Settle(); }
            catch (Exception e) { Once("Following up a salvage order failed", e); }
            try { Scout.Tick(); }
            catch (Exception e) { Once("Looking into containers failed", e); }
            try { Hauls.Pulse(); }
            catch (Exception e) { Once("Following haul trips failed", e); }
        }

        private static readonly HashSet<string> Reported = new HashSet<string>();

        /// <summary>The hooks that went in. A part that needs another to be safe checks for it here.</summary>
        internal static readonly HashSet<Type> Patched = new HashSet<Type>();

        /// <summary>Reports a fault once per place it happens, so a broken part cannot flood the log every tick.</summary>
        internal static void Once(string what, Exception e)
        {
            if (Reported.Add(what)) Log.LogError(what + " (reported once): " + e);
        }
    }

    /// <summary>The actions the mod adds, each made from one of the game's own so it behaves like the rest.</summary>
    internal static class Actions
    {
        internal const string Keep = "ACTQmKeepStocked";    // on a container: remember what is inside
        internal const string Stop = "ACTQmStopStocking";   // on a container: forget the list
        internal const string Fetch = "ACTQmFetch";         // the job: pick a loose item up
        internal const string Trash = "ACTQmTrash";         // the job: pick loose rubbish up for a garbage furnace
        internal const string Store = "ACTQmStore";         // by hand: put what you carry in the rack
        internal const string StoreJob = "ACTQmStoreJob";   // the job's last step: the same, for whoever fetched it
        internal const string SalvageAny = "ACTQmSalvageAny";   // on an ordered build: cut parts for the builds out of a docked wreck
        internal const string Salvage75 = "ACTQmSalvage75";
        internal const string Salvage90 = "ACTQmSalvage90";
        internal const string SalvagePristine = "ACTQmSalvagePristine";
        internal const float PristineOnly = 2f;                 // in place of a least condition: only what the game calls pristine
        internal const string Strip = "ACTQmStrip";             // on something installed: uninstall it, then haul it
        internal const string Valuables = "ACTQmHaulValuables"; // on loose mining spoil: haul all of it that is worth hauling

        private static bool made, failed;

        /// <summary>One of the jobs that pick a loose thing up for a container.</summary>
        internal static bool Fetches(string name) { return name == Fetch || name == Trash; }

        /// <summary>True once the actions exist. They are made the first time they are wanted, when the game's data is loaded.</summary>
        internal static bool Ready()
        {
            if (made && DataHandler.dictInteractions != null && DataHandler.dictInteractions.ContainsKey(Fetch) && DataHandler.dictInteractions.ContainsKey(Trash) && DataHandler.dictInteractions.ContainsKey(StoreJob)) return true;
            made = false;
            if (failed) return false;
            try
            {
                JsonInteraction panel, pickup;
                if (DataHandler.dictInteractions == null) return false;
                if (!DataHandler.dictInteractions.TryGetValue("GUISensor", out panel) || panel == null) return false;
                if (!DataHandler.dictInteractions.TryGetValue("PickupItemStack", out pickup) || pickup == null) return false;

                // Walk up to a thing and do something to it, with nothing opened afterwards.
                Add(Use(panel, Keep, "Keep Stocked", "[us] [is] setting [them] to be kept stocked.",
                    "Remembers the kinds of item in this container now. Crew on Haul duty will bring loose items of those kinds back to it. A ship's gun is kept loaded from the ammunition aboard."));
                Add(Use(panel, Stop, "Stop Stocking", "[us] [is] clearing the stock list on [them].",
                    "Forgets this container's stock list. Nothing more is hauled to it."));
                Add(Use(panel, Store, "Put Away", "[us] [is] putting things away in [them].", "Puts everything you are carrying that this container stocks into it."));

                const string sourcing = "[us] [is] ordering parts for [them] cut out of the docked wreck.";
                const string what = "Looks at everything you have ordered built on this ship, counts the loose parts you already have, and orders the rest uninstalled from a docked wreck, soundest first. ";
                // Given from where the crew member stands, like the game's own "cancel task" on an
                // ordered build: a floor that is not there yet cannot be walked up to.
                JsonInteraction order;
                if (!DataHandler.dictInteractions.TryGetValue("ACTCancelTaskThem", out order) || order == null) order = panel;
                Add(Build(Use(order, SalvageAny, "Salvage Parts: Any Condition", sourcing, what + "Takes parts in any condition.")));
                Add(Build(Use(order, Salvage75, "Salvage Parts: 75%+", sourcing, what + "Takes only parts in at least 75% condition.")));
                Add(Build(Use(order, Salvage90, "Salvage Parts: 90%+", sourcing, what + "Takes only parts in at least 90% condition.")));
                Add(Build(Use(order, SalvagePristine, "Salvage Parts: Pristine", sourcing, what + "Takes only pristine parts.")));

                JsonInteraction strip = Build(Use(order, Strip, "Mark for Salvage", "[us] [is] marking [them] for salvage.",
                    "Orders this uninstalled, and hauled to your haul zone once it is loose."));
                strip.CTTestThem = "TIsInstalled";
                Add(strip);

                JsonInteraction spoil = Build(Use(order, Valuables, "Haul Valuables", "[us] [is] picking out what is worth hauling around [them].",
                    "Orders everything worth hauling among the loose ore and ice on this rock or wreck brought to your haul zone, and leaves the waste."));
                spoil.CTTestThem = "TIsLootSpawnOK";    // which things it is offered on is Spoil.Offer's business
                Add(spoil);

                // The same step for a crew member finishing a restocking trip. The game's "human only"
                // mark on an action means "only the crew member you have selected", so the menu
                // version cannot be used by anyone else. This one is on no menu, so nobody idle picks it.
                JsonInteraction job = Use(panel, StoreJob, "Put Away", "[us] [is] putting things away in [them].", "Puts fetched items into this container.");
                job.bHumanOnly = false;
                Add(job);

                // The game's own "pick up stack", as a job on the Haul duty.
                JsonInteraction fetch = pickup.Clone();
                fetch.strName = Fetch;
                fetch.strTitle = "Restock";
                fetch.strDesc = "[us] [is] fetching [them] to put away.";
                fetch.strTooltip = "Fetches a loose item for a kept-stocked container.";
                fetch.strDuty = "Haul";
                fetch.strMapIcon = "IcoHaul";
                Add(fetch);

                // And for rubbish.
                JsonInteraction trash = fetch.Clone();
                trash.strName = Trash;
                trash.strTitle = "Throw Away";
                trash.strDesc = "[us] [is] taking [them] to the garbage furnace.";
                trash.strTooltip = "Takes loose rubbish to a garbage furnace.";
                Add(trash);
                made = true;
                return true;
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Could not set up the restocking actions: " + e);
                return false;
            }
        }

        private static JsonInteraction Use(JsonInteraction panel, string name, string title, string desc, string tip)
        {
            JsonInteraction mine = panel.Clone();
            mine.strName = name;
            mine.strTitle = title;
            mine.strDesc = desc;
            mine.strTooltip = tip;
            mine.aInverse = new string[0];          // nothing opens
            mine.CTTestThem = "TIsLootSpawnOK";     // anything that is not a person or a system object
            mine.strDuty = null;
            return mine;
        }

        private static JsonInteraction Build(JsonInteraction mine)
        {
            mine.CTTestThem = "TIsPlaceholder";     // only on something ordered built
            mine.strTargetPoint = null;             // no walking: an order, not a job at the spot
            mine.fTargetPointRange = 0f;
            mine.strAnim = null;
            mine.strBubble = null;
            mine.bOpener = false;
            return mine;
        }

        /// <summary>Offers the salvage actions on an ordered build. Not saved: the game rebuilds this list on load.</summary>
        private static readonly Dictionary<string, bool> Strippable = new Dictionary<string, bool>();

        /// <summary>Offers "Salvage" on anything installed that the game has an uninstall job for.</summary>
        internal static void OfferStrip(CondOwner co)
        {
            if (co == null || co.aInteractions == null || co.strCODef == null || !Plugin.SalvageTool.Value) return;
            // Derelicts only: not on your own ships, and not on a station.
            if (!global::Quartermaster.Strip.Wreck(co.ship)) { co.aInteractions.Remove(Strip); return; }
            bool can;
            if (!Strippable.TryGetValue(co.strCODef, out can))
            {
                List<string> jobs = co.GetJobActions("Uninstall");
                can = jobs != null && jobs.Count > 0;
                Strippable[co.strCODef] = can;
            }
            if (can && co.HasCond("IsInstalled") && !co.aInteractions.Contains(Strip)) co.aInteractions.Add(Strip);
        }

        internal static void OfferSalvage(CondOwner build)
        {
            if (build == null || build.aInteractions == null) return;
            // The pristine choice comes and goes with its setting.
            bool pristine = Plugin.SalvagePristine.Value, has = build.aInteractions.Contains(SalvagePristine);
            if (pristine && !has && build.aInteractions.Contains(SalvageAny)) build.aInteractions.Add(SalvagePristine);
            else if (!pristine && has) build.aInteractions.Remove(SalvagePristine);
            if (build.aInteractions.Contains(SalvageAny)) return;
            build.aInteractions.Add(SalvageAny);
            build.aInteractions.Add(Salvage75);
            build.aInteractions.Add(Salvage90);
            if (pristine) build.aInteractions.Add(SalvagePristine);
        }

        // The game works out the [us], [is], [them] parts of every action's text once, when it loads
        // its data. An action added later has to be put through the same step or its text shows raw.
        private static readonly System.Reflection.MethodInfo Prepare =
            AccessTools.Method(typeof(DataHandler), "PrepareInflectedString", new[] { typeof(object), typeof(string) });

        private static void Add(JsonInteraction mine)
        {
            DataHandler.dictInteractions[mine.strName] = mine;
            try
            {
                if (Prepare == null) return;
                if (!string.IsNullOrEmpty(mine.strDesc)) Prepare.Invoke(null, new object[] { mine, mine.strDesc });
                if (!string.IsNullOrEmpty(mine.strTooltip)) Prepare.Invoke(null, new object[] { mine, mine.strTooltip });
            }
            catch (Exception e)
            {
                Plugin.Once("Preparing an action's text failed", e);
            }
        }

        /// <summary>The same on a ship's gun, with no "Put Away": what goes in a gun is loaded, not put away.</summary>
        internal static void OfferGun(CondOwner co, bool marked)
        {
            if (co == null || co.aInteractions == null) return;
            Set(co, Keep, true);
            Set(co, Stop, marked);
            Set(co, Store, false);
        }

        /// <summary>
        /// Offers "Keep Stocked" on a container, and "Stop Stocking" and "Put Away" on one that has a
        /// list. Not written to the save: the game rebuilds this list on load.
        /// </summary>
        internal static void Offer(CondOwner co, bool listed)
        {
            if (co == null || co.aInteractions == null) return;
            if (!co.aInteractions.Contains(Keep)) co.aInteractions.Add(Keep);
            Set(co, Stop, listed);
            Set(co, Store, listed);
        }

        /// <summary>Takes the actions off something that should not have them.</summary>
        internal static void Withdraw(CondOwner co)
        {
            if (co == null || co.aInteractions == null) return;
            co.aInteractions.Remove(Keep);
            co.aInteractions.Remove(Stop);
            co.aInteractions.Remove(Store);
        }

        private static void Set(CondOwner co, string action, bool on)
        {
            bool has = co.aInteractions.Contains(action);
            if (on && !has) co.aInteractions.Add(action);
            else if (!on && has) co.aInteractions.Remove(action);
        }
    }

    /// <summary>A container's stock list, kept on the container itself so it is saved with the game.</summary>
    internal static class Racks
    {
        private const string MapKey = "Quartermaster";
        private const string TypesKey = "strTypes";
        private const string NamesKey = "strNames";
        private static readonly char[] Bar = { '|' };
        private static readonly Dictionary<string, HashSet<string>> Parsed = new Dictionary<string, HashSet<string>>();

        // What a general-purpose store will accept, by the game's own names for it. A battery
        // charger, a missile launcher or a drink bottle also has an inside, but only for one thing.
        private static readonly HashSet<string> General = new HashSet<string>
        {
            "TIsFitContainerSolidCumbersome", "TIsFitContainerSolid", "TIsFitContainerUnlimited", "TIsFitCrate"
        };

        /// <summary>
        /// A container that can be given a list: storage you can open and put general goods in (a
        /// rack, locker, crate or fridge), standing on the ship and not carried or worn.
        /// </summary>
        internal static bool Can(CondOwner co)
        {
            if (co == null || co.objContainer == null || co.objCOParent != null || co.IsHumanOrRobot) return false;
            if (Rubbish.Furnace(co)) return false;                                                        // what goes in there is thrown away
            if (co.aInteractions == null || !co.aInteractions.Contains("Inventory")) return false;      // nothing the player can open
            if (co.HasCond("IsStorageFurniture")) return true;
            CondTrigger takes = co.objContainer.ctAllowed;
            return takes != null && General.Contains(takes.strName);
        }

        internal static HashSet<string> Types(CondOwner rack)
        {
            Dictionary<string, string> map;
            string text;
            if (rack == null || rack.mapGUIPropMaps == null) return null;
            if (!rack.mapGUIPropMaps.TryGetValue(MapKey, out map) || map == null || Rubbish.Furnace(rack)) return null;
            if (!map.TryGetValue(TypesKey, out text) || string.IsNullOrEmpty(text)) return null;
            HashSet<string> set;
            if (!Parsed.TryGetValue(text, out set))
            {
                set = new HashSet<string>(text.Split(Bar, StringSplitOptions.RemoveEmptyEntries));
                if (Parsed.Count > 500) Parsed.Clear();
                Parsed[text] = set;
            }
            return set.Count > 0 ? set : null;
        }

        internal static bool Marked(CondOwner rack)
        {
            return Types(rack) != null;
        }

        /// <summary>Whether crew bring this here: it is on the container's list, or this is a garbage furnace and it is rubbish.</summary>
        internal static bool Takes(CondOwner rack, CondOwner item)
        {
            if (rack == null || item == null || item.strCODef == null) return false;
            if (Rubbish.Furnace(rack)) return Rubbish.Open(rack) && Rubbish.Is(item);
            HashSet<string> types = Types(rack);
            return types != null && types.Contains(item.strCODef);
        }

        /// <summary>What is directly inside, one entry per kind: a toolbox counts, the tools in it do not.</summary>
        private static void Inside(CondOwner rack, List<string> types, List<string> names)
        {
            List<CondOwner> all = rack.objContainer.GetCOs(true, null);
            if (all == null) return;
            foreach (CondOwner c in all)
            {
                if (c == null || c.objCOParent != rack || c.coStackHead != null || string.IsNullOrEmpty(c.strCODef)) continue;
                if (types.Contains(c.strCODef)) continue;
                types.Add(c.strCODef);
                names.Add(string.IsNullOrEmpty(c.strNameFriendly) ? c.strCODef : c.strNameFriendly);
            }
        }

        internal static void Keep(CondOwner crew, CondOwner rack)
        {
            if (Guns.Is(rack)) { Guns.Keep(crew, rack); return; }
            if (!Can(rack)) return;
            List<string> types = new List<string>(), names = new List<string>();
            Inside(rack, types, names);
            if (types.Count == 0)
            {
                Say(crew, Name(rack) + " is empty. Put one of each kind of item to keep in it, then choose Keep Stocked again.", "Badish");
                return;
            }
            if (rack.mapGUIPropMaps == null) rack.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            Dictionary<string, string> map;
            if (!rack.mapGUIPropMaps.TryGetValue(MapKey, out map) || map == null)
            {
                map = new Dictionary<string, string>();
                rack.mapGUIPropMaps[MapKey] = map;
            }
            map[TypesKey] = string.Join("|", types.ToArray());
            map[NamesKey] = string.Join(", ", names.ToArray());
            Say(crew, Name(rack) + " will be kept stocked with: " + map[NamesKey] + ".", "Neutral");
            Jobs.Soon();
        }

        internal static void Stop(CondOwner crew, CondOwner rack)
        {
            if (rack == null || rack.mapGUIPropMaps == null) return;
            bool had = rack.mapGUIPropMaps.Remove(MapKey);
            Say(crew, had ? Name(rack) + " is no longer kept stocked." : Name(rack) + " had no stock list.", "Neutral");
        }

        /// <summary>The list as the player wrote it: friendly names, for showing.</summary>
        internal static string Names(CondOwner rack)
        {
            Dictionary<string, string> map;
            string text;
            if (rack == null || rack.mapGUIPropMaps == null || !rack.mapGUIPropMaps.TryGetValue(MapKey, out map) || map == null) return null;
            return map.TryGetValue(NamesKey, out text) ? text : null;
        }

        /// <summary>The listed kinds this container has none of, by the names the player saw.</summary>
        internal static void Lacking(CondOwner rack, HashSet<string> present, List<string> lacking)
        {
            Dictionary<string, string> map;
            string types, names;
            if (rack == null || rack.mapGUIPropMaps == null || !rack.mapGUIPropMaps.TryGetValue(MapKey, out map) || map == null) return;
            if (!map.TryGetValue(TypesKey, out types) || string.IsNullOrEmpty(types)) return;
            map.TryGetValue(NamesKey, out names);
            string[] t = types.Split(Bar, StringSplitOptions.RemoveEmptyEntries);
            string[] n = (names ?? "").Split(new[] { ", " }, StringSplitOptions.None);
            for (int i = 0; i < t.Length; i++)
                if (!present.Contains(t[i])) lacking.Add(n.Length == t.Length ? n[i] : t[i]);
        }

        /// <summary>
        /// The game marks a thing handed to a job (a part for a repair, a rack waiting to be
        /// installed) as belonging to that job, and marks everything inside it too. Its search for
        /// spare parts skips anything with the mark. The mark is not always taken off the contents
        /// again, which leaves parts sitting in a container that no repair will ever use. Nothing
        /// inside a container standing on the deck belongs to a job, so the mark is cleared there.
        /// </summary>
        internal static void Unflag(CondOwner rack)
        {
            try
            {
                List<CondOwner> inside = rack.objContainer.GetCOs(true, null);
                if (inside == null) return;
                foreach (CondOwner c in inside)
                    if (c != null && c.HasCond("IsLotItem") && Stored(c, rack)) c.ZeroCondAmount("IsLotItem");
            }
            catch (Exception e)
            {
                Plugin.Once("Clearing a stale mark on a stored part failed", e);
            }
        }

        /// <summary>
        /// True if the item is simply stored: inside the container, or inside something that is,
        /// all the way up. False if anywhere on the way up it is a part delivered to a job (say a
        /// motor already handed to a damaged pump that is itself sitting in the rack). Those keep
        /// their mark; it is doing its work.
        /// </summary>
        private static bool Stored(CondOwner item, CondOwner rack)
        {
            CondOwner at = item;
            for (int i = 0; i < 12 && at != null && at != rack; i++)
            {
                CondOwner parent = at.objCOParent;
                if (parent == null) return false;                               // not in the rack at all
                if (parent.aLot != null && parent.aLot.IndexOf(at) >= 0) return false;
                at = parent;
            }
            return at == rack;
        }

        internal static string Name(CondOwner co)
        {
            return string.IsNullOrEmpty(co.strNameFriendly) ? "The container" : co.strNameFriendly;
        }

        internal static void Say(CondOwner crew, string text, string colour)
        {
            if (crew != null) crew.LogMessage(text, colour, crew.strID);
        }
    }

    /// <summary>
    /// Finds loose items that a rack wants, turns them into jobs, and finishes the job at the rack.
    /// Every item sent for is counted against the room in the rack it is meant for, so a rack with
    /// space for two is never sent five; and nothing fetched is left in a crew member's pockets.
    /// </summary>
    internal static class Jobs
    {
        // Per crew member: the items they have fetched and not yet put away, and the racks they are already walking to.
        private static readonly Dictionary<string, List<string>> Carrying = new Dictionary<string, List<string>>();
        private static readonly Dictionary<string, HashSet<string>> Heading = new Dictionary<string, HashSet<string>>();
        // Per kind of item: the racks that list it.
        private static readonly Dictionary<string, List<CondOwner>> Wanted = new Dictionary<string, List<CondOwner>>();
        // Each item sent for has its room in the rack it is meant for kept in the ledger (Hauls.Book), under no trip's name
        // until a planned trip takes it.
        // Items whose pick-up was planned as part of someone's trip (item -> who), so reaching them does not plan another.
        private static readonly Dictionary<string, string> Planned = new Dictionary<string, string>();
        // Items a crew member could not carry, and when to try them again.
        private static readonly Dictionary<string, float> Rest = new Dictionary<string, float>();

        private static readonly List<Ship> Ships = new List<Ship>();
        private static readonly List<CondOwner> Trip = new List<CondOwner>();
        private static readonly List<CondOwner> Stops = new List<CondOwner>();
        private static readonly List<CondOwner> One = new List<CondOwner>(1);
        private static readonly List<Task2> Near = new List<Task2>();
        private static readonly List<string> Scratch = new List<string>();
        private static readonly HashSet<string> Held = new HashSet<string>();
        private static readonly System.Reflection.FieldInfo Pending = AccessTools.Field(typeof(WorkManager), "dictTasks2");
        private static readonly System.Reflection.MethodInfo Reserved = AccessTools.Method(typeof(WorkManager), "IsReservedByOtherClaim");
        private static bool soon;

        /// <summary>Look again on the next frame instead of waiting out the interval.</summary>
        internal static void Soon() { soon = true; }

        internal static bool Hurry() { return soon; }

        internal static bool Resting(string id)
        {
            float until;
            if (!Rest.TryGetValue(id, out until)) return false;
            if (Time.unscaledTime < until && until - Time.unscaledTime < 120f) return true;
            Rest.Remove(id);
            return false;
        }

        /// <summary>Whether they have fetched things on them that are not yet put away.</summary>
        internal static bool Fetching(CondOwner crew)
        {
            List<string> carried;
            if (crew == null || crew.strID == null || !Carrying.TryGetValue(crew.strID, out carried)) return false;
            foreach (string id in carried) if (OnThem(crew, id) != null) return true;
            return false;
        }

        /// <summary>Whether this crew member has somewhere to carry the item right now.</summary>
        internal static bool CanCarry(CondOwner crew, CondOwner item)
        {
            if (crew == null || item == null) return false;
            One.Clear();
            One.Add(item);
            bool can = Room(crew, One);
            One.Clear();
            return can;
        }

        /// <summary>Room for these items picked up in turn: by the fill-order model with the planner on, else by the game's own check.</summary>
        private static bool Room(CondOwner crew, List<CondOwner> items)
        {
            return Plugin.Planner.Value ? Hauls.CanTake(crew, items) : crew.CanTakeItemsSimulated(items);
        }

        // ---- room in racks ----

        /// <summary>Room in the rack's own space for this item, counting what is already on its way there.</summary>
        private static bool Fits(CondOwner rack, CondOwner item)
        {
            if (rack == null || rack.objContainer == null || item == null) return false;
            List<Thing> coming = Hauls.Book.Inside(rack.strID, new[] { item.strID });       // it does not compete with itself
            if (Hauls.Reserving) return rack.objContainer.CanFit(item, false, false, false) && Loadout.Stows(Hauls.Boxed(rack), coming, Live.Item(item));
            List<CondOwner> things = new List<CondOwner>(coming.Count);
            foreach (Thing t in coming)
            {
                CondOwner co = t.Source as CondOwner;
                if (co != null && !co.bDestroyed) things.Add(co);
            }
            return rack.objContainer.CanFit(item, false, false, false, things) && Spot(rack, item);
        }

        /// <summary>
        /// A real place for the item as the rack stands: a free patch of its grid big enough, or a
        /// stack of the same thing with room on it. The game's own room check only counts free
        /// squares, and says yes to a two-square item when one square is left.
        /// </summary>
        private static bool Spot(CondOwner rack, CondOwner item)
        {
            PairXY where;
            if (rack.objContainer.CanAddSimple(item, out where)) return true;
            List<CondOwner> inside = rack.objContainer.GetCOs(true, null);
            if (inside == null) return false;
            foreach (CondOwner c in inside)
                if (c != null && c.objCOParent == rack && c.coStackHead == null && c.CanStackOnItem(item) > 0) return true;
            return false;
        }

        private static void Send(CondOwner item, CondOwner rack)
        {
            Hauls.Book.Take(new Claim { Item = item.strID, Box = rack.strID, Thing = Live.Item(item) });
        }

        private static void Arrived(CondOwner item)
        {
            if (item != null) Hauls.Book.Release("", item.strID);
        }

        /// <summary>The rack it is meant for, by id, or null.</summary>
        private static string Meant(string item)
        {
            Claim c = Hauls.Book.Of("", item);
            return c != null ? c.Box : null;
        }

        /// <summary>The rack this item is meant for if that still stands, otherwise the nearest listed rack with room. Null if there is none.</summary>
        private static CondOwner Dest(CondOwner item, CondOwner except = null)
        {
            if (item == null || string.IsNullOrEmpty(item.strCODef)) return null;
            string id = Meant(item.strID);
            CondOwner rack;
            if (id != null && DataHandler.mapCOs.TryGetValue(id, out rack) && rack != null && rack != except)
            {
                if (Racks.Takes(rack, item) && !(Rubbish.Furnace(rack) && Listed(item.strCODef)) && Fits(rack, item)) return rack;
            }
            if (!Listed(item.strCODef))
            {
                if (Rubbish.Is(item)) foreach (CondOwner furnace in Rubbish.From(At(item))) if (furnace != except && Fits(furnace, item)) return furnace;
                return null;
            }
            List<CondOwner> racks = Wanted[item.strCODef];
            CondOwner best = null;
            float bestDistance = float.MaxValue;
            Vector3 at = item.tf != null ? item.tf.position : Vector3.zero;
            foreach (CondOwner r in racks)
            {
                if (r == null || r == except || r.tf == null || !Fits(r, item)) continue;
                float d = (r.tf.position - at).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = r; }
            }
            return best;
        }

        /// <summary>Every rack that lists this, or for rubbish that none lists every furnace: the one it is meant for first, then the nearest. Room is not looked at.</summary>
        internal static List<CondOwner> RacksFor(CondOwner item)
        {
            List<CondOwner> racks, all = new List<CondOwner>();
            string meant = Meant(item.strID);
            Vector3 at = At(item);
            if (!Listed(item.strCODef))
            {
                if (!Rubbish.Is(item)) return all;
                all = Rubbish.From(at);
                int first = all.FindIndex(c => c.strID == meant);
                if (first > 0) { CondOwner c = all[first]; all.RemoveAt(first); all.Insert(0, c); }
                return all;
            }
            racks = Wanted[item.strCODef];
            Dictionary<CondOwner, float> far = new Dictionary<CondOwner, float>();
            foreach (CondOwner r in racks)
            {
                if (r == null || r.bDestroyed || r.tf == null || far.ContainsKey(r)) continue;
                HashSet<string> types = Racks.Types(r);
                if (types == null || !types.Contains(item.strCODef)) continue;      // its list has changed since the last look
                far[r] = r.strID == meant ? -1f : (r.tf.position - at).sqrMagnitude;
                all.Add(r);
            }
            all.Sort((a, b) => far[a].CompareTo(far[b]));
            return all;
        }

        /// <summary>Its pick-up is part of a trip laid out the old way (Reserve was off when it began).</summary>
        internal static bool Legacy(CondOwner crew, CondOwner item)
        {
            string who;
            return Planned.TryGetValue(item.strID, out who) && who == crew.strID;
        }

        /// <summary>No new job is made for this for a minute.</summary>
        internal static void Leave(string id) { Rest[id] = Time.unscaledTime + 60f; }

        // ---- the regular look round ----

        internal static void Look()
        {
            soon = false;
            if (CrewSim.objInstance == null || CrewSim.objInstance.workManager == null) return;
            CondOwner crew = CrewSim.GetSelectedCrew();
            Ship home = crew != null ? crew.ship : null;
            if (home == null || !Actions.Ready()) return;
            WorkManager work = CrewSim.objInstance.workManager;

            Ships.Clear();
            Ships.Add(home);
            if (Plugin.Docked.Value)
            {
                IReadOnlyList<Ship> docked = home.GetAllDockedShips();
                if (docked != null)
                    for (int i = 0; i < docked.Count; i++)
                        if (docked[i] != null && !Ships.Contains(docked[i])) Ships.Add(docked[i]);
            }

            // Every container gets the actions; the ones with a list are the racks to fill.
            CondTrigger anything = DataHandler.GetCondTrigger("TIsLootSpawnOK");
            foreach (List<CondOwner> list in Wanted.Values) list.Clear();
            Rubbish.Forget();
            Guns.Forget();
            bool any = false;
            foreach (Ship ship in Ships)
            {
                if (ship.LoadState < Ship.Loaded.Edit) continue;
                List<CondOwner> things = ship.GetCOs(anything, false, false, true);
                if (things == null) continue;
                foreach (CondOwner co in things)
                {
                    if (co != null && ship == home && co.HasCond("IsPlaceholder")) { Actions.OfferSalvage(co); continue; }
                    Actions.OfferStrip(co);
                    if (Guns.Is(co)) { Guns.Found(co); continue; }
                    if (!Racks.Can(co)) { Actions.Withdraw(co); if (Rubbish.On) Rubbish.Found(co); continue; }
                    HashSet<string> types = Racks.Types(co);
                    Actions.Offer(co, types != null);
                    if (ship.objSS == null || !ship.objSS.bIsBO) Racks.Unflag(co);     // any container of ours, listed or not
                    if (types == null) continue;
                    foreach (string type in types)
                    {
                        List<CondOwner> racks;
                        if (!Wanted.TryGetValue(type, out racks)) { racks = new List<CondOwner>(); Wanted[type] = racks; }
                        racks.Add(co);
                        any = true;
                    }
                }
            }

            Tidy(work);
            Sweep();
            if (any && Plugin.Enabled.Value) Restock(work);
            if (Rubbish.Any) Clear(work);
            Guns.Load(work);
        }

        /// <summary>
        /// Jobs for loose rubbish on the player's own ships, as long as a furnace they can be walked to has room for it. A job of
        /// any other kind on a thing, or on any piece of its stack, comes first.
        /// </summary>
        private static void Clear(WorkManager work)
        {
            int room = Plugin.MostJobs.Value;
            List<Task2> tasks = work.GetAllTasks();
            if (tasks != null) foreach (Task2 t in tasks) if (t != null && t.strInteraction == Actions.Trash) room--;
            foreach (Ship ship in Ships)
            {
                if (room <= 0) return;
                if (ship.LoadState < Ship.Loaded.Edit || (ship.objSS != null && ship.objSS.bIsBO) || !Scout.Ours(ship)) continue;
                List<CondOwner> loose = ship.GetCOs(WorkManager.CTHaul, false, false, false);
                if (loose == null) continue;
                foreach (CondOwner item in loose)
                {
                    if (room <= 0) return;
                    if (item == null || item.objCOParent != null || item.coStackHead != null || item.tf == null) continue;
                    if (string.IsNullOrEmpty(item.strCODef) || string.IsNullOrEmpty(item.strID)) continue;
                    if (!Rubbish.Is(item) || Listed(item.strCODef)) continue;
                    if (Hauls.Tasked(work, item) || Resting(item.strID) || Hauls.SetDown(item) || Rubbish.Kept(ship, item)) continue;
                    CondOwner furnace = Dest(item);
                    if (furnace == null) continue;
                    if (!work.AddTask(new Task2 { strDuty = "Haul", strInteraction = Actions.Trash, strTargetCOID = item.strID, strName = "QmTrash" + item.strID, bManual = false })) continue;
                    Send(item, furnace);
                    room--;
                }
            }
        }

        /// <summary>Jobs for what the kept-stocked containers want.</summary>
        private static void Restock(WorkManager work)
        {
            int waiting = 0;
            List<Task2> tasks = work.GetAllTasks();
            if (tasks != null)
                foreach (Task2 t in tasks)
                    if (t != null && t.strInteraction == Actions.Fetch) waiting++;
            int room = Plugin.MostJobs.Value - waiting;
            if (room <= 0) return;

            foreach (Ship ship in Ships)
            {
                if (room <= 0) break;
                if (ship.LoadState < Ship.Loaded.Edit) continue;
                if (ship.objSS != null && ship.objSS.bIsBO) continue;            // a station's floor is not ours to tidy
                List<CondOwner> loose = ship.GetCOs(WorkManager.CTHaul, false, false, false);
                if (loose == null) continue;
                foreach (CondOwner item in loose)
                {
                    if (room <= 0) break;
                    if (item == null || item.objCOParent != null || item.coStackHead != null || item.tf == null) continue;
                    if (string.IsNullOrEmpty(item.strCODef) || string.IsNullOrEmpty(item.strID)) continue;
                    if (!Wanted.ContainsKey(item.strCODef)) continue;
                    if (Racks.Marked(item)) continue;                               // a rack is not put away in a rack
                    if (work.COIDHasTasks(item.strID)) continue;                    // already someone's job, ours or the game's
                    if (Resting(item.strID) || Hauls.SetDown(item)) continue;       // just failed, or set down for want of room: give it a while
                    if (OffLimits(ship, item)) continue;
                    CondOwner rack = Dest(item);
                    if (rack == null) continue;                                     // nowhere with room, counting what is on its way
                    Task2 task = new Task2
                    {
                        strDuty = "Haul",
                        strInteraction = Actions.Fetch,
                        strTargetCOID = item.strID,
                        strName = "QmJob" + item.strID,
                        bManual = false
                    };
                    if (!work.AddTask(task)) continue;
                    Send(item, rack);
                    room--;
                }

                // What is inside containers a crew member has looked into, on a ship that is not ours.
                if (room <= 0 || !Plugin.CheckBins.Value || Scout.Ours(ship)) continue;
                foreach (CondOwner bin in Scout.Looked(ship))
                {
                    if (room <= 0) break;
                    if (bin.tf == null || bin.HasCond("IsLocked") || OffLimits(ship, bin)) continue;    // locked since: shut is shut
                    foreach (CondOwner item in bin.objContainer.GetCOs(false, null))                    // and not into a locked box inside
                    {
                        if (room <= 0) break;
                        if (item == null || item.bDestroyed || item.coStackHead != null) continue;
                        if (string.IsNullOrEmpty(item.strCODef) || string.IsNullOrEmpty(item.strID)) continue;
                        if (!Wanted.ContainsKey(item.strCODef)) continue;
                        if (item.HasCond("IsInstalled") || item.HasCond("IsSlotted") || item.HasCond("IsLotItem")) continue;
                        if (work.COIDHasTasks(item.strID) || Resting(item.strID)) continue;
                        CondOwner rack = Dest(item);
                        if (rack == null) continue;
                        Task2 task = new Task2
                        {
                            strDuty = "Haul",
                            strInteraction = Actions.Fetch,
                            strTargetCOID = item.strID,
                            strName = "QmJob" + item.strID,
                            bManual = false
                        };
                        if (!work.AddTask(task)) continue;
                        Send(item, rack);
                        room--;
                    }
                }
            }
        }

        /// <summary>A kept-stocked container lists this kind.</summary>
        private static bool Listed(string def)
        {
            List<CondOwner> racks;
            return def != null && Wanted.TryGetValue(def, out racks) && racks.Count > 0;
        }

        internal static bool Wants(CondOwner item) { return item != null && (Listed(item.strCODef) || Rubbish.Is(item)); }

        /// <summary>Where an item is: its own spot, or the container it is in.</summary>
        private static Vector3 At(CondOwner item)
        {
            if (item.objCOParent == null) return item.tf.position;
            Vector2 at = item.GetPos(null, false);
            return new Vector3(at.x, at.y, item.tf.position.z);
        }

        /// <summary>In someone's hands or pockets, as against lying loose or sitting in a container.</summary>
        private static bool OnSomeone(CondOwner item)
        {
            return Hauls.OnSomeone(item);
        }

        /// <summary>
        /// Brings the count of what is on its way to each rack back in line with the facts, and takes
        /// away jobs that no longer have anywhere to go (the rack filled, or its list changed).
        /// </summary>
        private static void Tidy(WorkManager work)
        {
            Held.Clear();
            foreach (List<string> list in Carrying.Values)
                foreach (string id in list) Held.Add(id);

            foreach (Claim c in Hauls.Book.All(""))
            {
                CondOwner item, rack;
                bool live = DataHandler.mapCOs.TryGetValue(c.Item, out item) && item != null && !item.bDestroyed
                    && DataHandler.mapCOs.TryGetValue(c.Box, out rack) && rack != null && (Racks.Marked(rack) || Rubbish.Open(rack))
                    && (Held.Contains(c.Item) || work.GetTask(c.Item, Actions.Fetch) != null || work.GetTask(c.Item, Actions.Trash) != null);
                if (!live) Hauls.Book.Release("", c.Item);
            }

            // Jobs left from before (a loaded save) or orphaned by a change: find them a rack or drop the job.
            List<Task2> tasks = work.GetAllTasks();
            if (tasks == null) return;
            foreach (Task2 task in tasks)
            {
                if (task == null || !Actions.Fetches(task.strInteraction) || Hauls.Book.For(task.strTargetCOID) != null || Hauls.Bound(task)) continue;
                CondOwner item;
                if (!DataHandler.mapCOs.TryGetValue(task.strTargetCOID, out item) || item == null) continue;
                if (OnSomeone(item)) continue;                                      // being carried: leave it to the trip
                CondOwner rack = Dest(item);
                if (rack != null) Send(item, rack);
                else work.RemoveTask(task);
            }
        }

        /// <summary>
        /// Anyone still holding fetched items with no trip under way is sent to a rack with room, or,
        /// if there is none, puts the items down where they stand. Nothing stays in a pocket.
        /// </summary>
        private static void Sweep()
        {
            Scratch.Clear();
            foreach (KeyValuePair<string, List<string>> pair in Carrying)
                if (pair.Value.Count > 0) Scratch.Add(pair.Key);
            foreach (string crewID in Scratch)
            {
                List<string> carried = Carrying[crewID];
                CondOwner crew;
                if (!DataHandler.mapCOs.TryGetValue(crewID, out crew) || crew == null || crew.bDestroyed) { carried.Clear(); continue; }
                if (Busy(crew)) continue;
                HashSet<string> heading;
                if (!Heading.TryGetValue(crewID, out heading)) { heading = new HashSet<string>(); Heading[crewID] = heading; }
                heading.Clear();
                Forget(crewID);
                for (int i = carried.Count - 1; i >= 0; i--)
                {
                    CondOwner item = OnThem(crew, carried[i]);
                    if (item == null) { carried.RemoveAt(i); continue; }
                    CondOwner rack = Dest(item);
                    if (rack != null)
                    {
                        Send(item, rack);
                        Visit(crew, rack, heading);
                        continue;
                    }
                    carried.RemoveAt(i);
                    Arrived(item);
                    crew.DropCO(item, false);
                }
            }
        }

        /// <summary>True while the crew member still has one of this mod's actions to do.</summary>
        private static bool Busy(CondOwner crew)
        {
            if (crew.aQueue == null) return false;
            for (int i = 0; i < crew.aQueue.Count; i++)
            {
                Interaction ia = crew.aQueue[i];
                if (ia != null && (Actions.Fetches(ia.strName) || ia.strName == Actions.Store || ia.strName == Actions.StoreJob)) return true;
            }
            return false;
        }

        /// <summary>The fetched item as it now is on this crew member (it may have joined a stack), or null if they no longer have it.</summary>
        private static CondOwner OnThem(CondOwner crew, string id)
        {
            CondOwner item;
            if (!DataHandler.mapCOs.TryGetValue(id, out item) || item == null || item.bDestroyed) return null;
            if (item.coStackHead != null) item = item.coStackHead;
            return item.RootParent() == crew ? item : null;
        }

        private static void Visit(CondOwner crew, CondOwner rack, HashSet<string> heading)
        {
            if (!heading.Add(rack.strID)) return;           // already on their way there
            Interaction store = DataHandler.GetInteraction(Actions.StoreJob);
            if (store != null) crew.QueueInteraction(rack, store);
        }

        /// <summary>Anything planned for this crew member's trip and never reached goes back to being an ordinary job.</summary>
        private static void Forget(string crewID)
        {
            List<string> stale = null;
            foreach (KeyValuePair<string, string> p in Planned)
                if (p.Value == crewID) (stale ?? (stale = new List<string>())).Add(p.Key);
            if (stale != null) foreach (string id in stale) Planned.Remove(id);
        }

        /// <summary>Items in a trade zone or a forbidden zone are left where they are.</summary>
        internal static bool OffLimits(Ship ship, CondOwner item)
        {
            Vector3 at = item.tf.position;
            Tile tile = ship.GetTileAtWorldCoords1(at.x, at.y, false);
            JsonZone zone = tile != null ? tile.jZone : null;
            if (zone == null || zone.aTileConds == null) return false;
            return Array.IndexOf(zone.aTileConds, "IsZoneBarter") >= 0 || Array.IndexOf(zone.aTileConds, "IsZoneForbid") >= 0;
        }

        // ---- at the item ----

        /// <summary>Whether anyone should set out for this item now: it still has a rack with room.</summary>
        internal static bool Worth(CondOwner item)
        {
            return Dest(item) != null;
        }

        /// <summary>
        /// The crew member has gone to a loose item to pick it up. Plan the rest of the trip: more
        /// loose items nearby, as many as they can carry, then each rack those items belong in.
        /// </summary>
        internal static void Fetched(CondOwner crew, CondOwner item, string action = Actions.Fetch)
        {
            if (crew == null || item == null || string.IsNullOrEmpty(crew.strID)) return;
            List<string> carried;
            if (!Carrying.TryGetValue(crew.strID, out carried)) { carried = new List<string>(); Carrying[crew.strID] = carried; }
            if (!carried.Contains(item.strID)) carried.Add(item.strID);
            string planner;
            if (Planned.TryGetValue(item.strID, out planner))
            {
                Planned.Remove(item.strID);
                if (planner == crew.strID) return;          // part of a trip already laid out
            }

            Trip.Clear();
            Stops.Clear();
            Trip.Add(item);
            if (!Room(crew, Trip))
            {
                // No free hand or pocket for it: the game will hand it over and it will fall straight back.
                // Do not walk to the rack for nothing, and leave the item alone for a while.
                carried.Remove(item.strID);
                Arrived(item);
                Rest[item.strID] = Time.unscaledTime + 60f;
                crew.LogMessage(crew.strNameFriendly + " has no free hand to fetch " + (string.IsNullOrEmpty(item.strNameFriendly) ? "that" : item.strNameFriendly) + ".", "Badish", crew.strID);
                return;
            }
            CondOwner first = Dest(item);
            if (first != null) { Send(item, first); Stops.Add(first); }
            // With no rack left for it, it stays on the carried list and the next look round has them put it down.
            // Someone with auto-task off does the one thing they were told and stops: no extra items on the trip.
            try { if (!crew.HasCond("IsAIManual")) More(crew, item, action); }
            catch (Exception e) { Plugin.Once("Planning a restocking trip failed", e); }

            HashSet<string> heading;
            if (!Heading.TryGetValue(crew.strID, out heading)) { heading = new HashSet<string>(); Heading[crew.strID] = heading; }
            foreach (CondOwner rack in Stops) Visit(crew, rack, heading);
            if (Stops.Count == 0) Soon();
        }

        /// <summary>Waiting restocking jobs near the first item, nearest first.</summary>
        /// <param name="action">Which jobs: restocking, or rubbish for a furnace.</param>
        /// <param name="bound">The rack the first item goes to: a longer carry is worth a wider look round.</param>
        internal static List<Task2> Around(CondOwner crew, CondOwner item, string action, CondOwner bound, out float reach, out float carry)
        {
            reach = 0f;
            carry = -1f;
            Near.Clear();
            if (item.tf == null || Pending == null) return Near;
            WorkManager work = CrewSim.objInstance.workManager;
            Dictionary<string, List<Task2>> pending = Pending.GetValue(work) as Dictionary<string, List<Task2>>;
            List<Task2> haul;
            if (pending == null || !pending.TryGetValue("Haul", out haul) || haul == null) return Near;

            // Walking distance from the first item: a flood over tiles that can be crossed.
            Vector3 from = At(item);
            Ship home = item.ship ?? crew.ship;
            if (home == null) return Near;
            Dictionary<long, int> steps = Salvage.Walk(home, new List<Vector2> { new Vector2(from.x, from.y) });
            Dictionary<Task2, float> walk = new Dictionary<Task2, float>();
            reach = Salvage.Gather(steps, from, bound != null && bound.tf != null ? (Vector3?)bound.tf.position : null);
            if (bound != null && bound.tf != null) carry = Salvage.Steps(steps, bound.tf.position);
            foreach (Task2 task in haul)
            {
                if (task == null || task.strInteraction != action || task.strTargetCOID == item.strID) continue;
                CondOwner other;
                if (!DataHandler.mapCOs.TryGetValue(task.strTargetCOID, out other) || other == null || other.tf == null) continue;
                if (OnSomeone(other)) continue;
                float far = Salvage.Steps(steps, At(other));
                if (far > reach) continue;                                                                       // too far to walk, or no way to it
                if (Reserved != null && (bool)Reserved.Invoke(work, new object[] { task, null })) continue;      // someone else is weighing it up
                walk[task] = far;
                Near.Add(task);
            }
            Near.Sort((a, b) => walk[a].CompareTo(walk[b]));
            return Near;
        }

        /// <summary>Adds waiting restocking jobs near the first item to this trip, nearest first, while the crew member can carry them.</summary>
        private static void More(CondOwner crew, CondOwner item, string action)
        {
            int most = Plugin.Load.Value;
            if (most <= 1) return;
            WorkManager work = CrewSim.objInstance.workManager;
            float reach, carry;
            Around(crew, item, action, Dest(item), out reach, out carry);
            foreach (Task2 task in Near)
            {
                if (Trip.Count >= most) break;
                CondOwner other = DataHandler.mapCOs[task.strTargetCOID];
                CondOwner rack = Dest(other);
                if (rack == null) continue;
                Trip.Add(other);
                if (!Room(crew, Trip)) { Trip.RemoveAt(Trip.Count - 1); continue; }
                Interaction fetch = DataHandler.GetInteraction(action);
                if (fetch == null) { Trip.RemoveAt(Trip.Count - 1); break; }
                work.ClaimBatchTask(task, fetch, other);
                Planned[other.strID] = crew.strID;
                Send(other, rack);
                crew.QueueInteraction(other, fetch);
                if (!Stops.Contains(rack)) Stops.Add(rack);
            }
        }

        // ---- at the rack ----

        /// <summary>
        /// The crew member is at the rack. Move what they fetched for it into it. If they came on
        /// their own account, with nothing fetched for it, move everything they carry that it stocks.
        /// </summary>
        internal static void Stored(CondOwner crew, CondOwner rack)
        {
            if (crew == null || rack == null || rack.objContainer == null || string.IsNullOrEmpty(crew.strID)) return;
            HashSet<string> types = Racks.Types(rack);
            HashSet<string> heading;
            if (!Heading.TryGetValue(crew.strID, out heading)) { heading = new HashSet<string>(); Heading[crew.strID] = heading; }
            bool sent = heading.Remove(rack.strID);
            List<string> carried;
            if (!Carrying.TryGetValue(crew.strID, out carried)) { carried = new List<string>(); Carrying[crew.strID] = carried; }

            int moved = 0;
            for (int i = carried.Count - 1; i >= 0; i--)
            {
                CondOwner item = OnThem(crew, carried[i]);
                if (item == null) { carried.RemoveAt(i); continue; }
                if (!Racks.Takes(rack, item)) continue;                             // for another rack
                string meant = Meant(item.strID);
                if (meant != null && meant != rack.strID && heading.Contains(meant)) continue;  // they are going there next
                if (Put(crew, rack, item)) { carried.RemoveAt(i); moved++; continue; }
                // No room after all. Another rack if there is one; otherwise it is put down by the next look round.
                Arrived(item);
                CondOwner other = Dest(item, rack);
                if (other != null) { Send(item, other); Visit(crew, other, heading); }
            }

            if (!sent && types != null)
            {
                // Asked by hand: everything on them that this rack stocks.
                List<CondOwner> all = crew.GetCOsSafe(false);
                if (all != null)
                    foreach (CondOwner item in all)
                    {
                        if (item == null || item.bDestroyed || item.coStackHead != null || item == crew) continue;
                        if (string.IsNullOrEmpty(item.strCODef) || !types.Contains(item.strCODef) || item.RootParent() != crew) continue;
                        if (Put(crew, rack, item)) moved++;
                    }
                if (moved == 0) crew.LogMessage(crew.strNameFriendly + " has nothing to put away here, or there is no room.", "Neutral", crew.strID);
            }
            if (heading.Count == 0) { Forget(crew.strID); Soon(); }
        }

        /// <summary>Moves one item from the crew member into the rack. False, with the item still on them, if the rack has no room.</summary>
        private static bool Put(CondOwner crew, CondOwner rack, CondOwner item)
        {
            if (!rack.objContainer.CanFit(item, false, false, false) || !Spot(rack, item)) return false;
            Arrived(item);
            item.RemoveFromCurrentHome();
            CondOwner left = rack.AddCO(item, false, true, false);
            if (left != null) crew.DropCO(left, false);     // part of a stack did not fit: put the rest down here, in sight
            return true;
        }
    }

    /// <summary>
    /// Makes the mod's actions as soon as the game has loaded its own, which is before any save is
    /// read. A save can hold restocking jobs and crew part-way through one; if the actions do not
    /// exist yet when it loads, the game drops those as unknown.
    /// </summary>
    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    internal static class ActionsEarly
    {
        private static void Postfix()
        {
            try { Actions.Ready(); }
            catch (Exception e) { Plugin.Once("Setting up the actions at load failed", e); }
        }
    }

    /// <summary>
    /// The Primary Exterior Airlock comes out and goes back in, as the Secondary Exterior Airlock always could:
    /// uninstall it to a loose airlock, carry it, and install it somewhere else, at a new bow say. The game fits the
    /// primary for good: it has no loose form and no install or uninstall job. Everything here is made at load from
    /// the secondary's own definitions, renamed, so the primary comes out and goes in the way the secondary does (same
    /// tools, same times, same rules for where it fits), and the game turns the jobs into actions as it does its own.
    /// The last exterior airlock on a ship cannot be taken off, so a ship always has somewhere to dock.
    /// </summary>
    internal static class Airlocks
    {
        // Not "ItmDockSys02ClosedLoose": the game draws ship outlines (floor plans, nav icons) with an airlock's
        // shape wherever an item's name contains "ItmDockSys02Closed" or "ItmDockSys02Open", loose or not.
        internal const string Closed = "ItmDockSys02Closed", Open = "ItmDockSys02Open", Loose = "ItmDockSys02Loose";
        private const string LikeLoose = "ItmDockSys03ClosedLoose";
        private const string Ours = "DockSys02", Theirs = "DockSys03", TypeB = "IsTypeB";

        // The secondary's jobs these are made from: put a loose one in; take one out, shut or open.
        private static readonly string[] InstallJobs = { "DockSys03ClosedInstall" };
        private static readonly string[] UninstallJobs = { "DockSys03ClosedUninstall", "DockSys03OpenUninstall" };
        // The secondary's tests those jobs use: fitted and free to come out; loose and ready to go in.
        private static readonly string[] Tests = { "TIsDockSys03Installed", "TIsDockSys03Uninstalled" };

        /// <summary>The end of the game's refusal, after "Target is".</summary>
        internal const string LastOne = "the ship's last exterior airlock";

        /// <summary>The actions that take a fitted exterior airlock off its ship (uninstall, dismantle, scrap): the order and the work.</summary>
        internal static readonly HashSet<string> Removals = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// The uninstall job's progress limit, by kind of fitted primary airlock: the limit's name and amount. A primary
        /// airlock already in a save has no such limit, and the game counts a job with no limit as finished the moment it
        /// looks, which would uninstall it on the spot.
        /// </summary>
        internal static readonly Dictionary<string, KeyValuePair<string, double>> Limits = new Dictionary<string, KeyValuePair<string, double>>(StringComparer.Ordinal);

        /// <summary>Whether the game's place rules for the primary were swapped for the secondary's.</summary>
        internal static bool SamePlacing;

        private static JsonCondOwner made;

        /// <summary>Makes it all once the game has read its data, before it turns its jobs into actions. Data only: the game's loading thread.</summary>
        internal static void Ready()
        {
            if (DataHandler.dictCOs == null || DataHandler.dictItemDefs == null || DataHandler.dictInstallables == null
                || DataHandler.dictCTs == null || DataHandler.dictLoot == null) return;
            JsonCondOwner have;
            if (made != null && DataHandler.dictCOs.TryGetValue(Loose, out have) && ReferenceEquals(have, made)) return;
            // Taking the primary out is safe only with both guards in: the limit for airlocks from old saves, and the last-airlock rule.
            bool removable = Plugin.PrimaryAirlock.Value;
            if (removable && (!Plugin.Patched.Contains(typeof(AirlockLimit)) || !Plugin.Patched.Contains(typeof(AirlockLastOne))))
            {
                removable = false;
                Plugin.Log.LogError("The Primary Exterior Airlock stays fitted: a hook it needs is unavailable (see above).");
            }
            string why = Define(DataHandler.dictCOs, DataHandler.dictItemDefs, DataHandler.dictInstallables, DataHandler.dictCTs, DataHandler.dictLoot, removable);
            if (why != null) { Plugin.Log.LogWarning("Primary airlock left as the game has it: " + why); return; }
            made = DataHandler.dictCOs[Loose];
            Plugin.Log.LogInfo((removable ? "The Primary Exterior Airlock can be uninstalled and installed" : "PrimaryRemovable is off: the Primary Exterior Airlock stays fitted; a loose one can be installed")
                + (SamePlacing ? ", and fits where the secondary does." : ". It keeps the game's own place rules: the secondary's did not match it."));
        }

        /// <summary>
        /// Makes the loose primary airlock, the two tests its jobs use and the jobs, from the secondary's, in the
        /// dictionaries given (the game's, or a test's). Without <paramref name="removable"/> only the loose airlock
        /// and its install job are made, so one already loose is not stranded. Null when done; otherwise why nothing
        /// was changed.
        /// </summary>
        internal static string Define(Dictionary<string, JsonCondOwner> cos, Dictionary<string, JsonItemDef> items, Dictionary<string, JsonInstallable> jobs,
                                      Dictionary<string, CondTrigger> cts, Dictionary<string, Loot> loot, bool removable)
        {
            Removals.Clear();
            Limits.Clear();
            SamePlacing = false;
            List<string> wanted = new List<string>(InstallJobs);
            if (removable) wanted.AddRange(UninstallJobs);

            // When the game does this itself, this part of the mod retires.
            if (cos.ContainsKey(Loose)) return "the game already has a loose primary airlock (" + Loose + "); retire this part of the mod";
            foreach (string theirs in InstallJobs)
                if (jobs.ContainsKey(Primary(theirs))) return "the game already has " + Primary(theirs) + "; retire this part of the mod";
            foreach (string theirs in UninstallJobs)
                if (jobs.ContainsKey(Primary(theirs))) return "the game already has " + Primary(theirs) + "; retire this part of the mod";

            JsonCondOwner closed, open, likeClosed, likeOpen, likeLoose;
            if (!cos.TryGetValue(Closed, out closed) || closed == null || !cos.TryGetValue(Open, out open) || open == null)
                return "the game's primary airlock (" + Closed + ", " + Open + ") is not in its data";
            if (!cos.TryGetValue(Secondary(Closed), out likeClosed) || likeClosed == null || !cos.TryGetValue(Secondary(Open), out likeOpen) || likeOpen == null
                || !cos.TryGetValue(Secondary(Loose), out likeLoose) || likeLoose == null)
                return "the game's secondary airlock is not all in its data";
            JsonItemDef likeLooseItem;
            if (likeLoose.strItemDef == null || !items.TryGetValue(likeLoose.strItemDef, out likeLooseItem) || likeLooseItem == null)
                return "the loose secondary airlock has no picture";

            // The tests: the secondary's, with its "Type B" mark turned round, and never a mooring point (marked as a dock but no airlock).
            Dictionary<string, CondTrigger> tests = new Dictionary<string, CondTrigger>(StringComparer.Ordinal);
            foreach (string theirs in Tests)
            {
                CondTrigger like;
                if (!cts.TryGetValue(theirs, out like) || like == null || like.aReqs == null || Array.IndexOf(like.aReqs, TypeB) < 0)
                    return "the secondary's test " + theirs + " is not in the game's data, or no longer asks for a secondary";
                CondTrigger mine = like.Clone();
                mine.strName = Primary(theirs);
                mine.aReqs = Array.FindAll(like.aReqs, c => c != TypeB);
                List<string> forbids = new List<string>(like.aForbids ?? new string[0]);
                foreach (string c in new[] { TypeB, "IsMooringPort" }) if (!forbids.Contains(c)) forbids.Add(c);
                mine.aForbids = forbids.ToArray();
                tests[mine.strName] = mine;
            }

            // The loose primary airlock: the loose secondary under the primary's name and description, without its
            // "Type B" mark, and with no damaged form, since the fitted primary has none.
            JsonCondOwner loose = Copy(likeLoose);
            loose.strName = Loose;
            loose.strCODef = null;
            loose.strItemDef = Loose;
            loose.strNameShort = closed.strNameShort;
            loose.strNameFriendly = Stem(closed.strNameFriendly) + State(likeLoose.strNameFriendly);
            loose.strDesc = closed.strDesc;
            loose.aStartingConds = Array.FindAll(likeLoose.aStartingConds ?? new string[0], c => c != null && !c.StartsWith(TypeB + "=", StringComparison.Ordinal));
            loose.aInteractions = (string[])(likeLoose.aInteractions ?? new string[0]).Clone();
            loose.aUpdateCommands = new string[0];
            JsonItemDef looseItem = Copy(likeLooseItem);
            looseItem.strName = Loose;
            looseItem.aSocketAdds = (string[])(likeLooseItem.aSocketAdds ?? new string[0]).Clone();
            looseItem.aSocketReqs = (string[])(likeLooseItem.aSocketReqs ?? new string[0]).Clone();
            looseItem.aSocketForbids = (string[])(likeLooseItem.aSocketForbids ?? new string[0]).Clone();

            // The jobs: the secondary's, retargeted.
            List<JsonInstallable> newJobs = new List<JsonInstallable>();
            foreach (string theirs in wanted)
            {
                JsonInstallable like;
                if (!jobs.TryGetValue(theirs, out like) || like == null) return "the secondary's job " + theirs + " is not in the game's data";
                JsonInstallable job = like.Clone();
                job.strName = Primary(like.strName);
                job.strActionCO = Primary(like.strActionCO);
                job.strStartInstall = Primary(like.strStartInstall);
                job.CTUs = Primary(like.CTUs);
                job.CTAllowUs = Primary(like.CTAllowUs);
                job.CTThem = Primary(like.CTThem);
                job.strLootOut = Primary(like.strLootOut);
                job.strFinishInteraction = Primary(like.strFinishInteraction);
                job.strInteractionName = null;
                job.aInputs = Primary(like.aInputs);
                job.aLootCOs = Primary(like.aLootCOs);
                newJobs.Add(job);
            }

            // Everything the jobs name has to exist once this is done: a name made for the primary that nothing here
            // makes means the secondary's jobs have changed shape, and copying them blind would break the game's.
            Dictionary<string, JsonCondOwner> newCos = new Dictionary<string, JsonCondOwner>(StringComparer.Ordinal) { { Loose, loose } };
            Dictionary<string, KeyValuePair<string, double>> limits = new Dictionary<string, KeyValuePair<string, double>>(StringComparer.Ordinal);
            foreach (JsonInstallable job in newJobs)
            {
                List<string> names = new List<string> { job.strActionCO, job.strStartInstall };
                if (job.aLootCOs != null) names.AddRange(job.aLootCOs);
                foreach (string n in names)
                    if (n != null && !cos.ContainsKey(n) && !newCos.ContainsKey(n)) return job.strName + " would name " + n + ", which does not exist";
                List<string> triggers = new List<string> { job.CTUs, job.CTAllowUs, job.CTThem };
                if (job.aInputs != null) foreach (string input in job.aInputs) triggers.Add(input == null ? null : input.Split('=')[0]);
                foreach (string t in triggers)
                    if (t != null && !cts.ContainsKey(t) && !tests.ContainsKey(t)) return job.strName + " would test " + t + ", which does not exist";
                if (job.strLootOut != null && !loot.ContainsKey(job.strLootOut)) return job.strName + " would give " + job.strLootOut + ", which does not exist";
                // The job's progress limit has to be on what it works on, or the game counts the job done the moment it looks.
                string limit = job.strProgressStat + "Max";
                if (job.strActionCO == Loose) { if (Line(loose.aStartingConds, limit) == null) return "the loose secondary airlock has no " + limit; continue; }
                JsonCondOwner target = cos[job.strActionCO], like;
                string line = cos.TryGetValue(Secondary(job.strActionCO), out like) && like != null ? Line(like.aStartingConds, limit) : null;
                double amount;
                if (line == null || !Amount(line, out amount) || amount <= 0) return "the secondary airlock has no " + limit + " to copy for " + job.strActionCO;
                limits[target.strName] = new KeyValuePair<string, double>(limit, amount);
            }

            // All there: put it in.
            foreach (KeyValuePair<string, CondTrigger> t in tests) cts[t.Key] = t.Value;
            cos[Loose] = loose;
            items[Loose] = looseItem;
            Loot likeSelf;
            if (loot.TryGetValue(Secondary(Loose), out likeSelf) && likeSelf != null && !loot.ContainsKey(Loose))
                loot[Loose] = new Loot { strName = Loose, strType = likeSelf.strType, aCOs = new[] { Loose + "=1.0x1" }, aLoots = new string[0] };
            foreach (JsonInstallable job in newJobs) jobs[job.strName] = job;
            foreach (KeyValuePair<string, KeyValuePair<string, double>> l in limits)
            {
                Limits[l.Key] = l.Value;
                JsonCondOwner target = cos[l.Key];
                if (Line(target.aStartingConds, l.Value.Key) != null) continue;
                List<string> conds = new List<string>(target.aStartingConds ?? new string[0]);
                conds.Add(Line(cos[Secondary(l.Key)].aStartingConds, l.Value.Key));
                target.aStartingConds = conds.ToArray();
            }

            // Where it fits: the secondary's rules. The primary's own were never used by the game (nobody places a
            // primary), and refuse the hull walls a stock ship has beside it; the two airlocks are built alike.
            JsonItemDef closedItem, likeClosedItem;
            if (closed.strItemDef != null && likeClosed.strItemDef != null
                && items.TryGetValue(closed.strItemDef, out closedItem) && closedItem != null && items.TryGetValue(likeClosed.strItemDef, out likeClosedItem) && likeClosedItem != null
                && closedItem.nCols == likeClosedItem.nCols && Same(closedItem.aSocketAdds, likeClosedItem.aSocketAdds)
                && closedItem.aSocketForbids != null && likeClosedItem.aSocketForbids != null && closedItem.aSocketForbids.Length == likeClosedItem.aSocketForbids.Length)
            {
                closedItem.aSocketForbids = (string[])likeClosedItem.aSocketForbids.Clone();
                SamePlacing = true;
            }

            // Nothing takes the last exterior airlock off a ship: the primary's uninstall, and the game's own uninstall,
            // dismantle and scrap of a secondary, fitted or damaged.
            if (removable)
                foreach (JsonInstallable ji in jobs.Values)
                {
                    if (ji == null || ji.strName == null || ji.strActionCO == null || ji.strJobType == null) continue;
                    if (!ji.strJobType.Equals("uninstall", StringComparison.OrdinalIgnoreCase) && !ji.strJobType.Equals("dismantle", StringComparison.OrdinalIgnoreCase)
                        && !ji.strJobType.Equals("scrap", StringComparison.OrdinalIgnoreCase)) continue;
                    JsonCondOwner co;
                    if (!cos.TryGetValue(ji.strActionCO, out co) || co == null || Line(co.aStartingConds, "IsDockSys") == null || Line(co.aStartingConds, "IsInstalled") == null) continue;
                    Removals.Add("ACT" + ji.strName);
                    Removals.Add("ACT" + ji.strName + "Allow");
                }
            return null;
        }

        /// <summary>True when the airlock's ship has another exterior airlock fitted (the game's own list of them, fitted ones only).</summary>
        internal static bool AnotherAboard(CondOwner airlock)
        {
            Ship ship = airlock != null ? airlock.ship : null;
            if (ship == null || ship.aDocksys == null) return true;
            foreach (CondOwner other in ship.aDocksys)
                if (other != null && other != airlock) return true;
            return false;
        }

        private static string Primary(string name) { return name == null ? null : name == LikeLoose ? Loose : name.Replace(Theirs, Ours); }
        private static string Secondary(string name) { return name == null ? null : name == Loose ? LikeLoose : name.Replace(Ours, Theirs); }

        private static string[] Primary(string[] names)
        {
            if (names == null) return null;
            string[] mine = new string[names.Length];
            for (int i = 0; i < names.Length; i++) mine[i] = Primary(names[i]);
            return mine;
        }

        private static T Copy<T>(T of) where T : class
        {
            return (T)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(of, null);
        }

        /// <summary>"Primary Exterior Airlock (Closed)" to "Primary Exterior Airlock".</summary>
        private static string Stem(string name)
        {
            if (name == null) return "";
            int at = name.IndexOf(" (", StringComparison.Ordinal);
            return at < 0 ? name : name.Substring(0, at);
        }

        /// <summary>"Secondary Exterior Airlock (Loose)" to " (Loose)".</summary>
        private static string State(string name)
        {
            if (name == null) return "";
            int at = name.IndexOf(" (", StringComparison.Ordinal);
            return at < 0 ? "" : name.Substring(at);
        }

        /// <summary>The starting condition line for a condition, such as "StatUninstallProgressMax=1.0x1000", or null.</summary>
        private static string Line(string[] conds, string cond)
        {
            if (conds == null) return null;
            foreach (string c in conds) if (c != null && c.StartsWith(cond + "=", StringComparison.Ordinal)) return c;
            return null;
        }

        /// <summary>The amount in a starting condition line: 1000 from "StatUninstallProgressMax=1.0x1000".</summary>
        private static bool Amount(string line, out double amount)
        {
            amount = 0;
            int x = line.LastIndexOf('x');
            return x >= 0 && double.TryParse(line.Substring(x + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out amount);
        }

        private static bool Same(string[] a, string[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }

    /// <summary>Makes the primary airlock's loose form and jobs once the game has read its data, before it turns jobs into actions and before any save is read.</summary>
    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    internal static class AirlocksEarly
    {
        private static void Postfix()
        {
            try { Airlocks.Ready(); }
            catch (Exception e) { Plugin.Once("Setting up the primary airlock at load failed", e); }
        }
    }

    /// <summary>
    /// The last exterior airlock on a ship cannot be uninstalled, dismantled or scrapped, so a ship always keeps
    /// somewhere to dock. Clicking the action says why: "Target is the ship's last exterior airlock".
    /// </summary>
    [HarmonyPatch(typeof(Interaction), "Triggered", new[] { typeof(CondOwner), typeof(CondOwner), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(List<string>) })]
    internal static class AirlockLastOne
    {
        private static void Postfix(Interaction __instance, CondOwner objThem, ref bool __result)
        {
            if (!__result || Airlocks.Removals.Count == 0 || __instance == null || __instance.strName == null || !Airlocks.Removals.Contains(__instance.strName)) return;
            try
            {
                if (Airlocks.AnotherAboard(objThem)) return;
                __result = false;
                __instance.AddFailReason("them", Airlocks.LastOne);
            }
            catch (Exception e) { Plugin.Once("Checking for another exterior airlock failed", e); }
        }
    }

    /// <summary>
    /// Gives a fitted primary airlock its uninstall progress limit as it is set up, when its save has none (one fitted
    /// before this mod). Without it the game would count the uninstall done the moment it looked and take every primary
    /// airlock out on load. The game does the same for a missing dismantle limit; a limit in the save replaces this one.
    /// </summary>
    [HarmonyPatch(typeof(DestCheck), "SetData")]
    internal static class AirlockLimit
    {
        private static void Postfix(DestCheck __instance, CondOwner co, bool __result)
        {
            if (!__result || co == null || co.strCODef == null || Airlocks.Limits.Count == 0) return;
            KeyValuePair<string, double> limit;
            if (!Airlocks.Limits.TryGetValue(co.strCODef, out limit) || __instance.strDamageCondMax != limit.Key || co.HasCond(limit.Key)) return;
            co.AddCondAmount(limit.Key, limit.Value);
        }
    }

    /// <summary>
    /// A search box for things aboard: type part of a name and get what there is, how many, and
    /// where (which container, who is carrying it, or loose on the deck). Clicking a line moves
    /// the camera there and marks the spot. Installed things (equipment and fittings) are found too,
    /// one line per kind, marked as installed; walls, floors and conduits only by their own name.
    /// </summary>
    internal static class Search
    {
        private sealed class Hit { public string What, Where, Line, Key; public int Count; public CondOwner At; public List<CondOwner> Places = new List<CondOwner>(); public bool Fixed, Frame; }

        /// <summary>
        /// What the search knows about one installed thing: the name it is listed under, the text it is
        /// matched against, and whether it is structure. Worked out the first time the thing is seen
        /// while the box is open, and again only if the thing changes kind or name (switched off, damaged,
        /// renamed). Forgotten when the box closes.
        /// </summary>
        private sealed class Fixture { public string Def, Name, Kind, Hay, Room; public bool Frame, Skip, RoomKnown; }
        private static readonly Dictionary<CondOwner, Fixture> Fixtures = new Dictionary<CondOwner, Fixture>();
        private static CondTrigger equipment;
        private static bool equipmentLooked;
        private static bool markFixed;
        private static CondOwner outlined;

        // Which of a line's places was shown last, so that clicking the line again steps to the next.
        private static readonly Dictionary<string, int> Turn = new Dictionary<string, int>();

        private const string Field = "QmSearchField";
        private const int Most = 150;
        private static bool open, focus, docked, fittedToo, typing;
        private static string text = "", shown;
        private static float scanned = -10f, markUntil;
        private static Rect window = new Rect(0f, 0f, 460f, 420f);
        private static Vector2 scroll;
        private static readonly List<Hit> Hits = new List<Hit>();
        private static int total;
        private static CondOwner mark, lit;
        private static float litAt = -1f;
        private static Texture2D dot;
        private static string markName;
        private static GUIStyle row, dim, flag;

        internal static void Toggle()
        {
            open = !open;
            if (open) { focus = true; docked = Plugin.SearchDocked.Value; fittedToo = false; shown = null; Turn.Clear(); Fixtures.Clear(); }
            else Close();
        }

        private static void Close()
        {
            open = false;
            Fixtures.Clear();
            if (typing) { CrewSim.Typing = false; typing = false; }
        }

        internal static void Draw()
        {
            if (CrewSim.objInstance == null) { if (open) Close(); return; }
            Marker();
            if (!open) return;
            if (row == null)
            {
                row = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, wordWrap = false, richText = true };
                dim = new GUIStyle(GUI.skin.label) { richText = true };
                flag = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            }
            float scale = Mathf.Max(1f, Screen.height / 1080f);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            if (window.x == 0f && window.y == 0f) { window.x = Screen.width / scale - window.width - 30f; window.y = 90f; }
            window = GUILayout.Window(0x516D53, window, Body, "Find aboard  (" + Plugin.SearchKey.Value + " closes)");
            GUI.matrix = old;
            // Clicks on the box are not also clicks on the ship behind it.
            Vector2 mouse = new Vector2(Input.mousePosition.x / scale, (Screen.height - Input.mousePosition.y) / scale);
            if (window.Contains(mouse) && (Input.GetMouseButton(0) || Input.GetMouseButton(1))) Input.ResetInputAxes();
        }

        private static void Body(int id)
        {
            if (GUI.Button(new Rect(window.width - 26f, 2f, 22f, 17f), "X")) { Close(); return; }
            GUILayout.BeginHorizontal();
            GUI.SetNextControlName(Field);
            text = GUILayout.TextField(text ?? "", 60, GUILayout.MinWidth(250f));
            bool both = GUILayout.Toggle(docked, " docked ships too", GUILayout.Width(140f));
            GUILayout.EndHorizontal();
            // Installed equipment is asked for, like docked ships: a second tick under the first, off each time the box opens.
            bool withFitted = fittedToo;
            if (Plugin.FindInstalled.Value)
            {
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                withFitted = GUILayout.Toggle(fittedToo, " fitted equipment too", GUILayout.Width(140f));
                GUILayout.EndHorizontal();
            }
            if (focus) { GUI.FocusControl(Field); focus = false; }
            // While the cursor is in the box, the game must not read the letters as its own keys.
            bool now = GUI.GetNameOfFocusedControl() == Field;
            if (now != typing) { CrewSim.Typing = now; typing = now; }

            if (both != docked) { docked = both; shown = null; }
            if (withFitted != fittedToo) { fittedToo = withFitted; shown = null; }
            if (text != shown || Time.unscaledTime - scanned > 3f) Scan();

            if (text.Trim().Length < 2) GUILayout.Label("<color=#9FB4C0>Type two letters or more of a name.</color>", dim);
            else if (Hits.Count == 0) GUILayout.Label("<color=#9FB4C0>Nothing aboard by that name.</color>", dim);
            else
            {
                scroll = GUILayout.BeginScrollView(scroll);
                foreach (Hit h in Hits)
                    if (GUILayout.Button(h.Line, row)) Point(h);
                if (total > Hits.Count) GUILayout.Label("<color=#9FB4C0>" + (total - Hits.Count) + " more lines. Narrow the search.</color>", dim);
                GUILayout.EndScrollView();
            }
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 22f));
        }

        private static void Scan()
        {
            shown = text;
            scanned = Time.unscaledTime;
            Hits.Clear();
            total = 0;
            string[] terms = (text ?? "").ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if ((text ?? "").Trim().Length < 2) return;
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew == null || crew.ship == null) return;
            Dictionary<string, Hit> found = new Dictionary<string, Hit>();
            bool fitted = Plugin.FindInstalled.Value && fittedToo;
            foreach (CondOwner co in crew.ship.GetCOs(null, true, docked, true))
            {
                if (co == null || co.tf == null) continue;
                if (co.coStackHead != null) continue;               // one of a stack: the stack's top item counts for all of it
                if (co.HasCond("IsHuman") || co.HasCond("IsRobot") || co.HasCond("IsSystem") || co.HasCond("IsPlaceholder") || co.HasCond("IsRoom")) continue;
                if (co.HasCond("IsInstalled"))
                {
                    if (fitted && co.objCOParent == null) Fitted(co, crew.ship, terms, found);
                    continue;
                }
                string what = co.FriendlyName;
                if (string.IsNullOrEmpty(what)) what = co.strCODef;
                if (string.IsNullOrEmpty(what)) continue;
                CondOwner holder = co.objCOParent != null ? co.RootParent() : null;
                string where = holder == null || holder == co ? "loose on the deck"
                    : holder.HasCond("IsHuman") || holder.HasCond("IsRobot") ? "carried by " + holder.strName
                    : "in " + (string.IsNullOrEmpty(holder.ShortName) ? holder.FriendlyName : holder.ShortName);
                Ship ship = (holder ?? co).ship;
                if (ship != null && ship != crew.ship) where += "  [" + ship.strRegID + "]";
                string hay = (what + " " + co.strCODef + " " + where).ToLowerInvariant();
                bool match = true;
                foreach (string t in terms) if (hay.IndexOf(t, StringComparison.Ordinal) < 0) { match = false; break; }
                if (!match) continue;
                CondOwner at = holder ?? co;
                // Loose things of a kind are one line; things in a holder are one line per holder.
                string key = what + "|" + where + "|" + (holder != null ? holder.strID : "");
                Hit h;
                if (!found.TryGetValue(key, out h)) { h = new Hit { What = what, Where = where, At = at, Key = key }; found[key] = h; }
                h.Count += Math.Max(1, co.StackCount);
                if (!h.Places.Contains(at)) h.Places.Add(at);
            }
            List<Hit> all = new List<Hit>(found.Values);
            all.Sort((a, b) => { int c = string.Compare(a.What, b.What, StringComparison.OrdinalIgnoreCase); return c != 0 ? c : b.Count.CompareTo(a.Count); });
            total = all.Count;
            for (int i = 0; i < all.Count && i < Most; i++)
            {
                Hit h = all[i];
                if (h.Fixed)
                {
                    // Top to bottom, left to right, so that clicking steps across the ship in an order that stays put.
                    h.Places.Sort((a, b) => { int c = b.tf.position.y.CompareTo(a.tf.position.y); return c != 0 ? c : a.tf.position.x.CompareTo(b.tf.position.x); });
                    string room = h.Frame ? null : OneRoom(h.Places);
                    h.Line = h.Count + " x <color=#E8C77A>" + h.What + "</color>   <color=#9FB4C0>" + h.Where + (room != null ? ", " + room : "")
                        + (h.Places.Count > 1 && room == null ? ", " + h.Places.Count + " places" : "") + "</color>";
                }
                else h.Line = h.Count + " x " + h.What + "   <color=#9FB4C0>" + h.Where + (h.Places.Count > 1 ? ", " + h.Places.Count + " places" : "") + "</color>";
                Hits.Add(h);
            }
        }

        /// <summary>
        /// One installed thing, added to the lines if it matches. Equipment is matched by its name, its short
        /// name, its stock names (if it has been renamed) and "installed", and grouped by kind on each ship.
        /// Structure is matched by its names only, so it shows up only when asked for by name.
        /// </summary>
        private static void Fitted(CondOwner co, Ship home, string[] terms, Dictionary<string, Hit> found)
        {
            Fixture f = Describe(co);
            if (f == null || f.Skip) return;
            Ship ship = co.ship;
            string reg = ship != null && ship != home ? "  [" + ship.strRegID + "]" : "";
            string where = (f.Frame ? "installed structure" : "installed") + reg;
            string hay = f.Frame ? f.Hay : f.Hay + " installed" + reg.ToLowerInvariant();
            foreach (string t in terms) if (hay.IndexOf(t, StringComparison.Ordinal) < 0) return;
            string key = (f.Frame ? "frame|" : "fitted|") + f.Kind + "|" + (ship != null ? ship.strRegID : "");
            Hit h;
            if (!found.TryGetValue(key, out h)) { h = new Hit { What = f.Kind, Where = where, At = co, Key = key, Fixed = true, Frame = f.Frame }; found[key] = h; }
            h.Count++;
            h.Places.Add(co);
        }

        /// <summary>The search's notes on an installed thing, from the box's memory if nothing about it has changed.</summary>
        private static Fixture Describe(CondOwner co)
        {
            string def = co.strCODef, name = co.FriendlyName;
            Fixture f;
            if (Fixtures.TryGetValue(co, out f) && f.Def == def && f.Name == name) return f;
            f = new Fixture { Def = def, Name = name };
            Fixtures[co] = f;
            // Parts with no name of their own (hull struts and the like) are nothing anyone looks for.
            if (string.IsNullOrEmpty(co.strNameFriendly)) { f.Skip = true; return f; }
            string stock = null, stockShort = null;
            try { stock = DataHandler.GetCOFriendlyName(co.strName); stockShort = DataHandler.GetCOShortName(co.strName); }
            catch (Exception) { }
            bool renamed = !string.IsNullOrEmpty(stock) && stock != co.strName && name != stock;
            f.Kind = renamed ? name : Plain(name);
            f.Frame = Structure(co);
            f.Hay = (name + " " + co.ShortName + " " + (renamed ? stock + " " + stockShort : "") + " " + def).ToLowerInvariant();
            return f;
        }

        /// <summary>
        /// The name to list an installed thing under: its name without the passing state the game writes in
        /// brackets ("(On)", "(Closed, Locked)"), so that a signal box that is on and one that is off are one line.
        /// Damage is kept, as "(damaged)": a broken one is worth telling apart.
        /// </summary>
        private static string Plain(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            System.Text.StringBuilder sb = new System.Text.StringBuilder(name.Length);
            bool damaged = false;
            int depth = 0, from = 0;
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (c == '(') { if (depth++ == 0) from = i; continue; }
                if (c == ')' && depth > 0)
                {
                    if (--depth == 0 && name.Substring(from, i - from).IndexOf("damage", StringComparison.OrdinalIgnoreCase) >= 0) damaged = true;
                    continue;
                }
                if (depth == 0) sb.Append(c);
            }
            if (depth > 0) return name;                         // unbalanced brackets: leave the name as the game wrote it
            string plain = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), @"\s+", " ").Replace(" :", ":").Replace(" ,", ",").Trim();
            if (plain.Length == 0) return name;
            return damaged ? plain + " (damaged)" : plain;
        }

        /// <summary>
        /// Whether an installed thing is structure rather than equipment. The game's own answer is the PDA's
        /// "installed equipment" filter, which leaves out walls, floor tiles and power conduits. Two kinds of
        /// thing it leaves out are equipment all the same: a container built as a floor tile (a subfloor bin,
        /// a storage bay), and anything with a panel of its own (a reactor in battery mode).
        /// </summary>
        private static bool Structure(CondOwner co)
        {
            if (co.HasCond("IsContainer")) return false;
            if (co.mapGUIPropMaps != null && co.mapGUIPropMaps.Count > 0) return false;
            if (!equipmentLooked)
            {
                equipmentLooked = true;
                try { equipment = DataHandler.GetCondTrigger("TIsInstalledEquipment"); }
                catch (Exception) { equipment = null; }
                if (equipment != null && equipment.strName != "TIsInstalledEquipment") equipment = null;      // the game hands back a blank test for a name it does not know
            }
            if (equipment != null)
            {
                try { return !equipment.Triggered(co, null, false); }
                catch (Exception e) { Plugin.Once("Telling equipment from structure failed", e); equipment = null; }
            }
            return co.HasCond("IsWall") || co.HasCond("IsFloorGrate") || co.HasCond("IsPowerConduit");
        }

        /// <summary>The kind of room an installed thing is in, as the game names it (Bridge, Galley...), or null for an ordinary compartment.</summary>
        private static string RoomOf(CondOwner co)
        {
            Fixture f;
            if (!Fixtures.TryGetValue(co, out f)) f = null;
            if (f != null && f.RoomKnown) return f.Room;
            string name = null;
            try
            {
                Ship ship = co.ship;
                Room room = ship != null && co.tf != null ? ship.GetRoomAtWorldCoords1(co.tf.position, false) : null;
                Ostranauts.Ships.Rooms.RoomSpec spec = room != null ? room.GetRoomSpec() : null;
                if (spec != null && !spec.IsBlank && !string.IsNullOrEmpty(spec.strNameFriendly)) name = spec.strNameFriendly;
            }
            catch (Exception) { name = null; }
            if (f != null) { f.Room = name; f.RoomKnown = true; }
            return name;
        }

        /// <summary>The room every place on a line is in, if they are all in the same named one.</summary>
        private static string OneRoom(List<CondOwner> places)
        {
            string one = null;
            foreach (CondOwner co in places)
            {
                string r = RoomOf(co);
                if (r == null || (one != null && r != one)) return null;
                one = r;
            }
            return one;
        }

        private static void Point(Hit h)
        {
            if (h == null) return;
            // Several places on one line: each click goes to the next, and round again.
            List<CondOwner> places = h.Places.FindAll(x => x != null && x.tf != null);
            if (places.Count == 0) return;
            int last;
            int next = Turn.TryGetValue(h.Key, out last) ? (last + 1) % places.Count : 0;
            Turn[h.Key] = next;
            mark = places[next];
            markFixed = h.Fixed;
            markName = h.What + (places.Count > 1 ? "  (" + (next + 1) + " of " + places.Count + ")" : "");
            if (h.Fixed && !h.Frame) { string room = RoomOf(mark); if (room != null) markName += "  -  " + room; }
            markUntil = Time.unscaledTime + 12f;
            try { CrewSim.objInstance.CamCenter(mark); }
            catch (Exception e) { Plugin.Once("Moving the camera to a find failed", e); }
        }

        /// <summary>The game's own highlight, pulsed on the thing pointed at. Set only when it changes; cleared when the marker goes.</summary>
        private static void Glow(CondOwner co, float amount)
        {
            if (lit != null && lit != co) { try { lit.SetHighlight(0f); } catch (Exception) { } lit = null; litAt = -1f; }
            if (co == null || Mathf.Approximately(amount, litAt)) return;
            try { co.SetHighlight(amount); lit = amount > 0f ? co : null; litAt = amount; }
            catch (Exception e) { Plugin.Once("Highlighting a find failed", e); }
        }

        /// <summary>
        /// For an installed thing, the outline the game draws round an objective's target, which shows through
        /// the dark of rooms the crew cannot see into. Taken off again when the marker goes. Only a thing on the
        /// ordinary layer is touched, so one the game has highlighted itself, or a ship drawn off screen, is left alone.
        /// </summary>
        private static void Outline(CondOwner co)
        {
            if (outlined == co) return;
            if (outlined != null)
            {
                try { if (!outlined.bDestroyed && outlined.HighlightObjective) outlined.HighlightObjective = false; }
                catch (Exception) { }
            }
            outlined = null;
            if (co == null || co.bDestroyed) return;
            try
            {
                if (co.gameObject.layer != LayerMask.NameToLayer("Default")) return;
                co.HighlightObjective = true;
                outlined = co;
            }
            catch (Exception e) { Plugin.Once("Outlining a find failed", e); }
        }

        /// <summary>For a few seconds: corner brackets round the thing last pointed at, the game's highlight pulsing on it, and its name above.</summary>
        private static void Marker()
        {
            if (mark == null || mark.tf == null || Time.unscaledTime > markUntil) { Glow(null, 0f); Outline(null); mark = null; return; }
            Camera cam = CrewSim.objInstance.camMain != null ? CrewSim.objInstance.camMain : Camera.main;
            if (cam == null) return;
            if (flag == null) flag = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            flag.wordWrap = false;
            if (dot == null) { dot = new Texture2D(1, 1); dot.SetPixel(0, 0, Color.white); dot.Apply(); }
            bool blink = (int)(Time.unscaledTime * 3f) % 2 == 0;
            Glow(mark, blink ? 1f : 0.35f);
            Outline(markFixed ? mark : null);
            // The thing's outline on screen: its drawn bounds if it has them, else one tile about its position.
            // An installed thing's own picture comes first: a light's glow, drawn by a child, is far bigger than the light.
            Vector3 lo = mark.tf.position - new Vector3(0.5f, 0.5f, 0f), hi = mark.tf.position + new Vector3(0.5f, 0.5f, 0f);
            Renderer drawn = markFixed ? mark.GetComponent<Renderer>() : null;
            if (drawn == null) drawn = mark.GetComponentInChildren<Renderer>();
            if (drawn != null && drawn.bounds.size.x > 0.05f) { lo = drawn.bounds.min; hi = drawn.bounds.max; }
            Vector3 a = cam.WorldToScreenPoint(lo), b = cam.WorldToScreenPoint(hi);
            if (a.z < 0f) return;
            float scale = Mathf.Max(1f, Screen.height / 1080f), pad = 6f * scale;
            float left = Mathf.Min(a.x, b.x) - pad, right = Mathf.Max(a.x, b.x) + pad, top = Screen.height - Mathf.Max(a.y, b.y) - pad, bottom = Screen.height - Mathf.Min(a.y, b.y) + pad;
            Color was = GUI.color, amber = new Color(1f, 0.77f, 0.24f);
            GUI.color = blink ? amber : Color.white;
            float t = 3f * scale, arm = Mathf.Min(14f * scale, (right - left) / 3f);
            foreach (float x in new[] { left, right - arm }) { GUI.DrawTexture(new Rect(x, top, arm, t), dot); GUI.DrawTexture(new Rect(x, bottom - t, arm, t), dot); }
            foreach (float y in new[] { top, bottom - arm }) { GUI.DrawTexture(new Rect(left, y, t, arm), dot); GUI.DrawTexture(new Rect(right - t, y, t, arm), dot); }
            // The name, sized to its text and scaled like the find window, just above the brackets.
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUIContent label = new GUIContent(markName);
            Vector2 size = flag.CalcSize(label);
            float w = size.x + 16f, h = size.y + 4f, sw = Screen.width / scale, sh = Screen.height / scale;
            float lx = Mathf.Clamp((left + right) / 2f / scale - w / 2f, 4f, sw - w - 4f), ly = top / scale - h - 4f;
            if (ly < 4f) ly = Mathf.Min(bottom / scale + 4f, sh - h - 4f);
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.DrawTexture(new Rect(lx, ly, w, h), dot);
            GUI.color = blink ? amber : Color.white;
            GUI.Box(new Rect(lx, ly, w, h), label, flag);
            GUI.color = was;
            GUI.matrix = old;
        }
    }

    /// <summary>
    /// The game's own hauling adds more items to a trip only from the same room as the first and
    /// within eight tiles of it. A hauler with a dolly, or a wreck with parts in every
    /// compartment, makes many trips with room to spare. After the game has chosen its batch,
    /// keep adding the nearest other haul jobs, further out the longer the carry is, for as long as the
    /// hauler can carry them and the zone can take them.
    /// </summary>
    [HarmonyPatch(typeof(WorkManager), "CollectBatchHaulTasks")]
    internal static class FullLoads
    {
        private static readonly System.Reflection.FieldInfo Tasks = AccessTools.Field(typeof(WorkManager), "dictTasks2");
        private static readonly System.Reflection.MethodInfo Reserved = AccessTools.Method(typeof(WorkManager), "IsReservedByOtherClaim");
        private const int Most = 30;        // the game's own ceiling on a batch

        private static void Postfix(WorkManager __instance, CondOwner coHauler, Task2 primaryHaulingTask, CondOwner primaryHaulingTarget,
            string destShipRegID, List<System.Tuple<Task2, JsonZone>> __result)
        {
            try
            {
                if (!Plugin.FullLoads.Value || !Plugin.Enabled.Value || __result == null || __result.Count >= Most || Plugin.GivingWay) return;
                if (coHauler == null || primaryHaulingTask == null || primaryHaulingTarget == null || primaryHaulingTarget.tf == null || Tasks == null) return;
                if (coHauler.HasCond("IsAIManual")) return;         // auto-task off: the one haul they were given, as the game has it
                Ship dest = CrewSim.system != null ? CrewSim.system.GetShipByRegID(destShipRegID) : null;
                if (dest == null) return;
                List<JsonZone> zones = dest.GetZones("IsZoneStockpile", coHauler, false);
                if (zones == null || zones.Count == 0) return;
                zones.Sort();
                Dictionary<string, List<Task2>> all = Tasks.GetValue(__instance) as Dictionary<string, List<Task2>>;
                List<Task2> hauls;
                if (all == null || !all.TryGetValue("Haul", out hauls) || hauls == null) return;

                JsonZone first = null;
                foreach (JsonZone z in zones)
                    if (Takes(z, primaryHaulingTarget) && dest.GetHaulDestTile(z, primaryHaulingTarget) != null) { first = z; break; }

                // What the trip already holds, by zone, so each zone's space is counted once.
                List<CondOwner> load = new List<CondOwner> { primaryHaulingTarget };
                Dictionary<JsonZone, List<CondOwner>> byZone = new Dictionary<JsonZone, List<CondOwner>>();
                if (first != null) byZone[first] = new List<CondOwner> { primaryHaulingTarget };
                HashSet<Task2> taken = new HashSet<Task2> { primaryHaulingTask };
                foreach (System.Tuple<Task2, JsonZone> got in __result)
                {
                    taken.Add(got.Item1);
                    CondOwner item;
                    if (got.Item1 == null || !DataHandler.mapCOs.TryGetValue(got.Item1.strTargetCOID, out item) || item == null) continue;
                    load.Add(item);
                    if (got.Item2 != null) { if (!byZone.ContainsKey(got.Item2)) byZone[got.Item2] = new List<CondOwner>(); byZone[got.Item2].Add(item); }
                }

                // Walking distance from the first item, not a ruler through the walls: one flood outward
                // over tiles that can be crossed, doors included. A few thousand tiles, once per trip.
                Vector2 from = primaryHaulingTarget.tf.position;
                Ship home = primaryHaulingTarget.ship ?? coHauler.ship;
                if (home == null) return;
                System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
                Dictionary<long, int> steps = Salvage.Walk(home, new List<Vector2> { from });
                clock.Stop();
                Tile drop = first != null ? dest.GetHaulDestTile(first, primaryHaulingTarget) : null;
                float reach = Salvage.Gather(steps, primaryHaulingTarget.tf.position, drop != null && drop.tf != null ? (Vector3?)drop.tf.position : null);
                List<KeyValuePair<float, Task2>> near = new List<KeyValuePair<float, Task2>>();
                foreach (Task2 t in hauls)
                {
                    if (t == null || taken.Contains(t) || t.strTargetCOID == null) continue;
                    if (Reserved != null && (bool)Reserved.Invoke(__instance, new object[] { t, null })) continue;
                    CondOwner item;
                    if (!DataHandler.mapCOs.TryGetValue(t.strTargetCOID, out item) || item == null || item.tf == null || item.ship == null) continue;
                    float d = Salvage.Steps(steps, item.tf.position);       // float.MaxValue if there is no way to it
                    if (d <= reach) near.Add(new KeyValuePair<float, Task2>(d, t));
                }
                near.Sort((a, b) => a.Key.CompareTo(b.Key));

                int added = 0;
                bool dragging = false;
                foreach (CondOwner held in load) if (Dragged(held)) dragging = true;
                if (!dragging && coHauler.compSlots != null)
                {
                    List<CondOwner> inTow = coHauler.compSlots.GetCOs("drag");
                    if (inTow != null && inTow.Count > 0) dragging = true;          // still towing something from before
                }
                foreach (KeyValuePair<float, Task2> n in near)
                {
                    if (__result.Count >= Most) break;
                    CondOwner item = DataHandler.mapCOs[n.Value.strTargetCOID];
                    JsonZone zone = null;
                    foreach (JsonZone z in zones) if (Takes(z, item)) { zone = z; break; }
                    if (zone == null) continue;
                    // Something big enough to be dragged takes the one drag slot. A second one can only be picked
                    // up by letting go of the first, and the game's own capacity check does not see that.
                    if (Dragged(item) && dragging) continue;
                    List<CondOwner> carried = new List<CondOwner>(load) { item };
                    if (!coHauler.CanTakeItemsSimulated(carried)) continue;
                    List<CondOwner> forZone;
                    List<CondOwner> inZone = byZone.TryGetValue(zone, out forZone) ? new List<CondOwner>(forZone) { item } : new List<CondOwner> { item };
                    if (!dest.CanZoneFitItems(zone, inZone)) continue;
                    load.Add(item);
                    if (Dragged(item)) dragging = true;
                    byZone[zone] = inZone;
                    __result.Add(new System.Tuple<Task2, JsonZone>(n.Value, zone));
                    added++;
                }
                if (added > 0) Plugin.Log.LogInfo("Haul trip for " + coHauler.strName + " starting with " + primaryHaulingTarget.strName + " widened by " + added + " item(s), " + load.Count + " in all" + (dragging ? " (one dragged)" : "") + ". Flood: " + steps.Count + " tiles in "
                    + clock.Elapsed.TotalMilliseconds.ToString("0.0") + " ms. Searched " + reach.ToString("0") + " tiles round.");
            }
            catch (Exception e) { Plugin.Once("Filling out a haul trip failed", e); }
        }

        private static bool Dragged(CondOwner item)
        {
            return item != null && item.mapSlotEffects != null && item.mapSlotEffects.ContainsKey("drag");
        }

        private static bool Takes(JsonZone zone, CondOwner item)
        {
            if (zone == null) return false;
            if (zone.categoryConds == null || zone.categoryConds.Length == 0) return true;
            foreach (string c in zone.categoryConds) if (item.HasCond(c)) return true;
            return false;
        }
    }

    /// <summary>
    /// The game hands a crew member the first job on a duty's list that they can do, and the list
    /// is in the order the jobs were made. With jobs spread over a ship, that is a walk from one
    /// end to the other and back for each. Put the list in walking order from where they stand:
    /// jobs given to them by name first, as the game has it, then nearest first, then those that have
    /// failed (Model.JobOrder).
    /// </summary>
    [HarmonyPatch(typeof(WorkManager), "CollectTasks")]
    internal static class NearestFirst
    {
        private sealed class Flood { public float At; public Vector3 From; public Dictionary<long, int> Steps; }
        private static readonly Dictionary<string, Flood> Floods = new Dictionary<string, Flood>();
        private const float Unreached = 100000f;

        private static void Postfix(CondOwner co, List<Task2> __result)
        {
            try
            {
                if (__result == null || __result.Count < 2) return;
                if (!Plugin.NearestFirst.Value || co == null || co.ship == null || co.tf == null || Plugin.GivingWay) { Rubbish.Last(co, __result); return; }
                Vector3 here = co.tf.position;
                Flood flood;
                if (!Floods.TryGetValue(co.strID, out flood) || Time.unscaledTime - flood.At > 2f || (flood.From - here).sqrMagnitude > 4f)
                {
                    if (Floods.Count > 64) Floods.Clear();
                    flood = new Flood { At = Time.unscaledTime, From = here, Steps = Salvage.Walk(co.ship, new List<Vector2> { new Vector2(here.x, here.y) }) };
                    Floods[co.strID] = flood;
                }
                int n = __result.Count;
                float[] far = new float[n];
                bool[] named = new bool[n], last = new bool[n], first = new bool[n];
                double[] failed = new double[n];
                Task2[] tasks = __result.ToArray();
                for (int i = 0; i < n; i++)
                {
                    Task2 t = tasks[i];
                    if (t == null) { far[i] = float.MaxValue; continue; }
                    last[i] = t.strInteraction == Actions.Trash;
                    first[i] = Guns.First(t);
                    failed[i] = t.fLastCheck;               // set only when a try fails, and saved with the job
                    if (t.GetOwnership(co.strID) == Task2.Allowed.Owned) { named[i] = true; continue; }
                    CondOwner target;
                    if (t.strTargetCOID == null || !DataHandler.mapCOs.TryGetValue(t.strTargetCOID, out target) || target == null || target.tf == null) { far[i] = float.MaxValue; continue; }
                    float steps = Salvage.Steps(flood.Steps, target.tf.position);
                    far[i] = steps < float.MaxValue ? steps : Unreached + (target.tf.position - here).magnitude;   // outside, or behind a wall: after everything walkable
                }
                int[] order = Model.JobOrder.Order(named, far, failed, last, first);
                for (int i = 0; i < n; i++) __result[i] = tasks[order[i]];
            }
            catch (Exception e) { Plugin.Once("Putting jobs in walking order failed", e); }
        }
    }

    /// <summary>
    /// Stock fault. When a crew member takes a "bring a part to this build" job, the game looks for other such jobs
    /// nearby to do on the same trip. That search assumes every job and every job's target is whole. If one is not,
    /// it fails outright, the crew member's turn is thrown away, and they try again next turn with the same result.
    /// Here the search is allowed to fail quietly: the crew member simply does the one job, and the log says what
    /// was broken.
    /// </summary>
    [HarmonyPatch(typeof(WorkManager), "CollectBatchFeedTasks")]
    internal static class FeedGuard
    {
        private static readonly System.Reflection.FieldInfo ByCO = AccessTools.Field(typeof(WorkManager), "dictTasks2ByCOID");
        private static float said = -100f;

        private static Exception Finalizer(Exception __exception, WorkManager __instance, CondOwner coHauler, Task2 primaryTask, CondOwner primaryTarget, ref Dictionary<Task2, CondOwner> __result)
        {
            if (__exception == null) return null;
            __result = new Dictionary<Task2, CondOwner>();
            try
            {
                if (Time.unscaledTime - said > 30f)
                {
                    said = Time.unscaledTime;
                    Plugin.Log.LogWarning("The game's search for more parts to deliver on one trip failed (" + __exception.GetType().Name + "). The crew member will deliver the one part. " + Why(__instance, coHauler, primaryTask, primaryTarget));
                }
            }
            catch (Exception e) { Plugin.Once("Explaining a failed delivery search failed", e); }
            return null;
        }

        /// <summary>What was missing, as far as can be told from outside.</summary>
        private static string Why(WorkManager work, CondOwner hauler, Task2 task, CondOwner target)
        {
            List<string> found = new List<string>();
            if (hauler != null && hauler.ship == null) found.Add("the crew member is on no ship");
            if (target != null && target.tf == null) found.Add("the build site " + target.strName + " has no position");
            if (target != null && target.ship == null) found.Add("the build site " + target.strName + " is on no ship");
            if (task != null && task.strInteraction == null) found.Add("the job " + task.strName + " names no action");
            Dictionary<string, List<Task2>> all = ByCO != null ? ByCO.GetValue(work) as Dictionary<string, List<Task2>> : null;
            if (all != null)
            {
                int empty = 0, nameless = 0, adrift = 0;
                string example = null;
                foreach (KeyValuePair<string, List<Task2>> kv in all)
                {
                    if (kv.Value == null) { empty++; continue; }
                    foreach (Task2 t in kv.Value)
                    {
                        if (t == null) { empty++; continue; }
                        if (t.strInteraction == null) { nameless++; if (example == null) example = t.strName + " (" + t.strDuty + ")"; continue; }
                        if (!t.strInteraction.StartsWith("ACTFeedItem") || string.IsNullOrEmpty(t.strTargetCOID)) continue;
                        CondOwner co;
                        if (DataHandler.mapCOs.TryGetValue(t.strTargetCOID, out co) && co != null && (co.tf == null || (co.ship != null && co.ship.strRegID == null))) { adrift++; if (example == null) example = t.strName; }
                    }
                }
                if (empty > 0) found.Add(empty + " empty job entries");
                if (nameless > 0) found.Add(nameless + " job(s) naming no action, such as " + example);
                if (adrift > 0) found.Add(adrift + " delivery job(s) whose build site has no position, such as " + example);
            }
            return found.Count == 0 ? "Nothing obviously missing was found." : "Found: " + string.Join("; ", found.ToArray()) + ".";
        }
    }

    /// <summary>
    /// Stock fault. The "bring a part to this build" action is made on the spot, one per kind of
    /// part, when a build is ordered, and is not kept. After a load the delivery jobs are still
    /// there but name actions that no longer exist; a crew member who takes one gets nothing to
    /// do and stops, over and over, and never reaches the work below it. Make the action when it
    /// is asked for and missing, the same way the game does.
    /// </summary>
    [HarmonyPatch]
    internal static class FeedsBack
    {
        private const string Base = "ACTFeedItem";

        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            foreach (System.Reflection.MethodInfo m in AccessTools.GetDeclaredMethods(typeof(DataHandler)))
                if (m.Name == "GetInteraction" || m.Name == "TryGetInteraction") yield return m;
        }

        private static void Prefix(string strName)
        {
            try { Ensure(strName); }
            catch (Exception e) { Plugin.Once("Restoring a delivery action failed", e); }
        }

        private static void Ensure(string name)
        {
            if (name == null || name.Length <= Base.Length || !name.StartsWith(Base)) return;
            if (DataHandler.dictInteractions == null || DataHandler.dictInteractions.ContainsKey(name)) return;
            JsonInteraction stock;
            if (!DataHandler.dictInteractions.TryGetValue(Base, out stock) || stock == null) return;
            string kind = name.Substring(Base.Length);
            if (DataHandler.dictCTs == null || !DataHandler.dictCTs.ContainsKey(kind)) return;
            CondTrigger ct = DataHandler.GetCondTrigger(kind);
            if (ct == null) return;

            Loot loot = DataHandler.GetLoot(name);
            if (loot.strName != name)
            {
                loot.strName = name;
                loot.strType = "trigger";
                loot.aCOs = new[] { kind + "=1.0x1" };
                DataHandler.dictLoot[name] = loot;
            }
            JsonInteraction made = stock.Clone();
            made.strName = name;
            if (made.strDesc != null)
            {
                string was = made.strDesc;
                made.strDesc = was.Replace("[object]", ct.RulesInfo);
                InflectedString old;
                if (!GrammarUtils.inflectedStrings.ContainsKey(made.strDesc) && GrammarUtils.inflectedStrings.TryGetValue(was, out old))
                {
                    InflectedString fresh = new InflectedString { tokens = new List<TokenData>() };
                    fresh.tokens.AddRange(old.tokens);
                    if (fresh.tokens.Count > 0) fresh.tokens.RemoveAt(fresh.tokens.Count - 1);
                    GrammarUtils.inflectedStrings[made.strDesc] = fresh;
                }
            }
            made.aLootItms = new[] { "Give," + name + ",true,false" };
            made.bLot = true;
            DataHandler.dictInteractions[name] = made;
            Plugin.Log.LogInfo("Restored delivery action " + name);
        }
    }

    /// <summary>
    /// The game's menu swallows every action chosen on an ordered build except its own "cancel"
    /// and "resume": anything else is logged as "Placeholder" and dropped. Salvage Parts is an
    /// order, with nobody needing to go anywhere, so it is carried out here, at the click.
    /// </summary>
    [HarmonyPatch(typeof(RadialContextMenuObject), "ProcessInteraction", new[] { typeof(Interaction) })]
    internal static class SalvageClicked
    {
        private static bool Prefix(Interaction interaction)
        {
            try
            {
                if (interaction == null || interaction.strName == null || interaction.objThem == null) return true;
                string name = interaction.strName;
                float least;
                if (name == Actions.Strip) { Strip.Order(interaction.objUs ?? CrewSim.GetSelectedCrew(), interaction.objThem); return false; }
                if (name == Actions.Valuables) { Spoil.Order(interaction.objUs ?? CrewSim.GetSelectedCrew(), interaction.objThem); return false; }
                if (name == Actions.SalvageAny) least = 0f;
                else if (name == Actions.Salvage75) least = 0.75f;
                else if (name == Actions.Salvage90) least = 0.9f;
                else if (name == Actions.SalvagePristine) least = Actions.PristineOnly;
                else return true;
                Salvage.Order(interaction.objUs ?? CrewSim.GetSelectedCrew(), interaction.objThem, least);
                return false;
            }
            catch (Exception e)
            {
                Plugin.Once("Ordering salvage for the builds failed", e);
                return true;
            }
        }
    }

    /// <summary>When one of the mod's actions is carried out, do what it stands for.</summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class ActionDone
    {
        private static void Postfix(Interaction __instance, bool isCancelIa)
        {
            try
            {
                if (isCancelIa || __instance == null || __instance.strName == null) return;
                if (Hauls.Walked(__instance)) return;                                   // a planned haul's walk: aim the drop after it
                string name = __instance.strName;
                if (name.Length < 6 || name[3] != 'Q' || name[4] != 'm') return;        // not one of ours: the common case, kept cheap
                if (name == Actions.Keep) Racks.Keep(__instance.objUs, __instance.objThem);
                else if (name == Actions.Stop) Racks.Stop(__instance.objUs, __instance.objThem);
                else if (Actions.Fetches(name)) Jobs.Fetched(__instance.objUs, __instance.objThem, name);
                else if (name == Actions.Store || name == Actions.StoreJob) Jobs.Stored(__instance.objUs, __instance.objThem);
                else if (name == Actions.SalvageAny) Salvage.Order(__instance.objUs, __instance.objThem, 0f);
                else if (name == Actions.Salvage75) Salvage.Order(__instance.objUs, __instance.objThem, 0.75f);
                else if (name == Actions.Salvage90) Salvage.Order(__instance.objUs, __instance.objThem, 0.9f);
                else if (name == Actions.SalvagePristine) Salvage.Order(__instance.objUs, __instance.objThem, Actions.PristineOnly);
            }
            catch (Exception e)
            {
                Plugin.Once("A restocking action failed", e);
            }
        }
    }

    /// <summary>
    /// When the game weighs up which crew member could take a job, leave out anyone with no free
    /// hand or pocket for the item. Without this, someone holding a tool in each hand takes the
    /// job, walks to the item, cannot lift it, and the job comes round again for ever. With the
    /// haul planner on, the same for the game's haul jobs, by the fill-order model: nobody is
    /// handed a haul they cannot lift, or could lift only by dropping what they drag.
    /// </summary>
    [HarmonyPatch(typeof(WorkManager), "PrepareTaskCandidate")]
    internal static class WhoCanCarry
    {
        /// <summary>
        /// A thing being left alone (Hauls.SetDown) is not weighed up at all. The game would look for a spot for it for every
        /// crew member, and write over what its job says.
        /// </summary>
        private static bool Prefix(Task2 task)
        {
            try
            {
                CondOwner item;
                return task == null || task.strInteraction != "ACTHaulItem" || task.strTargetCOID == null || !Hauls.Reserving
                    || !DataHandler.mapCOs.TryGetValue(task.strTargetCOID, out item) || item == null || !Hauls.SetDown(item);
            }
            catch (Exception e)
            {
                Plugin.Once("Checking who can carry an item failed", e);
                return true;
            }
        }

        private static void Postfix(CondOwner co, Task2 task, ref object __result)
        {
            try
            {
                if (__result == null || task == null || co == null || task.strTargetCOID == null) return;
                bool haul = task.strInteraction == "ACTHaulItem";
                if (!Actions.Fetches(task.strInteraction) && !(haul && Hauls.On)) return;
                CondOwner item;
                if (!DataHandler.mapCOs.TryGetValue(task.strTargetCOID, out item) || item == null) return;
                if (Hauls.OnSomeone(item)) { __result = null; return; }         // under the top of a stack somebody carries
                if (haul)
                {
                    CondOwner stack = item.coStackHead ?? item;                 // the whole stack is what gets picked up
                    if (Hauls.Resting(co, item) || Hauls.Resting(co, stack) || Hauls.Fits(co, stack) != null) __result = null;
                    return;
                }
                if (Hauls.Reserving && Hauls.Resting(co, item)) { __result = null; return; }
                if (!Jobs.CanCarry(co, item) || !Jobs.Worth(item)) __result = null;
            }
            catch (Exception e)
            {
                Plugin.Once("Checking who can carry an item failed", e);
            }
        }
    }

    /// <summary>
    /// Shows a kept-stocked container's list in the game's item info panel: a row giving how many
    /// kinds it holds, with the names in the row's explanation.
    /// </summary>
    [HarmonyPatch(typeof(NumberModule), "SetData")]
    internal static class ListRow
    {
        private static readonly System.Reflection.FieldInfo Dropped = AccessTools.Field(typeof(ModuleBase), "_IsMarkedForDestroy");

        private static void Postfix(NumberModule __instance, CondOwner co, Transform ____tfNumbContainer, GameObject ____numberElement)
        {
            try
            {
                if (co == null || ____tfNumbContainer == null || ____numberElement == null) return;
                HashSet<string> types = Racks.Types(co);
                bool gun = types == null && Guns.Marked(co);
                if (types == null && !gun) return;
                NumbElement row = UnityEngine.Object.Instantiate(____numberElement, ____tfNumbContainer).GetComponent<NumbElement>();
                if (row == null) return;
                string names = Racks.Names(co);
                Condition like = DataHandler.GetCond("StatGasTemp");
                Color colour = like != null ? DataHandler.GetColor(like.strColor) : Color.white;
                row.SetData("Keeps stocked", "Quartermaster", gun ? "loaded" : types.Count == 1 ? "1 kind" : types.Count + " kinds",
                    gun ? "Kept loaded from the ammunition aboard, by crew on Haul duty." : "Kept stocked with: " + (string.IsNullOrEmpty(names) ? "(unnamed items)" : names) + ". Crew on Haul duty bring loose ones back here.", colour);
                row.ForceMeshUpdate();
                if (Dropped != null) Dropped.SetValue(__instance, false);       // the panel drops this section when the item has no stats of its own
                LayoutRebuilder.ForceRebuildLayoutImmediate(__instance.transform as RectTransform);
                LayoutRebuilder.ForceRebuildLayoutImmediate(__instance.transform.parent as RectTransform);
            }
            catch (Exception e)
            {
                Plugin.Once("Showing the stock list failed", e);
            }
        }
    }

    /// <summary>
    /// The game uses containers standing in a haul zone as overflow for anything hauled there.
    /// A kept-stocked container is left out of that, so it only ever receives what is on its list,
    /// and so is a garbage furnace.
    /// </summary>
    [HarmonyPatch(typeof(Ship), "GetHaulDestContainers")]
    internal static class NoOverflow
    {
        private static void Postfix(List<CondOwner> __result)
        {
            try
            {
                if (__result == null) return;
                for (int i = __result.Count - 1; i >= 0; i--)
                    if (Racks.Marked(__result[i]) || Rubbish.Furnace(__result[i])) __result.RemoveAt(i);
            }
            catch (Exception e)
            {
                Plugin.Once("Keeping other items out of stocked containers failed", e);
            }
        }
    }

    /// <summary>
    /// What is in a container, listed under its name in the list the game shows beside the cursor.
    /// Shown only for containers the selected crew member can see. Identical items are counted
    /// together; a bag or kit inside shows its own contents one level down; a kept-stocked
    /// container also says which of its listed kinds it has run out of.
    /// </summary>
    [HarmonyPatch(typeof(GUIItemList), "Update")]
    internal static class Contents
    {
        private const string Dim = "<size=85%><color=#9FB4C0>", Low = "<size=85%><color=#E0A040>", End = "</color></size>";
        private static CondOwner cachedFor;
        private static string cached;
        private static float cachedAt = -10f;
        private static readonly System.Text.StringBuilder B = new System.Text.StringBuilder();
        private static readonly List<string> Order = new List<string>(), Lack = new List<string>();
        private static readonly Dictionary<string, int> Count = new Dictionary<string, int>();
        private static readonly Dictionary<string, CondOwner> First = new Dictionary<string, CondOwner>();
        private static readonly HashSet<string> Present = new HashSet<string>();

        private static void Postfix(GUIItemList __instance, TextMeshProUGUI ___txt_itemList, List<CondOwner> ___m_aCOs)
        {
            try
            {
                if (!Plugin.PeekEnabled.Value || __instance.m_display || ___txt_itemList == null || ___m_aCOs == null) return;
                if (!___txt_itemList.gameObject.activeSelf || ___m_aCOs.Count == 0) return;
                string text = ___txt_itemList.text;
                if (string.IsNullOrEmpty(text)) return;
                int from = 0;
                bool changed = false;
                for (int i = 0; i < ___m_aCOs.Count; i++)
                {
                    CondOwner co = ___m_aCOs[i];
                    if (co == null) continue;
                    string name = co.HasCond("IsHuman") ? co.strName : co.ShortName;
                    int at = string.IsNullOrEmpty(name) ? -1 : text.IndexOf(name, from, StringComparison.Ordinal);
                    if (at < 0) continue;
                    int end = text.IndexOf('\n', at);
                    if (end < 0) end = text.Length;
                    from = end;
                    string block = Listing(co);
                    if (block == null) continue;
                    text = text.Insert(end, block);
                    from = end + block.Length;
                    changed = true;
                }
                if (changed) ___txt_itemList.text = text;
            }
            catch (Exception e)
            {
                Plugin.Once("Listing a container's contents by the cursor failed", e);
            }
        }

        private static bool Seen(CondOwner co)
        {
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew == null || crew.tf == null || co.tf == null) return false;
            int reach = Plugin.PeekReach.Value;
            if (reach > 0 && TileUtils.TileRange((Vector2)crew.tf.position, co.tf.position) > reach) return false;
            return Visibility.IsCondOwnerLOSVisibleFromPlayer(co, true);
        }

        /// <summary>The lines to go under this container's name, or null for none. Each starts with a line break.</summary>
        private static string Listing(CondOwner co)
        {
            if (co.objContainer == null || co.bDestroyed || co.IsHumanOrRobot || co.objCOParent != null) return null;
            if (co == cachedFor && Time.unscaledTime - cachedAt < 0.3f && Time.unscaledTime >= cachedAt) return cached;
            cachedFor = co;
            cachedAt = Time.unscaledTime;
            cached = null;
            if (!Seen(co)) return null;
            List<CondOwner> all = co.objContainer.GetCOs(true, null);
            bool marked = Racks.Marked(co);
            bool opens = co.aInteractions != null && co.aInteractions.Contains("Inventory");
            B.Length = 0;
            int lines = 0, most = Plugin.PeekLines.Value, over = 0;
            Present.Clear();
            Group(all, co);
            string[] kinds = Order.ToArray();
            int[] counts = new int[kinds.Length];
            CondOwner[] firsts = new CondOwner[kinds.Length];
            for (int k = 0; k < kinds.Length; k++) { counts[k] = Count[kinds[k]]; firsts[k] = First[kinds[k]]; }
            for (int k = 0; k < kinds.Length; k++)
            {
                if (lines >= most) { over++; continue; }
                Line(1, kinds[k], counts[k]);
                lines++;
                // One level down: what is in this bag or kit.
                if (!Plugin.PeekNested.Value || firsts[k].objContainer == null || counts[k] != 1) continue;
                Group(all, firsts[k]);
                foreach (string inner in Order)
                {
                    if (lines >= most) { over++; continue; }
                    Line(2, inner, Count[inner]);
                    lines++;
                }
            }
            if (all != null)
                foreach (CondOwner c in all)
                    if (c != null && c.objCOParent == co && !string.IsNullOrEmpty(c.strCODef)) Present.Add(c.strCODef);
            if (over > 0) B.Append('\n').Append(Dim).Append("  and ").Append(over).Append(" more").Append(End);
            if (lines == 0 && (opens || marked)) B.Append('\n').Append(Dim).Append("  empty").Append(End);
            if (marked)
            {
                Lack.Clear();
                Racks.Lacking(co, Present, Lack);
                if (Lack.Count > 0) B.Append('\n').Append(Low).Append("  out of: ").Append(string.Join(", ", Lack.ToArray())).Append(End);
            }
            cached = B.Length > 0 ? B.ToString() : null;
            return cached;
        }

        /// <summary>Counts what is directly inside one holder, by name, in the order first met.</summary>
        private static void Group(List<CondOwner> all, CondOwner holder)
        {
            Order.Clear(); Count.Clear(); First.Clear();
            if (all == null) return;
            foreach (CondOwner c in all)
            {
                if (c == null || c.objCOParent != holder || c.coStackHead != null || c.HasCond("IsHiddenInv")) continue;
                string name = c.FriendlyName;
                if (string.IsNullOrEmpty(name)) continue;
                int n;
                if (Count.TryGetValue(name, out n)) Count[name] = n + Math.Max(1, c.StackCount);
                else
                {
                    Count[name] = Math.Max(1, c.StackCount);
                    Order.Add(name);
                    First[name] = c;
                }
            }
        }

        private static void Line(int depth, string name, int count)
        {
            B.Append('\n').Append(Dim).Append(depth > 1 ? "      " : "  ").Append(name);
            if (count > 1) B.Append(" \u00d7").Append(count);
            B.Append(End);
        }
    }

    /// <summary>
    /// Parts for ordered builds, cut out of a docked wreck. For everything ordered built on the
    /// ship, works out which installed things are wanted, takes off the loose parts already on
    /// hand and the uninstalls already ordered, and orders the rest uninstalled from the wreck:
    /// the same kind of thing as is being built, soundest first, nothing below the condition asked
    /// for. The orders are the game's own uninstall jobs, as if painted with its job tool.
    /// </summary>
    internal static class Salvage
    {
        private class Want
        {
            public string Loose, Name;
            public int Builds, OnHand, Ordered, Added, Seen, TooWorn;
            public readonly List<Vector2> Spots = new List<Vector2>();     // where the builds are
            public readonly List<CondOwner> From = new List<CondOwner>();
        }

        private static float Condition(CondOwner co)
        {
            double max = co.GetCondAmount("StatDamageMax");
            if (!(max > 0.0)) return 1f;
            return Mathf.Clamp01(1f - (float)(co.GetCondAmount("StatDamage") / max));
        }

        /// <summary>The uninstall action the game would use on this, if the crew member may do it.</summary>
        private static Interaction Uninstall(CondOwner crew, CondOwner part)
        {
            List<string> actions = part.GetJobActions("Uninstall");
            if (actions == null) return null;
            foreach (string action in actions)
            {
                Interaction ia = DataHandler.GetInteraction(action);
                if (ia != null && ia.Triggered(crew, part, false, true)) return ia;
            }
            return null;
        }

        internal static void Order(CondOwner crew, CondOwner build, float least)
        {
            Ship home = build != null ? build.ship : null;
            WorkManager work = CrewSim.objInstance != null ? CrewSim.objInstance.workManager : null;
            if (crew == null || home == null || work == null) return;

            // What the ordered builds are waiting for, by the installed thing each will become.
            Dictionary<string, Want> wants = new Dictionary<string, Want>();
            Dictionary<string, Want> byLoose = new Dictionary<string, Want>();
            List<CondOwner> mine = home.GetCOs(null, true, false, true);
            if (mine != null)
                foreach (CondOwner co in mine)
                {
                    if (co == null || !co.HasCond("IsPlaceholder")) continue;
                    Placeholder ph = co.GetComponent<Placeholder>();
                    if (ph == null || string.IsNullOrEmpty(ph.strInstalledCO) || string.IsNullOrEmpty(ph.strActionCO)) continue;
                    bool fed = false;
                    List<CondOwner> lot = co.GetLotCOs(false);
                    if (lot != null)
                        foreach (CondOwner part in lot)
                            if (part != null && part.strCODef == ph.strActionCO) { fed = true; break; }
                    if (fed) continue;                      // its part has been delivered already
                    Want w;
                    if (!wants.TryGetValue(ph.strInstalledCO, out w))
                    {
                        w = new Want { Loose = ph.strActionCO, Name = string.IsNullOrEmpty(co.strPlaceholderInstallFinish) ? ph.strInstalledCO : co.strPlaceholderInstallFinish };
                        wants[ph.strInstalledCO] = w;
                        byLoose[w.Loose] = w;
                    }
                    w.Builds++;
                    if (co.tf != null) w.Spots.Add(co.tf.position);
                }
            if (wants.Count == 0)
            {
                Racks.Say(crew, "Nothing ordered built on this ship is waiting for a part.", "Neutral");
                Plugin.Log.LogInfo("Salvage Parts: no ordered build on " + home.strRegID + " is waiting for a part.");
                return;
            }

            // The wrecks: whatever is docked that is not a station.
            List<Ship> wrecks = new List<Ship>();
            IReadOnlyList<Ship> docked = home.GetAllDockedShips();
            if (docked != null)
                for (int i = 0; i < docked.Count; i++)
                {
                    Ship s = docked[i];
                    if (s == null || s == home || s.LoadState < Ship.Loaded.Edit) continue;
                    if (s.objSS != null && s.objSS.bIsBO) continue;
                    if (!wrecks.Contains(s)) wrecks.Add(s);
                }

            // Loose parts already on hand, here or lying about the wreck.
            Count(mine, byLoose);
            List<List<CondOwner>> theirs = new List<List<CondOwner>>();
            foreach (Ship s in wrecks)
            {
                List<CondOwner> all = s.GetCOs(null, true, false, true);
                if (all == null) continue;
                theirs.Add(all);
                Count(all, byLoose);
            }

            // Installed things of the kinds wanted, and uninstalls already ordered on them.
            foreach (List<CondOwner> all in theirs)
                foreach (CondOwner co in all)
                {
                    Want w;
                    if (co == null || co.objCOParent != null || string.IsNullOrEmpty(co.strCODef) || !wants.TryGetValue(co.strCODef, out w)) continue;
                    if (!co.HasCond("IsInstalled") || co.HasCond("IsPlaceholder")) continue;
                    if (work.COIDHasTasks(co.strID))
                    {
                        if (Ordered(work, co)) w.Ordered++;
                        continue;                           // already someone's job
                    }
                    w.Seen++;
                    if (least > 1f ? !co.HasCond("IsPristine") : Condition(co) < least) { w.TooWorn++; continue; }
                    w.From.Add(co);
                }

            int added = 0;
            System.Text.StringBuilder said = new System.Text.StringBuilder();
            foreach (Want w in wants.Values)
            {
                int need = w.Builds - w.OnHand - w.Ordered;
                if (need > 0)
                {
                    // Soundest and nearest: condition, less a share for how far the part is to
                    // walk from the builds, as a fraction of the furthest candidate.
                    float furthest = 0.001f, near = Plugin.SalvageNear.Value;
                    Dictionary<long, int> steps = near > 0f ? Walk(home, w.Spots) : null;
                    Dictionary<CondOwner, float> away = new Dictionary<CondOwner, float>();
                    foreach (CondOwner part in w.From)
                    {
                        float d = steps != null && part.tf != null ? Steps(steps, part.tf.position) : 0f;
                        away[part] = d;
                        if (d > furthest && d < float.MaxValue) furthest = d;
                    }
                    foreach (CondOwner part in w.From.ToArray())
                        if (away[part] == float.MaxValue) away[part] = furthest * 1.5f;     // no way found: last, but not ruled out
                    Dictionary<CondOwner, float> score = new Dictionary<CondOwner, float>();
                    foreach (CondOwner part in w.From) score[part] = (1f - near) * Condition(part) - near * away[part] / furthest;
                    w.From.Sort((a, b) => score[b].CompareTo(score[a]));
                    foreach (CondOwner part in w.From)
                    {
                        if (need <= 0) break;
                        Interaction ia = Uninstall(crew, part);
                        if (ia == null) continue;
                        Task2 task = new Task2();
                        task.strDuty = ia.strDuty;
                        task.strInteraction = ia.strName;
                        task.strTargetCOID = part.strID;
                        task.strName = "UninstallJob" + part.strID;     // the name the game's own job tool gives it
                        if (!work.AddTask(task)) continue;
                        w.Added++;
                        added++;
                        need--;
                    }
                }
                if (said.Length > 0) said.Append("; ");
                said.Append(w.Name).Append(": ").Append(w.Builds).Append(" to build");
                if (w.OnHand > 0) said.Append(", ").Append(w.OnHand).Append(" loose on hand");
                if (w.Ordered > 0) said.Append(", ").Append(w.Ordered).Append(" already being cut out");
                if (w.Added > 0) said.Append(", ").Append(w.Added).Append(" ordered");
                if (need > 0)
                {
                    said.Append(", ").Append(need).Append(" short");
                    if (w.TooWorn > 0) said.Append(" (").Append(w.TooWorn).Append(least > 1f ? " more not pristine)" : " more below " + Mathf.RoundToInt(least * 100f) + "%)");
                    else if (w.Seen == 0) said.Append(" (none on the wreck)");
                }
            }
            string head = wrecks.Count == 0 ? "No wreck is docked. " : added > 0 ? "Ordered " + added + " part" + (added == 1 ? "" : "s") + " cut out. " : "Nothing more to order. ";
            Racks.Say(crew, head + said + ".", added > 0 ? "Neutral" : "Badish");
            Plugin.Log.LogInfo("Salvage Parts (" + (least > 1f ? "pristine" : Mathf.RoundToInt(least * 100f) + "%+") + "), " + wrecks.Count + " docked, flood reached " + reached + " tiles: " + head + said + ".");
        }

        private static long Key(int x, int y) { return ((long)x << 32) ^ (uint)y; }

        private static readonly int[] StepX = { 1, -1, 0, 0 }, StepY = { 0, 0, 1, -1 };

        /// <summary>
        /// Walking distance, in tiles, from the builds to everywhere that can be reached on this
        /// ship and the ones docked to it: a flood outward from the build spots over tiles that
        /// can be crossed, doors included.
        /// </summary>
        internal static Dictionary<long, int> Walk(Ship home, List<Vector2> from)
        {
            Dictionary<long, int> steps = new Dictionary<long, int>();
            Queue<long> next = new Queue<long>();
            foreach (Vector2 at in from)
            {
                long k = Key(Mathf.RoundToInt(at.x), Mathf.RoundToInt(at.y));
                if (steps.ContainsKey(k)) continue;
                steps[k] = 0;
                next.Enqueue(k);
            }
            while (next.Count > 0 && steps.Count < 60000)
            {
                long k = next.Dequeue();
                int x = (int)(k >> 32), y = (int)(uint)(k & 0xffffffffL), d = steps[k];
                for (int i = 0; i < 4; i++)
                {
                    int nx = x + StepX[i], ny = y + StepY[i];
                    long nk = Key(nx, ny);
                    if (steps.ContainsKey(nk)) continue;
                    Tile tile = home.GetTileAtWorldCoords1(nx, ny, true);
                    if (tile == null || !(tile.bPassable || tile.IsPortal)) continue;
                    steps[nk] = d + 1;
                    next.Enqueue(nk);
                }
            }
            reached = steps.Count;
            return steps;
        }

        private static int reached;

        /// <summary>
        /// How far round the first item to look for more, in tiles of walking: a share of the carry
        /// from that item to where it is going. A long carry earns a thorough gather; a short one
        /// is quicker done as more trips. Where the carry cannot be walked on this map (or is not
        /// known), the straight-line distance stands in.
        /// </summary>
        internal static float Gather(Dictionary<long, int> steps, Vector3 from, Vector3? to)
        {
            float least = Plugin.GatherLeast.Value, most = Math.Max(least, Plugin.GatherMost.Value);
            if (to == null) return least;
            float carry = Steps(steps, to.Value);
            if (carry == float.MaxValue) carry = (to.Value - from).magnitude;
            return Mathf.Clamp(carry * Plugin.GatherShare.Value, least, most);
        }

        /// <summary>Steps to a part: to its own tile, or to stand beside it. float.MaxValue if no way was found.</summary>
        internal static float Steps(Dictionary<long, int> steps, Vector3 at)
        {
            int x = Mathf.RoundToInt(at.x), y = Mathf.RoundToInt(at.y), best = int.MaxValue, d;
            if (steps.TryGetValue(Key(x, y), out d)) best = d;
            for (int i = 0; i < 4; i++)
                if (steps.TryGetValue(Key(x + StepX[i], y + StepY[i]), out d) && d + 1 < best) best = d + 1;
            return best == int.MaxValue ? float.MaxValue : best;
        }

        /// <summary>True if this thing's job is an uninstall (and not, say, a repair).</summary>
        private static bool Ordered(WorkManager work, CondOwner co)
        {
            List<Task2> tasks = work.GetAllTasksForCOID(co.strID);
            if (tasks == null) return false;
            foreach (Task2 t in tasks)
                if (t != null && t.strName != null && t.strName.StartsWith("UninstallJob", StringComparison.Ordinal)) return true;
            return false;
        }

        private static void Count(List<CondOwner> all, Dictionary<string, Want> byLoose)
        {
            if (all == null) return;
            foreach (CondOwner co in all)
            {
                Want w;
                if (co == null || string.IsNullOrEmpty(co.strCODef) || !byLoose.TryGetValue(co.strCODef, out w)) continue;
                if (co.coStackHead != null || co.HasCond("IsInstalled") || co.HasCond("IsLotItem") || Rubbish.Binned(co)) continue;
                w.OnHand += Math.Max(1, co.StackCount);
            }
        }
    }

    /// <summary>
    /// "Salvage" on the PDA's job tools: paint it over installed things like Uninstall. Each one gets
    /// the game's own uninstall job, and once it is loose, the game's own haul job. The mark rides on
    /// the item, which keeps its identity when it comes loose, so it is saved with the game.
    /// </summary>
    internal static class Strip
    {
        internal const string Tool = "Salvage";
        private const string MapKey = "QuartermasterSalvage";
        internal static bool Painting;

        /// <summary>Salvage is for derelicts: a ship the game marks as one, that is not yours and is not a station.</summary>
        internal static bool Wreck(Ship ship)
        {
            try
            {
                if (ship == null || ship.DMGStatus != Ship.Damage.Derelict || Scout.Ours(ship)) return false;
                if (ship.objSS != null && ship.objSS.bIsBO) return false;
                return !ship.IsStation() && !ship.IsGroundStation();
            }
            catch (Exception) { return false; }
        }

        /// <summary>The same question of a thing, by its id.</summary>
        internal static bool OnWreck(string id)
        {
            CondOwner co;
            return id != null && DataHandler.mapCOs.TryGetValue(id, out co) && co != null && Wreck(co.ship);
        }

        // The tool's picture, in the PDA's own style: the Uninstall stack, with the part going into a crate.
        private static readonly string[] Art =
        {
            "################################",
            "#..............................#",
            "#.###########..................#",
            "#.###########..................#",
            "#.###########..................#",
            "#..............................#",
            "#.###########..................#",
            "#.###########..................#",
            "#.###########..................#",
            "#..............................#",
            "#.###########..................#",
            "#.###########..................#",
            "#.###########..........#######.#",
            "#................#.....#.....#.#",
            "#.......########.##....#.....#.#",
            "#.......#......#.###...#.....#.#",
            "#.......########.####..#.....#.#",
            "#................###...#.....#.#",
            "#................##....#.....#.#",
            "#.###########....#.....#.....#.#",
            "#.###########..........#######.#",
            "#.###########..................#",
            "#..............................#",
            "#.###########..................#",
            "#.###########..................#",
            "#.###########..................#",
            "#..............................#",
            "#.###########..................#",
            "#.###########..................#",
            "#.###########..................#",
            "#..............................#",
            "################################"
        };
        private static Texture2D icon;

        internal static Texture2D Icon()
        {
            if (icon != null) return icon;
            Texture2D t = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            Color32 ink = new Color32(109, 238, 243, 255), paper = new Color32(17, 25, 29, 255);
            Color32[] px = new Color32[32 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                    px[(31 - y) * 32 + x] = Art[y][x] == '#' ? ink : paper;      // textures count rows from the bottom
            t.SetPixels32(px);
            t.Apply(false, false);
            icon = t;
            return icon;
        }

        /// <summary>
        /// A ninth tool does not fit the PDA's one row, and the game does not move the filter panel for a
        /// second. Once the row is laid out, this moves the panel down by however far the buttons now reach.
        /// </summary>
        internal static System.Collections.IEnumerator MakeRoom(GUIPDA pda, GameObject row)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            if (pda == null || row == null) yield break;
            CanvasGroup filters = Traverse.Create(pda).Field("cgJobFilters").GetValue<CanvasGroup>();
            RectTransform panel = filters != null ? filters.transform as RectTransform : null;
            if (panel == null) yield break;
            if (!homeKnown) { home = panel.anchoredPosition; homeKnown = true; }
            float top = float.MinValue, bottom = float.MaxValue;
            foreach (Transform child in row.transform)
            {
                float y = child.localPosition.y;
                if (y > top) top = y;
                if (y < bottom) bottom = y;
            }
            float extra = top > bottom ? top - bottom : 0f;                       // one row: nothing
            panel.anchoredPosition = new Vector2(home.x, home.y - extra);
        }
        private static Vector2 home;
        private static bool homeKnown;
        internal static int Mode;                           // 0: from the PDA, follows its filters. From the key: 1 equipment, 2 conduits, 3 everything
        private static readonly string[] Names = { null, "Equipment", "Conduits", "Everything" };
        private static readonly string[] Filters = { null, "TIsInstalledEquipment", "TIsConduit00Installed", null };   // the PDA's own filters
        private static GUIStyle style;

        private static bool InHand()
        {
            CrewSim sim = CrewSim.objInstance;
            return sim != null && sim.goPaintJob != null && CrewSim.jiLast != null && CrewSim.jiLast.strName == Tool;
        }

        /// <summary>Whether the key's mode decides what is marked, and with which filter (null: no filter at all).</summary>
        internal static bool Filter(out CondTrigger filter)
        {
            filter = null;
            if (Mode < 1 || Mode > 3) return false;
            if (Filters[Mode] == null) return true;
            filter = DataHandler.GetCondTrigger(Filters[Mode]);
            return filter != null;
        }

        /// <summary>The mode, written under the cursor while the tool from the quick key is in hand.</summary>
        internal static void Draw()
        {
            if (Mode < 1 || Mode > 3 || !InHand()) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter };
            }
            string text = "Salvage: " + Names[Mode];
            Vector2 at = Event.current.mousePosition;
            Rect box = new Rect(at.x - 100f, at.y + 26f, 200f, 22f);
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(box.x + 1f, box.y + 1f, box.width, box.height), text, style);
            style.normal.textColor = new Color(1f, 0.85f, 0.4f);
            GUI.Label(box, text, style);
        }
        internal static CondTrigger Held;                   // the PDA's filter, put aside while we paint
        internal static bool Holding;
        private static readonly Dictionary<string, float> Waiting = new Dictionary<string, float>();   // item -> when to look
        private static readonly Dictionary<string, float> Since = new Dictionary<string, float>();     // item -> first looked

        internal static bool Marked(CondOwner co)
        {
            return co != null && co.mapGUIPropMaps != null && co.mapGUIPropMaps.ContainsKey(MapKey);
        }

        internal static void Mark(string id)
        {
            CondOwner co;
            if (id == null || !DataHandler.mapCOs.TryGetValue(id, out co) || co == null) return;
            if (co.mapGUIPropMaps == null) co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            co.mapGUIPropMaps[MapKey] = new Dictionary<string, string> { { "haul", "1" } };
            Plugin.Log.LogInfo("Salvage: marked " + co.strName + " (" + id + ")");
        }

        /// <summary>The quick key: picks the tool up on equipment, then conduits, then everything, then puts it down.</summary>
        internal static void Toggle()
        {
            CrewSim sim = CrewSim.objInstance;
            if (sim == null || sim.workManager == null || CrewSim.GetSelectedCrew() == null) return;
            int next = InHand() && Mode >= 1 ? Mode + 1 : 1;
            if (next > 3)
            {
                sim.FinishPaintingJob();
                CrewSim.jiLast = null;
                Mode = 0;
                return;
            }
            if (!InHand())
            {
                sim.FinishPaintingJob();
                sim.StartPaintingJob(new JsonInstallable { strName = Tool });
            }
            Mode = next;
        }

        /// <summary>One item, from its own menu: the same order the tool paints.</summary>
        internal static void Order(CondOwner crew, CondOwner part)
        {
            WorkManager work = CrewSim.objInstance != null ? CrewSim.objInstance.workManager : null;
            if (work == null || crew == null || part == null || !Wreck(part.ship)) return;
            if (!UninstallOrdered(work, part.strID))
            {
                Interaction ia = null;
                List<string> actions = part.GetJobActions("Uninstall");
                if (actions != null)
                    foreach (string action in actions)
                    {
                        Interaction maybe = DataHandler.GetInteraction(action);
                        if (maybe != null && maybe.Triggered(crew, part, false, true)) { ia = maybe; break; }
                    }
                if (ia == null) { crew.LogMessage(part.FriendlyName + " cannot be uninstalled as it is.", "Neutral", crew.strID); return; }
                Task2 task = new Task2();
                task.strDuty = ia.strDuty;
                task.strInteraction = ia.strName;
                task.strTargetCOID = part.strID;
                task.strName = "UninstallJob" + part.strID;     // the name the game's own job tool gives it
                if (!work.AddTask(task)) return;
            }
            Mark(part.strID);
        }

        internal static void Later(string id)
        {
            if (id == null) return;
            Waiting[id] = Time.unscaledTime + 0.5f;
            if (!Since.ContainsKey(id)) Since[id] = Time.unscaledTime;
        }

        private static bool UninstallOrdered(WorkManager work, string id)
        {
            List<Task2> tasks = work.GetAllTasksForCOID(id);
            if (tasks != null)
                foreach (Task2 t in tasks)
                    if (t != null && t.strName != null && t.strName.StartsWith("UninstallJob", StringComparison.Ordinal)) return true;
            return false;
        }

        internal static void Unmark(string id)
        {
            CondOwner co;
            if (id != null && DataHandler.mapCOs.TryGetValue(id, out co) && co != null && co.mapGUIPropMaps != null) co.mapGUIPropMaps.Remove(MapKey);
            if (id != null) { Waiting.Remove(id); Since.Remove(id); }
        }

        /// <summary>
        /// Looks at a marked item once it has come loose, and orders it hauled. The game takes the uninstall
        /// job off its list when the work starts, not when the part comes free, so a part still installed is
        /// simply left marked: only cancelling its jobs takes the mark off.
        /// </summary>
        internal static void Settle()
        {
            if (Waiting.Count == 0) return;
            WorkManager work = CrewSim.objInstance != null ? CrewSim.objInstance.workManager : null;
            if (work == null) return;
            float now = Time.unscaledTime;
            foreach (string id in new List<string>(Waiting.Keys))
            {
                if (now < Waiting[id]) continue;
                CondOwner co;
                bool done = true;
                if (DataHandler.mapCOs.TryGetValue(id, out co) && co != null && Marked(co))
                {
                    if (co.HasCond("IsInstalled")) { }                                   // not loose yet: it is looked at again when it is
                    else if (WorkManager.CTHaul.Triggered(co))
                    {
                        Task2 task = new Task2();
                        task.strDuty = "Haul";
                        task.strInteraction = "ACTHaulItem";
                        task.strTargetCOID = id;
                        task.strName = "HaulJob" + id;       // the name the game's own haul tool gives it
                        bool added = work.AddTask(task);
                        Plugin.Log.LogInfo("Salvage: " + co.strName + " (" + id + ") is loose, haul job " + (added ? "ordered" : "refused by the game (one may exist already)"));
                        co.mapGUIPropMaps.Remove(MapKey);
                    }
                    else if (now - Since[id] < 120f) { Waiting[id] = now + 1f; done = false; }   // in someone's hands, or not settled: look again
                    else
                    {
                        Plugin.Log.LogInfo("Salvage: " + co.strName + " (" + id + ") came loose but the game will not haul it; mark dropped");
                        co.mapGUIPropMaps.Remove(MapKey);                                 // came out as something that cannot be hauled
                    }
                }
                if (done) { Waiting.Remove(id); Since.Remove(id); }
            }
        }
    }

    /// <summary>Adds the Salvage button to the PDA's job tools, after Uninstall.</summary>
    [HarmonyPatch(typeof(GUIPDA), "ShowJobPaintUI")]
    internal static class SalvageButton
    {
        private static void Postfix(GUIPDA __instance, string btn)
        {
            try
            {
                if (btn != "actions" || !Plugin.SalvageTool.Value) return;
                Traverse pda = Traverse.Create(__instance);
                GameObject row = pda.Field("goJobTypes").GetValue<GameObject>();
                Ostranauts.UI.PDA.GUIJobItem prefab = pda.Field("prefabGUIJobItem").GetValue<Ostranauts.UI.PDA.GUIJobItem>();
                if (row == null || prefab == null) return;
                Ostranauts.UI.PDA.GUIJobItem button = UnityEngine.Object.Instantiate(prefab, row.transform);
                button.SetData("SALV", "GUIActionUninstall", delegate
                {
                    CrewSim.objInstance.StartPaintingJob(new JsonInstallable { strName = Strip.Tool });
                    Strip.Mode = 0;                         // from the PDA it follows the PDA's filters
                });
                button.transform.SetSiblingIndex(Mathf.Min(2, row.transform.childCount - 1));
                UnityEngine.UI.RawImage picture = Traverse.Create(button).Field("_texture").GetValue<UnityEngine.UI.RawImage>();
                if (picture != null) picture.texture = Strip.Icon();
                __instance.StartCoroutine(Strip.MakeRoom(__instance, row));
            }
            catch (Exception e) { Plugin.Once("Adding the Salvage job tool failed", e); }
        }
    }

    /// <summary>The game only knows its own tool names; this starts ours with the uninstall cursor.</summary>
    [HarmonyPatch(typeof(CrewSim), "StartPaintingJob")]
    internal static class SalvageStarted
    {
        private static bool Prefix(CrewSim __instance, JsonInstallable ji)
        {
            if (ji == null || ji.strName != Strip.Tool) return true;
            try
            {
                __instance.StartAction("GUIActionUninstall.png");
                if (__instance.goPaintJob != null)
                {
                    UnityEngine.UI.RawImage cursor = __instance.goPaintJob.GetComponent<UnityEngine.UI.RawImage>();
                    if (cursor != null) cursor.texture = Strip.Icon();
                }
                CrewSim.jiLast = ji;
                return false;
            }
            catch (Exception e) { Plugin.Once("Starting the Salvage job tool failed", e); return true; }
        }
    }

    /// <summary>Painting with Salvage is painting with Uninstall, with what it orders marked to be hauled after.</summary>
    [HarmonyPatch(typeof(CrewSim), "PaintOrder")]
    internal static class SalvagePainted
    {
        private static void Prefix(ref JsonInstallable ji)
        {
            if (ji == null || ji.strName != Strip.Tool) return;
            ji = new JsonInstallable { strName = "Uninstall" };
            Strip.Painting = true;
            CondTrigger filter;
            if (Strip.Filter(out filter)) { Strip.Held = GUIPDA.ctJobFilter; Strip.Holding = true; GUIPDA.ctJobFilter = filter; }
        }

        private static void Finalizer()
        {
            Strip.Painting = false;
            if (Strip.Holding) { GUIPDA.ctJobFilter = Strip.Held; Strip.Held = null; Strip.Holding = false; }
        }
    }

    [HarmonyPatch(typeof(WorkManager), "AddTask")]
    internal static class SalvageOrdered
    {
        /// <summary>The Salvage tool painted over your own ship or a station orders nothing there. Jobs already ordered are untouched.</summary>
        private static bool Prefix(Task2 task, ref bool __result)
        {
            try
            {
                if (Strip.Painting && task != null && task.strName != null && task.strName.StartsWith("UninstallJob", StringComparison.Ordinal)
                    && !Strip.OnWreck(task.strTargetCOID))
                {
                    __result = false;
                    return false;
                }
            }
            catch (Exception e) { Plugin.Once("Checking a salvage order failed", e); }
            return true;
        }

        private static void Postfix(Task2 task)
        {
            try
            {
                // Whether or not the job was new: painting Salvage over an ordered uninstall upgrades it.
                if (Strip.Painting && task != null && task.strName != null && task.strName.StartsWith("UninstallJob", StringComparison.Ordinal)
                    && Strip.OnWreck(task.strTargetCOID))
                    Strip.Mark(task.strTargetCOID);
            }
            catch (Exception e) { Plugin.Once("Marking for salvage failed", e); }
        }
    }

    /// <summary>Cancelling an item's jobs (the Cancel tool, or Cancel Tasks on its menu) cancels the salvage mark with them.</summary>
    [HarmonyPatch(typeof(WorkManager), "RemoveTask", new[] { typeof(string) })]
    internal static class SalvageCancelled
    {
        private static void Postfix(string strCOID)
        {
            try { Strip.Unmark(strCOID); }
            catch (Exception e) { Plugin.Once("Cancelling a salvage mark failed", e); }
        }
    }

    [HarmonyPatch(typeof(CondOwner), "ModeSwitch", new[] { typeof(CondOwner), typeof(Vector3) })]
    internal static class SalvageLoose
    {
        private static void Prefix(CondOwner __instance, out bool __state) { __state = Strip.Marked(__instance); }

        private static void Postfix(CondOwner __instance, CondOwner coNew, bool __state)
        {
            try
            {
                if (coNew == null) return;
                if (__state) Plugin.Log.LogInfo("Salvage: " + __instance.strName + " became " + coNew.strName + " (" + coNew.strID + "), mark carried: " + Strip.Marked(coNew));
                if (__state && !Strip.Marked(coNew)) Strip.Mark(coNew.strID);       // the loose part is a different object: the mark goes with it
                if (Strip.Marked(coNew)) Strip.Later(coNew.strID);
            }
            catch (Exception e) { Plugin.Once("Following a salvaged part failed", e); }
        }
    }

    /// <summary>
    /// Nobody knows what is in a wreck's lockers until someone looks. As your crew move about a ship that
    /// is not yours, each container one of them can see from close by is looked into, once. The mark is
    /// kept on the container, so it is saved with the game. Only then does what is inside count for stocking.
    /// </summary>
    internal static class Scout
    {
        private const string MapKey = "QuartermasterSeen";
        private static float next;
        private static CondTrigger anything;
        private static readonly List<CondOwner> Found = new List<CondOwner>();

        internal static bool Ours(Ship ship)
        {
            CondOwner player = CrewSim.coPlayer;
            return ship == null || ship.strRegID == null || (player != null && player.OwnsShip(ship.strRegID));
        }

        private static bool Bin(CondOwner co)
        {
            return co != null && !co.bDestroyed && co.objContainer != null && co.objCOParent == null && co.tf != null
                && !co.IsHumanOrRobot && !co.HasCond("IsPlaceholder");
        }

        internal static bool Seen(CondOwner co) { return co.mapGUIPropMaps != null && co.mapGUIPropMaps.ContainsKey(MapKey); }

        /// <summary>The containers on this ship that someone has looked into.</summary>
        internal static List<CondOwner> Looked(Ship ship)
        {
            Found.Clear();
            if (anything == null) anything = DataHandler.GetCondTrigger("TIsLootSpawnOK");
            List<CondOwner> things = ship.GetCOs(anything, false, false, true);
            if (things != null) foreach (CondOwner co in things) if (Bin(co) && Seen(co) && !Rubbish.Furnace(co)) Found.Add(co);
            return Found;
        }

        internal static void Tick()
        {
            if (!Plugin.CheckBins.Value || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            CondOwner player = CrewSim.coPlayer;
            List<Ship> ships = CrewSim.GetAllLoadedShips();
            if (player == null || ships == null || CrewSim.objInstance == null) return;
            if (anything == null) anything = DataHandler.GetCondTrigger("TIsLootSpawnOK");
            int reach = Plugin.CheckReach.Value;
            foreach (Ship ship in ships)
            {
                if (ship == null || Ours(ship) || ship.LoadState < Ship.Loaded.Edit) continue;
                if (ship.objSS != null && ship.objSS.bIsBO) continue;                    // stations: not ours to rifle through
                List<CondOwner> people = ship.GetPeople(false);
                if (people == null || people.Count == 0) continue;
                List<CondOwner> crew = null;
                foreach (CondOwner who in people)
                {
                    if (who == null || !who.bAlive || who.tf == null) continue;
                    if (who != player && (who.Company == null || who.Company != player.Company)) continue;
                    if (crew == null) crew = new List<CondOwner>();
                    crew.Add(who);
                }
                if (crew == null) continue;
                List<CondOwner> things = ship.GetCOs(anything, false, false, true);
                if (things == null) continue;
                foreach (CondOwner co in things)
                {
                    if (!Bin(co) || Seen(co) || co.HasCond("IsLocked")) continue;       // a locked container shows nothing until it is opened
                    Room room = co.currentRoom ?? ship.GetRoomAtWorldCoords1(co.tf.position, false);
                    foreach (CondOwner who in crew)
                    {
                        // Walking into a compartment is looking round it. Out in the open (a breached hull, a
                        // bin set in a bulkhead), it takes being close with a clear view.
                        bool sees;
                        if (room != null && !room.Void) sees = who.currentRoom == room;
                        else sees = TileUtils.TileRange((Vector2)who.tf.position, co.tf.position) <= reach && Visibility.IsCondOwnerLOSVisible(who, co);
                        if (!sees) continue;
                        if (co.mapGUIPropMaps == null) co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
                        co.mapGUIPropMaps[MapKey] = new Dictionary<string, string> { { "by", who.strID } };
                        Jobs.Soon();
                        break;
                    }
                }
            }
        }
    }
}
