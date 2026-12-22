using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Ostranauts.Ships;
using Quartermaster.Model;
using UnityEngine;

namespace Quartermaster
{
    /// <summary>
    /// Haul trips with Hauling/Reserve: room kept in the ledger, a look at the spot on arrival, another place for what
    /// cannot go where it was meant to, and interrupted trips finished whatever interrupted them. Restocking trips are
    /// planned here too, and carried out by the same steps.
    /// </summary>
    internal static partial class Hauls
    {
        /// <summary>Room kept for things on their way: by trips, and by restocking jobs nobody has taken yet (Jobs).</summary>
        internal static readonly RoomLedger Book = new RoomLedger();
        /// <summary>Things set down on the deck for want of anywhere better.</summary>
        private static readonly Rests Downs = new Rests();
        /// <summary>Game seconds between two goes at an interrupted trip, so that whatever interrupts it gets its turn.</summary>
        private const double Pause = 20.0;

        internal static bool Reserving { get { return On && Plugin.Reserve.Value; } }

        /// <summary>
        /// Set down a short while ago for want of room: nobody is to pick it straight up again. Asked of every piece of its
        /// stack, since the whole stack is what would be picked up, whichever piece the job names.
        /// </summary>
        internal static bool SetDown(CondOwner item)
        {
            if (Downs.Count == 0) return false;
            foreach (CondOwner u in (item.coStackHead ?? item).StackAsList) if (u != null && Downs.Has(u.strID, StarSystem.fEpoch)) return true;
            return false;
        }

        /// <summary>The job belongs to a trip under way.</summary>
        internal static bool Bound(Task2 job)
        {
            Interaction ia = job.GetIA();
            return ia != null && Steps.ContainsKey(ia);
        }

        // ---- room ----

        private static void Claim(Trip t, Load l, int count)
        {
            if (!t.Reserve || l.To == null || l.Item == null) return;
            Thing x = Live.Item(l.Item);
            x.Count = count;
            Claim c = new Claim { Trip = t.Id, Item = l.ItemId, Thing = x };
            if (l.To.Box != null) c.Box = l.To.Box.strID;
            else
            {
                c.Reg = l.To.Ship.strRegID;
                c.Tile = l.To.Index;
                c.Cells = l.To.Cells ?? new List<int> { l.To.Index };
            }
            Book.Release("", l.ItemId);         // room its restocking job was keeping
            Book.Take(c);
        }

        /// <summary>After anything has happened to a trip: room is kept only for what is still on its way, and the note on the hauler says what that is.</summary>
        private static void Tally(Trip t)
        {
            if (!t.Reserve || t.Ended) return;
            foreach (Load l in t.Loads) if (l.State == State.Down || l.State == State.Skipped) Book.Release(t.Id, l.ItemId);
            Note(t);
        }

        private sealed partial class Places
        {
            private Places(Berths b) { berths = b; }

            internal ICollection<string> Shut { set { berths.Shut = value; } }
            internal ICollection<string> Items { set { berths.Items = value; } }

            /// <summary>The kept-stocked containers, as places for what they list, and the garbage furnaces for rubbish: the one its job was made for, then the nearest.</summary>
            internal static Places ForRacks(CondOwner crew)
            {
                return new Places(new Berths(new[]
                {
                    new Ground
                    {
                        Name = "racks", Reg = "", Tiles = new int[0], Takes = x => Jobs.Wants((CondOwner)x.Source), Piles = x => new List<Pile>(), Cells = (x, i) => null,
                        Boxes = x => Usable(Jobs.RacksFor((CondOwner)x.Source), (CondOwner)x.Source, crew)
                    }
                }, Book));
            }

            /// <summary>
            /// A spot for each stack they would be carrying, not for each thing: single pieces gathered into one stack go down
            /// together. Worked out afresh for the whole trip each time, and kept only if every stack has one. Null, or why not.
            /// </summary>
            /// <param name="d0">Where the job's own thing goes if only part of it is in a stack that finds no spot.</param>
            internal string For(IList<Carried> stacks, Dest d0, ref Dictionary<int, Dest> dests)
            {
                berths.Clear();
                List<string> ids = new List<string>();
                foreach (Carried c in stacks) foreach (Thing x in c.From) ids.Add(x.Id);
                berths.Items = ids;
                Dictionary<int, Dest> to = new Dictionary<int, Dest>();
                Dictionary<int, int> most = new Dictionary<int, int>();
                foreach (Carried c in stacks)
                {
                    string no;
                    Dest d = Find((CondOwner)c.Stack.Source, c.Count, out no);
                    if (d == null)
                    {
                        if (c.Loads.Count > 1 || !c.Loads.ContainsKey(0)) return no;
                        d = d0;
                    }
                    foreach (KeyValuePair<int, int> kv in c.Loads)
                    {
                        int had;
                        if (most.TryGetValue(kv.Key, out had) && had >= kv.Value) continue;     // split over two stacks: where most of it goes
                        most[kv.Key] = kv.Value;
                        to[kv.Key] = d;
                    }
                }
                dests = to;
                return null;
            }

            /// <summary>The containers standing in a zone, by the game's own rule for its overflow: open ones, kept-stocked ones left out.</summary>
            private static Func<Thing, IEnumerable<Box>> Standing(JsonZone z, Ship zs, CondOwner crew)
            {
                List<CondOwner> all = null;
                return x =>
                {
                    if (all == null) all = Actions.Ready() ? zs.GetHaulDestContainers(z) : new List<CondOwner>();
                    return Usable(all, (CondOwner)x.Source, crew);
                };
            }

            private static IEnumerable<Box> Usable(List<CondOwner> all, CondOwner co, CondOwner crew)
            {
                foreach (CondOwner box in all)
                    if (box != null && box != co && box.Item != null && box.tf != null && Room(box.objContainer, co) && (crew == null || Reaches(crew, box)))
                        yield return new Box { Id = box.strID, Thing = Boxed(box), Source = box };
            }
        }

        private static readonly Dictionary<CondOwner, Thing> Wrapped = new Dictionary<CondOwner, Thing>();
        private static readonly Dictionary<string, bool> Ways = new Dictionary<string, bool>();
        private static int lookedAt = -1;

        private static void Frame()
        {
            if (lookedAt == Time.frameCount) return;
            lookedAt = Time.frameCount;
            Wrapped.Clear();
            Ways.Clear();
        }

        /// <summary>A container and what is in it, as the model has it. Good for a frame.</summary>
        internal static Thing Boxed(CondOwner box)
        {
            Frame();
            Thing t;
            if (!Wrapped.TryGetValue(box, out t)) Wrapped[box] = t = Live.Item(box);
            return t;
        }

        /// <summary>Whether they can walk up to a container, as the action that puts things in it will ask.</summary>
        private static bool Reaches(CondOwner crew, CondOwner box)
        {
            if (crew.Pathfinder == null) return true;
            Frame();
            string k = crew.strID + "|" + box.strID;
            bool way;
            if (Ways.TryGetValue(k, out way)) return way;
            JsonInteraction put;
            Vector2 at = box.GetPos("use");
            Tile tile = crew.ship.GetTileAtWorldCoords1(at.x, at.y, true);
            way = tile != null && DataHandler.dictInteractions.TryGetValue(Actions.StoreJob, out put)
                && crew.Pathfinder.CheckGoal(tile, put.fTargetPointRange, box, crew.HasAirlockPermission(false)).HasPath;
            return Ways[k] = way;
        }

        /// <summary>A stack is about to be put down: null if its spot is still good for all of it, else why not.</summary>
        private static string NoGood(Step s)
        {
            Load l = s.Load;
            if (l.Here) return null;
            if (l.Walk == null || !l.Walk.Done) return l.Walk != null && l.Walk.Why != null ? l.Walk.Why : "no-route";
            CondOwner stack = s.IA.objThem;
            if (stack == null || stack.Item == null || l.To == null || l.To.Ship == null) return null;
            Ship ship = l.To.Ship;
            Tile tile = l.To.Index >= 0 && l.To.Index < ship.aTiles.Count ? ship.aTiles[l.To.Index] : null;
            if (tile == null) return "dest-gone";
            JsonZone z = tile.jZone;
            if (!l.Set && (z == null || !Places.Stockpile(z) || !Places.Takes(z, stack))) return "dest-gone";
            if (Places.Fits(stack.Item, Places.Spot(ship, stack.Item, l.To.Index), ship, l.Set ? null : z)) return null;
            int count = l.Single ? 1 : stack.StackCount;
            List<CondOwner> here = z != null ? ship.GetCOsInZone(z, Ship.CtHaulDest, false) : null;
            if (here != null)
                foreach (CondOwner o in here)
                {
                    if (o == null || o == stack || o.coStackHead != null || o.tf == null || o.CanStackOnItem(stack) < count) continue;
                    Tile under = ship.GetTileAtWorldCoords1(o.tf.position.x, o.tf.position.y, true);
                    if (under != null && under.Index == l.To.Index) return null;
                }
            return "dest-full";
        }

        /// <summary>The tiles a put-down may use, its own spot first, those kept for others left out. One with no spot of its own: outside the zones first.</summary>
        internal static int[] Free(Step s, int[] tiles)
        {
            Load l = s.Load;
            Ship ship = l.To != null ? l.To.Ship : s.Trip.Crew.ship;        // with no spot of its own it goes down where they stand
            int first = l.To != null ? l.To.Index : -1;
            List<int> sorted = new List<int>(tiles.Length), zoned = new List<int>();
            if (Array.IndexOf(tiles, first) >= 0) sorted.Add(first);
            string[] own = { l.ItemId };
            Thing x = new Thing { Def = l.Item != null ? l.Item.strCODef : null, Source = l.Item };
            foreach (int t in tiles)
            {
                if (t == first || (ship != null && Book.Shared(ship.strRegID, t, null, x, own) < 0)) continue;
                bool zone = l.Set && ship != null && t >= 0 && t < ship.aTiles.Count && ship.aTiles[t] != null && ship.aTiles[t].jZone != null;
                (zone ? zoned : sorted).Add(t);
            }
            sorted.AddRange(zoned);
            return sorted.ToArray();
        }

        // ---- into a container ----

        /// <summary>
        /// The hauler is at a rack, or a container standing in a zone: everything of the trip meant for it goes in. Only what
        /// the trip picked up is taken off a stack they had already.
        /// </summary>
        private static void Stow(Step s)
        {
            Trip t = s.Trip;
            Load l = s.Load;
            CondOwner crew = t.Crew, box = s.IA.objThem;
            HashSet<string> types = box != null ? Racks.Types(box) : null;
            if (box == null || box.bDestroyed || box.objContainer == null || box.objCOParent != null || box.HasCond("IsLocked")
                || (t.For == Purpose.Restock ? !Racks.Takes(box, l.Item) : types != null || Rubbish.Furnace(box))) s.Why = "dest-gone";
            else
            {
                HashSet<string> ours = new HashSet<string>();
                List<CondOwner> heads = new List<CondOwner>();
                foreach (Load o in t.Loads)
                {
                    if (o.State != State.Carried || o.To == null || o.To.Box != box || (o != l && !Due(o.Drop))) continue;
                    foreach (string id in o.Units)
                    {
                        CondOwner u = Unit(id);
                        if (u == null || Root(u) != crew) continue;
                        ours.Add(id);
                        CondOwner head = u.coStackHead ?? u;
                        if (!heads.Contains(head)) heads.Add(head);
                    }
                }
                foreach (CondOwner head in heads)
                {
                    List<CondOwner> stack = new List<CondOwner>(head.StackAsList);
                    if (stack.TrueForAll(u => ours.Contains(u.strID))) { if (Places.Room(box.objContainer, head)) Into(crew, box, head); }
                    else
                        for (int i = stack.Count - 1; i >= 0 && ours.Contains(stack[i].strID); i--)     // newcomers are on top
                        {
                            stack[i].PopHeadFromStack();
                            if (Places.Room(box.objContainer, stack[i])) { if (Into(crew, box, stack[i])) continue; }
                            else Back(crew, stack[i]);
                            break;
                        }
                }
                if (OnThem(l, crew) > 0) s.Why = "dest-full";
            }
            Settle(t);
            if (l.State == State.Carried) Keep(l);
            Tally(t);
            dirty = true;
        }

        private static bool Into(CondOwner crew, CondOwner box, CondOwner item)
        {
            item.RemoveFromCurrentHome();
            CondOwner left = box.AddCO(item, false, true, false);
            if (left == null) return true;
            Back(crew, left);
            return false;
        }

        private static void Back(CondOwner crew, CondOwner item)
        {
            CondOwner left = crew.AddCO(item, false, true, true);
            if (left != null) crew.DropCO(left, false);
        }

        /// <summary>Queued, and neither done nor taken off.</summary>
        private static bool Due(Step s) { return s != null && !s.Done && !s.Cut; }

        /// <summary>Somewhere inside the container.</summary>
        private static bool Within(CondOwner co, CondOwner box)
        {
            for (int i = 0; i < 12 && co != null; i++)
            {
                co = co.objCOParent;
                if (co == box) return co != null;
            }
            return false;
        }

        // ---- when it cannot go where it was meant to ----

        /// <summary>
        /// One of the trip's things lies on the deck, not where it was to go: it was set down for want of room, or the hauler
        /// dropped it. Its haul job stays on it, and nobody touches it for five game minutes (longer each time). True if that is what happened.
        /// </summary>
        private static bool Lying(Trip t, Load l, CondOwner down, WorkManager work)
        {
            if (t.For == Purpose.Mined || (down.objCOParent != null && t.For != Purpose.Restock)) return false;
            l.Back = true;
            if (down.objCOParent != null) return true;
            foreach (string id in l.Units) Downs.Add(id, StarSystem.fEpoch);
            if (!l.Units.Contains(down.strID)) Downs.Add(down.strID, StarSystem.fEpoch);
            if (work == null || l.Job == null) return true;
            string why = l.Faults.Count > 0 ? l.Faults[0] : null;
            l.Job.strStatus = (why == "dest-full" || why == "dest-gone" || why == "no-zone" ? "No room in a haul zone" : why == "no-route" ? "No way to a haul zone" : "Did not get to a haul zone")
                + ", waiting. Set down here by " + Name(t.Crew) + ".";
            CondOwner named = Unit(l.Job.strTargetCOID);
            if (named != null && (named.coStackHead ?? named) == down) work.UnclaimTask(l.Job);
            else Rejob(work, l, down);
            return true;
        }

        /// <summary>A piece lying where it is not to stay.</summary>
        private static bool Loose(Trip t, CondOwner piece)
        {
            CondOwner head = piece.coStackHead ?? piece;
            return head.objCOParent == null && (t.For == Purpose.Restock || !Stored(head));
        }

        private static void Fault(Trip t, Load l, string why)
        {
            CondOwner head = Head(l, t.Crew);
            l.Tries++;
            l.Faults.Add(why);
            if (l.To != null && !l.Set) l.Shut.Add(l.To.Key);
            foreach (Load o in t.Loads) if (o == l || (head != null && o.State == State.Carried && Holds(o, head))) Book.Release(t.Id, o.ItemId);
        }

        /// <summary>
        /// Everything still carried with nothing under way to put it down gets somewhere else to go: another spot in the same
        /// zone, another zone or container, and in the end the deck outside. Each go at it is counted, so it ends.
        /// </summary>
        private static void Mend(Trip t)
        {
            for (int i = 0; i < Replans.Most + Replans.MostDowns + 2; i++)
            {
                List<Load> go = Another(t);
                if (go.Count == 0) return;
                Nearest(t, t.Crew.tf.position, go);
                foreach (Load l in go) if (l.Job != null && l.Job.GetIA() != null && Due(l.Drop)) l.Job.SetIA(l.Drop.IA);
            }
        }

        /// <summary>The loads that have been given a new place to go.</summary>
        private static List<Load> Another(Trip t)
        {
            CondOwner crew = t.Crew;
            List<Load> go = new List<Load>();
            bool air = crew.Pathfinder != null && crew.HasAirlockPermission(false);
            Func<Tile, bool> way = x => x != null && x.coProps != null && (crew.Pathfinder == null || crew.Pathfinder.CheckGoal(x, 0f, x.coProps, air).HasPath);
            foreach (Load l in t.Loads)
            {
                if (l.State != State.Carried || l.Kept || l.Why == "own-stack" || Due(l.Drop)) continue;
                CondOwner head = Head(l, crew);
                if (head == null) continue;
                if (go.Exists(o => Holds(o, head)) || Later(t, l, head)) { l.Fresh = false; continue; }     // it goes down with another load in the same stack
                string why = l.Drop != null && l.Drop.Why != null ? l.Drop.Why : l.Walk != null && l.Walk.Why != null ? l.Walk.Why : l.Walk == null && l.Drop == null ? "no-route" : "leftover";
                if (l.Fresh) why = "resume";
                else Fault(t, l, why);
                l.Fresh = false;
                l.Item = head;
                if (t.For != Purpose.Mined) l.Single = Mixed(head, t);

                Dest to = null;
                string no = null;
                if (l.Tries <= Replans.Most && l.Downs == 0)
                {
                    Places places = t.For == Purpose.Restock ? Places.ForRacks(crew) : new Places(crew, t.For == Purpose.Mined, l.To != null ? l.To.Zone : null);
                    places.Shut = l.Shut;
                    to = places.Reach(head, l.Single ? OnThem(l, crew) : 0, way, out no);
                    if (to == null) l.Faults.Add(no);
                }
                bool gaveUp;
                Onward next = Replans.Next(t.For, l.Tries, to != null, l.Downs, out gaveUp);
                if (gaveUp && !l.GaveUp) { l.GaveUp = true; HaulLog.GiveUp(t, l); }
                if (next == Onward.Keep)
                {
                    l.Kept = true;
                    l.Why = l.Faults.Count > 0 ? l.Faults[l.Faults.Count - 1] : why;
                    Keep(l);
                    continue;
                }
                if (next == Onward.SetDown)
                {
                    l.Set = true;
                    to = ++l.Downs == 1 ? Deck(crew, l, head, way) : null;
                    l.Here = to == null;
                }
                foreach (Load o in t.Loads)
                    if (o == l || (o.State == State.Carried && Holds(o, head)))
                    {
                        o.To = to;
                        o.Set = l.Set;
                        Claim(t, o, Math.Max(1, OnThem(o, crew)));
                    }
                t.Replans++;
                HaulLog.Replan(t, why, HaulLog.Item(head) + (l.Here ? " is set down where they stand" : (l.Set ? " is set down outside the zone, " : " goes to ") + HaulLog.To(to)));
                go.Add(l);
            }
            return go;
        }

        /// <summary>The last resort: the nearest free deck to where it was meant to go that is in no zone and can be walked to.</summary>
        private static Dest Deck(CondOwner crew, Load l, CondOwner head, Func<Tile, bool> way)
        {
            if (head.Item == null) return null;
            Vector3 at = l.To != null ? l.To.At : crew.tf.position;
            List<KeyValuePair<float, long>> near = new List<KeyValuePair<float, long>>();
            foreach (long k in Salvage.Walk(crew.ship, new List<Vector2> { new Vector2(crew.tf.position.x, crew.tf.position.y) }).Keys)
            {
                float x = (int)(k >> 32) - at.x, y = (int)(uint)(k & 0xffffffffL) - at.y;
                near.Add(new KeyValuePair<float, long>(x * x + y * y, k));
            }
            near.Sort((a, b) => a.Key.CompareTo(b.Key));
            Thing thing = Live.Item(head);
            int looks = 0;
            foreach (KeyValuePair<float, long> kv in near)
            {
                Tile tile = crew.ship.GetTileAtWorldCoords1((int)(kv.Value >> 32), (int)(uint)(kv.Value & 0xffffffffL), true);
                if (tile == null || tile.jZone != null || tile.IsPortal || tile.IsWall || tile.coProps == null || tile.coProps.ship == null || Tile.IsFloatTile(tile)) continue;
                Ship ship = tile.coProps.ship;
                Vector3 v = Places.Spot(ship, head.Item, tile.Index);
                List<int> cells = Places.Cells(ship, head.Item, v);
                if (cells.Exists(c => c >= ship.aTiles.Count || ship.aTiles[c] == null || ship.aTiles[c].jZone != null)) continue;
                if (Book.Shared(ship.strRegID, tile.Index, cells, thing) != 0 || !Places.Fits(head.Item, v, ship, null)) continue;
                if (way(tile)) return new Dest { Ship = ship, Tile = tile, Index = tile.Index, At = v, Cells = cells };
                if (++looks >= 12) break;
            }
            return null;
        }

        // ---- interruptions ----

        /// <summary>Auto-task switched off mid-trip: they finish what is under their hands, and nothing more.</summary>
        private static void AutoOff(Trip t)
        {
            CondOwner crew = t.Crew;
            if (t.Unload != null || t.ByHand || t.Stop != null || !crew.HasCond("IsAIManual")) return;
            t.Stop = "auto-off";
            foreach (Load l in t.Loads) foreach (Step s in StepsOf(l)) if (crew.aQueue.IndexOf(s.IA) != 0) Cancel(s, "auto-off");
        }

        /// <summary>Dead, or no longer aboard anything that is here: the trip is over, whatever it held is let go.</summary>
        private static bool Lost(Trip t)
        {
            CondOwner crew = t.Crew;
            bool here = crew.ship != null && crew.ship.LoadState >= Ship.Loaded.Edit;
            if (here && crew.bAlive) return false;
            if (here) Settle(t);
            Finish(t, crew.bAlive ? "gone" : "dead", false);
            return true;
        }

        /// <summary>A trip under way in which nothing has been picked up or put down for ten game minutes is called off. What is carried counts one failure.</summary>
        private static void Stuck(Trip t)
        {
            double now = StarSystem.fEpoch;
            if (now - t.Seen > Replans.Wait) t.Moved += now - t.Seen;      // the clock was moved on: that was not time spent trying
            t.Seen = now;
            if (!Replans.Stuck(ref t.Moved, now)) return;
            Step under = null;
            foreach (Load l in t.Loads)
                foreach (Step s in StepsOf(l))
                {
                    if (!Due(s)) continue;
                    if (under == null || t.Crew.aQueue.IndexOf(s.IA) < t.Crew.aQueue.IndexOf(under.IA)) under = s;
                }
            if (under.Load.State == State.Carried) Fault(t, under.Load, "timeout");
            List<Interaction> ours = new List<Interaction>();
            foreach (Load l in t.Loads)
                foreach (Step s in StepsOf(l))
                    if (Due(s)) { s.Cut = s.Ours = true; s.Why = "timeout"; ours.Add(s.IA); }
            t.Stop = "timeout";
            if (t.Unload != null) Finish(t, "timeout", false);
            else LetGo(t, "timeout");
            TakeOff(t.Crew, ours);
            if (t.Ended) return;
            t.Suspended = t.Resumed = now;
            if (Still(t).Count == 0) Finish(t, "timeout", false);
        }

        /// <summary>These come off someone's queue; what else is in it stays.</summary>
        private static void TakeOff(CondOwner crew, List<Interaction> those)
        {
            bool now = crew.aQueue.Count > 0 && those.Contains(crew.aQueue[0]);
            foreach (Interaction ia in those) ia.bCancel = true;        // the game clears them at the crew member's next turn
            if (now) crew.AICancelCurrent();                            // the first is under way: that turn is now
        }

        /// <summary>
        /// An interrupted trip with things still carried. Its room and jobs are kept for ten game minutes, or until the hauler is
        /// knocked out. What is carried is remembered after that, so that it is put away whenever they are next idle on auto-task.
        /// </summary>
        private static void Waiting(Trip t)
        {
            CondOwner crew = t.Crew;
            if (t.Goes >= Replans.Goes)
            {
                // Taken up time after time, and broken off each time with nothing picked up or put down: something else for a while.
                t.Goes = 0;
                t.Until = StarSystem.fEpoch + Replans.Wait;
                if (!t.Dormant) LetGo(t, "broken-off");
            }
            if (!t.ByHand && !t.Said && crew.HasCond("IsAIManual"))
            {
                t.Said = true;
                int n = Still(t).Count;
                crew.LogMessage(Name(crew) + " still carries " + (n == 1 ? "1 thing" : n + " things") + " from a haul.", "Neutral", crew.strID);
            }
            if (t.Dormant) return;
            if (crew.HasCond("Unconscious")) LetGo(t, "knocked-out");
            else if (Replans.Stuck(ref t.Moved, StarSystem.fEpoch)) LetGo(t, "timeout");
        }

        /// <summary>A new trip is theirs. What they still carry from one that was broken off is not forgotten: that is theirs again when this one is over.</summary>
        private static void Start(Trip t)
        {
            t.Before = Aside(t.Crew);
            Trips[t.CrewId] = t;
        }

        private static Trip Aside(CondOwner crew)
        {
            Trip old;
            while (Trips.TryGetValue(crew.strID, out old))
            {
                Settle(old);
                if (!old.Reserve || old.Unload != null || Still(old).Count == 0)
                {
                    Finish(old, old.Stop ?? (Pending(old) ? "superseded" : null), false);
                    continue;
                }
                foreach (Load l in old.Loads)
                    foreach (Step s in StepsOf(l))
                    {
                        if (!Due(s)) continue;
                        if (!s.IA.bCancel) Cancel(s, "order");
                        s.Cut = s.Ours = true;
                    }
                if (old.Stop == null) old.Stop = "superseded";
                if (!old.Dormant) LetGo(old, old.Stop);
                if (old.Suspended <= 0) old.Suspended = StarSystem.fEpoch;
                return old;
            }
            return null;
        }

        /// <summary>The trip is no longer theirs. The one set aside for it is again.</summary>
        private static void Leave(Trip t)
        {
            Trip mine;
            if (t.CrewId == null || !Trips.TryGetValue(t.CrewId, out mine) || mine != t) return;
            if (t.Before == null) { Trips.Remove(t.CrewId); return; }
            Trips[t.CrewId] = t.Before;
            Note(t.Before);
            dirty = true;
        }

        private static void LetGo(Trip t, string why)
        {
            t.Dormant = true;
            Book.Release(t.Id);
            WorkManager work = CrewSim.objInstance != null ? CrewSim.objInstance.workManager : null;
            foreach (Load l in t.Loads)
            {
                if (l.State == State.Waiting) { l.State = State.Skipped; l.Why = why; }
                else if (l.State != State.Carried) continue;
                else Rejob(work, t, l);
                if (work != null && l.Job != null) GiveBack(work, t.Crew, l.Job);
            }
            HaulLog.LetGo(t, why, Still(t).Count);
            Note(t);
        }

        /// <summary>
        /// A load of which only part is still carried, its job naming a piece that has been put away already: the job goes to
        /// one that has not. Left as it is, somebody would be sent to haul what is home, and nobody for the rest.
        /// </summary>
        private static void Rejob(WorkManager work, Trip t, Load l)
        {
            if (!t.Reserve || work == null || l.Job == null || l.Job.strInteraction != "ACTHaulItem") return;
            CondOwner named = Unit(l.Job.strTargetCOID);
            if (named != null && Root(named) == t.Crew) return;
            foreach (string id in l.Units)
            {
                CondOwner u = Unit(id);
                if (u == null || Root(u) != t.Crew) continue;
                Rejob(work, l, u);
                return;
            }
        }

        private static void Rejob(WorkManager work, Load l, CondOwner piece)
        {
            work.UnclaimTask(l.Job);
            work.RemoveTask(l.Job);
            Task2 old = l.Job;
            l.Job = Job(piece.strID);
            l.Job.aOwnerIDs = old.aOwnerIDs;
            l.Job.strStatus = old.strStatus;
            work.AddTask(l.Job);
        }

        /// <summary>The hauler is idle: what they still carry goes on to a place found afresh from where they stand.</summary>
        private static void Resume(Trip t)
        {
            double now = StarSystem.fEpoch, waited = now - t.Suspended;
            bool stuck = t.Stop == "timeout";
            t.Suspended = 0;
            t.Stop = null;
            t.Dormant = t.Again = false;
            t.Moved = t.Seen = t.Resumed = now;
            t.Goes++;
            Book.Release(t.Id);
            foreach (Load l in Still(t))
            {
                l.Fresh = true;
                l.Walk = l.Drop = null;
                if (!stuck) { l.Set = l.Here = false; l.Downs = 0; }
            }
            HaulLog.Resume(t, waited);
            Mend(t);
            if (Pending(t)) Tally(t);
            else Finish(t, null, false);
        }

        // ---- restocking ----

        /// <summary>
        /// The hauler has gone to a loose thing that belongs in a kept-stocked container, or to rubbish for a furnace, and is about to pick it up. The rest
        /// of the trip is planned here: more waiting restocking jobs nearby, as many as they can carry, and the racks they go in.
        /// The pick-up itself becomes the trip's first step.
        /// </summary>
        private static void Fetch(Interaction ia)
        {
            CondOwner crew = ia.objUs, item = ia.objThem;
            if (crew == null || item == null || crew.ship == null || string.IsNullOrEmpty(crew.strID) || CrewSim.objInstance == null || Jobs.Legacy(crew, item)) return;
            WorkManager work = CrewSim.objInstance.workManager;
            Task2 task = work.GetTask(item.strID, ia.strName);
            if (task == null) return;
            Taken(task);            // after a load they may be on the way still while the job, made again, was given to somebody else
            if (item.coStackHead != null) item = item.coStackHead;

            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            Trip trip = New(crew, Purpose.Restock);
            trip.Trash = ia.strName == Actions.Trash;
            Start(trip);
            Loadout start = Live.Of(crew, null);
            Thing first = Live.Item(item);
            Places places = Places.ForRacks(crew);
            places.Items = new[] { item.strID };
            string none;
            Dest d0 = places.Find(item, 0, out none);
            Choice choice;
            Dictionary<Thing, Task2> jobs = new Dictionary<Thing, Task2>();
            Dictionary<int, Dest> dests = new Dictionary<int, Dest>();
            float reach = 0f, carry = -1f;
            List<Thing> near = new List<Thing>();
            if (d0 != null && !trip.ByHand && Plugin.Load.Value > 1 && !OnSomeone(item))
                foreach (Task2 t in Jobs.Around(crew, item, ia.strName, d0.Box, out reach, out carry))
                {
                    CondOwner co = DataHandler.mapCOs[t.strTargetCOID];
                    if (co.coStackHead != null) co = co.coStackHead;
                    if (co == item || Resting(crew, co) || !Jobs.Wants(co)) continue;
                    Thing x = Live.Item(co);
                    if (jobs.ContainsKey(x)) continue;
                    jobs[x] = t;
                    near.Add(x);
                }
            choice = Planning.Choose(start, first, near, Math.Min(Plugin.Load.Value, Planning.Ceiling), stacks => places.For(stacks, d0, ref dests), start.UseBags ? Kilos(crew) : double.MaxValue);
            Fill(trip, choice, task, jobs, dests, d0);
            foreach (Load l in trip.Loads) Book.Release("", l.Job.strTargetCOID);       // the piece the job names may not be the top one
            foreach (Load l in trip.Loads)
            {
                if (l.Index == 0) { l.Pick = Add(trip, l, Kind.Pick, ia); continue; }
                Interaction fetch = DataHandler.GetInteraction(ia.strName);
                work.ClaimBatchTask(l.Job, fetch, l.Item);
                l.Pick = Add(trip, l, Kind.Pick, fetch);
                Queue(crew, l.Item, l.Pick);
            }
            if (d0 != null) Nearest(trip, trip.Loads[trip.Loads.Count - 1].Item.tf.position);
            clock.Stop();
            HaulLog.Plan(trip, choice, reach, carry, clock.Elapsed.TotalMilliseconds);
        }

        // ---- saves ----

        private const string NoteKey = "QmTrip";

        /// <summary>What the trip still has on its way, noted on the hauler and saved with them.</summary>
        private static void Note(Trip t)
        {
            CondOwner crew = t.Crew;
            if (t.For == Purpose.Mined || crew == null || crew.mapGUIPropMaps == null) return;      // mined ore has a note of its own
            TripNote n = new TripNote { ByHand = t.ByHand, Active = Pending(t) };
            for (Trip b = t; b != null; b = b.Before)
                foreach (Load l in b.Loads)
                    if ((l.State == State.Waiting || l.State == State.Carried) && l.Units != null) n.Items.Add(new TripNote.Item { Restock = b.For == Purpose.Restock, Units = l.Units });
            if (n.Items.Count == 0) crew.mapGUIPropMaps.Remove(NoteKey);
            else crew.mapGUIPropMaps[NoteKey] = n.Write();
        }

        private static void Forget(CondOwner crew)
        {
            if (crew != null && crew.mapGUIPropMaps != null) crew.mapGUIPropMaps.Remove(NoteKey);
        }

        /// <summary>
        /// A save has been loaded, or a new game begun (CrewSim.OnGameFinishedLoading): crew, ships and jobs are all there, and
        /// nobody has acted yet. Trips the save was made in the middle of are taken up from their notes.
        /// </summary>
        internal static void Loaded()
        {
            Trips.Clear();
            Steps.Clear();
            Rest.Clear();
            Downs.Clear();
            GaveBack.Clear();
            Book.Clear();
            Steer = null;
            if (CrewSim.coPlayer == null || CrewSim.coPlayer.Company == null) return;
            foreach (CondOwner crew in CrewSim.coPlayer.Company.GetCrewMembers())
            {
                Dictionary<string, string> map;
                if (crew == null || crew.mapGUIPropMaps == null || !crew.mapGUIPropMaps.TryGetValue(NoteKey, out map)) continue;
                Forget(crew);
                if (!Reserving) continue;
                try { TakeUp(crew, TripNote.Read(map)); }
                catch (Exception e) { Plugin.Once("Taking up a saved haul trip failed", e); }
            }
        }

        /// <summary>What they carry of it is a trip waiting to be picked up again; what they had not got to is a plain haul job.</summary>
        private static void TakeUp(CondOwner crew, TripNote note)
        {
            if (crew.ship == null || !crew.bAlive) return;
            WorkManager work = CrewSim.objInstance.workManager;
            if (note.Active) TakeOff(crew, note);
            Trip haul = New(crew, Purpose.Haul), stock = New(crew, Purpose.Restock);
            foreach (TripNote.Item i in note.Items)
            {
                CondOwner any = null;
                foreach (string id in i.Units)
                {
                    CondOwner u = Unit(id);
                    if (u == null) continue;
                    if (any == null || Root(u) == crew) any = u;
                }
                if (any == null)
                {
                    // Not there yet, if anywhere: a job by its id waits for it, as the game's own saved jobs do. One for a thing
                    // no save knows is refused.
                    if (!i.Restock) work.AddTask(Job(i.Units[i.Units.Count - 1]));
                    continue;
                }
                CondOwner head = any.coStackHead ?? any;
                if (Root(any) != crew)
                {
                    // Lying where it was, or put down somewhere before the save: hauled like anything else. Restocking finds its own.
                    if (i.Restock || head.objCOParent != null || FinishedHauls.Home(crew, head) || Tasked(work, head)) continue;
                    work.AddTask(Job(head.strID));
                    continue;
                }
                Trip t = i.Restock ? stock : haul;
                Load l = new Load { Index = t.Loads.Count, Item = head, ItemId = any.strID, Name = Name(head), Units = i.Units, State = State.Carried };
                l.Count = Math.Max(1, OnThem(l, crew));
                if (!i.Restock)
                {
                    foreach (string id in i.Units) if (l.Job == null) l.Job = work.GetTask(id, "ACTHaulItem");
                    if (l.Job == null)
                    {
                        l.Job = Job(any.strID);
                        work.AddTask(l.Job);
                    }
                    l.Job.strStatus = "Carried by " + crew.strNameFriendly;
                }
                t.Loads.Add(l);
            }
            foreach (Trip t in new[] { stock, haul })
            {
                if (t.Loads.Count == 0) continue;
                t.ByHand = note.ByHand;
                t.Again = note.ByHand && note.Active;
                t.Stop = "load";
                t.Suspended = StarSystem.fEpoch;
                t.Dormant = true;
                Start(t);
                HaulLog.Suspend(t, t.Stop, t.Loads.Count);
                Note(t);
            }
        }

        /// <summary>
        /// The game saves the queue, so the trip's steps are in it, but no longer know their spots: they are taken off. What
        /// else is queued stays.
        /// </summary>
        private static void TakeOff(CondOwner crew, TripNote note)
        {
            HashSet<string> units = new HashSet<string>();
            foreach (TripNote.Item i in note.Items) units.UnionWith(i.Units);
            List<Interaction> ours = new List<Interaction>();
            for (int i = 0; i < crew.aQueue.Count; i++)
            {
                Interaction ia = crew.aQueue[i];
                if (ia.strName != Actions.StoreJob && (ia.objThem == null || !units.Contains(ia.objThem.strID)
                    || Array.IndexOf(new[] { "PickupItemStack", Actions.Fetch, Actions.Trash, "DropItemStack", "DropItem" }, ia.strName) < 0)) continue;
                if (i > 0 && ia.strName.StartsWith("Drop", StringComparison.Ordinal) && crew.aQueue[i - 1].strName == "Walk") ours.Add(crew.aQueue[i - 1]);
                ours.Add(ia);
            }
            TakeOff(crew, ours);
        }

        internal static bool Tasked(WorkManager work, CondOwner head)
        {
            foreach (CondOwner u in head.StackAsList) if (u != null && work.COIDHasTasks(u.strID)) return true;
            return false;
        }

        /// <summary>A haul job like the game's own haul tool makes.</summary>
        private static Task2 Job(string id)
        {
            return new Task2 { strDuty = "Haul", strInteraction = "ACTHaulItem", strTargetCOID = id, strName = "HaulJob" + id };
        }

        // ---- what the player tells them ----

        /// <summary>The Haul tool is being painted.</summary>
        internal static bool Painting;

        /// <summary>The player wants this hauled now: however long its stack was to be left alone, that is over.</summary>
        internal static void Told(string id)
        {
            CondOwner item = Unit(id);
            if (item == null) return;
            item = item.coStackHead ?? item;
            WorkManager work = CrewSim.objInstance.workManager;
            bool down = SetDown(item);
            foreach (CondOwner u in item.StackAsList)
            {
                if (u == null) continue;
                Downs.Done(u.strID);
                foreach (string k in new List<string>(Rest.Keys)) if (k.EndsWith("|" + u.strID, StringComparison.Ordinal)) Rest.Remove(k);
                Task2 job = down ? work.GetTask(u.strID, "ACTHaulItem") : null;
                if (job == null || job.GetIA() != null) continue;
                job.strStatus = "";
                CrewSim.guiPDA.AddTask(job);
            }
        }

        /// <summary>
        /// Resume Task(s) on a thing with a haul job (WorkManager.ResumeTask, then CondOwner.AIIssueOrder). The game queues the
        /// job's own action, which only its work hand-out knows how to turn into a haul: they would walk up to the thing, and
        /// the job would be struck off with nothing moved. It is made a haul here.
        /// </summary>
        internal static void Ordered(CondOwner crew, Interaction ia)
        {
            if (ia.objThem == null || Haul == null) return;
            Task2 task = CrewSim.objInstance.workManager.GetTask(ia.objThem.strID, "ACTHaulItem");
            if (task == null || task.GetIA() != ia || !crew.aQueue.Remove(ia)) return;      // or they would not do as they were told
            Told(ia.objThem.strID);
            Taken(task);
            Haul.Invoke(crew, new object[] { task });
        }

        /// <summary>A job begins that a trip may have been on its way to do, the same crew member's included: that trip leaves it out.</summary>
        private static void Taken(Task2 job)
        {
            foreach (Trip t in Trips.Values)
                foreach (Load l in t.Loads)
                {
                    if (l.Job != job || l.State != State.Waiting) continue;
                    l.Job = null;
                    l.State = State.Skipped;
                    l.Why = "item-taken";
                    foreach (Step s in StepsOf(l)) Cancel(s, l.Why);
                    Book.Release(t.Id, l.ItemId);
                    HaulLog.Skip(t, l);
                }
        }

        private static readonly System.Reflection.MethodInfo Haul = AccessTools.Method(typeof(CondOwner), "HandleHaulTask");

        // ---- the game's own look for a spot ----

        /// <summary>
        /// The game is offering this hauler a haul job and has found a tile for it (Task2.AssignHaulZone), knowing nothing of
        /// what is on its way there. If the spot is promised to something else, the job gets the first that is not, in the
        /// same zone if it has one and by the game's own order of zones after that. False if there is none.
        /// </summary>
        internal static bool Unpromised(CondOwner crew, Task2 job, CondOwner co)
        {
            if (!Reserving || Book.Count == 0 || crew.ship == null || co.Item == null) return true;
            co = co.coStackHead ?? co;
            Ship ship = CrewSim.system.GetShipByRegID(job.strTileShip);
            if (ship == null) return true;
            List<string> own = new List<string> { co.strID };
            Trip old;
            // A broken-off trip of theirs lets go of its room as this job begins, so that is theirs to use.
            if (Trips.TryGetValue(crew.strID, out old) && old.Suspended > 0) foreach (Load l in old.Loads) own.Add(l.ItemId);
            if (Book.Shared(ship.strRegID, job.nTile, Places.Cells(ship, co.Item, Places.Spot(ship, co.Item, job.nTile)), Live.Item(co), own) == 0) return true;
            string no;
            Dest d = new Places(crew) { Items = own }.Find(co, 0, out no);
            if (d == null)
            {
                job.strStatus = Name(crew) + " could not find free space for " + Name(co) + " in a haul zone, counting what is on its way there.";
                return false;
            }
            Tile tile = d.Tile ?? d.Ship.GetTileAtWorldCoords1(d.At.x, d.At.y, true);
            job.nTile = tile.Index;
            job.strTileShip = d.Ship.strRegID;
            return true;
        }
    }

    // ---- hooks ----

    /// <summary>
    /// The game's own claim on a haul job skips spots that are promised to something already on its way. Here and not in
    /// Ship.GetHaulDestTile, which finds the tile: that is not told who is asking, and is also called only to see whether
    /// there is one.
    /// </summary>
    [HarmonyPatch(typeof(Task2), "AssignHaulZone")]
    internal static class HaulSpots
    {
        private static void Postfix(Task2 __instance, CondOwner coHauler, CondOwner coTarget, ref Interaction __result)
        {
            try { if (__result != null && !Hauls.Unpromised(coHauler, __instance, coTarget)) __result = null; }
            catch (Exception e) { Plugin.Once("Keeping a haul spot free failed", e); }
        }
    }

    /// <summary>
    /// Off shift the game does not hand out work: an idle crew member goes straight to their needs and pastimes
    /// (CondOwner.GetMove2). What they still carry from a haul is put away first.
    /// </summary>
    [HarmonyPatch(typeof(CondOwner), "GetMove2")]
    internal static class HaulResumedOffShift
    {
        private static bool Prefix(CondOwner __instance, ref IEnumerator __result)
        {
            try
            {
                if (!Hauls.Reserving || !Hauls.Busy(__instance, false)) return true;
                __result = HaulResumed.Nothing();
                return false;
            }
            catch (Exception e)
            {
                Plugin.Once("Picking up an interrupted haul trip failed", e);
                return true;
            }
        }
    }

    /// <summary>A haul ordered from a thing's menu (Resume Task(s)) is a haul.</summary>
    [HarmonyPatch(typeof(CondOwner), "AIIssueOrder")]
    internal static class HaulOrdered
    {
        private static void Postfix(CondOwner __instance, Interaction objInt)
        {
            if (objInt == null || objInt.strName != "ACTHaulItem" || !Hauls.Reserving) return;
            try { Hauls.Ordered(__instance, objInt); }
            catch (Exception e) { Plugin.Once("Carrying out an ordered haul failed", e); }
        }
    }

    [HarmonyPatch(typeof(CrewSim), "PaintOrder")]
    internal static class HaulPainting
    {
        private static void Prefix(JsonInstallable ji) { Hauls.Painting = ji != null && ji.strName == "Haul" && Hauls.Reserving; }
        private static void Finalizer() { Hauls.Painting = false; }
    }

    /// <summary>The Haul tool painted over a thing, whether or not it has a haul job already: it is not left alone any longer.</summary>
    [HarmonyPatch(typeof(WorkManager), "AddTask")]
    internal static class HaulPainted
    {
        private static void Prefix(Task2 task)
        {
            if (!Hauls.Painting || task == null) return;
            try { Hauls.Told(task.strTargetCOID); }
            catch (Exception e) { Plugin.Once("Taking up a painted haul failed", e); }
        }
    }
}
