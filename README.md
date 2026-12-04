# Ostranauts mods by BadMojo

Two BepInEx mods for [Ostranauts](https://store.steampowered.com/app/1022980/Ostranauts/) (built against game version 1.1.0.4).

| Mod | What it does |
|---|---|
| [Signals](Signals/) | Tunable O2, N2 and CO2 alarms and a tunable thermostat, on a small control plate beside each panel. |
| [Ad Aspera Per Ostra](AdAspera/) | Realistic gas, heat and sunlight: room-to-room air flow, compression heating, hull heat loss, sunlight with shadows and eclipses, and batteries that can overheat. |

Both are code only: no new items, safe to add to or remove from an existing save.

## Installing

Both mods are on the Steam Workshop. They need:

1. **BepInEx 5** (x64) installed in the Ostranauts game folder.
2. The **BepInEx Mod Loader** Workshop item, which copies each subscribed mod's DLL into BepInEx.

To install by hand instead, put the mod's DLL in `Ostranauts\BepInEx\plugins`.

## Building

Each mod is a single C# file compiled against the game's own assemblies and BepInEx. `build.sh` shows the compiler call; point `GAME` at your Ostranauts folder (with BepInEx installed) and run it. It needs the .NET SDK for its C# compiler, and writes the DLLs to `out/`.

No game code or assets are included in this repository.

## Status

Ad Aspera is an early version: the physics works and the balance is still being tuned. Back up your save before trying it.

## Licence

MIT. See [LICENSE](LICENSE).
