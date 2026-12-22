# Two-panel nav console: build notes

22 December 2026, Torchship 0.9.0. What was built from [the brief](TWO-PANEL-CONSOLE-BRIEF.md), and where it differs. Not yet seen in play.

## Where things are

| File | What is in it |
|---|---|
| `Torch/ConsoleModel.cs` | The figures (`Kinds`: panels, rack, price, mass, power, shop stock, name, description), the rules for which chip is on which panel, the order of the panels, and their names. No game types. |
| `Torch/Game/ConsoleParts.cs` | The definitions, copied from the stock console's five forms; the three stock job tests changed to refuse ours; the shop (`Shop`). |
| `Torch/Game/Consoles.cs` | Loading and saving a panel, the screen switch, waking modules, the name plate, and the patches. |
| `Torch/Game/OutOfView.cs` | What some modules go on doing on a panel out of view. |
| `Torch/Game/NavPanels.cs` | What other mods may ask. |
| `Torch/Tests/ConsoleTests.cs`, `Tests/ConsoleTests.cs` | The rules, with two panels and with three; the definitions against the game's data. |

**Another number of panels** is one more line in `ConsoleModel.Kinds`. Nothing else counts panels. A console on another footprint would need its own item definition as well: the footprint is the stock console's.

**Pictures.** Nine files in `Torchship/res`, each 48 x 48: `ItmTsStationNav2`, `...Loose`, `...Dmg` and `...DmgLoose`, the lighting map of each (the same name with an `n` on the end), and the glow, `ItmLitTsStationNav2`. To change one, swap the file; nothing else needs to know. To try one without a build, put it in `BepInEx/plugins/Torchship`. The scripts that draw them are in `art/tools/console` (`build.py` writes to `art/out/console`, `check.py` checks what is there). A form without its picture has the stock console's.

**The glow** is a light, `TsStationNav2`, copied from the stock `StationNav01` with our picture in it, and it takes that light's place on the one form that has it, the console switched on. `NavNotification` stays. The glow lines up with our picture of the console only, so if either is missing the console keeps the stock light. The game loads a light's picture through `DataHandler.LoadPNG`, as it does a part's, and the mod answers there.

## What is kept, and where

All in property maps, which the game saves with the item and carries through every change of form.

- **On the console:** a layout for each panel (`NavModConfig` for panel 1, the game's own; `TsNavModConfig2` for panel 2, and so on) and the panels' names (`TsConsole`).
- **On the chip:** `TsPanel`, which holds the console it was mounted in and the panel. It means nothing in any other console.

When a console is opened, a chip is on a panel only if it says so and that panel has a place for its kind. A place whose chip has gone is given up. Everything else is loose.

## Changing panel

The panels stand in a line with the game's Comms screen: ... panel 3, panel 2, panel 1, Comms (`ConsoleModel.Step`). Opening the console, or switching to it from another as you change crew member, starts on panel 1. The panel in view is not saved.

`CrewSim.SwitchUI` is the game's one way from screen to screen. A prefix takes the steps from panel to panel and leaves the rest to the game. A postfix on `CrewSim.SetUIArrows` sets the edge arrows that lead to a panel, and Comms' arrow back. Everything that calls `SwitchUI`:

| Caller | On our console |
|---|---|
| Left and right edge buttons (`btnCPLeft`, `btnCPRight`) and their keys (`CommandUIPanelLeft`, `CommandUIPanelRight`) | A step along the line. Right from panel 1 is the game's own switch to Comms. Left on the last panel does nothing. |
| `btnDockArrow` on the nav screen | Straight to Comms from any panel (`Consoles.ToComms`). The game keeps this button switched off. |
| `MFDComms`, the comms screen's switch back; left button and key on Comms | The game's own switch, to panel 1. If Comms was reached from another panel, panel 1 is put in view first, while the nav screen is still out of sight. |
| Top and bottom buttons and keys | The game's own. The console has nothing there. |
| `GUIChargenBody`, in character creation | Not a console. The game's own. |

Another mod that calls `SwitchUI` to the right steps like the arrow does.

A step hides every module, clears `_navMods` and calls the game's `LoadModules`, so other mods' steps before and after that method still run. Ours is the last step before it and replaces it for our consoles only. There is no step while the edit tray is open, or when the game's own test (`IGUIHarness.GoDir`) would not let the screen move.

Waking uses the module's own `Start`, as the edit tray does, but for these:

- **Course Plot**: `Start` would drop the plotted course. Its engage switch is set from what the autopilot is doing, without pressing it.
- **Torch drive panel, transponder, mooring controls**: `Start` works their switches or adds a second listener. They are marked awake, and read their settings from the ship.
- **Reserves**: its battery list is emptied first, or it would fill twice.
- **Fire indicators**: these stop hearing the guns for good the first time they are hidden, so they are joined up again.

## Modules out of view

A hidden module hears nothing from the game. Most only draw, or act when pressed. Four do something for the ship by themselves, and `OutOfView` does it for them while they are mounted on a panel out of view (`ConsoleModel.Working`). Loose, damaged or absent, they do nothing, as on a stock console. If a chip of the same kind is on the panel in view, that one does the work.

| Module | What it does for the ship | Out of view |
|---|---|---|
| Course Plot | Gives up the course when you thrust by hand or move the torch lever; says when the autopilot was aborted; keeps the console's `chkEngage` entry in step with the autopilot | Kept. The module's own switch is worked, so the game takes the autopilot off and logs it. |
| Mooring controls | Release the moorings when you thrust | Kept, through the module's own method. Its red lamp does not flash. |
| Weapons | Aims, fires weapons on automatic, and answers the fire group keys, all in its `Update` | Kept: its own `Update` is run. |
| Torch drive | Says why the torch was cut (no-wake zone, cycle safety off); sets the course limit that goes with the torch safety | Kept. |
| Transponder | Sets the ship's transponder again as it starts, and retries once a second | Not kept. The ship holds its own transponder state. |
| Target data, Reserves | Note figures that only the tutorials and each other's colours use | Not kept. |
| Engine mode, control toggle | Read and set the console's own entries when used | Nothing to lose. |
| Warnings, fire indicators, time and zoom, display controls, Duhrt, flight dynamics, sensors, diagnostics, map, controls | Draw, or act when pressed | Nothing to lose. |

**Taking the controls.** The game turns the console's `chkEngage` entry off when you thrust by hand, and the torch lever does the same; Course Plot acts on the change. The entry can be an old one, so only a change from on to off seen while the console is open, with the course being flown, ends a course (`HiddenCourse`). The first look after opening or changing panel only puts the entry right.

**A hidden module that has never been shown** is made and kept hidden, as the game does with the tray's. It has no console yet, so it is lent one for the moment it acts. Nothing that needs a timer is called on it.

## The names

`TsConsole`, a property map on the console, holds `name1`, `name2` and so on; a panel without one is "Panel 1", "Panel 2". `ConsoleModel.Clean` takes out what a label would read as a tag or a code (`<`, `>`, `\`) and anything that does not print. The save itself takes any text.

The plate (`NamePlate`) is a `TMP_InputField`, the text field the game uses, and works only while the edit tray is open. It holds the keyboard (`CrewSim.Typing`) only while it has the focus. That is checked every frame, and it lets go when the plate is switched off or destroyed, however the screen closes.

## For other mods

`Torchship.NavPanels`: `InView("NavModMap")`, `Panel`, `Count`, `Name(panel)`, and `Changes`, a number that goes up on a change of panel, a rearrangement, a new name, or another console. All of it answers for a stock console too.

## Where it differs from the brief

- **The screen switch replaces the flip key**, with names for the panels, and the console opens on panel 1. The author's ruling; it is quoted in the brief.
- **It draws 1.25 times the stock power**, 2.5 kW. The author asked for slightly more; the lead set the figure. It is `power` in `Kinds`, a multiple of the stock entry. Ad Aspera takes a console's heat from its power entry, so that follows.
- **The chip's mark is not cleared as it leaves the rack.** It names its console, so it means nothing elsewhere. This needs no hook on the game's containers. Put back before the console is next opened, the chip is where it was, as on a stock console.
- **The console has no blank `NavModConfig` entries**; it has no `NavModConfig` until it is first opened.
- **Damaged chips in the tray.** The game's tray always drags out a module's undamaged panel. A stock console hides this, since it mounts chips by itself. On ours a damaged chip brings its own panel.
- **The glow** was not in the brief; the lead added it.
- **Signals has no hook on the warnings module**, as the brief says it has. Neither it nor Logbook needed a change.

## Known limits

What a module out of view would have drawn is not drawn: no lamp or gauge of its own. What is lost for the ship is in the table above, and it is nothing a stock player relies on. A module of another mod's own that acts for the ship while hidden has to see to it itself; `NavPanels.InView` tells it.
