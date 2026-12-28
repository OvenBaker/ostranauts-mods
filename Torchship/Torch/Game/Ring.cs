using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Ostranauts.Core;
using Ostranauts.Objectives;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The ring reactor at work. The game takes it for a reactor core and gives it a reactor's turn four times a second; the turn is taken
    /// here instead of by the game's own routine, which knows only pellets and lasers. Everything the ring does is RingModel's; this
    /// tells it what is fitted, what the room and the ship's supply are like, and puts what comes out of it on the ship: power, heat, damage, the
    /// alarm. Thrust, fuel and courses are TorchDrive's, as for every torch.
    ///
    /// Its state goes with the ring in its own settings, so a save keeps it, and so does a change of form.
    /// </summary>
    [HarmonyPatch(typeof(FusionIC), "Run")]
    internal static class Ring
    {
        internal const string Key = "aaRing", Panel = "Panel A";
        internal const string AlarmMark = "IsTsRingAlarm", Quiet = "TIsTsRingQuiet";
        private const double Longest = 60.0;                    // seconds worked before the ship's supply is asked again

        internal sealed class Unit
        {
            internal readonly RingState S = new RingState();
            internal FusionIC Core;
            internal double At = double.NaN;                    // game time worked up to
            internal double Ahead;                              // seconds of a skip worked before the clock moved
            // The parts standing at their places; null where there is none.
            internal readonly CondOwner[] Pumps = new CondOwner[2], Banks = new CondOwner[2], Chillers = new CondOwner[4];
            internal CondOwner Meter;
            internal bool Looked, WasLit, Alarm;
            internal float LookedAt, RemindedAt;
            // The ship's supply over the last few seconds.
            internal double Held = double.NaN, Given, Own, Others, Span;
        }

        private static readonly ConditionalWeakTable<CondOwner, Unit> Units = new ConditionalWeakTable<CondOwner, Unit>();
        private static readonly AccessTools.FieldRef<FusionIC, bool> Ignited = AccessTools.FieldRefAccess<FusionIC, bool>("bIgnition");
        private static readonly AccessTools.FieldRef<FusionIC, double> LastRun = AccessTools.FieldRefAccess<FusionIC, double>("fTimeLastRun"), NextRun = AccessTools.FieldRefAccess<FusionIC, double>("fTimeNextRun");
        private static readonly Func<Powered, double, List<CondOwner>, double> Gather = (Func<Powered, double, List<CondOwner>, double>)Delegate.CreateDelegate(typeof(Func<Powered, double, List<CondOwner>, double>), AccessTools.Method(typeof(Powered), "GatherPower"));

        /// <summary>The ring's record, read back from its own settings the first time it is asked for. Null for anything but a fitted ring.</summary>
        internal static Unit Of(CondOwner co)
        {
            if (co == null || co.bDestroyed || !TorchFit.OnRing(co) || !co.HasCond("IsInstalled")) return null;
            Unit u;
            if (Units.TryGetValue(co, out u)) return u;
            u = new Unit();
            string kept;
            Dictionary<string, string> map = Map(co, false);
            if (map != null && map.TryGetValue(Key, out kept) && u.S.Load(kept)) u.WasLit = u.S.Lit;
            Units.Add(co, u);
            return u;
        }
        /// <summary>For the panels: the live state, or null if this is not a ring.</summary>
        internal static RingState StateOf(CondOwner reactor) { Unit u = Of(reactor); return u == null ? null : u.S; }

        private static Dictionary<string, string> Map(CondOwner co, bool make)
        {
            if (co.mapGUIPropMaps == null) return null;
            Dictionary<string, string> map;
            if (co.mapGUIPropMaps.TryGetValue(Panel, out map) && map != null) return map;
            return make ? co.mapGUIPropMaps[Panel] = new Dictionary<string, string>() : null;
        }
        private static void Put(CondOwner co, string key, string value) { Dictionary<string, string> map = Map(co, true); if (map != null) map[key] = value; }
        private static double Number(CondOwner co, string key) { double v; return double.TryParse(co.GetGPMInfo(Panel, key), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0.0; }

        /// <summary>A ring just built starts cold, whatever its sections were doing when they were a ring.</summary>
        internal static void Forget(CondOwner co)
        {
            Units.Remove(co);
            Dictionary<string, string> map = Map(co, false);
            if (map != null) map.Remove(Key);
        }

        private static void Keep(CondOwner co)
        {
            Unit u;
            if (co != null && Units.TryGetValue(co, out u)) Put(co, Key, u.S.Save());
        }

        [HarmonyPatch(typeof(CondOwner), "GetJSONSave")]
        internal static class Saved
        {
            private static void Prefix(CondOwner __instance)
            {
                if (RingParts.Made == 0) return;
                try { Keep(__instance); } catch (Exception e) { Report.Once("The ring reactor's state could not be saved", e); }
            }
        }

        /// <summary>Worn out, mended or taken out, it becomes another thing with the same settings: what it was doing goes with them.</summary>
        [HarmonyPatch(typeof(CondOwner), "ModeSwitch")]
        internal static class Changed
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(CondOwner __instance)
            {
                if (RingParts.Made == 0) return;
                try { Keep(__instance); } catch (Exception e) { Report.Once("The ring reactor's state could not be carried over", e); }
            }
        }

        // ---------------------------------------------------------------- the controls the panels work through

        /// <summary>The thrust lever, 0 (hold) or 0.4 to 2. False where the game will not have a torch lit: the no-wake zone round a station.</summary>
        internal static bool SetLever(CondOwner reactor, double lever)
        {
            RingState s = StateOf(reactor);
            if (s == null) return false;
            lever = RingModel.FromSlide(RingModel.ToSlide(lever));
            if (lever > 0.0 && Plugin.TorchNoWake.Value && string.Equals(reactor.GetGPMInfo(Panel, "bNWZ"), "true", StringComparison.OrdinalIgnoreCase)) return false;
            if (lever > 0.0) Put(reactor, "knobRatio", "1");
            Put(reactor, "slidCycle", RingModel.ToSlide(lever).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
            s.Lever = lever;
            return true;
        }

        internal static void SetSafety(CondOwner reactor, bool on)
        {
            RingState s = StateOf(reactor);
            if (s == null) return;
            s.Safety = on;
            Put(reactor, TorchDrive.SafetyKey, on ? "0" : "1");
            TorchDrive.Rec rec = TorchDrive.ForShip(reactor.ship);
            if (rec != null) rec.SafetyOff = !on;
        }

        /// <summary>The manual in the ring's pocket, or null.</summary>
        internal static CondOwner Manual(CondOwner reactor)
        {
            if (reactor == null || reactor.objContainer == null) return null;
            foreach (CondOwner co in reactor.objContainer.GetCOs(true)) if (co != null && co.strCODef == RingParts.Manual) return co;
            return null;
        }

        // ---------------------------------------------------------------- the reactor's turn

        private static bool Prefix(FusionIC __instance) { return !TorchFit.OnRing(__instance.COSelf); }        // the game's own routine is not for this one

        // First, so that it comes between what TorchDrive does before a reactor's turn and what it does after.
        [HarmonyPriority(Priority.First)]
        private static void Postfix(FusionIC __instance)
        {
            CondOwner co = __instance.COSelf;
            if (!TorchFit.OnRing(co)) return;
            try
            {
                double now = co.Clock.Epoch;
                LastRun(__instance) = now; NextRun(__instance) = now + 0.27;
                Unit u = co.ship == null ? null : Of(co);
                if (u == null) return;
                u.Core = __instance;
                double seconds = double.IsNaN(u.At) ? 0.0 : now - u.At;
                if (double.IsNaN(u.At) || seconds > 0.0) u.At = now;
                Step(co, u, Math.Max(0.0, seconds), 0.0);
                u.Ahead = 0.0;
                Warn(co, u);
            }
            catch (Exception e) { Report.Once("The ring reactor's turn failed", e); }
        }

        /// <summary>Works the ring on by this many seconds. ahead: how far past the game's clock they start, in a skip that is being worked through before it moves.</summary>
        internal static void Step(CondOwner co, Unit u, double seconds, double ahead)
        {
            RingState s = u.S;
            Ship ship = co.ship;
            Look(co, u);
            TorchDrive.Rec rec = TorchDrive.ForShip(ship);
            Room room = ship.GetRoomAtWorldCoords1(co.tf.position, false);
            Told(co, u, rec, room, seconds, ahead);

            double joules = 0.0;
            for (double left = seconds; left > 1e-9; left -= Longest)
            {
                double span = Math.Min(left, Longest);
                bool power = s.Lit || Fed(co, u, span);
                for (double part = span; part > 1e-9; part -= 1.0)
                {
                    double dt = Math.Min(1.0, part);
                    joules += Math.Max(0.0, RingModel.Leaks(s)) * 1000.0 * dt;
                    RingModel.Second(s, dt, power);
                }
            }
            if (joules > 0.0 && room != null) Peroxide.Sky.Give(room, ship, joules, seconds);
            Hurt(co, u);

            if (s.Lit) Burn(co, u, rec, seconds);
            else if (u.WasLit || Ignited(u.Core)) Out(co, u);
            u.WasLit = s.Lit;
            // The game's mark for a core that may be taken out: no field and no fire.
            bool idle = s.Field <= 0.0 && !s.Building && !s.Lit;
            if (co.HasCond("IsOff") != idle) { if (idle) co.SetCondAmount("IsOff", 1.0); else co.ZeroCondAmount("IsOff"); }
            Lamps(co, u);
        }

        // ---------------------------------------------------------------- what stands round it

        private static bool Gone(CondOwner co, Ship ship) { return !ReferenceEquals(co, null) && (co == null || co.bDestroyed || co.ship != ship); }

        private static CondTrigger parts;

        private static void Look(CondOwner co, Unit u)
        {
            Ship ship = co.ship;
            bool stale = !u.Looked || ship.bCheckFusion || Time.realtimeSinceStartup > u.LookedAt + 2f || Gone(u.Meter, ship);
            foreach (CondOwner[] some in new[] { u.Pumps, u.Banks, u.Chillers }) foreach (CondOwner part in some) stale |= Gone(part, ship);
            if (!stale) return;
            u.Looked = true; u.LookedAt = Time.realtimeSinceStartup;
            ship.bCheckFusion = false;
            for (int i = 0; i < 2; i++) { u.Pumps[i] = At(co, RingLayout.Pump, i, RingParts.PumpMark); u.Banks[i] = At(co, RingLayout.Bank, i, RingParts.BankMark); }
            u.Meter = At(co, RingLayout.Meter, 0, RingParts.MeterMark);
            List<CondOwner> found = new List<CondOwner>();
            for (int i = 0; i < 4; i++)
            {
                u.Chillers[i] = null;
                if (u.Core == null || co.mapPoints == null || !co.mapPoints.ContainsKey(RailParts.Module(i + 1))) continue;       // a broken ring has no plugs
                found.Clear();
                ship.GetCOsAtWorldCoords1(co.GetPos(RailParts.Module(i + 1)), u.Core.CTModule, false, false, found);
                foreach (CondOwner part in found) if (part != null && part.HasCond("IsFusionCryoPump")) u.Chillers[i] = part;
            }
        }

        private static CondOwner At(CondOwner co, RingLayout.Stand stand, int place, string mark)
        {
            if (parts == null) parts = DataHandler.GetCondTrigger(RingParts.PartStanding);
            Vector3 p = co.tf.position, r = co.tf.right;
            double x = stand.X(place), y = stand.Y(place);
            Vector2 at = new Vector2((float)(p.x + r.x * x - r.y * y), (float)(p.y + r.y * x + r.x * y));
            List<CondOwner> found = new List<CondOwner>();
            co.ship.GetCOsAtWorldCoords1(at, parts, false, false, found);
            foreach (CondOwner part in found) if (part != null && part.HasCond(mark) && ((Vector2)part.tf.position - at).magnitude < 0.3f) return part;
            return null;
        }

        /// <summary>How broken a part is, per cent: 100 where there is none, or it no longer works.</summary>
        private static double Damage(CondOwner part)
        {
            if (part == null || part.HasCond("IsDamaged")) return 100.0;
            double max = part.GetCondAmount("StatDamageMax");
            return max > 0.0 ? Math.Max(0.0, Math.Min(100.0, 100.0 * part.GetCondAmount("StatDamage") / max)) : 0.0;
        }
        private static bool Broken(CondOwner part) { return part == null || part.HasCond("IsDamaged"); }

        private static void Told(CondOwner co, Unit u, TorchDrive.Rec rec, Room room, double seconds, double ahead)
        {
            RingState s = u.S;
            Ship ship = co.ship;
            s.Mass = Math.Max(0.1, TorchDrive.DriveMass(ship) / 1000.0);
            if (rec != null) { s.He3 = rec.He; s.Deuterium = rec.D2O; s.LimitGees = TorchDrive.CrewGees; }
            if (!TorchDrive.FixedRates || !TorchSwitch.On) s.He3 = s.Deuterium = 0.0;       // it needs this mod's own drive, which draws its fuel: without it there is none to burn
            s.Safety = !TorchDrive.SafetyIsOff(co);
            for (int i = 0; i < 2; i++) s.LostPumps[i] = Broken(u.Pumps[i]);
            for (int i = 0; i < 4; i++) s.LostChillers[i] = Broken(u.Chillers[i]);
            s.Damage[0] = Damage(co); s.Damage[1] = Math.Max(Damage(u.Banks[0]), Damage(u.Banks[1])); s.Damage[2] = Damage(u.Meter);
            if (s.Lit && s.Damage[2] >= 100.0) s.Lit = false;           // no fuel gets past a broken metering block; the field holds
            if (s.Damage[2] >= 100.0) s.Fuel = false;

            // A ring broken by a hit holds no field and burns nothing. That is all: the damage of a lost field is for one lost to heat or to the power.
            if (co.HasCond("IsDamaged") && (s.Field > 0.0 || s.Building || s.Lit))
            {
                s.Lit = s.Building = s.Falling = false; s.Tripped = true;
                s.Field = s.Built = s.Settle = 0.0; s.Rough = 1.0;
            }

            // The lever is the game's own control. On a course the plan has it.
            double slide = Number(co, "slidCycle");
            if (s.Lit && TorchDrive.OnCourse(ship)) s.Lever = ahead > 0.0 ? Planned(ship, ahead + seconds / 2.0) : TorchPlant.RingLever(rec != null ? TorchDrive.LiveRate(ship, rec) : TorchRate.Standby);
            else
            {
                if (s.Lit && Number(co, "knobRatio") != 1.0 && slide > 0.0) { Put(co, "slidCycle", "0"); slide = 0.0; }     // as the game does with a drive that is not enabled
                s.Lever = RingModel.FromSlide(slide);
            }

            CondOwner air = room == null || room.Void ? null : room.CO;
            s.Air = air != null && air.GetCondAmount("StatGasPressure") > 1.0;
            if (air != null)
            {
                double walls, gas;
                Peroxide.Sky.Holds(room, ship, out gas, out walls);
                s.Room = (s.Air ? air.GetCondAmount("StatGasTemp") + (air.GasContainer != null ? air.GasContainer.fDGasTemp : 0.0) : Peroxide.Sky.Walls(air)) - 273.15;
                s.RoomKJ = Math.Max(1.0, (gas + walls) / 1000.0);
            }
            s.RoomLoses = 0.0; s.RoomCoolingMore = 0.0;
            Coolant.Cooling cooling = Coolant.In(ship, room, seconds);
            s.RoomSet = RingModel.RoomStart;
            s.RoomCooling = cooling.Could; s.CoolerKW = cooling.Does; s.CoolerDraw = cooling.Draws;
            for (int i = 0; i < 2; i++) { s.Radiators[i] = cooling.Radiators > i || cooling.Radiators + cooling.Broken > i; s.LostRadiators[i] = i >= cooling.Radiators && i < cooling.Radiators + cooling.Broken; }
            Supply(co, u, seconds);
        }

        /// <summary>The lever a plotted course will have this far from now: from how fast its speed is changing there.</summary>
        private static double Planned(Ship ship, double ahead)
        {
            double t = StarSystem.fEpoch + ahead;
            ShipSitu a = ship.objSS.NavData.GetShipSituAtTime(t, false), b = ship.objSS.NavData.GetShipSituAtTime(t + 10.0, false);
            if (a == null || b == null) return 0.0;
            double x = b.vVelX - a.vVelX, y = b.vVelY - a.vVelY, pull = Math.Sqrt(x * x + y * y) / 10.0 * TorchDrive.MetresPerAU;       // m/s2
            return pull < 0.05 ? 0.0 : Math.Max(RingModel.Least, RingModel.LeverFor(pull * TorchDrive.DriveMass(ship) / 1e6));
        }

        // ---------------------------------------------------------------- the ship's supply

        private static readonly List<CondOwner> line = new List<CondOwner>();

        /// <summary>What is on the conduits at the ring's power input.</summary>
        private static List<CondOwner> Line(CondOwner co)
        {
            line.Clear();
            if (co.mapPoints == null || !co.mapPoints.ContainsKey("PowerSource")) return line;
            Vector2 at = co.GetPos("PowerSource");
            Tile tile = co.ship.GetTileAtWorldCoords1(at.x, at.y, true);
            if (tile != null && tile.aConnectedPowerCOs != null)
                foreach (Powered p in tile.aConnectedPowerCOs) if (p != null && p.CO != null && p.CO != co && !line.Contains(p.CO)) line.Add(p.CO);
            return line;
        }

        /// <summary>
        /// Takes what the ring uses in this stretch from the ship's supply. False when it could not all be had. It is taken past Ad Aspera's
        /// count of what equipment draws, which would put it into the room as heat: all of this ends in the salt, and warms the room from there.
        /// </summary>
        private static bool Fed(CondOwner co, Unit u, double seconds)
        {
            if (co.Pwr == null || co.Pwr.jsonPI == null || co.HasCond("IsDamaged")) return false;
            double need = Math.Max(RingModel.PanelKW, RingModel.Load(u.S)) * seconds / 3600.0;
            double missing = Math.Max(0.0, Gather(co.Pwr, need, Line(co)));
            u.Own += need - missing;
            return missing <= need * 1e-9;
        }

        /// <summary>The batteries as they stand, and what everything else on the supply draws: what has gone from it that the ring did not take, over a few seconds at a time.</summary>
        private static void Supply(CondOwner co, Unit u, double seconds)
        {
            double energy = 0.0, holds = 0.0;
            foreach (CondOwner c in Line(co))
                if (c.HasCond("IsPowerStorage")) { energy += c.GetCondAmount("StatPower"); if (c.Pwr != null) holds += c.Pwr.PowerStoredMax; }
            RingState s = u.S;
            s.Energy = energy; s.Capacity = holds;
            double held = energy + co.GetCondAmount("StatPower");
            if (double.IsNaN(u.Held)) { u.Held = held; u.Given = u.Own = u.Span = 0.0; }
            u.Span += seconds;
            if (u.Span >= 5.0)
            {
                u.Others = Math.Max(0.0, (u.Held + u.Given - u.Own - held) / u.Span * 3600.0);
                u.Held = held; u.Given = u.Own = u.Span = 0.0;
            }
            s.BusLoad = u.Others + RingModel.Load(s);
        }

        /// <summary>Lit, its generator puts 250 kW on the supply. The game shares it out among the batteries, and whatever else is on the line takes it from here.</summary>
        private static void Generate(CondOwner co, Unit u, double seconds)
        {
            double most = RingModel.GeneratorKW * Math.Max(2.0, 1.5 * (seconds + u.Ahead)) / 3600.0, had = co.GetCondAmount("StatPower");
            double now = Math.Min(Math.Max(had, most), had + RingModel.GeneratorKW * seconds / 3600.0);
            if (now > had) { co.AddCondAmount("StatPower", now - had); u.Given += now - had; }
        }

        // ---------------------------------------------------------------- lit, and out

        // What the game's own reactor keeps on itself while it burns, for the consoles, the autopilot and the crew's own checks. The figures that mean something only for pellets stand at their working values.
        private static readonly KeyValuePair<string, double>[] Burning =
        {
            new KeyValuePair<string, double>("IsReadyFusion", 1.0), new KeyValuePair<string, double>("IsTorchDrive", 1.0), new KeyValuePair<string, double>("IsReadyRecharge", 1.0),
            new KeyValuePair<string, double>("StatICCoreTemp", 0.725), new KeyValuePair<string, double>("StatICPressureA", 0.725), new KeyValuePair<string, double>("StatICPwrTotal", 0.5), new KeyValuePair<string, double>("StatICPellRate", 0.5),
        };

        private static void Burn(CondOwner co, Unit u, TorchDrive.Rec rec, double seconds)
        {
            Ship ship = co.ship;
            foreach (KeyValuePair<string, double> c in Burning) if (co.GetCondAmount(c.Key) != c.Value) co.SetCondAmount(c.Key, c.Value);
            co.ZeroCondAmount("IsOverrideOff");
            if (!u.WasLit && !ship.bFusionReactorRunning && !Ignited(u.Core)) CrewSim.UnlockAchievement("ACH_REACTOR");
            Ignited(u.Core) = true;
            bool enabled = Number(co, "knobRatio") == 1.0;
            if (rec != null)
            {
                bool thrusting = TorchDrive.OnCourse(ship) || enabled && u.S.Lever >= RingModel.Least;
                if (!ship.bFusionReactorRunning) { ship.bFusionReactorRunning = true; ship.bChangedStatus = true; }
                TorchDrive.RingTurn(u.Core, seconds, thrusting);
                if (rec.Thrust > 0.0 && ship.objSS != null && ship.objSS.bOrbitLocked) ship.UnlockFromOrbit();
            }
            co.SetCondAmount("StatICThrustThrottle", enabled ? Number(co, "slidCycle") : 0.0);
            Generate(co, u, seconds);
        }

        private static void Out(CondOwner co, Unit u)
        {
            Ship ship = co.ship;
            foreach (KeyValuePair<string, double> c in Burning) co.ZeroCondAmount(c.Key);
            foreach (string c in new[] { "StatICThrustThrottle", "StatICDRate", "StatICHe3Rate", "StatPower" }) co.ZeroCondAmount(c);
            Ignited(u.Core) = false;
            Put(co, "slidCycle", "0"); Put(co, "knobRatio", "0");
            u.S.Lever = 0.0;
            if (ship.bFusionReactorRunning) ship.bChangedStatus = true;
            ship.bFusionReactorRunning = false;
            ship.SetThrust(0.0);
        }

        /// <summary>What losing the field broke, put on the parts themselves.</summary>
        private static void Hurt(CondOwner co, Unit u)
        {
            double[] hit = u.S.Hit;
            if (hit[0] <= 0.0 && hit[1] <= 0.0 && hit[2] <= 0.0) return;
            RingCollapse why = u.S.Collapse;
            double ring = hit[0], banks = hit[1], meter = hit[2];
            hit[0] = hit[1] = hit[2] = 0.0;
            Plugin.Log.LogInfo("Ring reactor: the field was lost (" + why + "). Coils " + ring + "%, field banks " + banks + "%, metering block " + meter + "%.");
            Hurt(u.Banks[0], banks); Hurt(u.Banks[1], banks); Hurt(u.Meter, meter);
            Hurt(co, ring);
        }
        private static void Hurt(CondOwner part, double share)
        {
            if (Broken(part) || !(share > 0.0)) return;
            part.AddCondAmount("StatDamage", part.GetCondAmount("StatDamageMax") * share / 100.0);
            if (part.Item != null) part.Item.VisualizeOverlays();
        }

        /// <summary>A ship made a wreck has its reactor put out by the game. The ring in it is simply cold: nothing collapses.</summary>
        [HarmonyPatch(typeof(FusionIC), "SetDerelict")]
        internal static class Wrecked
        {
            private static bool Prefix(FusionIC __instance)
            {
                CondOwner co = __instance.COSelf;
                if (!TorchFit.OnRing(co)) return true;
                try
                {
                    Forget(co);
                    Unit u = Of(co);
                    if (u != null && co.ship != null) { u.Core = __instance; Out(co, u); }
                }
                catch (Exception e) { Report.Once("A wreck's ring reactor could not be put out", e); }
                return false;
            }
        }

        // ---------------------------------------------------------------- the lamps on the parts

        private static void Lamps(CondOwner co, Unit u)
        {
            RingState s = u.S;
            bool can = s.Bus;           // a lamp that tells of a fault needs power
            Rail.Lamp(co, s.Bus && (s.Tripped || RingModel.Alarm(s)) ? 'f' : s.Field > 0.0 ? 'n' : '.', RingFigures.Whole);
            for (int i = 0; i < 2; i++)
            {
                Rail.Lamp(u.Pumps[i], can && s.LostPumps[i] ? 'f' : s.Pumps[i] ? 'n' : '.', RingFigures.Pump);
                Rail.Lamp(u.Banks[i], can && Broken(u.Banks[i]) ? 'f' : s.Building ? 'n' : '.', RingFigures.Bank);
            }
            Rail.Lamp(u.Meter, can && s.Damage[2] >= 100.0 ? 'f' : s.Fuel ? 'n' : '.', RingFigures.Meter);
        }

        // ---------------------------------------------------------------- the overheat alarm

        private const string Sound = "ShipRadAlarm", Title = "Reactor overheat";
        private static readonly List<CondOwner> Ringing = new List<CondOwner>();

        private static bool Mine(Ship ship) { return CrewSim.coPlayer != null && CrewSim.system != null && CrewSim.system.GetShipOwner(ship.strRegID) == CrewSim.coPlayer.strID; }

        /// <summary>
        /// As the game's own proximity alarm: a line in the alarm list, a sound heard everywhere, and time back to normal once, when it starts.
        /// It clears itself when what set it off has passed.
        /// </summary>
        private static void Warn(CondOwner co, Unit u)
        {
            bool now = RingModel.Alarm(u.S) && Mine(co.ship);
            if (now)
            {
                if (!u.Alarm)
                {
                    co.SetCondAmount(AlarmMark, 1.0);
                    if (!Ringing.Contains(co)) Ringing.Add(co);
                    AudioManager.am.PlayAudioEmitter(Sound, true);
                    BeatManager.ResetTensionTimer();
                    if (Time.timeScale > 1f) CrewSim.ResetTimeScale();
                }
                if (!u.Alarm || Time.realtimeSinceStartup > u.RemindedAt + 1f)       // the list drops one it has already, and one the player has waved away for half a minute
                {
                    u.RemindedAt = Time.realtimeSinceStartup;
                    MonoSingleton<ObjectiveTracker>.Instance.AddObjective(new AlarmObjective(AlarmType.nav_proximity, co, Title, Quiet, co.ship.strRegID, Why(u.S)));
                }
            }
            else if (u.Alarm || co.HasCond(AlarmMark))
            {
                co.ZeroCondAmount(AlarmMark);
                MonoSingleton<ObjectiveTracker>.Instance.CheckObjective(co.strID);
                Ringing.Remove(co);
                if (Ringing.Count == 0) AudioManager.am.StopAudioEmitter(Sound);
            }
            u.Alarm = now;
        }

        /// <summary>What is too hot, for the alarm's own line. It names what the crew can act on.</summary>
        internal static string Why(RingState s)
        {
            if (s.Field > 0.0 && RingModel.MinutesLeft(s) >= 0.0) return "The ring's coils are warming. If they get too warm the field is lost, and the coils are damaged.";
            if (s.Room >= RingModel.RoomWarn) return "The reactor room is too hot. Cool the room, or ease the reactor.";
            return "The salt in the ring's cradle is too hot. Cool the room, or ease the reactor.";
        }

        /// <summary>Every frame: a ring that is gone, with its ship or by itself, stops sounding.</summary>
        internal static void Tick()
        {
            if (Ringing.Count == 0) return;
            Ringing.RemoveAll(co => co == null || co.bDestroyed || co.ship == null || !co.HasCond(AlarmMark));
            if (Ringing.Count == 0 && AudioManager.am != null) AudioManager.am.StopAudioEmitter(Sound);
        }

        /// <summary>The alarm on this ship's ring is on.</summary>
        internal static bool Alarmed(Ship ship) { Unit u = ship == null ? null : Of(ship.Reactor); return u != null && RingModel.Alarm(u.S); }
    }
}
