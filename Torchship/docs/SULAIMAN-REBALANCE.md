# Sulaiman reactor: the rebalance of 24 December 2026

Torchship 0.13.1. The current figures for the fixed-rate plant. The older design notes (R18, R19) keep the figures of their day.

Checked by the tests outside the game (`tools/torch-tests.sh`) unless it says otherwise. None of it has been played.

## The author's rulings

1. **Exhaust speed at FULL with one laser head to a feeder is 14,400 km/s** (was 12,000). QUARTER and HALF rise by the same fifth, to 12,000 and 13,200. Fuel rate and base heat do not change.
2. **A second head on a feeder releases a quarter more energy, for a quarter more heat.** Exhaust speed rises with the square root of the energy, so by 11.8%. Heat rises by 0.35 of a pump for each feeder at FULL (was 0.80). Between one head and two, energy and heat rise in proportion.
3. **No feeder takes a third head.** It adds nothing and stays dark. A 1+3 or 1+4 flies as a 1+2. One head with a higher ignition rating counts up to the same limit of 2.

Not in this change: a 4+4 plant, faster cycling, fuel prices, other reactors.

## The figures

Builds are feeders + heads, all stock parts. Pumps are stock cryo pumps needed to hold the rate.

| Build | Thrust, MN: QUARTER / HALF / FULL | Exhaust, km/s: QUARTER / HALF / FULL | He3 at FULL, kg/h | Pumps: QUARTER / HALF / FULL |
|---|---|---|---:|---|
| 1+1 | 0.238 / 0.523 / 1.140 | 12,000 / 13,200 / 14,400 | 171 | 0.35 / 0.70 / 1.40 |
| 1+2, 1+3, 1+4 | 0.266 / 0.584 / 1.275 | 13,416 / 14,758 / 16,100 | 171 | 0.44 / 0.88 / 1.75 |
| 2+2 | 0.475 / 1.045 / 2.280 | 12,000 / 13,200 / 14,400 | 342 | 0.70 / 1.40 / 2.80 |
| 2+3 | 0.504 / 1.108 / 2.418 | 12,728 / 14,001 / 15,274 | 342 | 0.79 / 1.58 / 3.15 |
| 2+4 | 0.531 / 1.168 / 2.549 | 13,416 / 14,758 / 16,100 | 342 | 0.88 / 1.75 / 3.50 |
| 3+3 | 0.713 / 1.568 / 3.420 | 12,000 / 13,200 / 14,400 | 513 | 1.05 / 2.10 / 4.20 |

HALF burns half of FULL's fuel, QUARTER a quarter. Heavy water is 10 kg for every 3 kg of helium-3.

## What it does to the stock ships

Counted from the ship files of 1.1.0.13. Every stock ship has one head to a feeder, so its heat has not changed, and none holds a rate on its pumps that it did not hold before, or the reverse.

- **FULL:** only the CR-53b (1+1, four pumps).
- **HALF:** the Myna and Edelweiss (1+1, one pump) and the Pequods (2+2, two pumps).
- **QUARTER:** the other 2+2 ships, with one pump each.
- **The Halberd and RF-72m** (3+3, one pump) are 5% over at QUARTER, as before.

The 2 g safety is where it shows. More thrust means a rate passes 2 g at a greater mass:

| Build | HALF is within 2 g above | FULL is within 2 g above |
|---|---|---|
| 1+1 | 26.6 t (was 22.2) | 58.1 t (was 48.4) |
| 2+2 | 53.3 t (was 44.4) | 116 t (was 96.9) |
| 3+3 | 79.9 t (was 66.6) | 174 t (was 145) |

So a CR-53b with full tanks (57 t) and the safety on now flies at HALF and about 0.9 g, where it flew at FULL and 1.7 g until it was down to 48 t. With the safety off it has FULL at 2.1 g, up to 3.0 g empty. QUARTER is never stepped down from, so light ships pass 2 g on it a little sooner.

## Two faults fixed

- **Speed change left aboard.** `Ship.DeltaVRemainingFusion` counted all the fuel at FULL's exhaust speed. It now counts what a course at the limiter's present setting would get out of the tanks, stepping down on the way (`TorchCourse.DeltaVAboard`). On a fuelled 2+2 of 85 t under 3 g that is 3,896 km/s, not 4,204. No screen in the game, from 1.1.0.4 to 1.1.0.13, asks for this figure, and neither do our other mods, so nothing on screen changes.
- **Courses the drive did not plot itself** (no cooling pump, or a plot that failed) were charged at FULL's exhaust speed. They are now charged as the planner charges its own: at each mass, the exhaust speed of the rate the plant would run at (`TorchCourse.HeldStretch`). The planner had the same fault in one place, the part of a plot past empty tanks, and that is fixed too. Flying by hand was right already.

The fuel split and the exhaust speed at FULL now have one source, the pellet and speeds in `PlantConfig`. The continuous drive takes both from there.

## Courses already plotted

A saved course is a list of positions, speeds and fuel levels, and the ship follows it as written (read in code). After the update it flies at the old thrust and is charged the fuel it was plotted with. The helium rate those levels are counted in has not changed on the fixed-rate drive. On the continuous drive it has, so the first reading after a reload now converts between the two; before, it would have charged fuel that was never burned. Plot again for the new thrust.

## Play test

1. Load a save with a course already running. It should carry on, with no jump in the fuel hours.
2. Open the reactor's engineering screen, set the trial to 2 feeders, 2 lasers, 4 pumps, FULL: 2.28 MN, 14,400 km/s, 342 kg/h, cooling 70%.
3. Turn lasers to 4: 2.55 MN, 16,100 km/s, cooling 87 or 88%.
4. Set 1 feeder and 3 lasers: 1.27 MN (1.275), the third head dark on CYCLE and ORDER.
5. Fly by hand at FULL with the safety off, and compare the g with thrust over mass.
6. Plot a course at 3 g with the safety off. The peak should read about 3 g and the ship should step down on the way.
7. Plot a course too long for the tanks: the fuel hours show red, and the trip still plots.
8. Fly one plotted course to its end and compare the fuel left with the plot.
