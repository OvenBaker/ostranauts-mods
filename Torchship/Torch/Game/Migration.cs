using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// Each time a ship, station or wreck is spawned whole, whoever owns it, each stock wall cooler fitted on it is swapped
    /// for a Standard Wall Cooler and a five-triangle 450 K hull radiator, back to back on the tiles it stood on. Together
    /// they weigh, cost, cool and draw what it did. The new cooler has the old one's id, settings, wear and name, so
    /// whatever is wired to it stays wired. A broken one becomes a broken pair. A loose one, on the floor or packed away,
    /// becomes a loose pair in the same place, the radiator beside it. One with a job waiting on it, one that is carried or
    /// has no room beside it, and one whose swap fails stay as they were and work as before. No fit is asked of the game for
    /// a fitted one: whatever overlapped the stock cooler overlaps its radiator, and the log says so.
    ///
    /// The game spawns every ship through Ship.InitShip: a save's, one that arrives or is travelled to, a bought one, a new
    /// game's. When that returns, the random wear and looting are done and the rooms and power worked out.
    /// </summary>
    internal static class Migration
    {
        private const string Stock = "ItmCooler01", Cooler = "ItmTsCoolerStd", Radiator = "ItmTsRadiator5w450";
        private const string Told = TorchSwitch.Key + "=coolers told";

        private static readonly MigrationModel.Arrivals<Ship> arrivals = new MigrationModel.Arrivals<Ship>();

        private sealed class Refused : Exception { internal Refused(string why) : base(why) { } }

        [HarmonyPatch(typeof(Ship), "InitShip")]
        internal static class ShipSpawned
        {
            private static void Prefix(Ship __instance, out Ship.Loaded __state) { __state = __instance.LoadState; }
            private static void Postfix(Ship __instance, Ship.Loaded __state) { arrivals.Spawned(__instance, __state >= Ship.Loaded.Full, __instance.LoadState >= Ship.Loaded.Full); }
        }

        /// <summary>
        /// Every frame, and nothing to do in nearly all of them. A ship is gone over whole in one: the most stock coolers on
        /// any ship in the game's data is 12, on a station of 11,773 parts.
        /// </summary>
        internal static void Tick()
        {
            if (!arrivals.Any) return;
            if (CrewSim.bShipEdit) { arrivals.Forget(); return; }
            bool playing = CrewSim.objInstance != null && CrewSim.objInstance.FinishedLoading && CrewSim.system != null && CrewSim.coPlayer != null;
            List<Ship> ships = arrivals.Ready(playing, s => s.bDestroyed || s.LoadState < Ship.Loaded.Full, s => s.bCheckRooms);
            if (ships == null || ships.Count == 0) return;
            try { Drydock.Open(); }        // in every save, whichever drive it flies on, like the rest of the equipment
            catch (Exception e) { Report.Once(DockModel.Name + " could not be made", e); }
            foreach (Ship ship in ships)
                try { RingShop.GoOver(ship); }
                catch (Exception e) { Plugin.Log.LogError(RingShopModel.Name + "'s counter on " + ship.strRegID + " could not be gone over: " + e); }
            if (!TorchSwitch.On || CoolantParts.Made == 0) return;
            List<string> own = CrewSim.system.GetShipsForOwner(CrewSim.coPlayer.strID);
            int swapped = 0, left = 0;
            foreach (Ship ship in ships)
            {
                try
                {
                    int did = 0, didNot = 0;
                    GoOver(ship, ref did, ref didNot);
                    if (own == null || !own.Contains(ship.strRegID)) continue;
                    swapped += did;
                    left += didNot;
                }
                catch (Exception e) { Plugin.Log.LogError("Stock coolers on " + ship.strRegID + " could not be gone over: " + e); }
            }
            Tell(swapped, left);
        }

        private static void GoOver(Ship ship, ref int swapped, ref int left)
        {
            List<CondOwner> old = new List<CondOwner>();
            foreach (CondOwner c in ship.GetMappedCos().Values)
                if (c != null && c.strCODef != null && c.strCODef.StartsWith(Stock, StringComparison.Ordinal) && !c.bDestroyed && c.ship == ship) old.Add(c);
            if (old.Count == 0) return;
            List<CondOwner> fresh = new List<CondOwner>();
            int loose = 0;
            foreach (CondOwner co in old)
            {
                Vector3 at = co.tf.position;
                string which = "The stock cooler " + co.strID + " on " + ship.strRegID + " at " + at.x.ToString("0.#") + ", " + at.y.ToString("0.#") + " was left as it was: ";
                try
                {
                    if (co.strCODef.EndsWith("Loose", StringComparison.Ordinal)) { SwapLoose(ship, co); loose++; }
                    else fresh.Add(Swap(ship, co));
                }
                catch (Refused e) { left++; Plugin.Log.LogInfo(which + e.Message + "."); }
                catch (Exception e) { left++; Plugin.Log.LogError(which + "the swap failed and was undone. " + e); }
            }
            swapped += fresh.Count + loose;
            Plugin.Log.LogInfo(ship.strRegID + ": " + (fresh.Count + loose) + " of " + old.Count + " stock wall coolers swapped for a Standard Wall Cooler and a hull radiator: " + fresh.Count + " fitted, back to back in the same place, and " + loose + " loose.");
            foreach (CondOwner radiator in fresh)
            {
                string others = Overlapped(ship, radiator);
                if (others != null) Plugin.Log.LogInfo(ship.strRegID + ": the new radiator at " + radiator.tf.position.x.ToString("0.#") + ", " + radiator.tf.position.y.ToString("0.#") + " overlaps " + others + ", as the stock cooler did. Both work and either can be taken out.");
            }
        }

        /// <summary>Swaps one, whole, or throws and leaves it as it was. Answers with the new radiator.</summary>
        private static CondOwner Swap(Ship ship, CondOwner old)
        {
            string form = old.strCODef.Substring(Stock.Length);
            if (old.objCOParent != null) throw new Refused(MigrationModel.Carried);
            if (Busy(old)) throw new Refused(MigrationModel.JobWaiting);
            MigrationModel.Spot at = Where(old);

            string id = old.strID, fresh = null;
            CondOwner cooler = null, radiator = null;
            bool oldOff = false, radiatorOn = false, coolerOn = false;
            try
            {
                cooler = DataHandler.GetCondOwner(Cooler + form);
                radiator = DataHandler.GetCondOwner(Radiator + MigrationModel.RadiatorForm(form));
                if (cooler == null || radiator == null) throw new InvalidOperationException("the new parts could not be made");
                fresh = cooler.strID;
                CarryOver(old, cooler, radiator);
                MigrationModel.Run(new[]
                {
                    new MigrationModel.Step(() => { oldOff = true; ship.RemoveCO(old); }, () => { if (oldOff) ship.AddCO(old, true); }),
                    new MigrationModel.Step(() =>
                    {
                        Stand(radiator, MigrationModel.Outward(at));
                        radiatorOn = true;
                        ship.AddCO(radiator, true);
                    }, () => { if (radiatorOn) ship.RemoveCO(radiator); }),
                    // The old id, as the game hands it on when a part changes form: panels and wires that name it now mean the new one.
                    new MigrationModel.Step(() => cooler.strID = id, () => { cooler.strID = fresh; DataHandler.mapCOs[id] = old; }),
                    new MigrationModel.Step(() =>
                    {
                        Stand(cooler, MigrationModel.Inward(at));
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
            return radiator;
        }

        /// <summary>
        /// Swaps a loose one, whole, or throws and leaves it: the new cooler where it lay and the radiator beside it, or both
        /// in what it was packed in.
        /// </summary>
        private static void SwapLoose(Ship ship, CondOwner old)
        {
            CondOwner box = old.objCOParent;
            if (old.slotNow != null || box != null && (box.objContainer == null || box.aLot.Contains(old))) throw new Refused(MigrationModel.Carried);
            if (Busy(old)) throw new Refused(MigrationModel.JobWaiting);
            MigrationModel.Spot at = Where(old);
            CondOwner cooler = null, radiator = null;
            bool oldOut = false, coolerIn = false, radiatorIn = false;
            Action<CondOwner> put = co =>
            {
                if (box != null) { if (box.objContainer.AddCO(co) != null) throw new Refused(MigrationModel.NoRoom); return; }
                Stand(co, at);
                ship.AddCO(co, true);
            };
            try
            {
                string form = old.strCODef.Substring(Stock.Length);
                cooler = DataHandler.GetCondOwner(Cooler + form);
                radiator = DataHandler.GetCondOwner(Radiator + MigrationModel.RadiatorForm(form));
                if (cooler == null || radiator == null) throw new InvalidOperationException("the new parts could not be made");
                MigrationModel.Run(new[]
                {
                    new MigrationModel.Step(() => { oldOut = true; old.RemoveFromCurrentHome(); }, () => { if (oldOut) put(old); }),
                    // Once it is out, so that nothing the box marks its contents with is carried over.
                    new MigrationModel.Step(() => { CarryOver(old, cooler, radiator); coolerIn = true; put(cooler); }, () => { if (coolerIn) cooler.RemoveFromCurrentHome(); }),
                    new MigrationModel.Step(() =>
                    {
                        radiatorIn = true;
                        if (box != null) put(radiator);
                        else if (cooler.DropCO(radiator, false, ship) != null) throw new Refused(MigrationModel.NoRoom);
                    }, () => { if (radiatorIn) radiator.RemoveFromCurrentHome(); }),
                }, e => Plugin.Log.LogError("Putting the loose stock cooler " + old.strID + " back: " + e));
            }
            catch (Exception)
            {
                Discard(cooler);
                Discard(radiator);
                throw;
            }
            Discard(old);
        }

        private static MigrationModel.Spot Where(CondOwner co)
        {
            Vector3 at = co.tf.position, right = co.tf.right;
            return new MigrationModel.Spot { X = at.x, Y = at.y, RightX = Mathf.RoundToInt(right.x), RightY = Mathf.RoundToInt(right.y) };
        }

        /// <summary>Everything the old cooler carries that a change of form keeps (CondOwner.ModeSwitch), and whose it is, on the radiator too.</summary>
        private static void CarryOver(CondOwner old, CondOwner cooler, CondOwner radiator)
        {
            foreach (Condition c in new List<Condition>(old.mapConds.Values))
                if (c.bPersists) cooler.AddCondAmount(c.strName, c.fCount - cooler.GetCondAmount(c.strName), c.GetAge());
            foreach (string zero in old.aCondZeroes)
            {
                cooler.AddCondAmount(zero, -cooler.GetCondAmount(zero));
                if (!cooler.aCondZeroes.Contains(zero)) cooler.aCondZeroes.Add(zero);
            }
            // The wear stays with the cooler. The stock one cooled as well worn as new; a worn radiator has lost area.
            double most = old.GetCondAmount("StatDamageMax"), worn = most > 0.0 ? old.GetCondAmount("StatDamage") / most : 0.0;
            cooler.AddCondAmount("StatDamage", worn * cooler.GetCondAmount("StatDamageMax") - cooler.GetCondAmount("StatDamage"));
            foreach (string name in old.GetAllFactions())       // whose property it is
            {
                JsonFaction faction = CrewSim.system.GetFaction(name);
                cooler.AddFaction(faction);
                radiator.AddFaction(faction);
            }
            // Copies, so that the old one is untouched if it has to go back.
            foreach (KeyValuePair<string, Dictionary<string, string>> map in old.mapGUIPropMaps)
                cooler.mapGUIPropMaps[map.Key] = map.Value == null ? null : new Dictionary<string, string>(map.Value);
            cooler.CheckForRename();
            Coolant.Pair(cooler, radiator);
        }

        internal static void Stand(CondOwner co, MigrationModel.Spot at)
        {
            co.Item.fLastRotation = (float)at.Turn;
            co.tf.position = new Vector3((float)at.X, (float)at.Y, co.Item.GetZPos());
        }

        /// <summary>What else is fixed on the tiles of a new radiator, or null: whatever stands over its fins or in its root's wall tiles.</summary>
        private static string Overlapped(Ship ship, CondOwner radiator)
        {
            CoolantParts.Kind kind = CoolantParts.Fitted[radiator.strCODef];
            List<MigrationModel.Under> tiles = new List<MigrationModel.Under>();
            for (int row = 0; row < 2; row++)
                foreach (Vector2 p in Coolant.Row(radiator, kind, row))
                {
                    Tile t = ship.GetTileAtWorldCoords1(p.x, p.y, true);
                    if (t == null || t.coProps == null) continue;
                    MigrationModel.Under under = new MigrationModel.Under { Fin = row == 0 };
                    Func<string, double> count = c => t.coProps.GetCondAmount(c);
                    under.Crowded = under.Fin ? MigrationModel.OnFin(count("IsFixture"), count("IsObstruction"), count("IsWall"), count("IsWallDeco"))
                        : MigrationModel.Others(count("IsFixture"), count(CoolantParts.CoolerTile), count(CoolantParts.RootTile)) > 0.0;
                    List<CondOwner> here = new List<CondOwner>();
                    ship.GetCOsAtWorldCoords1(p, null, true, false, here);
                    foreach (CondOwner c in here)
                        if (c != null && c != radiator && c.Item != null && c.HasCond("IsInstalled")) under.Here.Add(new KeyValuePair<string, List<string>>(c.strNameFriendly, Marks(c, p)));
                    tiles.Add(under);
                }
            return MigrationModel.Overlaps(tiles, CoolantParts.CoolerTile);
        }

        /// <summary>What a part marks one of its tiles with, or null if the tile is not one of its own.</summary>
        private static List<string> Marks(CondOwner co, Vector2 p)
        {
            Vector2 first = co.TLTileCoords;
            int x = Mathf.RoundToInt(p.x - first.x), y = Mathf.RoundToInt(first.y - p.y), w = co.Item.nWidthInTiles;
            if (x < 0 || y < 0 || x >= w || y >= co.Item.nHeightInTiles || y * w + x >= co.Item.aSocketAdds.Count) return null;
            return co.Item.aSocketAdds[y * w + x].GetAllLootNames();
        }

        /// <summary>Destroys a part that is on no ship, without telling what is wired to its id that it has gone.</summary>
        internal static void Discard(CondOwner co)
        {
            if (co == null) return;
            try
            {
                if (co.Electrical != null) co.Electrical.CleanUp(false);
                co.Destroy();
            }
            catch (Exception e) { Plugin.Log.LogError("A part left over from a swap could not be cleared away: " + e); }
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
            string said = swapped == 0 ? "" : swapped == 1 ? "A stock wall cooler on your ship is now a Standard Wall Cooler and a hull radiator. The two do what it did. "
                : swapped + " stock wall coolers on your ships are now Standard Wall Coolers, each with its own hull radiator. Each pair does what one stock cooler did. ";
            if (left > 0) said += (left == 1 ? "One stock wall cooler was" : left + " stock wall coolers were") + " left as it was, with a job waiting or no room for the radiator. It works as before, and is tried again the next time the ship is loaded.";
            CrewSim.coPlayer.LogMessage("Torchship: " + said.Trim(), "Neutral", CrewSim.coPlayer.strID);
        }
    }
}
