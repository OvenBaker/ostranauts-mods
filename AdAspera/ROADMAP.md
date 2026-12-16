# Ad Aspera Per Ostra: ideas for later

A working list, not a promise. The test for each: does it follow from physics the mod already has, does it give the player a decision to make, and does it still feel like Ostranauts? Nothing below the "done" list is built.

"Checked" means the relevant game code or data has been read. "Unchecked" means the idea rests on an assumption that needs reading first.

## Done since this list was first written

- **Equipment heat from electricity** (0.9.7). Installed devices warm their room by what they draw. Reactor parts and the RTG are still stock; see idea 3.
- **Antenna power** (0.9.7 to 0.9.9). One primary, backups on standby, power by distance to traffic control, and an on/off panel. Not on the original list; it came out of measuring where the power went.
- **Idle heaters and coolers** no longer draw their full rate (0.9.7).
- **Landed ships** take sun on the upper hull by day (0.9.3 to 0.9.5).
- **Tooltips** for coolers, heaters and antennas (0.9.8), part of idea 11.

## First tier: closes a gap in what is already there

### 0. Equipment that cooks itself
Every powered device makes heat, wherever it is. Today that heat goes to the room's air, or to the room's structure when there is no air, and a device open to space gives nothing; the device itself has no temperature. It should: a device warms by what it draws, sheds to the air around it and by radiation, and takes damage past a limit, as batteries already do. In vacuum or thin air it would run hot and, with nowhere for the heat to go, cook. Unchecked: which devices the game lets take heat damage, and what limits are fair for each.

### 1. Separate cooling plates from radiator fins
Coolers are heat pumps with a radiator: one unit holds both the cold plate and the radiator, so it has to sit in an outer wall. Splitting them would let a plate cool a room deep in the ship while its fins sit wherever there is shade, and would let fins be sized, added and damaged separately. The 0.9.7 radiator-area setting is a stand-in for this. It needs new parts, so it is the first idea that is not code only.

### 2. Hull in an atmosphere
A ship in an atmosphere should trade heat with the air outside instead of radiating to deep space, and its radiators should shed into that air. Checked: the game gives the outside a temperature and pressure from per-body altitude tables. It matters at the Venus cloud cities (about 140 kPa of CO2 at 335 K), which are a fleshed-out part of the game; barely on the Mars surface (0.6 kPa); and nowhere a cold-gas ship can reach. Open: how much the cloud deck dims the sun.

### 3. Fusion reactor and RTG heat
Reactor parts and the RTG are still stock fixed-temperature surfaces, unrelated to the power involved. Tie reactor-room heat to what the reactor is doing, and let the cryo system reject it. An RTG makes heat as a side effect of power whether or not the power is drawn, so it would be a fixed leak into its room. Needs its own pass; the reactor has its own abstract core temperature already.

### 4. Temperatures that survive a save
Room structure and battery temperatures reset on load. A small data file defining persistent values would fix that. It would be the mod's first non-code content, which slightly weakens "safe to remove".

### 5. Antenna panel reachable from inside
The on/off panel uses the antenna's repair point, which is outside the hull. Give the panel its own access point a tile or two inboard, and consider a signal input so a switch or alarm can drive it.

## Second tier: new decisions for the player

### 6. Pump work
Pumping against a pressure difference should cost more power the bigger the difference, and a pump should have a limit to the ratio it can reach. Filling a nearly full tank becomes slow and expensive; airlock pump-down tails off. Checked: pumps move a fixed volume per tick at a fixed 274 W.

### 7. Fire coupled to heat and pressure
A fire should heat its room's air and structure, raise pressure, and burst nearby tanks. Venting a room should both starve the fire and dump the heat. Checked: fire exists as an item and the burst margin already makes hot rooms dangerous to tanks. Unchecked: how the stock fire heats anything.

### 8. Windows
A window wall should lose more heat than insulated hull and let sunlight straight in. A sunlit window warms the room; a shaded one chills it. Checked: three window wall types exist.

### 9. Crew body heat
Each person adds about 100 W to the room they are in. Small alone, noticeable in a crowded sealed room with the heater off. Follows from equipment heat.

### 10. Battery behaviour
Charging loses more than discharging (real lithium-oxygen cells are like this); a battery past about 180 C catches fire and, carrying its own oxygen, keeps burning in vacuum; a very cold battery delivers less. Discussed and deferred.

### 11. Decompression rate
Room-to-vacuum flow still uses the stock rule. A proper flow limit would make a small hole a slow leak and a blown door a fast one, in step with room-to-room flow.

### 11b. RCS propellant heating
The game multiplies RCS thrust by 100 and calls it cold gas. Heating the propellant electrically to about 2,000 K would be an honest power sink that scales with manoeuvring and not with time (about 0.5 kWh per kg; a pod's full tank is about 370 kWh), with the heat leaving through the nozzle. It explains only a small part of the factor and contradicts the game's description. Discussed and left for now.

### 11c. Sorbent cartridges that fill and are baked clean
The CO2 scrubber is described (0.13.17) as a regenerable unit: a sorbent cartridge soaks up CO2 and the scrubber heats it to drive the CO2 out to the outlet. Today that is text only. The scrubber still strips its own room's air directly, and a cartridge never fills. The plan, as set by Gareth on 2026-12-14 and deliberately not built yet:

- A cartridge absorbs CO2 from the room it sits in, with no power, and holds about one person's output for a day. It shows how full it is.
- The scrubber takes several cartridges. It starts a cycle when one of them reaches 80% full, runs for 5 minutes, and clears every cartridge in it to empty, sending the CO2 to the outlet.
- The scrubber's inventory is locked while a cycle is running.
- Loose cartridges can be left in rooms the scrubber's air does not reach (closed cabins, far compartments), and a crew duty in Able Spacer carries full ones to the scrubber and fresh ones back.

Checked: the scrubber only draws from the room at its intake; other rooms rely on air moving through doors and vents (a two-to-one spread in CO2 between rooms in the J-SLA save). The game has a cartridge wear rule (an eighth of a point per use, out of five) that nothing calls for the ship scrubber, and the scrubber's gas rule sets no requirement for a cartridge. Unchecked: whether the scrubber's slot can be made to hold more than one cartridge, and how to lock an inventory. Decided since: once cartridges do the absorbing, the scrubber stops stripping room air on its own and only bakes cartridges clean.

Holders: whether a cartridge sits passively or in a holder with a small fan is not worth a game distinction (Gareth, 2026-12-14). The choice offered to the player is between two kinds of cartridge instead: a single-use lithium hydroxide one, which soaks up CO2 until spent and is thrown away, needing no scrubber and no power; and the reusable sorbent one, which needs the scrubber to bake it clean. Unchecked: prices, capacities and where each is sold.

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

## Third tier: making it visible in the game's own style

### 12. A thermal panel instead of the F8 window
The tuning window is a debug tool. A wall-mounted readout in the style of the battery panel (room air, structure, sun load) would let players see what is going on without it.

### 13. Signals for heat and pressure
Battery over-temperature and tank over-pressure alarms, built as Signals plates. The two mods would then cover each other: one adds the hazard, the other warns of it.

### 14. Suit readout
Sun or shade, and how hard the cooling is working, on the helmet display.

## Considered and left out

- **Cold embrittlement.** Out of scope: not a vanilla feel.
- **Real-gas behaviour.** At canister pressures nitrogen departs from the ideal gas law by about 30%. Correct, invisible to the player, and it would change every tank's contents.
- **Humidity and condensation.** The game does not model water.
- **Thermal expansion and stress.**
- **Partial eclipse and reflected planet light.** Small effects for the cost.
- **Solar panels.** The stock game has none. If a panel mod is installed, sun distance, facing and shadow could drive its output, but that is integration with someone else's mod.

## Housekeeping

- A timing readout, to measure what the mod costs per frame instead of estimating it.
- Play testing of everything marked untested in the README.
- Log RCS propellant use, to size idea 11b if it is ever wanted.
- A proper roof rule for crew on a landed ship; the walled-in test is a guess.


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
