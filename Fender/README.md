# Fender

**Being bumped by another ship no longer flings yours across the system.** Version 0.3.0, for game version 1.1.0.4. Untested in play.

The game treats every ship as a circle sized to the ship. Two ships collide when their circles overlap, whatever their hulls look like, so a large or long ship collides with things that are visibly clear of it. Three things then go wrong:

- A ship that has just undocked from you starts inside your circle. The game spares AI ships from colliding with the ship they have just left, but not when that ship is yours.
- Every moment of overlap pushes both ships apart by the same distance, whatever they weigh.
- Some paths through the collision set your velocity outright, with no regard to mass.

## What it does

- **Hull outlines.** When the game says another ship has hit yours, the two hull outlines are compared, built the same way the nav display draws them. If no part of either hull is within a tile of the other, there is no collision.
- **Moving apart.** Only when a ship's hull outline is not known: two ships that are moving apart, neither turning hard, cannot collide.
- **Proximity reveals.** A ship close enough to set off your proximity alarm is identified on the nav display, and its hull is drawn when you zoom in to 2.5 km or closer. Without this an unidentified derelict stays a marker however close you are, and you cannot see the hull you are trying not to hit.
- **Undocking grace.** A ship that has just undocked from yours cannot collide with you until it has moved clear of your circle, or ten minutes have passed.
- **By mass.** After any other collision, the change to your ship's speed is held to the most a perfectly elastic collision between the two masses could cause, and the push apart is shared by mass. A patrol boat can still bump a freighter; it cannot launch it.
- **A report.** Each collision involving your ship writes a line to the BepInEx log: both masses, the closing speed, and what was changed.

## Rescue

If you have already been flung, **Ctrl+Shift+M** sets your ship's velocity to that of the nearest station. This is a cheat, there to undo a bad collision. It does not move your ship, so you will still be wherever the collision sent you.

## Install

Needs BepInEx 5. Copy `Fender.dll` into `BepInEx/plugins`.

## Settings

`BepInEx/config/com.badmojo.ostranauts.fender.cfg`

| Setting | Default | |
|---|---|---|
| `Enabled` | true | Master switch. |
| `UndockGrace` | true | No collisions with a ship that has just undocked from you. |
| `Hulls` | true | Compare hull outlines before allowing a collision with your ship. |
| `HullMargin` | 1 | How close two hulls may come before it counts as touching, in hull tiles. |
| `Parting` | true | When hulls cannot be compared, ships moving apart cannot collide. |
| `ProximityReveals` | true | Ships inside proximity alarm range are identified and their hulls can be drawn. |
| `ByMass` | true | Hold collision results to what the masses allow. |
| `Report` | true | Log each collision involving your ship. |
| `MatchKey` | Ctrl+Shift+M | Match velocity with the nearest station. |

## Saves

Nothing is stored in the save. Safe to add or remove at any time.
