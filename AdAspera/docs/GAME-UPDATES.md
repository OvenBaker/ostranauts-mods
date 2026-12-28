# What to check when the game updates

Both mods support the current game version only, 1.1.0.13 (older versions were supported up to Ad Aspera 0.21.0; where a part needs something only one version has, it looks it up by name and is skipped where it is missing). They reach into the game by name: methods, private fields, conditions and data entries. A game update can rename or remove any of them, change what they mean, or add a native version of something a mod does. This page lists what each part depends on so the damage can be found quickly.

The aim is to give way gracefully. When the game gains a mechanism that covers one of ours, we switch ours off by default, then remove it.

## After a game update

1. **Start the game with both mods and read `BepInEx\LogOutput.log`.** Each hook is applied separately. One whose target has gone is reported as "Part unavailable (name)" and only that part is lost; the load line then says how many parts are unavailable. Both mods also log their own faults once each: search for "failed" and "Could not".
2. **Decompile the new `Assembly-CSharp.dll`** and compare the methods in the tables below with the old ones. A method that still exists but works differently is the dangerous case, because nothing fails.
3. **Re-read the data** this page names: `powerinfos`, the heater, cooler, antenna and thermostat entries in `condowners`, `guipropmaps`, `star_systems`.
4. **Re-run the ship model** (`tools/balance/model.py`) against the new ship files to see whether stock loads or cooler counts moved.
5. **Fly with the debug log on** for ten minutes and check that device draw still matches battery loss.
6. **Write the new baseline.** Copy `STOCK-1.1.0.4.md` to a file named for the new version and record what changed. Keep the old one.
7. **Read the patch notes for anything that overlaps.** See "Signs the game has caught up" below.

Each part of Ad Aspera has its own on/off switch in the tuning window. If something misbehaves after an update, switch parts off one at a time to find it; that is also the quickest workaround for players until a fix is out.

## Ad Aspera: hooks

| Part | Game method | How it is used | Private fields and arguments read |
|---|---|---|---|
| Air flow | `GasExchange.CalcMoleDiff` | Replaces the room-to-room exchange | its arguments (the two rooms, whether each is void, the opening `fWall`, `fTime`); `ptA`, `ptB`, `srcLow` for the game's own sound and effects |
| Vessels | `GasContainer.Run` | Prefix: compression, expansion, exchange with the room | `co`, `bRequiresInit` |
| Burst margin | `GasContainer.CheckPressureDifference(GasContainer, GasContainer, Vector2, CondOwner)` | Prefix: skips damage inside the margin | `coContainer` being null means a wall or door, left alone |
| Station refills | `GUIStationRefuel.OnSubmit` | Prefix and finalizer around the whole fill; a transpiler puts `StationModel.Takes` in place of `Mathf.Min` in the three loops that go on to `AddGasMols` (thrusters, O2, N2), and logs a warning if it does not find three | relies on the fill calling `GasContainer.Run` on each vessel. `tools/orbit-tests.sh kiosk` checks the transpiler on the game's own code, and says so if the game stops taking gas out of a tank over its rating |
| Batteries, antenna panel | `Powered.Run` | Postfix, once a second per powered item | `Powered.co`, `jsonPI` |
| Equipment heat, antennas, idle draw, log | `Powered.UsePower(CondOwner coUs, double fAmount)` | Prefix that changes `fAmount` | `fUpdateLast` (to detect time skips); `Powered.UserPowerExt` for a cooler's extra draw |
| Heaters, coolers | `Heater.Heat(double fTimePassed)` | Prefix that replaces it for the heater and for two-sided units | `coUs`, `strSubPoint`, `strAddPoint`, `strSignalCond`, `strRemoteID` |
| Sun light | `ParallaxController.Update` | Postfix that turns the sun lights | `aLightsSuns`; `CrewSim.goSun`; `Visibility.bRedraw` |
| Radiator clearance | `Ship.UpdateTiles(CondOwner, bool, bool)`; `Ship.AddCO(CondOwner, bool, bool)` (private) | Postfixes: note that something was fitted or taken off, so views and links are worked out again. The second is there because the game does a new thing's tiles before it puts the thing on the ship's list | `Item.nWidthInTiles`, `nHeightInTiles`, `Ship.GetTileAtWorldCoords1`, `Tile.IsShipTileOrSub`, `GetICOs1` |
| Hull survey | `Ship.CreateRooms`, `Ship.RotateCW`, `Ship.Dock(Ship, bool, string, string)`, `Ship.Undock(Ship)` | Mark the hull survey stale | `Ship.aRooms`, `GetAllDockedShips`, `nGridRotation` |
| Crew | `BodyTemp.Exposure(double fHoursPassed)` | Prefix records body temperature, postfix adjusts it | `coUs` |
| Info panel rows | `NumberModule.SetData(CondOwner)`, `NumberModule.OnUpdateUI` (in `Ostranauts.UI.MegaToolTip.DataModules`) | Postfixes add and refresh rows | `_tfNumbContainer`, `_numberElement`; `ModuleBase._IsMarkedForDestroy`; `NumbElement.SetData` |
| Orbits | `BodyOrbit.UpdateTime(double, bool, bool)`; `BodyOrbit.SolveBigE` (copied, not called); `BodyOrbit.CreateBOFromShip` (`CreateBOFromSitu` in 1.1.0.7, reached through `CreateOrbitBO`, which holds no constant), `BodyOrbit.IsEscaping`; `Ship.UnlockFromOrbit(bool)`, `Ship.Undock(Ship)`; `SolarSystem.DockGroup.ReleaseOrbit(string, bool, bool)` (1.1.0.7 only, looked up by name, skipped when absent) | Prefix that replaces `UpdateTime` with the same position and a worked-out velocity; transpiler swapping the true gravitational constant (`6.6740800386266841E-11`, negated in `IsEscaping`) for the game's own; prefix and postfix setting the released ship's velocity, or a docked group's anchor's and every member's | `StarSystem.fGravAccelConstant`; `DockGroup.Anchor`, `DockGroup.DockedShips`, `DockGroupMember.Ship`, `DockGroupMember.IsMooringTarget`, `ShipSitu._dockGroup`; `BodyOrbit` fields `fPeriod`, `fPeriodShift`, `fEcc`, `fAxis1`, `fAxis2`, `fPerh`, `fAngle`, `nOrbitDirection`, `dTimeCalcLast`, `dVelCalcLast`. `tools/orbit-tests.sh` checks, against a new `Assembly-CSharp.dll`, that positions still match the game's to the bit and where the constant is used |
| Carried gravity | `StarSystem.Update(double)`, `StarSystem.UpdateShip(double, Ship)`, `StarSystem.UpdateDockingGroups(double)`, `SolarSystem.DockGroup.TimeAdvance(double)` (looked up by name), `ShipSitu.TimeAdvance(double, bool)`, `NavData.TimeAdvance(ShipSitu)` | Prefixes and finalizers marking the step the game puts a free ship's pull into (a ship's own, or a docked group's anchor); prefix and postfix round that one `TimeAdvance` adding the strongest body's own motion over the step (place and velocity) when the free-flight branch ran with gravity; postfix noting when a plotted course took the step | `StarSystem.fEpoch`; `ShipSitu.strBOPORShip`, `bIgnoreGrav`, `bIsBO`, `bBOLocked`, `bOrbitLocked`, `vPosx`, `vPosy`, `vVelX`, `vVelY`; `DockGroup.Anchor`; `CrewSim.system.GetBO`; `BodyOrbit.boParent`, `dTimeCalcLast`, `dXReal`, `dYReal` and the orbit fields above. Relies on the game placing every body at the new time before ships step, adding the pull to `vAccEx` and naming the body in `strBOPORShip` just before `TimeAdvance`; `tools/orbit-tests.sh` (section 8) flies it with the game's own `ShipSitu.TimeAdvance` |
| Lift from the hull (`RealLift`) | `Ship.CalculateLiftDrag(Vector2)`; `StarSystem.UpdateShip(double, Ship)`; `ShipSitu.TimeAdvance(double, bool)`; `SolarSystem.DockGroup.TimeAdvance(double)`; `DockGroup.CalculateAverageLiftDrag()`; `NavData.TimeAdvance(ShipSitu)` (false: the course is over) | Skips the game's own sum; before a ship's or a docked group's step, writes the push of the air into `ShipSitu.vAccLift` and `vAccDrag`. The drag areas are copied from `Ship.CalculateLiftDrag`: compare them | `Ship.fAeroCoefficient`, `nCols`, `nRows`; that bodies are moved before ships in `StarSystem.Update`; `ShipSitu._dockOffsetRot`; `DockGroup.IsMooringTarget`, whose ship the game steps by herself. `tools/lift-tests.sh` checks all of it |
| Smooth air and real heights | `BodyOrbit.GetAtmosphereAtDistance(double)`; `GasContainer.GetGasDensity(JsonAtmosphere)`; `BodyOrbit.RadiusAtmo` (getter); `Ship.CurrentRotorEfficiency` (getter) | Postfix that hands back the game's air smoothed (`SmoothAir`) or, with `RealHeights`, measured air in the game's gas mix; prefix giving that air's own density; postfixes moving the edge where a coasting ship leaves its fixed orbit, and lifting rotors in thin air | `BodyOrbit.aAtmospheres`, `fRadiusKM`, body names; a new gas in `JsonAtmosphere` needs adding to `RealAirPatch.Real` and `SmoothAir.Scaled`. The nav map's band: `GUIOrbitDraw.AddOrbital(BodyOrbit, GameObject)` reads `aAtmospheres` while it runs |
| Traffic: rotor ships' launch | `AIShipManager.SpawnAI(AIType, double, double, bool)` | Postfix: a ship on rotors alone that its rotors could not hold at the spot it was moved to goes back beside its home station, as `ScavPilot.CreateAIShip` puts it (`ShipSitu.TimeAdvance(0)` on the station, its velocity, `ShipSitu.PlaceOrbitPosition`, `AIShip.RandomizeSpawnPosition`) | `AIShip.Ship`, `AIShip.HomeStation`; `Ship.LiftRotorsThrustStrength`, `RCSAccelMax`, `Mass`, `GetAllDockedShips`; `StarSystem.GetNearestBO`, `GetShipByRegID`; `BodyOrbit.GetAtmosphereAtDistance`, `JsonAtmosphere.GetTotalKPA`, `fMass`; `StarSystem.fGravAccelConstant`. Relies on the rotor sums in `Ship.Maneuver` (ROTOR mode) and `Ship.CurrentRotorEfficiency` (kPa / 100, at most 1.5) |
| Traffic: rotor ships' jobs | `Ostranauts.Ships.Commands.TargetNewIfNone.GenerateNavData(TargetData)`, `GetNeededFuel(TargetData)` (both private) | Prefixes: for a ship on rotors alone, a target where its rotors could not hold it is answered as the game answers an unreachable one (no plot; -1) | `BaseCommand.ShipUs`; `TargetData.Situ`; as the launch. Relies on `FindTarget` trying another target on those answers |
| Traffic: rotor hand-flying | `AIShipManager.AIIntercept2`; `Ship.CurrentRotorEfficiency` (getter) | Prefix: for a ship whose thrusters give nothing and whose rotors work where it is, the game's law (copied in `HandLaw`, checked against a line-for-line test copy) with the rotors' acceleration, then `Ship.Maneuver` in ROTOR mode; postfix on the getter supplying the outside air only inside that one `Maneuver` call, for a ship that reads none | `ShipSitu.fRot`, `fW`, `vPosx`, `vPosy`, `vVelX`, `vVelY`, `bIsBO`, `GetRadiusAU`; `AIShipManager.CalculateAISteeringInput`; `CrewSim.TimeElapsedScaled`; as the launch. If `AIIntercept2` changes inside, compare it with `HandLaw.Decide` and the copy in `AccurateTests.cs` |
| Traffic: parked ships | `StarSystem.UpdateShip(double, Ship)` | Postfix (after the orbit work's own patches on the same step): a hidden ship with `strAIDespawnedAt` set, free and not docked, is put beside that station (on rails) with its velocity | `Ship.HideFromSystem`, `strAIDespawnedAt`, `bDocked`, `bDestroyed`; `ShipSitu.bIsBO`, `bBOLocked`, `bOrbitLocked`, `strBOPORShip`, `GetRadiusAU`, `TimeAdvance(0)`; `StarSystem.GetBO`; `BodyOrbit.boParent`. Relies on `CrewSim.DockAndDespawn` setting those two fields and `AIShip.ResetShipState` clearing them when the ship is used again |
| Suit scrubbers | `GasPump.Respire2(float)` | Prefix: for a suit scrubber (respire whose source test is `TIsAirtightHumanDeadOrAlive`, every gas given back as itself, no destination signal, no charge profile: `HelmetCO2`, `HelmetCO2Contam`) on a suit slotted on a person, the game's switch (override, `strSignalCTMain`), source signal and sum, with the wearer as source and the suit's filter as destination; the original is skipped. The load line in `LogOutput.log` names the respires it treats so | `co`, `gr`, `ctA`, `ctSignalMain`, `ctSignalA`, `strRemoteID` (left to the game if set), `_lastActivePump`, `_lastActivePumpAir`; `FluidStrings.moleculeNames`, `pps`, `mol`; `GasContainer.mapDGasMols`, `IsVoid`, `Run`; `JsonGasRespireData.GetLoot`, `Loot.ApplyCondLoot`; `CondOwner.slotNow`, `objCOParent`. If `Respire2` changes inside, compare it with `SuitScrubberPatch.Scrub`. `tools/orbit-tests.sh scrubber` checks that the game's `GetCOsEarlyOut` still finds nothing; if that check fails, the game's own fallback is now the suit's O2 bottle |
| Suit CO2 log | `GasPump.Respire2(float)`, `GasPump.Pump(float)` (private) | Prefix and postfix noting the wearer's helmet gas around each run of a suit's pumps while its CO2 is over 0.8 kPa; the log repeats `Respire2`'s own search (`Ship.GetCOsAtWorldCoords1`, `CondOwner.GetCOsEarlyOut`) and calls `GasPump.GetActors` for pumps. Measures only | `bRespire`, `bPump`, `ctB` and those above; `Ship.GetTileAtWorldCoords1`, `GetRoomAtWorldCoords1` |

Other game members used directly: `StarSystem.fEpoch`, `CrewSim.system.aBOs` (the body named "Sol"), `BodyOrbit.dXReal`, `dYReal`, `fRadius`, `IsPlaceholder`, `IsAsteroidField`; `ShipSitu.vPosx`, `vPosy`, `fRot`, `bIsBO`, `GetDistance`; `Ship.GetTileAtWorldCoords1`, `GetRoomAtWorldCoords1`, `strParallax`, `IsPlayerShip`, `strRegID`; `Tile.IsShipTileOrSub`, `IsWall`, `IsPortal`; `Room.Void`, `Room.CO`, `aTiles`; `GasContainer.fDGasTemp`, `mapGasMols1`; `AIShipManager.ShipATCLast`; `CrewSim.GetSelectedCrew`; `DataHandler.dictInteractions`, `GetGUIPropMap`; `JsonInteraction.Clone`; `CondOwner.aInteractions`, `mapGUIPropMaps`, `mapInfo`, `Clock.Epoch`.

## Ad Aspera: conditions and data names

Conditions tested or set: `IsRoom`, `IsAirtight`, `IsHuman`, `IsTurboOn`, `IsReverseOn` (suit scrubbers), `IsInstalled`, `IsOff`, `IsHeater`, `IsPowerStorage`, `IsFusionCoreModule`, `IsAntennaXPDR`, `IsOverrideOn`, `IsOverrideOff`, `IsPlayer`, `IsPlayerCrew`, `IsWearingEVASuit`, `IsWearingSuitCooled`.

Stats read or written: `StatGasTemp`, `StatGasPressure`, `StatGasPressureMax`, `StatGasMolTotal`, `StatVolume`, `StatSolidTemp` (written on rooms as structure temperature and on batteries), `StatHeatArea`, `StatMass`, `StatPower`, `StatPowerMax`, `StatDamage`, `StatDamageMax`, `StatBodyInsulation`, `StatPassiveRewarmTemp`.

Data entries relied on by name: condition triggers `TIsPowerStorageEVA` (the suit battery), `TIsAirtightHumanDeadOrAlive` (what marks a suit scrubber's source in `gasrespires`) and `TIsXPDRAnt` (any installed antenna); interaction `GUISensor` and settings map `SensorUI` (cloned for the antenna panel); backdrop scene names containing "Sub" or "Underwater".

Numbers copied from the game, which would silently go stale:

| Number | Where it came from | Used for |
|---|---|---|
| 0.256 m³ per tile, 0.16 m² floor, 1.6 m height | room volume in `Room` | everything thermal |
| 101.3 kPa | the game's own pressure scaling in `Heater` | fan, plate and convection scaling |
| 0.0668 AU | `CrewSim.ATC_MAX_RANGE` | antenna power scale |
| 1.5 km station height, 10 km landed test | `StarSystem.AddGroundStation` | landed detection |
| 20.8 J/mol K | heat capacity of gas at constant volume; the game's `Heater` uses 20.7 | all air heating |
| 150 kPa | `GasContainer.CheckPressureDifference` | burst margin |
| 15 K/h | `StatPassiveRewarmTemp` | the 600 W break-even quoted for suits (the code reads the stat) |
| Item names containing "Fusion" or "Reactor", and the 10 kW `Equipment.Largest` line | `condowners`, `powerinfos` | left out of equipment heat; a new large indoor device under 10 kW would be counted |

## Signals: hooks

| Part | Game method | How it is used | Private fields read |
|---|---|---|---|
| Gas alarms | `GasPressureSense.Run` | Prefix that replaces the trip test | `co`, `strPoint`, `strSignalCond`, `strCTClear`, `strInteractionAlarm`, `strInteractionClear` |
| Thermostat | `Sensor.Run` | Prefix that replaces it for items with `IsAlarmTemp` | `coUs`, `strPoint`, `mapTests`, `dfEpochLast` |
| Plate | `GUIOnOff.Init(CondOwner, Dictionary, string)` | Postfix that builds and loads the plate | `GUIData.SetPropMapData`, `COSelf` |

Data and art relied on by name:

- Conditions `IsAlarmTemp`, `IsAlarm2`, `IsBlue`, `IsRed`, `IsYellow`; condition trigger `TIsRoom`.
- The thermostat's test names `TIsTempLow`, `TIsTempMid`, `TIsTempHigh` in its sensor settings. If any is missing the thermostat falls back to stock.
- Settings stored on each alarm under "Panel A": `sigSet`, `sigBand`, `sigDir`, `sigAlert`, `sigRange`, `sigReset`.
- Borrowed art, loaded by path: `GUIShip/GUIBattery` (readout box `CurrentLoad`), `GUIShip/prefabPnlWASD` (keycaps `bmpKeyW`, `bmpKeyS`), `GUIShip/GUIOrbitDraw/DockingModEngineMode` (slider handle), and the alarm panel's own knob. If any is missing the plate falls back to plain boxes and logs a warning.
- Stock thresholds the defaults are built round: O2 20 kPa, N2 75, CO2 0.3, thermostat 296 to 299 K.

## Signs the game has caught up

If a patch note or the code shows any of these, the matching part should be switched off by default and then retired.

| If the game gains | Retire |
|---|---|
| Room exchange that depends on room volume or opening size | `Flow` |
| Vessel temperature that changes with filling, draining or surroundings | `Thermal` |
| A different pressure-damage rule, or canisters sold below rating | `BurstMargin` |
| Heat loss through hulls, or structure temperature | `Walls` |
| Solar heating, or sun lighting from the true direction | `Sun` |
| Heater output independent of room volume | `Heaters` |
| Heat rejection for coolers, radiators as parts | `Coolers` |
| Device power becoming room heat | `Equipment` |
| Antenna power that varies, primary and backup antennas, or antenna controls | `Antennas` and the antenna panel |
| Thermostat-aware power draw for heaters and coolers | `Equipment.IdleDraw` |
| Velocities for bodies on rails worked out from their orbits, one gravity figure throughout, or free ships pulled by more than their strongest body (the body's own acceleration, or every body) | `Orbits` (each setting on its own; `CarriedGravity` for the last) |
| AI ships on lift rotors alone launched, given jobs or flown by hand by what their rotors can do in the air; AI ships out of play held at their station | `Traffic` (each setting on its own) |
| Suit scrubbers that keep what they take, or that find somewhere to put it wherever the wearer stands. (If only `GetCOsEarlyOut` is mended, the game's fallback becomes the suit's O2 bottle: keep ours) | `Crew.SuitScrubber` |
| Planets drawn at their true size, lit from the true direction, or blended from orbit to cloud | `Planets` |
| Battery heat | `Batteries` |
| Suit cooling that matters, or solar heating of crew | `Crew` |
| Adjustable alarm thresholds, hysteresis or thermostat settings | Signals |
| Item temperatures in tooltips | the tooltip lines |

Two cases need care because a native mechanism plus ours would double up: equipment heat (two sources of the same heat) and the burst margin (if the game raises its own limit, ours multiplies it).

## Tools

- **Debug log.** `Debug.Log` in the tuning window. The quickest way to see real behaviour after an update.
- **Ship model.** `tools/balance/model.py` reads the stock ship files and estimates power, indoor heat, cooling and endurance per ship. Paths at the top need pointing at a copy of the game's data. It is rough: hull loss is a flat 5 W per tile and devices are placed indoors or outdoors by type.
- **Settings table.** `tools/settings_table.py` regenerates the settings table in the Ad Aspera README from the source.
- **Build.** `GAME="<game folder>" ./build.sh` compiles both DLLs against the game's own assemblies.
