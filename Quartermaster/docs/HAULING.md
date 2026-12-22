# Quartermaster: a proper hauling AI

A design, written 21 December 2026. Milestone 1 is built (0.5.0) and was first played on 22 December (0.5.4); 0.5.5 and 0.5.6 mend what that showed. Milestone 2 is built (0.6.0) and has not been played; section 4 says what was built where it differs from the first design. Milestone 3 is not built. Sections 2 and 3 describe the game and Quartermaster 0.4.10 as they were before it. It replaces the run of one-off haul fixes with one planner, one executor and one log.

Why, in the author's words: "He's failing at planning or stalling too often. I feel like we're playing whack-a-mole and we need to slow down and write a proper AI for this behavior." He also wants a better log, and crew who put their tools back.

How sure each statement is:

- **[code]**: read in the game's code. References are to the 1.1.0.13 decompile. The haul routines named in section 2 (`HandleHaulTask`, `AddCO`, `SlotItem`, `CanTakeItemsSimulated`, `DropCO`, `CollectBatchHaulTasks`, `UnclaimTask`, `AssignHaulZone`) are word for word the same in 1.1.0.4.
- **[data]**: read in the game's data files.
- **[log]**: seen in the author's `Player.log` and `LogOutput.log` of 21 December 2026 (one session).
- **[QM]**: read in `Quartermaster/Quartermaster.cs` on `dev` at 3c90d8a (version 0.4.10).
- **[guess]**: inferred, not yet checked. **[test]**: shown by a test outside the game. **[trace]**: seen in the author's haul trace of 22 December 2026.

Nothing here has been seen in play by anyone but the author.

## 1. Goals and rules

1. **Trips crew can really carry out.** A trip is planned against what the hauler has right now: free hands, the drag slot, the backpack and pockets, with an EVA suit on, a helmet held or clipped, a tool in one hand. The plan follows the game's own fill order, so a pick-up lands where the plan said it would.
2. **Everything picked up gets put down somewhere sensible.** That means the item's own spot in a zone that takes it, a container that takes it, or back where it came from. Nothing stays in pockets and nothing is left in a doorway.
3. **A failure leads to a new plan, not a stall.** Each step's outcome is watched. When a step fails, the rest of the trip is planned again from what is really in hand.
4. **Nothing teleports.** Every move is a crew action at the place: picked up at the item, put down at the tile, put inside at the container.
5. **Vanilla feel.** The game's own actions, animations, job list, colours and status lines are used. Its own drop code places things; Quartermaster only tells it which tile comes first. There is no new UI. The trace is a file.
6. **The auto-task rule.** With auto-task off, a crew member carries the one haul they were given and stops. Nothing is added to their trip, they are not sent back for leftovers, and their tools are left alone.
7. **No mod hard-depends on another.** Able Spacer dresses crew. Quartermaster copes with whatever they wear and never moves their kit. Tool racks are recognised by data, not by Able Spacer's names.
8. **Cheap per tick.** Planning happens once per trip. The executor runs on hook events and a one-second pulse per active trip.
9. **Keep the stock haul where it works.** Haul painting, zones, the claim search, task colours and the pick-up and drop actions all stay. Only what the game gets wrong is replaced: the batching, the capacity check, the drop placement, and what happens after a failure.
10. **Each part behind its own setting**, and the whole planner stands down when another job mod is batching work (`GiveWay`, as today).

## 2. How it works today

### 2.1 Where haul jobs come from

- **Stockpile hauls.** Painting Haul makes one `Task2` per loose item, duty Haul, action `ACTHaulItem`, named `HaulJob<id>` (`CrewSim.cs:6565-6578`) [code]. Quartermaster's Mark for Salvage makes the same kind of job once a part comes loose (`Quartermaster.cs:2959-2993`) [QM], and so does Haul Valuables, for the ore lying loose on a rock (0.5.2, `Torch/Game/Spoil.cs`) [QM]. The game makes no haul jobs on its own [code: no other creator of `ACTHaulItem` found].
- **Restocking.** Quartermaster's look-round (`Jobs.Look`, `Quartermaster.cs:709`) makes `ACTQmFetch` jobs (a copy of `PickupItemStack` on the Haul duty), named `QmJob<id>`, for loose items a kept-stocked container lists. Room is counted, including what is already on its way (`Fits`, `Spot`, `:636-660`) [QM].

### 2.2 Claiming

- Each crew member's claim runs as a coroutine (`WorkManager.ClaimNextTask`, `:817`). It goes duty priority by priority. `CollectTasks` (`:1130`) lists the jobs: those owned by this person first, then, with auto-task on, everyone's. It skips jobs checked in the last 5 s (scaled by time speed) and jobs reserved by another claim in progress [code].
- For `ACTHaulItem`, `PrepareTaskCandidate` (`:705`) calls `Task2.AssignHaulZone` (`Task2.cs:185`). That picks the first stockpile zone that takes the item, in the game's zone order: zones with categories before general ones (`JsonZone.CompareTo`). It also picks a tile with `Ship.GetHaulDestTile` [code].
- The claim then tests the action and, for hauls, asks the pathfinder for a route to the destination tile (`:964-983`). On success, `FinalizeTask` (`:1033`) tints the job yellow, moves it to the active list and sets "Claimed by X" [code].
- On failure, `FailTask` (`:1156`) tints the job red, writes "Last attempt by X" and the reasons into its status, and records the failure in the crew member's work history. The job is not tried again for 5 s [code]. A job behind an airlock may instead go to the game's suit-up (`HandleSuitRequirement`, `:1091`). Able Spacer 0.11.16 cleans up after that.

### 2.3 The trip the game builds (`CondOwner.HandleHaulTask`, `CondOwner.cs:4372-4492`)

All [code]:

1. `CollectBatchHaulTasks` (`WorkManager.cs:1480`) adds other haul jobs to the trip: same room as the first item, within 8 tiles of it in a straight line (64 squared), at most 30. Each is kept if `CanTakeItemsSimulated` says the hauler can take the lot so far. `CanZoneFitItems` must also say the first item's zone can take them all, whichever zone each will actually go to.
2. The trip is queued as `PickupItemStack` on the first item, then on each extra. Each extra job is claimed as "Claimed (batch)", yellow (`ClaimBatchTask`, `:1754`).
3. **Each job's action is rewritten from `ACTHaulItem` to `PickupItemStack`** (`:4420`, `:4430`).
4. For each zone in the trip, the items are sorted largest first, and each gets a tile from `AssignHaulZoneTile`. These tiles are chosen one after another before anything is put down, so two items can be given the same free spot. If a zone has no tile left for an item, that item gets no drop at all (`:4465-4470`), and it stays on the hauler.
5. Per zone, one `Walk` goes to the **first** item's tile only. Then every item in that zone gets a `DropItemStack` with no walk (`bNoWalk`), which retests that the item is carried (`bRetestItems`). The other items' tiles are never visited.

### 2.4 Where a picked-up thing goes (the fill order)

`PickupItemStackAllow` gives the whole stack: `Give,CT[us],false,true` [data]. That calls `CondOwner.AddCO(item, bEquip false, bOverflow true, bIgnoreLocks true)` (`CondOwner.cs:6487`; `Interaction.cs:3147-3188`). All of the following is [code]:

1. **The item's own slot list, in its own order.** For each key in the item's `mapSlotEffects`, in the order written in the data (`CondOwner.cs:2312-2327`), if the hauler has that slot and it is a hold slot, `Slots.SlotItem` tries it (`Slots.cs:107`). The slot must have room for the whole stack (`OpenSpaces`, `Slot.cs`), or the stack joins the same kind already there. Every secondary slot of the effect must be free too.
2. **The drag slot swaps.** If the key is `drag` and the drag slot holds something this cannot stack with, `SlotItem` takes the dragged thing out and **drops it on the floor where the hauler stands**, then drags the new one (`Slots.cs:142-152`). Only if the floor has no room does it fail, with "cannot swap dragged items. No room on ground." [data: `ERROR_DRAG_SWAP`].
3. Then stacking onto the hauler (a person never stacks), then the hauler's own container if any.
4. **Overflow.** For each slot in the game's slot order, each thing in it is offered the item: a held or worn backpack takes it into its grid (`Container.AddCO`, `Container.cs:199`), first onto a stack of the same kind inside, then into a free patch. Nested bags are tried after that.
5. **Whatever is left is put back where it was**, and "No room in inventory." goes to the action log only (`Interaction.cs:3184-3188`; string `ERROR_NO_ROOM_INV`).

The haul action counts as done either way. Its `ApplyEffects` calls `CompleteTask` (`Interaction.cs:2885-2889`), and because the job now says `PickupItemStack`, the job is removed (`WorkManager.cs:242`), even when the item went straight back to the floor [code]. The item then has no haul job until someone paints it again.

Items in a carried container get `IsCarried` (`Container.cs:262-276`); items in a slot get `IsSlotted` and `IsCarried` (`Slots.cs:240-250`) [code].

**Ores, as data** [data]: every `ItmMineral*` and Regolith lists `heldL`, `heldR`, `drag`, in that order, stacks of 6, 10-20 kg. Cargo webs (`ItmCargoWeb01Loose`) list `heldL`, `heldR` only, stacks of 5, 2.5 kg, solid, so they also fit a backpack. A backpack takes solid things that are not cumbersome, oversized, long, crates, toolboxes or backpacks (`TIsFitContainerBackpack`).

**Dress, as data** [data]: the Bingham-12 EVA suit's body effect (`BodyEVA01A`) also takes the `back` slot, so a backpack cannot be worn with it and rides in a hand. The CDA Bastião do Céu EVA suit (`BodyEVA11`) takes `heldL` itself (it carries a suitcase).

So, for Bryan Owen in a Bingham-12 with the backpack in his left hand [code + data; his exact load is a guess]:

- The first ore goes to his free right hand, not the drag slot.
- More of the same ore stacks in that hand, up to 6.
- The first ore of another kind goes to the drag slot.
- **A third kind swaps**: the ore being dragged is dropped where he stands, and the new one is dragged.
- A cargo web finds no free hand and goes into the backpack if there is room, or back on the floor with "No room in inventory." if there is not.

Since 0.5.5 (`Hauling/UseBags`) this order is what happens to a thing only when no bag takes it: see 4.3.1.

### 2.5 The capacity check (`CondOwner.CanTakeItemsSimulated`, `CondOwner.cs:10135`)

Used by the game's batching, by Quartermaster's fuller trips, by restocking and by Who Can Carry [code, QM]. It differs from the real fill order in three ways [code]:

- It tries the hauler's hold slots in the order of a sort that treats all hold slots as equal (`Slots.GetSlotsHeldFirst`, `:627`, with ties in `SortSlotHeldFirst`). That order is not the item's own order: it may count the drag slot for the ore and leave the right hand "free" for a web. Which order it really gives for a person's ~60 slots is not known [guess; a test can tell].
- It never models the drag swap. A third draggable "fits" in the backpack's free squares, while the real pick-up swaps it into the drag slot.
- For containers it counts free squares, not a real free patch. Quartermaster already found this for racks (`Jobs.Spot`, `Quartermaster.cs:646-660`) [QM].

### 2.6 Destinations (`Ship.cs:6004-6140`)

All [code]:

- `GetHaulDestTile` takes the first thing in the zone the item can stack onto, if any. It does not check whether the stack has room for the whole stack being carried, or for other items on the same trip. Otherwise it takes a free fit (`TileUtils.TryFitItem`), otherwise a container standing in the zone that has room (`GetHaulDestContainers`, which Quartermaster's `NoOverflow` trims, `Quartermaster.cs:2298`).
- Nothing is reserved. Two haulers, or two items on one trip, can be given the same spot.

### 2.7 Putting down (`DropItemStack`, `CondOwner.DropCO`, `CondOwner.cs:6699`)

All [code]:

- `DropItemStackAllow` removes the whole stack the item belongs to: `RemoveUs,CT[us],false,false,true` [data]. Plain `DropItemAllow` removes only that one item.
- `DropCO` chooses the spot itself. It takes tiles within 2 of where the hauler stands, shuffled. If his tile is in a zone, only that zone's tiles count. Only tiles in his line of sight count. Stacks of the same kind nearby are tried first, then free tiles. It accepts a `sortingProvider` to order the tiles, but the drop action passes none.
- If nothing fits, `ApplyEffects` widens to 4, 6 and 8 tiles **ignoring zones**. That logs "Could not find space for item X expanding drop zone". If still nothing fits, it puts the item on the ship where it is, logging "Could not find space for item X from Interaction DropItemStackAllow" (`Interaction.cs:2970-3017`).

### 2.8 What each failure does today

All [code] unless marked:

| What goes wrong | What the game does |
|---|---|
| Pick-up finds no room | Item put back where it lay; "No room in inventory." in the action log; **job removed** (2.4) |
| Pick-up of a draggable while both hands are full and something else is dragged | The dragged thing is dropped where the hauler stands; its job is already gone; its drop later fails |
| Item has no zone tile left at the end | No drop queued for it: it stays in his inventory |
| Drop of an item that is not carried (never picked up, swapped out, or already put down with its stack) | Retest fails: "Unable to Drop Item Stack ... Lacking: (IsCarried IsSlotted)" in `Player.log`, "Unable to comply" in the action log (`CondOwner.cs:3592-3612`); the step is cleared |
| No room near the drop point | Widened outside the zone, up to 8 tiles, then put down regardless (2.7) |
| Trip interrupted (an order, an emergency, sleep) | Queued steps cleared; `ClearInteraction` unclaims their jobs (`CondOwner.cs:8128`). **An unclaimed haul job goes back on the list as a plain `PickupItemStack`** (`WorkManager.cs:310-325` keeps the rewritten action). The next hauler picks the item up and keeps it, because no drop follows |
| Save mid-trip | Only unclaimed jobs are saved (`WorkManager.cs:1958`); a carried item's job is gone [code]; what the queue keeps after a load is not checked [guess] |

That is why "his inventory fills with haulage". There are four routes, all [code], and none can be told apart in today's logs: unclaimed jobs coming back as plain pick-ups; items given no drop; a split stack whose other part (in the backpack) has no drop of its own; and Quartermaster's `Sweep` (`Quartermaster.cs:893`), which cleans up only restocking trips.

### 2.9 Colours, status and refusals

Yellow when claimed (alone or batch), red with "Last attempt by X" and the reasons when a claim fails, white again as the tint fades (`Task2.UpdateTint`). Refusals go to the action log (`LogMessage`), and the verbose ones also to `Player.log` without the crew member's name [code].

### 2.10 What Quartermaster changes today [QM]

| Part | Where | What it does |
|---|---|---|
| `FullLoads` | postfix `WorkManager.CollectBatchHaulTasks`, `:1888-1999` | Adds the nearest other haul jobs by walking distance within a reach that scales with the carry (`GatherShare`, `GatherLeast`, `GatherMost`). Checks each with `CanTakeItemsSimulated` and `CanZoneFitItems`. Treats anything with a `drag` entry as dragged, at most one per trip (`:1967-1969`). Logs "Haul trip for X ... widened by N" |
| `NearestFirst` | postfix `WorkManager.CollectTasks`, `:2007-2047` | Each duty's jobs in walking order; owned jobs first; unreachable last |
| `WhoCanCarry` | postfix `WorkManager.PrepareTaskCandidate`, `:2240-2257` | Restocking jobs only: skip a crew member with no room (by `CanTakeItemsSimulated`) or with no rack left |
| `NoOverflow` | postfix `Ship.GetHaulDestContainers`, `:2298-2314` | Kept-stocked containers are not haul overflow |
| `Jobs` | `:575-1132` | Restocking: jobs (`Look`), the trip planned at the first item (`Fetched`, `More`: claims nearby restocking jobs with `ClaimBatchTask`, checks with `CanTakeItemsSimulated`), Put Away at the rack (`Stored`, `Put`), leftovers put down where they stand (`Sweep`, an instant `DropCO`) |
| `ActionDone` | postfix `Interaction.ApplyEffects`, `:2209-2233` | Runs the mod's actions when they complete |
| `Strip.Settle` | `:2959-2993` | Haul jobs for salvaged parts once loose |
| `GivingWay` | `:53-95` | Stands `NearestFirst` and `FullLoads` down when another job mod batches work |

### 2.11 Ore handed over by mining

- Drilling a deposit (`ACTMine...DepositReward*`, `aLootItms` `addus,CTACTMineDeposit*`) makes the ore and gives it to the miner with the pick-up's `AddCO` arguments (`Interaction.cs:3065-3100`), piece by piece, by the fill order of 2.4, the drag swap included (with `UseBags`, 0.5.5, into the pack first). What does not fit is dropped there (`OverflowAddCO`). Rock that is not a deposit breaks onto the ground [code, data]. Nothing in the game puts the ore down again [code].
- Since 0.5.4 (`Mining/UnloadOre`, `Torch/Unloading.cs`, `Torch/Game/Mined.cs`) the miner's trip is the drop half of a planned trip, with no jobs: `Hauls.Unload` [QM].

## 3. Failure catalogue

From the two logs of 21 December 2026 (one session; Bryan Owen was the only hauler named) [log]:

| # | Line | Count | Cause | Removed by |
|---|---|---|---|---|
| 1 | `Unable to Drop Item Stack; Target: X. ... Lacking: (IsCarried IsSlotted )` (Player.log) | **35**: Cargo Web 18; ores 12 (Silicates 4, Carbon/Carbides 3, Hydrates 2, Void Opal 2, Regolith 1); Ammo 9mm 2; Trash 2; Motor 1. About 11 bursts, one per trip [guess: the log does not mark trips] | The drop is for an item not on him. Per item, one of three [code]: the pick-up found no room and it went back to the floor; a later draggable swapped it out of the drag slot; or it had joined a stack an earlier drop put down whole. The log cannot say which | M1: no pick-up planned without room, no swaps, drops aimed at what is really carried. The trace names the cause |
| 2 | `Could not find space for item X expanding drop zone` | **4**: Cargo Web 1, `ItmLitWall1x0OffLooseCustom` 1, Ore: Silicates 2 | No room within 2 tiles of where he stood, inside the zone; the game widened up to 8 tiles, outside it [code] | M1 walks to each item's own tile; M2 reserves room and never widens outside the zone |
| 3 | `Could not find space for item ItmMineral04 from Interaction DropItemStackAllow` | **2** (each follows a line 2) | Nothing within 8 tiles either; put down where it was [code] | M2 |
| 4 | `Haul trip for Bryan Owen ... widened by N item(s), M in all (one dragged)` (LogOutput) | **5** trips, adding 5, 1, 4, 1, 1 | Not a failure itself. It is the plan behind line 1: the "one dragged" ore really takes his free hand, so webs planned for that hand go to the backpack or nowhere | M1 replaces this check with the fill-order model |
| 5 | `Unable to Pick Up; Target: Battery: Halvorson Power Tools. ... Forbidden: Carried` | **1** | A plain pick-up (not the haul's stack pick-up) of a battery already carried. Probably a tool battery change, not a haul [guess] | Out of scope; the trace would show it if it were ours |
| - | Not in either log | - | "No room in inventory." and the drag-swap message go only to the action log; the swaps themselves log nothing [code] | The trace records both |

Nine of the 35 (the first burst) came before any Quartermaster widening line, so the game's own batching fails on its own too [log].

## 4. The design

### 4.1 Parts

| Part | Job |
|---|---|
| **Loadout** | A snapshot of what a crew member carries and where each new thing would go, following the game's fill order. No side effects |
| **Planner** | Builds a trip: which items, how each is carried, where each goes, the walk order |
| **Ledger** (M2; `RoomLedger` in `Torch/Ledger.cs`, as the game has a `Ledger` of its own for money) | Reservations for destination tiles, stacks and container room, shared by every hauler, by miners bringing in ore and by restocking |
| **Executor** | Queues the steps as stock actions, watches each outcome, re-aims drops, re-plans on failure, finishes interrupted trips |
| **Trace** | One JSON line per event in `BepInEx/QuartermasterHauls.jsonl`, and one plain line per trip in `LogOutput.log` |

### 4.2 A trip is a plan

```
Trip  id (4 hex), hauler, started (game time), ship, state (Planned, Picking, Carrying, Dropping, Suspended, Done)
  Load[]   item id, kind, count, job (Task2), origin tile,
           carried as (predicted: right hand / drag / backpack 2,1 / joins stack X),
           destination (zone tile + footprint | stack + count | container + cell | rack),
           state (waiting, in hand, down, skipped, returned), tries
  Steps[]  kind (pick, walk, drop, put), target, the queued Interaction, expected outcome
  Notes[]  each re-plan with its reason
```

The plan is the single source of truth for a trip. The game's queue holds the actions, and the plan knows which queued actions are its own.

### 4.3 Capacity model (Loadout)

Built from the live crew member when a trip is planned, and again before each pick-up. Reading the game's objects changes nothing.

- **Hold slots**: name, stacks allowed, entries, what is in each (kind, count, stack limit, slot-locked), and whether a worn item takes the slot as a secondary (the EVA suit's `back`).
- **Containers the game would reach**: walking `GetSlots(bDeep: false)` in the order the game returns for this crew member, and inside each thing in each slot, recursively. For each: the filter (the game's own `CondTrigger` run on the item), the grid size, the cells in use (from each content's position and size), and the stacks inside.

**Simulating a pick-up** follows `AddCO` step by step (2.4):

1. Go through the item's slot keys in order: redirect to the primary key, check secondary slots, check room for the whole stack or a same-kind stack.
2. Reaching `drag` while the drag slot holds something else returns **Swap**. A plan never accepts a swap.
3. Then the hauler's own container, then overflow into containers in the game's slot order: stacks inside first (taking part of a stack if that is all there is room for), then a real free patch, then nested containers.
4. The result is a list of places and counts. A stack can split between, say, a hand and the backpack. **No room** means the game would put it back.

A trip is simulated as a sequence: each pick-up is applied to a copy of the loadout before the next is tried, so order matters, as it does in play.

Two more rules:

- **Merging with the hauler's own things.** If an item would join a stack of something the hauler owned before the trip (their own ammo, say), the plan says so. A whole-stack drop would take their own things down with it (2.7).
- **The model is checked in play.** After every real pick-up, the executor compares where the item went with the prediction. A difference is a `model` event in the trace, with both, and the rest of the trip is planned again from what is really carried.

### 4.3.1 Bags first (0.5.5, `UseBags`)

The first play of the planner (22 Dec 2026, `QuartermasterHauls.jsonl`) had 19 trips of one thing each. The model was right: with a drill in one hand and the backpack in the other, the game drags the first ore and would swap for the second [code, trace]. So a pick-up no longer follows the game's order when a bag will do:

1. **The bags** are what is on the back or in a hand, unlocked, with the game's own `IsBackpack`, `IsCrate` or `IsToolBox`, in that order. Suit compartments, tools, guns and the drag slot are not (a dragged truck is reached by the game's own overflow).
2. A bag is used if the **whole** stack goes into its own squares by `Container.AddCO`'s rules: its filter, the first stack inside that takes any, then the first free patch of the thing's shape. Not if it would join a stack of the hauler's own (ore being mined may).
3. Otherwise the game's order (4.3), with its swap still refused.
4. **At the pick-up** the same rule is run on the live hauler, and a prefix on `CondOwner.AddCO`, live only inside that action, calls the bag's `Container.AddCO` [code; untested in play]. A refusal puts the thing back where it lay. In 0.5.5 this never happened: a hook of ours ended the hand-over when the pick-up's own `ApplyEffects` did, before the reply that hands the thing over [trace, test]. Since 0.5.6 `Tests/HookTests.cs` runs the real hooks on the real routines.
   A miss ends bags for the trip, and during a planned pick-up the drag slot cannot swap (`DragKept`) [test].
5. **Weight.** `StatEncumbrance` is mass by the ship's gravity; from the "Struggling" threshold a person moves at half speed, and not far beyond it not at all [code, data]. Things after the first stop short of it.
6. The trip's cap (`Load`) counts carried stacks; the game's ceiling of 30 pick-ups stays.

### 4.4 Choosing what goes on a trip

When the game hands a hauler a haul job (`HandleHaulTask`, after its own claim and route check):

1. **The first item.** If the model says it cannot be carried, or only by swapping, the trip is refused. The job goes back on the list as a haul, red, with the reason in its status ("No free hand or room for Cargo Web (Loose): right hand holds Ore: Silicates, backpack full"). The item rests for this hauler for 60 s, as restocking does today (`Jobs.Rest`).
2. **Candidates.** Waiting haul jobs (and restocking jobs, from M2) not reserved by another claim. They must be loose, on our ship or a docked one, not in a trade or forbidden zone, not already lying where they belong (4.8), not resting, and within the gather reach. The reach is walked from the first item; today's `GatherShare`, `GatherLeast` and `GatherMost` rules are kept, along with `Load` and the game's 30 cap.
3. **Greedy, nearest first.** Candidates are taken in walking order from the last pick-up. Each is kept only if:
   - the sequence simulation still has no swap and no "no room";
   - it does not merge into the hauler's own stacks (the first item may: then the trip is that item alone, put down item by item);
   - it has a destination with room (4.5).
4. **Order.** Things that can only be dragged, or would be, are picked up last where the model allows, so hands fill first, as the game fills them. Drops are grouped by destination and ordered nearest first from the last pick-up. Within a zone, tiles are taken in walking order.
5. **Auto-task off**: the first item only, as the game has it (`IsAIManual`).

### 4.5 Destinations, room and reservations

For each item, in order:

1. A stack of the same kind in a zone that takes it, with room for the **whole** count, counting reservations.
2. A free footprint in that zone: the game's own fit test for the item at a tile, skipping footprints already reserved.
3. A container standing in the zone that takes it, with a real free patch or stack room (as `Jobs.Spot` does today), not kept-stocked (`NoOverflow`).
4. For restocking: the kept-stocked container, as `Jobs.Dest` does now.

The zone rules are the game's: stockpile zones, category conditions, zones with categories before general ones (`JsonZone.CompareTo`), on the hauler's ship or a docked one, never forbidden zones. A stockpile that is also a trade zone counts, as in the game (until 0.5.5 it was left out, and the author's only zone is one: every thing but the first was "dest-full"). Distances are walking distances from the flood fill Quartermaster already uses (`Salvage.Walk`).

**M1** chooses tiles per trip, so no two items on one trip share a spot. Since 0.5.5 (`Torch/Berths.cs`) a spot is for a carried stack: several of one kind share a pile or a tile up to a full stack, counted as they are planned; then the next one.

**The Ledger (M2, 0.6.0, `Torch/Ledger.cs`)** [test unless marked]:

- A reservation is a spot (the tile and every tile the thing covers there) or a container, with what is coming and how many, owned by a trip and an item. Nobody's trip: a restocking job not taken yet.
- A stack on the deck is known by its tile and kind, not its id. The game puts newcomers on top, and the stack then goes by the newcomer's id [code].
- Different kinds never share a spot. The same kind may, up to a full stack counting what is on its way.
- Room in a container is worked out by stowing what is on its way into a copy of it (the model of 4.3) and then asking whether the next thing goes in too.
- It is released when the item is put down or skipped, when the trip ends, when the hauler dies, leaves or is knocked out, or after 10 game minutes in which nothing was picked up or put down.
- Every planner reads it: hauls, miners' ore, and restocking, where it replaces `Coming` and `Meant`.
- **The game's own claim** goes through it by a postfix on `Task2.AssignHaulZone`, the one routine that knows both the hauler and the job. If the tile the game found is promised, the job gets the first spot that is not, in the same zone if it has one, then by the game's order of zones; with none, the hauler is not offered the job. The first design had a postfix on `Ship.GetHaulDestTile`. That routine is not told who is asking, and batch gathering calls it only to see whether there is a spot [code, 1.1.0.4 and 1.1.0.13], so it is left alone. Nothing about the hauler is kept between calls.
- Room is taken once, when the trip has been chosen (`Hauls.Fill`), not for the layouts tried and thrown away on the way there. If laying out a trip fails half-way, its room, its steps and its extra jobs are taken back and the game makes its own trip.
- **What it cannot stop.** `CondOwner.DropCO` tops up any stack of the same kind in reach before it looks at a tile [code]. Room promised on a stack can be used up that way by someone putting the same kind down close by. Whoever was on the way finds it full and re-plans.
- A stack goes on a trip only if one place has room for all of it. Part of a stack is not planned.

### 4.6 The executor

**Steps are stock actions.** `PickupItemStack` (or Quartermaster's `ACTQmFetch` for restocking), `Walk` to the destination tile (its "use" point, range 0, as the game's haul walk), `DropItemStack` with no walk, and Quartermaster's `ACTQmStoreJob` at a rack. The animations, bubbles and action-log lines stay the game's own.

**Jobs stay haul jobs.** The planner does not rewrite a job's action to `PickupItemStack`. Each job stays claimed (yellow) until its item is down, and the executor then removes it. If the trip lets an item go, its job returns to the list as an `ACTHaulItem`.

**Each drop is aimed at what is really carried.** When the walk before a drop ends, the executor points the drop at the stack head that now holds the planned item. If that stack also holds the hauler's own things, or more than the trip took, it drops item by item (`DropItem`, which drops one thing, not the stack) for the trip's count.

**Each drop is steered to its tile.** While a planned drop runs, a prefix on `CondOwner.DropCO` passes a `sortingProvider` that puts the reserved tile first, then the zone's other free tiles in walking order. The game's own code still places it: stacking onto a neighbour of the same kind, the fit test, line of sight. The game tries a failed drop again at ranges 4, 6 and 8 with zones ignored, and without the tile order it was given (`Interaction.cs:3000`) [code], so sorting tiles alone does not keep a drop in its zone. In M2 the spot is looked at before the thing leaves the hauler, and a drop that no longer fits is called off and re-planned (4.7). For one that goes ahead, every try is held to the zone and given the zone's tiles less those promised to others [test].

**Watching outcomes:**

| Hook | Tells the executor |
|---|---|
| postfix `Interaction.ApplyEffects` (exists as `ActionDone`) | A step finished. Where the item went: the predicted place, somewhere else (model), back on the floor (no room), or something else fell off the hauler (swap) |
| prefix `CondOwner.ClearInteraction` | A step was removed without finishing: its retest failed (with the game's reasons), it was cancelled, or the queue was cleared |
| a pulse every second per active trip | The next step is still queued and the hauler is still alive, on a ship, on auto-task |
| prefix `CondOwner.GetWork` (M1), prefix `CondOwner.GetMove2` (M2) | A hauler with a suspended trip is idle again: on shift the game is about to hand out work; off shift it goes straight to needs and pastimes and never asks for work [code] |

Which of `PickupItemStack` and its `...Allow` half finishes last, and so where the outcome check sits, is to be read in `ApplyEffects` before building [guess].

### 4.7 Re-planning (M1 did the first three rows; M2, 0.6.0, the rest)

Rules in `Torch/Replans.cs`, carried out in `Torch/Game/Reserves.cs`. All rows [test], on a paper ship; none played.

| What happened | What the executor does |
|---|---|
| Pick-up found no room (game put it back) | Its job goes back as a haul with a 60 s rest for this hauler; carry on |
| Item gone, taken by someone else, or now inside something before the pick-up | Skip it. Leave the job alone if someone else holds it, otherwise put it back as a haul |
| The item landed somewhere other than predicted | `model` event; plan the rest again from what is really carried. Later pick-ups that no longer fit are dropped from the trip |
| Something fell off the hauler (an unplanned swap) | Cannot happen in a planned pick-up since 0.5.6: the drag slot does not swap |
| Walk failed (no route, a locked door, an airlock refused) | That spot is shut for this thing. Next free spot in the same zone, then another zone or a container that takes it, each looked at for a way there first; then the last resort |
| Destination taken or full on arrival | The same |
| Drop retest fails (the item is already down) | Find it. In a zone that takes it: done. Otherwise it is down outside, and its job goes back |
| A player order, an emergency, sleep, combat | Suspend. Items stay carried and jobs stay claimed ("Carried by X"). Resume when the hauler is idle with auto-task on, on or off shift: the drops are planned afresh from where they stand. One decision for both (`Hauls.Busy`). Not while asleep; not before bed for someone sleepy in their sleep shift, whom the game sends there first; and not where there is neither a haul zone nor one of the player's ships, there or docked, as the load would end on a strange deck. At most one resume in 20 game seconds, so whatever interrupts it gets its turn |
| Auto-task switched off mid-trip | They finish the step in hand and nothing more. Items stay with them; one action-log line, once: "Bryan Owen still carries 3 things from a haul." Resume if auto-task comes back on |
| Broken off again each time it is resumed, 3 times in a row with nothing picked up or put down | **Let go** (`letgo`, `broken-off`), and no resuming for 10 game minutes. Until then the hauler gets other work as usual, further hauls included |
| A new trip begins while one is waiting with things still carried | The old one lets go and is set aside; it is the hauler's again when the new one is over. Both are in the note for a save |
| None of the player's ships is docked to where they are, and there is no haul zone there (`away`) | It waits, whether it was broken off or was under way when the ship left: nothing is set down there. They get other work and see to their needs as usual, and it does not count as a resume. Room and jobs go back after 10 game minutes, and the load is put away once they are home |
| Hauler knocked out, or no progress for 10 game minutes | **Let go** (`letgo`): room released, jobs back on the list. What is carried is remembered, and put away when the hauler is next idle on auto-task. Of what is queued, only the trip's own steps are called off |
| Hauler dies or leaves | The trip ends: room released, jobs back; items in hand stay with the body or person. Looked at every second, under way or waiting. Walking from one ship to another is not leaving: the game takes them off one and puts them on the other in one go (`Pathfinder.cs:362`) [code] |
| **Last resort** | Set it down on the nearest free deck outside every zone and leave its haul job on it ("Set it down, leave the haul job.", the author, 21 Dec). Not where the row on being away holds; anywhere else it applies, a ship docked to one of the player's included. If no deck can be walked to, where they stand, outside the zone's tiles first; if nothing within two tiles is free it stays with them |
| **Give up** | After 3 re-plans for the same item: the last resort, and a `giveup` event with every reason |

**Differences from the first design**, and why:

- *The rest after the last resort gets longer.* 5 game minutes the first time, as designed. A thing with a free spot that can never be walked to was then picked up and set down every 5 minutes for ever [test], so the rest doubles each time the same thing is set down again, up to an hour, until it is put away.
- *That rest is for the whole stack and for everyone.* It is in game time, and a stack rests if any piece in it does, whichever piece a job names: as a trip's first thing, as an extra, and for restocking. The older rests of a minute, after a pick-up that could not be made or a trip that put nothing down, are in real time and stay so: they are there to stop a loop from running many times a second, which game time at high speed would not do, and a minute too long after a time skip does no harm.
- *Letting go is not the end.* The design ended the trip after 10 game minutes. The room and the jobs do go back then, but a hauler who was busy for longer still puts away what they carry.
- *Mined ore is never set down outside.* With no place for it the miner keeps it, as in 0.5.4.
- *Something in a container that stands in a zone is home*, if the zone takes it. Otherwise it would be hauled out and back in.

**What the player sees on a thing set down.** Its job stays on the list and says "No room in a haul zone, waiting. Set down here by Bryan Owen." ("No way to a haul zone" or "Did not get to a haul zone" when that was the reason.) While it rests, nobody is weighed up for it (a prefix on `WorkManager.PrepareTaskCandidate`), or the game would write "... could not find a zone with matching category or free space ..." over that [test]. When the rest is over and there is still no room, the game's line is what it says. A restocking thing set down has no job until the next look round, so no line.

**What ends its rest early** [test]:

- *Painting Haul over it*, whether or not it still has its job. The game makes no second job for a thing that has one, so before this nothing happened.
- *Resume Task(s)* from its menu, which is the only order the game has for a haul job. If a zone has room, that crew member hauls it at once, before the rest of any trip they are on. If none has, they stay where they are and the job gets the game's line. In the game itself this order moves nothing: the bare `ACTHaulItem` is queued, they walk to the thing, and the job is struck off (`Interaction.ApplyEffects`, `CompleteTask`) [code]. With `Reserve` on it is turned into a haul (postfix on `CondOwner.AIIssueOrder`).

**What bounds each way round** [test, and 400 random ships of three crew with orders, painting, walks that are always called off, knock-outs, auto-task off and on, blocked ways, zones removed and saves]: re-plans, 3 for each thing and then 2 goes at setting it down; the last resort, by its rest; resuming, by the 20 seconds, and by the 3 times and then 10 game minutes; a trip that puts nothing down, by the minute's rest of 0.5.6; restocking, by a minute without a new job for what could not be stored.

**A job is for a stack** (0.5.6). A haul job names one piece; the game picks up the whole stack it is in, and marks only the top piece of a stack in a hand as carried. So everything is asked of the stack: what is planned, whether someone has it (`Hauls.OnSomeone`), whether it is home (`FinishedHauls.Home`), and which jobs end when it is put down [trace, test]. A trip that puts nothing down rests its things for a minute.

**In its rack, a thing's haul job goes.** Something with a restocking job can be painted with Haul as well. The game lets things in containers be hauled, so once racked it would be taken out again, in 0.5.6 too. Its haul jobs are now dropped when it is racked [test].

**Never re-hauling its own drops.** An item the executor put down at its destination is remembered (item, tile, time). A haul job on an item still lying there, in a zone that takes it, is finished at once, without a walk. Items put down outside any zone get their haul job back and the rest above. A put-down of part of a stack moves the job to a piece that is not home yet [test].

### 4.8 With the game's work manager

- **Claims**: the game's own (`ClaimNextTask`, the duty priorities, owned jobs first, reservations while a claim runs, the route check to the first destination). Quartermaster takes over at `HandleHaulTask` (a prefix by name; the same routine is in 1.1.0.4). Extra jobs are claimed with `ClaimBatchTask`, as the game does.
- **Colours and status**: yellow while claimed, red with "Last attempt by X" and a plain reason on a refusal, as the game writes them. Status lines are PDA software, changed sparingly: "Claimed by X", "Carried by X", "Last attempt by X: no room for ...".
- **Stock fault, fixed in M1 with its own setting (`KeepHaulJobs`)**: a haul job unclaimed after the game rewrote it gets its `ACTHaulItem` back (postfix `WorkManager.UnclaimTask`, and on load for saved jobs named `HaulJob...` that say `PickupItemStack`). This helps with the planner off too.
- **Who can carry**: `WhoCanCarry` covers `ACTHaulItem` as well as restocking, using the model, so nobody is handed a haul they cannot lift.
- **Player orders**: a haul the player gives by hand is planned like any other, with the first item only if auto-task is off. A player order mid-trip suspends it (4.7). It is never queued behind a trip's steps: the game clears the queue first (`CondOwner.AIIssueOrder`, `AICancelAll`) [code]. A thing somebody else was on the way to is left out of their trip.
- **Other crew**: the Ledger stops two haulers aiming at one spot. Nothing is taken from another person's hands or queue.

### 4.9 With Able Spacer and dress

Quartermaster reads the loadout; it never changes it.

- An EVA suit that takes the back means the backpack rides in one hand, so a Bingham-12 hauler has one free hand, the drag slot, and the backpack's space. The CDA suit takes the left hand.
- Able Spacer puts the helmet on for vacuum and takes it off in good air. A removed helmet goes to the suit's clip or into a container they carry, such as the backpack (`AbleSpacer.cs` `LowerHelmet`, `ClipHelmet`, about lines 5095 and 6102) [code]. That can take backpack room the plan counted on. This is why the loadout is rebuilt before every pick-up. A pick-up that no longer fits is skipped, and its job goes back.
- The game's suit-up for a job behind an airlock (`HandleSuitRequirement`, with Able Spacer's 0.11.16 clean-up) happens in the claim, before `HandleHaulTask`. The planner sees the suited hauler.
- A note for Able Spacer, not for this mod: with a Bingham-12 on, the backpack costs a hand. Whether to clip it or leave it in the locker when suiting up is Able Spacer's call, to be pitched there.

### 4.10 With Quartermaster's own features

- **Fuller haul trips**: folded into the planner's gathering (4.4). The settings keep their names. `FullLoads` off means the game's own reach (same room, 8 tiles), still checked by the model. The "one dragged" rule goes.
- **Nearest job first**: unchanged. The first item of a trip is still the nearest job.
- **Kept-stocked racks** (M2, 0.6.0): restocking trips are on the planner. The restocking job and its pick-up action are still Quartermaster's own (`ACTQmFetch`). When the hauler reaches the first thing, the rest of the trip is planned: more waiting restocking jobs, the racks they go in, the walk to each (`ACTQmStoreJob`). Racks are Ledger destinations, counted from the moment a job is made. A full or unlisted rack on arrival means the next rack that lists the thing, then the deck with the rest of 4.7. Put Away by hand is as it was. With `Reserve` off the old steps (`Fetched`, `More`, `Stored`, `Sweep`) run, on the same Ledger. Kept from 0.1.0 to 0.4.7: crew with full pockets are passed over and a full rack hands out no jobs [test]; crew who are not selected can store, and restocking jobs survive a save (that code is unchanged [QM]).
- **Containers standing in a zone** (M2, 0.6.0) take what finds no spot on the zone's deck, by the game's own list of them (`Ship.GetHaulDestContainers`). Kept-stocked ones are left out, by the patch on that list from 0.1.0.
- **Find aboard, Contents, Salvage, Wreck containers**: unchanged. Salvaged parts' haul jobs go through the planner like any other.
- **GiveWay**: when another mod batches work, the planner stands down with `FullLoads` and `NearestFirst`, and the game's trips run, with `KeepHaulJobs` still on.

### 4.11 Tools back to their rack (M3)

Crew put tools back as ordinary haul trips, under the same planner and log.

**What a tool is**, by data, read at load: any kind matched by a trigger the game's jobs name as a tool. That is `aToolCTsUse` in the installables: `TIsToolMortorq`, `TIsToolSoldering`, `TIsToolWelding`, `TIsToolStructureCutter`, `TIsToolBuffing`, with scrap cloth left out [data]. Mining drills (`TIsToolMining`) are added. Fire extinguishers are not rack tools: one a crew member picked up goes back to where it was (the author's answer, 21 Dec; section 8).

**What a tool rack is**, by data: an installed container that carries the tool-rack condition, or whose filter takes tools and nothing else. The filter test runs once at load over every item kind. Able Spacer's `ItmAsToolRack01` (wall-mounted, Bulkhead Bin 3x footprint, since Able Spacer 0.11.21 a wall board and a shelf, both for tools only; since 0.11.22 a Rack 1x4's twelve squares, and standing like a rack: its row over the floor is impassable, and crew use it from the floor square in front of its middle, its `use` point; its middle, `tf.position`, rounds to the wall square or that impassable row, so walking distances should be measured to `GetPos("use")`) carries the condition `IsAsToolRack` on every form. Its wall board is the rack's own grid, 4x2, flat on the wall where tools hang (not drawn); under it the shelf is one 4x1 compartment (`PocketAsToolShelf02` in slot `pocket_asToolShelf`, the way an EVA suit's pockets are slotted), tools only too, whose tools are drawn on the rack's picture where they lie. A 1x2 tool fits the shelf only turned flat. Both use the container test `TIsAsFitToolRack`, so `Container.AllowedCO` and `CanFit` keep anything else out [code]. 0.11.20's three 1x1 top-shelf compartments (`PocketAsToolShelf01`, slots `pocket_asToolShelf1` to `3`) survive only hidden in old saves until Able Spacer empties them onto the shelf; their test takes nothing, so never count them as room. A returned tool goes on the board: its first free place that fits it (the game's own `Container.AddCO`), else the shelf's first free place; a tool too big for what is free on either (a 2x1 grinder with only single squares left) goes to the next rack. A tool the player put on the shelf by hand stays there (it is put away). Quartermaster does not need Able Spacer. A toolbox is not a rack (its filter takes any solid thing [data]), but a tool in a toolbox counts as put away.

**When a tool is put back** (the author's answers of 21 Dec; section 8):

1. **Only tools a crew member picked up.** Crew put back what they took out. A tool counts once nothing in their queue or their claimed job uses it and 2 game minutes have passed since it was last used, so a run of repairs does not bounce it back and forth. It goes to a tool rack with room, else to where it was picked up.
2. **A duty kit keeps its tools.** A tool in a crew member's own backpack or toolbox lives there. It is not taken out to be racked, and a tool taken from the kit for a job goes back into the kit.
3. **Fire extinguishers go back to where they were picked up**, not to the tool rack.
4. **Nothing else is tidied.** A tool nobody picked up (loose on the deck, or in a locker, bin or rack) is not fetched for its own sake; one loose on the deck is ordinary haulage if the player paints it. A tool taken out of a locker for a job ends up in the tool rack when the job is done, which is how "tools end up there". The author confirmed this reading (21 Dec).

So each tool a crew member takes needs its origin remembered (the container and place, or the tile), saved on the item.

**Never taken:**

- a tool in someone else's hands or pockets, or worn;
- a tool named by any queued action (as its target, or as an item it will use or fetch);
- a tool with any job on it, or handed to a job (`IsLotItem`);
- a tool on a docked wreck (that is salvage);
- a tool nobody picked up, wherever it is (rule 4 above), so a tool the player placed by hand stays put until a crew member next takes it for a job.

**How:**

- A "Put Tool Away" job on the Haul duty, owned by the person carrying the tool and made only while they are on auto-task, aimed at the nearest tool rack with room by walking distance (or the tool's origin), reserved in the Ledger. An owned job would otherwise reach them with auto-task off, so the job is taken away if auto-task goes off.
- The tool is already in the hauler's hand: a load item with no pick-up step. The planner treats the job as a candidate like any other, so it rides along with a haul trip passing the rack.

### 4.12 Cost

- **The Ledger** is a plain list, read once for each spot looked at. Its cost has not been measured in play; the `ms` of each `plan` line in the trace shows it.
- **Planning**, once per trip: one flood fill (2.2-2.4 ms for 4,200-4,400 tiles in the log [log]), a model run for each of at most 30 candidates (a few hundred slot and cell checks each), and a tile search over the destination zones. Each zone's free tiles are cached for a second.
- **Executing**: each hook first checks "is this one of ours?" against a dictionary keyed by interaction (the common case stays as cheap as `ActionDone` is now), plus a one-second pulse per active trip.
- **Tracing**: buffered, flushed at each trip's end and every 5 s. The file starts afresh beyond 5 MB (the old one kept as `.1`).

### 4.13 Saves

Built in 0.6.0 [test, except as marked]. The game saves only unclaimed jobs, and it saves each person's queue [code]. So a save made mid-trip came back, up to 0.5.6, as drops still queued with no trip behind them, which land wherever the hauler stands.

- **The note.** Each active haul or restocking trip keeps a note on the hauler (`mapGUIPropMaps`, key `QmTrip`, saved with them, as stock lists are on racks): the ids of the things on their way, and whether the trip was under way or waiting. It is kept up to date at every step, as a save can come at any time.
- **On load** (the game's own `CrewSim.OnGameFinishedLoading`, raised after the last of a save is read and mended and before anyone acts [code; untested in play]): the trip's own steps are taken off the saved queue, the walk before each put-down included, and anything else queued stays. What is carried becomes a waiting trip, with its jobs, and is put away when the hauler is next idle on auto-task. What was not picked up yet gets a plain haul job, unless it is home or has one. Things for restocking get their jobs from the next look round. The same event comes with a new game, and clears what an earlier one left.
- **Docked ships are there by then.** The game loads them with the save, one after another, before the event (`Ship.InitDocking`) [code]. Only the trade-zone copies of ships at a station are loaded later, and nobody walks to those. A thing that is still not there gets its haul job by its id, as the game's own saved jobs do, and the job waits for it [test].
- Destinations are not in the note; they are found afresh. The Ledger starts empty, and so do the rests of 4.7.
- **Older saves** have no note and load as before. **Without the mod** the note is a map no window of the game reads [code].

### 4.14 Settings (section `Hauling` unless noted)

| Setting | Default | Milestone | What it does |
|---|---|---|---|
| `Planner` | on | M1 | Quartermaster plans haul trips by the real fill order, with each item put down at its own spot. Off: the game's own trips |
| `UseBags` | on | M1 (0.5.5) | A bag in a hand or on the back is filled before hands and the drag slot, on haul and restocking trips and while mining |
| `KeepHaulJobs` | on | M1 | Stock fault: a haul job let go during a trip stays a haul job |
| `Trace` | `Steps` | M1 | `Off`, `Trips` (one line per trip in LogOutput.log, plan and end in the file), `Steps` (every step). `Steps` while untested; `Trips` at release |
| `Reserve` | on | M2 (0.6.0) | Reservations, checks on arrival, re-planning, finishing interrupted trips, restocking on the planner, trips kept through a save. Off: as 0.5.6 |
| `ReturnTools` (Tools) | on | M3 | Crew put tools back in a tool rack |

The existing `FullLoads`, `Load`, `GatherShare`, `GatherLeast` and `GatherMost` keep their meaning.

## 5. The trace log

`BepInEx/QuartermasterHauls.jsonl`, one JSON object per line, like `AdAsperaLog.jsonl`. Every line has `t` (game time), `clock` (local time), `trip`, `crew` and `ev`. Items are written `"Cargo Web (Loose) x5 #874434e1"`: name, count, the first 8 characters of the id.

| `ev` | Extra fields |
|---|---|
| `plan` | `ship`, `first`, `load` (each: item, `carry` predicted, `to` destination with zone and tile), `walk` (tiles to gather, tiles to carry), `left` (candidates not taken, each with its reason, and `limit`: what stood in the way, in words), `stacks` (carried in all), `ms`, `restock` on a restocking trip. In `load`, `nobag`: why a thing does not go in a bag though the hauler has one, in words (0.6.0) |
| `pick` | `item`, `want` (predicted place), `got` (actual place), `ok`, `fell` (anything that dropped off), `bag` (the bag it was put straight into), or `nobag` as in the plan |
| `walk` | `to`, `ok`, `why` |
| `drop` / `put` | `item`, `at` (tile and zone, or container), `want`, `ok`, `why` (`put`: into a container) |
| `model` | `item`, `want`, `got`, the loadout before (slots and pack cells, short) |
| `replan` | `why` (a code below), `what` (the change) |
| `suspend` / `resume` | `why`, `carried` / `mins` waited |
| `letgo` | `why`, `carried`: the trip's room and jobs go back; what is carried is remembered (0.6.0) |
| `giveup` | `item`, `why` (every reason so far) |
| `end` | `put` (put away), `back` (jobs returned), `carried` (still on the hauler: should be 0), `replans`, `mins` |

**Reason codes:** `no-room-hands`, `no-room-pack`, `would-swap` (no bag takes it), `bag-full` (a bag takes it but is full, and it would swap), `too-heavy`, `trip-full` (`Load`, or 30 pick-ups), `no-zone`, `own-stack`, `came-along` (picked up with another of its kind), `home`, `item-gone`, `item-taken`, `dest-full`, `dest-gone`, `no-route`, `airlock`, `order`, `emergency`, `sleep`, `auto-off`, `model`, `game-widened`, `retest`, `timeout`; since 0.6.0 also `leftover` (some of it stayed with the hauler), `set-down`, `knocked-out`, `dead`, `gone`, `load`, `resume`, `superseded`, `broken-off`, `away`. `airlock`, `emergency` and `sleep` are not told apart yet: the first is `no-route`, the others `order`.

**One plain line per trip in `LogOutput.log`:**

```
[Info   :Quartermaster] Haul b7e1, Bryan Owen: 7 of 8 put away (Stockpile 1, J-SLA); 1 left where it was (no room: right hand Ore: Silicates x3, pack full); nothing left on him; 2 re-plans; 4 min.
```

**`tools/haul-trace.py`** prints one trip's story in words:

```
$ python3 tools/haul-trace.py BepInEx/QuartermasterHauls.jsonl b7e1
b7e1  Bryan Owen  15:42  J-SLA
  plan   8 things, 24 tiles to gather, 61 to carry
  pick   Ore: Silicates x3      right hand          as planned
  pick   Cargo Web (Loose) x5   backpack 0,0        as planned
  pick   Ore: Carbon x2         drag                as planned
  skip   Ore: Hydrates          would swap the drag (left for the next trip)
  walk   Stockpile 1, 12,-40    ok
  drop   Ore: Silicates x3      12,-40              as planned
  drop   Cargo Web (Loose) x5   13,-40              tile taken -> 14,-40
  end    7 put away, 1 left, 0 on him, 1 re-plan, 4 min
```

**What the author greps:**

- `grep "Haul " BepInEx/LogOutput.log`: one line per trip.
- `grep -c '"ev":"giveup"' BepInEx/QuartermasterHauls.jsonl`, and the same for `replan` and `model`.
- `grep '"carried":[1-9]'`: trips that left things on someone.
- `grep '"trip":"b7e1"'`, or the script above, to follow one trip.

## 6. Tests

**Outside the game** (`tools/quartermaster-tests.sh`, a new `Quartermaster/Tests/HaulTests.cs`, against the real `Assembly-CSharp.dll` and data, as the airlock checks are):

1. **Data is read the game's way.** Condowners, slots, slot effects, triggers and items are loaded with `DataHandler.JsonToData`. The 1.1.0.4 data copy has `slots/slots.json`; check the current install has it too. Slot keys are expanded as `CondOwner.cs:2312` does (secondaries after their primary).
2. **Paper loadouts.** Bryan as found: Bingham-12 on (back taken), backpack in the left hand, right hand and drag empty. Then a bare crew member; a CDA suit; a tool in each hand; a held helmet; a full backpack; a dolly in the drag slot.
3. **Expected fills.**
   - ore to the right hand; the same ore stacks to 6; a second kind to drag; a third kind returns Swap;
   - a stack of 5 webs needs a hand with room for 5, else the backpack;
   - a sixth web joins the stack in the backpack;
   - a 2-square item refused with one square left;
   - merging with the hauler's own ammo flagged.
4. **Sequences.** The same items in two orders. "Draggables last" removes the swap.
5. **Against the game's own check**, where it can run outside Unity: `Slot.CanFit`, `Slot.OpenSpaces`, and the slot sort, built with uninitialised game objects as the orbit tests do. Whether the sort's real order for a person's slots can be reproduced is the first thing to find out (2.5). Anything that cannot run outside Unity is covered by the in-game self-check (`model` events).
6. **A sweep over every item kind**: its slot keys in order, which hold slots it can use, whether it fits a backpack, whether it can be dragged. This lists the kinds that hit the swap.
7. **Destinations**: zone order as `JsonZone.CompareTo` gives it; stack room counted by whole count; two items on one trip never share a footprint; reservations released on abort (M2).
8. **M2 as rules** (`Tests/LedgerTests.cs`): two haulers and one spot, stacks and containers filled by what is on its way, re-plans counted, rests, the note there and back.
9. **M2 as trips** (`Tests/ReserveTests.cs`, run by the hook checks with the real Harmony): whole trips on a paper ship of 12 by 6 tiles, one check or more for each row of 4.7, restocking, mined ore, saves and `Reserve` off, then 400 random ships. `QM_SEEDS=57-57` runs one of them and `QM_TRACE=/folder` writes its trace. Offering, resuming and painting jobs (`PrepareTaskCandidate`, `ResumeTask`, `AIIssueOrder`, `PaintOrder`) are the game's own code. What needs the engine is stood in for: `DropCO`, the pathfinder, the zone's tiles, and the fit test (`Places.Fits`), so the game's real drop, its line of sight and its load order are not covered.
10. **Tools (M3)**: the tool list from `aToolCTsUse` over the data; a container whose filter takes only tools is a rack; a toolbox is not.
11. **Compatibility**: compiles against 1.1.0.4 and 1.1.0.13. `tools/compat-check.sh` finds the hooks in the source by itself, the new ones (`Task2.AssignHaulZone`, `CondOwner.GetMove2`, `CondOwner.AIIssueOrder`) included.

**In the game** (the author):

1. Bryan's case: Bingham-12, backpack in hand, three kinds of ore and some cargo webs on the asteroid, stockpile on J-SLA. No "Unable to Drop Item Stack"; each item put down on its own tile; nothing left in the backpack; one line per trip in LogOutput.
2. A nearly full stockpile: items go to the remaining tiles or wait. Nothing lands outside the zone.
3. Two haulers on one zone: no shared tiles (M2).
4. Give the hauler an order mid-trip, then let them go idle: they finish putting the load away (M2).
5. Auto-task off: one item, no extras, nothing resumed.
6. Helmet off mid-trip (Able Spacer) with the backpack nearly full: the trace shows a skip, not a failure.
7. A restocking trip to a kept-stocked rack.
8. Save mid-trip and load (M2).
9. Tools (M3): a welder in someone's hand after a repair goes to the tool rack when they are idle; a tool taken from their own backpack or toolbox goes back into it; a fire extinguisher goes back to where it was picked up; a screwdriver nobody picked up stays where it lies.

## 7. Milestones

Each is a version of its own, behind its own setting.

**M1: trips you can carry, and a log** (`Planner`, `KeepHaulJobs`, `Trace`). The approved fix, done as the base of the design: "Quartermaster re-checks each trip the way pickups actually fill hands, and walks to each item's own drop tile".

- Loadout model with its tests.
- Planner at `HandleHaulTask`: pick-ups chosen and ordered by the model, with no swaps and no merging into the hauler's own stacks. Each item gets its own tile, never shared within a trip. A walk to each item's tile; the drop steered to it and aimed at what is really carried.
- Jobs kept as hauls until put down; the stock fault fix for unclaimed jobs.
- `WhoCanCarry` for hauls. Restocking capacity by the model.
- Outcome checks with the first three re-plan rows. Leftovers walked to their tiles at the trip's end, not dropped where the hauler stands.
- Trace file, the LogOutput line, `haul-trace.py`.
- New rows in the root README's "Fixes to bugs that are not ours":
  - unclaimed haul jobs come back as plain pick-ups;
  - the capacity check ignores the fill order and the drag swap;
  - drops ignore each item's tile;
  - a failed pick-up completes the job.
- Size: about 1,200 lines of mod code and 400 of tests.

**M2: room, reservations and re-planning** (`Reserve`). Built as 0.6.0, 22 Dec 2026; not played.

- The Ledger, with the game's own claim going through it (`Task2.AssignHaulZone`).
- Checks on arrival; no widening outside the zone.
- The full re-plan table, with suspend and resume and the last resort.
- Own drops never re-hauled.
- Restocking trips on the planner.
- Saves.
- Size: about 1,000 lines and 300 of tests.

**M3: tools back to their rack** (`Tools/ReturnTools`). Once M1 and M2 have been played and the planner is sound. Needs a tool rack to exist in play (Able Spacer's, or any tools-only container). Size: about 500 lines and 150 of tests.

**M4: anything else**, each pitched first:

- the game's own `CanTakeItemsSimulated` answered by the model for everyone, part deliveries included;
- dolly-aware trips (a dragged equipment truck as a carry container; the model already reaches it through overflow);
- two haulers splitting one big job;
- a wreck's containers emptied straight to kept-stocked racks through the planner.

## 8. Open questions for the author

1. **Which tools are put back.** Answered (21 Dec), in two parts. First: "If you've got a tool locker, I reckon tools end up there." Then: "Crew only need to put tools back they picked up. If their duty kit (backpack / toolbox) has a tool in it, it lives there." Read together in 4.11: crew rack the tools they took out, a kit's tools stay in the kit, and nothing is fetched from lockers or the deck for its own sake. The author confirmed that reading the same day.
2. **Nowhere left to put something.** It should be rare once room is reserved. Answered (21 Dec): "Set it down, leave the haul job." The hauler sets it down on the nearest free deck just outside the zone and its haul job stays on it; it is not carried back to where it was picked up.
3. **Fire extinguishers.** Answered (21 Dec): "Fire extinguishers back to where they were." One that was picked up is returned to the place it was taken from, not to the tool rack.
