# Able Spacer: lamps, batteries and garbage chute

> **The chute became a furnace (22 Dec 2026).** After stage 2 was built the author decided against throwing solid rubbish
> into space, where it is a hazard to ships: "Combination garbage shredder and electric furnace." The chute was replaced,
> not kept beside it. The furnace is `ItmAsWasteFurnace01` with the condition `IsAsWasteFurnace`; its order is Burn, its
> settings `Furniture/GarbageFurnacesSold` and `Furniture/FurnaceEnergyPerKg`, and stage 3's is `Hauling/TrashToFurnace`.
> No special case for metals, on the author's word. How it works is in [the README](../README.md) and HANDOVER.md. Below,
> read "furnace" for "chute" and "Burn" for the lever; the parts on air, stations and atmospheres no longer apply.
>
> **The Gott work lamp became a Halvorson one (22 Dec 2026).** The author: "Gott make small tools, the kind you'd use in a
> workshop environment. Halverson make the welder, and nothing else uses their battery." It has `IsHalvorson`, takes the
> welder battery (`IsBatteryWelder01`), is drawn in Halvorson red, and its setting is `Lamps/HalvorsonWorkLampsSold`.
>
> **There are two shoulder lamps (22 Dec 2026).** Gott's small one and a bigger one by Halvorson, each "a short (reduced
> capacity) rechargeable battery with an LED cluster on the end", charged in its maker's charger.

A brief for an agent with this repository, the game folder and Codex. It covers the code, the art and the
checks. Written 22 December 2026 against game 1.1.0.13; nothing in it is built yet.

Read [CLAUDE.md](../../CLAUDE.md) first; its rules apply here and are not repeated, apart from these:

- Work on `dev`, pull before you start and before each push (other sessions push there). Commit as BadMojo with
  no AI marks of any kind. Never force-push.
- You cannot run the game. The author plays and tests. For every claim about play, say whether it was read in
  code, tested outside the game, or is untested.
- Nothing from the game goes into this repository, and that includes stock pictures used as references.

## What the author asked for

> "I would like work lamps with rechargeable batteries; and I need a garbage dump chute."
>
> "It would be fine if the game didn't insist on creating repair jobs for fucking batteries."
>
> "I'm not sure this is the right direction, just clipping a giant work lamp to your suit. But a shoulder lamp?"

The last is about Valtora's Hands Free Lamp, which puts the stock work lamp on a suit. Its author has stopped
maintaining it. We build our own item instead of taking the mod over.

## Order of work

| Stage | What | Version |
|---|---|---|
| 1 | Battery wear jobs; shoulder lamp; Gott work lamp; their art | Able Spacer 0.11.24 |
| 2 | Garbage chute and its art | Able Spacer 0.11.25 |
| 3 | Crew carry rubbish to the chute | Quartermaster, next version |

Finish, test, build and hand over each stage before the next. If those numbers are taken when you start, use
the next free ones. Neither mod may need the other: Quartermaster finds the chute by a condition in its data.

Paths under WSL are normally `/mnt/e/Root/Games/SteamLibrary/steamapps/common/Ostranauts` for the game
(`GAME`), with its data in `Ostranauts_Data/StreamingAssets/data` and pictures in `.../StreamingAssets/images`.
The author's own decompile is `Decompile_Main` in the game folder. The 1.1.0.4 and 1.1.0.7 decompiles are in the
reference pack described in [HANDOVER.md](../../HANDOVER.md). Line numbers below are from our 1.1.0.13 decompile,
so search by name if yours differ.

---

# Stage 1: batteries and lamps

## 1A. No wear jobs for hand-held batteries

**Now.** Auto-task lists a "restore" job for anything at 95% condition or worse (`CondOwner.GetIsLikeNew`, used
by the private `CondOwner.InsertUndamage`). Batteries lose a little condition each time a tool draws on them, and
found or salvaged ones start worn. Able Spacer 0.11.23 made this worse: `StorageRepair` lets crew restore things
kept in racks and lockers, and exempts only the disposable battery.

**Wanted.** Crew on auto-task never restore wear on a hand-held battery. They still repair one that is broken
(its `Dmg` form). The player can still order a restore by hand. Ship batteries and the portable ship battery are
unchanged.

**How.** Harmony prefix on `CondOwner.InsertUndamage` (private; present in 1.1.0.4, 1.1.0.7 and 1.1.0.13): skip
when `doRepair` is false and the item is one of these.

| Condition | Battery |
|---|---|
| `IsBatteryDisp01` | Azul disposable |
| `IsBatteryDrill01` | Gott power tools |
| `IsBatteryWelder01` | Halvorson power tools |
| `IsBattery04` | Weber laser torch |
| `IsBatteryEVA` | Bingham EVA suit |

Do not patch `GetIsLikeNew` itself: the time-skip repairs (`GUIFFWD.UndamageParts`) read it too. Leave the existing
`SkipDisposableBatteries` setting working as it does.

**Setting.** `Upkeep/RestoreBatteriesBelow`, percent, 0 to 95, default **0** (never). At 50, crew restore a battery
once it is under 50%. The setting exists because wear matters: `Powered.PowerStoredMax` is the rated charge times
the condition, so a battery at 40% condition holds 40% of its charge. Say so in the README.

## 1B. Shoulder lamp

A small lamp with its own clip on the shoulder of every space suit. New item: `ItmAsShoulderLamp01` (off) and
`ItmAsShoulderLamp01On`.

**What the player gets**

- A wide beam ahead with a soft glow at the feet, shorter than an EVA suit's own headlight, so a work lamp on the
  floor is still the way to light a room.
- Both hands free. It stays clipped to the suit when the suit is hung up.
- A sealed cell, about 24 hours of light. No battery item. The whole lamp goes in the Gott battery charger.
- Most use to the plain Pressure Suit and the Respirator Suit, which have no light at all. EVA suits and the
  Guanghan suit have a headlight while switched on.

**Data**

| | Value | Why |
|---|---|---|
| Mass, price | 0.4 kg, 95 | Stock work lamp: 3.5 kg, 68 |
| Size | 1 x 1, `IsPocketable`, `IsSolid`, `IsHandheld` | |
| Draw | 6.25e-8 a second | Same as the stock lamp (`WorkLamp01`) |
| Cell | `StatPower` and `StatPowerMax` 0.0054 | 24 h at that draw |
| Power conditions | `IsPowerStorage`, `IsPowerObservable`, ticker `Power`, own `jsonPI` | Needed to charge and to show charge |
| Beam reach | 8 | EVA headlight 12, held work lamp 9, wrist PDA 5 |
| Condition | `IsAsShoulderLamp`; **not** `IsWorkLamp01` | See traps |
| Wear | `IsSolidState`; no restore job | See traps |
| Sold | wherever `ItmToolWorkLamp01New` is sold (17 supply kiosk lists), 2 to 4 | Reuse the seller code the rack and locker use |

**The slot.** New slot `asShoulder`, "Shoulder Clip", one item, `bCarried` true, no auto-slot. Add it at load to
`aSlotsWeHave` on every suit form with `IsEVASuit` or `IsPSSuit`, including the `Off` and `Dmg` forms (16 in
stock); suits made as overlays of those inherit it. The lamp's `mapSlotEffects` cover `heldL`, `heldR` and
`asShoulder`. Give the slot its own small hitbox picture at the shoulder: the stock `armUpperL` one is used for
wounds.

Hands Free Lamp adds its `beltlamp` slot the same way and says suits in existing saves gain it on load. Its data
(`steamapps/workshop/content/1022980/3768331808/`) is a working example of a lamp in a suit slot. It is MIT-licensed;
if you copy anything, keep its notice and credit Valtora.

**The light.** `Crew.AddLight` is public. Call it in a postfix on `Crew.AddLamps` with our own name, the stock light
`HeadLamp` and the stock cookie `ItmLitCone04`, which is already a wide beam with a glow at the feet. Pass
`skipOverride: false`, so it behaves like the stock headlight and goes dark where a fixed light already lights
them. `Crew.SetVis(name, 8)` turns it on at reach 8 and `SetVis(name, 0)` turns it off.

**Charging.** Read in code, not yet run: a charger tops up whatever is inside it that passes its power-source test,
and the Gott charger names none, so it uses the default `TIsPowerStorage`. A lamp with that condition and its own
`jsonPI` should charge. Only the container's filter stops it going in. Rate: each second it gains 0.1% of what is
missing, so roughly 50 minutes to 95%.

**Crew on auto-task.** The lamp goes on when Able Spacer, the game or an order seals the helmet, and off when the
helmet comes off. Act only at that moment, so a switch the player throws in between stands. With auto-task off, never
touch it.

**Settings.** `Lamps/ShoulderLampsSold` (on), `Lamps/ShoulderLampAuto` (on), `Lamps/ShoulderLampReach` (8; 4 to 12).

**Not in this version.** Crew taking lamps to the charger by themselves. Do not build it; note it in HANDOVER.md as
offered.

## 1C. Gott work lamp

The rechargeable floodlight: `ItmAsWorkLamp01` and `ItmAsWorkLamp01On`, copied at load from `ItmToolWorkLamp01` and
its `On` form. Gott brand (`IsGott`, not `IsPhoebus`), 4.0 kg, 140 without a battery.

- Container filter `TIsFitContainerDrill01Battery`, so it takes the drill's battery and nothing else.
- Own power info: the stock one with a new power-source test asking for `IsPowerStorage` and `IsBatteryDrill01`. At
  the stock draw a full battery lasts about 256 hours, against 22 for one disposable.
- Light, held pictures, throw and jobs as the stock lamp.
- Sold beside the stock lamp, with a battery in it. Setting `Lamps/GottWorkLampsSold` (on).
- The stock Phoebus lamp is unchanged.
- The tool rack takes it (add its condition to the rack's list).

## Traps in stage 1

Each was found by reading the game's code or data.

1. **`SetVis` is not called for new conditions.** `CondOwner.AddCondAmount` calls it only for six hard-coded names,
   so a condition of ours on the wearer lights nothing. Do not patch `AddCondAmount`: it is one of the busiest
   routines in the game. Set the light from the lamp's own state (in the shoulder slot, and on), checked when it
   is slotted, unslotted or switched, and about twice a second per crew member to cover loading and anything missed.
2. **The other crew lights are moved by hand.** `Crew.Update` sets each stock lamp's position and rotation every
   frame and `Crew.SetData` rescales its sprite. Ours needs both, in postfixes, and only while lit.
3. **Do not reuse the arm lamps.** `IsCrewArmLLamp` is the wrist PDA's glow; `IsCrewArmRLamp` is what Hands Free Lamp
   uses.
4. **Toggling can turn our lamp into a stock one.** "Toggle Power" (`ACTTogglePower`) runs the first switch in
   `aInverse` whose test passes, and the stock ones test only `IsWorkLamp01`. The shoulder lamp must not have that
   condition. The Gott lamp needs its own condition (`IsAsWorkLamp`), with `TIsWorkLamp01On` and `TIsWorkLamp01Off`
   made to forbid it. Add our four switches to `aInverse`.
5. **Hands Free Lamp and the Gott lamp.** That mod accepts anything with `IsWorkLamp01`. If the Gott lamp keeps the
   condition it may be clipped by that mod too; check its clipped and unclipped forms still switch correctly. If
   they do not, drop the condition and teach the rack ours instead.
6. **Every switch wears the item** by 1/8000 of its life (`ModeSwitchInternal`) unless it has `IsSolidState`.
7. **The cell's charge must survive switching.** On and off are two different items. Persistent conditions are copied
   across and the portable battery relies on it, but test it: a lamp that refills when toggled is an obvious cheat.
8. **Do not widen `TIsFitContainerDrill01Battery`.** The drills, grinder and soldering iron use it as well, and would
   accept a lamp as a battery. Give the charger's five forms a new filter: that test, or `IsAsShoulderLamp`.
9. **The charger's "full" picture** is chosen by `IsBatteryDrill01` inside it (`mapAltItemDefs`). Add ours, so a lamp
   on charge shows as something in the charger. The stock full picture will do.
10. **Suits change form too** (on, off, damaged). If any form lacks the slot, the lamp drops off at the switch.
11. **Able Spacer's own outfit code** moves suits on and off crew and in and out of lockers, and reads their slots for
    bottles and batteries. Check the lamp is carried along and never taken for a suit battery: it has
    `IsPowerStorage`, so every search on that condition alone needs a look, in the mod and in the game.

---

# Stage 2: garbage chute

A bulkhead hatch that throws rubbish out of the ship. Stock has nothing like it: only bodies, robots and signal
beacons can be jettisoned.

**What the player gets**

- A wall fitting in the style of the bulkhead bins. You put things in; a lever sends them out.
- Holds 3 x 3 squares. Anything that fits can go in by hand.
- **It empties only when someone works the lever.** The author was offered self-emptying and the lever; the lever is
  what we said we would build, so nothing put in by mistake disappears.
- What goes out is gone for good. It does not drift beside the ship (debris would pile up and cost frame rate).

**Item.** `ItmAsRubbishChute01`, made with `Refit` from the Bulkhead Bin 2x (`StorageBin2x101`), like the EVA locker
and the tool rack: four forms (fitted, loose, damaged, loose damaged) and all their jobs. Condition
`IsAsRubbishChute`. Price 1,150, 24 kg. Sold wherever the Bulkhead Bin 2x is. Filter `TIsFitContainerSolid`.
Remove `IsStorageFurniture`, `IsStorageBin` and `IsContainer` where they would make it count as storage for room
quality, for outfit stowage or as somewhere to keep things: nothing may ever be *stored* in a chute by crew or by
code. Check what the game needs from each before removing it.

**Placement.** It needs a hull wall with open space beyond. The stock bin's sockets are a 4 x 4 grid: top row beyond
the wall, then the wall, then the floor in front. Forbid floor (`TILFloor`) in the two middle squares of the top row.
A hull can change later, so the lever checks again.

**The lever.** A right-click action, "Dump", on the fitted, undamaged chute: a crew member walks to its use point and
works it (a few seconds, `Operate` duty). Manual only: no auto-task and no idle choice ever picks it. Tooltip along the
lines of the stock one for bodies: "Irretrievably ejects the contents into space."

It refuses, with a plain reason, when:

- it is empty;
- the tile beyond the wall is not open to space (map point about `out,0,24`, turned with the item; follow the test in
  `TileUtils.IsExposedToSpace`, and see `Room.Void`);
- docked with a station: `Ship.IsDockedWithAStation()`;
- in an atmosphere: `Ship.InAtmo`.

Docked to a derelict is allowed if the outside is clear.

**What a dump does**

1. Removes each thing inside, with its contents, the way the game jettisons a body: `RemoveFromCurrentHome`, then
   `CrewSim.objInstance.ScheduleCODestruction`. Collect the list first, then remove.
2. Leaves quest items behind: names starting `Plot_`, or any condition starting `IsPlot`. One of them, "Biological
   Samples from Victim", is marked as trash in the data.
3. Vents a chute's worth of the room's air: 0.2 m3, as that fraction of the room's gas
   (`GasContainer.RemoveGasMass`). None if the room is already airless. The ship's mass falls by itself.
4. Writes one line in the crew log and plays a stock airlock or door sound.

**Damaged:** holds things, will not dump.

**Settings.** `Furniture/ChutesSold` (on), `Furniture/ChuteAirPerDump` (0.2 m3; 0 for none).

---

# Stage 3: crew carry rubbish to the chute (Quartermaster)

Read [Quartermaster/docs/HAULING.md](../../Quartermaster/docs/HAULING.md) and the Quartermaster sections of
HANDOVER.md first. Hauling has just been rebuilt and is still being tested in play. Pull first, and stop and say so
if someone else is mid-change there.

- **What:** loose rubbish on the player's own ships, including in a haul zone. Rubbish means `IsTrash`, `IsCategoryTrash`
  or `IsIceTrash`: scrap trash, gangue, ice gangue, meat packaging, cigarette stubs. Never quest items (as above), never
  anything in a container, carried, or already with a job.
- **Where:** the nearest reachable fitted, undamaged thing with `IsAsRubbishChute` and room for it. Walking distance,
  not a straight line.
- **Who:** crew on auto-task with Haul on, after other haul work. Trips fill the bag like any other haul.
- **Full, or no chute:** no job, no message, no loop. A thing in the chute is finished with and never moves again.
- **Nobody works the lever.**
- Quartermaster's other features must never take anything out of a chute or keep one stocked.
- Setting `Hauling/TrashToChute` (on). It does nothing without a chute aboard.

Gangue has a small trade value (2 each). Say in the README that the setting is how to keep it.

---

# Art

Made with Codex, by these rules. Do not draw it in code. The finished files go in `AbleSpacer/res/`; large
originals and your prompts go in `AbleSpacer/art/lamps-and-chute/`. The build must run before the art exists: until
then each picture falls back to its stock parent (`Refit` does this for the chute).

**Two styles, both the game's own**

- **Small sprites** (16 px a tile): true pixel art seen from above. Every pixel fully opaque or fully clear, no soft
  edges, no drop shadow, no background, light from the upper left, edges shown by a darker tone of the surface.
- **Paper doll and portrait** (968 x 1200 and crops of it): detailed painted art seen from the front, visibly pixelled,
  worn metal and moulded plastic. Match the grain of `paperdoll/held/bodyWorkLamp01L.png`.

The look is late-20th-century industrial: scuffed, practical, nothing sleek. No text beyond a short stencil.

**Always compare against the stock picture at the same scale before accepting one.** The author has sent art back for
inconsistent scale before.

## Shoulder lamp

A stubby rectangular lamp about the size of a fist: ribbed dark-grey body, short hood, square lens with a two-bar guard,
a spring clip and a small mounting plate underneath. Safety-orange accent on the hood, so it belongs with the suits but is
not mistaken for the yellow Phoebus.

| File | Size | What |
|---|---|---|
| `ItmAsShoulderLamp01.png` | 16 x 16 | Lying on the floor, off. Clearly smaller than the stock lamp, which fills 16 x 12: aim for about 9 x 8 |
| `ItmAsShoulderLamp01On.png` | 16 x 16 | The same pixels with the lens lit |
| `ItmAsShoulderLamp01n.png` | 16 x 16 | Normal map, optional |
| `bodyAsShoulderLamp01Off.png` | 968 x 1200 | Clipped on the wearer's left shoulder (right side of the picture), facing the viewer. Everything else clear. Within about x 590 to 670, y 170 to 250 |
| `bodyAsShoulderLamp01On.png` | 968 x 1200 | The same, lit |
| `heldAsShoulderLamp01Off.png` | 968 x 1200 | Held in the hand on the right side of the picture, near x 700 to 775, y 630 to 705. The game mirrors it for the other hand |
| `heldAsShoulderLamp01On.png` | 968 x 1200 | The same, lit |
| `portAsShoulderLamp01Off.png`, `portAsShoulderLamp01.png` | tight crop of the held pictures | Inventory portraits, off and on (the stock lamp's is 136 x 142) |

Check the worn picture over both `paperdoll/bodyOutfitPS01.png` and `paperdoll/bodyOutfitEVA01.png`: it must sit on the
shoulder of each, not float or cover the collar. If one position cannot serve both, say so and show the author.

The slot's hitbox is a plain white shape over that same area, not artwork, so it may be made with a script. Copy the
format of `paperdoll/HBarmUpperL.png` and `HBarmUpperLIcon.png`.

## Gott work lamp

The stock work lamp's shape and size, in Gott's dress: the dark teal housing of `ItmBatteryDrill01.png` and
`ItmChargerBattDrill01.png` instead of yellow, with the drill battery's block visible at the base.

Files, each matching the size and position of the stock picture it replaces:

| Ours | Stock |
|---|---|
| `ItmAsWorkLamp01.png`, `ItmAsWorkLamp01On.png`, `ItmAsWorkLamp01n.png` | `ItmToolWorkLamp01.png`, `...On.png`, `...n.png` (16 x 16) |
| `heldAsWorkLamp01Off.png`, `heldAsWorkLamp01On.png` | `paperdoll/held/bodyToolWorkLamp01LOff.png`, `paperdoll/held/bodyWorkLamp01L.png` (968 x 1200; the lamp at x 669 to 805, y 626 to 768) |
| `portAsWorkLamp01Off.png`, `portAsWorkLamp01.png` | `paperdoll/held/portWorkLamp01Off.png`, `portWorkLamp01.png` (136 x 142) |

Keep the lens bars where the stock ones are: the stock glow overlay `ItmLitWorkLamp01.png` is laid over them.

## Garbage chute

A heavy square hatch in the bulkhead, seen from above exactly as the Bulkhead Bin 2x is: a steel frame, a hopper lip
standing out over the floor, a hinged flap with a rubber seal, a stout lever at one side. Darker and dirtier than
the white bins. A short yellow-and-black stripe along the lip.

| File | Size | Stock parent, in `containers/` |
|---|---|---|
| `ItmAsRubbishChute01.png` | 32 x 32 | `ItmStorageBin2x101.png` |
| `ItmAsRubbishChute01n.png` | 32 x 32 | `ItmStorageBin2x101n.png` |
| `ItmAsRubbishChute01Dmg.png` | 32 x 32 | `ItmStorageBin2x101Dmg02.png` |
| `ItmAsRubbishChute01Dmgn.png` | 32 x 32 | `ItmStorageBin2x101Dmg02n.png` |
| `ItmAsRubbishChute01Loose.png` | 32 x 16 | `ItmStorageBin2x101Loose.png` |
| `ItmAsRubbishChute01Loosen.png` | 32 x 16 | `ItmStorageBin2x101Loosen.png` |
| `ItmAsRubbishChute01DmgLoose.png` | 32 x 16 | `ItmStorageBin2x101Dmg02Loose.png` |
| `ItmAsRubbishChute01DmgLoosen.png` | 32 x 16 | `ItmStorageBin2x101Dmg02Loosen.png` |

The stock bin uses only y 12 to 23 of its 32 rows, across the join of wall and floor. The chute may be a little deeper
(y 8 to 26) but must keep the full width. Damaged and intact pictures must line up pixel for pixel: the game blends one
over the other as it wears. Normal maps are optional; flat is `#8080FF`.

Render the chute on a wall beside a stock bin, and the lamps on the floor beside a stock lamp, with
`tools/studio-render.py`, and send those pictures to the author with the art.

---

# Checks

**Outside the game**, added to `tools/ablespacer-tests.sh` (and `tools/quartermaster-tests.sh` for stage 3), against the
real game data:

- Both lamps, the slot, the switches and the filters exist after load, and nothing stock changed except what this brief
  names. The drill still refuses the shoulder lamp.
- Every suit form has the slot; no other clothing does.
- Toggling each lamp gives its own other form, never the Phoebus; toggling a Phoebus still gives a Phoebus.
- The cell: 24 hours at the stock draw; charge kept across switches; the charging sum.
- The battery rule: each kind, at 10%, 50% and 96%, for settings 0 and 50; the broken forms are still repaired; ship
  batteries unchanged.
- The chute: its forms and jobs; its sockets refuse an inside wall and accept a hull wall in all four rotations; every
  refusal; quest items stay.
- Real Harmony against the game's own routines for each new hook, as in `Quartermaster/Tests/HookTests.cs`. Unit checks of
  our logic alone missed a fault there that the author then hit in play.
- Existing tests still pass, and it compiles against 1.1.0.4.

**In play**, for the author. Give him this list, shortened, when you hand each stage over:

1. Pressure suit in a dark derelict: clip the lamp on, switch it on. Beam ahead, glow at the feet, turns with him, goes
   out in a lit room and comes back in the dark.
2. Save and load with it lit.
3. The lamp in the Gott charger gains charge; the drill will not take it.
4. Take the suit off, hang it in the EVA locker, put it on again: lamp still there.
5. Auto-task crew: on with the helmet, off without. Auto-task off: untouched.
6. No restore jobs for batteries in racks.
7. Hands Free Lamp still installed: both lamps work. He should unclip its lamps before he removes it.
8. The chute fits only an outer wall; it dumps in space, and refuses at a station and in an atmosphere.
9. Stage 3: gangue goes to the chute by itself, once.

# Handing over

- Version constant, README header and full description with every setting, one player-facing `CHANGELOG.md` entry folded
  into the unreleased top one, and HANDOVER.md brought up to date (installed table, what is untested, what was offered).
- If the auto-task battery rule counts as a fix to a stock fault, give it a row in the root README's table.
- Installing: copy the DLL out of `out/` once, put that copy in `BepInEx/plugins`, compare md5. The game must be closed.
- Tell the author in a few lines: what is in, what is untested, what to try first.

# If something here is wrong

The facts were read in code and data, not seen in play. If one turns out false, follow the intent, write down what you
found, and tell the author. Ask him before changing what a player would notice: beam reach, charge life, what the chute
accepts, or who works the lever.
