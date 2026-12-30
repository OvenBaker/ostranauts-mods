# Torchship

A fusion drive for Ostranauts that runs at four fixed firing rates and reads its performance from the parts fitted. Fuel has weight. Not yet released.

Version 0.29.0, for game version 1.1.0.7 (also runs on 1.1.0.4). The new gas tanks, fittings, L-pump, hoses, coolers, radiators, peroxide generator, peroxide intake, electrojets, gas heaters, atmosphere scoop, oxygen extractor, gas extractor, Great Gong reactor, Valadares ring reactor, two-panel, tandem and wide nav consoles, refitted ships and the two drydocks were built and checked against 1.1.0.13; on 1.1.0.4 the game's data lacks parts of the stock canister they are copied from, so they are all left out, the refitted ships and the drydocks with them, and the rest of the mod runs as before.

The nav console's course limiter is a lever with a scale engraved in g (marks at 1, 1.5, 2, 3, 4, 5, 6 and 8 as standard, evenly spaced; the setting `LimiterPositions` takes 2 to 10 values from 0.1 to 20 g). It moves smoothly and stays wherever it is put; between two marks the limit runs straight from one to the next, so halfway from 6 to 8 is 7 g. A course is plotted to stay within the limit it stands at, and the torch safety holds it to 2 g (3 g on a ship with a Great Gong reactor) whatever the lever says. With the reactor off, for an RCS course, the game's own slider is shown instead. `ThrottleTopG` now only sets the continuous drive's throttle (FixedRates off) and carries limiter settings from before 0.1.6 over to the lever.

## Courses to ships

A course plotted to another ship, by torch or thrusters, goes to where that ship will be when you get there, and ends at its speed. The game by itself aims at a point fixed beside the nearest planet, thousands of kilometres off after a few hours.

- **A ship on a plotted course** is met along that course, or falling freely from the end of it.
- **A ship held on an orbit** is met on that orbit.
- **Any other ship** is taken to go on falling as it is, round a planet or the Sun. One that fires its engines or plots a new course after you have plotted yours will not be where you arrive: plot again.
- **A faint contact**, whose place the sensors only guess at, is flown to where the map draws it. That can be out by a fifth of its distance. Plot again once it is clear.
- **A ship close round a planet** may be met by a course that gets there a little early and drifts beside its path until it comes. Now and then every course to such a ship runs too near the planet, and a pilot's check gives none.
- As before, a torch course stops 300 km short, and moving the crosshair off the ship moves the end of the course with it.
- **With another of your crew at the console** when the course ends, the autopilot flies the rest of the way to the ship by itself, on the thrusters if it is close, and lets go beside it. With you there, or nobody, it lets go where the course ends.
- **On the map**, the time slider draws the target of the course shown where that course expects it, so the two meet at the end. If the ship has since gone another way, by 300 km or more, the game's own ghost is drawn instead: plot again. A faint contact's ghost is always the game's own.
- Stations, planets and points in space are plotted to as the game does it.

## What a pilot gives you

A ship with a qualified pilot at the nav console (someone with Spaceship Operations working the console, the game's own test) gets two things on a torch course. Without one, the console and its plots are as they always were.

- **Entry points.** Every station that sits inside a planet's air (the Venus aerostats, the Mars ground stations) gets a second target on the nav map: a small diamond straight above it, at least 50 km over the top of the planet's air data and outside every no-wake zone, turning with the planet so it stays overhead. It is named after the station, such as `VNCA ENTRY`. Plot to it and the course ends there, at rest above the station, ready to drop in under gravity instead of arriving at torch speed. Over Venus and Mars that is 350 km above the stations, 50 km above their no-wake zones. The ship starts to fall as soon as the course ends: with the torch off it is inside the zone, where the torch is locked, after three minutes over Mars and just under two over Venus. With Ad Aspera's `RealHeights` on, a point that high would mean a deadly fall, and one low enough would lie in the station's no-wake zone, where the torch is locked. So each station has a point on both sides, just above the air and just outside the zone, named `ENTRY E` and `ENTRY W`. Where two stations are close, they share the one between them, such as `VCBR-VNCA ENTRY`. Courses to them go round the no-wake zones while the lock is on. From there, drop, and fly the last 300 km or so to the station on rotors or thrusters.
- **Courses that go round things.** A torch course that would pass too close to a planet, moon or the Sun is plotted round it, as one continuous flight: the ship never stops on the way. Too close means inside the body's solid radius or the top of its air, whichever is higher, plus 10%, or 0.2 AU from the Sun. The course bends by real burns across the ship's motion at the same limit as every other burn, slows before swinging round a planet if it must, and the fuel, time and peak acceleration shown are those of the longer course. A course may start or end closer than that (leaving orbit, arriving at an entry point), but only from more or less overhead: within 60 degrees of the start or end, seen from the body's centre, the course may come down to just under that point's own height, never into the air for a point above it; everywhere else the full keep-out applies, so it never skims round the planet low. Every course plotted with a pilot (on Engage and on every replot too) is checked as the game will fly it, waypoint to waypoint, with each body where it will be at that moment; in any air the game's drag on the crew is added to the thrust and must stay within the torch safety's 2 g, or a Great Gong's 3 g (the course limiter's setting with safeties off). If no way round can be found, or the course fails that check, no course is plotted.

The settings are in the `Pilot` section: `EntryPoints`, `EntryHeightKm`, `EntryAboveRealAirKm`, `AvoidBodies`, `KeepOutMargin`, `SunKeepOutAU`.

## Gas tanks, station fill and regional prices

The first of the new equipment. It is part of the mod in every save, with no setting to turn it off; the per-save choice of drive does not cover it.

- **Five tank sizes.** A 1x2 canister (1.75 m3), a 2x2 standing tank (3.9 m3), a 1x3 long tank (2.5 m3), a 3x5 broad tank (12.4 m3) and a 4x4 bulk tank (13.2 m3), all rated to 41.4 MPa like the stock canister. Each is fitted and removed like the stock canister, comes loose, breaks and is mended the same way. The 1x2 and 1x3 grew from the stock canister and the 2x2 and 3x5 from the stock tanks built into the deck, so they come in two families: empty they weigh 511 kg (1x2), 731 kg (1x3), 647 kg (2x2) and 2,056 kg (3x5), and the 2x2 weighs less than the 1x3 though it holds more. The 4x4 lies wholly under the deck: crew walk over every tile of it, and other things can stand on it. With the deck framing it stands in for taken off, it weighs 1,307 kg. Its picture shows three cylinders under the deck grating, with a small flat designation plate at the centre. Prices, fitting work and toughness go the same way. These figures are a first fit and may change. Tanks never merge: two side by side stay two tanks. A fitted tank counts as a canister when the game names and prices a room: it makes an engineering room, and a cabin with one in it is no longer quarters.
- **Designations.** Each tank is designated for one gas: O2, N2, CO2 or any gas, and named for it. From a canister's or tank's menu a crew member can change its designation to another, and the stock canisters take the same change; the gas inside stays as it was. With Tinker & Tailor installed they need a T-Inker surface printer in hand to repaint the markings.
- **Station fill.** At a station's refuel kiosk the O2, N2 and RCS rows fill by designation. First the tanks attached to the ship (installed O2 canisters and tanks, and tanks on the air pumps' and RCS intakes' inputs), sharing what you buy in proportion to the room in each. Then, once those are full, the tanks you marked from their menu with *Mark for Station Fill*. An O2 tank gets oxygen wherever it stands; a CO2 tank is never filled. A row for ammonia fills fitted stock gas canisters: first those an evaporator feeds from, holding ammonia or empty, then any other that already holds ammonia. An empty canister anywhere else is left alone, since it could be meant for any gas. A row for peroxide fills fitted peroxide tanks, those a generator feeds from first. Untested in play.
- **Regional prices.** The kiosk's O2, N2, RCS, ammonia, peroxide, helium-3 and heavy water prices depend on the station's region: the game's price times a factor for that region, from 1 to 4 times by default for O2, N2, ammonia and peroxide, 0.8 to 1.2 times for helium-3 (cheapest at Luna and Titan) and 0.8 to 2 times for heavy water (cheapest at Ceres, the Jovian moons and Titan). The factors are placeholders for tuning in play, in the `RegionalPrices` settings: `PricesO2`, `PricesN2`, `PricesNH3`, `PricesPeroxide`, `PricesHe3` and `PricesHeavyWater`.
- **Sold by traders**, empty, in every designation (O2 and N2 most often): the 1x2 and 1x3 where loose O2 and N2 canisters are sold, the 2x2, 3x5 and 4x4 where the big N2 tank is. Damaged ones of every size and designation at K-Leg's Scrap Kiosk.

Each tank has its own pictures in every form and designation. The ship's O2 readout does not yet count the new O2 tanks. A save made before this version loads with the tanks added; removing the mod from a save loses the tanks and the gas in them.

## Gas fittings, the pressure valve and the L-pump

Small parts that join bottles to the things that use them: air pumps, RCS intakes, the refuel kiosk's station fill. There is no piping. A fitting joins the bottles on its own neighbouring tiles to whatever has its input on the fitting's outlet tile, and fittings never join to each other. Like the tanks, they are part of the mod in every save.

- **Cross coupler and straight coupler.** Up to three bottles on one input, each with its own tap. The cross sits on the input tile with bottles on its other three sides; the straight coupler is a 3x1 bar along a wall with a bottle behind each tile, feeding the tile in front of its middle. Bottles on open taps share their gas, so pressures even out and gases mix. On a pump's delivery tile it fills the open bottles, emptiest first. Taps start shut, and taking a bottle off shuts its tap.
- **Priority coupler**, cross and straight. Three bottles that never mix: port 1 is used until it is empty, then port 2, then port 3. It cannot fill bottles.
- **Switching connector.** Two bottles and a handle, A, SHUT or B. Only the live side's bottle is used; SHUT starves whatever draws from it.
- **Splitter.** A head under one bottle that offers it on two neighbouring tiles, each with its own tap, so two things can draw from one bottle. There is no reserve: the jets can empty a bottle the cabin pump also draws on.
- **Vent-to-space target.** Stands on the floor against the hull. A pump delivering onto it sends the gas overboard; nothing can be drawn back through it. A bottle standing on it with a pressure valve lets its excess out overboard. With no bottle on it, a pressure valve fitted to the target itself relieves the room: air above the setting goes overboard.
- **Suit-bottle refiller.** A head on an oxygen canister: *Fill O2 Bottle* tops up the bottle in the suit the crew member wears, up to the bottle's 20.7 MPa or until the pressures are even. It refuses anything that is not oxygen.
- **Pressure valve.** A small loose valve with set stops: 50, 100, 150, 200 and 300 kPa, 1, 5, 10, 20.7 and 41.4 MPa, and RATING (the rating of what it is fitted to). Raise or lower the setting from its menu, then fit it from the menu of a canister or tank (a relief valve: above the setting it lets gas out into the room, or overboard from a vent target) or of an air pump (as a regulator, the pump stops delivering at the setting; on the intake, the pump draws only above it). It senses total pressure, not oxygen.
- **L-pump.** A 2x3 pump set in a wall, in right and left hands (*Change Layout* swaps them while it is loose). Two intakes side by side on one side of the wall, the delivery on the other. It moves four times a turbo pump's flow, 154.4 L/s with turbo on, and stops at 300 kPa on its delivery side, so it cannot fill a canister. It draws 1,094.4 W, 2,160 W with turbo.
- **The breathing reserve.** A mixing coupler with the breathing bottle's tap open shares that bottle with everything else on it, so a manoeuvre can empty it. Put the breathing bottle on port 3 of a priority coupler, or on the other side of a switching connector, and the jets cannot reach it while the others last. The pressure valve does not protect it.
- **Station fill** counts the bottles behind a fitting as attached to the ship: a mixing coupler's open taps, all three on a priority coupler, the live side of a switching connector, a splitter's bottle.
- **Sold** where loose O2 and N2 canisters are sold, the L-pump where the supply kiosks sell air pumps. All are fitted, removed, broken and mended like the stock parts they are made from. Masses, prices, power use and shop chances are placeholders for tuning.

## Hoses

A hose lets a bottle stand away from what it feeds, within one room. Each hose is a piece of equipment of its own, in three lengths: short (1 to 5 tiles from end to end), medium (3 to 8) and long (6 to 11). Each is sold coiled in six colours: safety orange, blue, yellow, green, red and charcoal. The colour belongs to the hose, so each colour is its own stock. Untested in play.

- **Laying.** Install the coil as any part. In build mode, click the tile for the first end, then each corner in turn, then the last end: each click adds the straight run from the last point. Click the last end again to finish, or click an earlier tile of the path to take it back there. Where the next run cannot go, the cursor's tile shows red and a message says why. Right-click stops laying. The crew then fit it as they fit any part.
- **Where it may go.** Open floor in one room, never through a wall, door or docking clamp. Each end stands on free floor or under a bottle, but not both ends under one bottle. The tiles between must be clear of anything fixed. Hoses cross each other, the later one drawn on top; an end never shares a tile with another hose or a fitting head.
- **While it is down.** Crew walk over it and loose things can be dropped on it. Nothing else can be fitted on its tiles, except a bottle under either end.
- **What it does.** A bottle under one end is offered on the other end's tile, as a splitter's outlet offers its bottle: an air pump's or L-pump's intake, or an RCS intake such as a Kang, there draws from it, a pump delivering there fills it, and station fill counts it as attached. With a bottle under each end, the two share their gas as on a mixing coupler. A damaged hose joins nothing. A hose joins bottles to things that use them, never to another hose, and never carries liquid.
- **Ends only.** Select it at either end. Uninstalling takes up the whole hose as its coil. It is fitted, removed, broken and mended like the stock canister, and sold coiled where the fittings are: one length or another at a little over half the restocks, in every supply kiosk and at K-Leg's Scrap Kiosk, which has damaged ones too. Masses, prices and shop chances are placeholders.
- **Not yet:** a fitting does not reach through a hose (a hose end on a coupler's port does not join that coupler), and taking up the floor under a hose is not stopped.

## Wall coolers and hull radiators

The stock cooler is one big unit with its radiator on its back, so it has to stand against the hull. These come apart: the cooler stands in the room against any wall, the radiator goes on the hull, and the coolant finds its own way between them inside the walls. They can also stand back to back on the same wall, as the stock one does. The sums are Ad Aspera's. Like the tanks, they are part of the mod in every save. Untested in play.

- **Wall coolers.** Small (1 kW, draws 91.2 W), standard (3 kW, 273.6 W as the stock one) and large (6 kW, 547.2 W), at one atmosphere: one, two or three tiles wide. They fit as the stock cooler does, without its radiator: one row in the wall, one on the room's floor, and clear floor in front. They face south as first placed. The wall stays airtight. They have the stock cooler's panel and take a thermostat. Like the stock cooler under Ad Aspera, they draw more when the radiator has to run hot.
- **Hull radiators.** 3, 5 or 7 triangles wide (3, 4 or 6 tiles), one row in the hull wall and one outside. The five-wide is the stock cooler's radiator: 6.0 m2 at Ad Aspera's default, 3.6 and 8.4 m2 for the others. Rated 450 K, or 550 K, which sheds more from the same width and costs the cooler more power. They need no power. A worn one has less area; a broken one none.
- **The link.** A cooler takes the nearest free radiator within eight wall tiles, or shares the nearest one if none is free, counted from tile to tile along the walls. A door breaks the run, and so does any gap. The pair stays together through saving, loading and refits until one of them is taken away, broken or cut off. Nothing is drawn and nothing has to be laid. With no radiator the cooler stops and its panel says why.
- **Back to back.** A wall cooler and a radiator can share wall tiles, cooler inside and fins outside, whichever is fitted first and in any size that fits the wall. One of each: no other fixture shares a wall tile with either. Taking one out leaves the other. The small and large coolers can be centred on a three wide radiator, the standard one on a four or six wide; any other pair stands at least half a tile off, and works just the same.
- **The fins keep everything off.** A radiator claims the middle of its wall tiles and leaves the one at each end free, as the stock cooler does. Outside, nothing else can be fitted on any tile its fins cover, or fins over anything fitted there. Lights, conduits and struts can.
- **Radiator pump.** 1x1, in a wall, 120 W. With one running on the way, the link reaches 16 tiles. It works for one cooler, and a second one adds nothing.
- **Clear view.** Hull, docked ships and other radiators in front of a radiator take away some of its view. See Ad Aspera's `RadiatorClearance`.
- **Ammonia evaporator.** 1x3 through the hull: vent outside, chamber inside, with an ammonia canister against the chamber. A cooler finds it as it finds a radiator, and can have both. OFF shuts it. AUTO boils only what the radiator cannot shed. DUMP leaves the radiator idle and cools at twice the cooler's rate. A canister of 228 kg takes about 312 MJ: 26 hours of a standard cooler flat out. The vapour goes overboard, or into whatever sealed room the vent opens in, where it is poison. It draws only 20 W but shuts without it.
- **Ammonia** is sold by the canister. Once installed, it is an ordinary gas canister. Every station's refuel kiosk refills it.
- **Sharing.** Several coolers can run on one radiator. It has one temperature, so with more heat to shed it runs hotter and each cooler draws more. One standard cooler flat out runs a five-wide 450 K radiator at 344 K in shade and draws 1.3 kW. Two on the same one run it at its limit, and each cools 2.9 kW and draws 3.4 kW. At the limit every cooler gets the same share of what it wants. Coolers that are off or idle put nothing on it.
- **Picking the radiator.** The cooler's menu lists the radiators in reach, up to twelve, nearest first: where each stands from the cooler, its size, and whether it is used. Point at one and it lights up. A crew member sets the cooler to it. The choice is saved with the cooler. While that radiator is broken, gone or out of reach the cooler is on automatic, and it goes back to it when it can. "Radiator: Automatic" in the same menu undoes the choice.
- **Stock coolers are replaced on every ship, station and wreck**, yours or not, each time one is loaded around you: when you load a save, start a game, or a ship arrives or is bought. Each becomes a standard wall cooler and a five-wide 450 K radiator, back to back where it stood, on just the same tiles: 130 kg and $7,360 together, the same room, power points and view, the same cooling for the same power. Settings, wiring, wear, name and owner are kept. A broken one becomes a broken pair, and a loose one, on the floor or packed away, a loose pair. One with a job waiting, or with no room for the radiator, stays as it was and is looked at again the next time its ship is loaded. Shops that sold stock coolers sell our coolers and radiators in equal numbers, of every size and rating, the standard cooler and the five-wide 450 K radiator most often; scrap kiosks the damaged ones. All 396 working ones on the game's own ship plans can be replaced; how many of a wreck's are broken is up to the game's dice. The crew log tells you about your own ships, the BepInEx log about the rest. It cannot be undone, so keep a copy of your save.
- **Info panel.** A selected cooler lights up its radiator, and shows its size, where it stands, whether you picked it, how many others share it and the length of the link; a radiator shows its size, how many coolers it serves and their heat, its temperature, links and view; an evaporator its setting, the ammonia left and the rate it boils.
- **Sold** where the fittings are, damaged ones at K-Leg's Scrap Kiosk; coolers and radiators of every size also at the furnishings kiosks, in place of the stock cooler: the standard cooler and the five-wide 450 K radiator about every other restock there, each other size about one in five. Masses, prices, power, work and shop chances are placeholders for tuning.

## Cooling Sleeve

A cold canister holds more gas at the same pressure. A cooling sleeve goes over a canister, insulates it and chills it to 230 K, 180 K or 130 K. Untested in play.

- **For canisters that stand on one tile**: the stock ones for oxygen, nitrogen, CO2 or any gas, ammonia included. It cannot be placed on a larger tank, stock or Torchship's. It is installed on the canister's own tile, before or after the canister, and either can be taken up without the other. A conduit has to reach that tile.
- **Set by hand** from its menu: 230 K, 180 K (as sold), 130 K, on or off. A stock canister full of nitrogen holds 375 kg warm, 477 kg at 230 K, 610 kg at 180 K and 844 kg at 130 K.
- **At the refuel kiosk**, a canister whose sleeve is running is filled cold, to its rating at the sleeve's setting, in one visit. You pay for the gas, not for the cold.
- **Chilling gas already aboard takes time**, about 5 hours for a stock canister to 230 K, 13 to 180 K or 33 to 130 K: fast at first, slower as it gets colder. It draws up to 1,000 W, and all the heat goes into the room, up to 3.0 kW. A standard wall cooler just keeps up with one; a small one does not. Once cold it draws about 35 W to hold 230 K, 125 W to hold 180 K, or 350 W to hold 130 K.
- **Without power** it still insulates, and a cold canister warms over a day or two. Damaged, it does nothing. One filled cold is far over its rating once warm, and the same goes for turning a full one up to a warmer setting: fit a pressure valve.
- **The manoeuvring-gas gauge** counts a cold canister as full when it is full at its own temperature.
- **Sold** where the fittings are, damaged ones at K-Leg's Scrap Kiosk. Figures are placeholders for tuning.

## Peroxide Generator

Power without a reactor. It breaks strong hydrogen peroxide into steam and oxygen, spins a small turbine with it and blows the rest overboard. It starts by hand with no electricity, so it can wake a ship whose batteries are flat. Like the tanks, it is part of the mod in every save. Untested in play.

- **Generator.** 3.6 kW for 36 kg of peroxide an hour. Two tiles wide, through the hull wall: a capped vent with side slots outside on the left, one row in the wall, the machine on the floor inside. Left and right are as seen with the outside at the top. Its power leaves by the cable box at its **right** end: run a conduit with your batteries on it through the wall tile behind the box. With no conduit there it still runs and burns, and the power is lost.
- **Start and stop** it from its menu; a crew member pulls the lever. It burns the same whether anything uses the power or not. With the batteries full, the rest is wasted. It leaks 260 W of heat into the room.
- **Tank.** One tile, 1,094 kg, 30 hours. It has to stand right against the generator, inboard of its left half: a liquid never goes through a hose or coupler. Keep the tile beside the tank clear, since the generator is worked from there. Tanks are sold empty. Every station's refuel kiosk has a peroxide row, which fills every fitted peroxide tank: $5 a kilogram (a trial price; $5,470 for a full tank, $180 for an hour of running), times the region's factor, cheapest at K-Leg, Luna and Mars and dearest at the Venus aerostats. What is in the tank counts in the ship's mass.
- **It stops by itself** when the tank runs dry, is broken or is taken away, or when something blocks the vent, such as a wall or a sealed room round it. Its info panel says which.
- **Recovery condenser.** Gets some oxygen back out of the exhaust. One tile wide, one row in the wall and one on the floor, directly at the generator's left side, on the same wall and turned the same way, where the steam pipe joins them. It works nowhere else, and there is one place for one at each generator. It needs a hull radiator to itself, within eight wall tiles, or sixteen with a radiator pump. It takes as much as the radiator can cool, a fifth of the exhaust at most: about 17% on a five-wide radiator in shade, about 9% with that radiator facing the sun at Earth's distance. There is nothing to set, and it needs no power.
- **The oxygen** goes into the vessel on the tile in front of the condenser, if that is empty or holds oxygen: up to 3 kg an hour. A hose end or coupler there works too. With none, or once it is full, it goes overboard.
- **The water** goes into the ship's drinking water tanks if you have the Ship's Water mod (by another author; not required): any fitted, whole tank with room, wherever it stands, up to 4 L an hour. Without that mod, or with no room, it goes overboard. As that mod has it, water in its tanks does not count in the ship's mass.
- **Radiators.** Wall coolers choose first, and a condenser never takes one a cooler has. One the condenser already has stays its own, unless you give it to a cooler from that cooler's menu.
- **In wrecks** the tank is empty or nearly so.
- **Info panel.** Output and how much of it is used, whether there is a conduit behind the cable box, peroxide left in kilograms and hours, the share recovered and what keeps it from being more, and where the oxygen and the water go.
- **Sold** where the fittings are, damaged ones at K-Leg's Scrap Kiosk. Masses, prices, work and shop chances are placeholders for tuning.
- **Settings:** `PricePeroxide` (`Economy`, 5.00) is the price of a kilogram; if you had an earlier test build, your settings file still says 2.40; `PricesPeroxide` (`RegionalPrices`) the factor for each region. Below about $1.76 the oxygen and water got back are worth more than the peroxide; with Ship's Water, at its standard price for water, below about $2.08.

## Peroxide for Jets

The generator's peroxide can also drive the ship: a peroxide intake turns it into hot gas for the jets that take it: the Osei-Brandt Cob and the other new jets below. Test build: untested in play.

- **Peroxide intake.** Three tiles by two of floor: a row of catalyst tubes that fills five of them, and the peroxide tank stands on the sixth, at the back right. It draws 50 W while it feeds a burn and next to nothing between burns. Without power, or switched off, it feeds nothing. **If you fitted one with an earlier test build, uninstall it before you update:** it was a tile narrower and would come back half a tile off.
- **Peroxide goes first.** Jets for hot gas burn it before ordinary gas. To save it, choose "Switch Off" on the intake's menu: they then burn ordinary gas only.
- **What it gives:** 1.8 times the thrust of plain gas for each kilogram, with no heater and no power for heat. Each intake has gas for two Cobs, or for strength 3.5 in all. Jets for hot gas burn that first and take ordinary gas for the rest.
- **Stock jets cannot use it,** the Chimera included. With only stock jets aboard the peroxide just sits there: the console does not count it, and the intake says "nothing: no jet aboard takes hot gas".
- **One tank can serve a generator and an intake at once:** wall, generator, tank, intake, in a line. There is then no room for a recovery condenser's oxygen vessel.
- **What the console shows.** Propellant is the kilograms of gas and peroxide together. Delta-v is what they can really give, so go by that before a long burn.
- **Out of gas,** the jets for hot gas fly on alone, as strong as the intakes can feed. **Out of peroxide,** they burn gas, as hot as your heaters make it.
- **Fuel** comes from the peroxide row at the refuel kiosk. The RCS row sells only gas, and never counts, charges for or fills a peroxide tank. What is in the tank counts in the ship's mass, and leaves it as you burn.
- **Osei-Brandt Cob.** The peroxide jet of earlier test builds, stronger. Two tiles wide, through the hull where a CL-03 would go, and it needs no power. On peroxide it has 3.15 times an S-Lift's thrust. Without peroxide it burns ordinary gas at 1.75, or hotter with gas heaters aboard. $12,000, sold at the supply kiosks beside the peroxide intake and tank, damaged ones at K-Leg's Scrap Kiosk.
- **The intake** is sold where the fittings are, damaged ones at K-Leg's Scrap Kiosk. $2,500; price, work and shop chance are placeholders for tuning.

## Electrojets

Gas jets for hot gas: more thrust from the same gas, for a lot of power while they fire. The heat can come from a heater in the jet, from gas heaters aboard, from peroxide, or from all of them together. They burn ordinary gas from your stock intakes, in one bank with your stock jets. Test build: untested in play.

Thrust is an S-Lift's being 1, at full thrust in one direction. "On its own" is with the jet's own heater alone; "fully heated" is with enough heaters aboard.

| Jet | Goes where | Thrust cold | On its own | Fully heated | Its own heater | Price |
|---|---|---|---|---|---|---|
| Chimera (stock) | across a corner, 3x3 | 1.25 | 1.69 | takes no hot gas | 228 kW | $7,000 |
| Obuya Jiko | one tile of wall, 1x3 | 1.0 | 1.0 | 1.75 | none | $4,000 |
| Bellandi Saetta N and Saetta S | one tile of wall, 3x4 | 1.6 | 2.24, in a pair 2.35 | 2.8, in a pair 2.94 | 341 kW | $9,000 each |
| Halcyon-Reyes Serenade | two tiles of wall, 2x5 | 1.5 | 2.4, set to performance 2.63 | 2.63 | 519 kW, set to performance 686 | $20,000 |
| Tsukuyo Nue | across a corner, 4x4 | 1.5 | 2.25 | 2.63 | 416 kW | $19,000 |
| Tsukuyo Nue Pro | across a corner, 4x4 | 1.65 | 2.48 | 2.89 | 416 kW | $32,000 |
| Osei-Brandt Shire | three tiles of wall, 3x5 | 4.5 | 6.08 | 7.88 | 821 kW | $38,000 |
| Osei-Brandt Cob | two tiles of wall, 2x3 | 1.75 | 1.75 | 3.06, on peroxide 3.15 | none, and no wiring | $12,000 |

**Heat adds up.** Gas heaters aboard heat the gas for every jet that takes hot gas, and a jet's own heater adds to that. Together they reach 1.75 times the thrust of plain gas and no more; then the jet's own heater draws nothing. So a jet with a heater is better at once, and a few heaters aboard take it the rest of the way. Peroxide gives 1.8.

**The Jiko and the Cob have no heater of their own.** Gas heaters aboard, or a peroxide intake, do it, wherever they stand. Gas heaters need only power.

**The Serenade has two settings,** "Set to Stock" and "Set to Performance" on its menu. In performance it reaches 1.75 by itself, and puts about four times the heat into the room it stands in. It keeps its setting when you take it out.

**Saettas go in pairs.** Set an N and an S two tiles apart along one wall, facing the same way, and they lock into each other's gaps. Each then pushes 5% harder, as long as the other is switched on, for no more power. A row of them in turn works too, but a second neighbour adds nothing. Two of the same kind do not fit that close.

**Free tiles.** The Saettas, Serenade, Nues and Shire do not fill the whole of their outline, and nor do the Orochi and the Compressore. You can walk on the rest and put things there.

| Heater | Takes | Heat | Price |
|---|---|---|---|
| Bellandi Barrel Heater | 1x3 of floor | 700 kW, for one and a half Jikos | $6,000 |
| Tsukuyo Heater Module | 1x3 of floor | 900 kW, for two | $10,000 |
| Obuya Kiln | 2x3 of floor | 1,700 kW, for nearly four | $11,000 |
| Tsukuyo Orochi | 3x3, solid in the middle; an intake for three canisters | 1,050 kW, for two | $42,000 |
| Bellandi Compressore | 2x3, solid on the middle row; an intake for one canister | 350 kW, for most of one | $6,500 |

- **Heaters join up.** Side by side, or in two rows facing each other, they are drawn with one pipe between them. You lay nothing, and it makes no difference to how they work. Two Compressores facing each other can share the row their outlets are on.
- **The heat is the same however you fly.** Pushing gently, or forward, sideways and turning at once, only takes less or more gas and power.
- **Match them to your jets.** They want 458 kW for each S-Lift's worth of strength, less what the jets' own heaters give. With too few the jets push less: half the heat gives 1.42 times plain gas, not 1.75. With none they are on their own heaters, or plain gas jets. More than they need is no use.
- **Your stock jets get nothing from them.** They are not made for hot gas.
- **Heaters warm the room they stand in** while the jets fire, up to 5.6 kW for a Kiln, more when you push in several directions at once. In a small sealed room five minutes of that is close to 60 degrees in the air, so give them space, an open door or a cooler. A jet's own heater warms its room too.
- **The stock Chimera is now an electrojet,** with a heater of its own. It gave twice the thrust of plain gas for 28 W. Now it gives 1.35 times, needs the power above, and costs $7,000 where it was $12,370. This changes every Chimera in the game, those on your ship too. Without the mod it is the stock part again.
- **Power** comes from whatever their conduit is joined to: the reactor first, then batteries. They draw it only while they fire, and never more than the jets can use. A full 81 kWh battery heats about 1,050 kg of gas in a Chimera or a Shire, 690 kg in a Nue, 550 kg in a Serenade, and 420 kg to the full 1.75.
- **Without enough power they fire cold,** like any gas jet. They leave each battery's last tenth alone, so a burn never puts your lights out, and come back on by themselves once there is power for five seconds of them all.
- **What the console shows** is what you have now: acceleration and delta-v drop when the heaters go cold. With gas heaters, peroxide or a jet that needs them aboard it also says "jet gas x1.47" under your power: how hard the ship's hot gas pushes, plain gas being 1. Heaters give 1.75 at most and peroxide 1.80. "jet gas x1.47, 1 heater off" means a gas heater is broken, switched off or short of power.
- **On a ship with one of these jets each jet gives its own thrust.** The game averages all of a ship's jets alike, which would give your stock ones some of the heat. A ship with only Chimeras is as the game has it.
- **A course plotted on the jets** counts on the heat you had when you plotted it. If the power or the peroxide runs out on the way, the course ends with the autopilot alarm.
- **Computer pilots** always get a Chimera's 1.35, and only cold thrust from the others.
- **Info panel.** What a jet gets out of a kilogram now, and what keeps that from being more; on a Saetta whether it is paired; on a gas heater what it last drew, what all those aboard are rated for and what your jets need.
- **Sold** at the furnishings kiosks: the Jiko and the gas heaters where the S-Lift is, the other jets where the CL-03 is, the Nue Pro only as a rare find, about 3 restocks in 100. The Cob is at the supply kiosks, with the peroxide parts. Damaged ones of all are at K-Leg's Scrap Kiosk. Masses, prices, work and shop chances are placeholders for tuning.

## Atmosphere Scoop

Bottles air while the ship flies through a planet's atmosphere. Test build: untested in play. Its price and power are the author's; every other figure is a placeholder for tuning.

- **The part.** Four tiles wide and five long, standing on floor anywhere: its duct goes through the deck to a 4 m2 mouth on the hull's underside. The mouth faces the top of its picture. Its one outlet is on the back edge, on the second tile from the left, with the control box beside it; it is worked from the tile behind the control box, which has to be clear. Loose, it packs down to four tiles by three.
- **Where the gas goes.** Into the vessel behind its outlet, the way a pump delivers: a tank standing there, or the vessel a coupler or hose end there leads to. A 4x4 bulk tank lined up edge to edge behind it takes the outlet on its top row. It stops at that vessel's rating (41.4 MPa for our tanks); with no vessel, or a full one, what it takes in goes back out with the cooling air.
- **What comes in.** The air outside, as it is, cooled to about room temperature: on Venus mostly carbon dioxide with a little nitrogen. Smoke is knocked out and goes overboard. Sulphuric acid is kept with the rest. It takes a share of the air crossing its mouth, 3.9% in cold air and 3.1% in warm, so thicker air and more speed bring more: about 43 kg a second at 150 m/s in Venus's 80 kPa layer, 280 kg for every kilometre flown. A 4x4 tank fills in about four minutes there.
- **When nothing comes in.** Docked, held to a station, hovering or landed: no airspeed. In vacuum: no air. Above about 450 K of ram-heated air, about 726 m/s in the cold cloud layer or 518 m/s near Long Beach, it shuts its mouth by itself (HOT AIR) and opens it again once the air reaching it is below 440 K.
- **Power.** 5.5 kW while it bottles gas, a trickle otherwise; with no power it takes nothing. Its heat leaves with the cooling air, so it does not warm the room it stands in (it needs Ad Aspera, which Torchship requires, for the air outside).
- **The mouth lever** is in its menu: Shut Mouth and Open Mouth. Shut, it draws nothing.
- **Info panel.** Mouth open or shut; the catch in kg/s, or why nothing is coming in (mouth shut, no power, too hot, no airspeed, no air outside, no vessel, vessel full); the share of acid in the air outside, open or shut; the airspeed; the ram temperature, which is that of the air reaching its coolers; the vessel's pressure against its rating. The Air Data module below shows the air on the nav console as you fly.
- **Sold** loose only at the atmospheric docks, the Venus cloud cities: one restock in five at the supply kiosks of Long Beach Terminal, Cloudbreak and Porto do Encantado and at the Kang trader in the San Diego Mall; damaged, about three restocks in a hundred at the Aerostat scrap kiosk (Cloudbreak and Porto do Encantado). 1,200 kg, $80,000 ($10,341 damaged). Its running picture is the author's design; the other forms (off, damaged, loose) are made from it by script.

## Air Data module

The NASA Navigation Air Data Module is an instrument for dives, to go with the scoop. It goes in the nav console. Its panel is the size of Flight Dynamics' and goes in the same place, so it can stand in for that one, Mooring Control or the Transponder. It came with Flight Plan 0.1.2; one you bought then is this one, as long as both mods are updated together. Test build: untested in play.

| Window | What it says |
|---|---|
| ALTITUDE | How far the ship is from the surface. The same figure as Target Data's RNG under Point of Ref. |
| ABOVE AIR | How far the ship is from the edge of the air: minus inside it, plus above it. The edge is where the pressure is 0.05 kPa, the game's own line for air. |
| CLIMB RATE | Metres a second straight up. Minus is down. |
| AIRSPEED | Speed through the air. The same figure as Target Data's VREL: the game's air does not turn with the planet. |
| AIR TEMP | The temperature of the air outside. |
| RAM TEMP | How hot the air runs against the hull at this speed. Amber from 440 K: the scoop shuts its mouth at 450, and opens it again below 440. |
| PRESSURE | The pressure outside. |
| AIR MIX | The three largest gases in it, by share of the pressure. No air in the game has more. One decimal under 10%, two under 1%, so that you can watch Venus's sulphuric acid thin out as you climb. |

- **The air is the ship's own:** the same the scoop works in, as Ad Aspera has it, smooth between the game's heights. With Ad Aspera's `RealHeights` on, the module shows that air, and the edge is where the air first slows a ship.
- **A dash** means there is nothing true to say. The pressure and temperature need at least 0.01 kPa outside, and the ram temperature and the mix 0.05. A ship held to a station, the ground or an orbit has no airspeed.
- **At a giant** there is no ground. The altitude is the height above the radius the game gives it. There, as anywhere, the game counts you as having crashed when it reaches nought.
- **Beside a small moon** with no air, everything about the air goes to dashes, even if a planet's air is close by. The game takes a ship's air from the nearest body by its centre, so the ship really is in a vacuum there, and a scoop takes nothing in. It happens low in Jupiter's air right under Metis. The altitude and climb rate stay the planet's. Far out from everything the two can part as well: ABOVE AIR is always for the nearest body, and ALTITUDE for the one that pulls hardest.
- **Beside Target Data.** ALTITUDE and RNG take off the ship's own size, so they reach nought when the game says you have hit. Both go by the body that pulls hardest. They part only while station keeping, when Target Data shows the other ship. VREL also carries on where there is no air, and while the ship is held.
- **Where the air is read.** The game takes a ship's outside air the ship's size further up than its middle, and so does this module. The pressure, the temperatures, the mix and ABOVE AIR are therefore for a point twice the ship's size above the ALTITUDE shown: 40 m for each tile of its length, so 1.2 km for a ship of 30 tiles. Flight Dynamics reads its pressure at the ship's middle, so it shows a little more.
- **Damaged,** it shows nothing until it is repaired.
- **Sold** on every other restock at the supply kiosks that have the Course Plot module. Not at Polaris's counter in San Diego, which does not buy it either: it is NASA's. $280 on top of a bare module board.

## Approach View module

The Zhuangzi Navigation Approach View Module is a narrow screen for the nav console that shows the way in to the target under the crosshair. Your ship is always at the foot of it and the target always at the head. It works no controls. Its panel is as tall as Target Data's and half as wide again, and goes to the left of that one, over part of Course Plot. Test build: untested in play.

| On the screen | What it says |
|---|---|
| The ship at the foot | Turned as your nose is, against the line to the target. |
| The dashed line | Where you are going if you touch nothing. Red, and ending beside the target, if you will pass it by. |
| The arrow by the ship | Which way you slide across the line, longer when faster. |
| BRAKE | Where a full push must start to stop you at the target. Once you are past it, it flashes red behind you. |
| GROUND | Which way is down. Shown only when the target does not fall with you: a city in Venus's air, a ground station, the planet itself. |
| DIV | What one mark on the line stands for. |
| ETA | How long until you are there if you touch nothing: range over closing speed. Target Data divides by the whole speed between you, so its ETA is shorter while you slide sideways. A dash if you are not closing. |
| RANGE, CROSSING | The same figures as Target Data's RNG and VCRS. |
| CLOSING | Speed toward the target. Minus is away. |
| BEARING | Target Data's BRG, but as plus to the right of the nose and minus to the left. |
| MISS, BRAKE AT | How wide you will pass, and the range at which to brake. Near the ground, HEIGHT and CLIMB take their place. |

- **Keep Target Data.** It alone says who the target is, and the game's Reserves module and flying tutorials read their figures from it.
- **The full push** is what the console's engine mode gives now: thrusters while they have gas, rotors where the air holds them, less what gravity takes. The torch is not counted.
- **The line is straight.** It does not bend for gravity, so if you are falling, watch CLIMB.
- **Sold** at the supply kiosks that sell the stock Course Plot, about one restock in four, and not at the Polaris counter in San Diego, which does not buy it either. $1,187 before the shop's own prices ($249 damaged). The figures are placeholders.

## Approach module

The Testudo Navigation Approach Module flies your ship to a stop near the ship or station under the crosshair. Test build: untested in play.

1. Put the crosshair on the target.
2. Set **SPEED**, the fastest it will close, and **STOP AT**, how far off it stops. Each has a - and a + key. A press changes the figure by 1 m/s or 0.1 km. Hold the key and it runs, faster the longer you hold it. It runs by the game's clock, so at 16x it runs away from you.
3. **TIME** and **DELTA-V** show what it will take from where you are. An H after the time means hours and minutes.
4. Press **ENGAGE**. If its light stays dark, the ship's log and yours say why.

| Lit | What it is doing |
|---|---|
| TURN | Swinging the nose to the target. It gathers no speed until that is done, but brakes and stops any sideways drift at once. |
| CLOSE | Gathering speed, then coasting. |
| BRAKE | Slowing down. |
| STOP | The last stretch. It stays lit as long as you lie at the distance you set, whether or not Approach is on. |

- **On arrival it turns on station keeping** beside the target and lets go: ENGAGE goes dark, and the console's station keeping switch comes on. To go on to another target, turn station keeping off first.
- **Mind the throttle.** Approach does not go by your throttle, but station keeping does. In a planet's air, open it far enough to hold the ship up before you arrive, or you will sink.
- **1 km is the least.** Try to go under it and STOP AT flashes ERR.
- **It does not warn you** if the delta-v is more than you have, and does not look at what is in the way. The course is straight, through a planet if there is one.
- **Speed and distance can be changed on the way.** Changing the crosshair makes no odds: it goes to the target it was engaged on.
- **It is gentle:** about 1 g at the most beyond holding the ship up, 1.4 g if it has to brake from more than the speed set.
- **Thrusters or rotors** as the engine mode on your console says, never the torch. Your throttle does not limit it.
- **Rotors in a planet's air:** it reckons with the wind on the hull and, under Ad Aspera's `RealLift`, with the lift. It will not engage if your thrust cannot hold you still at the target.
- **The figures leave out drag,** and a second or two of easing at each change, so expect to be some seconds later. With time sped up it takes a little longer to settle.

**It lets go** if you press ENGAGE again, touch a thrust or turn key, start an autopilot or a flight plan, or dock. Also if the target is gone, the console loses power, or the module is taken out or damaged. It says so in the logs, and sounds the console's alarm if it was not your doing. Cruise and Approach cannot both be on. **Super fast-forward is refused** while it is on; 16x is fine. A saved game carries on.

**Sold** at the supply kiosks that sell the stock Course Plot, about one restock in four, and not at the Polaris counter in San Diego, which does not buy it either. $440 on top of a bare module board ($90 damaged). The figures are placeholders. How it works, and which choices are ours: [docs/APPROACH.md](docs/APPROACH.md).

## Flight Plan module

It flies a short list of steps by the clock: turn, burn, wait, light the torch. It is a manual autopilot. It does not know where the ship is, where it is going or what is in the way, and it corrects nothing. If your ship has taken on cargo, the burn does less. If you were pointing the wrong way, you still are. It was a mod of its own, Flight Plan, until 0.29.0: modules and plans in your saves carry on. Test build: untested in play.

The Polaris Navigation Flight Plan Module goes in the nav console like any other. Kiosks that stock the Course Plot module may have one, and so may San Diego's Polaris trader. Its panel is the same size as Course Plot's and goes in the same place, under the time slider and beside the map, so you mount one or the other there.

It wears the Course Plot module's picture until it has its own.

### Writing a plan

Nothing is typed. The keys down both sides of the screen work the line beside them.

**The plan page** shows up to ten steps, one beside each key, the total time the plan takes and the delta-v (DV) of its burns. Press a step's key to open it. ADD puts a new one at the end.

| Step | What it does |
|---|---|
| TURN | Turns by so many degrees, up to 360: minus is left, plus is right. It turns at 6 degrees a second, from wherever the ship is pointing. |
| RCS | Fires the thrusters forward, back, left or right for so long, at full, 75, 50, 25 or 10% thrust. |
| WAIT | Does nothing for so long. |
| TORCH | Sets the torch to one of Torchship's firing rates for so long, then back to standby. |

**A step's page** has what it is on the left (type, direction, thrust or rate, and how long a turn takes) and what to do with it on the right: move it earlier or later, insert one before it, delete it. Under those, DELTA-V is how much a burn changes your speed. At the bottom is when the step ends, counted from now. PLAN goes back.

On this page the four keys under the screen set its time or angle, shown in amber:

| | - and + | -- and ++ |
|---|---|---|
| Time | 1 second | to the next whole minute |
| Turn | 1 degree | to the next 15 degrees |

A turn goes down through 0 to the left. Hold a key down and it repeats. After two seconds, times go ten times as far.

The plan is kept on the console, and in your save.

### On the map

**Looking ahead.** Move the map's time slider, on any nav console, and the whole map shows that later moment: every ship, station and planet where it will be, with its name. Ships with a plotted course are on it. Everything else coasts. The map stays on what it follows, and MAP AHEAD in the corner says how far ahead you are looking.

**With the Flight Plan module and a map on the same panel,** your ship is where the plan takes it, and the map also shows:

- **The way there:** an orange line, with a tick where each step ends and a small box where you are now. It is drawn as your target sees you, so the target sits still and the line shows you closing on it or drifting past. With no target it is drawn from what the map follows, or else from the nearest big body.
- **In the corner:** your distance from the target at that time (RNG), your speed relative to it (VREL), and the closest you come to it on the way.
- **Arrows at the edge** when something is off the map: one for the target, two for your ship. Zoom out, or set Tracking Mode to it.

As you work on a plan, the time slider goes with it: to the end of the step you have open, or of the whole plan on the plan page. On the plan page, - and + take the map through the plan, one step's end at a time; ++ goes to the end and -- back to the present. The step you are at turns amber. Move the slider yourself and it stays there until the next change. RUN, or another panel, takes the map back to the present.

While the ship is docked to a station or on another autopilot there is no line, since a plan cannot start from there. The forecast also stops where the ship would meet air or ground, and the corner says when.

It reckons with the thrust and mass you have now, a steady torch, and gas and fuel to the end. It is a sketch, not a promise, and nothing in flight steers to it.

### Flying it

**RUN** first stops the ship's spin, then starts step 1. The button lights. To stop the plan at once, press the lit RUN button: thrusters off, and the torch back to standby if the plan lit it. While it runs, the step in hand is amber and counts down, and the other keys do nothing.

The plan also stops if you touch the flight controls, move the torch lever, start another autopilot or dock, or if the module is taken out or damaged. It will not start while the ship is docked to a station, another autopilot is on, or the torch is lit.

The rest is up to you:

- Out of gas, a burn or a turn comes to nothing and the plan goes on to the next step. Only a spin it cannot stop at the start ends the plan.
- The no-wake zone and the reactor's safeties can shut the torch down. The step still runs out its time.
- Torch thrust takes a moment to build and to die away, as it does by hand.
- The console can be closed, or turned to another panel. A saved game carries on where the plan had got to.

### Super fast-forward

A plan runs through a skip: turns, burns and torch included, using gas and fuel as it goes. It is worked out roughly, as the game's own skip is: steady thrust in stretches of up to a minute. After an hour near a planet expect to be within a few hundred metres of where sitting through it would have put you. A torch burn in a skip heats the ship less than one you sit through.

The skip screen looks ahead along the plan, and refuses the skip if it ends in a planet or its air. It does not look for ships or stations.

## Cruise module

The Van Hummel Navigation Cruise Module holds your ship where she is in the air: same altitude, same airspeed. It tunes your thrust, and turns the nose to where level flight takes the least of it.

**Press ENGAGE** and the button lights up: it holds the altitude and airspeed you have at that moment. If the button stays dark, the ship's log and yours say why. Engaged in a dive or a climb, it levels off and comes back to that altitude. If you are hardly moving, it hovers. Then tune:

| | - and + | -- and ++ |
|---|---|---|
| Altitude | 0.1 km | to the next whole km |
| Airspeed | 1 m/s | to the next 10 m/s |

Hold a key down and it repeats; after two seconds the - and + go in the larger steps. It climbs and descends at up to 50 m/s.

**It is gentle.** Changes come on smoothly, so nobody is thrown off their feet, and the crew feel no more than about a quarter of a g beyond level flight. Levelling off from a dive you engaged in is firmer: up to 1 g more than level flight, about 1.9 g at Venus. That hurts nobody, but anyone walking about with a heavy load, or in a suit, will be slow on their feet until it is over. It still takes room: a 300 m/s fall costs about 5 km. Close to the ground it pulls harder if it must. If you engage while the air is already braking you hard, it cannot spare you that.

- **SET and NOW:** what it is holding, and what you are doing. Off, SET is dashes. Both go by the same planet as Target Data. AIRSPEED is the part along the horizon, both what is set and what is so, since that is what it holds. Air Data and Target Data show your whole speed: the same in level flight, more while you climb or descend.
- **The two bars** show the thrust it is using, forward or back and to the side, out from the middle. At the end of the bar is full thrust. A light ship on big rotors shows only a sliver.
- **It trims the nose for you.** At speed it slowly turns the ship to face the way she is going, at the angle where staying up takes the least thrust, and you see the bars get shorter. Engaged side on or tail first, she comes round in about 15 to 45 seconds. At a hover, or too slow for the air to matter, it leaves her angle alone.
- **What the best angle is depends on Ad Aspera's `RealLift`.** With it off, that is about level. With it on, the hull and wings lift only while the nose is above the way you are going. In thick air a small ship with big wings settles with her nose about 10 degrees up at 60 m/s, but only 1 at 200. A heavy ship on small wings wants far more. A ship too heavy for her rotors may stay up this way where she would have sunk.
- **When it waits:** if turning would lose height, throw somebody, or slow her harder than her thrust can answer, it holds her as she lies and turns once it can. A small ship going tail first at 200 m/s in thick air may stay tail first.
- **Turning on gas costs gas.** On rotors it is free. It never spends more than a tenth of the gas aboard just to face forward.
- **Rotors or gas** as the engine mode on your console says. On gas it burns your tanks to stay up. Rotors need their electricity.
- **Your throttle** stays where you set it, and does not limit Cruise.
- **Not enough thrust?** It gives the altitude all it can, and the airspeed what is left. It says nothing about it: NOW does not reach SET. It does not let go either, and keeps trying. In air too thin for your rotors you sink until they bite, and if you get lighter or stronger it takes you back up by itself.
- **With another ship docked** it holds and trims the pair as one. They turn about the middle of the two, so your own altitude can be some tens of metres out until they are round.

**It lets go** if you press the lit button again, touch a thrust or turn key, start another autopilot or a flight plan, or dock or moor. Also if the console loses power, the module is taken out or damaged, or another planet or moon becomes the nearest. The button goes dark, and the reason goes in the ship's log and yours. If it was not your own doing, the console sounds its alarm too.

**Super fast-forward is refused** while it is on: the game would take you through hours in one step, and nothing would hold you up. Up to 16x is fine. A saved game carries on holding.

**Where to mount it:** a stock ship built for air has an empty space at the console's lower left. Cruise takes half of it, and Air Data fits in the other half, so you give up nothing. On a ship with a torch that space is the Torch Drive module's, and on most small ships the Sensors module's. There, take out what you need least in air: Course Plot on a torch ship, Sensors on a small one. Either makes room for both. Like any module, it can go wherever it fits. Kiosks that stock the Course Plot module may have one.

How it works, and which choices are ours: [docs/CRUISE.md](docs/CRUISE.md).

**Sold** at the supply kiosks that stock the Course Plot module, on every other restock. Not at Polaris's counter in San Diego, which does not buy it either.

## What your jets burn

What you burn in your jets now matters.

## Oxygen Extractor and Gas Extractor

Two machines that take a gas mixture apart. Test build: untested in play. Names, figures and prices are proposals.

- **Kang Oxygen Extractor.** One tile wide and four long: a nozzle, two tiles of case, and a ring for a bottle. It takes oxygen, and nothing else, from the vessel at its nozzle, or from the room if none stands there. From ordinary cabin air that is 1 g a second; from richer gas more, up to 4. 1,000 W, 45 kg, $5,200.
- **Gas Extractor.** Its case is two tiles by four. It draws 8 mol a second from the vessel, coupler or hose on its top ring, never from the room. Two gases of your choice come out pure by the two rings on its right side, and everything else by the waste ring at the bottom. 4.5 kW, 320 kg, $65,000.
- **Choosing the products.** Product A and product B each have a menu item that names the gas now and the next: nitrogen, oxygen, carbon dioxide, methane, ammonia, off. A new one gives A oxygen and B nitrogen. The same gas on both goes to A. The choice stays when you take the machine out.
- **Where gas goes.** Into the vessel on the outlet's tile, or the one a coupler or hose there leads to; overboard by a vent target; with nothing there, into the room.
- **Neither knows when a vessel is full.** It goes on until the vessel bursts, unless you fit a pressure valve to the machine. On the gas extractor one valve guards all three outlets: when one is at the setting the whole machine stops and says which.
- **Lamp.** Green while gas moves, amber when the valve has stopped it.
- **Control panel.** The stock scrubber's: off, auto, on, and a sensor input. With no sensor picked, auto runs.
- **Time.** They run in fast time. In a time skip they move nothing, like the stock pumps and scrubbers.
- **Bottles** can stand on every ring's tile before you fit the machine or after.
- **Sold** where the stock scrubbers are, mostly the furnishings kiosks: the oxygen extractor on about one restock in four, one or two at a time, the gas extractor on one in eight. Kang's trader at the San Diego Mall has only the oxygen extractor. Damaged ones at K-Leg's Scrap Kiosk.

## Great Gong Reactor

The Brave New World 'Great Gong 大锣' Reactor: a fusion torch for heavy ships that lights each target with a slug thrown down a rail, in place of lasers. It has a common heritage, shared engineering and a fair amount of part compatibility with BNW's railgun. Test build: untested in play. Its performance, its weight as a whole and its safety are the author's; prices and the weight of each part are placeholders for tuning.

- **The parts.** The **Gong Chamber** is five tiles by three and stands over a one-tile opening in the hull, which it seals. The **Gong Breech** is three by three. Between them run **five to ten sections**, three by one each, in one straight line with every part touching the next. One of them, in the middle, is a **Gong Crossing**, a grating that crew walk over; the others are **Gong Rail Sections**, which block the way. With an even number of sections the crossing may be in either middle place. Seven sections are standard: the whole reactor is then 29 tiles long.
- **Stock parts it takes.** On the chamber's seven sockets: up to five cryo pumps, a pellet feeder and an MHD generator. On either side of the breech: a fuel regulator. Field coils and vacuum pumps are built in, and there are no lasers and no separate capacitors.
- **What it gives.**

| Sections | Thrust | Exhaust | Lightest ship at 3 g |
|---|---|---|---|
| 5 | 3.02 MN | 16,300 km/s | 102.6 t |
| 6 | 3.09 MN | 16,700 km/s | 105.0 t |
| 7 (standard) | 3.15 MN | 17,000 km/s | 107.1 t |
| 8 | 3.20 MN | 17,300 km/s | 108.8 t |
| 9 | 3.24 MN | 17,500 km/s | 110.3 t |
| 10 | 3.28 MN | 17,700 km/s | 111.5 t |

  It burns 400 kg of helium-3 an hour at any length, and makes 3.7 cryo pumps' worth of heat.
- **On or on standby.** The nav console's throttle has two positions on such a ship. If full thrust would pass the limit, or the pumps cannot carry the heat with the safety on, it stays on standby; it never burns at part thrust.
- **Torch safety: 3 g**, for this reactor only. Every other torch is still held to 2 g.
- **Courses.** It flies a course at full thrust or not at all. If the ship would go over the limit at any point of the burn, as its tanks empty, the course is refused, and the console gives the lightest ship that may fly it.
- **Starting it**, on its own panel, from left to right: power bus, purge, cryo, coils, fuel regulator, charge, test shot, target feeder, MHD, ignition. Pumping out and charging take about a minute and 0.68 kWh. A test shot or an ignition that is not ready is refused, and its lamp blinks red. After the test shot the rail charges again before it will light. The lever for ignition is under a cap: one click lifts it, the next throws the lever. Shutting the cap puts the reactor out.
- **The panel shows** the rail as it is built, from S1 at the breech: each section lights as it charges, then green once a shot has gone through it, or yellow if it is below 90% condition, and red where the rail is broken. READY, THRUST, TOO LIGHT, RAIL and CROSSING lamps; both batteries, the load, the vacuum in the rail and the chamber; helium-3, deuterium, hours of thrust and the ship's mass; and the g the ship pulls. Shots are played back 100,000 times slower than life.
- **The engineering panel** is to the right of it, on the same screen setting as the torch's. Four pages on a green tube: the slug down the rail (dashed line: the same rail as new), each section's condition, performance against ship's mass, and cooling. It shows the ship as it is, or a trial you set with the keys: mass, sections, wear, pumps.
- **Wear.** Thrust wears every section, at ten times a stock laser array's rate. Worn parts look worn, scuffed and scorched but whole; only a broken one is torn open. The whole rail performs as its worst section does. A section broken, taken out or out of line puts a lit reactor out at once. So does switching off the cryo pumps, coils, regulator or feeder.
- **A broken chamber** behaves as a broken stock core does, its explosion included.
- **Weight and price**, with seven sections: 559 kg and $162,500 for our parts (chamber 269 kg, $70,000; breech 80 kg, $36,000; section 30 kg, $8,000; crossing 30 kg, $8,500), and 800 kg with five cryo pumps, a feeder, a regulator and a generator on it.
- **Sold** loose, only at the CCRE faction kiosk that sells BNW's railgun, in the CCRE Government Offices at Ceres (it takes dollars or CCRE scrip). About one restock in four has a complete seven-section reactor: breech, six rail sections, crossing and chamber, each its own thing to buy. Spares come besides: rail sections on half its restocks, up to four at a time, each other part on about one in four. Nothing of it is sold at K-Leg. No ship is made with one.
- **It needs this mod's own drive.** With `FixedRates` off, or the new torch switched off for a save, it will not light.
- **Before you remove the mod**, shut it down and sell it: a save opened without the mod will not have its parts.

## Valadares Ring Reactor

A fusion torch from Valadares of the Labyrinth on Mars. A ring of very cold coils holds one steady burn, where the others fire shot after shot. Test build: untested in play. Its performance, its weight as a whole, its look, its panels and how it starts are the author's; so are liquid deuterium and its tank, the prices and the weight of each part. How it works inside: `docs/RING.md`.

- **The parts.** The **ring in its cradle** is eleven tiles by nine, with six feet beyond that for what stands round it. The five by four tiles in its middle are the ship's own floor. A grating along its forward side is walked over, and one tile of that stands over a one-tile opening in the hull, which it seals. It is carried as four **ring sections**. Two **circulation pumps** (two by two) stand in its aft corners, two **field banks** (two by five) at its sides and a **metering block** (four by two) forward of it. Each goes only at its own places, facing as the ring faces. Four of the game's cryo pumps on its plugs are its refrigerators. The generator is built in.
- **What it gives.**

| Lever | Thrust | Exhaust | Helium-3 | Lightest ship at 2 g |
|---|---|---|---|---|
| HOLD | none | | 3 kg/h | |
| 0.4, the lowest | 1.07 MN | 18,000 km/s | 128 kg/h | 54.5 t |
| 1, the economical mark | 2.67 MN | 18,000 km/s | 320 kg/h | 136.2 t |
| 2, the end | 3.64 MN | 13,200 km/s | 595 kg/h | 185.7 t |

  With each kilogram of helium-3 it burns two thirds of a kilogram of liquid deuterium.
- **The lever stops anywhere** from 0.4 to 2, at the ring's own panel and at the nav console. Below half its lowest setting it falls back to HOLD.
- **Torch safety: 2 g**, as for a laser plant. The ring eases back along its lever to keep under it. A ship so light that even 0.4 is too much gets no thrust, and a course too much for it is refused with the lightest ship that may fly it.
- **Starting it**, on its own panel: vacuum, salt pumps, refrigerators, then the field, then light it. Cooling the coils takes about a quarter of an hour once the vacuum is good. The field asks 250 kW of the ship's supply at NORMAL, the refrigerators included, for as long as it takes to settle: 45 to 70 minutes on AUTO, less by hand. Have about 300 kWh in the batteries, or something to charge them. Lit, its own generator puts 250 kW back.
- **Heat.** The refrigerators put the coils' heat into 500 kg of salt in the cradle, and the salt warms the air of the room by 21.7 kW for each 400 degrees it is hotter than the room. There is no pipe from it to your radiators: wall coolers take the heat out of the room. With no air in the room it warms the walls and deck.
- **The overheat alarm** goes when the room passes 50 C, the salt 430 C, or the coils start to warm. It is in the alarm list as "Reactor overheat", is heard everywhere on the ship and puts time back to normal once. It clears itself. Nothing eases the thrust for you. No time can be skipped while it is on, and a skip that would run into it stops there.
- **Losing the field.** At 32 K, or when the ship's supply fails with the field up and the ring not lit, the field is lost at once. The coils, the banks and the metering block are damaged, by more the harder it was being pushed. Shutting it down in order damages nothing.
- **What breaks it.** A salt pump or a refrigerator lost warms the coils sooner or later. Without a metering block it goes out and the field holds. Without both banks it will not start. A broken ring is out, with no field.
- **The manual** is in a small pocket on the cradle that takes only things to read. A new ring comes with one, packed in one of its sections. Taking the ring apart puts what is in the pocket into the first section.
- **Weight and price.** Ring and cradle 1,370 kg and $168,000 ($42,000 a section), pump 60 kg and $9,000, bank 120 kg and $18,000, metering block 120 kg and $14,000. With four cryo pumps 1,962 kg, and 500 kg of salt on top.
- **Liquid deuterium.** The Deuterium Tank stands in the deck as the game's 7 by 7 heavy water tank does, and holds 6,500 kg. It costs $9,600 empty and weighs 1,500 kg. It is a vacuum flask: it needs no power and no pipe, and what boils keeps the rest cold. That is 65 kg a day from each tank, one part in a hundred of a full one. A lit ring burns this vapour first, so nothing is lost at any thrust setting; at HOLD it uses 2 kg an hour of the 2.7 that one tank boils. What is left over goes overboard. A broken tank loses all it held. Refuel kiosks that sell heavy water sell deuterium too, at `PriceDeuterium` ($5.50 a kilogram at K-Leg) and heavy water's regional factors, to a ship with such a tank fitted. They do not buy it back, and there is no other source.
- **Sold** loose, only at Valadares's own two counters, for dollars. The one at the Labyrinth on Mars always has the whole plant: the ring, two pumps, two banks and the metering block, each its own thing to buy. It also has one or two spare pumps and banks, a spare metering block and a deuterium tank. The one at Porto Nuevo has the whole plant on about one restock in four and always a tank. Its spares come as in other shops: pumps and banks on half its restocks, one or two at a time, metering blocks on about one in four. A whole new plant costs $354,000 to $384,000 at the Labyrinth and $384,000 to $443,000 at Porto Nuevo, a tank $14,400 to $15,600 and $15,600 to $18,000. The four cryo pumps are the game's own, sold elsewhere. No other shop sells any of it, and no ship is made with one. In a save already under way each counter is there the first time you come to its station.
- **It needs this mod's own drive.** With `FixedRates` off, or the new torch switched off for a save, it will not light.
- **Before you remove the mod**, shut it down and sell it: a save opened without the mod will not have its parts.

## Two-Panel Nav Console

A nav console with two full panels at one station, one in view at a time. Untested in play.

- **Change panel** with the arrows at the left and right edges of the screen, the ones that lead to Comms, or their keys. From left to right the order is panel 2, panel 1, Comms, and each arrow says where it goes. The console always opens on panel 1. Only the view changes: a burn, a plotted course, station-keeping or held thrust carries on. While the edit tray is open you can go to Comms but not to another panel.
- **Modules on a panel out of view still work for the ship.** Taking the controls by hand ends a plotted course, thrusting lets go of the moorings, the weapons module aims, fires and answers its keys, and you are told why the torch was cut. A module loose in the rack does nothing.
- **Name each panel.** The plate at the top left of the frame shows which panel you are on. Open the edit tray, click the plate and type up to 16 characters. Leave it blank to go back to "Panel 1". The names show on the arrows too, and are saved with the console.
- **Mount modules the usual way**: put them in the console's inventory, click a corner screw, and drag them from the tray. The console comes without any, and new ones wait in the tray.
- **Each module is in one place**: panel 1, panel 2 or loose. The tray shows loose ones only. To move one across, take it off its panel, close the tray, go to the other panel, open the tray and mount it. To have a module on both panels you need two of it. A panel takes one of each kind.
- **32 slots** for modules, where a stock console has 20.
- **It draws 2.5 kW**, a quarter more than a stock console's 2.0.
- **Footprint, damage and repairs** are the stock console's. It weighs 650 kg, and its base price is 38,000. San Diego's Polaris trader has one or two at a time, K-Leg's fixer one now and then, and damaged ones turn up at the Flotilla's broker and K-Leg's scrap kiosk. It has its own pictures: one seat under two display frames, lit while it is on.
- **On ordinary ships.** Newly made ships can have one in place of a stock console: 15% of those with a reactor or weapons, 5% of others with a bed or toilet, no pods or racers. Its panels come laid out and named, Flight and then Approach or Weapons, with the ship's usual modules and some extra. Ships already in your save, your own and stations do not change.
- **Setting**: `TwoPanelConsole` in the `Console` section. Off, it is neither sold nor put on new ships, and any you have keep working.
- **Before you remove the mod**, take the modules out and sell the console. A save opened without the mod will not have the console, and may lose what was in it.

## Tandem Nav Console

The same, for two people, with four panels. Untested in play.

- **Pick a seat.** The console's menu has "Use Right Seat" and "Use Left Seat". A seat someone else is in says "(Seat Taken)", and the other can still be used. Someone using the console can choose the other seat to move across.
- **Two people can use it at once**, for example a pilot and a gunner, and both their skills count. It has one screen, which stays open as you change between them.
- **The watch is kept in the left seat**, by the crew member on Able Spacer's watch. You can take the controls from the right without moving them. Anyone using the left seat when the watchkeeper sits down moves over to the right and carries on. With both seats taken, nobody is given the watch there until one is free.
- **Four panels**, along the same arrows: panel 4, 3, 2, 1, Comms. Names and modules work as on the two-panel console.
- **64 slots** for modules. It comes without any.
- **5x3 tiles**, with the power coming in behind the middle. Leave both seats a way in from the front. It weighs 1,150 kg and draws 4 kW, twice a stock console's.
- **Sold** by San Diego's Polaris trader, one at a time, for a base price of 72,000. No shop sells a damaged one. **Setting**: `TandemConsole` in the `Console` section. Off, it is not sold, and any you have keep working.
- **Before you remove the mod**, do as for the two-panel console.

## Zhuangzi Wide Nav Console

A nav console with one panel that holds more. Not from Polaris, but it takes Polaris's modules. Untested in play.

- **Modules are drawn at 80% of their usual size**, so more fit in view at once. A stock console's usual arrangement takes up under two thirds of the panel, and all twenty of the game's modules can be on it together. They work as they always do.
- **Mount modules the usual way**: put them in the console's inventory, click a corner screw, and drag them from the tray. The console comes without any, and new ones wait in the tray.
- **28 slots** for modules, where a stock console has 20.
- **It takes a stock console's place**: the same 3x3 tiles, one seat, the same damage and repairs. A worn one looks rubbed and grimy but whole; only a broken one is torn open. It weighs 560 kg and draws 2.75 kW, against a stock console's 2.0.
- **Sold** at the supply kiosks that sell the Course Plot module, about one restock in four, for a base price of 26,000. Polaris's trader does not sell it, and does not buy it. No shop sells a damaged one.
- **Settings**, in the `Console` section. `WideModuleSize`: the size modules are drawn at, 80, 90 or 100 percent, if 80 is hard to read on your screen. When you next open the console its modules are arranged again to suit, each where it was beside the others. Drawn larger, fewer fit, and any with no room go to the tray. `WideConsole`: off, it is not sold, and any you have keep working.
- **Before you remove the mod**, take the modules out and sell the console, as for the two-panel one.

Stock consoles are unchanged.

## Refitted ships and K-Leg's Scrap Kiosk

Stock ships as particular operators run them, fitted with the new tanks, fittings, coolers, radiators and peroxide generator. Each keeps its stock hull and drive, has its own name in the stock refit pattern (such as *LB-77a Prospector Refit*) and its own description, and turns up the game's own ways: for sale at the ship brokers, flown by pilots, and as wrecks. Like the equipment, they are part of the mod in every save, with no setting.

| Refit | Stock ship | What is fitted | Why the operator pays |
|---|---|---|---|
| LB-77a Shift Refit | Ryokka LB-77a labour barge | An L-pump in place of the airlock pump; an O2 canister with a suit-bottle refiller against the bridge wall, by the transponder | The lock cycles all shift: its air comes back four times as fast, and crews go back out on full suit bottles. |
| LB-77a Prospector Refit | Ryokka LB-77a labour barge | A 2x2 N2 tank on the left jet intake; a cross coupler on the right one with two 1x2 N2 canisters and a free port | Nearly five times the stock jet gas for survey runs between rocks. |
| Myna Long-haul Refit | Testudo Myna Mk. I courier | 1x2 O2 and N2 canisters in place of the stock ones on the two cabin pumps; the airlock pump taken out | More than twice the breathing gas between stations. It docks at pressurised stations and can spare the lock's air. |
| Myna Salvage Refit | Testudo Myna Mk. I courier | An L-pump in place of the airlock pump; the cabin's oxygen pump and canister moved to the right of the lock, with a refiller on the canister | Fast lock cycles and full suit bottles for every dive. |
| Halberd Long-haul Refit | Testudo Halberd | A priority coupler with two 1x2 canisters on each cabin pump, O2 and N2, one of them set into the corner of the hull | Four times the stock breathing gas, used a canister at a time so an empty one shows when to restock. |
| Halberd Salvage Refit | Testudo Halberd | A second bulkhead and door that make a vestibule behind the airlock; an L-pump for the lock, the old airlock pump for the vestibule; smart crates out into the main hallway | First pick of a wreck: in, take the best quickly, out, with the crates close to the lock. |
| CR-53b Long-haul Refit | Ryokka CR-53b freighter | 1x2 O2 and N2 canisters in place of the stock ones on the engine room's cabin pumps | More than twice the breathing gas for long interregional legs. |
| CR-53b Salvage Refit | Ryokka CR-53b freighter | An L-pump in place of the airlock pump; a stock O2 canister with a refiller where that pump's canister was | Fast lock cycles and full suit bottles for every dive. |
| LB-77a Foreman Refit | Ryokka LB-77a labour barge | A standard wall cooler for the bridge, on a three-wide 450 K radiator, with its thermostat | A foreman runs the shift from the helm all day, and the stock bridge has no cooler. |
| Myna Sunward Refit | Testudo Myna Mk. I courier | A standard wall cooler on a five-wide 550 K radiator in place of the stock cooler; the cabin heater moved to make room | On the Mercury run the stock cooler's radiator soaks up more sun than it can glow away. This one still cools at 0.31 AU. |
| Halberd Full-crew Refit | Testudo Halberd | A large wall cooler for the aft engine room, on a seven-wide 450 K radiator, with its thermostat | The room with the CO2 scrubber has no cooler, and the scrubber heats it as long as it runs. |
| TU-76a Breaker Refit | Ryokka TU-76a salvage tug | A peroxide generator through the port wall, with a full tank, in place of one of the four batteries and its switch | A shipbreaker camps on a wreck for days with nowhere to charge. A full tank makes 109 kWh; the other three batteries hold 202 kWh and stay on the same conduit. |

Mass of each, in kg, without and with its reactor fuel (the LB-77a and TU-76a carry none; the Breaker Refit's wet mass has its full peroxide tank), by `tools/variation-gallery.py`:

| Ship | Dry | Wet |
|---|---|---|
| LB-77a, stock | 6,406 | 6,406 |
| LB-77a Shift Refit | 6,701 | 6,701 |
| LB-77a Prospector Refit | 7,618 | 7,618 |
| LB-77a Foreman Refit | 6,508 | 6,508 |
| Myna, stock | 12,697 | 18,511 |
| Myna Long-haul Refit | 13,018 | 18,832 |
| Myna Salvage Refit | 12,460 | 18,274 |
| Myna Sunward Refit | 12,707 | 18,521 |
| Halberd, stock | 24,822 | 70,028 |
| Halberd Long-haul Refit | 26,366 | 71,572 |
| Halberd Salvage Refit | 24,796 | 70,002 |
| Halberd Full-crew Refit | 25,030 | 70,236 |
| CR-53b, stock | 39,173 | 56,615 |
| CR-53b Long-haul Refit | 39,735 | 57,177 |
| CR-53b Salvage Refit | 39,187 | 56,629 |
| TU-76a, stock | 6,548 | 6,548 |
| TU-76a Breaker Refit | 6,736 | 7,830 |

- **Where they turn up.** Each takes a share of its stock ship's own chance in a few of the lists that already name that ship, so the stock ship turns up a little less often and nothing else changes: K-Leg's ship broker list (which most stations' brokers draw on), the scavenger or civilian pilots' lists, and one wreck list each, at K-Leg's wreck band or a region's (Luna, Panmen, Phobos). The game breaks a wreck in its own way, so a wrecked refit has its new parts worn, damaged or missing like any other. None goes on the old-ship list K-Leg's tow tug draws on, and the starting ships and special offers are left alone. The shares are placeholders.
- **Pictures at the ship brokers.** Each refit is shown as a stock ship is: lit pictures of the whole ship and of its rooms. The rooms a refit leaves alone are the stock ship's own pictures, from your game folder. To use your own, put them in a mod's `images/ships/<name of the refit>/` folder; the mod then shows none of its own for that ship.
- **Built from your own game.** Each refit is made when the game loads, from the stock ship in your game's data and a short recipe in the mod (the parts taken out, moved and put in, with their places and settings). If the stock ship is missing or has changed shape (after a game update, or another mod), that refit is left out whole and the log says why; the stock ship is never changed.
- **K-Leg's Scrap Kiosk** now also stocks the new tanks, fittings, valves, hoses and L-pumps, mostly damaged, for crews to mend, with a few working couplers, splitters, valves and hoses. The rest of the working ones are at K-Leg's Supply Kiosk, as at other stations'. Every shop and its chances: [docs/AVAILABILITY.md](docs/AVAILABILITY.md).
- Saves: a save made before this version has none of the new ships in it and loads as before. Removing the mod from a save that holds one of them loses that ship's new parts, as with the tanks.
- The fit map of each stock ship, and where it turns up, is in [ships/REGISTER.md](ships/REGISTER.md); `tools/ship-variations.py` builds, checks and draws the refits outside the game, and `tools/refit-pictures.py make` draws their pictures for the ship brokers again after a refit changes.

- Working notes and rulings: [ROADMAP.md](ROADMAP.md)
- The model: [docs/FUSION-PLANT-R19.md](docs/FUSION-PLANT-R19.md)
- Brief for designing new equipment: [docs/EQUIPMENT-BRIEF.md](docs/EQUIPMENT-BRIEF.md)
- Building the coolers, radiators and cooling sleeve: [docs/STAGE-B.md](docs/STAGE-B.md)
- Building the peroxide generator: [docs/PEROXIDE.md](docs/PEROXIDE.md)
- Building the electrojets: [docs/ELECTROJET.md](docs/ELECTROJET.md)
- Compared with the stock game and its beta: [docs/FUSION-STOCK-VS-R19.md](docs/FUSION-STOCK-VS-R19.md)

Needs the BepInEx Mod Loader and [Ad Aspera Per Ostra](../AdAspera/) (0.15.0 or later). Without it, BepInEx leaves Torchship out and says so in its log. The weights of the new tanks and of the refitted ships are worked out beside the ones Ad Aspera gives the game's own gas vessels, and the wall coolers are run by its cooler.

## Huygens Drydock

A new level of Cassini Spaceport at Titan, with a berth of its own: a working berth to buy hull parts and reactors at and fit them on the spot. New games and old saves both have it, whichever drive the save flies on. No setting turns it off. Titan Shipyards is as the game has it.

- **Getting there.** Ask Cassini Spaceport for a dock and pick Huygens Drydock from its list, or take the lift from Cassini or Titan Shipyards. The list has it twice: "corridor", with air all the way to your airlock, and "open berth, suits". Nearly every ship the drydock takes fits at the corridor, and all of them in the open berth.
- **How large a ship.** Up to Titanmax: the class is part of the rating the game shows for every ship. A larger ship is refused over the radio, before anything is charged. To bring one all the same, turn off `BerthSizeLimits` in the `Drydocks` section of the settings; it takes effect at once, and then only the walls count. A ship already berthed is never affected, so you can build her past the class and still leave.
- **Fees.** $5,000 each time you dock, on top of Cassini's usual charges. The list and the drydock's answer both say so before you commit. As at Cassini, you cannot undock until you have paid. Coming by the lift is free.
- **The open berth.** The game builds nothing forward of a ship's airlock, and an airlock with a station at it cannot be moved. Here your ship is moored out on the deck, 12 tiles clear of the corridor, with her airlock joined to nothing. Uninstall it, build forward, and fit it at the new front. You go in and out in suits. She is held as if docked: her engines do nothing, and you leave the same way, with clearance and the bill paid.
- **Moving the primary airlock.** The Primary Exterior Airlock can be uninstalled and installed like the secondary, with the same tools: a structure cutter out, a welder in. Anywhere but the open berth, the ship must have another exterior airlock fitted first. In the open berth the last one comes out too, but you get no clearance to leave until one is fitted: "Your ship is not up to code." Taking one out leaves a hole, so seal off the room first. The hull counter sells both kinds. A loose primary cannot be destroyed, but it can be sold or left behind.
- **The delivery bay.** Hull parts bought here go into two racking units in the hall, 4,000 pieces in all. Your crew build from them on a ship in the berth, with nothing carried over first. Reactor parts, jets and tanks arrive in the marked Deliveries zone in front.
- **The open deck.** Your ship lies at the end of a 12-tile corridor, over a flat open deck with no walls and nothing between it and space. It is Titanmax: 101 tiles wide and 112 deep from the end of the corridor, room for any ship of that class and for building her bigger. With the size limit off a larger ship may hang over the edges. Crew in suits can walk all of it, by a suit lock at each side of the berth, and you can build outwards from your hull over it, to the sides and astern; to build forward, use the open berth. What you put down out there stays, but keep the berth itself clear: goods or people where a ship would lie keep her from docking.
- **Langdon-Phillips Hull Counter.** Hull in bulk: 130 plain Testudo walls, 350 plain Testudo floors and 150 conduits at every restock, enough for the largest 20x30 hull in one visit, for about $35,000. Beside them 60 walls and 195 floors of Langdon-Phillips' own, at about $830 a wall and $710 a floor. Also doors, hatches, windows, exterior airlocks, vents, alarms, lights, switches and patches.
- **Titan Shipyards Refit Counter.** Everything for two Sulaiman reactors, and jets for a heavy tug: eight Serenades, eight Cobs and four Shires, with intakes, canisters, peroxide parts, tanks, couplers, hoses, pumps, coolers and radiators. Always in stock. Tanks are sold empty. It sells only what the yard's friends make, so there is nothing by Great Gong, Obuya, Tsukuyo or Bellandi, and no gas heater, since only those last three make them. The Serenade and the Shire heat their own gas, and the Cob takes hot gas from the peroxide intake.
- **Old equipment.** The refit counter buys any ship's part, any maker's, worn or broken, for an eighth of its worth. That is a poor price. Put what you want to sell in the marked Trade-in zone and pick it in the trade window. K-Leg and Venus pay three times as much or more, so if money matters, fly it there.
- **Prices** at both counters are 1.2 to 1.3 times the list price, as at a Testudo kiosk; a furnishings kiosk asks 2 to 3 times. New goods cost a quarter more on top, as everywhere. Both restock once a day.
- **Fuel, air and power** come from a kiosk by the lift, at Cassini's prices.
- **Loose hull walls now pile in fives,** like floors: every maker's plain metal or plastic wall, everywhere in the game. Aerodynamic walls stay single. Fitted walls are as before.
- **If you take the mod out**, leave the drydock first. Its counters and bay are gone from the save with what is in them. Install any loose primary airlock first. Walls you have in piles stay in them until you take them apart.

## Crane Three Drydock

A small civilian yard on the ground at Port Yangshan on Mars, a level of the port, with a crew floor: two bedrooms, each with two bunks, lockers and a washroom of its own, a mess, a lounge, and a room with two terminals to study at. A charger in the reception fills suit batteries. You and your crew can live there while your ship is refitted. New games and old saves both have it, and no setting turns it off. It works as Huygens Drydock does, both berths, the bay, the zones and old equipment included. What differs:

- **Getting there.** Ask Port Yangshan for a dock and pick Crane Three from its list, or take the train from Tharsis Landing. The lifts do not go there, so from Heifei District take the lift to Tharsis Landing first.
- **Fees.** $3,500 each time you dock and $250 an hour for the berth and the crew quarters, the first hour on docking, on top of Port Yangshan's usual charges. The hours are counted in play and over skipped time alike, whichever berth you take. The list and the yard's answer say both before you commit. All of it is paid at the fuel kiosk there or at the port's, and you cannot undock until it is. The hourly charge stops as the ship leaves.
- **How large a ship.** Up to Ceresmax. The same setting, `BerthSizeLimits`, turns the limit off.
- **On the ground.** Your ship stands on a pad on open Martian ground. Aboard and outside there is Mars's weight, about 0.37 g, and the air is too thin to breathe, so outside takes a suit, as in space. The pad is 71 tiles wide and 104 deep, and you can walk and build beyond it.
- **Hull counter.** Enough plain Testudo plate for a 20x30 hull at every restock, plates and floors by Minsheng, doors, hatches, windows, exterior airlocks, vents, alarms, lights, and the game's two dollies.
- **Refit counter.** Jets and heat for a small ship: eight Jikos, four Nues and gas heaters, with intakes, canisters, nitrogen tanks, couplers, hoses, coolers, radiators and batteries. It takes old equipment for an eighth of its worth.
- **Signs.** Both counters and the kiosk look like the game's own supply kiosks for now.
- **Heat and air.** The rooms keep themselves between about 16 and 25 C, and the scrubber keeps the air fit for a crew. Nothing there makes oxygen: three people use up about a twentieth of it in a day, and it is fresh again when next you arrive.

## Moving your transponder

At either drydock harbour control will take the lock off your transponder. Ask for it on the page where you ask to undock. It then comes out whole every time and can be fitted anywhere aboard. Have your own back in place before you ask to leave: with none fitted you get no clearance, and with another ship's you are fined $15,000 as well. If yours is lost or broken, harbour control sells a new one with your ship's ID for $29,000.

The layouts, stock lists, prices and reasons: `docs/YARDS.md`.
