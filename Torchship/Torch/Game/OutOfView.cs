using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Ostranauts.Ships;
using Ostranauts.Ships.AIPilots;
using Ostranauts.ShipGUIs.NavStation;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// What some modules do for the ship, done while they are mounted on a panel that is not in view: Course Plot gives up
    /// the course when the controls are taken by hand, the mooring controls let go when the ship thrusts, the weapons module
    /// aims, fires and answers its keys, and the torch drive says why the torch was cut. (The other modules only draw, or act
    /// when pressed.) A hidden module hears nothing, so this listens in its place and works the module's own switch or
    /// method, for the game's own logs and messages. A module whose kind is also on the panel in view does all this itself.
    ///
    /// It goes by what happens, never by what it finds: the console's "chkEngage" entry can be left over from another day.
    /// </summary>
    internal sealed class OutOfView : MonoBehaviour
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly AccessTools.FieldRef<NavModBase, CondOwner> SelfOf = AccessTools.FieldRefAccess<NavModBase, CondOwner>("COSelf");
        private static readonly AccessTools.FieldRef<NavModBase, Dictionary<string, string>> PropsOf = AccessTools.FieldRefAccess<NavModBase, Dictionary<string, string>>("dictPropMap");

        private readonly HiddenCourse course = new HiddenCourse();
        private readonly HiddenTorch torch = new HiddenTorch();
        private GUIOrbitDraw gui;
        private NavModCoursePlot plot;
        private NavModMooringControl mooring;
        private NavModWeaponsControl weapons;
        private NavModBase drive;
        private Action<NavModWeaponsControl> aim;
        private bool aiming, limited;

        /// <summary>Of this console's modules, the ones mounted on its other panels. None for a stock console.</summary>
        internal static void Watch(GUIOrbitDraw gui, List<NavModBase> elsewhere)
        {
            OutOfView o = gui.GetComponent<OutOfView>();
            if (o == null)
            {
                if (elsewhere.Count == 0) return;
                o = gui.gameObject.AddComponent<OutOfView>();
                o.gui = gui;
            }
            o.plot = null; o.mooring = null; o.weapons = null; o.drive = null;
            foreach (NavModBase mod in elsewhere)
            {
                if (mod is NavModCoursePlot) o.plot = (NavModCoursePlot)mod;
                else if (mod is NavModMooringControl) o.mooring = (NavModMooringControl)mod;
                else if (mod is NavModWeaponsControl) o.weapons = (NavModWeaponsControl)mod;
                else if (mod is NavModTorchDrive) o.drive = mod;
            }
            o.course.Forget(); o.torch.Forget();
            o.aiming = o.limited = false;
        }

        private void OnEnable() { GUIOrbitDraw.NavModMessageEvent.AddListener(Hear); }
        private void OnDisable() { GUIOrbitDraw.NavModMessageEvent.RemoveListener(Hear); }

        private Ship Ours { get { CondOwner nav = gui == null ? null : gui.COSelfBase(); return nav == null ? null : nav.ship; } }

        private static bool Hidden(NavModBase mod) { return mod != null && !mod.gameObject.activeSelf; }

        private void Hear(NavModMessageType message, object arg)
        {
            Ship ship = Ours;
            if (ship == null) return;
            if (message == NavModMessageType.IsThrusting)
            {
                if (Hidden(mooring) && ship.IsMoored())
                    try { As(mooring, () => typeof(NavModMooringControl).GetMethod("DisengageMooring", Any).Invoke(mooring, null)); }
                    catch (Exception e) { mooring = null; Report.Once("Letting go of the moorings from another panel failed", e); }
            }
            else if (message == NavModMessageType.UpdateUI)
            {
                if (!Hidden(drive)) torch.Forget();
                else
                    try { Torch(ship); }
                    catch (Exception e) { drive = null; Report.Once("Watching the torch from another panel failed", e); }
                if (!Hidden(plot)) course.Forget();
                else
                    try { Course(ship); }
                    catch (Exception e) { plot = null; Report.Once("Watching the course from another panel failed", e); }
            }
        }

        private void Course(Ship ship)
        {
            AIShip ai = AIShipManager.GetAIShipByRegID(ship.strRegID);
            bool flying = ai != null && ai.ActiveCommandName == "FlyToAutoPilot", said;
            bool? entry = bool.TryParse(Entry("chkEngage"), out said) ? said : (bool?)null;
            if (course.Taken(entry, flying))
            {
                // Off, as the module itself would switch it: the game takes the autopilot off the ship and logs it.
                plot.chkEngage.SetIsOnWithoutNotify(true);
                As(plot, () => plot.chkEngage.isOn = false);
            }
            else if (entry != flying) gui.SetPropMapData("chkEngage", flying.ToString());
            if (ship.Reactor != null && ship.Reactor.HasCond("IsAutopilotAborted"))
            {
                plot.chkEngage.SetIsOnWithoutNotify(flying);
                As(plot, () => typeof(NavModCoursePlot).GetMethod("UpdateUI", Any).Invoke(plot, null));       // says so, and clears it
            }
        }

        private void Torch(Ship ship)
        {
            if (!limited)
            {
                // The limit the torch safety sets on courses, which the module works out as it starts.
                limited = true;
                bool safe;
                if (!bool.TryParse(Entry("bTorchSafety"), out safe)) safe = true;
                gui.SetPropMapData("fCrsLimMax", (safe ? NavModTorchDrive.GetLimiterSafetyMax(ship) : 1f).ToString());
            }
            float cycle;
            bool noWake;
            if (!float.TryParse(ship.GetReactorGPMValue("slidCycle"), out cycle)) return;
            bool.TryParse(ship.GetReactorGPMValue("bNWZ"), out noWake);
            HiddenTorch.Cut why = torch.See(cycle, ship.GetReactorGPMValue("knobRatio") == "1", noWake);
            if ((why & HiddenTorch.Cut.NoWake) != 0) gui.FlashStationWarn();
            if ((why & HiddenTorch.Cut.Safety) != 0) gui.FlashCycleSafety();
        }

        /// <summary>The weapons module's own work is in its Update, every frame, with no message.</summary>
        private void Update()
        {
            if (!Hidden(weapons) || Ours == null) { aiming = false; return; }
            try
            {
                if (!aiming)
                {
                    AccessTools.Method(typeof(NavModWeaponsControl), "Start").Invoke(weapons, null);        // finds its console and its keys; harmless again later
                    AccessTools.Field(typeof(NavModWeaponsControl), "_lastUpdateTimeStamp").SetValue(weapons, StarSystem.fEpoch);
                    if (aim == null) aim = (Action<NavModWeaponsControl>)Delegate.CreateDelegate(typeof(Action<NavModWeaponsControl>), AccessTools.Method(typeof(NavModWeaponsControl), "Update"));
                    aiming = true;
                }
                aim(weapons);
            }
            catch (Exception e) { weapons = null; Report.Once("Working the weapons from another panel failed", e); }
        }

        private string Entry(string key)
        {
            Dictionary<string, string> map;
            string v;
            return gui.COSelfBase().mapGUIPropMaps.TryGetValue("Panel A", out map) && map != null && map.TryGetValue(key, out v) ? v : null;
        }

        /// <summary>Has a hidden module act for this console. One that has never been shown stays unstarted (Consoles.Wake goes by that).</summary>
        private void As(NavModBase mod, Action act)
        {
            CondOwner nav = gui.COSelfBase();
            bool started = SelfOf(mod) != null;
            SelfOf(mod) = nav;
            PropsOf(mod) = nav.mapGUIPropMaps["Panel A"];
            try { act(); }
            finally { if (!started) SelfOf(mod) = null; }
        }
    }
}
