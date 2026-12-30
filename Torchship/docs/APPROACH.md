# The Approach module

Testudo's. It takes the ship to a stop near its target, turns on station keeping there, and lets go. What it does for the player is in the README; its place among the others is in `NAV-MODULES.md`.

| File | What is in it |
|---|---|
| `Torch/ArriveModel.cs` | The sums: the thrust, the time and delta-v, the keys, what the display reads and where. No game code |
| `Torch/Game/Arrive.cs` | Engaging, letting go, each tick, the save, and the hooks |
| `Torch/Game/AirAhead.cs` | The air's push under RealLift, shared with Cruise |
| `Torch/Game/ArrivePanel.cs`, `ArriveChip.cs` | The panel; the module as a thing |
| `Tests/ArriveSums.cs`, `ArriveTests.cs` | The sums alone; flown on the game's own ships. Both run by `tools/flightplan-tests.sh` |
| `art/tools/approach-panel-model.py`, `approach-panel.py` | Model and render the parts; make the two pictures in `res`. `approach-panel-preview.py` shows them laid by the module's own figures |
| `art/tools/navmods.py` | The item's small pictures |

It is called Arrive in the code because Approach was taken by Approach View. **The names must not change.** The item is `ItmNavModApproach` (damaged, `ItmNavModApproachDmg`) and its panel `NavModApproach`: Approach View's without the View. The console keeps `apSet`, the speed and distance, and, in a save made while it is on, `apOn`, the target's registration.

## The author's rulings

- "An approach module - takes you to min 1km off target at a given speed."
- "If you want to station keep you toggle that on when you arrive." Changed on 30 December 2026: "After approach completes, it activates station hold automatically." And of station keeping being held to the throttle: "If it's capped, it's capped. That's a you problem." So it is turned on whatever the throttle, and nothing is said about it.
- "Number 2 layout. If you try to drop approach distance under 1km the read flashes "ERR". It does not warn you if your dV exceeds reserves. Don't step through values, hold the button and it changes. Buttons accelerate the longer you hold them, in game time - don't tune this during 16x." (30 December 2026)
- "Don't forget AdAspera changes orbit mechanics. And atmospheric rotor flight." (30 December 2026)

## Ours

- **Station keeping is turned on as the console's own switch does it** (`GUIOrbitDraw.ToggleStationKeeping`), with the console open or closed, and always for the target flown to, whatever is under the crosshair by then. The autopilot is given the console's engine mode and throttle, which it cannot read while the console is closed. It takes the thrust over as it stands, so there is no jolt.
- **What it can do is its own.** With Ad Aspera's `HoldStation` on it holds her up beside a floating city, within the throttle. With that off it is the game's own, which at an open throttle on strong rotors shakes the crew at many g.
- **No more than a g of its own.** A small ship on thrusters can push 6 g. The game warns of passing out from 4, and from 2.5 for the feeble. It means to brake at three quarters of a g, so there is some in hand.
- **What the crew feel is eased, thrust and air together,** by Cruise's own bounds (0.19 g a step). Easing the thrust alone let the air throw a Boomerang's crew about at 400 m/s with RealLift off.
- **A press** is 1 m/s or 0.1 km. After 0.35 s it runs, 8 x t^2.5 m/s and 0.4 x t^2.5 km in t seconds of the game's time: 100 m/s in about 3 s, 1,000 in about 7. While paused only the press counts.
- **ERR** flashes while the key is down and for two seconds after. The distance stays at 1.0.
- **New, it is set** to 100 m/s and 1.0 km. Speeds from 1 to 9,999 m/s, distances to 999 km.
- **Ships and stations only,** not planets, moons or places on the map.
- **ENGAGE is refused** when the ship is held, another module or an autopilot has her, there is no such target, or her thrust could not hold her still there.

## Flying it

- **The speed for the distance** is the least of the one set, the one she can still brake from, and, for the last metres, a quarter of the distance each second. It aims below the braking line by what she covers while the thrust comes round, which at 16x is seconds.
- **Frames are uneven,** so the line is drawn for the usual length of a step and not for the last one.
- **What parts the two** is the pull on her less the pull on the target, and the air. Under RealLift the air answers to the thrust, so it is asked for the push its own order will bring (`AirAhead.Agree`, as Cruise does). Whatever is still missing is measured, step by step, from how the two really moved: Ad Aspera's `CarriedGravity` and `AccurateStep`, a target under way, a torch left lit.
- **The time and delta-v** are sums of the same: turning, speeding up, coasting, braking, the drift across, and holding against the pull for as long as it takes. Drag is left out. In the checks TIME was 5 to 15 s short over 2 to 12 minutes in play and at 16x.

## Checked outside the game, by `tools/flightplan-tests.sh`

1,500 approaches of a point by the sums alone; then the game's own ships over Venus: to a station held in orbit and to one going round free, with a ship in tow, on worn thrusters, with each and both of Ad Aspera's orbit settings off; and in the air on rotors, to a floating station along, up and down, with RealLift and RealHeights each way, to 400 m/s, at 1x and 16x. It stopped within half a metre of the distance set each time, never sank for want of thrust, and the crew felt no more than about 1.7 g. Also every reason to let go or refuse, the save, the skip screen, the shops, and what the display reads.

**Untested:** everything on screen, the keys' sounds and feel, the default place, and the station keeping switch coming on while the console is open. That station keeping takes her over without a jolt, and has her there ten minutes on in orbit and 20 seconds on in the air, was checked with Ad Aspera's.
