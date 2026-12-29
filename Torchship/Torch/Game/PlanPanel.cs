// The module's panel on the nav console, a quarter of the console wide and two fifths high like Course Plot, so the two
// can swap places. It is laid out from the Course Plot panel's own plate, screen, keys, engage button and lettering; nothing
// is drawn. Where things go is in Layout (PlanModel.cs), where the checks can see it.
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

namespace Torchship.NavMods
{
    internal static class Panels
    {
        internal const float KeyLo = 0.22f, KeyHi = 0.78f;       // the lit face of the stock key: its own legend sits at 0.218 to 0.782
        private static GameObject holder, good, bad;

        /// <summary>Puts this console's Flight Plan panel where the console will find it.</summary>
        internal static void Fit(GUIOrbitDraw console, CondOwner nav)
        {
            if (!CrewSim.bShipEdit && !CrewSim.bDebugFightMode && !Chip.Has(nav, true)) return;
            if (!Build()) return;
            Put(console, good);
            Put(console, bad);
        }

        internal static void Put(GUIOrbitDraw console, GameObject from)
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
            bad = Lay(stock, Chip.Panel + "Dmg", false);
            GameObject broken = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModCoursePlotDmg");
            Transform cover = broken == null ? null : broken.transform.Find("Container/pnlDamage");
            if (cover != null) UnityEngine.Object.Instantiate(cover.gameObject, bad.transform.Find("Container"), false).name = "pnlDamage";
            good = Lay(stock, Chip.Panel, true);
            return true;
        }

        private static GameObject Lay(GameObject stock, string name, bool works)
        {
            GameObject go = UnityEngine.Object.Instantiate(stock, holder.transform, false);     // the holder is off, so nothing on it wakes
            go.name = name;
            foreach (NavModBase old in go.GetComponents<NavModBase>()) UnityEngine.Object.DestroyImmediate(old);
            Transform box = go.transform.Find("Container");
            Transform title = box.Find("lblCourse"), screen = box.Find("pnlCrsDuration"), key = box.Find("btnCrsPlot"), toLeft = box.Find("btnErrorLt"), toRight = box.Find("btnErrorRt");
            Transform hazard = box.Find("bmpCourseCaution"), run = box.Find("chkCourseEngage");
            HashSet<Transform> keep = new HashSet<Transform> { box.Find("bg"), box.Find("pnlCourse"), title, screen, key, toLeft, toRight, hazard, run };
            for (int i = box.childCount - 1; i >= 0; i--) if (!keep.Contains(box.GetChild(i))) UnityEngine.Object.DestroyImmediate(box.GetChild(i).gameObject);

            TMP_Text head = Copy(title, box, "lblTitle", Layout.Title).GetComponent<TMP_Text>();
            head.text = "FLIGHT PLAN";
            head.alignment = TextAlignmentOptions.Center;
            head.enableWordWrapping = false;

            Transform list = Copy(screen, box, "scrPlan", Layout.Screen);
            Transform line = list.GetChild(0);
            Text(line, list, "head", Layout.Head, TextAlignmentOptions.Center, 16f);
            Text(line, list, "foot", Layout.Foot, TextAlignmentOptions.Center, 14f);
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < Layout.Rows; i++)
                {
                    TextAlignmentOptions way = side == 0 ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;
                    Text(line, list, "label" + side + i, Layout.Cell(side, i, true), way, 12f);
                    Text(line, list, "value" + side + i, Layout.Cell(side, i, false), way, 17f);
                    Plain(Copy(side == 0 ? toRight : toLeft, box, "key" + side + i, Layout.Key(side, i)));      // arrows point at the screen
                }
            UnityEngine.Object.DestroyImmediate(line.gameObject);

            for (int i = 0; i < Layout.Presses.Length; i++)
            {
                Transform k = Copy(key, box, "press" + i, Layout.Press(i));
                Plain(k);
                k.gameObject.AddComponent<GUIPointerListener>();
                TMP_Text t = k.GetComponentInChildren<TMP_Text>(true);
                Place(t.transform, KeyLo, KeyLo, KeyHi, KeyHi);
                Size(t, TextAlignmentOptions.Center, 4f, 24f);
                t.overflowMode = TextOverflowModes.Overflow;
                t.text = Layout.Presses[i];
            }
            Put(hazard, Layout.Hazard);
            Put(run, Layout.RunKey);
            hazard.SetAsLastSibling();
            run.SetAsLastSibling();
            run.name = "chkRun";
            run.GetComponent<Toggle>().onValueChanged = new Toggle.ToggleEvent();
            Print(run, Layout.Run);

            foreach (Transform t in new[] { title, screen, key, toLeft, toRight }) UnityEngine.Object.DestroyImmediate(t.gameObject);
            if (works) go.AddComponent<PlanPanel>();
            else
            {
                go.AddComponent<NavModBase>();
                foreach (Selectable s in go.GetComponentsInChildren<Selectable>(true)) s.interactable = false;
            }
            return go;
        }

        /// <summary>
        /// Prints one word on a stock lit key, made as the game makes its own: the same word on its dark half and its lit half, which
        /// the game's GUIBtnLitRim shows when the key is on. What is on a key never changes, only the light. To the game's bright rim and letters this
        /// adds a glow behind the word, a lit lamp's off its Warnings panel, since at this size the rim alone is hard to tell from dark.
        /// </summary>
        internal static void Print(Transform key, string word)
        {
            Transform dark = key.Find("Background/lblOff"), lit = key.Find("Background/Checkmark/lblOn");
            GameObject half = new GameObject("lblOn", typeof(RectTransform));       // the name GUIBtnLitRim looks for
            half.transform.SetParent(lit.parent, false);
            Place(half.transform, 0f, 0f, 1f, 1f);
            half.layer = key.gameObject.layer;
            GameObject warns = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModWarnings");
            Transform lamp = warns == null ? null : warns.transform.Find("Container/bmpEngageDock");
            if (lamp != null)
            {
                GameObject glow = new GameObject("glow", typeof(RectTransform), typeof(Image));
                glow.layer = half.layer;
                glow.transform.SetParent(half.transform, false);
                Place(glow.transform, Layout.Glow);
                Image i = glow.GetComponent<Image>();
                i.sprite = lamp.GetComponent<GUILamp>().aSprites[1];
                i.color = new Color(Layout.GlowTint, Layout.GlowTint, Layout.GlowTint);
                i.raycastTarget = false;
            }
            lit.name = "word";
            lit.SetParent(half.transform, false);
            half.SetActive(false);
            foreach (Transform t in new[] { dark, lit })
            {
                TMP_Text w = t.GetComponent<TMP_Text>();
                w.enableWordWrapping = false;
                w.text = word;
                Place(t, Layout.Word);
            }
            dark.GetComponent<TMP_Text>().color = new Color(0.625f, 0.625f, 0.625f);       // the stock key's own dark grey cannot be read at this size
        }

        /// <summary>A stock key with nothing of its old work left on it.</summary>
        internal static void Plain(Transform k)
        {
            k.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();
            foreach (GUIPointerListener l in k.GetComponents<GUIPointerListener>()) UnityEngine.Object.DestroyImmediate(l);
        }

        internal static void Put(Transform t, Layout.Box b) { t.gameObject.SetActive(true); Place(t, b.X0, b.Y0, b.X1, b.Y1); }

        internal static void Place(Transform t, Layout.Box b) { Place(t, b.X0, b.Y0, b.X1, b.Y1); }

        internal static void Place(Transform t, float x0, float y0, float x1, float y1)
        {
            RectTransform r = (RectTransform)t;
            r.anchorMin = new Vector2(x0, y0);
            r.anchorMax = new Vector2(x1, y1);
            r.offsetMin = r.offsetMax = Vector2.zero;
            r.localScale = Vector3.one;
        }

        internal static Transform Copy(Transform from, Transform to, string name, Layout.Box b)
        {
            GameObject go = UnityEngine.Object.Instantiate(from.gameObject, to, false);
            go.name = name;
            Put(go.transform, b);
            return go.transform;
        }

        private static void Text(Transform from, Transform to, string name, Layout.Box b, TextAlignmentOptions align, float most)
        {
            TMP_Text t = Copy(from, to, name, b).GetComponent<TMP_Text>();
            Size(t, align, 5f, most);
            t.text = "";
        }

        internal static void Size(TMP_Text t, TextAlignmentOptions align, float least, float most)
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
    }

    /// <summary>
    /// The screen has two pages. The plan: up to ten steps, each beside its key, which opens it. A step: what it is on the
    /// left, what can be done with it on the right, and the - and + keys for its amount. While the plan is flown it is the plan
    /// page that shows, and only the lit RUN key answers: pressed again, it stops the plan.
    /// </summary>
    internal sealed class PlanPanel : NavModBase
    {
        private static readonly Color Cyan = new Color(0f, 0.68f, 1f), White = new Color(0.93f, 0.95f, 1f), Amber = new Color(1f, 0.7f, 0.05f), Dim = new Color(0.12f, 0.3f, 0.5f);

        private bool wired, setting;
        private CondOwner seen;
        private int open = -1;              // the step being looked at, or -1 for the plan
        private float next;
        private List<Step> plan = new List<Step>();
        private readonly TMP_Text[,] labels = new TMP_Text[2, Layout.Rows], values = new TMP_Text[2, Layout.Rows];
        private readonly Button[] presses = new Button[4];
        private readonly GUIPointerListener[] held = new GUIPointerListener[4];
        private TMP_Text head, foot;
        private Toggle run;
        private int down = -1;              // the - or + key being held
        private float since, again;
        private double sent = -1.0;         // where this panel last put the time slider
        private bool planning, changed;     // the plan has been worked on, so the slider goes with it; and it is not yet where the last key put it
        private int look = -1;              // on the plan page, the step whose end the slider is at; past the last for the plan's end, -1 for the present
        private readonly bool[,] alone = new bool[2, Layout.Rows];

        protected override void Init()
        {
            base.Init();
            if (!ReferenceEquals(seen, COSelf)) { seen = COSelf; open = -1; planning = false; sent = -1.0; }     // the screen has gone to another console
            Read();
            if (!wired)
            {
                Transform box = transform.Find("Container"), screen = box.Find("scrPlan");
                head = screen.Find("head").GetComponent<TMP_Text>();
                foot = screen.Find("foot").GetComponent<TMP_Text>();
                for (int side = 0; side < 2; side++)
                    for (int i = 0; i < Layout.Rows; i++)
                    {
                        int s = side, n = i;
                        labels[s, n] = screen.Find("label" + s + n).GetComponent<TMP_Text>();
                        values[s, n] = screen.Find("value" + s + n).GetComponent<TMP_Text>();
                        box.Find("key" + s + n).GetComponent<Button>().onClick.AddListener(() => Key(s, n));
                    }
                for (int i = 0; i < 4; i++)
                {
                    presses[i] = box.Find("press" + i).GetComponent<Button>();
                    held[i] = presses[i].GetComponent<GUIPointerListener>();
                }
                run = box.Find("chkRun").GetComponent<Toggle>();
                run.onValueChanged.AddListener(isOn => { if (!setting) { if (isOn) Run(); else Halt(); } });
                wired = true;
            }
            Show();
        }

        private bool Running { get { return Flights.From(COSelf) != null; } }

        private void Read()
        {
            plan = Flights.PlanOf(COSelf);
            if (open >= plan.Count) open = -1;
        }

        // ------------------------------------------------------------- the keys beside the screen

        private void Key(int side, int row)
        {
            if (COSelf == null || Running) return;
            Read();
            planning = changed = true;
            look = int.MaxValue;
            if (open < 0)
            {
                int n = side * Layout.Rows + row;
                if (n < plan.Count) Open(n);
                else if (n == plan.Count && n < Plan.Most) { plan.Add(Step.New(StepKind.Turn)); Keep(); Open(n); }
                return;
            }
            Step s = plan[open];
            if (side == 0)
            {
                if (row == 4) { Leave(); return; }
                if (row == 0) plan[open] = Plan.Other(s);
                else if (row == 1 && s.Kind == StepKind.Burn) s.Dir = (s.Dir + 1) % 4;
                else if ((row == 1 && s.Kind == StepKind.Torch) || (row == 2 && s.Kind == StepKind.Burn)) s.Rate = Plan.NextRate(s);
                else return;
            }
            else if (row == 0 && open > 0) Swap(-1);
            else if (row == 1 && open < plan.Count - 1) Swap(1);
            else if (row == 2 && plan.Count < Plan.Most) plan.Insert(open, Step.New(StepKind.Turn));
            else if (row == 3) { plan.RemoveAt(open); Keep(); Leave(); return; }
            else return;
            Keep();
            Show();
        }

        private void Swap(int way)
        {
            Step s = plan[open];
            plan[open] = plan[open + way];
            plan[open + way] = s;
            open += way;
        }

        private void Keep() { Flights.Keep(COSelf, plan); }

        private void Open(int n) { open = n; Show(); }

        private void Leave() { open = -1; Show(); }

        /// <summary>The map back to the present, if it was this panel that moved it.</summary>
        private void Present()
        {
            planning = false;
            look = -1;
            if (sent > 0.0 && _guiOrbitDraw != null && Math.Abs(_guiOrbitDraw.fTimeFuture - sent) < 0.02 * sent + 1.0) _guiOrbitDraw.ResetTime();
            sent = -1.0;
        }

        // ------------------------------------------------------------- the - and + keys: one change for a press, more while held

        private void Update()
        {
            if (!wired || COSelf == null) return;
            int now = -1;
            for (int i = 0; i < 4; i++) if (held[i].bPressed && presses[i].IsInteractable()) now = i;
            float t = Time.unscaledTime;
            if (now != down) { down = now; since = t; again = t + 0.4f; if (now >= 0) Press(false); }
            else if (now >= 0 && t >= again) { again = t + 0.1f; Press(t - since > 2f); }
        }

        private void Press(bool fast)
        {
            if (Running) return;
            Read();
            if (open < 0) { Project(); return; }
            Step s = plan[open];
            s.Value = Plan.Press(s.Kind, s.Value, down == 0 || down == 3, down < 2 ? -1 : 1, fast);
            planning = changed = true;
            Keep();
            Show();
        }

        /// <summary>The plan page's - and + keys take the map through the plan, a step's end at a time.</summary>
        private void Project()
        {
            if (plan.Count == 0 || _guiOrbitDraw == null) return;
            look = Plan.Look(look, plan.Count, down == 0 || down == 3, down < 2 ? -1 : 1);
            planning = changed = look >= 0;
            if (look < 0) { sent = -1.0; _guiOrbitDraw.ResetTime(); }
            Slide();
            Show();
        }

        private void OnDisable()
        {
            down = -1;
            foreach (GUIPointerListener l in held) if (l != null) l.bPressed = false;      // a key held as the panel goes out of view never hears the release
            Present();
        }

        // ------------------------------------------------------------- flying

        private void Run()
        {
            if (COSelf != null && !Running)
            {
                string why = Flights.Start(COSelf);
                Dictionary<string, string> map = Flights.Memory(COSelf);
                if (why != null && map != null) map[Flights.SayKey] = why;
                Read();
                open = -1;
                Present();
            }
            Show();
        }

        private void Halt()
        {
            Flight f = Flights.From(COSelf);
            if (f != null) Flights.Stop(f, "STOPPED");
            Show();
        }

        // ------------------------------------------------------------- showing

        protected override void UpdateUI()
        {
            if (!wired || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.2f;
            Show();
            Slide();
        }

        /// <summary>
        /// Once the plan has been worked on, the map's time slider goes to the end of the step being looked at, or on the plan
        /// page of the whole plan or the step picked with - and +, and follows as it is changed. Moved by hand, it stays where it is put until the next change.
        /// </summary>
        private void Slide()
        {
            if (!planning || Running || _guiOrbitDraw == null) return;
            if (plan.Count == 0) { if (sent > 0.0) Present(); return; }
            bool sure;
            double t = End(out sure);
            if (changed || Math.Abs(t - sent) >= 0.5)
            {
                sent = t;
                _guiOrbitDraw.fTimeFuture = _guiOrbitDraw.fTimeFutureTarget = Math.Max(1.1f, (float)t);
            }
            if (sure || !MapPath.Coming(_guiOrbitDraw)) changed = false;
        }

        /// <summary>Seconds from now to the end of the step being looked at, or of the plan: from the path on the map if it is there (sure), else by adding up the steps.</summary>
        private double End(out bool sure)
        {
            int n = open >= 0 ? open : Math.Min(look, plan.Count - 1);
            double t = MapPath.EndOf(Plan.Write(plan), n);
            sure = t >= 0.0;
            return sure ? t : Plan.Length(plan, n + 1);
        }

        private void Show()
        {
            if (!wired || COSelf == null) return;
            Flight f = Flights.From(COSelf);
            if (run.isOn != (f != null))
            {
                setting = true;             // so that the key's own lamp follows, and nothing is started or stopped
                try { run.isOn = f != null; } finally { setting = false; }
            }
            if (f != null) open = -1;
            if (open >= plan.Count) open = -1;
            if (open >= 0) ShowStep(plan[open]);
            else ShowPlan(f);
        }

        private void ShowPlan(Flight f)
        {
            List<Step> steps = f != null ? f.Run.Steps : plan;
            for (int i = 0; i < Plan.Most; i++)
            {
                int side = i / Layout.Rows, row = i % Layout.Rows;
                if (i < steps.Count)
                {
                    Step s = steps[i];
                    bool now = f != null && i == f.Run.At, over = f != null && i < f.Run.At, here = f == null && planning && i == Math.Min(look, steps.Count - 1);
                    Put(side, row, (i + 1) + " " + Plan.Label(s), now ? (s.Kind == StepKind.Turn ? Plan.Amount(s) + "  " : "") + Plan.Clock(Math.Ceiling(f.Run.Remaining)) : Plan.Sized(s),
                        now ? Amber : over ? Dim : Cyan, now || here ? Amber : over ? Dim : White);
                }
                else if (i == steps.Count && f == null) Put(side, row, "", side == 0 ? "<ADD" : "ADD>", Cyan, White);
                else Put(side, row, "", "", Cyan, White);
            }
            string say;
            if (f == null)
            {
                Set(head, plan.Count == 0 ? "PLAN" : "TOTAL  " + Plan.Clock(Math.Round(Plan.Length(plan))) + "   DV " + Gains(plan.ToArray()), Cyan);
                say = Flights.Said(COSelf);
                if (say.Length == 0) say = plan.Count == 0 ? "NO STEPS" : "READY   - + PROJECT";
                if (planning && plan.Count > 0) say = (look >= plan.Count - 1 ? "PLAN ENDS  " : "STEP " + (look + 1) + " ENDS  ") + Ends();
            }
            else
            {
                Set(head, "RUNNING  " + Plan.Clock(Math.Ceiling(f.Run.Left)), Cyan);
                say = f.Run.Done ? f.Run.Fault ?? "PLAN COMPLETE" : f.Run.At < 0 ? "STOPPING SPIN" : "STEP " + (f.Run.At + 1) + " OF " + steps.Count;
            }
            Set(foot, say, Amber);
        }

        private void ShowStep(Step s)
        {
            Set(head, "STEP " + (open + 1) + " OF " + plan.Count, Cyan);
            Put(0, 0, "TYPE", s.Kind == StepKind.Turn ? "TURN" : s.Kind == StepKind.Burn ? "RCS BURN" : s.Kind == StepKind.Wait ? "WAIT" : "TORCH", Cyan, White);
            int row = 1;
            if (s.Kind == StepKind.Burn) Put(0, row++, "DIRECTION", Plan.DirNames[s.Dir], Cyan, White);
            if (s.Kind == StepKind.Burn) Put(0, row++, "THRUST", Math.Round(s.Rate * 100.0) + "%", Cyan, White);
            if (s.Kind == StepKind.Torch) Put(0, row++, "RATE", Plan.RateName(s.Rate), Cyan, White);
            Put(0, row++, s.Kind == StepKind.Turn ? "ANGLE  - +" : "TIME  - +", Plan.Amount(s), Cyan, Amber);       // the one the - and + keys work
            if (s.Kind == StepKind.Turn) Put(0, row++, "TAKES", Plan.Clock(Plan.Length(new[] { s })), Cyan, White);
            while (row < 4) Put(0, row++, "", "", Cyan, White);
            Put(0, 4, "", "<PLAN", Cyan, White);
            Put(1, 0, "", open > 0 ? "EARLIER>" : "", Cyan, White);
            Put(1, 1, "", open < plan.Count - 1 ? "LATER>" : "", Cyan, White);
            Put(1, 2, "", plan.Count < Plan.Most ? "INSERT>" : "", Cyan, White);
            Put(1, 3, "", "DELETE>", Cyan, White);
            Put(1, 4, s.Kind == StepKind.Burn || s.Kind == StepKind.Torch ? "DELTA-V" : "", s.Kind == StepKind.Burn || s.Kind == StepKind.Torch ? Gains(s) : "", Cyan, Amber);
            Set(foot, "STEP ENDS  " + Ends(), Amber);
        }

        /// <summary>What the steps' thrust would do to the ship's speed, with the ship as it stands.</summary>
        private string Gains(params Step[] steps)
        {
            Ship ship = COSelf.ship;
            return Gain.Words(ship == null ? 0.0 : Gain.Of(steps, ship.RCSCount > 0f ? ship.RCSAccelMax : 0.0, Skips.Torch(ship)));
        }

        /// <summary>When that is, as the map's own time control writes it, so the two can be matched by eye.</summary>
        private string Ends()
        {
            bool sure;
            return MathUtils.GetTimeUnits((float)End(out sure), "");
        }

        private void Put(int side, int row, string label, string value, Color a, Color b)
        {
            Set(labels[side, row], label, a);
            Set(values[side, row], value, b);
            bool one = label.Length == 0;
            if (alone[side, row] == one) return;
            alone[side, row] = one;
            Panels.Place(values[side, row].transform, one ? Layout.Alone(side, row) : Layout.Cell(side, row, false));
        }

        private static void Set(TMP_Text t, string s, Color c)
        {
            if (t.text != s) t.text = s;
            if (t.color != c) t.color = c;
        }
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
