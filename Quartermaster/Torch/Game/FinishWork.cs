using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace Quartermaster
{
    /// <summary>
    /// The console command "finishwork": every uninstall ordered on the player's ships and the wrecks docked to them is done at
    /// once, and every ordered build whose part is there is finished with it. No parts are made: what is short stays ordered.
    /// Each job ends through the game's own finishing action (the one its progress check would run), so the thing keeps its
    /// identity, wear and make. Nobody walks, no tools, no skill gained. Nothing happens unless the command is typed.
    /// </summary>
    internal static class FinishWork
    {
        internal const string Word = "finishwork";
        internal const string Help = "finishes the installs and uninstalls you have ordered, on your ships and on wrecks docked to them, at once"
            + "\nparts cut out go into the builds waiting for them, then loose parts aboard are used; builds with no part stay ordered"
            + "\nscrap, dismantle, repair and haul jobs are left alone"
            + "\nthere is no undo: save first";

        private sealed class Build
        {
            internal CondOwner Sign;
            internal string Part, Stat, Name;                                   // the loose thing it was ordered as; the progress it counts
            internal readonly List<CondTrigger> Needs = new List<CondTrigger>();
            internal bool Mixed;                                                // takes several kinds of part
        }

        /// <summary>The install or uninstall job behind an action, whether its first step or the work itself. Null for anything else.</summary>
        internal static JsonInstallable Job(string action)
        {
            JsonInstallable ji;
            if (string.IsNullOrEmpty(action) || DataHandler.dictInstallables2 == null) return null;
            if (!DataHandler.dictInstallables2.TryGetValue(action + "Allow", out ji) && !DataHandler.dictInstallables2.TryGetValue(action, out ji)) return null;
            return ji != null && (ji.strJobType == "install" || ji.strJobType == "uninstall") ? ji : null;
        }

        internal static string Run()
        {
            CondOwner player = CrewSim.coPlayer;
            WorkManager work = CrewSim.objInstance != null ? CrewSim.objInstance.workManager : null;
            List<Ship> loaded = player != null && work != null ? CrewSim.GetAllLoadedShips() : null;
            if (loaded == null) return "No game is loaded.";
            List<Ship> ships = new List<Ship>();
            foreach (Ship s in loaded)
                if (s != null && s.LoadState >= Ship.Loaded.Edit && (Scout.Ours(s) || Strip.Wreck(s)) && !ships.Contains(s)) ships.Add(s);
            ships.Sort((a, b) => Scout.Ours(b).CompareTo(Scout.Ours(a)));       // parts at home are used before parts lying about a wreck

            HashSet<CondOwner> crew = new HashSet<CondOwner> { player };
            if (player.Company != null)
                foreach (CondOwner who in player.Company.GetCrewMembers()) if (who != null) crew.Add(who);

            List<Build> builds = Builds(ships);
            List<KeyValuePair<CondOwner, string>> cuts = Cuts(work, crew, ships);
            work.CancelAllClaims();                                             // nobody is half-way through choosing one of these jobs

            Dictionary<string, int> cut = new Dictionary<string, int>(), built = new Dictionary<string, int>(), left = new Dictionary<string, int>();
            int failed = 0;
            CondOwner asker = CrewSim.GetSelectedCrew() ?? player;
            foreach (Build b in builds.ToArray())                               // everything delivered, only the work left
                if (b.Needs.Count == 0)
                {
                    try { Fit(work, crew, builds, b, built, ref failed); }
                    catch (Exception e) { failed++; Plugin.Log.LogError("finishwork: finishing " + b.Name + " failed: " + e); }
                }
            foreach (KeyValuePair<CondOwner, string> job in cuts)
            {
                CondOwner co = job.Key;
                string name = Named(co.strName);
                try
                {
                    Interaction order = DataHandler.GetInteraction(job.Value), end = Ending(co, Job(job.Value).strProgressStat);
                    if (order == null || end == null || !order.Triggered(asker, co, false, true)) { Add(left, name + " (cannot be uninstalled as it is)"); continue; }
                    string id = co.strID;
                    LetGo(crew, co);
                    foreach (Task2 t in work.GetAllTasksForCOID(id)) if (Job(t.strInteraction) != null) work.RemoveTask(t);
                    End(co, end);
                    CondOwner part;
                    if (!DataHandler.mapCOs.TryGetValue(id, out part) || part == null || part == co || part.HasCond("IsInstalled")) { failed++; continue; }
                    Add(cut, name);
                    Give(work, crew, builds, part, built, ref failed);
                }
                catch (Exception e) { failed++; Plugin.Log.LogError("finishwork: uninstalling " + name + " failed: " + e); }
            }

            // What is still short is looked for among the loose things: on deck and in stores first, then what crew carry.
            if (builds.Count > 0)
            {
                List<CondOwner> near = new List<CondOwner>(), carried = new List<CondOwner>();
                foreach (Ship s in ships)
                    foreach (CondOwner co in s.GetCOs(null, true, false, false))
                    {
                        if (co == null || co.bDestroyed || co.HasCond("IsInstalled") || co.HasCond("IsPlaceholder") || co.HasCond("IsLotItem")
                            || co.bSlotLocked || co.IsHumanOrRobot || !Wanted(builds, co)) continue;
                        CondOwner holder = Hauls.Root(co);
                        if (holder == null || !holder.IsHumanOrRobot) near.Add(co);
                        else if (crew.Contains(holder)) carried.Add(co);
                    }
                near.AddRange(carried);
                foreach (CondOwner part in near)
                {
                    if (builds.Count == 0) break;
                    try { Give(work, crew, builds, part, built, ref failed); }
                    catch (Exception e) { failed++; Plugin.Log.LogError("finishwork: using " + part.strName + " failed: " + e); }
                }
            }
            foreach (Build b in builds) Add(left, b.Name + " (no part)");

            StringBuilder said = new StringBuilder();
            said.Append("Uninstalled ").Append(List(cut)).Append("\nInstalled ").Append(List(built));
            if (left.Count > 0) said.Append("\nStill to do ").Append(List(left));
            if (failed > 0) said.Append("\n").Append(failed).Append(" went wrong: see BepInEx/LogOutput.log");
            Plugin.Log.LogInfo("finishwork: " + said.ToString().Replace("\n", "; "));
            return said.ToString();
        }

        /// <summary>The builds ordered on these ships, with what each still lacks.</summary>
        private static List<Build> Builds(List<Ship> ships)
        {
            List<Build> all = new List<Build>();
            foreach (Ship s in ships)
                foreach (CondOwner co in s.GetCOs(null, false, false, true))
                {
                    if (co == null || co.bDestroyed || !co.HasCond("IsPlaceholder")) continue;
                    Placeholder ph = co.GetComponent<Placeholder>();
                    JsonInstallable ji = ph != null ? Job(ph.strInstallIA) : null;
                    if (ji == null) continue;
                    Build b = new Build { Sign = co, Part = ph.strActionCO, Stat = ji.strProgressStat, Name = Named(co.strPlaceholderInstallFinish ?? ph.strInstalledCO) };
                    b.Needs.AddRange(DataHandler.GetLoot("FeedItmCTACT" + ji.strName).GetCTLootFlat(null));
                    foreach (CondTrigger need in b.Needs) if (need.strName != b.Needs[0].strName) b.Mixed = true;
                    foreach (CondOwner part in co.GetLotCOs(false))             // delivered already
                        foreach (CondOwner piece in part.StackAsList) Meets(b, piece, true);
                    all.Add(b);
                }
            return all;
        }

        /// <summary>The uninstalls ordered, those someone is at work on included: the game drops a job from its list when the work begins.</summary>
        private static List<KeyValuePair<CondOwner, string>> Cuts(WorkManager work, HashSet<CondOwner> crew, List<Ship> ships)
        {
            List<KeyValuePair<CondOwner, string>> all = new List<KeyValuePair<CondOwner, string>>();
            HashSet<CondOwner> seen = new HashSet<CondOwner>();
            Action<CondOwner, string> add = (co, action) =>
            {
                JsonInstallable ji = Job(action);
                if (ji != null && ji.strJobType == "uninstall" && co != null && !co.bDestroyed && co.ship != null && ships.Contains(co.ship) && seen.Add(co))
                    all.Add(new KeyValuePair<CondOwner, string>(co, "ACT" + ji.strName));
            };
            foreach (Task2 t in work.GetAllTasks())
            {
                CondOwner co;
                if (t != null && t.strTargetCOID != null && DataHandler.mapCOs.TryGetValue(t.strTargetCOID, out co)) add(co, t.strInteraction);
            }
            foreach (CondOwner who in crew)
                if (who.aQueue != null)
                    foreach (Interaction ia in who.aQueue) if (ia != null) add(ia.objThem, ia.strName);
            return all;
        }

        /// <summary>
        /// Whether this one piece is something the build still lacks. A build of one kind of part takes only the kind it was
        /// ordered as: the game's own test for a plain wall may let a painted one through, and the build would come out painted.
        /// </summary>
        private static bool Meets(Build b, CondOwner part, bool take)
        {
            if (part == null || (!b.Mixed && b.Part != null && part.strCODef != b.Part)) return false;
            for (int i = 0; i < b.Needs.Count; i++)
                if (b.Needs[i].Triggered(part))
                {
                    if (take) b.Needs.RemoveAt(i);
                    return true;
                }
            return false;
        }

        private static bool Wanted(List<Build> builds, CondOwner part)
        {
            foreach (Build b in builds) if (Meets(b, part, false)) return true;
            return false;
        }

        /// <summary>A loose part goes to a build that wants it, one ordered for this very part first, and the build is finished once it has everything.</summary>
        private static void Give(WorkManager work, HashSet<CondOwner> crew, List<Build> builds, CondOwner part, Dictionary<string, int> built, ref int failed)
        {
            Build to = null;
            foreach (Build b in builds)
            {
                if (!Meets(b, part, false)) continue;
                if (b.Sign.strPersistentCO == part.strID) { to = b; break; }
                if (to == null) to = b;
            }
            if (to == null) return;
            LetGo(crew, part);
            if (part.coStackHead != null) part.coStackHead.RemoveCO(part);
            else if (part.StackCount > 1) part.PopHeadFromStack();
            else part.RemoveFromCurrentHome();
            work.RemoveTask(part.strID);                                        // its haul jobs, and the salvage mark with them
            Meets(to, part, true);
            to.Sign.AddLotCO(part);
            if (to.Needs.Count == 0) Fit(work, crew, builds, to, built, ref failed);
        }

        /// <summary>A build with every part delivered becomes the fitted thing.</summary>
        private static void Fit(WorkManager work, HashSet<CondOwner> crew, List<Build> builds, Build to, Dictionary<string, int> built, ref int failed)
        {
            builds.Remove(to);
            CondOwner sign = to.Sign;
            List<CondOwner> lot = sign.GetLotCOs(false);
            Interaction end = Ending(sign, to.Stat);
            if (end == null || lot.Count == 0)
            {
                failed++;
                Plugin.Log.LogWarning("finishwork: the game has no finishing step for " + to.Name + " now; it stays ordered, with its parts delivered");
                return;
            }
            // The game takes the fitted thing's identity, wear and make from the part named here.
            bool named = false;
            foreach (CondOwner p in lot) if (p.strID == sign.strPersistentCO) named = true;
            if (!named) sign.strPersistentCO = lot[0].strID;
            string id = sign.strPersistentCO;
            LetGo(crew, sign);
            work.RemoveTask(sign.strID);
            End(sign, end);
            CondOwner done;
            if (DataHandler.mapCOs.TryGetValue(id, out done) && done != null && done.HasCond("IsInstalled")) Add(built, to.Name);
            else { failed++; Plugin.Log.LogWarning("finishwork: " + to.Name + " did not come out installed"); }
        }

        /// <summary>The action the game runs on a thing when this progress is full, or null if it would run none now.</summary>
        private static Interaction Ending(CondOwner co, string stat)
        {
            Destructable checks = co.GetComponent<Destructable>();
            string list = checks != null ? checks.GetDmgLoot(stat) : null;
            if (string.IsNullOrEmpty(list)) return null;
            foreach (string name in DataHandler.GetLoot(list).GetLootNames())
            {
                Interaction ia = DataHandler.GetInteraction(name);
                if (ia != null && ia.objLootModeSwitch != null && ia.CTTestUs.Triggered(co) && ia.CTTestThem.Triggered(co)) return ia;
            }
            return null;
        }

        private static void End(CondOwner co, Interaction end)
        {
            co.bQuietModeswitch = true;                                         // or a hundred walls clang at once
            end.objUs = co;
            end.objThem = co;
            end.ApplyEffects();
        }

        /// <summary>Whoever is on their way to this or at work on it stops, before it becomes something else.</summary>
        private static void LetGo(HashSet<CondOwner> crew, CondOwner co)
        {
            foreach (CondOwner who in crew)
            {
                if (who == null || who.aQueue == null || who.aQueue.Count == 0) continue;
                foreach (Interaction ia in who.aQueue.ToArray())
                    if (ia != null && (object)ia.objThem == (object)co && who.aQueue.Contains(ia)) who.ClearInteraction(ia, true);
            }
        }

        private static string Named(string def)
        {
            string name = string.IsNullOrEmpty(def) ? null : DataHandler.GetCOShortName(def);
            return string.IsNullOrEmpty(name) ? def ?? "something" : name;
        }

        private static void Add(Dictionary<string, int> to, string name)
        {
            int n;
            to.TryGetValue(name, out n);
            to[name] = n + 1;
        }

        private static string List(Dictionary<string, int> of)
        {
            int all = 0;
            StringBuilder s = new StringBuilder();
            foreach (KeyValuePair<string, int> k in of)
            {
                all += k.Value;
                s.Append(s.Length > 0 ? ", " : "").Append(k.Value).Append(" x ").Append(k.Key);
            }
            return all == 0 ? "nothing." : all + ": " + s + ".";
        }
    }

    /// <summary>Puts "finishwork" beside the game's own console commands.</summary>
    [HarmonyPatch(typeof(ConsoleResolver), "ResolveString")]
    internal static class FinishWorkCommand
    {
        private static bool Prefix(ref string strInput, ref bool __result)
        {
            string typed = (strInput ?? "").Trim().ToLowerInvariant();
            if (typed != FinishWork.Word && typed != "help " + FinishWork.Word) return true;
            __result = true;
            try { strInput += "\n" + (typed == FinishWork.Word ? FinishWork.Run() : FinishWork.Help); }
            catch (Exception e)
            {
                __result = false;
                strInput += "\nfinishwork stopped part-way: see BepInEx/LogOutput.log";
                Plugin.Log.LogError("finishwork stopped part-way: " + e);
            }
            return false;
        }

        private static void Postfix(ref string strInput, bool __result)
        {
            if (__result && strInput != null && strInput.StartsWith("help\n", StringComparison.OrdinalIgnoreCase)) strInput += "\n" + FinishWork.Word;
        }
    }
}
