using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using BepInEx;
using HarmonyLib;
using Ostranauts.Inventory;
using Ostranauts.Ships;
using Quartermaster.Model;
using UnityEngine;

namespace Quartermaster
{
    /// <summary>How much is written about haul trips.</summary>
    internal enum HaulTrace { Off, Trips, Steps }

    /// <summary>Reads a live crew member, or a thing lying loose, into the fill-order model. Changes nothing.</summary>
    internal static class Live
    {
        private static readonly Dictionary<CondOwner, Thing> Seen = new Dictionary<CondOwner, Thing>();
        private const int Deepest = 12;

        static Live()
        {
            // The game's own stacking test has the last word on two things of a kind (Larder refuses food of other freshness).
            // A stack the live game counts as full says nothing either way, since the model may be counting it fuller or emptier.
            Loadout.Unstackable = (t, x) =>
            {
                CondOwner a = t.Source as CondOwner, b = x.Source as CondOwner;
                if (a == null || b == null || a == b || a.bDestroyed || b.bDestroyed) return false;
                if (!a.bFreezeConds && a.StackCount >= a.nStackLimit) return false;
                return a.CanStackOnItem(b) == 0;
            };
        }

        /// <summary>The crew member as they stand. Units listed in <paramref name="trip"/> (unit id to load number) are counted as the trip's, not theirs.</summary>
        internal static Loadout Of(CondOwner crew, Dictionary<string, int> trip)
        {
            Seen.Clear();
            try { return new Loadout(Wrap(crew, null, trip, 0)) { UseBags = Bags.On }; }
            finally { Seen.Clear(); }
        }

        internal static Thing Item(CondOwner co)
        {
            Seen.Clear();
            try { return Wrap(co, null, null, 0); }
            finally { Seen.Clear(); }
        }

        private static Thing Wrap(CondOwner co, Thing parent, Dictionary<string, int> trip, int depth)
        {
            Thing t;
            if (Seen.TryGetValue(co, out t)) return t;
            t = new Thing
            {
                Id = co.strID, Def = co.strCODef, Name = Hauls.Name(co), Count = Math.Max(1, co.StackCount), Limit = Math.Max(1, co.nStackLimit),
                Freeze = co.bFreezeConds && !(co.ship is BarterZoneShip), SlotLocked = co.bSlotLocked, Person = co.Crew != null, Source = co, Parent = parent
            };
            Seen[co] = t;
            Item it = co.Item;
            t.Space = it != null ? Math.Max(1, it.nWidthInTiles * it.nHeightInTiles) : 1;
            PairXY wh = GUIInventoryItem.GetWidthHeightForCO(co);
            t.W = Math.Max(1, wh.x);
            t.H = Math.Max(1, wh.y);
            t.Mass = co.GetTotalMass();
            t.Bag = co.HasCond("IsBackpack") ? 3 : co.HasCond("IsCrate") ? 2 : co.HasCond("IsToolBox") ? 1 : 0;
            if (co.mapSlotEffects != null)
            {
                List<KeyValuePair<string, Effect>> keys = new List<KeyValuePair<string, Effect>>(co.mapSlotEffects.Count);
                foreach (KeyValuePair<string, JsonSlotEffects> kv in co.mapSlotEffects)
                    if (kv.Value != null) keys.Add(new KeyValuePair<string, Effect>(kv.Key, new Effect { Primary = kv.Value.strSlotPrimary, Secondary = kv.Value.aSlotsSecondary }));
                t.SetKeys(keys);
            }
            if (trip != null && trip.Count > 0)
                foreach (CondOwner u in co.StackAsList)
                {
                    int l;
                    if (u == null || !trip.TryGetValue(u.strID, out l)) continue;
                    if (t.Loads == null) t.Loads = new Dictionary<int, int>();
                    int had;
                    t.Loads.TryGetValue(l, out had);
                    t.Loads[l] = had + 1;
                }
            if (depth > Deepest) return t;
            if (co.compSlots != null)
            {
                t.Bays = new List<Bay>();
                foreach (Slot s in co.GetSlots(false))       // the game's own overflow order for this crew member
                {
                    if (s == null || s.aCOs == null) continue;
                    Bay b = new Bay { Name = s.strName, Hold = s.bHoldSlot, Stacks = s.bAllowStacks, Depth = s.nDepth, Owner = t, Items = new Thing[s.aCOs.Length] };
                    for (int i = 0; i < s.aCOs.Length; i++)
                    {
                        CondOwner o = s.aCOs[i];
                        if (o == null) continue;
                        Thing ot = Wrap(o, t, trip, depth + 1);
                        b.Items[i] = ot;
                        if (o.slotNow == s) ot.In = b;
                    }
                    t.Bays.Add(b);
                }
            }
            Container c = co.objContainer;
            if (c != null && c.gridLayout != null && c.gridLayout.gridID != null)
            {
                Ostranauts.Inventory.GridLayout g = c.gridLayout;        // Unity has one of its own
                Pack p = new Pack
                {
                    W = g.gridMaxX, H = g.gridMaxY, Locked = co.HasCond("IsLocked"), Infinite = co.HasCond("IsInfiniteContainer"),
                    Stacking = c.bAllowStacking, Owner = t
                };
                p.Used = new bool[p.W, p.H];
                for (int x = 0; x < p.W; x++)
                    for (int y = 0; y < p.H; y++) p.Used[x, y] = g.gridID[x, y] != null;
                CondTrigger ct = c.ctAllowed;
                if (ct != null)
                    p.Allows = x =>
                    {
                        CondOwner xc = x.Source as CondOwner;
                        return xc != null && ct.Triggered(xc, null, false);
                    };
                ICollection<CondOwner> inside = c.ContainedCOs;
                if (inside != null)
                    foreach (CondOwner o in inside)
                        if (o != null && !o.bDestroyed && o.coStackHead == null) p.Contents.Add(Wrap(o, t, trip, depth + 1));
                t.Pack = p;
            }
            return t;
        }
    }

    /// <summary>
    /// Haul trips planned by the fill-order model and followed through. Takes over the game's CondOwner.HandleHaulTask:
    /// the first item is the job the game handed out; more waiting haul jobs nearby are added while the whole trip fits
    /// without a swap; each item gets its own spot in a stockpile zone; the crew member walks to each spot and puts that
    /// item down there. Jobs stay haul jobs until their item is down.
    /// </summary>
    internal static partial class Hauls
    {
        /// <summary>Put: into a container or rack, by the restocking job's own last step.</summary>
        internal enum Kind { Pick, Walk, Drop, Put }
        internal enum State { Waiting, Carried, Down, Skipped }

        internal sealed class Dest
        {
            internal Ship Ship;
            internal JsonZone Zone;
            internal Tile Tile;
            internal int Index;
            internal Vector3 At;
            internal CondOwner Stack;
            /// <summary>The container or rack it goes into, if not onto the deck.</summary>
            internal CondOwner Box;
            internal List<int> Cells;
            /// <summary>As the ledger knows the spot.</summary>
            internal string Key { get { return Box != null ? RoomLedger.In(Box.strID) : RoomLedger.At(Ship != null ? Ship.strRegID : null, Index); } }
        }

        internal sealed class Step
        {
            internal Trip Trip;
            internal Load Load;
            internal Kind Kind;
            internal Interaction IA;
            internal bool Done, Cut, Ours;
            /// <summary>A pick-up stopped before the hand-over, because as things now stand it would not fit, or there is nothing to fetch.</summary>
            internal bool Held;
            internal string Why, Before, Dragged;
            /// <summary>The bag it was put straight into.</summary>
            internal string Bag;
            internal Fill Want;
        }

        internal sealed class Load
        {
            internal int Index, Count, Splits;
            internal Task2 Job;
            internal CondOwner Item;
            internal string ItemId, Name, Why, Landed;
            internal List<string> Units;
            internal Dest To;
            internal Fill Want;
            internal Step Pick, Walk, Drop;
            internal State State;
            internal bool Back;
            /// <summary>An action in no queue that holds the job of a carried load whose drop the game called off.</summary>
            internal Interaction Hold;
            /// <summary>Mined pieces on top of a stack that is not all mined: put down one at a time (DropItem), not as a stack.</summary>
            internal bool Single;

            // With Reserve (Reserves.cs): how often a drop of it came to nothing, why each time, and the spots that were no good.
            internal int Tries, Downs;
            internal readonly List<string> Faults = new List<string>();
            internal readonly HashSet<string> Shut = new HashSet<string>();
            /// <summary>Picked up again after an interruption: having no drop queued is not a failure.</summary>
            internal bool Fresh;
            /// <summary>On its way to be set down on the deck outside the zones; Here: where the hauler stands.</summary>
            internal bool Set, Here;
            /// <summary>Everything was tried: it stays with the hauler.</summary>
            internal bool Kept, GaveUp;
        }

        internal sealed class Trip
        {
            internal string Id;
            internal CondOwner Crew;
            internal string CrewId, ShipId;
            internal double Started;
            internal readonly List<Load> Loads = new List<Load>();
            internal int Replans;
            internal bool Leftovers, Ended;
            /// <summary>Something did not go in the bag it was meant for: the rest is planned by hands and the drag slot.</summary>
            internal bool NoBags;
            /// <summary>"full" or "run-out" for a miner's trip with the ore they mined: everything is carried from the start and no load has a job.</summary>
            internal string Unload;
            /// <summary>"order" once the game called off one of its steps (an order, an emergency, sleep), until it is picked up again.</summary>
            internal string Stop;
            /// <summary>Game time it began waiting to be picked up again (0: not waiting), and that of its first wait.</summary>
            internal double Suspended, Since;

            /// <summary>Hauling/Reserve as it was when the trip began, and what the trip is for.</summary>
            internal bool Reserve;
            internal Purpose For = Purpose.Haul;
            /// <summary>A restocking trip with a garbage furnace for a rack. For the trace; not kept through a save.</summary>
            internal bool Trash;
            /// <summary>Begun with auto-task off: only what they were told to do, and never resumed.</summary>
            internal bool ByHand;
            /// <summary>Its room and its jobs are given up; what is still carried is put away when the hauler is next idle on auto-task.</summary>
            internal bool Dormant;
            /// <summary>Loaded from a save with its steps under way, for someone with auto-task off: goes on once by itself.</summary>
            internal bool Again;
            /// <summary>The player has been told what is still carried.</summary>
            internal bool Said;
            /// <summary>Game time something was last picked up or put down, it was last looked at, and last picked up again.</summary>
            internal double Moved, Seen, Resumed;
            /// <summary>Times it was picked up again since anything was last picked up or put down, and the game time it is left alone until after too many.</summary>
            internal int Goes;
            internal double Until;
            /// <summary>One that was broken off with things still carried, set aside for this one.</summary>
            internal Trip Before;
        }

        private static readonly Dictionary<string, Trip> Trips = new Dictionary<string, Trip>();
        private static readonly Dictionary<Interaction, Step> Steps = new Dictionary<Interaction, Step>();
        private static readonly Dictionary<string, float> Rest = new Dictionary<string, float>();
        private static readonly HashSet<string> GaveBack = new HashSet<string>();
        private static readonly System.Reflection.FieldInfo Unclaimed = AccessTools.Field(typeof(WorkManager), "dictTasks2");
        private static readonly System.Reflection.MethodInfo Reserved = AccessTools.Method(typeof(WorkManager), "IsReservedByOtherClaim");
        private static readonly System.Reflection.MethodInfo Failed = AccessTools.Method(typeof(WorkManager), "FailTask",
            new[] { typeof(Task2), typeof(CondOwner), typeof(CondOwner), typeof(string), typeof(string) });
        private static readonly System.Random Ids = new System.Random();

        /// <summary>The drop being carried out now, so the game's DropCO can be pointed at its tile.</summary>
        internal static Step Steer;
        private static bool dirty;
        private static float pulsed;
        /// <summary>Game seconds an interrupted trip waits for its hauler to be idle on auto-task before its jobs go back.</summary>
        private const double Wait = 600.0;

        /// <summary>Has a trip that is not over, other than one being left alone for a while.</summary>
        internal static bool Under(CondOwner crew)
        {
            Trip t;
            return Trips.TryGetValue(crew.strID, out t) && StarSystem.fEpoch >= t.Until;
        }

        internal static bool On { get { return Plugin.Planner.Value && !Plugin.GivingWay; } }

        internal static string Name(CondOwner co)
        {
            if (co == null) return "?";
            return !string.IsNullOrEmpty(co.strNameFriendly) ? co.strNameFriendly : co.strName;
        }

        // ---- capacity, for claims and for restocking ----

        private static CondOwner cachedCrew;
        private static int cachedFrame = -1;
        private static Loadout cached;

        private static Loadout Now(CondOwner crew)
        {
            if (cached == null || crew != cachedCrew || Time.frameCount != cachedFrame)
            {
                Trip t;
                cached = Live.Of(crew, Trips.TryGetValue(crew.strID, out t) && !t.Dormant ? Units(t) : null);       // a new trip will not count them as its own
                cachedCrew = crew;
                cachedFrame = Time.frameCount;
            }
            return cached;
        }

        /// <summary>The model's answer for picking this item up now: null if it fits, else a reason code.</summary>
        internal static string Fits(CondOwner crew, CondOwner item)
        {
            return Now(crew).Clone().Take(Loadout.Fresh(Live.Item(item)).Tag(0)).Why;
        }

        /// <summary>Whether all these items can be picked up in turn, by room alone (for restocking trips).</summary>
        internal static bool CanTake(CondOwner crew, List<CondOwner> items)
        {
            List<Thing> things = new List<Thing>(items.Count);
            double mass = 0.0;
            foreach (CondOwner co in items)
            {
                Thing t = Live.Item(co);
                things.Add(t);
                mass += t.Mass;
            }
            if (items.Count > 1 && Bags.On && mass > Kilos(crew)) return false;
            foreach (Fill f in Now(crew).Run(things)) if (!f.Ok) return false;
            return true;
        }

        /// <summary>
        /// How much more they can carry before the game has them "Struggling" (half speed; not far beyond it, unable to move).
        /// It goes by weight in the ship's own gravity, so in free fall there is no limit.
        /// </summary>
        private static double Kilos(CondOwner crew)
        {
            double g = crew.ship != null ? crew.ship.Gravity : 0.0;
            CondRule rule = crew.GetCondRule("StatEncumbrance");
            if (g <= 0.0001 || rule == null || rule.aThresholds == null) return double.MaxValue;
            foreach (CondRuleThresh t in rule.aThresholds)
                if (t != null && t.strLootNew == "CONDDcEncumbrance03") return Math.Max(0.0, t.fMin * rule.Modifier / g - crew.GetCondAmount("StatMass"));
            return double.MaxValue;
        }

        private static string RestKey(CondOwner crew, CondOwner item) { return crew.strID + "|" + item.strID; }

        internal static bool Resting(CondOwner crew, CondOwner item)
        {
            if (crew == null || item == null) return false;
            if (SetDown(item)) return true;
            return Resting(RestKey(crew, item)) || Resting("|" + item.strID);
        }

        private static bool Resting(string k)
        {
            float until;
            if (!Rest.TryGetValue(k, out until)) return false;
            if (Time.unscaledTime < until && until - Time.unscaledTime < 120f) return true;
            Rest.Remove(k);
            return false;
        }

        private static void Rested(CondOwner crew, CondOwner item)
        {
            if (Rest.Count > 500) Rest.Clear();
            Rest[RestKey(crew, item)] = Time.unscaledTime + 60f;
        }

        /// <summary>A trip came to nothing though nobody called it off: its things are left alone for a minute.</summary>
        /// <param name="everyone">By all the crew (it was picked up and not put down), not just this one (who could not pick it up).</param>
        private static void BackOff(Trip t, bool everyone)
        {
            if (Rest.Count > 500) Rest.Clear();
            string who = everyone ? "|" : t.CrewId + "|";
            foreach (Load l in t.Loads)
            {
                Rest[who + l.ItemId] = Time.unscaledTime + 60f;
                if (l.Job != null && l.Job.strTargetCOID != null) Rest[who + l.Job.strTargetCOID] = Time.unscaledTime + 60f;
                if (l.Units != null) foreach (string id in l.Units) Rest[who + id] = Time.unscaledTime + 60f;
            }
            Plugin.Log.LogInfo("Haul " + t.Id + ", " + Name(t.Crew) + ": nothing was put away. " + (t.Loads.Count == 1 ? t.Loads[0].Name + " is" : "Its things are") + " left alone for a minute.");
        }

        /// <summary>
        /// In someone's hands, pockets or bags. Asked of the stack: the game marks only the top piece of a stack in a hand or
        /// the drag slot as carried, so a piece under it looks as if it lay loose where they stand.
        /// </summary>
        internal static bool OnSomeone(CondOwner co)
        {
            CondOwner head = co.coStackHead ?? co;
            if (head.objCOParent == null) return false;
            CondOwner root = head.RootParent();
            return root == null || root.IsHumanOrRobot;
        }

        // ---- planning ----

        /// <summary>
        /// The game has handed this crew member a haul job (CondOwner.HandleHaulTask, after its own claim and route check).
        /// True if the trip was planned here; <paramref name="result"/> is then what the game's routine would return.
        /// False leaves it to the game.
        /// </summary>
        internal static bool Plan(CondOwner crew, Task2 task, ref bool result)
        {
            if (!On || crew == null || task == null || crew.ship == null || CrewSim.objInstance == null || CrewSim.system == null) return false;
            Interaction claim = task.GetIA();
            CondOwner item = claim != null ? claim.objThem : null;
            // A job can name a piece under the top of a stack (its own stack was put down onto another, say). The game picks up
            // the whole stack, so the stack is what is planned for.
            if (item != null && item.coStackHead != null) item = item.coStackHead;
            if (item != null && (OnSomeone(item) || FinishedHauls.Home(crew, item))) { Nothing(crew, task, item); result = true; return true; }
            if (item == null || item.tf == null || string.IsNullOrEmpty(item.strID) || !WorkManager.CTHaul.Triggered(item)) return false;
            Ship claimShip = CrewSim.system.GetShipByRegID(task.strTileShip);
            if (claimShip == null || claimShip.aTiles == null || task.nTile < 0 || task.nTile >= claimShip.aTiles.Count) return false;
            Tile claimTile = claimShip.aTiles[task.nTile];
            if (claimTile == null) return false;
            if (DataHandler.GetInteraction("PickupItemStack") == null || DataHandler.GetInteraction("Walk") == null || DataHandler.GetInteraction("DropItemStack") == null) return false;
            WorkManager work = CrewSim.objInstance.workManager;

            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            Trip trip = New(crew, Purpose.Haul);
            Start(trip);                        // one still open (waiting after an interruption) is closed, or set aside with what it carries
            Loadout start = Live.Of(crew, null);
            Thing first = Live.Item(item);
            Fill f0 = start.Clone().Take(Loadout.Fresh(first).Tag(0));
            if (f0.Why != null)
            {
                Leave(trip);
                Refuse(work, trip, task, item, f0.Why, f0.Want, Spoken(f0, item, start), clock);
                result = true;
                return true;
            }

            Places places = new Places(crew);
            string none;
            Dest d0 = places.Find(item, 0, out none);
            if (d0 == null && !trip.Reserve) d0 = Places.FromTile(claimShip, claimTile);
            JsonZone lies = ZoneOf(item);
            if (lies != null && Places.Stockpile(lies) && Places.Takes(lies, item) && (d0 == null || d0.Zone == lies))
            {
                // Its own kind's zone is full, so it would only be moved about in the zone it is in.
                Leave(trip);
                Nothing(crew, task, item);
                result = true;
                return true;
            }
            if (d0 == null)
            {
                // Nowhere it can all go down that is not promised to somebody: it stays where it is, for everyone, for a minute.
                Leave(trip);
                Refuse(work, trip, task, item, none, null, none == "no-zone" ? "No haul zone takes " + Name(item) + "." : "No haul zone has room for " + Name(item) + ", counting what is on its way there.", clock);
                Rest["|" + item.strID] = Time.unscaledTime + 60f;
                result = true;
                return true;
            }
            List<Thing> near = new List<Thing>();
            Dictionary<Thing, Task2> jobs = new Dictionary<Thing, Task2>();
            int most = Math.Min(Plugin.Load.Value, Planning.Ceiling);
            float reach = 0f, carry = -1f;
            // Someone with auto-task off does the one thing they were given and stops: no extra items on the trip.
            if (!crew.HasCond("IsAIManual") && most > 1) Gather(work, crew, task, item, d0, near, jobs, out reach, out carry);
            Dictionary<int, Dest> dests = new Dictionary<int, Dest>();
            Choice choice = Planning.Choose(start, first, near, most, stacks => places.For(stacks, d0, ref dests), start.UseBags ? Kilos(crew) : double.MaxValue);
            Fill(trip, choice, task, jobs, dests, d0);

            foreach (Load l in trip.Loads)
            {
                Interaction pick = DataHandler.GetInteraction("PickupItemStack");
                if (l.Index > 0) work.ClaimBatchTask(l.Job, pick, l.Item);
                else l.Job.SetIA(pick);                     // the claim's own action, so a pick-up the game clears lets the job go
                l.Pick = Add(trip, l, Kind.Pick, pick);
                Queue(crew, l.Item, l.Pick);
            }
            // Drops nearest first from the last pick-up, each with its own walk.
            Nearest(trip, trip.Loads[trip.Loads.Count - 1].Item.tf.position);
            clock.Stop();
            HaulLog.Plan(trip, choice, reach, carry, clock.Elapsed.TotalMilliseconds);
            Tally(trip);
            result = false;                                 // as the game's routine: the crew member is busy now
            return true;
        }

        /// <summary>A trip could not be laid out after all (a fault in it): nothing of it is left behind, and the game makes its own trip of the job.</summary>
        internal static void Undo(CondOwner crew, Task2 task, Interaction claim)
        {
            Trip t;
            if (crew == null || crew.strID == null || !Trips.TryGetValue(crew.strID, out t)) return;
            Leave(t);
            Book.Release(t.Id);
            foreach (Load l in t.Loads)
            {
                foreach (Step s in StepsOf(l))
                {
                    crew.aQueue.Remove(s.IA);
                    Steps.Remove(s.IA);
                }
                if (l.Job != null && l.Job != task) CrewSim.objInstance.workManager.UnclaimTask(l.Job);
            }
            task.SetIA(claim);
        }

        private static Trip New(CondOwner crew, Purpose what)
        {
            return new Trip
            {
                Id = Ids.Next(0x10000).ToString("x4"), Crew = crew, CrewId = crew.strID, ShipId = crew.ship.strRegID, Started = StarSystem.fEpoch, Moved = StarSystem.fEpoch,
                Seen = StarSystem.fEpoch, Reserve = Reserving, For = what, ByHand = crew.HasCond("IsAIManual")
            };
        }

        /// <summary>The trip's loads from what was chosen, with room kept for each.</summary>
        private static void Fill(Trip trip, Choice choice, Task2 task, Dictionary<Thing, Task2> jobs, Dictionary<int, Dest> dests, Dest d0)
        {
            for (int i = 0; i < choice.Picks.Count; i++)
            {
                Thing t = choice.Picks[i];
                CondOwner co = (CondOwner)t.Source;
                Load l = new Load
                {
                    Index = i, Item = co, ItemId = co.strID, Name = Name(co), Count = Math.Max(1, co.StackCount), Units = UnitIds(co),
                    Job = i == 0 ? task : jobs[t], To = dests.ContainsKey(i) ? dests[i] : d0, Want = choice.Fills[i]
                };
                trip.Loads.Add(l);
                Claim(trip, l, l.Count);
            }
        }

        /// <summary>
        /// A miner's trip with the ore they mined (Mined.Unload): the putting-down half of a haul trip. Each stack gets its own
        /// spot in a stockpile zone on the player's ship, one the crew member can walk to now; a stack with none stays with them.
        /// Null if they are on their way, else why none of it can go. <paramref name="setOut"/> runs once it is sure there is
        /// somewhere to go, before anything is queued.
        /// </summary>
        internal static string Unload(CondOwner crew, List<Mined.Pile> piles, string why, Action setOut)
        {
            if (crew.Pathfinder == null || CrewSim.system == null) return "no-route";
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            bool air = crew.HasAirlockPermission(false);
            Func<Tile, bool> way = t => t != null && t.coProps != null && crew.Pathfinder.CheckGoal(t, 0f, t.coProps, air).HasPath;
            Trip trip = New(crew, Purpose.Mined);
            trip.Unload = why;
            Places places = new Places(crew, true);
            string bad = "no-zone";
            foreach (Mined.Pile p in piles)
            {
                string no;
                Dest d = places.Reach(p.Head, p.Units.Count, way, out no);
                if (d == null) { bad = Unloading.Worst(bad, no); continue; }
                trip.Loads.Add(new Load
                {
                    Index = trip.Loads.Count, Item = p.Head, ItemId = p.Units[p.Units.Count - 1], Name = Name(p.Head), Count = p.Units.Count, Units = p.Units,
                    To = d, State = State.Carried, Single = !p.Whole
                });
            }
            if (trip.Loads.Count == 0) return bad;
            setOut();
            Start(trip);
            foreach (Load l in trip.Loads) Claim(trip, l, l.Count);
            Nearest(trip, crew.tf.position);
            if (!Pending(trip))
            {
                Leave(trip);
                Book.Release(trip.Id);
                foreach (Load l in trip.Loads) foreach (Step s in StepsOf(l)) Steps.Remove(s.IA);
                return "no-route";
            }
            clock.Stop();
            HaulLog.Unload(trip, piles.Count - trip.Loads.Count, clock.Elapsed.TotalMilliseconds);
            return null;
        }

        /// <summary>There is nothing to haul: it lies where a haul would take it, or someone has it. No trip; a job that is done goes.</summary>
        private static void Nothing(CondOwner crew, Task2 task, CondOwner item)
        {
            WorkManager work = CrewSim.objInstance.workManager;
            work.UnclaimTask(task);
            if (Plugin.DropFinished.Value && FinishedHauls.Home(crew, item)) work.RemoveTask(task);
            else Rested(crew, item);
            if (task.strTargetCOID != null) Rest[crew.strID + "|" + task.strTargetCOID] = Time.unscaledTime + 60f;
            work.IdleAdd(crew);
        }

        /// <summary>A job of the trip goes back on the list, unless its thing lies where a haul would take it: then it is over.</summary>
        private static void GiveBack(WorkManager work, CondOwner crew, Task2 job)
        {
            bool home = false;
            try { home = FinishedHauls.Home(crew, job); }
            catch (Exception e) { Plugin.Once("Checking for a finished haul job failed", e); }
            work.UnclaimTask(job);
            if (home) work.RemoveTask(job);
        }

        /// <summary>Queues the drops nearest first from here, each with its own walk.</summary>
        private static void Nearest(Trip trip, Vector3 at) { Nearest(trip, at, trip.Loads); }

        private static void Nearest(Trip trip, Vector3 at, List<Load> which)
        {
            List<Load> todo = new List<Load>(which);
            while (todo.Count > 0)
            {
                Load next = todo[0];
                float best = float.MaxValue;
                foreach (Load l in todo)
                {
                    float d = l.To != null ? (l.To.At - at).sqrMagnitude : float.MaxValue / 2f;
                    if (d < best) { best = d; next = l; }
                }
                todo.Remove(next);
                QueueDrop(trip, next, next.Item);
                if (next.To != null) at = next.To.At;
            }
        }

        /// <summary>The first item cannot be hauled as things stand: the job goes back, red, with the reason, and rests for this crew member.</summary>
        private static void Refuse(WorkManager work, Trip trip, Task2 task, CondOwner item, string code, string carry, string reason, System.Diagnostics.Stopwatch clock)
        {
            CondOwner crew = trip.Crew;
            work.UnclaimTask(task);
            bool failed = false;
            if (Failed != null)
            {
                try
                {
                    Interaction haul = DataHandler.GetInteraction("ACTHaulItem");
                    Failed.Invoke(work, new object[] { task, crew, item, reason, haul != null ? haul.strTitle : "Haul" });
                    failed = true;
                }
                catch (Exception e) { Plugin.Once("Marking a refused haul job failed", e); }
            }
            if (!failed)
            {
                work.TintTask(task, Color.red);
                task.strStatus = "Last attempt by " + crew.strNameFriendly + "\n" + reason;
            }
            Rested(crew, item);
            work.IdleAdd(crew);
            clock.Stop();
            HaulLog.Refused(trip, item, code, carry, reason, clock.Elapsed.TotalMilliseconds);
        }

        /// <summary>A refusal in words, for the job's status line.</summary>
        private static string Spoken(Fill f, CondOwner item, Loadout start)
        {
            string what = Name(item);
            string bags = f.Bags != null ? f.Bags + ". " : "";
            if (f.Swap) return what + " would only go in the drag slot, and " + (f.Swapped != null ? f.Swapped.Label : "what is dragged") + " would be dropped for it. " + bags + start.Describe();
            if (f.Left > 0) return "No free hand or room for " + what + ". " + bags + start.Describe();
            if (f.Own) return what + " would join the same kind already carried, and a haul puts the whole stack down. " + start.Describe();
            return "Cannot carry " + what + ".";
        }

        /// <summary>Waiting haul jobs near the first item, nearest first, that this crew member may take along.</summary>
        private static void Gather(WorkManager work, CondOwner crew, Task2 task, CondOwner item, Dest d0, List<Thing> near, Dictionary<Thing, Task2> jobs, out float reach, out float carry)
        {
            reach = 0f;
            carry = -1f;
            Dictionary<string, List<Task2>> all = Unclaimed != null ? Unclaimed.GetValue(work) as Dictionary<string, List<Task2>> : null;
            List<Task2> hauls;
            if (all == null || !all.TryGetValue("Haul", out hauls) || hauls == null) return;
            Vector3 from = item.tf.position;
            Ship home = item.ship ?? crew.ship;
            Dictionary<long, int> steps = null;
            if (Plugin.FullLoads.Value)
            {
                // Walking distance from the first item, as fuller haul trips have it; the reach grows with the carry.
                steps = Salvage.Walk(home, new List<Vector2> { new Vector2(from.x, from.y) });
                reach = Salvage.Gather(steps, from, d0 != null ? (Vector3?)d0.At : null);
                if (d0 != null) carry = Salvage.Steps(steps, d0.At);
            }
            List<KeyValuePair<float, Thing>> found = new List<KeyValuePair<float, Thing>>();
            HashSet<CondOwner> stacks = new HashSet<CondOwner>();
            foreach (Task2 t in hauls)
            {
                if (t == null || t == task || t.strInteraction != "ACTHaulItem" || t.strTargetCOID == null) continue;
                if (Reserved != null && (bool)Reserved.Invoke(work, new object[] { t, null })) continue;    // someone else is weighing it up
                if (t.GetOwnership(crew.strID) == Task2.Allowed.Forbidden) continue;                     // given to someone else by name
                CondOwner co;
                if (!DataHandler.mapCOs.TryGetValue(t.strTargetCOID, out co) || co == null || co.bDestroyed || co.tf == null || co.ship == null) continue;
                co = co.coStackHead ?? co;                      // the stack a piece lies in is what would be picked up
                if (co == item || co.tf == null || co.objCOParent != null || !stacks.Add(co)) continue;
                float d;
                if (steps != null)
                {
                    d = Salvage.Steps(steps, co.tf.position);       // float.MaxValue if there is no way to it
                    if (d > reach) continue;
                }
                else
                {
                    // The game's own reach: the same room, eight tiles.
                    if (co.currentRoom != item.currentRoom) continue;
                    d = (co.tf.position - from).sqrMagnitude;
                    if (d > 64f) continue;
                }
                if (Resting(crew, co) || Jobs.OffLimits(co.ship, co) || Stored(co) || !WorkManager.CTHaul.Triggered(co)) continue;
                Thing th = Live.Item(co);
                jobs[th] = t;
                found.Add(new KeyValuePair<float, Thing>(d, th));
            }
            found.Sort((a, b) => a.Key.CompareTo(b.Key));
            foreach (KeyValuePair<float, Thing> kv in found) near.Add(kv.Value);
        }

        private static JsonZone ZoneOf(CondOwner co)
        {
            if (co.ship == null || co.tf == null) return null;
            Tile tile = co.ship.GetTileAtWorldCoords1(co.tf.position.x, co.tf.position.y, false);
            return tile != null ? tile.jZone : null;
        }

        /// <summary>Already lying in a stockpile zone that takes it.</summary>
        private static bool Stored(CondOwner co)
        {
            JsonZone z = ZoneOf(co);
            return z != null && Places.Stockpile(z) && Places.Takes(z, co);
        }

        /// <summary>Spots in stockpile zones for one trip, counted as they are given out (Berths).</summary>
        private sealed partial class Places
        {
            private readonly List<JsonZone> zones = new List<JsonZone>();
            private readonly Berths berths;

            /// <param name="ours">Only zones on the player's own ships.</param>
            /// <param name="start">The zone to try before the others.</param>
            internal Places(CondOwner crew, bool ours = false, JsonZone start = null)
            {
                // The game's own choice of zones: every stockpile on this ship and ships docked to it, zones with categories
                // first. One that is a trade zone as well counts, as in the game (Task2.AssignHaulZone asks only for a stockpile).
                List<JsonZone> z = crew.ship.GetZones("IsZoneStockpile", crew, true);
                List<Ground> grounds = new List<Ground>();
                if (z != null)
                {
                    z.Sort();
                    if (start != null && z.Remove(start)) z.Insert(0, start);
                    foreach (JsonZone j in z)
                    {
                        Ship zs;
                        if (j == null || j.aTiles == null || j.aTileConds == null || Array.IndexOf(j.aTileConds, "IsZoneForbid") >= 0
                            || (ours && (CrewSim.coPlayer == null || !CrewSim.coPlayer.OwnsShip(j.strRegID)))
                            || j.strRegID == null || !CrewSim.system.dictShips.TryGetValue(j.strRegID, out zs) || zs == null || zs.aTiles == null) continue;
                        zones.Add(j);
                        grounds.Add(Ground(j, zs, crew));
                    }
                }
                berths = new Berths(grounds, Reserving ? Book : null);
            }

            internal void Clear() { berths.Clear(); }

            /// <summary>The zone as the planner sees it. What lies there and what fits where is looked up once.</summary>
            /// <param name="crew">Who is asking: a container they cannot walk to is left out. Null: nobody in particular.</param>
            private static Ground Ground(JsonZone z, Ship zs, CondOwner crew)
            {
                List<KeyValuePair<CondOwner, Pile>> here = null;
                Dictionary<string, Dictionary<int, List<int>>> fits = new Dictionary<string, Dictionary<int, List<int>>>();
                return new Ground
                {
                    Name = z.strName, Source = z, Ship = zs, Reg = zs.strRegID, Tiles = z.aTiles,
                    Boxes = Reserving ? Standing(z, zs, crew) : null,
                    Takes = x => Takes(z, (CondOwner)x.Source),
                    Piles = x =>
                    {
                        CondOwner co = (CondOwner)x.Source;
                        if (here == null)
                        {
                            here = new List<KeyValuePair<CondOwner, Pile>>();
                            List<CondOwner> all = zs.GetCOsInZone(z, Ship.CtHaulDest, false);
                            if (all != null)
                                foreach (CondOwner o in all)
                                    if (o != null && !o.bDestroyed && o.coStackHead == null && o.tf != null)
                                        here.Add(new KeyValuePair<CondOwner, Pile>(o, new Pile { Id = o.strID, Source = o, Room = o.bFreezeConds ? int.MaxValue / 2 : o.nStackLimit - o.StackCount }));
                        }
                        List<Pile> same = new List<Pile>();
                        foreach (KeyValuePair<CondOwner, Pile> kv in here)
                        {
                            CondOwner o = kv.Key;
                            if (o == co || o.strCODef != co.strCODef || o.CanStackOnItem(co) <= 0) continue;    // the game's own test, other mods' vetoes included
                            Tile tl = zs.GetTileAtWorldCoords1(o.tf.position.x, o.tf.position.y, true);
                            if (tl == null || tl.Index < 0) continue;
                            kv.Value.Tile = tl.Index;
                            same.Add(kv.Value);
                        }
                        return same;
                    },
                    Cells = (x, idx) =>
                    {
                        CondOwner co = (CondOwner)x.Source;
                        Item it = co.Item;
                        if (it == null || idx < 0 || idx >= zs.aTiles.Count) return null;
                        Dictionary<int, List<int>> known;
                        if (!fits.TryGetValue(co.strCODef, out known)) fits[co.strCODef] = known = new Dictionary<int, List<int>>();
                        List<int> cells;
                        if (!known.TryGetValue(idx, out cells))
                        {
                            Vector3 v = Spot(zs, it, idx);
                            known[idx] = cells = Fits(it, v, zs, z) ? Cells(zs, it, v) : null;
                        }
                        return cells;
                    }
                };
            }

            /// <summary>The game's own fit test, inside a zone if one is given.</summary>
            [MethodImpl(MethodImplOptions.NoInlining)]      // the tests put their own in its place
            internal static bool Fits(Item it, Vector3 at, Ship ship, JsonZone zone) { return it.CheckFit(at, ship, null, zone); }

            // Where TileUtils.TryFitItem puts an item given this tile.
            internal static Vector3 Spot(Ship ship, Item it, int idx)
            {
                return (Vector3)ship.GetWorldCoordsAtTileIndex1(idx) + new Vector3(it.nWidthInTiles % 2 == 0 ? 0.5f : 0f, it.nHeightInTiles % 2 == 0 ? 0.5f : 0f, 0f);
            }

            /// <summary>
            /// Somewhere this can be put that <paramref name="way"/> says can be walked to: a spot as Find gives it (a few in each
            /// zone are tried), else a container standing in a zone, with room, from a tile of the zone beside it. Null and the
            /// reason if there is none.
            /// </summary>
            internal Dest Reach(CondOwner co, int count, Func<Tile, bool> way, out string why)
            {
                try
                {
                    Dictionary<Ground, int> tried = new Dictionary<Ground, int>();
                    bool shut = false;
                    Berth b;
                    while ((b = Berth(co, count, out why)) != null)
                    {
                        Dest d = At(b, co);
                        if (d.Box != null || way(d.Tile)) return d;
                        shut = true;
                        b.Shut = true;
                        int n;
                        tried.TryGetValue(b.Ground, out n);
                        tried[b.Ground] = ++n;
                        if (n >= 3) berths.Close(b.Ground);
                    }
                    if (why == "no-zone") return null;
                    if (shut) why = "no-route";
                }
                finally { berths.Open(); }
                if (Reserving) return null;             // the containers have been looked at with the rest
                int looks = 0;
                foreach (JsonZone z in zones)
                {
                    Ship zs;
                    if (!Takes(z, co) || z.strRegID == null || !CrewSim.system.dictShips.TryGetValue(z.strRegID, out zs) || zs == null || zs.aTiles == null) continue;
                    foreach (CondOwner box in zs.GetHaulDestContainers(z))       // the game's own overflow, kept-stocked containers left out
                    {
                        if (box == null || box.Item == null || !Room(box.objContainer, co)) continue;
                        HashSet<int> beside = new HashSet<int>();
                        foreach (int c in Cells(zs, box.Item, box.tf.position))
                        {
                            Vector3 v = zs.GetWorldCoordsAtTileIndex1(c);
                            for (int x = -1; x <= 1; x++)
                                for (int y = -1; y <= 1; y++) beside.Add(zs.GetTileIndexAtWorldCoords(v.x + x, v.y + y));
                        }
                        foreach (int i in z.aTiles)
                        {
                            if (i < 0 || i >= zs.aTiles.Count || !beside.Contains(i) || zs.aTiles[i] == null) continue;
                            if (++looks > 12) return null;
                            if (way(zs.aTiles[i])) return new Dest { Ship = zs, Zone = z, Tile = zs.aTiles[i], Index = i, At = zs.aTiles[i].tf.position };
                            why = "no-route";
                        }
                    }
                }
                return null;
            }

            /// <summary>A stack inside with room for all of it, or a real free patch (the game's own check counts squares).</summary>
            internal static bool Room(Container box, CondOwner co)
            {
                if (box == null || box.gridLayout == null || !box.CanFit(co, false, false, false)) return false;
                foreach (CondOwner o in box.ContainedCOs) if (o != null && o.coStackHead == null && o.CanStackOnItem(co) >= co.StackCount) return true;
                PairXY wh = GUIInventoryItem.GetWidthHeightForCO(co);
                return box.gridLayout.FindFirstUnoccupiedTile(wh.x, wh.y, co.strID).IsValid();
            }

            internal static bool Stockpile(JsonZone z) { return z.aTileConds != null && Array.IndexOf(z.aTileConds, "IsZoneStockpile") >= 0; }

            internal static bool Takes(JsonZone zone, CondOwner item)
            {
                if (zone.categoryConds == null || zone.categoryConds.Length == 0) return true;
                foreach (string c in zone.categoryConds) if (item.HasCond(c)) return true;
                return false;
            }

            internal static Dest FromTile(Ship ship, Tile tile)
            {
                return new Dest { Ship = ship, Zone = tile.jZone, Tile = tile, Index = tile.Index, At = tile.tf != null ? tile.tf.position : Vector3.zero };
            }

            /// <summary>
            /// Where this can go: a stack of the same kind with room for all of it, else a free footprint by the game's own fit
            /// test, shared with others of its kind on this trip up to a full stack. Null and the reason if there is none.
            /// </summary>
            /// <param name="count">How many of them go there; 0 for the whole stack.</param>
            internal Dest Find(CondOwner co, int count, out string why)
            {
                why = "dest-full";
                if (co == null || co.tf == null) return null;
                Berth b = Berth(co, count, out why);
                return b != null ? At(b, co) : null;
            }

            private Berth Berth(CondOwner co, int count, out string why)
            {
                return berths.Find(new Thing { Id = co.strID, Def = co.strCODef, Limit = Math.Max(1, co.nStackLimit), Source = co }, count > 0 ? count : Math.Max(1, co.StackCount), out why);
            }

            private static Dest At(Berth b, CondOwner co)
            {
                Ship zs = (Ship)b.Ground.Ship;
                JsonZone z = (JsonZone)b.Ground.Source;
                if (b.Box != null)
                {
                    CondOwner box = (CondOwner)b.Box.Source;
                    return new Dest { Ship = box.ship, Zone = z, Index = -1, At = box.tf.position, Box = box };
                }
                CondOwner o = b.Pile != null ? (CondOwner)b.Pile.Source : null;
                if (o != null)
                {
                    Tile under = zs.GetTileAtWorldCoords1(o.tf.position.x, o.tf.position.y, true);
                    return new Dest { Ship = zs, Zone = z, Tile = under, Index = under.Index, At = o.tf.position, Stack = o, Cells = b.Cells };
                }
                Vector3 v = Spot(zs, co.Item, b.Tile);
                return new Dest { Ship = zs, Zone = z, Tile = zs.GetTileAtWorldCoords1(v.x, v.y, true) ?? zs.aTiles[b.Tile], Index = b.Tile, At = v, Cells = b.Cells };
            }

            // The tiles an item's footprint covers, as Ship.MarkTileIndicesOccupied counts them.
            internal static List<int> Cells(Ship ship, Item it, Vector3 v)
            {
                List<int> cells = new List<int>(it.nWidthInTiles * it.nHeightInTiles);
                float x0 = v.x - (it.nWidthInTiles / 2f - 0.5f), y0 = v.y + (it.nHeightInTiles / 2f - 0.5f);
                for (int i = 0; i < it.nHeightInTiles; i++)
                    for (int j = 0; j < it.nWidthInTiles; j++)
                    {
                        int idx = ship.GetTileIndexAtWorldCoords(x0 + j, y0 - i);
                        if (idx >= 0) cells.Add(idx);
                    }
                return cells;
            }
        }

        // ---- the steps ----

        private static Step Add(Trip trip, Load l, Kind kind, Interaction ia)
        {
            Step s = new Step { Trip = trip, Load = l, Kind = kind, IA = ia };
            Steps[ia] = s;
            return s;
        }

        /// <summary>Queues the walk to the item's spot and the drop. The drop is aimed again when the walk ends.</summary>
        private static void QueueDrop(Trip trip, Load l, CondOwner target)
        {
            CondOwner crew = trip.Crew;
            if (trip.Reserve) l.Walk = l.Drop = null;       // those of an earlier try
            if (l.To != null && l.To.Box != null)
            {
                Interaction put = DataHandler.GetInteraction(Actions.StoreJob);
                if (put == null) return;
                l.Drop = Add(trip, l, Kind.Put, put);       // the game walks them to it, as for any action at a thing
                Queue(crew, l.To.Box, l.Drop);
                return;
            }
            Tile tile = l.To != null ? l.To.Tile : null;
            if (tile != null && tile.coProps != null)
            {
                Interaction walk = DataHandler.GetInteraction("Walk");
                walk.objThem = tile.coProps;
                walk.strTargetPoint = "use";
                walk.fTargetPointRange = 0f;
                // A walk first in the queue gets no route from the game (it plots one only for the next action as the queue moves
                // on, or for other actions as they are queued): plot it here, as the game's own patrols do.
                bool go = true;
                if (crew.aQueue.Count == 0 && crew.Pathfinder != null)
                    go = crew.Pathfinder.SetGoal2(tile, 0f, tile.coProps, 0f, 0f, crew.HasAirlockPermission(false)).HasPath;
                if (go)
                {
                    l.Walk = Add(trip, l, Kind.Walk, walk);
                    Queue(crew, tile.coProps, l.Walk);
                }
            }
            // Mined ore is put down in the zone or not at all, and with Reserve everything is put down at its spot.
            if ((trip.Unload != null || (trip.Reserve && !l.Here)) && (l.Walk == null || l.Walk.Cut)) return;
            Interaction drop = DataHandler.GetInteraction(l.Single ? "DropItem" : "DropItemStack");
            drop.bNoWalk = true;
            drop.bRetestItems = true;
            l.Drop = Add(trip, l, Kind.Drop, drop);
            Queue(crew, target, l.Drop);
        }

        /// <summary>Queues a step. The game refuses one it cannot reach (or a stunned crew member's) and has cleared it already.</summary>
        private static void Queue(CondOwner crew, CondOwner target, Step s)
        {
            if (crew.QueueInteraction(target, s.IA) || s.Done) return;
            s.Cut = true;
            s.Why = "no-route";
            dirty = true;
        }

        private static List<string> UnitIds(CondOwner co)
        {
            List<string> ids = new List<string>();
            foreach (CondOwner u in co.StackAsList) if (u != null && !string.IsNullOrEmpty(u.strID)) ids.Add(u.strID);
            return ids;
        }

        /// <summary>Every unit picked up on this trip, by load number.</summary>
        private static Dictionary<string, int> Units(Trip t)
        {
            Dictionary<string, int> d = new Dictionary<string, int>();
            foreach (Load l in t.Loads)
                if (l.State == State.Carried && l.Units != null)
                    foreach (string id in l.Units) d[id] = l.Index;
            return d;
        }

        private static CondOwner Unit(string id)
        {
            CondOwner u;
            return DataHandler.mapCOs.TryGetValue(id, out u) && u != null && !u.bDestroyed ? u : null;
        }

        /// <summary>
        /// Who has it. The game sets a holder on every piece of a stack in a container, but on a stack in a hand or the drag
        /// slot only on its top piece (Slots.SlotItem), so a piece is asked after by its stack.
        /// </summary>
        internal static CondOwner Root(CondOwner u) { return (u.coStackHead ?? u).RootParent(); }

        /// <summary>A stack on the crew member that holds some of this load, or null.</summary>
        private static CondOwner Head(Load l, CondOwner crew)
        {
            foreach (string id in l.Units)
            {
                CondOwner u = Unit(id);
                if (u == null || Root(u) != crew) continue;
                return u.coStackHead ?? u;
            }
            return null;
        }

        /// <summary>The stack holds some of this load.</summary>
        internal static bool Holds(Load l, CondOwner stack)
        {
            if (l.Units == null) return false;
            foreach (CondOwner u in stack.StackAsList) if (u != null && l.Units.Contains(u.strID)) return true;
            return false;
        }

        private static int OnThem(Load l, CondOwner crew)
        {
            int n = 0;
            foreach (string id in l.Units)
            {
                CondOwner u = Unit(id);
                if (u != null && Root(u) == crew) n++;
            }
            return n;
        }

        /// <summary>Where a carried unit is, in the model's terms: "slot:heldR", or "in:" and the container.</summary>
        internal static string KeyOf(CondOwner u)
        {
            CondOwner head = u.coStackHead ?? u;
            if (head.slotNow != null) return "slot:" + head.slotNow.strName;
            if (head.objCOParent != null) return "in:" + head.objCOParent.strID;
            return "?";
        }

        private static string Dragging(CondOwner crew)
        {
            if (crew.compSlots == null) return null;
            List<CondOwner> drag = crew.compSlots.GetCOs("drag");
            return drag != null && drag.Count > 0 && drag[0] != null ? drag[0].strID : null;
        }

        /// <summary>Before one of the trip's pick-ups or drops is carried out (Interaction.ApplyChain).</summary>
        internal static Step Before(Interaction ia)
        {
            Step s;
            if (ia == null) return null;
            if (Actions.Fetches(ia.strName) && Reserving && !Steps.ContainsKey(ia)) Fetch(ia);     // a restocking trip begins
            if (Steps.Count == 0 || !Steps.TryGetValue(ia, out s) || s.Done) return null;
            if (s.Cut)
            {
                // Taken off the trip, but it had come to the front of the queue: passed over, not done as an ordinary action.
                if (!s.Ours || !s.Trip.Reserve) return null;
                s.Held = true;
                return s;
            }
            if (s.Kind == Kind.Pick)
            {
                Load l = s.Load;
                CondOwner item = ia.objThem;
                if (item != null) item = item.coStackHead ?? item;
                bool haul = s.Trip.For == Purpose.Haul;     // a thing for a rack may well lie in a haul zone
                if (item != null && ((!haul && l.To == null) || OnSomeone(item) || (haul && FinishedHauls.Home(s.Trip.Crew, item))))
                {
                    // Gone into someone's hands since the plan (this crew member's own too: it had joined a stack they took), or
                    // already where it was to go. Nothing to pick up, and picking it out of a hand or the zone starts it all again.
                    // Or there is no rack left with room for it that they can walk to.
                    l.Why = !haul && l.To == null ? "dest-full" : OnSomeone(item) ? (Root(item) == s.Trip.Crew ? "came-along" : "item-taken") : "home";
                    s.Held = true;
                    return s;
                }
                Bags.Picking(ia, s.Trip.Crew);
                if (item != null)
                {
                    l.Item = item;
                    l.Units = UnitIds(item);
                    l.Count = Math.Max(1, item.StackCount);
                }
                Loadout now = Live.Of(s.Trip.Crew, Units(s.Trip));
                if (s.Trip.NoBags) now.UseBags = false;
                if (HaulLog.Steps) s.Before = now.Describe();
                if (item != null) s.Want = now.Take(Loadout.Fresh(Live.Item(item)).Tag(l.Index));
                s.Dragged = Dragging(s.Trip.Crew);
                // Things may have moved since the plan (another mod stowed a helmet, say): a pick-up that would now swap,
                // find no room or join their own stack is not made. The game then lets its job go as it clears the action.
                // At a rack only what was fetched is taken off a stack, so there a fetched thing may join their own.
                if (s.Want != null && (haul ? s.Want.Why != null : !s.Want.Ok)) s.Held = true;
                else if (s.Want != null && s.Want.Bag != null)
                {
                    s.Bag = s.Want.Bag.Name;
                    Bags.Next(ia, s.Trip.Crew, item, s.Want.Bag.Source as CondOwner);
                }
            }
            else if (s.Kind == Kind.Drop)
            {
                // Mined ore whose walk to the zone did not end there is not put down where the miner happens to be.
                if (s.Trip.Reserve) s.Why = NoGood(s);
                if (s.Why != null || (s.Trip.Unload != null && (s.Load.Walk == null || !s.Load.Walk.Done))) s.Held = true;
                else Steer = s;
            }
            return s;
        }

        /// <summary>After one of the trip's pick-ups or drops, with the game's reply (the hand-over, or the putting down) done.</summary>
        internal static void After(Step s)
        {
            if (s.Kind == Kind.Drop && Steer == s) Steer = null;
            if (s.Done || s.Cut) return;
            s.Done = true;
            if (s.Kind == Kind.Pick) Picked(s);
            else if (s.Kind == Kind.Drop) Dropped(s);
            Tally(s.Trip);
        }

        private static void Picked(Step s)
        {
            Load l = s.Load;
            Trip t = s.Trip;
            CondOwner crew = t.Crew;
            if (s.Held && s.Want == null)
            {
                l.State = State.Skipped;
                if (t.For == Purpose.Restock) Rested(crew, l.Item);
                Cancel(l.Walk, l.Why);
                Cancel(l.Drop, l.Why);
                HaulLog.Skip(t, l);
                return;
            }
            Dictionary<string, int> got = new Dictionary<string, int>();
            int carried = 0, left = 0;
            foreach (string id in l.Units)
            {
                CondOwner u = Unit(id);
                if (u == null) continue;
                if (Root(u) != crew) { left++; continue; }
                carried++;
                string k = KeyOf(u);
                int n;
                got.TryGetValue(k, out n);
                got[k] = n + 1;
            }
            string fell = null;
            if (s.Dragged != null && s.Dragged != Dragging(crew))
            {
                CondOwner was = Unit(s.Dragged);
                if (was != null && Root(was) != crew) fell = HaulLog.Item(was);
            }
            bool asPlanned = s.Want != null && Same(s.Want.ByKey(), got);
            if (s.Held)
            {
                l.State = State.Skipped;
                l.Why = s.Want.Why;
                if (t.For == Purpose.Restock) Racks.Say(crew, crew.strNameFriendly + " has no free hand to fetch " + l.Name + ".", "Badish");
                Rested(crew, l.Item);
                Cancel(l.Walk, l.Why);
                Cancel(l.Drop, l.Why);
                HaulLog.Skip(t, l);
                return;
            }
            HaulLog.Pick(t, l, s.Want, got, carried > 0, asPlanned, left, fell, s.Bag);
            if (s.Bag != null && s.Want != null)
            {
                int inBag;
                string key = "in:" + s.Want.Bag.Id;
                if (got.TryGetValue(key, out inBag) && inBag == l.Units.Count) Bags.Worked();
                else if (!t.NoBags)
                {
                    t.NoBags = true;
                    Bags.Missed(t.Id, Name(crew), l.Name, HaulLog.Places(got));
                }
            }
            if (!asPlanned && s.Want != null && (carried > 0 || s.Want.Ok)) HaulLog.Model(t, l, s.Want, got, s.Before);
            if (carried == 0)
            {
                // No room after all: the game put it back. Its job goes back (the game lets it go as the pick-up is cleared),
                // it rests for this crew member, and the trip carries on without it.
                l.State = State.Skipped;
                l.Why = s.Want != null && s.Want.Why != null ? s.Want.Why : "model";
                Rested(crew, l.Item);
                if (t.For == Purpose.Restock) Jobs.Leave(l.ItemId);     // its job went with the pick-up: no new one for a minute
                Cancel(l.Walk, l.Why);
                Cancel(l.Drop, l.Why);
                return;
            }
            l.State = State.Carried;
            t.Moved = StarSystem.fEpoch;
            t.Goes = 0;
            if (t.For == Purpose.Restock) l.Job = null;         // the game takes a job off the list as its own action is done
            else
            {
                if (l.Drop != null) l.Job.SetIA(l.Drop.IA);     // from now on a drop the game clears lets the job go
                l.Job.strStatus = "Carried by " + crew.strNameFriendly;
            }
            if (!asPlanned) Replan(t, "model");
        }

        private static bool Same(Dictionary<string, int> a, Dictionary<string, int> b)
        {
            if (a.Count != b.Count) return false;
            foreach (KeyValuePair<string, int> kv in a)
            {
                int n;
                if (!b.TryGetValue(kv.Key, out n) || n != kv.Value) return false;
            }
            return true;
        }

        /// <summary>The rest of the trip again from what is really carried: pick-ups that no longer fit are dropped from it.</summary>
        private static void Replan(Trip t, string why)
        {
            t.Replans++;
            Loadout now = Live.Of(t.Crew, Units(t));
            if (t.NoBags) now.UseBags = false;
            List<string> skipped = new List<string>();
            foreach (Load l in t.Loads)
            {
                if (l.State != State.Waiting || l.Pick == null || l.Pick.Done || l.Pick.Cut || l.Item == null) continue;
                Fill f = now.Take(Loadout.Fresh(Live.Item(l.Item)).Tag(l.Index));
                if (f.Why == null) continue;
                l.State = State.Skipped;
                l.Why = f.Why;
                Cancel(l.Pick, f.Why);          // the game lets its job go as the pick-up is cleared
                Cancel(l.Walk, f.Why);
                Cancel(l.Drop, f.Why);
                skipped.Add(HaulLog.Item(l.Item) + " (" + f.Why + ")");
            }
            HaulLog.Replan(t, why, skipped.Count == 0 ? "rest still fits" : "skips " + string.Join(", ", skipped.ToArray()));
        }

        /// <summary>A walk of the trip has ended (Interaction.ApplyEffects). True if the action was one of the trip's steps.</summary>
        internal static bool Walked(Interaction ia)
        {
            Step s;
            if (Steps.Count == 0 || !Steps.TryGetValue(ia, out s)) return false;
            if (s.Kind == Kind.Put && !s.Done && !s.Cut)
            {
                s.Done = true;
                try { Stow(s); }
                catch (Exception e) { Plugin.Once("Putting hauled things in a container failed", e); }
                return true;
            }
            if (s.Kind != Kind.Walk || s.Done || s.Cut) return true;
            s.Done = true;
            try
            {
                Load l = s.Load;
                CondOwner crew = s.Trip.Crew;
                HaulLog.Walk(s.Trip, l, true, null);
                Settle(s.Trip);                 // something already put down with an earlier stack has nothing left to drop
                if (l.State != State.Carried || l.Drop == null || l.Drop.Done || l.Drop.Cut) return true;
                CondOwner head = Head(l, crew);
                if (head == null) return true;
                if (l.Single ? !l.Units.Contains(head.strID) : Mixed(head, s.Trip))
                {
                    // It joined something of their own after all: a whole-stack drop would take that down too. Left on them.
                    l.Why = "own-stack";
                    Cancel(l.Drop, "own-stack");
                    HaulLog.Skip(s.Trip, l);
                    return true;
                }
                l.Drop.IA.objThem = head;       // the drop is for the stack that really holds the item now
            }
            catch (Exception e) { Plugin.Once("Aiming a haul drop failed", e); }
            return true;
        }

        private static bool Mixed(CondOwner head, Trip t)
        {
            Dictionary<string, int> ours = new Dictionary<string, int>();
            foreach (Load l in t.Loads) if (l.Units != null) foreach (string id in l.Units) ours[id] = l.Index;
            foreach (CondOwner u in head.StackAsList) if (u != null && !ours.ContainsKey(u.strID)) return true;
            return false;
        }

        private static void Dropped(Step s)
        {
            Load l = s.Load;
            Trip t = s.Trip;
            CondOwner crew = t.Crew;
            if (s.Held && t.Reserve)
            {
                Keep(l);
                dirty = true;               // another place for it is found on the next frame (Mend)
                return;
            }
            if (s.Held)
            {
                l.Why = l.Walk != null && l.Walk.Why != null ? l.Walk.Why : "no-route";
                HaulLog.Skip(t, l);
                if (!Pending(t)) Finish(t, l.Why);
                return;
            }
            CondOwner rest = l.State == State.Carried ? Head(l, crew) : null;
            if (rest != null && Later(t, l, rest))
            {
                // What is left of it is in a stack with another load that has a drop, and a spot, of its own to come: it goes down
                // with that one. Until then its job is held by an action in no queue, so that the game does not let it go.
                Keep(l);
            }
            else if (rest != null && (l.Single ? l.Splits < 30 && l.Units.Contains(rest.strID) : l.Splits < 3 && !Mixed(rest, t)))
            {
                // Part of the stack is still on them (it was split between, say, a hand and the backpack): put that down here too.
                // Mined pieces on top of other things of the kind go one at a time, down to the first that was not mined.
                l.Splits++;
                Interaction drop = DataHandler.GetInteraction(l.Single ? "DropItem" : "DropItemStack");
                if (drop != null)
                {
                    drop.bNoWalk = true;
                    drop.bRetestItems = true;
                    l.Drop = Add(t, l, Kind.Drop, drop);
                    if (l.Job != null) l.Job.SetIA(drop);
                    int at = crew.aQueue.IndexOf(s.IA);
                    if (at >= 0)
                    {
                        drop.objUs = crew;
                        drop.objThem = rest;
                        if (drop.strChainOwner == null) drop.strChainOwner = crew.strID;
                        crew.aQueue.Insert(at + 1, drop);
                    }
                    else Queue(crew, rest, l.Drop);
                    HaulLog.Split(t, l, rest);
                    return;
                }
            }
            Settle(t);
            if (t.Reserve) { if (l.State == State.Carried) Keep(l); dirty = true; }
            else if (!Pending(t)) Finish(t, null);
        }

        /// <summary>A carried load's job is bound to an action in no queue, so that the game does not let the job go.</summary>
        private static void Keep(Load l)
        {
            if (l.Job == null || l.Job.GetIA() == null) return;
            if (l.Hold == null) l.Hold = DataHandler.GetInteraction("DropItemStack");
            if (l.Hold != null) l.Job.SetIA(l.Hold);
        }

        /// <summary>Another load in this carried stack is still to be put down.</summary>
        private static bool Later(Trip t, Load l, CondOwner stack)
        {
            if (l.Single) return false;
            foreach (Load o in t.Loads)
                if (o != l && o.State == State.Carried && o.Drop != null && !o.Drop.Done && !o.Drop.Cut && Holds(o, stack)) return true;
            return false;
        }

        /// <summary>Loads whose units are all off the crew member now are down: done if they lie in a zone that takes them.</summary>
        private static void Settle(Trip t)
        {
            CondOwner crew = t.Crew;
            WorkManager work = CrewSim.objInstance != null ? CrewSim.objInstance.workManager : null;
            foreach (Load l in t.Loads)
            {
                if (l.State != State.Carried || OnThem(l, crew) > 0) continue;
                l.State = State.Down;
                t.Moved = StarSystem.fEpoch;
                t.Goes = 0;
                Cancel(l.Walk, "down");
                Cancel(l.Drop, "down");
                CondOwner down = null;
                foreach (string id in l.Units)
                {
                    CondOwner u = Unit(id);
                    if (down == null) down = u;
                    if (down != null && !t.Reserve) break;
                    if (u == null || !Loose(t, u)) continue;
                    down = u;                       // split between a stack in the zone and the deck beside it: what is not home decides
                    break;
                }
                JsonZone zone = null;
                int index = -1;
                bool stowed = false;
                if (down != null) down = down.coStackHead ?? down;
                if (down != null && down.objCOParent == null && down.ship != null && down.tf != null)
                {
                    CondOwner head = down;
                    Tile tile = down.ship.GetTileAtWorldCoords1(head.tf.position.x, head.tf.position.y, true);
                    if (tile != null) { zone = tile.jZone; index = tile.Index; }
                    l.Landed = HaulLog.At(head.tf.position, zone, down.ship);
                }
                else
                {
                    l.Landed = down == null ? "gone" : "inside " + Name(down.objCOParent);
                    CondOwner box = down != null && (t.Unload != null || t.Reserve) ? down.objCOParent : null;
                    if (box != null && l.To != null && l.To.Box != null && Within(down, l.To.Box)) stowed = true;
                    else if (box != null && box.objCOParent == null && box.ship != null && box.tf != null)
                    {
                        // It may go into a container standing in the zone.
                        Tile tile = box.ship.GetTileAtWorldCoords1(box.tf.position.x, box.tf.position.y, true);
                        if (tile != null) { zone = tile.jZone; index = l.To != null ? l.To.Index : tile.Index; }
                    }
                }
                bool home = stowed || (zone != null && down != null && t.For != Purpose.Restock && Places.Stockpile(zone) && Places.Takes(zone, down));
                string why = null;
                if (!home) why = down == null ? "item-gone" : l.Set ? "set-down" : "game-widened";
                else if (!stowed && l.To != null && index != l.To.Index && (l.To.Stack == null)) why = "other-tile";
                if (t.Reserve && !home && down != null && Lying(t, l, down, work))
                {
                    HaulLog.Drop(t, l, false, why);
                    continue;
                }
                if (home) foreach (string id in l.Units) Downs.Done(id);
                // In its rack: a haul job painted on it as well would have somebody take it out again.
                if (home && work != null && t.For == Purpose.Restock) foreach (string id in l.Units) work.RemoveTask("Haul", "ACTHaulItem", id);
                if (work != null && l.Job != null)
                {
                    if (home)
                    {
                        // As the game completes a job: the crew member's lift for work done, then the job is gone.
                        work.CompleteTask("ACTHaulItem", crew.strID, l.Job.strTargetCOID ?? l.ItemId);
                        work.RemoveTask(l.Job);
                        // Every piece may have a job of its own, and all of them are home now.
                        foreach (string id in l.Units) work.RemoveTask("Haul", "ACTHaulItem", id);
                    }
                    else if (down == null || !GaveBack.Add(l.ItemId)) work.RemoveTask(l.Job);
                    else
                    {
                        // Put down outside any zone that takes it, by the game's own fallback: its haul job comes back, once.
                        work.UnclaimTask(l.Job);
                        l.Back = true;
                    }
                }
                else if (work != null && t.Unload != null && !home && down != null && down.objCOParent == null && WorkManager.CTHaul.Triggered(down.coStackHead ?? down) && GaveBack.Add(l.ItemId))
                {
                    // Mined ore had no job to give back: one like the game's own haul tool makes, so it is fetched, once.
                    string id = (down.coStackHead ?? down).strID;
                    l.Back = work.AddTask(new Task2 { strDuty = "Haul", strInteraction = "ACTHaulItem", strTargetCOID = id, strName = "HaulJob" + id });
                }
                if (GaveBack.Count > 2000) GaveBack.Clear();
                HaulLog.Drop(t, l, home, why);
            }
        }

        private static bool Pending(Trip t)
        {
            foreach (Load l in t.Loads)
                foreach (Step s in StepsOf(l))
                    if (!s.Done && !s.Cut) return true;
            return false;
        }

        private static IEnumerable<Step> StepsOf(Load l)
        {
            if (l.Pick != null) yield return l.Pick;
            if (l.Walk != null) yield return l.Walk;
            if (l.Drop != null) yield return l.Drop;
        }

        /// <summary>Takes one of the trip's own steps off the queue. The step under way is never touched.</summary>
        private static void Cancel(Step s, string why)
        {
            if (s == null || s.Done || s.Cut) return;
            if (s.Trip.Reserve && s.Kind != Kind.Walk && s.Trip.Crew != null && s.Trip.Crew.aQueue != null && s.Trip.Crew.aQueue.IndexOf(s.IA) == 0 && s.Load.State == State.Carried) return;    // being put down now
            s.Cut = true;
            s.Ours = true;
            s.Why = why;
            CondOwner crew = s.Trip.Crew;
            if (crew == null || crew.aQueue == null) return;
            if (crew.aQueue.IndexOf(s.IA) > 0) crew.ClearInteraction(s.IA);
        }

        /// <summary>
        /// The game is taking an action off a queue (CondOwner.ClearInteraction, before it lets go of the job bound to that
        /// action): if it is one of a trip's and unfinished, note why. A carried load keeps its job.
        /// </summary>
        internal static void Clearing(CondOwner crew, Interaction ia)
        {
            Step s;
            if (ia == null || Steps.Count == 0 || !Steps.TryGetValue(ia, out s) || s.Done || s.Cut || crew == null || crew.aQueue == null) return;
            int at = crew.aQueue.IndexOf(ia);
            if (at < 0) return;
            s.Cut = true;
            // Called off (an order, an emergency, sleep, the player: CondOwner.AICancelAll marks the whole queue, and the game
            // then clears it from the front), or taken off from behind: the trip was interrupted. Otherwise the game gave up on it.
            if (ia.bCancel || at > 0) { s.Why = "order"; s.Trip.Stop = "order"; }
            else if (s.Kind == Kind.Walk || s.Kind == Kind.Put) s.Why = "no-route";
            else if (s.Kind == Kind.Pick) s.Why = ItemState(s.Load.Item, crew) ?? "retest";
            else s.Why = "retest";
            // The game lets a job go by the action it is bound to. A carried load's job is moved to an action of its own that is
            // in no queue, so it stays claimed, "Carried by", until the trip puts the load down or gives the job back.
            Load l = s.Load;
            if ((s.Kind == Kind.Drop || s.Kind == Kind.Put) && l.State == State.Carried && l.Job != null && l.Job.GetIA() == ia) Keep(l);
            dirty = true;                       // followed up on the next frame, not inside the game's own queue handling
        }

        private static string ItemState(CondOwner item, CondOwner crew)
        {
            if (item == null || item.bDestroyed || !DataHandler.mapCOs.ContainsKey(item.strID)) return "item-gone";
            if (item.objCOParent != null && item.RootParent() != crew) return "item-taken";
            return null;
        }

        // ---- following the trips ----

        /// <summary>Once a second, and on the frame after the game took one of a trip's steps away.</summary>
        internal static void Pulse()
        {
            if (Trips.Count > 0 && (dirty || Time.unscaledTime - pulsed >= 1f || Time.unscaledTime < pulsed))
            {
                dirty = false;
                pulsed = Time.unscaledTime;
                foreach (Trip t in new List<Trip>(Trips.Values))
                {
                    try { Check(t); }
                    catch (Exception e)
                    {
                        Plugin.Once("Following a haul trip failed", e);
                        try { Finish(t, "error", false); } catch (Exception) { Trips.Remove(t.CrewId); Book.Release(t.Id); }
                    }
                }
            }
            HaulLog.Tick();
        }

        private static void Check(Trip t)
        {
            if (t.Ended) return;
            CondOwner crew = t.Crew;
            if (crew == null || crew.bDestroyed || crew.aQueue == null) { Finish(t, "gone"); return; }
            if (t.Reserve)
            {
                if (Lost(t)) return;
                AutoOff(t);
            }
            foreach (Load l in t.Loads)
                foreach (Step s in StepsOf(l))
                    if (!s.Done && !s.Cut && !crew.aQueue.Contains(s.IA)) { s.Cut = true; s.Why = "order"; t.Stop = "order"; }
            foreach (Load l in t.Loads)
            {
                if (l.State != State.Waiting || l.Pick == null || !l.Pick.Cut) continue;
                // The pick-up never happened: the item was taken or is gone, or the queue was cleared. The game let its job go.
                l.State = State.Skipped;
                l.Why = l.Pick.Why;
                Cancel(l.Walk, l.Why);
                Cancel(l.Drop, l.Why);
                HaulLog.Skip(t, l);
            }
            Settle(t);
            // A miner's trip with their ore is only made on auto-task, and is not waited for or resumed: the ore stays noted as
            // theirs, and the next look at their work starts a new trip if one is due.
            if (t.Unload != null && t.Stop == null && crew.HasCond("IsAIManual")) { Finish(t, "auto-off", false); return; }
            Tally(t);
            if (Pending(t)) { if (t.Reserve) Stuck(t); return; }
            if (t.Reserve && t.Stop == null && crew.HasCond("Unconscious")) t.Stop = "knocked-out";
            if (t.Reserve && t.Stop == null && t.Unload == null && Still(t).Count > 0 && !Homeward(crew)) t.Stop = "away";     // the ship left without them
            if (t.Reserve && t.Stop == null)
            {
                Mend(t);
                if (Pending(t)) { Tally(t); return; }
            }
            if (t.Unload == null && t.Stop != null && Still(t).Count > 0)
            {
                // Interrupted with things still carried: they stay with the crew member, their jobs held, until the crew member
                // is idle on auto-task (Busy, from the game's own work hand-out), or the wait runs out.
                if (t.Suspended <= 0)
                {
                    t.Suspended = StarSystem.fEpoch;
                    if (t.Since <= 0) t.Since = t.Suspended;
                    HaulLog.Suspend(t, t.Stop, Still(t).Count);
                }
                if (t.Reserve) Waiting(t);
                else if (StarSystem.fEpoch - t.Since >= Wait) Finish(t, "timeout");
                return;
            }
            Finish(t, t.Stop);
        }

        /// <summary>Loads still on the crew member that a drop of their own would put down.</summary>
        private static List<Load> Still(Trip t)
        {
            List<Load> still = new List<Load>();
            foreach (Load l in t.Loads) if (l.State == State.Carried && !l.Kept && l.Why != "own-stack" && Head(l, t.Crew) != null) still.Add(l);
            return still;
        }

        /// <summary>
        /// The game is about to hand this idle crew member work (CondOwner.GetWork, which runs once the queue is empty and their
        /// needs and emergencies have had their turn). Their trip is followed up first; one waiting after an interruption is
        /// picked up again if they are on auto-task. True if they are busy with their trip now, and are not to be given work.
        /// </summary>
        /// <param name="work">They would be given work next; if not, they are off shift and would see to their needs.</param>
        internal static bool Busy(CondOwner crew, bool work = true)
        {
            if (Trips.Count == 0 || crew == null || crew.strID == null) return false;
            Trip t;
            do
            {
                if (!Trips.TryGetValue(crew.strID, out t)) return false;
                Check(t);                       // the interruption, or the trip's last step, may have come this same frame
            }
            while (t.Ended);
            if (t.Reserve)
            {
                if (t.Suspended > 0 && crew.aQueue.Count == 0 && (!crew.HasCond("IsAIManual") || t.Again))
                {
                    if (StarSystem.fEpoch < t.Until || Asleep(crew, work) || !Homeward(crew)) return false;
                    double since = StarSystem.fEpoch - t.Resumed;
                    if (since >= 0 && since < Pause && t.Resumed > 0)
                    {
                        // Broken off again as soon as it was picked up. New work would have them carry this about; needs may go first.
                        if (work && CrewSim.objInstance != null) CrewSim.objInstance.workManager.IdleAdd(crew);
                        return work;
                    }
                    Resume(t);
                }
            }
            else if (t.Suspended > 0 && crew.aQueue.Count == 0 && !crew.HasCond("IsAIManual"))
            {
                double waited = StarSystem.fEpoch - t.Suspended;
                t.Suspended = 0;
                t.Stop = null;
                if (Leftovers(t, "resume")) HaulLog.Resume(t, waited);
                else Finish(t, null, false);
            }
            if (t.Ended || crew.aQueue.Count == 0) return false;
            if (CrewSim.objInstance != null) CrewSim.objInstance.workManager.IdleRemove(crew);
            return true;
        }

        private static readonly string[] Out = { "Unconscious", "Sleeping", "SleepingComfortable", "SleepingMedical" };

        /// <summary>Out cold or asleep, or about to go to bed: for someone sleepy in their sleep shift the game puts that before everything else (CondOwner.GetMove2).</summary>
        private static bool Asleep(CondOwner crew, bool work)
        {
            foreach (string c in Out) if (crew.HasCond(c)) return true;
            return !work && crew.jsShiftLast != null && crew.jsShiftLast.nID == 1 && crew.HasCond("StatSleep") && DataHandler.GetCondTrigger("TIsSleepy").Triggered(crew);
        }

        /// <summary>
        /// On one of the player's ships or a ship docked to one, or where there is a haul zone. Anywhere else the load could only
        /// be set down on a strange deck and left behind: it waits, and they get on with other work and their needs.
        /// </summary>
        private static bool Homeward(CondOwner crew)
        {
            if (crew.ship == null) return false;
            if (Scout.Ours(crew.ship) || crew.ship.GetZones("IsZoneStockpile", crew, true).Count > 0) return true;
            foreach (Ship s in crew.ship.GetAllDockedShips()) if (Scout.Ours(s)) return true;
            return false;
        }

        /// <summary>Queues a walk to a spot of its own and a drop for each load still carried. False if there is none.</summary>
        private static bool Leftovers(Trip t, string why)
        {
            CondOwner crew = t.Crew;
            List<Load> still = Still(t);
            if (still.Count == 0 || crew.ship == null) return false;
            t.Leftovers = true;
            Places places = new Places(crew);
            List<string> what = new List<string>();
            Dictionary<CondOwner, Dest> spots = new Dictionary<CondOwner, Dest>();
            foreach (Load l in still)
            {
                CondOwner head = Head(l, crew);
                Dest to;
                string no;
                if (!spots.TryGetValue(head, out to)) spots[head] = to = places.Find(head, 0, out no);     // loads in one stack go down together
                l.To = to ?? l.To;
                l.Item = head;
                QueueDrop(t, l, head);
                // A job the game already let go (its drop was called off) stays on the list until this drop settles it.
                if (l.Job.GetIA() != null) l.Job.SetIA(l.Drop.IA);
                what.Add(HaulLog.Item(head));
            }
            t.Replans++;
            HaulLog.Replan(t, why, "walks " + string.Join(", ", what.ToArray()) + " to a spot of its own");
            return true;
        }

        /// <summary>
        /// The trip is over. Anything of it still carried after a trip that ran its course is walked to a spot of its own,
        /// once. After that, or if the crew member is gone or not on auto-task, what is left stays with them and its job goes back.
        /// </summary>
        private static void Finish(Trip t, string why, bool leftovers = true)
        {
            if (t.Ended) return;
            CondOwner crew = t.Crew;
            bool alive = crew != null && !crew.bDestroyed;
            if (why == null && leftovers && alive && t.Unload == null && !t.Reserve && !t.Leftovers && !crew.HasCond("IsAIManual") && Leftovers(t, "leftovers")) return;
            t.Ended = true;
            Book.Release(t.Id);
            if (t.Reserve) Forget(crew);
            Leave(t);
            WorkManager work = CrewSim.objInstance != null ? CrewSim.objInstance.workManager : null;
            int put = 0, back = 0, carried = 0;
            foreach (Load l in t.Loads)
            {
                foreach (Step s in StepsOf(l))
                {
                    Cancel(s, why ?? "end");
                    Steps.Remove(s.IA);
                }
                switch (l.State)
                {
                    case State.Down:
                        if (l.Back) back++; else put++;
                        break;
                    case State.Carried:
                        if (alive && OnThem(l, crew) > 0) carried++;
                        if (alive) Rejob(work, t, l);
                        if (work != null && l.Job != null) GiveBack(work, crew, l.Job);     // a haul job again, for when it is put down
                        break;
                    default:
                        back++;
                        if (work != null && l.Job != null) GiveBack(work, crew, l.Job);
                        break;
                }
            }
            // Steps of trips long gone (a crew member removed mid-trip) are not kept.
            if (Trips.Count == 0) Steps.Clear();
            HaulLog.End(t, put, back, carried, why);
            if (t.For == Purpose.Restock) Jobs.Soon();
            if (alive && t.Unload == null && FinishedHaul.CameToNothing(put, why)) BackOff(t, carried > 0);
            if (t.Unload != null && alive)
            {
                Load kept = t.Loads.Find(l => l.Kept);
                Mined.Ended(crew, put, carried, why, kept != null ? kept.Why : "no-route");
            }
        }
    }

    /// <summary>
    /// The haul trace: one JSON object per line in BepInEx/QuartermasterHauls.jsonl, and one plain line per trip in
    /// LogOutput.log. Buffered: written at each trip's end and every five seconds. Past 5 MB the file starts afresh,
    /// the old one kept as .1.
    /// </summary>
    internal static class HaulLog
    {
        private static readonly StringBuilder Buffer = new StringBuilder();
        private static float flushed;
        private const long Most = 5L * 1024 * 1024;

        internal static bool Steps { get { return Plugin.Trace.Value == HaulTrace.Steps; } }
        private static bool Trips { get { return Plugin.Trace.Value != HaulTrace.Off; } }
        private static string File { get { return Path.Combine(Paths.BepInExRootPath, "QuartermasterHauls.jsonl"); } }

        internal static string Item(CondOwner co)
        {
            if (co == null) return "?";
            string id = co.strID ?? "";
            return Hauls.Name(co) + " x" + Math.Max(1, co.StackCount) + " #" + (id.Length > 8 ? id.Substring(0, 8) : id);
        }

        private static string Item(Hauls.Load l)
        {
            string id = l.ItemId ?? "";
            return l.Name + " x" + l.Count + " #" + (id.Length > 8 ? id.Substring(0, 8) : id);
        }

        internal static string At(Vector3 v, JsonZone z, Ship s)
        {
            string at = Mathf.RoundToInt(v.x) + "," + Mathf.RoundToInt(v.y);
            if (z != null && !string.IsNullOrEmpty(z.strName)) at = z.strName + " " + at;
            if (s != null) at += " " + s.strRegID;
            return at;
        }

        internal static string To(Hauls.Dest d)
        {
            if (d == null) return "nowhere";
            if (d.Box != null) return "in " + Item(d.Box) + " " + At(d.At, d.Zone, d.Ship);
            string at = At(d.At, d.Zone, d.Ship);
            return d.Stack != null ? "onto " + Item(d.Stack) + " " + at : at;
        }

        private sealed class Line
        {
            private readonly StringBuilder sb = new StringBuilder(256);
            internal Line(Hauls.Trip t, string ev)
            {
                sb.Append('{');
                Num("t", StarSystem.fEpoch);
                Str("clock", DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
                Str("trip", t.Id);
                Str("crew", Hauls.Name(t.Crew));
                Str("ev", ev);
            }
            private void Key(string k) { if (sb.Length > 1) sb.Append(','); Quote(sb, k); sb.Append(':'); }
            internal Line Str(string k, string v) { Key(k); if (v == null) sb.Append("null"); else Quote(sb, v); return this; }
            internal Line Num(string k, double v) { Key(k); sb.Append(v.ToString("0.###", CultureInfo.InvariantCulture)); return this; }
            internal Line Int(string k, int v) { Key(k); sb.Append(v.ToString(CultureInfo.InvariantCulture)); return this; }
            internal Line Bool(string k, bool v) { Key(k); sb.Append(v ? "true" : "false"); return this; }
            internal Line Raw(string k, string json) { Key(k); sb.Append(json); return this; }
            internal string Done() { sb.Append('}'); return sb.ToString(); }
        }

        private static void Quote(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            sb.Append('"');
        }

        private static string Q(string s) { StringBuilder sb = new StringBuilder(); Quote(sb, s ?? ""); return sb.ToString(); }

        private static void Write(Line line)
        {
            Buffer.Append(line.Done()).Append('\n');
            if (Buffer.Length > 256 * 1024) Flush();
        }

        internal static void Tick()
        {
            if (Buffer.Length > 0 && (Time.unscaledTime - flushed >= 5f || Time.unscaledTime < flushed)) Flush();
        }

        internal static void Flush()
        {
            flushed = Time.unscaledTime;
            if (Buffer.Length == 0) return;
            string text = Buffer.ToString();
            Buffer.Length = 0;
            try
            {
                string path = File;
                FileInfo info = new FileInfo(path);
                if (info.Exists && info.Length > Most)
                {
                    string old = path + ".1";
                    if (System.IO.File.Exists(old)) System.IO.File.Delete(old);
                    System.IO.File.Move(path, old);
                }
                System.IO.File.AppendAllText(path, text);
            }
            catch (Exception e) { Plugin.Once("Writing the haul trace failed", e); }
        }

        internal static string Places(Dictionary<string, int> got)
        {
            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<string, int> kv in got)
            {
                if (sb.Length > 0) sb.Append(" + ");
                sb.Append(Spoken(kv.Key)).Append(" x").Append(kv.Value);
            }
            return sb.Length == 0 ? "nowhere" : sb.ToString();
        }

        private static string Spoken(string key)
        {
            if (key.StartsWith("slot:", StringComparison.Ordinal))
            {
                string s, n = key.Substring(5);
                return Loadout.Spoken.TryGetValue(n, out s) ? s : n;
            }
            if (key.StartsWith("in:", StringComparison.Ordinal))
            {
                CondOwner co;
                return DataHandler.mapCOs.TryGetValue(key.Substring(3), out co) && co != null ? Hauls.Name(co) : key;
            }
            return key;
        }

        /// <summary>Why a pick-up does not go in a bag though they have one, in words. Null if it does, or they have none.</summary>
        private static string NoBag(Hauls.Trip t, Fill want)
        {
            if (want == null || want.Bag != null) return null;
            if (want.Bags != null) return want.Bags;
            if (t.NoBags) return "something missed the bag earlier in this trip";
            return Bags.Off != null && Live.Of(t.Crew, null).Bags().Count > 0 ? Bags.Off : null;
        }

        internal static void Plan(Hauls.Trip t, Choice c, float reach, float carry, double ms)
        {
            if (!Trips) return;
            StringBuilder loads = new StringBuilder("[");
            for (int i = 0; i < t.Loads.Count; i++)
            {
                Hauls.Load l = t.Loads[i];
                if (i > 0) loads.Append(',');
                loads.Append("{\"item\":").Append(Q(Item(l))).Append(",\"carry\":").Append(Q(l.Want != null ? l.Want.Want : "?")).Append(",\"to\":").Append(Q(To(l.To)));
                string no = NoBag(t, l.Want);
                if (no != null) loads.Append(",\"nobag\":").Append(Q(no));
                loads.Append('}');
            }
            loads.Append(']');
            StringBuilder left = new StringBuilder("[");
            for (int i = 0; i < c.Left.Count; i++)
            {
                if (i > 0) left.Append(',');
                CondOwner co = c.Left[i].Key.Source as CondOwner;
                left.Append("{\"item\":").Append(Q(Item(co))).Append(",\"why\":").Append(Q(c.Left[i].Value));
                string limit;
                if (c.Limits.TryGetValue(c.Left[i].Key, out limit)) left.Append(",\"limit\":").Append(Q(limit));
                left.Append('}');
            }
            left.Append(']');
            Line line = new Line(t, "plan").Str("ship", t.ShipId);
            if (t.For == Purpose.Restock) line.Bool(t.Trash ? "rubbish" : "restock", true);
            Write(line.Str("first", Item(t.Loads[0])).Raw("load", loads.ToString())
                .Raw("walk", "{\"reach\":" + Mathf.RoundToInt(reach) + ",\"carry\":" + (carry >= 0f && carry < float.MaxValue ? Mathf.RoundToInt(carry).ToString(CultureInfo.InvariantCulture) : "null") + "}")
                .Raw("left", left.ToString()).Int("stacks", c.Stacks.Count).Num("ms", ms));
        }

        /// <summary>A miner's trip with the ore they mined: nothing is picked up, so "carry" is where each stack is now.</summary>
        internal static void Unload(Hauls.Trip t, int kept, double ms)
        {
            if (!Trips) return;
            StringBuilder loads = new StringBuilder("[");
            for (int i = 0; i < t.Loads.Count; i++)
            {
                Hauls.Load l = t.Loads[i];
                if (i > 0) loads.Append(',');
                loads.Append("{\"item\":").Append(Q(Item(l))).Append(",\"carry\":").Append(Q(Spoken(Hauls.KeyOf(l.Item)))).Append(",\"to\":").Append(Q(To(l.To))).Append('}');
            }
            Write(new Line(t, "plan").Str("ship", t.ShipId).Str("unload", t.Unload).Raw("load", loads.Append(']').ToString()).Int("kept", kept).Num("ms", ms));
        }

        internal static void Refused(Hauls.Trip t, CondOwner item, string code, string carry, string reason, double ms)
        {
            if (!Trips) return;
            Write(new Line(t, "plan").Str("ship", t.ShipId).Str("first", Item(item)).Raw("load", "[]").Str("refused", code).Str("carry", carry)
                .Str("status", reason).Num("ms", ms));
            Write(new Line(t, "end").Int("put", 0).Int("back", 1).Int("carried", 0).Int("replans", 0).Num("mins", 0).Str("why", code));
            Plugin.Log.LogInfo("Haul " + t.Id + ", " + Hauls.Name(t.Crew) + ": did not start. " + reason);
            Flush();
        }

        internal static void Pick(Hauls.Trip t, Hauls.Load l, Fill want, Dictionary<string, int> got, bool ok, bool planned, int left, string fell, string bag)
        {
            if (!Steps) return;
            Line line = new Line(t, "pick").Str("item", Item(l)).Str("want", want != null ? want.Want : null).Str("got", Places(got)).Bool("ok", ok).Bool("planned", planned);
            if (left > 0) line.Int("left", left);
            string no = NoBag(t, want);
            if (bag != null) line.Str("bag", bag);
            else if (no != null) line.Str("nobag", no);
            line.Str("fell", fell);
            Write(line);
        }

        internal static void Model(Hauls.Trip t, Hauls.Load l, Fill want, Dictionary<string, int> got, string before)
        {
            if (!Steps) return;
            Write(new Line(t, "model").Str("item", Item(l)).Str("want", want.Want).Str("got", Places(got)).Str("before", before));
        }

        internal static void Replan(Hauls.Trip t, string why, string what)
        {
            if (!Steps) return;
            Write(new Line(t, "replan").Str("why", why).Str("what", what));
        }

        internal static void Walk(Hauls.Trip t, Hauls.Load l, bool ok, string why)
        {
            if (!Steps) return;
            Write(new Line(t, "walk").Str("item", Item(l)).Str("to", To(l.To)).Bool("ok", ok).Str("why", why));
        }

        internal static void Split(Hauls.Trip t, Hauls.Load l, CondOwner rest)
        {
            if (!Steps) return;
            Write(new Line(t, "replan").Str("why", "split").Str("what", "also puts down " + Item(rest) + ", the rest of " + Item(l)));
        }

        internal static void Skip(Hauls.Trip t, Hauls.Load l)
        {
            if (!Steps) return;
            string limit = l.State == Hauls.State.Skipped && l.Pick != null && l.Pick.Held && l.Pick.Want != null ? l.Pick.Want.Limit : null;
            Line line = new Line(t, "skip").Str("item", Item(l)).Str("why", l.Why);
            if (limit != null) line.Str("limit", limit);
            Write(line);
        }

        internal static void Drop(Hauls.Trip t, Hauls.Load l, bool ok, string why)
        {
            if (!Steps) return;
            Write(new Line(t, l.To != null && l.To.Box != null ? "put" : "drop").Str("item", Item(l)).Str("at", l.Landed).Str("want", To(l.To)).Bool("ok", ok).Str("why", why));
        }

        internal static void Suspend(Hauls.Trip t, string why, int carried)
        {
            if (!Trips) return;
            Write(new Line(t, "suspend").Str("why", why).Int("carried", carried));
            Plugin.Log.LogInfo("Haul " + t.Id + ", " + Hauls.Name(t.Crew) + ": " + Reason(why) + " with " + carried + " still carried; put away when the hauler"
                + " is next idle on auto-task" + (t.Reserve ? "." : ", else " + (carried == 1 ? "its job goes" : "their jobs go") + " back after 10 game minutes."));
        }

        /// <summary>A trip gives up its room and its jobs; what is still carried is remembered.</summary>
        internal static void LetGo(Hauls.Trip t, string why, int carried)
        {
            if (!Trips) return;
            Write(new Line(t, "letgo").Str("why", why).Int("carried", carried));
            Plugin.Log.LogInfo("Haul " + t.Id + ", " + Hauls.Name(t.Crew) + ": gives up its room and its jobs (" + Reason(why) + ")" + (carried > 0 ? "; " + carried + " still carried, put away when the hauler is next idle on auto-task" + (StarSystem.fEpoch < t.Until ? ", 10 game minutes from now at the soonest." : ".") : "."));
        }

        /// <summary>One thing has used up its re-plans: every reason so far.</summary>
        internal static void GiveUp(Hauls.Trip t, Hauls.Load l)
        {
            if (!Trips) return;
            Write(new Line(t, "giveup").Str("item", Item(l)).Str("why", string.Join(", ", l.Faults.ToArray())));
            List<string> said = new List<string>();
            foreach (string f in l.Faults) said.Add(Reason(f));
            Plugin.Log.LogInfo("Haul " + t.Id + ", " + Hauls.Name(t.Crew) + ": gives up on a place for " + l.Name + " (" + string.Join(", ", said.ToArray()) + ").");
        }

        internal static void Resume(Hauls.Trip t, double waited)
        {
            if (!Trips) return;
            Write(new Line(t, "resume").Num("mins", Math.Max(0.0, waited / 60.0)));
        }

        internal static void End(Hauls.Trip t, int put, int back, int carried, string why)
        {
            double mins = Math.Max(0.0, (StarSystem.fEpoch - t.Started) / 60.0);
            if (Trips)
            {
                Write(new Line(t, "end").Int("put", put).Int("back", back).Int("carried", carried).Int("replans", t.Replans).Num("mins", mins).Str("why", why));
                Plugin.Log.LogInfo(Sentence(t, put, back, carried, why, mins));
            }
            Flush();
        }

        /// <summary>"Haul b7e1, Bryan Owen: 7 of 8 put away (Stockpile 1, J-SLA); 1 left where it was (no room); nothing still carried; 2 re-plans; 4 min."</summary>
        private static string Sentence(Hauls.Trip t, int put, int back, int carried, string why, double mins)
        {
            List<string> zones = new List<string>(), lefts = new List<string>();
            int outside = 0;
            foreach (Hauls.Load l in t.Loads)
            {
                if (l.State == Hauls.State.Down && !l.Back && l.To != null && (l.To.Zone != null || l.To.Box != null))
                {
                    string z = (l.To.Zone != null ? l.To.Zone.strName : Hauls.Name(l.To.Box)) + (l.To.Ship != null ? ", " + l.To.Ship.strRegID : "");
                    if (!zones.Contains(z)) zones.Add(z);
                }
                if (l.State == Hauls.State.Down && l.Back) outside++;
                if (l.State == Hauls.State.Skipped || l.State == Hauls.State.Waiting) lefts.Add(Reason(l.Why));
            }
            StringBuilder sb = new StringBuilder();
            sb.Append("Haul ").Append(t.Id).Append(", ").Append(Hauls.Name(t.Crew)).Append(t.Trash ? " (rubbish): " : t.For == Purpose.Restock ? " (restocking): " : t.Unload == null ? ": " : t.Unload == "full" ? " (mined ore, no room for more): " : " (mined ore, no more to mine): ").Append(put).Append(" of ").Append(t.Loads.Count).Append(" put away");
            if (zones.Count > 0) sb.Append(" (").Append(string.Join("; ", zones.ToArray())).Append(')');
            if (lefts.Count > 0) sb.Append("; ").Append(lefts.Count).Append(" left where ").Append(lefts.Count == 1 ? "it was" : "they were").Append(" (").Append(string.Join(", ", Distinct(lefts))).Append(')');
            if (outside > 0) sb.Append("; ").Append(outside).Append(t.For == Purpose.Restock ? " set down on the deck" : " put down outside a zone, " + (outside == 1 ? "its job" : "their jobs") + " back");
            sb.Append("; ").Append(carried == 0 ? "nothing still carried" : carried + " still carried");
            sb.Append("; ").Append(t.Replans == 0 ? "no re-plans" : t.Replans == 1 ? "1 re-plan" : t.Replans + " re-plans");
            sb.Append("; ").Append(Math.Max(0, (int)Math.Round(mins))).Append(" min");
            if (why != null) sb.Append("; stopped early (").Append(Reason(why)).Append(')');
            return sb.Append('.').ToString();
        }

        private static string[] Distinct(List<string> all)
        {
            List<string> d = new List<string>();
            foreach (string s in all) if (!d.Contains(s)) d.Add(s);
            return d.ToArray();
        }

        private static string Reason(string code)
        {
            switch (code)
            {
                case "no-room-hands": return "no free hand";
                case "no-room-pack": return "no room in hands or bags";
                case "would-swap": return "would drop what is dragged";
                case "bag-full": return "no room in the bag, and would drop what is dragged";
                case "came-along": return "picked up with another of its kind";
                case "home": return "already in the stockpile";
                case "own-stack": return "would join their own things";
                case "item-gone": return "item gone";
                case "item-taken": return "taken by someone else";
                case "order": return "interrupted";
                case "auto-off": return "auto-task switched off";
                case "away": return "none of your ships is docked there";
                case "retest": return "the game called it off";
                case "no-route": return "no way there";
                case "model": return "did not fit as predicted";
                case "superseded": return "a new trip began";
                case "gone": return "the hauler is gone";
                case "timeout": return "nothing done for 10 game minutes";
                case "broken-off": return "broken off each of the 3 times it was picked up again";
                case "dest-full": return "no room there";
                case "dest-gone": return "the place is gone";
                case "no-zone": return "nowhere takes it";
                case "leftover": return "some of it stayed with them";
                case "dead": return "the hauler died";
                case "knocked-out": return "the hauler was knocked out";
                case "load": return "the game was loaded";
                case "resume": return "picked up again";
                case null: return "?";
                default: return code;
            }
        }
    }

    // ---- hooks ----

    /// <summary>The game hands a crew member a haul job: plan the trip here instead (Hauling/Planner).</summary>
    [HarmonyPatch(typeof(CondOwner), "HandleHaulTask")]
    internal static class HaulPlanned
    {
        private static bool Prefix(CondOwner __instance, Task2 task, ref bool __result)
        {
            Interaction claim = task != null ? task.GetIA() : null;
            try { return !Hauls.Plan(__instance, task, ref __result); }
            catch (Exception e)
            {
                Plugin.Once("Planning a haul trip failed (the game's own trip is used)", e);
                Hauls.Undo(__instance, task, claim);
                return true;
            }
        }
    }

    /// <summary>Before and after each pick-up and drop of a planned trip, with the game's own reply (the hand-over, the putting down) inside.</summary>
    [HarmonyPatch(typeof(Interaction), "ApplyChain")]
    internal static class HaulStep
    {
        private static bool Prefix(Interaction __instance, out Hauls.Step __state)
        {
            __state = null;
            try
            {
                __state = Hauls.Before(__instance);
                if (__state == null) Bags.Fetching(__instance);
            }
            catch (Exception e) { Plugin.Once("Following a haul step failed", e); }
            return __state == null || !__state.Held;
        }

        private static void Postfix(Interaction __instance, Hauls.Step __state)
        {
            Bags.Done(__instance);
            if (__state == null) return;
            try { Hauls.After(__state); }
            catch (Exception e) { Plugin.Once("Following a haul step failed", e); }
        }
    }

    /// <summary>A planned drop is put down at the tile chosen for it first, then where the game would have put it.</summary>
    [HarmonyPatch(typeof(CondOwner), "DropCO", new[] { typeof(CondOwner), typeof(bool), typeof(Ship), typeof(float), typeof(float), typeof(bool), typeof(Func<int[], int[]>), typeof(int), typeof(bool) })]
    internal static class HaulSteer
    {
        private static void Prefix(CondOwner objCO, int maxDropRange, ref bool ignoreZones, ref Func<int[], int[]> sortingProvider)
        {
            Hauls.Step s = Hauls.Steer;
            if (s == null || objCO == null || !Hauls.Holds(s.Load, objCO)) return;     // not the stack this drop is for
            if (s.Trip.Reserve)
            {
                // Every try of this put-down keeps to the zone, and to spots nobody else is on the way to. One set down for
                // want of room goes anywhere near, outside the zones first: kept to the full zone they stand in, it would
                // only be handed back to them.
                ignoreZones = s.Load.Set;
                if (sortingProvider == null) sortingProvider = tiles => Hauls.Free(s, tiles);
                return;
            }
            Hauls.Steer = null;                 // the first put-down only: the game's own widening is left as it is
            if (ignoreZones || maxDropRange != 2 || sortingProvider != null || s.Load.To == null) return;
            int want = s.Load.To.Index;
            sortingProvider = tiles =>
            {
                int at = Array.IndexOf(tiles, want);
                if (at <= 0) return tiles;
                int[] sorted = new int[tiles.Length];
                sorted[0] = want;
                int n = 1;
                for (int i = 0; i < tiles.Length; i++) if (i != at) sorted[n++] = tiles[i];
                return sorted;
            };
        }
    }

    /// <summary>
    /// An idle crew member is about to be given work: a haul trip of theirs comes first. One that was interrupted is picked
    /// up again here, so what they carry is put away before anything new. Then a miner's ore, if it is due (Mined.Unload).
    /// </summary>
    [HarmonyPatch(typeof(CondOwner), "GetWork")]
    internal static class HaulResumed
    {
        private static bool Prefix(CondOwner __instance, ref IEnumerator __result)
        {
            try
            {
                if (!Hauls.Busy(__instance) && !Mined.Unload(__instance)) return true;
                __result = Nothing();
                return false;
            }
            catch (Exception e)
            {
                Plugin.Once("Picking up an interrupted haul trip failed", e);
                return true;
            }
        }

        internal static IEnumerator Nothing() { yield break; }
    }

    /// <summary>One of a planned trip's steps is taken off the queue unfinished.</summary>
    [HarmonyPatch(typeof(CondOwner), "ClearInteraction")]
    internal static class HaulStepCleared
    {
        private static void Prefix(CondOwner __instance, Interaction objInteraction)
        {
            try { Hauls.Clearing(__instance, objInteraction); }
            catch (Exception e) { Plugin.Once("Following a haul step failed", e); }
        }
    }

    /// <summary>
    /// Stock fault (Hauling/KeepHaulJobs). The game turns each haul job of a trip into a plain pick-up while the trip runs.
    /// If the trip is cut short the job goes back on the list as that pick-up, and the next crew member picks the thing up
    /// and keeps it: no drop follows. A haul job let go stays a haul job.
    /// </summary>
    [HarmonyPatch(typeof(WorkManager), "UnclaimTask", new[] { typeof(Task2) })]
    internal static class KeepHaulJob
    {
        private static void Prefix(Task2 task)
        {
            try { if (Plugin.KeepHaulJobs.Value) Keep(task); }
            catch (Exception e) { Plugin.Once("Keeping a haul job failed", e); }
        }

        internal static void Keep(Task2 task)
        {
            if (task != null && task.strInteraction == "PickupItemStack" && task.strName != null && task.strName.StartsWith("HaulJob", StringComparison.Ordinal))
                task.strInteraction = "ACTHaulItem";
        }
    }

    /// <summary>The same for haul jobs saved in that state by an earlier session.</summary>
    [HarmonyPatch(typeof(WorkManager), "LoadTasksFromSave")]
    internal static class KeepHaulJobLoaded
    {
        private static void Prefix(JsonGameSave jgs)
        {
            try
            {
                if (!Plugin.KeepHaulJobs.Value || jgs == null || jgs.aTasksUnclaimed == null) return;
                foreach (Task2 task in jgs.aTasksUnclaimed) KeepHaulJob.Keep(task);
            }
            catch (Exception e) { Plugin.Once("Keeping saved haul jobs failed", e); }
        }
    }
}
