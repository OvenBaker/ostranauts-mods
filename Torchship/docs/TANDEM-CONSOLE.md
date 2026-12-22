# Tandem nav console: build notes

22 December 2026, Torchship 0.10.0. A nav console for two people, with four panels. Built and tested outside the game; not yet seen in play. Panels, names, chips and modules out of view are the two-panel console's, unchanged: see [its notes](TWO-PANEL-CONSOLE.md). This page is about what is new, which is the seats and the footprint.

## Figures

| | Tandem | Two-panel | Stock |
|---|---|---|---|
| Seats | 2 | 1 | 1 |
| Panels | 4 | 2 | 1 |
| Module slots | 64 (8 x 8) | 32 | 20 |
| Tiles | 5 x 3 | 3 x 3 | 3 x 3 |
| Base price | 72,000 | 38,000 | |
| Mass | 1,150 kg | 650 kg | |
| Power | 4.0 kW | 2.5 kW | 2.0 kW |

The power, twice the stock console's, is the author's. The rest are placeholders. All are in `ConsoleModel.Kinds`. San Diego's Polaris trader has one at a time; `TandemConsole` in the `Console` settings stops it being sold.

## The seats

**The left seat is the watch's. Whoever is ordered to use the console takes the right. One person to a seat.**

| What happens | Result |
|---|---|
| Someone is on watch and you order a crew member to Use the console | They walk to the right seat and sit. The watchkeeper stays where they are. |
| Nobody is on watch | The same: Use is always the right seat. The left stays empty. |
| The one you order is the watchkeeper | Your order ends their watch, as on any console. They get up, walk round and sit on the right. Able Spacer then finds a watchkeeper as it normally would. |
| Someone is already in the right seat and you order another to Use it | The menu shows "Use (Seat Taken)", greyed out. |
| Two are ordered before either has sat down | The first there sits. The other stays standing behind the seat, and the crew log says who is in it. |
| Someone leaves | They stand up behind their own seat. The other person is not touched. |

It is one console with one screen. The screen opens for whoever is using it from the right seat. A watchkeeper has no screen of their own, as on a stock console.

### Why it works

- **The game does not reserve a console.** Any number of people can act on one at once, and one person's action does not end another's. What kept a stock console to one person was only that both would sit in the same place.
- **The left seat has the game's own point names**, `use` (where to stand) and `sit`. The game's check for course corrections (`ACTNavStationCheck`) and Able Spacer's watch (`BWStandWatch`, a copy of it) go by those names, and so do Able Spacer's own tests of whether the watchkeeper is in the seat. Able Spacer needed no change.
- **The right seat has points of its own**, `use2` and `sit2`. In place of the game's Use, the console has a copy that goes there: `GUITsStationNavTandem`, then `GUITsStationNavTandemSit`.
- **After sitting down it is the game's own action**, `GUINavStationAllow`. That name matters. The game counts the pilot's and gunner's skills by it, so Torchship's pilot aids work, and changing crew member opens the screen from it.
- **Both seats count as seated under thrust.** The game goes by the condition `Sitting`, which keeps a person from being knocked down. The right seat's Sit gives it exactly as the stock one does. On the left it is as on a stock console: Able Spacer gives it to its watchkeeper for a burn. Neither Torchship nor Ad Aspera has a test of its own.

### The hooks (`Torch/Game/Seats.cs`)

Each looks for a console with two seats first, and does nothing for any other.

| Hook | What it puts right |
|---|---|
| `Interaction.Teleport` | The game stands everyone up at `use`, behind the left seat. From the right one it is now `use2`. |
| `CondOwner.LookAt` | The game turns people to the middle of what they use. In a seat they now face the desk. |
| `Interaction.Triggered` | The right seat's Sit is refused if someone is in it. |
| `CrewSim.GetAvailActionsForCO` | The menu: Use can be chosen again to bring the screen back, which the game allows only for its own Use; and "Seat Taken". |

## The footprint

Each form's tiles are the stock form's, with the middle column repeated (`ConsoleModel.Widen`), so it follows the same rules: floor under every tile, nothing in the way, no rule for the tiles around it. The points are 32 pixels, two tiles, apart, and the power still comes in at the back, behind the middle. The game turns points with the console; the tests check them in all four directions. Leave the tiles in front of both seats clear: the game does not insist on it, for this or for a stock console.

The notice light (`NavNotification`) stays where the stock console has it, which here is on the shared middle display.

## Known limits

- **Another mod or pledge that calls the game's own Use by name**, `GUINavStation`, sends its person to the left seat. Nothing in the game's code does this for a console aboard ship.
- **Two people on watch at one console** would share the left seat, as they would on a stock console. Able Spacer posts one watch a ship.
- **Someone lying in the right seat**, unconscious for example, counts as being in it.

## To check in play

Nothing here has been seen in the game.

*The console*

1. Buy one from San Diego's Polaris trader, haul it and fit it. It takes 5 x 3 tiles, and the ghost follows the picture in all four directions.
2. Compare its picture and glow with a stock console's: on, off, damaged and loose. The blue notice light sits on the middle display.
3. Wire power to the tile behind the middle, in all four directions. It draws 4 kW.
4. Switch it off and on, damage it, repair it, uninstall it and fit it again. Chips, layouts and names survive.
5. Open its inventory: all 64 slots fit the window.

*The seats*

6. With nobody on watch, order Use. They walk to the right seat, sit in the middle of it facing the desk, and the screen opens. Repeat with the console turned each way.
7. With an Able Spacer watchkeeper on the left, order another person to Use it. The watchkeeper stays seated, and both people sit in the middle of their own seats.
8. Close the screen, right-click the console and choose Use again. The screen comes back.
9. Get up from the right seat: they stand behind it, not behind the left one. The watchkeeper does not move.
10. End the watch while someone is using the console. They stand up behind the left seat, and the screen and the ship's course carry on.
11. Order the watchkeeper to Use it. They get up, walk to the right seat and sit.
12. With someone in the right seat, select another person and right-click the console: "Use (Seat Taken)", greyed out.
13. Order two people to Use it at almost the same time. One sits, the other stands, and the crew log says why.
14. Block the way to the right seat. Use is refused as at a stock console that can't be reached, and the watch still works.
15. Burn hard with both seats taken. Neither person is knocked down.
16. With a Spaceship Operations pilot in the right seat, the entry points show on the map.
17. Change crew member between the pilot, the watchkeeper and someone at a stock console. The screen follows the ones using a console.
18. Save and load with both seats taken. Both are still in their seats, and get up behind them.

*The panels*

19. Left from panel 1 goes to 2, 3 and 4 and stops. Right goes back, then to Comms. The arrows and the plate say which.
20. Lay out and name all four panels, save and load.
21. With Course Plot on panel 1, engage a course, go to panel 4 and thrust by hand. The course ends.
22. With mooring controls on panel 4, moor, go to panel 1 and thrust. The moorings let go.

*Everything else*

23. A stock console and a two-panel one still seat, stand and face people as before.
24. Turn `TandemConsole` off and restart. It is not sold, the two-panel one still is, and one you own still works.
