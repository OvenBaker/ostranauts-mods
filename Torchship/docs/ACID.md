# Acid in the jet gas

Working notes for Torchship 0.21.0. The atmosphere scoop keeps the sulphuric acid in Venus's air, and gas with acid in it wears the jets that burn it.

Marks: **[code]** read in the game's code (decompiled 1.1.0.13), or Ad Aspera's where it says so. **[data]** read in the game's data. **[tested]** tested outside the game, on the game's own code. **[untested]** needs a running game.

Test build. Not installed, untested in play. The rate is on trial.

## 1. Who decided what

**The author:** "Especially if we start making acid in your air start damaging your RCS. Go ahead and scoop Venus then push it raw, enjoy the result." And on 27 December 2026: "Implement acid damage."

**The brief:** the rate (25 kg of acid is the whole life of one unit of a jet's strength), the same for every gas jet, stock or ours, hot or cold; only burning counts; only jets wear; peroxide carries none; one alert the first time, one at half a jet's life, one when it breaks.

**The author, on a switch for it:** "No need for settings switch to turn it off. If you opt in, you're in."

**Ours, to be checked:** every text the player reads; 0.01% by weight as the least that is shown or spoken of (less still wears); the first alert once in a save; one alert for all the jets that reach half or break at the same moment.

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

- **The count.** While one of the first three runs, the kilograms of acid leaving each vessel are added up in `GasContainer.RemoveGasMass`. When it has finished, they go onto the jets by strength. A step of any length gives the same total **[tested]**.
- **With hot gas aboard**, each jet is charged for the ordinary gas it had. A jet on peroxide is charged nothing; one on a mixture, only for the ordinary part **[tested]**.
- **The damage** is the game's `StatDamage`, in the same proportion for every kind of jet: 25 kg a unit of strength is all of `StatDamageMax`. It stops exactly at the end, because the game carries what is over on to the damaged jet, and enough would destroy that. The game's own check then breaks the jet into its damaged form. Tried on all twelve gas jets, slowly, at once, and with ten thousand times too much **[tested]**.
- **A ship held only as a record** has no tanks to look in, so nothing wears **[code]** **[tested]**.
- **Cost.** With no acid aboard a burn adds two look-ups for each vessel. Without acid, and with it, every number of the flight itself is the same to the last bit **[tested]**.

## 3. Where acid comes from

- **Venus's air** holds it from about 30 km to 68 km up; the most is 1.1% by weight **[data]**. At Long Beach it is 0.79%. The scoop bottles it by its share of the air. Smoke is still left out.
- Fire makes it too, so a pump that draws from a burnt room can put some in a tank **[code]**.
- **Ad Aspera's `RealHeights` and smoothed air** move or thin all the gases together, so the share is the same but the height is not **[code]**.

## 4. What it does to a set of jets

A 4x4 bulk tank of Long Beach air holds 9.8 t of gas with 77 kg of acid; a 1x2 of the stock canister's size (0.787 m3), 4.6 kg **[tested]**.

| Ship | Dry | Wet | Strength | One bulk tank wears | Bulk tanks to break them | Stock canisters |
|---|---|---|---|---|---|---|
| Halberd | 24.8 t | 70.0 t | 12 | 26% | 3.9 | 65 |
| RF-72m | 65.5 t | 123.6 t | 11 | 28% | 3.6 | 60 |
| Argute Rapid Courier | 7.2 t | 7.2 t | 28 | 11% | 9.1 | 153 |

All the jets of a ship wear at the same pace, so an untended set breaks nearly together.

## 5. What the player reads

- **Scoop, "Acid" row:** `none outside`, or `0.79%: WEARS THE JETS. Climb above it, or clean the gas`. It shows with the mouth shut and without power.
- **Thruster intake, "Acid" row**, only when its gas holds some: `0.79%: WEARS THE JETS. Clean the gas, or vent it`.
- **A vessel's own gas list:** the game's H2SO4 line, with the share in front: `0.79% |  4.46 kg |  140.8 kPa`.
- **Message log**, for a ship the player owns, or flies:
  - first time (once in a save): `Sulphuric acid in the jet gas is eating the jets. Clean the gas with a gas extractor, or vent the tank and refill it.`
  - half: `Acid in the jet gas has worn RCS Thruster Assembly: Testudo "S-Lift" to half its life. Restore it, and burn clean gas.`, or `... has worn 4 jets to half their life. Restore them, and burn clean gas.`
  - broken: `Acid in the jet gas has broken RCS Thruster Assembly: Testudo "S-Lift". Repair it, and burn clean gas.`, or `... has broken 4 jets. Repair them, and burn clean gas.`

Restore and Repair are the names of the game's own jobs for a worn and a broken part **[data]**.

## 6. Things to know

- **Acid can now reach the crew.** The scoop never vents into the room, but its gas does by the ordinary ways: an air pump drawing from the tank, a leak or a burst, or the gas extractor with nothing on its waste ring. The game holds a room safe below 0.002 kPa of acid and dangerous from 1 kPa **[data]**. In a cabin of 60 m3 that is 5 g and 2.4 kg: less than a kilogram of raw Long Beach air does the first, and a full stock canister of it (4.6 kg of acid) through an extractor with nothing on its waste ring makes 1.9 kPa. What a careless player sees: the stock contaminants alarm, if one is fitted ("Warning: Sensor has detected unsafe levels of H2SO4 and/or NH3."), then crew with "Stinging Throat and Eyes", "Burning Throat and Eyes" and at worst "Lethal Sulfuric Acid Inhalation" **[data]**. The stock contaminant scrubber takes it out again. Nothing of ours says it in the cabin. The help on the scoop's and the intake's rows says to lead the waste somewhere.
- **Selling it.** The game prices gas by weight: acid $3.10 a kg, carbon dioxide $1.30 **[data]**. A bulk tank's 77 kg is worth $238, against $100 for the same weight of carbon dioxide. Acid makes the tank worth a little more, not less.
- **Old saves** need nothing. Tanks filled by an earlier version have no acid in them. A tank with acid from a pump or a fire wears the jets from now on.

## 7. Play test

Use a copy of your save.

1. Fly below 68 km at Venus with a scoop aboard, mouth shut. Its tooltip has an "Acid" row with a share and a warning. Climb: it says `none outside`.
2. Fill a tank low down. Select the tank: H2SO4 is in its list with the share in front. See that the line still fits the panel.
3. Put the tank on a thruster intake. The intake's tooltip has an "Acid" row; one on clean gas has none.
4. Burn. One message, once. Select a jet: its damage goes up. Burn again: no message.
5. Burn a tank's worth at high speed on a plotted course, and in a time skip. The damage goes up by about the same for the same gas.
6. Go on to half (one message) and to the end (one message). The jet turns into its damaged self and stays in place.
7. Repair it, restore a worn one, and fly on.
8. Run the gas through a gas extractor with a bottle on its waste ring. The products have no H2SO4, and burning them wears nothing.
9. Vent a sour tank overboard, refill at the kiosk, and burn. No wear.
10. Take the bottle off the waste ring with the crew out of the room. The room's acid goes up and a stock contaminants alarm calls. A contaminant scrubber clears it.
11. Dock with an autopilot, and hold station, on sour gas. Both wear.
