# Signals: light panel art brief

Parts for the light's control panel. Twelve small PNGs. The aim is that the panel looks like it
left the factory this way and nobody can tell it was added later.

## What this is

Ostranauts is a top-down hard-science spaceship game with a worn, late-20th-century industrial look.
Its device panels are drawn as real hardware: stamped metal or cream enamel plates, screws in the
corners, chunky knobs, small jewel lamps, stencilled legends. The colour-changing ceiling and wall
lights get a control panel built on the game's small on/off panel (the one sensors use), with its
big knob taken off. In its place go an **EMGY** group (a red lamp, a WIRE button and an X button)
and, along the bottom edge, a strip of small switches: one power switch and one switch per light
colour. Think of a wall-mounted lighting panel in a ship's corridor: small, plain, utilitarian. No
knobs, nothing chunky. A bit of jank is fine; showroom polish is not.

## The switches

**Recommended: a row of interlocking latching push-buttons**, the kind on an old radio's band
selector or a tape deck. Press one and it locks down while the one that was down pops up. Each cap
has a small round coloured lens that lights when the button is down. This is the physical form of
"exactly one at a time", so the selected one reads at a glance twice over: it sits lower and it is
lit. The power switch beside them is a miniature bat-handle toggle, so it does not read as a
seventh colour.

**Alternative: miniature toggle switches**, one per colour, with a coloured jewel lamp above each.
Closer to the game's existing toggle art, but a row of toggles suggests each can be on separately,
and the code would have to throw the others back. The author may overrule.

## Sprites to deliver

Sizes are the stock panel's density: about one art pixel per screen pixel at 1920 x 1080 (see open
points). The code places every sprite in a box of its own, so small differences are fine.

| File | Size (px) | State | Notes |
|---|---|---|---|
| `SigLightPowerOn.png` | 22 x 40 | on | Miniature toggle, bat handle thrown up. Chrome handle, dark bushing and nut. See the game's `GUIToggleSwitchOn`. |
| `SigLightPowerOff.png` | 22 x 40 | off | Same switch, handle thrown down. Body pixel-identical; only the handle moves. |
| `SigLightKeyUp.png` | 22 x 40 | not selected | Colour button raised. Dark grey square cap in a narrow bezel, a round dark recess (about 10 px across) near the top of the cap for the lens. No colour of its own. |
| `SigLightKeyDown.png` | 22 x 40 | selected | Same button latched down: cap 2 px lower, top face darker, a thin shadow line where the bezel now overhangs it. Bezel pixel-identical to Up. |
| `SigLightLensUnlit.png` | 22 x 40 | unlit | **Only** the lens, on a transparent canvas the same size as the key, sitting exactly in the recess of `KeyUp`. Greyscale: dark glass, thin rim, one small highlight upper left. The code tints it with the colour. |
| `SigLightLensLit.png` | 22 x 40 | lit | **Only** the lens, placed in the recess of `KeyDown` (2 px lower). Near-white centre fading to light grey at the edge, one bright highlight. The code tints it. Glow stays inside the lens; nothing spills onto the cap. |
| `SigLightEmgyOff.png` | 28 x 28 | unlit | Red jewel lamp in a round chrome bezel. Dark, deep red glass. Red is drawn in, not tinted. |
| `SigLightEmgyOn.png` | 28 x 28 | lit | Same lamp lit: bright red-orange with a pale hot centre. Glow inside the bezel only. Bezel pixel-identical to Off. |
| `SigLightBtnUp.png` | 48 x 24 | up | Small blank push-button for WIRE and X: a rectangular dark cap in a thin bezel. Nine-sliced: keep 8 px at each end and 8 px top and bottom free of detail that must not stretch. |
| `SigLightBtnDown.png` | 48 x 24 | pressed | Same, pressed: cap 1 px lower and darker. |
| `SigLightPlateEmgy.png` | 192 x 200 | | A sub-plate screwed over the hole the knob left, carrying the EMGY group. Slightly darker or more worn than the panel face, two or four small screws, nothing else on it. |
| `SigLightRail.png` | 192 x 56 | | The mounting rail the switch row sits in, along the panel's bottom edge: a raised metal strip with a screw at each end. Nine-sliced: keep 16 px at each end free of detail that must not stretch. |

Why tinted lenses: one neutral pair serves all six colours, so the set stays at twelve files. A
lens painted per colour would be twelve lens files instead of two. If tinting looks wrong in game
(white highlights turning coloured), the fallback is a lit lens per colour, `SigLightLensLit<Colour>.png`.

The colours, checked in the game's data (`ACTSwitchCeilingLightColor*`, `ACTSwitchLightColor*`,
`ItmLitCeiling1x1*Custom`, `ItmLitWall1x0*Custom`): **Blue, Orange, Red, Purple, Green, White**, the
same six for ceiling and wall lights. In the game, "Blue" is its cool white and "Orange" its warm
white; the panel tints them as blue and orange anyway.

## Format

- PNG, RGBA, transparent background. One part per file, centred, no padding beyond the sizes above.
- No baked text. Every legend (EMGY, WIRE, X, PWR, colour initials) is lettered by the code.
- Hard edges against the background: no matte, no fringe of white or black at the outline, no drop shadow onto the panel. The only soft alpha allowed is inside a lit lens.
- Pairs (on/off, up/down, unlit/lit) are the same canvas size and register exactly, so swapping one for the other moves only the part that moves.
- Light from the upper left, as on the rest of the game's panels.
- Painted pixel art at the stock panel's level of detail: a few dozen tones per part, worn edges, a scratch or two. Not vector-clean, not a 3D render.

## Palette

From the game's panel and what Signals already draws:

- Panel face cream `#F3E7CF`, orange band `#FF8505`, dark panel edge `#1A1A1A`, legend grey `#615C54`.
- Signals' button wells: fill `#1C1C1C`, outline `#87888B`.
- Stock toggle switch: bushing `#211010` to `#522429`, handle chrome. Stock screw: `#949A94` with `#212021` slot.
- Stock beige LED button body: `#6D6B5D`, highlight `#9F9E97`, shadow `#2B2923`.
- EMGY red when lit: about `#F5381F`.

## Reference images (the game's own art)

In `Ostranauts_Data/resources.assets` (sprites, not loose files; the author can export them):
`GUIToggleSwitchOff`, `GUIToggleSwitchOn` (about 30 x 36: the toggle to match), `GUIBtnBeigeLED`,
`GUIBtnBeigeLEDOn` (a latching button with a lens), `GUIScrew01` (16 x 16), `GUIKnobBase01`,
`GUIKnob02` (the knob being removed: shows the panel's detail density).

## Delivery

Save the twelve files, named exactly as above, to:

    C:\Root\Games\Ostranauts\ModDev\Signals\art\out\

Keep any larger originals in `out\source\`. The author copies the finished PNGs into `Signals/res/`
in the repository. `build.sh` builds every file in a mod's `res/` folder into its DLL under its
bare file name, so names must match exactly, with no spaces. Signals has no `res/` folder yet, and
no code to read pictures from one; the author adds both (as Larder does) when the art arrives.
Only the twelve PNGs go in `res/`, not the sources.

## Open points

- **Panel size.** The stock panel's face picture lives in `sharedassets0.assets`, which was not to hand, so its colour and exact size are unconfirmed. From the panel's layout (16 px screws at one eighth of its width, 56 px knob base at a quarter) it is about 128 x 256 at the screws' density and about 224 x 400 at the knob's; on a 1920 x 1080 screen it shows at about 238 x 473. The sizes above assume the last. The cream and orange are from Signals' INPUTS plate, drawn to match the Signal Box panel; the sensor panel's face may differ.
- **What lies under the knob.** Whether the face picture has anything printed where the knob sat (a dial ring, ON/OFF marks) is unknown. If it has, `SigLightPlateEmgy.png` must cover it fully; check in game and resize.
- **Tinting.** Whether code-tinted greyscale lenses look right is untested; see the fallback above.
