using System;
using System.Collections.Generic;
using AdAspera;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The ring reactor and a skip of hours. Ad Aspera works the hours through a minute at a time before the game moves the clock; the ring is
    /// worked with them, so its field, its coils, its salt and its room go on as they would have. A skip is refused while the overheat alarm is
    /// on, and one that would run into it stops there. With Ad Aspera's working-through switched off, where it would go off is worked out from how things stand.
    /// </summary>
    internal static class RingSkip
    {
        private static CondOwner ring;
        private static double from = double.NaN, elapsed, stop = double.NaN;      // the clock when the skip began, how far it is worked, and how far in the alarm goes off

        [HarmonyPatch(typeof(TimeSkip), "Run")]
        internal static class Hours
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(Ship ship, ref Func<int, string, bool> afterHour)
            {
                ring = null;
                if (from != StarSystem.fEpoch) { from = StarSystem.fEpoch; elapsed = 0.0; stop = double.NaN; }
                if (ship == null || Ring.Of(ship.Reactor) == null) return;
                ring = ship.Reactor;
                Func<int, string, bool> after = afterHour;
                afterHour = (hour, news) => { bool done = after != null && after(hour, news); return done || !double.IsNaN(stop); };
            }
            private static void Postfix() { ring = null; }
        }

        [HarmonyPatch(typeof(TimeSkip), "Tick")]
        internal static class Minute
        {
            private static bool Prefix() { return ring == null || double.IsNaN(stop); }     // once it goes off nothing more happens
            private static void Postfix()
            {
                if (ring == null || !double.IsNaN(stop)) return;
                try
                {
                    Ring.Unit u = Ring.Of(ring);
                    if (u == null || u.Core == null) return;
                    if (double.IsNaN(u.At)) u.At = StarSystem.fEpoch;
                    Ring.Step(ring, u, TimeSkip.Step, elapsed);
                    elapsed += TimeSkip.Step;
                    u.At += TimeSkip.Step; u.Ahead += TimeSkip.Step;
                    if (RingModel.Alarm(u.S)) stop = elapsed;
                }
                catch (Exception e) { Report.Once("The ring reactor failed in a time skip", e); }
            }
        }

        private static readonly AccessTools.FieldRef<GUIFFWD, float> Span = AccessTools.FieldRefAccess<GUIFFWD, float>("fTimeDelta");
        private static readonly AccessTools.FieldRef<GUIFFWD, bool> CanGo = AccessTools.FieldRefAccess<GUIFFWD, bool>("bCanSubmit");
        private static readonly AccessTools.FieldRef<GUIFFWD, Transform> Crew = AccessTools.FieldRefAccess<GUIFFWD, Transform>("tfCrew");
        private static readonly AccessTools.FieldRef<GUIFFWD, TMPro.TMP_Text> Says = AccessTools.FieldRefAccess<GUIFFWD, TMPro.TMP_Text>("txtShipPath");

        /// <summary>How long a skip of this many seconds may be, by what the working-through found, or what can be told from here.</summary>
        internal static double Cut(Ship ship, double seconds)
        {
            Ring.Unit u = ship == null ? null : Ring.Of(ship.Reactor);
            if (u == null) return seconds;
            double at = from == StarSystem.fEpoch && elapsed > 0.0 ? stop : double.NaN;
            if (!(from == StarSystem.fEpoch && elapsed > 0.0))
            {
                double hours = RingModel.HoursLeft(u.S);
                if (hours >= 0.0) at = Math.Max(TimeSkip.Step, hours * 3600.0);
            }
            return at < seconds ? at : seconds;
        }

        /// <summary>After everything else that works a skip out, just before the game makes it.</summary>
        [HarmonyPatch(typeof(GUIFFWD), "FFWD")]
        internal static class Skip
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(GUIFFWD __instance)
            {
                try
                {
                    CondOwner self = __instance.COSelf;
                    double had = Span(__instance), cut = self == null ? had : Cut(self.ship, had);
                    if (cut >= had) return;
                    Span(__instance) = (float)cut;
                    int hours = Math.Max(1, (int)Math.Ceiling(cut / 3600.0 - 1e-6));
                    if (hours < (int)Math.Round(had / 3600.0) && Crew(__instance) != null)
                        foreach (Transform t in Crew(__instance)) { GUIFFWDRow row = t == null ? null : t.GetComponent<GUIFFWDRow>(); if (row != null && row.CO != null) row.SetCrew(row.CO, hours); }
                    Plugin.Log.LogInfo("The skip stops after " + (cut / 3600.0).ToString("0.0") + " hour(s): the ring reactor's overheat alarm.");
                }
                catch (Exception e) { Report.Once("A time skip could not be stopped at the ring reactor's alarm", e); }
            }
        }

        /// <summary>No skip while it is on.</summary>
        [HarmonyPatch(typeof(GUIFFWD), "SetUI")]
        internal static class Refuse
        {
            private static void Postfix(GUIFFWD __instance)
            {
                try
                {
                    CondOwner self = __instance.COSelf;
                    if (self == null || !Ring.Alarmed(self.ship)) return;
                    CanGo(__instance) = false;
                    TMPro.TMP_Text text = Says(__instance);
                    if (text != null) text.text = "REACTOR OVERHEAT. No time can be skipped while the alarm is on.\n" + text.text;
                }
                catch (Exception e) { Report.Once("A time skip could not be refused for the ring reactor's alarm", e); }
            }
        }
    }
}
