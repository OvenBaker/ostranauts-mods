using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The two counters at each drydock (YardModel; docs/YARDS.md). They are kiosks as the game's own Testudo kiosks
    /// are: the stock supply kiosk with another sign, name, stock list and prices. They stand in the level's own ship file
    /// (Drydock.cs), and everything they do is the game's: restock, trade, delivery, saving. A refit counter also buys,
    /// as the game's scrap kiosks do, by a list and a price of its own.
    /// </summary>
    internal static class Yards
    {
        private const string Like = "ItmKioskSupplies01", Bump = "ItmKioskFurnishings01n", PriceList = "CONDTsYardPrices", BuyList = "TsYardTradeIns", BuyPrice = "CONDTsYardTradeIn", TradeIn = "TIsTsTradeIn";
        /// <summary>What a stock Testudo kiosk has for these: a restock a day, and it buys nothing (a refit counter's two lines are changed below).</summary>
        private static readonly string[] AsTestudo =
        {
            "strRestockCond", "IsReadyRestock", "strTicker", "RestockSupplyKiosk", "strLootBuyDiscount", "CONDTraderDiscountBuyKiosk",
            "strLootCTsBuy", "TraderCTsBuyBartender", "strLootCTsSell", "TraderCTsSellChargen",
        };

        // ---------------------------------------------------------------- the definitions

        /// <summary>Called once the equipment is made and sold, so nothing else puts a line of its own on these lists.</summary>
        internal static void Define()
        {
            JsonCondOwner like;
            JsonItemDef drawn;
            if (DataHandler.dictCOOverlays == null || DataHandler.dictGUIPropMaps == null || !DataHandler.dictCOs.TryGetValue(Like, out like) || !DataHandler.dictItemDefs.TryGetValue(like.strItemDef, out drawn)) return;
            DataHandler.dictLoot[PriceList] = new Loot { strName = PriceList, strType = "condition", aCOs = new[] { "DiscountSell=1.0x" + YardModel.PriceFactor }, aLoots = new string[0] };
            DataHandler.dictLoot[BuyPrice] = new Loot { strName = BuyPrice, strType = "condition", aCOs = new[] { "DiscountBuy=1.0x" + YardModel.TradeInFactor }, aLoots = new string[0] };
            DataHandler.dictLoot[BuyList] = new Loot { strName = BuyList, strType = "trigger", aCOs = new[] { TradeIn + "=1.0x1" }, aLoots = new string[0] };
            // Any one of the first list, none of the second, and whatever the game lets be bartered at all ("Forbid" is the game's word for a test that must pass).
            CondTrigger buys = new CondTrigger(TradeIn, YardModel.TradeIns, YardModel.NotTradeIns, null, new[] { "TIsBarter" }) { bAND = false, fChance = 1f, fCount = 1f };
            DataHandler.dictCTs[TradeIn] = buys;
            foreach (YardModel.Counter c in YardModel.Counters)
            {
                if (!c.Dock.InPlay) continue;
                DataHandler.dictLoot[c.List] = new Loot { strName = c.List, strType = "item", aCOs = YardModel.Lines(c, false), aLoots = YardModel.Lines(c, true) };
                Dictionary<string, string> trader = DataHandler.ConvertStringArrayToDict(AsTestudo);
                trader["strLoot"] = c.List;
                trader["strLootSellDiscount"] = PriceList;
                if (c.Buys) { trader["strLootCTsBuy"] = BuyList; trader["strLootBuyDiscount"] = BuyPrice; }
                DataHandler.dictGUIPropMaps[c.Map] = trader;
                bool plain = c.Name == null;      // no name or sign of its own yet
                DataHandler.dictCOOverlays[c.Kiosk] = new JsonCOOverlay
                {
                    strName = c.Kiosk, strNameShort = plain ? like.strNameShort : "Kiosk", strNameFriendly = plain ? like.strNameFriendly : c.Name, strDesc = plain ? like.strDesc : c.Desc, strCOBase = Like,
                    strImg = plain ? drawn.strImg : c.Kiosk, strPortraitImg = plain ? like.strPortraitImg : c.Kiosk, strImgNorm = plain ? drawn.strImgNorm : Bump, strCondLoot = "Blank",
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
    }
}
