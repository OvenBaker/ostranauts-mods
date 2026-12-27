# The air sums, and how Flight Plan can use them

`AirModel` (`Torch/AirModel.cs`) works out the Air Data module's figures from plain numbers. It has no game code and no Unity in it, so it can be asked about any point of a path as well as about the ship now. Nothing in Flight Plan uses it for a plan yet; the author's idea is to show a plan's lowest altitude and highest pressure (27 Dec 2026).

**Asking it about one point**

```csharp
AirBody air = AirData.Of(body);         // from a BodyOrbit; made once for each body and kept
AirReading a = AirModel.Read(air, x, y, vx, vy, sizeKm, held);
```

- `x`, `y`: the point less the body's centre, in AU. `vx`, `vy`: the velocity less the body's, in AU a second. `sizeKm`: `ShipSitu.GetRadiusAU() * AirModel.KmPerAu`. `held`: false along a plan.
- Back come `AltitudeKm`, `Climb` and `Airspeed` (m/s), `Kpa`, `TempK`, `AboveAirKm` and `Mix` (the three largest gases with their shares, null outside the air). `AltitudeKm` is Target Data's RNG: the ship's size is taken off, and it stops at nought. The air is read at the point's distance plus the ship's size, as the game does. A figure with nothing true to say is NaN, so `Math.Max` and `Math.Min` need a check for that first.

**Asking it about a plan**

- `Track` (the path the map draws, in `Torch/PlanModel.cs`) gives positions as the solar system has them, and `Track.At` one for any time. Subtract where the body will be *then*: move it with `BodyOrbit.UpdateTime(when)`, and put every body back to `StarSystem.fEpoch` when done, as `Skips` and `MapPath` do.
- The lowest altitude is seldom at one of the path's points. Where `Climb` goes from minus to plus between two of them, halve the time between them until it is near enough nought: that is the low point.
- The highest pressure is at the lowest altitude, since on every body in the game the pressure only falls with height. One search gives both.
- Which body: the game takes the air from the nearest by its centre (`AirData.BodyFor`). The height is from the one that pulls hardest, as Target Data has it; `AirData.Read` puts the two together. In any air they are the same body. They differ beside a small moon, and far out from everything.
- `air.EdgeKm` is where the air ends, from the body's centre. It is higher than the game's `BodyOrbit.RadiusAtmo`, which the skip screen's look ahead goes by: see the README.
