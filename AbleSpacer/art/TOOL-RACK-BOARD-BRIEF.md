# Able Spacer: tool rack, empty board: art brief

Two pictures (and their two normal maps) for a piece of ship furniture that already exists, the tool rack: the
same cupboard as now, with the tools taken off its board. The game now draws the tools that are actually on the
rack onto the board itself, each where it hangs, so the board in the picture must be empty for them. This brief is
complete on its own: everything needed to make correct files is here.

## What this is

Ostranauts is a top-down hard-science spaceship game drawn as pixel art, with a worn, late-20th-century
industrial look: brushed and scratched metal, moulded plastic, stencilled markings, nothing showroom clean.
Ships are built on a grid of square tiles, **16 x 16 pixels each**, seen from above.

The **tool rack** is a heavy steel tool cupboard bolted to a bulkhead, three tiles wide, its two doors swung open
to show a tool board inside, with a narrow shelf along its top. It holds tools and nothing else. The author already
has finished pictures of it (the "current pictures", attached): keep everything about them except what this brief
changes.

What the game does with the new pictures:

- The board has **six places**, three across and two down. A tool on the rack is drawn by the game, from the tool's
  own sprite, inside its place: shrunk to fit, centred, never stretched. A square tool (a drill, a welder) comes out
  **6 x 6 pixels**, centred in its place; a long thin one (a screwdriver) up to **14 x 4**; a tool that takes two
  places across (an angle grinder, a crowbar) up to **28 x 6**; a tall one that takes two places down (a fire
  extinguisher) up to **6 x 12**. So most of each place stays visible around the tool on it.
- The **top shelf** has three places too, one above each column of the board. What is on the shelf is **not** drawn:
  the shelf is always shown empty.

## View and footprint

Exactly as the current pictures: **48 x 32 pixels**, seen from above as the game draws all its furniture; the top
16 rows lie over the wall the cupboard is fixed to, the bottom 16 over the floor in front of it. The cupboard
itself fills rows 12 to 27.

**Keep the outline pixel for pixel.** Every pixel that is opaque in the current picture is opaque in the new one,
and every transparent pixel stays transparent. Maps of each picture follow, rows 11 to 28 (rows 0 to 10 and 29 to
31 are wholly transparent); `.` is transparent, and the letters say what goes where:

- `B` the two mounting brackets;
- `S` the top shelf (rows 13 and 14);
- `F` the cupboard's sides and open door edges;
- `L` the bottom lip;
- `a` to `f` the board, by place (below).

Intact, `ItmAsToolRack01.png`:

```
        x  000000000011111111112222222222333333333344444444
           012345678901234567890123456789012345678901234567
    y 11  ................................................
    y 12  ........BB............................BB........
    y 13  ....SSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSS....
    y 14  ...SSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSS...
    y 15  ...aaaaaaaaaaaaaabbbbbbbbbbbbbbcccccccccccccc...
    y 16  ..FaaaaaaaaaaaaaabbbbbbbbbbbbbbccccccccccccccF..
    y 17  .FFaaaaaaaaaaaaaabbbbbbbbbbbbbbccccccccccccccFF.
    y 18  .FFaaaaaaaaaaaaaabbbbbbbbbbbbbbccccccccccccccFF.
    y 19  .FFaaaaaaaaaaaaaabbbbbbbbbbbbbbccccccccccccccFF.
    y 20  .FFaaaaaaaaaaaaaabbbbbbbbbbbbbbccccccccccccccFF.
    y 21  .FFddddddddddddddeeeeeeeeeeeeeeffffffffffffffFF.
    y 22  .FFddddddddddddddeeeeeeeeeeeeeeffffffffffffffFF.
    y 23  .FFddddddddddddddeeeeeeeeeeeeeeffffffffffffffFF.
    y 24  .FFddddddddddddddeeeeeeeeeeeeeeffffffffffffffFF.
    y 25  .FFddddddddddddddeeeeeeeeeeeeeeffffffffffffffFF.
    y 26  .FFddddddddddddddeeeeeeeeeeeeeeffffffffffffffFF.
    y 27  ..L.LLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLL.L..
    y 28  ................................................
```

Damaged, `ItmAsToolRack01Dmg.png` (its own outline: the left door torn away):

```
        x  000000000011111111112222222222333333333344444444
           012345678901234567890123456789012345678901234567
    y 11  ................................................
    y 12  ........BB............................BB........
    y 13  .....SSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSS....
    y 14  ....SSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSS...
    y 15  ...aaaaaaaaaaaaaabbbbbbbbbbbbbbcccccccccccccc...
    y 16  ...aaaaaaaaaaaaaabbbbbbbbbbbbbbcccccccccccccc...
    y 17  ...aaaaaaaaaaaaaabbbbbbbbbbbbbbcccccccccccccc...
    y 18  ..Faaaaaaaaaaaaaabbbbbbbbbbbbbbcccccccccccccc...
    y 19  ...aaaaaaaaaaaaaabbbbbbbbbbbbbbcccccccccccccc...
    y 20  ...aaaaaaaaaaaaaabbbbbbbbbbbbbbcccccccccccccc...
    y 21  ...ddddddddddddddeeeeeeeeeeeeeeffffffffffffff.F.
    y 22  ...ddddddddddddddeeeeeeeeeeeeeeffffffffffffff.F.
    y 23  ...ddddddddddddddeeeeeeeeeeeeeeffffffffffffff.F.
    y 24  ...ddddddddddddddeeeeeeeeeeeeeeffffffffffffffFF.
    y 25  ..FddddddddddddddeeeeeeeeeeeeeeffffffffffffffFF.
    y 26  ...ddddddddddddddeeeeeeeeeeeeeeffffffffffffffFF.
    y 27  ......LLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLL.L..
    y 28  ................................................
```

## The board

The board is the rectangle **x 3 to 44, y 15 to 26** (42 x 12 pixels, counting from 0 at the top left of the
picture), in both pictures. Every pixel of it must be **opaque** (a tool is drawn anywhere in it), and it must be
**empty**: no tools, and no outlines shaped like particular tools (the place a drill hung may hold a welder).

Its six places, each 14 x 6 pixels, inclusive:

| Place | Column, row | x | y |
|---|---|---|---|
| `a` | left, top | 3 to 16 | 15 to 20 |
| `b` | middle, top | 17 to 30 | 15 to 20 |
| `c` | right, top | 31 to 44 | 15 to 20 |
| `d` | left, bottom | 3 to 16 | 21 to 26 |
| `e` | middle, bottom | 17 to 30 | 21 to 26 |
| `f` | right, bottom | 31 to 44 | 21 to 26 |

Mark each place so an empty one reads as an empty place on a tool board:

- a small **hook or peg** at the top middle of each place (its two middle columns, the place's top row: for `a`,
  x 9 to 10 at y 15), the kind a tool hangs from; a square tool drawn there covers it, a thin one hangs under it;
- and a **faint painted outline** of the place, one pixel wide on its outermost pixels, so that the six places read
  as six bays, with or without a tool in them. Keep the outline within two or three tones of the board: the tools
  drawn on top must stand out from it, not the marks.

The board itself: dark steel, as now (the darkest greens and greys of the current picture), perforated or plain.

## The top shelf

Rows 13 and 14 (`S` in the maps): a narrow ledge along the cupboard's top, with a lip along its front edge (row 14)
and two small dividers that split it into three bays over the three columns of the board (at x 16 to 17 and x 30 to
31). Always shown empty: draw nothing on it.

## Files to deliver

Names must be exactly these (the game asks for them by name). All PNG, RGBA, transparent background, 48 x 32.

| File | What |
|---|---|
| `ItmAsToolRack01.png` | Installed, intact: the current picture with an empty, marked board and the top shelf as above. Also its inventory portrait. |
| `ItmAsToolRack01Dmg.png` | Installed, damaged: the current damaged picture with an empty, marked board (scratched, dented, rust; the places still where they are) and the shelf as above. The game blends this over the intact picture as the rack wears, so it registers with it pixel for pixel. No fallen tools. |
| `ItmAsToolRack01n.png` | Normal map for the new intact picture. **Needed**: the current one carries the relief of the painted tools, which would show through an empty board. |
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
  steel is fine, but not on the board).
- If you work larger, keep the large originals too, true pixel art on a clean grid that shrinks to 48 x 32 by
  nearest-neighbour without blurring.
- Intact and damaged register exactly.

## Style

- As the current pictures: the same palette, materials and wear, edges shown by a darker tone of the surface itself,
  no painted light or glints (the normal maps carry the relief).
- Colours of the current pictures, to stay within: body greens `#3A3F3A`, `#393E39`, `#3B403B`, `#444D46`, `#48514A`,
  `#4F5A51`; board darks `#2A2B28`, `#252826`, `#262927`, `#272A28`, `#1E201F`, `#1F1F1F`; steel `#A0A09E`, `#BABABA`;
  hazard edge `#D0AA20` and `#DFB721` on near-black `#1C1C1C`; damage rust and grime `#4D3726`, `#69523C`.
- The hooks and outlines are marks on dark steel, not features: one or two tones lighter than the board at most.

## Reference images

- The current pictures, `ItmAsToolRack01.png` and `ItmAsToolRack01Dmg.png`, and their normal maps
  `ItmAsToolRack01n.png` and `ItmAsToolRack01Dmgn.png` (in `AbleSpacer/res/` in the mods repository; attached).
- The game's own tools, to judge how the marks look with tools drawn over them at about 6 pixels, in the game's
  `Ostranauts_Data\StreamingAssets\images\` folder (on the author's PC:
  `E:\Root\Games\SteamLibrary\steamapps\common\Ostranauts\Ostranauts_Data\StreamingAssets\images\`):
  `ItmToolDrill01Full.png`, `ItmToolGrinder02Full.png` (32 x 16), `ItmToolScrewDriver01.png`,
  `ItmToolWelder01Full.png`, `ItmToolSolderingIron01Full.png`.
- The Bulkhead Bin 3x, `containers\ItmStorageBin3x101.png`, for the family look (the same place on the wall).

## Delivery

Save the four files, named exactly as above, in a folder named `out`, with any large originals in `out\source\`.
To try them, the author copies them into `BepInEx\plugins\AbleSpacer\` in the game folder (they replace the built-in
ones from the next start); to keep them, into `AbleSpacer/res/` in the mods repository. Either way the mod notices
that the board is empty and starts drawing tools on it: no setting to change.

## Checks before handing over

- 48 x 32, outline identical to the maps above (same opaque pixels).
- Every pixel of x 3 to 44, y 15 to 26 opaque, in both pictures (the mod's tests check this).
- No tool and no tool-shaped outline on the board or the shelf.
- The hooks at the top middle of each of the six places; the places' outlines faint.
