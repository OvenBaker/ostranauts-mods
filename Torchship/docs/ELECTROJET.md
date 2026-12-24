# The electrojets, and the stock Chimera

Working notes for Torchship 0.14.0. They carry on from [PEROXIDE.md](PEROXIDE.md) section 13, whose code keeps the ship's sums for these too. The spec is the vault's page on what is in the bottle ("Take 3") and its thruster page ("The electrojet family"); where they differ from this, this is what was built.

Marks: **[code]** read in the game's code (decompiled 1.1.0.13), or Ad Aspera's where it says so. **[data]** read in the game's data. **[tested]** what our code does, tested outside the game. **[untested]** needs a running game.

Test build, not installed. The pictures are plain stand-ins.

## 1. Who decided what

**The author:**

- "I think like RCS, we need a family of parts. Yes, chimera needs to come down. It can go to 1.35; it's still notably better than plain cold gas." It is "the bottom tier of electrojet and works with normal gas feeds" (23 Dec).
- The electrojet is "the general upgrade to cold gas when the power is there" (20 Dec).

- "Normal intakes for the input gases, then heater units, then the hot exhaust. Like reactors, you need heaters to RCS ratios or you get limited thrust." There is "a compact combination intake and heater option", an "engine room with a row of heaters next to each other", and "an option like the chimera for RCS with the heater integrated so it doesn't consume slots" (24 Dec).

**Ours:** everything else, every other figure below included.

## 2. The table

One line for each part, in `Torch/ElectrojetModel.cs`. **Ours are samples**: the author will choose the parts and their makers, and they take these lines' places. Every figure is a placeholder but the Chimera's 1.35.

| Head | Key | Tiles of | Strength | Hot / cold | Heated | kW at full thrust | kg | $ | Shop chance |
|---|---|---|---|---|---|---|---|---|---|
| Chimera, stock | `RCSCluster04` | itself, 3x3 corner | 1.25 | **1.35** / 1.0 | in the head | 228 | 16.5 (stock) | 5,500 (stock 12,370) | stock |
| Compact | `ElectrojetCompact` | S-Lift, 1x3 | 0.5 | 1.5 / 1.0 | in the head | 139 | 25 | 6,500 | 0.5, two |
| Standard | `ElectrojetStd` | CL-03, 2x3 | 1 | 1.5 / 1.0 | in the head | 277 | 60 | 14,500 | 0.4, two |
| Large | `ElectrojetLarge` | CL-03, one wider, 3x3 | 1.5 | 1.75 / 1.0 | in the head | 686 | 110 | 27,000 | 0.15, one |
| Fed | `ElectrojetFed` | Washburne, 1x3 | 1 | 1.6 / 1.0 | by the ship's heaters | 346, at the heaters | 20 | 4,000 | 0.4, two |

| Heater | Key | Tiles | Capacity, kW into gas | Enough for how many Fed heads | Into its room, kW | kg | $ | Shop chance |
|---|---|---|---|---|---|---|---|---|
| Gas Heater | `ElectrojetHeater` | 1x2 of floor | 700 | 2 | 0.7 | 35 | 6,000 | 0.4, two |
| Large Gas Heater | `ElectrojetHeaterLarge` | 2x2 of floor | 1,400 | 4 | 1.4 | 60 | 11,000 | 0.25, one |
| Heating Intake | `ElectrojetIntake` | the Kang's | 350 | 1 | 0.35 | 45 | 6,500 | 0.3, one |

What it draws is its capacity and the room's share over.

**To add or change one:**

1. Its line. A head: key, stock part whose tiles it takes, name, description, strength, hot factor, cold factor, kg, $, chance, how many. Then only if wanted: `fed: true`, for one with no heater of its own; `wider`, for tiles wider than the CL-03; `socket`, where power comes in, "x,y" in pixels from its middle, if the picture shows it elsewhere than the stock part has it. A heater: key, stock part whose work and jobs it takes, name, description, tiles wide and deep, capacity, share into the room, kg, $, chance, how many. With 0 and 0 for its tiles it takes the stock intake's and is an intake too.
2. Six pictures in `res/`, `ItmTs<key>` with nothing, `Dmg`, `Loose`, `DmgLoose`, `n` and `Loosen`, and their entries in the art manifest.

Nothing else: jobs, conditions, work, toughness, valve power, texts, shops and scrap follow, and the parts tests read the table [tested]. The stock parts it knows are the four jets, the Kang and the Hydra. No sample takes the Chimera's or the Hydra's tiles; both were tried once and the parts came out right. Keys must not be changed once a save has the part in it.

- **Power** = strength x 0.728 kg/s x 1.04 kJ/kg K x 293 K x ((hot / cold) squared - 1), worked out in one place, so a new factor moves the power, the texts and the panel [tested]. With a cold factor of 1 it is the spec's formula.
- **Work, toughness and valve power** are the stock part's, and half as much again for the Large, which is half as wide again.
- **Full thrust** is a full order on one axis. The game adds the size of a forward, a sideways and a turning order [code], so all three at once burn three times the gas and draw three times the power. Heaters go along with that, on purpose: how hot the gas gets goes by the fed heads fitted and not by the order, so a 700 kW unit can draw 2,100 for a moment.
- **Electricity for each kilogram of gas:** 0.070 kWh at 1.35, 0.106 at 1.5, 0.132 at 1.6, 0.175 at 1.75. A full 81 kWh battery, less the tenth it keeps, heats 1,047, 689, 552 or 417 kg. A stock canister holds about 375 kg of nitrogen.
- **Shops.** A head is sold wherever the stock jet whose tiles it takes is, and the heaters wherever a fed head is. Damaged ones at K-Leg's Scrap Kiosk at a fifth of the chance [tested].

## 3. The parts

Made in `Torch/Game/ElectrojetParts.cs`, five forms for each line, in one batch with the tanks and fittings. If any of it cannot be made none of it is added, the Chimera is left stock, and the log says why.

- Each has its stock part's tile lists, jobs, sockets and switching by power, under a mark of its own [tested]. The Large has the CL-03's lists with one more column like the first, is worked from the middle inside, and takes its power in at the bottom middle [tested; how it goes in on a real wall untested].
- To the game a head is a jet at its cold factor. Only our code makes it hot.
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

- Each burn is paid for by the kilogram of gas it heats, each head's gas being its share by strength, straight through `GatherPower`. Nothing is drawn between burns but the valves' few watts.
- **The heaters leave a battery's last tenth alone.** Otherwise a burn would put out the valves, the intakes and the lights, and the jets with them.
- **A burn whose power is not all there fires cold,** at factor 1.0. It never fails to fire for that.
- With the network quite dead the valves have no power either, and the head is off, as every stock jet and intake is [code].
- The battery's own load readout shows the burn as an average over its last ten seconds, as it does for everything [code; what we tell it is tested].

## 5. Hot or cold

- Once a second each heater is looked at. A cold one comes on when there is power for **five seconds of all the ship's heaters** at full thrust; a hot one stays on while there is one second's worth. A burn that cannot be paid for turns it cold at once.
- The ship's strength and mean exhaust factor are kept at what is true now, so the console's acceleration and delta-v are too. The gap between one second and five keeps the readout from flickering, so it is not averaged: in a minute's burn on a failing battery each head changes over once [tested].
- **The mean factor.** The game takes the plain mean over a ship's jets, whatever their strengths [code]. That gives some of a hot jet's heat to a stronger cold one beside it. **On a ship with a head of ours that is on, the mean is taken by strength,** so each jet gives its own thrust and no other's: four CL-03s or four Washburnes beside one or four fed heads give what they give alone, whether those are hot, half hot or cold [tested].
- **Any other ship keeps the game's plain mean,** one with only stock Chimeras or only peroxide jets of ours too [tested]. That is on purpose: the Chimera is a stock part, and a ship with nothing of ours should fly by the game's rule. So the first electrojet on a ship with mixed stock jets also puts those at their own thrust: an S-Lift with a CL-03 goes from 3.09 to 3.19.
- With peroxide jets aboard each kind has its own thrust, propellant and power [tested].

## 6. Fed heads and the ship's heaters

For a head with `fed` in its line the heaters, their draw and their warmth are elsewhere aboard [all tested in the game's own flying code, but for what a real room does with the heat].

- **The heaters that are on and have power make one capacity for the ship,** in kilowatts, wherever they stand and whatever they are joined to. No link to a jet or an intake is needed, and gas from any intake is heated.
- **The need is what the fed heads that are on take at full thrust,** 346 kW for each sample one; a hotter head would need more. Share = capacity / need, 1 at most. Every fed head gets the same share.
- **Too few heaters give less thrust, never none.** The factor is the square root of cold squared + (hot squared - cold squared) x share: a quarter of the heat gives 1.18, half 1.33, three quarters 1.47, all of it 1.6.
- **Why not in a straight line.** The energy in a kilogram of exhaust goes with the square of its speed. Half the heat in a straight line would give 1.3 and throw away part of what was paid for. This way the draw is the heat in the gas and no more: 60 random ships, worked back from their thrust, agree [tested].
- **The draw is shared among the heaters by their capacity,** and is for the gas the fed heads burn, not for what the ship burns. A thousandth on top goes into each heater's room (placeholder, one figure in each heater's line; why so little is in section 10). Heat from a long step, on a plotted course or a skip, is shared between the air and the walls as it would have been had it come evenly, so the room ends up as warm as in real time, and never hotter [tested with Ad Aspera's own room sums, steps of 0.1 to 300 s].
- **Stock jets are never heated.** With no fed head aboard a heater draws nothing.
- **A heater without power drops out** and the others carry on with what they have. Section 5's five seconds and one second hold for them too.
- The heating intake is an ordinary intake for one canister, with a small heater that counts like any other.

## 7. A plotted course, and fast-forward

A course flown on RCS has its thrust worked out when it is plotted, and the game then takes the propellant step by step, however long the steps [code].

- **One rule:** each step pays for the heat in the gas it burnt, as hot as each head was when the course was plotted.
- **If it cannot,** the extra gas a cold jet would have needed is taken for that step, and the course ends with the game's own alarm. So there is no free thrust, at any speed of time [tested with steps of 0.1 to 68 s].
- Heads that were cold when it was plotted stay cold for it and pay nothing.
- A course read from a save does not say which were hot, so all are charged as hot as the heaters that are on can make them.
- Fed heads are charged the share of heat they had when it was plotted. A heater fitted on the way changes nothing; one switched off ends the course at its next step [tested].
- A course with the reactor running flies on the torch and uses no jet propellant.

## 8. Computer pilots

They never look at a battery. **On a ship one of them flies the Chimera is always hot, at 1.35, and free; our heads are always cold.** A ship the player owns, or is aboard, goes by its power. A ship held only as a record uses the same rule [sum tested].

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

- **Heater:** hot; cold: not enough power; cold: a computer pilot has the ship; off.
- **Heat**, on a fed head: full, "75% of full: too few heaters", "50% of full: 1 heater off", or cold and why.
- **Ship's heaters**, on a heater: what all those that are on can give, and what the fed heads aboard can take, "1,050 kW for jets of 1,384 kW".
- **Last burn:** the kilowatts it drew the last time it fired, or "none yet".
- **The nav console's reserves panel** says "heaters 75%" under the ship's power: how much of the heat the fed heads can take the hot heaters can give, rounded down, so 100% is enough. "heaters 75%, 1 off" when a fitted one is broken, switched off or short of power. A ship with no fed head has no such line [the words tested; how they sit on the panel untested].

## 10. Does the family make sense

Push hot, an S-Lift's being 1; the CL-03 and the peroxide jet beside them.

| Head | Push | For each tile of hull | For each $1,000 | Gas for the same push, a CL-03's being 1 |
|---|---|---|---|---|
| CL-03 | 2.19 | 1.1 | 0.27 | 1 |
| Peroxide jet | 1.8 | 0.9 | 0.22 | its own fuel |
| Chimera | 1.69 | 0.56 | 0.31 | 0.93 |
| Compact | 0.75 | 0.75 | 0.12 | 0.83 |
| Standard | 1.5 | 0.75 | 0.10 | 0.83 |
| Large | 2.63 | 0.88 | 0.10 | 0.71 |
| Fed, two to a Gas Heater | 1.6 | 1.6, and one of floor | 0.23 | 0.78 |

- These are the sample heads; the points hold for whatever takes their places.
- **The standard one is two compacts** in thrust, power, gas and tiles, for $14,500 against $13,000 and 60 kg against 50. There is no reason to buy it. Two fed heads and a Gas Heater beat it further still: twice its thrust and more for $14,000 and 75 kg. What a head with its own heater saves is floor and the warmth in the room, which at these prices is not enough.
- **A fed head is far smaller for its push:** 1.6 for each tile of hull, more than any stock jet. Heaters, their floor and their wiring pay for that. If it is too good, turn the heaters' capacity.
- **The heating intake takes no floor a Kang would not,** so its heat must cost more: about $4,800 over a Kang for 350 kW, against $3,000 in a Gas Heater.
- **On batteries, a small ship can use them for range.** A Volatile Blue (4,592 kg dry and wet) has 749 kg of gas, which takes 99 kWh in fed heads of the 146 its two batteries can give. At full thrust four fed heads empty one battery in 189 s. Fewer heaters are the lower gear: half the heat keeps 1.334 of the 1.6.
- **An electrojet buys range, not push.** Against a CL-03 the standard one saves 0.2 kg of gas for each it burns, 82 cents of nitrogen at base price. The extra $6,360 comes back after about 7,800 kg, 21 canisters.
- **On a reactor ship the power is free** (section 4), so there the large one is simply better than a CL-03 wherever three tiles of wall can be spared.

**Why the room gets only 0.1%.** Worked out with Ad Aspera's own sums and its settings as they come, for a sealed 3x4 room at 20 C and one atmosphere with nothing cooling it [calculated, not flown]. The game gives a floor tile 0.256 cubic metres, so that room's air takes only 2.7 kJ to warm by a degree; its walls and deck take 190 kJ.

| Into the room | Four fed heads until one battery is down to its last tenth, 188 s | A load of 1,498 kg of gas, as many stock reactor ships carry, 514 s |
|---|---|---|
| 1%, 14 kW | air 124 K warmer, walls 12 | air 144, walls 35 |
| 0.3%, 4 kW | air 41, walls 4 | air 47, walls 10 |
| 0.1%, 1.4 kW | air 14, walls 1 | air 16, walls 3 |

At 1% the air passes 35 C in 3 seconds and 85 C, where Ad Aspera shuts equipment down, in 18. The heater itself is too small a user of power to be shut down by that. A minute after the burn the air is 22 K up, later as warm as the walls.

## 11. Checks

- `tools/torch-tests.sh`: the power from the factor, what a battery lends, when a heater comes on, and that a head at part heat carries that part of the energy.
- `tools/torchship-tests.sh`: every form, tile, job, power entry and shop line, and the Chimera's changed lines (`Tests/ElectrojetTests.cs`); the heads in the game's own flying, power and plotted-course code (`Tests/ElectrojetRun.cs`). Stock ships without a Chimera fly to the last bit as before (`Tests/PeroxideJetRun.cs`).
- Not checked: anything that needs the running game.

## 12. Play test

1. The log at load says the electrojets were made and has no error that names Torchship.
2. Look at a Chimera in a shop: $5,500 before the region's factor, and it says it is electric.
3. Fit one of each beside a conduit with a charged battery on it. Does the large one go in on a straight wall, and not across a corner?
4. Fit four Fed ones on a Kang with a canister, and one Gas Heater on the floor beside a conduit. The nav console says "heaters 50%". Add a second one next to it: "heaters 100%", and more thrust. Switch one off: "heaters 50%, 1 off". Does each show about 700 kW at a full burn, do they stand in a row, and how warm does the room get? Then a Heating Intake with a canister: does it feed the jets like the Kang?
5. Info panel before a burn: "hot", "none yet". Fire: about 139, 277 and 686 kW on a full order, and the battery goes down.
6. Nav console: note acceleration and delta-v. Cut the conduit: both drop within a second, the panel says "cold: not enough power", and with its valves dead as well the head turns off. Join it again.
7. Run the battery down with burns: the jets go cold at a tenth of its charge, the lights stay on, and the readout changes once.
8. Fly with them beside CL-03s, then beside peroxide jets.
9. Reactor off, plot a course on RCS of more than 5,000 km and fast-forward: does the battery go down with the gas? Cut the power on the way: does the course end with the autopilot alarm?
10. Save, load, and look again: same gas, same charge, Chimera still 1.35. Then load the save without the mod: the Chimera is stock.
11. Watch a Volatile Blue or a Station Tug at work: does it still get about?
