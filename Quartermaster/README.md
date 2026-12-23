# Quartermaster

A BepInEx mod for Ostranauts. Tell a container what to hold, and your crew keep it stocked.

Version 0.6.3, for game version 1.1.0.7 (also runs on 1.1.0.4).

> **Early version.** Keep Stocked and restocking have been played. Mark for Salvage being limited to derelicts is new in 0.4.6 and has not been played. Salvage Parts, the contents list and Put Away by crew you have not selected have had little play. Moving the primary airlock is new in 0.4.10 and has not been played. Planned haul trips are new in 0.5.0 and have not been played. Mining jobs from inside the ship are new in 0.5.1 and have not been played. Haul Valuables is new in 0.5.2 and has not been played. Miners bringing in their ore is new in 0.5.4 and has not been played. Planned trips were first played in 0.5.4 and carried one thing at a time; filling the bag did not work in 0.5.5 and is mended in 0.5.6, whose first trips in play were clean. Keeping room for what is on its way, finishing broken-off trips and restocking on the haul planner (`Reserve`) are new in 0.6.0 and have not been played. Rubbish going to the garbage furnace is new in 0.6.1 and has not been played. Reports welcome.

## What it does

- **See inside without opening.** Point at a container and its contents are listed under its name beside the cursor, with identical items counted together and a kept-stocked container saying what it has run out of. Your selected crew member has to be able to see it.
- **Salvage parts for your builds.** With a wreck docked, choose "Salvage Parts" on anything you have ordered built. It counts what all your ordered builds still need, takes off loose parts you already have, and orders the rest uninstalled from the wreck: the same kind of thing you are building, the soundest and nearest first, in any condition, 75%+ or 90%+. A fourth choice, pristine parts only, appears if you turn on `PristineChoice` under Salvage in the settings.
- **Mark for Salvage.** On a derelict, right-click anything installed and choose Mark for Salvage: it gets an ordinary uninstall job and, as soon as it is loose, an ordinary haul job, so it ends up in your haul zone without a second pass. Mark things as you walk a wreck and the crew follow behind. As a job tool for painting over many at once: Ctrl+U, or the SALV button next to Uninstall in the PDA's job tools. The key steps through equipment, conduits, everything. Cancelling the uninstall cancels the haul with it. Derelicts only: it is not offered on your own ships or on a station, and the tool painted over them orders nothing. Settings under Salvage: `Tool`, `Key`.
- **Haul Valuables.** Right-click loose ore, ice, regolith or gangue on an asteroid or a derelict: every ore and all the water ice lying loose there gets an ordinary haul job, and the waste is left. See [Haul Valuables](#haul-valuables).
- **Miners bring in their ore.** Crew on auto-task who mine take the ore they mined to your haul zone when they have no room for more, and when the mining runs out. See [Miners bring in their ore](#miners-bring-in-their-ore).
- **Wreck containers.** When one of your crew walks into a compartment on a ship that is not yours, the unlocked containers in it are looked into, once. After that, whatever is inside that one of your kept-stocked containers wants is fetched like a loose item. Locked containers show nothing until they are unlocked, and containers on your own ships are never emptied. Settings under Wrecks: `CheckContainers`, `CheckReach`.
- **Keep Stocked.** A new action on storage you can open and put general goods in: racks, lockers, crates, fridges. Things with an inside for one purpose only, such as battery chargers and bottles, do not get it, except [guns and launchers](#what-it-does), below. It remembers the kinds of item inside the container at that moment. That list is the container's stock list.
- **Guns and launchers.** Keep Stocked on a gun fitted to your ship keeps it loaded. It is filled from the ammunition aboard, loose or in unlocked storage, kept-stocked racks included, so a rack that lists 20 mm keeps itself full from what you buy and the guns fill from the rack. It uses the game's own LOAD job, a stack at a time while a whole stack has a place, and crew on Haul do it before their other hauling. A gun takes one sort of ammunition, so it can be set while empty; a decoy launcher takes any decoy missile you have. Nothing comes back out of a gun. A damaged gun waits until it is repaired. Setting: `KeepGunsLoaded`.
- **Restocking jobs.** A loose item of a listed kind, lying on your ship or on a ship docked to it, gets a job on the Haul duty. A crew member picks it up, carries it to the nearest listed container with room, and puts it inside.
- **Trips are combined.** Having reached one loose item, a crew member also collects other waiting items nearby, as many as they can carry, then visits each container those belong in.
- **Room is counted.** Every item sent for is counted against the space in the container it is meant for, so a container with room for two is not sent five. A job whose container has filled is taken away.
- **Nothing stays in pockets.** If the container turns out to have no room, the crew member tries another listed container, and failing that sets the item down on the deck close by. It is left alone for five game minutes before anyone fetches it again.
- **Put Away.** An action on a kept-stocked container: the crew member you send puts in everything they are carrying that it stocks.
- **Nothing else goes in.** The game uses containers standing in a haul zone as overflow for anything hauled there. A kept-stocked container is left out of that, so it only receives what is on its list.
- **The list is shown.** Select a kept-stocked container and the item info panel has a "Keeps stocked" row with the number of kinds. Point at the row for the names. Your log also lists them when you set it.
- **Stop Stocking.** Clears the list. The container goes back to stock behaviour.
- **Haul trips that fit.** Hauls to stockpile zones are planned to fill the bag first, then hands and the drag slot, and each thing is walked to a spot of its own in the zone and put down there. See [Planned haul trips](#planned-haul-trips).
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
- **Jobs that were tried and could not be done** come last, the one tried longest ago first. One look for work gives up after about ten of those, so near ones would otherwise hide everything further off.

## Fuller haul trips

The game's own hauling to stockpile zones adds more items to a trip only from the same room as the first item and within eight tiles of it. Quartermaster keeps going: after the game has picked its batch, the nearest other haul jobs are added, within a search distance walked from the first item (through doors and round walls, in any room), for as long as the hauler can carry them and the zone has space for them. Hands, pockets and a dolly all count, by the game's own test of what a crew member can take.

**The search scales with the carry.** How far he looks is 40% of the walk from the first item to its destination: a 100-tile carry is worth a thorough gather within 40 tiles, while a 12-tile carry searches 5 and is quicker done as more trips. Restocking trips to kept-stocked containers work the same way.

Large parts such as hull plates still fill a pair of hands quickly. A dolly is what makes the difference there. Turn this off with `FullLoads` under Trips: haul trips then gather from the same room and eight tiles only, as the game does.

With [planned haul trips](#planned-haul-trips) on, the gathering for hauls to stockpile zones is the planner's, by the same search, and what fits is counted the planner's way.

Turn it off with `NearestFirst` under Jobs.

## Planned haul trips

The game plans a haul trip by asking whether the crew member could carry everything at once. Picking things up does not work that way. Each thing goes to a free hand first, then the drag slot, and only then into a bag. A crew member already dragging something drops it to take a second thing that can be dragged. A stack fills one hand only if the whole stack fits there. So a trip the game thought would fit can end with ore dropped on the floor halfway, and at the zone every item is put down where the crew member stands, on top of each other or over the edge.

With Quartermaster, a haul to a stockpile zone is planned like this:

- **Bags first** (`UseBags`). A thing goes into the backpack, crate or toolbox the crew member wears on the back or holds, if it takes the thing and has a real place for it: the bag's own filter and its squares count, and pieces of one kind are gathered into one stack. What no bag takes, or has room for, goes to a free hand or the drag slot as in the game. A miner with a drill in one hand and a backpack with six free squares in the other can bring thirty pieces of ore in one trip. Suit compartments, tools, guns and what is being dragged are never used as a bag, and nothing already held is dropped or swapped out. If something meant for the bag ends up elsewhere all the same, the rest of that trip is planned for hands and the drag slot alone, and the log says so; after three such trips in a row bags are left out until the game is restarted.
- **What fits is worked out one pick-up at a time.** Nothing is taken along that would have to be dropped again. With `UseBags` off, the game's own order is followed: hands, then the drag slot, then bags, so ore never reaches the backpack and a third kind of ore is left for the next trip.
- **Not more than they can walk with.** In gravity or under thrust, things after the first are added only up to the weight at which the game would call the crew member "Struggling" (half speed). In free fall weight does not count.
- **Hand things first, draggable things last.** Things that can only be held or bagged are picked up before things that can be dragged, so the hands are not full of ore when the cargo webs come.
- **Their own things stay theirs.** Nothing is taken along that would join a stack the crew member already carries, such as their own ammunition, since putting the stack down would put theirs down too.
- **A spot for each thing.** Before setting off, each thing is given a free spot in a stockpile zone that takes it, or a stack of the same kind there with room for all of it. Several of one kind on a trip share a spot up to a full stack, then get the next one. Different kinds never share. A stockpile zone that is also a trade zone counts, as in the game. Things with nowhere to go wait.
- **Its spot is kept for it** (`Reserve`). From then until the thing is put down, nobody else is sent to that spot, and the game's own look for a free tile passes over it. More of the same kind may still join the stack, up to a full one. When a zone's deck has no spot left, an open container standing in the zone that takes the thing is used. Kept-stocked containers are not.
- **Walked to each spot.** The crew member picks everything up, then walks to each thing's spot in turn and puts it down there. If part of a stack went to a hand and part to the bag, both parts are put down.
- **A look before putting down** (`Reserve`). If the spot has been taken meanwhile, or cannot be walked to after all, they go to the next free spot in the same zone, then to another zone or container that takes the thing. A planned put-down never spills outside the zone.
- **Nowhere left** (`Reserve`). With no other place, or after three more tries for one thing, it is set down on the nearest free deck outside the zone and keeps its haul job. It is then left alone for five game minutes; if the same thing has to be set down again, ten, then twenty, up to an hour. Its job says why: "No room in a haul zone, waiting." To have it hauled sooner, paint Haul over it, or choose Resume Task(s) from its menu for the selected crew member to take it now; there has to be room in a zone. It is never carried back to where it came from.
- **Nobody is handed a haul they cannot lift.** Someone who has no room for the thing, or could take it only by dropping what they drag, is passed over for the job. If it reaches them anyway, the job goes back on the list marked red with the reason ("would only go in the drag slot, and Ore x3 would be dropped for it", and what they carry), and they leave that thing alone for a minute.
- **What is home stays home.** A thing already lying in a stockpile zone that takes it is never picked up again, on its own or along with others, and never moved between piles in that zone. A piece under the top of a stack counts by where its stack is, and one in a stack somebody is carrying is not taken from them.
- **No going round in circles.** If a trip ends with nothing put away and nobody called it off, its things are left alone for a minute, and the log says so once.
- **Things are not lost from the job list.** A job stays a haul until its thing is down in a zone that takes it. Something the game puts down outside the zone gets its haul job back once.
- **Nothing is left in pockets.** Anything still carried when the trip ends (say a pick-up went somewhere other than planned) is walked to a spot of its own, rather than dropped where they stand.
- **Interrupted trips are finished later.** An order, an emergency or sleep interrupts the trip, and things not yet picked up go back on the job list. What is already carried stays with the crew member and its jobs stay theirs ("Carried by"), so nobody else is sent for it. The next time they are awake and idle on auto-task, on or off shift, they walk it to spots of its own before anything new. Someone tired in their sleep shift goes to bed first, and someone on a ship or station with no haul zone and none of your ships docked to it keeps hold of the load until they are home; they work and see to their needs meanwhile. Their room and their jobs are kept for ten game minutes, or until they are knocked out, die or leave; after that others can have the room, but what they carry is still put away when they get to it. If it is broken off again at once, they wait twenty game seconds between tries, so needs and orders come first. Broken off three times in a row with nothing picked up or put down, it is left for ten game minutes, and they take other work meanwhile.
- **Switching auto-task off mid-trip** stops the trip: they finish what is under their hands, keep the rest and say so once in their log. Switched back on, they put it away.
- **Trips are saved** (`Reserve`). A note of the trip is kept on the crew member. After loading, what they carry is put away as above, and what they had not picked up is an ordinary haul job. Anything else they were about to do is left as it was.
- **Auto-task off** means the one thing they were given, as with fuller haul trips.
- **Restocking trips** to kept-stocked containers are planned and carried out the same way, with the containers as the places to go. Room is counted by squares and stacks, and is kept from the moment a job is made, so a container is never sent more than fits. If one is full on arrival or no longer stocks the thing, the next listed container is tried, then the deck.

With `Reserve` off, no room is kept, a spot that is taken means the game puts the thing down where it can, a broken-off trip is only finished within ten game minutes by someone on shift, trips are not saved, and restocking works as it did up to 0.5.

Each trip writes one line to `BepInEx\LogOutput.log`, such as `Haul b7e1, Bryan Owen: 7 of 8 put away (Stockpile 1, J-SLA); 1 left where it was (would drop what is dragged); nothing still carried; no re-plans; 4 min.`, and one more if it is interrupted. With `Trace` at `Steps`, every pick-up, walk and drop goes to `BepInEx\QuartermasterHauls.jsonl` as well, with what was planned and what happened, which bag each thing was put in or why it went in none, and for each thing left behind what stood in the way. `python3 tools/haul-trace.py QuartermasterHauls.jsonl` lists the trips; add a trip's four-letter id for its story.

The planner stands down, and the game's own trips run, when another job mod batches work (see below). Settings under Hauling: `Planner`, `Reserve`, `UseBags`, `KeepHaulJobs`, `Trace`.

## Stock faults with haul jobs

The game turns each haul job of a trip into a plain pick-up while the trip runs. If the trip is cut short, the job goes back on the list as that pick-up, and the next crew member picks the thing up and keeps it, with no drop to follow. With `KeepHaulJobs` on, a job let go part-way through stays a haul job, and jobs saved in that state are mended when the game loads. This also works with the planner off.

Every piece of a stack can have a haul job of its own, and the stack is carried whole on one of them. The game leaves the others on the list, for things that now lie in the haul zone, and crew try them for ever. With `DropFinished` on, a haul job for something already lying in a haul zone that takes it is taken off the list when someone looks for work. If the thing lies in a zone for everything and there is also a zone for its kind, the job stays and it is moved there.

Cancelling a stack's jobs, with the Cancel tool or Cancel Task(s), reaches only the top piece in the stock game. With `CancelStacks` on it cancels those of every piece in the stack.

## Rubbish to the garbage furnace

With a garbage furnace aboard, crew on auto-task with the Haul duty clear away loose rubbish. Able Spacer adds the furnace; without one, none of this does anything.

- **What:** scrap trash, gangue, ice gangue, empty meat packaging and cigarette ends lying loose on your own ships, in a haul zone or anywhere else. Not quest items, not anything in a container, carried or already with a job, and not what lies in a forbidden zone or in a trade zone that is not a haul zone as well.
- **Where:** the nearest furnace on foot that is fitted, undamaged and has room. Trips fill the bag like any other haul.
- **When:** after their other haul jobs. With no furnace, or none with room, there is no job and no message; after a burn they bring more.
- **What goes in stays in.** Nobody takes it out again, a furnace cannot be kept stocked, and nobody starts the burn but you.

Gangue sells for 2 each. To keep it, turn `TrashToFurnace` off, or put gangue on a container's Keep Stocked list: what a container is kept stocked with is not rubbish.

## Haul Valuables

Mining leaves ore lying among gangue and broken regolith. Right-click any loose piece of it, waste included, and choose **Haul Valuables**. Everything worth hauling that lies loose on that same rock gets the haul job that painting Haul gives it, and crew bring it in by their normal roster and haul trips. The crew member you gave the order with does not go anywhere or take on any work by it.

- **What comes.** Loose minerals and ice whose base price is at least `ValuablesMinPrice` for one piece; a stack counts by the price of one piece. At the default of 50 that is every ore: Carbon/Carbides (99), Hydrates (150), Olivine (180), Silicates (200), Meteoric Iron (450), Wolfram, Cobalt, Palladium, Gold, Iridium, Platinum and Void Opal, and Water Ice (1,200).
- **What stays.** Gangue Material (2), Regolith (Loose) (35), Methane Ice (20) and Ice Gangue (0). Lower `ValuablesMinPrice` to 20 and methane ice comes, but so does loose regolith.
- **What is left alone.** Anything with a job on it already, anything your crew have a pick-up waiting on, anything in a container or in someone's hands, and anything in a haul, trade or forbidden zone.
- **Where.** Asteroids and derelicts, as with Mark for Salvage. It is not offered on your own ships, on a station or on someone else's working ship.
- **One look round.** It marks what is lying there when you choose it. Ore mined later needs the order again; ore marked already is not marked twice.
- **You need a haul zone.** As with Mark for Salvage, the jobs are made whether or not there is a haul zone to take them. Without one on your ship that takes ore and has room, they wait on the job list until there is. The rock has to be docked to your ship for crew to work it.
- **Cancelling** is the game's: Cancel Task(s) on a piece, or the PDA's Cancel tool painted over them.

The crew member's log says what was done, such as "Marked 14 to haul: 8 x Ore: Silicates, 6 x Hydrates. 23 left as waste.", and the same line goes to `BepInEx\LogOutput.log`.

## Miners bring in their ore

Breaking up ordinary rock leaves its pieces on the ground. Drilling a deposit is different: the game puts each piece of ore in the miner's own hands and bags, and nothing makes them put it down again. They go on mining with their hands full, and what they cannot hold falls on the rock.

With `UnloadOre` on, crew on auto-task take the ore they mined to your haul zone:

- **When they are full.** Before starting the next mining job, if they have no room for another piece. Room is counted the way the game really fills hands and bags, as for [planned haul trips](#planned-haul-trips), and the next piece is taken to be a kind they are not carrying yet, since what a deposit gives is chance. With `UseBags` on (under Hauling), mined ore goes into the pack first, so they are full when the pack is and something is being dragged. By the game's own order ore goes in a free hand, then the drag slot, and the next kind is dragged in place of the last, which falls on the rock; the pack is never used. With `UseBags` off a miner with a drill and an EVA suit is therefore full after one or two kinds.
- **When the mining runs out.** When there is no mining job left that they can do, before they go to other work or stand idle.

They are never called off a deposit half-way. A job you gave them by name, a fire and weapons to reload come first.

- **Which ore.** Only pieces they got by mining, loose regolith and water ice included. The drill, other tools and anything you put in their bags stay with them. If mined pieces land on top of ore of the same kind that they already had, the mined ones are put down one at a time and theirs stays. If theirs is on top, the whole stack stays.
- **Where.** A spot of its own for each stack in a haul zone on one of your ships that takes it, or a container standing in the zone if the floor is full. Then they go back to mining.
- **Who.** Crew with the Haul duty on, at any level, since carrying things to a zone is always Haul work in the game. Someone who should only mine and never carry: turn their Haul duty off. With auto-task off, never.
- **No zone, no room or no way there.** They keep the ore and carry on as in the stock game. It is said once in their log, with no red jobs, and looked at again quietly every minute.
- **Interruptions.** An order or an emergency ends the trip, and the ore stays with them until the next time it is due.
- **Saved.** Which pieces were mined is saved with the crew member. Ore mined before 0.5.4, or with the setting off, is not known to be mined and stays with them.

**Most of a deposit still ends up on the rock.** One deposit gives many pieces, of several kinds, and a miner can hold only a pack full. Use [Haul Valuables](#haul-valuables) for the rest. A miner dragging an equipment truck keeps far more of it, because the ore goes in the truck.

Each trip is one line in `BepInEx\LogOutput.log`, such as `Haul 3f0a, Bryan Owen (mined ore, no room for more): 2 of 2 put away (Stockpile 1, J-SLA); ...`. It also works with `Planner` off, or when another job mod batches the hauling.

## A stock fault with mining

Before walking to any job, the game picks one place to stand: the one nearest the crew member in a straight line, and it tries only that one. While it looks, it passes over every compartment that is not the crew member's own and has no door, unless both are open to space. An asteroid has no doors. So for anyone inside the ship the game finds nowhere to stand by a rock face, and the mining job goes red: "Unable to comply. Cannot reach Dark Regolith." Crew already out on the rock were not affected, unless the place picked was one they could not walk to, such as a sealed pocket in the rock.

With `OtherSides` on, when the game's pick cannot be walked to, the crew member works the rock from another side they can walk to, the shortest walk first. Only places the game itself would let them work from count: in the job's reach, not on a wall or a fixture, not where someone else stands or is going, with the rock in view. The game's pick is kept whenever it can be walked to. A rock with no open side still waits until its neighbour is mined. `BepInEx\LogOutput.log` says "Mining: ... can work Dark Regolith at -5,1 from -5,0, a walk of 24 tiles; ..." for the first 40 rocks worked this way.

## Alongside other job mods

Some other mods also change how crew pick or batch their work: Smart Orders and Smarter Hauling are two. Two mods reordering the same job list fight, so when Quartermaster finds one it leaves **nearest job first**, **fuller haul trips** and **planned haul trips** to that mod and says so in the BepInEx log (the fix that keeps haul jobs as hauls stays on). Keep Stocked, Put Away, Salvage Parts, Contents and Find Aboard carry on. It recognises those two mods by name, and any other by the game routines it has patched. `GiveWay` under Compatibility overrides it: `Auto` (the default), `Always`, or `Never`.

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

## Finishing ordered work at once

A console command, for when you would rather not wait. Open the game's console (F3), type `finishwork` and press Enter.

- Every uninstall you have ordered on your own ships, and on derelicts docked to them, is done at once.
- Each part that comes loose goes straight into a build waiting for that kind. After that, loose parts on those ships are used: on deck, in unlocked storage, and last what your crew carry.
- No parts are made. A build with no part stays ordered, and the console says how many are left.
- Parts keep their wear and their make. Crew working on one of these jobs stop. Nobody gains skill, and no tools are needed.
- Scrap, dismantle, repair and haul jobs are left alone, and nothing is touched on stations or on other people's ships.
- There is no undo. Save first.

## Settings

`BepInEx\config\com.badmojo.ostranauts.quartermaster.cfg`

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | on | Off: lists are kept but nothing is hauled. |
| `Docked` | on | Also collect from ships docked to yours. Stations are never collected from. |
| `Interval` | 5 | Seconds between looks for loose items. |
| `MostJobs` | 12 | The most restocking jobs waiting at once. |
| `Load` | 8 | The most items or stacks collected in one trip, haul trips included. On haul trips with `UseBags` on, single pieces gathered into one stack count once (the game's limit of 30 pick-ups a trip still holds). 1 = one trip per item. |
| `GatherShare` | 0.4 | How far round the first item to look for more, as a share of the walk from that item to where it is going. |
| `GatherLeast` | 3 | The search never shrinks below this many tiles. |
| `GatherMost` | 60 | The search never grows beyond this many tiles. |
| `Planner` (Hauling) | on | Haul trips to stockpile zones are planned the way picking up really fills hands, the drag slot and bags, and each thing is put down at its own spot in the zone. Restocking trips count what fits the same way. Off: the game's own haul trips. |
| `Reserve` (Hauling) | on | Planned haul and restocking trips keep room for what is on its way, look at the spot again on arrival and find another if it is gone, and finish trips that were broken off, through a save too. Needs `Planner`. Off: see [Planned haul trips](#planned-haul-trips). |
| `UseBags` (Hauling) | on | Things picked up on haul and restocking trips, and ore as it is mined, go into a bag in a hand or on the back first, while it takes them and has room; hands and the drag slot come after. Off: hands and the drag slot first, as in the game, which never puts anything that can be dragged in a bag. |
| `KeepHaulJobs` (Hauling) | on | A haul job let go part-way through a trip stays a haul job, instead of coming back as a plain pick-up. |
| `DropFinished` (Hauling) | on | A haul job for something already lying in a haul zone that takes it is taken off the list. Off: it stays, red. |
| `CancelStacks` (Hauling) | on | Cancelling a stack's jobs cancels those of every piece in it. Off: the top piece's only. |
| `KeepGunsLoaded` (Hauling) | on | Keep Stocked is offered on your ships' guns and launchers, and crew keep those set to it loaded. Off: the choice is not offered, and guns already set to it are left alone. |
| `TrashToFurnace` (Hauling) | on | With a garbage furnace aboard, crew take loose rubbish on your own ships to it after their other hauling. Off: rubbish stays where it is. |
| `Trace` (Hauling) | Steps | What is written about haul trips. `Off`: nothing. `Trips`: one line per trip in LogOutput.log, and each trip's plan and end in `QuartermasterHauls.jsonl`. `Steps`: every pick-up, walk and drop in that file as well. |
| `OtherSides` (Mining) | on | When the place the game picks to stand by a rock face cannot be walked to, or there is none (crew inside the ship, by an asteroid), the rock is worked from another side the crew member can walk to, the shortest walk first. Off: the game's pick only. |
| `HaulValuables` (Mining) | on | Haul Valuables is offered on loose ore, ice, regolith and gangue on asteroids and derelicts. Off: not offered. |
| `UnloadOre` (Mining) | on | Crew on auto-task, with the Haul duty, take the ore they mined to your haul zone when they have no room for another piece or no mining job is left for them. Off: they keep it, as in the game. |
| `ValuablesMinPrice` (Mining) | 50 | What one piece has to be worth, at the game's base price, for Haul Valuables to take it. 0 = everything, gangue included. |
| `PrimaryRemovable` (Airlocks) | on | The Primary Exterior Airlock can be uninstalled and installed, as long as its ship keeps another exterior airlock. Off: fitted for good, as in the game. Read when the game starts. |
| `InstalledEquipment` (Find) | on | Find aboard shows the "fitted equipment too" tick (itself off each time the box opens). Off: no tick, only things you can pick up. |

## Known limits

- A stock list holds kinds of item, not numbers. There is no "keep 10 of these".
- The list is by exact item kind. Two items that look alike but are different kinds need one of each.
- A crew member needs a free hand or pocket for the item. Someone holding a tool in each hand is passed over for the job; if nobody can carry it, the job waits.
- A stack is sent for only when a container, or a spot in a haul zone, has room for all of it.
- Room is kept for a spot, not against the game itself: when a thing is put down, the game first tops up a stack of its kind within two tiles, whichever spot was meant. Someone on the way to that stack then finds it full and goes elsewhere.
- A toolbox in a container counts as a toolbox; the tools inside it are not added to the list.

## Saves

Code only, with one new item: the loose Primary Exterior Airlock. The stock list is stored on the container and saved with the game. Which ore a miner mined, and what a crew member on a haul trip is carrying or was sent for, is stored on them in the same way. If you remove the mod, the lists and notes are ignored and nothing else changes. Install any loose primary airlock before removing the mod, because the game does not know the loose form without it.

## Install

- **Steam Workshop:** subscribe to [this mod](https://steamcommunity.com/sharedfiles/filedetails/?id=3852954080) and to [BepInEx Mod Loader](https://steamcommunity.com/sharedfiles/filedetails/?id=3741030124), which copies the mod's DLL into BepInEx when the game starts.
- **Manual:** copy `Quartermaster.dll` into `BepInEx\plugins`. Needs BepInEx 5.
