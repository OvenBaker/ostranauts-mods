// The Air Data module's panel: Flight Dynamics' own plate, title, small lettering and black windows, set out in
// two columns, with the pressure and the air's mix across both under them. Nothing is drawn. Where things go is in
// AirLayout (AirDataModel.cs), where the checks can see it.
using System;
using System.Globalization;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using TMPro;
using UnityEngine;

namespace Torchship
{
    internal static class AirPanels
    {
        private static GameObject holder, good, bad;

        /// <summary>
        /// Puts this console's Air Data panel where the console will find it: a console looks for each module's panel among its
        /// own children before it looks in the game's files.
        /// </summary>
        internal static void Fit(GUIOrbitDraw console, CondOwner nav)
        {
            if (!CrewSim.bShipEdit && !CrewSim.bDebugFightMode && !AirDataChip.In(nav, true)) return;
            if (good == null && !Build()) return;
            Put(console, good);
            Put(console, bad);
        }

        private static bool Build()
        {
            GameObject stock = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModFlightDynamics");
            if (stock == null) { Report.Once("The Flight Dynamics panel to build from was not found", new Exception("no prefab")); return false; }
            if (holder == null)
            {
                holder = new GameObject("AirDataPanels");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
            }
            bad = Lay(stock, AirDataChip.Panel + "Dmg", false);
            GameObject broken = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModFlightDynamicsDmg");
            Transform cover = broken == null ? null : broken.transform.Find("Container/pnlDamage");
            if (cover != null) UnityEngine.Object.Instantiate(cover.gameObject, bad.transform.Find("Container"), false).name = "pnlDamage";
            good = Lay(stock, AirDataChip.Panel, true);
            return true;
        }

        private static GameObject Lay(GameObject stock, string name, bool works)
        {
            GameObject go = UnityEngine.Object.Instantiate(stock, holder.transform, false);     // the holder is off, so nothing on it wakes
            go.name = name;
            foreach (NavModBase old in go.GetComponents<NavModBase>()) UnityEngine.Object.DestroyImmediate(old);
            Transform box = go.transform.Find("Container"), title = box.Find("lblFlightDynamics"), label = box.Find("lblLift"), well = box.Find("pnlLift");
            for (int i = box.childCount - 1; i >= 0; i--)
            {
                Transform t = box.GetChild(i);
                if (t != title && t != label && t != well && t.name != "bg" && t.name != "pnlEdges") UnityEngine.Object.DestroyImmediate(t.gameObject);
            }
            title.GetComponent<TMP_Text>().text = "Air Data";
            Place(title, AirLayout.Title);
            for (int i = 0; i < AirLayout.Labels.Length; i++)
            {
                TMP_Text l = Copy(label, box, "label" + i, AirLayout.Label(i)).GetComponent<TMP_Text>();
                Size(l);
                l.text = AirLayout.Labels[i];
            }
            for (int i = 0; i < AirLayout.Windows; i++)
            {
                TMP_Text v = Copy(well, box, "well" + i, AirLayout.Well(i)).GetComponentInChildren<TMP_Text>(true);
                v.name = "value";
                v.text = "";
                v.enableWordWrapping = false;
                if (i >= AirLayout.Mix) v.fontSizeMax = 10f;        // the longest, sulphuric acid's, fits at this, and the three are to be alike
            }
            UnityEngine.Object.DestroyImmediate(label.gameObject);
            UnityEngine.Object.DestroyImmediate(well.gameObject);
            if (works) go.AddComponent<AirPanel>(); else go.AddComponent<NavModBase>();
            return go;
        }

        private static void Put(GUIOrbitDraw console, GameObject from)
        {
            if (from == null || console.transform.Find(from.name) != null) return;
            GameObject go = UnityEngine.Object.Instantiate(from, console.transform, false);
            go.name = from.name;
            go.transform.SetAsFirstSibling();
            go.SetActive(false);            // the console switches on the ones it has modules for
        }

        private static void Place(Transform t, AirLayout.Box b)
        {
            RectTransform r = (RectTransform)t;
            r.anchorMin = new Vector2(b.X0, b.Y0);
            r.anchorMax = new Vector2(b.X1, b.Y1);
            r.offsetMin = r.offsetMax = Vector2.zero;
            r.localScale = Vector3.one;
        }

        private static Transform Copy(Transform from, Transform to, string name, AirLayout.Box b)
        {
            GameObject go = UnityEngine.Object.Instantiate(from.gameObject, to, false);
            go.name = name;
            go.SetActive(true);
            Place(go.transform, b);
            return go.transform;
        }

        private static void Size(TMP_Text t)
        {
            t.alignment = TextAlignmentOptions.Left;
            t.margin = Vector4.zero;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Truncate;
            t.enableAutoSizing = true;
            t.fontSizeMin = 4f;
            t.fontSizeMax = 8f;
            t.raycastTarget = false;
        }
    }

    internal sealed class AirPanel : NavModBase
    {
        // The pale lettering of stock's Reserves and Target Data, and the amber of its Flight Dynamics.
        private static readonly Color Pale = new Color(0.8275f, 0.8275f, 0.8275f), Amber = new Color(1f, 0.8471f, 0f);

        private readonly TMP_Text[] values = new TMP_Text[AirLayout.Windows];
        private bool wired;
        private float next;

        protected override void Init()
        {
            base.Init();
            Transform box = transform.Find("Container");
            for (int i = 0; i < values.Length; i++) values[i] = box.Find("well" + i + "/value").GetComponent<TMP_Text>();
            wired = true;
            next = 0f;
        }

        protected override void UpdateUI()
        {
            if (!wired || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.2f;
            string[] now;
            bool hot = false;
            try { now = Lines(COSelf == null ? null : COSelf.ship, out hot); }
            catch (Exception e) { Report.Once("Reading the air failed", e); now = Lines(null, out hot); }
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i].text != now[i]) values[i].text = now[i];
                Color c = i == AirLayout.Ram && hot ? Amber : Pale;
                if (values[i].color != c) values[i].color = c;
            }
        }

        /// <summary>The body Target Data gives a ship's range and speed against: the one that pulls hardest, or a station's parent.</summary>
        private static BodyOrbit Reference(ShipSitu at)
        {
            BodyOrbit b = string.IsNullOrEmpty(at.strBOPORShip) ? null : CrewSim.system.GetBO(at.strBOPORShip);
            return b != null && b.IsPlaceholder() ? b.boParent : b;
        }

        /// <summary>The figures for this ship now. False if there is no saying.</summary>
        internal static bool Read(Ship ship, out AirReading now)
        {
            BodyOrbit body;
            ScoopModel.Air air = OutsideAir.Of(ship, out body);
            now = new AirReading();
            if (body == null) return false;
            ShipSitu at = ship.objSS;
            const double Km = AirDataModel.KmPerAu;
            double size = at.GetRadiusAU() * Km, vx = at.vVelX - body.dVelX, vy = at.vVelY - body.dVelY;
            bool held = OutsideAir.Held(at) || (at._dockGroup != null && OutsideAir.Held(at._dockGroup.Anchor));
            now = AirDataModel.Read(air, Math.Sqrt(vx * vx + vy * vy) * AirDataModel.MetresPerAu, held, at.GetDistance(body.dXReal, body.dYReal) * Km + size - OutsideAir.EdgeKm(body));
            // Beside a small moon the air is the moon's, though the planet still pulls harder. The height and climb are the planet's, as Target Data's are.
            BodyOrbit by = Reference(at) ?? body;
            if (by.IsAsteroidField) return true;        // a cloud of rocks: it has no surface
            by.UpdateTime(StarSystem.fEpoch);
            now.AltitudeKm = AirDataModel.AltitudeKm(at.GetDistance(by.dXReal, by.dYReal) * Km, by.fRadiusKM, size);
            now.Climb = AirDataModel.Climb(at.vPosx - by.dXReal, at.vPosy - by.dYReal, at.vVelX - by.dVelX, at.vVelY - by.dVelY);
            return true;
        }

        /// <summary>What each window says, in AirLayout's order, and whether the ram temperature is near what shuts a scoop.</summary>
        internal static string[] Lines(Ship ship, out bool hot)
        {
            AirReading a;
            hot = false;
            string[] s = new string[AirLayout.Windows];
            for (int i = 0; i < s.Length; i++) s[i] = "-";
            if (!Read(ship, out a)) return s;
            hot = a.RamK >= AirDataModel.WarmK;
            s[0] = Far(a.AltitudeKm, false);
            s[1] = Fast(a.Climb);
            s[AirLayout.AirTemp] = Warm(a.TempK);
            s[3] = Far(a.AboveAirKm, true);
            s[4] = double.IsNaN(a.Airspeed) ? "-" : MathUtils.GetDistUnits(a.Airspeed / AirDataModel.MetresPerAu) + "/s";     // as Target Data writes VREL
            s[AirLayout.Ram] = Warm(a.RamK);
            s[AirLayout.Pressure] = double.IsNaN(a.Kpa) ? "-" : a.Kpa.ToString("F2", CultureInfo.InvariantCulture) + " kPa";
            for (int i = 0; a.Mix != null && i < a.Mix.Length; i++) s[AirLayout.Mix + i] = Part(a.Mix[i]);
            return s;
        }

        private static string Far(double km, bool sign)
        {
            return double.IsNaN(km) ? "-" : (sign && km > 0.0 ? "+" : "") + MathUtils.GetDistUnits(km / AirDataModel.KmPerAu);
        }

        private static string Part(AirShare g)
        {
            double c = g.Share * 100.0;
            return c < 0.005 ? "-" : g.Gas + " " + c.ToString(c < 0.995 ? "0.00" : c < 9.95 ? "0.0" : "0", CultureInfo.InvariantCulture) + "%";
        }

        private static string Fast(double v)
        {
            if (double.IsNaN(v)) return "-";
            string s = v.ToString(Math.Abs(v) < 99.95 ? "0.0" : "0", CultureInfo.InvariantCulture);
            if (s == "-0.0") s = "0.0";
            return (v > 0.0 && s != "0.0" ? "+" : "") + s + " m/s";
        }

        private static string Warm(double k) { return double.IsNaN(k) ? "-" : MathUtils.GetTemperatureString(k); }
    }

    [HarmonyPatch(typeof(GUIOrbitDraw), "LoadModules")]
    internal static class AirPanelPatch
    {
        private static void Prefix(GUIOrbitDraw __instance, CondOwner coNav)
        {
            try { AirPanels.Fit(__instance, coNav); }
            catch (Exception e) { Report.Once("Building the Air Data panel failed", e); }
        }
    }
}
