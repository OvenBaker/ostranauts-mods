# Torchship: changelog

What changed for players in each version, newest first. For game version 1.1.0.4.

Nothing has been released yet.

## 0.1.7

Test build. Not released.

- The nav console's course limiter is now a lever with a scale engraved in g: marks at 1, 1.5, 2, 3, 4, 5, 6 and 8, evenly spaced. It moves smoothly and stays wherever it is put; between two marks the limit runs straight from one to the next, so halfway between 6 and 8 is 7 g. A course is plotted to stay within the limit the lever stands at, and the plot's acceleration figure reads the most it will ask, never more than that. The torch safety still holds every plot to 2 g, whatever the lever says. A console starts at 3 g; one set with the old slider keeps its setting. With the reactor not running (an RCS course) the game's own slider is shown instead, and works as before. The marks can be changed in the settings (LimiterPositions, which replaces ThrottleTopG on this drive). By hand with the safety off the plant now steps down at the top of the scale, 8 g, where it used to at 6 g.

## 0.1.5

Test build. Not released.

- Fixed the course plot's acceleration figure reading what the drive gives at the ship's mass when the course is plotted. A torch course flown at a fixed rate pulls harder as the tanks empty, so the figure now reads the most the course will ask: at the end of its burns, when the ship is lightest. On a course already under way it reads the most still to come. Courses plotted before this version, and reloaded, keep the old figure until they are plotted again.

## 0.1.4

Test build. Not released.

- Fixed the labels on the row of keys under the reactor engineering screen's tube running past the keys' faces: each now reads Chinese over English, as the lamps above do, and fits inside its key.
