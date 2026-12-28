using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The rail reactor at work. Its core runs the game's own reactor routine, like any other; this sits either side of that
    /// routine and shows it a stock reactor's parts: the breech for its lasers and its field coils, the charged rail for its
    /// capacitors, and the fuel regulator plugged into the breech among the rest. What the game has no part for is done here:
    /// reading the rail, pumping out, charging and the test shot. Thrust, fuel and heat are TorchDrive's, as for every torch.
    ///
    /// The rail is looked for only when the game itself looks for the reactor's parts again (something fitted, taken out or
    /// broken). Between those, each turn of the reactor only reads the condition of the parts already found.
    /// </summary>
    [HarmonyPatch(typeof(FusionIC), "Run")]
    internal static class Rail
    {
        internal const string ChargeKey = "aaRailCharge";                 // the CHARGE switch, beside the game's own on the reactor's panel

        internal sealed class State
        {
            public RailLine Line;
            public CondOwner Breech;
            public readonly List<CondOwner> Parts = new List<CondOwner>();       // the sections found, S1 first; null where there is none
            public readonly List<CondOwner> Regulators = new List<CondOwner>();  // plugged into the breech
            public bool Lit, Charging;
            public double Charge, ShotAt = -1.0;                                // game time the test slug was fired; -1 with none in the rail
            public double Passed;                                               // sections it has gone by
            public double Load;                                                 // what it is drawing from the ship's supply, as a share of the most a start-up takes
            internal double Drew, Turn;                                         // kWh this turn by what is done here, and the turn's length
            internal bool Works;                                                // this turn, the rail stands in for the stock parts
            internal double Pressure = 1.0;
            internal string Lamps;

            public bool Shooting { get { return ShotAt >= 0.0; } }

            /// <summary>How full a section is now, S1 at 0: filling from the breech, emptied as a slug goes by.</summary>
            public double Cell(int i)
            {
                if (!Shooting) return RailStart.Cell(Charge, i, Line.Sections);
                return i < (int)Passed ? 0.0 : (i > (int)Passed ? 1.0 : 1.0 - (Passed - i));
            }
        }

        private static readonly ConditionalWeakTable<FusionIC, State> States = new ConditionalWeakTable<FusionIC, State>();
        private static CondTrigger standing;

        private static readonly AccessTools.FieldRef<FusionIC, List<string>> Points = AccessTools.FieldRefAccess<FusionIC, List<string>>("aModulePoints");
        private static readonly AccessTools.FieldRef<FusionIC, bool> Ignited = AccessTools.FieldRefAccess<FusionIC, bool>("bIgnition");
        private static readonly AccessTools.FieldRef<FusionIC, List<CondOwner>> Modules = Of("aModules"), Lasers = Of("aLasers"), Generators = Of("aMHDs"), Cryos = Of("aCryos"),
            Feeders = Of("aPellets"), CorePumps = Of("aCorePumps"), Coils = Of("aCoils"), Capacitors = Of("aCaps"), FuelRegulators = Of("aFuelRegs");
        private static AccessTools.FieldRef<FusionIC, List<CondOwner>> Of(string field) { return AccessTools.FieldRefAccess<FusionIC, List<CondOwner>>(field); }

        /// <summary>The state of a rail reactor, or null for any other and for one that has not had a turn yet.</summary>
        internal static State StateOf(FusionIC core) { State s; return core != null && States.TryGetValue(core, out s) ? s : null; }
        internal static State StateOf(CondOwner reactor) { return TorchFit.OnRail(reactor) ? StateOf(reactor.GetComponent<FusionIC>()) : null; }

        private static bool Switch(CondOwner core, string key) { return string.Equals(core.GetGPMInfo("Panel A", key), "true", StringComparison.OrdinalIgnoreCase); }
        internal static void Put(CondOwner core, string key, string value)
        {
            Dictionary<string, string> map;
            if (core.mapGUIPropMaps != null && core.mapGUIPropMaps.TryGetValue("Panel A", out map) && map != null) map[key] = value;
        }
        private static bool Bus(CondOwner core) { string v = core.GetGPMInfo("Panel A", "knobBus"); return v == "1" || v == "2"; }

        internal static double Pressure(CondOwner core, bool bore) { return 1.0 - Math.Max(0.0, Math.Min(1.0, core.GetCondAmount(bore ? RailParts.BoreDrawn : RailParts.ChamberDrawn))); }

        // ---------------------------------------------------------------- the walk

        private static Vector2 At(CondOwner core, double px, double py)
        {
            Vector3 r = core.tf.right, p = core.tf.position;
            return new Vector2((float)(p.x + r.x / 16.0 * px - r.y / 16.0 * py), (float)(p.y + r.y / 16.0 * px + r.x / 16.0 * py));
        }

        /// <summary>
        /// Goes down the line from the chamber's flat end, a part's length at a time, until it meets the breech. A part counts
        /// where its middle is on the line, a whole number of lengths out, and it lies along it.
        /// </summary>
        private static void Walk(FusionIC fic, CondOwner core, State s)
        {
            s.Parts.Clear(); s.Regulators.Clear(); s.Breech = null;
            if (standing == null) standing = DataHandler.GetCondTrigger(RailParts.Standing);
            Vector2 along = core.tf.right;
            List<CondOwner> at = new List<CondOwner>();
            int last = 0;
            for (int k = 0; k < RailModel.Most + 3 && s.Breech == null; k++)
            {
                Vector2 middle = At(core, -64.0 - 48.0 * k, 0.0);
                at.Clear();
                core.ship.GetCOsAtWorldCoords1(middle, standing, false, false, at);
                CondOwner found = null;
                foreach (CondOwner co in at)
                {
                    if (co == null || co.bDestroyed) continue;
                    Vector2 off = (Vector2)co.tf.position - middle, facing = co.tf.right;
                    if (off.magnitude > 0.3f) continue;
                    float with = facing.x * along.x + facing.y * along.y;
                    if (co.HasCond(RailParts.BreechMark)) { if (with > 0.9f) s.Breech = co; }
                    else if (Mathf.Abs(with) > 0.9f) found = co;
                }
                if (s.Breech != null) break;
                s.Parts.Add(found);
                if (found != null) last = s.Parts.Count;
            }
            if (s.Breech == null) s.Parts.RemoveRange(last, s.Parts.Count - last);      // no breech: the line is what there is of it
            s.Parts.Reverse();
            if (s.Breech == null || s.Breech.mapPoints == null) return;
            at.Clear();
            for (int i = 1; i <= RailParts.BreechSockets.Length; i++)
                if (s.Breech.mapPoints.ContainsKey(RailParts.Module(i))) core.ship.GetCOsAtWorldCoords1(s.Breech.GetPos(RailParts.Module(i)), fic.CTModule, false, false, at);
            foreach (CondOwner co in at) if (co != null && co.HasCond("IsFusionFuelRegulator") && !s.Regulators.Contains(co)) s.Regulators.Add(co);
        }

        private static double Condition(CondOwner part)
        {
            if (part == null || part.HasCond("IsDamaged")) return 0.0;
            double max = part.GetCondAmount("StatDamageMax"), c = max > 0.0 ? 1.0 - part.GetCondAmount("StatDamage") / max : 1.0;
            return c > 0.0 ? Math.Min(1.0, c) : 0.0;
        }

        /// <summary>The line as it stands now, from the parts last found.</summary>
        private static void Judge(State s)
        {
            int n = s.Parts.Count;
            double[] condition = s.Line.Condition != null && s.Line.Condition.Length == n ? s.Line.Condition : new double[n];
            bool[] crossing = s.Line.Crossing != null && s.Line.Crossing.Length == n ? s.Line.Crossing : new bool[n];
            for (int i = 0; i < n; i++) { condition[i] = Condition(s.Parts[i]); crossing[i] = s.Parts[i] != null && s.Parts[i].HasCond(RailParts.CrossingMark); }
            s.Line = RailModel.Judge(condition, crossing, Condition(s.Breech) > 0.0);
        }

        internal static bool Gone(CondOwner co) { return co == null || co.bDestroyed || co.ship == null; }

        // ---------------------------------------------------------------- the reactor's turn

        /// <summary>The game's own look for what is plugged in, done here in its place so that the breech's regulator can be among it.</summary>
        private static void Scan(FusionIC fic, CondOwner core, State s)
        {
            List<CondOwner> all = new List<CondOwner>();
            foreach (string point in Points(fic)) core.ship.GetCOsAtWorldCoords1(core.GetPos(point), fic.CTModule, false, false, all);
            Walk(fic, core, s);
            List<CondOwner> feeders = new List<CondOwner>(), cryos = new List<CondOwner>(), regulators = new List<CondOwner>(), generators = new List<CondOwner>();
            foreach (CondOwner co in all)
            {
                List<CondOwner> to = co.HasCond("IsFusionPelletFeeder") ? feeders : co.HasCond("IsFusionCryoPump") ? cryos : co.HasCond("IsFusionFuelRegulator") ? regulators : co.HasCond("IsFusionMHDGenerator") ? generators : null;
                if (to != null && !to.Contains(co)) to.Add(co);
            }
            foreach (CondOwner co in s.Regulators) { if (!all.Contains(co)) all.Add(co); if (!regulators.Contains(co)) regulators.Add(co); }
            Modules(fic) = all; Feeders(fic) = feeders; Cryos(fic) = cryos; FuelRegulators(fic) = regulators; Generators(fic) = generators;
            Lasers(fic) = new List<CondOwner>(); Capacitors(fic) = new List<CondOwner>(); CorePumps(fic) = new List<CondOwner>(); Coils(fic) = new List<CondOwner>();
            core.ship.bCheckFusion = false;
        }

        private static bool Stale(FusionIC fic, CondOwner core, State s)
        {
            if (Modules(fic) == null || core.ship.bCheckFusion) return true;
            foreach (CondOwner co in Modules(fic)) if (Gone(co)) return true;
            foreach (CondOwner co in s.Parts) if (!ReferenceEquals(co, null) && Gone(co)) return true;
            return !ReferenceEquals(s.Breech, null) && Gone(s.Breech);
        }

        private static void Prefix(FusionIC __instance, double fDeltaTime, out State __state)
        {
            __state = null;
            try
            {
                CondOwner core = __instance.COSelf;
                if (!TorchFit.OnRail(core) || core.ship == null || core.Pwr == null || core.Pwr.jsonPI == null || Points(__instance) == null) return;
                State s = States.GetOrCreateValue(__instance);
                if (Stale(__instance, core, s)) Scan(__instance, core, s);
                Judge(s);
                s.Lit = Ignited(__instance);
                Ready(__instance, core, s, Math.Max(0.0, fDeltaTime));
                __state = s;
            }
            catch (Exception e) { Report.Once("The rail reactor could not be read", e); }
        }

        private static void Ready(FusionIC fic, CondOwner core, State s, double dt)
        {
            bool bus = Bus(core);
            s.Works = s.Line.Sound && TorchDrive.FixedRates && Plugin.NewTorch.Value && TorchSwitch.On;
            s.Drew = 0.0; s.Turn = dt;
            if (s.Lit && !(s.Line.Sound && Switch(core, "chkCryo") && Switch(core, "chkCoilFwd") && Switch(core, "chkCoilRear") && Switch(core, "chkFuelReg") && Switch(core, "chkPellet")))
            {
                // A section gone under a lit reactor puts it out at once, and so does switching off anything it burns by: the bus opens, and the game's own shutdown follows in this turn.
                Put(core, "knobBus", "0");
                bus = false;
            }
            if (!s.Line.Sound || !bus) Put(core, "chkAlign", "false");
            if (!bus) { Put(core, ChargeKey, "false"); s.ShotAt = -1.0; s.Passed = 0.0; }

            Pump(core, s, bus, dt);
            s.Pressure = Math.Max(Pressure(core, false), Pressure(core, true));
            if (!s.Lit) core.SetCondAmount("StatICPressureA", s.Pressure);
            s.Charge = core.GetCondAmount("StatICCapA");
            if (s.Lit) { s.Charge = 0.0; s.Charging = false; s.ShotAt = -1.0; s.Passed = 0.0; }
            else if (s.Shooting) Shoot(core, s);
            else Fill(core, s, bus, dt);
            core.SetCondAmount("StatICCapA", s.Charge);

            bool charged = s.Works && (s.Lit || !s.Shooting && s.Charge >= RailStart.Full);
            Hold(Lasers(fic), s.Works ? s.Breech : null);
            Hold(Capacitors(fic), charged ? s.Breech : null);
            // The stock coils take 5.7 MW from the moment they are switched on, and are the last thing a stock start-up asks for. These are
            // switched on early and kept cold; they take their current when the igniter is thrown, or the ship's batteries would be flat by then.
            Hold(Coils(fic), s.Lit || Switch(core, "chkIgnition") ? s.Breech ?? Sound(s) : null);
            CorePumps(fic).Clear();
        }
        private static CondOwner Sound(State s) { foreach (CondOwner co in s.Parts) if (co != null) return co; return null; }
        private static void Hold(List<CondOwner> list, CondOwner one) { list.Clear(); if (one != null) list.Add(one); }

        private static void Draw(CondOwner core, State s, double kWh) { core.Pwr.UserPowerExt(kWh); s.Drew += kWh; }

        private static void Pump(CondOwner core, State s, bool bus, double dt)
        {
            string knob = core.GetGPMInfo("Panel A", "knobPump");
            bool on = bus && (knob == "1" || knob == "2");
            if (s.Lit && !on) return;               // a burning reactor keeps itself empty
            double chamber = RailStart.Pressure(Pressure(core, false), on, false, dt), bore = RailStart.Pressure(Pressure(core, true), on, true, dt);
            core.SetCondAmount(RailParts.ChamberDrawn, 1.0 - chamber);
            core.SetCondAmount(RailParts.BoreDrawn, 1.0 - bore);
            if (on && dt > 0.0) Draw(core, s, RailStart.PumpKWhPerSecond * dt);
        }

        private static void Fill(CondOwner core, State s, bool bus, double dt)
        {
            double limit = RailStart.Limit(s.Line);
            s.Charging = bus && Switch(core, ChargeKey) && limit > 0.0 && Pressure(core, true) < RailStart.Ready;
            if (!s.Charging) { s.Charge = RailStart.Drain(s.Charge, dt); return; }
            double was = Math.Min(s.Charge, limit);
            s.Charge = RailStart.Charge(was, limit, dt);
            if (s.Charge > was) Draw(core, s, RailModel.ChargeKWh * (s.Charge - was));
        }

        private static void Shoot(CondOwner core, State s)
        {
            if (!s.Line.Sound) { s.Charge = 0.0; s.ShotAt = -1.0; s.Passed = 0.0; return; }
            int n = s.Line.Sections;
            s.Passed = RailStart.Passed(n, s.Line.Worst, core.Clock.Epoch - s.ShotAt);
            s.Charge = 1.0 - s.Passed / n;
            if (s.Passed < n) return;
            s.Charge = 0.0; s.ShotAt = -1.0; s.Passed = 0.0;
            Put(core, "chkAlign", "true");
        }

        /// <summary>Whether a test slug can be fired now, and firing it.</summary>
        internal static bool CanShoot(CondOwner core, State s) { return s != null && !s.Lit && !s.Shooting && s.Line.Sound && Bus(core) && s.Charge >= RailStart.Full; }
        internal static bool Fire(CondOwner core)
        {
            State s = StateOf(core);
            if (!CanShoot(core, s)) return false;
            s.ShotAt = core.Clock.Epoch; s.Passed = 0.0;
            Put(core, "chkAlign", "false");
            return true;
        }

        private static void Postfix(FusionIC __instance, State __state)
        {
            if (__state == null) return;
            try
            {
                CondOwner core = __instance.COSelf;
                bool lit = Ignited(__instance);
                // The stand-ins are not lasers, coils or capacitors: the marks the game leaves on those come off again.
                foreach (CondOwner co in new[] { __state.Breech, Sound(__state) })
                    if (!Gone(co)) { co.ZeroCondAmount("StatPower"); co.ZeroCondAmount("IsOverrideOff"); }
                // The game empties its capacitors when it finds none, and keeps one figure for the pressure and the heat of a core.
                if (!lit)
                {
                    core.SetCondAmount("StatICCapA", __state.Charge);
                    core.SetCondAmount("StatICPressureA", __state.Pressure);
                }
                __state.Lit = lit;
                // The game keeps what its own part of the turn asked for as the difference of these two, in millionths. Lit with its generator on, the reactor feeds itself.
                double asked = Math.Max(0.0, core.GetCondAmount("StatICPwrLoad") - core.GetCondAmount("StatICPwrFus")) * 1e6 + __state.Drew;
                if (!Bus(core) || lit && core.HasCond("IsReadyRecharge")) asked = 0.0;
                __state.Load = __state.Turn > 0.0 ? Math.Min(1.0, asked / __state.Turn * 3600.0 / RailStart.FullLoadKW) : __state.Load;
                Light(core, __state);
            }
            catch (Exception e) { Report.Once("The rail reactor's turn could not be finished", e); }
        }

        // ---------------------------------------------------------------- wear

        /// <summary>
        /// Thrust wears every section at ten times the rate a stock laser array wears at, counted by the helium-3 burned so that a
        /// skip through time wears it the same as sitting through it.
        /// </summary>
        internal static void Wear(CondOwner reactor, double he)
        {
            State s = StateOf(reactor);
            if (s == null || !(he > 0.0)) return;
            double each = 1.5844382307706396E-08 * he / (RailModel.He3PerHour / 3600.0);
            foreach (CondOwner co in s.Parts)
            {
                if (Gone(co)) continue;
                co.AddCondAmount("StatDamage", MathUtils.Rand(0.0, each * co.GetCondAmount("StatDamageMax"), MathUtils.RandType.Flat));
                if (co.Item != null) co.Item.VisualizeOverlays();
            }
        }

        // ---------------------------------------------------------------- the lamps on the parts

        private static readonly ConditionalWeakTable<CondOwner, Renderer[]> Lamps = new ConditionalWeakTable<CondOwner, Renderer[]>();

        /// <summary>Each section's lamp: white while it holds a charge or fires, red where it is the first the rail cannot get past. The breech shows a slug loaded.</summary>
        private static void Light(CondOwner core, State s)
        {
            int n = s.Line.Sections, broken = Bus(core) ? s.Line.Broken : -1;
            char[] now = new char[n + 1];
            for (int i = 0; i < n; i++) now[i] = i == broken ? 'f' : (s.Lit || s.Cell(i) > 0.99 ? 'n' : '.');
            now[n] = s.Lit || !s.Shooting && s.Charge >= RailStart.Full ? 'n' : '.';
            string want = new string(now);
            if (want == s.Lamps) return;
            s.Lamps = want;
            for (int i = 0; i < n; i++) Lamp(s.Parts[i], want[i], s.Line.Crossing[i] ? RailFigures.Crossing : RailFigures.Section);
            Lamp(s.Breech, want[n], RailFigures.Breech);
        }

        internal static void Lamp(CondOwner part, char show, PartFigures fig)
        {
            if (Gone(part) || part.Item == null) return;
            Renderer[] both;
            if (!Lamps.TryGetValue(part, out both)) Lamps.Add(part, both = new Renderer[2]);
            for (int i = 0; i < 2; i++)
            {
                bool on = show == (i == 0 ? 'n' : 'f');
                if (both[i] == null && on) both[i] = Overlay(part, RailParts.Lamp(fig, i == 1));
                if (both[i] != null) both[i].enabled = on;
            }
        }

        /// <summary>A picture laid over a part, as the game lays its own light sprites: the part's own size and way round.</summary>
        private static Renderer Overlay(CondOwner part, string picture)
        {
            if (Equipment.Art(picture + ".png") == null) return null;
            Transform t = DataHandler.GetMesh("prefabQuadLightSprite").transform;
            t.SetParent(part.Item.TF);
            t.localPosition = new Vector3(0f, 0f, t.localPosition.z);
            t.localRotation = Quaternion.identity;
            t.localScale = new Vector3(1f, 1f, t.localScale.z);
            Renderer r = t.GetComponent<Renderer>();
            r.sharedMaterial = DataHandler.GetMaterial(r, picture);
            return r;
        }
    }
}
