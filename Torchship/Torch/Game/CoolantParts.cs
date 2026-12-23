using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The definitions of stage B's coolers and radiators (milestone 5), made at load with the tanks and fittings and added
    /// with them, all or nothing: three wall coolers from the stock cooler's family, six hull radiators from the stock N2
    /// canister's (which has no power and no moving parts) with the gas taken out, the radiator pump and the ammonia
    /// evaporator from the stock air pump's, and a loose canister of ammonia. What they do is in Coolant.cs; the rules and
    /// figures in CoolantModel.cs.
    /// </summary>
    internal static class CoolantParts
    {
        internal const string AnyPart = "IsTsCoolant";          // every fitted form, damaged or not, of every part here
        internal const string EvaporatorMark = "IsTsEvaporator";
        internal const string DumpMark = "IsTsEvapDump";        // the evaporator is set to DUMP
        internal const string OffMark = "IsOverrideOff";        // the game's own "switched off", which cuts a part's power
        internal const string EvapAction = "ACTTsEvap";         // + Off, Auto, Dump
        internal const string PickAction = "ACTTsRadiator";     // + 1 to Picks for the radiators in reach, nearest first, or Auto
        internal const int Picks = 12;
        internal const string Feed = "TsFeed";                  // the evaporator's canister
        internal const string Vent = "TsVent";                  // where its vapour goes
        internal const string AmmoniaCanister = "ItmTsCanisterNH3Loose";
        /// <summary>
        /// The drawing depth of the radiator pump, which is all in the wall: over the wall (1) and its conduit (1.02), as the
        /// stock wall switches are. A cooler and a radiator have the stock cooler's, under the wall, which hides the row of
        /// each that is in it.
        /// </summary>
        internal const float OverWall = 1.03f;
        /// <summary>
        /// A wall cooler and a radiator may stand back to back, the cooler's wall row and the radiator's root in the same
        /// wall tiles. Each marks its wall tiles as its own besides the fixture every other part keeps clear of, and
        /// BackToBack lets each onto a tile whose only fixture is one of the other. A cooler's floor row is shared with nothing.
        /// </summary>
        internal const string CoolerTile = "IsTsCoolerTile", RootTile = "IsTsRootTile";
        internal const string CoolerAdds = "TILTsCoolerAdds", CoolerForbids = "TILTsCoolerForbids", RootAdds = "TILTsRootAdds", RootForbids = "TILTsRootForbids";
        /// <summary>
        /// A radiator claims the middle of its wall row, as the stock cooler does, and its fins keep every other fitting off
        /// (the author, 23 December 2026: "Yes, middle tiles"). The fins mark their tiles as the stock ones do, and as ours,
        /// which nothing in the game reads. The game's own marks could not do it: the outer tile of an air pump is refused by none.
        /// </summary>
        internal const string FinTile = "IsTsFinTile", FinAdds = "TILTsFinAdds", FinForbids = "TILTsFinForbids";
        private const string StockCanister = "ItmCanister01Loose";

        internal enum Does { Cool, Radiate, Pump, Boil, Condense }        // Condense: the peroxide condenser (PeroxideParts)

        /// <summary>What a fitted form is, by its definition's name.</summary>
        internal sealed class Kind
        {
            internal Does Does;
            internal CoolerSize Cooler;
            internal RadiatorSize Radiator;
            internal int W, H, WallRow, WallW;      // its size, which row of it (from the top) is set in the wall, and how many tiles of that it claims, in the middle
            internal bool Damaged, On;      // On: the form it has while it is powered
        }
        internal static readonly Dictionary<string, Kind> Fitted = new Dictionary<string, Kind>(StringComparer.Ordinal);

        internal static int Made;

        private static readonly string[] CoolerForms = { "Off", "On", "OffLoose", "Dmg", "DmgLoose" };

        /// <summary>Makes them all into the batch, with their conditions, tests and actions. Null when all of it can be made; otherwise why not.</summary>
        internal static string Prepare(FittingParts.Batch b)
        {
            Made = 0;
            Fitted.Clear();
            Dictionary<string, JsonCond> conds = DataHandler.dictConds;
            JsonCond simple, shown;
            if (!conds.TryGetValue("IsRTA", out simple) || simple == null) return "the condition IsRTA is not in the game's data";
            if (!conds.TryGetValue("IsVesselN2", out shown) || shown == null) return "the condition IsVesselN2 is not in the game's data";
            List<string> mine = new List<string>();
            Action<string, string> hidden = (name, called) => { FittingParts.Hidden(b, simple, name, called, "[us] [is] a " + called.ToLowerInvariant() + "."); mine.Add(name); };
            hidden(AnyPart, "Coolant Link Part");
            foreach (CoolerSize c in CoolantModel.Coolers) hidden("IsTs" + c.Figures.Key, c.Figures.Called);
            foreach (RadiatorSize r in CoolantModel.Radiators) hidden("IsTs" + r.Figures.Key, r.Figures.Called);
            hidden("IsTs" + CoolantModel.Pump.Key, CoolantModel.Pump.Called);
            hidden(EvaporatorMark, CoolantModel.Evaporator.Called);
            hidden(CoolerTile, "Wall Cooler Tile");
            hidden(RootTile, "Radiator Root Tile");
            hidden(FinTile, "Radiator Fin Tile");
            b.Loot[CoolerAdds] = FittingParts.Tiles(CoolerAdds, "IsFixture", "IsObstruction", CoolerTile);
            b.Loot[CoolerForbids] = FittingParts.Tiles(CoolerForbids, "IsFloorFlex", CoolerTile);
            b.Loot[RootAdds] = FittingParts.Tiles(RootAdds, "IsFixture", "IsObstruction", RootTile);
            b.Loot[RootForbids] = FittingParts.Tiles(RootForbids, "IsFloorFlex", RootTile);
            b.Loot[FinAdds] = FittingParts.Tiles(FinAdds, "IsWallDeco", FinTile);
            b.Loot[FinForbids] = FittingParts.Tiles(FinForbids, CoolantModel.Fixings);
            FittingParts.Shown(b, shown, DumpMark, "Set to DUMP", "The evaporator boils ammonia for all of the cooler's heat, at twice its rate.", true);
            mine.Add(DumpMark);
            foreach (string c in mine) if (conds.ContainsKey(c)) return "the condition " + c + " is already in the game's data";
            if (!conds.ContainsKey(OffMark)) return "the condition " + OffMark + " is not in the game's data";
            foreach (string l in new[] { "TILWall", "TILWallAndDeco" }) if (!DataHandler.dictLoot.ContainsKey(l)) return "the tile list " + l + " is not in the game's data";

            string why = null;
            foreach (CoolerSize c in CoolantModel.Coolers) if (why == null) why = Cooler(b, c);
            foreach (RadiatorSize r in CoolantModel.Radiators) if (why == null) why = Radiator(b, r);
            if (why == null) why = Pumped(b, CoolantModel.Pump, 1, CoolantModel.PumpWatts, Does.Pump,
                "A small circulation pump set into a wall. A cooler reaches a radiator eight wall tiles away; with one of these running on the way, sixteen. It works for one cooler, and one is all a link can use.");
            if (why == null) why = Pumped(b, CoolantModel.Evaporator, 3, CoolantModel.EvaporatorWatts, Does.Boil,
                "Boils ammonia against a cooler's hot side and vents the vapour outside, for when a radiator is not enough or there is none. It goes through the hull: vent outside, stem in the wall, chamber inside, and it feeds from a canister of ammonia standing against the chamber. "
                + "Like a radiator it is found by a cooler within eight wall tiles. AUTO boils only what the radiator cannot shed. DUMP boils everything, at twice the cooler's rate. OFF shuts it. It works while it has power.");
            if (why == null) why = Settings(b);
            if (why == null) why = Ammonia(b);
            return why;
        }

        // ---------------------------------------------------------------- the coolers

        private static string Cooler(FittingParts.Batch b, CoolerSize size)
        {
            PartFigures fig = size.Figures;
            string ours = "Ts" + fig.Key, pic = Equipment.Prefix + fig.Key;
            JsonPowerInfo stockPower;
            if (!DataHandler.dictPowerInfo.TryGetValue("Cooler01", out stockPower) || stockPower == null) return "the stock cooler's power entry Cooler01 is not in the game's data";
            Family fam = new Family("Cooler01", ours, CoolerForms);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsCooler"] = "Is" + ours;
            // The stock cooler without the radiator row outside: a row in the wall, a row on the room's floor, and clear floor
            // in front. Its middle is half a tile nearer the room than the stock one's, so each point is half a tile (8 of
            // the game's 16 units) further out from it: the same places in the world. A socket in the wall at each end.
            int face = size.W == 2 ? 8 : 0, end = (size.W - 1) * 8;
            string use = "use," + face + ",-24", los = "LOS," + face + ",-24", a = "PowerA," + -end + ",8", z = "PowerB," + end + ",8";
            foreach (string f in CoolerForms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                string[] forbids = Bordered(size.W, CoolerForbids, "TILObstruction");
                for (int i = 1; i <= size.W; i++) forbids[(size.W + 2) * 3 + i] = "TILObstruction";       // the floor in front of it
                JsonCondOwner co = Form(b, fam, f, size.W, 2, pic + Suffix(f), pic, loose ? null : Rows(size.W, CoolerAdds, "TILFixtureAdds"), loose ? null : Bordered(size.W, "TILWall", "Blank"), loose ? null : forbids);
                Made++;
                Describe(co, fig, loose, damaged, "A cooler that stands in the room against a wall, facing south as it is first placed. It moves up to " + PartFigures.Text(size.Plate / 1000.0)
                    + " kW at one atmosphere. It has no radiator of its own: its coolant runs hidden through the walls to a hull radiator within eight wall tiles, or sixteen with a radiator pump on the way. The radiator can also go right behind it, on the outside of the same wall. Doors break the run. It takes the nearest free one, or shares one, and its menu lets you pick another. With no radiator it stops. Can be linked to a thermostat.");
                co.aStartingConds = Starting(co.aStartingConds, fig, 700.0, damaged, loose ? new string[0] : new[] { AnyPart, "IsCooler" });      // fitted, the stock panel knows it as a cooler
                co.mapPoints = loose ? new[] { "use,0,0" } : damaged ? new[] { use, los }
                    : f == "Off" ? new[] { use, los, a, z } : new[] { use, los, a, z, "Cool,0,-8", "Heat,0,24" };
                if (co.jsonPI != null) co.jsonPI = ours;
                if (!loose) Fitted[co.strName] = new Kind { Does = Does.Cool, Cooler = size, W = size.W, H = 2, WallRow = 0, WallW = size.W, Damaged = damaged, On = f == "On" };
            }
            return Finish(b, fam, stockPower, size.Watts);
        }

        // ---------------------------------------------------------------- the radiators

        private static string Radiator(FittingParts.Batch b, RadiatorSize size)
        {
            PartFigures fig = size.Figures;
            string ours = "Ts" + fig.Key, pic = Equipment.Prefix + fig.Key;
            JsonItemDef stockCooler;
            if (!DataHandler.dictItemDefs.TryGetValue("ItmCooler01Off", out stockCooler) || stockCooler == null) return "the stock cooler's picture definition is not in the game's data";
            Family fam = new Family("RTAN2", ours);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsRTA"] = "Is" + ours;
            fam.Marks["IsVesselN2"] = "Is" + ours;
            foreach (string f in Family.Forms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                // As the stock cooler's own radiator: the root is a fixture in the wall, all but its end tiles, and the fins are hung on the outside.
                JsonCondOwner co = Form(b, fam, f, size.W, 2, pic + Suffix(f), pic, loose ? null : Middle(size.W, 0, Rows(size.W, FinAdds, RootAdds)),
                    loose ? null : Middle(size.W, 1, Bordered(size.W, "Blank", "TILWall")), loose ? null : Middle(size.W, 1, Bordered(size.W, FinForbids, RootForbids)));
                if (!loose) fam.Items[fam.Items.Count - 1].fZScale = stockCooler.fZScale;
                Made++;
                Describe(co, fig, loose, damaged, "A hull radiator of " + size.Triangles + " triangles, for a wall cooler: root in the hull wall, fins outside. The cooler can stand elsewhere, or back to back with it on the inside of the same wall. It serves coolers within eight wall tiles, or sixteen with a radiator pump on the way, and needs no power. Several coolers can share it: it then runs hotter, and each draws more. It runs at up to "
                    + size.Limit.ToString("0") + " K" + (size.Limit > 450 ? ", hotter than the usual 450 K, so it sheds more from the same width and the cooler pays for it in power" : "") + ". It needs a clear view: hull, docked ships and other radiators facing it take some away. Damage costs it area.");
                co.aStartingConds = Starting(co.aStartingConds, fig, 0.0, damaged, loose ? new string[0] : new[] { AnyPart });
                co.aStartingCondRules = null;       // the canister's gas gauges
                co.aUpdateCommands = FittingParts.NoLeak(co.aUpdateCommands);
                co.strAudioEmitter = null;
                string at = (size.W % 2 == 1 ? "0" : "8") + ",-24";                     // worked on from inside the hull
                co.mapPoints = loose ? new[] { "use,0,0" } : new[] { "use," + at, "LOS," + at };
                if (!loose) Fitted[co.strName] = new Kind { Does = Does.Radiate, Radiator = size, W = size.W, H = 2, WallRow = 1, WallW = size.W - 2, Damaged = damaged };
            }
            why = Finish(b, fam, null, 0.0);
            if (why != null) return why;
            foreach (string t in new[] { "TIsHeatSink", "TIsScrapSteel" }) if (!DataHandler.dictCTs.ContainsKey(t)) return "the test " + t + " is not in the game's data";
            foreach (JsonInstallable job in fam.Jobs)
                if (job.strName.EndsWith("Repair", StringComparison.Ordinal)) job.aInputs = new[] { "TIsHeatSink=1.0x1", "TIsScrapSteel=1.0x2" };       // the stock cooler's, without its motor's parts
            return null;
        }

        // ---------------------------------------------------------------- the pump and the evaporator

        private static string Pumped(FittingParts.Batch b, PartFigures fig, int h, double watts, Does does, string desc)
        {
            string ours = "Ts" + fig.Key, pic = Equipment.Prefix + fig.Key;
            JsonPowerInfo stockPower;
            if (!DataHandler.dictPowerInfo.TryGetValue("AirPump02", out stockPower) || stockPower == null) return "the stock air pump's power entry AirPump02 is not in the game's data";
            Family fam = new Family("AirPump02", ours, FittingParts.PumpForms);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsAirPump"] = "Is" + ours;
            foreach (string f in FittingParts.PumpForms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                bool boils = does == Does.Boil;
                // The pump is all in the wall; the evaporator has its vent outside and its chamber on the floor.
                JsonCondOwner co = Form(b, fam, f, 1, h, pic + Suffix(f), pic,
                    loose ? null : boils ? Rows(1, "TILWallDecoAdds", "TILFixtureAdds", "TILFixtureAdds") : Rows(1, "TILFixtureAdds"),
                    loose ? null : boils ? Bordered(1, "Blank", "TILWall", "TILFloor") : Bordered(1, "TILWall"),
                    loose ? null : boils ? Bordered(1, "TILWallAndDeco", "TILFixture", "TILObstruction") : Bordered(1, "TILFixture"));
                Made++;
                Describe(co, fig, loose, damaged, desc);
                if (!loose && !boils) fam.Items[fam.Items.Count - 1].fZScale = OverWall;
                co.aStartingConds = Starting(co.aStartingConds, fig, 500.0, damaged, loose ? new string[0] : new[] { AnyPart });
                co.mapPoints = loose ? new[] { "use,0,0" } : damaged ? new[] { boils ? "use,0,-16" : "use,0,0" } : boils ? new[] { "use,0,-16", "PowerA,0,0", Vent + ",0,16", Feed + ",0,-32" } : new[] { "use,0,0", "PowerA,0,0" };
                List<string> cmds = new List<string>();
                foreach (string c in co.aUpdateCommands ?? new string[0]) if (c != null && !c.StartsWith("GasPump,", StringComparison.Ordinal)) cmds.Add(c);
                co.aUpdateCommands = cmds.ToArray();
                List<string> acts = new List<string>();
                foreach (string a in co.aInteractions) if (a != "GUIAirPump") acts.Add(a);
                if (boils && !loose && !damaged) foreach (string s in new[] { "Off", "Auto", "Dump" }) acts.Add(EvapAction + s);
                co.aInteractions = acts.ToArray();
                if (co.mapGUIPropMaps != null) co.mapGUIPropMaps = Array.FindAll(co.mapGUIPropMaps, m => m == "Electrical");      // no pressure panel
                if (boils) co.strAudioEmitter = null;
                if (co.jsonPI != null) co.jsonPI = ours;
                if (!loose) Fitted[co.strName] = new Kind { Does = does, W = 1, H = h, WallRow = boils ? 1 : 0, WallW = 1, Damaged = damaged, On = f == "OnG" };
            }
            return Finish(b, fam, stockPower, watts);
        }

        /// <summary>The evaporator's three settings: OFF is the game's own switched-off mark, DUMP ours, AUTO neither.</summary>
        private static string Settings(FittingParts.Batch b)
        {
            JsonInteraction panel;
            if (!DataHandler.dictInteractions.TryGetValue("GUISensor", out panel) || panel == null) return "the action GUISensor is not in the game's data";
            FittingParts.Ct(b, "TIsTsEvapNotOff", new[] { EvaporatorMark, "IsInstalled" }, new[] { "IsDamaged", OffMark });
            FittingParts.Ct(b, "TIsTsEvapNotDump", new[] { EvaporatorMark, "IsInstalled" }, new[] { "IsDamaged", DumpMark });
            FittingParts.Ct(b, "TIsTsEvapNotAuto", new[] { OffMark, DumpMark }, new string[0], false);
            FittingParts.Act(b, panel, EvapAction + "Off", "Set to OFF", "[us] [is] turning the selector on [them].", "Shuts the ammonia feed.", "TIsTsEvapNotOff");
            FittingParts.Act(b, panel, EvapAction + "Auto", "Set to AUTO", "[us] [is] turning the selector on [them].", "Boils only what the cooler's radiator cannot shed.", "TIsTsEvapNotAuto");
            FittingParts.Act(b, panel, EvapAction + "Dump", "Set to DUMP", "[us] [is] turning the selector on [them].", "Boils off everything the cooler takes from the room, at twice its rate, and spends ammonia to match.", "TIsTsEvapNotDump");
            // The cooler's radiator, picked by hand. Not on any part's own list: CoolantPick puts them on the cooler's menu, one
            // for each radiator in reach, with that radiator's name.
            FittingParts.Ct(b, "TIsTsCoolerPick", new[] { "IsCooler", AnyPart, "IsInstalled" }, new[] { "IsDamaged" });
            if (DataHandler.dictCTs.ContainsKey("TIsTsCoolerPick")) return "the test TIsTsCoolerPick is already in the game's data";
            for (int i = 0; i <= Picks; i++)
            {
                string name = PickAction + (i == 0 ? "Auto" : i.ToString());
                if (DataHandler.dictInteractions.ContainsKey(name)) return "the action " + name + " is already in the game's data";
                FittingParts.Act(b, panel, name, i == 0 ? "Radiator: Automatic" : "Change Radiator", "[us] [is] setting the coolant valves on [them].",
                    i == 0 ? "Puts the cooler back on automatic: the nearest free radiator in reach, or the nearest shared." : "Runs this cooler on that radiator, sharing it if it is used. It lights up while you point here.", "TIsTsCoolerPick");
            }
            foreach (string s in new[] { "Off", "Auto", "Dump" })
            {
                if (DataHandler.dictInteractions.ContainsKey(EvapAction + s)) return "the action " + EvapAction + s + " is already in the game's data";
                if (DataHandler.dictCTs.ContainsKey("TIsTsEvapNot" + s)) return "the test TIsTsEvapNot" + s + " is already in the game's data";
            }
            return null;
        }

        // ---------------------------------------------------------------- the ammonia

        /// <summary>
        /// The stock loose gas canister, sold full of ammonia. Installed, it is the stock Gas Canister with that gas in it
        /// (the stock canister's own install job, copied for this one), and everything after that is stock.
        /// </summary>
        private static string Ammonia(FittingParts.Batch b)
        {
            JsonCondOwner stock;
            if (!DataHandler.dictCOs.TryGetValue(StockCanister, out stock) || stock == null) return StockCanister + " is not in the game's data";
            JsonCondOwner co = Family.Copy(stock);
            co.strName = AmmoniaCanister;
            co.strNameFriendly = "Ammonia Canister (Loose)";
            co.strNameShort = "Ammonia";
            co.strDesc = "A stock gas canister holding 228 kg of ammonia at 41.4 MPa. Ammonia is poisonous: do not open it in a room. It feeds an ammonia evaporator.";
            List<string> starting = new List<string>();
            foreach (string line in stock.aStartingConds ?? new string[0])
            {
                string head = TankModel.Head(line);
                if (head != null && head.StartsWith("StatGasMol", StringComparison.Ordinal)) continue;
                starting.Add(head == "StatMass" ? TankModel.Line(head, CoolantModel.CanisterMass) : head == "StatBasePrice" ? TankModel.Line(head, CoolantModel.CanisterPrice) : line);
            }
            starting.Add(TankModel.Line("StatGasMolNH3", CoolantModel.AmmoniaFill));
            co.aStartingConds = starting.ToArray();
            co.aInteractions = stock.aInteractions == null ? new string[0] : (string[])stock.aInteractions.Clone();
            b.ExtraCos.Add(co);
            bool installs = false;
            foreach (JsonInstallable ji in DataHandler.dictInstallables.Values)
            {
                if (ji == null || ji.strActionCO != StockCanister || ji.strJobType != "install") continue;
                JsonInstallable job = ji.Clone();
                job.strName = "TsAmmonia" + ji.strName;
                job.strActionCO = AmmoniaCanister;
                job.strInteractionName = null;
                job.bNoJobMenu = true;          // the stock canister's entry in the build menu stands for both
                // The game keeps one install job for each part a build type makes, the last made. In a list of its own, after the
                // stock ones, this job leaves the stock one to be found: else the stock canister's would ask for this canister.
                job.strBuildType = "TsAmmonia";
                if (DataHandler.dictInstallables.ContainsKey(job.strName)) return "the job " + job.strName + " is already in the game's data";
                b.ExtraJobs.Add(job);
                installs = true;
            }
            if (!installs) return StockCanister + " has no install job in the game's data";
            b.Loot[AmmoniaCanister] = new Loot { strName = AmmoniaCanister, strType = "item", aCOs = new[] { AmmoniaCanister + "=1.0x1" }, aLoots = new string[0] };
            Made++;
            return null;
        }

        /// <summary>
        /// Install, chosen on an ammonia canister: the game looks the job up by the part it makes and finds the stock
        /// canister's. This gives the ammonia one's in its place, so that is what the job asks for by name. Any other job as it was.
        /// </summary>
        internal static JsonInstallable JobFor(JsonInstallable ji, string clicked)
        {
            if (ji == null || clicked != AmmoniaCanister || ji.strActionCO != StockCanister) return ji;
            foreach (JsonInstallable job in DataHandler.dictInstallables.Values)
            {
                if (job == null || job.strActionCO != AmmoniaCanister || job.strStartInstall != ji.strStartInstall) continue;
                JsonInstallable own = job.Clone();
                own.strPersistentCO = ji.strPersistentCO;
                return own;
            }
            return ji;
        }

        [HarmonyPatch(typeof(CrewSim), "StartPaintingJob")]
        internal static class AmmoniaJob
        {
            private static void Prefix(ref JsonInstallable ji)
            {
                try
                {
                    CondOwner co;
                    if (Made > 0 && ji != null && ji.strPersistentCO != null && DataHandler.mapCOs.TryGetValue(ji.strPersistentCO, out co) && co != null) ji = JobFor(ji, co.strCODef);
                }
                catch (Exception e) { Report.Once("The ammonia canister's install job kept the stock canister's name", e); }
            }
        }

        // ---------------------------------------------------------------- back to back

        /// <summary>
        /// After the game's Item.CheckFit: a wall cooler or a radiator's root is refused on a tile with any fixture that is
        /// not one of the other, and every fitting is refused where a tile of it that fixes something would lie on a
        /// radiator's fins. The part is known by its own lists, which the game turns with it.
        /// </summary>
        internal static void Fit(Item item, Vector3 vCenter, Ship ship, List<Tile> grid, ref bool result)
        {
            if (!result || item == null || ship == null || Made == 0) return;
            int w = item.nWidthInTiles, h = item.nHeightInTiles;
            CondOwner co = item.GetComponent<CondOwner>();
            bool fitted = co != null && co.HasCond("IsInstalled");      // the form a job puts in. Loose things lie where they did
            for (int j = 1; j <= h; j++)
                for (int k = 1; k <= w; k++)
                {
                    int i = j * (w + 2) + k;
                    string kept = i < item.aSocketForbids.Count ? item.aSocketForbids[i].strName : null, other = kept == CoolerForbids ? RootTile : kept == RootForbids ? CoolerTile : null;
                    int n = (j - 1) * w + k - 1;
                    bool fixes = fitted && n < item.aSocketAdds.Count && Fixes(item.aSocketAdds[n]);
                    if (other == null && !fixes) continue;
                    Tile t = ship.GetTileAtWorldCoords1(vCenter.x - (w / 2f - 0.5f) + (k - 1), vCenter.y + (h / 2f - 0.5f) - (j - 1), true);
                    if (t == null || t.coProps == null) continue;
                    if ((other == null || CoolantModel.Clear(t.coProps.GetCondAmount("IsFixture"), t.coProps.GetCondAmount(other))) && !(fixes && t.coProps.HasCond(FinTile))) continue;
                    result = false;
                    Hoses.Unfit(grid, i);
                }
        }

        private static readonly Dictionary<string, bool> fixing = new Dictionary<string, bool>(StringComparer.Ordinal);

        /// <summary>Whether what a part puts on a tile fixes something there. Asked for every tile, every frame a part is held.</summary>
        private static bool Fixes(Loot adds)
        {
            bool yes;
            if (adds == null || adds.strName == null) return false;
            if (!fixing.TryGetValue(adds.strName, out yes)) fixing[adds.strName] = yes = CoolantModel.Fixes(adds.GetAllLootNames());
            return yes;
        }

        [HarmonyPatch(typeof(Item), "CheckFit")]
        internal static class BackToBack
        {
            private static void Postfix(Item __instance, Vector3 vCenter, Ship objShip, List<Tile> aGridSprites, ref bool __result)
            {
                try { Fit(__instance, vCenter, objShip, aGridSprites, ref __result); }
                catch (Exception e) { Report.Once("The wall coolers' and radiators' fit check failed", e); }
            }
        }

        // ---------------------------------------------------------------- what they share

        /// <summary>The picture of a form: our pictures are named off, On, Dmg, Loose and DmgLoose whatever the stock family calls its forms.</summary>
        internal static string Suffix(string form) { return form == "Off" ? "" : form == "On" || form == "OnG" ? "On" : form == "OffLoose" ? "Loose" : form; }

        internal static JsonCondOwner Form(FittingParts.Batch b, Family fam, string f, int w, int h, string picture, string pic, string[] adds, string[] reqs, string[] forbids)
        {
            bool loose = f.EndsWith("Loose", StringComparison.Ordinal);
            string normal = pic + (loose ? "Loosen" : "n"), worn = pic + (loose ? "DmgLoose" : "Dmg");
            string[] blank = new string[h], floor = new string[h];
            for (int i = 0; i < h; i++) { blank[i] = "Blank"; floor[i] = "TILItemForbids"; }
            JsonCondOwner co = fam.Form(f, w, h, picture, normal, worn, adds ?? TankModel.Footprint(w, h, "TILItemAdds"), reqs ?? Bordered(w, blank), forbids ?? Bordered(w, floor));
            JsonItemDef item = fam.Items[fam.Items.Count - 1];
            item.aLights = new string[0];       // empty, never null: Item.SetData walks it unasked. The stock lamp is placed for the stock picture; ours is lit in the picture
            b.Pictures.Add(picture + ".png"); b.Pictures.Add(normal + ".png");
            if (!string.IsNullOrEmpty(item.strImgDamaged)) b.Pictures.Add(worn + ".png");
            return co;
        }

        internal static void Describe(JsonCondOwner co, PartFigures fig, bool loose, bool damaged, string desc)
        {
            co.strNameFriendly = FittingParts.Called(fig.Called, loose, damaged);
            co.strNameShort = fig.Called;
            co.strDesc = desc;
        }

        /// <summary>The family's jobs, damage and, for a powered part, its switches and a power entry of its own.</summary>
        internal static string Finish(FittingParts.Batch b, Family fam, JsonPowerInfo stockPower, double watts)
        {
            string why = fam.CopyJobs();
            if (why == null) why = fam.CopyDamage();
            if (why == null && stockPower != null) why = fam.CopyAction(stockPower.strIntPowerOn);
            if (why == null && stockPower != null) why = fam.CopyAction(stockPower.strIntPowerOff);
            if (why != null) return why;
            if (stockPower != null)
            {
                JsonPowerInfo power = Family.Copy(stockPower);
                power.strName = fam.Ours;
                power.fAmount = Parts.PowerAmount(watts);
                power.strOverrideCond = null;       // no turbo
                power.fOverrideAmount = 0.0;
                power.strIntPowerOn = fam.Mine(stockPower.strIntPowerOn);
                power.strIntPowerOff = fam.Mine(stockPower.strIntPowerOff);
                b.Power[power.strName] = power;
            }
            b.Families.Add(fam);
            return null;
        }

        /// <summary>
        /// A form's starting conditions: the stock form's with our mass, price and toughness, and its work scaled from the
        /// stock part's install work (0: taken from the figures alone), and the marks in also. A damaged form keeps the stock family's toughness.
        /// </summary>
        internal static string[] Starting(string[] stock, PartFigures fig, double stockInstall, bool damaged, string[] also)
        {
            List<string> mine = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string line in stock ?? new string[0])
            {
                string head = TankModel.Head(line);
                if (head == null || !seen.Add(head)) continue;
                switch (head)
                {
                    case "IsAirtight": case "IsGasMolChanged": case "StatVolume": case "StatRef":       // the canister's
                    case "IsReverse": case "IsSlowMode":                                                // the air pump's
                        continue;
                    case "IsCategoryLifeSupport": mine.Add(TankModel.Line("IsCategoryHVAC", 1)); break;
                    case "StatMass": mine.Add(TankModel.Line(head, fig.Mass)); break;
                    case "StatBasePrice": mine.Add(TankModel.Line(head, damaged ? CoolantModel.Damaged(fig.Price) : fig.Price)); break;
                    case "StatInstallProgressMax":
                    case "StatUninstallProgressMax": mine.Add(TankModel.Line(head, fig.Install)); break;
                    case "StatRepairProgressMax": mine.Add(TankModel.Line(head, fig.Repair)); break;
                    case "StatDismantleProgressMax": mine.Add(TankModel.Line(head, Math.Round(TankModel.Amount(line) * fig.Install / stockInstall))); break;
                    case "StatDamageMax": mine.Add(stockInstall > 0.0 && damaged ? line : TankModel.Line(head, fig.Damage)); break;
                    default: if (!head.StartsWith("StatGas", StringComparison.Ordinal)) mine.Add(line); break;
                }
            }
            foreach (string mark in also) mine.Add(TankModel.Line(mark, 1));
            return mine.ToArray();
        }

        /// <summary>A tile list, a row at a time from the top, each row alike.</summary>
        internal static string[] Rows(int w, params string[] rows)
        {
            List<string> all = new List<string>();
            foreach (string r in rows) for (int i = 0; i < w; i++) all.Add(r);
            return all.ToArray();
        }

        /// <summary>A radiator's list with the end tiles of its second row left blank. border: how wide a border the list has.</summary>
        private static string[] Middle(int w, int border, string[] all)
        {
            int first = (1 + border) * (w + 2 * border) + border;
            all[first] = all[first + w - 1] = "Blank";
            return all;
        }

        /// <summary>The same with the blank border the game's requirements and forbids have.</summary>
        internal static string[] Bordered(int w, params string[] rows)
        {
            List<string> all = new List<string>(Rows(w + 2, "Blank"));
            foreach (string r in rows) { all.Add("Blank"); all.AddRange(Rows(w, r)); all.Add("Blank"); }
            all.AddRange(Rows(w + 2, "Blank"));
            return all.ToArray();
        }

        // ---------------------------------------------------------------- shops

        /// <summary>Working parts, for the lists that are given the fittings' lines. Placeholder odds.</summary>
        internal static string[] ShopLines()
        {
            Func<int, string> cooler = i => Equipment.Prefix + CoolantModel.Coolers[i].Figures.Key + "OffLoose", radiator = i => Equipment.Prefix + CoolantModel.Radiators[i].Figures.Key + "Loose";
            return new[]
            {
                cooler(0) + "=0.25x1|" + cooler(1) + "=0.3x1|" + cooler(2) + "=0.15x1",
                radiator(0) + "=0.2x1|" + radiator(1) + "=0.3x1|" + radiator(2) + "=0.15x1",
                radiator(3) + "=0.1x1|" + radiator(4) + "=0.12x1|" + radiator(5) + "=0.08x1",
                Equipment.Prefix + CoolantModel.Pump.Key + "OffLoose=0.3x1|" + Equipment.Prefix + CoolantModel.Evaporator.Key + "OffLoose=0.15x1",
                AmmoniaCanister + "=0.35x1",
            };
        }

        /// <summary>Damaged ones, for K-Leg's Scrap Kiosk. Placeholder odds.</summary>
        internal static string[] ScrapLines()
        {
            List<string> radiators = new List<string>();
            foreach (RadiatorSize r in CoolantModel.Radiators) radiators.Add(Equipment.Prefix + r.Figures.Key + "DmgLoose=" + (r.Limit > 450 ? "0.03x1" : "0.07x1"));
            return new[]
            {
                Equipment.Prefix + CoolantModel.Coolers[0].Figures.Key + "DmgLoose=0.12x1|" + Equipment.Prefix + CoolantModel.Coolers[1].Figures.Key + "DmgLoose=0.12x1|" + Equipment.Prefix + CoolantModel.Coolers[2].Figures.Key + "DmgLoose=0.05x1",
                string.Join("|", radiators.ToArray()),
                Equipment.Prefix + CoolantModel.Pump.Key + "DmgLoose=0.12x1|" + Equipment.Prefix + CoolantModel.Evaporator.Key + "DmgLoose=0.06x1",
            };
        }
    }
}
