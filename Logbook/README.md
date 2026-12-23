# Logbook

**Small corrections and notes for the nav console.** Version 0.2.4, for game version 1.1.0.7 (also runs on 1.1.0.4). Needs BepInEx 5. Not on the Workshop.

## Tracking Mode holds its target when the map looks ahead

A fix for a stock bug (seen in 1.1.0.4, still there in 1.1.0.7). Run the nav map forward in time and the thing Tracking Mode is following slides off the map, whichever position the knob is in, because the game follows where it is now while drawing it where it will be. With Logbook the map stays on it. Only the view changes: the target, the readouts and plotted courses are as they were. Setting: `TrackingLookAhead` under Fixes.

## The visit note

Shelved as a feature, still in the build: the game already marks docked ships with the known icon and their ID, and the readout has no room for more.

Select an identified ship or station on the nav console and the target readout notes beside its ID when you were last aboard, or that you docked but never went aboard. The game already records this for every ship; nothing showed it.

A fix for another (seen in 1.1.0.13). With the DUHRT tomographer module fitted, targeting a distant wreck or station gave an error; it now shows the module's blank page.

It has loaded if the BepInEx log (`BepInEx\LogOutput.log`) contains "Logbook 0.2.4 loaded".

## Settings

In `BepInEx\config\com.badmojo.ostranauts.logbook.cfg`:

| Setting | Standard | What it does |
|---|---|---|
| `Enabled` (General) | on | Show when you were last aboard a target in the nav console's target readout. |
| `TrackingLookAhead` (Fixes) | on | Tracking Mode keeps its target in view while the nav map looks ahead in time. Off = the game's own behaviour. |
| `TraceMade` (Debug) | empty | For chasing duplicated items: kinds of item, as comma-separated fragments of their names (for example `Backpack,ItmTV,WristPDA`). Each time the game makes a new item of one of these kinds on or beside your ship, the BepInEx log records what made it. Items loaded from a save, and items that only change form (a TV changing channel), are not recorded. Empty = off. |
