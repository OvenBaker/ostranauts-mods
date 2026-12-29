# Flight Plan: changelog

What changed for players in each version, newest first. For game version 1.1.0.13.

Nothing has been released yet.

## 0.4.0

Test build. Not released. Update Logbook to 0.2.5 with it.

**Looking ahead in time on the nav map now makes sense.** The game draws now and later on top of each other, and close to a planet the two are never on the screen together. Now the map shows one moment: everything where it will be, with its name.

- **Your ship is where the plan takes it.** Ships that coast keep to their orbits, instead of flying off in a straight line.
- **The map stays on what it follows,** and the crosshair stays on your target. You can pick a target while looking ahead.
- **In the corner:** how far ahead you are looking, your distance from the target then, your speed relative to it, and the closest you come to it on the way.
- **The orange line is drawn as your target sees you.** The small box is where you are now.
- **Arrows at the map's edge** point to what is off it: one for the target, two for your ship.
- Without the module, the map looks ahead the same way, with your ship coasting. The line and the figures come with the module.

**Burns show their delta-v:** the change in speed for each thruster or torch step, and for the whole plan.

## 0.3.0

Test build. Not released.

**Cruise trims the ship.** At speed it turns the nose to the angle where holding your altitude takes the least thrust, slowly and by itself.

- **She comes round to face the way she is going,** even if you engage side on or tail first. That takes about 15 to 45 seconds, and she keeps her altitude. If the air is too hard to turn in, she waits.
- **With Ad Aspera 0.23.0's `RealLift` on,** the wings now carry what they can: on gas, a Squall at 60 m/s uses about a quarter of what she would with her nose level. A ship too heavy for her rotors may stay up on her wings.
- **With `RealLift` off** she simply settles level.
- At a hover your angle is left alone. A turn key still switches Cruise off.

**Fixed:** asked for more speed than her thrust can hold down, a fast winged ship no longer jumps up several kilometres and starts again. She stops gaining speed in time.

## 0.2.1

Test build. Not released.

**Cruise is ready for Ad Aspera 0.23.0's `RealLift`.** With that setting on, the air's push changes as the ship moves through it, and Cruise was always one step behind. Now it works out the push of the coming step first.

- It is as gentle on the crew as with the setting off.
- With the nose a few degrees up the wings carry part of the ship, and you see the thrust bars get shorter.
- The setting can be switched in flight without a jolt.
- With the setting off, nothing has changed.

## 0.2.0

Test build. Not released.

**New: the Polaris Navigation Cruise Module,** for flying in air.

- **ENGAGE** holds the altitude and airspeed you have at that moment. Then tune them with the keys. It keeps the ship's angle to the horizon by itself.
- **It only tunes your thrust,** forward and back and sideways, on rotors or gas as your engine mode says.
- **It is gentle:** every change comes on smoothly, so the crew keep their feet. Coming out of a dive it pulls up to 1 g more than level flight, and a 300 m/s fall costs about 5 km.
- **Short of thrust,** it puts the altitude first and keeps trying. You see NOW fall short of SET, and it gets there by itself if the thrust comes back.
- **Touch a thrust or turn key** and it lets go. It also lets go when you dock, start another autopilot, or lose the console's power. The button goes dark, and the reason goes in the ship's log and yours.
- **It works up to 16x.** Super fast-forward is refused while it is on.
- On a stock ship built for air it goes in the empty space at the console's lower left, with room beside it for Air Data. Sold where Flight Plan is.

**The Flight Plan Module's RUN button always says RUN.** It used to change to STOP. Now it lights while the plan runs, and pressing the lit RUN button stops it.

## 0.1.3

Test build. Not released.

**The Air Data module of 0.1.2 has moved to Torchship 0.23.0.** Update both mods together, and one you bought stays where it is.

- The Polaris Navigation Flight Plan Module: up to ten steps of turns, thruster burns, waits and torch burns, flown by the clock. Written with keys, no typing. Turns are minus for left and plus for right, and show how long they take.
- The map shows where the plan would take you, and the time slider's ghost of your ship follows it. The slider goes to the end of the step you are working on, or of the whole plan, and moves as you change it. On the plan page, - and + step it through the plan. The plan's total time is shown too.
- RUN stops the ship's spin before the first step.
- Plans run through a super fast-forward.
