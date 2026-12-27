# Quartermaster changelog

## 0.6.3

Test build. Not released.

- **Moving the primary airlock is now part of Torchship** (0.22.0 or later), with its setting `PrimaryRemovable` gone. With both mods updated together, a loose Primary Exterior Airlock you already have goes on working. If you do not use Torchship, install any loose one before you update.

## 0.6.2

Test build. Not released.

- **Guns kept loaded.** Keep Stocked is now offered on your ships' guns and launchers. Choose it once, on an empty gun if you like, and crew on Haul keep it loaded from the ammunition aboard, before their other hauling: loose on the deck or in any unlocked storage, a kept-stocked ammunition rack included. They bring a stack at a time, whenever a whole stack has a place in the gun. Nothing is taken out of a gun to fill a rack, or out of one gun for another. Stop Stocking ends it. Setting: `KeepGunsLoaded` under Hauling.
- **Rubbish goes to the garbage furnace.** With a garbage furnace aboard (Able Spacer has one), crew on Haul take loose rubbish on your own ships to the nearest one with room, once their other hauling is done: scrap trash, gangue, ice gangue, empty meat packaging and cigarette ends, in a haul zone or anywhere else. Quest items are left alone. You still decide when it burns. Gangue sells for 2 each: to keep it, turn the setting off or put it on a container's Keep Stocked list. Setting: `TrashToFurnace` under Hauling.
- **Room is kept for what is on its way.** Every thing on a haul trip has its spot in the haul zone kept for it until it is put down. Two crew are no longer sent to the same spot, and a nearly full zone is not sent more than it can hold: what has no spot stays where it is, with its job, until there is room. Kept-stocked containers count the same way, square by square and stack by stack.
- **Crew look before they put things down.** The spot is looked at again on arrival. If something is lying there by then, or there is no way to it, they go on to the next free spot in the zone, then to another zone that takes the thing. Nothing is put down outside the zone while there is room in one. After three more tries, or with nowhere left, they set the thing down on the nearest free deck outside the zone and leave its haul job on it. It is then left alone for five game minutes, and for longer each time the same thing has to be set down again, up to an hour. Its job says "No room in a haul zone, waiting." Paint Haul over it, or choose Resume Task(s) from its menu, to have it hauled sooner.
- **Containers in a haul zone are used.** When the zone's deck has no spot left for a thing, planned trips put it in an open container standing in the zone that takes it. Kept-stocked containers are still left out.
- **A trip that is broken off gets finished.** After an order, an emergency or sleep, crew on auto-task put away what they still carry before anything else, off shift too, except that tired crew sleep first. It does not matter how long they were busy. Their room and their jobs are kept for ten game minutes and then go to whoever is free. Someone knocked out, dead or gone lets go of them at once. With auto-task off they keep what they carry, say so once in their log, and carry on when it is switched back on. If something breaks the trip off three times in a row, they leave it for ten game minutes and take other work.
- **Stock fault fixed: Resume Task(s) hauls.** Chosen on a thing with a haul job, it sent the crew member to the thing and struck the job off without moving anything. Now they haul it, before the rest of any trip they are on.
- **Things put in a kept-stocked container stay there.** Something that also had a haul job was taken out again.
- **Trips survive a save.** What a crew member was carrying on a haul or restocking trip when the game was saved is put away after loading, and what they had not picked up yet is an ordinary haul job again. Saves from earlier versions load as before.
- **Restocking runs on the same planner.** One trip takes several things to several containers, each with its room kept. A container that is full on arrival, or has been taken off the list, means the next one that stocks the thing.
- Miners taking their ore to the haul zone keep their spots in the same way. If the zone is full when they get there they keep the ore, as before, and say why.
- Setting: `Reserve` under Hauling. Off: trips are planned without keeping room, and a broken-off trip is only finished by crew on shift within ten game minutes.

- **Crew fill the backpack.** Things picked up on a haul now go into the bag the crew member wears or holds first, for as long as it takes them and has room, and pieces of the same kind are gathered into one stack. Hands and the drag slot come after. In the game anything that can be dragged, ore above all, is never put in a bag, so a crew member with a drill in one hand and a backpack in the other carried one piece a trip. Restocking trips and ore being mined use the bag the same way: a miner no longer drops one kind of ore to drag the next while the pack is empty. Nothing they hold is dropped or swapped out, even if a thing meant for the bag will not go in, and suits, tools and guns are not used as bags. In gravity or under thrust a trip stops short of the weight that would leave them struggling to walk. Setting: `UseBags` under Hauling.
- **Ore in the haul zone is left there.** Crew no longer pick up a piece that already lies in a haul zone that takes it, take a stack out of each other's hands, or carry the same piece round and round. When a stack is put down, the haul jobs of every piece in it are done. A trip that puts nothing down is not started again for a minute.
- `Load` under Trips counts stacks on a haul trip when `UseBags` is on: six single pieces of ore gathered into one stack are one.

- **Miners bring in their ore.** Mining a deposit puts the ore in the miner's own hands and bags, and nothing made them put it down again. Now crew on auto-task take the ore they mined to your haul zone: before their next mining job when hands, drag slot and pack have no room for another piece, and when there is no mining left for them, before other work. Each stack is walked to its own spot, and then they go back to mining. Only ore they mined themselves: tools, and ore you gave them to carry, stay with them. It needs the Haul duty and a haul zone on your ship. With no zone, no room in it or no way to it, they keep the ore, say so once and carry on. A deposit gives far more ore than a crew member can hold, and the rest still falls on the rock: use Haul Valuables for that. Setting: `UnloadOre` under Mining.

- **Haul Valuables.** Right-click any loose ore, ice, regolith or gangue on an asteroid or a derelict and choose Haul Valuables: every ore and all the water ice lying loose there gets an ordinary haul job, and the gangue, loose regolith and methane ice stay where they are. Nobody has to mark pieces one by one. Things that already have a job, or already lie in a haul zone, are left as they are. The crew member's log says how many of each were marked and how many were left as waste. It is one look round: ore mined afterwards needs the order again. Settings under Mining: `HaulValuables`, and `ValuablesMinPrice` for what one piece has to be worth (50 by default).

- **Stock fault fixed: crew in the ship can take mining jobs.** Before walking to a job the game picks one place to stand, the one nearest in a straight line, and tries only that. Looking for it, it skips any compartment without a door unless the crew member is already outside, and an asteroid has no doors. So for anyone inside the ship it found nowhere to stand by a rock face, and every mining job went red: "Cannot reach Dark Regolith". A place it did find could also be one they could not walk to, such as a sealed pocket in the rock. Now, when the game's pick cannot be walked to, the crew member works the rock from another side they can walk to, the shortest walk first. The game's pick is kept whenever it can be walked to.
- The log lists the first 40 rock faces worked this way, with where from and why. Setting: `OtherSides` under Mining. Off: the game's own pick only.

- **Jobs that cannot be done no longer keep crew from the rest.** Someone looking for work gives up after about ten jobs that cannot be done. With nearest-first order those were the same ten every time, so a crew member could study and watch TV on shift with plenty of hauling waiting further off. Jobs that have been tried and failed now come after all the others.
- **Stock fault fixed: haul jobs for things already in your haul zone go away.** When a stack was carried in, the jobs on the pieces under its top one stayed on the list, red, for ever. They are now taken off the list the next time someone looks for work. If a zone set to that kind of thing would take it too, the job stays. Setting: `DropFinished` under Hauling.
- **Stock fault fixed: Cancel reaches the whole stack.** Cancelling a stack's jobs took only the top piece's, so the job seemed to come back when the stack was moved. Now every piece's jobs go. Setting: `CancelStacks` under Hauling.

- **Haul trips that fit.** Hauls to stockpile zones are now planned the way picking things up really fills hands, the drag slot and bags. Nothing is taken along that would not fit, that would make the crew member drop what they are dragging, or that would join a stack they already carry. Things that can only be held or bagged are picked up before things that can be dragged.
- **Each thing gets its own spot.** Every thing on a trip is given a free spot in a stockpile zone that takes it, or a stack of the same kind there with room for all of it (several of one kind share a spot, up to a full stack), and the crew member walks to each spot and puts that thing down there. No more items dropped on top of each other or over the edge of the zone.
- Nobody is handed a haul they cannot lift. If one reaches them anyway, the job goes back on the list in red with the reason.
- A haul job stays on the list until its thing is put down in a zone. Anything still carried at the end of a trip is walked to a spot of its own, not dropped where the crew member stands.
- Each haul trip writes one line to the log, saying what was put away, what was left and why. Setting `Trace` under Hauling: with `Steps` (for now the default) every pick-up, walk and drop also goes to `BepInEx\QuartermasterHauls.jsonl`.
- Setting: `Planner` under Hauling. Off: the game's own haul trips.
- **Stock fault fixed: haul jobs no longer turn into pick-ups.** The game turns each haul job of a trip into a plain pick-up while the trip runs. If the trip was cut short, the next crew member picked the thing up and kept it. A job let go part-way through now stays a haul job, and jobs saved that way are mended on loading. Setting: `KeepHaulJobs` under Hauling.
- `Load` under Trips now also caps haul trips to stockpile zones (8 things by default).
- **The primary airlock can be moved.** The Primary Exterior Airlock, which the game fits for good, can now be uninstalled and installed again, like the secondary. Take it out, build the hull further forward, and fit it at the new front. Uninstalling it needs a structure cutter and gives a loose Primary Exterior Airlock. Installing it needs a welder, and it fits wherever a secondary would. It is in the build menu with the hull parts.
- A ship always keeps at least one exterior airlock. The primary comes out only while another one is installed on its ship, and the same rule now stops you uninstalling, dismantling or scrapping a secondary that is the ship's last airlock. As with the secondary, an airlock with a ship docked at it cannot be uninstalled.
- Setting: `PrimaryRemovable` under Airlocks, read when the game starts. Off: the primary is fitted for good, as before. This adds one item to the game, the loose primary airlock. Install it before removing the mod.
- **Find aboard can find installed equipment.** Ctrl+F has a second tick, "fitted equipment too", under "docked ships too". It is off each time the box opens, and with it off the search is as before. Ticked, it also finds things installed on the ship: signal boxes, alarms, thermostats, pumps, scrubbers, heaters, coolers, batteries, terminals, the nav station, reactor parts, mounted canisters, lights, doors and airlocks, lockers and racks, beds and chairs, exercise machines. Their names are tinted and the line says "installed". Six signal boxes are one line; click it to step through them one at a time.
- They are found by the name the game shows, by their short name, and by the model, so `signal`, `box` and `SB-8011` all find a signal box. A renamed one is found by its new name and its stock one.
- A thing that is on and one that is off are the same line: the state in brackets is left off ("Door", not "Door (Closed, Locked)"). Damaged ones get a line of their own.
- When everything on a line is in the same kind of room (bridge, galley, reactor room), the line says which. The marker over the thing names the room as you step through.
- An installed find is outlined the way the game outlines an objective, which shows even in a room your crew cannot see into, as well as the brackets and pulse items get.
- Walls, floor tiles and conduits are not listed unless you type their name, and then as one line per kind with a count, never one per tile.
- Setting: `InstalledEquipment` under Find. Off: the tick is not shown, and the box finds only things you can pick up.

## 0.4.7

- **Auto-task off means one job.** Fuller haul trips and restocking trips no longer add extra items for someone with auto-task off. They do the haul you gave them and stop.

- **Wreck containers.** When one of your crew walks into a compartment on a ship that is not yours, the unlocked containers in it are looked into, once. After that, whatever is inside that one of your kept-stocked containers wants is fetched like a loose item: a crew member goes to the container, takes it out and carries it home. Nobody knows what is in a locker until someone has been in the room. Nothing is written to the log: the haul jobs appearing is the sign. Locked containers show nothing until they are unlocked. Where the hull is open to space, it takes being within six tiles with a clear view. Containers on your own ships are never emptied. Settings under Wrecks: `CheckContainers`, `CheckReach`.

- **Salvage Parts: Pristine.** An optional fourth choice on an ordered build that takes only parts the game itself calls pristine. Off by default; turn on `PristineChoice` under Salvage.

- Fixed the item finder miscounting stacks: every item in a stack was counted, and listed as a place, on top of the stack's own count. Two stacks of 17 and 5 showed as 42 in 22 places; they now show as 22 in 2 places.

- Fuller haul trips no longer take a second item that has to be dragged. Only one thing can be dragged at a time, so the first was being dropped for the second.

- **Salvage.** On a derelict, right-click anything installed and choose Mark for Salvage: it gets an ordinary uninstall job, and as soon as it is loose, an ordinary haul job, so it ends up in your haul zone without a second pass. Mark things as you walk a wreck and the crew follow behind. The same thing is a job tool for painting over many at once: press Ctrl+U to pick it up without opening the PDA, or use the SALV button next to Uninstall in the PDA's job tools. The quick key steps through what it marks, written under the cursor: equipment, then conduits, then everything, then put down. The button follows the PDA's filters. Using either on something already ordered uninstalled adds the haul. Cancelling the uninstall cancels the haul with it. The haul follows however long the uninstall takes. It has its own icon, and the PDA's filter panel moves down to make room for the extra button. It works on derelicts only: the action is not offered on your own ships or on a station, and the tool painted over them orders nothing. Settings under Salvage: `Tool`, `Key`.

## 0.3.4

- **Crew take the nearest job.** The game gives a crew member the first job on a duty's list they can do, in the order the jobs were made, so with work spread over a ship they walk end to end between single jobs. Within each duty, jobs are now offered in walking order from where the crew member stands. Duty priorities still decide which kind of work comes first, and jobs you give someone by name still come before the rest. Setting: `NearestFirst` under Jobs.
- **Fuller haul trips.** The game's own hauling only gathered more items from the same room and within eight tiles of the first. It now keeps adding the nearest haul jobs, from any room, until the hauler's hands, pockets and dolly are full or the zone is. Distance is measured by walking, through doors and round walls. How far a hauler looks depends on how far the load has to go: 40% of the walk from the first item to its destination, never less than 3 tiles or more than 60. Settings under Trips: `FullLoads`, `GatherShare`, `GatherLeast`, `GatherMost`.
- **Find aboard.** Ctrl+F opens a search box: type part of a name to see how many of it are aboard and where (which container, who is carrying it, or loose on the deck). Click a line to move the camera there; the thing is bracketed and pulses for a few seconds. When a line covers several places, click again to step through them. Can include docked ships.
- **Gives way to other job mods.** If another mod changes how crew pick or batch their work, such as Smart Orders or Smarter Hauling, nearest job first and fuller haul trips are left to that mod, and the log says so. Everything else here carries on. Setting: `GiveWay` under Compatibility (Auto, Always, Never).
- Stock fault worked around: when the game's search for more parts to deliver on one trip fails, the crew member now delivers the one part and carries on, where before they stood planning for ever.

## 0.2.6

- **Fixed a stock fault: crew stop hauling after a load.** Deliveries of parts to builds ordered before the save lost their action when the game was loaded. Anyone who took one stood idle and never got to the hauling below it. The missing action is now put back when it is needed.

## 0.2.5

- **Fixed: only the crew member you had selected could finish a restocking trip.** Anyone else fetched the items, was refused at the container, and ended up carrying them about. Everyone can put away now.

- **Salvage parts for your builds.** With a wreck docked, choose "Salvage Parts" on anything you have ordered built. Quartermaster counts what all your ordered builds still need, takes off the loose parts you already have, and orders the rest uninstalled from the wreck: the same kind of thing you are building, weighing soundness against how far the part is to walk from your builds (a setting, Salvage > Near). Three choices: any condition, 75%+ or 90%+. The orders are ordinary uninstall jobs and can be cancelled the usual way. Stations are never touched.
- **See inside without opening.** Point at a container and its contents are listed under its name beside the cursor: identical items counted together, what is inside a bag or kit shown one level down, "empty" when it is. A kept-stocked container also says which of its listed kinds it has run out of. Your selected crew member has to be able to see the container. Settings under Contents.

## 0.1.0

- First version. "Keep Stocked" and "Stop Stocking" on containers; loose items of a listed kind are hauled to the container by crew on the Haul duty; kept-stocked containers no longer take overflow from haul zones.
- A kept-stocked container shows a "Keeps stocked" row in the item info panel; point at it for the list.
- Crew combine trips: several nearby loose items are collected before going to the containers.
- Jobs go only to crew who have a free hand or pocket for the item. Before, someone with full hands would walk to the item and back for ever.
- Space in a container is reserved for items on their way to it, and checked for a real free place, so a full container gets no more jobs.
- Crew no longer end up with pockets full of fetched items: with no room anywhere, they put them down.
- New "Put Away" action on a kept-stocked container.
- Restocking jobs and crew part-way through one now survive saving and loading. Before, the game dropped them on load.
- Works around a stock bug: parts inside a container could keep the game's "belongs to a job" mark, and repairs then ignored them. The mark is now cleared on everything inside containers standing on your ship.
- Keep Stocked is offered only on storage you can open and put general goods in, not on every object with an inside.
