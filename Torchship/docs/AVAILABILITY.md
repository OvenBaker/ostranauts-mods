# Where our parts turn up

23 December 2026, Torchship 0.15.0; shops widened 25 December 2026 in 0.16.0, and their odds set to one scale in 0.17.0 the same day. Test build, not yet seen in play. The author: "I can't fly to the polaris showroom for a new console. ... It should replace some percentage of kit on normal ships where it makes sense. It's a prize though due to the extra modules". And: "stock coolers should disappear in favour of e.g. our new radiators and coolers."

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
- A loose stock cooler in a wreck or hold gives a cooler and a radiator, each of any size: coolers small 25%, standard 50%, large 25%; radiators 5-wide 450 K 40%, 3- and 7-wide 450 K 15% each, 550 K 3-wide 10%, 5-wide 12%, 7-wide 8%. A damaged one, there and among the scrap kiosks' damaged parts, gives a damaged pair, nearly always the standard ones: standard cooler 80%, small and large 10% each; five-wide 450 K radiator 70%, each other 6%. [tested]
- The 15 furnishings kiosk lists that sold six stock coolers (`ItmCooler01OffLoose=1.0x6`) draw our own list twice instead (`ItmTsCoolantKiosk`, 0.17.0). Each draw is a chance of a cooler (standard 29%, small and large 10% each) and a chance of a radiator (five-wide 450 K 29%, each other 10%). So the standard pair is there on about half the restocks and each other size on about one in five, not every size nearly every time. A standard cooler and a five-wide radiator cost and weigh what one stock cooler does. [tested]
- **Still possible:** a stock cooler left behind as above, uninstalled or mended, comes out as a stock loose one until the next load. The ship editor still offers it. No job, plot, blueprint or trade gives a new one. [code]

## Shops and finds

The two counters at Huygens Drydock (0.22.0) and the two at Crane Three Drydock (0.26.0) are not in the tables here. Their goods are fixed lists of our own, always in stock: `YARDS.md`.

Every figure is a placeholder for the author, all in `Torch/AvailabilityModel.cs`, but for the two whole reactors and the deuterium tank, which are the author's (28 December 2026). In 0.17.0 they follow one scale, the author's (25 December 2026) from the stock game's own chance-based sellers, as the share of restocks with at least one at each of a part's own shops (`Everyday`, `Ordinary`, `Specialist`, `DamagedCommon`, `DamagedRare`):

| Kind | Share of restocks | Parts |
|---|---|---|
| Everyday | 40-60% (0.5) | N2 and O2 1x2 and 1x3 tanks, cross and straight couplers, pressure valve, ammonia canister, peroxide tank |
| Ordinary | 20-35% (0.27, or 0.22 to 0.25 where two share a line) | 2x2 tank, 3x5 and 4x4 N2 tanks, the other fittings, standard cooler, five-wide 450 K radiator, radiator pump, sleeve, peroxide jet and intake |
| Specialist | 10-15% (0.12) | CO2 and any-gas tanks, 3x5 and 4x4 O2 tanks, the other coolers and radiators at the supply kiosks, 550 K radiators, L-pumps, evaporator, peroxide generator and condenser |
| A rare find | 3% (`RareFind`, 0.03) | the Nue Pro alone |
| Hoses | 3-5% each colour and length | some hose on 50-60% of restocks |
| Furnishings kiosks | two draws | the standard pair about 50%, each other size 15-25% |
| Damaged, common | 10-25% | the damaged forms of the everyday and ordinary parts |
| Damaged, rare | 1-5% | the damaged forms of the specialist parts and the hoses |

**The Nue Pro is a rare find** (0.26.0). The author, 29 December 2026: "Nue Pro's are not common gear." And: "I think they are rare finds, at least until we introduce a vendor for them or make them available via high faction rep." So it is at the ten furnishings kiosks that had it, on 3 restocks in 100, and on no yard's shelf. The damaged one stays among K-Leg's rare scrap. Two routes to it are the author's for later and neither is built: a vendor of its own, or a counter that sells it only to somebody in high standing with a faction. The plain Nue is as it was.

The 4x4 O2 tank is not on the author's list; it is put with the 3x5 O2. Each part has a line of its own where its line would otherwise add to more than 1, so the tanks now have a line for each designation, and some parts that shared a line no longer do.

Each line of a shop's list is one roll at a restock, and at most one of its parts comes; the chances below are the share of restocks with at least one of the part, from 2,000 restocks of each shop by the game's own `Loot` code [tested]. Every kiosk here restocks once a day (the game's `RestockSupplyKiosk` ticker, 24 hours); K-Leg's fixer every 1.5 hours (`RestockNPCTrader`) [code].

Which shops a player reaches: a kiosk that stands in a station's ship file, or a trader a person spec gives [code]. That is 16 supply kiosk lists (with K-Leg's prospector, which shares the supply kiosk's stock), 8 furnishings kiosk lists, 12 scrap kiosk lists besides K-Leg's (their damaged parts come from the game's `ItmRandomDamagedParts`), K-Leg's Scrap Kiosk (the game's `ItmOKLGSupplyKioskInv`, "OKLG Scrap Kiosk"), K-Leg's fixer, the Flotilla's broker, San Diego's Polaris and Kang traders. Every part passes each of its shops' own tests for being put down, listed and offered for sale (`TIsLootSpawnOK`, `TIsBarter`, and every sell test the trader may pick) [tested].

### Why no hose was seen

**Found in 0.22.0: this section missed the cause.** The lists were right, but loose hoses, splitters and vent targets lacked the game's mark for solid things, and a kiosk's shelf refuses anything without it. Every one was thrown away at the restock. Mended in 0.22.0: see `YARDS.md`, section 8. The figures below are what the lists roll, not what reached a shelf.

Not a fault in the lists. In the author's own log, Torchship 0.13.1 made all 72 hose forms and put them on its traders' lists ("72 of them hoses ... sold by 51 traders") [read in the game's log]. By the game's own loot code, before this change [tested]:

- Hoses were sold only by the 16 supply kiosk lists: each of the 18 hoses about 5% of restocks, some hose or other at about 66%, as often as a coupler (65%).
- K-Leg's Scrap Kiosk sold working cross couplers (27%), splitters and valves, but no hose at all, and none damaged.
- The furnishings kiosks sold only the standard cooler and the five-wide 450 K radiator. Every other cooler and radiator was only at the supply kiosks, or damaged at K-Leg's Scrap Kiosk.

So a player who buys at K-Leg's Scrap Kiosk and the furnishings kiosks, and not at a supply kiosk, sees couplers, the standard cooler and the five-wide 450 K radiator, and nothing else of the kind: what the author saw. Which kiosks the author visited is not known [untested].

### Every part, 0.16.0 and 0.17.0

"supply x16 48-52%" means each of the 16 supply kiosk lists, from 48% to 52% of restocks. Hoses: each colour of the length has the figure given. The 0.15.0 figures, and why no hose was seen then, are above.

| Part | 0.16.0 | 0.17.0 |
|---|---|---|
| 1x2 and 1x3 tanks, N2 / O2 | supply x16 33-37% | supply x16 48-52% |
| 1x2 and 1x3 tanks, CO2 / any gas | supply x16 4-6% | supply x16 10-14% |
| 2x2 tank, N2 / O2 | supply x16, furnishings x8: 22-28% | the same, 24-30% |
| 2x2 tank, CO2 / any gas | supply x16, furnishings x8: 3-5% | the same, 11-14% |
| 3x5 tank, N2 | supply x16, furnishings x8: 27-34% | the same, 25-29% |
| 3x5 tank, O2 | supply x16, furnishings x8: 9-12% | the same, 10-14% |
| 3x5 tank, CO2 / any gas | supply x16, furnishings x8: 2-4% | the same, 10-14% |
| 4x4 tank, N2 | supply x16, furnishings x8: 18-22% | the same, 26-29% |
| 4x4 tank, O2 | supply x16, furnishings x8: 5-7% | the same, 11-14% |
| 4x4 tank, CO2 / any gas | supply x16, furnishings x8: 1-3% | the same, 11-14% |
| Damaged tanks, N2 and O2 | K-Leg scrap: 1x2 30-31%, 2x2 N2 15%, the rest 1-6% | K-Leg scrap: N2 and O2 of 1x2, 1x3 and 2x2, and N2 of 3x5 and 4x4, 10-16%; O2 of 3x5 and 4x4 2-3% |
| Damaged tanks, CO2 / any gas | K-Leg scrap 1-9% | K-Leg scrap 1-3% |
| Cross coupler | supply x16 38-42%; K-Leg scrap 27% | supply x16 49-53%; K-Leg scrap 46% |
| Straight coupler | supply x16 23-26% | supply x16 43-47% |
| Priority couplers, cross / straight | supply x16 14-16% / 8-12% | supply x16 24-26% / 20-24% |
| Switching connector, splitter | supply x16 18-22%; splitter also K-Leg scrap 15% | supply x16 24-27%; splitter also K-Leg scrap 27% |
| Pressure valve | supply x16 38-43%; K-Leg scrap 15% | supply x16 49-52%; K-Leg scrap 44% |
| Vent target, refiller | supply x16 13-22% | supply x16 20-26% |
| Damaged fittings and valve | K-Leg scrap 8-34% | K-Leg scrap 10-21% |
| L-pump, right / left | supply x15, Kang trader: 8-12% | supply x15, Kang trader: 10-14% |
| Damaged L-pumps | K-Leg scrap 7-8% | K-Leg scrap 3-4% |
| Short hose, each colour | supply x16 7-9%; K-Leg scrap 6% | supply x16 4-6%; K-Leg scrap 4-5% |
| Medium hose, each colour | supply x16 6-8%; K-Leg scrap 4-5% | supply x16 3-5%; K-Leg scrap 4-5% |
| Long hose, each colour | supply x16 4-6%; K-Leg scrap 3-4% | supply x16 3-4%; K-Leg scrap 3-4% |
| Some hose, any length or colour | supply x16 and K-Leg scrap: 77-83% | supply x16 and K-Leg scrap: 54-58% |
| Damaged hoses, each | K-Leg scrap 1-2% | the same |
| Standard wall cooler | supply x16 28-32%; furnishings x8 98-99% | supply x16 25-29%; furnishings x8 48-51% |
| Small and large wall coolers | supply x16 14-27%; furnishings x8 81-84% | supply x16 11-14%; furnishings x8 17-20% |
| Radiator, 5 wide 450 K | supply x16 28-33%; furnishings x8 95-96% | supply x16 24-29%; furnishings x8 49-52% |
| Radiators, 3 and 7 wide 450 K | supply x16 14-21%; furnishings x8 60-63% | supply x16 11-13%; furnishings x8 18-21% |
| Radiators, 550 K | supply x16 7-13%; furnishings x8 39-54% | supply x16 10-14%; furnishings x8 18-20% |
| Damaged standard cooler, five-wide 450 K radiator | K-Leg scrap 10-18%; scrap x12 10-13% | K-Leg scrap 21-22%; scrap x12 17-21% |
| Other damaged coolers and radiators | K-Leg scrap 4-14%; scrap x12 2-8% | K-Leg scrap 3-4%; scrap x12 1-4% |
| Radiator pump | supply x16 28-32% | supply x16 25-28% |
| Evaporator | supply x16 14-16% | supply x16 12-14% |
| Damaged radiator pump, evaporator | K-Leg scrap 13%, 6% | K-Leg scrap 15%, 3% |
| Ammonia canister | supply x16 34-37% | supply x16 48-51% |
| Cooling sleeve | supply x16 22-27% | supply x16 26-28% |
| Damaged cooling sleeve | K-Leg scrap 10% | K-Leg scrap 12% |
| Peroxide generator, condenser | supply x16 13-17% | supply x16 11-13% |
| Peroxide tank | supply x16 34-37% | supply x16 48-52% |
| Peroxide jet (two at a time) | supply x16 23-26% | the same |
| Peroxide jet, now the Osei-Brandt Cob (0.19.0) | as above | the same supply kiosks, 25%, one or two at a time (it was always two); not at the furnishings kiosks. The author wants it beside the peroxide intake and tank |
| Peroxide intake | supply x16 19-22% | supply x16 23-27% |
| Damaged peroxide parts | K-Leg scrap 5-12% | generator, condenser 3%; tank, jet, intake 11-15% |
| Atmosphere scoop | supply x16, furnishings x8: 13-16% | only at the atmospheric docks: the supply kiosks of Long Beach Terminal, Cloudbreak and Porto do Encantado 18-20%, the Kang trader at the San Diego Mall 20% |
| Damaged atmosphere scoop | K-Leg scrap 5% | only the Aerostat scrap kiosk (Cloudbreak, Porto do Encantado) 3% |
| Air Data module (0.23.0; before that Flight Plan sold it) | not made | the 16 supply kiosk lists that sell the stock Course Plot module: 50%. Not the Polaris trader since 0.29.0: it is NASA's |
| Flight Plan module (0.29.0; before that a mod of its own) | not made | the same 16, and the Polaris trader at the San Diego Mall: 50% |
| Cruise module (0.29.0; before that Flight Plan's) | not made | the same 16: 50%. Not the Polaris trader: it is Van Hummel's |
| Approach View module (0.27.0) | not made | the 16 supply kiosk lists that sell the stock Course Plot module: 27%. Not the Polaris trader: it is Zhuangzi's |
| Approach module (0.29.0) | not made | the same 16: 27%. Not the Polaris trader: it is Testudo's |
| Rail reactor, whole (0.24.3) | not made | only the railgun's seller, the CCRE faction kiosk (`ItmFactionKioskBCRSInv`), 27%: breech, six sections, crossing and chamber, on one line |
| Rail reactor, spare breech, crossing, chamber (0.18.0) | not made | the same, 27% each, each on a line of its own |
| Rail section, spare (0.18.0) | not made | the same, 50%, one to four at a time |
| Damaged rail reactor parts (0.18.0) | not made | nowhere (the author: "It won't be at OKLG") |
| Ring reactor, whole (0.26.1) | not made | only its maker's own counters ([RING.md](RING.md), "In the shop"; odds waiting for the author): the Labyrinth always, Porto Nuevo 27%: the ring as four sections with its manual, two pumps, two banks and the metering block, on one line |
| Ring reactor, spare pumps and banks; spare metering block (0.26.1) | not made | the same two: the Labyrinth always, one or two and one; Porto Nuevo 50% each, one or two at a time, and 27% |
| Deuterium tank (0.26.1) | not made | the same two, always one |
| Damaged ring reactor parts and deuterium tank (0.24.3) | not made | nowhere |
| Jiko, the five heaters (0.19.0) | not made | the 13 furnishings kiosk lists with an S-Lift, K-Leg's too: Jiko, Barrel Heater, Heater Module, Compressore 27% each; Kiln, Orochi 12% each |
| The other jets for hot gas (0.19.0) | not made | the 10 furnishings kiosk lists with a CL-03: Saetta N, Saetta S 27% each; Serenade, Nue, Shire 12% each; Nue Pro 3%, one (12% until 0.26.0) |
| Damaged jets for hot gas and heaters (0.19.0) | not made | K-Leg scrap 10% each of those at 27% and the Cob, 3% of those at 12% and of the Nue Pro |
| Oxygen extractor (0.20.0) | not made | where the stock scrubbers are named: furnishings x8, the supply kiosk of Cloudbreak and the Aerostat scrap kiosk (Cloudbreak, Porto do Encantado), Kang trader: 27%, one or two at a time |
| Gas extractor (0.20.0) | not made | the same but not the Kang trader, whose counter sells Kang's things: 12%, one |
| Damaged extractors (0.20.0) | not made | K-Leg scrap: oxygen extractor 15%, gas extractor 3% |
| Two-panel console | Polaris always, one or two; K-Leg fixer 10% | the same |
| Damaged two-panel console | Flotilla broker 27%; K-Leg scrap 5% | the same |
| Tandem console | Polaris always, one | the same |
| Damaged tandem console | Flotilla broker 6% | nowhere (the author: "I don't think a damaged tandem is for sale in the flotilla") |
| Zhuangzi Wide Nav Console (0.25.0) | not made | the supply kiosks that sell the stock Course Plot module: 27%, one. Not Polaris (it is another maker's), not the fixer |
| Damaged wide console (0.25.0) | not made | nowhere |

**The atmospheric docks** (the author: "Scoop I think is an item sold in vendors at the atmospheric docks"): the stations inside a planet's air, read in the game's star system data. These are the Venus cloud cities: Long Beach Terminal, the San Diego Mall, Cloudbreak and Porto do Encantado, and the Los Angeles construction zones, which have no shops. Venus Orbital is above the air. The Mars surface ports (Port Yangshan, the Royal Carriers Launch Facility, Arsia Mons) are in air too, but at 0.6 kPa a scoop takes in next to nothing there, so they are left out; Titan's Cassini Spaceport is in orbit. Their sellers of equipment are the three supply kiosks and the Kang trader, who sells the stock intakes, air pumps and scrubbers; Long Beach's furnishings kiosk keeps the OKLG list, shared with K-Leg, so it is left out. [code] The Air Data module goes with the scoop, so it is at all four stations too: at the three supply kiosks, and at the San Diego Mall from Polaris, its maker, not from the Kang trader (the author's rule on competitors' gear, below). [tested]

"The same" means at the same shops, within the scatter of 2,000 restocks. With the setting `TwoPanelConsole` (or `TandemConsole`, or `WideConsole`) off, that console is in no shop and on no new ship. A bought console comes empty.

Not changed: radiator pumps, evaporators and the ammonia stay at the supply kiosks only; the hoses do not go to the furnishings kiosks.

**Loose finds** (`AvailabilityModel.FindIn`): couplers, a splitter, a switching connector, a pressure valve and two hoses (`ItmTsFindSmall`); O2 and N2 canisters, a peroxide tank, a damaged peroxide generator and a narrow radiator (`ItmTsFindBig`). They come beside whatever a list gave already: 4 in 100 small and 1 in 100 big for each draw on the game's list of things lying about ships, 3 in 100 small for each draw on a locked crate's. That makes 3.6 in 100 for a spot in a wreck, 5.3 for a spot in engineering, 11.8 for a bulk cargo spot, 7.3 for a locked crate. A ship file with such spots has about ten. Loose stock coolers lying about now give a cooler and a radiator of any size.

**No maker's parts at another maker's counter.** The author, of Sulaiman's counter: "Their reactor counter won't be selling a competitors gear." The jets and heaters are by Obuya, Bellandi, Halcyon-Reyes, Tsukuyo and Osei-Brandt, and only the furnishings kiosks have them, and the supply kiosks the Cob. Both sell every maker's goods. The counters at the San Diego Mall that sell stock jets and intakes (Miura's, Halvorson's and Kang's) have none [tested].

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
2. Visit any furnishings kiosk. It has two or three of our coolers and radiators, the standard cooler and the five-wide 450 K radiator on about every other restock, and no stock cooler. A supply kiosk or K-Leg's Scrap Kiosk has a hose on a little over half the restocks.
3. At a Venus cloud city (Long Beach, the San Diego Mall's Kang trader, Cloudbreak, Porto do Encantado), the atmosphere scoop is in stock about one restock in five. It is in no other shop.
4. Start a new game, or fly on until traffic and wrecks have been renewed. Search the log for `New ship`.
5. Board a ship it names. The console has one seat under two display frames, stands on the stock tiles, and works.
6. Open it. Panel 1 is "Flight" and panel 2 "Approach" or "Weapons", laid out, with nothing overlapping.
7. Move a module, close and open again. It stays where you put it.
8. Board a named wreck. Its console is worn or broken like the rest, and can be mended or taken.
9. Watch a named ship under a computer pilot leave a station and dock.
10. Save and load beside a named ship. Its console is the same.
