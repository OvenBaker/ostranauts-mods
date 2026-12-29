using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Torchship
{
    /// <summary>
    /// The ring reactor's manual: a book like the game's own fusion manual, to be read in the hand or, while it is in the ring's
    /// pocket, at the ring's panels. The game reads a manual's pages from its own folder only, so ours are given to it here.
    /// </summary>
    internal static class RingManual
    {
        internal const string Item = "ItmTsRingManual", Stock = "ItmBookFusionManual01";
        private const string PanelMap = "TsRingManual", Pages = "TsRing", Title = "Valadares Ring Manual";

        /// <summary>Makes the book into the batch. Null when it can be made.</summary>
        internal static string Prepare(FittingParts.Batch b)
        {
            JsonCondOwner stock;
            if (!DataHandler.dictCOs.TryGetValue(Stock, out stock) || stock == null || stock.aStartingConds == null) return "the stock book " + Stock + " is not in the game's data";
            Dictionary<string, string> map;
            if (stock.mapGUIPropMaps == null || stock.mapGUIPropMaps.Length != 2 || !DataHandler.dictGUIPropMaps.TryGetValue(stock.mapGUIPropMaps[1], out map) || map == null) return "the stock book's pages are not in the game's data";
            JsonCondOwner co = Family.Copy(stock);
            co.strName = Item;
            co.strNameShort = "Manual"; co.strNameFriendly = "Manual: Valadares Ring";
            co.strDesc = "The operating manual that Forjas Valadares of the Labyrinth, Mars, packs with each ring reactor. Portuguese on the left, English on the right. It covers cooling, tuning, lighting and running the ring. Kept in the pocket on the ring's cradle, it can be read at the ring's panels.";
            // The stock book's marks but for the maker's and the one that says which reactor it is about.
            co.aStartingConds = Array.FindAll(stock.aStartingConds, l => { string head = TankModel.Head(l); return head != "IsSulaiman" && head != "IsFusionManual"; });
            co.mapGUIPropMaps = new[] { stock.mapGUIPropMaps[0], PanelMap };
            b.Panels[PanelMap] = new Dictionary<string, string>(map) { ["strFriendlyName"] = Title, ["strManual"] = Pages };
            b.ExtraCos.Add(co);
            b.Loot[Item] = new Loot { strName = Item, strType = "item", aCOs = new[] { Item + "=1.0x1" }, aLoots = new string[0] };
            return null;
        }

        internal static void Install(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(GUIMultiSheet), "SetUI"), prefix: new HarmonyMethod(typeof(RingManual), nameof(SetUIPre)));
            h.Patch(AccessTools.Method(typeof(DataHandler), "LoadPNG", new[] { typeof(string), typeof(bool), typeof(bool) }), prefix: new HarmonyMethod(typeof(RingManual), nameof(LoadPre)));
        }

        /// <summary>Opens our pages in the game's own reader. It shows the first page alone on the right and pairs the rest from the second, so a cover goes in front to keep each page beside its translation.</summary>
        private static bool SetUIPre(GUIMultiSheet __instance)
        {
            try
            {
                string which;
                if (!__instance.GetPropMap().TryGetValue("strManual", out which) || which != Pages) return true;
                List<string> pages = new List<string> { RingBook.Pictures[0] };
                pages.AddRange(RingBook.Pictures);
                Traverse t = Traverse.Create(__instance);
                t.Field("aPages").SetValue(pages);
                t.Method("SetPage", new[] { typeof(int) }).GetValue(1);
            }
            catch (Exception e) { Report.Once("The ring reactor's manual could not be opened", e); }
            return false;
        }

        private static void LoadPre(string strFileName)
        {
            if (strFileName == null || !strFileName.StartsWith("RingManual", StringComparison.Ordinal) || DataHandler.dictImages == null) return;
            try { Texture2D t = Picture(strFileName); if (t != null) DataHandler.dictImages[strFileName] = t; }
            catch (Exception e) { Report.Once("One of the ring manual's pages could not be shown", e); }
        }

        private static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();
        /// <summary>A page or the strip above it. With smaller copies of itself, because a page shows at about half its size and its small print would crawl.</summary>
        internal static Texture2D Picture(string name)
        {
            Texture2D t;
            if (pictures.TryGetValue(name, out t) && t != null) return t;
            byte[] data = Equipment.Art(name);
            if (data == null) return null;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave, name = name };
            if (!t.LoadImage(data, true)) { UnityEngine.Object.Destroy(t); return null; }
            t.filterMode = FilterMode.Bilinear; t.mipMapBias = -0.5f;
            return pictures[name] = t;
        }
    }

    /// <summary>
    /// The manual at a ring panel, laid over everything else on it: a strip of it tucked at the lower edge, or the open book. How
    /// it behaves is in RingBook; this is the pictures and the hand. After GUIOrbitDraw's note: the same quarter second, the same paper.
    /// </summary>
    internal sealed class RingManualView : MonoBehaviour, ICanvasRaycastFilter
    {
        private readonly RingBook book = new RingBook();
        private CondOwner core;
        private int own, leaf = -1;
        private RectTransform panel, sheets, tuck;
        private RawImage bar, left, right;
        private float up, look, grabX, grabY;
        private bool holding;
        private FacePic strip;
        private string kept;
        private const string Key = "tsManual";

        internal static RingManualView On(RectTransform panel, CondOwner core, int own, FacePic strip)
        {
            GameObject go = new GameObject("manual", typeof(RectTransform));
            go.transform.SetParent(panel, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            go.SetActive(false);
            RingManualView v = go.AddComponent<RingManualView>();
            v.panel = panel; v.core = core; v.own = own; v.strip = strip;
            v.Lay();
            RingHand hand = go.AddComponent<RingHand>();
            hand.Panel = panel; hand.Down = v.Down; hand.Drag = v.Drag; hand.Up = v.Up;
            return v;
        }

        private void Lay()
        {
            RawImage t = Image(transform, "tuck", BnwPanel.Picture("RingParts.png"));
            tuck = t.rectTransform;
            tuck.pivot = new Vector2((RingBook.TuckW - strip.Left) / strip.Wide, -strip.Foot / strip.High);       // its top right corner, inside the shadow round it
            t.uvRect = new Rect((float)strip.X / t.texture.width, 1f - (float)(strip.Y + strip.H) / t.texture.height, (float)strip.W / t.texture.width, (float)strip.H / t.texture.height);
            GameObject go = new GameObject("book", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            sheets = (RectTransform)go.transform;
            bar = Image(sheets, "bar", RingManual.Picture("RingManualBar.png")); left = Image(sheets, "left", null); right = Image(sheets, "right", null);
            Part(bar, 0f, RingBook.LeafH / RingBook.High, 1f, 1f); Part(left, 0f, 0f, 0.5f, RingBook.LeafH / RingBook.High); Part(right, 0.5f, 0f, 1f, RingBook.LeafH / RingBook.High);
        }
        private static RawImage Image(Transform on, string name, Texture2D picture) { RawImage i = BnwPanel.Layer<RawImage>(on, name); i.texture = picture; i.raycastTarget = true; return i; }
        private static void Part(RawImage i, float x0, float y0, float x1, float y1) { i.rectTransform.anchorMin = new Vector2(x0, y0); i.rectTransform.anchorMax = new Vector2(x1, y1); }
        private static void Put(RectTransform rt, float x, float y, float w, float h, float lean, float scale)
        {
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.sizeDelta = new Vector2(w * scale, h * scale); rt.anchoredPosition = new Vector2(x * scale, y * scale);
            rt.localRotation = Quaternion.Euler(0f, 0f, -lean);
        }

        /// <summary>Once a frame, from the panel, which goes on when the book is not there. showing: the panel is the one in front.</summary>
        internal void Tick(bool showing)
        {
            if (Time.unscaledTime >= look)
            {
                look = Time.unscaledTime + 0.5f;
                bool here = InPocket(core);
                if (!here && gameObject.activeSelf && book.Raised) { book.Drop(); Keep(); }
                if (here != gameObject.activeSelf) { gameObject.SetActive(here); up = Aim; }
            }
            if (!gameObject.activeSelf) return;
            Recall();
            if (!showing) up = Aim;                                                       // it is the one book: a panel comes up with it as it was left at the other
            up = Mathf.MoveTowards(up, Aim, Time.unscaledDeltaTime / RingBook.Seconds);
            Show();
        }
        private float Aim { get { return book.Raised ? 1f : 0f; } }

        private static bool InPocket(CondOwner core)
        {
            List<CondOwner> held = core.GetCOs(true);
            return held != null && held.Exists(c => c != null && c.strCODef == RingManual.Item);
        }

        private void Show()
        {
            float scale = panel.rect.width / RingFace.W;
            Canvas canvas = tuck.GetComponent<RawImage>().canvas;
            Vector2 foot;
            Camera eye = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, new Vector2(Screen.width / 2f, 0f), eye, out foot)) book.ScreenFoot = (foot.y - panel.rect.yMin) / scale;
            Put(tuck, RingBook.TuckX, book.TuckTop(up), strip.Wide, strip.High, RingBook.TuckLean, scale);
            tuck.gameObject.SetActive(up < 1f);
            sheets.gameObject.SetActive(up > 0f);
            if (up <= 0f) return;
            float x, y, lean;
            book.Place(up, out x, out y, out lean);
            Put(sheets, x, y, RingBook.Wide, RingBook.High, lean, scale);
            if (leaf == book.Leaf) return;
            leaf = book.Leaf;
            left.texture = RingManual.Picture(RingBook.Pictures[leaf]); right.texture = RingManual.Picture(RingBook.Pictures[leaf + 1]);
            const int strips = RingBook.Leaves / 2;
            float half = 0.5f / bar.texture.height;                                       // half a point off each edge, or the next strip shows at it
            bar.uvRect = new Rect(0f, 1f - (leaf / 2 + 1f) / strips + half, 1f, 1f / strips - 2f * half);
        }

        public bool IsRaycastLocationValid(Vector2 screen, Camera eye)
        {
            Vector2 at;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, screen, eye, out at)) return false;
            float scale = panel.rect.width / RingFace.W;
            return book.At((at.x - panel.rect.xMin) / scale, (at.y - panel.rect.yMin) / scale, up) != RingBook.Part.None;
        }

        private void Down(float x, float y)
        {
            if (up > 0f && up < 1f) return;                                               // as the console's note: no second pull while it moves
            switch (book.At(x, y, up))
            {
                case RingBook.Part.Tuck: book.Raise(own); Rustle(true); Keep(); break;
                case RingBook.Part.Shut: book.Drop(); Rustle(false); Keep(); break;
                case RingBook.Part.On: if (book.Turn(1)) { Rustle(true); Keep(); } break;
                case RingBook.Part.Back: if (book.Turn(-1)) { Rustle(false); Keep(); } break;
                case RingBook.Part.Page: holding = true; grabX = x - book.X; grabY = y - book.Y; break;
            }
        }
        private void Drag(float x, float y) { if (holding) book.Move(x - grabX, y - grabY); }
        private void Up() { if (holding) Keep(); holding = false; }
        private static void Rustle(bool first) { if (AudioManager.am != null) AudioManager.am.PlayAudioEmitter(first ? "ShipUIPaperRustle01" : "ShipUIPaperRustle02", false); }

        // It is kept in the reactor's own settings, where the other panel reads it.
        private void Keep() { Dictionary<string, string> map; if (core != null && core.mapGUIPropMaps != null && core.mapGUIPropMaps.TryGetValue(RingThrustPanel.Key, out map)) map[Key] = kept = book.Save(); }
        private void Recall()
        {
            Dictionary<string, string> map; string now;
            if (holding || !core.mapGUIPropMaps.TryGetValue(RingThrustPanel.Key, out map) || !map.TryGetValue(Key, out now) || now == kept) return;
            kept = now; book.Load(now);
        }
    }
}
