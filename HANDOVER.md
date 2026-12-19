# Handover: state of `dev` on 19 December 2026

Where the work stands, what is waiting on the author, and the rulings behind it. Working rules are in [CLAUDE.md](CLAUDE.md). Update or trim this file as things move; delete sections once they are done.

## Game version

The Steam main branch is 1.1.0.7 (patch notes: gas mass counts towards ship mass on new saves, Short D2O tank, portable battery, torch autopilot and orbit fixes, docked groups orbit through an anchor). Every mod builds against it and against 1.1.0.4; every hook was compared (`tools/compat-check.sh`). Only Torchship needed changes (Short D2O tank, thrust while docked or towing). The author is switching gas mass on in his save with the F3 command `donotaddgasmass false`.

**The author's game is on 1.1.0.13** (hotfix of 19 Dec 2026). Checked the same day: every mod compiles against 1.1.0.13 and against 1.1.0.4; the game's code differs from 1.1.0.7 in 15 files, and only four routines the mods hook changed: `NavData.TimeAdvance` (Ad Aspera's postfix reads only the result; the autopilot's core-temperature abort now runs at any waypoint pair with both torch settings above zero, where before the two had to be equal), `FlyToPath.PlanTrip4` and `PlanTrip4Sub` (the game's own torch plot now throttles for constant acceleration with `Ship.GetTorchCycleForConstantAccel`; Torchship's prefix replaces that plot for a fitted ship, signatures and the two fields it reads unchanged), `NumberModule.OnUpdateUI` and `FusionIC.ShutDown` (null checks). The game's own log from a 1.1.0.13 session with all mods loaded shows no failed patch; the one warning, `Ship.GetMaxTorchThrust` not found, is Torchship's intended fallback. Untested in play on 1.1.0.13: a Torchship course across a rate step-down (the core is held at its working point while the cooling holds the rate, so the wider abort check should not trip; read in code). Game data was not compared (no 1.1.0.7 data snapshot). The reference decompile and diff are in the author's `~/modrefs/ostranauts-modrefs` (see its README.txt). Open balance question for the author: 17 stock designs now carry Short D2O tanks one-to-one with He3 tanks, which under Torchship's 10/3 kg D2O per kg He3 run dry of D2O with about 74% of their He3 left.

**Reference pack** (not in the repo, it is the game's own code): `ModRefs/ostranauts-modrefs-2026-12-18.zip` in the author's game folder. It holds the 1.1.0.4 and 11 Dec beta `Assembly-CSharp.dll`, decompiles of 1.1.0.4, 1.1.0.7 and the beta made with the same tool (so they diff cleanly), the 1.1.0.4 `StreamingAssets/data`, and the 1.1.0.4 → 1.1.0.7 hook comparison. The author also keeps his own decompile of the current game at `Decompile_Main` in the game folder.

## What is installed in the author's game

| Mod | Installed | Published on the Workshop | Notes |
|---|---|---|---|
| Ad Aspera Per Ostra | 0.12.10 | 0.12.0 (3851671729) | Orbit work 0.12.5-0.12.9 and Traffic fixes 0.12.10 unplayed |
| Signals | 0.8.4 | 0.7.6 (3851670668) | Light panel and lamps unplayed |
| Quartermaster | 0.4.10 | 0.4.7 (3852954080) | Find's "fitted equipment too" and the movable primary airlock (0.4.10) unplayed |
| Tinker & Tailor | 0.11.16 | 0.11.15 (3854356404) | Markings fixes unplayed |
| Torchship | 0.1.12 | never | Pilot entry points and avoidance: see below |
| Able Spacer | 0.11.10 | never | Much of 0.11.4-0.11.10 unplayed |
| Fender 0.4.0, Larder 0.3.5, Logbook 0.2.2, Mess Him Up 0.1.0, Paperwork 0.1.1, Take a Seat 0.1.7, Waterboy 0.3.0 | as listed | never | |

A stray `TinkerTailor.dll.new` sits in `BepInEx/plugins`; BepInEx ignores it.

## Release plan

- Republish Signals, Quartermaster and Tinker & Tailor for 1.1.0.7, carrying the latest builds (the author has not confirmed holding anything back). `strGameVersion` in each `workshop/mod_info.json` already says 1.1.0.7.
- Signals waits for the author to test in game: Signal Box input lamps (bright/dark, especially VACUUM OUT), the light control panel (EMGY lamp, INPUT, PWR, six colour switches, no knob), colour and power switching, EMGY wiring and unwiring, existing wires shown as green lines in the picker.
- Ad Aspera waits until the orbit work is tested and settled in play.
- For each: one combined changelog since the published version, plain-text change note, Workshop description changes pitched first. The root README's mod table still shows old versions; update it at release.
- After publishing, merge `dev` to `main` (the author does this).

## Recent work to watch in play

**Torchship 0.1.11/0.1.12, pilot aids.** With a Spaceship Operations pilot at the nav console: an "ENTRY" diamond 50 km above the air over each station inside an atmosphere (13 Venus aerostats, 4 Mars ground stations), and torch plots that go round bodies in one continuous course. 0.1.10 killed the author's crew: the destination exemption shrank Venus's keep-out to 98% of the marker's distance, below the top of the air, and the course skimmed the limb at about 8 km/s (proven by rebuilding the plot; regression test `VenusFlightTests`). 0.1.11 checks every plot as flown, keeps the shrink to a 60° cone near the ends and never below the air for a point above it, limits thrust plus drag in air to 2 g (or the limiter with safeties off), and refuses anything it cannot clear. 0.1.12 stops entry diamonds being left frozen on the map panel. Likely false alarms: refusals leaving VORB or Mars ground stations. Not built: an in-flight guard (aborting into a coast would not have saved that flight; needs a safe-coast check first).

**Ad Aspera 0.12.5-0.12.9, orbits** (each behind its own `Orbits/...` setting): exact velocities for anything on rails, one gravity constant for orbit fits, clean release from rails (including docked groups in 1.1.0.7), a thrust-based hold-station autopilot, free ships carried along with the body they fly round, and a second-order gravity step so 16x no longer drifts. Simulated, not played. If a hook does not fire, the effect simply is not there: check `LogOutput.log`.

**Quartermaster 0.4.10, movable primary airlock** (installed 19 Dec 2026; untested in play). The Primary Exterior Airlock gets Uninstall and Install, made at load from the secondary's own jobs (same tools: structure cutter out, welder in; same times; the secondary's place rules) and a loose form, `ItmDockSys02Loose` (not `...ClosedLoose`: the game draws an airlock in ship outlines for any name containing `ItmDockSys02Closed`). The last exterior airlock on a ship cannot be uninstalled, dismantled or scrapped, the stock secondary's included; this changes stock behaviour only on a ship whose airlocks are all secondaries. An airlock with a ship docked at it is refused, as the secondary always was (`IsDockSysInUse`). A primary from an existing save gets its uninstall progress limit when it loads (without one the game would finish the uninstall at once). Setting `PrimaryRemovable` under Airlocks. Checked outside the game by `tools/quartermaster-tests.sh` (the game's own data, loader and job wiring). In play, check: Uninstall on the primary with a secondary fitted (refused with only the primary, or when docked there); the loose airlock drags; Install from the build menu at a new bow; docking at the moved primary, by you and by NPCs; the comms Active Port after the move. `LogOutput.log` says "The Primary Exterior Airlock can be uninstalled and installed, and fits where the secondary does."

**Ad Aspera 0.12.10, traffic** (installed 19 Dec 2026; untested in play). Three stock faults round AI ships, each behind its own `Traffic/...` setting: ships on lift rotors alone (Sundancer, about a third of the Venus cloud-station scavengers) launch beside their station when their spot is too high and refuse jobs where their rotors cannot hold them; they fly by hand on their rotors with the game's own law; AI ships that docked and left play stay beside their station instead of falling through the planet. Simulated outside the game (`tools/orbit-tests.sh traffic`). In play, look in `LogOutput.log` for "Traffic:" lines (a rotor ship launched beside its station; a parked ship put back from far away) and for fewer Sundancer "Could not find a valid target" lines.

## Waiting on the author

Offered and not answered; do not build without a yes:

- Whipple shields: make the stock "Whipple Framework" thin wall act as a real bumper (a strike through it and a gap loses most of its energy). Questions put: how much it removes, whether the gap matters, whether the frame survives.
- Torchship in-flight course guard (above).
- A plottable waypoint that is not a station.
- Logbook: guard for the stock `GUIFFWD.SetSlider` exception when a crew member dies during a skip.
- Able Spacer: chained or repeat skips; skips respecting g; skip maintenance honouring the roster's Restore tick; rested crew studying late in a sleep shift; crew putting tools back; parking unreachable EVA jobs; two-person vacuum jobs; a watch-bill helper.
- A piloting effect for Torchship beyond the nav aids.
- Signals light panel art v2: brief in `Signals/ART-BRIEF.md` (the author generates art with Codex). The first-round sprites, which he rejected (six big keys, unclear WIRE and X), are kept in `Signals/art` for reference.
- An item duplication glitch, narrowed by Logbook's trace, awaiting a repeat.

## Rulings by mod

These are the author's decisions; follow them unless he changes them.

**Torchship.** Standalone since 16 Dec 2026 (split from Ad Aspera); can add reactor equipment, with trade-offs. Fixed firing rates, no bursts; the autopilot steps down a rate at the crew g limit; a per-save switch to opt in, and opting in aborts any active fusion autopilot. Course limiter: a continuous lever, no detents, scale marks 1, 1.5, 2, 3, 4, 5, 6, 8 g. His g ladder: 2 g bottom, 3 g normal, 4-5 g depending on crew, 6-7 g only for a fit, seated crew on stims in racing suits. The planned max-g shown is the highest anywhere on the course. Kiosk fuel buy-back at 80%; plots needing more reactant than aboard are allowed (the player judges). No "vibe"-changing planning aids beyond the pilot-only ones. Pilot aids: entry marker 50 km above the air; avoidance is one continuous plot, never a stop beside the body; Sun keep-out 0.2 AU ("dangerous, will probably kill most players, happy with it"); keep-out otherwise surface or air top plus 10%; pilot-only, to give the skill a reason.

**Ad Aspera.** Realism to make play more fun, vanilla feel, hard-science lean. Orbits: fix the underlying defects; derelict fields must not decay; the small step in pull where the strongest body changes hands is a known quirk, not fixed (not worth the CPU). Gas, heat, sunlight, equipment heat, battery runaway with an unreliable cutout that is never announced.

**Able Spacer.** Crew daily life. Uniform sheet on the PDA duties screen (OFF DUTY, ON DUTY, WATCH, EVA WORK, BURN, EMERGENCY; precedence emergency, burn, watch, EVA work, on duty, off duty). Routine sheet: WATCH (yes/no), FITNESS (keep/fit/strong), STUDY (auto/none/subject); no ranked lists, no REST, crew priorities stay in the roster. Burn alarm 5 minutes before any scheduled burn, crew go to chairs; no alarm during skips; the skip window shows when burns start. Piloting learned on watch: 480 h alone, 120 h with a pilot on duty at the same time. Study: terminals are single-user; a textbook is an alternative program, both together is better; reading on watch; study refused when the mind reserve is spent (its own mental-fatigue pool, separate from Meaning); stock study speed is not a baseline (stock studied in its sleep). Helmets: on only for air emergencies and bad air, off again in good air. Suit safety: pressure suits are unpowered and trap the air you sealed in, fine briefly; checks are in minutes of air, not bottle percentages. Work in vacuum means an EVA suit ("work mode"); brief crossings of an evacuated airlock need no suit. Jobs are judged by the air, not by whose ship. Time skips: equipment wears and crew repair as in play, toilets used, a watchstander who notices trouble drops the skip to normal time; chores like topping up bottles happen in play, not skips. Captain pays crew medical treatment at kiosks. Activity back-off is by category (study, exercise, watch), not by single activity.

**Signals.** Tunable alarms and thermostat on bolt-on plates; Signal Box takes alarms, nav and airlock signals and does the AND. Light control panel: EMGY input turns a colour light red from a Signal Box, colour and power from a strip of small switches on the panel edge (no knob), INPUT button uses the stock picker (click empty space to unwire), the picker shows existing wires.

**Quartermaster.** Containers remember what they hold and crew keep them stocked; salvage-to-order ranks by condition and walking distance; Mark for Salvage on derelicts only. Find aboard (Ctrl+F): clicking an item in several places cycles through them; "docked ships too" and "fitted equipment too" are filters, both off by default. The primary airlock comes out and goes in like the secondary (19 Dec 2026); a ship must never be left without an installed exterior airlock ("the game kind of assumes you have an airlock"), so the last one cannot be removed.

**Tinker & Tailor.** Markings printed by crew as ordinary jobs with a placeholder, layered per tile, Erase removes all; typed lettering in three sizes; luminous paint lasts 30 minutes in the dark; patches are for the ship you are aboard and do not update when the logo changes; sewn patches show on the paper doll as stitched thread.

**Fender.** Collisions on hull outlines; damage at the contact by closing speed; careless docking should hurt; shear can cut a ship in two.

**Larder.** Three tiers: packaged meals (durable, gross), provisions (better, need the fridge, spoil), street food (best). Stock up at the refuel kiosk; boxes delivered to the loading area; the fridge draws power. Dishes named plainly; nothing may reference lore the player does not know at game start.
