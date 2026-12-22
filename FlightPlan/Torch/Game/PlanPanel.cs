// The module's panel on the nav console, a quarter of the console wide and two fifths high like Course Plot, so the two
// can swap places. It is laid out from the Course Plot panel's own plate, screen, keys and lettering; nothing is drawn.
//
// A console looks for each module's panel among its own children before it looks in the game's files, so ours is put
// there just before it looks (LoadModules).
using System;
using System.Collections.Generic;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlightPlan
{
    internal static class Panels
    {
        private const float KeyLo = 0.22f, KeyHi = 0.78f;       // the lit face of the stock key: its own legend sits at 0.218 to 0.782
        private static GameObject holder, good, bad;

        /// <summary>Puts this console's Flight Plan panel where the console will find it.</summary>
        internal static void Fit(GUIOrbitDraw console, CondOwner nav)
        {
            if (!CrewSim.bShipEdit && !CrewSim.bDebugFightMode && !Chip.Has(nav, true)) return;
            if (!Build()) return;
            Put(console, good);
            Put(console, bad);
        }

        private static void Put(GUIOrbitDraw console, GameObject from)
        {
            if (from == null || console.transform.Find(from.name) != null) return;
            GameObject go = UnityEngine.Object.Instantiate(from, console.transform, false);
            go.name = from.name;
            go.transform.SetAsFirstSibling();
            go.SetActive(false);            // the console switches on the ones it has modules for
        }

        private static bool Build()
        {
            if (good != null) return true;
            GameObject stock = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModCoursePlot");
            if (stock == null) { Report.Once("The Course Plot panel to build from was not found", new Exception("no prefab")); return false; }
            if (holder == null)
            {
                holder = new GameObject("FlightPlanPanels");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
            }
            good = Lay(stock, Chip.Panel, true);
            bad = Lay(stock, Chip.Panel + "Dmg", false);
            GameObject broken = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModCoursePlotDmg");
            Transform cover = broken == null ? null : broken.transform.Find("Container/pnlDamage");
            if (cover != null) UnityEngine.Object.Instantiate(cover.gameObject, bad.transform.Find("Container"), false).name = "pnlDamage";
            return true;
        }

        private static GameObject Lay(GameObject stock, string name, bool works)
        {
            GameObject go = UnityEngine.Object.Instantiate(stock, holder.transform, false);     // the holder is off, so nothing on it wakes
            go.name = name;
            foreach (NavModBase old in go.GetComponents<NavModBase>()) UnityEngine.Object.DestroyImmediate(old);
            Transform box = go.transform.Find("Container");
            Transform title = box.Find("lblCourse"), small = box.Find("lblCrsDuration"), screen = box.Find("pnlCrsDuration"), key = box.Find("btnCrsPlot");
            HashSet<Transform> keep = new HashSet<Transform> { box.Find("bg"), box.Find("pnlCourse"), title, small, screen, key };
            for (int i = box.childCount - 1; i >= 0; i--) if (!keep.Contains(box.GetChild(i))) UnityEngine.Object.DestroyImmediate(box.GetChild(i).gameObject);

            Label(title, box, "lblTitle", "FLIGHT PLAN", 0.2f, 0.915f, 0.8f, 0.98f);
            // The list: one stock screen, ten lines on it.
            Transform list = Copy(screen, box, "scrList", 0.03f, 0.19f, 0.655f, 0.905f);
            Transform line = list.GetChild(0);
            for (int i = 0; i < Plan.Most; i++)
            {
                float top = 0.985f - i * 0.097f;
                GameObject row = new GameObject("row" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                row.transform.SetParent(list, false);
                Place(row.transform, 0.015f, top - 0.097f, 0.985f, top);
                row.GetComponent<Image>().color = Color.clear;
                row.GetComponent<Button>().transition = Selectable.Transition.None;
                Text(line, row.transform, "name", 0.02f, 0.05f, 0.7f, 0.95f, TextAlignmentOptions.Left);
                Text(line, row.transform, "amount", 0.7f, 0.05f, 0.98f, 0.95f, TextAlignmentOptions.Right);
            }
            UnityEngine.Object.DestroyImmediate(line.gameObject);
            Transform state = Copy(screen, box, "scrState", 0.03f, 0.04f, 0.655f, 0.16f);
            Screen(state.GetChild(0), "txt");

            Label(small, box, "lblAdd", "ADD", 0.68f, 0.855f, 0.97f, 0.905f);
            Key(key, box, "keyTurn", "TURN", 0.675f, 0.755f, 0.825f, 0.86f);
            Key(key, box, "keyBurn", "RCS", 0.825f, 0.755f, 0.975f, 0.86f);
            Key(key, box, "keyWait", "WAIT", 0.675f, 0.65f, 0.825f, 0.755f);
            Key(key, box, "keyTorch", "TORCH", 0.825f, 0.65f, 0.975f, 0.755f);

            Label(small, box, "lblEdit", "STEP", 0.68f, 0.59f, 0.97f, 0.64f);
            Transform value = Copy(screen, box, "scrValue", 0.685f, 0.505f, 0.965f, 0.595f);
            Field(value, value.GetChild(0));
            Key(key, box, "keyLess", "-", 0.675f, 0.4f, 0.825f, 0.505f);
            Key(key, box, "keyMore", "+", 0.825f, 0.4f, 0.975f, 0.505f);
            Key(key, box, "keyDir", "DIR", 0.675f, 0.295f, 0.825f, 0.4f);
            Key(key, box, "keyRate", "RATE", 0.825f, 0.295f, 0.975f, 0.4f);
            Key(key, box, "keyUp", "UP", 0.675f, 0.19f, 0.775f, 0.295f);
            Key(key, box, "keyDown", "DN", 0.775f, 0.19f, 0.875f, 0.295f);
            Key(key, box, "keyDrop", "DEL", 0.875f, 0.19f, 0.975f, 0.295f);
            Key(key, box, "keyRun", "RUN", 0.675f, 0.03f, 0.825f, 0.17f);
            Key(key, box, "keyStop", "STOP", 0.825f, 0.03f, 0.975f, 0.17f);

            foreach (Transform t in new[] { title, small, screen, key }) UnityEngine.Object.DestroyImmediate(t.gameObject);
            if (works) go.AddComponent<PlanPanel>();
            else
            {
                go.AddComponent<NavModBase>();
                foreach (Selectable s in go.GetComponentsInChildren<Selectable>(true)) s.interactable = false;
            }
            return go;
        }

        private static void Place(Transform t, float x0, float y0, float x1, float y1)
        {
            RectTransform r = (RectTransform)t;
            r.anchorMin = new Vector2(x0, y0);
            r.anchorMax = new Vector2(x1, y1);
            r.offsetMin = r.offsetMax = Vector2.zero;
            r.localScale = Vector3.one;
        }

        private static Transform Copy(Transform from, Transform to, string name, float x0, float y0, float x1, float y1)
        {
            GameObject go = UnityEngine.Object.Instantiate(from.gameObject, to, false);
            go.name = name;
            go.SetActive(true);
            Place(go.transform, x0, y0, x1, y1);
            return go.transform;
        }

        private static void Label(Transform from, Transform to, string name, string text, float x0, float y0, float x1, float y1)
        {
            TMP_Text t = Copy(from, to, name, x0, y0, x1, y1).GetComponent<TMP_Text>();
            t.text = text;
            t.alignment = TextAlignmentOptions.Center;
            t.enableWordWrapping = false;
        }

        private static TMP_Text Text(Transform from, Transform to, string name, float x0, float y0, float x1, float y1, TextAlignmentOptions align)
        {
            TMP_Text t = Copy(from, to, name, x0, y0, x1, y1).GetComponent<TMP_Text>();
            Size(t, align, 8f, 20f);
            t.text = "";
            return t;
        }

        private static void Screen(Transform text, string name)
        {
            text.name = name;
            Place(text, 0.03f, 0.08f, 0.97f, 0.92f);
            TMP_Text t = text.GetComponent<TMP_Text>();
            Size(t, TextAlignmentOptions.Center, 6f, 20f);
            t.text = "";
        }

        private static void Size(TMP_Text t, TextAlignmentOptions align, float least, float most)
        {
            t.alignment = align;
            t.margin = Vector4.zero;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Truncate;
            t.enableAutoSizing = true;
            t.fontSizeMin = least;
            t.fontSizeMax = most;
            t.raycastTarget = false;
        }

        private static void Key(Transform from, Transform to, string name, string text, float x0, float y0, float x1, float y1)
        {
            Transform k = Copy(from, to, name, x0, y0, x1, y1);
            k.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();         // nothing of the stock key's rides along
            TMP_Text t = k.GetComponentInChildren<TMP_Text>(true);
            Place(t.transform, KeyLo, KeyLo, KeyHi, KeyHi);
            Size(t, TextAlignmentOptions.Center, 4f, 24f);
            t.overflowMode = TextOverflowModes.Overflow;
            t.text = text;
        }

        /// <summary>A stock screen made into a box to type in.</summary>
        private static void Field(Transform screen, Transform text)
        {
            GameObject area = new GameObject("area", typeof(RectTransform), typeof(RectMask2D));
            area.transform.SetParent(screen, false);
            Place(area.transform, 0.05f, 0.08f, 0.95f, 0.92f);
            text.SetParent(area.transform, false);
            text.name = "txt";
            Place(text, 0f, 0f, 1f, 1f);
            TMP_Text t = text.GetComponent<TMP_Text>();
            Size(t, TextAlignmentOptions.Center, 8f, 20f);
            t.enableAutoSizing = false;
            t.fontSize = 16f;
            TMP_InputField f = screen.gameObject.AddComponent<TMP_InputField>();
            f.textViewport = (RectTransform)area.transform;
            f.textComponent = t;
            f.targetGraphic = screen.GetComponent<Image>();
            f.transition = Selectable.Transition.None;
            f.lineType = TMP_InputField.LineType.SingleLine;
            f.characterLimit = 12;
            f.customCaretColor = true;
            f.caretColor = t.color;
            f.onFocusSelectAll = true;
        }
    }

    internal sealed class PlanPanel : NavModBase
    {
        private static readonly Color Picked = new Color(1f, 1f, 1f, 0.16f);

        private bool wired, typing;
        private int at;
        private float next;
        private string shown;
        private List<Step> plan = new List<Step>();
        private readonly TMP_Text[] names = new TMP_Text[Plan.Most], amounts = new TMP_Text[Plan.Most];
        private readonly Image[] rows = new Image[Plan.Most];
        private TMP_Text state;
        private TMP_InputField value;

        protected override void Init()
        {
            base.Init();
            Read();
            if (!wired)
            {
                wired = true;
                Transform box = transform.Find("Container");
                for (int i = 0; i < Plan.Most; i++)
                {
                    int n = i;
                    Transform row = box.Find("scrList/row" + i);
                    rows[i] = row.GetComponent<Image>();
                    names[i] = row.Find("name").GetComponent<TMP_Text>();
                    amounts[i] = row.Find("amount").GetComponent<TMP_Text>();
                    row.GetComponent<Button>().onClick.AddListener(() => { if (n < plan.Count) { at = n; Show(); } });
                }
                state = box.Find("scrState/txt").GetComponent<TMP_Text>();
                value = box.Find("scrValue").GetComponent<TMP_InputField>();
                value.onSelect.AddListener(s => { typing = true; CrewSim.StartTyping(); });
                value.onEndEdit.AddListener(Typed);
                value.onDeselect.AddListener(s => Quiet());
                On(box, "keyTurn", () => Add(StepKind.Turn));
                On(box, "keyBurn", () => Add(StepKind.Burn));
                On(box, "keyWait", () => Add(StepKind.Wait));
                On(box, "keyTorch", () => Add(StepKind.Torch));
                On(box, "keyLess", () => Change(s => s.Value = Plan.Nudge(s.Kind, s.Value, -1)));
                On(box, "keyMore", () => Change(s => s.Value = Plan.Nudge(s.Kind, s.Value, 1)));
                On(box, "keyDir", () => Change(s => { if (s.Kind == StepKind.Turn) s.Value = -s.Value; else if (s.Kind == StepKind.Burn) s.Dir = (s.Dir + 1) % 4; }));
                On(box, "keyRate", () => Change(s => { if (s.Kind == StepKind.Burn || s.Kind == StepKind.Torch) s.Rate = Plan.NextRate(s); }));
                On(box, "keyUp", () => Move(-1));
                On(box, "keyDown", () => Move(1));
                On(box, "keyDrop", Drop);
                On(box, "keyRun", Run);
                On(box, "keyStop", () => { Flight f = Flights.From(COSelf); if (f != null) Flights.Stop(f, "STOPPED"); Show(); });
            }
            Show();
        }

        private static void On(Transform box, string key, UnityEngine.Events.UnityAction what) { box.Find(key).GetComponent<Button>().onClick.AddListener(what); }

        private bool Running { get { return Flights.From(COSelf) != null; } }

        private void Read()
        {
            plan = Flights.PlanOf(COSelf);
            at = Mathf.Clamp(at, 0, Math.Max(0, plan.Count - 1));
        }

        // ------------------------------------------------------------- editing: not while the plan is being flown

        private void Edit(Action what)
        {
            if (COSelf == null || Running) return;
            Read();
            what();
            at = Mathf.Clamp(at, 0, Math.Max(0, plan.Count - 1));
            Flights.Keep(COSelf, plan);
            Show();
        }

        private void Add(StepKind kind)
        {
            Edit(() =>
            {
                if (plan.Count >= Plan.Most) return;
                at = plan.Count == 0 ? 0 : at + 1;
                plan.Insert(at, Step.New(kind));
            });
        }

        private void Change(Action<Step> what) { Edit(() => { if (at < plan.Count) what(plan[at]); }); }
        private void Drop() { Edit(() => { if (at < plan.Count) plan.RemoveAt(at); }); }

        private void Move(int way)
        {
            Edit(() =>
            {
                int to = at + way;
                if (at >= plan.Count || to < 0 || to >= plan.Count) return;
                Step s = plan[at];
                plan[at] = plan[to];
                plan[to] = s;
                at = to;
            });
        }

        private void Typed(string text)
        {
            Quiet();
            double v;
            Change(s => { if (Plan.Typed(s.Kind, text, out v)) s.Value = v; });
            Show();
        }

        private void Quiet()
        {
            if (!typing) return;
            typing = false;
            CrewSim.EndTyping();
        }

        private void OnDisable() { Quiet(); }

        private void Run()
        {
            if (COSelf == null || Running) return;
            string why = Flights.Start(COSelf);
            Dictionary<string, string> map = Flights.Memory(COSelf);
            if (why != null && map != null) map[Flights.SayKey] = why;
            Show();
        }

        // ------------------------------------------------------------- showing

        protected override void UpdateUI()
        {
            if (!wired || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.2f;
            Show();
        }

        private void Show()
        {
            if (!wired || COSelf == null) return;
            Flight f = Flights.From(COSelf);
            List<Step> steps = f != null ? f.Run.Steps : plan;
            int mark = f != null ? f.Run.At : at;
            for (int i = 0; i < Plan.Most; i++)
            {
                bool there = i < steps.Count;
                Set(names[i], there ? (i + 1) + "  " + Plan.Name(steps[i]) : "");
                Set(amounts[i], !there ? "" : f != null && i == mark && steps[i].Kind != StepKind.Turn ? Plan.Clock(Math.Ceiling(f.Run.Remaining)) : Plan.Amount(steps[i]));
                rows[i].color = there && i == mark ? Picked : Color.clear;
            }
            string say;
            if (f != null) say = f.Run.Done ? f.Run.Fault ?? "PLAN COMPLETE" : f.Run.At < 0 ? "RUNNING: STOPPING SPIN" : "RUNNING STEP " + (f.Run.At + 1) + " OF " + steps.Count;
            else
            {
                say = Flights.Said(COSelf);
                if (say.Length == 0) say = plan.Count == 0 ? "ADD A STEP" : "READY  " + Plan.Clock(Math.Round(Plan.Length(plan)));
            }
            Set(state, say);
            string now = f == null && at < plan.Count ? Plan.Amount(plan[at]) : "";
            if (!typing && now != shown) { shown = now; value.SetTextWithoutNotify(now); }
            if (typing) shown = null;       // whatever was typed, write the real figure afterwards
            value.interactable = f == null && plan.Count > 0;
        }

        private static void Set(TMP_Text t, string s) { if (t.text != s) t.text = s; }
    }

    [HarmonyPatch(typeof(GUIOrbitDraw), "LoadModules")]
    internal static class PanelPatch
    {
        private static void Prefix(GUIOrbitDraw __instance, CondOwner coNav)
        {
            try { Panels.Fit(__instance, coNav); }
            catch (Exception e) { Report.Once("Building the Flight Plan panel failed", e); }
        }
    }
}
