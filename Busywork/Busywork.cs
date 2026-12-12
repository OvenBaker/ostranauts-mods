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
        public const string Version = "0.1.2";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, Watch, Study, Exercise, RestMeals, RestPlan;
        internal static ConfigEntry<float> SlackChance, WatchHours, LeakRate, AtrophyFrom;
        private static readonly HashSet<string> Reported = new HashSet<string>();
        private float next;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "Idle crew on a work shift pick up a standing duty.");
            Watch = Config.Bind("Duties", "Watch", true, "One idle crew member sits a watch at a powered nav console, and trouble is noticed while they do.");
            Study = Config.Bind("Duties", "Study", true, "Idle crew study at a terminal or from a textbook aboard.");
            Exercise = Config.Bind("Duties", "Exercise", true, "Idle crew whose muscles are wasting in micro-g work out on a free treadmill or FLEX trainer first.");
            AtrophyFrom = Config.Bind("Duties", "AtrophyFrom", 5f, new ConfigDescription(
                "Atrophy at which an idle crew member exercises before anything else. The game calls 10 minor atrophy and 20 severe.",
                new AcceptableValueRange<float>(0f, 20f)));
            RestMeals = Config.Bind("LongRest", "Meals", true, "During a long rest (fast-forward), crew eat and drink from the ship's own food and water as they get hungry and thirsty. The stock game has them eat nothing.");
            RestPlan = Config.Bind("LongRest", "Activities", true, "When the long-rest screen opens, anyone not already exercising or studying is set to: exercise if their muscles are wasting and there is gear aboard, and study what the ship needs if there is a terminal or textbook for it. Shown in their active effects before you confirm.");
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
            try { LongRest.Tidy(false); }
            catch (Exception e) { Once("Clearing up after a long rest failed", e); }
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
        internal static void Assign()
        {
            float now = Time.unscaledTime;
            foreach (CondOwner co in new List<CondOwner>(Idle.Keys))
            {
                if (now - Idle[co] < 1.5f) continue;
                Idle.Remove(co);
                if (co == null || co.bDestroyed || !Ours(co) || Busy(co) || !co.HasCond("IsShiftWork")) continue;
                if (Dice.NextDouble() < Plugin.SlackChance.Value) continue;          // not today
                if (Plugin.Exercise.Value && co.GetCondAmount("StatAtrophy") >= Plugin.AtrophyFrom.Value && TryExercise(co)) continue;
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
    /// if they were already at it. Nobody eats or drinks. Here: when the screen opens, idle crew are
    /// set to exercise and study sensibly; and once their needs have caught up, before the game
    /// works out what those needs do to them, they eat and drink from the ship's stores.
    /// </summary>
    internal static class LongRest
    {
        internal static readonly Dictionary<CondOwner, List<string>> Planned = new Dictionary<CondOwner, List<string>>();
        private static CondTrigger hungry, thirsty, food, water, gear;
        private static readonly System.Reflection.MethodInfo ActiveGetter = AccessTools.PropertyGetter(typeof(GUIFFWD), "Active");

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

        /// <summary>The long-rest screen is listing this person: give them something to do if they have nothing.</summary>
        internal static void Plan(CondOwner co)
        {
            if (!Plugin.RestPlan.Value || !Ours(co) || Planned.ContainsKey(co)) return;
            List<string> set = new List<string>();
            foreach (string s in Duties.Subjects) if (co.HasCond("IsSkillStudying" + s)) { Planned[co] = set; return; }   // already studying
            bool exercising = co.HasCond("IsExercisingCardio") || co.HasCond("IsExercisingCardioHot") || co.HasCond("IsExercisingStrength") || co.HasCond("IsExercisingStrengthHot");
            if (!exercising && Plugin.Exercise.Value && co.GetCondAmount("StatAtrophy") >= Plugin.AtrophyFrom.Value)
            {
                if (gear == null) gear = new CondTrigger("BwGear", new[] { "IsExerciseGear", "IsInstalled" }, new[] { "IsDamaged" }, null, null);
                foreach (CondOwner g in co.ship.GetCOs(gear, true, false, false))
                {
                    if (g == null || g.strCODef == null) continue;
                    string cond = g.strCODef.IndexOf("Treadmill", StringComparison.Ordinal) >= 0 ? "IsExercisingCardio" : "IsExercisingStrength";
                    co.SetCondAmount(cond, 1.0);
                    set.Add(cond);
                    break;
                }
            }
            if (Plugin.Study.Value)
            {
                CondOwner material;
                string subject = Duties.Choose(co, out material);
                if (subject != null)
                {
                    co.SetCondAmount("IsSkillStudying" + subject, 1.0);
                    set.Add("IsSkillStudying" + subject);
                }
            }
            Planned[co] = set;
        }

        internal static bool Ran;

        /// <summary>After the rest, or when the screen is closed without one: what was set up only for it is cleared again.</summary>
        internal static void Tidy(bool closed)
        {
            if (Active()) { Ran = true; return; }
            if (Planned.Count == 0 || (!closed && !Ran)) return;
            Ran = false;
            foreach (KeyValuePair<CondOwner, List<string>> kv in Planned)
                if (kv.Key != null && !kv.Key.bDestroyed)
                    foreach (string cond in kv.Value) kv.Key.ZeroCondAmount(cond);
            Planned.Clear();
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

    [HarmonyPatch(typeof(GUIFFWDRow), "SetCrew")]
    internal static class RestPlanned
    {
        private static void Prefix(CondOwner co)
        {
            try { if (Plugin.Enabled.Value) LongRest.Plan(co); }
            catch (Exception e) { Plugin.Once("Planning the long rest failed", e); }
        }
    }

    [HarmonyPatch(typeof(GUIFFWD), "SaveAndClose")]
    internal static class RestClosed
    {
        private static void Postfix()
        {
            try { LongRest.Tidy(true); }
            catch (Exception e) { Plugin.Once("Clearing up after a long rest failed", e); }
        }
    }

    /// <summary>During a long rest this follows each person's needs catching up, just before they take effect.</summary>
    [HarmonyPatch(typeof(CondOwner), "ShiftChange")]
    internal static class RestMeals
    {
        private static void Postfix(CondOwner __instance)
        {
            try { if (Plugin.Enabled.Value && LongRest.Active()) { LongRest.Ran = true; LongRest.Feed(__instance); } }
            catch (Exception e) { Plugin.Once("Long-rest meals failed", e); }
        }
    }
}
