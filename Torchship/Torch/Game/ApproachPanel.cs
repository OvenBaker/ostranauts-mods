// The Approach View module's panel: Zhuangzi's own plate (res/NavModApproachView.png) with a tube let into it. The sums and
// the picture are in ApproachModel.cs and how it shows on the glass in ApproachArt.cs, where the checks and the preview can
// see them.
using System;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using Ostranauts.ShipGUIs.Utilities;
using Ostranauts.Ships.Sensors;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Torchship
{
    internal static class ApproachPanels
    {
        private const string Plate = "NavModApproachView.png";
        // The glass and the plain strip over the red band, in shares of the plate from its foot, as they are in the picture.
        internal static readonly Vector2 GlassLow = new Vector2(62f / 1024f, 1f - 1350f / 1536f), GlassHigh = new Vector2(963f / 1024f, 1f - 250f / 1536f);
        private static readonly Vector2 TitleLow = new Vector2(0.09f, 1f - 128f / 1536f), TitleHigh = new Vector2(0.91f, 1f - 22f / 1536f);

        private static GameObject holder, good, bad;

        /// <summary>Puts this console's Approach View panel where the console looks first: among its own children.</summary>
        internal static void Fit(GUIOrbitDraw console, CondOwner nav)
        {
            if (!CrewSim.bShipEdit && !CrewSim.bDebugFightMode && !ApproachChip.In(nav, true)) return;
            if (good == null && !Build()) return;
            Put(console, good);
            Put(console, bad);
        }

        private static bool Build()
        {
            GameObject stock = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModFlightDynamics");
            Texture2D plate = BnwPanel.Picture(Plate);
            if (stock == null || plate == null) { Report.Once("The Approach View panel could not be built", new Exception(plate == null ? "no picture of its plate" : "no stock panel to hang it on")); return false; }
            if (holder == null)
            {
                holder = new GameObject("ApproachPanels");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
            }
            bad = Lay(stock, plate, ApproachChip.Panel + "Dmg", false);
            GameObject broken = Resources.Load<GameObject>("GUIShip/GUIOrbitDraw/NavModTargetDataDmg");
            Transform hole = broken == null ? null : broken.transform.Find("Container/imgDamage");
            if (hole != null)
            {
                RectTransform r = (RectTransform)UnityEngine.Object.Instantiate(hole.gameObject, bad.transform.Find("Container"), false).transform;
                r.name = "imgDamage";
                Stretch(r, GlassLow, GlassHigh);
            }
            good = Lay(stock, plate, ApproachChip.Panel, true);
            return true;
        }

        /// <summary>The stock panel with everything taken off it but what lets it be moved about the console, and ours put on.</summary>
        private static GameObject Lay(GameObject stock, Texture2D plate, string name, bool works)
        {
            GameObject go = UnityEngine.Object.Instantiate(stock, holder.transform, false);     // the holder is off, so nothing on it wakes
            go.name = name;
            foreach (NavModBase old in go.GetComponents<NavModBase>()) UnityEngine.Object.DestroyImmediate(old);
            Transform box = go.transform.Find("Container"), title = box.Find("lblFlightDynamics"), back = box.Find("bg");
            for (int i = box.childCount - 1; i >= 0; i--)
            {
                Transform t = box.GetChild(i);
                if (t != title && t != back) UnityEngine.Object.DestroyImmediate(t.gameObject);
            }
            // The console colours the picture named "bg" while a panel is dragged: that one stays, underneath, and the plate takes its warning from it.
            RawImage face = BnwPanel.Layer<RawImage>(box, "plate");
            face.texture = plate;
            face.gameObject.AddComponent<ApproachPlate>().Back = back.GetComponent<Image>();
            title.SetAsLastSibling();
            TMP_Text words = title.GetComponent<TMP_Text>();
            words.text = "APPROACH VIEW";
            words.color = new Color(0.16f, 0.15f, 0.14f);
            words.alignment = TextAlignmentOptions.Center;
            words.enableWordWrapping = false;
            words.enableAutoSizing = true;
            words.fontSizeMin = 4f; words.fontSizeMax = 13f;
            words.raycastTarget = false;
            Stretch((RectTransform)title, TitleLow, TitleHigh);
            if (works)
            {
                TubeGraphic glass = BnwPanel.Layer<TubeGraphic>(box, "tube");
                Stretch(glass.rectTransform, GlassLow, GlassHigh);
                go.AddComponent<ApproachPanel>();
            }
            else go.AddComponent<NavModBase>();
            return go;
        }

        private static void Stretch(RectTransform r, Vector2 low, Vector2 high)
        {
            r.anchorMin = low; r.anchorMax = high;
            r.offsetMin = r.offsetMax = Vector2.zero;
            r.localScale = Vector3.one;
        }

        private static void Put(GUIOrbitDraw console, GameObject from)
        {
            if (from == null || console.transform.Find(from.name) != null) return;
            GameObject go = UnityEngine.Object.Instantiate(from, console.transform, false);
            go.name = from.name;
            go.transform.SetAsFirstSibling();
            go.SetActive(false);            // the console switches on the ones it has modules for
        }
    }

    /// <summary>The plate reddens where the panel will not fit, as the stock ones do.</summary>
    internal sealed class ApproachPlate : MonoBehaviour
    {
        public Image Back;
        private RawImage face;

        private void LateUpdate()
        {
            if (Back == null || (face == null && (face = GetComponent<RawImage>()) == null)) return;
            Color b = Back.color, want = b.r > b.b ? new Color(1f, 0.6f, 0.6f) : Color.white;      // Draggable.CheckFit's two colours
            if (face.color != want) face.color = want;
        }
    }

    internal sealed class ApproachPanel : NavModBase
    {
        private sealed class Picture : TubeGraphic.IPicture
        {
            internal readonly TubePen Fair = new TubePen(), Bad = new TubePen();
            internal bool Dirty = true;
            public bool Step() { bool was = Dirty; Dirty = false; return was; }
            public void Draw(ITubeSink to, Rect r) { ApproachArt.Lay(to, r, Fair.Strokes, Bad.Strokes, Mathf.Clamp(Plugin.TubeGlow.Value, 0f, 2f)); }
        }

        private Picture picture;
        private float next;

        protected override void Init()
        {
            base.Init();
            if (picture == null)
            {
                picture = new Picture();
                transform.Find("Container/tube").GetComponent<TubeGraphic>().Picture = picture;
            }
            next = 0f;
        }

        protected override void UpdateUI()
        {
            if (picture == null || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.1f;
            ApproachSight s = new ApproachSight();
            try { s = ApproachEye.Look(COSelf == null ? null : COSelf.ship, GUIOrbitDraw.CrossHairTarget, _guiOrbitDraw, dictPropMap); }
            catch (Exception e) { Report.Once("Reading the approach failed", e); }
            ApproachSheet.Write(picture.Fair, picture.Bad, ApproachModel.Read(s), s.Name, Time.unscaledTime % 0.8f < 0.55f);
            picture.Dirty = true;
        }
    }

    /// <summary>Reads the ship and its target out of the game.</summary>
    internal static class ApproachEye
    {
        private const double Metres = AirDataModel.MetresPerAu, Km = AirDataModel.KmPerAu;
        private static readonly AccessTools.FieldRef<Ship, double> Skill = AccessTools.FieldRefAccess<Ship, double>("fFuelEfficiencyMod");

        internal static ApproachSight Look(Ship ship, NavPOI poi, GUIOrbitDraw console, System.Collections.Generic.Dictionary<string, string> map)
        {
            ApproachSight s = new ApproachSight();
            ShipSitu me = ship == null ? null : ship.objSS;
            if (me == null || poi == null || CrewSim.system == null || !poi.IsShipOrOrbit() || poi.Ship == ship) return s;
            ShipSitu it = poi.Ship != null && !poi.Ship.bDestroyed ? poi.Ship.objSS : poi.bodyOrbit == null && poi.stellarObj != null ? poi.stellarObj.objSS : null;
            if (it == null && poi.bodyOrbit == null) return s;

            // Where it is now, whatever hour the map is wound on to.
            double x, y, vx, vy, ahead = poi.fTargetFuture;
            poi.fTargetFuture = 0.0;
            try { poi.GetSXY(out x, out y); }
            finally { poi.fTargetFuture = ahead; }
            poi.GetVSXY(out vx, out vy);
            s.Dx = (x - me.vPosx) * Metres; s.Dy = (y - me.vPosy) * Metres;
            s.Vx = (me.vVelX - vx) * Metres; s.Vy = (me.vVelY - vy) * Metres;
            s.Facing = me.fRot;
            s.Contact = Metres * (it != null ? CollisionManager.GetCollisionDistanceAU(me, it) : CollisionManager.GetCollisionDistanceAU(me, poi.bodyOrbit));
            s.Push = Push(ship, map);
            s.Name = Name(ship, poi, console);

            Vector2 pull;
            BodyOrbit by = OutsideAir.Puller(me, out pull);
            if (by == null) return s;
            Vector2 its = Feels(by, it, poi.bodyOrbit, x, y, vx, vy);
            s.Gx = (pull.x - its.x) * Metres; s.Gy = (pull.y - its.y) * Metres;
            AirReading air;
            s.HeightKm = s.Climb = double.NaN;
            if (AirPanel.Read(ship, out air)) { s.HeightKm = air.AltitudeKm; s.Climb = air.Climb; }
            return s;
        }

        /// <summary>
        /// How the target itself is drawn toward the body, AU/s2. A free one falls as the ship does. One on rails goes round at
        /// its own speed: a station in orbit falls too, while one standing in the air or on the ground hardly does.
        /// </summary>
        internal static Vector2 Feels(BodyOrbit by, ShipSitu it, BodyOrbit body, double x, double y, double vx, double vy)
        {
            if (body == by) return Vector2.zero;
            if (it != null && !OutsideAir.Held(it)) return CrewSim.system.GetGravAccel(by, it);
            double dx = by.dXReal - x, dy = by.dYReal - y, r2 = dx * dx + dy * dy, wx = vx - by.dVelX, wy = vy - by.dVelY;
            if (!(r2 > 0.0)) return Vector2.zero;
            double k = (wx * wx + wy * wy) / r2;
            return new Vector2((float)(dx * k), (float)(dy * k));
        }

        /// <summary>What a full push gives in the console's engine mode, m/s2, as Ship.Maneuver works it out: rotors where they grip, thrusters while they have gas.</summary>
        internal static double Push(Ship ship, System.Collections.Generic.Dictionary<string, string> map)
        {
            string said;
            int n;
            Ship.EngineMode mode = map != null && map.TryGetValue("nKnobEngineMode", out said) && int.TryParse(said, out n) && n >= 0 && n <= 3 ? (Ship.EngineMode)n : Ship.EngineMode.RCS;
            double lift = (double)ship.LiftRotorsThrustStrength * ship.CurrentRotorEfficiency, mass = ship.Mass;
            if (!(lift > 0.0)) lift = 0.0;
            if (mode == Ship.EngineMode.AUTO) mode = lift > 0.0 ? Ship.EngineMode.MIXED : Ship.EngineMode.RCS;
            System.Collections.Generic.IReadOnlyList<Ship> docked = ship.GetAllDockedShips();
            if (docked != null) foreach (Ship d in docked) if (d != null) mass += d.Mass;
            double rotors = mode == Ship.EngineMode.RCS ? 0.0 : lift / 149597870.0 / Math.Max(mass, 0.01) * Metres;
            double jets = mode == Ship.EngineMode.ROTOR || !(ship.RCSCount > 0f) || !(ship.GetRCSRemain() > 0.0) ? 0.0 : ship.RCSAccelMax * Skill(ship) * Metres;
            double all = rotors + (jets > 0.0 ? jets : 0.0);
            return double.IsNaN(all) || double.IsInfinity(all) ? 0.0 : all;
        }

        /// <summary>What the ship's own sensors know it by, as Target Data has it.</summary>
        private static string Name(Ship ship, NavPOI poi, GUIOrbitDraw console)
        {
            if (poi.Ship != null)
            {
                if (console == null || console.VisibleFromNavStation(null, poi.Ship) != SignalVisibility.Visible) return "?";
                ShipInfo known = GUIOrbitDraw.crossHairInfo;
                return known == null || string.IsNullOrEmpty(known.strRegID) ? "?" : known.strRegID;
            }
            if (poi.bodyOrbit != null) return poi.name ?? "?";
            return console != null && console.StellarObjectVisible(ship, poi.stellarObj) == SignalVisibility.Visible ? poi.name ?? "?" : "?";
        }
    }

    [HarmonyPatch(typeof(GUIOrbitDraw), "LoadModules")]
    internal static class ApproachPanelPatch
    {
        private static void Prefix(GUIOrbitDraw __instance, CondOwner coNav)
        {
            try { ApproachPanels.Fit(__instance, coNav); }
            catch (Exception e) { Report.Once("Building the Approach View panel failed", e); }
        }
    }
}
