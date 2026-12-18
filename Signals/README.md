# Signals

**Tunable alarms and thermostat, and a choice of what each device listens for, for Ostranauts.** Version 0.8.4, for game version 1.1.0.7 (also runs on 1.1.0.4).

The stock O2, N2 and CO2 alarms and the thermostat have fixed trip points. Signals bolts a small control plate beside each panel so you can set them.

## Install

You need BepInEx 5 (x64) in the Ostranauts game folder.

- **Steam Workshop:** subscribe to [this mod](https://steamcommunity.com/sharedfiles/filedetails/?id=3851670668) and to [BepInEx Mod Loader](https://steamcommunity.com/sharedfiles/filedetails/?id=3741030124), which copies the mod's DLL into BepInEx when the game starts.
- **By hand:** put `Signals.dll` in `Ostranauts\BepInEx\plugins`.

Then open any O2, N2 or CO2 alarm, or a thermostat. The plate is on the left of the panel.

## Wiring a source

Pumps, scrubbers, heaters and coolers can already be wired to a source with the input button behind their panel's screws. With Signals:

- **More things can be the source.** Any alarm, a thermostat, the nav station, an exterior airlock or a door.
- **A SOURCE plate appears beside the panel** once a source is wired. It names the source and lists what it can say, each with a lamp that is lit while it is saying it.
- **A slide switch picks which one the device listens for.** Click a row to move it.
- **While you pick, the existing wire shows.** A green line runs from the device to the source it is already wired to (the same for a Signal Box's inputs and a light's EMGY box). `Picker > ShowWired` in the config turns it off.

| Source | What it can say |
|---|---|
| Gas, smoke or contaminant alarm | TRIPPED, CLEAR |
| Thermostat | TOO COLD, FINE, TOO WARM |
| Nav station | DOCKED, PROXIMITY |
| Exterior airlock, or a door | PRESSURE OUT, VACUUM OUT |

An airlock or door reports the pressure on its far side: the side open to space or to a docked ship. For a door between two of your own compartments it is the side the listening device is not in. The dividing line is 5 kPa (`Sources > OutsidePressure` in the config).

## Combining sources: the Signal Box

The game's SB-8011 Signal Box switches its outputs on and off from its inputs, combined by its OR / AND / NOR / NAND knob, after its delay. In the stock game only other boxes can be inputs. With Signals:

- **An INPUTS plate sits beside the box's panel.** WIRE INPUT picks a source: any alarm, a thermostat, the nav station, an exterior airlock or a door. Up to five sources.
- **Each source gets a row** with its name and a button for each thing it can say.
- **Click a button to wire that signal in or out.** Wired ones are lettered white and carry a lamp, lit while the source is saying it. One source can have several wired at once.
- **Click X to unwire the source** altogether.
- **The box does the rest as it always has.** Its knob combines the inputs, its slider delays them, and its outputs lose power while the result is off.

To have a box run a pump, add the pump to the box's outputs and set the pump's own switch to ON. The box then decides when it has power.

Example, an airlock pump that only empties the chamber when it is safe to: wire the nav station (DOCKED) and the exterior airlock (VACUUM OUT), set the knob to AND, and put the pump on the outputs.

The box's OVERRIDE switch is its master switch: OFF cuts every output, ON follows the inputs. In the stock game, switching it ON runs every output at once, whatever the inputs say, until an input next changes. Signals corrects that.

The game draws the Signal Box panel to fill the whole screen. Signals draws it at 60% of that, with the INPUTS plate on its left (`Panels > SignalBoxScale` in the config; 1 puts it back).

If you remove the mod, the game clears these inputs out of your boxes by itself within about half an hour of play.

A source without power says nothing, so everything listening to it stops. (An exterior airlock is mechanical and always reports.) Until you move the switch, a device wired to its usual kind of source behaves exactly as in the stock game.

## Emergency lights

The lights you can set to a colour (the overhead and wall lights sold as "... Setting") get a **Control Panel** entry on their menu. The panel has an input, **EMGY**, and a strip of colour switches along its bottom edge.

Power switch: PWR, at the left of the strip, switches the light on and off the way the game's own panel knobs do. Its green lamp shows the switch, not the ship's power: a light switched on with no power to it still shows on.

Colour switches: one small switch per colour the light can take (B blue, O orange, R red, P purple, G green, W white), each with a lamp in its colour. The lit lamp is the light's colour. Click a switch to set it. A light that is off takes the colour too, and shows it when it comes back on. The colour entries on the light's menu still work.

EMGY:

- **INPUT** wires a Signal Box: click it, then click an SB-8011 on the same ship. The box's name appears under the legend, and the green lamp beside INPUT lights while a box is wired. To unwire it, click INPUT and then click empty space, as with any input in the game; right-click backs out without changing anything.
- **The red lamp** is lit while that box's signal is on: the box has power, its OVERRIDE is ON and its inputs say on. That is the same state in which it powers its outputs.
- **While the signal is on, the light shows red.** When it goes off, the light goes back to the colour it had.

So one box, wired to whatever counts as an emergency for you (a tripped alarm, vacuum outside, a proximity alarm), can turn a whole deck red.

- The box does not power the light for this: the light does not need to be on the box's outputs, and the box never switches it off.
- A light that is switched off (PWR) or has no power stays dark. If it comes on during an emergency, it turns red within a second or so.
- If the box is removed, loses power or is switched OFF, the light goes back to its colour.
- During an emergency the colour lamps show the colour the light will go back to, not the red. Clicking a colour switch changes that colour; the light stays red until the signal clears. (Choosing a colour from the light's menu during an emergency does the same.)
- `Lights > EmergencyPanel` in the config turns the panel and the switching off (takes effect on the next start).

The pick and the colour to go back to are saved with the light (sigEmgy and sigNormal in its Electrical settings). Removing the mod leaves them unused, and a light that was red at that moment stays red until you set its colour.

## Reference

BepInEx plugin, code only. Adds a "SET POINT" plate beside the panel of the stock O2, N2 and CO2
alarms and the thermostat. Smoke and contaminant alarms are left stock.

### Gas alarms

- Slider: the trip point in kPa. Shift = fine steps. A yellow line marks the default.
- RESET knob: how far the reading must recover past the trip point before the alarm clears.
  Left click turns it one position on, right click one back.
- TRIP LOW/HIGH: LOW trips below the set point and clears above it; HIGH is the reverse.
- ALERT OFF/ON: whether tripping raises the on-screen alert. Manual only.
- Status LEDs: green = clear, red = tripped, amber = tripped with the reading back past the
  set point but not yet past the reset band.
- Defaults: O2 trips at 19, clears at 21 (knob 0/1/2/4). N2 trips at 70, clears at 75 (0/2/5/10).
  CO2 trips at 0.3, clears at 0.2 (0/0.05/0.1/0.2). For stock behaviour set O2 to 20, N2 to 75
  or CO2 to 0.3 with the knob at 0.

### Thermostat

Electronic: readouts with down and up buttons. Hold a button to run faster.

- ROOM: the room's temperature to 0.1 K.
- SETPOINT: the target, 0.1 K per step.
- DEADBAND: the width of the zone that counts as fine, centred on the setpoint, 0.5 K per step. Setpoint 296 with a deadband of 4 is fine from 294 to 298.
- RESET: how far back inside the deadband the room must come before it reads fine again, 0.5 K per step (at most half the deadband, which brings it back to the setpoint).
- LEDs: blue = too cold, white = fine, red = too warm. They show what the current settings make of the room now, so they answer at once when you adjust something; the thermostat itself follows on its next check, which needs time to be running.
- Defaults are the game's own behaviour: setpoint 297.5, deadband 3, reset 0 (fine from 296 to 299).

### Things to know

Every O2, N2 and CO2 alarm in the game uses these defaults, so they behave slightly differently
from stock even if you never open the plate. Thermostats are unchanged until you adjust one.

Settings live in the item's "Panel A" settings (sigSet, sigBand, sigDir, sigAlert, sigRange, sigReset) and are saved
with it. The state is the item's own colour variant. Removing the mod leaves the extra keys unused
in the save and everything returns to stock thresholds.

The thermostat always shows kelvin, whatever temperature unit the game is set to.

The reasoning behind the controls and known issues are in the [design notes](DESIGN.md). What changed in each version is in the [changelog](CHANGELOG.md).
