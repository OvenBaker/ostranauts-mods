using System;
using System.Collections.Generic;
using System.Reflection;
using AdAspera;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The atmosphere scoop at work, once a second from Fittings.Tick: the air outside (OutsideAir), what ScoopModel says
    /// that brings in, and that gas put into the vessel its outlet fills, as a pump would put it there. Its info rows, its lever, its draw.
    /// </summary>
    internal static class Scoops
    {
        private static readonly KeptList fitted = new KeptList(new CondTrigger { strName = "TIsTsScoopFitted", aReqs = new[] { ScoopParts.Mark, "IsInstalled" }, aForbids = new[] { "IsDamaged" }, bAND = true });

        /// <summary>A scoop's last second.</summary>
        internal sealed class State
        {
            internal bool Hot;                  // the overspeed has the mouth shut
            internal bool Bottling;             // it put gas in a vessel in its last step: it draws its full load
            internal string Why;                // why nothing came in, or null
            internal double Kg;                 // kg/s that went into the vessel
            internal double Speed;              // m/s through the air
            internal double CoolerK;            // K, the air reaching its coolers
            internal double Acid;               // of what it would bottle from the air outside, by weight
            internal CondOwner Into;            // the vessel on its outlet
        }

        private static readonly Dictionary<CondOwner, State> States = new Dictionary<CondOwner, State>();

        internal static State Of(CondOwner scoop) { State s; return scoop != null && States.TryGetValue(scoop, out s) ? s : null; }

        /// <summary>Longest stretch counted at once, s: after a skip the vessel takes no more than this much.</summary>
        private const double LongestStep = 60.0;

        internal static void Step(Ship ship)
        {
            if (ScoopParts.Made == 0) return;
            List<CondOwner> here = fitted.On(ship);
            if (here.Count == 0) return;
            ScoopModel.Air air = null;
            bool read = false;
            foreach (CondOwner scoop in here)
            {
                State s;
                if (!States.TryGetValue(scoop, out s)) { s = new State(); States[scoop] = s; }
                double seconds = Math.Min(LongestStep, Fittings.Elapsed(scoop));
                if (!read) { BodyOrbit body; air = OutsideAir.Of(ship, out body); read = true; }
                Run(scoop, s, air, seconds);
            }
        }

        private static void Run(CondOwner scoop, State s, ScoopModel.Air air, double seconds)
        {
            s.Bottling = false; s.Kg = 0.0; s.Into = null;
            s.Speed = air != null ? air.Speed : 0.0;
            s.CoolerK = air != null ? Math.Max(air.TempK, air.DrivingK) : 0.0;
            s.Acid = ScoopModel.Acid(air);
            // The overspeed watches the air whether or not the mouth is open: it opens again only once the air has cooled.
            ScoopModel.Catch c = ScoopModel.Take(air, s.Hot);
            s.Hot = c.Hot;
            if (scoop.HasCond("IsOff")) { s.Why = scoop.HasCond(ScoopParts.Off) ? RowText.MouthShut : RowText.NoPower; return; }
            switch (c.Why)
            {
                case ScoopModel.Stop.NoAir: s.Why = RowText.NoAir; return;
                case ScoopModel.Stop.HotAir: s.Why = RowText.TooHot; return;
                case ScoopModel.Stop.NoAirspeed: s.Why = RowText.NoAirspeed; return;
            }
            s.Into = Fittings.Filled(scoop.ship, scoop.GetPos(ScoopParts.Outlet));
            if (s.Into == null) { s.Why = RowText.NoVessel; return; }
            FittingModel.Vessel v = Fittings.Model(s.Into);
            if (!(ScoopModel.Room(v) > 0.0)) { s.Why = RowText.VesselFull; return; }
            s.Why = null;
            s.Bottling = true;              // it is working: it draws its full load from now
            if (!(seconds > 0.0)) return;
            Dictionary<string, double> give = ScoopModel.Deliver(c, seconds, v);
            double kg = ScoopModel.Kg(give);
            if (kg > 0.0) Fittings.Give(s.Into, give, ScoopModel.DeliveredK);
            s.Kg = kg / seconds;
        }

        /// <summary>Scoops no longer about are forgotten.</summary>
        internal static void Forget()
        {
            if (States.Count == 0) return;
            List<CondOwner> gone = new List<CondOwner>();
            foreach (CondOwner c in States.Keys) if (c == null || c.bDestroyed || c.ship == null || !c.HasCond("IsInstalled")) gone.Add(c);
            foreach (CondOwner c in gone) States.Remove(c);
        }

        // ---------------------------------------------------------------- the lever

        /// <summary>The mouth lever: the game's own switch, which cuts the compressor's power.</summary>
        internal static void Done(Interaction ia)
        {
            CondOwner co = ia.objThem;
            if (co == null) return;
            if (ia.strName == ScoopParts.ShutAction) co.SetCondAmount(ScoopParts.Off, 1.0);
            else if (ia.strName == ScoopParts.OpenAction) co.ZeroCondAmount(ScoopParts.Off);
        }

        // ---------------------------------------------------------------- the info panel

        private const string CatchHelp = " Too hot: the scoop has shut its mouth until the rammed air cools. No vessel: none stands on its outlet, and what it takes in goes back out with the cooling air. Vessel full: it is at its rating.";

        private static bool Flying(State s) { return s != null && s.Speed >= ScoopModel.LeastSpeed; }

        internal static IEnumerable<Radiators.Row> Rows(CondOwner co)
        {
            if (co == null || !co.HasCond(ScoopParts.Mark) || !co.HasCond("IsInstalled") || co.HasCond("IsDamaged")) return null;
            return new[]
            {
                Peroxide.Row("Mouth", "The mouth lever, in the scoop's menu. Shut, the compressor stops and draws nothing. The scoop also shuts its mouth by itself when ram-heated air passes " + MathUtils.GetTemperatureString(ScoopModel.HotK) + ", and opens it again below " + MathUtils.GetTemperatureString(ScoopModel.ReopenK) + ".",
                    () => co.HasCond(ScoopParts.Off) ? RowText.Shut : Of(co) != null && Of(co).Hot ? RowText.ShutHot : RowText.Open),
                Peroxide.Row("Catch", "Gas the scoop is bottling now. It takes a share of the air crossing its 4 m2 mouth, about 3.9% of it in cold air and 3.1% in warm, so more speed and thicker air bring more. Smoke is knocked out and goes overboard; everything else is kept, sulphuric acid too." + CatchHelp,
                    () => { State s = Of(co); return s == null ? RowText.Nothing : s.Why ?? RowText.Catch(s.Kg); }),
                Peroxide.Row("Acid", "Sulphuric acid in the air outside, by weight of what the scoop would bottle.",
                    () => { State s = Of(co); return s == null ? RowText.Nothing : AcidModel.Outside(s.Acid); }),
                Peroxide.Row("Airspeed", "Speed through the air. Docked, held to a station or hovering, there is no airspeed and nothing comes in.",
                    () => { State s = Of(co); return Flying(s) ? RowText.Speed(s.Speed) : RowText.NoAirspeed; }),
                Peroxide.Row("Ram temp", "The temperature the rammed air reaches the coolers at. The faster the ship, the hotter it is.",
                    () => { State s = Of(co); return Flying(s) ? MathUtils.GetTemperatureString(s.CoolerK) : RowText.Nothing; }),
                Peroxide.Row("Vessel", "The vessel the outlet fills: one standing behind the second tile from the left on the back edge, or one a coupler or hose end there leads to. The scoop stops at its rating.",
                    () =>
                    {
                        State s = Of(co);
                        CondOwner v = s != null && s.Into != null ? s.Into : Fittings.Filled(co.ship, co.GetPos(ScoopParts.Outlet));
                        if (v == null) return RowText.NoneOnOutlet;
                        FittingModel.Vessel m = Fittings.Model(v);
                        return RowText.Filled(m.Pressure, m.Rating);
                    }),
            };
        }

        // ---------------------------------------------------------------- power and heat

        /// <summary>The scoop draws its full load only while it is bottling gas, and a trickle otherwise. Before Ad Aspera's own patch.</summary>
        [HarmonyPatch(typeof(Powered), "UsePower")]
        internal static class PowerPatch
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(Powered __instance, CondOwner __0, ref double __1)
            {
                JsonPowerInfo pi = __instance.jsonPI;
                if (pi == null || pi.strName != ScoopParts.Power) return;
                State s = Of(__0);
                if (s == null || !s.Bottling) __1 *= ScoopModel.IdleWatts / ScoopModel.Watts;
            }
        }

        /// <summary>
        /// Its heat leaves with the cooling air, overboard: Ad Aspera is told to put none of its draw into the room, and not
        /// to shut it down in a hot room, as it does for reactors. Skipped, with a note in the log, if Ad Aspera has changed.
        /// </summary>
        [HarmonyPatch]
        internal static class Overboard
        {
            private static FieldInfo skip;

            private static MethodBase TargetMethod() { return AccessTools.Method(AccessTools.TypeByName("AdAspera.Equipment"), "Classify", new[] { typeof(CondOwner) }); }

            private static bool Prepare()
            {
                MethodInfo m = TargetMethod() as MethodInfo;
                skip = m != null ? AccessTools.Field(m.ReturnType, "Skip") : null;
                if (skip == null || skip.FieldType != typeof(bool)) { Plugin.Log.LogWarning("Ad Aspera's equipment heat has changed: the atmosphere scoop's draw will heat the room it stands in."); return false; }
                return true;
            }

            private static void Postfix(CondOwner co, object __result)
            {
                if (__result != null && co != null && co.HasCond(ScoopParts.Mark)) skip.SetValue(__result, true);
            }
        }
    }
}
