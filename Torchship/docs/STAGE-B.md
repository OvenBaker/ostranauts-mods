# Stage B, milestone 5: notes on the coolers and radiators

Working notes for the wall coolers, hull radiators, coolant link, radiator pump and ammonia evaporator (Torchship 0.7.0, Ad Aspera 0.13.0). They carry on from [STAGE-A.md](STAGE-A.md), which explains how our parts are made at load and the game's rules we lean on. The spec is the vault's heat page (`Concepts/Equipment/10-heat.md`).

Each statement is marked:

- **[code]**: read in the game's code (decompiled 1.1.0.13).
- **[data]**: read in the game's data (1.1.0.13).
- **[ours]**: what our code does. "Tested" means tested outside the game.
- **[assumed]**: not checked; a guess until someone does.

Nothing here was seen in a running game.

## 1. Who does what

- Ad Aspera has the physics, Torchship the parts and the link [ours].
- The way in is one public class, `AdAspera.Radiators` (`AdAspera/Torch/Game/Radiators.cs`). At load Torchship sets three hooks on it [ours]:
  - `Detached`: for a cooler, where its heat goes. It answers with the plate rating, the radiator's outer tiles and facing, its area, its temperature limit, what to say if there is nothing, and something that boils. Null for any other thing, which then works as before.
  - `Others`: the radiators on a ship that are not part of a cooler. They block views.
  - `Rows`: more lines for the info panel.
- Torchship compiles against `out/AdAspera.dll`, so `build.sh` builds Ad Aspera first. It asks BepInEx for 0.13.0 or later [ours].
- A wall cooler is a stock cooler to the game: its running form has the game's own `Heater` part, the `Cool` and `Heat` points, the stock Cooler panel and the thermostat wiring [data, ours]. Ad Aspera's patch on that part does the sums.

## 2. The parts

All made at load in `Torch/Game/CoolantParts.cs` through `Family`, all or nothing with the tanks and fittings. Figures in `Torch/CoolantModel.cs`. 50 forms [ours, tested].

| Part | Copied from | Tiles | Set in |
|---|---|---|---|
| Small, standard, large wall cooler | stock cooler `ItmCooler01` | 1x1, 2x1, 3x1 | the wall, all of it |
| Hull radiator, 3, 5 or 7 triangles, 450 or 550 K | stock N2 canister `ItmRTAN2`, gas taken out | 3x2, 4x2, 6x2 | south row in the wall, north row outside |
| Radiator pump | stock air pump `ItmAirPump02` | 1x1 | the wall |
| Ammonia evaporator | stock air pump | 1x3 | vent outside, stem in the wall, chamber on the floor |
| Ammonia canister | stock loose gas canister `ItmCanister01Loose` | 1x1 | stands on the floor |

- **The wall stays airtight.** The wall is its own thing on the tile, and our part is a fixture on it: it asks for `TILWall`, adds `TILFixtureAdds` and takes nothing away. The stock cooler's root row and the stock air pump do the same [data; the game's room fill going by the wall tile: code].
- A cooler can't be placed with a wall directly over its face. The test is on the one border tile south of the face [ours, tested as data; that the game reads forbids on the border: code, and the stage A vent target relies on it].
- Fitted coolers carry the stock mark `IsCooler` as well as their own, because the stock panel's action tests for it [data]. Loose ones do not: the stock install job's test would take them for a stock cooler (STAGE-A.md, "How jobs find a part") [data, tested].
- The radiators' repair is a heat sink and two pieces of steel, the stock cooler's list without the motor's parts [ours]. They have no dismantling job, since the canister they are copied from has none [data].
- **Drawing depth.** The game draws in order of `fZScale`: the wall 1, its conduit 1.02, the stock cooler 0.9 [code, data]. The stock cooler's body stands clear of the wall, ours is all in it, so at 0.9 the wall would hide it. The coolers and the radiator pump are at 1.03 [ours, tested; seen in the tool's pictures, not in play]. The radiators and the evaporator keep the stock depths: only their roots are under the wall.
- The stock picture lights (`CoolerG`, `AirPumpRGG`) sit at fixed points on the stock pictures [data], so ours drop them. Our running pictures have the lamp lit [ours].

## 3. The coolant link

Rules in `CoolantModel.Solve`, tested in `Torch/Tests/CoolantModelTests.cs`. The ship's side is `Torch/Game/Coolant.cs`.

- A step goes from a wall tile to one of the four beside it, never across a corner. In 60 stock ships 27 of 14,633 wall tiles touch another only at a corner [data], so this costs players nothing.
- A door breaks it. Door tiles are usually marked both `IsWall` and `IsPortal`, so the test is a wall that is not a portal [code, data].
- The length runs from the cooler's nearest tile to the nearest tile of the radiator's root, so side by side is 1. The limit is 8, or 16 through one pump [ours].
- A pump may stand off to one side of the straight way; the length is then the way to it and on from it. One pump for a cooler, one cooler for a pump, no chains [ours].
- A cooler can have one radiator and one evaporator. Both may use the same pump [ours].
- **Who gets what.** Pairs that were linked before come first. Then the shortest links are made first. Ties go by the parts' ids, which never change [ours, tested].
- **It is remembered on the cooler**, in a settings map of its own (`TsLink`) holding the two ids. The game saves every such map with the item, makes maps it does not know when it loads them, and carries them through a switch from off to on [code: `Ship.cs` 8854 and 4043, `CondOwner.cs` 7656]. Where it gives things new ids, when a template is loaded, it renames ids found in those maps too [code: `Ship.cs` 2414]. If the id is not there, the nearest free radiator is taken.
- A pump without power keeps its link and stops the coolant. If it lost the link, one flicker could shuffle the ship's radiators for good [ours, tested].
- Broken coolers, radiators, pumps and evaporators are left out of the links. A broken radiator still blocks views [ours].
- **Cost.** Nothing runs every frame. Ad Aspera asks once a second for each running cooler, and the panel asks for a part that is looked at. The links are worked out again only when Ad Aspera's layout number for the ship has changed: something fitted, removed, broken or switched, rooms rebuilt, the plan turned, docking [ours].
- It stays on one ship: a link does not cross a docking port [ours].

## 4. What the cooler does with it

- With a radiator, Ad Aspera's cooler works as it does for the stock one, with the plate, area and limit of our parts [ours; tested against the page's tables in `tools/cooler-tests.sh`].
- Area: 1.2, 2.0 and 2.8 as the stock cooler's `StatHeatArea` counts it, times Ad Aspera's `RadiatorArea` (3): 3.6, 6.0 and 8.4 m2. Multiplied by the radiator's health, `GetDamageState` [code, ours].
- With none it stops, draws only Ad Aspera's idle draw, and its Cooling row and status say why: "No radiator in reach", "Radiator pump off" or "Evaporator has no ammonia" [ours, untested in play].
- A radiator whose outer row is inside a room heats that room, as a stock cooler's does [ours].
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
- The smallest answer is one new definition: `ItmTsCanisterNH3Loose`, the stock loose canister full of ammonia (13,373 mol, 228 kg, 41.4 MPa). It is installed by a copy of the stock canister's install job, which leaves the stock Gas Canister with the gas in it [data, tested; that the switch keeps the gas: code]. After that it is an ordinary stock canister.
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
- `tools/cooler-tests.sh`: Ad Aspera's sums, the page's tables, the clearance check, and the stock cooler unchanged on a clear flank.
- `tools/torchship-tests.sh`: section 14 of `Tests/EquipmentTests.cs` checks every form, place rule, mark, point, job, test, power entry, shop line and the ammonia canister.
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
- The Halberd's bridge (2 kW, no cooler, 492 K by the same sums) is left as it is.
- The CR-53b was tried for the big cooler and dropped: every wall in reach of its reactor room looks out on open deck, which halves a radiator's view.

### The rules in the tool

- `tools/coolant_rules.py` mirrors the link (`CoolantModel.Solve`), the view and the heat pump. `check` first runs it over cases that `Tests/CoolantCases.cs` works out with the mods' own code: 400 wall plans, 200 views, 200 loads [tested].
- `check` asks of a cooler: a room at its face, a radiator or evaporator on its link, power, a thermostat. Of a radiator: open space outside, a cooler to serve, and its view. Of a pump: that a link runs through it. Of an evaporator: a vent outside, ammonia on its feed tile, a cooler to serve. Every room that had a cooler must keep one.
- `heat SHIP` prints a ship's rooms, `links SHIP COOLER RADIATOR --room N` the places where a pair would work.
- A cooler needs its thermostat named in its panel. A recipe's `panel` can now name a part it puts in (`@ItmAlarmTempOnW`) or one of the stock ship's own by its place (`@ItmAlarmTempOnW@0,-1`); the game gives both new ids when the ship is spawned [code: `Ship.cs`].
