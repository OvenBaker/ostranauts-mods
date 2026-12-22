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

// Able Spacer 0.11.26: the garbage furnace, checked by the lamps' program (LampTests.cs) when it is run with "furnace" after the
// data folder, so that the two halves can run at the same time.
//   C1 What is made, and that nothing of the game's own is changed but the traders' stock lists.
//   C2 Nothing takes it for storage.
//   C3 Where it fits, in all four rotations, that the exhaust looks at the squares the fitting rule looks at, and where
//      power reaches it.
//   C4 Starting it: the action, quest items, what a load takes, what is said.
//   C5 Its hooks, by the real Harmony on the game's routines. Real: CondOwner.GetPos, HasCond, RemoveFromCurrentHome,
//      Container.RemoveCO, InsertUndamage, TileUtils.CTShipTile's test, and all of the game's power code (Powered.Run,
//      UserPowerExt, UsePower, GatherPower, TransmitPower). Stood in for: the ship's tiles, the log, destruction (noted),
//      the bookkeeping of conditions, the picture, light and sound (noted), and the bodies of Interaction.ApplyEffects and ProcessInteraction.
internal static partial class LampTests
{
    private const string Bin2 = "ItmStorageBin2x101";

    private static void FurnaceData(string root)
    {
        Load(root);
        var cos = DataHandler.dictCOs; var items = DataHandler.dictItemDefs; var cts = DataHandler.dictCTs; var loot = DataHandler.dictLoot; var jobs = DataHandler.dictInstallables; var ias = DataHandler.dictInteractions;
        Dictionary<string, string> before = Snap();
        string[] storage = { "TIsInstalledContainer", "TIsStorageBinInstalled", "TIsStorageFurnitureLoose", "TIsHaulDestContainerOK", "TIsShipPartCleaningTargetList", "TIsFoodContainer", "TIsToilet" };
        var took = storage.ToDictionary(t => t, t => Accepted(t));

        Console.WriteLine("C1. The garbage furnace");
        string why = Furnace.Make(true);
        Check("the mod makes the furnace from the stock data", why == null, why);
        if (why != null) return;
        Dictionary<string, string> after = Snap();
        var changed = before.Where(kv => !after.ContainsKey(kv.Key) || after[kv.Key] != kv.Value).Select(kv => kv.Key).ToList();
        Check("of the game's " + before.Count + " records only the " + Furnace.Sold + " traders' lists that sell the bin are changed", changed.Count == Furnace.Sold && Furnace.Sold > 0 && changed.All(k => k.StartsWith("loot ") && k.EndsWith("Inv")), Join(changed));
        foreach (string f in Refit.Forms)
        {
            JsonCondOwner mine = cos[Furnace.Name + f], bin = cos[Bin2 + f];
            JsonItemDef it = items[mine.strItemDef], bit = items[bin.strItemDef];
            var want = new HashSet<string>(Conds(bin).Select(c => c.Split('=')[0]).Except(Furnace.NotStorage).Except(new[] { "IsStorageBin2x1" }).Concat(new[] { Furnace.Mark, Furnace.NoDrop }));
            Check(Furnace.Name + f + ": the bin's conditions less its storage marks, plus IsAsWasteFurnace and IsNotValidDrop", want.SetEquals(Conds(mine).Select(c => c.Split('=')[0])), Join(Conds(mine)));
            Check(Furnace.Name + f + ": 60 kg, " + Amount(mine, "StatBasePrice") + ", three squares by three, any solid thing", Amount(mine, "StatMass") == 60 && Amount(mine, "StatBasePrice") == (f.StartsWith("Dmg") ? 648 : 2900)
                && mine.nContainerWidth == 3 && mine.nContainerHeight == 3 && mine.strContainerCT == "TIsFitContainerSolid");
            Check(Furnace.Name + f + ": called " + mine.strNameFriendly, mine.strNameFriendly == bin.strNameFriendly.Replace("Bulkhead Bin 2x", "Garbage Furnace") && mine.strNameFriendly.StartsWith("Garbage Furnace"));
            Check(Furnace.Name + f + ": the bin's footprint and draw order", it.nCols == bit.nCols && it.fZScale == bit.fZScale && it.aSocketAdds.SequenceEqual(bit.aSocketAdds) && it.aSocketReqs.SequenceEqual(bit.aSocketReqs));
            Check(Furnace.Name + f + (f == "" ? ": can be told to burn, and opened" : ": cannot be told to burn"), mine.aInteractions.Contains(Furnace.BurnIa) == (f == "") && bin.aInteractions.All(mine.aInteractions.Contains));
        }
        var theirs = jobs.Values.Where(j => j.strActionCO != null && j.strActionCO.StartsWith(Bin2, StringComparison.Ordinal)).ToList();
        var ours = jobs.Values.Where(j => j.strActionCO != null && j.strActionCO.StartsWith(Furnace.Name, StringComparison.Ordinal)).ToList();
        Check("as many jobs as the bin has (" + theirs.Count + ")", ours.Count == theirs.Count && ours.Count == Furnace.Jobs && ours.Count == 10, ours.Count.ToString());
        foreach (JsonInstallable j in ours)
        {
            var names = new[] { j.CTUs, j.CTAllowUs, j.CTThem }.Where(t => t != null).Concat((j.aInputs ?? new string[0]).Select(x => x.Split('=')[0])).ToList();
            Check(j.strName + ": its tests exist, and what it gives is ours or parts", names.All(cts.ContainsKey) && !(j.aLootCOs ?? new string[0]).Concat(new[] { j.strStartInstall }).Any(n => n != null && n.StartsWith(Bin2, StringComparison.Ordinal)), Join(names.Where(n => !cts.ContainsKey(n))));
        }
        JsonInstallable fit = jobs["AsWasteFurnace01Install"];
        Check("installing it uses a loose furnace, never a loose bin", (fit.aInputs ?? new string[0]).Concat(new[] { fit.CTThem }).Where(t => t != null && t.Contains("AsWasteFurnace")).All(t => Accepts(t.Split('=')[0], Furnace.Name + "Loose") && !Accepts(t.Split('=')[0], Bin2 + "Loose"))
            && (fit.aInputs ?? new string[0]).Concat(new[] { fit.CTThem }).Any(t => t != null && t.Contains("AsWasteFurnace")));
        Check("worn out, it turns into its own damaged form", cos[Furnace.Name].aUpdateCommands.Any(c => c.Contains("ACTAsWasteFurnace01Damage")) && loot.ContainsKey("ACTAsWasteFurnace01Damage") && loot.ContainsKey("ItmAsWasteFurnace01Damage")
            && loot["ItmAsWasteFurnace01Damage"].aCOs.Any(c => c.StartsWith("ItmAsWasteFurnace01Dmg=")));
        string images = Environment.GetEnvironmentVariable("IMAGES") ?? Path.Combine(Path.GetDirectoryName(root.TrimEnd('/')), "images");
        foreach (string f in new[] { "", "Burn", "n", "Dmg", "Dmgn", "Loose", "Loosen", "DmgLoose", "DmgLoosen" })
        {
            byte[] png = Built(Furnace.Name + f + ".png");
            int[] size = png != null ? PngSize(png) : new[] { 0, 0 };
            Check(Furnace.Name + f + ".png is built in, 32 x " + (f.Contains("Loose") ? 16 : 32), size[0] == 32 && size[1] == (f.Contains("Loose") ? 16 : 32), size[0] + " x " + size[1]);
        }
        Check("every picture a form asks for is one of those", Refit.Forms.SelectMany(f => new[] { items[Furnace.Name + f].strImg, items[Furnace.Name + f].strImgNorm, items[Furnace.Name + f].strImgDamaged, cos[Furnace.Name + f].strPortraitImg }).Where(p => !string.IsNullOrEmpty(p)).All(p => Built(p + ".png") != null));

        Console.WriteLine("C2. Nothing takes it for storage");
        foreach (string t in storage)
            Check(t + ": takes what it took, and no furnace", Join(Accepted(t).Where(n => !n.StartsWith(Furnace.Name))) == Join(took[t]) && !Refit.Forms.Any(f => Accepts(t, Furnace.Name + f)));
        Check("nor do the outfit rules (not a locker)", !Refit.Forms.Any(f => Stowage.IsLockerDef(Furnace.Name + f)));

        Console.WriteLine("C3. Where it fits");
        foreach (string f in new[] { "", "Dmg" })
        {
            JsonItemDef it = items[Furnace.Name + f];
            List<string> reqs = it.aSocketReqs.ToList(), forbids = it.aSocketForbids.ToList(), binForbids = items[Bin2 + f].aSocketForbids.ToList();
            var outs = Furnace.OutPoints.Select(p => cos[Furnace.Name + f].mapPoints.First(m => m.StartsWith(p + ",")).Split(',')).Select(p => new[] { double.Parse(p[1]) / 16.0, double.Parse(p[2]) / 16.0 }).ToList();
            double dx = 0, dy = 1;                       // which way is out, as fitted
            for (int turn = 0; turn < 4; turn++)
            {
                Func<double, double, bool, string[]> hull = (x, y, floorBeyond) =>
                {
                    double depth = x * dx + y * dy;       // 1.5 beyond the wall, 0.5 the wall, below that the room
                    return depth > 1 ? (floorBeyond ? new[] { "IsFloor", "IsFloorSealed" } : new string[0]) : depth > 0 ? new[] { "IsWall", "IsObstruction" } : new[] { "IsFloor", "IsFloorSealed" };
                };
                string at = Furnace.Name + f + " turned " + turn * 90 + " degrees";
                Check(at + ": fits a wall with nothing beyond", Fits(reqs, forbids, (x, y) => hull(x, y, false)));
                Check(at + ": not an inside wall (floor beyond), where the bin fits", !Fits(reqs, forbids, (x, y) => hull(x, y, true)) && Fits(reqs, binForbids, (x, y) => hull(x, y, true)));
                foreach (string part in new[] { "IsWall", "IsFixture", "IsObstruction", "IsPortal" })
                    Check(at + ": not with " + part + " beyond one half of it", !Fits(reqs, forbids, (x, y) => x * dx + y * dy > 1 && x * dy - y * dx > 0 && Math.Abs(x * dy - y * dx) < 1 ? new[] { part } : hull(x, y, false)));
                var barred = Enumerable.Range(0, 16).Where(i => forbids[i] == Furnace.OuterForbids).Select(i => (i % 4 - 1.5) + "/" + (1.5 - i / 4)).OrderBy(x => x).ToList();
                Check(at + ": the exhaust looks at the very squares that must be clear", barred.SequenceEqual(outs.Select(o => o[0] + "/" + o[1]).OrderBy(x => x)), Join(barred));
                reqs = TileUtils.RotateTilesCW(reqs, 4); forbids = TileUtils.RotateTilesCW(forbids, 4); binForbids = TileUtils.RotateTilesCW(binForbids, 4);
                foreach (double[] o in outs) { double x = o[0]; o[0] = o[1]; o[1] = -x; }
                double d = dx; dx = dy; dy = -d;
            }
        }
        Check("loose, it lies anywhere a loose bin does", new[] { "Loose", "DmgLoose" }.All(f => items[Furnace.Name + f].aSocketForbids.SequenceEqual(items[Bin2 + f].aSocketForbids)));

        JsonPowerInfo draw = DataHandler.dictPowerInfo[Furnace.Power];
        var under = cos[Furnace.Name].mapPoints.Where(m => draw.aInputPts.Contains(m.Split(',')[0])).Select(m => m.Substring(m.IndexOf(',') + 1)).OrderBy(x => x, StringComparer.Ordinal).ToList();
        Check("a conduit under any of its four squares feeds it", under.SequenceEqual(new[] { "-8,-8", "-8,8", "8,-8", "8,8" }) && draw.bAllowExtPower, Join(under));
        Check("only the fitted, undamaged one takes power, and the game never makes it draw by itself or switch off", Refit.Forms.All(f => (cos[Furnace.Name + f].jsonPI == Furnace.Power) == (f == "")) && draw.strUsePowerCT == null && draw.strIntPowerOff == null && draw.strIntPowerOn == null && draw.strRechargeCT == null);
        Check("a battery thrown in is rubbish, not its supply", cos.Values.Where(c => Has(c, "IsPowerStorage")).All(c => !Accepts(draw.strPowerSourceCT, c.strName)));
        Check("its light is dark until it burns", items[Furnace.Name].aLights.SequenceEqual(new[] { Furnace.Power }) && DataHandler.dictLights[Furnace.Power].strColor == "SocialStatusOff" && Refit.Forms.Skip(1).All(f => (items[Furnace.Name + f].aLights ?? new string[0]).Length == 0));
        Check("what is left to burn is kept in a save and through a change of form; that it is burning is not", DataHandler.dictConds[Furnace.Left].bPersists && !DataHandler.dictConds[Furnace.Burning].bPersists && DataHandler.dictConds[Furnace.Burning].strNameFriendly == "Burning");

        Console.WriteLine("C4. Starting it");
        JsonInteraction burn = ias[Furnace.BurnIa], pry = ias["ACTPryOpen"];
        Check("Burn: Operate duty, at the use point, people only, five seconds, worked on a fitted, undamaged furnace only", burn.strDuty == "Operate" && burn.strTargetPoint == "use" && burn.fTargetPointRange == 1 && burn.bHumanOnly && Math.Abs(burn.fDuration * 3600 - 5) < 0.01
            && burn.CTTestThem == Furnace.Ready && Accepts(Furnace.Ready, Furnace.Name) && Refit.Forms.Skip(1).All(f => !Accepts(Furnace.Ready, Furnace.Name + f)) && !Accepts(Furnace.Ready, Bin2));
        Check("... no tool, no follow-up action, never a habit, and prying is as it was", burn.aLootItms == null && burn.aInverse == null && burn.bNoRemember && pry.aInverse != null && pry.aLootItms != null && pry.strTitle == "Pry");
        Check("nothing in the game's data starts it by itself", !before.Any(kv => kv.Value.Contains(Furnace.BurnIa)) && !loot.Values.Any(l => (l.aCOs ?? new string[0]).Concat(l.aLoots ?? new string[0]).Any(x => x.Contains(Furnace.BurnIa))));
        Func<string, bool> quest = n => Furnace.Quest(n, n, Conds(cos[n]).Select(c => c.Split('=')[0]));
        var kept = cos.Keys.Where(k => Accepts("TIsFitContainerSolid", k) && quest(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
        foreach (string q in new[] { "Plot_Whodunnit_VictimDNA", "ItmDocumentWhodunnit01", "Videotape", "ItmDocument01_PLOT_Ceres_Ben_Notebook", "ItmCrate02_PLOT_Ceres_Brain_Case" }.Where(cos.ContainsKey)) Check("quest item stays: " + q, quest(q));
        var rubbish = cos.Keys.Where(k => (Has(cos[k], "IsTrash") || Has(cos[k], "IsCategoryTrash") || Has(cos[k], "IsIceTrash")) && Accepts("TIsFitContainerSolid", k)).ToList();
        Check("of the " + rubbish.Count + " kinds of rubbish that fit, only quest items stay: " + Join(rubbish.Where(quest)), rubbish.Count > 5 && rubbish.Where(quest).All(k => k.StartsWith("Plot_")) && rubbish.Contains("ItmDocumentMeatPackaging"));
        Check("what stays, of everything that fits: " + Join(kept), kept.Count > 0 && kept.Count < 20);
        Func<string, string> listed = s =>
        {
            var names = new List<string>(); var count = new Dictionary<string, int>();
            foreach (string p in s.Split(',')) { names.Add(p.Split(':')[0]); count[p.Split(':')[0]] = int.Parse(p.Split(':')[1]); }
            return Furnace.Listed(names, count);
        };
        Check("what went is said plainly", listed("Gangue:1") == "Gangue" && listed("Gangue:3,Trash:1") == "3 Gangue and Trash" && listed("A:1,B:2,C:1,D:1,E:1") == "A, 2 B, C, D and E" && listed("A:1,B:2,C:1,D:1,E:1,F:4") == "A, 2 B, C, D and 5 other things",
            listed("A:1,B:2,C:1,D:1,E:1,F:4"));
        Check("a stack of gangue, 45 kg, takes 4.8 kWh and 8 minutes; a wrapper 0.3 and a minute", Math.Abs(Furnace.Needs(45, 0.1) - 4.8) < 1e-9 && Furnace.Minutes(4.8) == "8 minutes" && Math.Abs(Furnace.Needs(0.003, 0.1) - 0.3003) < 1e-9 && Furnace.Minutes(0.3) == "a minute", Furnace.Minutes(4.8) + Furnace.Minutes(0.3));

        Load(root);
        Check("with GarbageFurnacesSold off it is made and sold nowhere", Furnace.Make(false) == null && !DataHandler.dictLoot.Any(l => l.Key.EndsWith("Inv") && (l.Value.aLoots ?? new string[0]).Any(x => x.Contains(Furnace.Name))));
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

    // ---- the furnace at work, on stand-in objects ----
    private static readonly Dictionary<string, Tile> tiles = new Dictionary<string, Tile>();
    private static readonly List<string> Said = new List<string>(), Destroyed = new List<string>(), Shown = new List<string>(), Ran = new List<string>();
    private static float turned;

    private static class FurnaceStubs
    {
        internal static bool TileAt(float __0, float __1, ref Tile __result) { tiles.TryGetValue(Math.Round(__0, 3) + "/" + Math.Round(__1, 3), out __result); return false; }
        internal static bool Log(CondOwner __instance, string __0, string __1) { Said.Add(__1 + ": " + __0); return false; }
        internal static bool Destroy(CondOwner __0) { Destroyed.Add(__0.strCODef + (__0.objCOParent == null ? "" : " still inside")); return false; }
        /// <summary>The bookkeeping of conditions, without the engine and the rules hung on it.</summary>
        internal static bool AddCond(CondOwner __instance, string __0, double __1)
        {
            if (__1 == 0.0) return false;
            Condition had; double now = (__instance.mapConds.TryGetValue(__0, out had) ? had.fCount : 0.0) + __1;
            if (now <= 0.0) __instance.mapConds.Remove(__0); else Give(__instance, __0, now);
            return false;
        }
        internal static bool Look(bool __1) { Shown.Add(__1 ? "lit" : "dark"); return false; }
        internal static bool Hum(ref AudioEmitter __result) { __result = null; return false; }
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

    private static void FurnaceHooks()
    {
        Console.WriteLine("C5. At work: the real Harmony on the game's real routines");
        Engine();
        mono_add_internal_call("UnityEngine.Transform::get_rotation_Injected", Marshal.GetFunctionPointerForDelegate(Turn));
        mono_add_internal_call("UnityEngine.Component::GetComponentFastPath_Injected", Marshal.GetFunctionPointerForDelegate(NoPart));
        Harmony mod = new Harmony("test.furnace"), stubs = new Harmony("test.furnace.stubs");
        foreach (Type t in new[] { typeof(FurnaceOrdered), typeof(FurnaceStarted), typeof(FurnaceNotMended), typeof(FurnaceBurns) })
        {
            string why = null;
            try { mod.CreateClassProcessor(t).Patch(); } catch (Exception e) { why = e.Message; }
            Check("Harmony fits " + t.Name + " to the game's routine", why == null, why);
        }
        Action<MethodBase, string> stub = (m, name) =>
        {
            if (m == null) throw new Exception("the game has no such routine for " + name);
            stubs.Patch(m, new HarmonyMethod(typeof(FurnaceStubs).GetMethod(name, Any)) { priority = Priority.Last });
        };
        stub(AccessTools.Method(typeof(Ship), "GetTileAtWorldCoords1"), "TileAt");
        stub(AccessTools.Method(typeof(CondOwner), "LogMessage"), "Log");
        stub(AccessTools.Method(typeof(CrewSim), "ScheduleCODestruction"), "Destroy");
        stub(AccessTools.Method(typeof(Container), "Redraw", new Type[0]), "Skip");
        stub(AccessTools.Method(typeof(Ostranauts.Inventory.GUIInventory), "RemoveAndDestroy"), "Skip");
        stub(AccessTools.Method(typeof(Transform), "SetParent", new[] { typeof(Transform) }), "Skip");
        stub(AccessTools.PropertySetter(typeof(Transform), "position"), "Skip");
        stub(AccessTools.Method(typeof(Ship), "RemoveCO"), "Skip");
        stub(AccessTools.Method(typeof(CondOwner), "AddCondAmount"), "AddCond");
        stub(AccessTools.Method(typeof(Furnace), "Look"), "Look");
        stub(AccessTools.Method(typeof(Furnace), "Sound"), "Hum");
        stub(AccessTools.Method(typeof(CondOwner), "ValidateParent"), "Skip");
        stub(AccessTools.Method(typeof(CondOwner), "AddMass"), "Skip");
        stub(AccessTools.Method(typeof(CondOwner), "UpdateAppearance"), "Skip");
        stub(AccessTools.Method(typeof(RadialContextMenuObject), "ProcessInteraction", new[] { typeof(Interaction) }), "Order");
        stub(AccessTools.Method(typeof(Interaction), "ApplyEffects"), "Skip");

        CrewSim.objInstance = Alive<CrewSim>();
        CrewSim.inventoryGUI = Alive<Ostranauts.Inventory.GUIInventory>();
        Plugin.FurnaceEnergyPerKg = Plugin.ShoulderLampReach.ConfigFile.Bind("Furniture", "FurnaceEnergyPerKg", 0.1f);
        Ship ship = (Ship)FormatterServices.GetUninitializedObject(typeof(Ship));
        CondOwner who = Alive<CondOwner>();
        who.strName = who.strNameFriendly = "Skylar"; Set(who, "_strID", "skylar"); who.mapConds = new Dictionary<string, Condition>();
        DataHandler.mapCOs[who.strID] = who;
        // A battery or a generator, and the conduit square it feeds.
        Func<string, double, double, Powered> source = (def, has, max) =>
        {
            CondOwner c = Thing(def); Give(c, "StatPower", has); if (max > 0) Give(c, "StatPowerMax", max); c.ship = ship;
            Powered p = Alive<Powered>(); p.co = c; p.jsonPI = new JsonPowerInfo { aInputPts = new string[0], fAmount = 1.0 }; Set(p, "fMaxStored", -1.0); Set(c, "pwr", p);
            return p;
        };
        Action<string, Powered[]> wire = (at, sources) =>
        {
            Tile t = Alive<Tile>(); CondOwner on = Alive<CondOwner>(); on.mapConds = new Dictionary<string, Condition>();
            Give(on, "IsWall", 1.0); Set(t, "_coProps", on); t.aConnectedPowerCOs = new List<Powered>(sources); tiles[at] = t;
        };
        Func<Powered, double> charge = p => p.co.GetCondAmount("StatPower", false);
        Powered battery = null;
        Func<string, CondOwner[], CondOwner> hang = (form, things) =>
        {
            CondOwner c = Thing(Furnace.Name + form);
            c.ship = ship;
            c.mapPoints = DataHandler.dictCOs[c.strCODef].mapPoints.Select(p => p.Split(',')).ToDictionary(p => p[0], p => new Vector2(float.Parse(p[1]), float.Parse(p[2])));
            Inside(c, things);
            Powered its = Alive<Powered>(); its.co = c; its.jsonPI = DataHandler.dictPowerInfo[Furnace.Power]; Set(its, "fMaxStored", -1.0); Set(c, "pwr", its);
            return c;
        };
        MethodInfo run = AccessTools.Method(typeof(Powered), "Run");
        // The game's own look at it, so many seconds after the last.
        Action<CondOwner, double> pass = (c, seconds) => { Set(c.Pwr, "fUpdateLast", c.Clock.Epoch - seconds); run.Invoke(c.Pwr, null); };
        Func<CondOwner, double> left = c => c.GetCondAmount(Furnace.Left, false);
        Func<CondOwner, bool> lit = c => Shown.Count > 0 && Shown.Last() == "lit";
        Func<string[], Tile> square = conds =>
        {
            Tile t = Alive<Tile>(); t.aConnectedPowerCOs = new List<Powered>(); CondOwner p = Alive<CondOwner>();
            p.mapConds = new Dictionary<string, Condition>();
            foreach (string c in conds) Give(p, c, 1.0);
            Set(t, "_coProps", p);
            return t;
        };
        Action reset = () => { tiles.Clear(); Said.Clear(); Destroyed.Clear(); Shown.Clear(); Ran.Clear(); turned = 0; battery = source("ItmBattery02", 80.96, 80.96); foreach (string at in new[] { "-0.5/0.5", "0.5/0.5", "-0.5/-0.5", "0.5/-0.5" }) wire(at, new[] { battery }); };
        MethodInfo process = AccessTools.Method(typeof(RadialContextMenuObject), "ProcessInteraction", new[] { typeof(Interaction) }), effects = AccessTools.Method(typeof(Interaction), "ApplyEffects");
        Func<string, CondOwner, Interaction> act = (name, on) => { Interaction ia = (Interaction)FormatterServices.GetUninitializedObject(typeof(Interaction)); ia.strName = name; ia.objUs = who; ia.objThem = on; return ia; };
        Action<CondOwner> order = c => process.Invoke(null, new object[] { act(Furnace.BurnIa, c) });
        Action<CondOwner, bool> start = (c, cancelled) => effects.Invoke(act(Furnace.BurnIa, c), effects.GetParameters().Select(p => p.ParameterType == typeof(bool) ? (object)(p.Name == "isCancelIa" && cancelled) : p.HasDefaultValue ? p.DefaultValue : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray());
        string junkName = DataHandler.dictCOs.Keys.First(k => Has(DataHandler.dictCOs[k], "IsTrash") && !Furnace.Quest(k, k, Conds(DataHandler.dictCOs[k]).Select(c => c.Split('=')[0])) && Accepts("TIsFitContainerSolid", k));
        Func<CondOwner> junk = () => { CondOwner j = Thing(junkName); j.strNameShort = "Trash"; Give(j, "StatMass", 3.0); return j; };
        Func<CondOwner> clue = () => { CondOwner j = Thing("Plot_Whodunnit_VictimDNA"); j.strNameShort = "Samples"; return j; };

        reset();
        CondOwner furnace = hang("", new[] { junk(), junk() });
        order(furnace);
        Check("with rubbish in it, power and space outside: the order is given", Ran.SequenceEqual(new[] { Furnace.BurnIa }) && Said.Count == 0, Join(Said));
        start(furnace, true);
        Check("broken off before the end: nothing goes", Destroyed.Count == 0 && furnace.objContainer.ContainedCOs.Count == 2 && left(furnace) == 0);
        start(furnace, false);
        Check("started: both things are taken out, then destroyed", Destroyed.SequenceEqual(new[] { junkName, junkName }) && furnace.objContainer.ContainedCOs.Count == 0, Join(Destroyed) + furnace.objContainer.ContainedCOs.Count);
        Check("... which leaves 6 kg to burn: 0.9 kWh, none of it drawn yet", Math.Abs(left(furnace) - 0.9) < 1e-6 && charge(battery) == 80.96, left(furnace).ToString());
        Check("... and one line says so", Said.SequenceEqual(new[] { "Neutral: Skylar started the furnace on 2 Trash: 6 kg, 0.9 kWh, about 2 minutes at full power." }), Join(Said));
        start(furnace, false);
        Check("told again while it burns: refused, and what is left is the same", Said.Last() == "Bad: Cannot burn: it is still burning the last load, about 2 minutes to go at full power." && Math.Abs(left(furnace) - 0.9) < 1e-6, Join(Said));

        // The burn, second by second, by the game's own power code.
        CrewSim.coPlayer = who; who.ship = ship; Said.Clear();
        pass(furnace, 1);
        Check("a second later: 0.01 kWh (36 kW) out of the battery and off what is left, and no more", Math.Abs(charge(battery) - 80.95) < 1e-9 && Math.Abs(left(furnace) - 0.89) < 1e-6, charge(battery) + " " + left(furnace));
        Check("... it is seen to burn: marked, and shown lit", furnace.HasCond(Furnace.Burning) && furnace.HasCond("IsPowered") && Shown.SequenceEqual(new[] { "lit" }), Join(Shown));
        for (int i = 0; i < 9; i++) pass(furnace, 1);
        Check("... and is not shown again each second", Shown.Count == 1 && Math.Abs(left(furnace) - 0.80) < 1e-6, left(furnace).ToString());
        foreach (Tile t in tiles.Values) t.aConnectedPowerCOs.Clear();
        for (int i = 0; i < 5; i++) pass(furnace, 1);
        Check("the conduit is cut: it stops where it was, goes dark, and says so once", Math.Abs(left(furnace) - 0.80) < 1e-6 && !furnace.HasCond(Furnace.Burning) && !furnace.HasCond("IsPowered") && !lit(furnace) && Shown.Count == 2 && Shown[1] == "dark"
            && Said.SequenceEqual(new[] { "Bad: The furnace has stopped: no power to spare. It carries on when there is." }), Join(Said) + Join(Shown));
        foreach (Tile t in tiles.Values) t.aConnectedPowerCOs.Add(battery);
        pass(furnace, 1);
        Check("the power is back: it carries on by itself", Math.Abs(left(furnace) - 0.79) < 1e-6 && furnace.HasCond(Furnace.Burning) && lit(furnace));
        for (int i = 0; i < 100; i++) pass(furnace, 1);
        Check("it burns out: 0.9 kWh in all from the battery, dark again, one line", Math.Abs(charge(battery) - 80.06) < 1e-6 && left(furnace) == 0 && !furnace.HasCond(Furnace.Left) && !furnace.HasCond(Furnace.Burning) && !lit(furnace) && Said.Count == 2 && Said[1] == "Neutral: The furnace has burned its load.", charge(battery) + Join(Said));
        pass(furnace, 1);
        Check("idle, it draws nothing", Math.Abs(charge(battery) - 80.06) < 1e-6 && furnace.HasCond("IsPowered"));
        Action<string, Powered[], double, double, double> burns = (name, sources, load, seconds, want) =>
        {
            reset(); foreach (string at in tiles.Keys.ToList()) wire(at, sources);
            CondOwner c = hang("", new CondOwner[0]); Give(c, Furnace.Left, load);
            double had = sources.Sum(p => charge(p));
            pass(c, seconds);
            double took = had - sources.Sum(p => charge(p));
            Check(name, Math.Abs(took - want) < 1e-6 && Math.Abs(load - left(c) - want) < 1e-6 && sources.All(p => charge(p) > 0 || p.co.HasCond("IsPowerGen")) && !Said.Any(x => x.Contains("no longer has power")), "drew " + took + ", burned " + (load - left(c)) + ", " + Join(Said));
        };
        burns("a weak supply only makes it slow: 0.004 kWh from a generator is 0.004 kWh burned", new[] { source("ItmRTG01", 0.004, 0) }, 5, 1, 0.004);
        burns("two batteries on the same conduit give the one draw between them", new[] { source("ItmBattery02", 50, 80.96), source("ItmBattery02", 60, 80.96) }, 5, 1, 0.01);
        burns("a time skip of half an hour burns half an hour's worth", new[] { source("ItmBattery02", 80.96, 80.96) }, 40, 1800, 18);
        burns("... but never the last tenth of the battery", new[] { source("ItmBattery02", 20.096, 80.96) }, 40, 1800, 12);
        burns("a battery down to its last tenth gives nothing", new[] { source("ItmBattery02", 8.0, 80.96) }, 5, 1, 0);
        burns("no more than what is left is drawn", new[] { source("ItmBattery02", 80, 80.96) }, 0.004, 1, 0.004);
        burns("the clock going backwards draws nothing", new[] { source("ItmBattery02", 80, 80.96) }, 5, -3, 0);
        reset();
        CondOwner wreck = hang("Dmg", new CondOwner[0]); Give(wreck, Furnace.Left, 5); pass(wreck, 1);
        CondOwner other = hang("", new CondOwner[0]); other.Pwr.jsonPI = new JsonPowerInfo { strName = "Heater01", aInputPts = new string[0] }; Give(other, Furnace.Left, 5); pass(other, 1);
        Check("a wrecked one does not burn, nor does the mod touch any other powered thing", left(wreck) == 5 && left(other) == 5 && charge(battery) == 80.96);
        reset();
        CondOwner loaded = hang("", new CondOwner[0]); Give(loaded, Furnace.Left, 5); Give(loaded, Furnace.Burning, 1); Give(loaded, "IsPowered", 1); pass(loaded, 1);
        Check("a saved game loaded in the middle of a burn: it burns on, lit, with nothing said", left(loaded) < 5 && lit(loaded) && Shown.Count == 1 && Said.Count == 0);

        Action<string, CondOwner, Action, string> refuses = (name, c, set, reason) =>
        {
            reset(); set();
            order(c);
            bool asked = Ran.Count == 0 && Said.SequenceEqual(new[] { "Bad: Cannot burn: " + reason });
            string said = Join(Said);
            start(c, false);
            Check("refused, when told to and at the furnace: " + name, asked && Said.Count == 2 && Said[1] == Said[0] && Destroyed.Count == 0 && left(c) == 0, said + Join(Said) + Join(Destroyed));
        };
        refuses("empty", hang("", new CondOwner[0]), () => { }, "the furnace is empty.");
        refuses("damaged", hang("Dmg", new[] { junk() }), () => { }, "the furnace is damaged.");
        refuses("only a quest item in it", hang("", new[] { clue() }), () => { }, "there is nothing in the furnace to burn: Samples may still matter to somebody.");
        string[] squares = { "-0.5/1.5", "0.5/1.5", "1.5/0.5", "1.5/-0.5", "0.5/-1.5", "-0.5/-1.5", "-1.5/-0.5", "-1.5/0.5" };
        for (int turn = 0; turn < 4; turn++)
            for (int half = 0; half < 2; half++)
            {
                int t = turn, h = half;
                refuses("floor built beyond " + (h == 0 ? "one" : "the other") + " half, turned " + t * 90 + " degrees", hang("", new[] { junk() }), () => { turned = (float)(-t * Math.PI / 2); tiles[squares[t * 2 + h]] = square(new[] { "IsFloor", "IsFloorSealed" }); }, "the far side of the wall is not open to space, and the exhaust has nowhere to go.");
            }
        refuses("no conduit under it", hang("", new[] { junk() }), () => { foreach (Tile t in tiles.Values) t.aConnectedPowerCOs.Clear(); }, "no power reaches it. It needs a conduit under it.");
        refuses("the battery is at its last tenth", hang("", new[] { junk() }), () => Give(battery.co, "StatPower", 8.0), "there is no power to spare (it leaves the ship's batteries a tenth of their charge).");
        reset();
        furnace = hang("", new[] { junk() });
        tiles["-0.5/1.5"] = square(new string[0]); tiles["0.5/1.5"] = square(new[] { "IsFloor", "IsEVATile" });
        order(furnace);
        Check("bare squares and squares marked as outside are open", Ran.Count == 1 && Said.Count == 0, Join(Said));

        reset();
        CondOwner bag = Thing("ItmBackpack01"), plain = Thing("ItmBackpack01"), stack = junk();
        bag.strNameShort = plain.strNameShort = "Pack";
        Inside(bag, junk(), clue()); Inside(plain, junk());
        CondOwner second = junk(); second.coStackHead = stack; Set(second, "_objCOParent", stack); stack.aStack.Add(second);
        furnace = hang("", new[] { clue(), bag, plain, stack });
        start(furnace, false);
        Check("a quest item stays, and so does a bag with one in it; a plain bag and a stack go", Destroyed.SequenceEqual(new[] { "ItmBackpack01", junkName }) && furnace.objContainer.ContainedCOs.Count == 2, Join(Destroyed) + Join(Said));
        Check("... and the line names both", Said.SequenceEqual(new[] { "Neutral: Skylar started the furnace on Pack and 2 Trash: " + (DataHandler.dictCOs["ItmBackpack01"] == null ? 0 : Amount(DataHandler.dictCOs["ItmBackpack01"], "StatMass") + 6) + " kg, 1.1 kWh, about 2 minutes at full power. Left in the hopper: Samples and Pack." }), Join(Said));

        reset(); Plugin.FurnaceEnergyPerKg.Value = 3f;
        furnace = hang("", new[] { junk() }); start(furnace, false);
        Check("FurnaceEnergyPerKg at 3: 9.3 kWh for 3 kg", Math.Abs(left(furnace) - 9.3) < 1e-6);
        Plugin.FurnaceEnergyPerKg.Value = 0.1f;
        reset();
        process.Invoke(null, new object[] { act("Inventory", hang("", new CondOwner[0])) });
        effects.Invoke(act("Inventory", hang("", new[] { junk() })), effects.GetParameters().Select(p => p.ParameterType == typeof(bool) ? (object)false : p.HasDefaultValue ? p.DefaultValue : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray());
        Check("other actions on a furnace go through and throw nothing out", Ran.SequenceEqual(new[] { "Inventory" }) && Destroyed.Count == 0 && Said.Count == 0);

        // Crew on auto-task leave what is in it alone, by the game's own routine.
        MethodInfo insert = AccessTools.Method(typeof(CondOwner), "InsertUndamage");
        CondOwner crew = Alive<CondOwner>();
        crew.tf = Alive<Transform>(); crew.mapConds = new Dictionary<string, Condition>();
        Set(crew, "dictRecentlyTried", Activator.CreateInstance(AccessTools.Field(typeof(CondOwner), "dictRecentlyTried").FieldType));
        Func<CondOwner, bool, bool> listed = (co, repair) => { object list = Activator.CreateInstance(insert.GetParameters()[4].ParameterType); insert.Invoke(crew, new[] { co, "ACTx", repair, 1.0, list }); return ((System.Collections.ICollection)list).Count == 1; };
        CondOwner drill = Thing("ItmToolDrill01", 0.4), inBag = Thing("ItmToolDrill01", 0.4), inBin = Thing("ItmToolDrill01", 0.4), holder = Thing("ItmBackpack01"), bin = Thing(Bin2);
        Inside(holder, inBag); Inside(bin, inBin);
        hang("", new[] { drill, holder });
        Check("no repair or restore job for a worn drill in a furnace, or in a bag in one", !listed(drill, true) && !listed(drill, false) && !listed(inBag, true) && !listed(inBag, false));
        Check("... and as before for one in a bin", listed(inBin, true) && listed(inBin, false));
    }
}
