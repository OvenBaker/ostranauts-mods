**Dated record. The exhaust speeds, the laser rule and the pump figures changed on 24 December 2026: the current ones are in [SULAIMAN-REBALANCE.md](SULAIMAN-REBALANCE.md).**

# Ad Aspera | Sulaiman fusion plant | R19

**15 December 2026 · Changes to the model in design R18 · Approved by Gareth as the baseline, 15 December 2026**

Companion simulator: `AdAspera-Sulaiman-SIM-R19-proposal.html` (R18's page with the model function replaced). This replaces the earlier retune proposal of the same date.

## Summary

Three changes to R18's model. Everything else in R18 stands: the four rates, the pellet, STANDBY, isolation in STANDBY, the socket rules and the fit list.

1. **No second pulse.** Heads per feeder is ignition power. More power gives a cleaner, hotter burn.
2. **Diminishing returns.** Each extra head on a feeder closes half of what is left to a ceiling, and adds the same heat as the last.
3. **Capacities in place of part counts.** The model adds up ratings that each part carries. A stock part is rated 1.

Together they give the stock core two top-end installations that cannot copy each other, make one feeder with three heads a real build, and let other mods add better parts without changing the model.

Two rulings from Gareth are built in: there is no gentle torch, and when acceleration reaches the crew's limit during a plotted burn the autopilot steps down a rate.

The figures were computed from the model and from trips flown in a script. None of it has run in the game.

## 1. The laser rule

Let n be ignition power per running feeder: the summed ratings of the powered heads, divided by the number of feeders. On stock parts that is heads per feeder: 1, 1.5, 2, 3 or 4.

- **Exhaust speed** = rate speed × (1 + 0.60 × (1 − 0.5^(n − 1))). The rate speeds are R18's: 10,000 / 11,000 / 12,000 km/s at QUARTER / HALF / FULL.
- **Cooling needed**, in stock pumps' worth = feed × rate fraction × (1.40 + 0.80 × (n − 1)).
- **Pellet rate, fuel and thrust** are as in R18. Thrust is still 0.05 kg per pellet times exhaust speed.

| n | Exhaust speed at FULL | Gain over the last head |
|---:|---:|---:|
| 1 | 12,000 km/s | |
| 2 | 15,600 | +3,600 |
| 3 | 17,400 | +1,800 |
| 4 | 18,300 | +900 |
| any number | under 19,200 | |

Two heads on a feeder still give R18's 30%. The ceiling means no arrangement of heads, capacitors or sockets can run away.

**Firing order.** Every head assigned to a feeder fires on its pellet together. Heads are shared between feeders as evenly as they go. With two feeders and three heads, feeder A's pellets take two heads and B's take one, and the plant's figures use the average of 1.5. There is no recovery timing, no shared-versus-dedicated rule and no paired fraction.

## 2. Reference table, stock parts

Thrust in MN. Cooling is the number of stock pumps each rate needs.

| Build | n | QUARTER | HALF | FULL | FULL km/s | FULL He3 kg/h | Cooling Q / H / F |
|---|---:|---:|---:|---:|---:|---:|---|
| 1+1 | 1 | 0.198 | 0.435 | 0.950 | 12,000 | 171 | 0.35 / 0.70 / 1.40 |
| 1+2 | 2 | 0.257 | 0.566 | 1.235 | 15,600 | 171 | 0.55 / 1.10 / 2.20 |
| 1+3 | 3 | 0.287 | 0.631 | 1.377 | 17,400 | 171 | 0.75 / 1.50 / 3.00 |
| 1+4 | 4 | 0.302 | 0.664 | 1.449 | 18,300 | 171 | 0.95 / 1.90 / 3.80 |
| 2+2 | 1 | 0.396 | 0.871 | 1.900 | 12,000 | 342 | 0.70 / 1.40 / 2.80 |
| 2+3 | 1.5 | 0.465 | 1.024 | 2.234 | 14,109 | 342 | 0.90 / 1.80 / 3.60 |
| 2+4 | 2 | 0.515 | 1.132 | 2.470 | 15,600 | 342 | 1.10 / 2.20 / 4.40 |

## 3. What each installation can hold

Sockets decide how many pumps fit beside the heads and capacitors. A setting is usable if the pumps hold it for the whole burn.

| Installation | Pumps that fit | Holds at FULL | Does not hold at FULL |
|---|---:|---|---|
| 1+1 | 5 | 1+1 | |
| 1+2 | 4 | 1+2, 1+1 | |
| 1+3 | 3 | 1+3 (exactly), 1+2, 1+1 | |
| 1+4 | 2 | 1+1 | 1+4, 1+3, 1+2 |
| 2+2 | 4 | 2+2, 1+2, 1+1 | |
| 2+3 | 2 | 1+1 | 2+3, 2+2, 1+3, 1+2 |
| 2+4 | 1 | none | all |

- **2+2 with four pumps** holds everything up to its own FULL, and by isolating a feeder it also runs as 1+2 or 1+1. It is strictly better than the 1+1 and 1+2 installations, which are steps on the way up.
- **1+3 with three pumps** holds 17,400 km/s at FULL. A 2+2 cannot reach that because it has no third head. A 2+3 has the head but not the pumps.
- **2+3, 2+4 and 1+4** do not hold their own FULL on the stock core. They are builds that better parts or a bigger core unlock (section 6).

## 4. Trips, not moments

Comparing settings at one instant is misleading, for three reasons that only show up over a trip.

- The reference ship is 39.8 t dry and 85 t fully fuelled. The 38.5 t used in R18's examples is close to its dry mass.
- Thrust is fixed and mass falls, so acceleration roughly doubles over a full burn. Which settings a crew can use depends on the step-down rule.
- A flip-and-burn of about an astronomical unit uses most of the tanks. When fuel is the limit, exhaust speed wins on time as well as on fuel.

The table below flies whole trips: accelerate, flip, decelerate to rest, with a coast between if the tanks run out. One configuration per trip, the highest rate the crew's limit allows at each moment, stepping down as the ship lightens. Tanks are 10,432 kg He3 with heavy water in proportion.

| Trip, crew limit | 1+3, three pumps | 2+2, four pumps |
|---|---|---|
| 0.3 AU, 3 g | 27.4 h, 4,681 kg He3 | 27.2 h, 7,008 kg |
| 1.2 AU, 3 g | 51.0 h, 8,724 kg | 51.8 h, all 10,432 kg, coasts 4.6 h |
| 5 AU, 3 g | 121.9 h, all | 125.5 h, all, by running as 1+2 |
| 0.3 AU, 5 g | 27.4 h, 4,681 kg | 22.2 h, 7,590 kg |
| 1.2 AU, 5 g | 51.0 h, 8,724 kg | 43.9 h, all, coasts 13.4 h |
| 5 AU, 5 g | 112.7 h, all | 122.1 h, all, by running as 1+2 |

- **With a 3 g crew the 1+3 is simply better.** It arrives at the same time on a third less fuel, because the 2+2 spends most of the burn stepped down.
- **With a 5 g crew the 2+2 is the sprinter.** It is 19% faster to 0.3 AU and 14% faster to 1.2 AU, at the cost of the whole tank.
- **On long trips the 1+3 wins whatever the crew**, because fuel is the limit.

So the choice depends on the crew and the trip. Training a crew to take 5 g is what makes the fast plant worth fitting.

This is one tuning on one ship. Other masses, tank sizes and distances need the same treatment before the figures are fixed.

## 5. Capacities

The plant function takes totals, not counts.

| Part | Rating | Stock value | How it enters the model |
|---|---|---:|---|
| Feeder | Pellet rate | 1 | Summed: pellet rate, fuel, and the heat that goes with them |
| Laser head | Ignition power | 1 | Summed over powered heads, divided by running feeders, to give n |
| Capacitor | Heads it can power | 2 | Summed: heads beyond the total stay dark |
| Regulator | Feeders it can supply | 2 | Summed: feeders beyond the total cannot run |
| Cryo pump | Cooling | 1 | Summed: the cooling a setting's heat is measured against |
| Core | Sockets and layout | 12 | The fit check, outside the plant function |
| Core | Cycle speed | 1 | Multiplies pellet rate, and so thrust, fuel and heat together |
| Core | Field coils | 1 | Multiplies exhaust speed, and so thrust, with no more fuel or heat |

A feeder still needs a powered head of its own before it will run, and the plant will not start propulsion until every switched-in feeder has one.

## 6. What extensions do

These follow from the model as written. They show that better parts move the limits without breaking the curve.

- **A pump rated 1.5.** Two of them give a 2+3 chassis 3.0 of cooling. It can then hold 2+2 at FULL (2.8) but still not 2+3 at FULL (3.6).
- **A capacitor that powers four heads.** It frees a socket on any build with three or four heads. A 1+3 gains a fourth pump and real margin. A 1+4 gets three pumps, still short of the 3.8 it needs.
- **A core with more sockets.** With five pumps, 2+4 holds FULL: 2.47 MN at 15,600 km/s. A late-game prize.
- **A field that cycles 25% faster.** A 2+2 gives 2.375 MN and needs 3.5 of cooling. Four stock pumps hold it; three do not.
- **More efficient field coils**, 10% better. Every setting gains 10% in exhaust speed and thrust for the same fuel and heat.

## 7. What changes in R18

- **Section 1, operating contract.** Unchanged, except that isolation switches now choose how many heads serve each feeder, with no secondary timing to consider.
- **Section 2.** The 2+3 firing table, laser recovery and the shared and dedicated rules go. Heads fire together.
- **Section 3.** The equations in section 1 here replace the exhaust speed and cryo load lines. The pellet, fuel, STANDBY and thrust lines stand.
- **Section 4.** Add the step-down rule. "Start with one propulsion detent for both legs" becomes "one configuration for the trip, the highest rate up to the one selected that keeps within the crew's limit".
- **Section 5, displays.** CYCLE shows one flash per pellet, larger with more heads, and lights every head that fires. ORDER shows a filled circle for each head on each beat. The PAIRED window becomes HEADS / PELLET. THERMAL's two lines become base load and extra heads.
- **Section 6, acceptance checks.** The 2+3 pairing checks go. The 38.5 t at 2+3 HALF check needs a new example on a fuelled mass.

## 8. Open questions

- **The safety switch.** With it on, should the plant refuse a rate its cooling cannot hold? R18 says to prefer declining with the cause shown.
- **How fitted parts are recognised.** Checked in the game's code: by a tag on the part (IsFusionLaserArray, IsFusionPelletFeeder, IsFusionCryoPump, IsFusionCapacitor, IsFusionFuelRegulator, IsFusionCorePump, IsFusionFieldCoils). Another mod's part with the tag is picked up with no code. Its rating can be a further value on the part, read as 1 when absent. The stock game already counts each part by its health, which the ratings can keep.
- **Switching a fitted part off.** The stock reactor skips a part marked off, but it also clears that mark on its lasers every tick, so the game's own switch cannot be relied on. Isolation is therefore kept as the plant's own saved choice per part, which needs nothing from the game.
- **The fit list** comes from an earlier layout search and has not been verified against the game's socket and part shapes.
- **1+3 holds FULL with no margin** (3.00 of 3 pumps). A failed pump drops it to HALF. That may be the right price for the best economy on the stock core, or the heat figure may want easing slightly.
- **The game's beta** now gives ships their real mass, fuel included, and works out torch thrust as a force. The plant should be wired to that, and must not add fuel mass a second time.

## 9. Status in the mod

The plant model is written as pure code in this form, with 69 tests covering the reference table, the laser rule, what each installation holds, the ratings, the firing order, STANDBY, and the step-down rule. It is not yet wired to the drive, the autopilot or any panel, and nothing is installed.
