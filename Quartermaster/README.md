# Quartermaster

A BepInEx mod for Ostranauts. Tell a container what to hold, and your crew keep it stocked.

Version 0.4.10, for game version 1.1.0.7 (also runs on 1.1.0.4).

> **Early version.** Keep Stocked and restocking have been played. Mark for Salvage being limited to derelicts is new in 0.4.6 and has not been played. Salvage Parts, the contents list and Put Away by crew you have not selected have had little play. Moving the primary airlock is new in 0.4.10 and has not been played. Reports welcome.

## What it does

- **See inside without opening.** Point at a container and its contents are listed under its name beside the cursor, with identical items counted together and a kept-stocked container saying what it has run out of. Your selected crew member has to be able to see it.
- **Salvage parts for your builds.** With a wreck docked, choose "Salvage Parts" on anything you have ordered built. It counts what all your ordered builds still need, takes off loose parts you already have, and orders the rest uninstalled from the wreck: the same kind of thing you are building, the soundest and nearest first, in any condition, 75%+ or 90%+. A fourth choice, pristine parts only, appears if you turn on `PristineChoice` under Salvage in the settings.
- **Mark for Salvage.** On a derelict, right-click anything installed and choose Mark for Salvage: it gets an ordinary uninstall job and, as soon as it is loose, an ordinary haul job, so it ends up in your haul zone without a second pass. Mark things as you walk a wreck and the crew follow behind. As a job tool for painting over many at once: Ctrl+U, or the SALV button next to Uninstall in the PDA's job tools. The key steps through equipment, conduits, everything. Cancelling the uninstall cancels the haul with it. Derelicts only: it is not offered on your own ships or on a station, and the tool painted over them orders nothing. Settings under Salvage: `Tool`, `Key`.
- **Wreck containers.** When one of your crew walks into a compartment on a ship that is not yours, the unlocked containers in it are looked into, once. After that, whatever is inside that one of your kept-stocked containers wants is fetched like a loose item. Locked containers show nothing until they are unlocked, and containers on your own ships are never emptied. Settings under Wrecks: `CheckContainers`, `CheckReach`.
- **Keep Stocked.** A new action on storage you can open and put general goods in: racks, lockers, crates, fridges. Things with an inside for one purpose only, such as battery chargers, launchers and bottles, do not get it. It remembers the kinds of item inside the container at that moment. That list is the container's stock list.
- **Restocking jobs.** A loose item of a listed kind, lying on your ship or on a ship docked to it, gets a job on the Haul duty. A crew member picks it up, carries it to the nearest listed container with room, and puts it inside.
- **Trips are combined.** Having reached one loose item, a crew member also collects other waiting items nearby, as many as they can carry, then visits each container those belong in.
- **Room is counted.** Every item sent for is counted against the space in the container it is meant for, so a container with room for two is not sent five. A job whose container has filled is taken away.
- **Nothing stays in pockets.** If the container turns out to have no room, the crew member tries another listed container, and failing that puts the item down where they stand.
- **Put Away.** An action on a kept-stocked container: the crew member you send puts in everything they are carrying that it stocks.
- **Nothing else goes in.** The game uses containers standing in a haul zone as overflow for anything hauled there. A kept-stocked container is left out of that, so it only receives what is on its list.
- **The list is shown.** Select a kept-stocked container and the item info panel has a "Keeps stocked" row with the number of kinds. Point at the row for the names. Your log also lists them when you set it.
- **Stop Stocking.** Clears the list. The container goes back to stock behaviour.
- **Move the primary airlock.** The Primary Exterior Airlock can be uninstalled and installed somewhere else, like the secondary. See [Moving the primary airlock](#moving-the-primary-airlock).

The game's own haul zones and painted Haul jobs work as before. A container does not need to be in a zone.

## Using it

1. Put one of each kind of item you want kept in a container.
2. Choose **Keep Stocked** on the container. Your log lists what it will hold.
3. Give at least one crew member the Haul duty.
4. To change the list, change what is inside and choose Keep Stocked again.

## A stock bug it works around

The game marks anything handed to a job as belonging to that job, and marks everything inside it as well. Install a rack with parts in it and the parts are marked. The mark is not always removed, and the game's search for spare parts skips marked items, so crew ignore perfectly good parts sitting in a container.

Quartermaster clears that mark on everything inside containers standing on your ship, stocked or not.

## What it leaves alone

- Items on a station's floor.
- Items in a trade zone or a forbidden zone.
- Items that already have a job on them, including a Haul job you painted.
- Items inside any container, and anything carried or installed.

## Find aboard

Press **Ctrl+F** for a search box. Type two or more letters of a name and it lists what is aboard: how many, and where each lot is.

- **Where** is the container it is in (by the name you gave it, if you renamed it), who is carrying it, or "loose on the deck".
- **Several words narrow it.** Each word has to appear somewhere in the item's name or its location, so `steel rack` finds steel that is in a rack.
- **Click a line** and the camera goes there, with a marker over the spot for a few seconds.
- **Click again to see the next.** A line that covers the same thing in several places (loose items scattered about the deck) says how many places; each click steps to the next, and the marker says which one you are on.
- **Docked ships too** widens the search to whatever you are docked with, a station included; those lines carry the ship's registration.
- **Fitted equipment too** (a second tick, under the first) adds installed equipment. It is off each time the box opens; untick it and the search is for things you can pick up. Signal boxes, alarms, thermostats, pumps, scrubbers, heaters, coolers, batteries, terminals, the nav station, reactor parts, mounted canisters, lights, doors and airlocks, lockers and racks, beds, chairs, kiosks: anything installed with a name. Its name is tinted and the line says "installed". All of one kind on a ship is one line (six signal boxes: `6 x 'SB-8011' Signal Box`), and clicking steps through them. If they are all in the same kind of room (bridge, galley, reactor room) the line says so, and the marker names the room as you step through.
- **Names.** Installed things are matched by the name the game shows, the short name and the model, so `signal`, `box` and `SB-8011` all find a signal box. Something you have renamed is listed by its new name and found by either. The state the game writes in brackets, such as (On) or (Closed, Locked), is left off the line, so on and off are counted together; damaged ones get their own line.
- **Outline.** An installed find also gets the outline the game puts on an objective's target, which shows even in rooms your crew cannot see into.
- **Structure.** Walls, floor tiles and power conduits (what the PDA's Equipment filter leaves out) only appear when you type their name, as one line per kind with a count, marked "installed structure". A subfloor bin or storage bay counts as equipment, not floor.
- People and build orders are left out. `InstalledEquipment` under Find set to off removes the fitted equipment tick altogether.

Ctrl+F or the X in its corner closes it. Clicking a line moves the view there, puts brackets round the thing and makes it pulse for a few seconds. While the cursor is in the box your typing does not trigger the game's own keys. The key is `Key` under Search.

## Nearest job first

The game gives a crew member the first job on a duty's list that they can do, and the list is in the order the jobs were made. With work spread over a ship, they walk from one end to the other between single jobs.

With Quartermaster, each duty's jobs are offered in walking order from where the crew member stands: through doors, round walls, across to a docked ship. Three things are unchanged:

- **Duty priorities** still decide which kind of work comes first.
- **Jobs you give someone by name** still come before everything else.
- **Jobs they cannot walk to** (outside the hull, say) come after everything they can.

## Fuller haul trips

The game's own hauling to stockpile zones adds more items to a trip only from the same room as the first item and within eight tiles of it. Quartermaster keeps going: after the game has picked its batch, the nearest other haul jobs are added, within a search distance walked from the first item (through doors and round walls, in any room), for as long as the hauler can carry them and the zone has space for them. Hands, pockets and a dolly all count, by the game's own test of what a crew member can take.

**The search scales with the carry.** How far he looks is 40% of the walk from the first item to its destination: a 100-tile carry is worth a thorough gather within 40 tiles, while a 12-tile carry searches 5 and is quicker done as more trips. Restocking trips to kept-stocked containers work the same way.

Large parts such as hull plates still fill a pair of hands quickly. A dolly is what makes the difference there. Turn this off with `FullLoads` under Trips.

Turn it off with `NearestFirst` under Jobs.

## Alongside other job mods

Some other mods also change how crew pick or batch their work: Smart Orders and Smarter Hauling are two. Two mods reordering the same job list fight, so when Quartermaster finds one it leaves **nearest job first** and **fuller haul trips** to that mod and says so in the BepInEx log. Keep Stocked, Put Away, Salvage Parts, Contents and Find Aboard carry on. It recognises those two mods by name, and any other by the game routines it has patched. `GiveWay` under Compatibility overrides it: `Auto` (the default), `Always`, or `Never`.

## Moving the primary airlock

The game fits the Primary Exterior Airlock for good. With Quartermaster it comes out and goes back in like the Secondary Exterior Airlock: uninstall it, carry it, install it somewhere else. Use it to move your bow: take the primary out, build the hull further forward, and fit the primary at the new front.

- **Uninstall** is on the airlock's menu and works with the PDA's Uninstall job tool. It needs a structure cutter, like the secondary. You get a loose Primary Exterior Airlock, a heavy item that is dragged.
- **Install** is on the loose airlock's menu. The Primary Exterior Airlock is also in the build menu with the hull parts. Installing needs a welder. It fits wherever a secondary would fit.
- **A ship keeps one airlock.** A ship must always have at least one exterior airlock installed, so the primary comes out only while another one is installed on the ship. The same rule stops you uninstalling, dismantling or scrapping a secondary that is the last airlock on its ship. If you try, the message says the target is the ship's last exterior airlock.
- **Not while docked.** As with the secondary, an airlock with a ship docked at it cannot be uninstalled.
- **It leaves a hole.** Taking an airlock out leaves its gap in the hull open to space, as with the secondary. Seal off the room first, or cover the gap.
- **Building forward.** The game will not let you build past the outer face of the ship's primary airlock. With the primary out, that limit is the secondary's outer face instead, which usually faces another way. With the primary back in, its new face is the limit.
- **Active port.** While the primary is out, the secondary becomes your ship's active docking port. When the primary is back, comms may still show the secondary as the active port. Choose Active Port in comms to switch it back.
- Setting: `PrimaryRemovable` under Airlocks. Off: the primary is fitted for good, as in the game. A loose one you already have can still be installed. It is read when the game starts.

## Settings

`BepInEx\config\com.badmojo.ostranauts.quartermaster.cfg`

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | on | Off: lists are kept but nothing is hauled. |
| `Docked` | on | Also collect from ships docked to yours. Stations are never collected from. |
| `Interval` | 5 | Seconds between looks for loose items. |
| `MostJobs` | 12 | The most restocking jobs waiting at once. |
| `Load` | 8 | The most items or stacks collected in one trip. 1 = one trip per item. |
| `GatherShare` | 0.4 | How far round the first item to look for more, as a share of the walk from that item to where it is going. |
| `GatherLeast` | 3 | The search never shrinks below this many tiles. |
| `GatherMost` | 60 | The search never grows beyond this many tiles. |
| `PrimaryRemovable` (Airlocks) | on | The Primary Exterior Airlock can be uninstalled and installed, as long as its ship keeps another exterior airlock. Off: fitted for good, as in the game. Read when the game starts. |
| `InstalledEquipment` (Find) | on | Find aboard shows the "fitted equipment too" tick (itself off each time the box opens). Off: no tick, only things you can pick up. |

## Known limits

- A stock list holds kinds of item, not numbers. There is no "keep 10 of these".
- The list is by exact item kind. Two items that look alike but are different kinds need one of each.
- A crew member needs a free hand or pocket for the item. Someone holding a tool in each hand is passed over for the job; if nobody can carry it, the job waits.
- If only part of a stack fits, the rest is put down beside the container.
- A toolbox in a container counts as a toolbox; the tools inside it are not added to the list.

## Saves

Code only, with one new item: the loose Primary Exterior Airlock. The stock list is stored on the container and saved with the game. If you remove the mod, the lists are ignored and nothing else changes. Install any loose primary airlock before removing the mod, because the game does not know the loose form without it.

## Install

- **Steam Workshop:** subscribe to [this mod](https://steamcommunity.com/sharedfiles/filedetails/?id=3852954080) and to [BepInEx Mod Loader](https://steamcommunity.com/sharedfiles/filedetails/?id=3741030124), which copies the mod's DLL into BepInEx when the game starts.
- **Manual:** copy `Quartermaster.dll` into `BepInEx\plugins`. Needs BepInEx 5.
