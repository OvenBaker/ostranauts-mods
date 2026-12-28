using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;

namespace Torchship
{
    /// <summary>
    /// The course limiter on the fixed-rate drive: a lever with a scale engraved in g (the marks are the setting
    /// LimiterPositions), in place of the game's unmarked 0 to 1 slider. It moves smoothly and stands anywhere. The limit is kept on the nav console under its own name, so the
    /// game's slider and its value (fCrsLim) are left exactly as they were for everything that still reads them: RCS
    /// courses, ships not on the new drive, and saves without Torchship.
    ///
    /// A course is plotted against the g the lever stands at. While the game plans one of our ships' courses, every
    /// figure it asks of the drive along the way (its first estimate of the trip, its fallback plot) is read at that limit,
    /// so all of it agrees with the plan.
    /// </summary>
    internal static class TorchLimiter
    {
        internal const string Key = "aaCrsLimG";          // on the nav console's Panel A: the limit selected, in g
        private const string OldKey = "fCrsLim";          // the game's own slider value, 0 to 1

        private static string seenText;
        private static double[] seen;
        private static bool warned;

        /// <summary>The marks engraved on the lever's scale, from the setting, read again whenever it changes.</summary>
        internal static double[] Positions
        {
            get
            {
                string text = null;
                try { text = Plugin.LimiterList != null ? Plugin.LimiterList.Value : null; } catch (Exception) { }
                if (seen == null || !string.Equals(text, seenText, StringComparison.Ordinal))
                {
                    bool valid;
                    seen = LimiterScale.Parse(text, out valid);
                    seenText = text;
                    if (!valid && !warned && !string.IsNullOrEmpty(text))
                    {
                        warned = true;
                        Plugin.Log.LogWarning("LimiterPositions \"" + text + "\" could not be read (2 to 10 values, rising, each 0.1 to 20 g): the standard " + LimiterScale.DefaultText + " is used.");
                    }
                }
                return seen;
            }
        }

        /// <summary>The top of the scale: the most the plant is ever asked for, by hand or by a plot.</summary>
        internal static double TopG { get { return LimiterScale.Top(Positions); } }

        /// <summary>The old figure that the game's slider ran up to, for carrying an old setting over.</summary>
        private static double OldTopG { get { try { return Plugin.TorchTopG.Value; } catch (Exception) { return 6.0; } } }

        /// <summary>
        /// Torchship's lever is the limiter for this ship now: one of the player's ships on the fixed-rate drive, with its
        /// reactor running (so a plot would use the torch). Otherwise the game's own slider is.
        /// </summary>
        internal static bool InCharge(Ship ship)
        {
            if (ship == null || !TorchDrive.FixedRates) return false;
            try { return ship.bFusionReactorRunning && TorchDrive.ForShip(ship) != null; }
            catch (Exception) { return false; }
        }

        private static Dictionary<string, string> PanelA(CondOwner nav)
        {
            Dictionary<string, string> map;
            if (nav == null || nav.mapGUIPropMaps == null || !nav.mapGUIPropMaps.TryGetValue("Panel A", out map)) return null;
            return map;
        }

        /// <summary>
        /// The limit this console's lever stands at, in g: the one it was set to (kept to the scale's range), or for a console
        /// last used before the lever was fitted, what its old slider asked for (the old figure times ThrottleTopG, kept to
        /// the scale's range); with neither, 3 g.
        /// </summary>
        internal static double StoredG(CondOwner nav, double[] positions, out bool kept)
        {
            kept = false;
            Dictionary<string, string> map = PanelA(nav);
            string text;
            if (map != null && map.TryGetValue(Key, out text))
            {
                double g = LimiterScale.Read(text);
                if (!double.IsNaN(g)) { kept = true; return LimiterScale.Clamp(positions, g); }
            }
            if (map != null && map.TryGetValue(OldKey, out text) && !string.IsNullOrEmpty(text))
            {
                float old;
                // The game writes it in the player's own number format, and reads it back the same way.
                if (float.TryParse(text, out old) || float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out old))
                    if (old > 0f) return LimiterScale.FromOldG(positions, old, OldTopG);       // the game ignores a stored 0 too
            }
            return LimiterScale.DefaultG(positions);
        }

        internal static double StoredG(CondOwner nav)
        {
            bool kept;
            return StoredG(nav, Positions, out kept);
        }

        // ---------------------------------------------------------------- planning

        private static CondOwner console;        // the console whose PLOT is being worked, while it is
        private static Ship planShip;
        private static double planG;
        private static int depth;

        /// <summary>The limit a course for this ship is plotted at: the console being used, or else the ship's first, as the game's autopilot reads it.</summary>
        internal static double LimitFor(Ship ship)
        {
            if (console != null && ReferenceEquals(console.ship, ship)) return StoredG(console);
            CondOwner nav = null;
            try { if (ship != null && ship.aNavs != null && ship.aNavs.Count > 0) nav = ship.aNavs[0]; } catch (Exception) { }
            return StoredG(nav);
        }

        /// <summary>True while the game is planning a course for this ship on our drive, with the limit it is planned at.</summary>
        internal static bool Planning(Ship ship, out double g)
        {
            g = planG;
            return ship != null && ReferenceEquals(ship, planShip);
        }

        /// <summary>The limit for the course being plotted now; read afresh if asked outside a plot.</summary>
        internal static double PlanG(Ship ship)
        {
            double g;
            return Planning(ship, out g) ? g : LimitFor(ship);
        }

        internal static void Install(Harmony h)
        {
            if (!TorchDrive.FixedRates) return;
            try
            {
                Type path = AccessTools.TypeByName("Ostranauts.Ships.Commands.FlyToPath");
                MethodInfo plan = path == null ? null : AccessTools.Method(path, "PlanTrip4");
                MethodInfo plot = AccessTools.Method(typeof(NavModCoursePlot), "PlanTrip");
                if (plan == null)
                {
                    Plugin.Log.LogWarning("The course limiter could not be fitted to the planner; courses plot at the game's own limit.");
                    return;
                }
                h.Patch(plan, prefix: new HarmonyMethod(typeof(TorchLimiter), nameof(PlanPre)), postfix: new HarmonyMethod(typeof(TorchLimiter), nameof(PlanPost)), finalizer: new HarmonyMethod(typeof(TorchLimiter), nameof(PlanFinal)));
                if (plot != null) h.Patch(plot, prefix: new HarmonyMethod(typeof(TorchLimiter), nameof(PlotPre)), finalizer: new HarmonyMethod(typeof(TorchLimiter), nameof(PlotFinal)));
                else Plugin.Log.LogWarning("The course limiter could not tell consoles apart; each ship plots at its first console's limit.");
                _coSelf = AccessTools.FieldRefAccess<NavModBase, CondOwner>("COSelf");
                MethodInfo warn = plot == null ? null : AccessTools.Method(typeof(GUIOrbitDraw), "CGClampWarning", new Type[] { typeof(string), typeof(bool) });
                if (warn != null) h.Patch(warn, prefix: new HarmonyMethod(typeof(TorchLimiter), nameof(WarnPre)));
            }
            catch (Exception e) { Report.Once("Course limiter could not be fitted", e); }
        }

        // ---------------------------------------------------------------- the game's FLOW warning

        private static bool quietFlow;      // while a plot is worked for a ship on our drive

        /// <summary>
        /// When a course is plotted the game warns "FLAME-OUT LIKELY" if the FLOW its own limiter slider would need is past
        /// what the reactor's feeders supply (1.1.0.7: FLOW above 1; 1.1.0.4: above the slider's top). On our drive the
        /// slider is not what the plot used and the FLOW lever is not read, so the warning means nothing there: it is taken
        /// out of the message, and only it. It only ever warned (the course is plotted either way), so nothing else is
        /// changed: any other warning in the same message (the cryo one) still shows, and ships not on our drive get the
        /// game's warning as before.
        /// </summary>
        private static bool WarnPre(ref string strMessageName, ref bool bSkipDH)
        {
            try
            {
                if (refusal != null && !bSkipDH && strMessageName == "GUI_ORBIT_WARN_AUTOPILOT_NOPLOT")
                {
                    strMessageName = "<color=#AA2200>ERROR: " + refusal + "</color>"; bSkipDH = true; refusal = null;      // the game's own colour for a course it cannot give
                    return true;
                }
                if (!quietFlow || !bSkipDH || string.IsNullOrEmpty(strMessageName)) return true;
                string flow = DataHandler.GetString("GUI_ORBIT_WARN_FLOW_MAX");
                if (string.IsNullOrEmpty(flow)) return true;
                int at = strMessageName.IndexOf(flow, StringComparison.Ordinal);
                if (at < 0) return true;
                string rest = strMessageName.Remove(at, flow.Length);
                if (at >= 2 && string.CompareOrdinal(rest, at - 2, "\n\n", 0, 2) == 0) rest = rest.Remove(at - 2, 2);       // the game's gap before it
                if (rest.Trim().Length == 0) return false;      // it was the only warning: none is shown, and no warning tone
                strMessageName = rest;
                return true;
            }
            catch (Exception e) { Report.Once("The FLOW warning could not be read", e); return true; }
        }

        private static AccessTools.FieldRef<NavModBase, CondOwner> _coSelf;

        private static void PlotPre(NavModCoursePlot __instance)
        {
            refusal = null;
            try { console = _coSelf != null && __instance != null ? _coSelf(__instance) : null; }
            catch (Exception) { console = null; }
            try { quietFlow = console != null && console.ship != null && TorchDrive.ForShip(console.ship) != null; }
            catch (Exception) { quietFlow = false; }
        }

        private static void PlotFinal() { console = null; quietFlow = false; }

        /// <summary>The game plans a course (and calls itself again for each part of it): the limit is fixed for the whole of it.</summary>
        private static void PlanPre(object __instance)
        {
            if (depth++ > 0) return;
            refusal = null;
            try
            {
                Ship ship = TorchDrive.ShipOf(__instance);
                if (ship == null || TorchDrive.ForShip(ship) == null) return;
                planG = LimitFor(ship);
                planShip = ship;
            }
            catch (Exception e) { planShip = null; Report.Once("Course limit could not be read; the plot used the game's limit", e); }
        }

        private static string refusal;          // why the last course planned was not given, until it is shown

        /// <summary>
        /// The whole course is planned. A ring eases back to its lowest setting to keep under the limit, and is refused past that. A rail plant has no gentler thrust to fall back on, so a course on which the ship would pass
        /// the limit at any point as its tanks empty, or which the cooling will not carry with the safety on, is not given, and the
        /// console says why.
        /// </summary>
        private static void PlanPost(ref Ostranauts.ShipGUIs.Utilities.NavData __result)
        {
            if (depth != 1 || __result == null || planShip == null) return;
            try
            {
                TorchDrive.Rec rec = TorchDrive.ForShip(planShip);
                double peak;
                if (rec == null || !rec.Plant.OnRail && !rec.Plant.OnRing || !TorchDrive.PlannedPeak(__result, double.NegativeInfinity, out peak)) return;
                refusal = rec.Plant.OnRing ? RingModel.Refusal(peak * TorchDrive.Cfg.G0 / TorchPlant.G0, planG, !rec.SafetyOff) : RailModel.Refusal(rec.Plant, peak * TorchDrive.Cfg.G0 / TorchPlant.G0, planG, !rec.SafetyOff, TorchDrive.PlantCfg);
                if (refusal != null) __result = null;
            }
            catch (Exception e) { __result = null; Report.Once("A rail plant's course could not be judged, so it was not given", e); }
        }

        private static void PlanFinal()
        {
            if (--depth > 0) return;
            depth = 0;
            planShip = null;
        }
    }
}
