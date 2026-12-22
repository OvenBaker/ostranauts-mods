# Ad Aspera Per Ostra: design notes

Why each part of the mod exists, what it replaces, and how its numbers were chosen. This describes the mod as of 0.9.10 against Ostranauts 1.1.0.4.

Companion documents:

- [How the stock game behaves](STOCK-1.1.0.4.md): the baseline every change here is measured against.
- [What to check when the game updates](GAME-UPDATES.md): the hooks each part depends on.
- [Changelog](../CHANGELOG.md): what changed for players in each version.

## Aims

1. **Physics the player can reason about.** Gas, heat and power should behave the way someone who knows a little physics would expect, so that planning works and surprises have causes.
2. **A vanilla feel.** No new items, no new art, no new resources. Controls borrow the game's own panels. If a change needs explaining in a tooltip, it is probably the wrong change.
3. **Decisions, not chores.** A change earns its place when it gives the player something to decide: where to put coolers, which side to dock, whether to switch a spare antenna off.
4. **Stock ships must still fly.** A ship bought from the game should work without a refit. Where realism would make every stock ship a furnace, the realism gives way or the supporting equipment is strengthened to match.
5. **Use the game's own numbers** wherever they are sound, and say so when one is replaced.
6. **Safe to add and remove.** Code only. Nothing the game needs is stored.
7. **Retire gracefully.** The hope is that the game eventually does these things itself. Each section says what would make it unnecessary.

Each part has its own on/off switch, and every number is a setting. Defaults are meant to be right; the settings exist for tuning and for finding faults.

Status words used below: **played** means seen working in the game; **calculated** means worked out from the game's code and data and not yet seen in play.

## Air flow between rooms

**Stock.** Every gas moves a fixed fraction towards balance each half second, whatever the size of the rooms.

**Problem.** A cupboard and a hangar equalise at the same speed. Room size, the main thing a player controls, does not matter.

**Now.** Flow through an opening is a volume per second (`Flow.DoorFlow`, 3 m³/s for a door) scaled by the pressure difference; each room's pressure changes by flow over its own volume. Vents and damaged walls keep their stock fraction of a door. Gas carries its temperature. Rooms at equal pressure still swap gas slowly (`DoorMixing`).

**Numbers.** 3 m³/s was picked so two small rooms equalise in a few seconds, as they appear to in stock, while large halls take about a minute.

**Left alone.** Anything involving vacuum, a breach or a leaking vessel.

**Status.** Played.

**Retire when** the game's exchange depends on room volume and opening size.

## Vessels: compression, expansion and room temperature

**Stock.** A vessel's temperature never changes.

**Problem.** Gas law without temperature is half a gas law. Draining and filling have no cost and no risk.

**Now.** Gas left in a vessel cools as gas is drawn out and heats as gas is forced in (`Thermal.Gamma`). The contents then drift towards the room: convection with the room's air, falling with pressure and zero in vacuum, and radiation with the room's structure. The room receives the heat.

**Left alone.** Vessels that are carried, worn or slotted into something.

**Status.** Played.

### Burst margin

**Found in play.** Full nitrogen canisters were destroyed in an ordinary room. Stock canisters are sold full to exactly their rating at 293 K and the game damages at rating plus 150 kPa, so once gas follows room temperature a full canister is over the limit at 294.8 K.

**Now.** Vessels tolerate `Thermal.BurstMargin` times their rating (1.10) before the game's damage applies. Walls and doors are unchanged.

**Numbers.** 1.25 was tried first and judged too generous. 1.10 keeps a full canister safe to about 49 °C and leaves room for a careful player to overfill.

**Decision.** No warning for tanks in hot rooms. If people put tanks in a hot room, they can have fun with the results.

### Station refills

**Found in play.** A refilled tank reached 55,000 kPa and burst, over-pressurising the ship and the station. The mod was treating the station's fill as compression, and the game fills to rated pressure at the gas's current temperature, so a cold tank is overfilled.

**Now.** A station is assumed to deliver gas conditioned to room temperature. No compression heating during the fill; afterwards each vessel touched is brought to room temperature (at least 293 K) and trimmed to its rating. Station battery charging is assumed cooled too, and adds no battery heat.

**Accept took gas out (0.13.0).** Found in the code, the same in 1.1.0.4 and 1.1.0.13. The game gives each vessel in a row the lesser of its room and what is left of the purchase. A tank over its rating has less than no room, so gas was taken out of it, bought or not, and given to the next tank in the row or to nobody. A tank filled cold and since warmed is over its rating: 610 kg at 180 K is about 235 kg more than the same tank takes at 293 K. Now such a tank is given nothing and loses nothing, in the thruster, oxygen and nitrogen rows, with Torchship or without. The fuel, reactor lining and battery rows, and other mods' rows, are as they were. The settling afterwards never leaves a vessel with less than it held before Accept: one that would be over its rating at room temperature is warmed only as far as its rating allows. Tested as sums and on the game's own code (`tools/orbit-tests.sh kiosk`); not played.

**Status.** Played.

**Retire when** the game gives vessels a temperature that follows use.

## Walls and structure

**Stock.** Rooms have air and nothing else. Walls store and conduct no heat, and nothing is lost to space except through the cooler.

**Problem.** Without losses there is nothing for a heater to do, and without thermal mass every change is instant.

**Now.** Every sealed room has a structure temperature, kept in the room's otherwise unused solid-temperature stat. Air exchanges heat with it; shared walls conduct between rooms; outer walls, and by default every deck and overhead, radiate to space through insulation (`Walls.HullEmittance`, 0.03, in the range of real multi-layer insulation).

**Numbers.** `StructureHeat` (10 kJ/K per tile) is arbitrary and chosen for feel: rooms respond over minutes. A 25-tile room at 20 °C loses about 260 W. Measured in play: a 185-tile room lost roughly 800 to 1,200 W.

**Decision.** Decks and overheads radiate because the game's world is a plane and a ship has a top and a bottom.

**Not kept.** Structure temperature is not saved; it restarts at the air temperature.

**Status.** Played.

**Retire when** rooms lose heat through their hull.

## Sunlight

**Stock.** The sun heats nothing, and its light always falls on the same side of the ship relative to its heading.

**Problem.** Distance from the sun is the largest real thermal fact about a spacecraft, and it is absent. Mercury and Jupiter feel the same.

**Now.** The sun's direction comes from the ship's real position and heading, turned into the deck plan. An outer wall gains heat if it faces the sun and a ray towards the sun leaves the ship, and anything docked, without hitting structure. A planet or moon on the line shades everything. Flux falls with the square of distance. Everything is in the orbital plane, so in flight only side walls are lit.

The hull is surveyed only when the ship is first seen and when the game rebuilds its rooms, turns its plan, or docks or undocks it. Shadows are recast when the sun has moved two degrees round the ship.

The game's sun lights are turned to the true bearing and switched off in shadow (`Sun.MatchLight`). The decision was to get the direction right and not to change the sun's size: even from Mercury it is nearly a point.

**Numbers.** Gain = emittance x `SolarRatio` x flux x lit area. The same insulation that keeps heat in keeps the sun out, which is why the emittance appears.

**Status.** Direction and the lit-area reading are played. Eclipse is calculated.

### On the ground

**Decision.** A ground station is assumed to sit at the equator of a roughly spherical body, turning in the plane the game draws. A docked ship has its upper hull to the sky and stands on legs, so the underside still radiates to vacuum. Radiation to the ground is ignored.

**Now.** A ship counts as landed when it is, or is docked to, a station within 10 km of a body's surface. The game's own "ground station" class is not used because several surface stations, OKLG included, do not carry it. By day the upper hull takes sun in proportion to the sun's height; walls take none; at night there is none and the sun lights go out. Cooler radiators are taken to be on the upper hull. Docks whose backdrop is underground or underwater never see the sun.

Crew outside on the ground are in sun unless walls or doors close them in on three of four sides within twelve tiles. The game has no roofs, and open yards are floor, so this is a guess at what a roof is.

**Status.** Detection is played at OKLG ("sun 82 deg above the horizon"). The roof rule is calculated.

**Not done.** A hull in an atmosphere should trade heat with the outside air. This matters at the Venus cloud cities (about 140 kPa at 335 K), barely on Mars (0.6 kPa), and nowhere a cold-gas ship can reach.

**Retire when** the game heats hulls by sunlight.

## Heaters

**Stock.** A flat 3,960 W of electricity for heat that is divided by room volume: 21 kW in a cabin, 1.3 kW in a hold. Full draw whether or not the thermostat wants heat.

**Problem.** The same heater is five times over-unity in one room and a third efficient in another, and the player has no way to know.

**Now.** A plain electric heater: its electrical draw comes out as heat in its room (`Heaters.Output`, 1). With no air the heat goes into the structure. A heater that is on but not called for draws `Equipment.IdleDraw` (10 W).

**Status.** Calculated. An idle heater drawing its full rate was measured.

**Retire when** heater output stops depending on room volume.

## Coolers

**Stock.** A 600 K surface whose effect is divided by each side's room volume, the two sides unbalanced; heat sent outside vanishes; flat 274 W.

**Problem.** There is no heat rejection in the game at all. A cooler works identically in Mercury's sun and Jupiter's shade, and where it faces does not matter.

**Now.** A heat pump with a radiator, version 1: one unit holds both the cold plate and the radiator.

- The cold plate takes up to `PlateCapacity` out of its room, whatever the room's size.
- Heat taken plus electricity used leaves by the hot side.
- Outside, the hot side is a radiator of `RadiatorArea` times the stock 2 m². Its temperature is solved as the lowest that sheds the load plus any absorbed sunlight, up to `RadiatorMaxTemp`; at the limit the cooler moves less heat.
- Electricity follows the lift: COP = `IdealShare` x plate temperature / (hot side - plate), with the lift never under 20 K and the COP capped at 12. While working it never draws less than the stock 274 W.
- Hot side in another room: the heat goes into that room's air. Both sides in one room: no cooling, and the draw is added as heat.
- Idle: `Equipment.IdleDraw`.

**How it got here.** The first version used a fixed three watts of heat per watt and a fixed 400 K radiator, which is better than a perfect heat pump can do at that lift. The correction, raised in review, was that the cold plate is a fixed-size component and power should follow the temperature difference between the sides.

**Numbers.** `PlateCapacity` went from 1,000 to 3,000 W and the radiator to three times stock when equipment heat arrived, because stock ships carry one or two coolers and a stock-size radiator cannot shed 3 kW at any sensible temperature. In shade a cooler running flat out takes 3,000 W for about 1,100 W; in Earth-distance sun about 2,000 W; near Mercury it reaches its limit and manages about 850 W.

**Consequence wanted.** You cannot easily turn a docked ship, so which side the coolers are on matters.

**Clearance (0.13.0).** The author: "we should probably penalise you putting a radiator directly facing your own ship", and "We can be generous". From each outer tile of a radiator 16 rays go out across the deck plan, spaced so that each carries the same heat (equal steps in the sine of the angle). A ray is blocked by any hull, floor, door or fixture tile, or by another radiator's outer row, within 10 tiles, docked ships included. Half the view lies above and below the plan and never counts; the first quarter blocked is free; with everything blocked the radiator keeps half its view. All of those are placeholders.

- Rays start at the tile's outer face, so hull or radiators in line with it never count: every stock cooler on a flat flank has its full view and the same figures as before (`tools/cooler-tests.sh` compares them with the old sums bit for bit).
- **The view scales the glow and what the sky sends back, together.** What a blocked share faces is hull, or another radiator, near its own temperature, which gives back about what it takes.
- **In an atmosphere** the air still reaches the fins, so what it carries off is not reduced. In thick air the check therefore costs little.
- **On the ground** it does not apply. Ad Aspera already takes a landed ship's radiators to be on the upper hull under open sky (that is how the sun falls on them), and the deck plan says nothing about what is overhead. A cooler that worked in the yard would otherwise lose heat to a dock wall it is not facing.
- A radiator's sunlight is worked out as before, by one line to the sun; being blocked does not shade it twice.
- Worked out once per layout: again only when something is fitted to or taken off the ship or one docked to it, its rooms are rebuilt, its plan is turned, or it docks or undocks. A door opening or shutting does not count. Each ship keeps the list of its own radiators, and is only searched for them again when one of its own coolers or radiators (or another part a mod has asked to have watched) changes, its rooms are rebuilt, or it docks, undocks or moves on the deck plan.

**Coolers and radiators apart (0.13.0).** The physics stays here and the parts live in Torchship. `AdAspera.Radiators` is the way in: a mod sets `Detached` to say where a cooler's heat goes (radiator tiles and facing, area, temperature limit, plate rating, and something that boils on the same link), and everything else is this mod's ordinary cooler. A detached cooler has no stock behaviour to fall back on, so it runs with `Coolers/Enabled` off as well. What boils takes only what the radiator cannot shed, and needs no lift, so it costs the standing draw and no more.

**Several coolers on one radiator (0.14.0).** `HotSide.Sharing` names the other coolers on the same radiator. It then has one temperature: where what it sheds, less the sunlight on it, equals the heat and the electricity of all of them, each at its own lift. So it runs hotter, and each pays more. At the limit all get the same share of what they want. Each cooler is asked in its own second, so it goes by what the others wanted in their last step. That is exact while the wants hold still, and up to a second late when one changes. With nobody else on it the sum is the old one, to the last bit. `tools/cooler-tests.sh` checks the energy balance in every order of asking.

**Jackets on gas vessels (0.13.0).** `AdAspera.TankJackets` is the other public class, for Torchship's cooling sleeves. A mod says which vessel wears a jacket, its conductance, the cooling head's watts and its set point. The jacket takes the place of the vessel's bare surface, the head follows the coolers' rule for its electricity, everything it moves goes into the room, and a station fills a vessel whose head is running at its set point. The arithmetic is in `Torch/JacketModel.cs`. A vessel without a jacket goes through the same steps as before.

**Status.** Calculated.

**Retire when** the game has heat rejection that depends on sun and radiator.

## Equipment heat

**Stock.** Equipment is a 310 K surface worth a few watts. Only the heater, RTG, cargo AI and fire matter.

**Problem.** Electricity disappears. With walls that lose heat, a working ship ought to be warmed by its own equipment and need cooling, as real spacecraft do.

**Now.** Any installed device adds what it draws, times `Equipment.Share`, to the room it sits in. In a sealed room with no air the heat goes into that room's structure instead. A device open to space or mounted on the outside of the hull gives nothing indoors, which falls out of the rule and needs no list. Devices carry no temperature of their own, so one that cannot shed its heat does not yet cook itself; that is on the roadmap.

**Left alone.** Batteries, heaters and coolers (their own rules); any device rated above `Equipment.Largest` (10 kW), which covers reactor parts, field coils, laser arrays and the cargo AI at tens to hundreds of kilowatts each (stock rule, awaiting their own pass); the RTG, which generates and so never passes through the power hook; and everything on a station. Stations are full of powered devices and are assumed to have their own cooling plant.

**How it was sized.** The worry was turning stock ships into furnaces. Two tools settled it: the debug log on a real flight, and a model over the stock ship files (`tools/balance/model.py`). The findings:

- Antennas are most of a small ship's load, and they sit outside, so they are not room heat.
- A starter pod makes roughly 3 kW indoors against about 1.7 kW it could shed. That is why coolers were strengthened.
- Moving the antenna's load onto indoor equipment to preserve stock endurance does not close: no stock bridge can shed it.

**Decisions.** The nav station stays at the stock 2 kW, judged reasonable for inertial and active positioning, sensor integration and displays. An "eight hours per battery" target was a guess and was dropped as a goal; this is not a tuning exercise. The battery's job is partly reserve: with nav and sensors off a ship runs air and thermals for days.

**Time skips.** After a skip the game charges powered devices for the whole gap in one call while heaters and coolers do nothing for it. Any power call covering more than five seconds therefore gives no heat, and room, vessel and battery steps covering more than a minute are dropped. Temperatures are frozen across a skip.

**Status.** Calculated.

**Retire when** device power becomes room heat in the game.

## Antennas

**Stock.** Every antenna draws its full rating all the time: 8.9 kW, or 16.1 kW hardened. A second antenna changes nothing but the bill. Antennas have no panel.

**Problem.** Two thirds of a small ship's power goes on a transponder broadcast. Worked through: an ID, position, bearing and velocity broadcast to the 450 km at which patrols notice a ship needs a few hundred watts at peak and a few watts on average. Transmitting kilowatts beside a station would deafen its receivers and breach every real radio service's first rule, minimum necessary power.

**Now.**

- One antenna per ship is the primary. Others are backups on `Antennas.Standby` (150 W). If the primary stops, a backup takes over within five seconds.
- The primary draws standby plus the rest of its rating scaled by `Margin` x (distance to traffic control / 10 million km)², capped at the rating.
- `IndoorHeat` (10%) of the draw warms the nearest sealed room.
- Antennas get the game's plain on/off panel.

**Numbers.** The 10 million km scale is the game's own traffic-control range, and the stock rating happens to be about what reaching a station dish at that range needs, so the stock figure survives as the far-range cost. `Margin` 10 is an ordinary link margin. The 150 W floor covers the electronics. The 10% indoors reflects the look of the item: most of it is outside, part is internal.

**Decisions.** A duplicate antenna is redundancy, with only one active at a time. The tooltip says "primary" and "backup", not "transmitting", because actual transmission is momentary. No signal input on the panel for now.

**Known rough edge.** The panel uses the antenna's existing access point, which is outside the hull. Repairs belong outside; the panel ought to be reachable from inside.

**Status.** Calculated. Stock draw and the single flag are measured and read from code.

**Retire when** antenna power stops being flat, or the game adds antenna controls.

## Batteries

**Stock.** No temperature that matters.

**Now.** Installed ship batteries have a temperature. `Loss` (5%) of energy moved in or out becomes heat. Fans pass it to the room's air in proportion to pressure, so in vacuum they do nothing; the case also radiates. Above `DamageTemp` the battery is damaged.

**Decisions.** Fan cooled, so a battery in vacuum is how you cook one. The battery is taken to be something like a closed lithium-air cell. Charging losing more than discharging, and battery fires, were discussed and deferred.

**Visibility.** Battery temperature is in the tooltip and written to the stat the PDA heat overlay reads.

**Status.** Normal use is played (batteries sit a degree or two above the room). Deep recharge is calculated.

**Retire when** batteries produce heat in the game.

### Runaway (0.11.0)

The battery is treated as a closed lithium-air pack: lithium metal, an organic electrolyte and its own oxygen reservoir. A charged one therefore holds fuel and oxidiser together, and the hazard scales with charge.

- **Stages are a function of temperature only.** Leaking above `DamageTemp`, venting above `VentTemp`, burning above `IgniteTemp`. Nothing is latched, so anything that cools the battery stops the stage it is in. This is deliberate: the game has no tool that puts a battery fire out, and other mods (or a player with a canister of cold gas and a thermostat) must be able to.
- **Energy.** 1 kWh stored is 3.6 MJ of heat when it leaks or burns. Oxygen is 6.3 mol per kWh (2 Li + O2 -> Li2O2, two electrons per O2, 2.96 V). Vented charge leaves as oxygen and produces no heat; the lithium left behind is not modelled.
- **Trapped charge.** `Powered.PowerStoredMax` is capacity times condition, and the game trims charge to fit. The trimmed amount is kept per battery as stranded energy and released by the same leak and burn rates. It is not saved.
- **Room fire.** A burning battery in a room with air calls the game's `VFXFire.AddFireAt` on itself every 20 s. The game's fire then lives or dies by its own rules; the battery's heat does not depend on it.
- **Hook for other mods.** The temperature is written to the item's `StatSolidTemp` each step and read back at the start of the next. If the value is not the one written, it is taken as the battery's temperature. Cold gas in the room also works, through the fans.
- **Not checked in play:** whether the game swaps a destroyed battery for a different object part-way through a burn (which would end tracking early), and whether `StatSolidTemp` on items survives a save.

### Cutout and fans (0.11.1)

- **Cutout.** Real packs isolate themselves at 60 to 70 °C. Here: open at `CutoutTemp` (75 °C), close at `ReconnectTemp` (60 °C). While open the battery is left out of the lists `Powered.GatherPower` and `Powered.QueryPower` draw from, and its `PowerRechargeAmount` is zero.
- **Failure.** One roll per overheating episode: `CutoutFailure + CutoutFailureWorn x (1 - condition)^3`, defaults 0.001 and 0.35. Cubic so that a battery in fair condition is nearly as safe as a new one and only a wreck is a real gamble. A failed cutout stays failed until the battery cools below `ReconnectTemp`. It is deliberately not shown anywhere: the player learns of it from the battery's temperature and what follows.
- **Consequence for the design.** With the cutout working, a battery cannot reach the leak temperature from its own use. Runaway then needs a failed cutout, a hot room, a neighbouring fire or damage, which is how it goes in practice.
- **Fans.** Dead above `FanLimit` (100 °C), leaving `FanPassive` (15%) of the rated exchange. A leaking battery therefore cannot recover unaided even in air.

## Crew

**Stock.** The sun does not warm crew, and body temperature recovers by itself even in vacuum, so suit cooling does nothing.

**Now.**

- Crew outside in direct sun absorb flux x area x absorptance. A cooled suit carries away up to `SuitCooling` and pays for it from the suit battery. The rest warms the wearer.
- With `SuitHeat`, a suit with its cooling off in thin air traps body heat at the game's own uncooled rate, and the stock recovery cannot undo it.

**Decisions.** Shade stays exactly as stock: being shaded inside a derelict is warm but stable, and that was not to change. The suit is assumed to cool by sublimating water, as real suits do; water is not modelled and a four-litre bladder would outlast the battery, so only electricity is charged. A suit body is tight and insulating and the helmet holds the air, so there is no helmet-off special case. A flat suit battery is an oxygen problem before it is a heat problem; the heat warning may save you.

**Status.** Suit heat is played (310.68 K with a battery-less suit). Sun numbers are calculated.

**Retire when** suit cooling has an effect in the game.

### Suit scrubbers (0.12.11)

**Found in play.** Mining an asteroid, a powered EVA suit's helmet reached 1.19 kPa of CO2 and kept rising, 0.18 kPa in 41 s.

**Stock** (read in code, 1.1.0.4 to 1.1.0.13). `HelmetCO2` takes all of the helmet's CO2 every second (its volume is the helmet's own 0.125 m³) and must give it to something where the wearer stands: something airtight lying there, else the compartment there on the suit's ship or a docked one. If it finds nothing it does nothing at all. Its last resort, the suit's own airtight contents, comes from `CondOwner.GetCOsEarlyOut`, whose visitor never hands on what it finds, so that is always nothing (shown outside the game on the game's own classes, `tools/orbit-tests.sh scrubber`). The amount taken never depends on where it goes: into a room, a vacuum compartment or a bottle on the floor it is all of it each second, with no pressure limit; with nowhere to go it is none. Since one working second empties the helmet, a reading that climbs for 41 s means the scrubber did not run once in that time. The oxygen feed (`HelmetO2`, a pump) moves the bottle's whole mix in proportion, so CO2 that reaches a bottle comes back with the oxygen; saves show O2 bottles holding a little CO2 and no nitrogen, which only a scrubber can have put there.

**Now.** A suit on someone (worn or in hand, as the game's own test allows) keeps what its scrubber takes in its filter, as real suits do (lithium hydroxide, or regenerable metal oxide), at the game's sum, with the wearer as the only source. The game's run is skipped, so nothing is taken twice. Inside a ship, the few grams an hour a sealed wearer breathes out no longer reach the ship's air.

**Decisions.** The filter never fills: the game has no suit cartridge, and adding one would be a new item. Pressure suits are left alone: their vent (`HelmetVent`, a pump) never stops, as a pump's search of the suit's contents works, though where it finds no compartment it vents the helmet's air into the suit's own O2 bottle.

**Diagnostic.** `SuitCO2Log` writes a record every 10 s while a sealed wearer's CO2 is over 0.8 kPa: where they stand and what the suit's ship has there, each suit pump's source, destination and last effect, and what the game's own search finds. The exact spot on the asteroid that gave no compartment was not established.

**Status.** Calculated, not played.

**Retire when** the game's suit scrubber keeps what it takes, or finds somewhere to put it wherever the wearer stands.

## Seeing it

**Principle.** A hazard the player cannot see is a bug. Each new quantity is shown somewhere the game already shows things.

- The item info panel (select an item): temperature on batteries; cooling, power, radiator temperature and duty on coolers; heating and duty on heaters; role and power on antennas. The rows are made from the panel's own row prefab, and pointing at one gives a sentence of explanation, which is where explanatory text belongs. Vessels need nothing: the panel already shows gas temperature.
- The PDA heat overlay for batteries and vessels.

A mistake worth recording: these were first added to `GUITooltip.TooltipTextFormat1`, which the game only uses in inventory and trade windows. Items standing in the world never show it, so nothing appeared, and it was not caught until play.
- Not duplicated, because the game already shows them: battery draw, and tank pressure as a share of rating.

The F8 tuning window is a debug tool and is not in the game's style. A wall panel in the game's style is on the list.

## Debug log

`Debug.Log` writes a sample every few game seconds for the current ship: each device's average draw and room, rooms, batteries, heaters and coolers, thermostats with their settings and links, sun, crew. It measures only. It exists because the game cannot be run outside itself, so a logged flight is the test harness. The first log reconciled device draw with battery loss to within half a percent and overturned the nameplate assumptions.

## Things deliberately left alone

- **RCS.** The game multiplies thrust by 100 and calls the system cold gas. No heating story covers it: the full factor needs plasma temperatures and gigawatts. Heating the propellant to 2,000 K would be an honest power sink (about 0.5 kWh per kg) but explains only a small part. Left for now.
- **Nav station power.** 2 kW is reasonable.
- **Cold embrittlement, real-gas behaviour, humidity, thermal stress, partial eclipses.** Out of scope or invisible to the player.
- **Shade on EVA.**

## Open questions

- Whether the roof rule for landed crew is right in practice.
- How stock coolers are oriented on stock ships, and so how often their radiators are sunlit.
- Whether thermostats and the stronger coolers cycle sensibly together.
- Whether a mixed-gas tank still overfills at stations.
- Whether the antenna panel opens, and from where.
