# Signals: light panel art brief

*On hold since Signals 0.9.0: the light panel is now built from the game's own parts (its warning lamps, toggle switch, push buttons and input button), laid out differently from the strip described here.*

Parts for a light's control panel: thirteen small PNGs. The aim is that the panel looks like it
left the factory this way and nobody can tell it was added later.

## What this is

Ostranauts is a top-down hard-science spaceship game with a worn, late-20th-century industrial look.
Its device panels are drawn as real hardware: stamped metal or cream enamel plates, screws in the
corners, small jewel lamps, stencilled legends. The colour-changing ceiling and wall lights get a
control panel built on the game's small on/off panel (the one sensors use), with its big knob taken
off. Down one edge of that panel goes a **narrow control strip**: an EMGY group at the top (a red
lamp, one push-button and a "wired" lamp), then a power toggle, then one small slide switch that
picks the light's colour. Think of the switch plate beside a light in a ship's corridor: small,
low-profile, utilitarian. **Every part must be small compared to the panel.** Nothing chunky, no
knobs, no keypad. A bit of jank is fine; showroom polish is not.

## The parts

**Colour: one six-position slide switch.** A short vertical slot in the plate with six detents and
one small slider thumb. Beside each detent, on the plate, a small round coloured pip (a jewel the
size of a pinhead) shows which colour that position gives. Exactly one colour is ever selected, so
one moving part shows it: wherever the thumb sits. The pip at the thumb's position is lit; the rest
are dark.

*Alternative (not chosen):* six miniature slide or DIP-style switches in a row, one per colour, each
with its pip. Every switch reads the same, but six moving parts for a one-of-six choice is busier
and lets the eye ask "can two be on?"

**Power:** a miniature bat-handle toggle, smaller than the game's own, with its own space directly
above the slide switch.

**EMGY:** a red jewel lamp (lit while the emergency signal is on), one small physical push-button
(the code stencils INPUT beside it: press to pick a Signal Box as the emergency input, press again
to clear it), and a smaller amber lamp beside the button that is lit while a box is wired. Same
hardware style as the rest of the strip: no flat, lettered, software-looking buttons.

## Size and layout

The strip is designed at **64 x 232 px**, about half the height of the panel. Sizes are at the stock
panel's density: about one art pixel per screen pixel at 1920 x 1080 (see open points). The code
places each part, so a pixel or two either way is fine. Top to bottom (y from the top of the plate):

| y (px) | What |
|---|---|
| 0 to 10 | Plate edge and two screws |
| 12 to 26 | Legend EMGY (code) at left, red lamp at right |
| 30 to 36 | Legend INPUT (code) |
| 38 to 52 | Push-button at left, amber wired lamp at right |
| 58 | A stamped divider line across the plate |
| 64 to 70 | Legend PWR (code) |
| 72 to 102 | Power toggle, centred |
| 116 to 206 | Slide switch: slot at the right of centre, a pip to the left of each detent, the colour's initial stencilled by code left of each pip |
| 222 to 232 | Plate edge and two screws |

## Sprites to deliver

| File | Size (px) | State | Notes |
|---|---|---|---|
| `SigLightPlate.png` | 64 x 232 | | The strip's plate: worn painted metal, a screw near each corner, the stamped divider at y 58, a shallow recessed slot opening at x 34 to 46, y 116 to 206. No legends, no pips, no parts. Should sit on the cream panel face like a plate fitted to it. |
| `SigLightSlot.png` | 12 x 90 | | The slide switch's slot: a dark recess with six small detent notches at 14 px pitch, first notch centre 10 px from the top. Laid over the plate's opening. |
| `SigLightThumb.png` | 16 x 10 | | The slider thumb: small, black or dull metal, two or three grip ridges, a thin highlight on its top edge. The code moves it from detent to detent. |
| `SigLightPipOff.png` | 8 x 8 | unlit | One pip: dark glass in a thin rim, one tiny highlight upper left. **Greyscale**, tinted in code. |
| `SigLightPipOn.png` | 8 x 8 | lit | Same pip lit: near-white centre fading to light grey at the rim. **Greyscale**, tinted in code. Glow stays inside the rim. |
| `SigLightPowerOn.png` | 18 x 30 | on | Miniature toggle, handle thrown up. Chrome handle, dark bushing and nut. See the game's `GUIToggleSwitchOn`, at about two thirds its size. |
| `SigLightPowerOff.png` | 18 x 30 | off | Same, handle thrown down. Body pixel-identical; only the handle moves. |
| `SigLightEmgyOff.png` | 14 x 14 | unlit | Red jewel lamp in a round chrome bezel. Deep, dark red glass. Red drawn in, not tinted. |
| `SigLightEmgyOn.png` | 14 x 14 | lit | Lit: bright red-orange, pale hot centre. Glow inside the bezel only. Bezel pixel-identical to Off. |
| `SigLightWiredOff.png` | 10 x 10 | unlit | Small amber lamp in a square bezel (so it does not read as one of the colour pips). Drawn in, not tinted. |
| `SigLightWiredOn.png` | 10 x 10 | lit | Same, lit amber. |
| `SigLightButtonUp.png` | 22 x 14 | up | Small square-shouldered push-button in a bezel, dark cap, blank. |
| `SigLightButtonDown.png` | 22 x 14 | pressed | Same, cap 1 px lower and darker. Bezel pixel-identical. |

Why greyscale pips: one pair serves all six colours, so the set stays at thirteen files. If tinting
looks wrong in game, the fallback is a lit pip per colour, `SigLightPipOn<Colour>.png`.

**Pip tints.** The colours, checked in the game's data (`ACTSwitchCeilingLightColor*`,
`ACTSwitchLightColor*`, `ItmLitCeiling1x1*Custom`, `ItmLitWall1x0*Custom`), are Blue, Orange, Red,
Purple, Green and White, the same six for ceiling and wall lights. The code tints each pip with the
light's real colour from the game's data:

| Colour | Tint | Note |
|---|---|---|
| Blue | `#8CC8FF` | The game's "Blue" is its cool white: a pale sky blue, not a saturated blue |
| Orange | `#FFC88C` | The game's "Orange" is its warm white: a pale amber, not a saturated orange |
| Red | `#D21908` | |
| Purple | `#791AD9` | |
| Green | `#08D24B` | |
| White | `#E6E7FF` | |

For previews, draw the pips in these tints.

## Format

- PNG, RGBA, transparent background. One part per file, centred, no padding beyond the sizes above.
- **No text in any sprite.** Every legend (EMGY, INPUT, PWR, the colour initials B O R P G W) is stencilled onto the plate by the code. A composed preview must put each legend on the plate itself, in the places in the layout table, never floating beside a part like a note.
- Hard edges against the background: no matte, no fringe at the outline, no drop shadow onto the panel. The only soft alpha allowed is inside a lit lamp or pip.
- Pairs (on/off, up/down, unlit/lit) are the same canvas size and register exactly, so swapping one for the other moves only the part that moves.
- Light from the upper left, as on the rest of the game's panels.
- Painted pixel art at the stock panel's level of detail: a few dozen tones per part, worn edges, a scratch or two. Not vector-clean, not a 3D render.

## Palette

From the game's panels and what Signals already draws:

- Panel face cream `#F3E7CF`, orange band `#FF8505`, dark panel edge `#1A1A1A`, legend grey `#615C54`.
- Stock toggle switch: bushing `#211010` to `#522429`, handle chrome. Stock screw: `#949A94` with `#212021` slot.
- Stock beige button body: `#6D6B5D`, highlight `#9F9E97`, shadow `#2B2923`. A good colour for the strip's plate.
- EMGY red when lit: about `#F5381F`. Wired amber when lit: about `#FFB020`.

## What to avoid

- Big keys or caps: anything that reads as a keypad. The parts are small; the plate shows between them.
- A small lens on a big cap: the selected colour must stand out at a glance.
- Flat, lettered, software-looking buttons next to physical hardware.
- Letters drawn outside the plate or floating beside parts.
- Parts squeezed between groups: each group has its own space, as in the layout table.

## Reference images (the game's own art)

In `Ostranauts_Data/resources.assets` (sprites, not loose files; the author can export them):
`GUIToggleSwitchOff`, `GUIToggleSwitchOn` (about 30 x 36: the toggle to match, drawn smaller),
`GUIBtnBeigeLED` (button body colours), `GUIScrew01` (16 x 16), `GUIKnobBase01` and `GUIKnob02`
(the knob being removed: shows the panel's detail density).

## Delivery

Save the thirteen files, named exactly as above, to:

    C:\Root\Games\Ostranauts\ModDev\Signals\art\out\

Keep any larger originals and composed previews in `out\source\`. The author copies the finished
PNGs into `Signals/res/` in the repository. `build.sh` builds every file in a mod's `res/` folder
into its DLL under its bare file name, so names must match exactly, with no spaces. Signals has no
`res/` folder yet, and no code to read pictures from one; the author adds both (as Larder does) when
the art arrives. Only the thirteen PNGs go in `res/`.

## Open points

- **Panel size.** The stock panel's face picture lives in `sharedassets0.assets`, which was not to hand, so its colour and exact size are unconfirmed. From the panel's layout (16 px screws at one eighth of its width, 56 px knob base at a quarter) it is about 128 x 256 at the screws' density and about 224 x 400 at the knob's; on a 1920 x 1080 screen it shows at about 238 x 473. The sizes above assume the last. The cream and orange are from Signals' INPUTS plate, drawn to match the Signal Box panel; the sensor panel's face may differ.
- **Where the strip goes.** Which edge, and whether it must also cover anything printed where the knob sat, is for the author to settle in game.
- **Blue and Orange pips.** True to the game, they come out pale (cool and warm white). The author may prefer stronger blue and orange so the pips are told apart at a glance; the panel then shows a colour the light does not quite give.
- **Amber wired lamp.** It is near the Orange pip's tint; the square bezel and its place in the EMGY group are meant to keep them apart. Green is the other choice.
- **Tinting.** Whether code-tinted greyscale pips look right is untested; see the fallback above.
