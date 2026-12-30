using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// A family of parts copied from a stock one under our names: every form (installed, loose, damaged, damaged
    /// loose), its picture definition, its jobs and the tests they use, and its damage switches. The copy carries our
    /// family mark where the stock family carries its own, so no stock job or test ever takes our part for the stock
    /// one. Nothing is added to the game's data here: what is made is collected, and Equipment adds it all at once.
    /// The tanks, the fittings (FittingParts) and the L-pump are all made with it.
    /// </summary>
    internal sealed class Family
    {
        internal static readonly string[] Forms = { "", "Loose", "Dmg", "DmgLoose" };
        /// <summary>The stock forms this family copies: the canister's four unless told otherwise (the air pump has five).</summary>
        internal readonly string[] FormsOf;

        /// <summary>The stock part of every name ("RTAN2" in ItmRTAN2Loose, RTAN2Install, TIsRTAN2Installed), and ours in its place.</summary>
        internal readonly string Theirs, Ours;
        /// <summary>Stock condition to our condition, in every starting list and test copied ("IsRTA" to "IsTsTank1x2").</summary>
        internal readonly Dictionary<string, string> Marks = new Dictionary<string, string>(StringComparer.Ordinal);

        internal readonly Dictionary<string, JsonCondOwner> Like = new Dictionary<string, JsonCondOwner>(StringComparer.Ordinal);
        internal readonly Dictionary<string, JsonItemDef> LikeItem = new Dictionary<string, JsonItemDef>(StringComparer.Ordinal);

        internal readonly List<JsonCondOwner> Cos = new List<JsonCondOwner>();
        internal readonly List<JsonItemDef> Items = new List<JsonItemDef>();
        internal readonly List<JsonInstallable> Jobs = new List<JsonInstallable>();
        internal readonly Dictionary<string, CondTrigger> Cts = new Dictionary<string, CondTrigger>(StringComparer.Ordinal);
        internal readonly Dictionary<string, Loot> Loot = new Dictionary<string, Loot>(StringComparer.Ordinal);
        internal readonly Dictionary<string, JsonInteraction> Ias = new Dictionary<string, JsonInteraction>(StringComparer.Ordinal);

        private static readonly MethodInfo Clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
        internal static T Copy<T>(T of) where T : class { return (T)Clone.Invoke(of, null); }
        private static readonly FieldInfo JobActions = typeof(JsonCondOwner).GetField("mapJobActions", BindingFlags.Instance | BindingFlags.NonPublic);

        internal Family(string theirs, string ours, string[] forms = null) { Theirs = theirs; Ours = ours; FormsOf = forms ?? Forms; }

        /// <summary>A stock form this family has no copy of ("Off"): what would give it gives the fitted form ("") instead. Null for none.</summary>
        internal string Never;

        internal string Mine(string name) { return name == null ? null : Never != null && name == "Itm" + Theirs + Never ? "Itm" + Ours : name.Replace(Theirs, Ours); }
        internal string[] Mine(string[] names)
        {
            if (names == null) return null;
            string[] mine = new string[names.Length];
            for (int i = 0; i < names.Length; i++) mine[i] = Mine(names[i]);
            return mine;
        }
        private string[] Marked(string[] conds)
        {
            if (conds == null) return null;
            List<string> mine = new List<string>();        // two of theirs may be one of ours: asked for once
            foreach (string c in conds) { string m; string ours = c != null && Marks.TryGetValue(c, out m) ? m : c; if (!mine.Contains(ours)) mine.Add(ours); }
            return mine.ToArray();
        }

        /// <summary>Starting condition lines ("IsRTA=1.0x1") with our marks for theirs.</summary>
        private string[] MarkedLines(string[] lines)
        {
            if (lines == null) return null;
            string[] mine = new string[lines.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                string head = TankModel.Head(lines[i]), m;
                mine[i] = head != null && Marks.TryGetValue(head, out m) ? m + lines[i].Substring(head.Length) : lines[i];
            }
            return mine;
        }

        /// <summary>The stock forms and their picture definitions. Null when all are there; otherwise why not.</summary>
        internal string Read()
        {
            Like.Clear(); LikeItem.Clear();
            foreach (string f in FormsOf)
            {
                JsonCondOwner c; JsonItemDef i;
                string n = "Itm" + Theirs + f;
                if (!DataHandler.dictCOs.TryGetValue(n, out c) || c == null) return n + " is not in the game's data";
                if (c.strItemDef == null || !DataHandler.dictItemDefs.TryGetValue(c.strItemDef, out i) || i == null) return n + " has no picture definition in the game's data";
                Like[f] = c; LikeItem[f] = i;
            }
            return null;
        }

        /// <summary>
        /// One form, copied under our name with our marks; its picture definition copied too, with our footprint: every
        /// tile alike as the stock part's own tile, unless the socket lists are given (row by row from the top; the
        /// requirements and forbids with a one-tile border).
        /// </summary>
        internal JsonCondOwner Form(string form, int w, int h, string picture, string normal, string damagedPicture,
            string[] adds = null, string[] reqs = null, string[] forbids = null)
        {
            JsonCondOwner stock = Like[form];
            JsonCondOwner co = Copy(stock);
            co.strName = "Itm" + Ours + form;
            co.strItemDef = co.strName;
            co.strPortraitImg = picture;
            co.aStartingConds = MarkedLines(stock.aStartingConds);
            co.aUpdateCommands = Mine(stock.aUpdateCommands);
            co.aInteractions = stock.aInteractions == null ? new string[0] : (string[])stock.aInteractions.Clone();
            if (JobActions != null) JobActions.SetValue(co, null);
            Cos.Add(co);

            JsonItemDef si = LikeItem[form];
            JsonItemDef item = Copy(si);
            item.strName = co.strName;
            item.strImg = picture;
            item.strImgNorm = normal;
            item.strImgDamaged = string.IsNullOrEmpty(si.strImgDamaged) ? si.strImgDamaged : damagedPicture;
            item.nCols = w;
            item.aSocketAdds = adds ?? TankModel.Footprint(w, h, Middle(si.aSocketAdds, 1, "TILItemAdds"));
            item.aSocketReqs = reqs ?? TankModel.Bordered(w, h, Middle(si.aSocketReqs, 3, "Blank"));
            item.aSocketForbids = forbids ?? TankModel.Bordered(w, h, Middle(si.aSocketForbids, 3, "Blank"));
            Items.Add(item);
            return co;
        }

        /// <summary>The test on a stock 1x1 part's own tile: the middle of its 3x3 list (or the one entry of its adds).</summary>
        private static string Middle(string[] tiles, int side, string otherwise)
        {
            if (tiles == null || tiles.Length != side * side) return otherwise;
            return tiles[tiles.Length / 2];
        }

        /// <summary>
        /// Every stock job on the stock forms, retargeted to ours, and the tests they use: a test with the stock name in
        /// it becomes a copy under ours that asks for our marks in place of theirs. Null when done; otherwise why not.
        /// </summary>
        internal string CopyJobs()
        {
            Dictionary<string, JsonInstallable> jobs = DataHandler.dictInstallables;
            Dictionary<string, CondTrigger> cts = DataHandler.dictCTs;
            HashSet<string> theirForms = new HashSet<string>(StringComparer.Ordinal), made = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonCondOwner c in Like.Values) theirForms.Add(c.strName);
            foreach (JsonCondOwner c in Cos) made.Add(c.strName);
            foreach (JsonInstallable ji in jobs.Values)
            {
                if (ji == null || ji.strName == null || ji.strActionCO == null || !theirForms.Contains(ji.strActionCO)) continue;
                if (!Gives(Mine(ji.strStartInstall), made) || !Gives(Mine(ji.aLootCOs), made)) continue;     // to a form this family does not copy
                JsonInstallable job = ji.Clone();
                job.strName = Mine(ji.strName);
                if (job.strName == ji.strName) job.strName = Ours + ji.strName;
                if (jobs.ContainsKey(job.strName)) return "the job " + job.strName + " is already in the game's data";
                job.strActionCO = Mine(ji.strActionCO);
                job.strStartInstall = Mine(ji.strStartInstall);
                job.CTUs = Mine(ji.CTUs);
                job.CTAllowUs = Mine(ji.CTAllowUs);
                job.CTThem = Mine(ji.CTThem);
                job.aInputs = Mine(ji.aInputs);
                job.aLootCOs = Mine(ji.aLootCOs);
                job.strLootOut = Mine(ji.strLootOut);       // some stock jobs name what they give in a list of its own
                job.strInteractionName = null;
                List<string> tests = new List<string> { job.CTUs, job.CTAllowUs, job.CTThem };
                if (job.aInputs != null) foreach (string input in job.aInputs) tests.Add(TankModel.Head(input));
                foreach (string t in tests)
                {
                    string why = CopyTest(t, job.strName);
                    if (why != null) return why;
                }
                string given = CopyLoot(job.strLootOut);
                if (given != null) return given;
                if (job.aLootCOs != null)
                    foreach (string n in job.aLootCOs)
                        if (n != null && n.IndexOf(Ours, StringComparison.Ordinal) < 0 && !DataHandler.dictCOs.ContainsKey(n)) return job.strName + " would give " + n + ", which is not in the game's data";
                Jobs.Add(job);
            }
            if (Jobs.Count == 0) return "Itm" + Theirs + " has no jobs in the game's data to copy";
            return null;
        }

        /// <summary>Every name of ours among these is a form this family made (or there are none).</summary>
        private bool Gives(string name, HashSet<string> made)
        {
            string head = TankModel.Head(name);
            return head == null || head.IndexOf(Ours, StringComparison.Ordinal) < 0 || made.Contains(head);
        }
        private bool Gives(string[] names, HashSet<string> made)
        {
            if (names != null) foreach (string n in names) if (!Gives(n, made)) return false;
            return true;
        }

        /// <summary>
        /// A test a copied job or action uses: the game's own if it has none of our name in it, otherwise a copy of the
        /// stock test under ours, asking for our marks in place of theirs. Null when done; otherwise why not.
        /// </summary>
        internal string CopyTest(string t, string user)
        {
            Dictionary<string, CondTrigger> cts = DataHandler.dictCTs;
            if (t == null) return null;
            if (t.IndexOf(Ours, StringComparison.Ordinal) < 0) return cts.ContainsKey(t) ? null : user + " tests " + t + ", which is not in the game's data";
            if (Cts.ContainsKey(t)) return null;
            if (cts.ContainsKey(t)) return "the test " + t + " is already in the game's data";
            CondTrigger stock;
            string theirs = t.Replace(Ours, Theirs);
            if (!cts.TryGetValue(theirs, out stock) || stock == null) return user + " would test " + theirs + ", which is not in the game's data";
            CondTrigger mine = stock.Clone();
            mine.strName = t;
            mine.aReqs = Marked(stock.aReqs);
            mine.aForbids = Marked(stock.aForbids);
            // The game's test for fitting a damaged nav console both asks for the damage and forbids it, so nothing ever passes. What a test asks for, ours does not forbid.
            if (mine.aReqs != null && mine.aForbids != null) mine.aForbids = Array.FindAll(mine.aForbids, c => Array.IndexOf(mine.aReqs, c) < 0);
            Cts[t] = mine;
            return null;
        }

        /// <summary>
        /// A stock action the family's forms name outside their jobs and damage (the air pump's power switches), copied
        /// under our name: its tests and the form it switches to become ours. Null when done; otherwise why not.
        /// </summary>
        internal string CopyAction(string theirs)
        {
            Dictionary<string, JsonInteraction> ias = DataHandler.dictInteractions;
            JsonInteraction ia;
            string name = Mine(theirs);
            if (Ias.ContainsKey(name)) return null;
            if (ias.ContainsKey(name)) return "the interaction " + name + " is already in the game's data";
            if (!ias.TryGetValue(theirs, out ia) || ia == null) return "the interaction " + theirs + " is not in the game's data";
            JsonInteraction copy = ia.Clone();
            copy.strName = name;
            copy.objLootModeSwitch = Mine(ia.objLootModeSwitch);
            copy.objLootModeSwitchThem = Mine(ia.objLootModeSwitchThem);
            copy.CTTestUs = Mine(ia.CTTestUs);
            copy.CTTestThem = Mine(ia.CTTestThem);
            string why = CopyTest(copy.CTTestUs, name);
            if (why == null) why = CopyTest(copy.CTTestThem, name);
            if (why != null) return why;
            Ias[name] = copy;
            return null;
        }

        /// <summary>
        /// Our forms' damage, as the stock family's: the loot each "Destructable" command names, the switch that loot
        /// runs, and the list that names the form it leaves; and a list naming each form (for shops and the spawn
        /// console). Null when done.
        /// </summary>
        internal string CopyDamage()
        {
            foreach (JsonCondOwner mine in Cos)
            {
                if (mine.aUpdateCommands == null) continue;
                foreach (string cmd in mine.aUpdateCommands)
                {
                    string[] parts = cmd != null ? cmd.Split(',') : null;
                    if (parts == null || parts.Length < 3 || parts[0] != "Destructable") continue;
                    string why = CopyLoot(parts[2]);
                    if (why != null) return why;
                }
            }
            foreach (JsonCondOwner mine in Cos)
                if (!DataHandler.dictLoot.ContainsKey(mine.strName) && !Loot.ContainsKey(mine.strName))
                    Loot[mine.strName] = new Loot { strName = mine.strName, strType = "item", aCOs = new[] { mine.strName + "=1.0x1" }, aLoots = new string[0] };
            return null;
        }

        /// <summary>The stock list behind a name of ours, copied under it with everything of ours it leads to. Null when done; otherwise why not.</summary>
        internal string CopyLoot(string name, int depth = 0)
        {
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            Dictionary<string, JsonInteraction> ias = DataHandler.dictInteractions;
            if (name == null || name.IndexOf(Ours, StringComparison.Ordinal) < 0 || Loot.ContainsKey(name)) return null;     // the game's own (ACTMechDestroy), or done
            if (depth > 4) return "the damage loot goes deeper than expected at " + name;
            if (loot.ContainsKey(name)) return "the loot " + name + " is already in the game's data";
            Loot stock;
            string theirs = name.Replace(Ours, Theirs);
            if (!loot.TryGetValue(theirs, out stock) || stock == null) return "the loot " + theirs + " is not in the game's data";
            Loot mine = new Loot { strName = name, strType = stock.strType, aCOs = Mine(stock.aCOs ?? new string[0]), aLoots = Mine(stock.aLoots ?? new string[0]), bSuppress = stock.bSuppress };
            Loot[name] = mine;
            foreach (string[] list in new[] { mine.aCOs, mine.aLoots })
                foreach (string line in list)
                {
                    string head = TankModel.Head(line);
                    if (head == null || head.IndexOf(Ours, StringComparison.Ordinal) < 0) continue;
                    if (stock.strType == "interaction")
                    {
                        if (Ias.ContainsKey(head)) continue;
                        if (ias.ContainsKey(head)) return "the interaction " + head + " is already in the game's data";
                        JsonInteraction ia;
                        if (!ias.TryGetValue(head.Replace(Ours, Theirs), out ia) || ia == null) return "the interaction " + head.Replace(Ours, Theirs) + " is not in the game's data";
                        JsonInteraction copy = ia.Clone();
                        copy.strName = head;
                        copy.objLootModeSwitch = Mine(ia.objLootModeSwitch);
                        copy.objLootModeSwitchThem = Mine(ia.objLootModeSwitchThem);
                        Ias[head] = copy;
                        string why = CopyLoot(copy.objLootModeSwitch, depth + 1);
                        if (why == null) why = CopyLoot(copy.objLootModeSwitchThem, depth + 1);
                        if (why != null) return why;
                    }
                    // A form named among an item list's things is made with the rest; a list it draws on (the parts a scrubber drops as it breaks) is copied too.
                    else if (stock.strType != "item" || list == mine.aLoots && !Cos.Exists(c => c.strName == head))
                    {
                        string why = CopyLoot(head, depth + 1);
                        if (why != null) return why;
                    }
                }
            return null;
        }
    }

    /// <summary>
    /// Torchship's stage A equipment: four sizes of gas tank, designations and marking for station fill (milestone 1),
    /// with the fittings and the L-pump (FittingParts). Made at load, from stock definitions, so a tank goes in, comes
    /// out, breaks and is mended the way a canister does. It is part of the mod in every save: there is no switch.
    /// </summary>
    internal static class Equipment
    {
        internal const string Prefix = "ItmTs", Glow = "ItmLitTs";
        internal const string AnyTank = "IsTsTank";             // on every form of every tank of ours
        internal const string FillMark = "IsTsFillMarked";      // marked for station fill; saved with the vessel, carried through every switch
        internal const string MarkAction = "ACTTsFillMark", UnmarkAction = "ACTTsFillUnmark", Designate = "ACTTsDesignate";
        // The room rules' test for a canister, and the engineering room's test, which asks it. Nothing else in the game's data
        // or code reads the first (Tests/EquipmentTests.cs, section 2), so counting our tanks there changes rooms alone.
        private const string RoomCanister = "TIsCanister", RoomEngineering = "TIsRoomEngineering", RoomTank = "TIsTsCanisterInstalled";
        internal const string MarkableTest = "TIsTsFillMarkable", MarkedTest = "TIsTsFillMarked", DesignatableTest = "TIsTsDesignatable";
        private const string StockFamily = "RTAN2";             // ItmRTAN2 and its forms: what every tank is copied from
        private const string StockMark = "IsRTA";
        private const string PrinterMark = "IsTtPrinter";       // Tinker & Tailor's T-Inker surface printer

        /// <summary>Every picture name (with .png) our definitions ask for: the tanks', the fittings' and the L-pump's.</summary>
        internal static readonly HashSet<string> Pictures = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>The normal map a fitted working part has when more than half worn, by the name of its picture definition; only parts with one are here (WornNormals).</summary>
        internal static readonly Dictionary<string, string> WornNormal = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>A designatable thing: which group it belongs to, which form it is, and what it is designated for.</summary>
        internal sealed class Kind
        {
            internal string Group, Form, Desig;
        }
        /// <summary>Every designatable definition (ours and the stock canisters'), by name.</summary>
        internal static readonly Dictionary<string, Kind> Kinds = new Dictionary<string, Kind>(StringComparer.Ordinal);
        /// <summary>"group|form|designation" to the definition's name.</summary>
        internal static readonly Dictionary<string, string> Defs = new Dictionary<string, string>(StringComparer.Ordinal);

        internal static int Made, Sold;
        private static readonly List<string> NewConds = new List<string>();
        private static JsonCondOwner first;

        internal static string Name(TankSize s, Designation d, string form) { return Prefix + "Tank" + s.Key + d.Key + form; }

        /// <summary>When the game has read its data (and every data mod's), make the tanks. Once per load.</summary>
        internal static void Define()
        {
            try
            {
                if (DataHandler.dictCOs == null || DataHandler.dictItemDefs == null || DataHandler.dictInstallables == null || DataHandler.dictCTs == null
                    || DataHandler.dictLoot == null || DataHandler.dictInteractions == null || DataHandler.dictConds == null) return;
                JsonCondOwner have;
                if (first != null && DataHandler.dictCOs.TryGetValue(first.strName, out have) && ReferenceEquals(have, first)) return;
                string why = Make(true);
                if (why != null) { Made = 0; Sold = 0; HoseParts.Made = 0; CoolantParts.Made = 0; PeroxideParts.Made = 0; ElectrojetParts.Clear(); ScoopParts.Made = 0; ExtractorParts.Made = ExtractorParts.Sold = 0; RailParts.Made = 0; RingParts.Made = 0; Deuterium.Made = 0; ConsoleParts.Made = ConsoleParts.Sold = 0; Plugin.Log.LogWarning("Torchship's tanks are unavailable, and station fill is the game's own: " + why); return; }
                first = DataHandler.dictCOs[Name(TankModel.Sizes[0], TankModel.Designations[0], "")];
                foreach (string c in NewConds) Words(DataHandler.dictConds[c]);
                foreach (string ia in new[] { MarkAction, UnmarkAction }) Words(DataHandler.dictInteractions[ia]);
                foreach (Designation d in TankModel.Designations) Words(DataHandler.dictInteractions[Designate + d.Key]);
                FittingParts.Words();
                Plugin.Log.LogInfo("Tanks: " + Made + " made from the stock N2 canister's definitions; fittings, L-pumps, hoses, coolers and radiators: " + FittingParts.Made
                    + " made from the stock N2 canister's, N2 alarm's, air pump's and cooler's (" + HoseParts.Made + " of them hoses, " + CoolantParts.Made + " coolers, radiators and their parts); sold by " + Sold + " traders.");
                Plugin.Log.LogInfo("Nav consoles: " + ConsoleParts.Made + " forms made from the stock console's; sold by " + ConsoleParts.Sold + " trader" + (ConsoleParts.Sold == 1 ? "" : "s") + ", besides kiosks.");
                Plugin.Log.LogInfo("Peroxide generator, tank, condenser and intake: " + PeroxideParts.Made + " forms made from the stock cooler's, N2 canister's and Kang's.");
                Plugin.Log.LogInfo("Electrojets: " + ElectrojetParts.Made + " forms made from the stock jets' and Kang's; sold by " + ElectrojetParts.Sold + " traders. The stock Chimera is one of them now.");
                Plugin.Log.LogInfo("Atmosphere scoop: " + ScoopParts.Made + " forms made from the stock Kang's.");
                Plugin.Log.LogInfo("Oxygen extractor and gas extractor: " + ExtractorParts.Made + " forms made from the stock contaminant scrubber's; sold by " + ExtractorParts.Sold + " traders.");
                Plugin.Log.LogInfo("The " + RailName.Full + ": " + RailParts.Made + " forms of its parts made from the stock fusion core's and laser array's.");
                Plugin.Log.LogInfo("The " + RingName.Full + ": " + RingParts.Made + " forms of its parts made from the stock fusion core's and laser array's.");
                ShipVariations.Define();
                Availability.Define();
                Yards.Define();
                RingShop.Define();
                Drydock.Define();
                Speak();
            }
            catch (Exception e) { Report.Once("Making Torchship's tanks failed", e); }
        }

        /// <summary>Tells the game how our parts' names read inside a sentence, in the list where it keeps the small-letter form of every name it has used (SpokenNames).</summary>
        internal static void Speak()
        {
            foreach (JsonCondOwner c in DataHandler.dictCOs.Values)
                if (c != null && c.strName != null && c.strName.StartsWith(Prefix, StringComparison.Ordinal) && !string.IsNullOrEmpty(c.strNameShort))
                    GrammarUtils.lowers[c.strNameShort] = SpokenNames.Of(c.strNameShort);
        }

        // The game works out the [us], [is], [them] parts of every action's text once, when it loads its data. Text
        // added after has to go through the same step or it shows raw.
        // Plain reflection, not Harmony's, so tools/torchship-tests.sh can make the tanks without BepInEx's loader.
        private static readonly MethodInfo Prepare = typeof(DataHandler).GetMethod("PrepareInflectedString", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(object), typeof(string) }, null);
        internal static void Words(object o)
        {
            try
            {
                if (Prepare == null || o == null) return;
                JsonInteraction ia = o as JsonInteraction;
                JsonCond c = o as JsonCond;
                if (ia != null)
                {
                    if (!string.IsNullOrEmpty(ia.strDesc)) Prepare.Invoke(null, new object[] { ia, ia.strDesc });
                    if (!string.IsNullOrEmpty(ia.strTooltip)) Prepare.Invoke(null, new object[] { ia, ia.strTooltip });
                }
                else if (c != null && !string.IsNullOrEmpty(c.strDesc)) Prepare.Invoke(null, new object[] { c, c.strDesc });
            }
            catch (Exception e) { Report.Once("Preparing the text of Torchship's actions failed", e); }
        }

        /// <summary>
        /// Makes every tank in the game's data, with the designation and station-fill actions, and with sell puts them on
        /// traders' stock lists. Everything is collected first and added only if all of it can be: null when done,
        /// otherwise why nothing was changed.
        /// </summary>
        internal static string Make(bool sell)
        {
            Dictionary<string, JsonCondOwner> cos = DataHandler.dictCOs;
            Dictionary<string, JsonItemDef> items = DataHandler.dictItemDefs;
            Dictionary<string, JsonCond> conds = DataHandler.dictConds;
            Dictionary<string, CondTrigger> cts = DataHandler.dictCTs;
            Dictionary<string, JsonInteraction> ias = DataHandler.dictInteractions;
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            string firstName = Name(TankModel.Sizes[0], TankModel.Designations[0], "");
            if (cos.ContainsKey(firstName)) return firstName + " is already in the game's data (another mod?)";

            // The stock canister of each designation, for its pictures and to offer its own designation change.
            Dictionary<string, Dictionary<string, JsonItemDef>> stockPics = new Dictionary<string, Dictionary<string, JsonItemDef>>();
            foreach (Designation d in TankModel.Designations)
            {
                Dictionary<string, JsonItemDef> byForm = new Dictionary<string, JsonItemDef>();
                foreach (string f in Family.Forms)
                {
                    JsonCondOwner c; JsonItemDef i;
                    string n = d.StockFamily + f;
                    if (!cos.TryGetValue(n, out c) || c == null) return "the stock canister " + n + " is not in the game's data";
                    if (c.strItemDef == null || !items.TryGetValue(c.strItemDef, out i) || i == null) return n + " has no picture definition in the game's data";
                    byForm[f] = i;
                }
                stockPics[d.Key] = byForm;
            }

            // Conditions: the any-tank mark, a mark for each size, the any-gas designation, and the station-fill mark.
            JsonCond simple;
            if (!conds.TryGetValue(StockMark, out simple) || simple == null) return "the condition " + StockMark + " is not in the game's data";
            JsonCond vesselLike;
            if (!conds.TryGetValue("IsVesselN2", out vesselLike) || vesselLike == null) return "the condition IsVesselN2 is not in the game's data";
            Dictionary<string, JsonCond> newConds = new Dictionary<string, JsonCond>(StringComparer.Ordinal);
            newConds[AnyTank] = Cond(simple, AnyTank, "Torchship Tank", "[us] [is] a gas tank that stands alone, joined to nothing but what it is fitted to.", false, false);
            foreach (TankSize s in TankModel.Sizes)
                newConds[AnyTank + s.Key] = Cond(simple, AnyTank + s.Key, "Tank " + s.Key, "[us] [is] a " + s.Key + " gas tank.", false, false);
            newConds[TankModel.Find("Gas").Mark] = Cond(vesselLike, TankModel.Find("Gas").Mark, "Vessel Any Gas", "[us] [is] a vessel for any gas.", false, true);
            newConds[FillMark] = Cond(vesselLike, FillMark, "Marked for Station Fill", "[us] [is] marked to be filled at a station's refuel kiosk with the gas it is designated for.", true, true);
            foreach (string c in newConds.Keys) if (conds.ContainsKey(c)) return "the condition " + c + " is already in the game's data";

            // Tests for the actions.
            Dictionary<string, CondTrigger> newCts = new Dictionary<string, CondTrigger>(StringComparer.Ordinal);
            newCts[MarkableTest] = Test(MarkableTest, new[] { "IsAirtight" }, new[] { FillMark, "IsDamaged" });
            newCts[MarkedTest] = Test(MarkedTest, new[] { FillMark }, new string[0]);
            newCts[DesignatableTest] = Test(DesignatableTest, new[] { "IsAirtight" }, new[] { "IsDamaged" });
            // A fitted tank of ours, sound, as the room rules count the stock O2, N2 and CO2 canisters (TIsRTAInstalled).
            newCts[RoomTank] = Test(RoomTank, new[] { AnyTank, "IsInstalled" }, new[] { "IsDamaged" });
            CondTrigger roomCanister, roomEngineering;
            if (!cts.TryGetValue(RoomCanister, out roomCanister) || roomCanister == null) return "the test " + RoomCanister + " is not in the game's data";
            if (!cts.TryGetValue(RoomEngineering, out roomEngineering) || roomEngineering == null) return "the test " + RoomEngineering + " is not in the game's data";
            foreach (string t in newCts.Keys) if (cts.ContainsKey(t)) return "the test " + t + " is already in the game's data";

            // The actions: walk up to the tank and do it, as with any control panel, with nothing opened afterwards.
            JsonInteraction panel;
            if (!ias.TryGetValue("GUISensor", out panel) || panel == null) return "the action GUISensor is not in the game's data";
            Dictionary<string, JsonInteraction> newIas = new Dictionary<string, JsonInteraction>(StringComparer.Ordinal);
            newIas[MarkAction] = Action(panel, MarkAction, "Mark for Station Fill", "[us] [is] marking [them] for station fill.",
                "A refuel kiosk fills this with the gas it is designated for, once the tanks joined to the ship's pumps and thrusters are full.", MarkableTest);
            newIas[UnmarkAction] = Action(panel, UnmarkAction, "Unmark for Station Fill", "[us] [is] taking the station fill mark off [them].",
                "A refuel kiosk no longer fills this unless it is joined to a pump or thruster.", MarkedTest);
            foreach (Designation d in TankModel.Designations)
                newIas[Designate + d.Key] = Action(panel, Designate + d.Key, d.Gas == null ? "Designate for Any Gas" : "Designate for " + d.Label,
                    "[us] [is] repainting the markings on [them].",
                    "Repaints the markings so this is designated for " + d.Called + ". What is in it stays in it." + (d.Sold ? "" : " A refuel kiosk does not fill a vessel so designated."),
                    DesignatableTest);
            foreach (string ia in newIas.Keys) if (ias.ContainsKey(ia)) return "the action " + ia + " is already in the game's data";

            // The tanks.
            List<Family> families = new List<Family>();
            HashSet<string> pictures = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, Kind> kinds = new Dictionary<string, Kind>(StringComparer.Ordinal);
            Dictionary<string, string> defs = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (TankSize s in TankModel.Sizes)
                foreach (Designation d in TankModel.Designations)
                {
                    Family fam = new Family(StockFamily, "TsTank" + s.Key + d.Key);
                    string why = fam.Read();
                    if (why != null) return why;
                    fam.Marks[StockMark] = AnyTank + s.Key;
                    fam.Marks["IsVesselN2"] = d.Mark;
                    foreach (string f in Family.Forms)
                    {
                        bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                        string pic = Name(s, d, f);
                        string normal = Prefix + "Tank" + s.Key + (loose ? "Loosen" : "n");
                        string dmgPic = Name(s, d, loose ? "DmgLoose" : "Dmg");
                        // Wholly under the deck, every tile as the stock 7x7's walkable ring: under a floor, walked over, and kept off another tank under it.
                        JsonCondOwner co = s.UnderFloor && !loose
                            ? fam.Form(f, s.W, s.H, pic, normal, dmgPic, TankModel.Footprint(s.W, s.H, "TILSubfloorAdds"),
                                TankModel.Bordered(s.W, s.H, "TILFloor"), TankModel.Bordered(s.W, s.H, "TILSubfloorForbids"))
                            : fam.Form(f, s.W, s.H, pic, normal, dmgPic);
                        co.strNameShort = d.Label + (s.Kind == "Canister" ? " Can" : " Tank");
                        co.strNameFriendly = d.Label + " " + s.Called + (f == "" ? "" : f == "Loose" ? " (Loose)" : f == "Dmg" ? " (Damaged)" : " (Damaged, Loose)");
                        co.strDesc = Describe(s, d);
                        co.aStartingConds = Starting(co.aStartingConds, s, d, loose, damaged);
                        List<string> acts = new List<string>(co.aInteractions);
                        if (!damaged)
                        {
                            if (d.Sold) acts.Add(MarkAction);
                            foreach (Designation other in TankModel.Designations) if (other != d) acts.Add(Designate + other.Key);
                        }
                        acts.Add(UnmarkAction);
                        co.aInteractions = acts.ToArray();
                        pictures.Add(pic + ".png");
                        pictures.Add(normal + ".png");
                        if (!string.IsNullOrEmpty(fam.LikeItem[f].strImgDamaged)) pictures.Add(dmgPic + ".png");
                        if (!damaged)
                        {
                            kinds[co.strName] = new Kind { Group = "TsTank" + s.Key, Form = f, Desig = d.Key };
                            defs["TsTank" + s.Key + "|" + f + "|" + d.Key] = co.strName;
                        }
                    }
                    why = fam.CopyJobs();
                    if (why == null) why = fam.CopyDamage();
                    if (why != null) return why;
                    foreach (JsonCondOwner c in fam.Cos) if (cos.ContainsKey(c.strName) || items.ContainsKey(c.strName)) return c.strName + " is already in the game's data";
                    families.Add(fam);
                }

            // The stock 787-litre canisters take the same designation change, among their own four definitions.
            Dictionary<string, string[]> stockActs = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (Designation d in TankModel.Designations)
                foreach (string f in new[] { "", "Loose" })
                {
                    string n = d.StockFamily + f;
                    JsonCondOwner c = cos[n];
                    List<string> acts = new List<string>(c.aInteractions ?? new string[0]);
                    if (d.Sold && !acts.Contains(MarkAction)) acts.Add(MarkAction);
                    foreach (Designation other in TankModel.Designations) if (other != d && !acts.Contains(Designate + other.Key)) acts.Add(Designate + other.Key);
                    if (!acts.Contains(UnmarkAction)) acts.Add(UnmarkAction);
                    stockActs[n] = acts.ToArray();
                    kinds[n] = new Kind { Group = "Canister", Form = f, Desig = d.Key };
                    defs["Canister|" + f + "|" + d.Key] = n;
                }

            // The fittings and the L-pump, collected the same way; the relief valve's actions go on the tanks and canisters.
            FittingParts.Batch fit = new FittingParts.Batch();
            string notFit = FittingParts.Prepare(fit, families, stockActs);
            if (notFit != null) return notFit;
            foreach (string c in fit.Conds.Keys) if (newConds.ContainsKey(c)) return "the condition " + c + " is made twice";

            // All there: add it.
            foreach (KeyValuePair<string, JsonCond> c in newConds) conds[c.Key] = c.Value;
            foreach (KeyValuePair<string, CondTrigger> t in newCts) cts[t.Key] = t.Value;
            // Our tanks count as canisters when the game names and prices a room. It reads its room kinds after this step
            // (DataHandler.PostModLoadMainThread), so they take the changed tests. The engineering room's is made again
            // because it already holds a copy of the canister test as it was.
            cts[RoomCanister] = Asking(roomCanister, new List<string>(roomCanister.aTriggers) { RoomTank }.ToArray());
            cts[RoomEngineering] = Asking(roomEngineering, roomEngineering.aTriggers);
            foreach (KeyValuePair<string, JsonInteraction> ia in newIas) ias[ia.Key] = ia.Value;
            Made = 0;
            foreach (Family fam in families)
            {
                foreach (JsonCondOwner c in fam.Cos) { cos[c.strName] = c; Made++; }
                foreach (JsonItemDef i in fam.Items) items[i.strName] = i;
                foreach (JsonInstallable j in fam.Jobs) DataHandler.dictInstallables[j.strName] = j;
                foreach (KeyValuePair<string, CondTrigger> t in fam.Cts) cts[t.Key] = t.Value;
                foreach (KeyValuePair<string, Loot> l in fam.Loot) loot[l.Key] = l.Value;
                foreach (KeyValuePair<string, JsonInteraction> ia in fam.Ias) ias[ia.Key] = ia.Value;
            }
            foreach (KeyValuePair<string, string[]> a in stockActs) cos[a.Key].aInteractions = a.Value;
            FittingParts.Add(fit);
            ElectrojetParts.Change();
            NewConds.Clear(); NewConds.AddRange(newConds.Keys);
            Pictures.Clear(); foreach (string p in pictures) Pictures.Add(p); foreach (string p in fit.Pictures) Pictures.Add(p);
            Kinds.Clear(); foreach (KeyValuePair<string, Kind> k in kinds) Kinds[k.Key] = k.Value;
            Defs.Clear(); foreach (KeyValuePair<string, string> k in defs) Defs[k.Key] = k.Value;
            Sold = sell ? Sell() + FittingParts.Sell() : 0;
            ElectrojetParts.Sold = sell ? ElectrojetParts.Sell() : 0;
            ExtractorParts.Sold = sell ? ExtractorParts.Sell() : 0;
            ConsoleParts.Sold = sell ? ConsoleParts.Sell() : 0;
            return null;
        }

        private static JsonCond Cond(JsonCond like, string name, string friendly, string desc, bool persists, bool shown)
        {
            JsonCond c = Family.Copy(like);
            c.replacementValues = new List<TokenData>();
            c.strName = name;
            c.strNameFriendly = friendly;
            c.strDesc = desc;
            c.bPersists = persists;
            c.nDisplaySelf = shown ? like.nDisplaySelf : 0;
            c.nDisplayOther = shown ? like.nDisplayOther : 0;
            return c;
        }

        /// <summary>The same test, asking these tests, each looked up afresh.</summary>
        private static CondTrigger Asking(CondTrigger like, string[] tests)
        {
            return new CondTrigger(like.strName, like.aReqs, like.aForbids, tests, like.aTriggersForbid)
                { strCondName = like.strCondName, bAND = like.bAND, bNOT = like.bNOT, fChance = like.fChance, fCount = like.fCount };
        }

        private static CondTrigger Test(string name, string[] reqs, string[] forbids)
        {
            return new CondTrigger { strName = name, aReqs = reqs, aForbids = forbids, bAND = true };
        }

        private static JsonInteraction Action(JsonInteraction panel, string name, string title, string desc, string tip, string them)
        {
            JsonInteraction mine = panel.Clone();
            mine.strName = name;
            mine.strTitle = title;
            mine.strDesc = desc;
            mine.strTooltip = tip;
            mine.aInverse = new string[0];      // nothing opens
            mine.CTTestThem = them;
            mine.strDuty = null;
            return mine;
        }

        private static string Describe(TankSize s, Designation d)
        {
            string what = s.Kind == "Canister" ? "A compressed gas canister" : s.Kind == "Standing Tank" ? "A standing compressed gas tank"
                : s.Kind == "Long Tank" ? "A long compressed gas tank, lying on its side" : s.UnderFloor ? "A bulk compressed gas tank lying wholly under the deck grating; crew walk over it"
                : "A broad compressed gas tank, braced inside its casing";
            return what + ", " + s.Key + ", holding " + s.Volume.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                + " m3 at 41.4 MPa. Designated for " + d.Called + ". It stands alone: two side by side stay two tanks, joined only by a fitting.";
        }

        /// <summary>
        /// A form's starting conditions: the stock canister's with our size's own volume, mass, price, work and toughness,
        /// and our gas: an installed tank starts full of its gas (O2 or N2), a loose one empty, as the stock big tank does.
        /// </summary>
        private static string[] Starting(string[] stock, TankSize s, Designation d, bool loose, bool damaged)
        {
            List<string> mine = new List<string>();
            bool gas = false;
            foreach (string line in stock ?? new string[0])
            {
                string head = TankModel.Head(line);
                switch (head)
                {
                    case "StatVolume": mine.Add(TankModel.Line(head, s.Volume)); break;
                    case "StatMass": mine.Add(TankModel.Line(head, s.Mass)); break;
                    case "StatBasePrice": mine.Add(TankModel.Line(head, damaged ? s.DamagedPrice : s.Price)); break;
                    case "StatInstallProgressMax":
                    case "StatUninstallProgressMax":
                    case "StatRepairProgressMax": mine.Add(TankModel.Line(head, s.Work(TankModel.Amount(line)))); break;
                    case "StatDamageMax": mine.Add(TankModel.Line(head, s.Toughness)); break;
                    case "StatGasPressureMax": mine.Add(TankModel.Line(head, TankModel.Rating)); break;
                    default:
                        if (head != null && head.StartsWith("StatGasMol", StringComparison.Ordinal))
                        {
                            if (gas) break;
                            gas = true;
                            string g = d.Gas ?? "O2";
                            double n = d.Gas == null ? TankModel.EmptyPlain : damaged ? TankModel.EmptyDamaged : loose ? TankModel.EmptyLoose
                                : d.Sold ? s.FullMols : TankModel.EmptyDamaged;
                            mine.Add(TankModel.Line("StatGasMol" + g, n));
                        }
                        else mine.Add(line);
                        break;
                }
            }
            mine.Add(TankModel.Line(AnyTank, 1));
            return mine.ToArray();
        }

        /// <summary>
        /// Puts our loose tanks on traders' stock lists, each size and designation on a line of its own so it gets its own
        /// roll: the 1x2 and 1x3 wherever a stock loose O2 or N2 canister is sold, the 2x2, 3x5 and 4x4 wherever the big N2
        /// tank is (AvailabilityModel.TankStock). Returns how many lists.
        /// </summary>
        internal static int Sell()
        {
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            int sold = 0;
            foreach (KeyValuePair<string, Loot> l in loot)
            {
                if (l.Value == null || l.Key == null || !l.Key.EndsWith("Inv", StringComparison.Ordinal)) continue;
                bool small = Gives(loot, l.Value, "ItmRTAN2Loose", 0) || Gives(loot, l.Value, "ItmRTAO2Loose", 0);
                bool big = Gives(loot, l.Value, "ItmCanisterN2BigLooseEmpty", 0) || Gives(loot, l.Value, "ItmCanisterN2BigLoose", 0);
                if (!small && !big) continue;
                if (Gives(loot, l.Value, Name(TankModel.Sizes[0], TankModel.Designations[1], "Loose"), 3)) continue;
                List<string> stock = new List<string>(l.Value.aLoots ?? new string[0]);
                foreach (TankSize s in TankModel.Sizes)
                {
                    if (s.Big ? !big : !small) continue;
                    stock.AddRange(AvailabilityModel.TankLines(s.Key));     // the odds are in AvailabilityModel.TankStock
                }
                l.Value.aLoots = stock.ToArray();
                sold++;
            }
            return sold;
        }

        /// <summary>The list can give that thing: it names it, or one of its picks is an item list that can (three deep at most).</summary>
        internal static bool Gives(Dictionary<string, Loot> loot, Loot list, string thing, int depth)
        {
            foreach (string[] lines in new[] { list.aLoots, list.aCOs })
                if (lines != null)
                    foreach (string line in lines)
                        foreach (string pick in (line ?? "").Split('|'))
                        {
                            string head = TankModel.Head(pick);
                            if (head == thing) return true;
                            Loot sub;
                            if (depth < 3 && head != null && loot.TryGetValue(head, out sub) && sub != null && sub != list && sub.strType == "item" && Gives(loot, sub, thing, depth + 1)) return true;
                        }
            return false;
        }

        // ---------------------------------------------------------------- the actions, when carried out

        /// <summary>One of our actions has just been carried out on a vessel.</summary>
        internal static void Done(Interaction ia)
        {
            CondOwner them = ia.objThem, us = ia.objUs;
            if (them == null) return;
            string name = ia.strName;
            if (name == MarkAction) { them.AddCondAmount(FillMark, 1.0 - them.GetCondAmount(FillMark)); return; }
            if (name == UnmarkAction) { them.ZeroCondAmount(FillMark); return; }
            if (!name.StartsWith(Designate, StringComparison.Ordinal)) return;
            string desig = name.Substring(Designate.Length);
            if (PrinterNeeded() && !Holds(us, PrinterMark))
            {
                if (us != null) us.LogMessage(us.strName + " needs a T-Inker surface printer in hand to repaint the markings.", "Neutral", us.strID);
                return;
            }
            CondOwner now = Redesignate(them, desig);
            if (now != null && now != them) ia.objThem = now;
        }

        /// <summary>Tinker &amp; Tailor is loaded, and its printer is a thing in this game's data.</summary>
        private static bool PrinterNeeded()
        {
            return BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.badmojo.ostranauts.tinkertailor") && DataHandler.dictConds != null && DataHandler.dictConds.ContainsKey(PrinterMark);
        }

        private static bool Holds(CondOwner who, string cond) { return Held(who, cond) != null; }

        /// <summary>The first thing with that condition the crew member carries (in hand, or one container down), or null.</summary>
        internal static CondOwner Held(CondOwner who, string cond)
        {
            if (who == null) return null;
            List<CondOwner> carried = who.GetCOs(true, null);
            if (carried == null) return null;
            foreach (CondOwner c in carried)
            {
                if (c == null) continue;
                if (c.HasCond(cond)) return c;
                List<CondOwner> deeper = c.GetCOs(true, null);
                if (deeper != null) foreach (CondOwner inside in deeper) if (inside != null && inside.HasCond(cond)) return inside;
            }
            return null;
        }

        /// <summary>
        /// Swaps a vessel for the same form of the same vessel designated for another gas, keeping what is in it. The
        /// game's own switch carries the gas over, but leaves the new definition's starting gas in it too where the old
        /// vessel had none of that gas (an empty O2 canister switched to N2 would come out full of nitrogen), so every gas
        /// is set back to what the old one held. Returns the new thing, or null if nothing was done.
        /// </summary>
        internal static CondOwner Redesignate(CondOwner co, string desig)
        {
            Kind k;
            string target;
            if (co == null || co.strCODef == null || !Kinds.TryGetValue(co.strCODef, out k)) return null;
            if (!Defs.TryGetValue(k.Group + "|" + k.Form + "|" + desig, out target) || target == co.strCODef) return null;
            Dictionary<string, double> held = Gases(co);
            CondOwner neu = DataHandler.GetCondOwner(target, co.strID);
            if (neu == null) return null;
            co.ModeSwitch(neu, co.tf.position);
            Dictionary<string, double> now = Gases(neu);
            GasContainer gc = neu.GasContainer;
            HashSet<string> all = new HashSet<string>(held.Keys);
            foreach (string g in now.Keys) all.Add(g);
            bool changed = false;
            foreach (string g in all)
            {
                double want, have;
                held.TryGetValue(g, out want);
                now.TryGetValue(g, out have);
                double d = want - have;
                if (Math.Abs(d) < 1e-9) continue;
                if (gc != null) gc.AddGasMols(g.Substring("StatGasMol".Length), d, false);
                else neu.AddCondAmount(g, d);
                changed = true;
            }
            if (changed && gc != null) gc.Run();
            return neu;
        }

        private static Dictionary<string, double> Gases(CondOwner co)
        {
            Dictionary<string, double> gases = new Dictionary<string, double>(StringComparer.Ordinal);
            if (co == null || co.mapConds == null) return gases;
            foreach (string c in co.mapConds.Keys)
                if (c.StartsWith("StatGasMol", StringComparison.Ordinal) && c != "StatGasMolTotal") gases[c] = co.GetCondAmount(c);
            return gases;
        }

        // ---------------------------------------------------------------- pictures

        /// <summary>
        /// One of our pictures, the first time the game asks for it: a PNG of that name in BepInEx/plugins/Torchship
        /// (so new art can be tried without a build), else the one built into the mod from Torchship/res. Every picture
        /// our definitions ask for is built in (tools/torchship-tests.sh checks), so nothing is stretched from stock.
        /// </summary>
        internal static void Picture(string asked, bool norm)
        {
            if (DataHandler.dictImages == null || !OurPicture(asked)) return;
            Texture2D had;
            if (DataHandler.dictImages.TryGetValue(asked, out had) && had != null) return;
            Texture2D made = HeaterPipes.Picture(asked, norm) ?? DrydockDeck.Picture(asked, norm);
            if (made != null) { made.name = asked; DataHandler.dictImages[asked] = made; return; }
            byte[] data = Art(asked.StartsWith(AirDataChip.Folder, StringComparison.Ordinal) ? asked.Substring(AirDataChip.Folder.Length) : asked);
            // A hose's coil and path pieces in its colour: made from the grey art, multiplied by the colour.
            string file = null; HoseColour colour = null; double shade = 1.0;
            bool tint = data == null && !norm && HoseModel.Untint(asked, out file, out colour, out shade) && (data = Art(file + ".png")) != null;
            if (data == null) return;
            Texture2D tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
            tex.LoadImage(data);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            if (tint)
            {
                Color32[] px = tex.GetPixels32();
                byte[] raw = new byte[px.Length * 4];
                for (int i = 0; i < px.Length; i++) { raw[4 * i] = px[i].r; raw[4 * i + 1] = px[i].g; raw[4 * i + 2] = px[i].b; raw[4 * i + 3] = px[i].a; }
                HoseModel.Tint(raw, colour, shade);
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(raw[4 * i], raw[4 * i + 1], raw[4 * i + 2], raw[4 * i + 3]);
                tex.SetPixels32(px);
                tex.Apply();
            }
            if (norm) tex = ShaderSetup.NormalPNGtoDXTnm(tex);
            tex.name = asked;
            DataHandler.dictImages[asked] = tex;
        }

        /// <summary>A name of ours: a part's picture, the glow laid over one, or a nav module's.</summary>
        internal static bool OurPicture(string asked) { return asked != null && (asked.StartsWith(Prefix, StringComparison.Ordinal) || asked.StartsWith(Glow, StringComparison.Ordinal) || asked.StartsWith(AirDataChip.Folder + AirDataChip.Item, StringComparison.Ordinal) || asked.StartsWith(AirDataChip.Folder + ApproachChip.Item, StringComparison.Ordinal) || asked.StartsWith(AirDataChip.Folder + NavMods.CruiseChip.Item, StringComparison.Ordinal) || asked.StartsWith(AirDataChip.Folder + NavMods.ArriveChip.Item, StringComparison.Ordinal)); }

        private static readonly Dictionary<string, byte[]> art = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        internal static byte[] Art(string asked)
        {
            byte[] data;
            if (art.TryGetValue(asked, out data)) return data;
            try
            {
                string folder = BepInEx.Paths.PluginPath, file = folder == null ? null : System.IO.Path.Combine(System.IO.Path.Combine(folder, "Torchship"), asked);
                if (file != null && System.IO.File.Exists(file)) data = System.IO.File.ReadAllBytes(file);
            }
            catch (Exception e) { Report.Once("Reading a picture from BepInEx/plugins/Torchship failed", e); }
            if (data == null)
                using (System.IO.Stream s = typeof(Equipment).Assembly.GetManifestResourceStream(asked))
                    if (s != null) { data = new byte[s.Length]; s.Read(data, 0, data.Length); }
            art[asked] = data;
            return data;
        }
    }

    /// <summary>
    /// When the game has read its data, make the equipment. After Ad Aspera's own step here, which reweighs the stock gas
    /// vessels: a refit's mass counts the ones it takes out at those weights. Before Quartermaster's, which up to its version
    /// 0.6.3 made the primary airlock's loose form itself, and lets it be when it finds one.
    /// </summary>
    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    [HarmonyAfter("com.badmojo.ostranauts.adaspera")]
    [HarmonyBefore("com.badmojo.ostranauts.quartermaster")]
    internal static class EquipmentData
    {
        private static void Postfix()
        {
            try { Airlocks.Ready(); }
            catch (Exception e) { Report.Once("Setting up the primary airlock at load failed", e); }
            Equipment.Define();
            try { AirDataChip.Define(); }
            catch (Exception e) { Report.Once("Making the Air Data module failed", e); }
            try { ApproachChip.Define(); }
            catch (Exception e) { Report.Once("Making the Approach View module failed", e); }
        }
    }

    /// <summary>Our pictures, as the game loads them.</summary>
    [HarmonyPatch(typeof(DataHandler), "LoadPNG", new[] { typeof(string), typeof(bool), typeof(bool) })]
    internal static class EquipmentPictures
    {
        private static void Prefix(string strFileName, bool bNorm)
        {
            try { Equipment.Picture(strFileName, bNorm); }
            catch (Exception e) { Report.Once("Making one of Torchship's tank pictures failed", e); }
        }
    }

    /// <summary>When one of the equipment's actions is carried out, do what it stands for.</summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class EquipmentActions
    {
        private static void Postfix(Interaction __instance, bool isCancelIa)
        {
            try
            {
                if (isCancelIa || __instance == null || __instance.strName == null) return;
                string name = __instance.strName;
                if (name.Length < 6 || name[3] != 'T' || name[4] != 's' || !name.StartsWith("ACTTs", StringComparison.Ordinal)) return;   // not ours: kept cheap
                if (name == Equipment.MarkAction || name == Equipment.UnmarkAction || name.StartsWith(Equipment.Designate, StringComparison.Ordinal))
                    Equipment.Done(__instance);
                else if (name.StartsWith(CoolantParts.EvapAction, StringComparison.Ordinal)) Coolant.Done(__instance);
                else if (name.StartsWith(CoolantParts.PickAction, StringComparison.Ordinal)) CoolantPick.Done(__instance);
                else if (name.StartsWith(PeroxideParts.Action, StringComparison.Ordinal)) Peroxide.Done(__instance);
                else if (name.StartsWith(ElectrojetParts.Mode, StringComparison.Ordinal)) Electrojets.Done(__instance);
                else if (name.StartsWith(ScoopParts.Action, StringComparison.Ordinal)) Scoops.Done(__instance);
                else if (name.StartsWith(ExtractorParts.Action, StringComparison.Ordinal)) Extractors.Done(__instance);
                else Fittings.Done(__instance);
            }
            catch (Exception e) { Report.Once("One of Torchship's tank actions failed", e); }
        }
    }
}
