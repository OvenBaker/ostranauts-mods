// Night School: study at terminals.
// The stock game lets crew study a skill from a textbook, and lets NPCs study Software
// Engineering at a terminal. This makes terminals proper study stations:
//  - Station terminals teach the civilian syllabus (everything but Combat Engineering and Hacking).
//  - A terminal you install comes with one demo module, Business Administration (life skills).
//    Anything else is a lesson file: a data file on a Renbao R014 card, moved onto the terminal
//    with the PDA's Storage screen. Files move, they do not copy, so one card unlocks one terminal.
//  - A study session keeps to the subject it started with (the stock game drifts back to the
//    first subject on its list after every block), and NPCs pick a subject they do not know yet.
//  - Terminal coursework is worse than a textbook: same progress per block, but it wears people
//    down faster, so sittings are shorter.
using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace NightSchool
{
    [BepInPlugin(Guid, "Night School", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.nightschool";
        public const string Version = "0.1.6";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> LessonPrice, HackingPrice, CombatPrice, TerminalWear, StudyRate, KioskChance, FixerChance, DerelictChance;
        private static readonly HashSet<string> Reported = new HashSet<string>();
        private float next;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "Terminals teach, lesson files unlock subjects, and study sessions keep to their subject. Off: terminals keep whatever subjects they last had and nothing is updated.");
            LessonPrice = Num("Lessons", "Price", 9000f, 0f, 100000f, "What a lesson card is worth while it holds a lesson: about a month of a crew member's wages. A blank card is worth what any R014 card is. Takes effect when the game starts.");
            if (Mathf.Approximately(LessonPrice.Value, 1500f)) LessonPrice.Value = 9000f;      // 0.1.0 test build
            HackingPrice = Num("Lessons", "HackingPrice", 80000f, 0f, 1000000f, "What a Hacking lesson card is worth. Far more than the PDA and robot cracker files (10,000 and 12,000), since the skill does what they do, for good.");
            if (Mathf.Approximately(HackingPrice.Value, 25000f)) HackingPrice.Value = 80000f;      // 0.1.3 test build
            CombatPrice = Num("Lessons", "CombatPrice", 15000f, 0f, 1000000f, "What a Combat Engineering lesson card is worth: military training, never sold openly.");
            KioskChance = Num("Lessons", "KioskChance", 0.3f, 0f, 1f, "Chance that a station supply kiosk stocks a given civilian lesson. Takes effect when the game starts.");
            FixerChance = Num("Lessons", "FixerChance", 0.25f, 0f, 1f, "Chance that the fixer on K-Leg has a Hacking lesson card in stock. Black market, priced to match. Takes effect when the game starts.");
            DerelictChance = Num("Lessons", "DerelictChance", 0.2f, 0f, 1f, "Chance that a terminal on a derelict or another crew's ship still holds a lesson file when you first come across it. Combat Engineering and Hacking lessons turn up here, and Hacking also at K-Leg's fixer.");
            TerminalWear = Num("Study", "TerminalWear", 0.25f, 0f, 5f, "Extra loneliness and loss of meaning from each block of terminal coursework, on top of the stock study costs. Higher = shorter sittings at a terminal. 0 = as tiring as a textbook.");
            StudyRate = Num("Study", "Rate", 2.5f, 0.5f, 10f, "Training gained per hour of study, in percent, at a terminal or from a textbook. The stock game gives about 1.2 an hour when you play it out and 2.5 an hour in a long rest; this makes them the same. 40 hours for a skill at 2.5.");
            new Harmony(Guid).PatchAll();
            Log.LogInfo("Night School " + Version + " loaded.");
        }

        private ConfigEntry<float> Num(string section, string key, float value, float min, float max, string about)
        {
            return Config.Bind(section, key, value, new ConfigDescription(about, new AcceptableValueRange<float>(min, max)));
        }

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 3f;
            if (!Enabled.Value || !Syllabus.Made) return;
            try { Terminals.Sweep(); }
            catch (Exception e) { Once("Updating terminals failed", e); }
        }

        internal static void Once(string what, Exception e)
        {
            if (Reported.Add(what)) Log.LogError(what + ": " + e);
        }
    }

    internal class Subject
    {
        public string Key, Name, File, About;
        public bool Station, Sold;
    }

    /// <summary>The subjects, the lesson files and cards, and the changes to the game's study data.</summary>
    internal static class Syllabus
    {
        internal const string BuiltIn = "Admin";
        internal const string FileStem = "DataNsLesson", CardStem = "ItmNsCard";
        internal static bool Made;

        internal static readonly Subject[] All =
        {
            new Subject { Key = "Admin", Name = "Business Administration", File = "LIFE_SKILLS_DEMO.BIN", Station = true, Sold = false,
                About = "A demonstration module of the life-skills course every station school runs: budgets, contracts, rent, tax, and filling in forms the way the office wants them filled in." },
            new Subject { Key = "EngConstruction", Name = "Construction Engineering", File = "LESSONS_CONSTRUCTION.BIN", Station = true, Sold = true,
                About = "A self-paced course in pressurised construction: framing, fasteners, seals, load paths and reading a build plan." },
            new Subject { Key = "EngCivil", Name = "Civil Engineering", File = "LESSONS_CIVIL.BIN", Station = true, Sold = true,
                About = "A self-paced course in habitat infrastructure: water, waste, air handling and the services a station runs on." },
            new Subject { Key = "EngElectronic", Name = "Electrical Engineering", File = "LESSONS_ELECTRICAL.BIN", Station = true, Sold = true,
                About = "A self-paced course in shipboard power: circuits, conduit, batteries, breakers and fault finding." },
            new Subject { Key = "EngExcavation", Name = "Excavation", File = "LESSONS_EXCAVATION.BIN", Station = true, Sold = true,
                About = "A self-paced course in working rock in low gravity: drilling, charges, spoil handling and staying alive near both." },
            new Subject { Key = "EngMechanical", Name = "Mechanical Engineering", File = "LESSONS_MECHANICAL.BIN", Station = true, Sold = true,
                About = "A self-paced course in machinery: pumps, motors, bearings, tolerances and maintenance schedules." },
            new Subject { Key = "EngRobotics", Name = "Robotics Engineering", File = "LESSONS_ROBOTICS.BIN", Station = true, Sold = true,
                About = "A self-paced course in robots: actuators, sensors, control boards and the firmware that ties them together." },
            new Subject { Key = "EngSoftware", Name = "Software Engineering", File = "LESSONS_SOFTWARE.BIN", Station = true, Sold = true,
                About = "A self-paced course in programming: languages, data, debugging and the systems ship software runs on." },
            new Subject { Key = "EngSpaceship", Name = "Spaceship Engineering", File = "LESSONS_SPACESHIP.BIN", Station = true, Sold = true,
                About = "A self-paced course in how a ship holds together: hull, life support, propulsion and the regulations that cover all three." },
            new Subject { Key = "EngCombat", Name = "Combat Engineering", File = "LESSONS_COMBAT_ENG.BIN", Station = false, Sold = false,
                About = "A military course in combat engineering: breaching, demolition, field fortification and damage control under fire. Not the sort of thing a station school hands out." },
            new Subject { Key = "Hacking", Name = "Hacking", File = "LESSONS_INTRUSION.BIN", Station = false, Sold = false,
                About = "An underground course in getting into systems that would rather you did not: locks, PDAs, robots and the habits of the people who secure them." },
        };

        /// <summary>What a card holding this subject's lesson is worth.</summary>
        internal static double Price(Subject s)
        {
            if (s.Key == "Hacking") return Plugin.HackingPrice.Value;
            if (s.Key == "EngCombat") return Plugin.CombatPrice.Value;
            return Plugin.LessonPrice.Value;
        }

        internal static Subject ByKey(string key)
        {
            foreach (Subject s in All) if (s.Key == key) return s;
            return null;
        }

        /// <summary>The subject a lesson file teaches, from its name; null for any other file.</summary>
        internal static Subject OfFile(CondOwner file)
        {
            if (file == null) return null;
            string name = file.strName;
            if (name == null || !name.StartsWith(FileStem, StringComparison.Ordinal)) return null;
            return ByKey(name.Substring(FileStem.Length));
        }

        private static T Copy<T>(T of) where T : class
        {
            return (T)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(of, null);
        }

        private static string[] Without(string[] had, params string[] drop)
        {
            List<string> keep = new List<string>();
            foreach (string c in had ?? new string[0])
                if (c != null && !Array.Exists(drop, d => c.StartsWith(d + "=", StringComparison.Ordinal))) keep.Add(c);
            return keep.ToArray();
        }

        private static string[] With(string[] had, params string[] add)
        {
            List<string> all = new List<string>(had ?? new string[0]);
            foreach (string a in add) if (!all.Contains(a)) all.Add(a);
            return all.ToArray();
        }

        /// <summary>Data only, once the game has read its own.</summary>
        internal static void Make()
        {
            if (Made) return;
            if (DataHandler.dictCOs == null || DataHandler.dictCTs == null || DataHandler.dictInteractions == null
                || DataHandler.dictCOOverlays == null || DataHandler.dictLoot == null) return;
            try
            {

                // Lesson files: data files like the game's own, each with something to read when run.
                JsonInteraction readMe;
                DataHandler.dictInteractions.TryGetValue("TEMPDataGeneric", out readMe);
                foreach (Subject s in All)
                {
                    string file = FileStem + s.Key;
                    DataHandler.dictCOOverlays[file] = new JsonCOOverlay
                    {
                        strName = file,
                        strNameFriendly = s.File,
                        strDesc = "Lesson files for " + s.Name + ". Move them onto a terminal you own and it can teach the subject.",
                        strCOBase = "DataFile",
                        strCondLoot = "CNDOLDatafileBIN",
                    };
                    if (readMe != null)
                    {
                        JsonInteraction run = Copy(readMe);
                        run.strName = file;
                        run.strTitle = s.File;
                        run.strDesc = s.About + "\n\nLoaded onto a terminal, it lets the terminal teach " + s.Name
                            + ". Moving the file off the terminal takes the subject with it.";
                        DataHandler.dictInteractions[file] = run;
                    }
                }

                // Lesson cards: an R014 data card with one lesson on it.
                JsonCondOwner card;
                if (DataHandler.dictCOs.TryGetValue("ItmDataCard01", out card) && card != null)
                {
                    foreach (Subject s in All)
                    {
                        if (s.Key == BuiltIn) continue;
                        JsonCondOwner mine = Copy(card);
                        mine.strName = CardStem + s.Key;
                        mine.strNameFriendly = "Lesson Card: " + s.Name;
                        mine.strNameShort = "Lesson Card";
                        mine.strDesc = "A Renbao R014 data card holding a course in " + s.Name
                            + ". Move the lesson file onto a terminal you own with your PDA's Storage screen, and the terminal can teach it.";
                        mine.aStartingConds = With(Without(card.aStartingConds, "StatBasePrice"), "StatBasePrice=1.0x" + Mathf.RoundToInt((float)Price(s)));
                        DataHandler.dictCOs[mine.strName] = mine;
                    }
                }

                // Terminals keep their files in a data slot, as data cards and the nav station do. The
                // off and loose versions have it too, so switching off or uninstalling keeps the files.
                // The subjects themselves are set while playing.
                foreach (string t in new[] { "ItmTerminal01", "ItmTerminal01Off", "ItmTerminal01Loose" })
                {
                    JsonCondOwner term;
                    if (!DataHandler.dictCOs.TryGetValue(t, out term) || term == null) continue;
                    term.aSlotsWeHave = With(term.aSlotsWeHave, "data");
                    if (t == "ItmTerminal01")
                    {
                        term.aStartingConds = Without(term.aStartingConds, "IsStudyMaterialEngSoftware");
                        List<string> ias = new List<string>(term.aInteractions ?? new string[0]);
                        foreach (Subject s in All)
                            if (DataHandler.dictInteractions.ContainsKey("ACTStudySkill" + s.Key) && !ias.Contains("ACTStudySkill" + s.Key))
                                ias.Add("ACTStudySkill" + s.Key);
                        term.aInteractions = ias.ToArray();
                    }
                }

                // A session keeps to its subject: each subject's next stage needs that subject chosen.
                CondTrigger canStudy;
                DataHandler.dictCTs.TryGetValue("TCanStudy", out canStudy);
                if (canStudy != null)
                {
                    foreach (Subject s in All)
                    {
                        JsonInteraction allow;
                        if (!DataHandler.dictInteractions.TryGetValue("ACTStudySkill" + s.Key + "Allow", out allow) || allow == null) continue;
                        CondTrigger ct = canStudy.Clone();
                        ct.strName = "NsStudying" + s.Key;
                        ct.aReqs = With(canStudy.aReqs, "IsSkillStudying" + s.Key);
                        DataHandler.dictCTs[ct.strName] = ct;
                        allow.CTTestUs = ct.strName;
                    }
                }

                // Civilian lessons at station supply kiosks.
                int kiosks = 0;
                string chance = Plugin.KioskChance.Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
                foreach (KeyValuePair<string, Loot> l in DataHandler.dictLoot)
                {
                    if (l.Value == null || l.Key.IndexOf("SupplyKiosk", StringComparison.Ordinal) < 0 || !l.Key.EndsWith("Inv", StringComparison.Ordinal)) continue;
                    List<string> has = new List<string>(l.Value.aCOs ?? new string[0]);
                    foreach (Subject s in All)
                        if (s.Sold && DataHandler.dictCOs.ContainsKey(CardStem + s.Key) && !has.Exists(h => h.StartsWith(CardStem + s.Key + "=", StringComparison.Ordinal)))
                            has.Add(CardStem + s.Key + "=" + chance + "x1");
                    l.Value.aCOs = has.ToArray();
                    kiosks++;
                }

                // The black market: K-Leg's fixer sometimes has a Hacking lesson.
                Loot fixer;
                if (DataHandler.dictLoot.TryGetValue("ItmOKLGFixer", out fixer) && fixer != null && DataHandler.dictCOs.ContainsKey(CardStem + "Hacking"))
                {
                    List<string> has = new List<string>(fixer.aCOs ?? new string[0]);
                    if (!has.Exists(h => h.StartsWith(CardStem + "Hacking=", StringComparison.Ordinal)))
                        has.Add(CardStem + "Hacking=" + Plugin.FixerChance.Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "x1");
                    fixer.aCOs = has.ToArray();
                }

                Made = true;
                Plugin.Log.LogInfo("Defined " + All.Length + " lesson files and " + (All.Length - 1) + " lesson cards; terminals teach; lessons stocked at " + kiosks + " supply kiosks.");
            }
            catch (Exception e) { Plugin.Once("Defining the lessons failed", e); }
        }
    }

    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    internal static class DataRead
    {
        private static void Postfix() { Syllabus.Make(); }
    }

    /// <summary>Keeps every terminal's subjects and storage, and every lesson card's name and value, up to date.</summary>
    internal static class Terminals
    {
        private const string Key = "NightSchool";
        private static CondTrigger terminals, cards, files;
        private static readonly System.Random Dice = new System.Random();

        internal static void Sweep()
        {
            if (CrewSim.coPlayer == null) return;
            List<Ship> ships = CrewSim.GetAllLoadedShips();
            if (ships == null) return;
            if (terminals == null) terminals = new CondTrigger("NsTerminals", new[] { "IsTerminal" }, null, null, null);
            if (cards == null) cards = new CondTrigger("NsCards", new[] { "IsDataCard" }, null, null, null);
            if (files == null) files = new CondTrigger("NsFiles", new[] { "IsDataItem" }, null, null, null);
            foreach (Ship ship in ships)
            {
                if (ship == null) continue;
                // The ship's own standing: docking to a station does not make a ship part of it. Some stations
                // are several ships (K-Leg's bar is its own), so their sub-stations count too.
                bool station = ship.IsStation(true) || ship.IsSubStation();
                bool mine = !station && ship.strRegID != null && CrewSim.coPlayer.OwnsShip(ship.strRegID);
                foreach (CondOwner term in ship.GetCOs(terminals, true, false, true))
                {
                    if (term == null || term.strCODef == null || !term.strCODef.StartsWith("ItmTerminal01", StringComparison.Ordinal)) continue;
                    Keep(term, station, mine);
                }
                if (station) continue;
                foreach (CondOwner card in ship.GetCOs(cards, true, false, true)) Label(card);
            }
        }

        private static void Keep(CondOwner term, bool station, bool mine)
        {
            HashSet<string> teaches = new HashSet<string>();
            if (station)
            {
                // A station's terminal runs the civilian syllabus, and is not one of your storage devices.
                foreach (Subject s in Syllabus.All) if (s.Station) teaches.Add(s.Key);
                Set(term, "IsComputer", false);
            }
            else
            {
                CondOwner store = Store(term);
                if (store != null && !mine && !Seen(term)) Seed(store);
                Mark(term);
                teaches.Add(Syllabus.BuiltIn);
                foreach (CondOwner file in term.GetCOs(true, files))
                {
                    Subject s = Syllabus.OfFile(file);
                    if (s != null) teaches.Add(s.Key);
                }
                // Listed on the PDA's Storage screen while it is on, so files can be moved to and from it.
                Set(term, "IsComputer", store != null);
            }
            Set(term, "IsStudyMaterial", true);
            foreach (Subject s in Syllabus.All) Set(term, "IsStudyMaterial" + s.Key, teaches.Contains(s.Key));
        }

        /// <summary>The terminal's data store, made if it has a data slot and nothing in it.</summary>
        private static CondOwner Store(CondOwner co)
        {
            if (co.compSlots == null) return null;
            Slot slot = co.compSlots.GetSlot("data");
            if (slot == null) return null;
            if (slot.aCOs != null) foreach (CondOwner had in slot.aCOs) if (had != null) return had;
            CondOwner store = DataHandler.GetCondOwner("DataStore");
            if (store == null) return null;
            if (!co.compSlots.SlotItem("data", store, true))
            {
                store.Destroy();
                return null;
            }
            return store;
        }

        /// <summary>A terminal met on a derelict or another crew's ship may still hold a lesson.</summary>
        private static void Seed(CondOwner store)
        {
            if (Dice.NextDouble() >= Plugin.DerelictChance.Value) return;
            List<Subject> pool = new List<Subject>();
            foreach (Subject s in Syllabus.All) if (s.Key != Syllabus.BuiltIn) pool.Add(s);
            Subject pick = pool[Dice.Next(pool.Count)];
            CondOwner file = DataHandler.GetCondOwner(Syllabus.FileStem + pick.Key);
            if (file != null && store.AddCO(file, false, true, true) != null) file.Destroy();
        }

        private static bool Seen(CondOwner co)
        {
            Dictionary<string, string> map;
            return co.mapGUIPropMaps != null && co.mapGUIPropMaps.TryGetValue(Key, out map) && map != null && map.ContainsKey("seen");
        }

        private static void Mark(CondOwner co)
        {
            if (Seen(co)) return;
            if (co.mapGUIPropMaps == null) co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            Dictionary<string, string> map;
            if (!co.mapGUIPropMaps.TryGetValue(Key, out map) || map == null) co.mapGUIPropMaps[Key] = map = new Dictionary<string, string>();
            map["seen"] = "1";
        }

        /// <summary>
        /// A data card is named and valued by what is on it. A new lesson card that came without its
        /// file (a kiosk may hand over just the card) gets it the first time it is seen.
        /// </summary>
        private static void Label(CondOwner card)
        {
            if (card == null || card.strCODef == null) return;
            Subject on = null;
            foreach (CondOwner file in card.GetCOs(true, files))
            {
                on = Syllabus.OfFile(file);
                if (on != null) break;
            }
            bool lessonCard = card.strCODef.StartsWith(Syllabus.CardStem, StringComparison.Ordinal);
            if (on == null && lessonCard && !Seen(card))
            {
                on = Syllabus.ByKey(card.strCODef.Substring(Syllabus.CardStem.Length));
                CondOwner store = Store(card);
                CondOwner file = on != null && store != null ? DataHandler.GetCondOwner(Syllabus.FileStem + on.Key) : null;
                if (file == null || store.AddCO(file, false, true, true) != null)
                {
                    if (file != null) file.Destroy();
                    on = null;
                }
            }
            if (lessonCard) Mark(card);
            if (!lessonCard && on == null) return;      // an ordinary card that never held a lesson

            JsonCondOwner plain;
            DataHandler.dictCOs.TryGetValue("ItmDataCard01", out plain);
            string name = on != null ? "Lesson Card: " + on.Name : (plain != null ? plain.strNameFriendly : "Renbao R014 Data Card");
            if (card.strNameFriendly != name) card.strNameFriendly = name;
            double blank = 31.0;
            if (plain != null && plain.aStartingConds != null)
                foreach (string c in plain.aStartingConds)
                    if (c != null && c.StartsWith("StatBasePrice=", StringComparison.Ordinal))
                        double.TryParse(c.Substring(c.LastIndexOf('x') + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out blank);
            double value = on != null ? Syllabus.Price(on) : blank;
            if (Math.Abs(card.GetCondAmount("StatBasePrice") - value) > 0.5) card.SetCondAmount("StatBasePrice", value);
        }

        internal static void Set(CondOwner co, string cond, bool on)
        {
            bool has = co.GetCondAmount(cond) > 0.0;
            if (on && !has) co.SetCondAmount(cond, 1.0);
            else if (!on && has) co.ZeroCondAmount(cond);
        }
    }

    /// <summary>
    /// Study sessions keep to their subject, NPCs choose what to learn, and terminal coursework
    /// wears people down faster than a textbook.
    /// </summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class Studying
    {
        private static readonly System.Random Dice = new System.Random();

        private static void Prefix(Interaction __instance, bool isCancelIa)
        {
            try
            {
                if (isCancelIa || !Plugin.Enabled.Value || !Syllabus.Made || __instance == null) return;
                string name = __instance.strName;
                if (name == null || !name.StartsWith("ACTStudySkill", StringComparison.Ordinal)) return;
                CondOwner student = __instance.objUs, material = __instance.objThem;
                if (student == null || material == null) return;

                if (name == "ACTStudySkill")
                {
                    // Free choice (how NPCs study): something this material teaches that they do not know yet.
                    List<Subject> open = new List<Subject>();
                    foreach (Subject s in Syllabus.All)
                        if (material.HasCond("IsStudyMaterial" + s.Key) && !Skilled(student, s.Key)) open.Add(s);
                    if (open.Count > 0) Choose(student, open[Dice.Next(open.Count)].Key);
                    return;
                }
                // A chosen subject ("Study Hacking").
                string key = name.Substring("ACTStudySkill".Length);
                if (Syllabus.ByKey(key) != null) Choose(student, key);
            }
            catch (Exception e) { Plugin.Once("Choosing a study subject failed", e); }
        }

        private static void Postfix(Interaction __instance, bool isCancelIa)
        {
            try
            {
                if (isCancelIa || !Plugin.Enabled.Value || !Syllabus.Made || __instance == null) return;
                string name = __instance.strName;
                if (name == null || !name.StartsWith("ACTStudySkill", StringComparison.Ordinal)) return;
                CondOwner student = __instance.objUs, material = __instance.objThem;
                if (student == null) return;

                // Each stage of study pays a fixed step, which comes to about 1.2% an hour. Top it up to the set rate.
                if (name.EndsWith("Allow", StringComparison.Ordinal))
                {
                    string subject = name.Substring("ACTStudySkill".Length, name.Length - "ACTStudySkill".Length - "Allow".Length);
                    if (Syllabus.ByKey(subject) != null && !student.HasCond("Skill" + subject))
                    {
                        double more = (Plugin.StudyRate.Value - StockRate) * StageHours;
                        if (more > 0.0) student.AddCondAmount("StatTraining" + subject, more);
                    }
                }

                // Each stage adds one to "studying"; keep it at one so stopping clears it.
                if (name.EndsWith("Allow", StringComparison.Ordinal))
                {
                    string key = name.Substring("ACTStudySkill".Length, name.Length - "ACTStudySkill".Length - "Allow".Length);
                    if (Syllabus.ByKey(key) != null && student.GetCondAmount("IsSkillStudying" + key) > 1.0)
                        student.SetCondAmount("IsSkillStudying" + key, 1.0);
                }

                // A block of coursework at a terminal: lonelier and emptier than a good book.
                if (name.StartsWith("ACTStudySkillCont", StringComparison.Ordinal) && material != null && material.HasCond("IsTerminal"))
                {
                    double wear = Plugin.TerminalWear.Value;
                    if (wear > 0.0)
                    {
                        student.AddCondAmount("StatMeaning", wear);
                        student.AddCondAmount("StatContact", wear);
                    }
                }
            }
            catch (Exception e) { Plugin.Once("Terminal study effects failed", e); }
        }

        private const double StageHours = 0.00834;       // one stage of study: 10 s to settle, 20 s of work
        private const double StockRate = 0.01 / StageHours;    // the stock step of 0.01 per stage, per hour

        private static void Choose(CondOwner student, string key)
        {
            foreach (Subject s in Syllabus.All)
                if (s.Key != key && student.GetCondAmount("IsSkillStudying" + s.Key) > 0.0) student.ZeroCondAmount("IsSkillStudying" + s.Key);
            student.SetCondAmount("IsSkillStudying" + key, 1.0);
        }

        private static bool Skilled(CondOwner co, string key)
        {
            CondTrigger ct;
            return DataHandler.dictCTs != null && DataHandler.dictCTs.TryGetValue("TIsSkilled" + key, out ct) && ct != null && ct.Triggered(co, null, false);
        }
    }
}
