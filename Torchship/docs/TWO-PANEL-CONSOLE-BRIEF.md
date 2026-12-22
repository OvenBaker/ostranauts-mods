# Two-panel nav console: brief

22 December 2026. For whoever builds it in Torchship. Nothing here is built yet.

**Changed since by the author** (22 December 2026). These replace what the brief says; the passages are marked below.

- **Changing panel.** "Switching panels can be done with the normal screen switch you use to get to comms. You just cycle through them left / right. Just need a way to label them." And: "You start on the panel closest to comms. Then you got right to comms or left towards the added panels." So there is no flip key and no lamps, the console opens on panel 1, and each panel has a name the player can set.
- **Power.** "Slightly more power draw for the 2 panel version, notably more (2x) for tandem. It's still an upgrade." The two-panel console draws 1.25 times stock (the lead's figure).

Facts about the game marked *(code)* were read in the 1.1.0.13 code or data; none has been watched in play. Anything marked **proposal** is not the author's ruling and can be changed. The rest is what the author asked for.

## What it is

A second kind of nav console with two panels, for Torchship. You sit at one station and flip between panel 1 and panel 2. You see one at a time.

The author flies with two consoles today, one laid out for torch burns and one for docking with asteroids. This puts both layouts in one station.

**It must stay an awkward trade-off.** Modules are physical chips screwed to a panel. The game is in choosing what you mount, what you leave off, and what you have to flip or walk to reach. Do not add conveniences that dodge that.

## Rules

1. **One chip, one place.** A chip is mounted on panel 1, on panel 2, or loose in the rack. To have the map on both panels you need two map chips.
2. **Each panel is a full stock-sized board**, and holds at most one chip of each kind.
3. **Only the panel in view shows.** Flipping changes what you see and nothing else. A torch burn, course, station-keeping, held thrust or running plan carries on.
4. **Stock consoles do not change.** One panel, 20 slots, a second chip of a kind still ignored.
5. **The rack holds 32 chips** (8 x 4; stock is 5 x 4). A working panel needs 14 to 16, so two need 28 to 32. The rack should not be the limit; panel space should.
6. **It comes bare.** Chips are easy to get: salvaged consoles come with a mostly full set. Two stripped consoles nearly fill it.

## What the player does

- **Buy or find** the console, fit it like a stock one, put chips in through its inventory.
- **Mount chips** the stock way: click a corner screw, drag from the tray. The tray shows loose chips only, never those on the other panel. To move a chip across: take it off, close, flip, open, fit it.
- **Flip** with a key on the console's frame, marked 1 and 2, with the one in view lit. It does nothing while the edit tray is open. *(Changed: the game's screen switch, see the top.)*
- The console opens on the panel it was left on. Both layouts and that choice are in the save. *(Changed: it opens on panel 1. The layouts and names are in the save.)*

**Proposals**

- New chips go in the tray and wait to be mounted, on either panel. A stock console mounts a chip by itself at its usual place; here that would choose the panel for the player.
- *(Changed: no flip key.)* The flip key goes on the frame's top edge, beside the small edit legend at the top left. The board has no spare room: a full set covers it.
- No keyboard shortcut to flip in the first version. *(Changed: the game's screen switch keys work.)*

## The console

| | Stock | Two-panel |
|---|---|---|
| Rack | 5 x 4, 20 chips | 8 x 4, 32 chips |
| Floor space | 3 x 3 tiles | the same (**proposal**) |
| Base price | 16,880 | 38,000 (**proposal**): a little over two stock consoles, since it saves the second station |
| Mass | 500 kg | 650 kg (**proposal**) |
| Comes with | varies | no chips |
| Sold by | San Diego's Polaris trader always, K-Leg's fixer sometimes; damaged ones at the Flotilla broker | the Polaris trader, one or two at a time (**proposal**) |

Power draw, damage and jobs as stock. *(Changed: 1.25 times the stock power.)* Not placed on any ship; the refits keep their own consoles for now.

## How the game does it now *(code)*

All in `GUIOrbitDraw` unless noted.

- `LoadModules` walks the chips in the rack, undamaged first. It keys them by panel name (`_navMods`), so **a second chip of a kind is skipped**.
- The layout is one map on the console, `NavModConfig`: module name to a rectangle, blank for not mounted. A damaged chip uses the same entry under its undamaged name. `SaveModules` writes it when the edit tray closes.
- `EditMenu.Init` fills the tray with every chip in `_navMods` whose panel is not showing. `EditMenu.DoesModFit` checks only panels that are showing, which is right for us as it is.
- The console's working settings (throttle, map zoom, target and so on) are in its `Panel A` map, shared by every module. The two panels therefore agree without any work.

## Building it

**One panel object for each kind is enough.** Two of a kind are never in view together, so do not make two copies of a module's panel. On a flip, put the module at the other panel's rectangle. The chip count is what enforces rule 1. This also keeps the map and controls safe: they are built into the console, and the game finds them there by name (`NavModControls/Container/...`).

1. **The item.** Make it from the stock console's own data as Torchship's other equipment is made (`Equipment.cs`, `CopyJobs`). Stock has five forms: on, off, loose, damaged, damaged and loose.
   - Keep the condition `IsNavStation`. Alarms, the PDA link, ship damage and the ship's own checks all go by it.
   - Give it a mark of its own as well, and make the stock jobs refuse that mark. The stock tests (`TIsStationNavInstalled` and its relatives) ask only for `IsNavStation`, so without this a stock job could take ours and hand back a stock console.
   - Give its `NavModConfig` blank entries. The stock one has a place for every module.
2. **Which panel a chip is on.** Keep it on the chip, not only on the console, so that with one good and one damaged map it is certain which is where. Conditions and property maps are carried over when an item changes form, as when it is damaged *(code, `CondOwner` near line 7656)*; check that for chips in a rack.
   - Clear it when the chip leaves the rack.
   - If two chips ever claim the same place, keep the undamaged one and put the other in the tray. Never lose or duplicate a chip.
3. **Layouts.** Keep panel 1 in `NavModConfig` and panel 2 in a map of the same shape under our own name, with the panel in view beside it. Then only the loading, the tray and the saving need to know which panel is showing.
4. **The flip.** Hide what is showing, set `_navMods` to the other panel's chips, place them and wake them.
   - `EnableMod` alone is not enough: a hidden module is marked disabled and then ignores screen updates. The stock edit tray wakes modules by running their `Start` again when it closes. Use that same path.
   - `EnableMod` adds a listener each time and `DisableMod` removes it. Keep them in pairs, or a module will answer twice.
   - Waking a module must not press anything. Check these first: Course Plot (its engage switch), the torch drive panel (its safeties and sliders), engine mode (the throttle) and the display controls.
5. **Other ways in.** Two consoles on one ship switch in place (`CrewSwitch`); the PDA's nav screen shows every module and must stay as it is; the ship editor fills the console with a full set and destroys it on closing.
6. **Our own mods.** These look for modules on the open console and must cope with one that is hidden or absent: Torchship's `TorchControls`, `TorchDrive`, `TorchLimiter`, `TorchTrace` and `Pilot`; Logbook's nav fixes; the Signals hook on the warnings module.

Put it behind its own setting, on by default. Off: not sold, and consoles already in a save keep working.

## Art

Generated by the author through Codex; not drawn in code.

- **Console sprite**, 48 x 48, sitting beside stock `ItmStationNav01`: the same seat, footprint and palette, with a second display frame so that it reads as the bigger console at a glance. Four pictures (normal, loose, damaged, damaged loose), each with its lighting map, as stock has.
- **Flip key**: use the game's own small key and lamp. No new art. *(Changed: no flip key.)*

Until the art exists it can wear the stock console's pictures.

## What Flight Plan needs from it

Flight Plan is the module on the `flight-plan` branch that flies a written list of steps. It comes back to this once the console works. The planned path will show only on a map mounted on the same panel as the Flight Plan chip, so please provide, as something public and small:

- whether a given kind of module is on the panel in view, for the open console;
- a signal, or a cheap check, that the panel has been flipped.

`Torchship.TorchLever` on that branch shows the style. Flight Plan also puts its panel in place just before `LoadModules` runs, so please keep going through that method, or say what replaces it.

## Checks

**Outside the game**

- Chips to panels: one of a kind; two of a kind; three; one damaged of two; the mounted one taken out or sold.
- A layout saved and loaded, for both panels and the one in view.
- 32 chips in the rack, and none lost when the console is damaged, repaired, switched off, uninstalled and fitted again.
- Every stock job leaves ours alone, and each of ours returns ours.
- A stock console behaves as before, a second chip of a kind included.

**In play, by the author**

- Flip in the middle of a torch burn, a plotted course and station-keeping. Nothing should change but the view.
- Flip back and forth twenty times, then press each control once. Each should act once.
- Whether the flip key is easy to find and the 32-slot rack fits its window.
- Save on panel 2, load, sit down.

## For the author to decide

1. **Flying by keyboard.** In the stock game the thruster keys work whether or not the RCS controls module is mounted *(code: they are gated by the console's mode, not by the module)*. So leaving the controls off a panel costs you the buttons but not the ability. Suggested: leave it, since RCS behaviour is left alone unless you raise it.
2. **Same floor space as a stock console, or bigger?** Suggested: the same, so it can replace one in a small cockpit.
3. **Price**, 38,000 suggested.

## Removing the mod

As with Torchship's other equipment, take the chips out and sell the console first. A save opened without the mod will not have the console, and may lose what was in it.
