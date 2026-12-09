# Waterboy

**Refill your sinks from station water.** Version 0.1.0, for game version 1.1.0.4.

In the stock game a sink holds 6 L and cannot be refilled; its own description says to throw the unit away and buy another. This mod lets you top it up while docked at a station.

> **Untested.** This version compiles against the game and is built from reading its code and data. It has not been played yet.

## Install

- **Manual:** copy `Waterboy.dll` into `BepInEx\plugins`. Needs BepInEx 5.

It has loaded if the BepInEx log (`BepInEx\LogOutput.log`) contains "Waterboy 0.1.0 loaded."

## Using it

Dock at a station. Two actions appear on every installed sink on your ship:

- **Refill Water** fills that sink.
- **Refill All Water** fills every sink aboard, and every flask, pouch or bottle aboard that is empty or holds only water. That includes ones your crew are carrying.

A crew member walks to the sink and the water is drawn. The station charges by the litre, to your own account. If the money runs out part-way, you get what you could pay for.

The actions go away when you undock.

## Details

- **Water is the game's own.** A sink is a container of quarter-litre water rations, 24 to a full sink. The refill adds rations until the container is full.
- **Price.** $20 a litre by default, so $120 for an empty sink. For comparison, a new sink with 5.75 L in it lists at $234.
- **Only at stations.** Being docked to another ship or a derelict does not count. A station's own sinks are not offered.
- **Bottles that hold something else are left alone.** A flask with vodka in it stays as it is.

## Settings

In `BepInEx\config\com.badmojo.ostranauts.waterboy.cfg`:

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | on | Offer the actions. |
| `PricePerLitre` | 20 | What the station charges. 0 = free. |
| `Flasks` | on | Refill All also fills flasks, pouches and bottles. |

## Saves

Code only, no new items. The water is ordinary game water, so it stays if you remove the mod.
