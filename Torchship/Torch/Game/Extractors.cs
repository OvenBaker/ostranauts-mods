using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AdAspera;
using HarmonyLib;

namespace Torchship
{
    /// <summary>
    /// The two extractors at work. The game's own gas pump on each keeps its clock, its knob, its sensor and its sound, as
    /// on a stock scrubber: once a second of game time, or once a frame when time runs faster, with the time gone by. The
    /// step itself is ours, from ExtractorModel: what is taken, where it goes, and the pressure valve. Gas is moved as every
    /// fitting of ours moves it (Fittings.Move), at the temperature of what it came from, as the stock pumps deliver it.
    /// Also their lamps, their menu and their info rows.
    /// </summary>
    internal static class Extractors
    {
        internal enum Lamp { Dark, Green, Amber }

        /// <summary>A machine's last step.</summary>
        internal sealed class State
        {
            internal string Doing;          // in a few words
            internal double Mols;           // mol/s that moved
            internal Lamp Lamp;             // as its picture has it
        }

        private static readonly ConditionalWeakTable<CondOwner, State> States = new ConditionalWeakTable<CondOwner, State>();
        internal static State Of(CondOwner co) { return States.GetOrCreateValue(co); }

        /// <summary>What a product is set to: the mark it carries, or what a new one is on.</summary>
        internal static int Pick(CondOwner co, int product)
        {
            for (int i = 0; i < ExtractorModel.Picks.Length; i++) if (i != ExtractorModel.First[product] && co.HasCond(ExtractorParts.Mark(product, i))) return i;
            return ExtractorModel.First[product];
        }

        /// <summary>A product's menu item: on to the next gas.</summary>
        internal static void Done(Interaction ia)
        {
            CondOwner co = ia.objThem;
            if (co == null) return;
            for (int p = 0; p < ExtractorModel.Products.Length; p++)
            {
                if (!ia.strName.StartsWith(ExtractorParts.Action + ExtractorModel.Products[p], StringComparison.Ordinal)) continue;
                int next = ExtractorModel.Next(Pick(co, p));
                for (int i = 0; i < ExtractorModel.Picks.Length; i++) if (i != ExtractorModel.First[p] && i != next && co.HasCond(ExtractorParts.Mark(p, i))) co.ZeroCondAmount(ExtractorParts.Mark(p, i));
                if (next != ExtractorModel.First[p]) co.SetCondAmount(ExtractorParts.Mark(p, next), 1.0);
            }
        }

        // ---------------------------------------------------------------- the step

        private static CondTrigger any, feed;

        /// <summary>One step of this many seconds. told: whether its knob and sensor have it running. True while gas moves.</summary>
        internal static bool Run(CondOwner co, bool told, double seconds)
        {
            State s = Of(co);
            s.Mols = 0.0;
            if (any == null) { any = DataHandler.GetCondTrigger("TIsAirtightNoHuman"); feed = DataHandler.GetCondTrigger(ExtractorParts.Feed); }
            Lamp lamp = !told ? Idle(s, "waiting for its sensor") : co.HasCond(ExtractorParts.GasMark) ? Sort(co, s, seconds) : Oxygen(co, s, seconds);
            if (lamp != s.Lamp) { s.Lamp = lamp; Show(co, lamp); }
            return lamp == Lamp.Green;
        }

        private static Lamp Idle(State s, string why) { s.Doing = why; return Lamp.Dark; }

        private static Lamp Oxygen(CondOwner co, State s, double seconds)
        {
            CondOwner from = Fittings.At(co.ship, co.GetPos(ExtractorParts.In), any, FittingModel.Side.Draw);
            if (from == null || from.GasContainer == null) return Idle(s, "nothing at its intake");
            bool open = from.GasContainer.IsVoid;
            double kpa = from.GetCondAmount("StatGasPpO2"), mols = kpa < ExtractorModel.LeastKpa ? 0.0 : ExtractorModel.Take(from.GetCondAmount("StatGasMolO2"), kpa, seconds, open);
            if (!(mols > 0.0)) return Idle(s, "no oxygen at its intake");
            Dictionary<string, double> oxygen = new Dictionary<string, double>(StringComparer.Ordinal) { { "O2", mols } };
            return Deliver(co, s, from, new[] { oxygen }, new[] { ExtractorParts.OutA }, seconds, open, () => "taking oxygen from the " + (from.HasCond("IsRoom") ? "room" : "vessel at its nozzle"));
        }

        private static Lamp Sort(CondOwner co, State s, double seconds)
        {
            CondOwner from = Fittings.At(co.ship, co.GetPos(ExtractorParts.In), feed, FittingModel.Side.Draw);
            if (from == null || from.GasContainer == null) return Idle(s, "no vessel on its inlet");
            Dictionary<string, double>[] streams = ExtractorModel.Sort(Fittings.Model(from), Pick(co, ExtractorModel.A), Pick(co, ExtractorModel.B), seconds);
            if (!(ExtractorModel.Sum(streams[0]) + ExtractorModel.Sum(streams[1]) + ExtractorModel.Sum(streams[2]) > 0.0)) return Idle(s, "the inlet vessel is empty");
            return Deliver(co, s, from, streams, new[] { ExtractorParts.OutA, ExtractorParts.OutB, ExtractorParts.OutWaste }, seconds, false, () => "sorting");
        }

        /// <summary>Puts each stream out at its point, or none of them if one is stopped.</summary>
        private static Lamp Deliver(CondOwner co, State s, CondOwner from, Dictionary<string, double>[] streams, string[] points, double seconds, bool endless, Func<string> doing)
        {
            int stop = Fittings.StopOn(co, FittingParts.Regulator);
            ExtractorModel.Outlet[] outlets = new ExtractorModel.Outlet[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                CondOwner into = Fittings.At(co.ship, co.GetPos(points[i]), any, FittingModel.Side.Fill);
                if (into == null || into.GasContainer == null) continue;
                outlets[i] = new ExtractorModel.Outlet
                {
                    Into = into, Kpa = into.GetCondAmount("StatGasPressure"), Volume = into.GetCondAmount("StatVolume"), Room = into.HasCond("IsRoom"), Void = into.GasContainer.IsVoid,
                    Ceiling = stop < 0 ? double.PositiveInfinity : FittingModel.Stops[stop].Setting(into.GetCondAmount("StatGasPressureMax")),
                };
            }
            double temp = Math.Max(1.0, from.GetCondAmount("StatGasTemp"));
            ExtractorModel.Step step = ExtractorModel.Deliver(streams, outlets, temp);
            string outlet = step.Stopped < 0 ? null : points.Length == 1 ? "its outlet" : ExtractorModel.Outlets[step.Stopped];
            if (step.Out == null && !step.Valve) return Idle(s, outlet + " leads nowhere");
            double moved = 0.0;
            if (step.Out != null)
                for (int i = 0; i < points.Length; i++)
                {
                    if (outlets[i] == null) continue;
                    CondOwner into = (CondOwner)outlets[i].Into;
                    if (endless) { Fittings.Give(into, step.Out[i], temp); moved += ExtractorModel.Sum(step.Out[i]); }      // the open air outside does not run down
                    else moved += Fittings.Move(from, into, step.Out[i]);
                }
            s.Mols = seconds > 0.0 ? moved / seconds : 0.0;
            if (step.Valve) { s.Doing = "STOPPED: " + outlet + " is at the valve's setting"; return Lamp.Amber; }
            s.Doing = doing();
            return Lamp.Green;
        }

        // ---------------------------------------------------------------- the lamp

        /// <summary>The running form's picture, with its lamp dark, green or amber. A machine that goes off, or is loaded, starts dark.</summary>
        private static void Show(CondOwner co, Lamp lamp)
        {
            Item item = co.Item;
            JsonItemDef def = item != null ? item.jid : null;
            if (def == null) return;
            if (lamp == Lamp.Dark) item.SetAlt(null, null);
            else item.SetAlt(def.strImg + (lamp == Lamp.Green ? "On" : "Stop"), def.strImgNorm, def.strImgDamaged, def.strDmgColor);
        }

        // ---------------------------------------------------------------- the info panel

        internal static IEnumerable<Radiators.Row> Rows(CondOwner co)
        {
            if (co == null || !co.HasCond(ExtractorParts.AnyPart)) return null;
            bool gas = co.HasCond(ExtractorParts.GasMark), working = co.HasCond("IsInstalled") && !co.HasCond("IsDamaged");
            List<Radiators.Row> rows = new List<Radiators.Row>();
            if (gas) rows.Add(Peroxide.Row("Products", "What goes to the two rings on its right side, the upper and the lower. Everything else goes to the waste ring at the bottom. Its menu changes each.",
                () => "A " + ExtractorModel.Picks[Pick(co, ExtractorModel.A)].Called + ", B " + ExtractorModel.Picks[Pick(co, ExtractorModel.B)].Called));
            if (working) rows.Add(Peroxide.Row("Doing", (gas ? "It takes 8 mol/s from the vessel on its inlet, whatever is in it." : "It takes 1 g/s of oxygen from ordinary cabin air, more from richer gas, 4 g/s at most.")
                + " It cannot tell when a vessel is full. A pressure valve fitted to it stops it at the valve's setting.", () => Doing(co, gas)));
            return rows.Count > 0 ? rows : null;
        }

        private static string Doing(CondOwner co, bool gas)
        {
            if (co.HasCond("IsOverrideOff")) return "switched off";
            if (co.HasCond("IsOff")) return "no power";
            State s = Of(co);
            if (s.Doing == null) return "-";
            if (s.Lamp != Lamp.Green) return s.Doing;
            return s.Doing + ", " + (gas ? s.Mols.ToString("0.0") + " mol/s" : (s.Mols * FittingModel.Molar("O2") * 1000.0).ToString("0.00") + " g/s");
        }

        // ---------------------------------------------------------------- the game's side

        /// <summary>
        /// The game's gas pump has come to its step on one of ours: it is asked as the game asks (the knob, then the picked
        /// sensor, or itself with none) and ours is done in its place. Last, after Signals has put its own answer in the
        /// sensor's place. The two times are the game's record of when it last ran, which its sound and Ad Aspera's idle draw go by.
        /// </summary>
        [HarmonyPatch(typeof(GasPump), "Respire2")]
        internal static class StepPatch
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(CondOwner ___co, float fCoeff, string ___strRemoteID, CondTrigger ___ctSignalMain, ref double ____lastActivePump, ref double ____lastActivePumpAir)
            {
                if (___co == null || !___co.HasCond(ExtractorParts.AnyPart)) return true;
                try
                {
                    if (Run(___co, Told(___co, ___strRemoteID, ___ctSignalMain), fCoeff)) ____lastActivePump = ____lastActivePumpAir = ___co.Clock.Epoch;
                }
                catch (Exception e) { Report.Once("An extractor failed", e); }
                return false;
            }
        }

        internal static bool Told(CondOwner co, string remote, CondTrigger ready)
        {
            if (co.HasCond("IsOverrideOn")) return true;
            if (co.HasCond("IsOverrideOff") || ready == null) return false;
            return ready.Triggered(remote == null ? co : co.ship.GetCOByID(remote));
        }
    }
}
