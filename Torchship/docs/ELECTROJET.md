# The electrojets, their heaters, and the stock Chimera

Working notes for Torchship 0.19.0. 0.15.0, the first with the author's jets, was never installed. The peroxide intake, whose hot gas these jets can burn, is in [PEROXIDE.md](PEROXIDE.md) section 13. The spec is the vault's page on what is in the bottle ("Take 3") and its thruster page ("The electrojet family"); where they differ from this, this is what was built.

Marks: **[code]** read in the game's code (decompiled 1.1.0.13), or Ad Aspera's where it says so. **[data]** read in the game's data. **[tested]** what our code does, tested outside the game. **[untested]** needs a running game.

Test build, untested in play. The author approved the pictures, the figures and the list of shops on 26 December 2026.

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

- **Heat adds up** (26 Dec): "Heat adds up is our current model. Thrusters with heaters are space efficient and an immediately useful boost and reach max utility with a modest heating plant." The most any heater gives is 1.75. It takes the place of 0.15.0's rules: 1.6 from the ship's heaters, and a tenth on top from a jet's own.
- **The Serenade's two modes** (26 Dec): "I'd let you configure it. It can run in stock or performance mode. Performance mode can do 1.75 alone but leaks more heat into compartment."
- **Joined heaters** (26 Dec): "allow pipes to connect? So you could share one output point, or run two rows of heaters both facing in to the pipe. Like conduits, appropriate art based on connections", and "I don't want to have to manually lay pipe. It's part of the heater system and is ultimately cosmetic."
- **The five heaters** (26 Dec), with their makers, names, tiles and pictures, and the figures in section 2.

**Ours:** the rest. The figures we had to choose are listed at the end of section 2.

## 2. The table

One line for each part, in `Torch/ElectrojetModel.cs`. The author has approved the figures; how they feel is for play to show.

| Jet | Key | Strength | Its own heater's factor | For, kW | Nozzle's gain | Into its room, on top | kg | $ |
|---|---|---|---|---|---|---|---|---|
| Chimera, stock | `RCSCluster04` | 1.25 | 1.35 | 228 | 1 | 1% | 16.5 (stock) | 7,000 (stock 12,370) |
| Obuya Jiko | `Jiko` | 1 | none | - | 1 | - | 20 | 4,000 |
| Bellandi Saetta N, the needle | `SaettaNeedle` | 1.6 | 1.4 | 341 | 1, paired 1.05 | 0.33% | 45 | 9,000 |
| Bellandi Saetta S, the spike | `SaettaSpike` | 1.6 | 1.4 | 341 | 1, paired 1.05 | 0.33% | 45 | 9,000 |
| Halcyon-Reyes Serenade | `Serenade` | 1.5 | 1.6; performance 1.75 | 519; 686 | 1 | 0.33%; 1% | 70 | 20,000 |
| Tsukuyo Nue | `Nue` | 1.5 | 1.5 | 416 | 1 | 0.6% | 80 | 19,000 |
| Tsukuyo Nue Pro | `NuePro` | 1.5 | 1.5 | 416 | 1.1 | 0.6% | 85 | 32,000 |
| Osei-Brandt Shire | `Shire` | 4.5 | 1.35 | 821 | 1 | 0.33% | 180 | 38,000 |
| Osei-Brandt Cob | `PeroxideJet` | 1.75 | none | - | 1 | - | 50 | 12,000 |

The kilowatts are worked out from the factor, at full thrust on one axis on cold gas. All but the Chimera take hot gas. The Cob is the peroxide jet of 0.13.0 and the HTP Thruster of 0.15.0; its key is the old one, since it is in saves. Its valves need no power, so it is never off and cannot be switched off.

**Shapes.** `o` outside the hull, `w` in the wall, `r` in the room, `.` not the part's own: free to walk on or put something else in.

```
Jiko  Saetta N  Saetta S  Serenade  Nue, Nue Pro  Shire  Cob
 o      .o.       .o.        oo        oo..        ooo    oo
 w      .w.       .w.        ww        orww        www    ww
 r      rrr       .r.        rr        .wrr        rrr    rr
        .r.       rrr        r.        .wr.        r..
                             r.                    rrr
```

- The Nues go across a cut corner of the hull with two tiles of straight wall each way.
- A straight jet also wants the tiles beside and before its exhaust clear of anything solid when it is put in, as the stock ones do. The exhaust of a jet beside it is no hindrance.

| Heater | Key | Picture, tiles | Solid | Bottles | Rating, kW into gas | Enough for how many Jikos | Into its room | kg | $ |
|---|---|---|---|---|---|---|---|---|---|
| Bellandi Barrel Heater | `HeaterBarrel` | 1x3 | all | - | 700 | 1.5 | 0.5%, 3.5 kW | 35 | 6,000 |
| Tsukuyo Heater Module | `HeaterModule` | 1x3 | all | - | 900 | 2 | 0.5%, 4.5 kW | 45 | 10,000 |
| Obuya Kiln | `HeaterKiln` | 2x3 | all | - | 1,700 | 3.7 | 0.33%, 5.6 kW | 80 | 11,000 |
| Tsukuyo Orochi, an intake too | `HeaterOrochi` | 3x3 | the middle one | 3: middle of the left, right and bottom sides | 1,050 | 2.3 | 0.5%, 5.3 kW | 80 | 42,000 |
| Bellandi Compressore, an intake too | `HeaterCompressore` | 2x3 | the middle row's two | 1: bottom right | 350 | 0.8 | 0.5%, 1.8 kW | 45 | 6,500 |

The Orochi is made from the stock Hydra and the Compressore from the stock Kang. Each does all its stock part does: it feeds any number of jets, and bottles, fittings, hoses and station fill work on its bottle tiles as on a stock one's [tested in the game's placing and gas code].

**Figures we chose** because the author's table has none:

- *Shop odds,* on the scale in [AVAILABILITY.md](AVAILABILITY.md). Ordinary (27% of restocks): Jiko, both Saettas, Barrel Heater, Heater Module, Compressore. The Cob has the 25% it had in 0.18.0. Specialist (12%): Serenade, Nue, Shire, Kiln, Orochi. A rare find (3%, since 0.26.0): Nue Pro. One or two at a time, each as often, of the Jiko, the Saettas, the Cob, the barrel and the module; one of the others [tested]. Which shops: [AVAILABILITY.md](AVAILABILITY.md). Damaged at K-Leg's Scrap Kiosk: 10% and 3%.
- *Work, toughness and valve power* are the stock part's.
- *The socket* is on the tile where the picture has it: barrel and module at the bottom, kiln bottom right, Orochi in the middle, Compressore on its right body tile.

**To add or change one:**

1. Its line. A jet: key, stock part whose work and jobs it takes (the S-Lift or the CL-03), name, description, shape, the tile power comes in at, the tile it is worked from, strength, the factor its own heater gives (1 for none), the share of its draw that goes into the room, kg, $, chance, how many. Tiles are counted from the shape's upper left, 0,0. With no tile for power its valves need none. Then only if wanted: `gain`, what its nozzle multiplies the result by; `packed`, how many tiles wide it is when loose (2 if left out); `twin`, the key of the other half of its pair; `hard` and `hardLeak`, factor and share in a performance mode. In the description {0} is its factor alone, {1} its kilowatts, {2} the kilowatts of heaters that bring its gas to the limit, {3} and {4} the first two in performance. A heater: key, stock part, name, description, shape, the column its gas leaves by, the tile of its socket, the tiles of its bottles (with any it is an intake too), its size loose, rating, share into the room, kg, $, chance, how many.
2. Its pictures in `res/`: `ItmTs<key>` with nothing, `Dmg`, `Loose`, `DmgLoose`, `n` and `Loosen`, and `Off` for one that takes power; and their entries in the art manifest. A heater's top 14 rows of pixels hold only its own pipe, as it stands alone (section 9).

Nothing else: tile lists, jobs, conditions, work, toughness, valve power, texts, shops and scrap follow. The parts tests have the eight shapes written out, and a new jet needs its own there (`ElectrojetTests.cs`, `JetPlaceRun.cs`). Keys must not be changed once a save has the part in it.

- **Heat and factor:** factor = square root of (1 + heat / 305 kJ for each kilogram). 305 is 1.04 kJ/kg K x 293 K. It is in one place (`Torch/JetStream.cs`), so a changed line moves the power, the texts and the panel [tested].
- **Work and valve power** are the stock part's for each tile it fills, toughness the stock part's.
- **1.75 is 897 K,** and 458 kW for each unit of strength.
- **Full thrust** is a full order on one axis, 0.728 kg/s for each unit of strength. The game adds the size of a forward, a sideways and a turning order [code], so all three at once burn three times the gas, and take three times the heat.
- **Electricity for each kilogram of gas:** 0.070 kWh at 1.35, 0.081 at 1.4, 0.106 at 1.5, 0.132 at 1.6, 0.175 at 1.75. A full 81 kWh battery, less the tenth it keeps, heats 1,047, 897, 689, 552 or 417 kg. A stock canister holds about 375 kg of nitrogen.
- **Shops.** A jet is sold wherever the stock jet it is made from is: the Jiko with the S-Lift, the others with the CL-03, the Nues too, since only one shop has a Chimera [data]. The heaters are sold wherever the Jiko is. These are furnishings kiosks. The Cob is the exception, by the author: at the supply kiosks beside the peroxide intake and tank, as before, 25% of restocks, one or two at a time (`AvailabilityModel`). Damaged ones at K-Leg's Scrap Kiosk [tested].

## 3. The parts

Made in `Torch/Game/ElectrojetParts.cs`, five forms for each line (four for the Cob, which is never off), in one batch with the tanks and fittings. If any of it cannot be made none of it is added, the Chimera is left stock, and the log says why.

- Each has its stock part's jobs and switching by power, under a mark of its own, and tile lists made from its shape by the stock jets' rules [tested].
- To the game a head is a jet at its nozzle's gain, 1.1 for the Nue Pro and 1 for the rest. Only our code makes it hot.
- **The Serenade's mode** is on its menu, "Set to Stock" and "Set to Performance", one at a time. It is a mark on the part that the game carries from form to form, so it is kept when the jet is broken, taken out, sold or saved [the mark and what it does tested; the menu untested]. No other jet has one.
- **How they go in** is tested with the game's own `Item.CheckFit`, `CondTrigger.Triggered` and its turning of tile lists, on a wall and a cut corner whose tiles have the marks the game's walls and floors lay, all four ways round (`Tests/JetPlaceRun.cs`) [tested]:
  - Each goes in, and is kept out by a fixture on any of its own tiles, by wall where it wants none, and by no wall where it wants some.
  - The tiles left free are free: walkable, and a one-tile fixture stands in each.
  - **The Saettas nest.** Four along a wall, needle and spike in turn, two tiles apart, go in in all 24 orders, either kind first. Each comes out and goes back beside the others. Two of a kind do not go that close, nor one of each a single tile apart.
  - Jikos, Cobs, Serenades and Shires go side by side with no gap.
- **Reach.** Each is worked from a free tile beside its room side; it can be seen from there, and is within the three tiles a job allows. The Shire can be worked from below and from both tiles inside its C. By default the game looks from a part's middle, which for a jet two tiles wide is the seam between two wall tiles, and nobody could see it: so ours have their own point for that [tested with the game's own line of sight; a crew member doing it untested].
- **Power.** A conduit lies under the socket's tile and leads out from there on every shape [tested]. The dark socket in each picture is on that tile.

**There is no mirror in the game** [code]. A part can only be turned (`Item.RotateCW`). The one `bMirror` is for pictures of worn things (`JsonSlotEffects`). So the Shire opens to one side and the Serenade's tail hangs on one side. A mirrored twin of each would take:

- a second set of forms with the shape, socket and working tile mirrored, and flipped pictures. In the normal maps the left-right channel has to be turned round as well, or the light falls from the wrong side;
- either a shop line of its own, or, better, the same loose part with a second install job that gives the other hand. Uninstalling both would give the one loose part. That needs new code in the job making, which now gives each loose form one fitted form;
- entries in the art manifest and shapes in the tests. No new figures. Not built.

- **The barrel, the module and the kiln** have the Kang's work and jobs, but are no intakes to the game and have no place for a bottle. They stand on floor alone and need no wall. The two intakes are intakes like any other, and solid only on their bodies: people walk over their pipes and bottle tiles [tested in the game's own placing, all four ways round].
- **Two Compressores facing each other can share the row their outlets are on,** as the author laid them out: "a 3x2 with top intake left, empty space to right, 2 across, then output row bottom right." The game lets a third go beside them [tested, all four ways round].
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
- **A burn whose power is not all there fires cold,** at its nozzle's gain alone. It never fails to fire for that.
- With the network quite dead the valves have no power either, and the head is off, as every stock jet and intake is [code].
- The battery's own load readout shows the burn as an average over its last ten seconds, as it does for everything [code; what we tell it is tested].

## 5. One stream of hot gas

All heat is counted in kilojoules for a kilogram of gas, whatever it comes from (`Torch/JetStream.cs`) [all of it tested as sums, and in the game's own flying code].

1. **The jets that take hot gas share one stream.** Every other jet, the stock ones and the Chimera, burns ordinary gas as it comes.
2. **How hot it is depends only on what is fitted and working,** reckoned at full thrust on one axis. It is the same for a gentle order and on two or three axes, so the console's figure is what the jets do. The harder burn takes more gas, peroxide and power, in proportion.
3. **Peroxide first,** strength 3.5 for each working intake. It brings the heat of factor 1.8 and draws no heating power. **To burn ordinary gas only, switch the intake off:** "Switch Off" on its menu, or a wall switch linked to it [tested as sums and marks; the menu untested]. Ordinary gas makes up the rest, and heat and mass add up: with half of each the stream is at 1.46.
4. **The ship's heaters** come next, all their kilowatts into the one stream, **up to a factor of 1.75** (`JetStream.Limit`), however many there are.
5. **A jet's own heater adds its heat to what arrives,** up to the same 1.75, and draws only what it adds. So a Nue, 1.5 alone, gives 1.64 on gas the ship's heaters have brought to 1.2, and 1.75 from 1.35 on. With 1.75 arriving its heater draws nothing.
6. **Peroxide's gas stays at 1.8.** Heaters add nothing to it and take nothing from it. Mixed with ordinary gas the heats mix by mass, and heaters bring such a mixture to 1.75 and no further; a mixture already past that is left as it is.
7. **A gain is the nozzle's:** it multiplies the result, costs no power, and is there cold too. The Nue Pro's is 1.1: 1.65 alone, 1.93 at the limit, 1.98 on peroxide. A Saetta's is 1.05 while one of the other kind that is on stands beside it: the same wall, facing the same way, two tiles along, on either side. So 1.47 alone, 1.84 at the limit, 1.89 on peroxide. It counts once, however many neighbours; none from one that is damaged, off or of the same kind [tested, all four ways round]. On ordinary gas a gain is the only way past 1.75.
8. **A row of heaters gives no bonus,** joined or not.

The sums are checked against the author's design page (`thrust.js`, not in this repository) over 5,000 random rigs, the same to a hundred-thousandth; 60 of them are written into the repository's test [tested].

- **Heat is paid for as it is used.** Three axes draw three times the power, and more than the label on a heater says. If it is not there the burn is cold.

| Working aboard, four Jikos | They give |
|---|---|
| nothing | 1.0 |
| 700 kW, a barrel | 1.33 |
| 900 kW, a module | 1.41 |
| 1,400 kW, two barrels | 1.60 |
| 1,700 kW, a kiln | 1.70 |
| 1,830 kW or more | 1.75 |
| one peroxide intake | 1.72 |
| two peroxide intakes | 1.8 |

- **On peroxide alone** the ship has the strength its intakes can feed, 3.5 each, however many jets it has.
- **The mean factor.** The game takes the plain mean over a ship's jets, whatever their strengths [code]. That gives some of a hot jet's heat to a stronger cold one beside it. **On a ship with a head of ours that is on, the mean is taken by strength,** so each jet gives its own thrust and no other's [tested beside CL-03s and Washburnes, hot, half hot and cold].
- **Any other ship keeps the game's plain mean,** one with only stock Chimeras too [tested]. That is on purpose: the Chimera is a stock part, and a ship with nothing of ours should fly by the game's rule. So the first electrojet on a ship with mixed stock jets also puts those at their own thrust: an S-Lift with a CL-03 goes from 3.09 to 3.19.
- **Carbon dioxide and nitrogen are one gas here,** as they are to the game's jets.

## 6. The heaters

- **The heater units that are on and have power make one rating for the ship,** wherever they stand and whatever they are joined to. No link to a jet or an intake is needed, and gas from any intake is heated. The draw is shared among them by rating.
- **When they are on.** Once a second each heater, in a jet or not, is looked at. A cold one comes on when there is power for **five seconds of all of them** at full thrust on cold gas; a hot one stays on while there is one second's worth. One that cannot pay for a burn is cold at once, and the others carry on. The gap keeps the console from flickering: in a minute's burn on a failing battery each head changes over once [tested].
- **Why not in a straight line.** The energy in a kilogram of exhaust goes with the square of its speed. Half the heat in a straight line would give 1.3 and throw away part of what was paid for; this way it gives 1.334. 60 random ships, worked back from what they got, drew the heat in their gas, each room's leak, and no more [tested].
- **Each heater's leak goes into its room on top** (section 2; what that does to a room is in section 11). Heat from a long step, on a plotted course or a skip, is shared between the air and the walls as it would have been had it come evenly, so the room ends up as warm as in real time, and never hotter [tested with Ad Aspera's own room sums, steps of 0.1 to 300 s].
- The Orochi and the Compressore are ordinary intakes with a heater that counts like any other. Switched off, broken or without power they feed nothing, as a stock intake does.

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

## 9. How the pictures join

Looks only. It changes nothing in how the heaters work, there is no pipe to lay and no part for it. The rules are in `Torch/PipeModel.cs`, the ship's side in `Torch/Game/HeaterPipes.cs`. The author's art and the two scripts that came with it are the reference.

- **What joins.** Heaters of one ship that stand side by side, turned alike, with their outlet ends level; and rows that stand head to head. Any kinds mix. Heaters a quarter turn apart, back to back, or with a tile between do not join, and none joins a heater on another ship.
- **What it looks like.** One pipe runs from the leftmost outlet to the rightmost, and all the gas goes down at one place, its left end: left and right as the lower of the two rows sees it, or a single row on its own. A row on its side is looked at from the side. The red mark at the right foot of a barrel or a module goes when a heater touches it there.
- **Two Compressores over one shared outlet row** have pieces of their own, with the pipe on that row and half of it in the picture of each.
- **When.** A ship's heaters are looked at when one of them comes, goes or changes form, and at no other time: that covers installing, taking out, turning, breaking, mending, switching and loading, which to the game are all the same thing [code]. One that is switched is drawn with its pipes at once, before the next frame. A frame with nothing changed costs one comparison.
- **How a picture is made.** A heater's top 14 rows of pixels, 17 for a Compressore over a shared row, are cleared and laid again from `ItmTsHeaterPipes.png`, one tile column at a time; the same for the normal map, whose directions are turned round for the upper row. On, off, broken and worn pictures all get the same pipes. Each is made once, the first time a heater wears it, and kept with the game's own pictures.
- **Alone, loose or being placed** a heater shows its own picture from `res/`. **If anything fails,** all of that ship's heaters do, and the log says so once.
- **The sheet** `ItmTsHeaterPipes` (256x144, and `n` for the light): 62 columns of 16x28 between two rows, from y 112 14 columns of 16x18 for a shared row, and from y 130 the top of the Orochi's body without its pipe, which reaches up among the pipes. The list of names at the top of `PipeModel` is their order.
- **One column was not in the art as it came:** two Compressores half a width apart have both outlets on one tile of the shared row, and the export's list left that out. It was drawn with the art's own script, which gives the other 13 as they came, to the pixel.
- **Three pixels are lost** in some of the shared rows: the tip of the small yellow arrow, where the leftmost outlet has no heater across from it. It would lie a pixel outside the heater's own picture.

## 10. Info panel

- **Heat**, on every jet of the family and the Chimera: what it gets out of a kilogram now, on any order: "1.75 times plain gas", or "cold".
- **Limited by**, on the same jets: what keeps that from being more: "nothing", "too few heaters", "1 heater off", "too little hot gas" for one on peroxide with ordinary gas in it, "nothing makes hot gas", "no power for the heaters", "not enough power" for its own heater, "computer is flying".
- **Mode**, on a Serenade: "stock" or "performance". Its help text gives both factors and what each puts into the room.
- **Pair**, on a Saetta: "yes, with a Bellandi Saetta S", or "no".
- **Heater**, on a standing heater: "hot", or "cold" and why: not enough power, no jet for hot gas, computer flying.
- **Ship's heaters**, on a standing heater: what all those that are on are rated for, "1,050 kW".
- **Jets can use**, on a standing heater: what would bring every jet to 1.75, "1,830 kW". Because the gas is one stream, it goes by the jet that has the least heat of its own.
- **Last burn**, on a standing heater: what it drew the last time the jets fired, or "none yet".
- **Feeding**, on a peroxide intake: "2 jets, before ordinary gas", or why nothing: "switched off", "no power", "tank empty". Its help text says how to stop it. With only stock jets aboard: "nothing: no jet for hot gas".
- **The nav console's reserves panel** says "jet gas x1.47" under the ship's power: the push in the ship's hot gas, plain gas being 1, wherever its heat comes from. 1.75 is all that heaters can give. What a jet's own heater adds is not in it, but on that jet's panel. "jet gas x1.47, 1 heater off" when a fitted unit is broken, switched off or short of power [the words tested; how they sit on the panel untested].
- **A ship on which nothing is meant to heat the stream has no such line:** no jet that depends on it (Jiko, Cob), no gas heater and no peroxide. A ship with only Serenades would else always say "x1.00", as if something were wrong. Ours, for the author to judge.
- Panel and console both round down, so 1.75 is enough and nothing less is.

## 11. Does the family make sense

Push at full thrust on one axis, an S-Lift's being 1. "Alone" is on its own heater and cold gas. "At the limit" is on gas the ship's heaters have brought to 1.75, or as much of it as its own heater leaves to them. The CL-03 is beside them because it already gives 1.25 with no heat at all.

| Jet | Push cold | Alone | At the limit | On peroxide | Wall tiles | $ for each unit of push, alone | Heaters aboard to reach the limit, kW |
|---|---|---|---|---|---|---|---|
| CL-03, stock | 2.19 | 2.19 | - | - | 2 | 3,720 | - |
| Chimera | 1.25 | 1.69 | - | - | corner | 4,150 | - |
| Jiko | 1 | 1 | 1.75 | 1.8 | 1 | 4,000 | 458 |
| Saetta, unpaired | 1.6 | 2.24 | 2.8 | 2.88 | 1, and one between | 4,020 | 391 |
| Saetta, paired | 1.68 | 2.35 | 2.94 | 3.02 | 1, and one between | 3,830 | 391 |
| Serenade | 1.5 | 2.4 | 2.63 | 2.7 | 2 | 8,330 | 167 |
| Serenade, performance | 1.5 | 2.63 | 2.63 | 2.7 | 2 | 7,620 | none |
| Nue | 1.5 | 2.25 | 2.63 | 2.7 | corner | 8,440 | 270 |
| Nue Pro | 1.65 | 2.48 | 2.89 | 2.97 | corner | 12,930 | 270 |
| Shire | 4.5 | 6.08 | 7.88 | 8.1 | 3 | 6,260 | 1,238 |
| Cob | 1.75 | 1.75 | 3.06 | 3.15 | 2 | 6,860 | 801 |

- **Any heat aboard helps every jet that takes it.** At 0.15.0 the ship's heaters did nothing for a jet with a heater of its own until the gas was hot; now one Compressore (350 kW) takes two Serenades from 1.6 to 1.75, and one Kiln six Nues.
- **The Saettas have a place without hot gas now:** alone one pushes a little harder than a CL-03 for $900 more, on 11% less gas for the same push.
- **The Serenade in performance is a Jiko and its heater in one part.** It gives 2.63 for $20,000 with no floor taken but its own. Two Jikos and a Heater Module give 3.48 for $18,000, on two tiles of wall and three of floor.
- **Heat for the money:** Kiln $6.5 for each kW, Barrel 8.6, Module 11.1. **For the floor:** Module 300 kW a tile, Kiln 283, Barrel 233. The two intakes cost more for each kW, since they are intakes too.
- **The Cob** still wants peroxide or a lot of heaters; without either it pushes less than a CL-03 for more money. On one peroxide intake two of them give 6.3.

- **What a kilogram of push costs,** at base prices [data], the electricity left out (a full 81 kWh battery is good for 400 to 1,000 kg):

| Propellant | $ a kilogram | Cold | At 1.35 | At 1.5 | At 1.6 | At 1.75 | At 1.93 | At 1.8 | At 1.98 |
|---|---|---|---|---|---|---|---|---|---|
| Nitrogen | 4.10 | 4.10 | 3.04 | 2.73 | 2.56 | 2.34 | 2.13 | - | - |
| Peroxide, at its trial price | 5.00 | - | - | - | - | - | - | 2.78 | 2.53 |

  Those two are all a player can buy. Carbon dioxide has a price in the game's code ($1.30), but no shop lists a canister of it, the refuel kiosk's RCS row sells only nitrogen, and no market offers it [code, data]. It is found or collected gas.

- **At $5 peroxide costs less than cold nitrogen and more than hot.** A jet at 1.8 pays $2.78, about what a Nue pays for nitrogen on its own heater at 1.5 ($2.73), and more than a Jiko on enough heaters ($2.34). At $2.40 it was the cheapest of all. What it still has over nitrogen is that it needs no heater and no power: a ship with small batteries can use it. Against it: a price up to four times that at the Venus aerostats, a tank that must stand at the intake, and an intake that takes five tiles of floor beside its tank for strength 3.5.
- **A narrow jet on peroxide.** The author turned down a peroxide jet one tile wide with an intake as compact as a Kang ("Either the intake is big; or the jet is big. Not both"). A Jiko on peroxide is one tile wide at 1.8, so the intake is now the big one: 3x2 with its tank.
- **On batteries, a small ship can use them for range.** A Volatile Blue (4,592 kg dry and wet) has 749 kg of gas, which takes 131 kWh to bring to 1.75, of the 146 its two batteries can give. At full thrust on one axis four Jikos empty one battery in 143 s, on three at once in 48. Fewer heaters are the lower gear: half the heat keeps 1.42 of the 1.75.
- **An electrojet buys range.** Against a CL-03 a Nue on its own heater saves 0.17 kg of gas for each it would burn, 68 cents of nitrogen at base price. The $10,860 more it costs comes back after about 16,000 kg, 42 canisters.
- **On a reactor ship the power is free** (section 4), so there only price, room and wall count.

**What the leak does to a room.** Four Jikos fire for five minutes on one Kiln at full draw, in a sealed 3x4 room at 20 C and one atmosphere with nothing cooling it: 5.6 kW go into the room. Its air ends 58 K warmer and its walls 8 K [tested with Ad Aspera's own room sums; not flown]. That is 78 C, just under the 85 C where Ad Aspera shuts equipment down. Two such heaters at work in a room as small and sealed would pass it [calculated]. At 0.15.0's tenth of a percent the same burn gave about 15 K. A larger room, an open door or a cooler makes it milder. The heater itself is not shut down by it, only what else stands there.

## 12. Checks

- `tools/torch-tests.sh`: the table, what a battery lends, when a heater comes on, and the stream: the same heat on any order, heat adding up to the limit, 60 random rigs with the design page's own answers, a gain, peroxide alone, mixed and topped up, 300 random ships burnt to the last drop.
- `tools/torchship-tests.sh`: every form, tile, job, power entry and shop line, and the Chimera's changed lines (`Tests/ElectrojetTests.cs`); the shapes in the game's own placing (`Tests/JetPlaceRun.cs`); the jets in the game's own flying, power and plotted-course code, and the Saettas' pairs (`Tests/ElectrojetRun.cs`), and on peroxide (`Tests/PeroxideJetRun.cs`); and what each heater is told to look like as heaters come and go (`Tests/PipesRun.cs`). Stock ships without a Chimera fly to the last bit as before.
- **The pipes:** 60 random layouts of up to 30 heaters, in the four turns, put together from the mod's own pictures and compared with the art's own script, whose answers are written in the test as checksums and single pixels (`Torch/Tests/PipeTests.cs`). Before that 3,000 layouts the same way. Every pixel and every normal agrees, but for the three of the arrow (section 9).
- In the placing tests the marks a fitted part lays on its tiles are put there by the test, from the part's own list, since the game finds those tiles with a ray.
- Not checked: anything that needs the running game.

## 13. Play test

**Take a peroxide intake out before updating** (PEROXIDE.md, section 13).

*The pipes*

1. Install a Barrel Heater, then a Heater Module on the tile to its right, then a Kiln beside that. Does one pipe run along the three, with one way down at the left end? Does it join the moment the part is finished?
2. Build a second row head to head with the first. One shared pipe between them?
3. The same rows turned a quarter, and turned about. Do the pipes still meet at the tile edges, and does the light on them look right?
4. Switch one off and on again, cut the power to the row, break one, mend it, take the middle one out. Do the pipes follow each time, with no flicker and no blank part? Does a worn heater's damage show over its pipes?
5. Two Compressores facing each other over one row that both have their outlets on, then a third beside them, then two set half a width apart. Can you place them so? Can crew reach and work on each?
6. While you place a heater, and lying loose, it should show its lone picture.
7. Save, load, and dock (which can turn the ship): the same pipes?
8. The log: no line that says "Joining the pipes of a ship's heaters failed".

*The heat*

9. Four Jikos on a Kang with a canister, and one Barrel Heater beside a conduit with charged batteries. The nav console says "jet gas x1.33", standing still and on any order. Add a second barrel: x1.60. Swap both for a Kiln: x1.70. Add a barrel to it: x1.75, and more changes nothing.
10. Switch one off: the console says "1 heater off" and the thrust drops. Does each heater show about its rating as its last burn?
11. How warm does the heaters' room get in a long burn? Try it with the door shut and nobody inside: a small sealed room should go up by some 60 degrees in five minutes.
12. An Orochi with three canisters, and a Compressore with one, each as the ship's only intake: do they feed stock jets and ours like a Hydra and a Kang? Do hoses, fittings and station fill work on their bottle tiles? Can crew walk over their pipes?
13. Info panel, each jet alone: Saetta 1.40, Serenade 1.60, Nue 1.50, Nue Pro 1.65, Shire 1.35 "times plain gas". Then with a Kiln: a Nue rises to 1.75 and a Nue Pro to 1.92, and the Nue's own draw falls.
14. **The Serenade:** choose "Set to Performance" on its menu. The panel says "performance" and 1.75. Uninstall it, put it back, save and load: still performance? Is its room warmer after a burn? "Set to Stock" again.

*The jets*

15. **Placing.** Fit one of each beside a conduit. Do the pictures sit on the tiles the game marks, turned each way? Does the power reach the dark socket? Do the Nues go across a cut corner?
16. **Saettas.** Put a needle, a spike, a needle and a spike along one wall, two tiles apart. Do they lock without overlapping? Click on each: does the game pick the right one, since their outlines overlap? Panel: "yes, with a Bellandi Saetta S" and 1.47. Switch one off, then uninstall it: do its neighbours drop to 1.40 within a second, unless they have another?
17. Can the crew install, repair and take out each, the Shire from inside its C and from below? Walk through the free tiles of the Nue, the Serenade and the Shire, and stand something in them. The Nue's picture has a small bracket over a free tile outside: does it look right with something there?
18. Nav console: note acceleration and delta-v. Cut the conduit: both drop within a second, the panel says "cold" and "Limited by: not enough power" (a Nue Pro still 1.10), the glow in the picture goes out, and with its valves dead as well the head turns off. Join it again.
19. Run the battery down with burns: the jets go cold at a tenth of its charge, the lights stay on, and the readout changes once.
20. Fly with them beside CL-03s.
21. Two Cobs on one peroxide intake, with no heater and no wiring: "jet gas x1.80", nothing drawn, peroxide goes first and the gas stays. Choose "Switch Off" on the intake's menu: within a second or two it says "switched off" and the jets burn ordinary gas, cold. "Switch On" again. Four of them: x1.45 without heaters, up to x1.75 with them.
22. Peroxide aboard and only stock jets: the intake says "nothing: no jet for hot gas", and the console does not count the peroxide.
23. Look at a Chimera in a shop: $7,000 before the region's factor, and it says it heats its own gas a little.

*Saves and long flights*

24. Load a save with a peroxide jet from an earlier build: it stands where it did, now an Osei-Brandt Cob with 1.75 of thrust, fires with no conduit, 1.80 on peroxide, and no propellant is gone.
25. Reactor off, plot a course on RCS of more than 5,000 km and fast-forward: does the battery go down with the gas? Cut the power on the way: does the course end with the autopilot alarm?
26. Save, load, and look again: same gas, same charge, Saettas still paired, Chimera still 1.35. Then load the save without the mod: the Chimera is stock.
27. Watch a Volatile Blue or a Station Tug at work: does it still get about?
