# Signals: changelog

What changed for players in each version, newest first. For game version 1.1.0.4.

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
