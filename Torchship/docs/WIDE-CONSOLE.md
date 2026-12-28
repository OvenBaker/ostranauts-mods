# Zhuangzi Wide Nav Console: build notes

28 December 2026, Torchship 0.25.0. A nav console with one panel, on which modules are drawn at 80% of their usual size so that more fit. Built and tested outside the game; not yet seen in play. Chips, layouts and the tray are the two-panel console's: see [its notes](TWO-PANEL-CONSOLE.md). This page is about what is new, which is the size of the modules.

The author asked for it: "What we don't have is a single panel console that is just... bigger. Zoomed out, you can fit more modules. Not Polaris. But branded as Polaris compatible."

## Figures

| | Wide | Two-panel | Stock |
|---|---|---|---|
| Panels | 1 | 2 | 1 |
| Modules drawn at | 80% | 100% | 100% |
| Module slots | 28 (7 x 4) | 32 | 20 |
| Tiles | 3 x 3 | 3 x 3 | 3 x 3 |
| Base price | 26,000 | 38,000 | |
| Mass | 560 kg | 650 kg | 500 kg |
| Power | 2.75 kW | 2.5 kW | 2.0 kW |

All approved by the author, 28 December 2026, and all in `ConsoleModel.Kinds`. The power is the author's own figure: "It powers a lot more real estate." It is sold at the supply kiosks that sell the stock Course Plot module (`Shop.NavModules`), about one restock in four (`Ordinary`), and nowhere else.

**Its maker.** It carries the game's own mark for a Zhuangzi thing, `IsZhuangzi`, in place of the stock console's `IsPolaris`. One rule in the game's data tells them apart: San Diego's Polaris trader buys only Polaris things, so not this. Every other test takes it as it takes a stock console.

## Where things are

| File | What is in it |
|---|---|
| `Torch/ConsoleModel.cs` | The figures (`Kinds`, with `drawn` and `polaris`), the size of a module drawn small (`Small`), and the rules for laying a panel out again at another size (`LayAgain`). |
| `Torch/Game/ConsoleParts.cs` | The definitions; the size in use (`Drawn`), from the setting. |
| `Torch/Game/Consoles.cs` | `Shrink`, which draws the modules small; `Place` and `Load`, which put them in their places. `Paged` is a console with panels to go between, which this is not. |
| `Torch/Tests/ConsoleTests.cs`, `Tests/ConsoleTests.cs` | The rules; the definitions against the game's data. |
| `Tests/WideRun.cs` | The console in use, on the game's own nav screen code. |

**Pictures.** Twelve files in `Torchship/res`, each 48 x 48, named as the two-panel console's are, with `Wide` for `2`, and three of its wear. The scripts that draw them are in `art/tools/console-wide`: `build.py` writes to `art/out/console-wide`, using `console.py` and `seat.py`; `worn.py`, run after it, draws the three of its wear; `check.py` checks them against `res` and the game's own pictures. They are apart from `art/tools/console` because they were drawn another way.

**Wear.** A working one fades to `ItmTsStationNavWideWorn` as it wears (packed, `...WornLoose`), and a fitted one, on or off, takes the lighting map `...Wornn` above half worn and its own again below 0.4. That is the Great Gong's rule (`Torch/Game/WornNormals.cs`), for the author's reason: "I think a lot of our wear is too similar. It's always a hole or rip." Only a broken one shows the `Dmg` pictures. `hasWorn` in `ConsoleModel.Kinds` says so; the two-panel and tandem consoles have none and still wear through to their broken pictures.

## How the modules are made smaller

A module's panel has two parts. Its root fills the whole nav panel, and its `Container`, in the root, has the module's place as shares of the root: `0.25|0|0.65|0.8`.

`Shrink` makes the root larger than the nav panel (anchors from -0.125 to 1.125 at 80%) and scales it down by the same amount about its middle. So on the screen it still covers the nav panel exactly, and:

- **a place is still a share of the nav panel.** The game's dragging, its snap to a hundredth, its test of what fits, and what it saves all go by shares of the root, so all of them agree with what is seen, with no change to any of them;
- **what is in a module is laid out as on a stock console.** A module 0.32 wide on this console has the same room inside as one 0.40 wide on a stock one, and is then drawn at 80%.

Only the modules change. The frame, the corner screws, the tray and the edge arrows are as they were.

**It is done for every console, each time one is loaded.** The game keeps the modules on the board, hidden, when the screen goes from one console to another. So the last step before the game's `LoadModules`, or ours in its place, sets every module on the board to the size this console wants. For a module that already has it nothing is touched, so a stock console that never follows a wide one runs exactly as before. Modules that other mods, and we, put on the board are there by then and are done too. One made later (a chip's own panel, a damaged one's) is done as it is made.

**The size of a module is never read from the save.** It is worked out each time from the module's usual place on a stock console (`strDefaultPos`) and the size it is drawn at, and only its lower left corner comes from the layout. So nothing can creep. A module of another mod's with no usual place is as large as it was saved.

**Nothing about the size is kept on a chip.** Moved to another console it is full size there, and the other way about.

**A usual place** is the stock one at 80% from the panel's lower left corner. Stock's modules then sit together there as they do on a stock console, with the free room along the top and the right.

## Another size

The setting `WideModuleSize` is 80, 90 or 100. The game keeps places to a hundredth of the panel. At 80 every stock size is whole hundredths (0.10, 0.15, 0.20, 0.25, 0.40 and 0.80 become 0.08, 0.12, 0.16, 0.20, 0.32 and 0.64). At 90 two are not, and are rounded up half a hundredth, so what is in them is stretched by up to 4%.

A layout is written with the size it was made at (`drawn`, in the console's `TsConsole` map). When the console is next opened and the setting is another, its modules are arranged again (`ConsoleModel.LayAgain`):

1. Each goes where it was in proportion, moved aside just enough that whatever was beside, above or below it still is.
2. Drawn smaller, there is always room for that, and nothing comes off.
3. Drawn larger, there may not be. Then the smallest of those in the way comes off, until the rest fit, and each that came off goes to the nearest free place. One with none goes to the tray, and its chip stays in the rack.

A panel with all twenty stock modules on it at 80 keeps 15 at 90 and 12 at 100. A stock console's own arrangement goes from any size to any other and back to the same places.

## Where it differs from the plan

- **The scale is on for every console, not taken off when a wide one is left.** One step in one place, so there is no way out of a wide console that could miss it.
- **90 is offered** as well as the two sizes that keep every module on the grid. Between 80 and 100 no other size does, and a size worked out from stock's each time cannot creep.
- **The part is not marked Polaris.** See above.

## What is known, and how

Read in the game's code or its files, and not run:

- Every stock module's panel, damaged ones too, has a root and a `Container` that fill what they are in, pivot in the middle, scale 1. Read from the game's own files.
- The map is drawn for a picture of its own size, off the screen, and shown on a rectangle in the module. The mouse is turned into a share of that rectangle, so the scale falls out. Its lines are drawn to that picture, not over the module.
- No nav module measures the screen. The knobs go by how far the mouse has moved.
- The PDA's nav screen has none of the console's modules and does not go through `LoadModules`.

Tested outside the game (`tools/torch-tests.sh`, `tools/torchship-tests.sh`):

- The definitions: five forms with the stock console's tiles, points, jobs, damage and power, our figures, and the shops. Every test in the game's data takes it as it takes the stock console, but for the three behind the stock console's jobs and the Polaris trader's.
- Wear: with the game's own check of damage, the fitted forms, on and off, take the worn lighting map and give it back at the right marks; packed and broken ones, and our other two consoles, never do. The pictures themselves are only checked by name.
- The sums: sizes, 400 arrangements at random between sizes, and layouts written and read 200 times.
- In use, on three sizes of screen: the game's own code loads, drags, tests, saves and switches consoles, with our hooks fitted to it. Unity's rectangles are stood in for, by its rules; the modules are a root and a `Container` with nothing working in them. All twenty stock modules are dragged on together from the tray, and each fits by the game's own test. They are the same after 60 more openings and closings. A module dropped on another or over the edge is refused. The size is changed seven times with modules in place. The screen goes between a stock, a two-panel, a tandem and a wide console 24 times, every way. A chip is moved between a wide and a stock console, both ways. A stock console gives the same rectangles, scales and layout with the hooks as without.

Not tested: anything to do with how it looks, real modules at work at the smaller size, and the real mouse.

## Known limits

- Lettering is drawn at 80% too, and may be hard to read on a small screen. That is what the setting is for.
- With the mod removed, a wide console in a save goes, and may take its chips with it, as the two-panel one does.

## To check in play

Nothing here has been seen in the game.

1. Buy one from a supply kiosk that sells the Course Plot module, and fit it in a stock console's place. Compare its picture and glow with a stock console's: on, off, damaged and packed.
2. Open it bare. Put in the usual modules, click a corner screw, and mount them. Each comes out of the tray small and stays under the mouse, and lands where it was let go.
3. Read every module at 80%. Look for lettering that is cut off, blurred or out of its box.
4. All twenty stock modules go on together. All 28 slots fit the rack window.
5. On the map: click a ship, drag, and turn the wheel. Each lands where the mouse points. The course line and the marks are where they should be.
6. Turn the knobs, press the buttons and move the sliders and the torch lever, once each. Each acts once, under the mouse.
7. Our own modules, on the same panel: Air Data, Flight Plan and Cruise. Type in the Flight Plan. The torch drive's panel has all of our controls in place.
8. Drop a module on another, and over the edge. It turns red and goes back to the tray when the tray closes.
9. Close and open the console, save and load. Every module is where it was.
10. The arrows at the edges are a stock console's: to Comms and back. There is no name plate.
11. Change crew member between this console and a stock one, both ways, then a two-panel one and a tandem. Modules are small on this one only.
12. Take a chip from this console and mount it in a stock one, and back.
13. Set `WideModuleSize` to 100, and open the console. The modules are full size, in the same order, and any with no room are in the tray. Then 90, and back to 80.
14. Let one wear, or load an old one. It looks used and not torn, the change of lighting at half worn is not a jump, and the glow still lies on its screen and lamps.
15. Damage it, repair it, switch it off and on, uninstall and refit it. Every chip and place survives.
16. The PDA's nav screen, a stock console and the ship editor are as before.
17. Turn `WideConsole` off and restart. It is not sold, and one you own still works.
