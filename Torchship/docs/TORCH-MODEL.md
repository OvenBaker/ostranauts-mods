# Ad Aspera Per Ostra: the fusion torch

Planning, physics and the assumed model, as they stood on 14 December 2026 (Ad Aspera 0.14.0 on the working branch; the last release is 0.11.5, which has none of this).

This file says what the drive model is, where each number comes from, what the game does with it today, and what the reactor engineering screen is meant to show. Each claim is marked by how far it has been checked:

- **Fixture**: proved by the pure-model tests (`tools/torch-tests.sh`, 119 passing).
- **Code**: read in the game's code or data, or in the mod's.
- **Play**: seen working in Gareth's game.
- **Assumed**: a choice or a figure nobody has checked.

The source for the model is Gareth's torch plan (`AdAspera-Torch-Plan.md`). Where this file and the plan disagree, the plan wins unless a ruling below says otherwise.


## 1. What this is for

The stock torch bills fuel by seconds of burn and gives the same acceleration whatever the ship weighs. The new drive puts it on a physical footing: thrust comes from the reactor as fitted, acceleration from thrust and the ship's mass with its fuel aboard, and fuel use from the thrust actually delivered.

The aim is not a simulator. It is a drive whose trade-offs the player can see and act on: how many lasers and feeders, how many pumps, how hard to push, how heavy to fly.

Rulings that shape everything else (Gareth):

- The readout shows what the reactor is doing in the game's own instrument style. It does not do the pilot's thinking. No planning grid, no porkchop plot.
- One safety switch. With it off, overdrive is simply the top of the range, with consequences as you go into it.
- Cooling is a soft limit when flying by hand: the game has a heat gauge and the mechanics for it. A plotted course never asks for more than the pumps carry.
- A plot is not capped by the tanks. A course that needs more fuel than is aboard still plots, and its fuel figure shows the shortfall.
- Nothing the mod adds may be worth more than the stock game's best find (a full heavy water tank).
- Benchmarks are against one fixed reference: the stock drive at 4 g with a live crew.


## 2. The model

All of this is the plan's but the stream speed, which has been the fixed-rate plant's at FULL since 24 December 2026 ([SULAIMAN-REBALANCE.md](SULAIMAN-REBALANCE.md)). It describes the continuous drive (`FixedRates` off); the plant's figures are in [EQUIPMENT-BRIEF.md](EQUIPMENT-BRIEF.md). Symbols:

| Symbol | Meaning |
|---|---|
| L, F, P | Working laser arrays, pellet feeders, cryo pumps |
| E | Relative directed energy: how hard each pellet is driven |
| x | Output, as a fraction of rated. 1.0 rated, 1.4 the mechanical maximum |
| y | Feed factor: pellets spent for output x |
| Q | Auxiliary heat to shed, in pump units |

| Quantity | Rule |
|---|---|
| Directed energy | E = 2L / (L + F) |
| Feed factor | y = x + 1.25 × max(0, x − 1)² |
| Thrust | T = T₁ × F × √E × x, where T₁ is rated thrust per feeder |
| Fusion stream speed | 14,400 km/s × √E |
| Fusion reactants | (T₁ / 14,400,000) × F × y kg/s |
| Helium-3 | 60% of the fusion reactants |
| Per kg of helium-3 | 10/3 kg heavy water drawn; 8/3 kg oxygen vented outside the chamber; 13/3 kg leaves the ship |
| Heat | Q = F × (0.25 y + 0.75 E x² / y) |
| Cooling | Q must not exceed the lesser of 1.2 × P and 1.5 × F × y |
| Liner wear | Per kg of helium-3, baseline × (1 + 12.5 × max(0, E (x/y)² − 1)²). One liner lasts 12 × 5,216 kg of helium-3 at baseline |

Inside rated output y = x, so fuel is spent in proportion to thrust and the rocket equation holds exactly. In overdrive each extra unit of thrust costs more pellets than the last.

**Fixture**: all of the above, against the plan's worked figures (model parity, the Venus worksheet, the weak-reactor regression).

### Numbers that differ from the plan

| Number | Plan | In the game | Why |
|---|---|---|---|
| Rated thrust per feeder, T₁ | 652,365 N | 1.40 MN (setting `ThrustPerFeederMN`) | At the plan's figure a two-feeder ship with full tanks could not reach its own 2 g safety limit. Gareth: "It feels very meh." |
| Stream speed at E = 1 | 12,000 km/s | 14,400 km/s | One exhaust speed for both drives. The model takes it, and the fuel split, from the plant's own figures (`PlantConfig`). |
| Gravity | 9.81 m/s² per g | the same | |

The model's default stays at the plan's figure so the plan's fixtures keep their meaning. The game passes its own.

Everything downstream scales with T₁: thrust, fuel flow, stream power. Exhaust speed does not.


## 3. What follows from the model

These are not new rules. Each is a term the model already computes, or follows from its stream speed and pellet feed. They exist so the engineering screen can show them.

### Heat, by where it comes from

The heat rule is a sum of two terms, and they are two different things:

| Term | Formula | What it is |
|---|---|---|
| Coil heat | F × 0.25 y | Follows the pellet feed |
| X-ray load | F × 0.75 E x² / y | Follows the burn |
| Cooling | lesser of 1.2 P and 1.5 F y | What the pumps and the vented oxygen carry |

**Fixture**: the two always add up to the model's heat, so the heat gauge and the two bars cannot disagree.

### Energy

| Quantity | Formula |
|---|---|
| Stream power | ½ × T₁ × 14,400,000 × F × E × x² / y watts |
| Pellets fired | 2 per second per feeder × y |
| Energy per pellet | stream power ÷ pellets fired |

Inside rated output, stream power is half the thrust times the stream speed.

**Fixture**: the X-ray load is the same fixed share of stream power at every throttle and for every laser and feeder combination tested. So the plan already says the X-ray load is a constant fraction of the yield; no share needed choosing.

**Fixture**: a pellet carries the same energy at 30% throttle as at rated, because below rated the drive skips whole pulses. In overdrive each pellet carries less, by (x/y)², which is exactly the factor in the liner rule.

### The firing rate

Two pellets a second per feeder. **Code**: the game's own pellet figure is twice the lesser of its feeders and lasers (`FusionIC`, `StatICPellMaxTheory`). A figure of five a second was looked for in the reactor code and the part descriptions and not found; it may be on a screen or in the manual.

The firing rate only affects the energy per pellet and the display. Thrust, fuel, heat and stream power do not depend on it.

### One number the model does not have

Heat is in pump units: one pump carries 1.2. Nothing says what that is in watts. The screen shows heat as a share of cooling, which needs no conversion. **Assumed** nothing here; simply not set.


## 4. The physics behind it

From memory, not looked up. The shares are rough. The plan cites its own sources for the laser and implosion side (laser driver research, magnetised implosions, shock ignition timing) and calls the curve "fictional D–He³ extrapolations" and "a balance choice".

### Where a deuterium and helium-3 burn sends its energy

Each reaction releases 18.3 MeV, as a helium nucleus and a proton. That never changes.

| Channel | Rough share | Where it goes |
|---|---|---|
| Charged particles | most of it | Steered out by the magnetic nozzle: the thrust |
| X-rays | around a fifth | Straight to the walls; nothing bends light |
| Neutrons | a few percent | Through the liner, into the coils and structure |
| Stray particles and pellet debris | small | Onto the liner where the field leaks |

The main reaction makes no neutrons. They come from deuterium fusing with itself on the side, so they follow how much fuel goes through, not how well it burns.

### What wears the liner

- **X-ray flash**: heat dumped in the top few microns each pulse, boiling a little off. The main cause.
- **Helium bombardment**: stray helium nuclei bury themselves under the surface, gather into bubbles and flake it off.
- **Thermal shock**: heating and cooling several times a second.
- **Sputtering**: debris ions knocking atoms loose.

### What heats the coils

- **Neutrons**, which pass through the liner and deposit their energy in the magnets. The classic cryogenic load in real designs.
- **Pulsed fields**: each pulse shoves the field about and drives currents in the coil structure.

### How it lines up

| The model's term | The physics | What it drives |
|---|---|---|
| X-ray load (rises with burn energy) | X-rays landing on the liner | Liner wear, by the same E (x/y)² |
| Coil heat (rises with feed) | Neutrons and pulsed-field heating | The cryo pumps' load |

So the two bars on the screen can honestly be labelled "X-ray" and "coil". Neutrons are folded into the coil term and get no readout of their own (Gareth, agreed): the display keeps to things the pilot can act on.


## 5. What the configurations do

Rated thrust per feeder 1.40 MN. Liner wear is the multiple of baseline.

| Lasers / feeders / pumps | E | Rated thrust | Stream power | Pellets | Energy per pellet | Coil | X-ray | Cooling | Heat load at rated | Highest sustained output | Liner wear at rated |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 / 1 / 1 | 1.00 | 1.40 MN | 10.1 TW | 2 /s | 5.0 TJ | 0.25 | 0.75 | 1.20 | 83% | 123% | ×1.0 |
| 2 / 2 / 1 | 1.00 | 2.80 MN | 20.2 TW | 4 /s | 5.0 TJ | 0.50 | 1.50 | 1.20 | 167% | 60% | ×1.0 |
| 2 / 2 / 2 | 1.00 | 2.80 MN | 20.2 TW | 4 /s | 5.0 TJ | 0.50 | 1.50 | 2.40 | 83% | 123% | ×1.0 |
| 2 / 2 / 3 | 1.00 | 2.80 MN | 20.2 TW | 4 /s | 5.0 TJ | 0.50 | 1.50 | 3.00 | 67% | 140% | ×1.0 |
| 4 / 2 / 2 | 1.33 | 3.23 MN | 26.9 TW | 4 /s | 6.7 TJ | 0.50 | 2.00 | 2.40 | 104% | 96% | ×2.4 |
| 4 / 2 / 3 | 1.33 | 3.23 MN | 26.9 TW | 4 /s | 6.7 TJ | 0.50 | 2.00 | 3.00 | 83% | 140% | ×2.4 |
| 2 / 4 / 2 | 0.67 | 4.57 MN | 26.9 TW | 8 /s | 3.4 TJ | 1.00 | 2.00 | 2.40 | 125% | 80% | ×1.0 |
| 2 / 4 / 3 | 0.67 | 4.57 MN | 26.9 TW | 8 /s | 3.4 TJ | 1.00 | 2.00 | 3.60 | 83% | 122% | ×1.0 |
| 4 / 4 / 4 | 1.00 | 5.60 MN | 40.3 TW | 8 /s | 5.0 TJ | 1.00 | 3.00 | 4.80 | 83% | 123% | ×1.0 |

What the table says:

- **More lasers per feeder** drives each pellet harder: more thrust from the same fuel flow, more X-ray load, and liner wear that climbs steeply. Coil heat does not move.
- **More feeders per laser** gives the most thrust, by throughput: more fuel, more coil heat, each pellet burned less well. The liner is spared.
- **Pumps decide whether any of it can be sustained.** One pump on two feeders holds 60%. A matched build needs one pump per feeder to run at rated with margin, and a third on a two-feeder ship to hold full overdrive.
- For a matched 2 / 2 in overdrive at 140%: coil 0.80, X-ray 1.84 against cooling 2.40, a heat load of 110%.

Gareth's ship (J-SLA): dry 39.79 t, two helium-3 tanks (10,432 kg) and a balanced 34,773 kg of heavy water, 85 t wet. It burns 0.117 kg/s of helium-3 at rated, for an effective exhaust speed over everything that leaves the ship of 5,538 km/s, 4,204 km/s of speed change aboard, and 24.8 hours at rated output.


## 6. What the game does with it today

For the player's own ships with a reactor. Other ships keep the stock drive, by design. Either every part attaches or none does.

| Part | What it does | Checked |
|---|---|---|
| Mass | The ship's mass includes its helium-3 and heavy water. | Play |
| Acceleration | The lesser of what is asked for and what the reactor can give at the ship's present mass. On the fixed-rate drive a course is plotted to the nav console's course limiter, a continuous lever with a scale engraved in g (marks from `LimiterPositions`, standard 1, 1.5, 2, 3, 4, 5, 6, 8, evenly spaced; between marks the limit is linear from one to the next; a new console stands at 3 g); the torch safety still holds plots to 2 g. By hand the lever picks the rate, stepped down only past the limiter's top mark with the safety off. The game's 0 to 1 slider (`fCrsLim`) is left to RCS courses; a value set before 0.1.6 is carried over once as it times `ThrottleTopG`, kept to the scale's range. The continuous drive keeps the slider, running from nothing to `ThrottleTopG` (6 g). | Play: accelerometer matched the plot at 2.21 g (before 0.1.6). Lever: code and fixtures only |
| Safety | On: output capped at rated. Off: up to 140%. The nav console's own switch; no second one. | Code |
| Fuel, flying by hand | What the delivered thrust costs, each tick. | Code |
| Fuel, on a course | Charged by the course's own account, which only ever takes out the difference since it was last read. The stock account could add fuel back. | Play, in part |
| Idle | A lit reactor burns 4.8 kg of helium-3 a day (`IdleHe3PerDay`), the stock figure as measured. | Play |
| Heat | Inside what the pumps carry, the game's own balance is untouched. Beyond it the excess goes into the game's core temperature. | Code. The rate of climb is unseen in play |
| Plots | The game's two-leg shape, flown on the model: the ship pulls harder as it lightens, and the braking burn is shorter than the run-up. | Play: plots and flies |
| Aimed braking (0.13.12) | Arriving fast, the braking burn is held a little to one side so the ship stops at the target; it coasts first if there is room. Flown only when it arrives sooner than brake-then-hop. | Fixture; Play: "new plot looks good" |
| Loading mid-burn (0.13.11) | The reactant figure is no longer zero for the first moments after a load, which made the autopilot drop its course. | Code; not yet re-tested in play |

### Added in 0.15.0 (built, not yet run in the game)

| Part | What it does | Checked |
|---|---|---|
| Engineer's limits | Maximum output, heat limit and primary or assisted firing, kept on the reactor. The safety switch is the protection: engaged, the drive is held to rated output and to what its cooling carries. Off, nothing holds it back by hand, and past what the cooling carries the core pays (Gareth: "To cook the core you've already turned it off"). A plotted burn is held to what the cooling sustains. There is no heat limit control: the screen is for tuning the reactor, not the autopilot (Gareth). Maximum output is a ceiling in both. | Fixture for the ceiling; Code |
| Laser assist as a choice | Primary only caps E at 1. Assisted is the default, as before. | Fixture |
| Liner wear | So much per kilogram of helium-3 burned for thrust, times the plan's multiplier, added to the game's own wall figure (`StatICABLWall`, a percentage: lamp at 25, damage past 50). Setting `LinerWear`. | Code |
| Stock panel's fuel rates | The reactor panel's two rate displays now show what the tanks are really losing. | Code |
| Engineering screen | 0.16.0, to Gareth's visual design revision 4: MODE selector; mechanical controls that keep their positions, with witness marks for the plant's settings; APPLY carries MAX OUTPUT and SEC. PULSE only, from SIM at rest with no course; OUTPUT LIMIT windows (capacitor and regulator never light: not yet in the model); coil and X-ray meter rows with CRYO LOAD; amber vector tube; bilingual legends. No plot heat limit. Degauss kept simple: the tube is found bowed if opened while the torch burns, and the button squares it; nothing is tracked. | Code |

### Not in the game yet

| Part | State |
|---|---|
| Liner in plots | A plot still assumes a new liner and does not stop for a worn one. |
| Capacitors and regulators | The model limits lasers to two per capacitor and feeders to two per regulator. The game is told there are plenty. **Code**: the game itself already caps feeders at two per fuel regulator. Whether lasers can fall short of capacitors is unchecked. |

### Not yet seen in play

Whether a course arrives on target, hands off to docking and lands on the fuel it promised. The climb of core temperature in overdrive. Anything on the game's beta: the mod compiles against it and every hook was read, but none of it has run there.


## 7. The reactor engineering screen

A second screen on the reactor panel, reached by the tab on its right edge, the way the nav console reaches its comms controls.

### How it is made

The game's panels are prefabs loaded by name from its own files, and a mod cannot add one. The screen is a copy of the reactor panel with its behaviour taken off, handed over at the one place the game loads a neighbouring panel. **Code**. Version 0.14.0 is the proof: the tab, the slide, and four live fuel displays. **Not yet opened in play.** On first open it writes the reactor panel's layout to the log, which is the map for laying out the real screen.

### What goes on it

**The tube.** A multi-function display of the reactor as fitted, drawn by code as line work, as on a vacuum-tube display. It shows the cycle running:

1. a pellet from each working feeder;
2. a beam from each working laser;
3. a flash in the chamber;
4. a pulse out of the nozzle, longer with more thrust.

At two pellets a second per feeder this can be shown as it happens. It is strobed, with a legend saying so, only if the feed climbs past what the eye can follow.

The picture is also the mimic board. Two feeders and two lasers draw as two of each; a dead part draws hollow and takes no part; too few lasers for the feed gives weak flashes; short cooling shows in the chamber. It replaces rows of lamps for what is fitted.

**Readouts**, in the game's own widgets:

| Readout | Widget |
|---|---|
| Output, % of rated | Seven-segment |
| Thrust | Seven-segment, MN |
| Coil heat and X-ray load against cooling | Bar meters, as a share of cooling |
| Energy per pellet | Seven-segment, terajoules |
| Stream speed | Seven-segment, km/s |
| Liner remaining | Bar meter |
| Helium-3 and heavy water burn | Seven-segment, kg a day, measured from the tanks |
| What is holding the drive back | One lamp of: safety, cooling, feed, fuel |

**Limits the engineer sets**: maximum output, and primary or assisted firing. They act inside whatever the nav console's safety allows.

**Not on it**: acceleration and reactant remaining (already on the nav console); anything about the course; pellet deviation tolerance (parked); neutrons.

**Units.** MeV stays where the game uses it, for core temperature. Energy per pellet is in terajoules: in MeV it would run to some twenty-six digits.

### Art

The tube is code-drawn because it is vector work by nature. The plate, the bezel and everything else is artwork, made through Codex.

### Order of work

1. The proof (0.14.0): does the screen open.
2. A plain layout for Gareth to react to, against the logged dimensions.
3. Build on a placeholder background: readouts that are real today, then the tube.
4. The model work behind the rest: liner wear in the game, laser assist as a choice, capacitors. No dial goes on that does nothing.
5. Artwork, the stock panel's fuel rates corrected, and the fusion manual's text for the wider laser and feeder options.


## 8. Assumptions, in one place

| Assumption | Set by | Risk if wrong |
|---|---|---|
| Rated thrust per feeder is 1.40 MN | Gareth, by feel | Balance only; one setting |
| The course limiter tops out at 8 g, and that is also the most asked for by hand with the safety off (6 g before 0.1.6) | Mod, from Gareth's g ladder: 2 g the bottom, 3 g normal, 4 to 5 g by crew, 6 to 7 g only plotted and ridden out | Balance only; one setting |
| Two pellets a second per feeder | The game's code | Display and energy per pellet only |
| The two heat terms are coil heat and X-ray load | Reading of the plan, physics from memory | Labels only; the sums are the plan's |
| A fifth of the yield as X-rays, a few percent as neutrons | Memory | None on the numbers: the model never uses these shares |
| Laser assist is always on | Mod, for now | Laser-heavy builds get their extra thrust without having chosen it |
| Capacitors and regulators are plentiful | Mod, for now | A ship short of capacitors would be credited with lasers it cannot fire |
| A new liner, never worn | Mod, for now | Laser-heavy builds escape their main cost |
| Idle burn is 4.8 kg of helium-3 a day | Measured from the stock game | Small |
| The target moves in a straight line while a course is plotted | The game's planner | Long courses to fast-orbiting targets arrive slightly off; the game corrects by re-planning |

The sixth, seventh and eighth lines are the ones that matter, and they are one gap: until liner wear, laser assist and capacitors are in the game, a four-laser build is a free upgrade, and the screen would be advertising a trade-off that does not yet exist.
