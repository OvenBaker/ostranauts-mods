using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Ostranauts.Core;
using Ostranauts.Objectives;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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
        public const string Version = "0.4.5";

        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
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
        private static Sprite LedSprite(Color colour, bool lit)
        {
            const int n = 64;
            const float lens = 14f, halo = 17f;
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
        private static Sprite ThrottleHandleSprite()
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
        private static Sprite WellSprite()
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
        private static void Click()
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

        private static RectTransform NewRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        private static RectTransform Fill(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static Image AddImage(RectTransform rt, Sprite sprite, Color color)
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
}
