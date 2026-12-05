# Ad Aspera Per Ostra: version history

Working notes for each version, oldest first: what was found, what was changed and the numbers behind it. Kept as written at the time, so earlier entries describe behaviour that later ones replace. For how things stand now, read the [design notes](DESIGN.md).

Formerly "Gas Physics". Plugin `AdAspera.dll`, id `com.badmojo.ostranauts.adaspera`, config `BepInEx\config\com.badmojo.ostranauts.adaspera.cfg`.

## Flow, vessels and walls (0.1 to 0.3)

Room to room
- Gas flows by total pressure difference. One open door passes 3 cubic metres of gas a second;
  a vent passes a fifth of that and a damaged wall or window about a sixth. Several openings add up.
- Each room's pressure changes by flow / its own volume (a tile is 0.256 cubic metres), so small
  rooms equalise in a couple of seconds and large halls take around a minute.
- At equal pressure the rooms still swap gas slowly, so composition and temperature even out.
- Anything involving vacuum, a missing hull section or a leaking vessel is left to the game.

Pressure vessels (canisters, bottles standing in a room)
- Gas drawn out cools what is left; gas pumped in heats the contents (pressure rises with it).
- The contents exchange heat through the vessel's surface: convection with the room's air (weaker
  in thin air, none in vacuum) and radiation with the room's structure. The room receives the heat.
  A full tank takes hours to settle; a nearly empty one, minutes.
- Vessels that are carried, worn or slotted into something are left stock.

Walls
- Every sealed room has a structure temperature (walls, deck, fittings), stored in the game's
  solid-temperature stat on the room. It starts at the room's air temperature.
- Air and structure exchange heat by convection. Structure holds far more heat than air
  (10 kJ/K per floor tile, an arbitrary figure to tune), so room temperatures change slowly.
- Walls shared by two rooms conduct between their structures (1 W/m2K).
- Outer hull radiates to space at an effective emittance of 0.03. Outer side walls count, and so
  do the deck and overhead of every room (can be turned off).
- With the defaults an unheated 25-tile room with hull on all sides loses about 275 W:
  about 3 K in the first hour.
- Not modelled yet: sunlight, eclipses, windows leaking more than plain wall.

Config: BepInEx\config\com.badmojo.ostranauts.adaspera.cfg. Flow, vessel thermal and walls can
each be turned off. Adjustable: door capacity, mixing rate, gamma, convection, vessel emissivity,
hull emittance, interior wall conduction, structure heat capacity.

Removing the mod returns all behaviour to stock. A vessel that was hot or cold at that moment
keeps that temperature, because the stock game never changes it.

## Batteries (0.4.0)

Installed ship batteries (5 kWh and up) have their own temperature, shown as "Temp" in the item info.

- 5% of every kWh charged or discharged becomes heat in the battery (`Batteries.Loss`).
- Fans pass that heat to the room's air: 150 W/K at one atmosphere, falling with pressure, nothing in vacuum (`FanCooling`). The case also radiates to the room's structure.
- Above 90 C (`DamageTemp`, 363 K) the battery takes damage; held 30 K over, it is destroyed in `CookTime` seconds (300).
- Station recharges are not counted. Charge jumps of more than 5% of capacity per second, and time skips over 5 seconds, are also not counted.
- Battery temperature is not saved: after loading, a battery starts at room temperature.

Simulated outside the game (standard ship battery, 25-tile room): refill from empty peaks at 75 C with the air held at 20 C, 103 C in an uncooled room (which itself reaches 56 C), 195 C in vacuum.

## Tuning window (0.5.0)

Press F8 in game (`Tuning.Key` in the config) to open a window with every number and switch in the config as a slider or toggle, plus a typed-value box and a button back to the standard value. Changes apply immediately and are written to the config file when the window closes. Hover a name for its description.

The Readings section shows the selected crew member's room (air temperature, pressure, structure temperature) and each battery on their ship (temperature, charge, condition).

## Sunlight (0.6.0)

- The sun's direction comes from the ship's real position and heading, turned into the deck plan (heading, then the plan's quarter turns). Everything is in the orbital plane, so only side walls catch the sun; decks and overheads are edge-on.
- Every outer wall face that looks on open space is tested: it must face the sun, and a ray stepped tile by tile towards the sun must leave the ship (and anything docked) without hitting a wall, floor or fixture.
- Eclipse: a planet or moon on the line to the sun shades the whole ship; a ship on a body's surface is lit only on the day side. No penumbra.
- Gain per room = HullEmittance x SolarRatio x 1361 / AU^2 x sunlit projected wall area. Shadows are redone when the sun moves 2 degrees round the ship or the hull or docking changes.
- `Sun.Enabled`, `Sun.SolarRatio` (absorptance over emittance of the outer surface; 1.0).

Estimated for a 25-tile all-hull room at 20 C (loss 261 W): gain side-on is 859 W at Mercury, 252 W at Venus, 131 W at Earth, 57 W at Mars, 5 W at Jupiter.

## Sun light matches the real sun (0.6.1)

The game's sun lighting always comes from up and to the left of the ship's heading (lights at (-250, 250) in a group turned by minus the heading, set in `CollisionManager.CheckCollisions`). With `Sun.MatchLight` on, that group is turned so the light comes from the sun's real bearing on the deck plan, using the selected crew member's ship, and the lights are switched off while a planet or moon shades the ship. The backdrop art is not changed.

## Hull survey on change only (0.6.2)

The survey of a ship's outer walls and open faces runs when the ship is first seen and then only when the game rebuilds its rooms (`Ship.CreateRooms`), turns its deck plan (`RotateCW`), or docks or undocks it. It no longer reruns on a timer. The tuning window shows how many surveys the current ship has had.


## Burst margin (0.7.1)

Found in play: full N2 canisters were damaged. The game damages a vessel when its pressure exceeds the room's by more than its rating + 150 kPa, and stock canisters are full to exactly their rating at 293 K (a full canister is over the limit at 294.8 K, or 294.1 K in a depressurised room). With canister gas now following room temperature, any thermostat-held room (296 to 299 K) destroys full canisters after about 45 minutes. `Thermal.BurstMargin` (1.25) lets vessels go that far over rating before the game's damage applies. Walls and doors are unchanged.

0.7.2: `BurstMargin` default lowered from 1.25 to 1.10 (limit 45,540 kPa; a full stock canister is safe to about 49 C).

## Station fills (0.7.3)

Found in play: a station refill left tanks over their rating, at the edge of the burst margin. Two causes. The station's fill was being treated as compression, heating the gas (a quarter-empty tank refilled gains about 29 K, which is 1.10 x rating). And the game fills to rated pressure at the gas's current temperature, so a tank still cold from being drained is overfilled and goes over as it warms. Now, during `GUIStationRefuel.OnSubmit`, there is no compression heating, and afterwards each vessel the fill touched is brought up to room temperature (at least 293 K) and trimmed to its rated pressure at that temperature. The station still charges for what it calculated, so a cold tank is slightly overcharged.

0.7.4: plugin id changed to `com.badmojo.ostranauts.adaspera` (config file renamed to match). No other change.

## Seeing temperatures (0.7.5)

- The hover tooltip gains a `Temp:` line for tracked batteries and for canisters, bottles and tanks (`GUITooltip.TooltipTextFormat1`). It uses the game's temperature-unit setting.
- Battery temperature is written to the battery's `StatSolidTemp`, which is what the game's PDA heat overlay reads (it colours each item by the highest of its solid temperature, its gas temperature and its room's air temperature, 293 to 673 K). Tanks already show there through their gas temperature. The stock battery "glow" also reads that value, so a hot battery adds a few extra watts to its room.


## Crew in sunlight (0.8.0)

Postfix on `BodyTemp.Exposure`. A crew member who is not in a sealed room, not under a deck tile, not eclipsed, and whose ray to the sun clears the ship and anything docked, absorbs flux x `BodyArea` x `SuitAbsorb` (0.7 without a suit). With `IsWearingSuitCooled` the suit carries away up to `SuitCooling` watts and draws `CoolingPower` watts of electricity per watt from the EVA battery fitted in the suit (stock suit draw is 100 W from a 0.82 kWh battery). The rest raises `StatSolidTemp` by `BodyHeating` K per hour per watt. Shade is left exactly as the stock game has it. Only the player and player crew unless `Crew.Others` is on.

Calculated: absorbed 81 W at OKLG's start distance, 272 W at Earth, 525 W at Venus, 1,790 W at Mercury. Suit battery life in continuous sun: 7.1 h, 5.3 h, 4.0 h, 3.7 h (8.2 h in shade). A cooled suit only fails to keep up inside about 0.67 AU.

Stock behaviour in vacuum, from `BodyTemp.Exposure`, `Room`, `BodyOrbit.GetAtmosphereAtDistance`: tiles outside the hull belong to an "Outside" room of effectively infinite volume, synced to the local atmosphere, which in space is 2.725 K at zero pressure. With EVA suit 01 (insulation 0.05 + 0.75, safe range 93.9 to 416.5 K) the cold-exposure term is scaled by (1 - insulation) and by pressure clamped to 0.1 kPa, so it comes to about -0.04 K/h. When body temperature is at or above 310.16 K the recovery branch runs instead and pulls it down at `StatPassiveRewarmTemp` = 15 K/h. A suit with insulation of 0.8 or more and no cooling adds 15 x insulation K/h below 101.3 kPa, which the recovery cancels above normal. So the stock game holds body temperature at about 310.16 K in vacuum whether or not the suit is cooled.

Consequence: sun heat only wins when more than 15 / `BodyHeating` = 600 W is left after cooling. Cooled suit: absorbed over 1,200 W, flux over 6,000 W/m2, inside 0.48 AU. Cooling off: absorbed over 600 W, inside 0.67 AU. At Mercury (0.39 AU, 8,948 W/m2): cooled suit nets +14.7 K/h (Overheating 310.9 K at 3 min, Heat Exhaustion 312 K at 7.5 min, Heat Stroke 314.3 K at 17 min, Organ Failure 315.7 K at 23 min); cooling off nets +29.7 K/h (2, 4, 8 and 11 min).

## Suit heat (0.8.1)

`Crew.SuitHeat`. The stock recovery makes suit cooling pointless: with cooling off you still hover at 310.16 K. Confirmed that cooling follows the suit's power state: the switched-off suit variant (`OutfitEVA01AOff`, loot `CONDEVASuit01Off`) lacks `IsWearingSuitCooled` and `IsBodySealed`. Now, for a wearer with `IsWearingEVASuit` and without `IsWearingSuitCooled`, body temperature after each step is at least its value before the step plus `StatPassiveRewarmTemp` x insulation x (1 - pressure/101.3) x hours, so the game's own uncooled-suit heating (12 K/h for suit 01 in vacuum) is kept and the recovery cannot undo it. A Harmony prefix records the temperature before the step. Sun heat is added on top. Cooled suits are untouched.

From normal in vacuum, cooling off: shade 12 K/h (Overheating 4 min, Heat Exhaustion 9, Heat Stroke 21, Organ Failure 28); Earth-distance sun 18.8 K/h (2, 6, 13, 18); Venus 25.1 K/h (2, 4, 10, 13); Mercury 56.8 K/h (1, 2, 4, 6).

Assumed cooling mechanism: a sublimator, as on real suits (about 600 W, roughly half a kilogram of water an hour). Water is not modelled by the game and a 4 litre bladder would outlast the battery, so only pump and fan power is charged (`CoolingPower`). Capacity is the same in sun and shade. A heat pump with a hot radiator was the alternative: no consumable, but 0.5 W or more of electricity per watt and less capacity in sunlight.

## Coolers as heat pumps (0.9.0)

Prefix on `Heater.Heat`, taking over only when the component has both a cold (`strSubPoint`) and a hot (`strAddPoint`) point, which is the cooler; plain heaters run the stock code. Stock cooler: 0.9 sigma A (600^4 - T_hot_side^4) with A = 2 m2, about 13.2 kW, applied to each side divided by that side's room volume (about 2 kW out of a 25-tile room); the two sides are not balanced, a vacuum hot side has effectively infinite volume so the heat vanishes, and the draw is a flat 274 W.

New: on/off by the stock rules. Cooling wanted = `Capacity` x min(1, pressure/101.3), never taking the air below 250 K. Hot side in a sealed room: cooling x (1 + 1/`Efficiency`) goes into that room's air, scaled by its pressure. Hot side outside: radiator emits 0.9 sigma A `RadiatorTemp`^4 (2,613 W at 400 K), less `RadiatorAbsorb` x flux x A x cos(angle) when the hot point faces the sun, is not eclipsed and its ray clears the hull; cooling = min(wanted, net x COP/(COP+1)). Both points in one room: no cooling, the standard draw is added to the room as heat. Electricity: the stock draw stays, and the excess of cooling/`Efficiency` over it is taken with `Powered.UserPowerExt`.

Calculated per cooler, radiator face-on to the sun: shade 1,960 W for 653 W; OKLG start 1,838 W; Mars 1,783 W; Earth 1,551 W; Venus 1,172 W; Mercury 0 W.

Agreed for a later version: separate cooling plates from radiator fins.

## Cooler power follows the lift (0.9.1)

0.9.0 used a fixed 3 W of heat per watt and a fixed 400 K radiator, which is above the Carnot limit (about 2.9) for that lift. Now: cold plate = room air - 10 K. COP = `IdealShare` x T_plate / (T_hot - T_plate), lift never taken as less than 20 K, COP capped at 12. Outside: the radiator temperature is solved (bisection) as the lowest at which 0.9 sigma A T^4 - sun load >= cooling x (1 + 1/COP), up to `RadiatorMaxTemp`; at the limit, cooling is reduced to fit. Room to room: hot side = that room's air + 10 K. Cold-side rating is `PlateCapacity` (1,000 W), independent of room size. Setting keys were renamed so stale 0.9.0 values are not picked up.

Calculated, one cooler, room at 297.5 K, radiator face-on to the sun: shade 1,000 W for 366 W (radiator 67 C); OKLG start 476 W (83 C); Mars 519 W (89 C); Earth 670 W (111 C); Venus 858 W (138 C); Mercury 284 W of cooling for 321 W (177 C, at its limit). Room to room with both rooms at 297.5 K needs 139 W, so it pays the standard 274 W.

## Heaters (0.9.2)

Same `Heater.Heat` prefix. One-sided components carrying `IsHeater` (the heater item) no longer use the stock formula, 0.9 sigma x 2 m2 x (1073^4 - T^4) = 134.5 kW divided by room volume (21 kW in 25 tiles, 2.8 kW in 185, 1.3 kW in 400), against a flat 3.96 kW draw. They now add `Output` x the device's own draw (`jsonPI.fAmount`, 3,960 W) to the room's air; with no air, to the room's structure. Other one-sided users of the component (batteries, scrubbers, RTG, reactor parts) are left to the stock code until equipment heat is done.

## On the ground (0.9.3, detection fixed in 0.9.4)

OKLG and 19 other stations are `GROUND` type; 1036 Ganymed turns once in 0.416 days, carrying OKLG round it in the orbital plane. A ship counts as on the ground if `Ship.IsGroundStation()` is true for it or anything docked to it (the game's own test in `StarSystem`). The body underneath is the one whose surface is nearest. Sun height = cos of the angle between "up" (from the body's centre through the ship) and the direction to the sun.

On the ground: the upper hull is taken to face straight up. Sun gain per room = HullEmittance x SolarRatio x flux x tiles x 0.16 m2 x height (needs `DecksRadiate`); walls get none; height <= 0 is night and counts as the body's shadow (sun light off too). Cooler radiators are taken to be on the upper hull: sun load = RadiatorAbsorb x flux x area x height, no hull shading. Crew outside are in sun unless under a deck tile. The underside still radiates as before: ships stand on legs.

Calculated for a 185-tile room at 401 W/m2: 356 W with the sun overhead, 178 W at 30 degrees, none at night; averaged over a full turn about a third of the noon figure. Previously the orbital model gave that room 83 W from one side.

### Which docks count as landed (0.9.4)

The game's `GroundStation` class is not set for every surface station: OKLG, Europa's landing zone and Ganymede's Capitol District have no class. From 0.9.4 a ship is landed when it is, or is docked to, a station within 10 km of a body's surface. Surface stations sit 1.5 km up; the nearest non-surface ones are the Venus cloud cities at 50 km.

Surface stations in the stock data: Luna (Port Shajiang), Mars (Port Yangshan, Royal Carriers Launch Facility, Arsia Mons Landing Zone), Deimos (Upsilon Docking and annexes), Ceres (Port Mojave, The Mouth, The Sarcophagus), 1036 Ganymed (OKLG), Ganymede (Port Independence, Capitol District), Europa (Atlantis Landing Zone). Docks whose scene name contains "Sub" or "Underwater" (Heifei District on Mars, Lemuria Terminal on Europa) are treated as under cover: never any sun.

Not handled: heat exchange with an atmosphere (Mars surface, Venus cloud cities, Titan); the hull still radiates as if to space.

### Crew on a landed ship or station (0.9.5)

Verified in play (0.9.4): at OKLG the Sun line reads "on 1036 Ganymed, sun 82 deg above the horizon". But crew outside were reported "shaded by the hull", because any floor tile counted as cover and open yards are floor. From 0.9.5 a landed spot is roofed only when walls or doors close it in on three of four sides within 12 tiles; the note then reads "under a roof". Untested.

## Debug log (0.9.6)

`Debug.Log` in the tuning window (off by default) writes one JSON line every `Debug.LogInterval` game seconds to `BepInEx\AdAsperaLog.jsonl`, for the ship the selected crew member is on. It measures only. Each line: time, ship, docked ships, sun, crew, every sealed room (tiles, air, pressure, structure, sunlit area), every device's average requested draw in watts since the last sample (from a prefix on `Powered.UsePower`, so it includes duty cycles; "requested" is not necessarily delivered if the batteries are flat), batteries (charge, temperature), heaters and coolers. The first line of a session records the version and all settings. The file rolls to `.old` at 20 MB.

Purpose: sizing "equipment heat from electricity" against real ships. Offline tally of stock ship files (nameplate, everything on, heaters and reactor parts excluded): Salvage Pod 12.1 kW of which antenna 8.9; Local Ferry 21.5 (antennas 17.9); Vector3 36.5 (antennas 32.3). Without antennas a starter pod is about 3 kW.

## Equipment heat, antennas, idle draw (0.9.7)

Measured on the author's ship with the 0.9.6 log (two antennas, no active sensors): 26.8 kW requested, 26.7 kW lost by the batteries. Antennas 17.8 kW continuous (outside the hull), heater 3.95 kW while idle, nav 2.0, two idle coolers 0.55, turbo pump 0.54, optical + IR sensors 0.9.

Game facts: a transponder antenna only sets one flag (`bXPDRAntenna`); nothing counts them. Patrols notice a ship with an antenna at 450 km. `CrewSim.ATC_MAX_RANGE` = 0.0668 AU (10 million km). `AIShipManager.ShipATCLast` is the player's current traffic control. `Ship.RCS_FUDGE = 100` multiplies RCS thrust (left alone).

All of it is a prefix on `Powered.UsePower(coUs, ref fAmount)`:
- **Antennas** (`IsAntennaXPDR`): one per ship transmits, the others draw `Antennas.Standby`. The sender draws standby + (rated - standby) x min(1, Margin x (d / 10 million km)^2), d = distance to traffic control. `Antennas.IndoorHeat` (10%) of the draw goes to the nearest sealed room within three tiles.
- **Idle heaters and coolers** draw `Equipment.IdleDraw` (10 W) instead of the full rate.
- **Equipment heat**: any other installed device adds what it draws x `Equipment.Share` to its room's air (structure if no air). Devices in vacuum or in a wall give nothing. Skipped: batteries, reactor parts, anything on a station (assumed to have its own cooling plant).
- **Coolers**: `PlateCapacity` default 3,000 W (was 1,000; saved configs keep the old value) and `RadiatorArea` 3 x the stock 2 m2.

Decisions: nav stays at the stock 2 kW; RCS untouched; the 8-hour battery figure was a guess, not a target. Offline model of 17 stock ships is in `balance/model.py` (rough: hull loss 5 W per tile, devices placed by type). Untested in game.

## Tooltips and time skips (0.9.8)

Hover tooltips: coolers show cooling and power, radiator temperature (with "in sun" / "at its limit"), and duty; heaters show output and duty; antennas show primary or backup and their draw. Duty is a running average over about ten minutes (`Worked`), so it starts at zero after a load.

Antenna facts: the stock game has an Off variant (`ItmAntenna01Off`) but no control of its own for it. The standard antenna is `IsSignalable`, so a wired switch turns it off (`IsSignalOff` makes `Powered.Run` shut it down); the hardened antenna is not signalable. An Off antenna does not count for the transponder (`TIsXPDRAntOn` forbids `IsOff`). Switching the primary off makes a backup take over within five seconds.

Time skips: after a skip `CondOwner.CatchUp` resets each heater's clock (so heaters and coolers do nothing for the gap) but `Powered.Run` charges the whole gap in one call. From 0.9.8 a power call covering more than five seconds gives no equipment heat (the electricity is still charged, at the adjusted antenna and idle rates). Batteries already ignore steps over five seconds. Net effect: thermal state is frozen across a skip.

## Antenna control panel (0.9.9)

Stock antennas have no interactions, so nothing can switch them off or link to them. `AntennaPanel.Ensure` (from the `Powered.Run` postfix, once per item) adds, per installed antenna: an interaction `GUIAdAsperaAntenna` (a clone of `GUISensor` with `CTTestThem = TIsXPDRAnt`, registered in `DataHandler.dictInteractions` on first use) and a "Panel A" settings map copied from `SensorUI` (prefab `GUIOnOff`, title "Antenna"). The knob sets the game's own `IsOverrideOff` / `IsOverrideOn`; `Powered.Run` then shuts the antenna down to its Off variant, which does not count for the transponder. The game copies the settings map across the variant swap; the interaction is re-added to the new item on its next power tick. No signal input was added. Unverified: whether the "use" point (half a tile from the antenna, outside the hull) can be reached from indoors; the interaction allows two tiles.
