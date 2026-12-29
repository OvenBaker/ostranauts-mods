# Logbook: changelog

What changed for players in each version, newest first. For game version 1.1.0.7 (also runs on 1.1.0.4).

## 0.2.5

Test build. Not released.

- Tracking Mode's fix for the map looking ahead (`TrackingLookAhead`) has moved to Flight Plan 0.4.0, which draws the whole map at the later time. Update both together. An old `TrackingLookAhead` line in the config does nothing.

## 0.2.4

Test build. Not released.

- Fixes a stock bug: with the DUHRT tomographer module fitted to the nav console, targeting a distant wreck or station gave an error and left the last asteroid's figures on its screen. It now shows its blank page.

## 0.2.3

Test build. Not released.

- The item trace (`Debug`, `TraceMade`) is now off unless you set it. It had been left on, and wrote a block of call lines to the BepInEx log every time a TV changed channel. A config file still holding its old setting (`Backpack,ItmTV,WristPDA`) is switched off. When you do set it, it records only items newly made: a TV changing channel, or anything else that only changes form, is not a new item.
- The `Debug`, `TraceMade` item trace no longer fires for the kit given to people and AI ships' crews as the game makes them (a hauler being generated, say), nor for items made on a ship that is not yours or docked to yours. It still records items made on or beside your ship in play, and its call chain is shorter: repeated lines (the loot tables calling themselves) are shown once, without the IL offsets.

## 0.2.1

Test build. Not released.

- Fixes a stock bug (game 1.1.0.4): with the nav map looking ahead in time, Tracking Mode lost what it was following, in every position of the knob. The map now stays on the tracked ship, station or target. Only the view changes. Setting: `TrackingLookAhead`.

## 0.1.2

Test build. Not released.

- The nav console's target readout tags the target's ID with when you were last aboard: [5h] or [3d] since you were last aboard, [docked] if you docked but never went aboard, [here] if you are aboard now. Nothing for ships you have no record of. It shows once the target is identified, like the other identity lines. The game already kept this record; Logbook just shows it.
