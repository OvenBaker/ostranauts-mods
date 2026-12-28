using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The definitions of our nav consoles (ConsoleModel.Kinds), made at load with the fittings and
    /// added with them, all or nothing: each a family copied from the stock nav console's five forms, with a bigger rack,
    /// more room and seats if it has them, and our price, mass and power. A form keeps the condition IsNavStation, which alarms, the PDA link and the ship's own checks
    /// go by, and carries a mark of its kind, which the stock console's jobs are made to refuse. What it does in use is in
    /// Consoles.cs.
    /// </summary>
    internal static class ConsoleParts
    {
        internal const string Shop = "ItmTraderSanDiegoPolarisInv";     // San Diego's Polaris trader, who sells the ones of Polaris's make
        private const string Polaris = "IsPolaris", Zhuangzi = "IsZhuangzi";        // the game's own marks for a maker's things
        private const string Theirs = "StationNav", StockMark = "IsNavStation", StockPicture = "ItmStationNav01", StockLight = "StationNav01";
        private const string StockUse = "GUINavStation", StockSit = "GUINavStationSit";
        internal static readonly string[] Forms = { "", "Off", "Loose", "Dmg", "DmgLoose" };

        /// <summary>
        /// The stock jobs' tests on the stock console, which would otherwise take ours: it is an IsNavStation too. The other
        /// stock tests that ask for one (is there a working console aboard, and the like) are meant to count ours.
        /// </summary>
        internal static readonly string[] JobTests = { "TIsStationNavInstalled", "TIsStationNavInstalledDmg", "TIsStationNavUninstalled" };

        internal static int Made, Sold;
        internal static bool Selling(ConsoleKind kind)
        {
            var setting = kind.Seats > 1 ? Plugin.Tandem : kind.Panels > 1 ? Plugin.TwoPanel : Plugin.Wide;
            return setting == null || setting.Value;
        }

        /// <summary>The size this console's modules are drawn at, in percent. Null, a stock console, is 100.</summary>
        internal static int Drawn(ConsoleKind kind)
        {
            return kind == null ? 100 : kind.Drawn == 100 || Plugin.WideSize == null ? kind.Drawn : Plugin.WideSize.Value;
        }

        /// <summary>The kind of console of ours this is; null for a stock console and everything else.</summary>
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
            FittingParts.Hidden(b, DataHandler.dictConds["IsRTA"], kind.Mark, kind.Called, "[us] [is] a nav console with " + (kind.Panels > 1 ? kind.Panels + " panels." : "one wide panel."));     // FittingParts.Prepare has checked it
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
                int more = kind.Wide - si.nCols;
                JsonCondOwner co = fam.Form(f, kind.Wide, si.aSocketAdds.Length / si.nCols, Picture(b, kind, shape), Picture(b, kind, shape + "n"), Under(b, kind, loose),
                    ConsoleModel.Widen(si.aSocketAdds, si.nCols, more), ConsoleModel.Widen(si.aSocketReqs, si.nCols + 2, more), ConsoleModel.Widen(si.aSocketForbids, si.nCols + 2, more));
                if (kind.HasWorn && !loose && !damaged && Equipment.Art(kind.Def("Wornn") + ".png") != null) Equipment.WornNormal[co.strName] = Picture(b, kind, "Wornn");       // WornNormals: from half worn
                co.mapPoints = ConsoleModel.Points(co.mapPoints, kind.Seats);
                if (kind.Seats > 1) co.aInteractions = Uses(co.aInteractions, kind);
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
                    else conds.Add(head == Polaris && !kind.Polaris ? TankModel.Line(Zhuangzi, 1) : line);
                }
                conds.Add(TankModel.Line(StockMark, 1));
                co.aStartingConds = conds.ToArray();
                co.mapGUIPropMaps = Bare(co.mapGUIPropMaps);
                if (co.jsonPI != null) co.jsonPI = kind.Name;
                Made++;
            }
            why = kind.Seats > 1 ? SeatActions(b, kind) : null;
            if (why == null) why = fam.CopyJobs();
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
        /// Using the console from either seat: the game's Use and Sit once for each, walking up to that seat and sitting down
        /// in it. From there on it is the game's own (GUINavStationAllow), which its code knows a pilot or gunner by.
        /// </summary>
        private static string SeatActions(FittingParts.Batch b, ConsoleKind kind)
        {
            JsonInteraction use, sit;
            if (!DataHandler.dictInteractions.TryGetValue(StockUse, out use) || use == null) return "the action " + StockUse + " is not in the game's data";
            if (!DataHandler.dictInteractions.TryGetValue(StockSit, out sit) || sit == null) return "the action " + StockSit + " is not in the game's data";
            if (use.strTargetPoint != ConsoleModel.Stand || sit.strTeleport != ConsoleModel.Sit || use.aInverse == null || use.aInverse.Length != 1 || use.aInverse[0].Split(',')[0] != StockSit)
                return "the game's way of sitting down at a nav console has changed";
            for (int seat = 1; seat <= kind.Seats; seat++)
            {
                JsonInteraction u = use.Clone(), s = sit.Clone();
                u.strName = kind.UseAction(seat);
                u.strTitle = use.strTitle + " " + ConsoleModel.Side(seat) + " Seat";
                u.strTargetPoint = ConsoleModel.Point(ConsoleModel.Stand, seat);
                u.aInverse = new[] { use.aInverse[0].Replace(StockSit, kind.SitAction(seat)) };
                s.strName = kind.SitAction(seat);
                s.strTeleport = ConsoleModel.Point(ConsoleModel.Sit, seat);
                b.Ias[u.strName] = u;
                b.Ias[s.strName] = s;
            }
            return null;
        }

        /// <summary>A form's actions with a Use for each seat, the right first, in place of the game's one.</summary>
        private static string[] Uses(string[] stock, ConsoleKind kind)
        {
            List<string> does = new List<string>();
            foreach (string a in stock)
                if (a != StockUse) does.Add(a);
                else for (int seat = kind.Seats; seat > 0; seat--) does.Add(kind.UseAction(seat));
            return does.ToArray();
        }

        /// <summary>What a working form shows through its own picture as it wears: its worn picture if its kind has them, as CoolantParts.Form does it, otherwise the broken one.</summary>
        private static string Under(FittingParts.Batch b, ConsoleKind kind, bool loose)
        {
            string worn = loose ? "WornLoose" : "Worn";
            return Picture(b, kind, kind.HasWorn && Equipment.Art(kind.Def(worn) + ".png") != null ? worn : loose ? "DmgLoose" : "Dmg");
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

        private static double Amount(JsonCondOwner co, string cond)
        {
            foreach (string line in co.aStartingConds ?? new string[0]) if (TankModel.Head(line) == cond) return TankModel.Amount(line);
            return 0.0;
        }

        // ---------------------------------------------------------------- shops

        /// <summary>Puts each kind of Polaris's on its trader's list, on a line of its own. Returns how many lists. The rest are sold elsewhere (AvailabilityModel.Stock).</summary>
        internal static int Sell()
        {
            Loot list;
            if (!DataHandler.dictLoot.TryGetValue(Shop, out list) || list == null) return 0;
            List<string> stock = new List<string>(list.aLoots ?? new string[0]);
            int kinds = 0;
            foreach (ConsoleKind kind in ConsoleModel.Kinds)
            {
                if (kind.Stock == null || !Selling(kind)) continue;
                kinds++;
                if (!Equipment.Gives(DataHandler.dictLoot, list, kind.Def("Loose"), 0)) stock.Add(kind.Def("Loose") + "=" + kind.Stock);
            }
            list.aLoots = stock.ToArray();
            return kinds > 0 ? 1 : 0;
        }
    }
}
