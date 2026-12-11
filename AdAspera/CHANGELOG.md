# Ad Aspera Per Ostra: changelog

What changed for players in each version, newest first. For game version 1.1.0.4.

A note on settings: when a version changes a standard value, a config file you already have keeps your old value. Press "std" beside the setting in the tuning window (F8) to pick up the new one.

## 0.11.5

- Fixed: a venting battery let almost nothing out. By the time one is hot enough to vent, overheating has usually trapped most of its charge, and only the charge it could still deliver was vented. All of it vents now, as oxygen and smoke into the room.
- **Batteries cook slow or hot.** Each time a battery overheats past 90 °C, how badly it leaks is settled for that occasion, and nothing says which it was: you see it in how fast the temperature climbs. Most cook slowly, and a battery cut off from its load cools again. Some cook hot, three times the leak, and need cooling. A few run away, ten times. A battery in perfect condition cooks hot 3 times in 10 and runs away 1 in 10; one that is nearly scrap, 4 in 10 each. Cooling below 90 °C clears it. Settings under Batteries: `LeakHot`, `LeakRunaway`, `LeakOdds`.
- Fixed: a failing battery stopped dead part-way. Overheating wore it down until the game swapped it for a damaged battery, and its heat, its trapped charge and the failure itself went with the swap, usually just after it began to vent. A battery that is failing with energy still inside now stays a battery until that energy is spent: it leaks, vents and burns out, and the damaged battery is what is left afterwards. Nor does damage from anything else finish it early: a hot, failing battery cannot be wrecked, with a wrench or otherwise, until it has burnt out or been cooled.

- **A wrecked battery keeps its charge.** An electronic fault kills a battery without touching what is in it, and repairing it brings the charge back with it. The game already did this for a battery wrecked in play. One found already wrecked, as on a derelict, came back from repair full; now four in ten are flat, three in twenty are full, and the rest hold somewhere from 8% to 80%. `SalvagedCharge` under Batteries turns this off.

## 0.11.4

- The PDA's heat view now shows structure temperature on walls and floors, where it used to show only the room's air, and refreshes every two seconds while it is up. `HeatView` under Walls turns this off.

## 0.11.3

- A cooler's readout now says how many watts the sun is adding to its radiator, where it used to say only "in sun". Docked at a ground station every radiator takes some sun by day, and far from the sun it is a few tens of watts.

## 0.11.2

- **Batteries disconnect when hot.** At 75 °C a battery's cutout opens: it gives no power and takes no charge until it has cooled to 60 °C. With nothing passing through it, it stops heating itself. Expect the lights to go out before anything catches fire.
- **The cutout can fail.** Each time a battery overheats there is one chance of the cutout sticking shut: 1 in 1,000 for a battery in perfect condition, about 1 in 25 at half condition, about 1 in 7 at a quarter, and 1 in 3 for one that is nearly scrap. A stuck cutout stays stuck until the battery has cooled. Nothing announces it: the info panel says DISCONNECTED when the cutout has worked, and a battery that is past 75 °C and still connected is one whose cutout has not.
- **Fans fail at 100 °C.** Past that only 15% of their cooling remains, as still air against the case. Cooling a battery with cold gas has to start early to work.
- Settings under Batteries: `Cutout`, `CutoutTemp`, `ReconnectTemp`, `CutoutFailure`, `CutoutFailureWorn`, `FanLimit`, `FanPassive`.

## 0.11.0

- **Batteries fail in stages.** An overheated ship battery no longer just takes damage. What it does depends only on how hot it is:
  - **Leaking, from 90 °C.** Internal shorts turn its charge into heat inside it, slowly at first and faster as it warms. How much heat depends on how much is in it and how hot it is: a well-charged battery near venting makes more than it can lose and carries on, while one with less behind it cools once it is cut off from the power passing through it.
  - **Venting, from 140 °C.** The relief valve opens and the battery dumps its oxygen, and some smoke, into the room. The charge that oxygen would have delivered goes with it. A full standard battery holds about 500 mol of oxygen, enough to raise a small compartment's pressure by a quarter of an atmosphere and make everything in it readier to burn.
  - **Burning, from 180 °C.** Everything left in it comes out as heat over about ten minutes, and it lights the room if there is air. It carries its own oxygen, so vacuum does not put it out, and nor does an extinguisher.
- **Charge has to go somewhere.** When damage of any kind shrinks what a battery can hold, the charge that no longer fits is trapped inside, and comes out as heat once the battery is hot. A flat battery is a safe battery.
- **Cooling stops it.** Each stage ends when the battery drops back below its temperature. Flood the room with cold gas and the fans carry the heat away.
- The battery's info panel has a State row. Settings under Batteries: `Runaway`, `LeakRate`, `VentTemp`, `VentTime`, `IgniteTemp`, `BurnTime`.
- For other mods: a battery's temperature is the item's `StatSolidTemp`. Set it and the battery takes the new value.

## 0.10.0

- **New hull starts cold.** A compartment you build comes in at the temperature bare hull settles to in sunlight at your distance from the sun (278 K at Earth's distance, about 205 K at 1.85 AU), not at room temperature. Bolt on a big one and the ship has to warm it through. Tanks and equipment outside the hull now radiate to that same temperature in place of a fixed 280 K.
- **Fixed: hull work threw away the walls' heat.** Building or removing a wall or door made every compartment forget how warm its structure was and start again from its air temperature, so a ship vented for construction came back far colder than it should. Wall temperature is now kept through rebuilds, including for a compartment left open to space and sealed again.
- **Sunlight in the PDA's heat view.** With the heat view on, the outer walls the sun is landing on are traced with a line, brighter the more squarely it lands. Walls in the ship's own shadow, behind a docked ship, or in a planet's shadow get none. Any ship or wreck in view is traced, so you can see a derelict's sunlit side before you step out.
- **Sun indicator.** A sun symbol at a fixed place on screen, shown with the heat view:
  - in space, a ray shows which way the light travels across the deck plan, with the strength in W/m²;
  - a ring round the sun means a planet or moon is in the way, and names it;
  - landed, a ground line is drawn under the sun and the ray is drawn at the sun's height above the horizon, since the light then falls on the upper hull. Night shows the ring.
- **Sunlight follows changes to the hull straight away.** Take out a wall, or open a door or airlock, and the sun's light through the gap is redrawn at once. In the stock game the sun's light kept its old shape until the ship next turned, because only lamps within a few tiles of the change are redrawn.
- These are markers only. Nothing about the heat itself has changed.
- **Experimental, off by default: reflected sunlight.** Where a sunbeam comes in through a gap in a hull, crosses floor and lands on a wall, the compartment round that spot is softly lit by the reflection, in the colour of the surface it landed on. A dark hull reflects little. Switch it on with `Enabled` under Bounce in F8, and watch your frame rate near big wrecks; `MostLamps` caps the cost. Light passes windows and open doors, as it does for the game's own lamps. It is off when landed.
- `SunMarkers` under Display turns them off; `SunIconX` and `SunIconY` move the indicator.
- The F8 help for equipment heat now says where the heat goes in a room with no air.

## 0.9.10

- **Readings now appear where you can see them.** Select a battery, cooler, heater or antenna and the game's item info panel shows its temperature, cooling, power, radiator temperature, duty, or antenna role. Point at a row for an explanation. Earlier versions put these in a tooltip the game only uses in inventory and trade screens, so they never showed.
- **Reactor rooms are safe.** Devices rated above 10 kW (reactor parts, field coils, laser arrays, the cargo AI) no longer count as equipment heat; they keep the game's own rule. Without this a running reactor would have cooked its room. New setting `Largest` under Equipment.
- A time skip of more than a minute now leaves room, tank and battery temperatures exactly as they were.
- If a game update removes something the mod hooks into, only that part switches off and the log names it; the rest keeps working.
- A fault is logged once instead of every tick.
- Less work every frame for the sun lighting.

## 0.9.9

- Antennas have a control panel with an on/off knob. The stock game gives them no controls at all. Switch the primary off and a backup takes over; switch them all off and you are flying dark.

## 0.9.8

- Hover over a cooler to see its cooling, power, radiator temperature and how much of the last ten minutes it has been working. Heaters show output and duty. Antennas show whether they are the primary or a backup, and their draw.
- Fixed: after a time skip, a room could be hit with hours of equipment heat at once. Temperatures are now left as they were across a skip.

## 0.9.7

- **Equipment warms its room.** Installed equipment gives off the electricity it draws as heat: a nav station is a 2 kW heater on the bridge. In a sealed room with no air the heat goes into the room's walls and deck instead. Only equipment open to space or mounted on the outside of the hull warms nothing indoors. Devices have no temperature of their own yet, so they do not overheat. Stations are unaffected.
- **Antennas use far less power.** One antenna is the primary and any others are backups on 150 W. The primary's power rises with distance from traffic control: 150 W around a station, the full stock rating about 3 million km out. Expect a small ship's battery to last several times longer near a station.
- **Idle heaters and coolers draw 10 W.** The stock game charges them the full rate whenever they are switched on.
- **Coolers are stronger.** Each takes 3,000 W out of a room (was 1,000) and has a radiator three times the size, so stock ships can shed the heat their equipment now makes. New setting `RadiatorArea`. If you have an older config, press "std" beside `PlateCapacity`.
- The tuning window shows equipment heat per room and what the antenna is drawing.

## 0.9.6

- Debug log: tick `Log` under Debug in the tuning window to record what every device draws, room and battery temperatures, sun, heaters and coolers to `BepInEx\AdAsperaLog.jsonl`. It changes nothing in the game. Useful when reporting a problem.

## 0.9.5

- Fixed: crew standing outside at a ground station were always counted as shaded. On the ground you are now in the sun unless walls close you in.

## 0.9.4

- Fixed: sunlight for landed ships did not apply at OKLG and several other surface stations. It now applies at every station that rests on a surface. Docks below ground or under water never see the sun.

## 0.9.3

- **Landed ships.** At a ground station the upper hull faces the sky: sun by day, stronger the higher it is, and none at night. OKLG's day is about ten hours. The underside still loses heat, since ships stand on legs.

## 0.9.2

- **Heaters** are plain electric heaters: 3,960 W of heat for 3,960 W of electricity in any room. The stock heater is several times stronger in a small room and much weaker in a large one.

## 0.9.1

- Cooler power now depends on how hot the radiator has to run: cheap in shade, costly in sun. Settings renamed: `PlateCapacity`, `IdealShare`, `RadiatorMaxTemp`.

## 0.9.0

- **Coolers are heat pumps.** Heat taken from a room, plus the electricity used, has to leave by the hot side. A hot side facing outside is a radiator, and sunlight on it makes the cooler work harder. Which side of the ship your coolers are on now matters.

## 0.8.1

- **Suit cooling matters.** A suit with its cooling off in vacuum traps your body heat. In the stock game body temperature recovers by itself even in vacuum. Setting `SuitHeat` turns this off.

## 0.8.0

- **Crew in sunlight.** Crew outside the hull in direct sun are warmed by it. A cooled suit carries the heat away and uses extra suit battery to do it. Shade is unchanged.
- The plugin id changed to `com.badmojo.ostranauts.adaspera`. Settings from an older config file are not carried over.

## 0.7.5

- Battery and tank temperatures show in the hover tooltip and on the PDA heat overlay.

## 0.7.3

- Fixed: buying gas at a station could fill a tank far over its rating and burst it. A station now delivers gas at room temperature, and a refilled tank holds no more than its rated pressure.

## 0.7.1

- Fixed: full canisters could burst in an ordinary warm room. Tanks now tolerate 10% over their rated pressure. (An earlier build allowed 25%; if your config still says 1.25, press "std" beside `BurstMargin`.)

## 0.7.0

- Renamed from "Gas Physics" to "Ad Aspera Per Ostra". The DLL is now `AdAspera.dll`; delete `GasPhysics.dll` if you have it.

## 0.6

- **Sunlight.** Outer walls facing the sun gain heat, with shadows from the ship's own hull and from anything docked, and eclipses behind planets and moons. Strength falls with distance from the sun.
- The game's sun lighting now comes from where the sun really is.

## 0.5

- Tuning window (F8): every setting as a slider, with live readings.

## 0.4

- **Batteries** warm up as they charge and discharge, shed heat through fans that need air, and are damaged if they overheat.

## 0.1 to 0.3

- **Air flow** between rooms depends on the opening and the size of the rooms.
- **Tanks** heat when filled, cool when drained, and drift towards the temperature of their room.
- **Walls and structure.** Rooms have a structure that stores heat, shared walls conduct it, and the hull loses it to space.
