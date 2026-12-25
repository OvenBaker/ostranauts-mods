using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The atmosphere scoop's definitions, made at load with the tanks and fittings and added with them, all or nothing:
    /// one family copied from the stock Kang intake's five forms (running, off, loose, damaged, damaged loose), which
    /// gives it the game's own power, its on and off forms, wiring, jobs and damage. It is taken off the game's list of
    /// thruster intakes and given a 4 by 5 footprint that goes through the deck. What it does is in Scoops.cs, its sums in
    /// ScoopModel.cs.
    /// </summary>
    internal static class ScoopParts
    {
        internal const string Mark = "IsTsScoop";                   // every form
        internal const string Action = "ACTTsScoop";                // + Open, Shut
        internal const string OpenAction = Action + "Open", ShutAction = Action + "Shut";
        internal const string Off = "IsOverrideOff";                // the game's own "switched off", which cuts its power: the mouth shut by hand
        /// <summary>The tile its gas comes out on: behind its back edge, the second tile from the left, seen with the mouth at the top.</summary>
        internal const string Outlet = "TsScoopOut";
        /// <summary>Its power entry: the family's own name.</summary>
        internal const string Power = "TsScoop";
        private const string Fitted = "TIsTsScoopFitted", CanOpen = "TIsTsScoopShutByHand", CanShut = "TIsTsScoopOpen";

        internal static int Made;

        private static readonly string[] Forms = { "", "Off", "Loose", "Dmg", "DmgLoose" };

        internal static string Def(string form) { return Equipment.Prefix + ScoopModel.Part.Key + form; }
        /// <summary>The picture of a form: running "On", off plain, the rest by their form.</summary>
        internal static string Picture(string form) { return Def(form == "" ? "On" : form == "Off" ? "" : form); }

        // Where things are, from the middle of its 4 by 5 footprint, 16 to a tile, +y towards the mouth: the control box on
        // the back row, third tile from the left, with its power point; it is worked from the tile behind it; the outlet behind
        // the second tile.
        internal static readonly string[] Points = { "use,8,-48", "LOS,8,-48", "Power,8,-32", Outlet + ",-8,-48" };

        internal static string Prepare(FittingParts.Batch b)
        {
            Made = 0;
            Dictionary<string, JsonCond> conds = DataHandler.dictConds;
            JsonCond simple;
            JsonPowerInfo stockPower;
            JsonInteraction panel;
            if (!conds.TryGetValue("IsRTA", out simple) || simple == null) return "the condition IsRTA is not in the game's data";
            if (!DataHandler.dictPowerInfo.TryGetValue("RCSDistro02", out stockPower) || stockPower == null) return "the stock Kang's power entry RCSDistro02 is not in the game's data";
            if (!DataHandler.dictInteractions.TryGetValue("GUISensor", out panel) || panel == null) return "the action GUISensor is not in the game's data";
            if (!conds.ContainsKey(Off)) return "the condition " + Off + " is not in the game's data";
            foreach (string t in new[] { "TIL2DeckAdds", "TIL2DeckForbids", "TILObstruction" }) if (!DataHandler.dictLoot.ContainsKey(t)) return "the tile list " + t + " is not in the game's data";
            if (conds.ContainsKey(Mark)) return "the condition " + Mark + " is already in the game's data";
            foreach (string a in new[] { OpenAction, ShutAction }) if (DataHandler.dictInteractions.ContainsKey(a)) return "the action " + a + " is already in the game's data";
            foreach (string t in new[] { Fitted, CanOpen, CanShut }) if (DataHandler.dictCTs.ContainsKey(t)) return "the test " + t + " is already in the game's data";

            PartFigures fig = ScoopModel.Part;
            FittingParts.Hidden(b, simple, Mark, fig.Called, "[us] [is] an atmosphere scoop.");
            FittingParts.Ct(b, Fitted, new[] { Mark, "IsInstalled" }, new[] { "IsDamaged" });
            FittingParts.Ct(b, CanOpen, new[] { Mark, "IsInstalled", Off }, new[] { "IsDamaged" });
            FittingParts.Ct(b, CanShut, new[] { Mark, "IsInstalled" }, new[] { "IsDamaged", Off });
            FittingParts.Act(b, panel, OpenAction, "Open Mouth", "[us] [is] throwing the mouth lever on [them].",
                "Opens the mouth under the hull. In flight through air the scoop bottles what it can into the vessel behind its outlet; with nothing to take in, it waits on a trickle of power.", CanOpen);
            FittingParts.Act(b, panel, ShutAction, "Shut Mouth", "[us] [is] throwing the mouth lever on [them].",
                "Shuts the mouth and stops the compressor. It draws nothing.", CanShut);

            Family fam = new Family("RCSDistro02", "Ts" + fig.Key, Forms);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsKang"] = Mark;
            int w = ScoopModel.W, h = ScoopModel.H;
            foreach (string f in Forms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal), working = !loose && !damaged;
                // Through the deck, as the head of the stock 7x7 tank is: nothing under it or on it, on floor anywhere; and the
                // tile behind the control box, where it is worked, kept clear of anything in the way.
                string[] forbids = TankModel.Bordered(w, h, "TIL2DeckForbids");
                forbids[(h + 1) * (w + 2) + 3] = "TILObstruction";
                // Loose, it is packed to its lower three tiles: the lip and duct unbolted and stowed in the cowl.
                JsonCondOwner co = CoolantParts.Form(b, fam, f, w, loose ? ScoopModel.PackedH : h, Picture(f), Def(""),
                    loose ? null : TankModel.Footprint(w, h, "TIL2DeckAdds"), loose ? null : TankModel.Bordered(w, h, "TILFloor"), loose ? null : forbids);
                Made++;
                CoolantParts.Describe(co, fig, loose, damaged, "A broad duct through the deck to a 4 m2 mouth under the hull, rising into a compressor at the back. In flight through air it bottles part of the air crossing its mouth, cooled by the rest, and delivers it behind its outlet, "
                    + "the second tile from the left on its back edge: into a tank standing there, or through a coupler or hose end there. It stops at that vessel's rating. Colder air and more speed bring more; docked or hovering, nothing comes in, and it shuts its mouth by itself when ram-heated air passes 450 K. "
                    + "It draws 3.96 kW while it bottles gas, and its heat leaves with the cooling air. The mouth lever is in its menu.");
                if (f == "Off") co.strNameFriendly = fig.Called + " (Off)";
                // The Kang's mark is ours on every form (the family's own swap); it is no thruster intake to the game.
                co.aStartingConds = Array.FindAll(CoolantParts.Starting(co.aStartingConds, fig, 500.0, damaged, new string[0]),
                    l => TankModel.Head(l) != "IsRCSReg" && TankModel.Head(l) != "IsNonHighlightable");
                co.mapPoints = loose ? null : working ? Points : new[] { Points[0], Points[1] };
                List<string> acts = new List<string>(co.aInteractions ?? new string[0]);
                if (working) { acts.Add(OpenAction); acts.Add(ShutAction); }
                co.aInteractions = acts.ToArray();
                if (co.jsonPI != null) co.jsonPI = fam.Ours;
            }
            return CoolantParts.Finish(b, fam, stockPower, ScoopModel.Watts);
        }

        // ---------------------------------------------------------------- shops

        /// <summary>Where the big tanks are sold. Placeholder odds: a big, dear part, now and then.</summary>
        internal static string[] ShopLines() { return Made == 0 ? new string[0] : new[] { Def("Loose") + "=0.15x1" }; }
    }
}
