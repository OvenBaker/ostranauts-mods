# Torchship

A fusion drive for Ostranauts that runs at four fixed firing rates and reads its performance from the parts fitted. Fuel has weight. Not yet released.

The nav console's course limiter is a lever with a scale engraved in g (marks at 1, 1.5, 2, 3, 4, 5, 6 and 8 as standard, evenly spaced; the setting `LimiterPositions` takes 2 to 10 values from 0.1 to 20 g). It moves smoothly and stays wherever it is put; between two marks the limit runs straight from one to the next, so halfway from 6 to 8 is 7 g. A course is plotted to stay within the limit it stands at, and the torch safety holds it to 2 g whatever the lever says. With the reactor off, for an RCS course, the game's own slider is shown instead. `ThrottleTopG` now only sets the continuous drive's throttle (FixedRates off) and carries limiter settings from before 0.1.6 over to the lever.

- Working notes and rulings: [ROADMAP.md](ROADMAP.md)
- The model: [docs/FUSION-PLANT-R19.md](docs/FUSION-PLANT-R19.md)
- Brief for designing new equipment: [docs/EQUIPMENT-BRIEF.md](docs/EQUIPMENT-BRIEF.md)
- Compared with the stock game and its beta: [docs/FUSION-STOCK-VS-R19.md](docs/FUSION-STOCK-VS-R19.md)

Needs the BepInEx Mod Loader. Does not need Ad Aspera Per Ostra, and works beside it from Ad Aspera 0.19.0.
