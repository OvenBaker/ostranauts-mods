// The Approach module's panel: Testudo's own display and keys on the console's stock plate, under the stock title. All that never
// changes is one picture (res/NavModApproach.png); what lights is laid over it out of another (res/NavModApproachLit.png). Where
// each thing goes and what it reads is in ArriveModel.cs, where the checks and the preview can see it. The keys are stock ones
// with their own picture taken off, so they sound and answer as every key on the console does.
using System;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using Ostranauts.ShipGUIs.Utilities;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Torchship.NavMods
{
    internal static class ArrivePanels
    {
        private static GameObject holder, good, bad;

        /// <summary>Puts this console's Approach panel where the console will find it.</summary>
        internal static void Fit(GUIOrbitDraw console, CondOwner nav)
        {
            if (!CrewSim.bShipEdit && !CrewSim.bDebugFightMode && !ArriveChip.In(nav, true)) return;
            if (good == null && !Build()) return;
            Panels.Put(console, good);
            Panels.Put(console, bad);
        }

        private static bool Build()
        {
            GameObject plate = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModFlightDynamics"), keys = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModCoursePlot");
            Texture2D back = BnwPanel.Picture(ArriveFace.Back, true), lit = BnwPanel.Picture(ArriveFace.Lit, true);
            if (plate == null || keys == null || back == null || lit == null) { Report.Once("The Approach panel could not be built", new Exception(back == null || lit == null ? "no picture of it" : "no stock panel to build it from")); return false; }
            if (holder == null)
            {
                holder = new GameObject("ArrivePanels");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
            }
            Transform key = keys.transform.Find("Container/btnCrsPlot");
            bad = Lay(plate, key, back, lit, ArriveChip.Panel + ArriveChip.Dmg, false);
            GameObject broken = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModFlightDynamicsDmg");
            Transform cover = broken == null ? null : broken.transform.Find("Container/pnlDamage");
            if (cover != null) UnityEngine.Object.Instantiate(cover.gameObject, bad.transform.Find("Container"), false).name = "pnlDamage";
            good = Lay(plate, key, back, lit, ArriveChip.Panel, true);
            return true;
        }

        private static GameObject Lay(GameObject plate, Transform key, Texture2D back, Texture2D lit, string name, bool works)
        {
            GameObject go = UnityEngine.Object.Instantiate(plate, holder.transform, false);     // the holder is off, so nothing on it wakes
            go.name = name;
            foreach (NavModBase old in go.GetComponents<NavModBase>()) UnityEngine.Object.DestroyImmediate(old);
            Transform box = go.transform.Find("Container"), title = box.Find("lblFlightDynamics");
            for (int i = box.childCount - 1; i >= 0; i--)
            {
                Transform t = box.GetChild(i);
                if (t != title && t.name != "bg" && t.name != "pnlEdges") UnityEngine.Object.DestroyImmediate(t.gameObject);
            }
            title.GetComponent<TMP_Text>().text = "APPROACH";
            Panels.Place(title, CruiseLayout.Title);

            // The plate is as wide as the screen makes it; the face keeps its shape, in the middle.
            RawImage face = BnwPanel.Layer<RawImage>(box, "face");
            face.texture = back;
            AspectRatioFitter fit = face.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = ArriveFace.Wide / ArriveFace.High;
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            for (int i = 0; i < 4; i++) Key(key, face.transform, "key" + i, ArriveFace.Key(i), back, works).AddComponent<GUIPointerListener>();
            Key(key, face.transform, "btnEngage", ArriveFace.Engage, back, works);
            if (!works)
            {
                foreach (Transform t in face.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = box.gameObject.layer;
                go.AddComponent<NavModBase>();
                return go;
            }
            for (int c = 0; c < 4; c++) for (int i = 0; i < ArriveFace.Digits[c]; i++) Light(face.transform, "digit" + c + i, ArriveFace.Digit(c, i), ArriveFace.OnSheet('0'), lit);
            Light(face.transform, "point", ArriveFace.Point, ArriveFace.PointOnSheet, lit);
            Light(face.transform, "colon", ArriveFace.Colon, ArriveFace.ColonOnSheet, lit);
            Light(face.transform, "hours", ArriveFace.Hours, ArriveFace.HoursOnSheet, lit);
            for (int i = 0; i < 4; i++) Light(face.transform, "phase" + i, ArriveFace.Phase(i), ArriveFace.PhaseOnSheet(i), lit);
            Light(face.transform, "lamp", ArriveFace.Lamp, ArriveFace.LampOnSheet, lit);
            foreach (Transform t in face.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = box.gameObject.layer;
            go.AddComponent<ArrivePanel>();
            return go;
        }

        /// <summary>A stock key showing its own piece of our picture, which darkens while it is down.</summary>
        private static GameObject Key(Transform from, Transform face, string name, ArriveFace.Rect r, Texture2D back, bool works)
        {
            Transform k = Panels.Copy(from, face, name, Of(r));
            Panels.Plain(k);
            for (int i = k.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(k.GetChild(i).gameObject);
            foreach (Graphic old in k.GetComponents<Graphic>()) UnityEngine.Object.DestroyImmediate(old);
            RawImage top = BnwPanel.Layer<RawImage>(k, "top");
            top.texture = back;
            top.uvRect = Cut(r, ArriveFace.Wide, ArriveFace.High);
            top.raycastTarget = works;
            Button b = k.GetComponent<Button>();
            b.targetGraphic = top;
            b.transition = Selectable.Transition.ColorTint;
            b.colors = new ColorBlock { normalColor = Color.white, highlightedColor = Color.white, pressedColor = new Color(0.72f, 0.72f, 0.72f), disabledColor = Color.white, colorMultiplier = 1f, fadeDuration = 0.03f };
            b.interactable = works;
            return k.gameObject;
        }

        private static void Light(Transform face, string name, ArriveFace.Rect at, ArriveFace.Rect cut, Texture2D lit)
        {
            RawImage i = BnwPanel.Layer<RawImage>(face, name);
            i.texture = lit;
            i.uvRect = Cut(cut, ArriveFace.SheetW, ArriveFace.SheetH);
            Panels.Place(i.transform, Of(at));
            i.enabled = false;
        }

        private static Layout.Box Of(ArriveFace.Rect r) { return new Layout.Box(r.X / ArriveFace.Wide, 1f - (r.Y + r.H) / ArriveFace.High, (r.X + r.W) / ArriveFace.Wide, 1f - r.Y / ArriveFace.High); }

        internal static Rect Cut(ArriveFace.Rect r, float w, float h) { return new Rect(r.X / w, 1f - (r.Y + r.H) / h, r.W / w, r.H / h); }
    }

    internal sealed class ArrivePanel : NavModBase
    {
        private readonly RawImage[][] digits = new RawImage[4][];
        private readonly RawImage[] phases = new RawImage[4];
        private readonly GUIPointerListener[] held = new GUIPointerListener[4];
        private readonly ArriveKeys keys = new ArriveKeys();
        private RawImage point, colon, hours, lamp;
        private bool wired;
        private int down = -1;              // the key being held
        private float next, errs;           // until when ERR goes on after the key is let go, s of real time

        protected override void Init()
        {
            base.Init();
            if (!wired)
            {
                Transform face = transform.Find("Container/face");
                Func<string, RawImage> of = name => face.Find(name).GetComponent<RawImage>();
                for (int c = 0; c < 4; c++)
                {
                    digits[c] = new RawImage[ArriveFace.Digits[c]];
                    for (int i = 0; i < digits[c].Length; i++) digits[c][i] = of("digit" + c + i);
                    phases[c] = of("phase" + c);
                    held[c] = face.Find("key" + c).GetComponent<GUIPointerListener>();
                }
                point = of("point"); colon = of("colon"); hours = of("hours"); lamp = of("lamp");
                face.Find("btnEngage").GetComponent<Button>().onClick.AddListener(Engage);
                wired = true;
            }
            Show();
        }

        private void Engage()
        {
            if (COSelf == null) return;
            Arriving c = Arrive.From(COSelf);
            if (c != null) Arrive.Drop(c, "SWITCHED OFF", true);
            else
            {
                string why = Arrive.Engage(COSelf, Arrive.Aimed(COSelf.ship));
                if (why != null) Arrive.Refuse(COSelf.ship, why);
            }
            Show();
        }

        // ------------------------------------------------------------- the keys, by the game's own clock

        private void Update()
        {
            if (!wired || COSelf == null) return;
            int now = -1;
            for (int i = 0; i < 4; i++) if (held[i].bPressed) now = i;
            if (now != down)
            {
                if (down >= 0) { if (keys.Err) errs = Time.unscaledTime + 2f; keys.Up(); }
                down = now;
                if (now >= 0) { errs = 0f; keys.Down(now / 2, now % 2 == 0 ? -1 : 1, Arrive.SetOf(COSelf)); Turn(0f); }
            }
            else if (now >= 0) Turn(CrewSim.TimeElapsedScaled());
            if (now >= 0 || Time.unscaledTime < errs) Show();
        }

        private void Turn(float dt)
        {
            Arrive.Keep(COSelf, keys.Hold(Arrive.SetOf(COSelf), dt));
        }

        private void OnDisable()
        {
            down = -1;
            keys.Up();
            errs = 0f;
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
            bool err = down >= 0 && keys.Err || Time.unscaledTime < errs;
            ArriveShown s = Arrive.Shown(COSelf, err, Time.unscaledTime % 0.5f < 0.3f);
            for (int c = 0; c < 4; c++)
            {
                for (int i = 0; i < digits[c].Length; i++)
                {
                    char d = s.Words[c][i];
                    Light(digits[c][i], d != ' ');
                    if (d != ' ') digits[c][i].uvRect = ArrivePanels.Cut(ArriveFace.OnSheet(d), ArriveFace.SheetW, ArriveFace.SheetH);
                }
                Light(phases[c], (int)s.Phase == c);
            }
            Light(point, s.Point);
            Light(colon, s.Colon);
            Light(hours, s.Hours);
            Light(lamp, s.On);
        }

        private static void Light(RawImage i, bool on) { if (i.enabled != on) i.enabled = on; }
    }

    [HarmonyPatch(typeof(GUIOrbitDraw), "LoadModules")]
    internal static class ArrivePanelPatch
    {
        private static void Prefix(GUIOrbitDraw __instance, CondOwner coNav)
        {
            try { ArrivePanels.Fit(__instance, coNav); }
            catch (Exception e) { Report.Once("Building the Approach panel failed", e); }
        }
    }
}
