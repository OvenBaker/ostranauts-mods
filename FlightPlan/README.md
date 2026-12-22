# Flight Plan

A nav console module that flies a short list of steps by the clock: turn, burn, wait, light the torch. Not yet released.

Version 0.1.0, for game version 1.1.0.13. Needs [Torchship](../Torchship/) 0.8.0 and [Ad Aspera Per Ostra](../AdAspera/) 0.14.0 or later.

It is a manual autopilot. It does not know where the ship is, where it is going or what is in the way, and it corrects nothing. If your ship has taken on cargo, the burn does less. If you were pointing the wrong way, you still are.

## The module

The Polaris Navigation Flight Plan Module goes in the nav console like any other. Kiosks that stock the Course Plot module may have one. Its panel is the same size as Course Plot, so the two can swap places in the console's layout screen.

It wears the Course Plot module's picture until it has its own.

## Writing a plan

Up to ten steps:

| Step | What it does |
|---|---|
| TURN | Turns left or right by so many degrees, up to 360, at 6 degrees a second, from wherever the ship is pointing. |
| RCS | Fires the thrusters forward, back, left or right for so many seconds, at full, 75, 50, 25 or 10% thrust. |
| WAIT | Does nothing for so long. |
| TORCH | Sets the torch to one of Torchship's firing rates for so long, then back to standby. |

- **TURN, RCS, WAIT, TORCH** add a step after the one picked out. Click a line to pick it out.
- **The box** takes the amount. Times can be written `90`, `90s`, `2m`, `1h30m` or `1:30:00`; turns as degrees, with a minus or an `R` for right. **-** and **+** nudge it.
- **DIR** changes the direction, **RATE** the thrust.
- **UP** and **DN** move the step, **DEL** removes it.

The plan is kept on the console, and in your save.

## Flying it

**RUN** first stops the ship's spin, then starts step 1. **STOP** ends the plan at once: thrusters off, and the torch back to standby if the plan lit it.

The plan also stops if you touch the flight controls, move the torch lever, start another autopilot or dock, or if the module is taken out or damaged. It will not start while the ship is docked to a station, another autopilot is on, or the torch is lit.

The rest is up to you:

- Out of gas, a burn or a turn comes to nothing and the plan goes on to the next step. Only a spin it cannot stop at the start ends the plan.
- The no-wake zone and the reactor's safeties can shut the torch down. The step still runs out its time.
- Torch thrust takes a moment to build and to die away, as it does by hand.
- The console can be closed. A saved game carries on where the plan had got to.

## Super fast-forward

A plan runs through a skip: turns, burns and torch included, using gas and fuel as it goes. It is worked out roughly, as the game's own skip is: steady thrust in stretches of up to a minute. After an hour near a planet expect to be within a few hundred metres of where sitting through it would have put you. A torch burn in a skip heats the ship less than one you sit through.

The skip screen looks ahead along the plan, and refuses the skip if it ends in a planet or its air. It does not look for ships or stations.

## Settings

| Setting | Default | |
|---|---|---|
| `General/Shops` | on | Kiosks that sell the Course Plot module may also have this one. Off: nobody sells it; modules already bought keep working. Read when the game starts. |

## Removing it

Take the module out of the console and sell it before removing the mod.
