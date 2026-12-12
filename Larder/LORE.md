# Larder: what the game already says about food

An index of the game's own text on food, drink, ingredients, smells, bars and stalls, so new dishes
can be written and drawn to fit. Each entry gives the file, the entry's `strName`, and a line on what
is there. Read the source entry before leaning on it; the notes here are summaries, not quotes.

All paths are under:

    E:\Root\Games\SteamLibrary\steamapps\common\Ostranauts\Ostranauts_Data\StreamingAssets\data\

Game version 1.1.0.4. Found by searching every text field in the files listed under "What was
searched" for about a hundred food, drink and smell words, then reading the matches.

## What the lore establishes

These are the facts a new dish has to respect.

**Ingredients**

- Nobody is eating farm animals. Stall meat is "aquaponic or lab grown or worse" (`ENCFirstDockOKLG`). The kebab is "protein morsels", admitted not to be chicken (`ItmFoodHot03`).
- The named protein sources are textured algae (`ItmFoodHot02`), single cell protein and mealworm powder (`ItmFoodHot05`, sold as "entomoprotein"), fish-flavoured flakes on fried flour balls (`ItmFoodHot06`), and spot prawns (`ItmFoodHot04`), which fits aquaponics.
- Stations grow plants. K-Leg has a hot-house hydroponic grow-op fertilised by the waste plant next door (`CGEncImprisoned`), and its "grow-ops" depend on an imported treatment against a microgravity plant sickness (`CGEncFoodShortage`).
- Staples named in passing: bean pouches (`CGEncFoodShortage`), noodles, rice wine, wheat vodka, coffee, tea, cola.
- Spice travels. The numbing pink peppercorn is a Hangzhou export (`ItmFoodHot01`). Pepper-soup spice gets its strength from roasting the seeds before crushing (`ItmFoodHot02`). Suya rub is peanut-based and smoky (`ItmFoodHot03`).
- **Off limits:** the Perpetual Protein Project and its remnants (`DataTXTMeat01` to `DataTXTMeat09`, `condowners_meat.json`). This is a mystery the player uncovers; it is not public knowledge when the game starts. No dish, description or picture may refer to it, hint at it or joke about it. It is listed here only so that nothing does so by accident.

**Packaging**

- Stall food is wrapped in translucent, edible biosolid foil for carrying and disposal (`ItmFoodHot04`). The pepper soup comes in a bag (`ItmFoodHot02`). Skewers are carbon fibre (`ItmFoodHot03`).
- Trencher packaging is an edible biosolid too, known as "Styrofauxm" (`ItmTrencher*`, `DataVIDVlog09`). Eating it is taboo among space workers (`DataWIKITrenchers`).
- Trenchers are designed to be usable under thrust or in microgravity, with no preparation and no cleanup (`DataWIKITrenchers`). Provisions follow the same rule.
- Coffee is drunk from bulbs made for zero-g (`LiquidCoffee`). Water comes as a quarter-litre ration (`LiquidWater`).
- So a "clear lid" on a provisions tub is, in the game's terms, translucent biosolid film.

**Attitudes**

- Anything made by human hands beats Trenchers (`ENCFirstDockOKLG`). The game's line for eating prepared food is about savouring warm, authentic food (`SeekFoodAllowDirectPrepared`).
- Trenchers are sold by anti-marketing: endured, not enjoyed (`DataWIKITrenchersMarketing`, and each `ItmTrencher*` description has its own deadpan slogan).
- The stalls sell meals that "nourish your soul" as much as the belly (`ItmKioskOKLGFoodCart01`, `02`).
- Food runs short. A lost freighter can empty a station's commissary (`CGEncFoodShortage`), and price-fixing of food and water imports is a known racket (`strings.json`, in the crime text).

**Places**

- **K-Leg (OKLG)** is Nnamdi Azikiwe Station on the asteroid 1036 Ganymed, founded by the Nigerian shipping firm Ayotimiwa (`DataWIKIOKLGHistory`). The door opens on the smell of vendor fare and a standing haze of Viceroy cigarette smoke (`ENCFirstDockOKLG`). It has a commissary, bunks, and the breaker yard. Chili vinegar sauce on fish balls is the shipbreakers' favourite (`ItmFoodHot06`).
- **The two K-Leg stalls.** Xinhua Fusion claims the "vibrant Martian flavours of Xinhua" (`ItmKioskOKLGFoodCart01`): Xinhua is a Martian place, so this is Mars food sold abroad. Mai Suya claims Nigerian flavours and spice mixes made popular by the Ogiso space elevator on old Earth and then by K-Leg (`ItmKioskOKLGFoodCart02`).
- **The Flotilla** smells of food, cigarettes, ozone, urine and perfume (`ENCFirstDockFlotilla`).
- **Newcal (VNCA), Venus** is sunlit, cosmopolitan and smells faintly of flowers and herbs (`ENCFirstDockVNCA`). It has a high-end shopping district called San Diego and an economy of influencers touring shops and restaurants (`ENCFirstDockVNCAContd`). There is a Future Foods terminal in San Diego (`PLGStandTerminalFutureFoods`).
- **Cloudbreak (VCBR), Venus** is a small science station (`ENCFirstDockVCBR`).
- **Ring Station (BCRS), Ceres** is a hard-sell shopping concourse where the sales staff work on commission to avoid starving (`ENCFirstDockBCRS1`).
- **Jade Rabbit (EJDR), Luna** is half-abandoned, with processed meals left to gather dust on walked-off sites (`ENCFirstDockEJDRAvoid`, `DataWIKIJadeRabbitDevelopmentAndDecay`).
- **Tharsis, Mars:** a poisoning at its main port, Yangshan station, made the news (`headlines.json`, "A Poisoned Chalice").

**Brands**

| Brand | What | Source entries |
|---|---|---|
| Future Foods (ticker FUFO) | Trenchers, drink pouches. The food giant. | `DataWIKITrenchers`, `DataWIKITrenchersHistory`, `DataWIKITrenchersMarketing`, `DataWIKITrenchersSurvivor`, `ItmDrinkPouch01`, headline "Future Foods Futures Feud" |
| Nestégg | Herb-and-Dairy Flakes, baby food. Thinks itself above street noodles. | `ItmFoodHot05`, `ads.json` "Young Sir's Degustation In A Cup" |
| Moretti Coffee | The coffee in the machines | `LiquidCoffee`, `DataWIKIMorettiCoffee`, `DataWIKIMorettiCoffeeHistory` |
| Black Bull Kape | Filipino barako coffee, strong and pungent. Spread across the System along with Filipino fast food. | `DataWIKIBlackBullKape`, `DataWIKIBlackBullKapeHistory`, poster `ItmDecorPoster09` |
| Tripura | Indian tea house, two centuries old | `DataWIKITripura`, `DataWIKITripuraVision` |
| DND Cola (once MPD Cola) | Cola with a stimulant, sold on its own health warnings | `DataWIKIDNDColaHistory` |
| Bismertnaya | Wheat vodka from the Soyuzneft oil company. The spacer's drink. | `ItmDrinkBottle01`, `LiquidVodka`, `DataWIKIBismertnaya`, `DataWIKIBismertnayaHistory`, posters `ItmDecorPoster11`, `12` |
| Testudo Corp rice wine | A shipbuilder's side product, an in-joke among shipbreakers | `ItmDrinkBottle02`, `LiquidRiceWine` |
| Sungura Viceroys | The breakers' cigarette, red hare mascot | `ItmCigViceroy01`, `DataWIKISunguraViceroys`, `DataWIKISunguraViceroysMarketing` |
| Big Crunch Cereal | A cereal, in an advert | `ads.json` |

**Character traits the game already has** (`conditions\conditions.json`)

- `IsFoodie`: delights in food, especially rare or exotic ingredients.
- `IsWeakStomach`: has trouble with anything but the blandest food.
- `IsMetabFast`, `IsMetabSlow`: digests quickly or slowly.
- Glutton: goes on about delicious foods that are not to be had (`FFWDEventGlutton`), and can eat when not hungry (`SeekFoodDirectGlutton`).
- `RecentlyAte`, `RecentlyAtePrepared`: what the game sets after a meal.

**Odds and ends**

- A video series of a chef showing micro-gravity cooking and food prep exists in the world (`DataVIDMundane05`). So cooking off-planet is a known skill, done for show.
- A shipbreaker saving money lives on the cheapest meals going (`CGEncShipbreakerSaveMoney`).
- Bartender is a career (`loot.json` `TXTRandomCareer`) and K-Leg's bartenders are a faction of their own (`conditions_plots.json`, `Plot_Whodunnit_*Bartender*`).

## Where each thing is

| File (under data\) | Entries | What is there |
|---|---|---|
| `condowners\condowners.json` | `ItmFoodHot01` to `ItmFoodHot06` | The six stall dishes: name and description |
| | `ItmTrencherAcceptableAlgae` and the seven other `ItmTrencher*` | The packaged meals, each with a slogan |
| | `ItmKioskOKLGFoodCart01`, `ItmKioskOKLGFoodCart02` | The two stalls and what cuisine each claims |
| | `ItmDrinkBottle01`, `ItmDrinkBottle02`, `ItmDrinkPouch01`, `LiquidCoffee`, `LiquidVodka`, `LiquidRiceWine`, `LiquidWater` | Drinks |
| | `ItmFridge01` | The fridge |
| | `ItmVendingMachineCoffee` | The coffee machine |
| `condowners\condowners_smoking.json` | `ItmCigViceroy*` | Cigarettes |
| `condowners\condowners_meat.json` | `ItmMeat01*` | Off limits: a hidden mystery, not to be referenced |
| `interactions\interactions_datafiles.json` | `DataWIKI*` | In-world encyclopaedia pages: brands, K-Leg, Jade Rabbit |
| | `DataTXTMeat01` to `DataTXTMeat09` | Off limits: a hidden mystery, not to be referenced |
| `interactions\interactions_encounters.json` | `ENCFirstDock*` | The arrival text for each station: the best source for atmosphere and smell |
| `interactions\interactions.json` | `CGEncFoodShortage`, `CGEncImprisoned`, `CGEncShipbreakerSaveMoney`, `CGEncDailyGrind*` | Life on K-Leg before the game starts |
| | `SeekFood*` | The eating actions and their log lines |
| `interactions\interactions2.json` | `SeekCaffeine`, `EmitCoffeeFlavouredWater`, `GiveUp` | The coffee machine's lines |
| `interactions\interactions_events_ffwd.json` | `FFWDEventGlutton` | The glutton's cravings |
| `cooverlays\cooverlays.json` | `ItmDecorPoster09`, `11`, `12` | Drink posters |
| `cooverlays\cooverlays_datafiles.json` | `DataVIDMundane05`, `DataVIDVlog09`, `DataVIDRoboKetchup` | Videos that mention food |
| `ads\ads.json` | all | Adverts |
| `headlines\headlines.json` | "Future Foods Futures Feud", "A Poisoned Chalice", "Siege Warfare" | News |
| `conditions\conditions.json` | `IsFoodie`, `IsWeakStomach`, `IsMetabFast`, `IsMetabSlow`, `RecentlyAte*` | Traits and states |
| `homeworlds\homeworlds.json` | all 21 | Every homeworld and its station code |
| `guipropmaps\guipropmaps.json` | `Trader*Bartender`, `TraderOKLGFoodCart01`, `02`, `TraderVendingMachineCoffee` | Who sells what |
| `loot\loot.json` | `ItmOKLGFoodCart01KioskInv`, `02` | The stalls' stock |

Pictures of the existing food are listed in `ART-BRIEF.md`.

## What this should change in the menu

Suggestions against `FOOD.md`, none applied yet:

- **Name dishes the way the game does: plainly.** Its dishes are called beef, chicken, pork and prawn, with no "cultured" or "lab-grown" on the label, because everything is. Where the protein really comes from surfaces only as an aside in a description. `FOOD.md` follows that.
- **Nothing touches the Perpetual Protein mystery.** It is hidden at game start. Keep "vat" out of names so nothing brushes against it by accident.
- **Packaging is biosolid.** Sleeves, films and tubs can be described as biosolid, "edible, not that you would". The clear lids are biosolid film.
- **The Martian dishes should be Xinhua's.** The noodle tray and the bao are already Mars-orbital in the proposal; their descriptions can name Xinhua and the Hangzhou peppercorn.
- **K-Leg's dishes should use Mai Suya's spice.** The suya wrap and the jollof can carry yaji and the roasted-seed pepper mix, and the chili vinegar the shipbreakers like.
- **A Filipino dish belongs on the common list.** The lore says Filipino fast food spread System-wide. A sealed adobo rice box or a sleeve of lumpia would be the one dish with a stated reason to be everywhere.
- **Newcal food should be the fancy tier of provisions**: herbs, flowers, something an influencer would photograph. It is the one place with restaurants.
- **Traits can matter.** A foodie could get more from provisions and less from Trenchers. A weak stomach could do badly on the spiced dishes. Both conditions exist already.
- **Brand the snacks.** The protein bar is a Future Foods product if anything is; a Nestégg snack would be the dearer, smugger one.

## What was searched, and what was not

Searched: `ads`, `careers`, `conditions` (main and plots), `condowners` (all files), `cooverlays`,
`guipropmaps`, `headlines`, `homeworlds`, `interactions` (main, 2, datafiles, encounters,
events_ffwd, modeswitch, pledges, relationships, social_core), `lifeevents`, `loot` (main, pda,
plots), `rooms`, `strings`, `tickers`.

Not searched, so there may be more in them: `plots`, `plot_beats`, `plot_manager`, `pledges`,
`market`, `tsv`, `tokens`, `info`, `names_*`, `personspecs`, `ai_training`, `archived_content`,
`manpages`, the rest of the `interactions` files (crime, combat, jobs, fixer, hacking,
port_authority, ship_to_ship, stakes templates), and the station layouts in `ships`.
