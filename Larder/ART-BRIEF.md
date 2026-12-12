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
- No drop shadow, no ground, no backdrop, no border, no text overlay, no watermark.
- One object, centred.

## Style: match the references

Look at the reference files below before drawing. What they have in common:

- **Hand-painted pixel art.** Drawn at final size, pixel by pixel. Not vector art, not a photo shrunk down, not a smooth render.
- **No drawn outline.** There is no black or dark line round the object. An edge is made by a darker tone of the surface itself, one or two pixels wide.
- **Painted texture.** Flat areas are not flat: card and china are mottled with a few close tones, food is built from small dabs of colour. This is the thing most worth copying.
- **Limited palette.** Roughly 20 to 40 colours per picture. Shading by steps of tone, not smooth gradients.
- **Muted, with a few strong accents.** Whites are warm grey-whites. Card is tan. The strong colour is saved for the food or one printed mark.
- **Light from the upper left**, soft. Highlights are a lighter tone of the surface, with pure white used sparingly for glints on foil, film and glaze.
- **Portrait view:** three-quarter view from slightly above, as if the object were sitting on a table in front of you. Some stock ones are tilted a little (the bottle, the meal badge).
- **Deck sprite view:** straight down from above, the same object simplified to its main shapes and colours. At 16 x 16 there is room for a silhouette, two or three tones and one or two accent pixels.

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

| File | Size | Why look at it |
|---|---|---|
| `portFoodHot01Full.png` | 115 x 154 | White card carton: mottled card, tonal edges, no outline |
| `portFoodHot02.png` | 99 x 126 | Food in a clear green bag: how film over food is painted |
| `portFoodHot03.png` | 165 x 135 | Kebabs: saturated food colours, small dabs |
| `portFoodHot04.png` | 95 x 78 | Bowl with rice: mottled china, food texture |
| `portFoodHot05Full.png` | 129 x 94 | Bowl of noodles: how noodles are drawn |
| `portFoodHot06.png` | 147 x 115 | Skewered balls: simple shapes, soft shading |
| `portDrinkPouch01Red.png` | 92 x 106 | Clear pouch with a spout: plastic film, glints |
| `portDrinkBottle01Brown.png` | 138 x 220 | Bottle with a printed label: how print and glass are handled |
| `portTrencherNachoFiesta02.png` | 131 x 133 | The packaged-meal badge: what provisions must NOT look like |
| `portToolBox02.png` | 272 x 151 | A larger plain container, for the provisions box |

Folder for deck sprites:

    E:\Root\Games\SteamLibrary\steamapps\common\Ostranauts\Ostranauts_Data\StreamingAssets\images\

| File | Size | Why look at it |
|---|---|---|
| `ItmFoodHot01.png` to `ItmFoodHot06.png` | 16 x 16 | The stall dishes from above |
| `ItmDrinkPouch01Red.png` | 16 x 16 | A small soft pack from above |
| `ItmBox01.png` | 16 x 16 | A small printed box from above |
| `ItmTrencherPizzaPouch02.png` | 16 x 16 | The packaged meal from above |

The `...n.png` files beside them are normal maps. Ignore them; none are needed.

## What is there now

`art\current\larder-art-compared.png` shows the game's portraits on the top row and the mod's
present placeholder art under them. The placeholders have the right subjects and packaging but were
drawn as vector shapes and shrunk, so they are too clean and flat. Use them for what each item is,
not for how to paint it.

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
- **Biscuit and Country "Ham":** a round, tall, golden biscuit in waxed paper, a round sticker holding the fold.
- **Future Foods Protein Bar:** blue flow-wrap, sawtooth ends, a white band with a short blue and red mark. It should look like it comes from the same company as the Trenchers badge (`portTrencherNachoFiesta02.png`): plain, corporate, unloved.
- **Cultured Jerky:** dark stand-up pouch, red header card with a hang hole, a film window showing dark red-brown strips.
- **Nestégg Herb-and-Dairy Crisps:** a slim cream tube with a cap and a gold band. The one item that looks expensive.
- **Provisions Box:** a plain corrugated carton, taped shut along the top seam and down both ends, one white label with a blue snowflake mark. Cheap and disposable: not a hard case, no latches, no handle.

No readable lettering anywhere. Print on packaging is bars, bands and simple marks.

## Not needed yet

The game also has a third picture per item, the object in a character's hand on the paper doll
(`bodyFoodHot01FullL.png` and the like, in the same folder as the portraits). The mod borrows the
stock ones for now. Leave these unless asked.
