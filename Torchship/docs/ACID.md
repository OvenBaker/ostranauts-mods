# Acid in the jet gas

Working notes for Torchship 0.21.0. The atmosphere scoop keeps the sulphuric acid in Venus's air, and gas with acid in it wears the jets that burn it, and the gas heaters it passes.

Marks: **[code]** read in the game's code (decompiled 1.1.0.13), or Ad Aspera's where it says so. **[data]** read in the game's data. **[tested]** tested outside the game, on the game's own code. **[untested]** needs a running game.

Test build. Not installed, untested in play. The rate is on trial. It first ships in 0.22.0, with Huygens Drydock (`YARDS.md`): 0.21.0 was never installed by itself.

## 1. Who decided what

**The author:** "Especially if we start making acid in your air start damaging your RCS. Go ahead and scoop Venus then push it raw, enjoy the result." And on 27 December 2026: "Implement acid damage."

**The author, on the rate,** the same day, after a first version forty times gentler: "Actually we should up the wear rate. A bulk tank is a lot of gas. I would expect jets to get to damaged if you pushed a 1000kg of contaminated gas through them." And: "We can adjust the rate and set it based on acid quantity fed, but it should wreck equipment at a noticeable rate. You make the mistake and catch it, or you break some [jets] and limp home on what you can repair."

**The brief, from that:** 0.65 kg of acid is the life of one unit of strength of an ordinary jet on cold gas. Each jet has its own share, from half to one and a half times. Twice the damage where the gas is heated: in a jet whose own heater is working, and in a gas heater. Only burning counts. Peroxide carries none.

**The author, on what the player is told:** "I don't think you get an immediate warning. You get a warning at 33% damage alerting you to abnormal wear rate on the jets. You are not told why." And on the messages we had for each break: "No break warnings either. You don't get them for micrometeorites." So the warning is the only message of ours, and nothing the player reads, in the game, the README or the changelog, says that acid wears jets or how to stop it. **This page does: keep it out of what players are pointed at.**

**The author, on a switch for it:** "No need for settings switch to turn it off. If you opt in, you're in."

**Ours, to be checked:** every text the player reads; 0.01% by weight as the least that is shown or spoken of (less still wears); one message for all the parts that reach a third at the same moment; gas heaters have their own share too, from half to one and a half, as the jets do.

## 2. How it works

The figures and texts are in `Torch/AcidModel.cs`, the game side in `Torch/Game/Acid.cs`.

- **What a burn is.** The game takes jet gas in one routine, `Ship.RemoveGasMass`, for burns and for other things. Every caller of it **[code]**, and a test fails if a game update adds one **[tested]**:

| Caller | What it is | Wears |
|---|---|---|
| `Ship.Maneuver` | any order to the jets: by hand, autopilot, docking, station keeping, computer pilots, Flight Plan, Ad Aspera's hold | yes |
| `NavData.TimeAdvance` | a step along a plotted course, in normal time, fast time and time skips | yes |
| `FlyTo.ApplyTripFuel` | a computer pilot's trip, paid for as it goes | yes, if the ship has real tanks |
| `Ship.SyncFuel` | brings the tanks in line with the ship's record on loading | no |
| `TakeFuel`, `PirateShakeDown.StealFuel` | transfer, theft | no |
| `GUIStarSystemMonitor` | the debugging screen | no |

- **The count.** While one of the first three runs, the kilograms of acid leaving each vessel are added up in `GasContainer.RemoveGasMass`. When `Ship.RemoveGasMass` has finished they go onto the parts.
- **Which jets.** Each is charged for the ordinary gas it had. A jet on peroxide is charged nothing; one on a mixture, only for the ordinary part **[tested]**. A jet's own share comes from its id, which it keeps through a save, a break and a repair **[code]**, so the same jet is always the weak one.
- **Heated gas.** A jet with its own heater takes double while that heater is heating, and a computer pilot's Chimera always, since it is always hot. A plain jet fed hot gas by a separate heater takes the cold rate **[tested]**.
- **Gas heaters** wear by the ordinary gas that passes them on its way to the jets that take hot gas, shared among the working ones by their kilowatts. A heater's strength is the strength of jets it could bring to full heat: 3.7 for the Kiln (1,700 kW), 2.3 for the Orochi, 2.0 for the Module, 1.5 for the Barrel Heater, 0.8 for the Compressore. Off or without power, it does not wear **[tested]**.
- **The damage** is the game's `StatDamage`. It stops exactly at the end, because the game carries what is over on to the damaged part, and enough would destroy that. The game's own check then breaks the part into its damaged form in the next frame. Tried on all twelve gas jets and all five heaters, slowly and all at once **[tested]**.
- **Breaking part way through a long step.** The wear of a step is worked out break by break, so one long step does what thousands of short ones do **[tested]**. What the ship then does depends on who flies it:
  - *By hand or an autopilot:* a broken jet burns no more, and the rest go on. The push and the gas are those of the jets that fire. These steps are a frame long, times the speed of time.
  - *A plotted course of the player's:* the game ends it when the ship has fewer jets than it was plotted for, with its own alarm **[code]**. So it ends at the first break, at any step, with the other jets as worn as they should be. It also ends when a gas heater breaks and leaves less heat than the course was using. The step it happens in is flown and paid for whole, as the game does it: a time skip is one step, so a skip right through a burn spends that burn's gas and still breaks only one jet.
  - *A computer pilot's course or trip:* the game never stops it **[code]**. The gas was set beforehand, so the jets that are left take over the share of those that break.
- **A ship held only as a record** has no tanks to look in, so nothing wears **[code]** **[tested]**.
- **Cost.** With no acid aboard a burn adds two look-ups for each vessel. Without acid every number of the flight is the same to the last bit **[tested]**.

## 3. Where acid comes from

- **Venus's air** holds it from about 30 km to 68 km up; the most is 1.1% by weight **[data]**. At Long Beach it is 0.79%. The scoop bottles it by its share of the air. Smoke is still left out.
- Fire makes it too, so a pump that draws from a burnt room can put some in a tank **[code]**.
- **Ad Aspera's `RealHeights` and smoothed air** move or thin all the gases together, so the share is the same but the height is not **[code]**.

## 4. What it does to a set of jets

Kilograms of raw Long Beach air (0.79% acid) burnt by the whole ship, on a fresh set of jets, nobody mending them. The middle of 1,000 ships with random jets, and in brackets the range for eight in ten **[tested]**.

| Ship | Dry | Wet | Jets | To the warning | To the first break | To half of them | To the last |
|---|---|---|---|---|---|---|---|
| Halberd | 24.8 t | 70.0 t | 12, strength 12 | 230 kg (220-250) | 690 kg (670-750) | 880 kg (780-1,030) | 1,090 kg (960-1,220) |
| RF-72m | 65.5 t | 123.6 t | 8, strength 11 | 210 kg (200-240) | 640 kg (610-730) | 800 kg (700-970) | 990 kg (850-1,160) |
| Argute Rapid Courier | 7.2 t | 7.2 t | 20, strength 28 | 530 kg (520-560) | 1,580 kg (1,550-1,670) | 2,080 kg (1,870-2,310) | 2,540 kg (2,310-2,780) |

In seconds of full push straight ahead: the warning after about 26, then about 80, 110 and 200, for all three ships. A jet lasts 113 s whatever its strength, divided by its own share, so between 75 and 227 s.

For jets that heat their own gas, half of every figure. None of the three ships has any as sold.

- **The last jet goes sooner than it might seem,** since broken jets burn nothing: towards the end only a few are still drawing gas.
- **Ships with few jets** can lose them together. All of them go within 10 seconds of each other on 16% of ships with two S-Lifts, 2.5% with three, 0.6% with four; within 30 seconds on 40%, 16% and 7%. On the three ships above it does not happen.
- **A gas heater** at its full rating lasts 57 s, from 38 to 113 by its own share: for a Kiln about 150 kg of raw gas. So it goes before the plain jets it feeds.
- **Tanks.** A 4x4 bulk tank of Long Beach air holds 9.8 t with 77 kg of acid, enough for the Halberd's jets ten times over. A 1x2 tank of the stock canister's size (0.787 m3) holds about 585 kg with 4.6 kg: over half of their life.

## 5. What the player reads

- **Scoop, "Acid" row:** `none outside`, or the bare share, `0.79%`. It shows with the mouth shut and without power. Its help: `Sulphuric acid in the air outside, by weight of what the scoop would bottle.`
- **Scoop, help on the "Catch" row** says: `Smoke is knocked out and goes overboard; everything else is kept, sulphuric acid too.`
- **Thruster intake, "Acid" row**, only when its gas holds some: `0.79%`. Its help: `Sulphuric acid in the gas this intake draws, by weight.`
- **A vessel, "Acid" row**, only when it holds some: `0.79%`. Its help: `Sulphuric acid in the gas in this vessel, by weight.` Until 0.24.1 the share stood in front of the game's own H2SO4 line, which had no room for it above about 1%.
- **Message log**, for a ship the player owns, or flies:
  - when acid brings a jet to a third of its life, whatever wore it before: `Warning: Abnormal wear rate on the RCS thrusters.` For a gas heater `Warning: Abnormal wear rate on the gas heaters.`, for both at once `Warning: Abnormal wear rate on the RCS thrusters and the gas heaters.` At most one an hour of game time for a ship; loading a save starts the hour afresh. A part already past a third when acid first gets to it brings none, nor does one that a single step takes past a third and breaks.
  - nothing when a part breaks. The player learns of it as of any other broken part, and when a jet breaks on a plotted course from the game's own alarm.

A test goes through every text in the mod's code and every name and description of its parts: acid is named in the readings above and nowhere else **[tested]**.

## 6. Things to know

- **Acid can now reach the crew.** The scoop never vents into the room, but its gas does by the ordinary ways: an air pump drawing from the tank, a leak or a burst, or the gas extractor with nothing on its waste ring. The game holds a room safe below 0.002 kPa of acid and dangerous from 1 kPa **[data]**. In a cabin of 60 m3 that is 5 g and 2.4 kg: less than a kilogram of raw Long Beach air does the first, and a full stock canister of it (4.6 kg of acid) through an extractor with nothing on its waste ring makes 1.9 kPa. What a careless player sees: the stock contaminants alarm, if one is fitted ("Warning: Sensor has detected unsafe levels of H2SO4 and/or NH3."), then crew with "Stinging Throat and Eyes", "Burning Throat and Eyes" and at worst "Lethal Sulfuric Acid Inhalation" **[data]**. The stock contaminant scrubber takes it out again. Nothing of ours warns of it, in the cabin, a tooltip or the README.
- **Selling it.** The game prices gas by weight: acid $3.10 a kg, carbon dioxide $1.30 **[data]**. A bulk tank's 77 kg is worth $238, against $100 for the same weight of carbon dioxide. Acid makes the tank worth a little more, not less.
- **Old saves** need nothing. Tanks filled by an earlier version have no acid in them. A tank with acid from a pump or a fire wears the jets from now on.

## 7. Play test

Use a copy of your save.

1. Fly below 68 km at Venus with a scoop aboard, mouth shut. Its tooltip has an "Acid" row with a share and no more. Climb: it says `none outside`.
2. Fill a tank low down. Select the tank: H2SO4 is in its gas list, and it has an "Acid" row with the share.
3. Put the tank on a thruster intake. The intake's tooltip has an "Acid" row with the bare share; one on clean gas has none.
4. Burn at full push. No message. Select the jets: their damage goes up, unevenly. After about 26 seconds, one line: abnormal wear rate on the RCS thrusters. It gives no reason. See whether a player could work it out from the readings.
5. Go on. After about 80 seconds the first jet breaks. No message of ours. It turns into its damaged self and stays in place, the ship pushes less, and you can still fly. The rest go one by one.
6. On a fresh set, plot a long course on raw gas. When a jet breaks, the course ends with the game's own alarm and message, and nothing from us. Try it at high speed and in a time skip.
7. Repair it, restore a worn one, and fly on.
8. Run the gas through a gas extractor with a bottle on its waste ring. The products have no H2SO4, and burning them wears nothing.
9. Vent a sour tank overboard, refill at the kiosk, and burn. No wear.
10. Take the bottle off the waste ring with the crew out of the room. The room's acid goes up and a stock contaminants alarm calls. A contaminant scrubber clears it.
11. Dock with an autopilot, and hold station, on sour gas. Both wear.
12. With a Kiln feeding Jikos, burn sour gas. The Kiln wears, brings a line about the gas heaters, and breaks first. Switch it off: it stops wearing.
