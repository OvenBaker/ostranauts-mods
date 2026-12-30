# Torchship: changelog

What changed for players in each version, newest first. For game version 1.1.0.7 (also runs on 1.1.0.4).

Nothing has been released yet.

## 0.29.0

Test build. Not released. Needs Ad Aspera 0.15.0. **Take FlightPlan.dll out of your plugins folder:** its modules are in Torchship now. If it is left there it does nothing.

- **The Flight Plan and Cruise modules are part of Torchship.** The modules you own, your plans and a Cruise that is holding carry on as they were. So does the nav map that shows a later moment. The setting that kept Flight Plan out of the shops is gone.
- **A new nav console module: Approach, by Testudo.** Put the crosshair on a ship or station, set a speed and a distance with the - and + keys, and press ENGAGE. It turns your ship to the target, closes at that speed, brakes, stops at that distance (1 km at the least) and turns on station keeping. Station keeping goes by your throttle: in a planet's air, have it open far enough to hold the ship up. The display shows how long it will take and the delta-v, and which part of the approach it is on. It uses thrusters or rotors, whichever the engine mode says. It does not look out for anything in the way, and does not warn you if you have too little gas. Sold where Course Plot is sold, on about a quarter of restocks, but not by Polaris.
- **Approach View's screen is crisper,** with less glow round its lines.
- **Makers.** Not every nav module is Polaris's. Cruise is by Van Hummel and Air Data by NASA. San Diego's Polaris trader sells Flight Plan, which is Polaris's own, and no longer sells or buys the other two.

## 0.28.1

Test build. Not released. Needs Ad Aspera 0.15.0.

- **The open berth at both drydocks works.** A ship cleared for it stayed at the corridor with her airlock joined to the station's. She is now moored out on the deck, 12 tiles clear of the corridor.
- **The ground at Crane Three has no holes in it.** Beside the building and at the pad's cut corners the planet far below showed through.
- **The air pumps on both drydocks' refit counters have their picture.** They were magenta: the counters sold the pump the game makes its others from, not the one its own shops sell. A counter's shelf changes at its next restock, once a day.
- **Filling a suit bottle reads properly in the log.** It said "You are filling [us.his] suit bottle".
- **Our parts' names read properly in the log.** The game makes the first letter of a name small inside a sentence, so it said "the valadares Ring Reactor" and "the ring Section". Now it says "the Valadares Ring Reactor" and "the ring section", and likewise for every other part of ours.
- **The ring reactor's manual can be seen and used at its panels.** Tucked away, only a sliver of it showed at the bottom, and open, its Back, Next and Put it back buttons were off the top. The game shows nothing past a panel's own edges. Both panels are now drawn about 5% smaller, with a ledge below where the manual lies with its title showing, and the open manual always keeps its buttons on the screen.

## 0.28.0

Test build. Not released. Needs Ad Aspera 0.15.0.

- Everything in 0.25.3 to 0.27.0 below, in one build. Nothing else is new.

## 0.27.0

Test build. Not released. Needs Ad Aspera 0.15.0.

- **A new nav console module: Approach View, by Zhuangzi.** A small screen that draws the way in from your ship to whatever is under the crosshair: how far it is, how fast you close on it, how fast you slide across, how long until you are there, how wide you will pass, and the mark by which you must start to brake. Red is wrong: you will miss, or you can no longer stop in time. Over a planet it shows which way the ground is, your height and your climb. It works no controls. Sold where Course Plot is sold, on about a quarter of restocks, but not by Polaris.

## 0.26.2

Test build. Not released. Needs Ad Aspera 0.15.0.

- **Huygens Drydock's heater stands in the hall**, not in the plant room. There it never switched off, and after about nine hours of play on the spot the gas canisters beside it burst.
- **A drydock you have never been to is made again from the newest plan when you load a save.** So a save made before this change gets it too. A drydock anybody has ever set foot on, or that has a ship docked or cleared to come, stays exactly as it is.

## 0.26.1

Test build. Not released. Needs Ad Aspera 0.15.0.

- **Valadares has shops of its own.** The ring reactor is sold at a Valadares counter at the Labyrinth on Mars, its maker's home, and at a second one at Porto Nuevo. They take dollars and buy nothing. The Labyrinth always has a whole ring with all its parts, a deuterium tank and spares. Porto Nuevo has a whole ring on about one restock in four, always a tank, and spares now and then, and charges more. In a save already under way each counter is there the first time you come to its station.
- **The faction kiosk at Tharsis Landing no longer sells it.** What it still has on its shelf is gone at its next restock. A ring you already own is not touched.

## 0.26.0

Test build. Not released. Needs Ad Aspera 0.15.0.

- **A second drydock: Crane Three, on the ground at Port Yangshan on Mars.** A small civilian yard, a level of the port: ask Port Yangshan for a dock, or take the train from Tharsis Landing. It has a corridor and an open berth as Huygens Drydock has, on a pad on open ground, with Mars's weight and next to no air outside. It has a crew floor: two bedrooms of two bunks, each with its own washroom, a mess, a lounge, two terminals to study at, and a charger for suit batteries. Its hull counter sells plain plate, Minsheng's walls and floors, and the game's two dollies; its refit counter sells jets and heat for a small ship and takes old equipment. New games and old saves both have it.
- **Its fees.** $3,500 on docking and $250 an hour for the berth and crew quarters, on top of Port Yangshan's own charges. You are told both before you commit. The hours are on a line of their own in your books, are paid at the fuel kiosk, hold the ship until paid, and stop when she leaves. Huygens Drydock has no crew quarters and no hourly charge of its own.
- **Moving your transponder.** At either drydock harbour control takes the lock off your transponder if you ask, so it comes out whole and can be fitted elsewhere aboard. Leaving with another ship's fitted is a $15,000 fine and no clearance. A lost or broken one is replaced for $29,000.
- **Drydocks take ships up to a size.** Huygens Drydock takes ships up to Titanmax and Crane Three up to Ceresmax, at the corridor and in the open berth. A larger one is told so over the radio when she picks the berth, and nothing is charged. The setting `BerthSizeLimits`, in the new `Drydocks` section, turns this off at once: then any ship that fits between the walls may berth. A ship already berthed is never affected, even one you have built out past the class.
- **The Nue Pro is a rare find.** The furnishings kiosks that sold it on one restock in eight now have it on about 3 in 100, one at most. The plain Nue and the damaged Nue Pro at K-Leg's Scrap Kiosk are as they were.

## 0.25.3

Test build. Not released. Needs Ad Aspera 0.15.0.

- **The refitted ships have pictures at the ship brokers.** They were shown as a grey outline. Each now has a lit picture of the whole ship and small ones of its rooms, as stock ships do, with the new parts in them.

## 0.25.2

Test build. Not released. Needs Ad Aspera 0.15.0.

- **Opening the nav console during a course no longer plots a new one by itself.** The game took its own sliders being put back where you left them for you moving them, and half a second later plotted to the sun. Usually you were only told there was no valid course, but the autopilot lost its target. If another of your crew was at the console when the course ended, it could set off for the sun. Moving a slider yourself plots again as before, but not with nothing in the crosshair: that plotted to the sun too.
- **The autopilot's own further legs now meet ships.** When a torch course ends 300 km short and another of your crew is at the console, the autopilot flies on to the target by itself, on the thrusters if it is close. For a ship flying free or held on an orbit, that leg went to a fixed point beside the nearest planet, then another, and never arrived. It now goes to the ship and hands over beside it, as it always did at a station. If no such leg can be had, the autopilot lets go where you are.
- **A course already spoilt by this ends where it should.** If a save from 0.25.1 has a course under way whose target was lost to the sun, the course is flown to its end and the autopilot lets go there.
- **Entry points stand above their own stations again.** On each planet only one was in its right place. The others stood up to 25 degrees round the planet from their stations and slid about, so a course to one could miss it by thousands of kilometres. Titan showed one it should not have: its stations are above its air.
- **Entry points over Mars are outside the no-wake zones,** 350 km above the stations instead of 258, as those over Venus already were. `EntryHeightKm` is now the least height above the air. The ship still starts to fall as soon as the course ends: with the torch off it reaches the zone in three minutes over Mars, and in just under two over Venus.

## 0.25.1

Test build. Not released. Needs Ad Aspera 0.15.0.

- **Courses to ships now meet them.** A course to a ship flying free or held on an orbit, by torch or thrusters, used to aim at a fixed point beside the nearest planet, and ended thousands of kilometres from the ship at the planet's speed instead of the ship's. It now goes to where the ship will be when you arrive, along its own plotted course, round its orbit or falling freely, and ends 300 km short of it at its speed. If the ship changes course after you plot, plot again.
- **A course that would miss is not given.** If none can be found that ends within 30 km of its stopping point and 25 m/s of the ship's speed, the console says there is no plot. That is rare, and nearly always for a ship close round a planet, where a plot can also take a second or two.
- **The time slider shows the meeting.** The target of the course on the map is drawn where that course expects it, not straight ahead of where it is now.
- **A faint contact is flown to where the map shows it.** Its place is a guess until your sensors have it clearly, so plot again when they do.
- **Long courses no longer end in the wrong place now and then.** When a ship grew light enough on the way for the torch to step down from FULL to HALF under the torch safety or the course limit, roughly one course in ten was laid out wrongly and ended up to tens of thousands of kilometres off and still moving at hundreds of metres a second, stations included. It affected the laser reactors, not the Great Gong or the ring. All other courses to stations, planets and points are exactly as they were.
- **A jet or gas heater kept cold by a computer pilot says so** on its info panel: "computer is flying" on the jet, "cold: computer flying" on the heater.

## 0.25.0

Test build. Not released. Needs Ad Aspera 0.15.0.

- **Zhuangzi Wide Nav Console.** One panel, one seat, and room for more on it: modules are drawn at 80% of their usual size, so all twenty of the game's can be in view together. It is not from Polaris, but it is Polaris-compatible and takes the usual navigation modules, 28 of them. It fits where a stock console does. As it wears it looks used, not torn: only a broken one looks broken.
- **Sold at the supply kiosks that sell the Course Plot module**, about one restock in four, for a base price of 26,000. It weighs 560 kg, draws 2.75 kW and comes without modules. To stop it being sold, turn off `WideConsole` in the `Console` settings.
- **If 80% is hard to read on your screen**, set `WideModuleSize` to 90 or 100. The modules are arranged again to suit when you next open the console. Fewer fit, and any with no room go to the edit tray.

## 0.24.4

Test build. Not released. Needs Ad Aspera 0.15.0.

- **Info panel lines no longer run off the panel.** On the scoop, the coolers, the peroxide parts, the extractors, the jets and the gas heaters, long ones are shortened or split in two. What a short word stands for is in the line's hover help.
- **New lines of their own:** the scoop's ram temperature, what limits a jet's heat, what your jets can use of the gas heaters, each product of the gas extractor, and the acid in a vessel.
- **Temperatures on these lines** follow your own choice of kelvin or Celsius, radiators' ratings too.

## 0.24.3

Test build. Not released. Needs Ad Aspera 0.15.0.

- **A new reactor, the Valadares ring.** A ring of very cold coils in a steel cradle, eleven tiles wide by nine deep, that holds a steady burn: 2.67 MN at 18,000 km/s on 320 kg of helium-3 an hour, or up to 3.64 MN for 595. Its thrust lever stops anywhere. With two pumps, two field banks, a metering block and four of the game's cryo pumps it weighs 1,962 kg, and 500 kg of salt on top.
- **It takes a while to start.** The coils are cooled, then the field is raised on 250 kW of the ship's own power. AUTO has it steady in 45 to 70 minutes; by hand, with the shaping knobs, it can be done in much less. It has two panels of its own and a manual that comes with it.
- **It heats its room.** What it takes out of the coils goes into the salt and from there into the air. Give the room wall coolers and radiators to match.
- **Reactor overheat alarm.** If the room, the salt or the coils get too hot you are warned as you are of a collision, wherever you are on the ship, and time goes back to normal. What to do about it is up to you. No time can be skipped while it is on, and a skip that would run into it stops there. If the coils warm too far, or the power goes, the field is lost and the coils, the banks and the metering block are damaged.
- **Liquid deuterium**, its second fuel, and a large vacuum flask to keep it in: 6,500 kg, $9,600 empty, no power needed. Refuel kiosks sell the fuel wherever they sell heavy water. A little of it always boils off, 65 kg a day from each tank. Less is lost while the ring runs, because it burns that vapour first. The ring does not burn heavy water, and heavy water cannot be turned into it.
- **Sold only at the faction kiosk at Tharsis Landing on Mars.** About one restock in four brings a whole one: the ring, two circulation pumps, two field banks and the metering block, each to be bought by itself. Spare pumps, banks and metering blocks come separately, and there is always a deuterium tank. The cryo pumps are the game's own, sold where they always were.
- **The Great Gong comes whole too.** On about one restock in four the faction kiosk at Ceres has a complete seven-section rail: breech, six rail sections, crossing and chamber. Before, you could never find all of it in one visit. The spare parts turn up as often as they did.

## 0.24.2

Test build. Not released. Needs Ad Aspera 0.15.0. This is 0.24.0 with one mend. The ring reactor comes in 0.24.3.

- **At the tandem nav console, choosing the seat you are already in no longer has you get up and sit down again.** You stay in the seat, and the screen comes back if you had closed it. Choosing the other seat still has you get up and move across.

## 0.24.0

Test build. Not released. Needs Ad Aspera 0.15.0.

- **The Air Data module has no setting any more.** With the mod on, it is sold. A leftover `AirDataModule` line in your settings file does nothing and does no harm.

## 0.23.1

Test build. Not released. Needs Ad Aspera 0.15.0.

- **The Great Gong shows its wear.** Its breech, rail, crossing and chamber now scuff, scorch and lose paint as they wear, in the crate too, and past half worn the light falls on them differently. A part that still works no longer shows a hole. Broken ones have new pictures.

## 0.23.0

Test build. Not released. Needs Ad Aspera 0.15.0.

**If you have Flight Plan 0.1.2, update it to 0.1.3 at the same time.**

- **The Air Data module is part of Torchship now,** to go with the atmosphere scoop. It came with Flight Plan 0.1.2. One you already bought stays where it is and keeps working.
- **It shows the air your ship is really in.** Before, it read the game's own table, not Ad Aspera's smooth air. So the pressure was too high between the table's heights, and the edge of the air too far up: 346 km over Venus where it is 261.
- **Also sold** by San Diego's Polaris trader, besides the supply kiosks that have the Course Plot module. So every station that sells the scoop has it. Setting: Console, `AirDataModule`.

## 0.22.0

Test build. Not released. Needs Ad Aspera 0.15.0.

- **Huygens Drydock:** a new level of Cassini Spaceport at Titan, with a berth of its own. In new games and in saves you already have. Ask Cassini for a dock and pick it from the list, or take the lift.
- **It costs $5,000 to dock there,** once each time, on top of Cassini's usual fees. You are told before you commit. Coming by the lift is free.
- **Or lie in the open berth:** the same charge, but the ship is moored out on the deck, 12 tiles clear of the corridor, with her airlock free. You need suits to get in and out. Take the airlock out, build forward, and fit it at the new front.
- **The Primary Exterior Airlock can be moved,** anywhere, as long as the ship has another exterior airlock fitted. In the open berth the last one comes out too, but the port lets no ship leave without one. This was in Quartermaster until its 0.6.3: update both mods together. A loose primary you already have goes on working, and no longer breaks when it is hit.
- **An open deck under your ship:** Titanmax, 101 by 112 tiles, marked and lit, with no walls, at the end of a corridor from the hall and with a suit lock at each side. Walk round the hull in a suit, build outwards over it, and leave things on it. Goods left where a ship would lie keep her from docking.
- **Build straight from the racks:** hull parts bought there go into a delivery bay for 4,000 pieces, and your crew fit them to the ship in the berth without hauling them first. Everything else arrives in a marked zone in front of it.
- **Langdon-Phillips Hull Counter:** plain Testudo walls and floors and conduit by the hundred, enough for a 20x30 hull in one visit for $17,000 to $36,000. Langdon-Phillips' own plate stands beside them, at ten times the price or more, with doors, windows, both kinds of exterior airlock, vents, lights and patches.
- **Titan Shipyards Refit Counter:** everything for a Sulaiman reactor or a full set of jets, always in stock. Halcyon-Reyes and Osei-Brandt jets, tanks, couplers, hoses, coolers and radiators. Nothing by Titan's rivals, so no gas heaters: only they make them.
- **It takes your old equipment,** any maker's, worn or broken, for an eighth of its worth. Put it in the Trade-in zone and sell it from there, or haul it home and do better.
- **Testudo prices** at both counters, about half what a furnishings kiosk charges. They restock once a day.
- **Fuel, air and power** from a kiosk by the lift, at Cassini's prices.
- **Loose hull walls pile in fives,** like floors, everywhere in the game. Aerodynamic walls stay single.
- **The atmosphere scoop can be installed at last.** It had no Install, and one fitted by other means had no Uninstall. Scoops you already bought work too.
- **Damaged two-panel and tandem nav consoles can be installed** without mending them first.
- **Hoses and splitters are really for sale now.** Shops threw them away as they stocked their shelves. They go into crates and lockers too. Loose ones you already have need fitting and taking up once first.

## 0.21.0

Test build. Not released. Needs Ad Aspera 0.15.0.

- **What you burn in your jets now matters.**

## 0.20.0

Test build. Not released. Needs Ad Aspera 0.15.0.

- **Kang Oxygen Extractor.** Takes oxygen, and nothing else, out of the room or out of a bottle at its nozzle, and presses it into the bottle on its ring. One gram a second from cabin air, up to four from richer gas. One tile by four, 1,000 W, $5,200.
- **Gas Extractor.** Sorts the mixture from a bottle, coupler or hose. Two gases of your choice, among nitrogen, oxygen, carbon dioxide, methane and ammonia, come out pure on its right side, and everything else by the waste ring at the bottom. Choose them in its menu; it remembers when you take it out. 4.5 kW, 320 kg, $65,000.
- **Neither knows when a bottle is full.** Fit a pressure valve to the machine, or it goes on until the bottle bursts. One valve guards all three of the gas extractor's outlets. An outlet with no bottle on it vents into the room.
- **They follow a wall sensor** if you pick one on their panel, as the stock scrubbers do. In a time skip they stand still, like the stock pumps.
- **Sold** where the stock scrubbers are, mostly the furnishings kiosks. The gas extractor is the rarer. Damaged ones are at K-Leg's Scrap Kiosk.

## 0.19.0

Test build. Not released. Needs Ad Aspera 0.15.0.

**If you fitted a peroxide intake with an earlier test build, uninstall it before you update.** The new one is a tile wider, and the old one would come back half a tile off.

- **Seven electrojets.** Gas jets that get more thrust out of the same gas when it is hot, for a lot of power while they fire. The Obuya Jiko is small and cheap and needs hot gas from elsewhere aboard. The Bellandi Saetta N and Saetta S lock together two tiles apart, and each pushes 5% harder while the other works. The Halcyon-Reyes Serenade heats its own gas to 1.6 times the thrust. The Tsukuyo Nue goes across a corner, and the Nue Pro does the same with a better nozzle. The Osei-Brandt Shire has the thrust of six S-Lifts. Without power they fire cold, like any gas jet, and they never take a battery below a tenth.
- **The Serenade has two settings,** on its own menu. Set to performance it gives 1.75 times the thrust by itself, and puts more heat into the room. It keeps its setting when you take it out.
- **Five gas heaters.** The Bellandi Barrel Heater, Tsukuyo Heater Module and Obuya Kiln stand on the floor. The Tsukuyo Orochi and Bellandi Compressore are gas intakes with a heater built in, for three canisters and for one. They work together wherever you put them, and warm the room they stand in while you burn.
- **Heaters join up.** Set side by side, or in two rows facing each other, they share one pipe between them. There is nothing to lay, and it is only for looks.
- **Heat adds up.** The heaters aboard and the one in a jet work together, up to 1.75 times the thrust of plain gas. How hot the gas is depends on the heaters and intakes you have working, not on how you fly. The nav console shows it as "jet gas x1.75". Stock jets take no hot gas.
- **Peroxide is hot gas like any other.** The peroxide intake now feeds any jet that takes hot gas, at 1.8 times the thrust of plain gas, with no power for heat. Those jets burn peroxide before ordinary gas; "Switch Off" on the intake's menu stops that. Stock jets cannot use peroxide, and the intake says so.
- **The peroxide intake is bigger and feeds more.** Three tiles by two, with its tank on the back right tile, and gas for two Cobs. On a generator's tank it leaves no room for a recovery condenser's oxygen vessel.
- **The peroxide jet is now the Osei-Brandt Cob:** 1.75 times the thrust it had, for $12,000, with a new picture. Without peroxide it burns ordinary gas, and gas heaters heat it. It still needs no power. Those already on your ship become the new one. It is still sold at the supply kiosks, beside the peroxide intake and tank.
- **Peroxide costs $5 a kilogram,** up from $2.40, on trial. A full tank is $5,470 before the region's factor. If you had an earlier test build, your settings file still has the old price (`PricePeroxide`).
- **The stock Chimera is now an electrojet, the simplest of them.** It gives 1.35 times the thrust of plain gas, not twice, needs 228 kW for that at full thrust in one direction, and costs $7,000, not $12,370. This applies to every Chimera in the game, those already on your ship too. A ship with Chimeras and no battery to speak of has half the delta-v it had. Without the mod they are stock again.

## 0.18.1

Test build. Not released. Needs Ad Aspera 0.15.0.

- **Brave New World 'Great Gong 大锣' Reactor.** A second kind of fusion torch, for heavy ships. It lights each target with a slug thrown down a rail, in place of lasers. You build it on the deck from four parts: a Gong Breech at one end, a Gong Chamber at the other, and between them five to ten sections in one straight line, touching. One of the sections, in the middle, must be a Gong Crossing, which crew can walk over. The rest are Gong Rail Sections. It takes the cryo pumps, fuel regulator, pellet feeder and MHD generator you already know; the coils and vacuum pumps are built in.
- **3.15 MN at 17,000 km/s with seven sections**, on 400 kg of helium-3 an hour. More sections give a little more of both for the same fuel. It needs four sound cryo pumps, and the chamber takes five. With everything fitted it weighs 800 kg.
- **On or on standby.** It has no quarter or half rate. Its torch safety holds 3 g, where every other torch is held to 2 g, so a ship under 107.1 t with seven sections gets no thrust from it with the safety on. A course that would go over the limit is refused, and the console says the lightest ship that may fly it.
- **Its own start-up panel**, ten steps from left to right, with a cut-out of the rail as you built it: which section is charged, which is worn and which is broken. A shot is played back 100,000 times slower than life, as the plate beside it says.
- **Its own engineering panel**, to the right of the first, with a green tube: the slug, the rail, performance and cooling, for the ship as it is or for one you set up yourself.
- **The rail wears** as it burns fuel, ten times as fast as a stock laser. The worst section holds back all the others, so mend that one first. A broken section, or a crossing out of place, puts the reactor out.
- **Sold in parts**, only at the CCRE faction kiosk that sells Brave New World's railgun, in the CCRE Government Offices at Ceres. It takes dollars or CCRE scrip. Rail sections are there on half its restocks, up to four at a time; each other part on about one in four. Nothing of it is sold at K-Leg. No ship is made with one. Prices and the parts' own weights are placeholders.
- Every other reactor, and its 2 g safety, works as before.
- **Shops stock the numbers they were meant to.** The Polaris trader has one or two two-panel consoles, where it always had two. K-Leg's scrap kiosk has damaged cross couplers and pressure valves one or two at a time, where they always came in pairs.

## 0.17.1

Test build. Not released. Needs Ad Aspera 0.15.0.

- **Packed radiators are half as wide as fitted ones**, as the game's own cooler is: one tile, two and three for the 3, 5 and 7 wide, all two deep. They were as big packed as fitted. Ones you already own take the new size when you load. A packed 7 wide one may sit half a tile off its old spot until it is moved.

## 0.17.0

Test build. Not released. Needs Ad Aspera 0.15.0.

- **Atmosphere scoop.** A 4x5 machine that stands on any floor, with a duct through the deck to a mouth under the hull. Flying through air, it bottles part of what crosses its mouth into the vessel behind its outlet, cooled to room temperature: about 43 kg a second at 150 m/s in Venus's cloud layer. Nothing comes in when docked, hovering or in vacuum, and it shuts its own mouth when the rammed air gets too hot. It draws 5.5 kW while it works and does not heat its room. A mouth lever in its menu shuts it. A big, heavy machine: 1,200 kg, $80,000. Sold only at the Venus cloud cities, one restock in five at the supply kiosks of Long Beach Terminal, Cloudbreak and Porto do Encantado and at the Kang trader in the San Diego Mall; now and then damaged at their Aerostat scrap kiosk. Its price and power are the author's; the rest are placeholders.
- **4x4 bulk tank.** 13.2 m3 at 41.4 MPa, lying wholly under the deck: crew walk over all of it. In the same four designations as the other tanks, and sold where the 3x5 is. It lines up behind the scoop. Its picture shows three cylinders under the deck grating, with a small flat designation plate at the centre.
- **Our parts are in shops at steadier odds**, a first fit on the scale of the stock game's own chance-based sellers, to be judged in play. Everyday parts are there on about half the restocks at their shops: the small N2 and O2 tanks, cross and straight couplers, the pressure valve, the ammonia canister and the peroxide tank. Most other parts about one restock in four: the 2x2 tank, the 3x5 and 4x4 N2 tanks, the other fittings, the standard cooler and five-wide 450 K radiator, the radiator pump, the sleeve and the peroxide jet and intake. The specialist ones about one in eight: CO2 and any-gas tanks, the 3x5 and 4x4 O2 tanks, the other coolers and radiators, the 550 K radiators, the L-pumps, the evaporator and the peroxide generator and condenser. A hose of some kind is there on a little over half the restocks, not four in five. Furnishings kiosks no longer have every cooler and radiator every time: the standard pair about every other restock, each other size about one in five. Damaged ones at K-Leg's Scrap Kiosk: the common parts on 10 to 25 restocks in 100, the rest 1 to 5. At the other scrap kiosks, which have only our coolers and radiators, the damaged standard pair about one restock in five and the other sizes 1 or 2 in 100. The Flotilla's broker no longer has a damaged tandem console.
- **Plainer tank pictures.** Every one of our gas tanks now has plain closed ends: no valve, gauge or pipe stub on it, since nothing is piped to a tank and the gas cannot be turned off there.
- **The torch pushes a fifth harder on the same fuel.** Exhaust leaves at 12,000, 13,200 and 14,400 km/s at QUARTER, HALF and FULL (10,000, 11,000 and 12,000 before). Fuel use and heat with one laser head to a feeder are as they were. Two feeders and two heads give 2.28 MN at FULL.
- **A ship reaches its g limit sooner.** With the safety on, or a low course limit, some ships drop to a lower rate where they held a higher one before. A fuelled CR-53b with the safety on now flies at HALF, not FULL. Switch the safety off, or raise the limit, to use the higher rate.
- **A second laser head on a feeder** adds 12% to thrust and exhaust speed, for a quarter more heat. It added 30% before, for well over half as much heat again. Two feeders with four heads now need 3.5 pumps at FULL, and one feeder with two heads needs 1.75.
- **A third head on a feeder does nothing.** It stays dark. One feeder with three or four heads flies as one with two.
- **Fuel figures for a plotted course that asks for more than the tanks hold** are put right. The part past empty was counted at FULL's economy, even where the ship would fly at HALF or QUARTER, so the shortfall read too low and the trip too quick.
- **The rare course the drive could not plot itself**, such as with no cooling pump, is charged at the economy of the rate it is flown at. It was charged at FULL's.
- **The older continuous drive** (`FixedRates` off) has the same exhaust speed as the new one, so it uses a sixth less fuel for the same thrust.
- **A course already plotted and saved** flies as it was plotted, at the old thrust and for the fuel it was plotted with. Plot it again for the new figures.
- **Fuel prices vary by region.** Helium-3 is cheapest at Luna ($8.00 a kilogram) and Titan ($8.50), $10 at most ports, and dearest at Mercury and the two stations orbiting the Sun ($12). Heavy water is $0.44 at Ceres, the Jovian moons and Titan, $0.55 at K-Leg, Mars and Deimos, and up to $1.10 at Mercury. K-Leg's prices are as before. The settings are `PricesHe3` and `PricesHeavyWater`; a settings file from an earlier build has them empty, which means one price everywhere, so delete those two lines to get the new ones.

## 0.16.0

Test build. Not released. Needs Ad Aspera 0.15.0.

- **Two-panel nav consoles on ordinary ships.** About one in seven ships with a reactor or weapons, and one in twenty others with a bed or a toilet, now has one in place of a stock console. Pods and racers have none. Its panels come named and laid out: Flight, and Approach or Weapons. It has the modules the ship would have had, and usually four or five more. In a wreck it is worn or broken like everything else. Only ships the game makes from now on are affected: yours, and any already in your save, stay as they are.
- **Also in more shops.** K-Leg's fixer has one now and then, and damaged ones turn up at the Flotilla's broker and K-Leg's scrap kiosk. San Diego's Polaris trader always has one, as before.
- **Stock wall coolers are gone.** Broken and loose ones aboard any ship are now swapped for our cooler and radiator too, not only the working ones. The furnishings kiosks sell our coolers and radiators in equal numbers in their place, of every size and both ratings, the standard cooler and the five-wide 450 K radiator most often. Scrap kiosks have the damaged ones, of every size too.
- **Every part is in a shop.** Hoses are easier to find: a supply kiosk has one most days, and K-Leg's scrap kiosk now has them too, beside its couplers. Tanks come in every designation, CO2 and any gas as well as O2 and N2, and the broad tank in O2 too. K-Leg's scrap kiosk has damaged hoses and damaged tanks of every kind, and the Flotilla's broker now and then a damaged tandem console.
- **Loose finds.** Couplers, valves and hoses, and more rarely gas tanks, peroxide tanks and broken peroxide generators, lie among the rest in wrecks, holds and locked crates.

## 0.13.0

Test build. Not released. Needs Ad Aspera 0.15.0.

- **Peroxide generator.** 3.6 kW without a reactor, from hydrogen peroxide. A crew member starts it by hand with no electricity at all, so it can wake a ship with flat batteries. It goes through the hull wall, two tiles wide, and burns 36 kg an hour whether or not the power is used. Its power goes into a conduit in the wall behind the cable box, at its right end.
- **Peroxide tank.** Stands right against the generator and holds 1,094 kg, 30 hours of running. A yellow canister marked HTP, for high-test peroxide. Sold empty. The refuel kiosk has a new row for peroxide, at $2.40 a kilogram before the region's factor.
- **Recovery condenser.** Stands at the generator's left side and gets oxygen back out of the exhaust, into the vessel in front of it. It needs a hull radiator to itself, and gets back a fifth of the exhaust at most. With the Ship's Water mod (not required) the water it gets back goes into the ship's drinking water tanks; without it, overboard.
- **Peroxide jets.** Manoeuvring jets with 1.8 times an S-Lift's thrust for the same propellant, which need no power. They go through the hull where a CL-03 does, two tiles wide, and burn peroxide from a new peroxide intake with a peroxide tank standing in it. One tank can serve a generator and an intake together. They fire along with your stock jets, each kind from its own tanks; if one runs out, the other flies on alone.
- **One more refitted ship**, the TU-76a Breaker Refit: a salvage tug with a peroxide generator in place of one of its four batteries, for crews who camp on a wreck.

## 0.11.0

Test build. Not released. Needs Ad Aspera 0.15.0.

- **Entry points for realistic air.** With Ad Aspera's `RealHeights` on, each station inside a planet's air has an entry point on both sides, low down and just outside its no-wake zone, instead of one high above. Courses to them keep out of no-wake zones, where the torch would cut out half way through braking. With it off, entry points are where they were. Setting: Pilot, `EntryAboveRealAirKm`.
- **Long courses round a planet to an entry point settle more often.** The plot could give up because its first guess at the arrival time was far off.

## 0.10.3

Test build. Not released.

- **Wall coolers stand in the room against the wall, as the stock cooler does.** They were set flush into the wall. Now each has one row in the wall and one on the floor, and needs clear floor in front. The small one is one tile wide, the standard two and the large three. A stock cooler that is swapped leaves its new cooler exactly where its own body stood, with the radiator behind it, and the two cover just the tiles it did.
- **Radiators claim only the middle of the wall they hang on, as the stock cooler does**, and leave the wall tile at each end free. One, two or four wall tiles for the three, four and six wide ones. A link now counts from those tiles, so a radiator beside a cooler can be one tile further off than before.
- **Nothing can be fitted over a radiator's fins any more**, or fins over something already there, whichever comes first. The stock cooler lets a CIWS, a thruster cluster, an air pump, a vent or a sensor stand on its fins. Lights, conduits and struts can still go there. What already overlaps a radiator on your ship stays and works.
- **New pictures for the three wall coolers**, to match the stock cooler's cabinet.
- **Halberd Full-crew Refit:** its large cooler has moved from the stern corner, where there is no room for it on the floor, to the wall just to port. Its radiator has moved from the stern to the port side, nearer the cooler.

## 0.10.2

Test build. Not released.

- **Wall coolers, hull radiators, their pump, the ammonia evaporator and cooling sleeves can be made at all.** Since 0.7.0 the game failed each time it tried to make one. Stock coolers were left unswapped, a trader due to stock one could end up with nothing to sell, and the three refits that carry them could not load properly. Stock coolers are now swapped the next time each ship is loaded.

## 0.10.1

Test build. Not released.

- **For other mods: the torch lever can be set from outside** (`TorchLever`), which Flight Plan uses for its torch burns. Nothing changes without a mod that uses it.

## 0.10.0

Test build. Not released.

- **Tandem Nav Console.** A nav console for two, side by side at one desk. Its menu has "Use Right Seat" and "Use Left Seat". A pilot and a gunner can use it at the same time, and both their skills count. Someone using it can move to the other seat.
- **Works with a watch.** Crew stand watch in the left seat, and you can take the controls from the right without moving them. If you are using the left seat when the watchkeeper arrives, you move over to the right and carry on. With both seats taken, nobody is given the watch there.
- **One person to a seat.** A seat someone is in says "(Seat Taken)", and the other can still be used. If two people are sent to one seat, the first there sits.
- **Four panels**, changed with the left and right arrows and named like the two-panel console's. The rack holds 64 modules. It comes without any.
- **Sold by San Diego's Polaris trader**, for a base price of 72,000. It weighs 1,150 kg and stands on 5x3 tiles, with the power coming in behind the middle. To stop it being sold, turn off `TandemConsole` in the settings.
- **It draws 4 kW**, twice what a stock console does.
- Stock consoles and the two-panel console work as they did.

## 0.9.0

Test build. Not released.

- **Two-Panel Nav Console.** One station with two full panels, so you can lay one out for torch burns and the other for docking. The screen's left and right arrows, the ones that lead to Comms, change panel. You start on panel 1: left goes to panel 2, right to Comms. Only the view changes: a burn, a plotted course or station-keeping carries on.
- **Modules on the other panel still work.** Thrust by hand or move the torch lever and a plotted course ends, whichever panel Course Plot is on. Thrust while moored and the moorings let go. Weapons keep aiming, firing on automatic and answering their keys.
- **Name your panels.** A plate at the top left shows which panel you are on. While the edit tray is open, click it and type a name. The arrows show the names too.
- **A module is in one place.** It is on panel 1, on panel 2, or loose in the rack. To have the map on both panels you need two map modules. The rack holds 32.
- **It comes without modules.** New ones wait in the edit tray until you mount them on a panel.
- **Sold by San Diego's Polaris trader**, for a base price of 38,000. It weighs 650 kg and stands on the same 3x3 tiles as a stock console, with one seat under two display frames. To stop it being sold, turn off `TwoPanelConsole` in the settings.
- **It draws 2.5 kW**, a quarter more than a stock console.
- Stock consoles work as they did.

## 0.8.0

Test build. Not released.

- **Coolers can share a radiator.** When no free radiator is in reach, a wall cooler shares the nearest one instead of standing idle. A shared radiator runs hotter, and each cooler on it draws more power. At its limit every cooler gets the same share of what it wants. A cooler that is off, broken, idle or without power puts nothing on it.
- **Pick the radiator yourself.** A wall cooler's menu lists every radiator in reach, by where it stands from the cooler, its size and whether it is used. Point at one and it lights up on the ship. Coolers you leave alone stay on automatic: they keep the radiator they have, or take the nearest free one. "Radiator: Automatic" goes back to that. If a radiator you picked goes out of reach, the cooler is on automatic until it is back, and its info panel says so.
- **See which radiator is whose.** Select a wall cooler and its radiator lights up. The cooler's info panel says where the radiator stands, whether you picked it, and how many others share it. The radiator's says how many coolers run on it and the heat they put into it.
- **A wall cooler and a radiator fit back to back.** They can stand in the same wall tiles, the cooler on the room's side and the radiator behind it, fitted in either order.
- **Stock coolers are replaced, on every ship.** Each stock wall cooler becomes a Standard Wall Cooler with a five-wide 450 K hull radiator behind it, exactly where it stood. The pair weighs, costs, cools and draws what the old one did, and keeps its settings, wiring, wear and name. It happens to your ships and everyone else's, stations and wrecks too, each time one is loaded: when you load a save, start a game, or a ship arrives or is bought. Broken coolers, and ones with a job waiting, stay as they are until the next time. The crew log tells you how many were replaced on your own ships. **This cannot be undone, so keep a copy of your save.** In a save where you turned Torchship off, nothing is replaced.
- Needs Ad Aspera Per Ostra 0.14.0 or later.

## 0.7.0

Test build. Not released.

- **Wall coolers.** Three coolers that sit flush in a wall and cool the room on their south side as first placed: small (1x1, 1 kW), standard (2x1, 3 kW) and large (3x1, 6 kW). They have the stock cooler's panel and work with a thermostat.
- **Hull radiators.** A wall cooler has no radiator of its own. Fit one on the hull: 3, 5 or 7 triangles wide, running at up to 450 K or 550 K. The hotter ones shed more from the same width and cost the cooler more power. They need no power themselves, and damage costs them area.
- **The coolant runs through the walls by itself.** A cooler finds the nearest free radiator within eight wall tiles. Doors break the run. One radiator serves one cooler, and the pair stays together until one of them goes. With no radiator, the cooler stops and says so.
- **Radiator pump.** One of these in a wall on the way, with power, takes the reach to 16 tiles.
- **Ammonia evaporator.** Goes through the hull and boils ammonia from a canister beside it, for when a radiator is not enough or there is none. OFF, AUTO (only what the radiator cannot shed) or DUMP (everything, at twice the cooler's rate). Canisters full of ammonia are sold for it.
- **Ammonia at the refuel kiosk.** Every station's kiosk has a row for it. It fills the canister an evaporator feeds from, even one run dry, and any other fitted gas canister that already holds ammonia. The price depends on the region, like oxygen's and nitrogen's.
- **Three more refitted ships**, sold, flown and found as wrecks like the others.
  - **LB-77a Foreman Refit**: a wall cooler for the bridge, which had none.
  - **Myna Sunward Refit**: a wall cooler and a 550 K radiator in place of the stock cooler, to keep the cabin cool as close in as Mercury.
  - **Halberd Full-crew Refit**: the large wall cooler and a seven-wide radiator for the aft engine room, which had none.
- **The info panel** shows a cooler's radiator and link, and a radiator's size, temperature, link and view.
- **Cooling Sleeve** for the stock gas canisters, ammonia included. It goes over a canister where it stands and chills it to 230 K, 180 K or 130 K, so it holds more. It does not fit larger tanks. The heat goes into the room. A canister whose sleeve is running leaves the refuel kiosk cold and full, at the sleeve's setting; you pay for the gas, not for the cold. Fit a pressure valve too: one filled cold is far over its rating once warm.
- **A pressure valve can be fitted to a vent-to-space target** to relieve the room.
- The L-pump and pumps with a regulator no longer overshoot their ceiling.
- All of these are sold at the supply kiosks and K-Leg's prospector; damaged ones at K-Leg's Scrap Kiosk.
- Needs Ad Aspera Per Ostra 0.13.0 or later.

## 0.6.0

Test build. Not released.

- **The refitted ships, laid out again.** Six of the eight have changed. The LB-77a Prospector Refit and the CR-53b Long-haul Refit are fitted as before.
  - **The L-pump now takes the place of the stock airlock pump** on every refit that has one, and the canister that pump filled is gone. The lock's air goes straight back into the ship. It no longer stands on the door's frame, where it was in the way and, on three of the four ships, had no power.
  - **LB-77a Shift Refit**: the oxygen canister and its suit-bottle refiller stand against the bridge wall by the transponder, no longer loose in the deck.
  - **Myna Long-haul Refit**: the airlock pump and its canister are taken out. The ship goes from dock to dock and can spare the air.
  - **Myna Salvage Refit**: the cabin's oxygen pump and canister move to the right of the lock, and the refiller sits on that canister. The storage bin under the floor there makes way for them.
  - **Halberd Long-haul Refit**: the second canister on each side is set into the corner of the hull, out of the way.
  - **Halberd Salvage Refit**: a second bulkhead and door make a vestibule behind the airlock. The L-pump empties the lock, the old airlock pump empties the vestibule. Two of the smart crates now stand in the main hallway. It no longer has a refiller.
  - **CR-53b Salvage Refit**: the refiller sits on a small oxygen canister where the airlock pump's canister was.
- The L-pumps on these ships start switched off. Switch one on at its panel to empty the lock.
- **Tank weights and prices, in two families.** The 1x2 and 1x3 are scaled from the stock gas canister, the 2x2 and 3x5 from the stock tanks built into the deck. Weights are set beside Ad Aspera's: 511 kg (1x2), 731 kg (1x3), 647 kg (2x2) and 2,056 kg (3x5) empty, where they were 256, 365, 570 and 1,812 kg. The 3x5 costs $3,618, not $6,460. The 2x2 and 3x5 take longer to fit and stand more damage.
- **The new tanks count as canisters for rooms.** A room with one fitted is named and priced as it would be with a stock canister, so an engine room stays an engine room when its canister is swapped for a bigger tank, and a cabin with a tank in it is no longer quarters.
- **Torchship now needs Ad Aspera Per Ostra**, and does not load without it. A refitted ship's mass counts the gas canisters taken out at Ad Aspera's 230 kg each.

## 0.5.0

Test build. Not released.

- **Hoses.** A bottle can now stand away from what it feeds, in the same room. Three lengths, short (1 to 5 tiles), medium (3 to 8) and long (6 to 11), each sold coiled in six colours where the fittings are sold.
  - Laid in build mode by clicking the first end, each corner and the last end, then the last end again to finish. The crew fit it like any part.
  - It runs over open floor in one room, never through walls, doors or docking clamps. Hoses cross, the newer on top. Crew walk over them; nothing else can be fitted on a hose's tiles except a bottle under an end.
  - A bottle under one end is offered on the other end's tile, to air pumps, RCS intakes and station fill. Between two bottles a hose evens out and mixes their gas.
  - Handled only at its ends: uninstalling takes up the whole hose. Saved with its path.
- A fitting does not reach through a hose yet, and the floor under a hose can still be taken up.

## 0.4.0

Test build. Not released.

- **Refitted ships.** Eight refits of four stock ships, each as one kind of operator runs it, fitted with the new tanks and fittings: the LB-77a labour barge as a shift crew's and a prospector's, the Myna courier as a long-haul and a salvage ship, the Halberd as a long-haul and a salvage ship, and the CR-53b freighter as a long-haul and a salvage ship. Each keeps the stock hull and drive and has its own name and description. They are sold at the ship brokers, flown by scavenger or civilian pilots, and found as wrecks at K-Leg, Luna, Panmen or Phobos, each taking a small share of its stock ship's place, so nothing else turns up less often.
- Each refit is built when the game loads from the stock ship in your own game. If that ship is missing or has changed, the refit is left out and the log says why.
- **K-Leg's Scrap Kiosk** also stocks the new tanks, fittings, pressure valves and L-pumps, mostly damaged.
- Saves from before this version load as before: none of the new ships is in them.

## 0.3.0

Test build. Not released.

- **Gas fittings** to join several bottles to one thing that uses them, with no piping: each fitting joins only the bottles on its own neighbouring tiles, and fittings never join to each other.
  - **Cross coupler and straight coupler**: up to three bottles on one intake, each with its own tap. Bottles on open taps share their gas, evening out and mixing. On a pump's delivery they fill the open bottles instead. Taps start shut, and taking a bottle off shuts its tap.
  - **Priority coupler**, cross and straight: three bottles that never mix, used one after another until each is empty.
  - **Switching connector**: two bottles and a handle, A, SHUT or B. Only the bottle on the live side is used.
  - **Splitter**: a head under one bottle that offers it on two neighbouring tiles, each with a tap, so two things can draw from it.
  - **Vent-to-space target**: against the hull, it sends a pump's delivery overboard.
  - **Suit-bottle refiller**: a head on an oxygen canister that tops up the bottle in the suit you wear. It refuses anything that is not oxygen.
- **Pressure valve**: a small valve with set stops from 50 kPa to 41.4 MPa, and RATING. Fitted to a canister or tank it lets out gas above its setting, into the room or overboard from a vent target. Fitted to an air pump it stops the pump delivering above its setting, or, on the intake, lets it draw only above the setting.
- **L-pump**: a big 2x3 pump set in a wall, in right and left hands, moving four times a turbo pump's flow through two intakes. It stops at 300 kPa, so it cannot fill a canister.
- Station fill counts the bottles behind a fitting as attached to the ship.
- To keep a breathing bottle from being used up by the jets, put it last on a priority coupler or on the other side of a switching connector. A mixing coupler with the bottle's tap open shares it with everything else.
- All of these are fitted, removed, broken and mended like the stock parts, and sold where the stock canisters are sold (the L-pump where air pumps are). Their masses, prices and power use are placeholders for tuning.
- The tanks now always show their own pictures; the stand-ins made from the stock canister are gone.

## 0.2.0

Test build. Not released.

- **New gas tanks in four sizes**, each designated for O2, N2, CO2 or any gas: a 1x2 canister (1.75 m3), a 2x2 standing tank (3.9 m3), a 1x3 long tank (2.5 m3) and a 3x5 broad tank (12.4 m3), all at 41.4 MPa. They are fitted, removed, broken and mended like the stock canister, and never merge. Traders sell them empty where they sell the stock canisters and the big N2 tank. Each has its own pictures, fitted, loose and damaged.
- **Change a canister's or tank's designation** from its menu, between O2, N2, CO2 and any gas. The gas inside stays as it was. With Tinker & Tailor installed this needs a T-Inker surface printer in hand.
- **Mark for Station Fill.** The refuel kiosk's O2, N2 and RCS rows now fill by designation: the tanks attached to the ship first, sharing what you buy in proportion to their room, then tanks you have marked, once the attached ones are full. CO2 tanks are never filled.
- **Regional prices at the refuel kiosk.** Gas and fuel cost more at some stations than others, up to four times by default. The factors are placeholders for tuning.
- All of it is simply part of the mod, in every save; there is no setting to turn it off. The price factors are in the new RegionalPrices settings. On game version 1.1.0.4 the tanks are left out and the station fill is the game's own.

## 0.1.12

Test build. Not released.

- **Fixed entry point diamonds stuck on the nav map.** Closing the nav console left the diamonds behind on the map's screen, which the game keeps between consoles, so the next time the console opened they sat where they had last been drawn and stayed there whatever you zoomed or panned to, one more set each time. They are now cleared when the console closes, and a diamond that cannot be drawn in a frame is hidden rather than left in place.
- **Fixed a pilot's course killing the crew in Venus's air.** A course to an entry point came down to it along the planet's limb, through the top of the air at 8 to 9 km/s, and the drag (felt by the crew, not slowing the ship) went past 15 g. A course may now come down to an entry point, or climb from a point below the keep-out, only from more or less overhead (within 60 degrees of it); everywhere else the full keep-out applies, and near the point it keeps out of the air: no lower than halfway between the top of the air and the point.
- Every torch course plotted with a pilot at the console, including the plot made when you press Engage and the replots made while flying, is now checked as the game will fly it: its own waypoints, straight from one to the next, with every planet, moon and the Sun where it will be at each moment. Inside any air the drag the game will put on the crew is worked out with the game's own drag law and added to the thrust; it must stay within the torch safety's 2 g (with safeties off, the course limiter's setting). A course that fails, or that cannot be checked, is not plotted: you get the game's usual no-plot warning. Plot to the entry point and drop in under gravity.

- **Works with game version 1.1.0.7.** The new Short D2O tank counts as fuel for the drive, the plot and the fuel buy-back. Thrust on a plotted course is right when you are docked to or towing another ship.
- Plotting a course on a torch ship no longer flashes the game's "FLAME-OUT LIKELY" warning. It was worked out from the game's own limiter slider and FLOW setting, which the drive does not use, so it meant nothing. The cryo warning still shows, and ships not on the new drive still get the game's warning.
- A qualified pilot at the nav console now earns their place. On a torch ship, with someone with Spaceship Operations at the console:
  - Every station inside a planet's air (the Venus aerostats, the Mars ground stations) has an entry point on the nav map: a small diamond straight above it, 50 km over the top of the planet's air, turning with the planet. It is named after the station, such as VNCA ENTRY. A course plotted to it ends there, at rest above the station, to drop in from under gravity. Where that is inside a station's no-wake zone, as on Mars, the course ends just above the zone.
  - A torch course that would pass too close to a planet, moon or the Sun is plotted round it in one continuous course, never stopping on the way: clear of the body's solid radius or the top of its air, whichever is higher, by 10%, and 0.2 AU from the Sun. Starting or ending closer than that is allowed, coming down to (or climbing from) the point from more or less overhead. The bend is flown with real burns within the course limit, and the fuel, time and peak acceleration shown are those of the longer course. If there is no way round, no course is plotted.
  - Without a pilot, nothing changes. Settings: Pilot section (EntryPoints, EntryHeightKm, AvoidBodies, KeepOutMargin, SunKeepOutAU).

## 0.1.7

Test build. Not released.

- The nav console's course limiter is now a lever with a scale engraved in g: marks at 1, 1.5, 2, 3, 4, 5, 6 and 8, evenly spaced. It moves smoothly and stays wherever it is put; between two marks the limit runs straight from one to the next, so halfway between 6 and 8 is 7 g. A course is plotted to stay within the limit the lever stands at, and the plot's acceleration figure reads the most it will ask, never more than that. The torch safety still holds every plot to 2 g, whatever the lever says. A console starts at 3 g; one set with the old slider keeps its setting. With the reactor not running (an RCS course) the game's own slider is shown instead, and works as before. The marks can be changed in the settings (LimiterPositions, which replaces ThrottleTopG on this drive). By hand with the safety off the plant now steps down at the top of the scale, 8 g, where it used to at 6 g.

## 0.1.5

Test build. Not released.

- Fixed the course plot's acceleration figure reading what the drive gives at the ship's mass when the course is plotted. A torch course flown at a fixed rate pulls harder as the tanks empty, so the figure now reads the most the course will ask: at the end of its burns, when the ship is lightest. On a course already under way it reads the most still to come. Courses plotted before this version, and reloaded, keep the old figure until they are plotted again.

## 0.1.4

Test build. Not released.

- Fixed the labels on the row of keys under the reactor engineering screen's tube running past the keys' faces: each now reads Chinese over English, as the lamps above do, and fits inside its key.
