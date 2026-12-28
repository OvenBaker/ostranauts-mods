# Ad Aspera Per Ostra

**Realistic gas, heat and sunlight for Ostranauts.** Version 0.23.0, for game version 1.1.0.13.

"Per aspera ad astra" turned round: to hardship, through Ostra. Your ship's air, tanks, hull and batteries follow physics, and keeping them alive takes more care.

> **Early version.** It's stable for me, and safe to add to or remove from your game. Keep auto-saves going for safety.

Contents: [Install](#install) · [What changes](#what-changes) · [Seeing what is going on](#seeing-what-is-going-on) · [Tuning window](#tuning-window) · [Settings](#settings) · [Debug log](#debug-log) · [Saves and compatibility](#saves-and-compatibility) · [Not modelled yet](#not-modelled-yet) · [Troubleshooting](#troubleshooting)

[Changelog](CHANGELOG.md). Further reading: [how the stock game behaves](docs/STOCK-1.1.0.4.md) · [design notes](docs/DESIGN.md) · [what to check when the game updates](docs/GAME-UPDATES.md) · [ideas for later](ROADMAP.md)

## Install

You need BepInEx 5 (x64) in the Ostranauts game folder.

- **Steam Workshop:** subscribe to [this mod](https://steamcommunity.com/sharedfiles/filedetails/?id=3851671729) and to [BepInEx Mod Loader](https://steamcommunity.com/sharedfiles/filedetails/?id=3741030124), which copies the mod's DLL into BepInEx when the game starts.
- **By hand:** put `AdAspera.dll` in `Ostranauts\BepInEx\plugins`.

It has loaded if the BepInEx log (`BepInEx\LogOutput.log`) contains "Ad Aspera Per Ostra 0.23.0 loaded" and F8 opens the tuning window in game.

To remove it, delete the DLL. See [Saves and compatibility](#saves-and-compatibility).

## What changes

### Air flow between rooms

In the stock game every gas moves a fixed fraction towards balance each half second, whatever the size of the rooms. Here, flow depends on the opening and on the two volumes.

- An open door passes 3 m³ of gas per second at full pressure difference. Vents and damaged walls pass the same fraction of that as they do in the stock game (a vent is one fifth of a door).
- Two 25-tile rooms equalise through a door in about 3.5 seconds; two 500-tile halls take about a minute; a vent between small rooms takes about 16 seconds.
- Gas that flows carries its temperature with it.
- Rooms at equal pressure still swap air through an open door (0.3 m³/s), which evens out composition and temperature. A room heated only through its doorway sits a degree or two cooler than the room heating it.

Only room-to-room flow is changed. Leaks to vacuum and leaking vessels use the game's own rules.

### Compression and expansion

Gas heats when compressed and cools when it expands.

- **Filling a tank** heats the gas in it. A fast fill reads high, then the pressure sags as the tank cools. Filling an empty tank quickly can raise its temperature by up to 40%.
- **Draining a tank** cools what is left.
- This applies to canisters, bottles and tanks that stand on their own. Vessels fitted inside another item, and anything a crew member is carrying, are left as the game has them.

### Tanks and room temperature

A canister, bottle or tank slowly takes the temperature of the room it stands in: through the air when there is air, and by radiation to the room's walls always. A full standard canister takes roughly an hour and a half to follow a change.

Pressure follows temperature, so a full tank in a warm room reads higher than the same tank in a cold one.

### Burst margin

The stock game damages a vessel as soon as its pressure passes its rating, and sells canisters filled to exactly that rating at 20 °C. With gas that now warms and cools, that would destroy every full canister in an ordinary room.

So vessels tolerate **10% over their rated pressure** before the game's damage applies. A full standard canister (rated 41,400 kPa) is safe to about 49 °C and fails above 45,540 kPa.

- Pumps have no pressure cutoff. An unattended fill will still burst a tank, and a turbo pump will do it twenty times faster.
- You can deliberately overfill by up to 10% at room temperature, but a tank at the limit has no headroom left if the room warms.
- A full tank left in a hot room will burst. That is intended.

### Station refills

A station delivers gas already cooled, so a station fill causes no compression heating. After a refill, each tank holds no more than its rated pressure. A tank that was colder than the room beforehand is brought up to room temperature (at least 20 °C) first, so it cannot go over its rating as it warms. A tank that was warmer keeps its temperature.

The station's price is still worked out by the game before this adjustment, so a tank that was very cold beforehand costs slightly more than the gas it ends up holding.

### Walls and structure

Every sealed room has a structure (walls, deck, fittings) with its own temperature.

- Air trades heat with the structure. Heating a room means heating its structure too, so rooms respond over minutes, not seconds.
- Outer walls, and by default every deck and overhead, lose heat to space through insulation comparable to a real spacecraft's. A 25-tile room at 20 °C loses about 260 W.
- A wall shared by two rooms conducts heat between them.
- An unheated room cools slowly: about 3 °C in the first hour for a 25-tile room.

The game's thermostats are unchanged. Heaters and coolers act on the air, and the structure follows; both are changed, see below.

### Sunlight

- The sun's direction is worked out from where the ship really is in the system and which way it is pointing.
- An outer wall gains heat if it faces the sun and nothing is in the way. Shadows are cast by the ship's own hull, by fixtures on it, and by anything docked to it.
- A planet or moon between the ship and the sun puts the whole ship in shadow.
- Everything lies in the orbital plane, so only side walls catch the sun. Decks and overheads are edge-on to it.
- Strength falls with the square of the distance from the sun.

Calculated for a 25-tile room with one side in full sun, losing 260 W at 20 °C:

| At | Sun gain | An unheated room settles near |
|---|---|---|
| Mercury | 860 W | 120 °C |
| Venus | 250 W | 17 °C |
| Earth | 130 W | −27 °C |
| Mars | 57 W | −73 °C |
| Jupiter | 5 W | −165 °C |

So near Earth the sun roughly halves the heating a lit room needs, at Venus it about cancels it, and near Mercury you need cooling.

**On the ground.** At a ground station such as OKLG, and in any ship docked to one, the upper hull faces the sky. By day the sun falls on the whole upper hull, more strongly the higher it is, and the walls get none. At night, when the body you are sitting on is between you and the sun, there is no sunlight at all. OKLG's asteroid turns once in about ten hours, so that is the length of its day. Cooler radiators are taken to be on the upper hull, in the open all day. The underside still loses heat as before: ships stand on legs. This applies at every station that rests on a surface: Luna, Mars, Deimos, Ceres, 1036 Ganymed (OKLG), Ganymede and Europa. Docks below the surface (Heifei District on Mars, Lemuria Terminal on Europa) never see the sun. Stations in orbit, and the Venus cloud cities, use the normal flying model.

For a 185-tile room at OKLG's start distance, that is about 360 W with the sun overhead, about 180 W with it 30 degrees up, and none at night.

The game's own sun lighting is also moved to match: light now arrives from the true direction and goes out in a planet's shadow. (The stock game always lights ships from the same side.) New in 0.17.0, not yet played:

- **Bare sunlight** is whiter than the game's. `SpaceSunWarmth` runs from white to the game's yellow and past it, `SpaceSunBrightness` sets how bright.
- **Air colours it** (`AirLight`): by how much air the light has crossed, from the pressure at the ship's height and how high the sun stands. Warm yellow in the clouds of Venus, orange as the sun sets, butterscotch on Mars with blue sunsets, dim orange on Titan, blue-green on Uranus and Neptune. Light scattered into the shadows takes the colour of the sky. The colours are chosen by eye, not measured. The change of light at the height where the game swaps scenes is gone, and the sun fades as it sets.
- **Moonlight** (`Moonlight`): the planet or moon that throws most sunlight back at the ship lights it too, from where it is, in its own colour. About half of sunlight low over noon on Venus, nothing from a dark side. In thick air the light of the sky takes over.

Caves, tunnels and surface stations with pale lights of their own keep them.

 The planets are drawn to match (below). Backdrops of asteroid fields, cities and caves are the game's own, so a painted sun or shadow there may not line up with the light.

### Planet views

Venus since 0.16.0, seen in play. The others are new in 0.18.0 and not yet played: their pictures have been checked from the mod's own figures, outside the game.

Mercury, Venus, Earth, Luna, Mars, Ceres, Jupiter, Europa, Ganymede, Saturn, Titan, Uranus and Neptune. New in 0.19.0 are worlds the game has no backdrop for at all, drawn from 100 of their radii away, as a dot at first: Io, Callisto, Rhea, Iapetus, Dione, Tethys, Enceladus, Mimas, Triton, Vesta and Pluto; and, borrowing others' paintings in the colours measured from afar, Pallas, Hygeia, Eris, Haumea, Makemake, Sedna, 2007 OR10, Quaoar, Orcus and the game's own Bowie. Phobos, Deimos, Jupiter's small moons (Amalthea, Thebe, Metis, Himalia, Elara, Pasiphae, Carme, Sinope, Lysithea and Ananke), Achilles, Patroclus and Ultima Thule are drawn as lumps (0.21.0). The game shows a globe of one size at any distance, with its shadow painted on, and cuts to clouds or ground at a set height (170 km over Venus). With `TrueViews` on:

- **Place.** It is drawn in the direction it really lies in, so it moves round the screen as the ship goes round it.
- **Size.** The planet is as large as it would look from where the ship is, a little larger close in.
- **Light.** Day and night come from where the sun really is, the same direction as the light on the deck. With the sun behind it a planet with air wears a ring of lit haze, which fades low over the night side to a faint airglow. Worlds without air have no glow, and their day ends sharply.
- **Low orbit.** Close in (about 500 km over Venus or Earth, 130 over Luna, 5,000 over Jupiter) the view is of the cloud tops or ground below, which slide off the screen as the ship goes down.
- **Moons.** Near a moon its planet is drawn behind it, where it really is and as large as it really looks: Jupiter from Io, Saturn and its rings from Titan, Earth from Luna. One moon is shown at a time, the one that looks largest.
- **Saturn's rings.** They pass in front of the planet and behind it, and its shadow falls across them. They fade out as the low-orbit view takes over.
- **Ground.** Over worlds without cloud the last stretch (60 km over the large moons; 90 over Mars; less over small worlds) gives way to the game's own picture of the ground, passing below.
- **Haze and cloud.** Over the others haze closes in. Over Venus that is from 175 km and has cleared into cloud by 90 km (100 and 62 km with `RealHeights`). The clouds are the game's own, smoothed for large screens. They drift, faster with the ship's speed, and are dark at night. They do not change shape.

Only the picture changes. Ships and stations that set a backdrop of their own keep it, unless it is one of these worlds' own. So Port Shajiang on Luna, which has none, now shows the ground. The paintings were made with Codex from NASA photographs and the game's own globes: [art/BRIEF.md](art/BRIEF.md).

### Outside air

New in 0.12.0. Not yet played: the figures are from the model.

A ship inside a planet's atmosphere trades heat with the air outside. The air's pressure, temperature and density are the same ones the game uses for drag.

- **Smooth air** (new in 0.15.0, not yet played). The game keeps each planet's air pressure at a few heights and draws straight lines between them, which leaves the air between too thick and ends it, for most planets, in a wall. Now it thins by a constant factor per km from one of the game's heights to the next, and fades out at the top. The air is as deep as the game has it. Drag and heating come on gently and build.
- **Realistic heights** (`RealHeights`, off as standard). The air of Venus, Earth, Mars, Titan and the giant planets is as deep as measured by probes and spacecraft: about 118 km over Venus, where the game has 350. The nav map's band of air shows it. Ships brake lower and harder, so a drop from high up can kill the crew. Sources: [docs/AIR.md](docs/AIR.md).
- **Rotors in thin air.** Rotors hold up a little better in thin air than the game's rule, so that smoothing the air costs them little height. At realistic heights the game's rule would stop them about 70 km above Venus; `RotorThinAir` lets them reach roughly 100.

- **Lift from the hull** (`RealLift`, new in 0.23.0, off as standard, not yet played). Put the nose above your direction of travel and the air lifts the ship, more so with aerodynamic walls, whatever it weighs. A small tilt costs little drag, where the game's own rule makes 14 degrees cost ten times as much. With the nose level there is no lift and the rotors carry you, as strong as ever. Side on is as hard a brake as before. Light winged ships no longer get lift for nothing with the nose level. How it works: [docs/LIFT.md](docs/LIFT.md).

- **The hull.** Insulation made for vacuum works poorly with gas in it. The hull passes `HullAirU` (2 W per square metre per kelvin at one atmosphere, scaled by the outside pressure) to or from the air, far more than it loses to space. A ship at a Venus cloud city drifts towards the outside temperature over some hours, and its heaters or coolers have to carry the difference.
- **The sky.** Under a thick atmosphere the hull glows at the air's own temperature, not at deep space.
- **Radiators** shed into the air as well as by glowing, so a cooler does more there, and more again in moving air. Air hotter than the radiator can run (450 K) means no cooling.
- **Speed heats.** Air brought to rest against the hull is hotter than the air round it: about 1 K at 50 m/s, 40 K at 300 m/s, 425 K at 1 km/s. In thin air the hull's outer skin takes up that heat and the ship inside feels the skin. In a fast aerobrake the coolers stop working and the hull warms. `BrakingHeat` scales it.
- Speed counts only while the game is applying drag, so a docked or landed ship sees still air.
- Stations are left alone, as for equipment heat. Sunlight is not yet dimmed by cloud.

### Heaters

The stock heater draws a flat 3,960 W, but the heat it gives out is divided by the room's volume: about 21,000 W in a 25-tile cabin, 2,800 W in a 185-tile hold, 1,300 W in a 400-tile one. Here it is a plain electric heater: **3,960 W of heat for 3,960 W of electricity, in any room.**

- Small rooms warm more slowly than before; large rooms warm faster.
- With the structure soaking up heat as well, a 25-tile room gains about a degree every minute and a half, and a 185-tile room about a degree every eleven minutes.
- In a room with no air, the heat goes into the walls.

- A heater that is switched on but not needed draws 10 W. The stock game charges the full 3,960 W the whole time.

### Coolers

In the stock game a cooler draws a flat 274 W, its output shrinks as the room gets bigger, and if it vents outside the heat simply vanishes. Here a cooler is a heat pump.

- **The cold plate is a fixed size.** It takes up to 3,000 W out of a room, whatever the room's size. Less in thin air.
- **The heat has to go somewhere.** What it takes out, plus the electricity it uses, leaves by the hot side.
- **Hot side facing outside:** it is a radiator, three times the size of the stock one, and it runs as hot as it must to shed the load. Sunlight on it has to be shed too, so in sun it runs hotter. In flight, only a radiator facing the sun with nothing between it and the sun takes any; a wall built to shade it works. Docked at a station on the ground the radiator is taken to be on the upper hull, so every cooler takes a little sun by day whichever side it is on, and walls built on the deck plan do not shade it. The amount is small far from the sun: about 60 W a radiator at Jupiter, against the 3,000 W the cooler moves.
- **It needs a clear view.** Your own hull, docked ships and other radiators within 10 tiles in front of a radiator take away some of its view of space. Up to a quarter blocked is free; past that it sheds less, down to half its view in a yard walled in all round, where a cooler moves 2.9 of its 3 kW for 3.4 kW of power. Not on the ground, where the radiator is on the upper hull. In an atmosphere only the heat it sheds by glowing is reduced, not what the air carries off. Setting: `RadiatorClearance`.
- **Power follows the temperature difference.** The hotter the hot side has to run above the cold plate, the more electricity each watt of cooling costs. While working it never draws less than the standard 274 W.
- **There is a limit.** The radiator cannot run hotter than 177 °C. If that is not enough, the cooler moves less heat.
- **Hot side in another room:** the heat and the electricity go into that room. The difference is small, so this is cheap.
- **Both sides in the same room:** it cools nothing and warms the room by what it draws.
- **Idle costs almost nothing.** A cooler that is switched on but not needed draws 10 W. The stock game charges the full rate the whole time.

Calculated for one cooler running flat out in a room at 24 °C, with its radiator face-on to the sun:

| Radiator | Cooling | Power drawn | Radiator runs at |
|---|---|---|---|
| In shade | 3,000 W | 1,100 W | 67 °C |
| Sun at OKLG's start distance | 3,000 W | 1,430 W | 83 °C |
| Sun at Mars | 3,000 W | 1,560 W | 89 °C |
| Sun at Earth | 3,000 W | 2,010 W | 111 °C |
| Sun at Venus | 3,000 W | 2,570 W | 137 °C |
| Sun at Mercury | 850 W | 960 W | 177 °C (limit) |

A thermostat switches the cooler on and off, so these are the rates while it runs, not all the time. Sunlight on a radiator first costs power, and only close to the sun does it cost cooling. A radiator in the ship's own shadow, or shaded by a station you are docked to, is cheap to run. You cannot turn a docked ship, so which side your coolers are on matters.

The capacity is three times the first version's because equipment now heats its room (below), and stock ships carry only one or two coolers.

### Equipment heat

In the stock game most equipment gives off almost no heat. Here, installed equipment warms the room it sits in by the electricity it draws: a nav station is a 2 kW heater on the bridge.

- In a sealed room with no air, the heat goes into the room's walls and deck instead.
- Only equipment open to space, or mounted on the outside of the hull, warms nothing indoors.
- **A hot room hurts powered equipment.** Above 60 C (`WearTemp`) it wears faster the hotter the room is. At 85 C (`TripTemp`) it shuts itself down and stays off until the room has cooled 10 degrees. Nav consoles, the RCS distributor and lift rotors take 10 degrees more (`CriticalMargin`). Vents, heaters, coolers, batteries, reactor parts and anything on a station are not affected. Setting: `HotRoomsHurt`.
- **Idle equipment idles.** A scrubber or air pump with nothing to do draws a trickle, as heaters and coolers do; the game charges the full rate all the time. A scrubber set going by its sensor runs for at least five minutes (`ScrubberCycle`), so it works in steady cycles. A powered vent draws 5 W.
- **Exercise machines** draw what real ones do: a treadmill 1 kW, a strength trainer 100 W. The person working out warms the room instead, by about 700 W (`ExertionHeat`).
- Equipment that warms its room by what it draws no longer also heats it as a red-hot plate, which the game did for a few devices whether they were working or not.
- Stations are left alone; they are taken to have their own cooling plant.
- Batteries, heaters and coolers have their own rules. Anything rated above 10 kW (reactor parts, field coils, laser arrays, the cargo AI) and the RTG still use the stock rule, so a reactor room is no hotter than before.
- In a time skip, equipment heats its room and wears in a hot room as it would have in play. See [Time skips](#time-skips).

The first thing you will notice is the heater running less; a ship with a lot of equipment in a small room needs its coolers.

### Antennas

In the stock game every transponder antenna draws its full rating all the time (8.9 kW, or 16.1 kW for the hardened type), and a second antenna does nothing except draw again. On most small ships the antennas are over two thirds of all the power used.

- **One antenna is the primary; any others are backups** on 150 W standby. If the primary is switched off, damaged or loses power, a backup takes over within five seconds.
- **Power follows distance to traffic control.** Around a station the primary draws only the 150 W standby. The draw rises with the square of the distance and reaches the full rating about 3 million km out.
- **A tenth of the draw** warms the nearest sealed room. The rest leaves as radio or is shed by the antenna outside.
- **Antennas get a control panel** with an on/off knob, which the stock game lacks. With every antenna off the ship is flying dark, exactly as if it had none.

The panel may only be reachable from outside the hull.

### Batteries

Installed ship batteries (the three hull-mounted sizes) have a temperature.

- 5% of every kWh charged or discharged becomes heat in the battery.
- The battery's fans pass that heat to the room's air. Fans need air: the thinner the air, the less they shed, and in vacuum they do nothing. The case also radiates a little.
- Damage starts at 90 °C. A battery held 30 °C over that is destroyed in five minutes, faster if hotter.
- **Cutout at 75 °C.** A hot battery disconnects itself, neither charging nor supplying power, until it has cooled to 60 °C. This is what normally saves it, at the price of your power.
- **The cutout is not perfect.** One chance of failure each time the battery overheats, by condition: 0.1% when perfect, 0.4% at 80%, 4.5% at 50%, 15% at 25%, 26% at 10%. Keep batteries in good repair. A failed cutout is not announced. The sign is a battery above 75 °C that is still in use.
- **Fans fail at 100 °C,** leaving 15% of their cooling.
- **Too hot, it fails in stages,** each set only by its temperature:
  - **Leaking, from 90 °C:** its charge turns to heat inside it, up to 20% of what it holds per hour by the time it reaches 140 °C. For a full standard battery that is about 16 kW, far more than the 2 to 3 kW that still air and the bare case can carry away once the fans have failed.
  - **Venting, from 140 °C:** it dumps its oxygen (6.3 mol per kWh stored, about 500 mol for a full standard battery) and some smoke into the room, nearly all of it within ten minutes. The charge goes with the oxygen, not into heat.
  - **Burning, from 180 °C:** everything left in it becomes heat within about ten minutes, and it lights the room if there is air. It needs no air itself.
- **Trapped charge.** Damage shrinks what a battery can hold. The charge that no longer fits stays inside and comes out as heat when the battery is hot, so a damaged battery that was full is more dangerous than one that was flat.
- **Cooling is the only cure.** Drop the battery below a stage's temperature and that stage stops. Nothing in the game puts a burning battery out directly; cold gas in the room, carried by the fans, does it indirectly.
- Recharging at a station does not heat a battery.
- Tool and suit batteries are not affected.

Calculated for the standard ship battery in a 25-tile room:

| Recharge | Room cooled to 20 °C | Uncooled room | Vacuum |
|---|---|---|---|
| From empty | peaks 75 °C, no damage | peaks 103 °C, destroyed | peaks 195 °C, destroyed |
| From half | peaks 48 °C, no damage | peaks 62 °C, no damage | peaks 117 °C, destroyed |

Normal discharge at a few kilowatts warms a battery by a degree or two. The danger is a deep recharge in a room that cannot get rid of the heat. A full recharge also puts enough heat into an uncooled 25-tile room to warm it by about 35 °C.

### Crew in sunlight

A crew member outside the hull is warmed by direct sunlight.

- **Shade stops it.** Being inside a sealed room, under any deck (including inside a breached derelict), behind the hull or a docked ship, or in a planet's shadow all count as shade. Shade is exactly as the stock game has it.
- **A suit absorbs about a fifth of the sunlight that falls on it.** Someone outside without a suit absorbs most of it.
- **A cooled suit carries the heat away, up to 600 W,** and its cooling loop draws extra power from the suit battery to do it: 0.2 W of electricity per watt of heat, on top of the suit's normal 100 W.
- **How the suit gets rid of it.** The game does not say, so this mod assumes what real suits do: a water loop carries heat to the backpack, where a little water is boiled off into space. The game does not track water, and a few litres would last a whole battery charge, so only the electricity for the loop is counted.
- **Anything the suit cannot carry away warms the wearer.** The game's usual sweating and heat-illness thresholds then apply.
- By default this applies to you and your crew only.

Calculated for a suit in continuous direct sun, with its cooling on:

| At | Heat absorbed | Suit battery life | Does the suit keep up? |
|---|---|---|---|
| In shade | 0 W | 8.2 h | yes |
| OKLG at game start | 81 W | 7.1 h | yes |
| Earth | 272 W | 5.3 h | yes |
| Venus | 525 W | 4.0 h | yes, just |
| Mercury | 1,790 W | 3.7 h | no |

So for almost all of the system the cost of working in the sun is battery life, and working on the shaded side of a hull gets it back. Short EVAs will barely notice.

Near Mercury a cooled suit cannot keep up in direct sun. From normal: overheating in 3 minutes, heat exhaustion in 8, heat stroke in 17, organ failure in 23. Step into shadow and you recover.

### Breathing and muscles

- **Muscles waste by gravity.** Full rate weightless, slower under a body's pull or a long burn, nothing from about Mars gravity up.
- **Working out, people breathe about six times harder** (`ExerciseBreathing`): more oxygen used, more CO2 given off. The game has everyone breathe at one rate.
- **Breathing rises with weight underfoot:** half again for each g above 1 while up and about (`WeightBreathing`). Nothing extra asleep or in a sealed suit.

### EVA suit scrubbers

The game's EVA suit scrubber takes all the CO2 out of your helmet every second, but it has to hand it to something where you stand: a bottle or canister lying there, otherwise the compartment there. Its last resort, something airtight in the suit itself, never works (the game's search for it always comes back empty), so wherever it finds no compartment the scrubber stops altogether. The suit still shows nothing wrong, and the helmet fills with your own breath: in play, mining an asteroid, CO2 climbed about a quarter of a kPa a minute.

With this mod the suit keeps what it takes in its own filter, as real suits do (lithium hydroxide or metal oxide), at the game's rate, wherever you are. Nothing goes into the room, a bottle or anywhere else, so inside a ship the CO2 you breathe out while sealed no longer reaches the ship's air (a few grams an hour). Suits that also filter CO, acid, ammonia and smoke treat those the same way. It works for the person the suit is on, worn or in hand, as the game's does; the filter never fills, as the game has no cartridge for it. Pressure suits have no scrubber and are unchanged. Setting: `SuitScrubber` under Crew. Calculated from the game's code; not yet played.

### Suit cooling now matters

In the stock game, body temperature recovers by itself whenever you are warmer than normal, even in vacuum where the heat has nowhere to go. A suit's cooling therefore does nothing: you can switch it off for a whole EVA and stay at 37 °C.

With this mod, a suit with its cooling off in thin air or vacuum traps your own body heat. Your temperature climbs at the game's own rate for an uncooled suit, with no automatic recovery, and sunlight adds to it. From normal, in vacuum, with cooling off:

| | Overheating | Heat exhaustion | Heat stroke | Organ failure |
|---|---|---|---|---|
| In shade | 4 min | 9 min | 21 min | 28 min |
| Sun at Earth's distance | 2 min | 6 min | 13 min | 18 min |
| Sun at Venus | 2 min | 4 min | 10 min | 13 min |
| Sun at Mercury | 1 min | 2 min | 4 min | 6 min |

A suit's cooling goes off when the suit is switched off or its battery runs flat, and a suit in that state has stopped being sealed too, so in practice the air runs out first. The rising temperature is one more warning that the suit is dead. With cooling on, nothing here changes.

`SuitHeat` under Crew turns this off.

### Time skips

The game's fast-forward (one to six hours) leaves out heat and wear. Here the skipped hours count as hours played for what this mod models, worked through in one-minute steps before the game moves the clock:

- Rooms, walls, the hull's loss to space or outside air, sunlight, and conduction between rooms carry on, and air keeps moving and mixing between sealed rooms. Rooms end the skip at the temperature they would have reached.
- Tanks and canisters keep trading heat with their room.
- Equipment that was running when the skip began keeps heating its room, wears in a hot room and shuts down at `TripTemp`, as in play. So a long burn in a hot compartment can now end with a device worn or broken.
- Heaters and coolers wired to a thermostat switch as the thermostat would, checked every step against the room it senses: by the Signals plate's setpoint, deadband and reset if Signals is installed, otherwise the game's own 296 to 299 K. A room still warming or cooling carries on to its band and then cycles in it; a room with no heater or cooler of its own follows its neighbours through open doors. Nothing holds a room in its band: a cooler moves only what its plate and radiator can shed at that moment (sun, distance, outside air), and a heater gives only its rating, so a room with more heat coming in than its cooler can shed keeps climbing.
- A heater or cooler wired to anything else (a gas alarm, the nav station, a door, a signal box) stays on or off as it was when the skip began; one switched on by hand runs flat out; one switched off stays off. A thermostat without power says nothing, so its heaters and coolers stay off.
- The sun's distance is brought up to date every five minutes of skipped time, from the ship's plotted course (or its present speed and heading if it has none), so sunlight grows as you fall sunward. Which faces are lit, eclipses and outside air stay as they were when the skip began.
- Not counted: batteries (their heat and runaway), breathing, scrubbers and pumps, fires and leaks. The game charges the electricity in one go afterwards; heaters and coolers are charged there for what they drew through the skip, not by whether they happen to be running at its end (0.22.0).
- A six-hour skip takes 360 steps; the time it took is written to the BepInEx log.
- With Able Spacer, someone on watch stops the skip in the hour a device breaks down or shuts down in the heat, or a compartment gets dangerously hot (above `WearTemp`) or cold (below freezing). Only change counts: a room is watched only with at least 50 kPa of air, and counts only once it is out of limits having moved at least 3 K the wrong way since the skip began; cold counts only in a room with a bunk, a seat or a nav station in it, or someone in it. A device already broken or off is not news. Once the watch has called a room out, later skips measure it from where it stood at that call-out, not from their own start, until it comes back inside the limits; likewise a device shut down in the heat. With Able Spacer 0.11.6 these are call-outs for attention, not emergencies: no helmets.

Setting: `Simulate` under TimeSkip. Off = temperatures are left as they were across a skip and nothing wears, as before.

### Orbits

The game moves planets, moons, stations and derelict fields along fixed orbits, and while you coast it puts your own ship on one too (with the ships docked to it, as one group, on game 1.1.0.7). On 1.1.0.7, super fast-forward also puts every free coasting ship on an orbit for the length of the skip, AI ships and drifting derelicts included, and lets each go at the end. Five faults where those orbits meet free flight are put right, and the autopilot that holds station is made to fly. Each has its own setting under Orbits, and none of them moves anything: every body, station and derelict stays exactly where the game puts it, in new games and in existing saves.

- **True velocities** (`FreshVelocity`). The game gives anything on an orbit no velocity of its own: it measures how far it moved over the last second and keeps that figure for a second and a half. Near a planet that is several m/s out, and it changes in steps, so relative speed to a station flickers and leaving an orbit can kick the ship (in low orbit, up to about 17 m/s). Here the velocity is worked out from the orbit itself, for the same moment as the position, from the same formula the game uses for the position. It costs no more than the game's own way: slightly less, in fact.
- **One gravity** (`ConsistentGravity`). When it fits an orbit to a coasting ship the game uses the true strength of gravity, but ships are actually pulled about 1.6% more weakly (the game stores its figure in a way that loses precision). So a coasting ship drifted off the path it had been flying, by about 1.6% of the local pull. Now the fitted orbit uses the same figure. Applies to every orbit the game fits to a ship: your own coasting ship or docked group, and on 1.1.0.7 every ship held through a super fast-forward (AI ships and drifting derelicts too), which now comes out of the skip on the path it was coasting on. Stations, planets and derelict fields are never fitted and move exactly as before.
- **Clean release** (`CleanRelease`). When a ship comes off an orbit (you fire thrusters after coasting, undock from a station, or a super fast-forward ends), it leaves with the orbit's true velocity at that moment, worked out fresh. A docked group leaves as one: every ship in it gets the same velocity, so nothing in the group jolts against the rest. Applies to any ship the game lets off an orbit, AI ships included at the end of a super fast-forward. Derelicts held in a derelict field are never let off this way and are not touched.
- **Carried along** (`CarriedGravity`). A ship flying free is pulled by one body only, whichever pulls it hardest. That body is not standing still: a planet is falling round the sun, a moon round its planet as well, and everything on a fixed orbit near it (stations, derelict fields, docked ships) is carried along with it. The game did not carry a free ship, so near a body it felt a steady push away from everything orbiting with it: about 6 mm/s² near Earth, 11 near Venus, 3 to 8 near the Moon, 25 near Titan and 110 near Ganymede. Ships slid away from stations and off their orbits, kilometres in minutes near the moons of Jupiter and Saturn. Now a free ship is carried along with the body that pulls it, exactly as the game moves that body, so near a planet or moon it flies as if the body stood still: a ship left alongside a station stays alongside it. The pull itself is the game's, and so is the gravity felt aboard; plotted courses, ships held to a station or an orbit, and derelict fields are untouched. Where the sun itself pulls hardest, nothing changes. At normal speed a ship co-orbiting with a station in low orbit now ends an hour a few kilometres off it instead of 90 to 190 km (Earth, Venus), and a few hundred metres instead of 200 km to 1,200 km round Titan and Ganymede. The rest of that drift, and all of it at time acceleration, was the game's own step (next).
- **Accurate step** (`AccurateStep`). Each frame the game moves every planet and moon to the new time first, then gives a free ship one pull, from where the ship was at the start of the frame to where the planet now is, and steps the ship with that pull held fixed for the whole frame. The longer the frame the worse that is: at 16x and 30 fps Earth has moved 16 km along its path round the sun between the two places the pull is taken from, and the ship's speed is only stepped to first order. A ship co-orbiting with a station in low orbit slid about 200 km off it in an hour at 16x near Earth or Venus (110 near the Moon), and a few km at normal speed. Now each frame is stepped as velocity Verlet: the ship moves under the pull at the start of the frame, both places taken at that moment, and its speed changes by the mean of that pull and the pull where the frame leaves it. Same gravity, same law, worked out properly over the frame. A ship co-orbiting with a station now ends an hour within about 5 m of it, at normal speed or 16x, round Earth, Venus, the Moon, Titan or Ganymede; hold-station needs about 20 kg of gas an hour in low orbit at any time speed (150 at 16x before). Thrust, lift and drag are the game's, so a burn gives the same delta-v; the gravity felt aboard does not include the pull and is untouched; collisions are checked as before. The AI's flying (approaches, pursuit, keeping in range, evasion) was flown against both steps outside the game and does just as well, as its law steers by where the target is and corrects as it goes. Only the free ships `CarriedGravity` takes (near a planet or moon, nothing on a fixed orbit, docked, held or on a plotted course). A frame longer than a sixtieth of an orbit (a super fast-forward, a jump in time) is left to the game. The cost is about a quarter of a microsecond a ship a frame.
- **Hold station** (`HoldStation`). The nav station's hold-station autopilot set your ship's velocity to the target's outright on one axis (free, no thrust), thrust flat out on the other, and did nothing at all within about 1.5 m/s, so the ship wandered off by a kilometre or two an hour. Now it flies with the thrusters only: it matches the target's speed, then holds the ship where that leaves it, within about 2 m, coasting between short puffs. It measures what pushes the ship off station and thrusts against it. Beside something that hangs in place in gravity, such as a Venus cloud city, it also holds the ship up, on rotors or thrusters (0.22.0, tested outside the game, not yet played). The throttle slider is its limit, as before, so with the slider low the ship sinks there, and it still turns the ship to face the target as the game does. Fire the thrusters yourself and it lets go; two seconds after you stop, it holds wherever you left it. Holding costs gas: about 20 kg an hour for an 85 t ship in low orbit, at normal speed or 16x. Without `CarriedGravity` it is about 40 at normal speed, and without `AccurateStep` up to about 150 at 16x and 30 fps, because the game's own step pushes a free ship off a station harder the longer each frame is. Only your own ship; AI ships keep the game's.

What this does not do: stations near planets mostly do not move as gravity would carry them, so a ship cannot simply drift alongside one. That is how the game places them and is not changed here.

### Traffic

Three faults in how the game handles AI ships, each with its own setting under Traffic. Most of what they change is seen round the Venus cloud stations.

- **Rotor ships stay in the air** (`RotorShipsStayInAir`). Some ships fly on lift rotors alone, with no thrusters: the Sundancer, and about a third of the scavengers the cloud stations send out. Rotors need air. The game launched some of these ships at a random spot up to 870 km from their station, which round a cloud station can be hundreds of km above the clouds, where they simply fell. It also sent them on jobs up to the orbital station or its derelicts, where they arrived with nothing to fly on: the pilot could find no further job, the ship was given up, and the pilot died with it. Now a rotor ship whose launch spot is too high for its rotors launches just above its home station instead, as the game places every other scavenger before it moves them, and it turns down jobs where its rotors could not hold it up, so the game picks another. A Sundancer's rotors can hold it up to about 195 km above Venus; the cloud stations are at 50 km. Ships with thrusters are unchanged.
- **Rotor ships fly by hand** (`RotorHandFlying`). Most of the time an AI ship follows a plotted course, which the game flies without gravity. When it flies without one (pulling away from a station, dodging another ship, closing on something not on a fixed orbit) the game works its thrust out from its thrusters, and a ship with none got no thrust at all and fell, even in thick air. Now it flies on its rotors, with the game's own piloting: the same decisions, with the rotors' strength in the air where it is (the game's own planning limit of 28.4 m/s² still applies). Flown outside the game under Venus's pull, a Sundancer up to 12 km from a point 50 km up reaches it in about a minute; with the game's no thrust it hits the surface after about 110 s. Ships with thrusters are unchanged.
- **Parked ships** (`ParkedShips`). When an AI ship docks at a station and leaves play (it is not shown, and its crew go aboard the station until it is next used), the game kept moving it under gravity. Beside a station in the air or on the ground it fell through the planet and was flung out into space, at up to 1,200 km/s in one save. Now it stays just beside the station it docked at until the game brings it back into play. Nothing is stored in the save: the spot is worked out afresh at every moment from the station, so ships already flung away in a save come back on the first moment you play it. Hidden ships that are not waiting at a station (shop stock and the like) are untouched.

What this does not do: a rotor ship's plotted course, and how the AI picks which station or derelict to go to, are the game's.

## Seeing what is going on

Select an item to open the game's info panel, the one that already lists a tank's gas temperature. It gains rows for what this mod tracks, and pointing at a row explains it:

- **Battery:** temperature, and state (normal, leaking, venting, burning, or how much charge is trapped in a damaged one).
- **Canister, bottle or tank:** the game's own gas temperature row, which now changes.
- **Cooler:** cooling, power drawn, radiator temperature (with how many watts the sun is adding, or "limit", when they apply), how much of the radiator's view is lost, and duty.
- **Heater:** heating, or idle, and duty.
- **Antenna:** role (primary, backup or off) and average power.
- **Duty** is the share of roughly the last ten minutes the unit spent working. It starts at zero after loading a save.

- **PDA heat overlay:** hot batteries and tanks show on the game's own heat overlay.
- **Sunlit hull in the heat view:** with the PDA's heat view on, a line traces every outer wall face the sun is landing on, brighter the more squarely it lands. Faces in shadow get none. It covers every ship and wreck in view except stations.
- **Sun indicator:** shown with the heat view, at a fixed place on screen (`SunIconX`, `SunIconY`).
  - In space: a ray gives the direction the light travels across the deck plan, with its strength in W/m².
  - Eclipsed: a ring round the sun, and the name of the planet or moon in the way.
  - Landed: a ground line under the sun, with the ray drawn at the sun's height above the horizon, because the light then falls on the upper hull and not the walls. At night the ring shows.
- **Reflected sunlight (experimental, off by default):** switch on `Enabled` under Bounce. Where a sunbeam enters through a gap in a hull and lands on a wall, the lit spot softly lights the compartment round it, tinted by the surface it landed on. It uses the game's own lamps, a capped number of them. Light passes windows and open doors, as for the game's own lamps. Not when landed.
- **PDA heat view (Vizor):** walls and floors are coloured by the temperature of the structure, not the room's air, so you can see a hull that is colder than the air inside it, or a compartment whose walls are still hot after the air has cooled. A wall between two rooms shows the mean of the two. Equipment and loose things still show air. The view is brought up to date every two seconds while it is showing. Stations and compartments open to space are left as the game draws them.
- **Tuning window (F8):** shows the air and structure temperature of the room the selected crew member is in, the sun's state, equipment heat, the antenna's draw and distance to traffic control, whether that crew member is in sun or shade, and every battery, heater and cooler on the ship.

## Tuning window

Press **F8** in game.

- Every number is a slider with a box for typing an exact value. A button beside any changed value restores the standard one.
- Each part of the mod (Flow, Thermal, Walls, Sun, Crew, Heaters, Coolers, Equipment, Antennas, Batteries) has its own on/off switch. If something misbehaves, switch parts off one at a time to find it.
- Hover over a setting's name to read what it does.
- **Readings** show, for the selected crew member: the room's air temperature, pressure and structure temperature; whether the ship is sunlit and from which direction; how much wall is in sun; and each battery's temperature, charge and condition.
- Changes apply immediately and are saved when the window is closed.

It is a plain grey panel, not in the game's style. Clicks on it may also reach the game behind it.

## Settings

Settings are stored in `BepInEx\config\com.badmojo.ostranauts.adaspera.cfg`, created the first time the mod runs. Everything can be changed in the tuning window. Temperatures are in kelvin (20 °C = 293 K).

This table is generated from the source by `tools/settings_table.py`, so it matches the version above.

<!-- SETTINGS:START -->
### [Flow]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `Enabled` | on | on / off | Room-to-room flow by pressure difference and volume. Off = the game's own exchange. |
| `DoorFlow` | 3 | 0.1 to 20 | Flow capacity of one open door, in cubic metres of gas per second. Vents and damaged walls pass their usual fraction of this. A room tile holds 0.256 cubic metres. |
| `DoorMixing` | 0.3 | 0 to 3 | How fast two rooms at equal pressure swap gas through one open door, in cubic metres per second. Sets how quickly composition and temperature even out. |

### [Thermal]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `Enabled` | on | on / off | Pressure vessels cool when emptied, heat when filled, and drift back to room temperature. |
| `Gamma` | 1.4 | 1 to 1.67 | Heat capacity ratio used for expansion cooling and compression heating. 1.0 disables the effect; 1.4 is air. |
| `Convection` | 8 | 0 to 50 | Heat transfer between a vessel and the room's air, in watts per square metre per kelvin at one atmosphere. It falls with the room's pressure and is zero in vacuum. |
| `ShellHeat` | 950 | 0 to 2000 | Heat capacity of a vessel's shell, in joules per kilogram per kelvin of the vessel's empty weight. Carbon composite over a light liner is about 950; steel is about 490. The shell soaks up the heat of a fill and the chill of a drain, then passes it to the room. 0 = the gas alone, with no shell. |
| `TankWeights` | on | on / off | Gas bottles and canisters weigh what a composite vessel of their size and rating would: the 3 L oxygen bottle 2 kg (the game says 11), the 787 L canisters 230 kg (70 to 115), the 40 m3 nitrogen tank 4.0 t (1.5 t). That tank is built into the deck: the vessel alone would be 6.7 t, less about 2.7 t of deck framing it stands in for (a first figure, which may change). Off = the game's weights. Takes effect on the next start. |
| `ShellCoupling` | 100 | 1 to 1000 | Heat transfer between the gas inside a vessel and its shell, in watts per square metre per kelvin. Higher = the gas follows the shell faster after a fill or drain. |
| `Emissivity` | 0.8 | 0 to 1 | How well a vessel's surface radiates heat, 0 to 1. Radiation works in vacuum too. |
| `HullTemp` | 280 | 3 to 350 | Only used when the sun cannot be found. Normally a vessel outside a sealed room radiates to, and newly built hull starts at, the temperature a bare hull settles to in sunlight at the ship's distance from the sun: 278 K at 1 AU, about 205 K at 1.85 AU. |
| `BurstMargin` | 1.1 | 1 to 3 | How far over its rated pressure a canister, bottle or tank can go before it is damaged. The game's own limit is the rated pressure itself, and its canisters are sold full to exactly that at 293 K, so with gas that follows room temperature they would fail in any warm room. 1.1 lets a full canister reach about 49 C (322 K) and leaves 10% for deliberate overfilling; 1.0 is the game's limit. |

### [Walls]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `Enabled` | on | on / off | Rooms have a structure (walls, deck, fittings) with its own temperature. Air exchanges heat with it, shared walls conduct between rooms, and the hull radiates to space. |
| `HullEmittance` | 0.03 | 0 to 1 | Effective emittance of the insulated outer hull, 0 to 1. Real multi-layer insulation is about 0.01 to 0.05; a bare painted wall is about 0.9. Higher = colder ships. |
| `InteriorWallU` | 1.0 | 0 to 20 | Heat conducted through a wall shared by two rooms, in watts per square metre per kelvin. Higher = neighbouring rooms even out faster. |
| `StructureHeat` | 10 | 0.5 to 100 | Heat capacity of a room's structure, in kilojoules per kelvin per floor tile. An arbitrary figure, to be tuned for play. Higher = temperatures change more slowly and heaters feel more sluggish; lower = rooms respond faster but a hot tank swings them further. The air itself is about 0.2. |
| `HeatView` | on | on / off | The PDA's heat view colours walls and floors by the temperature of the structure, where the game colours them by the room's air, and it is brought up to date every two seconds while it is showing. Equipment and loose things still show air. |
| `DecksRadiate` | on | on / off | Count the deck and overhead of every room as outer hull. Off = only outer side walls lose heat. |

### [Sun]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `Enabled` | on | on / off | Sunlight warms outer walls that face the sun and are not in shadow. Off = the hull only ever loses heat. |
| `MatchLight` | on | on / off | The game's own sun lighting comes from where the sun really is, and goes out in a planet's shadow. Off = the game's fixed sun direction. |
| `AirLight` | on | on / off | Air colours the sunlight on your ship: warm yellow in the clouds of Venus, orange when the sun is low, and so on for each world. The light changes smoothly on the way down, and fades at sunset. Off = the game's own light colours, with a sudden change where its scene changes. Needs MatchLight on. |
| `SpaceSunWarmth` | 0.35 | 0 to 1.5 | The colour of bare sunlight in space. 0 = pure white, 1 = the game's yellow, more = yellower still. The brightness stays the same. The light under a planet's air starts from this colour too. Needs AirLight on. |
| `SpaceSunBrightness` | 1 | 0.25 to 2.5 | How bright sunlight on your ship is, in space and under air. 1 = as bright as the game's. Only the picture: it does not change how much sunlight heats the hull. Needs AirLight on. |
| `Moonlight` | 1 | 0 to 3 | Sunlight thrown back onto your ship by a planet or moon close by, in its own colour. 1 = roughly as strong as it would be, 0 = none. Needs MatchLight on. |

### [Atmosphere]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `Enabled` | on | on / off | A ship inside a planet's atmosphere trades heat with the air outside: through its hull, and off its radiators, which also stop radiating to cold space. Moving fast through air heats both. Off = every ship is treated as being in vacuum. Stations are not affected. |
| `RealHeights` | off | on / off | How deep each planet's air is. Off = as deep as the game has it (350 km over Venus). On = as deep as measured, which is far less for Venus (about 118 km), Earth, Mars and Titan: ships start to brake much lower and much harder, rotor ships cannot climb as high, and a drop from high up can kill the crew. Venus, Earth, Mars, Titan and the giant planets are covered. The nav map's band of air follows. Either way the air thins smoothly with height. Best changed before a game is loaded. |
| `RealLift` | off | on / off | Air pushes on a tilted hull. On = with the nose above your direction of travel the air lifts the ship, more so with aerodynamic walls, and a small tilt costs little drag; nose level there is no lift and the rotors carry you; side on is as hard a brake as ever. Off = the game's own: a small tilt costs a great deal of drag, heavy ships get no lift, and light winged ships get theirs with the nose level. For ships you can see; the rest fly without air either way. |
| `RotorThinAir` | 0.3 | 0.2 to 1 | How well lift rotors hold up in air thinner than 100 kPa, while RealHeights is on: efficiency is the pressure over 100 kPa raised to this power. Lower = more lift high up. At 0.3 rotor ships reach roughly 100 km above Venus. 1 = the game's own rule, which at real heights stops them at about 70 km. |

### [Planets]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `TrueViews` | on | on / off | Planets are drawn as they would look from where you are: growing as you come closer, lit from where the sun really is, with a lit ring of haze on the night side, Saturn's rings, a view of the clouds or ground from low orbit, and haze that closes in as you go down into drifting clouds. Only the picture changes. Off = the game's own pictures. |

### [Atmosphere]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `HullAirU` | 2 | 0 to 20 | How much heat the hull passes to or from outside air, in watts per square metre per kelvin at one atmosphere. Hull insulation is made for vacuum and works poorly with gas in it, so this is far more than the hull loses to space. It scales down with outside pressure. Higher = the ship follows the outside temperature faster. |
| `BrakingHeat` | 1 | 0 to 5 | Air heating from speed. Air brought to rest against the hull is hotter than the air around it, by about 0.4 K at 30 m/s, 425 K at 1 km/s and far more above that. 1 = as worked out, 0 = speed does not heat anything, higher = harsher. |

### [Sun]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `SolarRatio` | 1.0 | 0 to 5 | How strongly the hull's outer surface absorbs sunlight compared with how well it radiates heat. About 0.25 for white paint, 1 for grey, 3 or more for bare metal. Higher = sunlit walls gain more. The gain also scales with HullEmittance, since the same insulation that keeps heat in keeps the sun out. |

### [Crew]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `GravityAtrophy` | on | on / off | Muscles waste by the gravity a person is actually in: at the full rate when weightless, slower under a body's pull or a long burn, and not at all above AtrophyFreeG. Off = the game's flat rate everywhere. |
| `AtrophyFreeG` | 0.38 | 0.05 to 1 | Gravity, in G, at and above which muscles stop wasting. 0.38 is Mars. Nobody has measured this between weightless and 1 G; 1.0 with the same curve is the harsh reading. |
| `Enabled` | on | on / off | Crew outside the hull are warmed by direct sunlight. Shade from the ship, a docked ship or station, or a planet stops it. Needs Sun enabled. |
| `Others` | off | on / off | Also apply sunlight to people who are not your crew. Off = only you and your crew. |
| `SuitHeat` | on | on / off | In thin air or vacuum, an EVA suit with its cooling off traps the wearer's own body heat: body temperature climbs at the game's own rate (15 K per hour times insulation) with no automatic recovery. Off = the game's behaviour, where body temperature recovers by itself even in vacuum. Works without Sun enabled. |
| `SuitAbsorb` | 0.2 | 0 to 1 | Share of the sunlight falling on an EVA suit that it absorbs. About 0.2 for a white suit. Someone outside without a suit absorbs 0.7. |
| `BodyArea` | 1.0 | 0.2 to 2 | Area a person presents to the sun, in square metres. |
| `SuitCooling` | 600 | 0 to 3000 | Most sun heat a cooled suit can carry away, in watts. Anything above this warms the wearer. |
| `CoolingPower` | 0.2 | 0 to 1 | Extra electricity the suit's cooling loop draws from the suit battery, in watts per watt of sun heat it carries away. The suit's normal draw is 100 W. |
| `BodyHeating` | 0.025 | 0 to 0.2 | How fast uncooled sun heat raises body temperature, in kelvin per hour per watt. The game's own recovery pulls body temperature back at 15 K per hour, so about 600 W of uncooled heat is break-even. (The physical figure for a 70 kg body is about 0.015.) |

### [Heaters]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `Enabled` | on | on / off | A heater gives out the heat of the electricity it draws (3,960 W for the standard heater), the same in any size of room. Off = the game's heater, which is several times stronger in a small room and weaker in a large one. |
| `Output` | 1 | 0.1 to 5 | Heat a heater gives out, as a multiple of the electricity it draws. 1 = a plain electric heater. |

### [Coolers]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `Enabled` | on | on / off | Coolers work as heat pumps: heat taken from the cold side, plus the electricity used, has to go out of the hot side. A hot side that faces outside is a radiator, which sheds less when the sun is on it. Off = the game's cooler, where heat sent outside simply vanishes. |
| `PlateCapacity` | 3000 | 0 to 10000 | Heat a cooler's cold plate takes out of a room, in watts, at one atmosphere. It is the same in any size of room. Less in thin air. |
| `IdealShare` | 0.5 | 0.1 to 1 | How close the cooler comes to a perfect heat pump, 0 to 1. Power drawn = heat moved x (hot side temperature - cold plate temperature) / cold plate temperature / this. So the hotter the radiator has to run, the more power it takes. The cooler never draws less than the game's standard 274 W. |
| `RadiatorMaxTemp` | 450 | 300 to 700 | Hottest a cooler's outside radiator can run, in kelvin. The radiator runs only as hot as it needs to shed the load; if even this is not enough, the cooler moves less heat. |
| `RadiatorAbsorb` | 0.2 | 0 to 1 | Share of the sunlight falling on a radiator that it absorbs. The radiator has to run hotter to shed it, which costs power, until it reaches RadiatorMaxTemp. |
| `RadiatorArea` | 3 | 0.5 to 10 | Size of a cooler's outside radiator, as a multiple of the stock 2 square metres. A bigger radiator sheds the same heat at a lower temperature, which costs less power. |
| `RadiatorClearance` | on | on / off | A radiator needs a clear view of space. Your own hull, docked ships and other radiators within 10 tiles in front of it take some of that view away. Up to a quarter blocked costs nothing. Past that it sheds less and runs hotter, down to half its view when it faces a wall all round. It does not apply on the ground, where radiators are on the upper hull. Off = every radiator sees all of space. |

### [Equipment]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `Enabled` | on | on / off | Installed equipment warms the room it sits in by the electricity it draws. In a sealed room with no air the heat goes into the room's walls and deck; equipment open to space or mounted on the outside of the hull warms nothing indoors. Heaters, coolers, batteries and reactor parts are handled separately. |
| `Share` | 1 | 0 to 1 | Share of a device's electricity that ends up as heat in its room, 0 to 1. |
| `Largest` | 10000 | 0 to 1000000 | Devices rated above this many watts are left to the game's own heat rule. This keeps reactor parts, field coils, laser arrays and the cargo AI, which draw tens or hundreds of kilowatts, from cooking their room. |
| `VentDraw` | 5 | 0 to 300 | What a powered air vent draws, in watts. The game charges an auto or power vent 274 W, the same as an air pump, for a pressure sensor and a louvre. The heat it gives its room follows the draw. |
| `TreadmillDraw` | 1000 | 0 to 4000 | What a treadmill draws while someone is on it, in watts. The game charges 3,960 W, as much as a heater; real ones run at about 700 to 1,500 W. |
| `TrainerDraw` | 100 | 0 to 4000 | What a strength trainer draws while in use, in watts. The game charges 3,960 W; a resistance machine only powers its electronics. |
| `ExertionHeat` | 700 | 0 to 2000 | Heat a person working out on a treadmill or strength trainer gives the room, in watts, on top of what the machine draws. |

### [Crew]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `ExerciseBreathing` | 6 | 1 to 12 | How much harder someone breathes while working out on a treadmill or strength trainer: oxygen used and CO2 given off, as a multiple of rest. The game has everyone breathe at one rate whatever they are doing. 1 = the game's behaviour. |
| `WeightBreathing` | 0.5 | 0 to 2 | Extra breathing for each g above 1 while someone is up and about, as a share of rest: 0.5 means half again per extra g, so 1.6 times at 2.2 g. Nothing extra while asleep, or inside a sealed suit. 0 = off. |
| `SuitScrubber` | on | on / off | A worn EVA suit's CO2 scrubber soaks the CO2 from its wearer's helmet into its own filter, at the game's own rate, wherever the wearer stands (suits that also filter CO, acid, ammonia and smoke do the same with those). The game's scrubber passes what it takes to the compartment where the wearer stands, or to a bottle or canister lying there, and where it finds neither (between ships, or on a tile no compartment covers) it stops altogether while the wearer keeps breathing out. Off = the game's own. |

### [Equipment]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `ScrubberIdle` | 0.1 | 0 to 1 | Share of its full rate a scrubber draws while waiting on its sensor: fans, sensors and a warm bed. 0.1 is about 400 W for the large scrubber. Air pumps idle at IdleDraw. |
| `ScrubberCycle` | 300 | 0 to 3600 | Once its sensor sets a scrubber going, it runs for at least this many seconds before it will stop, so it works in steady cycles and does not flicker on and off at the alarm's threshold. 0 = the game's behaviour. |
| `HotRoomsHurt` | on | on / off | Powered equipment suffers in a hot room. Above WearTemp it wears faster the hotter the room is; at TripTemp it shuts itself down and stays off until the room has cooled 10 degrees. Air vents, heaters, coolers, batteries, reactor parts and anything on a station are not affected. |
| `WearTemp` | 333 | 280 to 600 | Room temperature, in kelvin, above which running equipment starts to wear. 333 is 60 C. |
| `TripTemp` | 358 | 290 to 700 | Room temperature, in kelvin, at which running equipment shuts itself down. 358 is 85 C, the usual upper limit for industrial electronics. |
| `CriticalMargin` | 10 | 0 to 100 | Equipment the ship most depends on is built to take more: nav consoles, the RCS distributor and lift rotors start to wear, and shut down, this many degrees higher than everything else. |
| `WearPerHour` | 0.1 | 0 to 2 | Share of a device's life lost per hour of running in a room at TripTemp. Less in a cooler room, down to nothing at WearTemp. |
| `HotSmallestWatts` | 200 | 0 to 10000 | Devices rated below this many watts are not affected by a hot room. Keeps doors, beds and other small fittings working. |
| `IdleDraw` | 10 | 0 to 500 | Power a heater, cooler, scrubber or air pump draws while switched on but not working, in watts. The game charges the full rate all the time. |

### [Antennas]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `Enabled` | on | on / off | Transponder antennas use only the power the link needs: one transmits, any others stand by as spares, and transmit power rises with the square of the distance to traffic control. Off = the game's flat full draw for every antenna. |
| `Standby` | 150 | 0 to 2000 | Power an antenna draws for its electronics however little it transmits, in watts. Spare antennas draw this too. |
| `Margin` | 10 | 1 to 100 | Transmit power as a multiple of the bare minimum for the link. At 1, full rated power is reached at the edge of traffic control's range (10 million km); at 10, at about a third of that. |
| `IndoorHeat` | 0.1 | 0 to 1 | Share of an antenna's draw that becomes heat in the nearest sealed room. The rest leaves as radio or is shed by the antenna itself. |

### [Display]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `SunMarkers` | on | on / off | In the PDA's heat view, trace the outer walls the sun is landing on and show a sun indicator: a ray for the sun's direction, a ring when a planet or moon is in the way, and a ground line with the sun's height when landed. |
| `SunIconX` | 0.9 | 0 to 1 | Where the sun indicator sits across the screen, 0 = left edge, 1 = right edge. |
| `SunIconY` | 0.82 | 0 to 1 | Where the sun indicator sits down the screen, 0 = top edge, 1 = bottom edge. |

### [Bounce]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `Enabled` | off | on / off | EXPERIMENTAL. Where sunlight comes in through a gap in a hull and lands on a wall, the lit spot softly lights the compartment around it, in the colour of the surface it landed on. Uses the game's own lamps. Needs Sun MatchLight on. Off by default: try it and watch the frame rate. |
| `Strength` | 0.5 | 0 to 3 | How bright the reflected light is, as a share of the sun's own light, before the surface's colour is applied. A dark hull reflects little whatever this is set to. |
| `MostLamps` | 12 | 0 to 48 | The most reflected-light lamps in the scene at once. The widest beams get them first. Lower = cheaper. |
| `Reach` | 7 | 3 to 16 | How far the reflected light reaches from where the beam lands, in tiles, for a narrow beam. Wider beams reach a little further. Bigger = more of the screen to draw. |

### [Debug]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `Log` | off | on / off | Measure only: every few seconds write what each device on your ship drew, room and battery temperatures, sun, heaters and coolers to BepInEx\\AdAsperaLog.jsonl. Changes nothing in the game. |
| `LogInterval` | 5 | 1 to 60 | Game seconds between log samples. |
| `SuitCO2Log` | on | on / off | Measure only: while anyone sealed in a suit has more than 0.8 kPa of CO2 in their helmet, every 10 game seconds write what their suit's air pumps found and moved, where they stand and their helmet air to BepInEx\\AdAsperaLog.jsonl, with one line in the BepInEx log. It only writes when something is wrong. Changes nothing in the game. |

### [Batteries]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `Enabled` | on | on / off | Installed ship batteries warm up as they charge and discharge, and are damaged if they overheat. |
| `Loss` | 0.05 | 0 to 0.3 | Share of the energy moved in or out of a battery that turns into heat inside it, 0 to 1. Recharging at a station does not count: the station is assumed to cool the battery. |
| `FanCooling` | 150 | 0 to 500 | Heat a battery's fans shed to the room's air, in watts per kelvin at one atmosphere. It falls in proportion to air pressure and is zero in vacuum. |
| `SpecificHeat` | 1.0 | 0.1 to 5 | Heat capacity of a battery, in kilojoules per kilogram per kelvin. Higher = it warms more slowly. |
| `DamageTemp` | 363 | 300 to 600 | Battery temperature, in kelvin, above which it takes damage (363 K = 90 C). |
| `CookTime` | 300 | 0 to 3600 | Seconds for a battery held 30 K above DamageTemp to be destroyed. Damage is faster the hotter it gets. 0 = overheating does no damage. |
| `FanLimit` | 373 | 300 to 1000 | Battery temperature, in kelvin, above which its fans have failed (373 K = 100 C). |
| `FanPassive` | 0.15 | 0 to 1 | Share of FanCooling that still reaches the room's air once the fans have failed, 0 to 1. |
| `Cutout` | on | on / off | A battery that gets too hot disconnects itself: it neither charges nor supplies power until it has cooled. The cutout can fail, more often on a battery in poor condition. |
| `CutoutTemp` | 348 | 300 to 600 | Battery temperature, in kelvin, at which it disconnects (348 K = 75 C). |
| `ReconnectTemp` | 333 | 280 to 600 | Battery temperature, in kelvin, below which a disconnected battery reconnects (333 K = 60 C). |
| `CutoutFailure` | 0.001 | 0 to 1 | Chance that the cutout fails to open on a battery in perfect condition, each time it overheats, 0 to 1. |
| `CutoutFailureWorn` | 0.35 | 0 to 1 | Extra chance of failure on a battery with no condition left. It grows with the cube of the wear: half worn adds an eighth of this. |
| `SalvagedCharge` | on | on / off | A wrecked battery keeps its charge through being wrecked and repaired. One found already wrecked, as on a derelict, is flat four times in ten, full three times in twenty, and otherwise holds 8% to 80%; the game hands those back full. |
| `Runaway` | on | on / off | An overheated battery leaks its charge as heat, then vents its oxygen into the room, then burns. Each stage depends only on the battery's temperature, so cooling it stops it. |
| `LeakRate` | 0.2 | 0 to 2 | Leaking: share of the energy in a battery that turns to heat per hour once it has reached VentTemp. It rises evenly from nothing at DamageTemp. 0 = no leak. |
| `LeakHot` | 3 | 1 to 20 | Leaking: how many times stronger the leak is when a battery cooks hot. How badly it cooks is settled each time it overheats. |
| `LeakRunaway` | 10 | 1 to 50 | Leaking: how many times stronger the leak is in a runaway. |
| `LeakOdds` | 1 | 0 to 3 | Leaking: scales the chance that an overheating battery cooks hot or runs away. At 1 a battery in perfect condition cooks hot 3 times in 10 and runs away 1 in 10; nearly scrap, 4 in 10 each. 0 = always a slow cook. |
| `VentTemp` | 413 | 330 to 900 | Battery temperature, in kelvin, at which its relief valve opens and it vents oxygen and smoke into the room (413 K = 140 C). |
| `VentTime` | 600 | 30 to 7200 | Seconds for a venting battery to lose nearly all of its oxygen, and with it its charge. |
| `IgniteTemp` | 453 | 350 to 1200 | Battery temperature, in kelvin, at which it catches fire (453 K = 180 C, where lithium melts). |
| `BurnTime` | 600 | 30 to 7200 | Seconds for a burning battery to turn nearly all of the energy left in it into heat. |

### [TimeSkip]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `Simulate` | on | on / off | Hours skipped with fast-forward count as hours played for what this mod models: rooms, walls, tanks, equipment heat, heaters and coolers, air moving between rooms, and wear on equipment running in a hot room. Worked through in one-minute steps. Off = temperatures are left as they were across a skip and nothing wears, as before 0.12.1. |

### [Orbits]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `FreshVelocity` | on | on / off | Anything moving on a fixed orbit (planets, moons, stations, and your ship when the game holds it to an orbit while you coast) reports its true velocity at this moment, worked out from its orbit. The game measures it over the last second and refreshes it only every second and a half, so near a planet it can be several m/s out and jumps in steps: relative speed to a station flickers, and leaving the orbit can kick the ship. Off = the game's own. |
| `ConsistentGravity` | on | on / off | When the game puts a coasting ship on a fixed orbit, it works the orbit out with gravity about 1.6% stronger than the gravity that actually pulls ships, so the ship drifts from the path it was flying. On = the orbit uses the same strength. The game does this for your coasting ship (or the docked group it is in) and, during super fast-forward on game 1.1.0.7, for every free coasting ship, AI ships and drifting derelicts included. The gravity that pulls ships, and how stations, planets and derelict fields move, are unchanged. Off = the game's own. |
| `CleanRelease` | on | on / off | When a ship comes off a fixed orbit (you fire thrusters after coasting, you undock from a station, or a super fast-forward ends), it leaves with the orbit's true velocity at that moment, worked out fresh, never a value left over from earlier. A docked group leaves as one: every ship in it gets the same velocity. Ships held in a derelict field are not affected. Off = the game's own. |
| `HoldStation` | on | on / off | The nav station's hold-station autopilot flies with thrust: it matches the target's speed, then holds the ship where that left it, correcting with the RCS (and gas) as needed and coasting while it is within a couple of metres. The game's sets your velocity to the target's outright, does nothing within about 1.5 m/s, and lets the ship wander. Only your own ship: AI ships keep the game's. Off = the game's own. |
| `CarriedGravity` | on | on / off | A ship flying free is pulled only by the body that pulls it hardest, but that body is itself falling round the sun (and a moon round its planet too), carrying its stations and everything else on a fixed orbit along with it. The game does not carry the ship, so near a body it is pushed steadily away from anything orbiting with it: about 6 mm/s2 near Earth, 11 near Venus, 25 near Titan, 110 near Ganymede. Ships slide away from stations and off their orbits, and hold-station spends much of its gas fighting it. On = a free ship is carried along with the body it flies round, exactly as the body moves, so near a planet or moon it behaves as if the body stood still. The pull itself, the gravity felt aboard, plotted courses, and everything on a fixed orbit (stations, derelict fields, docked ships) are unchanged. Off = the game's own. |
| `AccurateStep` | on | on / off | The game steps a free ship with one pull held fixed for the whole frame, taken from where the ship was at the start of the frame to where the planet will be at its end. The longer the frame, the worse that is: at 16x a ship alongside a station in low orbit slides a couple of hundred km off it in an hour, and hold-station burns gas against it. On = each frame is stepped with the pull worked out properly over it (the same gravity, the same thrust), so a ship stays with a station at any time speed. Only free ships near a planet or moon; anything on a fixed orbit, docked, or on a plotted course, and the gravity felt aboard, are unchanged. Off = the game's own. |

### [Traffic]

| Setting | Standard | Range | What it does |
|---|---|---|---|
| `RotorShipsStayInAir` | on | on / off | Ships that fly on lift rotors alone, with no thrusters (the Sundancer, and about a third of the scavengers at the Venus cloud stations), are kept where their rotors can hold them up. The game launched some of them hundreds of km above the clouds, where they simply fell, and sent others on jobs up to the orbital station or its derelicts, where they arrived with nothing to fly on and were lost with their pilots. On = such a ship launches beside its home station when its launch spot is too high for its rotors, and turns down jobs where the air is too thin for them. Ships with thrusters are unchanged. Off = the game's own. |
| `RotorHandFlying` | on | on / off | When a ship with lift rotors and no thrusters flies without a plotted course (pulling away from a station, dodging another ship, closing on a target), the game flies it on the thrusters it does not have, so it gets no thrust at all and falls, even in thick air. On = it flies on its rotors, with the game's own piloting, wherever the air lets them work. Ships with thrusters are unchanged. Off = the game's own. |
| `ParkedShips` | on | on / off | When an AI ship docks at a station and leaves play, the game hides it but keeps moving it under gravity, so at a station in the air or on the ground it falls through the planet and is flung out into space. On = it stays beside the station it docked at until the game brings it back into play. Nothing is stored in the save: its spot is worked out afresh each moment from the station, so ships already flung away in a save come back. Off = the game's own. |

### [Tuning]

| Setting | Standard | What it does |
|---|---|---|
| `Key` | F8 | Key that opens and closes the in-game tuning window. |
<!-- SETTINGS:END -->

## Debug log

For anyone tuning or reporting a problem: tick `Debug.Log` in the tuning window and the mod writes a sample every few seconds to `BepInEx\AdAsperaLog.jsonl` (device power draw, room and battery temperatures, sun, heaters and coolers for your current ship). It changes nothing in the game. Untick it when done; the file rolls over at 20 MB.

Separately, and on by default because it only writes when something is wrong (`Debug.SuitCO2Log`): while anyone sealed in a suit has more than 0.8 kPa of CO2 in their helmet, every 10 game seconds the mod writes a `"kind":"suitco2"` line to the same file, and one line to `BepInEx\LogOutput.log` starting "Suit CO2:". It records where they stand and what the suit's ship has there (a compartment, a tile in no compartment, or no tile at all), their helmet's CO2, O2, pressure and temperature, the suit's switches and what it holds (bottle, battery), and for each of the suit's air pumps what it found as source and destination, what its last run did to the helmet, and, for the scrubber, what the game's own search finds. That names the cause the next time a helmet fills.

## Saves and compatibility

- **Code only.** No new items, conditions or data files.
- **Adding to a save:** safe. Tanks and rooms start from the temperatures the save already has.
- **Removing:** safe. Nothing the mod stores is needed by the game. Tanks keep whatever temperature and pressure they had, so check for any that are over their rating before removing it, because the stock game has no burst margin. Antennas lose their control panel; one left switched off stays off until it loses and regains power.
- **Saves:** structure temperatures are kept. A battery's temperature is now read back from the item after loading (untested). Charge trapped in a damaged battery is not kept.
- **Other mods:** it changes how the game works out where bodies on orbits are and how fast they move (`BodyOrbit.UpdateTime`), the orbit fitted to a coasting ship, a free ship's step under gravity (`ShipSitu.TimeAdvance`, from `StarSystem.UpdateShip` and docked groups), the game's gas exchange between rooms, the pressure-damage check for vessels, station refills, heaters, coolers, what every powered device is charged, crew body temperature, the item info panel and the sun light, where AI scavengers launch, which jobs a ship on rotors alone takes and how it flies by hand (`AIShipManager.SpawnAI`, `TargetNewIfNone`, `AIShipManager.AIIntercept2`), and where an AI ship out of play is kept, and it adds a control panel to antennas. A mod that changes the same things may conflict.
- **Game updates:** written for game version 1.1.0.13; older versions are not supported. See [what to check when the game updates](docs/GAME-UPDATES.md).

## Other mods

- **Ship's Water** (seen in 0.16.13): its Water Recycler stays switched on at 5.8 kW whether or not it has water to treat. With Ad Aspera it idles at 10 W, in power and in heat, until it is treating.

## Not modelled yet

So you know what is and is not physics:

- **Reactor parts, other very large loads and the RTG** still use the game's own fixed heat sources.
- **Cloud.** Sunlight is not dimmed by an atmosphere, and crew and loose tanks outside do not feel the outside air.
- **Radiators are part of the cooler.** They cannot be placed, sized or damaged separately, unless you add [Torchship](../Torchship/), whose coolers and radiators are separate parts. There, several coolers can share a radiator.
- **Time skips** leave out batteries, breathing, scrubbers, fires and leaks, and the sun's direction and eclipses stay as they began; see [Time skips](#time-skips). Any other jump in time of more than a minute (outside fast-forward) leaves rooms, tanks and batteries as they were.
- **Partial shadow.** An eclipse is all or nothing.
- **Windows** lose heat like any other wall and let no sunlight in.
- **Fires** are unchanged.
- **Suit scrubber filters** never fill or need changing; the game has no cartridge for a suit.
- **RCS** is unchanged. The game multiplies its thrust a hundredfold, and this mod leaves that alone.

## Troubleshooting

- **F8 does nothing:** check `BepInEx\LogOutput.log` for "Ad Aspera Per Ostra". If it is not there, BepInEx is not installed or the DLL is not in `BepInEx\plugins`. If F8 clashes with something, change `Key` under `[Tuning]` in the config file.
- **A tank burst:** it went more than 10% over its rating, from overfilling or from heat. Select a tank to check its temperature and pressure.
- **A battery died:** it overheated during a deep recharge. Keep the battery room pressurised and cooled, or avoid running batteries flat.
- **Something else looks wrong:** switch parts off one at a time in the tuning window to find which one, and open an issue with what you saw and the readings from the window.

The reasoning behind each part is in the [design notes](docs/DESIGN.md) and the stock behaviour it was measured against is in [how the stock game behaves](docs/STOCK-1.1.0.4.md). What changed in each version is in the [changelog](CHANGELOG.md). Ideas for later versions are in [ROADMAP.md](ROADMAP.md).
