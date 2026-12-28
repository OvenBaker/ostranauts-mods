using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The ring reactor's four parts, made at load with the tanks and fittings and added with them, all or nothing. The ring in
    /// its cradle is the stock fusion core's family, so the game takes it for a core: it gives it its reactor routine, its panel and
    /// its damage by the marks it carries. It has one working form where the stock core has three (off, on battery, lit): what it is
    /// doing is kept in its own settings, so nothing changes form while it starts or stops. The pump, the field bank and the metering block are the
    /// stock laser array's, without its power, wiring and switches. How they work is in Ring.cs, the sums in RingModel.cs, the names,
    /// figures and the drawing in RingName.cs.
    ///
    /// The manual. The ring has a small pocket that takes only things to read, and so has every packed section. A new ring is sold as four
    /// sections with a manual in the pocket of the first: the shop's list puts it there, and no form of the ring starts with one of its own, so none
    /// is ever made twice. What is in the four pockets goes into the ring's when it is built, and into the first section's when it is taken apart.
    /// </summary>
    internal static class RingParts
    {
        internal const string AnyPart = "IsTsRingPart";                 // every form of all four
        internal const string PumpMark = "IsTsRingPump", BankMark = "IsTsRingBank", MeterMark = "IsTsRingMeter", FootTile = "IsTsRingFoot";
        internal const string Standing = "TIsTsRingStanding", PartStanding = "TIsTsRingPartStanding";      // a fitted ring; a fitted pump, bank or metering block. Working or not
        internal const string Idle = "TIsTsRingIdle", Readable = "TIsTsRingBook", Manual = "ItmTsRingManual";
        /// <summary>The working form, the section, and the shops' lists for a new ring and for its section with the manual in it.</summary>
        internal const string Fitted = "ItmTsRingOff", Loose = "ItmTsRingLoose", NewSet = "ItmTsRingSet", Plant = "ItmTsRingPlant", WithBook = "ItmTsRingBooked";
        internal const string Power = "TsRing";
        private const string GrateAdds = "TILTsRingGrateAdds", WellAdds = "TILTsRingWellAdds", FootAdds = "TILTsRingFootAdds", PartForbids = "TILTsRingPartForbids", Socket = "TILFusionReactorCoreFixtureAdds";
        private const string Core = "IsFusionReactorCore";

        internal static int Made;

        private static readonly string[] CoreForms = { "Off", "Loose", "Dmg", "DmgLoose" };

        internal static string Prepare(FittingParts.Batch b)
        {
            Made = 0;
            Dictionary<string, JsonCond> conds = DataHandler.dictConds;
            JsonCond simple;
            if (!conds.TryGetValue("IsRTA", out simple) || simple == null) return "the condition IsRTA is not in the game's data";
            foreach (string c in new[] { Core, "IsReactorIC", "IsCheckRoom", "IsReadable", "IsReadyRecharge", "IsPowerGen" }) if (!conds.ContainsKey(c)) return "the condition " + c + " is not in the game's data";
            foreach (string t in new[] { "TILFloor", "TILObstruction", "TILFixtureAdds", "TILFloorFixtureForbids", Socket }) if (!DataHandler.dictLoot.ContainsKey(t)) return "the tile list " + t + " is not in the game's data";
            foreach (string t in new[] { Standing, PartStanding, Readable }) if (DataHandler.dictCTs.ContainsKey(t)) return "the test " + t + " is already in the game's data";

            FittingParts.Hidden(b, simple, TorchFit.RingCore, RingName.Ring, "[us] [is] a ring reactor.");
            FittingParts.Hidden(b, simple, AnyPart, RingName.Part + " Part", "[us] [is] part of a ring reactor.");
            FittingParts.Hidden(b, simple, PumpMark, RingName.Pump, "[us] [is] a ring reactor's circulation pump.");
            FittingParts.Hidden(b, simple, BankMark, RingName.Bank, "[us] [is] a ring reactor's field bank.");
            FittingParts.Hidden(b, simple, MeterMark, RingName.Meter, "[us] [is] a ring reactor's metering block.");
            FittingParts.Hidden(b, simple, FootTile, RingName.Part + " Foot", "A foot of a ring reactor's cradle stands on this tile.");
            foreach (string c in new[] { TorchFit.RingCore, AnyPart, PumpMark, BankMark, MeterMark, FootTile }) if (conds.ContainsKey(c)) return "the condition " + c + " is already in the game's data";
            if (conds.ContainsKey(Ring.AlarmMark)) return "the condition " + Ring.AlarmMark + " is already in the game's data";
            FittingParts.Hidden(b, simple, Ring.AlarmMark, "Overheating", "[us] [is] too hot.");
            FittingParts.Ct(b, Ring.Quiet, new[] { TorchFit.RingCore }, new[] { Ring.AlarmMark });
            FittingParts.Ct(b, Standing, new[] { TorchFit.RingCore, "IsInstalled" }, new string[0]);
            FittingParts.Ct(b, PartStanding, new[] { AnyPart, "IsInstalled" }, new[] { TorchFit.RingCore });
            FittingParts.Ct(b, Readable, new[] { "IsReadable" }, new[] { "IsCumbersome", "IsOversized" });
            // The grating fills its tiles and obstructs none: crew walk over it and nothing is put down on it. One tile of it is over the
            // opening in the hull and is the hull there, as the stock field coils' middle is. A foot is kept for the part that stands on it.
            b.Loot[GrateAdds] = FittingParts.Tiles(GrateAdds, "IsFixture");
            b.Loot[WellAdds] = FittingParts.Tiles(WellAdds, "IsFixture", "IsSubTile", "IsFloor", "IsFloorSealed");
            b.Loot[FootAdds] = FittingParts.Tiles(FootAdds, "IsFixture", FootTile);
            foreach (string f in new[] { PartForbids, Foot(RingLayout.Pump), Foot(RingLayout.Bank), Foot(RingLayout.Meter) }) b.Loot[f] = FittingParts.Tiles(f, "IsObstruction", "IsItemTile", "IsFloorFlex");

            string why = Whole(b);
            if (why == null) why = Piece(b, RingFigures.Pump, PumpMark, RingLayout.Pump, 2, 1, RingFigures.PumpBill,
                "A salt pump for the " + RingName.Full + ". Two of them carry the coils' heat from the refrigerators into the salt in the cradle, and one is enough to hold the ring but not to run it hard. "
                + "It stands in either aft corner of the ring, against the wall, on the cradle's foot. It blocks the way.");
            if (why == null) why = Piece(b, RingFigures.Bank, BankMark, RingLayout.Bank, 3, 1, RingFigures.BankBill,
                "A bank of capacitors and switches for the " + RingName.Full + ". Two of them raise the ring's field, and it will not start without both. "
                + "It stands on either side of the ring, forward of the cryo pumps, on the cradle's foot. It blocks the way.");
            if (why == null) why = Piece(b, RingFigures.Meter, MeterMark, RingLayout.Meter, 3, 1, RingFigures.MeterBill,
                "Chills and meters the fuel of the " + RingName.Full + ": helium-3 and liquid deuterium, two parts of deuterium to three of helium-3 by weight. "
                + "It stands forward of the ring, left of the middle, on the cradle's foot. It blocks the way.");
            return why;
        }

        // ---------------------------------------------------------------- the ring in its cradle

        private static string Whole(FittingParts.Batch b)
        {
            const int w = RingLayout.W, h = RingLayout.H;
            Family fam = new Family("FusionReactorCore01", "Ts" + RingFigures.Whole.Key, CoreForms);
            string why = fam.Read();
            if (why != null) return why;
            JsonPowerInfo power;
            if (!DataHandler.dictPowerInfo.TryGetValue(fam.Theirs + "Off", out power) || power == null) return "the stock core's power entry is not in the game's data";
            fam.Marks[Core] = TorchFit.RingCore;
            fam.Marks["IsSulaiman"] = AnyPart;

            string pic = Equipment.Prefix + RingFigures.Whole.Key;
            string[] adds = new string[w * h], reqs = TankModel.Bordered(w, h, "Blank"), forbids = TankModel.Bordered(w, h, "Blank");
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    char c = RingLayout.At(x, y);
                    int i = y * w + x, j = (y + 1) * (w + 2) + x + 1;
                    bool ours = c != '.' && c != 'u';
                    adds[i] = !ours ? "Blank" : c == '=' ? GrateAdds : c == 'w' ? WellAdds : c == 'c' ? Socket : c == '#' ? "TILFixtureAdds" : FootAdds;
                    if (ours) { reqs[j] = c == 'w' ? "Blank" : "TILFloor"; forbids[j] = c == 'w' ? "TILFloorFixtureForbids" : "TILObstruction"; }
                }
            List<string> points = new List<string> { At("use", RingLayout.Use), At("PowerSource", RingLayout.PowerIn), At("PowerOutput", RingLayout.PowerOut) };
            for (int i = 0; i < RingLayout.Plugs.Length; i++) points.Add(At(RailParts.Module(i + 1), RingLayout.Plugs[i]));

            string desc = "A fusion torch from " + RingName.Maker + " of " + RingName.Home + " on Mars: a ring of very cold coils that holds a steady burn, tilted into the deck in a steel cradle. It goes a long way on little fuel: "
                + "2.67 MN at 18,000 km/s on 320 kg of helium-3 an hour, or more thrust for more fuel, and its lever stops anywhere. Its second fuel is liquid deuterium, not heavy water. It needs two circulation pumps, two field banks, a metering block and four stock cryo pumps, "
                + "and half an hour or more to start. The coils' heat goes into the salt in the cradle, and from there into the room: give the room wall coolers and radiators to match. The five by four tiles inside the ring are the ship's own floor, free for anything. "
                + "A small pocket on the cradle holds its manual.\n\nWARNING: One tile of the grating stands over an opening in the hull and is the hull there, so uninstalling exposes ship interior to vacuum.";
            string part = "A quarter of a " + RingName.Full + " in its cradle, packed. Four of them make a ring. It has a small pocket for the manual.";
            foreach (string f in CoreForms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                PartFigures fig = loose ? RingFigures.Section : RingFigures.Whole;
                JsonCondOwner co = CoolantParts.Form(b, fam, f, loose ? 2 : w, loose ? 3 : h, pic + (loose || damaged ? f : ""), pic, loose ? null : (string[])adds.Clone(), loose ? null : (string[])reqs.Clone(), loose ? null : (string[])forbids.Clone(), true);
                if (f == "Dmg") RailParts.Cracked(b, fam.Items[fam.Items.Count - 1], pic);
                Made++;
                CoolantParts.Describe(co, fig, loose, damaged, loose ? part : desc);
                // IsOff, the stock core's mark for one that may be taken out, is taken off and put back by Ring.cs. A fitted ring is a core to the game. A section is not, or the stock core's install job, which takes any four loose
                // things with that mark, would build a Sulaiman out of them.
                co.aStartingConds = RailParts.Without(CoolantParts.Starting(co.aStartingConds, fig, 2000.0, damaged, loose ? new string[0] : new[] { Core, "IsCheckRoom" }), "IsSmall");
                co.mapPoints = loose ? new[] { "use,0,0" } : damaged ? new[] { points[0] } : points.ToArray();
                co.strContainerCT = Readable; co.nContainerWidth = 2; co.nContainerHeight = 1;
                co.aInteractions = FittingParts.With(co.aInteractions, new[] { "Inventory" });
                co.strLoot = null;
                co.aTickers = new string[0];
                if (!loose && !damaged) co.jsonPI = Power;
            }
            why = fam.CopyJobs();
            if (why == null) why = fam.CopyDamage();
            if (why == null) why = RailParts.Bill(fam, RingFigures.RingBill, 10);
            if (why != null) return why;
            // Scrapping asks the same as taking out: no field and no fire. The stock jobs for a lit core are its lit form's, which this has not got.
            FittingParts.Ct(b, Idle, new[] { "StatDismantleProgressMax", "IsOff" }, new[] { "IsInContainer" });
            foreach (JsonInstallable job in fam.Jobs) if (job.strActionCO == Fitted && job.strJobType == "dismantle") job.CTThem = Idle;

            // A new ring: four sections, the manual in the pocket of the first. The game itself puts a nested list's later things into its earlier ones.
            b.Loot[NewSet] = new Loot { strName = NewSet, strType = "item", aCOs = new string[0], aLoots = new[] { WithBook + "=1.0x1", Loose + "=1.0x" + (RingFigures.Sections - 1) } };
            b.Loot[WithBook] = new Loot { strName = WithBook, strType = "item", aCOs = new[] { Loose + "=1.0x1", Manual + "=1.0x1" }, aLoots = new string[0], bNested = true };       // the manual: RingManual.cs, in the same batch

            // And a whole plant, as its maker's kiosk sells it: that ring and what stands round it. The cryo pumps are the game's own and sold elsewhere.
            b.Loot[Plant] = new Loot { strName = Plant, strType = "item", aCOs = new string[0], aLoots = new[] { NewSet + "=1.0x1",
                "ItmTsRingPumpLoose=1.0x" + RingLayout.Pump.Places.Length, "ItmTsRingBankLoose=1.0x" + RingLayout.Bank.Places.Length, "ItmTsRingMeterLoose=1.0x1" } };

            // It draws only what Ring.cs takes, and gives what Ring.cs has it make to whatever is on its conduits, as a stock core does. The
            // figure is its generator's, in kWh a second.
            JsonPowerInfo mine = Family.Copy(power);
            mine.strName = Power;
            mine.fAmount = RingModel.GeneratorKW / 3600.0;
            mine.bAllowExtPower = true;
            mine.strIntPowerOn = mine.strIntPowerOff = mine.strUsePowerCT = null;
            mine.strRechargeCT = "TIsReadyRecharge";
            b.Power[mine.strName] = mine;
            Lamps(b, RingFigures.Whole);
            b.Families.Add(fam);
            return null;
        }

        private static string At(string name, int[] tile) { return RailParts.Point(name, RingLayout.W, RingLayout.H, tile[0], tile[1]); }

        // ---------------------------------------------------------------- the pump, the field bank and the metering block

        private static string Foot(RingLayout.Stand stand) { return "TILTsRing" + stand.Foot + "FootForbids"; }

        private static string Piece(FittingParts.Batch b, PartFigures fig, string mark, RingLayout.Stand stand, int packedW, int packedH, RailFigures.Bill bill, string desc)
        {
            Family fam = new Family("FusionLaserArray01", "Ts" + fig.Key) { Never = "Off" };
            string why = fam.Read();
            if (why != null) return why;
            fam.Marks["IsFusionLaserArray"] = mark;
            fam.Marks["IsSulaiman"] = AnyPart;
            string pic = Equipment.Prefix + fig.Key;
            int w = stand.W, h = stand.H;
            string[] forbids = TankModel.Bordered(w, h, PartForbids);
            foreach (int c in stand.FootCols) forbids[(stand.FootRow + 1) * (w + 2) + c + 1] = Foot(stand);
            foreach (string f in Family.Forms)
            {
                bool loose = f.EndsWith("Loose", StringComparison.Ordinal), damaged = f.StartsWith("Dmg", StringComparison.Ordinal);
                JsonCondOwner co = CoolantParts.Form(b, fam, f, loose ? packedW : w, loose ? packedH : h, pic + f, pic, loose ? null : TankModel.Footprint(w, h, "TILFixtureAdds"), loose ? null : TankModel.Bordered(w, h, "TILFloor"), loose ? null : (string[])forbids.Clone(), true);
                if (f == "Dmg") RailParts.Cracked(b, fam.Items[fam.Items.Count - 1], pic);
                Made++;
                CoolantParts.Describe(co, fig, loose, damaged, desc);
                // None of the array's own power, wiring, signals or warmth: the ring draws what these use.
                co.aStartingConds = RailParts.Without(CoolantParts.Starting(co.aStartingConds, fig, 1000.0, damaged, new string[0]), "IsPowered", "IsOff", "IsPowerInputIgnore", "IsSignalable", "IsNonHighlightable", "IsReadyHeat",
                    "StatHeatArea", "StatHeatVol", "StatSolidTemp", "StatFusionLaserArrayRate");
                co.mapPoints = null;
                co.mapGUIPropMaps = null;
                co.jsonPI = null;
                co.aTickers = new string[0];
                co.aUpdateCommands = Array.FindAll(co.aUpdateCommands ?? new string[0], c => c.StartsWith("Destructable,", StringComparison.Ordinal));
            }
            why = fam.CopyJobs();
            if (why == null) why = RailParts.Dismantle(fam);
            if (why == null) why = fam.CopyDamage();
            if (why == null) why = RailParts.Bill(fam, bill, 2);
            if (why != null) return why;
            Lamps(b, fig);
            b.Families.Add(fam);
            return null;
        }

        /// <summary>The two pictures laid over a part, running and at fault: put on by Ring.cs.</summary>
        private static void Lamps(FittingParts.Batch b, PartFigures fig) { b.Pictures.Add(RailParts.Lamp(fig, false) + ".png"); b.Pictures.Add(RailParts.Lamp(fig, true) + ".png"); }

        // ---------------------------------------------------------------- which side

        // The game's own way of plugging a part in names one tile beside it that has to be the reactor's. That cannot say "this tile or that
        // one", which a part that stands on either side of the ring needs, as it cannot be flipped. So these have no plug: they are refused
        // everywhere but at their places by the ring (RingLayout.Stand), facing as it faces. A part is known, and which way it is turned, by its
        // own tile lists, which the game turns with it.

        private sealed class Known { internal RingLayout.Stand Stand; internal string Mark; internal readonly bool[][] Feet = new bool[4][]; }      // which tiles may be on the foot, by quarter turns clockwise
        private static readonly Known[] Kinds = { Make(RingLayout.Pump), Make(RingLayout.Bank), Make(RingLayout.Meter) };
        private static Known Make(RingLayout.Stand s)
        {
            Known k = new Known { Stand = s, Mark = Foot(s) };
            for (int q = 0; q < 4; q++)
            {
                bool[] at = k.Feet[q] = new bool[s.W * s.H];
                foreach (int c in s.FootCols) { int x = c, y = s.FootRow; RingLayout.Turned(ref x, ref y, s.W, s.H, q); at[y * (q % 2 == 0 ? s.W : s.H) + x] = true; }
            }
            return k;
        }

        /// <summary>The kind of part held and how it is turned; false for anything else in the game.</summary>
        private static bool Recognise(Item item, out Known kind, out int quarters)
        {
            kind = null; quarters = 0;
            int w = item.nWidthInTiles, h = item.nHeightInTiles;
            if (item.aSocketForbids == null || item.aSocketForbids.Count != (w + 2) * (h + 2)) return false;
            foreach (Known k in Kinds)
                for (int q = 0; q < 4; q++)
                {
                    if (w != (q % 2 == 0 ? k.Stand.W : k.Stand.H) || h != (q % 2 == 0 ? k.Stand.H : k.Stand.W)) continue;
                    bool all = true;
                    for (int i = 0; i < w * h && all; i++) all = (item.aSocketForbids[(i / w + 1) * (w + 2) + i % w + 1].strName == k.Mark) == k.Feet[q][i];
                    if (all) { kind = k; quarters = q; return true; }
                }
            return false;
        }

        /// <summary>The ring one of whose places this is, facing the same way, or null.</summary>
        private static CondOwner RingAt(Ship ship, Vector3 middle, RingLayout.Stand stand, int quarters)
        {
            if (standing == null) standing = DataHandler.GetCondTrigger(Standing);
            List<CondOwner> at = new List<CondOwner>();
            for (int i = 0; i < stand.Places.Length; i++)
            {
                double x = stand.X(i), y = stand.Y(i);
                RingLayout.Turned(ref x, ref y, quarters);
                Vector2 centre = new Vector2((float)(middle.x - x), (float)(middle.y - y));
                at.Clear();
                ship.GetCOsAtWorldCoords1(centre, standing, false, false, at);
                foreach (CondOwner ring in at)
                {
                    if (ring == null || ring.tf == null || ((Vector2)ring.tf.position - centre).magnitude > 0.3f) continue;
                    Vector3 r = ring.tf.right;
                    double rx = 1.0, ry = 0.0;
                    RingLayout.Turned(ref rx, ref ry, quarters);
                    if (r.x * rx + r.y * ry > 0.9) return ring;
                }
            }
            return null;
        }
        private static CondTrigger standing;

        internal static void Fit(Item item, Vector3 middle, Ship ship, List<Tile> grid, ref bool result)
        {
            Known kind; int quarters;
            if (!result || item == null || ship == null || Made == 0 || !Recognise(item, out kind, out quarters)) return;
            bool stands = RingAt(ship, middle, kind.Stand, quarters) != null;
            int w = item.nWidthInTiles, h = item.nHeightInTiles;
            for (int j = 1; j <= h; j++)
                for (int k = 1; k <= w; k++)
                {
                    // Its tiles are bare deck, but for the foot, which is the ring's own fixture.
                    Tile t = ship.GetTileAtWorldCoords1(middle.x - (w / 2f - 0.5f) + (k - 1), middle.y + (h / 2f - 0.5f) - (j - 1), true);
                    bool clear = t != null && t.coProps != null && !t.coProps.HasCond("IsFixtureExt") && t.coProps.GetCondAmount("IsFixture") <= (t.coProps.HasCond(FootTile) ? 1.0 : 0.0);
                    if (stands && clear) continue;
                    result = false;
                    Hoses.Unfit(grid, j * (w + 2) + k);
                }
        }

        [HarmonyPatch(typeof(Item), "CheckFit")]
        internal static class EitherSide
        {
            private static void Postfix(Item __instance, Vector3 vCenter, Ship objShip, List<Tile> aGridSprites, ref bool __result)
            {
                try { Fit(__instance, vCenter, objShip, aGridSprites, ref __result); }
                catch (Exception e) { Report.Once("The ring reactor's parts could not be fitted to it", e); }
            }
        }

        // ---------------------------------------------------------------- the pocket

        /// <summary>
        /// Four sections become one ring, and the game carries over what is in one of them at most and destroys the rest. So what is in the
        /// pockets of all four is taken out first and put in the ring's own; what there is no room for goes on the deck. A ring
        /// just built starts cold, whatever its sections were doing when it was taken apart.
        /// </summary>
        [HarmonyPatch(typeof(CondOwner), "ModeSwitch")]
        internal static class Pockets
        {
            private static void Prefix(CondOwner __instance, CondOwner coNew, out List<CondOwner> __state)
            {
                __state = null;
                if (Made == 0 || coNew == null || __instance.aLot == null || __instance.aLot.Count == 0 || coNew.strCODef != Fitted && coNew.strCODef != "ItmTsRingDmg") return;
                try
                {
                    __state = new List<CondOwner>();
                    foreach (CondOwner section in __instance.aLot)
                    {
                        if (section == null || section.objContainer == null) continue;
                        foreach (CondOwner co in section.objContainer.GetCOs(true))
                            if (co != null && co.coStackHead == null && co.objCOParent == section) __state.Add(co);
                    }
                    foreach (CondOwner co in __state) co.RemoveFromCurrentHome();
                }
                catch (Exception e) { Report.Once("The ring reactor's pocket could not be emptied", e); }
            }
            private static void Postfix(CondOwner coNew, List<CondOwner> __state)
            {
                if (__state == null) return;
                try
                {
                    Ring.Forget(coNew);
                    foreach (CondOwner co in __state)
                    {
                        CondOwner left = coNew.AddCO(co, bEquip: false, bOverflow: true, bIgnoreLocks: true);
                        if (left != null) coNew.DropCO(left, bAllowLocked: false, objShipRef: coNew.ship);
                    }
                }
                catch (Exception e) { Report.Once("The ring reactor's pocket could not be filled", e); }
            }
        }
    }
}
