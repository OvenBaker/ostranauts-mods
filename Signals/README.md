# Signals

**Tunable alarms and thermostat, and a choice of what each device listens for, for Ostranauts.** Version 0.9.4, for game version 1.1.0.7 (also runs on 1.1.0.4).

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
- **While you pick, the existing wire shows.** A green line runs from the device to the source it is already wired to (the same for a Signal Box's inputs and a light's emergency input). `Picker > ShowWired` in the config turns it off.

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

The lights you can set to a colour (the overhead and wall lights sold as "... Setting") get a **Control Panel** entry on their menu. The front of the panel has, from the top, an EMERGENCY lamp, a POWER switch and a COLOUR switch. The emergency input itself is behind the screws, as on a pump's panel. Once it is wired, the same SOURCE plate a pump has stands beside the panel, on a smaller plate with APPLY INPUT TO buttons for copying the input to other lights.

On the front:

- **EMERGENCY** is lit while the source is saying what you picked. While it is lit, the light shows red. When it goes out, the light goes back to its own colour.
- **POWER** switches the light on and off the way the game's own panel knobs do. The switch shows its own position, not the ship's power: a light switched on with no power to it still shows ON.
- **COLOUR** is a slide switch with a stop for each colour the light can take (blue, orange, red, purple, green, white), and a lamp in that colour above each stop. The lit lamp is the light's colour. Click a stop, or drag the handle and let go. A light that is off takes the colour too, and shows it when it comes back on. The colour entries on the light's menu still work.

Behind the screws (click any screw; Done closes it), as on a pump's panel:

- **Emergency input** is the game's own input button. Click it, then click the source on the same ship: any alarm, a thermostat, the nav station, an exterior airlock, a door, or a Signal Box. To unwire it, click it and then click empty space, as with any input in the game. Right-click backs out without changing anything.

Beside the panel, once a source is wired:

- **SOURCE** is the plate pumps, heaters and coolers get. It names the source and lists each thing it can say, with a green lamp lit while it is saying it, and a slide switch beside the one that counts as the emergency. Click a row to move it. The plate is not part of the light: it stands for walking over to the source and reading it. It is gone while nothing is wired, or when the source has been removed.
- **APPLY INPUT TO ROOM**, on the plate under it, gives this light's emergency source, and what it must say, to every other colour light in the same compartment. **SHIP** does the same for every colour light on the ship. The crew's message log says how many lights were set. Their colours and power are not changed. Like the SOURCE plate, these buttons are not part of the light: they stand for walking round wiring each light the same way.

A newly wired source starts on the reading that sounds like trouble:

| Source | Starts on | Can also be |
|---|---|---|
| Gas, smoke or contaminant alarm | TRIPPED | CLEAR |
| Thermostat | TOO WARM | TOO COLD, FINE |
| Nav station | PROXIMITY | DOCKED |
| Exterior airlock, or a door | VACUUM OUT | PRESSURE OUT |
| Signal Box | SIGNAL ON | |

So one O2 alarm can turn a compartment red, and one Signal Box, wired to whatever counts as an emergency for you, can turn a whole ship red. A box's signal is on when it would be powering its outputs: it has power, its OVERRIDE is ON and its inputs say on.

- The source does not power the light for this: the light does not need to be on a box's outputs, and nothing switches it off.
- A source without power says nothing, so the light goes back to its colour. (An exterior airlock is mechanical and always reports.) For a door between two of your own compartments, the far side is the side the light is not in.
- A light that is switched off or has no power stays dark. If it comes on during an emergency, it turns red within a second or so.
- If the source is removed, the SOURCE plate goes and the light goes back to its colour.
- During an emergency the colour lamp shows the colour the light will go back to, not the red. Moving the colour switch changes that colour; the light stays red until the emergency clears. (Choosing a colour from the light's menu during an emergency does the same.)
- A light wired to a Signal Box by an earlier version keeps working as it did: it listens for the box's signal.
- `Lights > EmergencyPanel` in the config turns the panel and the switching off (takes effect on the next start).

The source, what it must say and the colour to go back to are saved with the light (sigEmgy, sigEmgyPick and sigNormal in its Electrical settings). Removing the mod leaves them unused, and a light that was red at that moment stays red until you set its colour.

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
