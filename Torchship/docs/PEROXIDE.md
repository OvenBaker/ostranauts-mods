# The peroxide generator, its tank, its recovery condenser, and the peroxide intake for jets

Working notes for Torchship 0.13.0. The intake for jets is section 13. Since 0.15.0 the peroxide jet is the HTP Thruster, one of the jets for hot gas, in [ELECTROJET.md](ELECTROJET.md). They carry on from [STAGE-A.md](STAGE-A.md) (how our parts are made at load, how jobs find a part) and [STAGE-B.md](STAGE-B.md) (radiators and the coolant link). The spec is the vault's power page ("Take 1") and its equipment pages for power, tanks and heat; where they differ from this, this is what was built.

Each statement is marked:

- **[code]**: read in the game's code (decompiled 1.1.0.13), or in Ad Aspera's where it says so.
- **[data]**: read in the game's data (1.1.0.13).
- **[tested]**: what our code does, tested outside the game.
- **[untested]**: what our code should do; needs a running game.

Installed 23 Dec 2026, untested in play: nothing here has been seen in a running game yet.

## 1. Who decided what

**The author:**

- 3.6 kW from 0.01 kg/s (360 kJ/kg). A hand start with no electricity. A tank of 787 L and 1,094 kg, 30 hours, right against the generator: a liquid never goes through a hose or coupler. $2.40 a kilogram before the region's factor. **Since 0.15.0 a trial price of $5** (24 Dec), one figure, `PeroxideModel.Price`.
- Two floor tiles wide plus the tank: "Generator should probably be bigger than this. It replaces a battery, so 2 tiles for the generator and a tile for the tank is still good."
- The condenser never gets back more than 20% of a generator's flow, with one condenser to a generator. No switch that turns the equipment off; prices are settings.
- The condenser's water goes into the Ship's Water mod's tanks if that mod is there, and overboard if not: "Yes, degrades without ships water and dumps".
- The condenser has to look joined on: "The condensor doesn't 'connect' to the generator in any way." So it stands only at the pump end, with one steam pipe drawn across the two pictures.

**Ours, not the author's:**

- The exact tiles, the working point, and which tile the power comes out of.
- The condenser takes what its radiator can cool by itself, with no lever. Its radiator runs at 330 K.
- The oxygen receiver takes gas if it is empty or at least 95% oxygen.
- With nothing to take the power it burns the same and the rest is lost.
- Coolers choose radiators before condensers. A condenser never shares one, and cannot be given one by hand.
- Every figure in section 8.

## 2. The parts

Made in `Torch/Game/PeroxideParts.cs`, 19 forms with the intake of section 13, in one batch with the tanks and fittings: if any of it cannot be made, none of it is added and the log says why [tested]. The sums and figures are in `Torch/PeroxideModel.cs`, the running in `Torch/Game/Peroxide.cs`.

| Part | Copied from | Tiles |
|---|---|---|
| Generator | stock cooler `ItmCooler01` | 2 wide, 3 deep |
| Tank | stock N2 canister `ItmRTAN2`, gas taken out | 1x1 |
| Condenser | stock cooler | 1 wide, 2 deep |

Left and right are as seen with the outside at the top. They turn with the part.

- **Generator, outside row:** a capped vent with side slots over the left tile, as the ammonia evaporator's. The right tile is blank: it claims, asks and forbids nothing.
- **Generator, wall row:** both tiles must be wall. Only the left is claimed; the right is left for the conduit.
- **Generator, room row:** both tiles are its own.
- **In from the left room tile** stands the tank (point `TsFeed`). **In from the right one** is where it is worked, kept clear of walls and fixtures.
- **Condenser:** where a small wall cooler goes, but it asks nothing of the tile in front, because its oxygen vessel may stand there already.
- **The power leaves at the right wall tile**, behind the cable box in the picture (`PowerOutput`, the game's own point for it). That tile is not claimed, so an ordinary conduit lies in it; a conduit in the left tile alone gets nothing [tested at all four turns with the game's own search along the conduits]. The stopped form has the point too, as a stock reactor's has [data], so the game marks the tile while the generator is being placed [code, untested].
- Tiles, points and rules are tested at all four turns [tested].
- Neither of the two has the stock cooler's panel, wiring, heat pump or ticker. Their lights lists are empty, not null: the game cannot make a part whose list is null [code, tested].

**What is in the tank** is a condition on it, `StatTsPeroxide`, in kg, made from the game's own for heavy water (`StatLiqD2O`). The tank has no volume or gas conditions, so gas mixing, breathing, room air, the jets and Ad Aspera's vessel sums never see it [data, tested]. The game saves conditions with the item [code]. The intake for jets draws on the same one.

## 3. Power

How the game does it [code, data]:

- A thing with a power entry is run by `Powered.Update` once at least a second has passed, for the whole time since it last ran.
- A producer is one with `IsPowerGen`. It holds `StatPower` (kWh). `Powered.Recharge` shares that among the batteries on its conduit. Consumers draw from producers first (`Powered.GatherPower`), then from batteries, fullest first. So a flat battery changes nothing.
- The stock producers are the reactors, the MHD unit (its power is put in by the reactor's code) and the RTG (15 kW, refilled by a ticker). There is no solar panel in the data.
- Ad Aspera corrects what consumers draw. It does not touch producers [Ad Aspera's code].

What we do [tested with the game's own `Powered` code and our patches, in `Tests/PeroxideRun.cs`]:

- With no conduit at the outlet it runs and burns all the same, everything it makes is lost, and its Conduit row says "no conduit behind the cable box".
- The running form is a producer copied from the RTG's entry. Just before the game runs it, we burn the peroxide for the time gone by and put exactly that power in.
- If a consumer draws first after a gap, the generator is brought up to date first.
- Two seconds of output may wait in it. Anything more that nothing took is lost.
- **Two of the game's habits in long steps.** Over half an hour, it adds a producer's rated output free, so our entry is rated at next to nothing (1e-12). Up to half an hour, it lets a battery take only one second's worth however long the step was, so what we made in a step of 1 to 30 minutes stays on offer for as many seconds again.
- 150 random mixtures of generators, batteries and loads never gained energy.

## 4. Long steps, ships off screen, loading

- **Any step length** goes through one sum (`PeroxideModel.Step`). If the tank runs dry partway, everything stops in proportion. If the receiver fills partway, the rest goes overboard. Mass and energy balance [tested].
- **Time skips.** Ad Aspera works a skip through a minute at a time, and our generators run with it, so heat, oxygen and radiators go with everything else's. The power is put in once the clock has moved. A skip it does not work through (docked ships, stations) comes out as one long step [Ad Aspera's code; tested].
- **Room heat** is given for steps up to a minute. A longer single step gives none: Ad Aspera takes the ship to have been steady through it.
- **A loaded ship that is not shown** stops running its powered parts; when it is shown again, the whole gap is made up at once [code]. Ours does the same.
- **A ship that is not loaded** does nothing, and the time away is not made up: on loading, `Powered.Start` sets the clock to now [code]. So a generator left running on a ship you leave burns nothing and makes nothing until you are back [tested].
- **Saving.** Running or stopped is which form the part is, the peroxide is a condition, and the condenser's radiator is remembered as a cooler's is. All three are the game's own kinds of saved data [code; the save itself untested]. A save with none of these parts is not touched.

## 5. The condenser

- **Joined** when its wall tile and its floor tile are the next ones to the left of the generator's, turned the same way. There is one such place at each generator, so no second condenser can raise the limit. The right side, a gap, and a different turn are refused at all four turns [tested]. One that stands elsewhere can be fitted, and its panel says it is not joined and where it has to stand.
- **How much.** Each 1% of the flow is 212 W to shed. What the radiator sheds at 330 K is Ad Aspera's own sum: area, damage, clearance, sunlight, the air outside, or the room it stands in. The page's figures come out: about 17% for a 6 m2 radiator in shade, about 9% facing the sun at 1 AU [tested].
- **Ad Aspera's sunlight, outside air and room heat are not public**, so they are looked up by name (`Peroxide.Sky`), all or nothing. The test run finds them all in the current build. If one is renamed, the condenser recovers nothing, the log says so, and the generator runs on without warming its room. A public method in Ad Aspera would be better. Ad Aspera was not changed.
- **Radiators.** Coolers are given theirs first by the rules they always had. Only a radiator that a condenser already had, and that no cooler remembers or was given by hand, is kept out of their way. With no condenser aboard the old sum runs on the old lists [tested].
- **Oxygen** (0.42 kg from each kg) goes to the vessel on the tile in front, or to one that a hose end or fitting there leads to, up to its rating [tested; the gas arriving in play untested].
- **Water** (0.58 kg from each kg, a litre to the kilogram) goes into the drinking water tanks of the Ship's Water mod (by someone else, on the Workshop; read at 0.16.13), if the player has it. Without it, or with no room in them, overboard.
  - *Why there:* stock has only quarter-litre ration items kept in sinks and flasks, at $150 each, and no way to refill a sink [data, code]. Ship's Water keeps litres in fitted tanks, and its plumbing draws from any tank on the ship [code], so the condenser needs no pipe and no place for one.
  - *Which tanks:* fitted, whole ones on the condenser's own ship, one after another as far as each has room. Broken and loose ones and waste water tanks get nothing. One with more in it than it holds, as after its size is turned down in that mod's settings, is left as it is. A long step fills them exactly and sends the rest overboard, and time skips do the same [tested].
  - *A loose link.* Torchship does not need that mod, and refers to none of its files. The first time a condenser runs, it is looked up by its plugin name, and its `TankCapacity` by name, since how much a tank holds is a setting of that mod's. So it does not matter which loads first. Without the mod nothing is said. If the routine is missing or fails, the log says so once. In every case the generator, its fuel, power, oxygen and heat are the same [tested with a stand-in; the name was found in the real 0.16.13, and answered].
  - *Mass.* Water in those tanks does not count in the ship's mass: the game's sum takes gas, heavy water and helium-3, and Ship's Water adds nothing to it [code]. We leave that so. Water that is kept leaves the ship's mass with the peroxide it came from, just as if it had gone overboard [tested].
- **Value.** At base prices, what is recovered from a kilogram of peroxide is worth at most $1.76 at the game's own price for water, and $2.08 at the $8.40 a kilogram that Ship's Water asks at a kiosk by its standard settings, against $5 [tested for any number of radiators and condensers]. A player who sets that mod's water dearer than about $33.50 gets back more than the peroxide costs.

## 6. Starting, stopping, faults

- Start and Stop are in its menu, done by a crew member as the evaporator's settings are. It is made stopped, and nothing makes a computer pilot use it [ours].
- It will not start, or stops by itself, with: no tank, a broken tank, an empty tank, or a blocked exhaust. Blocked means the vent's tile is in a sealed room, or has a wall, door or fixture on it, or cannot be passed. Only the left outside tile counts [tested].
- It stops one run after the last power was made, so that power is not lost.
- **Wrecks:** after the game's `Ship.BreakIn`, 95 to 100% of the peroxide is taken out [ours, untested in play].
- **Weight.** The game keeps a sum of what is stored aboard (`Ship.RebuildFluidMass`: gas, heavy water, helium-3). Peroxide is added to it, and taken off as it burns [code, tested]. As with those, the weight in a tank's own tooltip is the empty tank's.
- The game sells a tank at its empty price, whatever is in it. Stock does the same for all but heavy water and helium-3 [code].

## 7. The kiosk and the shops

- `AmmoniaRow` became `OurRow`, with two rows: ammonia, then peroxide under it. The rows are in a scrolling list [code], so three added ones (Waterboy's too) scroll and do not overflow; how it looks is untested.
- It fills every fitted, whole peroxide tank, those a generator or a jet intake feeds from first, each once [tested].
- Prices: `PricePeroxide` (5.00; a settings file written by an earlier version keeps its 2.40 until it is changed [code]) times `PricesPeroxide`: 1 at K-Leg, Luna and Mars, up to 4 at the Venus aerostats.
- Working parts are on the lists that sell the fittings, damaged ones at K-Leg's Scrap Kiosk [tested].

## 8. Placeholders for the author

One rule: each takes every figure of the nearest part. The intake's mass and price are the exception: ours, and as much placeholders as the rest.

| Part | Taken from | kg | $ | Damaged $ | Install | Repair | Toughness | Shop chance | Scrap Kiosk |
|---|---|---|---|---|---|---|---|---|---|
| Generator | stock cooler, whose wall and floor rows are the same 2x2 tiles | 130 | 7,360 | 1,340 | 700 | 2,100 | 3 | 0.15 | 0.06 |
| Tank, empty | stock gas canister of the same 787 L | 115 | 410 | 75 | 150 | 250 | 4 | 0.35 | 0.12 |
| Condenser | our small wall cooler | 30 | 1,900 | 346 | 180 | 540 | 3 | 0.15 | 0.06 |
| Intake | mass and price are our own guesses; the rest the stock Kang | 28 | 2,500 | 455 | 500 | 1,500 | 5 | 0.2 | 0.06 |

- **To compare** [data]: the 2x2 battery it stands in for is 45 kg, $2,623, install 1,000, toughness 10, and holds 80.96 kWh. The RTG is 45 kg, $112,430 and 15 kW.
- The canister's 115 kg is the game's weight for it. Ad Aspera makes it 230 kg, for the pressure; a liquid tank holds none.
- A full tank costs $5,470 at base price and makes 109 kWh. The generator burns $180 of peroxide an hour, $50 a kWh. At $2.40 it was $2,626, $86 and $24.
- Also placeholders: the region factors, and the refit's shares of its lists.

## 9. The refit

| Ship | Dry, kg | Wet, kg |
|---|---|---|
| Ryokka TU-76a, stock (`SalvagePodEndurance`) | 6,548 | 6,548 |
| TU-76a Breaker Refit | 6,736 | 7,830 |

Weights as in STAGE-B.md, with Ad Aspera's canisters; wet has the full peroxide tank.

- **Why this ship:** a small working hull with no reactor, built for longer salvage jobs, living on four batteries. A shipbreaker who camps on a wreck has nowhere to charge. The hulls already in the recipe have a reactor, except the LB-77a barge, whose job is ferrying workers to and from a site.
- **What changes:** the lower port battery (80.96 kWh) and its switch come out; the generator and a full tank go in. 202.4 kWh of batteries stay, on the conduit the generator feeds.
- **No condenser:** a thruster cluster stands on the tile left of the generator.
- **One refit, not two.** None of the other hulls in the recipe gave as good a reason.
- `tools/ship-variations.py check` asks of a generator: a vent into clear space, a peroxide tank with something in it on its feed tile, and its power on the conduit the batteries reach. It does not know the condenser yet; a refit with one needs `Coolant` in that tool to learn it first.

## 10. Left out

Freezing; bleeding oxygen when hot; spills and fire; a control panel for the generator; a triple intake; a refit with jets; a water tank of our own; picking a condenser's radiator by hand.

## 11. Checks

- `tools/torch-tests.sh`: the sums, long steps, balances, the page's figures, the limit, the value against the fuel's price, which condenser is joined, and radiators with and without condensers.
- `tools/torchship-tests.sh`: every form, tile, point, job, shop line and the kiosk's shares (`Tests/PeroxideTests.cs`, `Tests/ScanTests.cs`); the game's power code with our patches, and the link to Ship's Water (`Tests/PeroxideRun.cs`); the gas it gives the jets, in the game's own flying code (`Tests/PeroxideJetRun.cs`); the refit. With `SHIPSWATER_DLL` set to the path of the real `ShipsWater.dll` it also looks there for the names we go by; without, it skips that. Run it so when that mod is updated.
- Not checked: anything that needs the running game.

## 12. First play test

1. The log at load says the peroxide forms were made, and has no error that names Torchship.
2. Fit generator, tank and condenser. Do the pictures line up: vent outside, body against the wall, steam pipe across the join, tank against the generator, plug and arrow at the cable box? While placing it, does the game mark the wall tile behind the cable box as the power outlet?
3. At a refuel kiosk: is the peroxide row under ammonia, does the list scroll, does buying fill the tank and take the right money? Does the ship get heavier?
4. Start it with every battery flat. Does the crew member walk to the tile beside the tank, and does the ship wake?
5. Take the conduit from behind the cable box: the panel says so, and the battery stops filling. Put it back.
6. Watch a battery for an hour of game time: 3.6 kWh more, less what the ship used; 36 kg less in the tank.
7. Info panel: output, peroxide in kilograms and hours, share recovered and the reason. Put the radiator in the sun and in shade: about 9% and 17%.
8. Put an oxygen canister in front of the condenser: does it fill?
9. Take the condenser one tile away, then to the right side: does it say it is not joined?
10. Sleep eight hours with it running: fuel, battery and room temperature as expected?
11. Save and load while it runs: still running, same fuel, same radiator?
12. Let the tank run dry: it stops and says so.
13. Break, repair, uninstall and refit each part.
14. With Ship's Water and one of its drinking water tanks fitted: does the condenser's panel say "into the ship's tanks", and does the tank gain about 3.6 L an hour with a five-wide radiator in shade? Take the tank off, then fill it: does the panel give each reason?
15. Find a wrecked TU-76a Breaker Refit: its tank is nearly empty.

## 13. The intake for jets

**The author** (24 Dec): "HTP decomposes into hot gas. Perhaps we should just fold it into this as specific intake + heater combination. The gas is hot like any other." And: "our HTP thrusters can become an option in our hot gas line." So there is one system in place of two, and the peroxide jet is a jet for hot gas like the others. The intake is intake and catalyst in one, and its gas goes into the stream that every jet that takes hot gas burns from ([ELECTROJET.md](ELECTROJET.md) section 5). Factor 1.8 and 50 W are from the spec; that an intake has gas for strength 3.5, two HTP Thrusters, is a placeholder. The author accepted the 3x2 intake, catalyst in it and tank on its upper right tile (24 Dec: "Okay").

> **Balance concern, marked by the author ("Mark this as a balance concern on RCS pricing").** At $2.40 a kilogram peroxide cost $1.33 for the push that takes $4.10 of cold nitrogen, or $2.28 of nitrogen at the same heat. At the trial price of $5 it is $2.78: between the two. Nitrogen and peroxide are all a player can buy. The whole table is in ELECTROJET.md section 10, and so is what this does to a narrow jet on peroxide.
>
> Carbon dioxide is found or collected gas, not a price to compete with: it has one in the game's code, but no shop, kiosk row or market sells it [code, data].

- **The part**, `ItmTsPeroxideIntake`, is in `PeroxideParts.cs`, from the Kang `ItmRCSDistro02`, with its jobs and its switching by power [tested]. It stands on 3x2 tiles of floor and fills five of them; the upper right is asked nothing, and the tank goes there, before or after it. Power comes in at the lower right. Packed it is 2x1, as the Kang [tested with the game's own placing]. The tank's place is a point of our own name, `TsFeed`. The game looks for a jet's gas at every point with "GasInput" in its name [code], so ours is never looked at.
- **What it does** is in `Torch/Game/GasStream.cs`, the sums in `Torch/JetStream.cs`. It is rated for jets of strength 3.5, any aboard that take hot gas: 2.548 kg/s at full thrust on one axis, and in proportion on any other order, so that the mixture is always the same. Those jets burn it before any gas. Two intakes feed twice that; two on one tank feed twice that and count the tank once [tested].
- **On and off.** Jets for hot gas burn peroxide before ordinary gas, and the intake's panel says so. "Switch Off" on its menu makes them burn ordinary gas only; "Switch On" is there once it is off. It sets the game's own `IsOverrideOff`, on which the game shuts a part down within a second [code], and which is saved. The Kang has no such action, only a link for a wall switch, which works here too [tested up to the mark; the menu untested].
- **Power.** 50 W for each second in which it fed a burn, 0.1 W otherwise. It cannot be nothing: the game finds out whether a part has power by drawing some [code, tested].
- Wall, generator, tank, intake in a line, the intake turned as the generator is: they go in in any order and both draw on the one tank, at all four turns [tested].
- **Not with a condenser's oxygen vessel as well.** The intake's back row stands on the tile where that vessel goes, and where the condenser is worked from. The condenser still goes on the wall, but has nowhere to put its oxygen [that there is no room tested]. The 2x2 intake left that tile free. A ship that wants both needs a second tank for the intake.
- **An intake fitted in a save of 0.13.0 has to be taken out before updating.** A save keeps a part's middle, and that of a 3x2 part is half a tile off that of a 2x2 one, so it would stand between tiles with its tank beside its feed [code; untested]. A loose one is fine. Nothing moves it.

**With only stock jets aboard** nothing burns the peroxide. The console counts it neither as propellant nor in delta-v, though its mass is aboard, and the intake's panel says "nothing: no jet aboard takes hot gas" [tested]. The Chimera is a stock jet here too.

### What the console shows

| Number | With peroxide and a jet for hot gas aboard |
|---|---|
| Propellant left, and its maximum | kilograms of both, added |
| Delta-v | what the two give, burnt together and then the one that is left alone [tested]. **The figure to go by** before a long burn |
| Strength, acceleration | what can fire now: every jet while there is gas; on peroxide alone what the intakes can feed |
| A plotted course on RCS | kilograms of both as they burn. It ends with the game's alarm if the peroxide it counted on runs out |

- **Saves and ships held as a record:** the file has the kilograms of both and the jets cold, by the game's own sums. What a record used comes out of both when it is loaded [tested]. Refuelling a record fills only that number, not its tanks: the game's own habit [code].
- **One of the two running out while braking,** with the game's own routine for hand-flying at a point 20 km off, two S-Lifts and two HTP Thrusters, 7,830 to 60,000 kg: 3 to 13 m past the point [tested]. Without peroxide those jets go on cold.
- **A ship with no electrojet and no Chimera is not touched,** whatever intakes it has. 60 stock ships flown at random through 1,800 orders gave the same numbers to the last bit with our hooks and without [tested].
- **The kiosk's RCS row,** a computer pilot that takes fuel from a docked ship, and a pirate that steals it all see and take gas alone [tested]. Otherwise they would pay for, or make nitrogen out of, peroxide.

### A peroxide jet in a save of 0.13.0

- It becomes an **HTP Thruster**: the same part on the same tiles, its wear kept, and it needs no power. When it is read its strength is set to 1.75 and its price to $12,000 [the reading of a part tested; a real save untested]. On peroxide it gives 3.15 where it gave 1.8, for as much more peroxide.
- New to it: with no peroxide it burns ordinary gas at 1.0, and gas heaters heat it.
- That version wrote the 1.8 on the jet itself, where it now comes from the gas. It is set to 1.0 when the ship is read. That also marks such a save: the ship's figure for its propellant was no true kilograms then, so that once it is taken as full, and nothing goes out of the tanks for flying done as a record [tested].

### Play test

1. An intake with a tank in its open upper right corner: do the pictures line up, does the tank go in before and after the intake, and does the game mark the power inlet?
2. Put an intake on the generator's tank: does each work alone, and both together?
3. At a refuel kiosk with both kinds aboard: does the RCS row show only the gas, and the peroxide row each tank once?
4. Fly: does the peroxide tank go down first, and does the ship get lighter?
5. Nav console: kilograms are the sum. Choose "Switch Off" on the intake's menu: kilograms, jet gas and delta-v drop, its panel says "switched off", and the jets burn ordinary gas. Does "Switch On" bring it back, and is the setting still there after a save and load? Cut its power: "no power".
6. Note the delta-v, then run the peroxide dry by hand: does the ship fly on, cooler, and does the delta-v still agree with what it can do?
7. Save and load, then leave the ship and come back: same fuel in both.
8. Break, repair, uninstall and refit the intake.
