# Stage A: notes for the equipment builds

Working notes for the four milestones of stage A of Torchship's new equipment: what the game does where the new parts plug in, and how Torchship adds them. Written for whoever builds the next milestone in this checkout.

Each statement is marked:

- **[code]**: read in the game's code (decompiled 1.1.0.13, `~/modrefs/ostranauts-modrefs/decompile-1.1.0.13`). File and line numbers are for that build.
- **[data]**: read in the game's data (1.1.0.13).
- **[ours]**: what Torchship's own code does, built in milestone 1.
- **[assumed]**: not checked in code or data; treat as a guess until someone does.

Nothing here was seen in a running game.

## 1. How a new item is defined and loaded

### The game's dictionaries

- Everything a part is made of lives in `DataHandler`'s static dictionaries, filled from the JSON folders [code]:
  - `dictCOs`: the thing itself (`JsonCondOwner`: name, starting conditions, actions, picture definition, update commands).
  - `dictItemDefs`: its picture and footprint (`JsonItemDef`).
  - `dictInstallables`: its jobs (install, uninstall, repair, undamage).
  - `dictCTs`: the tests the jobs and actions use (`CondTrigger`).
  - `dictLoot`: lists (shop stock, damage results, mode-switch targets).
  - `dictInteractions`: actions and the damage switches.
  - `dictConds`: condition definitions.
- A thing's footprint comes from its item definition: `nCols` is its width in tiles, and `aSocketAdds.Length / nCols` its height [code]. `aSocketReqs` and `aSocketForbids` cover the footprint plus a one-tile border, so they hold `(w+2) × (h+2)` entries [data: the stock 3×3 loose N2 tank `ItmCanisterN2BigLoose` has 9 adds and 25 forbids and reqs; the 1×1 canister has 1 and 9]. Which corner the rows start from was not checked [assumed: row by row]; for a part whose inner tiles are all alike it does not matter.
- Stock installed fixtures use `TILFixtureAdds` on every footprint tile, `TILFloor` as the requirement and `TILObstruction` as the forbid inside the border; loose forms use `TILItemAdds`, no requirement, and `TILItemForbids` [data: `ItmCanister03`, `ItmCanister03Loose`].
- The picture (`strImg`) is stretched over the footprint. `strImgNorm` is its normal map; `strImgDamaged` is a damage texture blended over the picture [assumed from the stock data's naming, not traced in the renderer].

### When a mod can add to them

- The game loads its data and every mod's data on loader threads, then runs `DataHandler.AllPostLoadAsync()`, which ends with `PrepareInteractionInflections()` [code: `LoadManager.cs` 1089, `DataHandler.cs` 1130-1155].
- After that, on the main thread, `DataHandler.PostModLoadMainThread()` runs `Installables.Create` for every entry in `dictInstallables` [code: `LoadManager.cs` 216, `DataHandler.cs` 1119-1128]. That step turns each job into its action and attaches it to the definition named by the job's `strActionCO` (`JsonCondOwner.AddJobAction`) [code: `Installables.cs` 18-60].
- So a postfix on `DataHandler.PrepareInteractionInflections` sees all the data and still runs before the jobs are attached. Jobs added there get their actions the normal way [code]. Able Spacer's `DataRead` and Torchship's equipment maker both hook there [ours].
- An action's text has its `[us]`/`[them]` parts prepared once at load. An action added later must go through `DataHandler.PrepareInflectedString(object, string)` (private; call it by reflection), or its text shows raw [code; the pattern is in `Quartermaster.cs`, `Actions.Add`].
- A thing's action list is copied from its definition's `aInteractions` each time it is created [code: `CondOwner.cs` 2112]. An action added to the definition at load reaches every copy, including those loaded from a save, and is never written to the save [code].

### How jobs find a part

- Jobs are attached per definition, by `strActionCO` [code, above]. A copied family therefore needs its own copies of the jobs; it never picks up the stock family's jobs.
- But a job's input test (`aInputs`, such as `TIsRTAN2Uninstalled=1.0x1`) is matched against loose things by their conditions [data; matching assumed from the name]. If our loose part carried every condition the stock input test asks for, ordering a stock canister installed could consume our part and turn it into the stock one. So each Torchship family gets its own family mark, and does not carry the stock mark the stock tests ask for:
  - Our tanks do not carry `IsRTA` (which every stock `TIsRTA*` test asks for) [ours].
  - Our plain-gas tanks do not carry `IsVessel01`, because the stock `TIsCanister01Uninstalled` asks only for `IsVessel01` and no installed or damaged mark [data, ours]. They carry `IsTsVesselGas` instead.
  - `IsVesselO2`, `IsVesselN2` and `IsVesselCO2` are safe to carry: every stock input test that asks for one also asks for `IsRTA`, `IsOversized` or `IsHandheld` [data: every condtrig in 1.1.0.13 checked].

### Torchship's copy of a stock family [ours]

- `Torchship/Torch/Game/Equipment.cs` builds each tank family at load from the stock N2 canister family (`ItmRTAN2`, `ItmRTAN2Loose`, `ItmRTAN2Dmg`, `ItmRTAN2DmgLoose`), in the same way Able Spacer's `Refit` builds its lockers:
  - Each form's definition and picture definition is copied under our name, with our footprint, stats, marks and pictures.
  - Every stock job whose `strActionCO` is one of the stock forms is copied and retargeted; each test it uses is copied with our marks in place of the stock ones.
  - The damage chain is copied: the `Destructable` update command names a loot list (`ACTRTAN2Dmg`), which runs an interaction (`MSRTAN2Dmg`), whose `objLootModeSwitch` names a self-reference item list (`ItmRTAN2Dmg`) [data].
  - A self-reference item list is made for every form, for shops and the spawn console.
- It refuses to make anything if a name it would add is already taken, and logs why [ours].
- Milestones 2 and 3 should reuse the same builder (the `Family` type in `Equipment.cs`) for couplers, valves, the refiller and the pump: give it a stock family to copy, our name, our marks and a footprint.

### Pictures [ours]

- A prefix on `DataHandler.LoadPNG(string, bool, bool)` answers for our picture names. In order it uses:
  1. A PNG of that name in `BepInEx/plugins/Torchship/` (so the author can drop in new art without a build).
  2. A PNG built into the DLL from `Torchship/res/`.
  3. A stock stand-in: the stock canister picture of the same gas, stretched over the footprint.
- Our normal map with no file of its own, under a picture of ours that has one, is left flat, because the stock normal map would draw the stock shapes [ours, as Able Spacer].
- The names and sizes every milestone needs are in `Torchship/art/ART-MANIFEST.json`.

### Save safety

- A saved thing is re-created by its definition name. If the name is not in `dictCOs` (the mod removed), `GetCondOwner` logs "Unable to load CO" and returns nothing, and the ship loader skips it [code: `DataHandler.cs` 2336-2341, `Ship.cs` 2594-2596 and 2676-2680]. The part and the gas in it are lost from that save; the save still loads [code; the rest of the load path assumed].
- A saved condition with no definition is dropped: `AddCondAmount` asks `DataHandler.GetCond`, which returns nothing for an unknown name [code: `CondOwner.cs` 5760-5790, `DataHandler.cs` 2200-2211]. So our station-fill mark disappears quietly if the mod is removed.
- A saved thing's conditions come from the save, not from its definition's starting list [code: `CondOwner.cs` 2202-2207]. Changing a definition's starting conditions does not change parts already in a save.
- The equipment has no off switch: the author ruled that adding the mod is opting in, and that they handle removing it from a save or moving saves themselves. What is kept is that an existing save loads with the mod added: nothing in an older save names our parts, the new actions on the stock canisters come from their definitions and so reach canisters already in the save, and our conditions are only ever added, never required [code: as above; ours]. Not seen in a running game.
- Torchship's per-save choice (`TorchSwitch`: the new drive and fuel weight, kept in `CrewSim.aPatchesApplied`) does not cover the equipment. The tanks are game data, made at load before any save is open, so they are in every save; the kiosk's station fill and regional prices run in every save too, as Torchship's other kiosk changes (fuel prices, fuel buy-back) already do [ours].

### Mode switches

- `CondOwner.ModeSwitch(new, pos)` replaces a thing with another definition (install, uninstall, damage, repair, and our designation change) [code: `CondOwner.cs` ModeSwitchInternal].
- Only conditions marked `bPersists` carry over. Each persisting condition on the old thing is set to the same amount on the new one; a persisting condition the old thing had zeroed is zeroed on the new one; any other condition on the new thing keeps its starting amount [code].
- The gas conditions (`StatGasMol*`, `StatGasTemp`) persist [data]. The designation marks (`IsVesselO2` and so on) are simple conditions without `bPersists` [data: `conditions_simple.json`], so they come from the new definition.
- Consequence [code, ours]: switching an empty O2 canister to the N2 definition would keep its O2 and also keep the N2 definition's starting 13,373 mol of nitrogen, because the old canister never had a nitrogen condition to carry over. Torchship's designation change therefore sets every gas on the new thing to exactly what the old one held, after the switch.

## 2. The "first airtight thing on the input tile" rule

Milestone 2's couplers, priority coupler, splitter, switching connector, pressure valve, vent target and refiller, and milestone 3's hoses and L-pump, all sit between a consumer's input tile and a tank. This is how stock consumers find their tank.

### The lookup

- `Ship.GetCOsAtWorldCoords1(pos, ct, bAllowDocked, bAllowLocked, list)` casts a ray through the point (`Physics.RaycastAll`) and adds every thing it hits that passes the test, in the order the ray returns them; then the room's own compartment thing; then, if docked ships are allowed, the docked ship's room at that point [code: `Ship.cs` 5501-5559].
- Unity does not promise an order for `RaycastAll` results [assumed from Unity's documentation]. So when two things on the tile both pass, which one is "first" is not defined. Any vessel on the tile does come before the room [code].

### Who uses it

- **Air pumps and other gas pumps** (`GasPump.GetA` and `GetB`): the point is the pump's `strPtA`/`strPtB` (for the air pump, `GasInput` and `GasOutput`), the test is the gas respire's (`TIsAirtightNoHuman` for the air pump), docked allowed, locked not; the pump takes element 0 [code: `GasPump.cs` 196-224; data: `gasrespires`].
- **RCS intakes**: `Ship.RemoveGasMass` walks every RCS distributor's points whose name contains `GasInput`, looks up the point with `TIsRCSValidInput` (airtight, not a person, not a system object), and draws from every vessel found, not just the first [code: `Ship.cs` ~7600-7640]. `GetRCSRemain`, `GetRCSMax` and `GetRCSCans` use the same walk [code: `Ship.cs` 8136-8240].
- **The ship's oxygen count**: a pump counts as an oxygen pump if an installed `TIsRTAO2Installed` canister is on its `GasInput` tile [code: `Ship.cs` 4661-4680, `ShipStatus.GetO2UnderPump`].
- **The refuel kiosk**: the N2 row fills vessels on any installed air pump's `GasInput` point that pass `TIsValidRCSTankInstalled` (`IsVesselN2` and `IsInstalled`); the RCS row fills `GetRCSCans()`; the O2 row fills every installed `TIsRTAO2Installed` canister aboard, attached or not [code: `GUIStationRefuel.cs` 265-463 and 499-690].

### Where milestone 2 and 3 parts hook in [assumed: design, not built]

- A coupler or other fitting placed on a consumer's input tile must be the thing the lookup returns there, and must answer for the tanks behind it. Two ways:
  1. Make the fitting a vessel itself (airtight, a `GasContainer`, sitting on the input tile) and move gas between it and the tanks behind it each tick. The consumer then sees an ordinary vessel. This needs no patch on the lookup, but the fitting must stay the only airtight thing on that tile, since the order among several is undefined.
  2. Patch the callers: postfix `GasPump.GetA`/`GetB` (private; a postfix on the private method works) and the RCS walks so that when the thing found is one of our fittings, the result is replaced by the tank or tanks the fitting chooses. `GetCOsAtWorldCoords1` itself is called from many places (portals, conduits, rooms) and should not be patched broadly.
- Option 2 keeps the stock gas maths exact (no buffer volume) and is the recommendation, with the calls to patch listed above. The RCS walks take every vessel found, so a fitting there must remove itself from the list and add its tanks.
- The kiosk rows find vessels by the same points. Torchship's station fill (section 4) builds its own lists, and has one place (`StationFill.Attached`) where milestone 2 can add "what is behind this fitting".

### Hoses: one piece of equipment along a chosen path [code, data, assumed]

The author's rulings (workshop page `02-support-parts.md`, section Hose): each hose is one piece of equipment with two ends and a path the player chooses; it has a colour of its own; hoses cross each other, the later one drawn on top; a hose blocks other equipment from its tiles and is blocked by it; the player handles it only at its ends. Three lengths: short 1 to 5 tiles, medium 3 to 8, long 6 to 11. Hoses are **not** built like the stock power conduit (`ItmConduit00`, one 1×1 thing per tile whose picture is picked from its neighbours); an earlier version of this section recommended that and is withdrawn. What the game offers and lacks for the rulings:

- **A footprint that is not a fixed rectangle: not offered.** An item's footprint is a rectangle, `nCols` wide and `aSocketAdds.Length / nCols` high, read from its definition when the item is made [code: `Item.cs` 399-436]. The item keeps its own copies (`List<Loot> aSocketAdds`, `aSocketReqs`, `aSocketForbids`, and `nWidthInTiles`, `nHeightInTiles`, all public), the fit check walks those copies [code: `Item.cs` 895-930], and the ship applies the copies to the tiles [code: `Ship.cs` 4162-4180]. A tile whose req and forbid are both empty (`Blank`) is skipped by the fit check [code]. So two ways are open, neither tried:
  1. One item whose rectangle is the bounding box of its path, with the item's own lists rewritten after it is made: adds and forbids on the path's tiles, `Blank` elsewhere. Its picture would be drawn by Torchship along the path rather than stretched over the rectangle. The lists are rebuilt from the definition when the item is made again on load [code: same lines], so the path must be saved elsewhere and re-applied [assumed: that rewriting the lists after placement is safe was not checked].
  2. The hose item at one end, plus a hidden 1×1 helper on each tile of the path that only claims the tile, made and removed with the hose and never offered to the player. The picture is again drawn by Torchship. This is closer to stock code paths, at the cost of extra things in the save [assumed].
- **Blocking without blocking other hoses: offered by data.** A tile's conditions come from the socket-add lists of what stands on it, and a fit check fails on a forbidden condition [code: as above]. The stock lists are conditions: `TILFixtureAdds` gives `IsFixture`, `IsObstruction`; `TILObstruction` (the forbid of installed parts) is `IsFixture`, `IsFixtureExt`, `IsObstruction`, `IsItemTile`, `IsFloorFlex`; `TILItemForbids` (loose things) is `IsFixture`, `IsObstruction`, `IsItemTile` [data]. A hose that adds a new tile condition of its own (for example `IsTsHose`), with that condition added to `TILObstruction` at load, is then refused by every stock installed part, while a hose whose own forbids leave it out can cross other hoses [assumed: not built]. Whether loose things may be dropped on a hose (add it to `TILItemForbids` too, or not) is open. The conduit, for comparison, adds `TILPowerConduit` and forbids only `TILPowerConduitOff`, so it blocks nothing [data].
- **A colour per hose: not offered as a tint.** An item's material is made from its picture names and cached under them, with the textures `_MainTex`, `_BumpMap`, `_DmgTex` and the wear colour `_WearCol` [code: `DataHandler.GetMaterial` and `GetMaterialSheet`, ~3640-3700]; every item showing the same pictures shares one material. The per-item property block sets only overlay values [code: `Item.VisualizeOverlays`]. The placement grid's tiles do take a `_TintColor` [code: `Tile.cs` 319], but whether the item shader has any colour property was not checked [assumed: none]. The simple way is one definition per colour (the workshop's proposal: each length sold in a few colours, as separate stock), each naming its own picture names, with Torchship making those pictures at load by multiplying the neutral pieces by the colour, through the same picture hook the tanks' stand-ins use [ours: `Equipment.Picture`; the recolouring is not built].
- **Later hoses drawn on top: not offered.** An item flat on the floor stands at depth `-fZScale × 4` [code: `Item.GetZPos`], the same for every hose of one definition, so which of two crossing hoses is drawn on top is not set by the game [assumed: equal depth gives no fixed order]. Torchship would give each hose a small depth step by placement order and save that order with the hose [assumed].
- **A path the player draws: not offered.** Build mode places one item at the cursor, colouring the grid green or red tile by tile [code: `Item.cs` 895-965]; dragging draws a selection rectangle (a Vectrosity `VectorLine`) and selects or paints what is inside it [code: `CrewSim.cs` ~7230-7270]. There is no tile-by-tile path. Torchship would have to collect the path itself (click end, tiles, end, or drag along tiles) and can reuse the grid sprites (`TileUtils.NewGridSprite`, `Tile.SetColor`) for the preview [assumed].
- **Saving the path.** A saved thing carries its conditions and a fixed set of fields, none of them free text that would hold a path [code: `JsonCondOwnerSave.cs`]. Two places would: conditions defined for the purpose (a condition not in the game's data is dropped on load, section 1), or the save's own list of applied patches, `CrewSim.aPatchesApplied`, which Torchship already writes for the per-save drive choice [ours: `TorchSwitch.cs`]. Neither is built.
- **Ends only.** The ends are where the player acts. With either way above, the end items carry the actions, and the path tiles offer none [assumed].

The art manifest lists the hose as pieces for Torchship to lay along a path (end fitting, straight, corner, stub), drawn in neutral greys to be coloured.

## 3. Shop stock and loot lists

### How a list is read [code: `Loot.cs`]

- A list's `aCOs` (or `aLoots`) is an array of lines. Each line is a set of alternatives split on `|`; each alternative is `Name=chance x min-max`.
- Each line gets one random roll. The alternatives are tried in order, adding up their chances, and the first whose running total reaches the roll is taken; the rest of the line is skipped. An alternative placed after the line's chances already total 1 can never come up.
- So to add something to a shop, add a **new line** of its own, which gets its own roll. Appending an alternative to an existing line usually does nothing.
- The array is parsed when it is assigned (`ParseLootDef` in its setter). Assign a new array (`loot.aCOs = list.ToArray()`); changing the old array in place is not seen.

### Which lists are shops [data]

- A shop's stock list ends in `Inv`. The supply kiosks (`ItmSupplyKiosk*Inv`) and K-Leg's prospector (`ItmOKLGProspectorInv`) sell the stock loose canisters (`ItmRTAO2Loose=1.0x2-3`, `ItmRTAN2Loose=1.0x2-3`, `ItmRTACO2Loose=1.0x1-2`).
- The furnishings kiosks (`ItmFurnishingsKiosk*Inv`, `ItmOKLGFurnishingsKioskInv`) sell the big empty N2 tank (`ItmCanisterN2BigLooseEmpty=0.5x1`, a definition overlay on `ItmCanisterN2BigLoose`).
- Milestone 1 adds our small tanks (1×2, 1×3) to every list that sells a stock loose canister, and our large ones (2×2, 3×5) to every list that sells the big empty N2 tank, each as a new line [ours].

### Regions [code, data]

- The ATC regions are the stations with `bIsRegion` in `star_systems/star_system.json` (`aSpawnStations`), shown with what each orbits or stands on (`strNameParent`): OKLG (1036 Ganymed), EJDR (Luna), HQCH (Mercury), VNCA (Venus), MTRS (Mars), MHNG and MSUZ (Sol), MVOL (Deimos), BCER (Ceres), JFTS (Ganymede), JPTN (Europa), SVIR (Titan) [data]. BCRS and JATL have main-station lists but are not regions [data].
- `CollisionManager` picks the nearest region station within 0.0668 AU as `strATCClosest`, or the region station the ship is docked to [code: `CollisionManager.cs` 295-335].
- `TXT<region>SpawnStations` lists the stations in each region; `AIShipManager` reads them into a private dictionary [code: `AIShipManager.cs` 1545-1560].
- `AIShipManager.strATCLast` is the region the player is nearest (`CollisionManager.strATCClosest`) [code: `AIShipManager.cs` 799]. The refuel kiosk uses it to name its port [code: `GUIStationRefuel.cs` 267-273]. Torchship's regional prices use the kiosk's own station if it is a region, else `strATCLast`, else the station lists: `TXT<region>SpawnStations` first, then `TXT<region>MainStations` (EJDR and HQCH have only the latter) [ours: `StationFill.cs`, `RegionalPrices.Region`]. In 1.1.0.4 the game's data has no CO2 canister (`ItmRTACO2`) and no self-reference canister lists (`ItmRTAN2Dmg`), so Torchship's tanks refuse to load there and change nothing [data; offline test].

## 4. The refuel kiosk and station fill

- The kiosk's prices sit in a static `GUIStationRefuel.dictPrices`, set once by `SetPrices()` from `GasContainer.GetGasPrice` [code: `GUIStationRefuel.cs` 243-263]. Torchship sets the gas rows' entries again each time the kiosk lays out its rows, at the regional price [ours].
- Each row's on-board and capacity figures are in kilograms: capacity is `StatVolume × StatGasPressureMax / 0.008314 / StatGasTemp × molar mass`, on board is `StatGasPressure / StatGasPressureMax` of that [code].
- On submit the game checks the bill against the buyer's money, writes and pays the ledger lines from each row's `fTotal`, and then fills each row's vessels one after another, each to the top before the next [code: `GUIStationRefuel.cs` 499-690].
- Torchship's station fill [ours]:
  - Lays out the O2, N2 and RCS rows itself (after the game does), with the vessels it will fill.
  - On submit, before the game's fill, it fills those rows: attached vessels first, sharing the purchase in proportion to the room each has; then vessels marked for station fill. It then zeroes the rows' purchased amounts so the game's own loops add nothing; the rows' totals still bill.
  - Runs after Torchship's fuel buy-back and after Ad Aspera's station refuel prefix, so Ad Aspera's temperature settling sees our fills.
- Other mods' kiosk rows (Waterboy, Larder) add their own rows from an `Awake` postfix and bill them in `GetTotal` and `OnSubmit` [code in those mods]. New consumable rows in later milestones can follow that pattern.

## 5. Ship templates (milestone 4)

- Ship templates are JSON files in `data/ships/`, loaded into `DataHandler.dictShips` by name [code: `DataHandler.cs` 883, 3469-3477]. A mod can add one by putting a file in its own `data/ships/` folder [assumed from the mod loader's folder list, `DataHandler.cs` 910].
- Each template's `aItems` lists every part: `strName` (a definition name), `fX`, `fY` (its position in tiles; whether that is the centre of a multi-tile part is [assumed]), `fRotation`, `strID`, and optionally `strParentID`/`strSlotParentID` for things inside or slotted into others, and `aCondOverrides` to change a condition on that copy [code: `JsonItem.cs`; data].
- A template part whose definition is missing is skipped, as with a save [code: `Ship.cs` `CreatePart`]. So a template that uses our tanks loads without them where the tanks could not be made (1.1.0.4 data).
- Derelicts are chosen from ship lists in `loot`: `RandomDerelict`, `RandomDerelictSmall`, `RandomDerelictMedium`, `RandomDerelictBig`, and per region `RandomDerelictEJDR_GEO`, `RandomDerelictHQCH`, `RandomDerelictJFTS`, `RandomDerelictJPTN`, `RandomDerelictMSUZ`, `RandomDerelictMTRS_Phobos`, `RandomDerelictSVIR`, `RandomDerelictEarth`; K-Leg's ship broker sells from `RandomShipBrokerOKLG` [data]. Each is one line of many alternatives, so a new ship must take a share of the existing chances, or go in a new line, which would add a ship rather than replace one [code: section 3].
- To give a template ship full tanks, set the gas condition in `aCondOverrides`, or leave our installed forms' starting gas as it is: installed forms start full of their designated gas, loose forms start empty [ours].

## 6. Offline checks for the equipment [ours]

- `tools/torch-tests.sh` runs the pure checks, including `Torch/Tests/EquipmentModelTests.cs`: sizes, designations, footprints, the fill order (`FillPlan.Share`) and the price tables.
- `tools/torchship-tests.sh` reads the game's data with the game's own loader, makes the tanks with the built DLL (`Equipment.Make`, by reflection), runs the game's `Installables.Create` over every job, and checks what the game would get (`Tests/EquipmentTests.cs`, eight sections). Run it after `./build.sh`. `DATA=a:b` reads each kind of data from the first folder that has it; `EXPECT=refuse` checks that the tanks are refused cleanly on data they cannot be made from (1.1.0.4, with `conditions_simple` taken from 1.1.0.13 because the 1.1.0.4 copy lacks that folder).
- New parts in later milestones: add their names to the checks in sections 1 to 3 (forms, the stock-job safety sweep, jobs) and their pictures to section 7, which compares every picture the game will ask for with `art/ART-MANIFEST.json`.
