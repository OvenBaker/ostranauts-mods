# Wheeler & Wilson

**Markings for your ship.** Version 0.1.0, for game version 1.1.0.4. (Working name.)

This first version is the stencil tool: paint symbols, letters, numbers and your own logo onto your deck. Sewing (repairing bags, and patches on suits) is planned and not in yet.

> **Untested.** This version compiles against the game and is built from reading its code. It has not been played yet.

## Install

- **Manual:** copy `WheelerWilson.dll` into `BepInEx\plugins`. Needs BepInEx 5.

It has loaded if the BepInEx log (`BepInEx\LogOutput.log`) contains "Wheeler & Wilson 0.1.0 loaded."

## Stencils

Press **Ctrl+G** for the stencil tool.

1. Pick a symbol and a paint colour. **Turn** rotates it a quarter at a time.
2. Click a floor tile to paint it, or drag to paint a run of tiles. A faint copy under the cursor shows where it will go and which way up.
3. **Erase**, then click or drag, cleans markings off.

Esc or Ctrl+G closes the tool.

- **Floor only.** A marking needs a floor piece under it. It is drawn just above the floor and under everything standing on it, on a layer of its own: it does not occupy the tile or get in the way of anything.
- **One marking per tile.** Painting over a marking replaces it.
- **It belongs to the floor.** Markings are saved with the ship. Take the floor up and the marking goes with it.
- **Not on stations.**
- **Painting is instant for now** and needs no paint or crew time. A proper job for a crew member is planned.

### Built-in symbols

67 of them, in the game's own 16 pixels to a tile: letters A to Z, digits 0 to 9, short labels (O2, N2, CO2, H2O, EVA, MED, PWR, FWD, AFT, NO), arrow, chevrons, edge and centre lines, corner, box, circle, dot, cross, plus, no entry, hazard stripes (full tile and edge), warning triangle, bolt, drop, star, diamond, crate, bunk, wrench.

Seven paint colours: white, yellow, orange, red, blue, green, black.

### Your own logo

Put PNG files in `BepInEx\config\WheelerWilson\logos` and reopen the tool; they appear under "Your logos".

- **16 pixels per tile.** A 16 x 16 image covers one tile, 32 x 32 covers two by two, up to 128 x 128.
- **Transparent background.**
- **Colours:** with white paint selected your image is painted as drawn. Any other paint colour tints it.

## Settings

In `BepInEx\config\com.badmojo.ostranauts.wheelerwilson.cfg`:

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | on | Draw markings and offer the tool. Off hides them without deleting anything. |
| `Key` | Ctrl+G | Opens and closes the stencil tool. |
| `Opacity` | 0.9 | How solid the paint is. |
| `Lit` | on | Markings take the ship's lighting like the floor. Turn off if they do not show up. |

## Saves

Code only, no new items. Markings are stored on the floor pieces. Remove the mod and they are ignored.
