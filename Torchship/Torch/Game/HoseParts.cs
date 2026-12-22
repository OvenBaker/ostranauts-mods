using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The definitions of stage A's hoses, made at load with the fittings and added with them, all or nothing: three
    /// lengths in six colours, each its own family copied from the stock N2 canister's (so it is bought, carried,
    /// installed, uninstalled, broken and mended as a canister is), with the gas taken out. The fitted form is the
    /// hose's first end: a 1x1 head, as the splitter, that stands on free floor or on a bottle. The loose form is the
    /// coil. What a hose does, and how its path is laid, kept and drawn, is in Hoses.cs; the rules in HoseModel.cs.
    /// </summary>
    internal static class HoseParts
    {
        internal const string AnyHose = "IsTsHose";             // every form of every hose
        internal const string LaidMark = "IsTsHoseLaid";        // a fitted or damaged hose, or a hose's placeholder: it has a path
        internal const string PathStat = "StatTsHosePath";      // the path, one number (HoseModel.Encode), relative to the item's rotation
        internal const string OrderStat = "StatTsHoseOrder";    // when it was laid, for which lies on top where two cross

        internal const string EndPicture = "ItmTsHoseEnd", EndNormal = "ItmTsHoseEndn", EndDamaged = "ItmTsHoseEndDmg";
        internal const string CoilNormal = "ItmTsHoseLoosen";
        internal const string Straight = "ItmTsHoseStraight", Corner = "ItmTsHoseCorner", Stub = "ItmTsHoseStub", Band = "ItmTsHoseEndBand";
        internal const string StraightNormal = "ItmTsHoseStraightn", CornerNormal = "ItmTsHoseCornern", StubNormal = "ItmTsHoseStubn";

        internal static string Mark(HoseLength l, HoseColour c) { return AnyHose + l.Key + c.Key; }

        /// <summary>How many hose definitions were made (0: hoses are not in this game).</summary>
        internal static int Made;

        /// <summary>
        /// Makes every hose into the batch, with its conditions. Null when all of it can be made, or when hoses are left
        /// out because the game could not be patched for them (said in the log); otherwise why not.
        /// </summary>
        internal static string Prepare(FittingParts.Batch b)
        {
            Made = 0;
            if (Plugin.Log != null)
            {
                string missing = Hoses.Missing();
                if (missing != null)
                {
                    Plugin.Log.LogWarning("Torchship's hoses are left out: the game's " + missing + " could not be patched, and a hose needs it to keep its path.");
                    return null;
                }
            }
            Dictionary<string, JsonCond> conds = DataHandler.dictConds;
            JsonCond simple;
            if (!conds.TryGetValue("IsRTA", out simple) || simple == null) return "the condition IsRTA is not in the game's data";
            Cond(b, simple, AnyHose, "Hose", "[us] [is] a gas hose.", false);
            Cond(b, simple, LaidMark, "Hose Laid", "[us] [is] a hose laid along a path.", false);
            Cond(b, simple, PathStat, "Hose Path", "The path the hose is laid along.", true);
            Cond(b, simple, OrderStat, "Hose Laid Order", "When the hose was laid, among the hoses of its ship.", true);
            foreach (HoseLength l in HoseModel.Lengths)
                foreach (HoseColour c in HoseModel.Colours)
                    Cond(b, simple, Mark(l, c), c.Called + " " + l.Figures.Called, "[us] [is] a " + c.Called.ToLowerInvariant() + " " + l.Figures.Called.ToLowerInvariant() + ".", false);
            foreach (string c in b.Conds.Keys) if (conds.ContainsKey(c)) return "the condition " + c + " is already in the game's data";

            int made = 0;
            foreach (HoseLength l in HoseModel.Lengths)
                foreach (HoseColour c in HoseModel.Colours)
                {
                    string why = Make(b, l, c);
                    if (why != null) return why;
                    made += 4;
                }
            Made = made;
            return null;
        }

        private static void Cond(FittingParts.Batch b, JsonCond like, string name, string friendly, string desc, bool persists)
        {
            JsonCond c = Family.Copy(like);
            c.replacementValues = new List<TokenData>();
            c.strName = name;
            c.strNameFriendly = friendly;
            c.strDesc = desc;
            c.bPersists = persists;
            c.nDisplaySelf = 0;
            c.nDisplayOther = 0;
            c.fClampMax = 0f;           // no ceiling: a path is a number in the millions
            c.fDuration = 0f;           // never wears off
            c.bRemoveOnLoad = false;    // kept when a save loads (the path is the hose)
            b.Conds[name] = c;
        }

        private static string Called(HoseLength l, HoseColour c, string form)
        {
            string called = c.Called + " " + l.Figures.Called;
            switch (form)
            {
                case "Loose": return called + " (Coiled)";
                case "Dmg": return called + " (Damaged)";
                case "DmgLoose": return called + " (Damaged, Coiled)";
                default: return called;
            }
        }

        private static string Describe(HoseLength l, HoseColour c)
        {
            return "A " + c.Called.ToLowerInvariant() + " gas hose, " + l.Key.ToLowerInvariant() + ": it runs " + l.Min + " to " + l.Max
                + " tiles from end to end, across the floor of one room. A bottle under one end is drawn from, or filled, at the other end's tile; with a bottle under each end the two share their gas, as on a mixing coupler. Crew walk over it; nothing else can be fixed on its tiles while it is down. "
                + "To lay it, click where the first end goes, then each corner in turn, then the last end; click the last end again to finish. Click an earlier tile of the path to take it back there. "
                + "It is worked only at its ends: uninstalling it takes up the whole hose.";
        }

        private static string Make(FittingParts.Batch b, HoseLength l, HoseColour c)
        {
            Family fam = new Family("RTAN2", "TsHose" + l.Key + c.Key);
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsRTA"] = Mark(l, c);
            fam.Marks["IsVesselN2"] = Mark(l, c);
            foreach (string f in Family.Forms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                string pic = loose ? HoseModel.TintName(damaged ? "ItmTsHoseDmgLoose" : "ItmTsHoseLoose", c) : damaged ? EndDamaged : EndPicture;
                string normal = loose ? CoilNormal : EndNormal;
                string dmgPic = loose ? HoseModel.TintName("ItmTsHoseDmgLoose", c) : EndDamaged;
                string[] adds = null, reqs = null, forbids = null;
                if (!loose)
                {
                    adds = new[] { "TILTsHeadAdds" };                       // a head, as the splitter: on free floor or a bottle
                    reqs = TankModel.Bordered(1, 1, "TILFloor");
                    forbids = TankModel.Bordered(1, 1, "TILTsHeadForbids");
                }
                JsonCondOwner co = fam.Form(f, 1, 1, pic, normal, dmgPic, adds, reqs, forbids);
                co.strNameFriendly = Called(l, c, f);
                co.strNameShort = l.Figures.Called;
                co.strDesc = Describe(l, c);
                co.aStartingConds = Starting(co.aStartingConds, l, loose, damaged);
                co.aUpdateCommands = FittingParts.NoLeak(co.aUpdateCommands);
                co.mapPoints = new[] { "use,0,0" };
                if (!loose) fam.Items[fam.Items.Count - 1].fZScale = (float)HoseModel.FittingDepth;
                b.Pictures.Add(pic + ".png"); b.Pictures.Add(normal + ".png");
                if (!string.IsNullOrEmpty(fam.LikeItem[f].strImgDamaged)) b.Pictures.Add(dmgPic + ".png");
            }
            why = fam.CopyJobs();
            if (why == null) why = fam.CopyDamage();
            if (why != null) return why;
            b.Families.Add(fam);
            return null;
        }

        /// <summary>
        /// A hose's starting conditions: the stock canister's without its gas, not solid (crew walk over it), not
        /// cumbersome, with our mass, price and family marks; fitted forms marked as laid.
        /// </summary>
        private static string[] Starting(string[] stock, HoseLength l, bool loose, bool damaged)
        {
            List<string> mine = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            PartFigures fig = l.Figures;
            foreach (string line in stock ?? new string[0])
            {
                string head = TankModel.Head(line);
                if (head == null || !seen.Add(head)) continue;
                if (head == "IsAirtight" || head == "IsGasMolChanged" || head == "StatVolume" || head == "StatRef" || head.StartsWith("StatGas", StringComparison.Ordinal)) continue;
                if (head == "IsCumbersome" || head == "IsSolid") continue;
                switch (head)
                {
                    case "StatMass": mine.Add(TankModel.Line(head, fig.Mass)); break;
                    case "StatBasePrice": mine.Add(TankModel.Line(head, damaged ? fig.DamagedPrice : fig.Price)); break;
                    case "StatInstallProgressMax":
                    case "StatUninstallProgressMax": mine.Add(TankModel.Line(head, fig.Install)); break;
                    case "StatRepairProgressMax": mine.Add(TankModel.Line(head, fig.Repair)); break;
                    case "StatDamageMax": mine.Add(TankModel.Line(head, fig.Damage)); break;
                    default: mine.Add(line); break;
                }
            }
            mine.Add(TankModel.Line(AnyHose, 1));
            if (!loose) mine.Add(TankModel.Line(LaidMark, 1));
            return mine.ToArray();
        }

        /// <summary>
        /// The hoses are sold, coiled, where the fittings are (every list that sells a loose O2 or N2 canister): one line
        /// for each length, any colour. Placeholder odds. Lines for lists already given the fittings' lines.
        /// </summary>
        internal static string[] ShopLines()
        {
            if (Made == 0) return new string[0];
            List<string> lines = new List<string>();
            foreach (HoseLength l in HoseModel.Lengths)
            {
                List<string> picks = new List<string>();
                foreach (HoseColour c in HoseModel.Colours) picks.Add(HoseModel.Def(l, c, "Loose") + "=0.05x1");
                lines.Add(string.Join("|", picks.ToArray()));
            }
            return lines.ToArray();
        }
    }
}
