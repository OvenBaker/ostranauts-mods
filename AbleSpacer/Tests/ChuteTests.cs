using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using AbleSpacer;
using HarmonyLib;
using Ostranauts.Core.Models;
using Ostranauts.Trading;
using UnityEngine;

// Able Spacer 0.11.25: the garbage chute, checked by the lamps' program (LampTests.cs) when it is run with "chute" after the
// data folder, so that the two halves can run at the same time.
//   C1 What is made, and that nothing of the game's own is changed but the traders' stock lists.
//   C2 Nothing takes it for storage.
//   C3 Where it fits, in all four rotations, and that the lever looks at the squares the fitting rule looks at.
//   C4 The lever: the action, quest items, what a dump says.
//   C5 The lever's hooks, by the real Harmony on the game's routines. Real: CondOwner.GetPos, HasCond, RemoveFromCurrentHome,
//      Container.RemoveCO, InsertUndamage, TileUtils.CTShipTile's test. Stood in for: the ship's tiles, rooms and dock,
//      the log, destruction (noted), and the bodies of Interaction.ApplyEffects and RadialContextMenuObject.ProcessInteraction.
internal static partial class LampTests
{
    private const string Bin2 = "ItmStorageBin2x101";

    private static void ChuteData(string root)
    {
        Load(root);
        var cos = DataHandler.dictCOs; var items = DataHandler.dictItemDefs; var cts = DataHandler.dictCTs; var loot = DataHandler.dictLoot; var jobs = DataHandler.dictInstallables; var ias = DataHandler.dictInteractions;
        Dictionary<string, string> before = Snap();
        string[] storage = { "TIsInstalledContainer", "TIsStorageBinInstalled", "TIsStorageFurnitureLoose", "TIsHaulDestContainerOK", "TIsShipPartCleaningTargetList", "TIsFoodContainer", "TIsToilet" };
        var took = storage.ToDictionary(t => t, t => Accepted(t));

        Console.WriteLine("C1. The garbage chute");
        string why = Chute.Make(true);
        Check("the mod makes the chute from the stock data", why == null, why);
        if (why != null) return;
        Dictionary<string, string> after = Snap();
        var changed = before.Where(kv => !after.ContainsKey(kv.Key) || after[kv.Key] != kv.Value).Select(kv => kv.Key).ToList();
        Check("of the game's " + before.Count + " records only the " + Chute.Sold + " traders' lists that sell the bin are changed", changed.Count == Chute.Sold && Chute.Sold > 0 && changed.All(k => k.StartsWith("loot ") && k.EndsWith("Inv")), Join(changed));
        foreach (string f in Refit.Forms)
        {
            JsonCondOwner mine = cos[Chute.Name + f], bin = cos[Bin2 + f];
            JsonItemDef it = items[mine.strItemDef], bit = items[bin.strItemDef];
            var want = new HashSet<string>(Conds(bin).Select(c => c.Split('=')[0]).Except(Chute.NotStorage).Except(new[] { "IsStorageBin2x1" }).Concat(new[] { Chute.Mark, Chute.NoDrop }));
            Check(Chute.Name + f + ": the bin's conditions less its storage marks, plus IsAsRubbishChute and IsNotValidDrop", want.SetEquals(Conds(mine).Select(c => c.Split('=')[0])), Join(Conds(mine)));
            Check(Chute.Name + f + ": 24 kg, " + Amount(mine, "StatBasePrice") + ", three squares by three, any solid thing", Amount(mine, "StatMass") == 24 && Amount(mine, "StatBasePrice") == (f.StartsWith("Dmg") ? 257 : 1150)
                && mine.nContainerWidth == 3 && mine.nContainerHeight == 3 && mine.strContainerCT == "TIsFitContainerSolid");
            Check(Chute.Name + f + ": called " + mine.strNameFriendly, mine.strNameFriendly == bin.strNameFriendly.Replace("Bulkhead Bin 2x", "Garbage Chute") && mine.strNameFriendly.StartsWith("Garbage Chute"));
            Check(Chute.Name + f + ": the bin's footprint and draw order", it.nCols == bit.nCols && it.fZScale == bit.fZScale && it.aSocketAdds.SequenceEqual(bit.aSocketAdds) && it.aSocketReqs.SequenceEqual(bit.aSocketReqs));
            Check(Chute.Name + f + (f == "" ? ": can be told to dump, and opened" : ": cannot be told to dump"), mine.aInteractions.Contains(Chute.DumpIa) == (f == "") && bin.aInteractions.All(mine.aInteractions.Contains));
        }
        var theirs = jobs.Values.Where(j => j.strActionCO != null && j.strActionCO.StartsWith(Bin2, StringComparison.Ordinal)).ToList();
        var ours = jobs.Values.Where(j => j.strActionCO != null && j.strActionCO.StartsWith(Chute.Name, StringComparison.Ordinal)).ToList();
        Check("as many jobs as the bin has (" + theirs.Count + ")", ours.Count == theirs.Count && ours.Count == Chute.Jobs && ours.Count == 10, ours.Count.ToString());
        foreach (JsonInstallable j in ours)
        {
            var names = new[] { j.CTUs, j.CTAllowUs, j.CTThem }.Where(t => t != null).Concat((j.aInputs ?? new string[0]).Select(x => x.Split('=')[0])).ToList();
            Check(j.strName + ": its tests exist, and what it gives is ours or parts", names.All(cts.ContainsKey) && !(j.aLootCOs ?? new string[0]).Concat(new[] { j.strStartInstall }).Any(n => n != null && n.StartsWith(Bin2, StringComparison.Ordinal)), Join(names.Where(n => !cts.ContainsKey(n))));
        }
        JsonInstallable fit = jobs["AsRubbishChute01Install"];
        Check("installing it uses a loose chute, never a loose bin", (fit.aInputs ?? new string[0]).Concat(new[] { fit.CTThem }).Where(t => t != null && t.Contains("AsRubbishChute")).All(t => Accepts(t.Split('=')[0], Chute.Name + "Loose") && !Accepts(t.Split('=')[0], Bin2 + "Loose"))
            && (fit.aInputs ?? new string[0]).Concat(new[] { fit.CTThem }).Any(t => t != null && t.Contains("AsRubbishChute")));
        Check("worn out, it turns into its own damaged form", cos[Chute.Name].aUpdateCommands.Any(c => c.Contains("ACTAsRubbishChute01Damage")) && loot.ContainsKey("ACTAsRubbishChute01Damage") && loot.ContainsKey("ItmAsRubbishChute01Damage")
            && loot["ItmAsRubbishChute01Damage"].aCOs.Any(c => c.StartsWith("ItmAsRubbishChute01Dmg=")));
        string images = Environment.GetEnvironmentVariable("IMAGES") ?? Path.Combine(Path.GetDirectoryName(root.TrimEnd('/')), "images");
        foreach (string f in new[] { "", "n", "Dmg", "Dmgn", "Loose", "Loosen", "DmgLoose", "DmgLoosen" })
        {
            byte[] png = Built(Chute.Name + f + ".png");
            int[] size = png != null ? PngSize(png) : new[] { 0, 0 };
            Check(Chute.Name + f + ".png is built in, 32 x " + (f.Contains("Loose") ? 16 : 32), size[0] == 32 && size[1] == (f.Contains("Loose") ? 16 : 32), size[0] + " x " + size[1]);
        }
        Check("every picture a form asks for is one of those", Refit.Forms.SelectMany(f => new[] { items[Chute.Name + f].strImg, items[Chute.Name + f].strImgNorm, items[Chute.Name + f].strImgDamaged, cos[Chute.Name + f].strPortraitImg }).Where(p => !string.IsNullOrEmpty(p)).All(p => Built(p + ".png") != null));

        Console.WriteLine("C2. Nothing takes it for storage");
        foreach (string t in storage)
            Check(t + ": takes what it took, and no chute", Join(Accepted(t).Where(n => !n.StartsWith(Chute.Name))) == Join(took[t]) && !Refit.Forms.Any(f => Accepts(t, Chute.Name + f)));
        Check("nor do the outfit rules (not a locker)", !Refit.Forms.Any(f => Stowage.IsLockerDef(Chute.Name + f)));

        Console.WriteLine("C3. Where it fits");
        foreach (string f in new[] { "", "Dmg" })
        {
            JsonItemDef it = items[Chute.Name + f];
            List<string> reqs = it.aSocketReqs.ToList(), forbids = it.aSocketForbids.ToList(), binForbids = items[Bin2 + f].aSocketForbids.ToList();
            var outs = Chute.OutPoints.Select(p => cos[Chute.Name + f].mapPoints.First(m => m.StartsWith(p + ",")).Split(',')).Select(p => new[] { double.Parse(p[1]) / 16.0, double.Parse(p[2]) / 16.0 }).ToList();
            double dx = 0, dy = 1;                       // which way is out, as fitted
            for (int turn = 0; turn < 4; turn++)
            {
                Func<double, double, bool, string[]> hull = (x, y, floorBeyond) =>
                {
                    double depth = x * dx + y * dy;       // 1.5 beyond the wall, 0.5 the wall, below that the room
                    return depth > 1 ? (floorBeyond ? new[] { "IsFloor", "IsFloorSealed" } : new string[0]) : depth > 0 ? new[] { "IsWall", "IsObstruction" } : new[] { "IsFloor", "IsFloorSealed" };
                };
                string at = Chute.Name + f + " turned " + turn * 90 + " degrees";
                Check(at + ": fits a wall with nothing beyond", Fits(reqs, forbids, (x, y) => hull(x, y, false)));
                Check(at + ": not an inside wall (floor beyond), where the bin fits", !Fits(reqs, forbids, (x, y) => hull(x, y, true)) && Fits(reqs, binForbids, (x, y) => hull(x, y, true)));
                foreach (string part in new[] { "IsWall", "IsFixture", "IsObstruction", "IsPortal" })
                    Check(at + ": not with " + part + " beyond one half of it", !Fits(reqs, forbids, (x, y) => x * dx + y * dy > 1 && x * dy - y * dx > 0 && Math.Abs(x * dy - y * dx) < 1 ? new[] { part } : hull(x, y, false)));
                var barred = Enumerable.Range(0, 16).Where(i => forbids[i] == Chute.OuterForbids).Select(i => (i % 4 - 1.5) + "/" + (1.5 - i / 4)).OrderBy(x => x).ToList();
                Check(at + ": the lever looks at the very squares that must be clear", barred.SequenceEqual(outs.Select(o => o[0] + "/" + o[1]).OrderBy(x => x)), Join(barred));
                reqs = TileUtils.RotateTilesCW(reqs, 4); forbids = TileUtils.RotateTilesCW(forbids, 4); binForbids = TileUtils.RotateTilesCW(binForbids, 4);
                foreach (double[] o in outs) { double x = o[0]; o[0] = o[1]; o[1] = -x; }
                double d = dx; dx = dy; dy = -d;
            }
        }
        Check("loose, it lies anywhere a loose bin does", new[] { "Loose", "DmgLoose" }.All(f => items[Chute.Name + f].aSocketForbids.SequenceEqual(items[Bin2 + f].aSocketForbids)));

        Console.WriteLine("C4. The lever");
        JsonInteraction dump = ias[Chute.DumpIa], pry = ias["ACTPryOpen"];
        Check("Dump: Operate duty, at the use point, people only, five seconds, worked on a fitted, undamaged chute only", dump.strDuty == "Operate" && dump.strTargetPoint == "use" && dump.fTargetPointRange == 1 && dump.bHumanOnly && Math.Abs(dump.fDuration * 3600 - 5) < 0.01
            && dump.CTTestThem == Chute.Ready && Accepts(Chute.Ready, Chute.Name) && Refit.Forms.Skip(1).All(f => !Accepts(Chute.Ready, Chute.Name + f)) && !Accepts(Chute.Ready, Bin2));
        Check("... no tool, no follow-up action, never a habit, and prying is as it was", dump.aLootItms == null && dump.aInverse == null && dump.bNoRemember && pry.aInverse != null && pry.aLootItms != null && pry.strTitle == "Pry");
        Check("nothing in the game's data starts it by itself", !before.Any(kv => kv.Value.Contains(Chute.DumpIa)) && !loot.Values.Any(l => (l.aCOs ?? new string[0]).Concat(l.aLoots ?? new string[0]).Any(x => x.Contains(Chute.DumpIa))));
        Func<string, bool> quest = n => Chute.Quest(n, n, Conds(cos[n]).Select(c => c.Split('=')[0]));
        var kept = cos.Keys.Where(k => Accepts("TIsFitContainerSolid", k) && quest(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
        foreach (string q in new[] { "Plot_Whodunnit_VictimDNA", "ItmDocumentWhodunnit01", "Videotape", "ItmDocument01_PLOT_Ceres_Ben_Notebook", "ItmCrate02_PLOT_Ceres_Brain_Case" }.Where(cos.ContainsKey)) Check("quest item stays: " + q, quest(q));
        var rubbish = cos.Keys.Where(k => (Has(cos[k], "IsTrash") || Has(cos[k], "IsCategoryTrash") || Has(cos[k], "IsIceTrash")) && Accepts("TIsFitContainerSolid", k)).ToList();
        Check("of the " + rubbish.Count + " kinds of rubbish that fit, only quest items stay: " + Join(rubbish.Where(quest)), rubbish.Count > 5 && rubbish.Where(quest).All(k => k.StartsWith("Plot_")) && rubbish.Contains("ItmDocumentMeatPackaging"));
        Check("what stays, of everything that fits: " + Join(kept), kept.Count > 0 && kept.Count < 20);
        Func<string, string> listed = s =>
        {
            var names = new List<string>(); var count = new Dictionary<string, int>();
            foreach (string p in s.Split(',')) { names.Add(p.Split(':')[0]); count[p.Split(':')[0]] = int.Parse(p.Split(':')[1]); }
            return Chute.Listed(names, count);
        };
        Check("what went is said plainly", listed("Gangue:1") == "Gangue" && listed("Gangue:3,Trash:1") == "3 Gangue and Trash" && listed("A:1,B:2,C:1,D:1,E:1") == "A, 2 B, C, D and E" && listed("A:1,B:2,C:1,D:1,E:1,F:4") == "A, 2 B, C, D and 5 other things",
            listed("A:1,B:2,C:1,D:1,E:1,F:4"));
        Check("the share of the room's air", Math.Abs(Chute.Share(0.2, 40) - 0.005) < 1e-9 && Chute.Share(0, 40) == 0 && Chute.Share(0.2, 0) == 0 && Chute.Share(0.2, 1e99) == 0 && Chute.Share(2, 1) == 1);

        Load(root);
        Check("with ChutesSold off it is made and sold nowhere", Chute.Make(false) == null && !DataHandler.dictLoot.Any(l => l.Key.EndsWith("Inv") && (l.Value.aLoots ?? new string[0]).Any(x => x.Contains(Chute.Name))));
    }

    /// <summary>The game's placement rule (Item.CheckFit) for a grid of sixteen squares round the fitting's middle: all a square's demands met, nothing it forbids there.</summary>
    private static bool Fits(List<string> reqs, List<string> forbids, Func<double, double, string[]> world)
    {
        for (int i = 0; i < 16; i++)
        {
            string[] there = world(i % 4 - 1.5, 1.5 - i / 4);
            Func<string, IEnumerable<string>> names = l => DataHandler.dictLoot[l].aCOs == null ? new string[0] : DataHandler.dictLoot[l].aCOs.Select(c => c.Split('=')[0]);
            if (reqs[i] != "Blank" && !names(reqs[i]).All(there.Contains)) return false;
            if (forbids[i] != "Blank" && names(forbids[i]).Any(there.Contains)) return false;
        }
        return true;
    }

    // ---- the lever, on stand-in objects ----
    private static bool station, isStation, atmo;
    private static readonly Dictionary<string, Tile> tiles = new Dictionary<string, Tile>();
    private static readonly List<string> Said = new List<string>(), Destroyed = new List<string>(), Vented = new List<string>(), Ran = new List<string>();
    private static Room room;
    private static float turned;

    private static class ChuteStubs
    {
        internal static bool Docked(ref bool __result) { __result = station; return false; }
        internal static bool IsStation(ref bool __result) { __result = isStation; return false; }
        internal static bool InAtmo(ref bool __result) { __result = atmo; return false; }
        internal static bool TileAt(float __0, float __1, ref Tile __result) { tiles.TryGetValue(Math.Round(__0, 3) + "/" + Math.Round(__1, 3), out __result); return false; }
        internal static bool RoomAt(ref Room __result) { __result = room; return false; }
        internal static bool Log(CondOwner __instance, string __0, string __1) { Said.Add(__1 + ": " + __0); return false; }
        internal static bool Destroy(CondOwner __0) { Destroyed.Add(__0.strCODef + (__0.objCOParent == null ? "" : " still inside")); return false; }
        internal static bool Mass(ref double __result) { __result = 48.0; return false; }
        internal static bool RemoveGas(double __0, ref double __result) { Vented.Add(__0.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)); __result = __0; return false; }
        internal static bool Order(Interaction __0, bool __runOriginal) { if (__runOriginal) Ran.Add(__0.strName); return false; }
        internal static bool Skip() { return false; }
    }

    private delegate void TurnFn(IntPtr self, IntPtr ret);
    private static readonly TurnFn Turn = (self, ret) => Marshal.Copy(new[] { 0f, 0f, (float)Math.Sin(turned / 2), (float)Math.Cos(turned / 2) }, 0, ret, 4);
    private delegate void PartFn(IntPtr self, IntPtr type, IntPtr ret);
    private static readonly PartFn NoPart = (self, type, ret) => { };

    private static Container Inside(CondOwner of, params CondOwner[] things)
    {
        Container c = Alive<Container>();
        TrackingCollection<CondOwner> held = new TrackingCollection<CondOwner>();
        Set(c, "aCOs", held); Set(c, "co", of); Set(c, "gridLayout", new Ostranauts.Inventory.GridLayout(3, 3));
        of.objContainer = c;
        foreach (CondOwner t in things) { held.Add(t); Set(t, "_objCOParent", of); Give(t, "IsInContainer", 1.0); }
        Set(of, "_hasSubCOs", things.Length > 0);
        return c;
    }

    private static void ChuteHooks()
    {
        Console.WriteLine("C5. The lever: the real Harmony on the game's real routines");
        Engine();
        mono_add_internal_call("UnityEngine.Transform::get_rotation_Injected", Marshal.GetFunctionPointerForDelegate(Turn));
        mono_add_internal_call("UnityEngine.Component::GetComponentFastPath_Injected", Marshal.GetFunctionPointerForDelegate(NoPart));
        Harmony mod = new Harmony("test.chute"), stubs = new Harmony("test.chute.stubs");
        foreach (Type t in new[] { typeof(ChuteOrdered), typeof(ChuteDumped), typeof(ChuteNotMended) })
        {
            string why = null;
            try { mod.CreateClassProcessor(t).Patch(); } catch (Exception e) { why = e.Message; }
            Check("Harmony fits " + t.Name + " to the game's routine", why == null, why);
        }
        Action<MethodBase, string> stub = (m, name) =>
        {
            if (m == null) throw new Exception("the game has no such routine for " + name);
            stubs.Patch(m, new HarmonyMethod(typeof(ChuteStubs).GetMethod(name, Any)) { priority = Priority.Last });
        };
        stub(AccessTools.Method(typeof(Ship), "IsDockedWithAStation"), "Docked");
        stub(AccessTools.Method(typeof(Ship), "IsStation"), "IsStation");
        stub(AccessTools.PropertyGetter(typeof(Ship), "InAtmo"), "InAtmo");
        stub(AccessTools.Method(typeof(Ship), "GetTileAtWorldCoords1"), "TileAt");
        stub(AccessTools.Method(typeof(Ship), "GetRoomAtWorldCoords1", new[] { typeof(Vector2), typeof(bool) }), "RoomAt");
        stub(AccessTools.Method(typeof(CondOwner), "LogMessage"), "Log");
        stub(AccessTools.Method(typeof(CrewSim), "ScheduleCODestruction"), "Destroy");
        stub(AccessTools.PropertyGetter(typeof(GasContainer), "Mass"), "Mass");
        stub(AccessTools.Method(typeof(GasContainer), "RemoveGasMass"), "RemoveGas");
        stub(AccessTools.Method(typeof(Container), "Redraw", new Type[0]), "Skip");
        stub(AccessTools.Method(typeof(Ostranauts.Inventory.GUIInventory), "RemoveAndDestroy"), "Skip");
        stub(AccessTools.Method(typeof(Transform), "SetParent", new[] { typeof(Transform) }), "Skip");
        stub(AccessTools.PropertySetter(typeof(Transform), "position"), "Skip");
        stub(AccessTools.Method(typeof(Ship), "RemoveCO"), "Skip");
        stub(AccessTools.Method(typeof(CondOwner), "ZeroCondAmount", new[] { typeof(string) }), "Skip");
        stub(AccessTools.Method(typeof(CondOwner), "ValidateParent"), "Skip");
        stub(AccessTools.Method(typeof(CondOwner), "AddMass"), "Skip");
        stub(AccessTools.Method(typeof(CondOwner), "UpdateAppearance"), "Skip");
        stub(AccessTools.Method(typeof(RadialContextMenuObject), "ProcessInteraction", new[] { typeof(Interaction) }), "Order");
        stub(AccessTools.Method(typeof(Interaction), "ApplyEffects"), "Skip");

        CrewSim.objInstance = Alive<CrewSim>();
        CrewSim.inventoryGUI = Alive<Ostranauts.Inventory.GUIInventory>();
        Plugin.ChuteAirPerDump = Plugin.ShoulderLampReach.ConfigFile.Bind("Furniture", "ChuteAirPerDump", 0.2f);
        Ship ship = (Ship)FormatterServices.GetUninitializedObject(typeof(Ship));
        CondOwner who = Alive<CondOwner>();
        who.strName = who.strNameFriendly = "Skylar"; Set(who, "_strID", "skylar"); who.mapConds = new Dictionary<string, Condition>();
        DataHandler.mapCOs[who.strID] = who;
        CondOwner air = Alive<CondOwner>();
        air.strName = "Compartment"; air.mapConds = new Dictionary<string, Condition>(); Give(air, "StatVolume", 40.0);
        Set(air, "_gasContainerComponentReference", Alive<GasContainer>());
        Func<Room> fresh = () => { Room r = (Room)FormatterServices.GetUninitializedObject(typeof(Room)); Set(r, "coRoom", air); return r; };

        Func<string, CondOwner[], CondOwner> hang = (form, things) =>
        {
            CondOwner c = Thing(Chute.Name + form);
            c.ship = ship;
            c.mapPoints = DataHandler.dictCOs[c.strCODef].mapPoints.Select(p => p.Split(',')).ToDictionary(p => p[0], p => new Vector2(float.Parse(p[1]), float.Parse(p[2])));
            Inside(c, things);
            return c;
        };
        Func<string[], Tile> square = conds =>
        {
            Tile t = Alive<Tile>(); CondOwner p = Alive<CondOwner>();
            p.mapConds = new Dictionary<string, Condition>();
            foreach (string c in conds) Give(p, c, 1.0);
            Set(t, "_coProps", p);
            return t;
        };
        Action reset = () => { station = isStation = atmo = false; tiles.Clear(); Said.Clear(); Destroyed.Clear(); Vented.Clear(); Ran.Clear(); room = fresh(); turned = 0; };
        MethodInfo process = AccessTools.Method(typeof(RadialContextMenuObject), "ProcessInteraction", new[] { typeof(Interaction) }), effects = AccessTools.Method(typeof(Interaction), "ApplyEffects");
        Func<string, CondOwner, Interaction> act = (name, on) => { Interaction ia = (Interaction)FormatterServices.GetUninitializedObject(typeof(Interaction)); ia.strName = name; ia.objUs = who; ia.objThem = on; return ia; };
        Action<CondOwner> order = c => process.Invoke(null, new object[] { act(Chute.DumpIa, c) });
        Action<CondOwner, bool> pull = (c, cancelled) => effects.Invoke(act(Chute.DumpIa, c), effects.GetParameters().Select(p => p.ParameterType == typeof(bool) ? (object)(p.Name == "isCancelIa" && cancelled) : p.HasDefaultValue ? p.DefaultValue : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray());
        string junkName = DataHandler.dictCOs.Keys.First(k => Has(DataHandler.dictCOs[k], "IsTrash") && !Chute.Quest(k, k, Conds(DataHandler.dictCOs[k]).Select(c => c.Split('=')[0])) && Accepts("TIsFitContainerSolid", k));
        Func<CondOwner> junk = () => { CondOwner j = Thing(junkName); j.strNameShort = "Trash"; return j; };
        Func<CondOwner> clue = () => { CondOwner j = Thing("Plot_Whodunnit_VictimDNA"); j.strNameShort = "Samples"; return j; };

        reset();
        CondOwner chute = hang("", new[] { junk(), junk() });
        order(chute);
        Check("in space, with rubbish in it: the order is given", Ran.SequenceEqual(new[] { Chute.DumpIa }) && Said.Count == 0, Join(Said));
        pull(chute, true);
        Check("the lever let go before the end: nothing goes", Destroyed.Count == 0 && chute.objContainer.ContainedCOs.Count == 2);
        pull(chute, false);
        Check("pulled: both things are taken out, then destroyed", Destroyed.SequenceEqual(new[] { junkName, junkName }) && chute.objContainer.ContainedCOs.Count == 0, Join(Destroyed) + chute.objContainer.ContainedCOs.Count);
        Check("... with 0.2 of the room's 40 cubic metres: 0.24 of its 48 kg of air", Vented.SequenceEqual(new[] { "0.240" }), Join(Vented));
        Check("... and one line says so", Said.SequenceEqual(new[] { "Neutral: Skylar dumped 2 Trash into space." }), Join(Said));
        pull(chute, false);
        Check("pulled again: empty, nothing vented", Destroyed.Count == 2 && Vented.Count == 1 && Said.Last() == "Bad: Cannot dump: the chute is empty.", Join(Said));

        Action<string, CondOwner, Action, string> refuses = (name, c, set, reason) =>
        {
            reset(); set();
            order(c);
            bool asked = Ran.Count == 0 && Said.SequenceEqual(new[] { "Bad: Cannot dump: " + reason });
            string said = Join(Said);
            pull(c, false);
            Check("refused, when told to and at the lever: " + name, asked && Said.Count == 2 && Said[1] == Said[0] && Destroyed.Count == 0 && Vented.Count == 0, said + Join(Said) + Join(Destroyed));
        };
        refuses("empty", hang("", new CondOwner[0]), () => { }, "the chute is empty.");
        refuses("docked with a station", hang("", new[] { junk() }), () => station = true, "not while docked with a station.");
        refuses("aboard a station", hang("", new[] { junk() }), () => isStation = true, "not while docked with a station.");
        refuses("in an atmosphere", hang("", new[] { junk() }), () => atmo = true, "not in an atmosphere.");
        refuses("damaged", hang("Dmg", new[] { junk() }), () => { }, "the chute is damaged.");
        refuses("only a quest item in it", hang("", new[] { clue() }), () => { }, "there is nothing in the chute to throw away: Samples may still matter to somebody.");
        string[] squares = { "-0.5/1.5", "0.5/1.5", "1.5/0.5", "1.5/-0.5", "0.5/-1.5", "-0.5/-1.5", "-1.5/-0.5", "-1.5/0.5" };
        for (int turn = 0; turn < 4; turn++)
            for (int half = 0; half < 2; half++)
            {
                int t = turn, h = half;
                refuses("floor built beyond " + (h == 0 ? "one" : "the other") + " half, turned " + t * 90 + " degrees", hang("", new[] { junk() }), () => { turned = (float)(-t * Math.PI / 2); tiles[squares[t * 2 + h]] = square(new[] { "IsFloor", "IsFloorSealed" }); }, "the far side of the wall is not open to space.");
            }
        reset();
        chute = hang("", new[] { junk() });
        tiles["-0.5/1.5"] = square(new string[0]); tiles["0.5/1.5"] = square(new[] { "IsFloor", "IsEVATile" });
        tiles["-0.5/-0.5"] = square(new[] { "IsFloor" });
        order(chute);
        Check("bare squares and squares marked as outside are open; floor elsewhere is no matter (docked to a derelict, say)", Ran.Count == 1 && Said.Count == 0, Join(Said));

        reset();
        CondOwner bag = Thing("ItmBackpack01"), plain = Thing("ItmBackpack01"), stack = junk();
        bag.strNameShort = plain.strNameShort = "Pack";
        Inside(bag, junk(), clue()); Inside(plain, junk());
        CondOwner second = junk(); second.coStackHead = stack; Set(second, "_objCOParent", stack); stack.aStack.Add(second);
        chute = hang("", new[] { clue(), bag, plain, stack });
        pull(chute, false);
        Check("a quest item stays, and so does a bag with one in it; a plain bag and a stack go", Destroyed.SequenceEqual(new[] { "ItmBackpack01", junkName }) && chute.objContainer.ContainedCOs.Count == 2, Join(Destroyed) + Join(Said));
        Check("... and the line names both", Said.SequenceEqual(new[] { "Neutral: Skylar dumped Pack and 2 Trash into space. Left in the chute: Samples and Pack." }), Join(Said));

        reset(); Set(room, "bVoid", true);
        pull(hang("", new[] { junk() }), false);
        Check("in an airless room open to space: dumps, no air to lose", Destroyed.Count == 1 && Vented.Count == 0);
        reset(); Plugin.ChuteAirPerDump.Value = 0f;
        pull(hang("", new[] { junk() }), false);
        Check("ChuteAirPerDump at 0: dumps, no air goes", Destroyed.Count == 1 && Vented.Count == 0);
        Plugin.ChuteAirPerDump.Value = 0.2f;
        reset();
        process.Invoke(null, new object[] { act("Inventory", hang("", new CondOwner[0])) });
        effects.Invoke(act("Inventory", hang("", new[] { junk() })), effects.GetParameters().Select(p => p.ParameterType == typeof(bool) ? (object)false : p.HasDefaultValue ? p.DefaultValue : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray());
        Check("other actions on a chute go through and throw nothing out", Ran.SequenceEqual(new[] { "Inventory" }) && Destroyed.Count == 0 && Said.Count == 0);

        // Crew on auto-task leave what is in it alone, by the game's own routine.
        MethodInfo insert = AccessTools.Method(typeof(CondOwner), "InsertUndamage");
        CondOwner crew = Alive<CondOwner>();
        crew.tf = Alive<Transform>(); crew.mapConds = new Dictionary<string, Condition>();
        Set(crew, "dictRecentlyTried", Activator.CreateInstance(AccessTools.Field(typeof(CondOwner), "dictRecentlyTried").FieldType));
        Func<CondOwner, bool, bool> listed = (co, repair) => { object list = Activator.CreateInstance(insert.GetParameters()[4].ParameterType); insert.Invoke(crew, new[] { co, "ACTx", repair, 1.0, list }); return ((System.Collections.ICollection)list).Count == 1; };
        CondOwner drill = Thing("ItmToolDrill01", 0.4), inBag = Thing("ItmToolDrill01", 0.4), inBin = Thing("ItmToolDrill01", 0.4), holder = Thing("ItmBackpack01"), bin = Thing(Bin2);
        Inside(holder, inBag); Inside(bin, inBin);
        hang("", new[] { drill, holder });
        Check("no repair or restore job for a worn drill in a chute, or in a bag in one", !listed(drill, true) && !listed(drill, false) && !listed(inBag, true) && !listed(inBag, false));
        Check("... and as before for one in a bin", listed(inBin, true) && listed(inBin, false));
    }
}
