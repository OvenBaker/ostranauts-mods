# The electrojets, the peroxide jet, and the stock Chimera

Working notes for Torchship 0.14.0. The peroxide intake, whose hot gas these jets can burn, is in [PEROXIDE.md](PEROXIDE.md) section 13. The spec is the vault's page on what is in the bottle ("Take 3") and its thruster page ("The electrojet family"); where they differ from this, this is what was built.

Marks: **[code]** read in the game's code (decompiled 1.1.0.13), or Ad Aspera's where it says so. **[data]** read in the game's data. **[tested]** what our code does, tested outside the game. **[untested]** needs a running game.

Test build, not installed. The pictures are plain stand-ins, but for the peroxide jet's, which are the ones approved for 0.13.0.

## 1. Who decided what

**The author:**

- "I think like RCS, we need a family of parts. Yes, chimera needs to come down. It can go to 1.35; it's still notably better than plain cold gas." It is "the bottom tier of electrojet and works with normal gas feeds" (23 Dec).
- The electrojet is "the general upgrade to cold gas when the power is there" (20 Dec).

- "Normal intakes for the input gases, then heater units, then the hot exhaust. Like reactors, you need heaters to RCS ratios or you get limited thrust." There is "a compact combination intake and heater option", an "engine room with a row of heaters next to each other", and "an option like the chimera for RCS with the heater integrated so it doesn't consume slots" (24 Dec).
- **One model for all heat** (24 Dec): "Not enough heater? You're pushing cold gas. Heater warms what it can and if you exceed capacity then you get a cooler stream. Direct ratio. Some jet could include a primary OR second stage heater. Marginal additional boost if gas arrives preheated. HTP decomposes into hot gas. Perhaps we should just fold it into this as specific intake + heater combination. The gas is hot like any other."
- **The peroxide jet stays, as one of these** (24 Dec): "our HTP thrusters can become an option in our hot gas line."
- **One simple rule** (24 Dec): "I don't think the jets themselves need max heat ratings. It's a complication that doesn't add anything interesting. Same with punishing sideways thrust at same time as forward. Yes, it's more mass through, but it's confusing." So no jet has a highest factor, and the heat does not depend on how the ship is flown.

**Ours:** everything else, every other figure below included.

## 2. The table

One line for each part, in `Torch/ElectrojetModel.cs`. **Ours are samples**: the author will choose the parts and their makers, and they take these lines' places. Every figure is a placeholder but the Chimera's 1.35 and the peroxide jet's strength.

| Head | Key | Tiles of | Strength | Its own heater's factor | For, kW | Takes hot gas | kg | $ | Shop chance |
|---|---|---|---|---|---|---|---|---|---|
| Chimera, stock | `RCSCluster04` | itself, 3x3 corner | 1.25 | **1.35** | 228 | no | 16.5 (stock) | 5,500 (stock 12,370) | stock |
| Compact | `ElectrojetCompact` | S-Lift, 1x3 | 0.5 | 1.5 | 139 | yes | 25 | 6,500 | 0.5, two |
| Standard | `ElectrojetStd` | CL-03, 2x3 | 1 | 1.5 | 277 | yes | 60 | 14,500 | 0.4, two |
| Large | `ElectrojetLarge` | CL-03, one wider, 3x3 | 1.5 | 1.75 | 686 | yes | 110 | 27,000 | 0.15, one |
| Fed | `ElectrojetFed` | Washburne, 1x3 | 1 | none | - | yes | 20 | 4,000 | 0.4, two |
| Peroxide | `PeroxideJet` | CL-03, 2x3 | 1 | none | - | yes | 50 | 8,140 | 0.25, two |

The kilowatts are worked out from the factor, at full thrust on one axis. The peroxide jet's valves need no power, as in 0.13.0, so it is never off and cannot be switched off.

| Heater | Key | Tiles | Rating, kW into gas | Enough for how many Fed heads | Into its room, kW | kg | $ | Shop chance |
|---|---|---|---|---|---|---|---|---|
| Gas Heater | `ElectrojetHeater` | 1x2 of floor | 700 | 2 | 0.7 | 35 | 6,000 | 0.4, two |
| Large Gas Heater | `ElectrojetHeaterLarge` | 2x2 of floor | 1,400 | 4 | 1.4 | 60 | 11,000 | 0.25, one |
| Heating Intake | `ElectrojetIntake` | the Kang's | 350 | 1 | 0.35 | 45 | 6,500 | 0.3, one |

On one axis it draws its rating and the room's share over, or less if the jets need less.

**To add or change one:**

1. Its line. A head: key, stock part whose tiles it takes, name, description, strength, the factor its own heater gives (1 for none), whether it takes hot gas, kg, $, chance, how many. Then only if wanted: `wider`, for tiles wider than the CL-03; `socket`, where power comes in, "x,y" in pixels from its middle, if the picture shows it elsewhere than the stock part has it; `wired: false`, for one that needs no power for its valves. A heater: key, stock part whose work and jobs it takes, name, description, tiles wide and deep, capacity, share into the room, kg, $, chance, how many. With 0 and 0 for its tiles it takes the stock intake's and is an intake too.
2. Six pictures in `res/`, `ItmTs<key>` with nothing, `Dmg`, `Loose`, `DmgLoose`, `n` and `Loosen`, and their entries in the art manifest.

Nothing else: jobs, conditions, work, toughness, valve power, texts, shops and scrap follow, and the parts tests read the table [tested]. The stock parts it knows are the four jets, the Kang and the Hydra. No sample takes the Chimera's or the Hydra's tiles; both were tried once and the parts came out right. Keys must not be changed once a save has the part in it.

- **Heat and factor:** factor = square root of (1 + heat / 305 kJ for each kilogram). 305 is 1.04 kJ/kg K x 293 K. It is in one place (`Torch/JetStream.cs`), so a changed line moves the power, the texts and the panel [tested].
- **Work, toughness and valve power** are the stock part's, and half as much again for the Large, which is half as wide again.
- **Full thrust** is a full order on one axis, 0.728 kg/s for each unit of strength. The game adds the size of a forward, a sideways and a turning order [code], so all three at once burn three times the gas, and take three times the heat.
- **Electricity for each kilogram of gas:** 0.070 kWh at 1.35, 0.106 at 1.5, 0.132 at 1.6, 0.175 at 1.75. A full 81 kWh battery, less the tenth it keeps, heats 1,047, 689, 552 or 417 kg. A stock canister holds about 375 kg of nitrogen.
- **Shops.** A head is sold wherever the stock jet whose tiles it takes is, and the heaters wherever a head with none of its own is. Damaged ones at K-Leg's Scrap Kiosk at a fifth of the chance [tested].

## 3. The parts

Made in `Torch/Game/ElectrojetParts.cs`, five forms for each line (four for the peroxide jet, which is never off), in one batch with the tanks and fittings. If any of it cannot be made none of it is added, the Chimera is left stock, and the log says why.

- Each has its stock part's tile lists, jobs, sockets and switching by power, under a mark of its own [tested]. The Large has the CL-03's lists with one more column like the first, is worked from the middle inside, and takes its power in at the bottom middle [tested; how it goes in on a real wall untested].
- To the game a head is a jet at factor 1. Only our code makes it hot.
- **A heater unit** has the Kang's work and jobs, but is no intake to the game and has no place for a canister. It stands on floor alone, needs no wall, and takes its power at its front left tile [tested; how a row of them stands on a real deck untested]. The heating intake is an intake like any other.
- No stock job takes one for a part of its own [tested].

**The Chimera** is a stock part and changes for everyone. When the data loads its factor, price and description are changed in memory, on all five forms. A save keeps each fitted part's own figures [code], so ours are put in when a Chimera is read, and the game's own 2.0 and $12,370 are written back when it is saved, on the part and in the ship's own sum [tested]. So with the mod off it is the stock part again, and a ship built before the mod gets the new one.

## 4. Power

**What the game does with a draw of hundreds of kilowatts for a part of a second** [code]:

- **Nothing limits it.** A conduit has no rating and a battery no greatest rate. `Powered.GatherPower` takes the kilowatt-hours asked for in one go: from producers first, out of what they hold, then from batteries, the fullest first.
- **A battery does empty,** right down to nothing.
- **A part that comes up short is switched off** by the game's own `UsePower`. A jet that is off does not fire at all, so that routine cannot be used for the heater. It would also put the whole draw into the room as heat, by Ad Aspera's rule.
- **A running stock reactor** holds 34 million kWh and is filled again each time it runs. Heaters on its network are free.
- **An RTG** holds one second of its 15 kW, so alone it never heats anything.
- **Ad Aspera's battery heat follows,** since it watches the charge: 5% of what goes through ends up in the casing. It leaves out changes of more than 5% of the battery's capacity a second, which is 14.6 MW for the 81 kWh battery and 3.6 MW for the 20 kWh one. A battery it has cut out for heat gives the heaters nothing.

**What we built** (`Torch/Game/Electrojets.cs`) [tested in the game's own power code]:

- Each burn is paid for by the heat that goes into its gas, straight through `GatherPower`. Nothing is drawn between burns but the valves' few watts.
- **The heaters leave a battery's last tenth alone.** Otherwise a burn would put out the valves, the intakes and the lights, and the jets with them.
- **A burn whose power is not all there fires cold,** at factor 1.0. It never fails to fire for that.
- With the network quite dead the valves have no power either, and the head is off, as every stock jet and intake is [code].
- The battery's own load readout shows the burn as an average over its last ten seconds, as it does for everything [code; what we tell it is tested].

## 5. One stream of hot gas

All heat is counted in kilojoules for a kilogram of gas, whatever it comes from (`Torch/JetStream.cs`) [all of it tested as sums, and in the game's own flying code].

1. **The jets that take hot gas share one stream.** Every other jet, the stock ones and the Chimera, burns ordinary gas as it comes.
2. **How hot it is depends only on what is fitted and working,** reckoned at full thrust on one axis. It is the same for a gentle order and on two or three axes, so the console's figure is what the jets do. The harder burn takes more gas, peroxide and power, in proportion.
3. **Peroxide first,** strength 2 for each working intake. It brings the heat of factor 1.8 and draws no heating power. **To burn ordinary gas only, switch the intake off:** "Switch Off" on its menu, or a wall switch linked to it [tested as sums and marks; the menu untested]. Ordinary gas makes up the rest, and heat and mass add up: with half of each the stream is at 1.46.
4. **The ship's heaters** come next, their kilowatts against what the jets for hot gas need: 346 kW for each unit of strength, which brings cold gas to 1.6. **1.6 is the most they give** (`JetStream.Heated`), however many there are. With no limit on the jets something has to say what enough is, or one Fed jet on a Large Gas Heater would get 2.7.
5. **A jet with a heater of its own** gives its own factor, or 1.1 times the stream's if that is more (`JetStream.Second`), and its heater pays for what that adds. On gas at 1.6 a Standard gives 1.76, on peroxide 1.98. The tenth is ours, for the author to judge, from "Marginal additional boost if gas arrives preheated". Adding the heats in full would give 2.0 and more.

- **Heat is paid for as it is used.** Three axes draw three times the power, and more than the label on a heater says. If it is not there the burn is cold.

| Working aboard, four Fed heads | They give |
|---|---|
| nothing | 1.0 |
| 700 kW | 1.33 |
| 1,050 kW | 1.47 |
| 1,400 kW or more | 1.6 |
| one peroxide intake | 1.46 |
| one peroxide intake and 700 kW | 1.6 |
| two peroxide intakes | 1.8 |

- **On peroxide alone** the ship has the strength its intakes can feed, 2 each, however many jets it has.
- **The mean factor.** The game takes the plain mean over a ship's jets, whatever their strengths [code]. That gives some of a hot jet's heat to a stronger cold one beside it. **On a ship with a head of ours that is on, the mean is taken by strength,** so each jet gives its own thrust and no other's [tested beside CL-03s and Washburnes, hot, half hot and cold].
- **Any other ship keeps the game's plain mean,** one with only stock Chimeras too [tested]. That is on purpose: the Chimera is a stock part, and a ship with nothing of ours should fly by the game's rule. So the first electrojet on a ship with mixed stock jets also puts those at their own thrust: an S-Lift with a CL-03 goes from 3.09 to 3.19.
- **Carbon dioxide and nitrogen are one gas here,** as they are to the game's jets.

## 6. The heaters

- **The heater units that are on and have power make one rating for the ship,** wherever they stand and whatever they are joined to. No link to a jet or an intake is needed, and gas from any intake is heated. The draw is shared among them by rating.
- **When they are on.** Once a second each heater, in a jet or not, is looked at. A cold one comes on when there is power for **five seconds of all of them** at full thrust on cold gas; a hot one stays on while there is one second's worth. One that cannot pay for a burn is cold at once, and the others carry on. The gap keeps the console from flickering: in a minute's burn on a failing battery each head changes over once [tested].
- **Why not in a straight line.** The energy in a kilogram of exhaust goes with the square of its speed. Half the heat in a straight line would give 1.3 and throw away part of what was paid for; this way it gives 1.334. 60 random ships, worked back from what they got, drew the heat in their gas and no more [tested].
- **A thousandth on top** goes into each heater's room (placeholder, one figure in each heater's line; why so little is in section 10). Heat from a long step, on a plotted course or a skip, is shared between the air and the walls as it would have been had it come evenly, so the room ends up as warm as in real time, and never hotter [tested with Ad Aspera's own room sums, steps of 0.1 to 300 s].
- The heating intake is an ordinary intake for one canister, with a small heater that counts like any other.

## 7. A plotted course, and fast-forward

A course flown on RCS has its thrust worked out when it is plotted, and the game then takes the propellant step by step, however long the steps [code].

- **One rule:** each step pays for the heat in the gas it burnt, with the heaters that were hot when the course was plotted, and no others. Peroxide goes as it would in a burn.
- **If the heat cannot be had,** the extra gas a cooler jet would have needed is taken for that step, and the course ends with the game's own alarm. That goes for a heater without power and for peroxide that has run out. So there is no free thrust, at any speed of time [tested with steps of 0.1 to 68 s].
- Jets that were cold when it was plotted stay cold for it and pay nothing.
- A course read from a save does not say which were hot, so all are charged as hot as the heaters that are on can make them.
- A heater fitted on the way changes nothing; one switched off ends the course at its next step [tested].
- **Peroxide with too few kilograms for the whole course** ends it where the peroxide runs out: a plotted course knows one mean factor [code]. The delta-v on the console counts both parts of the way.
- A course with the reactor running flies on the torch and uses no jet propellant.

## 8. Computer pilots

They never look at a battery. **On a ship one of them flies the Chimera is always hot, at 1.35, and free; no other heater works.** A ship the player owns, or is aboard, goes by its power. A ship held only as a record has our heads cold, and counts any peroxide in kilograms like gas; what it used comes out of both when it is loaded [tested].

| Ship | Mass, dry / wet | Chimeras | Delta-v, full tanks: stock | Now | If yours and without power |
|---|---|---|---|---|---|
| Volatile Blue | 4,592 / 4,592 kg | 10 | 25.7 km/s | 17.3 | 12.8 |
| Yoke | 20,742 / 20,742 kg | 6 | 152 km/s | 102 | 76 |
| Station Tug | 4,618 / 4,618 kg | 2 | 76.6 km/s | 51.7 | 38.3 |
| Tombolo 3 | 20,693 / 26,507 kg | 2, with 4 CL-03 | 8.5 km/s | 7.3 | 6.6 |
| Sat Miura | 3,434 / 3,434 kg | 4 | 34.3 km/s | 23.2 | 17.2 |

Worked out from the game's own formula at the dry mass, which has the jets' gas in it. Acceleration falls in the same proportion: by a third, or 14% for the Tombolo 3. The game's test for a pilot low on propellant is a quarter of a load, or less delta-v than four times its cruising speed [code]. With the new factor a full load is far above that on every one; only the Tombolo 3 turns back a little sooner, at 30% of a load where it was 26%. A computer pilot's refuelling is free [code].

**If you own one:** the Volatile Blue's two batteries heat all its gas. The Station Tug's one battery heats about half. The Yoke's two heat about a tenth. **The Sat Miura has four RTGs and no battery, so its Chimeras are always cold** until one is fitted.

## 9. Info panel

- **Heat**, on every jet of the family and the Chimera: what it gets out of a kilogram now, on any order. "1.60 times plain gas", "1.47 times plain gas: too few heaters", "1.33 times plain gas: 1 heater off", "1.46 times plain gas: too little hot gas" for one on peroxide with ordinary gas in it, or "cold" and why.
- **Heater**, on a gas heater: hot, or cold and why: not enough power, no jet aboard takes hot gas, a computer pilot has the ship.
- **Ship's heaters**, on a heater: what all those that are on are rated for, and what the jets that take hot gas need, "1,050 kW for jets of 1,384 kW".
- **Last burn**, on a gas heater: what it drew the last time the jets fired, or "none yet".
- **Feeding**, on a peroxide intake: "2 jets, before ordinary gas", or why nothing: "switched off", "no power", "tank empty". Its help text says how to stop it. With only stock jets aboard: "nothing: no jet aboard takes hot gas".
- **The nav console's reserves panel** says "jet heat 75%" under the ship's power: how hot the gas of the jets that take hot gas is, wherever the heat comes from. **100% is what enough gas heaters give.** Rounded down, so 100% is enough. "jet heat 75%, 1 heater off" when a fitted unit is broken, switched off or short of power. A ship with no such jet has no such line [the words tested; how they sit on the panel untested].
- It is not always 100% when all is well: Standards alone on their own heaters show 80%, Large ones 132%, Fed ones on peroxide 143%.

## 10. Does the family make sense

Push at full thrust on one axis, an S-Lift's being 1, each on its own heater; the CL-03 beside them.

| Head | Push | For each tile of hull | For each $1,000 | Gas for the same push, a CL-03's being 1 |
|---|---|---|---|---|
| CL-03 | 2.19 | 1.1 | 0.27 | 1 |
| Chimera | 1.69 | 0.56 | 0.31 | 0.93 |
| Compact | 0.75 | 0.75 | 0.12 | 0.83 |
| Standard | 1.5 | 0.75 | 0.10 | 0.83 |
| Large | 2.63 | 0.88 | 0.10 | 0.71 |
| Fed, two to a Gas Heater | 1.6 | 1.6, and one of floor | 0.23 | 0.78 |
| Peroxide, two to an intake with its tank | 1.8 | 0.9, and one and a half of floor | 0.19 | 0.69, of peroxide |

- These are the sample heads; the points hold for whatever takes their places.
- **What a kilogram of push costs,** at base prices [data], the electricity left out (a full 81 kWh battery is good for 400 to 1,000 kg):

| Propellant | $ a kilogram | Cold | At 1.35 | At 1.5 | At 1.6 | At 1.75 | At 1.8 | At 1.98 |
|---|---|---|---|---|---|---|---|---|
| Nitrogen | 4.10 | 4.10 | 3.04 | 2.73 | 2.56 | 2.34 | - | - |
| Peroxide, at its trial price | 5.00 | - | - | - | - | - | 2.78 | 2.53 |

  Those two are all a player can buy. Carbon dioxide has a price in the game's code ($1.30), but no shop lists a canister of it, the refuel kiosk's RCS row sells only nitrogen, and no market offers it [code, data]. It is found or collected gas.

- **At $5 peroxide costs less than cold nitrogen and more than hot.** A jet at 1.8 pays $2.78, about what a Standard pays for nitrogen on its own heater at 1.5 ($2.73), and more than a Fed one on gas heaters ($2.56). At $2.40 it was the cheapest of all. What it still has over nitrogen is that it needs no heater and no power: a ship with small batteries can use it. Against it: a price up to four times that at the Venus aerostats, a tank that must stand at the intake, and strength 2 for each intake.
- **Nobody would buy a peroxide jet now: for the author.** Its one gain was standing peroxide's full heat, and with no limits every jet does. A Fed head has the same strength and the same heat from any source, for $4,000 against $8,140, 20 kg against 50, and one tile of hull against two. All the peroxide jet has left is that its valves need no conduit. Strength 2 on its two tiles would give it a place; so would dropping the Fed sample. Its strength is left at 1, as asked, so ones in saves stay what they were.
- **A narrow jet on peroxide: waiting on the author, and stronger than before.** They turned down a peroxide jet one tile wide, at 1.8 for each tile of hull, with an intake as compact as a Kang ("Either the intake is big; or the jet is big. Not both"). A Fed head is now just that. The proposed answer is a big intake: redrawn at 3x2 tiles, with the catalyst in it and its tank on the upper right tile. The author has the sheet and has not approved it. Until then the intake's tiles and pictures and its feed of strength 2 stay as they are.
- **Hot gas does nothing for a jet with its own heater until it is quite hot.** A Standard gives 1.5 alone, so a tenth over the stream only counts from 1.36 up, at 55% of the heaters it needs. For a Large it counts from 1.59: gas heaters take it from 1.75 to 1.76. Below that the ship's heaters only spare the jets' own, though such jets still count in what the heaters are shared over, so a Standard beside Fed heads cools them.
- **The standard one and two compacts** are the same thrust, power, gas and tiles alone, for $14,500 against $13,000.
- Two fed heads and a Gas Heater still beat the standard one: twice its thrust and more for $14,000 and 75 kg.
- **A fed head is far smaller for its push:** 1.6 for each tile of hull, more than any stock jet. Heaters, their floor and their wiring pay for that. If it is too good, turn the heaters' capacity.
- **The heating intake takes no floor a Kang would not,** so its heat must cost more: about $4,800 over a Kang for 350 kW, against $3,000 in a Gas Heater.
- **On batteries, a small ship can use them for range.** A Volatile Blue (4,592 kg dry and wet) has 749 kg of gas, which takes 99 kWh in fed heads of the 146 its two batteries can give. At full thrust on one axis four fed heads empty one battery in 189 s, on three at once in 63. Fewer heaters are the lower gear: half the heat keeps 1.334 of the 1.6.
- **An electrojet buys range, not push.** Against a CL-03 the standard one saves 0.2 kg of gas for each it burns, 82 cents of nitrogen at base price. The extra $6,360 comes back after about 7,800 kg, 21 canisters.
- **On a reactor ship the power is free** (section 4), so there the large one is simply better than a CL-03 wherever three tiles of wall can be spared.

**Why the room gets only 0.1%.** For full thrust on one axis; on three at once it is three times as much, for a third of the time the battery lasts. Worked out with Ad Aspera's own sums and its settings as they come, for a sealed 3x4 room at 20 C and one atmosphere with nothing cooling it [calculated, not flown]. The game gives a floor tile 0.256 cubic metres, so that room's air takes only 2.7 kJ to warm by a degree; its walls and deck take 190 kJ.

| Into the room | Four fed heads until one battery is down to its last tenth, 188 s | A load of 1,498 kg of gas, as many stock reactor ships carry, 514 s |
|---|---|---|
| 1%, 14 kW | air 124 K warmer, walls 12 | air 144, walls 35 |
| 0.3%, 4 kW | air 41, walls 4 | air 47, walls 10 |
| 0.1%, 1.4 kW | air 14, walls 1 | air 16, walls 3 |

At 1% the air passes 35 C in 3 seconds and 85 C, where Ad Aspera shuts equipment down, in 18. The heater itself is too small a user of power to be shut down by that. A minute after the burn the air is 22 K up, later as warm as the walls.

## 11. Checks

- `tools/torch-tests.sh`: the table, what a battery lends, when a heater comes on, and the stream: the same heat on any order, a second stage, peroxide alone, mixed and topped up, 300 random ships burnt to the last drop.
- `tools/torchship-tests.sh`: every form, tile, job, power entry and shop line, and the Chimera's changed lines (`Tests/ElectrojetTests.cs`); the heads in the game's own flying, power and plotted-course code (`Tests/ElectrojetRun.cs`), and on peroxide (`Tests/PeroxideJetRun.cs`). Stock ships without a Chimera fly to the last bit as before.
- Not checked: anything that needs the running game.

## 12. Play test

1. The log at load says the electrojets were made and has no error that names Torchship.
2. Look at a Chimera in a shop: $5,500 before the region's factor, and it says it is electric.
3. Fit one of each beside a conduit with a charged battery on it. Does the large one go in on a straight wall, and not across a corner?
4. Fit four Fed ones on a Kang with a canister, and one Gas Heater on the floor beside a conduit. The nav console says "jet heat 50%", standing still and on any order. Add a second one next to it: "jet heat 100%", and more thrust. Switch one off: "jet heat 50%, 1 heater off". Does each show about 700 kW at a full burn, do they stand in a row, and how warm does the room get? Then a Heating Intake with a canister: does it feed the jets like the Kang?
5. Info panel: 1.50, 1.50 and 1.75 "times plain gas". Fire: the battery goes down by about 139, 277 and 686 kW on a full order in one direction, more in several at once, and the panel says the same all along.
6. Nav console: note acceleration and delta-v. Cut the conduit: both drop within a second, the panel says "cold: not enough power", and with its valves dead as well the head turns off. Join it again.
7. Run the battery down with burns: the jets go cold at a tenth of its charge, the lights stay on, and the readout changes once.
8. Fly with them beside CL-03s.
9. Two Fed ones on a peroxide intake, with no heater: "jet heat 143%", nothing drawn, peroxide goes first and the gas stays. Choose "Switch Off" on the intake's menu: within a second or two it says "switched off" and the jets burn ordinary gas, cold. "Switch On" again. Four of them: 71% without heaters, more with a Gas Heater.
10. Peroxide aboard and only stock jets: the intake says "nothing: no jet aboard takes hot gas", and the console does not count the peroxide.
11. Load a save from 0.13.0 with a peroxide jet: it stands where it did, fires with no conduit, 1.80 on peroxide, and no propellant is gone. With the peroxide off or used up it still fires, on ordinary gas, at 1.0. Then put a Gas Heater aboard: does it get hot from that?
12. Reactor off, plot a course on RCS of more than 5,000 km and fast-forward: does the battery go down with the gas? Cut the power on the way: does the course end with the autopilot alarm?
13. Save, load, and look again: same gas, same charge, Chimera still 1.35. Then load the save without the mod: the Chimera is stock.
14. Watch a Volatile Blue or a Station Tug at work: does it still get about?
