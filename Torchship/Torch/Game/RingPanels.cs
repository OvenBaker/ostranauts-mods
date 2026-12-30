using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Torchship
{
    /// <summary>
    /// Lays what a ring panel's drawing gives it over the panel's picture, as one mesh cut from one sheet. The panel is drawn
    /// afresh every frame, into a list that is kept; the mesh is only made again when something in the list is not where it was.
    /// </summary>
    internal sealed class RingGraphic : MaskableGraphic, IFaceSink
    {
        internal Texture2D Sheet;
        private struct Piece { public float Ax, Ay, Bx, By, Cx, Cy, Dx, Dy, U0, V0, U1, V1; public Color32 Tint; }
        private Piece[] laid = new Piece[640];
        private int had, count;
        private bool moved;

        public override Texture mainTexture { get { return Sheet != null ? Sheet : base.mainTexture; } }

        internal void Begin() { count = 0; moved = false; }
        void IFaceSink.Quad(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy, float u0, float v0, float u1, float v1, byte r, byte g, byte b, float alpha)
        {
            if (count == laid.Length) Array.Resize(ref laid, 2 * count);
            byte a = (byte)(255f * Mathf.Clamp01(alpha) + 0.5f);
            Piece p = laid[count];
            if (p.Ax != ax || p.Ay != ay || p.Bx != bx || p.By != by || p.Cx != cx || p.Cy != cy || p.Dx != dx || p.Dy != dy || p.U0 != u0 || p.V0 != v0 || p.U1 != u1 || p.V1 != v1
                || p.Tint.r != r || p.Tint.g != g || p.Tint.b != b || p.Tint.a != a)
            {
                p.Ax = ax; p.Ay = ay; p.Bx = bx; p.By = by; p.Cx = cx; p.Cy = cy; p.Dx = dx; p.Dy = dy; p.U0 = u0; p.V0 = v0; p.U1 = u1; p.V1 = v1; p.Tint = new Color32(r, g, b, a);
                laid[count] = p; moved = true;
            }
            count++;
        }
        internal void End() { if (moved || count != had) SetVerticesDirty(); had = count; }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (Sheet == null) return;
            Rect r = rectTransform.rect;
            float scale = r.width / RingFace.W, wide = 1f / Sheet.width, high = 1f / Sheet.height;
            UIVertex v = UIVertex.simpleVert;
            for (int i = 0; i < count; i++)
            {
                Piece p = laid[i];
                // The sheet's places are counted from the top, a texture's from the bottom.
                float u0 = p.U0 * wide, u1 = p.U1 * wide, v0 = 1f - p.V0 * high, v1 = 1f - p.V1 * high;
                int n = 4 * i;
                v.color = p.Tint;
                v.position = new Vector3(r.xMin + p.Ax * scale, r.yMin + p.Ay * scale); v.uv0 = new Vector2(u0, v0); vh.AddVert(v);
                v.position = new Vector3(r.xMin + p.Bx * scale, r.yMin + p.By * scale); v.uv0 = new Vector2(u1, v0); vh.AddVert(v);
                v.position = new Vector3(r.xMin + p.Cx * scale, r.yMin + p.Cy * scale); v.uv0 = new Vector2(u1, v1); vh.AddVert(v);
                v.position = new Vector3(r.xMin + p.Dx * scale, r.yMin + p.Dy * scale); v.uv0 = new Vector2(u0, v1); vh.AddVert(v);
                vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n, n + 2, n + 3);
            }
        }
    }

    /// <summary>
    /// A hand on something drawn in panel units: pressed, dragged, let go, and the wheel turned over it. The game waits for a drag
    /// to go some way before it calls it one; a knob is turned finely, so here it counts from the first point.
    /// </summary>
    internal sealed class RingHand : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler, IScrollHandler
    {
        /// <summary>The panel, whose own units the places are given in.</summary>
        internal RectTransform Panel;
        internal Action<float, float> Down, Drag;
        internal Action Up;
        internal Action<float, float, float> Wheel;
        private bool holding;

        private bool Place(PointerEventData e, Camera camera, out float x, out float y)
        {
            Vector2 at;
            x = y = 0f;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Panel, e.position, camera, out at)) return false;
            Rect r = Panel.rect;
            x = (at.x - r.xMin) * RingFace.W / r.width; y = (at.y - r.yMin) * RingFace.W / r.width;
            return true;
        }

        public void OnPointerDown(PointerEventData e)
        {
            float x, y;
            if (e.button != PointerEventData.InputButton.Left || !Place(e, e.pressEventCamera, out x, out y)) return;
            holding = true;
            Down(x, y);
        }
        public void OnInitializePotentialDrag(PointerEventData e) { e.useDragThreshold = false; }
        public void OnDrag(PointerEventData e) { float x, y; if (holding && e.button == PointerEventData.InputButton.Left && Place(e, e.pressEventCamera, out x, out y)) Drag(x, y); }
        public void OnPointerUp(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Release(); }
        private void OnDisable() { Release(); }
        private void Release() { if (!holding) return; holding = false; Up(); }
        public void OnScroll(PointerEventData e) { float x, y; if (Wheel != null && e.scrollDelta.y != 0f && Place(e, e.enterEventCamera, out x, out y)) Wheel(x, y, e.scrollDelta.y); }
    }

    /// <summary>One of the ring reactor's two panels in the game. It works on the reactor's own state and keeps nothing of its own but what its hand is on.</summary>
    internal abstract class RingPanel : GUIData
    {
        protected RingFace Face;
        private RingGraphic graphic;
        private RingManualView manual;
        /// <summary>What everything is laid on: the panel's own size and shape, at the top of the space the game gives it, with a ledge below for the manual (RingBook).</summary>
        protected RectTransform Board { get; private set; }
        private float quiet;                                                              // when the next small click may sound

        protected override void Awake()
        {
            igh = GetComponent<IGUIHarness>() ?? gameObject.AddComponent<IGUIHarness>();
            dictPropMap = new Dictionary<string, string>();
            strCOKey = ""; strFriendlyName = "";
        }

        private static readonly Color Surround = new Color32(21, 24, 28, 255);
        private static string sheet;
        internal static string PartList { get { return sheet ?? (sheet = System.Text.Encoding.UTF8.GetString(Equipment.Art("RingParts.txt") ?? new byte[0])); } }
        internal static bool Ready { get { return PartList.Length > 0 && BnwPanel.Picture("RingParts.png") != null && BnwPanel.Picture("RingCooling.png") != null && BnwPanel.Picture("RingPanel.png") != null; } }

        /// <summary>Clears the stock panel's parts off and lays ours: the panel's picture, whatever goes between, the moving parts, and the manual.</summary>
        protected void Build(CondOwner core, RingState state, string back, RingFace face, int leaf)
        {
            for (int i = transform.childCount - 1; i >= 0; i--) { GameObject old = transform.GetChild(i).gameObject; old.SetActive(false); Destroy(old); }
            RawImage round = BnwPanel.Layer<RawImage>(transform, "surround");
            round.color = Surround; round.raycastTarget = true;
            GameObject on = new GameObject("board", typeof(RectTransform));
            on.transform.SetParent(transform, false);
            Board = (RectTransform)on.transform;
            Board.anchorMin = new Vector2((1f - RingBook.Board) / 2f, 1f - RingBook.Board); Board.anchorMax = new Vector2((1f + RingBook.Board) / 2f, 1f);
            Board.offsetMin = Board.offsetMax = Vector2.zero;
            RawImage plate = BnwPanel.Layer<RawImage>(Board, "plate");
            plate.texture = BnwPanel.Picture(back); plate.raycastTarget = true;
            Face = face; Face.S = state; Face.Cue = Did;
            Under();
            graphic = BnwPanel.Layer<RingGraphic>(Board, "face");
            graphic.Sheet = BnwPanel.Picture("RingParts.png"); graphic.raycastTarget = true;
            RingHand hand = graphic.gameObject.AddComponent<RingHand>();
            hand.Panel = Board;
            hand.Down = Face.Down; hand.Drag = Face.Drag; hand.Up = Face.Up; hand.Wheel = Face.Wheel;
            manual = RingManualView.On(Board, core, leaf, Face.Find("tuck"));
        }
        /// <summary>Lays what goes over the panel's picture and under its moving parts.</summary>
        protected abstract void Under();
        /// <summary>Draws that again where it has changed.</summary>
        protected abstract void Move(RingState s, float seconds);

        private void Update()
        {
            if (graphic == null) return;
            CondOwner core = COSelf;
            if (manual != null && core != null && !core.bDestroyed) manual.Tick(bActive);
            if (!bActive) return;
            RingState s = core == null || core.bDestroyed || core.ship == null ? null : RingPanels.StateOf(core);
            if (s == null) { bActive = false; CrewSim.LowerUI(); return; }
            try
            {
                Face.S = s;
                Move(s, Time.unscaledDeltaTime);
                graphic.Begin(); Face.Draw(graphic, Time.unscaledDeltaTime); graphic.End();
            }
            catch (Exception e) { Report.Once("A ring reactor panel could not be drawn", e); }
        }

        private void Did(RingCue c)
        {
            CondOwner core = COSelf;
            if (core == null) return;
            // As on the page, time is brought back to normal while the ring is tuned: the loop answers the hand at the pace of the clock.
            if (c == RingCue.Tune && Time.timeScale > 1f) CrewSim.ResetTimeScale();
            if (c != RingCue.LidOpen && c != RingCue.LidShut && c != RingCue.Refused && RingPanels.Changed != null) RingPanels.Changed(core);
            if (AudioManager.am == null) return;
            if (c == RingCue.Refused) { AudioManager.am.PlayAudioEmitter("ShipUIReactorError", false, true); return; }
            if (c == RingCue.Tune || c == RingCue.Lever) { if (Time.unscaledTime < quiet) return; quiet = Time.unscaledTime + 0.12f; }
            AudioManager.am.PlayAudioEmitter(Sound(c), false);
        }
        private static string Sound(RingCue c)
        {
            switch (c)
            {
                case RingCue.ButtonOn: return "ShipUIBtnReactorCryoOn";
                case RingCue.ButtonOff: return "ShipUIBtnReactorCryoOff";
                case RingCue.Switch: return "ShipUIBtnReactorAlignOn";
                case RingCue.LidOpen: return "ShipUIBtnNSToggleOpen";
                case RingCue.LidShut: return "ShipUIBtnNSToggleClose";
                case RingCue.Fuel: return "ShipUIBtnReactorPelletOn";
                case RingCue.FuelOff: return "ShipUIBtnReactorPelletOff";
                case RingCue.Lit: return "ShipUIBtnReactorIgnitionOn";
                case RingCue.Mark: return "ShipUIBtnNSMinusIn";
                default: return "ShipUIKnobFocus";
            }
        }
    }

    /// <summary>The cooling panel, which the reactor opens on.</summary>
    internal sealed class RingCoolingPanel : RingPanel
    {
        private RingGraphic film;
        private double paper = double.NaN;
        private bool bus;
        private float next;

        internal void Open(CondOwner core, RingState state, Dictionary<string, string> dict, string key)
        {
            Build(core, state, "RingCooling.png", new CoolingFace(PartList), RingBook.CoolingLeaf);
            Init(core, dict, key);
            bActive = true;
        }
        protected override void Under() { film = BnwPanel.Layer<RingGraphic>(Board, "film"); film.Sheet = BnwPanel.Picture("RingParts.png"); }
        protected override void Move(RingState s, float seconds)
        {
            // the film creeps a quarter of a unit in a second, and in fast time a few units
            if (Time.unscaledTime < next || Math.Abs(s.Paper - paper) < 1.0 && s.Bus == bus) return;
            next = Time.unscaledTime + 0.1f; paper = s.Paper; bus = s.Bus;
            film.Begin(); ((CoolingFace)Face).Film(film); film.End();
        }
    }

    /// <summary>The ring panel, to the right of it: the field, its tuning, lighting and thrust.</summary>
    internal sealed class RingThrustPanel : RingPanel
    {
        internal const string Key = "TsRingPanel";
        private readonly RingScope scope = new RingScope();
        private Texture2D trace, glow;
        private float due;

        internal void Open(CondOwner core, RingState state, Dictionary<string, string> dict)
        {
            Build(core, state, "RingPanel.png", new ThrustFace(PartList) { SetLever = v => RingPanels.SetLever(COSelf, v), SetSafety = on => RingPanels.SetSafety(COSelf, on) }, RingBook.RingLeaf);
            Init(core, dict, Key);
        }

        protected override void Under() { glow = Glass("glow", RingScope.Soft); trace = Glass("trace", RingScope.Fine); Load(glow, scope.Glow); Load(trace, scope.Trace); }
        private Texture2D Glass(string name, int points)
        {
            RawImage image = BnwPanel.Layer<RawImage>(Board, name);
            RectTransform rt = image.rectTransform;
            const float x = ThrustFace.ScopeX, y = ThrustFace.ScopeY, r = ThrustFace.ScopeR;
            rt.anchorMin = new Vector2((x - r) / RingFace.W, (y - r) / RingFace.H); rt.anchorMax = new Vector2((x + r) / RingFace.W, (y + r) / RingFace.H);
            Texture2D t = new Texture2D(points, points, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            image.texture = t;
            return t;
        }
        private static void Load(Texture2D t, int[] points)
        {
            GCHandle h = GCHandle.Alloc(points, GCHandleType.Pinned);
            try { t.LoadRawTextureData(h.AddrOfPinnedObject(), points.Length * 4); t.Apply(false); }
            finally { h.Free(); }
        }
        protected override void Move(RingState s, float seconds)
        {
            due += seconds;
            if (due < RingScope.Tick) return;
            due = Math.Min(due - RingScope.Tick, RingScope.Tick);
            scope.Step(s, !CrewSim.Paused, Face.Burning);
            if (scope.GlowMoved) Load(glow, scope.Glow);
            if (scope.TraceMoved) Load(trace, scope.Trace);
        }
        private void OnDestroy() { if (trace != null) Destroy(trace); if (glow != null) Destroy(glow); }
    }

    /// <summary>Opens the ring reactor's panels where the game would open its own.</summary>
    internal static class RingPanels
    {
        /// <summary>The live state of the ring reactor this is, or null if it is not one. Set by the reactor part.</summary>
        internal static Func<CondOwner, RingState> StateOf = core => null;
        /// <summary>Told when a control on a panel has changed something in the state. A knob being dragged says so at every step.</summary>
        internal static Action<CondOwner> Changed;
        /// <summary>Asks the reactor for a setting of its thrust lever (false if it may not have it now), and for its safety on or off. Set by the reactor part, which shares both with the nav console.</summary>
        internal static Func<CondOwner, double, bool> SetLever;
        internal static Action<CondOwner, bool> SetSafety;

        internal const string CoolingTitle = "Valadares Ring Cooling", RingTitle = "Valadares Ring";

        internal static void Install(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(GUIReactor), "Init"), prefix: new HarmonyMethod(typeof(RingPanels), nameof(ReactorInitPre)));
            h.Patch(AccessTools.Method(typeof(IGUIHarness), "SetGUIDir"), prefix: new HarmonyMethod(typeof(RingPanels), nameof(SetDirPre)));
            RingManual.Install(h);
        }

        private static bool ReactorInitPre(GUIReactor __instance, CondOwner coSelf, Dictionary<string, string> dict, string strCOKey)
        {
            if (__instance == null || dict == null || strCOKey == null || coSelf == null) return true;
            RingState state = StateOf(coSelf);
            if (state == null) return true;
            try
            {
                if (!RingPanel.Ready) return true;
                Dictionary<string, string> ours;
                if (!coSelf.mapGUIPropMaps.TryGetValue(RingThrustPanel.Key, out ours) || ours == null) coSelf.mapGUIPropMaps[RingThrustPanel.Key] = ours = new Dictionary<string, string>();
                ours["strGUIPrefab"] = RingThrustPanel.Key; ours["strFriendlyName"] = RingTitle; ours["strGUIPrefabLeft"] = strCOKey;
                dict["strGUIPrefabRight"] = RingThrustPanel.Key; dict["strFriendlyName"] = CoolingTitle;
                __instance.enabled = false;
                RingCoolingPanel panel = __instance.gameObject.AddComponent<RingCoolingPanel>();
                UnityEngine.Object.Destroy(__instance);
                panel.Open(coSelf, state, dict, strCOKey);
            }
            catch (Exception e) { Report.Once("The ring reactor's cooling panel could not be opened", e); }
            return false;
        }

        private static GameObject holder, template;

        /// <summary>The game's reactor panel, switched off and bare: what the neighbour's slide in and out comes from.</summary>
        private static GameObject Template()
        {
            if (template != null) return template;
            GameObject prefab = Resources.Load<GameObject>("GUIShip/GUIReactor");
            if (prefab == null) return null;
            if (holder == null) { holder = new GameObject("TsRingPanels"); holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(holder); }
            GameObject copy = UnityEngine.Object.Instantiate(prefab, holder.transform);
            copy.name = RingThrustPanel.Key;
            GUIReactor stock = copy.GetComponent<GUIReactor>();
            if (stock != null) UnityEngine.Object.DestroyImmediate(stock);
            for (int i = copy.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(copy.transform.GetChild(i).gameObject);
            return template = copy;
        }

        private static bool SetDirPre(IGUIHarness __instance, CondOwner coSelf, string strGPMKey, string strDir)
        {
            if (strGPMKey != RingThrustPanel.Key || coSelf == null || __instance == null) return true;
            try
            {
                IGUIHarness open;
                if (coSelf.mapGUIRefs.TryGetValue(strGPMKey, out open) && open != null) return true;        // already up: the game links to it as it is
                RingState state = StateOf(coSelf);
                GameObject from = state != null ? Template() : null;
                if (from == null) return false;
                GameObject go = UnityEngine.Object.Instantiate(from, __instance.transform.parent, false);
                go.name = RingThrustPanel.Key;
                RingThrustPanel panel = go.AddComponent<RingThrustPanel>();
                coSelf.mapGUIRefs[strGPMKey] = go.GetComponent<IGUIHarness>();
                panel.Open(coSelf, state, coSelf.mapGUIPropMaps[strGPMKey]);
                go.GetComponent<Animator>().SetInteger("AnimState", IGUIHarness.ANIM_RIGHT);
                __instance.goUIRight = go;
            }
            catch (Exception e) { Report.Once("The ring reactor's second panel could not be opened", e); }
            return false;
        }
    }
}
