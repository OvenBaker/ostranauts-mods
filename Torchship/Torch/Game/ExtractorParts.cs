using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The oxygen extractor's and the gas extractor's definitions, made at load with the tanks and fittings and added with
    /// them, all or nothing. Both are copied from the stock contaminant scrubber's five forms (running, off, loose, damaged,
    /// damaged loose), which gives them the game's own power, wiring, jobs, damage, sound and control panel, with its on, auto
    /// and off knob and its sensor input. What they do is in Extractors.cs, the sums and figures in ExtractorModel.cs.
    /// </summary>
    internal static class ExtractorParts
    {
        internal const string AnyPart = "IsTsExtractorAny";         // every form of both
        internal const string OxygenMark = "IsTsOxygen", GasMark = "IsTsExtractor";
        internal const string Action = "ACTTsProduct";                 // + A or B, and the pick the product is on now
        private const string Stock = "AtmoScrubber02", StockPanel = "GUIAtmoScrubber02", StockMark = "IsAtmoScrubber02", Ready = "IsReadyPumpAir";
        /// <summary>The control panel's text and settings, for both.</summary>
        internal const string PanelMap = "TsExtractor";
        /// <summary>What the gas extractor draws from: a vessel, never the room.</summary>
        internal const string Feed = "TIsTsExtractorFeed";
        // The points gas goes in and out by.
        internal const string In = "GasInput", OutA = "GasOutput", OutB = "GasOutputB", OutWaste = "GasOutputWaste";

        internal static int Made, Sold;

        private static readonly string[] Forms = { "", "Off", "OffLoose", "Dmg", "DmgLoose" };

        /// <summary>What a product is set to, when it is not what a new one is on: the mark stays through saves and every change of form.</summary>
        internal static string Mark(int product, int pick) { return "IsTsExtract" + ExtractorModel.Products[product] + ExtractorModel.Picks[pick].Key; }
        internal static string ActionOf(int product, int pick) { return Action + ExtractorModel.Products[product] + ExtractorModel.Picks[pick].Key; }

        internal static string Def(PartFigures fig, string form) { return Equipment.Prefix + fig.Key + form; }

        // Where things are, from the middle of the footprint, 16 to a tile, +y up. The oxygen extractor is one tile wide: the
        // intake, two of case with the socket under the lower, the ring. The gas extractor's case is the left two columns of three, rows 2 to 5 of six.
        internal static readonly string[] OxygenPoints = { "use,0,-8", In + ",0,24", OutA + ",0,-24", "PowerA,0,-8" };
        internal static readonly string[] GasPoints = { "use,-16,8", In + ",-16,40", OutA + ",16,8", OutB + ",16,-8", OutWaste + ",-16,-40", "PowerA,-16,-24" };

        // The tiles, a row at a time from the top: # the case, o a tile left open for a bottle or fitting, and the rest not claimed.
        internal static readonly string[] OxygenTiles = { "o", "#", "#", "o" };
        internal static readonly string[] GasTiles = { "o..", "##.", "##o", "##o", "##.", "o.." };

        private static string[] Tiles(string[] rows, bool border, string solid, string open)
        {
            int w = rows[0].Length;
            List<string> all = new List<string>();
            if (border) all.AddRange(CoolantParts.Rows(w + 2, "Blank"));
            foreach (string row in rows)
            {
                if (border) all.Add("Blank");
                foreach (char c in row) all.Add(c == '#' ? solid : c == 'o' ? open : "Blank");
                if (border) all.Add("Blank");
            }
            if (border) all.AddRange(CoolantParts.Rows(w + 2, "Blank"));
            return all.ToArray();
        }

        internal static string Prepare(FittingParts.Batch b)
        {
            Made = 0;
            Dictionary<string, JsonCond> conds = DataHandler.dictConds;
            JsonCond simple, shown;
            JsonPowerInfo stockPower;
            JsonGasRespire stockGas;
            JsonInteraction panel;
            if (!conds.TryGetValue("IsRTA", out simple) || simple == null) return "the condition IsRTA is not in the game's data";
            if (!conds.TryGetValue("IsVesselN2", out shown) || shown == null) return "the condition IsVesselN2 is not in the game's data";
            if (!conds.ContainsKey(Ready)) return "the condition " + Ready + " is not in the game's data";
            if (!DataHandler.dictPowerInfo.TryGetValue(Stock, out stockPower) || stockPower == null) return "the stock scrubber's power entry " + Stock + " is not in the game's data";
            if (!DataHandler.dictGasRespires.TryGetValue(Stock, out stockGas) || stockGas == null) return "the stock scrubber's gas entry " + Stock + " is not in the game's data";
            if (!DataHandler.dictInteractions.TryGetValue("GUISensor", out panel) || panel == null) return "the action GUISensor is not in the game's data";
            foreach (string t in new[] { "TILFixtureAdds", "TILObstruction", "TILFloor" }) if (!DataHandler.dictLoot.ContainsKey(t)) return "the tile list " + t + " is not in the game's data";
            Dictionary<string, string> stockMap;
            if (DataHandler.dictGUIPropMaps == null || !DataHandler.dictGUIPropMaps.TryGetValue(Stock, out stockMap) || stockMap == null) return "the stock scrubber's panel " + Stock + " is not in the game's data";
            if (DataHandler.dictGUIPropMaps.ContainsKey(PanelMap)) return "the panel " + PanelMap + " is already in the game's data";
            b.Panels[PanelMap] = new Dictionary<string, string>(stockMap) { ["strTitle"] = "Unscrew for Sensor Input Signal", ["strFriendlyName"] = "Extractor" };

            List<string> marks = new List<string> { AnyPart, OxygenMark, GasMark }, tests = new List<string> { Feed };
            FittingParts.Hidden(b, simple, AnyPart, "Extractor", "[us] [is] an extractor.");
            FittingParts.Hidden(b, simple, OxygenMark, ExtractorModel.Oxygen.Called, "[us] [is] an oxygen extractor.");
            FittingParts.Hidden(b, simple, GasMark, ExtractorModel.Gas.Called, "[us] [is] a gas extractor.");
            FittingParts.Ct(b, Feed, new[] { "IsAirtight" }, new[] { "IsHuman", "IsRoom" });
            for (int p = 0; p < ExtractorModel.Products.Length; p++)
            {
                List<string> others = new List<string> { "IsDamaged" };
                for (int i = 0; i < ExtractorModel.Picks.Length; i++) if (i != ExtractorModel.First[p]) others.Add(Mark(p, i));
                for (int i = 0; i < ExtractorModel.Picks.Length; i++)
                {
                    ExtractorModel.Pick now = ExtractorModel.Picks[i], next = ExtractorModel.Picks[ExtractorModel.Next(i)];
                    string product = "Product " + ExtractorModel.Products[p], ring = p == 0 ? "upper" : "lower", test = "TIsTsExtract" + ExtractorModel.Products[p] + now.Key;
                    bool first = i == ExtractorModel.First[p];
                    if (!first)
                    {
                        FittingParts.Shown(b, shown, Mark(p, i), product + ": " + now.Called, product + (now.IsOff ? " is off: nothing goes to that ring." : " is " + now.Called + "."), true);
                        marks.Add(Mark(p, i));
                    }
                    FittingParts.Ct(b, test, first ? new[] { GasMark, "IsInstalled" } : new[] { GasMark, "IsInstalled", Mark(p, i) }, first ? others.ToArray() : new[] { "IsDamaged" });
                    tests.Add(test);
                    FittingParts.Act(b, panel, ActionOf(p, i), product + ": " + Capital(now.Called) + " (next: " + next.Called + ")", "[us] [is] setting product " + ExtractorModel.Products[p] + " on [them].",
                        (now.IsOff ? "Product " + ExtractorModel.Products[p] + " is off: nothing goes to the " + ring + " ring on the right." : Capital(now.Called) + " goes to the " + ring + " ring on the right.")
                        + (next.IsOff ? " This turns it off." : " This changes it to " + next.Called + "."), test);
                    if (DataHandler.dictInteractions.ContainsKey(ActionOf(p, i))) return "the action " + ActionOf(p, i) + " is already in the game's data";
                }
            }
            foreach (string m in marks) if (conds.ContainsKey(m)) return "the condition " + m + " is already in the game's data";
            foreach (string t in tests) if (DataHandler.dictCTs.ContainsKey(t)) return "the test " + t + " is already in the game's data";

            string why = Make(b, ExtractorModel.Oxygen, OxygenMark, true, OxygenTiles, 3, OxygenPoints, ExtractorModel.OxygenWatts, stockPower, stockGas,
                "Takes oxygen, and nothing else, from the vessel standing at its nozzle, or from the room if none is there, and presses it into the vessel on its ring. With no vessel on the ring the oxygen goes back into the room. "
                + "From ordinary cabin air it gives about a gram a second; from richer gas, up to four. It cannot tell when a vessel is full and goes on filling until the vessel bursts, unless a pressure valve is fitted.");
            if (why != null) return why;
            return Make(b, ExtractorModel.Gas, GasMark, false, GasTiles, 4, GasPoints, ExtractorModel.GasWatts, stockPower, stockGas,
                "Sorts a mixture. It draws from a vessel, coupler or hose on its top ring, never from the room, and sends two gases of your choice out pure by the two rings on its right side. Everything else leaves by the waste ring at the bottom. "
                + "Each product is set in its menu. A ring with no vessel on it vents into the room, waste included. It cannot tell when a vessel is full and goes on filling until the vessel bursts, unless a pressure valve is fitted: one valve guards all three outlets, and stops the whole machine.");
        }

        private static string Capital(string s) { return char.ToUpperInvariant(s[0]) + s.Substring(1); }

        private static string Make(FittingParts.Batch b, PartFigures fig, string mark, bool kang, string[] tiles, int packedH, string[] points, double watts, JsonPowerInfo stockPower, JsonGasRespire stockGas, string desc)
        {
            Family fam = new Family(Stock, "Ts" + fig.Key, Forms);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks[StockMark] = mark;
            int w = tiles[0].Length, h = tiles.Length;
            string pic = Def(fig, "");
            foreach (string f in Forms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal), working = !loose && !damaged;
                // Running, it wears the dark picture until gas moves: Extractors lights the lamp.
                JsonCondOwner co = CoolantParts.Form(b, fam, f, loose ? w == 1 ? 1 : 2 : w, loose ? packedH : h, pic + (f == "" ? "" : CoolantParts.Suffix(f)), pic,
                    loose ? null : Tiles(tiles, false, "TILFixtureAdds", "Blank"), loose ? null : Tiles(tiles, true, "TILFloor", "TILFloor"), loose ? null : Tiles(tiles, true, "TILObstruction", "Blank"));
                Made++;
                CoolantParts.Describe(co, fig, loose, damaged, desc);
                if (f == "Off") co.strNameFriendly = fig.Called + " (Off)";
                // The stock scrubber warms its room as a hot plate; these warm it by what they draw, as Ad Aspera has other equipment do.
                List<string> starting = new List<string>(Array.FindAll(CoolantParts.Starting(co.aStartingConds, fig, 450.0, damaged, new[] { AnyPart }), l =>
                {
                    string head = TankModel.Head(l);
                    return head != "IsReadyHeat" && head != "StatHeatArea" && head != "StatHeatVol" && head != "StatSolidTemp" && (kang || head != "IsKang");
                }));
                if (f == "") starting.Add(TankModel.Line(Ready, 1));        // with no sensor picked, AUTO asks the machine itself, and it is ready
                co.aStartingConds = starting.ToArray();
                co.mapPoints = working ? points : loose ? new[] { "use,0,0" } : new[] { points[0], points[points.Length - 1] };
                List<string> cmds = new List<string>();
                foreach (string c in co.aUpdateCommands ?? new string[0]) if (c != null && !c.StartsWith("Heater,", StringComparison.Ordinal)) cmds.Add(c);
                co.aUpdateCommands = cmds.ToArray();
                if (co.mapGUIPropMaps != null) co.mapGUIPropMaps = Array.ConvertAll(co.mapGUIPropMaps, m => m == Stock ? PanelMap : m);
                co.mapChargeProfiles = null;        // the stock scrubber's, which nothing here uses
                List<string> acts = new List<string>(Array.ConvertAll(co.aInteractions, a => a == StockPanel ? fam.Mine(a) : a));
                if (working && mark == GasMark)
                    for (int p = 0; p < ExtractorModel.Products.Length; p++) for (int i = 0; i < ExtractorModel.Picks.Length; i++) acts.Add(ActionOf(p, i));
                if (working) { acts.Add(FittingParts.RegulatorFit); acts.Add(FittingParts.RegulatorRemove); }
                co.aInteractions = acts.ToArray();
                if (co.jsonPI != null) co.jsonPI = fam.Ours;
            }
            b.Pictures.Add(pic + "On.png"); b.Pictures.Add(pic + "Stop.png");

            // The game's own gas pump runs its clock, its sensor and its sound; what moves is ours (Extractors).
            JsonGasRespire gas = Family.Copy(stockGas);
            gas.strName = fam.Ours;
            gas.aGases = new JsonGasRespireData[0];
            if (mark == GasMark) gas.strCTA = Feed;
            b.Respires[gas.strName] = gas;
            why = fam.CopyAction(StockPanel);
            return why ?? CoolantParts.Finish(b, fam, stockPower, watts);
        }

        // ---------------------------------------------------------------- shops

        /// <summary>Kang's own counter at the San Diego Mall sells the stock scrubbers: Kang's things there, and no other maker's.</summary>
        internal const string KangCounter = "ItmTraderSanDiegoKangInv";

        /// <summary>The traders' lists that sell a stock loose scrubber by name. Returns how many lists.</summary>
        internal static int Sell()
        {
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            string oxygen = AvailabilityModel.For(Shop.Scrubbers, "oxygen")[0], gas = AvailabilityModel.For(Shop.Scrubbers, "extractor")[0];
            int sold = 0;
            foreach (KeyValuePair<string, Loot> l in loot)
            {
                if (l.Value == null || l.Key == null || !l.Key.EndsWith("Inv", StringComparison.Ordinal)) continue;
                if (!Equipment.Gives(loot, l.Value, "Itm" + Stock + "OffLoose", 3) && !Equipment.Gives(loot, l.Value, "ItmAtmoScrubber01OffLoose", 3)) continue;
                if (Equipment.Gives(loot, l.Value, Def(ExtractorModel.Oxygen, "OffLoose"), 3)) continue;
                l.Value.aLoots = PeroxideParts.Plus(l.Value.aLoots ?? new string[0], l.Key == KangCounter ? new[] { oxygen } : new[] { oxygen, gas });
                sold++;
            }
            return sold;
        }

        /// <summary>Damaged ones, for K-Leg's Scrap Kiosk.</summary>
        internal static string[] ScrapLines() { return AvailabilityModel.For(Shop.KLegScrap, "extractor"); }
    }
}
