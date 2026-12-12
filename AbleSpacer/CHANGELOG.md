# Able Spacer: changelog

What changed for players in each version, newest first. For game version 1.1.0.4.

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
