# Tinker & Tailor: changelog

## 0.11.15

- The printer's tooltip now says how many tiles of solution are left. Printing used to show as the printer's condition wearing down; its condition is now left alone. An empty printer turns into trash in the hands of whoever was using it.
- The emblem picked with Paint on Deck no longer shows as the picked stencil when you go back to the Stencil view.
- Fixed: clicking the deck to order a marking no longer also sends the selected crew member walking there.
- Removed the Reach setting: markings are jobs now, so distance from the crew member no longer matters.
- Fixed: luminous paint did not glow in the dark and reflective paint barely shone, because the bright layer was drawn where the game's lighting blacked it out. It is now drawn with the lights.
- The shine of luminous and reflective paint is hidden behind whatever is on top of it, crew or cargo, in that thing's exact shape.
- Reflective paint extends a lamp's range. Its shine is worked out from the light actually reaching it, each lamp's strength, radius and fall-off as the game has them, so it is bright where the deck has gone dim and dark where no light reaches.
- A patch on the chest is a size larger, stays on the chest (never out onto the arm or into the armpit: armour takes its patch on the shoulder), and is kept smaller on the duster so it clears the parting.
- Patches keep their colours: thread is its own colour, matte, and no longer drained toward the garment's.
- A patch has a base of its own. The emblem maker has a third colour, Patch Base: one of the seven paints, or none for stitching straight onto the cloth. Black unless you choose.
- The printer and the stitcher have proper in-hand pictures on the paper doll, and portraits, drawn at the size of the game's own tools.
- Fixed: a crew member now kneels to print or clean while doing it, and stands up when done. They used to stand, finish, then kneel and stay kneeling.
- Fixed: ordering or erasing on the deck no longer flashes the game's white selection box.
- Reflective paint is lit corner by corner, not tile by tile, so its shine stops where a beam's edge or a door frame's shadow falls.
- The walk-to footprints marker shows over a shining marking, not under it.
- Fixed: a lamp's beam no longer blots out the shine of the markings it falls on.
- Luminous paint glows more faintly; reflective paint shines a little more.
- Luminous paint glows steadily: charged by light, fading only with time in the dark. A lamp brought near does not dim it.
- The light on a marking follows each lamp's real shape: a head lamp lights what is in front of its wearer, a wall lamp fades as it does on the deck.
- Lamps added by other mods are read the same way, whatever shape they have.
- Lamps your crew carry are followed every frame, so reflective and luminous paint answer a suit lamp smoothly as you walk.
- New `[Tuning]` settings for how reflective, matte and luminous paint look. Change them in play with a configuration manager and the markings redraw.
- PRINT / STOP: deck clicks place orders only after you press PRINT; until then they walk as usual. A stencil keeps printing until STOP; lettering and the emblem go down once.
- Fixed: since layering, markings and orders could be drawn over the crew and other things standing on the deck. They are back under everything but the floor.

## 0.11.4

- **Cleaning is a job too.** Erase on printed markings marks the tile for cleaning: the markings go dim, and a crew member walks over and cleans them off. It needs no tool. Erase on an order that has not been printed still just takes it back. Undo and the game's own cancel work on cleaning marks as they do on orders.

## 0.11.3

- **Undo.** A button in Markings, and Ctrl+Z, take back the most recent order that has not been printed yet, one press of the mouse at a time, so a whole drag or strip of lettering goes together. It covers what you have ordered since opening Markings.

## 0.11.2

- An ordered marking cancels the way any job does: with the PDA's cancel tool, or Cancel Task on the floor's menu.

## 0.11.1

- **Markings layer.** Printing over a marking puts the new one on top, up to six deep on a tile. Erase takes everything off the tile; if there are orders waiting on it, it takes those back first.

## 0.11.0

- **Markings are jobs.** Clicking the deck now orders a marking: it shows as a faint copy, and a crew member on Construct duty walks over and prints it. Order from anywhere aboard; nobody has to stand there first. Whoever takes the job fetches a printer if they are not carrying one. Erase takes back an order that has not been printed.
- An emblem can be painted three tiles square, to sit in front of an airlock door, or two. The button beside Paint on Deck switches.
- R with the mouse over the deck turns the marking even while a text box is waiting for letters, and no longer types an R into it.
- The `Reach` setting no longer does anything; there is no reach to set.

## 0.10.0

- Clothing from other mods: a mod can say where its garments take a patch, or that they take none, with a `tinkertailor/patches.json` file in its own folder. See the README.
- Shoulder patches now work on clothing drawn at any picture size, not only the game's own.

## 0.9.6

- Sleeve patches go on the shoulder and upper sleeve only, never down by the elbow.

## 0.9.5

- A sleeve patch is turned a little further round the arm and reaches the sleeve's edge, so no strip of cloth shows beyond it.

## 0.9.4

- A sleeve patch now sits on the outer side of the arm and wraps round it out of sight, so part of its edge may be hidden.
- Patches are shaded, not flat: rounded with the limb, stitching raised and lit from the upper left, a backing in a dark tone of the garment's own colour, and thread tinted a little by the cloth. Chest patches follow the curve of the chest.

## 0.9.3

- A patch on a sleeve now lies along the arm and wraps round it, narrowing toward the edges, and stays between the arm's edges so it never crosses the armpit.

## 0.9.2

- The patch on the paper doll now looks sewn on: matte thread colours on a cloth backing, picking up the garment's own folds, with a thin shadow at its edge.
- It is placed for each garment: on one material, on the upper arm where that works and otherwise the chest, clear of prints and trim, at the largest of three sizes that fits.

## 0.9.1

- A sewn-on patch now shows on the paper doll, on the chest of the garment.

## 0.8.11

- The stitcher has a shorter head and a small curved needle, so it no longer reads as a drill.

## 0.8.10

- The stitcher and the T-Inker are redrawn to sit beside the game's own tools: the same palette, shading and haft proportions. The stitcher is now Gott teal, like Gott's drill and grinder.

## 0.8.9

- T-Inker redrawn: the rear grip is now a closed loop in line with the body, like a hacksaw's, and the top handle has more room under it.

## 0.8.8

- T-Inker redrawn: a contoured grip at the back, a second handle on top, an angled snout, and three pigment bands beside its name.

## 0.8.7

- The T-Inker is redrawn again and is now two tiles wide, like the angle grinder: a ring grip at one end and a print bar with its screen and three pigment windows, in muted colours. It no longer fits a pocket.

## 0.8.6

- R turns the marking under the mouse, the way it turns a part you are placing.

## 0.8.5

- The stitcher's picture sits a pixel in from the left and top of its slot. Its grip is lighter, so it shows against the dark inventory slot.
- New picture for the T-Inker printer: a T-shaped hand tool with a grip on top and a wide print head showing its three pigments.

## 0.8.4

- Wrench: a deeper jaw and a rounded head.

## 0.8.3

- Wrench: filled the notch under the head.

## 0.8.2

- More symbol work: a twelve-toothed cog, the wrench's head moved into line with its handle, a thinner base on the warning triangle, and the fish drawn as an outline.

## 0.8.1

- Redrawn symbols: the gear is now a proper cog, and the fish, shield, wrench and warning triangle are cleaner.
- The emblem's insert list no longer offers the deck-layout stencils (edge and centre lines, hazard edge, corner).
- Saving an emblem now says it is available for use with T-Inker and stitchers.

## 0.8.0

- **The marking tool is now an app in the PDA.** MARK, the printer's right-click entry and Ctrl+G open it there, in the PDA's own frame, with three views: Stencil, Letter and Emblem. The old floating window is still there as a fallback (`PdaApp` off).
- Symbols are shown a page at a time, with MORE to turn the page.
- A diamond border puts its lettering in the corners, where there is room: up to four letters in the bottom two, five to seven starting at the top. It has no room for a registration.

## 0.7.7

- Reworded the emblem's one-line description in the marking window.

## 0.7.6

- Writes a one-off description of the game's PDA screens to `BepInEx\config\TinkerTailor\pda-layout.txt`, as groundwork for moving the marking window into the PDA. Nothing changes in play.

## 0.7.5

- The stencil kit is now the T-Inker Surface Printer, in name as well as description.

## 0.7.4

- New description for the printer: a sealed reservoir of fast-setting solution, pigments mixed on demand, and no refills.

## 0.7.3

- One stitcher, not three: the Gott Portable Stitcher, on the Gott power tool battery. The Halvorson and Weber versions are gone.

## 0.7.2

- MARK in the install menu now sits on a second line. The game's own eight choices are back at their normal size.

## 0.7.1

- One emblem per ship, and one place to make it. The separate "patch" setting is gone: save an emblem and that is what the stitcher sews on.
- Eighteen more symbols for emblems: anchor, skull, rocket, planet, gear, crown, sword, eye, heart, flame, moon, sun, wings, hammer, shield, comet, key, fish.

## 0.6.4

- MARK has moved from the PDA's orders to its install menu, after HULL, HVAC and the rest, with an icon in the game's own style. The row is drawn slightly smaller so nine fit.

## 0.6.3

- Two patches of the same emblem count as the same patch whatever registration is on them.

## 0.6.2

- The emblem's lettering starts as the ship's initials, taken from its name, and can be typed over. "From name" puts it back.

## 0.6.0

- Emblem maker in the marking window: a border, a symbol inside it, the ship's name or initials and, if you want it, the registration. Paint it on the deck or make it the ship's patch.
- Your own art is now imported into the saved game with the Import button, so it travels with the save. The logos folder is only where it is imported from.

## 0.5.2

- A patch belongs to a ship, not the whole fleet: each of your ships has its own.
- You set and sew a ship's patch aboard that ship. On a station, or aboard someone else's ship, the option is not there.
- The wrong patch is one that is not the patch of the ship you are aboard.

## 0.5.0

- New tool: the portable stitcher, in Gott, Halvorson and Weber versions, each taking that maker's battery. Sold at supply kiosks.
- Crew patches. Set the crew patch in the marking window, then sew it onto shirts, coveralls and coats with the stitcher. Unpick to remove.
- A patch keeps the design it was sewn with. Changing the crew patch does not change patches already sewn.
- Greetings notice patches: a small lift when both wear the same one, a small dip when one of your crew wears a patch that is not the crew's.
- Mend worn cloth and bags with the stitcher.
- Jobs that use cloth go faster with a charged stitcher to hand.

## 0.4.4

- Fixed a crash while the game was loading.

## 0.4.3

- A MARK button in the PDA's orders, beside Uninstall, Repair and the rest, opens the marking window.

## 0.4.2

- Right-click the kit and choose Print Markings to open the marking window. The hotkey still works.

## 0.4.1

- Lettering cannot run through a wall or off the ship: the preview goes faint and nothing is painted. Doorways are fine.

## 0.4.0

- Lettering is typed, not picked a letter at a time. Type what the marking should say, choose the size (fine, normal or large: three, two or one character to the tile), and click the deck where it starts. Turn changes which way it runs.
- The window shows the lettering tile by tile before you paint it. Spaces are full width, so add them to centre a label.
- The kit is described as what it now is: a hand-held direct-to-surface printer.
- The single letter, digit and short label stencils are gone from the symbol list. Any already painted stay as they are.

## 0.3.3

- Sunlight counts. A marking the sun reaches through a window or a gap in the hull is lit like one under a lamp, and so is one reached by any other light the game is drawing, such as reflected sunlight from Ad Aspera Per Ostra.

## 0.3.2

- Whether a lamp reaches a marking is now decided by the game's own test for what blocks light. Closed doors block it, open doors and windows let it through.

## 0.3.1

- Luminous paint glows for thirty minutes, not ten. It is fully charged whenever a working lamp can see it and only fades in the dark.
- A lamp has to be in view to count, for luminous and reflective paint alike. One behind a wall does nothing.

## 0.3.0

- **Renamed Tinker & Tailor** (was Wheeler & Wilson while it was being built). Delete `WheelerWilson.dll` from `BepInEx\plugins` if you have it.
- **Paint finishes:** normal, matte, reflective and luminous. Reflective shines back at working lamps. Luminous charges in the light and glows green or yellow-green for about ten minutes after the lights go out.
- **Any colour:** mix your own with three sliders, as well as the seven ready-mixed.

## 0.2.0

- **Painting needs a stencil kit.** The Tinker & Tailor 'Signwriter' is a new hand tool, sold at station supply kiosks. The selected crew member has to carry it, it reaches three tiles' walk from them, and it is used up after 200 markings.
- Settings: `NeedKit`, `Reach`, `Uses`, and `GiveKit` for testing.

## 0.1.0

- First version: the stencil tool. Paint 67 built-in symbols, or your own PNG logos, onto floor tiles in seven colours.
