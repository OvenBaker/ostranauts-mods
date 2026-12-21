# Able Spacer: tool rack, empty shelf: art brief

Two pictures (and their two normal maps) for a piece of ship furniture that already exists, the tool rack: the
same outline as now, redrawn as a plain panel on the wall with a shelf standing out under it, and no tools
painted on. The game now draws the tools that are actually on the rack's shelf onto the shelf itself, each where it
lies, so the shelf in the picture must be empty for them. This brief is complete on its own: everything needed to
make correct files is here.

## What this is

Ostranauts is a top-down hard-science spaceship game drawn as pixel art, with a worn, late-20th-century
industrial look: brushed and scratched metal, moulded plastic, stencilled markings, nothing showroom clean.
Ships are built on a grid of square tiles, **16 x 16 pixels each**, seen from above.

The **tool rack** is bolted to a bulkhead, three tiles wide, and holds tools and nothing else. It stands like a
storage rack: solid furniture that nobody walks over. It has two parts:

- a **tool board**, a flat steel panel fixed to the wall where tools hang. Seen from above it is edge-on: only its
  top edge shows, a narrow strip along the wall, a plain panel;
- under it a **shelf**, standing out from the wall over the floor, where tools lie flat. Seen from above, this is
  what you look down on.

The author already has finished pictures of it (the "current pictures", attached), drawn as an open cupboard with
tools painted on its board: keep their outline, palette, materials and wear, and change what this brief changes.

What the game does with the new pictures:

- The **shelf** has **four places**, side by side. A tool on the shelf is drawn by the game, from the tool's own
  sprite, at **one scale for every tool: 8 pixels a tile**, half the game's 16. So a tool's whole sprite comes out
  at half its size, centred in its place: a square tool (a drill, a welder, a screwdriver, 16 x 16 sprites) is
  **8 x 8 pixels**; a tool that takes two places (an angle grinder or a crowbar, 32 x 16; a fire extinguisher or a
  laser torch, 16 x 32, turned on its side) lies across both at **16 x 8**. Nothing is shrunk to fit or stretched.
  So in each place about 1.5 pixels of shelf show either side of a square tool and above and below it, and a
  little more where the sprite itself is narrower than its square (a screwdriver is a thin line 8 long).
- What hangs on the **tool board** is **not** drawn: seen from above, the board is edge-on. Draw it as a plain
  panel: no tools on it.

## View and footprint

Exactly as the current pictures: **48 x 32 pixels**, seen from above as the game draws all its furniture; the top
16 rows lie over the wall the rack is fixed to, the bottom 16 over the floor in front of it. The rack itself fills
rows 12 to 27.

**Keep the outline pixel for pixel.** Every pixel that is opaque in the current picture is opaque in the new one,
and every transparent pixel stays transparent. Maps of each picture follow, rows 11 to 28 (rows 0 to 10 and 29 to
31 are wholly transparent); `.` is transparent, and the letters say what goes where:

- `B` the two mounting brackets;
- `W` the tool board on the wall, edge-on from above (rows 13 to 15, over the wall);
- `F` the shelf's sides (where the current pictures have their open door edges);
- `L` the shelf's front lip;
- `a` to `d` the shelf, by place (below), over the floor.

Intact, `ItmAsToolRack01.png`:

```
        x  000000000011111111112222222222333333333344444444
           012345678901234567890123456789012345678901234567
    y 11  ................................................
    y 12  ........BB............................BB........
    y 13  ....WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW....
    y 14  ...WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW...
    y 15  ...WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW...
    y 16  ..FaaaaaaaaaaabbbbbbbbbbccccccccccdddddddddddF..
    y 17  .FFaaaaaaaaaaabbbbbbbbbbccccccccccdddddddddddFF.
    y 18  .FFaaaaaaaaaaabbbbbbbbbbccccccccccdddddddddddFF.
    y 19  .FFaaaaaaaaaaabbbbbbbbbbccccccccccdddddddddddFF.
    y 20  .FFaaaaaaaaaaabbbbbbbbbbccccccccccdddddddddddFF.
    y 21  .FFaaaaaaaaaaabbbbbbbbbbccccccccccdddddddddddFF.
    y 22  .FFaaaaaaaaaaabbbbbbbbbbccccccccccdddddddddddFF.
    y 23  .FFaaaaaaaaaaabbbbbbbbbbccccccccccdddddddddddFF.
    y 24  .FFaaaaaaaaaaabbbbbbbbbbccccccccccdddddddddddFF.
    y 25  .FFaaaaaaaaaaabbbbbbbbbbccccccccccdddddddddddFF.
    y 26  .FFaaaaaaaaaaabbbbbbbbbbccccccccccdddddddddddFF.
    y 27  ..L.LLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLL.L..
    y 28  ................................................
```

Damaged, `ItmAsToolRack01Dmg.png` (its own outline: the left side torn away):

```
        x  000000000011111111112222222222333333333344444444
           012345678901234567890123456789012345678901234567
    y 11  ................................................
    y 12  ........BB............................BB........
    y 13  .....WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW....
    y 14  ....WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW...
    y 15  ...WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW...
    y 16  ...aaaaaaaaaaabbbbbbbbbbccccccccccddddddddddd...
    y 17  ...aaaaaaaaaaabbbbbbbbbbccccccccccddddddddddd...
    y 18  ..Faaaaaaaaaaabbbbbbbbbbccccccccccddddddddddd...
    y 19  ...aaaaaaaaaaabbbbbbbbbbccccccccccddddddddddd...
    y 20  ...aaaaaaaaaaabbbbbbbbbbccccccccccddddddddddd...
    y 21  ...aaaaaaaaaaabbbbbbbbbbccccccccccddddddddddd.F.
    y 22  ...aaaaaaaaaaabbbbbbbbbbccccccccccddddddddddd.F.
    y 23  ...aaaaaaaaaaabbbbbbbbbbccccccccccddddddddddd.F.
    y 24  ...aaaaaaaaaaabbbbbbbbbbccccccccccdddddddddddFF.
    y 25  ..FaaaaaaaaaaabbbbbbbbbbccccccccccdddddddddddFF.
    y 26  ...aaaaaaaaaaabbbbbbbbbbccccccccccdddddddddddFF.
    y 27  ......LLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLL.L..
    y 28  ................................................
```

## The wall board

Rows 13 to 15 (`W` in the maps, x 3 to 44 on row 15), with the brackets (`B`) on row 12: the tool board, a flat
steel panel fixed to the wall, seen from above, so only its top edge shows. Draw it as a **plain panel**: the
board's steel edge, no hooks, no tools, nothing hanging over it. The game never draws anything here.

## The shelf

The shelf is the rectangle **x 3 to 44, y 16 to 26** (42 x 11 pixels, counting from 0 at the top left of the
picture), in both pictures: the part of the rack over the floor, inside its sides (`F`) and behind its front lip
(`L`, row 27). Every pixel of it must be **opaque** (a tool is drawn anywhere in it), and it must be **empty**: no
tools, and no outlines shaped like particular tools (the place a drill lay may hold a welder).

Its four places split the 42 pixels as evenly as whole pixels allow, the odd pixel going to the two outer ones;
inclusive:

| Place | Where | x | y | Size |
|---|---|---|---|---|
| `a` | left | 3 to 13 | 16 to 26 | 11 x 11 |
| `b` | left of middle | 14 to 23 | 16 to 26 | 10 x 11 |
| `c` | right of middle | 24 to 33 | 16 to 26 | 10 x 11 |
| `d` | right | 34 to 44 | 16 to 26 | 11 x 11 |

A square tool is drawn 8 x 8 in the middle of its place (in `a`, x 4.5 to 12.5 and y 17.5 to 25.5: the game draws
tools on a half-pixel grid); a two-place tool 16 x 8 across two neighbouring places, centred on the pair.

Mark each place with a **faint painted outline**, one pixel wide on its outermost pixels, so that the four places
read as four bays on a shelf, with or without a tool on them. Keep the outline within two or three tones of the
shelf: the tools drawn on top must stand out from it, not the marks. No hooks: tools lie on the shelf.

The shelf itself: dark steel (the darkest greens and greys of the current picture's board), plain, ribbed or with a
rubber mat, seen from above.

## Files to deliver

Names must be exactly these (the game asks for them by name). All PNG, RGBA, transparent background, 48 x 32.

| File | What |
|---|---|
| `ItmAsToolRack01.png` | Installed, intact: the wall board and the empty, marked shelf as above, in the current picture's outline. Also its inventory portrait. |
| `ItmAsToolRack01Dmg.png` | Installed, damaged: the same, damaged (scratched, dented, rust; the damaged outline above, the places still where they are). The game blends this over the intact picture as the rack wears, so it registers with it pixel for pixel. No fallen tools. |
| `ItmAsToolRack01n.png` | Normal map for the new intact picture. **Needed**: the current one carries the relief of the painted tools, which would show through an empty shelf. |
| `ItmAsToolRack01Dmgn.png` | Normal map for the new damaged picture, for the same reason. |

The loose pictures (`ItmAsToolRack01Loose.png`, `ItmAsToolRack01DmgLoose.png` and their normal maps) are not
changed.

**Normal maps**: the same size and outline as their picture, opaque where it is opaque, in the convention of the
current ones and of the game's own (flat is 127, 127, 255; light from the upper left; green rises on surfaces facing
down the picture). If they cannot be made, say so: the author then deletes the two old ones and the pictures are lit
flat, which is acceptable.

## Format

- Every pixel fully opaque or fully transparent: no soft edges, no anti-aliasing against the background, no drop
  shadow, no floor or wall drawn in, no text or watermark (a short stencilled mark such as RAKOW or TOOLS on the
  steel is fine, but not on the shelf).
- If you work larger, keep the large originals too, true pixel art on a clean grid that shrinks to 48 x 32 by
  nearest-neighbour without blurring.
- Intact and damaged register exactly.

## Style

- As the current pictures: the same palette, materials and wear, edges shown by a darker tone of the surface itself,
  no painted light or glints (the normal maps carry the relief).
- Colours of the current pictures, to stay within: body greens `#3A3F3A`, `#393E39`, `#3B403B`, `#444D46`, `#48514A`,
  `#4F5A51`; board darks (for the shelf) `#2A2B28`, `#252826`, `#262927`, `#272A28`, `#1E201F`, `#1F1F1F`; steel `#A0A09E`, `#BABABA`;
  hazard edge `#D0AA20` and `#DFB721` on near-black `#1C1C1C`; damage rust and grime `#4D3726`, `#69523C`.
- The place outlines are marks on dark steel, not features: one or two tones lighter than the shelf at most.

## Reference images

- The current pictures, `ItmAsToolRack01.png` and `ItmAsToolRack01Dmg.png`, and their normal maps
  `ItmAsToolRack01n.png` and `ItmAsToolRack01Dmgn.png` (in `AbleSpacer/res/` in the mods repository; attached).
- The game's own tools, to judge how the marks look with tools drawn over them at half size (8 pixels a tile), in the game's
  `Ostranauts_Data\StreamingAssets\images\` folder (on the author's PC:
  `E:\Root\Games\SteamLibrary\steamapps\common\Ostranauts\Ostranauts_Data\StreamingAssets\images\`):
  `ItmToolDrill01Full.png`, `ItmToolGrinder02Full.png` (32 x 16), `ItmToolScrewDriver01.png`,
  `ItmToolWelder01Full.png`, `ItmToolSolderingIron01Full.png`.
- The Bulkhead Bin 3x, `containers\ItmStorageBin3x101.png`, for the family look (the same place on the wall).

## Delivery

Save the four files, named exactly as above, in a folder named `out`, with any large originals in `out\source\`.
To try them, the author copies them into `BepInEx\plugins\AbleSpacer\` in the game folder (they replace the built-in
ones from the next start); to keep them, into `AbleSpacer/res/` in the mods repository. Either way the mod notices
that the shelf is empty and starts drawing tools on it: no setting to change.

## Checks before handing over

- 48 x 32, outline identical to the maps above (same opaque pixels).
- Every pixel of x 3 to 44, y 16 to 26 opaque, in both pictures (the mod's tests check this).
- No tool and no tool-shaped outline on the wall board or the shelf.
- The four shelf places' outlines faint, at x 3-13, 14-23, 24-33 and 34-44.
