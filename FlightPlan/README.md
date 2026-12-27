# Flight Plan

A nav console module that flies a short list of steps by the clock: turn, burn, wait, light the torch. With it comes a second module, Air Data, for dives and scooping. Not yet released.

Version 0.1.2, for game version 1.1.0.13. Needs [Torchship](../Torchship/) 0.10.1 and [Ad Aspera Per Ostra](../AdAspera/) 0.14.1 or later.

It is a manual autopilot. It does not know where the ship is, where it is going or what is in the way, and it corrects nothing. If your ship has taken on cargo, the burn does less. If you were pointing the wrong way, you still are.

## The module

The Polaris Navigation Flight Plan Module goes in the nav console like any other. Kiosks that stock the Course Plot module may have one. Its panel is the same size as Course Plot's and goes in the same place, under the time slider and beside the map, so you mount one or the other there.

It wears the Course Plot module's picture until it has its own.

## Writing a plan

Nothing is typed. The keys down both sides of the screen work the line beside them.

**The plan page** shows up to ten steps, one beside each key, and the total time the plan takes. Press a step's key to open it. ADD puts a new one at the end.

| Step | What it does |
|---|---|
| TURN | Turns by so many degrees, up to 360: minus is left, plus is right. It turns at 6 degrees a second, from wherever the ship is pointing. |
| RCS | Fires the thrusters forward, back, left or right for so long, at full, 75, 50, 25 or 10% thrust. |
| WAIT | Does nothing for so long. |
| TORCH | Sets the torch to one of Torchship's firing rates for so long, then back to standby. |

**A step's page** has what it is on the left (type, direction, thrust or rate, and how long a turn takes) and what to do with it on the right: move it earlier or later, insert one before it, delete it. Under them is when the step ends, counted from now. PLAN goes back.

On this page the four keys under the screen set its time or angle, shown in amber:

| | - and + | -- and ++ |
|---|---|---|
| Time | 1 second | to the next whole minute |
| Turn | 1 degree | to the next 15 degrees |

A turn goes down through 0 to the left. Hold a key down and it repeats. After two seconds, times go ten times as far.

The plan is kept on the console, and in your save.

## On the map

With the Flight Plan module and a map on the same panel, the map shows where the plan would take you: an orange line, with a tick where each step ends. On a console with more than one panel, a map on another panel shows only what it always did.

- The time slider's ghost of your ship follows the plan, position and heading, instead of coasting.
- As you work on a plan, the time slider goes with it: to the end of the step you have open, or of the whole plan on the plan page. It follows each change. On the plan page, - and + take the map through the plan, one step's end at a time; ++ goes to the end and -- back to the present. The step you are at turns amber, and its time is written under the plan as the map's time control writes it, so you can also set that by hand. Move the slider yourself and it stays there until the next change. RUN, or another panel, takes the map back to the present.
- While the ship is docked to a station or on another autopilot there is no line, since a plan cannot start from there. The slider still goes with the plan, and the map shows where everything else will be.
- The line is drawn as seen from whatever the map is following. If that is your own ship, it is drawn from the nearest big body.

It reckons with the thrust and mass you have now, a steady torch, and gas and fuel to the end. It is a sketch, not a promise, and nothing in flight steers to it.

## Flying it

**RUN** first stops the ship's spin, then starts step 1. The key lights and becomes **STOP**, which ends the plan at once: thrusters off, and the torch back to standby if the plan lit it. While it runs, the step in hand is amber and counts down, and the other keys do nothing.

The plan also stops if you touch the flight controls, move the torch lever, start another autopilot or dock, or if the module is taken out or damaged. It will not start while the ship is docked to a station, another autopilot is on, or the torch is lit.

The rest is up to you:

- Out of gas, a burn or a turn comes to nothing and the plan goes on to the next step. Only a spin it cannot stop at the start ends the plan.
- The no-wake zone and the reactor's safeties can shut the torch down. The step still runs out its time.
- Torch thrust takes a moment to build and to die away, as it does by hand.
- The console can be closed, or turned to another panel. A saved game carries on where the plan had got to.

## Super fast-forward

A plan runs through a skip: turns, burns and torch included, using gas and fuel as it goes. It is worked out roughly, as the game's own skip is: steady thrust in stretches of up to a minute. After an hour near a planet expect to be within a few hundred metres of where sitting through it would have put you. A torch burn in a skip heats the ship less than one you sit through.

The skip screen looks ahead along the plan, and refuses the skip if it ends in a planet or its air. It does not look for ships or stations.

## The Air Data module

The Polaris Navigation Air Data Module is an instrument, for dives and scooping. It goes in the nav console and is sold where the Flight Plan module is. Its panel is the size of Flight Dynamics' and goes in the same place, so it can stand in for that one, Mooring Control or the Transponder.

| Window | What it says |
|---|---|
| ALTITUDE | How far the ship is from the surface. The same figure as Target Data's RNG under Point of Ref. |
| ABOVE AIR | How far the ship is from the edge of the air: minus inside it, plus above it. The edge is where the pressure is 0.05 kPa, the game's own line for air. |
| CLIMB RATE | Metres a second straight up. Minus is down. |
| AIRSPEED | Speed through the air. The same figure as Target Data's VREL: the game's air does not turn with the planet. |
| AIR TEMP | The temperature of the air outside. |
| RAM TEMP | How hot the air runs against the hull at this speed, from Ad Aspera. Amber from 440 K: Torchship's atmosphere scoop shuts itself at 450. |
| PRESSURE | The pressure outside. |
| AIR MIX | The three largest gases in it, by share of the pressure. No air in the game has more. One decimal under 10%, two under 1%, so that you can watch Venus's sulphuric acid thin out as you climb. |

**A dash** means there is nothing true to say. The pressure and temperature need at least 0.01 kPa outside, and the ram temperature and the mix 0.05. A ship held to a station, the ground or an orbit has no airspeed.

**At a giant** there is no ground. The altitude is the height above the radius the game gives it. There, as anywhere, the game counts you as having crashed when it reaches nought.

**Beside a small moon** with no air, everything about the air goes to dashes, even if a planet's air is close by. The game takes a ship's air from the nearest body by its centre, so the ship really is in a vacuum there. It happens low in Jupiter's air right under Metis. The altitude and climb rate stay the planet's. Far out from everything the two can part as well: ABOVE AIR is always for the nearest body, and ALTITUDE for the one that pulls hardest.

**Beside Target Data.** ALTITUDE and RNG take off the ship's own size, so they reach nought when the game says you have hit. Both go by the body that pulls hardest. They part only while station keeping, when Target Data shows the other ship. VREL also carries on where there is no air, and while the ship is held.

**Where the air is read.** The game takes a ship's outside air the ship's size further up than its middle, and so does this module. The pressure, the temperatures, the mix and ABOVE AIR are therefore for a point twice the ship's size above the ALTITUDE shown: 40 m for each tile of its length, so 1.2 km for a ship of 30 tiles. Flight Dynamics reads its pressure at the ship's middle, so it shows a little more.

A damaged module shows nothing until it is repaired.

## Settings

| Setting | Default | |
|---|---|---|
| `General/Shops` | on | Kiosks that sell the Course Plot module may also have these two. Off: nobody sells them; modules already bought keep working. Read when the game starts. |

## Removing it

Take the modules out of the console and sell them before removing the mod.
