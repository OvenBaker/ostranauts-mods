# Able Spacer: tool rack art brief

Pictures for one new piece of ship furniture, the tool rack: four sprites and up to four optional normal
maps. Art only for now: the item itself is not built yet. The aim is that it hangs next to the game's own
bulkhead bins and nobody can tell it was added later. This brief is complete on its own: everything needed to
make correct files is here.

## What this is

Ostranauts is a top-down hard-science spaceship game drawn as pixel art, with a worn, late-20th-century
industrial look: brushed and scratched metal, moulded plastic, stencilled markings, nothing showroom clean.
Ships are built on a grid of square tiles, **16 x 16 pixels each**, seen from above.

The **tool rack** is a big, heavy, wall-mounted steel tool store that holds tools and nothing else. Think of a
workshop's **steel tool cupboard** bolted to a bulkhead, its two doors swung open to show a tool board inside
with tools hung on it in their places; or, the alternative look below, a **tie-down board**: a heavy steel
plate on the bulkhead with straps, clips and brackets, tools strapped to it so they stay put under thrust.
Sturdy, industrial, a little battered. It belongs on a working ship, not in a showroom.

It is the size of the game's **Bulkhead Bin 3x** (`ItmStorageBin3x101`): three tiles wide, mounted on a wall
and standing out over the floor in front of it.

## View and footprint

- **From above**, as the game draws all its furniture, and exactly as it draws the Bulkhead Bin 3x: match
  that bin's view, outline, proportions and how its picture sits over the wall and the floor. Its files are
  listed under Reference images; it is the main reference for everything but the look.
- **Installed:** 3 tiles wide by 2 tiles tall, **48 x 32 px**. The **top row** of tiles (the top 16 px) lies
  over the wall it is fixed to; the **bottom row** (the lower 16 px) lies over the floor tile in front of the
  wall. Crew stand on the floor further out, below the picture, to use it. So the wall is at the top of the
  picture and the room is at the bottom: the open doors or the tool board face down the picture, into the room.
- **Loose:** the same rack taken off the wall, lying flat on the floor as it is when carried or dragged:
  3 tiles by 1, **48 x 16 px**, doors shut. Follow the stock loose bin picture for how a loose bin lies.
- **Tools:** paint a few tools hanging in their places on the board: a large wrench, a torque wrench, a drill,
  an angle grinder, a screwdriver, a welding torch. The picture never changes with what is actually stored, so
  keep the tools small and in their outlined places (a painted silhouette board behind them helps it still
  read right when some are taken). See the open points.

## Files to deliver

Names must be exactly these (the game asks for them by name). All PNG, RGBA, transparent background.

| File | Size (px) | What |
|---|---|---|
| `ItmAsToolRack01.png` | 48 x 32 | Installed, intact, as above. Also its inventory portrait: the game shows the sprite there, as it does for the stock bin. |
| `ItmAsToolRack01Dmg.png` | 48 x 32 | Installed, damaged: same outline and position; a door hanging off one hinge or torn away, the board buckled, tools fallen or skewed, scrapes and rust. The game also blends this picture over the intact one as it wears, so it must register with `ItmAsToolRack01.png` pixel for pixel. |
| `ItmAsToolRack01Loose.png` | 48 x 16 | Loose, intact, lying flat, doors shut. |
| `ItmAsToolRack01DmgLoose.png` | 48 x 16 | Loose, damaged; registers with the loose picture. |
| `ItmAsToolRack01n.png` | 48 x 32 | Optional. Normal map for the installed intact picture. |
| `ItmAsToolRack01Dmgn.png` | 48 x 32 | Optional. Normal map for the installed damaged picture (the stock damaged bin has its own). |
| `ItmAsToolRack01Loosen.png` | 48 x 16 | Optional. Normal map for the loose intact picture. |
| `ItmAsToolRack01DmgLoosen.png` | 48 x 16 | Optional. Normal map for the loose damaged picture. |

The sizes are the stock Bulkhead Bin 3x's footprint at 16 px a tile. If the stock bin files (below) turn out
to be a different size, match the stock files exactly instead, keeping the same proportions.

**Normal maps**, if made: ordinary tangent-space normal maps, the same size and outline as their sprite, flat
surface `#8080FF` (128, 128, 255), light from the upper left, opaque where the sprite is opaque. If they are
not delivered the pictures are lit flat, which is acceptable. Do not reuse the stock bin's normal maps.

## Format

- Every pixel fully opaque or fully transparent: no soft edges, no semi-transparent halo, no anti-aliasing
  against the background, no drop shadow, no floor, wall or backdrop drawn in, no border, no text or watermark
  (a short stencilled maker's mark such as RAKOW or TOOLS on the steel is fine).
- If you work larger, keep the large originals too, and make them true pixel art on a clean grid (each "pixel"
  a square block of one colour) so they shrink to the sizes above by nearest-neighbour without blurring.
- The pairs (intact and damaged, installed or loose) are the same canvas size and register exactly.

## Style

- Match the game's finished furniture and tool art: detailed pixel painting with real materials, a few dozen
  tones, edges shown by a darker tone of the surface itself (no drawn black outline).
- **Light from the upper left**, soft, with a bright glint or two on steel edges and tool heads.
- **Palette**: heavier and darker than the bins: painted steel (a dull industrial grey-green, grey-blue or
  machinery grey, chipped to bare metal at the edges and corners), dark steel tool board, the tools in their
  own colours from the game's tool sprites (below). One small accent at most, such as a yellow-and-black
  hazard stripe along the door edge or a red tag. Sample the bin's greys and shadows from its files so it sits
  beside Rakow's bins.
- Worn and used: chipped paint, a dent, grime where hands go.

## Alternative look (optional)

A second set in the **tie-down board** look: an open heavy steel plate on the wall (no doors), drilled with
tie-down points, the same tools held by webbing straps with cam buckles, spring clips and a bungee net, all
pulled tight. Same names, sizes and rules; save it in `out\alt-tiedown\` so the author can choose.

## Reference images (the game's own art)

In the game's `Ostranauts_Data\StreamingAssets\images\` folder (on the author's PC:
`E:\Root\Games\SteamLibrary\steamapps\common\Ostranauts\Ostranauts_Data\StreamingAssets\images\`):

| File | Why look at it |
|---|---|
| `containers\ItmStorageBin3x101.png` | **The** reference: the Bulkhead Bin 3x, installed. Same footprint, view, wall-and-floor layout and outline. |
| `containers\ItmStorageBin3x101Dmg02.png` | The damaged bin: how much damage, and how it registers with the intact one. |
| `containers\ItmStorageBin3x101Loose.png`, `containers\ItmStorageBin3x101Dmg02Loose.png` | The loose bin, intact and damaged. |
| `containers\ItmStorageBin3x101n.png`, `containers\ItmStorageBin3x101Dmg02n.png`, `containers\ItmStorageBin3x101Loosen.png`, `containers\ItmStorageBin3x101Dmg02Loosen.png` | The bin's normal maps, for how the game's are drawn. |
| `containers\ItmStorageBin2x101.png`, `containers\ItmStorageBin1x101.png` | The smaller bulkhead bins: the family look. |
| `ItmToolDrill01Full.png`, `ItmToolGrinder02Full.png` (32 x 16), `ItmToolScrewDriver01.png`, `ItmToolWelder01Full.png`, `ItmToolSolderingIron01Full.png` | The game's tools from above, 16 px a tile: the tools to hang on the board, at about half these sizes. |
| `ItmToolBox01.png`, `ItmToolBox02.png` | The game's toolboxes: the colours and wear of tool storage. |
| `ItmCrate01.png` (32 x 32) | A container from above at the finished level of detail. |

## Delivery

Save the files, named exactly as above, in a folder named `out` (the alternative look in `out\alt-tiedown\`),
with any large originals in `out\source\`. The author copies the chosen PNGs into `AbleSpacer/res/` in the
repository when the tool rack is built.

## Open points

- The stock bin files were not to hand when this was written, so the 48 x 32 and 48 x 16 sizes come from the
  bin's footprint in the game's data (installed 3 tiles by 2, the top row on the wall and the bottom row on the
  floor in front; loose 3 by 1; 16 px a tile, as every stock item is drawn). Check them against
  `containers\ItmStorageBin3x101.png` before starting.
- Tools painted into a fixed picture show whether or not any are stored. The silhouette board keeps that
  honest; the alternative is an empty board with only the hooks and outlines.
- The look (cupboard or tie-down board) is the author's to choose.
