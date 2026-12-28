using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The rail reactor's four parts, made at load with the tanks and fittings and added with them, all or nothing. The
    /// chamber is the stock fusion core's family with our picture, footprint and sockets: the game gives a core its reactor
    /// routine (FusionIC), its panel and its damage by the marks it carries, so it is a core to all of them. The breech, the
    /// rail section and the crossing are the stock laser array's, without its power, wiring and switches: each is one thing
    /// that stands on the deck. How they work together is in Rail.cs, the sums in RailModel.cs, the names in RailName.cs.
    /// </summary>
    internal static class RailParts
    {
        internal const string AnyPart = "IsTsRailPart";                 // every form of the breech, the section and the crossing
        internal const string BreechMark = "IsTsRailBreech", SectionMark = "IsTsRailSection", CrossingMark = "IsTsRailCrossing";
        /// <summary>How far the pumps built into the chamber have got: 0 full of air, 1 nothing left. The chamber's own space, and the rail's bore.</summary>
        internal const string ChamberDrawn = "StatTsRailChamberDrawn", BoreDrawn = "StatTsRailBoreDrawn";
        internal const string Standing = "TIsTsRailStanding";           // a fitted breech, section or crossing, working or not
        internal const string Plant = "ItmTsRailPlant";                 // a whole one, as its maker sells it: a list
        private const string WellAdds = "TILTsRailWellAdds", CrossAdds = "TILTsRailCrossAdds", Socket = "TILFusionReactorCoreFixtureAdds";
        private const string Core = "IsFusionReactorCore", CoreModule = "IsFusionCoreModule";

        internal static int Made;

        private static readonly string[] CoreForms = { "Off", "Batt", "Ignition", "Loose", "Dmg", "DmgLoose" };

        /// <summary>The seven sockets of the chamber and the two of the breech, by column and row from the top left as first placed (rail to the left).</summary>
        internal static readonly int[][] ChamberSockets = { new[] { 1, 0 }, new[] { 3, 0 }, new[] { 1, 2 }, new[] { 3, 2 }, new[] { 4, 0 }, new[] { 4, 1 }, new[] { 4, 2 } };
        internal static readonly int[][] BreechSockets = { new[] { 1, 0 }, new[] { 1, 2 } };

        internal static string Def(PartFigures part, string form) { return Equipment.Prefix + part.Key + form; }

        /// <summary>A point in the middle of a tile, 16 to a tile from the middle of the part, +y up, as the game's mapPoints are.</summary>
        internal static string Point(string name, int w, int h, int col, int row)
        {
            return name + "," + (16 * col - 8 * (w - 1)) + "," + (8 * (h - 1) - 16 * row);
        }
        internal static string Module(int i) { return "Module" + i.ToString("00"); }

        internal static string Prepare(FittingParts.Batch b)
        {
            Made = 0;
            Dictionary<string, JsonCond> conds = DataHandler.dictConds;
            JsonCond simple, stat;
            if (!conds.TryGetValue("IsRTA", out simple) || simple == null) return "the condition IsRTA is not in the game's data";
            if (!conds.TryGetValue("StatICCapA", out stat) || stat == null) return "the condition StatICCapA is not in the game's data";
            foreach (string c in new[] { "IsBNW", Core, CoreModule, "IsReactorIC", "IsCheckRoom" }) if (!conds.ContainsKey(c)) return "the condition " + c + " is not in the game's data";
            foreach (string t in new[] { "TILFloor", "TILObstruction", "TILFixtureAdds", "TILFloorFixtureForbids", Socket, "TILFusionReactorPartsFixtureAdds" }) if (!DataHandler.dictLoot.ContainsKey(t)) return "the tile list " + t + " is not in the game's data";
            if (DataHandler.dictCTs.ContainsKey(Standing)) return "the test " + Standing + " is already in the game's data";

            FittingParts.Hidden(b, simple, TorchFit.RailCore, RailName.Chamber, "[us] [is] a rail reactor's chamber.");
            FittingParts.Hidden(b, simple, AnyPart, RailName.Part + " Part", "[us] [is] part of a rail reactor.");
            FittingParts.Hidden(b, simple, BreechMark, RailName.Breech, "[us] [is] a rail reactor's breech.");
            FittingParts.Hidden(b, simple, SectionMark, RailName.Section, "[us] [is] a section of a rail reactor's rail.");
            FittingParts.Hidden(b, simple, CrossingMark, RailName.Crossing, "[us] [is] a section of a rail reactor's rail that can be walked over.");
            FittingParts.Shown(b, stat, ChamberDrawn, "Chamber Vacuum", "How far the reactor's chamber is pumped out (0-1).", true);
            FittingParts.Shown(b, stat, BoreDrawn, "Bore Vacuum", "How far the reactor's rail is pumped out (0-1).", true);
            foreach (string c in new[] { TorchFit.RailCore, AnyPart, BreechMark, SectionMark, CrossingMark, ChamberDrawn, BoreDrawn }) if (conds.ContainsKey(c)) return "the condition " + c + " is already in the game's data";
            FittingParts.Ct(b, Standing, new[] { AnyPart, "IsInstalled" }, new string[0]);
            // The chamber's middle tile stands over a hole in the hull, as the stock field coils' does, and is the hull there.
            // A crossing fills its tiles and obstructs none, so crew walk over it and nothing is put down on it.
            b.Loot[WellAdds] = FittingParts.Tiles(WellAdds, "IsFixture", "IsObstruction", "IsSubTile", "IsFloor", "IsFloorSealed");
            b.Loot[CrossAdds] = FittingParts.Tiles(CrossAdds, "IsFixture");

            string why = Chamber(b);
            if (why == null) why = Piece(b, RailFigures.Breech, BreechMark, 3, 3, 2, 2, RailFigures.BreechBill,
                "The breech of the " + RailName.Full + ": it loads each slug and gives it its first push. It goes at the far end of the rail from the chamber, in line with it and touching the first section, its open side towards the chamber. "
                + "The fuel regulator plugs into either side of it. It stands on the deck and blocks the way.");
            if (why == null) why = Piece(b, RailFigures.Section, SectionMark, 3, 1, 3, 1, RailFigures.SectionBill,
                "One length of the rail of the " + RailName.Full + ", with its own capacitors. The rail runs in one straight line from the breech to the chamber, every section touching the next: five to ten of them, seven as standard, with one " + RailName.Crossing
                + " in the middle. A longer rail gives a little more thrust from the same fuel. The worst section holds back the rest. It stands on the deck and blocks the way.");
            if (why == null) why = Piece(b, RailFigures.Crossing, CrossingMark, 3, 1, 3, 1, RailFigures.SectionBill,
                "A length of the rail of the " + RailName.Full + " under a grating that crew can walk over. The rail needs one and only one, and it goes in the middle; a rail with an even number of sections takes it in either of the two middle places. In all else it is a " + RailName.Section + ".");
            // A whole one of the standard length, as the maker's kiosk sells it.
            b.Loot[Plant] = new Loot { strName = Plant, strType = "item", aCOs = new string[0], aLoots = new[] { "ItmTsRailBreechLoose=1.0x1", "ItmTsRailSectionLoose=1.0x" + (RailModel.Standard - 1), "ItmTsRailCrossingLoose=1.0x1", "ItmTsRailChamberLoose=1.0x1" } };
            return why;
        }

        // ---------------------------------------------------------------- the chamber

        private static string Chamber(FittingParts.Batch b)
        {
            PartFigures fig = RailFigures.Chamber;
            const int w = 5, h = 3;
            Family fam = new Family("FusionReactorCore01", "Ts" + fig.Key, CoreForms);
            string why = fam.Read();
            if (why != null) return why;
            JsonPowerInfo[] power = new JsonPowerInfo[3];
            for (int i = 0; i < 3; i++) if (!DataHandler.dictPowerInfo.TryGetValue(fam.Theirs + CoreForms[i], out power[i]) || power[i] == null) return "the stock core's power entry " + fam.Theirs + CoreForms[i] + " is not in the game's data";
            fam.Marks[Core] = TorchFit.RailCore;
            fam.Marks["IsSulaiman"] = "IsBNW";

            string pic = Equipment.Prefix + fig.Key, glow = Glow(b, fig);
            string[] adds = TankModel.Footprint(w, h, "TILFixtureAdds"), reqs = TankModel.Bordered(w, h, "TILFloor"), forbids = TankModel.Bordered(w, h, "TILObstruction");
            adds[w + 2] = WellAdds;
            reqs[2 * (w + 2) + 3] = "Blank";
            forbids[2 * (w + 2) + 3] = "TILFloorFixtureForbids";
            foreach (int[] s in ChamberSockets) adds[s[1] * w + s[0]] = Socket;
            // Worked from the tile below its corner by the rail, which the approved layout leaves clear. Power comes in and goes out
            // by its two corners at that end, clear of the sockets.
            List<string> points = new List<string> { Point("use", w, h, 0, 3), Point("PowerOutput", w, h, 0, 0), Point("PowerSource", w, h, 0, 2) };
            for (int i = 0; i < ChamberSockets.Length; i++) points.Add(Point(Module(i + 1), w, h, ChamberSockets[i][0], ChamberSockets[i][1]));

            string desc = "The target chamber of the " + RailName.Full + ", a fusion torch that lights each target with a slug thrown down a rail in place of lasers. It has a common heritage, shared engineering and a fair amount of part compatibility with " + RailName.MakerShort + "'s railgun. "
                + "The chamber stands over a one-tile opening in the hull, with its field coils and vacuum pumps built in, and its seven sockets take stock parts: up to five cryo pumps, a pellet feeder and an MHD generator. The rail comes in at its flat end. "
                + "With seven rail sections it gives 3.15 MN at 17,000 km/s on 400 kg of helium-3 an hour. It is on or on standby, with nothing between, and its torch safety holds 3 g, so it is no engine for a light ship.\n\nWARNING: The chamber acts as sealed flooring, so uninstalling exposes ship interior to vacuum.";
            foreach (string f in CoreForms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                JsonCondOwner co = CoolantParts.Form(b, fam, f, loose ? 3 : w, h, pic + (loose || damaged ? f : ""), pic, loose ? null : (string[])adds.Clone(), loose ? null : (string[])reqs.Clone(), loose ? null : (string[])forbids.Clone(), true);
                JsonItemDef item = fam.Items[fam.Items.Count - 1];
                if (f == "Dmg") Cracked(b, item, pic);
                if (glow != null && (f == "Batt" || f == "Ignition")) item.aLights = new[] { glow };
                Made++;
                CoolantParts.Describe(co, fig, loose, damaged, desc);
                if (!loose && !damaged) co.strNameFriendly = fig.Called + (f == "Off" ? " (Off)" : f == "Batt" ? " (Battery Mode)" : " (Running)");
                // A fitted chamber is a core to the game; a packed one is not, or the stock core's install job, which takes any
                // four loose things with that mark, would build a Sulaiman out of four of these.
                co.aStartingConds = Without(CoolantParts.Starting(co.aStartingConds, fig, 2000.0, damaged, loose ? new string[0] : new[] { Core, "IsCheckRoom" }), "IsSmall");
                co.mapPoints = loose ? new[] { "use,0,0" } : damaged ? new[] { points[0] } : points.ToArray();
                if (co.jsonPI != null) co.jsonPI = fam.Mine(co.jsonPI);
            }
            why = fam.CopyJobs();
            if (why == null) why = fam.CopyDamage();
            // A lit core that breaks may explode, by a switch that names its two outcomes itself.
            if (why == null) why = fam.CopyAction("MS" + fam.Theirs + "DamageExplode");
            if (why == null) why = fam.CopyLoot(fam.Mine("Itm" + fam.Theirs + "DamageExplode"));
            if (why == null) why = Bill(fam, RailFigures.ChamberBill, 5);
            if (why != null) return why;
            JsonInteraction either;
            if (!fam.Ias.TryGetValue("MS" + fam.Ours + "DamageSwitch", out either) || either.aInverse == null) return "the stock core's damage switch is not as it was";
            either.aInverse = fam.Mine(either.aInverse);
            foreach (string i in either.aInverse) if (!fam.Ias.ContainsKey(i)) return "the chamber's damage would run " + i + ", which was not made";
            // The stock core is packed in four pieces, this in one.
            foreach (JsonInstallable job in fam.Jobs)
            {
                if (job.strJobType == "install") job.aInputs = Array.ConvertAll(job.aInputs, i => TankModel.Head(i) + "=1.0x1");
                else if (job.strJobType == "uninstall") job.aLootCOs = new[] { job.aLootCOs[0] };
            }
            for (int i = 0; i < 3; i++)
            {
                JsonPowerInfo mine = Family.Copy(power[i]);
                mine.strName = fam.Mine(power[i].strName);
                foreach (string act in new[] { power[i].strIntPowerOn, power[i].strIntPowerOff })
                    if (!string.IsNullOrEmpty(act)) { why = fam.CopyAction(act); if (why != null) return why; }
                mine.strIntPowerOn = fam.Mine(power[i].strIntPowerOn);
                mine.strIntPowerOff = fam.Mine(power[i].strIntPowerOff);
                b.Power[mine.strName] = mine;
            }
            b.Families.Add(fam);
            return null;
        }

        // ---------------------------------------------------------------- the breech, the section and the crossing

        private static string Piece(FittingParts.Batch b, PartFigures fig, string mark, int w, int h, int packedW, int packedH, RailFigures.Bill bill, string desc)
        {
            Family fam = new Family("FusionLaserArray01", "Ts" + fig.Key) { Never = "Off" };
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsFusionLaserArray"] = mark;
            fam.Marks["IsSulaiman"] = "IsBNW";
            string pic = Equipment.Prefix + fig.Key;
            bool crossing = mark == CrossingMark, breech = mark == BreechMark;
            string[] adds = TankModel.Footprint(w, h, crossing ? CrossAdds : "TILFixtureAdds");
            if (breech) foreach (int[] s in BreechSockets) adds[s[1] * w + s[0]] = Socket;
            Glow(b, fig);
            foreach (string f in Family.Forms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                JsonCondOwner co = CoolantParts.Form(b, fam, f, loose ? packedW : w, loose ? packedH : h, pic + f, pic, loose ? null : (string[])adds.Clone(), loose ? null : TankModel.Bordered(w, h, "TILFloor"), loose ? null : TankModel.Bordered(w, h, "TILObstruction"), true);
                if (f == "Dmg") Cracked(b, fam.Items[fam.Items.Count - 1], pic);
                Made++;
                CoolantParts.Describe(co, fig, loose, damaged, desc);
                // None of the array's own power, wiring, signals or warmth: a section's capacitors are the reactor's, and it is
                // the reactor that draws what fills them. It is told of a part put in or taken out by the core-module mark.
                co.aStartingConds = Without(CoolantParts.Starting(co.aStartingConds, fig, 1000.0, damaged, new[] { AnyPart }), "IsPowered", "IsOff", "IsPowerInputIgnore", "IsSignalable", "IsNonHighlightable", "IsReadyHeat",
                    "StatHeatArea", "StatHeatVol", "StatSolidTemp", "StatFusionLaserArrayRate", crossing && !loose ? "IsSolid" : null);
                co.mapPoints = null;
                if (breech && !loose && !damaged)
                {
                    co.mapPoints = new string[BreechSockets.Length];
                    for (int i = 0; i < BreechSockets.Length; i++) co.mapPoints[i] = Point(Module(i + 1), w, h, BreechSockets[i][0], BreechSockets[i][1]);
                }
                co.mapGUIPropMaps = null;
                co.jsonPI = null;
                co.aTickers = new string[0];
                co.aUpdateCommands = Array.FindAll(co.aUpdateCommands ?? new string[0], c => c.StartsWith("Destructable,", StringComparison.Ordinal));
            }
            why = fam.CopyJobs();
            if (why == null) why = Dismantle(fam);
            if (why == null) why = fam.CopyDamage();
            if (why == null) why = Bill(fam, bill, 2);
            if (why != null) return why;
            b.Families.Add(fam);
            return null;
        }

        /// <summary>The stock array is taken apart in place only when it is switched off, a form ours has no need of: that job, for the fitted form.</summary>
        internal static string Dismantle(Family fam)
        {
            string from = "Itm" + fam.Theirs + "Off";
            foreach (JsonInstallable ji in DataHandler.dictInstallables.Values)
            {
                if (ji == null || ji.strActionCO != from || ji.strJobType != "dismantle") continue;
                JsonInstallable job = ji.Clone();
                job.strName = fam.Mine(ji.strName);
                job.strActionCO = "Itm" + fam.Ours;
                job.strLootOut = fam.Mine(ji.strLootOut);
                job.strInteractionName = null;
                if (DataHandler.dictInstallables.ContainsKey(job.strName)) return "the job " + job.strName + " is already in the game's data";
                fam.Jobs.Add(job);
                return fam.CopyLoot(job.strLootOut);
            }
            return "the stock laser array has no job that takes it apart";
        }

        // ---------------------------------------------------------------- shared

        /// <summary>The broken picture has a normal map of its own.</summary>
        internal static void Cracked(FittingParts.Batch b, JsonItemDef item, string pic)
        {
            item.strImgNorm = pic + "Dmgn";
            b.Pictures.Add(item.strImgNorm + ".png");
        }

        /// <summary>
        /// The lights laid over a part's picture, each only a picture: "On", and for the sections "Fault". The chamber wears its
        /// own while it has power; the rest are put on by Rail.cs. Gives the name of the first, or null where the picture is missing.
        /// </summary>
        private static string Glow(FittingParts.Batch b, PartFigures fig)
        {
            string first = null;
            foreach (string which in new[] { "On", "Fault" })
            {
                string picture = Lamp(fig, which == "Fault");
                if (Equipment.Art(picture + ".png") == null) continue;
                b.Pictures.Add(picture + ".png");
                if (fig != RailFigures.Chamber) continue;
                JsonLight light = new JsonLight { strName = "Ts" + fig.Key + which, strColor = "Blank", strImg = picture };
                b.Lights[light.strName] = light;
                if (first == null) first = light.strName;
            }
            return first;
        }
        internal static string Lamp(PartFigures fig, bool fault) { return Equipment.Glow + fig.Key + (fault ? "Fault" : "On"); }

        internal static string[] Without(string[] lines, params string[] conds) { return Array.FindAll(lines, l => Array.IndexOf(conds, TankModel.Head(l)) < 0); }

        /// <summary>
        /// What repairs take, what damage knocks out of it and what taking it apart gives. As the stock parts have it: a repair
        /// takes the lot, dismantling gives the lot back with scrap, and damage drops some of it.
        /// </summary>
        internal static string Bill(Family fam, RailFigures.Bill bill, int trash)
        {
            KeyValuePair<string, string>[] names =
            {
                new KeyValuePair<string, string>("TIsMotor", "ItmComponentMotor01"), new KeyValuePair<string, string>("TIsHeatSink", "ItmHeatSink01"), new KeyValuePair<string, string>("TIsMobo", "ItmComponentMobo01"),
                new KeyValuePair<string, string>("TIsPartsElecSmall", "ItmPartsElecSmall01"), new KeyValuePair<string, string>("TIsPartsMechSmall", "ItmPartsMechSmall01"),
                new KeyValuePair<string, string>("TIsScrapSteel", "ItmScrapSteel"), new KeyValuePair<string, string>("TIsScrapAluminum", "ItmScrapAluminum"),
            };
            int[] n = { bill.Motor, bill.HeatSink, bill.Mobo, bill.Elec, bill.Mech, bill.Steel, bill.Aluminium };
            List<string> takes = new List<string>(), drops = new List<string>(), gives = new List<string>();
            for (int i = 0; i < n.Length; i++)
            {
                if (n[i] == 0) continue;
                if (!DataHandler.dictCTs.ContainsKey(names[i].Key)) return "the test " + names[i].Key + " is not in the game's data";
                if (!DataHandler.dictCOs.ContainsKey(names[i].Value)) return names[i].Value + " is not in the game's data";
                takes.Add(names[i].Key + "=1.0x" + n[i]);
                gives.Add(names[i].Value + "=1.0x" + n[i]);
                if (i < 5) drops.Add(names[i].Value + "=0.5x1" + (n[i] > 1 ? "-" + n[i] : ""));
            }
            gives.Add("ItmScrapTrash=1.0x" + trash);
            foreach (JsonInstallable job in fam.Jobs) if (job.strName.EndsWith("Repair", StringComparison.Ordinal)) job.aInputs = takes.ToArray();
            foreach (KeyValuePair<string, string[]> list in new[] { new KeyValuePair<string, string[]>("Components", drops.ToArray()), new KeyValuePair<string, string[]>("Dismantle", gives.ToArray()) })
            {
                string name = "Itm" + fam.Ours + list.Key, why = fam.CopyLoot(name);
                if (why != null) return why;
                fam.Loot[name].aCOs = list.Value;
            }
            return null;
        }
    }
}
