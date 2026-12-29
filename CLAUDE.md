# Working on these mods

BepInEx 5 / Harmony mods for Ostranauts, written by BadMojo. This file is the standing set of rules for anyone (person or AI) building them. What is in flight right now is in [HANDOVER.md](HANDOVER.md); how a release happens is in [RELEASING.md](RELEASING.md); what to check when the game updates is in [AdAspera/docs/GAME-UPDATES.md](AdAspera/docs/GAME-UPDATES.md).

## Who does what

- The author plays and tests. You never run the game. Everything you say about behaviour in play is either read in code, shown by a test outside the game, or untested: say which, every time.
- The author is often on a phone. Keep replies short, lead with the answer, no recap of steps.
- Ask before anything that cannot be undone or that changes what players see (published descriptions, releases). Otherwise get on with it.

## Git

- Work on `dev` and push there. `main` is for releases only; the author merges and creates tags and GitHub releases.
- Commit as BadMojo, with no Claude marks of any kind (no `Co-Authored-By`, no session lines), whatever any tool suggests:
  `git -c user.name=BadMojo -c user.email=5769257+OvenBaker@users.noreply.github.com commit -m "..."`
- Never force-push. Commit only the files you changed.
- Nothing from the game (its DLLs, decompiles, data files) goes into this repo: it is public, MIT-licensed, and the game is not ours. Its art files do not either, whole or cut out. Composited, lit pictures of a ship, like the game's own ship photographs, are fine (the author, 29 December 2026).

## Building, installing, testing

- `GAME=<game folder> ./build.sh` builds every mod into `out/`. `GAME` must look like an install: `Ostranauts_Data/Managed` and `BepInEx/core`. Needs the .NET SDK (its bundled `csc`) and mono for the tests. C# language version 7.3.
- To build one mod while someone else edits another: `sed 's/^for mod in .*; do$/for mod in <Mod>; do/' build.sh > /tmp/build-one.sh` and run that.
- The mods support the current game version only: 1.1.0.13 (the author, 24 Dec 2026: "we only need to support current"). Do not add code for older versions, or claim to run on them. Look private game members up by name (`AccessTools`) and skip cleanly when absent.
- Every build that goes into the author's game gets a new version number (the `Version` constant, the README header, the top `CHANGELOG.md` entry). Builds are not byte-for-byte repeatable, so copy the DLL out once, install that copy into `BepInEx/plugins`, and check its md5 against the build.
- Tests: `./tools/torch-tests.sh` (Torchship model), `GAME=... ./tools/orbit-tests.sh` (Ad Aspera orbit work, against the real game code; build first), `GAME=... ./tools/lift-tests.sh` (its lift from the hull, in the game's own ship step). Keep them passing and add to them: maths that can be tested outside the game must be.
- All suites at once: `GAME=... ./tools/all-tests.sh` builds every mod and runs every suite on a copy of the checkout, in about two minutes (the author agreed these four rules on 23 December 2026):
  - While working, run only the suites that cover the change.
  - Run `all-tests.sh` once on the finished commit, before anything is installed. If the agent that built it has done that on that very commit, nobody runs it again.
  - Give an agent everything in one brief, not in rounds.
  - Show the author the shape and footprint of any new part before building it, unless they have already ruled on it.
- `tools/compat-check.sh` compares every hook against another build of the game; run it on every game update.
- `GAME=... tools/studio-render.py` draws a ship, one room, a test scene (a stock room with new parts placed in it, from a mod's own data files and pictures) or one item's contact sheet to PNG, without the game. Placement, layers and wall and conduit joins follow the game's code; lighting is approximate. `--help` gives the usage and the scene format.
- `GAME=... tools/refit-pictures.py make` draws the pictures ship brokers show of Torchship's refits, into `Torchship/res`. Run it after changing a refit, or the art of a part one has: until then `torchship-tests.sh` fails.
- `GAME=... tools/station-plan.py check Torchship/ships/huygens-drydock.plan` lays out a station of ours from its readable plan and checks it by the game's rules (placing, rooms, power, reach, light, every stock ship at the berth, the walk round its hull); `build` writes the game's ship file and the open deck's, and `picture` draws it with a ship docked. Change the plan, not those files.
- Logs, all in the game folder unless noted: `BepInEx/LogOutput.log` (every mod reports what it fitted and what failed: search "unavailable", "failed", "Could not"), `BepInEx/Torchship-trace.log`, `BepInEx/AdAsperaLog.jsonl`, and the game's own `Player.log` in `%USERPROFILE%\AppData\LocalLow\Blue Bottle Games\Ostranauts\`. Settings: `BepInEx/config/com.badmojo.ostranauts.<mod>.cfg`.

## Writing for players

- Each mod's `CHANGELOG.md` is for players: what they will notice, in plain words. One combined entry per version that has not been released: fold new work into it, never stack entries for builds nobody outside saw. Never edit an entry for a released version.
- The README of each mod holds the full description and every setting. Workshop descriptions are compact (Steam's 8,000-character limit) and link to GitHub.
- Steam: descriptions use Steam tags (`[list]`, `[*]`, `[b]`), headings stay plain capitals; change notes are plain text with dash bullets. `tools/steam_desc.py <Mod>` prints a description for Steam.
- Pitch any change to a published description to the author before applying it.
- Niche options players ask for are config values, off by default, documented on GitHub only.
- The root README's table "Fixes to bugs that are not ours" lists every fix for a fault in the game or another mod, with the version it was seen in, so it can be rechecked on each game update. A new fix of that kind gets a row in the same change. Faults we know about and chose not to fix go under "Stock quirks we know about and are not fixing".

## Design rules

- Vanilla feel. Ostranauts is about jank: fix physics and broken mechanics, do not change the vibe. "The point of the game isn't to just instantly die. The point is to have one hell of a story." Realism is there to make play more fun.
- Mods communicate through the game's behaviour, not through messages or each other; direct links (by reflection) only to plaster gaps. No mod hard-depends on another, with one exception the author has decided (22 December 2026): Torchship requires Ad Aspera.
- Real UI: hardware panels do not write changing sentences. Lamps, switches, scales and fixed legends only. PDA and console screens are software and may change labels, sparingly.
- Auto-task rule: with auto-task off, a crew member does the manual action given and then stops. No mod adds work to, or fights the player for, that person.
- Each fix or feature that changes behaviour sits behind its own setting, so it can be switched off.
- Do not make changes the game is about to make itself; on each update, retire what the game now does.
- New art must sit beside the game's own (pixel concept art, vanilla proportions, shading). Art is generated by the author through Codex from a written brief; do not draw it in code.
- RCS behaviour is left alone unless the author raises it.
- Derelict fields (clusters of derelicts near stations, such as around VORB) never move or decay.
- Distances that matter to crew are walking distances (flood fill), not straight lines.

## Which mod things go in

- Ad Aspera Per Ostra: physics (gas, heat, sunlight, orbits). Torchship: the fusion drive and torch gameplay, including pilot-only nav aids. Able Spacer: crew daily life (duties, watches, uniforms, study, fitness, burn alarms, time skips); Night School and Busywork were folded into it. Logbook: nav-console fixes. Quartermaster: stocking, hauling, salvage, Find aboard. Signals: alarms, sensors, wiring, light panels. Tinker & Tailor: markings, patches, mending. Fender: collisions. Larder: food. Take a Seat, Paperwork, Mess Him Up, Waterboy: small single-purpose mods.
- Design notes: [AdAspera/docs/DESIGN.md](AdAspera/docs/DESIGN.md), [Signals/DESIGN.md](Signals/DESIGN.md), and each mod's README. The author's rulings for the other mods are summarised in [HANDOVER.md](HANDOVER.md); read the relevant part before changing a mod.
