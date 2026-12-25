# Where our parts turn up

23 December 2026, Torchship 0.15.0; shops widened 25 December 2026 in 0.16.0. Test build, not yet seen in play. The author: "I can't fly to the polaris showroom for a new console. ... It should replace some percentage of kit on normal ships where it makes sense. It's a prize though due to the extra modules". And: "stock coolers should disappear in favour of e.g. our new radiators and coolers."

Marks: **[code]** read in the game's code or data, **[tested]** checked outside the game by `tools/torchship-tests.sh`, **[untested]** needs the game.

## Where things are

| File | What is in it |
|---|---|
| `Torch/AvailabilityModel.cs` | The table of shares (`Swaps`), the two panels' layouts, the extra modules, the roll; and every shop's stock of our parts (`Stock`, `TankStock`, `HoseEach`, `CoolerEach`, `RadiatorEach`, the Polaris figures) and the finds. No game types. |
| `Torch/Game/Availability.cs` | The change to a new ship, which ships are left alone, the stock cooler's lists, the consoles' shops and the finds put into the game's lists. Each family's own `Sell` or `ShopLines` puts its lines into the shops, from the model's figures. |
| `Torch/Game/Migration.cs` | The swap of stock coolers already aboard. |
| `Tests/AvailabilityRun.cs` | Every ship file through the game's own `StarSystem.SpawnShip`; the lists through the game's own `Loot`. Section E restocks every shop a player reaches 2,000 times and lists where each part is sold; section F runs each shop's own tests for showing and selling on each part. |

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
- The 15 furnishings kiosk lists that sold six stock coolers sell six coolers and six radiators, each of any size: coolers small 25%, standard 50%, large 25%; radiators 5-wide 450 K 40%, 3- and 7-wide 450 K 15% each, 550 K 3-wide 10%, 5-wide 12%, 7-wide 8%. So a cooler and a radiator can always be bought, and every size is there most restocks. Damaged parts at scrap kiosks give a damaged cooler and radiator, of any size by the same figures. A standard cooler and a five-wide radiator cost and weigh what one stock cooler does. [tested]
- **Still possible:** a stock cooler left behind as above, uninstalled or mended, comes out as a stock loose one until the next load. The ship editor still offers it. No job, plot, blueprint or trade gives a new one. [code]

## Shops and finds

Every figure is a placeholder for the author, all in `Torch/AvailabilityModel.cs`. Each line of a shop's list is one roll at a restock, and at most one of its parts comes; the chances below are the share of restocks with at least one of the part, from 2,000 restocks of each shop by the game's own `Loot` code [tested]. Every kiosk here restocks once a day (the game's `RestockSupplyKiosk` ticker, 24 hours); K-Leg's fixer every 1.5 hours (`RestockNPCTrader`) [code].

Which shops a player reaches: a kiosk that stands in a station's ship file, or a trader a person spec gives [code]. That is 16 supply kiosk lists (with K-Leg's prospector, which shares the supply kiosk's stock), 8 furnishings kiosk lists, 12 scrap kiosk lists besides K-Leg's (their damaged parts come from the game's `ItmRandomDamagedParts`), K-Leg's Scrap Kiosk (the game's `ItmOKLGSupplyKioskInv`, "OKLG Scrap Kiosk"), K-Leg's fixer, the Flotilla's broker, San Diego's Polaris and Kang traders. Every part passes each of its shops' own tests for being put down, listed and offered for sale (`TIsLootSpawnOK`, `TIsBarter`, and every sell test the trader may pick) [tested].

### Why no hose was seen

Not a fault in the lists. In the author's own log, Torchship 0.13.1 made all 72 hose forms and put them on its traders' lists ("72 of them hoses ... sold by 51 traders") [read in the game's log]. By the game's own loot code, before this change [tested]:

- Hoses were sold only by the 16 supply kiosk lists: each of the 18 hoses about 5% of restocks, some hose or other at about 66%, as often as a coupler (65%).
- K-Leg's Scrap Kiosk sold working cross couplers (27%), splitters and valves, but no hose at all, and none damaged.
- The furnishings kiosks sold only the standard cooler and the five-wide 450 K radiator. Every other cooler and radiator was only at the supply kiosks, or damaged at K-Leg's Scrap Kiosk.

So a player who buys at K-Leg's Scrap Kiosk and the furnishings kiosks, and not at a supply kiosk, sees couplers, the standard cooler and the five-wide 450 K radiator, and nothing else of the kind: what the author saw. Which kiosks the author visited is not known [untested].

### Every part, before and after

"supply x16 33-37%" means each of the 16 supply kiosk lists, from 33% to 37% of restocks. Hoses: each colour of the length has the figure given.

| Part | Before (0.15.0) | After (0.16.0) |
|---|---|---|
| 1x2 tank, N2 / O2 | supply x16 34-37% | the same |
| 1x2 tank, CO2 / any gas | nowhere | supply x16 4-6% |
| 1x3 tank, N2 / O2 | supply x16 33-37% | the same |
| 1x3 tank, CO2 / any gas | nowhere | supply x16 4-6% |
| 2x2 tank, N2 / O2 | supply x16, furnishings x8: 23-27% | the same |
| 2x2 tank, CO2 / any gas | nowhere | supply x16, furnishings x8: 3-5% |
| 3x5 tank, N2 | supply x16, furnishings x8: 38-43% | 28-32% at the same |
| 3x5 tank, O2 | nowhere | supply x16, furnishings x8: 9-12% |
| 3x5 tank, CO2 / any gas | nowhere | supply x16, furnishings x8: 1-4% |
| Damaged tanks | K-Leg scrap: 1x2 N2 and O2 28-30%, 2x2 N2 16%, 1x3 any gas 10%; the rest nowhere | the same, and every other size and designation 1-6% |
| Cross coupler | supply x16 39-41%; K-Leg scrap 27% | the same |
| Straight coupler | supply x16 23-26% | the same |
| Priority couplers, cross / straight | supply x16 14-16% / 10-11% | the same |
| Switching connector, splitter | supply x16 19-23%; splitter also K-Leg scrap 14% | the same |
| Pressure valve | supply x16 38-43%; K-Leg scrap 14% | the same |
| Vent target, refiller | supply x16 14-22% | the same |
| Damaged fittings and valve | K-Leg scrap 10-34%; damaged straight priority coupler nowhere | the same; straight priority coupler 8% |
| L-pump, right / left | supply x15, Kang trader: 8-11% | the same |
| Damaged L-pumps | K-Leg scrap 6-8% | the same |
| Short hose, each colour | supply x16 4-7% | supply x16 7-9%; K-Leg scrap 5-7% |
| Medium hose, each colour | supply x16 4-6% | supply x16 5-8%; K-Leg scrap 4-6% |
| Long hose, each colour | supply x16 4-7% | supply x16 4-6%; K-Leg scrap 3-4% |
| Some hose, any length or colour | supply x16 about 66% | supply x16 and K-Leg scrap: 77-83% |
| Damaged hoses, each | nowhere | K-Leg scrap 1-2% |
| Small wall cooler | supply x16 23-27% | the same; furnishings x8 81-85% |
| Standard wall cooler | supply x16 29-32%; furnishings x8 100% | supply the same; furnishings x8 98-99% |
| Large wall cooler | supply x16 14-17% | the same; furnishings x8 81-83% |
| Radiator, 3 wide 450 K | supply x16 18-22% | the same; furnishings x8 61-64% |
| Radiator, 5 wide 450 K | supply x16 28-32%; furnishings x8 100% | supply the same; furnishings x8 95-96% |
| Radiator, 7 wide 450 K | supply x16 14-16% | the same; furnishings x8 61-64% |
| Radiator, 3 wide 550 K | supply x16 9-11% | the same; furnishings x8 45-49% |
| Radiator, 5 wide 550 K | supply x16 10-14% | the same; furnishings x8 52-56% |
| Radiator, 7 wide 550 K | supply x16 7-9% | the same; furnishings x8 38-40% |
| Damaged standard cooler, five-wide 450 K radiator | K-Leg scrap 16-22%; scrap x12 21-26% | K-Leg scrap 10-17%; scrap x12 9-14% |
| Other damaged coolers and radiators | K-Leg scrap 2-11% | K-Leg scrap 4-14%; scrap x12 2-8% |
| Radiator pump, evaporator | supply x16 28-32%, 14-16% | the same |
| Damaged radiator pump, evaporator | K-Leg scrap 12%, 6% | the same |
| Ammonia canister | supply x16 33-37% | the same |
| Cooling sleeve | supply x16 23-27% | the same |
| Damaged cooling sleeve | K-Leg scrap 9% | the same |
| Peroxide generator, condenser | supply x16 14-17% | the same |
| Peroxide tank | supply x16 33-36% | the same |
| Peroxide jet (two at a time) | supply x16 24-26% | the same |
| Peroxide intake | supply x16 18-21% | the same |
| Damaged peroxide parts | K-Leg scrap 5-12% | the same |
| Two-panel console | Polaris always, one or two; K-Leg fixer 10% | the same |
| Damaged two-panel console | Flotilla broker 25%; K-Leg scrap 5% | the same |
| Tandem console | Polaris always, one | the same |
| Damaged tandem console | nowhere | Flotilla broker 5% |

"The same" means within the scatter of 2,000 restocks. With the setting `TwoPanelConsole` (or `TandemConsole`) off, that console is in no shop and on no new ship. A bought console comes empty.

Not changed: radiator pumps, evaporators and the ammonia stay at the supply kiosks only; the hoses do not go to the furnishings kiosks.

**Loose finds** (`AvailabilityModel.FindIn`): couplers, a splitter, a switching connector, a pressure valve and two hoses (`ItmTsFindSmall`); O2 and N2 canisters, a peroxide tank, a damaged peroxide generator and a narrow radiator (`ItmTsFindBig`). They come beside whatever a list gave already: 4 in 100 small and 1 in 100 big for each draw on the game's list of things lying about ships, 3 in 100 small for each draw on a locked crate's. That makes 3.6 in 100 for a spot in a wreck, 5.3 for a spot in engineering, 11.8 for a bulk cargo spot, 7.3 for a locked crate. A ship file with such spots has about ten. Loose stock coolers lying about now give a cooler and a radiator of any size.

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
2. Visit any furnishings kiosk. It has six wall coolers and six radiators of mixed sizes, mostly standard coolers and five-wide 450 K radiators, and no stock cooler. A supply kiosk or K-Leg's Scrap Kiosk has a hose on most visits.
3. Start a new game, or fly on until traffic and wrecks have been renewed. Search the log for `New ship`.
4. Board a ship it names. The console has one seat under two display frames, stands on the stock tiles, and works.
5. Open it. Panel 1 is "Flight" and panel 2 "Approach" or "Weapons", laid out, with nothing overlapping.
6. Move a module, close and open again. It stays where you put it.
7. Board a named wreck. Its console is worn or broken like the rest, and can be mended or taken.
8. Watch a named ship under a computer pilot leave a station and dock.
9. Save and load beside a named ship. Its console is the same.
