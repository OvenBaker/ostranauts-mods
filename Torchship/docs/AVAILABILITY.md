# Where our parts turn up

23 December 2026, Torchship 0.15.0. Test build, not yet seen in play. The author: "I can't fly to the polaris showroom for a new console. ... It should replace some percentage of kit on normal ships where it makes sense. It's a prize though due to the extra modules". And: "stock coolers should disappear in favour of e.g. our new radiators and coolers."

Marks: **[code]** read in the game's code or data, **[tested]** checked outside the game by `tools/torchship-tests.sh`, **[untested]** needs the game.

## Where things are

| File | What is in it |
|---|---|
| `Torch/AvailabilityModel.cs` | The table of shares (`Swaps`), the two panels' layouts, the extra modules, the roll. No game types. |
| `Torch/Game/Availability.cs` | The change to a new ship, which ships are left alone, the lines in shops and loot lists. |
| `Torch/Game/Migration.cs` | The swap of stock coolers already aboard. |
| `Tests/AvailabilityRun.cs` | Every ship file through the game's own `StarSystem.SpawnShip`; the lists through the game's own `Loot`. |

## The table

All figures are placeholders for the author.

| Our part | Takes the place of | Reactor | Armed, no reactor | Other with a bed or toilet | Pods, racers, the rest |
|---|---|---|---|---|---|
| Two-panel nav console | One stock nav console, the one with the most modules | 15% | 15% | 5% | none |
| Electrojet (later) | Every CL-03 aboard at once | 10% | none | none | none |

**A new part is one line** in `AvailabilityModel.Swaps`. It must cover the stock part's tiles and have a form of the same name for each of its fitted forms. The electrojet's line is written out there in the comment; put in the name its parts have. The path for "every one aboard" is tested with the peroxide jet standing in. [tested]

How many ship files can have the console: 48 with a reactor, 8 armed, 16 with a cabin, our twelve refits included. [tested]

## When it is rolled

**Once, when the game makes the ship.** Every new ship (traffic, wrecks, ships for sale) goes through `StarSystem._SpawnShip` with `bTemplate` true, on a fresh copy of its ship file. A ship read from a save goes through the same routine with `bTemplate` false. The two cannot be mistaken, so no mark is kept in the save, and ships a save already holds never change. [code, tested]

The part is changed in that copy, before anything aboard exists. The item keeps its place, turn, id, wear, settings and wiring; the game makes it, breaks it in a wreck, lets it be looted and saves it as any other. [tested as far as the ship's data goes; what the game then builds from it: untested]

**A wreck nobody has boarded** can be put away by the game and made anew later, contents and all. The roll therefore goes by the ship's registration, so it comes out the same each time. Such a wreck in an old save is a record, not a ship, so it can have our console when it is first made after the update. [code]

**Left alone:** the player's own ship and the one a career starts with; the starter ship a broker offers (it is made anew at every look, so could be rolled for at will); stations; ships under construction; ship files with a part a plot names; the tutorial and test files; consoles with no set of modules in the ship file. Also everything, in a save that keeps the game's own torch. [tested, but for the last]

## The console

| Panel | Modules |
|---|---|
| 1, "Flight" | Time and zoom, display controls, control toggle, reserves, warnings, map, RCS controls, engine mode, flight dynamics, transponder, diagnostics; course plot and torch drive. All in their stock places |
| 2, "Approach" (unarmed) | Map, time and zoom, display controls, sensors, Duhrt, mooring, target data |
| 2, "Weapons" (armed, or the ship's own set has the weapons module) | Map, time and zoom, display controls, sensors, weapons, both fire controls, target data |

- The ship's own modules are always there, as the ship file gives them. Each extra one is there three times in four (`Extra`), 4.7 on average. Course plot and torch drive are extras only with a reactor.
- An extra comes by the same kind of loot spawner as the ship's own set, so it is worn, broken and looted alike, and is missing from a wreck where the ship file leaves the set out. [code]
- The panels are laid out when the console is first opened (`AvailabilityModel.LayOut`): undamaged modules first, each on the first panel with a place for it. After that it is an ordinary two-panel console.
- On every ship file, with every extra there, each module has a place and none lies on another. [tested]

**Changed from the proposal.** Target data is at the right edge of panel 2: its stock place overlaps the Duhrt's and the weapons module's. The Weapons panel keeps a place for a mooring module the ship already has, but gives none.

## Coolers

- Fitted ones, working or broken, become a standard cooler and a five-wide radiator in the same place, each time a ship is loaded. Broken become broken.
- Loose ones, on the floor or packed away, become a loose pair. With a job waiting, in someone's hands, or with no room for the radiator, they stay stock and usable, and are tried again at the next load. Nothing is lost. [tested, with the game's own container]
- The 15 furnishings kiosks that sold six stock coolers sell six coolers and six radiators, so a pair can always be bought. Damaged parts at scrap kiosks give a damaged pair. A pair costs and weighs what one stock cooler does. [tested]
- **Still possible:** a stock cooler left behind as above, uninstalled or mended, comes out as a stock loose one until the next load. The ship editor still offers it. No job, plot, blueprint or trade gives a new one. [code]

## Shops and finds

| Where | What | Chance each restock |
|---|---|---|
| Polaris, San Diego | Two-panel console | Always, one or two, as before |
| K-Leg's fixer | Two-panel console | 10% (the stock one 20%) |
| Flotilla broker | Damaged two-panel console | 25% (the stock one 50%, in a pick with thrusters) |
| K-Leg's scrap kiosk | Damaged two-panel console | 5% |

The tandem console stays at Polaris. A bought console comes empty. With the setting `TwoPanelConsole` off, the two-panel console is in no shop and on no new ship.

**Loose finds** (`FindIn`): couplers, a splitter, a switching connector, a pressure valve and two hoses (`ItmTsFindSmall`); O2 and N2 canisters, a peroxide tank, a damaged peroxide generator and a narrow radiator (`ItmTsFindBig`). They come beside whatever a list gave already: 4 in 100 small and 1 in 100 big for each draw on the game's list of things lying about ships, 3 in 100 small for each draw on a locked crate's. That makes 3.6 in 100 for a spot in a wreck, 5.3 for a spot in engineering, 11.8 for a bulk cargo spot, 7.3 for a locked crate. A ship file with such spots has about ten.

## Left out: peroxide jets on ordinary ships

Only two ship files that the game uses have no reactor and only CL-03 jets on Kang intakes: the TankerPod N2 Mk II (6.4 t dry, 27.2 t with its nitrogen) and the Whorl 2 (21.4 t dry, 25.2 t with its gas), and both turn up only as wrecks. The Light Tug 2 (6.8 t dry, 10.6 t with its gas) has CL-01 jets as well, which would be left without nitrogen. One wreck in ten of two rare kinds would not be noticed, and it needs peroxide put aboard and its own checks. The jets stay in shops, the generator and tank also in the refit and in wrecks.

Suggestion: put the peroxide system on ships as one more refit, sold and flown, where its layout is checked like the others.

## To decide

1. The combat pods (three in use) have a weapon and no reactor or bed. The table gives them 15%, as armed; the proposal also says pods get none.
2. The Approach panel has no RCS controls, reserves or warnings. The keys still fly the ship.
3. A ship with our console costs more when sold whole: the game adds up its parts. [code]

## Play test

Use a copy of your save. The BepInEx log has one line for each new ship changed: `New ship <registration>, <file>: a two-panel nav console, ...`.

1. Load the save. No ship you own has a new console. Loose and broken stock coolers aboard are now pairs, and the crew log says so.
2. Visit any furnishings kiosk. It has standard wall coolers and five-wide radiators, and no stock cooler.
3. Start a new game, or fly on until traffic and wrecks have been renewed. Search the log for `New ship`.
4. Board a ship it names. The console has one seat under two display frames, stands on the stock tiles, and works.
5. Open it. Panel 1 is "Flight" and panel 2 "Approach" or "Weapons", laid out, with nothing overlapping.
6. Move a module, close and open again. It stays where you put it.
7. Board a named wreck. Its console is worn or broken like the rest, and can be mended or taken.
8. Watch a named ship under a computer pilot leave a station and dock.
9. Save and load beside a named ship. Its console is the same.
