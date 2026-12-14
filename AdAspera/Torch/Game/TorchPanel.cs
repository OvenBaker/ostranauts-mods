using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace AdAspera.Torch
{
    /// <summary>
    /// The reactor's second screen. The game's panels are prefabs it loads by name from its own files, and a
    /// panel can name a neighbour on each side, which the game then draws a tab for and slides to. This adds
    /// a neighbour on the reactor panel's right. Since no prefab of ours is in the game's files, the screen is
    /// made from a copy of the reactor panel itself, with its own behaviour taken off, and handed over at the
    /// one place the game would otherwise go looking for it.
    ///
    /// This first version only proves the screen: it opens, slides, closes, and shows live numbers.
    /// </summary>
    internal sealed class TorchPanel : GUIData
    {
        internal const string Key = "AdAsperaEngineering";          // the screen's name on the reactor
        internal const string Prefab = "AdAsperaEngineering";       // what the game is told to load; never in its files
        private const string Title = "Reactor Engineering";

        private static GameObject holder, template;
        private static bool dumped;

        private GUI7Seg segHe3, segHe3Rate, segD, segDRate;
        private double lastEpoch = -1.0, lastHe, lastD, heRate, dRate;
        private float next;

        protected override void Awake()
        {
            base.Awake();
            Transform tf = transform;
            segHe3 = Seg(tf, "pnlFuel/pnlHe3");
            segHe3Rate = Seg(tf, "pnlFuel/pnlHe3Rate");
            segD = Seg(tf, "pnlFuel/pnlD");
            segDRate = Seg(tf, "pnlFuel/pnlDRate");
        }

        private static GUI7Seg Seg(Transform tf, string path)
        {
            Transform t = tf.Find(path);
            return t != null ? t.GetComponent<GUI7Seg>() : null;
        }

        public override void Init(CondOwner coSelf, Dictionary<string, string> dict, string coKey)
        {
            base.Init(coSelf, dict, coKey);
            strFriendlyName = Title;
            foreach (GUI7Seg seg in new[] { segHe3, segHe3Rate, segD, segDRate })
                if (seg != null) seg.State = GUI7Seg.STATE_ON;
            Refresh();
        }

        public override void UpdateUI() { Refresh(); }

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.25f;
            try { Refresh(); }
            catch (Exception e) { Report.Once("Reactor engineering screen failed", e); }
        }

        /// <summary>What is aboard, and what the drive is really burning: the tanks as counted, and their change over game time.</summary>
        private void Refresh()
        {
            CondOwner co = COSelf;
            Ship ship = co != null ? co.ship : null;
            TorchDrive.Rec rec = ship != null ? TorchDrive.ForShip(ship) : null;
            if (rec == null) return;
            TorchDrive.Count(ship, rec);
            double epoch = StarSystem.fEpoch;
            if (lastEpoch > 0.0 && epoch - lastEpoch >= 2.0)
            {
                double dt = epoch - lastEpoch;
                heRate = Math.Max(0.0, (lastHe - rec.He) / dt * 86400.0);
                dRate = Math.Max(0.0, (lastD - rec.D2O) / dt * 86400.0);
                lastEpoch = epoch; lastHe = rec.He; lastD = rec.D2O;
            }
            else if (lastEpoch <= 0.0 || epoch < lastEpoch) { lastEpoch = epoch; lastHe = rec.He; lastD = rec.D2O; }
            if (segHe3 != null) segHe3.SetValue((float)rec.He);
            if (segD != null) segD.SetValue((float)rec.D2O);
            if (segHe3Rate != null) segHe3Rate.SetValue((float)heRate);
            if (segDRate != null) segDRate.SetValue((float)dRate);
        }

        // ---------------------------------------------------------------- making the screen

        /// <summary>A copy of the reactor panel, kept switched off, with the reactor's own behaviour replaced by this one.</summary>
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
            // Everything but the fuel readouts is put away for now. Switched-off parts neither draw nor act.
            foreach (string path in new[] { "pnlBatt01", "pnlBatt02", "pnlPower", "pnlCoreTemp", "pnlCorePressCap", "pnlCoilPump", "pnlLamps", "pnlIgnit", "pnlInit" })
            {
                Transform part = copy.transform.Find(path);
                if (part != null) part.gameObject.SetActive(false);
            }
            copy.AddComponent<TorchPanel>();
            template = copy;
            return template;
        }

        /// <summary>The reactor panel's layout, written to the log once, so the real screen can be laid out against it.</summary>
        private static void Dump(Transform root)
        {
            try
            {
                StringBuilder sb = new StringBuilder("Reactor panel layout:\n");
                Walk(root, 0, sb);
                Plugin.Log.LogInfo(sb.ToString());
            }
            catch (Exception) { }
        }

        private static void Walk(Transform t, int depth, StringBuilder sb)
        {
            if (depth > 3 || sb.Length > 90000) return;
            sb.Append(' ', depth * 2).Append(t.name);
            RectTransform rt = t as RectTransform;
            if (rt != null) sb.Append("  anchors ").Append(rt.anchorMin.x.ToString("0.###")).Append(',').Append(rt.anchorMin.y.ToString("0.###")).Append('-')
                .Append(rt.anchorMax.x.ToString("0.###")).Append(',').Append(rt.anchorMax.y.ToString("0.###"))
                .Append(" offsets ").Append(rt.offsetMin.x.ToString("0")).Append(',').Append(rt.offsetMin.y.ToString("0")).Append('/').Append(rt.offsetMax.x.ToString("0")).Append(',').Append(rt.offsetMax.y.ToString("0"))
                .Append(" size ").Append(rt.rect.width.ToString("0")).Append('x').Append(rt.rect.height.ToString("0"));
            UnityEngine.UI.Image image = t.GetComponent<UnityEngine.UI.Image>();
            if (image != null && image.sprite != null) sb.Append(" sprite ").Append(image.sprite.name);
            sb.Append("  [");
            foreach (Component c in t.GetComponents<Component>())
                if (c != null && !(c is Transform) && !(c is CanvasRenderer)) sb.Append(c.GetType().Name).Append(' ');
            sb.Append("]");
            TMPro.TMP_Text label = t.GetComponent<TMPro.TMP_Text>();
            if (label != null && !string.IsNullOrEmpty(label.text)) sb.Append(" \"").Append(label.text.Replace("\n", " ")).Append('"');
            sb.Append('\n');
            // Seven-segment displays and meters are rows of the same image: no need to list those.
            if (t.GetComponent<GUI7Seg>() != null || t.GetComponent<GUILedMeter>() != null || t.name.StartsWith("pnlMeter", StringComparison.Ordinal)) return;
            for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), depth + 1, sb);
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
                // The reactor panel itself, live and laid out: the map for placing things on the second screen.
                if (!dumped) { dumped = true; Dump(__instance.transform); }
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
}
