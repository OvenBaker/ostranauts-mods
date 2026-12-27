// The Air Data module's panel: Flight Dynamics' own plate, title, small lettering and black windows, set out in
// two columns. Nothing is drawn. Where things go is in AirLayout (AirModel.cs), where the checks can see it.
using System;
using System.Globalization;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using TMPro;
using UnityEngine;

namespace FlightPlan
{
    internal static class AirPanels
    {
        private static GameObject holder, good, bad;

        /// <summary>Puts this console's Air Data panel where the console will find it, as Panels.Fit does the plan's.</summary>
        internal static void Fit(GUIOrbitDraw console, CondOwner nav)
        {
            if (!CrewSim.bShipEdit && !CrewSim.bDebugFightMode && !Chip.Has(nav, AirChip.Panel, true)) return;
            if (good == null && !Build()) return;
            Panels.Put(console, good);
            Panels.Put(console, bad);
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
            bad = Lay(stock, AirChip.Panel + "Dmg", false);
            GameObject broken = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModFlightDynamicsDmg");
            Transform cover = broken == null ? null : broken.transform.Find("Container/pnlDamage");
            if (cover != null) UnityEngine.Object.Instantiate(cover.gameObject, bad.transform.Find("Container"), false).name = "pnlDamage";
            good = Lay(stock, AirChip.Panel, true);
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
            Panels.Place(title, AirLayout.Title);
            for (int i = 0; i < AirLayout.Labels.Length; i++)
            {
                TMP_Text l = Panels.Copy(label, box, "label" + i, AirLayout.Label(i)).GetComponent<TMP_Text>();
                Panels.Size(l, TextAlignmentOptions.Left, 4f, 8f);
                l.text = AirLayout.Labels[i];
                TMP_Text v = Panels.Copy(well, box, "well" + i, AirLayout.Well(i)).GetComponentInChildren<TMP_Text>(true);
                v.name = "value";
                v.text = "";
                v.enableWordWrapping = false;
                if (i != AirLayout.Mix) continue;
                TMP_Text names = Panels.Copy(v.transform, v.transform.parent, "names", AirLayout.MixPart(false)).GetComponent<TMP_Text>();
                Panels.Size(names, TextAlignmentOptions.Left, 5f, 10f);
                Panels.Place(v.transform, AirLayout.MixPart(true));
                Panels.Size(v, TextAlignmentOptions.Right, 5f, 10f);
            }
            UnityEngine.Object.DestroyImmediate(label.gameObject);
            UnityEngine.Object.DestroyImmediate(well.gameObject);
            if (works) go.AddComponent<AirPanel>(); else go.AddComponent<NavModBase>();
            return go;
        }
    }

    internal sealed class AirPanel : NavModBase
    {
        // The pale lettering of stock's Reserves and Target Data, and the amber of its Flight Dynamics.
        private static readonly Color Pale = new Color(0.8275f, 0.8275f, 0.8275f), Amber = new Color(1f, 0.8471f, 0f);

        private readonly TMP_Text[] values = new TMP_Text[AirLayout.Labels.Length];
        private TMP_Text names;
        private bool wired;
        private float next;

        protected override void Init()
        {
            base.Init();
            Transform box = transform.Find("Container");
            for (int i = 0; i < values.Length; i++) values[i] = box.Find("well" + i + "/value").GetComponent<TMP_Text>();
            names = box.Find("well" + AirLayout.Mix + "/names").GetComponent<TMP_Text>();
            names.color = Pale;
            box.Find("label" + AirLayout.Ram).gameObject.SetActive(AirData.HasRam);
            box.Find("well" + AirLayout.Ram).gameObject.SetActive(AirData.HasRam);
            wired = true;
            next = 0f;
        }

        protected override void UpdateUI()
        {
            if (!wired || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.2f;
            string[] now;
            string gases;
            bool hot = false;
            try { now = Lines(COSelf == null ? null : COSelf.ship, out hot, out gases); }
            catch (Exception e) { Report.Once("Reading the air failed", e); now = Lines(null, out hot, out gases); }
            if (names.text != gases) names.text = gases;
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i].text != now[i]) values[i].text = now[i];
                Color c = i == AirLayout.Ram && hot ? Amber : Pale;
                if (values[i].color != c) values[i].color = c;
            }
        }

        /// <summary>What each window says, in AirLayout's order, whether the ram temperature is near what shuts a scoop, and the names beside the mix window's shares.</summary>
        internal static string[] Lines(Ship ship, out bool hot, out string gases)
        {
            AirReading a;
            BodyOrbit body;
            hot = false;
            string[] s = new string[AirLayout.Labels.Length];
            for (int i = 0; i < s.Length; i++) s[i] = "-";
            Mix(null, out gases, out s[AirLayout.Mix]);
            if (!AirData.Read(ship, out a, out body)) return s;
            double ram = AirData.HasRam ? AirData.RamK(ship, body) : double.NaN;
            ram = Math.Max(ram, a.TempK);       // Ad Aspera works its distance in floats and can come out a hair under; no ram, still no figure
            hot = ram >= AirModel.WarmK;
            s[0] = body.strName;
            s[1] = Far(a.AltitudeKm, false);
            s[2] = Far(a.AboveAirKm, true);
            s[3] = Fast(a.Climb);
            s[4] = double.IsNaN(a.Airspeed) ? "-" : MathUtils.GetDistUnits(a.Airspeed / AirModel.MetresPerAu) + "/s";     // as Target Data writes VREL
            s[5] = Warm(ram);
            s[6] = double.IsNaN(a.Kpa) ? "-" : a.Kpa.ToString("F2", CultureInfo.InvariantCulture) + " kPa";
            s[7] = Warm(a.TempK);
            Mix(a.Mix, out gases, out s[AirLayout.Mix]);
            return s;
        }

        private static string Far(double km, bool sign)
        {
            return double.IsNaN(km) ? "-" : (sign && km > 0.0 ? "+" : "") + MathUtils.GetDistUnits(km / AirModel.KmPerAu);
        }

        /// <summary>A line for each gas, always as many: two columns, the names and the shares.</summary>
        private static void Mix(AirShare[] mix, out string names, out string shares)
        {
            string[] n = new string[AirModel.Shown], p = new string[AirModel.Shown];
            for (int i = 0; i < n.Length; i++)
            {
                double c = mix != null && i < mix.Length ? mix[i].Share * 100.0 : 0.0;
                bool some = c >= 0.005;
                n[i] = some ? mix[i].Gas : "-";
                p[i] = some ? c.ToString(c < 0.995 ? "0.00" : c < 9.95 ? "0.0" : "0", CultureInfo.InvariantCulture) + "%" : "-";
            }
            names = string.Join("\n", n);
            shares = string.Join("\n", p);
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
