using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace AbleSpacer
{
    /// <summary>
    /// The garbage furnace: a shredder and an electric furnace on an outer wall, its exhaust through the hull. Made at load
    /// from the stock Bulkhead Bin 2x's own definitions, as the tool rack is from the Bulkhead Bin 3x, so it hangs, comes
    /// down, breaks and is mended as the bin does. It needs open space beyond its wall for the exhaust.
    ///
    /// You put things in as into any bin. "Burn", which somebody is told to do, shreds what is in the hopper at once, gone
    /// for good, and leaves the furnace that much to burn: one number on the item, in kWh, that the game saves with it. It
    /// goes down by the power the furnace is given and by nothing else, so a power cut stops the burn where it is and a
    /// weak supply only makes it slow. Nothing solid leaves the ship.
    ///
    /// Nothing is ever stored in it by anyone or anything but the player's own hand (and Quartermaster's rubbish runs): it
    /// is not a container, a bin or storage furniture by the game's marks (IsContainer, IsStorageBin, IsStorageFurniture: a
    /// plot's tape hidden in a container aboard, a cabin's storage, goods delivered), and it carries the stock mark the
    /// toilet has, IsNotValidDrop, which keeps hauled goods, deliveries and things put down nearby out of it. Every form
    /// carries IsAsWasteFurnace, so another mod can know it by its data.
    /// </summary>
    internal static class Furnace
    {
        internal const string Name = "ItmAsWasteFurnace01", Mark = "IsAsWasteFurnace";
        internal const string BurnIa = "ASBurnWaste", Ready = "TIsAsWasteFurnaceReady", OuterForbids = "TILAsWasteFurnaceForbids";
        /// <summary>What is still to be burned, in kWh of power to come; and shown while it burns.</summary>
        internal const string Left = "StatAsWasteFurnaceLeft", Burning = "IsAsWasteFurnaceBurning";
        /// <summary>Its power, its light and its sounds in the game's data.</summary>
        internal const string Power = "AsWasteFurnace01", Lit = Name + "Burn";
        private const string Theirs = "StorageBin2x101", Ours = "AsWasteFurnace01", TheirMark = "IsStorageBin2x1", ByHand = "ACTPryOpen";
        private const string LeftLike = "StatPower", BurningLike = "IsTurboOn";
        /// <summary>The stock mark for a container nothing may be dropped or delivered into (the toilet's).</summary>
        internal const string NoDrop = "IsNotValidDrop";
        internal const int Squares = 3;
        internal const double Price = 2900.0, DamagedPrice = 648.0, Mass = 60.0;     // damaged: in the bin's proportion (197 to 882)
        /// <summary>Starting it takes five seconds, in the game's hours.</summary>
        internal const double StartHours = 5.0 / 3600.0;
        /// <summary>What it draws while it burns, in kW (the game's stored power is in kWh); what heating it up takes, in kWh, whatever is in it.</summary>
        internal const double Draw = 36.0, WarmUp = 0.3;
        /// <summary>The share of a full battery's charge it leaves in each battery it draws on.</summary>
        internal const double Reserve = 0.1;
        private const string Desc = "Toothed rollers over an electric furnace: rubbish goes in at the hopper, is shredded, burned to gas and vented through the hull, so nothing solid is left drifting outside. Rock takes a great deal of power, packaging next to none. Fits only where there is nothing but space on the far side of the wall, and needs a power conduit under it.";
        /// <summary>The squares beyond the wall, one behind each half of it, in the item's own pixels (16 a square); they turn with it.</summary>
        internal static readonly string[] OutPoints = { "asOutL", "asOutR" };
        private static readonly string[] OutLines = { "asOutL,-8,24", "asOutR,8,24" };
        /// <summary>The squares a conduit can feed it from: all four it covers, the wall's two first.</summary>
        internal static readonly string[] PowerPoints = { "asPowA", "asPowB", "asPowC", "asPowD" };
        private static readonly string[] PowerLines = { "asPowA,-8,8", "asPowB,8,8", "asPowC,-8,-8", "asPowD,8,-8" };
        /// <summary>What may not be beyond the wall: whatever makes a square part of a ship (the game's TIsShipTile), and sealed floor.</summary>
        internal static readonly string[] Outer = { "IsFloor", "IsFloorSealed", "IsWall", "IsPortal", "IsFixture", "IsObstruction" };
        /// <summary>The bin's marks that would have the game or a mod use it as somewhere to keep things.</summary>
        internal static readonly string[] NotStorage = { "IsContainer", "IsStorageBin", "IsStorageFurniture" };

        private static readonly Refit Kit = new Refit(Name, Theirs, Ours, TheirMark, Mark, "IsStorageBin", "the Bulkhead Bin 2x", "bin");
        private static JsonCondOwner made;
        internal static int Sold, Jobs;

        /// <summary>A furnace in any of its four forms.</summary>
        internal static bool Is(CondOwner co) { return co != null && co.strCODef != null && co.strCODef.StartsWith(Name, StringComparison.Ordinal); }

        /// <summary>In a furnace, in a bag in a furnace, and so on.</summary>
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
                    || DataHandler.dictLoot == null || DataHandler.dictInteractions == null || DataHandler.dictConds == null || DataHandler.dictPowerInfo == null || DataHandler.dictLights == null) return;
                JsonCondOwner have;
                if (made != null && DataHandler.dictCOs.TryGetValue(Name, out have) && ReferenceEquals(have, made)) return;
                string why = Make(Plugin.FurnacesSold.Value);
                if (why != null) { Plugin.Log.LogWarning("The garbage furnace is unavailable: " + why); return; }
                made = DataHandler.dictCOs[Name];
                foreach (JsonInteraction ia in Kit.Switches) Words.Parse(ia, ia.strDesc);
                JsonInteraction burn = DataHandler.dictInteractions[BurnIa];
                Words.Parse(burn, burn.strDesc);
                Plugin.Log.LogInfo("Garbage furnace: " + Name + " made from the Bulkhead Bin 2x, with " + Jobs + " jobs; "
                    + (Plugin.FurnacesSold.Value ? "sold by " + Sold + " traders that sell the bin." : "not sold (FurnacesSold is off)."));
            }
            catch (Exception e) { Plugin.Once("Making the garbage furnace failed", e); }
        }

        /// <summary>Makes the furnace in the game's data, from the Bulkhead Bin 2x's. Null when done; otherwise why nothing was changed.</summary>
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
            JsonCond leftLike, burningLike;
            if (!DataHandler.dictConds.TryGetValue(LeftLike, out leftLike) || leftLike == null || !leftLike.bPersists) return "the condition " + LeftLike + " is not in the game's data, or is not kept";
            if (!DataHandler.dictConds.TryGetValue(BurningLike, out burningLike) || burningLike == null) return "the condition " + BurningLike + " is not in the game's data";
            JsonInteraction handLike;
            if (!ias.TryGetValue(ByHand, out handLike) || handLike == null) return "the action " + ByHand + " is not in the game's data";
            if (ias.ContainsKey(BurnIa)) return "the action " + BurnIa + " is already in the game's data";
            if (cts.ContainsKey(Ready)) return "the test " + Ready + " is already in the game's data";
            if (loot.ContainsKey(OuterForbids)) return "the tile list " + OuterForbids + " is already in the game's data";
            foreach (string c in Outer) if (!DataHandler.dictConds.ContainsKey(c)) return "the condition " + c + " is not in the game's data";
            if (!DataHandler.dictConds.ContainsKey(NoDrop)) return "the condition " + NoDrop + " is not in the game's data";

            List<JsonInstallable> newJobs = new List<JsonInstallable>();
            Dictionary<string, CondTrigger> newCts = new Dictionary<string, CondTrigger>(StringComparer.Ordinal);
            why = Kit.CopyJobs(newJobs, newCts);
            if (why != null) return why;

            // The furnace in its four forms, and its pictures.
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
                mine.strNameFriendly = (stock.strNameFriendly ?? "Bulkhead Bin 2x").Replace("Bulkhead Bin 2x", "Garbage Furnace");
                mine.strNameShort = "Furnace";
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
                if (f == "") acts.Add(BurnIa);                          // fitted and undamaged only
                mine.aInteractions = acts.ToArray();
                mine.aUpdateCommands = Kit.Mine(stock.aUpdateCommands);
                List<string> points = new List<string>(stock.mapPoints ?? new string[0]);
                if (fitted) points.AddRange(OutLines);
                if (f == "") { points.AddRange(PowerLines); mine.jsonPI = Power; }
                mine.mapPoints = points.ToArray();
                mine.mapSlotEffects = stock.mapSlotEffects != null ? (string[])stock.mapSlotEffects.Clone() : null;
                mine.strPortraitImg = Kit.Pic(stock.strPortraitImg);
                JsonItemDef item = Kit.CopyItem(f, mine.strName);
                if (fitted && !NeedsSpace(item)) return "the Bulkhead Bin 2x's tiles (" + item.strName + ") are not two squares by two, on a wall";
                if (f == "") item.aLights = new[] { Power };             // black until it burns (Show)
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

            // Starting it: worked by hand at the use point, as prying a door is, on an order only. bNoRemember keeps it out
            // of the habits the game picks idle actions from.
            JsonInteraction burn = Refit.Copy(handLike);
            burn.strName = BurnIa;
            burn.strTitle = "Burn";
            burn.strDesc = "[us] [starts] [them].";
            burn.strTooltip = "Irretrievably shreds the contents and burns them to gas, vented outside.";
            burn.strAnim = "Use";
            burn.fDuration = StartHours;
            burn.aInverse = null;
            burn.aLootItms = null;
            burn.CTTestThem = Ready;
            burn.nLogging = 0;                                          // one line in the log, ours, when it is started
            burn.bNoRemember = true;

            JsonCond mark = Refit.Copy(markLike);
            mark.strName = Mark;
            mark.strNameFriendly = "Garbage Furnace";
            mark.strDesc = "[us] [is] a garbage furnace.";

            JsonCond left = Refit.Copy(leftLike);
            left.strName = Left;
            left.strDesc = "Power [us] still [needs] to burn what was shredded, in kWh.";
            JsonCond burning = Refit.Copy(burningLike);
            burning.strName = Burning;
            burning.strNameFriendly = "Burning";
            burning.strDesc = "[us] [is] burning what was shredded.";
            burning.bPersists = false;                                  // looked at every second; a wreck is not burning

            // All there: put it in.
            DataHandler.dictConds[Left] = left;
            DataHandler.dictConds[Burning] = burning;
            // Drawn by hand (Tick), so no test to use power by, and nothing in its own hopper is a battery to it.
            DataHandler.dictPowerInfo[Power] = new JsonPowerInfo { strName = Power, aInputPts = PowerPoints, fAmount = Draw / 3600.0, bAllowExtPower = true, strPowerSourceCT = Ready };
            DataHandler.dictLights[Power] = new JsonLight { strName = Power, strColor = "SocialStatusOff", strImg = null, ptPos = new Vector2(0f, -6f), fRadius = 5f };
            DataHandler.dictConds[Mark] = mark;
            foreach (KeyValuePair<string, CondTrigger> t in newCts) cts[t.Key] = t.Value;
            cts[Ready] = new CondTrigger(Ready, new[] { Mark, "IsInstalled" }, new[] { "IsDamaged" }, null, null);
            foreach (KeyValuePair<string, JsonItemDef> i in newItems) DataHandler.dictItemDefs[i.Key] = i.Value;
            foreach (KeyValuePair<string, JsonCondOwner> c in newCos) cos[c.Key] = c.Value;
            Kit.Switches.Clear();
            foreach (KeyValuePair<string, JsonInteraction> i in newIas) { ias[i.Key] = i.Value; Kit.Switches.Add(i.Value); }
            ias[BurnIa] = burn;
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

        // ---- starting it ----
        /// <summary>
        /// Why this furnace will not start now, in words for the player, or null if it will. Asked when the order is given
        /// (the hull, the dock, the power and what is inside can change after it was fitted) and again when it is started.
        /// </summary>
        internal static string Refuses(CondOwner furnace)
        {
            if (furnace == null || furnace.bDestroyed || furnace.ship == null || furnace.objContainer == null || !furnace.HasCond("IsInstalled")) return "the furnace is not fitted.";
            if (furnace.HasCond("IsDamaged")) return "the furnace is damaged.";
            double left = furnace.GetCondAmount(Left);
            if (left > 0.0) return "it is still burning the last load, about " + Minutes(left) + " to go at full power.";
            List<CondOwner> stay, go = Contents(furnace, out stay);
            if (go.Count == 0) return stay.Count == 0 ? "the furnace is empty." : "there is nothing in the furnace to burn: " + Listed(stay) + " may still matter to somebody.";
            foreach (string p in OutPoints)
            {
                Vector2 at = furnace.GetPos(p);
                if (!Open(furnace.ship.GetTileAtWorldCoords1(at.x, at.y, true))) return "the far side of the wall is not open to space, and the exhaust has nowhere to go.";
            }
            bool wired;
            if (Spare(furnace, out wired) <= 0.0) return wired ? "there is no power to spare (it leaves the ship's batteries a tenth of their charge)." : "no power reaches it. It needs a conduit under it.";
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

        /// <summary>What a burn takes, each with what is in it or stacked with it, and what it leaves: quest items, and anything holding one.</summary>
        internal static List<CondOwner> Contents(CondOwner furnace, out List<CondOwner> stay)
        {
            List<CondOwner> go = new List<CondOwner>();
            stay = new List<CondOwner>();
            if (furnace == null || furnace.objContainer == null) return go;
            foreach (CondOwner c in new List<CondOwner>(furnace.objContainer.ContainedCOs))
            {
                if (c == null || c.bDestroyed || c.objCOParent != furnace || c.coStackHead != null) continue;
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

        /// <summary>Started: everything but quest items is shredded and gone, and the furnace has that much to burn. True if it started.</summary>
        internal static bool Start(CondOwner who, CondOwner furnace)
        {
            string no = Refuses(furnace);
            if (no != null) { Say(who, "Cannot burn: " + no, "Bad"); return false; }
            List<CondOwner> stay, go = Contents(furnace, out stay);        // the whole list first: taking one out changes what is inside
            string gone = Listed(go);
            double kg = 0.0;
            foreach (CondOwner c in go) kg += Weight(c);
            foreach (CondOwner c in go)
            {
                c.RemoveFromCurrentHome();
                CrewSim.objInstance.ScheduleCODestruction(c);              // as the game jettisons a body, what it holds included
            }
            furnace.objContainer.Redraw();
            double need = Needs(kg, Plugin.FurnaceEnergyPerKg.Value);
            furnace.SetCondAmount(Left, need);
            Say(who, (who != null ? who.FriendlyName : "Somebody") + " started the furnace on " + gone + ": " + Number(kg) + " kg, " + Number(need) + " kWh, about " + Minutes(need) + " at full power."
                + (stay.Count > 0 ? " Left in the hopper: " + Listed(stay) + "." : ""), "Neutral");
            AudioEmitter sound = Sound(furnace);
            if (sound != null) sound.StartTrans();
            return true;
        }

        /// <summary>A thing's weight in kg with what is in it (the game counts that in) and what is stacked under it.</summary>
        private static double Weight(CondOwner co)
        {
            double kg = co.GetCondAmount("StatMass");
            if (co.aStack != null) foreach (CondOwner s in co.aStack) if (s != null) kg += s.GetCondAmount("StatMass");
            return Math.Max(0.0, kg);
        }

        /// <summary>The power a load takes, in kWh.</summary>
        internal static double Needs(double kg, double perKg) { return WarmUp + Math.Max(0.0, kg) * Math.Max(0.0, perKg); }

        private static string Number(double n) { return n.ToString(n < 10.0 ? "0.#" : "0", CultureInfo.InvariantCulture); }

        internal static string Minutes(double kwh)
        {
            int m = Math.Max(1, (int)Math.Ceiling(kwh / Draw * 60.0 - 0.001));
            return m == 1 ? "a minute" : m + " minutes";
        }

        // ---- burning ----
        /// <summary>
        /// The power it may draw now, in kWh: all that the generators it is wired to have, and each battery's charge above
        /// the reserve. By the lists the game's own power code draws from (Powered.UsePower). wired: anything is connected.
        /// </summary>
        internal static double Spare(CondOwner furnace, out bool wired)
        {
            wired = false;
            double spare = 0.0;
            List<Powered> seen = new List<Powered>();
            foreach (string p in PowerPoints)
            {
                Vector2 at = furnace.GetPos(p);
                Tile tile = furnace.ship.GetTileAtWorldCoords1(at.x, at.y, true);
                if (tile == null || tile.aConnectedPowerCOs == null) continue;
                foreach (Powered source in tile.aConnectedPowerCOs)
                {
                    if (source == null || source.CO == null || seen.Contains(source)) continue;
                    seen.Add(source);
                    wired = true;
                    double has = source.CO.GetCondAmount("StatPower");
                    if (!source.CO.HasCond("IsPowerGen")) has -= Reserve * source.PowerStoredMax;
                    if (has > 0.0) spare += has;
                }
            }
            return spare;
        }

        /// <summary>
        /// One look at a fitted furnace, once a game second (more in a time skip): it draws what it needs and can have, and
        /// that much less is left to burn. Asking for no more than there is means that what it asks for is what it gets.
        /// </summary>
        internal static void Tick(CondOwner furnace, Powered power, double seconds)
        {
            if (furnace == null || furnace.bDestroyed || furnace.ship == null || furnace.strCODef != Name || !furnace.HasCond("IsInstalled")) return;
            bool wired;
            double left = furnace.GetCondAmount(Left), spare = Spare(furnace, out wired);
            if (furnace.HasCond("IsPowered") != spare > 0.0) furnace.SetCondAmount("IsPowered", spare > 0.0 ? 1.0 : 0.0);     // the power overlay's
            bool burns = left > 0.0 && spare > 0.0, burned = furnace.HasCond(Burning);
            if (burns && seconds > 0.0)
            {
                double take = Math.Min(Math.Min(left, Draw / 3600.0 * seconds), spare);
                power.UserPowerExt(take);
                left -= take;
                if (left <= 1e-6) { left = 0.0; burns = false; }
                furnace.SetCondAmount(Left, left);
                if (left == 0.0) Tell(furnace, "The furnace has burned its load.", "Neutral");
            }
            else if (burned && left > 0.0 && !burns) Tell(furnace, "The furnace has stopped: no power to spare. It carries on when there is.", "Bad");
            if (burns != burned) furnace.SetCondAmount(Burning, burns ? 1.0 : 0.0);
            Show(furnace, burns);
        }

        /// <summary>What each furnace on screen was last shown as: a loaded game starts with none, and is shown again.</summary>
        private static readonly Dictionary<CondOwner, bool> shown = new Dictionary<CondOwner, bool>();

        /// <summary>The fire in the window, its glow on the deck and its hum, on or off.</summary>
        private static void Show(CondOwner furnace, bool burns)
        {
            bool was;
            if (shown.TryGetValue(furnace, out was) ? was == burns : !burns) return;
            if (!shown.ContainsKey(furnace)) foreach (CondOwner gone in new List<CondOwner>(shown.Keys)) if (gone == null || gone.bDestroyed) shown.Remove(gone);
            shown[furnace] = burns;
            Look(furnace, burns);
            AudioEmitter sound = Sound(furnace);
            if (sound == null) return;
            if (burns) sound.FadeInSteady(); else sound.StopSteady(1f);
        }

        /// <summary>The picture and the light, lit or dark. A picture's own file for "burning" missing, only the light changes.</summary>
        private static void Look(CondOwner furnace, bool burns)
        {
            Item item = furnace.Item;
            if (item == null) return;
            JsonItemDef own;
            if (DataHandler.dictItemDefs.TryGetValue(Name, out own) && own != null && Refit.Art(Lit + ".png") != null)
                item.SetAlt(burns ? Lit : own.strImg, own.strImgNorm, own.strImgDamaged, own.strDmgColor);
            if (item.aLights != null)
                foreach (Visibility light in item.aLights)
                    if (light != null) { light.LightColor = burns ? Glow : Color.clear; light.bRedraw = true; }
        }

        private static readonly Color Glow = new Color(0.62f, 0.30f, 0.06f, 1f);

        /// <summary>Its grinding and its hum, both the game's own (the angle grinder's and the battery charger's). Made when first needed: the game starts an item's own steady sound as soon as there is an item.</summary>
        private static AudioEmitter Sound(CondOwner furnace)
        {
            AudioEmitter sound = furnace.GetComponent<AudioEmitter>();
            if (sound != null) return sound;
            sound = furnace.gameObject.AddComponent<AudioEmitter>();
            if (sound != null)
                sound.SetData(new JsonAudioEmitter
                {
                    strName = Power, strMixerName = "Ambient", strClipSteady = "itm_ambient_electric_01", strClipTrans = "SoundDogs/osGrinder01", strFalloffCurve = "FalloffLogShallowMin20Max500",
                    fLoPassFreq = 20000f, fLoPassFreqOccluded = 5000f, fMinDistance = 20f, fMaxDistance = 50f, fSpatialBlend = 1f, fSteadyDelay = 0.5f, fTransDuration = 1f, fVolumeSteady = 0.6f, fVolumeTrans = 0.8f
                });
            return sound;
        }

        /// <summary>To the player's log, if they are aboard the same ship.</summary>
        private static void Tell(CondOwner furnace, string what, string colour)
        {
            CondOwner player = CrewSim.coPlayer;
            Say(player != null && player.ship == furnace.ship ? player : null, what, colour);
        }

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
            Plugin.Log.LogInfo("Garbage furnace: " + (who != null ? who.strName + ": " : "") + what);
        }
    }

    /// <summary>
    /// "Burn" chosen from the menu: if the furnace would refuse now, it says why there and then and no order is given. The
    /// game would otherwise walk someone over, or list a job that waits and is done once the reason has gone.
    /// </summary>
    [HarmonyPatch(typeof(RadialContextMenuObject), "ProcessInteraction", new[] { typeof(Interaction) })]
    internal static class FurnaceOrdered
    {
        private static bool Prefix(Interaction interaction)
        {
            try
            {
                if (interaction == null || interaction.strName != Furnace.BurnIa) return true;
                string no = Furnace.Refuses(interaction.objThem);
                if (no == null) return true;
                Furnace.Say(interaction.objUs, "Cannot burn: " + no, "Bad");
                return false;
            }
            catch (Exception e) { Plugin.Once("Checking a garbage furnace failed", e); return true; }
        }
    }

    /// <summary>Somebody has finished starting it.</summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class FurnaceStarted
    {
        private static void Postfix(Interaction __instance, bool isCancelIa)
        {
            try { if (!isCancelIa && __instance != null && __instance.strName == Furnace.BurnIa) Furnace.Start(__instance.objUs, __instance.objThem); }
            catch (Exception e) { Plugin.Once("Starting a garbage furnace failed", e); }
        }
    }

    /// <summary>Nobody on auto-task repairs or restores what has been thrown away (see RepairInStorage).</summary>
    [HarmonyPatch(typeof(CondOwner), "InsertUndamage")]
    internal static class FurnaceNotMended
    {
        private static bool Prefix(CondOwner co)
        {
            try { return !Furnace.Holds(co); }
            catch (Exception e) { Plugin.Once("Checking for a thing in a garbage furnace failed", e); return true; }
        }
    }

    /// <summary>The game's own look at each powered thing, once a game second: a furnace burns by it.</summary>
    [HarmonyPatch(typeof(Powered), "Run")]
    internal static class FurnaceBurns
    {
        private static void Postfix(Powered __instance, double ___fUpdateLast)
        {
            try
            {
                if (__instance.jsonPI == null || __instance.jsonPI.strName != Furnace.Power || __instance.co == null) return;
                Furnace.Tick(__instance.co, __instance, __instance.co.Clock.Epoch - ___fUpdateLast);
            }
            catch (Exception e) { Plugin.Once("Burning in a garbage furnace failed", e); }
        }
    }
}
