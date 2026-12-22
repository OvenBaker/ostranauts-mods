# Ad Aspera Per Ostra: ideas for later

A working list, not a promise. The test for each: does it follow from physics the mod already has, does it give the player a decision to make, and does it still feel like Ostranauts? Nothing below the "done" list is built.

"Checked" means the relevant game code or data has been read. "Unchecked" means the idea rests on an assumption that needs reading first.

## Done since this list was first written

- **Equipment heat from electricity** (0.9.7). Installed devices warm their room by what they draw. Reactor parts and the RTG are still stock; see idea 3.
- **Antenna power** (0.9.7 to 0.9.9). One primary, backups on standby, power by distance to traffic control, and an on/off panel. Not on the original list; it came out of measuring where the power went.
- **Idle heaters and coolers** no longer draw their full rate (0.9.7).
- **Landed ships** take sun on the upper hull by day (0.9.3 to 0.9.5).
- **Tooltips** for coolers, heaters and antennas (0.9.8), part of idea 11.

## First tier: closes a gap in what is already there

### 0. Equipment that cooks itself
Every powered device makes heat, wherever it is. Today that heat goes to the room's air, or to the room's structure when there is no air, and a device open to space gives nothing; the device itself has no temperature. It should: a device warms by what it draws, sheds to the air around it and by radiation, and takes damage past a limit, as batteries already do. In vacuum or thin air it would run hot and, with nowhere for the heat to go, cook. Unchecked: which devices the game lets take heat damage, and what limits are fair for each.

### 1. Separate cooling plates from radiator fins
Coolers are heat pumps with a radiator: one unit holds both the cold plate and the radiator, so it has to sit in an outer wall. Splitting them would let a plate cool a room deep in the ship while its fins sit wherever there is shade, and would let fins be sized, added and damaged separately. The 0.9.7 radiator-area setting is a stand-in for this. It needs new parts, so it is the first idea that is not code only. **Built in 0.13.0:** the physics here, the parts in Torchship 0.7.0.

### 2. Hull in an atmosphere
A ship in an atmosphere should trade heat with the air outside instead of radiating to deep space, and its radiators should shed into that air. Checked: the game gives the outside a temperature and pressure from per-body altitude tables. It matters at the Venus cloud cities (about 140 kPa of CO2 at 335 K), which are a fleshed-out part of the game; barely on the Mars surface (0.6 kPa); and nowhere a cold-gas ship can reach. Open: how much the cloud deck dims the sun.

**Built on 2026-12-16 (dev builds 0.19.2 and 0.19.3), released as 0.12.0. Not tested in play.** Gareth asked for three things: radiator efficiency in atmosphere, thermal transfer, and braking heating. One mechanism covers all three: the outside air (pressure, temperature, density from the game's altitude tables, read once a second per ship) presents a temperature and a film coefficient to every outer surface.
- Hull: passes `HullAirU` (2 W/m2/K at one atmosphere, scaled by outside pressure) in series with the film, over the same outer area that radiates. Radiation goes to the sky's temperature, which slides from deep space to the air's own as pressure rises to one atmosphere.
- Radiators: shed into the air as well as by glowing (film times radiator area), and glow at the sky, not at space. Air hotter than the radiator's ceiling means no cooling.
- Braking: air brought to rest on a surface is hotter by 0.85 v2 / 2cp (about 1 K at 50 m/s, 425 K at 1 km/s, capped at 3,000 K), and the film grows with density times speed. Speed counts only while the game is applying drag, so docked and landed ships see still air. `BrakingHeat` scales the rise.
- 0.19.3: the hull's outer skin has its own temperature when fast air heats it (what the air gives equals what the skin glows away), and the hull's radiation exchange is with that skin. This is what carries braking heat in thin air, where the insulation still works and the direct path is near zero.
- Checked against the game's drag (2026-12-16): the J-SLA's drag area is 118 m2, so in the cloud-city layer (1.8 kg/m3) it tops out near 67 m/s on a 1 g torch, as Gareth saw, and 1 km/s there is the game's drag cap of 204 g. Fast air only exists high up: 1 km/s is 4 g at about 200 km (1.1 kPa). So for the hull, g kills long before heat does; the real consequence of braking is on the radiators, which take about 80 kW each at 1 km/s and 200 km and stop cooling.
- Stations and ground stations are left out, as for equipment heat.
- Worked figures for the J-SLA docked at Long Beach (270 K, 92 kPa): about 1.4 kW per kelvin through the hull, so 36 kW lost at 295 K inside; time constant about six hours. A radiator at 400 K sheds 12.7 kW there against 7.8 kW in vacuum.
- Not done: sunlight dimmed by cloud, crew and loose tanks outside, exterior equipment damaged by hot flow, the heat view showing outside air.

### 3. Fusion reactor and RTG heat
Reactor parts and the RTG are still stock fixed-temperature surfaces, unrelated to the power involved. Tie reactor-room heat to what the reactor is doing, and let the cryo system reject it. An RTG makes heat as a side effect of power whether or not the power is drawn, so it would be a fixed leak into its room. Needs its own pass; the reactor has its own abstract core temperature already.

### 4. Temperatures that survive a save
Room structure and battery temperatures reset on load. A small data file defining persistent values would fix that. It would be the mod's first non-code content, which slightly weakens "safe to remove".

### 5. Antenna panel reachable from inside
The on/off panel uses the antenna's repair point, which is outside the hull. Give the panel its own access point a tile or two inboard, and consider a signal input so a switch or alarm can drive it.

## Second tier: new decisions for the player

### 6. Pump work
Pumping against a pressure difference should cost more power the bigger the difference, and a pump should have a limit to the ratio it can reach. Filling a nearly full tank becomes slow and expensive; airlock pump-down tails off. Checked: pumps move a fixed volume per tick at a fixed 274 W.

### 7. Fire coupled to heat and pressure
A fire should heat its room's air and structure, raise pressure, and burst nearby tanks. Venting a room should both starve the fire and dump the heat. Checked: fire exists as an item and the burst margin already makes hot rooms dangerous to tanks. Unchecked: how the stock fire heats anything.

### 8. Windows
A window wall should lose more heat than insulated hull and let sunlight straight in. A sunlit window warms the room; a shaded one chills it. Checked: three window wall types exist.

### 9. Crew body heat
Each person adds about 100 W to the room they are in. Small alone, noticeable in a crowded sealed room with the heater off. Follows from equipment heat.

### 10. Battery behaviour
Charging loses more than discharging (real lithium-oxygen cells are like this); a battery past about 180 C catches fire and, carrying its own oxygen, keeps burning in vacuum; a very cold battery delivers less. Discussed and deferred.

### 11. Decompression rate
Room-to-vacuum flow still uses the stock rule. A proper flow limit would make a small hole a slow leak and a blown door a fast one, in step with room-to-room flow.

### 11b. RCS propellant heating
The game multiplies RCS thrust by 100 and calls it cold gas. Heating the propellant electrically to about 2,000 K would be an honest power sink that scales with manoeuvring and not with time (about 0.5 kWh per kg; a pod's full tank is about 370 kWh), with the heat leaving through the nozzle. It explains only a small part of the factor and contradicts the game's description. Discussed and left for now.

### 11c. Sorbent cartridges that fill and are baked clean
The CO2 scrubber is described (0.13.17) as a regenerable unit: a sorbent cartridge soaks up CO2 and the scrubber heats it to drive the CO2 out to the outlet. Today that is text only. The scrubber still strips its own room's air directly, and a cartridge never fills. The plan, as set by Gareth on 2026-12-14 and deliberately not built yet:

- A cartridge absorbs CO2 from the room it sits in, with no power, and holds about one person's output for a day. It shows how full it is.
- The scrubber takes several cartridges. It starts a cycle when one of them reaches 80% full, runs for 5 minutes, and clears every cartridge in it to empty, sending the CO2 to the outlet.
- The scrubber's inventory is locked while a cycle is running.
- Loose cartridges can be left in rooms the scrubber's air does not reach (closed cabins, far compartments), and a crew duty in Able Spacer carries full ones to the scrubber and fresh ones back.

Checked: the scrubber only draws from the room at its intake; other rooms rely on air moving through doors and vents (a two-to-one spread in CO2 between rooms in the J-SLA save). The game has a cartridge wear rule (an eighth of a point per use, out of five) that nothing calls for the ship scrubber, and the scrubber's gas rule sets no requirement for a cartridge. Unchecked: whether the scrubber's slot can be made to hold more than one cartridge, and how to lock an inventory. Decided since: once cartridges do the absorbing, the scrubber stops stripping room air on its own and only bakes cartridges clean.

Holders: whether a cartridge sits passively or in a holder with a small fan is not worth a game distinction (Gareth, 2026-12-14). The choice offered to the player is between two kinds of cartridge instead: a single-use lithium hydroxide one, which soaks up CO2 until spent and is thrown away, needing no scrubber and no power; and the reusable sorbent one, which needs the scrubber to bake it clean. Unchecked: prices, capacities and where each is sold.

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
- Log RCS propellant use, to size idea 11b if it is ever wanted.
- A proper roof rule for crew on a landed ship; the walled-in test is a guess.

### 11d to 11g. The fusion torch
Moved out on 2026-12-16: the drive, fuel weight, the reactor controls and the engineering screen are now the Torchship mod, with their notes in `Torchship/ROADMAP.md`. The fuel economy settings (He3 and heavy water prices, wreck helium, kiosk buy-back) went with it, and the water price override was dropped. Ad Aspera no longer contains any of it. Dev builds 0.12.x to 0.19.4 were never released; the next release after 0.11.5 is 0.12.0.
