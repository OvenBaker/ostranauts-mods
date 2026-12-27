# Huygens Drydock

Working notes for Torchship 0.22.0. A level of Cassini Spaceport at Titan with a berth of its own: dock there, buy hull parts and reactors at two counters, and fit them from a racking bay in the hall. An open deck lies under the ship. Loose hull walls pile in fives.

Marks: **[code]** read in the game's code (decompiled 1.1.0.13). **[data]** read in the game's data. **[tested]** tested outside the game, on the game's own code and data. **[untested]** needs a running game.

Test build. Not installed, untested in play. Every figure is a placeholder. The same build holds 0.21.0's work, which was never installed by itself: see `ACID.md`.

## 1. Who decided what

**The author:** "Natural places will emerge, eg the dry docks we add later will likely have well stocked vendors. You go there to build or refit ships." "Yards though are factionally affiliated. So you don't get everyone's kit there." The floor plan, and the name. "It should have a higher initial docking fee - it's a premium dock." "Needs a demarcated zone in front for other parts, and for you to sell parts from. They will buy your scrap equipment. They'll just pay very little for it. You can always haul it away yourself once your refit is done." Then, of 0.07: "7% is too low. They do enough trade and have enough traffic that there is a commercial 2nd hand / scrap market. I'd do 12.5%. Not the lowest, but you're definitely not getting a good price and you can see it." And of the first deck, 49 by 60: "The dock is too small, I think. It is there for the player to build out (or build down, I guess) their ship. It should fit large vessels." "Perhaps we make it look like the station has an expanding airlock corridor." "Actual telescoping is probably hard. What do you do with crew or items in the moving zone?" No setting ("If you opt in, you're in.").

**The brief:** a berth charge of $5,000, said before you commit; the deck Titanmax, the corridor fixed, 12 tiles and only telescopic to look at, a second suit lock; the hull counter need not buy; a fuel kiosk; the counters move here from Titan Shipyards, which stays as the game has it.

**Ours, to be checked:** the bay's size, the deck's lamps, the zones' sizes and floors, the texts, and the counts in section 7.

**The name.** Christiaan Huygens found Titan in 1655. The probe Huygens rode there with Cassini, and the port is named for Cassini.

## 2. What it is

A level of Cassini Spaceport, as Titan Shipyards and the homes are, with the registration `SVIR|Huygens`. The game takes a name of that shape for a level of the station before the bar **[code]**. The layout is `ships/huygens-drydock.plan`; `tools/station-plan.py` checks it by the game's rules and makes the ship file and the deck's file in the DLL, and `tools/torchship-tests.sh` checks that they still match. The rest is in `Torch/DockModel.cs` and `Torch/Game/Drydock.cs`.

- **When it is made.** Once, a few quiet frames after a game is loaded or begun, wherever the player is and whichever drive the save flies on. Old saves and new games are the same case. A second load adds none **[tested]**. It is only a record until somebody goes there, as the game's own stations are **[code]**.
- **Where.** On Cassini's own orbit, under Titan's law and owner, hidden from the nav map **[tested]**.
- **Getting in.** Ask Cassini for a dock. Its list has "Huygens Drydock (Titanmax), $5,000 - Docking" beside Cassini's own **[tested]**. Pick it and the drydock answers "..., please choose a docking port. The berth charge is $5,000, on top of Cassini's docking fees." **[tested]**. Once cleared, the DOCKING button is on Cassini's page and on the drydock's **[tested]**.
- **The lift** runs between the drydock, Cassini and Titan Shipyards, and crew left on one find their own way to another **[tested]**.
- **Computer ships** are never sent there, and the station nearest to it is always Cassini **[tested]**.
- **What fits.** 127 of stock's 132 ships fit the berth. The CR-53b and four Vector3s run two tiles into the building. Every side of a berthed hull can be reached on foot **[tested]**.

## 3. Fees

- **$5,000 berth charge,** once, when a ship docks with the player aboard. Its own line in the books: "Huygens Drydock: berth charge". The figure is `DockModel.BerthCharge`.
- **Cassini's charges on top,** as at Cassini: about $170 to connect, then by the hour and the ship's size **[tested]**.
- All of it is owed to Cassini's port, so any kiosk of theirs takes the money. Undocking is refused while it is unpaid, by the game's own rule **[tested]**.
- Not charged again by a save and a load, nor to anybody who comes by the lift **[tested]**.
- **The fuel kiosk** by the lift sells what Cassini's does, at Cassini's prices, on the same bill **[tested]**.

## 4. The bay and the marked zones

| Place | Size | What it is for |
|---|---|---|
| Delivery Bay | two racking units of 5x6 in an open recess, 400 piles each | Hull parts bought here go straight in. 4,000 pieces when full **[tested]** |
| Deliveries | 144 tiles, amber edge, "LOADING" on the floor | Everything else bought here, and hull parts once the bay is full |
| Trade-in | 90 tiles, striped edge, arrows to the refit counter | Put here what you want to sell |

- **The trade window opens with Huygens Drydock picked** as the place to send to, and your ship below it **[tested]**. Sending to a trade zone aboard works as before.
- **Building from the bay.** A job on a ship in the berth finds walls, floors and conduit in the bay without anybody hauling them first **[tested]** by the game's own search. The walk there and back is the crew's.
- **A whole reactor** stands in Deliveries at once, and so do eight Cobs with four Shires, but not both together **[tested]**. When there is no room the window says so, and the piece stays on the shelf.
- **Why two units of 20 by 20.** The game draws a store at 40 pixels a cell on a screen 1,080 high. One of 32 by 24 would run off it.
- **The racking** is a machine nobody walks on, used from the tile before its rollers. The one-tile gaps at its sides are open to the hall **[tested]**.
- **The bay cannot be taken out, broken or broken up** **[tested]**.
- **Goods left lying there stay.** A restock clears the counters' shelves and nothing else **[tested]**. Nothing on the floor is sold until you pick it in the trade window.

## 5. The open deck

A flat open deck under the berth, with nothing round it: 101 tiles wide, centred on the berth, and 100 deep from it (32 by 32 m), and it runs on beside the corridor up to the hall. That is Titanmax, the game's own class for ships of under 3,000 tiles, columns times rows **[code]**. All 18 of stock's Titanmax ships fit on it, 16 of them with ten clear tiles at each side and astern to build into **[data]**. The author: "it's a large flat area so you can walk on deck (assumedly with magboots). Danger markings on space edge, and guidelines for airlock approach and vendor counter keep-clear areas. No wall. Your ship can extend beyond the back and side edges." 120 of the 127 stock ships that fit the berth lie wholly on it; the rest hang over an edge.

A two-tile orange hazard edge wherever there is space and no building beside it, a seven-wide approach lane edged in yellow with arrows to the berth, "AIRLOCK" before each suit lock's outer door, and 48 lamps. In the hall, hazard strips keep the ground clear before each counter and the bay's rollers. The class, the size and the corridor's length are three lines at the head of the plan, and `tools/station-plan.py build` makes `res/TsHuygensDeck.txt` from them; `Torch/DeckModel.cs` reads that, `Torch/Game/DrydockDeck.cs` lays it.

- **The corridor.** The berth's port stands 12 tiles out from its airlock, at the end of a corridor five tiles wide inside. It looks like a telescoping bridge and does not move: it is out whether a ship is there or not. It is one airlock with the lock behind it, air and all **[tested]**. Its walls and floor are stock's in all but looks, and nobody can take one out or break it, as the picture is one for four tiles of it: three sections of `res/ItmTsBridge.png`, laid with the deck **[tested]**.
- **Two suit locks,** one at each side of the berth. The corridor and the ship in the berth cut the deck in two.
- **Building forward.** The corridor keeps the hall 12 tiles from the ship's port. The game itself fits nothing past the line of a ship's own docking port, docked or not **[code]**, and that is left as it is: beside the corridor no hull can be ordered **[tested]**. To the sides and astern there is no limit but the deck's edge, and not that either.

- **It is a picture, not floor.** Real floor would stop ships docking and stop hull being built out over it. Ours lies on the game's layer of backgrounds, at the height of the ground at stock's landing pads, under every floor **[data]** **[code]**. No tile has anything of it, so the berth takes the same 127 ships as without it **[tested]**.
- **One picture, made at load** from the game's own floor plates, 1,616 by 1,920 pixels. None of the game's picture is in the DLL, and a mod that redraws the plates redraws the deck.
- **It is laid by the mod, not kept in the ship file.** To dock a ship the game turns and moves the *station* to meet her. It saves a background's first place, not where that left it, so a deck from a save would lie off by as much **[code]**. Ours is measured from the berth's docking port each time the level is brought in whole, and never saved: it cannot double **[tested]**.
- **The corners.** Nobody can walk where a ship has no tiles, and her tiles reach one past her outermost parts. Two invisible parts at the far corners hold the level at 103 by 141 tiles. The game's own mark for such works (IsSystem) makes docking and building pass them over **[tested]**. The game trims bare rows at a save and an undocking; it does not trim this level's **[tested]**.
- **Walking.** Crew reach every part of it from the nearer suit lock and walk round every one of the 127 ships **[tested]**. They walk as on a floor; stock would have them float along at half the pace. It is open space: the rules for suits and airlocks are the game's own for any step outside **[code]**.
- **Building out from your ship.** Walls and floors can be ordered over the deck, by crew aboard or out on it, and the order is the ship's **[tested]**. Stock would refuse anything beyond the station's docking line, and would give the order to the station **[code]**. Crew and loose goods beside the hull do not block it; nothing can be built touching the drydock itself.
- **Things put down on it** are the drydock's. They do not drift off, and they stay when you leave and through a save **[code]**. The game refuses to put a thing down right beside another ship's hull. What a crew member aboard your ship drops beside her belongs to her, and goes with her.
- **Goods in the way.** The game counts loose goods and people when it looks whether a ship fits a berth. So a crate left where a ship would lie, or against her hull, keeps her out. The refusal then says: "There are goods or people on the deck. If they are where you would lie, take the lift from Cassini and clear them." **[tested]**
- **Lamps** are stock's white ceiling light. One with a ship over it goes out, or it would light her cabins from below. Stock's stations hold 200 to 829 lights **[data]**.
- **Cost.** 14,523 tiles and 1,244 parts. Cassini has 15,048 and 10,808, Titan Shipyards 17,664 and 17,872 **[data]**. Read by the game's own reader outside the game, the ship file takes 37 ms against 396 and 494 for those two; putting the deck's picture and relief together takes about a third of a second, once a session, at the first visit, and 25 MB **[tested]**. What the picture and lamps cost a frame is **[untested]**.

## 6. Old equipment

The refit counter pays **0.125** times a thing's own price in the state it is in (`YardModel.TradeInFactor`). It buys anything the game lets a crew take out of a ship, any maker's, whole or broken: 472 kinds. Also hull parts, patches, console modules, machine parts, ship's guns and scrap. No cargo pods, food, medicine, clothes, suits, hand weapons or ammunition **[tested]**. The hull counter buys nothing.

What each pays for one, at its own figures:

| | Here | K-Leg, licensed | K-Leg, supply kiosk | Venus, VORB scrap |
|---|---|---|---|---|
| Sulaiman reactor core, all 4 pieces | $5,125 | $16,810 to $24,600 | no | $16,400 to $20,500 |
| the same, broken | $256 | no | no | $820 to $1,025 |
| S-Lift | $483 | $1,584 to $2,318 | no | $1,546 to $1,932 |
| the same, broken | $24 | no | no | $77 to $97 |
| Kang intake | $212 | $694 to $1,015 | no | $677 to $846 |
| the same, broken | $11 | no | $36 to $44 | $36 to $44 |
| Wall, Testudo | $6 | $21 to $31 | $20 to $26 | $20 to $26 |
| the same, worn to its last | $2 | $5 to $8 | $5 to $6 | $5 to $6 |
| Wall, Langdon-Phillips | $66 | $218 to $319 | $212 to $266 | $212 to $266 |
| the same, worn to its last | $17 | $54 to $80 | $53 to $66 | $53 to $66 |

- **A poor price, not the lowest.** K-Leg and Venus pay a little over three times as much or more for what they take. Stock's meanest buyer, K-Leg's furnishings kiosk, goes down to 0.08 **[data]**.
- **No profit in it.** What the counter buys stands on its shelf until the next restock, once a day, and is then gone. Until then it is for sale as the used part it is, at 9 times or more what was paid for it. Broken things are not for sale. Nothing bought here can be sold back for more than a ninth of its price, and none of the game's 163 shops sells anything the counter takes for as little as twice what it pays **[tested]**.

## 7. What the counters sell

Prices are what a player pays for one new piece: from 1.2 times to 1.3 times, with the quarter the game adds for new goods **[tested]**. The drydock has no market of its own, so nothing else moves them **[code]**. The figure is `YardModel.PriceFactor`.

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

- **Testudo is the plain plate.** It takes no side, so the drydock sells it. A wall is $51 by the list and 25 kg, against $531 and 48 kg for Langdon-Phillips'; a floor $18 and 7 kg, against $455 and 13 kg **[data]**.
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
- **No gas heater.** All five are by Bellandi, Tsukuyo and Obuya, whom Titan does not deal with. The Serenade and the Shire heat their own gas. The Cob takes hot gas from the peroxide intake; four intakes feed all eight.
- **Tanks and canisters come empty.** Station refuelling fills them.
- **Kang, Miura and the makers of the reactor's other parts** take no side **[data]**.

### How the counters work

The tables are in `Torch/YardModel.cs`, the game side in `Torch/Game/Yards.cs`. Each is stock's supply kiosk with another sign, name, stock list and prices, defined as stock defines its Testudo kiosks **[data]** **[tested]**. Restock, trade, delivery and saving are the game's own. The whole list comes back once a day **[tested]**. The hull counter holds 1,159 pieces in 379 piles, the refit counter 288 in 239 **[tested]**; stock's Testudo kiosk at the mall holds about 1,150 **[data]**. Any trader that sells reactor parts can give a player who is one short of a reactor the missing piece **[code]**, and these can too.

## 8. Walls in fives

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

## 9. Hoses and splitters on the shelf

Found by this work. A shop's shelf, a crate and a locker take only what the game marks as solid **[data]**. Our loose hoses, splitters and vent targets were not marked, so every shop threw them away as it restocked: no hose was ever for sale, though the lists had them. Loose ones are marked now; fitted ones are walked over, as before **[tested]**. A loose one already in a save stays as it was until it is fitted and taken up again **[code]**.

## 10. The mod taken out

The level stays in the save as a record the game keeps for any ship. Our counters and the bay are parts the game no longer knows: it leaves them out, with what was in them, and says so in its log **[code]**. The lift's stop goes. Leave the drydock before taking the mod out **[untested]**.

## 11. Pictures and texts

`res/ItmTsKioskLangdonPhillips.png` and `res/ItmTsKioskTitanYards.png` are the signs, 80x16, with the stock kiosks' own relief. `res/ItmTsDeliveryBay.png` and `ItmTsDeliveryBayn.png` are a racking unit and its relief, 80x96, used twice. `res/ItmTsBridge.png` and `ItmTsBridgen.png` are a section of the corridor and its relief, 112x64, used three times. A new picture under the same name in `BepInEx/plugins/Torchship/` is used at the next start, without a build. The floors, lettering and arrows are stock's.

- **Huygens Drydock.** "A working berth off Cassini: buy it, stack it, bolt it on."
- **Delivery Bay.** "A floor-to-ceiling rack with a picker on rails, and rollers at the front. Hull parts bought here are racked in it, and a crew building on a ship in the berth takes them straight from it."
- **Langdon-Phillips Hull Counter.** "Hull by the pallet. Testudo's plate for people who pay for their own ships, Langdon-Phillips' for people who don't."
- **Titan Shipyards Refit Counter.** "Everything a torch or a set of jets needs, crated and in stock, so long as it was built by friends of Titan. Fitting it is your problem. Old equipment taken off your hands, any maker's, any state, at our price."

## 12. Play test, riskiest first

1. On a copy of a save, load. The log says "Huygens Drydock is open". Fly to Cassini, ask for a dock, and pick the drydock. Does the list show the class and the charge? Does the ship line up and dock, with nothing overlapping?
2. Look at the deck and the corridor. Is the deck under the ship, the crew and loose things, lit, its lane running to the airlock? Is anything of it showing inside the ship? Do the corridor's walls look lit like the walls beside them, with no gap or seam at the lock, between sections or at the port? Do crew walk through it to the ship, on it and not under it?
3. Save in the berth and load. Undock, and dock again, if you can with another ship too. Is the deck in its place each time, and only one of it?
4. Walk in. Is there air, light and warmth? Is everything drawn in its place, and does the pause on arrival stay as short as at Cassini? Does the game run as smoothly, with the whole deck in view too?
5. Suit up and go out by each suit lock, round the ship and to a far corner. Do crew walk, not float? Try to send somebody without a suit.
6. Order a wall and a floor on the ship, then a wall outwards from her hull over the deck. Does a crew member fetch them from the bay, with no hauling first? Undock: does the new wall come with you?
7. Put a crate down in the middle of the deck. Leave and come back: is it there? Put one where the ship lies, by the lift, and ask for the berth: is the refusal clear?
8. Buy 20 walls and 20 floors at the hull counter. They are in the bay. Open both racking units: does the whole window fit on your screen? Then buy the whole shelf: how long does the game stop?
9. Save there, load, and look again: bay, floor, counters, bill.
10. Buy a reactor core piece and a Cob. They stand in Deliveries, inside the edge.
11. Take something off your ship, drop it in Trade-in, and sell it at the refit counter. Does the window list it, and pay an eighth of its worth?
12. Try to undock without paying. Then pay at the fuel kiosk: is the berth charge on a line of its own, and does the kiosk's name fit?
13. Leave, and come back a day later: what you left is there, the shelves are full, and the charge is asked again.
14. Take the lift to Cassini and to Titan Shipyards and back. Leave a crew member behind on another level and call them.
15. Do the racking, the zones' edges, the keep-clear strips and the signs read? Titan Shipyards itself is as it always was.
16. Pick up a pile of five walls, drag it, put it down, and fit one from it: four are left.
17. Look at any other supply kiosk over a few days: hoses and splitters are on sale.
