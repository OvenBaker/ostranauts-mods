# Stage B: the cooling sleeve, cold station filling and the cold flood

How the sleeve is made, where its heat goes, what a station fill does with it, and what the cold flood needed. Written for game version 1.1.0.13, in the manner of [STAGE-A.md](STAGE-A.md). Nothing here has been seen in the game yet: everything marked [ours] is read in our code or tested outside the game.

Marks: **[code]** read in the game's code, **[data]** read in the game's data files, **[ours]** what our mods do, **[assumed]** not checked.

## 1. The sleeve is a thing of its own

- Four sizes: 1x1 for the stock 787-litre canisters, 1x2, 1x3 and 2x2 for our tanks. There is none for the 3x5. Each has the stock air pump's five forms (off, running, loose, damaged, damaged and loose), copied with `Family` as the L-pump is, less the pump, its panel, its wiring and its lamp [ours: `SleeveParts.cs`].
- **It is a fixture installed on the tank's tiles, not something fitted to the tank by an action.** The pressure valve is a mark on the vessel; that suits a small part with no power. A sleeve needs power, wear, repair and uninstalling, all of which the game gives to an installed thing and to nothing else. It also means nothing that happens to the tank can lose it: a tank that breaks, is uninstalled or is redesignated is replaced by another definition [code: `CondOwner.ModeSwitch`], and the sleeve is not part of it. The player gets it back by uninstalling it.
- Its installed forms put one mark of their own on their tiles (`IsTsSleeveTile`) and are kept off only by that mark and by walls, so tank and sleeve can go down in either order, and either can be taken up first. A conduit can run under both [data; tested].
- It is drawn above the tank and below a fitting's head: depth 0.55 between 0.5 and 0.6 [data; tested]. Which of tank and sleeve a click picks first was not checked [assumed: the game cycles through what is on the tile].
- **Which tank it is on is where the two stand.** Once a second each sound sleeve looks for a vessel of its size with the same centre, lying the same way or half round [ours: `Sleeves.cs`]. Nothing about the pairing is saved. A loose tank standing exactly under it counts. With no tank under it, a powered sleeve idles at Ad Aspera's trickle for a device with nothing to do.
- Controls are four actions by hand: Set to 130 K, Set to 180 K, Switch Off, Switch On. The setting (`IsTsSleeveDeep`) and the switch (the game's `IsOverrideOff`) are saved and carried through every change of form [data: `bPersists`; tested]. A new sleeve is on 180 K.
- Its power comes in at the centre of one of its tiles, so a conduit must reach that tile: the middle one on the 1x1 and 1x3, the bottom one on the 1x2, the bottom left one on the 2x2, as pictured.

## 2. The heat

The physics is Ad Aspera's; Torchship only says which vessel wears a sleeve and what is on it.

- **The way in** is `AdAspera.TankJackets` (public): `Fit(vessel, head, W/K, W, set point)`, `Idle(head)`, `Clear(vessel)`, `On(vessel)`, `FillTemperature(vessel)`. Ad Aspera fits none itself, and nothing is saved there. A vessel with no jacket goes through the same statements as before: every new line is behind a check that finds nothing [ours: `VesselThermalPatch.HeatExchange`, `Equipment.Adjust`, `StationRefuelPatch.Settle`].
- **The jacket** replaces the vessel's bare surface (convection and radiation) by one figure: 0.7 W/K on a canister, by surface for the rest (1.19, 1.51 and 2.03 W/K).
- **The head** takes at most 500 W out of the tank's shell, the same for every size, down to the set point. Electricity follows the coolers' rule: half the ideal, plates 10 K beyond each side. The two are the same to the last digit [tested against `CoolerPatch.Cop`].
- **Everything goes into the room**: the heat it moves at once, the electricity when it is drawn, as any equipment's.
- What the device is charged is worked out each second. Its rated draw is 782 W (500 W of cooling at 180 K from a 293 K room); pulling down towards 130 K it draws up to 1.5 kW.
- **Without power** (or switched off) the jacket still insulates. **Damaged**, it does nothing: the tank warms at Ad Aspera's bare rate, which is what the page asks for.
- **Without air.** In a sealed room with no air the heat goes into the room's walls and deck, as Ad Aspera already does for all equipment, because a head bolted to the deck still has the deck to warm. In the open there is no room to keep a temperature, so the head is taken to sink its heat into the hull at the temperature Ad Aspera gives the ship's surroundings, and the heat is gone. It does not stop working in vacuum: it is a heat pump on the structure, not a fan.
- It works in a time skip the same way, in Ad Aspera's one-minute steps [ours; the arithmetic tested at both step lengths].
- Reactor fuel and coolant tanks are untouched. If Ad Aspera's thermal setting is off, the sleeve does nothing.

Worked through outside the game, on a stock canister of nitrogen:

| | Page | Code |
|---|---|---|
| Heat to take out, 293 K to 180 K | 56 MJ | 56.0 MJ |
| Time at 500 W | 34 hours | 33.9 hours |
| Into the room as it goes | 0.6 to 1.3 kW | 0.57 to 1.28 kW |
| Holding 180 K | 125 W | 124 W |
| Holding 130 K | 340 W | 348 W |
| No power, filled at 180 K: to the burst margin | days | 48 hours, at 199 K |

The 130 K figure differs because the page rounds the leak and the head's efficiency; neither was bent.

The bigger tanks take longer with the same 500 W head. Full of nitrogen, from 293 K, by the same sums:

| Size | To 180 K | To 130 K |
|---|---|---|
| 1x1 | 1.4 days | 2.1 days |
| 1x2 | 3.3 days | 5.3 days |
| 1x3 | 5.0 days | 8.2 days |
| 2x2 | 6.9 days | 12.3 days |

## 3. Station filling

- **A tank whose sleeve is running leaves the station at the sleeve's set point, full to its rating at that temperature, in one purchase.** The author: "Sleeved tanks are filled cool. They don't even charge you for the cryo!" A warm, full canister takes another 235 kg of nitrogen and leaves with 610 kg at 180 K, or 844 kg at 130 K; the gas already in it and its shell are chilled free. The pull-down of section 2 is only for gas the ship fills itself.
- **The bill counts kilograms.** The kiosk's rows add up what each tank holds at the temperature the fill leaves it at, so the crew pays for the gas added and nothing for the cold.
- **Buying part of the quote** still chills every tank that is given any of it. **Buying nothing chills nothing**, and neither does a purchase that runs out before it reaches a tank (marked tanks come after attached ones).
- A tank colder than its set point (chilled to 130 K, then switched to 180 K) is also filled at the set point, so it is not over its rating once it has warmed to it.
- The chilling is done as the gas goes in, because the game checks for bursting the moment gas is added [code: `GasContainer.Run`].
- **A sleeve that is off or without power** means a warm fill: Ad Aspera warms the tank to the room's temperature and lets out what is over its rating. The row counts the tank at that temperature, so no gas is sold that would be let straight out.
- It covers every vessel on the O2, N2 and RCS rows, attached or marked, whichever gas, because all three rows are built by one routine [ours: `StationFill.Add`]. No row sells CO2.
- A vessel with no sleeve is quoted to the last bit as before [tested, 20,000 cases].
- Left as it was: an **unsleeved** tank that happens to be cold (just drained, say) is quoted at its own temperature, but Ad Aspera warms it and lets the surplus out, so the crew pays for a little gas it does not get. This was so before the sleeve.
- The game's own manoeuvring-gas gauge takes 293 K for a full tank [code: `Ship.GetRCSMax`], so a cold-filled tank reads over 100 %.

## 4. Relief and bursting

Both follow from the pressure, and needed no change [ours, read; the sums tested].

- A tank filled at 180 K and left to warm would reach 67 MPa at 293 K. Ad Aspera lets damage start at 1.1 times the rating plus 150 kPa, 45.7 MPa, which it passes at 199 K.
- With a pressure valve on RATING it starts to bleed as soon as it warms, and at 293 K holds an ordinary 375 kg. The other 235 kg goes into its room, or overboard from a vent target.

## 5. The cold flood

What was followed, from canister to hull:

- The pump takes gas at the canister's temperature and blends it into the room by moles, so it arrives cold [code: `GasPump.Pump`]. Ad Aspera cools a tank further as it empties, so the later gas is colder than the set point.
- The room's walls and deck give their heat to that air [ours: `RoomThermal.Step`], and a battery's fans work again once there is air to blow [ours: `BatteryThermal.Step`].

Two things stood in the way, both fixed in Torchship:

- **The L-pump could overshoot its ceiling.** The 300 kPa ceiling was checked before a step, not during it, and off a full canister one second's pumping adds over 100 kPa to a 20-tile room. A step is now cut to the share that just reaches the ceiling. The same cut applies to a pressure valve fitted as a regulator.
- **Nothing relieved a room.** A pressure valve could only go on a vessel. It can now be fitted to a vent target: while no vessel stands on the target, the room's air above the setting goes overboard. A room has no rating, so on RATING the valve stays shut. The valve stays with the target through damage and uninstalling, and comes off with Remove Pressure Valve.

The sums, for a 20-tile room 100 K too hot (20 MJ), relieved at 350 K on average: 158 kg of nitrogen at 180 K, or 473 kg at 293 K, both as the page has them. Two things the page leaves out:

- Worked through as the room cools, the gas leaves ever colder and does less. From 393 K down to 293 K takes 171 kg at 180 K. With 293 K gas the room never gets there; 303 K takes 620 kg.
- Ad Aspera counts half of each wall tile as well as the floor. With 18 wall tiles the same room holds 29 MJ, and takes 248 kg at 180 K.

Not changed: the stock pump overwrites a room's pending change of temperature rather than adding to it [code: `GasPump.Pump`], which can lose up to one step's worth of heat from the room. It is small and not ours.

## 6. Info rows

Ad Aspera's rows on the item info panel, the same on the tank and on its sleeve: Tank Gas, Set Point, Cooling, Heat Leak, Power. The labels are fixed and only the figures change.

## 7. Shops and figures

- Working sleeves are sold wherever the fittings are: the supply kiosks and K-Leg's prospector. Damaged ones have one line at K-Leg's Scrap Kiosk (`ItmOKLGSupplyKioskInv`, see STAGE-A.md).

Every figure here is a placeholder:

| Size | Mass | Price | Damaged | Install, uninstall work | Repair work | Leak |
|---|---|---|---|---|---|---|
| 1x1 | 32 kg | $2,460 | $612 | 500 | 1,500 | 0.70 W/K |
| 1x2 | 46 kg | $2,750 | $684 | 746 | 2,237 | 1.19 W/K |
| 1x3 | 56 kg | $2,940 | $731 | 891 | 2,673 | 1.51 W/K |
| 2x2 | 71 kg | $3,250 | $809 | 1,113 | 3,339 | 2.03 W/K |

- Mass and price: the stock air pump (11 kg, $2,050) for the head, and 5 kg and $100 a square metre for the jacket. Damaged: the pump's share, 510 of 2,050. Work: the pump's, by the square root of the size. Toughness 4, as the pump. Repair takes the pump's parts.
- Head 500 W, set points 180 and 130 K, rated draw 782 W.
- Chances: 1x1 0.25; 1x2 0.1, 1x3 0.1 or 2x2 0.05 on one line. Damaged, on one line: 0.1 for the 1x1, 0.05 for each of the rest.

## 8. Checks

- `tools/torch-tests.sh`: the jacket, pull-down, holding, power cut, capacity, billing, relief and flood sums.
- `tools/torchship-tests.sh`, section S (`Tests/SleeveTests.cs`): every form's place rules, marks, figures, pictures, actions, power, jobs, damage and shops; stock jobs and consumers keep off them; the calls into Ad Aspera exist.
- Until the pictures are in `res/`, the check that every picture is built in fails.

To look at in the game: that a sleeve can be placed over a standing tank and both can be clicked; that it draws over the tank; power through a conduit under the tank; a save and reload with a tank half way down; a cold fill and its bill; a room relieved through a vent target.

## 9. Suggested changelog and README lines

Torchship:

- Cooling sleeves for the stock canisters and the 1x2, 1x3 and 2x2 tanks: chill a tank to 180 K or 130 K and it holds more. The heat goes into the room. A tank whose sleeve is running leaves the refuel kiosk cold and full, at the sleeve's setting; you pay for the gas, not for the cold.
- A pressure valve can be fitted to a vent-to-space target to relieve the room.
- The L-pump and pumps with a regulator no longer overshoot their ceiling.

Ad Aspera:

- For other mods: insulating jackets with a cooling head on gas vessels (`TankJackets`). Nothing changes without a mod that uses it.

README, Torchship's equipment: "Cooling sleeve: goes over a tank, insulates it and chills it to 180 K or 130 K. Fit a pressure valve too: a tank filled cold is far over its rating once warm."

Torchship now needs an Ad Aspera that has `TankJackets`; its dependency should name that version.
