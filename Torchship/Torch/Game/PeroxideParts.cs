using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The definitions of the peroxide generator, its tank, its recovery condenser, and the peroxide jet and its intake, made
    /// at load with the tanks and fittings and added with them, all or nothing: the generator and the condenser from the stock
    /// cooler's family, the tank from the stock N2 canister's with the gas taken out, the jet from the CL-03's and the intake
    /// from the Kang's. What they do is in Peroxide.cs and, for the last two, PeroxideJets.cs, the sums and figures in PeroxideModel.cs, the notes in docs/PEROXIDE.md.
    /// </summary>
    internal static class PeroxideParts
    {
        internal const string AnyPart = "IsTsPeroxide";                 // every fitted form of all of them
        internal const string GeneratorMark = "IsTsPeroxideGen", TankMark = "IsTsPeroxideTank", CondenserMark = "IsTsPeroxideCond", JetMark = "IsTsPeroxideJet", IntakeMark = "IsTsPeroxideIntake";       // every form
        /// <summary>
        /// Peroxide in a tank, kg. A stored liquid as the game's heavy water is (StatLiqD2O): a condition of the tank's that
        /// is saved with it. It is no gas, so nothing that mixes, breathes, weighs or sells gas sees it. The generator and the jets draw on the same one.
        /// </summary>
        internal const string Fuel = "StatTsPeroxide";
        internal const string Action = "ACTTsPerox";                    // + Start, Stop
        internal const string Vent = "TsVent", Feed = "TsFeed";         // the generator's capped vent outside; the tile a generator's or an intake's tank stands on. Never a name with GasInput in it, which the game's jets would look for gas at
        internal const string Outlet = "PowerOutput";                   // the game's own name for where a producer's power goes; on the stopped form too, as a stock reactor's, so that the game shows the tile while it is being placed
        internal const string Power = "TsPeroxideGen";                  // the running generator's power entry
        /// <summary>
        /// The power entry's own amount, kWh a second. The game needs one above nothing to share the generator's power out,
        /// and adds it free for every second of a gap over half an hour. The real output is put in by Peroxide.Settle.
        /// </summary>
        internal const double Token = 1e-12;

        internal static int Made;

        /// <summary>The generator's size, for finding its rows of tiles.</summary>
        internal static readonly CoolantParts.Kind Body = new CoolantParts.Kind { W = 2, H = 3, WallRow = 1, WallW = 2 };

        internal static string Generator(string form) { return Equipment.Prefix + PeroxideModel.Generator.Key + form; }
        internal static string Tank(string form) { return Equipment.Prefix + PeroxideModel.Tank.Key + form; }
        internal static string Condenser(string form) { return Equipment.Prefix + PeroxideModel.Condenser.Key + form; }

        internal static string Jet(string form) { return Equipment.Prefix + PeroxideModel.Jet.Key + form; }
        internal static string Intake(string form) { return Equipment.Prefix + PeroxideModel.Intake.Key + form; }
        internal static string IntakePower { get { return "Ts" + PeroxideModel.Intake.Key; } }       // the intake's power entry

        private static readonly string[] MachineForms = { "Off", "On", "OffLoose", "Dmg", "DmgLoose" };

        /// <summary>Makes them all into the batch. After CoolantParts.Prepare, whose tile lists the condenser uses. Null when all of it can be made; otherwise why not.</summary>
        internal static string Prepare(FittingParts.Batch b)
        {
            Made = 0;
            Dictionary<string, JsonCond> conds = DataHandler.dictConds;
            JsonCond simple, liquid;
            JsonPowerInfo stockPower;
            JsonInteraction panel;
            if (!conds.TryGetValue("IsRTA", out simple) || simple == null) return "the condition IsRTA is not in the game's data";
            if (!conds.TryGetValue("StatLiqD2O", out liquid) || liquid == null) return "the condition StatLiqD2O is not in the game's data";
            if (!DataHandler.dictPowerInfo.TryGetValue("RTG01", out stockPower) || stockPower == null || stockPower.strRechargeCT == null) return "the stock RTG's power entry RTG01 is not in the game's data";
            if (!DataHandler.dictInteractions.TryGetValue("GUISensor", out panel) || panel == null) return "the action GUISensor is not in the game's data";
            foreach (string c in new[] { "IsPowerGen", "IsReadyRecharge", "IsPowerRecalc" }) if (!conds.ContainsKey(c)) return "the condition " + c + " is not in the game's data";

            string[] mine = { AnyPart, GeneratorMark, TankMark, CondenserMark, JetMark, IntakeMark, Fuel };
            foreach (string c in mine) if (conds.ContainsKey(c)) return "the condition " + c + " is already in the game's data";
            FittingParts.Hidden(b, simple, AnyPart, "Peroxide Part", "[us] [is] a peroxide part.");
            FittingParts.Hidden(b, simple, GeneratorMark, PeroxideModel.Generator.Called, "[us] [is] a peroxide generator.");
            FittingParts.Hidden(b, simple, TankMark, PeroxideModel.Tank.Called, "[us] [is] a peroxide tank.");
            FittingParts.Hidden(b, simple, CondenserMark, PeroxideModel.Condenser.Called, "[us] [is] a peroxide recovery condenser.");
            FittingParts.Hidden(b, simple, JetMark, PeroxideModel.Jet.Called, "[us] [is] a peroxide jet.");
            FittingParts.Hidden(b, simple, IntakeMark, PeroxideModel.Intake.Called, "[us] [is] a peroxide intake.");
            FittingParts.Shown(b, liquid, Fuel, "Peroxide (Liquid)", "[us]'s liquid peroxide in kg.", true);

            string start = Action + "Start", stop = Action + "Stop", canStart = "TIsTsPeroxideStopped", canStop = "TIsTsPeroxideRunning";
            foreach (string a in new[] { start, stop }) if (DataHandler.dictInteractions.ContainsKey(a)) return "the action " + a + " is already in the game's data";
            foreach (string t in new[] { canStart, canStop }) if (DataHandler.dictCTs.ContainsKey(t)) return "the test " + t + " is already in the game's data";
            FittingParts.Ct(b, canStart, new[] { GeneratorMark, "IsInstalled" }, new[] { "IsDamaged", "IsPowerGen" });
            FittingParts.Ct(b, canStop, new[] { GeneratorMark, "IsInstalled", "IsPowerGen" }, new[] { "IsDamaged" });
            FittingParts.Act(b, panel, start, "Start Generator", "[us] [is] pulling the starting lever on [them].", "Opens the peroxide feed. A spring lever: it needs no electricity.", canStart);
            FittingParts.Act(b, panel, stop, "Stop Generator", "[us] [is] pushing back the lever on [them].", "Shuts the peroxide feed.", canStop);

            string why = MakeGenerator(b, stockPower, start, stop);
            if (why == null) why = MakeTank(b);
            if (why == null) why = MakeCondenser(b);
            if (why == null) why = MakeJet(b);
            if (why == null) why = MakeIntake(b);
            return why;
        }

        private static string MakeGenerator(FittingParts.Batch b, JsonPowerInfo stockPower, string start, string stop)
        {
            PartFigures fig = PeroxideModel.Generator;
            string pic = Generator("");
            Family fam = new Family("Cooler01", "Ts" + fig.Key, MachineForms);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsCooler"] = GeneratorMark;
            foreach (string f in MachineForms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal), on = f == "On";
                // Two wide, through the wall. Outside, the vent over the left tile and nothing over the right. In the wall, the decomposer
                // in the left tile; the right has to be wall too, so it stands flat, but is not claimed: the conduit its power goes to lies there. On the floor, the alternator, both tiles.
                // The tank goes on the tile in from the left one; the tile in from the right one is where it is worked, and is kept clear.
                string[] forbids = CoolantParts.Bordered(2, "Blank", "Blank", "TILObstruction");
                forbids[4 + 1] = "TILWallAndDeco"; forbids[2 * 4 + 1] = "TILFixture"; forbids[4 * 4 + 2] = "TILObstruction";
                JsonCondOwner co = CoolantParts.Form(b, fam, f, 2, 3, pic + CoolantParts.Suffix(f), pic,
                    loose ? null : new[] { "TILWallDecoAdds", "Blank", "TILFixtureAdds", "Blank", "TILFixtureAdds", "TILFixtureAdds" },
                    loose ? null : CoolantParts.Bordered(2, "Blank", "TILWall", "TILFloor"), loose ? null : forbids);
                Made++;
                CoolantParts.Describe(co, fig, loose, damaged, "Breaks 90% peroxide into steam and oxygen, spins a small turbine with it and blows the rest overboard: 3.6 kW for 36 kg an hour, 30 hours from a full tank. It goes through the hull, two tiles wide: a capped vent with side slots outside on the left, decomposer in the wall, alternator inside. "
                    + "Its peroxide tank stands right against it on the left; keep the tile beside the tank clear to work it. Its power leaves by the cable box at its right end, into a conduit in the wall tile behind it. A spring lever starts it with no electricity at all, so it can wake a dead ship. It burns the same whether or not anything takes the power, and leaks 260 W into the room.");
                co.aStartingConds = CoolantParts.Starting(Without(co.aStartingConds, Works), fig, 700.0, damaged,
                    loose ? new string[0] : on ? new[] { AnyPart, "IsPowerGen", "IsReadyRecharge", "IsPowerRecalc" } : new[] { AnyPart });
                co.mapPoints = loose ? new[] { "use,0,0" } : damaged ? new[] { "use,8,-32", "LOS,8,-32" } : new[] { "use,8,-32", "LOS,8,-32", Outlet + ",8,0", Vent + ",-8,16", Feed + ",-8,-32" };
                Plain(co, loose || damaged ? null : on ? stop : start);
                co.jsonPI = on ? Power : null;
            }
            why = CoolantParts.Finish(b, fam, null, 0.0);
            if (why != null) return why;
            JsonPowerInfo power = Family.Copy(stockPower);      // a producer: it takes nothing in, and shares what it holds among the batteries on its conduit
            power.strName = Power;
            power.fAmount = Token;
            b.Power[Power] = power;
            return null;
        }

        private static string MakeTank(FittingParts.Batch b)
        {
            PartFigures fig = PeroxideModel.Tank;
            string pic = Tank("");
            Family fam = new Family("RTAN2", "Ts" + fig.Key);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsRTA"] = TankMark;
            fam.Marks["IsVesselN2"] = TankMark;
            foreach (string f in Family.Forms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                // On the floor as the stock canister is: its own tile rules.
                JsonCondOwner co = CoolantParts.Form(b, fam, f, 1, 1, pic + f, pic, loose ? null : new[] { "TILFixtureAdds" }, loose ? null : CoolantParts.Bordered(1, "TILFloor"), loose ? null : CoolantParts.Bordered(1, "TILObstruction"));
                Made++;
                CoolantParts.Describe(co, fig, loose, damaged, "Holds 1,094 kg of 90% peroxide, a liquid. The HTP on its side stands for high-test peroxide. Stand it right against a peroxide generator, inboard of its left half, or in the open corner of a peroxide intake, or both at once: no hose or coupler carries a liquid. Sold empty; a refuel kiosk fills it while it is fitted.");
                co.aStartingConds = CoolantParts.Starting(co.aStartingConds, fig, 0.0, damaged, loose ? new string[0] : new[] { AnyPart });
                co.aStartingCondRules = null;           // the canister's gas gauges
                co.aUpdateCommands = FittingParts.NoLeak(co.aUpdateCommands);
            }
            return CoolantParts.Finish(b, fam, null, 0.0);
        }

        private static string MakeCondenser(FittingParts.Batch b)
        {
            PartFigures fig = PeroxideModel.Condenser;
            string pic = Condenser("");
            Family fam = new Family("Cooler01", "Ts" + fig.Key, MachineForms);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsCooler"] = CondenserMark;
            foreach (string f in MachineForms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal), on = f == "On";
                // Where a small wall cooler goes, a row in the wall and a row on the floor, but with nothing asked of the tile in front: its oxygen vessel may stand there already.
                JsonCondOwner co = CoolantParts.Form(b, fam, f, 1, 2, pic + CoolantParts.Suffix(f), pic, loose ? null : CoolantParts.Rows(1, CoolantParts.CoolerAdds, "TILFixtureAdds"),
                    loose ? null : CoolantParts.Bordered(1, "TILWall", "Blank"), loose ? null : CoolantParts.Bordered(1, CoolantParts.CoolerForbids, "TILObstruction"));
                Made++;
                CoolantParts.Describe(co, fig, loose, damaged, "Takes part of a peroxide generator's exhaust and gets oxygen back out of it. It stands against the same wall, directly at the generator's left side, where the steam pipe joins them, and needs a hull radiator to itself within eight wall tiles, or sixteen with a radiator pump on the way. "
                    + "It takes as much as that radiator can cool, a fifth of the exhaust at most, by itself. The oxygen goes into the vessel in front of it; without one it goes overboard. So does the water, unless the ship has the Ship's Water mod's drinking water tanks with room in them. It needs no power.");
                co.aStartingConds = CoolantParts.Starting(Without(co.aStartingConds, Works), fig, 700.0, damaged,
                    loose ? new string[0] : new[] { AnyPart, CoolantParts.AnyPart });
                co.mapPoints = loose ? new[] { "use,0,0" } : new[] { "use,0,-24", "LOS,0,-24" };
                Plain(co, null);
                co.strAudioEmitter = null;
                co.jsonPI = null;
                if (!loose) CoolantParts.Fitted[co.strName] = new CoolantParts.Kind { Does = CoolantParts.Does.Condense, W = 1, H = 2, WallRow = 0, WallW = 1, Damaged = damaged, On = on };
            }
            why = CoolantParts.Finish(b, fam, null, 0.0);
            if (why != null) return why;
            foreach (string t in new[] { "TIsHeatSink", "TIsScrapSteel" }) if (!DataHandler.dictCTs.ContainsKey(t)) return "the test " + t + " is not in the game's data";
            foreach (JsonInstallable job in fam.Jobs)
                if (job.strName.EndsWith("Repair", StringComparison.Ordinal)) job.aInputs = new[] { "TIsHeatSink=1.0x1", "TIsScrapSteel=1.0x2" };       // the stock cooler's, without its motor's parts
            return null;
        }

        private static string MakeJet(FittingParts.Batch b)
        {
            PartFigures fig = PeroxideModel.Jet;
            string pic = Jet("");
            Family fam = new Family("RCSCluster03", "Ts" + fig.Key) { Never = "Off" };      // it needs no power, so it is never off
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsRYO"] = JetMark;
            foreach (string f in Family.Forms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                JsonItemDef stock = fam.LikeItem[f];        // through the hull as the CL-03 is, by its own tile lists; packed, two by two
                JsonCondOwner co = CoolantParts.Form(b, fam, f, 2, loose ? 2 : 3, pic + f, pic, stock.aSocketAdds, stock.aSocketReqs, stock.aSocketForbids);
                Made++;
                CoolantParts.Describe(co, fig, loose, damaged, "A manoeuvring jet that burns 90% peroxide: the thrust of 1.8 S-Lifts for the same kilograms a second. It goes through the hull, two tiles wide, where a CL-03 would, and needs no power. "
                    + "It burns only what a peroxide intake feeds it, from any peroxide intake on the ship. Stock jets fire along with it, on their own gas.");
                co.aStartingConds = CoolantParts.Starting(Without(co.aStartingConds, "IsPowered", "IsSignalable", "StatThrustStrength", "StatThrustExhaustV"), fig, 1200.0, damaged, loose ? new string[0] : new[] { AnyPart });
                if (!damaged) co.aStartingConds = Plus(co.aStartingConds, TankModel.Line("StatThrustStrength", 1.0), TankModel.Line("StatThrustExhaustV", PeroxideModel.JetExhaust));
                Plain(co, null);
                co.mapPoints = Array.FindAll(co.mapPoints ?? new string[0], p => !p.StartsWith("Power", StringComparison.Ordinal));
                co.jsonPI = null;
            }
            return CoolantParts.Finish(b, fam, null, 0.0);
        }

        private static readonly string[] SwitchedForms = { "", "Off", "Loose", "Dmg", "DmgLoose" };

        private static string MakeIntake(FittingParts.Batch b)
        {
            PartFigures fig = PeroxideModel.Intake;
            string pic = Intake("");
            JsonPowerInfo stockPower;
            if (!DataHandler.dictPowerInfo.TryGetValue("RCSDistro02", out stockPower) || stockPower == null) return "the stock Kang's power entry RCSDistro02 is not in the game's data";
            Family fam = new Family("RCSDistro02", "Ts" + fig.Key, SwitchedForms);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsKang"] = IntakeMark;
            foreach (string f in SwitchedForms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                JsonItemDef stock = fam.LikeItem[f];        // on the floor as the Kang is, by its own tile lists: its two front tiles are claimed, and the tank stands on one behind
                JsonCondOwner co = CoolantParts.Form(b, fam, f, 2, loose ? 1 : 2, pic + (f == "" ? "On" : f == "Off" ? "" : f), pic, stock.aSocketAdds, stock.aSocketReqs, stock.aSocketForbids);
                Made++;
                CoolantParts.Describe(co, fig, loose, damaged, "Feeds the ship's peroxide jets from the peroxide tank standing in its open back corner, where a Kang's gas canister would stand. A generator's tank can serve it too. "
                    + "Draws 50 W while the jets burn and next to nothing between burns; without power it feeds nothing.");
                if (f == "Off") co.strNameFriendly = fig.Called + " (Off)";
                co.aStartingConds = CoolantParts.Starting(co.aStartingConds, fig, 500.0, damaged, loose ? new string[0] : new[] { AnyPart });
                co.mapPoints = loose || damaged ? null : new[] { "Power,-8,-8", Feed + ",8,8" };
                if (co.jsonPI != null) co.jsonPI = fam.Ours;
            }
            return CoolantParts.Finish(b, fam, stockPower, PeroxideModel.IntakeWatts);
        }

        /// <summary>What a stock cooler starts with for its heat pump, its power and its thermostat.</summary>
        private static readonly string[] Works = { "IsPowered", "IsSignalable", "IsReadyHeat", "StatHeatArea", "StatHeatVol", "StatSolidTemp" };

        /// <summary>
        /// Takes the stock part's works out: its panel, its wiring, its heat pump, the tick that sets a powered part
        /// going. act: the action it is given instead.
        /// </summary>
        private static void Plain(JsonCondOwner co, string act)
        {
            List<string> acts = new List<string>();
            foreach (string a in co.aInteractions) if (a != "GUICooler") acts.Add(a);
            if (act != null) acts.Add(act);
            co.aInteractions = acts.ToArray();
            co.aUpdateCommands = Array.FindAll(co.aUpdateCommands ?? new string[0], c => c != null && c.StartsWith("Destructable,", StringComparison.Ordinal));
            co.mapGUIPropMaps = null;
            co.aTickers = new string[0];
        }

        internal static string[] Without(string[] lines, params string[] heads)
        {
            return Array.FindAll(lines ?? new string[0], l => Array.IndexOf(heads, TankModel.Head(l)) < 0);
        }

        internal static string[] Plus(string[] lines, params string[] more) { List<string> all = new List<string>(lines); all.AddRange(more); return all.ToArray(); }

        // ---------------------------------------------------------------- shops

        /// <summary>Working parts, the tank empty, for the lists that are given the fittings' lines. Placeholder odds.</summary>
        internal static string[] ShopLines()
        {
            return new[] { Generator("OffLoose") + "=0.15x1|" + Condenser("OffLoose") + "=0.15x1", Tank("Loose") + "=0.35x1", Jet("Loose") + "=0.25x2", Intake("Loose") + "=0.2x1" };
        }

        /// <summary>Damaged ones, for K-Leg's Scrap Kiosk. Placeholder odds.</summary>
        internal static string[] ScrapLines()
        {
            return new[] { Generator("DmgLoose") + "=0.06x1|" + Condenser("DmgLoose") + "=0.06x1|" + Tank("DmgLoose") + "=0.12x1", Jet("DmgLoose") + "=0.1x1|" + Intake("DmgLoose") + "=0.06x1" };
        }
    }
}
