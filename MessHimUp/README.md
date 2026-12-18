# Mess Him Up

**Hand a fight to your crew member.** Version 0.1.0, for game version 1.1.0.7 (also runs on 1.1.0.4).

In the stock game a fight is a click per blow: choose an attack, the game pauses when it lands, choose the next. This mod adds one command. Give it on the person you want dealt with and whoever you have selected fights on their own, choosing each move with the game's own combat AI, until the target is down.

> **Untested.** This version compiles against the game and is built from reading its combat code. It has not been played yet.

## Install

- **Manual:** copy `MessHimUp.dll` into `BepInEx\plugins`. Needs BepInEx 5.

It has loaded if the BepInEx log (`BepInEx\LogOutput.log`) contains "Mess Him Up 0.1.0 loaded."

## Using it

1. Select the crew member who is to do the fighting. That can be your own character.
2. Right-click the target and choose **Mess Him Up** (or Her, Them, It).
3. They close in and attack, move after move, without the game pausing for each one.

It ends when:

- the target is unconscious, has surrendered or is dead;
- your fighter is knocked out;
- you choose **Call Off the Fight** on the target;
- you give the fighter any other order from the right-click menu, including walking somewhere.

Quick-bar attacks do not end it, so you can still throw in a move of your own.

## What it does and does not do

- **Moves are the game's.** Each one is picked the way a stock NPC picks when it has decided to fight: from the fighter's available attacks (fists or whatever they are wielding), takedowns, and getting back up. Skill, stamina, wounds and weapons all count exactly as they do in stock.
- **No fear.** A stock NPC weighs up morale and may back off, hold position or run. A fighter you have set on someone does not. They stop when you say or when it is over.
- **It is still an assault.** Every blow carries the game's usual consequences: crimes, witnesses, reputation, the target's friends joining in.
- **It does not finish people off.** The fight stops when the target is down. Killing blows remain yours to order.
- **One target at a time.** Setting a fighter on someone new drops the previous target.

## Settings

In `BepInEx\config\com.badmojo.ostranauts.messhimup.cfg`:

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | on | Offer the command. Off drops any fight already handed over. |
| `NoPause` | on | No automatic pause after each move, or each incoming attack, while the selected crew member is in a handed-over fight. |
| `Defend` | off | Let the fighter also choose to block or dodge. |
| `TakeOver` | on | Any other order from the right-click menu calls the fight off. |

## Saves

Code only, no new items. A fight in progress is kept in the save. Remove the mod and the game drops it on load.
