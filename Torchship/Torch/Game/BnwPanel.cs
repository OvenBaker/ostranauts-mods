using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Torchship
{
    /// <summary>Lays a panel's moving parts over its picture, all of them one mesh cut from one sheet, and passes on what is pressed.</summary>
    internal sealed class FaceGraphic : MaskableGraphic, IFaceSink, IPointerClickHandler
    {
        internal BnwFace Face;
        internal Texture2D Sheet;
        internal Action<int> Pressed;
        private VertexHelper into;
        private float last = -1f, left, foot, scale, wide, high;

        public override Texture mainTexture { get { return Sheet != null ? Sheet : base.mainTexture; } }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (Face == null || Sheet == null) return;
            Rect r = rectTransform.rect;
            left = r.xMin; foot = r.yMin; scale = r.width / BnwFace.W; wide = 1f / Sheet.width; high = 1f / Sheet.height;
            float now = Time.unscaledTime, dt = last < 0f ? 0f : now - last;
            last = now; into = vh;
            try { Face.Draw(this, dt); }
            catch (Exception e) { vh.Clear(); Report.Once("A reactor panel could not be drawn", e); }
            finally { into = null; }
        }

        void IFaceSink.Quad(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy, float u0, float v0, float u1, float v1, byte r, byte g, byte b, float alpha)
        {
            int n = into.currentVertCount;
            Color32 tint = new Color32(r, g, b, (byte)(255f * Mathf.Clamp01(alpha) + 0.5f));
            // The sheet's places are counted from the top, a texture's from the bottom.
            u0 *= wide; u1 *= wide; v0 = 1f - v0 * high; v1 = 1f - v1 * high;
            Corner(ax, ay, u0, v0, tint); Corner(bx, by, u1, v0, tint); Corner(cx, cy, u1, v1, tint); Corner(dx, dy, u0, v1, tint);
            into.AddTriangle(n, n + 1, n + 2); into.AddTriangle(n, n + 2, n + 3);
        }

        private void Corner(float x, float y, float u, float v, Color32 tint)
        {
            UIVertex p = UIVertex.simpleVert;
            p.position = new Vector3(left + x * scale, foot + y * scale); p.uv0 = new Vector2(u, v); p.color = tint;
            into.AddVert(p);
        }

        public void OnPointerClick(PointerEventData e)
        {
            Vector2 at;
            if (e == null || e.button != PointerEventData.InputButton.Left || Face == null || Pressed == null
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.pressPosition, e.pressEventCamera, out at)) return;
            Rect r = rectTransform.rect;
            int does = Face.At((at.x - r.xMin) * BnwFace.W / r.width, (at.y - r.yMin) * BnwFace.W / r.width);
            if (does == 0) return;
            try { Pressed(does); }
            catch (Exception x) { Report.Once("A control on a reactor panel failed", x); }
        }
    }

    /// <summary>
    /// A Brave New World panel in the game: the picture of the panel at rest, its moving parts over that, and its heading,
    /// which is lettered by the game so that the reactor's name lives in RailName alone. It is drawn only while it is the panel
    /// in front.
    /// </summary>
    internal abstract class BnwPanel : GUIData
    {
        protected FaceGraphic Graphic;
        protected float Next;

        protected override void Awake()
        {
            igh = GetComponent<IGUIHarness>() ?? gameObject.AddComponent<IGUIHarness>();
            dictPropMap = new Dictionary<string, string>();
            strCOKey = ""; strFriendlyName = "";
        }

        private static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();

        internal static Texture2D Picture(string name, bool smaller = false)
        {
            Texture2D t;
            if (pictures.TryGetValue(name, out t) && t != null) return t;
            byte[] data = Equipment.Art(name);
            if (data == null) return null;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, smaller) { filterMode = smaller ? FilterMode.Trilinear : FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave, name = name };
            if (!t.LoadImage(data, true)) { Destroy(t); return null; }
            return pictures[name] = t;
        }

        private static string sheet;
        internal static string PartList { get { return sheet ?? (sheet = System.Text.Encoding.UTF8.GetString(Equipment.Art("BnwParts.txt") ?? new byte[0])); } }

        internal static bool Drawable(string back) { return PartList.Length > 0 && Picture(back) != null && Picture("BnwParts.png") != null; }

        internal static T Layer<T>(Transform on, string name) where T : Graphic
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(T));
            go.transform.SetParent(on, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            T graphic = go.GetComponent<T>();
            graphic.raycastTarget = false;
            return graphic;
        }

        /// <summary>Clears the stock panel's parts off and lays ours. like: any label of the game's that can draw the name.</summary>
        protected void Build(string back, BnwFace face, TMP_Text like)
        {
            GameObject label = like != null ? Instantiate(like.gameObject) : null;
            for (int i = transform.childCount - 1; i >= 0; i--) { GameObject old = transform.GetChild(i).gameObject; old.SetActive(false); Destroy(old); }
            RawImage plate = Layer<RawImage>(transform, "plate");
            plate.texture = Picture(back); plate.raycastTarget = true;
            if (label != null)
            {
                label.name = "heading"; label.transform.SetParent(transform, false); label.SetActive(true);
                RectTransform rt = (RectTransform)label.transform;
                float y = 587f / BnwFace.H, half = 14f / BnwFace.H;                // written on a line half way up its box
                rt.anchorMin = new Vector2(54f / BnwFace.W, y - half); rt.anchorMax = new Vector2(500f / BnwFace.W, y + half);
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; rt.localScale = Vector3.one; rt.localRotation = Quaternion.identity;
                TMP_Text text = label.GetComponent<TMP_Text>();
                text.enableAutoSizing = false; text.fontSize = 14f; text.fontStyle = FontStyles.Normal; text.enableWordWrapping = false; text.overflowMode = TextOverflowModes.Overflow;
                text.alignment = TextAlignmentOptions.BaselineLeft; text.margin = Vector4.zero; text.color = new Color32(0x17, 0x19, 0x1b, 0xff); text.raycastTarget = false;
                text.text = RailName.Heading;
            }
            Graphic = Layer<FaceGraphic>(transform, "face");
            Graphic.Face = face; Graphic.Sheet = Picture("BnwParts.png"); Graphic.Pressed = Press; Graphic.raycastTarget = true;
        }

        protected abstract void Press(int does);
        protected abstract void Read();
        /// <summary>What moves between one reading and the next.</summary>
        protected abstract void Move(float seconds);

        protected void Refresh() { Next = Time.unscaledTime + 0.1f; Read(); if (Graphic != null) Graphic.SetVerticesDirty(); }

        private void Update()
        {
            if (!bActive || Graphic == null) return;
            CondOwner core = COSelf;
            if (core == null || core.bDestroyed || core.ship == null || !core.HasCond("IsReactorIC")) { bActive = false; CrewSim.LowerUI(); return; }
            try
            {
                if (Time.unscaledTime >= Next) Refresh();
                Move(Time.unscaledDeltaTime);
                Graphic.SetVerticesDirty();
            }
            catch (Exception e) { Report.Once("A reactor panel could not be read", e); }
        }

        protected static void Sound(string name) { if (AudioManager.am != null) AudioManager.am.PlayAudioEmitter(name, false); }
        protected static void Refused() { if (AudioManager.am != null) AudioManager.am.PlayAudioEmitter("ShipUIReactorError", false, true); }
    }
}
