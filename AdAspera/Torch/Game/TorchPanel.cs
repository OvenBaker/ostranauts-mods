using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AdAspera.Torch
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

        private const double MaxLow = 0.1;
        private const float MeterFull = 1.5f;                       // the heat meters' full scale, as a share of cooling
        private const string PosMax = "aaPosMax", PosPulse = "aaPosPulse", PosThrottle = "aaPosThrottle", PosMode = "aaPosMode";

        private static GameObject holder, template;

        // ---- widgets
        private GUI7Seg segOutput, segPellets, segPulse, segThrust, segExhaust, segHe3, segAblation, segCryo;
        private GUILamp lampLive, lampSim, lampSafety, lampCooling, lampCap, lampReg, lampAlarm;
        private GUILedMeter ledLiner, ledCoil, ledXRay;
        private GUIKnob knobMode;
        private DragKnob knobSim;
        private Toggle btnPulse, btnApply, btnDegauss;
        private Slider sldMax;
        private TMP_Text lblNote, lblSimMark, lblStrobe;
        private Image witMax, witOn, witOff, lens;
        private TubeGraphic tube;

        // ---- where the controls stand. Not the plant's settings: those are on the drive's record.
        private bool sim, posPulse = true;
        private double posMax = 1.4, posThrottle;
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
            knobMode = Get<GUIKnob>(t, "plTop/knobMode"); knobSim = Get<DragKnob>(t, "plCtrl/knobSim");
            btnPulse = Get<Toggle>(t, "plCtrl/btnPulse"); btnApply = Get<Toggle>(t, "plCtrl/btnApply"); btnDegauss = Get<Toggle>(t, "plTube/tab/btnDegauss");
            sldMax = Get<Slider>(t, "plCtrl/sldMax");
            lblNote = Get<TMP_Text>(t, "plCtrl/lblNote");
            lblSimMark = Get<TMP_Text>(t, "plTube/screen/lblSimMark"); lblStrobe = Get<TMP_Text>(t, "plTube/screen/lblStrobe");
            witMax = Get<Image>(t, "plCtrl/witMax"); witOn = Get<Image>(t, "plCtrl/witOn"); witOff = Get<Image>(t, "plCtrl/witOff"); lens = Get<Image>(t, "plCtrl/lens");
            tube = Get<TubeGraphic>(t, "plTube/screen/tube");

            if (sldMax != null) { sldMax.wholeNumbers = false; sldMax.minValue = 0f; sldMax.maxValue = (float)TorchDrive.Cfg.MechanicalX; }
            if (knobMode != null) knobMode.Callback = state => Guard(() => SetMode(state == 1));
            if (knobSim != null) knobSim.Changed = v => Guard(() => { if (!quiet) { posThrottle = v * TorchDrive.Cfg.MechanicalX; Keep(PosThrottle, posThrottle); } });
            if (btnPulse != null) btnPulse.onValueChanged.AddListener(on => Guard(() => { if (!quiet) { posPulse = on; Keep(PosPulse, on ? 1.0 : 0.0); } }));
            if (sldMax != null) sldMax.onValueChanged.AddListener(v => Guard(() => { if (!quiet) { posMax = Math.Round(v, 2); Keep(PosMax, posMax); } }));
            if (btnApply != null) btnApply.onValueChanged.AddListener(on => Guard(() => { if (on) Apply(); }));
            if (btnDegauss != null) btnDegauss.onValueChanged.AddListener(on => Guard(() => { if (on) { Release(btnDegauss); if (tube != null && tube.Degauss()) Thunk(); } }));
        }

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

            // The controls are found where they were left. Never touched before, they stand at the plant's own settings.
            TorchDrive.Rec rec = Plant;
            posMax = Kept(PosMax, rec != null ? rec.MaxOutput : TorchDrive.Cfg.MechanicalX, 0.0, TorchDrive.Cfg.MechanicalX);
            posPulse = Kept(PosPulse, rec == null || rec.Assist ? 1.0 : 0.0, 0.0, 1.0) >= 0.5;
            posThrottle = Kept(PosThrottle, 0.0, 0.0, TorchDrive.Cfg.MechanicalX);
            sim = Kept(PosMode, 0.0, 0.0, 1.0) >= 0.5;
            quiet = true;
            try
            {
                if (sldMax != null) sldMax.value = (float)posMax;
                if (btnPulse != null) btnPulse.isOn = posPulse;
                if (knobSim != null) knobSim.Set((float)(posThrottle / TorchDrive.Cfg.MechanicalX));
                if (knobMode != null) knobMode.SetStateSilent(sim ? 1 : 0);
                if (btnApply != null) btnApply.isOn = false;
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

        /// <summary>The ceiling the MAX OUTPUT slider is asking for. The plant will not take less than a tenth of rated.</summary>
        private double AskedMax { get { return Math.Max(MaxLow, Math.Min(TorchDrive.Cfg.MechanicalX, posMax)); } }

        private bool Waiting(TorchDrive.Rec rec) { return rec != null && (Math.Abs(AskedMax - rec.MaxOutput) > 0.004 || posPulse != rec.Assist); }

        /// <summary>Why the transfer circuit is dead this moment, or null if it is live.</summary>
        private string Blocked()
        {
            Ship ship = Vessel;
            TorchDrive.Rec rec = Plant;
            if (ship == null || rec == null) return "NO REACTOR";
            if (!sim) return "SELECT SIM";
            if (TorchDrive.OnCourse(ship)) return "COURSE ACTIVE";
            if (rec.Thrust > 0.0 || TorchDrive.LiveOutput(ship, rec) > 0.001) return "THRUST ACTIVE";
            return null;
        }

        private void Store(string key, double value)
        {
            Dictionary<string, string> map = Map;
            if (map == null) return;
            map[key] = value.ToString("0.####", CultureInfo.InvariantCulture);
        }

        /// <summary>APPLY: MAX OUTPUT and SEC. PULSE, together, and nothing else. The selector stays in SIM. An inhibited button still travels.</summary>
        private void Apply()
        {
            if (quiet) return;
            Release(btnApply);
            Ship ship = Vessel;
            TorchDrive.Rec rec = Plant;
            if (ship == null || rec == null || !Waiting(rec)) return;
            string why = Blocked();
            if (why != null) { Say(why); return; }
            Store(TorchDrive.MaxOutputKey, AskedMax);
            Store(TorchDrive.AssistKey, posPulse ? 1.0 : 0.0);
            TorchDrive.Refit(ship, rec);
            Say("SETTINGS TRANSFERRED");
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

        private static readonly Color WitnessLit = new Color(1f, 0.72f, 0.22f, 1f), WitnessDark = new Color(0.10f, 0.08f, 0.05f, 1f);
        private static readonly Color LensDark = new Color(0.09f, 0.07f, 0.04f, 1f), LensDim = new Color(0.45f, 0.30f, 0.08f, 1f), LensBright = new Color(1f, 0.80f, 0.30f, 1f);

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

            TorchHardware hw; double x, request, cap, top, health = rec.Health;
            bool safetyOff = rec.SafetyOff;
            if (sim)
            {
                hw = TorchHardware.From(rec.Hw.Lasers, 99, rec.Hw.Feeders, 99, rec.Hw.Pumps, posPulse, cfg);
                top = Math.Min(safetyOff ? cfg.MechanicalX : cfg.RatedX, AskedMax);
                cap = safetyOff || !(hw.Pumps > 0.0) ? top : TorchLedger.OutputForHeat(hw, top, 1.0, cfg);      // the safety holds it to its cooling; off, nothing does
                request = posThrottle;
                x = Math.Min(request, cap);
            }
            else
            {
                hw = rec.Hw;
                top = Math.Min(safetyOff ? cfg.MechanicalX : cfg.RatedX, rec.MaxOutput);
                cap = TorchDrive.OutputCap(rec);
                x = liveX; request = liveX;
            }
            if (TorchModel.Energy(hw) <= 0.0) x = 0.0;
            bool firing = x > 0.0;

            double e = TorchModel.Energy(hw), y = TorchModel.Feed(x, cfg);
            double thrust = TorchModel.RatedThrust(hw, cfg) * health * x;
            double pellets = TorchLedger.Pulses(hw, x, cfg);
            double pulse = TorchLedger.PelletEnergy(hw, x, cfg) * health;
            double speed = x > 0.0 && y > 0.0 ? cfg.DirectedVelocity * Math.Sqrt(e) * x / y : 0.0;
            double coil = TorchLedger.CoilHeat(hw, x, cfg), xray = TorchLedger.XRayHeat(hw, x, cfg);
            double cooling = hw.Pumps > 0.0 && x > 0.0 ? TorchLedger.Cooling(hw, x, cfg) : 0.0;
            // Both rows are a share of the cooling on hand, so their sum is the cryo load: 100 is balance, more is heat building.
            double coilShare = cooling > 0.0 ? coil / cooling : (coil > 0.0 ? 9.99 : 0.0), xrayShare = cooling > 0.0 ? xray / cooling : (xray > 0.0 ? 9.99 : 0.0);
            double load = coilShare + xrayShare;

            double heBurn = TorchLedger.He3Rate(hw, cfg) * health * y;                     // kg/s for propulsion
            double heDay = sim ? heBurn * 86400.0 + Plugin.TorchIdle.Value : rec.HeNow * 86400.0;
            double ablation = cfg.LinerHe3 > 0.0 && x > 0.0 ? 100.0 * heBurn * 3600.0 * TorchModel.LinerWear(hw, x, cfg) / cfg.LinerHe3 : 0.0;

            Set(segOutput, x * 100.0); Set(segPellets, pellets); Set(segPulse, pulse / 1e12);
            Set(segThrust, thrust / 1e6); Set(segExhaust, speed / 1000.0); Set(segHe3, heDay);
            Set(segAblation, ablation); Set(segCryo, Math.Min(999.0, Math.Round(load * 100.0)));
            Meter(ledCoil, coilShare / MeterFull); Meter(ledXRay, xrayShare / MeterFull);
            // The liner itself, never moved by a trial: empty when new, filling as it wears.
            Meter(ledLiner, Math.Max(0.0, wall - 1.0) / 100.0);

            // OUTPUT LIMIT: a window lights only while that constraint is cutting into what is being asked for.
            bool held = sim ? request > cap + 1e-6 : (cap > 0.0 && x > 0.0 && x >= cap - 0.004);
            double plotCap = TorchDrive.OutputCapPlot(rec);
            bool byCooling = (held && cap < top - 1e-6) || (!sim && TorchDrive.OnCourse(ship) && plotCap < top - 1e-6 && x > 0.0 && x >= plotCap - 0.004);
            bool bySafety = held && !byCooling && !safetyOff && (sim ? AskedMax : rec.MaxOutput) >= cfg.RatedX - 1e-9;
            Lamp(lampSafety, bySafety); Lamp(lampCooling, byCooling);
            Lamp(lampCap, false); Lamp(lampReg, false);       // capacitors and regulators are not yet a limit the drive knows
            Lamp(lampLive, !sim); Lamp(lampSim, sim); Lamp(lampAlarm, alarm);

            // Witness marks: where the plant's own settings stand, whatever the controls have been moved to.
            if (witMax != null)
            {
                float at = SliderLow + (SliderHigh - SliderLow) * (float)(rec.MaxOutput / cfg.MechanicalX);
                RectTransform rt = witMax.rectTransform;
                if (Mathf.Abs(rt.anchorMin.y - (at - 3f) / CtrlH) > 0.0005f)
                {
                    rt.anchorMin = new Vector2(rt.anchorMin.x, (at - 3f) / CtrlH); rt.anchorMax = new Vector2(rt.anchorMax.x, (at + 3f) / CtrlH);
                    rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                }
            }
            Tint(witOn, rec.Assist ? WitnessLit : WitnessDark); Tint(witOff, rec.Assist ? WitnessDark : WitnessLit);
            bool waiting = Waiting(rec);
            Tint(lens, !waiting ? LensDark : (Blocked() == null ? LensBright : LensDim));

            Text(lblNote, Time.unscaledTime < noteUntil ? note : "");
            Text(lblSimMark, sim ? "SIM" : "");

            if (tube != null)
            {
                FusionIC fic = TorchDrive.CoreOf(ship);
                double perFeeder = x > 0.0 ? cfg.PulseRate * y : 0.0;
                bool strobe = perFeeder > 2.6;
                Text(lblStrobe, strobe ? "STROBE" : "");
                tube.Show(Fitted(fic, "aLasers", hw.Lasers), (int)Math.Round(hw.Lasers), Fitted(fic, "aPellets", hw.Feeders), (int)Math.Round(hw.Feeders),
                    Fitted(fic, "aCryos", hw.Pumps), (int)Math.Round(hw.Pumps), firing, strobe ? 2.6 : perFeeder,
                    x / cfg.MechanicalX, load, e > 1.0 + 1e-9, sim);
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
        private static string Han(string options)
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
                foreach (TMP_Text label in t.GetComponentsInChildren<TMP_Text>(true)) { label.text = text; label.enableWordWrapping = true; }
                return toggle;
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
            kit.Words("capHeld", Han("输出限制") + " / OUTPUT LIMIT", 420f, 60f, 430f, 18f, true);
            kit.Light(kit.LampWhite, "lampSafety", Z("安全", "SAFETY"), 420f, 6f, 102f);
            kit.Light(kit.LampWhite, "lampCooling", Z("冷却", "COOLING"), 530f, 6f, 102f);
            kit.Light(kit.LampWhite, "lampCap", Z("电容", "CAPACITOR"), 640f, 6f, 102f);
            kit.Light(kit.LampWhite, "lampReg", Z("调节器", "REGULATOR"), 750f, 6f, 102f);
            kit.Words("capAlarm", Han("实机报警|报警") + " / LIVE ALARM", 1020f, 60f, 180f, 18f, true);
            kit.Light(kit.LampRed, "lampAlarm", Z("报警", "ALARM"), 1067f, 6f);

            // ---- left of the tube: what goes in
            kit.Panel("plLeft", 0f, 222f, 232f, 310f);
            kit.Display("segOutput", Z("输出", "OUTPUT  %"), 25f, 212f);
            kit.Display("segPellets", Z("供料", "PELLET RATE  /S"), 25f, 114f);
            kit.Display("segPulse", Z("脉冲能量", "PULSE ENERGY  TJ"), 25f, 16f);

            // ---- the tube, and the degauss button let into its bezel
            kit.Panel("plTube", 236f, 222f, 739f, 310f);
            RectTransform screen = kit.Block(kit.At, "screen", new Color(0.035f, 0.027f, 0.018f, 1f), 0.02f, 0.045f, 0.98f, 0.955f);
            // The glow goes under the picture: blurred copies of it, wide then close. The tube fills them in; until it does they are off.
            foreach (string layer in new[] { "glowWide0", "glowWide1", "glowTight0", "glowTight1" })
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
            Transform plate = kit.At;
            kit.At = screen; kit.Pw = 1f; kit.Ph = 1f;          // laid over the glass in shares of it, to sit in the drawn box
            foreach (TMP_Text mark in new[] { kit.Words("lblSimMark", "", 0.885f, 0.80f, 0.08f, 0.115f, false),
                                              kit.Words("lblStrobe", "", 0.70f, 0.80f, 0.17f, 0.115f, false, TextAlignmentOptions.Right) })
                if (mark != null) mark.color = Phosphor;
            kit.At = plate; kit.Pw = 739f; kit.Ph = 310f;
            RectTransform tab = kit.Mark("tab", new Color(0.16f, 0.16f, 0.16f, 1f), 583f, 6f, 150f, 50f);
            kit.At = tab; kit.Pw = 150f; kit.Ph = 50f;
            kit.Button("btnDegauss", "", 8f, 6f, 38f, 38f);
            kit.Words("capDegauss", Z("消磁", "DEGAUSS"), 50f, 8f, 96f, 34f, true);

            // ---- right of the tube: what comes out
            kit.Panel("plRight", 979f, 222f, 232f, 310f);
            kit.Display("segThrust", Z("推力", "THRUST  MN"), 25f, 212f);
            kit.Display("segExhaust", Z("排气速度", "EXHAUST  KM/S"), 25f, 114f);
            kit.Display("segHe3", Z("燃料流量", "He3  KG/DAY"), 25f, 16f);

            // ---- below, left: heat against the cooling on hand, and the liner
            kit.Panel("plHeat", 0f, 4f, 604f, 214f);
            kit.Words("ttl", Han("热负荷") + " / THERMAL LOAD", 100f, 188f, 404f, 20f);
            kit.Words("capCoil", Z("线圈热负荷", "COIL HEAT"), 16f, 138f, 112f, 34f, true, TextAlignmentOptions.Left);
            kit.Copy(kit.LedRow, "ledCoil", 132f, 148f, 262f, 14f);
            kit.Words("capXRay", Z("X射线负荷", "X-RAY LOAD"), 16f, 96f, 112f, 34f, true, TextAlignmentOptions.Left);
            kit.Copy(kit.LedRow, "ledXRay", 132f, 106f, 262f, 14f);
            kit.Mark("divA", new Color(0.3f, 0.3f, 0.3f, 1f), 402f, 96f, 1f, 80f);
            kit.Words("capCryo", Z("冷却负荷", "CRYO LOAD  %"), 404f, 146f, 196f, 34f, true);
            kit.Copy(kit.Seg, "segCryo", 412f, 100f, 181f, 44f);
            kit.Mark("divB", new Color(0.3f, 0.3f, 0.3f, 1f), 16f, 88f, 572f, 1f);
            kit.Words("capLiner", Z("内衬磨损", "LINER WEAR"), 16f, 36f, 112f, 34f, true, TextAlignmentOptions.Left);
            kit.Copy(kit.LedRow, "ledLiner", 132f, 46f, 262f, 14f);
            kit.Mark("divC", new Color(0.3f, 0.3f, 0.3f, 1f), 402f, 8f, 1f, 74f);
            kit.Words("capAbl", Z("烧蚀率", "ABLATION  %/H"), 404f, 52f, 196f, 34f, true);
            kit.Copy(kit.Seg, "segAblation", 412f, 6f, 181f, 44f);

            // ---- below, right: the engineer's controls
            kit.Panel("plCtrl", 608f, 4f, CtrlW, CtrlH);
            // MAX OUTPUT: a slider against an engraved scale, 100 marked for good, overdrive above it.
            kit.Words("capMax", Z("最大输出", "MAX OUTPUT"), 10f, 172f, 140f, 36f, true);
            Transform fader = kit.Copy(kit.Slider, "sldMax", SliderX, SliderY, 46f, SliderTall);
            Slider slider = fader.GetComponent<Slider>();
            if (slider != null) slider.onValueChanged = new Slider.SliderEvent();
            foreach (int at in new[] { 0, 20, 40, 60, 80, 100, 120, 140 })
            {
                float y = SliderLow + (SliderHigh - SliderLow) * at / 140f;
                bool major = at == 0 || at == 100 || at == 140;
                kit.Mark("tick" + at, at > 100 ? new Color(0.95f, 0.75f, 0.15f, 1f) : Engraved, 104f, y - 1f, major ? 12f : 6f, 2f);
                if (major) kit.Words("num" + at, at.ToString(), 118f, y - 8f, 30f, 16f, true, TextAlignmentOptions.Left);
            }
            kit.Mark("witMax", new Color(1f, 0.72f, 0.22f, 1f), 40f, SliderHigh - 3f, 8f, 6f);
            kit.Mark("div1", new Color(0.3f, 0.3f, 0.3f, 1f), 158f, 16f, 1f, 180f);

            // SEC. PULSE: a maintained rocker, I over O, a witness mark beside each.
            kit.Words("capPulse", Z("二次脉冲", "SEC. PULSE"), 160f, 172f, 140f, 36f, true);
            Transform rocker = kit.Copy(kit.Rocker, "btnPulse", 208f, 46f, 44f, 88f);
            Toggle pulse = rocker.GetComponent<Toggle>();
            if (pulse != null) pulse.onValueChanged = new Toggle.ToggleEvent();
            kit.Words("numI", "I", 258f, 106f, 20f, 18f, true); kit.Words("numO", "O", 258f, 56f, 20f, 18f, true);
            kit.Mark("witOn", new Color(1f, 0.72f, 0.22f, 1f), 194f, 110f, 8f, 6f);
            kit.Mark("witOff", new Color(0.10f, 0.08f, 0.05f, 1f), 194f, 62f, 8f, 6f);
            kit.Mark("div2", new Color(0.3f, 0.3f, 0.3f, 1f), 304f, 16f, 1f, 180f);

            // SIM THROTTLE: a knob against a graduated arc. It turns in either mode and reaches nothing but the trial.
            kit.Words("capThrottle", Z("模拟油门|仿真油门|试算油门|测试油门", "SIM THROTTLE"), 308f, 172f, 140f, 36f, true);
            const float kx = 378f, ky = 88f;
            for (int i = 0; i <= 14; i++)
                kit.Tick("arc" + i, kx, ky, 44f, 225f - 270f * i / 14f, i % 5 == 0 || i == 14 ? 10f : 6f, i > 10 ? new Color(0.95f, 0.75f, 0.15f, 1f) : Engraved);
            kit.Words("numT0", "0", 322f, 36f, 24f, 16f, true); kit.Words("numT140", "140", 408f, 36f, 34f, 16f, true);
            kit.Copy(kit.KnobBase, "baseSim", kx - 33f, ky - 33f, 66f, 66f);
            Transform throttle = kit.Copy(kit.Knob, "knobSim", kx - 37f, ky - 37f, 74f, 74f);
            GUIKnob stockKnob = throttle.GetComponent<GUIKnob>();
            if (stockKnob != null)
            {
                Image face = throttle.GetComponent<Image>();
                if (face != null && stockKnob.aStates != null && stockKnob.aStates.Length > 0) face.sprite = stockKnob.aStates[0];      // the one that points low and left: zero
                UnityEngine.Object.DestroyImmediate(stockKnob);
            }
            throttle.gameObject.AddComponent<DragKnob>();
            kit.Mark("div3", new Color(0.3f, 0.3f, 0.3f, 1f), 452f, 16f, 1f, 180f);

            // APPLY: a push button under a lens. Dark, nothing waiting; dim, a change waiting; bright, the transfer circuit is live.
            kit.Words("capApply", Z("应用", "APPLY"), 456f, 172f, 140f, 36f, true);
            kit.Mark("lens", new Color(0.09f, 0.07f, 0.04f, 1f), 502f, 136f, 48f, 8f);
            kit.Button("btnApply", "APPLY", 493f, 56f);
            TMP_Text noteLabel = kit.Words("lblNote", "", 308f, 8f, 290f, 18f, true);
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

    /// <summary>
    /// A knob that turns smoothly, for the trial throttle: the game's own turn in fixed steps. Drag across or
    /// up to turn it clockwise. It keeps a share of its sweep, 0 to 1, and tells whoever asked.
    /// </summary>
    internal sealed class DragKnob : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        private const float Sweep = 270f;
        private float value;
        public Action<float> Changed;

        public float Value { get { return value; } }

        public void Set(float share)
        {
            value = Mathf.Clamp01(float.IsNaN(share) ? 0f : share);
            transform.localRotation = Quaternion.Euler(0f, 0f, -Sweep * value);
        }

        public void OnPointerDown(PointerEventData eventData) { }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData == null) return;
            float before = value;
            Set(value + (eventData.delta.x + eventData.delta.y) / 220f);
            if (value != before && Changed != null) Changed(value);
        }
    }
}
