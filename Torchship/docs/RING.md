# Valadares ring reactor: build notes

28 December 2026, Torchship 0.24.3. Built and tested outside the game; not yet seen in play. What it does for a player is in the [README](../README.md). This page is where it is in the code, how it uses the game, and which figures are whose.

## Where things are

| File | What |
|---|---|
| `Torch/RingModel.cs` | The sums: cooling, salt, field, jitter, lever, collapse, start-up. No game in it. Name for name the approved design page's `ring.js`, and tested against figures made by it (`Torch/Tests/RingFigures.cs`, from `ring-figures.mjs`) |
| `Torch/RingName.cs` | Names, weights, prices, repair bills, the drawing tile by tile |
| `Torch/RingFace.cs`, `RingArcs.cs`, `RingScope.cs`, `RingBook.cs` | What the two panels show and how their controls answer, the round glass with its plasma, and the manual's leaves. No game in them |
| `Torch/Game/RingPanels.cs`, `RingManual.cs` | The two panels in the game, and the manual: a book, and the paper at the panels while it is in the pocket |
| `tools/ring-panels/` | Makes the panels' pictures and the manual's pages from the approved drawing |
| `Torch/Game/RingParts.cs` | The parts made from the game's data, the pocket for the manual, and the rule for where the pumps, banks and metering block go |
| `Torch/Game/Ring.cs` | The reactor's turn: what it is told, power, heat, damage, lamps, alarm, saving |
| `Torch/Game/RingSkip.cs` | Skips of hours |
| `Torch/Game/Deuterium.cs` | Liquid deuterium and its tank, all of it, but for the lines that call it |

## How it uses the game

- **One working form.** The stock core is three things, off, on battery and lit, and becomes another as it starts. The ring stays `ItmTsRingOff` and keeps what it is doing in its own panel settings as one line of text (`aaRing`). A save keeps that, and so does a change of form. `IsOff` is on it only when it has no field and is not lit, so only then can it be taken out.
- **Its turn.** The game gives a reactor core a turn about four times a second (`FusionIC.Run`). For a ring the game's routine is left out and `Ring` works in its place, in steps of a second at most, whatever time has gone by. The Sulaiman and the Gong are not touched.
- **The panels** open where the game would open its own (`GUIReactor.Init`), the second to the right of the first. They work on the ring's live state through `RingPanels.StateOf`, `SetLever` and `SetSafety`, which `Torchship.cs` points at `Ring`.
- **The pocket.** When four sections become a ring the game carries over what is in one of them and destroys the rest, so all four pockets are emptied into the ring's first (`RingParts.Pockets`). What there is no room for goes on the deck.
- **On the drive.** `TorchDrive`, `TorchLever`, the plotter, the limiter and the reserves take the ring as a plant whose rate is its lever in thousandths. On a course the lever is worked back from the acceleration the plan flies.
- **Power.** What it uses is taken from what is on the conduits at its power input by the game's own `Powered.GatherPower`, not through `UsePower`: Ad Aspera counts what is drawn there as heat in the room, and all of this ends in the salt, which warms the room already. Lit, it keeps a little power on itself with `IsReadyRecharge`, and the game shares that out among the batteries as it does a stock generator's.
- **Heat.** Ad Aspera's own way in for heat from equipment (`Peroxide.Sky.Give`). No air: the walls and deck.
- **Boil-off** (`Deuterium.Boil`) is taken once a second from the clock. What a lit ring burns is counted at each of its own turns, never more than boiled in that turn, and set against it (`Deuterium.Burned`), so fast time and skips come out the same. A ship that is not loaded loses none.
- **The tank's broken form.** The stock 7 by 7 tank has none, so its jobs and what it breaks into come from the stock N2 canister, and all else from the tank.
- **Two places for one part.** The game says where a part plugs in by naming one tile beside it. A part that stands on either side, and cannot be flipped, needs "this tile or that one". So the pump, bank and metering block have a mark of their own on their foot tile, and the ring itself says whether one is at one of its places and faces as it does (`RingParts.Fit`, after the game's `Item.CheckFit`).
- **The alarm** is made as the proximity alarm is: an `AlarmObjective`, the `ShipRadAlarm` sound, time to 1x once. It is raised for the player's own ships.
- **Skips.** Ad Aspera works a skip through a minute at a time before the game moves the clock. The ring is worked with it, and the skip ends at the minute the alarm goes. With that switched off in Ad Aspera, the time of the alarm is worked out from how things stand.

## Whose figures

*The author's:* thrust, exhaust and fuel along the lever; 1,962 kg with 500 kg of salt on top; the size and the drawing; 250 kW at NORMAL; 45 to 70 minutes on AUTO; 50 C, 430 C and warming coils for the alarm; collapse at 32 K and its damage (the approved page); the plasma's arcs in the round glass ("Looks great", 28 December 2026); liquid deuterium: the tank, its pictures, its 6,500 kg and $9,600, $5.50 a kilogram at K-Leg with heavy water's regional factors, 1% of a full tank a day boiled off, the vapour burned first by a lit ring, no power, no other source than buying it (settled 28 December 2026); every price, weight and repair bill, first proposed here and approved the same day ("Yes except for the broken grate", which was redrawn and then approved); with them, that a tank boils off the same however full it is, that a packed one boils off too with nothing to burn it, that a broken one loses all it held and is mended with four scrap steel and two small mechanical parts, and that no kiosk buys deuterium back; what the shop has (below); the salt's 21.7 kW at 400 degrees; 2 g.

*Proposals:* the work to fit and mend the ring's parts, and their toughness.

## In the shop

Valadares has two counters of its own and is sold nowhere else, by the author's word of 29 December 2026: "Portuguese reactor from former prisoners turned technology pioneers doesn't fit with 100-year-plan central government and CCRE faction vendor"; "Actually, the Labyrinth works. At game start, it has been independant for 35 years."; "It can have a secondary presence at Porto Nuevo?"; and, there being no shop there, "We can add a vendor kiosk." The figures are in `RingShopModel.cs`, the counters in `Game/RingShop.cs`. They are kiosks as those at Huygens Drydock are: the stock supply kiosk with another sign, name, stock list and prices, five tiles wide. The sign is `res/ItmTsKioskValadares.png`; its dark ring with a copper arc is Valadares's logo (approved 29 December 2026). They take dollars, buy nothing, hold any number of things and restock once a day.

**Approved by the author, 29 December 2026:** the prices ("Prices are good, if even cheap for a brand new reactor."), the sign and the two stations' places. **Proposals, waiting for the author:** the odds and the second places below, and the counters' description.

| | The Labyrinth (`Station_MLAB`), home | Porto Nuevo (`Station_JPTN`) |
|---|---|---|
| Whole plant (`ItmTsRingPlant`) | always one | 27 restocks in 100 |
| Deuterium tank | always one | always one |
| Spare pumps; spare banks | always one or two of each | on half the restocks, one or two |
| Spare metering block | always one | 27 restocks in 100 |
| Charges, times a thing's own price | 1.2 to 1.3, as a stock supply kiosk | 1.3 to 1.5 |
| The whole plant, new | $354,000 to $383,500 | $383,500 to $442,500 |
| The tank, new | $14,400 to $15,600 | $15,600 to $18,000 |
| Stands at, in the station's file | -14, -10, unturned, in the hall north of the refuel kiosks | -9, 30, turned 90, on the west side of the cargo hall |
| If that is taken | -15, -2, turned 180, in the next hall north | -7, 48, unturned, in the north-west corner of the lounge |

The plant is the ring as its four sections with the manual, two pumps, two banks and the metering block, each its own thing to buy. The game prices new goods a quarter higher, which the figures include; the plant lists at $236,000 and the tank at $9,600. The manual in one section adds $1,500 to $1,900. A station's market does not move these prices: the game sorts goods into its markets before this mod makes its parts [code]. The cryo pumps are sold where the game sells them. The Gong comes whole in the same way at Ceres (`ItmTsRailPlant`).

- **A restock clears the shelf first**, as at every stock kiosk (`Trader.RemoveCurrentItems`). So a week without a sale leaves one day's goods and no more [tested].
- **Standing them** (`RingShop.GoOver`, from `Migration.Tick`): when one of the two stations has been spawned whole, once for each spawn, and its counter is not there. That covers a new game, a save under way and a station the game has made anew. The places are told from the station's lift kiosk and its turn, because the game turns whole stations to dock with them and the Labyrinth lies half round from its file afterwards. The game's own fit check decides whether a place is free. With both taken, it is tried again at the next spawn. A placing that fails is undone whole. From then on the counter is saved with the station [tested with the game's own record of an item; a real save is untested].
- **No stock reactor parts:** the game may put one stock part on a trader's shelf for a player who lacks only that (`Trader.BonusReactorPart`). These counters have the game's own mark against it, `IsNotTradingReactorParts`.
- **Tharsis Landing:** its faction kiosk no longer lists anything of the ring. What lies on its shelf in a save goes at that kiosk's next restock, unless it is bought first [code].
- **If the mod is taken out,** the game leaves out the counter it does not know, and what was on it, with a warning in its log. The tiles are clear, and with the mod back a new counter stands there [code].

## Not built

The coil cabinet with the high-field coils, and the governor chip. The place for the cabinet, right of the middle on the forward side, is kept clear in the drawing.

## Tests

`tools/torch-tests.sh`: the sums against the page, the drive's sums, courses. `tools/torchship-tests.sh`, part "ring" (`Tests/RingRun.cs`): placing with the game's own fit check turned four ways; start-up, thrust, saving, collapse, alarm, skips, deuterium and the pocket, in the game's own reactor routine; the game's change of form is stood in for there. Part "equipment" (`Tests/RingTests.cs`): the parts as made. Part "ring-shop" (`Tests/RingShopRun.cs`): the two counters, on the stations as the game's files have them: their places, saving, restocks, prices and a purchase. Part "availability": that nothing else sells it.
