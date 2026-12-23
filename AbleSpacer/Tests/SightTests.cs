// Checks on looking out of windows (Torch/Game/Sights.cs): the action made from the game's own Admire and put on the game's own
// windows; every backdrop and homeworld in the game's data against the mod's tables; what counts as open space; and what a
// person gets for a first and a second look. The hooks are fitted by the real Harmony. Stood in for: the squares round a
// window, each person's homeworld, the menu's list, and the handing out of the walk; what would change a mood is written down.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using HarmonyLib;
using UnityEngine;
using AbleSpacer;
using Ostranauts.UI.Quickbar.Models;

internal static partial class LampTests
{
    private static readonly Dictionary<string, Tile> Grid = new Dictionary<string, Tile>();
    private static readonly Dictionary<string, JsonHomeworld> From = new Dictionary<string, JsonHomeworld>();
    private static readonly List<string> Felt = new List<string>(), Told = new List<string>(), Sent = new List<string>();
    private static readonly List<CondOwner> Blocked = new List<CondOwner>();
    private static List<AvailableActionDTO> menu;

    private static class SightStubs
    {
        internal static bool TileAt(float fX, float fY, ref Tile __result) { Grid.TryGetValue(fX + "/" + fY, out __result); return false; }
        internal static bool Docked(ref IReadOnlyList<Ship> __result) { __result = docked; return false; }
        internal static bool Home(CondOwner co, ref JsonHomeworld __result) { From.TryGetValue(co.strName, out __result); return false; }
        internal static bool Feel(string strDef, double dCoeff, ref string __result) { Felt.Add(strDef.Split('=')[0] + " " + dCoeff); __result = null; return false; }
        internal static bool Add(CondOwner __instance, string __0) { Felt.Add("+" + __0); return false; }
        internal static bool Log(string strMsg) { Told.Add(strMsg); return false; }
        internal static bool Menu(ref List<AvailableActionDTO> __result) { __result = menu; return false; }
        internal static bool Send(CondOwner co, CondOwner target, string name, ref bool __result) { __result = !Blocked.Contains(target); if (__result) Sent.Add(co.strName + " " + target.strID + " " + name); return false; }
        internal static bool Order(bool __runOriginal) { if (__runOriginal) Sent.Add("ordered"); return false; }     // this Harmony runs every prefix, even after one has said no
    }
    private static List<Ship> docked = new List<Ship>();

    private static void SightHooks(string root)
    {
        Console.WriteLine("V1. The action, on the game's own data");
        Engine();
        mono_add_internal_call("UnityEngine.Component::GetComponentFastPath_Injected", Marshal.GetFunctionPointerForDelegate(NoPart));
        Harmony mod = new Harmony("test.sights"), stubs = new Harmony("test.sights.stubs");
        Action<MethodBase, string> stub = (m, name) =>
        {
            if (m == null) throw new Exception("the game has no such routine for " + name);
            stubs.Patch(m, new HarmonyMethod((typeof(SightStubs).GetMethod(name, Any) ?? typeof(StrangerStubs).GetMethod(name, Any))) { priority = Priority.Last });
        };
        stub(AccessTools.Method(typeof(UnityEngine.Debug), "Log", new[] { typeof(object) }), "Skip");
        stub(AccessTools.Method(typeof(Words), "Parse"), "Skip");
        var file = Plugin.RestoreBatteriesBelow.ConfigFile;
        Plugin.GazeOut = file.Bind("Sights", "GazeOut", false);
        Plugin.GazeWhenIdle = file.Bind("Sights", "GazeWhenIdle", true);
        Plugin.FirstSightBonus = file.Bind("Sights", "FirstSightBonus", 3f);
        Plugin.BurnSafePlaces = file.Bind("Burns", "SafePlaces", true);
        Plugin.Enabled = file.Bind("General", "Enabled", true);

        var before = Snap();
        Sights.Make();
        CheckAll("switched off, nothing in the game's data changes", !Sights.Made && Snap().All(kv => before[kv.Key] == kv.Value));
        Plugin.GazeOut.Value = true;
        Sights.Make();
        var after = Snap();
        string[] changed = after.Where(kv => !before.ContainsKey(kv.Key) || before[kv.Key] != kv.Value).Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        string[] expected = { "action " + Sights.GazeIa, "condition " + Sights.Fresh, "loot CONDSocialGUIFilterDCs", "thing ItmWallWindow1x1", "thing ItmWallWindow1x1Sq" };
        CheckAll("only the two whole, fitted windows get it; besides them, one action, one status line and its place on the sheet are new", Sights.Made && changed.SequenceEqual(expected), string.Join(", ", changed));
        JsonInteraction gaze = DataHandler.dictInteractions[Sights.GazeIa];
        CheckAll("three minutes, no reply and nothing paid at the start; never remembered, so the game's idle choices do not pick it", gaze.fDuration == 0.05 && gaze.aInverse == null && gaze.LootCondsUs == null && gaze.bNoRemember && !gaze.bHumanOnly);
        CheckAll("anyone awake may; the test on the window takes both kinds, whole, and nothing else",
            DataHandler.dictCTs.ContainsKey(gaze.CTTestUs) && Accepted(gaze.CTTestThem).Except(new[] { "ItmWallWindow1x1Patch", "ItmWallWindow1x1SqPatch" }).SequenceEqual(new[] { "ItmWallWindow1x1", "ItmWallWindow1x1Sq" }), string.Join(", ", Accepted(gaze.CTTestThem)));

        Console.WriteLine("V2. The tables against the game's data");
        var worlds = new Dictionary<string, JsonHomeworld>();
        Read(root, "homeworlds", worlds);
        string[] unknown = worlds.Values.Where(w => !Sights.Home.ContainsKey(w.strName)).Select(w => w.strName).ToArray();
        CheckAll("all " + worlds.Count + " homeworlds are in the table", worlds.Count >= 21 && unknown.Length == 0, string.Join(", ", unknown));
        CheckAll("... and every sight they grew up with is one of the sights", Sights.Home.Values.SelectMany(v => v).All(Sights.Names.ContainsKey), string.Join(", ", Sights.Home.Values.SelectMany(v => v).Where(v => !Sights.Names.ContainsKey(v))));
        var drops = new HashSet<string>();
        foreach (string f in Directory.GetFiles(Path.Combine(root, "parallax"), "*.json", SearchOption.AllDirectories))
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), "\"strName\"\\s*:\\s*\"([^\"]+)\"")) drops.Add(m.Groups[1].Value);
        string[] missing = Sights.Names.Keys.Where(k => k != "GanymedeSurface" && !drops.Contains(k)).ToArray(), plain = drops.Where(d => !Sights.Names.ContainsKey(d)).OrderBy(d => d, StringComparer.Ordinal).ToArray();
        CheckAll("every sight is a backdrop the game has", missing.Length == 0, string.Join(", ", missing));
        CheckAll("the backdrops that are not sights: blank ones and the insides of stations", plain.All(d => d == "Blank" || d == "MarsSub" || d.EndsWith("Interior")), string.Join(", ", plain));
        Func<string, string, bool> grew = (home, sight) => Sights.Grew(worlds[home], sight);
        CheckAll("anyone from Venus has seen Venus, both ways, and not Mars", new[] { "VNCA", "VCBR", "VENC" }.All(h => grew(h, "VenusGrav") && grew(h, "VenusAtmosphere") && !grew(h, "MarsGrav") && !grew(h, "DeepSpace")));
        CheckAll("K-Leg and the Flotilla know the Boneyard; those born aboard ship know open space; Europa and Ganymede know Jupiter",
            grew("OKLG", "OKLGBoneyard") && grew("OFLT", "OKLGBoneyard") && !grew("OKLG", "VenusGrav") && grew("OXXX", "DeepSpace") && grew("OYYY", "DeepSpace") && grew("JPTN", "JupiterGrav") && grew("JFTS", "JupiterGrav") && !grew("JPTN", "SaturnGrav"));
        JsonHomeworld added = new JsonHomeworld { strName = "XNEW", strATCCode = "XNEW", strColonyName = "New Town, Venus" };
        CheckAll("a homeworld from another mod goes by its world's name", Sights.Grew(added, "VenusGrav") && !Sights.Grew(added, "EarthGrav") && !Sights.Grew(new JsonHomeworld(), "VenusGrav") && !Sights.Grew(null, "VenusGrav"));

        Console.WriteLine("V3. What is a window on open space: the real Harmony on the game's real routines");
        foreach (Type t in new[] { typeof(GazeOffered), typeof(GazeOrdered), typeof(GazeEnded) })
        {
            string why = null;
            try { mod.CreateClassProcessor(t).Patch(); } catch (Exception e) { why = e.Message; }
            Check("Harmony fits " + t.Name + " to the game's routine", why == null, why);
        }
        stub(AccessTools.Method(typeof(Ship), "GetTileAtWorldCoords1"), "TileAt");
        stub(AccessTools.Method(typeof(Ship), "GetAllDockedShips"), "Docked");
        stub(AccessTools.Method(typeof(Ship), "GetCOs", new[] { typeof(CondTrigger), typeof(bool), typeof(bool), typeof(bool) }), "Found");
        stub(AccessTools.Method(typeof(Sights), "HomeOf"), "Home");
        stub(AccessTools.Method(typeof(CondOwner), "ParseCondEquation"), "Feel");
        foreach (MethodInfo m in typeof(CondOwner).GetMethods(Any).Where(m => m.Name == "AddCondAmount")) stub(m, "Add");
        stub(AccessTools.Method(typeof(CondOwner), "LogMessage"), "Log");
        stub(AccessTools.Method(typeof(CrewSim), "GetAvailActionsForCO"), "Menu");
        stub(AccessTools.Method(typeof(Duties), "Queue"), "Send");
        stub(AccessTools.Method(typeof(RadialContextMenuObject), "ProcessInteraction", new[] { typeof(Interaction) }), "Order");

        Func<string, Ship> ship = id => { Ship s = (Ship)FormatterServices.GetUninitializedObject(typeof(Ship)); Set(s, "strRegID", id); return s; };
        Ship mine = ship("O-MINE");
        Func<bool, string, Tile> square = (part, cond) =>
        {
            Tile t = Alive<Tile>();
            AccessTools.Property(typeof(Tile), "IsShipTileOrSub").GetSetMethod(true).Invoke(t, new object[] { part });
            CondOwner props = Alive<CondOwner>(); props.mapConds = new Dictionary<string, Condition>();
            if (cond != null) Give(props, cond, 1.0);
            Set(t, "_coProps", props);
            return t;
        };
        Action<Tile, Tile, Tile, Tile> round = (e, w, n, s) => { Grid.Clear(); Grid["1/0"] = e; Grid["-1/0"] = w; Grid["0/1"] = n; Grid["0/-1"] = s; };
        Func<string, CondOwner> pane = def => { CondOwner w = Thing(def); Set(w, "_objShip", mine); return w; };
        CondOwner window = pane("ItmWallWindow1x1"), other = pane("ItmWallWindow1x1Sq");
        Tile floor = square(true, "IsFloor"), wall = square(true, "IsWall"), space = square(false, null), truss = square(true, "IsEVATile");
        round(space, floor, wall, wall);
        CheckAll("wall, window, wall with a room inside and nothing outside: yes, for both kinds", Sights.Faces(window) && Sights.Faces(other));
        round(null, floor, wall, wall); CheckAll("... at the very edge of the ship's grid too", Sights.Faces(window));
        round(truss, floor, wall, wall); CheckAll("... and with a grating outside", Sights.Faces(window));
        round(floor, floor, wall, wall); CheckAll("between two rooms, or with a docked ship against it: no", !Sights.Faces(window));
        round(space, floor, wall, wall);
        CheckAll("a broken, patched or loose window: no", !Sights.Faces(pane("ItmWallWindow1x1Dmg")), !Sights.Faces(pane("ItmWallWindow1x1Patch")), !Sights.Faces(pane("ItmWallWindow1x1Loose")));

        FieldInfo drawn = AccessTools.Field(typeof(ParallaxController), "ActiveParallax");
        Action<string> outside = v => drawn.SetValue(null, v);
        Func<string, AvailableActionDTO> entry = name => { Interaction ia = (Interaction)FormatterServices.GetUninitializedObject(typeof(Interaction)); ia.strName = name; return new AvailableActionDTO(ia, false); };
        Func<string> offered = () => { menu = new List<AvailableActionDTO> { entry("CancelAction"), entry(Sights.GazeIa) }; return string.Join(" ", CrewSim.GetAvailActionsForCO(null, window).Select(a => a.Ia.strName)); };
        outside("VenusGrav"); CheckAll("the menu offers it there", offered() == "CancelAction " + Sights.GazeIa);
        outside("Blank"); CheckAll("... not with a blank backdrop (docked at K-Leg), and the rest of the menu stays", offered() == "CancelAction");
        outside(null); CheckAll("... nor before there is one", offered() == "CancelAction");
        outside("VenusGrav"); round(floor, floor, wall, wall); CheckAll("... nor at a window between rooms", offered() == "CancelAction");
        round(space, floor, wall, wall);

        Console.WriteLine("V4. First and second looks");
        Func<string, string, CondOwner> person = (name, home) =>
        {
            CondOwner c = Alive<CondOwner>();
            c.strName = c.strCODef = c.strNameFriendly = name; Set(c, "_strID", name); c.mapConds = new Dictionary<string, Condition>(); Set(c, "_objShip", mine); c.tf = Alive<Transform>();
            From[name] = home == null ? null : worlds[home];
            return c;
        };
        CondOwner skylar = person("Skylar", "OKLG"), venusian = person("Vera", "VCBR"), nobody = person("Robot", null);
        MethodInfo ends = AccessTools.Method(typeof(GazeEnded), "Postfix");
        Func<CondOwner, bool, string> look = (who, cancelled) =>
        {
            Interaction ia = (Interaction)FormatterServices.GetUninitializedObject(typeof(Interaction)); ia.strName = Sights.GazeIa; ia.objUs = who; ia.objThem = window;
            Felt.Clear(); Told.Clear();
            ends.Invoke(null, new object[] { ia, cancelled });
            return string.Join(", ", Felt);
        };
        string plainLook = string.Join(", ", DataHandler.dictLoot[Sights.Beauty].aCOs.Select(l => l.Split('=')[0] + " 1"));
        const string FirstLook = "IsDecorCooldown 1, -StatMeaning 3, -StatPrivacy 3, -StatSecurity 3, RecentlyAdmire 1, +" + Sights.Fresh;
        CheckAll("called off half-way: nothing", look(skylar, true) == "" && Sights.New(skylar, "VenusGrav"));
        string got = look(skylar, false);
        CheckAll("Skylar, from K-Leg, sees Venus: three times what the game gives for a planter, without its cost, and a line in the log", got == FirstLook && Told.Count == 1 && Told[0] == "Skylar sees Venus from orbit for the first time.", got + " | " + string.Join(" ", Told));
        got = look(skylar, false);
        CheckAll("again: exactly what the game gives for a planter, and no line", got == plainLook && Told.Count == 0, got);
        got = look(venusian, false);
        CheckAll("Vera, from Venus, has seen it already: an ordinary view from the start", got == plainLook && Told.Count == 0, got);
        CheckAll("... and Skylar's memory is Skylar's own", !Sights.New(skylar, "VenusGrav") && Sights.New(nobody, "VenusGrav") && skylar.mapGUIPropMaps[Sights.Key].ContainsKey("VenusGrav") && venusian.mapGUIPropMaps == null);
        Give(skylar, Sights.Rested, 1.0); Give(venusian, Sights.Rested, 1.0);
        CheckAll("within the half hour an ordinary view gives nothing", look(skylar, false) == "" && look(venusian, false) == "");
        outside("VenusAtmosphere");
        CheckAll("... but Venus up close, new to Skylar, does not wait; Vera has seen that too", look(skylar, false) == FirstLook && look(venusian, false) == "");
        outside("MHNGInterior");
        CheckAll("the inside of a station is never a first", !Sights.New(skylar, "MHNGInterior"));
        outside("Blank"); CheckAll("the view gone by the time they look: nothing", look(nobody, false) == "");
        outside("MarsSurface"); CheckAll("the ground at Tharsis is Mars, at Fort Simpson Ganymede", Sights.Outside(mine) == "MarsSurface" && Sights.Outside(ship("JFTS")) == "GanymedeSurface");
        docked = new List<Ship> { ship("JFTS_CTR") }; CheckAll("... docked there too", Sights.Outside(mine) == "GanymedeSurface"); docked = new List<Ship>();
        Plugin.FirstSightBonus.Value = 5f; outside("EarthGrav");
        CheckAll("the bonus is a setting", look(nobody, false).Contains("-StatMeaning 5")); Plugin.FirstSightBonus.Value = 3f;

        Console.WriteLine("V5. Told to, and going by themselves");
        RadialContextMenuObject button = Alive<RadialContextMenuObject>();
        Func<CondOwner, string, bool> order = (who, name) =>
        {
            Interaction ia = (Interaction)FormatterServices.GetUninitializedObject(typeof(Interaction)); ia.strName = name; ia.objUs = who; ia.objThem = window;
            Sent.Clear(); Told.Clear(); AccessTools.Method(typeof(RadialContextMenuObject), "ProcessInteraction", new[] { typeof(Interaction) }).Invoke(button, new object[] { ia }); return Sent.Count == 1;
        };
        outside("VenusGrav");
        CheckAll("told to look at the same view within the half hour, they say so and stay put", !order(skylar, Sights.GazeIa) && Told.Count == 1);
        CheckAll("... any other order goes through", order(skylar, "ACTWalk") && Told.Count == 0);
        outside("MarsGrav"); CheckAll("... and so does a sight they have not seen", order(skylar, Sights.GazeIa) && Told.Count == 0);

        CondOwner second = pane("ItmWallWindow1x1");
        onShips = new List<CondOwner> { window, second };
        Func<CondOwner, bool, string> go = (who, onlyNew) => { Sent.Clear(); bool went = Sights.Go(who, onlyNew); if (went != (Sent.Count == 1)) throw new Exception("said one thing and did another"); return went ? Sent[0] : null; };
        CheckAll("idle, with Mars outside for the first time: off to the nearest window, half hour or not", go(skylar, true) == "Skylar " + window.strID + " " + Sights.GazeIa);
        Blocked.Add(window); CheckAll("... the next one if they cannot get to that", go(skylar, true) == "Skylar " + second.strID + " " + Sights.GazeIa);
        Blocked.Add(second); CheckAll("... nowhere if they can get to neither, and they do not try again at once", go(skylar, true) == null);
        Blocked.Clear(); CheckAll("... even with the way clear again", go(skylar, true) == null);
        StarSystem.fEpoch += 601.0; CheckAll("... until ten minutes later", go(skylar, true) != null);
        outside("VenusGrav"); venusian.mapConds.Remove(Sights.Rested);
        CheckAll("Vera does not hurry to look at Venus", go(venusian, true) == null);
        CheckAll("... but goes for the view when there is nothing else to do", go(venusian, false) != null);
        Give(venusian, "DcMeaning01", 1.0); CheckAll("... not when nothing is missing", go(venusian, false) == null); venusian.mapConds.Remove("DcMeaning01");
        Give(venusian, Sights.Rested, 1.0); CheckAll("... nor within the half hour", go(venusian, false) == null); venusian.mapConds.Remove(Sights.Rested);
        Give(venusian, "IsInCombat", 1.0); CheckAll("nobody in a fight goes", go(venusian, false) == null); venusian.mapConds.Remove("IsInCombat");
        Uniform.Raise(mine); CheckAll("nor in an emergency", go(venusian, false) == null && go(nobody, true) == null); StarSystem.fEpoch += 1e6;
        outside("Blank"); CheckAll("nor with nothing to see", go(nobody, true) == null && go(nobody, false) == null);
        outside("MarsGrav"); round(floor, floor, wall, wall); CheckAll("nor to a window that looks into a room", go(nobody, true) == null); round(space, floor, wall, wall); StarSystem.fEpoch += 601.0;
        Plugin.GazeWhenIdle.Value = false; CheckAll("GazeWhenIdle off: only when told", go(nobody, true) == null && order(nobody, Sights.GazeIa)); Plugin.GazeWhenIdle.Value = true;
        Plugin.GazeOut.Value = false; CheckAll("GazeOut off: not offered, nobody goes, nothing gained", offered() == "CancelAction" && go(nobody, true) == null && look(nobody, false) == ""); Plugin.GazeOut.Value = true;
        CheckAll("it is one of the mod's own pastimes: work, a burn or a change of dress ends it, and a failed walk is backed off", Duties.Category(Sights.GazeIa) == Duties.View);
    }
}
