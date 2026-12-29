# Flight Plan

Two nav console modules. **Flight Plan** flies a short list of steps by the clock: turn, burn, wait, light the torch. **Cruise** holds a ship's altitude and airspeed in air. Not yet released.

Version 0.4.0, for game version 1.1.0.13. Needs [Torchship](../Torchship/) 0.10.1 and [Ad Aspera Per Ostra](../AdAspera/) 0.14.1 or later.

Flight Plan is a manual autopilot. It does not know where the ship is, where it is going or what is in the way, and it corrects nothing. If your ship has taken on cargo, the burn does less. If you were pointing the wrong way, you still are.

## The Flight Plan module

The Polaris Navigation Flight Plan Module goes in the nav console like any other. Kiosks that stock the Course Plot module may have one. Its panel is the same size as Course Plot's and goes in the same place, under the time slider and beside the map, so you mount one or the other there.

It wears the Course Plot module's picture until it has its own.

## Writing a plan

Nothing is typed. The keys down both sides of the screen work the line beside them.

**The plan page** shows up to ten steps, one beside each key, the total time the plan takes and the delta-v (DV) of its burns. Press a step's key to open it. ADD puts a new one at the end.

| Step | What it does |
|---|---|
| TURN | Turns by so many degrees, up to 360: minus is left, plus is right. It turns at 6 degrees a second, from wherever the ship is pointing. |
| RCS | Fires the thrusters forward, back, left or right for so long, at full, 75, 50, 25 or 10% thrust. |
| WAIT | Does nothing for so long. |
| TORCH | Sets the torch to one of Torchship's firing rates for so long, then back to standby. |

**A step's page** has what it is on the left (type, direction, thrust or rate, and how long a turn takes) and what to do with it on the right: move it earlier or later, insert one before it, delete it. Under those, DELTA-V is how much a burn changes your speed. At the bottom is when the step ends, counted from now. PLAN goes back.

On this page the four keys under the screen set its time or angle, shown in amber:

| | - and + | -- and ++ |
|---|---|---|
| Time | 1 second | to the next whole minute |
| Turn | 1 degree | to the next 15 degrees |

A turn goes down through 0 to the left. Hold a key down and it repeats. After two seconds, times go ten times as far.

The plan is kept on the console, and in your save.

## On the map

**Looking ahead.** Move the map's time slider, on any nav console, and the whole map shows that later moment: every ship, station and planet where it will be, with its name. Ships with a plotted course are on it. Everything else coasts. The map stays on what it follows, and MAP AHEAD in the corner says how far ahead you are looking.

**With the Flight Plan module and a map on the same panel,** your ship is where the plan takes it, and the map also shows:

- **The way there:** an orange line, with a tick where each step ends and a small box where you are now. It is drawn as your target sees you, so the target sits still and the line shows you closing on it or drifting past. With no target it is drawn from what the map follows, or else from the nearest big body.
- **In the corner:** your distance from the target at that time (RNG), your speed relative to it (VREL), and the closest you come to it on the way.
- **Arrows at the edge** when something is off the map: one for the target, two for your ship. Zoom out, or set Tracking Mode to it.

As you work on a plan, the time slider goes with it: to the end of the step you have open, or of the whole plan on the plan page. On the plan page, - and + take the map through the plan, one step's end at a time; ++ goes to the end and -- back to the present. The step you are at turns amber. Move the slider yourself and it stays there until the next change. RUN, or another panel, takes the map back to the present.

While the ship is docked to a station or on another autopilot there is no line, since a plan cannot start from there. The forecast also stops where the ship would meet air or ground, and the corner says when.

It reckons with the thrust and mass you have now, a steady torch, and gas and fuel to the end. It is a sketch, not a promise, and nothing in flight steers to it.

## Flying it

**RUN** first stops the ship's spin, then starts step 1. The button lights. To stop the plan at once, press the lit RUN button: thrusters off, and the torch back to standby if the plan lit it. While it runs, the step in hand is amber and counts down, and the other keys do nothing.

The plan also stops if you touch the flight controls, move the torch lever, start another autopilot or dock, or if the module is taken out or damaged. It will not start while the ship is docked to a station, another autopilot is on, or the torch is lit.

The rest is up to you:

- Out of gas, a burn or a turn comes to nothing and the plan goes on to the next step. Only a spin it cannot stop at the start ends the plan.
- The no-wake zone and the reactor's safeties can shut the torch down. The step still runs out its time.
- Torch thrust takes a moment to build and to die away, as it does by hand.
- The console can be closed, or turned to another panel. A saved game carries on where the plan had got to.

## Super fast-forward

A plan runs through a skip: turns, burns and torch included, using gas and fuel as it goes. It is worked out roughly, as the game's own skip is: steady thrust in stretches of up to a minute. After an hour near a planet expect to be within a few hundred metres of where sitting through it would have put you. A torch burn in a skip heats the ship less than one you sit through.

The skip screen looks ahead along the plan, and refuses the skip if it ends in a planet or its air. It does not look for ships or stations.

## The Cruise module

The Polaris Navigation Cruise Module holds your ship where she is in the air: same altitude, same airspeed. It tunes your thrust, and turns the nose to where level flight takes the least of it.

**Press ENGAGE** and the button lights up: it holds the altitude and airspeed you have at that moment. If the button stays dark, the ship's log and yours say why. Engaged in a dive or a climb, it levels off and comes back to that altitude. If you are hardly moving, it hovers. Then tune:

| | - and + | -- and ++ |
|---|---|---|
| Altitude | 0.1 km | to the next whole km |
| Airspeed | 1 m/s | to the next 10 m/s |

Hold a key down and it repeats; after two seconds the - and + go in the larger steps. It climbs and descends at up to 50 m/s.

**It is gentle.** Changes come on smoothly, so nobody is thrown off their feet, and the crew feel no more than about a quarter of a g beyond level flight. Levelling off from a dive you engaged in is firmer: up to 1 g more than level flight, about 1.9 g at Venus. That hurts nobody, but anyone walking about with a heavy load, or in a suit, will be slow on their feet until it is over. It still takes room: a 300 m/s fall costs about 5 km. Close to the ground it pulls harder if it must. If you engage while the air is already braking you hard, it cannot spare you that.

- **SET and NOW:** what it is holding, and what you are doing. Off, SET is dashes. Both go by the same planet as Target Data. AIRSPEED is the part along the horizon, both what is set and what is so, since that is what it holds. Air Data and Target Data show your whole speed: the same in level flight, more while you climb or descend.
- **The two bars** show the thrust it is using, forward or back and to the side, out from the middle. At the end of the bar is full thrust. A light ship on big rotors shows only a sliver.
- **It trims the nose for you.** At speed it slowly turns the ship to face the way she is going, at the angle where staying up takes the least thrust, and you see the bars get shorter. Engaged side on or tail first, she comes round in about 15 to 45 seconds. At a hover, or too slow for the air to matter, it leaves her angle alone.
- **What the best angle is depends on Ad Aspera's `RealLift`.** With it off, that is about level. With it on, the hull and wings lift only while the nose is above the way you are going. In thick air a small ship with big wings settles with her nose about 10 degrees up at 60 m/s, but only 1 at 200. A heavy ship on small wings wants far more. A ship too heavy for her rotors may stay up this way where she would have sunk.
- **When it waits:** if turning would lose height, throw somebody, or slow her harder than her thrust can answer, it holds her as she lies and turns once it can. A small ship going tail first at 200 m/s in thick air may stay tail first.
- **Turning on gas costs gas.** On rotors it is free. It never spends more than a tenth of the gas aboard just to face forward.
- **Rotors or gas** as the engine mode on your console says. On gas it burns your tanks to stay up. Rotors need their electricity.
- **Your throttle** stays where you set it, and does not limit Cruise.
- **Not enough thrust?** It gives the altitude all it can, and the airspeed what is left. It says nothing about it: NOW does not reach SET. It does not let go either, and keeps trying. In air too thin for your rotors you sink until they bite, and if you get lighter or stronger it takes you back up by itself.
- **With another ship docked** it holds and trims the pair as one. They turn about the middle of the two, so your own altitude can be some tens of metres out until they are round.

**It lets go** if you press the lit button again, touch a thrust or turn key, start another autopilot or a flight plan, or dock or moor. Also if the console loses power, the module is taken out or damaged, or another planet or moon becomes the nearest. The button goes dark, and the reason goes in the ship's log and yours. If it was not your own doing, the console sounds its alarm too.

**Super fast-forward is refused** while it is on: the game would take you through hours in one step, and nothing would hold you up. Up to 16x is fine. A saved game carries on holding.

**Where to mount it:** a stock ship built for air has an empty space at the console's lower left. Cruise takes half of it, and Air Data fits in the other half, so you give up nothing. On a ship with a torch that space is the Torch Drive module's, and on most small ships the Sensors module's. There, take out what you need least in air: Course Plot on a torch ship, Sensors on a small one. Either makes room for both. Like any module, it can go wherever it fits. Kiosks that stock the Course Plot module may have one.

How it works, and which choices are ours: [docs/CRUISE.md](docs/CRUISE.md).

## Settings

| Setting | Default | |
|---|---|---|
| `General/Shops` | on | Kiosks that sell the Course Plot module may also have the Flight Plan module. Off: nobody sells it; modules already bought keep working. Read when the game starts. |

## Removing it

Take the modules out of the console and sell them before removing the mod.
