# Torchship

A fusion drive for Ostranauts that runs at four fixed firing rates and reads its performance from the parts fitted. Fuel has weight. Not yet released.

Version 0.6.0, for game version 1.1.0.7 (also runs on 1.1.0.4). The new gas tanks, fittings, L-pump, hoses and refitted ships were built and checked against 1.1.0.13; on 1.1.0.4 the game's data lacks parts of the stock canister they are copied from, so they are all left out, the refitted ships with them, and the rest of the mod runs as before.

The nav console's course limiter is a lever with a scale engraved in g (marks at 1, 1.5, 2, 3, 4, 5, 6 and 8 as standard, evenly spaced; the setting `LimiterPositions` takes 2 to 10 values from 0.1 to 20 g). It moves smoothly and stays wherever it is put; between two marks the limit runs straight from one to the next, so halfway from 6 to 8 is 7 g. A course is plotted to stay within the limit it stands at, and the torch safety holds it to 2 g whatever the lever says. With the reactor off, for an RCS course, the game's own slider is shown instead. `ThrottleTopG` now only sets the continuous drive's throttle (FixedRates off) and carries limiter settings from before 0.1.6 over to the lever.

## What a pilot gives you

A ship with a qualified pilot at the nav console (someone with Spaceship Operations working the console, the game's own test) gets two things on a torch course. Without one, the console and its plots are as they always were.

- **Entry points.** Every station that sits inside a planet's air (the Venus aerostats, the Mars ground stations) gets a second target on the nav map: a small diamond straight above it, 50 km over the top of the planet's air data, turning with the planet so it stays overhead. It is named after the station, such as `VNCA ENTRY`. Plot to it and the course ends there, at rest above the station, ready to drop in under gravity instead of arriving at torch speed. Where the entry point lies within a station's no-wake zone (Mars's are 258 km above their stations) the course ends far enough above it to stay clear: 3,700 km from Mars's centre.
- **Courses that go round things.** A torch course that would pass too close to a planet, moon or the Sun is plotted round it, as one continuous flight: the ship never stops on the way. Too close means inside the body's solid radius or the top of its air, whichever is higher, plus 10%, or 0.2 AU from the Sun. The course bends by real burns across the ship's motion at the same limit as every other burn, slows before swinging round a planet if it must, and the fuel, time and peak acceleration shown are those of the longer course. A course may start or end closer than that (leaving orbit, arriving at an entry point), but only from more or less overhead: within 60 degrees of the start or end, seen from the body's centre, the course may come down to just under that point's own height, never into the air for a point above it; everywhere else the full keep-out applies, so it never skims round the planet low. Every course plotted with a pilot (on Engage and on every replot too) is checked as the game will fly it, waypoint to waypoint, with each body where it will be at that moment; in any air the game's drag on the crew is added to the thrust and must stay within the torch safety's 2 g (the course limiter's setting with safeties off). If no way round can be found, or the course fails that check, no course is plotted.

The settings are in the `Pilot` section: `EntryPoints`, `EntryHeightKm`, `AvoidBodies`, `KeepOutMargin`, `SunKeepOutAU`.

## Gas tanks, station fill and regional prices

The first of the new equipment. It is part of the mod in every save, with no setting to turn it off; the per-save choice of drive does not cover it.

- **Four tank sizes.** A 1x2 canister (1.75 m3), a 2x2 standing tank (3.9 m3), a 1x3 long tank (2.5 m3) and a 3x5 broad tank (12.4 m3), all rated to 41.4 MPa like the stock canister. Each is fitted and removed like the stock canister, comes loose, breaks and is mended the same way. Mass, price and work are the stock canister's, scaled to the volume, for now. Tanks never merge: two side by side stay two tanks.
- **Designations.** Each tank is designated for one gas: O2, N2, CO2 or any gas, and named for it. From a canister's or tank's menu a crew member can change its designation to another, and the stock canisters take the same change; the gas inside stays as it was. With Tinker & Tailor installed they need a T-Inker surface printer in hand to repaint the markings.
- **Station fill.** At a station's refuel kiosk the O2, N2 and RCS rows fill by designation. First the tanks attached to the ship (installed O2 canisters and tanks, and tanks on the air pumps' and RCS intakes' inputs), sharing what you buy in proportion to the room in each. Then, once those are full, the tanks you marked from their menu with *Mark for Station Fill*. An O2 tank gets oxygen wherever it stands; a CO2 tank is never filled.
- **Regional prices.** The kiosk's O2, N2, RCS, helium-3 and heavy water prices depend on the station's region: the game's price times a factor for that region, from 1 to 4 times by default for O2 and N2, one price everywhere for the fuels. The factors are placeholders for tuning in play, in the `RegionalPrices` settings: `PricesO2`, `PricesN2`, `PricesHe3` and `PricesHeavyWater`.
- **Sold by traders**, empty: the 1x2 and 1x3 where loose O2 and N2 canisters are sold, the 2x2 and 3x5 where the big N2 tank is.

Each tank has its own pictures in every form and designation. The ship's O2 readout does not yet count the new O2 tanks. A save made before this version loads with the tanks added; removing the mod from a save loses the tanks and the gas in them.

## Gas fittings, the pressure valve and the L-pump

Small parts that join bottles to the things that use them: air pumps, RCS intakes, the refuel kiosk's station fill. There is no piping. A fitting joins the bottles on its own neighbouring tiles to whatever has its input on the fitting's outlet tile, and fittings never join to each other. Like the tanks, they are part of the mod in every save.

- **Cross coupler and straight coupler.** Up to three bottles on one input, each with its own tap. The cross sits on the input tile with bottles on its other three sides; the straight coupler is a 3x1 bar along a wall with a bottle behind each tile, feeding the tile in front of its middle. Bottles on open taps share their gas, so pressures even out and gases mix. On a pump's delivery tile it fills the open bottles, emptiest first. Taps start shut, and taking a bottle off shuts its tap.
- **Priority coupler**, cross and straight. Three bottles that never mix: port 1 is used until it is empty, then port 2, then port 3. It cannot fill bottles.
- **Switching connector.** Two bottles and a handle, A, SHUT or B. Only the live side's bottle is used; SHUT starves whatever draws from it.
- **Splitter.** A head under one bottle that offers it on two neighbouring tiles, each with its own tap, so two things can draw from one bottle. There is no reserve: the jets can empty a bottle the cabin pump also draws on.
- **Vent-to-space target.** Stands on the floor against the hull. A pump delivering onto it sends the gas overboard; nothing can be drawn back through it. A bottle standing on it with a pressure valve lets its excess out overboard.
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
- **Ends only.** Select it at either end. Uninstalling takes up the whole hose as its coil. It is fitted, removed, broken and mended like the stock canister, and sold coiled where the fittings are. Masses, prices and shop chances are placeholders.
- **Not yet:** a fitting does not reach through a hose (a hose end on a coupler's port does not join that coupler), and taking up the floor under a hose is not stopped.

## Refitted ships and K-Leg's salvage counter

Stock ships as particular operators run them, fitted with the new tanks and fittings. Each keeps its stock hull and drive, has its own name in the stock refit pattern (such as *LB-77a Prospector Refit*) and its own description, and turns up the game's own ways: for sale at the ship brokers, flown by pilots, and as wrecks. Like the equipment, they are part of the mod in every save, with no setting.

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

- **Where they turn up.** Each takes a share of its stock ship's own chance in a few of the lists that already name that ship, so the stock ship turns up a little less often and nothing else changes: K-Leg's ship broker list (which most stations' brokers draw on), the scavenger or civilian pilots' lists, and one wreck list each, at K-Leg's wreck band or a region's (Luna, Panmen, Phobos). The game breaks a wreck in its own way, so a wrecked refit has its new parts worn, damaged or missing like any other. None goes on the old-ship list K-Leg's tow tug draws on, and the starting ships and special offers are left alone. The shares are placeholders.
- **Built from your own game.** Each refit is made when the game loads, from the stock ship in your game's data and a short recipe in the mod (the parts taken out, moved and put in, with their places and settings). If the stock ship is missing or has changed shape (after a game update, or another mod), that refit is left out whole and the log says why; the stock ship is never changed.
- **K-Leg's salvage counter** (the supply kiosk) now also stocks the new tanks, fittings, valves and L-pumps, mostly damaged, for crews to mend.
- Saves: a save made before this version has none of the new ships in it and loads as before. Removing the mod from a save that holds one of them loses that ship's new parts, as with the tanks.
- The fit map of each stock ship, and where it turns up, is in [ships/REGISTER.md](ships/REGISTER.md); `tools/ship-variations.py` builds, checks and draws the refits outside the game.

- Working notes and rulings: [ROADMAP.md](ROADMAP.md)
- The model: [docs/FUSION-PLANT-R19.md](docs/FUSION-PLANT-R19.md)
- Brief for designing new equipment: [docs/EQUIPMENT-BRIEF.md](docs/EQUIPMENT-BRIEF.md)
- Compared with the stock game and its beta: [docs/FUSION-STOCK-VS-R19.md](docs/FUSION-STOCK-VS-R19.md)

Needs the BepInEx Mod Loader and [Ad Aspera Per Ostra](../AdAspera/) (any version from 0.12.0). Without Ad Aspera, BepInEx leaves Torchship out and says so in its log. The weights of the new tanks and of the refitted ships are worked out beside the ones Ad Aspera gives the game's own gas vessels.
