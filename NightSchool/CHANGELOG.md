# Night School: changelog

What changed for players in each version, newest first. For game version 1.1.0.7 (also runs on 1.1.0.4).

## 0.2.0

Merged into Able Spacer (0.11.0), 17 December 2026. This version is an empty stub that only writes a line to the log; it stands in for the old NightSchool.dll so the two never run together. Terminal study, lesson cards and your settings carry on in Able Spacer, and study no longer costs meaning or contact.

## 0.1.6

Test build. Not released.

- Terminals teach. Choose "Study ..." on a terminal for any subject it offers; NPCs pick a subject they don't know yet.
- Station terminals teach the civilian syllabus: Business Administration, Construction, Civil, Electrical, Mechanical, Robotics, Software and Spaceship Engineering, and Excavation. Not Combat Engineering or Hacking.
- A terminal you install comes with one demo module, Business Administration. Everything else is a lesson file.
- Lesson cards (worth 9,000 while loaded, about a month of a crew member's wages; Renbao R014 data cards with a lesson file on them) are sold at station supply kiosks for the civilian subjects. Combat Engineering (worth 15,000) and Hacking (worth 80,000, far more than the PDA and robot crackers) turn up on terminals found on derelicts and other crews' ships. K-Leg's fixer sometimes has a Hacking card on the black market.
- Move a lesson file onto your terminal with your PDA's Storage screen, where the terminal now appears as a storage device. Files move, they don't copy: the card is blank afterwards, and moving the file back off takes the subject with it.
- A study session keeps to the subject it started with. In the stock game a session drifts back to Business Administration after the first block whenever the material offers more than one subject.
- Study played out live gains 2.5% an hour, the same as an hour of study in a long rest; stock live study gains about half that. 40 hours of study for a skill, at a terminal or from a textbook. Setting: `Rate` under Study.
- Terminal coursework progresses as fast as a textbook but is lonelier and less rewarding, so sittings are shorter. Setting: `TerminalWear` under Study.
