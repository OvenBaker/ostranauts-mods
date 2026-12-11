# Larder: the food

What the mod sells, in three tiers. "Built" means it is in the 0.1.3 test build. "Proposed" is the
wider regional menu, not built: cut or change anything before art is made for it.

Every dish is ready to eat and closed for carrying. It may have a clear lid; it is never open. It has
to hold together when eaten under thrust or on the float, so: wrapped, sleeved, boxed, or stuck to
itself. Nothing raw, nothing that needs a plate.

## Tiers

| Tier | Keeps | Eating it | Where from |
|---|---|---|---|
| Packaged: the game's Trenchers, and snacks | Indefinitely | Fed, nothing more. A snack is about half a meal. | Supply kiosks, bartenders |
| Provisions: the meals below | About a day warm, about five days chilled | A bit more filling than a Trencher, and a mood lift | An order at a station's refuel kiosk, delivered to the fridge |
| Hot street food: the game's six stall dishes | Hot for three hours, then eats like provisions | The best meal there is (the game's own "tasty meal") | Vendor stalls |

## Built (0.1.3)

| Item code | Name in game | Packaging |
|---|---|---|
| ItmLdMealBurrito | Provisions: Burrito in a Sleeve | Rolled, paper round the top, foil round the bottom, both ends twisted shut |
| ItmLdMealNoodleBox | Provisions: Sauced Noodle Box | White tray, clear lid, red band on the side |
| ItmLdMealPizzaFold | Provisions: Folded Pizza | Half-round card sleeve with a window |
| ItmLdMealBao | Provisions: Steamed Bao, Four to a Clamshell | White clamshell, clear lid, four buns in dimples |
| ItmLdMealSuyaWrap | Provisions: Suya Wrap | Rolled in printed paper, both ends twisted shut |
| ItmLdMealJollofBox | Provisions: Jollof Box | Kraft card tub, clear lid |
| ItmLdMealMeatPie | Provisions: Hand Pie | Paper bag with a window, top folded over and stuck down |
| ItmLdSnackBar | Snack: Protein Bar | Flow-wrap with sawtooth ends |
| ItmLdSnackJerky | Snack: Vat Jerky | Dark stand-up pouch, red header card, clear window |
| ItmLdBox01 | Provisions Box | Taped corrugated carton with a cold-chain label. Holds four slots of food, nothing else. |

## Proposed: a common core and regional dishes

A station's kiosk packs the common dishes plus its own region's. The regions are the game's own
homeworlds (data/homeworlds/homeworlds.json). The cuisine for each is my reading of the station
names and is the part most open to change.

Common, sold everywhere: Burrito in a Sleeve, Hand Pie, Folded Pizza.

| Region (stations) | Dish | Item code | Packaging |
|---|---|---|---|
| K-Leg, the Flotilla (OKLG) | Suya Wrap | ItmLdMealSuyaWrap (built) | Printed paper roll |
| K-Leg, the Flotilla (OKLG) | Jollof Tub | ItmLdMealJollofBox (built) | Kraft tub, clear lid |
| Mars orbitals: Hangzhou, Suzhou (MHNG, MSUZ) | Sauced Noodle Tray | ItmLdMealNoodleBox (built) | White tray, clear lid |
| Mars orbitals: Hangzhou, Suzhou (MHNG, MSUZ) | Steamed Bao, Four to a Clamshell | ItmLdMealBao (built) | Clamshell, clear lid |
| Mars surface: Tharsis Landing, the Labyrinth (MTRS, MLAB) | Red Bean Chili Tub | ItmLdMealChili | Dark card tub, clear lid, thick enough to stand a spoon in |
| Deimos: Voltaire (MVOL) | Pressed Croque | ItmLdMealCroque | Toasted pressed sandwich in a waxed paper sleeve |
| Venus: Encantado, Cloudbreak (VENC, VCBR) | Feijoada Tub | ItmLdMealFeijoada | Black card tub, clear lid: black beans, rice alongside |
| Venus: Newcal (VNCA) | Fish Taco Roll | ItmLdMealTacoRoll | Rolled and wrapped like the burrito, pale blue print |
| Ceres: Port Mojave (BCER) | Green Chile Tamale | ItmLdMealTamale | Wrapped in its husk, tied at both ends, paper band |
| Ceres: Ring Station (BCRS) | Zongzi | ItmLdMealZongzi | Sticky-rice pyramid in a green leaf, tied with string |
| Luna: Jade Rabbit (EJDR) | Mooncakes, Two to a Box | ItmLdMealMooncake | Small square card box, window, two pressed cakes |
| Mercury: Qincheng Station (HQCH) | Tea Eggs, Three to a Pouch | ItmLdMealTeaEggs | Clear vacuum pouch, three marbled brown eggs |
| Europa: Porto Nuevo, Atlantis (JPTN, JATL) | Empanadas, Two to a Sleeve | ItmLdMealEmpanada | Two crimped half-moons in a card sleeve |
| Ganymede: Fort Simpson (JFTS) | Bannock and Smoked Fish | ItmLdMealBannock | Split flat round bread, filled, in waxed paper with a band |
| Titan: Virginia (SVIR) | Ham Biscuit | ItmLdMealBiscuit | Round filled biscuit in waxed paper, sticker seal |
| Earth: Detroit (ERTH, if reachable) | Detroit Square | ItmLdMealSquare | A thick square slice in a square card box with a window |

Still to decide:

- Whether three common dishes is the right number.
- "A taste of home": a crew member eating a dish from their own homeworld's region gets an extra lift.
  The game records each character's homeworld. Whether it records how they feel about it is not yet checked.
