# The Air Data module, and the air it shares with the scoop

A nav console module that shows a ship's height, motion and outside air. It was made for Flight Plan (0.1.2, 27 Dec 2026) and moved here the same day in 0.23.0. The author: "Air data is part of Torchships, to accompany the scoop." What each window says is in the README. It has no setting (0.24.0 took it out). The author: "No need for settings switch to turn it off. If you opt in, you're in."

| File | What is in it |
|---|---|
| `Torch/Game/OutsideAir.cs` | The one reading of the air outside a ship: whose air it is, each gas's pressure, the temperature, and Ad Aspera's airspeed and ram temperature. The scoop (`Scoops.cs`) and the panel both use it |
| `Torch/AirDataModel.cs` | The panel's sums and where its windows go. No game code |
| `Torch/Game/AirDataChip.cs` | The module as a thing. Its shops are in `AvailabilityModel` ("airdata") |
| `Torch/Game/AirDataPanel.cs` | The panel, made from Flight Dynamics' own |
| `Tests/AirDataTests.cs` | Run by `tools/torchship-tests.sh` |

**The names must not change.** The item is `ItmNavModAirData` (damaged, `ItmNavModAirDataDmg`) and its panel `NavModAirData`, as Flight Plan 0.1.2 had them. A save holds the item's name, and a console's layout the panel's.

**The air is read through `BodyOrbit.GetAtmosphereAtDistance`,** never from the body's table. Ad Aspera changes what that routine answers (smooth air, or `RealHeights`), and a table read by hand misses it. Flight Plan 0.1.2 did, and at 261 km over Venus, where the ship is in 0.05 kPa, it showed 0.66. The edge is `BodyOrbit.RadiusAtmo`, which Ad Aspera puts at 0.05 kPa in its smooth air.

**Which body.** The game takes a ship's air from the nearest body by its centre (`OutsideAir.BodyFor`). The height and climb are from the one that pulls hardest, as Target Data has them. In any air they are the same body. They differ beside a small moon, and far out from everything.

## For a plan's lowest altitude and highest pressure

The author's idea for Flight Plan (27 Dec 2026), not built. Nothing here is open to other mods yet; Flight Plan needs Torchship, so a public way in, as `TorchLever` is, would do.

- `Track` (the path Flight Plan's map draws, in its `PlanModel.cs`) gives positions as the solar system has them, and `Track.At` one for any time. Subtract where the body will be *then*: move it with `BodyOrbit.UpdateTime(when)`, and put every body back to `StarSystem.fEpoch` when done, as `Skips` and `MapPath` do.
- The lowest altitude is seldom at one of the path's points. Where the climb rate (`AirDataModel.Climb`) goes from minus to plus between two of them, halve the time between them until it is near enough nought: that is the low point.
- The highest pressure is at the lowest altitude, since on every body in the game the pressure only falls with height. One search gives both.
