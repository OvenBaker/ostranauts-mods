# Waterboy

**Buy water at the station's resupply kiosk.** Version 0.3.0, for game version 1.1.0.7 (also runs on 1.1.0.4).

In the stock game a sink holds 6 L and cannot be refilled; its own description says to throw the unit away and buy another. This mod adds water to the station service screen, the same one you use for O2, N2, fuel and power.

> **Untested.** This version compiles against the game and is built from reading its code and data. It has not been played yet.

## Install

- **Manual:** copy `Waterboy.dll` into `BepInEx\plugins`. Needs BepInEx 5.

It has loaded if the BepInEx log (`BepInEx\LogOutput.log`) contains "Waterboy 0.3.0 loaded."

## Using it

Open the station's resupply kiosk as usual. Under life support there is a **Potable Water (L)** line, showing the litres aboard and the litres your ship can hold. Drag its slider, check the total, and submit with the rest of your order. The water goes into your sinks, then into any flasks, pouches and bottles aboard.

## Details

- **A line of its own.** The water line is added under nitrogen. It is counted in the life support subtotal and the total, checked against your funds with the rest of the order, and paid as its own entry on the station's bill. The kiosk's unused "blackwater" line (sewage) is left exactly as it is.
- **Water is the game's own.** A sink is a container of quarter-litre water rations, 24 to a full sink. Delivery adds rations until what you bought is aboard.
- **Price.** $20 a litre by default, so $120 for an empty sink. For comparison, a new sink with 5.75 L in it lists at $234.
- **What counts as a water store.** Every installed sink on the ship, plus any flask, pouch or bottle aboard that is empty or holds only water, including ones your crew are carrying. A flask with vodka in it is left alone and not counted.
- **Rounding.** Water comes in quarter litres. The slider is continuous, so what arrives is rounded to the nearest quarter litre.

## Settings

In `BepInEx\config\com.badmojo.ostranauts.waterboy.cfg`:

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | on | Sell water at kiosks. |
| `PricePerLitre` | 20 | What a station charges. 0 = free. |
| `Flasks` | on | Count and fill flasks, pouches and bottles as well as sinks. |

## Saves

Code only, no new items. The water is ordinary game water, so it stays if you remove the mod.
