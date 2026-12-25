**Dated record. The exhaust speeds, the laser rule and the pump figures changed on 24 December 2026: the current ones are in [SULAIMAN-REBALANCE.md](SULAIMAN-REBALANCE.md).**

# Ad Aspera | Sulaiman fusion drive

**R18 · 15 December 2026 · Design for implementation and playtesting**

[AdAspera-Sulaiman-SIM-R18.html](https://chatgpt.com/library?file_id=libfile_fde3_f-dc832a193f788191aeaa40c3d9860b6f_efe3d2ea317081918dfa16280dac9420&account_id=personal) · [AdAspera-Cycle-Study-R17.png](https://chatgpt.com/library?file_id=libfile_fde3_f-ccff6b87661081919ce17b9a76a41a03_efe3d2ea317081918dfa16280dac9420&account_id=personal)

## The choice before departure

A 38.5 t ship with two feeders and three lasers can leave at HALF just below 3g. After losing only 20 kg it will exceed 3g. If the crew needs to remain below that ceiling all the way down to 35 t, the quickest sustainable setting in this example is one feeder and one laser at FULL. To save more fuel the captain can use one feeder and two lasers at HALF, accepting a slower run.

That is the intended decision. The player can own a versatile machine and still have a reason to change the firing order. Engineering determines what the machine delivers. Navigation tells the player what that means for this ship and this journey.

**Status.** R18 preserves R16 propulsion arithmetic and changes the visual presentation. It is a browser simulator with an external instantaneous flight check. The live engineering controls, ignition and nav changes, mass integration and autopilot below are proposals for the mod. No game patch is included. Earlier continuous throttle, MAX OUTPUT, heat ceiling and editable pellet or laser settings are superseded.

## R18 • Three trial controls

Read the panel left to right as **FEEDERS** (1–2), **LASERS** (1–4), **CRYO PUMPS** (1–5) and the four-position rate lever. Every pointer sets a hypothetical quantity. The lamp beside a detent shows the installed part at that position. There is no separate capacitor or regulator selector.

A permanent bracket around laser positions 3 and 4 reads **双电容 / 2 CAP**. For trial installations reserve one capacitor at 1–2 lasers and two at 3–4. Keep the capacitor charge symbols on CYCLE. Reserve exactly one regulator for either feeder count and omit its symbol. Show the hoppers feeding the chamber directly. Count every reserved component in both the twelve-socket budget and the rotation-only fit check.

Going from two lasers to three on a two-feeder, two-pump build adds a laser and a capacitor. The count jumps from 10 to 12. A fourth laser takes it to 13 and lights NO FIT. Removing one pump brings it back to 12 and makes it buildable, with FULL at 240% cooling.

**ACTUAL** always uses the installed hardware. CAP SHORT · ACTUAL reports insufficient real capacitor support for the fitted heads. A valid hypothetical upgrade may need a part the ship lacks. Leave this lamp dark when the installation itself is healthy. Isolating a laser in STANDBY leaves its hardware and capacitor physically installed. Only a trial refit can recover those sockets.

## 1. Operating contract

The sole rate selector has four detents. The fractions refer to the rated pellet frequency of the active feeders. Switching detents changes the firing pattern, and the thrust step depends on the energy extracted from each pellet.

| Engraving | Rate | Two-feeder sequence over eight beats | Exhaust |
|---|---:|---|---|
| 待机 STANDBY | One shot per 540 seconds per core | Maintenance clock | Closed |
| 四分之一 QUARTER | 25% | A · · · B · · · | Open |
| 半速 HALF | 50% | A · B · A · B · | Open |
| 全速 FULL | 100% | A B A B A B A B | Open |

One feeder uses A throughout at half the two-feeder clock frequency. The individual feeder still runs at its rated frequency at FULL. STANDBY keeps the plant powered. Shutdown remains a separate ignition-panel operation.

**STANDBY is enough to reconfigure.** Between cold ignitions the controller can assign a different firing order immediately. No restart, cooldown, wait for the next nine-minute shot or physical repair interaction. Switching active equipment must preserve the maintenance clock, including across saves. Switching detents must never generate free fuel or energy.

### Three sets of equipment

| Set | Who changes it | Effect |
|---|---|---|
| Installed | Workshop and equipment condition | Physical sockets, available hardware and health |
| Active | Engineer in STANDBY | Enabled feeders and laser heads for the next burn |
| Trial | Anyone using the simulator | Independent hypothetical build, even during a burn |

Proposed live UI belongs on the reactor controls alongside ignition. Use fixed, numbered latching switches for two feeders and four lasers. A healthy fitted part has a green lamp, a failed part red and an empty position dark. Switch position independently shows whether a part is enabled. Leave capacitors, regulators and pumps available automatically. Use a fixed bilingual STANDBY ONLY engraving. While firing, lock the equipment switches and keep their positions visible. Re-enable them immediately on return to STANDBY.

Allow intermediate invalid selections during editing while retaining a working maintenance circuit. Validate before starting propulsion. If a feeder has no powered primary, illuminate IGNITION and inhibit the propulsion request. Keep the reactor in STANDBY. Do not silently remove a feeder or allocate a different tune. An extra unsupported laser remains dark on the beam diagram and lights CAP SHORT. A real failure that removes the last maintenance path needs the stock loss-of-ignition handling.

The SIM knobs remain independent at all times. No APPLY action. In game, ACTUAL should evaluate the current active selection with healthy installed support equipment. R18 substitutes a fixture menu for that connection. An isolated component still occupies its socket.

## 2. Physical installation and firing order

All short forms below use **feeders + lasers**. One core has twelve attachment points. Include the MHD and core pump. Rotate equipment without mirroring it. A fit in the lookup establishes that an arrangement exists on the bare core. Room clearance and access aboard a particular ship still matter.

| Build | Minimum capacitors | Regulators | Maximum cryo pumps | Test pumps | FULL cryo load |
|---|---:|---:|---:|---:|---:|
| 1+1 | 1 | 1 | 5 | 1 | 80% |
| 1+2 | 1 | 1 | 4 | 2 | 60% |
| 2+2 | 1 | 1 | 4 | 2 | 80% |
| 2+3 | 2 | 1 | 2 | 2 | 100% |
| 2+4 | 2 | 1 | 1 | 1 | 240% |

Each capacitor supports two laser heads. Each regulator supplies up to two feeders. Assign one powered primary per active feeder. Secondary ignition strikes the same pellet again before extraction. One pellet yields one exhaust event. A laser recovers in two dual-feed beats. A single-feed beat lasts twice as long. Bank animation is illustrative. The prototype enforces head support by count and recovery through its firing patterns, without simulating an electrical network.

### The revealing case is 2+3

| Detent | Firing beats | L1 and L2 | L3 | Paired |
|---|---|---|---|---:|
| QUARTER | 1, 5 | A then B | Both | 100% |
| HALF | 1, 3, 5, 7 | A B A B | All four | 100% |
| FULL | All eight | A B A B A B A B | Beats 1, 3, 5, 7 | 50% |

Shared secondary timing is the test default. The dedicated alternative restricts the third head to A, yielding 50% pairing at each propulsion detent. Retain this as a balance experiment outside the game panel. Two extra heads cover both streams. No extra head means primary only.

## 3. Numerical reference

One standard pellet consumes 30 g He3 and 20 g deuterium. Extract the latter from 100 g heavy water, disposing of 80 g oxygen under the current model. Keep oxygen outside the hot chamber. The baseline mass budget assumes all of it leaves the ship. Subtract retained oxygen from mass lost if a future installation recovers any.

STANDBY fires one primary cold shot every nine minutes for the whole plant. That is 160 shots, 4.8 kg He3 and 16 kg heavy water per day, with zero thrust. The single-pump standby load of 4% is an uncalibrated placeholder. Ship power production and actual storage behaviour still require validation.

For propulsion let F be enabled feeders, r the detent fraction, s the fraction of paired pellets and P the number of working pumps. The current calibration uses the following equations.

- Pellet rate in shots/s = F × r × 95/60.
- He3 kg/h = 108 × pellet rate. Heavy water kg/h = 360 × pellet rate.
- Primary exhaust speed in km/s = 10,000 / 11,000 / 12,000 for QUARTER / HALF / FULL.
- Effective exhaust speed = primary speed × (1 + 0.30 × s).
- Thrust in MN = 0.05 × pellet rate × effective exhaust speed in km/s ÷ 1,000.
- Cryo load in percent = F × r × (80 + 40 × s) ÷ P. With zero working pumps, flag cooling unavailable and apply the game's loss-of-cooling behaviour. Never divide by zero.

Here 0.05 kg is the pellet mass. The additional 0.08 kg oxygen per pellet affects wet mass only. The velocity and heat coefficients are fictional tuning assumptions. The earlier 50% secondary cycle-time penalty is absent from this model.

| Build | QUARTER MN | HALF MN | FULL MN | FULL km/s | FULL He3 kg/h |
|---|---:|---:|---:|---:|---:|
| 1+1 | 0.198 | 0.435 | 0.950 | 12,000 | 171 |
| 1+2 | 0.257 | 0.566 | 1.235 | 15,600 | 171 |
| 2+2 | 0.396 | 0.871 | 1.900 | 12,000 | 342 |
| 2+3 | 0.515 | 1.132 | 2.185 | 13,800 | 342 |
| 2+4 | 0.515 | 1.132 | 2.470 | 15,600 | 342 |

**Balance consequence.** 2+3 HALF achieves 14,300 km/s, exceeding its own FULL at 13,800. FULL still buys thrust. This is an exception to the early goal that FULL always gives best fuel economy. A stable 100% cooling load has no intrinsic disadvantage. The stock 2+4 can sustain only QUARTER, which duplicates the 2+3 result. Leave that limitation visible during testing. The hardware can be versatile without every socket permutation having a unique use.

## 4. Flight and autopilot

Replace the independent FLOW and CYCLE propulsion controls with a shared detent and the existing engagement logic. Preserve ignition, power and safety controls. Nav and the stock reactor panel read one commanded regime. The engineering simulator has its own test lever.

1. Evaluate the active plant once per configuration and detent. Return thrust, consumption of each fuel, cooling load, firing sequence and validity. Share the same evaluator between hand flight, plotting, time skip and execution.
2. Navigation owns wet mass, tank inventories and crew acceleration. Compute g as thrust in newtons divided by current mass in kg and 9.80665. Account for the changing mass of both consumables exactly once. Propagate thrust with changing mass throughout each burn. Apply standby consumption during coasts while running.
3. Show predicted departure and peak g, remaining fuel, travel time and any heating. The player allows time for wake restrictions, cold-gas approach and gig deadlines. Start with one propulsion detent for both legs of an automatic transfer. Permit manual detent changes. Recalculate on changed configuration or mass. Never silently select a different build or continuously interpolate between detents.
4. **Safety off is off.** Cooling above 100% predicts rising temperature. No hidden heat ceiling, automatic derating or extra MAX OUTPUT stop. Hardware limits still apply. With protection enabled, prefer declining an unsafe detent with the cause visible. Confirm exact stock safety behaviour before integration. Keep live core temperature at navigation. No synthetic thermal countdown or new liner wear penalty.

Time-skip integration must preserve accumulated pellet fractions or event timing across frame boundaries. Test repeated short burns, interrupted routes and fuel exhaustion. A 38.5 t instantaneous result cannot establish that an entire journey is viable.

## 5. Display review and R18 art direction

Open the linked R17 comparison sheet for the earlier drawings. Each frame uses three heads and two feeders during a secondary strike. The historic renderers retain their own schedules. Use the comparison for drawing quality, not numerical benchmarking.

| Revision | What to retain | What gets in the way |
|---|---|---|
| R9 | Strong containment outline, focus cross and inner nozzle curves | All beams illuminate together, obscuring which head fired |
| R14 | Full glass, simple grid and parallel cooling branches | Identical simultaneous beams still hide the order |
| R16 | Explicit per-beat feed and laser assignment | Scaling both dimensions to 67.5% leaves about 46% of the old diagram area. Repeated readouts take space from the reaction |
| R17 | Large chamber, individual bright beam, two distinct strike sizes and a compact eight-beat strip | Detailed assignments require opening ORDER |

Use smooth charcoal Sulaiman plates and fixed Chinese and English legends. Only glass, segmented digits, lamps and mechanical pointers change. Use fine honey-amber traces, a quiet square grid, broken centreline and limited local glow. Each pump is a snowflake on a parallel branch of the closed coolant loop. The faceplate stays identical across installations.

- **CYCLE** follows the pellet from its hopper to the chamber. A small primary flash and wider secondary ring share one focal point. Only the firing head lights. The throat passes one expanding packet. An underlined A or B indicates pairing. Select a beat to hold its last strike.
- **ORDER** separates feeders and laser heads into rows. The cursor picks out one beat. Bar means feed, solid circle primary, hollow circle secondary. Frozen beats remain selected across the two views.
- **PERF** compares all four detents in columns. REF is the 2+2 factory installation evaluated at the selected detent. ACTUAL follows the fixture. The earlier continuous 2.80 MN reference curve is retired.
- **THERMAL** shows primary and secondary load, total cooling demand and margin. These are model contributions. They cannot separately measure coil and X-ray heating.
- **DEGAUSS** previews a short visual transient. Persistent exposure drift remains optional. If implemented, accumulate actual coil exposure and aim for 1%, 3% and 5% deflection at 5, 10 and 20 rated minutes. SIM must never age the tube or change live readings.

Browser-only aids include the fixture, timing experiment, freeze control, wet-mass comparison and historical comparison link. Keep ship data out of the production reactor display.

## 6. Acceptance checks

| Test | Expected observation |
|---|---|
| 2+3 shared, HALF to FULL | Eight-beat order changes from four paired shots to four paired plus four primary-only shots. Flow doubles from 171 to 342 kg He3/h |
| 2+3 dedicated at HALF | Two of four pellets paired. L3 follows A only |
| 2+4 and one pump | 60%, 120%, 240% cooling. HALF and FULL heat the plant |
| Two feeders and one powered head | Propulsion inhibited. No phantom second stream |
| Three heads on one bank | Third head unsupported. Two primaries can still operate |
| STANDBY for one day | 160 cold shots, no thrust, correct draw from both tanks, even across save/load |
| Reconfigure 2+3 to 1+1 | STANDBY permits immediate selection. Fitted lamps and occupied sockets remain unchanged. Under thrust the live switches stay locked |
| 38.5 t at 2+3 HALF | About 2.998g. Cross 3g at about 38.480 t. Use unrounded values for comparisons |
| Matched manual and automatic burn | Equal inventories, delivered impulse and thermal evolution for the same initial state and elapsed burn |
| Trial changes during a live burn | No change to live pulse order, thermal state, fuel, route or thrust |

The 320 browser cases cover the simulator's count combinations, detents and timing rules. In-game acceptance remains outstanding. The next balance decision is whether the 2+3 HALF economy advantage is an enjoyable reason to shift, and whether the stock core should ever sustain a unique 2+4 setting.

