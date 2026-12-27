# Larder: changelog

What changed for players in each version, newest first. For game version 1.1.0.7 (also runs on 1.1.0.4).

## 0.4.0

Test build. Not released.

- A fridge on your own ship has Discard Leftovers in its menu, with three choices: Spoiled; Eat Soon, which takes what has spoiled too; and All, every provisions meal and street food in it, fresh ones included. Each is offered only while there is something for it, and says how many meals would go. The person walks over and clears them out in half a minute, and they are gone for good. Packaged meals, snacks and anything else in the fridge stay. Setting: `DiscardLeftovers` under Fridge.

## 0.3.5

Test build. Not released.

- Fixed: an order used more boxes than it needed, starting a new one whenever a dish found no free slot even though an open box had room on a stack.
- The delivery message says how many meals went into the fridge and how many are boxed in the trade zone.

## 0.3.4

Test build. Not released.

- An order is packed a full slot of one dish at a time, so a mixed order no longer leaves half-empty slots.
- Each meal and snack shows as itself in the hand on the paper doll. Before, each showed the stock dish it was modelled on, which for several was the kebab.

## 0.3.3

Test build. Not released.

- Provisions meals stack four to a slot, as the game's packaged meals do, up from two. A fridge holds 36. Snacks stack eight. Setting: `MealsPerSlot` under Keeping.

## 0.3.2

Test build. Not released.

- The jerky pouch is lettered Peppered Jerky, to match the item.

## 0.3.1

Test build. Not released.

- The inventory pictures keep more of their detail (160 colours each, up from 40).

## 0.3.0

Test build. Not released.

- New pictures for all 22 items, on the deck and in the inventory. No item borrows another's picture any more.

## 0.2.4

Test build. Not released.

- The provisions order is in whole meals. The slider rounds to the nearest one.

## 0.2.3

Test build. Not released.

- Fixed: snacks and packaged meals were never added to the supply kiosks, because the mod set up its items before the game had finished loading its own.
- The fridge is a powered fitting in the game's own sense: it shows a power input on the wall behind it, a draw on the power view, and counts as an unpowered device when the supply fails.

## 0.2.1

Test build. Not released.

- Boxes are delivered to the ship's loading area: its trade zone, or a stockpile zone if it has none. With neither, an order is limited to what the fridges take.
- An order only goes into a fridge that is chilling. A fridge without power is passed over and its share comes in boxes.

## 0.2.0

Test build. Not released.

- The menu is now 18 meals. Three are sold everywhere: Burrito in a Sleeve, Hand Pie, Adobo Rice Box. The other fifteen are regional: each station's kiosk packs the common three plus its own one or two.
- Three snacks at supply kiosks: Future Foods Protein Bar, Peppered Jerky, Nestégg Herb-and-Dairy Crisps.
- Renamed: Sauced Noodle Box is Málà Noodle Tray, Folded Pizza is Herb Flatbread, Folded (Newcal's), Jollof Box is Jollof Tub, Vat Jerky is Peppered Jerky.
- New art can be tried without a new build: a PNG named for an item, in the art folder, replaces the built-in picture at the next start. Setting: `Folder` under Art.
- The eleven new items borrow the picture of a similar one until their own is drawn.

## 0.1.3

Test build. Not released.

- Pictures redrawn in the manner of the game's own food: no drawn outline, painted pixel by pixel. Every dish is shown closed for carrying: wrapped, sleeved, or under a clear lid.

## 0.1.2

Test build. Not released.

- Bao come four to a clamshell.
- Every new item has its own pictures, on the deck and in the inventory: seven meals, two snacks and the provisions box.
- The fridge draws its power from the wall behind it, where 0.1.0 looked under it.

## 0.1.0

First test build. Not released.

- Provisions: seven sealed ready-to-eat meals, ordered on a new line at a station's refuel kiosk and delivered to the ship's fridges. An order bigger than the fridges comes in foam provisions boxes set down beside the first fridge.
- Provisions and street food spoil: about a day in the warm, about five days chilled. Below freezing or in vacuum they get freezer burn. Packaged meals never spoil.
- A fridge chills only while it can draw power.
- Street food is hot for three hours after you bring it aboard, then eats like provisions.
- Two snacks, a protein bar and jerky, and all eight packaged meals at supply kiosks.
- Pictures are borrowed from existing food.
