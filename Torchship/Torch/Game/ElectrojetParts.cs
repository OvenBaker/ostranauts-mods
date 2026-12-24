using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The definitions of the electrojets and their heaters, made at load with the other parts from the lines of
    /// ElectrojetModel's table, each from the stock part whose tiles it takes; and the change to the stock Chimera, the
    /// family's bottom tier. What they do is in Electrojets.cs, the notes in docs/ELECTROJET.md.
    /// </summary>
    internal static class ElectrojetParts
    {
        internal const string AnyPart = "IsTsElectrojet";               // every fitted form of ours
        internal const string Miura = "ItmRCSCluster04";                // the stock Chimera
        private const string HeaterMark = "IsTsJetHeater";              // every form of a heater unit, where the Kang it is made from says it is an intake
        private const string Push = "StatThrustStrength", Exhaust = "StatThrustExhaustV", Price = "StatBasePrice";
        private static readonly string[] Forms = { "", "Off", "Loose", "Dmg", "DmgLoose" };
        /// <summary>The stock parts a line can take its tiles from, with the mark each one's jobs know it by.</summary>
        private static readonly Dictionary<string, string> Marks = new Dictionary<string, string>
            { { "RCSCluster01", "IsTSDO" }, { "RCSCluster02", "IsHalvorson" }, { "RCSCluster03", "IsRYO" }, { "RCSCluster04", "IsMiura" }, { "RCSDistro01", "IsMiura" }, { "RCSDistro02", "IsKang" } };

        /// <summary>The fitted working heads, on and off, by definition, the Chimera's too.</summary>
        internal static readonly Dictionary<string, ElectrojetModel.Head> Heads = new Dictionary<string, ElectrojetModel.Head>(StringComparer.Ordinal);
        /// <summary>The fitted heaters, on, off and broken, the heating intake too.</summary>
        internal static readonly Dictionary<string, ElectrojetModel.Heater> Heaters = new Dictionary<string, ElectrojetModel.Heater>(StringComparer.Ordinal);
        /// <summary>The Chimera's lines that are changed: for each of its forms, as the game has them and as they are now.</summary>
        internal static readonly Dictionary<string, KeyValuePair<string, string>[]> Changed = new Dictionary<string, KeyValuePair<string, string>[]>(StringComparer.Ordinal);
        internal static int Made, Sold;

        internal static string Name(ElectrojetModel.Part p, string form) { return Equipment.Prefix + p.Key + form; }

        internal static void Clear() { Made = Sold = 0; Heads.Clear(); Heaters.Clear(); Changed.Clear(); }

        /// <summary>Makes ours into the batch. Null when all of it can be made, and the Chimera changed; otherwise why not.</summary>
        internal static string Prepare(FittingParts.Batch b)
        {
            Clear();
            JsonCond simple;
            if (!DataHandler.dictConds.TryGetValue("IsRTA", out simple) || simple == null) return "the condition IsRTA is not in the game's data";
            if (DataHandler.dictConds.ContainsKey(AnyPart)) return "the condition " + AnyPart + " is already in the game's data";
            FittingParts.Hidden(b, simple, AnyPart, "Electrojet", "[us] [is] an electrojet.");
            if (DataHandler.dictConds.ContainsKey(HeaterMark)) return "the condition " + HeaterMark + " is already in the game's data";
            FittingParts.Hidden(b, simple, HeaterMark, "Gas heater", "[us] [is] a gas heater.");
            foreach (string f in Forms)
            {
                JsonCondOwner co;
                if (!DataHandler.dictCOs.TryGetValue(Miura + f, out co) || co == null || co.aStartingConds == null) return Miura + f + " is not in the game's data";
            }
            foreach (ElectrojetModel.Head h in ElectrojetModel.Ours)
            {
                string why = Make(b, simple, h, h.Wider, Heater(h));
                if (why != null) return why;
            }
            foreach (ElectrojetModel.Heater i in ElectrojetModel.Heaters)
            {
                string why = Make(b, simple, i, 0, Heats(i));
                if (why != null) return why;
            }
            return null;
        }

        /// <summary>What every head says about its heat.</summary>
        internal static string Heater(ElectrojetModel.Head h)
        {
            string says = "It burns ordinary gas from the ship's stock intakes", push = " times the push out of each kilogram that an S-Lift does", most = PartFigures.Text(h.Hottest);
            if (h.Own <= 0.0)
                return says + " and has no heater of its own: gas heaters and peroxide intakes, anywhere aboard, feed it hot gas. With " + h.Need.ToString("0") + " kW of heat at full thrust it gets " + most + push + ", as hot as it can stand. With less it gets less, and with none it fires cold, like any gas jet.";
            return says + " and heats it on the way out. It gets " + PartFigures.Text(Math.Round(h.Alone, 2)) + push + ", for " + h.Power.ToString("0") + " kW at full thrust. Pushing forward, sideways and turning at once, its gas is less hot. Nothing is drawn between burns. Without that power it fires cold, like any gas jet."
                + (h.Takes ? " Gas that comes to it hot, from gas heaters or a peroxide intake anywhere aboard, it heats further, up to " + most + " times." : "");
        }

        private static string Heats(ElectrojetModel.Heater i)
        {
            return "It puts up to " + i.Kw.ToString("#,0") + " kW of heat into the gas of the jets that take hot gas; stock jets do not. The harder they burn, the less hot it gets them. All the heaters aboard work together, wherever they stand; it needs only power. "
                + "It draws that while those jets fire and nothing between burns, and warms the room it stands in.";
        }

        private static string Make(FittingParts.Batch b, JsonCond simple, ElectrojetModel.Part part, int more, string works)
        {
            string pic = Name(part, ""), mark = "IsTs" + part.Key, theirMark;
            ElectrojetModel.Head head = part as ElectrojetModel.Head;
            JsonPowerInfo stockPower;
            if (!Marks.TryGetValue(part.Stock, out theirMark)) return part.Key + " takes its tiles from " + part.Stock + ", which is not a jet or an intake we know";
            if (more > 0 && part.Stock != "RCSCluster03") return part.Key + ": only the CL-03 can be made wider";
            if (!DataHandler.dictPowerInfo.TryGetValue(part.Stock, out stockPower) || stockPower == null) return "the stock power entry " + part.Stock + " is not in the game's data";
            if (DataHandler.dictConds.ContainsKey(mark)) return "the condition " + mark + " is already in the game's data";
            FittingParts.Hidden(b, simple, mark, part.Called, head != null ? "[us] [is] an electrojet." : "[us] [is] a gas heater.");
            Family fam = new Family(part.Stock, "Ts" + part.Key, Forms);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks[theirMark] = mark;
            ElectrojetModel.Heater heater = part as ElectrojetModel.Heater;
            bool floor = heater != null && heater.Wide > 0;                 // a unit on tiles of its own, and no intake
            if (floor) fam.Marks["IsRCSReg"] = HeaterMark;
            // The stock part's own work, toughness and valve power, and as much again for each part of its width that is added.
            double bigger = 1.0 + (double)more / fam.LikeItem[""].nCols, install = Stock(fam, "", "StatInstallProgressMax");
            PartFigures fig = new PartFigures(part.Key, part.Called, part.Mass, part.Price, install * bigger, Stock(fam, "Dmg", "StatRepairProgressMax") * bigger, Stock(fam, "", "StatDamageMax"), "the " + part.Stock + "'s work and toughness");
            foreach (string f in Forms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                JsonItemDef stock = fam.LikeItem[f];
                int w = stock.nCols;
                JsonCondOwner co = floor ? CoolantParts.Form(b, fam, f, heater.Wide, heater.Deep, pic + (f == "Off" ? "" : f), pic, loose ? null : TankModel.Footprint(heater.Wide, heater.Deep, "TILFixtureAdds"), loose ? null : Floor(heater, "TILFloor"), loose ? null : Floor(heater, "TILObstruction")) : CoolantParts.Form(b, fam, f, w + more, stock.aSocketAdds.Length / w, pic + (f == "Off" ? "" : f), pic,
                    Wider(stock.aSocketAdds, w, 0, more), Wider(stock.aSocketReqs, w + 2, 1, more), Wider(stock.aSocketForbids, w + 2, 1, more));
                CoolantParts.Describe(co, fig, loose, damaged, part.Says + " " + works);
                if (f == "Off") co.strNameFriendly = fig.Called + " (Off)";
                co.aStartingConds = CoolantParts.Starting(PeroxideParts.Without(co.aStartingConds, Push, Exhaust), fig, install, damaged, loose ? new string[0] : new[] { AnyPart });
                // To the game a head is a cold jet, which is what it is with nobody to work out its power.
                if (head != null && !damaged) co.aStartingConds = PeroxideParts.Plus(co.aStartingConds, TankModel.Line(Push, head.Strength), TankModel.Line(Exhaust, 1.0));
                co.mapPoints = !floor ? Points(co.mapPoints, more, head != null ? head.Socket : null) : loose || damaged ? null : new[] { "Power," + -8 * (heater.Wide - 1) + "," + -8 * (heater.Deep - 1) };       // its front left tile, as the Kang's
                if (co.jsonPI != null) co.jsonPI = fam.Ours;
                if (heater != null && !loose) Heaters[co.strName] = heater;
                if (head != null && !loose && !damaged) Heads[co.strName] = head;
                Made++;
            }
            return CoolantParts.Finish(b, fam, stockPower, stockPower.fAmount * 3.6e6 * bigger);
        }

        /// <summary>This under each of its tiles, nothing round them.</summary>
        private static string[] Floor(ElectrojetModel.Heater h, string tile) { return CoolantParts.Bordered(h.Wide, CoolantParts.Rows(1, h.Deep == 1 ? new[] { tile } : new[] { tile, tile })); }

        private static double Stock(Family fam, string form, string cond)
        {
            foreach (string line in fam.Like[form].aStartingConds) if (TankModel.Head(line) == cond) return TankModel.Amount(line);
            return 0.0;
        }

        /// <summary>A tile list with its first column (after the border) given again this many times.</summary>
        private static string[] Wider(string[] tiles, int w, int border, int more)
        {
            List<string> all = new List<string>();
            for (int i = 0; i < tiles.Length; i++) { all.Add(tiles[i]); if (i % w == border) for (int n = 0; n < more; n++) all.Add(tiles[i]); }
            return all.ToArray();
        }

        /// <summary>The stock part's points: for each column added the ends move out half a tile and the place it is worked from half a tile in; and the power at the socket, if it has a place of its own.</summary>
        private static string[] Points(string[] points, int more, string socket)
        {
            if (points == null || more == 0 && socket == null) return points;
            return Array.ConvertAll(points, p =>
            {
                string[] s = p.Split(',');
                bool power = s[0].StartsWith("Power", StringComparison.Ordinal);
                if (power && socket != null) return s[0] + "," + socket;
                double x = double.Parse(s[1], System.Globalization.CultureInfo.InvariantCulture) + (s[0] == "PowerA" ? -8 : s[0] == "PowerB" ? 8 : -8) * more;
                return s[0] + "," + PartFigures.Text(x) + "," + s[2];
            });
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
                    string head = TankModel.Head(lines[i]), now = head == Exhaust ? TankModel.Line(Exhaust, h.Hottest)
                        : head == Price ? TankModel.Line(Price, was > 0.0 ? Math.Round(TankModel.Amount(lines[i]) * h.Price / was) : h.Price) : null;       // a damaged one keeps its share
                    if (now == null) continue;
                    changed.Add(new KeyValuePair<string, string>(lines[i], now));
                    lines[i] = now;
                }
                co.aStartingConds = lines;
                co.strDesc = h.Says + " " + Heater(h);
                Changed[co.strName] = changed.ToArray();
                if (f == "" || f == "Off") Heads[co.strName] = h;
            }
            Rename();
        }

        // ---------------------------------------------------------------- the peroxide jet of 0.13.0

        /// <summary>
        /// The peroxide jet that 0.13.0 had, by its name in a save, is read as this part, which goes on the same tiles and
        /// stands its gas. Each old name leads to that part's definition; what the save has on the old jet is Electrojets' to change.
        /// </summary>
        private const string Old = "ItmTsPeroxideJet", Instead = "ItmTsElectrojetStd";
        /// <summary>The name an old jet has now, or null for anything else.</summary>
        internal static string Renamed(string name) { return name != null && name.StartsWith(Old, StringComparison.Ordinal) && DataHandler.dictCOs.ContainsKey(Instead + name.Substring(Old.Length)) ? Instead + name.Substring(Old.Length) : null; }
        private static void Rename() { foreach (string f in new[] { "", "Loose", "Dmg", "DmgLoose" }) DataHandler.dictCOs[Old + f] = DataHandler.dictCOs[Instead + f]; }

        // ---------------------------------------------------------------- shops

        /// <summary>A head is sold where the stock jet whose tiles it takes is, and the heaters wherever a head with none of its own is. Returns how many lists.</summary>
        internal static int Sell()
        {
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            int sold = 0;
            foreach (KeyValuePair<string, Loot> l in loot)
            {
                if (l.Value == null || l.Key == null || !l.Key.EndsWith("Inv", StringComparison.Ordinal)) continue;
                List<ElectrojetModel.Part> here = new List<ElectrojetModel.Part>(Array.FindAll(ElectrojetModel.Ours, h => Equipment.Gives(loot, l.Value, "Itm" + h.Stock + "Loose", 0)));
                if (here.Exists(p => ((ElectrojetModel.Head)p).Own <= 0.0)) here.AddRange(ElectrojetModel.Heaters);
                if (here.Count == 0 || here.Exists(p => Equipment.Gives(loot, l.Value, Name(p, "Loose"), 3))) continue;
                l.Value.aLoots = PeroxideParts.Plus(l.Value.aLoots ?? new string[0], here.ConvertAll(p => Name(p, "Loose") + "=" + PartFigures.Text(p.Odds) + "x" + p.Most).ToArray());
                sold++;
            }
            return sold;
        }

        /// <summary>Damaged ones, for K-Leg's Scrap Kiosk, each at a fifth of its chance in the shops.</summary>
        internal static string[] ScrapLines()
        {
            List<string> all = new List<string>();
            foreach (ElectrojetModel.Part[] some in new ElectrojetModel.Part[][] { ElectrojetModel.Ours, ElectrojetModel.Heaters })
                foreach (ElectrojetModel.Part p in some) all.Add(Name(p, "DmgLoose") + "=" + PartFigures.Text(p.Odds / 5.0) + "x1");
            return new[] { string.Join("|", all.ToArray()) };
        }
    }
}
