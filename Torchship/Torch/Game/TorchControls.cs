using System;
using System.Collections.Generic;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Torchship
{
    /// <summary>
    /// The game's own reactor panel and nav console, re-lettered for the fixed-rate plant. Their scripts are
    /// left running as they are: FLOW is taken off the panel (the control still exists, so nothing that looks
    /// for it fails), CYCLE becomes the four-position rate lever, and on the reactor panel the room FLOW
    /// leaves carries the isolation switches for the feeders and laser heads.
    ///
    /// The lever itself needs nothing here: both consoles show the reactor's own value, and the drive brings
    /// that to rest in one of the four positions.
    /// </summary>
    internal static class TorchControls
    {
        internal static void Install(Harmony h)
        {
            try
            {
                if (!Plugin.NewTorch.Value || !TorchDrive.FixedRates) return;
                h.Patch(AccessTools.Method(typeof(GUIReactor), "Init"), postfix: new HarmonyMethod(typeof(TorchControls), nameof(ReactorInitPost)));
                System.Reflection.MethodInfo nav = AccessTools.Method(typeof(NavModTorchDrive), "Init");
                if (nav != null) h.Patch(nav, postfix: new HarmonyMethod(typeof(TorchControls), nameof(NavInitPost)));
                Plugin.Log.LogInfo("Reactor rate lever and isolation switches fitted.");
                System.Reflection.MethodInfo course = AccessTools.Method(typeof(NavModCoursePlot), "Init");
                _draw = AccessTools.FieldRefAccess<NavModBase, GUIOrbitDraw>("_guiOrbitDraw");
                _drift = AccessTools.Method(typeof(NavModCoursePlot), "OnDriftSliderChanged");
                if (course != null)
                {
                    h.Patch(course, postfix: new HarmonyMethod(typeof(TorchControls), nameof(CourseInitPost)));
                    Plugin.Log.LogInfo("Course limiter lever fitted: " + string.Join(", ", Array.ConvertAll(TorchLimiter.Positions, g => LimiterScale.Legend(g))) + " g.");
                }
                else Plugin.Log.LogWarning("The course limiter lever could not be fitted; the game's slider stays, and courses plot at " + LimiterScale.Legend(LimiterScale.NormalG) + " g unless set before.");
            }
            catch (Exception e) { Report.Once("Reactor rate controls could not be fitted", e); }
        }

        private static TMP_Text Words(Transform parent, string name) { Transform t = parent.Find(name); return t != null ? t.GetComponent<TMP_Text>() : null; }

        private static void Off(Transform parent, string name) { Transform t = parent.Find(name); if (t != null) t.gameObject.SetActive(false); }

        /// <summary>Out of sight and out of reach, but still there for the panel's own script to write to.</summary>
        private static void Blank(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            if (t == null) return;
            CanvasGroup g = t.GetComponent<CanvasGroup>() ?? t.gameObject.AddComponent<CanvasGroup>();
            g.alpha = 0f; g.interactable = false; g.blocksRaycasts = false;
        }

        internal static RectTransform Span(Transform item, float x0, float y0, float x1, float y1)
        {
            RectTransform rt = (RectTransform)item;
            rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        private static TMP_Text Letter(TMP_Text like, Transform parent, string name, string text, float x0, float y0, float x1, float y1)
        {
            if (like == null) return null;
            GameObject go = UnityEngine.Object.Instantiate(like.gameObject, parent, false);
            go.name = name; go.SetActive(true);
            Span(go.transform, x0, y0, x1, y1);
            TMP_Text label = go.GetComponent<TMP_Text>();
            label.text = text; label.enableWordWrapping = false; label.overflowMode = TextOverflowModes.Overflow; label.alignment = TextAlignmentOptions.Center;
            return label;
        }

        private static void Mark(Transform parent, string name, float x0, float y0, float x1, float y1)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>(); image.color = new Color(0.82f, 0.82f, 0.78f, 1f); image.raycastTarget = false;
            Span(go.transform, x0, y0, x1, y1);
        }

        /// <summary>Where the lever's handle stands for a value, as a share of the slider's height: its engraved scale stops short of both ends.</summary>
        private static float Travel(float value) { return 0.094f + 0.812f * value; }

        private static readonly string[] Names = { "STBY", "1/4", "1/2", "FULL" };
        private static readonly float[] Stops = { 0f, 0.25f, 0.5f, 1f };
        private static readonly string[] RailNames = { "STBY", "ON" };
        private static readonly float[] RailStops = { 0f, 1f };
        private static readonly string[] RingNames = { "HOLD", "0.4", "1", "2" };
        private static readonly float[] RingStops = { 0f, 0.2f, 0.5f, 1f };

        private static void Click(Transform lever)
        {
            if (lever != null && lever.GetComponent<Slider>() != null && lever.GetComponent<Detents>() == null) lever.gameObject.AddComponent<Detents>();
        }

        /// <summary>
        /// Makes a slider a four-position lever. It has no in-between: as the hand passes the halfway point the
        /// position changes at once for everything listening, and the handle is thrown across to it in a quick
        /// snap with the game's own switch click.
        /// </summary>
        internal sealed class Detents : MonoBehaviour
        {
            private const float Throw = 0.09f;      // seconds for the handle to cross to the next position
            private Slider slider;
            private float[] stops = Stops;          // the rate lever's four, unless given others
            private float last = -1f, from, start = -10f;
            private bool busy, moving;

            /// <summary>The position the lever is seated in (or being thrown to), never a point between.</summary>
            public float At { get { return last; } }

            private void Awake()
            {
                slider = GetComponent<Slider>();
                if (slider == null) return;
                last = from = Continuous ? slider.value : Stop(slider.value);
                slider.onValueChanged.AddListener(Moved);
            }

            /// <summary>
            /// Continuous: the lever has no positions to seat in. It moves with the hand and stays wherever it is let go, and
            /// At is simply where it stands. (The course limiter; the rate lever keeps its four.)
            /// </summary>
            public bool Continuous;

            /// <summary>Makes the lever continuous and stands it at this value, without a click.</summary>
            public void Smooth(float value)
            {
                Continuous = true;
                if (slider == null) slider = GetComponent<Slider>();
                if (slider == null) return;
                moving = false;
                slider.SetValueWithoutNotify(value);
                last = from = slider.value;
            }

            /// <summary>Gives the lever its own positions and seats it in the nearest, without a throw or a click.</summary>
            public void Use(float[] positions, float value)
            {
                if (positions == null || positions.Length == 0) return;
                stops = positions;
                if (slider == null) slider = GetComponent<Slider>();       // not woken yet: it seats itself from this value when it is
                if (slider == null) return;
                last = from = Stop(value); moving = false;
                slider.SetValueWithoutNotify(last);
            }

            private float Stop(float value)
            {
                float best = stops[0];
                for (int i = 1; i < stops.Length; i++)
                    if (stops[i] <= slider.maxValue + 1e-4f && Mathf.Abs(stops[i] - value) < Mathf.Abs(best - value)) best = stops[i];
                return best;
            }

            /// <summary>Where the handle is drawn this moment: at its position, or part-way through the throw to it.</summary>
            private float Shown()
            {
                float k = Mathf.Clamp01((Time.unscaledTime - start) / Throw);
                k = 1f - (1f - k) * (1f - k) * (1f - k);          // fast away, settling as it seats
                return Mathf.Lerp(from, last, k);
            }

            private void Moved(float value)
            {
                if (busy || slider == null) return;
                if (Continuous) { last = from = value; moving = false; return; }
                try
                {
                    float stop = Stop(value);
                    busy = true;
                    try
                    {
                        if (stop != last)
                        {
                            from = moving ? Shown() : last;
                            last = stop; start = Time.unscaledTime; moving = true;
                            if (Input.GetMouseButton(0) && AudioManager.am != null && !AudioManager.bShutdown) AudioManager.am.PlayAudioEmitter("ShipUIKnobFocus", false);
                        }
                        if (Mathf.Abs(slider.value - stop) > 1e-4f) slider.value = stop;      // everything listening hears the position, never the point between (and At is already it)
                        slider.SetValueWithoutNotify(Shown());
                    }
                    finally { busy = false; }
                }
                catch (Exception e) { Report.Once("Rate lever click failed", e); }
            }

            private void Update()
            {
                if (Continuous || !moving || slider == null) return;
                if (Time.unscaledTime - start >= Throw) moving = false;
                slider.SetValueWithoutNotify(moving ? Shown() : last);
            }
        }

        // ---------------------------------------------------------------- the reactor panel

        private static void ReactorInitPost(GUIReactor __instance, CondOwner coSelf)
        {
            try
            {
                if (__instance == null || coSelf == null || coSelf.ship == null || TorchDrive.ForShip(coSelf.ship) == null || TorchFit.OnRail(coSelf) || TorchFit.OnRing(coSelf)) return;
                Transform p = __instance.transform.Find("pnlPower");
                if (p == null || p.Find("aaIsolate") != null) return;
                TMP_Text small = Words(p, "lblFlowMax");

                // FLOW goes; the lever that was CYCLE is the rate. It is drawn a little smaller, to leave room for its four engraved positions.
                Blank(p, "SliderFlow"); Off(p, "lblFlowMin"); Off(p, "lblCycleMin"); Off(p, "lblCycleMax");
                TMP_Text cycle = Words(p, "lblCycle");
                if (cycle != null) { Span(cycle.transform, 0.800f, 0.811f, 0.950f, 0.912f); cycle.text = TorchPanel.Han("档位|功率") + "\nRATE"; cycle.enableWordWrapping = false; }
                const float shrink = 0.82f;
                Transform caution = p.Find("bmpCycleCaution"), lever = p.Find("SliderCycle");
                if (caution != null) { Span(caution, 0.8015f, 0.258f, 0.9485f, 0.770f); caution.localScale = new Vector3(shrink, shrink, 1f); }
                if (lever != null) { Span(lever, 0.8043f, 0.269f, 0.9203f, 0.758f); lever.localScale = new Vector3(shrink, shrink, 1f); Click(lever); }
                float low = 0.5135f - 0.2445f * shrink, tall = 0.489f * shrink;
                for (int i = 0; i < 4; i++)
                {
                    float y = low + tall * Travel(Stops[i]);
                    TMP_Text mark = Letter(small, p, "aaRate" + i, Names[i], 0.941f, y - 0.022f, 0.999f, y + 0.022f);
                    if (mark != null) mark.alignment = TextAlignmentOptions.Left;
                }

                // The isolation switches, in the room FLOW leaves: feeders above, laser heads below. Lit is in circuit.
                TMP_Text title = Words(p, "lblFlow");
                if (title != null) { Span(title.transform, 0.015f, 0.811f, 0.155f, 0.912f); title.text = TorchPanel.Han("隔离|断开|切断") + "\nISOLATE"; title.enableWordWrapping = false; }      // the size and height of the meter headings beside it
                if (small != null) { Span(small.transform, 0.004f, 0.770f, 0.166f, 0.812f); small.text = "FEED    LASER"; small.enableWordWrapping = false; small.gameObject.SetActive(false); }
                GameObject holder = new GameObject("aaIsolate", typeof(RectTransform));
                holder.transform.SetParent(p, false);
                Span(holder.transform, 0f, 0f, 1f, 1f);
                Transform like = __instance.transform.Find("pnlCoilPump/chkCoilFwd");
                Isolation iso = holder.AddComponent<Isolation>();
                iso.Reactor = coSelf;
                if (like != null)
                {
                    string[] names = { "F1", "F2", "L1", "L2", "L3", "L4" };
                    for (int i = 0; i < names.Length; i++)
                    {
                        int col = i % 2, row = i / 2;
                        float x = 0.012f + col * 0.078f, y = 0.640f - row * 0.125f;
                        GameObject go = UnityEngine.Object.Instantiate(like.gameObject, holder.transform, false);
                        go.name = "chk" + names[i];
                        Span(go.transform, x, y, x + 0.069f, y + 0.090f);
                        foreach (TMP_Text label in go.GetComponentsInChildren<TMP_Text>(true))
                        {
                            label.text = names[i]; label.enableWordWrapping = false;
                            label.enableAutoSizing = true; label.fontSizeMin = 2f;
                        }
                        Toggle toggle = go.GetComponent<Toggle>();
                        iso.Add(toggle, i < 2, i < 2 ? i : i - 2);
                    }
                }
                Letter(small, holder.transform, "aaLock", "STANDBY ONLY", 0.004f, 0.325f, 0.166f, 0.367f);
                iso.Refresh();
            }
            catch (Exception e) { Report.Once("Reactor panel could not be re-lettered for the rate lever", e); }
        }

        /// <summary>The six switches and the lever's read-out, kept in step with the plant.</summary>
        internal sealed class Isolation : MonoBehaviour
        {
            public CondOwner Reactor;
            private readonly List<Toggle> toggles = new List<Toggle>();
            private readonly List<bool> feeder = new List<bool>();
            private readonly List<int> slot = new List<int>();
            private bool quiet;
            private float next;

            public void Add(Toggle toggle, bool isFeeder, int index)
            {
                if (toggle == null) return;
                int at = toggles.Count;
                toggles.Add(toggle); feeder.Add(isFeeder); slot.Add(index);
                toggle.onValueChanged.AddListener(on => { try { Changed(at, on); } catch (Exception e) { Report.Once("Reactor isolation switch failed", e); } });
            }

            private CondOwner Part(TorchDrive.Rec rec, int at)
            {
                List<CondOwner> parts = feeder[at] ? rec.Reading.Feeders : rec.Reading.Lasers;
                return parts != null && slot[at] < parts.Count ? parts[slot[at]] : null;
            }

            private void Changed(int at, bool on)
            {
                if (quiet) return;
                Ship ship = Reactor != null ? Reactor.ship : null;
                TorchDrive.Rec rec = ship != null ? TorchDrive.ForShip(ship) : null;
                if (rec != null) { CondOwner part = Part(rec, at); if (part != null) TorchDrive.Isolate(ship, rec, part, on); }
                Refresh();      // a refused switch goes back to where the plant has it
            }

            private void Update()
            {
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + 0.25f;
                try { Refresh(); } catch (Exception e) { Report.Once("Reactor isolation switches failed", e); }
            }

            public void Refresh()
            {
                Ship ship = Reactor != null ? Reactor.ship : null;
                TorchDrive.Rec rec = ship != null ? TorchDrive.ForShip(ship) : null;
                if (rec == null) return;
                HashSet<string> off = TorchFit.SwitchedOut(Reactor);
                bool free = rec.Selected == TorchRate.Standby && !(rec.Thrust > 0.0) && !TorchDrive.OnCourse(ship);
                quiet = true;
                try
                {
                    for (int i = 0; i < toggles.Count; i++)
                    {
                        Toggle t = toggles[i];
                        if (t == null) continue;
                        CondOwner part = Part(rec, i);
                        bool on = part != null && !off.Contains(part.strID);
                        if (t.isOn != on) t.isOn = on;
                        bool can = part != null && free;
                        if (t.interactable != can) t.interactable = can;
                        CanvasGroup g = t.GetComponent<CanvasGroup>() ?? t.gameObject.AddComponent<CanvasGroup>();
                        g.alpha = part != null ? 1f : 0.3f;
                    }
                }
                finally { quiet = false; }
            }
        }

        // ---------------------------------------------------------------- the nav console

        private static void NavInitPost(NavModTorchDrive __instance)
        {
            try
            {
                if (__instance == null) return;
                Transform p = __instance.transform.Find("Container");
                if (p == null || p.Find("aaTick0") != null) return;
                CondOwner co = null;
                try
                {
                    Traverse t = Traverse.Create(__instance);
                    co = t.Property("COSelf").PropertyExists() ? t.Property("COSelf").GetValue<CondOwner>() : t.Field("COSelf").GetValue<CondOwner>();
                }
                catch (Exception) { }
                if (co == null) Plugin.Log.LogInfo("Nav console: the torch module's ship was not found, so its lever keeps the game's lettering.");
                if (co == null || co.ship == null || TorchDrive.ForShip(co.ship) == null) return;
                TMP_Text small = Words(p, "lblFlowMax");
                Blank(p, "SliderFlow"); Off(p, "lblFlow"); Off(p, "lblFlowMin"); Off(p, "lblCycleMin"); Off(p, "lblCycleMax");
                if (small != null) small.gameObject.SetActive(false);
                TMP_Text cycle = Words(p, "lblCycle");
                if (cycle != null) { cycle.text = "THRUST\nRATE"; cycle.enableWordWrapping = false; }      // two lines, as THRUST LIMITER and THRUST CYCLE beside it
                bool rail = TorchFit.OnRail(co.ship.Reactor);
                bool ring = TorchFit.OnRing(co.ship.Reactor);
                string[] names = rail ? RailNames : ring ? RingNames : Names;
                float[] stops = rail ? RailStops : ring ? RingStops : Stops;
                Transform lever = p.Find("SliderCycle");
                Click(lever);
                if (ring && lever != null && lever.GetComponent<Detents>() != null) lever.GetComponent<Detents>().Smooth(lever.GetComponent<Slider>().value);      // it stops anywhere; the reactor itself takes it to its lowest running setting or back to hold
                if (rail && lever != null && lever.GetComponent<Detents>() != null) lever.GetComponent<Detents>().Use(stops, lever.GetComponent<Slider>().value);
                // The four positions (two on a rail plant; on a ring, marks on a lever that stops anywhere), engraved in the room FLOW leaves, against the lever's own marks.
                for (int i = 0; i < stops.Length; i++)
                {
                    float y = 0.164f + 0.524f * Travel(stops[i]);
                    Mark(p, "aaTick" + i, 0.132f, y - 0.003f, 0.148f, y + 0.003f);
                    TMP_Text mark = Letter(small, p, "aaRate" + i, names[i], 0.040f, y - 0.025f, 0.128f, y + 0.025f);
                    if (mark != null) mark.alignment = TextAlignmentOptions.Right;
                }
            }
            catch (Exception e) { Report.Once("Nav console could not be re-lettered for the rate lever", e); }
        }

        // ---------------------------------------------------------------- the course limiter

        private static AccessTools.FieldRef<NavModBase, GUIOrbitDraw> _draw;
        private static System.Reflection.MethodInfo _drift;

        private const float LeverScale = 0.6f;      // the limiter lever is drawn smaller than the game's slider, to leave room for its scale

        private static void Show(CanvasGroup g, bool on)
        {
            if (g == null) return;
            g.alpha = on ? 1f : 0f; g.interactable = on; g.blocksRaycasts = on;
        }

        private static CanvasGroup Group(Transform t) { return t == null ? null : (t.GetComponent<CanvasGroup>() ?? t.gameObject.AddComponent<CanvasGroup>()); }

        /// <summary>
        /// The label-fitting rule of the engineering screen's keys (0.1.4), for an engraved legend: the legend is given its
        /// place and no more, never wraps, and shrinks to fit it, down to three quarters of the console's own lettering.
        /// </summary>
        private static void Fit(TMP_Text label, string text, float size, TextAlignmentOptions align)
        {
            if (label == null) return;
            label.margin = Vector4.zero;
            label.text = text;
            label.enableWordWrapping = false;
            label.enableAutoSizing = true; label.fontSizeMax = size; label.fontSizeMin = size * 0.75f;
            label.overflowMode = TextOverflowModes.Overflow;
            label.alignment = align;
        }

        /// <summary>
        /// The course plot's limiter becomes a lever with a scale engraved in g. It moves smoothly and stays wherever it
        /// is put, like the game's slider it sits over (a click on the track jumps the handle there; the wheel does
        /// nothing, as on the game's). The game's slider stays where it is,
        /// still the game's, and is shown whenever the lever is not in charge (reactor not running, so the plot would use
        /// RCS); the lever is shown when it is. Nothing is built for a ship not on the fixed-rate drive.
        /// </summary>
        private static void CourseInitPost(NavModCoursePlot __instance)
        {
            try
            {
                if (__instance == null || __instance.slidCrsLim == null) return;
                Transform p = __instance.transform.Find("Container");
                if (p == null || p.Find("aaLimiter") != null) return;
                CondOwner co = null;
                try { co = Traverse.Create(__instance).Field("COSelf").GetValue<CondOwner>(); } catch (Exception) { }
                if (co == null || co.ship == null || TorchDrive.ForShip(co.ship) == null) return;

                double[] positions = TorchLimiter.Positions;
                int n = positions.Length;
                Slider stock = __instance.slidCrsLim;
                RectTransform sr = (RectTransform)stock.transform;
                if (sr.parent != p) return;          // not laid out as expected: leave the game's slider alone
                float sx0 = sr.anchorMin.x, sy0 = sr.anchorMin.y, sw = sr.anchorMax.x - sr.anchorMin.x, sh = sr.anchorMax.y - sr.anchorMin.y;
                if (!(sw > 0f) || !(sh > 0f)) return;
                TMP_Text like = Words(p, "lblCrsLimMax") ?? Words(p, "lblCrsLimMin");

                GameObject holder = new GameObject("aaLimiter", typeof(RectTransform));
                holder.transform.SetParent(p, false);
                Span(holder.transform, 0f, 0f, 1f, 1f);
                holder.transform.SetSiblingIndex(stock.transform.GetSiblingIndex() + 1);
                CanvasGroup ours = holder.AddComponent<CanvasGroup>();

                // The lever: the game's own slider art, drawn smaller and running from where the slider's end labels were.
                GameObject go = UnityEngine.Object.Instantiate(stock.gameObject, holder.transform, false);
                go.name = "aaLimiterLever"; go.SetActive(true);
                foreach (CanvasGroup g in go.GetComponents<CanvasGroup>()) UnityEngine.Object.DestroyImmediate(g);
                Transform hot = go.transform.Find("GUIHotKeyVisualizer");
                if (hot != null) UnityEngine.Object.DestroyImmediate(hot.gameObject);       // the game's hotkeys stay with the game's slider
                Slider lever = go.GetComponent<Slider>();
                lever.onValueChanged = new Slider.SliderEvent();      // nothing of the game's slider rides along
                lever.wholeNumbers = false; lever.minValue = 0f; lever.maxValue = 1f; lever.interactable = true;
                float y0 = sy0 - 0.035f, drawn = sh + 0.04f;
                RectTransform lr = (RectTransform)go.transform;
                lr.pivot = Vector2.zero;
                Span(go.transform, sx0, y0, sx0 + sw, y0 + drawn / LeverScale);
                lr.localScale = new Vector3(LeverScale, LeverScale, 1f);
                float lo = 0.093f, hi = 0.909f;
                RectTransform area = lever.handleRect != null ? lever.handleRect.parent as RectTransform : null;
                if (area != null && area != lr && area.anchorMax.y > area.anchorMin.y) { lo = area.anchorMin.y; hi = area.anchorMax.y; }
                Transform bg = go.transform.Find("Background");
                float bgRight = bg != null ? Mathf.Max(1f, ((RectTransform)bg).anchorMax.x) : 1f;
                float right = sx0 + sw * LeverScale * bgRight;          // where the lever's track ends on the right
                float room = sx0 + sw * bgRight + 0.014f;               // the room the game's slider took, and no more

                // The scale: a tick and a fixed legend for each mark, evenly spaced up the travel, and its unit at the top.
                float step = drawn * (hi - lo) / Mathf.Max(1, n - 1), box = Mathf.Min(0.05f, step * 0.92f);
                float size = like != null && like.fontSize > 0f ? like.fontSize : 12f;
                for (int i = 0; i < n; i++)
                {
                    float y = y0 + drawn * (lo + (hi - lo) * (float)LimiterScale.Travel(i, n));
                    Mark(holder.transform, "aaLimTick" + i, right + 0.002f, y - 0.003f, right + 0.010f, y + 0.003f);
                    TMP_Text mark = Letter(like, holder.transform, "aaLimG" + i, "", right + 0.012f, y - box / 2f, room, y + box / 2f);
                    if (mark != null) { foreach (CanvasGroup g in mark.GetComponents<CanvasGroup>()) UnityEngine.Object.DestroyImmediate(g); Fit(mark, LimiterScale.Legend(positions[i]), size, TextAlignmentOptions.Left); }
                }
                float top = y0 + drawn * hi + box / 2f;
                TMP_Text unit = Letter(like, holder.transform, "aaLimUnit", "", right + 0.012f, top + 0.004f, room, top + 0.044f);
                if (unit != null) { foreach (CanvasGroup g in unit.GetComponents<CanvasGroup>()) UnityEngine.Object.DestroyImmediate(g); Fit(unit, "G", size, TextAlignmentOptions.Left); }

                Detents det = go.AddComponent<Detents>();
                det.Continuous = true;
                Limiter limiter = holder.AddComponent<Limiter>();
                limiter.Plot = __instance; limiter.Nav = co; limiter.Lever = lever; limiter.Det = det; limiter.Positions = positions; limiter.Ours = ours;
                limiter.Stock.Add(Group(stock.transform)); limiter.Stock.Add(Group(p.Find("lblCrsLimMin"))); limiter.Stock.Add(Group(p.Find("lblCrsLimMax")));
                limiter.Begin();
            }
            catch (Exception e) { Report.Once("Course limiter lever could not be fitted; the game's slider stays", e); }
        }

        /// <summary>
        /// Takes the limiter lever off a course plot that is moving to another console, and gives the game's slider back: the
        /// lever is made for one console, and is made again for the new one.
        /// </summary>
        internal static void Unfit(Transform plot)
        {
            Transform holder = plot.Find("Container/aaLimiter");
            Limiter limiter = holder == null ? null : holder.GetComponent<Limiter>();
            if (limiter != null) foreach (CanvasGroup g in limiter.Stock) Show(g, true);
            if (holder != null) UnityEngine.Object.DestroyImmediate(holder.gameObject);
        }

        /// <summary>The course limiter lever: the limit it stands at, kept on the console, and whether it or the game's slider is showing.</summary>
        internal sealed class Limiter : MonoBehaviour
        {
            public NavModCoursePlot Plot;
            public CondOwner Nav;
            public Slider Lever;
            public Detents Det;
            public double[] Positions;
            public CanvasGroup Ours;
            public readonly List<CanvasGroup> Stock = new List<CanvasGroup>();
            private double g = double.NaN;
            private int shown = -1;
            private float next;

            public void Begin()
            {
                Seat();
                Lever.onValueChanged.AddListener(v => { try { Moved(v); } catch (Exception e) { Report.Once("Course limiter lever failed", e); } });
                Refresh();
            }

            /// <summary>To the limit the console has kept. One last set with the game's old slider is carried over once, and kept from then on.</summary>
            private void Seat()
            {
                bool kept;
                g = TorchLimiter.StoredG(Nav, Positions, out kept);
                if (!kept) Save();
                float at = (float)LimiterScale.TravelOf(Positions, g);
                if (Det != null) Det.Smooth(at); else Lever.SetValueWithoutNotify(at);
            }

            private void Moved(float travel)
            {
                double now = LimiterScale.GAt(Positions, travel);
                if (now == g) return;
                g = now;
                Save();
                // As the game's slider does: a course on the screen is plotted again at the new limit, half a second after
                // the first movement and at wherever the lever stands by then, so a drag re-plots at most twice a second and
                // always ends on where it was let go. One under way is not touched.
                try { if (_drift != null && Plot != null) _drift.Invoke(Plot, new object[] { 0 }); }
                catch (Exception e) { Report.Once("Course could not be re-plotted for the new limit", e); }
            }

            private void Save()
            {
                string text = LimiterScale.Write(g);
                try { GUIOrbitDraw draw = _draw != null && Plot != null ? _draw(Plot) : null; if (draw != null) draw.SetPropMapData(TorchLimiter.Key, text); }
                catch (Exception) { }
                Dictionary<string, string> map;
                if (Nav != null && Nav.mapGUIPropMaps != null && Nav.mapGUIPropMaps.TryGetValue("Panel A", out map) && map != null) map[TorchLimiter.Key] = text;
            }

            private void Update()
            {
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + 0.25f;
                try { Refresh(); } catch (Exception e) { Report.Once("Course limiter lever failed", e); }
            }

            private void Refresh()
            {
                int mine = TorchLimiter.InCharge(Nav != null ? Nav.ship : null) ? 1 : 0;
                if (mine == shown) return;
                shown = mine;
                if (mine == 1) Seat();
                Show(Ours, mine == 1);
                foreach (CanvasGroup g in Stock) Show(g, mine == 0);
            }
        }
    }
}
