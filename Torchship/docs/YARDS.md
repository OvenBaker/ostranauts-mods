# Huygens Drydock

Working notes for Torchship 0.22.0. A level of Cassini Spaceport at Titan with a berth of its own: dock there, buy hull parts and reactors at two counters, and fit them from a racking bay in the hall. An open deck lies under the ship. She lies at the end of a corridor or, to have her own airlock moved, out on the deck in the open berth. Loose hull walls pile in fives.

Marks: **[code]** read in the game's code (decompiled 1.1.0.13). **[data]** read in the game's data. **[tested]** tested outside the game, on the game's own code and data. **[run]** the same, by hand and not among the repo's tests. **[untested]** needs a running game.

Test build. Not installed, untested in play. Every figure is a placeholder. The same build holds 0.21.0's work, which was never installed by itself: see `ACID.md`.

## 1. Who decided what

**The author:** "Natural places will emerge, eg the dry docks we add later will likely have well stocked vendors. You go there to build or refit ships." "Yards though are factionally affiliated. So you don't get everyone's kit there." The floor plan, and the name. "It should have a higher initial docking fee - it's a premium dock." "Needs a demarcated zone in front for other parts, and for you to sell parts from. They will buy your scrap equipment. They'll just pay very little for it. You can always haul it away yourself once your refit is done." Then, of 0.07: "7% is too low. They do enough trade and have enough traffic that there is a commercial 2nd hand / scrap market. I'd do 12.5%. Not the lowest, but you're definitely not getting a good price and you can see it." And of the first deck, 49 by 60: "The dock is too small, I think. It is there for the player to build out (or build down, I guess) their ship. It should fit large vessels." "Perhaps we make it look like the station has an expanding airlock corridor." "Actual telescoping is probably hard. What do you do with crew or items in the moving zone?" No setting ("If you opt in, you're in.").

Of the open berth: "Main problem is you can't build forward whilst there is a station airlock mated to yours. And the only way to "safely" avoid that is a pressurised berth." "So yes, this is a big dock feature." Of a ship's last airlock: "We can probably allow it and then deny departure clearance as your ship is not up to code." "At a berth. In space, you can do it with a secondary airlock." "This does allow you to trash your ship. You can't replace a primary airlock." So the hull counter sells them.

**The brief:** a berth charge of $5,000, said before you commit; the deck Titanmax, the corridor fixed, 12 tiles and only telescopic to look at, a second suit lock; the hull counter need not buy; a fuel kiosk; the counters move here from Titan Shipyards, which stays as the game has it.

**Ours, to be checked:** the bay's size, the deck's lamps, the zones' sizes and floors, the texts, and the counts in section 8.

**The name.** Christiaan Huygens found Titan in 1655. The probe Huygens rode there with Cassini, and the port is named for Cassini.

## 2. What it is

A level of Cassini Spaceport, as Titan Shipyards and the homes are, with the registration `SVIR|Huygens`. The game takes a name of that shape for a level of the station before the bar **[code]**. The layout is `ships/huygens-drydock.plan`; `tools/station-plan.py` checks it by the game's rules and makes the ship file and the deck's file in the DLL, and `tools/torchship-tests.sh` checks that they still match. The rest is in `Torch/DockModel.cs` and `Torch/Game/Drydock.cs`.

- **When it is made.** Once, a few quiet frames after a game is loaded or begun, wherever the player is and whichever drive the save flies on. Old saves and new games are the same case. A second load adds none **[tested]**. It is only a record until somebody goes there, as the game's own stations are **[code]**.
- **Where.** On Cassini's own orbit, under Titan's law and owner, hidden from the nav map **[tested]**.
- **Getting in.** Ask Cassini for a dock. Its list has "Huygens Drydock corridor, $5,000" and "Huygens Drydock open berth, suits, $5,000" beside Cassini's own **[tested]**. Pick one and the drydock answers "..., please choose a docking port. We take ships up to Titanmax. The berth charge is $5,000, on top of Cassini's docking fees." For the open berth it first says: "You will be moored out on the deck, clear of the corridor. There is no air on the way in, so everyone needs a suit." **[tested]**. Once cleared, the DOCKING button is on Cassini's page and on the drydock's **[tested]**.
- **The lift** runs between the drydock, Cassini and Titan Shipyards, and crew left on one find their own way to another **[tested]**.
- **Computer ships** are never sent there, and the station nearest to it is always Cassini **[tested]**.
- **What fits.** 127 of stock's 132 ships fit at the corridor. The CR-53b and four Vector3s run two tiles into the building. All 132 fit the open berth. Every side of a berthed hull can be reached on foot **[tested]**. Which of them it takes is the next point.
- **How large a ship.** Each drydock takes ships up to the class of its deck, Titanmax here and Ceresmax at Crane Three, at the corridor and in the open berth alike. The author, 29 December 2026: "I think docks having nominal size limits makes gameplay sense. At some point, a small berth cannot handle an interplanetary supermax carrier." The class is the game's own: the columns times the rows of her grid, under 250 Small, 900 Medium, 1,600 Lunamax, 2,300 Ceresmax, 3,000 Titanmax, 3,700 Very Large, and Ultra Large from there **[tested]**. Of stock's 132 ships 116 are within Titanmax and 98 within Ceresmax **[data]**.
  - A larger one is refused over the radio as soon as she picks the berth: "Negative ... Your ship is Very Large, too large for our berth. We take ships up to Titanmax." No port is offered, no clearance given and nothing charged **[tested]**. She hears that even where she would not fit anyway, since the game's own "does not fit" gives no reason.
  - `Drydocks`, `BerthSizeLimits`, on as standard and read each time a ship asks, turns that off. The author: "My ships may be too big - an option to temporarily disable docking size limit would be helpful." With it off any ship that fits between the walls may berth; the game's own test of that stays **[tested]**.
  - A ship that lies here already is never affected. Built out past the class she stays, loads from a save and is cleared to leave **[tested]**. To come back she has to fit the class.
  - The stock ports, Tharsis Landing among them, are as they were **[tested]**.

## 3. Fees

- **$5,000 berth charge,** once, when a ship docks with the player aboard. Its own line in the books: "Huygens Drydock: berth charge". The figure is `DockModel.BerthCharge`.
- **Cassini's charges on top,** as at Cassini: about $170 to connect, then by the hour and the ship's size **[tested]**. The game counts those hours only in time skipped (section 15).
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

A flat open deck under the berth, with nothing round it: 101 tiles wide, centred on the berth, and 112 deep from the corridor's end (32 by 36 m), and it runs on beside the corridor up to the hall. That is Titanmax, the game's own class for ships of under 3,000 tiles, columns times rows **[code]**. All 18 of stock's Titanmax ships fit on it, 16 of them with ten clear tiles at each side and astern to build into **[data]**. The author: "it's a large flat area so you can walk on deck (assumedly with magboots). Danger markings on space edge, and guidelines for airlock approach and vendor counter keep-clear areas. No wall. Your ship can extend beyond the back and side edges." 121 of the 127 stock ships that fit at the corridor lie wholly on it, and 125 of the 132 in the open berth; the rest hang over an edge. Its last 12 rows are for the open berth, so that a Titanmax ship lies wholly on it there too **[tested]**.

A two-tile orange hazard edge wherever there is space and no building beside it, a seven-wide approach lane edged in yellow with arrows to the berth, "AIRLOCK" before each suit lock's outer door, and 54 lamps. In the hall, hazard strips keep the ground clear before each counter and the bay's rollers. The class, the size, the corridor's length and the open berth's distance are lines at the head of the plan, and `tools/station-plan.py build` makes `res/TsHuygensDeck.txt` from them; `Torch/DeckModel.cs` reads that, `Torch/Game/DrydockDeck.cs` lays it.

- **The corridor.** The berth's port stands 12 tiles out from its airlock, at the end of a corridor five tiles wide inside. It looks like a telescoping bridge and does not move: it is out whether a ship is there or not. It is one airlock with the lock behind it, air and all **[tested]**. Its walls and floor are stock's in all but looks, and nobody can take one out or break it, as the picture is one for four tiles of it: three sections of `res/ItmTsBridge.png`, laid with the deck **[tested]**.
- **Two suit locks,** one at each side of the berth. The corridor and the ship in the berth cut the deck in two.
- **Building forward.** The corridor keeps the hall 12 tiles from the ship's port. The game itself fits nothing past the line of a ship's own docking port, docked or not **[code]**, and that is left as it is: beside the corridor no hull can be ordered **[tested]**. To build forward, use the open berth (section 6). To the sides and astern there is no limit but the deck's edge, and not that either.

- **It is a picture, not floor.** Real floor would stop ships docking and stop hull being built out over it. Ours lies on the game's layer of backgrounds, at the height of the ground at stock's landing pads, under every floor **[data]** **[code]**. No tile has anything of it, so the berth takes the same ships as without it **[tested]**.
- **One picture, made at load** from the game's own floor plates, 1,616 by 2,112 pixels. None of the game's picture is in the DLL, and a mod that redraws the plates redraws the deck.
- **It is laid by the mod, not kept in the ship file.** To dock a ship the game turns and moves the *station* to meet her. It saves a background's first place, not where that left it, so a deck from a save would lie off by as much **[code]**. Ours is measured from the berth's docking port each time the level is brought in whole, and never saved: it cannot double **[tested]**.
- **The corners.** Nobody can walk where a ship has no tiles, and her tiles reach one past her outermost parts. Two invisible parts at the far corners hold the level at 103 by 153 tiles. The game's own mark for such works (IsSystem) makes docking and building pass them over **[tested]**. The game trims bare rows at a save and an undocking; it does not trim this level's **[tested]**.
- **Walking.** Crew reach every part of it from the nearer suit lock and walk round every one of the 127 ships **[tested]**. They walk as on a floor; stock would have them float along at half the pace. It is open space: the rules for suits and airlocks are the game's own for any step outside **[code]**.
- **Building out from your ship.** Walls and floors can be ordered over the deck, by crew aboard or out on it, and the order is the ship's **[tested]**. Stock would refuse anything beyond the station's docking line, and would give the order to the station **[code]**. Crew and loose goods beside the hull do not block it; nothing can be built touching the drydock itself.
- **Things put down on it** are the drydock's. They do not drift off, and they stay when you leave and through a save **[code]**. The game refuses to put a thing down right beside another ship's hull. What a crew member aboard your ship drops beside her belongs to her, and goes with her.
- **Goods in the way.** The game counts loose goods and people when it looks whether a ship fits a berth. So a crate left where a ship would lie, or against her hull, keeps her out. The refusal then says: "There are goods or people on the deck. If they are where you would lie, take the lift from Cassini and clear them." **[tested]**
- **Lamps** are stock's white ceiling light. One with a ship over it goes out, or it would light her cabins from below. Stock's stations hold 200 to 829 lights **[data]**.
- **Cost.** 15,759 tiles and 1,244 parts. Cassini has 15,048 and 10,808, Titan Shipyards 17,664 and 17,872 **[data]**. Read by the game's own reader outside the game, the ship file takes 37 ms against 396 and 494 for those two; putting the deck's picture and relief together takes about a third of a second, once a session, at the first visit, and 27 MB **[tested]**. What the picture and lamps cost a frame is **[untested]**.

## 6. The open berth, and moving the main airlock

The game builds nothing forward of a ship's own docking port, and an airlock with a station at it cannot come out **[code]**. So in the open berth the ship is moored on the deck, 12 clear tiles from the corridor's end, with her airlock facing it and joined to nothing. Take the airlock out, build ahead, and fit it at the new front: up to 11 tiles further forward than it stood **[tested]**.

- **How she is held.** She docks as at any port, and in the same step the mod lets go of her airlock and holds her by two of the game's own mooring parts, one on each side **[tested]**. A mooring part is not an airlock by any of the game's tests, so it limits no building **[tested]**. No airlock is needed to stay there.
- **Everything the game asks is answered "docked".** The game treats a mooring as something a pilot does with an asteroid: no clearance, no bill, and full thrust casts off **[code]**. Here there is no UNMOOR button; leaving takes clearance, and that takes a paid bill. Jets and torch do nothing and the console says the clamps hold her, as when docked. Flight Plan says "SHIP HELD: UNDOCK FIRST" **[code]**. Nothing else that undoes a mooring lets her go **[tested]**.
- **The same charge,** once, and nothing more by a save and a load **[tested]**.
- **One ship at a time.** The open berth and the corridor's end are one berth: no other ship is offered either while one lies there **[tested]**.
- **Suits.** Crew go by the suit locks and over the deck to her airlock. The way is clear with every one of the 132 ships **[tested]**. Building from the bay, the counters and the zones work as at the corridor.
- **Computer ships** never use it: they are never sent to the drydock.
- **Changing over** means leaving and paying again. Moving between the two without leaving is not built.

**Which airlock comes out where:**

| Where | Rule |
|---|---|
| In the open berth | Any exterior airlock, the last one too **[tested]** |
| Anywhere else, in space too | Only while the ship has another exterior airlock fitted: "Target is the ship's last exterior airlock" **[tested]** |
| With something docked at it | Never, as in the game **[data]** |
| Fitting one | Anywhere the game's rules for a secondary allow |

It goes for uninstalling, dismantling and scrapping, eight jobs in all, and for primary and secondary alike.

- **Not up to code.** A ship with no exterior airlock gets no clearance to leave: "Undocking Denied - Not Up To Code. Departure clearance denied. Your ship is not up to code: no exterior airlock fitted. The hull counter at Huygens Drydock sells them." If she owes money she hears of that first. A clearance got before the airlock came out does not open the clamps **[tested]**. A primary or a secondary satisfies it.
- **With no airlock fitted** the game goes on naming the old one as her active port, or names none in a way its docking list cannot look up, and some skies are drawn about a ship's first airlock **[code]**. The port now reads as none **[tested]**, and those skies turn about the middle of the screen. She is held through a save and a load, with the player aboard or out on the deck **[tested]**.
- **A ship is never stranded.** The hull counter has two loose primaries and two secondaries at every restock.
- **A loose primary cannot be destroyed.** The game gives every part with a damage limit a way to break unless it is marked otherwise, and Quartermaster's loose primary was not marked: enough blows would have turned it to scrap. It is marked now, one from an old save too. Every blow, shot, fire and blast works by what it no longer has **[tested]**. It still wears, and fits however worn **[tested]**. It is 5 by 2 tiles, and Able Spacer's garbage furnace takes 3 by 3 **[tested]**. No job dismantles or scraps it **[tested]**. It can still be sold, left behind or thrown away.
- **Its price** is a fitted primary's, $78,944 by the list; in Quartermaster it was the secondary's, $39,472. A ship's worth is her parts' list prices times up to 2 for good rooms and 3 for a working ship, and brokers pay 0.8 of it **[code]**, so any bought part fitted gains in stock: a secondary costs about $62,000 here and can add some $95,000. A primary at the secondary's price would have added $189,000. At its own it costs $118,000 to $128,000, and gains in the proportion every part does.
- **From Quartermaster.** Until 0.6.3 this was Quartermaster's. The names are the same, so a loose primary in a save goes on working. Beside an older Quartermaster the part is made once, whichever goes first, and Torchship asks to go first **[tested]**.

The code: `Torch/Game/OpenBerth.cs` and `Torch/Game/Airlocks.cs`. The distance is `DockModel.Clear` and the line `open 12` in the plan.

## 7. Old equipment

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

## 8. What the counters sell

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
| Primary exterior airlock | 2 | $118,416 to $128,284 |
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
- **Both exterior airlocks,** so that a ship whose last one is lost can always leave. Stock has no loose primary **[data]**; section 6 has ours.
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

The tables are in `Torch/YardModel.cs`, the game side in `Torch/Game/Yards.cs`. Each is stock's supply kiosk with another sign, name, stock list and prices, defined as stock defines its Testudo kiosks **[data]** **[tested]**. Restock, trade, delivery and saving are the game's own. The whole list comes back once a day **[tested]**. The hull counter holds 1,161 pieces in 381 piles, the refit counter 288 in 239 **[tested]**; stock's Testudo kiosk at the mall holds about 1,150 **[data]**. Any trader that sells reactor parts can give a player who is one short of a reactor the missing piece **[code]**, and these can too.

## 9. Walls in fives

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

## 10. Hoses and splitters on the shelf

Found by this work. A shop's shelf, a crate and a locker take only what the game marks as solid **[data]**. Our loose hoses, splitters and vent targets were not marked, so every shop threw them away as it restocked: no hose was ever for sale, though the lists had them. Loose ones are marked now; fitted ones are walked over, as before **[tested]**. A loose one already in a save stays as it was until it is fitted and taken up again **[code]**.

## 11. The mod taken out

The level stays in the save as a record the game keeps for any ship. Our counters and the bay are parts the game no longer knows: it leaves them out, with what was in them, and says so in its log **[code]**. A loose primary airlock goes the same way: fit it first. The lift's stop goes. Leave the drydock before taking the mod out, the open berth above all **[untested]**.

## 12. Pictures and texts

`res/ItmTsKioskLangdonPhillips.png` and `res/ItmTsKioskTitanYards.png` are the signs, 80x16, with the stock kiosks' own relief. `res/ItmTsDeliveryBay.png` and `ItmTsDeliveryBayn.png` are a racking unit and its relief, 80x96, used twice. `res/ItmTsBridge.png` and `ItmTsBridgen.png` are a section of the corridor and its relief, 112x64, used three times. A new picture under the same name in `BepInEx/plugins/Torchship/` is used at the next start, without a build. The floors, lettering and arrows are stock's.

- **Huygens Drydock.** "A working berth off Cassini: buy it, stack it, bolt it on."
- **Delivery Bay.** "A floor-to-ceiling rack with a picker on rails, and rollers at the front. Hull parts bought here are racked in it, and a crew building on a ship in the berth takes them straight from it."
- **Langdon-Phillips Hull Counter.** "Hull by the pallet. Testudo's plate for people who pay for their own ships, Langdon-Phillips' for people who don't."
- **Titan Shipyards Refit Counter.** "Everything a torch or a set of jets needs, crated and in stock, so long as it was built by friends of Titan. Fitting it is your problem. Old equipment taken off your hands, any maker's, any state, at our price."

## 13. Play test, riskiest first

1. On a copy of a save, load. The log says "Huygens Drydock is open". Fly to Cassini, ask for a dock, and pick the open berth. Do both lines of the list read whole, and does the drydock say that you need suits? Dock. Does she end up on the deck, 12 tiles clear of the corridor, square to it, in one step with nothing seen twice or left behind?
2. Moored there: is there no UNMOOR button on any page? Try the jets, the torch, Flight Plan and Ad Aspera's autopilot. Does nothing move, and does the console say why?
3. Go out by a suit lock, to her airlock and in. Uninstall the primary (seal off the room first). Build walls and floors ahead of where it stood. Ask to leave: are you told that she is not up to code? Fit the primary at the new front, ask again, leave, and dock at Cassini by it.
4. Save and load in the open berth: with the airlock in, with it out, from aboard and from the deck. Is she in the same place each time, and the deck under her?
5. In space with a secondary fitted, take the primary out and fit it again. Without one, is the refusal clear? If a loose primary from Quartermaster is in the save, does it still fit?
6. Dock again, at the corridor this time. Does the ship line up and dock, with nothing overlapping?
7. Look at the deck and the corridor. Is the deck under the ship, the crew and loose things, lit, its lane running to the airlock? Is anything of it showing inside the ship? Do the corridor's walls look lit like the walls beside them, with no gap or seam at the lock, between sections or at the port? Do crew walk through it to the ship, on it and not under it?
8. Save in the berth and load. Undock, and dock again, if you can with another ship too. Is the deck in its place each time, and only one of it?
9. Walk in. Is there air, light and warmth? Is everything drawn in its place, and does the pause on arrival stay as short as at Cassini? Does the game run as smoothly, with the whole deck in view too?
10. Suit up and go out by each suit lock, round the ship and to a far corner. Do crew walk, not float? Try to send somebody without a suit.
11. Order a wall and a floor on the ship, then a wall outwards from her hull over the deck. Does a crew member fetch them from the bay, with no hauling first? Undock: does the new wall come with you?
12. Put a crate down in the middle of the deck. Leave and come back: is it there? Put one where the ship lies, by the lift, and ask for the berth: is the refusal clear?
13. Buy 20 walls and 20 floors at the hull counter. They are in the bay. Open both racking units: does the whole window fit on your screen? Then buy the whole shelf: how long does the game stop?
14. Save there, load, and look again: bay, floor, counters, bill.
15. Buy a reactor core piece and a Cob. They stand in Deliveries, inside the edge.
16. Take something off your ship, drop it in Trade-in, and sell it at the refit counter. Does the window list it, and pay an eighth of its worth?
17. Try to undock without paying. Then pay at the fuel kiosk: is the berth charge on a line of its own, and does the kiosk's name fit?
18. Leave, and come back a day later: what you left is there, the shelves are full, and the charge is asked again.
19. Take the lift to Cassini and to Titan Shipyards and back. Leave a crew member behind on another level and call them.
20. Do the racking, the zones' edges, the keep-clear strips and the signs read? Titan Shipyards itself is as it always was.
21. Pick up a pile of five walls, drag it, put it down, and fit one from it: four are left.
22. Look at any other supply kiosk over a few days: hoses and splitters are on sale.

## 14. The transponder service, at every drydock

**The author:** "I'd also consider allowing movement of your transponder. Harbour control can disable the security lock on it. There is a stiff fine for switching your transponder, and harbour control will deny departure requests if you have done so." The fine: "15000".

In stock, taking a transponder out breaks it four times in five, and only the port authority can mend one **[data]**. So nobody refitting a ship can move it.

- **Asking.** On the radio page where one asks to undock, a ship berthed at a drydock has one more line: "Request transponder release". Harbour control takes the lock off and notes her ID. It costs nothing **[tested]**.
- **Then** hers comes out whole every time, by crew or player, and fits anywhere aboard **[tested]** for the coming out, **[code]** for the fitting. It keeps her ID. Another ship's, fitted there, still breaks by stock's chances **[code]**.
- **Leaving.** She needs a whole one fitted, with her own ID. Without one she is refused and told so. Being switched off is the pilot's affair, as in stock **[code]**.
- **Another ship's fitted** when she asks to leave: refused, and $15,000 on her bill with the port, once for each switch. She is cleared when it is paid and her own is back. A pilot with a free pass on docking fees still pays it **[tested]**.
- **A clearance got before taking it out** is void at the clamps **[tested]**.
- **Lost or broken.** "Buy new transponder" is offered whenever none of hers is fitted and whole. It is $29,000, the game's list price, on the bill, and it lies in Deliveries, already set to her ID. It is not sold while hers is lying about aboard, in the yard or in somebody's pocket. One sold to a counter counts as gone **[tested]**. So only an unpaid bill can hold a ship, as in stock.
- **A ship that never asks** is treated as the game treats her, whatever she has fitted **[tested]**. Once she leaves, the lock is on again **[tested]**.

The rule and the words are in `Torch/TransponderModel.cs`, the game side in `Torch/Game/Transponders.cs`. The marks are two conditions on the ship's own record, which the game saves **[code]**.

To try in play: ask for the release, let a crew member take it out and fit it elsewhere, and leave. Do the two new lines fit the radio page, and does the button to take it out show no other warning?

## 15. Crane Three Drydock, on the ground at Port Yangshan (in play since 0.26.0)

A small civilian yard on Mars, a level of Port Yangshan (`MTRS|Drydock`), with a crew floor: two bedrooms of two bunks, each with a washroom of its own, a mess and a room with two terminals. The layout is the author's, the second they drew (RC2), approved 29 December 2026. It is `ships/mars-drydock.plan`; move nothing in it without asking. Asked on 29 December 2026 whether to install it with the game's own signs, a $3,500 berth charge and the jet prices below, the author said "Yes". So it is in play since 0.26.0. A yard still being drawn has `DockModel.InPlay` false and leaves nothing in anybody's game; the tests keep that true with this one standing in **[tested]**.

"Crane Three Drydock" is the author's name for it for now, and stands in one place, `DockModel.Mars.Name`. The docking list says "Crane Three corridor" and "Crane Three open berth": with the whole name the two would read the same where that list runs to two columns.

**The author:** "Smaller hull capacity, but comes with amenities like a pressurised station area with bunks, sinks, toilets for crews to use during the refit period." "It has a larger military yard, but this is a civilian one." "Choice is whether or not you dock with airlock mated or across vacuum. Main point of these bays is to build out your ship, let's not take away from that primary goal." Of the first layout: "Okay, RC1 looks good to me." Of the second, which replaced it the same day: "Tweaked the bathroom transition. Otherwise 100%". Of the equipment room, too hot in the first: "Why is the heater running non-stop? Link it to a thermostat." To the yard being a train stop from Tharsis Landing: "Yes." Of dollies: "No, you'd just steal the dolly. Bring your own or buy one."

### Still open, the author's to settle

- A food kiosk. No place is kept for one: a heater stands where the first layout left it.
- Whether meals come with the berth charge.
- Whether $250 an hour is right (Fees, below).
- A style of its own for signs and counters. Until then both counters bear the game's own supply kiosk's name and sign, as the author approved.
- Oxygen: nothing in the yard makes any (Air, below).
- Whether to move the heater of a Huygens somebody has already been to (Heat, below).

### Fees

The author, on being told of the berth charge: "Yes, but how much does this berth charge per hour? It's a luxury berth, with overnight crew accommodation."

- **$3,500 on docking,** as at Huygens (section 3), and **$250 an hour** (`DockModel.HourlyCharge`, our figure, not yet the author's). Huygens has no crew floor and no hourly charge of its own. A night of eight hours is $2,000, a day of 24 hours $6,000.
- **Said before you commit,** in the docking list ("Crane Three corridor, $3,500+$250/h") and in the yard's answer: "The berth charge is $3,500 and $250 an hour, on top of Port Yangshan's docking fees." **[tested]**
- **In the books** it is one of the game's own repeating lines, "Crane Three Drydock Facilities Fee (/hr): berth and crew quarters". The first hour falls due on docking, the next ones as the clock's hour turns. Each is owed to Port Yangshan, so the fuel kiosk takes it and she is held until it is paid **[tested]**.
- **Every hour counts,** in play and in skipped time **[tested]**. The game's own dockage does not: it bills the first hour, and after that only the whole hours of a skip, never one that passes in play **[code, tested]**. That is left as it is.
- **It stops** when she undocks. It also stops at the next hour if she has been sold, lost or destroyed where she lies. What fell due before stays owed. A save and a load, twice over, bill nothing again and start no second line, and neither does the game counting a docking twice **[tested]**. A refused ship never gets one **[tested]**.
- **With the mod taken out** it would stop as she undocks all the same: the game ends an hourly charge by the words "Facilities Fee (/hr)", and they are in ours **[code]**.

### The place

- **The train.** The Transit Kiosk in the loading hall is a stop of Port Yangshan's train, reached from Tharsis Landing and from nowhere else **[tested]**. The yard stands on open ground, level with the port, so there is no lift to it. People in Heifei District take the lift to Tharsis Landing first. Crew left behind at Tharsis Landing or the yard find their way to the other **[tested]**. Crew left in Heifei District do not: the game looks one ride ahead only, between its own stops too **[code]**. Computer characters are kept off it, as at Huygens **[tested]**.
- **Where riders arrive** is half on the wall, at 43,21 of the plan. It does no harm: the game starts a walk from the nearest floor **[code]**, and two of its own ports have a kiosk like that **[data]**.
- **Able Spacer's parts.** The suit locker and the tool rack in the reception are Able Spacer's. Without that mod the game leaves them out and goes on **[code]**.
- **Weight** is 0.373 g aboard and on the level, at the corridor and in the open berth **[tested]**. The game stops people and loose goods on tiles without floor from falling away only on a ship it calls grounded, and it does not call a docked one that. `Drydock.Grounded` does, for all ships joined to a yard on the ground **[tested]**.
- **Hauling.** What a person carries or drags counts by weight, themselves and their suit included: about 268, 349 and 509 kg on Mars are the game's three steps, the last a crawl at a twentieth of the pace, not a stop **[code]**. A liquid helium tank is 1,500 kg, a reactor core piece 417, a pile of five Testudo walls 125 **[data]**.
- **Air outside** is 0.61 kPa, or 0.75 with Ad Aspera's `RealHeights` **[tested]**. The game calls anything under 3.04 kPa airless, so suits, locks and doors work as in space, and oxygen extractors idle **[code]**.
- **The ground** is the game's own regolith, 25 pieces edge to edge under the pad and round it. Crew walk on both, goods can be put down, hull can be ordered beside the ship and, her airlock out, ahead of her **[tested]**.
- **Goods** bought at Port Yangshan, Heifei District or the yard can be sent to a ship berthed here **[tested]**. Deliveries has 56 free tiles, Trade-in 16.
- **What fits:** 127 of stock's 132 ships at the corridor, the same five short as at Huygens; all 132 in the open berth **[tested]**. The pad is 71 tiles wide and 104 deep. It takes ships up to Ceresmax (section 2).
- **Crew off duty** look for bunks, toilets, screens and seats on every ship joined to theirs, and find these from both berths **[tested]** for the finding. They go only if they have shore leave, which new hires do not, and from the open berth only in a suit **[code]**. For ordinary hunger the game looks aboard one's own ship alone, so the mess fridge is not used by itself **[code]**.

### Heat

How these figures were got: the station was laid out from its ship file outside the game, and the game's own rooms, vents, heaters, cooler, thermostats, scrubber, breathing and pressure check were run on it a second at a time, with Ad Aspera 0.23.0's own hooks at its standard settings. Two days of unbroken play, all doors shut, from 24 C. **[run]** below means that; it is not one of the repo's tests, and nobody has seen it in play.

- **A heater obeys the thermostat it is linked to, and a thermostat reads the room it hangs in, no other [code, run].** So a heater in a small closed room, on a thermostat in a larger one that never gets warm, never stops. `tools/station-plan.py check` refuses a plan with a heater whose thermostat hangs in another room.
- **People and equipment give no heat to a station's rooms [code].** What is left is the heaters, the cooler, the sun, and the hull losing heat.
- **A full canister** of the kind in both equipment rooms bears 45,792 kPa there, which it passes at about 51 C. Then the game damages it until it bursts, with splinters.
- Only time played there counts: skipped time does not cool a station, and each arrival sets the air back to 24 C, though not the walls **[code]**.

| Crane Three after | Hall | Reception | Common area | Bedrooms | Their washrooms | Terminals | Equipment room |
|---|---|---|---|---|---|---|---|
| 6 hours | 23 C | 21 C | 23 C | 20 to 21 C | 20 C | 21 C | 21 C |
| 1 day | 23 C | 21 C | 23 C | 17 to 19 C | 16 to 18 C | 21 C | 21 C |
| 2 days | 23 C | 20 C | 23 C | 17 to 18 C | 16 to 17 C | 21 C | 21 C |

- That is with no sun **[run]**. With the sun overhead for the whole two days every room stays between 22 and 25 C **[run]**.
- Its canisters reach 41,535 kPa in the first case and 41,958 in the second, about 3,800 under what they bear **[run]**.
- The hall's heater works a quarter of the time, the common area's two fifths, the cooler not at all **[run]**.
- The equipment room takes its air and its warmth from the passage, through the vent beside its locked door. The vent stands on the door's end piece, not on a plain wall, and works there as anywhere **[run]**.
- **The first layout** had its one heater in the equipment room. That room reached 103 C, both canisters burst after 7 hours, and the hall fell to -9 C in two days **[run]**.

**Huygens.** As first made it has the same fault: its plant room's heater was on the thermostat in the hall. The room reaches 61 C and both canisters burst after 8.6 hours, while the hall holds 23 C on the heat that leaks out **[run]**. Since 0.26.2 the plan has that one heater out in the hall, in the corner by the plant room's door, on the same thermostat, as the author has it at Crane Three. The hall then holds 23 C, the plant room 20, the canisters 41,530 kPa, and the heater works 44% of the time **[run]**. (A thermostat of the plant room's own, with the heater left in there, saves the canisters but lets the hall fall to 5 C in two days **[run]**.) A Huygens nobody has been to gets this when a save is loaded (below); one that somebody has been to keeps its heater where it was, and nothing is built for that.

### Plans in old saves

A save keeps the parts a level was made from, visited or not, so a changed plan would never reach a save that already has the level. Since 0.26.2, once each time a save is loaded, a drydock nobody has ever been to gets today's plan: parts, links, rooms, zones and docking port. It stays the same ship to the game, with its registration, owner, orbit, radio and the ways there **[tested]**. The game builds a level from that record only when somebody first comes, so nothing has to be taken down **[code]**.

It is left alone, whole, if any of these is so **[tested]**, each on its own:

- the game has ever noted a visit, or has ever built it, or it stands built now;
- the player is on it, or anybody or anything is, or a part of it has a saved state of its own;
- a ship is docked there, by either one's record, or one has clearance to come;
- its record is already the same as today's plan. So a second load changes nothing.

### Air

With the common area, reception and hall joined by vents the scrubber reaches all of them. **[run]**, over two days, doors shut:

| Who | CO2 | Oxygen, from 22.0 kPa |
|---|---|---|
| Three, two in a bedroom and one in the common area | settles at 0.28 to 0.32 kPa | 21.3 after 12 hours, 20.9 after a day, 19.9 after two |
| Eight in the common area, for a day | settles at 0.28 to 0.29 kPa | 21.0 after 8 hours, 19.4 after a day |

- CO2 starts to do harm over 1.2 kPa, and oxygen falls short under 18 **[code]**. Three people use about 1 kPa of oxygen a day.
- **Nothing makes new oxygen** but the locks, for themselves: the scrubber takes CO2 out and puts nothing back. Each arrival by train or ship sets every room back to fresh air **[code]**. Huygens is no different.
- **The locks take nothing from the hall while their canisters last.** They fill from their own. But the pumps also run while the outer door is open, so the suit lock's nitrogen lasts about 20 to 28 trips out and back, and its oxygen 40 to 80. After that each trip takes about 8% of the hall's air. Huygens' locks are the same.

### Terminals and charger

- **The two terminals** have power and stay on **[run]**. The game offers there what it offers at a terminal aboard one's own ship: studying Software Engineering, two at a time, spicy media, and looking things up or breaking into records for a story that asks for it. Three stories want a terminal on one station or in one place, K-Leg among them, and do not offer themselves here. San Diego's shop terminals ask for a mark ours have not got **[data]**.
- **The charger in the reception** takes eight suit batteries and fills them from the station's power: one near empty, 0.1 of 0.82 kWh, is half full after 10 minutes and 0.80 after an hour **[run]**.

### What the counters sell

No Nue Pro since the author's word of 29 December 2026: "Nue Pro's are not common gear." It is a rare find elsewhere (`AVAILABILITY.md`).

Goods without a side, by makers Titan does not deal with: Obuya and Tsukuyo. Nothing of the ring reactor: see `RING.md`. Nothing by Great Gong, which stays at its own kiosk, nor by Halcyon-Reyes, Osei-Brandt or Langdon-Phillips. New goods cost what they cost at Huygens **[tested]**. The refit counter buys old equipment at an eighth of its worth.

| Hull counter | Count | Paid for one |
|---|---|---|
| Wall, Testudo "55 Series" | 80 | $77 to $83 |
| Floor, Testudo "96 Series" | 200 | $27 to $29 |
| Conduit | 100 | $120 to $130 |
| Four Minsheng "和平 Series" walls, each | 20 | $77 to $83 |
| Seven Minsheng "Inheritance" floors, each | 20 | $83 to $89 |
| Eight other Minsheng floors, each | 10 | $83 to $89 |
| Four Minsheng "Coalition Dawn" floors, each | 5 | $83 to $89 |
| Two Minsheng "Forest 森林" floors, each | 10 | $548 to $593 |
| Door | 6 | $4,005 to $4,339 |
| Access hatch | 2 | $803 to $869 |
| Primary exterior airlock | 1 | $118,416 to $128,284 |
| Secondary exterior airlock | 1 | $59,208 to $64,142 |
| Window wall, two kinds, each | 10 | $495 to $536 |
| Whipple framework | 20 | $132 to $143 |
| Holden hull patch | 20 | $23 to $24 |
| Temporary blister seal | 10 | $119 to $128 |
| Air vent | 10 | $503 to $544 |
| Auto air vent | 3 | $3,503 to $3,794 |
| Power vent | 3 | $2,258 to $2,446 |
| Air pump | 2 | $3,075 to $3,331 |
| O2 alarm, CO2 alarm, thermostat, each | 2 | as at Huygens |
| White ceiling light, white wall light, power switch, each | 10 | as at Huygens |
| Signal box | 5 | $100 to $108 |
| Dolly, Testudo SuperHandy | 2 | $5,022 to $5,441 |
| Dolly, Testudo HyperHandy | 1 | $50,220 to $54,405 |

Both dollies are the game's own, so they need no other mod. No trader in the game sells the HyperHandy **[data]**.

| Refit counter | Count | Paid for one |
|---|---|---|
| Jiko jet | 8 | $6,000 to $6,500 |
| Nue jet | 4 | $28,500 to $30,875 |
| Heater Module | 2 | $15,000 to $16,250 |
| Kiln heater | 2 | $16,500 to $17,875 |
| Orochi heater | 1 | $63,000 to $68,250 |
| Kang intake | 4 | $2,538 to $2,750 |
| Miura Hydra intake | 1 | $48,399 to $52,432 |
| Nitrogen canister | 4 | $615 to $666 |
| Nitrogen tanks 1x2 and 1x3, each | 2 | as at Huygens |
| Nitrogen tanks 2x2, 3x5 and 4x4, each | 1 | as at Huygens |
| Cross coupler, bar coupler, three blue hoses, each | 4 | as at Huygens |
| Splitter, switching connector, pressure valve, each | 2 | as at Huygens |
| Wall coolers, small, standard and large | 2, 4, 2 | as at Huygens |
| Radiators, 450 K, 3, 5 and 7 wide | 2, 4, 2 | as at Huygens |
| Radiators, 550 K, each width | 1 | as at Huygens |
| Radiator pump | 4 | $1,500 to $1,625 |
| Ship battery | 2 | $3,935 to $4,262 |
| Conduit | 40 | $120 to $130 |
| Power switch | 4 | $100 to $108 |

`RING.md` has the ring's parts sold at Tharsis Landing's faction kiosk only, by the author's word of 28 December 2026. The spares and the deuterium tank here follow the list drawn up for this yard; one of the two has to give.
