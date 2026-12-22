# Two-panel nav console: build notes

22 December 2026, Torchship 0.9.0. What was built from [the brief](TWO-PANEL-CONSOLE-BRIEF.md), and where it differs. Not yet seen in play.

## Where things are

| File | What is in it |
|---|---|
| `Torch/ConsoleModel.cs` | The figures (`Kinds`: panels, rack, price, mass, shop stock, name, description) and the rules for which chip is on which panel. No game types. |
| `Torch/Game/ConsoleParts.cs` | The definitions, copied from the stock console's five forms; the three stock job tests changed to refuse ours; the shop (`Shop`). |
| `Torch/Game/Consoles.cs` | Loading and saving a panel, the flip, waking modules, the flip key, and the patches. |
| `Torch/Game/NavPanels.cs` | What other mods may ask. |
| `Torch/Tests/ConsoleTests.cs`, `Tests/ConsoleTests.cs` | The rules, with two panels and with three; the definitions against the game's data. |

**Another number of panels** is one more line in `ConsoleModel.Kinds`. Nothing else counts panels. A console on another footprint would need its own item definition as well: the footprint is the stock console's.

**Pictures.** Nine files in `Torchship/res`, each 48 x 48: `ItmTsStationNav2`, `...Loose`, `...Dmg` and `...DmgLoose`, the lighting map of each (the same name with an `n` on the end), and the glow, `ItmLitTsStationNav2`. To change one, swap the file; nothing else needs to know. To try one without a build, put it in `BepInEx/plugins/Torchship`. The scripts that draw them are in `art/tools/console` (`build.py` writes to `art/out/console`, `check.py` checks what is there). A form without its picture has the stock console's.

**The glow** is a light, `TsStationNav2`, copied from the stock `StationNav01` with our picture in it, and it takes that light's place on the one form that has it, the console switched on. `NavNotification` stays. The glow lines up with our picture of the console only, so if either is missing the console keeps the stock light. The game loads a light's picture through `DataHandler.LoadPNG`, as it does a part's, and the mod answers there.

## What is kept, and where

All in property maps, which the game saves with the item and carries through every change of form.

- **On the console:** a layout for each panel (`NavModConfig` for panel 1, the game's own; `TsNavModConfig2` for panel 2, and so on) and the panel in view (`TsConsole`).
- **On the chip:** `TsPanel`, which holds the console it was mounted in and the panel. It means nothing in any other console.

When a console is opened, a chip is on a panel only if it says so and that panel has a place for its kind. A place whose chip has gone is given up. Everything else is loose.

## The flip

It hides every module, clears `_navMods` and calls the game's `LoadModules`, so other mods' steps before and after that method still run. Ours is the last step before it and replaces it for our consoles only.

Waking uses the module's own `Start`, as the edit tray does, but for these:

- **Course Plot**: `Start` would drop the plotted course. Its engage switch is set from what the autopilot is doing, without pressing it.
- **Torch drive panel, transponder, mooring controls**: `Start` works their switches or adds a second listener. They are marked awake, and read their settings from the ship.
- **Reserves**: its battery list is emptied first, or it would fill twice.
- **Fire indicators**: these stop hearing the guns for good the first time they are hidden, so they are joined up again.

## For other mods

`Torchship.NavPanels`: `InView("NavModMap")`, `Panel`, `Count`, and `Changes`, a number that goes up on a flip, a rearrangement, or another console. All of it answers for a stock console too.

## Where it differs from the brief

- **The chip's mark is not cleared as it leaves the rack.** It names its console, so it means nothing elsewhere. This needs no hook on the game's containers. Put back before the console is next opened, the chip is where it was, as on a stock console.
- **The console has no blank `NavModConfig` entries**; it has no `NavModConfig` until it is first opened.
- **Damaged chips in the tray.** The game's tray always drags out a module's undamaged panel. A stock console hides this, since it mounts chips by itself. On ours a damaged chip brings its own panel.
- **The glow** was not in the brief; the lead added it.
- **Signals has no hook on the warnings module**, as the brief says it has. Neither it nor Logbook needed a change.

## Known limits

A module that is out of view does what a stock console does without that chip. Course Plot does not notice the throttle being taken, and the mooring controls do not let go when you thrust.
