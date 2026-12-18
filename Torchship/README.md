# Torchship

A fusion drive for Ostranauts that runs at four fixed firing rates and reads its performance from the parts fitted. Fuel has weight. Not yet released.

Version 0.1.10, for game version 1.1.0.7 (also runs on 1.1.0.4).

The nav console's course limiter is a lever with a scale engraved in g (marks at 1, 1.5, 2, 3, 4, 5, 6 and 8 as standard, evenly spaced; the setting `LimiterPositions` takes 2 to 10 values from 0.1 to 20 g). It moves smoothly and stays wherever it is put; between two marks the limit runs straight from one to the next, so halfway from 6 to 8 is 7 g. A course is plotted to stay within the limit it stands at, and the torch safety holds it to 2 g whatever the lever says. With the reactor off, for an RCS course, the game's own slider is shown instead. `ThrottleTopG` now only sets the continuous drive's throttle (FixedRates off) and carries limiter settings from before 0.1.6 over to the lever.

## What a pilot gives you

A ship with a qualified pilot at the nav console (someone with Spaceship Operations working the console, the game's own test) gets two things on a torch course. Without one, the console and its plots are as they always were.

- **Entry points.** Every station that sits inside a planet's air (the Venus aerostats, the Mars ground stations) gets a second target on the nav map: a small diamond straight above it, 50 km over the top of the planet's air data, turning with the planet so it stays overhead. It is named after the station, such as `VNCA ENTRY`. Plot to it and the course ends there, at rest above the station, ready to drop in under gravity instead of arriving at torch speed. Where the entry point lies within a station's no-wake zone (Mars's are 258 km above their stations) the course ends far enough above it to stay clear: 3,700 km from Mars's centre.
- **Courses that go round things.** A torch course that would pass too close to a planet, moon or the Sun is plotted round it, as one continuous flight: the ship never stops on the way. Too close means inside the body's solid radius or the top of its air, whichever is higher, plus 10%, or 0.2 AU from the Sun. The course bends by real burns across the ship's motion at the same limit as every other burn, slows before swinging round a planet if it must, and the fuel, time and peak acceleration shown are those of the longer course. A course may start or end closer than that (leaving orbit, arriving at an entry point), but only from more or less overhead: within 60 degrees of the start or end, seen from the body's centre, the course may come down to just under that point's own height, never into the air for a point above it; everywhere else the full keep-out applies, so it never skims round the planet low. Every course plotted with a pilot (on Engage and on every replot too) is checked as the game will fly it, waypoint to waypoint, with each body where it will be at that moment; in any air the game's drag on the crew is added to the thrust and must stay within the torch safety's 2 g (the course limiter's setting with safeties off). If no way round can be found, or the course fails that check, no course is plotted.

The settings are in the `Pilot` section: `EntryPoints`, `EntryHeightKm`, `AvoidBodies`, `KeepOutMargin`, `SunKeepOutAU`.

- Working notes and rulings: [ROADMAP.md](ROADMAP.md)
- The model: [docs/FUSION-PLANT-R19.md](docs/FUSION-PLANT-R19.md)
- Brief for designing new equipment: [docs/EQUIPMENT-BRIEF.md](docs/EQUIPMENT-BRIEF.md)
- Compared with the stock game and its beta: [docs/FUSION-STOCK-VS-R19.md](docs/FUSION-STOCK-VS-R19.md)

Needs the BepInEx Mod Loader. Does not need Ad Aspera Per Ostra, and works beside it from Ad Aspera 0.19.0.
