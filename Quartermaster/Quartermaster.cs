using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Ostranauts.UI.MegaToolTip;
using Ostranauts.UI.MegaToolTip.DataModules;
using Ostranauts.UI.MegaToolTip.DataModules.SubElements;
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
        public const string Version = "0.1.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, Docked;
        internal static ConfigEntry<float> Interval;
        internal static ConfigEntry<int> MostJobs, Load;
        internal static ConfigEntry<float> Reach;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true,
                "Create restocking jobs. Off: racks keep their lists but nothing is hauled to them.");
            Docked = Config.Bind("General", "Docked", true,
                "Also collect loose items from ships docked to yours, such as a wreck you are salvaging. Stations are never collected from.");
            Interval = Config.Bind("General", "Interval", 5f,
                new ConfigDescription("Seconds between looks for loose items to put away.", new AcceptableValueRange<float>(1f, 60f)));
            MostJobs = Config.Bind("General", "MostJobs", 12,
                new ConfigDescription("The most restocking jobs waiting at once. More are added as these are done.", new AcceptableValueRange<int>(1, 100)));

            Load = Config.Bind("Trips", "Load", 8,
                new ConfigDescription("The most items or stacks a crew member collects in one trip, if they can carry them. 1 = one trip per item.", new AcceptableValueRange<int>(1, 30)));
            Reach = Config.Bind("Trips", "Reach", 15f,
                new ConfigDescription("How far from the first item, in tiles, a crew member looks for more to collect on the same trip.", new AcceptableValueRange<float>(1f, 100f)));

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
            Log.LogInfo("Quartermaster " + Version + " loaded" + (failed > 0 ? " with " + failed + " part(s) unavailable." : "."));
        }

        private float looked = -100f;

        private void Update()
        {
            if (!Jobs.Hurry() && Time.unscaledTime - looked < Interval.Value && Time.unscaledTime >= looked) return;
            looked = Time.unscaledTime;
            try { Jobs.Look(); }
            catch (Exception e) { Once("Looking for items to put away failed", e); }
        }

        private static readonly HashSet<string> Reported = new HashSet<string>();

        /// <summary>Reports a fault once per place it happens, so a broken part cannot flood the log every tick.</summary>
        internal static void Once(string what, Exception e)
        {
            if (Reported.Add(what)) Log.LogError(what + " (reported once): " + e);
        }
    }

    /// <summary>The four actions the mod adds, each made from one of the game's own so it behaves like the rest.</summary>
    internal static class Actions
    {
        internal const string Keep = "ACTQmKeepStocked";    // on a container: remember what is inside
        internal const string Stop = "ACTQmStopStocking";   // on a container: forget the list
        internal const string Fetch = "ACTQmFetch";         // the job: pick a loose item up
        internal const string Store = "ACTQmStore";         // then: put it in the rack

        private static bool made, failed;

        /// <summary>True once the actions exist. They are made the first time they are wanted, when the game's data is loaded.</summary>
        internal static bool Ready()
        {
            if (made) return true;
            if (failed) return false;
            try
            {
                JsonInteraction panel, pickup;
                if (DataHandler.dictInteractions == null) return false;
                if (!DataHandler.dictInteractions.TryGetValue("GUISensor", out panel) || panel == null) return false;
                if (!DataHandler.dictInteractions.TryGetValue("PickupItemStack", out pickup) || pickup == null) return false;

                // Walk up to a thing and do something to it, with nothing opened afterwards.
                Add(Use(panel, Keep, "Keep Stocked", "[us] [is] setting [them] to be kept stocked.",
                    "Remembers the kinds of item in this container now. Crew on Haul duty will bring loose items of those kinds back to it."));
                Add(Use(panel, Stop, "Stop Stocking", "[us] [is] clearing the stock list on [them].",
                    "Forgets this container's stock list. Nothing more is hauled to it."));
                Add(Use(panel, Store, "Put Away", "[us] [is] putting things away in [them].", "Puts fetched items into this container."));

                // The game's own "pick up stack", as a job on the Haul duty.
                JsonInteraction fetch = pickup.Clone();
                fetch.strName = Fetch;
                fetch.strTitle = "Restock";
                fetch.strDesc = "[us] [is] fetching [them] to put away.";
                fetch.strTooltip = "Fetches a loose item for a kept-stocked container.";
                fetch.strDuty = "Haul";
                fetch.strMapIcon = "IcoHaul";
                Add(fetch);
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

        /// <summary>Offers "Keep Stocked" and "Stop Stocking" on a container. Not written to the save: the game rebuilds this list on load.</summary>
        internal static void Offer(CondOwner co)
        {
            if (co == null || co.aInteractions == null) return;
            if (!co.aInteractions.Contains(Keep)) co.aInteractions.Add(Keep);
            if (!co.aInteractions.Contains(Stop)) co.aInteractions.Add(Stop);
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

        /// <summary>A container that can be given a list: something with an inside, standing on the ship and not carried or worn.</summary>
        internal static bool Can(CondOwner co)
        {
            return co != null && co.objContainer != null && co.objCOParent == null && !co.IsHumanOrRobot;
        }

        internal static HashSet<string> Types(CondOwner rack)
        {
            Dictionary<string, string> map;
            string text;
            if (rack == null || rack.mapGUIPropMaps == null) return null;
            if (!rack.mapGUIPropMaps.TryGetValue(MapKey, out map) || map == null) return null;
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

        private static string Name(CondOwner co)
        {
            return string.IsNullOrEmpty(co.strNameFriendly) ? "The container" : co.strNameFriendly;
        }

        private static void Say(CondOwner crew, string text, string colour)
        {
            if (crew != null) crew.LogMessage(text, colour, crew.strID);
        }
    }

    /// <summary>Finds loose items that a rack wants, turns them into jobs, and finishes the job at the rack.</summary>
    internal static class Jobs
    {
        // Per crew member: the items they have fetched and not yet put away, and the racks they are already walking to.
        private static readonly Dictionary<string, List<string>> Carrying = new Dictionary<string, List<string>>();
        private static readonly Dictionary<string, HashSet<string>> Heading = new Dictionary<string, HashSet<string>>();
        private static readonly Dictionary<string, List<CondOwner>> Wanted = new Dictionary<string, List<CondOwner>>();
        private static readonly List<Ship> Ships = new List<Ship>();
        private static bool soon;

        /// <summary>Look again on the next frame instead of waiting out the interval.</summary>
        internal static void Soon() { soon = true; }

        internal static bool Hurry() { return soon; }

        internal static void Look()
        {
            soon = false;
            if (CrewSim.objInstance == null || CrewSim.objInstance.workManager == null) return;
            CondOwner crew = CrewSim.GetSelectedCrew();
            Ship home = crew != null ? crew.ship : null;
            if (home == null || !Actions.Ready()) return;

            Ships.Clear();
            Ships.Add(home);
            if (Plugin.Docked.Value)
            {
                IReadOnlyList<Ship> docked = home.GetAllDockedShips();
                if (docked != null)
                    for (int i = 0; i < docked.Count; i++)
                        if (docked[i] != null && !Ships.Contains(docked[i])) Ships.Add(docked[i]);
            }

            // Every container gets the two actions; the ones with a list are the racks to fill.
            CondTrigger anything = DataHandler.GetCondTrigger("TIsLootSpawnOK");
            foreach (List<CondOwner> list in Wanted.Values) list.Clear();
            bool any = false;
            foreach (Ship ship in Ships)
            {
                if (ship.LoadState < Ship.Loaded.Edit) continue;
                List<CondOwner> things = ship.GetCOs(anything, false, false, true);
                if (things == null) continue;
                foreach (CondOwner co in things)
                {
                    if (!Racks.Can(co)) continue;
                    Actions.Offer(co);
                    HashSet<string> types = Racks.Types(co);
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
            if (!any || !Plugin.Enabled.Value) return;

            WorkManager work = CrewSim.objInstance.workManager;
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
                    List<CondOwner> racks;
                    if (!Wanted.TryGetValue(item.strCODef, out racks) || racks.Count == 0) continue;
                    if (Racks.Marked(item)) continue;                               // a rack is not put away in a rack
                    if (work.COIDHasTasks(item.strID)) continue;                    // already someone's job, ours or the game's
                    if (Resting(item.strID)) continue;                              // just failed: give it a minute
                    if (OffLimits(ship, item)) continue;
                    if (For(item, racks) == null) continue;                         // nowhere with room
                    Task2 task = new Task2
                    {
                        strDuty = "Haul",
                        strInteraction = Actions.Fetch,
                        strTargetCOID = item.strID,
                        strName = "QmJob" + item.strID,
                        bManual = false
                    };
                    if (work.AddTask(task)) room--;
                }
            }
        }

        /// <summary>Items in a trade zone or a forbidden zone are left where they are.</summary>
        private static bool OffLimits(Ship ship, CondOwner item)
        {
            Vector3 at = item.tf.position;
            Tile tile = ship.GetTileAtWorldCoords1(at.x, at.y, false);
            JsonZone zone = tile != null ? tile.jZone : null;
            if (zone == null || zone.aTileConds == null) return false;
            return Array.IndexOf(zone.aTileConds, "IsZoneBarter") >= 0 || Array.IndexOf(zone.aTileConds, "IsZoneForbid") >= 0;
        }

        /// <summary>The nearest rack that lists this item and has room for it.</summary>
        private static CondOwner For(CondOwner item, List<CondOwner> racks)
        {
            CondOwner best = null;
            float bestDistance = float.MaxValue;
            Vector3 at = item.tf != null ? item.tf.position : Vector3.zero;
            foreach (CondOwner rack in racks)
            {
                if (rack == null || rack.objContainer == null || rack.tf == null) continue;
                if (!rack.objContainer.CanFit(item, false, true, false)) continue;
                float d = (rack.tf.position - at).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = rack; }
            }
            return best;
        }

        private static CondOwner For(CondOwner item)
        {
            List<CondOwner> racks;
            if (item == null || string.IsNullOrEmpty(item.strCODef)) return null;
            if (!Wanted.TryGetValue(item.strCODef, out racks)) return null;
            return For(item, racks);
        }

        // Items whose pick-up was planned as part of someone's trip, so that reaching them does not plan another.
        private static readonly Dictionary<string, string> Planned = new Dictionary<string, string>();   // item -> who planned it
        private static readonly System.Reflection.FieldInfo Pending = AccessTools.Field(typeof(WorkManager), "dictTasks2");
        private static readonly System.Reflection.MethodInfo Reserved = AccessTools.Method(typeof(WorkManager), "IsReservedByOtherClaim");
        private static readonly List<CondOwner> Trip = new List<CondOwner>();
        // Items a crew member could not carry, and when to try them again.
        private static readonly Dictionary<string, float> Rest = new Dictionary<string, float>();

        internal static bool Resting(string id)
        {
            float until;
            if (!Rest.TryGetValue(id, out until)) return false;
            if (Time.unscaledTime < until && until - Time.unscaledTime < 120f) return true;
            Rest.Remove(id);
            return false;
        }

        private static readonly List<CondOwner> One = new List<CondOwner>(1);

        /// <summary>Whether this crew member has somewhere to carry the item right now.</summary>
        internal static bool CanCarry(CondOwner crew, CondOwner item)
        {
            if (crew == null || item == null) return false;
            One.Clear();
            One.Add(item);
            bool can = crew.CanTakeItemsSimulated(One);
            One.Clear();
            return can;
        }
        private static readonly List<CondOwner> Stops = new List<CondOwner>();
        private static readonly List<Task2> Near = new List<Task2>();

        /// <summary>
        /// The crew member has gone to a loose item to pick it up. Plan the rest of the trip: more
        /// loose items nearby, as many as they can carry, then each rack those items belong in.
        /// </summary>
        internal static void Fetched(CondOwner crew, CondOwner item)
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
            if (!crew.CanTakeItemsSimulated(Trip))
            {
                // No free hand or pocket for it: the game will hand it over and it will fall straight back.
                // Do not walk to the rack for nothing, and leave the item alone for a while.
                carried.Remove(item.strID);
                Rest[item.strID] = Time.unscaledTime + 60f;
                crew.LogMessage(crew.strNameFriendly + " has no free hand to fetch " + (string.IsNullOrEmpty(item.strNameFriendly) ? "that" : item.strNameFriendly) + ".", "Badish", crew.strID);
                return;
            }
            CondOwner first = For(item);
            if (first != null) Stops.Add(first);
            try { More(crew, item); }
            catch (Exception e) { Plugin.Once("Planning a restocking trip failed", e); }

            HashSet<string> heading;
            if (!Heading.TryGetValue(crew.strID, out heading)) { heading = new HashSet<string>(); Heading[crew.strID] = heading; }
            foreach (CondOwner rack in Stops)
            {
                if (!heading.Add(rack.strID)) continue;     // already on their way there
                Interaction store = DataHandler.GetInteraction(Actions.Store);
                if (store != null) crew.QueueInteraction(rack, store);
            }
        }

        /// <summary>Adds waiting restocking jobs near the first item to this trip, nearest first, while the crew member can carry them.</summary>
        private static void More(CondOwner crew, CondOwner item)
        {
            int most = Plugin.Load.Value;
            if (most <= 1 || item.tf == null || Pending == null) return;
            WorkManager work = CrewSim.objInstance.workManager;
            Dictionary<string, List<Task2>> pending = Pending.GetValue(work) as Dictionary<string, List<Task2>>;
            List<Task2> haul;
            if (pending == null || !pending.TryGetValue("Haul", out haul) || haul == null) return;

            Vector3 from = item.tf.position;
            float reach = Plugin.Reach.Value * Plugin.Reach.Value;
            Near.Clear();
            foreach (Task2 task in haul)
            {
                if (task == null || task.strInteraction != Actions.Fetch || task.strTargetCOID == item.strID) continue;
                CondOwner other;
                if (!DataHandler.mapCOs.TryGetValue(task.strTargetCOID, out other) || other == null || other.tf == null) continue;
                if (other.objCOParent != null || (other.tf.position - from).sqrMagnitude > reach) continue;
                if (Reserved != null && (bool)Reserved.Invoke(work, new object[] { task, null })) continue;      // someone else is weighing it up
                Near.Add(task);
            }
            Near.Sort((a, b) =>
                (DataHandler.mapCOs[a.strTargetCOID].tf.position - from).sqrMagnitude.CompareTo((DataHandler.mapCOs[b.strTargetCOID].tf.position - from).sqrMagnitude));

            foreach (Task2 task in Near)
            {
                if (Trip.Count >= most) break;
                CondOwner other = DataHandler.mapCOs[task.strTargetCOID];
                CondOwner rack = For(other);
                if (rack == null) continue;
                Trip.Add(other);
                if (!crew.CanTakeItemsSimulated(Trip)) { Trip.RemoveAt(Trip.Count - 1); continue; }
                Interaction fetch = DataHandler.GetInteraction(Actions.Fetch);
                if (fetch == null) { Trip.RemoveAt(Trip.Count - 1); break; }
                work.ClaimBatchTask(task, fetch, other);
                Planned[other.strID] = crew.strID;
                crew.QueueInteraction(other, fetch);
                if (!Stops.Contains(rack)) Stops.Add(rack);
            }
        }

        /// <summary>The crew member is at the rack. Move what they fetched for it from their hands and pockets into it.</summary>
        internal static void Stored(CondOwner crew, CondOwner rack)
        {
            if (crew == null || rack == null || string.IsNullOrEmpty(crew.strID)) return;
            HashSet<string> heading;
            if (Heading.TryGetValue(crew.strID, out heading)) heading.Remove(rack.strID);
            if (heading == null || heading.Count == 0)
            {
                // The trip is over. Anything planned for it and never reached goes back to being an ordinary job.
                List<string> stale = null;
                foreach (KeyValuePair<string, string> p in Planned)
                    if (p.Value == crew.strID) (stale ?? (stale = new List<string>())).Add(p.Key);
                if (stale != null) foreach (string id in stale) Planned.Remove(id);
            }
            List<string> carried;
            if (!Carrying.TryGetValue(crew.strID, out carried) || rack.objContainer == null) return;
            HashSet<string> types = Racks.Types(rack);
            for (int i = carried.Count - 1; i >= 0; i--)
            {
                CondOwner item;
                if (!DataHandler.mapCOs.TryGetValue(carried[i], out item) || item == null || item.bDestroyed)
                {
                    carried.RemoveAt(i);
                    continue;
                }
                if (item.coStackHead != null) item = item.coStackHead;     // it joined a stack they were carrying
                if (item.RootParent() != crew) { carried.RemoveAt(i); continue; }   // no longer on them
                if (types == null || !types.Contains(item.strCODef)) continue;      // for another rack
                carried.RemoveAt(i);
                if (!rack.objContainer.CanFit(item, false, true, false))
                {
                    crew.DropCO(item, false);       // full: put it down here, where it will be seen
                    continue;
                }
                item.RemoveFromCurrentHome();
                CondOwner left = rack.AddCO(item, false, true, false);
                if (left != null) left = crew.AddCO(left, false, true, false);
                if (left != null) crew.DropCO(left, false);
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
                string name = __instance.strName;
                if (name.Length < 6 || name[3] != 'Q' || name[4] != 'm') return;        // not one of ours: the common case, kept cheap
                if (name == Actions.Keep) Racks.Keep(__instance.objUs, __instance.objThem);
                else if (name == Actions.Stop) Racks.Stop(__instance.objUs, __instance.objThem);
                else if (name == Actions.Fetch) Jobs.Fetched(__instance.objUs, __instance.objThem);
                else if (name == Actions.Store) Jobs.Stored(__instance.objUs, __instance.objThem);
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
    /// job, walks to the item, cannot lift it, and the job comes round again for ever.
    /// </summary>
    [HarmonyPatch(typeof(WorkManager), "PrepareTaskCandidate")]
    internal static class WhoCanCarry
    {
        private static void Postfix(CondOwner co, Task2 task, ref object __result)
        {
            try
            {
                if (__result == null || task == null || task.strInteraction != Actions.Fetch || co == null) return;
                CondOwner item;
                if (!DataHandler.mapCOs.TryGetValue(task.strTargetCOID, out item) || item == null) return;
                if (!Jobs.CanCarry(co, item)) __result = null;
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
                if (types == null) return;
                NumbElement row = UnityEngine.Object.Instantiate(____numberElement, ____tfNumbContainer).GetComponent<NumbElement>();
                if (row == null) return;
                string names = Racks.Names(co);
                Condition like = DataHandler.GetCond("StatGasTemp");
                Color colour = like != null ? DataHandler.GetColor(like.strColor) : Color.white;
                row.SetData("Keeps stocked", "Quartermaster", types.Count == 1 ? "1 kind" : types.Count + " kinds",
                    "Kept stocked with: " + (string.IsNullOrEmpty(names) ? "(unnamed items)" : names) + ". Crew on Haul duty bring loose ones back here.", colour);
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
    /// A kept-stocked container is left out of that, so it only ever receives what is on its list.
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
                    if (Racks.Marked(__result[i])) __result.RemoveAt(i);
            }
            catch (Exception e)
            {
                Plugin.Once("Keeping other items out of stocked containers failed", e);
            }
        }
    }
}
