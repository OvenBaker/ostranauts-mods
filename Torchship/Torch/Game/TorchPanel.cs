using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Torchship
{
    /// <summary>
    /// The reactor's second screen: reactor engineering. Reached by the tab on the reactor panel's right.
    ///
    /// The game's panels are prefabs it loads by name from its own files, and a panel can name a neighbour on
    /// each side, which the game draws a tab for and slides to. No prefab of ours is in the game's files, so
    /// the screen is built from a copy of the reactor panel: its plates, displays, lamps, meters, sliders,
    /// knobs and buttons are the game's own, copied and re-laid; only the tube display is drawn here.
    ///
    /// One set of instruments, two sources, chosen by the MODE selector. LIVE reads the running plant. SIM
    /// works out what the fitted plant would do at the positions the controls stand in, through the same pure
    /// functions the drive flies on. The controls are mechanical: they stay where they are left, through a
    /// change of mode, a closed panel and a saved game, and moving one changes nothing aboard. Witness marks
    /// show where the plant's own settings stand. APPLY carries MAX OUTPUT and SEC. PULSE across, and nothing
    /// else, and only from SIM with the drive at rest and no course engaged.
    /// </summary>
    internal sealed class TorchPanel : GUIData
    {
        internal const string Key = "AdAsperaEngineering";          // the screen's name on the reactor, and where its settings are kept
        internal const string Prefab = "AdAsperaEngineering";       // what the game is told to load; never in its files
        private const string Title = "Reactor Engineering";
        private const float W = 1211f, H = 616f;                    // the reactor panel's own size, in its units

        private const float MeterFull = 1.5f;                       // the heat meters' full scale, as a share of cooling
        private const string PosRate = "aaSimRate", PosFeeders = "aaSimFeeders", PosLasers = "aaSimLasers", PosPumps = "aaSimPumps", PosMode = "aaPosMode", PosView = "aaView", PosRef = "aaShowRef", PosActual = "aaShowActual";
        private const int MaxFeeders = 2, MaxLasers = 4, MaxPumps = 5;      // what the trial's dials run to: the stock reactor's sockets

        private static GameObject holder, template;

        // ---- widgets
        private GUI7Seg segOutput, segPellets, segPulse, segThrust, segExhaust, segHe3, segAblation, segCryo;
        private GUILamp lampLive, lampSim, lampSafety, lampCooling, lampCap, lampReg, lampAlarm;
        private GUILedMeter ledLiner, ledCoil, ledXRay;
        private GUIKnob knobMode;
        private DragKnob knobFeeders, knobLasers, knobPumps;
        private Toggle btnDegauss, btnRef, btnActual;
        private readonly Toggle[] btnView = new Toggle[4];
        private static readonly string[] ViewNames = { "btnCycle", "btnOrder", "btnPerf", "btnThermal" };
        private Slider sldRate;
        private TMP_Text lblNote;
        private TubeGraphic tube;

        // ---- where the trial's controls stand. They reach nothing but the trial: the plant is set at the reactor panel.
        private bool sim, showRef = true, showActual;
        private int view;
        private int posRate = 3, posFeeders = 1, posLasers = 1, posPumps = 1;
        private bool quiet;
        private float next, noteUntil;
        private string note = "";

        protected override void Awake()
        {
            base.Awake();
            Transform t = transform;
            segOutput = Get<GUI7Seg>(t, "plLeft/segOutput"); segPellets = Get<GUI7Seg>(t, "plLeft/segPellets"); segPulse = Get<GUI7Seg>(t, "plLeft/segPulse");
            segThrust = Get<GUI7Seg>(t, "plRight/segThrust"); segExhaust = Get<GUI7Seg>(t, "plRight/segExhaust"); segHe3 = Get<GUI7Seg>(t, "plRight/segHe3");
            segAblation = Get<GUI7Seg>(t, "plHeat/segAblation"); segCryo = Get<GUI7Seg>(t, "plHeat/segCryo");
            lampLive = Get<GUILamp>(t, "plTop/lampLive"); lampSim = Get<GUILamp>(t, "plTop/lampSim");
            lampSafety = Get<GUILamp>(t, "plTop/lampSafety"); lampCooling = Get<GUILamp>(t, "plTop/lampCooling");
            lampCap = Get<GUILamp>(t, "plTop/lampCap"); lampReg = Get<GUILamp>(t, "plTop/lampReg"); lampAlarm = Get<GUILamp>(t, "plTop/lampAlarm");
            ledLiner = Get<GUILedMeter>(t, "plHeat/ledLiner"); ledCoil = Get<GUILedMeter>(t, "plHeat/ledCoil"); ledXRay = Get<GUILedMeter>(t, "plHeat/ledXRay");
            knobMode = Get<GUIKnob>(t, "plTop/knobMode");
            knobFeeders = Get<DragKnob>(t, "plCtrl/knobFeeders"); knobLasers = Get<DragKnob>(t, "plCtrl/knobLasers"); knobPumps = Get<DragKnob>(t, "plCtrl/knobPumps");
            btnDegauss = Get<Toggle>(t, "plTube/btnDegauss"); btnRef = Get<Toggle>(t, "plTube/btnRef"); btnActual = Get<Toggle>(t, "plTube/btnActual");
            for (int i = 0; i < 4; i++)
            {
                int which = i;
                btnView[i] = Get<Toggle>(t, "plTube/" + ViewNames[i]);
                if (btnView[i] != null) btnView[i].onValueChanged.AddListener(on => Guard(() => { if (!quiet) { view = which; Keep(PosView, view); Press(); } }));
            }
            if (btnRef != null) btnRef.onValueChanged.AddListener(on => Guard(() => { if (!quiet) { showRef = on; Keep(PosRef, on ? 1 : 0); } }));
            if (btnActual != null) btnActual.onValueChanged.AddListener(on => Guard(() => { if (!quiet) { showActual = on; Keep(PosActual, on ? 1 : 0); } }));
            sldRate = Get<Slider>(t, "plCtrl/sldRate");
            lblNote = Get<TMP_Text>(t, "plCtrl/lblNote");
            tube = Get<TubeGraphic>(t, "plTube/screen/tube");

            if (sldRate != null) { sldRate.wholeNumbers = true; sldRate.minValue = 0f; sldRate.maxValue = 3f; }
            if (knobMode != null) knobMode.Callback = state => Guard(() => SetMode(state == 1));
            Dial(knobFeeders, MaxFeeders, n => { posFeeders = n; Keep(PosFeeders, n); });
            Dial(knobLasers, MaxLasers, n => { posLasers = n; Keep(PosLasers, n); });
            Dial(knobPumps, MaxPumps, n => { posPumps = n; Keep(PosPumps, n); });
            if (sldRate != null) sldRate.onValueChanged.AddListener(v => Guard(() => { if (!quiet) { posRate = Mathf.Clamp(Mathf.RoundToInt(v), 0, 3); Keep(PosRate, posRate); } }));
            if (btnDegauss != null) btnDegauss.onValueChanged.AddListener(on => Guard(() => { if (on) { Release(btnDegauss); if (tube != null && tube.Degauss()) Thunk(); } }));
        }

        /// <summary>The four view buttons are one selector: the view in hand stays in, the others spring out.</summary>
        private void Press()
        {
            bool was = quiet; quiet = true;
            try { for (int i = 0; i < 4; i++) if (btnView[i] != null && btnView[i].isOn != (i == view)) btnView[i].isOn = i == view; }
            finally { quiet = was; }
        }

        // The game's knob picture at rest points a little above the low-left diagonal the dials' first mark stands on: turned back by this much, it points at the mark.
        private const float KnobZero = 28f;

        /// <summary>A dial that counts from 1 to most, in whole parts.</summary>
        private void Dial(DragKnob knob, int most, Action<int> set)
        {
            if (knob == null) return;
            knob.Steps = most; knob.Sweep = 45f * (most - 1); knob.Zero = KnobZero;
            knob.Changed = v => Guard(() => { if (!quiet) set(1 + Mathf.RoundToInt(v * (most - 1))); });
        }

        private static void Turn(DragKnob knob, int most, int n) { if (knob != null) { knob.Steps = most; knob.Sweep = 45f * (most - 1); knob.Zero = KnobZero; knob.Set(most > 1 ? (n - 1) / (float)(most - 1) : 0f); } }

        private static T Get<T>(Transform root, string path) where T : Component
        {
            Transform t = root.Find(path);
            return t != null ? t.GetComponent<T>() : null;
        }

        private void Guard(Action act)
        {
            try { act(); }
            catch (Exception e) { Report.Once("Reactor engineering control failed", e); }
        }

        /// <summary>A push button: it goes in and comes straight back.</summary>
        private void Release(Toggle button)
        {
            if (button == null) return;
            bool was = quiet; quiet = true;
            try { button.isOn = false; }
            finally { quiet = was; }
        }

        public override void Init(CondOwner coSelf, Dictionary<string, string> dict, string coKey)
        {
            base.Init(coSelf, dict, coKey);
            strFriendlyName = Title;
            foreach (GUI7Seg seg in new[] { segOutput, segPellets, segPulse, segThrust, segExhaust, segHe3, segAblation, segCryo })
                if (seg != null) seg.State = GUI7Seg.STATE_ON;
            foreach (GUILedMeter led in new[] { ledLiner, ledCoil, ledXRay }) if (led != null) led.SetState(GUILedMeter.STATE_ON);

            // The trial's controls are found where they were left. Never touched before, they stand at what the ship has fitted.
            TorchDrive.Rec rec = Plant;
            int f0 = 1, l0 = 1, p0 = 1;
            if (rec != null)
            {
                f0 = Mathf.Clamp(rec.Reading.FeedersFitted, 1, MaxFeeders); l0 = Mathf.Clamp(rec.Reading.LasersFitted, 1, MaxLasers); p0 = Mathf.Clamp(rec.Reading.PumpsFitted, 1, MaxPumps);
            }
            posFeeders = (int)Kept(PosFeeders, f0, 1, MaxFeeders); posLasers = (int)Kept(PosLasers, l0, 1, MaxLasers); posPumps = (int)Kept(PosPumps, p0, 1, MaxPumps);
            posRate = (int)Kept(PosRate, 3.0, 0.0, 3.0);
            sim = Kept(PosMode, 0.0, 0.0, 1.0) >= 0.5;
            view = (int)Kept(PosView, 0.0, 0.0, 3.0);
            showRef = Kept(PosRef, 1.0, 0.0, 1.0) >= 0.5; showActual = Kept(PosActual, 0.0, 0.0, 1.0) >= 0.5;
            Press();
            quiet = true;
            try
            {
                if (btnRef != null) btnRef.isOn = showRef;
                if (btnActual != null) btnActual.isOn = showActual;
                if (sldRate != null) sldRate.value = posRate;
                Turn(knobFeeders, MaxFeeders, posFeeders); Turn(knobLasers, MaxLasers, posLasers); Turn(knobPumps, MaxPumps, posPumps);
                if (knobMode != null) knobMode.SetStateSilent(sim ? 1 : 0);
                if (btnDegauss != null) btnDegauss.isOn = false;
            }
            finally { quiet = false; }

            // A tube opened beside a burning torch is found bowed by its field. Idling does not do it.
            Ship ship = Vessel;
            if (tube != null) tube.Gauss(ship != null && rec != null && TorchDrive.LiveOutput(ship, rec) > 0.001 ? 1f : 0f);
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

        // ---------------------------------------------------------------- the plant, the selector and the transfer

        private Ship Vessel { get { CondOwner co = COSelf; return co != null ? co.ship : null; } }

        private TorchDrive.Rec Plant { get { Ship ship = Vessel; return ship != null ? TorchDrive.ForShip(ship) : null; } }

        private Dictionary<string, string> Map
        {
            get
            {
                CondOwner co = COSelf;
                Dictionary<string, string> map;
                return co != null && co.mapGUIPropMaps != null && co.mapGUIPropMaps.TryGetValue(Key, out map) ? map : null;
            }
        }

        /// <summary>Notes where a control stands. It goes with the reactor into the save, and reaches nothing else.</summary>
        private void Keep(string key, double value)
        {
            Dictionary<string, string> map = Map;
            if (map != null) map[key] = value.ToString("0.####", CultureInfo.InvariantCulture);
        }

        private double Kept(string key, double fallback, double min, double max)
        {
            Dictionary<string, string> map = Map;
            string text; double v;
            if (map == null || !map.TryGetValue(key, out text) || !double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || double.IsNaN(v)) return fallback;
            return Math.Max(min, Math.Min(max, v));
        }

        private void SetMode(bool toSim)
        {
            if (quiet) return;
            sim = toSim;                // nothing else moves: the controls stay where they are
            Keep(PosMode, sim ? 1.0 : 0.0);
            Refresh();
        }

        // The degauss sound: one recording carried inside the plugin, played flat (it is the panel, not a place in the ship).
        private static AudioClip thunk; private static bool thunkTried;
        private AudioSource speaker;

        private void Thunk()
        {
            if (!thunkTried)
            {
                thunkTried = true;
                try
                {
                    using (System.IO.Stream stream = typeof(TorchPanel).Assembly.GetManifestResourceStream("degauss.wav"))
                    {
                        if (stream != null)
                        {
                            byte[] raw = new byte[stream.Length];
                            int got = 0; while (got < raw.Length) { int n = stream.Read(raw, got, raw.Length - got); if (n <= 0) break; got += n; }
                            // 16-bit mono PCM: find the "data" chunk and read it as samples.
                            int rate = BitConverter.ToInt32(raw, 24), at = 12;
                            while (at + 8 <= raw.Length && !(raw[at] == 'd' && raw[at + 1] == 'a' && raw[at + 2] == 't' && raw[at + 3] == 'a')) at += 8 + BitConverter.ToInt32(raw, at + 4);
                            if (at + 8 <= raw.Length)
                            {
                                int count = Math.Min(BitConverter.ToInt32(raw, at + 4), raw.Length - at - 8) / 2;
                                float[] samples = new float[count];
                                for (int i = 0; i < count; i++) samples[i] = BitConverter.ToInt16(raw, at + 8 + i * 2) / 32768f;
                                thunk = AudioClip.Create("AdAsperaDegauss", count, 1, rate, false);
                                thunk.SetData(samples, 0);
                            }
                        }
                    }
                }
                catch (Exception e) { Report.Once("Degauss sound could not be read", e); }
            }
            if (thunk == null) return;
            float volume = 0.6f;
            if (speaker == null)
            {
                // Set up as the game sets up its own panel sounds: flat, and on the mixer group its knob click uses,
                // so the player's volume settings and the game's own muting reach it.
                speaker = gameObject.AddComponent<AudioSource>(); speaker.playOnAwake = false; speaker.spatialBlend = 0f; speaker.dopplerLevel = 0f;
                try
                {
                    JsonAudioEmitter like = DataHandler.GetAudioEmitter("ShipUIKnobFocus");
                    UnityEngine.Audio.AudioMixerGroup group;
                    if (like != null && like.strMixerName != null && AudioManager.am != null && AudioManager.MixerGroups.TryGetValue(like.strMixerName, out group)) speaker.outputAudioMixerGroup = group;
                }
                catch (Exception e) { Report.Once("Degauss sound could not join the game's mixer", e); }
            }
            if (AudioManager.bShutdown) return;
            speaker.PlayOneShot(thunk, volume);
        }

        private void Say(string text) { note = text; noteUntil = Time.unscaledTime + 4f; }

        // ---------------------------------------------------------------- the instruments

        private void Refresh()
        {
            Ship ship = Vessel;
            TorchDrive.Rec rec = Plant;
            if (ship == null || rec == null) return;
            PlantConfig cfg = TorchDrive.PlantCfg;
            double mass = TorchDrive.DriveMass(ship);
            bool safety = !rec.SafetyOff;

            // The running plant, always worked out: the alarm repeater reads it in either mode.
            TorchRate liveRate = TorchDrive.LiveRate(ship, rec);
            PlantOutput live = TorchPlant.Evaluate(rec.Plant, liveRate, cfg);
            CondOwner reactor = COSelf;
            double wall = reactor != null ? reactor.GetCondAmount("StatICABLWall") : 1.0;
            bool alarm = (liveRate != TorchRate.Standby && live.CryoLoad > 1.0 + 1e-9) || wall >= 25.0;

            PlantFit fit; TorchRate asked, run; PlantOutput o;
            int feedersShown, feedersOn, lasersShown, lasersOn, pumpsShown, pumpsOn;
            if (sim)
            {
                // The trial: new stock parts in the numbers dialled, on this ship at its present mass, under the safety as it stands.
                fit = PlantFit.Stock(posFeeders, posLasers, posPumps);
                asked = (TorchRate)posRate;
                run = TorchPlant.Allowed(fit, asked, mass, TorchDrive.CrewGees, safety, cfg);
                feedersShown = feedersOn = posFeeders; lasersShown = lasersOn = posLasers; pumpsShown = pumpsOn = posPumps;
            }
            else
            {
                fit = rec.Plant;
                asked = TorchDrive.OnCourse(ship) ? liveRate : TorchDrive.RateFor(rec.Lever, rec.Plant);
                run = liveRate;
                feedersShown = Math.Min(rec.Reading.FeedersFitted, 8); feedersOn = fit.Feeders != null ? fit.Feeders.Length : 0;
                lasersShown = Math.Min(rec.Reading.LasersFitted, 8); lasersOn = fit.Lasers != null ? fit.Lasers.Length : 0;
                pumpsShown = Math.Min(rec.Reading.PumpsFitted, 8); pumpsOn = (int)Math.Round(fit.Cooling);
            }
            o = TorchPlant.Evaluate(fit, run, cfg);
            PlantOutput want = TorchPlant.Evaluate(fit, asked, cfg);
            bool firing = run != TorchRate.Standby && o.Thrust > 0.0;
            double load = double.IsInfinity(o.CryoLoad) ? 9.99 : o.CryoLoad;
            double baseShare = double.IsInfinity(o.BaseLoad) ? 9.99 : o.BaseLoad, headShare = double.IsInfinity(o.HeadLoad) ? 9.99 : o.HeadLoad;
            double share = run == TorchRate.Full ? 100.0 : (run == TorchRate.Half ? 50.0 : (run == TorchRate.Quarter ? 25.0 : 0.0));

            Set(segOutput, firing ? share : 0.0); Set(segPellets, firing ? o.PelletRate : 0.0); Set(segPulse, o.Valid ? o.Ignition : 0.0);
            Set(segThrust, o.Thrust / 1e6); Set(segExhaust, o.ExhaustSpeed / 1000.0); Set(segHe3, o.He3 * 3600.0);
            Set(segAblation, TorchPlant.Gees(o, mass)); Set(segCryo, Math.Min(999.0, Math.Round(load * 100.0)));
            Meter(ledCoil, baseShare / MeterFull); Meter(ledXRay, headShare / MeterFull);
            // The liner itself, never moved by a trial: empty when new, filling as it wears.
            Meter(ledLiner, Math.Max(0.0, wall - 1.0) / 100.0);

            // The windows light for what stands between the rate asked for and the rate given, or makes the build unworkable.
            bool stepped = asked != TorchRate.Standby && run != asked;
            bool hot = asked != TorchRate.Standby && want.CryoLoad > 1.0 + 1e-9;
            int capHeads = (int)Math.Floor(rec.Plant.HeadsPowered + 1e-9), regFeeders = (int)Math.Floor(rec.Plant.FeedersSupplied + 1e-9);
            double limitG = safety ? Math.Min(TorchDrive.CrewGees, rec.Plant.SafetyGees) : TorchDrive.CrewGees;
            Lamp(lampSafety, stepped && TorchPlant.Gees(want, mass) > limitG);        // held for acceleration: the safety's figure, or the crew's ceiling with it off
            Lamp(lampCooling, hot);
            Lamp(lampCap, Math.Min(lasersOn, cfg.HeadsPerFeeder * feedersOn) > capHeads);      // heads that have a feeder to strike for and no capacitor; in a trial, more than this ship's capacitors could power
            Lamp(lampReg, feedersOn > regFeeders || !o.Valid);
            Lamp(lampLive, !sim); Lamp(lampSim, sim); Lamp(lampAlarm, alarm);

            Text(lblNote, "");        // a panel does not write sentences: the windows above say what is holding the rate

            if (tube != null)
            {
                TubeScene scene = new TubeScene
                {
                    View = view, Trial = sim, Rate = run,
                    Feeders = Math.Max(feedersShown, feedersOn), FeedersOn = feedersOn,
                    Lasers = Math.Max(lasersShown, lasersOn), LasersLit = o.HeadsLit,
                    Capacitors = sim ? (posLasers + 1) / 2 : rec.Reading.CapacitorsFitted, Regulators = sim ? 1 : rec.Reading.RegulatorsFitted,
                    Pumps = Math.Max(pumpsShown, pumpsOn), PumpsOn = pumpsOn,
                    Burning = sim || (double.IsNaN(rec.CoreBefore) ? rec.CoreWas : rec.CoreBefore) >= TorchDrive.CoreReady,          // a lit plant turns over even at STANDBY; a cold one stands still
                    Rows = Rows(fit, cfg),
                    Ref = showRef ? Rows(PlantFit.Stock(2, 2, 2), cfg) : null,     // the factory plant: two feeders, two heads, two pumps
                    Actual = showActual ? Rows(rec.Plant, cfg) : null,
                };
                tube.Show(scene);
            }
        }

        private static PlantOutput[] Rows(PlantFit fit, PlantConfig cfg)
        {
            PlantOutput[] rows = new PlantOutput[4];
            for (int i = 0; i < 4; i++) rows[i] = TorchPlant.Evaluate(fit, (TorchRate)i, cfg);
            return rows;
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

        private static void Meter(GUILedMeter led, double share)
        {
            if (led != null) led.SetValue((float)Math.Max(0.0, Math.Min(1.0, double.IsNaN(share) ? 0.0 : share)));
        }

        private static void Lamp(GUILamp lamp, bool on) { if (lamp != null) lamp.State = on ? GUILamp.STATE_ON : GUILamp.STATE_OFF; }

        private static void Text(TMP_Text label, string text) { if (label != null && label.text != text) label.text = text; }

        private static void Tint(Image image, Color color) { if (image != null && image.color != color) image.color = color; }

        // ---------------------------------------------------------------- building the screen from the game's own parts

        private static readonly Color Phosphor = new Color(1f, 0.73f, 0.24f, 1f);
        private const float CtrlW = 603f, CtrlH = 214f;
        private const float SliderX = 52f, SliderY = 24f, SliderTall = 124f;
        private const float SliderLow = SliderY + SliderTall * 0.12f, SliderHigh = SliderY + SliderTall * 0.88f;        // where the handle's travel ends, near enough

        /// <summary>A fixed legend, Chinese over English, as the Sulaiman panels beside it are engraved.</summary>
        private static string Z(string zh, string en) { return Han(zh) + "\n" + en; }

        private static TMP_FontAsset legendFont;
        private static readonly HashSet<char> missing = new HashSet<char>();

        /// <summary>
        /// The panel font does not carry every character. Alternatives are given separated by '|', best first;
        /// the first the font can draw whole is used, and what it could not draw goes in the log once.
        /// </summary>
        internal static string Han(string options)
        {
            string[] each = options.Split('|');
            if (legendFont == null) return each[0];
            foreach (string option in each)
            {
                bool whole = true;
                foreach (char ch in option)
                {
                    bool has = true;
                    try { has = ch < 0x2E80 || legendFont.HasCharacter(ch, true); } catch (Exception) { }
                    if (!has) { whole = false; if (missing.Add(ch)) Plugin.Log.LogInfo("Reactor engineering screen: the panel font has no '" + ch + "' (U+" + ((int)ch).ToString("X4") + ")."); }
                }
                if (whole) return option;
            }
            return each[each.Length - 1];
        }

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
            private const float FaceLo = 0.22f, FaceHi = 0.78f;        // the lit face of the stock key, less a hair: its own legend sits at 0.218 to 0.782

            public Transform Root, Plate, Seg, Label, Small, LampGreen, LampRed, LampWhite, LedRow, Slider, LitButton, Knob, KnobBase, Rocker;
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
                Words("cap" + name, caption, x - 10f, y + 46f, 201f, 34f, true);
                Copy(Seg, name, x, y, 181f, 44f);
            }

            public void Light(Transform source, string name, string text, float x, float y, float w = 86f)
            {
                Transform t = Copy(source, name, x, y, w, 46f);
                TMP_Text label = t.GetComponentInChildren<TMP_Text>(true);
                if (label != null) { label.text = text; label.enableWordWrapping = true; }
            }

            public Toggle Button(string name, string text, float x, float y, float w = 67f, float h = 68f)
            {
                Transform t = Copy(LitButton, name, x, y, w, h);
                Toggle toggle = t.GetComponent<Toggle>();
                if (toggle != null) toggle.onValueChanged = new Toggle.ToggleEvent();       // nothing of the stock panel's rides along
                foreach (TMP_Text label in t.GetComponentsInChildren<TMP_Text>(true)) Fit(label, text);
                return toggle;
            }

            /// <summary>
            /// A key's legend, kept to its face. The key's picture is stretched whole, so its side posts and top and bottom bars
            /// scale with the key: the lit face between them is always about the middle 56% each way, whatever the key's shape.
            /// The legend is given that face less a hair, never more, and shrinks to fit it. The stock floor of 9 is too big for
            /// two lines on a low key, and that, not the window, is what ran them off the bottom before.
            /// </summary>
            private static void Fit(TMP_Text label, string text)
            {
                RectTransform lr = label.rectTransform;
                lr.anchorMin = new Vector2(FaceLo, FaceLo); lr.anchorMax = new Vector2(FaceHi, FaceHi);
                lr.offsetMin = Vector2.zero; lr.offsetMax = Vector2.zero;
                label.margin = Vector4.zero;
                label.text = text;
                label.enableWordWrapping = false;           // lines break only where the legend says; never inside a word
                label.enableAutoSizing = true; label.fontSizeMin = 4f; label.fontSizeMax = 36f;
                label.overflowMode = TextOverflowModes.Overflow;
                label.alignment = TextAlignmentOptions.Center;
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

            /// <summary>A block on the plate in hand, in the plate's own units.</summary>
            public RectTransform Mark(string name, Color color, float x, float y, float w, float h)
            {
                return Block(At, name, color, x / Pw, y / Ph, (x + w) / Pw, (y + h) / Ph);
            }

            /// <summary>An engraved tick: a sliver standing out from a centre at an angle.</summary>
            public void Tick(string name, float cx, float cy, float radius, float degrees, float length, Color color)
            {
                GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(At, false);
                go.GetComponent<Image>().color = color; go.GetComponent<Image>().raycastTarget = false;
                RectTransform rt = (RectTransform)go.transform;
                float a = degrees * Mathf.Deg2Rad, r = radius + length * 0.5f;
                Vector2 at = new Vector2((cx + Mathf.Cos(a) * r) / Pw, (cy + Mathf.Sin(a) * r) / Ph);
                rt.anchorMin = at; rt.anchorMax = at; rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(length, 2f); rt.anchoredPosition = Vector2.zero;
                rt.localRotation = Quaternion.Euler(0f, 0f, degrees);
            }
        }

        private static readonly Color Engraved = new Color(0.82f, 0.82f, 0.78f, 1f);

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
                Knob = root.Find("pnlPower/knobBus"), KnobBase = root.Find("pnlPower/bmpBusBase"), Rocker = root.Find("pnlPower/chkMHDOn"),
            };
            if (kit.Plate == null || kit.Seg == null || kit.Label == null || kit.Small == null || kit.LampGreen == null || kit.LampRed == null || kit.LampWhite == null
                || kit.LedRow == null || kit.Slider == null || kit.LitButton == null || kit.Knob == null || kit.KnobBase == null || kit.Rocker == null)
            {
                Plugin.Log.LogWarning("Reactor engineering screen: the reactor panel is not laid out as expected, so the screen was not built.");
                UnityEngine.Object.DestroyImmediate(copy);
                return null;
            }
            TMP_Text sample = kit.Small.GetComponent<TMP_Text>();
            legendFont = sample != null ? sample.font : null;
            List<GameObject> originals = new List<GameObject>();
            for (int i = 0; i < root.childCount; i++) originals.Add(root.GetChild(i).gameObject);

            // ---- upper strip: the mode selector, what is cutting output, and the ship's own alarm. The middle is left to the game's PAUSE.
            kit.Panel("plTop", 0f, 536f, W, 80f);
            kit.Words("capMode", Han("运行模式|模式") + " / MODE", 20f, 60f, 330f, 18f, true);
            kit.Words("capLive", Z("实时", "LIVE"), 4f, 22f, 50f, 32f, true, TextAlignmentOptions.Right);
            kit.Copy(kit.KnobBase, "baseMode", 61f, 3f, 52f, 52f);
            Transform mode = kit.Copy(kit.Knob, "knobMode", 58f, 0f, 58f, 58f);
            GUIKnob selector = mode.GetComponent<GUIKnob>();
            if (selector != null)
            {
                // The power-bus knob has three positions: off low on the left, then up-left, then up-right. The upper two are LIVE and SIM.
                if (selector.aStates != null && selector.aStates.Length >= 3) selector.aStates = new[] { selector.aStates[1], selector.aStates[2] };
                selector.bWrap = true;
            }
            kit.Words("capSim", Z("模拟|仿真|试算|测试", "SIM"), 120f, 22f, 50f, 32f, true, TextAlignmentOptions.Left);
            kit.Light(kit.LampGreen, "lampLive", Z("实时", "LIVE"), 178f, 6f, 78f);
            kit.Light(kit.LampWhite, "lampSim", Z("模拟|仿真|试算|测试", "SIM"), 262f, 6f, 78f);
            kit.Words("capHeld", Han("输出限制") + " / RATE LIMIT", 640f, 60f, 212f, 18f, true);      // clear of the game's PAUSE, which sits over the middle
            kit.Light(kit.LampWhite, "lampSafety", Z("安全", "SAFETY"), 420f, 6f, 102f);
            kit.Light(kit.LampWhite, "lampCooling", Z("冷却", "COOLING"), 530f, 6f, 102f);
            kit.Light(kit.LampWhite, "lampCap", Z("电容", "CAPACITOR"), 640f, 6f, 102f);
            kit.Light(kit.LampWhite, "lampReg", Z("调节器", "REGULATOR"), 750f, 6f, 102f);
            kit.Words("capAlarm", Han("实机报警|报警") + " / LIVE ALARM", 1020f, 60f, 180f, 18f, true);
            kit.Light(kit.LampRed, "lampAlarm", Z("报警", "ALARM"), 1067f, 6f);

            // ---- left of the tube: what goes in
            kit.Panel("plLeft", 0f, 222f, 232f, 310f);
            kit.Display("segOutput", Z("档位", "RATE  %"), 25f, 212f);
            kit.Display("segPellets", Z("供料", "PELLET RATE  /S"), 25f, 114f);
            kit.Display("segPulse", Z("点火功率|点火", "IGNITION  HEADS/PELLET"), 25f, 16f);

            // ---- the tube, and the degauss button let into its bezel
            kit.Panel("plTube", 236f, 222f, 739f, 310f);
            RectTransform screen = kit.Block(kit.At, "screen", new Color(0.035f, 0.027f, 0.018f, 1f), 0.02f, 0.152f, 0.98f, 0.955f);      // above the row of view buttons
            // The glow goes under the picture: blurred copies of it, wide then close. The tube fills them in; until it does they are off.
            foreach (string layer in new[] { "glowWide0", "glowTight0" })
            {
                GameObject glowGo = new GameObject(layer, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
                glowGo.transform.SetParent(screen, false);
                RectTransform grt = (RectTransform)glowGo.transform;
                grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one; grt.offsetMin = Vector2.zero; grt.offsetMax = Vector2.zero;
                RawImage shown = glowGo.GetComponent<RawImage>();
                shown.raycastTarget = false; shown.enabled = false;
            }
            GameObject tubeGo = new GameObject("tube", typeof(RectTransform), typeof(CanvasRenderer), typeof(TubeGraphic));
            tubeGo.transform.SetParent(screen, false);
            RectTransform trt = (RectTransform)tubeGo.transform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            tubeGo.GetComponent<TubeGraphic>().raycastTarget = false;
            // The row under the glass: which view, what to compare with, and the degauss button. The tube writes its own lettering.
            // Chinese over English, as the lamps above them; the key's own fitting keeps both lines inside its face.
            string[] caps = { Z("循环", "CYCLE"), Z("顺序", "ORDER"), Z("性能", "PERF"), Z("热负荷|热量", "THERMAL"), Z("基准|标准", "REF"), Z("实装|实际", "ACTUAL"), Z("消磁", "DEGAUSS") };
            string[] names = { "btnCycle", "btnOrder", "btnPerf", "btnThermal", "btnRef", "btnActual", "btnDegauss" };
            float bx = 16f;
            for (int i = 0; i < names.Length; i++)
            {
                kit.Button(names[i], caps[i], bx, 6f, 86f, 36f);
                bx += 86f + (i == 3 || i == 5 ? 34f : 6f);
            }

            // ---- right of the tube: what comes out
            kit.Panel("plRight", 979f, 222f, 232f, 310f);
            kit.Display("segThrust", Z("推力", "THRUST  MN"), 25f, 212f);
            kit.Display("segExhaust", Z("排气速度", "EXHAUST  KM/S"), 25f, 114f);
            kit.Display("segHe3", Z("燃料流量", "He3  KG/H"), 25f, 16f);

            // ---- below, left: heat against the cooling on hand, and the liner
            kit.Panel("plHeat", 0f, 4f, 604f, 214f);
            kit.Words("ttl", Han("热负荷") + " / THERMAL LOAD", 100f, 188f, 404f, 20f);
            kit.Words("capCoil", Z("基础热负荷|基础负荷", "BASE HEAT"), 16f, 138f, 112f, 34f, true, TextAlignmentOptions.Left);
            kit.Copy(kit.LedRow, "ledCoil", 132f, 148f, 262f, 14f);
            kit.Words("capXRay", Z("激光热负荷|激光负荷", "HEAD HEAT"), 16f, 96f, 112f, 34f, true, TextAlignmentOptions.Left);
            kit.Copy(kit.LedRow, "ledXRay", 132f, 106f, 262f, 14f);
            kit.Mark("divA", new Color(0.3f, 0.3f, 0.3f, 1f), 402f, 96f, 1f, 80f);
            kit.Words("capCryo", Z("冷却负荷", "CRYO LOAD  %"), 404f, 146f, 196f, 34f, true);
            kit.Copy(kit.Seg, "segCryo", 412f, 100f, 181f, 44f);
            kit.Mark("divB", new Color(0.3f, 0.3f, 0.3f, 1f), 16f, 88f, 572f, 1f);
            kit.Words("capLiner", Z("内衬磨损", "LINER WEAR"), 16f, 36f, 112f, 34f, true, TextAlignmentOptions.Left);
            kit.Copy(kit.LedRow, "ledLiner", 132f, 46f, 262f, 14f);
            kit.Mark("divC", new Color(0.3f, 0.3f, 0.3f, 1f), 402f, 8f, 1f, 74f);
            kit.Words("capAbl", Z("加速度", "ACCEL  G"), 404f, 52f, 196f, 34f, true);
            kit.Copy(kit.Seg, "segAblation", 412f, 6f, 181f, 44f);

            // ---- below, right: the engineer's controls
            kit.Panel("plCtrl", 608f, 4f, CtrlW, CtrlH);
            // TRIAL RATE: the lever, as on the reactor panel, but reaching only the trial.
            kit.Words("capRate", Z("试算档位|档位", "SIM RATE"), 6f, 172f, 140f, 36f, true);
            Transform fader = kit.Copy(kit.Slider, "sldRate", SliderX, SliderY, 46f, SliderTall);
            Slider slider = fader.GetComponent<Slider>();
            if (slider != null) slider.onValueChanged = new Slider.SliderEvent();
            string[] rates = { "STBY", "1/4", "1/2", "FULL" };
            for (int i = 0; i < 4; i++)
            {
                float y = SliderLow + (SliderHigh - SliderLow) * i / 3f;
                kit.Mark("tick" + i, Engraved, 104f, y - 1f, 10f, 2f);
                kit.Words("num" + i, rates[i], 116f, y - 8f, 40f, 16f, true, TextAlignmentOptions.Left);
            }
            kit.Mark("div1", new Color(0.3f, 0.3f, 0.3f, 1f), 158f, 16f, 1f, 180f);

            // The trial build: three dials that count parts. They turn in either mode and reach nothing but the trial.
            string[] dialNames = { "knobFeeders", "knobLasers", "knobPumps" };
            string[] dialCaps = { Z("供料器", "FEEDERS"), Z("激光器", "LASERS"), Z("低温泵|冷却泵", "CRYO PUMPS") };
            int[] dialMost = { MaxFeeders, MaxLasers, MaxPumps };
            for (int d = 0; d < 3; d++)
            {
                float left = 160f + d * 147f, kx = left + 73f, ky = 84f;
                kit.Words("cap" + dialNames[d], dialCaps[d], left + 3f, 172f, 140f, 36f, true);
                float sweep = 45f * (dialMost[d] - 1);
                for (int i = 0; i < dialMost[d]; i++)
                {
                    float deg = 225f - sweep * i / Mathf.Max(1, dialMost[d] - 1), a = deg * Mathf.Deg2Rad;
                    kit.Tick("arc" + d + "_" + i, kx, ky, 40f, deg, 8f, Engraved);
                    kit.Words("n" + d + "_" + i, (i + 1).ToString(), kx + Mathf.Cos(a) * 60f - 10f, ky + Mathf.Sin(a) * 60f - 8f, 20f, 16f, true);
                }
                kit.Copy(kit.KnobBase, "base" + d, kx - 30f, ky - 30f, 60f, 60f);
                Transform dial = kit.Copy(kit.Knob, dialNames[d], kx - 34f, ky - 34f, 68f, 68f);
                GUIKnob stockKnob = dial.GetComponent<GUIKnob>();
                if (stockKnob != null)
                {
                    Image face = dial.GetComponent<Image>();
                    if (face != null && stockKnob.aStates != null && stockKnob.aStates.Length > 0) face.sprite = stockKnob.aStates[0];      // the one that points low and left: the first position
                    UnityEngine.Object.DestroyImmediate(stockKnob);
                }
                dial.gameObject.AddComponent<DragKnob>();
                if (d < 2) kit.Mark("div" + (d + 2), new Color(0.3f, 0.3f, 0.3f, 1f), left + 146f, 16f, 1f, 180f);
            }
            TMP_Text noteLabel = kit.Words("lblNote", "", 160f, 4f, 438f, 18f, true);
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
                if (!Plugin.NewTorch.Value || !Plugin.TorchPanelOn.Value || !TorchDrive.FixedRates) return;      // the screen is the fixed-rate plant's; the old drive has none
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
                if (coSelf == null || dict == null || strCOKey == null || coSelf.mapGUIPropMaps == null || TorchFit.OnRail(coSelf) || TorchFit.OnRing(coSelf)) return;       // a rail reactor and a ring have their own: RailPanels, RingPanels
                if (coSelf.ship == null || TorchDrive.ForShip(coSelf.ship) == null)        // only ships on the new drive
                {
                    // A save that has gone back to the game's drive: take the tab to our screen off again.
                    string right;
                    if (!TorchSwitch.On && dict.TryGetValue("strGUIPrefabRight", out right) && right == Key) dict["strGUIPrefabRight"] = "";
                    return;
                }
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

    /// <summary>
    /// A knob that turns smoothly, for the trial throttle: the game's own turn in fixed steps. Drag across or
    /// up to turn it clockwise. It keeps a share of its sweep, 0 to 1, and tells whoever asked.
    /// </summary>
    internal sealed class DragKnob : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public float Sweep = 270f;         // degrees from first position to last
        public int Steps;                  // 0 or 1: turns smoothly. More: that many positions, and it clicks between them
        public float Zero;                 // degrees the picture is turned at its first position, to square its pointer with the scale
        private float value, raw;
        public Action<float> Changed;

        public float Value { get { return value; } }

        public void Set(float share)
        {
            value = Mathf.Clamp01(float.IsNaN(share) ? 0f : share);
            raw = value;
            transform.localRotation = Quaternion.Euler(0f, 0f, Zero - Sweep * value);
        }

        public void OnPointerDown(PointerEventData eventData) { }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData == null) return;
            float before = value;
            raw = Mathf.Clamp01(raw + (eventData.delta.x + eventData.delta.y) / (Steps > 1 ? 40f * (Steps - 1) : 220f));
            float held = raw;
            value = Steps > 1 ? Mathf.Round(raw * (Steps - 1)) / (Steps - 1) : raw;
            transform.localRotation = Quaternion.Euler(0f, 0f, Zero - Sweep * value);
            raw = held;
            if (value != before && Changed != null) Changed(value);
        }
    }
}
