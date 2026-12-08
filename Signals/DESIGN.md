# Signals: design notes

Why Signals exists, what it replaces and what it depends on. As of Signals 0.7.6 against Ostranauts 1.1.0.4. The stock behaviour it was built against is recorded in [how the stock game behaves](../AdAspera/docs/STOCK-1.1.0.4.md) under "Alarms and thermostats", and the hooks it relies on are in [what to check when the game updates](../AdAspera/docs/GAME-UPDATES.md).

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

### Sources and what a device listens for (0.5.0)

The stock game lets a pump, scrubber, heater or cooler be wired to one source, and fixes what it listens for by the kind of device: a heater hears only "too cold", a cooler "too warm", a pump "alarm tripped". Signals keeps the one wire and makes the rest a choice.

- **Each kind of source offers a short list.** Alarm: tripped, clear. Thermostat: too cold, fine, too warm. Nav station: docked, proximity. Door: pressure outside, vacuum outside.
- **A SOURCE plate appears beside the device's panel** when a source is wired, in the spirit of the pump panel's gauges: you look at the other piece of equipment from here. A lamp per signal shows it live; a slide switch picks one.
- **The pick is stored on the device** ("sigPick" in its Panel A settings). The device's own test is answered from it. With no pick the game's test is untouched, so removing the mod leaves every device as stock.
- **Both senses are offered** (tripped and clear, pressure and vacuum) so nothing needs an inverter.
- **The exterior airlock is the natural source for "what is outside"** (0.7.4; missed at first because the game's internal name for it is a docking system, not an airlock). Doors offer the same two signals, for airlocks built from ordinary doors and for interior use.
- **Sides of a door or airlock come from the item's `RoomA`/`RoomB` points** (0.7.5), the ones `GasExchange` uses. The exterior airlock is 7x2 with its origin between rows, so probing tiles around its position does not work. On it, `RoomA` is always the outer face.
- **A door's "outside"** is the side open to space or to a docked ship; between two of the ship's own compartments, the side the listening device is not in; failing that, the lower-pressure side. One fixed dividing pressure, a config setting, since a door has no panel of its own to tune it on.
- **A source without power says nothing.**
- **Combining signals is left to the game's Signal Box** (0.6.0). The stock box has a gate knob, a delay and a list of outputs, but only other boxes can be its inputs, and nothing in the game's panels adds one. Signals adds an INPUTS plate to the box and keeps the box told: for each wired source it posts the game's own connect, on and off messages to the box in the source's name. Everything after that is the game's: the gate, the delay, cutting power to the outputs, saving. The reason for this route over a second wire on each device is that it opens the whole thing up: any number of devices, any gate, boxes feeding boxes.
- **Several signals from one source** (0.7.0). The box keys its inputs by where they come from, so each of ours is named by the source's ID with the signal on the end. The game's periodic audit strikes out any input whose name is not an ID on the ship; ours are set aside during the audit and put back after. The plate follows from this: a row per source with a button per signal, on or off, in place of one signal stepped through.
- **Stock behaviour to know:** an input that has connected but not yet reported counts as off; a box with no inputs is on; an output loses power while its box is off, so a pump run by a box wants its own switch at ON.
- **The main switch follows the gate** (0.7.3). Stock: switching the box on sends "on" to every output unconditionally, and the gate is only heard from when its result next changes. Judged a design fault, since a box guarding something (an airlock pump) must not run it just because it was switched on. Signals sends the gate's answer straight after.
- **Leaving the mod:** nothing to do. With the mod gone, the same audit removes these inputs from every box by itself.

Ad Aspera replaces the heater and cooler step and reads the same two fields the game does; Signals rewrites them first, so both mods agree on whether a device is being called.

## Decisions and their reasons

- **Controls match the game's look.** The thermostat's readout boxes are borrowed from the battery panel, its buttons from the nav station's keycaps, the gas alarms' slider from the throttle. Labels are English only. A bit of jank is acceptable.
- **No explanatory text and no live gauges on the plates**, beyond the ROOM readout and the status lamps.
- **Lamps show the decision, not the device.** They show what the current settings make of the current reading, so tuning gives instant feedback even with the game paused.
- **Range became deadband** (0.4.4). It was first a distance either side of the midpoint, labelled RANGE, which read naturally as a full width and misled its own author. It is now the full width and uses the standard term. MIDPOINT became SETPOINT at the same time.
- **Kelvin only.** The game's range for comfortable rooms is narrow in any unit, and a second unit needs a switch on the plate.
- **Keyboard stepping removed** (0.4.3). W and S used to nudge the setpoint; with settings in a human range the buttons are enough, and the borrowed keycaps no longer show their letters.
- **Smoke and contaminant alarms are left stock.**

## Known issues

- Fixed in 0.4.5, cause inferred and not yet confirmed in play: a thermostat's lamp showed "too cold" at a reading that should have been "fine" while its panel was open. The lamp showed the item's own colour, and the item only re-checks while time runs; a panel can pause the game, so the lamp lagged behind the controls. The lamps now show what the current settings make of the current reading. (The panel does follow the item when the game replaces it on a state change: `GUIData.COSelf` looks it up again by id.)
- The thermostat shows kelvin whatever the game's temperature unit.

## Ideas

- Alarms for battery temperature and tank pressure, so this mod warns of the hazards Ad Aspera adds.
- A unit setting for the thermostat.
- A lamp on the thermostat for whether its linked heater and coolers are running.
