using System;
using System.Collections.Generic;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The ring reactor's maker's counters at the Labyrinth and Porto Nuevo (RingShopModel; docs/RING.md, "In the shop"). They are kiosks as
    /// those at Huygens Drydock are (Yards.cs): the stock supply kiosk with another sign, name, stock list and prices. From when one stands,
    /// everything it does is the game's: restock, trade, delivery, saving.
    ///
    /// They are not in the stations' files. The first time one of the two stations is spawned whole with its counter missing, it is stood
    /// there: in a new game, in an old save, and after anything that makes the station anew.
    /// </summary>
    internal static class RingShop
    {
        private const string Like = "ItmKioskSupplies01", Sign = "ItmTsKioskValadares", Marks = "CONDTsValadaresMarks";
        /// <summary>What a stock Testudo kiosk has for these: a restock a day, and it buys nothing.</summary>
        private static readonly string[] AsTestudo =
        {
            "strRestockCond", "IsReadyRestock", "strTicker", "RestockSupplyKiosk", "strLootBuyDiscount", "CONDTraderDiscountBuyKiosk",
            "strLootCTsBuy", "TraderCTsBuyBartender", "strLootCTsSell", "TraderCTsSellChargen",
        };

        /// <summary>Called once the ring's parts are made.</summary>
        internal static void Define()
        {
            if (RingParts.Made == 0 || DataHandler.dictCOOverlays == null || DataHandler.dictGUIPropMaps == null || !DataHandler.dictCOs.ContainsKey(Like)) return;
            // The maker's own sign once its picture is in res/, and the stock kiosk's until then.
            bool drawn = Equipment.Art(Sign + ".png") != null;
            string sign = drawn ? Sign : Like, bump = drawn ? "ItmKioskFurnishings01n" : "ItmKioskHealth01n";
            // The game lets any trader that sells reactor parts find a player the one stock part they still lack. This maker has none to find.
            DataHandler.dictLoot[Marks] = new Loot { strName = Marks, strType = "condition", aCOs = new[] { "IsNotTradingReactorParts=1.0x1" }, aLoots = new string[0] };
            foreach (RingShopModel.Counter c in RingShopModel.Counters)
            {
                DataHandler.dictLoot[c.Prices] = new Loot { strName = c.Prices, strType = "condition", aCOs = new[] { "DiscountSell=1.0x" + c.PriceFactor }, aLoots = new string[0] };
                DataHandler.dictLoot[c.List] = new Loot { strName = c.List, strType = "item", aCOs = new string[0], aLoots = c.Stock };
                Dictionary<string, string> trader = DataHandler.ConvertStringArrayToDict(AsTestudo);
                trader["strLoot"] = c.List;
                trader["strLootSellDiscount"] = c.Prices;
                DataHandler.dictGUIPropMaps[c.Map] = trader;
                DataHandler.dictCOOverlays[c.Kiosk] = new JsonCOOverlay
                {
                    strName = c.Kiosk, strNameShort = "Kiosk", strNameFriendly = RingShopModel.Name, strDesc = RingShopModel.Desc, strCOBase = Like,
                    strImg = sign, strPortraitImg = sign, strImgNorm = bump, strCondLoot = Marks,
                    mapGUIPropMaps = new[] { "Panel A", "Trade", "Trade", "Trade", "Trader", c.Map },
                };
            }
        }

        /// <summary>
        /// Called once for each ship or station spawned whole, on a quiet frame (Migration.Tick). A counter for which there is no room, or
        /// whose placing fails, is tried again the next time its station is spawned.
        /// </summary>
        internal static void GoOver(Ship ship)
        {
            RingShopModel.Counter counter = Array.Find(RingShopModel.Counters, c => c.Station == ship.strRegID);
            if (counter == null || !DataHandler.dictCOOverlays.ContainsKey(counter.Kiosk)) return;
            CondOwner lift = null;
            foreach (CondOwner co in ship.GetMappedCos().Values)
            {
                if (co == null || co.bDestroyed || co.ship != ship) continue;
                if (co.strCODef == counter.Kiosk) return;
                if (co.strCODef == counter.Lift) lift = co;
            }
            string whose = RingShopModel.Name + "'s counter at " + counter.Place;
            if (lift == null) { Plugin.Log.LogWarning(whose + " has no place: the station's lift, from which it is found, is not there."); return; }
            try
            {
                MigrationModel.Spot? at = Place(ship, lift, counter);
                Plugin.Log.LogInfo(whose + (at == null ? ": both its places are taken. It is tried again the next time you come."
                    : ": opened, at " + at.Value.X.ToString("0.#") + ", " + at.Value.Y.ToString("0.#") + "."));
            }
            catch (Exception e) { Plugin.Log.LogError(whose + " could not be placed, and was taken away again: " + e); }
        }

        /// <summary>Stands the counter in the first of its places that is free, whole, or throws and leaves none. Null if none is free.</summary>
        private static MigrationModel.Spot? Place(Ship ship, CondOwner lift, RingShopModel.Counter counter)
        {
            foreach (MigrationModel.Spot spot in counter.Spots)
            {
                MigrationModel.Spot at = RingShopModel.From(lift.tf.position.x, lift.tf.position.y, lift.Item.fLastRotation, counter, spot);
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
                    if (on) try { ship.RemoveCO(kiosk); } catch (Exception e) { Plugin.Log.LogError("Taking " + RingShopModel.Name + "'s counter away again: " + e); }
                    Migration.Discard(kiosk);
                    throw;
                }
                Migration.Discard(kiosk);
            }
            return null;
        }

        /// <summary>
        /// The game's own rules for where a kiosk may stand, tile by tile: a wall behind, floor under it and in front, nothing fitted on
        /// either. Item.CheckFit asks the same, and also that the player's own hand is near it. And nobody stands and nothing lies on its
        /// own tiles.
        /// </summary>
        private static bool Fits(Ship ship, Item kiosk, MigrationModel.Spot at)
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
