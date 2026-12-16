# Fusion torch: stock game compared with Ad Aspera R19

**16 December 2026 · Ad Aspera 0.18.17 · stock game 1.1.0.4**

Reference ship throughout: the J-SLA. 39.8 t dry, tanks for 10,432 kg of He3, two feeders.

## Where the figures come from

- **Stock**: read from the game's code (reactor, ship and nav planner) and worked out by formula. Not measured in play.
- **Ad Aspera**: the R19 model, flown as whole trips in a script (design note R19, section 4). The drive has flown in play, but these trip figures have not been checked against a played trip.
- **Prices**: your economy settings, He3 at $10.00 a kg and heavy water at $0.55 a kg. These are not stock prices.
- Stock has no fuel weight, so its ship is 39.8 t for the whole trip. Ad Aspera's ship is 85 t with full tanks and lightens as it burns.

## The short version

| | Stock | Ad Aspera R19 |
|---|---|---|
| Controls | FLOW and CYCLE sliders, any value | One lever: STANDBY, QUARTER, HALF, FULL |
| Top thrust, 2+2 | 7.40 MN (19 g on this ship) | 1.90 MN (2.3 g full, 4.9 g near empty) |
| Fuel on a plotted course | Billed by burn time, whatever the thrust | Billed by pellets fired at the chosen rate |
| Full tanks last | 13.1 hours of burning, at any thrust | 30.5 h at FULL, 2+2. Longer at lower rates |
| Exhaust speed | 20,100 km/s at full thrust, falling in step with thrust | 10,000 to 18,300 km/s, set by rate and laser heads |
| Fuel has weight | No | Yes: 45 t of the 85 t |
| Acceleration during a burn | Constant | Roughly doubles as the tanks empty |
| Cooling pumps | Heat margin only | Decide which rates the plant can hold |
| Safety switch | Caps plots at 2 g | Caps plots at 2 g and at what the cooling holds |

## Efficiency

**Stock.** On a plotted course the game counts reactant in hours. A burn uses one second of reactant per second, at any setting of the course limit. Turn the limit down and you get less push for the same fuel.

For the 2+2 that is 796 kg of He3 and 531 kg of heavy water an hour, always. What that buys:

| Course limit | Effective exhaust speed | Change in speed from full tanks |
|---|---:|---:|
| 2 g (safety on) | 2,100 km/s | 925 km/s |
| 3 g | 3,200 km/s | 1,390 km/s |
| 5 g | 5,300 km/s | 2,310 km/s |
| 19 g (lever at the top) | 20,100 km/s | 8,770 km/s |

So the only efficient stock burn is the one that kills the crew (wounds from 9 g). Fitting fewer parts does not help either: a 1+1 has half the thrust and half the burn rate, so the same fuel per km/s.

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

**Stock**

- How hard to push. More is better in every way until the crew are hurt.
- Safety on or off. On caps you at 2 g, which is also the least efficient place to be.
- Parts: feeders and lasers in pairs add thrust. Pumps add heat margin. There is no reason to fit less than the most.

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

### Stock, 2+2

Every row but the last one burns the whole tank.

| Trip | 2 g (safety on) | 3 g | 5 g | 19 g (top of lever) |
|---|---:|---:|---:|---:|
| 0.3 AU | 33.5 h | 24.5 h | 17.3 h | 8.6 h, 6,870 kg |
| 1.2 AU | 114.3 h | 78.4 h | 49.7 h | 17.9 h |
| 5 AU | 455.6 h | 305.9 h | 186.2 h | 53.9 h |

Most of each stock trip is coasting. At 1.2 AU and 2 g it burns 13 hours and coasts 101.

### Ad Aspera

| Trip, crew limit | 1+3, three pumps | 2+2, four pumps |
|---|---|---|
| 0.3 AU, 3 g | 27.4 h, 4,681 kg He3 | 27.2 h, 7,008 kg |
| 1.2 AU, 3 g | 51.0 h, 8,724 kg | 51.8 h, all, coasts 4.6 h |
| 5 AU, 3 g | 121.9 h, all | 125.5 h, all, run as 1+2 |
| 0.3 AU, 5 g | 27.4 h, 4,681 kg | 22.2 h, 7,590 kg |
| 1.2 AU, 5 g | 51.0 h, 8,724 kg | 43.9 h, all, coasts 13.4 h |
| 5 AU, 5 g | 112.7 h, all | 122.1 h, all, run as 1+2 |

Your ship as fitted before the rebuild (2+2, two pumps, safety on), 1.2 AU: 67.9 h at HALF using all the fuel, or 96.1 h at QUARTER using 79% of it. Stock with its safety on takes 114.3 h.

I have not run the other safety-on cases, or 2+2 with three pumps.

### Side by side, same crew limit

| Trip | Stock 3 g | Ad Aspera 3 g | Stock 5 g | Ad Aspera 5 g |
|---|---:|---:|---:|---:|
| 0.3 AU | 24.5 h | 27.2 h | 17.3 h | 22.2 h |
| 1.2 AU | 78.4 h | 51.0 h | 49.7 h | 43.9 h |
| 5 AU | 305.9 h | 121.9 h | 186.2 h | 112.7 h |

- Short hops are a little slower than stock and cost about half the fuel.
- Long trips are much faster, because the fuel lasts for hours of burning in place of 13.
- The stock 19 g run is gone. Nothing in Ad Aspera crosses 1.2 AU in under 40 hours.

## Fuel cost

Stock draws 0.67 kg of heavy water per kg of He3. Ad Aspera draws 3.33 kg.

| | He3 | Heavy water | Cost |
|---|---:|---:|---:|
| Stock, full tanks burned | 10,432 kg | 6,958 kg | $108,100 |
| Ad Aspera, full tanks burned | 10,432 kg | 34,773 kg | $123,400 |
| Stock, 0.3 AU at 3 g | 10,432 kg | 6,958 kg | $108,100 |
| Ad Aspera, 0.3 AU at 3 g, 1+3 | 4,681 kg | 15,603 kg | $55,400 |
| Ad Aspera, 0.3 AU at 3 g, 2+2 | 7,008 kg | 23,360 kg | $82,900 |
| Ad Aspera, 1.2 AU at 3 g, 1+3 | 8,724 kg | 29,080 kg | $103,200 |
| Ad Aspera, a day in STANDBY | 4.8 kg | 16 kg | $57 |

A stock plot can stop burning early to save fuel, at the cost of a longer coast. The stock rows above are the fastest trip at that limit, which is the whole tank whenever the trip is longer than the burn.

## Things that could change these figures

- The game's beta gives ships their real mass, fuel included. Stock acceleration there will be lower and will vary through a burn.
- The R19 rates are one tuning on one ship. Other masses and tank sizes have not had the same treatment.
- Most stock ships carry one cooling pump, which with the safety on holds them to QUARTER.
