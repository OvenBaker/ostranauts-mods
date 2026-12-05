# Signals: design notes

Why Signals exists, what it replaces and what it depends on. As of Signals 0.4.4 against Ostranauts 1.1.0.4. The stock behaviour it was built against is recorded in [how the stock game behaves](../AdAspera/docs/STOCK-1.1.0.4.md) under "Alarms and thermostats", and the hooks it relies on are in [what to check when the game updates](../AdAspera/docs/GAME-UPDATES.md).

## Aims

- Let the player decide when an alarm trips and when it clears.
- Look as if it shipped with the game: a plate bolted beside the stock panel, built from the game's own art.
- Code only, safe to add and remove.

## What the stock game does

- Gas alarms trip at fixed thresholds: O2 below 20 kPa, N2 below 75, CO2 above 0.3. An alarm clears the moment the reading crosses back, so anything linked to it chatters around the threshold.
- A thermostat reads too cold below 296 K and too warm at 299 K and above, with no way to change either.
- Both use the same plain on/off panel, which offers only an override knob.

## What Signals does

A control plate appears beside the panel of every O2, N2 and CO2 alarm and every thermostat. Settings are stored on the item itself and saved with it.

### Gas alarms

- **Set point** slider with a mark at the default.
- **Reset** knob: how far the reading must recover past the set point before the alarm clears. This is the hysteresis the stock alarms lack.
- **Trip low or high**, and whether tripping raises the on-screen alert.
- Lamps: green clear, red tripped, amber tripped and waiting to reset.

Defaults differ slightly from stock so the reset does something out of the box: O2 trips at 19 and clears at 21, N2 at 70 and 75, CO2 at 0.3 and 0.2. This applies to every such alarm in the game, including on stations. The mod's own rule covers it: if you install the mod, you accept some small behaviour changes.

### Thermostat

- **ROOM** readout, and **SETPOINT**, **DEADBAND** and **RESET**, each with down and up buttons.
- The names are the real-world ones. The setpoint is the target. The deadband is the zone where neither heating nor cooling is called for, quoted as its full width, centred on the setpoint. Reset is how far back inside the deadband the room must come before the thermostat reads "fine" again; at half the deadband it runs all the way back to the setpoint.
- Lamps: blue too cold, white fine, red too warm, matching the item's own three states.
- Untouched thermostats behave exactly as stock: setpoint 297.5, deadband 3, reset 0, which is fine from 296 to 299.

A small reset holds a room at whichever edge it last hit. With a deadband of 4 and a reset of 0.5, a cold room is heated only to half a degree inside the cold edge and sits there. For a room that returns to its setpoint, set the reset to half the deadband.

## Decisions and their reasons

- **Controls match the game's look.** The thermostat's readout boxes are borrowed from the battery panel, its buttons from the nav station's keycaps, the gas alarms' slider from the throttle. Labels are English only. A bit of jank is acceptable.
- **No explanatory text and no live gauges on the plates**, beyond the ROOM readout and the status lamps.
- **Range became deadband** (0.4.4). It was first a distance either side of the midpoint, labelled RANGE, which read naturally as a full width and misled its own author. It is now the full width and uses the standard term. MIDPOINT became SETPOINT at the same time.
- **Kelvin only.** The game's range for comfortable rooms is narrow in any unit, and a second unit needs a switch on the plate.
- **Keyboard stepping removed** (0.4.3). W and S used to nudge the setpoint; with settings in a human range the buttons are enough, and the borrowed keycaps no longer show their letters.
- **Smoke and contaminant alarms are left stock.**

## Known issues

- Reported once: a thermostat's lamp showed "too cold" at a reading that should have been "fine" while its panel was open. Suspected cause, unconfirmed: the plate keeps a reference to the item as it was when the panel opened, and the game replaces the item when its state changes. Closing and reopening the panel is the test. The Ad Aspera debug log records each thermostat's real state and saved settings to settle it.
- The thermostat shows kelvin whatever the game's temperature unit.

## Ideas

- Alarms for battery temperature and tank pressure, so this mod warns of the hazards Ad Aspera adds.
- A unit setting for the thermostat.
- A lamp on the thermostat for whether its linked heater and coolers are running.

## History

- 0.4.4: RANGE renamed DEADBAND and made the full width; MIDPOINT renamed SETPOINT.
- 0.4.3: thermostat buttons show minus and plus; W and S stepping removed.
- 0.4.2: plugin id changed to `com.badmojo.ostranauts.signals`.
- 0.4.1 and earlier: gas alarm plate, then the thermostat plate with battery-panel readouts.
