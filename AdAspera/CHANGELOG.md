# Ad Aspera Per Ostra: changelog

What changed for players in each version, newest first. For game version 1.1.0.13.

A note on settings: when a version changes a standard value, a config file you already have keeps your old value. Press "std" beside the setting in the tuning window (F8) to pick up the new one.

## 0.23.0

Everything since 0.12.0, the last version on the Workshop. Now for game version 1.1.0.13 only.

**Planets and light**

- **Worlds as you would really see them.** Planets and moons are drawn from where your ship is: they grow as you come closer, are lit from where the sun really is, move round the screen as you go round them, and have a view of their own from low orbit. Air shows as a thin glowing ring with the sun behind it. Saturn's rings pass in front and behind. Going down, haze closes in and clears into drifting clouds, or the ground comes up. The mod is about 12 MB larger for the paintings. Setting: Planets, `TrueViews`.
- **Moons and dwarf worlds that had no backdrop** now have one, with their planet behind them where it really is: Jupiter behind Io, Saturn behind Titan, Earth behind Luna. Phobos, Deimos and Jupiter's small moons are the lumps they really are.
- **Air colours the sunlight on your ship:** warm yellow in the clouds of Venus, orange when the sun is low, blue sunsets on Mars. Setting: Sun, `AirLight`.
- **Whiter sunlight in space, and yours to choose.** `SpaceSunWarmth` runs from white (0) to the game's yellow (1) and beyond; `SpaceSunBrightness` sets how bright.
- **Moonlight.** A planet or moon close by throws sunlight back onto your ship, in its own colour. Setting: Sun, `Moonlight`.

**Flying**

- **Smooth air.** Every planet's air thins steadily with height, where the game's ended in a wall, so drag and heating start faintly and build. It is as deep as before, and rotor ceilings are about the same. `RealHeights` (Atmosphere, off as standard) makes the air as deep as measured instead: harder flying.
- **Lift from the hull, if you want it.** With `RealLift` on (Atmosphere, off as standard), pointing the nose above your direction of travel makes the air lift the ship, more so with aerodynamic walls. Heavy ships can fly on it and glide, a small tilt no longer costs a great deal of drag, and letting go of the throttle no longer brakes you so hard. Turning side on still does. Rotors are unchanged. Light winged ships lose the lift they had with the nose level.
- **Ships stay with stations and moons.** A ship flying free near a planet or moon is carried along with it, and stepped accurately at any time speed. Before, a ship left beside a station slid tens or hundreds of kilometres off it in an hour. Settings: Orbits, `CarriedGravity` and `AccurateStep`.
- **Hold station flies the ship.** The autopilot matches the target's speed with your thrusters or rotors, then keeps the ship within about 2 m in orbit. Beside a Venus cloud city it holds you up against gravity, given the thrust: the throttle slider is its limit, so turn it up. Holding costs gas, about 20 kg an hour for an 85 t ship in low orbit. Setting: Orbits, `HoldStation`.
- **True velocities, and clean releases.** Speeds shown beside a station no longer flicker, and coming off an orbit no longer kicks the ship. Settings: Orbits, `FreshVelocity`, `ConsistentGravity` and `CleanRelease`.
- **More traffic round the Venus cloud stations.** Ships that fly on rotors alone launch where their rotors can hold them, turn down jobs above the air, and fly when they leave their course. Ships that dock and leave play no longer fall through the planet. Settings: Traffic.

**Time skips**

- **Skipped hours count.** Rooms, walls, tanks, equipment heat, heaters, coolers and thermostats carry on through a fast-forward as they would in play, and equipment in a hot room wears. Heaters and coolers are charged the electricity they really used on the way. Batteries' own heat, breathing, scrubbers, fires and leaks are still left out. Setting: TimeSkip, `Simulate`.
- With Able Spacer, someone on watch stops the skip when a device breaks down in the heat or a room gets dangerously hot or cold.

**Heat, gas and suits**

- **Radiators need a clear view of space.** A cooler's radiator facing your own hull, a docked ship or another radiator within 10 tiles sheds less, so the cooler draws more power. An ordinary flank costs nothing.
- **EVA suits clear CO2 wherever you stand.** The game's scrubber could stop without a word in open space or on an asteroid. Setting: Crew, `SuitScrubber`.
- **The refuel kiosk leaves your gas alone** when you press Accept without buying any, and no longer takes gas out of a tank that is over its rating.
- **The big nitrogen tank is lighter:** 4.0 t empty, not 6.7 t.
- **Fix: air through a door no longer makes or loses heat** in a long step, such as a time skip.
- **Fix: ships no longer cook in the game's ship editor.** It puts them at the middle of the sun; sunlight is now left out there.

## 0.12.0

**Outside air**

- A ship inside a planet's atmosphere trades heat with the air outside, through its hull. Hull insulation is made for vacuum and works poorly with gas in it, so a ship at a cloud city drifts towards the outside temperature over hours: your heaters or coolers have to carry it.
- Radiators shed into the air as well as by glowing, so coolers do more in an atmosphere, and more still in moving air. Air hotter than the radiator can run means no cooling.
- Speed heats. Air brought to rest against the hull is hotter than the air round it: nothing you would notice at 50 m/s, about 425 K hotter at 1 km/s. In a fast aerobrake the coolers stop working and the hull warms.
- Stations are not affected. Settings under Atmosphere: `Enabled`, `HullAirU`, `BrakingHeat`. Not yet played.

**Equipment**

- Powered equipment suffers in a hot room. Above 60 C it wears faster the hotter it gets; at 85 C it shuts itself down and stays off until the room has cooled 10 degrees. Nav consoles, the RCS distributor and lift rotors take 10 degrees more. Vents, heaters, coolers and batteries are not affected. Settings: `HotRoomsHurt`, `WearTemp`, `TripTemp`, `CriticalMargin`.
- Scrubbers and air pumps idle when they have nothing to do, as heaters and coolers already did. The game charges them the full rate all the time.
- A scrubber set going by its sensor runs a full five-minute cycle, so it no longer flickers on and off at the alarm's threshold. Setting: `ScrubberCycle`.
- Powered vents draw 5 W. A vent is a sensor and a louvre, not an air pump.
- Exercise machines draw what real ones do: a treadmill 1 kW, a strength trainer 100 W. The person working out warms the room instead, by about 700 W.
- Equipment that warms its room by what it draws no longer also heats it as a red-hot plate, which the game did for a few devices whether they were working or not.
- The CO2 scrubber and its cartridge are described as the regenerable unit they behave as.

**Crew**

- Someone working out breathes about six times harder: more oxygen used, more CO2 given off. The game has everyone breathe at one rate. Setting: `ExerciseBreathing`.
- Breathing rises with weight underfoot: half again for each g above 1, while up and about. Nothing extra asleep or in a sealed suit. Setting: `WeightBreathing`.

**Fixes**

- AI cargo units were being treated as ship batteries, and overheated and burned as soon as they were loaded in. They are left alone now.

**Other mods**

- Ship's Water: its Water Recycler stays switched on at 5.8 kW whether or not it has water to treat. With Ad Aspera it idles at 10 W until it is treating.

## 0.11.11

- Muscle atrophy follows gravity. The game wastes everyone at one rate wherever they are. Now it is the full rate when weightless, slower under a body's pull or a long burn, and nothing from about Mars gravity up: roughly a third of the rate at Port Shajiang on Luna, none at the Mars ports, and close to full on small bodies like Ceres, Deimos and the rock K-Leg sits on. Orbital stations count as weightless, as the game has them. Settings: `GravityAtrophy`, `AtrophyFreeG` under Crew.
- Gas bottles, canisters and the big nitrogen tank weigh what a composite vessel of their size and rating would. The 3 L oxygen bottle is 2 kg (the game says 11), the 787 L gas canisters are 230 kg (70 to 115), and the 40 m³ nitrogen tank is 6.7 t (1.5 t). Vessels already in a save are corrected when the mod first sees them. Setting: `TankWeights` under Thermal.
- Pressure vessels have a shell that holds heat in proportion to its weight. It soaks up the heat of a fill and the chill of a drain, then passes it to the room. Filled slowly from empty, the oxygen bottle ends about 25 °C warm. A fast fill spikes the gas, which then cools into the shell over a minute or so: top it up once it settles. The heat view shows the shell's temperature. Settings: `ShellHeat`, `ShellCoupling` under Thermal (`ShellHeat` 0 = gas only, no shell).
- Filling a tank from another tank or a pump no longer overheats it. The compression heating now follows the temperature of the gas coming in, where before it fed on the tank's own rising temperature. An empty tank filled from room-temperature gas now tops out near 137 °C, where it used to reach over 210 °C.
- The sun indicator in the PDA's heat view sits at the bottom right of the screen, where it used to sit top centre. If you had moved it yourself, it stays where you put it. Settings: `SunIconX`, `SunIconY` under Display.
- Landed at a ground station, the indicator also says how many W/m² the sun is putting on the upper hull. Before it gave only the sun's height.

## 0.11.5

**Batteries can fail**

- **Thermal cutout.** At 75 °C a battery disconnects itself: it gives no power and takes no charge until it has cooled to 60 °C. Expect the lights to go out before anything catches fire. The cutout can fail: 1 time in 1,000 for a battery in perfect condition, about 1 in 25 at half condition, 1 in 3 for one that is nearly scrap. Nothing announces a failed cutout.
- **Failure in stages**, set by temperature alone, so cooling a battery stops it:
  - **Leaking, from 90 °C.** Its charge turns to heat inside it.
  - **Venting, from 140 °C.** It dumps its charge as oxygen and smoke into the room.
  - **Burning, from 180 °C.** Everything left comes out as heat over about ten minutes, and it lights the room if there is air. It carries its own oxygen, so vacuum does not put it out, and nor does an extinguisher.
- **Batteries cook slow or hot.** Each time one overheats past 90 °C, how badly it leaks is settled for that occasion, and you only see it in how fast the temperature climbs. Most cook slowly, and a battery cut off from its load cools again. Some cook hot and need cooling. A few run away. A worn battery is likelier to do the worse things.
- **Fans fail at 100 °C.** Past that only 15% of their cooling remains. Cooling a battery with cold gas has to start early to work.
- **Charge has to go somewhere.** Damage shrinks what a battery can hold, and the charge that no longer fits is trapped inside, to come out as heat or be vented. A flat battery is a safe battery.
- **A failing battery runs its course.** While it is hot and has energy inside, it cannot be wrecked, by overheating or by a wrench. The damaged battery is what is left when it has burnt out.
- **A wrecked battery keeps its charge** through being wrecked and repaired. One found already wrecked, as on a derelict, came back from repair full; now four in ten are flat, three in twenty are full, and the rest hold somewhere from 8% to 80%.
- The battery's info panel has a State row.

**Readouts**

- A cooler's readout says how many watts the sun is adding to its radiator, where it used to say only "in sun".
- The PDA's heat view shows structure temperature on walls and floors, where it used to show only the room's air.

**Settings**, all in the F8 window. Under Batteries: `Runaway`, `LeakRate`, `LeakHot`, `LeakRunaway`, `LeakOdds`, `VentTemp`, `VentTime`, `IgniteTemp`, `BurnTime`, `Cutout`, `CutoutTemp`, `ReconnectTemp`, `CutoutFailure`, `CutoutFailureWorn`, `FanLimit`, `FanPassive`, `SalvagedCharge`. Under Walls: `HeatView`.

For other mods: a battery's temperature is the item's `StatSolidTemp`. Set it and the battery takes the new value.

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
