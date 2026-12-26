using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using TMPro;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The rail reactor's start-up panel, in the place of the game's reactor panel. Every lever stands for one of the game's own
    /// saved switches on the reactor and is read back from it, so the nav console, a pilot and a save all mean the same thing by it.
    /// </summary>
    internal sealed class RailStartPanel : BnwPanel
    {
        private StartFace face;
        private bool capUp, guardUp;
        private double dark;                    // game seconds with the bus closed and no power in the reactor
        private readonly List<Powered> batteries = new List<Powered>();

        internal static bool Ready { get { return Drawable("BnwStart.png"); } }

        internal void Open(CondOwner core, Dictionary<string, string> dict, string key, TMP_Text like)
        {
            face = new StartFace(PartList);
            Build("BnwStart.png", face, like);
            Init(core, dict, key);
            guardUp = TorchDrive.SafetyIsOff(core);
            Batteries(core);
            bActive = true;
            Refresh();
        }

        // ---------------------------------------------------------------- the switches

        private static string Said(CondOwner core, string key) { return core.GetGPMInfo("Panel A", key); }
        internal static bool Set(CondOwner core, string key) { return string.Equals(Said(core, key), "true", StringComparison.OrdinalIgnoreCase); }
        internal static double Number(CondOwner core, string key) { double v; return double.TryParse(Said(core, key), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0.0; }
        private void Throw(string key, bool on) { SetPropMapData(key, on ? "true" : "false"); }

        protected override void Press(int does)
        {
            CondOwner core = COSelf;
            if (core == null) return;
            StartScene s = face.Now;
            switch (does)
            {
                case StartFace.Cap:
                    capUp = !capUp;
                    Sound(capUp ? "ShipUIBtnNSToggleOpen" : "ShipUIBtnNSToggleClose");
                    // Shutting the cap knocks the lever down.
                    if (!capUp && (s.Lit || s.Igniter)) { Sound("ShipUIBtnReactorIgnitionOff"); Open(core, false); }
                    break;
                case StartFace.Guard:
                    guardUp = !guardUp;
                    Sound(guardUp ? "ShipUIBtnNSToggleOpen" : "ShipUIBtnNSToggleClose");
                    if (!guardUp && s.SafetyOff) { Sound("ShipUIBtnNSMinusOut"); Safety(core, false); }
                    break;
                case StartFace.Safety: Sound(s.SafetyOff ? "ShipUIBtnNSMinusOut" : "ShipUIBtnNSMinusIn"); Safety(core, !s.SafetyOff); break;
                case StartFace.Bus: Sound(s.On ? "ShipUIBtnReactorCoilFwdOut" : "ShipUIBtnReactorCoilFwdIn"); Open(core, !s.On); break;
                case StartFace.Thrust: Fire(core, s); break;
                default:
                    if (!s.On) { face.Refuse(0); Refused(); break; }
                    Step(core, s, does);
                    break;
            }
            Refresh();
        }

        private void Step(CondOwner core, StartScene s, int does)
        {
            switch (does)
            {
                case StartFace.Purge: Click("CoilFwd", !s.Purge); SetPropMapData("knobPump", s.Purge ? "0" : "2"); break;
                case StartFace.Cryo: Click("Cryo", !s.Cryo); Throw("chkCryo", !s.Cryo); break;
                case StartFace.Coils: Click("CoilRear", !s.Coils); Throw("chkCoilFwd", !s.Coils); Throw("chkCoilRear", !s.Coils); break;
                case StartFace.Regulator: Click("CoilFwd", !s.Regulator); Throw("chkFuelReg", !s.Regulator); break;
                case StartFace.Charge: Click("Align", !s.Charge); Throw(Rail.ChargeKey, !s.Charge); break;
                case StartFace.Target: Click("Pellet", !s.Target); Throw("chkPellet", !s.Target); break;
                case StartFace.Generator: Click("MHD", !s.Generator); Throw("chkMHDOn", !s.Generator); break;
                case StartFace.Shot:
                    if (s.Passed >= 0.0) break;
                    if (Rail.Fire(core)) Sound("ShipUIBtnReactorAlignOn"); else { face.Refuse(6); Refused(); }
                    break;
                case StartFace.Ignite:
                    if (s.Lit || s.Igniter) { Sound("ShipUIBtnReactorIgnitionOff"); Open(core, false); }
                    else if (s.Ready) { Sound("ShipUIBtnReactorIgnitionOn"); Throw("chkIgnition", true); }
                    else { face.Refuse(9); Refused(); }
                    break;
            }
        }
        private static void Click(string what, bool on)
        {
            bool pushed = what == "CoilFwd" || what == "CoilRear";
            Sound("ShipUIBtnReactor" + what + (on ? (pushed ? "In" : "On") : (pushed ? "Out" : "Off")));
        }

        /// <summary>The bus, as the game's own knob throws it. Opened, everything on the panel goes back to rest and a lit reactor goes out.</summary>
        private void Open(CondOwner core, bool on)
        {
            core.ZeroCondAmount("IsOverrideOff"); core.ZeroCondAmount("IsOverrideOn");
            dark = 0.0;
            if (on)
            {
                FusionIC fic = core.GetComponent<FusionIC>();
                if (fic != null) fic.GetReactants();
                Batteries(core);
            }
            else
            {
                core.AddCondAmount("IsOverrideOff", 1.0);
                SetPropMapData("knobPump", "0");
                foreach (string key in new[] { "chkCryo", "chkMHDOn", "chkIgnition", "chkPellet", "chkAlign", "chkCoilFwd", "chkCoilRear", "chkFuelReg", Rail.ChargeKey }) Throw(key, false);
                SetPropMapData("slidFlow", "0"); SetPropMapData("slidCycle", "0"); SetPropMapData("knobRatio", "0");
                Safety(core, false);
                capUp = guardUp = false;
            }
            SetPropMapData("knobBus", on ? "2" : "0");
        }

        private void Safety(CondOwner core, bool off)
        {
            SetPropMapData(TorchDrive.SafetyKey, off ? "1" : "0");
            TorchDrive.Rec rec = TorchDrive.ForShip(core.ship);
            if (rec != null) rec.SafetyOff = off;
        }

        private void Fire(CondOwner core, StartScene s)
        {
            if (s.Thrust) { Sound("ShipUIBtnNSMinusOut"); SetPropMapData("slidCycle", "0"); return; }
            if (!s.Lit) { face.Refuse(9); Refused(); return; }
            if (s.TooLight || Set(core, "bNWZ") && Plugin.TorchNoWake.Value) { Refused(); return; }
            Sound("ShipUIBtnNSMinusIn");
            SetPropMapData("knobRatio", "1"); SetPropMapData("slidCycle", "1");
        }

        // ---------------------------------------------------------------- the readings

        /// <summary>The first two stores of power on the reactor's own supply, as the game's panel finds them.</summary>
        private void Batteries(CondOwner core)
        {
            batteries.Clear();
            Powered supply = core.Pwr;
            if (supply == null || supply.jsonPI == null || supply.jsonPI.aInputPts == null) return;
            foreach (string point in supply.jsonPI.aInputPts)
            {
                Vector2 at = core.GetPos(point);
                Tile tile = core.ship.GetTileAtWorldCoords1(at.x, at.y, true);
                if (tile == null) continue;
                foreach (Powered p in tile.aConnectedPowerCOs)
                    if (batteries.Count < 2 && p != null && p != supply && p.CO != null && p.PowerStoredMax > 0.0 && !batteries.Contains(p)) batteries.Add(p);
            }
        }
        private double Battery(int i)
        {
            Powered p = i < batteries.Count ? batteries[i] : null;
            return p == null || p.CO == null || p.CO.bDestroyed ? 0.0 : Math.Max(0.0, Math.Min(1.0, p.CO.GetCondAmount("StatPower") / p.PowerStoredMax));
        }

        protected override void Read()
        {
            CondOwner core = COSelf;
            FusionIC fic = core.GetComponent<FusionIC>();
            Rail.State rail = Rail.StateOf(fic);
            StartScene s = face.Now;
            string bus = Said(core, "knobBus"), pump = Said(core, "knobPump");
            s.On = bus == "1" || bus == "2";
            s.Purge = pump == "1" || pump == "2";
            s.Cryo = Set(core, "chkCryo"); s.Coils = Set(core, "chkCoilFwd") && Set(core, "chkCoilRear"); s.Regulator = Set(core, "chkFuelReg"); s.Charge = Set(core, Rail.ChargeKey);
            s.Target = Set(core, "chkPellet"); s.Generator = Set(core, "chkMHDOn"); s.Igniter = Set(core, "chkIgnition");
            s.SafetyOff = TorchDrive.SafetyIsOff(core);
            s.Thrust = Number(core, "slidCycle") >= 0.5 && Number(core, "knobRatio") > 0.0;
            s.Lit = rail != null && rail.Lit; s.Proved = Set(core, "chkAlign") && s.On;
            if (s.On && (s.Lit || s.Igniter)) capUp = true;
            s.CapUp = capUp; s.GuardUp = guardUp || s.SafetyOff;
            s.Line = rail != null ? rail.Line : RailModel.Judge(new double[0], new bool[0], false);
            s.Charged = rail != null ? rail.Charge : 0.0;
            s.Load = rail != null ? rail.Load : 0.0;
            s.Bore = Rail.Pressure(core, true); s.Chamber = Rail.Pressure(core, false);
            s.Battery1 = Battery(0); s.Battery2 = Battery(1);

            TorchFit.Reading fitted = TorchFit.Read(fic, core);
            s.Pumps = Math.Min(5, fitted.PumpsWorking);
            s.CryoWorks = s.Pumps > 0; s.RegulatorWorks = fitted.Fit.FeedersSupplied > 0.0; s.TargetWorks = fitted.Fit.Feeders.Length > 0; s.GeneratorWorks = fitted.Generators > 0;
            s.Generating = s.Lit && core.HasCond("IsReadyRecharge");

            Ship ship = core.ship;
            TorchDrive.Rec rec = TorchDrive.ForShip(ship);
            double tonnes = TorchDrive.DriveMass(ship) / 1000.0, he = rec != null ? rec.He : 0.0, water = rec != null ? rec.D2O : 0.0;
            PlantConfig cfg = TorchDrive.PlantCfg;
            s.Helium = he; s.Deuterium = water * cfg.PelletDeuterium / cfg.PelletHeavyWater;
            s.Hours = Math.Min(he, water / cfg.HeavyWaterPerHe3) / RailModel.He3PerHour;
            s.Tonnes = tonnes;
            s.Limit = s.SafetyOff ? TorchDrive.CrewGees : RailModel.SafetyGees;
            s.Pull = s.Line.Sound ? RailScene.Gees(RailModel.Effective(s.Line.Sections, s.Line.Worst), tonnes) : 0.0;
            s.Able = core.GetCondAmount("StatICCoreTemp") >= TorchDrive.CoreReady && (s.SafetyOff || fitted.Fit.Cooling >= RailModel.Heat * (1.0 - 1e-9));
            s.Firing = s.Lit && rec != null && TorchDrive.LiveRate(ship, rec) == TorchRate.Full;
        }

        protected override void Move(float seconds)
        {
            CondOwner core = COSelf;
            StartScene s = face.Now;
            Rail.State rail = Rail.StateOf(core);
            // The slug is slowed to be watched, so it is shown where it is now and not where the reactor's last turn left it.
            s.Passed = rail != null && rail.Shooting ? Math.Min(rail.Line.Sections, RailStart.Passed(rail.Line.Sections, rail.Line.Worst, StarSystem.fEpoch - rail.ShotAt)) : -1.0;
            if (s.Lit && !CrewSim.Paused) s.Trace += seconds;
            // A bus closed on a ship with no power to give drops out again, as the game's does.
            if (!s.On || !core.HasCond("IsOff")) { dark = 0.0; return; }
            dark += CrewSim.TimeElapsedScaled();
            if (dark > 10.0) { Open(core, false); Refresh(); }
        }
    }

    /// <summary>The rail reactor's engineering panel: the green tube, what is holding thrust, and the trial.</summary>
    internal sealed class RailEngineeringPanel : BnwPanel
    {
        internal const string Key = "TsRailEngineering", Prefab = "TsRailEngineering";
        private const string PosView = "aaView", PosTrial = "aaPosMode", PosMass = "aaSimMass", PosSections = "aaSimSections", PosWorst = "aaSimWorst", PosPumps = "aaSimPumps";
        internal static readonly string Title = RailName.English + " Engineering";

        private EngineeringFace face;
        private readonly RailScene live = new RailScene();
        private readonly RailTube tube = new RailTube();
        private Sheet page, moving;
        private bool trial, shown;
        private double room;                    // kg of fuel the ship's tanks hold when full

        internal static bool Ready { get { return Drawable("BnwEngineering.png"); } }

        /// <summary>What one of the two layers of the tube shows: the page itself, or what moves over it.</summary>
        private sealed class Sheet : TubeGraphic.IPicture
        {
            internal RailTube Of;
            internal bool Moves, Dirty;
            public bool Step() { bool was = Dirty; Dirty = false; return was; }
            public void Draw(ITubeSink to, Rect r)
            {
                float glow = Mathf.Clamp(Plugin.TubeGlow.Value, 0f, 2f);
                if (Moves) RailTubeArt.Lay(to, r, Of.Moving, Of.Moving.Count, 0f, glow); else RailTubeArt.Lay(to, r, Of.Page, Of.Written, Of.Part, glow);
            }
        }

        private static Sheet Glass(Transform on, string name, RailTube of, bool moves)
        {
            TubeGraphic g = Layer<TubeGraphic>(on, name);
            RectTransform rt = g.rectTransform;
            rt.anchorMin = new Vector2(124f / BnwFace.W, 28f / BnwFace.H); rt.anchorMax = new Vector2(814f / BnwFace.W, 502f / BnwFace.H);
            Sheet s = new Sheet { Of = of, Moves = moves, Dirty = true };
            g.Picture = s;
            return s;
        }

        internal void Open(CondOwner core, Dictionary<string, string> dict, TMP_Text like)
        {
            face = new EngineeringFace(PartList);
            Build("BnwEngineering.png", face, like);
            page = Glass(transform, "tube", tube, false); moving = Glass(transform, "trace", tube, true);
            Init(core, dict, Key);
            strFriendlyName = Title;
            RailTrial t = face.Trial;
            trial = Kept(PosTrial, 0.0) >= 0.5; live.View = (int)Math.Max(0.0, Math.Min(3.0, Kept(PosView, 0.0)));
            t.Mass = Math.Max(0.0, Math.Min(1.0, Kept(PosMass, 0.6))); t.Worst = Math.Max(0.6, Math.Min(1.0, Kept(PosWorst, 1.0)));
            t.Sections = (int)Math.Max(RailModel.Least, Math.Min(RailModel.Most, Kept(PosSections, RailModel.Standard))); t.Pumps = (int)Math.Max(1.0, Math.Min(5.0, Kept(PosPumps, 5.0)));
            room = TorchDrive.TankRoom(core.ship);
            Refresh(); Move(0f);
        }

        // Kept with the reactor, under this panel's own heading in its saved values, and read by nothing else.
        private double Kept(string key, double otherwise) { double v; string s = GetPropMapData(key); return s != null && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) ? v : otherwise; }
        private void Keep(string key, double v) { SetPropMapData(key, v.ToString("0.####", CultureInfo.InvariantCulture)); }

        protected override void Press(int does)
        {
            RailTrial t = face.Trial;
            if (does >= EngineeringFace.View && does < EngineeringFace.View + 4) { live.View = does - EngineeringFace.View; Keep(PosView, live.View); Sound("ShipUIBtnReactorAlignOn"); }
            else if (does == EngineeringFace.Mode) { trial = !trial; Keep(PosTrial, trial ? 1.0 : 0.0); Sound(trial ? "ShipUIBtnNSMinusIn" : "ShipUIBtnNSMinusOut"); }
            else
            {
                bool more = does >= EngineeringFace.More;
                t.Step(does - (more ? EngineeringFace.More : EngineeringFace.Less), more ? 1 : -1);
                trial = true;
                Keep(PosTrial, 1.0); Keep(PosMass, t.Mass); Keep(PosSections, t.Sections); Keep(PosWorst, t.Worst); Keep(PosPumps, t.Pumps);
                Sound("ShipUIBtnReactorAlignOn");
            }
            Refresh();
        }

        protected override void Read()
        {
            CondOwner core = COSelf;
            FusionIC fic = core.GetComponent<FusionIC>();
            Rail.State rail = Rail.StateOf(fic);
            Ship ship = core.ship;
            TorchDrive.Rec rec = TorchDrive.ForShip(ship);
            TorchFit.Reading fitted = TorchFit.Read(fic, core);
            RailScene s = live;
            string bus = core.GetGPMInfo("Panel A", "knobBus");
            s.On = bus == "1" || bus == "2"; s.Lit = rail != null && rail.Lit; s.Proved = s.On && RailStartPanel.Set(core, "chkAlign") || s.Lit;
            s.Firing = s.Lit && rec != null && TorchDrive.LiveRate(ship, rec) == TorchRate.Full;
            RailLine line = rail != null ? rail.Line : RailModel.Judge(new double[0], new bool[0], false);
            s.Condition = line.Condition; s.Worst = line.Worst; s.Sound = line.Sound; s.Crossing = (line.Faults & RailFault.Crossing) != 0;
            if (s.Charged.Length != s.Sections) s.Charged = new double[s.Sections];
            for (int i = 0; i < s.Sections; i++) s.Charged[i] = s.Lit ? 1.0 : rail.Cell(i);
            s.Pumps = fitted.PumpsWorking; s.Cooling = fitted.Fit.Cooling;
            double kg = TorchDrive.DriveMass(ship), fuel = rec != null ? rec.He + rec.D2O : 0.0;
            s.Ship = kg / 1000.0; s.Dry = Math.Max(0.0, kg - fuel) / 1000.0; s.Laden = Math.Max(s.Ship, s.Dry + room / 1000.0);
            s.SafetyOff = TorchDrive.SafetyIsOff(core); s.Limit = s.SafetyOff ? TorchDrive.CrewGees : RailModel.SafetyGees;
        }

        protected override void Move(float seconds)
        {
            if (trial || live.Lit && !CrewSim.Paused) live.Trace += seconds;
            RailScene s = trial ? face.Trial.Scene(live) : live;
            face.Now = s;
            tube.Show(s, Time.unscaledTime, !shown); shown = true;
            page.Dirty |= tube.Changed; moving.Dirty |= tube.Moved;
            face.Flash = tube.Flash;
        }
    }

    /// <summary>Opens the rail reactor's panels where the game would open its own, and keeps the safety one switch wherever it is thrown.</summary>
    internal static class RailPanels
    {
        internal static void Install(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(GUIReactor), "Init"), prefix: new HarmonyMethod(typeof(RailPanels), nameof(ReactorInitPre)));
            h.Patch(AccessTools.Method(typeof(IGUIHarness), "SetGUIDir"), prefix: new HarmonyMethod(typeof(RailPanels), nameof(SetDirPre)));
            h.Patch(AccessTools.Method(typeof(NavModTorchDrive), "Init"), prefix: new HarmonyMethod(typeof(RailPanels), nameof(NavInitPre)));
        }

        /// <summary>A rail reactor is opened on the start-up panel. Should ours not be there to draw, the game's own opens.</summary>
        private static bool ReactorInitPre(GUIReactor __instance, CondOwner coSelf, Dictionary<string, string> dict, string strCOKey)
        {
            if (__instance == null || dict == null || strCOKey == null || !TorchFit.OnRail(coSelf)) return true;
            try
            {
                if (!RailStartPanel.Ready) return true;
                Attach(coSelf, dict, strCOKey);
                Transform label = __instance.transform.Find("pnlFuel/lblFuel");
                TMP_Text like = label != null ? label.GetComponent<TMP_Text>() : null;
                __instance.enabled = false;
                RailStartPanel panel = __instance.gameObject.AddComponent<RailStartPanel>();
                UnityEngine.Object.Destroy(__instance);
                panel.Open(coSelf, dict, strCOKey, like);
                return false;
            }
            catch (Exception e) { Report.Once("The rail reactor's start-up panel could not be opened", e); return false; }
        }

        /// <summary>Names the engineering panel as the right-hand neighbour, or takes it off where it is switched off in the settings.</summary>
        private static void Attach(CondOwner core, Dictionary<string, string> dict, string key)
        {
            bool have = Plugin.TorchPanelOn.Value && TorchDrive.ForShip(core.ship) != null && RailEngineeringPanel.Ready;
            Dictionary<string, string> ours;
            if (!core.mapGUIPropMaps.TryGetValue(RailEngineeringPanel.Key, out ours) || ours == null) core.mapGUIPropMaps[RailEngineeringPanel.Key] = ours = new Dictionary<string, string>();
            ours["strGUIPrefab"] = RailEngineeringPanel.Prefab; ours["strFriendlyName"] = RailEngineeringPanel.Title; ours["strGUIPrefabLeft"] = key;
            if (have) dict["strGUIPrefabRight"] = RailEngineeringPanel.Key; else dict.Remove("strGUIPrefabRight");
        }

        private static GameObject holder, template;

        /// <summary>The game's reactor panel, switched off, without its script: what the neighbour's slide in and out and its lettering come from.</summary>
        private static GameObject Template()
        {
            if (template != null) return template;
            GameObject prefab = Resources.Load<GameObject>("GUIShip/GUIReactor");
            if (prefab == null) return null;
            if (holder == null) { holder = new GameObject("TsRailPanels"); holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(holder); }
            GameObject copy = UnityEngine.Object.Instantiate(prefab, holder.transform);
            copy.name = RailEngineeringPanel.Prefab;
            GUIReactor stock = copy.GetComponent<GUIReactor>();
            if (stock != null) UnityEngine.Object.DestroyImmediate(stock);
            Transform keep = copy.transform.Find("pnlFuel/lblFuel");
            if (keep != null) keep.SetParent(copy.transform, false);
            for (int i = copy.transform.childCount - 1; i >= 0; i--) { Transform c = copy.transform.GetChild(i); if (c != keep) UnityEngine.Object.DestroyImmediate(c.gameObject); }
            copy.AddComponent<RailEngineeringPanel>();
            return template = copy;
        }

        private static bool SetDirPre(IGUIHarness __instance, CondOwner coSelf, string strGPMKey, string strDir)
        {
            if (strGPMKey != RailEngineeringPanel.Key || coSelf == null || __instance == null) return true;
            try
            {
                IGUIHarness open;
                if (coSelf.mapGUIRefs.TryGetValue(strGPMKey, out open) && open != null) return true;        // already up: the game links to it as it is
                GameObject from = Template();
                if (from == null) return false;
                GameObject go = UnityEngine.Object.Instantiate(from, __instance.transform.parent, false);
                go.name = RailEngineeringPanel.Prefab;
                RailEngineeringPanel panel = go.GetComponent<RailEngineeringPanel>();
                coSelf.mapGUIRefs[strGPMKey] = go.GetComponent<IGUIHarness>();
                panel.Open(coSelf, coSelf.mapGUIPropMaps[strGPMKey], go.GetComponentInChildren<TMP_Text>(true));
                go.GetComponent<Animator>().SetInteger("AnimState", IGUIHarness.ANIM_RIGHT);
                __instance.goUIRight = go;
            }
            catch (Exception e) { Report.Once("The rail reactor's engineering panel could not be opened", e); }
            return false;
        }

        /// <summary>The nav console keeps its own note of the safety and sets the reactor by it when it opens. On a rail ship the reactor's is the one that counts.</summary>
        private static void NavInitPre(CondOwner ___COSelf, Dictionary<string, string> ___dictPropMap)
        {
            try
            {
                CondOwner core = ___COSelf != null && ___COSelf.ship != null ? ___COSelf.ship.Reactor : null;
                if (___dictPropMap != null && TorchFit.OnRail(core)) ___dictPropMap["bTorchSafety"] = TorchDrive.SafetyIsOff(core) ? "false" : "true";
            }
            catch (Exception e) { Report.Once("The torch safety could not be read for the nav console", e); }
        }
    }
}
