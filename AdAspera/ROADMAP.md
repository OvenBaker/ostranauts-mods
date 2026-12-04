# Ad Aspera Per Ostra: ideas for later

A working list, not a promise. The test for each: does it follow from physics the mod already has, does it give the player a decision to make, and does it still feel like Ostranauts? Nothing here is built.

"Checked" means the relevant game code or data has been read. "Unchecked" means the idea rests on an assumption that needs reading first.

## First tier: closes a gap in what is already there

### 1. Equipment heat from electricity
Every powered device turns the power it draws into heat in its room, replacing the stock fixed-temperature glows. The game already records real wattage for everything (nav station 2 kW, radar 7 kW, big scrubber 4 kW). Hull loss is only a few hundred watts per room, so a working ship would need active cooling, as real spacecraft do. Checked: power draw goes through one function. Batteries already work this way.

### 2. Coolers as heat pumps with a radiator
Today a cooler venting to vacuum makes heat vanish. Give it a radiator: what it can reject depends on the radiator's temperature and on whether it is in sun or shade, and moving heat costs electricity. This is what makes idea 1 playable, and it makes ship heading matter: point the radiator away from the sun. Checked: the stock cooler moves heat from one side to the other. Unchecked: how it decides which side is which.

### 3. Hull in an atmosphere or on the ground
The hull currently always radiates to deep space. A ship in an atmosphere should trade heat with the air outside, and a ground station's deck sits on rock, not vacuum. There are 20 ground stations (Mars, Luna, Ceres, Europa, Ganymede, Deimos, 1036 Ganymed), so OKLG itself is affected. Checked: the game gives the outside a temperature and pressure taken from the local atmosphere. Unchecked: where atmosphere temperatures are defined.

### 4. Fusion reactor heat
Reactor parts are still stock fixed-temperature surfaces, unrelated to the hundreds of kilowatts involved. Tie reactor-room heat to what the reactor is actually doing, and let the cryo system reject it. Needs its own pass; the reactor has its own abstract core temperature already.

### 5. Temperatures that survive a save
Room structure and battery temperatures reset on load. A small data file defining persistent values would fix that. It would be the mod's first non-code content, which slightly weakens "safe to remove".

## Second tier: new decisions for the player

### 6. Pump work
Pumping against a pressure difference should cost more power the bigger the difference, and a pump should have a limit to the ratio it can reach. Filling a nearly full tank becomes slow and expensive; airlock pump-down tails off. Checked: pumps move a fixed volume per tick at a fixed 274 W.

### 7. Fire coupled to heat and pressure
A fire should heat its room's air and structure, raise pressure, and burst nearby tanks. Venting a room should both starve the fire and dump the heat. Checked: fire exists as an item and the burst margin already makes hot rooms dangerous to tanks. Unchecked: how the stock fire heats anything.

### 8. Windows
A window wall should lose more heat than insulated hull and let sunlight straight in. A sunlit window warms the room; a shaded one chills it. Checked: three window wall types exist.

### 9. Crew body heat
Each person adds about 100 W to the room they are in. Small alone, noticeable in a crowded sealed room with the heater off. Fits with idea 1.

### 10. Battery behaviour
Charging loses more than discharging (real lithium-oxygen cells are like this); a battery past about 180 C catches fire and, carrying its own oxygen, keeps burning in vacuum; a very cold battery delivers less. Discussed and deferred.

### 11. Decompression rate
Room-to-vacuum flow still uses the stock rule. A proper flow limit would make a small hole a slow leak and a blown door a fast one, in step with room-to-room flow.

## Third tier: making it visible in the game's own style

### 12. A thermal panel instead of the F8 window
The tuning window is a debug tool. A wall-mounted readout in the style of the battery panel (room air, structure, sun load) would let players see what is going on without it.

### 13. Signals for heat and pressure
Battery over-temperature and tank over-pressure alarms, built as Signals plates. The two mods would then cover each other: one adds the hazard, the other warns of it.

### 14. Suit readout
Sun or shade, and how hard the cooling is working, on the helmet display.

## Considered and left out

- **Cold embrittlement.** Out of scope: not a vanilla feel.
- **Real-gas behaviour.** At canister pressures nitrogen departs from the ideal gas law by about 30%. Correct, invisible to the player, and it would change every tank's contents.
- **Humidity and condensation.** The game does not model water.
- **Thermal expansion and stress.**
- **Partial eclipse and reflected planet light.** Small effects for the cost.
- **Solar panels.** The stock game has none. If a panel mod is installed, sun distance, facing and shadow could drive its output, but that is integration with someone else's mod.

## Housekeeping

- A timing readout, to measure what the mod costs per frame instead of estimating it.
- Play testing of everything marked untested in the README.
