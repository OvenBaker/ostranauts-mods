# Torchship: equipment brief

**16 December 2026 · Torchship 0.1.3 · model R19**

A starting point for designing new reactor equipment. It sets out how the plant is balanced today, what a part is able to change, and what has already been decided. The last section is a handful of seeds, not a plan.

Figures come from the R19 model and its scripted trips. The drive has flown in play; the tables have not been checked against played trips. The reference ship is the J-SLA: 39.8 t dry, 85 t with full tanks.

## 1. The plant today

**Rates.** STANDBY, QUARTER, HALF, FULL. The fractions are how often pellets fire. Higher rates burn cleaner: 10,000, 11,000 and 12,000 km/s of exhaust at QUARTER, HALF and FULL.

**What each part does**

| Part | What it gives | Stock rating |
|---|---|---:|
| Pellet feeder | Pellets per second, so thrust, fuel flow and heat together | 1 |
| Laser head | Ignition power on its feeder's pellets: exhaust speed, and extra heat | 1 |
| Capacitor | Powers laser heads. Unpowered heads stay dark | 2 heads |
| Fuel regulator | Supplies feeders. Unsupplied feeders cannot run | 2 feeders |
| Cryo pump | Cooling. Decides which rates the plant can hold | 1 |
| Core | Twelve sockets, and two ratings that are 1 today: cycle speed and field coils | 12, 1, 1 |

The MHD generator and the core pump each take a socket and have no rating in the model.

**The laser rule.** Let n be laser heads per running feeder. Exhaust speed is the rate's speed times 1 + 0.60 × (1 − 0.5^(n−1)). Each extra head closes half the remaining gap to a ceiling and adds the same heat as the last one.

| Heads per feeder | Exhaust speed at FULL | Gain from the last head |
|---:|---:|---:|
| 1 | 12,000 km/s | |
| 2 | 15,600 | +3,600 |
| 3 | 17,400 | +1,800 |
| 4 | 18,300 | +900 |
| any number | under 19,200 | |

**Cooling needed**, in stock pumps' worth: feeders × rate fraction × (1.40 + 0.80 × (n − 1)).

**Fuel.** Each pellet is 30 g of He3 and 20 g of deuterium, which costs 100 g of heavy water. One feeder at FULL burns 171 kg of He3 and 570 kg of heavy water an hour. STANDBY costs 4.8 kg of He3 and 16 kg of heavy water a day whatever is fitted.

**Reference table, stock parts.** Thrust in MN.

| Build (feeders + heads) | QUARTER | HALF | FULL | FULL km/s | FULL He3 kg/h | Pumps needed Q / H / F |
|---|---:|---:|---:|---:|---:|---|
| 1+1 | 0.198 | 0.435 | 0.950 | 12,000 | 171 | 0.35 / 0.70 / 1.40 |
| 1+2 | 0.257 | 0.566 | 1.235 | 15,600 | 171 | 0.55 / 1.10 / 2.20 |
| 1+3 | 0.287 | 0.631 | 1.377 | 17,400 | 171 | 0.75 / 1.50 / 3.00 |
| 1+4 | 0.302 | 0.664 | 1.449 | 18,300 | 171 | 0.95 / 1.90 / 3.80 |
| 2+2 | 0.396 | 0.871 | 1.900 | 12,000 | 342 | 0.70 / 1.40 / 2.80 |
| 2+3 | 0.465 | 1.024 | 2.234 | 14,109 | 342 | 0.90 / 1.80 / 3.60 |
| 2+4 | 0.515 | 1.132 | 2.470 | 15,600 | 342 | 1.10 / 2.20 / 4.40 |

## 2. The limits the balance rests on

- **Twelve sockets.** Every head, capacitor and feeder fitted is a pump that cannot be. This is the main trade-off in the stock game.
- **Cooling for the whole burn.** No bursts. A rate the pumps cannot hold is not offered with the safety on.
- **The exhaust ceiling.** No stack of heads passes 19,200 km/s.
- **The safety.** On, it holds plots to 2 g and to what the cooling carries. Off, only the crew's limit applies and overheating is allowed.
- **The crew.** G-LOC from 4 g, wounds from 9 g. A plotted burn steps down a rate as the ship lightens.
- **Fuel weight.** 45 t of the J-SLA's 85 t. Acceleration roughly doubles over a full burn.
- **Fuel cost.** A full tank is about $123,000 at $10 a kg of He3. It dwarfs parts, liner and crew time.

**What each installation holds at FULL on the stock core**

| Installation | Pumps that fit | Holds | Does not hold |
|---|---:|---|---|
| 1+1 | 5 | 1+1 | |
| 1+2 | 4 | 1+2, 1+1 | |
| 1+3 | 3 | 1+3 exactly, 1+2, 1+1 | |
| 1+4 | 2 | 1+1 | 1+4, 1+3, 1+2 |
| 2+2 | 4 | 2+2, 1+2, 1+1 | |
| 2+3 | 2 | 1+1 | 2+3, 2+2, 1+3, 1+2 |
| 2+4 | 1 | none | all |

The pump counts come from an earlier layout search and have not been verified against the game's socket and part shapes.

## 3. Where the stock balance sits

- **Two top builds that cannot copy each other.** 2+2 with four pumps is the sprinter. 1+3 with three pumps is the economical one, and it has no margin: one failed pump drops it to HALF.
- **Three builds that do not work on the stock core:** 2+3, 2+4 and 1+4. They were left as things better parts or a bigger core unlock.
- **1+1 and 1+2** are steps on the way up. A 2+2 can run as either by isolating parts in STANDBY.
- **Crew decides which is better.** With a 3 g crew the 1+3 matches the 2+2's times on a third less fuel. With a 5 g crew the 2+2 is 19% faster to 0.3 AU and 14% faster to 1.2 AU, and uses the whole tank.
- **Long trips go to exhaust speed**, whatever the crew, because fuel is the limit.

| Trip, crew limit | 1+3, three pumps | 2+2, four pumps |
|---|---|---|
| 0.3 AU, 3 g | 27.4 h, 4,681 kg He3 | 27.2 h, 7,008 kg |
| 1.2 AU, 3 g | 51.0 h, 8,724 kg | 51.8 h, all 10,432 kg |
| 5 AU, 3 g | 121.9 h, all | 125.5 h, all, run as 1+2 |
| 1.2 AU, 5 g | 51.0 h, 8,724 kg | 43.9 h, all |

**Stock ships.** Of the 18 stock ship files, most are 2+2 with one cryo pump, which with the safety on holds them to QUARTER. The lightest torch ship is the Myna at 13 t (1+1, one pump). The Pequod has two pumps. The Halberd has three feeders and three lasers with one pump; the plant's switches and dials stop at two feeders.

**Stock part prices** (the game's base price, with mass in brackets): feeder, laser array and core pump 5,520 each (28 kg); cryo pump 1,692 (28 kg); field coils 4,740 (40 kg); fuel regulator 13,134 (28 kg); MHD generator 12,623 (45 kg). Part mass is not in the model: a part's weight changes nothing about the ship.

## 4. What a new part can change

The plant adds up ratings, not part counts. A part from any mod is picked up by its game tag, and its rating is a value on the part, read as the stock figure when absent. No code is needed for a part that only changes a rating.

| Rating | On | Value name | Effect of raising it |
|---|---|---|---|
| Pellet rate | Feeder | `StatICPelletRate` | More thrust, fuel flow and heat, in step |
| Ignition power | Laser head | `StatICIgnition` | More exhaust speed per head, with its heat |
| Heads powered | Capacitor | `StatICHeads` | Frees sockets |
| Feeders supplied | Regulator | `StatICFeeders` | Frees sockets, or allows a third feeder |
| Cooling | Cryo pump | `StatICCooling` | Holds higher rates, or frees sockets |
| Cycle speed | Core | `StatICCycle` | Pellet rate, thrust, fuel and heat all rise together |
| Field coils | Core | `StatICCoils` | Exhaust speed and thrust rise with no more fuel or heat |

A part's health already scales its rating, so a worn part is a weaker part.

Things a part cannot change today without new model work: the heat a head adds, the rate speeds, the ceiling, the pellet's make-up, STANDBY's cost, liner wear (the fixed-rate plant applies none at present), part mass, and anything that varies during a burn.

**Worked examples from R19**

- A pump rated 1.5: two of them let a 2+3 chassis hold 2+2 at FULL (2.8 needed), but still not 2+3 at FULL (3.6).
- A capacitor powering four heads: frees a socket on any three or four head build. The 1+3 gains a fourth pump and real margin. A 1+4 gets three pumps, still short of 3.8.
- A core with more sockets: with five pumps, 2+4 holds FULL at 2.47 MN and 15,600 km/s. A late-game prize.
- A field that cycles 25% faster: a 2+2 gives 2.375 MN and needs 3.5 pumps. Four stock pumps hold it, three do not.
- Field coils 10% better: every setting gains 10% in exhaust speed and thrust for the same fuel and heat. The one rating with no cost built in.

## 5. What has been decided

Gareth's rulings and stances that bear on equipment, from the design conversations of 13 to 16 December.

- **Tune around capacity, not the parts in the game now.** Modded parts must fit the same model.
- **Trade-offs are wanted. Some parts being clearly superior is fine.**
- **Meaningful reasons to choose a configuration**, not an obvious winner.
- **No gentle torch, no bursts.** Fine control comes from burn time and cold gas. Changes of thrust ease in briefly so crew are not thrown.
- **The safety is the protection.** Off is off. There is no separate overdrive.
- **Platinum performance should need both** a crew that can take high g and a drive that can deliver it.
- **Fuel cost dominates.** Liner wear at kiosk prices is noise. Crew time is cheap, and the ship is working capital that has to earn.
- **No new, better jackpot.** The stock wreck-fuel find is left alone; nothing should beat it.
- **Better hardware is found by travelling somewhere new.** Said of RCS thrusters; it fits reactor parts as well.
- **Vanilla feel.** Ostranauts is about jank. Fix physics, keep the vibe. No planning aids that change it.
- **Real UI.** Panels show lamps, meters and dials, not sentences.
- **Sulaiman equipment is bilingual**, Chinese and English.
- **New items need proper art**, matching the game's detail and shading, made through Codex.
- **Mods talk through the game's behaviour**, not to each other.
- **Tuned for his own late-game play**, not balanced for every player or the early game.

## 6. Open questions that equipment touches

- **Stock ships with one pump** are QUARTER-only under the safety. Rebalance them, sell them pumps, or leave it as the reason to upgrade?
- **The 1+3 has no margin.** Right price for the best economy, or ease the heat figure?
- **The Halberd's third feeder.** The controls stop at two.
- **A loaded ship has little fine control near a planet.** QUARTER on the J-SLA's 2+2 at 85 t is 0.47 g and there is nothing below it.
- **The fit list is unverified** against real socket and part shapes.
- **The MHD generator and core pump do nothing** in the model. Either could carry a rating.
- **Part mass is ignored.** If heavy parts are to be a cost, the model needs it.
- **Where parts are sold**, and whether any are salvage-only.

## 7. Seeds for concepts

Not decided, not designed. Each is a direction with its trade-off named, to argue with.

1. **High-capacity pump.** More cooling per socket. Cost: price, or power draw from the ship's batteries, which Ad Aspera would turn into heat in the reactor room.
2. **Wide capacitor bank.** Powers four heads. Clearly superior for laser-heavy builds, useless on a 2+2. Cost: one part to lose instead of two.
3. **Hot laser head.** Higher ignition power, so more exhaust speed from one socket. Cost: more heat per head than a stock one, which needs a new figure in the model.
4. **Fast feeder.** More pellets per second. A sprinter's part: thrust and fuel flow both up, economy unchanged. Cost: cooling, and a crew that can take the g.
5. **Lean feeder.** Fewer pellets per second than stock. Less thrust and less heat, so a one-pump ship can hold HALF or FULL. A part for small ships and the answer to having nothing below QUARTER.
6. **Third-feeder regulator.** Supplies three. Unlocks 3+3 thrust for a ship that can cool it and a crew that can ride it.
7. **Tuned field coils.** The no-cost rating. Either the rare prize, or given a cost of its own: narrower tolerance, so it loses more than a stock coil when worn.
8. **Long core.** More sockets. The late-game item that makes 2+4 real.
9. **A use for the MHD generator.** For instance, a better one feeds the capacitors, standing in for one capacitor's worth of heads.
