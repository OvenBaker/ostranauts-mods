using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The definitions of the nav consoles with several panels (ConsoleModel.Kinds), made at load with the fittings and
    /// added with them, all or nothing: each a family copied from the stock nav console's five forms, with a bigger rack
    /// and our price, mass and power. A form keeps the condition IsNavStation, which alarms, the PDA link and the ship's own checks
    /// go by, and carries a mark of its kind, which the stock console's jobs are made to refuse. What it does in use is in
    /// Consoles.cs.
    /// </summary>
    internal static class ConsoleParts
    {
        internal const string Shop = "ItmTraderSanDiegoPolarisInv";     // San Diego's Polaris trader: the one shop that sells them
        private const string Theirs = "StationNav", StockMark = "IsNavStation", StockPicture = "ItmStationNav01", StockLight = "StationNav01";
        internal static readonly string[] Forms = { "", "Off", "Loose", "Dmg", "DmgLoose" };

        /// <summary>
        /// The stock jobs' tests on the stock console, which would otherwise take ours: it is an IsNavStation too. The other
        /// stock tests that ask for one (is there a working console aboard, and the like) are meant to count ours.
        /// </summary>
        internal static readonly string[] JobTests = { "TIsStationNavInstalled", "TIsStationNavInstalledDmg", "TIsStationNavUninstalled" };

        internal static int Made, Sold;
        internal static bool Selling { get { return Plugin.TwoPanel == null || Plugin.TwoPanel.Value; } }

        /// <summary>The kind of console with several panels this is; null for a stock console and everything else.</summary>
        internal static ConsoleKind KindOf(CondOwner co)
        {
            if (co == null) return null;
            foreach (ConsoleKind k in ConsoleModel.Kinds) if (co.HasCond(k.Mark)) return k;
            return null;
        }

        internal static string Prepare(FittingParts.Batch b)
        {
            Dictionary<string, CondTrigger> cts = DataHandler.dictCTs;
            JsonPowerInfo stockPower;
            if (!DataHandler.dictPowerInfo.TryGetValue(Theirs, out stockPower) || stockPower == null) return "the stock nav console's power entry " + Theirs + " is not in the game's data";
            foreach (string t in JobTests) if (!cts.ContainsKey(t) || cts[t] == null) return "the test " + t + " is not in the game's data";
            List<string> marks = new List<string>();
            Made = 0;
            foreach (ConsoleKind kind in ConsoleModel.Kinds)
            {
                string why = Console(b, kind, stockPower);
                if (why != null) return why;
                marks.Add(kind.Mark);
            }
            foreach (string t in JobTests)
            {
                CondTrigger refusing = cts[t].Clone();
                refusing.aForbids = FittingParts.With(cts[t].aForbids, marks.ToArray());
                b.StockCts[t] = refusing;
            }
            return null;
        }

        private static string Console(FittingParts.Batch b, ConsoleKind kind, JsonPowerInfo stockPower)
        {
            FittingParts.Hidden(b, DataHandler.dictConds["IsRTA"], kind.Mark, kind.Called, "[us] [is] a nav console with " + kind.Panels + " panels.");     // FittingParts.Prepare has checked it
            Family fam = new Family(Theirs, kind.Name, Forms);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks[StockMark] = kind.Mark;
            double price = Amount(fam.Like["Loose"], "StatBasePrice"), broken = Amount(fam.Like["DmgLoose"], "StatBasePrice");
            foreach (string f in Forms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                JsonItemDef si = fam.LikeItem[f];
                string shape = (damaged ? "Dmg" : "") + (loose ? "Loose" : "");
                JsonCondOwner co = fam.Form(f, si.nCols, si.aSocketAdds.Length / si.nCols, Picture(b, kind, shape), Picture(b, kind, shape + "n"), Picture(b, kind, loose ? "DmgLoose" : "Dmg"),
                    Same(si.aSocketAdds), Same(si.aSocketReqs), Same(si.aSocketForbids));
                fam.Items[fam.Items.Count - 1].aLights = Lights(b, kind, si.aLights);
                co.strNameFriendly = kind.Called + (damaged ? (loose ? " (Damaged, Loose)" : " (Damaged)") : loose ? " (Loose)" : f == "Off" ? " (Off)" : "");
                co.strNameShort = kind.Short;
                co.strDesc = kind.Desc;
                co.nContainerWidth = kind.RackW;
                co.nContainerHeight = kind.RackH;
                List<string> conds = new List<string>();
                foreach (string line in co.aStartingConds)
                {
                    string head = TankModel.Head(line);
                    if (head == "StatMass") conds.Add(TankModel.Line(head, kind.Mass));
                    else if (head == "StatBasePrice") conds.Add(TankModel.Line(head, damaged ? kind.DamagedPrice(price, broken) : kind.Price));
                    else conds.Add(line);
                }
                conds.Add(TankModel.Line(StockMark, 1));
                co.aStartingConds = conds.ToArray();
                co.mapGUIPropMaps = Bare(co.mapGUIPropMaps);
                if (co.jsonPI != null) co.jsonPI = kind.Name;
                Made++;
            }
            why = fam.CopyJobs();
            if (why == null) why = fam.CopyDamage();
            foreach (string act in new[] { stockPower.strIntPowerOn, stockPower.strIntPowerOff })
            {
                if (why == null) why = fam.CopyAction(act);
                if (why == null) why = fam.CopyLoot(fam.Ias[fam.Mine(act)].objLootModeSwitch);
            }
            if (why != null) return why;
            JsonPowerInfo power = Family.Copy(stockPower);
            power.strName = kind.Name;
            power.fAmount *= kind.Power;
            power.strIntPowerOn = fam.Mine(stockPower.strIntPowerOn);
            power.strIntPowerOff = fam.Mine(stockPower.strIntPowerOff);
            b.Power[power.strName] = power;
            b.Families.Add(fam);
            return null;
        }

        /// <summary>
        /// Our picture when there is one (a PNG named ItmTsStationNav2, ...n, ...Loose, ...Loosen, ...Dmg, ...Dmgn, ...DmgLoose
        /// or ...DmgLoosen in Torchship/res or the mod's plugin folder), otherwise the stock console's of the same shape.
        /// </summary>
        private static string Picture(FittingParts.Batch b, ConsoleKind kind, string shape)
        {
            string ours = kind.Def(shape);
            if (Equipment.Art(ours + ".png") == null) return StockPicture + shape;
            b.Pictures.Add(ours + ".png");
            return ours;
        }

        /// <summary>
        /// The glow of the screens and keys, laid over the console while it is on: a light of our own like the stock one, with
        /// our picture (ItmLitTsStationNav2). It lines up with our picture of the console and no other, so without both the
        /// stock light stays. The stock console's other lights stay too.
        /// </summary>
        private static string[] Lights(FittingParts.Batch b, ConsoleKind kind, string[] stock)
        {
            JsonLight like;
            if (stock == null || Array.IndexOf(stock, StockLight) < 0 || !DataHandler.dictLights.TryGetValue(StockLight, out like) || like == null) return stock;
            string glow = "ItmLit" + kind.Name;
            if (Equipment.Art(kind.Def("") + ".png") == null || Equipment.Art(glow + ".png") == null) return stock;
            JsonLight ours = Family.Copy(like);
            ours.strName = kind.Name;
            ours.strImg = glow;
            b.Lights[ours.strName] = ours;
            b.Pictures.Add(glow + ".png");
            return Array.ConvertAll(stock, l => l == StockLight ? ours.strName : l);
        }

        /// <summary>
        /// The stock panels' maps without the stock layout, which has a place for every module: ours starts with nothing
        /// mounted, and its layouts are made when it is first opened.
        /// </summary>
        private static string[] Bare(string[] maps)
        {
            if (maps == null) return null;
            List<string> mine = new List<string>();
            for (int i = 0; i < maps.Length; i += 2)
                if (maps[i] != ConsoleModel.FirstLayout) { mine.Add(maps[i]); if (i + 1 < maps.Length) mine.Add(maps[i + 1]); }
            return mine.ToArray();
        }

        private static string[] Same(string[] list) { return (string[])list.Clone(); }

        private static double Amount(JsonCondOwner co, string cond)
        {
            foreach (string line in co.aStartingConds ?? new string[0]) if (TankModel.Head(line) == cond) return TankModel.Amount(line);
            return 0.0;
        }

        // ---------------------------------------------------------------- shops

        /// <summary>Puts each kind on the trader's list, on a line of its own. Returns how many lists.</summary>
        internal static int Sell()
        {
            Loot list;
            if (!DataHandler.dictLoot.TryGetValue(Shop, out list) || list == null) return 0;
            List<string> stock = new List<string>(list.aLoots ?? new string[0]);
            foreach (ConsoleKind kind in ConsoleModel.Kinds)
                if (!Equipment.Gives(DataHandler.dictLoot, list, kind.Def("Loose"), 0)) stock.Add(kind.Def("Loose") + "=" + kind.Stock);
            list.aLoots = stock.ToArray();
            return 1;
        }
    }
}
