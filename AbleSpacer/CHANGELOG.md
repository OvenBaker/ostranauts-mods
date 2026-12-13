# Able Spacer: changelog

What changed for players in each version, newest first. For game version 1.1.0.4.

## 0.8.2

Test build. Not released.

- Putting a suit on now works when clothes are in the way: whatever is in the slots the suit needs comes off first and goes in the locker they are at. Before, the change simply failed.
- **Helmets stay on for anyone on their way out.** A helmet could be taken off and clipped while its wearer was walking to the airlock for a job outside, because the airlock still reads as good air. It now never comes off someone whose current or queued work, or the walk they are on, is on another ship or in bad air, and never in the middle of other work: only when they are idle or at a pursuit of their own.
- **Work on the wreck keeps the suit on.** Jobs aboard a ship that is not yours were being ignored when deciding whether suit work was waiting, so people changed out of their EVA suits with hauling still to do next door. Any job on a ship that is not yours now counts as suit work, whatever its air reads. Your own character counts as on duty whenever there is work they could take.
- **Clothes under the suit.** Putting on a pressure or EVA suit no longer leaves them without trousers: a top and trousers go on underneath where the suit leaves room.
- A change at a locker takes twenty seconds, down from a minute.
- **Change on command.** Right-click your selected crew member for three new entries: Change: Duty Outfit (pressure suit on, helmet on its clip), Change: EVA Suit (EVA suit and helmet on, ready to go outside) and Change: Off-Duty Clothes (suit away, own clothes on). They walk to wherever the kit is kept, one locker after another, and it works with auto-task off. What you tell them to wear stands until their shift changes.
- Someone who naps through an entire long rest is now counted as asleep by the game itself, so it pays the sleep and no longer has them giving rallying speeches in the same hours.
- **Where a rest leaves you.** If the rest ends while someone is still sleeping and there is a free bed aboard, that is where they are: suit put away, own clothes on, at the bed, whatever work is waiting. Sleeping in a suit is the last resort: with no free bed they slept where they stood, as they were. Someone who slept earlier in the rest and has been up since is dressed for what they are doing now.
- Exercise during a long rest now leaves crew as grubby as the same exercise in ordinary play. The game charged about a third as much for it in a rest.
- **Long rest: sleep.** The roster's sleep hours are a suggestion: someone who has been up eight hours or more turns in and stays in until rested, and otherwise the hours are their own ("Off duty"). The game already takes tiredness off for every sleep hour on the roster, so nothing extra is paid for these. Someone asleep through hours the roster calls work no longer picks up that work's tiredness. If the rest ends while it is still someone's time to sleep, they walk to a free bed and go to sleep the game's own way, changed out of their suit first.
- **Suit work only waits for people on shift.** Jobs waiting in vacuum used to stop everyone changing, on duty or off. Now they only keep a suit on someone who is on shift.
- **Changing clothes, reworked.** Nobody changes at a random bin any more, and nothing is conjured from across the ship. At a locker, a crew member puts away what belongs in that locker and puts on what is kept in it; anything kept elsewhere is another walk.
- **Where things go.** A suit or helmet goes back where it came from; failing that, to the locker that holds their other suit gear, their own locker, a locker that already holds suits, or a common locker nobody has named. Clothes and shoes: where they came from, their own locker, a locker that holds clothes, or an unnamed common one. Containers that Quartermaster keeps stocked are never used as wardrobes, and a named bin is only used for more of what it already holds. If nowhere suitable has room, the item stays on.
- **Where you put it is where it lives.** Move a suit, helmet or garment to another locker by hand and that locker becomes its home: it is returned there from then on.
- Fixed crew standing at a locker trying to pick something up over and over. A suit put away by this mod left its battery and pocket contents still marked as carried by its wearer, and the game refuses to let anyone pick up a carried item. The mark now follows the item, and anything left wrongly marked by earlier builds is put right within a few seconds of loading.
- **Helmets ride on the suit.** In good air the helmet comes off and goes on the suit's own clip point, on the spot, whatever they are doing, so nobody exercises or studies with a helmet on. It is the first place the game looks when they need it again. With suit work waiting it stays on while they are working.


- **Auto-task off means hands off.** Anyone with auto-task off is left alone: no duties handed out, no outfit changes, no being moved after a long rest, and they will take claimed gear when you order it. Before, only your own character was treated this way.
- **MANUAL on the crew bar.** The portrait of anyone with auto-task off says so, without having to select them. Setting: `ManualMark`.
- **Work comes first.** Nobody is given a duty while there is a job they could take, and anyone already exercising, studying or on watch drops it within a few seconds when a job turns up. Before, a workout could start in the gap between two jobs and then hold them for the hour.
- Fixed the "(Name)" on claimed lockers and clothing disappearing after loading a save. The claim itself was kept; only the label was lost.
- **Watchkeepers sit down.** Someone standing watch now sits in the nav station's seat instead of standing behind it.
- **Exercise happens at the machine.** The stock game lets a workout start from up to 2.5 tiles away, through walls, so crew were exercising in the next room. They now walk to the machine first. This also applies when you order it yourself. Setting: `ExerciseAtMachine`.

## 0.4.5

Test build. Not released. Was called Busywork.

- Claims. "Claim as Mine" on a bulkhead bin or rack makes it that person's locker; on clothing, a suit or a helmet makes it theirs. Claimed things show the owner's name. Other crew acting on their own leave claimed gear, and anything in a claimed locker, alone. "Release Claim" undoes it.
- Outfits. On a work shift crew wear a pressure suit, helmet stowed; off duty the suit comes off. They walk to the locker to change, prefer their own claimed suit and then common stores, and a suit goes back to the locker it came from. Off duty they now and then change into another of their own tops.
- Off duty, someone with no top or trousers on dresses from their own things, else from common stores. After sleeping in a long rest, people get up dressed for off duty, sometimes in a fresh top.
- Shoes follow gravity. On the float nobody bothers: they come off and are stowed. With weight underfoot, at a surface station or on a long burn, they go on. A pressure or EVA suit has its own boots, so no shoes with a suit. Setting: `Shoes`.
- Stowage is nested. Suits and helmets go on the locker's shelf; clothes and shoes go into a backpack or other bag kept in the locker when there is one, and are found there again. A bin has few slots, so a stow bag is how a full kit fits.
- Fixed log lines and status descriptions showing raw placeholders such as "[us] [changes] at [them]".
- Nobody changes while a job is waiting somewhere without air, so there is no stripping off between two outside jobs. Suiting up for a job that needs it is still the stock game's. With no bin or rack aboard to stow a suit in, the stock behaviour is left as it was.
- People have two reserves, body and mind. Hard labour spends the body: six hours in an EVA suit empties it, nine in a pressure suit, twelve in shirtsleeves. Study and long watches spend the mind: about eight hours of study. Being low on one does not stop the other.
- The body recovers with any rest and fastest asleep; the mind recovers with real downtime (free hours, company, TV, a drink, a meal) more than with sleep. Rest in a suit is worth less.
- Status lines show where someone is: Worn Out, Physically Spent, Mentally Tired, Frazzled.
- Idle crew and long-rest plans go by what each person has left: no exercise or maintenance for someone physically spent, no study for someone mentally tired, and they take the time off instead. Real tasks you queue are not refused yet. Settings under Reserves.
- On a work shift with nothing on the task list, your crew pick up a standing duty instead of standing idle. Now and then someone can't be bothered and does their own thing (`SlackChance`).
- Your own character joins in while auto-task is on: after a couple of game minutes with nothing to do they exercise, take the watch or study, with no roster needed. In a long rest, a character with no work hours on the roster is planned as working eight hours a day. Setting: `Player`.
- Exercise: crew take their daily hour on a free treadmill or FLEX trainer without being told, as the equipment recommends. One person per machine. Settings: `Exercise`, `ExerciseHours`.
- Watch: one idle crew member sits a watch at a powered nav console, a quarter of an hour at a time. While someone is on watch, a hull hit, a fire breaking out or the ship losing air drops the game out of fast-forward and the watchstander calls it out in the log. With nobody on watch, nothing changes.
- Study: the rest study at a terminal or from a textbook aboard: first a skill nobody aboard has, then anything else they lack. Works with Night School (terminals that teach) and Take a Seat (sitting down to do it).
- Long rests (fast-forward) are planned by the roster in 30-minute blocks (or 15: `BlockMinutes`), one thing at a time. Everyone takes their daily exercise while a machine is free. On work hours, crew do maintenance while installed parts are worn, then study. Asleep, nothing. Each hour on the screen shows the plan ("Exercise 30m, Study 30m"), and it is paid out for the time spent: an hour of exercise holds micro-g atrophy level, and an hour of study is worth the same as the stock long rest's.
- Long rests: anyone with no sleep hours on the roster, your own character included, sleeps when tired. Up twelve hours and resting four or more: straight to bed. Past sixteen: bed. They sleep until rested, better in a bed, and do nothing else meanwhile. Setting: `Naps`.
- After a long rest, people are where their last activity left them: by a bed if they slept, at the terminal if they studied, at the machine if they exercised. Only ever in a pressurised room aboard their own ship, one person per spot. After maintenance they stay where they were, so nobody ends up outside without a helmet. Setting: `Places`.
- Long-rest repairs come from the maintenance hours actually planned, at 50 damage per crew-hour, worst parts first, installed parts only. A badly worn ship takes around 22 crew-hours in all, then the hours go back to study. The stock figure grew with the square of the rest's length, and repaired loose salvage too. Setting: `UpkeepRate`.
- Long rests no longer credit study or exercise for every hour, sleep included, to someone who was at it when the rest began. They are planned like everyone else, and keep their subject.
- Long rests: crew eat and drink from the ship's food and water as they get hungry and thirsty, fridge provisions first, then other ready meals, then packaged food; water from sinks and flasks. The stock game has them eat nothing, so they came out starving. Food and water are used up, and if they run out, people go hungry. Setting: `Meals` under LongRest.
- Upkeep is already in the stock game: tick "Restore" for a crew member in the roster and they maintain worn gear when idle.
