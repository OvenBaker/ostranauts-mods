# Able Spacer: EVA suit locker art brief

Pictures for one new piece of ship furniture, the EVA suit locker: four sprites, two optional normal maps.
The aim is that it stands next to the game's own racks and lockers and nobody can tell it was added later.
This brief is complete on its own: everything needed to make correct files is here.

## What this is

Ostranauts is a top-down hard-science spaceship game drawn as pixel art, with a worn, late-20th-century
industrial look: brushed and scratched metal, moulded plastic, stencilled markings, nothing showroom clean.
Ships are built on a grid of square tiles, **16 x 16 pixels each**, seen from straight above.

The **EVA suit locker** is a slim, floor-standing suit locker made by Rakow (the game's maker of racks and
bins, "Replete" series). It is the size of the game's **Rack 1x2**: one tile wide and two tiles long, standing
on the floor. Along its length it has **three bays**. Each bay has:

- **a hook**: a padded yoke or hanger with a strap, on which one EVA suit (a bulky white spacesuit with a back
  pack) hangs upright, ready to step into;
- **a small shelf**: a lipped tray about one hand-span square, for a helmet or a folded pressure suit;
- **a bottle clip**: a sprung clip holding one small O2 bottle (a short cylinder with a valve on top).

It has no power, no lights, no screen and no doors. It is a frame with hardware, not a cabinet.

The picture never changes with what is in it, so draw it **empty**: the three bays with their hooks, shelves
and clips plainly visible and plainly three. (An empty hook reads as a hook; a suit drawn on every hook would
be wrong whenever the locker is empty.)

## View and footprint

- **Straight down from above**, as the game draws all its furniture. Look at the stock Rack 1x2 files listed
  under Reference images and match their view, outline, proportions and how much of the floor they cover.
- **Installed:** the sprite covers exactly its two tiles, 16 px wide by 32 px tall, the long side vertical.
  Crew stand on the tile beside it to use it: in the game's default rotation that is the tile to the
  **right** (east) of the sprite, so the open face of the bays, the side the hooks, shelves and clips face, is
  the **right-hand long edge**. Check this against the stock rack's picture and follow the rack if it differs.
- Within the 16 x 32, the three bays are stacked top to bottom, about 10 px each with a 1 px frame between
  them. Each bay, from above: the hook as a short bar or yoke near the open edge, the shelf as a small light
  square tray, the clip as a tiny round bottle top in a bracket. Three or four tones per part.
- **Loose:** the same locker uninstalled, lying flat on the floor as it is when carried or dragged, the same
  16 x 32 canvas. Follow the stock loose rack picture for how a loose rack lies and how much it differs from
  the installed one.

## Files to deliver

Names must be exactly these (the game asks for them by name). All PNG, RGBA, transparent background.

| File | Size (px) | What |
|---|---|---|
| `ItmAsEvaLocker01.png` | 16 x 32 | Installed, intact, empty, as above. Also its inventory portrait: the game shows the sprite there, as it does for the stock rack. |
| `ItmAsEvaLocker01Dmg.png` | 16 x 32 | Installed, damaged: same silhouette and position, frame bent, a hook hanging loose, a shelf tray buckled, scuffs and rust. The game also blends this picture over the intact one as it wears, so it must register with `ItmAsEvaLocker01.png` pixel for pixel: same outline, same parts in the same places. |
| `ItmAsEvaLocker01Loose.png` | 16 x 32 | Loose, intact, lying flat. |
| `ItmAsEvaLocker01DmgLoose.png` | 16 x 32 | Loose, damaged; registers with the loose picture as above. |
| `ItmAsEvaLocker01n.png` | 16 x 32 | Optional. Normal map for both installed pictures. |
| `ItmAsEvaLocker01Loosen.png` | 16 x 32 | Optional. Normal map for both loose pictures. |

The sizes are the stock rack's footprint at 16 px a tile. If the stock rack files (below) turn out to be a
different size, match the stock files exactly instead, keeping the same proportions.

**Normal maps**, if made: ordinary tangent-space normal maps, the same size and outline as their sprite, flat
surface `#8080FF` (128, 128, 255), light from the upper left, opaque where the sprite is opaque. If they are
not delivered, the mod lights the new pictures flat, which is acceptable. Do not reuse the stock rack's
normal maps: their shapes would not match.

## Format

- Every pixel fully opaque or fully transparent: no soft edges, no semi-transparent halo, no anti-aliasing
  against the background, no drop shadow, no floor or backdrop, no border, no text or watermark.
- If you work larger, keep the large originals too, and make them true pixel art on a clean grid (each "pixel"
  a square block of one colour) so they shrink to the sizes above by nearest-neighbour without blurring.
- The pairs (intact and damaged, installed or loose) are the same canvas size and register exactly.

## Style

- Match the game's finished furniture art: detailed pixel painting with real materials, a few dozen tones in
  a sprite this small, edges shown by a darker tone of the surface itself (no drawn black outline).
- **Light from the upper left**, soft, with a bright glint or two on metal edges.
- **Palette**: sample it from the stock Rack 1x2 files below, so the locker reads as Rakow kit beside a Rakow
  rack: the same alloy greys and the same shadow tones. The padding on the hooks can be a dull dark grey or
  muted orange; the bottle tops a small accent (the game's small O2 bottle, `ItmCanisterO2Small.png`, shows
  its colours). No bright new colours.
- Worn, used, not new: scuffs on the frame, a scratch, slight discolouring where hands grab it.

## Reference images (the game's own art)

In the game's `Ostranauts_Data\StreamingAssets\images\` folder (on the author's PC:
`E:\Root\Games\SteamLibrary\steamapps\common\Ostranauts\Ostranauts_Data\StreamingAssets\images\`):

| File | Why look at it |
|---|---|
| `containers\ItmRack1x201.png` | **The** reference: the Rack 1x2, installed. Same footprint, view, outline and palette to match. |
| `containers\ItmRack1x201Dmg02.png` | The damaged rack: how much damage, and how it registers with the intact one. |
| `containers\ItmRack1x201Loose.png`, `containers\ItmRack1x201Dmg02Loose.png` | The loose rack, intact and damaged. |
| `containers\ItmRack1x201n.png`, `containers\ItmRack1x201Loosen.png` | The rack's normal maps, for how the game's are drawn. |
| `containers\ItmRack1x101.png`, `containers\ItmRack1x301.png`, `containers\ItmRack2x2C01.png` | The other racks: the family look. |
| `CrewSuit03.png` | The Bingham-12 EVA suit lying on the floor (32 x 16): what hangs on the hooks, and its colours. |
| `CrewHelmet03.png`, `CrewSuit02.png` | The EVA helmet and the pressure suit on the floor: what goes on the shelves. |
| `ItmCanisterO2Small.png` | The small O2 bottle: what the clips hold. |
| `ItmCrate01.png` (32 x 32) | A container from above at the finished level of detail. |

## Delivery

Save the files, named exactly as above, in a folder named `out`, with any large originals in `out\source\`.
The author copies the finished PNGs into `AbleSpacer/res/` in the repository, which builds them into the
mod, or, to try them in the game first, into `BepInEx\plugins\AbleSpacer\` in the game folder; the mod uses
them from the next start in place of the stock rack's pictures it shows now.

## Open points

- The stock rack files were not to hand when this was written, so the 16 x 32 sizes come from the rack's
  footprint (one tile by two, 16 px a tile, as every stock item is drawn) and the open face is taken from
  where crew stand to use it. Check both against `containers\ItmRack1x201.png` before starting.
- Whether the empty bays read as an EVA suit locker at 16 px wide is the main risk. If they do not, the
  fallback is to show the suits' back packs as pale rounded shapes on the three hooks.
