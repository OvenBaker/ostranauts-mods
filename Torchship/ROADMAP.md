# Torchship: working notes

Design rulings, build state and open questions for the fusion drive. It was built inside Ad Aspera Per Ostra (0.12 to 0.18.18) and became its own mod on 2026-12-16, as Torchship 0.1.0. Section numbers are the ones these notes had in Ad Aspera's roadmap. Where a note says "Ad Aspera 0.18.x" it means the build of this drive of that number.

Design notes: `docs/FUSION-PLANT-R19.md` (the model in force), `docs/FUSION-DRIVE-DESIGN-R18.md`, `docs/TORCH-MODEL.md`, `docs/FUSION-STOCK-VS-R19.md` (compared with the stock game and its beta).

## The split (2026-12-16)

- Torchship holds the drive, fuel weight, the rate lever and isolation switches, the engineering screen, liner wear, the no-wake setting, the trace, and the fuel economy: He3 and heavy water prices, wreck helium, kiosk buy-back and the heavy water "match" figure on the refuel screen. Ad Aspera 0.19.1 has none of it.
- The bulk water price override was dropped on 2026-12-16 (Gareth: water belongs to another person's mod). Water is priced by the game, or by whatever water mod is installed.
- Neither mod needs the other. (Changed 2026-12-22, by the author: "AdAspera is a dependency". Torchship now requires Ad Aspera, any version; Ad Aspera does not need Torchship.) None of the drive work was ever published inside Ad Aspera, so nothing is carried over from it: no settings import, no old save keys, no check for an older Ad Aspera.
- Settings: `BepInEx/config/com.badmojo.ostranauts.torchship.cfg`, sections Torch and Economy. `Torch/Enabled` is the master switch.
- Per-save choice: `Torchship=true` or `=false` in the save's applied-patch list. Console: `torchship`, `torchship true`, `torchship false`.
- Kept as they were, so Gareth's own saves carry on: the names stored on the reactor (`AdAsperaEngineering` and the `aa...` keys under it).
- The trace is now `BepInEx/Torchship-trace.log`.
- Not tested in play as a separate mod.

### 11d. Reactor engineering screen (in progress)
A second screen on the reactor panel, reached by the tab on its right. First proof in 0.14.0: the screen opens from a copy of the reactor panel and shows the fuel aboard and the true burn rates. Agreed with Gareth on 2026-12-14:

- Centrepiece: a multi-function display of the reactor as fitted, drawn by code as line work in the style of a vacuum-tube display. It shows the cycle running: a pellet from each working feeder, a beam from each working laser, a flash in the chamber, a pulse out of the nozzle. The game fires two pellets a second from each feeder (its pellet figure is twice the lesser of feeders and lasers), which is slow enough to show as it happens at rated output; it is strobed, with a legend saying so, only if the feed climbs past what the eye can follow. Dead parts draw hollow, too few lasers gives weak flashes, short cooling shows in the chamber. It takes the place of rows of lamps for what is fitted.
- The panel plate, bezel and anything that is not the tube display is artwork, made through Codex.
- Readouts in the game's own widgets: output, thrust, heat load against cryo capacity, exhaust speed, liner, fuel burn, and one lamp for whatever is holding the drive back.
- Limits the pilot sets: maximum output and the second pulse. The heat limit was removed on 2026-12-15 (the screen tunes the reactor, not the autopilot). No second safety switch.
- 0.16.0 rebuilt the screen to Gareth's visual design revision 4 (staged controls with witness marks, MODE selector, amber tube, bilingual legends as on the Sulaiman panels, a simple degauss). Plate artwork still to come through Codex.
- Not on it: acceleration and reactant remaining (nav console), anything about the course, pellet deviation tolerance (parked).
- Needs model work first: liner wear, laser assist, and how the game counts capacitors and regulators. No dial goes on that does nothing.
- With it: the stock panel's fuel-rate displays corrected, and the fusion manual text for the wider laser and feeder options.


### 11e. Torch redesign: fixed firing rates (agreed in outline 2026-12-15, not built)

Gareth's rulings, from his design conversation exported as AdAspera-Conversation.md and the discussion after it:

- The continuous thrust lever was the fault: it made every reactor the same machine below its ceiling. The plant runs at fixed rates only: STANDBY, QUARTER, HALF, FULL. The fractions are pellet frequency. Higher rates burn cleaner.
- No gentle torch. "You push start, you get pushed into your chair." Fine corrections come from burn time and from cold gas.
- STANDBY is one standard cold shot every nine minutes: 4.8 kg He3 and 16 kg heavy water a day, whatever is fitted.
- Feeders and lasers can be isolated from engineering in STANDBY, at once. Locked while burning; the pilot may change rate during a burn. No shutdown or restart to re-tune.
- One lever replaces FLOW and CYCLE on the reactor and nav panels.
- No bursts: torch burns are long distance, so a setting either holds for the whole burn or is not available.
- It stays in Ad Aspera behind one switch, which turns on fuel weight and the new torch together. It has no tie to the stock game's balance, and that is accepted.
  - New saves have it on.
  - An existing save is offered it when loaded (kept, though the beta's own opt-in never asks). Yes or no is remembered with that save. Gareth will help write the offer's text, and it comes with a preview of the reactor engineering panel.
  - A setting in the mod's config turns the whole thing off; then no save is offered it.
  - A save that said no opts in later by a command in the game's console.
  - Done the way the game's beta (1.1.0.7) does its own gas-mass opt-in: the choice is kept in the save's list of applied patches (CrewSim.aPatchesApplied, e.g. "DoNotAddGasMass=true"), and a console command with true or false flips it and takes effect at once. Ours follows the same shape and lives in the same list.
  - The beta now adds gas and fluid mass to a ship itself (Ship mass, unless DoNotAddGasMass). Our own fuel weight must not be added on top of it: to be worked out before the mod is run on the beta.

- The stock reactor panel is kept and re-laid, not replaced: its own script (about 1,100 lines, the whole ignition procedure) stays running, FLOW and CYCLE are hidden and left inert, and the rate lever and the isolation switches go in their place. The nav console's two sliders give way to the same lever. Widgets the stock scripts read must go on existing, hidden or not.
- Checked against the beta of 2026-12-11 (2026-12-15): the reactor panel's class has the same fields, methods and widget paths in both; so have the panel parts we copy (lamps, displays, knobs, meters, lit buttons) and the panel loader. What the beta changes is the drive underneath: thrust is worked out as a force on the ship's real mass (Ship.GetTorchThrustForce, GetMaxTorchAccel in place of GetMaxTorchThrust), the planner works out FLOW from CYCLE itself (FusionIC.GetFLOWforCYCLE), and the nav FLOW slider's top is fixed at 1. Those are the parts we replace, so our drive must be hooked to the beta's names when it is wired. The beta's panel layouts themselves (asset files) could not be compared, only the code that names their parts.

- When acceleration reaches the crew's limit during a plotted burn, as it will while the tanks empty, the autopilot steps down a rate. It does not refuse the plot or cut the burn short.
- Later, from the same thought (Gareth, 2026-12-15): a better long-skip screen, where a plotted trip shows its burn and coast phases and the crew must be strapped into g couches for the burns. With it, a ship-wide warning before a high-g burn begins, long enough for people to get strapped in. Not designed, not started.

- **The model is R19, approved as the baseline on 2026-12-15** (docs/FUSION-PLANT-R19.md): capacities in place of part counts; no second pulse, heads per feeder as ignition power with diminishing returns; core cycle speed and field coils as ratings. It is in the code as TorchPlant with its own tests, not yet wired to anything.
- Checked in the game's code: fitted parts are recognised by a tag on the part, so another mod's parts are picked up; the game's own off switch is cleared by the reactor each tick, so isolation is our own saved choice per part.

- The torch safety (Gareth, 2026-12-15): on, it prevents going over 2 g and keeps all plots within thermal limits. Off is off: only the crew's limit applies and a rate that overheats may be flown. In the model as TorchPlant.Allowed.

- **Per-save switch, first part (0.18.18, not tested in play).** The choice is kept in the save's applied-patch list as `AdAsperaTorch=true` or `=false`. A new game is written as true. The console command `adaspera torch` reports it, and `adaspera torch true` / `false` sets it at once: any plotted torch course is ended and every ship is read afresh. With the choice false, or NewDrive off in the config, the drive, fuel weight, the rate lever, the isolation switches and the engineering screen all stand down and the game's own drive runs. Still to do: the offer when an existing save is loaded (Gareth to help with its text; it carries a preview of the engineering panel). Until that exists a save that has never been asked flies the new torch, as before; once it exists such a save keeps the game's drive until it answers.

Open: the other agent's layout limits, unverified against the game's sockets and part shapes; fuel mass on the beta. Order of work: drive, then autopilot, then the reactor and nav controls, then the simulator screen, then the offer on load. Build against the beta.

### 11f. R19 build state (0.18.0, installed, not yet played)

In the build: the drive flies `TorchPlant` behind `[Torch] FixedRates` (hand flight, fuel per pellet, standby shots,
core heat from the cooling load, no liner wear of ours); the course planner flies the same plant with step-down
(`TorchModel.PlantStep`); the game's CYCLE control is the rate lever on both consoles (the drive rests it at 0, 1/3,
2/3, 1), FLOW is blanked and held shut; six isolation switches on the reactor panel (STANDBY only); the engineering
screen is the trial (SIM RATE lever, FEEDERS / LASERS / CRYO PUMPS dials) or the running plant (LIVE).

Not in it: the offer on load and the console command (the config flag is the only switch); the ORDER / PERF /
THERMAL views and REF / ACTUAL; a NO FIT lamp (the fit list is unverified); part ratings from modded data are read
but untested. The panel layouts come from the prefab geometry in `resources.assets` (UnityPy dump), not from a
screenshot. `Torch/Trace` is still on by default.

### 11g. Crew under g: belongs to Able Spacer (ruled 2026-12-15, not built)

Ruling: "The able spacer enhancement is G aware behavior. Alarms from scheduled burn starts. Crew using chairs."
Not a study penalty. What the stock game already does (read from its data and code, 1.1.0.4):

- Load = mass x ship g against the ordinary encumbrance tiers (100 / 130 / 190). Overloaded cannot walk. Sitting does
  not lift this (the game only silences the notice once).
- StatGrav thresholds 4 g (G-LOC: about 30 s warning, then knocked out, repeating; fatigue up) and 9 g (blunt wounds).
  Threshold shifts: Prone +75% (knock-downs and tackles only; no bed gives it), anti-grav stim +50% / +25%,
  SittingSecure +25%, Sitting +12.5%, Fit / Strong / Tough +12.5% each, Feeble / Fragile / Unfit -12.5% each,
  compression pants +3%. How they combine is not confirmed (assumed additive).
- A jump in g can knock down anyone not Sitting, SittingSecure, Prone or Unconscious.
- Study needs only consciousness.

A torch course is a list of timed accelerations, so every burn start on a plotted course is known in advance.
Hand flight has no schedule: the lever is the only warning there is.

Rulings on 11g, same day: the warning is five minutes before any burn, whatever the g ("5 minutes, any burn. I
don't think G amount should matter."). No hold is added to the start of a course ("For now no delay on start. At
least until we can add a button for the burn alarm."): a course that opens with a burn sounds the alarm at engage,
with no lead; later burns on the course get the full five minutes. A burn-alarm button is the intended later answer.
Defaults offered and not contradicted: crew without a chair lie on the floor; the player's character gets the alarm only.

Found in play, same day (0.18.1 to 0.18.9): the stock reactor shuts down if its own pellet draw (from FLOW, over the
whole stretch) exceeds the tanks, which a six-hour skip step with FLOW open always does: the draw is now cut to next
to nothing before it runs. A skip is one uninterruptible jump of the whole star system; a course dropped inside it
coasts on to the end. Sudden changes of more than 1 g knock down anyone not seated: left as it is, on the ruling
"This is what the alarm is for which we don't have yet." A cut in thrust from outside the reactor while the lever
still calls for a rate is held for up to two seconds of game time, so re-engaging a course mid-burn no longer jolts.

Ruling, 2026-12-15 evening, replacing "no gentle torch" for the change itself: "Accel and decel need to ease between
values. This falling over constantly thing is no good. A short ease is fine." By hand the thrust moves at most 0.8 g
per turn of the reactor (a second or two from STANDBY to FULL), so the game's knock-down rule (more than 1 g between
moments) never fires. On a course the reactor's turn writes the plan's own acceleration and nothing else: before
0.18.12 it wrote the lever's thrust over a coasting plan every turn, which was the "pulsing at 4.5 g".
