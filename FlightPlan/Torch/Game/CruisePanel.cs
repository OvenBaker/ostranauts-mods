// Cruise's panel on the nav console, a quarter of it wide and a fifth high. The plate, title, small lettering and black windows
// are Flight Dynamics' own; the keys, the engage button and its hazard stripes are Course Plot's; the lamp and the light behind the button are Warnings'.
// What is printed is put on by Lay, the same on a sound panel and a damaged one, and never changes: only the light behind it does,
// and the figures in the four windows. Nothing is drawn but the
// lit part of the two thrust bars, which is a plain strip as long as the order it stands for. Where things go is in
// CruiseLayout (CruiseModel.cs), where the checks can see it.
using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlightPlan
{
    internal static class CruisePanels
    {
        internal static readonly Color Pale = new Color(0.8275f, 0.8275f, 0.8275f), Amber = new Color(1f, 0.8471f, 0f), Grey = new Color(0.625f, 0.625f, 0.625f), Green = new Color(0.35f, 0.72f, 0.42f);
        internal static readonly Color Ink = new Color(0.06f, 0.05f, 0.04f);        // the print on the button with the light behind it
        private static readonly Color Glow = new Color(1f, 0.78f, 0.2f);            // the warning lamp's amber glass, over the game's white lamp
        private static GameObject holder, good, bad;

        /// <summary>Puts this console's Cruise panel where the console will find it.</summary>
        internal static void Fit(GUIOrbitDraw console, CondOwner nav)
        {
            if (!CrewSim.bShipEdit && !CrewSim.bDebugFightMode && !CruiseChip.In(nav, true)) return;
            if (good == null && !Build()) return;
            Panels.Put(console, good);
            Panels.Put(console, bad);
        }

        private static bool Build()
        {
            GameObject plate = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModFlightDynamics"), keys = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModCoursePlot"), warns = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModWarnings");
            Transform lamp = warns == null ? null : warns.transform.Find("Container/bmpEngageDock");
            if (plate == null || keys == null || lamp == null) { Report.Once("The panels to build Cruise's from were not found", new Exception("no prefab")); return false; }
            if (holder == null)
            {
                holder = new GameObject("CruisePanels");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
            }
            bad = Lay(plate, keys.transform.Find("Container"), lamp, CruiseChip.Panel + CruiseChip.Dmg, false);
            GameObject broken = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModFlightDynamicsDmg");
            Transform cover = broken == null ? null : broken.transform.Find("Container/pnlDamage");
            if (cover != null) UnityEngine.Object.Instantiate(cover.gameObject, bad.transform.Find("Container"), false).name = "pnlDamage";
            good = Lay(plate, keys.transform.Find("Container"), lamp, CruiseChip.Panel, true);
            return true;
        }

        private static GameObject Lay(GameObject plate, Transform keys, Transform lamp, string name, bool works)
        {
            GameObject go = UnityEngine.Object.Instantiate(plate, holder.transform, false);     // the holder is off, so nothing on it wakes
            go.name = name;
            foreach (NavModBase old in go.GetComponents<NavModBase>()) UnityEngine.Object.DestroyImmediate(old);
            Transform box = go.transform.Find("Container"), title = box.Find("lblFlightDynamics"), label = box.Find("lblLift"), well = box.Find("pnlLift");
            for (int i = box.childCount - 1; i >= 0; i--)
            {
                Transform t = box.GetChild(i);
                if (t != title && t != label && t != well && t.name != "bg" && t.name != "pnlEdges") UnityEngine.Object.DestroyImmediate(t.gameObject);
            }
            title.GetComponent<TMP_Text>().text = CruiseLayout.Name;
            Panels.Place(title, CruiseLayout.Title);
            Word(label, box, "lblSet", "Set", CruiseLayout.Set, TextAlignmentOptions.Center);
            Word(label, box, "lblNow", "Now", CruiseLayout.Now, TextAlignmentOptions.Center);
            for (int row = 0; row < 2; row++)
            {
                Word(label, box, "label" + row, CruiseLayout.Labels[row], CruiseLayout.Label(row), TextAlignmentOptions.Left);
                for (int i = 0; i < 2; i++)
                {
                    TMP_Text v = Window(well, box, "well" + row + i, CruiseLayout.Well(row, i));
                    Panels.Place(v.transform, 0.03f, 0f, 0.97f, 1f);
                    v.fontSizeMax = CruiseLayout.Lettering;
                }
                for (int i = 0; i < 4; i++)
                {
                    Transform k = Panels.Copy(keys.Find("btnCrsPlot"), box, "press" + row + i, CruiseLayout.Press(row, i));
                    Panels.Plain(k);
                    k.gameObject.AddComponent<GUIPointerListener>();
                    TMP_Text t = k.GetComponentInChildren<TMP_Text>(true);
                    Panels.Place(t.transform, Panels.KeyLo, Panels.KeyLo, Panels.KeyHi, Panels.KeyHi);
                    Panels.Size(t, TextAlignmentOptions.Center, 4f, 24f);
                    t.overflowMode = TextOverflowModes.Overflow;
                    t.text = CruiseLayout.Presses[i];
                }
                Word(label, box, "lblBar" + row, CruiseLayout.Bars[row], CruiseLayout.BarLabel(row), TextAlignmentOptions.Left);
                TMP_Text none = Window(well, box, "bar" + row, CruiseLayout.Bar(row));
                Strip(none.transform.parent, "lit", Green);
                Strip(none.transform.parent, "middle", Grey).anchorMin = new Vector2(0.495f, 0.1f);
                RectTransform mid = (RectTransform)none.transform.parent.Find("middle");
                mid.anchorMax = new Vector2(0.505f, 0.9f);
                UnityEngine.Object.DestroyImmediate(none.gameObject);
            }
            Transform warn = Panels.Copy(lamp, box, "lampShort", CruiseLayout.Lamp);
            for (int i = warn.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(warn.GetChild(i).gameObject);        // its label is beside it, to be read lit or dark
            warn.GetComponent<Image>().color = Glow;
            warn.GetComponent<Image>().raycastTarget = false;
            Word(label, box, "lblShort", CruiseLayout.Short, CruiseLayout.LampLabel, TextAlignmentOptions.Left);
            Panels.Copy(keys.Find("bmpCourseCaution"), box, "bmpCaution", CruiseLayout.Hazard);
            Transform run = Panels.Copy(keys.Find("chkCourseEngage"), box, "chkEngage", CruiseLayout.Engage);
            run.GetComponent<Toggle>().onValueChanged = new Toggle.ToggleEvent();
            // The stock key has a word for off and another for on. This has one, printed over the light.
            UnityEngine.Object.DestroyImmediate(run.Find("Background/Checkmark/lblOn").gameObject);
            RectTransform face = Strip(run.Find("Background"), "face", Color.white);
            face.GetComponent<Image>().sprite = lamp.GetComponent<GUILamp>().aSprites[1];
            Panels.Place(face, CruiseLayout.Face);
            face.gameObject.SetActive(false);
            Transform legend = run.Find("Background/lblOff");
            legend.name = "legend";
            legend.SetAsLastSibling();
            Panels.Word(legend, CruiseLayout.Engages);
            Panels.Place(legend, CruiseLayout.Legend);
            legend.GetComponent<TMP_Text>().color = Grey;       // the stock key's own dark grey cannot be read at this size
            UnityEngine.Object.DestroyImmediate(label.gameObject);
            UnityEngine.Object.DestroyImmediate(well.gameObject);
            if (works) go.AddComponent<CruisePanel>();
            else
            {
                go.AddComponent<NavModBase>();
                foreach (Selectable s in go.GetComponentsInChildren<Selectable>(true)) s.interactable = false;
            }
            return go;
        }

        private static TMP_Text Word(Transform from, Transform box, string name, string says, Layout.Box b, TextAlignmentOptions align)
        {
            TMP_Text t = Panels.Copy(from, box, name, b).GetComponent<TMP_Text>();
            Panels.Size(t, align, 4f, 8f);
            t.text = says;
            return t;
        }

        /// <summary>A black window; its text, with nothing in it.</summary>
        private static TMP_Text Window(Transform from, Transform box, string name, Layout.Box b)
        {
            TMP_Text t = Panels.Copy(from, box, name, b).GetComponentInChildren<TMP_Text>(true);
            t.name = "value";
            t.text = "";
            t.enableWordWrapping = false;
            return t;
        }

        private static RectTransform Strip(Transform in_, string name, Color c)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = in_.gameObject.layer;
            go.transform.SetParent(in_, false);
            Image i = go.GetComponent<Image>();
            i.color = c;
            i.raycastTarget = false;
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = new Vector2(0.5f, 0.22f);
            r.anchorMax = new Vector2(0.5f, 0.78f);
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }
    }

    internal sealed class CruisePanel : NavModBase
    {
        private readonly TMP_Text[,] values = new TMP_Text[2, 2];
        private readonly Button[,] presses = new Button[2, 4];
        private readonly GUIPointerListener[,] held = new GUIPointerListener[2, 4];
        private readonly RectTransform[] lit = new RectTransform[2];
        private TMP_Text legend;
        private GameObject face;
        private GUILamp warn;
        private Toggle engage;
        private bool wired, setting;
        private int down = -1;              // the key being held: four to a row
        private float since, again, next;

        protected override void Init()
        {
            base.Init();
            if (!wired)
            {
                Transform box = transform.Find("Container");
                for (int row = 0; row < 2; row++)
                {
                    for (int i = 0; i < 2; i++) values[row, i] = box.Find("well" + row + i + "/value").GetComponent<TMP_Text>();
                    for (int i = 0; i < 4; i++)
                    {
                        presses[row, i] = box.Find("press" + row + i).GetComponent<Button>();
                        held[row, i] = presses[row, i].GetComponent<GUIPointerListener>();
                    }
                    lit[row] = (RectTransform)box.Find("bar" + row + "/lit");
                }
                warn = box.Find("lampShort").GetComponent<GUILamp>();
                legend = box.Find("chkEngage/Background/legend").GetComponent<TMP_Text>();
                face = box.Find("chkEngage/Background/face").gameObject;
                engage = box.Find("chkEngage").GetComponent<Toggle>();
                engage.onValueChanged.AddListener(isOn => { if (!setting) { if (isOn) On(); else Off(); } });
                wired = true;
            }
            Show();
        }

        private void On()
        {
            if (COSelf != null && Cruise.From(COSelf) == null)
            {
                string why = Cruise.Engage(COSelf);
                if (why != null) Cruise.Refuse(COSelf.ship, why);
            }
            Show();
        }

        private void Off()
        {
            Cruising c = Cruise.From(COSelf);
            if (c != null) Cruise.Drop(c, "SWITCHED OFF", true);
            Show();
        }

        // ------------------------------------------------------------- the keys: one change for a press, more while held

        private void Update()
        {
            if (!wired || COSelf == null) return;
            int now = -1;
            for (int i = 0; i < 8; i++) if (held[i / 4, i % 4].bPressed && presses[i / 4, i % 4].IsInteractable()) now = i;
            float t = Time.unscaledTime;
            if (now != down) { down = now; since = t; again = t + 0.4f; if (now >= 0) Press(false); }
            else if (now >= 0 && t >= again) { again = t + 0.1f; Press(t - since > 2f); }
        }

        private void Press(bool fast)
        {
            Cruising c = Cruise.From(COSelf);
            if (c == null) return;          // there is nothing to tune until it is on
            int i = down % 4;
            Cruise.Tune(c, down / 4, i == 0 || i == 3, i < 2 ? -1 : 1, fast);
            Show();
        }

        private void OnDisable()
        {
            down = -1;
            foreach (GUIPointerListener l in held) if (l != null) l.bPressed = false;      // a key held as the panel goes out of view never hears the release
        }

        // ------------------------------------------------------------- showing

        protected override void UpdateUI()
        {
            if (!wired || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.1f;
            Show();
        }

        private void Show()
        {
            if (!wired || COSelf == null) return;
            Cruising c = Cruise.From(COSelf);
            if (engage.isOn != (c != null))
            {
                setting = true;             // so that the key's own lamp follows, and nothing is engaged or let go
                try { engage.isOn = c != null; } finally { setting = false; }
            }
            string[] s = Lines(COSelf.ship, c);
            for (int i = 0; i < 4; i++) Figure(values[i / 2, i % 2], s[i], i % 2 == 1 && c != null && (i < 2 ? c.High.On : c.Fast.On) ? CruisePanels.Amber : CruisePanels.Pale);
            // Lit or dark, and nothing else.
            if (face.activeSelf != (c != null)) face.SetActive(c != null);
            Color ink = c != null ? CruisePanels.Ink : CruisePanels.Grey;
            if (legend.color != ink) legend.color = ink;
            warn.State = c != null && (c.High.On || c.Fast.On) ? GUILamp.STATE_ON : GUILamp.STATE_OFF;
            for (int i = 0; i < 2; i++)
            {
                float a, b;
                CruiseLayout.Lit(c == null ? 0.0 : i == 0 ? c.Last.Y : c.Last.X, out a, out b);
                if (lit[i].anchorMin.x != a) lit[i].anchorMin = new Vector2(a, lit[i].anchorMin.y);
                if (lit[i].anchorMax.x != b) lit[i].anchorMax = new Vector2(b, lit[i].anchorMax.y);
            }
        }

        private static void Figure(TMP_Text t, string s, Color c)
        {
            if (t.text != s) t.text = s;
            if (t.color != c) t.color = c;
        }

        /// <summary>The altitude set and present, the airspeed set and present: what the four windows show. Both airspeeds are the part along the horizon, which is what is held.</summary>
        internal static string[] Lines(Ship ship, Cruising c)
        {
            string[] s = { "-", "-", "-", "-" };
            BodyOrbit body = Cruise.Body(ship);
            if (body == null) return s;
            ShipSitu at = ship.objSS;
            double x = at.vPosx - body.dXReal, y = at.vPosy - body.dYReal, vx = at.vVelX - body.dVelX, vy = at.vVelY - body.dVelY;
            double r = Math.Sqrt(x * x + y * y), km = (r * Cruise.Metres - Cruise.Ground(ship, body)) / 1000.0, v = r > 0.0 ? (x * vy - y * vx) / r * Cruise.Metres : 0.0;
            s[1] = Far(Math.Max(0.0, km));
            s[3] = Fast(c == null || c.Set.Speed < CruiseLaw.Hover || Math.Abs(v) < 0.05 ? Math.Abs(v) : c.Set.Way * v);      // minus: going the other way
            if (c == null) return s;
            s[0] = Far(Cruise.AltitudeKm(c));
            s[2] = Fast(c.Set.Speed);
            return s;
        }

        // Written as Target Data and Air Data write theirs, with a plain 0 where they would have ".00".
        private static string Far(double km) { return double.IsNaN(km) ? "-" : km < 1000.0 ? km.ToString("0.00", CultureInfo.InvariantCulture) + " km" : km.ToString("0", CultureInfo.InvariantCulture) + " km"; }
        private static string Fast(double v) { return v < 1000.0 ? v.ToString("0.0", CultureInfo.InvariantCulture) + " m/s" : (v / 1000.0).ToString("0.000", CultureInfo.InvariantCulture) + " km/s"; }
    }

    [HarmonyPatch(typeof(GUIOrbitDraw), "LoadModules")]
    internal static class CruisePanelPatch
    {
        private static void Prefix(GUIOrbitDraw __instance, CondOwner coNav)
        {
            try { CruisePanels.Fit(__instance, coNav); }
            catch (Exception e) { Report.Once("Building the Cruise panel failed", e); }
        }
    }
}
