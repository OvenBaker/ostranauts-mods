using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// When a save is loaded, each stock wall cooler fitted on a ship the player owns is swapped for a Standard Wall Cooler
    /// and a five-triangle 450 K hull radiator, which weigh and cost together what it did (the rules of place are
    /// MigrationModel's). The new cooler has the old one's id, settings, wear and name, so whatever is wired to it stays
    /// wired. One that cannot be swapped whole stays as it was and works as before. Every owned ship is gone over once a
    /// load: those near at once, before the game is unpaused, the others when they are first spawned.
    /// </summary>
    internal static class Migration
    {
        private const string Stock = "ItmCooler01", Cooler = "ItmTsCoolerStd", Radiator = "ItmTsRadiator5w450";
        private const string Told = TorchSwitch.Key + "=coolers told";

        private static readonly CondTrigger Fitted = new CondTrigger { strName = "TIsTsStockCooler", aReqs = new[] { "IsCooler", "IsInstalled" }, aForbids = new[] { "IsDamaged" }, bAND = true };
        private static bool loading;
        private static List<string> waiting;            // registrations of the ships still to be gone over

        private sealed class Refused : Exception { internal Refused(string why) : base(why) { } }

        [HarmonyPatch(typeof(CrewSim), "DoLoadGame")]
        internal static class SaveLoading
        {
            private static void Prefix() { loading = true; waiting = null; }
        }

        [HarmonyPatch(typeof(CrewSim), "NewGame")]
        internal static class NewGame
        {
            private static void Prefix() { loading = false; waiting = null; }
        }

        internal static void Tick()
        {
            if (!loading && waiting == null) return;
            if (CrewSim.bShipEdit) { loading = false; waiting = null; return; }
            if (CrewSim.objInstance == null || !CrewSim.objInstance.FinishedLoading || CrewSim.system == null || CrewSim.coPlayer == null) return;
            if (loading)
            {
                loading = false;
                waiting = TorchSwitch.On && CoolantParts.Made > 0 ? CrewSim.system.GetShipsForOwner(CrewSim.coPlayer.strID) : null;
            }
            if (waiting == null) return;
            int swapped = 0, left = 0;
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                Ship ship = CrewSim.system.GetShipByRegID(waiting[i]);
                if (ship != null && !ship.bDestroyed && (ship.LoadState < Ship.Loaded.Full || ship.bCheckRooms)) continue;      // not spawned, or its rooms are still to be worked out
                waiting.RemoveAt(i);
                if (ship == null || ship.bDestroyed) continue;
                try { GoOver(ship, ref swapped, ref left); }
                catch (Exception e) { Plugin.Log.LogError("Stock coolers on " + ship.strRegID + " could not be gone over: " + e); }
            }
            if (waiting.Count == 0) waiting = null;
            Tell(swapped, left);
        }

        private static void GoOver(Ship ship, ref int swapped, ref int left)
        {
            List<CondOwner> old = ship.GetICOs1(Fitted, false, false, false).FindAll(c => c != null && !c.bDestroyed && c.ship == ship && c.objCOParent == null && (c.strCODef == Stock + "On" || c.strCODef == Stock + "Off"));
            if (old.Count == 0) return;
            old.Sort((a, b) => a.tf.position.y != b.tf.position.y ? a.tf.position.y.CompareTo(b.tf.position.y) : a.tf.position.x.CompareTo(b.tf.position.x));
            if (ship.bCheckPower) ship.UpdatePower();
            for (int i = 0; i < old.Count; i++)
            {
                CondOwner co = old[i];
                Vector3 at = co.tf.position;
                string which = "The stock cooler " + co.strID + " on " + ship.strRegID + " at " + at.x.ToString("0.#") + ", " + at.y.ToString("0.#");
                try
                {
                    int length = Swap(ship, co, old.GetRange(i + 1, old.Count - i - 1).ConvertAll<MigrationModel.Spot>(Where));
                    swapped++;
                    Plugin.Log.LogInfo(which + " is now a Standard Wall Cooler and a hull radiator, " + length + " wall tiles apart.");
                }
                catch (Refused e) { left++; Plugin.Log.LogInfo(which + " was left as it was: " + e.Message + "."); }
                catch (Exception e) { left++; Plugin.Log.LogError(which + " was left as it was: the swap failed and was undone. " + e); }
            }
        }

        /// <summary>Swaps one, whole, or throws and leaves it as it was. Answers with the wall tiles between the new parts.</summary>
        private static int Swap(Ship ship, CondOwner old, List<MigrationModel.Spot> toCome)
        {
            if (Busy(old)) throw new Refused(MigrationModel.JobWaiting);
            MigrationModel.Spot radiatorAt;
            string form = old.strCODef.Substring(Stock.Length), whyNot;
            List<MigrationModel.Spot> places = MigrationModel.Places(new Deck(ship, old), Shape(old.strCODef), Where(old), Shape(Radiator), CoolantParts.Fitted[Radiator].WallRow, Shape(Cooler + form), toCome, out radiatorAt, out whyNot);
            if (places.Count == 0) throw new Refused(whyNot);

            string id = old.strID, fresh = null;
            CondOwner cooler = null, radiator = null;
            bool oldOff = false, radiatorOn = false, coolerOn = false;
            int length = 0;
            try
            {
                cooler = DataHandler.GetCondOwner(Cooler + form);
                radiator = DataHandler.GetCondOwner(Radiator);
                if (cooler == null || radiator == null) throw new InvalidOperationException("the new parts could not be made");
                fresh = cooler.strID;
                CarryOver(old, cooler, radiator);
                MigrationModel.Run(new[]
                {
                    new MigrationModel.Step(() => { oldOff = true; ship.RemoveCO(old); }, () => { if (oldOff) ship.AddCO(old, true); }),
                    new MigrationModel.Step(() =>
                    {
                        if (!Stand(ship, radiator, radiatorAt)) throw new Refused(MigrationModel.NoRadiator);
                        radiatorOn = true;
                        ship.AddCO(radiator, true);
                    }, () => { if (radiatorOn) ship.RemoveCO(radiator); }),
                    // The old id, as the game hands it on when a part changes form: panels and wires that name it now mean the new one.
                    new MigrationModel.Step(() => cooler.strID = id, () => { cooler.strID = fresh; DataHandler.mapCOs[id] = old; }),
                    new MigrationModel.Step(() =>
                    {
                        // The game's own word is the last: it also knows of docked ships.
                        int i = places.FindIndex(p => Stand(ship, cooler, p));
                        if (i < 0) throw new Refused(MigrationModel.NoWall);
                        length = places[i].Length;
                        coolerOn = true;
                        ship.AddCO(cooler, true);
                    }, () => { if (coolerOn) ship.RemoveCO(cooler); }),
                }, e => Plugin.Log.LogError("Putting the stock cooler " + id + " back: " + e));
            }
            catch (Exception)
            {
                Discard(cooler);
                Discard(radiator);
                throw;
            }
            Discard(old);
            return length;
        }

        private static MigrationModel.Spot Where(CondOwner co)
        {
            Vector3 at = co.tf.position, right = co.tf.right;
            return new MigrationModel.Spot { X = at.x, Y = at.y, RightX = Mathf.RoundToInt(right.x), RightY = Mathf.RoundToInt(right.y) };
        }

        /// <summary>Everything the old cooler carries that a change of form keeps (CondOwner.ModeSwitch), and its wear on the radiator too.</summary>
        private static void CarryOver(CondOwner old, CondOwner cooler, CondOwner radiator)
        {
            foreach (Condition c in new List<Condition>(old.mapConds.Values))
                if (c.bPersists) cooler.AddCondAmount(c.strName, c.fCount - cooler.GetCondAmount(c.strName), c.GetAge());
            foreach (string zero in old.aCondZeroes)
            {
                cooler.AddCondAmount(zero, -cooler.GetCondAmount(zero));
                if (!cooler.aCondZeroes.Contains(zero)) cooler.aCondZeroes.Add(zero);
            }
            double most = old.GetCondAmount("StatDamageMax"), worn = most > 0.0 ? old.GetCondAmount("StatDamage") / most : 0.0;
            foreach (CondOwner part in new[] { cooler, radiator })
                part.AddCondAmount("StatDamage", worn * part.GetCondAmount("StatDamageMax") - part.GetCondAmount("StatDamage"));
            // Copies, so that the old one is untouched if it has to go back.
            foreach (KeyValuePair<string, Dictionary<string, string>> map in old.mapGUIPropMaps)
                cooler.mapGUIPropMaps[map.Key] = map.Value == null ? null : new Dictionary<string, string>(map.Value);
            cooler.CheckForRename();
            Coolant.Pair(cooler, radiator);
        }

        /// <summary>Holds a part over its place, turned as it will stand, and asks the game whether it fits.</summary>
        private static bool Stand(Ship ship, CondOwner co, MigrationModel.Spot at)
        {
            co.Item.fLastRotation = (float)at.Turn;
            co.tf.position = new Vector3((float)at.X, (float)at.Y, co.Item.GetZPos());
            return co.Item.CheckFit(co.tf.position, ship);
        }

        /// <summary>Destroys a part that is on no ship, without telling what is wired to its id that it has gone.</summary>
        private static void Discard(CondOwner co)
        {
            if (co == null) return;
            try
            {
                if (co.Electrical != null) co.Electrical.CleanUp(false);
                co.Destroy();
            }
            catch (Exception e) { Plugin.Log.LogError("A part left over from a cooler swap could not be cleared away: " + e); }
        }

        /// <summary>A job is marked on it, or one of the crew has an action on it under way or waiting.</summary>
        private static bool Busy(CondOwner co)
        {
            if (CrewSim.objInstance.workManager.COIDHasTasks(co.strID)) return true;
            foreach (CondOwner person in co.ship.GetPeople(true))
                if (person != null && person.aQueue != null && person.aQueue.Exists(ia => ia != null && ia.objThem == co)) return true;
            return false;
        }

        private static void Tell(int swapped, int left)
        {
            List<string> save = CrewSim.aPatchesApplied;
            bool told = save != null && save.Contains(Told);
            if (swapped == 0 && (left == 0 || told)) return;
            if (save != null && !told) save.Add(Told);
            string said = swapped == 0 ? "" : swapped == 1 ? "One stock wall cooler on your ships is now a Standard Wall Cooler and a hull radiator. "
                : swapped + " stock wall coolers on your ships are now Standard Wall Coolers, each with a hull radiator. ";
            if (left > 0) said += (left == 1 ? "One stock wall cooler was" : left + " stock wall coolers were") + " left in place and will work as before: there was no room or power close by for the new parts, or a job was waiting. The BepInEx log says which and why.";
            CrewSim.coPlayer.LogMessage("Torchship: " + said.Trim(), "Neutral", CrewSim.coPlayer.strID);
        }

        // ---------------------------------------------------------------- the ship as the rules ask about it

        private static MigrationModel.Shape Shape(string name)
        {
            JsonCondOwner co = DataHandler.dictCOs[name];
            JsonItemDef item = DataHandler.dictItemDefs[co.strItemDef];
            MigrationModel.Shape s = new MigrationModel.Shape { W = item.nCols, H = item.aSocketAdds.Length / item.nCols, Adds = Names(item.aSocketAdds), Needs = Names(item.aSocketReqs), Forbids = Names(item.aSocketForbids) };
            List<int> power = new List<int>();
            foreach (string point in co.mapPoints)
            {
                string[] p = point.Split(',');
                if (p[0] == "use") { s.UseX = int.Parse(p[1]); s.UseY = int.Parse(p[2]); }
                else if (p[0] == "PowerA" || p[0] == "PowerB") { power.Add(int.Parse(p[1])); power.Add(int.Parse(p[2])); }
            }
            s.Power = power.ToArray();
            return s;
        }

        private static string[][] Names(string[] loots) { return Array.ConvertAll(loots, l => l == "Blank" ? new string[0] : DataHandler.GetLoot(l).GetAllLootNames().ToArray()); }

        private sealed class Deck : MigrationModel.Deck
        {
            private readonly Ship ship;
            private readonly HashSet<Powered> supply = new HashSet<Powered>();
            internal Deck(Ship ship, CondOwner old)
            {
                this.ship = ship;
                foreach (string point in new[] { "PowerA", "PowerB" })
                {
                    Vector2 at = old.GetPos(point);
                    Tile t = ship.GetTileAtWorldCoords1(at.x, at.y, true);
                    if (t != null) supply.UnionWith(t.aConnectedPowerCOs);
                }
            }

            private Tile At(int x, int y) { return ship.GetTileAtWorldCoords1(x, y, true); }
            internal override bool Exists(int x, int y) { return At(x, y) != null; }
            internal override double Amount(int x, int y, string cond) { Tile t = At(x, y); return t == null ? 0.0 : t.coProps.GetCondAmount(cond); }
            internal override object Room(int x, int y)
            {
                Tile t = ship.GetTileAtWorldCoords1(x, y, false);
                return t == null || t.room == null || t.room.Void ? null : t.room;
            }
            internal override bool Live(int x, int y)
            {
                Tile t = At(x, y);
                return t != null && (supply.Count == 0 ? t.aConnectedPowerCOs.Count > 0 : t.aConnectedPowerCOs.Exists(p => supply.Contains(p)));
            }
        }
    }
}
