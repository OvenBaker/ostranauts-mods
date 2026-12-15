using System;
using System.Collections.Generic;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AdAspera.Torch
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

        private static RectTransform Span(Transform item, float x0, float y0, float x1, float y1)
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

        /// <summary>Where the lever's handle stands at each position, as a share of the slider's height. The handle stops short of both ends.</summary>
        private static float Detent(float low, float high, int position) { return low + (high - low) * (0.10f + 0.80f * position / 3f); }

        private static readonly string[] Letters = { "S", "Q", "H", "F" };

        // ---------------------------------------------------------------- the reactor panel

        private static void ReactorInitPost(GUIReactor __instance, CondOwner coSelf)
        {
            try
            {
                if (__instance == null || coSelf == null || coSelf.ship == null || TorchDrive.ForShip(coSelf.ship) == null) return;
                Transform p = __instance.transform.Find("pnlPower");
                if (p == null || p.Find("aaIsolate") != null) return;
                TMP_Text small = Words(p, "lblFlowMax");

                // FLOW goes; the lever that was CYCLE is the rate.
                Blank(p, "SliderFlow"); Off(p, "lblFlowMin");
                TMP_Text cycle = Words(p, "lblCycle"), cycleMax = Words(p, "lblCycleMax");
                if (cycle != null) { cycle.text = "RATE"; cycle.enableWordWrapping = false; }
                Off(p, "lblCycleMin");
                for (int i = 0; i < 4; i++)
                {
                    float y = Detent(0.269f, 0.758f, i);
                    Mark(p, "aaTick" + i, 0.940f, y - 0.003f, 0.966f, y + 0.003f);
                    Letter(small, p, "aaRate" + i, Letters[i], 0.967f, y - 0.022f, 0.999f, y + 0.022f);      // clear of the caution stripes behind the lever
                }

                // The isolation switches, in the room FLOW leaves: feeders above, laser heads below. Lit is in circuit.
                TMP_Text title = Words(p, "lblFlow");
                if (title != null) { Span(title.transform, 0.004f, 0.832f, 0.166f, 0.933f); title.text = "ISOLATE"; title.enableWordWrapping = false; }
                if (small != null) { Span(small.transform, 0.004f, 0.770f, 0.166f, 0.812f); small.text = "FEED    LASER"; small.enableWordWrapping = false; small.gameObject.SetActive(false); }
                GameObject holder = new GameObject("aaIsolate", typeof(RectTransform));
                holder.transform.SetParent(p, false);
                Span(holder.transform, 0f, 0f, 1f, 1f);
                Transform like = __instance.transform.Find("pnlCoilPump/chkCoilFwd");
                Isolation iso = holder.AddComponent<Isolation>();
                iso.Reactor = coSelf; iso.RateLabel = cycleMax;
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
            public TMP_Text RateLabel;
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
                Show(RateLabel, rec);
            }
        }

        /// <summary>What the lever is asking for, and what the plant is giving if that is less.</summary>
        internal static void Show(TMP_Text label, TorchDrive.Rec rec)
        {
            if (label == null || rec == null) return;
            TorchRate asked = TorchDrive.RateFor(rec.Lever);
            string text = TorchDrive.RateName(asked);
            if (asked != TorchRate.Standby && rec.Selected == TorchRate.Standby) text = "COLD";
            else if (asked != TorchRate.Standby && !(rec.RunThrust > 0.0)) text = "NO IGN";
            else if (asked != TorchRate.Standby && rec.Running != asked && rec.Thrust > 0.0) text = TorchDrive.RateName(rec.Running) + " LIM";
            if (label.text != text) label.text = text;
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
                Blank(p, "SliderFlow"); Off(p, "lblFlow"); Off(p, "lblFlowMin"); Off(p, "lblCycleMin");
                if (small != null) small.gameObject.SetActive(false);
                TMP_Text cycle = Words(p, "lblCycle");
                if (cycle != null) { cycle.text = "RATE"; cycle.enableWordWrapping = false; }
                for (int i = 0; i < 4; i++)
                {
                    float y = Detent(0.164f, 0.688f, i);
                    Mark(p, "aaTick" + i, 0.126f, y - 0.003f, 0.148f, y + 0.003f);
                    Letter(small, p, "aaRate" + i, Letters[i], 0.086f, y - 0.025f, 0.126f, y + 0.025f);
                }
                Readout read = p.gameObject.AddComponent<Readout>();
                read.Console = co; read.Label = Words(p, "lblCycleMax");
            }
            catch (Exception e) { Report.Once("Nav console could not be re-lettered for the rate lever", e); }
        }

        internal sealed class Readout : MonoBehaviour
        {
            public CondOwner Console;
            public TMP_Text Label;
            private float next;

            private void Update()
            {
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + 0.25f;
                try
                {
                    Ship ship = Console != null ? Console.ship : null;
                    Show(Label, ship != null ? TorchDrive.ForShip(ship) : null);
                }
                catch (Exception e) { Report.Once("Nav console rate read-out failed", e); }
            }
        }
    }
}
