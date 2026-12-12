// Busywork: something sensible to do when the work runs out.
// On a work shift with nothing on the task list, stock crew stand idle. With Busywork, an idle
// crew member on your ship picks up a standing duty instead, unless they would rather slack off:
//  - Exercise: anyone whose muscles are wasting in micro-g works out first, on a free treadmill or
//    FLEX trainer.
//  - Watch: one person sits a watch at a powered nav console. While someone is on watch, trouble
//    is noticed at once: a hull hit, a fire breaking out, or the ship losing air drops the game out
//    of fast-forward and the watchstander calls it out. With nobody on watch, things go as they do.
//  - Study: at a terminal or from a textbook aboard, on what the ship needs: first a skill nobody
//    aboard has, then anything else they lack. (Night School makes terminals teach; Take a Seat
//    puts them in a chair.)
// Upkeep needs nothing new: tick "Restore" for a crew member in the roster and the stock game has
// them maintain worn gear when they are idle.
using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Busywork
{
    [BepInPlugin(Guid, "Busywork", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.busywork";
        public const string Version = "0.2.5";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, Watch, Study, Exercise, RestMeals, RestPlan, Player, Naps, RestPlaces;
        internal static ConfigEntry<float> SlackChance, WatchHours, LeakRate, ExerciseHours, UpkeepRate;
        internal static ConfigEntry<int> RestBlock;
        private static readonly HashSet<string> Reported = new HashSet<string>();
        private float next;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "Idle crew on a work shift pick up a standing duty.");
            Watch = Config.Bind("Duties", "Watch", true, "One idle crew member sits a watch at a powered nav console, and trouble is noticed while they do.");
            Study = Config.Bind("Duties", "Study", true, "Idle crew study at a terminal or from a textbook aboard.");
            Exercise = Config.Bind("Duties", "Exercise", true, "Crew take their daily exercise on a free treadmill or FLEX trainer without being told.");
            ExerciseHours = Config.Bind("Duties", "ExerciseHours", 1f, new ConfigDescription(
                "Hours of exercise a day. The equipment recommends at least one, and one holds micro-g atrophy level.",
                new AcceptableValueRange<float>(0f, 4f)));
            RestMeals = Config.Bind("LongRest", "Meals", true, "During a long rest (fast-forward), crew eat and drink from the ship's own food and water as they get hungry and thirsty. The stock game has them eat nothing.");
            RestPlan = Config.Bind("LongRest", "Activities", true, "Plan each person's long rest by their roster, in short blocks, one thing at a time: daily exercise while a machine is free, then on work hours maintenance while the ship has damage, then study of what the ship needs. Asleep, nothing. Shown in each hour on the screen and paid out by time spent. Replaces the stock credit for every hour, sleep included, for anyone who was studying or exercising when the rest began.");
            Naps = Config.Bind("LongRest", "Naps", true, "Anyone with no sleep hours on the roster, your own character included, sleeps when tired: straight away in a rest of four hours or more if they have been up twelve hours, and whenever they pass sixteen. They sleep until rested, in a bed if there is one, and do nothing else meanwhile.");
            RestPlaces = Config.Bind("LongRest", "Places", true, "After a long rest, people are where their last activity left them: by a bed if they slept, at the terminal if they studied, at the machine if they exercised. Only ever somewhere pressurised aboard their own ship; after maintenance they stay where they were.");
            UpkeepRate = Config.Bind("LongRest", "UpkeepRate", 50f, new ConfigDescription(
                "Damage one crew member repairs in an hour of maintenance during a long rest. At 50, a badly worn ship (about 1,100 points, floors and walls included) takes around 22 crew-hours in all. The stock game's figure grows with the square of the rest's length.",
                new AcceptableValueRange<float>(1f, 500f)));
            if (Mathf.Approximately(UpkeepRate.Value, 80f) || Mathf.Approximately(UpkeepRate.Value, 30f)) UpkeepRate.Value = 50f;      // earlier test builds
            RestBlock = Config.Bind("LongRest", "BlockMinutes", 30, new ConfigDescription("Length of a block in the long-rest plan: 30 or 15 minutes.", new AcceptableValueList<int>(15, 30)));
            Player = Config.Bind("Duties", "Player", true, "Your own character picks up standing duties too while auto-task is on and they have had nothing to do for a couple of minutes, whatever the roster says. They never slack. In a long rest, a character with no work hours on the roster is planned as working eight hours a day.");
            SlackChance = Config.Bind("Duties", "SlackChance", 0.15f, new ConfigDescription(
                "Chance that an idle crew member can't be bothered and does their own thing instead. Rolled each time they run out of work.",
                new AcceptableValueRange<float>(0f, 1f)));
            WatchHours = Config.Bind("Watch", "Hours", 0.25f, new ConfigDescription(
                "Length of one stint on watch, in game hours. They take another if there is still nothing else to do.",
                new AcceptableValueRange<float>(0.05f, 4f)));
            LeakRate = Config.Bind("Watch", "LeakRate", 0.02f, new ConfigDescription(
                "Fraction of the ship's air lost per game minute that the watch calls out as a leak. 0.02 = 2% a minute. Cycling an airlock loses far less.",
                new AcceptableValueRange<float>(0.002f, 0.5f)));
            new Harmony(Guid).PatchAll();
            Log.LogInfo("Busywork " + Version + " loaded.");
        }

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            if (!Enabled.Value || !Duties.Made) return;
            try { Duties.Assign(); }
            catch (Exception e) { Once("Handing out duties failed", e); }
            try { Watchkeeping.Check(); }
            catch (Exception e) { Once("Keeping watch failed", e); }
            try { LongRest.AfterRest(); }
            catch (Exception e) { Once("Placing crew after the long rest failed", e); }
        }

        internal static void Once(string what, Exception e)
        {
            if (Reported.Add(what)) Log.LogError(what + ": " + e);
        }
    }

    internal static class Duties
    {
        internal const string WatchIa = "BWStandWatch";
        internal static bool Made;
        internal static readonly Dictionary<CondOwner, float> Idle = new Dictionary<CondOwner, float>();
        internal static readonly Dictionary<Ship, CondOwner> Watchers = new Dictionary<Ship, CondOwner>();
        private static readonly System.Random Dice = new System.Random();
        private static CondTrigger navs, materials, unused;

        internal static readonly string[] Subjects =
        {
            "Admin", "EngConstruction", "EngCivil", "EngCombat", "EngElectronic", "EngExcavation",
            "EngMechanical", "EngRobotics", "EngSoftware", "EngSpaceship", "Hacking",
        };

        private static T Copy<T>(T of) where T : class
        {
            return (T)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(of, null);
        }

        /// <summary>The watch itself: the stock nav check, sat for a whole stint.</summary>
        internal static void Make()
        {
            if (Made || DataHandler.dictInteractions == null) return;
            try
            {
                JsonInteraction check;
                if (!DataHandler.dictInteractions.TryGetValue("ACTNavStationCheck", out check) || check == null) return;
                JsonInteraction watch = Copy(check);
                watch.strName = WatchIa;
                watch.strTitle = "Stand Watch";
                watch.strDesc = "[us] [keeps] watch at [them].";
                watch.CTTestThem = "TIsNavStationNotOff";
                watch.LootCTsThem = null;
                watch.fDuration = Plugin.WatchHours.Value;
                DataHandler.dictInteractions[WatchIa] = watch;
                Made = true;
                Plugin.Log.LogInfo("Defined the watch.");
            }
            catch (Exception e) { Plugin.Once("Defining the watch failed", e); }
        }

        internal static bool Ours(CondOwner co)
        {
            CondOwner player = CrewSim.coPlayer;
            if (co == null || player == null || co == player || co.HasCond("IsPlayer") || !co.HasCond("IsHuman")) return false;
            if (co.ship == null || co.ship.strRegID == null || !player.OwnsShip(co.ship.strRegID)) return false;
            return co.Company != null && co.Company == player.Company;
        }

        private static bool Busy(CondOwner co)
        {
            return co.aQueue != null && co.aQueue.Count > 0;
        }

        /// <summary>A moment after the stock game finds them nothing to do (it may still find them upkeep), give them a duty.</summary>
        private static double playerIdleSince = -1.0;

        /// <summary>Your own character on auto-task: after two game minutes with nothing queued, a duty. No roster needed.</summary>
        private static void PlayerTick()
        {
            CondOwner p = CrewSim.coPlayer;
            bool free = Plugin.Player.Value && p != null && !p.bDestroyed && p.bAlive && !p.HasCond("IsAIManual") && !p.HasCond("IsInCombat")
                && !Busy(p) && !LongRest.Active() && p.ship != null && p.ship.strRegID != null && p.OwnsShip(p.ship.strRegID);
            if (!free) { playerIdleSince = -1.0; return; }
            double epoch = StarSystem.fEpoch;
            if (playerIdleSince < 0.0 || epoch < playerIdleSince) { playerIdleSince = epoch; return; }
            if (epoch - playerIdleSince < 120.0) return;
            playerIdleSince = -1.0;
            if (Plugin.Exercise.Value && Exercised.Today(p) < Plugin.ExerciseHours.Value && TryExercise(p)) return;
            if (Plugin.Watch.Value && TryWatch(p)) return;
            if (Plugin.Study.Value) TryStudy(p);
        }

        internal static void Assign()
        {
            try { PlayerTick(); }
            catch (Exception e) { Plugin.Once("Finding the player something to do failed", e); }
            float now = Time.unscaledTime;
            foreach (CondOwner co in new List<CondOwner>(Idle.Keys))
            {
                if (now - Idle[co] < 1.5f) continue;
                Idle.Remove(co);
                if (co == null || co.bDestroyed || !Ours(co) || Busy(co) || !co.HasCond("IsShiftWork")) continue;
                if (Dice.NextDouble() < Plugin.SlackChance.Value) continue;          // not today
                if (Plugin.Exercise.Value && Exercised.Today(co) < Plugin.ExerciseHours.Value && TryExercise(co)) continue;
                if (Plugin.Watch.Value && TryWatch(co)) continue;
                if (Plugin.Study.Value) TryStudy(co);
            }
        }

        private static bool Queue(CondOwner co, CondOwner target, string name)
        {
            Interaction ia = DataHandler.GetInteraction(name, null, false);
            if (ia == null) return false;
            ia.objUs = co;
            ia.objThem = target;
            if (!ia.Triggered(co, target, false, false, true, false, null)) return false;
            return co.QueueInteraction(target, ia, false, false);
        }

        internal static bool OnWatch(CondOwner co)
        {
            if (co == null || co.bDestroyed) return false;
            Interaction now = co.GetInteractionCurrent();
            if (now != null && now.strName == WatchIa) return true;
            if (co.aQueue != null) foreach (Interaction q in co.aQueue) if (q != null && q.strName == WatchIa) return true;
            return false;
        }

        private static bool TryWatch(CondOwner co)
        {
            Ship ship = co.ship;
            CondOwner watcher;
            if (Watchers.TryGetValue(ship, out watcher) && watcher != co && OnWatch(watcher) && watcher.ship == ship) return false;
            if (navs == null) navs = new CondTrigger("BwNavs", new[] { "IsNavStation", "IsInstalled" }, new[] { "IsOff" }, null, null);
            foreach (CondOwner nav in ship.GetCOs(navs, true, false, false))
            {
                if (nav == null) continue;
                if (Queue(co, nav, WatchIa))
                {
                    Watchers[ship] = co;
                    return true;
                }
            }
            return false;
        }

        private static CondTrigger gear;

        /// <summary>The game's own workout, on the nearest free treadmill or FLEX trainer.</summary>
        private static bool TryExercise(CondOwner co)
        {
            if (gear == null) gear = DataHandler.GetCondTrigger("TIsExerciseGearInstalledOnNotActiveNotReserved");
            if (gear == null) return false;
            CondOwner best = null;
            float bestD = float.MaxValue;
            foreach (CondOwner g in co.ship.GetCOs(gear, true, false, false))
            {
                if (g == null) continue;
                float d = co.tf != null && g.tf != null ? Vector2.Distance(co.tf.position, g.tf.position) : 0f;
                if (d < bestD) { bestD = d; best = g; }
            }
            return best != null && Queue(co, best, "ACTExcerciseSimpleAIReserve");
        }

        internal static bool Skilled(CondOwner co, string key)
        {
            CondTrigger ct;
            return DataHandler.dictCTs != null && DataHandler.dictCTs.TryGetValue("TIsSkilled" + key, out ct) && ct != null && ct.Triggered(co, null, false);
        }

        /// <summary>Held by someone else (in a pocket or a bag): not theirs to study from.</summary>
        internal static bool HeldByOther(CondOwner item, CondOwner co)
        {
            for (CondOwner p = item.objCOParent; p != null; p = p.objCOParent)
                if (p.HasCond("IsHuman")) return p != co;
            return false;
        }

        /// <summary>The subject that makes most sense for them, with somewhere aboard to study it; null if none.</summary>
        internal static string Choose(CondOwner co, out CondOwner material)
        {
            material = null;
            Ship ship = co.ship;
            if (ship == null) return null;
            List<string> lacking = new List<string>();
            foreach (string s in Subjects) if (!Skilled(co, s)) lacking.Add(s);
            if (lacking.Count == 0) return null;
            List<CondOwner> crew = new List<CondOwner>();
            foreach (CondOwner p in ship.GetPeople(false)) if (p != null && p.Company == co.Company) crew.Add(p);
            List<string> gaps = new List<string>();
            foreach (string s in lacking)
            {
                bool someone = false;
                foreach (CondOwner p in crew) if (p != co && Skilled(p, s)) { someone = true; break; }
                if (!someone) gaps.Add(s);
            }
            if (materials == null) materials = new CondTrigger("BwStudy", new[] { "IsStudyMaterial" }, null, null, null);
            List<CondOwner> found = ship.GetCOs(materials, true, false, false);
            foreach (List<string> pool in new[] { gaps, lacking })
            {
                List<string> order = new List<string>(pool);
                for (int i = order.Count - 1; i > 0; i--) { int j = Dice.Next(i + 1); string t = order[i]; order[i] = order[j]; order[j] = t; }
                foreach (string s in order)
                    foreach (CondOwner m in found)
                        if (m != null && m.HasCond("IsStudyMaterial" + s) && !HeldByOther(m, co)) { material = m; return s; }
            }
            return null;
        }

        private static void TryStudy(CondOwner co)
        {
            Ship ship = co.ship;
            List<string> lacking = new List<string>();
            foreach (string s in Subjects) if (!Skilled(co, s)) lacking.Add(s);
            if (lacking.Count == 0) return;

            // What the ship needs first: a skill nobody of ours aboard has.
            List<CondOwner> crew = new List<CondOwner>();
            foreach (CondOwner p in ship.GetPeople(false)) if (p != null && p.Company == co.Company) crew.Add(p);
            List<string> gaps = new List<string>();
            foreach (string s in lacking)
            {
                bool someone = false;
                foreach (CondOwner p in crew) if (p != co && Skilled(p, s)) { someone = true; break; }
                if (!someone) gaps.Add(s);
            }

            if (materials == null) materials = new CondTrigger("BwStudy", new[] { "IsStudyMaterial" }, null, null, null);
            if (unused == null) unused = DataHandler.GetCondTrigger("TIsStudyMaterialUnused");
            List<CondOwner> found = ship.GetCOs(materials, true, false, false);
            foreach (List<string> pool in new[] { gaps, lacking })
            {
                List<string> order = new List<string>(pool);
                for (int i = order.Count - 1; i > 0; i--) { int j = Dice.Next(i + 1); string t = order[i]; order[i] = order[j]; order[j] = t; }
                foreach (string s in order)
                {
                    CondOwner best = null;
                    float bestD = float.MaxValue;
                    foreach (CondOwner m in found)
                    {
                        if (m == null || !m.HasCond("IsStudyMaterial" + s) || HeldByOther(m, co)) continue;
                        if (unused != null && !unused.Triggered(m, null, false)) continue;
                        float d = co.tf != null && m.tf != null ? Vector2.Distance(co.tf.position, m.tf.position) : 0f;
                        if (d < bestD) { bestD = d; best = m; }
                    }
                    if (best != null && Queue(co, best, "ACTStudySkill" + s)) return;
                }
            }
        }
    }

    /// <summary>How long each person has exercised today, counted from the game's own workout blocks.</summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class Exercised
    {
        private const double BlockHours = 0.0027;
        private static readonly Dictionary<CondOwner, KeyValuePair<long, double>> Log = new Dictionary<CondOwner, KeyValuePair<long, double>>();

        private static long Day() { return (long)Math.Floor(StarSystem.fEpoch / 86400.0); }

        internal static double Today(CondOwner co)
        {
            KeyValuePair<long, double> e;
            return co != null && Log.TryGetValue(co, out e) && e.Key == Day() ? e.Value : 0.0;
        }

        private static void Postfix(Interaction __instance, bool isCancelIa)
        {
            try
            {
                if (isCancelIa || __instance == null || __instance.objUs == null) return;
                string n = __instance.strName;
                if (n == null || !n.StartsWith("ACTExcercise", StringComparison.Ordinal) || n.IndexOf("Do", StringComparison.Ordinal) < 0) return;
                Log[__instance.objUs] = new KeyValuePair<long, double>(Day(), Today(__instance.objUs) + BlockHours);
            }
            catch (Exception e) { Plugin.Once("Counting exercise failed", e); }
        }
    }

    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    internal static class DataRead
    {
        private static void Postfix() { Duties.Make(); }
    }

    /// <summary>The stock game has found someone nothing to do on their work shift.</summary>
    [HarmonyPatch(typeof(WorkManager), "IdleAdd")]
    internal static class IdleNoted
    {
        private static void Postfix(CondOwner co)
        {
            if (co != null && Plugin.Enabled.Value && !Duties.Idle.ContainsKey(co)) Duties.Idle[co] = Time.unscaledTime;
        }
    }

    /// <summary>Hits on a ship with someone on watch are called out at once.</summary>
    [HarmonyPatch(typeof(Ostranauts.Ships.DamageSystem), "DamageRayRandom")]
    internal static class HullHit
    {
        private static readonly System.Reflection.FieldInfo ShipField = AccessTools.Field(typeof(Ostranauts.Ships.DamageSystem), "_ship");

        private static void Postfix(Ostranauts.Ships.DamageSystem __instance)
        {
            try
            {
                Ship ship = ShipField != null ? ShipField.GetValue(__instance) as Ship : null;
                if (ship != null) Watchkeeping.Raise(ship, "the hull has been hit");
            }
            catch (Exception e) { Plugin.Once("Calling out a hit failed", e); }
        }
    }

    /// <summary>The watch's damage-control eye: fires and falling air.</summary>
    internal static class Watchkeeping
    {
        private class Seen { public int Fires; public double Air, Epoch; }
        private static readonly Dictionary<Ship, float> Quiet = new Dictionary<Ship, float>();
        private static readonly Dictionary<Ship, Seen> Last = new Dictionary<Ship, Seen>();
        private static CondTrigger fires;

        internal static CondOwner Watcher(Ship ship)
        {
            CondOwner w;
            if (ship == null || !Duties.Watchers.TryGetValue(ship, out w) || w == null) return null;
            return Duties.OnWatch(w) && w.ship == ship ? w : null;
        }

        internal static void Raise(Ship ship, string what)
        {
            CondOwner w = Watcher(ship);
            if (w == null || !Plugin.Enabled.Value || !Plugin.Watch.Value) return;
            float until;
            if (Quiet.TryGetValue(ship, out until) && Time.unscaledTime < until) return;     // one call-out at a time
            Quiet[ship] = Time.unscaledTime + 20f;
            CrewSim.ResetTimeScale();
            w.LogMessage(w.strNameFriendly + " on watch: " + what + ".", "Bad", w.strID, null);
        }

        internal static void Check()
        {
            if (!Plugin.Watch.Value) return;
            if (fires == null) fires = DataHandler.GetCondTrigger("TIsFireNotExtinguished");
            foreach (Ship ship in new List<Ship>(Duties.Watchers.Keys))
            {
                if (ship == null || ship.bDestroyed) { Duties.Watchers.Remove(ship); Last.Remove(ship); continue; }
                if (Watcher(ship) == null) { Last.Remove(ship); continue; }
                int burning = fires != null ? ship.GetCOs(fires, true, false, false).Count : 0;
                double air = 0.0;
                if (ship.aRooms != null)
                    foreach (Room r in ship.aRooms)
                    {
                        if (r == null || r.Void || r.CO == null || r.CO.GasContainer == null || r.CO.GasContainer.mapGasMols1 == null) continue;
                        double n;
                        if (r.CO.GasContainer.mapGasMols1.TryGetValue("StatGasMolTotal", out n) && n > 0.0) air += n;
                    }
                double epoch = StarSystem.fEpoch;
                Seen seen;
                if (Last.TryGetValue(ship, out seen))
                {
                    if (burning > seen.Fires) Raise(ship, "fire aboard");
                    double minutes = (epoch - seen.Epoch) / 60.0;
                    if (seen.Air > 1.0 && minutes > 0.0 && (seen.Air - air) / seen.Air / minutes > Plugin.LeakRate.Value)
                        Raise(ship, "we are losing air");
                }
                Last[ship] = new Seen { Fires = burning, Air = air, Epoch = epoch };
            }
        }
    }
}

namespace Busywork
{
    /// <summary>
    /// Long rests (fast-forward). The game catches up everyone's needs over the skipped hours in one
    /// go, but the only things anyone does in that time are sleep, study and exercise, and those only
    /// if they were already at it when the rest began, and then for every hour of it. Nobody eats or
    /// drinks. Here each person's hours are planned in short blocks by their roster: on work hours
    /// they exercise (up to an hour a day, if their muscles are wasting and a machine is free) and
    /// study what the ship needs; on free hours they may exercise; asleep, nothing. The plan shows
    /// in each hour on the screen and is paid out by the time actually spent. And once their needs
    /// have caught up, they eat and drink from the ship's stores.
    /// </summary>
    internal static class LongRest
    {
        internal class Plan
        {
            public string Subject;                 // what they study, or null
            public string Gear;                    // "Treadmill" / "StrengthTrainer", or null
            public int StudyBlocks, ExerciseBlocks, UpkeepBlocks, NapHours;
            public bool Bed;
            public readonly HashSet<int> Booked = new HashSet<int>();     // exercise slots, hour * 8 + block
            public string[] Hours;
        }

        internal static readonly Dictionary<CondOwner, Plan> Plans = new Dictionary<CondOwner, Plan>();
        private static CondTrigger hungry, thirsty, food, water, gear;
        private static readonly System.Reflection.MethodInfo ActiveGetter = AccessTools.PropertyGetter(typeof(GUIFFWD), "Active");
        private static readonly System.Reflection.MethodInfo Scaled = AccessTools.Method(typeof(Interaction), "ApplyLootCT");
        private static readonly System.Reflection.FieldInfo HourCells = AccessTools.Field(typeof(GUIFFWDRow), "aHours");

        internal static bool Active()
        {
            try { return ActiveGetter != null && (bool)ActiveGetter.Invoke(null, null); }
            catch { return false; }
        }

        internal static bool Ours(CondOwner co)
        {
            CondOwner player = CrewSim.coPlayer;
            if (co == null || player == null || !co.HasCond("IsHuman") || co.HasCond("IsDead")) return false;
            if (co.ship == null || co.ship.strRegID == null || !player.OwnsShip(co.ship.strRegID)) return false;
            return co == player || (co.Company != null && co.Company == player.Company);
        }

        private static int BlocksPerHour() { return Plugin.RestBlock.Value <= 15 ? 4 : 2; }

        /// <summary>The same answer every time for the same person, hour and block, so the plan does not flicker as the slider moves.</summary>
        private static bool Slacks(CondOwner co, int hour, int block)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in co.strID ?? "") h = h * 31 + c;
                h = h * 31 + hour * 8 + block;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0x7fffffff) % 1000 < (int)(Plugin.SlackChance.Value * 1000f);
            }
        }

        /// <summary>Works out what this person does in each hour of a rest this long.</summary>
        internal static double RepairPerHour { get { return Plugin.UpkeepRate.Value; } }
        internal static readonly Dictionary<Ship, double> UpkeepDone = new Dictionary<Ship, double>();     // hours, awaiting payout
        private static CondTrigger damaged, beds;

        /// <summary>Installed parts that are worn, worst first.</summary>
        private static List<CondOwner> Worn(Ship ship)
        {
            if (damaged == null) damaged = new CondTrigger("BwDamaged", new[] { "StatDamage", "IsInstalled" }, null, null, null);
            List<CondOwner> worn = new List<CondOwner>();
            foreach (CondOwner part in ship.GetCOs(damaged, true, false, true))
                if (part != null && !part.GetIsLikeNew() && part.GetCondAmount("StatDamage") > 0.0) worn.Add(part);
            worn.Sort((a, b) => a.GetDamageState().CompareTo(b.GetDamageState()));
            return worn;
        }

        /// <summary>Damage on the ship that maintenance would go to.</summary>
        private static double Damage(Ship ship)
        {
            double total = 0.0;
            foreach (CondOwner part in Worn(ship)) total += part.GetCondAmount("StatDamage");
            return total;
        }

        /// <summary>The long rest's repairs: what the planned maintenance hours cover, and no more.</summary>
        internal static string Repair(Ship ship)
        {
            double hours;
            UpkeepDone.TryGetValue(ship, out hours);
            UpkeepDone.Remove(ship);
            double budget = hours * RepairPerHour, spent = 0.0;
            int parts = 0;
            if (budget > 0.0)
                foreach (CondOwner part in Worn(ship))
                {
                    if (budget <= 0.0) break;
                    double d = part.GetCondAmount("StatDamage");
                    double fix = Math.Min(d, budget);
                    if (fix >= d) part.ZeroCondAmount("StatDamage"); else part.AddCondAmount("StatDamage", -fix);
                    budget -= fix; spent += fix; parts++;
                    if (part.Item != null) part.Item.VisualizeOverlays(false);
                }
            if (parts == 0) return "No repairs done.";
            return "Repaired " + spent.ToString("0.#") + " damage on " + parts + " parts in " + hours.ToString("0.#") + " hours of maintenance.";
        }

        internal static Plan Make(CondOwner co, int hours, string already)
        {
            Plans.Remove(co);
            if (!Plugin.RestPlan.Value || !Ours(co) || co.Company == null || hours <= 0) return null;
            Plan plan = new Plan { Hours = new string[hours] };
            int per = BlocksPerHour(), minutes = 60 / per;

            if (Plugin.Study.Value)
            {
                // What they were already studying, if anything; otherwise what the ship needs.
                if (already != null && !Duties.Skilled(co, already)) plan.Subject = already;
                else { CondOwner material; plan.Subject = Duties.Choose(co, out material); }
            }
            int machines = 0;
            if (Plugin.Exercise.Value && Plugin.ExerciseHours.Value > 0f)
            {
                if (gear == null) gear = new CondTrigger("BwGear", new[] { "IsExerciseGear", "IsInstalled" }, new[] { "IsDamaged" }, null, null);
                foreach (CondOwner g in co.ship.GetCOs(gear, true, false, false))
                {
                    if (g == null || g.strCODef == null) continue;
                    machines++;
                    if (plan.Gear == null) plan.Gear = g.strCODef.IndexOf("Treadmill", StringComparison.Ordinal) >= 0 ? "Treadmill" : "StrengthTrainer";
                }
            }
            int exerciseQuota = Mathf.RoundToInt(Plugin.ExerciseHours.Value * per);
            // Repairs still to be covered once the others' planned maintenance is counted.
            double repairs = Damage(co.ship);
            foreach (KeyValuePair<CondOwner, Plan> other in Plans)
                if (other.Key != null && other.Key.ship == co.ship) repairs -= other.Value.UpkeepBlocks * RepairPerHour / per;

            int now = StarSystem.nUTCHour;
            // Your own character with no work hours on the roster: their first eight waking hours a day count as work.
            bool noRoster = false;
            if (co == CrewSim.coPlayer && Plugin.Player.Value)
            {
                noRoster = true;
                for (int h = 0; h < 24; h++)
                {
                    JsonShift js = co.Company.GetShift(h, co);
                    if (js != null && js.nID == 2) { noRoster = false; break; }
                }
            }
            int workedToday = 0;
            // Naps, for anyone the roster gives no sleep: hours awake run up by one an hour and sleep takes them off.
            bool naps = Plugin.Naps.Value, napping = false;
            if (naps)
                for (int h = 0; h < 24; h++)
                {
                    JsonShift js = co.Company.GetShift(h, co);
                    if (js != null && js.nID == 1) { naps = false; break; }
                }
            double awake = co.GetCondAmount("StatSleep");
            if (naps)
            {
                if (beds == null) beds = new CondTrigger("BwBeds", new[] { "IsInstalled" }, new[] { "IsDamaged" }, null, null);
                foreach (CondOwner b in co.ship.GetCOs(beds, true, false, false))
                    if (b != null && b.strCODef != null && b.strCODef.IndexOf("Bed", StringComparison.Ordinal) >= 0) { plan.Bed = true; break; }
            }
            double perNap = plan.Bed ? 3.75 : 3.5;
            int exerciseToday = 0, day = -1;
            for (int h = 0; h < hours; h++)
            {
                if (h / 24 != day) { day = h / 24; exerciseToday = 0; workedToday = 0; }
                if (naps)
                {
                    if (!napping && ((h == 0 && hours >= 4 && awake >= 12.0) || awake >= 16.0)) napping = true;
                    if (napping)
                    {
                        awake -= perNap;
                        plan.NapHours++;
                        plan.Hours[h] = "Sleep";
                        if (awake <= 0.0) { awake = 0.0; napping = false; }
                        continue;
                    }
                    awake += 1.0;
                }
                JsonShift shift = co.Company.GetShift((now + h) % 24, co);
                int kind = shift != null ? shift.nID : 0;          // 0 free, 1 sleep, 2 work
                if (kind == 1) continue;
                if (noRoster && kind == 0 && workedToday < 8) { kind = 2; workedToday++; }
                int study = 0, exercise = 0, upkeep = 0;
                for (int b = 0; b < per; b++)
                {
                    int slot = h * 8 + b;
                    if (plan.Gear != null && exerciseToday < exerciseQuota)
                    {
                        int taken = 0;
                        foreach (KeyValuePair<CondOwner, Plan> other in Plans)
                            if (other.Key != null && other.Key.ship == co.ship && other.Value.Booked.Contains(slot)) taken++;
                        if (taken < machines)
                        {
                            plan.Booked.Add(slot);
                            exercise++; exerciseToday++;
                            continue;
                        }
                    }
                    if (kind != 2 || (co != CrewSim.coPlayer && Slacks(co, h, b))) continue;
                    if (repairs > 0.0) { upkeep++; repairs -= RepairPerHour / per; }
                    else if (plan.Subject != null) study++;
                }
                plan.StudyBlocks += study;
                plan.UpkeepBlocks += upkeep;
                plan.ExerciseBlocks += exercise;
                string text = "";
                if (exercise > 0) text = "Exercise " + exercise * minutes + "m";
                if (upkeep > 0) text += (text.Length > 0 ? ", " : "") + "Upkeep " + upkeep * minutes + "m";
                if (study > 0) text += (text.Length > 0 ? ", " : "") + "Study " + study * minutes + "m";
                plan.Hours[h] = text.Length > 0 ? text : null;
            }
            if (plan.StudyBlocks == 0 && plan.ExerciseBlocks == 0 && plan.UpkeepBlocks == 0 && plan.NapHours == 0) return null;
            Plans[co] = plan;
            return plan;
        }

        /// <summary>Writes the plan into the row's hour cells, under the shift.</summary>
        internal static void Show(GUIFFWDRow row, Plan plan)
        {
            if (plan == null || HourCells == null) return;
            Array cells = HourCells.GetValue(row) as Array;
            if (cells == null) return;
            for (int h = 0; h < plan.Hours.Length && h < cells.Length; h++)
            {
                if (plan.Hours[h] == null) continue;
                object cell = cells.GetValue(h);
                if (cell == null) continue;
                System.Reflection.PropertyInfo text = cell.GetType().GetProperty("text");
                if (text == null) continue;
                string had = text.GetValue(cell, null) as string ?? "";
                string mine = "<i>" + plan.Hours[h] + "</i>";
                // The cell reads "Idle" under the shift when the game has nothing for the hour: that is where the plan goes.
                text.SetValue(cell, had.IndexOf("<i>Idle</i>", StringComparison.Ordinal) >= 0 ? had.Replace("<i>Idle</i>", mine) : had.TrimEnd('\n') + "\n" + mine + "\n", null);
            }
        }

        /// <summary>The rest has run: pay out the plan by the time spent. Returns a line for the report.</summary>
        internal static string PayOut(CondOwner co)
        {
            Plan plan;
            if (co == null || !Plans.TryGetValue(co, out plan)) return null;
            Plans.Remove(co);
            for (int h = plan.Hours.Length - 1; h >= 0; h--)
            {
                string did = plan.Hours[h];
                if (did == null) continue;
                // The last thing listed in the last planned hour.
                LastDid[co] = did.StartsWith("Sleep", StringComparison.Ordinal) ? "Sleep"
                    : did.IndexOf("Study", StringComparison.Ordinal) >= 0 ? (plan.Subject ?? "Upkeep")
                    : did.IndexOf("Upkeep", StringComparison.Ordinal) >= 0 ? "Upkeep" : "Exercise";
                break;
            }
            if (Scaled == null || !co.bAlive) return null;
            if (plan.UpkeepBlocks > 0 && co.ship != null)
            {
                double h;
                UpkeepDone.TryGetValue(co.ship, out h);
                UpkeepDone[co.ship] = h + plan.UpkeepBlocks / (double)BlocksPerHour();
            }
            float per = BlocksPerHour();
            List<string> done = new List<string>();
            if (plan.NapHours > 0)
            {
                // The game has already counted these hours as time awake; take that back along with what the sleep restores.
                double off = Math.Min(co.GetCondAmount("StatSleep"), plan.NapHours * ((plan.Bed ? 3.75 : 3.5) + 1.0));
                if (off > 0.0) co.AddCondAmount("StatSleep", -off);
                if (plan.Bed) Pay(co, "Tick1HourSleepComfortably", plan.NapHours);
                done.Add(plan.NapHours + "h Sleep");
            }
            if (plan.UpkeepBlocks > 0) done.Add(Hours(plan.UpkeepBlocks / per) + " Maintenance");
            if (plan.ExerciseBlocks > 0 && plan.Gear != null && Pay(co, "Tick1HourExercise" + plan.Gear, plan.ExerciseBlocks / per))
            {
                // The game's hourly figure takes off about half what an hour of real exercise does; make up the difference.
                double atrophy = co.GetCondAmount("StatAtrophy");
                double more = Math.Min(atrophy, (LiveAtrophyPerHour - 1.188) * plan.ExerciseBlocks / per);
                if (more > 0.0) co.AddCondAmount("StatAtrophy", -more);
            }
            if (plan.ExerciseBlocks > 0 && plan.Gear != null)
                done.Add(Hours(plan.ExerciseBlocks / per) + (plan.Gear == "Treadmill" ? " Fitness Training" : " Strength Training"));
            if (plan.StudyBlocks > 0 && plan.Subject != null)
            {
                Interaction ia = DataHandler.GetInteraction("Tick1HourStudy" + plan.Subject, null, false);
                if (Pay(co, "Tick1HourStudy" + plan.Subject, plan.StudyBlocks / per))
                    done.Add(Hours(plan.StudyBlocks / per) + " " + (ia != null ? ia.strTitle : "Study"));
            }
            return done.Count > 0 ? string.Join(", ", done.ToArray()) : null;
        }

        // ---- where people are afterwards ----
        private static readonly Dictionary<CondOwner, string> LastDid = new Dictionary<CondOwner, string>();
        private static bool wasActive;
        private static CondTrigger fittings;

        /// <summary>Once the rest is over, put each person where their last activity left them.</summary>
        internal static void AfterRest()
        {
            bool active = Active();
            if (active) { wasActive = true; return; }
            if (!wasActive) return;
            wasActive = false;
            Dictionary<CondOwner, string> last = new Dictionary<CondOwner, string>(LastDid);
            LastDid.Clear();
            if (!Plugin.RestPlaces.Value) return;
            HashSet<CondOwner> taken = new HashSet<CondOwner>();
            foreach (KeyValuePair<CondOwner, string> kv in last)
            {
                CondOwner co = kv.Key;
                if (co == null || co.bDestroyed || !co.bAlive || co.tf == null || co.ship == null || Busy(co)) continue;
                CondOwner spot = Spot(co, kv.Value, taken);
                if (spot == null) continue;
                Vector2 use = spot.GetPos("use", false);
                if (!Breathable(co.ship, use)) continue;
                taken.Add(spot);
                Vector3 pos = co.tf.position;
                co.tf.position = new Vector3(use.x, use.y, pos.z);
                Pathfinder pf = co.Pathfinder;
                if (pf != null)
                {
                    pf.ReacquireTILCurrent();
                    pf.tilDest = null;
                    pf.UpdateManual();
                }
            }
        }

        private static bool Busy(CondOwner co) { return co.aQueue != null && co.aQueue.Count > 0; }

        /// <summary>A pressurised room aboard: never a spot in vacuum or thin air.</summary>
        private static bool Breathable(Ship ship, Vector2 at)
        {
            Room room = ship.GetRoomAtWorldCoords1(at, false);
            return room != null && !room.Void && room.CO != null && room.CO.GetCondAmount("StatGasPressure") >= 50.0;
        }

        /// <summary>The fitting their last activity used, if it is installed, in one piece and not taken. Nothing for maintenance.</summary>
        private static CondOwner Spot(CondOwner co, string did, HashSet<CondOwner> taken)
        {
            if (did == null || did == "Upkeep") return null;
            if (fittings == null) fittings = new CondTrigger("BwFittings", new[] { "IsInstalled" }, new[] { "IsDamaged" }, null, null);
            CondOwner best = null;
            float bestD = float.MaxValue;
            foreach (CondOwner f in co.ship.GetCOs(fittings, true, false, false))
            {
                if (f == null || f.tf == null || f.strCODef == null || taken.Contains(f)) continue;
                bool fits;
                if (did == "Sleep") fits = f.strCODef.IndexOf("Bed", StringComparison.Ordinal) >= 0;
                else if (did == "Exercise") fits = f.HasCond("IsExerciseGear");
                else fits = f.HasCond("IsStudyMaterial" + did);          // a subject
                if (!fits) continue;
                float d = Vector2.Distance(co.tf.position, f.tf.position);
                if (d < bestD) { bestD = d; best = f; }
            }
            return best;
        }

        private const double LiveAtrophyPerHour = 2.44;     // 0.0066 a block, 370 blocks an hour

        private static string Hours(float h) { return h.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "h"; }

        /// <summary>The game's own hourly effect for this activity, scaled to the hours spent.</summary>
        private static bool Pay(CondOwner co, string hourly, float hours)
        {
            Interaction ia = DataHandler.GetInteraction(hourly, null, false);
            if (ia == null || ia.LootCTsUs == null) return false;
            ia.objUs = co;
            ia.objThem = co;
            Scaled.Invoke(ia, new object[] { ia.LootCTsUs, null, co, co, hours });
            return true;
        }

        /// <summary>Their needs have just caught up with the hours skipped: they eat and drink as they would have.</summary>
        internal static void Feed(CondOwner co)
        {
            if (!Plugin.RestMeals.Value || !Ours(co) || co.ship == null) return;
            if (hungry == null) hungry = DataHandler.GetCondTrigger("TCanEatHungry");
            if (thirsty == null) thirsty = DataHandler.GetCondTrigger("TCanDrinkThirsty");
            if (food == null) food = DataHandler.GetCondTrigger("TIsFood");
            if (water == null) water = DataHandler.GetCondTrigger("TIsWater");
            int meals = Consume(co, hungry, food, true);
            int drinks = Consume(co, thirsty, water, false);
            if (meals > 0 || drinks > 0)
                Plugin.Log.LogInfo(co.strNameFriendly + " had " + meals + " meal(s) and " + drinks + " drink(s) during the long rest.");
        }

        private static int Consume(CondOwner co, CondTrigger need, CondTrigger what, bool eating)
        {
            if (need == null || what == null) return 0;
            // Satiety from earlier meals would have worn off over the hours skipped: only the last one counts.
            double satiety = co.GetCondAmount("StatSatiety");
            int had = 0;
            for (int guard = 0; guard < 40 && need.Triggered(co, null, false); guard++)
            {
                CondOwner item = Pick(co, what, eating);
                if (item == null) break;
                string ia = !eating ? "SeekDrinkAllowWater" : (item.HasCond("IsFoodPrepared") ? "SeekFoodAllowDirectPrepared" : "SeekFoodAllowDirect");
                Interaction act = DataHandler.GetInteraction(ia, null, false);
                if (act == null) break;
                act.objUs = item;
                act.objThem = co;
                string want = eating ? "StatFood" : "StatHydration";
                double before = co.GetCondAmount("StatSatiety"), needBefore = co.GetCondAmount(want);
                act.ApplyEffects(null, false);
                had++;
                if (eating) co.SetCondAmount("StatSatiety", satiety + Math.Max(0.0, co.GetCondAmount("StatSatiety") - before));
                if (co.GetCondAmount(want) >= needBefore) break;          // it did them no good: stop rather than loop
            }
            return had;
        }

        /// <summary>What they would reach for: provisions from the fridge, then other ready meals, then packaged food; any water.</summary>
        private static CondOwner Pick(CondOwner co, CondTrigger what, bool eating)
        {
            CondOwner best = null;
            int bestRank = int.MaxValue;
            foreach (CondOwner item in co.ship.GetCOs(what, true, false, true))
            {
                if (item == null || item.bDestroyed || Duties.HeldByOther(item, co)) continue;
                if (item.strNameFriendly != null && item.strNameFriendly.IndexOf("(Spoiled)", StringComparison.Ordinal) >= 0) continue;
                int rank = 3;
                if (eating)
                {
                    bool fridge = item.objCOParent != null && item.objCOParent.HasCond("IsFridge01");
                    if (item.HasCond("IsFoodPrepared")) rank = fridge ? 0 : 1;
                    else rank = fridge ? 1 : 2;
                }
                if (rank < bestRank) { bestRank = rank; best = item; }
            }
            return best;
        }
    }

    /// <summary>
    /// While the screen works out a row, the marks of a session in progress are set aside, so the
    /// stock game does not credit study or exercise for every hour of the rest; the plan does it by
    /// the roster instead. The marks are put back straight after.
    /// </summary>
    [HarmonyPatch(typeof(GUIFFWDRow), "SetCrew")]
    internal static class RestPlanned
    {
        private static readonly string[] Workouts = { "IsExercisingCardio", "IsExercisingCardioHot", "IsExercisingStrength", "IsExercisingStrengthHot" };

        private static void Prefix(CondOwner co, out List<KeyValuePair<string, double>> __state)
        {
            __state = null;
            try
            {
                if (!Plugin.Enabled.Value || !Plugin.RestPlan.Value || !LongRest.Ours(co)) return;
                __state = new List<KeyValuePair<string, double>>();
                List<string> marks = new List<string>(Workouts);
                foreach (string s in Duties.Subjects) marks.Add("IsSkillStudying" + s);
                foreach (string m in marks)
                {
                    double had = co.GetCondAmount(m);
                    if (had <= 0.0) continue;
                    __state.Add(new KeyValuePair<string, double>(m, had));
                    co.ZeroCondAmount(m);
                }
            }
            catch (Exception e) { Plugin.Once("Setting aside sessions for the long rest failed", e); }
        }

        private static void Postfix(GUIFFWDRow __instance, CondOwner co, int nHours, List<KeyValuePair<string, double>> __state)
        {
            string already = null;
            try
            {
                if (__state != null)
                    foreach (KeyValuePair<string, double> m in __state)
                    {
                        co.SetCondAmount(m.Key, m.Value);
                        if (m.Key.StartsWith("IsSkillStudying", StringComparison.Ordinal)) already = m.Key.Substring("IsSkillStudying".Length);
                    }
            }
            catch (Exception e) { Plugin.Once("Restoring sessions after planning failed", e); }
            try { if (Plugin.Enabled.Value) LongRest.Show(__instance, LongRest.Make(co, nHours, already)); }
            catch (Exception e) { Plugin.Once("Planning the long rest failed", e); }
        }
    }

    /// <summary>The game's own long-rest repair is replaced by what the planned maintenance covers.</summary>
    [HarmonyPatch(typeof(GUIFFWD), "UndamageParts")]
    internal static class RestRepairs
    {
        private static bool Prefix(GUIFFWD __instance, ref string __result)
        {
            try
            {
                if (!Plugin.Enabled.Value || !Plugin.RestPlan.Value) return true;
                CondOwner self = __instance.COSelf;
                if (self == null || self.ship == null) return true;
                __result = LongRest.Repair(self.ship);
                return false;
            }
            catch (Exception e) { Plugin.Once("Long-rest repairs failed", e); return true; }
        }
    }

    [HarmonyPatch(typeof(GUIFFWDRow), "ApplyEffects")]
    internal static class RestPaid
    {
        private static void Postfix(GUIFFWDRow __instance, ref string __result)
        {
            try
            {
                if (!Plugin.Enabled.Value) return;
                string did = LongRest.PayOut(__instance.CO);
                if (did != null) __result = string.IsNullOrEmpty(__result) || __result == "None" ? did : __result + ", " + did;
            }
            catch (Exception e) { Plugin.Once("Paying out the long rest failed", e); }
        }
    }

    /// <summary>During a long rest this follows each person's needs catching up, just before they take effect.</summary>
    [HarmonyPatch(typeof(CondOwner), "ShiftChange")]
    internal static class RestMeals
    {
        private static void Postfix(CondOwner __instance)
        {
            try { if (Plugin.Enabled.Value && LongRest.Active()) LongRest.Feed(__instance); }
            catch (Exception e) { Plugin.Once("Long-rest meals failed", e); }
        }
    }
}
