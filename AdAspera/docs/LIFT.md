# RealLift: air on a tilted hull

Ad Aspera 0.23.0, `[Atmosphere] RealLift`, off as standard until the author has flown it. Tested outside the game (`tools/lift-tests.sh`), not in play.

**The author:** "we want to find a balance where the current game magic rotors work but flight is more intuitive"; "no air turning the nose"; "it just wants more realism". Lift rotors are left as they are. Wind and gusts are for later, if at all: "I'm not sure gusting or rough air would actually be noticeable in play in any useful way."

## The game's rule (1.1.0.13, `Ship.CalculateLiftDrag`, `ShipSitu.CalculateLiftDrag`)

- Drag area goes from Front to Side in a straight line with the sine of the angle between nose and travel. Side comes from the ship's length plus width; Front is Side over a hundredth of its `StatAeroLift` points. At 14 degrees a well-winged ship has ten times its nose-first drag.
- Lift pulls against gravity whichever way the ship lies, is greatest at no angle at all, and is divided by the mass twice, drag once. A 51 t ship with 3,700 points gets 0.2% of its weight at 100 m/s; an Air Racer gets 4 g at 150.
- Worked out at most every 0.33 s, after the ship has moved, for ships loaded in full, and held until the next time.

## Ours (`Torch/HullAir.cs`)

`force = -1/2 rho v (Front u + K w n)`, `K = Wing (1 - t) + (Side - Front) t`, `t = |w| / v`

u is the velocity through the air, w its part across the hull, n that direction. Wing is 0.005 m2 a point, at most 2 (Side - Front). Drag nose first and side on is the game's to the last digit, and no angle pushes harder than side on. Divided by the mass once. The form is Astra's (Codex), from a sketch with sine-squared drag that broke that last rule.

| Level flight on forward thrust alone, at the cloud cities | The game | Ours |
|---|---|---|
| 51 t, 3,700 points, 200 m/s | 14 degrees, 3.7 g of thrust | 12 degrees, 0.5 g |
| Squall, 100 m/s | 13 degrees, 2.1 g | 4 degrees, 0.1 g |
| Air Racer, 70 m/s | 1 degree, 0.2 g | 5 degrees, 0.2 g |

## In the step (`Torch/Game/RealLift.cs`)

- Worked out for every step just before the ship takes it, in short steps of its own (at most a fifth of the speed gone to the air in each), and handed to the game as a mean, in `vAccLift` and `vAccDrag`. Everything that reads those goes on as before. At the 0.33 s of the game's own, an Air Racer at 300 m/s would swing out of control.
- **The game moves bodies before ships.** Venus goes 19 km in a 16x step. The air must be read from where the body was at the start of the step (`Carry.State`), or a ship climbs by itself, faster the faster the clock.
- Docked ships: all their hulls' force over all their mass, on every one.
- A ship on a plotted course is moved by the course, so it only feels the push. In the step where the course runs out it flies on its own again.
- A ship others are moored to is stepped by herself and never brought back to the group, so the group's push is worked out once, before she moves, for both.
- In a step longer than two seconds the air is looked up again as she goes. A skip begun while climbing out of the air would otherwise drag her for the whole hour.
- A ship let go and put out of play loses the push she had; the game would keep it on her for good.
- Hold station beside a cloud city counts the air's push in advance. The cities go round Venus at 37 m/s and the game's air stands still, so a ship side on beside one meets about half a g (51 t) to 1.7 g (Air Racer).

## With Cruise (Flight Plan 0.3.0, branch `torchships-yards`)

Cruise 0.2.0 gave its order before this mod worked out the push, so it always planned on the last step's air. Seven checks of its suite failed with RealLift on (27 December 2026): five on how hard the change of g is for the crew, a 1.1 t ship 6 m low for a while, and a falling ship drifting sideways. From 0.3.0 it asks `RealLiftAir.Alone` or `Share` for the coming push first. **It finds `On`, `Felt`, `Alone` and `Share` by name: change those, or what they take, and change `FlightPlan/Torch/Game/AirAhead.cs` with them.** Its suite now runs with RealLift off and on and passes both. Two checks were wrong under real lift and were changed: a falling ship does drift sideways, and a 1.1 t ship on rotors alone is given 45 seconds to come back to her height, not 30, for the air can throw her a long way down first (she is still 6 m low at 30). What level flight takes is in `FlightPlan/docs/CRUISE.md`.

Cruise also trims (the author, 28 December 2026: "Cruise can tune angle to level flight with least work from rotors / RCS."). It turns the nose to where these rules make level flight easiest. To find that angle it calls `Alone` or `Share` with no step to come, up to about 320 times every second or two while she is at speed, with the ship laid at other angles and put back. So neither may keep or change anything but the lift and drag.

## Known and left

- NPC ships close enough to be loaded in full feel it too. Their autopilots do not allow for lift, so a fast one may drift or overshoot. Look for it in play before doing anything.
- The nav map's look ahead and the skip screen's path leave the air out, as the game's do.
- The air never turns the nose into the airflow (the author's ruling). Cruise does, by the ship's own rotors or thrusters.
