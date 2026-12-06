# How the stock game behaves (Ostranauts 1.1.0.4)

A record of what the unmodded game does in the areas these mods touch, as of game version 1.1.0.4. It exists so that when the game updates we can see what changed, and so each tweak in the [design notes](DESIGN.md) can be judged against what it replaced.

Everything here comes from one of three places, marked on each section:

- **Code**: read in the decompiled `Assembly-CSharp.dll`. Class and member names are given so they can be found again.
- **Data**: read in the JSON under `Ostranauts_Data\StreamingAssets\data`.
- **Measured**: taken from play, usually with the mod's debug log.

Nothing here was learned from the developers. Where the game's intent is a guess, it says so.

Units the game uses: temperature in kelvin, pressure in kPa, energy in kWh, power-info rates in kWh per second, distance in AU, time in seconds since a fixed epoch.

## Rooms and gas

*Code: `GasExchange`, `Room`, `Ship`, `BodyOrbit`.*

- A floor tile is 0.16 m² and a room is 1.6 m high, so a tile holds 0.256 m³.
- Each sealed room is one gas container with one temperature (`StatGasTemp`) and a set of gas amounts.
- Room-to-room exchange (`GasExchange.CalcMoleDiff`) moves every gas a fixed fraction of the way towards balance each half second. The size of the two rooms does not affect the rate.
- Everything outside the hull is a "Void" room of volume 1e99. `Ship` keeps it in step with the local atmosphere (`Room.SyncAtmoVoid`, fed by `BodyOrbit.GetAtmosphereAtDistance`). In space that is 2.725 K at zero pressure.
- Rooms have no structure temperature. Walls store no heat and conduct none.

## Pressure vessels

*Code: `GasContainer`, `GUIStationRefuel`. Data: `condowners`.*

- A canister, bottle or tank is a gas container with a rated pressure (`StatGasPressureMax`).
- Filling or draining a vessel never changes its temperature.
- `GasContainer.CheckPressureDifference` damages a vessel when the pressure difference across it exceeds its rating plus 150 kPa. The same check serves walls and doors.
- Stock canisters are sold full to exactly their rating (41,400 kPa) at 293 K.
- A station refill (`GUIStationRefuel.OnSubmit`) fills by pressure fraction at whatever temperature the gas is, and writes battery charge directly. The price is worked out before the fill.
- Pumps move a fixed volume per tick at a flat 274 W and have no pressure cutoff. A turbo pump moves 20 times the volume for 540 W.

## Heat sources

*Code: `Heater`. Data: `condowners`, `guipropmaps`.*

One component, `Heater`, does all heating and cooling. An item with it is a surface at a fixed temperature that radiates into its room:

    P = 0.9 x sigma x StatHeatArea x (StatSolidTemp^4 - T_room^4)
    change in room temperature = P / 20.7 / n x (StatHeatVol / room volume) x dt

The last factor is the important one: the effect is divided by the room's volume, so the same item is strong in a small room and weak in a large one. It is also scaled down below 101.3 kPa.

| Item | Surface | Area | `StatHeatVol` | Radiates (before the volume factor) |
|---|---|---|---|---|
| Heater | 1,073 K | 2 m² | 1.0 | 134.5 kW |
| Cooler (cold side taken, hot side given) | 600 K | 2 m² | 1.0 | 13.2 kW |
| RTG | 845 K | 2 m² | 1.0 | 51 kW |
| Cargo AI, fire | 1,073 K | 2 m² | 1.0 / 0.5 | 134.5 kW |
| Fusion core (two states) | 333 / 350 K | 6.25 m² | 1.0 | about 1.5 kW |
| Other fusion parts | 333 to 500 K | 0.5 to 2 m² | 1.0 | small |
| Radar, lidar | 310 K | 2 m² | 1.0 | 170 W |
| Nav station, battery, scrubbers, arcade machine | 310 K | 2 m² | 0.05 | 170 W |
| Crew and robots | 310 K | 2 m² | 0.066 | 170 W |

In practice (room volume in m³ is tiles x 0.256):

- A heater gives about 21 kW in a 25-tile room, 2.8 kW in 185 tiles, 1.3 kW in 400.
- A cooler takes about 2 kW out of a 25-tile room.
- An RTG gives about 8 kW in a 25-tile room and 1 kW in a 290-tile one.
- Everything at 310 K gives a few watts. Equipment is, in effect, not a heat source.

Other points:

- A cooler is a `Heater` with two points, `Cool` and `Heat`, 16 units either side of the item, so it sits in a wall. Each side is computed separately with its own room's gas and volume; the two are not balanced. A hot side in vacuum faces a room of effectively infinite volume, so the heat vanishes.
- On/off: `IsOverrideOn` forces on, `IsOverrideOff` forces off; otherwise the unit is on when the linked item (`strInput01`, the thermostat) carries the watched condition (`strCondMonitor01`). A heater watches `DcGasTemp01` (too cold).
- Power: a switched-on heater draws a flat 3,960 W and a cooler a flat 274 W whether or not the thermostat is calling for them. Measured: an idle heater drew 3.95 kW for a whole log.
- Mounting: coolers go in walls; heaters, batteries and the RTG stand on floor.

## Power

*Code: `Powered`, `JsonPowerInfo`, `CondOwner`. Data: `powerinfos`. Measured.*

- Each powered item has a power info with a rate (`fAmount`, kWh per second) and a condition test for when it draws (`strUsePowerCT`, normally `TIsReadyUsePower`: needs `IsReadyUsePower`, forbids `IsOverrideOff`).
- `Powered.Run` runs about once a game second. If the item has `IsOverrideOff` or `IsSignalOff` it is shut down (`ShutDown`, which runs the power info's switch-off interaction). Otherwise `UsePower` takes rate x elapsed time from connected sources.
- Draw is flat. Nothing varies with load except a few override conditions (turbo pump, weapon reload).
- An item that cannot get its power is switched to its off state, and switches itself back on when power returns.
- After a time skip, `CondOwner.CatchUp` brings clocks forward. `Heater.CatchUp` discards the gap, so heaters and coolers do nothing for it. `Powered` does not: its next `Run` charges the whole gap in one call.

Rates for the common items:

| Item | Draw |
|---|---|
| Fusion core (running on battery or off) | 504 kW |
| Cargo AI | 238 kW |
| Field coils, laser array | 39.6 kW each |
| Antenna, hardened / standard | 16.1 kW / 8.9 kW |
| Radar | 7.0 kW |
| Heater, large scrubber, treadmill and arcade machine in use | 3.96 kW |
| Nav station | 2.0 kW |
| Lidar, optical, IR, EM sensors | 450 to 470 W each |
| Air pump, small scrubber, cooler, vent, RCS distributor, weapons at rest | 274 W |
| Cryo and core pumps, second RCS distributor type | 187 W |
| EVA suit | 100 W |
| Door | 18 W |
| Bed, chair, terminal | 10 W |
| Lights, alarms, transponder, chargers | under 1 W |
| RTG (generates) | 15 kW |

Storage: the standard ship battery holds 80.96 kWh and weighs 45 kg. An EVA suit battery holds 0.82 kWh.

Stock ships, everything switched on, heaters and reactor parts left out (from the ship files):

| Ship | Floor tiles | Batteries | Coolers | Load | Of which antennas |
|---|---|---|---|---|---|
| Salvage Pod | 131 | 1 | 1 | 12.1 kW | 8.9 |
| Utility Pod | 105 | 2 | 1 | 12.3 kW | 8.9 |
| Small Shuttle | 175 | 1 | 1 | 12.1 kW | 8.9 |
| Endurance Pod | 203 | 4 | 2 | 21.5 kW | 17.9 |
| Light Tug | 217 | 2 | 1 | 13.4 kW | 8.9 |
| Local Ferry | 399 | 3 | 1 | 21.5 kW | 17.9 |
| Vector3 | 408 | 6 | 2 | 36.5 kW | 32.3 |
| Ocelot | 1,359 | 6 | 2 | 33 kW | 17.9 |
| Babak | 2,062 | 14 | 6 | 45 kW | 17.9 |

So a one-battery starter ship lasts five to seven hours, and antennas are 70 to 90% of a small ship's load.

Measured on the author's ship (383 floor tiles in three rooms, four batteries, two antennas, no active sensors): 26.8 kW requested by devices, 26.7 kW lost by the batteries. Antennas 17.8 kW, idle heater 3.95, nav 2.0, two idle coolers 0.55, turbo pump 0.54, optical and IR sensors 0.9, the rest under 1.

## Antennas and the transponder

*Code: `Ship`, `AIShipManager`, `CrewSim`. Data: `condowners`, `condtrigs`, `powerinfos`.*

- A ship has one flag, `bXPDRAntenna`, set when an installed antenna that is not off is present (`TIsXPDRAntOn`) and cleared when the last one goes. Nothing counts antennas. A second one adds nothing but its own draw. The standard type is flagged brittle, so the second is in effect a spare.
- `Ship.IsFlyingDark` is true without that flag or without a transponder ID.
- A patrol notices a ship with an antenna at 450 km. Without one, it uses its own sensor range against the ship's signature (`AIShipManager`).
- Each antenna draws its full rating continuously (measured).
- Antennas have On, Off, Damaged and Loose states. Off happens only through loss of power or an off signal; antennas have no interactions, so no panel and no way for the player to link to them. The standard type carries the signal component; the hardened type does not.
- The player always has a current traffic control (`AIShipManager.ShipATCLast`, `CollisionManager.strATCClosest`), falling back to an interregional one. `CrewSim.ATC_MAX_RANGE` is 0.0668 AU, 10 million km.

## Sunlight

*Code: `ParallaxController`, `CollisionManager`, `CrewSim`. Data: `parallax`, `lights`.*

- The sun does not heat anything.
- Sun lighting is a set of lights at (-250, 250) in a group (`CrewSim.goSun`) turned by minus the ship's heading, set in `CollisionManager.CheckCollisions`. So light always arrives from the same side of the ship relative to its heading, wherever the sun is.
- Which sun lights exist depends on the backdrop scene. Deep space and most orbits have one. The Mars surface has eight faint ones. The "Blank" scene used at OKLG and Ceres, and the underground and underwater scenes, have none.

## Orbits, stations and atmospheres

*Code: `StarSystem`, `BodyOrbit`, `JsonSpawnStation`, `Ship`. Data: `star_systems`.*

- The game starts at a fixed epoch (65,627,498,854 s, late 2079) and orbits are deterministic, so every game starts with the bodies in the same places.
- The sun is the body named "Sol". Ship position is in AU in the same frame.
- OKLG sits on asteroid 1036 Ganymed: period 4.35 years, eccentricity 0.5335, 1.24 to 4.09 AU from the sun, turning once in 0.416 days. It is 1.83 AU out at the start (406 W/m²) and 3.02 AU after 200 days.
- Stations have an orbit type. `GROUND` stations are placed 1.5 km above the parent body's surface and carried round at its rotation rate. `GEO` stations orbit at that rate. `EX` and `ORBIT` have explicit orbits.
- A station's class comes from its spawn entry. Several surface stations have no class and are therefore `Default`, not `GroundStation`: OKLG, Europa's landing zone and Ganymede's Capitol District among them. `Ship.IsGroundStation` is false for those.

Surface stations: Luna (Port Shajiang), Mars (Port Yangshan, Royal Carriers Launch Facility, Arsia Mons Landing Zone, and Heifei District below ground), Deimos (Upsilon Docking, Medical, R&D), Ceres (Port Mojave, The Mouth, The Sarcophagus), 1036 Ganymed (OKLG, five sections), Ganymede (Port Independence, Capitol District), Europa (Atlantis Landing Zone, and Lemuria Terminal under water).

Rotation periods the game uses, in days: 1036 Ganymed 0.416, Ceres 0.375, Mars 1.02, Deimos 1.263, Europa 3.551, Ganymede 7.155, Luna 27.32.

Atmospheres are tables of pressure and temperature by altitude on Venus, Earth, Mars, Titan and the giants:

- Mars surface: 0.6 kPa at 290 K.
- The Venus cloud cities orbit 50 km up, where the table gives about 140 kPa of CO2 with a trace of sulphuric acid at about 335 K. Venus Orbital is at 6,500 km, above the atmosphere.
- Titan's stations are in orbit.

Flight in an atmosphere: there is no "atmosphere rated" flag. Near a body the game applies gravity, drag and lift to any ship (`Ship.CalculateLiftDrag`, a per-ship `fAeroCoefficient`).

## Crew body temperature

*Code: `BodyTemp.Exposure`. Data: `conditions`, `loot`.*

- Normal is 310.16 K. Whenever body temperature is above normal and the surroundings are not above the safe maximum, it recovers at 15 K per hour (`StatPassiveRewarmTemp`). This applies in vacuum too.
- A suit with insulation of 0.8 or more and no cooling, below 101.3 kPa, adds 15 x insulation K per hour. The recovery cancels it above normal.
- Net effect: in vacuum, body temperature holds at about 310.16 K whether or not the suit's cooling is on.
- Thresholds: Overheating 310.9 K, Heat Exhaustion 312, Heat Stroke 314.3, Organ Failure 315.7.
- EVA suit 01 gives `IsWearingEVASuit`, `IsBodySealed`, `IsWearingSuitCooled` and insulation 0.75 (helmet 0.10). Switched off, or with a flat battery, it loses the cooled and sealed conditions.
- The sun has no effect on crew.

## RCS

*Code: `Ship`.*

- `RCS_EXHAUST_V_AU` is 5.26e-9 AU/s, which is 787 m/s: right for cold nitrogen.
- `RCS_MASS_FLOW` is 0.728 kg/s per thruster.
- `RCS_FUDGE` is 100, multiplied straight into thrust. Each thruster pushes with 57 kN while using the propellant of a 573 N one. The game describes the system as cold gas.
- RCS distributors and clusters draw a few hundred watts; firing costs no extra electricity.

## Fusion reactor

*Code: `FusionIC`. Data: `condowners`.*

- Minimum fit: one capacitor and one laser, one regulator and one pellet feeder, field coils (the forward coil is required), cryo, He3 and D2O in a ratio of 0.667 to 1.
- Each capacitor supports two lasers and each regulator two feeders. Output scales with the smaller of the laser and feeder counts.
- Ignition needs the capacitor above 0.95, chamber pressure below 0.15, lasers aligned and pellets feeding.
- Each cryo pump cools 0.048 per second against heating of 0.04 per second per unit of pellet rate.
- The reactor has its own abstract core temperature, separate from room heat.

## Alarms and thermostats

*Code: `Sensor`, `GasPressureSense`. Data: `condowners`, `interactions`, `condtrigs`.*

- A sensor checks its room once a game second and queues a state-change interaction when a test passes.
- Gas alarms trip at fixed thresholds: O2 below 20 kPa, N2 below 75, CO2 above 0.3. There is no hysteresis.
- A thermostat has three states, each a separate item variant: blue (too cold, carries `DcGasTemp01`), white (fine), red (too warm, `DcGasTemp03`). Stock thresholds: cold below 296 K, warm at 299 K and above. Any state can change to any other.

## Panels and tooltips

*Code: `CondOwner`, `CrewSim`, `GUIOnOff`, `GUITooltip`, `Item`. Data: `interactions`, `guipropmaps`.*

- A control panel is opened by an interaction on the item (for example `GUISensor`), whose follow-up interaction names a settings map on the item (`strRaiseUI`, normally "Panel A"). That map's `strGUIPrefab` picks the panel.
- `GUIOnOff` is the plain on/off panel used by alarms and sensors. Its knob sets `IsOverrideOff` or `IsOverrideOn` on the item.
- When an item changes state the game makes a new item and copies the old one's settings maps to it. Interactions come from the new state's definition.
- `GUITooltip.TooltipTextFormat1` builds the item tooltip for inventory and trade windows only. Items standing in the world do not use it.
- Selecting an item opens the info panel (`Ostranauts.UI.MegaToolTip`). Its `NumberModule` lists every condition on the item whose definition has display type 1, refreshed twice a second. Only four conditions qualify: gas temperature and the liquid deuterium, liquid helium and He-3 amounts. Pointing at a row shows the condition's description.
- Opening a panel can pause the game (`GUIData.bPausesGame`). `GUIData.COSelf` re-finds its item by id if the game has replaced it.
- The PDA heat overlay colours each item by the highest of its solid temperature, its gas temperature and its room's air temperature, over 293 to 673 K.
- Batteries show their own charge and draw. Tanks show pressure as a percentage of rating.

## Mods

*Measured, and from the Workshop loader's files.*

- BepInEx 5 plugins load from `BepInEx\plugins`.
- The Workshop "BepInEx Mod Loader" is a preloader patcher. It must sit in the game's `BepInEx\patchers`; it reads `loading_order.json` and copies each Workshop item's BepInEx files into the game.
- A mod folder needs `mod_info.json`, a `data` folder (it can hold just a readme) and optionally `preview.png`.

## Light shader (`Sprites/LoSPass`)

*Compiled shader: read from `resources.assets` (Unity 6000.3.27f2) by decompressing the shader's code block and disassembling its pixel program. Code: `Visibility`, `GameRenderer`.*

Every lamp, the sun included, is a flat mesh clipped by walls and drawn with this one shader into a shared light image.

- **Inputs.** The scene's colour image, the scene's normal image, and the lamp's cookie texture (white unless set). Per lamp: colour, a "height" (`fLightZ`, 0.25), a falloff factor (`nLightFalloff`, 3) and a rotation. The last three are private fields on `Visibility`.
- **Per pixel.** With `d` the offset from the lamp's centre as a fraction of its diameter (0 at the centre, 0.5 at the radius): `L = falloff x (d.x, d.y, height)`; brightness `= max(N.L/|L|, 0) / (|L|^2 + 0.1)`, where `N` is the normal image's x and y with z fixed at 1.
- **Output.** `scene colour x brightness x lamp colour x lamp alpha x cookie alpha + scene colour x ambient`. The ambient term is added once per lamp, inside that lamp's own lit shape, so it is not a global fill.
- **Stacking.** Blend is `OneMinusDstColor One` (a "screen" blend): overlapping lamps add, but the sum eases toward white and cannot overshoot. No depth test or write.
- **Shape with the stock values.** On a flat floor the brightness is 1.51 at the centre, 1.11 at a quarter of the radius, 0.58 at half, 0.29 at three quarters and 0.15 at the edge, where the mesh simply stops. A higher lamp with a lower falloff is much flatter: height 1 and falloff 1 give 0.91 at the centre and 0.66 at the edge.
- **The sun.** 354 tiles away with a 1,000-tile radius, so a flat floor gets 0.86 of the sun colour, nearly even across a ship, and surfaces whose normal leans toward the sun are brighter.
