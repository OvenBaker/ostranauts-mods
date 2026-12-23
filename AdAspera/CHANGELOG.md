# Ad Aspera Per Ostra: changelog

What changed for players in each version, newest first. For game version 1.1.0.7 (also runs on 1.1.0.4).

A note on settings: when a version changes a standard value, a config file you already have keeps your old value. Press "std" beside the setting in the tuning window (F8) to pick up the new one.

## 0.21.0

Test build. Not released.

- **Lumpy moons.** Phobos and Deimos now appear beside Mars, as the lumps they really are: approach one from its night side and it stands dark against the stars. Jupiter's small moons too (Amalthea, Thebe, Metis, Himalia, Elara, Pasiphae, Carme, Sinope, Lysithea and Ananke), and Achilles, Patroclus and Ultima Thule.

## 0.20.0

Test build. Not released.

- **Planets behind their moons.** Near a moon you now see its planet too, where it really is and as large as it really looks: Jupiter behind Io, Saturn and its rings behind Titan, Earth behind Luna. Moons come into view as a small dot from far out, where Europa, Ganymede, Titan and Luna used to appear suddenly in their planet's place.

## 0.19.0

Test build. Not released.

- **Backdrops for worlds that had none.** Io, Callisto, Rhea, Iapetus, Dione, Tethys, Enceladus, Mimas, Triton, Vesta and Pluto have paintings of their own, and ten far dwarf worlds and large asteroids borrow them in their own colours. Before, you saw their planet or empty space. Their reflected light on your ship has their colour too. The mod is about 4 MB larger again.

## 0.18.0

Test build. Not released.

- **True views of every world.** Mercury, Earth, Luna, Mars, Ceres, Jupiter, Europa, Ganymede, Saturn, Titan, Uranus and Neptune are now drawn as Venus is: they grow as you come closer, are lit from where the sun really is, and have a view of their own from low orbit. Saturn has rings that pass in front of it and behind it, with its shadow across them. Moons without air have no glow, and coming down over them you see the ground. The mod is about 8 MB larger for the paintings.

## 0.17.3

Test build. Not released.

- **Fix: blocky clouds.** The clouds of Venus are smoothed, where on a large screen their square pixels showed.

## 0.17.2

Test build. Not released.

- **Fix: Venus blinking out for a frame** while time is skipped fast.

## 0.17.1

Test build. Not released.

- **Fix: black sky at Venus.** With `TrueViews` on, the stars and Venus could be missing altogether. Venus is now drawn in a sturdier way, and if nothing shows, the game's own picture comes back by itself.

## 0.17.0

Test build. Not released.

- **Air colours the sunlight on your ship.** Warm yellow in the clouds of Venus, orange when the sun is low, and other colours for the other worlds: Mars has blue sunsets. The light changes smoothly on the way down, where the game changes it all at once, and fades at sunset. The Venus stations look warmer, without the game's blue shadows. Setting: Sun, `AirLight`.
- **Whiter sunlight in space, and yours to choose.** `SpaceSunWarmth` runs from pure white (0) to the game's yellow (1) and beyond. `SpaceSunBrightness` sets how bright it is.
- **Moonlight.** A planet or moon close by throws sunlight back onto your ship, in its own colour: strong low over the day side of Venus, faint from Jupiter, nothing from a dark side. Setting: Sun, `Moonlight`.
- **Venus is drawn where it really is.** It moves round the screen as you go round it, so its lit side, the sun and the moonlight agree.

## 0.16.0

Test build. Not released.

- **Venus as you would really see it.** The game shows a globe of one size at every distance and then cuts to clouds. Now Venus grows as you come closer, and is lit from where the sun really is: full by day, half-lit at the day-night line, and with a thin glowing ring of haze when the sun is behind it. From low orbit you look down on the cloud tops. Going down, haze closes in and clears into the clouds round the stations, which now drift, and stream past faster the faster you fly. By night the clouds are dark. Only the picture changes. Setting: Planets, `TrueViews`, on as standard. The other planets still have the game's own pictures.

## 0.15.0

Test build. Not released.

- **Smooth air.** The air of every planet now thins steadily with height. The game keeps the pressure at a few heights and draws straight lines between them, so its air was too thick in between and most planets' air ended in a wall. Each planet's air is still as deep as in the game, and the pressure at the game's own heights is unchanged. Drag and heating now start faintly and build. Rotors hold up a little better in thin air to make up for it: with rotors in auto, ceilings over Venus are within about 12 km of the old ones. The lightest ships flown by hand can hover about 20 km higher than before.
- **Realistic heights, if you want them.** Setting: Atmosphere, `RealHeights`, off as standard. On, the air of Venus, Earth, Mars, Titan and the giant planets is as deep as measured: about 118 km over Venus, where the game has 350. The nav map's band of air follows. It is harder flying. Ships brake much lower and much harder, a drop from high up can kill the crew, and rotors reach only about 100 km above Venus (`RotorThinAir` sets how far).

## 0.14.1

Test build. Not released.

- **For other mods: a ship's orbit can be stepped from outside** (`OrbitFrame`), which Flight Plan uses when time is skipped. Nothing changes without a mod that uses it.

## 0.14.0

Test build. Not released.

- **Ready for coolers that share a radiator**, which Torchship 0.8.0 adds. The radiator settles at one temperature, where it sheds the heat and the electricity of every cooler on it and any sunlight. So it runs hotter than with one cooler, and each cooler draws more power. At its limit every cooler gets the same share of what it wants. A cooler with a radiator of its own, and the stock cooler, work exactly as before.
- **The "View" line's help says what a blocked view does.** A blocked radiator sheds less, so it runs hotter, and the cooler draws more power because of that.

## 0.13.0

Test build. Not released.

- **Radiators need a clear view of space.** A cooler's radiator that faces your own hull, a docked ship or another radiator within 10 tiles now sheds less heat, so it runs hotter and the cooler draws more power. The check is generous. Up to a quarter of the view blocked costs nothing, so an ordinary flank, a mast or a neighbour in the same row changes nothing. In a yard walled in all round the radiator keeps half its view: a full-size cooler there moves 2.9 of its 3 kW, for 3.4 kW of power instead of 1.3. It does not apply on the ground, where radiators are on the upper hull. In an atmosphere it takes away only the heat the radiator sheds by glowing, not what the air carries off. The item info panel has a new "View" line on a cooler with an outside radiator. Setting: Coolers, `RadiatorClearance`.
- **Ready for coolers and radiators that come apart.** Torchship 0.7.0 adds coolers that stand in one wall with their radiator in another. Ad Aspera works them out as it does the stock cooler. On its own Ad Aspera adds no parts.
- **For other mods: insulating jackets with a cooling head on gas vessels** (`TankJackets`), which Torchship's cooling sleeves use. Nothing changes without a mod that uses it.
- **Pressing Accept at the refuel kiosk without buying gas leaves your gas alone.** It used to bring the first bottle or tank of each kind to room temperature, and let gas out of it if it was then over its rating.
- **The refuel kiosk no longer takes gas out of a tank that is over its rating.** The game did, on any Accept, whether or not you bought gas. A tank filled cold that had since warmed up could lose a third of its load. Now it keeps what it holds and is given no more.

## 0.12.12

Test build. Not released.

- **The big nitrogen tank is lighter: 4.0 t empty, not 6.7 t.** The 7x7 tank is built into the deck, so the deck framing it stands in for now comes off its weight. Tanks already in your save change the first time you play it. This is a first figure and may change. Bottles and canisters weigh what they did. Setting: Thermal, `TankWeights`.

- **EVA suits clear CO2 wherever you stand.** A suit's scrubber now keeps the CO2 it takes out of your helmet in its own filter, as real suits do. The game's scrubber had to hand it to the compartment you stood in, or to a bottle or canister lying at your feet, and where it found neither it stopped altogether: the suit showed nothing wrong while CO2 built up in the helmet (seen while mining an asteroid). It takes what the game's takes when it works, all of it every second, and suits that also filter CO, acid, ammonia and smoke do the same with those. Setting: Crew, `SuitScrubber`.
- **Suit CO2 log.** If anyone sealed in a suit has more than 0.8 kPa of CO2 in their helmet, what the suit's air pumps are doing and where the wearer stands go to `AdAsperaLog.jsonl` every 10 seconds, with a line in the BepInEx log, so the cause can be found. Setting: Debug, `SuitCO2Log`.

- **More traffic round the Venus cloud stations.** About a third of the scavengers the cloud stations send out (the Sundancer among them) fly on lift rotors alone, with no thrusters, and the game kept losing them: some were launched hundreds of km above the clouds and fell, and others were sent on jobs up to the orbital station or its derelicts, where they had nothing to fly on and were given up with their pilots. Now a rotor ship launches just above its home station when its launch spot is too high for its rotors, and turns down jobs where the air is too thin to hold it up. Setting: Traffic, `RotorShipsStayInAir`.
- **Rotor ships fly when they leave their course.** Pulling away from a station, dodging another ship or closing on a target off its plotted course, a ship with rotors and no thrusters had no thrust at all and fell, even in thick air. It now flies on its rotors, with the game's own piloting. Setting: Traffic, `RotorHandFlying`.
- **Ships that dock and leave play stay at the station.** An AI ship that docks at a station and is taken out of play used to carry on falling: at a cloud station or a ground station it went through the planet and out into space. It now waits beside the station until the game uses it again. Ships already flung away in your save come back as soon as you play it. Setting: Traffic, `ParkedShips`.

- **Orbits: ships stay with stations and moons.** A ship flying free near a planet or moon is now carried along with it, as stations, derelict fields and docked ships always were. Before, it felt a steady push away from everything orbiting with it (about 6 mm/s² near Earth, 11 near Venus, 25 near Titan, 110 near Ganymede), and slid away from stations and off its orbit: kilometres in minutes near the moons of Jupiter and Saturn. Left alongside a station at normal speed, a ship now ends an hour a few kilometres off it in low Earth or Venus orbit instead of 90 to 190 km, and a few hundred metres off round Titan or Ganymede instead of hundreds of kilometres. The pull, the gravity felt aboard and plotted courses are unchanged. Setting: Orbits, `CarriedGravity`.
- **Orbits: steady at any time speed.** The game steps a free ship with one pull held fixed for the whole frame, taken from where the ship was at the start of the frame to where the planet will be at its end. At 16x every frame is 16 times longer, and a ship left alongside a station in low orbit slid 110 to 220 km off it in an hour (Earth, Venus, the Moon), and a few km at normal speed. Now each frame is stepped with the pull worked out properly across it: a ship co-orbiting with a station ends an hour within about 5 m of it, at normal speed or 16x, round any planet or moon. Thrust, the gravity felt aboard, AI flying, plotted courses and everything on a fixed orbit are as before. Super fast-forward is left to the game. Setting: Orbits, `AccurateStep`.
- **Hold station uses less gas.** With nothing pushing the ship off station any more, the hold-station autopilot needs about 20 kg an hour for an 85 t ship in low orbit, at normal speed or 16x, instead of 40 at normal speed and 150 at 16x.
- **Orbits: true velocities.** Planets, moons, stations and your coasting ship report the velocity they really have at that moment, worked out from their orbit. The game measured it over the last second and refreshed it only every second and a half, so near a planet it was several m/s out and changed in steps: relative speed to a station flickered, and coming off an orbit could kick the ship. Nothing moves: positions are exactly the game's. Setting: Orbits, `FreshVelocity`.
- **Orbits: one gravity.** When the game fits an orbit to a coasting ship it used gravity about 1.6% stronger than the gravity that actually pulls it, so the ship slowly left the path it had been flying. The fitted orbit now uses the same strength. This covers your coasting ship (and on game 1.1.0.7 the ships docked to it), and on 1.1.0.7 every ship the game holds on an orbit through a super fast-forward, AI ships and drifting derelicts included: they now come out of the skip on the path they were coasting on. Stations, planets and derelict fields move exactly as before. Setting: Orbits, `ConsistentGravity`.
- **Orbits: clean release.** Firing thrusters after coasting, undocking from a station, or coming out of a super fast-forward, a ship leaves with the orbit's true velocity at that moment. On game 1.1.0.7 a docked group coasting together leaves as one, every ship in it with the same velocity. Setting: Orbits, `CleanRelease`.
- **Hold station flies the ship.** The nav station's hold-station autopilot now matches the target's speed with the thrusters, then keeps the ship where that leaves it, within about 2 m, coasting between short puffs. The game's set your speed to the target's outright on one axis, did nothing within about 1.5 m/s, and let the ship wander a kilometre or two an hour. Holding still costs gas, as any flying does: about 20 kg an hour for an 85 t ship in low orbit (more without `CarriedGravity` and `AccurateStep`). The throttle slider is its limit, as before. Only your own ship; AI ships keep the game's. Setting: Orbits, `HoldStation`.

- **A hot room is not called out skip after skip.** Once the watch has called out a room as too hot or too cold, or a device as shut down in the heat, later skips measure from where it stood at that call-out instead of from their own start, so it is news again only after another 3 K the wrong way, or after it has come back inside the limits and gone out again. Kept for the session. With Able Spacer 0.11.6 these are call-outs for attention only: no emergency, no helmets.

- **A skip is stopped by change, not by the ship as it stands.** A room drifting a fraction of a degree past freezing (273.5 K to 273.1 K, say) stopped the skip. Now a room is watched only with at least 50 kPa of air in it (a pumped-down airlock or a room in vacuum never is), and counts only once it is out of limits having moved at least 3 K the wrong way since the skip began, whether it started inside the limits or already outside them. Cold counts only in a room with a bunk, a seat or a nav station in it, or someone in it. Each finding now carries the room or device, its room, and the values against the limits, which Able Spacer 0.10.13 writes to the log.
- **Skipped hours count.** In a fast-forward, rooms, walls, tanks, equipment heat, heaters and coolers, and air moving between rooms carry on as they would in play, so rooms end the skip at the temperature they would have reached. Equipment running in a hot room wears and shuts down as in play, so a long burn can now end with something worn or broken. Batteries, breathing, scrubbers, fires and leaks are still left out. Setting: TimeSkip, `Simulate`.
- **Thermostats are followed through a skip.** A heater or cooler wired to a thermostat switches on and off as the thermostat would, by its own setpoint and deadband (the Signals plate's, or the game's 296 to 299 K), so a room still warming up or cooling down carries on to its band and then cycles in it. Rooms without their own heater or cooler follow their neighbours through open doors. Nothing holds a room in its band: a cooler moves only what its radiator can shed, so a room with more heat coming in than that keeps climbing, as in play. Anything wired to another kind of source stays as it was when the skip began.
- **The sun moves with you.** Sunlight on the hull and radiators follows the ship's distance from the sun through the skip, from its plotted course: falling sunward on a burn, it gets stronger by the hour.
- With Able Spacer 0.10.4, someone on watch stops the skip in the hour a device breaks down or shuts down in the heat, or a compartment gets dangerously hot or cold.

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
