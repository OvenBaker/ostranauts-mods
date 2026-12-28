using System;
using System.Reflection;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using Ostranauts.ShipGUIs.Utilities;

namespace Torchship
{
    /// <summary>
    /// Opening the nav console during a course does not plot. The game's Course Plot module puts its two sliders where they were left
    /// as it opens (Init), and the limiter's top where the torch safety has it at each update (UpdatePropMapsValues). Both count as the
    /// player moving a slider, and with a course being flown that plots a new one half a second later, to the crosshair, which a console
    /// just opened has on the sun. The plan shown is lost, and the ship's own target with it: the autopilot asks for that when the
    /// course ends. Here a slider set by the module leaves a course being flown alone. One moved by the player plots as before, and so
    /// does a lower limit on a plan that is not being flown, but only with something in the crosshair: with nothing there, a slider
    /// would plot to the middle of the sun.
    /// </summary>
    internal static class CourseOpen
    {
        private static bool _setting;           // the module is setting its sliders itself
        private static AccessTools.FieldRef<NavModBase, CondOwner> _console;

        internal static void Install(Harmony h)
        {
            try
            {
                MethodInfo open = AccessTools.Method(typeof(NavModCoursePlot), "Init"), update = AccessTools.Method(typeof(NavModCoursePlot), "UpdatePropMapsValues");
                MethodInfo moved = AccessTools.Method(typeof(NavModCoursePlot), "OnDriftSliderChanged");
                _console = AccessTools.FieldRefAccess<NavModBase, CondOwner>("COSelf");
                foreach (MethodInfo m in new[] { open, update }) h.Patch(m, prefix: Hm(nameof(SetPre)), finalizer: Hm(nameof(SetFinal)));
                h.Patch(moved, prefix: Hm(nameof(MovedPre)));
            }
            catch (Exception e) { Report.Once("The nav console could not be kept from plotting as it opens", e); }
        }

        private static HarmonyMethod Hm(string name) { return new HarmonyMethod(typeof(CourseOpen), name); }

        private static void SetPre() { _setting = true; }

        private static void SetFinal() { _setting = false; }

        private static bool MovedPre(NavModCoursePlot __instance)
        {
            NavPOI at = GUIOrbitDraw.CrossHairTarget;
            double x = 0.0, y = 0.0;
            if (at != null) at.GetSXY(out x, out y);
            if (x == 0.0 && y == 0.0) return false;
            if (!_setting) return true;
            CondOwner co = _console(__instance);
            return co == null || co.ship == null || co.ship.objSS == null || !ReferenceEquals(__instance.NavPlan, co.ship.objSS.NavData);
        }
    }
}
