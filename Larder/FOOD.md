# Larder: the food

What the mod sells, in three tiers. "Built" means it is in the 0.1.3 test build. "To build" is the
rest of the menu, revised to fit the game's own lore (see `LORE.md`): cut or change anything before
art is made for it.

Every dish is ready to eat and closed for carrying. It may have a clear lid; it is never open. It has
to hold together when eaten under thrust or on the float, so: wrapped, sleeved, boxed, or stuck to
itself. Nothing raw, nothing that needs a plate.

## Tiers

| Tier | Keeps | Eating it | Where from |
|---|---|---|---|
| Packaged: the game's Trenchers, and snacks | Indefinitely | Fed, nothing more. A snack is about half a meal. | Supply kiosks, bartenders |
| Provisions: the meals below | About a day warm, about five days chilled | A bit more filling than a Trencher, and a mood lift | An order at a station's refuel kiosk, delivered to the fridge |
| Hot street food: the game's six stall dishes | Hot for three hours, then eats like provisions | The best meal there is (the game's own "tasty meal") | Vendor stalls |

## What the food is made of

The game is frank about this, and the menu follows it (sources in `LORE.md`):

- No farm animals. Protein is textured algae, single cell protein, mealworm flour ("entomoprotein"), aquaponic prawn and fish, or something cultured that is named after a meat it is not.
- Plants are hydroponic: beans, rice, peppers, tomato, onion, herbs.
- Wrappers, sleeves, tubs and clear films are biosolid, the same edible plastic the stalls and Trenchers use. Edible, not that anyone would.

## The menu

Status: **built** is in the 0.1.3 test build under that item code. **rename** is built but its name or
description changes. **new** is not built.

### Sold everywhere

| Dish | Item code | Status | What it is | Packaging |
|---|---|---|---|---|
| Burrito in a Sleeve | ItmLdMealBurrito | built | Rice, beans and seared algae protein, rolled tight | Biosolid sleeve over the top half, foil over the bottom, both ends twisted shut |
| Hand Pie | ItmLdMealMeatPie | built | Pastry round a single cell protein mince in gravy thick enough to stay put | Paper bag with a film window, top folded over and stuck down |
| Adobo Rice Box | ItmLdMealAdobo | new | Cultured "pork" braised dark in soy and vinegar, pressed over rice. Filipino fast food went System-wide; this is the dish you find at every port | Small square card box, film lid |

### Regional

A station's kiosk packs the three above plus its own.

| Region (station codes) | Dish | Item code | Status | What it is | Packaging |
|---|---|---|---|---|---|
| K-Leg, the Flotilla (OKLG) | Suya Wrap | ItmLdMealSuyaWrap | built | Protein morsels in peanut and yaji rub, raw onion, flatbread. Not chicken, and nobody says it is | Printed paper roll, both ends twisted shut |
| K-Leg, the Flotilla (OKLG) | Jollof Tub | ItmLdMealJollofBox | built | Rice cooked down in tomato and roasted-seed pepper mix, a sachet of the shipbreakers' chili vinegar under the lid | Kraft tub, film lid |
| Mars orbitals: Hangzhou, Suzhou (MHNG, MSUZ) | Málà Noodle Tray | ItmLdMealNoodleBox | rename | Entomoprotein noodles in a numbing pink peppercorn sauce. Xinhua cooking, Hangzhou spice | White tray, film lid, red band |
| Mars orbitals: Hangzhou, Suzhou (MHNG, MSUZ) | Steamed Bao, Four to a Clamshell | ItmLdMealBao | built | Soft buns round a sweet-savoury cultured filling | White clamshell, film lid |
| Mars surface: Tharsis Landing, the Labyrinth (MTRS, MLAB) | Red Bean Chili Tub | ItmLdMealChili | new | Beans, peppers, tomato, no meat of any kind. On Tharsis nobody asks why | Dark red-brown tub, film lid |
| Deimos: Voltaire (MVOL) | Pressed Croque | ItmLdMealCroque | new | Toasted pressed sandwich: cultured cheese, algae "ham", mustard | Waxed biosolid sleeve, closed both ends |
| Venus: Encantado, Cloudbreak (VENC, VCBR) | Feijoada Tub | ItmLdMealFeijoada | new | Black beans stewed with cultured sausage, a strip of rice alongside | Black tub, film lid |
| Venus: Newcal (VNCA) | Herb Flatbread, Folded | ItmLdMealPizzaFold | rename | A thin flatbread folded over soft cultured cheese, fresh herbs and edible flowers. Newcal is the one place with restaurants, and it shows | Half-round cream card sleeve with a film window |
| Ceres: Port Mojave (BCER) | Green Chile Tamale | ItmLdMealTamale | new | Corn masa round green chile and algae protein, steamed in its husk | Husk tied at both ends, paper band |
| Ceres: Ring Station (BCRS) | Zongzi | ItmLdMealZongzi | new | Sticky rice pyramid with a savoury bean and mushroom centre | Dark green leaf, tied with string |
| Luna: Jade Rabbit (EJDR) | Mooncakes, Two to a Box | ItmLdMealMooncake | new | Dense pressed cakes with a sweet bean paste centre. They keep better than anything else here, which suits Luna | Small square red and gold box, film window |
| Mercury: Qincheng Station (HQCH) | Tea Eggs, Three to a Pouch | ItmLdMealTeaEggs | new | Moulded protein "eggs" steeped in Tripura black tea until they marble | Clear vacuum pouch |
| Europa: Porto Nuevo, Atlantis (JPTN, JATL) | Empanadas, Two to a Sleeve | ItmLdMealEmpanada | new | Crimped half-moons filled with aquaponic prawn, pepper and onion | Card sleeve, both ends showing |
| Ganymede: Fort Simpson (JFTS) | Bannock and Smoked Fish | ItmLdMealBannock | new | Thick flat bread, split and filled with smoked aquaponic fish | Waxed paper, paper band |
| Titan: Virginia (SVIR) | Biscuit and Country "Ham" | ItmLdMealBiscuit | new | A tall soft biscuit round a slice of salt-cured cultured ham | Waxed paper, round sticker |

Not in the list: Earth. If Detroit turns out to be reachable in play, its dish is a Detroit Square
(thick square slice in a windowed card box, ItmLdMealSquare).

### Snacks (never spoil, about half a meal)

| Snack | Item code | Status | What it is | Packaging |
|---|---|---|---|---|
| Future Foods Protein Bar | ItmLdSnackBar | rename | Compressed protein from the makers of Trenchers, with a flavour printed on the wrapper | Blue flow-wrap, sawtooth ends |
| Cultured Jerky | ItmLdSnackJerky | rename | Dried, salted strips of cultured protein. Grown in a tank that stays where it is put, the label insists | Dark stand-up pouch, red header card, film window |
| Nestégg Herb-and-Dairy Crisps | ItmLdSnackCrisps | new | Thin baked crisps dusted with the famous flakes. Costs twice what the bar does and knows it | Slim cream tube with a cap, gold band |

### The box

| Item | Item code | Status | What it is |
|---|---|---|---|
| Provisions Box | ItmLdBox01 | built | Taped corrugated carton with a cold-chain label. Four slots, food only. What an order comes in when it is bigger than the fridge. |

Counts: 18 meals (3 common, 15 regional), 3 snacks, 1 box. 22 items, so 44 pictures.

## Still to decide

- Whether three common dishes is the right number.
- "A taste of home": a crew member eating a dish from their own homeworld's region gets an extra lift.
  The game records each character's homeworld. Whether it records how they feel about it is not yet checked.
- Traits the game already has that could matter: a foodie getting more from provisions, a weak stomach doing badly on the spiced dishes.
