# Tinker & Tailor

**Markings for your ship and patches for your crew.** Version 0.11.16, for game version 1.1.0.7 (also runs on 1.1.0.4).

Two tools. The T-Inker Surface Printer paints symbols, typed lettering and your own logo onto your deck. The portable stitcher sews your ship's patch onto shirts and coveralls, mends cloth and bags, and speeds up jobs that use cloth.

> **Partly played.** Seen working in play: the Markings app in the PDA, painting (when it was instant), the emblem maker, the printer and stitcher as items, and a sewn patch on the paper doll. Not yet confirmed in play: print and cleaning jobs and the crew fetching a printer, layering, undo, the three-tile emblem, luminous and reflective paint under changing light, the wall check on lettering, the greeting effects, mending, faster cloth work, and the placement file for clothing mods.

## Install

- **Steam Workshop:** subscribe to [Tinker & Tailor](https://steamcommunity.com/sharedfiles/filedetails/?id=3854356404) and to the [BepInEx Mod Loader](https://steamcommunity.com/sharedfiles/filedetails/?id=3741030124) Workshop item, which copies the mod's DLL into BepInEx.
- **Manual:** copy `TinkerTailor.dll` into `BepInEx\plugins`. Needs BepInEx 5.

It has loaded if the BepInEx log (`BepInEx\LogOutput.log`) contains "Tinker & Tailor" followed by the version and "loaded".

## Stencils

Printing needs a **T-Inker Surface Printer**, a hand tool sold at station supply kiosks for about $85. It holds a sealed reservoir of fast-setting solution and mixes pigments on demand; it cannot be refilled. You order markings; your crew print them, and whoever takes the job fetches a printer if they are not carrying one.

Three ways in: **MARK** in the PDA's install menu (on its own line under HULL, HVAC and the rest), right-click the printer and choose **Print Markings**, or press **Ctrl+G**. Each opens **Markings**, an app in the PDA with three views: **Stencil** (symbols and your logos), **Letter** (typed lettering) and **Emblem** (your ship's emblem). The paint settings along the bottom are shared by all three. While it is up, click the deck beside the PDA to order a marking there. Press **R** with the mouse over the deck to turn the marking, as when placing a part. If the PDA cannot hold it, or with `PdaApp` off, the same controls open in a floating window.

1. Pick a symbol, a finish and a paint colour. **Turn** rotates it a quarter at a time.
2. Press **PRINT**, then click a floor tile to order it there, or drag to order a run of tiles. A copy under the cursor shows where it will go and which way up. A stencil keeps printing until you press **STOP**; lettering and the emblem go down once. While PRINT is off, clicks on the deck walk your crew member as usual, so you can go and look first.
3. The order stays on the deck as a faint copy. It is a job on the **Construct** duty: a crew member walks over and prints it, a few seconds a piece.
4. **Erase**, then click or drag, clears tiles. Orders that have not been printed yet are simply taken back. Printed markings go dim and become a cleaning job: a crew member walks over and cleans the tile off, every layer. Cleaning needs no tool.
5. **Undo**, or Ctrl+Z, takes back the most recent order or cleaning mark still waiting: one press of the mouse at a time, so a whole drag or strip of lettering goes together. It covers what you have ordered since opening Markings; close the app and those orders stand.
6. An order is an ordinary job, so it also cancels the ordinary way: the PDA's cancel tool swept over it, or **Cancel Task** on the floor's menu.

Ctrl+G, or leaving the app in the PDA, closes the tool.

- **Floor only.** A marking needs a floor piece under it. It is drawn just above the floor and under everything standing on it, on a layer of its own: it does not occupy the tile or get in the way of anything.
- **Markings layer.** Print over a marking and the new one goes on top, up to six deep on a tile: lettering over a hazard stripe, a symbol inside a box. Cleaning takes everything off the tile.
- **It belongs to the floor.** Markings are saved with the ship. Take the floor up and the marking goes with it.
- **Not on stations.**
- **From anywhere.** Order markings wherever you are looking on your own ship; nobody has to be standing there.
- **A printer runs out.** A new one is good for 200 tiles, and its description says how many are left. Cleaning markings off uses none of it. It cannot be refilled: an empty printer turns into trash, and you buy another. Orders it could not finish wait for the next printer.

### Built-in symbols

39 of them: arrow, chevrons, edge and centre lines, corner, box, circle, dot, cross, plus, no entry, hazard stripes (full tile and edge), warning triangle, bolt, drop, star, diamond, crate, bunk, wrench, and eighteen badge symbols: anchor, skull, rocket, planet, gear, crown, sword, eye, heart, flame, moon, sun, wings, hammer, shield, comet, key, fish.

### Lettering

Type it: key in what the marking should say, pick a size, and click the deck where it starts. Turn changes which way it runs.

| Size | Characters to a tile |
|---|---|
| Fine | 3 |
| Normal | 2 |
| Large | 1 |

- Capitals, digits and `- . / : ! ? + # < > = '`. Up to 36 characters.
- The window shows the lettering tile by tile before you paint. Spaces are full width, so add them to centre a label on its tiles.
- Each tile of lettering uses the printer like any other marking. Blank tiles cost nothing.
- A strip has to fit on open deck. It will not run through a wall or off the ship (the preview goes faint and nothing is painted), but it can run through a doorway.

### Paint

**Colour.** Seven ready-mixed: white, yellow, orange, red, blue, green and black. Luminous paint comes in two of its own, a green and a yellow-green.

**Finish.** Four kinds of paint:

| Finish | In the light | In the dark |
|---|---|---|
| Normal | Takes the ship's lighting like the floor it is on. | Dark, like the floor. |
| Matte | The same, duller and a little thinner. | Dark. |
| Reflective | Extends a lamp's range: it shines back at any light with a clear line to it, sunlight included, from well past where that light still shows the deck. | Dark. It reflects; it makes no light. |
| Luminous | A pale wash of its phosphor. | Glows gently, fading over about thirty minutes. |

Luminous paint comes in the two ordinary phosphors, green and yellow-green. It is the poor man's emergency lighting strip: fully charged whenever a working lamp can see it, and glowing for half an hour once none can. A light has to be in view, by the same rule the game uses for its own lighting: walls and closed doors block it, open doors and windows do not. Any light the game draws counts: a lamp, the sun through a window or a hole in the hull, a helmet lamp, or light added by another mod (reflected sunlight from Ad Aspera Per Ostra, for one). It is a marking, not a lamp: it shows you where the door is, it does not light the room.

### Your ship's emblem

Each ship you own has one emblem. It is the same thing wherever it appears: painted on the deck it is a marking, sewn on clothing it is the ship's patch. You make it in the Emblem view of Markings, aboard the ship.

- **Border:** none, square, rounded, octagon, circle or diamond. A diamond has no room inside for lettering, so its lettering goes in the corners and it takes no registration.
- **Insert:** any built-in symbol, or none.
- **Lettering:** starts as the ship's initials, taken from its name (or its whole name if that is seven characters or fewer, or none). Type over it if you want something else, up to seven characters; **From name** puts it back.
- **Registration:** optional, on a second line. It is ignored when patches are compared, so ships with the same emblem and different registrations still match.
- Border and lettering share one colour; the insert has its own.
- **Patch base:** the cloth a sewn patch is cut from. One of the seven paint colours, or none (the first swatch), which stitches the emblem straight onto the garment in a dark tone of its own colour. Black unless you choose. It applies to patches, not to the emblem printed on the deck.

**Paint on deck** picks the emblem for painting. The button beside it sets the size: three tiles square, which sits in front of an airlock door, or two. **Save as emblem** makes it the ship's emblem: what a stitcher sews on as its patch. **Use logo** makes a picked imported logo the ship's emblem instead.

An emblem is saved with the game as part of whatever carries it; there is no file.

### Importing your own art

Put PNG files in `BepInEx\config\TinkerTailor\logos` and press **Import** in the marking window. They are copied into the saved game and appear under "Your logos"; the folder is not needed again, and the logos travel with the save. Import again to replace one of the same name. **Remove** takes the picked logo out of the save.

- **16 pixels per tile.** A 16 x 16 image covers one tile, 32 x 32 covers two by two, up to 128 x 128.
- **Transparent background.**
- **Colours:** with white paint selected your image is painted as drawn. Any other paint colour tints it. Finishes apply to it like any other symbol.
- Each saved game has its own logos. Import into another save to use them there.

## The portable stitcher

The Gott Portable Stitcher is a hand-held powered stitcher, sold at supply kiosks. It runs on the Gott power tool battery, the same one as the drill, grinder and soldering iron. Rated for emergency medical use, the box says.

- **A patch is a ship's.** A patch is the emblem of the ship you are standing aboard, and it has to be a ship you own. Save an emblem for the ship in the marking window first.
- **Sew it on.** Right-click a shirt, coverall or coat, worn or not, and choose **Sew On Ship's Patch**. It sews the patch of the ship you are aboard; on a station, or aboard someone else's ship, the option is not there. **Unpick Patch** takes it off again.
- **A patch is what it was when sewn.** Change a ship's patch and the old ones stay as they were, until someone unpicks and re-sews them.
- **Greetings.** When one crew member greets another and both are wearing the same patch, the one greeted gets a small lift. When one of your own crew, aboard a ship of yours that has a patch, greets another wearing some other patch, the one greeted gets a small dip. No patch, no effect: stock outfits are left alone.
- **Mend.** Right-click worn cloth or a bag and choose **Mend** to stitch up its wear.
- **Cloth work.** With a charged stitcher to hand, jobs that take cloth (repairing beds and chairs) go faster.
- Sewing and mending each use a little battery: about forty jobs to a charge. Unpicking uses none.

A sewn-on patch shows on the garment on the paper doll, on the shoulder or the chest, wherever that garment has a clear stretch of one material. It is drawn as stitching and follows the curve of the arm or chest. Anything worn over the garment hides the patch.

Not in yet: the patch does not show on the crew member walking around the ship, and EVA suits cannot take one.

## For clothing mods

A garment from another mod takes a patch with no work on your part, provided it is worn in a shirt slot and its paper doll picture is a full figure on the game's body frame, as the game's own clothes are. Tinker & Tailor reads the picture and chooses the spot itself: the shoulder or the chest, wherever the cloth is most nearly one material. Pictures at any size work; the game's own are 968 by 1200.

If the automatic choice is wrong for one of your garments, say where the patch goes. Put a file at `tinkertailor/patches.json` in your mod's folder, beside its `data` and `images` folders:

```json
{
  "patches": [
    { "image": "paperdoll/bodyMyJacket",     "place": "chest", "x": 540, "y": 292, "size": 52 },
    { "image": "paperdoll/bodyMyFlightSuit", "place": "arm-left" },
    { "image": "paperdoll/bodyMyParka",      "place": "arm-right", "y": 300 },
    { "image": "paperdoll/bodyMyLaceTop",    "place": "none" }
  ]
}
```

- `image`: the garment's doll picture, written as its slot effect's `strSlotImage` names it.
- `place`:
  - `chest`: `x` and `y` are the centre of the patch, in your picture's own pixels. `size` is optional.
  - `arm-left` or `arm-right`: which arm, as seen in the picture. `y`, optional, is how far down the picture; leave it out and the cleanest spot on that shoulder is chosen.
  - `none`: this garment never shows a patch.
  - `auto`, or a garment not listed: the automatic choice.

Your mod does not need Tinker & Tailor installed, and the file does nothing without it. If two mods list the same picture, the one loaded later wins.

## Settings

In `BepInEx\config\com.badmojo.ostranauts.tinkertailor.cfg`:

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | on | Draw markings and offer the tool. Off hides them without deleting anything. |
| `Key` | Ctrl+G | Opens and closes the stencil tool. |
| `NeedKit` | on | Markings are ordered and printed by a crew member with a printer, and cleaned off by a crew member. Off: both happen at once, with nothing. |
| `Uses` | 200 | Markings per kit. 0 = never runs out. |
| `GiveKit` | off | For testing: set on and one kit is handed to your selected crew member, then it switches itself off. |
| `Opacity` | 0.9 | How solid the paint is. |
| `GlowTime` | 30 | Minutes of game time luminous paint glows after the lights go out. |
| `Lit` | on | Markings take the ship's lighting like the floor. Turn off if they do not show up. |
| `PdaApp` | on | The marking tool opens as an app in the PDA. Off = the old floating window. |
| `PatchMood` | on | Patches matter at greetings. |
| `ClothSpeed` | 1 | What a charged stitcher adds to the tool rate on jobs that use cloth. A power drill counts 2. |
| `GiveStitcher` | off | For testing: set on and a Gott stitcher and battery are handed to your selected crew member, then it switches itself off. |

The `[Tuning]` section sets how each finish looks: how white and how shiny reflective paint is, how dull matte is, how strong the luminous glow is. With a configuration manager mod installed (F1) they are sliders you can move in play, and the markings redraw when you let go.

## Saves

One DLL, no data files, but it does add **two new items**, the surface printer and the stitcher, defined by the DLL when the game starts.

- Markings are stored on the floor pieces. Remove the mod and they are ignored.
- Imported logos, each ship's patch and the patches sewn onto clothing are stored in the saved game too, on your character and on the garments.
- Kits are ordinary items in the save. If you remove the mod, the game will find kits it has no definition for. I have not tested what it does with them; sell or discard your kits before removing the mod to be safe.
