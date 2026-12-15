using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AdAspera.Torch
{
    /// <summary>
    /// The reactor's second screen: reactor engineering. Reached by the tab on the reactor panel's right.
    ///
    /// The game's panels are prefabs it loads by name from its own files, and a panel can name a neighbour on
    /// each side, which the game draws a tab for and slides to. No prefab of ours is in the game's files, so
    /// the screen is built from a copy of the reactor panel: its plates, displays, lamps, sliders and buttons
    /// are the game's own, copied and re-laid; only the tube display and the stacked heat meter are drawn here.
    ///
    /// One set of instruments, two sources. LIVE reads the running plant. SIM predicts what the fitted plant
    /// would do at trial settings, through the same pure functions the drive flies on. A trial never ticks the
    /// reactor, touches a tank or writes anything; APPLY LIMITS copies the three limits across and nothing else.
    /// </summary>
    internal sealed class TorchPanel : GUIData
    {
        internal const string Key = "AdAsperaEngineering";          // the screen's name on the reactor, and where its settings are kept
        internal const string Prefab = "AdAsperaEngineering";       // what the game is told to load; never in its files
        private const string Title = "Reactor Engineering";
        private const float W = 1211f, H = 616f;                    // the reactor panel's own size, in its units

        private const double MaxLow = 0.1, HeatLow = 0.6, HeatHigh = 1.0;

        private static GameObject holder, template;

        // ---- widgets
        private GUI7Seg segOutput, segPellets, segPulse, segThrust, segExhaust, segHe3, segAblation;
        private GUILamp lampLive, lampSim, lampSafety, lampCooling, lampFeed, lampHeating, lampSetup, lampAlarm;
        private GUILedMeter ledLiner;
        private Toggle btnSim, btnAssist, btnApply;
        private Slider sldMax, sldHeat, sldSim;
        private TMP_Text lblMax, lblHeat, lblSim, lblNote, lblTrend, lblSimMark, lblStrobe, lblFit;
        private RectTransform barCoil, barXRay, barCryo, barLimit;
        private TubeGraphic tube;

        // ---- state
        private bool sim, quiet, changed;
        private double trialMax = 1.4, trialHeat = 1.0, trialThrottle;
        private bool trialAssist = true;
        private string snapshot;
        private float next, noteUntil;
        private string note = "";

        protected override void Awake()
        {
            base.Awake();
            Transform t = transform;
            segOutput = Get<GUI7Seg>(t, "plLeft/segOutput"); segPellets = Get<GUI7Seg>(t, "plLeft/segPellets"); segPulse = Get<GUI7Seg>(t, "plLeft/segPulse");
            segThrust = Get<GUI7Seg>(t, "plRight/segThrust"); segExhaust = Get<GUI7Seg>(t, "plRight/segExhaust");
            segHe3 = Get<GUI7Seg>(t, "plRight/segHe3");
            segAblation = Get<GUI7Seg>(t, "plHeat/segAblation");
            lampLive = Get<GUILamp>(t, "plTop/lampLive"); lampSim = Get<GUILamp>(t, "plTop/lampSim");
            lampSafety = Get<GUILamp>(t, "plTop/lampSafety"); lampCooling = Get<GUILamp>(t, "plTop/lampCooling");
            lampFeed = Get<GUILamp>(t, "plTop/lampFeed");
            lampHeating = Get<GUILamp>(t, "plTop/lampHeating"); lampSetup = Get<GUILamp>(t, "plTop/lampSetup"); lampAlarm = Get<GUILamp>(t, "plTop/lampAlarm");
            ledLiner = Get<GUILedMeter>(t, "plHeat/ledLiner");
            btnSim = Get<Toggle>(t, "plTop/btnSim"); btnAssist = Get<Toggle>(t, "plCtrl/btnAssist"); btnApply = Get<Toggle>(t, "plCtrl/btnApply");
            sldMax = Get<Slider>(t, "plCtrl/sldMax"); sldHeat = Get<Slider>(t, "plCtrl/sldHeat"); sldSim = Get<Slider>(t, "plCtrl/sldSim");
            lblMax = Get<TMP_Text>(t, "plCtrl/valMax"); lblHeat = Get<TMP_Text>(t, "plCtrl/valHeat"); lblSim = Get<TMP_Text>(t, "plCtrl/valSim");
            lblNote = Get<TMP_Text>(t, "plCtrl/lblNote"); lblTrend = Get<TMP_Text>(t, "plHeat/lblTrend");
            lblSimMark = Get<TMP_Text>(t, "plTube/lblSimMark"); lblStrobe = Get<TMP_Text>(t, "plTube/lblStrobe"); lblFit = Get<TMP_Text>(t, "plTube/lblFit");
            barCoil = Get<RectTransform>(t, "plHeat/bar/coil"); barXRay = Get<RectTransform>(t, "plHeat/bar/xray");
            barCryo = Get<RectTransform>(t, "plHeat/bar/cryo"); barLimit = Get<RectTransform>(t, "plHeat/bar/limit");
            tube = Get<TubeGraphic>(t, "plTube/screen/tube");

            Range(sldMax, MaxLow, TorchDrive.Cfg.MechanicalX); Range(sldHeat, HeatLow, HeatHigh); Range(sldSim, 0.0, TorchDrive.Cfg.MechanicalX);
            if (btnSim != null) btnSim.onValueChanged.AddListener(on => Guard(() => SetMode(on)));
            if (btnAssist != null) btnAssist.onValueChanged.AddListener(on => Guard(() => Turned(() => trialAssist = on, TorchDrive.AssistKey, on ? 1.0 : 0.0)));
            if (btnApply != null) btnApply.onValueChanged.AddListener(on => Guard(() => { if (on) Apply(); }));
            if (sldMax != null) sldMax.onValueChanged.AddListener(v => Guard(() => Turned(() => trialMax = v, TorchDrive.MaxOutputKey, v)));
            if (sldHeat != null) sldHeat.onValueChanged.AddListener(v => Guard(() => Turned(() => trialHeat = v, TorchDrive.HeatLimitKey, v)));
            if (sldSim != null) sldSim.onValueChanged.AddListener(v => Guard(() => { if (!quiet) trialThrottle = v; }));
        }

        private static T Get<T>(Transform root, string path) where T : Component
        {
            Transform t = root.Find(path);
            return t != null ? t.GetComponent<T>() : null;
        }

        private static void Range(Slider s, double min, double max)
        {
            if (s == null) return;
            s.wholeNumbers = false; s.minValue = (float)min; s.maxValue = (float)max;
        }

        private void Guard(Action act)
        {
            try { act(); }
            catch (Exception e) { Report.Once("Reactor engineering control failed", e); }
        }

        public override void Init(CondOwner coSelf, Dictionary<string, string> dict, string coKey)
        {
            base.Init(coSelf, dict, coKey);
            strFriendlyName = Title;
            foreach (GUI7Seg seg in new[] { segOutput, segPellets, segPulse, segThrust, segExhaust, segHe3, segAblation })
                if (seg != null) seg.State = GUI7Seg.STATE_ON;
            if (ledLiner != null) ledLiner.SetState(GUILedMeter.STATE_ON);
            sim = false;               // reopening always starts on the running plant; a trial never survives a close
            ShowLive();
            Refresh();
        }

        public override void UpdateUI() { try { Refresh(); } catch (Exception e) { Report.Once("Reactor engineering screen failed", e); } }

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.2f;
            try { Refresh(); }
            catch (Exception e) { Report.Once("Reactor engineering screen failed", e); }
        }

        // ---------------------------------------------------------------- the plant, and the selector

        private Ship Vessel { get { CondOwner co = COSelf; return co != null ? co.ship : null; } }

        private TorchDrive.Rec Plant { get { Ship ship = Vessel; return ship != null ? TorchDrive.ForShip(ship) : null; } }

        /// <summary>Everything a trial was started from. If any of it moves, the trial no longer describes this plant.</summary>
        private static string Signature(TorchDrive.Rec rec)
        {
            return rec.Hw.Lasers.ToString("0.##", CultureInfo.InvariantCulture) + "/" + rec.Hw.Feeders.ToString("0.##", CultureInfo.InvariantCulture) + "/" + rec.Hw.Pumps.ToString("0.##", CultureInfo.InvariantCulture)
                + "/" + rec.Health.ToString("0.00", CultureInfo.InvariantCulture) + "/" + (rec.SafetyOff ? "open" : "safe")
                + "/" + rec.MaxOutput.ToString("0.000", CultureInfo.InvariantCulture) + "/" + rec.HeatLimit.ToString("0.000", CultureInfo.InvariantCulture) + "/" + (rec.Assist ? "a" : "p");
        }

        private void SetMode(bool toSim)
        {
            if (quiet) return;
            TorchDrive.Rec rec = Plant;
            if (toSim && rec != null)
            {
                // A fresh copy of the fitted plant and its present limits. Demand starts at nothing.
                trialMax = rec.MaxOutput; trialHeat = rec.HeatLimit; trialAssist = rec.Assist; trialThrottle = 0.0;
                snapshot = Signature(rec); changed = false;
                sim = true;
                ShowTrial();
            }
            else
            {
                sim = false;       // unapplied edits are thrown away
                ShowLive();
            }
            Refresh();
        }

        /// <summary>Puts the controls where the running plant's settings are.</summary>
        private void ShowLive()
        {
            TorchDrive.Rec rec = Plant;
            quiet = true;
            try
            {
                if (btnSim != null) btnSim.isOn = false;
                if (rec != null)
                {
                    if (sldMax != null) sldMax.value = (float)rec.MaxOutput;
                    if (sldHeat != null) sldHeat.value = (float)rec.HeatLimit;
                    if (btnAssist != null) btnAssist.isOn = rec.Assist;
                }
                if (sldSim != null) { sldSim.value = 0f; sldSim.interactable = false; }
                if (btnApply != null) { btnApply.isOn = false; btnApply.interactable = false; }
            }
            finally { quiet = false; }
        }

        private void ShowTrial()
        {
            quiet = true;
            try
            {
                if (btnSim != null) btnSim.isOn = true;
                if (sldMax != null) sldMax.value = (float)trialMax;
                if (sldHeat != null) sldHeat.value = (float)trialHeat;
                if (btnAssist != null) btnAssist.isOn = trialAssist;
                if (sldSim != null) { sldSim.interactable = true; sldSim.value = (float)trialThrottle; }
                if (btnApply != null) { btnApply.isOn = false; btnApply.interactable = true; }
            }
            finally { quiet = false; }
        }

        /// <summary>Why the running plant's limits may not be changed this moment, or null if they may.</summary>
        private string Blocked()
        {
            Ship ship = Vessel;
            TorchDrive.Rec rec = Plant;
            if (ship == null || rec == null) return "NO REACTOR";
            if (TorchDrive.OnCourse(ship)) return "COURSE ACTIVE";
            if (rec.Thrust > 0.0 || TorchDrive.LiveOutput(ship, rec) > 0.001) return "THRUST ACTIVE";
            return null;
        }

        /// <summary>A limit control was turned. In SIM that changes the trial only. In LIVE it sets the plant's limit, if the plant is at rest.</summary>
        private void Turned(Action trial, string key, double value)
        {
            if (quiet) return;
            if (sim) { trial(); return; }
            string why = Blocked();
            if (why != null) { Say(why); ShowLive(); return; }
            Store(key, value);
        }

        private void Store(string key, double value)
        {
            CondOwner co = COSelf;
            if (co == null || co.mapGUIPropMaps == null) return;
            Dictionary<string, string> map;
            if (!co.mapGUIPropMaps.TryGetValue(Key, out map) || map == null) return;
            map[key] = value.ToString("0.####", CultureInfo.InvariantCulture);
            Ship ship = co.ship;
            TorchDrive.Rec rec = ship != null ? TorchDrive.ForShip(ship) : null;
            if (rec != null) TorchDrive.Refit(ship, rec);
        }

        /// <summary>APPLY LIMITS: the three limits, together, and nothing else. Back to LIVE, and the controls are read back from the reactor.</summary>
        private void Apply()
        {
            if (quiet) return;
            quiet = true;
            try { if (btnApply != null) btnApply.isOn = false; }       // a push button: it does not stay in
            finally { quiet = false; }
            if (!sim) return;
            string why = changed ? "SETUP CHANGED" : Blocked();
            if (why != null) { Say(why); return; }
            Store(TorchDrive.MaxOutputKey, trialMax);
            Store(TorchDrive.HeatLimitKey, trialHeat);
            Store(TorchDrive.AssistKey, trialAssist ? 1.0 : 0.0);
            sim = false;
            ShowLive();
            Say("LIMITS SET");
            Refresh();
        }

        private void Say(string text) { note = text; noteUntil = Time.unscaledTime + 4f; }

        // ---------------------------------------------------------------- the instruments

        private void Refresh()
        {
            Ship ship = Vessel;
            TorchDrive.Rec rec = Plant;
            if (ship == null || rec == null) return;
            TorchConfig cfg = TorchDrive.Cfg;

            // The running plant, always worked out: the alarm repeater reads it in either mode.
            double liveX = TorchDrive.LiveOutput(ship, rec);
            double liveLoad = liveX > 0.0 ? TorchLedger.HeatLoad(rec.Hw, liveX, cfg) : 0.0;
            CondOwner reactor = COSelf;
            double wall = reactor != null ? reactor.GetCondAmount("StatICABLWall") : 1.0;
            bool alarm = liveLoad > 1.0 || wall >= 25.0;

            TorchHardware hw; double x, request, cap, top, heatLimit, health = rec.Health;
            bool safetyOff = rec.SafetyOff, firing;
            if (sim)
            {
                if (!changed && snapshot != Signature(rec)) changed = true;
                hw = TorchHardware.From(rec.Hw.Lasers, 99, rec.Hw.Feeders, 99, rec.Hw.Pumps, trialAssist, cfg);
                heatLimit = trialHeat;
                top = Math.Min(safetyOff ? cfg.MechanicalX : cfg.RatedX, trialMax);
                cap = safetyOff || !(hw.Pumps > 0.0) ? top : TorchLedger.OutputForHeat(hw, top, 1.0, cfg);      // the safety holds it to its cooling; off, nothing does
                request = trialThrottle;
                x = Math.Min(request, cap);
                firing = x > 0.0;
            }
            else
            {
                hw = rec.Hw; heatLimit = rec.HeatLimit;
                top = Math.Min(safetyOff ? cfg.MechanicalX : cfg.RatedX, rec.MaxOutput);
                cap = TorchDrive.OutputCap(rec);
                x = liveX; request = liveX;
                firing = x > 0.0;
            }
            if (TorchModel.Energy(hw) <= 0.0) { x = 0.0; firing = false; }

            double e = TorchModel.Energy(hw), y = TorchModel.Feed(x, cfg);
            double thrust = TorchModel.RatedThrust(hw, cfg) * health * x;
            double pellets = TorchLedger.Pulses(hw, x, cfg);
            double pulse = TorchLedger.PelletEnergy(hw, x, cfg) * health;
            double speed = x > 0.0 && y > 0.0 ? cfg.DirectedVelocity * Math.Sqrt(e) * x / y : 0.0;
            double coil = TorchLedger.CoilHeat(hw, x, cfg), xray = TorchLedger.XRayHeat(hw, x, cfg);
            double cooling = hw.Pumps > 0.0 ? TorchLedger.Cooling(hw, Math.Max(x, 1e-6), cfg) : 0.0;
            // At rest the cooling shown is what the pumps would carry at rated: a marker to set limits against.
            if (!(x > 0.0) && hw.Pumps > 0.0) cooling = TorchLedger.Cooling(hw, 1.0, cfg);
            double load = cooling > 0.0 ? (coil + xray) / cooling : (coil + xray > 0.0 ? 3.0 : 0.0);

            double heBurn = TorchLedger.He3Rate(hw, cfg) * health * y;                     // kg/s for propulsion
            double heDay = sim ? heBurn * 86400.0 + Plugin.TorchIdle.Value : rec.HeNow * 86400.0;
            double ablation = cfg.LinerHe3 > 0.0 && x > 0.0 ? 100.0 * heBurn * 3600.0 * TorchModel.LinerWear(hw, x, cfg) / cfg.LinerHe3 : 0.0;

            Set(segOutput, x * 100.0); Set(segPellets, pellets); Set(segPulse, pulse / 1e12);
            Set(segThrust, thrust / 1e6); Set(segExhaust, speed / 1000.0); Set(segHe3, heDay);
            Set(segAblation, ablation);
            // The liner itself, never moved by a trial. The meter runs green to red, so it shows wear: empty when new, into the red as it goes.
            if (ledLiner != null) ledLiner.SetValue((float)Math.Max(0.0, Math.Min(1.0, Math.Max(0.0, wall - 1.0) / 100.0)));

            // What is holding the drive back. A lamp lights only when that limit is the one in the way.
            bool held = sim ? request > cap + 1e-6 : (cap > 0.0 && x >= cap - 0.004 && x > 0.0);
            // Only a plotted burn is held for heat: it never asks for more than the heat limit or than the cooling sustains.
            double plotCap = sim ? TorchLedger.OutputForHeat(hw, top, Math.Min(heatLimit, 1.0), cfg) : TorchDrive.OutputCapPlot(rec);
            bool byHeat = (held && cap < top - 1e-6) || (!sim && TorchDrive.OnCourse(ship) && plotCap < top - 1e-6 && x >= plotCap - 0.004 && x > 0.0);
            if (byHeat) held = false;
            bool bySafety = held && !byHeat && !safetyOff && cfg.RatedX <= (sim ? trialMax : rec.MaxOutput) + 1e-9;
            bool byFeed = held && !byHeat && !bySafety;
            Lamp(lampSafety, bySafety); Lamp(lampCooling, byHeat); Lamp(lampFeed, byFeed);
            Lamp(lampHeating, load > 1.0 + 1e-9);
            Lamp(lampLive, !sim); Lamp(lampSim, sim); Lamp(lampSetup, sim && changed); Lamp(lampAlarm, alarm);

            Bar(coil, xray, cooling, heatLimit);
            Text(lblTrend, hw.Pumps <= 0.0 ? "NO COOLING" : (load > 1.0 + 1e-9 ? "HEATING  +" + ((load - 1.0) * 100.0).ToString("0") + "%" : (x > 0.0 ? "STABLE  " + (load * 100.0).ToString("0") + "%" : "AT REST")));
            Text(lblMax, ((sim ? trialMax : rec.MaxOutput) * 100.0).ToString("0") + "%");
            Text(lblHeat, ((sim ? trialHeat : rec.HeatLimit) * 100.0).ToString("0") + "%  (" + (plotCap * 100.0).ToString("0") + "% OUT)");
            Text(lblSim, sim ? (trialThrottle * 100.0).ToString("0") + "%" : "--");
            Text(lblNote, Time.unscaledTime < noteUntil ? note : (sim ? "TRIAL: NOTHING HERE REACHES THE PLANT" : ""));
            Text(lblSimMark, sim ? "SIM" : "");
            Text(lblFit, "L " + hw.Lasers.ToString("0") + "   F " + hw.Feeders.ToString("0") + "   P " + hw.Pumps.ToString("0") + (e > 1.0 + 1e-9 ? "   ASSIST" : (rec.Hw.Lasers > rec.Hw.Feeders ? "   PRIMARY" : "")));

            if (tube != null)
            {
                FusionIC fic = TorchDrive.CoreOf(ship);
                double perFeeder = x > 0.0 ? cfg.PulseRate * y : 0.0;
                bool strobe = perFeeder > 2.6;
                Text(lblStrobe, strobe ? "STROBE" : "");
                tube.Show(Fitted(fic, "aLasers", hw.Lasers), (int)Math.Round(hw.Lasers), Fitted(fic, "aPellets", hw.Feeders), (int)Math.Round(hw.Feeders),
                    Fitted(fic, "aCryos", hw.Pumps), (int)Math.Round(hw.Pumps), firing, strobe ? 2.6 : perFeeder,
                    e * (y > 0.0 ? (x / y) * (x / y) : 0.0), x / cfg.MechanicalX, load, e > 1.0 + 1e-9, sim);
            }
        }

        /// <summary>How many of a part are attached to the core, working or not. Never fewer than are working.</summary>
        private static int Fitted(FusionIC fic, string list, double working)
        {
            int n = (int)Math.Round(working);
            try
            {
                if (fic == null) return n;
                List<CondOwner> parts = Traverse.Create(fic).Field(list).GetValue<List<CondOwner>>();
                if (parts != null && parts.Count > n) n = parts.Count;
            }
            catch (Exception) { }
            return Math.Min(n, 8);
        }

        private static void Set(GUI7Seg seg, double value)
        {
            if (seg == null) return;
            seg.SetValue(double.IsNaN(value) || double.IsInfinity(value) || value < 0.0 ? 0f : (float)value);
        }

        private static void Lamp(GUILamp lamp, bool on) { if (lamp != null) lamp.State = on ? GUILamp.STATE_ON : GUILamp.STATE_OFF; }

        private static void Text(TMP_Text label, string text) { if (label != null && label.text != text) label.text = text; }

        /// <summary>
        /// The stacked heat meter. Coil heat and X-ray load end to end on one scale, a marker where the cooling
        /// gives out, and a thin tick at the engineer's limit. The scale stretches for an overload: the excess is never cut off.
        /// </summary>
        private void Bar(double coil, double xray, double cooling, double heatLimit)
        {
            if (barCoil == null || barXRay == null || barCryo == null || barLimit == null) return;
            double unit = cooling > 0.0 ? cooling : Math.Max(coil + xray, 1.0);
            double full = Math.Max(1.6, Math.Max((coil + xray) / unit, heatLimit) * 1.05);
            float a = (float)(coil / unit / full), b = (float)((coil + xray) / unit / full);
            Span(barCoil, 0f, a); Span(barXRay, a, b);
            float m = (float)(1.0 / full), l = (float)(heatLimit / full);
            barCryo.gameObject.SetActive(cooling > 0.0);
            Span(barCryo, m - 0.004f, m + 0.004f);
            Span(barLimit, l - 0.002f, l + 0.002f);
        }

        private static void Span(RectTransform rt, float from, float to)
        {
            from = Mathf.Clamp01(from); to = Mathf.Clamp01(to);
            Vector2 min = rt.anchorMin, max = rt.anchorMax;
            if (Mathf.Abs(min.x - from) < 0.0005f && Mathf.Abs(max.x - to) < 0.0005f) return;
            rt.anchorMin = new Vector2(from, min.y); rt.anchorMax = new Vector2(to, max.y);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        // ---------------------------------------------------------------- building the screen from the game's own parts

        private static readonly Color Phosphor = new Color(0.35f, 1f, 0.55f, 1f);

        private static RectTransform Place(Transform item, float pw, float ph, float x, float y, float w, float h)
        {
            RectTransform rt = (RectTransform)item;
            rt.anchorMin = new Vector2(x / pw, y / ph); rt.anchorMax = new Vector2((x + w) / pw, (y + h) / ph);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one; rt.localRotation = Quaternion.identity;
            return rt;
        }

        private sealed class Kit
        {
            public Transform Root, Plate, Seg, Label, Small, LampGreen, LampRed, LampWhite, LedRow, Slider, LitButton;
            public float Pw, Ph;
            public Transform At;

            public Transform Panel(string name, float x, float y, float w, float h)
            {
                GameObject go = UnityEngine.Object.Instantiate(Plate.gameObject, Root, false);
                go.name = name; go.SetActive(true);
                for (int i = go.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(go.transform.GetChild(i).gameObject);
                Place(go.transform, W, H, x, y, w, h);
                At = go.transform; Pw = w; Ph = h;
                return At;
            }

            public Transform Copy(Transform source, string name, float x, float y, float w, float h)
            {
                GameObject go = UnityEngine.Object.Instantiate(source.gameObject, At, false);
                go.name = name; go.SetActive(true);
                Place(go.transform, Pw, Ph, x, y, w, h);
                return go.transform;
            }

            public TMP_Text Words(string name, string text, float x, float y, float w, float h, bool small = false, TextAlignmentOptions align = TextAlignmentOptions.Center)
            {
                Transform t = Copy(small ? Small : Label, name, x, y, w, h);
                TMP_Text label = t.GetComponent<TMP_Text>();
                if (label != null) { label.text = text; label.alignment = align; label.enableWordWrapping = false; label.overflowMode = TextOverflowModes.Overflow; }
                return label;
            }

            public void Display(string name, string caption, float x, float y)
            {
                Words("cap" + name, caption, x - 10f, y + 46f, 201f, 18f, true);
                Copy(Seg, name, x, y, 181f, 44f);
            }

            public void Light(Transform source, string name, string text, float x, float y)
            {
                Transform t = Copy(source, name, x, y, 86f, 46f);
                TMP_Text label = t.GetComponentInChildren<TMP_Text>(true);
                if (label != null) { label.text = text; label.enableWordWrapping = true; }
            }

            public Toggle Button(string name, string text, float x, float y)
            {
                Transform t = Copy(LitButton, name, x, y, 67f, 68f);
                Toggle toggle = t.GetComponent<Toggle>();
                if (toggle != null) toggle.onValueChanged = new Toggle.ToggleEvent();       // nothing of the stock panel's rides along
                foreach (TMP_Text label in t.GetComponentsInChildren<TMP_Text>(true)) { label.text = text; label.enableWordWrapping = true; }
                return toggle;
            }

            public void Fader(string name, string caption, float x, float y)
            {
                Transform t = Copy(Slider, name, x, y, 46f, 118f);
                Slider slider = t.GetComponent<Slider>();
                if (slider != null) slider.onValueChanged = new Slider.SliderEvent();
                Words("cap" + name, caption, x - 32f, y + 136f, 110f, 18f, true);
                Words("val" + name.Substring(3), "", x - 32f, y + 119f, 110f, 18f, true);
            }

            public RectTransform Block(Transform parent, string name, Color color, float x0, float y0, float x1, float y1)
            {
                GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(parent, false);
                go.GetComponent<Image>().color = color; go.GetComponent<Image>().raycastTarget = false;
                RectTransform rt = (RectTransform)go.transform;
                rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1); rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                return rt;
            }
        }

        /// <summary>A copy of the reactor panel, kept switched off, re-laid as the engineering screen.</summary>
        private static GameObject Template()
        {
            if (template != null) return template;
            GameObject prefab = Resources.Load<GameObject>("GUIShip/GUIReactor");
            if (prefab == null) return null;
            if (holder == null)
            {
                holder = new GameObject("AdAsperaPanels");
                holder.SetActive(false);                    // nothing under it wakes: the copy's scripts never run
                UnityEngine.Object.DontDestroyOnLoad(holder);
            }
            GameObject copy = UnityEngine.Object.Instantiate(prefab, holder.transform);
            copy.name = Prefab;
            GUIReactor stock = copy.GetComponent<GUIReactor>();
            if (stock != null) UnityEngine.Object.DestroyImmediate(stock);
            Transform root = copy.transform;

            Kit kit = new Kit
            {
                Root = root,
                Plate = root.Find("pnlFuel"), Seg = root.Find("pnlFuel/pnlHe3"), Label = root.Find("pnlFuel/lblFuel"), Small = root.Find("pnlFuel/lblKgDay"),
                LampGreen = root.Find("pnlIgnit/bmpIgnitReady"), LampRed = root.Find("pnlLamps/bmpXRay"), LampWhite = root.Find("pnlLamps/bmpXRayLbl"),
                LedRow = root.Find("pnlCorePressCap/pnlLedsPressureA"), Slider = root.Find("pnlPower/SliderFlow"), LitButton = root.Find("pnlCoilPump/chkCoilFwd"),
            };
            if (kit.Plate == null || kit.Seg == null || kit.Label == null || kit.Small == null || kit.LampGreen == null || kit.LampRed == null || kit.LampWhite == null
                || kit.LedRow == null || kit.Slider == null || kit.LitButton == null)
            {
                Plugin.Log.LogWarning("Reactor engineering screen: the reactor panel is not laid out as expected, so the screen was not built.");
                UnityEngine.Object.DestroyImmediate(copy);
                return null;
            }
            List<GameObject> originals = new List<GameObject>();
            for (int i = 0; i < root.childCount; i++) originals.Add(root.GetChild(i).gameObject);

            // ---- top edge: the selector, its legend, what is holding the drive back, and the alarm repeater
            kit.Panel("plTop", 0f, 536f, W, 80f);
            kit.Button("btnSim", "SIM", 14f, 6f);
            kit.Words("capMode", "MODE", 86f, 56f, 180f, 18f, true);
            kit.Light(kit.LampGreen, "lampLive", "LIVE", 92f, 8f);
            kit.Light(kit.LampWhite, "lampSim", "SIM", 182f, 8f);
            kit.Words("capHeld", "OUTPUT HELD BY", 330f, 56f, 280f, 18f, true);
            kit.Light(kit.LampWhite, "lampSafety", "SAFETY", 336f, 8f);
            kit.Light(kit.LampWhite, "lampCooling", "COOLING", 426f, 8f);
            kit.Light(kit.LampWhite, "lampFeed", "FEED", 516f, 8f);
            kit.Words("capState", "PLANT", 760f, 56f, 180f, 18f, true);
            kit.Light(kit.LampRed, "lampHeating", "HEATING", 766f, 8f);
            kit.Light(kit.LampWhite, "lampSetup", "SETUP CHANGED", 856f, 8f);
            kit.Words("capAlarm", "LIVE ALARM", 1080f, 56f, 110f, 18f, true);
            kit.Light(kit.LampRed, "lampAlarm", "LIVE", 1092f, 8f);

            // ---- left of the tube: what goes in
            kit.Panel("plLeft", 0f, 222f, 232f, 310f);
            kit.Words("ttl", "FIRING", 16f, 282f, 200f, 20f);
            kit.Display("segOutput", "OUTPUT   % OF RATED", 25f, 206f);
            kit.Display("segPellets", "PELLET RATE   / S", 25f, 122f);
            kit.Display("segPulse", "PULSE ENERGY   TJ", 25f, 38f);

            // ---- the tube
            kit.Panel("plTube", 236f, 222f, 739f, 310f);
            RectTransform screen = kit.Block(kit.At, "screen", new Color(0.02f, 0.05f, 0.03f, 1f), 0.02f, 0.045f, 0.98f, 0.955f);
            GameObject tubeGo = new GameObject("tube", typeof(RectTransform), typeof(CanvasRenderer), typeof(TubeGraphic));
            tubeGo.transform.SetParent(screen, false);
            RectTransform trt = (RectTransform)tubeGo.transform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            tubeGo.GetComponent<TubeGraphic>().raycastTarget = false;
            foreach (TMP_Text mark in new[] { kit.Words("lblSimMark", "", 24f, 262f, 120f, 22f, false, TextAlignmentOptions.Left),
                                              kit.Words("lblStrobe", "", 590f, 262f, 125f, 22f, false, TextAlignmentOptions.Right),
                                              kit.Words("lblFit", "", 24f, 20f, 420f, 20f, true, TextAlignmentOptions.Left) })
                if (mark != null) mark.color = Phosphor;

            // ---- right of the tube: what comes out
            kit.Panel("plRight", 979f, 222f, 232f, 310f);
            kit.Words("ttl", "DRIVE", 16f, 282f, 200f, 20f);
            kit.Display("segThrust", "THRUST   MN", 25f, 206f);
            kit.Display("segExhaust", "EXHAUST VEL   KM/S", 25f, 122f);
            // The tanks and their burn are on the reactor panel itself. One flow figure stays, because a trial's predicted flow is shown nowhere else.
            kit.Display("segHe3", "FUEL FLOW   KG He3 / DAY", 25f, 38f);

            // ---- below: heat against cooling, and the liner
            kit.Panel("plHeat", 0f, 4f, 604f, 214f);
            kit.Words("ttl", "HEAT   SHARE OF COOLING", 152f, 186f, 300f, 20f);
            RectTransform bar = kit.Block(kit.At, "bar", new Color(0.05f, 0.05f, 0.05f, 1f), 30f / 604f, 132f / 214f, 574f / 604f, 164f / 214f);
            kit.Block(bar, "coil", new Color(0.30f, 0.72f, 0.95f, 1f), 0f, 0.12f, 0.2f, 0.88f);
            kit.Block(bar, "xray", new Color(1f, 0.62f, 0.12f, 1f), 0.2f, 0.12f, 0.6f, 0.88f);
            kit.Block(bar, "cryo", new Color(0.95f, 0.95f, 0.95f, 1f), 0.62f, -0.25f, 0.63f, 1.25f);
            kit.Block(bar, "limit", new Color(1f, 0.25f, 0.2f, 1f), 0.62f, -0.1f, 0.625f, 1.1f);
            kit.Block(kit.At, "keyCoil", new Color(0.30f, 0.72f, 0.95f, 1f), 34f / 604f, 108f / 214f, 48f / 604f, 118f / 214f);
            kit.Words("capCoil", "COIL HEAT", 54f, 104f, 90f, 18f, true, TextAlignmentOptions.Left);
            kit.Block(kit.At, "keyXRay", new Color(1f, 0.62f, 0.12f, 1f), 164f / 604f, 108f / 214f, 178f / 604f, 118f / 214f);
            kit.Words("capXRay", "X-RAY LOAD", 184f, 104f, 100f, 18f, true, TextAlignmentOptions.Left);
            kit.Block(kit.At, "keyCryo", new Color(0.95f, 0.95f, 0.95f, 1f), 304f / 604f, 104f / 214f, 308f / 604f, 122f / 214f);
            kit.Words("capCryo", "CRYO", 314f, 104f, 60f, 18f, true, TextAlignmentOptions.Left);
            kit.Block(kit.At, "keyLimit", new Color(1f, 0.25f, 0.2f, 1f), 384f / 604f, 104f / 214f, 387f / 604f, 122f / 214f);
            kit.Words("capLimit", "LIMIT", 393f, 104f, 60f, 18f, true, TextAlignmentOptions.Left);
            kit.Words("lblTrend", "", 440f, 104f, 140f, 18f, true, TextAlignmentOptions.Right);
            kit.Words("capLiner", "LINER WORN", 30f, 66f, 330f, 18f, true, TextAlignmentOptions.Left);
            kit.Copy(kit.LedRow, "ledLiner", 30f, 48f, 330f, 12f);
            kit.Words("capAbl", "ABLATION   % / HOUR", 383f, 70f, 201f, 18f, true);
            kit.Copy(kit.Seg, "segAblation", 393f, 22f, 181f, 44f);

            // ---- lower edge: the engineer's limits, the trial throttle, and APPLY
            kit.Panel("plCtrl", 608f, 4f, 603f, 214f);
            kit.Words("ttl", "LIMITS", 40f, 186f, 300f, 20f);
            kit.Fader("sldMax", "MAX OUTPUT", 60f, 22f);
            kit.Fader("sldHeat", "PLOT HEAT LIMIT", 180f, 22f);
            kit.Words("capLaser", "LASER POWER", 262f, 158f, 110f, 18f, true);
            kit.Button("btnAssist", "ASSIST", 284f, 76f);
            kit.Words("capPrimary", "OUT = PRIMARY", 262f, 52f, 110f, 18f, true);
            kit.Fader("sldSim", "SIM THROTTLE", 418f, 22f);
            kit.Words("capApply", "APPLY LIMITS", 480f, 158f, 110f, 18f, true);
            kit.Button("btnApply", "APPLY", 502f, 76f);
            TMP_Text noteLabel = kit.Words("lblNote", "", 262f, 16f, 330f, 18f, true);
            if (noteLabel != null) noteLabel.color = new Color(1f, 0.75f, 0.3f, 1f);

            foreach (GameObject old in originals) UnityEngine.Object.DestroyImmediate(old);
            copy.AddComponent<TorchPanel>();
            template = copy;
            return template;
        }

        // ---------------------------------------------------------------- hooking it to the reactor

        internal static void Install(Harmony h)
        {
            try
            {
                if (!Plugin.NewTorch.Value || !Plugin.TorchPanelOn.Value) return;
                h.Patch(AccessTools.Method(typeof(GUIReactor), "Init"), prefix: new HarmonyMethod(typeof(TorchPanel), nameof(ReactorInitPre)));
                h.Patch(AccessTools.Method(typeof(IGUIHarness), "SetGUIDir"), prefix: new HarmonyMethod(typeof(TorchPanel), nameof(SetDirPre)));
                Plugin.Log.LogInfo("Reactor engineering screen fitted.");
            }
            catch (Exception e) { Report.Once("Reactor engineering screen could not be fitted", e); }
        }

        /// <summary>Before the reactor panel sets itself up: give the reactor the second screen and name it as the right-hand neighbour.</summary>
        private static void ReactorInitPre(CondOwner coSelf, Dictionary<string, string> dict, string strCOKey)
        {
            try
            {
                if (coSelf == null || dict == null || strCOKey == null || coSelf.mapGUIPropMaps == null) return;
                if (coSelf.ship == null || TorchDrive.ForShip(coSelf.ship) == null) return;        // only ships on the new drive
                Dictionary<string, string> ours;
                if (!coSelf.mapGUIPropMaps.TryGetValue(Key, out ours) || ours == null) coSelf.mapGUIPropMaps[Key] = ours = new Dictionary<string, string>();
                ours["strGUIPrefab"] = Prefab;
                ours["strFriendlyName"] = Title;
                ours["strGUIPrefabLeft"] = strCOKey;          // the way back
                dict["strGUIPrefabRight"] = Key;
                Dictionary<string, string> stored;
                if (coSelf.mapGUIPropMaps.TryGetValue(strCOKey, out stored) && stored != null && !ReferenceEquals(stored, dict)) stored["strGUIPrefabRight"] = Key;
            }
            catch (Exception e) { Report.Once("Reactor engineering screen could not be attached", e); }
        }

        /// <summary>The one place a neighbour panel is loaded. For ours there is nothing in the game's files, so it is made here.</summary>
        private static bool SetDirPre(IGUIHarness __instance, CondOwner coSelf, string strGPMKey, string strDir)
        {
            if (strGPMKey != Key || coSelf == null || __instance == null) return true;
            try
            {
                IGUIHarness open;
                if (coSelf.mapGUIRefs != null && coSelf.mapGUIRefs.TryGetValue(Key, out open) && open != null) return true;      // already up: the game links to it as it is
                Dictionary<string, string> dict;
                if (coSelf.mapGUIPropMaps == null || !coSelf.mapGUIPropMaps.TryGetValue(Key, out dict) || dict == null) return false;
                GameObject from = Template();
                if (from == null) return false;
                GameObject go = UnityEngine.Object.Instantiate(from, __instance.transform.parent, false);
                go.name = Prefab;
                TorchPanel panel = go.GetComponent<TorchPanel>();
                IGUIHarness harness = go.GetComponent<IGUIHarness>();
                Animator anim = go.GetComponent<Animator>();
                if (panel == null || harness == null || anim == null) { UnityEngine.Object.Destroy(go); return false; }
                coSelf.mapGUIRefs[Key] = harness;
                panel.Init(coSelf, dict, Key);
                switch (strDir)
                {
                    case IGUIHarness.DIR_LEFT: anim.SetInteger("AnimState", IGUIHarness.ANIM_LEFT); __instance.goUILeft = go; break;
                    case IGUIHarness.DIR_RIGHT: anim.SetInteger("AnimState", IGUIHarness.ANIM_RIGHT); __instance.goUIRight = go; break;
                    case IGUIHarness.DIR_TOP: anim.SetInteger("AnimState", IGUIHarness.ANIM_TOP); __instance.goUITop = go; break;
                    case IGUIHarness.DIR_BOTTOM: anim.SetInteger("AnimState", IGUIHarness.ANIM_BOTTOM); __instance.goUIBottom = go; break;
                }
            }
            catch (Exception e) { Report.Once("Reactor engineering screen could not be opened", e); }
            return false;
        }
    }
}
