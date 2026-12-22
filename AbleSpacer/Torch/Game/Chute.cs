using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace AbleSpacer
{
    /// <summary>
    /// The garbage chute: a hatch in the bulkhead that throws what is in it out of the ship. Made at load from the stock
    /// Bulkhead Bin 2x's own definitions, as the tool rack is from the Bulkhead Bin 3x, so it hangs, comes down, breaks and
    /// is mended as the bin does. It needs open space beyond its wall.
    ///
    /// You put things in as into any bin; "Dump", a lever somebody is told to work, sends them out, gone for good. Nothing
    /// else empties it, and nothing is ever stored in it by anyone or anything but the player's own hand (and Quartermaster's
    /// rubbish runs): it is not a container, a bin or storage furniture by the game's marks (IsContainer, IsStorageBin,
    /// IsStorageFurniture: a plot's tape hidden in a container aboard, a cabin's storage, goods delivered), and it carries
    /// the stock mark the toilet has, IsNotValidDrop, which keeps hauled goods, deliveries and things put down nearby out
    /// of it. Every form carries IsAsRubbishChute, so another mod can know it by its data.
    /// </summary>
    internal static class Chute
    {
        internal const string Name = "ItmAsRubbishChute01", Mark = "IsAsRubbishChute";
        internal const string DumpIa = "ASDumpChute", Ready = "TIsAsRubbishChuteReady", OuterForbids = "TILAsRubbishChuteForbids";
        private const string Theirs = "StorageBin2x101", Ours = "AsRubbishChute01", TheirMark = "IsStorageBin2x1", Lever = "ACTPryOpen";
        /// <summary>The stock mark for a container nothing may be dropped or delivered into (the toilet's).</summary>
        internal const string NoDrop = "IsNotValidDrop";
        internal const int Squares = 3;
        internal const double Price = 1150.0, DamagedPrice = 257.0, Mass = 24.0;     // damaged: in the bin's proportion (197 to 882)
        /// <summary>The lever takes five seconds, in the game's hours.</summary>
        internal const double LeverHours = 5.0 / 3600.0;
        private const string Sound = "ItmDockSys02OpenSound";
        private const string Desc = "A hatch through the hull with a hopper on the inside: rubbish goes in at the lip, and a pull on the lever blows it out into space with a breath of the room's air. Fits only where there is nothing but space on the far side of the wall.";
        /// <summary>The squares beyond the wall, one behind each half of the hatch, in the item's own pixels (16 a square); they turn with it.</summary>
        internal static readonly string[] OutPoints = { "asOutL", "asOutR" };
        private static readonly string[] OutLines = { "asOutL,-8,24", "asOutR,8,24" };
        /// <summary>What may not be beyond the wall: whatever makes a square part of a ship (the game's TIsShipTile), and sealed floor.</summary>
        internal static readonly string[] Outer = { "IsFloor", "IsFloorSealed", "IsWall", "IsPortal", "IsFixture", "IsObstruction" };
        /// <summary>The bin's marks that would have the game or a mod use it as somewhere to keep things.</summary>
        internal static readonly string[] NotStorage = { "IsContainer", "IsStorageBin", "IsStorageFurniture" };

        private static readonly Refit Kit = new Refit(Name, Theirs, Ours, TheirMark, Mark, "IsStorageBin", "the Bulkhead Bin 2x", "bin");
        private static JsonCondOwner made;
        internal static int Sold, Jobs;

        /// <summary>A chute in any of its four forms.</summary>
        internal static bool Is(CondOwner co) { return co != null && co.strCODef != null && co.strCODef.StartsWith(Name, StringComparison.Ordinal); }

        /// <summary>In a chute, in a bag in a chute, and so on.</summary>
        internal static bool Holds(CondOwner co)
        {
            for (CondOwner p = co != null ? co.objCOParent : null; p != null; p = p.objCOParent) if (Is(p)) return true;
            return false;
        }

        internal static void Picture(string asked, bool norm) { Kit.Picture(asked, norm); }

        // ---- the definitions ----
        internal static void Define()
        {
            try
            {
                if (DataHandler.dictCOs == null || DataHandler.dictItemDefs == null || DataHandler.dictInstallables == null || DataHandler.dictCTs == null
                    || DataHandler.dictLoot == null || DataHandler.dictInteractions == null || DataHandler.dictConds == null) return;
                JsonCondOwner have;
                if (made != null && DataHandler.dictCOs.TryGetValue(Name, out have) && ReferenceEquals(have, made)) return;
                string why = Make(Plugin.ChutesSold.Value);
                if (why != null) { Plugin.Log.LogWarning("The garbage chute is unavailable: " + why); return; }
                made = DataHandler.dictCOs[Name];
                foreach (JsonInteraction ia in Kit.Switches) Words.Parse(ia, ia.strDesc);
                JsonInteraction dump = DataHandler.dictInteractions[DumpIa];
                Words.Parse(dump, dump.strDesc);
                Plugin.Log.LogInfo("Garbage chute: " + Name + " made from the Bulkhead Bin 2x, with " + Jobs + " jobs; "
                    + (Plugin.ChutesSold.Value ? "sold by " + Sold + " traders that sell the bin." : "not sold (ChutesSold is off)."));
            }
            catch (Exception e) { Plugin.Once("Making the garbage chute failed", e); }
        }

        /// <summary>Makes the chute in the game's data, from the Bulkhead Bin 2x's. Null when done; otherwise why nothing was changed.</summary>
        internal static string Make(bool sell)
        {
            Dictionary<string, JsonCondOwner> cos = DataHandler.dictCOs;
            Dictionary<string, CondTrigger> cts = DataHandler.dictCTs;
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            Dictionary<string, JsonInteraction> ias = DataHandler.dictInteractions;
            if (cos.ContainsKey(Name)) return Name + " is already in the game's data (another mod?)";
            string why = Kit.ReadForms();
            if (why != null) return why;
            JsonCond markLike = Kit.MarkLike();
            if (markLike == null) return "the condition " + TheirMark + " is not in the game's data";
            if (!cts.ContainsKey("TIsFitContainerSolid")) return "the test TIsFitContainerSolid is not in the game's data";
            JsonInteraction leverLike;
            if (!ias.TryGetValue(Lever, out leverLike) || leverLike == null) return "the action " + Lever + " is not in the game's data";
            if (ias.ContainsKey(DumpIa)) return "the action " + DumpIa + " is already in the game's data";
            if (cts.ContainsKey(Ready)) return "the test " + Ready + " is already in the game's data";
            if (loot.ContainsKey(OuterForbids)) return "the tile list " + OuterForbids + " is already in the game's data";
            foreach (string c in Outer) if (!DataHandler.dictConds.ContainsKey(c)) return "the condition " + c + " is not in the game's data";
            if (!DataHandler.dictConds.ContainsKey(NoDrop)) return "the condition " + NoDrop + " is not in the game's data";

            List<JsonInstallable> newJobs = new List<JsonInstallable>();
            Dictionary<string, CondTrigger> newCts = new Dictionary<string, CondTrigger>(StringComparer.Ordinal);
            why = Kit.CopyJobs(newJobs, newCts);
            if (why != null) return why;

            // The chute in its four forms, and its pictures.
            Dictionary<string, JsonCondOwner> newCos = new Dictionary<string, JsonCondOwner>(StringComparer.Ordinal);
            Dictionary<string, JsonItemDef> newItems = new Dictionary<string, JsonItemDef>(StringComparer.Ordinal);
            Kit.StandIn.Clear();
            foreach (string f in Refit.Forms)
            {
                JsonCondOwner stock = Kit.Like[f];
                JsonCondOwner mine = Refit.Copy(stock);
                if (Refit.JobActions != null) Refit.JobActions.SetValue(mine, null);
                bool damaged = f.StartsWith("Dmg", StringComparison.Ordinal), fitted = f == "" || f == "Dmg";
                mine.strName = Kit.Mine(stock.strName);
                mine.strCODef = null;
                mine.strItemDef = mine.strName;
                mine.strNameFriendly = (stock.strNameFriendly ?? "Bulkhead Bin 2x").Replace("Bulkhead Bin 2x", "Garbage Chute");
                mine.strNameShort = "Chute";
                mine.strDesc = Desc;
                List<string> conds = new List<string>();
                foreach (string c in stock.aStartingConds ?? new string[0])
                {
                    string head = Refit.Head(c);
                    if (Array.IndexOf(NotStorage, head) >= 0) continue;
                    if (head == TheirMark) conds.Add(Mark + "=1.0x1");
                    else if (head == "StatBasePrice") conds.Add("StatBasePrice=1.0x" + (damaged ? DamagedPrice : Price).ToString("0.00", CultureInfo.InvariantCulture));
                    else if (head == "StatMass") conds.Add("StatMass=1.0x" + Mass.ToString("0.0", CultureInfo.InvariantCulture));
                    else conds.Add(c);
                }
                conds.Add(NoDrop + "=1.0x1");
                mine.aStartingConds = conds.ToArray();
                mine.strContainerCT = "TIsFitContainerSolid";
                mine.nContainerWidth = Squares;
                mine.nContainerHeight = Squares;
                List<string> acts = new List<string>(stock.aInteractions ?? new string[0]);
                if (f == "") acts.Add(DumpIa);                          // fitted and undamaged only
                mine.aInteractions = acts.ToArray();
                mine.aUpdateCommands = Kit.Mine(stock.aUpdateCommands);
                List<string> points = new List<string>(stock.mapPoints ?? new string[0]);
                if (fitted) points.AddRange(OutLines);
                mine.mapPoints = points.ToArray();
                mine.mapSlotEffects = stock.mapSlotEffects != null ? (string[])stock.mapSlotEffects.Clone() : null;
                mine.strPortraitImg = Kit.Pic(stock.strPortraitImg);
                if (f == "") mine.strAudioEmitter = Sound;              // played when it dumps
                JsonItemDef item = Kit.CopyItem(f, mine.strName);
                if (fitted && !NeedsSpace(item)) return "the Bulkhead Bin 2x's tiles (" + item.strName + ") are not two squares by two, on a wall";
                newCos[mine.strName] = mine;
                newItems[mine.strName] = item;
            }

            // Its damage, as the bin's.
            Dictionary<string, Loot> newLoot = new Dictionary<string, Loot>(StringComparer.Ordinal);
            Dictionary<string, JsonInteraction> newIas = new Dictionary<string, JsonInteraction>(StringComparer.Ordinal);
            why = Kit.CopyDamage(newCos.Values, newLoot, newIas);
            if (why != null) return why;
            foreach (Loot l in newLoot.Values)
                foreach (string line in l.aCOs)
                {
                    string head = Refit.Head(line);
                    if (l.strType == "item" && head != null && !cos.ContainsKey(head) && !newCos.ContainsKey(head)) return "the loot " + l.strName + " would give " + head + ", which does not exist";
                }
            List<string> beyond = new List<string>();
            foreach (string c in Outer) beyond.Add(c + "=1.0x1");
            newLoot[OuterForbids] = new Loot { strName = OuterForbids, strType = "condition", aCOs = beyond.ToArray(), aLoots = new string[0] };

            // The lever: worked by hand at the use point, as prying a door is, on an order only. bNoRemember keeps it out
            // of the habits the game picks idle actions from.
            JsonInteraction dump = Refit.Copy(leverLike);
            dump.strName = DumpIa;
            dump.strTitle = "Dump";
            dump.strDesc = "[us] [works] the lever on [them].";
            dump.strTooltip = "Irretrievably ejects the contents into space.";
            dump.strAnim = "Use";
            dump.fDuration = LeverHours;
            dump.aInverse = null;
            dump.aLootItms = null;
            dump.CTTestThem = Ready;
            dump.nLogging = 0;                                          // one line in the log, ours, when it is done
            dump.bNoRemember = true;

            JsonCond mark = Refit.Copy(markLike);
            mark.strName = Mark;
            mark.strNameFriendly = "Garbage Chute";
            mark.strDesc = "[us] [is] a garbage chute.";

            // All there: put it in.
            DataHandler.dictConds[Mark] = mark;
            foreach (KeyValuePair<string, CondTrigger> t in newCts) cts[t.Key] = t.Value;
            cts[Ready] = new CondTrigger(Ready, new[] { Mark, "IsInstalled" }, new[] { "IsDamaged" }, null, null);
            foreach (KeyValuePair<string, JsonItemDef> i in newItems) DataHandler.dictItemDefs[i.Key] = i.Value;
            foreach (KeyValuePair<string, JsonCondOwner> c in newCos) cos[c.Key] = c.Value;
            Kit.Switches.Clear();
            foreach (KeyValuePair<string, JsonInteraction> i in newIas) { ias[i.Key] = i.Value; Kit.Switches.Add(i.Value); }
            ias[DumpIa] = dump;
            foreach (KeyValuePair<string, Loot> l in newLoot) loot[l.Key] = l.Value;
            foreach (JsonInstallable job in newJobs) DataHandler.dictInstallables[job.strName] = job;
            Jobs = newJobs.Count;
            Sold = sell ? Kit.Sell() : 0;
            return null;
        }

        /// <summary>
        /// A fitted form's tiles (the bin's: two squares by two with a border of one, the top row beyond the wall): nothing
        /// of a ship may be beyond the wall. False, and nothing changed, if the bin is not laid out as expected.
        /// </summary>
        internal static bool NeedsSpace(JsonItemDef item)
        {
            const int w = 4;
            if (item.nCols != 2 || item.aSocketForbids == null || item.aSocketForbids.Length != w * 4 || item.aSocketReqs == null || item.aSocketReqs.Length != w * 4) return false;
            for (int k = 1; k <= 2; k++) if (item.aSocketReqs[w + k] != "TILWall" || item.aSocketReqs[2 * w + k] != "TILFloor" || item.aSocketForbids[k] != "Blank") return false;
            for (int k = 1; k <= 2; k++) item.aSocketForbids[k] = OuterForbids;
            return true;
        }

        // ---- the lever ----
        /// <summary>
        /// Why this chute will not dump now, in words for the player, or null if it will. Asked when the order is given
        /// (the hull, the dock and what is inside can change after it was fitted) and again when the lever is pulled.
        /// </summary>
        internal static string Refuses(CondOwner chute)
        {
            if (chute == null || chute.bDestroyed || chute.ship == null || chute.objContainer == null || !chute.HasCond("IsInstalled")) return "the chute is not fitted.";
            if (chute.HasCond("IsDamaged")) return "the chute is damaged.";
            List<CondOwner> stay, go = Contents(chute, out stay);
            if (go.Count == 0) return stay.Count == 0 ? "the chute is empty." : "there is nothing in the chute to throw away: " + Listed(stay) + " may still matter to somebody.";
            Ship ship = chute.ship;
            if (ship.IsDockedWithAStation() || ship.IsStation()) return "not while docked with a station.";
            if (ship.InAtmo) return "not in an atmosphere.";
            foreach (string p in OutPoints)
            {
                Vector2 at = chute.GetPos(p);
                if (!Open(ship.GetTileAtWorldCoords1(at.x, at.y, true))) return "the far side of the wall is not open to space.";
            }
            return null;
        }

        /// <summary>
        /// Open to space, by the test the game jettisons bodies by (TileUtils.IsExposedToSpace, for one square): not part
        /// of any ship, or a square marked as outside. No square at all is off the edge of every ship: open.
        /// </summary>
        internal static bool Open(Tile t)
        {
            if (t == null || t.coProps == null) return true;
            return !TileUtils.CTShipTile.Triggered(t.coProps) || t.coProps.HasCond("IsEVATile");
        }

        /// <summary>What a dump throws out, each with what is in it or stacked with it, and what it leaves: quest items, and anything holding one.</summary>
        internal static List<CondOwner> Contents(CondOwner chute, out List<CondOwner> stay)
        {
            List<CondOwner> go = new List<CondOwner>();
            stay = new List<CondOwner>();
            if (chute == null || chute.objContainer == null) return go;
            foreach (CondOwner c in new List<CondOwner>(chute.objContainer.ContainedCOs))
            {
                if (c == null || c.bDestroyed || c.objCOParent != chute || c.coStackHead != null) continue;
                (Matters(c) ? stay : go).Add(c);
            }
            return go;
        }

        private static bool Matters(CondOwner co)
        {
            if (Quest(co)) return true;
            if (co.aStack != null) foreach (CondOwner s in co.aStack) if (Quest(s)) return true;
            List<CondOwner> inside = co.GetCOs(true, null);
            if (inside != null) foreach (CondOwner i in inside) if (Quest(i)) return true;
            return false;
        }

        private static bool Quest(CondOwner co) { return co != null && Quest(co.strCODef, co.strName, co.mapConds != null ? co.mapConds.Keys : null); }

        /// <summary>
        /// A quest item, by the game's own naming: "Plot_" at the start of its name or "PLOT_" within it, or a condition
        /// starting IsPlot or Plot_ (in any case); and the old videotape a story starts from.
        /// Not IsPlot_Meat_Significant alone: that one is on every scrap of the meat trade, empty packaging and ready meals
        /// included.
        /// </summary>
        internal static bool Quest(string def, string name, IEnumerable<string> conds)
        {
            foreach (string n in new[] { def, name }) if (n != null && n.IndexOf("plot_", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (conds != null)
                foreach (string c in conds)
                    if (c != null && c != "IsPlot_Meat_Significant" && (c == "IsVideotape" || c.StartsWith("IsPlot", StringComparison.OrdinalIgnoreCase) || c.StartsWith("Plot_", StringComparison.OrdinalIgnoreCase))) return true;
            return false;
        }

        /// <summary>The lever is pulled: everything but quest items goes, with a breath of the room's air. True if anything went.</summary>
        internal static bool Dump(CondOwner who, CondOwner chute)
        {
            string no = Refuses(chute);
            if (no != null) { Say(who, "Cannot dump: " + no, "Bad"); return false; }
            List<CondOwner> stay, go = Contents(chute, out stay);          // the whole list first: taking one out changes what is inside
            string gone = Listed(go);
            foreach (CondOwner c in go)
            {
                c.RemoveFromCurrentHome();
                CrewSim.objInstance.ScheduleCODestruction(c);              // as the game jettisons a body, what it holds included
            }
            chute.objContainer.Redraw();
            Vent(chute, Plugin.ChuteAirPerDump.Value);
            Say(who, (who != null ? who.FriendlyName : "Somebody") + " dumped " + gone + " into space." + (stay.Count > 0 ? " Left in the chute: " + Listed(stay) + "." : ""), "Neutral");
            AudioEmitter sound = chute.GetComponent<AudioEmitter>();
            if (sound != null) sound.StartTrans();
            return true;
        }

        /// <summary>That volume of the room's air goes with it: that share of the room's gas, whatever its pressure. Nothing from an airless room.</summary>
        internal static double Vent(CondOwner chute, double volume)
        {
            if (volume <= 0.0 || chute.ship == null) return 0.0;
            Room room = chute.ship.GetRoomAtWorldCoords1(chute.GetPos("use"), false);
            if (room == null || room.Void || room.CO == null || room.CO.GasContainer == null) return 0.0;
            double share = Share(volume, room.CO.GetCondAmount("StatVolume")), mass = room.CO.GasContainer.Mass;
            return share > 0.0 && mass > 0.0 ? room.CO.GasContainer.RemoveGasMass(share * mass) : 0.0;
        }

        /// <summary>The share of a room's gas in that volume of it, from 0 to 1; 0 for a room open to space (the game gives it a volume beyond reason).</summary>
        internal static double Share(double volume, double room) { return volume <= 0.0 || room <= 0.0 || room > 1e50 ? 0.0 : Math.Min(1.0, volume / room); }

        /// <summary>"3 Gangue, Scrap Trash and 2 others": a stack counted whole, the first few kinds by name.</summary>
        private static string Listed(List<CondOwner> things)
        {
            List<string> names = new List<string>();
            Dictionary<string, int> count = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (CondOwner c in things)
            {
                string n = c.ShortName ?? c.strName ?? "something";
                int had;
                if (!count.TryGetValue(n, out had)) names.Add(n);
                count[n] = had + 1 + (c.aStack != null ? c.aStack.Count : 0);
            }
            return Listed(names, count);
        }

        internal static string Listed(List<string> names, Dictionary<string, int> count)
        {
            const int Most = 4;
            List<string> said = new List<string>();
            int others = 0;
            for (int i = 0; i < names.Count; i++)
                if (i < Most || names.Count == Most + 1) said.Add(count[names[i]] > 1 ? count[names[i]] + " " + names[i] : names[i]);
                else others += count[names[i]];
            if (others > 0) said.Add(others + " other things");
            if (said.Count == 0) return "nothing";
            string last = said[said.Count - 1];
            said.RemoveAt(said.Count - 1);
            return said.Count == 0 ? last : string.Join(", ", said.ToArray()) + " and " + last;
        }

        internal static void Say(CondOwner who, string what, string colour)
        {
            if (who != null) who.LogMessage(what, colour, who.strName);
            Plugin.Log.LogInfo("Garbage chute: " + (who != null ? who.strName + ": " : "") + what);
        }
    }

    /// <summary>
    /// "Dump" chosen from the menu: if the chute would refuse now, it says why there and then and no order is given. The
    /// game would otherwise walk someone over, or list a job that waits and is done once the reason has gone.
    /// </summary>
    [HarmonyPatch(typeof(RadialContextMenuObject), "ProcessInteraction", new[] { typeof(Interaction) })]
    internal static class ChuteOrdered
    {
        private static bool Prefix(Interaction interaction)
        {
            try
            {
                if (interaction == null || interaction.strName != Chute.DumpIa) return true;
                string no = Chute.Refuses(interaction.objThem);
                if (no == null) return true;
                Chute.Say(interaction.objUs, "Cannot dump: " + no, "Bad");
                return false;
            }
            catch (Exception e) { Plugin.Once("Checking a garbage chute failed", e); return true; }
        }
    }

    /// <summary>The lever pulled to the end.</summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class ChuteDumped
    {
        private static void Postfix(Interaction __instance, bool isCancelIa)
        {
            try { if (!isCancelIa && __instance != null && __instance.strName == Chute.DumpIa) Chute.Dump(__instance.objUs, __instance.objThem); }
            catch (Exception e) { Plugin.Once("Dumping a garbage chute failed", e); }
        }
    }

    /// <summary>Nobody on auto-task repairs or restores what has been thrown away (see RepairInStorage).</summary>
    [HarmonyPatch(typeof(CondOwner), "InsertUndamage")]
    internal static class ChuteNotMended
    {
        private static bool Prefix(CondOwner co)
        {
            try { return !Chute.Holds(co); }
            catch (Exception e) { Plugin.Once("Checking for a thing in a garbage chute failed", e); return true; }
        }
    }
}
