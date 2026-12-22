# Stage A: notes for the equipment builds

Working notes for the four milestones of stage A of Torchship's new equipment: what the game does where the new parts plug in, and how Torchship adds them. Written for whoever builds the next milestone in this checkout.

Each statement is marked:

- **[code]**: read in the game's code (decompiled 1.1.0.13, `~/modrefs/ostranauts-modrefs/decompile-1.1.0.13`). File and line numbers are for that build.
- **[data]**: read in the game's data (1.1.0.13).
- **[ours]**: what Torchship's own code does, built in milestone 1 (tanks), milestone 2 with the L-pump of milestone 3 (fittings, the pressure valve, the L-pump), milestone 4 (ship variations) and the hose build (section 9).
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
- Milestones 2 and 3 reuse the same builder (`Family` in `Equipment.cs`) from `Torch/Game/FittingParts.cs` [ours]:
  - Every floor fitting is copied from the stock N2 canister family, with its gas, airtightness and leak taken out, so it holds no gas and is no vessel. Couplers, priority couplers, the switching connector and the vent target are fixtures; the splitter and refiller are heads that a bottle stands on (their tiles add only `IsTsHeadTile`, which no canister forbids).
  - The pressure valve is copied from the stock N2 alarm family, loose and damaged forms only (it is never installed: it is fitted by an action, below).
  - The L-pump is copied from the stock air pump family (`ItmAirPump02Off`, `OnG`, `OffLoose`, `Dmg`, `DmgLoose`), once per hand. `Family` now takes the list of forms to copy and explicit socket lists; jobs whose start or result form was not made are skipped.
  - `Family.CopyAction` copies a stock interaction under our name (the L-pump's power switches, from `MSAirPump02OnAllow` and `OffAllow`).
  - Everything is made or nothing is: `FittingParts.Prepare` checks every name before `Equipment.Make` adds anything, and the tanks, fittings and L-pump are refused together (as on 1.1.0.4 data).

### Pictures [ours]

- A prefix on `DataHandler.LoadPNG(string, bool, bool)` answers for our picture names. In order it uses:
  1. A PNG of that name in `BepInEx/plugins/Torchship/` (so the author can drop in new art without a build).
  2. A PNG built into the DLL from `Torchship/res/`.
- There are no stock stand-ins any more: every picture every part names is in `res/`, and the offline check (section 6) fails if one is not built in. The pictures in `res/` that no part shows yet are the station-fill tag, the refiller's refused lamp and the tap overlays (`ItmTsFillTag`, `ItmTsRefillerRefused`, `ItmTsTapOpen`, `ItmTsTapShut`).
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

### How the fittings hook in [ours; read in code, not seen in a running game]

The design kept from the earlier note: patch the callers, not the lookup broadly, and keep the stock gas maths (no buffer vessel). As built, in `Torch/Game/Fittings.cs`:

- **One postfix on the lookup, live only inside a caller's frame.** `FittingLookup` is a postfix on `Ship.GetCOsAtWorldCoords1`. It does nothing unless one of these callers is on the stack (a "frame" on a thread-static stack, pushed by a prefix and popped by a finalizer in the same patch class, so a skipped original or an exception cannot unbalance it):
  - `GasPump.GetA` (the pump's intake: side Draw) and `GasPump.GetB` (its delivery: side Fill), the two swapped while the pump has `IsReverseOn`. A pump on a person (`IsHuman`) gets an inactive frame.
  - `GasPump.Respire2`, which looks up both points inline: the side is told by which point is asked (`strPtA` Draw, `strPtB` Fill, swapped in reverse). People breathing get an inactive frame.
  - `Ship.RemoveGasMass`, `GetRCSRemain`, `GetRCSMax`, `GetRCSCans`, `ShipStatus.GetO2UnderPump`: side Draw.
  - `StationFill.Attached` pushes `Fittings.Drawing` itself, so station fill counts what a consumer would draw from.
  Portals, conduits, rooms and every other caller of the lookup see the game's answer.
- **The answer: `Fittings.Answer(ship, vPos, ct, bAllowDocked, aOut, side)`.** It finds the tile of `vPos` (`GetTileIndexAtWorldCoords1`) on the ship and, when docked ships are allowed, on each docked ship, in a per-ship index of installed, undamaged fittings. The index is rebuilt once a second by `Fittings.Tick` (called from the plugin's `Update`) and built on first use; since 0.7.0 from a kept list of the ship's fittings, not a search of the whole ship (STAGE-B.md, "Cost"). Which are damaged, where they stand and what is under them is still read each time. Then:
  - On a fitting's **outlet tile** (point `TsOutlet`: couplers, priority couplers, switching connector), `aOut` loses its rooms and vessels (people standing there are kept at the end, so a suit's own lookups still find its wearer) and gets the vessels the fitting presents, in order, each only if it passes `ct`. The fitting seals the tile: no room air comes through it.
  - On a **vent target's** tile: if a vessel stands there, nothing changes. Otherwise a Fill lookup gets the exterior room beyond the wall (point `TsOutside`, two tiles north of the target before rotation; off the edge of the ship's grid, the ship's first void room), and a Draw lookup gets nothing.
  - On a **splitter's outlet tiles** (points `TsOut1`, `TsOut2`), when that outlet's tap is open, the vessel on the splitter's own tile (`TsSource`) is inserted before the first room in `aOut`, if it passes `ct` and is not there already. Nothing else in `aOut` changes. This is the "presenter" form, and the one a hose end should use (below).
  Damaged fittings are not indexed, so their tiles answer as stock.
- **What a fitting presents** (pure rules in `Torch/FittingModel.cs`, tested offline): a mixing coupler presents its open taps' bottles, fullest first when drawn from, emptiest first when filled; a priority coupler presents, when drawn from, every bottle in port order with the non-empty ones first (port 1 is drawn until empty, then port 2, then port 3), and nothing when filled; a switching connector presents the live side's bottle (`IsTsHandleA` or `IsTsHandleB`; SHUT presents nothing).
- **Finding the bottles: `Fittings.VesselAt(ship, pos)`.** The same lookup at the port's point with `Fittings.Inner` set, so the postfix stays out of it: the first thing with a `GasContainer` that is airtight and not a person, a room or a fitting, on the fitting's own ship. A fitting therefore never sees through another fitting: fittings do not chain.
- **Consumers then act as stock.** A pump takes element 0 (so it draws from the fullest open bottle of a mixing coupler, or the first non-empty bottle of a priority coupler); the RCS draw takes every vessel in order until satisfied; the RCS gauges dedupe; the O2 gauge postfix counts every presented vessel once per ship, and an input counts if any of its vessels holds oxygen.
- **Gas moved by Torchship** (mixing couplers, relief valves, the refiller) goes through `Fittings.Move(from, to, mols)` and `Fittings.Mix(vessels, share)`: the change is put in each `GasContainer.mapDGasMols`, the receiver's temperature is blended by moles into `fDGasTemp`, `GasChanged` is set and `GasContainer.Run()` is called on both, exactly as `GasPump.Pump` does [code: `GasPump.cs` 330-400]. With Ad Aspera loaded, its prefix on `GasContainer.Run` (`VesselThermalPatch`) then adds compression heating and expansion cooling for vessels standing in the world [code: `AdAspera.cs`]. Torchship calls nothing in Ad Aspera; without it the game's plain blend stands. A receiver with no `GasContainer` takes nothing; a void room takes the gas out of the game.
- **Once a second, by game time** (`Fittings.Step`): the bottles on a mixing coupler's open taps move `1 - exp(-dt / 1 s)` of the way to one pressure and one mixture; a port with no bottle has its tap shut (the page: "Taking a bottle off shuts its port"); a vessel with a relief valve (standing in the world, not carried) bleeds `1 - exp(-dt / 1 s)` of what is over its setting into its room, or overboard when it stands on a vent target against the hull, never into a higher outside pressure.
- **Pumps** (`FittingPumpLimits`, a prefix on `GasPump.Pump`): only the L-pump and pumps with a pressure valve fitted are asked. The pump is skipped for that step (status Idle) when its delivery is at or above 300 kPa (L-pump) or the regulator's setting, or its intake is below the intake valve's setting.

**For hoses** (written before the hose build; section 9 says what was built instead: no fitting kind, the ends presenting through `Hoses.Present` called from `Answer`): a hose end that presents a bottle at a distance should be a presenter exactly like a splitter outlet. Add the hose kind to `FittingParts.Kinds`; in `Fittings.Build`, add an entry in `ShipIndex.Presenters` keyed by the far end's tile index; in `Answer`'s presenter loop, take the source vessel with `VesselAt` at the near end's point instead of the splitter's `TsSource`, and skip it when the hose is disconnected. A hose between two bottles that equalises them, as the coupler does, calls `Fittings.Mix` on the pair from `Step`. Keep the rule that a fitting finds bottles only with `VesselAt` (never through another fitting or hose), which is what stops hose-to-hose chains.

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
  - "Attached" is what a consumer would draw from, found through `StationFill.Attached` inside a Draw frame (section 2): behind a mixing coupler, the bottles on open taps; behind a priority coupler, all three; behind a switching connector, the live side only; through a splitter's open outlet, its bottle. The L-pump counts as an air pump (its fitted forms carry `IsAirPump`).
  - Runs after Torchship's fuel buy-back and after Ad Aspera's station refuel prefix, so Ad Aspera's temperature settling sees our fills.
- Other mods' kiosk rows (Waterboy, Larder) add their own rows from an `Awake` postfix and bill them in `GetTotal` and `OnSubmit` [code in those mods]. New consumable rows in later milestones can follow that pattern.

## 5. Ship templates (milestone 4)

- Ship templates are JSON files in `data/ships/`, loaded into `DataHandler.dictShips` by name [code: `DataHandler.cs` 883, 3469-3477]. A mod can add one by putting a file in its own `data/ships/` folder [assumed from the mod loader's folder list, `DataHandler.cs` 910].
- Each template's `aItems` lists every part: `strName` (a definition name), `fX`, `fY` (its position in tiles; whether that is the centre of a multi-tile part is [assumed]), `fRotation`, `strID`, and optionally `strParentID`/`strSlotParentID` for things inside or slotted into others, and `aCondOverrides` to change a condition on that copy [code: `JsonItem.cs`; data].
- A template part whose definition is missing is skipped, as with a save [code: `Ship.cs` `CreatePart`]. So a template that uses our tanks loads without them where the tanks could not be made (1.1.0.4 data).
- Derelicts are chosen from ship lists in `loot`: `RandomDerelict`, `RandomDerelictSmall`, `RandomDerelictMedium`, `RandomDerelictBig`, and per region `RandomDerelictEJDR_GEO`, `RandomDerelictHQCH`, `RandomDerelictJFTS`, `RandomDerelictJPTN`, `RandomDerelictMSUZ`, `RandomDerelictMTRS_Phobos`, `RandomDerelictSVIR`, `RandomDerelictEarth`; K-Leg's ship broker sells from `RandomShipBrokerOKLG` [data]. Each is one line of many alternatives, so a new ship must take a share of the existing chances, or go in a new line, which would add a ship rather than replace one [code: section 3].
- To give a template ship full tanks, set the gas condition in `aCondOverrides`, or leave our installed forms' starting gas as it is: installed forms start full of their designated gas, loose forms start empty [ours].
- Placing milestone 2 and 3 parts in a template [ours; the template side assumed, as above]:
  - Installed names: `ItmTsCouplerCross`, `ItmTsCouplerBar`, `ItmTsPriorityCross`, `ItmTsPriorityBar`, `ItmTsSplitter`, `ItmTsSwitchConn` (handle at A; `ItmTsSwitchConnShut` and `ItmTsSwitchConnB` for the other positions), `ItmTsVentTarget`, `ItmTsRefiller`; the L-pump `ItmTsLPumpROff`/`ItmTsLPumpROnG` and `ItmTsLPumpLOff`/`ItmTsLPumpLOnG`. Loose and damaged forms add `Loose`, `Dmg`, `DmgLoose` (the L-pump: `OffLoose`, `Dmg`, `DmgLoose`). The loose pressure valve is `ItmTsPressureValveOffLoose`.
  - Where things go, before rotation (a tile is 16 units, +y north): the cross fittings take bottles on their west, north and east neighbours (ports 1, 2, 3) and feed a consumer whose input point is on their own tile; the switching connector takes A on the west and B on the east; the 3x1 bars take bottles on the three tiles north of them and feed the consumer's input on their middle tile; the splitter and refiller stand under a bottle, the splitter presenting it on the east (outlet 1) and south (outlet 2) tiles; the vent target stands on floor with the hull wall on its north side. The L-pump's wall tile is in the wall, the delivery tile beyond it, the two intakes in front (the right hand's foot to the east). Rotating a part rotates all of these.
  - Taps start shut. To open one, set `IsTsTapOpen1`, `IsTsTapOpen2` or `IsTsTapOpen3` to 1 in `aCondOverrides`. A tap on a port with no bottle is shut again within a second.
  - A pressure valve fitted to a canister or tank is a condition on that vessel, not a thing: `IsTsRelief<stop>` = 1, where the stop is one of `50kPa`, `100kPa`, `150kPa`, `200kPa`, `300kPa`, `1MPa`, `5MPa`, `10MPa`, `20MPa` (20.7 MPa), `41MPa` (41.4 MPa) or `Rating`. On an air pump or L-pump: `IsTsRegulator<stop>` (delivery) or `IsTsIntakeValve<stop>` (intake). One of each role at most. These conditions persist through damage, repair and designation.

## 6. Offline checks for the equipment [ours]

- `tools/torch-tests.sh` runs the pure checks, including `Torch/Tests/EquipmentModelTests.cs` (sizes, designations, footprints, the fill order `FillPlan.Share`, the price tables) `Torch/Tests/HoseModelTests.cs` (hose names, the path code and its save round trip, where a path may go, blocking and lifting, stacking, the drawn pieces, presenting and mixing, the tint) and `Torch/Tests/FittingModelTests.cs` (valve stops, relief, the L-pump ceiling, what a consumer sees through each fitting, mixing, a manoeuvre against the breathing reserve, the refiller, station fill through fittings, the fittings' layouts and figures).
- `tools/torchship-tests.sh` reads the game's data with the game's own loader, reweighs the stock gas vessels with Ad Aspera's own routine from its built DLL (`TankWeights.Definitions`), makes the tanks with the built DLL (`Equipment.Make`, by reflection), runs the game's `Installables.Create` over every job, and checks what the game would get (`Tests/EquipmentTests.cs`, sections 0 to 15; 0 is the dependency and the weights ours are held to, 9 to 12 are the fittings, the L-pump and the valve, 13 the hoses, 14 stage B's coolers and radiators, [STAGE-B.md](STAGE-B.md)). Run it after `./build.sh`. `DATA=a:b` reads each kind of data from the first folder that has it; `EXPECT=refuse` checks that the tanks are refused cleanly on data they cannot be made from (1.1.0.4, with `conditions_simple` taken from 1.1.0.13 because the 1.1.0.4 copy lacks that folder).
- New parts in later milestones: add their names to the checks in sections 9 and 10 (forms, the stock-job safety sweep, jobs, damage) the way the fittings are listed there; section 7 already compares every picture any `ItmTs` definition names with the built-in pictures and `art/ART-MANIFEST.json`.
- Not checked offline: anything that needs the running game (the lookup postfix, the frames, mixing and relief on real vessels, the pump limits, the actions' effects). Those rest on reading the code.

## 7. Milestone 2 and the L-pump: defaults chosen where the pages are silent [ours]

Each is a placeholder for the author to rule on; the figures are in `Torch/FittingModel.cs` (`Parts`) and printed by the offline check (section 12 of `Tests/EquipmentTests.cs`).

- **Masses and prices** of every fitting, the valve and the L-pump: placeholders (the pages say "not yet specified"). Fittings are kept below a Kang intake's $1,692; the vent target takes the stock Air Vent's 8 kg and $335; the valve the stock N2 alarm's 0.5 kg. Damaged parts sell at the stock canister's damaged share ($53 of $410). The L-pump is twice the stock air pump in mass, price and work (22 kg, $4,100, install 1,000).
- **Milestone 1's tank figures: two families, settled.** The author, 22 December 2026: "Fit the mass curves for the tanks to something sensible so that there is a discontinuity based on legacy origin." And on weights: "AdAspera is a dependency". The fitted numbers below still wait for their check. `TankSize.Origin` says which stock vessel a size grew from; it is given for each size, not worked out from the volume.
  - **Canister family (1x2, 1x3)**: from the stock canister (0.787 m3, $410, install 150, toughness 4 [data]; 230 kg in Ad Aspera's `TankWeights`, 115 kg in the game). Mass and price by volume (292 kg/m3), work and toughness by its square root.
  - **Bulk family (2x2, 3x5)**: from the stock tanks built into the deck. Mass by volume from the 7x7 N2 tank (`ItmCanisterN2Big`, 40.4 m3) as a vessel alone, 6,700 kg: 166 kg/m3. Price, install work and toughness by the power law through two stock tanks [data]: the D2O Short Tank (`ItmCanisterLH03`, 4.04 m3, $2,062, install 800, toughness 14) and the 7x7 ($6,542, 1,400, 40); exponents 0.501, 0.243 and 0.456. Rating does not enter that curve: the 7x7 D2O and helium tanks (500 kPa) have the same figures as the 7x7 N2 tank (41.4 MPa). The Cryo Reservoir (10.1 m3, 300 kg, $2,542, toughness 40) is off it and left out, as an insulated vessel.
  - The short tank is no guide to mass: it is rated 500 kPa, and Ad Aspera leaves the 500 kPa tanks at the game's weights.
  - Damaged price and repair work keep the canister's ratios to price ($53 of $410) and install (250 to 150; 450 for a damaged one) in both families: the stock bulk tanks have no damaged form and no repair [data].
  - Made: 1x2 511 kg, $912, install 224, toughness 6; 1x3 731 kg, $1,302, 267, 7; 2x2 647 kg, $2,026, 793, 14; 3x5 2,056 kg, $3,618, 1,051, 23. The 2x2 weighs less than the 1x3 and holds more: the step between the families is the point.
  - **The deck credit.** Ad Aspera gives its 7x7 tank 4,000 kg, not 6,700: about 2,700 kg (55 kg a tile over 49 tiles; a proposal, not yet checked by the author) comes off for the deck framing a built-in tank stands in for. The 2x2 and 3x5 stand on the deck, displace none and get none. A later 4x4 or 5x5 built under the floor would join the bulk family and take the credit for its own tiles; nothing is built for that yet.
  - One set of figures: they do not change if Ad Aspera's `TankWeights` setting is off. Its table names stock vessels only, so it never touches ours. The offline checks hold both anchors to its table (230, and 6,700 less 2,700).
  - A tank saved by an earlier test build takes the new figures only if nothing about it had changed when it was saved; otherwise it keeps its own mass and price [code: `CondOwner.GetJSONSave` writes "DEFAULT" in place of starting conditions that all still stand]. No such build has been installed.
- **Our tanks count as canisters when the game names and prices a room** (section 8). The author has not ruled on it. The other choice is to leave them out, which made a Bathroom of the Myna Long-haul Refit's engine room.
- **Work and toughness**: the stock N2 canister's for every floor fitting (install and uninstall 150, repair 250, toughness 4); the stock N2 alarm's for the valve.
- **L-pump power**: four times the stock air pump's, as its flow is: 1,094.4 W, 2,160 W in turbo. Its flow is the stock pump's turbo and normal modes times four: 154.4 L/s in turbo, 7.72 L/s otherwise, through two intakes of 3.86 L a step each.
- **Taps start shut**, on every coupler and the splitter.
- **Mixing and relief speed**: one second's time constant each.
- **Empty**: a bottle under 0.01 mol is empty to the priority coupler.
- **The refiller** has no booster (so no power): it fills only while the source is above the bottle's pressure, to the bottle's rating at most, and refuses a source under 99% oxygen with a log message (the refused-lamp picture is not shown).
- **The pressure valve** starts at RATING, is fitted and removed by an action on the vessel or pump (not through an inventory slot) and is not drawn while fitted. The relief, regulator and intake roles are separate actions.
- **Shops**: fittings and the valve wherever loose O2 or N2 canisters are sold (the supply kiosks and K-Leg's prospector); the L-pump wherever a stock list names a loose air pump (the supply kiosks and the Kang trader at San Diego name `ItmAirPump03OffLoose`, which 1.1.0.13 no longer defines). Chances per line are placeholders.
- **Not built**: the refiller's booster, the vent target's mass counter, tap overlays on the fittings' pictures, the priority coupler's per-port regulator settings (it simply empties each bottle, as ruled).

## 8. Milestone 4: ship variations, the register and K-Leg's counter [ours, with the game's side marked]

What was built, and what the hose build and later ship passes need from it. Section 5 above was written before this milestone; where it says [assumed], this section says what was found.

### What the game does with a ship template

- `DataHandler.dictShips` holds every template by `strName`. `DataHandler.GetShip` returns the stored object and `StarSystem.SpawnShip` spawns a copy made by `JsonShip.Clone` [code]. `Clone` deep-copies `aItems` (each `JsonItem.Clone`) but copies the `aRooms` array shallowly, sharing each `JsonRoom` with the original [code: `JsonShip.Clone`]. So a variation built from a clone must replace, not edit, any room whose value it changes, or it would change the stock template's room too. Torchship does this.
- Item positions are the part's centre: a 2-tile part sits on a half tile (`fX` 6.5 for a part across x 6 and 7) [data, and shown by the variation tool's placing, which uses the game's own footprint rules].
- A ship's value at a broker is the sum of its rooms' `roomValue` (times 3 with an O2 pump) [code: `Ship`]. A room's value is the sum of each part's base price times the room kind's value factor (`data/rooms`: Reactor 1.6, BridgeRoom 1.5, Airlock 1.5, Engineering 1.4, GasCargoRoom and CargoRoom 1.2, CargoRoomExterior 1.05, Blank 1) [code: `Room.CalculateRoomValue`; data]. A part's base price is its `StatBasePrice` (its mass if that is zero), more if pristine, less if damaged, plus the market value of the gas in it for a vessel [code: `CondOwner.GetBasePrice`, `GasContainer.GetGasPrice`, `GetGasMass`]. Which room a part counts in is the room of the tile at its centre [code]. Templates carry `roomValue` already worked out, so a variation must work its rooms' values out again; Torchship adds and subtracts each changed part's price times its room's factor, and where a room's kind changes it scales what was there by the new factor over the old.
- **Rooms are found again at full load** [code: `Ship.CreateRooms`]. A template's `aRooms` serves only its value and room list before that. Loaded in full, the game floods the rooms from the parts: tiles that are neither wall nor door, joined on four sides; open to space if any of them has no sealed floor or touches the edge of the grid; a door's opening goes to the first airtight room on its sides. A room's kind is the first of `data/rooms` by priority whose size, needed parts and forbidden parts match. So a variation that adds a bulkhead needs a new entry in `aRooms` with an id of its own, and no `Compartment` item. `tools/ship-variations.py` works rooms out the same way, and gets every stock room of the four base hulls exactly (tiles, order, kind, open or airtight) [shown by an offline test].
- **Torchship's own fitted tanks count as canisters for a room's kind** [ours; a default, listed in section 7]. The room kinds ask one test, `TIsCanister`, directly (the quarters and passenger rooms forbid it, the Gas Cargo Room wants six) and through `TIsRoomEngineering`. Nothing else in the game's data reads `TIsCanister` [data test], and its code never names it [code]. `Equipment.Make` adds a test of ours to it, `TIsTsCanisterInstalled`: any tank of ours, installed and not damaged, as `TIsRTAInstalled` takes the stock O2, N2 and CO2 canisters. No condition is added to a tank, so the any-gas tanks still do without `IsVessel01` and no stock job takes one as a part [data test].
  - Order matters. By the time our hook runs, `CondTrigger.PostInit` has given each test copies of the tests it asks, so `TIsRoomEngineering` is made again to take the changed one. The room kinds are parsed after the hook (`DataHandler.PostModLoadMainThread`, once `AllPostLoadAsync` is done) and take both as changed [code].
  - So the Myna Long-haul Refit's engine room and the Halberd Long-haul Refit's two side engine rooms, whose stock canister ours replaces, stay Engineering [shown by an offline test]. Before this the first was a Bathroom (it has a toilet and a sink) and the others Blank. The kind sets the room's name and value factor; its other uses in the game were not traced.
- A shallow ship's mass is the template's `fShallowMass` [code: `Ship.Mass`]. Stock values match neither the parts' total mass nor parts plus gas, so a variation changes it by the parts' mass difference only [ours; a placeholder]. The parts are weighed as the definitions stand once Ad Aspera has reweighed the stock gas vessels (a canister taken out is 230 kg). The template's own number is the game's and leaves that out, for a stock ship and its refit alike.
- Wrecks: a template drawn from a derelict list is spawned and broken in by `Ship.BreakIn`, which removes and damages parts at random and strips salvage [code]. So a variation's wreck is its own template in a wreck list; the game supplies the wear. Pilots' ships are spawned shallow and used ones damaged by a third [code: `DamageAllCOs(0.33)`].
- Ship lists keep ship names in `aCOs` lines (`"LB-77a=0.024x1|..."`); the setter parses them, so a changed list must be assigned again [code: `Loot.aCOs`]. One number is rolled per line and the picks are walked adding up chances; the first reached wins, so chances past 1 are never reached (K-Leg's broker list adds to 1.484) [code: `Loot.GetLootNames`; data].

### How Torchship builds them [ours]

- **The recipe** is `res/ship-variations.json`, built into the DLL. Each variation names its base template, its own name and model, a description, the parts to `remove` (name, `x`, `y`, `rot`, found exactly), `move` (the same, with `to`: x, y and turn; the part keeps its id, settings and contents, and one that holds another part is refused), `add` (name, place, turn, `conds`, which become `aCondOverrides`, and `panel`, laid over the part's Panel A settings with `@self` for its own id) and `set` (conditions on stock parts already there), and the lists it joins: `sold`, `flown` and `wrecks`, each `{list, share}` with the share a fraction of the base's own chance in that list. Walls, doors, floors and conduit are parts like any other, so a recipe takes them out, moves them and puts them in the same way. Its `shape` block is written by the tool: grid size and origin, a fingerprint of the rooms, a fingerprint of the base's parts in the areas the recipe touches, and in `after` the rooms that come out different: which base room it was (`from`; -1 for a new one), its kind and its tiles. The mod does not work rooms out itself; it writes these.
- **At load**, after the tanks and fittings are made (`Equipment.Define`, a postfix on `DataHandler.AllPostLoadAsync`'s inflections step), `ShipVariations.Define` stocks K-Leg's counter and then builds every variation from the player's own template. A variation is left out whole, with a log line, if its base is missing, its name is taken, the base's grid, rooms or parts where it is fitted differ from the `shape`, a part to remove or move is not exactly there or holds something, its `after` rooms do not fit the base, a part to add is not defined, a condition is unknown, or a list it joins is missing or does not name the base. If the tanks or fittings were not made (1.1.0.4), none is built. Nothing is added to a list until every variation has been built, and a list whose shares for one base would reach 1 is refused.
- **Names.** Template and model follow the stock refit pattern: `"<base model> <Job> Refit"` (the stock game's own refits are named like `Salamander Indie Retrofit`); the maker is the base's. New parts get IDs made from the variation's name and a counter (an MD5-based GUID), the same on every load. A spawned ship's parts get fresh IDs anyway [code: `Ship.InitShip`], so these matter only inside the template: they are unique there and none is a stock ID (checked offline).
- **Shares.** In each list a variation's pick goes right after its base's, and the base keeps `1 - sum of shares` of its chance, so the line's total and every other ship's chance are unchanged, including where the line adds past 1 (the base and its variations then sit where the base sat). The old-ship list (`RandomShipOld`), the special offers (`RandomShipBrokerSpecialOffer…`), the character-creation awards (`CGEnc…`) and the careers lists are never touched.
- **K-Leg's counter**: six lines appended to `ItmOKLGSupplyKioskInv`, which despite its name is the stock of the Scrap Kiosk (`ItmKioskSupplies02`); K-Leg's Supply Kiosk (`ItmKioskSupplies01`) uses `ItmSupplyKioskInv` and sells the working parts and hoses [data] (damaged tanks, fittings, valves and L-pumps, and a few working fittings). Chances are placeholders.

### The tool [ours]

- `tools/ship-variations.py` (needs `GAME`; reads the parts as the mod makes them from the folder `tools/torchship-tests.sh` writes):
  - `survey SHIP [--room KIND | --crop x0,y0,x1,y1]`: tile map, rooms, gas parts and their points, clear outer wall.
  - `fits SHIP PART... --near x,y [--radius N] [--remove NAME@x,y]`: every place a part fits by the game's rules (`Item.CheckFit` mirrored), with what a fitting there would feed. Use `--near=-1,-21` for negative numbers.
  - `check [NAME...] [--shape] [--compare DIR]`: builds each variation the way the mod does and checks it: shape, removals, `CheckFit` in order, no overlap, the rooms the parts make are exactly the ones the recipe expects and every room that was airtight still is, nothing on a door's opening, its frame or the step either side (a door's two end housings are allowed: the stock lock pumps stand there), no L-pump beside a surviving stock pump on the same lock and no collection canister left without its pump, nothing loose in the middle of a deck (each part put in or moved touches a wall, a stock machine or another part that does), nothing over a light or an alarm, everything that needs power on a live conduit and no stock part cut off from it, every added part within reach of a walkable tile the crew can reach from the helm (a stricter rule than the game's 2-tile reach), no stock part losing reach, each fitting having what it needs (a consumer on its outlet, a bottle on its ports and an open tap on a mixing coupler, no port that finds two vessels, oxygen under a refiller, an L-pump between two rooms), and mass and room values as the mod works them out. `--shape` writes the shape blocks after a recipe change. `--compare` checks the mod's own build matches (parts, places, settings, rooms, mass and value). `--expect-refused` with `--recipe` reads a file of deliberate mistakes and checks each is refused for the reasons it lists and no other. Pictures go to `out/ship-variations/`.
  - `register`: writes `ships/REGISTER.md` from `ships/register.json`, reading every figure again and stopping if one the text rests on has changed.
- `tools/torchship-tests.sh` runs `Tests/ShipTests.cs` after the equipment tests: the counter; every variation built from stock data, written out and read back through the game's own ship loader (`DataHandler.JsonToData`), found by `GetShip` and copied by `Clone`; every stock template byte for byte unchanged; every list's shares before and after from the game's own parsed picks; refusals (missing base, moved part, changed room, unknown part, missing list) leaving everything unchanged; and old saves (no stock file names a variation; no new ID is a stock ID). It then runs the tool's `check --compare` on the mod's own build, and `check --expect-refused` on `Tests/refused-variations.json`: nine layouts with mistakes, three of them refits as first drawn in 0.4.0.

### For the hose build

- A hose lets a tank stand away from what it feeds. In these variations every tank stands on or beside its intake because there is no hose; once hoses exist, a variation can put bulk tanks in a hold or on an open deck and run a hose to the intake. The LB-77a's jet intakes on its open deck and the CR-53b's reactor-room pump intakes (side by side, with free floor below) are the obvious first places.
- If hoses are placed in templates, add their names to the tool's per-fitting checks (`build` in `tools/ship-variations.py`: the section after "every fitting has what it needs") and to `Tests/ShipTests.cs` section 2's placement checks, and give each hose's end tiles the same "no port finds two vessels" check the couplers get: big under-floor tanks (the Myna's 7x7 helium tank lies under both its jet intakes) make a port ambiguous.
- A recipe can already carry any condition on an added part (`conds`) and on a stock part (`set`), so a hose's length or end positions can be conditions if that is how hoses store them.

### For later ship passes

- Add a variation: survey the hull, find places with `fits`, write the recipe entry, run `check --shape` until it passes, look at the picture, rebuild and run `tools/torchship-tests.sh`. Add the hull to `ships/register.json` if it is new, then run `register`.
- Shares per list for one base must add to less than 1. The base list must name the base hull directly; a variation cannot join a list its base is not in.
- Rules for a layout, which the tool's check holds a recipe to: the L-pump does the stock lock pump's job, so it replaces that pump and its collection canister and never stands beside it; nothing goes across a door or its frame; nothing stands loose in the middle of a deck.
- Not built: hull variations (stretched or wider hulls; a working Salamander tanker); RF-72m and Salamander operating variations; the thrust axis in the register; variations at the other two general brokers (`RandomShipBrokerBCER`, Port Mojave, and `RandomShipBrokerBCRS`).

### Defaults chosen where the pages are silent [ours; placeholders for the author]

- Every share: 0.2 to 0.34 of the base's chance in a list (so the stock hull stays the commoner). Every counter chance.
- No setting for the variations, following the ruling that equipment has no off switch.
- An L-pump put in a refit is linked to itself and starts off, worked by hand from its panel, as the Myna's and the Halberd's own lock pumps are. The LB-77a's and the CR-53b's stock lock pumps were linked to the lock's O2 alarm, set to refill the lock, and off.
- Shallow mass changes by the parts' mass difference only; room values by the parts' prices times the room factor.
- The wreck of a variation is the game's own break-in of its template; no extra wear or missing parts are scripted.
- Sold only through K-Leg's broker list (which most stations' brokers draw on), not the other two general broker lists.
- Halberd variations wreck at K-Leg's band (`RandomDerelictBig`) because that is the Halberd's only wreck list besides the old-ship list; that band is also drawn by the tow tug's draw (`RandomShip`), so they count as old K-Leg wrecks.
- Tanks added in a template start full of their designated gas (their installed forms' starting gas); empty "any gas" tanks start empty.

## 9. Hoses: what was built [ours, with the game's side marked]

How a hose is made, laid, kept, drawn and checked (Torchship 0.5.0). Nothing here was seen in a running game. "Pure test" means `tools/torch-tests.sh` (`Torch/Tests/HoseModelTests.cs`); "data test" means `tools/torchship-tests.sh` (section 13 of `Tests/EquipmentTests.cs`). The ways sketched under "Hoses" in section 5 were not used: no footprint is rewritten and no helper items are placed.

### What a hose is

- One item, the hose's first end (A), copied from the stock N2 canister family as the fittings are, with its gas, airtightness, leak, `IsSolid` and `IsCumbersome` taken out [data test]. 72 definitions: three lengths, six colours, the canister's four forms: `ItmTsHose<Length><Colour>` (laid), `...Loose` (the coil), `...Dmg`, `...DmgLoose`. The laid form is a 1x1 head with the splitter's place rules, so it stands on free floor or under a bottle [data test].
- The path to the second end (B) is one number, the condition `StatTsHosePath`: a leading 1, then two bits a step (east 0, north 1, west 2, south 3), relative to the item's rotation, so it turns and moves with the item [pure test]. `StatTsHoseOrder` is the order it was laid in, for stacking. Both are defined at load: saved with the item, not removed on load, carried through every mode switch (`bPersists`), hidden, and unclamped (`fClampMax` 0 is no ceiling [code: `Condition.cs` 115]) [data test]. An eleven-step path stays below 2^24, so the number is exact; the round trip through the save's text form passes in four cultures [pure test].
- A saved thing is rebuilt from its saved conditions, not its starting ones [code: `CondOwner.cs` 2203-2240], so a reloaded hose has its path [code; not seen in play].
- `IsTsHoseLaid` marks a laid hose (fitted, damaged or its placeholder); `IsTsHose` every hose form; `IsTsHose<Length><Colour>` stands in for the canister's marks in the copied jobs and tests.

### Laying [code for the game's side; untested in play]

- Build mode places one part on mouse-up through `CrewSim.PaintPos`, or `PaintBounds` after a drag of more than 16 pixels [code: `CrewSim.cs` 7245-7325]. Torchship's prefix on `PaintPos`, for a hose cursor only, takes each click as a point. The first is end A, checked by the game's `CheckFit` and the hose rules. A click in line with the last point adds the run between. A click on an earlier point cuts the path back to it. A click on the last point finishes. A drag becomes a click where the mouse was let go.
- Finishing turns the cursor so its fitting faces the path (setting `Item.fLastRotation` turns the item by quarter turns [code: `Item.cs` 189-200, 976]), puts the path and order on it, moves the click to end A, and lets `PaintPos` carry on. The game makes the placeholder from the cursor, at the cursor's rotation [code: `DataHandler.GetCOPlaceholder` 2508-2550]; a postfix copies the path onto it. If the game refuses the placement, the cursor's path is cleared and laying goes on.
- The install turns the placeholder into the fitted hose with `CondOwner.ModeSwitch`, which copies persisting conditions from the coil it uses up, not from the placeholder [code: `CondOwner.cs` 7612-7640]. A prefix and postfix on `ModeSwitch` carry the path from the old form to the new, and clear it on a coil. In the ship editor (no install job) the cursor itself is added, path and all [code: `PaintPos`].
- While laying, a ghost of the path so far and the run to the cursor is drawn with the game's placeholder quad. The cursor's grid tile turns red where the next run cannot go, as the game's own fit check marks tiles [code: `Item.CheckFit` 893-965], and a refused click logs the reason to the selected crew member. Right-click (`SetPartCursor(null)`) or ending the job drops the path.
- The fit check's grid runs row by row from the top left, index `row × (width + 2) + column` over the footprint and its border [code: `Item.cs` 893-905]; section 1 had this as assumed.

### Where it may go [pure test]

- `HoseModel.Check`: a length within the part's limits; no tile twice; every tile floor in the first end's room, with no wall, door (`IsPortal`) or docking clamp (`IsDockSys`); each end on free floor or under a bottle, clear of fitting heads, vent targets and other hoses; each tile between clear of anything fixed (`IsFixture`, `IsObstruction`), bottles, heads, vent targets and other hoses' ends, though it may cross another hose's middle; not both ends under one bottle.

### What a laid hose blocks [pure test for the rule; code for the hook]

- Nothing is written to the tiles. Which tiles a hose takes up is worked out from its item's position, rotation and path when asked; the list of hoses is rebuilt once a second, whenever a hose changes form, and whenever a listed hose is gone (since 0.7.0 from a kept list, as the fittings'). So lifting or destroying a hose frees all its tiles at once, and no tile can stay blocked [pure test: "lifting clears every tile"].
- A postfix on `Item.CheckFit` refuses equipment (a part whose footprint adds anything but loose-item tiles) on a hose's middle tiles, and anything but a vessel on its end tiles, marking those tiles red as the game does. Loose things are not refused. `CheckFit` is not called for parts loading with a ship [code: its callers, section 5], so a hose never pushes out anything already there.
- Not blocked: taking up a floor tile under a hose.

### What it does [code for the hook; pure test for the rules]

- Each end presents the bottle under the other end on its own tile, inserted before the room in `Fittings.Answer`, as a splitter's outlet is (`Hoses.Present`). So every consumer behind the lookup postfix (section 2), and station fill's attached count, see it. Placeholders and damaged hoses present nothing.
- Two bottles on one working hose share their gas once a second through `Fittings.Mix`, with the mixing coupler's one-second time constant [pure test: mixing].
- Fittings find bottles with `VesselAt` only, so a fitting's port does not see through a hose. That keeps hose-to-hose chains out, and also keeps a hose from feeding a coupler's port.

### Drawing and selecting [ours; untested in play]

- A hose's path is drawn as child quads of its item, from the art's grey pieces tinted per colour at load (`Equipment.Picture`, `HoseModel.Tint`): a straight or a bend on each middle tile; at the ends a stub, a collar band and, at B, the fitting. The children move, turn and are destroyed with the item. A placeholder's path uses the game's placeholder quad.
- Stacking: each hose's middle pieces sit a small depth step apart by laid order (`HoseModel.Depth`: from 0.011, at most 0.0005 apart), so the later hose is nearer the camera; the ends sit above every middle. Whether the game's item shader honours that depth when two quads overlap was not checked [assumed].
- A postfix on `CrewSim.GetMouseOverCO` adds the hose when the mouse is over its far end, for the game's scene lookups only (layer masks naming `Default`) [code: its callers]. The crew still walk to end A to work on it.

### If something is missing

- The hoses are made at load only if Torchship's patches on `Item.CheckFit`, `CrewSim.PaintPos`, `PaintBounds`, `SetPartCursor`, `FinishPaintingJob`, `DataHandler.GetCOPlaceholder` and `CondOwner.ModeSwitch` are all in place (`Hoses.Missing`); otherwise the log says which and no hose exists. On 1.1.0.4 they are left out with the tanks [data test: `EXPECT=refuse`].
- A laid hose with no readable path (one spawned from the console, say) is logged once, blocks and presents nothing, and can be uninstalled for its coil.

### Defaults chosen where the pages are silent [ours; placeholders for the author]

- Mass 2, 3.5 and 5 kg and price $60, $95 and $130 for short, medium and long; damaged at the canister's share ($53 of $410). Work and toughness the canister's (install and uninstall 150, repair 250, toughness 4).
- The six colours on the art review sheet: safety orange, blue, yellow, green, red, charcoal.
- Sold coiled wherever the fittings are: one line a length, each colour at 0.05.
- Laid by successive clicks, the fallback the build allowed; a path dragged tile by tile is not built.
- Loose things may lie on a hose. Either end may be bare floor.
- Not built: hoses in the ship variations; an end, when selected, lighting its run and the bottle it reaches; a shadow where hoses cross; fittings reaching through hoses; stopping the floor being taken up under a hose. The delivered loose-end pictures (`ItmTsHoseEndLoose`, `ItmTsHoseEndDmgLoose`, `ItmTsHoseEndLoosen`) are built in but unused, since the coil is the loose form.
