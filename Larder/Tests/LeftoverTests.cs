// Checks on Discard Leftovers (Torch/Game/Leftovers.cs), compiled together with Larder's own sources: the three actions made
// from the game's own data and put on its fitted fridges; what the menu offers and counts; and what each choice takes out of a
// real container. Real: Harmony, the game's Container, its stacks (StackFromList, RemoveFromCurrentHome) and its item tests, and
// Larder's reckoning of ages. Stood in for, as they need the engine: positions and parents in the scene, looks, mass, the ship's
// own list, the inventory window, the log, the menu's list, and Destroy (noted, with the stack under it).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Larder;
using Ostranauts.Core.Models;
using Ostranauts.Inventory;
using Ostranauts.UI.Quickbar.Models;
using UnityEngine;

internal static class LeftoverTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static int passed, failed, ids;
    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) { passed++; Console.WriteLine("  pass  " + name); }
        else { failed++; Console.WriteLine("  FAIL  " + name + (detail == null ? "" : ": " + detail)); }
    }

    // ---- stand-ins ----
    [DllImport("__Internal")] private static extern void mono_add_internal_call(string name, IntPtr method);
    private delegate int OffsetFn();
    private static readonly OffsetFn Offset = () => 0;
    private static readonly FieldInfo Ptr = typeof(UnityEngine.Object).GetField("m_CachedPtr", Any);
    private static IntPtr native;
    private static readonly List<CondOwner> Gone = new List<CondOwner>();
    private static readonly List<string> Told = new List<string>();
    private static List<AvailableActionDTO> menu;
    private static bool owned = true;

    private static class Stubs
    {
        internal static bool Skip() { return false; }
        internal static bool Position(ref Vector3 __result) { __result = Vector3.zero; return false; }
        internal static bool Destroy(CondOwner __instance)
        {
            if (Gone.Contains(__instance)) throw new Exception("destroyed twice: " + __instance.strID);
            if (__instance.objCOParent != null) throw new Exception("destroyed while still in something: " + __instance.strID);
            foreach (CondOwner under in __instance.aStack) Gone.Add(under);
            Gone.Add(__instance);
            return false;
        }
        internal static bool Log(string strMsg) { Told.Add(strMsg); return false; }
        internal static bool Menu(ref List<AvailableActionDTO> __result) { __result = menu; return false; }
        internal static bool Owns(ref bool __result) { __result = owned; return false; }
        internal static bool Zero(CondOwner __instance, string __0) { __instance.mapConds.Remove(__0); return false; }
        internal static bool Add(CondOwner __instance, string __0, double __1) { Give(__instance, __0, __1); return false; }
        internal static bool OneByOne(ref PairXY __result) { __result = new PairXY(1, 1); return false; }
    }

    private static T Alive<T>() { object o = FormatterServices.GetUninitializedObject(typeof(T)); Ptr.SetValue(o, native); return (T)o; }
    private static void Set(object o, string field, object v)
    {
        for (Type t = o.GetType(); t != null; t = t.BaseType)
        {
            FieldInfo f = t.GetField(field, Any | BindingFlags.DeclaredOnly);
            if (f != null) { f.SetValue(o, v); return; }
        }
        throw new Exception("no field " + field + " on " + o.GetType().Name);
    }
    private static void Give(CondOwner co, string cond, double amount)
    {
        Condition c = (Condition)FormatterServices.GetUninitializedObject(typeof(Condition));
        c.strName = cond; c.fCount = amount;
        co.mapConds[cond] = c;
    }

    private static void Read<T>(string root, string kind, Dictionary<string, T> into)
    {
        foreach (string f in Directory.GetFiles(Path.Combine(root, kind), "*.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            try { DataHandler.JsonToData(f, into); }
            catch (Exception e) { Console.WriteLine("  (could not read " + f + ": " + e.GetType().Name + ")"); }
    }

    private static CondOwner Thing(string def)
    {
        CondOwner co = Alive<CondOwner>();
        co.strName = co.strCODef = co.strNameFriendly = def;
        Set(co, "_strID", def + "." + ids++);
        co.mapConds = new Dictionary<string, Condition>();
        JsonCondOwner json;
        if (DataHandler.dictCOs.TryGetValue(def, out json))
            foreach (string c in json.aStartingConds ?? new string[0]) Give(co, c.Split('=')[0], double.Parse(c.Substring(c.LastIndexOf('x') + 1).Split('-')[0], System.Globalization.CultureInfo.InvariantCulture));
        co.tf = Alive<Transform>();
        co.aStack = new TrackingCollection<CondOwner>();
        Set(co, "bTriedGettingItemRef", true);
        Set(co, "bTriedGettingCrewRef", true);
        foreach (string f in new[] { "aLot", "Clock", "temp_vHash" })
        {
            FieldInfo part = typeof(CondOwner).GetField(f, Any);
            if (part != null) part.SetValue(co, Activator.CreateInstance(part.FieldType));
        }
        return co;
    }

    private static Ship mine;
    private static CondOwner Holder(string def)
    {
        CondOwner f = Thing(def);
        Set(f, "_objShip", mine);
        Container c = Alive<Container>();
        Set(c, "aCOs", new TrackingCollection<CondOwner>());
        Set(c, "co", f);
        c.gridLayout = new Ostranauts.Inventory.GridLayout(3, 3);
        f.objContainer = c;
        return f;
    }

    private static void Age(CondOwner food, double age, double burn = 0.0)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        food.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>> { { "Larder", new Dictionary<string, string> {
            { "born", (StarSystem.fEpoch - 36000.0).ToString(inv) }, { "seen", StarSystem.fEpoch.ToString(inv) }, { "age", age.ToString(inv) }, { "burn", burn.ToString(inv) } } } };
    }

    /// <summary>One slot of the fridge: meals of these ages, the last of them on top.</summary>
    private static List<CondOwner> Slot(CondOwner fridge, int x, int y, string def, params double[] ages)
    {
        List<CondOwner> all = ages.Select(a => { CondOwner f = Thing(def); if (a >= 0.0) Age(f, a); return f; }).ToList();
        fridge.objContainer.AddCOSimple(CondOwner.StackFromList(all), new PairXY(x, y));
        return all;
    }

    private static int Main(string[] args)
    {
        string root = args[0];
        native = Marshal.AllocHGlobal(64);
        for (int i = 0; i < 64; i++) Marshal.WriteByte(native, i, 0);
        mono_add_internal_call("UnityEngine.Object::GetOffsetOfInstanceIDInCPlusPlusObject", Marshal.GetFunctionPointerForDelegate(Offset));
        Harmony mod = new Harmony("test.larder"), stubs = new Harmony("test.larder.stubs");
        Action<MethodBase, string> stub = (m, name) =>
        {
            if (m == null) throw new Exception("the game has no such routine for " + name);
            stubs.Patch(m, new HarmonyMethod(typeof(Stubs).GetMethod(name, Any)) { priority = Priority.Last });
        };
        stub(AccessTools.Method(typeof(UnityEngine.Debug), "Log", new[] { typeof(object) }), "Skip");
        stub(AccessTools.Method(typeof(UnityEngine.Debug), "LogError", new[] { typeof(object) }), "Skip");

        Read(root, "condowners", DataHandler.dictCOs = new Dictionary<string, JsonCondOwner>());
        Read(root, "condtrigs", DataHandler.dictCTs = new Dictionary<string, CondTrigger>());
        Read(root, "interactions", DataHandler.dictInteractions = new Dictionary<string, JsonInteraction>());
        Read(root, "loot", DataHandler.dictLoot = new Dictionary<string, Loot>());
        foreach (CondTrigger ct in DataHandler.dictCTs.Values) ct.PostInit();
        DataHandler.mapCOs = new Dictionary<string, CondOwner>();
        Read(root, "tokens", DataHandler.dictJsonTokens = new Dictionary<string, JsonCustomTokens>());
        DataHandler.dictVerbs = new Dictionary<string, string[]>();
        foreach (string f in new[] { "aliases", "categories", "languages" })
        {
            FieldInfo list = AccessTools.Field(typeof(DataHandler), f);
            if (list.GetValue(null) == null) list.SetValue(null, Activator.CreateInstance(list.FieldType));
        }
        AccessTools.Method(typeof(DataHandler), "UnpackTokens").Invoke(null, null);
        string home = Path.Combine(Path.GetTempPath(), "larder-tests");
        Directory.CreateDirectory(home);
        foreach (string f in new[] { "BepInExConfigPath", "BepInExRootPath" }) AccessTools.Property(typeof(BepInEx.Paths), f).GetSetMethod(true).Invoke(null, new object[] { f == "BepInExRootPath" ? home : Path.Combine(home, "BepInEx.cfg") });
        ConfigFile file = new ConfigFile(Path.Combine(home, "larder.cfg"), false) { SaveOnConfigSet = false };
        Set2("Log", new ManualLogSource("Larder"));
        Plugin.Enabled = file.Bind("General", "Enabled", true);
        Plugin.DiscardLeftovers = file.Bind("Fridge", "DiscardLeftovers", false);
        Plugin.NeedsPower = file.Bind("Fridge", "NeedsPower", true);
        Plugin.RoomLife = file.Bind("Keeping", "RoomLife", 24f);
        Plugin.ChilledLife = file.Bind("Keeping", "ChilledLife", 120f);
        Plugin.HotHours = file.Bind("Keeping", "HotHours", 3f);
        Plugin.BurnHours = file.Bind("Keeping", "BurnHours", 2f);
        List<string> errors = new List<string>();
        Plugin.Log.LogEvent += (s, e) => { if (e.Level == LogLevel.Error || e.Level == LogLevel.Warning) { errors.Add(e.Data.ToString()); Console.WriteLine("  logged: " + e.Data); } };

        Console.WriteLine("1. The actions, on the game's own data");
        Func<string[]> fitted = () => DataHandler.dictCOs.Values.Where(c => c.aInteractions != null && c.aInteractions.Any(i => i.StartsWith(Leftovers.Stem))).Select(c => c.strName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        int had = DataHandler.dictInteractions.Count;
        Leftovers.Make();
        Check("switched off, nothing changes", fitted().Length == 0 && DataHandler.dictInteractions.Count == had);
        Plugin.DiscardLeftovers.Value = true;
        string stock = DataHandler.dictInteractions["Inventory"].strRaiseUI;
        Leftovers.Make(); Leftovers.Make();
        Check("the fitted fridge, whole or broken, and nothing else; made twice, offered once", fitted().SequenceEqual(new[] { "ItmFridge01", "ItmFridge01Dmg" })
            && DataHandler.dictCOs["ItmFridge01"].aInteractions.SequenceEqual(new[] { "Inventory", Leftovers.Spoiled, Leftovers.Soon, Leftovers.All }), string.Join(", ", fitted()));
        Check("three actions; the game's own Inventory is as it was", DataHandler.dictInteractions.Count == had + 3 && DataHandler.dictInteractions["Inventory"].strRaiseUI == stock && stock == "Inventory" && DataHandler.dictInteractions["Inventory"].strTitle == "Inventory");
        Check("each opens no window, takes half a minute, and is never taken up by someone idle",
            Leftovers.Choices.Select(c => DataHandler.dictInteractions[c]).All(a => a.strRaiseUI == null && Math.Abs(a.fDuration * 3600.0 - 30.0) < 0.01 && a.bNoRemember && DataHandler.dictCTs.ContainsKey(a.CTTestUs)));
        Check("titles", Leftovers.Choices.Select(c => DataHandler.dictInteractions[c].strTitle).SequenceEqual(new[] { "Discard Leftovers: Spoiled", "Discard Leftovers: Eat Soon", "Discard Leftovers: All" }));

        Check("the log line is known to the game's grammar, with its verb", GrammarUtils.inflectedStrings.ContainsKey("[us] [clears] out [them].") && DataHandler.dictVerbs["clears"][1] == "clear" && errors.Count == 0, string.Join(" | ", errors));

        foreach (Type t in new[] { typeof(LeftoversOffered), typeof(LeftoversCleared) })
        {
            string why = null;
            try { mod.CreateClassProcessor(t).Patch(); } catch (Exception e) { why = e.Message; }
            Check("Harmony fits " + t.Name + " to the game's routine", why == null, why);
        }
        stub(AccessTools.PropertyGetter(typeof(Transform), "position"), "Position");
        foreach (string p in new[] { "position", "localPosition" }) stub(AccessTools.PropertySetter(typeof(Transform), p), "Skip");
        stub(AccessTools.Method(typeof(Transform), "SetParent", new[] { typeof(Transform) }), "Skip");
        stub(AccessTools.Method(typeof(Transform), "SetParent", new[] { typeof(Transform), typeof(bool) }), "Skip");
        stub(AccessTools.PropertySetter(typeof(CondOwner), "Visible"), "Skip");
        foreach (string m in new[] { "UpdateAppearance", "AddMass" }) stub(AccessTools.Method(typeof(CondOwner), m), "Skip");
        stub(AccessTools.Method(typeof(CondOwner), "ZeroCondAmount"), "Zero");
        foreach (MethodInfo m in typeof(CondOwner).GetMethods(Any).Where(m => m.Name == "AddCondAmount")) stub(m, "Add");
        stub(AccessTools.Method(typeof(CondOwner), "Destroy"), "Destroy");
        stub(AccessTools.Method(typeof(CondOwner), "LogMessage"), "Log");
        foreach (MethodInfo m in typeof(Ship).GetMethods(Any).Where(m => m.Name == "RemoveCO" || m.Name == "AddCO")) stub(m, "Skip");
        stub(AccessTools.Method(typeof(Container), "Redraw", Type.EmptyTypes), "Skip");
        stub(AccessTools.Method(typeof(GUIInventoryItem), "GetWidthHeightForCO"), "OneByOne");
        stub(AccessTools.Method(typeof(GUIInventory), "RemoveAndDestroy"), "Skip");
        stub(AccessTools.Method(typeof(CrewSim), "GetAvailActionsForCO"), "Menu");
        stub(AccessTools.Method(typeof(CondOwner), "OwnsShip"), "Owns");
        CrewSim.inventoryGUI = Alive<GUIInventory>();
        SetPlayer(Thing("Player"));
        mine = (Ship)FormatterServices.GetUninitializedObject(typeof(Ship)); Set(mine, "strRegID", "O-MINE");
        SetEpoch(1.0e9);

        Console.WriteLine("2. What the menu offers");
        const string Meal = "ItmLdMealBurrito", Pie = "ItmLdMealMeatPie", Street = "ItmFoodHot03", Tray = "ItmTrencherKungPaoChicken", Bar = "ItmLdSnackBar";
        foreach (string d in new[] { Meal, Pie, Bar }) DataHandler.dictCOs[d] = Stock.Copy(DataHandler.dictCOs[d == Bar ? Tray : Street]);
        const double Fresh = 1.0, Soon = 20.0, Bad = 30.0;
        CondOwner fridge = Holder("ItmFridge01");
        Func<string, AvailableActionDTO> entry = name => { Interaction ia = (Interaction)FormatterServices.GetUninitializedObject(typeof(Interaction)); ia.strName = name; ia.strTitle = DataHandler.dictInteractions[name].strTitle; return new AvailableActionDTO(ia, false); };
        Func<string> offered = () =>
        {
            menu = new[] { "Inventory" }.Concat(Leftovers.Choices).Select(entry).ToList();
            return string.Join(", ", CrewSim.GetAvailActionsForCO(null, fridge).Select(a => a.Ia.strTitle.Replace("Discard Leftovers: ", "")));
        };
        Check("an empty fridge: only its inventory", offered() == "Inventory", offered());
        Slot(fridge, 0, 0, Tray, -1, -1); Slot(fridge, 1, 0, Bar, -1);
        Check("packaged meals and snacks: still nothing to discard", offered() == "Inventory", offered());
        var fresh = Slot(fridge, 2, 0, Meal, Fresh, Fresh);
        Check("fresh food: only All, and how many", offered() == "Inventory, All (2)", offered());
        var mixed = Slot(fridge, 0, 1, Meal, Fresh, Bad, Soon, Bad);
        var frozen = Slot(fridge, 1, 1, Pie, Fresh); Age(frozen[0], Fresh, 5.0);
        var street = Slot(fridge, 2, 1, Street, Soon);
        Check("every meal in a stack is counted by its own age; Eat Soon takes in what has spoiled", offered() == "Inventory, Spoiled (2), Eat Soon (4), All (8)", offered());
        owned = false; Check("someone else's ship: not offered", offered() == "Inventory"); owned = true;
        Plugin.DiscardLeftovers.Value = false; Check("switched off in play: not offered", offered() == "Inventory"); Plugin.DiscardLeftovers.Value = true;
        menu = new List<AvailableActionDTO> { entry("Inventory"), null };
        Check("another thing's menu is left alone", CrewSim.GetAvailActionsForCO(null, fresh[0]).Count == 2);

        Console.WriteLine("3. What goes, and what stays where");
        MethodInfo ends = AccessTools.Method(typeof(LeftoversCleared), "Postfix");
        CondOwner who = Thing("Skylar"); Set(who, "_objShip", mine);
        Action<string, bool> clear = (choice, cancelled) =>
        {
            Interaction ia = (Interaction)FormatterServices.GetUninitializedObject(typeof(Interaction)); ia.strName = choice; ia.objUs = who; ia.objThem = fridge;
            Gone.Clear(); Told.Clear();
            ends.Invoke(null, new object[] { ia, cancelled });
        };
        Func<string> inside = () => string.Join(" ", fridge.objContainer.ContainedCOs.Where(c => c.coStackHead == null).OrderBy(c => c.pairInventoryXY.y * 3 + c.pairInventoryXY.x)
            .Select(c => c.pairInventoryXY.x + "" + c.pairInventoryXY.y + ":" + c.StackCount + (fridge.objContainer.gridLayout.gridID[c.pairInventoryXY.x, c.pairInventoryXY.y] == c.strID ? "" : "?")).ToArray());
        Func<bool> sound = () => fridge.objContainer.ContainedCOs.All(c => !Gone.Contains(c)) && fridge.objContainer.GetCOs(true).All(c => c.objCOParent == fridge && !Gone.Contains(c) && (c.coStackHead == null || c.coStackHead.aStack.Contains(c)));
        string all = inside();
        clear(Leftovers.All, true); Check("called off half-way: nothing goes", Gone.Count == 0 && inside() == all && all == "00:2 10:1 20:2 01:4 11:1 21:1", all);
        clear(Leftovers.Spoiled, false);
        Check("Spoiled: the two that had turned, out of the middle and off the top of a stack", Gone.Count == 2 && Gone.Contains(mixed[1]) && Gone.Contains(mixed[3]), string.Join(" ", Gone.Select(g => g.strID)));
        Check("... the other two still stacked in the same slot, everything else untouched", inside() == "00:2 10:1 20:2 01:2 11:1 21:1" && sound(), inside());
        Check("... and a line in the log", Told.SequenceEqual(new[] { "Threw out 2 spoiled meals." }), string.Join("|", Told));
        clear(Leftovers.Spoiled, false); Check("again: nothing left to throw out, and nothing said", Gone.Count == 0 && Told.Count == 0);
        Age(fresh[0], 24.5);
        clear(Leftovers.Soon, false);
        Check("Eat Soon: those, the street food past its best, and one that has spoiled since", Gone.Count == 3 && new[] { mixed[2], street[0], fresh[0] }.All(Gone.Contains) && inside() == "00:2 10:1 20:1 01:1 11:1" && sound(), inside());
        clear(Leftovers.All, false);
        Check("All: fresh and freezer-burnt too; packaged meals and snacks stay", Gone.Count == 3 && inside() == "00:2 10:1" && sound() && Told.SequenceEqual(new[] { "Threw out 3 meals." }), inside() + " " + string.Join("|", Told));
        var last = Slot(fridge, 2, 2, Meal, Fresh, Fresh, Fresh, Fresh);
        clear(Leftovers.All, false); Check("a whole slot at once", Gone.Count == 4 && last.All(Gone.Contains) && inside() == "00:2 10:1" && sound(), inside());
        Slot(fridge, 2, 2, Meal, Bad);
        owned = false; clear(Leftovers.All, false); Check("the ship sold while they were at it: nothing goes", Gone.Count == 0); owned = true;
        var before = Slot(fridge, 0, 2, Meal, 23.9); before[0].mapGUIPropMaps["Larder"]["seen"] = (StarSystem.fEpoch - 3600.0 * 12).ToString(System.Globalization.CultureInfo.InvariantCulture);
        ((Dictionary<string, bool>)AccessTools.Field(typeof(Keeping), "Cold").GetValue(null))[fridge.strID] = true;       // a chilling fridge: 12 hours there age it 2.4
        clear(Leftovers.Spoiled, false); Check("ages are brought up to the moment first", Gone.Count == 2 && Gone.Contains(before[0]), Gone.Count.ToString());
        Check("no errors logged", errors.Count == 0, string.Join(" | ", errors.Distinct()));

        Console.WriteLine(failed == 0 ? "All " + passed + " leftover checks passed." : failed + " leftover checks FAILED, " + passed + " passed.");
        return failed == 0 ? 0 : 1;
    }

    private static void Set2(string field, object v) { AccessTools.Field(typeof(Plugin), field).SetValue(null, v); }
    private static void SetPlayer(CondOwner co)
    {
        FieldInfo f = AccessTools.Field(typeof(CrewSim), "coPlayer");
        if (f != null) { f.SetValue(null, co); return; }
        FieldInfo b = typeof(CrewSim).GetFields(Any).First(x => x.IsStatic && x.FieldType == typeof(CondOwner) && x.Name.IndexOf("coPlayer", StringComparison.OrdinalIgnoreCase) >= 0);
        b.SetValue(null, co);
    }
    private static void SetEpoch(double t)
    {
        FieldInfo f = AccessTools.Field(typeof(StarSystem), "fEpoch");
        if (f != null) f.SetValue(null, t); else AccessTools.PropertySetter(typeof(StarSystem), "fEpoch").Invoke(null, new object[] { t });
    }
}
