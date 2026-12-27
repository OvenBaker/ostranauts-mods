using System;
using System.Collections.Generic;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The two counters at Titan Shipyards (YardModel; docs/YARDS.md). They are kiosks as the game's own Testudo kiosks
    /// are: the stock supply kiosk with another sign, name, stock list and prices. From when they stand, everything they
    /// do is the game's: restock, trade, delivery, saving.
    ///
    /// They are not in the station's file. The first time the yard is spawned whole with one of them missing it is stood
    /// there: in a new game, in an old save, and after anything that makes the station anew.
    /// </summary>
    internal static class Yards
    {
        private const string Like = "ItmKioskSupplies01", Bump = "ItmKioskFurnishings01n", PriceList = "CONDTsYardPrices";
        /// <summary>What a stock Testudo kiosk has for these: a restock a day, and it buys nothing.</summary>
        private static readonly string[] AsTestudo =
        {
            "strRestockCond", "IsReadyRestock", "strTicker", "RestockSupplyKiosk", "strLootBuyDiscount", "CONDTraderDiscountBuyKiosk",
            "strLootCTsBuy", "TraderCTsBuyBartender", "strLootCTsSell", "TraderCTsSellChargen",
        };

        // ---------------------------------------------------------------- the definitions

        /// <summary>Called once the equipment is made and sold, so nothing else puts a line of its own on these lists.</summary>
        internal static void Define()
        {
            if (DataHandler.dictCOOverlays == null || DataHandler.dictGUIPropMaps == null || !DataHandler.dictCOs.ContainsKey(Like)) return;
            DataHandler.dictLoot[PriceList] = new Loot { strName = PriceList, strType = "condition", aCOs = new[] { "DiscountSell=1.0x" + YardModel.PriceFactor }, aLoots = new string[0] };
            foreach (YardModel.Counter c in YardModel.Counters)
            {
                DataHandler.dictLoot[c.List] = new Loot { strName = c.List, strType = "item", aCOs = YardModel.Lines(c, false), aLoots = YardModel.Lines(c, true) };
                Dictionary<string, string> trader = DataHandler.ConvertStringArrayToDict(AsTestudo);
                trader["strLoot"] = c.List;
                trader["strLootSellDiscount"] = PriceList;
                DataHandler.dictGUIPropMaps[c.Map] = trader;
                DataHandler.dictCOOverlays[c.Kiosk] = new JsonCOOverlay
                {
                    strName = c.Kiosk, strNameShort = "Kiosk", strNameFriendly = c.Name, strDesc = c.Desc, strCOBase = Like,
                    strImg = c.Kiosk, strPortraitImg = c.Kiosk, strImgNorm = Bump, strCondLoot = "Blank",
                    mapGUIPropMaps = new[] { "Panel A", "Trade", "Trade", "Trade", "Trader", c.Map },
                };
            }
            foreach (string wall in YardModel.Walls) Pile(wall);
        }

        /// <summary>A loose wall lies and is carried in piles, with the two actions the game's floors have for it. A fitted wall is another thing altogether.</summary>
        private static void Pile(string wall)
        {
            JsonCondOwner co;
            if (!DataHandler.dictCOs.TryGetValue(wall, out co) || co == null || co.nStackLimit > 1) return;
            co.nStackLimit = YardModel.WallsInStack;
            List<string> acts = new List<string>(co.aInteractions ?? new string[0]);
            foreach (string act in new[] { "DropItemStack", "PickupItemStack" }) if (!acts.Contains(act)) acts.Add(act);
            co.aInteractions = acts.ToArray();
        }

        // ---------------------------------------------------------------- standing them in the hall

        /// <summary>
        /// Called once for each ship or station spawned whole, on a quiet frame (Migration.Tick). A counter for which
        /// there is no room, or whose placing fails, is tried again the next time the yard is spawned.
        /// </summary>
        internal static void GoOver(Ship ship)
        {
            if (ship.strRegID != YardModel.Station) return;
            CondOwner lift = null;
            HashSet<string> here = new HashSet<string>(StringComparer.Ordinal);
            foreach (CondOwner co in ship.GetMappedCos().Values)
            {
                if (co == null || co.bDestroyed || co.ship != ship) continue;
                if (co.strCODef == YardModel.Lift) lift = co;
                else here.Add(co.strCODef);
            }
            if (lift == null) { Plugin.Log.LogWarning("Titan Shipyards has no lift, so its two counters have no place."); return; }
            foreach (YardModel.Counter counter in YardModel.Counters)
            {
                if (here.Contains(counter.Kiosk)) continue;
                try
                {
                    MigrationModel.Spot? at = Place(ship, lift.tf.position, counter);
                    Plugin.Log.LogInfo(counter.Name + (at == null ? ": no clear place by a wall in the hall. It is tried again the next time you come."
                        : ": opened at Titan Shipyards, at " + at.Value.X.ToString("0.#") + ", " + at.Value.Y.ToString("0.#") + "."));
                }
                catch (Exception e) { Plugin.Log.LogError(counter.Name + " could not be placed at Titan Shipyards, and was taken away again: " + e); }
            }
        }

        /// <summary>Stands a counter in the first of its places that is free, whole, or throws and leaves none. Null if none is free.</summary>
        private static MigrationModel.Spot? Place(Ship ship, Vector3 lift, YardModel.Counter counter)
        {
            foreach (MigrationModel.Spot place in counter.Places)
            {
                MigrationModel.Spot at = YardModel.From(lift.x, lift.y, place);
                CondOwner kiosk = DataHandler.GetCondOwner(counter.Kiosk);
                if (kiosk == null) throw new InvalidOperationException("it could not be made");
                bool on = false;
                try
                {
                    Migration.Stand(kiosk, at);
                    if (Fits(ship, kiosk.Item, at))
                    {
                        on = true;
                        ship.AddCO(kiosk, true);
                        return at;
                    }
                }
                catch (Exception)
                {
                    if (on) try { ship.RemoveCO(kiosk); } catch (Exception e) { Plugin.Log.LogError("Taking " + counter.Name + " away again: " + e); }
                    Migration.Discard(kiosk);
                    throw;
                }
                Migration.Discard(kiosk);
            }
            return null;
        }

        /// <summary>
        /// The game's own rules for where a kiosk may stand, tile by tile: a wall behind, floor under it and in front,
        /// nothing fitted on either. Item.CheckFit asks the same, and also that the player's own hand is near it. And
        /// nobody stands and nothing lies on its own tiles.
        /// </summary>
        internal static bool Fits(Ship ship, Item kiosk, MigrationModel.Spot at)
        {
            int wide = kiosk.nWidthInTiles, high = kiosk.nHeightInTiles;
            for (int row = -1; row <= high; row++)
                for (int col = -1; col <= wide; col++)
                {
                    int i = (row + 1) * (wide + 2) + col + 1;
                    Vector2 p = new Vector2((float)at.X - (wide - 1) / 2f + col, (float)at.Y + (high - 1) / 2f - row);
                    List<string> needs = kiosk.aSocketReqs[i].GetLootNames(), bars = kiosk.aSocketForbids[i].GetLootNames();
                    bool own = row >= 0 && row < high && col >= 0 && col < wide;
                    if (needs.Count == 0 && bars.Count == 0 && !own) continue;
                    Tile tile = ship.GetTileAtWorldCoords1(p.x, p.y, false);
                    if (tile == null || tile.coProps == null || needs.Exists(c => !tile.coProps.HasCond(c)) || bars.Exists(c => tile.coProps.HasCond(c))) return false;
                    if (own && Occupied(ship, p)) return false;
                }
            return true;
        }

        private static bool Occupied(Ship ship, Vector2 p)
        {
            List<CondOwner> here = new List<CondOwner>();
            ship.GetCOsAtWorldCoords1(p, null, false, true, here);
            return here.Exists(c => c.Crew != null || c.Item != null && !c.HasCond("IsInstalled"));
        }
    }
}
