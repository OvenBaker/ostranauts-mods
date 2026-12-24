**Dated record. The exhaust speeds, the laser rule and the pump figures changed on 24 December 2026: the current ones are in [SULAIMAN-REBALANCE.md](SULAIMAN-REBALANCE.md).**

# Fusion torch: stock, beta and Ad Aspera R19

**16 December 2026 · Ad Aspera 0.18.18 · stock game 1.1.0.4 · beta of 11 December 2026**

Reference ship throughout: the J-SLA. 39.8 t dry, tanks for 10,432 kg of He3, two feeders.

## Where the figures come from

- **Stock and beta**: read from each version's code (reactor, ship and nav planner) and worked out by formula and a short script. Not measured in play.
- **Beta**: the drive is the stock one with two changes. A ship's mass now includes its fuel, and the planner allows for the ship getting lighter. Thrust, fuel billing, the 2 g safety and the heat rules are unchanged. Its ship here carries full He3 and the heavy water to match it: 57.2 t at the start, 39.8 t empty.
- **Ad Aspera**: the R19 model, flown as whole trips in a script (design note R19, section 4). The drive has flown in play, but these trip figures have not been checked against a played trip.
- **Prices**: your economy settings, He3 at $10.00 a kg and heavy water at $0.55 a kg. These are not stock prices.
- Stock has no fuel weight, so its ship is 39.8 t for the whole trip. Ad Aspera's ship is 85 t with full tanks, because its plant needs five times the heavy water.

## The short version

| | Stock 1.1.0.4 | Beta | Ad Aspera R19 |
|---|---|---|---|
| Controls | FLOW and CYCLE sliders | Same | One lever: STANDBY, QUARTER, HALF, FULL |
| Thrust, 2+2 | Up to 5.03 MN held (lever at 0.8) | Same | 1.90 MN at FULL |
| Acceleration at that thrust | 12.9 g | 9.0 g rising to 12.9 g | 2.3 g rising to 4.9 g |
| Fuel on a plotted course | By burn time, whatever the thrust | Same | By pellets fired at the chosen rate |
| Full tanks last | 13.1 hours of burning | Same | 30.5 h at FULL, longer at lower rates |
| Exhaust speed | Falls in step with thrust: 13,700 km/s at most | Same | 10,000 to 18,300 km/s, by rate and laser heads |
| Fuel has weight | No | Yes | Yes |
| Acceleration during a burn | Constant | Rises up to 44% | Roughly doubles |
| Cooling pumps | Heat margin only | Same | Decide which rates the plant can hold |
| Safety switch | Caps plots at 2 g | 2 g at the mass when plotted | 2 g, and what the cooling holds |

## Efficiency

**Stock and beta.** On a plotted course the game counts reactant in hours. A burn uses one second of reactant per second, at any setting of the course limit. Turn the limit down and you get less push for the same fuel.

For the 2+2 that is 796 kg of He3 and 531 kg of heavy water an hour, always. What that buys in stock 1.1.0.4:

| Course limit | Effective exhaust speed | Change in speed from full tanks |
|---|---:|---:|
| 2 g (safety on) | 2,100 km/s | 925 km/s |
| 3 g | 3,200 km/s | 1,390 km/s |
| 5 g | 5,300 km/s | 2,310 km/s |
| 12.9 g (lever at 0.8) | 13,700 km/s | 5,970 km/s |

The lever goes higher than 0.8, to 7.4 MN and 19 g. By the code the core then cools faster than two feeders can heat it, and the autopilot drops the course once it is 20% cold. I have not tried it in play.

So the only efficient stock burn is one that wounds the crew (from 9 g). Fitting fewer parts makes it worse: a 1+1 holds only 1.04 MN for half the fuel flow, about 40% of the 2+2's economy.

The beta is the same machine pushing a heavier ship. With the safety on, full tanks give about 1,100 km/s.

Flown by hand, FLOW sets the fuel and CYCLE sets the thrust, tied together only by core temperature. I have not worked that case through.

**Ad Aspera.** Exhaust speed belongs to the setting, not to how hard you push.

| Setting | Exhaust speed |
|---|---:|
| QUARTER, one head per feeder | 10,000 km/s |
| HALF | 11,000 km/s |
| FULL | 12,000 km/s |
| FULL, two heads per feeder | 15,600 km/s |
| FULL, three heads on one feeder | 17,400 km/s |

Per pellet the ship also puts overboard the oxygen cracked off the heavy water, which gives no push. Over everything that leaves the ship, 12,000 km/s is about 4,600 km/s. That and the fuel's own weight are why a full tank gives far less change in speed than the headline figure suggests.

At any acceleration a crew survives, Ad Aspera gets several times more out of a kilogram of He3 than stock does.

## Trade-offs the player has

**Stock and beta**

- How hard to push. More is better in every way until the crew are hurt.
- Safety on or off. On caps you at 2 g, which is also the least efficient place to be.
- Parts: feeders and lasers in pairs add thrust and economy. Pumps add heat margin. There is no reason to fit less than the most.
- Beta only: how much fuel to carry, since it now has weight.

**Ad Aspera**

- **Rate against fuel.** Higher rates burn cleaner but need more cooling. A plot flies the highest rate the limit allows and steps down as the ship lightens.
- **Feeders against heads.** A second feeder doubles thrust and fuel flow. Extra heads on a feeder raise exhaust speed, with diminishing returns, and add heat.
- **Pumps.** A setting the pumps cannot hold for the whole burn is not offered with the safety on. 2+2 needs 2.8 pumps' worth at FULL; 1+3 needs exactly 3.
- **Sprinter or hauler.** 2+2 with four pumps is the fast build. 1+3 with three pumps is the economical one. Neither can copy the other.
- **Isolation.** In STANDBY you can switch feeders and heads out, so a 2+2 can also run as 1+2 or 1+1.
- **Fuel load.** Fuel is weight. A half-filled ship accelerates harder and can run out sooner.
- **Crew.** A crew that takes 5 g makes the fast build worth fitting. A 3 g crew is better served by the economical one.
- **Safety off.** Any rate, any plot. You may overheat the core or run a burn the crew will not survive.
- **Keeping it lit.** STANDBY costs 4.8 kg of He3 and 16 kg of heavy water a day.

## Transit times and fuel

Flip and burn to rest, from rest, on full tanks. Coasting is included where the tanks cannot cover the whole distance.

### Stock 1.1.0.4, 2+2

Every entry burns the whole tank unless it says otherwise.

| Trip | 2 g (safety on) | 3 g | 5 g | 12.9 g (lever at 0.8) |
|---|---:|---:|---:|---:|
| 0.3 AU | 33.5 h | 24.5 h | 17.3 h | 10.5 h, 8,330 kg |
| 1.2 AU | 114.3 h | 78.4 h | 49.7 h | 23.3 h |
| 5 AU | 455.6 h | 305.9 h | 186.2 h | 76.2 h |

Most of each stock trip is coasting. At 1.2 AU and 2 g it burns 13 hours and coasts 101.

### Beta, 2+2

Thrust is fixed for the trip, so acceleration climbs as the tanks empty. The 3 g and 5 g columns are set so that the peak, at the end, is 3 g or 5 g.

| Trip | Safety on (2.0 g rising to 2.9 g) | Peak 3 g | Peak 5 g | Lever at 0.8 (9.0 g rising to 12.9 g) |
|---|---:|---:|---:|---:|
| 0.3 AU | 29.2 h | 28.2 h | 19.6 h | 11.6 h, 9,260 kg |
| 1.2 AU | 97.0 h | 93.2 h | 58.5 h | 26.7 h |
| 5 AU | 383.2 h | 367.4 h | 223.1 h | 90.5 h |

With the safety on the beta is quicker than stock, because the 2 g cap is taken at the heavy start and the ship then runs past it. At a true crew limit it is slower, because the same thrust pushes more mass.

### Ad Aspera

| Trip, crew limit | 1+3, three pumps | 2+2, four pumps |
|---|---|---|
| 0.3 AU, 3 g | 27.4 h, 4,681 kg He3 | 27.2 h, 7,008 kg |
| 1.2 AU, 3 g | 51.0 h, 8,724 kg | 51.8 h, all, coasts 4.6 h |
| 5 AU, 3 g | 121.9 h, all | 125.5 h, all, run as 1+2 |
| 0.3 AU, 5 g | 27.4 h, 4,681 kg | 22.2 h, 7,590 kg |
| 1.2 AU, 5 g | 51.0 h, 8,724 kg | 43.9 h, all, coasts 13.4 h |
| 5 AU, 5 g | 112.7 h, all | 122.1 h, all, run as 1+2 |

Your ship as fitted before the rebuild (2+2, two pumps, safety on), 1.2 AU: 67.9 h at HALF using all the fuel, or 96.1 h at QUARTER using 79% of it. Stock with its safety on takes 114.3 h, the beta 97.0 h.

I have not run the other safety-on cases, or 2+2 with three pumps.

### Side by side, same crew limit

| Trip | Stock 3 g | Beta 3 g | Ad Aspera 3 g | Stock 5 g | Beta 5 g | Ad Aspera 5 g |
|---|---:|---:|---:|---:|---:|---:|
| 0.3 AU | 24.5 h | 28.2 h | 27.2 h | 17.3 h | 19.6 h | 22.2 h |
| 1.2 AU | 78.4 h | 93.2 h | 51.0 h | 49.7 h | 58.5 h | 43.9 h |
| 5 AU | 305.9 h | 367.4 h | 121.9 h | 186.2 h | 223.1 h | 112.7 h |

- Short hops take about as long as in stock or the beta and cost about half the fuel.
- Long trips are much faster, because the fuel lasts for 30 hours of burning or more in place of 13.
- The stock 12.9 g run is gone. Nothing in Ad Aspera crosses 1.2 AU in under 40 hours; stock does it in 23 and the beta in 27, with a crew that will not enjoy it.

## Fuel cost

Stock and the beta draw 0.67 kg of heavy water per kg of He3. Ad Aspera draws 3.33 kg.

| | He3 | Heavy water | Cost |
|---|---:|---:|---:|
| Stock or beta, full tanks burned | 10,432 kg | 6,958 kg | $108,100 |
| Ad Aspera, full tanks burned | 10,432 kg | 34,773 kg | $123,400 |
| Stock or beta, 0.3 AU at 3 g | 10,432 kg | 6,958 kg | $108,100 |
| Ad Aspera, 0.3 AU at 3 g, 1+3 | 4,681 kg | 15,603 kg | $55,400 |
| Ad Aspera, 0.3 AU at 3 g, 2+2 | 7,008 kg | 23,360 kg | $82,900 |
| Ad Aspera, 1.2 AU at 3 g, 1+3 | 8,724 kg | 29,080 kg | $103,200 |
| Ad Aspera, a day in STANDBY | 4.8 kg | 16 kg | $57 |

A stock or beta plot can stop burning early to save fuel, at the cost of a longer coast. The stock rows above are the fastest trip at that limit, which is the whole tank whenever the trip is longer than the burn.

## Things that could change these figures

- The beta figures assume heavy water bought to match the He3. A ship with its heavy water tank brimmed is heavier and slower.
- The beta is still changing. These are from the build of 11 December 2026.
- The R19 rates are one tuning on one ship. Other masses and tank sizes have not had the same treatment.
- Most stock ships carry one cooling pump, which with the safety on holds them to QUARTER.
