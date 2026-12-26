# The oxygen extractor and the gas extractor

Working notes for Torchship 0.20.0. Two machines that take a gas mixture apart. How the fittings, hoses, vent target and pressure valve they work with behave is in [STAGE-A.md](STAGE-A.md).

Marks: **[code]** read in the game's code (decompiled 1.1.0.13), or Ad Aspera's where it says so. **[data]** read in the game's data. **[tested]** tested outside the game. **[untested]** needs a running game.

Test build. Not installed, untested in play. The author has yet to check the names, figures and shops.

## 1. Who decided what

**The author:** "Stop when full require a regulator. No tank means vent to room. Intake can be room or bottle. If you make a mistake and are running room air through yourself in a loop, you made a choice." Of the gas extractor: "do pure extraction", so nothing is lost and the products are pure. Of the oxygen extractor, on seeing the first pictures: a tile longer, because it looked like a toy beside the stock machines, and 1,000 W where the brief had 400.

**The brief's proposals, for the author to check:** the names, rates, power, weights and prices in section 2, less that 1,000 W. The oxygen extractor's 45 kg goes with its longer body; it was 28.

**Ours:** the figures listed under the table, and everything marked as ours below.

## 2. The table

In `Torch/ExtractorModel.cs`, at the top. Shop lines are in `Torch/AvailabilityModel.cs`.

| | Oxygen extractor | Gas extractor |
|---|---|---|
| Called | Kang Oxygen Extractor | Gas Extractor |
| Key | `Oxygen` | `Extractor` |
| Tiles, in its picture | 1x4 | 3x6 |
| Solid | 2, the middle ones | 8, two wide and four long |
| Packed | 1x3 | 2x4 |
| Takes | oxygen alone: 1 g/s with oxygen at 21 kPa, in proportion to its pressure, 4 g/s at most | 8 mol/s of whatever is there |
| Power | 1,000 W | 4,500 W |
| Weight | 45 kg | 320 kg |
| Price | $5,200 ($947 damaged) | $65,000 ($11,834 damaged) |
| Work to fit, to mend; toughness | 450, 1,000; 5 | 2,400, 1,500; 10 |

```
Oxygen extractor    Gas extractor
 o  nozzle           o..  inlet
 #  case             ##.
 #  case, socket     ##o  product A
 o  ring             ##o  product B
                     ##.  socket under the left tile
                     o..  waste
```

`#` is solid, `o` is a tile left open for a bottle or fitting, `.` is not the machine's own.

**Figures we chose** because the brief has none:

- *Work and toughness.* The oxygen extractor has the stock contaminant scrubber's, unchanged since it grew to two solid tiles; the scrubber has one. The gas extractor's work to fit is the stock CO2 scrubber's, by the solid tiles of each; its work to mend and its toughness are the atmosphere scoop's.
- *Damaged prices* follow the rule every part of ours has.
- *Packed sizes* are those of the packed pictures.
- *Too little to count:* a stream or a vessel of a millionth of a mole; oxygen under 0.1 kPa at the oxygen extractor's intake.
- *The amber lamp* shows when the valve lets through less than 2% of a step.
- *The menu's order:* nitrogen, oxygen, carbon dioxide, methane, ammonia, off, and round again.

## 3. What they do

- **Where gas goes.** Each outlet delivers into whatever a stock pump would fill on that tile, by the same lookup: a bottle or tank, the vessel behind a coupler, splitter or hose, or overboard by a vent target. With nothing there it goes into the room [bottles, room, coupler and vent target tested; the hose and splitter use the same lookup].
- **An outlet that leads nowhere** (a vent target with no outside behind it) stops the machine and says so. No gas is destroyed [tested].
- **They do not know when a vessel is full.** They press on past its rating, and the vessel bursts by the game's and Ad Aspera's rules [pressing on tested; the burst itself untested].
- **A pressure valve** is fitted from the menu, as to a stock pump. It stops the machine at its setting. A step that would pass the setting is cut to what just reaches it. On an outlet with no vessel it guards the room. RATING does nothing for a room, as on a pump [tested].
- **On the gas extractor one valve guards all three outlets.** When one is at the setting everything stops, and the tooltip says which [tested]. An outlet with no gas to give does not count.
- **Every mole taken comes out** [tested: 20,000 random sums, and 400 random set-ups in the game's own gas code].
- **Delivered gas has its source's temperature,** as from a stock pump, because it is moved by the same code. Ad Aspera then warms a vessel as it is pressed full, as it does for any.
- **Heat.** What they draw warms their room, by Ad Aspera's rule for equipment. With nothing moving, or stopped by the valve, they idle at about 10 W by its rule for pumps [code].
- **Oxygen extractor's intake.** The vessel on its nozzle tile, else the room, as a stock scrubber chooses. In a closed room or bottle it slows as the oxygen thins.
- **Gas extractor's intake.** A vessel, coupler or hose only, never the room.
- **Two products.** The same gas on both goes to A. Off sends that gas to waste with the rest. The choice is a mark on the part that the game carries through saves, damage and uninstalling [tested by copying what the game copies; the game's own save untested].
- **The knob and the sensor.** Both have the stock scrubber's panel: off, auto, on, and a sensor input. In auto with a sensor picked they run while the sensor calls. In auto with none picked they run. A stock scrubber stands still then; ours must not, or a new one would do nothing until its panel was opened [tested].
- **Lamp.** Green while gas moves, amber while the valve has it stopped, dark otherwise [which picture is asked for tested; how it looks untested].

## 4. Time

They act on the clock of the game's own pump: once a second of game time, or once a frame when time runs faster, with the time gone by. Nothing is added to any frame.

- **Fast time** gives the same totals as normal time, and never more than the source holds [tested, up to an hour a step].
- **A time skip moves nothing,** as with a stock pump or scrubber: the game sets their clocks on without running them (`GasPump.CatchUp`) [code; tested]. The atmosphere scoop catches up at most a minute.

## 5. How they are made

Both are copied from the stock contaminant scrubber (`ItmAtmoScrubber02`), five forms each, in one batch with the tanks and fittings. If any of it cannot be made, none of it is added and the log says why.

- They keep its wiring, jobs, damage, sound and panel. They drop its rule for warming a room like a hot plate.
- The parts are made in `Torch/Game/ExtractorParts.cs`, run in `Torch/Game/Extractors.cs`, and the sums are in `Torch/ExtractorModel.cs`.
- One hook: `GasPump.Respire2`, for our two machines only. It comes after Signals' own, so a Signals input works on them [code; untested].
- The panel's two gauges show the inlet and product A only [code].
- Keys and marks (`TsOxygen`, `TsExtractor`, `IsTsExtract...`) are in saves once a part is, and must not change.

## 6. Shops

On the scale in [AVAILABILITY.md](AVAILABILITY.md). They go into the 18 lists that name a stock scrubber; 11 of those are at shops a player reaches [data; tested].

| | Where | Restocks | How many |
|---|---|---|---|
| Oxygen extractor | the 8 furnishings kiosks, the supply kiosk at Cloudbreak, the Aerostat scrap kiosk (Cloudbreak, Porto do Encantado), Kang's trader at the San Diego Mall | 27% | one or two, each as often |
| Gas extractor | the same, but not Kang's trader | 12% | one |
| Damaged oxygen extractor | K-Leg's Scrap Kiosk | 15% | one |
| Damaged gas extractor | K-Leg's Scrap Kiosk | 3% | one |

Kang's trader sells Kang's things. The oxygen extractor is a Kang; the gas extractor has no maker.

## 7. Play test

Use a copy of your save.

1. Buy or spawn both (`ItmTsOxygenOffLoose`, `ItmTsExtractorOffLoose`) and fit them. The oxygen extractor goes in with a bottle already standing on either end tile; the gas extractor with bottles on any of its four.
2. Turn each before fitting. The bottle tiles turn with it, and the case is the only part you cannot walk over.
3. Power the oxygen extractor with an empty O2 canister on its ring. The lamp goes green, the tooltip says about 1.00 g/s, and the room's oxygen slowly falls.
4. Take the canister away. It goes on, and the room's oxygen stays put.
5. Stand a mixed bottle on the nozzle. It draws from that, faster, and only the oxygen goes down.
6. Fit a pressure valve at 1 MPa. It stops there, amber. Take gas out and it goes on.
7. Without a valve, leave it on a small canister with a full one at the nozzle. The canister bursts.
8. Open the panel. Try off, auto and on, then pick an O2 alarm: it runs only while the alarm calls.
9. Gas extractor: stand a mixed bottle on the inlet and bottles on the three outlets. Oxygen goes to the upper right, nitrogen to the lower right, the rest to the bottom.
10. Change each product from the menu, all the way round. The item names the gas now and the next one, and the tooltip follows.
11. Take it out, sell nothing, save, load, and fit it again. The products and the valve are as you left them.
12. Put a coupler or a hose end on the inlet, and a vent target on the waste. Waste goes overboard.
13. Fit a valve and let one outlet fill. All three stop, and the tooltip names the one.
14. Run it for ten minutes at the highest speed, then skip time. Fast time moves gas; the skip does not.
15. Break one and mend it. It drops a few parts, as a scrubber does.
16. Listen: the sound is the stock scrubber's.
