# The electrojets, the HTP Thruster, and the stock Chimera

Working notes for Torchship 0.15.0. The peroxide intake, whose hot gas these jets can burn, is in [PEROXIDE.md](PEROXIDE.md) section 13. The spec is the vault's page on what is in the bottle ("Take 3") and its thruster page ("The electrojet family"); where they differ from this, this is what was built.

Marks: **[code]** read in the game's code (decompiled 1.1.0.13), or Ad Aspera's where it says so. **[data]** read in the game's data. **[tested]** what our code does, tested outside the game. **[untested]** needs a running game.

Test build, not installed. The jets' pictures are the author's chosen set. The gas heaters, the heating intake and the damaged peroxide intake still have plain stand-ins.

## 1. Who decided what

**The author:**

- "I think like RCS, we need a family of parts. Yes, chimera needs to come down. It can go to 1.35; it's still notably better than plain cold gas." It is "the bottom tier of electrojet and works with normal gas feeds" (23 Dec).
- The electrojet is "the general upgrade to cold gas when the power is there" (20 Dec).

- "Normal intakes for the input gases, then heater units, then the hot exhaust. Like reactors, you need heaters to RCS ratios or you get limited thrust." There is "a compact combination intake and heater option", an "engine room with a row of heaters next to each other", and "an option like the chimera for RCS with the heater integrated so it doesn't consume slots" (24 Dec).
- **One model for all heat** (24 Dec): "Not enough heater? You're pushing cold gas. Heater warms what it can and if you exceed capacity then you get a cooler stream. Direct ratio. Some jet could include a primary OR second stage heater. Marginal additional boost if gas arrives preheated. HTP decomposes into hot gas. Perhaps we should just fold it into this as specific intake + heater combination. The gas is hot like any other."
- **The peroxide jet stays, as one of these** (24 Dec): "our HTP thrusters can become an option in our hot gas line."
- **One simple rule** (24 Dec): "I don't think the jets themselves need max heat ratings. It's a complication that doesn't add anything interesting. Same with punishing sideways thrust at same time as forward. Yes, it's more mass through, but it's confusing." So no jet has a highest factor, and the heat does not depend on how the ship is flown.

- **The set** (24 Dec): eight jets, their makers, names, shapes and pictures. The table is in section 2.
- **The Saetta pair** (24 Dec): "And if you do connect them, let's give them a small performance boost. They're designed to run as a mixed rig."
- **The Nue Pro** (24 Dec): "Visually the same, better performance from the pro."

**Ours:** everything else, every other figure below included.

## 2. The table

One line for each part, in `Torch/ElectrojetModel.cs`. **Every figure is a placeholder** but the Chimera's 1.35.

| Jet | Key | Strength | Its own heater's factor | For, kW | Takes hot gas | kg | $ | Shop chance |
|---|---|---|---|---|---|---|---|---|
| Chimera, stock | `RCSCluster04` | 1.25 | **1.35** | 228 | no | 16.5 (stock) | 5,500 (stock 12,370) | stock |
| Obuya Jiko | `Jiko` | 1 | none | - | yes | 20 | 4,000 | 0.4, two |
| Bellandi Saetta N, the needle | `SaettaNeedle` | 1.1 | 1.2, paired 1.26 | 107, paired 130 | yes | 45 | 9,000 | 0.3, two |
| Bellandi Saetta S, the spike | `SaettaSpike` | 1.1 | 1.2, paired 1.26 | 107, paired 130 | yes | 45 | 9,000 | 0.3, two |
| Halcyon-Reyes Serenade | `Serenade` | 1 | 1.6 | 346 | yes | 70 | 16,000 | 0.2, one |
| Tsukuyo Nue | `Nue` | 1.5 | 1.5 | 416 | yes | 80 | 19,000 | 0.25, one |
| Tsukuyo Nue Pro | `NuePro` | 1.5 | 1.5, gain 1.1: 1.65 | 573 | yes | 85 | 32,000 | 0.08, one |
| Osei-Brandt Shire | `Shire` | 3 | 1.35 | 547 | yes | 180 | 38,000 | 0.12, one |
| HTP Thruster | `PeroxideJet` | 1.75 | none | - | yes | 50 | 12,000 | 0.25, two |

The kilowatts are worked out from the factor, at full thrust on one axis on cold gas. The HTP Thruster is the peroxide jet of 0.13.0. Its valves need no power, so it is never off and cannot be switched off.

**Shapes.** `o` outside the hull, `w` in the wall, `r` in the room, `.` not the part's own: free to walk on or put something else in.

```
Jiko  Saetta N  Saetta S  Serenade  Nue, Nue Pro  Shire  HTP
 o      .o.       .o.        oo        oo..        ooo    oo
 w      .w.       .w.        ww        orww        www    ww
 r      rrr       .r.        rr        .wrr        rrr    rr
        .r.       rrr        r.        .wr.        r..
                             r.                    rrr
```

- The Nues go across a cut corner of the hull with two tiles of straight wall each way.
- A straight jet also wants the tiles beside and before its exhaust clear of anything solid when it is put in, as the stock ones do. The exhaust of a jet beside it is no hindrance.

| Heater | Key | Tiles | Rating, kW into gas | Enough for how many Jikos | Into its room, kW | kg | $ | Shop chance |
|---|---|---|---|---|---|---|---|---|
| Gas Heater | `ElectrojetHeater` | 1x2 of floor | 700 | 2 | 0.7 | 35 | 6,000 | 0.4, two |
| Large Gas Heater | `ElectrojetHeaterLarge` | 2x2 of floor | 1,400 | 4 | 1.4 | 60 | 11,000 | 0.25, one |
| Heating Intake | `ElectrojetIntake` | the Kang's | 350 | 1 | 0.35 | 45 | 6,500 | 0.3, one |

On one axis it draws its rating and the room's share over, or less if the jets need less.

**To add or change one:**

1. Its line. A jet: key, stock part whose work and jobs it takes (the S-Lift or the CL-03), name, description, shape, the tile power comes in at, the tile it is worked from, strength, the factor its own heater gives (1 for none), kg, $, chance, how many. Tiles are counted from the shape's upper left, 0,0. With no tile for power its valves need none. Then only if wanted: `gain`; `packed`, how many tiles wide it is when loose (2 if left out); `twin`, the key of the other half of its pair. In the description {0} is its factor alone, {1} its kilowatts, {2} the kilowatts of gas heaters it wants. A heater: key, stock part, name, description, tiles wide and deep, capacity, share into the room, kg, $, chance, how many. With 0 and 0 for its tiles it takes the stock intake's and is an intake too.
2. Its pictures in `res/`: `ItmTs<key>` with nothing, `Dmg`, `Loose`, `DmgLoose`, `n` and `Loosen`, and `Off` for a jet with a heater of its own; and their entries in the art manifest.

Nothing else: tile lists, jobs, conditions, work, toughness, valve power, texts, shops and scrap follow. The parts tests have the eight shapes written out, and a new jet needs its own there (`ElectrojetTests.cs`, `JetPlaceRun.cs`). Keys must not be changed once a save has the part in it.

- **Heat and factor:** factor = square root of (1 + heat / 305 kJ for each kilogram). 305 is 1.04 kJ/kg K x 293 K. It is in one place (`Torch/JetStream.cs`), so a changed line moves the power, the texts and the panel [tested].
- **Work and valve power** are the stock part's for each tile it fills, toughness the stock part's.
- **Full thrust** is a full order on one axis, 0.728 kg/s for each unit of strength. The game adds the size of a forward, a sideways and a turning order [code], so all three at once burn three times the gas, and take three times the heat.
- **Electricity for each kilogram of gas:** 0.037 kWh at 1.2, 0.050 at 1.26, 0.070 at 1.35, 0.106 at 1.5, 0.132 at 1.6, 0.146 at 1.65. A full 81 kWh battery, less the tenth it keeps, heats 1,956, 1,464, 1,046, 688, 551 or 499 kg. A stock canister holds about 375 kg of nitrogen.
- **Shops.** A jet is sold wherever the stock jet it is made from is: the Jiko with the S-Lift, the others with the CL-03, the Nues too, since only one shop has a Chimera [data]. The heaters are sold wherever the Jiko or the HTP Thruster is. Damaged ones at K-Leg's Scrap Kiosk at a fifth of the chance [tested].

## 3. The parts

Made in `Torch/Game/ElectrojetParts.cs`, five forms for each line (four for the HTP Thruster, which is never off), in one batch with the tanks and fittings. If any of it cannot be made none of it is added, the Chimera is left stock, and the log says why.

- Each has its stock part's jobs and switching by power, under a mark of its own, and tile lists made from its shape by the stock jets' rules [tested].
- To the game a head is a jet at factor 1. Only our code makes it hot.
- **How they go in** is tested with the game's own `Item.CheckFit`, `CondTrigger.Triggered` and its turning of tile lists, on a wall and a cut corner whose tiles have the marks the game's walls and floors lay, all four ways round (`Tests/JetPlaceRun.cs`) [tested]:
  - Each goes in, and is kept out by a fixture on any of its own tiles, by wall where it wants none, and by no wall where it wants some.
  - The tiles left free are free: walkable, and a one-tile fixture stands in each.
  - **The Saettas nest.** Four along a wall, needle and spike in turn, two tiles apart, go in in all 24 orders, either kind first. Each comes out and goes back beside the others. Two of a kind do not go that close, nor one of each a single tile apart.
  - Jikos, HTP Thrusters, Serenades and Shires go side by side with no gap.
- **Reach.** Each is worked from a free tile beside its room side; it can be seen from there, and is within the three tiles a job allows. The Shire can be worked from below and from both tiles inside its C. By default the game looks from a part's middle, which for a jet two tiles wide is the seam between two wall tiles, and nobody could see it: so ours have their own point for that [tested with the game's own line of sight; a crew member doing it untested].
- **Power.** A conduit lies under the socket's tile and leads out from there on every shape [tested]. The dark socket in each picture is on that tile.

**There is no mirror in the game** [code]. A part can only be turned (`Item.RotateCW`). The one `bMirror` is for pictures of worn things (`JsonSlotEffects`). So the Shire opens to one side and the Serenade's tail hangs on one side. A mirrored twin of each would take:

- a second set of forms with the shape, socket and working tile mirrored, and flipped pictures. In the normal maps the left-right channel has to be turned round as well, or the light falls from the wrong side;
- either a shop line of its own, or, better, the same loose part with a second install job that gives the other hand. Uninstalling both would give the one loose part. That needs new code in the job making, which now gives each loose form one fitted form;
- entries in the art manifest and shapes in the tests. No new figures. Not built.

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
3. **Peroxide first,** strength 3.5 for each working intake. It brings the heat of factor 1.8 and draws no heating power. **To burn ordinary gas only, switch the intake off:** "Switch Off" on its menu, or a wall switch linked to it [tested as sums and marks; the menu untested]. Ordinary gas makes up the rest, and heat and mass add up: with half of each the stream is at 1.46.
4. **The ship's heaters** come next, their kilowatts against what the jets for hot gas need: 346 kW for each unit of strength, which brings cold gas to 1.6. **1.6 is the most they give** (`JetStream.Heated`), however many there are. With no limit on the jets something has to say what enough is, or one Jiko on a Large Gas Heater would get 2.7.
5. **A jet with a heater of its own** gives its own factor, or 1.1 times the stream's if that is more (`JetStream.Second`), and its heater pays for what that adds. On gas at 1.6 a Serenade gives 1.76, on peroxide 1.98. The tenth is ours, for the author to judge, from "Marginal additional boost if gas arrives preheated". Adding the heats in full would give 2.0 and more.

6. **A gain** is what a jet's own heater adds on top of all that, one number on the jet (`Head.Gain`). The Nue Pro's is 1.1, always: 1.65 alone, 1.93 on gas at 1.6, 2.17 on peroxide. It is heat like any other: the jet's heater draws for it, and without power there is none [tested].
7. **The Saettas' gain** is 1.05 for one that is locked to a working one of the other kind: the same wall, facing the same way, two tiles along, on either side. So 1.26 alone, 1.84 on gas at 1.6, 2.07 on peroxide. It counts once, however many neighbours. None from one that is damaged, off, cold or of the same kind [tested, all four ways round].

- **Heat is paid for as it is used.** Three axes draw three times the power, and more than the label on a heater says. If it is not there the burn is cold.

| Working aboard, four Jikos | They give |
|---|---|
| nothing | 1.0 |
| 700 kW | 1.33 |
| 1,050 kW | 1.47 |
| 1,400 kW or more | 1.6 |
| one peroxide intake | 1.72 |
| two peroxide intakes | 1.8 |

- **On peroxide alone** the ship has the strength its intakes can feed, 3.5 each, however many jets it has.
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

- **Heat**, on every jet of the family and the Chimera: what it gets out of a kilogram now, on any order. "1.60 times plain gas", "1.47 times plain gas: too few heaters", "1.33 times plain gas: 1 heater off", "1.72 times plain gas: too little hot gas" for one on peroxide with ordinary gas in it, or "cold" and why.
- **Pair**, on a Saetta: "yes, with a Bellandi Saetta S", "no", or "cold".
- **Heater**, on a gas heater: hot, or cold and why: not enough power, no jet aboard takes hot gas, a computer pilot has the ship.
- **Ship's heaters**, on a heater: what all those that are on are rated for, and what the jets that take hot gas need, "1,050 kW for jets of 1,384 kW".
- **Last burn**, on a gas heater: what it drew the last time the jets fired, or "none yet".
- **Feeding**, on a peroxide intake: "2 jets, before ordinary gas", or why nothing: "switched off", "no power", "tank empty". Its help text says how to stop it. With only stock jets aboard: "nothing: no jet aboard takes hot gas".
- **The nav console's reserves panel** says "jet gas x1.47" under the ship's power: the push in the ship's hot gas, plain gas being 1, wherever its heat comes from. 1.60 is all gas heaters can give. What a jet's own heater adds is not in it, but on that jet's panel. "jet gas x1.47, 1 heater off" when a fitted unit is broken, switched off or short of power [the words tested; how they sit on the panel untested].
- **A ship on which nothing is meant to heat the stream has no such line:** no jet that depends on it (Jiko, HTP Thruster), no gas heater and no peroxide. A ship with only Serenades would else always say "x1.00", as if something were wrong. Ours, for the author to judge.
- Panel and console both round down, so 1.60 is enough and nothing less is.

## 10. Does the family make sense

Push at full thrust on one axis, an S-Lift's being 1. "Alone" is on its own heater and cold gas; for the Jiko and the HTP Thruster it is on a Gas Heater, their share of its price and power included. The CL-03 is beside them because it already gives 1.25 with no heat at all.

| Jet | Push alone | On gas at 1.6 | On peroxide | Wall tiles | $ for each unit of push, alone | kW for each, alone | Gas for the same push, a CL-03's being 1 |
|---|---|---|---|---|---|---|---|
| CL-03, stock | 2.19 | 2.19 | - | 2 | 3,720 | 0 | 1 |
| Chimera | 1.69 | 1.69 | - | corner | 3,260 | 135 | 0.93 |
| Jiko | - | 1.6 | 1.8 | 1 | 4,380 | 216 | 0.78 |
| Saetta, unpaired | 1.32 | 1.94 | 2.18 | 1, and one between | 6,820 | 81 | **1.04** |
| Saetta, paired | 1.39 | 2.03 | 2.29 | 1, and one between | 6,490 | 103 | **0.99** |
| Serenade | 1.6 | 1.76 | 1.98 | 2 | **10,000** | 216 | 0.78 |
| Nue | 2.25 | 2.64 | 2.97 | corner | 8,440 | 185 | 0.83 |
| Nue Pro | 2.48 | 2.9 | 3.27 | corner | 12,930 | 232 | 0.76 |
| Shire | 4.05 | 5.28 | 5.94 | 3 | **9,380** | 135 | 0.93 |
| HTP Thruster | - | 2.8 | 3.15 | 2 | 6,140 | 216 | 0.78 |

**For the author, the proposed figures that leave a part nobody would buy:**

- **The Saettas without hot gas.** A CL-03 costs less, pushes 1.6 times as hard, uses less gas and needs no power. Even a pair only equals its gas. Their own factor has to be well above 1.25: at 1.4 a pair would give 1.47. Fed, they have a place as they are: a pair gives more out of a kilogram than any other jet on a straight wall.
- **They do not fill a wall well either.** One goes in every second tile, and Jikos go in every tile: fed, 1.02 of push for each tile of wall against 1.6.
- **The Serenade.** A Jiko and a Gas Heater give the same push from the same gas and power for $10,000, and for $7,000 with a second Jiko on that heater. It saves only the heater's floor, which its own long tail takes back. About $9,000, or strength 1.5, would give it a place.
- **The Shire alone.** Two CL-03s push harder for $16,280 with no power, and it saves 7% of their gas for $38,000. What it has is width: 1.35 of push for each tile of wall against 1.1, or 1.76 fed. About $22,000 would be fair for that.
- The rest have a place. The Nues are the only step up from a Chimera in a corner. The Nue Pro's tenth for $13,000 more is a luxury, and meant to be. The HTP Thruster and the Jiko differ enough: strength 1.75 on two tiles with no wiring, against 1 on one tile for a third of the price.

- **What a kilogram of push costs,** at base prices [data], the electricity left out (a full 81 kWh battery is good for 400 to 1,000 kg):

| Propellant | $ a kilogram | Cold | At 1.35 | At 1.5 | At 1.6 | At 1.65 | At 1.8 | At 1.98 |
|---|---|---|---|---|---|---|---|---|
| Nitrogen | 4.10 | 4.10 | 3.04 | 2.73 | 2.56 | 2.48 | - | - |
| Peroxide, at its trial price | 5.00 | - | - | - | - | - | 2.78 | 2.53 |

  Those two are all a player can buy. Carbon dioxide has a price in the game's code ($1.30), but no shop lists a canister of it, the refuel kiosk's RCS row sells only nitrogen, and no market offers it [code, data]. It is found or collected gas.

- **At $5 peroxide costs less than cold nitrogen and more than hot.** A jet at 1.8 pays $2.78, about what a Nue pays for nitrogen on its own heater at 1.5 ($2.73), and more than a Jiko on gas heaters ($2.56). At $2.40 it was the cheapest of all. What it still has over nitrogen is that it needs no heater and no power: a ship with small batteries can use it. Against it: a price up to four times that at the Venus aerostats, a tank that must stand at the intake, and an intake that takes five tiles of floor beside its tank for strength 3.5.
- **A narrow jet on peroxide.** The author turned down a peroxide jet one tile wide with an intake as compact as a Kang ("Either the intake is big; or the jet is big. Not both"). A Jiko on peroxide is one tile wide at 1.8, so the intake is now the big one: 3x2 with its tank.
- **Hot gas does nothing for a jet with its own heater until it is hot enough:** from 1.09 for a Saetta, 1.23 for a Shire, 1.37 for a Nue and 1.46 for a Serenade. Below that the ship's heaters only spare the jets' own, though such jets still count in what the heaters are shared over, so a Serenade beside Jikos cools them.
- **The heating intake takes no floor a Kang would not,** so its heat must cost more: about $4,800 over a Kang for 350 kW, against $3,000 in a Gas Heater.
- **On batteries, a small ship can use them for range.** A Volatile Blue (4,592 kg dry and wet) has 749 kg of gas, which takes 99 kWh in Jikos of the 146 its two batteries can give. At full thrust on one axis four Jikos empty one battery in 189 s, on three at once in 63. Fewer heaters are the lower gear: half the heat keeps 1.334 of the 1.6.
- **An electrojet buys range, not push.** Against a CL-03 a Nue saves 0.17 kg of gas for each it would burn, 68 cents of nitrogen at base price. The $10,860 more it costs comes back after about 16,000 kg, 42 canisters.
- **On a reactor ship the power is free** (section 4), so there only price, room and wall count.

**Why the room gets only 0.1%.** For full thrust on one axis; on three at once it is three times as much, for a third of the time the battery lasts. Worked out with Ad Aspera's own sums and its settings as they come, for a sealed 3x4 room at 20 C and one atmosphere with nothing cooling it [calculated, not flown]. The game gives a floor tile 0.256 cubic metres, so that room's air takes only 2.7 kJ to warm by a degree; its walls and deck take 190 kJ.

| Into the room | Four Jikos until one battery is down to its last tenth, 188 s | A load of 1,498 kg of gas, as many stock reactor ships carry, 514 s |
|---|---|---|
| 1%, 14 kW | air 124 K warmer, walls 12 | air 144, walls 35 |
| 0.3%, 4 kW | air 41, walls 4 | air 47, walls 10 |
| 0.1%, 1.4 kW | air 14, walls 1 | air 16, walls 3 |

At 1% the air passes 35 C in 3 seconds and 85 C, where Ad Aspera shuts equipment down, in 18. The heater itself is too small a user of power to be shut down by that. A minute after the burn the air is 22 K up, later as warm as the walls.

## 11. Checks

- `tools/torch-tests.sh`: the table, what a battery lends, when a heater comes on, and the stream: the same heat on any order, a second stage, a gain, peroxide alone, mixed and topped up, 300 random ships burnt to the last drop.
- `tools/torchship-tests.sh`: every form, tile, job, power entry and shop line, and the Chimera's changed lines (`Tests/ElectrojetTests.cs`); the shapes in the game's own placing (`Tests/JetPlaceRun.cs`); the jets in the game's own flying, power and plotted-course code, and the Saettas' pairs (`Tests/ElectrojetRun.cs`), and on peroxide (`Tests/PeroxideJetRun.cs`). Stock ships without a Chimera fly to the last bit as before.
- In the placing tests the marks a fitted part lays on its tiles are put there by the test, from the part's own list, since the game finds those tiles with a ray.
- Not checked: anything that needs the running game.

## 12. Play test

1. The log at load says the electrojets were made and has no error that names Torchship.
2. Look at a Chimera in a shop: $5,500 before the region's factor, and it says it heats its own gas a little.
3. **Placing.** Fit one of each beside a conduit with a charged battery on it. Do the pictures sit on the tiles the game marks, turned each way? Does the power reach the dark socket? Do the Nues go across a cut corner?
4. **Saettas.** Put a needle, a spike, a needle and a spike along one wall, two tiles apart. Do they lock without overlapping? Click on each: does the game pick the right one, since their outlines overlap? Panel: "yes, with a Bellandi Saetta S" and 1.26. Switch one off, then uninstall it: do its neighbours drop to 1.20 within a second, unless they have another?
5. Can the crew install, repair and take out each, the Shire from inside its C and from below? Walk through the free tiles of the Nue, the Serenade and the Shire, and stand something in them. The Nue's picture has a small bracket over a free tile outside: does it look right with something there?
6. Fit four Jikos on a Kang with a canister, and one Gas Heater on the floor beside a conduit. The nav console says "jet gas x1.33", standing still and on any order. Add a second one next to it: "jet gas x1.60", and more thrust. Switch one off: "jet gas x1.33, 1 heater off". Does each show about 700 kW at a full burn, do they stand in a row, and how warm does the room get? Then a Heating Intake with a canister: does it feed the jets like the Kang?
7. Info panel, each alone: Serenade 1.60, Nue 1.50, Nue Pro 1.65, Shire 1.35 "times plain gas". Fire: the battery goes down by about 346, 416, 573 and 547 kW on a full order in one direction, more in several at once, and the panel says the same all along. A ship with only these has no "jet gas" line.
8. Nav console: note acceleration and delta-v. Cut the conduit: both drop within a second, the panel says "cold: not enough power", the glow in the picture goes out, and with its valves dead as well the head turns off. Join it again.
9. Run the battery down with burns: the jets go cold at a tenth of its charge, the lights stay on, and the readout changes once.
10. Fly with them beside CL-03s.
11. Two HTP Thrusters on one peroxide intake, with no heater and no wiring: "jet gas x1.80", nothing drawn, peroxide goes first and the gas stays. Choose "Switch Off" on the intake's menu: within a second or two it says "switched off" and the jets burn ordinary gas, cold. "Switch On" again. Four of them: x1.45 without heaters, more with a Gas Heater.
12. Peroxide aboard and only stock jets: the intake says "nothing: no jet aboard takes hot gas", and the console does not count the peroxide.
13. Load a save from 0.13.0 with a peroxide jet: it stands where it did, now an HTP Thruster with 1.75 of thrust, fires with no conduit, 1.80 on peroxide, and no propellant is gone. **Take a peroxide intake out before updating** (PEROXIDE.md, section 13).
14. Reactor off, plot a course on RCS of more than 5,000 km and fast-forward: does the battery go down with the gas? Cut the power on the way: does the course end with the autopilot alarm?
15. Save, load, and look again: same gas, same charge, Saettas still paired, Chimera still 1.35. Then load the save without the mod: the Chimera is stock.
16. Watch a Volatile Blue or a Station Tug at work: does it still get about?
