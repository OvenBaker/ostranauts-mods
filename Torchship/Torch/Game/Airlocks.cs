using System;
using System.Collections.Generic;
using HarmonyLib;

namespace Torchship
{
    /// <summary>
    /// The Primary Exterior Airlock comes out and goes back in, as the Secondary Exterior Airlock always could:
    /// uninstall it to a loose airlock, carry it, and install it somewhere else, at a new bow say. The game fits the
    /// primary for good: it has no loose form and no install or uninstall job. Everything here is made at load from
    /// the secondary's own definitions, renamed, so the primary comes out and goes in the way the secondary does (same
    /// tools, same times, same rules for where it fits), and the game turns the jobs into actions as it does its own.
    /// The last exterior airlock on a ship cannot be taken off, so a ship always has somewhere to dock; but in the
    /// drydock's open berth it can, where the port then lets no ship go without one (OpenBerth.cs). The loose primary is
    /// sold there too, and nothing destroys it, so a ship is not stranded for want of one.
    ///
    /// Until version 0.6.2 this was part of Quartermaster, and has the same names, so that a loose primary in a save goes on working.
    /// Beside a Quartermaster that still has it, this one goes first and that one leaves everything alone.
    /// </summary>
    internal static class Airlocks
    {
        // Not "ItmDockSys02ClosedLoose": the game draws ship outlines (floor plans, nav icons) with an airlock's
        // shape wherever an item's name contains "ItmDockSys02Closed" or "ItmDockSys02Open", loose or not.
        internal const string Closed = "ItmDockSys02Closed", Open = "ItmDockSys02Open", Loose = "ItmDockSys02Loose";
        private const string LikeLoose = "ItmDockSys03ClosedLoose";
        private const string Ours = "DockSys02", Theirs = "DockSys03", TypeB = "IsTypeB", Price = "StatBasePrice";
        internal const string Unbreakable = "IsIndestructable";

        // The secondary's jobs these are made from: put a loose one in; take one out, shut or open.
        private static readonly string[] InstallJobs = { "DockSys03ClosedInstall" };
        private static readonly string[] UninstallJobs = { "DockSys03ClosedUninstall", "DockSys03OpenUninstall" };
        // The secondary's tests those jobs use: fitted and free to come out; loose and ready to go in.
        private static readonly string[] Tests = { "TIsDockSys03Installed", "TIsDockSys03Uninstalled" };

        /// <summary>The end of the game's refusal, after "Target is".</summary>
        internal const string LastOne = "the ship's last exterior airlock";

        /// <summary>The actions that take a fitted exterior airlock off its ship (uninstall, dismantle, scrap): the order and the work.</summary>
        internal static readonly HashSet<string> Removals = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// The uninstall job's progress limit, by kind of fitted primary airlock: the limit's name and amount. A primary
        /// airlock already in a save has no such limit, and the game counts a job with no limit as finished the moment it
        /// looks, which would uninstall it on the spot.
        /// </summary>
        internal static readonly Dictionary<string, KeyValuePair<string, double>> Limits = new Dictionary<string, KeyValuePair<string, double>>(StringComparer.Ordinal);

        /// <summary>Whether the game's place rules for the primary were swapped for the secondary's.</summary>
        internal static bool SamePlacing;

        private static JsonCondOwner made;

        /// <summary>Makes it all once the game has read its data, before it turns its jobs into actions. Data only: the game's loading thread.</summary>
        internal static void Ready()
        {
            if (DataHandler.dictCOs == null || DataHandler.dictItemDefs == null || DataHandler.dictInstallables == null
                || DataHandler.dictCTs == null || DataHandler.dictLoot == null) return;
            JsonCondOwner have;
            if (made != null && DataHandler.dictCOs.TryGetValue(Loose, out have) && ReferenceEquals(have, made)) return;
            string why = Define(DataHandler.dictCOs, DataHandler.dictItemDefs, DataHandler.dictInstallables, DataHandler.dictCTs, DataHandler.dictLoot);
            if (why != null) { Plugin.Log.LogWarning("Primary airlock left as the game has it: " + why); return; }
            made = DataHandler.dictCOs[Loose];
            Plugin.Log.LogInfo("The Primary Exterior Airlock can be uninstalled and installed" + (SamePlacing ? ", and fits where the secondary does." : ". It keeps the game's own place rules: the secondary's did not match it."));
        }

        /// <summary>
        /// Makes the loose primary airlock, the two tests its jobs use and the jobs, from the secondary's, in the
        /// dictionaries given (the game's, or a test's). Null when done; otherwise why nothing was changed.
        /// </summary>
        internal static string Define(Dictionary<string, JsonCondOwner> cos, Dictionary<string, JsonItemDef> items, Dictionary<string, JsonInstallable> jobs,
                                      Dictionary<string, CondTrigger> cts, Dictionary<string, Loot> loot)
        {
            Removals.Clear();
            Limits.Clear();
            SamePlacing = false;
            List<string> wanted = new List<string>(InstallJobs);
            wanted.AddRange(UninstallJobs);

            // When the game does this itself, this part of the mod retires.
            if (cos.ContainsKey(Loose)) return "the game already has a loose primary airlock (" + Loose + "); retire this part of the mod";
            foreach (string theirs in InstallJobs)
                if (jobs.ContainsKey(Primary(theirs))) return "the game already has " + Primary(theirs) + "; retire this part of the mod";
            foreach (string theirs in UninstallJobs)
                if (jobs.ContainsKey(Primary(theirs))) return "the game already has " + Primary(theirs) + "; retire this part of the mod";

            JsonCondOwner closed, open, likeClosed, likeOpen, likeLoose;
            if (!cos.TryGetValue(Closed, out closed) || closed == null || !cos.TryGetValue(Open, out open) || open == null)
                return "the game's primary airlock (" + Closed + ", " + Open + ") is not in its data";
            if (!cos.TryGetValue(Secondary(Closed), out likeClosed) || likeClosed == null || !cos.TryGetValue(Secondary(Open), out likeOpen) || likeOpen == null
                || !cos.TryGetValue(Secondary(Loose), out likeLoose) || likeLoose == null)
                return "the game's secondary airlock is not all in its data";
            JsonItemDef likeLooseItem;
            if (likeLoose.strItemDef == null || !items.TryGetValue(likeLoose.strItemDef, out likeLooseItem) || likeLooseItem == null)
                return "the loose secondary airlock has no picture";

            // The tests: the secondary's, with its "Type B" mark turned round, and never a mooring point (marked as a dock but no airlock).
            Dictionary<string, CondTrigger> tests = new Dictionary<string, CondTrigger>(StringComparer.Ordinal);
            foreach (string theirs in Tests)
            {
                CondTrigger like;
                if (!cts.TryGetValue(theirs, out like) || like == null || like.aReqs == null || Array.IndexOf(like.aReqs, TypeB) < 0)
                    return "the secondary's test " + theirs + " is not in the game's data, or no longer asks for a secondary";
                CondTrigger mine = like.Clone();
                mine.strName = Primary(theirs);
                mine.aReqs = Array.FindAll(like.aReqs, c => c != TypeB);
                List<string> forbids = new List<string>(like.aForbids ?? new string[0]);
                foreach (string c in new[] { TypeB, "IsMooringPort" }) if (!forbids.Contains(c)) forbids.Add(c);
                mine.aForbids = forbids.ToArray();
                tests[mine.strName] = mine;
            }

            // The loose primary airlock: the loose secondary under the primary's name and description, without its
            // "Type B" mark, at the fitted primary's price, and with no damaged form, since the fitted primary has none. That takes
            // the fitted one's mark too: without it the game has anything breakable that has no other way to break fall to scrap.
            JsonCondOwner loose = Copy(likeLoose);
            loose.strName = Loose;
            loose.strCODef = null;
            loose.strItemDef = Loose;
            loose.strNameShort = closed.strNameShort;
            loose.strNameFriendly = Stem(closed.strNameFriendly) + State(likeLoose.strNameFriendly);
            loose.strDesc = closed.strDesc;
            string price = Line(closed.aStartingConds, Price);
            List<string> marks = new List<string>();
            foreach (string c in likeLoose.aStartingConds ?? new string[0])
                if (c != null && !c.StartsWith(TypeB + "=", StringComparison.Ordinal)) marks.Add(price != null && c.StartsWith(Price + "=", StringComparison.Ordinal) ? price : c);
            marks.Add(Unbreakable + "=1.0x1");
            loose.aStartingConds = marks.ToArray();
            loose.aInteractions = (string[])(likeLoose.aInteractions ?? new string[0]).Clone();
            loose.aUpdateCommands = new string[0];
            JsonItemDef looseItem = Copy(likeLooseItem);
            looseItem.strName = Loose;
            looseItem.aSocketAdds = (string[])(likeLooseItem.aSocketAdds ?? new string[0]).Clone();
            looseItem.aSocketReqs = (string[])(likeLooseItem.aSocketReqs ?? new string[0]).Clone();
            looseItem.aSocketForbids = (string[])(likeLooseItem.aSocketForbids ?? new string[0]).Clone();

            // The jobs: the secondary's, retargeted.
            List<JsonInstallable> newJobs = new List<JsonInstallable>();
            foreach (string theirs in wanted)
            {
                JsonInstallable like;
                if (!jobs.TryGetValue(theirs, out like) || like == null) return "the secondary's job " + theirs + " is not in the game's data";
                JsonInstallable job = like.Clone();
                job.strName = Primary(like.strName);
                job.strActionCO = Primary(like.strActionCO);
                job.strStartInstall = Primary(like.strStartInstall);
                job.CTUs = Primary(like.CTUs);
                job.CTAllowUs = Primary(like.CTAllowUs);
                job.CTThem = Primary(like.CTThem);
                job.strLootOut = Primary(like.strLootOut);
                job.strFinishInteraction = Primary(like.strFinishInteraction);
                job.strInteractionName = null;
                job.aInputs = Primary(like.aInputs);
                job.aLootCOs = Primary(like.aLootCOs);
                newJobs.Add(job);
            }

            // Everything the jobs name has to exist once this is done: a name made for the primary that nothing here
            // makes means the secondary's jobs have changed shape, and copying them blind would break the game's.
            Dictionary<string, JsonCondOwner> newCos = new Dictionary<string, JsonCondOwner>(StringComparer.Ordinal) { { Loose, loose } };
            Dictionary<string, KeyValuePair<string, double>> limits = new Dictionary<string, KeyValuePair<string, double>>(StringComparer.Ordinal);
            foreach (JsonInstallable job in newJobs)
            {
                List<string> names = new List<string> { job.strActionCO, job.strStartInstall };
                if (job.aLootCOs != null) names.AddRange(job.aLootCOs);
                foreach (string n in names)
                    if (n != null && !cos.ContainsKey(n) && !newCos.ContainsKey(n)) return job.strName + " would name " + n + ", which does not exist";
                List<string> triggers = new List<string> { job.CTUs, job.CTAllowUs, job.CTThem };
                if (job.aInputs != null) foreach (string input in job.aInputs) triggers.Add(input == null ? null : input.Split('=')[0]);
                foreach (string t in triggers)
                    if (t != null && !cts.ContainsKey(t) && !tests.ContainsKey(t)) return job.strName + " would test " + t + ", which does not exist";
                if (job.strLootOut != null && !loot.ContainsKey(job.strLootOut)) return job.strName + " would give " + job.strLootOut + ", which does not exist";
                // The job's progress limit has to be on what it works on, or the game counts the job done the moment it looks.
                string limit = job.strProgressStat + "Max";
                if (job.strActionCO == Loose) { if (Line(loose.aStartingConds, limit) == null) return "the loose secondary airlock has no " + limit; continue; }
                JsonCondOwner target = cos[job.strActionCO], like;
                string line = cos.TryGetValue(Secondary(job.strActionCO), out like) && like != null ? Line(like.aStartingConds, limit) : null;
                double amount;
                if (line == null || !Amount(line, out amount) || amount <= 0) return "the secondary airlock has no " + limit + " to copy for " + job.strActionCO;
                limits[target.strName] = new KeyValuePair<string, double>(limit, amount);
            }

            // All there: put it in.
            foreach (KeyValuePair<string, CondTrigger> t in tests) cts[t.Key] = t.Value;
            cos[Loose] = loose;
            items[Loose] = looseItem;
            Loot likeSelf;
            if (loot.TryGetValue(Secondary(Loose), out likeSelf) && likeSelf != null && !loot.ContainsKey(Loose))
                loot[Loose] = new Loot { strName = Loose, strType = likeSelf.strType, aCOs = new[] { Loose + "=1.0x1" }, aLoots = new string[0] };
            foreach (JsonInstallable job in newJobs) jobs[job.strName] = job;
            foreach (KeyValuePair<string, KeyValuePair<string, double>> l in limits)
            {
                Limits[l.Key] = l.Value;
                JsonCondOwner target = cos[l.Key];
                if (Line(target.aStartingConds, l.Value.Key) != null) continue;
                List<string> conds = new List<string>(target.aStartingConds ?? new string[0]);
                conds.Add(Line(cos[Secondary(l.Key)].aStartingConds, l.Value.Key));
                target.aStartingConds = conds.ToArray();
            }

            // Where it fits: the secondary's rules. The primary's own were never used by the game (nobody places a
            // primary), and refuse the hull walls a stock ship has beside it; the two airlocks are built alike.
            JsonItemDef closedItem, likeClosedItem;
            if (closed.strItemDef != null && likeClosed.strItemDef != null
                && items.TryGetValue(closed.strItemDef, out closedItem) && closedItem != null && items.TryGetValue(likeClosed.strItemDef, out likeClosedItem) && likeClosedItem != null
                && closedItem.nCols == likeClosedItem.nCols && Same(closedItem.aSocketAdds, likeClosedItem.aSocketAdds)
                && closedItem.aSocketForbids != null && likeClosedItem.aSocketForbids != null && closedItem.aSocketForbids.Length == likeClosedItem.aSocketForbids.Length)
            {
                closedItem.aSocketForbids = (string[])likeClosedItem.aSocketForbids.Clone();
                SamePlacing = true;
            }

            // Nothing takes the last exterior airlock off a ship: the primary's uninstall, and the game's own uninstall,
            // dismantle and scrap of a secondary, fitted or damaged.
            foreach (JsonInstallable ji in jobs.Values)
            {
                if (ji == null || ji.strName == null || ji.strActionCO == null || ji.strJobType == null) continue;
                if (!ji.strJobType.Equals("uninstall", StringComparison.OrdinalIgnoreCase) && !ji.strJobType.Equals("dismantle", StringComparison.OrdinalIgnoreCase)
                    && !ji.strJobType.Equals("scrap", StringComparison.OrdinalIgnoreCase)) continue;
                JsonCondOwner co;
                if (!cos.TryGetValue(ji.strActionCO, out co) || co == null || Line(co.aStartingConds, "IsDockSys") == null || Line(co.aStartingConds, "IsInstalled") == null) continue;
                Removals.Add("ACT" + ji.strName);
                Removals.Add("ACT" + ji.strName + "Allow");
            }
            return null;
        }

        /// <summary>True when the airlock's ship has another exterior airlock fitted (the game's own list of them, fitted ones only).</summary>
        internal static bool AnotherAboard(CondOwner airlock)
        {
            Ship ship = airlock != null ? airlock.ship : null;
            if (ship == null || ship.aDocksys == null) return true;
            foreach (CondOwner other in ship.aDocksys)
                if (other != null && other != airlock) return true;
            return false;
        }

        private static string Primary(string name) { return name == null ? null : name == LikeLoose ? Loose : name.Replace(Theirs, Ours); }
        private static string Secondary(string name) { return name == null ? null : name == Loose ? LikeLoose : name.Replace(Ours, Theirs); }

        private static string[] Primary(string[] names)
        {
            if (names == null) return null;
            string[] mine = new string[names.Length];
            for (int i = 0; i < names.Length; i++) mine[i] = Primary(names[i]);
            return mine;
        }

        private static T Copy<T>(T of) where T : class
        {
            return (T)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(of, null);
        }

        /// <summary>"Primary Exterior Airlock (Closed)" to "Primary Exterior Airlock".</summary>
        private static string Stem(string name)
        {
            if (name == null) return "";
            int at = name.IndexOf(" (", StringComparison.Ordinal);
            return at < 0 ? name : name.Substring(0, at);
        }

        /// <summary>"Secondary Exterior Airlock (Loose)" to " (Loose)".</summary>
        private static string State(string name)
        {
            if (name == null) return "";
            int at = name.IndexOf(" (", StringComparison.Ordinal);
            return at < 0 ? "" : name.Substring(at);
        }

        /// <summary>The starting condition line for a condition, such as "StatUninstallProgressMax=1.0x1000", or null.</summary>
        private static string Line(string[] conds, string cond)
        {
            if (conds == null) return null;
            foreach (string c in conds) if (c != null && c.StartsWith(cond + "=", StringComparison.Ordinal)) return c;
            return null;
        }

        /// <summary>The amount in a starting condition line: 1000 from "StatUninstallProgressMax=1.0x1000".</summary>
        private static bool Amount(string line, out double amount)
        {
            amount = 0;
            int x = line.LastIndexOf('x');
            return x >= 0 && double.TryParse(line.Substring(x + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out amount);
        }

        private static bool Same(string[] a, string[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }

    /// <summary>
    /// A loose primary from a save made with Quartermaster's: it could be bashed to scrap, and its own record in the save has no mark that it cannot.
    /// </summary>
    [HarmonyPatch(typeof(CondOwner), "SetUpBehaviours")]
    internal static class AirlockUnbroken
    {
        private static void Prefix(CondOwner __instance)
        {
            if (__instance.strCODef != Airlocks.Loose || __instance.HasCond(Airlocks.Unbreakable)) return;
            __instance.AddCondAmount(Airlocks.Unbreakable, 1.0);
            __instance.ZeroCondAmount("IsDestructable");
        }
    }

    /// <summary>
    /// The last exterior airlock on a ship cannot be uninstalled, dismantled or scrapped, so a ship always keeps
    /// somewhere to dock. Clicking the action says why: "Target is the ship's last exterior airlock". In the drydock's open
    /// berth it can.
    /// </summary>
    [HarmonyPatch(typeof(Interaction), "Triggered", new[] { typeof(CondOwner), typeof(CondOwner), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(List<string>) })]
    internal static class AirlockLastOne
    {
        private static void Postfix(Interaction __instance, CondOwner objThem, ref bool __result)
        {
            if (!__result || Airlocks.Removals.Count == 0 || __instance == null || __instance.strName == null || !Airlocks.Removals.Contains(__instance.strName)) return;
            try
            {
                if (Airlocks.AnotherAboard(objThem) || OpenBerth.Holds(objThem.ship) && !Drydock.Here(objThem.ship)) return;
                __result = false;
                __instance.AddFailReason("them", Airlocks.LastOne);
            }
            catch (Exception e) { Report.Once("Checking for another exterior airlock failed", e); }
        }
    }

    /// <summary>
    /// Gives a fitted primary airlock its uninstall progress limit as it is set up, when its save has none (one fitted
    /// before this mod). Without it the game would count the uninstall done the moment it looked and take every primary
    /// airlock out on load. The game does the same for a missing dismantle limit; a limit in the save replaces this one.
    /// </summary>
    [HarmonyPatch(typeof(DestCheck), "SetData")]
    internal static class AirlockLimit
    {
        private static void Postfix(DestCheck __instance, CondOwner co, bool __result)
        {
            if (!__result || co == null || co.strCODef == null || Airlocks.Limits.Count == 0) return;
            KeyValuePair<string, double> limit;
            if (!Airlocks.Limits.TryGetValue(co.strCODef, out limit) || __instance.strDamageCondMax != limit.Key || co.HasCond(limit.Key)) return;
            co.AddCondAmount(limit.Key, limit.Value);
        }
    }
}
