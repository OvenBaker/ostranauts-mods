# Ostranauts mods by BadMojo

Three BepInEx mods for [Ostranauts](https://store.steampowered.com/app/1022980/Ostranauts/), built against game version 1.1.0.7. They also run on 1.1.0.4.

| Mod | Version | What it does |
|---|---|---|
| [Signals](Signals/) | 0.7.6 | Tunable O2, N2 and CO2 alarms and a tunable thermostat, on a small control plate beside each panel. Pumps, heaters and coolers choose what they listen for, and alarms, nav and airlocks feed the Signal Box. |
| [Quartermaster](Quartermaster/) | 0.4.7 | Tell a container what to hold; crew on Haul duty keep it stocked from loose items. Order parts for your builds cut out of a docked wreck. See a container's contents by pointing at it. |
| [Mess Him Up](MessHimUp/) | 0.1.0, untested | One command hands a fight to your crew member, who attacks on their own until the target is down. Not on the Workshop yet. |
| [Waterboy](Waterboy/) | 0.3.0, untested | Buy water for sinks, flasks and bottles at the station resupply kiosk. Not on the Workshop yet. |
| [Tinker & Tailor](TinkerTailor/) | 0.11.15, partly tested | Paint symbols, typed lettering and your own logo onto your deck. Sew your ship's patch onto uniforms and mend bags with a portable stitcher. |
| [Fender](Fender/) | 0.4.0, partly tested | Ship collisions done properly: tested on hull outlines, not circles; damage where the hulls met, by closing speed; grace for ships undocking from you; results held to the ships' masses. Not on the Workshop yet. |
| [Ad Aspera Per Ostra](AdAspera/) | 0.12.0 | Realistic gas, heat and sunlight: room-to-room air flow, compression heating, hull heat loss, sunlight with shadows and eclipses, heaters and coolers that obey physics, equipment that warms its room, antennas that use only the power they need, and batteries that can overheat. |
| [Torchship](Torchship/) | 0.1.0, not released | A fusion drive with four fixed firing rates whose thrust and economy come from the feeders, laser heads and cooling pumps fitted. Fuel has weight. Split out of Ad Aspera in December 2026. Not on the Workshop yet. |

All are code only and safe to add to or remove from an existing save, with one exception: Quartermaster makes a loose form of the Primary Exterior Airlock, so install any loose one before removing that mod.

## Documentation

For players:

- [Ad Aspera Per Ostra guide](AdAspera/README.md): what changes, how to see it, every setting.
- [Signals guide](Signals/README.md).
- [Quartermaster guide](Quartermaster/README.md).
- Changelogs: [Ad Aspera](AdAspera/CHANGELOG.md), [Signals](Signals/CHANGELOG.md), [Quartermaster](Quartermaster/CHANGELOG.md).

For anyone curious about the reasoning, or maintaining the mods:

- [How the stock game behaves](AdAspera/docs/STOCK-1.1.0.4.md): a record of the unmodded game's rules in the areas these mods touch, from its code, its data and measurement. This is the baseline.
- [Ad Aspera design notes](AdAspera/docs/DESIGN.md) and [Signals design notes](Signals/DESIGN.md): what each change replaces, why, and how its numbers were chosen.
- [What to check when the game updates](AdAspera/docs/GAME-UPDATES.md): every hook into the game, and the signs that the game has caught up with a change so it can be retired.
- [Ideas for later](AdAspera/ROADMAP.md).
- [Releasing](RELEASING.md): how a version gets to the Workshop and to GitHub.

## Fixes to bugs that are not ours

Some of what these mods do is put right a fault in the game, or in another mod. Each is listed here with the version the fault was seen in, so it can be checked again when that version moves on, and retired once the fault is gone.

| Fix | In | Fault seen in | How to recheck |
|---|---|---|---|
| Tracking Mode loses its target when the nav map looks ahead in time | Logbook 0.2.0, `TrackingLookAhead` | Game 1.1.0.4; still there in 1.1.0.7 | Turn the setting off, track a ship or station, run the map forward. If it stays centred, the game has fixed it |
| Water Recycler draws its full 5.8 kW with nothing to treat | Ad Aspera 0.12.0 | Ship's Water 0.16.13; still so with game 1.1.0.7 | Watch the recycler's draw with an empty waste tank and Ad Aspera's equipment heat off. If it falls by itself, retire the rule |
| Crew cannot pay for, or be sponsored for, medical kiosk treatment: the price is checked against their own money | Able Spacer 0.10.3, `CaptainPaysMedical` | Game 1.1.0.4; still there in 1.1.0.7 | Turn the setting off, have a crew member with a chronic ailment use a medical kiosk while the captain has $250,000. If the removal option appears and the captain is charged, retire the rule |
| The game's own idle choice (made in the person's own turn) keeps picking study (`ACTStudySkill...`) for someone it will then refuse at the terminal or book for want of meaning or contact (`ACTStudySkillDenyMeaning`, `ACTStudySkillDenyContact`), and picks it again a minute later, so crew in Ennui with no work go from terminal to TV to a walk and back without settling | Able Spacer 0.11.12, `Duties/SkipRefusedStudy` | Game 1.1.0.13 | Turn the setting off and leave a crew member on auto-task with no work, low on meaning, a terminal free. If the game no longer sends them to study only to refuse them with "Wants Meaning", retire the setting |
| Anything on an orbit (planets, stations, a coasting ship) reports a velocity measured over the last second and refreshed only every 1.5 s, several m/s out near a planet | Ad Aspera 0.12.5, `Orbits/FreshVelocity` | Game 1.1.0.4; still there in 1.1.0.7 | Run `tools/orbit-tests.sh` against the new game: its "stock max" column is the game's error. If it is near zero, retire the setting |
| The orbit fitted to a coasting ship uses the true gravitational constant; ships are pulled by the game's own figure, 1.6% weaker (`StarSystem.fGravAccelConstant`, a float denormal) | Ad Aspera 0.12.5, `Orbits/ConsistentGravity` | Game 1.1.0.4; still there in 1.1.0.7, which also fits orbits to every free coasting ship for a super fast-forward | Run `tools/orbit-tests.sh`: if the game's gravity figure is no longer 1.59% under the true constant, or the orbit fit no longer holds the constant, retire the setting |
| A ship leaving an orbit (thrusting after coasting, undocking from a station) takes that stale velocity | Ad Aspera 0.12.5, `Orbits/CleanRelease` | Game 1.1.0.4; still there in 1.1.0.7, also for every ship let go at the end of a super fast-forward | Retire with `FreshVelocity` |
| A docked group coming off an orbit (1.1.0.7 holds a docked group on one orbit through an anchor point and gives every ship the anchor's velocity) takes the anchor's stale velocity | Ad Aspera 0.12.7, `Orbits/CleanRelease` | Game 1.1.0.7 | Retire with `FreshVelocity` |
| A free-flying ship is pulled by one body but not carried along with that body's own motion round the sun (and a moon's round its planet), as stations and everything else on rails near it are, so near a body it is pushed steadily off them: about 6 mm/s² near Earth, 11 near Venus, 25 near Titan, 110 near Ganymede | Ad Aspera 0.12.8, `Orbits/CarriedGravity` | Game 1.1.0.4; still there in 1.1.0.7 | Read `StarSystem.UpdateShip` in the new game: if a free ship gets more than its strongest body's pull (the body's own acceleration, or every body's pull), retire the setting |
| A free-flying ship is stepped with one pull held fixed for the whole frame, taken from its start place to where the body will be at the frame's end (bodies move first): first order, so at 16x a ship alongside a station in low orbit drifts about 200 km an hour off it | Ad Aspera 0.12.9, `Orbits/AccurateStep` | Game 1.1.0.4; still there in 1.1.0.7 | Read `StarSystem.Update`, `UpdateShip` and `ShipSitu.TimeAdvance` in the new game: if bodies are no longer moved before ships, or a free ship's pull is taken more than once a step (sub-steps or a midpoint), retire the setting; `tools/orbit-tests.sh`'s co-orbit table ("0.12.8" column at 16x) shows the game's error |
| The nav station's hold-station autopilot sets the ship's velocity to the target's directly on one axis (no thrust, no gas), does nothing within about 1.5 m/s, and never holds position, so the ship wanders | Ad Aspera 0.12.6, `Orbits/HoldStation` | Game 1.1.0.4; still there in 1.1.0.7 | Read `HoldStationAutoPilot.RunCommand` in the new game: if it no longer writes `vVelX`/`vVelY` and holds position, retire the setting |
| New scavengers are moved from beside their station to a random spot 70 to 870 km away, keeping the station's velocity; round a Venus cloud station that can be far above the air, where a ship on lift rotors alone (no thrusters, such as the Sundancer) just falls | Ad Aspera 0.12.10, `Traffic/RotorShipsStayInAir` | Game 1.1.0.7; the code is the same in 1.1.0.4 | Read `AIShipManager.SpawnScavs` and `SpawnAI(AIType, double, double, bool)` in the new game: if the spot is no longer overwritten, or is checked against what the ship can fly on, retire the launch check (`RotorLaunchPatch`) |
| A scavenger on lift rotors alone in the air accepts any job: `TargetNewIfNone.GenerateNavData` refuses an in-air plot only to a ship without rotors, `GetNeededFuel` answers with its gas, and `ScavPilot.GetTarget`'s fuel check never refuses a ship with no thrusters (it compares NaN). It flies up to the orbital station or its derelicts and is stranded there, then given up with its pilot | Ad Aspera 0.12.10, `Traffic/RotorShipsStayInAir` | Game 1.1.0.7 (log: Sundancer "Could not find a valid target, unregistering" after reaching orbit, later "Marking ship as stale"); the code is the same in 1.1.0.4 | Read `TargetNewIfNone.GenerateNavData` and `GetNeededFuel` in the new game: if a rotor ship's target is checked for air, retire the job check (`RotorPlotPatch`, `RotorFuelPatch`) |
| AI hand-flying (`AIShipManager.AIIntercept2`, behind leaving a station, evasion and flying at a target off a plotted course) works only from the RCS thrusters (`RCSAccelMax`, in RCS mode), so a ship on rotors alone gets no thrust and falls even in thick air; and `Ship.CurrentRotorEfficiency` reads 0 for a ship with no rooms (every AI ship not loaded near the player) | Ad Aspera 0.12.10, `Traffic/RotorHandFlying` | Game 1.1.0.7; the code is the same in 1.1.0.4 | Read `AIIntercept2` and `Ship.CurrentRotorEfficiency` in the new game: if the first uses rotors and the second reads the outside air without rooms, retire the setting; `tools/orbit-tests.sh traffic` checks the mod's law is still the game's |
| An AI ship that docks at a station and leaves play (`CrewSim.DockAndDespawn`) is hidden but never held: `StarSystem.UpdateShip` keeps stepping it under gravity, so beside a station in the air or on the ground it falls through the planet and is flung out (saves show hidden ships inside Venus and leaving at up to 1,216 km/s) | Ad Aspera 0.12.10, `Traffic/ParkedShips` | Game 1.1.0.7, in saves from before Ad Aspera touched ship motion; the code is the same in 1.1.0.4 | Read `CrewSim.DockAndDespawn` and `StarSystem.UpdateShip` in the new game: if a hidden ship with `strAIDespawnedAt` set is docked, held or no longer stepped, retire the setting |
| After the game's own suit-up for an airlock (`WorkManager.HandleSuitRequirement`, pledge `AIEquipSpaceSuitAndHelmet`), the pledge (`PledgeWearSuit.Do`) hands the job to `WorkManager.ClaimTaskDirect`, which builds a second task for it; `AddTask` refuses that as a copy of the one still listed, so the reasons left on the job from the check before the helmet went on are written to the action log as a refusal ("Unable to comply. Cannot reach ... cannot open airlock without space helmet.") and the job is marked red, though the next search, helmet on, gives them the job | Able Spacer 0.11.16, `Outfits/AirlockSuitUp` | Game 1.1.0.13; the code is the same in 1.1.0.4 and 1.1.0.7 | Read `PledgeWearSuit.Do`, `WorkManager.ClaimTaskDirect` and `AddTask` in the new game: if the hand-back no longer makes a second task, or the stale reasons are no longer logged, retire the hand-back skip (`SuitUpHandBack`) |
| An EVA suit's CO2 scrubber (`HelmetCO2`, `HelmetCO2Contam`, run by `GasPump.Respire2`) has to hand what it takes from the helmet to something airtight where the wearer stands, else the compartment there; its last resort, the suit's own contents through `CondOwner.GetCOsEarlyOut`, always comes back empty (`CondOwnerVisitorEarlyOut` keeps what it finds and never hands it on), so wherever no compartment is found the scrubber stops altogether and the helmet fills with the wearer's breath | Ad Aspera 0.12.11, `Crew/SuitScrubber` | Game 1.1.0.13 (mining an asteroid: helmet CO2 1.19 kPa and rising 0.18 kPa in 41 s with the suit on and powered); the code is the same in 1.1.0.4 and 1.1.0.7 | Run `tools/orbit-tests.sh scrubber` and read `GasPump.Respire2` in the new game: if the scrubber no longer needs somewhere to put what it takes, retire the setting. If only `GetCOsEarlyOut` is mended (the test fails), the game would put the CO2 in the suit's O2 bottle: keep the setting |
| A haul job let go part-way through a trip (an order, an emergency, sleep) comes back as a plain pick-up, because the game rewrites each job of a trip to `PickupItemStack` (`CondOwner.HandleHaulTask`) and `WorkManager.UnclaimTask` puts it back as it is; the next crew member picks the thing up and keeps it, with no drop. Saved games keep such jobs | Quartermaster 0.5.0, `Hauling/KeepHaulJobs` | Game 1.1.0.4 and 1.1.0.13 (read in code) | Turn the setting off, give a hauler an order while they carry a trip's second item, and look at that item's job in the PDA. If it is still a Haul, retire the setting |
| The game's capacity check for a haul trip (`CondOwner.CanTakeItemsSimulated`, behind `WorkManager.CollectBatchHaulTasks`) counts free hands and free bag squares, not where each pick-up really goes: a draggable second thing makes the crew member drop what they drag (`Slots.SlotItem` swaps the drag slot), a two-square item is counted into a bag with one square free, and a stack can join one the hauler already carries | Quartermaster 0.5.0, `Hauling/Planner` | Game 1.1.0.4 and 1.1.0.13 (read in code; the model of the real fill order is checked against the game's own slot routines by `tools/quartermaster-tests.sh`) | Turn the planner off and haul three kinds of ore with an empty right hand and an empty drag slot. If nothing is dropped, the game has fixed it |
| A haul trip's drops ignore the tile the game chose for each item: `DropItemStack` puts each stack down where the hauler stands (`CondOwner.DropCO` round the hauler, widening to 8 tiles and out of the zone when that is full), so items land on each other's tiles or outside the stockpile | Quartermaster 0.5.0, `Hauling/Planner` | Game 1.1.0.4 and 1.1.0.13 (read in code) | Turn the planner off and haul eight things to a nearly full stockpile. If each lands on its own tile in the zone, retire the drop steering |
| A failed pick-up completes its haul job: the job's action is rewritten to `PickupItemStack`, and the main action's `CompleteTask` runs before the reply that hands the item over (`Interaction.ApplyChain`), so a hand-over with no room ("No room in inventory", the item back on the floor) still removes the job, and the item waits for the next scan | Quartermaster 0.5.0, `Hauling/Planner` | Game 1.1.0.4 and 1.1.0.13 (read in code) | Turn the planner off and send a crew member with a tool in each hand and no bag to haul a cargo web. If the job stays on the list after "No room in inventory", the game has fixed it |
| Before any walk to a job the game picks one place to stand (`Pathfinder.GetClosestWalkableDestination`): walked out from the target, it skips every tile in a room that is not the crew member's own and has no door unless both rooms are open to space (`RoomIsReachable`), takes the first place found (nearest in a straight line) and tries only that one (`GetPath`, `GetPathAsync`: `Candidates[0]`). An asteroid has no doors, so for anyone inside the ship there is no place by a rock face and the job goes red, "Cannot reach Dark Regolith"; a place found can also be one that cannot be walked to | Quartermaster 0.5.1, `Mining/OtherSides` | Game 1.1.0.13 (author's crew on asteroid C655g-LS4R; read in code); the code is the same in 1.1.0.4 and 1.1.0.7 | Turn the setting off, mark a rock face on a moored asteroid for mining with a crew member on auto-task inside the ship and the EVA kit to hand. If the job no longer goes red with "Cannot reach", retire the setting; or read `Pathfinder.RoomIsReachable` in the new game: if outer rooms of docked ships count as reachable from inside, it is gone |

When a new fix of this kind goes in, it gets a row here in the same change.

## Stock quirks we know about and are not fixing

- **Gravity switches bodies with a step.** A free-flying ship is pulled only by whichever body pulls it hardest. Where the Sun's pull overtakes a planet's (about 260,000 km from Earth) the pull suddenly changes from one moment to the next. Both pulls are about 6 mm/s² there, so in the game as it is the jump is anything up to about 12 mm/s² (0.0012 g), less the more nearly the two point the same way. With Ad Aspera's `CarriedGravity` on, a ship near the planet is carried along with the planet's own fall round the Sun, which is almost exactly the Sun's pull there, so on crossing the line what changes is just the planet's own pull switching off: about 6 mm/s² (5.7 to 5.8 near Earth) whichever way the ship crosses. It is a jump in pull, not in speed or position, it happens far from anything you would dock with, and a ship flying a plotted course follows its plot and never feels it. Not worth the processing and patching to remove. Seen in 1.1.0.4 and 1.1.0.7.

The game will change. Some of what these mods do will clash with new mechanisms or balance, and they will be adjusted to fit. The hope is that one day none of it is needed.

## Installing

You need **BepInEx 5** (x64) installed in the Ostranauts game folder. Then either:

- **Steam Workshop:** subscribe to [Ad Aspera Per Ostra](https://steamcommunity.com/sharedfiles/filedetails/?id=3851671729), [Signals](https://steamcommunity.com/sharedfiles/filedetails/?id=3851670668) [Quartermaster](https://steamcommunity.com/sharedfiles/filedetails/?id=3852954080) or [Tinker & Tailor](https://steamcommunity.com/sharedfiles/filedetails/?id=3854356404), and to the [BepInEx Mod Loader](https://steamcommunity.com/sharedfiles/filedetails/?id=3741030124) Workshop item, which copies each subscribed mod's DLL into BepInEx.
- **By hand:** put the mod's DLL in `Ostranauts\BepInEx\plugins`.

## Building

Each mod is a single C# file compiled against the game's own assemblies and BepInEx. `build.sh` shows the compiler call; point `GAME` at your Ostranauts folder (with BepInEx installed) and run it. It needs the .NET SDK for its C# compiler, and writes the DLLs to `out/`. `tools/package.sh` also lays out the Workshop folders and hand-install zips in `dist/`.

To see a new part in place without starting the game, `tools/studio-render.py` (Python 3 with Pillow and numpy) draws ships, rooms and test scenes from the game's own data files and pictures, plus a contact sheet of one item in each rotation and state. Lighting is approximate. `--help` for the scene format.

```
GAME=<game folder> tools/studio-render.py list Myna                     # the ship's rooms and their tile bounds
GAME=<game folder> tools/studio-render.py ship Myna --room Reactor --grid
GAME=<game folder> tools/studio-render.py scene my-scene.json           # a room with parts added or replaced
GAME=<game folder> tools/studio-render.py sheet ItmMyPart --extra MyMod # MyMod laid out as a mod: data/, images/
```

Pictures go to `out/studio/` unless `-o` says otherwise.

No game code or assets are included in this repository.

## Branches

- `main` holds released versions only. Each release is tagged.
- `dev` is the working branch. It can be ahead of what is published and may be untested.

## Status

Ad Aspera is an early version. The air, tank, wall and sunlight parts have been played; the heater, cooler, equipment and antenna parts have so far only been checked by calculation. Back up your save before trying it.

## Licence

MIT. See [LICENSE](LICENSE).
