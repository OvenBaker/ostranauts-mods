# The nav console modules: a family, and three new ones

29 December 2026. **The design; what is built is said under each module.** The author's idea: modules you can buy that between them do much of what an autopilot does, each with one use, and the pilot going from one to the next.

## The author's rulings

- "I think flight plan moves in there as part of an ecosystem of added modules." So Flight Plan and Cruise move into Torchship. Air Data is there already.
- "I do not want an auto-nav module like I've seen already on the workshop. But I do want you to be able to buy modules and use them to do a lot of that job." "Multiple clicks, across different modules, each of which has a specific use." So no module starts, sets or finishes another.
- "I'd like to be able to dock from the console, instead of the comms panel."
- "These are mostly NOT polaris modules. They are compatible but they come from other companies."
- "If you want to station keep you toggle that on when you arrive." (29 December 2026, asked whether Approach should hold her there.) So Approach stops her and lets go.
- "I think adding undock buttons would crowd the panel." (29 December 2026) So Docking only docks. Leaving stays on the comms panel.
- "Dyonn make instruments, no. Bieler for docking, sure." (29 December 2026) And: "No, approach view is not dyonn." So Bieler makes Docking, and Dyonn does not make Approach View.
- **How panels should look** (29 and 30 December 2026). Every maker uses the stock mount plate and its lettering: "They still end up using the same standard mount plates." No scuffing: "I don't think stock console art has that." But not stock parts alone ("the parts bin approach though doesn't deliver"), and nothing that looks generated ("your work just screams AI concept art. Proportions do not match stock equipment, and it's all in different styles for the sake of it"). "It is all Ostranauts, just different companies during a 20-30 year mixing pot of "old technology". Some things like the MFD are influenced by 80s tech. Some like the torch controls are much more 60s. They have to work together [...] It's... NASA-punk?"
- No knobs: "On a mouse it just feels miserable and sloppy." No counter wheels on the console: "On equipment, sure. Not on the primary control surface." The segment display is Testudo's: "Distinctive but not vibe breaking." The amber airliner display was "a very close second", and is free for another maker. No button that switches what the keys set.
- Cruise's green thrust bars "are already bad and should be fixed". To do with its new face.
- Standing: nothing typed, + and - keys. No label changes its words or colour on a hardware panel. A module that lacks the thrust keeps trying and does not say why. Touch the controls and it lets go. No setting to turn a module off.

## A long trip, start to finish

| Leg | Module | What the pilot does |
|---|---|---|
| Out to 300 km from the station | Course Plot (stock), torch | Plots and engages. Inside 300 km of a full station the game holds the torch at nothing (`FusionIC.CheckNWZ`) |
| 300 km to 1 km | **Approach** | Sets speed and distance, presses ENGAGE |
| All the way | **Approach View** | Watches |
| Inside 5 km | **Docking** | REQUEST, picks the port, DOCK |

## Approach View: eyes only

**Built,** 0.27.0: `APPROACH-VIEW.md`.

Target Data (stock) already prints speed, crossing speed, range, bearing and ETA as text. This is the picture of it, looking from the ship to the target. It works no controls.

- **Bearing:** where the target is relative to the nose.
- **Closing speed** along the line, and **crossing speed** to the left or right of it.
- **Down:** the direction of the ground, height and fall speed, for stations in a planet's air or on its surface. Blank far from any body.
- Ours, not asked for: **miss distance** (how wide she passes if nobody touches anything) and a **brake mark** (the range at which full thrusters must start to stop her at the target).

"Approach view design is good, but it can be narrower and will need to be a proper screen in game technology." (29 December 2026) The drawing, for what is on the screen: `Torchship/art/nav-modules/approach-view-mockup.png`. Its colours and lettering are not to be used.

## Approach: flies to a stop near the target

**Built,** 0.29.0: `APPROACH.md`.

- **Set:** SPEED, and STOP AT (1 km at the least). Keys - and + for each. **ENGAGE** lights while it has the ship.
- It kills the crossing speed, closes at the speed set, brakes, and stops relative to the target. Thrusters or rotors as the engine mode says. Never the torch.
- **It corrects,** unlike Flight Plan. It does not look for anything in the way.
- The panel shows the time and the delta-v the approach will take. From 300 km: about 10 minutes at 500 m/s for 1,000 m/s of delta-v (up to speed and back down), 5 minutes at 1,000 m/s for 2,000, before gravity and the time to speed up.
- Lets go for the same reasons Cruise does, and refuses a super fast-forward as Cruise does.
- **On arrival it lets go** and ENGAGE goes dark. Keeping her there is the stock station keeping switch, and the pilot's to turn on. In a planet's gravity it stays on until something else has her (ours: letting go would drop her).

## Docking: ask, choose, clamp

- **REQUEST** asks the target under the crosshair for clearance, through the game's own message, so its answers, refusals, factions and fees are the game's. Clearance is granted within **5 km** only (`fTargetPointRange` 5 on every answer that grants it). Further out the answer is no.
- **PORT:** two keys. OURS goes through this ship's ports; THEIRS through those of the target that this ship fits (`Ship.GetAvailableDockingPorts`). The choice goes with the request, as it does from the comms panel.
- **DOCK** flies the last stretch slowly, lines up and clamps. It needs clearance and to be within range.
- Lamps: CLEARED, ALIGNED, CLAMPED.
- Wrecks have nobody to ask: REQUEST uses the game's "uncontrolled vessel" procedure, as the comms panel does.
- It does not undock. No control for it on the panel.
- Forced docking after a refusal stays on the comms panel.

To take care of: the game's docking is done by its docking screen (`GUIDockSys`), not by the ship. That screen also makes the autosave, the station picture, the salvage-licence and stolen-ship checks, the tow brace check and the tutorial steps. Done from the map screen, all of those must still happen. The pilot's own docking on the comms side stays as it is.

## Makers

Bieler, NASA ("NASA for air sensors, sure"), Testudo ("Testudo approach is fine") and Polaris are the author's. Cruise: "Cruise is someone else... who makes the aircraft and/or the lift rotors?" The game names no maker for the rotors. Ships with rotors are by Testudo (Squall, Sundancer, Sundancer XR, Tricorn), Van Hummel (Boomerang) and Mobile Space Systems (the Cobra racer). "Van Hummel good for cruise." And "Zhuangzi is good" for Approach View.

"Flight plan is Polaris, it has their MFD design from the comms panel." So a panel's look goes with its maker, and one of another make should not wear Polaris's.

All from the game's data. The names of the items in the save do not change, only what the player reads. The three existing modules carry the Polaris mark now. Without it San Diego's Polaris trader no longer buys Cruise and Air Data.

| Module | Maker | Why |
|---|---|---|
| Approach View | Zhuangzi | Makes ship sensors, and the wide nav console |
| Approach | Testudo | Makes the thrusters most ships have |
| Docking | Bieler | Makes the airlocks and their docking systems |
| Flight Plan | Polaris | Its screen is Polaris's own, from the comms panel |
| Cruise | Van Hummel | Makes the Boomerang, an aero pleasure craft |
| Air Data | NASA | Makes the ship sensors |

## Moving Flight Plan and Cruise in

- Item and panel names, and what the console saves (`ItmNavModFlightPlan`, `ItmNavModCruise`, `crOn` and the plan), stay as they are, so consoles in saves keep their modules and plans.
- The map at a later time (`MapThen`) moves with them and stays on for every nav console.
- `FlightPlan.dll` comes out of the plugins folder in the same install.
- **Done in 0.29.0,** on branch `torchships-nav-modules`, with the installed 0.28.0 (`torchships-0.28`) merged in.
- The code is in `Torchship/Torch` and `Torchship/Torch/Game` in its own namespace, `Torchship.NavMods`, which is how `Torchship.cs` knows to put its patches on after all the others, in the order they had as a mod loaded after Torchship.
- An old `FlightPlan.dll` left behind stays off by itself: it looks for `Torchship.TorchLever` before it does anything, and that is `RateLever` now. Checked by running the installed 0.4.0's own check against this build.
- A module bought before should keep the Polaris mark in the save it is in, so Polaris's trader may still buy that one (from how a save stores marks; not tried).

## Order

1. The move, and the makers. 2. Approach View. 3. Approach (its sums start from Cruise's). 4. Docking. Each can be installed and flown before the next.
