using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Ostranauts.Core;
using Ostranauts.Electrical;
using Ostranauts.Objectives;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Vectrosity;

namespace Signals
{
    /// <summary>
    /// Signals, part one: tunable pressure alarms.
    /// A plate bolted beside the panel of the O2, N2 and CO2 alarms carries a slider for the trip
    /// point, a hysteresis knob (how far the reading must recover before the alarm clears), a
    /// trip-direction switch and an alert switch.
    /// </summary>
    [BepInPlugin(Guid, "Signals", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.signals";
        public const string Version = "0.9.4";

        internal static ManualLogSource Log;
        internal static ConfigEntry<float> OutsideKpa, BoxScale;
        internal static ConfigEntry<bool> EmgyPanel, ShowWired;

        private void Awake()
        {
            Log = Logger;
            OutsideKpa = Config.Bind("Sources", "OutsidePressure", 5f,
                new ConfigDescription("A door's \"pressure outside\" signal is on at or above this many kPa on its far side, and its \"vacuum outside\" signal is on below it.", new AcceptableValueRange<float>(0.1f, 100f)));
            BoxScale = Config.Bind("Panels", "SignalBoxScale", 0.6f,
                new ConfigDescription("Size of the Signal Box panel, as a share of the size the game draws it (which fills the screen). 1 = as the game has it.", new AcceptableValueRange<float>(0.3f, 1f)));
            ShowWired = Config.Bind("Picker", "ShowWired", true,
                "While picking a source for a device, a Signal Box or a light, a green line runs to what it is already wired to.");
            EmgyPanel = Config.Bind("Lights", "EmergencyPanel", true,
                "Colour-setting lights get a control panel with power and colour switches and an emergency input: wire it to an alarm, thermostat, nav station, door, exterior airlock or Signal Box, and while the signal you choose is on the light shows red. Takes effect on the next start of the game.");
            // Each hook is applied on its own, so that one the game no longer has (after an update)
            // costs only that part of the mod and says which.
            Harmony harmony = new Harmony(Guid);
            int failed = 0;
            foreach (Type type in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { harmony.CreateClassProcessor(type).Patch(); }
                catch (Exception e)
                {
                    failed++;
                    Log.LogError("Part unavailable (" + type.Name + "): the game has changed under it. " + e.Message);
                }
            }
            Log.LogInfo("Signals " + Version + " loaded" + (failed > 0 ? " with " + failed + " part(s) unavailable." : "."));
        }

        private float _nextFeed;

        private void Update()
        {
            if (Time.unscaledTime < _nextFeed) return;
            _nextFeed = Time.unscaledTime + 0.5f;
            try { Feed.Tick(); }
            catch (Exception e) { Once("Feeding the signal boxes failed", e); }
            try { Emgy.Tick(); }
            catch (Exception e) { Once("Running the emergency lights failed", e); }
        }

        private static readonly HashSet<string> Reported = new HashSet<string>();

        /// <summary>Reports a fault once per place it happens, so a broken part cannot flood the log every tick.</summary>
        internal static void Once(string what, Exception e)
        {
            if (Reported.Add(what)) Log.LogError(what + " (reported once): " + e);
        }
    }

    /// <summary>What a stock alarm measures, its slider scale and where its controls start.</summary>
    public class AlarmSpec
    {
        public string Stat;             // the room's partial-pressure stat this alarm reads
        public string Title;            // for alert text: "Low <Title> alert", "...detected <Title> below..."
        public bool DefaultLow;         // the alarm's usual direction: true = trips when the reading falls
        public bool Thermo;             // a thermostat: three states either side of a target, no alert
        public string Unit = "kPa";
        public float DefRange, DefReset;        // thermostat only
        public float Min, Max, Tick, Step, Fine;    // slider scale
        public int NumberEvery;         // print a number under every n-th tick
        public float DefSet;            // default trip point
        public float[] Bands;           // the hysteresis knob's positions, kPa
        public int DefBand;             // default knob position

        private static readonly Dictionary<string, AlarmSpec> Table = new Dictionary<string, AlarmSpec>
        {
            { "TIsGasPressureSafeO2", new AlarmSpec { Stat = "StatGasPpO2", Title = "O2 pressure", DefaultLow = true,
                Max = 40f, Tick = 5f, NumberEvery = 2, Step = 1f, Fine = 0.1f, DefSet = 19f, Bands = new[] { 0f, 1f, 2f, 4f }, DefBand = 2 } },
            { "TIsGasPressureSafeN2", new AlarmSpec { Stat = "StatGasPpN2", Title = "N2 pressure", DefaultLow = true,
                Max = 120f, Tick = 10f, NumberEvery = 2, Step = 5f, Fine = 1f, DefSet = 70f, Bands = new[] { 0f, 2f, 5f, 10f }, DefBand = 2 } },
            { "TIsGasPressureSafeCO2", new AlarmSpec { Stat = "StatGasPpCO2", Title = "CO2", DefaultLow = false,
                Max = 5f, Tick = 0.5f, NumberEvery = 2, Step = 0.1f, Fine = 0.01f, DefSet = 0.3f, Bands = new[] { 0f, 0.05f, 0.1f, 0.2f }, DefBand = 2 } },
        };

        /// <summary>
        /// The thermostat: a midpoint, a deadband centred on it (full width), and a reset. It reads too cold
        /// below midpoint - range and too warm above midpoint + range, and goes back to fine once
        /// the room has come back inside the range by the reset amount. The defaults are the
        /// game's own behaviour: fine from 296 to 299 K with no reset margin.
        /// </summary>
        public static readonly AlarmSpec Thermostat = new AlarmSpec { Thermo = true, Unit = "K", Stat = "StatGasTemp", Title = "temperature",
            Min = 273f, Max = 323f, DefSet = 297.5f, DefRange = 3f, DefReset = 0f, Bands = new[] { 0f }, DefBand = 0 };
        public const float SetStep = 0.1f, RangeStep = 0.5f, RangeMin = 1f, RangeMax = 20f;

        public static AlarmSpec For(string ctClear)
        {
            AlarmSpec s;
            return ctClear != null && Table.TryGetValue(ctClear, out s) ? s : null;
        }

        /// <summary>The spec for an alarm item, or null if this is not an alarm the mod tunes.</summary>
        public static AlarmSpec For(CondOwner co)
        {
            if (co == null || !co.HasCond("IsAlarm2")) return null;
            if (co.HasCond("IsAlarmTemp")) return co.GetComponent<global::Sensor>() != null ? Thermostat : null;
            GasPressureSense sense = co.GetComponent<GasPressureSense>();
            if (sense == null) return null;
            return For(Traverse.Create(sense).Field("strCTClear").GetValue<string>());
        }
    }

    /// <summary>One alarm's tuning, as stored in its panel settings. A missing key means the default.</summary>
    public class Tuning
    {
        public const string PanelKey = "Panel A";
        public const string KeySet = "sigSet", KeyBand = "sigBand", KeyDir = "sigDir", KeyAlert = "sigAlert";
        public const string KeyRange = "sigRange", KeyReset = "sigReset";
        // Keys written by builds before 0.2.0 (two-handle slider, total-pressure option). Ignored and cleared.
        private static readonly string[] OldKeys = { "sigLo", "sigHi", "sigSense" };

        public float Set;       // trip point, kPa
        public int Band;        // hysteresis knob position, an index into AlarmSpec.Bands
        public bool Low;        // true: trips when the reading falls; false: trips when it rises
        public bool Alert;      // raise the on-screen alert when tripping
        public float Range, Reset;      // thermostat only, K

        public static Tuning Read(Dictionary<string, string> map, AlarmSpec spec)
        {
            Tuning t = new Tuning { Set = spec.DefSet, Band = spec.DefBand, Low = spec.DefaultLow, Alert = true, Range = spec.DefRange, Reset = spec.DefReset };
            if (map == null) return t;
            string s;
            float f;
            int n;
            if (map.TryGetValue(KeySet, out s) && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                t.Set = Mathf.Clamp(f, spec.Min, spec.Max);
            if (map.TryGetValue(KeyBand, out s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n))
                t.Band = Mathf.Clamp(n, 0, spec.Bands.Length - 1);
            if (map.TryGetValue(KeyDir, out s)) { if (s == "low") t.Low = true; else if (s == "high") t.Low = false; }
            if (map.TryGetValue(KeyAlert, out s) && s == "off") t.Alert = false;
            if (spec.Thermo)
            {
                if (map.TryGetValue(KeyRange, out s) && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                    t.Range = Mathf.Clamp(f, AlarmSpec.RangeMin, AlarmSpec.RangeMax);
                if (map.TryGetValue(KeyReset, out s) && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                    t.Reset = Mathf.Clamp(f, 0f, t.Range * 0.5f);
            }
            return t;
        }

        public void Write(GUIData gui, AlarmSpec spec)
        {
            gui.SetPropMapData(KeySet, Mathf.Approximately(Set, spec.DefSet) ? null : Set.ToString("0.####", CultureInfo.InvariantCulture));
            gui.SetPropMapData(KeyBand, Band == spec.DefBand ? null : Band.ToString(CultureInfo.InvariantCulture));
            gui.SetPropMapData(KeyDir, Low == spec.DefaultLow ? null : (Low ? "low" : "high"));
            gui.SetPropMapData(KeyAlert, Alert ? null : "off");
            gui.SetPropMapData(KeyRange, !spec.Thermo || Mathf.Approximately(Range, spec.DefRange) ? null : Range.ToString("0.####", CultureInfo.InvariantCulture));
            gui.SetPropMapData(KeyReset, !spec.Thermo || Mathf.Approximately(Reset, spec.DefReset) ? null : Reset.ToString("0.####", CultureInfo.InvariantCulture));
            foreach (string key in OldKeys) gui.SetPropMapData(key, null);
        }

        /// <summary>True when nothing on the plate has been moved from where the mod puts it.</summary>
        public bool IsDefault(AlarmSpec spec)
        {
            return Alert && Low == spec.DefaultLow && Band == spec.DefBand && Mathf.Approximately(Set, spec.DefSet);
        }

        /// <summary>
        /// Alert wording. An alarm nobody has adjusted keeps the game's own text; anything
        /// reconfigured gets text in the same style, so it reads differently.
        /// </summary>
        public void AlertText(AlarmSpec spec, Interaction stock, out string title, out string desc)
        {
            if (IsDefault(spec) && !string.IsNullOrEmpty(stock.strTitle))
            {
                title = stock.strTitle;
                desc = stock.strDesc;
                return;
            }
            title = (Low ? "Low " : "High ") + spec.Title + " alert";
            desc = "Warning: Sensor has detected " + spec.Title + (Low ? " below" : " above") + " its set level.";
        }

        /// <summary>
        /// Thermostat: -1 too cold, 0 fine, +1 too warm, given the temperature and the state it is in now.
        /// It leaves "fine" when the room goes outside the deadband (its full width, centred on the midpoint), and returns to "fine"
        /// once the room is back inside that range by the reset amount (0 = at the edge, as stock).
        /// </summary>
        public int DecideThermo(double reading, int now)
        {
            double low = Set - Range * 0.5, high = Set + Range * 0.5;     // Range is the deadband: the full width
            if (reading < low) return -1;
            if (reading >= high) return 1;
            if (now < 0) return reading < low + Reset ? -1 : 0;
            if (now > 0) return reading > high - Reset ? 1 : 0;
            return 0;
        }

        /// <summary>
        /// Should the alarm be tripped, given the reading and whether it is tripped now?
        /// It trips on crossing the set point and clears once the reading has recovered past it
        /// by the hysteresis band.
        /// </summary>
        public bool Decide(double reading, bool trippedNow, AlarmSpec spec)
        {
            double band = spec.Bands[Band];
            if (Low) return reading < Set || (trippedNow && reading < Set + band);
            return reading > Set || (trippedNow && reading > Set - band);
        }
    }

    /// <summary>What an alarm is reading right now.</summary>
    public static class Probe
    {
        private static readonly List<CondOwner> Rooms = new List<CondOwner>();      // reused: these checks run for every alarm every second

        /// <summary>The room's gas partial pressure (kPa) or temperature (K) at the alarm's sensing point. Zero if there is no room.</summary>
        public static double Reading(CondOwner co, AlarmSpec spec, string point)
        {
            if (co == null || co.ship == null || string.IsNullOrEmpty(point)) return 0.0;
            Rooms.Clear();
            co.ship.GetCOsAtWorldCoords1(co.GetPos(point), DataHandler.GetCondTrigger("TIsRoom"), true, false, Rooms);
            return Rooms.Count > 0 ? Rooms[0].GetCondAmount(spec.Stat) : 0.0;
        }

        /// <summary>The name of the alarm's sensing point, read from its sensor component.</summary>
        public static string PointOf(CondOwner co)
        {
            if (co == null) return null;
            Component sense = co.GetComponent<GasPressureSense>();
            if (sense == null) sense = co.GetComponent<global::Sensor>();
            return sense != null ? Traverse.Create(sense).Field("strPoint").GetValue<string>() : null;
        }
    }

    /// <summary>
    /// Replaces the stock check for O2, N2 and CO2 alarms. Tripped or clear is the alarm's own red
    /// or green state, which the game already saves, so nothing extra is stored.
    /// </summary>
    [HarmonyPatch(typeof(GasPressureSense), "Run")]
    internal static class GasPressureSenseRunPatch
    {
        private static bool Prefix(CondOwner ___co, string ___strPoint, string ___strSignalCond,
            string ___strInteractionAlarm, string ___strInteractionClear, string ___strCTClear)
        {
            try
            {
                CondOwner co = ___co;
                if (co == null || co.ship == null || !co.HasCond(___strSignalCond)) return true;
                AlarmSpec spec = AlarmSpec.For(___strCTClear);
                if (spec == null || !co.HasCond("IsAlarm2")) return true;

                Dictionary<string, string> map = null;
                if (co.mapGUIPropMaps != null) co.mapGUIPropMaps.TryGetValue(Tuning.PanelKey, out map);
                Tuning t = Tuning.Read(map, spec);

                double reading = Probe.Reading(co, spec, ___strPoint);
                bool tripped = co.HasCond("IsRed") || co.HasCond("IsYellow");

                if (t.Decide(reading, tripped, spec))
                {
                    Interaction alarm = DataHandler.GetInteraction(___strInteractionAlarm);
                    if (alarm != null && alarm.CTTestUs.Triggered(co))
                    {
                        co.QueueInteraction(co, alarm);
                        if (t.Alert)
                        {
                            string title, desc;
                            t.AlertText(spec, alarm, out title, out desc);
                            AlarmObjective objective = new AlarmObjective(AlarmType.low_pressure, co, title,
                                "TIsAlarmSafePressure", co.ship.strRegID, desc);
                            MonoSingleton<ObjectiveTracker>.Instance.AddObjective(objective);
                        }
                    }
                }
                else
                {
                    Interaction clear = DataHandler.GetInteraction(___strInteractionClear);
                    if (clear != null && clear.CTTestUs.Triggered(co)) co.QueueInteraction(co, clear);
                }
                co.AddCondAmount(___strSignalCond, -1.0);
                return false;
            }
            catch (Exception e)
            {
                Plugin.Once("Tuned alarm check failed, leaving the alarm on stock behaviour", e);
                return true;
            }
        }
    }

    /// <summary>
    /// Replaces the stock check for thermostats. The game's own sensor component is generic, so
    /// this only steps in for items flagged as thermostats and leaves everything else alone.
    /// </summary>
    [HarmonyPatch(typeof(global::Sensor), "Run")]
    internal static class SensorRunPatch
    {
        private static readonly List<CondOwner> Found = new List<CondOwner>();

        private static bool Prefix(CondOwner ___coUs, string ___strPoint, Dictionary<string, string> ___mapTests, ref double ___dfEpochLast)
        {
            try
            {
                CondOwner co = ___coUs;
                if (co == null || co.ship == null || ___mapTests == null || !co.HasCond("IsAlarmTemp")) return true;
                string iaCold, iaWarm, iaFine;
                if (!___mapTests.TryGetValue("TIsTempLow", out iaCold) || !___mapTests.TryGetValue("TIsTempHigh", out iaWarm)
                    || !___mapTests.TryGetValue("TIsTempMid", out iaFine)) return true;

                AlarmSpec spec = AlarmSpec.Thermostat;
                Dictionary<string, string> map = null;
                if (co.mapGUIPropMaps != null) co.mapGUIPropMaps.TryGetValue(Tuning.PanelKey, out map);
                Tuning t = Tuning.Read(map, spec);

                List<CondOwner> rooms = Found;
                rooms.Clear();
                co.ship.GetCOsAtWorldCoords1(co.GetPos(___strPoint), DataHandler.GetCondTrigger("TIsRoom"), false, false, rooms);
                if (rooms.Count > 0)
                {
                    CondOwner room = rooms[0];
                    int now = co.HasCond("IsBlue") ? -1 : (co.HasCond("IsRed") ? 1 : 0);
                    int want = t.DecideThermo(room.GetCondAmount(spec.Stat), now);
                    Interaction change = DataHandler.GetInteraction(want < 0 ? iaCold : (want > 0 ? iaWarm : iaFine));
                    if (change != null && change.CTTestUs.Triggered(co)) co.QueueInteraction(room, change);
                }
                ___dfEpochLast = co.Clock.Epoch;
                return false;
            }
            catch (Exception e)
            {
                Plugin.Once("Tuned thermostat check failed, leaving it on stock behaviour", e);
                return true;
            }
        }
    }

    /// <summary>Builds (once) and refreshes the tuning plate whenever an alarm's panel opens.</summary>
    [HarmonyPatch(typeof(GUIOnOff), "Init")]
    internal static class GUIOnOffInitPatch
    {
        private static void Postfix(GUIOnOff __instance, CondOwner coSelf)
        {
            try
            {
                TuningPlate plate = __instance.GetComponentInChildren<TuningPlate>(true);
                AlarmSpec spec = AlarmSpec.For(coSelf);
                if (plate == null)
                {
                    if (spec == null) return;
                    plate = TuningPlate.Build(__instance);
                    if (plate == null) return;
                }
                plate.gameObject.SetActive(spec != null);
                if (spec != null) plate.Load(__instance, spec);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Could not build the alarm tuning plate: " + e);
            }
        }
    }

    /// <summary>
    /// The bolted-on plate. The slider follows the game's own throttle control: a dark well with a
    /// thin outline, a black track, block tick marks and the throttle's bar handle. The switches
    /// are short two-position versions of the same control, and the hysteresis knob is the alarm
    /// panel's own knob art turned to one of four printed positions.
    /// </summary>
    public class TuningPlate : MonoBehaviour
    {
        // Layout along the slider well, as fractions of its width.
        private const float ScaleLeft = 0.07f, ScaleRight = 0.93f, HandleHalf = 0.03f;
        // Layout up the well, as fractions of its height (the throttle's proportions).
        private const float TrackBottom = 0.61f, TrackTop = 0.67f, TickBottom = 0.15f, TickTop = 0.33f;
        private const float HandleBottom = 0.17f, HandleTop = 0.875f;
        private const string ThrottlePrefab = "GUIShip/GUIOrbitDraw/DockingModEngineMode";
        private const string ThrottleHandle = "Container/SliderThrottle/Handle Slide Area/Handle";
        // Hysteresis knob: centre on the plate, and where its four positions point, in degrees
        // anticlockwise from straight up. KnobArtAngle is where the borrowed knob art points unrotated.
        private const float KnobX = 0.5f, KnobY = 0.235f, KnobArtAngle = 50f;
        private static readonly float[] KnobAngles = { 60f, 20f, -20f, -60f };

        private GUIData _gui;
        private AlarmSpec _spec, _drawnSpec;
        private Tuning _t;
        private TMP_Text _labelSrc;
        private Color _grey;
        private RectTransform _well, _ticks, _handle, _knob, _knobLabels;
        private RectTransform _dirKnob, _alertKnob;
        private GameObject _dirGroup, _alertGroup;
        private TMP_Text _unit;
        // Thermostat only: electronic readouts in the battery panel's style, with up/down buttons.
        private GameObject _thermoGroup, _gasGroup;
        private TMP_Text _title, _roomText, _midText, _rangeText, _resetText;
        private string _roomShown;
        private const string BatteryPrefab = "GUIShip/GUIBattery";
        private const string ReadoutPath = "CurrentLoad";
        private const string KeysPrefab = "GUIShip/prefabPnlWASD";
        private const string KeyUpPath = "bmpKeyW", KeyDownPath = "bmpKeyS";
        // Three status LEDs: green (clear), amber (tripped, reading back past the set point but
        // not yet past the reset band), red (tripped). Drawn in code: a round lens with a soft glow.
        private readonly Image[] _leds = new Image[3];
        // Sprites for both sets: 0-2 green, amber, red (gas alarms); 3-5 blue, white, red (thermostat).
        private readonly Sprite[] _ledOff = new Sprite[6], _ledOn = new Sprite[6];
        private static readonly Color[] LedColours = { new Color(0.30f, 0.92f, 0.16f), new Color(0.96f, 0.78f, 0.14f), new Color(0.96f, 0.22f, 0.12f),
            new Color(0.25f, 0.55f, 1.00f), new Color(0.90f, 0.92f, 0.95f), new Color(0.96f, 0.22f, 0.12f) };
        private int _ledLit = -1;
        private float _ledNext;
        private string _point;

        public RectTransform Rail { get { return _well; } }

        private float Pos(float v)
        {
            return ScaleLeft + Mathf.Clamp01((v - _spec.Min) / (_spec.Max - _spec.Min)) * (ScaleRight - ScaleLeft);
        }

        public static TuningPlate Build(GUIOnOff gui)
        {
            RectTransform root = gui.transform as RectTransform;
            Image bgSrc = gui.GetComponent<Image>();
            Transform screwT = gui.transform.Find("btnScrew01");
            Image screwSrc = screwT != null ? screwT.GetComponent<Image>() : null;
            Transform lblT = gui.transform.Find("lblKnob");
            TMP_Text lblSrc = lblT != null ? lblT.GetComponent<TMP_Text>() : null;
            if (root == null || bgSrc == null || lblSrc == null)
            {
                Plugin.Log.LogWarning("Alarm panel art not found; the game's layout may have changed.");
                return null;
            }

            // The alarm panel is 0.12 of the view wide. The plate sits to its left with the same
            // one-hundredth gap the pump panel keeps to its gauges, level with the panel's bottom edge.
            RectTransform plateRt = NewRect("pnlTuning", root);
            plateRt.anchorMin = new Vector2(-1.4167f, 0f);
            plateRt.anchorMax = new Vector2(-0.0833f, 0.56f);
            plateRt.offsetMin = plateRt.offsetMax = Vector2.zero;
            TuningPlate plate = plateRt.gameObject.AddComponent<TuningPlate>();
            plate._labelSrc = lblSrc;
            plate._grey = lblSrc.color;

            Image bg = AddImage(Fill(NewRect("bgImage", plateRt), 0f, 0f, 1f, 1f), bgSrc.sprite, bgSrc.color);
            bg.type = bgSrc.type;
            bg.material = bgSrc.material;
            bg.raycastTarget = true;

            if (screwSrc != null)
            {
                Vector2[] corners = { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f) };
                for (int i = 0; i < corners.Length; i++)
                {
                    GameObject go = Instantiate(screwSrc.gameObject, plateRt, false);
                    go.name = "screw" + i;
                    foreach (MonoBehaviour mb in go.GetComponents<MonoBehaviour>())
                        if (!(mb is Image)) Destroy(mb);
                    RectTransform s = (RectTransform)go.transform;
                    s.anchorMin = s.anchorMax = corners[i];
                    s.pivot = new Vector2(0.5f, 0.5f);
                    s.sizeDelta = new Vector2(14f, 14f);
                    s.anchoredPosition = new Vector2(corners[i].x < 0.5f ? 11f : -11f, corners[i].y < 0.5f ? 11f : -11f);
                    Image si = go.GetComponent<Image>();
                    if (si != null) si.raycastTarget = false;
                }
            }

            plate._title = plate.Label(plateRt, "lblTuning", "SET POINT", 0.14f, 0.87f, 0.50f, 0.96f, TextAlignmentOptions.Left, 14f);
            plate._unit = plate.Label(plateRt, "lblUnit", "kPa", 0.50f, 0.87f, 0.64f, 0.96f, TextAlignmentOptions.Left, 11f);
            plate.MakeLamp(plateRt);

            // Slider well with a single handle.
            RectTransform gasRt = Fill(NewRect("grpGas", plateRt), 0f, 0f, 1f, 1f);
            plate._gasGroup = gasRt.gameObject;
            RectTransform well = Fill(NewRect("well", gasRt), 0.07f, 0.60f, 0.93f, 0.82f);
            plate._well = well;
            AddImage(well, WellSprite(), Color.white).type = Image.Type.Sliced;
            AddImage(Fill(NewRect("track", well), ScaleLeft - 0.02f, TrackBottom, ScaleRight + 0.02f, TrackTop), null, new Color(0f, 0f, 0f, 1f));
            plate._ticks = Fill(NewRect("ticks", well), 0f, 0f, 1f, 1f);

            Sprite handleSprite = ThrottleHandleSprite();
            plate._handle = NewRect("handle", well);
            Image cap = AddImage(plate._handle, handleSprite, handleSprite != null ? Color.white : new Color(0.02f, 0.02f, 0.02f, 1f));
            cap.raycastTarget = true;
            plate._handle.gameObject.AddComponent<SliderHandle>().Plate = plate;

            // Along the bottom: trip direction, the hysteresis knob, alert.
            plate._dirKnob = plate.MakeSwitch(gasRt, handleSprite, 0.06f, "TRIP", "LOW", "HIGH", plate.ToggleDirection, out plate._dirGroup);
            plate._alertKnob = plate.MakeSwitch(gasRt, handleSprite, 0.70f, "ALERT", "OFF", "ON", plate.ToggleAlert, out plate._alertGroup);
            plate.MakeKnob(gasRt, gui.transform);
            plate.MakeThermostat(plateRt);
            return plate;
        }

        // Each switch and its labels live in their own group so the thermostat plate can leave them off.
        private RectTransform MakeSwitch(RectTransform plate, Sprite sprite, float x, string caption, string left, string right, Action onClick, out GameObject group)
        {
            const float w = 0.24f;
            RectTransform plateRt = Fill(NewRect("grp" + caption, plate), 0f, 0f, 1f, 1f);
            group = plateRt.gameObject;
            Label(plateRt, "lbl" + caption, caption, x, 0.38f, x + w, 0.46f, TextAlignmentOptions.Center, 11f);
            RectTransform well = Fill(NewRect("sw" + caption, plateRt), x, 0.22f, x + w, 0.36f);
            Image wi = AddImage(well, WellSprite(), Color.white);
            wi.type = Image.Type.Sliced;
            wi.raycastTarget = true;
            well.gameObject.AddComponent<ClickTarget>().OnClick = delegate { onClick(); };
            AddImage(Fill(NewRect("track", well), 0.22f, 0.44f, 0.78f, 0.56f), null, new Color(0f, 0f, 0f, 1f));
            RectTransform knob = NewRect("knob", well);
            AddImage(knob, sprite, sprite != null ? Color.white : new Color(0.02f, 0.02f, 0.02f, 1f));
            Label(plateRt, "lbl" + caption + "L", left, x - 0.01f, 0.12f, x + w * 0.5f, 0.20f, TextAlignmentOptions.Center, 9f);
            Label(plateRt, "lbl" + caption + "R", right, x + w * 0.5f, 0.12f, x + w + 0.01f, 0.20f, TextAlignmentOptions.Center, 9f);
            return knob;
        }

        private static void PlaceSwitch(RectTransform knob, bool right)
        {
            float c = right ? 0.72f : 0.28f;
            knob.anchorMin = new Vector2(c - 0.17f, 0.06f);
            knob.anchorMax = new Vector2(c + 0.17f, 0.94f);
            knob.offsetMin = knob.offsetMax = Vector2.zero;
        }

        // The thermostat's controls are electronic: readout boxes borrowed from the battery panel,
        // each setting with the nav station's down and up keycaps. Top row: the room's temperature and the
        // midpoint. Bottom row: the deadband (full width, centred on the midpoint), and the reset margin.
        private void MakeThermostat(RectTransform plateRt)
        {
            RectTransform group = Fill(NewRect("grpThermo", plateRt), 0f, 0f, 1f, 1f);
            _thermoGroup = group.gameObject;
            GameObject boxSrc = null;
            GameObject keyUp = null, keyDown = null;
            try
            {
                GameObject prefab = Resources.Load<GameObject>(BatteryPrefab);
                Transform box = prefab != null ? prefab.transform.Find(ReadoutPath) : null;
                if (box != null && box.GetComponentInChildren<TMP_Text>(true) != null) boxSrc = box.gameObject;
                if (boxSrc == null) Plugin.Log.LogWarning("Battery readout art not found; using plain readouts.");
                // The up and down keycaps from the nav station's CONTROLS block.
                GameObject keys = Resources.Load<GameObject>(KeysPrefab);
                Transform up = keys != null ? keys.transform.Find(KeyUpPath) : null;
                Transform down = keys != null ? keys.transform.Find(KeyDownPath) : null;
                if (up != null && down != null && up.GetComponent<Image>() != null && down.GetComponent<Image>() != null)
                {
                    keyUp = up.gameObject;
                    keyDown = down.gameObject;
                }
                else Plugin.Log.LogWarning("Nav control keycaps not found; using plain buttons.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Could not borrow panel art for the thermostat: " + e.Message);
            }

            _roomText = MakeReadout(group, boxSrc, "ROOM", 0.07f, 0.31f, 0.61f, 0.74f, 0.07f, 0.31f);
            _midText = MakeReadout(group, boxSrc, "SETPOINT", 0.38f, 0.64f, 0.61f, 0.74f, 0.38f, 0.86f);
            MakeStepper(group, keyDown, keyUp, "Mid", 0.66f, 0.76f, 0.61f, 0.74f, StepMid);
            _rangeText = MakeReadout(group, boxSrc, "DEADBAND", 0.07f, 0.25f, 0.23f, 0.36f, 0.07f, 0.47f);
            MakeStepper(group, keyDown, keyUp, "Range", 0.27f, 0.37f, 0.23f, 0.36f, StepRange);
            _resetText = MakeReadout(group, boxSrc, "RESET", 0.53f, 0.71f, 0.23f, 0.36f, 0.53f, 0.93f);
            MakeStepper(group, keyDown, keyUp, "Reset", 0.73f, 0.83f, 0.23f, 0.36f, StepReset);
            _thermoGroup.SetActive(false);
        }

        private TMP_Text MakeReadout(RectTransform group, GameObject src, string caption,
            float x0, float x1, float y0, float y1, float capX0, float capX1)
        {
            Label(group, "lbl" + caption, caption, capX0, y1 + 0.02f, capX1, y1 + 0.10f, TextAlignmentOptions.Center, 11f);
            if (src != null)
            {
                GameObject go = Instantiate(src, group, false);
                go.name = "read" + caption;
                Fill((RectTransform)go.transform, x0, y0, x1, y1);
                foreach (Graphic g in go.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
                TMP_Text text = go.GetComponentInChildren<TMP_Text>(true);
                text.enableAutoSizing = true;
                text.fontSizeMin = 5f;
                text.fontSizeMax = 12f;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.alignment = TextAlignmentOptions.Center;
                text.text = "-";
                return text;
            }
            RectTransform box = Fill(NewRect("read" + caption, group), x0, y0, x1, y1);
            AddImage(box, null, new Color(0.07f, 0.07f, 0.07f, 1f));
            TMP_Text plain = Label(box, "txt", "-", 0.04f, 0f, 0.96f, 1f, TextAlignmentOptions.Center, 12f);
            plain.color = new Color(0.97f, 0.98f, 0.98f, 1f);
            return plain;
        }

        // A down button and an up button side by side, starting at x0 and x1. Each is one step per
        // click; held, it repeats and speeds up.
        private void MakeStepper(RectTransform group, GameObject keyDown, GameObject keyUp, string name, float x0, float x1, float y0, float y1, Action<int> step)
        {
            const float w = 0.09f;
            for (int i = 0; i < 2; i++)
            {
                int dir = i == 0 ? -1 : 1;
                float x = i == 0 ? x0 : x1;
                GameObject src = dir < 0 ? keyDown : keyUp;
                string id = "btn" + name + (dir < 0 ? "Down" : "Up");
                RectTransform btn;
                Image face;
                if (src != null)
                {
                    GameObject go = Instantiate(src, group, false);
                    go.name = id;
                    btn = Fill((RectTransform)go.transform, x, y0, x + w, y1);
                    foreach (Graphic g in go.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
                    // The borrowed keycaps carry the letters S and W; these are plain down and up buttons.
                    string mark = dir < 0 ? "-" : "+";
                    foreach (TMP_Text t in go.GetComponentsInChildren<TMP_Text>(true)) t.text = mark;
                    foreach (Text t in go.GetComponentsInChildren<Text>(true)) t.text = mark;
                    face = go.GetComponent<Image>();
                }
                else
                {
                    btn = Fill(NewRect(id, group), x, y0, x + w, y1);
                    face = AddImage(btn, WellSprite(), Color.white);
                    face.type = Image.Type.Sliced;
                    Label(btn, "txt", dir < 0 ? "-" : "+", 0f, 0f, 1f, 1f, TextAlignmentOptions.Center, 12f);
                }
                face.raycastTarget = true;
                HoldButton hold = btn.gameObject.AddComponent<HoldButton>();
                hold.Face = face;
                hold.OnStep = delegate { step(dir); };
            }
        }

        private void StepMid(int dir)
        {
            if (_t == null) return;
            float v = Mathf.Round((_t.Set + dir * AlarmSpec.SetStep) * 10f) / 10f;
            v = Mathf.Clamp(v, _spec.Min, _spec.Max);
            if (Mathf.Approximately(v, _t.Set)) return;
            _t.Set = v;
            Commit();
        }

        private void StepRange(int dir)
        {
            if (_t == null) return;
            float v = Mathf.Clamp(_t.Range + dir * AlarmSpec.RangeStep, AlarmSpec.RangeMin, AlarmSpec.RangeMax);
            if (Mathf.Approximately(v, _t.Range)) return;
            _t.Range = v;
            _t.Reset = Mathf.Min(_t.Reset, v * 0.5f);
            Commit();
        }

        private void StepReset(int dir)
        {
            if (_t == null) return;
            float v = Mathf.Clamp(_t.Reset + dir * AlarmSpec.RangeStep, 0f, _t.Range * 0.5f);
            if (Mathf.Approximately(v, _t.Reset)) return;
            _t.Reset = v;
            Commit();
        }

        // Three LEDs in the top right corner.
        private void MakeLamp(RectTransform plateRt)
        {
            for (int i = 0; i < LedColours.Length; i++)
            {
                _ledOff[i] = LedSprite(LedColours[i], false);
                _ledOn[i] = LedSprite(LedColours[i], true);
            }
            for (int i = 0; i < 3; i++)
            {
                float x = 0.715f + 0.07f * i;
                RectTransform rt = Fill(NewRect("led" + i, plateRt), x - 0.04f, 0.862f, x + 0.04f, 0.968f);
                _leds[i] = AddImage(rt, _ledOff[i], Color.white);
                _leds[i].preserveAspect = true;
            }
        }

        /// <summary>
        /// One LED, drawn in code so the glow is round and fades out before the edge of the picture.
        /// Unlit: a dark tinted lens with a thin rim. Lit: a bright lens with a pale centre and a halo.
        /// </summary>
        internal static Sprite LedSprite(Color colour, bool lit) { return LedSprite(colour, lit, 14f, 17f); }

        /// <summary>
        /// The same LED with the size of its lens and halo given, out of a 64-pixel picture. A big
        /// lens with a thin halo suits a lamp drawn very small, where a wide halo leaves the lit
        /// part only a few pixels across.
        /// </summary>
        internal static Sprite LedSprite(Color colour, bool lit, float lens, float halo)
        {
            const int n = 64;
            Color32[] px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - n * 0.5f, dy = y + 0.5f - n * 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float inside = Mathf.Clamp01(lens - d + 0.5f);          // 1 inside the lens, soft edge
                    float t = Mathf.Clamp01(d / lens);
                    // A small highlight up and to the left, as on a domed lens.
                    float hx = dx + lens * 0.3f, hy = dy - lens * 0.3f;
                    float shine = Mathf.Clamp01(1f - Mathf.Sqrt(hx * hx + hy * hy) / (lens * 0.55f));
                    Color c;
                    if (lit)
                    {
                        Color body = Color.Lerp(Color.Lerp(colour, Color.white, 0.55f), colour, t * t);
                        body = Color.Lerp(body, Color.white, shine * 0.35f);
                        float glow = Mathf.Clamp01(1f - (d - lens) / halo);
                        glow = glow * glow * 0.55f;
                        c = Color.Lerp(colour, body, inside);
                        c.a = Mathf.Max(inside, d > lens ? glow : 1f);
                    }
                    else
                    {
                        Color body = Color.Lerp(colour * 0.30f, colour * 0.16f, t);
                        body = Color.Lerp(body, new Color(0.55f, 0.55f, 0.55f), shine * 0.25f);
                        float rim = Mathf.Clamp01(1f - Mathf.Abs(d - (lens - 0.8f)) / 1.2f);
                        body = Color.Lerp(body, new Color(0.34f, 0.34f, 0.35f), rim * 0.7f);
                        c = body;
                        c.a = inside;
                    }
                    px[y * n + x] = c;
                }
            }
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels32(px);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.HideAndDontSave;
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        // The LEDs follow the alarm while the panel is open, checked a few times a second.
        private void Update()
        {
            if (_gui == null || _spec == null || _t == null) return;
            if (Time.unscaledTime < _ledNext) return;
            _ledNext = Time.unscaledTime + 0.25f;
            CondOwner co = _gui.COSelf;
            if (co == null) return;
            int lit = 0;
            if (_spec.Thermo)
            {
                string room = Probe.Reading(co, _spec, _point).ToString("0.0", CultureInfo.InvariantCulture);
                if (room != _roomShown)
                {
                    _roomShown = room;
                    _roomText.text = room;
                }
                // Blue too cold, white fine, red too warm: the thermostat's own three colours. The lamp
                // shows what these settings make of the room now, which is what the thermostat will
                // switch to on its next check. Opening a panel can pause the game, and the thermostat
                // itself only changes while time runs, so its own colour would lag behind the controls.
                int now = co.HasCond("IsBlue") ? -1 : (co.HasCond("IsRed") ? 1 : 0);
                lit = 1 + _t.DecideThermo(Probe.Reading(co, _spec, _point), now);
            }
            else
            {
                double reading = Probe.Reading(co, _spec, _point);
                bool tripped = co.HasCond("IsRed") || co.HasCond("IsYellow");
                if (_t.Decide(reading, tripped, _spec))
                {
                    bool stillBad = _t.Low ? reading < _t.Set : reading > _t.Set;
                    lit = stillBad ? 2 : 1;
                }
            }
            if (lit == _ledLit) return;
            _ledLit = lit;
            for (int i = 0; i < 3; i++)
            {
                int art = _spec.Thermo ? i + 3 : i;
                _leds[i].sprite = i == lit ? _ledOn[art] : _ledOff[art];
            }
        }

        // The hysteresis knob borrows the alarm panel's knob and base art. Left click turns it one
        // position clockwise, right click one back; the printed values are drawn per alarm in DrawScale.
        private void MakeKnob(RectTransform plateRt, Transform panel)
        {
            Label(plateRt, "lblReset", "RESET", KnobX - 0.12f, 0.455f, KnobX + 0.12f, 0.525f, TextAlignmentOptions.Center, 11f);
            _knobLabels = Fill(NewRect("knobLabels", plateRt), 0f, 0f, 1f, 1f);

            Transform baseT = panel.Find("bmpKnobBase");
            Image baseSrc = baseT != null ? baseT.GetComponent<Image>() : null;
            if (baseSrc != null)
            {
                Image b = AddImage(Fill(NewRect("knobBase", plateRt), KnobX - 0.075f, KnobY - 0.10f, KnobX + 0.075f, KnobY + 0.10f), baseSrc.sprite, baseSrc.color);
                b.preserveAspect = true;
            }

            Transform knobT = panel.Find("knob");
            GUIKnob src = knobT != null ? knobT.GetComponent<GUIKnob>() : null;
            Image srcImage = knobT != null ? knobT.GetComponent<Image>() : null;
            Sprite sprite = null;
            if (src != null && src.aStates != null && src.aStates.Length > 0) sprite = src.aStates[src.aStates.Length - 1];
            if (sprite == null && srcImage != null) sprite = srcImage.sprite;

            _knob = Fill(NewRect("knobHyst", plateRt), KnobX - 0.085f, KnobY - 0.113f, KnobX + 0.085f, KnobY + 0.113f);
            Image img = AddImage(_knob, sprite, sprite != null ? Color.white : new Color(0.1f, 0.1f, 0.1f, 1f));
            img.preserveAspect = true;
            img.raycastTarget = true;
            _knob.gameObject.AddComponent<ClickTarget>().OnClick = TurnKnob;
        }

        private void TurnKnob(PointerEventData.InputButton button)
        {
            if (_t == null) return;
            int n = _spec.Bands.Length;
            _t.Band = (_t.Band + (button == PointerEventData.InputButton.Right ? n - 1 : 1)) % n;
            Commit();
        }

        /// <summary>The throttle's own handle sprite, read from its prefab. Null if the game has moved it.</summary>
        internal static Sprite ThrottleHandleSprite()
        {
            try
            {
                GameObject prefab = Resources.Load<GameObject>(ThrottlePrefab);
                Transform t = prefab != null ? prefab.transform.Find(ThrottleHandle) : null;
                Image img = t != null ? t.GetComponent<Image>() : null;
                if (img != null && img.sprite != null) return img.sprite;
                Plugin.Log.LogWarning("Throttle handle sprite not found; using a plain handle.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Could not read the throttle handle sprite: " + e.Message);
            }
            return null;
        }

        private static Sprite _wellSprite;

        /// <summary>A dark rounded box with a thin grey outline, drawn in code and nine-sliced.</summary>
        internal static Sprite WellSprite()
        {
            if (_wellSprite != null) return _wellSprite;
            const int n = 48;
            const float radius = 12f;
            const float line = 7f;
            Color fill = new Color32(28, 28, 28, 255);
            Color edge = new Color32(135, 136, 139, 255);
            Color32[] px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Max(radius - (x + 0.5f), (x + 0.5f) - (n - radius), 0f);
                    float cy = Mathf.Max(radius - (y + 0.5f), (y + 0.5f) - (n - radius), 0f);
                    float inside;
                    if (cx > 0f && cy > 0f) inside = radius - Mathf.Sqrt(cx * cx + cy * cy);
                    else inside = Mathf.Min(Mathf.Min(x + 0.5f, n - (x + 0.5f)), Mathf.Min(y + 0.5f, n - (y + 0.5f)));
                    Color c = Color.Lerp(edge, fill, Mathf.Clamp01(inside - line + 0.5f));
                    c.a = Mathf.Clamp01(inside + 0.5f);
                    px[y * n + x] = c;
                }
            }
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels32(px);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.HideAndDontSave;
            _wellSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 320f, 0, SpriteMeshType.FullRect, new Vector4(16f, 16f, 16f, 16f));
            _wellSprite.hideFlags = HideFlags.HideAndDontSave;
            return _wellSprite;
        }

        /// <summary>Read this alarm's tuning from its panel settings and redraw.</summary>
        public void Load(GUIData gui, AlarmSpec spec)
        {
            _gui = gui;
            _spec = spec;
            _t = Tuning.Read(gui.GetPropMap(), spec);
            _point = Probe.PointOf(gui.COSelf);
            _roomShown = null;
            _ledLit = -1;
            _ledNext = 0f;
            Redraw();
        }

        // Everything printed on the plate for this kind of alarm: scale ticks and numbers, the
        // yellow line at the default trip point, and the values around the hysteresis knob.
        private void DrawScale()
        {
            if (_drawnSpec == _spec) return;
            _drawnSpec = _spec;
            for (int i = _ticks.childCount - 1; i >= 0; i--) Destroy(_ticks.GetChild(i).gameObject);
            for (int i = _knobLabels.childCount - 1; i >= 0; i--) Destroy(_knobLabels.GetChild(i).gameObject);

            Color tickGrey = new Color(0.60f, 0.60f, 0.61f, 1f);
            _unit.text = _spec.Unit;
            _title.text = _spec.Thermo ? "THERMOSTAT" : "SET POINT";
            _gasGroup.SetActive(!_spec.Thermo);
            _thermoGroup.SetActive(_spec.Thermo);
            if (_spec.Thermo) return;
            int count = Mathf.RoundToInt((_spec.Max - _spec.Min) / _spec.Tick);
            for (int i = 0; i <= count; i++)
            {
                float v = _spec.Min + i * _spec.Tick;
                RectTransform tick = NewRect("tick" + i, _ticks);
                tick.anchorMin = new Vector2(Pos(v), TickBottom);
                tick.anchorMax = new Vector2(Pos(v), TickTop);
                tick.sizeDelta = new Vector2(2.6f, 0f);
                AddImage(tick, null, tickGrey);
                if (i % _spec.NumberEvery == 0)
                    Label(_ticks, "num" + i, v.ToString("0.##", CultureInfo.InvariantCulture), Pos(v) - 0.07f, -0.30f, Pos(v) + 0.07f, -0.06f, TextAlignmentOptions.Center, 9f);
            }

            // A narrow yellow line where the handle sits by default, running from the tick row up
            // to just under the track so it still reads where it shares a spot with a scale tick.
            RectTransform line = NewRect("default", _ticks);
            line.anchorMin = new Vector2(Pos(_spec.DefSet), TickBottom);
            line.anchorMax = new Vector2(Pos(_spec.DefSet), TrackBottom - 0.05f);
            line.sizeDelta = new Vector2(1.4f, 0f);
            AddImage(line, null, new Color(0.93f, 0.76f, 0.18f, 1f));

            for (int i = 0; i < _spec.Bands.Length && i < KnobAngles.Length; i++)
            {
                float a = KnobAngles[i] * Mathf.Deg2Rad;
                float x = KnobX - Mathf.Sin(a) * 0.125f, y = KnobY + Mathf.Cos(a) * 0.175f;
                Label(_knobLabels, "band" + i, _spec.Bands[i].ToString("0.##", CultureInfo.InvariantCulture), x - 0.05f, y - 0.03f, x + 0.05f, y + 0.03f, TextAlignmentOptions.Center, 9f);
            }
        }

        /// <summary>Called by the handle while it is dragged. f is the pointer position along the well, 0 to 1.</summary>
        public void DragTo(float f, bool fine)
        {
            if (_t == null) return;
            float step = fine ? _spec.Fine : _spec.Step;
            float v = _spec.Min + (f - ScaleLeft) / (ScaleRight - ScaleLeft) * (_spec.Max - _spec.Min);
            v = Mathf.Clamp(Mathf.Round(v / step) * step, _spec.Min, _spec.Max);
            if (Mathf.Approximately(v, _t.Set)) return;
            _t.Set = v;
            Commit();
        }

        private void ToggleDirection()
        {
            if (_t == null) return;
            _t.Low = !_t.Low;
            Commit();
        }

        private void ToggleAlert()
        {
            if (_t == null) return;
            _t.Alert = !_t.Alert;
            Commit();
        }

        private void Commit()
        {
            if (_gui != null) _t.Write(_gui, _spec);
            Redraw();
            Click();
        }

        private void Redraw()
        {
            DrawScale();
            if (_spec.Thermo)
            {
                _midText.text = _t.Set.ToString("0.0", CultureInfo.InvariantCulture);
                _rangeText.text = _t.Range.ToString("0.0", CultureInfo.InvariantCulture);
                _resetText.text = _t.Reset.ToString("0.0", CultureInfo.InvariantCulture);
                return;
            }
            float x = Pos(_t.Set);
            _handle.anchorMin = new Vector2(x - HandleHalf, HandleBottom);
            _handle.anchorMax = new Vector2(x + HandleHalf, HandleTop);
            _handle.offsetMin = _handle.offsetMax = Vector2.zero;
            PlaceSwitch(_dirKnob, !_t.Low);
            PlaceSwitch(_alertKnob, _t.Alert);
            int band = Mathf.Clamp(_t.Band, 0, KnobAngles.Length - 1);
            _knob.localRotation = Quaternion.Euler(0f, 0f, KnobAngles[band] - KnobArtAngle);
        }

        private static float _lastClick;

        // The click is rate-limited so a held button or key ticks rather than buzzes.
        internal static void Click()
        {
            if (Time.unscaledTime - _lastClick < 0.09f) return;
            _lastClick = Time.unscaledTime;
            try
            {
                if (AudioManager.am != null) AudioManager.am.PlayAudioEmitter("ShipUIKnobFocus", false);
            }
            catch (Exception)
            {
                // Sound is a nicety; never let it break the control.
            }
        }

        // ---- small UI helpers ----

        internal static RectTransform NewRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        internal static RectTransform Fill(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        internal static Image AddImage(RectTransform rt, Sprite sprite, Color color)
        {
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private TMP_Text Label(RectTransform parent, string name, string text,
            float x0, float y0, float x1, float y1, TextAlignmentOptions align, float size)
        {
            GameObject go = Instantiate(_labelSrc.gameObject, parent, false);
            go.name = name;
            Fill((RectTransform)go.transform, x0, y0, x1, y1);
            TMP_Text t = go.GetComponent<TMP_Text>();
            t.text = text;
            t.color = _grey;
            t.alignment = align;
            t.enableAutoSizing = true;
            t.fontSizeMin = 5f;
            t.fontSizeMax = size;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }
    }

    /// <summary>The draggable slider handle. All the rules live in TuningPlate.DragTo.</summary>
    public class SliderHandle : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public TuningPlate Plate;

        public void OnPointerDown(PointerEventData eventData)
        {
            eventData.Use();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (Plate == null || Plate.Rail == null) return;
            RectTransform rail = Plate.Rail;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rail, eventData.position, eventData.pressEventCamera, out local)) return;
            Rect r = rail.rect;
            if (r.width <= 0f) return;
            Plate.DragTo((local.x - r.xMin) / r.width, ShiftHeld());
        }

        private static bool ShiftHeld()
        {
            try
            {
                UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
                return kb != null && kb.shiftKey.isPressed;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    /// <summary>A push button: one step when pressed, then repeating faster and faster while held.</summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public const float Delay = 0.4f, FirstInterval = 0.12f, FastestInterval = 0.02f, SpeedUp = 0.9f;
        public Action OnStep;
        public Image Face;              // dimmed while the button is down
        private bool _held;
        private float _next, _interval;

        public void OnPointerDown(PointerEventData eventData)
        {
            eventData.Use();
            Hold(true);
            _interval = FirstInterval;
            _next = Time.unscaledTime + Delay;
            if (OnStep != null) OnStep();
        }

        public void OnPointerUp(PointerEventData eventData) { Hold(false); }
        public void OnPointerExit(PointerEventData eventData) { Hold(false); }
        private void OnDisable() { Hold(false); }

        private void Hold(bool held)
        {
            _held = held;
            if (Face != null) Face.color = held ? new Color(0.72f, 0.72f, 0.72f, 1f) : Color.white;
        }

        private void Update()
        {
            if (!_held || Time.unscaledTime < _next) return;
            if (OnStep != null) OnStep();
            _interval = Mathf.Max(FastestInterval, _interval * SpeedUp);
            _next = Time.unscaledTime + _interval;
        }
    }

    /// <summary>Something you click to operate: a switch to throw or a knob to turn.</summary>
    public class ClickTarget : MonoBehaviour, IPointerClickHandler
    {
        public Action<PointerEventData.InputButton> OnClick;

        public void OnPointerClick(PointerEventData eventData)
        {
            eventData.Use();
            if (OnClick != null) OnClick(eventData.button);
        }
    }

    /// <summary>
    /// Signals, part two: what a wired source can say, and which of those a device listens for.
    /// The stock game fixes this by device: a heater only ever hears "too cold", a cooler "too
    /// warm", a pump "alarm tripped". Here each kind of source offers a short list, the device's
    /// panel stores the one picked ("sigPick" in its Panel A settings), and the device's own test
    /// is answered from that. With nothing picked, the game's own test stands untouched.
    /// </summary>
    public static class Sig
    {
        public const string Key = "sigPick", InputKey = "strInput01";
        private static readonly string[] Alarm = { "trip", "clear" }, Thermo = { "cold", "fine", "warm" };
        private static readonly string[] Nav = { "dock", "prox" }, Door = { "out", "vac" };
        /// <summary>A Signal Box, as a light's emergency source: its signal is on. Not offered to pumps or to other boxes.</summary>
        public static readonly string[] Box = { "on" };

        /// <summary>The signals this thing offers as a source, or null if it is not one.</summary>
        public static string[] Offered(CondOwner src)
        {
            return src == null ? null : OfferedBy(src.HasCond);
        }

        /// <summary>The same, from the thing's conditions: has(name) is true if it has that one.</summary>
        public static string[] OfferedBy(Func<string, bool> has)
        {
            if (has("IsAlarmTemp")) return Thermo;
            if (has("IsAlarm2")) return Alarm;
            if (has("IsNavStation")) return Nav;
            if (has("IsDockSys") || has("IsDoor01")) return Door;     // an exterior airlock, or a door
            return null;
        }

        public static string Label(string id)
        {
            switch (id)
            {
                case "trip": return "TRIPPED";
                case "clear": return "CLEAR";
                case "cold": return "TOO COLD";
                case "fine": return "FINE";
                case "warm": return "TOO WARM";
                case "dock": return "DOCKED";
                case "prox": return "PROXIMITY";
                case "out": return "PRESSURE OUT";
                case "vac": return "VACUUM OUT";
                case "on": return "SIGNAL ON";
                default: return id ?? "";
            }
        }

        /// <summary>What the game itself has this kind of device listen for.</summary>
        public static string Stock(CondOwner device)
        {
            if (device == null) return null;
            if (device.HasCond("IsHeater")) return "cold";
            if (device.HasCond("IsCooler")) return "warm";
            return "trip";
        }

        /// <summary>True if the game would let this device take this source without the mod.</summary>
        public static bool StockSource(CondOwner device, CondOwner src)
        {
            if (device == null || src == null) return false;
            bool thermal = device.HasCond("IsHeater") || device.HasCond("IsCooler");
            return thermal ? src.HasCond("IsAlarmTemp") : src.HasCond("IsAlarm2") && !src.HasCond("IsAlarmTemp");
        }

        public static bool Has(string[] offered, string id)
        {
            return offered != null && id != null && Array.IndexOf(offered, id) >= 0;
        }

        /// <summary>Whether the source is saying this right now. A source without power says nothing.</summary>
        public static bool Is(CondOwner src, string id, CondOwner listener)
        {
            // An exterior airlock is mechanical and draws no power; everything else must have it.
            if (src == null || id == null || (!src.HasCond("IsPowered") && !src.HasCond("IsDockSys"))) return false;
            switch (id)
            {
                case "trip": return src.HasCond("IsReadyPumpAir");
                case "clear": return src.HasCond("IsGreen");
                case "cold": return src.HasCond("DcGasTemp01");
                case "warm": return src.HasCond("DcGasTemp03");
                case "fine": return !src.HasCond("DcGasTemp01") && !src.HasCond("DcGasTemp03");
                case "dock": return src.ship != null && src.ship.IsDocked();
                case "prox": return src.HasCond("IsProxAlarm");
                case "out": { double kpa; return Outside(src, listener, out kpa) && kpa >= Plugin.OutsideKpa.Value; }
                case "vac": { double kpa; return Outside(src, listener, out kpa) && kpa < Plugin.OutsideKpa.Value; }
                case "on": return Emgy.BoxOn(src);
                default: return false;
            }
        }

        private struct Side
        {
            public bool Blocked, Exterior;
            public Room Room;
            public double Kpa;
        }

        private static Side Look(Ship ship, float x, float y)
        {
            Side side = new Side();
            Tile tile = ship.GetTileAtWorldCoords1(x, y, true);
            if (tile == null) { side.Exterior = true; return side; }                // beyond the hull
            if (tile.IsWall && !tile.IsPortal) { side.Blocked = true; return side; }
            Room room = tile.room;
            if (room == null || room.Void || room.CO == null) { side.Exterior = true; return side; }
            side.Room = room;
            side.Kpa = room.CO.GetCondAmount("StatGasPressure");
            side.Exterior = room.CO.ship != null && room.CO.ship != ship;           // a docked ship's compartment
            return side;
        }

        /// <summary>
        /// The two faces of a door or airlock, taken from the item's own "RoomA" and "RoomB"
        /// points: the same ones the game uses to pass gas through it when open, so they are
        /// right for any size or rotation of item.
        /// </summary>
        private static bool Faces(CondOwner door, out Vector2 a, out Vector2 b)
        {
            a = b = Vector2.zero;
            if (door.mapPoints == null || !door.mapPoints.ContainsKey("RoomA") || !door.mapPoints.ContainsKey("RoomB")) return false;
            a = door.GetPos("RoomA");
            b = door.GetPos("RoomB");
            return !float.IsNaN(a.x) && !float.IsNaN(a.y) && !float.IsNaN(b.x) && !float.IsNaN(b.y)
                && !float.IsInfinity(a.x) && !float.IsInfinity(a.y) && !float.IsInfinity(b.x) && !float.IsInfinity(b.y);
        }

        /// <summary>
        /// Pressure on the far side of a door. An exterior airlock has a fixed outer face: space,
        /// or the compartment of whatever is docked there. For a door, the far side is the one
        /// open to space or belonging to a docked ship; between two of the ship's own
        /// compartments it is the side the listening device is not in; failing that, the side at
        /// lower pressure.
        /// </summary>
        public static bool Outside(CondOwner door, CondOwner listener, out double kpa)
        {
            kpa = 0.0;
            if (door == null || door.ship == null || door.tf == null) return false;
            Vector2 pa, pb;
            Side a, b;
            if (Faces(door, out pa, out pb))
            {
                if (door.HasCond("IsDockSys"))
                {
                    // Outer face is A. Step outward a little: with a ship docked, the first tiles
                    // are its own airlock, and the compartment starts behind that.
                    Vector2 step = (pa - pb).normalized;
                    for (int i = 0; i < 4; i++)
                    {
                        Vector2 p = pa + step * i;
                        Side s = Look(door.ship, p.x, p.y);
                        if (s.Room != null) { kpa = s.Kpa; return true; }
                    }
                    return true;                                                    // nothing there: space
                }
                a = Look(door.ship, pa.x, pa.y);
                b = Look(door.ship, pb.x, pb.y);
                if (a.Blocked || b.Blocked) return false;
            }
            else
            {
                int x = Mathf.RoundToInt(door.tf.position.x), y = Mathf.RoundToInt(door.tf.position.y);
                a = Look(door.ship, x + 1, y);
                b = Look(door.ship, x - 1, y);
                if (a.Blocked || b.Blocked)
                {
                    a = Look(door.ship, x, y + 1);
                    b = Look(door.ship, x, y - 1);
                    if (a.Blocked || b.Blocked) return false;
                }
            }
            if (a.Exterior != b.Exterior) { kpa = a.Exterior ? a.Kpa : b.Kpa; return true; }
            Room mine = listener != null ? listener.currentRoom : null;
            if (mine != null && a.Room == mine && b.Room != mine) { kpa = b.Kpa; return true; }
            if (mine != null && b.Room == mine && a.Room != mine) { kpa = a.Kpa; return true; }
            kpa = Math.Min(a.Kpa, b.Kpa);
            return true;
        }

        /// <summary>
        /// The device's pick, if it has one that its wired source offers. False means: leave the
        /// game's own test alone.
        /// </summary>
        public static bool Picked(CondOwner device, string panelKey, out CondOwner src, out string id)
        {
            src = null;
            id = null;
            Dictionary<string, string> map;
            if (device == null || device.ship == null || device.mapGUIPropMaps == null || panelKey == null) return false;
            if (!device.mapGUIPropMaps.TryGetValue(panelKey, out map) || map == null) return false;
            string input;
            if (!map.TryGetValue(Key, out id) || string.IsNullOrEmpty(id)) return false;
            if (!map.TryGetValue(InputKey, out input) || string.IsNullOrEmpty(input) || input == device.strID) return false;
            src = device.ship.GetCOByID(input);
            return src != null && Has(Offered(src), id);
        }

        private static CondTrigger _sources;

        /// <summary>Anything that can be wired up as a source: alarms, thermostats, nav stations, doors.</summary>
        public static CondTrigger Sources
        {
            get
            {
                if (_sources == null)
                {
                    _sources = new CondTrigger("TSigSource", new[] { "IsAlarm2", "IsNavStation", "IsDockSys", "IsDoor01" }, new string[0], new string[0], new string[0]);
                    _sources.bAND = false;
                }
                return _sources;
            }
        }
    }

    /// <summary>
    /// Heaters and coolers. The game asks "does my source have this condition"; when a signal is
    /// picked, the question is rewritten just before it is asked, to one about the device itself
    /// whose answer is the signal. Runs ahead of any other mod's hook on the same step, so one
    /// that reads the same two fields (Ad Aspera does) sees the rewritten question too.
    /// </summary>
    [HarmonyPatch(typeof(Heater), "Heat")]
    internal static class HeaterListens
    {
        private const string Yes = "IsInstalled", No = "IsSigNever";
        private static readonly ConditionalWeakTable<Heater, object> Rewritten = new ConditionalWeakTable<Heater, object>();

        [HarmonyPriority(Priority.First)]
        private static void Prefix(Heater __instance, CondOwner ___coUs, string ___strCOKey, ref string ___strRemoteID, ref string ___strSignalCond)
        {
            try
            {
                CondOwner src;
                string id;
                object mark;
                if (Sig.Picked(___coUs, ___strCOKey, out src, out id))
                {
                    ___strRemoteID = null;
                    ___strSignalCond = Sig.Is(src, id, ___coUs) ? Yes : No;
                    if (!Rewritten.TryGetValue(__instance, out mark)) Rewritten.Add(__instance, new object());
                }
                else if (Rewritten.TryGetValue(__instance, out mark))
                {
                    // The pick has gone: put the game's own question back.
                    Rewritten.Remove(__instance);
                    Dictionary<string, string> map;
                    if (___coUs != null && ___coUs.mapGUIPropMaps != null && ___coUs.mapGUIPropMaps.TryGetValue(___strCOKey, out map) && map != null)
                    {
                        map.TryGetValue(Sig.InputKey, out ___strRemoteID);
                        map.TryGetValue("strCondMonitor01", out ___strSignalCond);
                    }
                    __instance.bUpdateRemote = true;
                }
            }
            catch (Exception e)
            {
                Plugin.Once("Answering a heater or cooler from its picked signal failed", e);
            }
        }
    }

    /// <summary>Pumps and scrubbers: the same, for the test they put to their source.</summary>
    [HarmonyPatch]
    internal static class PumpListens
    {
        private class Kept { public CondTrigger Own; }
        private static readonly ConditionalWeakTable<GasPump, Kept> Rewritten = new ConditionalWeakTable<GasPump, Kept>();
        private static CondTrigger _yes, _no;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (string name in new[] { "Pump", "Respire2" })
            {
                MethodInfo m = AccessTools.Method(typeof(GasPump), name);
                if (m != null) yield return m;
            }
        }

        [HarmonyPriority(Priority.First)]
        private static void Prefix(GasPump __instance, CondOwner ___co, string ___strCOKey, ref string ___strRemoteID, ref CondTrigger ___ctSignalMain)
        {
            try
            {
                CondOwner src;
                string id;
                Kept kept;
                if (Sig.Picked(___co, ___strCOKey, out src, out id))
                {
                    if (_yes == null)
                    {
                        _yes = DataHandler.GetCondTrigger("TIsSignalOpen");     // installed and signalable: every pump
                        _no = DataHandler.GetCondTrigger("TIsHuman");           // never a pump
                    }
                    if (_yes == null || _no == null) return;
                    if (!Rewritten.TryGetValue(__instance, out kept))
                    {
                        kept = new Kept { Own = ___ctSignalMain };
                        Rewritten.Add(__instance, kept);
                    }
                    ___strRemoteID = null;
                    ___ctSignalMain = Sig.Is(src, id, ___co) ? _yes : _no;
                }
                else if (Rewritten.TryGetValue(__instance, out kept))
                {
                    Rewritten.Remove(__instance);
                    ___ctSignalMain = kept.Own;
                    Dictionary<string, string> map;
                    string input;
                    if (___co != null && ___co.ship != null && ___co.mapGUIPropMaps != null && ___co.mapGUIPropMaps.TryGetValue(___strCOKey, out map)
                        && map != null && map.TryGetValue(Sig.InputKey, out input) && !string.IsNullOrEmpty(input))
                    {
                        CondOwner remote = ___co.ship.GetCOByID(input);
                        if (remote != null) ___strRemoteID = remote.strID;
                    }
                    __instance.bUpdateRemote = true;
                }
            }
            catch (Exception e)
            {
                Plugin.Once("Answering a pump from its picked signal failed", e);
            }
        }
    }

    /// <summary>When a pump, heater or cooler asks to be wired, offer every kind of source, not only the game's one.</summary>
    [HarmonyPatch(typeof(CrewSim), "ShowInputSelector")]
    internal static class MoreSources
    {
        private static void Prefix(ref CondTrigger ctVisible, GUIData igd)
        {
            try
            {
                if (igd is GUIAirPump) ctVisible = Sig.Sources;
            }
            catch (Exception e)
            {
                Plugin.Once("Widening the choice of sources failed", e);
            }
        }
    }

    /// <summary>The source plate appears, and the pick is kept sensible, whenever a source is set.</summary>
    [HarmonyPatch(typeof(GUIAirPump), "SetInput")]
    internal static class SourceSet
    {
        private static void Postfix(GUIAirPump __instance, CondOwner co)
        {
            try
            {
                CondOwner device = __instance.COSelf;
                if (device == null) return;
                CondOwner src = co != null && co != device ? co : null;
                string[] offered = Sig.Offered(src);
                string pick = null;
                Dictionary<string, string> map = __instance.GetPropMap();
                if (map != null) map.TryGetValue(Sig.Key, out pick);
                if (offered == null || (!Sig.Has(offered, pick) && Sig.StockSource(device, src)))
                {
                    if (!string.IsNullOrEmpty(pick)) __instance.SetPropMapData(Sig.Key, null);
                }
                else if (!Sig.Has(offered, pick)) __instance.SetPropMapData(Sig.Key, offered[0]);   // a source the game does not know: something must be picked

                SourcePlate plate = __instance.GetComponentInChildren<SourcePlate>(true);
                if (plate == null)
                {
                    if (offered == null) return;
                    plate = SourcePlate.Build(__instance);
                    if (plate == null) return;
                }
                plate.Show(__instance, offered != null ? src : null);
            }
            catch (Exception e)
            {
                Plugin.Once("Could not build the source plate", e);
            }
        }
    }

    /// <summary>
    /// The plate beside a pump, heater or cooler panel for its wired source: the source's name,
    /// one row per thing it can say with a lamp showing whether it is saying it now, and a slide
    /// switch down the side to pick which one this device listens for. A light's control panel
    /// gets the same plate for its emergency input.
    /// </summary>
    public class SourcePlate : MonoBehaviour
    {
        private GUIAirPump _gui;
        private string[] _ids;
        private TMP_Text _labelSrc, _name;
        private Color _grey;
        private PickRows _rows;

        public static SourcePlate Build(GUIAirPump gui)
        {
            RectTransform root = gui.transform as RectTransform;
            TMP_Text lblSrc = AccessTools.Field(typeof(GUIAirPump), "lblTitle").GetValue(gui) as TMP_Text;
            GameObject side = AccessTools.Field(typeof(GUIAirPump), "sidePanel").GetValue(gui) as GameObject;
            if (root == null || lblSrc == null)
            {
                Plugin.Log.LogWarning("Pump panel art not found; the game's layout may have changed.");
                return null;
            }

            // The panel's own backing is the largest picture on it that is not part of the gauge panel.
            Image bgSrc = gui.GetComponent<Image>();
            if (bgSrc != null && bgSrc.sprite == null) bgSrc = null;
            float most = 0f;
            if (bgSrc == null) foreach (Image img in gui.GetComponentsInChildren<Image>(true))
            {
                if (img == null || img.sprite == null) continue;
                if (side != null && img.transform.IsChildOf(side.transform)) continue;
                Rect r = img.rectTransform.rect;
                float area = Mathf.Abs(r.width * r.height);
                if (area > most) { most = area; bgSrc = img; }
            }
            if (bgSrc == null)
            {
                Plugin.Log.LogWarning("Pump panel backing not found; the game's layout may have changed.");
                return null;
            }

            // Beside the panel, on the side away from the gauges.
            bool gaugesRight = false;
            if (side != null)
            {
                Rect at = Backing(root, bgSrc);
                Vector3 sp = root.InverseTransformPoint(side.transform.position);
                gaugesRight = sp.x > at.center.x;
            }
            Button[] screws = AccessTools.Field(typeof(GUIAirPump), "btnScrews").GetValue(gui) as Button[];
            Image screwSrc = screws != null && screws.Length > 0 && screws[0] != null ? screws[0].GetComponent<Image>() : null;
            SourcePlate plate = Make(root, lblSrc, bgSrc, screwSrc, gaugesRight, 0f);
            plate._rows.OnPick = plate.Pick;
            plate._rows.Listener = delegate { return plate._gui != null ? plate._gui.COSelf : null; };
            return plate;
        }

        /// <summary>
        /// The same plate beside a light's control panel (the game's on/off panel), for its emergency
        /// input: made from that panel's own backing, screws and title lettering, as a pump's is from
        /// the pump's. The light panel says which row is in force and what a click on a row does.
        /// Beneath it, <paramref name="below"/> is a second, empty plate of the same make, level with the
        /// panel's bottom edge, for the light panel's APPLY INPUT TO buttons; the SOURCE plate stands on it,
        /// and it shows and hides with the SOURCE plate.
        /// </summary>
        public static SourcePlate Build(GUIOnOff gui, Func<CondOwner> listener, Action<int> pick, out RectTransform below)
        {
            below = null;
            RectTransform root = gui.transform as RectTransform;
            Image bgSrc = gui.GetComponent<Image>();
            Transform screwT = gui.transform.Find("btnScrew01");
            Image screwSrc = screwT != null ? screwT.GetComponent<Image>() : null;
            if (root == null || gui.lblTitle == null || bgSrc == null || bgSrc.sprite == null)
            {
                Plugin.Log.LogWarning("Light panel art not found for the source plate; the game's layout may have changed.");
                return null;
            }
            Rect at = Backing(root, bgSrc);
            float belowH = at.height * BelowShare, gap = at.width * GapShare;
            SourcePlate plate = Make(root, gui.lblTitle, bgSrc, screwSrc, false, belowH + gap);
            plate._rows.OnPick = pick;
            plate._rows.Listener = listener;
            RectTransform rt = (RectTransform)plate.transform;
            below = Backed(rt, "pnlApply", new Vector2(rt.sizeDelta.x, belowH),
                new Vector3(0f, -rt.sizeDelta.y * 0.5f - gap - belowH * 0.5f, 0f), bgSrc, screwSrc);
            return plate;
        }

        /// <summary>The plate's size and spacing, as shares of the panel's backing: as wide less 5%, half as tall, 7% of its width away.</summary>
        private const float WidthShare = 0.95f, HeightShare = 0.5f, GapShare = 0.07f;
        /// <summary>The height of the plate a light's SOURCE plate stands on, as a share of the panel's.</summary>
        private const float BelowShare = 0.24f;

        /// <summary>A bare plate: the panel's backing picture with its screws at the corners, centred at <paramref name="at"/> in the parent's space.</summary>
        internal static RectTransform Backed(Transform parent, string name, Vector2 size, Vector3 at, Image bgSrc, Image screwSrc)
        {
            RectTransform plateRt = TuningPlate.NewRect(name, parent);
            plateRt.sizeDelta = size;
            plateRt.localPosition = at;
            Image bg = TuningPlate.AddImage(TuningPlate.Fill(TuningPlate.NewRect("bgImage", plateRt), 0f, 0f, 1f, 1f), bgSrc.sprite, bgSrc.color);
            bg.type = bgSrc.type;
            bg.material = bgSrc.material;
            bg.raycastTarget = true;

            // Corner screws, from the panel's own.
            if (screwSrc != null && screwSrc.sprite != null)
            {
                Vector2[] corners = { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f) };
                for (int i = 0; i < corners.Length; i++)
                {
                    RectTransform s = TuningPlate.NewRect("screw" + i, plateRt);
                    s.anchorMin = s.anchorMax = corners[i];
                    s.sizeDelta = new Vector2(14f, 14f);
                    s.anchoredPosition = new Vector2(corners[i].x < 0.5f ? 11f : -11f, corners[i].y < 0.5f ? 11f : -11f);
                    TuningPlate.AddImage(s, screwSrc.sprite, screwSrc.color);
                }
            }
            return plateRt;
        }

        /// <summary>Where a panel's backing lies, in the panel's own space.</summary>
        private static Rect Backing(RectTransform root, Image bgSrc)
        {
            Vector3[] c = new Vector3[4];
            bgSrc.rectTransform.GetWorldCorners(c);
            Vector3 lo = root.InverseTransformPoint(c[0]), hi = root.InverseTransformPoint(c[2]);
            return Rect.MinMaxRect(Mathf.Min(lo.x, hi.x), Mathf.Min(lo.y, hi.y), Mathf.Max(lo.x, hi.x), Mathf.Max(lo.y, hi.y));
        }

        /// <summary>
        /// The plate itself, beside the panel's backing (to its left if <paramref name="onLeft"/>), its bottom edge
        /// <paramref name="lift"/> above the backing's: as wide as the backing, less a little, and half as tall.
        /// </summary>
        private static SourcePlate Make(RectTransform root, TMP_Text lblSrc, Image bgSrc, Image screwSrc, bool onLeft, float lift)
        {
            Rect at = Backing(root, bgSrc);
            float left = at.xMin, right = at.xMax, bottom = at.yMin;
            float width = at.width, height = at.height;
            float w = width * WidthShare, h = height * HeightShare, gap = width * GapShare;
            RectTransform plateRt = Backed(root, "pnlSource", new Vector2(w, h),
                new Vector3(onLeft ? left - gap - w * 0.5f : right + gap + w * 0.5f, bottom + lift + h * 0.5f, 0f), bgSrc, screwSrc);
            SourcePlate plate = plateRt.gameObject.AddComponent<SourcePlate>();
            plate._labelSrc = lblSrc;
            plate._grey = lblSrc.color;

            plate.Label(plateRt, "lblSource", "SOURCE", 0.14f, 0.86f, 0.50f, 0.96f, TextAlignmentOptions.Left, 14f);
            plate._name = plate.Label(plateRt, "lblName", "", 0.14f, 0.74f, 0.92f, 0.85f, TextAlignmentOptions.Left, 11f);

            // The slide switch: a well down the left with a bar that sits beside the picked row.
            plate._rows = PickRows.Build(plateRt, lblSrc, plate._grey, new PickRows.Layout
            {
                WellLeft = 0.07f, WellRight = 0.20f, Top = 0.70f, Bottom = 0.08f, MaxRow = 1f,
                LabelLeft = 0.25f, LabelRight = 0.80f, LabelHalf = 0.06f, LabelSize = 12f,
                LampLeft = 0.80f, LampRight = 0.94f, LampHalf = 0.075f, HitRight = 0.95f,
            });
            return plate;
        }

        private TMP_Text Label(RectTransform parent, string name, string text, float x0, float y0, float x1, float y1, TextAlignmentOptions align, float size)
        {
            return Plates.Legend(_labelSrc, parent, name, text, x0, y0, x1, y1, align, size, _grey);
        }

        /// <summary>Shows the plate for this source, or hides it when there is none.</summary>
        public void Show(GUIAirPump gui, CondOwner src)
        {
            _gui = gui;
            if (Show(src, Sig.Offered(src))) Place();
        }

        /// <summary>
        /// Shows the plate for this source and the things it can say, or hides it when there is no source
        /// or nothing it can say. Says whether it is shown.
        /// </summary>
        public bool Show(CondOwner src, string[] ids)
        {
            if (src == null) ids = null;
            gameObject.SetActive(ids != null);
            _ids = ids;
            _rows.Show(ids != null ? src : null, ids);
            if (ids == null) return false;
            string name = src.strNameShort;
            if (string.IsNullOrEmpty(name)) name = src.strNameFriendly ?? src.strName;
            _name.text = name != null ? name.ToUpperInvariant() : "";
            return true;
        }

        /// <summary>Puts the switch beside this row (none if -1).</summary>
        public void Place(int at)
        {
            _rows.Place(at);
        }

        /// <summary>The row in force: the one picked, or failing that the one the game itself listens for.</summary>
        private int Current()
        {
            if (_ids == null || _gui == null) return -1;
            string pick = null;
            Dictionary<string, string> map = _gui.GetPropMap();
            if (map != null) map.TryGetValue(Sig.Key, out pick);
            if (string.IsNullOrEmpty(pick)) pick = Sig.Stock(_gui.COSelf);
            return Array.IndexOf(_ids, pick);
        }

        private void Place()
        {
            _rows.Place(Current());
        }

        private void Pick(int row)
        {
            if (_gui == null || _ids == null || row < 0 || row >= _ids.Length) return;
            _gui.SetPropMapData(Sig.Key, _ids[row]);
            TuningPlate.Click();
            Place();
        }
    }

    /// <summary>Lettering for the bolted-on plates, copied from one of the game's own printed legends.</summary>
    internal static class Plates
    {
        public static TMP_Text Legend(TMP_Text src, RectTransform parent, string name, string text,
            float x0, float y0, float x1, float y1, TextAlignmentOptions align, float size, Color colour)
        {
            GameObject go = UnityEngine.Object.Instantiate(src.gameObject, parent, false);
            go.name = name;
            go.SetActive(true);
            TuningPlate.Fill((RectTransform)go.transform, x0, y0, x1, y1);
            TMP_Text t = go.GetComponent<TMP_Text>();
            t.text = text;
            t.color = colour;
            t.alignment = align;
            t.enableAutoSizing = true;
            t.fontSizeMin = 5f;
            t.fontSizeMax = size;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>A line scored across the plate at height y: a dark groove with a lit edge under it.</summary>
        public static void Groove(RectTransform plate, float y, float x0, float x1, float thick)
        {
            RectTransform dark = TuningPlate.Fill(TuningPlate.NewRect("groove", plate), x0, y, x1, y);
            dark.sizeDelta = new Vector2(0f, thick);
            dark.anchoredPosition = new Vector2(0f, thick * 0.5f);
            TuningPlate.AddImage(dark, null, new Color(0.09f, 0.09f, 0.09f, 1f));
            RectTransform lit = TuningPlate.Fill(TuningPlate.NewRect("grooveEdge", plate), x0, y, x1, y);
            lit.sizeDelta = new Vector2(0f, thick);
            lit.anchoredPosition = new Vector2(0f, -thick * 0.5f);
            TuningPlate.AddImage(lit, null, new Color(0.35f, 0.35f, 0.35f, 1f));
        }
    }

    /// <summary>
    /// A slide switch with one row per thing a source can say: the row's legend, a lamp lit while
    /// the source is saying it, and the switch's handle beside the row picked. Clicking a row picks
    /// it. The SOURCE plate beside a pump, heater or cooler, or a light's control panel, uses it.
    /// </summary>
    public class PickRows : MonoBehaviour
    {
        /// <summary>
        /// Where the parts go, as fractions of the plate. The rows share the space from Top down to
        /// Bottom, but no row is taller than MaxRow; the switch is as long as its rows.
        /// </summary>
        public struct Layout
        {
            public float WellLeft, WellRight, Top, Bottom, MaxRow;
            public float LabelLeft, LabelRight, LabelHalf, LabelSize, LampLeft, LampRight, LampHalf, HitRight;
        }

        /// <summary>Called with the row clicked.</summary>
        public Action<int> OnPick;
        /// <summary>The device listening, for sources whose answer depends on where it is (a door's far side).</summary>
        public Func<CondOwner> Listener;

        private Layout _at;
        private TMP_Text _labelSrc;
        private Color _grey;
        private RectTransform _well, _handle, _rows;
        private Sprite _lampOn, _lampOff;
        private Image[] _lamps;
        private TMP_Text[] _labels;
        private CondOwner _src;
        private string[] _ids;
        private float _next;
        private static readonly Color Lit = new Color(0.30f, 0.92f, 0.16f);

        public static PickRows Build(RectTransform plate, TMP_Text labelSrc, Color grey, Layout at)
        {
            RectTransform rt = TuningPlate.Fill(TuningPlate.NewRect("pickRows", plate), 0f, 0f, 1f, 1f);
            PickRows rows = rt.gameObject.AddComponent<PickRows>();
            rows._at = at;
            rows._labelSrc = labelSrc;
            rows._grey = grey;
            rows._well = TuningPlate.Fill(TuningPlate.NewRect("well", rt), at.WellLeft, at.Bottom, at.WellRight, at.Top);
            Image wi = TuningPlate.AddImage(rows._well, TuningPlate.WellSprite(), Color.white);
            wi.type = Image.Type.Sliced;
            TuningPlate.AddImage(TuningPlate.Fill(TuningPlate.NewRect("track", rows._well), 0.44f, 0.08f, 0.56f, 0.92f), null, new Color(0f, 0f, 0f, 1f));
            Sprite bar = TuningPlate.ThrottleHandleSprite();
            rows._handle = TuningPlate.NewRect("handle", rows._well);
            TuningPlate.AddImage(rows._handle, bar, bar != null ? Color.white : new Color(0.02f, 0.02f, 0.02f, 1f));
            rows._lampOn = TuningPlate.LedSprite(Lit, true);
            rows._lampOff = TuningPlate.LedSprite(Lit, false);
            rows._rows = TuningPlate.Fill(TuningPlate.NewRect("rows", rt), 0f, 0f, 1f, 1f);
            return rows;
        }

        /// <summary>Shows a row for each of these, or nothing (not even the switch) when there are none.</summary>
        public void Show(CondOwner src, string[] ids)
        {
            bool any = ids != null && ids.Length > 0;
            _well.gameObject.SetActive(any);
            if (!any)
            {
                if (_ids != null) for (int i = _rows.childCount - 1; i >= 0; i--) Destroy(_rows.GetChild(i).gameObject);
                _src = null;
                _ids = null;
                _lamps = null;
                return;
            }
            if (src != _src || ids != _ids)
            {
                _src = src;
                _ids = ids;
                for (int i = _rows.childCount - 1; i >= 0; i--) Destroy(_rows.GetChild(i).gameObject);
                _lamps = new Image[ids.Length];
                _labels = new TMP_Text[ids.Length];
                float step = Mathf.Min((_at.Top - _at.Bottom) / ids.Length, _at.MaxRow);
                TuningPlate.Fill(_well, _at.WellLeft, _at.Top - step * ids.Length, _at.WellRight, _at.Top);
                for (int i = 0; i < ids.Length; i++)
                {
                    float y1 = _at.Top - step * i, y0 = y1 - step, mid = (y0 + y1) * 0.5f;
                    int row = i;
                    // The whole row takes the click.
                    RectTransform hit = TuningPlate.Fill(TuningPlate.NewRect("row" + i, _rows), _at.WellLeft, y0, _at.HitRight, y1);
                    Image hi = TuningPlate.AddImage(hit, null, new Color(0f, 0f, 0f, 0f));
                    hi.raycastTarget = true;
                    hit.gameObject.AddComponent<ClickTarget>().OnClick = delegate { if (OnPick != null) OnPick(row); };
                    _labels[i] = Plates.Legend(_labelSrc, _rows, "lbl" + i, Sig.Label(ids[i]), _at.LabelLeft, mid - _at.LabelHalf, _at.LabelRight, mid + _at.LabelHalf,
                        TextAlignmentOptions.Left, _at.LabelSize, _grey);
                    RectTransform lamp = TuningPlate.Fill(TuningPlate.NewRect("lamp" + i, _rows), _at.LampLeft, mid - _at.LampHalf, _at.LampRight, mid + _at.LampHalf);
                    _lamps[i] = TuningPlate.AddImage(lamp, _lampOff, Color.white);
                    _lamps[i].preserveAspect = true;
                }
            }
            _next = 0f;
        }

        /// <summary>Puts the handle beside this row, lettered white; -1 for none.</summary>
        public void Place(int at)
        {
            _handle.gameObject.SetActive(at >= 0);
            if (_ids == null) return;
            float n = _ids.Length;
            if (at >= 0)
            {
                float mid = 1f - (at + 0.5f) / n;
                _handle.anchorMin = new Vector2(0.08f, mid - 0.32f / n);
                _handle.anchorMax = new Vector2(0.92f, mid + 0.32f / n);
                _handle.offsetMin = _handle.offsetMax = Vector2.zero;
            }
            for (int i = 0; i < _labels.Length; i++)
                if (_labels[i] != null) _labels[i].color = i == at ? Color.white : _grey;
        }

        private void Update()
        {
            if (_ids == null || _lamps == null || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            CondOwner listener = Listener != null ? Listener() : null;
            for (int i = 0; i < _ids.Length; i++)
            {
                if (_lamps[i] == null) continue;
                bool on = false;
                try { on = Sig.Is(_src, _ids[i], listener); } catch (Exception) { }
                _lamps[i].sprite = on ? _lampOn : _lampOff;
            }
        }
    }

    /// <summary>
    /// Stock fault: a box that sends to a device whose own electrics have not finished starting
    /// (the first second after a load, or just after it is built) throws, and the signal is
    /// lost. Hold such signals and hand them over once the device is ready.
    /// </summary>
    [HarmonyPatch(typeof(Electrical), "AddSignal")]
    public static class NotReady
    {
        private struct Held { public Electrical To; public ElectricalSignal Signal; public float Until; }
        private static readonly List<Held> Waiting = new List<Held>();
        private static readonly System.Reflection.FieldInfo Self = AccessTools.Field(typeof(Electrical), "coSelf");

        private static bool Ready(Electrical e)
        {
            return !e.isInitialising && Self != null && (Self.GetValue(e) as CondOwner) != null;
        }

        [HarmonyPrefix]
        public static bool Prefix(Electrical __instance, ElectricalSignal signal)
        {
            if (Ready(__instance)) return true;
            if (Waiting.Count < 256)
                Waiting.Add(new Held { To = __instance, Signal = signal, Until = Time.unscaledTime + 30f });
            return false;
        }

        public static void Deliver()
        {
            for (int i = 0; i < Waiting.Count; i++)
            {
                Held h = Waiting[i];
                if (h.To == null || Time.unscaledTime > h.Until) { Waiting.RemoveAt(i--); continue; }
                if (!Ready(h.To)) continue;
                Waiting.RemoveAt(i--);
                try { h.To.AddSignal(h.Signal); } catch (Exception e) { Plugin.Log.LogWarning("held signal: " + e.Message); }
            }
        }
    }

    /// <summary>
    /// Signals, part three: sources into the game's Signal Box. The stock box only hears other
    /// boxes. Here a box can be given inputs from the same sources a device can listen to, each
    /// with one picked signal, and the mod keeps the box told: it posts the game's own connect,
    /// on and off messages to the box in the source's name, so the box's gate knob, delay slider
    /// and outputs all work on them as on any other input. The list lives with the box's wiring
    /// ("sigIn" in its Electrical settings) as source:signal pairs.
    /// </summary>
    public static class Feed
    {
        public const string MapKey = "Electrical", Key = "sigIn";
        public const int MostSources = 5;
        /// <summary>Joins a source's ID and a signal into the name the box knows the input by.</summary>
        public const char Join = '~';
        private static readonly List<CondOwner> Boxes = new List<CondOwner>();
        private static readonly Dictionary<string, double> Sent = new Dictionary<string, double>();

        public struct Input { public string Source, Signal; }

        public static string Name(string source, string signal) { return source + Join + signal; }

        public static List<Input> Read(CondOwner box)
        {
            List<Input> list = new List<Input>();
            Dictionary<string, string> map;
            string text;
            if (box == null || box.mapGUIPropMaps == null || !box.mapGUIPropMaps.TryGetValue(MapKey, out map) || map == null) return list;
            if (!map.TryGetValue(Key, out text) || string.IsNullOrEmpty(text)) return list;
            foreach (string part in text.Split(','))
            {
                // "source:" with nothing after it is a wired source with none of its signals switched on.
                int at = part.LastIndexOf(':');
                if (at <= 0) continue;
                list.Add(new Input { Source = part.Substring(0, at), Signal = part.Substring(at + 1) });
            }
            return list;
        }

        private static void Write(CondOwner box, List<Input> list)
        {
            Dictionary<string, string> map;
            if (box == null || box.mapGUIPropMaps == null || !box.mapGUIPropMaps.TryGetValue(MapKey, out map) || map == null) return;
            if (list.Count == 0) { map.Remove(Key); return; }
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            foreach (Input i in list)
            {
                if (b.Length > 0) b.Append(',');
                b.Append(i.Source).Append(':').Append(i.Signal);
            }
            map[Key] = b.ToString();
        }

        public static void Register(CondOwner box)
        {
            if (box != null && !Boxes.Contains(box)) Boxes.Add(box);
        }

        /// <summary>True if the box's own list has this input: the test for sparing it from the game's audit.</summary>
        public static bool Has(CondOwner box, string name)
        {
            foreach (Input i in Read(box))
                if (i.Signal.Length > 0 && Name(i.Source, i.Signal) == name) return true;
            return false;
        }

        /// <summary>The sources wired to this box, in the order they were wired.</summary>
        public static List<string> Sources(List<Input> list)
        {
            List<string> sources = new List<string>();
            foreach (Input i in list)
                if (!sources.Contains(i.Source)) sources.Add(i.Source);
            return sources;
        }

        /// <summary>
        /// Wires a source in, listening for the first thing it can say that is not wired already.
        /// False if it cannot be added.
        /// </summary>
        public static bool Add(CondOwner box, CondOwner src)
        {
            string[] offered = Sig.Offered(src);
            if (box == null || src == null || src == box || offered == null) return false;
            List<Input> list = Read(box);
            List<string> sources = Sources(list);
            if (!sources.Contains(src.strID) && sources.Count >= MostSources) return false;
            foreach (string id in offered)
            {
                bool wired = false;
                foreach (Input i in list) if (i.Source == src.strID && i.Signal == id) wired = true;
                if (wired) continue;
                list.RemoveAll(i => i.Source == src.strID && i.Signal.Length == 0);
                list.Add(new Input { Source = src.strID, Signal = id });
                Write(box, list);
                Register(box);
                Tick();
                return true;
            }
            return false;
        }

        /// <summary>Wires or unwires one thing a source can say.</summary>
        public static void Toggle(CondOwner box, string source, string signal)
        {
            List<Input> list = Read(box);
            int at = list.FindIndex(i => i.Source == source && i.Signal == signal);
            if (at >= 0)
            {
                // Switching the last one off leaves the source wired, with nothing on. Only X unwires it.
                if (list.FindAll(i => i.Source == source).Count == 1) list[at] = new Input { Source = source, Signal = "" };
                else list.RemoveAt(at);
                Write(box, list);
                Drop(box, Name(source, signal));
                return;
            }
            // Keep a source's signals together, after its last one.
            int empty = list.FindIndex(i => i.Source == source && i.Signal.Length == 0);
            int last = list.FindLastIndex(i => i.Source == source);
            if (empty >= 0) list[empty] = new Input { Source = source, Signal = signal };
            else list.Insert(last >= 0 ? last + 1 : list.Count, new Input { Source = source, Signal = signal });
            Write(box, list);
            Register(box);
            Tick();
        }

        public static void Remove(CondOwner box, string source)
        {
            List<Input> list = Read(box);
            foreach (Input i in list)
                if (i.Source == source && i.Signal.Length > 0) Drop(box, Name(i.Source, i.Signal));
            list.RemoveAll(i => i.Source == source);
            Write(box, list);
        }

        private static void Drop(CondOwner box, string name)
        {
            Sent.Remove(box.strID + "|" + name);
            Electrical elec = box.Electrical;
            if (elec != null && elec.inputConnections.ContainsKey(name)) elec.AddSignal(new ElectricalSignal(name, SignalType.Disconnect));
        }

        /// <summary>Tells each box anything that has changed since it was last told.</summary>
        public static void Tick()
        {
            NotReady.Deliver();
            for (int b = Boxes.Count - 1; b >= 0; b--)
            {
                CondOwner box = Boxes[b];
                if (box == null || box.bDestroyed) { Boxes.RemoveAt(b); continue; }
                Electrical elec = box.Electrical;
                if (elec == null || elec.isInitialising || box.ship == null) continue;
                List<Input> list = Read(box);
                if (list.Count == 0) { Boxes.RemoveAt(b); continue; }
                bool changed = false;
                double now = StarSystem.fEpoch;
                foreach (Input input in list.ToArray())
                {
                    string name = Name(input.Source, input.Signal), key = box.strID + "|" + name;
                    CondOwner src = box.ship.GetCOByID(input.Source);
                    bool idle = input.Signal.Length == 0;       // wired, nothing switched on
                    if (src == null || Sig.Offered(src) == null || (!idle && !Sig.Has(Sig.Offered(src), input.Signal)))
                    {
                        // The source has gone (or is no longer one): unwire it.
                        list.RemoveAll(i => i.Source == input.Source && i.Signal == input.Signal);
                        changed = true;
                        if (!idle) Drop(box, name);
                        continue;
                    }
                    if (idle) continue;
                    // An input from before a source could say several things at once went by the
                    // source's bare ID. Take that one out; the named one replaces it.
                    double old;
                    string oldKey = box.strID + "|" + input.Source;
                    if (elec.inputConnections.ContainsKey(input.Source) && (!Sent.TryGetValue(oldKey, out old) || now - old > elec.GetSliderReal() + 2.0))
                    {
                        elec.AddSignal(new ElectricalSignal(input.Source, SignalType.Disconnect));
                        Sent[oldKey] = now;
                    }
                    bool want = Sig.Is(src, input.Signal, box);
                    double told;
                    ElectricalConnection conn;
                    bool wired = elec.inputConnections.TryGetValue(name, out conn);
                    // A message already on its way (the box's delay) is waited for, not repeated.
                    if (Sent.TryGetValue(key, out told) && now - told < elec.GetSliderReal() + 2.0) continue;
                    if (wired && (conn.signalType == SignalType.On) == want && conn.signalType != SignalType.Connect) continue;
                    if (!wired) elec.AddSignal(new ElectricalSignal(name, SignalType.Connect));
                    elec.AddSignal(new ElectricalSignal(name, want ? SignalType.On : SignalType.Off));
                    Sent[key] = now;
                }
                if (changed) Write(box, list);
            }
        }
    }

    /// <summary>
    /// Every so often a box strikes out any input whose name is not the ID of something on the
    /// ship. Ours are an ID with a signal on the end, so they are set aside while the game checks
    /// and put back after, provided the box's own list still has them. Without the mod nothing
    /// puts them back, which is what clears them out of a save once the mod is removed.
    /// </summary>
    [HarmonyPatch(typeof(Electrical), "AuditConnections")]
    internal static class AuditSpares
    {
        private static void Prefix(Electrical __instance, out List<ElectricalConnection> __state)
        {
            __state = null;
            try
            {
                foreach (KeyValuePair<string, ElectricalConnection> kv in __instance.inputConnections)
                {
                    if (kv.Key == null || kv.Key.IndexOf(Feed.Join) < 0) continue;
                    if (__state == null) __state = new List<ElectricalConnection>();
                    __state.Add(kv.Value);
                }
                if (__state != null)
                    foreach (ElectricalConnection c in __state) __instance.inputConnections.Remove(c.originID);
            }
            catch (Exception e)
            {
                Plugin.Once("Setting a box's source inputs aside for the game's check failed", e);
            }
        }

        private static void Postfix(Electrical __instance, List<ElectricalConnection> __state)
        {
            if (__state == null) return;
            try
            {
                foreach (ElectricalConnection c in __state)
                    if (Feed.Has(__instance.coSelf, c.originID)) __instance.inputConnections[c.originID] = c;
                __instance.SetGPM();
            }
            catch (Exception e)
            {
                Plugin.Once("Putting a box's source inputs back after the game's check failed", e);
            }
        }
    }

    /// <summary>A box loaded from a save with inputs of ours is picked up as soon as its wiring is read.</summary>
    [HarmonyPatch(typeof(Electrical), "InitGPMValues")]
    internal static class BoxLoaded
    {
        private static void Postfix(Electrical __instance)
        {
            try
            {
                if (__instance != null && __instance.coSelf != null && Feed.Read(__instance.coSelf).Count > 0) Feed.Register(__instance.coSelf);
            }
            catch (Exception e)
            {
                Plugin.Once("Picking up a signal box's inputs failed", e);
            }
        }
    }

    /// <summary>
    /// The game's box, switched on at its main switch, tells every output "on" without looking at
    /// its gate, and they stay on until the gate's result next changes. So a box whose inputs say
    /// "off" runs its outputs anyway from the moment it is switched on. Here the gate's answer is
    /// sent straight after, so ON always means "follow the inputs".
    /// </summary>
    [HarmonyPatch(typeof(Electrical), "ToggleOverride")]
    internal static class SwitchedOnFollowsGate
    {
        private static void Postfix(Electrical __instance)
        {
            try
            {
                if (!__instance.bOverride || __instance.status) return;     // switched off, or the gate agrees with "on"
                foreach (ElectricalConnection output in __instance.GetConnections())
                    if (output.switchStatus) __instance.QueueSignal(output.originID, SignalType.Off);
            }
            catch (Exception e)
            {
                Plugin.Once("Sending a box's gate result after it was switched on failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GUIBreaker), "Init")]
    internal static class BoxOpened
    {
        private static void Postfix(GUIBreaker __instance)
        {
            try
            {
                InputsPlate plate = __instance.GetComponentInChildren<InputsPlate>(true);
                if (plate == null) plate = InputsPlate.Build(__instance);
                if (plate != null) plate.Show(__instance);
            }
            catch (Exception e)
            {
                Plugin.Once("Could not build the signal box's inputs plate", e);
            }
        }
    }

    /// <summary>A source picked while wiring an input goes to the inputs list, not to the box's outputs.</summary>
    [HarmonyPatch(typeof(GUIBreaker), "SetInput")]
    internal static class BoxWired
    {
        private static bool Prefix(GUIBreaker __instance, CondOwner co)
        {
            if (InputsPlate.Wiring != __instance) return true;
            InputsPlate.Wiring = null;
            try
            {
                if (co != null && Feed.Add(__instance.COSelf, co)) TuningPlate.Click();
                InputsPlate plate = __instance.GetComponentInChildren<InputsPlate>(true);
                if (plate != null) plate.Show(__instance);
            }
            catch (Exception e)
            {
                Plugin.Once("Wiring an input to a signal box failed", e);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(CrewSim), "HideInputSelector")]
    internal static class WiringOver
    {
        private static void Postfix() { InputsPlate.Wiring = null; LightPanel.Wiring = null; }
    }

    /// <summary>
    /// The plate beside the Signal Box panel: its inputs from sources. Each row has a lamp (lit
    /// while the source is saying the picked thing), the source's name, the picked signal (click
    /// to move to the next) and an eject mark. The button at the bottom wires another.
    /// </summary>
    public class InputsPlate : MonoBehaviour
    {
        /// <summary>The box panel that asked for the wiring picker, until the pick is made or abandoned.</summary>
        internal static GUIBreaker Wiring;

        private GUIBreaker _gui;
        private TMP_Text _labelSrc;
        private Color _grey;
        private RectTransform _rows;
        private Sprite _on, _off;
        private Vector3 _baseScale = Vector3.one;
        private readonly List<Image> _lamps = new List<Image>();
        private readonly List<Feed.Input> _lampFor = new List<Feed.Input>();
        private List<Feed.Input> _shown = new List<Feed.Input>();
        private float _next;
        private const float RowsTop = 0.89f, RowsBottom = 0.12f;

        public static InputsPlate Build(GUIBreaker gui)
        {
            RectTransform root = gui.transform as RectTransform;
            // Lettering from one of the panel's printed captions, not its LCD readout.
            TMP_Text lblSrc = null;
            foreach (TMP_Text t in gui.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t == null || t.text == null) continue;
                string caption = t.text.Trim().ToUpperInvariant();
                if (caption == "OVERRIDE" || (lblSrc == null && (caption == "OUTPUT RAIL" || caption == "DELAY"))) lblSrc = t;
            }
            if (lblSrc == null) lblSrc = gui.sliderTxt;
            if (root == null || lblSrc == null)
            {
                Plugin.Log.LogWarning("Signal box panel art not found; the game's layout may have changed.");
                return null;
            }
            Image bgSrc = gui.GetComponent<Image>();
            if (bgSrc != null && bgSrc.sprite == null) bgSrc = null;
            float most = 0f;
            if (bgSrc == null) foreach (Image img in gui.GetComponentsInChildren<Image>(true))
            {
                if (img == null || img.sprite == null) continue;
                Rect r = img.rectTransform.rect;
                float area = Mathf.Abs(r.width * r.height);
                if (area > most) { most = area; bgSrc = img; }
            }
            if (bgSrc == null)
            {
                Plugin.Log.LogWarning("Signal box panel backing not found; the game's layout may have changed.");
                return null;
            }
            Vector3[] c = new Vector3[4];
            bgSrc.rectTransform.GetWorldCorners(c);
            Vector3 lo = root.InverseTransformPoint(c[0]), hi = root.InverseTransformPoint(c[2]);
            float left = Mathf.Min(lo.x, hi.x), right = Mathf.Max(lo.x, hi.x), bottom = Mathf.Min(lo.y, hi.y), top = Mathf.Max(lo.y, hi.y);
            float width = right - left, height = top - bottom;
            // The panel fills the view but for a strip on its left, part of which the PDA's buttons
            // use. The plate is a narrow card in what is left of that strip, hard against the panel.
            // Drawn smaller (the setting), the panel leaves room for a wider card.
            bool room = Plugin.BoxScale.Value < 0.9f;
            float w = width * (room ? 0.30f : 0.172f), h = height * (room ? 0.96f : 0.78f), gap = width * 0.004f;
            RectTransform plateRt = TuningPlate.NewRect("pnlInputs", root);
            plateRt.sizeDelta = new Vector2(w, h);
            plateRt.localPosition = new Vector3(left - gap - w * 0.5f, top - height * 0.02f - h * 0.5f, 0f);
            InputsPlate plate = plateRt.gameObject.AddComponent<InputsPlate>();
            plate._baseScale = root.localScale;
            plate._labelSrc = lblSrc;
            plate._grey = new Color(0.38f, 0.36f, 0.33f, 1f);
            // These lamps are drawn very small, where the game's own breaker LED reads as barely lit.
            // Drawn here instead, with a lens that nearly fills the picture.
            plate._on = TuningPlate.LedSprite(new Color(0.30f, 0.92f, 0.16f), true, 26f, 5f);
            plate._off = TuningPlate.LedSprite(new Color(0.30f, 0.92f, 0.16f), false, 26f, 5f);

            // A plain card in the panel's own cream, with a dark edge. (The panel's backing picture
            // is its whole printed face, so it cannot be borrowed the way the alarm's can.)
            Image edge = TuningPlate.AddImage(TuningPlate.Fill(TuningPlate.NewRect("edge", plateRt), 0f, 0f, 1f, 1f), null, new Color(0.10f, 0.10f, 0.10f, 1f));
            edge.raycastTarget = true;
            RectTransform face = TuningPlate.Fill(TuningPlate.NewRect("face", plateRt), 0f, 0f, 1f, 1f);
            face.offsetMin = new Vector2(3f, 3f);
            face.offsetMax = new Vector2(-3f, -3f);
            TuningPlate.AddImage(face, null, new Color(0.953f, 0.906f, 0.812f, 1f));
            // An orange band across the top, as on the panel.
            TuningPlate.AddImage(TuningPlate.Fill(TuningPlate.NewRect("band", face), 0f, 0.905f, 1f, 1f), null, new Color(1f, 0.52f, 0.02f, 1f));

            plate.Label(plateRt, "lblInputs", "INPUTS", 0.08f, 0.915f, 0.92f, 0.985f, TextAlignmentOptions.Left, 16f, Color.white);
            plate._rows = TuningPlate.Fill(TuningPlate.NewRect("rows", plateRt), 0f, 0f, 1f, 1f);

            RectTransform add = TuningPlate.Fill(TuningPlate.NewRect("btnWire", plateRt), 0.08f, 0.03f, 0.92f, 0.10f);
            Image ai = TuningPlate.AddImage(add, TuningPlate.WellSprite(), Color.white);
            ai.type = Image.Type.Sliced;
            ai.raycastTarget = true;
            add.gameObject.AddComponent<ClickTarget>().OnClick = delegate { plate.Wire(); };
            plate.Label(add, "lblWire", "WIRE INPUT", 0.05f, 0.1f, 0.95f, 0.9f, TextAlignmentOptions.Center, 12f, Color.white);
            return plate;
        }

        private TMP_Text Label(RectTransform parent, string name, string text, float x0, float y0, float x1, float y1, TextAlignmentOptions align, float size, Color colour)
        {
            GameObject go = Instantiate(_labelSrc.gameObject, parent, false);
            go.name = name;
            go.SetActive(true);
            TuningPlate.Fill((RectTransform)go.transform, x0, y0, x1, y1);
            TMP_Text t = go.GetComponent<TMP_Text>();
            t.text = text;
            t.color = colour;
            t.alignment = align;
            t.enableAutoSizing = true;
            t.fontSizeMin = 5f;
            t.fontSizeMax = size;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }

        private void Wire()
        {
            if (_gui == null || _gui.COSelf == null || CrewSim.objInstance == null) return;
            Wiring = _gui;
            CrewSim.bJustClickedInput = true;
            CrewSim.objInstance.ShowInputSelector(Sig.Sources, _gui);
        }

        public void Show(GUIBreaker gui)
        {
            _gui = gui;
            // The game draws this panel to fill the screen. Bring it down to a practical size.
            gui.transform.localScale = _baseScale * Plugin.BoxScale.Value;
            CondOwner box = gui.COSelf;
            _shown = Feed.Read(box);
            _lamps.Clear();
            _lampFor.Clear();
            for (int i = _rows.childCount - 1; i >= 0; i--) Destroy(_rows.GetChild(i).gameObject);
            List<string> sources = Feed.Sources(_shown);
            float step = (RowsTop - RowsBottom) / Feed.MostSources;
            for (int i = 0; i < sources.Count && i < Feed.MostSources; i++)
            {
                // Two lines to a source: its name and the eject mark above, and below a button for
                // each thing it can say. A button is lettered white while that thing is wired in,
                // with a lamp that is lit while the source is saying it.
                float y1 = RowsTop - step * i, y0 = y1 - step, mid = (y0 + y1) * 0.5f, pad = step * 0.07f;
                string source = sources[i];
                CondOwner src = box != null && box.ship != null ? box.ship.GetCOByID(source) : null;
                string name = src != null ? (string.IsNullOrEmpty(src.strNameShort) ? src.strNameFriendly : src.strNameShort) : "?";
                Label(_rows, "name" + i, (name ?? "?").ToUpperInvariant(), 0.06f, mid + pad * 0.5f, 0.80f, y1 - pad, TextAlignmentOptions.Left, 13f, _grey);
                RectTransform eject = TuningPlate.Fill(TuningPlate.NewRect("eject" + i, _rows), 0.83f, mid + pad * 0.5f, 0.95f, y1 - pad);
                Image ei = TuningPlate.AddImage(eject, TuningPlate.WellSprite(), Color.white);
                ei.type = Image.Type.Sliced;
                ei.raycastTarget = true;
                eject.gameObject.AddComponent<ClickTarget>().OnClick = delegate { Feed.Remove(_gui.COSelf, source); TuningPlate.Click(); Show(_gui); };
                Label(eject, "lbl", "X", 0.1f, 0.1f, 0.9f, 0.9f, TextAlignmentOptions.Center, 12f, Color.white);

                string[] offered = Sig.Offered(src);
                if (offered == null) continue;
                float span = 0.90f / offered.Length;
                for (int k = 0; k < offered.Length; k++)
                {
                    string signal = offered[k];
                    bool wired = _shown.Exists(x => x.Source == source && x.Signal == signal);
                    float x0 = 0.05f + span * k + 0.008f, x1 = 0.05f + span * (k + 1) - 0.008f;
                    RectTransform pick = TuningPlate.Fill(TuningPlate.NewRect("pick" + i + "_" + k, _rows), x0, y0 + pad, x1, mid - pad * 0.5f);
                    Image pi = TuningPlate.AddImage(pick, TuningPlate.WellSprite(), Color.white);
                    pi.type = Image.Type.Sliced;
                    pi.raycastTarget = true;
                    pick.gameObject.AddComponent<ClickTarget>().OnClick = delegate { Feed.Toggle(_gui.COSelf, source, signal); TuningPlate.Click(); Show(_gui); };
                    RectTransform lamp = TuningPlate.Fill(TuningPlate.NewRect("lamp", pick), 0.02f, 0.06f, 0.26f, 0.94f);
                    Image li = TuningPlate.AddImage(lamp, _off, Color.white);
                    li.preserveAspect = true;
                    li.enabled = wired;
                    Label(pick, "lbl", Sig.Label(signal), 0.26f, 0.1f, 0.97f, 0.9f, TextAlignmentOptions.Center, 11f, wired ? Color.white : new Color(0.45f, 0.45f, 0.45f, 1f));
                    if (wired)
                    {
                        _lamps.Add(li);
                        _lampFor.Add(new Feed.Input { Source = source, Signal = signal });
                    }
                }
            }
            _next = 0f;
        }

        private void Update()
        {
            if (_gui == null || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            CondOwner box = _gui.COSelf;
            if (box == null || box.ship == null) return;
            // Something else changed the list (a source was removed): draw it again.
            List<Feed.Input> now = Feed.Read(box);
            if (now.Count != _shown.Count) { Show(_gui); return; }
            for (int i = 0; i < _lamps.Count && i < _lampFor.Count; i++)
            {
                if (_lamps[i] == null) continue;
                bool on = false;
                try { on = Sig.Is(box.ship.GetCOByID(_lampFor[i].Source), _lampFor[i].Signal, box); } catch (Exception) { }
                _lamps[i].sprite = on ? _on : _off;
            }
        }
    }

    /// <summary>
    /// Signals, part four: emergency lighting. The lights that can be set to a colour get a control
    /// panel of their own: a power switch, a colour switch and an emergency input. The input takes
    /// any source a pump can listen to (an alarm, thermostat, nav station, exterior airlock or door)
    /// or a Signal Box, and one of the things that source can say. While it is saying that, a lit
    /// light is switched to its red setting by the game's own "set to red" step; when it stops, the
    /// light is switched back to the colour it had. A dark light is left dark. The source does not
    /// power or gate the light: the pick is separate from the light's wiring. The pick and the colour
    /// to go back to live in the light's Electrical settings ("sigEmgy" the source's ID, "sigEmgyPick"
    /// what it must say, "sigNormal" the colour), which the game carries over when a light changes
    /// colour or is switched off and on (each of those swaps the light for a new one with the same
    /// ID). Saves from before 0.9.0 hold a Signal Box in "sigEmgy" and no "sigEmgyPick", which reads
    /// as "the box's signal is on", as it did then.
    /// </summary>
    public static class Emgy
    {
        public const string MapKey = "Electrical", BoxKey = "sigEmgy", PickKey = "sigEmgyPick", NormalKey = "sigNormal";
        public const string PanelKey = "SigLight", PanelMap = "SigLightUI";
        public const string Action = "ACTSigLightPanel", ActionAllow = "ACTSigLightPanelAllow";
        public const string CeilingCond = "IsCustomizableCeilingLight1x0", WallCond = "IsCustomizableWallLight1x0";
        private const string CeilingRedAllow = "ACTSwitchCeilingLightColorRedAllow", WallRedAllow = "ACTSwitchLightColorRedAllow";

        /// <summary>IDs of lights with a pick, or a colour still to put back. Never the lights themselves.</summary>
        private static readonly HashSet<string> Lights = new HashSet<string>();
        private static readonly List<string> Scratch = new List<string>();
        /// <summary>A light definition, and the game's step that sets a light to it.</summary>
        private static readonly Dictionary<string, string> AllowFor = new Dictionary<string, string>();
        private static string _redCeiling, _redWall;

        /// <summary>One colour a light can be set to: the colour's word in the game's step name, the lit definition, and the step.</summary>
        public struct Colour { public string Word, OnDef, Allow; }
        private static readonly List<Colour> CeilingColours = new List<Colour>(), WallColours = new List<Colour>();
        /// <summary>Lit and dark definitions of the same colour, both ways.</summary>
        private static readonly Dictionary<string, string> OffOf = new Dictionary<string, string>(), OnOf = new Dictionary<string, string>();
        /// <summary>A dark definition, and the mod's step that turns a dark light of another colour into it.</summary>
        private static readonly Dictionary<string, string> DarkStep = new Dictionary<string, string>();
        private const string DarkPrefix = "ACTSigLightDark";
        private static readonly string[] ColourOrder = { "Blue", "Orange", "Red", "Purple", "Green", "White" };
        /// <summary>What a new emergency source is first set to listen for: the reading that sounds like trouble.</summary>
        private static readonly string[] Alarming = { "trip", "on", "prox", "vac", "warm" };
        private static double _last = -1.0;
        private static CondTrigger _sources, _colourLights;

        private const string InstalledBox = "TSigEmgyBox";

        /// <summary>
        /// What the light's input picker offers: every kind of source a pump can take, and installed
        /// Signal Boxes (a loose box has the box's mark too). The box test is a trigger of its own,
        /// which the game looks up by name, so it is added to the game's list of triggers first.
        /// </summary>
        public static CondTrigger Sources
        {
            get
            {
                if (_sources == null)
                {
                    if (DataHandler.dictCTs != null && !DataHandler.dictCTs.ContainsKey(InstalledBox))
                        DataHandler.dictCTs[InstalledBox] = new CondTrigger(InstalledBox, new[] { "IsElectricalBox", "IsInstalled" }, new string[0], new string[0], new string[0]);
                    _sources = new CondTrigger("TSigEmgySource", new[] { "IsAlarm2", "IsNavStation", "IsDockSys", "IsDoor01" }, new string[0], new[] { InstalledBox }, new string[0]);
                    _sources.bAND = false;
                }
                return _sources;
            }
        }

        /// <summary>The lights that can be set to a colour, ceiling or wall.</summary>
        public static CondTrigger ColourLights
        {
            get
            {
                if (_colourLights == null)
                {
                    _colourLights = new CondTrigger("TSigColourLight", new[] { CeilingCond, WallCond }, new string[0], new string[0], new string[0]);
                    _colourLights.bAND = false;
                }
                return _colourLights;
            }
        }

        /// <summary>
        /// Once the game's data is in, before any save is read: the panel and its menu entry are
        /// added to the colour-setting light definitions (lit and dark, not loose), and the game's
        /// own colour steps are noted. Safe to run more than once.
        /// </summary>
        internal static void Setup()
        {
            if (Plugin.EmgyPanel == null || !Plugin.EmgyPanel.Value) return;
            if (DataHandler.dictInteractions == null || DataHandler.dictCOs == null || DataHandler.dictGUIPropMaps == null) return;

            AllowFor.Clear();
            foreach (KeyValuePair<string, JsonInteraction> kv in DataHandler.dictInteractions)
            {
                string n = kv.Key;
                JsonInteraction ia = kv.Value;
                if (n == null || ia == null || string.IsNullOrEmpty(ia.objLootModeSwitch)) continue;
                if (!n.EndsWith("Allow", StringComparison.Ordinal)) continue;
                if (!n.StartsWith("ACTSwitchCeilingLightColor", StringComparison.Ordinal) && !n.StartsWith("ACTSwitchLightColor", StringComparison.Ordinal)) continue;
                // The step names a loot of the light to become; for these it carries the definition's own name.
                if (!DataHandler.dictCOs.ContainsKey(ia.objLootModeSwitch)) continue;
                AllowFor[ia.objLootModeSwitch] = n;
            }
            _redCeiling = _redWall = null;
            BuildColours();
            foreach (KeyValuePair<string, string> kv in AllowFor)
            {
                if (kv.Value == CeilingRedAllow) _redCeiling = kv.Key;
                else if (kv.Value == WallRedAllow) _redWall = kv.Key;
            }
            if (_redCeiling == null && _redWall == null)
            {
                Plugin.Log.LogWarning("Emergency lights unavailable: the game's \"set to red\" steps for lights were not found.");
                return;
            }

            JsonInteraction open, allow;
            Dictionary<string, string> sensor;
            if (!DataHandler.dictInteractions.TryGetValue("GUISensor", out open) || open == null
                || !DataHandler.dictInteractions.TryGetValue("GUISensorAllow", out allow) || allow == null
                || !DataHandler.dictGUIPropMaps.TryGetValue("SensorUI", out sensor) || sensor == null)
            {
                Plugin.Log.LogWarning("Emergency light panel unavailable: the game's control panel step was not found.");
                return;
            }

            // The game's "Control Panel" step for a sensor, pointed at the light's own panel.
            JsonInteraction mine = open.Clone();
            mine.strName = Action;
            mine.strTooltip = "Opens the light's control panel: power, colour, and an emergency input behind the screws. While the signal you choose is on, the light shows red.";
            mine.aInverse = new[] { ActionAllow };
            mine.CTTestThem = "TIsInstalled";
            mine.strDuty = null;
            Add(mine);
            JsonInteraction mineAllow = allow.Clone();
            mineAllow.strName = ActionAllow;
            mineAllow.strRaiseUI = PanelKey;
            Add(mineAllow);

            // The panel: the game's small on/off panel (the one sensors use), titled for a light.
            Dictionary<string, string> map = new Dictionary<string, string>(sensor);
            map["strTitle"] = "Light";
            map["strFriendlyName"] = "Light";
            DataHandler.dictGUIPropMaps[PanelMap] = map;

            int count = 0;
            foreach (JsonCondOwner def in DataHandler.dictCOs.Values)
            {
                if (!IsPanelDef(def)) continue;
                List<string> ias = def.aInteractions != null ? new List<string>(def.aInteractions) : new List<string>();
                if (!ias.Contains(Action)) { ias.Add(Action); def.aInteractions = ias.ToArray(); }
                // Pairs of key and map name. Put ours first so an odd entry at the end stays where it was.
                string[] maps = def.mapGUIPropMaps ?? new string[0];
                bool has = false;
                for (int i = 0; i + 1 < maps.Length; i += 2) if (maps[i] == PanelKey) has = true;
                if (!has)
                {
                    string[] grown = new string[maps.Length + 2];
                    grown[0] = PanelKey;
                    grown[1] = PanelMap;
                    Array.Copy(maps, 0, grown, 2, maps.Length);
                    def.mapGUIPropMaps = grown;
                }
                count++;
            }
            Plugin.Log.LogInfo("Emergency light panel added to " + count + " light definitions; " + CeilingColours.Count + " ceiling and "
                + WallColours.Count + " wall colours, " + DarkStep.Count + " dark-light colour steps.");
        }

        private static bool HasStart(JsonCondOwner def, string cond)
        {
            if (def == null || def.aStartingConds == null) return false;
            foreach (string c in def.aStartingConds)
                if (c != null && c.StartsWith(cond + "=", StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>
        /// The colours for each family, from the game's own colour steps; the dark twin of each lit
        /// definition (the one with the same power settings, which is what the game switches a
        /// light to and from when its power goes); and, for each dark definition the game itself
        /// switches lights to, a step that makes a dark light that colour.
        /// </summary>
        private static void BuildColours()
        {
            CeilingColours.Clear();
            WallColours.Clear();
            OffOf.Clear();
            OnOf.Clear();
            DarkStep.Clear();
            foreach (KeyValuePair<string, string> kv in AllowFor)
            {
                JsonCondOwner def;
                if (!DataHandler.dictCOs.TryGetValue(kv.Key, out def) || def == null || HasStart(def, "IsOff")) continue;
                string step = kv.Value;
                int at = step.IndexOf("Color", StringComparison.Ordinal);
                string word = at >= 0 ? step.Substring(at + 5, step.Length - at - 5 - "Allow".Length) : "";
                if (word.Length == 0) continue;
                Colour c = new Colour { Word = word, OnDef = kv.Key, Allow = step };
                if (HasStart(def, CeilingCond)) CeilingColours.Add(c);
                else if (HasStart(def, WallCond)) WallColours.Add(c);
            }
            Comparison<Colour> order = delegate (Colour a, Colour b)
            {
                int ia = Array.IndexOf(ColourOrder, a.Word), ib = Array.IndexOf(ColourOrder, b.Word);
                if (ia < 0) ia = ColourOrder.Length;
                if (ib < 0) ib = ColourOrder.Length;
                return ia != ib ? ia.CompareTo(ib) : string.CompareOrdinal(a.Word, b.Word);
            };
            CeilingColours.Sort(order);
            WallColours.Sort(order);

            // Pair lit and dark by their shared power settings.
            Dictionary<string, string> litByPower = new Dictionary<string, string>(), darkByPower = new Dictionary<string, string>();
            foreach (JsonCondOwner def in DataHandler.dictCOs.Values)
            {
                if (!IsPanelDef(def) || string.IsNullOrEmpty(def.jsonPI)) continue;
                Dictionary<string, string> into = HasStart(def, "IsOff") ? darkByPower : litByPower;
                if (into.ContainsKey(def.jsonPI)) into[def.jsonPI] = null;     // not one to one: leave that colour out
                else into[def.jsonPI] = def.strName;
            }
            foreach (KeyValuePair<string, string> kv in litByPower)
            {
                string dark;
                if (kv.Value == null || !darkByPower.TryGetValue(kv.Key, out dark) || dark == null) continue;
                OffOf[kv.Value] = dark;
                OnOf[dark] = kv.Value;
            }

            // Only dark definitions the game itself switches lights into (so the game has the means to make one).
            HashSet<string> targets = new HashSet<string>();
            foreach (JsonInteraction ia in DataHandler.dictInteractions.Values)
                if (ia != null && !string.IsNullOrEmpty(ia.objLootModeSwitch)) targets.Add(ia.objLootModeSwitch);
            foreach (KeyValuePair<string, string> kv in OffOf)
            {
                string allow;
                JsonInteraction src;
                if (!targets.Contains(kv.Value) || !AllowFor.TryGetValue(kv.Key, out allow)) continue;
                if (!DataHandler.dictInteractions.TryGetValue(allow, out src) || src == null) continue;
                // The game's own colour step for that colour, ending in the dark definition instead of the lit one.
                JsonInteraction dark = src.Clone();
                dark.strName = DarkPrefix + kv.Value;
                dark.objLootModeSwitch = kv.Value;
                Add(dark);
                DarkStep[kv.Value] = dark.strName;
            }
        }

        /// <summary>The colours this light can be set to, in a fixed order. Empty if none are known.</summary>
        public static List<Colour> ColoursFor(CondOwner light)
        {
            if (light == null) return new List<Colour>();
            if (light.HasCond(CeilingCond)) return CeilingColours;
            if (light.HasCond(WallCond)) return WallColours;
            return new List<Colour>();
        }

        /// <summary>
        /// The colour the light is set to, as a lit definition: the one it returns to after an
        /// emergency if one is stored, otherwise its own (a dark light's lit twin).
        /// </summary>
        public static string Shown(CondOwner light)
        {
            Dictionary<string, string> map = Map(light);
            string normal;
            if (map != null && map.TryGetValue(NormalKey, out normal) && !string.IsNullOrEmpty(normal)) return normal;
            if (light == null || light.strCODef == null) return null;
            string on;
            return OnOf.TryGetValue(light.strCODef, out on) ? on : light.strCODef;
        }

        /// <summary>
        /// Sets the light's colour. With a colour stored for after an emergency, that is what
        /// changes; the light itself is left alone. Otherwise the light is switched now, by the
        /// game's colour step if lit, or by the mod's matching step if dark. False if nothing was done.
        /// </summary>
        public static bool SetColour(CondOwner light, string onDef)
        {
            Dictionary<string, string> map = Map(light);
            if (map == null || string.IsNullOrEmpty(onDef)) return false;
            string normal;
            if (map.TryGetValue(NormalKey, out normal) && !string.IsNullOrEmpty(normal))
            {
                if (normal == onDef) return false;
                map[NormalKey] = onDef;
                _last = -1.0;
                return true;
            }
            if (light.ship == null || light.strCODef == null || !light.HasCond("IsInstalled")) return false;
            // Busy with anything but its own open panel: leave it.
            Interaction head = light.GetInteractionCurrent();
            if (head != null && head.strName != ActionAllow) return false;
            string def = light.strCODef, step;
            if (light.HasCond("IsOff"))
            {
                string dark;
                if (!OffOf.TryGetValue(onDef, out dark) || dark == def || !DarkStep.TryGetValue(dark, out step)) return false;
            }
            else if (def == onDef || !AllowFor.TryGetValue(onDef, out step)) return false;
            Switch(light, step);
            return true;
        }

        private static bool IsPanelDef(JsonCondOwner def)
        {
            if (def == null || def.strName == null || def.aStartingConds == null) return false;
            string n = def.strName;
            if (!n.EndsWith("Custom", StringComparison.Ordinal) || n.IndexOf("Loose", StringComparison.Ordinal) >= 0) return false;
            bool light = false, installed = false;
            foreach (string c in def.aStartingConds)
            {
                if (c == null) continue;
                if (c.StartsWith(CeilingCond + "=", StringComparison.Ordinal) || c.StartsWith(WallCond + "=", StringComparison.Ordinal)) light = true;
                if (c.StartsWith("IsInstalled=", StringComparison.Ordinal)) installed = true;
            }
            return light && installed;
        }

        // As Quartermaster does: an action added after the game prepared its texts goes through the same step.
        private static readonly MethodInfo Prepare =
            AccessTools.Method(typeof(DataHandler), "PrepareInflectedString", new[] { typeof(object), typeof(string) });

        private static void Add(JsonInteraction mine)
        {
            DataHandler.dictInteractions[mine.strName] = mine;
            try
            {
                if (Prepare == null) return;
                if (!string.IsNullOrEmpty(mine.strDesc)) Prepare.Invoke(null, new object[] { mine, mine.strDesc });
                if (!string.IsNullOrEmpty(mine.strTooltip)) Prepare.Invoke(null, new object[] { mine, mine.strTooltip });
            }
            catch (Exception e)
            {
                Plugin.Once("Preparing the light panel action's text failed", e);
            }
        }

        public static Dictionary<string, string> Map(CondOwner light)
        {
            Dictionary<string, string> map;
            if (light == null || light.mapGUIPropMaps == null || !light.mapGUIPropMaps.TryGetValue(MapKey, out map)) return null;
            return map;
        }

        public static void Register(CondOwner light)
        {
            if (light != null && !string.IsNullOrEmpty(light.strID)) Lights.Add(light.strID);
        }

        /// <summary>What a thing can say as a light's emergency source, or null if it cannot be one: any pump's source, or a Signal Box.</summary>
        public static string[] Offered(CondOwner src)
        {
            return src == null ? null : OfferedBy(src.HasCond);
        }

        /// <summary>The same, from the thing's conditions: has(name) is true if it has that one.</summary>
        public static string[] OfferedBy(Func<string, bool> has)
        {
            string[] offered = Sig.OfferedBy(has);
            if (offered != null) return offered;
            return has("IsElectricalBox") ? Sig.Box : null;
        }

        /// <summary>What a newly wired source listens for until the player moves the switch: the alarming one.</summary>
        public static string Default(string[] offered)
        {
            if (offered == null || offered.Length == 0) return null;
            foreach (string id in Alarming)
                if (Sig.Has(offered, id)) return id;
            return offered[0];
        }

        /// <summary>What the light listens for: the stored pick if the source offers it, otherwise the default.</summary>
        public static string InForce(string[] offered, string stored)
        {
            return Sig.Has(offered, stored) ? stored : Default(offered);
        }

        /// <summary>
        /// The same, from the light's settings. A light wired before 0.9.0 has a Signal Box and no
        /// pick, which reads as the box's signal being on: what such a light always listened for.
        /// </summary>
        public static string Saying(Dictionary<string, string> map, string[] offered)
        {
            string stored = null;
            if (map != null) map.TryGetValue(PickKey, out stored);
            return InForce(offered, stored);
        }

        /// <summary>Puts a source in the light's settings. A different source from before starts on its default reading.</summary>
        public static void Rewire(Dictionary<string, string> map, string srcId)
        {
            if (map == null || string.IsNullOrEmpty(srcId)) return;
            string was;
            map.TryGetValue(BoxKey, out was);
            map[BoxKey] = srcId;
            if (was != srcId) map.Remove(PickKey);
        }

        /// <summary>Takes the source out of the light's settings. Its colour to go back to stays, so a red light is put right.</summary>
        public static void Unwire(Dictionary<string, string> map)
        {
            if (map == null) return;
            map.Remove(BoxKey);
            map.Remove(PickKey);
        }

        /// <summary>
        /// The light's emergency source, on its own ship, what it can say and which of those the
        /// light listens for. False if none is picked, or the one picked is gone or is no longer a source.
        /// </summary>
        public static bool Source(CondOwner light, out CondOwner src, out string[] offered, out string saying)
        {
            src = null;
            offered = null;
            saying = null;
            Dictionary<string, string> map = Map(light);
            string id;
            if (map == null || light.ship == null || !map.TryGetValue(BoxKey, out id) || string.IsNullOrEmpty(id)) return false;
            src = light.ship.GetCOByID(id);
            offered = Offered(src);
            if (src == null || src == light || offered == null) { src = null; offered = null; return false; }
            saying = Saying(map, offered);
            return true;
        }

        /// <summary>True while the light's source is saying what the light listens for.</summary>
        public static bool Alarmed(CondOwner light)
        {
            CondOwner src;
            string[] offered;
            string saying;
            return Source(light, out src, out offered, out saying) && Sig.Is(src, saying, light);
        }

        /// <summary>
        /// A box's signal is on when it would be powering its outputs: it has power, its gate is
        /// passing (no IsSignalOff) and its main switch is on (no IsOverrideOff). Those are the
        /// conditions the box's own wiring keeps in step with its gate and its switch.
        /// </summary>
        public static bool BoxOn(CondOwner box)
        {
            return box != null && !box.bDestroyed && box.HasCond("IsElectricalBox") && box.HasCond("IsInstalled")
                && box.HasCond("IsPowered") && !box.HasCond("IsSignalOff") && !box.HasCond("IsOverrideOff");
        }

        /// <summary>
        /// Takes a source as the light's emergency input. A different source from before starts on its
        /// default reading. False if it is not a source on the light's ship (or is a box not installed).
        /// </summary>
        public static bool Pick(CondOwner light, CondOwner src)
        {
            Dictionary<string, string> map = Map(light);
            if (map == null || src == null || src == light || light.ship == null || src.ship != light.ship || Offered(src) == null) return false;
            if (src.HasCond("IsElectricalBox") && !src.HasCond("IsInstalled")) return false;
            Rewire(map, src.strID);
            Register(light);
            _last = -1.0;
            return true;
        }

        /// <summary>Sets what the light listens for, one of the things its source can say.</summary>
        public static void Say(CondOwner light, string id)
        {
            Dictionary<string, string> map = Map(light);
            if (map == null || string.IsNullOrEmpty(id)) return;
            map[PickKey] = id;
            Register(light);
            _last = -1.0;
        }

        /// <summary>Clears the input. A light still red from an emergency goes back to its colour on the next tick.</summary>
        public static void Clear(CondOwner light)
        {
            Dictionary<string, string> map = Map(light);
            if (map == null) return;
            Unwire(map);
            Register(light);
            _last = -1.0;
        }

        /// <summary>Gives a light this emergency input: the source, and what it must say. Nothing else in its settings is touched.</summary>
        public static void GiveInput(Dictionary<string, string> to, string srcId, string saying)
        {
            if (to == null || string.IsNullOrEmpty(srcId) || string.IsNullOrEmpty(saying)) return;
            to[BoxKey] = srcId;
            to[PickKey] = saying;
        }

        /// <summary>A light on the ship, as APPLY TO ROOM and APPLY TO SHIP see it.</summary>
        public struct Spot
        {
            public string Id;
            /// <summary>Its compartment, or null.</summary>
            public object Room;
            public bool Installed;
            /// <summary>A light that can be set to a colour, with wiring settings to hold an input.</summary>
            public bool ColourLight;
        }

        /// <summary>
        /// The lights an APPLY gives this light's input to: every other installed colour light in the
        /// list, or only those in the same compartment. A light in no compartment has none to share.
        /// </summary>
        public static List<string> Targets(string self, object room, bool wholeShip, IEnumerable<Spot> lights)
        {
            List<string> ids = new List<string>();
            if (lights == null) return ids;
            foreach (Spot s in lights)
            {
                if (!s.ColourLight || !s.Installed || string.IsNullOrEmpty(s.Id) || s.Id == self || ids.Contains(s.Id)) continue;
                if (!wholeShip && (room == null || !ReferenceEquals(s.Room, room))) continue;
                ids.Add(s.Id);
            }
            return ids;
        }

        /// <summary>The compartment a light is in: the room on its own tile.</summary>
        public static Room RoomOf(CondOwner co)
        {
            if (co == null || co.ship == null || co.tf == null) return null;
            Room room = co.ship.GetRoomAtWorldCoords1(co.tf.position, false);
            return room != null && !room.Void ? room : null;
        }

        /// <summary>
        /// Gives this light's emergency input (its source, and what the source must say) to every
        /// other colour light in its compartment, or on its ship. Their colours and power are left
        /// as they are. Returns how many lights were set: none if this light has no source to give.
        /// </summary>
        /// <summary>The crew log's line after APPLY INPUT TO ROOM or SHIP set this many other lights.</summary>
        public static string Reported(int set, bool wholeShip)
        {
            if (set <= 0) return wholeShip ? "No other colour lights on this ship to set." : "No other colour lights in this room to set.";
            return "Emergency input set on " + set.ToString(CultureInfo.InvariantCulture) + (set == 1 ? " other light" : " other lights")
                + (wholeShip ? " on this ship." : " in this room.");
        }

        public static int Apply(CondOwner light, bool wholeShip)
        {
            CondOwner src;
            string[] offered;
            string saying;
            if (!Source(light, out src, out offered, out saying)) return 0;
            Ship ship = light.ship;
            List<Spot> spots = new List<Spot>();
            Dictionary<string, CondOwner> byId = new Dictionary<string, CondOwner>();
            foreach (CondOwner co in ship.GetICOs1(ColourLights, false, false, true))
            {
                if (co == null || co.bDestroyed || string.IsNullOrEmpty(co.strID) || byId.ContainsKey(co.strID)) continue;
                byId[co.strID] = co;
                spots.Add(new Spot
                {
                    Id = co.strID,
                    Room = wholeShip ? null : RoomOf(co),
                    Installed = co.HasCond("IsInstalled"),
                    ColourLight = Map(co) != null && (co.HasCond(CeilingCond) || co.HasCond(WallCond)),
                });
            }
            int set = 0;
            foreach (string id in Targets(light.strID, wholeShip ? null : RoomOf(light), wholeShip, spots))
            {
                CondOwner other = byId[id];
                GiveInput(Map(other), src.strID, saying);
                Register(other);
                set++;
            }
            _last = -1.0;
            return set;
        }

        /// <summary>About once a second of game time, every light with a pick or a colour to restore.</summary>
        public static void Tick()
        {
            if (Lights.Count == 0 || Plugin.EmgyPanel == null || !Plugin.EmgyPanel.Value) return;
            double now = StarSystem.fEpoch;
            if (_last >= 0.0 && now >= _last && now - _last < 1.0) return;
            _last = now;
            Scratch.Clear();
            Scratch.AddRange(Lights);
            for (int i = 0; i < Scratch.Count; i++)
            {
                bool keep = true;
                try { keep = Step(Scratch[i]); }
                catch (Exception e) { Plugin.Once("Switching an emergency light failed", e); }
                if (!keep) Lights.Remove(Scratch[i]);
            }
        }

        /// <summary>One light. False when there is nothing more to do for it (the light is gone, or has neither pick nor colour to restore).</summary>
        private static bool Step(string id)
        {
            CondOwner light;
            if (DataHandler.mapCOs == null || !DataHandler.mapCOs.TryGetValue(id, out light) || light == null || light.bDestroyed) return false;
            Dictionary<string, string> map = Map(light);
            if (map == null) return false;
            string srcId, normal;
            map.TryGetValue(BoxKey, out srcId);
            map.TryGetValue(NormalKey, out normal);
            if (string.IsNullOrEmpty(srcId) && string.IsNullOrEmpty(normal)) return false;

            // Wait for a ship that is loaded and a light whose wiring has started.
            Ship ship = light.ship;
            if (ship == null || ship.LoadState < Ship.Loaded.Edit) return true;
            Electrical elec = light.Electrical;
            if (elec != null && elec.isInitialising) return true;
            string red = light.HasCond(CeilingCond) ? _redCeiling : light.HasCond(WallCond) ? _redWall : null;
            if (red == null || string.IsNullOrEmpty(light.strCODef)) return true;
            // A dark light stays dark; it turns red, or back, once it is lit again.
            if (!light.HasCond("IsInstalled") || light.HasCond("IsOff") || !light.HasCond("IsPowered")) return true;
            // Busy (its panel is open, or a colour change is already under way): next time.
            if (light.GetInteractionCurrent() != null) return true;

            string def = light.strCODef;
            if (Alarmed(light))
            {
                if (def == red) return true;
                if (!AllowFor.ContainsKey(def)) return true;        // a colour that could not be put back: leave it
                map[NormalKey] = def;
                Switch(light, AllowFor[red]);
            }
            else if (!string.IsNullOrEmpty(normal))
            {
                string allow;
                // Changed by hand since (or never went red): just forget the colour.
                if (def != red || normal == red || !AllowFor.TryGetValue(normal, out allow)) map.Remove(NormalKey);
                else Switch(light, allow);
            }
            return true;
        }

        /// <summary>Runs the game's own colour step on the light, as its power switch runs its on and off steps.</summary>
        private static void Switch(CondOwner light, string allow)
        {
            Interaction ia = DataHandler.GetInteraction(allow);
            if (ia != null) light.QueueInteraction(light, ia, true);
        }
    }

    /// <summary>The panel and its menu entry are added once the game has its data, before a save is read.</summary>
    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    internal static class EmgySetup
    {
        private static void Postfix()
        {
            try { Emgy.Setup(); }
            catch (Exception e) { Plugin.Once("Setting up the emergency light panel failed", e); }
        }
    }

    /// <summary>A light loaded from a save with a pick (or a colour to restore) is picked up as soon as its wiring is read.</summary>
    [HarmonyPatch(typeof(Electrical), "InitGPMValues")]
    internal static class LightLoaded
    {
        private static void Postfix(Electrical __instance)
        {
            try
            {
                if (__instance == null || __instance.coSelf == null) return;
                Dictionary<string, string> map = Emgy.Map(__instance.coSelf);
                if (map != null && (map.ContainsKey(Emgy.BoxKey) || map.ContainsKey(Emgy.NormalKey))) Emgy.Register(__instance.coSelf);
            }
            catch (Exception e)
            {
                Plugin.Once("Picking up an emergency light failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GUIOnOff), "Init")]
    internal static class LightPanelOpened
    {
        private static void Postfix(GUIOnOff __instance)
        {
            try
            {
                if (__instance == null || __instance.strCOKey != Emgy.PanelKey) return;
                LightPanel panel = __instance.GetComponentInChildren<LightPanel>(true);
                if (panel == null) panel = LightPanel.Build(__instance);
                if (panel != null) panel.Show(__instance);
            }
            catch (Exception e)
            {
                Plugin.Once("Could not build the light's panel", e);
            }
        }
    }

    /// <summary>A source picked while wiring the emergency input goes to the light.</summary>
    [HarmonyPatch(typeof(GUIData), "SetInput")]
    internal static class LightWired
    {
        private static bool Prefix(GUIData __instance, CondOwner co)
        {
            if (LightPanel.Wiring == null || LightPanel.Wiring != __instance) return true;
            LightPanel.Wiring = null;
            try
            {
                // The picker hands back nothing when the player clicks empty space: the game's own
                // way to unwire an input. A light showing emergency red then goes back to its colour.
                if (co == null) { Emgy.Clear(__instance.COSelf); TuningPlate.Click(); }
                else if (Emgy.Pick(__instance.COSelf, co)) TuningPlate.Click();
                LightPanel panel = __instance.GetComponentInChildren<LightPanel>(true);
                if (panel != null) panel.Show(__instance);
            }
            catch (Exception e)
            {
                Plugin.Once("Wiring a light's emergency input failed", e);
            }
            return false;
        }
    }

    /// <summary>
    /// Pictures borrowed from the game's own panels, found once: the nav station's warning lamps (red
    /// and white, each lit and unlit), its push button and the game's toggle switch. Each is null if
    /// the game has moved it, and the light panel then draws a plainer part of its own.
    /// </summary>
    internal static class PanelArt
    {
        private const string Warnings = "GUIShip/GUIOrbitDraw/NavModWarnings";
        public static Sprite RedOff, RedOn, WhiteOff, WhiteOn, SwitchOff, SwitchOn, ButtonFace;
        public static Color ButtonColour = Color.white, ButtonText = new Color(0.745f, 0.745f, 0.745f, 1f);
        /// <summary>The lettering on the nav station's CLEAR button, cloned for the light panel's buttons; null if not found.</summary>
        public static TMP_Text ButtonLabel;
        public static Image.Type ButtonType = Image.Type.Sliced;
        public static Selectable.Transition ButtonTransition = Selectable.Transition.ColorTint;
        public static SpriteState ButtonStates;
        public static ColorBlock ButtonColours = ColorBlock.defaultColorBlock;
        private static bool _tried;

        public static void Load()
        {
            if (_tried) return;
            _tried = true;
            try
            {
                GameObject warn = Resources.Load<GameObject>(Warnings);
                Lamp(warn, "Container/bmpEngageProx", out RedOff, out RedOn);
                Lamp(warn, "Container/bmpEngageDock", out WhiteOff, out WhiteOn);
                if (RedOn == null) Lamp(Resources.Load<GameObject>("GUIShip/GUIDockSys"), "bmpClamp", out RedOff, out RedOn);
                if (WhiteOn == null) Lamp(Resources.Load<GameObject>("GUIShip/GUIReactor"), "pnlLamps/bmpAlignLbl", out WhiteOff, out WhiteOn);
                Toggle(Resources.Load<GameObject>("GUIShip/GUIToggleSwitch"), "", out SwitchOff, out SwitchOn);
                if (SwitchOn == null) Toggle(warn, "Container/chkProxMute", out SwitchOff, out SwitchOn);

                Transform b = warn != null ? warn.transform.Find("Container/btnProxClear") : null;
                Image face = b != null ? b.GetComponent<Image>() : null;
                Button button = b != null ? b.GetComponent<Button>() : null;
                if (face != null && face.sprite != null)
                {
                    ButtonFace = face.sprite;
                    ButtonType = face.type;
                    ButtonColour = face.color;
                    if (button != null)
                    {
                        ButtonTransition = button.transition;
                        ButtonStates = button.spriteState;
                        ButtonColours = button.colors;
                    }
                    Transform txt = b.Find("txt");
                    TMP_Text t = txt != null ? txt.GetComponent<TMP_Text>() : null;
                    if (t != null) { ButtonText = t.color; ButtonLabel = t; }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Could not borrow panel art for the light panel: " + e.Message);
            }
            List<string> missing = new List<string>();
            if (RedOn == null) missing.Add("red warning lamp");
            if (WhiteOn == null) missing.Add("white warning lamp");
            if (SwitchOn == null) missing.Add("toggle switch");
            if (ButtonFace == null) missing.Add("push button");
            if (missing.Count > 0) Plugin.Log.LogWarning("Light panel: the game's " + string.Join(", ", missing.ToArray()) + " not found; drawing plainer parts instead.");
        }

        private static Transform At(GameObject prefab, string path)
        {
            if (prefab == null) return null;
            return path.Length == 0 ? prefab.transform : prefab.transform.Find(path);
        }

        /// <summary>A lamp's unlit and lit pictures, told apart by name as the game names them (…Off, …On).</summary>
        private static void Lamp(GameObject prefab, string path, out Sprite off, out Sprite on)
        {
            off = on = null;
            Transform t = At(prefab, path);
            GUILamp lamp = t != null ? t.GetComponent<GUILamp>() : null;
            if (lamp == null || lamp.aSprites == null) return;
            foreach (Sprite s in lamp.aSprites)
            {
                if (s == null) continue;
                if (s.name.EndsWith("Off", StringComparison.Ordinal)) off = s;
                else if (s.name.EndsWith("On", StringComparison.Ordinal)) on = s;
            }
            if (off == null || on == null) off = on = null;
        }

        /// <summary>A toggle switch's two pictures: its own (thrown down) and the one it swaps to when on.</summary>
        private static void Toggle(GameObject prefab, string path, out Sprite off, out Sprite on)
        {
            off = on = null;
            Transform t = At(prefab, path);
            GUIToggleSwap swap = t != null ? t.GetComponent<GUIToggleSwap>() : null;
            Transform bg = t != null ? t.Find("Background") : null;
            Image img = bg != null ? bg.GetComponent<Image>() : null;
            if (swap == null || swap.selectedSprite == null || img == null || img.sprite == null) return;
            off = img.sprite;
            on = swap.selectedSprite;
        }
    }

    /// <summary>
    /// A slide switch with click stops: press or drag along it and the handle follows to the nearest
    /// stop; the pick is made when the mouse is let go. Only the left button works it.
    /// </summary>
    public class DetentSlider : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public int Count;
        /// <summary>Called as the handle moves, and with the stop where it was let go.</summary>
        public Action<int> OnMove, OnPick;
        private int _held = -1;

        public bool Held { get { return _held >= 0; } }

        private int At(PointerEventData e)
        {
            RectTransform rt = (RectTransform)transform;
            Vector2 local;
            if (Count <= 0 || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out local)) return -1;
            Rect r = rt.rect;
            if (r.width <= 0f) return -1;
            return Mathf.Clamp(Mathf.FloorToInt((local.x - r.xMin) / r.width * Count), 0, Count - 1);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            e.Use();
            _held = At(e);
            if (_held >= 0 && OnMove != null) OnMove(_held);
        }

        public void OnDrag(PointerEventData e)
        {
            if (_held < 0) return;
            int at = At(e);
            if (at < 0 || at == _held) return;
            _held = at;
            if (OnMove != null) OnMove(at);
        }

        public void OnPointerUp(PointerEventData e)
        {
            int at = _held;
            _held = -1;
            if (at >= 0 && OnPick != null) OnPick(at);
        }

        private void OnDisable() { _held = -1; }
    }

    /// <summary>
    /// The light's panel: the game's small on/off panel with its knob taken off, laid out as a control
    /// panel from the game's own parts (the nav station's warning lamps and push buttons, the game's
    /// toggle switch, the throttle's handle). Front, top to bottom: the EMERGENCY lamp, the POWER switch,
    /// the COLOUR slide switch with a lamp per colour. Behind the screws, as on a pump's panel (the
    /// wiring view): the game's own input button for the emergency source. Once a source is wired, the
    /// pump's SOURCE plate stands beside the panel, naming the source and picking what it must say (it
    /// stands for walking over to the source and reading it), on a second plate with APPLY INPUT TO
    /// ROOM and SHIP (standing for walking round wiring each light the same way). Neither is part of
    /// the light.
    /// </summary>
    public class LightPanel : MonoBehaviour
    {
        /// <summary>The light panel that asked for the wiring picker, until the pick is made or abandoned.</summary>
        internal static GUIData Wiring;

        private static readonly string[] StockKnob = { "lblKnob", "bmpKnobBase", "lblOff", "knob", "lblOn" };
        private static readonly string[] Screws = { "btnScrew01", "btnScrew02", "btnScrew03", "btnScrew04" };
        private static readonly Color Red = new Color(0.96f, 0.22f, 0.12f), Green = new Color(0.30f, 0.92f, 0.16f);
        private static readonly Color Bright = new Color(0.85f, 0.85f, 0.85f, 1f);
        /// <summary>Lettering printed on a lamp's glass, as on the game's warning lamps.</summary>
        private static readonly Color OnGlass = new Color(0f, 0f, 0f, 0.53f);
        private const float ColourLeft = 0.07f, ColourRight = 0.93f;

        private GUIData _gui;
        private GUIOnOff _host;
        private SourcePlate _plate;
        private TMP_Text _labelSrc;
        private Color _grey;
        private RectTransform _front;
        private GameObject _inside;
        private Image _emgy, _power, _portrait;
        private Sprite _emgyOn, _emgyOff, _powerOn, _powerOff;
        private string _portraitFor;
        private float _next;
        // The colour switch: a stop per colour, with a lamp above it and its name below.
        private List<Emgy.Colour> _colours;
        private RectTransform _colourHandle;
        private DetentSlider _slider;
        private readonly List<Image> _colourLamps = new List<Image>();
        private readonly List<TMP_Text> _colourNames = new List<TMP_Text>();
        private readonly List<Sprite> _colourOn = new List<Sprite>(), _colourOff = new List<Sprite>();
        private int _colourShown = -2, _colourWanted = -1;
        private float _wantedUntil;

        private static Color Tint(string word)
        {
            switch (word)
            {
                case "Blue": return new Color(0.25f, 0.55f, 1.00f);
                case "Orange": return new Color(1.00f, 0.55f, 0.10f);
                case "Red": return new Color(0.96f, 0.22f, 0.12f);
                case "Purple": return new Color(0.70f, 0.30f, 1.00f);
                case "Green": return new Color(0.30f, 0.92f, 0.16f);
                default: return new Color(0.92f, 0.93f, 0.95f);
            }
        }

        /// <summary>A colour's name as stamped under its stop.</summary>
        private static string Stamp(string word)
        {
            switch (word)
            {
                case "Blue": return "BLU";
                case "Orange": return "ORG";
                case "Red": return "RED";
                case "Purple": return "PUR";
                case "Green": return "GRN";
                case "White": return "WHT";
                default: return string.IsNullOrEmpty(word) ? "?" : word.Substring(0, Math.Min(3, word.Length)).ToUpperInvariant();
            }
        }

        public static LightPanel Build(GUIOnOff gui)
        {
            RectTransform root = gui.transform as RectTransform;
            Transform lblT = gui.transform.Find("lblKnob");
            TMP_Text lblSrc = lblT != null ? lblT.GetComponent<TMP_Text>() : null;
            Transform insideT = gui.tfPanelIn != null ? gui.tfPanelIn.parent : null;
            if (root == null || lblSrc == null || insideT == null)
            {
                Plugin.Log.LogWarning("Light panel art not found; the game's layout may have changed.");
                return null;
            }
            PanelArt.Load();
            RectTransform rt = TuningPlate.Fill(TuningPlate.NewRect("pnlLight", root), 0f, 0f, 1f, 1f);
            // Beneath the panel's inside, so that opening the screws covers the front as on any panel.
            rt.SetSiblingIndex(insideT.GetSiblingIndex());
            LightPanel panel = rt.gameObject.AddComponent<LightPanel>();
            panel._host = gui;
            panel._labelSrc = lblSrc;
            panel._grey = lblSrc.color;
            panel._inside = insideT.gameObject;

            // The panel's own knob and its legends go: the light's switches take their place.
            foreach (string n in StockKnob)
            {
                Transform t = gui.transform.Find(n);
                if (t != null) t.gameObject.SetActive(false);
            }
            // The title moves up between the top screws to make room.
            if (gui.lblTitle != null) TuningPlate.Fill(gui.lblTitle.rectTransform, 0.137f, 0.885f, 0.863f, 0.965f);

            panel._front = TuningPlate.Fill(TuningPlate.NewRect("front", rt), 0f, 0f, 1f, 1f);
            panel.BuildFront();
            panel.BuildInside(gui, insideT);
            return panel;
        }

        private TMP_Text Legend(RectTransform parent, string name, string text, float x0, float y0, float x1, float y1, TextAlignmentOptions align, float size, Color colour)
        {
            return Plates.Legend(_labelSrc, parent, name, text, x0, y0, x1, y1, align, size, colour);
        }

        private void BuildFront()
        {
            RectTransform f = _front;
            // EMERGENCY: one of the nav station's warning lamps, lettered on its glass.
            bool stockLamp = PanelArt.RedOn != null;
            _emgyOn = stockLamp ? PanelArt.RedOn : TuningPlate.LedSprite(Red, true);
            _emgyOff = stockLamp ? PanelArt.RedOff : TuningPlate.LedSprite(Red, false);
            if (stockLamp)
            {
                RectTransform lamp = TuningPlate.Fill(TuningPlate.NewRect("lampEmergency", f), 0.20f, 0.748f, 0.80f, 0.860f);
                _emgy = TuningPlate.AddImage(lamp, _emgyOff, Color.white);
                Legend(lamp, "lbl", "EMERGENCY", 0.06f, 0.15f, 0.94f, 0.85f, TextAlignmentOptions.Center, 12f, OnGlass);
            }
            else
            {
                Legend(f, "lblEmergency", "EMERGENCY", 0.07f, 0.765f, 0.64f, 0.845f, TextAlignmentOptions.Left, 14f, _grey);
                RectTransform lamp = TuningPlate.Fill(TuningPlate.NewRect("lampEmergency", f), 0.66f, 0.748f, 0.92f, 0.860f);
                _emgy = TuningPlate.AddImage(lamp, _emgyOff, Color.white);
                _emgy.preserveAspect = true;
            }
            Legend(f, "lblEmergencyNote", "LIGHT SHOWS RED WHILE SIGNAL IS ON", 0.05f, 0.703f, 0.95f, 0.735f, TextAlignmentOptions.Center, 9f, _grey);
            Plates.Groove(f, 0.672f, 0.06f, 0.94f, 1.5f);

            // POWER: the game's toggle switch, thrown up for on.
            Legend(f, "lblPower", "POWER", 0.07f, 0.555f, 0.34f, 0.605f, TextAlignmentOptions.Left, 12f, _grey);
            bool stockSwitch = PanelArt.SwitchOn != null;
            _powerOn = stockSwitch ? PanelArt.SwitchOn : TuningPlate.LedSprite(Green, true);
            _powerOff = stockSwitch ? PanelArt.SwitchOff : TuningPlate.LedSprite(Green, false);
            RectTransform sw = TuningPlate.Fill(TuningPlate.NewRect("swPower", f), 0.37f, 0.515f, 0.57f, 0.645f);
            _power = TuningPlate.AddImage(sw, _powerOff, Color.white);
            _power.preserveAspect = true;
            Legend(f, "lblPowerOn", "ON", 0.60f, 0.585f, 0.82f, 0.620f, TextAlignmentOptions.Left, 10f, _grey);
            Legend(f, "lblPowerOff", "OFF", 0.60f, 0.540f, 0.82f, 0.575f, TextAlignmentOptions.Left, 10f, _grey);
            RectTransform hit = TuningPlate.Fill(TuningPlate.NewRect("hitPower", f), 0.35f, 0.515f, 0.82f, 0.645f);
            TuningPlate.AddImage(hit, null, new Color(0f, 0f, 0f, 0f)).raycastTarget = true;
            hit.gameObject.AddComponent<ClickTarget>().OnClick = delegate { TogglePower(); };
            Plates.Groove(f, 0.480f, 0.06f, 0.94f, 1.5f);

            Legend(f, "lblColour", "COLOUR", 0.07f, 0.410f, 0.50f, 0.452f, TextAlignmentOptions.Left, 12f, _grey);
        }

        /// <summary>The colour switch is made once the light is known, since ceiling and wall lights may offer different colours.</summary>
        private void BuildColours(CondOwner light)
        {
            if (_colours != null || light == null) return;
            List<Emgy.Colour> colours = Emgy.ColoursFor(light);
            if (colours.Count == 0) return;
            _colours = new List<Emgy.Colour>(colours);
            int n = _colours.Count;
            float step = (ColourRight - ColourLeft) / n;
            RectTransform f = _front;

            // A slot across the plate with a stop per colour, and the throttle's handle in it.
            RectTransform well = TuningPlate.Fill(TuningPlate.NewRect("wellColour", f), ColourLeft, 0.195f, ColourRight, 0.290f);
            TuningPlate.AddImage(well, TuningPlate.WellSprite(), Color.white).type = Image.Type.Sliced;
            TuningPlate.AddImage(TuningPlate.Fill(TuningPlate.NewRect("track", well), 0.035f, 0.44f, 0.965f, 0.56f), null, new Color(0f, 0f, 0f, 1f));
            bool stockLamp = PanelArt.WhiteOn != null;
            for (int i = 0; i < n; i++)
            {
                float c = ColourLeft + step * (i + 0.5f), stop = (i + 0.5f) / n;
                RectTransform tick = TuningPlate.NewRect("tick" + i, well);
                tick.anchorMin = new Vector2(stop, 0.15f);
                tick.anchorMax = new Vector2(stop, 0.30f);
                tick.sizeDelta = new Vector2(2f, 0f);
                TuningPlate.AddImage(tick, null, new Color(0.60f, 0.60f, 0.61f, 1f));

                // Above the stop, a warning lamp's white glass in that colour; lit for the colour picked.
                Color tint = Tint(_colours[i].Word);
                _colourOn.Add(stockLamp ? PanelArt.WhiteOn : TuningPlate.LedSprite(tint, true));
                _colourOff.Add(stockLamp ? PanelArt.WhiteOff : TuningPlate.LedSprite(tint, false));
                RectTransform lamp = TuningPlate.Fill(TuningPlate.NewRect("lampColour" + i, f), c - 0.060f, 0.318f, c + 0.060f, 0.385f);
                Image li = TuningPlate.AddImage(lamp, _colourOff[i], stockLamp ? tint : Color.white);
                li.preserveAspect = !stockLamp;
                _colourLamps.Add(li);
                _colourNames.Add(Legend(f, "lblColour" + i, Stamp(_colours[i].Word), c - step * 0.5f, 0.130f, c + step * 0.5f, 0.172f, TextAlignmentOptions.Center, 10f, _grey));
            }
            Sprite bar = TuningPlate.ThrottleHandleSprite();
            _colourHandle = TuningPlate.NewRect("handle", well);
            TuningPlate.AddImage(_colourHandle, bar, bar != null ? Color.white : new Color(0.02f, 0.02f, 0.02f, 1f));

            // The lamps, the slot and the names all work the switch: press or drag, let go to pick.
            RectTransform hit = TuningPlate.Fill(TuningPlate.NewRect("hitColour", f), ColourLeft, 0.125f, ColourRight, 0.390f);
            TuningPlate.AddImage(hit, null, new Color(0f, 0f, 0f, 0f)).raycastTarget = true;
            _slider = hit.gameObject.AddComponent<DetentSlider>();
            _slider.Count = n;
            _slider.OnMove = PlaceColour;
            _slider.OnPick = PickColour;
            _colourShown = -2;
        }

        private void BuildInside(GUIOnOff gui, Transform insideT)
        {
            // The screws open the panel and Done closes it, as on a pump's panel. (The game's on/off
            // panel has both, but only the pump's and the meter's code connect them.)
            foreach (string n in Screws)
            {
                Transform t = gui.transform.Find(n);
                Button b = t != null ? t.GetComponent<Button>() : null;
                if (b != null) b.onClick.AddListener(OpenInside);
            }
            Transform doneT = insideT.Find("btnDone");
            Button done = doneT != null ? doneT.GetComponent<Button>() : null;
            if (done != null) done.onClick.AddListener(CloseInside);

            // The game's own input button, made as the pump's panel makes it.
            GameObject screwSrc = Resources.Load<GameObject>("GUIShip/GUIInputScrew");
            if (screwSrc != null && gui.tfPanelIn != null)
            {
                GameObject go = Instantiate(screwSrc, gui.tfPanelIn);
                Text lbl = go.GetComponentInChildren<Text>(true);
                if (lbl != null) lbl.text = "Emergency input";
                Button btn = go.GetComponentInChildren<Button>(true);
                if (btn != null) btn.onClick.AddListener(Wire);
                Transform bmp = go.transform.Find("bmp");
                _portrait = bmp != null ? bmp.GetComponent<Image>() : null;
                if (_portrait != null) _portrait.transform.Rotate(Vector3.forward, 90f);
            }
            else Plugin.Log.LogWarning("Light panel: the game's input button was not found; the emergency input cannot be wired.");
        }

        /// <summary>
        /// The plate under the SOURCE plate: APPLY INPUT TO, in the SOURCE plate's lettering, over the ROOM and SHIP
        /// buttons. What they did is said in the crew's message log.
        /// </summary>
        private void BuildCopy(RectTransform plate)
        {
            if (plate == null || _host == null || _host.lblTitle == null) return;
            Plates.Legend(_host.lblTitle, plate, "lblApplyTo", "APPLY INPUT TO", 0.14f, 0.70f, 0.86f, 0.90f, TextAlignmentOptions.Left, 12f, _host.lblTitle.color);
            // The buttons are 0.34 of the panel's width (0.358 of this plate's) and 0.137 of its height (0.571 of this plate's).
            MakeApply(plate, "ROOM", 0.120f, 0.100f, 0.478f, 0.671f, false);
            MakeApply(plate, "SHIP", 0.522f, 0.100f, 0.880f, 0.671f, true);
        }

        /// <summary>
        /// One APPLY button: the nav station's push button with ROOM or SHIP on its cap, lettered and placed as the game
        /// letters CLEAR on it. As tall as the nav station's (0.3 of its 0.2-high warnings box: 0.137 of the light's
        /// panel), and a little wider (just under the picture's two 41-unit borders, so the cap stays one rounded face)
        /// so that ROOM sits inside the cap with room to spare.
        /// </summary>
        private void MakeApply(RectTransform plate, string where, float x0, float y0, float x1, float y1, bool ship)
        {
            RectTransform rt = TuningPlate.Fill(TuningPlate.NewRect("btnApply" + where, plate), x0, y0, x1, y1);
            bool stock = PanelArt.ButtonFace != null;
            Image face = TuningPlate.AddImage(rt, stock ? PanelArt.ButtonFace : TuningPlate.WellSprite(), stock ? PanelArt.ButtonColour : Color.white);
            face.type = stock ? PanelArt.ButtonType : Image.Type.Sliced;
            face.raycastTarget = true;
            Button b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = face;
            if (stock)
            {
                b.transition = PanelArt.ButtonTransition;
                b.spriteState = PanelArt.ButtonStates;
                b.colors = PanelArt.ButtonColours;
            }
            b.onClick.AddListener(delegate { Apply(ship); });
            Color ink = stock ? PanelArt.ButtonText : Color.white;
            Plates.Legend(stock && PanelArt.ButtonLabel != null ? PanelArt.ButtonLabel : _labelSrc, rt, "lblWhere", where,
                0.147f, 0.181f, 0.822f, 0.808f, TextAlignmentOptions.Center, 11.7f, ink);
        }

        private void OpenInside()
        {
            if (_inside != null) _inside.SetActive(true);
            if (_front != null) _front.gameObject.SetActive(false);
        }

        private void CloseInside()
        {
            if (_inside != null) _inside.SetActive(false);
            if (_front != null) _front.gameObject.SetActive(true);
            _next = 0f;
        }

        private void Wire()
        {
            try
            {
                // Always the game's picker. As for any input there, clicking empty space unwires
                // (the picker hands back nothing), and right-click leaves things as they were.
                if (_gui == null || _gui.COSelf == null || CrewSim.objInstance == null) return;
                Wiring = _gui;
                CrewSim.bJustClickedInput = true;
                CrewSim.objInstance.ShowInputSelector(Emgy.Sources, _gui);
            }
            catch (Exception e)
            {
                Plugin.Once("The light panel's emergency input button failed", e);
            }
        }

        private void Apply(bool ship)
        {
            CondOwner light = _gui != null ? _gui.COSelf : null;
            if (light == null) return;
            int set = Emgy.Apply(light, ship);
            TuningPlate.Click();
            // Said in the crew's message log, where the game itself reports autosaves.
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew != null) crew.LogMessage(Emgy.Reported(set, ship), "Neutral", "Game");
        }

        /// <summary>
        /// The light's own on/off, set exactly as the game's on/off knob for this panel sets it
        /// (IsOverrideOff for off, IsOverrideOn for on). The game's power code does the rest:
        /// off shuts the light down and swaps it dark, on lets it draw power and light again.
        /// </summary>
        private void TogglePower()
        {
            CondOwner light = _gui != null ? _gui.COSelf : null;
            if (light == null || light.bDestroyed) return;
            bool on = !light.HasCond("IsOverrideOff");
            light.AddCondAmount("IsOverrideOff", 0.0 - light.GetCondAmount("IsOverrideOff"));
            light.AddCondAmount("IsOverrideOn", 0.0 - light.GetCondAmount("IsOverrideOn"));
            light.AddCondAmount(on ? "IsOverrideOff" : "IsOverrideOn", 1.0);
            TuningPlate.Click();
            _next = 0f;
        }

        private void Say(int row)
        {
            CondOwner light = _gui != null ? _gui.COSelf : null;
            CondOwner src;
            string[] offered;
            string saying;
            if (!Emgy.Source(light, out src, out offered, out saying) || row < 0 || row >= offered.Length) return;
            Emgy.Say(light, offered[row]);
            TuningPlate.Click();
            if (_plate != null) _plate.Place(row);
            _next = 0f;
        }

        private void PlaceColour(int at)
        {
            if (_colours == null || at == _colourShown) return;
            _colourShown = at;
            _colourHandle.gameObject.SetActive(at >= 0);
            if (at >= 0)
            {
                float stop = (at + 0.5f) / _colours.Count;
                _colourHandle.anchorMin = new Vector2(stop - 0.035f, 0.07f);
                _colourHandle.anchorMax = new Vector2(stop + 0.035f, 0.93f);
                _colourHandle.offsetMin = _colourHandle.offsetMax = Vector2.zero;
            }
            for (int i = 0; i < _colourLamps.Count; i++)
            {
                if (_colourLamps[i] != null) _colourLamps[i].sprite = i == at ? _colourOn[i] : _colourOff[i];
                if (_colourNames[i] != null) _colourNames[i].color = i == at ? Color.white : _grey;
            }
        }

        private void PickColour(int at)
        {
            if (_gui == null || _colours == null || at < 0 || at >= _colours.Count) return;
            // Always looked up afresh: a colour change replaces the light with a new one under the same ID.
            if (Emgy.SetColour(_gui.COSelf, _colours[at].OnDef))
            {
                TuningPlate.Click();
                // The light changes on its next step; until then the switch stays where it was put.
                _colourWanted = at;
                _wantedUntil = Time.unscaledTime + 3f;
            }
            _colourShown = -2;
            _next = 0f;
        }

        public void Show(GUIData gui)
        {
            _gui = gui;
            _next = 0f;
            Refresh();
        }

        /// <summary>The SOURCE plate beside the panel, as a pump has it: made when a source is first wired, hidden while there is none.</summary>
        private void ShowPlate(CondOwner src, string[] offered, string saying)
        {
            if (_plate == null)
            {
                if (src == null || _host == null) return;
                try
                {
                    RectTransform below;
                    _plate = SourcePlate.Build(_host, delegate { return _gui != null ? _gui.COSelf : null; }, Say, out below);
                    if (_plate != null) BuildCopy(below);
                }
                catch (Exception e)
                {
                    Plugin.Once("Could not build the light's source plate", e);
                }
                if (_plate == null) { _host = null; return; }   // not tried again for this panel
            }
            if (_plate.Show(src, src != null ? offered : null)) _plate.Place(Array.IndexOf(offered, saying));
        }

        private void ShowPortrait(CondOwner src)
        {
            if (_portrait == null) return;
            // As the pump's panel does it: the source's picture, or a blank.
            string img = src != null && !string.IsNullOrEmpty(src.strPortraitImg) ? src.strPortraitImg + ".png" : "blank.png";
            if (img == _portraitFor) return;
            _portraitFor = img;
            Texture2D tex = DataHandler.LoadPNG(img, false);
            if (tex != null) _portrait.sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        private void Refresh()
        {
            CondOwner light = _gui != null ? _gui.COSelf : null;
            if (light == null) return;
            if (_inside != null && _front != null && _front.gameObject.activeSelf == _inside.activeSelf) _front.gameObject.SetActive(!_inside.activeSelf);
            CondOwner src;
            string[] offered;
            string saying;
            bool found = Emgy.Source(light, out src, out offered, out saying);
            ShowPlate(found ? src : null, offered, saying);
            bool alarm = false;
            if (found) try { alarm = Sig.Is(src, saying, light); } catch (Exception) { }
            _emgy.sprite = alarm ? _emgyOn : _emgyOff;
            _power.sprite = !light.HasCond("IsOverrideOff") ? _powerOn : _powerOff;
            try { ShowPortrait(found ? src : null); } catch (Exception e) { Plugin.Once("Showing the emergency source's picture failed", e); }

            if (_colours == null) BuildColours(light);
            if (_colours == null || (_slider != null && _slider.Held)) return;
            string shown = Emgy.Shown(light);
            int at = _colours.FindIndex(c => c.OnDef == shown);
            if (_colourWanted >= 0)
            {
                if (at == _colourWanted || Time.unscaledTime > _wantedUntil) _colourWanted = -1;
                else at = _colourWanted;
            }
            PlaceColour(at);
        }

        private void Update()
        {
            if (_gui == null || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            try { Refresh(); } catch (Exception e) { Plugin.Once("Updating the light's panel failed", e); }
        }
    }

    /// <summary>
    /// While the game's click-a-source picker is open, a line in Signals green runs from the
    /// device to each source it is already wired to, in the same line style as the picker's own
    /// wire (which follows the mouse). Covers a pump, scrubber, heater or cooler's input button,
    /// the Signal Box's WIRE INPUT, and a light's emergency input. Sources are looked up by ID every
    /// frame, so a source replaced meanwhile (a light changing colour) is followed, and one that
    /// is gone, uninstalled or on another ship is simply not marked. Everything is destroyed when
    /// the picker closes, by whatever route.
    /// </summary>
    public class WiredMarks : MonoBehaviour
    {
        private static WiredMarks _live;
        private static readonly Color Green = new Color(0.30f, 0.92f, 0.16f, 1f);
        private string _device;
        private readonly List<string> _sources = new List<string>();
        private readonly List<VectorLine> _lines = new List<VectorLine>();

        /// <summary>What the picker that is opening already has wired, by ID. Empty if nothing or not known.</summary>
        private static List<string> Wired(GUIData igd)
        {
            List<string> ids = new List<string>();
            CondOwner device = igd != null ? igd.COSelf : null;
            if (device == null) return ids;
            if (LightPanel.Wiring != null && LightPanel.Wiring == igd)
            {
                Dictionary<string, string> map = Emgy.Map(device);
                string id;
                if (map != null && map.TryGetValue(Emgy.BoxKey, out id) && !string.IsNullOrEmpty(id)) ids.Add(id);
            }
            else if (igd is GUIBreaker)
            {
                if (InputsPlate.Wiring != null && InputsPlate.Wiring == igd) ids.AddRange(Feed.Sources(Feed.Read(device)));
            }
            else if (igd is GUIAirPump)
            {
                string key = InputField != null ? InputField.GetValue(igd) as string : null;
                if (string.IsNullOrEmpty(key)) key = Sig.InputKey;
                Dictionary<string, string> map = igd.GetPropMap();
                string id;
                if (map != null && map.TryGetValue(key, out id) && !string.IsNullOrEmpty(id) && id != device.strID) ids.Add(id);
            }
            return ids;
        }

        private static readonly FieldInfo InputField = AccessTools.Field(typeof(GUIAirPump), "strConnectModeInput");

        internal static void Open(GUIData igd)
        {
            Close();
            if (Plugin.ShowWired == null || !Plugin.ShowWired.Value || igd == null || igd.COSelf == null) return;
            List<string> ids = Wired(igd);
            if (ids.Count == 0) return;
            GameObject original = Resources.Load<GameObject>("prefabSignalLine");
            GameObject canvas = CrewSim.CanvasManager != null ? CrewSim.CanvasManager.goCanvasGUI : null;
            if (original == null || canvas == null) return;
            GameObject holder = new GameObject("SignalsWiredMarks");
            WiredMarks marks = holder.AddComponent<WiredMarks>();
            _live = marks;
            marks._device = igd.COSelf.strID;
            foreach (string id in ids)
            {
                if (marks._sources.Contains(id) || marks._sources.Count >= 8) continue;
                VectorLine line = Instantiate(original).GetComponent<VectorObject2D>().vectorLine;
                line.SetCanvas(canvas, false);
                line.color = Green;
                line.textureScale = 128f;                   // drawn solid, as the picker's own line when it is over nothing
                line.textureOffset = 0f;
                marks._sources.Add(id);
                marks._lines.Add(line);
            }
            marks.Draw();
        }

        internal static void Close()
        {
            WiredMarks marks = _live;
            _live = null;
            if (marks == null) return;
            marks.Clean();
            Destroy(marks.gameObject);
        }

        private void Clean()
        {
            for (int i = 0; i < _lines.Count; i++)
            {
                VectorLine line = _lines[i];
                try { if (line != null) VectorLine.Destroy(ref line); } catch (Exception) { }
            }
            _lines.Clear();
            _sources.Clear();
        }

        private void OnDestroy()
        {
            Clean();
            if (_live == this) _live = null;
        }

        private void LateUpdate()
        {
            try
            {
                // The picker closed by some route that did not tell us: go.
                if (CrewSim.objInstance == null || CrewSim.objInstance.coConnectMode == null) { Close(); return; }
                Draw();
            }
            catch (Exception e)
            {
                Plugin.Once("Marking a wired source failed", e);
                Close();
            }
        }

        private void Draw()
        {
            Camera cam = CrewSim.objInstance != null ? CrewSim.objInstance.camMain : null;
            GameObject gui = CrewSim.CanvasManager != null ? CrewSim.CanvasManager.goCanvasGUI : null;
            Canvas canvas = gui != null ? gui.GetComponent<Canvas>() : null;
            CondOwner device;
            if (cam == null || canvas == null || DataHandler.mapCOs == null || !DataHandler.mapCOs.TryGetValue(_device, out device) || device == null || device.bDestroyed || device.tf == null)
            {
                Hide();
                return;
            }
            float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            Vector2 a = (Vector2)cam.WorldToScreenPoint(device.tf.position) / scale;
            for (int i = 0; i < _lines.Count; i++)
            {
                VectorLine line = _lines[i];
                if (line == null || line.rectTransform == null) continue;
                CondOwner src = device.ship != null ? device.ship.GetCOByID(_sources[i]) : null;
                line.points2.Clear();
                if (src != null && !src.bDestroyed && src.tf != null && src.ship == device.ship && src.HasCond("IsInstalled"))
                {
                    // The same elbow the picker's own line makes: across, then up or down.
                    Vector2 b = (Vector2)cam.WorldToScreenPoint(src.tf.position) / scale;
                    line.points2.Add(a);
                    line.points2.Add(new Vector2(b.x, a.y));
                    line.points2.Add(b);
                }
                line.Draw();
            }
        }

        private void Hide()
        {
            for (int i = 0; i < _lines.Count; i++)
            {
                VectorLine line = _lines[i];
                if (line == null || line.rectTransform == null) continue;
                line.points2.Clear();
                line.Draw();
            }
        }
    }

    [HarmonyPatch(typeof(CrewSim), "ShowInputSelector")]
    internal static class PickerOpened
    {
        private static void Postfix(GUIData igd)
        {
            try { WiredMarks.Open(igd); }
            catch (Exception e)
            {
                Plugin.Once("Showing the existing wire in the picker failed", e);
                try { WiredMarks.Close(); } catch (Exception) { }
            }
        }
    }

    [HarmonyPatch(typeof(CrewSim), "HideInputSelector")]
    internal static class PickerClosed
    {
        private static void Prefix()
        {
            try { WiredMarks.Close(); }
            catch (Exception e) { Plugin.Once("Clearing the existing wire from the picker failed", e); }
        }
    }
}
