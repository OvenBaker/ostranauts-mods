# Signals: changelog

What changed for players in each version, newest first. For game version 1.1.0.7 (also runs on 1.1.0.4).

## 0.8.4

Test build. Not released.

- The lamps beside a Signal Box's inputs are brighter when lit and darker when not, so you can tell them apart at their small size.

## 0.8.3

Test build. Not released.

- **A control panel for lights you can set to a colour.** A strip of colour switches along its bottom edge sets the light's colour, with a lamp showing which one is in use. A light that is off takes the new colour when it comes back on. The colour entries on the light's menu still work.
- A PWR switch on the same strip switches the light on and off, with a lamp showing the switch.
- **Emergency lights.** The panel has an EMGY input. Click INPUT, then a Signal Box on the same ship, and the light shows red while the box's signal is on, then goes back to its own colour. A green lamp beside INPUT shows a box is wired, and clicking INPUT then empty space unwires it, as for any input. A red lamp shows the box's signal.
- During an emergency the colour switches set the colour the light goes back to, and their lamps show that colour.
- The box does not power the light for this, and a light that is off stays off.
- A config setting (`Lights > EmergencyPanel`) turns the panel off.
- **See the existing wire while picking.** When you pick a source for a pump, scrubber, heater or cooler, an input for a Signal Box, or a box for a light, a green line runs from the device to what it is already wired to. `Picker > ShowWired` turns it off.

## 0.7.6

- **Fixed an error on load** (`NullReferenceException` in `Electrical.AddSignal`): a Signal Box could send to a device that had not finished starting up, and the signal was lost. It is now held and delivered a moment later.

## 0.7.5

- **Outside pressure is read from the right place.** Airlocks and doors are several tiles wide; the reading now uses each one's own inner and outer faces, whichever way it is turned. With a ship docked, an exterior airlock reports the pressure in the compartment beyond.

## 0.7.4

- **The exterior airlock is a source.** The Primary and Secondary Exterior Airlocks report pressure or vacuum outside, as doors do. They need no power.

## 0.7.3

- **Fixed a stock fault in the Signal Box:** switching its OVERRIDE to ON ran every output straight away, even with the inputs saying off, until an input next changed. ON now follows the inputs from the moment you flip it.

- The Signal Box panel is drawn at a practical size, not filling the screen. A setting puts it back.

- **Sources into the Signal Box.** The game's SB-8011 Signal Box gets an INPUTS plate: wire in up to five alarms, thermostats, nav stations or doors, switch on any of the things each one can say, and the box's own OR / AND / NOR / NAND knob combines them to switch its outputs. Its delay slider applies as usual. Build a staged airlock, a heater that only runs while docked, or whatever else you can think of.

## 0.5.0

- **Choose what a device listens for.** A pump, scrubber, heater or cooler wired to a source gets a SOURCE plate beside its panel: the source's name, what it can say with a lamp for each, and a slide switch to pick one. A heater can now run while its thermostat reads fine, or a pump while an alarm is clear.
- **More sources.** As well as alarms and thermostats, a device can be wired to the nav station (docked, proximity alarm) or to a door (pressure or vacuum on its far side).
- Nothing changes for a device until you move its switch.

## 0.4.5

- The lamps on a plate now respond at once when you change a setting, showing what the alarm or thermostat makes of the room with the new values. Before, they showed the device's own state, which only changes while time is running, so with the game paused they appeared stuck.
- If a game update removes something the mod hooks into, only that part switches off and the log names it.
- A fault is logged once instead of every tick.

## 0.4.4

- Thermostat labels now use the standard terms: MIDPOINT is SETPOINT and RANGE is DEADBAND.
- **The deadband is the full width** of the zone that counts as fine, centred on the setpoint. Setpoint 296 with a deadband of 4 is fine from 294 to 298. Before, the number was the distance either side, so a thermostat you had already adjusted now has a band half as wide: check its setting. Untouched thermostats behave as before.
- RESET can be at most half the deadband, which brings the room all the way back to the setpoint.

## 0.4.3

- The thermostat's down and up buttons show minus and plus instead of the letters S and W.
- W and S no longer step the setpoint while the panel is open.

## 0.4.2

- The plugin id changed to `com.badmojo.ostranauts.signals`.

## 0.4

- Thermostat plate: a ROOM readout, and a target, band and reset with down and up buttons, in the style of the battery panel.

## Earlier

- Control plate for O2, N2 and CO2 alarms: set point, reset, trip low or high, and whether tripping raises the on-screen alert.
