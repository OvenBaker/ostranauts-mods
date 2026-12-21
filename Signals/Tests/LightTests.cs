using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Ostranauts.Trading;

// Signals 0.9.0: a colour light's emergency input. The game's own data files are read with the game's own loader
// (DataHandler.JsonToData), and the mod's own code (from the built DLL) is asked about them. What is checked:
//   1 The input's picker: which kinds of thing in the game it offers, against what the light accepts, and against
//     what a pump's input offers.
//   2 What each kind of source can say, and what a newly wired one starts on.
//   3 Saved settings: a light wired to a Signal Box before 0.9.0 still reads "the box's signal is on"; a pick is
//     kept, dropped when the source changes, and ignored when the source no longer offers it.
//   4 APPLY TO ROOM and APPLY TO SHIP: which lights they set, and that only the input is changed.
internal static class LightTests
{
    private static int passed, failed;
    private static Type emgy, sig, spot;

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) { passed++; Console.WriteLine("  pass  " + name); }
        else { failed++; Console.WriteLine("  FAIL  " + name + (detail == null ? "" : ": " + detail)); }
    }

    private static void Read<T>(string folder, Dictionary<string, T> into)
    {
        if (!Directory.Exists(folder)) return;
        foreach (string f in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            DataHandler.JsonToData(f, into);
    }

    private static object Call(Type t, string name, params object[] args)
    {
        MethodInfo m = t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .First(x => x.Name == name && x.GetParameters().Length == args.Length);
        return m.Invoke(null, args);
    }

    private static T Get<T>(Type t, string name)
    {
        PropertyInfo p = t.GetProperty(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (p != null) return (T)p.GetValue(null, null);
        FieldInfo f = t.GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        return (T)(f.IsLiteral ? f.GetRawConstantValue() : f.GetValue(null));
    }

    private static string Join(IEnumerable<string> s) { return s == null ? "(none)" : "[" + string.Join(", ", s.ToArray()) + "]"; }
    private static bool Same(string[] a, params string[] b) { return a != null && a.SequenceEqual(b); }

    private static string[] EmgyOffers(DataCO co) { Func<string, bool> has = co.HasCond; return (string[])Call(emgy, "OfferedBy", has); }
    private static string[] PumpOffers(DataCO co) { Func<string, bool> has = co.HasCond; return (string[])Call(sig, "OfferedBy", has); }
    private static string Default(string[] offered) { return (string)Call(emgy, "Default", new object[] { offered }); }

    private static object Spot(string id, object room, bool installed = true, bool colourLight = true)
    {
        object s = Activator.CreateInstance(spot);
        spot.GetField("Id").SetValue(s, id);
        spot.GetField("Room").SetValue(s, room);
        spot.GetField("Installed").SetValue(s, installed);
        spot.GetField("ColourLight").SetValue(s, colourLight);
        return s;
    }

    private static List<string> Targets(string self, object room, bool ship, params object[] spots)
    {
        IList list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(spot));
        foreach (object s in spots) list.Add(s);
        return (List<string>)Call(emgy, "Targets", self, room, ship, list);
    }

    private static Dictionary<string, string> Settings(params string[] pairs)
    {
        Dictionary<string, string> map = new Dictionary<string, string>();
        for (int i = 0; i + 1 < pairs.Length; i += 2) map[pairs[i]] = pairs[i + 1];
        return map;
    }

    private static int Main(string[] args)
    {
        if (args.Length < 2) { Console.WriteLine("usage: light-tests.exe <Signals.dll> <StreamingAssets/data>"); return 2; }
        Assembly mod = Assembly.LoadFrom(args[0]);
        emgy = mod.GetType("Signals.Emgy", true);
        sig = mod.GetType("Signals.Sig", true);
        spot = mod.GetType("Signals.Emgy+Spot", true);

        Dictionary<string, JsonCondOwner> cos = new Dictionary<string, JsonCondOwner>();
        Dictionary<string, CondTrigger> cts = new Dictionary<string, CondTrigger>();
        Read(Path.Combine(args[1], "condowners"), cos);
        Read(Path.Combine(args[1], "condtrigs"), cts);
        DataHandler.dictConds = new Dictionary<string, JsonCond>();   // the triggers' failure text looks names up here
        DataHandler.dictCTs = cts;
        Console.WriteLine("Read " + cos.Count + " kinds of thing and " + cts.Count + " tests from " + args[1]);

        Dictionary<string, DataCO> data = cos.Where(kv => kv.Value != null).ToDictionary(kv => kv.Key, kv => new DataCO(kv.Value));
        Func<string, DataCO> co = name => { DataCO d; return data.TryGetValue(name, out d) ? d : null; };

        // 1 The picker.
        Console.WriteLine("1 The emergency input's picker");
        CondTrigger picker = Get<CondTrigger>(emgy, "Sources");
        CondTrigger pump = Get<CondTrigger>(sig, "Sources");
        Func<DataCO, bool> shown = d => d != null && picker.TriggeredDataCO(d, false);
        foreach (string n in new[] { "ItmAlarmO2Off", "ItmAlarmCO2OnR", "ItmAlarmTempOff", "ItmStationNav", "ItmDockSys03Closed", "ItmDoor01Closed",
                                     "ItmElectricalBox01", "ItmElectricalBox01Off", "ItmElectricalBox01Dmg" })
            Check("offers " + n, co(n) != null && shown(co(n)), co(n) == null ? "not in the game's data" : null);
        foreach (string n in new[] { "ItmElectricalBox01Loose", "ItmElectricalBox01DmgLoose", "ItmLitCeiling1x1Custom", "ItmLitWall1x0Custom", "ItmLitCeiling1x1OffCustom" })
            Check("does not offer " + n, co(n) != null && !shown(co(n)), co(n) == null ? "not in the game's data" : null);
        // What the picker shows is exactly what the light takes (on its own ship): any source a pump can take, and an installed Signal Box.
        List<string> showsUnusable = new List<string>(), hidesUsable = new List<string>();
        foreach (KeyValuePair<string, DataCO> kv in data)
        {
            bool takes = EmgyOffers(kv.Value) != null && !(kv.Value.HasCond("IsElectricalBox") && !kv.Value.HasCond("IsInstalled"));
            bool shows = shown(kv.Value);
            if (shows && !takes) showsUnusable.Add(kv.Key);
            if (takes && !shows) hidesUsable.Add(kv.Key);
        }
        Check("the picker shows only what the light takes", showsUnusable.Count == 0, Join(showsUnusable));
        Check("the picker shows everything the light takes", hidesUsable.Count == 0, Join(hidesUsable));
        List<string> pumpOnly = data.Where(kv => pump.TriggeredDataCO(kv.Value, false) && !shown(kv.Value)).Select(kv => kv.Key).ToList();
        Check("everything a pump's input offers, the light's offers too", pumpOnly.Count == 0, Join(pumpOnly));
        int boxes = data.Count(kv => shown(kv.Value) && kv.Value.HasCond("IsElectricalBox"));
        Check("installed Signal Boxes are offered (3 kinds)", boxes == 3, boxes.ToString());

        // 2 What each source can say, and where a new one starts.
        Console.WriteLine("2 Readings and their starting pick");
        Action<string, string[], string> kind = (n, says, start) =>
        {
            string[] offered = co(n) != null ? EmgyOffers(co(n)) : null;
            Check(n + " says " + Join(says), Same(offered, says), Join(offered));
            Check(n + " starts on " + start, Default(offered) == start, Default(offered));
        };
        kind("ItmAlarmO2Off", new[] { "trip", "clear" }, "trip");
        kind("ItmAlarmTempOff", new[] { "cold", "fine", "warm" }, "warm");
        kind("ItmStationNav", new[] { "dock", "prox" }, "prox");
        kind("ItmDockSys03Closed", new[] { "out", "vac" }, "vac");
        kind("ItmDoor01Closed", new[] { "out", "vac" }, "vac");
        kind("ItmElectricalBox01", new[] { "on" }, "on");
        Check("a light is not a source", co("ItmLitCeiling1x1Custom") != null && EmgyOffers(co("ItmLitCeiling1x1Custom")) == null);
        Check("a pump's input still takes no Signal Box", co("ItmElectricalBox01") != null && PumpOffers(co("ItmElectricalBox01")) == null);
        Check("a pump's input still reads an alarm as before", co("ItmAlarmO2Off") != null && Same(PumpOffers(co("ItmAlarmO2Off")), "trip", "clear"));
        Check("the box's reading is lettered SIGNAL ON", (string)Call(sig, "Label", "on") == "SIGNAL ON");
        Check("no source, no reading", Default(null) == null);

        // 3 Saved settings.
        Console.WriteLine("3 Saved settings");
        string boxKey = Get<string>(emgy, "BoxKey"), pickKey = Get<string>(emgy, "PickKey"), normalKey = Get<string>(emgy, "NormalKey");
        Check("the source is still saved as sigEmgy, the colour as sigNormal, in Electrical",
            boxKey == "sigEmgy" && normalKey == "sigNormal" && Get<string>(emgy, "MapKey") == "Electrical", boxKey + " " + normalKey);
        string[] box = Get<string[]>(sig, "Box"), alarm = co("ItmAlarmO2Off") != null ? EmgyOffers(co("ItmAlarmO2Off")) : null;
        Func<Dictionary<string, string>, string[], string> saying = (m, o) => (string)Call(emgy, "Saying", m, o);
        Check("a light saved by 0.8 with a Signal Box listens for its signal", saying(Settings("sigEmgy", "box1", "sigNormal", "ItmLitCeiling1x1Custom"), box) == "on");
        Check("a saved pick is kept", saying(Settings(boxKey, "a1", pickKey, "clear"), alarm) == "clear");
        Check("a pick the source does not offer falls back to its starting one", saying(Settings(boxKey, "a1", pickKey, "on"), alarm) == "trip");
        Check("a box ignores a stray pick", saying(Settings(boxKey, "b1", pickKey, "cold"), box) == "on");

        Dictionary<string, string> m1 = Settings(boxKey, "a1", pickKey, "clear", normalKey, "ItmLitCeiling1x1Custom", "strInput01", "x");
        Call(emgy, "Rewire", m1, "a1");
        Check("wiring the same source again keeps its pick", m1[boxKey] == "a1" && m1[pickKey] == "clear");
        Call(emgy, "Rewire", m1, "a2");
        Check("a new source drops the old pick", m1[boxKey] == "a2" && !m1.ContainsKey(pickKey));
        Check("rewiring leaves the light's other settings", m1[normalKey] == "ItmLitCeiling1x1Custom" && m1["strInput01"] == "x");
        Call(emgy, "Unwire", m1);
        Check("unwiring takes out the source and pick only", !m1.ContainsKey(boxKey) && !m1.ContainsKey(pickKey) && m1[normalKey] == "ItmLitCeiling1x1Custom" && m1["strInput01"] == "x");

        // 4 APPLY TO ROOM and APPLY TO SHIP.
        Console.WriteLine("4 Apply to room and ship");
        object galley = new object(), bridge = new object();
        object[] ship =
        {
            Spot("me", galley), Spot("g1", galley), Spot("g2", galley), Spot("b1", bridge),
            Spot("gLoose", galley, installed: false), Spot("gPlain", galley, colourLight: false), Spot("nowhere", null), Spot("g1", galley),
        };
        Check("room: the other installed colour lights in the compartment", Join(Targets("me", galley, false, ship)) == Join(new[] { "g1", "g2" }), Join(Targets("me", galley, false, ship)));
        Check("ship: every other installed colour light", Join(Targets("me", null, true, ship)) == Join(new[] { "g1", "g2", "b1", "nowhere" }), Join(Targets("me", null, true, ship)));
        Check("room, for a light in no compartment: none", Targets("me", null, false, ship).Count == 0);
        Check("a ship with no other lights: none", Targets("me", galley, true, Spot("me", galley)).Count == 0);

        Dictionary<string, string> other = Settings(boxKey, "old", pickKey, "cold", normalKey, "ItmLitCeiling1x1OrangeCustom", "strInput01", "x");
        Call(emgy, "GiveInput", other, "a1", "trip");
        Check("a light given the input has its source and reading", other[boxKey] == "a1" && other[pickKey] == "trip");
        Check("and keeps its colour and other settings", other[normalKey] == "ItmLitCeiling1x1OrangeCustom" && other["strInput01"] == "x" && other.Count == 4);
        Dictionary<string, string> untouched = Settings(boxKey, "old");
        Call(emgy, "GiveInput", untouched, null, "trip");
        Call(emgy, "GiveInput", untouched, "a1", null);
        Check("nothing to give leaves a light as it was", untouched[boxKey] == "old" && untouched.Count == 1);
        Check("the log says how many lights were set", (string)Call(emgy, "Reported", 4, false) == "Emergency input set on 4 other lights in this room."
            && (string)Call(emgy, "Reported", 1, true) == "Emergency input set on 1 other light on this ship.", (string)Call(emgy, "Reported", 1, true));
        Check("and says so when there were none", (string)Call(emgy, "Reported", 0, false) == "No other colour lights in this room to set.");

        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
