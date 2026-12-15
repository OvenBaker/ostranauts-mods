# Ad Aspera | Sulaiman fusion drive | Retune proposal

**15 December 2026 · A proposed change to two figures in design R18 · For discussion**

Companion simulator: `AdAspera-Sulaiman-SIM-R18-retune.html` (the R18 simulator with only the model line changed).

## Summary

R18 has one best installation. A ship fitted with two feeders, three lasers and two pumps (2+3) can do everything every other build can do, and more, so there is no reason to fit anything else.

This proposal changes two figures in R18's model:

1. **A second strike takes time.** A pellet struck twice has a cycle half as long again.
2. **Primaries run hotter.** Each feeder at FULL needs 1.05 pumps' worth of cooling, up from 0.80. A full secondary sequence needs 0.35, down from 0.40.

The result is two top-end installations with opposite strengths:

- **2+2 with four pumps** gives the most thrust.
- **2+3 with two pumps** gives better fuel economy at slightly less thrust.

Neither can do what the other does. Everything else in R18 stands: the four detents, the firing orders, the pellet, STANDBY, isolation in STANDBY, the socket rules and the fit list.

All figures below were computed from the model. None of this has run in the game.

## 1. Why R18 has a single best build

Three facts about R18's arithmetic combine to produce it.

**Isolation makes a bigger build a superset of a smaller one.** R18 lets the engineer switch feeders and laser heads off in STANDBY. So a 2+3 can run as 2+2, 1+2 or 1+1. A 2+2 can run as 1+2 (one feeder off, both heads on one stream) or 1+1. The 1+1 and 1+2 installations are therefore never a final choice. They are steps on the way to a two-feeder plant.

**At a given pellet rate, thrust and fuel economy are the same number.** Thrust is pellet mass flow times exhaust speed. A second strike raises exhaust speed by 30% and costs no pellets, so it raises thrust and economy together. Adding a laser is never a trade.

**Two pumps are enough for everything.** In R18 a 2+3 on two pumps holds its own FULL at exactly 100%, and holds every smaller pattern with room to spare. Spending sockets on lasers and a second capacitor costs nothing that matters.

Over a grid of ship masses (38.5, 50, 65 and 80 t) and crew limits (3 to 6 g), asking either "what is the most thrust I can use" or "what is the best economy at half my crew limit or more", R18's 2+3 wins or ties every cell.

## 2. The two changes

Let F be active feeders, r the detent fraction, s the fraction of pellets struck twice and P the working pumps, as in R18 section 3.

| Quantity | R18 | Retune |
|---|---|---|
| Pellet rate, shots/s | F × r × 95/60 | F × r × 95/60 ÷ (1 + 0.5 × s) |
| Exhaust speed | primary × (1 + 0.30 × s) | unchanged |
| Thrust | 0.05 kg × rate × speed | unchanged, but the rate is lower when paired |
| Cryo load, % | F × r × (80 + 40 × s) ÷ P | F × r × (105 + 35 × s) ÷ (1 + 0.5 × s) ÷ P |

He3 and heavy water follow the pellet rate, as before. STANDBY is untouched.

**What the first change means.** A fully paired stream feeds two thirds as many pellets. Each gives 30% more, so thrust is 1.3 ÷ 1.5 = 87% of the unpaired stream's, on two thirds of the fuel. A second strike now buys economy and costs thrust. It is the same idea the earlier discussion raised as "a 30% exhaust speed bonus with 50% longer cycle time", which did not carry into R16.

**What the second change means.** Two unpaired feeders at FULL need 2.10 pumps. A 2+3 has two.

## 3. Reference table

Thrust in MN, exhaust in km/s, He3 in kg/h. Cryo load is at the pump count shown.

| Build | Pumps | QUARTER | HALF | FULL | FULL km/s | FULL He3 | FULL cryo |
|---|---:|---:|---:|---:|---:|---:|---:|
| 1+1 | 1 | 0.198 | 0.435 | 0.950 | 12,000 | 171 | 105% |
| 1+2 | 2 | 0.172 | 0.377 | 0.823 | 15,600 | 114 | 47% |
| 2+2 | 2 | 0.396 | 0.871 | 1.900 | 12,000 | 342 | 105% |
| 2+2 | 4 | 0.396 | 0.871 | 1.900 | 12,000 | 342 | 53% |
| 2+3 | 2 | 0.343 | 0.755 | 1.748 | 13,800 | 274 | 98% |
| 2+4 | 1 | 0.343 | 0.755 | 1.647 | 15,600 | 228 | 187% |

For comparison, R18's FULL column reads 0.950, 1.235, 1.900, 2.185 and 2.470 MN.

Pumps' worth of cooling each pattern needs at FULL: 1+1 needs 1.05, 1+2 needs 0.93, 2+2 needs 2.10, 2+3 needs 1.96, 2+4 needs 1.87.

## 4. Who wins where

The four installations compared are 2+2 with two pumps, 2+2 with four pumps, 2+3 with two pumps and 2+4 with one pump. Each may isolate parts and use any pattern its pumps can hold. "Any" means at least three of the four tie.

**Most thrust within the crew limit**

| Ship | 3 g crew | 4 g crew | 5 g crew | 6 g crew |
|---|---|---|---|---|
| 38.5 t | 1+1 FULL, 2.52 g (any) | 1+1 FULL, 2.52 g (any) | 2+3 FULL, 4.63 g (**2+3**) | 2+2 FULL, 5.03 g (**2+2, four pumps**) |
| 50 t | 1+1 FULL, 1.94 g (any) | 2+2 FULL, 3.87 g (**2+2, four pumps**) | same | same |
| 65 t | 2+2 FULL, 2.98 g (**2+2, four pumps**) | same | same | same |
| 80 t | 2+2 FULL, 2.42 g (**2+2, four pumps**) | same | same | same |

**Best economy at half the crew limit or more**

| Ship | 3 g crew | 4 g crew | 5 g crew | 6 g crew |
|---|---|---|---|---|
| 38.5 t | 1+2 FULL, 2.18 g, 15,600 (any) | same | 2+3 FULL, 4.63 g, 13,800 (**2+3**) | same |
| 50 t | 1+2 FULL, 1.68 g, 15,600 (any) | 2+3 FULL, 3.56 g, 13,800 (**2+3**) | same | same |
| 65 t | 2+3 FULL, 2.74 g, 13,800 (**2+3**) | same | same | none |
| 80 t | 2+3 FULL, 2.23 g, 13,800 (**2+3**) | same | none | none |

Reading the two tables together:

- **Light ships with ordinary crews do not need a third laser or extra pumps.** Any two-feeder plant gives them the same best settings.
- **Once a ship can use two feeders at FULL**, by being heavy or by having a crew that takes 4 g or more, the builds separate. The sprinter is 2+2 with four pumps. The hauler is 2+3.
- **The gap between them at FULL** is 1.900 MN at 12,000 km/s against 1.748 MN at 13,800 km/s: 8% less thrust for 15% better economy and 20% less fuel per hour.

## 5. The 38.5 t reference ship

Two feeders, two lasers, two pumps, 3 g crew. By isolating one feeder, the captain has a per-trip choice on the plant already fitted:

| Setting | Thrust | Acceleration | Exhaust | He3 |
|---|---:|---:|---:|---:|
| 1+1 FULL (one feeder, one head) | 0.950 MN | 2.52 g | 12,000 km/s | 171 kg/h |
| 1+2 FULL (one feeder, both heads) | 0.823 MN | 2.18 g | 15,600 km/s | 114 kg/h |
| 2+2 HALF | 0.871 MN | 2.31 g | 11,000 km/s | 171 kg/h |

Fast or frugal, chosen in STANDBY before departure. 2+2 HALF is beaten by 1+1 FULL on both counts, which is R18's intent: a plant running at a higher share of its rate burns cleaner.

This ship cannot hold 2+2 FULL on two pumps (105%). That setting is 5.03 g, beyond this crew in any case. A third pump brings it to 70%.

## 6. Consequences to accept or reject

- **Thin margins.** The split rests on 98% against 105%. That is deliberate, since it is what stops a 2+3 from copying 2+2 FULL, but the heat figures cannot drift without the split collapsing one way or the other.
- **A 1+1 with one pump no longer holds FULL.** It reads 105%. It needs a second pump, and the bare core fits up to five. R18's test fixture of 1+1 with one pump would have to become two.
- **2+3 HALF no longer beats 2+3 FULL by much.** R18 noted that 2+3 HALF reaches 14,300 km/s against 13,800 at FULL. That is still true here, but HALF is now 0.755 MN and is beaten by 1+2 FULL (0.823 MN at 15,600 km/s) on the same plant.
- **2+4 is still without a use on this core.** One pump holds it only up to HALF (93%), and those settings duplicate 2+3. This proposal does not fix it.
- **Peak thrust falls.** R18's top sustained figure is 2.185 MN (5.79 g at 38.5 t). The retune's is 1.900 MN (5.03 g). If 6 g is a target for the stock core, the pellet rate or speeds would need raising alongside.

## 7. What else would change in R18

- **Section 3 equations**, as in the table above.
- **Section 2, installation table.** The FULL cryo column becomes 105%, 47%, 105%, 98% and 187% at the listed test pumps.
- **The firing-order displays.** CYCLE and ORDER show eight even beats. A paired pellet now occupies a beat and a half. The simplest honest drawing is twelve half-beats per cycle, with a paired pellet spanning three and an unpaired one two. The companion simulator does not do this yet: its numbers are retuned but its beat strip is R18's.
- **Section 6 acceptance checks.** "2+3 shared, HALF to FULL: flow doubles from 171 to 342" becomes 114 to 274 kg He3/h. "38.5 t at 2+3 HALF, about 2.998 g" becomes about 2.00 g, and the neat 3 g crossing example moves to another setting.
- **Laser recovery.** R18 has a head recover in two dual-feed beats. With a longer paired cycle the shared third head has more time, so the shared-secondary rule may be able to pair more than half the pellets at FULL. This proposal keeps R18's pairing fractions unchanged. If pairing at FULL rose, 2+3 FULL would run cooler, slower and more economical still, and the margins in section 6 would need resetting.

## 8. Alternatives considered

- **Cooling alone.** Raising heat so that FULL needs more than two pumps, without the time cost. This only moves the single best build from 2+3 to 2+2 with four pumps, because a second strike still improves thrust and economy together.
- **Heat as a time budget**, so that an overheating setting could be used for a while. Rejected: torch burns are long, so a setting either holds or it does not.
- **A performance bonus for spare cooling**, such as colder coils giving a better nozzle. It makes pumps worth fitting, but at any one pellet rate it still raises thrust and economy together, so it produces small percentage differences and no clear roles.

## 9. Status in the mod

The plant model is written as pure code and takes either set of figures as settings. R18's figures are the default. Both sets are covered by tests: R18's reference table, cooling column and section 6 checks, and this retune's headline numbers. Switching is a change of three constants. Nothing is wired to the game yet.
