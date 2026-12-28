# The Cruise module

A second Polaris module in this mod, new in 0.2.0. It holds a ship at the altitude and airspeed she has when it is engaged, by thrust alone. What the player is told is in the README.

| File | What is in it |
|---|---|
| `Torch/CruiseModel.cs` | The sums: the thrust that holds her, the keys, the panel's layout. No game code |
| `Torch/Game/Cruise.cs` | Engaging, letting go, each tick, the save, and the hooks |
| `Torch/Game/AirAhead.cs` | The air's push in the step to come, under Ad Aspera's RealLift (0.2.1) |
| `Torch/Game/CruiseChip.cs` | The module as a thing: definition, price, shops, pictures (`res/`) |
| `Torch/Game/CruisePanel.cs` | The panel, made from Flight Dynamics' plate and Course Plot's keys |
| `Tests/CruiseTests.cs` | Run by `tools/flightplan-tests.sh` |

**The names must not change.** The item is `ItmNavModCruise` (damaged, `ItmNavModCruiseDmg`), its panel `NavModCruise`, and the console keeps `crOn` (what is held, in the save alone) under "Panel A".

## The author's rulings (27 December 2026)

- "Cruise is probably flight plan, it's the atmo equivalent for flight plan."
- "Engage first, it then holds current level and speed. You tune those after you turn it on."
- "It just tunes your throttle", with different forward/back and sideways amounts. A split thrust control for the pilot is an idea for later, not built.
- "You hold on rotors, not gas. Usually. If you do it on gas, erm, well done? Cruise will let you regardless."
- "Why would you steer? You're in horizontal flight at a set altitude. There is no steering to do." So it keeps the nose's angle to the horizon by itself.
- "If I turn the ship, I'm assuming manual control and the cruise control disengages."
- "Accel and decel need to ease between values. This falling over constantly thing is no good. A short ease is fine." Said of the torch; Cruise keeps to it too.
- "No need for settings switch to turn it off. If you opt in, you're in."
- "Text can't change on a lit button, only illumination." (27 December 2026) So the button says ENGAGE, off and on.
- "I'm not sure about short of thrust. I kind of want to just see it never match and keep trying. You don't get told what is wrong, it tries and it fails and keeps trying. Same with altitude - if you don't have the thrust, you end up just... not there." (27 December 2026) So there is no warning of any kind: no lamp, no colour, no line in a log. SET and NOW not agreeing, and the thrust bars, are all the pilot sees.
- "And we can fix flight plan - no magic text. Plenty of examples of how to do it that don't require cheating." (27 December 2026) So Flight Plan's button says RUN, idle and running.

## Ours, not rulings

- **The airspeed held is the level part.** Diving at 180 m/s with 620 along, it holds 620. A straight fall becomes a hover. Under 1 m/s along is a hover.
- **The slider does not cap it.** She would sink with thrust to spare.
- **Steps:** altitude 0.1 km, or to the next whole km; airspeed 1 m/s, or to the next ten. No lower than 100 m.
- **Gentle changes:** at most 50 m/s up or down. It gathers way at 2 m/s2 and comes to a stop at 2.4, so the crew feel no more than a quarter of a g beyond level flight. The airspeed changes at 2 m/s2.
- **Levelling off after ENGAGE is firmer.** Engaged in a dive, it pulls up to 1 g beyond level flight until she stops falling: about 1.9 g felt at Venus. From 300 m/s straight down at 60 km that takes about half a minute and 5 km. Engaged in a climb, it lets them be nearly weightless until she is level, as they were while she coasted. It eases in and out like everything else.
- **What 1.9 g does to a crew.** It hurts nobody. The game warns of passing out from 4 g, or 2.5 for somebody Feeble, Fragile and Unfit at once, and injures from 9. It does count what people carry: at 1.9 g a load weighs about twice what it does in level flight, so somebody on their feet with a heavy load, or in a suit, is slow, or can hardly walk, until she is level. Where level flight is already heavy, the pull stops at 2.4 g.
- **Harder only near the ground.** If that would not stop her 50 m up, it uses what will. A dive at 250 m/s from 1 km is stopped at about 65 m, with about 2.2 g felt.
- **The thrust is eased:** what the crew feel changes by at most 2 g a second, and by at most 0.19 g in one game step however long, at any clock rate. The game knocks down anybody on their feet at 1 g a step and shakes the view at 0.2.
- **Hard air is the exception.** Engage in a fast dive with the air already braking her at several g, and that air letting up can change by more than 1 g a step, with Cruise or without it. It adds no thrust to that, and softens it where it can do so without pushing her backwards.
- **Letting go is eased too,** in about half a second, unless somebody else takes the ship: the pilot's keys, an autopilot, a flight plan, a mooring or a time skip. Those get her at once.
- **A tenth of the thrust is kept in hand for the height** before any goes to gathering airspeed. With none, a winged ship at the end of her thrust swings up and down by a kilometre or two.
- **Height first,** but never at the price of running away. Thrust for height may slow her to a stop, but not push her past the airspeed that is set, nor backwards. Without that rule a ship lying nearly level in thin air got 15% more lift by accelerating along the horizon, to 3.5 km/s.
- **Short of thrust it goes on as before.** It gives what it has, never changes SET and never lets go for that. With the thrust back (cargo dropped, thicker air, a turbo on) she goes to her figures with no key pressed. The checks do this with an overloaded Myna.
- **From a hover,** an airspeed set later goes the way the nose leans, or anticlockwise with the nose straight up or down.
- **A super fast-forward is refused** while any ship is on Cruise. The game takes one as a single step of hours, and does not charge the rotors' electricity for it. Any other jump of a minute or more makes it let go and say so. 2x to 16x are held.
- **AIRSPEED NOW is the level part,** the thing that is held, so that SET and NOW can be compared. Air Data and Target Data show her whole speed. The two agree in level flight. Climbing at 50 m/s with 60 along, Cruise shows 60.0 and Air Data 78.1. A minus means she is going the other way.
- **The same goes for everything printed on the panel.** No label changes its words or its colour, and only the figures in the four windows change. The checks run both panels' own code and fail if it writes anywhere but in Cruise's windows or on Flight Plan's screen.
- **A lit button is made the game's way.** Course Plot's COURSE ENGAGE, Mooring Control's TETHER and the Diagnostics keys each carry one word twice, in dark letters and in lit ones. The game's `GUIBtnLitRim` shows the lit half, and a bright rim, while the key is on. ENGAGE and RUN are printed by one routine (`Panels.Print`) that does the same. It adds a soft glow behind the lit word, the game's own lamp picture dimmed, because at game size the rim alone is hard to tell from dark, and it makes the dark letters a lighter grey than the game's so they can be read.
- **Why it let go is never on the panel.** It is written once in the ship's log and once in the crew's. If it was not the pilot's own doing, the console's alarm sounds too and its screen says so. The same goes for why ENGAGE was refused: the button stays dark.
- **ENGAGE is never refused for want of thrust, nor for the engine mode.** With no gas, no rotors or far too much cargo she engages, tries and falls short.
- **ENGAGE is refused** only when: the ship is held by a station or a mooring; an autopilot has her, or one docked to her (a plotted course, station keeping, hold thrust); a flight plan is running; Cruise is already on from another console or a docked ship; or there is no planet or moon to hold to.
- **It lets go** only when:
  - the pilot does something: the button, a thrust or turn key, an autopilot, a flight plan. These go in the logs without an alarm.
  - the ship docks or moors, the console loses its power or leaves the ship, the module is damaged or taken out, another body becomes the nearest or there is none, or time jumps a minute or more in one step. These sound the alarm too.
- The price ($380, damaged $80), the shops, the place on the console, the pictures.

## Its place on the console

The game never mounts a module that is newly put in: it waits in the tray, and the pilot drags it to any free space. So what a module has is a size and a usual place, not a slot. Cruise is 0.25 wide and 0.2 high, and its usual place is `0|0.2|0.25|0.4`, at the lower left.

What the stock consoles hold there, by the game's 1.1.0.13 data (the consoles in its ship files, stations and test ships included):

| Place | Stock module | On which stock consoles |
|---|---|---|
| Lower left, 0.4 high | Torch Drive | torch ships |
| | Sensors | pods, armed ships, a few torch ships |
| | nothing | **all ten built for air:** Squall, Tricorn, Sundancer, Boomerang, Air Racer, Ostrich A4R and A8R, Volatile Aero, Hand of God, one of the Ibexes |
| Left, 0.4 high | Course Plot (Flight Plan's too) | torch ships |
| | Weapons | armed ships |
| Right, middle | Flight Dynamics (Air Data's too) | the ships built for air, a few torch ships |
| | Mooring Control | pods, armed ships |
| Right, above it | Transponder | nearly all |
| Top right | Warnings | nearly all |

So on a ship built for air it costs nothing, with Air Data below it and Flight Dynamics still in. No stock pod or torch ship of the usual sort has a free space of its size.

**The Transponder is only a switch and a label.** With the module out, the ship's transponder goes on as it was, sending or silent, and the setting stays in the save. It can still be read and switched at the transponder itself (`GUIXPDR`). What is lost is doing that from the console. So giving it up does no harm, but there is no need to.

## How it holds

Every tick, just before the game moves the solar system on, it reads what the ship is about to feel: the body's pull, the lift and drag the game has worked out (shared out by mass among docked ships, as `DockGroup` has it), and the curve of the path. The thrust is what cancels that, plus a small correction for what is off. So nothing builds up, and the length of the step hardly matters. The thrust goes through `Ship.Maneuver`; no speed or position is ever written.

- What full thrust gives is worked out as `Ship.Maneuver` does it, from `Ship.CurrentRotorEfficiency`, which is where Ad Aspera puts its own figure (`Rotors.Efficiency`), and `Ship.RCSAccelMax`. What the thrusters really gave is measured each tick and carried into the next, so worn or hot-gas jets are allowed for.
- A turn order adds its amount times the step to the spin, and the ship's step the same again. Running rotors add `Ship.GetRotorMomentum()` to every order, so it is taken off first.
- The easing works on what the crew feel, not on the thrust: the sum of thrust, lift and drag that the game itself uses in `Ship.Gravity`. So when the air changes the thrust answers at once.
- The climb is held to what 20 seconds of the thrust to spare could stop. Without that a ship bobs at its ceiling.
- The game puts a ship that is not thrusting on rails, where thrust does nothing; `CanFollowOrbit` and `LockToOrbit` are told no while it is on.

### Under Ad Aspera's RealLift (0.2.1)

With `RealLift` on, Ad Aspera works the air's push out as the ship takes the step, from the speed, the lie of the hull and the thrust it was just given. What the ship still carries from the last step is out of date. So before it gives an order, Cruise has Ad Aspera's own routines (`RealLiftAir.Alone`, or `Share` for docked ships) work out the push for the order it has in mind. It then corrects the order until the two agree, in ten rounds at most. The ship is left as she was found: only her lift and drag are written, and the step writes those again.

- The routines are found by name. If Ad Aspera changes them, Cruise goes back to what the ship carries, as with RealLift off, and the check "Ad Aspera's routines are where Cruise looks for them" fails.
- Its forecast agrees with the step to 0.00 m/s2 at 1x, in up to 17 g, and to 0.03 at 16x, in up to 9 g.
- Switching the setting in flight costs about 1 mm of height at 1x and 0.2 m at 16x, and nothing is felt.
- **The rule for the crew, checked with 400 random engagements** (five ships, 45 to 110 km, up to 200 m/s up or down and 400 along, any lie, spinning or not), RealLift off and on. Each is flown beside the same ship turned the same way with no thrust. Nobody is knocked down whom the air would have left standing, and where the air alone knocks nobody down, Cruise adds at most 0.19 g a step.
- **Stopping a spin in hard air is felt.** In air pulling 21 g, a ship spinning at 23 degrees a second changes by 1.4 g a step once Cruise has stopped the spin, and by 0.4 if she is left tumbling. That is the air on a hull that no longer turns, not the thrust: with no thrust and the same turning it is also 1.4.

**What it does to level flight,** at 60 m/s and 50 km with `RealHeights` off, in g of thrust, RealLift off and then on. No reactor fuel aboard, so dry and wet mass are the same.

| Nose up | Squall, 5.8 t dry and wet | Boomerang, 2.9 t dry and wet | A 51 t hull, 3,700 points of wing |
|---|---|---|---|
| 0 degrees | 0.74, 0.88 | 0.48, 0.88 | 0.88, 0.88 |
| 5 | 0.79, 0.56 | 0.58, 0.41 | 0.88, 0.86 |
| 10 | 0.90, 0.29 | 0.77, 0.20 | 0.90, 0.82 |
| 20 | 1.22, 0.48 | 1.24, 0.90 | 0.97, 0.73 |

Nose level it takes more thrust than before, for the game lifts a level nose and RealLift does not. At 200 m/s in the same air the light ships want their nose only a degree or so up: at 10 degrees the Squall is lifted so hard that it takes 6.2 g to hold her down (5.5 with RealLift off). The heavy hull is best at about 12 degrees, 0.5 g for 2.7. In thin air every ship wants more: with `RealHeights` on, at 68 km and 200 m/s, the Squall is best at about 21 degrees. `tools/flightplan-tests.sh` prints the whole table.

On a game update look again at `Ship.Maneuver`, `StarSystem.UpdateShip`, `DockGroup`'s lift and drag, `Ship.Gravity` (the knock-down), `GUIFFWD.GetCollisionInfo` and `SetSlider`.

## Tested outside the game only

The ships are real ones by their figures, but they are not the game's own ship objects: the mass, the tank of gas and the spinning up of rotors are stood in for. The panel has never been drawn by the game. Not known until played: whether the rotors' electricity lasts (they draw five times their idle power, ten with turbo, all the while it holds), how the rotors sound held on for an hour, and what the crew do in the changing pull.
