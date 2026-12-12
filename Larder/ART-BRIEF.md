# Larder: art brief

Pictures for the food in `FOOD.md`. Each item needs two PNGs. The aim is that they sit next to the
game's own food and nobody can tell which are new.

## What to deliver

For every item code in `FOOD.md`, two files, named exactly:

| File | What | Size |
|---|---|---|
| `<ItemCode>Port.png` | The inventory portrait: the picture shown when the item is inspected or held | Longest side 95 to 165 px. Crop tight to the object, no padding. |
| `<ItemCode>.png` | The deck sprite: the item lying on the floor, seen from straight above | Exactly 16 x 16 px |

Example: `ItmLdMealBurrito.png` and `ItmLdMealBurritoPort.png`.

Save them to:

    C:\Root\Games\Ostranauts\ModDev\Larder\art\out\

If the generator works at a larger size, keep the large originals in `out\source\` as well. A large
image must be true pixel art on a clean grid (every "pixel" a square block of one colour) so that it
can be shrunk to the sizes above by nearest-neighbour without blurring.

## Format, for both files

- PNG, RGBA, transparent background.
- Every pixel is either fully opaque or fully transparent. No soft edges, no semi-transparent halo, no anti-aliasing against the background.
- No drop shadow, no ground, no backdrop, no border, no caption or watermark.
- One object, centred.

## Style: match the game's finished art

The game's item art comes in two tiers. Its food (`portFoodHot*`) is early concept art that has not
been replaced yet: small, loose, a few dozen colours. Its finished art is the equipment and the
clothing: the grinder, the laser torch, the mining drill, the crate, the toolbox, the wrist PDA, the
uniforms. **Aim at the finished tier.** New food should look like what the game's food will look
like once it is redone, not like the placeholders.

What the finished tier has in common:

- **Detailed pixel painting.** Real materials: brushed and scratched metal, moulded plastic, worn paint, cloth with folds. A few hundred colours, shaded with care. Not a photograph and not a 3D render: you can still see it was painted.
- **No drawn outline.** An edge is a darker tone of the surface itself.
- **Hard edges against the background.** Every pixel fully opaque or fully clear.
- **Makers' marks and lettering are fine.** The torch has a logo, the vodka bottle a full printed label. Keep any text short and make sure it matches the item's name in `FOOD.md`.
- **Wear and use.** Things look handled: scuffs, creases, a dented corner. Nothing is showroom clean.
- **Light from the upper left**, soft, with small bright glints on metal, foil and film.
- **Portrait view:** three-quarter view from slightly above. Some are tilted.
- **Deck sprite view:** straight down from above. This is a separate drawing, not the portrait made small: the same object as it would look lying on the floor under you, reduced to its main shapes and colours. At 16 x 16 there is room for a silhouette, three or four tones and one or two accent pixels.

## The packaging rule

In the game's own terms the wrappers, sleeves and clear films are "biosolid": a thin, slightly
milky, edible plastic. `LORE.md` lists what the game says about its food, stalls and brands; use it
for detail such as what a filling is made of or what a station's food is like.

Everything is closed for carrying: wrapped, sleeved, bagged, boxed, or under a clear lid. Nothing is
open, nothing is spilling, there are no loose utensils. A clear lid or a window is welcome, because
it lets the food show; draw it as a faint light film over the food with one or two small glints.
This is food made today by a station kitchen and packed to be eaten under thrust or in free fall.
It is not a factory ration (that is the game's "Trenchers" meal badge) and not a hot open dish from
a stall (that is the game's "FoodHot" set).

## Reference images (the game's own art)

Folder for portraits:

    E:\Root\Games\SteamLibrary\steamapps\common\Ostranauts\Ostranauts_Data\StreamingAssets\images\paperdoll\held\

The finished tier, which is the target:

| File | Size | Why look at it |
|---|---|---|
| `portGrinder02.png`, `portGrinder02Full.png` | | A hand tool in close-up: the level of detail to match |
| `portLaserTorch01.png` | 286 x 277 | Painted casing, a maker's mark, cable, vents |
| `portToolDrillMining02.png` | 444 x 283 | Metal, paint wear, small lit display |
| `portCrate01.png` | 280 x 268 | A moulded plastic container with latches: closest in kind to a food tub or box |
| `portToolBox02.png` | 272 x 151 | A plain box, for the provisions box |
| `portWristPDA01.png` | 112 x 138 | A small object with a lot of detail in few pixels |
| `portExplosiveCharge01.png` | 328 x 176 | Scratched metal and hazard print |
| `portDrinkBottle01Brown.png` | 138 x 220 | Glass and a full printed label |
| `bodyOutfitPS01L.png`, `bodyOutfitEVA01L.png` | | Uniforms: cloth, seams and wear |

The legacy tier, for subject matter only (what the game's food and packaging are, not how to paint):

| File | Size | What it shows |
|---|---|---|
| `portFoodHot01Full.png` to `portFoodHot06.png` | about 100 to 165 | The six stall dishes |
| `portDrinkPouch01Red.png` | 92 x 106 | A clear film pouch |
| `portTrencherNachoFiesta02.png` | 131 x 133 | The packaged-meal badge: what provisions must NOT look like |

Folder for deck sprites:

    E:\Root\Games\SteamLibrary\steamapps\common\Ostranauts\Ostranauts_Data\StreamingAssets\images\

| File | Size | Why look at it |
|---|---|---|
| `ItmFoodHot01.png` to `ItmFoodHot06.png` | 16 x 16 | The stall dishes from above |
| `ItmDrinkPouch01Red.png` | 16 x 16 | A small soft pack from above |
| `ItmBox01.png` | 16 x 16 | A small printed box from above |
| `ItmCrate01.png` | 32 x 32 | A container from above |

The `...n.png` files beside them are normal maps. Ignore them; none are needed.

## What is there now

A first set of all 44 pictures has been made and is in the mod (`Larder/art/codex` in the
repository). The portraits are in the right style. Still wanted:

- **Peppered Jerky:** the pouch is lettered "Cultured Jerky". It should say Peppered Jerky.
- **All 22 deck sprites:** the present ones are the portraits made small. They need drawing afresh from straight above, as described under "Deck sprite view".

## Items

Names, item codes, fillings and packaging for every item are in `FOOD.md` (22 items). Points that
matter for the pictures:

- **Rolled wraps (Burrito in a Sleeve, Suya Wrap):** must read as different at a glance. Burrito: cream sleeve with a green print over the top half, crinkled foil over the bottom half. Suya wrap: printed paper end to end, orange print. Both lie on a diagonal with both ends twisted shut.
- **Tubs under film lids (Málà Noodle Tray, Jollof Tub, Red Bean Chili Tub, Feijoada Tub):** the same kind of container, told apart by wall colour and contents. Noodles: white tray, red band, pale noodles in a red-brown sauce with pink flecks. Jollof: kraft tan tub, orange-red rice, a small sachet tucked at one corner. Chili: dark red-brown tub, deep red chili with whole beans. Feijoada: black tub, black beans with a strip of white rice down one side.
- **Adobo Rice Box:** a small square card box with a film lid: white rice with dark glossy brown pieces on top.
- **Steamed Bao:** white clamshell, film lid, four round white buns with pleats twisted to a point, two by two.
- **Herb Flatbread, Folded:** a half-round cream card sleeve, a little smarter than the rest, with a window showing a pale flatbread flecked with green herbs and two or three small flower petals.
- **Hand Pie:** cream paper bag, top folded over and held by a red sticker, an oval window showing a golden crimped pie with three slits.
- **Pressed Croque:** a flat toasted sandwich with grill lines, in a waxed sleeve closed at both ends.
- **Green Chile Tamale:** pale corn husk parcel tied at both ends with husk strips, a narrow paper band round the middle.
- **Zongzi:** a pyramid wrapped in dark green leaf, tied round with pale string.
- **Mooncakes:** small square box, red and gold, window showing two round pressed cakes with a moulded top.
- **Tea Eggs:** a clear vacuum pouch holding three brown egg shapes with darker marbling.
- **Empanadas:** a card sleeve holding two golden half-moons with crimped edges, the ends of both showing.
- **Bannock and Smoked Fish:** a thick flat round bread, split and filled, wrapped in waxed paper with a paper band.
- **Biscuit and Country Ham:** a round, tall, golden biscuit in waxed paper, a round sticker holding the fold.
- **Future Foods Protein Bar:** blue flow-wrap, sawtooth ends, a white band with the maker's name. It should look like it comes from the same company as the Trenchers badge (`portTrencherNachoFiesta02.png`): plain, corporate, unloved.
- **Peppered Jerky:** dark stand-up pouch, red header card with a hang hole, a film window showing dark red-brown strips.
- **Nestégg Herb-and-Dairy Crisps:** a slim cream tube with a cap and a gold band. The one item that looks expensive.
- **Provisions Box:** a plain corrugated carton, taped shut along the top seam and down both ends, one white label with a blue snowflake mark. Cheap and disposable: not a hard case, no latches, no handle.

Lettering on a pack is fine where a real one would have it. Keep it short and matching the name in `FOOD.md`.

## Not needed yet

The game also has a third picture per item, the object in a character's hand on the paper doll
(`bodyFoodHot01FullL.png` and the like, in the same folder as the portraits). The mod borrows the
stock ones for now. Leave these unless asked.
