using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The definitions of the three electrojets, made at load with the other parts: the compact one from the S-Lift's
    /// family, the other two from the CL-03's; and the change to the stock Chimera, the family's bottom tier. What they do
    /// is in Electrojets.cs, the figures in ElectrojetModel.cs, the notes in docs/ELECTROJET.md.
    /// </summary>
    internal static class ElectrojetParts
    {
        internal const string AnyPart = "IsTsElectrojet";               // every fitted form of ours
        internal const string Miura = "ItmRCSCluster04";                // the stock Chimera
        private const string Push = "StatThrustStrength", Exhaust = "StatThrustExhaustV", Price = "StatBasePrice";
        private static readonly string[] Forms = { "", "Off", "Loose", "Dmg", "DmgLoose" };

        /// <summary>The fitted working heads, on and off, by definition.</summary>
        internal static readonly Dictionary<string, ElectrojetModel.Head> Heads = new Dictionary<string, ElectrojetModel.Head>(StringComparer.Ordinal);
        /// <summary>The Chimera's lines that are changed: for each of its forms, as the game has them and as they are now.</summary>
        internal static readonly Dictionary<string, KeyValuePair<string, string>[]> Changed = new Dictionary<string, KeyValuePair<string, string>[]>(StringComparer.Ordinal);
        internal static int Made, Sold;

        internal static string Name(ElectrojetModel.Head h, string form) { return Equipment.Prefix + h.Figures.Key + form; }

        /// <summary>Makes ours into the batch. Null when all of it can be made, and the Chimera changed; otherwise why not.</summary>
        internal static string Prepare(FittingParts.Batch b)
        {
            Made = 0; Heads.Clear(); Changed.Clear();
            JsonCond simple;
            if (!DataHandler.dictConds.TryGetValue("IsRTA", out simple) || simple == null) return "the condition IsRTA is not in the game's data";
            if (DataHandler.dictConds.ContainsKey(AnyPart)) return "the condition " + AnyPart + " is already in the game's data";
            FittingParts.Hidden(b, simple, AnyPart, "Electrojet", "[us] [is] an electrojet.");
            foreach (string f in Forms)
            {
                JsonCondOwner co;
                if (!DataHandler.dictCOs.TryGetValue(Miura + f, out co) || co == null || co.aStartingConds == null) return Miura + f + " is not in the game's data";
            }
            string why = Make(b, simple, ElectrojetModel.Compact, "RCSCluster01", "IsTSDO", 1, 1, 750.0, "It goes through the hull where an S-Lift would, and burns half as much gas.");
            if (why == null) why = Make(b, simple, ElectrojetModel.Standard, "RCSCluster03", "IsRYO", 2, 2, 1200.0, "It goes through the hull where a CL-03 would.");
            if (why == null) why = Make(b, simple, ElectrojetModel.Large, "RCSCluster03", "IsRYO", 3, 3, 1200.0, "It goes through a straight stretch of hull, three tiles wide. For ships with a reactor.");
            return why;
        }

        /// <summary>What every one of them says about its heater.</summary>
        internal static string Heater(ElectrojetModel.Head h)
        {
            return "It burns ordinary gas from the ship's stock intakes and heats it on the way out. Hot, it gets " + PartFigures.Text(h.Hot) + " times the push out of each kilogram that an S-Lift does, for "
                + h.Power.ToString("0") + " kW at full thrust and in proportion below it. Nothing is drawn between burns. Without that power it fires cold, like any gas jet.";
        }

        private static string Make(FittingParts.Batch b, JsonCond simple, ElectrojetModel.Head head, string theirs, string theirMark, int w, int packed, double stockInstall, string where)
        {
            PartFigures fig = head.Figures;
            string pic = Name(head, ""), mark = "IsTs" + fig.Key;
            JsonPowerInfo stockPower;
            if (!DataHandler.dictPowerInfo.TryGetValue(theirs, out stockPower) || stockPower == null) return "the stock power entry " + theirs + " is not in the game's data";
            if (DataHandler.dictConds.ContainsKey(mark)) return "the condition " + mark + " is already in the game's data";
            FittingParts.Hidden(b, simple, mark, fig.Called, "[us] [is] an electrojet.");
            Family fam = new Family(theirs, "Ts" + fig.Key, Forms);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks[theirMark] = mark;
            foreach (string f in Forms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                JsonItemDef stock = fam.LikeItem[f];
                int more = w - stock.nCols;                 // the large one: the CL-03's own tiles, with one more column like them
                JsonCondOwner co = CoolantParts.Form(b, fam, f, loose ? packed : w, loose ? 2 : 3, pic + (f == "Off" ? "" : f), pic,
                    Wider(stock.aSocketAdds, stock.nCols, 0, more), Wider(stock.aSocketReqs, stock.nCols + 2, 1, more), Wider(stock.aSocketForbids, stock.nCols + 2, 1, more));
                CoolantParts.Describe(co, fig, loose, damaged, "An electric manoeuvring jet. " + where + " " + Heater(head));
                if (f == "Off") co.strNameFriendly = fig.Called + " (Off)";
                co.aStartingConds = CoolantParts.Starting(PeroxideParts.Without(co.aStartingConds, Push, Exhaust), fig, stockInstall, damaged, loose ? new string[0] : new[] { AnyPart });
                // To the game it is a cold jet, which is what it is with nobody to work out its power.
                if (!damaged) co.aStartingConds = PeroxideParts.Plus(co.aStartingConds, TankModel.Line(Push, head.Strength), TankModel.Line(Exhaust, 1.0));
                if (more > 0 && co.mapPoints != null) co.mapPoints = loose ? new[] { "use,0,8" } : damaged ? new[] { "use,0,-32" } : new[] { "use,0,-32", "PowerA,-16,0", "PowerB,16,0" };
                if (co.jsonPI != null) co.jsonPI = fam.Ours;
                if (!loose && !damaged) Heads[co.strName] = head;
                Made++;
            }
            return CoolantParts.Finish(b, fam, stockPower, head.Valve);
        }

        /// <summary>A tile list with its first column (after the border) given again this many times.</summary>
        private static string[] Wider(string[] tiles, int w, int border, int more)
        {
            List<string> all = new List<string>();
            for (int i = 0; i < tiles.Length; i++) { all.Add(tiles[i]); if (i % w == border) for (int n = 0; n < more; n++) all.Add(tiles[i]); }
            return all.ToArray();
        }

        // ---------------------------------------------------------------- the Chimera

        /// <summary>
        /// The stock Chimera becomes the family's bottom tier: its exhaust factor, its price and what it says. Only the
        /// definitions in memory are changed. A save keeps each fitted part's own figures, so Electrojets puts these in
        /// when one is read and the game's own back when it is written: without the mod it is the stock part again.
        /// </summary>
        internal static void Change()
        {
            ElectrojetModel.Head h = ElectrojetModel.Chimera;
            double was = 0.0;
            foreach (string line in DataHandler.dictCOs[Miura].aStartingConds) if (TankModel.Head(line) == Price) was = TankModel.Amount(line);
            foreach (string f in Forms)
            {
                JsonCondOwner co = DataHandler.dictCOs[Miura + f];
                string[] lines = (string[])co.aStartingConds.Clone();
                List<KeyValuePair<string, string>> changed = new List<KeyValuePair<string, string>>();
                for (int i = 0; i < lines.Length; i++)
                {
                    string head = TankModel.Head(lines[i]), now = head == Exhaust ? TankModel.Line(Exhaust, h.Hot)
                        : head == Price ? TankModel.Line(Price, was > 0.0 ? Math.Round(TankModel.Amount(lines[i]) * h.Figures.Price / was) : h.Figures.Price) : null;       // a damaged one keeps its share
                    if (now == null) continue;
                    changed.Add(new KeyValuePair<string, string>(lines[i], now));
                    lines[i] = now;
                }
                co.aStartingConds = lines;
                co.strDesc = "An electric manoeuvring jet by Miura LLC, now gone, and the simplest of the electrojets. It sits across a corner of the hull, and it is light, frail and slow to mend. " + Heater(h);
                Changed[co.strName] = changed.ToArray();
                if (f == "" || f == "Off") Heads[co.strName] = h;
            }
        }

        // ---------------------------------------------------------------- shops

        /// <summary>Each is sold where the stock jet of its size is: the compact one with the S-Lift, the standard one with the CL-03, the large one with the Chimera and, seldom, with the CL-03. Placeholder odds. Returns how many lists.</summary>
        internal static int Sell()
        {
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            string small = Name(ElectrojetModel.Compact, "Loose"), mid = Name(ElectrojetModel.Standard, "Loose"), big = Name(ElectrojetModel.Large, "Loose");
            int sold = 0;
            foreach (KeyValuePair<string, Loot> l in loot)
            {
                if (l.Value == null || l.Key == null || !l.Key.EndsWith("Inv", StringComparison.Ordinal)) continue;
                List<string> lines = new List<string>();
                if (Equipment.Gives(loot, l.Value, "ItmRCSCluster01Loose", 0)) lines.Add(small + "=0.5x2");
                if (Equipment.Gives(loot, l.Value, "ItmRCSCluster03Loose", 0)) { lines.Add(mid + "=0.4x2"); lines.Add(big + "=0.15x1"); }
                if (Equipment.Gives(loot, l.Value, Miura + "Loose", 0)) lines.Add(big + "=0.5x1");
                if (lines.Count == 0 || Equipment.Gives(loot, l.Value, small, 3) || Equipment.Gives(loot, l.Value, big, 3)) continue;
                l.Value.aLoots = PeroxideParts.Plus(l.Value.aLoots ?? new string[0], lines.ToArray());
                sold++;
            }
            return sold;
        }

        /// <summary>Damaged ones, for K-Leg's Scrap Kiosk. Placeholder odds.</summary>
        internal static string[] ScrapLines()
        {
            return new[] { Name(ElectrojetModel.Compact, "DmgLoose") + "=0.1x1|" + Name(ElectrojetModel.Standard, "DmgLoose") + "=0.06x1|" + Name(ElectrojetModel.Large, "DmgLoose") + "=0.03x1" };
        }
    }
}
