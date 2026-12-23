# Stage B: notes on the coolers, radiators and cooling sleeve

Working notes for the wall coolers, hull radiators, coolant link, radiator pump and ammonia evaporator, and for the canisters' cooling sleeve (section 10) (Torchship 0.7.0, Ad Aspera 0.13.0), and for shared radiators, picking one, and the swap of stock coolers (section 12) (Torchship 0.8.0, Ad Aspera 0.14.0). They carry on from [STAGE-A.md](STAGE-A.md), which explains how our parts are made at load and the game's rules we lean on. The spec is the vault's heat page (`Concepts/Equipment/10-heat.md`).

Each statement is marked:

- **[code]**: read in the game's code (decompiled 1.1.0.13).
- **[data]**: read in the game's data (1.1.0.13).
- **[ours]**: what our code does. "Tested" means tested outside the game.
- **[assumed]**: not checked; a guess until someone does.

Nothing here was seen in a running game.

## 1. Who does what

- Ad Aspera has the physics, Torchship the parts and the link [ours].
- The way in is one public class, `AdAspera.Radiators` (`AdAspera/Torch/Game/Radiators.cs`). At load Torchship sets three hooks on it [ours]:
  - `Detached`: for a cooler, where its heat goes. It answers with the plate rating, the radiator's outer tiles and facing, its area, its temperature limit, what to say if there is nothing, something that boils, and the other coolers on the same radiator. Null for any other thing, which then works as before.
  - `Others`: the radiators on a ship that are not part of a cooler. They block views.
  - `Rows`: more lines for the info panel.
- Torchship compiles against `out/AdAspera.dll`, so `build.sh` builds Ad Aspera first. It asks BepInEx for 0.14.0 or later [ours].
- A wall cooler is a stock cooler to the game: its running form has the game's own `Heater` part, the `Cool` and `Heat` points, the stock Cooler panel and the thermostat wiring [data, ours]. Ad Aspera's patch on that part does the sums.

## 2. The parts

All made at load in `Torch/Game/CoolantParts.cs` through `Family`, all or nothing with the tanks and fittings. Figures in `Torch/CoolantModel.cs`. 50 forms [ours, tested].

| Part | Copied from | Tiles | Set in |
|---|---|---|---|
| Small, standard, large wall cooler | stock cooler `ItmCooler01` | 1x2, 2x2, 3x2 | north row in the wall, south row on the room's floor |
| Hull radiator, 3, 5 or 7 triangles, 450 or 550 K | stock N2 canister `ItmRTAN2`, gas taken out | 3x2, 4x2, 6x2 | south row in the wall, claiming the middle 1, 2 or 4 tiles; north row outside |
| Radiator pump | stock air pump `ItmAirPump02` | 1x1 | the wall |
| Ammonia evaporator | stock air pump | 1x3 | vent outside, stem in the wall, chamber on the floor |
| Ammonia canister | stock loose gas canister `ItmCanister01Loose` | 1x1 | stands on the floor |

- **A wall cooler is the stock cooler without its radiator row** (the author, 23 December 2026: "Coolers are meant to be wall mounted, in the room. Just like stock. We're just splitting the radiator from the in-compartment cooler, not changing any other logic around placement"). From 0.7.0 to 0.10.2 ours were one row deep and set flush in the wall, which was our own idea. Each tile adds, asks and forbids what the stock cooler's does [data, tested]: `TILWall` under the wall row; `TILObstruction` kept off the floor row and off the row in front of it. An ordinary wall is an obstruction, so that also keeps walls off its face. As stock, it does not ask for floor.
- **Its points** (`use`, `LOS`, both sockets, `Cool`, `Heat`) are in the same places in the world as the stock cooler's for the standard size, and by the same scheme for the others: sockets in the wall at the ends, worked from the clear floor in front, cooling the air its body stands in. Its middle is half a tile nearer the room than the stock cooler's, on a tile's edge, so the tests put it through the game's sums at all four turns, one, two and three tiles wide [the sums read in `Item.CheckFit`, `Item.RotateCW`, `CondOwner.GetPos`, `CondOwner.TLTileCoords` and `Ship.UpdateTiles` and written out again; tested].
- **The wall stays airtight.** The wall is its own thing on the tile, and our part is a fixture on it: it asks for `TILWall`, adds a fixture and takes nothing away. The stock cooler's root row and the stock air pump do the same [data; the game's room fill going by the wall tile: code].
- **Back to back.** A wall cooler's wall row and a radiator's root may share wall tiles, one of each. Nothing shares a cooler's floor row. Each marks its wall tiles as a fixture and an obstruction, as before, and also as its own (`IsTsCoolerTile`, `IsTsRootTile`). Marks on a tile are counts, so taking one part out leaves the other's [code]. Neither asks the game to keep it off fixtures any more. A postfix on `Item.CheckFit` (`CoolantParts.Fit`) does, and lets through a tile whose only fixture is one of the other kind [ours; the rule and the lists tested]. Everything else that is kept off a fixture still is. A click finds everything under the pointer, nearest first, and goes through them [code: `CrewSim.GetMouseOverCO`]; the radiator's fins are its own.
- **A radiator claims the middle of its wall row.** Asked whether it should "claim only the middle wall tiles, as stock does, and have the fins block everything outside", the author ruled on 23 December 2026: "Yes, middle tiles." It asks for `TILWall` on, and claims, all but the two end tiles: one of three, two of four, four of six. The end tiles are blank in all three lists, as in the stock cooler's row [data, tested]. From 0.7.0 to 0.10.2 it claimed them all.
- **The fins keep every other fitting off**, in either order. The stock fins mark their tiles `IsWallDeco` and refuse only walls and wall fittings, so a part that forbids nothing there but fixtures gets onto them: the plain column of a CIWS, thruster clusters, air pumps, vents, antenna bases.
  - No set of the game's marks closes that. `IsWallDeco`, `IsFixtureExt` and `IsFloorFlex` together stop all but 19 forms, the outer tiles of air pumps and scrubbers among them, whose lists forbid nothing at all [data]. And the marks have side effects: `IsFixture` and `IsObstruction` change where crew walk outside and what counts as a tile of the ship, `IsFloorFlex` which loose things drift off [code: `NavigationSnapshot`, `Tile.IsShipTileOrSub`, `TileUtils.DestroyAllEVACOs`].
  - So the fins have the stock mark and one of ours, `IsTsFinTile`, which nothing else reads. Crew paths, views, rooms, docking, loose things and the other mods' searches see just what they see on a stock cooler's fins. `CoolantParts.Fit` refuses any fitted form with a tile of its own on that mark, if the tile would be marked `IsFixture`, `IsObstruction`, `IsWallDeco` or `IsWall`. The fins' own list forbids those four, for what is there first.
  - Lights, conduits, struts, floors and their labels, laid hoses and what lies under a deck mark none of the four and may lie there, as on the stock cooler's. Loose things are not fittings and are left to the game.
  - `FinChecks` in `Tests/ScanTests.cs` puts all 635 fitted forms in the data against each width of radiator, at all four turns of both, in both orders, wherever they touch on a plain hull, and prints what was let on before and is not now [tested with the game's lists and the mod's own test of a tile; the patch itself needs Unity and has not been run].
- **How the sizes line up back to back** [tested]. A pair works wherever the cooler and the root share a wall tile. The small cooler with the 3 wide radiator, the standard with the 4 and 6 wide, and the large with the 3 wide can be centred. The others are at best half a tile off centre: the large cooler covers three of the 6 wide radiator's four root tiles; the standard cooler has the 3 wide radiator's one root tile behind one of its two, and an end fin behind the other.
- Fitted coolers carry the stock mark `IsCooler` as well as their own, because the stock panel's action tests for it [data]. Loose ones do not: the stock install job's test would take them for a stock cooler (STAGE-A.md, "How jobs find a part") [data, tested].
- The radiators' repair is a heat sink and two pieces of steel, the stock cooler's list without the motor's parts [ours]. They have no dismantling job, since the canister they are copied from has none [data].
- **Drawing depth.** The game draws in order of `fZScale`: the wall 1, its conduit 1.02, the stock cooler 0.9 [code, data]. The coolers and the radiators have the stock cooler's depth: the wall hides the row of each that is in it, and what stands inside or outside shows, as with the stock one [data, tested; not seen in play]. The radiator pump is all in the wall, where 0.9 would hide it, so it is at 1.03 [ours, tested]. The evaporator keeps the stock air pump's.
- The stock picture lights (`CoolerG`, `AirPumpRGG`) sit at fixed points on the stock pictures [data], so ours drop them. Our running pictures have the lamp lit [ours].

## 3. The coolant link

Rules in `CoolantModel.Solve`, tested in `Torch/Tests/CoolantModelTests.cs`. The ship's side is `Torch/Game/Coolant.cs`.

- A step goes from a wall tile to one of the four beside it, never across a corner. In 60 stock ships 27 of 14,633 wall tiles touch another only at a corner [data], so this costs players nothing.
- A door breaks it. Door tiles are usually marked both `IsWall` and `IsPortal`, so the test is a wall that is not a portal [code, data].
- The length runs from the nearest tile of the cooler's wall row to the nearest wall tile the radiator claims, so side by side is 1, and back to back in the same tiles is shown as 1. Among free radiators the one behind a cooler comes before one beside it. The limit is 8, or 16 through one pump [ours].
- A pump may stand off to one side of the straight way; the length is then the way to it and on from it. One pump for a cooler, one cooler for a pump, no chains [ours].
- A cooler can have one radiator and one evaporator. Both may use the same pump. A radiator may have several coolers; an evaporator has one [ours].
- **Who gets what.** Radiators are given out in three turns [ours, tested]:
  1. Those picked by hand, used or not. They also have the first claim on a pump.
  2. Every other cooler gets the one it had before, unless a nearer cooler remembers the same one. If it has none, it takes the nearest that nobody has and that coolant can reach now.
  3. A cooler still without one shares the nearest.

  Within a turn a pair that was linked before comes first, then links that run, then the shortest. Ties go by the parts' ids, which never change. Evaporators are given out as turn 2 alone.
- A link made in turn 3 on a used radiator is not remembered, so the cooler takes a free one as soon as there is one, and the first cooler keeps its own [ours, tested].
- **Picking by hand** is one more entry, `chosen`, in the cooler's map. While that radiator is gone, broken or out of reach the entry stays, turns 2 and 3 apply, and the panel says "out of reach: automatic" [ours, rules tested]. Going back to automatic clears both `chosen` and `radiator`.
- **The menu** (`Torch/Game/CoolantPick.cs`). The game asks `CrewSim.GetAvailActionsForCO` for the actions on a thing; we add one for each radiator in reach, up to 12, nearest first. They are thirteen definitions (`ACTTsRadiatorAuto`, `ACTTsRadiator1` to `12`), because the menu tells its buttons apart by name [code]. Each carries its radiator as the action's third party, which the game saves with a queued action [code: `Interaction.obj3rd`]. They are offered only where the cooler's own panel is [ours, untested in play].
- **Lighting up** uses the game's own `CondOwner.SetHighlight`, as for a selected thing [code]. Once a frame we compare which radiator should be lit: the one pointed at in the menu, or the selected cooler's [ours, untested in play].
- **It is remembered on the cooler**, in a settings map of its own (`TsLink`) holding the ids. The game saves every such map with the item, makes maps it does not know when it loads them, and carries them through a switch from off to on [code: `Ship.cs` 8854 and 4043, `CondOwner.cs` 7656]. Where it gives things new ids, when a template is loaded, it renames ids found in those maps too [code: `Ship.cs` 2414]. If the id is not there, the nearest free radiator is taken.
- A pump without power keeps its link and stops the coolant. If it lost the link, one flicker could shuffle the ship's radiators for good [ours, tested].
- Broken coolers, radiators, pumps and evaporators are left out of the links. A broken radiator still blocks views [ours].
- **Cost.** Nothing runs every frame. Ad Aspera asks once a second for each running cooler, and the panel asks for a part that is looked at. The links are worked out again only when Ad Aspera's layout number for the ship has changed: something fitted, removed, broken or switched, rooms rebuilt, the plan turned, docking [ours]. A door that opens, shuts or loses power is left out: its tiles are hull and no run for coolant either way [data; tested]. The parts are only searched for when a watched part is what changed, or the ship's rooms were rebuilt; until then the list is kept. Sleeves, fittings, vessels with a relief valve and laid hoses have lists kept the same way (`KeptList`), and any watched part has them all looked up again: coolers, radiators and the rest of a link, sleeves, fittings, hoses, and vessels with a valve, which count when loose too. Fitting or removing a valve, or changing a hose, also has its own list looked up again. A test makes 4,000 changes at random and compares each list with a whole search [tested]. One search of the biggest station in the data, `LA_MAINTENANCE_1` with 29,860 parts, takes about 4 ms outside the game [tested].
- It stays on one ship: a link does not cross a docking port [ours].
- **Deferred, not built** (the author's ruling): picking a pump in the cooler's menu, a picker on the pump itself, one pump serving several coolers, and a cooler stopping because its chosen pump has no radiator.

## 4. What the cooler does with it

- With a radiator, Ad Aspera's cooler works as it does for the stock one, with the plate, area and limit of our parts [ours; tested against the page's tables in `tools/cooler-tests.sh`].
- Area: 1.2, 2.0 and 2.8 as the stock cooler's `StatHeatArea` counts it, times Ad Aspera's `RadiatorArea` (3): 3.6, 6.0 and 8.4 m2. Multiplied by the radiator's health, `GetDamageState` [code, ours].
- With none it stops, draws only Ad Aspera's idle draw, and its Cooling row and status say why: "No radiator in reach", "Radiator pump off" or "Evaporator has no ammonia" [ours, untested in play].
- A radiator whose outer row is inside a room heats that room, as a stock cooler's does [ours].
- **Sharing a radiator.** Ad Aspera asks each cooler in its own second. The radiator's temperature is found for that cooler's want together with what each other cooler wanted in its own last step, each with its own cold plate: `HeatPump.Solve` with other loads. It is where shed heat, less sunlight, equals the sum of heat and electricity of all of them. At the limit all get the same share of their want. Sunlight, and what the air carries off, are in the sum once [ours, tested: 2 and 3 coolers, every order of asking, at and below the limit].
  - The coolest it may run goes by the coldest plate on it, so a cooler with a warmer plate can work at a small lift.
  - A cooler that did nothing in its last step (off, idle, dumping into an evaporator, no air) counts for nothing. A broken or unpowered one is another form of the part, or has no reading [ours].
  - **Its limit:** the others' wants are up to a second old. When one starts, stops or changes, the others are right from their next step. Until then the radiator can be given up to a second's worth of heat too much or too little. While the wants stay the same it balances exactly [tested].
  - With nobody else on it the old sum is used, unchanged to the last bit [tested].
  - A shared radiator inside a room is not worked out together: each cooler puts its own heat into that room, once [ours].
- The clearance check and why it does not apply on the ground are in Ad Aspera's `docs/DESIGN.md`, "Clearance".

## 5. The ammonia evaporator

- **OFF** is the game's own `IsOverrideOff`, which cuts its power. **DUMP** is our saved mark `IsTsEvapDump`. **AUTO** is neither, and is how it starts. They are set from its menu [ours].
- It works only while it has power (20 W). Without power the feed is shut [ours].
- AUTO boils what the radiator can't shed. The cooler does no extra work for that part, because ammonia boils colder than the plate [the page; ours, tested].
- DUMP leaves the radiator idle and runs the plate at twice its rating [ours; the "twice" is a placeholder, the page only says "fast"].
- It draws from the vessel on the tile south of its chamber, if at least 95% of what is in it is ammonia. It does not draw through couplers or hoses [ours].
- The vapour leaves through the vent. If the vent tile is inside a sealed room, the ammonia goes into that room [ours; the poisoning after that is the game's].
- Not built from the page: a blocked vent and a broken line.

### Can ammonia be carried?

- **Yes, but nothing sells it.** The stock Gas Canister and our plain-gas tanks hold any gas, and the game knows ammonia's price ($3.40/kg) and its poisoning [data, code]. In stock data ammonia is only found in some bodies' air; no shop, ship or loose canister has any [data].
- The smallest answer is one new definition: `ItmTsCanisterNH3Loose`, the stock loose canister full of ammonia (13,373 mol, 228 kg, 41.4 MPa). It is installed by a copy of the stock canister's install job, which leaves the stock Gas Canister with the gas in it [data, tested; that the switch keeps the gas: code]. After that it is an ordinary stock canister. The game looks an install job up by the part it makes, and so finds the stock canister's for both; when the canister clicked on is one of ammonia, ours is put in its place, so each job asks for its own canister by name [code; the choice tested, the menu untested in play].
- **The refuel kiosk refills it**, on a row of ours (`AmmoniaRow` in `Torch/Game/StationFill.cs`), built the way Waterboy's water row is: one more of the kiosk's own rows under nitrogen, counted in the life support subtotal, the total and the check against the buyer's money, and billed as its own ledger entry that the game pays with the rest [ours; the kiosk's side: code; untested in play]. It fills fitted stock gas canisters (`IsVessel01`): first those on an evaporator's feed tile that hold ammonia (95%) or nothing, then others that hold ammonia. Which ones is `CoolantModel.AmmoniaTurn` [tested]. Price: the game's $3.40/kg [data] times the region's factor, `PricesNH3`, a placeholder.

## 6. Shops

- Working parts and the ammonia canister are on every list that sells the fittings: the supply kiosks and K-Leg's prospector, 18 lists [ours, tested].
- Damaged ones are at K-Leg's Scrap Kiosk (`ItmOKLGSupplyKioskInv`, despite its name) [data, tested].

## 7. Placeholders for the author

Cut from the stock cooler ($7,360, 130 kg, 700 of install work [data]), so that a standard cooler and a five-wide 450 K radiator come to exactly that.

| Part | kg | $ | Damaged $ | Install | Repair | Toughness | Draw |
|---|---|---|---|---|---|---|---|
| Small wall cooler, 1 kW | 30 | 1,900 | 346 | 180 | 540 | 3 | 91.2 W |
| Standard wall cooler, 3 kW | 60 | 3,860 | 703 | 350 | 1,050 | 3 | 273.6 W (stock) |
| Large wall cooler, 6 kW | 110 | 7,000 | 1,274 | 525 | 1,575 | 3 | 547.2 W |
| Radiator 3 wide, 450 K | 42 | 2,100 | 382 | 210 | 630 | 3 | none |
| Radiator 5 wide, 450 K | 70 | 3,500 | 637 | 350 | 1,050 | 3 | none |
| Radiator 7 wide, 450 K | 98 | 4,900 | 892 | 490 | 1,470 | 3 | none |
| Radiator 3 wide, 550 K | 48 | 3,360 | 612 | 210 | 630 | 3 | none |
| Radiator 5 wide, 550 K | 80 | 5,600 | 1,020 | 350 | 1,050 | 3 | none |
| Radiator 7 wide, 550 K | 113 | 7,840 | 1,427 | 490 | 1,470 | 3 | none |
| Radiator pump | 11 | 1,000 | 182 | 250 | 750 | 4 | 120 W |
| Ammonia evaporator | 25 | 1,800 | 328 | 500 | 1,500 | 4 | 20 W |
| Ammonia canister, full | 230 empty | 1,185 | | stock | stock | stock | none |

- Shop chances, one line each: coolers 0.25, 0.3, 0.15; 450 K radiators 0.2, 0.3, 0.15; 550 K radiators 0.1, 0.12, 0.08; pump 0.3 or evaporator 0.15; ammonia 0.35.
- Scrap Kiosk chances: coolers 0.12, 0.12, 0.05; radiators 0.07 each at 450 K and 0.03 at 550 K; pump 0.12 or evaporator 0.06.
- DUMP at twice the plate; 95% ammonia; pumped reach 16.
- Clearance: 10 tiles, half the view never blocked, the first quarter free, 50% at worst.

## 8. Checks

- `tools/torch-tests.sh`: the link and the figures.
- `tools/cooler-tests.sh`: Ad Aspera's sums, the page's tables, the clearance check, shared radiators, and the stock cooler unchanged on a clear flank.
- `tools/torchship-tests.sh`: section 14 of `Tests/EquipmentTests.cs` checks every form, place rule, mark, point, job, test, power entry, shop line and the ammonia canister.
- `StandChecks` in `Tests/ScanTests.cs`: where a cooler's tiles, asks, forbids, link row and points come to stand, at all four turns, one, two and three tiles wide, and against the stock cooler and the swap's radiator.
- The same script runs the swap of stock coolers (section 12) over every stock ship: `Tests/MigrationTests.cs` with the mod's own rules, then `tools/migration_check.py`, which makes each swap on its own copy of the game's ship and compares before and after.
- The same script checks the refits below: `tools/ship-variations.py` with `tools/coolant_rules.py`, and the nine cooling mistakes in `Tests/refused-variations.json`.
- Not checked: anything that needs the running game. That is placing the parts, the panel, the rows, the actions, the gas leaving the canister, and saving and loading the pair.

## 9. The ship pass

Three refits with the new parts, in `res/ship-variations.json` beside stage A's eight, which are unchanged. How a refit is made, checked and shared out is in STAGE-A.md, section 8. Masses are dry / wet.

| Refit | Mass, kg | What it cools | Heat put in | Settles at, before and after | Holds in full sun from |
|---|---|---|---|---|---|
| LB-77a Foreman Refit | 6,508 / 6,508 (stock 6,406 / 6,406) | the bridge, which had no cooler | 2,221 W | 450 K, 293 K | 0.52 AU |
| Myna Sunward Refit | 12,707 / 18,521 (stock 12,697 / 18,511) | the reactor room, in the stock cooler's place | 2,448 W | 293 K, 293 K | 0.26 AU (stock cooler: 0.42) |
| Halberd Full-crew Refit | 25,030 / 70,236 (stock 24,822 / 70,028) | the aft engine room, which had no cooler | 4,527 W | 439 K, 293 K | 0.49 AU |

- The heat figures are Ad Aspera's sums, worked in Python, in shade, with everything in the ship's file running all the time. People and sunlight on the hull, which add heat, and open doors, which share it out, are not counted [ours, not seen in play].
- The Halberd's cooler stood in the stern corner until 0.10.2. With a body on the floor it does not fit there: the corner's last tile is the stern wall, and the raised middle of the hydrogen tank is in front. It is now on the nearest wall of the same room it fits, the aft wall to port of the tank's bay, and its radiator is on the port side at the same corner, five wall tiles away. Across the stern, where the radiator was, the narrower root would have left it at the limit of eight, or seven at best. A wall lamp there has moved round the corner. The room's wall bin hangs above one end of it, as 64 of 489 bins in sixty stock ship files hang over a fitting [data].
- The Halberd's bridge (2 kW, no cooler, 492 K by the same sums) is left as it is.
- The CR-53b was tried for the big cooler and dropped: every wall in reach of its reactor room looks out on open deck, which halves a radiator's view.

### The rules in the tool

- `tools/coolant_rules.py` mirrors the link (`CoolantModel.Solve`), the view and the heat pump. `check` first runs it over cases that `Tests/CoolantCases.cs` works out with the mods' own code: 400 wall plans, 200 views, 200 loads [tested].
- `check` asks of a cooler: a room at its face, a radiator or evaporator on its link, power, a thermostat. Of a radiator: open space outside, a cooler to serve, and its view. Of a pump: that a link runs through it. Of an evaporator: a vent outside, ammonia on its feed tile, a cooler to serve. Every room that had a cooler must keep one.
- `check` also asks, of every refit, that each airtight room and each bunk the crew could walk to from the helm before can still be walked to. It prints any clear tiles that a refit closes in.
- `heat SHIP` prints a ship's rooms, `links SHIP COOLER RADIATOR --room N` the places where a pair would work.
- A cooler needs its thermostat named in its panel. A recipe's `panel` can now name a part it puts in (`@ItmAlarmTempOnW`) or one of the stock ship's own by its place (`@ItmAlarmTempOnW@0,-1`); the game gives both new ids when the ship is spawned [code: `Ship.cs`].

## 10. The cooling sleeve, cold station filling and the cold flood

How the sleeve is made, where its heat goes, what a station fill does with it, and what the cold flood needed.

### For one-tile canisters only

**Ruled by the author, 22 December 2026:** "Sleeves are for 1x1 canisters. I think they're a niche density boost, not a general tank upgrade. We might have a cooled 2x2 tank option, but that might also just be too good."

- There is one sleeve, called "Cooling Sleeve", with no size in its name. The 1x2, 1x3 and 2x2 ones first built for our tanks are gone; no build with them was ever installed. The internal names keep "1x1", because the pictures are named so.
- **Undecided: a cooled 2x2 tank.** An idea only, and perhaps too good, as the author says. Nothing is built for it. Ad Aspera's `TankJackets` still takes a vessel of any size.
- **What it goes over**: any vessel with the footprint of one tile and at least 0.1 m3, judged by its definition. That is the four stock 787-litre canisters in every form, the loose ammonia canister, and a one-tile canister another mod might add. Carried bottles, flasks and oxygen candles have 0.03 m3 at most [data; tested over every kind of thing in the game].
- **It cannot be placed on a tile of a larger tank**, ours or stock, fitted, loose or waiting to be installed, and a larger tank cannot be placed over a sleeve that has no canister. The tiles' own marks cannot say this: ours have the same marks as a canister's, and a loose stock tank the same as a loose canister. So it is a check after the game's `Item.CheckFit` [ours: `Sleeves.Fit`; the rule tested over every kind of thing, the check itself untested in play].
- One exception: the stock 7x7 and 5x5 tanks are built into the deck, and things stand on the deck over their edges. A canister standing there takes a sleeve; without one the tile is refused.

### A thing of its own

- It has the stock air pump's five forms (off, running, loose, damaged, damaged and loose), copied with `Family` as the L-pump is, less the pump, its panel, its wiring and its lamp [ours: `SleeveParts.cs`].
- **It is a fixture installed on the canister's tile, not something fitted to the canister by an action.** The pressure valve is a mark on the vessel; that suits a small part with no power. A sleeve needs power, wear, repair and uninstalling, all of which the game gives to an installed thing and to nothing else. It also means nothing that happens to the tank can lose it: a tank that breaks, is uninstalled or is redesignated is replaced by another definition [code: `CondOwner.ModeSwitch`], and the sleeve is not part of it. The player gets it back by uninstalling it.
- Its installed forms put one mark of their own on their tiles (`IsTsSleeveTile`) and are kept off only by that mark and by walls, so canister and sleeve can go down in either order, and either can be taken up first. A conduit can run under both [data; tested].
- It is drawn above the tank and below a fitting's head: depth 0.55 between 0.5 and 0.6 [data; tested]. Which of tank and sleeve a click picks first was not checked [assumed: the game cycles through what is on the tile].
- **Which tank it is on is where the two stand.** Once a second each sound sleeve looks for a canister on its tile, and for nothing larger [ours: `Sleeves.cs`]. Nothing about the pairing is saved. A loose canister under it counts. With none under it, a powered sleeve idles at Ad Aspera's trickle for a device with nothing to do.
- Controls are five actions by hand: Set to 230 K, Set to 180 K, Set to 130 K, Switch Off, Switch On; the setting it is on is not offered. The author, 22 December 2026: "230K though is the practical choice. Quick to reach, doesn't overdraw power or heat the room too much. I'd add it, with 180K as the default." The setting (`IsTsSleeveMild`, `IsTsSleeveDeep`, or neither for 180 K) and the switch (the game's `IsOverrideOff`) are saved and carried through every change of form [data: `bPersists`; tested]. A new sleeve is on 180 K.
- Its power comes in at the centre of its tile, so a conduit must reach that.

### The heat

The physics is Ad Aspera's; Torchship only says which vessel wears a sleeve and what is on it.

- **The way in** is `AdAspera.TankJackets` (public): `Fit(vessel, head, W/K, W of cooling, W of electricity, set point)`, `Idle(head)`, `Clear(vessel)`, `On(vessel)`, `FillTemperature(vessel)`. Ad Aspera fits none itself, and nothing is saved there. A vessel with no jacket goes through the same statements as before: every new line is behind a check that finds nothing [ours: `VesselThermalPatch.HeatExchange`, `Equipment.Adjust`, `StationRefuelPatch.Settle`].
- **The jacket** replaces the vessel's bare surface (convection and radiation) by one figure: 0.7 W/K on a stock canister, and by surface on one of another volume.
- **The head** has a 1,000 W motor (the author, 22 December 2026: "1000w") and takes at most 2,000 W out of the tank's shell, down to the set point. So it cools fast while the tank is warm and slows as it gets colder; at 180 K it moves 639 W. Before that ruling it moved a flat 500 W and took 34 hours. Electricity follows the coolers' rule: half the ideal, plates 10 K beyond each side. The two are the same to the last digit [tested against `HeatPump.Cop`].
- **Everything goes into the room**: the heat it moves at once, the electricity when it is drawn, as any equipment's.
- What the device is charged is worked out each second. Its rated draw is 1,000 W, and it never draws more. At the set point it falls to what the leak needs.
- **Without power** (or switched off) the jacket still insulates. **Damaged**, it does nothing: the tank warms at Ad Aspera's bare rate, which is what the page asks for.
- **Without air.** In a sealed room with no air the heat goes into the room's walls and deck, as Ad Aspera already does for all equipment, because a head bolted to the deck still has the deck to warm. In the open there is no room to keep a temperature, so the head is taken to sink its heat into the hull at the temperature Ad Aspera gives the ship's surroundings, and the heat is gone. It does not stop working in vacuum: it is a heat pump on the structure, not a fan.
- It works in a time skip the same way, in Ad Aspera's one-minute steps [ours; the arithmetic tested at both step lengths].
- Reactor fuel and coolant tanks are untouched. If Ad Aspera's thermal setting is off, the sleeve does nothing.

Worked through outside the game, on a stock canister of nitrogen:

| | Page | Code |
|---|---|---|
| Heat to take out, 293 K to 180 K | 56 MJ | 56.0 MJ |
| Time to 180 K | about 13 hours | 13.3 hours |
| Into the room as it goes | 2.3 kW, 3.0 at most, 1.6 at the end | 2.28, 3.00, 1.64 kW |
| Holding 180 K | 125 W | 124 W |
| Holding 130 K | 340 W | 348 W |
| No power, filled at 180 K: to the burst margin | days | 48 hours, at 199 K |

The 130 K figure differs because the page rounds the leak and the head's efficiency; neither was bent.

To 130 K takes 33 hours and 32 kWh, and to 230 K 5 hours and 3.8 kWh, by the same sums; holding 230 K takes 33 W, and a canister of nitrogen holds 477 kg there.

**Turning a full one up.** A canister filled to its rating at 130 or 180 K and then set to a warmer point goes over its burst margin on the way, in a day or more: 610 kg at 230 K would press 53 MPa against a margin of 45.7. The two warmer settings' tooltips say so. A pressure valve lets the gas out.

### Station filling

- **A tank whose sleeve is running leaves the station at the sleeve's set point, full to its rating at that temperature, in one purchase.** The author: "Sleeved tanks are filled cool. They don't even charge you for the cryo!" A warm, full canister takes another 235 kg of nitrogen and leaves with 610 kg at 180 K, or 844 kg at 130 K; the gas already in it and its shell are chilled free. The pull-down above is only for gas the ship fills itself.
- **The bill counts kilograms.** The kiosk's rows add up what each tank holds at the temperature the fill leaves it at, so the crew pays for the gas added and nothing for the cold. A tank that holds more than it would at that temperature (chilled to 130 K and then set to 180 K, or filled cold and its sleeve then switched off) counts as just full, so the row sells all that the other tanks take [tested as sums].
- **Nothing bought, nothing chilled.** The kiosk works a purchase out from its slider in single precision, and can leave a hair on a row nobody touched. Under 5 grams, or a millionth of the row's full load if that is more, is no purchase: not billed, not filled, no tutorial step. The game also adds an empty amount to the first tank of each of its rows on every Accept; Ad Aspera now takes no notice of it [code; tested as sums; the kiosk itself untested in play].
- **A fill that stops halfway.** Should our own fill fail partway through, each row's purchase has been counted down as the gas went in, so the game's fill does only the rest. The game does not fill the ammonia row, so only the ammonia that went in is billed [ours; untested].
- **A tank over its rating** is given nothing and loses nothing: Ad Aspera's `DESIGN.md`, "Station refills" [tested as sums; untested in play].
- **Buying part of the quote** still chills every tank that is given any of it. **Buying nothing chills nothing**, and neither does a purchase that runs out before it reaches a tank (marked tanks come after attached ones).
- A tank colder than its set point (chilled to 130 K, then switched to 180 K) is also filled at the set point, so it is not over its rating once it has warmed to it.
- The chilling is done as the gas goes in, because the game checks for bursting the moment gas is added [code: `GasContainer.Run`].
- **A sleeve that is off or without power** means a warm fill: Ad Aspera warms the tank to the room's temperature and lets out what is over its rating. The row counts the tank at that temperature, so no gas is sold that would be let straight out.
- It covers every vessel on the O2, N2, RCS and ammonia rows, attached or marked, because all four rows are built by one routine [ours: `StationFill.Add`]. No row sells CO2.
- A vessel with no sleeve is quoted to the last bit as before [tested, 20,000 cases].
- Left as it was: an **unsleeved** tank that happens to be cold (just drained, say) is quoted at its own temperature, but Ad Aspera warms it and lets the surplus out, so the crew pays for a little gas it does not get. This was so before the sleeve.
- **The manoeuvring-gas gauge.** The game takes 293 K for a full tank [code: `Ship.GetRCSMax`], so a cold-filled one read 163% at 180 K. For a sleeved tank below 293 K on an intake we add what it holds beyond that, so full is full at its own temperature [ours: `Sleeves.GaugeExtra`; the sum tested, not seen in play]. The game uses the figure for its low-gas warning at a quarter full, and for the same choice by AI pilots [code]. Tanks without a sleeve read as before.

### Relief and bursting

Both follow from the pressure, and needed no change [ours, read; the sums tested].

- A tank filled at 180 K and left to warm would reach 67 MPa at 293 K. Ad Aspera lets damage start at 1.1 times the rating plus 150 kPa, 45.7 MPa, which it passes at 199 K.
- With a pressure valve on RATING it starts to bleed as soon as it warms, and at 293 K holds an ordinary 375 kg. The other 235 kg goes into its room, or overboard from a vent target.

### The cold flood

What was followed, from canister to hull:

- The pump takes gas at the canister's temperature and blends it into the room by moles, so it arrives cold [code: `GasPump.Pump`]. Ad Aspera cools a tank further as it empties, so the later gas is colder than the set point.
- The room's walls and deck give their heat to that air [ours: `RoomThermal.Step`], and a battery's fans work again once there is air to blow [ours: `BatteryThermal.Step`].

Two things stood in the way, both fixed in Torchship:

- **The L-pump could overshoot its ceiling.** The 300 kPa ceiling was checked before a step, not during it, and off a full canister one second's pumping adds over 100 kPa to a 20-tile room. A step is now cut to the share that just reaches the ceiling. The same cut applies to a pressure valve fitted as a regulator.
- **Nothing relieved a room.** A pressure valve could only go on a vessel. It can now be fitted to a vent target: while no vessel stands on the target, the room's air above the setting goes overboard. A room has no rating, so on RATING the valve stays shut. The valve stays with the target through damage and uninstalling, and comes off with Remove Pressure Valve.

The sums, for a 20-tile room 100 K too hot (20 MJ), relieved at 350 K on average: 158 kg of nitrogen at 180 K, or 473 kg at 293 K, both as the page has them. Two things the page leaves out:

- Worked through as the room cools, the gas leaves ever colder and does less. From 393 K down to 293 K takes 171 kg at 180 K. With 293 K gas the room never gets there; 303 K takes 620 kg.
- Ad Aspera counts half of each wall tile as well as the floor. With 18 wall tiles the same room holds 29 MJ, and takes 248 kg at 180 K.

Not changed: the stock pump overwrites a room's pending change of temperature rather than adding to it [code: `GasPump.Pump`], which can lose up to one step's worth of heat from the room. It is small and not ours.

### Info rows

Ad Aspera's rows on the item info panel, the same on the tank and on its sleeve: Tank Gas, Set Point, Cooling, Heat Leak, Power. The labels are fixed and only the figures change.

### Shops and figures of the sleeve

- Working sleeves are sold wherever the fittings are: the supply kiosks and K-Leg's prospector. Damaged ones have one line at K-Leg's Scrap Kiosk (`ItmOKLGSupplyKioskInv`, see STAGE-A.md).

Every figure here is a placeholder:

| Mass | Price | Damaged | Install, uninstall work | Repair work | Leak |
|---|---|---|---|---|---|
| 32 kg | $2,460 | $612 | 500 | 1,500 | 0.70 W/K |

- Mass and price: the stock air pump (11 kg, $2,050) for the head, and 5 kg and $100 a square metre for the jacket. Damaged: the pump's share, 510 of 2,050. Work: the pump's. Toughness 4, as the pump. Repair takes the pump's parts.
- Head 2,000 W of cooling at most, set points 230, 180 (the default) and 130 K, rated draw 1,000 W.
- Chances: 0.25, and 0.1 for a damaged one. Kept low on purpose: it is a niche part (the ruling above).

### Checks on the sleeve

- `tools/torch-tests.sh`: the jacket, pull-down, holding, power cut, capacity, billing, relief and flood sums.
- `tools/torchship-tests.sh`, section S (`Tests/SleeveTests.cs`): every form's place rules, marks, figures, pictures, actions, power, jobs, damage and shops; what it goes over and what keeps it off; stock jobs and consumers keep off them; the calls into Ad Aspera exist.

To look at in the game: that a sleeve can be placed over a standing canister and both can be clicked; that it is refused, in red, on any tile of a larger tank; that it draws over the tank; power through a conduit under the tank; a save and reload with a tank half way down; a cold fill and its bill; a room relieved through a vent target.

## 11. Sleeves and wall coolers together

- **Heat.** What a sleeve takes out of its tank goes into the air of its room (`Equipment.Give`), its electricity too, and a wall cooler takes its heat from that same air [ours, read]. Worked through outside the game with both mods' sums, a 40-tile sealed room and a stock canister coming down to 180 K: with no cooler the air passes 400 K; a standard cooler holds 293 K, and what it removes equals the tank's heat plus the electricity; a small one (1 kW) falls well behind, since the sleeve gives off 1.6 to 3.0 kW all the way down, and the room reaches 615 K [tested]. A standard cooler has nothing to spare at the peak, so other heat in the room pushes it over for a while. The room's walls, which soak some of it up, are left out of that sum.
- **The links are not worked out again for it.** Ad Aspera's layout number changes only when an installed thing is added or removed, rooms are rebuilt, the plan is turned or a ship docks. The sleeve's once-a-second look at its tank and its set point switch change none of these [ours, read]. Fitting one, or its going between running and off, is a change like any other part's: one new solution the next time a cooler asks.
- **A sleeved ammonia canister on an evaporator's feed tile still feeds it.** The evaporator looks for a vessel on the tile, and a sleeve is not one [ours, tested as data]. The game knows only gases, so ammonia at 180 K stays a gas at lower pressure, and a kilogram boils for the same heat as a warm one; in reality it would be a liquid at room temperature under this pressure, and frozen at 180 K. The kiosk fills a stock canister with a running sleeve to 371 kg at 180 K, not 228 [tested as sums].

## 12. Stock coolers swapped where they stand

The rules are in `Torch/MigrationModel.cs`, the ship's side in `Torch/Game/Migration.cs`. The author's rulings: no setting to turn it off, because opting in to Torchship is opting in to this; in place, back to back; on every ship, whoever owns it.

- **When.** Every ship the game spawns goes through `Ship.InitShip`: a save's, a new game's, one that arrives or is travelled to, a bought one [code]. A patch on it notes each ship that has just become fully loaded. By then the random wear, damage and looting are done and the rooms and power worked out [code]. The swap is made on the next frame that the game is being played and the ship's rooms are up to date, because while a save loads, jobs and owners are not known yet. It is the ship object that is noted, not its registration: a ship that leaves is destroyed, and one that comes back is a new object, gone over again [code; the rule tested for load, arrival, new game, respawn and a bought ship; untested in play]. The ship editor does nothing. A save with Torchship turned off (`torchship false`) is left alone [ours].
- **Not reached.** The broker's previews and the copies of docked ships that trading makes are not spawned this way and show the stock cooler [code].
- **What.** `ItmCooler01On` and `ItmCooler01Off`, fitted. Not broken or loose ones. The stock cooler's 130 kg and $7,360 are the new parts' 60 + 70 kg and $3,860 + $3,500 [tested].
- **Where.** Both at the stock cooler's turn. The radiator is half a tile further out, on the stock cooler's fins and wall row; the cooler is half a tile further in, on its wall row and floor row. Together they cover just the stock cooler's tiles, row by row: `tools/migration_check.py` compares the parts' own lists where the mod puts them with the stock cooler's, not rounded to the grid, on every template and at 17 made-up places over the four turns. It also pushes each part half a tile and a tile every way and expects to see it; turning round or leaving out either of the mod's two steps fails the suite [tested]. The room, the outside, every point and the view are the same ones, and so are the cooling and the power drawn, in shade and in sun [tested on every template].
- **No fit test.** The stock cooler already stands there, so the game is not asked. The game would refuse some of these places to a player, because something stands on the fins. The overlap stays and is never a reason to leave a cooler. Once every cooler is swapped, `Overlapped` looks at each new radiator's fins and root, and the log names each part that clashes, once. An example from the author's own ship: a CIWS whose plain column covers the end fin and the end wall tile beside it. Only the fin is a clash [tested].
- **All or nothing.** Four steps in one frame: the old cooler off the ship, the radiator on, the id handed over, the new cooler on. If one fails, all are undone, latest first [tested on paper, tile marks included, with a failure forced before and after each step's work; the game's own `AddCO` and `RemoveCO` cannot be run outside it]. The old cooler is destroyed last.
- **What is kept.** As when the game changes a part's form (`CondOwner.ModeSwitchInternal`): conditions marked to persist, all settings maps, the name. The new cooler has the old one's id, so thermostats, wires and panels that name it still do [code]. The factions whose property it was are on both parts [tested]. The wear stays with the cooler and the radiator is sound, because a worn radiator has less area and the stock cooler lost nothing by wear [ours, tested].
- **Nobody minds.** Adding and removing a part this way touches tiles, rooms, mass and power. It raises no alarm, crime, debt or reaction [code]. Mass and price add up to the same, so the ship's value does [tested].
- **Left as it is**, with one log line saying which and why: broken, a job marked on it, or an action of someone aboard under way. It is looked at again the next time the ship is spawned. A room open to space is no reason to leave one.
- **Told** in the crew log only about the player's ships, with how many were swapped and left. A save where some are always left is not told again (`Torchship=coolers told` in the save's list of patches). Every ship with a stock cooler has a summary line in the BepInEx log.
- **Cost.** With nothing spawned, one test a frame. A ship with no stock cooler costs one look through the names of its parts. The most on one ship is 12, on `Station_VNCA_Mall` with 11,773 parts: 24 parts made and 36 put on or taken off, against the thousands the game has just made for the station. So a ship is done in one frame [counted in the data; not timed in play].
- **On the game's own ships** (`tools/migration_check.py`): 398 stock coolers on 166 templates. 396 are swapped, and the 2 broken ones are left. 13 of the swaps overlap something on the fins: the radar on Li Bai Gen II Refit and Gen III (two coolers each), a thruster cluster on _Chromastronauts, and 8 on LA_MAINTENANCE_1 whose fins are in a second wall behind the first, as the stock coolers' there are. The antennas on the Halberds and the small salvage pods touch only an end wall tile, which is free now. 333 of the pairs could also be fitted there by hand, in either order. 1 cools a room open to space [tested]. The game's random damage to wrecks and used ships comes on top of this and is not in the templates.
