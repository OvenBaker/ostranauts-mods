# The Approach View module

The first of the family of nav console modules designed with the author on 28 and 29 December 2026 (`NAV-MODULES.md`, on the `flight-plan` branch until the two are merged). The author: "a target approach view (basically a you -> target view, showing bearing, approach speed, crossing speed, and bearing to ground for gravity approaches)", and of the drawing, "Approach view design is good, but it can be narrower and will need to be a proper screen in game technology." The maker is Zhuangzi. What it shows is in the README.

| File | What is in it |
|---|---|
| `Torch/ApproachModel.cs` | The sums, and the picture as strokes on a sheet 246 by 300. No game code |
| `Torch/Game/ApproachArt.cs` | How the strokes show on the glass: two colours, their glow, the curve |
| `Torch/Game/ApproachPanel.cs` | The panel, and reading the ship and target out of the game |
| `Torch/Game/ApproachChip.cs` | The module as a thing. Its shops are in `AvailabilityModel` ("approach") |
| `Tests/ApproachTests.cs` | Run with the Air Data module's by `tools/torchship-tests.sh` |
| `tools/approach-preview.sh` | Draws the panel outside the game with the same code: `art/nav-modules/approach-view-panel.png` |
| `art/nav-modules`, `art/tools/navmods.py` | The plate and item as Codex drew them, the brief, and what makes `res` from them |

**The names must not change.** The item is `ItmNavModApproachView` (damaged, `ItmNavModApproachViewDmg`) and its panel `NavModApproachView`.

- **The screen** is `TubeGraphic`, the reactor panels' tube, showing a picture of its own. Two colours are what a beam-penetration tube of the 1970s could do: one phosphor lime, one orange-red.
- **The look is the sensors':** ivory casing, a red band, a small gold mark.
- **Down is shown by what the target feels, not by height.** The pull on the ship, less the pull on the target, from 0.1 m/s2. A free ship in the same orbit falls too, so there is none. A station on rails goes round at its own speed, which for a city in the air hardly bends its way at all. VORB, in the game's data, goes round Venus slower or faster than an orbit there should, so a ship beside it falls at 0.32 m/s2, and it is shown.
- **The board** is the stock one for modules with a screen, with Polaris's mark taken off and Zhuangzi's put on by the overlay's own line, as the game does with Kang's pump (`CNDOLAirPump03`).
- **A panel being dragged** is coloured by the game through its picture named "bg". That one stays under the plate, and the plate takes the red from it.
