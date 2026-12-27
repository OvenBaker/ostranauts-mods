# Titan Shipyards' two counters

Working notes for Torchship 0.22.0. Two kiosks at Titan Shipyards: one sells hull parts in bulk, the other reactors and jets for refits. Loose hull walls pile in fives.

Marks: **[code]** read in the game's code (decompiled 1.1.0.13). **[data]** read in the game's data. **[tested]** tested outside the game, on the game's own code and data. **[untested]** needs a running game.

Test build. Not installed, untested in play. Every count is a placeholder. The same build holds 0.21.0's work, which was never installed by itself: see `ACID.md`.

## 1. Who decided what

**The author:** "Natural places will emerge, eg the dry docks we add later will likely have well stocked vendors. You go there to build or refit ships." "Easy availability of hull/wall parts in accessible bulk. Reactors. Thrusters. Yards though are factionally affiliated. So you don't get everyone's kit there." Shops and bulk hull parts first, a berth later. No setting ("If you opt in, you're in.").

**The brief:** the two counters, their makers and the ones shut out; a Testudo kiosk's prices; Testudo's plain walls and floors by the hundred beside fewer of Langdon-Phillips' own, with their counts; walls in fives if it is safe.

**Ours, to be checked:** the other counts in section 3, the names and descriptions, the places in section 5, and that they buy nothing.

## 2. How they work

The tables are in `Torch/YardModel.cs`, the game side in `Torch/Game/Yards.cs`.

- **Each is stock's supply kiosk** with another sign, name, stock list and prices, defined as stock defines its Testudo kiosks **[data]** **[tested]**. Restock, trade, delivery and saving are the game's own.
- **They buy nothing,** and neither do the Testudo kiosks at the ports **[data]** **[tested]**. Only the one at the San Diego mall buys.
- **Restock** is once a day, the whole list each time: always there, always that many. What is left from the day before is cleared first **[tested]**.
- **Live objects.** The hull counter holds 1,159 pieces in 379 piles, the refit counter 288 in 239 **[tested]**. The game makes one object for each piece, piled or not, in its own shops too **[code]**; stock's Testudo kiosk at the mall holds about 1,150 **[data]**.
- **Cost.** Our work runs once when the yard loads. Nothing of ours runs in a frame or at a restock.
- **The game may add one part.** Any trader that sells reactor parts can give a player who is one short of a reactor the missing piece **[code]**. These can too.

## 3. What they sell

Prices are what a player pays for one new piece: from 1.2 times to 1.3 times, with the quarter the game adds for new goods **[tested]**. The yard has no market of its own, so nothing else moves them **[code]**. The figure is `YardModel.PriceFactor`.

### Langdon-Phillips Hull Counter

| Goods | Count | Paid for one |
|---|---|---|
| Wall, Testudo "55 Series" | 130 | $77 to $83 |
| Floor, Testudo "96 Series" | 350 | $27 to $29 |
| Conduit | 150 | $120 to $130 |
| Wall, Langdon-Phillips "Glory Series" | 60 | $797 to $863 |
| Floor, Langdon-Phillips "Liberty" | 100 | $683 to $739 |
| Floor, Langdon-Phillips "Vanguard" C-1 | 50 | $683 to $739 |
| Nine other Langdon-Phillips floors, each | 5 | $683 to $739 |
| Door | 12 | $4,005 to $4,339 |
| Blast door | 6 | $30,000 to $32,500 |
| Access hatch | 6 | $803 to $869 |
| Secondary exterior airlock | 2 | $59,208 to $64,142 |
| Window wall, and angled window wall, each | 20 | $495 to $536 |
| Whipple framework (Testudo) | 40 | $132 to $143 |
| Holden hull patch | 30 | $23 to $24 |
| Temporary blister seal | 20 | $119 to $128 |
| Air vent | 20 | $503 to $544 |
| Auto air vent | 6 | $3,503 to $3,794 |
| Power vent | 6 | $2,258 to $2,446 |
| Air pump | 4 | $3,075 to $3,331 |
| O2 pressure alarm | 4 | $989 to $1,071 |
| CO2 pressure alarm | 4 | $951 to $1,030 |
| Thermostat | 4 | $174 to $189 |
| White ceiling light | 20 | $875 to $947 |
| White wall light | 20 | $125 to $135 |
| Power switch | 20 | $100 to $108 |
| Signal box | 10 | $100 to $108 |

The smallest and the largest 20x30 hull among stock's ships, as paid:

| Hull | Walls | Floors | Conduit | In Testudo | In Langdon-Phillips |
|---|---|---|---|---|---|
| Smallest | 51 | 185 | 67 | $17,000 to $18,000 | $175,000 to $189,000 |
| Largest | 120 | 333 | 123 | $33,000 to $36,000 | $338,000 to $366,000 |

One visit is enough for either in Testudo, and for the smallest in Langdon-Phillips if its floors are mixed **[tested]**. The largest in Langdon-Phillips takes two days' stock. In Testudo, conduit is nearly half the bill.

- **Testudo is the plain plate.** It takes no side, so the yard sells it. A wall is $51 by the list and 25 kg, against $531 and 48 kg for Langdon-Phillips'; a floor $18 and 7 kg, against $455 and 13 kg **[data]**.
- **No primary airlock.** Stock has no loose form of one **[data]**. The secondary exterior airlock is the only docking part that can be sold.
- Doors, vents, alarms and lights come from makers who take no side, or have no maker named.

### Titan Shipyards Refit Counter

| Goods | Count | Paid for one |
|---|---|---|
| Reactor core piece, Sulaiman (a core takes 4) | 8 | $15,375 to $16,656 |
| Field coils (a reactor takes 2) | 4 | $7,110 to $7,703 |
| Pellet feeder | 4 | $8,280 to $8,970 |
| Laser array | 8 | $8,280 to $8,970 |
| Fuel regulator | 2 | $19,701 to $21,343 |
| Core pump | 2 | $8,280 to $8,970 |
| Cryo pump | 8 | $2,538 to $2,750 |
| MHD generator | 2 | $18,935 to $20,512 |
| Laser capacitor | 2 | $18,935 to $20,512 |
| Core liner (a spare) | 6 | $11,969 to $12,966 |
| Cryo reservoir | 2 | $3,813 to $4,131 |
| Liquid helium tank | 4 | $9,813 to $10,631 |
| D2O tank | 2 | $9,813 to $10,631 |
| D2O short tank | 4 | $3,093 to $3,351 |
| Fusion manual | 2 | $1,887 to $2,044 |
| Console modules Torch Drive and Course Plot, each | 2 | $1,481 to $1,604 |
| Console module Engine Mode | 2 | $1,151 to $1,246 |
| Console module Reserves | 2 | $87 to $94 |
| Halcyon-Reyes Serenade | 8 | $30,000 to $32,500 |
| Osei-Brandt Cob | 8 | $18,000 to $19,500 |
| Osei-Brandt Shire | 4 | $57,000 to $61,750 |
| Peroxide intake | 4 | $3,750 to $4,063 |
| Peroxide tank | 8 | $615 to $666 |
| Kang intake | 8 | $2,538 to $2,750 |
| Miura Hydra intake | 2 | $48,399 to $52,432 |
| Nitrogen canister | 8 | $615 to $666 |
| Nitrogen tank 1x2 | 4 | $1,368 to $1,482 |
| Nitrogen tank 1x3 | 4 | $1,953 to $2,116 |
| Nitrogen tank 2x2 | 2 | $3,039 to $3,292 |
| Nitrogen tank 3x5 | 2 | $5,427 to $5,879 |
| Nitrogen tank 4x4 | 2 | $5,600 to $6,066 |
| Cross coupler | 8 | $360 to $390 |
| Bar coupler | 8 | $480 to $520 |
| Splitter | 4 | $270 to $293 |
| Switching connector | 4 | $450 to $488 |
| Pressure valve | 4 | $180 to $195 |
| Short blue hose | 6 | $90 to $98 |
| Medium blue hose | 6 | $143 to $154 |
| Long blue hose | 6 | $195 to $211 |
| L-pump, right and left, each | 2 | $6,150 to $6,663 |
| Small wall cooler | 2 | $2,850 to $3,088 |
| Standard wall cooler | 6 | $5,790 to $6,273 |
| Large wall cooler | 4 | $10,500 to $11,375 |
| Radiator, 3 wide, 450 K | 2 | $3,150 to $3,413 |
| Radiator, 5 wide, 450 K | 6 | $5,250 to $5,688 |
| Radiator, 7 wide, 450 K | 4 | $7,350 to $7,963 |
| Radiator, 3 wide, 550 K | 2 | $5,040 to $5,460 |
| Radiator, 5 wide, 550 K | 2 | $8,400 to $9,100 |
| Radiator, 7 wide, 550 K | 2 | $11,760 to $12,740 |
| Radiator pump | 6 | $1,500 to $1,625 |
| Ship battery | 4 | $3,935 to $4,262 |
| Conduit | 60 | $120 to $130 |
| Power switch | 6 | $100 to $108 |

- **One whole reactor** with two feeders and four laser heads, four cryo pumps, a tank of each kind and the console's four modules: $229,000 to $248,000. The core is put together from four pieces and the field coils from two, so the shelf holds two reactors **[tested]**, against the game's own fitting jobs.
- **The jets of a heavy tug,** the largest set on stock's tugs: eight two-wide jets, six Kang intakes, eight nitrogen canisters. With Serenades $260,000 to $282,000 **[tested]**.
- **No gas heater.** All five are by Bellandi, Tsukuyo and Obuya, whom the yard does not deal with. The Serenade and the Shire heat their own gas. The Cob takes hot gas from the peroxide intake; four intakes feed all eight.
- **Tanks and canisters come empty.** Station refuelling fills them.
- **Kang, Miura and the makers of the reactor's other parts** take no side **[data]**.

## 4. Sending it to your ship

The trade window can send goods to a trade zone on a ship you own at the nearest full station. The yard and Cassini Spaceport ride the same orbit, so a ship docked at Cassini is offered **[data]** **[tested]**. Bought from the hull counter through the game's own window and stacking code **[tested]**:

- 100 Testudo walls and 200 Testudo floors take **60 clear tiles**: 20 and 40 piles of five.
- The largest hull of 20x30, 120 walls, 333 floors and 123 conduits, takes **116**: 24, 67 and 25.
- With 59 tiles, 295 pieces arrive and the window stops there and says there is no room.
- Before walls piled, the same order took 140 tiles.

Not tested: the game's loading of the docked ship in the background, and writing the goods into its record afterwards. Both are the game's own **[code]**, the same as for stock's shops **[untested]**.

## 5. Where they stand

Both are in the public hall, side by side on its north wall, 32 and 26 steps from the lift. There are seven places **[tested]** on the station's own file; each counter takes the first that is free. A place needs what the game asks of a kiosk: a wall behind, floor under it and in front, nothing fitted there, and nobody and nothing on its tiles.

- **When.** Each time the station is loaded whole, on a quiet frame after, through the same step that swaps stock coolers (`Migration.cs`). The check is for a kiosk of that kind, so a second pass adds none. New game, old save and a station made anew are the same case **[tested]**.
- **If all seven are taken,** or the game fails halfway, that counter is taken away whole, the log says so, and it is tried again at the next load **[tested]**.
- **In every save,** whichever drive it flies on **[tested]**.

**With the mod taken out,** the game skips the two kiosks when it loads the station, as it does any part it does not know, and then skips what was in them, with a warning in its log **[code]**. Their tiles are clear again. If the mod comes back, so do they, freshly stocked.

## 6. Walls in fives

Every maker's plain loose wall, metal or plastic: 21 kinds, made from two stock parts **[tested]**. A pile is five, as for floors and Whipple framework. Fitted walls are another part and nothing about them changes.

Every place that could have taken a wall for single:

| Place | What happens |
|---|---|
| Fitting one | The job takes one from the pile **[code]**; the pile keeps the rest **[tested]** |
| Taking one down | It comes off loose and single, and joins a pile when dropped by one **[code]** |
| Hauling | One is dragged at a time today; a pile is dragged whole, 125 kg of Testudo's or 240 kg of Langdon-Phillips' **[code]**. The dragging hand allows piles. No stock thing is both dragged and piled, so this is the one to watch **[untested]** |
| Quartermaster's haul plans | They read the pile's size from the part **[code]** |
| Damage | Each piece keeps its own **[tested]** |
| Crates | Walls still do not go in: that goes by the wall's own marks **[code]** |
| Wrecks | Finds put down one at a time, as now; they pile only when somebody piles them **[code]** |
| Old saves | Loose walls load one by one, and can then be piled **[code]** |
| The mod taken out | Piles in the save stay piles, take no more, and come apart one by one **[tested]** |

**Left alone:** the aerodynamic walls. Their menu turns a loose one into its slanted form where it lies, which would not do for a pile.

## 7. The signs

`res/ItmTsKioskLangdonPhillips.png` and `res/ItmTsKioskTitanYards.png`, 80x16, with the stock kiosks' own relief. A new picture under the same name in `BepInEx/plugins/Torchship/` is used at the next start, without a build.

Names and descriptions, all ours:

- **Langdon-Phillips Hull Counter.** "Hull by the pallet. Testudo's plate for people who pay for their own ships, Langdon-Phillips' for people who don't."
- **Titan Shipyards Refit Counter.** "Everything a torch or a set of jets needs, crated and in stock, so long as it was built by friends of Titan. Fitting it is your problem."

## 8. Play test

1. In a save you have, go to Cassini Spaceport and take the lift to Titan Shipyards. Two kiosks stand on the north wall, to the left of the lift. The log has a line for each.
2. Do the signs read, lit and in the dark? Does anything overlap the wall or block the way?
3. Open both. Look for 130 Testudo walls, 350 Testudo floors and eight reactor core pieces, at the prices in section 3.
4. Dock at Cassini with a trade zone of 60 clear tiles on your ship. Buy 100 Testudo walls and 200 Testudo floors to the zone. Go back to the ship: 20 piles of walls and 40 of floors.
5. Pick up a pile of five walls and drag it. Put it down. Fit one from it: four are left.
6. Have a crew member build with walls from a pile, and haul a pile to a zone.
7. Save at the yard, load, and look: still one of each. Leave, come back a day later: restocked, still one of each.
8. Start a new game and look there too.
9. Time the first arrival at the yard. A pause of a moment is the shelves being filled, as at the mall.
