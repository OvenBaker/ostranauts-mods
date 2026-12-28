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

**The console's menu has "Use Right Seat" and "Use Left Seat". One person to a seat.** A watch is always kept in the left.

As first built, Use always took the right seat and was greyed out when someone was in it. The author asked: "Why disable use instead of just having explicit use / use other seat?" So each seat has its own action, and only a seat that is taken is greyed out.

| What happens | Result |
|---|---|
| You order someone to use either seat | They walk to that seat, sit down, and the console's screen opens. |
| Someone else is in a seat, using the console, on watch or between two stints of a watch | That seat's entry says "(Seat Taken)" and is greyed out. The other can still be chosen. |
| Someone using the console chooses their own seat again | They stay in it, and the screen comes back (since 0.24.2). |
| They choose the other seat | They get up, walk round and sit there. |
| Two are sent to one seat | The first there sits. The other stays standing behind it, and the crew log says who is in which seat. |
| Two people use the console, one in each seat | Both count: a pilot's skill and a gunner's work at the same time. |
| You change from one of them to the other | The screen stays as it is. It is the same console. |
| Someone leaves | They stand up behind their own seat. If you are playing the other person, the screen stays open. |
| A watch falls due while someone is using the console from the left seat, and the right is free | The watchkeeper walks over. As they sit down on the left, the other person moves to the right seat and goes on with what they were doing. |
| A watch falls due with both seats taken | Nobody is moved, and nobody is given the watch at this console. Able Spacer tries the ship's other consoles, then gives them something else to do. The watch is taken up once there is a seat. |
| A watch falls due while someone is in the left seat but not using the console, unconscious for example | The same: nobody is moved, and there is no watch here until they are gone. |
| You want the watchkeeper to use the console | As with anyone who is busy, cancel what they are doing first. Then choose a seat. |

It is one console with one screen, which shows for the person you are playing. A watchkeeper has no screen, as on a stock console.

### Why it works

- **The game does not reserve a console.** Any number of people can act on one at once, and one person's action does not end another's. What kept a stock console to one person was only that both would sit in the same place.
- **Each seat has a Use and a Sit of its own**, copies of the game's: `GUITsStationNavTandemRight` and `...RightSit`, `GUITsStationNavTandemLeft` and `...LeftSit`.
- **The left seat has the game's own point names**, `use` (where to stand) and `sit`; the right has `use2` and `sit2`. The game's check for course corrections (`ACTNavStationCheck`) and Able Spacer's watch (`BWStandWatch`, a copy of it) go by the game's names, and so do Able Spacer's own tests of whether the watchkeeper is in the seat. Able Spacer is not changed.
- **After sitting down it is the game's own action**, `GUINavStationAllow`. That name matters. `Ship` goes through everyone aboard who is on it and counts each one's Spaceship Operations and gunnery, so a pilot and a gunner both count, and Torchship's pilot aids work from either seat.
- **Changing crew member** (`CrewSim.CycleCrewPart2`) hands the open screen the new person's console. `GUIOrbitDraw.CrewSwitch` does nothing when that is the console it already shows. Parts of the screen that need a person ask for the one selected at that moment.
- **Leaving** closes the screen only if the one leaving is the one selected (`CondOwner.ClearInteraction`).
- **Who is in a seat goes by where people are**, not by what they are doing (`ConsoleModel.Holder`), so a watchkeeper has it between two stints too. Someone moving across stands up first, so they are never counted in both.
- **Both seats count as seated under thrust** for whoever is using the console. The game goes by the condition `Sitting`, which keeps a person from being knocked down, and both Sits give it exactly as the stock one does. A watch does not give it, here or on a stock console: Able Spacer gives it to its watchkeeper for a burn. Neither Torchship nor Ad Aspera has a test of its own.

### The watch and the left seat

The author, on which seat the watchkeeper takes: "Or the primary seat. That's probably simplest. They're on duty, they take the first seat."

**The handover is the lead's reading of that rule, not something the author asked for in so many words.** If the watch takes the left seat, whoever is using the console from it has to go somewhere, and the free seat beside them is the least disturbance. The rule is `ConsoleModel.ForWatch`.

- **When.** As the game places the watchkeeper in the seat (`Interaction.Teleport`), not when they set out. Until then nobody moves.
- **What changes for the one who moves: where they are, and nothing else.** Position, tile and facing, as the game itself places people. Using the console (`GUINavStationAllow`) has no place of its own to be at, so the game does not mind. The action goes on, the screen stays up and the flight is not touched. One line in the crew log says they moved. Leaving, they stand up behind the right seat.
- **Someone just sitting down** to use the left seat when the watchkeeper arrives finishes sitting down in the right one.
- **Where a watch is refused.** Able Spacer's `Queue` asks the game whether the watch can be started (`Interaction.Triggered`) and, when told no, goes on to the next console. It writes nothing to the log, and neither backs off nor avoids the console. So the next time it looks for something for them to do, the console is tried afresh.
- **Before that, it dresses them.** `TryWatch` sends a person to change into what the uniform sheet has for the watch, or to fetch a book, before it asks for the seat. With no seat to be had, someone whose sheet has different dress for the watch and for duty would change back and forth. So Torchship also answers `TryWatch` itself, "no watch", when no switched-on console aboard would have them.
- **If the seats fill while the watchkeeper is walking**, they are refused on the way or as they sit down, and stay on their feet. The crew log says why, once. Able Spacer would count a watch that ends so soon as a failure, and keep that person from the watch for 10 game minutes, then 30, then 60. Torchship tells it that a mod ended the watch (`Duties.EndedByMod`), so it does not.
- **A watch already running** is not touched. Someone already in the seat is never refused it, which covers the next stint and a watch taken up again after a load.
- **The game's own check** (`ACTNavStationCheck`) follows the same rule, handover included. It is a job on the job list, tested by a different routine, so while there is no seat for it, it is left out of what a person may take (`WorkManager.CollectTasks`) and stays on the list. In the game's present data nothing ever raises this check: no console has the ticker for it.
- **Tested** in `Tests/WatchTests.cs`: both mods as built, their hooks fitted to the game's own routines, and Able Spacer's own hand-out of the watch. People and consoles there are stand-ins, and nobody walks. The tile under the one who moves is not covered: that needs the game.

### The hooks (`Torch/Game/Seats.cs`)

Each looks for a console with two seats first, and does nothing for any other.

| Hook | What it does |
|---|---|
| `Interaction.Teleport` | The game stands everyone up at `use`, behind the left seat. From the right one it is now `use2`. Sitting down to a watch: the handover, or the refusal if the seats have filled. |
| `CondOwner.AIIssueOrder` | An order to use the seat they are using the console from already: nothing is cancelled, and the screen is raised if they are the one being played. Before 0.24.2 the order went to the game, which cancels what a person is doing before it starts the next thing: they got up, then sat down again. The author reported it on 28 December 2026. |
| `CondOwner.LookAt` | The game turns people to the middle of what they use. In a seat they now face the desk. |
| `Interaction.Triggered` | Refuses a Sit in a seat someone else is in, and a watch when there is no seat for it. |
| `WorkManager.CollectTasks` | Holds back the game's own check while there is no seat for it. |
| `AbleSpacer.Duties.TryWatch` | See above. Found by name, and only if Able Spacer is installed. If it is not there, a warning is logged and the watch is still refused at the seat. `Duties.EndedByMod` is also called by name, for a watch refused on the way. |
| `CrewSim.RaiseUI` | The game opens the screen as someone sits down, whoever you are playing. If it is already open on this console it would be made anew, on panel 1. Now it stays. |
| `CrewSim.GetAvailActionsForCO` | The menu: either seat can be chosen by someone already using the console, which the game allows only for its own Use; and "(Seat Taken)". |

## The footprint

Each form's tiles are the stock form's, with the middle column repeated (`ConsoleModel.Widen`), so it follows the same rules: floor under every tile, nothing in the way, no rule for the tiles around it. The points are 32 pixels, two tiles, apart, and the power still comes in at the back, behind the middle. The game turns points with the console; the tests check them in all four directions. Leave the tiles in front of both seats clear: the game does not insist on it, for this or for a stock console.

The notice light (`NavNotification`) stays where the stock console has it, which here is on the shared middle display.

## Known limits

- **Another mod or pledge that calls the game's own Use by name**, `GUINavStation`, sends its person to the left seat without looking whether it is free. Nothing in the game's code does this for a console aboard ship.
- **Someone lying in a seat**, unconscious for example, counts as being in it. In the left one they stop the watch at this console until they are moved.
- **The one who moves over is not asked**, and it happens in an instant: they are not seen to get up and walk round.
- **Using the console ends by itself after 100 game hours**, as on a stock console, and that closes the screen even if you are playing the other person.

## To check in play

Nothing here has been seen in the game.

*The console*

1. Buy one from San Diego's Polaris trader, haul it and fit it. It takes 5 x 3 tiles, and the ghost follows the picture in all four directions.
2. Compare its picture and glow with a stock console's: on, off, damaged and loose. The blue notice light sits on the middle display.
3. Wire power to the tile behind the middle, in all four directions. It draws 4 kW.
4. Switch it off and on, damage it, repair it, uninstall it and fit it again. Chips, layouts and names survive.
5. Open its inventory: all 64 slots fit the window.

*The seats*

6. The menu shows "Use Right Seat" first, then "Use Left Seat". With nobody at the console, use each. They walk to that seat, sit in the middle of it facing the desk, and the screen opens. Repeat with the console turned each way.
7. Close the screen and choose the same seat again, for each seat. They do not get up, and the screen comes back. The crew log does not say they are getting up or sitting down.
8. From the right seat, choose the left. They stand up behind the right seat, walk round and sit on the left. Then go back. The seat they left is free for someone else.
9. Get up from each seat. They stand behind that one.
10. Put a pilot in one seat and a gunner in the other. Both skills count: the entry points show on the map, and weapon range is the gunner's. Swap seats and check again.
11. Change between those two with the screen open. It stays open, on the same panel. Then change to someone at a stock console and back.
12. While playing one of them, have the other leave. The screen stays open. Then have the one you are playing leave. It closes, and changing to the other brings it back.
13. Send a second person to the other seat, change back to the first, and have the screen on panel 3. It stays there as the second sits down.
14. With someone in a seat, right-click the console with another person. That entry says "(Seat Taken)" and is greyed out. The other works.
15. Send two people to the same seat at almost the same time, for each seat. One sits, the other stands, and the crew log names the seat.
16. Block the way to one seat. That one is refused as at a stock console that can't be reached. The other works.
17. Burn hard with someone using each seat. Neither is knocked down.
18. Save and load with both seats taken. Both are still in their seats, and get up behind them.

*The watch (Able Spacer)*

19. A watchkeeper takes the left seat, and stays there from one stint to the next. Another person can use the right seat, and the left says "(Seat Taken)" throughout, also between stints.
20. Use the left seat yourself, with the right free, when a watch falls due. You stay put until the watchkeeper reaches the desk. Then you are in the right seat, facing the desk, with the screen still open on the same panel, and any course or burn goes on. The crew log has one line about it.
21. Now get up. You stand behind the right seat, not in the desk or on the watchkeeper, and can walk away.
22. Take both seats when a watch falls due, on a ship with no other console. Nobody is moved, nobody changes clothes over and over, and neither log fills up. Leave one seat: someone takes up the watch the next time they are free. With a second console aboard, the watch is kept there meanwhile.
23. Take both seats while the watchkeeper is walking over. They stop behind the desk, one line says why, and they can be given the watch again as soon as there is a seat.
24. Save and load during a watch, with someone moved to the right seat. Both carry on where they were.

*The panels*

25. Left from panel 1 goes to 2, 3 and 4 and stops. Right goes back, then to Comms. The arrows and the plate say which.
26. Lay out and name all four panels, save and load.
27. With Course Plot on panel 1, engage a course, go to panel 4 and thrust by hand. The course ends.
28. With mooring controls on panel 4, moor, go to panel 1 and thrust. The moorings let go.

*Everything else*

29. A stock console and a two-panel one still seat, stand and face people as before.
30. Turn `TandemConsole` off and restart. It is not sold, the two-panel one still is, and one you own still works.
