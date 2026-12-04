# Ad Aspera Per Ostra: Realistic Gas, Heat and Sunlight

Ostranauts mod, BepInEx plugin, version 0.7.5.

Realistic gas, heat and sunlight. "Per aspera ad astra" turned round: to hardship, through Ostra. Your ship's air, tanks, hull and batteries now follow physics, and keeping them alive takes more care.

REQUIRES BepInEx 5 and the "BepInEx Mod Loader" Workshop item (it copies this mod's DLL into BepInEx). Without them the mod does nothing.

EARLY VERSION. The physics works; the balance is still being tuned. Back up your save before trying it.

## Gas
- Air moves between rooms at a rate set by the size of the opening and the rooms, not instantly. A door equalises two small rooms in a few seconds; a vent is slower.
- Gas heats when compressed and cools when it expands. A tank you fill quickly runs hot and reads high, then sags as it cools. A tank you drain gets cold.
- Canisters, bottles and tanks slowly take the temperature of the room they stand in.
- Pressure vessels tolerate 10% over their rated pressure before they are damaged. Pumps have no cutoff, so an unattended fill can still burst a tank.
- Station refills deliver gas at room temperature, to the rated pressure.

## Heat
- Every room has a structure (walls, deck) that holds heat and trades it with the air.
- Outer walls lose heat to space through insulation. Inner walls conduct between rooms.
- Open doors mix air, and heat, between rooms. A room heated only through its doorway sits a little cooler.

## Sunlight
- The sun's direction comes from where your ship really is and which way it points.
- Outer walls facing the sun gain heat, unless the ship itself, a docked ship or station, or a planet or moon is in the way.
- Strength falls with distance: strong at Mercury, about break-even at Venus, weak at Mars and beyond.
- The game's own sun lighting now comes from the true direction and goes out in a planet's shadow.

## Batteries
- Installed ship batteries turn 5% of the energy they charge or discharge into heat.
- Their fans dump that heat into the room's air. In thin air or vacuum the fans do nothing, and a deep recharge will cook the battery. Damage starts at 90 C.
- Recharging at a station does not heat them.

## Seeing it
- Hover a battery, canister, bottle or tank to read its temperature.
- The PDA's heat overlay shows hot batteries and tanks.

## Tuning
Press F8 in game for a plain tuning window: every value as a slider, each part with its own on/off switch, and live readings for the room you are in (air, structure, sun) and your ship's batteries. Settings are saved to BepInEx\config\com.badmojo.ostranauts.adaspera.cfg.

## Saves
Code only, no new items. Safe to add to an existing save and to remove. Structure and battery temperatures are not stored in the save: after loading they start at room temperature.

Development notes, with the reasoning and numbers behind each part, are in [NOTES.md](NOTES.md).
