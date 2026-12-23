# The electrojets, and the stock Chimera

Working notes for Torchship 0.14.0. They carry on from [PEROXIDE.md](PEROXIDE.md) section 13, whose code keeps the ship's sums for these too. The spec is the vault's page on what is in the bottle ("Take 3") and its thruster page ("The electrojet family"); where they differ from this, this is what was built.

Marks: **[code]** read in the game's code (decompiled 1.1.0.13), or Ad Aspera's where it says so. **[data]** read in the game's data. **[tested]** what our code does, tested outside the game. **[untested]** needs a running game.

Test build, not installed. The pictures are plain stand-ins.

## 1. Who decided what

**The author:**

- "I think like RCS, we need a family of parts. Yes, chimera needs to come down. It can go to 1.35; it's still notably better than plain cold gas." It is "the bottom tier of electrojet and works with normal gas feeds" (23 Dec).
- The electrojet is "the general upgrade to cold gas when the power is there" (20 Dec).

**Ours:** everything else, every other figure below included.

## 2. The figures: placeholders

All in one table in the code, `Torch/ElectrojetModel.cs`. Only the Chimera's 1.35 is the author's.

| Head | Key | Tiles | Strength | Exhaust hot / cold | kW at full thrust | kg | $ | Damaged $ | Install | Repair | Toughness | Valves, W |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Chimera, stock | `ItmRCSCluster04` | stock 3x3, corner | 1.25 | **1.35** / 1.0 | 228 | 16.5 (stock) | 5,500 (stock 12,370) | 1,100 | stock | stock | stock | 28 (stock) |
| Compact | `ItmTsElectrojetCompact` | 1x3 | 0.5 | 1.5 / 1.0 | 139 | 25 | 6,500 | 1,183 | 750 | 2,000 | 6 | 10 |
| Standard | `ItmTsElectrojetStd` | 2x3 | 1 | 1.5 / 1.0 | 277 | 60 | 14,500 | 2,640 | 1,200 | 4,500 | 15 | 15 |
| Large | `ItmTsElectrojetLarge` | 3x3, straight wall | 1.5 | 1.75 / 1.0 | 686 | 110 | 27,000 | 4,916 | 1,800 | 6,750 | 15 | 28 |

- **Power** = strength x 0.728 kg/s x 1.04 kJ/kg K x 293 K x (factor squared - 1), worked out in one place, so a new factor moves the power, the texts and the panel [tested].
- Work, toughness and valve power are the S-Lift's for the compact, the CL-03's for the standard; the large has half as much work again and the Chimera's valve power.
- **Full thrust** is a full order on one axis. The game adds the size of a forward, a sideways and a turning order [code], so all three at once burn three times the gas and draw three times the power.
- **Electricity for each kilogram of gas:** Chimera 0.070 kWh, compact and standard 0.106, large 0.175. A full 81 kWh battery, less the tenth it keeps, heats 1,047, 689 or 417 kg. A stock canister holds about 375 kg of nitrogen.
- **Shops.** Compact where the S-Lift is sold (0.5, two at a time), standard where the CL-03 is (0.4, two at a time), large where the CL-03 is (0.15) and where the Chimera is (0.5). Damaged ones at K-Leg's Scrap Kiosk: 0.1, 0.06, 0.03 [tested].

## 3. The parts

Made in `Torch/Game/ElectrojetParts.cs`: 15 forms, in one batch with the tanks and fittings. If any of it cannot be made none of it is added, the Chimera is left stock, and the log says why.

- Compact from the S-Lift, standard and large from the CL-03: their tile lists, jobs, sockets and switching by power, under our own marks [tested]. The large one has the CL-03's lists with one more column like the first; its sockets are in the wall row at its two ends and it is worked from the middle, inside [tested; how it goes in on a real wall untested].
- To the game each is a jet at factor 1.0. Only our code makes it hot.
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

- Each burn is paid for by the kilogram of gas it heats, each head by its share of the strength, straight through `GatherPower`. Nothing is drawn between burns but the valves' few watts.
- **The heaters leave a battery's last tenth alone.** Otherwise a burn would put out the valves, the intakes and the lights, and the jets with them.
- **A burn whose power is not all there fires cold,** at factor 1.0. It never fails to fire for that.
- With the network quite dead the valves have no power either, and the head is off, as every stock jet and intake is [code].
- The battery's own load readout shows the burn as an average over its last ten seconds, as it does for everything [code; what we tell it is tested].

## 5. Hot or cold

- Once a second each heater is looked at. A cold one comes on when there is power for **five seconds of all the ship's heaters** at full thrust; a hot one stays on while there is one second's worth. A burn that cannot be paid for turns it cold at once.
- The ship's strength and mean exhaust factor are kept at what is true now, so the console's acceleration and delta-v are too. The gap between one second and five keeps the readout from flickering, so it is not averaged: in a minute's burn on a failing battery each head changes over once [tested].
- **The mean factor is the game's own plain mean over the gas jets,** whatever their strengths. A cold head in a bank of CL-03s pulls their mean down.
- With peroxide jets aboard each kind has its own thrust, propellant and power [tested].

## 6. A plotted course, and fast-forward

A course flown on RCS has its thrust worked out when it is plotted, and the game then takes the propellant step by step, however long the steps [code].

- **One rule:** each step pays for the heat in the gas it burnt, for the heads that were hot when the course was plotted.
- **If it cannot,** the extra gas a cold jet would have needed is taken for that step, and the course ends with the game's own alarm. So there is no free thrust, at any speed of time [tested with steps of 0.1 to 68 s].
- Heads that were cold when it was plotted stay cold for it and pay nothing.
- A course read from a save does not say which were hot, so all are charged.
- A course with the reactor running flies on the torch and uses no jet propellant.

## 7. Computer pilots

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

## 8. Info panel

- **Heater:** hot; cold: not enough power; cold: a computer pilot has the ship; off.
- **Last burn:** the kilowatts it drew the last time it fired, or "none yet".

## 9. Does the family make sense

Push hot, an S-Lift's being 1; the CL-03 and the peroxide jet beside them.

| Head | Push | For each tile of hull | For each $1,000 | Gas for the same push, a CL-03's being 1 |
|---|---|---|---|---|
| CL-03 | 2.19 | 1.1 | 0.27 | 1 |
| Peroxide jet | 1.8 | 0.9 | 0.22 | its own fuel |
| Chimera | 1.69 | 0.56 | 0.31 | 0.93 |
| Compact | 0.75 | 0.75 | 0.12 | 0.83 |
| Standard | 1.5 | 0.75 | 0.10 | 0.83 |
| Large | 2.63 | 0.88 | 0.10 | 0.71 |

- **The standard one is two compacts** in thrust, power, gas and tiles, for $14,500 against $13,000 and 60 kg against 50. There is no reason to buy it.
- **An electrojet buys range, not push.** Against a CL-03 the standard one saves 0.2 kg of gas for each it burns, 82 cents of nitrogen at base price. The extra $6,360 comes back after about 7,800 kg, 21 canisters.
- **On a reactor ship the power is free** (section 4), so there the large one is simply better than a CL-03 wherever three tiles of wall can be spared.
- **The plain mean favours small heads.** Four compacts beside four CL-03s give 5% more thrust than the eight would separately, and large ones beside S-Lifts give less.

## 10. Checks

- `tools/torch-tests.sh`: the power from the factor, what a battery lends, when a heater comes on.
- `tools/torchship-tests.sh`: every form, tile, job, power entry and shop line, and the Chimera's changed lines (`Tests/ElectrojetTests.cs`); the heads in the game's own flying, power and plotted-course code (`Tests/ElectrojetRun.cs`). Stock ships without a Chimera fly to the last bit as before (`Tests/PeroxideJetRun.cs`).
- Not checked: anything that needs the running game.

## 11. Play test

1. The log at load says the electrojets were made and has no error that names Torchship.
2. Look at a Chimera in a shop: $5,500 before the region's factor, and it says it is electric.
3. Fit one of each beside a conduit with a charged battery on it. Does the large one go in on a straight wall, and not across a corner?
4. Info panel before a burn: "hot", "none yet". Fire: about 139, 277 and 686 kW on a full order, and the battery goes down.
5. Nav console: note acceleration and delta-v. Cut the conduit: both drop within a second, the panel says "cold: not enough power", and with its valves dead as well the head turns off. Join it again.
6. Run the battery down with burns: the jets go cold at a tenth of its charge, the lights stay on, and the readout changes once.
7. Fly with them beside CL-03s, then beside peroxide jets.
8. Reactor off, plot a course on RCS of more than 5,000 km and fast-forward: does the battery go down with the gas? Cut the power on the way: does the course end with the autopilot alarm?
9. Save, load, and look again: same gas, same charge, Chimera still 1.35. Then load the save without the mod: the Chimera is stock.
10. Watch a Volatile Blue or a Station Tug at work: does it still get about?
