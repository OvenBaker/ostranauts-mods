# Fender changelog

## 0.4.1

Test build. Not released.

- Stations are now tested on their real hull outline. The game loads a station from a save without one, so a pass near a station could stop your ship dead though the hulls never met. The outline can be drawn on the nav display too.
- The grace after undocking from a station no longer ends the moment the game reloads that station. It lasts until the hulls are apart; from then on, flying back into the station is a collision.
- Fixes an error when a nav marker outlasted the ship it stood for.

## 0.4.0

- Collision damage where the hulls met, driven inward along the line of the hit and growing with the square of the closing speed, counting each ship's turning. The game's own rule does nothing below 200 m/s.
- A hit away from your ship's centre sets it turning.
- The crew log reports the speed the hulls met at.

## 0.3.0

- A ship inside proximity alarm range is identified on the nav display, and its hull is drawn when you zoom in to 2.5 km or closer. Unidentified derelicts used to stay a marker at any range.

## 0.2.2

- The hull test now follows each ship's path since the last check, so a fast ship can no longer pass through another's hull between checks. If the path is too long to follow tile by tile, the game's own circle test decides.

## 0.2.1

- The moving-apart rule now applies only when the hulls cannot be compared. It goes by the ships' centres, and a long hull can be closing on something near its end while the centres draw apart.

## 0.2.0

- Hull outlines: a collision with your ship only goes ahead if the two hulls, as the nav display draws them, are within a tile of each other.
- Ships that are moving apart, neither turning hard, cannot collide.

## 0.1.0

- First version: undocking grace, collisions held to the ships' masses, a collision report in the log, and a rescue key that matches velocity with the nearest station.
