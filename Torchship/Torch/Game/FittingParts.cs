using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The definitions of stage A's fittings (milestone 2) and the L-pump (milestone 3), made at load with the tanks and
    /// added with them, all or nothing. Every floor fitting is copied from the stock N2 canister's family (so it goes
    /// in, comes out, breaks and is mended as a canister does), with the gas taken out; the pressure valve from the
    /// stock N2 alarm's loose forms (a small thing carried in a hand); the L-pump from the stock air pump's family, in
    /// two hands. What they do is in Fittings.cs.
    /// </summary>
    internal static class FittingParts
    {
        internal const string AnyFitting = "IsTsFitting";       // every form of every floor fitting
        internal const string LPumpMark = "IsTsLPump";          // every form of both hands of the L-pump
        internal const string ValveMark = "IsTsPressureValve";  // the pressure valve, loose or damaged
        internal const string HeadTile = "IsTsHeadTile", VentTile = "IsTsVentTile";
        internal const string HandleA = "IsTsHandleA", HandleShut = "IsTsHandleShut", HandleB = "IsTsHandleB";

        /// <summary>A floor fitting: its key in every name, its shape, and what it does.</summary>
        internal sealed class Kind
        {
            internal readonly string Key, Mark;
            internal readonly int W, H, Taps;
            internal readonly bool Head, Vent, Cumbersome;
            internal readonly string[] Points;
            internal readonly PartFigures Figures;
            internal readonly string Desc;
            internal Kind(string key, int w, int h, int taps, bool head, bool vent, bool cumbersome, string[] points, PartFigures figures, string desc)
            {
                Key = key; Mark = "IsTs" + key; W = w; H = h; Taps = taps; Head = head; Vent = vent; Cumbersome = cumbersome; Points = points; Figures = figures; Desc = desc;
            }
            internal string Def(string form) { return Equipment.Prefix + Key + form; }
        }

        internal static readonly Kind CouplerCross = new Kind("CouplerCross", 1, 1, 3, false, false, false, FittingLayout.Cross, Parts.CouplerCross,
            "A brass cross for a consumer's input tile: up to three bottles on its other sides, each through its own tap, into one feed. Every bottle on an open tap shares the feed, so their gases equalise and mix. On a pump's delivery tile it fills every bottle on an open tap. Taps 1, 2 and 3 run clockwise from the left of the picture; the outlet is at the bottom.");
        internal static readonly Kind CouplerBar = new Kind("CouplerBar", 3, 1, 3, false, false, true, FittingLayout.Bar, Parts.CouplerBar,
            "A straight brass manifold three tiles long, to stand flush against a wall: three bottles along its top side, each through its own tap, into one outlet from its middle tile onto a consumer's input. Every bottle on an open tap shares the feed, so their gases equalise and mix. Taps 1, 2 and 3 from the left of the picture.");
        internal static readonly Kind PriorityCross = new Kind("PriorityCross", 1, 1, 0, false, false, false, FittingLayout.Cross, Parts.PriorityCross,
            "A changeover manifold for a consumer's input tile. A small regulator on each port, each set a step below the one before, opens the next port only when the bottle before it is empty. No power and no controller: the pressure does the switching. Bottles never share gas, and its non-return valves stop it working as a filling manifold. Ports 1, 2 and 3 run clockwise from the left of the picture.");
        internal static readonly Kind PriorityBar = new Kind("PriorityBar", 3, 1, 0, false, false, true, FittingLayout.Bar, Parts.PriorityBar,
            "The changeover manifold as a straight bar three tiles long, to stand flush against a wall: three bottles along its top side drawn in turn, each emptied before the next port opens, out through its middle tile. Ports 1, 2 and 3 from the left of the picture.");
        internal static readonly Kind Splitter = new Kind("Splitter", 1, 1, 2, true, false, false, FittingLayout.Splitter, Parts.Splitter,
            "A valve block that sits on a bottle and presents it on two neighbouring tiles, to the right of the picture (tap 1) and below it (tap 2), for consumers whose inputs cannot both reach the bottle. Both draw freely: there is no reserve, and shutting a tap is the only protection.");
        internal static readonly Kind SwitchConn = new Kind("SwitchConn", 1, 1, 0, false, false, false, FittingLayout.Switch, Parts.SwitchConn,
            "A connector for a consumer's input tile with a bottle face on each side, A to the left of the picture and B to the right, and a handle A / SHUT / B. The handle cannot open both, so it never mixes. SHUT starves the consumer.");
        internal static readonly Kind VentTarget = new Kind("VentTarget", 1, 1, 0, false, true, false, FittingLayout.Vent, Parts.VentTarget,
            "An intake on the floor against an outer wall, with a short throat through the hull. Anything that delivers onto it dumps overboard; a canister standing on it takes the gas instead. A flap in the throat stops anything coming back. Relief from a pressure valve on a vessel standing on it goes overboard. With nothing standing on it, a pressure valve fitted to the target itself relieves the room.");
        internal static readonly Kind Refiller = new Kind("Refiller", 1, 1, 0, true, false, false, FittingLayout.Refiller, Parts.Refiller,
            "A refiller head that sits on an oxygen canister. Fill O2 Bottle tops up the worn suit's bottle from the canister under it, to the bottle's 20.7 MPa rating while the canister is at a higher pressure. It refuses a canister that is not oxygen.");

        internal static readonly Kind[] Kinds = { CouplerCross, CouplerBar, PriorityCross, PriorityBar, Splitter, SwitchConn, VentTarget, Refiller };

        /// <summary>The kind a definition belongs to, by its family mark; null for anything else.</summary>
        internal static Kind Of(CondOwner co)
        {
            if (co == null || !co.HasCond(AnyFitting)) return null;
            foreach (Kind k in Kinds) if (co.HasCond(k.Mark)) return k;
            return null;
        }

        // ---------------------------------------------------------------- condition and action names

        internal static string TapOpen(int i) { return "IsTsTapOpen" + i; }
        internal static string ValveStop(int i) { return "IsTsValve" + FittingModel.Stops[i].Key; }
        internal static string Relief(int i) { return "IsTsRelief" + FittingModel.Stops[i].Key; }
        internal static string Regulator(int i) { return "IsTsRegulator" + FittingModel.Stops[i].Key; }
        internal static string Intake(int i) { return "IsTsIntakeValve" + FittingModel.Stops[i].Key; }

        internal const string TapOpenAction = "ACTTsTapOpen", TapShutAction = "ACTTsTapShut";
        internal const string HandleAction = "ACTTsHandle";                       // + A, Shut, B
        internal const string RaiseAction = "ACTTsValveRaise", LowerAction = "ACTTsValveLower";
        internal const string ReliefFit = "ACTTsReliefFit", ReliefRemove = "ACTTsReliefRemove", VentReliefFit = "ACTTsVentReliefFit";
        internal const string RegulatorFit = "ACTTsRegulatorFit", RegulatorRemove = "ACTTsRegulatorRemove";
        internal const string IntakeFit = "ACTTsIntakeFit", IntakeRemove = "ACTTsIntakeRemove";
        internal const string RefillAction = "ACTTsRefill";
        internal const string LayoutAction = "ACTTsLPumpToggleLayout";

        internal static readonly string[] PumpForms = { "Off", "OnG", "OffLoose", "Dmg", "DmgLoose" };
        internal static readonly string[] ValveForms = { "OffLoose", "DmgLoose" };
        internal static string LPump(bool right, string form) { return Equipment.Prefix + "LPump" + (right ? "R" : "L") + form; }
        internal static string ValveDef(bool damaged) { return Equipment.Prefix + "PressureValve" + (damaged ? "DmgLoose" : "OffLoose"); }

        internal static int Made;
        private static readonly List<string> NewConds = new List<string>(), NewIas = new List<string>();

        /// <summary>Everything made, collected before any of it is added.</summary>
        internal sealed class Batch
        {
            internal readonly List<Family> Families = new List<Family>();
            internal readonly List<JsonCondOwner> ExtraCos = new List<JsonCondOwner>();
            internal readonly List<JsonItemDef> ExtraItems = new List<JsonItemDef>();
            internal readonly List<JsonInstallable> ExtraJobs = new List<JsonInstallable>();
            internal readonly Dictionary<string, JsonCond> Conds = new Dictionary<string, JsonCond>(StringComparer.Ordinal);
            internal readonly Dictionary<string, CondTrigger> Cts = new Dictionary<string, CondTrigger>(StringComparer.Ordinal);
            internal readonly Dictionary<string, JsonInteraction> Ias = new Dictionary<string, JsonInteraction>(StringComparer.Ordinal);
            internal readonly Dictionary<string, Loot> Loot = new Dictionary<string, Loot>(StringComparer.Ordinal);
            internal readonly Dictionary<string, JsonGasRespire> Respires = new Dictionary<string, JsonGasRespire>(StringComparer.Ordinal);
            internal readonly Dictionary<string, JsonPowerInfo> Power = new Dictionary<string, JsonPowerInfo>(StringComparer.Ordinal);
            internal readonly Dictionary<string, JsonLight> Lights = new Dictionary<string, JsonLight>(StringComparer.Ordinal);
            /// <summary>Control panels' settings, as the game reads them from its guipropmaps.</summary>
            internal readonly Dictionary<string, Dictionary<string, string>> Panels = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            /// <summary>Stock definitions given more actions: name to the whole new list.</summary>
            internal readonly Dictionary<string, string[]> StockActs = new Dictionary<string, string[]>(StringComparer.Ordinal);
            /// <summary>Stock tests changed to refuse something of ours: name to the new test.</summary>
            internal readonly Dictionary<string, CondTrigger> StockCts = new Dictionary<string, CondTrigger>(StringComparer.Ordinal);
            internal readonly HashSet<string> Pictures = new HashSet<string>(StringComparer.Ordinal);
        }

        // ---------------------------------------------------------------- making it

        /// <summary>
        /// Makes every fitting, the pressure valve and both hands of the L-pump into the batch, with their conditions,
        /// tests and actions, and puts the pressure valve's actions on our tanks (in their families, not yet added) and on
        /// the stock canisters and air pumps (into stockActs, or the batch). Null when all of it can be made.
        /// </summary>
        internal static string Prepare(Batch b, List<Family> tanks, Dictionary<string, string[]> stockActs)
        {
            Dictionary<string, JsonCondOwner> cos = DataHandler.dictCOs;
            Dictionary<string, JsonCond> conds = DataHandler.dictConds;
            Dictionary<string, CondTrigger> cts = DataHandler.dictCTs;
            Dictionary<string, JsonInteraction> ias = DataHandler.dictInteractions;
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            if (DataHandler.dictGasRespires == null || DataHandler.dictPowerInfo == null) return "the game's gas pump and power tables are not loaded";

            JsonCond simple, shown;
            if (!conds.TryGetValue("IsRTA", out simple) || simple == null) return "the condition IsRTA is not in the game's data";
            if (!conds.TryGetValue("IsVesselN2", out shown) || shown == null) return "the condition IsVesselN2 is not in the game's data";

            // Conditions: marks (hidden), and the states a player sees (taps, handle, valve settings).
            Hidden(b, simple, AnyFitting, "Torchship Fitting", "[us] [is] a fitting: it joins the ends on its own tiles, and nothing further.");
            Hidden(b, simple, LPumpMark, "L-Pump", "[us] [is] an L-pump, with a 300 kPa delivery ceiling of its own.");
            Hidden(b, simple, HeadTile, "Fitting Head", "A fitting head sits on this tile.");
            Hidden(b, simple, VentTile, "Vent Target", "A vent-to-space target is on this tile.");
            foreach (Kind k in Kinds) Hidden(b, simple, k.Mark, k.Figures.Called, "[us] [is] a " + k.Figures.Called.ToLowerInvariant() + ".");
            Hidden(b, simple, ValveMark, "Pressure Valve", "[us] [is] a pressure valve.");
            foreach (bool right in new[] { true, false }) Hidden(b, simple, "IsTsLPump" + (right ? "R" : "L"), "L-Pump", "[us] [is] an L-pump.");
            Shown(b, shown, HandleA, "Handle on A", "The handle is on A: the bottle on the A side feeds.", false);
            Shown(b, shown, HandleShut, "Handle on SHUT", "The handle is on SHUT: nothing feeds.", false);
            Shown(b, shown, HandleB, "Handle on B", "The handle is on B: the bottle on the B side feeds.", false);
            for (int t = 1; t <= 3; t++)
                Shown(b, shown, TapOpen(t), "Tap " + t + " Open", "Tap " + t + " is open: the bottle on that port is in the set.", true);
            for (int i = 0; i < FittingModel.Stops.Length; i++)
            {
                string label = FittingModel.Stops[i].Label;
                Shown(b, shown, ValveStop(i), "Set to " + label, "The valve's screw is on the " + label + " stop.", true);
                Shown(b, shown, Relief(i), "Relief Valve at " + label, "A pressure valve is fitted, set to " + label + ": above it the vessel bleeds into the room it stands in, or overboard from a vent target.", true);
                Shown(b, shown, Regulator(i), "Regulator Valve at " + label, "A pressure valve is fitted to the delivery, set to " + label + ": the pump stops delivering when its outlet reaches it.", true);
                Shown(b, shown, Intake(i), "Intake Valve at " + label, "A pressure valve is fitted to the intake, set to " + label + ": the pump draws only while its intake is at that or more.", true);
            }
            foreach (string c in b.Conds.Keys) if (conds.ContainsKey(c)) return "the condition " + c + " is already in the game's data";

            // Tile lists for the heads and the vent target, which share a tile with what they sit on.
            Loot obstruction;
            if (!loot.TryGetValue("TILObstruction", out obstruction) || obstruction == null || obstruction.aCOs == null) return "the tile list TILObstruction is not in the game's data";
            foreach (string l in new[] { "TILFloor", "TILWall", "TILFixture", "TILFixtureAdds", "TILWallDecoAdds", "TILItemAdds", "TILItemForbids" })
                if (!loot.ContainsKey(l)) return "the tile list " + l + " is not in the game's data";
            b.Loot["TILTsHeadAdds"] = Tiles("TILTsHeadAdds", HeadTile);
            b.Loot["TILTsHeadForbids"] = Tiles("TILTsHeadForbids", HeadTile, "IsWall");
            b.Loot["TILTsVentAdds"] = Tiles("TILTsVentAdds", VentTile);
            List<string> ventForbids = new List<string>();
            foreach (string line in obstruction.aCOs) ventForbids.Add(TankModel.Head(line));
            ventForbids.Add(VentTile);
            b.Loot["TILTsVentForbids"] = Tiles("TILTsVentForbids", ventForbids.ToArray());

            // Tests for the actions.
            List<string> reliefs = new List<string>(), regulators = new List<string>(), intakes = new List<string>();
            for (int i = 0; i < FittingModel.Stops.Length; i++) { reliefs.Add(Relief(i)); regulators.Add(Regulator(i)); intakes.Add(Intake(i)); }
            for (int t = 1; t <= 3; t++)
            {
                Ct(b, "TIsTsTapShut" + t, new[] { AnyFitting, "IsInstalled" }, new[] { TapOpen(t), "IsDamaged" });
                Ct(b, "TIsTsTapOpen" + t, new[] { TapOpen(t), "IsInstalled" }, new[] { "IsDamaged" });
            }
            Ct(b, "TIsTsHandleable", new[] { SwitchConn.Mark, "IsInstalled" }, new[] { "IsDamaged" });
            Ct(b, "TIsTsValveRaisable", new[] { ValveMark }, new[] { "IsDamaged", ValveStop(FittingModel.Stops.Length - 1) });
            Ct(b, "TIsTsValveLowerable", new[] { ValveMark }, new[] { "IsDamaged", ValveStop(0) });
            Ct(b, "TIsTsReliefFree", new[] { "IsAirtight" }, Plus(reliefs, "IsDamaged", "IsRoom", "IsHuman"));
            Ct(b, "TIsTsVentReliefFree", new[] { VentTarget.Mark, "IsInstalled" }, Plus(reliefs, "IsDamaged"));
            Ct(b, "TIsTsReliefFitted", reliefs.ToArray(), new string[0], false);
            Ct(b, "TIsTsRegulatorFree", new[] { "IsInstalled" }, Plus(regulators, "IsDamaged"));
            Ct(b, "TIsTsRegulatorFitted", regulators.ToArray(), new string[0], false);
            Ct(b, "TIsTsIntakeFree", new[] { "IsInstalled" }, Plus(intakes, "IsDamaged"));
            Ct(b, "TIsTsIntakeFitted", intakes.ToArray(), new string[0], false);
            Ct(b, "TIsTsRefillable", new[] { Refiller.Mark, "IsInstalled" }, new[] { "IsDamaged" });
            foreach (string t in b.Cts.Keys) if (cts.ContainsKey(t)) return "the test " + t + " is already in the game's data";

            // The actions: walk up to it and do it, as the tanks' actions, with nothing opened afterwards.
            JsonInteraction panel;
            if (!ias.TryGetValue("GUISensor", out panel) || panel == null) return "the action GUISensor is not in the game's data";
            for (int t = 1; t <= 3; t++)
            {
                Act(b, panel, TapOpenAction + t, "Open Tap " + t, "[us] [is] opening a tap on [them].", "Opens tap " + t + ": the bottle on that port joins the set and shares its gas with the others on open taps.", "TIsTsTapShut" + t);
                Act(b, panel, TapShutAction + t, "Shut Tap " + t, "[us] [is] shutting a tap on [them].", "Shuts tap " + t + ": the bottle on that port is out of the set.", "TIsTsTapOpen" + t);
            }
            Act(b, panel, HandleAction + "A", "Turn Handle to A", "[us] [is] turning the handle on [them].", "The bottle on the A side feeds; B is shut off.", "TIsTsHandleable");
            Act(b, panel, HandleAction + "Shut", "Turn Handle to SHUT", "[us] [is] turning the handle on [them].", "Nothing feeds: the consumer starves.", "TIsTsHandleable");
            Act(b, panel, HandleAction + "B", "Turn Handle to B", "[us] [is] turning the handle on [them].", "The bottle on the B side feeds; A is shut off.", "TIsTsHandleable");
            // The game's own mode switch turns the connector into the form for the new handle position (as the stock
            // power switches do), keeping its id and everything that persists.
            foreach (string pos in new[] { "A", "Shut", "B" }) b.Ias[HandleAction + pos].objLootModeSwitchThem = SwitchConn.Def(pos == "A" ? "" : pos);
            Act(b, panel, RaiseAction, "Raise Setting", "[us] [is] turning the screw on [them] up a stop.", "Clicks the screw up one stop: 50, 100, 150, 200, 300 kPa, 1, 5, 10, 20.7, 41.4 MPa, RATING.", "TIsTsValveRaisable");
            Act(b, panel, LowerAction, "Lower Setting", "[us] [is] turning the screw on [them] down a stop.", "Clicks the screw down one stop.", "TIsTsValveLowerable");
            Act(b, panel, ReliefFit, "Fit Pressure Valve", "[us] [is] fitting a pressure valve to [them].", "Fits the pressure valve in hand as a relief valve: above its setting this bleeds into the room, or overboard from a vent target.", "TIsTsReliefFree");
            Act(b, panel, ReliefRemove, "Remove Pressure Valve", "[us] [is] taking the pressure valve off [them].", "Takes the relief valve off, at the setting it has.", "TIsTsReliefFitted");
            Act(b, panel, VentReliefFit, "Fit Pressure Valve", "[us] [is] fitting a pressure valve to [them].", "Fits the pressure valve in hand as the room's relief valve: while no vessel stands on the vent target, air above the setting goes overboard. On RATING it stays shut, as a room has none.", "TIsTsVentReliefFree");
            Act(b, panel, RegulatorFit, "Fit Pressure Valve as Regulator", "[us] [is] fitting a pressure valve to [them].", "Fits the pressure valve in hand to the delivery: the pump stops delivering when its outlet reaches the setting. There is no alarm.", "TIsTsRegulatorFree");
            Act(b, panel, RegulatorRemove, "Remove Regulator Valve", "[us] [is] taking the pressure valve off [them].", "Takes the regulator valve off, at the setting it has.", "TIsTsRegulatorFitted");
            Act(b, panel, IntakeFit, "Fit Pressure Valve to Intake", "[us] [is] fitting a pressure valve to [them].", "Fits the pressure valve in hand to the intake: the pump draws only while its intake is at the setting or more. It senses total pressure, not oxygen.", "TIsTsIntakeFree");
            Act(b, panel, IntakeRemove, "Remove Intake Valve", "[us] [is] taking the pressure valve off [them].", "Takes the intake valve off, at the setting it has.", "TIsTsIntakeFitted");
            Act(b, panel, RefillAction, "Fill O2 Bottle", "[us] [is] filling [us-pos] suit bottle from [them].", "Tops up the worn suit's bottle from the oxygen canister under the refiller, while the canister is at a higher pressure, up to the bottle's 20.7 MPa rating.", "TIsTsRefillable");
            foreach (string ia in b.Ias.Keys) if (ias.ContainsKey(ia)) return "the action " + ia + " is already in the game's data";

            // The floor fittings, from the stock N2 canister.
            foreach (Kind k in Kinds)
            {
                string why = Floor(b, k);
                if (why != null) return why;
            }

            // The pressure valve, from the stock N2 alarm's loose forms.
            string notValve = Valve(b);
            if (notValve != null) return notValve;

            // The L-pump, from the stock air pump, in two hands.
            foreach (bool right in new[] { true, false })
            {
                string why = Pump(b, right);
                if (why != null) return why;
            }
            string notLayout = Layout(b);
            if (notLayout != null) return notLayout;

            // The hoses, from the stock N2 canister, in three lengths and six colours.
            string notHoses = HoseParts.Prepare(b);
            if (notHoses != null) return notHoses;

            // The coolers, radiators, radiator pump and evaporator, from the stock cooler, canister and air pump.
            string notCoolant = CoolantParts.Prepare(b);
            if (notCoolant != null) return notCoolant;
            // The peroxide generator, its tank and its condenser, from the stock cooler and canister.
            string notPeroxide = PeroxideParts.Prepare(b);
            if (notPeroxide != null) return notPeroxide;
            // The electrojets and their heaters, from the stock jets and Kang.
            string notElectrojets = ElectrojetParts.Prepare(b);
            if (notElectrojets != null) return notElectrojets;
            // The cooling sleeve, from the stock air pump.
            string notSleeves = SleeveParts.Prepare(b);
            if (notSleeves != null) return notSleeves;
            // The atmosphere scoop, from the stock Kang intake.
            string notScoop = ScoopParts.Prepare(b);
            if (notScoop != null) return notScoop;
            // The oxygen extractor and the gas extractor, from the stock contaminant scrubber.
            string notExtractors = ExtractorParts.Prepare(b);
            if (notExtractors != null) return notExtractors;
            // The rail reactor's four parts, from the stock fusion core and laser array.
            string notRail = RailParts.Prepare(b);
            if (notRail != null) return notRail;
            // The ring reactor's four parts, from the stock fusion core and laser array.
            string notRing = RingParts.Prepare(b);
            if (notRing != null) return notRing;
            // Its manual, from the stock fusion manual.
            string notRingManual = RingManual.Prepare(b);
            if (notRingManual != null) return notRingManual;
            // Its fuel tank, from the stock heavy water tank.
            string notDeuterium = Deuterium.Prepare(b);
            if (notDeuterium != null) return notDeuterium;
            // The nav console with several panels, from the stock nav console.
            string notConsoles = ConsoleParts.Prepare(b);
            if (notConsoles != null) return notConsoles;

            // The relief valve goes on our tanks and the stock canisters; the regulator and intake valve on air pumps.
            string[] relief = { ReliefFit, ReliefRemove };
            foreach (Family fam in tanks)
                foreach (JsonCondOwner c in fam.Cos)
                {
                    bool broken = c.aStartingConds != null && Array.Exists(c.aStartingConds, l => TankModel.Head(l) == "IsDamaged");
                    c.aInteractions = With(c.aInteractions, broken ? new[] { ReliefRemove } : relief);   // a broken vessel keeps a valve fitted, but takes no new one
                }
            foreach (string n in new List<string>(stockActs.Keys)) stockActs[n] = With(stockActs[n], relief);
            foreach (string n in new[] { "ItmCanisterN2Big", "ItmCanisterN2BigLoose", "ItmCanisterN2BigLooseEmpty" })
                if (cos.ContainsKey(n) && !stockActs.ContainsKey(n)) b.StockActs[n] = With(cos[n].aInteractions, relief);
            foreach (Designation d in TankModel.Designations)          // a valve stays on a canister that breaks: it can still be taken off
                foreach (string f in new[] { "Dmg", "DmgLoose" })
                {
                    string n = d.StockFamily + f;
                    if (cos.ContainsKey(n) && !stockActs.ContainsKey(n) && !b.StockActs.ContainsKey(n)) b.StockActs[n] = With(cos[n].aInteractions, new[] { ReliefRemove });
                }
            foreach (string n in new[] { "ItmAirPump02Off", "ItmAirPump02OnG" })
            {
                if (!cos.ContainsKey(n)) return "the stock air pump " + n + " is not in the game's data";
                b.StockActs[n] = With(cos[n].aInteractions, new[] { RegulatorFit, RegulatorRemove, IntakeFit, IntakeRemove });
            }

            // Nothing of ours may be there already.
            foreach (Family fam in b.Families)
            {
                foreach (JsonCondOwner c in fam.Cos) if (cos.ContainsKey(c.strName) || DataHandler.dictItemDefs.ContainsKey(c.strName)) return c.strName + " is already in the game's data";
                foreach (string l in fam.Loot.Keys) if (loot.ContainsKey(l) || b.Loot.ContainsKey(l)) return "the loot " + l + " is already in the game's data";
                foreach (string ia in fam.Ias.Keys) if (ias.ContainsKey(ia) || b.Ias.ContainsKey(ia)) return "the action " + ia + " is already in the game's data";
            }
            foreach (JsonCondOwner c in b.ExtraCos) if (cos.ContainsKey(c.strName) || DataHandler.dictItemDefs.ContainsKey(c.strName)) return c.strName + " is already in the game's data";
            foreach (string l in b.Loot.Keys) if (loot.ContainsKey(l)) return "the loot " + l + " is already in the game's data";
            foreach (string r in b.Respires.Keys) if (DataHandler.dictGasRespires.ContainsKey(r)) return "the gas pump " + r + " is already in the game's data";
            foreach (string p in b.Power.Keys) if (DataHandler.dictPowerInfo.ContainsKey(p)) return "the power entry " + p + " is already in the game's data";
            foreach (string l in b.Lights.Keys) if (DataHandler.dictLights.ContainsKey(l)) return "the light " + l + " is already in the game's data";
            return null;
        }

        /// <summary>Adds the batch to the game's data. Only after Prepare said yes.</summary>
        internal static void Add(Batch b)
        {
            Made = 0;
            foreach (KeyValuePair<string, JsonCond> c in b.Conds) DataHandler.dictConds[c.Key] = c.Value;
            foreach (KeyValuePair<string, CondTrigger> t in b.Cts) DataHandler.dictCTs[t.Key] = t.Value;
            foreach (KeyValuePair<string, CondTrigger> t in b.StockCts) DataHandler.dictCTs[t.Key] = t.Value;
            foreach (KeyValuePair<string, JsonInteraction> ia in b.Ias) DataHandler.dictInteractions[ia.Key] = ia.Value;
            foreach (KeyValuePair<string, Loot> l in b.Loot) DataHandler.dictLoot[l.Key] = l.Value;
            foreach (KeyValuePair<string, JsonGasRespire> r in b.Respires) DataHandler.dictGasRespires[r.Key] = r.Value;
            foreach (KeyValuePair<string, JsonPowerInfo> p in b.Power) DataHandler.dictPowerInfo[p.Key] = p.Value;
            foreach (KeyValuePair<string, JsonLight> l in b.Lights) DataHandler.dictLights[l.Key] = l.Value;
            foreach (KeyValuePair<string, Dictionary<string, string>> p in b.Panels) DataHandler.dictGUIPropMaps[p.Key] = p.Value;
            foreach (Family fam in b.Families)
            {
                foreach (JsonCondOwner c in fam.Cos) { DataHandler.dictCOs[c.strName] = c; Made++; }
                foreach (JsonItemDef i in fam.Items) DataHandler.dictItemDefs[i.strName] = i;
                foreach (JsonInstallable j in fam.Jobs) DataHandler.dictInstallables[j.strName] = j;
                foreach (KeyValuePair<string, CondTrigger> t in fam.Cts) DataHandler.dictCTs[t.Key] = t.Value;
                foreach (KeyValuePair<string, Loot> l in fam.Loot) DataHandler.dictLoot[l.Key] = l.Value;
                foreach (KeyValuePair<string, JsonInteraction> ia in fam.Ias) DataHandler.dictInteractions[ia.Key] = ia.Value;
            }
            foreach (JsonCondOwner c in b.ExtraCos) { DataHandler.dictCOs[c.strName] = c; Made++; }
            foreach (JsonItemDef i in b.ExtraItems) DataHandler.dictItemDefs[i.strName] = i;
            foreach (JsonInstallable j in b.ExtraJobs) DataHandler.dictInstallables[j.strName] = j;
            foreach (KeyValuePair<string, string[]> a in b.StockActs) DataHandler.dictCOs[a.Key].aInteractions = a.Value;
            NewConds.Clear(); NewConds.AddRange(b.Conds.Keys);
            NewIas.Clear(); NewIas.AddRange(b.Ias.Keys);
        }

        /// <summary>The text of everything added, prepared as the game prepares its own at load.</summary>
        internal static void Words()
        {
            foreach (string c in NewConds) { JsonCond jc; if (DataHandler.dictConds.TryGetValue(c, out jc)) Equipment.Words(jc); }
            foreach (string ia in NewIas) { JsonInteraction ji; if (DataHandler.dictInteractions.TryGetValue(ia, out ji)) Equipment.Words(ji); }
        }

        internal static void Hidden(Batch b, JsonCond like, string name, string friendly, string desc)
        {
            b.Conds[name] = Cond(like, name, friendly, desc, false, false);
        }
        internal static void Shown(Batch b, JsonCond like, string name, string friendly, string desc, bool persists)
        {
            b.Conds[name] = Cond(like, name, friendly, desc, persists, true);
        }
        private static JsonCond Cond(JsonCond like, string name, string friendly, string desc, bool persists, bool shown)
        {
            JsonCond c = Family.Copy(like);
            c.replacementValues = new List<TokenData>();
            c.strName = name;
            c.strNameFriendly = friendly;
            c.strDesc = desc;
            c.bPersists = persists;
            c.nDisplaySelf = shown ? like.nDisplaySelf : 0;
            c.nDisplayOther = shown ? like.nDisplayOther : 0;
            return c;
        }
        internal static Loot Tiles(string name, params string[] conds)
        {
            string[] lines = new string[conds.Length];
            for (int i = 0; i < conds.Length; i++) lines[i] = conds[i] + "=1.0x1";
            return new Loot { strName = name, strType = "condition", aCOs = lines, aLoots = new string[0] };
        }
        internal static void Ct(Batch b, string name, string[] reqs, string[] forbids, bool all = true)
        {
            b.Cts[name] = new CondTrigger { strName = name, aReqs = reqs, aForbids = forbids, bAND = all };
        }
        private static string[] Plus(List<string> list, params string[] more)
        {
            List<string> all = new List<string>(list);
            all.AddRange(more);
            return all.ToArray();
        }
        internal static void Act(Batch b, JsonInteraction panel, string name, string title, string desc, string tip, string them)
        {
            JsonInteraction mine = panel.Clone();
            mine.strName = name;
            mine.strTitle = title;
            mine.strDesc = desc;
            mine.strTooltip = tip;
            mine.aInverse = new string[0];
            mine.CTTestThem = them;
            mine.strDuty = null;
            b.Ias[name] = mine;
        }
        internal static string[] With(string[] have, string[] more)
        {
            List<string> all = new List<string>(have ?? new string[0]);
            foreach (string m in more) if (!all.Contains(m)) all.Add(m);
            return all.ToArray();
        }

        /// <summary>A form's friendly name: "Cross Coupler (Loose)".</summary>
        internal static string Called(string called, bool loose, bool damaged)
        {
            return called + (!loose && !damaged ? "" : loose && !damaged ? " (Loose)" : !loose ? " (Damaged)" : " (Damaged, Loose)");
        }

        // ---------------------------------------------------------------- the floor fittings

        private static string Floor(Batch b, Kind k)
        {
            Family fam = new Family("RTAN2", "Ts" + k.Key);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsRTA"] = k.Mark;
            fam.Marks["IsVesselN2"] = k.Mark;
            foreach (string f in Family.Forms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                string pic = k.Def(f == "" && k == SwitchConn ? "A" : f);
                string normal = k.Def(loose ? "Loosen" : "n");
                string dmgPic = k.Def(loose ? "DmgLoose" : "Dmg");
                string[] adds = null, reqs = null, forbids = null;
                if (!loose && k.Head)
                {
                    adds = new[] { "TILTsHeadAdds" };
                    reqs = TankModel.Bordered(1, 1, "TILFloor");
                    forbids = TankModel.Bordered(1, 1, "TILTsHeadForbids");
                }
                else if (!loose && k.Vent)
                {
                    adds = new[] { "TILTsVentAdds" };
                    reqs = TankModel.Bordered(1, 1, "TILFloor");
                    reqs[1] = "TILWall";                    // the wall it is set against, to the north (the top of the picture)
                    forbids = TankModel.Bordered(1, 1, "TILTsVentForbids");
                }
                JsonCondOwner co = fam.Form(f, k.W, k.H, pic, normal, dmgPic, adds, reqs, forbids);
                co.strNameFriendly = Called(k.Figures.Called, loose, damaged);
                co.strNameShort = k.Figures.Called;
                co.strDesc = k.Desc;
                co.aStartingConds = FloorStarting(co.aStartingConds, k, loose, damaged);
                co.aUpdateCommands = NoLeak(co.aUpdateCommands);
                co.mapPoints = !loose && !damaged ? (string[])k.Points.Clone() : new[] { "use,0,0" };
                List<string> acts = new List<string>(co.aInteractions);
                if (!loose && !damaged)
                {
                    for (int t = 1; t <= k.Taps; t++) { acts.Add(TapOpenAction + t); acts.Add(TapShutAction + t); }
                    if (k == Refiller) acts.Add(RefillAction);
                    if (k == SwitchConn) { acts.Add(HandleAction + "Shut"); acts.Add(HandleAction + "B"); }
                }
                if (k == VentTarget) { if (!loose && !damaged) acts.Add(VentReliefFit); acts.Add(ReliefRemove); }     // a valve stays on through damage and uninstalling
                co.aInteractions = acts.ToArray();
                if (!loose && (k.Head || k.Vent)) fam.Items[fam.Items.Count - 1].fZScale = k.Head ? 0.6f : 0.4f;
                b.Pictures.Add(pic + ".png"); b.Pictures.Add(normal + ".png");
                if (!string.IsNullOrEmpty(fam.LikeItem[f].strImgDamaged)) b.Pictures.Add(dmgPic + ".png");
            }
            why = fam.CopyJobs();
            if (why == null) why = fam.CopyDamage();
            if (why != null) return why;
            if (k == SwitchConn)
            {
                why = Handles(b, fam);
                if (why != null) return why;
            }
            b.Families.Add(fam);
            return null;
        }

        /// <summary>
        /// A floor fitting's starting conditions: the stock canister's without its gas, with our mass, price and family
        /// marks. Small fittings are not cumbersome; heads and the vent target are walked over once fitted
        /// (loose they are solid, or no crate, locker or shop shelf would take them).
        /// </summary>
        private static string[] FloorStarting(string[] stock, Kind k, bool loose, bool damaged)
        {
            List<string> mine = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string line in stock ?? new string[0])
            {
                string head = TankModel.Head(line);
                if (head == null || !seen.Add(head)) continue;
                if (head == "IsAirtight" || head == "IsGasMolChanged" || head == "StatVolume" || head == "StatRef" || head.StartsWith("StatGas", StringComparison.Ordinal)) continue;
                if (head == "IsCumbersome" && !k.Cumbersome) continue;
                if (head == "IsSolid" && !loose && (k.Head || k.Vent)) continue;
                switch (head)
                {
                    case "StatMass": mine.Add(TankModel.Line(head, k.Figures.Mass)); break;
                    case "StatBasePrice": mine.Add(TankModel.Line(head, damaged ? k.Figures.DamagedPrice : k.Figures.Price)); break;
                    case "StatInstallProgressMax":
                    case "StatUninstallProgressMax": mine.Add(TankModel.Line(head, k.Figures.Install)); break;
                    case "StatRepairProgressMax": mine.Add(TankModel.Line(head, k.Figures.Repair)); break;
                    case "StatDamageMax": mine.Add(TankModel.Line(head, k.Figures.Damage)); break;
                    default: mine.Add(line); break;
                }
            }
            mine.Add(TankModel.Line(AnyFitting, 1));
            if (k == SwitchConn && !loose && !damaged) mine.Add(TankModel.Line(HandleA, 1));
            return mine.ToArray();
        }

        /// <summary>The damaged canister leaks into its room through a "leak" point; a fitting holds no gas, so neither.</summary>
        internal static string[] NoLeak(string[] cmds)
        {
            List<string> mine = new List<string>();
            foreach (string c in cmds ?? new string[0]) if (c != null && !c.StartsWith("GasExchange", StringComparison.Ordinal)) mine.Add(c);
            return mine.ToArray();
        }

        /// <summary>
        /// The switching connector's other two handle positions: the installed form copied as SHUT and B, each with its
        /// own picture and its own copies of the installed form's jobs (uninstall, undamage).
        /// </summary>
        private static string Handles(Batch b, Family fam)
        {
            JsonCondOwner a = null;
            JsonItemDef ai = null;
            foreach (JsonCondOwner c in fam.Cos) if (c.strName == SwitchConn.Def("")) a = c;
            foreach (JsonItemDef i in fam.Items) if (i.strName == SwitchConn.Def("")) ai = i;
            if (a == null || ai == null) return "the switching connector's installed form was not made";
            a.strNameFriendly = SwitchConn.Figures.Called + " (A)";
            foreach (string pos in new[] { "Shut", "B" })
            {
                JsonCondOwner co = Family.Copy(a);
                co.strName = SwitchConn.Def(pos);
                co.strItemDef = co.strName;
                co.strPortraitImg = SwitchConn.Def(pos);
                co.strNameFriendly = SwitchConn.Figures.Called + (pos == "B" ? " (B)" : " (SHUT)");
                List<string> starting = new List<string>();
                foreach (string line in a.aStartingConds) starting.Add(TankModel.Head(line) == HandleA ? TankModel.Line(pos == "B" ? HandleB : HandleShut, 1) : line);
                co.aStartingConds = starting.ToArray();
                List<string> acts = new List<string>();
                foreach (string act in a.aInteractions) if (!act.StartsWith(HandleAction, StringComparison.Ordinal)) acts.Add(act);
                foreach (string other in new[] { "A", "Shut", "B" }) if (other != pos) acts.Add(HandleAction + other);
                co.aInteractions = acts.ToArray();
                co.mapPoints = (string[])a.mapPoints.Clone();
                b.ExtraCos.Add(co);
                JsonItemDef item = Family.Copy(ai);
                item.strName = co.strName;
                item.strImg = SwitchConn.Def(pos);
                b.ExtraItems.Add(item);
                b.Pictures.Add(item.strImg + ".png");
                foreach (JsonInstallable job in fam.Jobs)
                {
                    if (job.strActionCO != a.strName) continue;
                    JsonInstallable copy = job.Clone();
                    copy.strName = job.strName + pos;
                    copy.strActionCO = co.strName;
                    if (copy.aLootCOs != null && copy.aLootCOs.Length == 1 && copy.aLootCOs[0] == a.strName) copy.aLootCOs = new[] { co.strName };    // undamage keeps the handle where it is
                    if (DataHandler.dictInstallables.ContainsKey(copy.strName)) return "the job " + copy.strName + " is already in the game's data";
                    b.ExtraJobs.Add(copy);
                }
                b.Loot[co.strName] = new Loot { strName = co.strName, strType = "item", aCOs = new[] { co.strName + "=1.0x1" }, aLoots = new string[0] };
            }
            return null;
        }

        // ---------------------------------------------------------------- the pressure valve

        private static string Valve(Batch b)
        {
            Family fam = new Family("AlarmN2", "TsPressureValve", ValveForms);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsAlarmN2"] = ValveMark;
            foreach (string f in ValveForms)
            {
                bool damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                string pic = Equipment.Prefix + "PressureValve" + (damaged ? "Dmg" : "");
                JsonCondOwner co = fam.Form(f, 1, 1, pic, Equipment.Prefix + "PressureValven", Equipment.Prefix + "PressureValveDmg");
                co.strNameFriendly = Called(Parts.PressureValve.Called, false, damaged);
                co.strNameShort = Parts.PressureValve.Called;
                co.strDesc = "A small pressure valve with a screw that clicks between marked stops: 50, 100, 150, 200 and 300 kPa for room work, 1, 5, 10, 20.7 and 41.4 MPa for bottles, and RATING, the rating of whatever it is fitted to. "
                    + "Fitted on a canister or tank it is a relief valve: above its setting the vessel bleeds into its room, or overboard from a vent target. Fitted to a pump's delivery it is a regulator: the pump stops delivering at the setting. Fitted to a pump's intake, the pump draws only above it. It senses total pressure.";
                List<string> starting = new List<string>();
                foreach (string line in co.aStartingConds ?? new string[0])
                {
                    string head = TankModel.Head(line);
                    if (head == "IsKang" || head == "IsAlarm2" || head == "IsOff" || head == "IsSolidState" || head == "IsSignalable") continue;   // a maker's mark, an alarm's class and switches
                    if (head == "IsTechnology") { starting.Add(TankModel.Line("IsMechanical", 1)); continue; }
                    if (head == "IsCategorySensors") { starting.Add(TankModel.Line("IsCategoryLifeSupport", 1)); continue; }
                    if (head == "StatBasePrice") { starting.Add(TankModel.Line(head, damaged ? Parts.PressureValve.DamagedPrice : Parts.PressureValve.Price)); continue; }
                    starting.Add(line);
                }
                if (!damaged) starting.Add(TankModel.Line(ValveStop(FittingModel.DefaultStop), 1));
                co.aStartingConds = starting.ToArray();
                if (!damaged) co.aInteractions = With(co.aInteractions, new[] { RaiseAction, LowerAction });
                b.Pictures.Add(pic + ".png"); b.Pictures.Add(Equipment.Prefix + "PressureValven.png");
                if (!string.IsNullOrEmpty(fam.LikeItem[f].strImgDamaged)) b.Pictures.Add(Equipment.Prefix + "PressureValveDmg.png");
            }
            why = fam.CopyJobs();
            if (why == null) why = fam.CopyDamage();
            if (why != null) return why;
            // A mechanical valve is mended with small mechanical parts, not the alarm's board and electrical parts.
            if (!DataHandler.dictCTs.ContainsKey("TIsPartsMechSmall")) return "the test TIsPartsMechSmall is not in the game's data";
            foreach (JsonInstallable job in fam.Jobs)
                if (job.aInputs != null && job.aInputs.Length > 0 && job.strName.IndexOf("Repair", StringComparison.Ordinal) >= 0) job.aInputs = new[] { "TIsPartsMechSmall=1.0x1" };
            b.Families.Add(fam);
            return null;
        }

        // ---------------------------------------------------------------- the L-pump

        private static string Pump(Batch b, bool right)
        {
            string hand = right ? "R" : "L";
            Family fam = new Family("AirPump02", "TsLPump" + hand, PumpForms);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsAirPump"] = "IsTsLPump" + hand;
            JsonPowerInfo stockPower;
            JsonGasRespire stockRespire;
            if (!DataHandler.dictPowerInfo.TryGetValue("AirPump02", out stockPower) || stockPower == null) return "the stock air pump's power entry AirPump02 is not in the game's data";
            if (!DataHandler.dictGasRespires.TryGetValue("AirPump02", out stockRespire) || stockRespire == null) return "the stock air pump's gas pump AirPump02 is not in the game's data";
            string pic = Equipment.Prefix + "LPump" + hand;
            foreach (string f in PumpForms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                string picture = pic + (loose ? (damaged ? "DmgLoose" : "Loose") : (damaged ? "Dmg" : ""));
                string[] adds = loose ? FittingLayout.LPumpLooseAdds() : FittingLayout.LPumpAdds(right);
                string[] reqs = loose ? TankModel.Bordered(2, 3, "Blank") : FittingLayout.LPumpReqs(right);
                string[] forbids = loose ? FittingLayout.LPumpLooseForbids() : FittingLayout.LPumpForbids(right);
                JsonCondOwner co = fam.Form(f, 2, 3, picture, pic + (loose ? "Loosen" : "n"), pic + (loose ? "DmgLoose" : "Dmg"), adds, reqs, forbids);
                co.strNameFriendly = Called("L-Pump (" + (right ? "right" : "left") + " hand)", loose, damaged);
                co.strNameShort = "L-Pump";
                co.strDesc = "A big air pump set through an airlock wall: two intakes side by side on the suction side, the wall tile with power, one delivery. It moves four times what a turbopump does, through one wall tile, and stops delivering at 300 kPa, so it cannot fill a canister. One intake blocked halves the flow. "
                    + (right ? "The second intake is to the right of the main one; " : "The second intake is to the left of the main one; ") + "Change Layout swaps the hand while it is loose.";
                List<string> starting = new List<string>();
                foreach (string line in co.aStartingConds ?? new string[0])
                {
                    string head = TankModel.Head(line);
                    switch (head)
                    {
                        case "StatMass": starting.Add(TankModel.Line(head, Parts.LPumpMass)); break;
                        case "StatBasePrice": starting.Add(TankModel.Line(head, TankModel.Amount(line) * Parts.LPumpSizeFactor)); break;
                        case "StatInstallProgressMax":
                        case "StatUninstallProgressMax":
                        case "StatDismantleProgressMax":
                        case "StatRepairProgressMax": starting.Add(TankModel.Line(head, TankModel.Amount(line) * Parts.LPumpSizeFactor)); break;
                        default: starting.Add(line); break;
                    }
                }
                starting.Add(TankModel.Line("IsTurbo", Parts.StockPumpTurbo));        // the Sokol turbopump's multiplier
                starting.Add(TankModel.Line(LPumpMark, 1));
                if (!loose) starting.Add(TankModel.Line("IsAirPump", 1));             // the stock panel, alarms and gauges know it as an air pump
                co.aStartingConds = starting.ToArray();
                co.mapPoints = loose ? (string[])FittingLayout.LPumpLoose.Clone() : f == "OnG" ? (string[])(right ? FittingLayout.LPumpR : FittingLayout.LPumpL).Clone() : new[] { (right ? FittingLayout.LPumpR : FittingLayout.LPumpL)[0], (right ? FittingLayout.LPumpR : FittingLayout.LPumpL)[1] };
                List<string> cmds = new List<string>();
                foreach (string c in co.aUpdateCommands ?? new string[0])
                {
                    if (c != null && c.StartsWith("GasPump,", StringComparison.Ordinal)) { cmds.Add("GasPump,TsLPump1,Panel A"); cmds.Add("GasPump,TsLPump2,Panel A"); }
                    else cmds.Add(c);
                }
                co.aUpdateCommands = cmds.ToArray();
                if (co.jsonPI != null) co.jsonPI = "TsLPump" + hand;
                if (loose && !damaged) co.aInteractions = With(co.aInteractions, new[] { LayoutAction });
                if (!loose && !damaged) co.aInteractions = With(co.aInteractions, new[] { RegulatorFit, RegulatorRemove, IntakeFit, IntakeRemove });
                b.Pictures.Add(picture + ".png"); b.Pictures.Add(pic + (loose ? "Loosen" : "n") + ".png");
                if (!string.IsNullOrEmpty(fam.LikeItem[f].strImgDamaged)) b.Pictures.Add(pic + (loose ? "DmgLoose" : "Dmg") + ".png");
            }
            why = fam.CopyJobs();
            if (why == null) why = fam.CopyDamage();
            if (why == null) why = fam.CopyAction(stockPower.strIntPowerOn);
            if (why == null) why = fam.CopyAction(stockPower.strIntPowerOff);
            if (why != null) return why;

            // Its power: four times the stock pump's, as its flow; switching on and off to its own forms.
            JsonPowerInfo power = Family.Copy(stockPower);
            power.strName = "TsLPump" + hand;
            power.fAmount = Parts.PowerAmount(Parts.LPumpWatts);
            power.fOverrideAmount = Parts.PowerAmount(Parts.LPumpTurboWatts);
            power.strIntPowerOn = fam.Mine(stockPower.strIntPowerOn);
            power.strIntPowerOff = fam.Mine(stockPower.strIntPowerOff);
            b.Power[power.strName] = power;

            // Its two intakes, each half its flow, into the one delivery; the same for both hands, as the points move with the hand.
            for (int i = 1; i <= 2; i++)
            {
                string name = "TsLPump" + i;
                if (b.Respires.ContainsKey(name)) continue;
                JsonGasRespire r = Family.Copy(stockRespire);
                r.strName = name;
                r.strPtA = i == 1 ? "GasInput" : "GasInput2";
                r.fVol = (float)Parts.LPumpVolPerIntake;
                b.Respires[name] = r;
            }
            b.Families.Add(fam);
            return null;
        }

        /// <summary>Change Layout on a loose L-pump swaps its hand, as the stock slanted walls do.</summary>
        private static string Layout(Batch b)
        {
            JsonInteraction toggle, mirror;
            if (!DataHandler.dictInteractions.TryGetValue("ACTWallAeroToggleLayout", out toggle) || toggle == null) return "the action ACTWallAeroToggleLayout is not in the game's data";
            if (!DataHandler.dictInteractions.TryGetValue("ACTWallAeroMirror1x2SlantAllow", out mirror) || mirror == null) return "the action ACTWallAeroMirror1x2SlantAllow is not in the game's data";
            JsonInteraction mine = toggle.Clone();
            mine.strName = LayoutAction;
            mine.strTooltip = "Swaps the L-pump's hand: its second intake to the other side of the main one.";
            mine.aInverse = new[] { "ACTTsLPumpMirrorRAllow", "ACTTsLPumpMirrorLAllow" };
            b.Ias[LayoutAction] = mine;
            foreach (bool right in new[] { true, false })
            {
                string hand = right ? "R" : "L";
                string test = "TIsTsLPump" + hand + "Uninstalled";
                bool tested = false;
                foreach (Family fam in b.Families) if (fam.Cts.ContainsKey(test)) tested = true;
                if (!tested) return "the L-pump's test " + test + " was not made";
                JsonInteraction allow = mirror.Clone();
                allow.strName = "ACTTsLPumpMirror" + hand + "Allow";
                allow.CTTestUs = test;
                allow.objLootModeSwitch = LPump(!right, "OffLoose");
                b.Ias[allow.strName] = allow;
            }
            return null;
        }

        // ---------------------------------------------------------------- shops

        /// <summary>
        /// The fittings are sold, loose, where the stock loose O2 and N2 canisters are (so the couplers are in the first
        /// shop a player sees); the L-pump where the stock loose air pump is. Each on lines of its own. Placeholder odds.
        /// Returns how many lists.
        /// </summary>
        /// <summary>
        /// Does this list sell a working loose air pump? The stock lists that do (the supply kiosks, the Kang trader at
        /// San Diego) name ItmAirPump03OffLoose, the pump with a picture, and not ItmAirPump02OffLoose, which it is made from. Any
        /// ItmAirPump...OffLoose name counts: the L-pump is sold where the game means to sell air pumps.
        /// </summary>
        private static bool GivesPump(Dictionary<string, Loot> loot, Loot list, int depth)
        {
            foreach (string[] lines in new[] { list.aLoots, list.aCOs })
                if (lines != null)
                    foreach (string line in lines)
                        foreach (string pick in (line ?? "").Split('|'))
                        {
                            string head = TankModel.Head(pick);
                            if (head == null) continue;
                            if (head.StartsWith("ItmAirPump", StringComparison.Ordinal) && head.EndsWith("OffLoose", StringComparison.Ordinal)) return true;
                            Loot sub;
                            if (depth < 3 && loot.TryGetValue(head, out sub) && sub != null && sub != list && sub.strType == "item" && GivesPump(loot, sub, depth + 1)) return true;
                        }
            return false;
        }

        internal static int Sell()
        {
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            int sold = 0;
            string[] canisterLines = AvailabilityModel.For(Shop.Canisters, "fittings"), pumpLines = AvailabilityModel.For(Shop.AirPumps, "pump");
            foreach (KeyValuePair<string, Loot> l in loot)
            {
                if (l.Value == null || l.Key == null || !l.Key.EndsWith("Inv", StringComparison.Ordinal)) continue;
                bool cans = Equipment.Gives(loot, l.Value, "ItmRTAN2Loose", 0) || Equipment.Gives(loot, l.Value, "ItmRTAO2Loose", 0);
                bool pumps = GivesPump(loot, l.Value, 0);
                if (!cans && !pumps) continue;
                if (Equipment.Gives(loot, l.Value, CouplerCross.Def("Loose"), 3) || Equipment.Gives(loot, l.Value, LPump(true, "OffLoose"), 3)) continue;
                List<string> stock = new List<string>(l.Value.aLoots ?? new string[0]);
                if (cans) { stock.AddRange(canisterLines); stock.AddRange(HoseParts.ShopLines()); stock.AddRange(CoolantParts.ShopLines()); stock.AddRange(PeroxideParts.ShopLines()); stock.AddRange(SleeveParts.ShopLines()); }
                if (pumps) stock.AddRange(pumpLines);
                l.Value.aLoots = stock.ToArray();
                sold++;
            }
            return sold;
        }
    }
}
