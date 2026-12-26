using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The definitions of the electrojets, the peroxide jet and the gas heaters, made at load with the other parts from the lines of
    /// ElectrojetModel's table, each with the jobs and damage of a stock part; and the change to the stock Chimera, the
    /// family's bottom tier. What they do is in Electrojets.cs, the notes in docs/ELECTROJET.md.
    /// </summary>
    internal static class ElectrojetParts
    {
        internal const string AnyPart = "IsTsElectrojet";               // every fitted form of ours
        internal const string Miura = "ItmRCSCluster04";                // the stock Chimera
        private const string HeaterMark = "IsTsJetHeater";              // every form of a heater that is no intake, where the Kang it is made from says it is one
        internal const string HardMark = "IsTsJetPerformance";          // a jet with two modes, set to performance. It persists: the game takes it over from form to form
        internal const string Mode = "ACTTsJetMode";                    // + Stock, Performance: the jet's menu
        internal const string Push = "StatThrustStrength", Price = "StatBasePrice";
        private const string Exhaust = "StatThrustExhaustV";
        private static readonly string[] Forms = { "", "Off", "Loose", "Dmg", "DmgLoose" };
        internal const string Peroxide = "ItmTsPeroxideJet";
        /// <summary>The stock parts a line can be made from, with the mark each one's jobs know it by.</summary>
        private static readonly Dictionary<string, string> Marks = new Dictionary<string, string> { { "RCSCluster01", "IsTSDO" }, { "RCSCluster03", "IsRYO" }, { "RCSDistro01", "IsMiura" }, { "RCSDistro02", "IsKang" } };

        /// <summary>The fitted working heads, on and off, by definition, the Chimera's too.</summary>
        internal static readonly Dictionary<string, ElectrojetModel.Head> Heads = new Dictionary<string, ElectrojetModel.Head>(StringComparer.Ordinal);
        /// <summary>The fitted heaters, on, off and broken, the intakes with one too.</summary>
        internal static readonly Dictionary<string, ElectrojetModel.Heater> Heaters = new Dictionary<string, ElectrojetModel.Heater>(StringComparer.Ordinal);
        /// <summary>The Chimera's lines that are changed: for each of its forms, as the game has them and as they are now.</summary>
        internal static readonly Dictionary<string, KeyValuePair<string, string>[]> Changed = new Dictionary<string, KeyValuePair<string, string>[]>(StringComparer.Ordinal);
        /// <summary>Our heads' lines for thrust and price, for every form.</summary>
        internal static readonly Dictionary<string, string[]> Figures = new Dictionary<string, string[]>(StringComparer.Ordinal);
        internal static int Made, Sold;

        internal static string Name(ElectrojetModel.Part p, string form) { return Equipment.Prefix + p.Key + form; }

        internal static void Clear() { Made = Sold = 0; Heads.Clear(); Heaters.Clear(); Changed.Clear(); Figures.Clear(); }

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
            string modes = Modes(b);
            if (modes != null) return modes;
            foreach (string f in Forms)
            {
                JsonCondOwner co;
                if (!DataHandler.dictCOs.TryGetValue(Miura + f, out co) || co == null || co.aStartingConds == null) return Miura + f + " is not in the game's data";
            }
            foreach (ElectrojetModel.Head h in ElectrojetModel.Ours)
            {
                string why = Make(b, simple, h, Heater(h));
                if (why != null) return why;
            }
            foreach (ElectrojetModel.Heater i in ElectrojetModel.Heaters)
            {
                string why = Make(b, simple, i, i.Says + " " + Heats(i));
                if (why != null) return why;
            }
            return null;
        }

        /// <summary>A head's description, with its figures in it.</summary>
        internal static string Heater(ElectrojetModel.Head h) { return string.Format(h.Says, PartFigures.Text(h.Alone), h.Power.ToString("0"), h.Need.ToString("0"), PartFigures.Text(h.Hard), h.Hard > 0.0 ? h.Kw(h.Hard).ToString("0") : ""); }

        /// <summary>The two settings of a jet with modes: its menu, and the mark that keeps the choice.</summary>
        private static string Modes(FittingParts.Batch b)
        {
            JsonCond shown;
            JsonInteraction panel;
            if (!DataHandler.dictConds.TryGetValue("IsVesselN2", out shown) || shown == null) return "the condition IsVesselN2 is not in the game's data";
            if (!DataHandler.dictInteractions.TryGetValue("GUISensor", out panel) || panel == null) return "the action GUISensor is not in the game's data";
            if (DataHandler.dictConds.ContainsKey(HardMark)) return "the condition " + HardMark + " is already in the game's data";
            FittingParts.Shown(b, shown, HardMark, "Set to performance", "Its heater runs as hot as the gas allows, and warms the room more.", true);
            foreach (string s in new[] { "Stock", "Performance" })
            {
                if (DataHandler.dictInteractions.ContainsKey(Mode + s)) return "the action " + Mode + s + " is already in the game's data";
                if (DataHandler.dictCTs.ContainsKey("TIsTsJetNot" + s)) return "the test TIsTsJetNot" + s + " is already in the game's data";
            }
            FittingParts.Ct(b, "TIsTsJetNotStock", new[] { AnyPart, "IsInstalled", HardMark }, new[] { "IsDamaged" });
            FittingParts.Ct(b, "TIsTsJetNotPerformance", new[] { AnyPart, "IsInstalled" }, new[] { "IsDamaged", HardMark });
            FittingParts.Act(b, panel, Mode + "Stock", "Set to Stock", "[us] [is] turning the selector on [them].", "The heater as it left the works: less push from each kilogram, and less heat into the room.", "TIsTsJetNotStock");
            FittingParts.Act(b, panel, Mode + "Performance", "Set to Performance", "[us] [is] turning the selector on [them].", "The heater as hot as the gas allows: more push from each kilogram, more power, and more heat into the room.", "TIsTsJetNotPerformance");
            return null;
        }

        private static string Heats(ElectrojetModel.Heater i)
        {
            return "It has " + i.Kw.ToString("#,0") + " kW of heat for the gas of the jets that take hot gas; stock jets do not. That is rated for full thrust in one direction: in several at once it keeps the gas as hot and draws more. All the heaters aboard work together, wherever they stand, and add to the jets' own, up to "
                + PartFigures.Text(JetStream.Limit) + " times the push of plain gas. It draws that while those jets fire and nothing between burns, and warms the room it stands in.";
        }

        private static string Make(FittingParts.Batch b, JsonCond simple, ElectrojetModel.Part part, string says)
        {
            string pic = Name(part, ""), mark = "IsTs" + part.Key, theirMark;
            ElectrojetModel.Head head = part as ElectrojetModel.Head;
            JsonPowerInfo stockPower;
            if (!Marks.TryGetValue(part.Stock, out theirMark)) return part.Key + " is made from " + part.Stock + ", which is not a jet or an intake we know";
            if (!DataHandler.dictPowerInfo.TryGetValue(part.Stock, out stockPower) || stockPower == null) return "the stock power entry " + part.Stock + " is not in the game's data";
            if (DataHandler.dictConds.ContainsKey(mark)) return "the condition " + mark + " is already in the game's data";
            FittingParts.Hidden(b, simple, mark, part.Called, head != null ? "[us] [is] an electrojet." : "[us] [is] a gas heater.");
            bool wired = head == null || head.Wired;
            string[] forms = wired ? Forms : Family.Forms;
            Family fam = new Family(part.Stock, "Ts" + part.Key, forms) { Never = wired ? null : "Off" };
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks[theirMark] = mark;
            ElectrojetModel.Heater heater = part as ElectrojetModel.Heater;
            if (heater != null && !heater.Intake) fam.Marks["IsRCSReg"] = HeaterMark;
            // The stock part's own work, toughness and valve power, with more work and power for each tile it fills beyond the stock part's.
            double bigger = head == null ? 1.0 : (double)Array.FindAll(head.Shape.ToCharArray(), c => c != '.' && c != '/').Length / Array.FindAll(fam.LikeItem[""].aSocketAdds, t => t != "Blank").Length, install = Stock(fam, "", "StatInstallProgressMax");
            PartFigures fig = new PartFigures(part.Key, part.Called, part.Mass, part.Price, Math.Round(install * bigger), Math.Round(Stock(fam, "Dmg", "StatRepairProgressMax") * bigger), Stock(fam, "", "StatDamageMax"), "the " + part.Stock + "'s work and toughness");
            foreach (string f in forms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                string picture = pic + (f == "Off" && head != null && head.Own <= 1.0 ? "" : f);       // one with no heater of its own has nothing that goes dark
                JsonCondOwner co = head != null && loose ? CoolantParts.Form(b, fam, f, head.Packed, 2, picture, pic, null, null, null)
                    : head != null ? CoolantParts.Form(b, fam, f, head.Rows[0].Length, head.Rows.Length, picture, pic, Tiles(head, 'a'), Tiles(head, 'q'), Tiles(head, 'f'))
                    : loose ? CoolantParts.Form(b, fam, f, heater.Packed[0], heater.Packed[1], picture, pic, null, null, null)
                    : CoolantParts.Form(b, fam, f, heater.Rows[0].Length, heater.Rows.Length, picture, pic, Under(heater, "TILFixtureAdds", 0), Under(heater, "TILFloor", 1), Under(heater, "TILObstruction", 1));
                CoolantParts.Describe(co, fig, loose, damaged, says);
                if (f == "Off") co.strNameFriendly = fig.Called + " (Off)";
                co.aStartingConds = CoolantParts.Starting(PeroxideParts.Without(co.aStartingConds, Push, Exhaust), fig, install, damaged, loose ? new string[0] : new[] { AnyPart });
                // To the game a head is a cold jet, which is what it is with nobody to work out its power: only its nozzle's gain is left.
                if (head != null && !damaged) co.aStartingConds = PeroxideParts.Plus(co.aStartingConds, TankModel.Line(Push, head.Strength), TankModel.Line(Exhaust, head.Gain));
                if (head != null) co.mapPoints = Points(head, co.mapPoints, loose);
                else co.mapPoints = loose || damaged ? null : Points(heater);
                if (head != null && head.Hard > 0.0 && !loose && !damaged) co.aInteractions = PeroxideParts.Plus(co.aInteractions ?? new string[0], Mode + "Stock", Mode + "Performance");
                if (co.jsonPI != null) co.jsonPI = fam.Ours;
                if (!wired)
                {
                    PeroxideParts.Plain(co, null);
                    co.aStartingConds = PeroxideParts.Without(co.aStartingConds, "IsPowered", "IsSignalable");
                    co.jsonPI = null;
                }
                if (head != null) Figures[co.strName] = Array.FindAll(co.aStartingConds, l => TankModel.Head(l) == Push || TankModel.Head(l) == Price);
                if (heater != null && !loose) Heaters[co.strName] = heater;
                if (head != null && !loose && !damaged) Heads[co.strName] = head;
                Made++;
            }
            return CoolantParts.Finish(b, fam, wired ? stockPower : null, stockPower.fAmount * 3.6e6 * bigger);
        }

        /// <summary>This under each of a heater's solid tiles, nothing under the others or in the border round them.</summary>
        private static string[] Under(ElectrojetModel.Heater h, string tile, int border)
        {
            string[] rows = h.Rows;
            List<string> all = new List<string>();
            for (int r = -border; r < rows.Length + border; r++)
                for (int c = -border; c < rows[0].Length + border; c++) all.Add(r >= 0 && r < rows.Length && c >= 0 && c < rows[0].Length && rows[r][c] == 'r' ? tile : "Blank");
            return all.ToArray();
        }

        /// <summary>Where its power comes in, and where an intake's bottles stand, under the stock intakes' own names, by which the game, the fittings, the hoses and the station's pump find them.</summary>
        private static string[] Points(ElectrojetModel.Heater h)
        {
            List<string> all = new List<string> { "Power," + Spot(h.Rows, h.Socket) };
            for (int i = 0; i < h.Bottles.Length; i++) all.Add("GasInput0" + (i + 1) + "," + Spot(h.Rows, h.Bottles[i]));
            return all.ToArray();
        }

        private static double Stock(Family fam, string form, string cond)
        {
            foreach (string line in fam.Like[form].aStartingConds) if (TankModel.Head(line) == cond) return TankModel.Amount(line);
            return 0.0;
        }

        /// <summary>
        /// The tile list the game wants for a head's shape, by the stock jets' own rules. a: what it lays; q: what it asks
        /// for; f: what may not be there. The last two have a border of one tile. A straight jet, like the stock ones, also
        /// wants the tiles beside and before its exhaust clear when it is put in; a corner jet, like the Chimera, does not.
        /// The tiles in its shape that are not its own are asked nothing and given nothing.
        /// </summary>
        internal static string[] Tiles(ElectrojetModel.Head h, char list)
        {
            string[] rows = h.Rows;
            int edge = list == 'a' ? 0 : 1;
            Func<int, int, char> at = (c, r) => r < 0 || r >= rows.Length || c < 0 || c >= rows[0].Length ? '.' : rows[r][c];
            bool corner = h.Shape.LastIndexOf('o') > rows[0].Length;
            List<string> all = new List<string>();
            for (int r = -edge; r < rows.Length + edge; r++)
                for (int c = -edge; c < rows[0].Length + edge; c++)
                {
                    char t = at(c, r);
                    bool before = !corner && (at(c - 1, r) == 'o' || at(c + 1, r) == 'o' || at(c, r + 1) == 'o');
                    all.Add(list == 'a' ? t == 'o' ? "TILWallDecoAdds" : t == '.' ? "Blank" : "TILFixtureAdds"
                        : list == 'q' ? t == 'w' ? "TILWall" : "Blank"
                        : t == 'w' ? "TILFixture" : t != '.' || before ? "TILObstruction" : "Blank");
                }
            return all.ToArray();
        }

        /// <summary>The middle of one of a part's tiles, in pixels from its own.</summary>
        internal static string Spot(string[] rows, int[] tile)
        {
            return PartFigures.Text(16 * tile[0] - 8 * (rows[0].Length - 1)) + "," + PartFigures.Text(8 * (rows.Length - 1) - 16 * tile[1]);
        }

        /// <summary>Where it is worked from, and where power comes in, under the stock part's own names. The game looks from a part's middle for whoever works on it, which would leave the wall in the way: here it looks from the working tile.</summary>
        private static string[] Points(ElectrojetModel.Head h, string[] stock, bool loose)
        {
            if (loose) return h.Packed == 1 ? null : new[] { "use," + (h.Packed == 2 ? 8 : 0) + ",8" };
            List<string> all = new List<string> { "use," + Spot(h.Rows, h.Work), "LOS," + Spot(h.Rows, h.Work) };
            if (h.Wired) foreach (string p in stock ?? new string[0]) if (p.StartsWith("Power", StringComparison.Ordinal)) all.Add(p.Split(',')[0] + "," + Spot(h.Rows, h.Socket));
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
                    string head = TankModel.Head(lines[i]), now = head == Exhaust ? TankModel.Line(Exhaust, h.Own)
                        : head == Price ? TankModel.Line(Price, was > 0.0 ? Math.Round(TankModel.Amount(lines[i]) * h.Price / was) : h.Price) : null;       // a damaged one keeps its share
                    if (now == null) continue;
                    changed.Add(new KeyValuePair<string, string>(lines[i], now));
                    lines[i] = now;
                }
                co.aStartingConds = lines;
                co.strDesc = Heater(h);
                Changed[co.strName] = changed.ToArray();
                if (f == "" || f == "Off") Heads[co.strName] = h;
            }
        }

        // ---------------------------------------------------------------- shops

        /// <summary>A head is sold where the stock jet it is made from is, and the heaters wherever a head with none of its own is; the Cob with the peroxide parts instead (AvailabilityModel). Returns how many lists.</summary>
        internal static int Sell()
        {
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            int sold = 0;
            foreach (KeyValuePair<string, Loot> l in loot)
            {
                if (l.Value == null || l.Key == null || !l.Key.EndsWith("Inv", StringComparison.Ordinal)) continue;
                List<ElectrojetModel.Part> here = new List<ElectrojetModel.Part>(Array.FindAll(ElectrojetModel.Ours, h => Name(h, "") != Peroxide && Equipment.Gives(loot, l.Value, "Itm" + h.Stock + "Loose", 0)));
                if (here.Exists(p => ((ElectrojetModel.Head)p).Own <= 1.0)) here.AddRange(ElectrojetModel.Heaters);
                if (here.Count == 0 || here.Exists(p => Equipment.Gives(loot, l.Value, Name(p, "Loose"), 3))) continue;
                l.Value.aLoots = PeroxideParts.Plus(l.Value.aLoots ?? new string[0], here.ConvertAll(p => Name(p, "Loose") + "=" + PartFigures.Text(p.Odds) + (p.Most > 1 ? "x0-" + p.Most : "x1")).ToArray());       // the game rounds up: x0-2 is one or two
                sold++;
            }
            return sold;
        }

        /// <summary>Damaged ones, for K-Leg's Scrap Kiosk: a line for the ordinary parts and one for the specialist.</summary>
        internal static string[] ScrapLines()
        {
            List<string> common = new List<string>(), rare = new List<string>();
            foreach (ElectrojetModel.Part[] some in new ElectrojetModel.Part[][] { ElectrojetModel.Ours, ElectrojetModel.Heaters })
                foreach (ElectrojetModel.Part p in some)
                    if (p.Odds > AvailabilityModel.Specialist) common.Add(Name(p, "DmgLoose") + "=" + PartFigures.Text(ScrapCommon) + "x1");
                    else rare.Add(Name(p, "DmgLoose") + "=" + PartFigures.Text(AvailabilityModel.DamagedRare) + "x1");
            return new[] { string.Join("|", common.ToArray()), string.Join("|", rare.ToArray()) };
        }
        /// <summary>The low end of the scale for common damaged parts: there are several of them.</summary>
        private const double ScrapCommon = 0.1;
    }
}
