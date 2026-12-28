using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Ostranauts.ShipGUIs.Utilities;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// First playable slice of the new fusion drive, for the player's own ships only. Every other ship
    /// keeps the game's drive untouched.
    ///
    /// What changes: fuel has weight; thrust comes from the reactor's fitted lasers and feeders; a burn
    /// costs what the rocket equation says, by hand or on a plotted course; and the course account can
    /// only take fuel out of the tanks, never put it back. With the torch safety off the throttle runs past
    /// rated output to the mechanical limit, at a rising cost in fuel and heat. The game's own course planner, controls and
    /// panels are kept: its "seconds remaining" now means seconds at rated output.
    /// </summary>
    internal static class TorchDrive
    {
        internal const double MetresPerAU = 149597870700.0;
        internal const double AccelToGame = 6.6845869117759804E-12;   // m/s2 to the game's AU/s2
        private const string RouteKey = "aaTorchRoute";
        internal const string SafetyKey = "aaTorchSafetyOff";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        internal static readonly TorchConfig Cfg = new TorchConfig();     // its own copy: the thrust figure is the player's setting

        private static readonly TorchConfig RingCfg = Cfg.OnRing();
        /// <summary>The tunable numbers for this ship's reactor: a ring burns another second fuel, in another share.</summary>
        internal static TorchConfig CfgOf(Rec rec) { return rec != null && rec.Plant.OnRing ? RingCfg : Cfg; }

        internal sealed class Rec
        {
            public bool Ours;
            public float CheckedAt = -999f, FuelAt = -999f;
            public double He, D2O;                 // kg aboard, as last counted. D2O is the second fuel: heavy water, or a ring's liquid deuterium
            public double Rated, HeRate;           // N, kg/s for the reactor as fitted and worn
            public double MassRate;                // kg/s leaving the ship at rated output
            public TorchHardware Hw;
            public double Health = 1.0;            // wear on lasers and feeders, as the game has it
            public bool SafetyOff;                 // the nav console's torch safety, as last set
            public bool InFusion;
            public double Thrust;                  // N the reactor's own routine set this tick
            public readonly List<CondOwner> TankCos = new List<CondOwner>();
            public readonly List<double> TankWas = new List<double>();
            public WeakReference Route;
            public double Ledger = double.NaN;
            public double RemainWas;
            // The engineer's settings, kept on the reactor: the most output allowed, the heat load allowed, and whether spare laser energy drives the late pulse.
            public double MaxOutput = 1.4, HeatLimit = 1.0;
            public bool Assist = true;
            public double CapHand = -1.0, CapPlot = -1.0;       // output ceilings worked out from those, flying by hand and on a plot
            public double RateEpoch = -1.0, RateHe, RateD;      // tanks at the last rate reading
            public double HeNow, DNow;                          // kg/s really leaving the tanks, measured over game time
            public int Split;                      // where helium tanks start in TankCos
            public string Second = "StatLiqD2O";   // what the tanks before those are counted by
            // The plant of design R19: what is switched in, the rate the lever stands at, and what it is really running at this tick.
            public PlantFit Plant;
            public TorchFit.Reading Reading;
            public TorchRate Selected, Running;
            public double RunThrust, RunHe, RunLoad;            // N, kg/s of helium-3, share of the cooling in use
            public double Lever;                                // where the game's control stood, 0 to 1
            public double Eased;                                // N: the thrust as last set, kept from turn to turn for the ease to work from
            public double CoreBefore = double.NaN;              // the same, before the reactor's routine ran at all this tick
            public bool Fused;                                  // the reactor fused this tick
            public double CoreWas = double.NaN;                 // the game's core temperature before its own routine ran
        }

        internal static readonly PlantConfig PlantCfg = new PlantConfig();

        /// <summary>The ship flies on the fixed-rate plant of design R19, not the continuous drive it replaced.</summary>
        internal static bool FixedRates { get { try { return Plugin.TorchRates.Value; } catch (Exception) { return true; } } }

        /// <summary>
        /// The four positions, read off the game's one sliding control: closed is STANDBY, and QUARTER, HALF and
        /// FULL stand at a quarter, a half and the whole of its travel. Anywhere else counts as the nearest.
        /// </summary>
        internal static TorchRate RateFor(double amount, PlantFit plant)
        {
            if (plant.OnRing) return TorchPlant.RingRate(RingModel.FromSlide(amount));        // anywhere from its lowest setting to the end
            if (plant.OnRail) return amount >= 0.5 ? TorchRate.Full : TorchRate.Standby;      // two stops: STANDBY, and ON at the top
            if (!(amount >= 0.125)) return TorchRate.Standby;
            return amount < 0.375 ? TorchRate.Quarter : (amount < 0.75 ? TorchRate.Half : TorchRate.Full);
        }

        /// <summary>Where the lever rests for a rate: at that share of its travel, a quarter, a half, all of it. Those fall on the control's own engraved marks.</summary>
        internal static double LeverAt(TorchRate rate) { return (int)rate >= 100 ? RingModel.ToSlide(TorchPlant.RingLever(rate)) : rate == TorchRate.Full ? 1.0 : (rate == TorchRate.Half ? 0.5 : (rate == TorchRate.Quarter ? 0.25 : 0.0)); }

        internal const double CoreReady = 0.70;       // the game's core temperature from which the plant will burn; its pumps hold it at 0.725

        internal static string RateName(TorchRate rate, bool rail = false)
        {
            if (rail && rate == TorchRate.Full) return "ON";
            if ((int)rate >= 100) return TorchPlant.RingLever(rate).ToString("0.0#", Inv);
            switch (rate) { case TorchRate.Quarter: return "QUARTER"; case TorchRate.Half: return "HALF"; case TorchRate.Full: return "FULL"; default: return "STANDBY"; }
        }

        internal const string ModelKey = "aaDriveModel";       // on the reactor: which drive model this ship last flew under

        /// <summary>
        /// Ends a torch course as the pilot's own disengage does. A course is a list of accelerations worked out
        /// for one drive model; under another the plant cannot fly it, so it is not left running.
        /// </summary>
        internal static void AbortCourse(Ship ship)
        {
            if (ship == null || ship.objSS == null || !ship.objSS.HasNavData()) return;
            ship.ClearShipTarget();
            ship.objSS.ResetNavData();
            ship.objSS.vAccIn.Set(0f, 0f);
            try
            {
                var pilot = AIShipManager.GetAIShipByRegID(ship.strRegID);
                if (pilot != null && pilot.ActiveCommandName == "FlyToAutoPilot")
                {
                    AIShipManager.UnregisterShip(ship);
                    ship.LogAdd(DataHandler.GetString("NAV_LOG_AP_DISABLED"), StarSystem.fEpoch, bShowEpoch: true);
                }
            }
            catch (Exception e) { Report.Once("Torch course ended, but the autopilot could not be told", e); }
            Plugin.Log.LogInfo("Torch course ended: the drive model changed under it. Plot it again.");
        }

        /// <summary>Notes which model the ship flies under, and ends any course left over from the other one.</summary>
        private static void ModelCheck(Ship ship, CondOwner reactor)
        {
            if (reactor == null || reactor.mapGUIPropMaps == null) return;
            string now = FixedRates ? "R19" : "continuous", was;
            Dictionary<string, string> map;
            if (!reactor.mapGUIPropMaps.TryGetValue(TorchPanel.Key, out map) || map == null) reactor.mapGUIPropMaps[TorchPanel.Key] = map = new Dictionary<string, string>();
            if (map.TryGetValue(ModelKey, out was) && was == now) return;
            map[ModelKey] = now;
            if (was == null && !FixedRates) return;       // a ship that has only ever flown the old drive
            AbortCourse(ship);
        }

        /// <summary>Switches a fitted feeder or laser head in or out. Only at STANDBY: the plant will not re-order its firing under load.</summary>
        internal static bool Isolate(Ship ship, Rec rec, CondOwner part, bool switchedIn)
        {
            CondOwner reactor = ship != null ? ship.Reactor : null;
            if (reactor == null || rec == null || part == null || reactor.mapGUIPropMaps == null) return false;
            if (rec.Selected != TorchRate.Standby || rec.Thrust > 0.0 || OnCourse(ship)) return false;
            Dictionary<string, string> map;
            if (!reactor.mapGUIPropMaps.TryGetValue(TorchPanel.Key, out map) || map == null) reactor.mapGUIPropMaps[TorchPanel.Key] = map = new Dictionary<string, string>();
            HashSet<string> off = TorchFit.SwitchedOut(reactor);
            if (switchedIn) off.Remove(part.strID); else off.Add(part.strID);
            map[TorchFit.SwitchedOutKey] = string.Join(",", new List<string>(off).ToArray());
            Fit(ship, rec);
            return true;
        }

        /// <summary>The acceleration the plant may reach with the safety off: the top position on the course limiter.</summary>
        internal static double CrewGees { get { return Math.Max(0.1, TorchLimiter.TopG); } }

        /// <summary>What the plant runs at for a lever position on this ship, now: stepped down for the safety or the ceiling as its mass requires.</summary>
        internal static PlantOutput PlantAt(Ship ship, Rec rec, TorchRate selected, out TorchRate running)
        {
            running = TorchPlant.Allowed(rec.Plant, selected, DriveMass(ship), CrewGees, !rec.SafetyOff, PlantCfg);
            return TorchPlant.Evaluate(rec.Plant, running, PlantCfg);
        }

        private sealed class RouteInfo { public double HeRate; public bool Billed; public CoursePeak Peak; }

        private static readonly Dictionary<Ship, Rec> Recs = new Dictionary<Ship, Rec>();
        private static readonly ConditionalWeakTable<NavData, RouteInfo> Planned = new ConditionalWeakTable<NavData, RouteInfo>();
        private static readonly HashSet<string> Owned = new HashSet<string>();
        private static float _ownedAt = -999f;
        private static MethodInfo _shipUs;
        private static AccessTools.FieldRef<FusionIC, double> _reactantD, _reactantHe3;
        private static AccessTools.FieldRef<FusionIC, int> _lasers, _feeders, _pumps;
        private static bool _on;

        // The game's test branch weighs fuel itself, counts docked ships in acceleration, and has renamed
        // its thrust routines. Each is looked for by what the game has, not by its version number, so the
        // same build flies on either.
        private static Func<Ship, double> _massDocked;          // Ship.MassWithDockedShips, where the game has it
        private static Action<Ship, double> _addFluidMass;      // Ship.AddFluidMass, where the game keeps a running fuel weight
        private static FieldInfo _noGasMass;                    // CrewSim.DoNotAddGasMass: set for saves from before the game weighed fuel

        /// <summary>True when the game itself is adding fuel weight to this save's ships, so we must not add it again.</summary>
        internal static bool GameWeighsFuel
        {
            get
            {
                if (_addFluidMass == null || _noGasMass == null) return false;
                try { return !(bool)_noGasMass.GetValue(null); }
                catch (Exception) { return false; }
            }
        }

        /// <summary>The mass the drive has to push: the ship, and whatever is docked to it where the game counts that.</summary>
        internal static double DriveMass(Ship ship)
        {
            return _massDocked != null ? _massDocked(ship) : ship.Mass;
        }

        /// <summary>Tells the game's own fuel-weight tally that we changed what is in the tanks.</summary>
        internal static void FuelChanged(Ship ship, double deltaKg)
        {
            if (_addFluidMass == null || ship == null || deltaKg == 0.0 || double.IsNaN(deltaKg)) return;
            try { _addFluidMass(ship, deltaKg); }
            catch (Exception e) { Report.Once("Fuel weight could not be passed to the game", e); }
        }

        internal static void Install(Harmony h)
        {
            try
            {
                MethodInfo addFluid = AccessTools.Method(typeof(Ship), "AddFluidMass");        // for the peroxide aboard too, whichever torch flies the ship
                if (addFluid != null) _addFluidMass = (Action<Ship, double>)Delegate.CreateDelegate(typeof(Action<Ship, double>), addFluid);
                if (!Plugin.NewTorch.Value) return;
                _reactantD = AccessTools.FieldRefAccess<FusionIC, double>("fReactantD");
                _reactantHe3 = AccessTools.FieldRefAccess<FusionIC, double>("fReactantHe3");
                _lasers = AccessTools.FieldRefAccess<FusionIC, int>("nLasers");
                _feeders = AccessTools.FieldRefAccess<FusionIC, int>("nPellets");
                _pumps = AccessTools.FieldRefAccess<FusionIC, int>("nCryos");
                Type path = AccessTools.TypeByName("Ostranauts.Ships.Commands.FlyToPath");
                Type baseCommand = AccessTools.TypeByName("Ostranauts.Ships.Commands.BaseCommand");
                _shipUs = baseCommand == null ? null : AccessTools.PropertyGetter(baseCommand, "ShipUs");

                // All or nothing: a ship flying half on each drive's fuel account is worse than either.
                MethodInfo mass = AccessTools.PropertyGetter(typeof(Ship), "Mass");
                MethodInfo maxThrust = AccessTools.Method(typeof(Ship), "GetMaxTorchThrust") ?? AccessTools.Method(typeof(Ship), "GetMaxTorchAccel");
                MethodInfo thrustForce = AccessTools.Method(typeof(Ship), "GetTorchThrustForce");
                MethodInfo massDocked = AccessTools.PropertyGetter(typeof(Ship), "MassWithDockedShips");
                if (massDocked != null) _massDocked = (Func<Ship, double>)Delegate.CreateDelegate(typeof(Func<Ship, double>), massDocked);
                _noGasMass = AccessTools.Field(typeof(CrewSim), "DoNotAddGasMass");
                MethodInfo setThrust = AccessTools.Method(typeof(Ship), "SetThrust");
                MethodInfo remaining = AccessTools.Method(typeof(Ship), "DeltaVRemainingFusion");
                MethodInfo fusion = AccessTools.Method(typeof(FusionIC), "Fusion");
                MethodInfo setReactants = AccessTools.Method(typeof(FusionIC), "SetReactants");
                MethodInfo plan = path == null ? null : AccessTools.Method(path, "PlanTrip4");
                if (mass == null || maxThrust == null || setThrust == null || remaining == null || fusion == null || setReactants == null || plan == null || _shipUs == null)
                {
                    Plugin.Log.LogError("New fusion drive not fitted: the game has changed under it. Ships fly on the game's own drive.");
                    return;
                }
                h.Patch(mass, null, Post("MassPost"));
                h.Patch(maxThrust, Pre("MaxThrustPre"));
                if (thrustForce != null) h.Patch(thrustForce, Pre("ThrustForcePre"));
                h.Patch(setThrust, Pre("SetThrustPre"));
                MethodInfo limiter = AccessTools.Method(typeof(Ostranauts.ShipGUIs.NavStation.NavModTorchDrive), "GetLimiterSafetyMax");
                if (limiter != null) h.Patch(limiter, Pre("LimiterSafetyPre"));
                h.Patch(remaining, null, Post("RemainingPost"));
                h.Patch(fusion, Pre("FusionPre"), Post("FusionPost"));
                MethodInfo nwz = AccessTools.Method(typeof(FusionIC), "CheckNWZ");
                if (nwz != null) h.Patch(nwz, Pre("NoWakePre"), Post("NoWakePost"));
                MethodInfo run = AccessTools.Method(typeof(FusionIC), "Run");
                if (run != null) h.Patch(run, Pre("RunPre"), Post("RunPost"));
                h.Patch(setReactants, Pre("SetReactantsPre"));
                h.Patch(plan, null, Post("PlanPost"));
                Type torchPanel = AccessTools.TypeByName("Ostranauts.ShipGUIs.NavStation.NavModTorchDrive");
                MethodInfo safety = torchPanel == null ? null : AccessTools.Method(torchPanel, "ToggleTorchSafety");
                if (safety != null) h.Patch(safety, null, Post("SafetyTogglePost"));
                else Plugin.Log.LogWarning("The torch safety switch could not be read; the drive stays held to rated output.");
                try
                {
                    Type plotGui = typeof(Ostranauts.ShipGUIs.NavStation.NavModCoursePlot);
                    MethodInfo plotUI = AccessTools.DeclaredMethod(plotGui, "UpdateUI");
                    _crsAcc = AccessTools.FieldRefAccess<Ostranauts.ShipGUIs.NavStation.NavModCoursePlot, TMPro.TMP_Text>("txtCrsAcc");
                    _coSelf = AccessTools.FieldRefAccess<Ostranauts.ShipGUIs.NavStation.NavModBase, CondOwner>("COSelf");
                    if (plotUI != null) h.Patch(plotUI, null, Post("CoursePlotUIPost"));
                    else Plugin.Log.LogWarning("The course plot's acceleration figure could not be fitted; it reads the drive at the ship's present mass.");
                }
                catch (Exception e) { Plugin.Log.LogWarning("The course plot's acceleration figure could not be fitted: " + e.Message); }
                MethodInfo sub = AccessTools.Method(path, "PlanTrip4Sub");
                if (sub != null) h.Patch(sub, new HarmonyMethod(typeof(TorchPlotter).GetMethod("PlanSubPre", BindingFlags.Static | BindingFlags.NonPublic)));
                else Plugin.Log.LogWarning("Courses could not be re-plotted for the new drive; they hold one acceleration throughout.");
                TorchLimiter.Install(h);
                _on = true;
                Plugin.Log.LogInfo("New fusion drive fitted to the player's ships" + (addFluid != null ? " (this game version weighs fuel itself)." : "."));
            }
            catch (Exception e)
            {
                _on = false;
                Plugin.Log.LogError("New fusion drive could not be fitted cleanly: " + e);
            }
        }

        private static HarmonyMethod Pre(string name) { return new HarmonyMethod(typeof(TorchDrive).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)); }
        private static HarmonyMethod Post(string name) { return Pre(name); }

        // ---------------------------------------------------------------- which ships, and what they carry

        private static bool IsOurs(Ship ship)
        {
            try
            {
                if (ship.bDestroyed || ship.LoadState < Ship.Loaded.Edit || ship.Reactor == null) return false;
                if (CrewSim.system == null || CrewSim.coPlayer == null) return false;
                float now = Time.realtimeSinceStartup;
                if (now - _ownedAt > 2f)
                {
                    _ownedAt = now;
                    Owned.Clear();
                    foreach (string reg in CrewSim.system.GetShipsForOwner(CrewSim.coPlayer.strID)) Owned.Add(reg);
                }
                return ship.strRegID != null && Owned.Contains(ship.strRegID);
            }
            catch (Exception) { return false; }
        }

        /// <summary>The record for one of the player's reactor ships, or null for any other ship. Cheap: called whenever the game asks a ship's mass.</summary>
        internal static Rec ForShip(Ship ship) { return For(ship); }

        internal static Ship ShipOf(object command)
        {
            try { return _shipUs == null || command == null ? null : _shipUs.Invoke(command, null) as Ship; }
            catch (Exception) { return null; }
        }

        private static Rec For(Ship ship)
        {
            if (!_on || ship == null || !TorchSwitch.On) return null;
            try { return Find(ship); }
            catch (Exception) { return null; }      // asked from off the main thread, or mid-load: treat as not ours this once
        }

        /// <summary>Drops what is remembered of every ship, so each is read afresh. For when the save changes drive.</summary>
        internal static void Forget() { Recs.Clear(); _ownedAt = -999f; }

        private static Rec Find(Ship ship)
        {
            Rec rec;
            float now = Time.realtimeSinceStartup;
            if (!Recs.TryGetValue(ship, out rec))
            {
                if (Recs.Count > 300) Recs.Clear();
                rec = new Rec();
                Recs[ship] = rec;
            }
            if (now - rec.CheckedAt > 2f)
            {
                rec.CheckedAt = now;
                bool ours = IsOurs(ship);
                if (ours && !rec.Ours) { rec.FuelAt = -999f; Fit(ship, rec); }
                rec.Ours = ours;
            }
            if (!rec.Ours) return null;
            if (now - rec.FuelAt > 1f) Count(ship, rec);
            return rec;
        }

        private static FusionIC Core(Ship ship)
        {
            CondOwner reactor = ship.Reactor;
            return reactor == null ? null : reactor.GetComponent<FusionIC>();
        }

        /// <summary>Counts the fuel aboard and remembers each tank, in the game's own order.</summary>
        internal static void Count(Ship ship, Rec rec)
        {
            rec.FuelAt = Time.realtimeSinceStartup;
            try
            {
                FusionIC fic = Core(ship);
                if (fic == null || CrewSim.objInstance == null) return;
                double he = 0.0, d = 0.0;
                string second;
                List<CondOwner> a = SecondTanks(ship, fic, out second);
                List<CondOwner> b = CrewSim.objInstance.coDicts.GetTriggeredCOListByType(fic.CTReactantB, "ItmCanisterLHe02");
                if (a != null) foreach (CondOwner co in a) if (co != null && co.ship == ship) d += co.GetCondAmount(second);
                if (b != null) foreach (CondOwner co in b) if (co != null && co.ship == ship) he += co.GetCondAmount("StatSolidHe3");
                rec.He = he; rec.D2O = d;
            }
            catch (Exception e) { Report.Once("Torch fuel count failed", e); }
        }

        /// <summary>The torch safety as it is set on the reactor, whichever panel set it.</summary>
        internal static bool SafetyIsOff(CondOwner reactor) { return reactor.GetGPMInfo("Panel A", SafetyKey) == "1"; }

        /// <summary>The fuel this ship's tanks hold when full, kg, both sorts together: by the densities the game's fuel station fills them to.</summary>
        internal static double TankRoom(Ship ship)
        {
            double kg = 0.0;
            FusionIC fic = Core(ship);
            if (fic == null || CrewSim.objInstance == null) return kg;
            string second;
            List<CondOwner> a = SecondTanks(ship, fic, out second), b = CrewSim.objInstance.coDicts.GetTriggeredCOListByType(fic.CTReactantB, "ItmCanisterLHe02");
            if (a != null) foreach (CondOwner co in a) if (co != null && co.ship == ship) kg += second == Deuterium.Stored ? Deuterium.TankKg : co.GetCondAmount("StatVolume") * 1107.0;
            if (b != null) foreach (CondOwner co in b) if (co != null && co.ship == ship) kg += co.GetCondAmount("StatVolume") * 129.11;
            return kg;
        }

        /// <summary>Reads the reactor as fitted: working lasers, feeders and pumps, scaled by their wear as the game has it.</summary>
        private static void Fit(Ship ship, Rec rec)
        {
            try
            {
                FusionIC fic = Core(ship);
                CondOwner reactor = ship.Reactor;
                if (fic == null || reactor == null) return;
                int lasers = _lasers(fic), feeders = _feeders(fic);
                rec.Plant.OnRail = TorchFit.OnRail(reactor);
                rec.Plant.OnRing = TorchFit.OnRing(reactor);
                if (!rec.Plant.OnRail && !rec.Plant.OnRing && (lasers <= 0 || feeders <= 0)) return;      // not counted yet this tick, or shut down: keep the last reading
                Cfg.RatedThrustPerFeeder = Math.Max(1.0, Plugin.TorchThrust.Value * 1000000.0);
                rec.MaxOutput = Setting(reactor, MaxOutputKey, Cfg.MechanicalX, 0.1, Cfg.MechanicalX);
                rec.HeatLimit = 1.0;         // a plotted burn is held to what the cooling sustains, and that is not the engineer's to change
                rec.Assist = Setting(reactor, AssistKey, 1.0, 0.0, 1.0) >= 0.5;
                TorchHardware hw = TorchHardware.From(lasers, 99, feeders, 99, _pumps(fic), rec.Assist, Cfg);
                double theory = reactor.GetCondAmount("StatICPellMaxTheory"), real = reactor.GetCondAmount("StatICPellMax");
                double health = theory > 0.0 ? Math.Max(0.0, Math.Min(1.0, real / theory)) : 1.0;
                if (FixedRates)
                {
                    // The plant reads the parts themselves, ratings and wear and what is switched out. FULL is the standing reference the fuel gauges count in.
                    rec.Reading = TorchFit.Read(fic, reactor);
                    rec.Plant = rec.Reading.Fit;
                    hw = hw.OnPlant(rec.Plant, TorchRate.Full, PlantCfg);
                    health = 1.0;
                }
                rec.Health = health;
                rec.SafetyOff = SafetyIsOff(reactor);
                rec.Rated = TorchModel.RatedThrust(hw, Cfg) * health;
                rec.HeRate = TorchLedger.He3Rate(hw, CfgOf(rec)) * health;
                rec.MassRate = TorchModel.MassRate(hw, Cfg) * health;
                rec.Hw = hw;
                double top = Math.Min(rec.SafetyOff ? Cfg.MechanicalX : Cfg.RatedX, rec.MaxOutput);
                // The safety is the protection. Engaged, the drive is held to rated output and to what its cooling carries.
                // Off, nothing holds it back by hand: push past the cooling and the core pays for it.
                // (With no pump running at all there is nothing to measure against, and it is not held.)
                rec.CapHand = rec.SafetyOff || !(hw.Pumps > 0.0) ? top : TorchLedger.OutputForHeat(hw, top, 1.0, Cfg);
                rec.CapPlot = TorchLedger.OutputForHeat(hw, top, Math.Min(rec.HeatLimit, 1.0), Cfg);
            }
            catch (Exception e) { Report.Once("Torch fitting read failed", e); }
        }

        /// <summary>The tanks of the reactor's second fuel, and the condition it is counted by: liquid deuterium for a ring, heavy water for any other.</summary>
        internal static List<CondOwner> SecondTanks(Ship ship, FusionIC fic, out string counted)
        {
            if (!TorchFit.OnRing(ship.Reactor)) { counted = "StatLiqD2O"; return D2OTanks(fic.CTReactantA); }
            counted = Deuterium.Stored;
            return Deuterium.Tanks(ship);
        }

        /// <summary>The heavy-water tanks, in the game's own order: the long tank, then the short one 1.1.0.7 added (none before it).</summary>
        internal static List<CondOwner> D2OTanks(CondTrigger ct)
        {
            List<CondOwner> a = CrewSim.objInstance.coDicts.GetTriggeredCOListByType(ct, "ItmCanisterLH02");
            List<CondOwner> b = CrewSim.objInstance.coDicts.GetTriggeredCOListByType(ct, "ItmCanisterLH03");
            if (a == null) return b;
            if (b != null) a.AddRange(b);
            return a;
        }

        /// <summary>Takes fuel out of the tanks, first tank first. Returns what could not be found.</summary>
        private static double Draw(Ship ship, bool helium, double amount)
        {
            if (!(amount > 0.0)) return 0.0;
            FusionIC fic = Core(ship);
            if (fic == null || CrewSim.objInstance == null) return amount;
            string cond = "StatSolidHe3";
            List<CondOwner> tanks = helium
                ? CrewSim.objInstance.coDicts.GetTriggeredCOListByType(fic.CTReactantB, "ItmCanisterLHe02")
                : SecondTanks(ship, fic, out cond);
            if (tanks == null) return amount;
            foreach (CondOwner co in tanks)
            {
                if (co == null || co.ship != ship) continue;
                double has = co.GetCondAmount(cond);
                if (has <= 0.0) continue;
                if (has >= amount) { co.AddCondAmount(cond, -amount); return 0.0; }
                co.ZeroCondAmount(cond);
                amount -= has;
            }
            return amount;
        }

        /// <summary>Recounts the tanks after we have changed them. "before" is what they held just before we did, so the game's own tally can be told the difference.</summary>
        private static void Publish(Ship ship, Rec rec, double before)
        {
            Count(ship, rec);
            Rates(rec);
            FuelChanged(ship, rec.He + rec.D2O - before);
            FusionIC fic = Core(ship);
            if (fic != null) { _reactantD(fic) = rec.D2O; _reactantHe3(fic) = rec.He; }
            // Until the reactor's fittings have been read (the first moments after loading) there is no rate to
            // divide by. Leave the game's figure standing: a zero here makes the autopilot drop its course.
            if (rec.HeRate > 0.0) ship.fShallowFusionRemain = TorchLedger.RatedSeconds(rec.He, rec.D2O, rec.HeRate, CfgOf(rec));
        }

        // ---------------------------------------------------------------- courses: ours, or one the game plotted before

        private static string Signature(NavData route, double heRate)
        {
            List<NavDataPoint> p = route.GetNavDataPoints();
            if (p == null || p.Count < 2) return null;
            return p.Count.ToString(Inv) + "_" + p[0].ArrivalTime.ToString("R", Inv) + "_" + p[p.Count - 1].ArrivalTime.ToString("R", Inv) + "_" + heRate.ToString("R", Inv);
        }

        /// <summary>True when this course was billed by the new drive, in this session or before a reload. Gives the helium rate its account was written in.</summary>
        private static bool OurRoute(Ship ship, NavData route, out double heRate)
        {
            heRate = 0.0;
            if (route == null) return false;
            RouteInfo info;
            if (Planned.TryGetValue(route, out info)) { heRate = info.HeRate; return true; }
            try
            {
                string kept = ship.GetReactorGPMValue(RouteKey);
                List<NavDataPoint> p = route.GetNavDataPoints();
                if (string.IsNullOrEmpty(kept) || p == null || p.Count < 2) return false;
                string[] part = kept.Split('_');
                if (part.Length != 4) return false;
                int count = int.Parse(part[0], Inv);
                double first = double.Parse(part[1], Inv), last = double.Parse(part[2], Inv), rate = double.Parse(part[3], Inv);
                if (count != p.Count || Math.Abs(first - p[0].ArrivalTime) > 1.0 || Math.Abs(last - p[p.Count - 1].ArrivalTime) > 1.0 || !(rate > 0.0)) return false;
                info = new RouteInfo { HeRate = rate };
                Planned.Add(route, info);
                heRate = rate;
                return true;
            }
            catch (Exception) { return false; }
        }

        // ---------------------------------------------------------------- hooks

        private static void MassPost(Ship __instance, ref double __result)
        {
            Rec rec = For(__instance);
            if (rec != null && !GameWeighsFuel) __result += rec.He + rec.D2O;
        }

        /// <summary>Most output the drive may give: rated with the torch safety on, the mechanical limit with it off.</summary>
        internal static double OutputCap(Rec rec) { return rec.CapHand >= 0.0 ? rec.CapHand : (rec.SafetyOff ? Cfg.MechanicalX : Cfg.RatedX); }

        /// <summary>A plotted burn never asks for more heat than the cooling carries, whatever the heat limit is set to.</summary>
        internal static double OutputCapPlot(Rec rec) { return rec.CapPlot >= 0.0 ? rec.CapPlot : OutputCap(rec); }

        internal const string MaxOutputKey = "aaMaxOutput", HeatLimitKey = "aaHeatLimit", AssistKey = "aaAssist";

        /// <summary>One of the engineer's settings, read from the reactor's second screen. Missing or unreadable gives the default.</summary>
        internal static double Setting(CondOwner reactor, string key, double fallback, double min, double max)
        {
            try
            {
                Dictionary<string, string> map;
                string text;
                double value;
                if (reactor == null || reactor.mapGUIPropMaps == null || !reactor.mapGUIPropMaps.TryGetValue(TorchPanel.Key, out map) || map == null) return fallback;
                if (!map.TryGetValue(key, out text) || string.IsNullOrEmpty(text)) return fallback;
                if (!double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value) || double.IsNaN(value)) return fallback;
                return Math.Max(min, Math.Min(max, value));
            }
            catch (Exception) { return fallback; }
        }

        /// <summary>Output as a fraction of rated right now: what the reactor's own routine set, or on a course what the plan is flying.</summary>
        internal static double LiveOutput(Ship ship, Rec rec)
        {
            if (ship == null || rec == null || !(rec.Rated > 0.0)) return 0.0;
            double thrust = rec.Thrust;
            NavData route = ship.objSS != null && ship.objSS.HasNavData() ? ship.objSS.NavData : null;
            if (route != null && ship.objSS != null) thrust = ship.objSS.vAccIn.magnitude / AccelToGame * DriveMass(ship);
            double x = thrust / rec.Rated;
            return double.IsNaN(x) || x < 0.0 ? 0.0 : Math.Min(x, Cfg.MechanicalX);
        }

        /// <summary>The rate the plant is running at this moment: by hand what the lever gave, on a course the rate whose thrust the plan is flying.</summary>
        internal static TorchRate LiveRate(Ship ship, Rec rec)
        {
            if (ship == null || rec == null) return TorchRate.Standby;
            if (OnCourse(ship) && ship.objSS != null)
            {
                double thrust = ship.objSS.vAccIn.magnitude / AccelToGame * DriveMass(ship);
                if (!(thrust > 0.0)) return TorchRate.Standby;
                if (rec.Plant.OnRing) return TorchPlant.RingRate(Math.Max(RingModel.Least, RingModel.LeverFor(thrust / 1e6)));
                TorchRate best = TorchRate.Standby; double gap = double.PositiveInfinity;
                for (int m = 1; m <= 3; m++)
                {
                    double t = TorchPlant.Evaluate(rec.Plant, (TorchRate)m, PlantCfg).Thrust;
                    if (t > 0.0 && Math.Abs(t - thrust) < gap) { gap = Math.Abs(t - thrust); best = (TorchRate)m; }
                }
                return best;
            }
            return rec.Thrust > 0.0 ? rec.Running : TorchRate.Standby;
        }

        internal static FusionIC CoreOf(Ship ship) { try { return Core(ship); } catch (Exception) { return null; } }

        /// <summary>Reads the reactor's fittings and settings again now: a limit has just been changed.</summary>
        internal static void Refit(Ship ship, Rec rec) { Fit(ship, rec); }

        internal static bool OnCourse(Ship ship) { return ship != null && ship.objSS != null && ship.objSS.HasNavData() && ship.objSS.NavData != null; }

        /// <summary>
        /// The burn wears the liner: so much per kilogram of helium-3, more when each pellet is driven past
        /// what the plain burn gives. It goes onto the game's own wall figure (a percentage, 1 new), so the
        /// game's lamps, its damage past half and its liner replacement all apply as they always have.
        /// </summary>
        private static void Wear(Ship ship, Rec rec, double he, double x)
        {
            if (rec.Plant.OnRing) return;       // it has no liner to wear
            if (!Plugin.TorchLiner.Value || !(he > 0.0) || !(x > 0.0) || !(Cfg.LinerHe3 > 0.0)) return;
            CondOwner reactor = ship.Reactor;
            if (reactor == null) return;
            double worn = 100.0 * he * TorchModel.LinerWear(rec.Hw, x, Cfg) / Cfg.LinerHe3;
            if (worn > 0.0 && !double.IsNaN(worn)) reactor.AddCondAmount("StatICABLWall", worn);
        }

        /// <summary>What the tanks are really losing, kg/s, read over a few seconds of game time. Filling up reads as nothing.</summary>
        private static void Rates(Rec rec)
        {
            double epoch = StarSystem.fEpoch;
            if (rec.RateEpoch < 0.0 || epoch < rec.RateEpoch) { rec.RateEpoch = epoch; rec.RateHe = rec.He; rec.RateD = rec.D2O; return; }
            double dt = epoch - rec.RateEpoch;
            if (dt < 2.0) return;
            rec.HeNow = Math.Max(0.0, rec.RateHe - rec.He) / dt;
            rec.DNow = Math.Max(0.0, rec.RateD - rec.D2O) / dt;
            rec.RateEpoch = epoch; rec.RateHe = rec.He; rec.RateD = rec.D2O;
        }

        /// <summary>The continuous drive's throttle and course limiter, in g: their travel runs from nothing to ThrottleTopG.</summary>
        internal static double RequestG(double throttle)
        {
            double share = throttle < 0.0 ? 0.0 : (throttle > 1.0 ? 1.0 : throttle);
            return share * Plugin.TorchTopG.Value;
        }

        /// <summary>What the ship delivers for a throttle setting, m/s2: what was asked, or all the drive can give at this mass if that is less.</summary>
        internal static double Accel(Ship ship, Rec rec, double throttle)
        {
            double mass = DriveMass(ship);
            if (!(mass > 0.0)) return 0.0;
            if (FixedRates)
            {
                // Here the setting is an acceleration limit, as the course plotter's is: it reads as the g it allows, up to
                // what the safety permits and the plant can ever give. The rates that fit under it are the plan's business.
                // While a course for this ship is being planned, the limit is the course limiter's position, whatever figure
                // the game passes (it passes its own slider's, which the lever has taken over). Otherwise the game's 0 to 1
                // figure runs up to the limiter's top position. (By hand the lever picks the rate and the thrust is set from
                // that, not from this figure.)
                double limit;
                if (!TorchLimiter.Planning(ship, out limit))
                {
                    if (!(throttle > 0.0)) return 0.0;
                    limit = Math.Min(throttle, 1.0) * TorchLimiter.TopG;
                }
                if (rec.Plant.OnRail) return TorchPlant.Evaluate(rec.Plant, TorchRate.Full, PlantCfg).Thrust / mass;      // all or nothing: no limit makes it gentler, and a course too much for the ship is refused when it is planned
                if (!rec.SafetyOff) limit = Math.Min(limit, rec.Plant.SafetyGees);
                return Math.Min(limit * Cfg.G0, TorchPlant.Evaluate(rec.Plant, TorchRate.Full, PlantCfg).Thrust / mass);
            }
            return Math.Min(RequestG(throttle) * Cfg.G0, OutputCap(rec) * rec.Rated / mass);
        }

        /// <summary>
        /// The game narrows its sliders under the torch safety until the drive gives 2 g. The plant keeps to the safety
        /// itself, by stepping down, so the lever keeps its whole travel and the course limit its whole scale.
        /// </summary>
        private static bool LimiterSafetyPre(Ship shipUs, ref float __result)
        {
            if (!FixedRates || For(shipUs) == null) return true;
            __result = 1f;
            return false;
        }

        private static bool MaxThrustPre(Ship __instance, float fAmount, ref float __result)
        {
            Rec rec = For(__instance);
            if (rec == null) return true;
            try
            {
                __result = (float)(Accel(__instance, rec, fAmount) * AccelToGame);
                return false;
            }
            catch (Exception) { return true; }
        }

        /// <summary>Where the game asks for thrust in newtons (its test branch does): the same answer, as a force.</summary>
        private static bool ThrustForcePre(Ship __instance, float amount, ref double __result)
        {
            Rec rec = For(__instance);
            if (rec == null) return true;
            try
            {
                __result = Accel(__instance, rec, amount) * DriveMass(__instance);
                return false;
            }
            catch (Exception) { return true; }
        }

        private static void SetThrustPre(Ship __instance, ref double fAmount)
        {
            Rec rec = For(__instance);
            if (rec == null) return;
            if (FixedRates && !rec.InFusion && !zeroing && !(fAmount > 0.0) && rec.Thrust > 0.0)
            {
                // Something outside the reactor has cut the thrust: a course dropped or changed, a tank run dry. Thrust is never
                // cut dead. It is held here, and the reactor's next turns ease it to wherever the lever now stands, which may be
                // where it already is. If the reactor does not answer (it has shut down), Sweep eases it off instead.
                if (held == null || !ReferenceEquals(held.Target, __instance)) { held = new WeakReference(__instance); heldAt = StarSystem.fEpoch; sweptAt = heldAt; }      // the game may ask again every frame: the clock runs from the first
                fAmount = rec.Thrust;
                return;
            }
            if (!rec.InFusion) return;
            if (FixedRates)
            {
                if (OnCourse(__instance) && __instance.objSS != null)
                {
                    // On a course the plan sets the acceleration, moment by moment, and eases it from leg to leg itself. The
                    // reactor's turn must not write anything else over it: the lever's own thrust, set here every turn against a
                    // plan that was coasting, was several g on and off again a few times a second.
                    fAmount = __instance.objSS.vAccIn.magnitude / AccelToGame * DriveMass(__instance);      // SetThrust divides by this mass (1.1.0.7: the docked group's)
                    rec.Thrust = rec.Eased = fAmount;
                    return;
                }
                // By hand the lever decides, not the game's sum: the plant gives what its rate gives, or nothing. It gets there in
                // steps of under a g each turn of the reactor, a second or two from STANDBY to FULL: the game throws anyone not
                // seated when the ship's g changes by more than one between moments.
                double target = fAmount > 0.0 && rec.Selected != TorchRate.Standby ? rec.RunThrust : 0.0;
                // Eased from where the thrust really stood last turn. (rec.Thrust is cleared at the start of every turn, and easing
                // from that held every rate to a single step: 0.8 g, whatever the lever said.)
                double step = EaseGees * Cfg.G0 * Math.Max(1.0, DriveMass(__instance));
                fAmount = target > rec.Eased ? Math.Min(target, rec.Eased + step) : Math.Max(target, rec.Eased - step);
                rec.Thrust = rec.Eased = fAmount;
                return;
            }
            double most = rec.Rated * OutputCap(rec);
            if (fAmount > most) fAmount = most;
            if (fAmount < 0.0 || double.IsNaN(fAmount)) fAmount = 0.0;
            rec.Thrust = fAmount;
        }

        private const double EaseGees = 0.8;         // the most the thrust changes in one turn of the reactor, as g on the ship

        private static WeakReference held;
        private static double heldAt, sweptAt;
        private static bool zeroing;

        /// <summary>Every frame: thrust that was held against a cut, and that the reactor has not answered within two seconds of the game's time, is eased off here.</summary>
        internal static void Sweep()
        {
            if (held == null) return;
            Ship ship = held.Target as Ship;
            Rec rec = ship == null ? null : For(ship);
            if (rec == null) { held = null; return; }
            double now = StarSystem.fEpoch;
            if (now - heldAt < 2.0) { sweptAt = now; return; }
            double dt = Math.Max(0.0, Math.Min(now - sweptAt, 0.4));
            sweptAt = now;
            if (!(dt > 0.0)) return;                      // paused
            double next = Math.Max(0.0, rec.Thrust - 2.0 * dt * Cfg.G0 * Math.Max(1.0, DriveMass(ship)));
            zeroing = true;
            try { rec.Thrust = rec.Eased = next; ship.SetThrust(next); }
            finally { zeroing = false; }
            if (!(next > 0.0)) held = null;
        }

        /// <summary>The ship as the drive model has it, with the fuel last counted: anything docked is in the dry mass, where the game counts it.</summary>
        internal static TorchState Aboard(Ship ship, Rec rec)
        {
            TorchState s = new TorchState();
            s.He3 = rec.He; s.D2O = rec.D2O; s.Liner = 1.0;
            s.DryMass = Math.Max(1.0, DriveMass(ship) - rec.He - rec.D2O);
            return s;
        }

        /// <summary>What holds the plant on a course: the torch safety or nothing.</summary>
        private static TorchLimits PlantLimits(Rec rec)
        {
            TorchLimits limits = TorchLimits.Normal;
            limits.TorchSafety = !rec.SafetyOff;
            return limits;
        }

        /// <summary>The speed change left aboard: what a course at the limiter's present setting would get out of the tanks. (No screen of the game's asks for it, 1.1.0.4 to 1.1.0.13.)</summary>
        private static void RemainingPost(Ship __instance, ref double __result)
        {
            Rec rec = For(__instance);
            if (rec == null) return;
            try { __result = TorchCourse.DeltaVAboard(Aboard(__instance, rec), rec.Hw, PlantLimits(rec), TorchLimiter.LimitFor(__instance), CfgOf(rec)) / MetresPerAU; }
            catch (Exception) { }
        }

        /// <summary>The no-wake check is about to run: note where the torch's enable switch and lever stand.</summary>
        private static void NoWakePre(FusionIC __instance, out string[] __state)
        {
            __state = null;
            try
            {
                if (Plugin.TorchNoWake.Value) return;
                CondOwner co = __instance.COSelf;
                if (co == null || For(co.ship) == null) return;
                __state = new[] { co.GetGPMInfo("Panel A", "knobRatio"), co.GetGPMInfo("Panel A", "slidCycle") };
            }
            catch (Exception) { __state = null; }
        }

        /// <summary>With the lock switched off in the settings, the check keeps its lamp and gives back the switch and lever it took.</summary>
        private static void NoWakePost(FusionIC __instance, string[] __state)
        {
            try
            {
                if (__state == null) return;
                CondOwner co = __instance.COSelf;
                Dictionary<string, string> map;
                if (co == null || co.mapGUIPropMaps == null || !co.mapGUIPropMaps.TryGetValue("Panel A", out map) || map == null) return;
                if (__state[0] != null) map["knobRatio"] = __state[0];
                if (__state[1] != null) map["slidCycle"] = __state[1];
            }
            catch (Exception e) { Report.Once("No-wake lock could not be lifted", e); }
        }

        /// <summary>Before the reactor's own routine: note the core temperature it starts from, so the plant's heat can be worked from that and not from the game's FLOW-against-CYCLE balance.</summary>
        private static void RunPre(FusionIC __instance)
        {
            try
            {
                if (!FixedRates) return;
                CondOwner co = __instance.COSelf;
                Rec rec = co == null ? null : For(co.ship);
                if (rec == null) return;
                rec.CoreBefore = co.GetCondAmount("StatICCoreTemp");
                rec.Fused = false;
            }
            catch (Exception) { }
        }

        /// <summary>After it: if the plant was lit and up to temperature, the core is where the plant's own cooling load puts it.</summary>
        private static void RunPost(FusionIC __instance, double fDeltaTime)
        {
            try
            {
                if (!FixedRates) return;
                CondOwner co = __instance.COSelf;
                Ship ship = co == null ? null : co.ship;
                Rec rec = ship == null ? null : For(ship);
                if (rec == null) return;
                if (!rec.Fused) { if (held == null) rec.Eased = 0.0; return; }      // not fusing: nothing is being pushed, and the next burn starts from rest
                if (rec.Plant.OnRing || double.IsNaN(rec.CoreBefore)) return;      // a ring's heat is in its coils, its salt and the room
                PlantHeat(ship, rec, co, fDeltaTime);
            }
            catch (Exception e) { Report.Once("Torch core temperature failed", e); }
        }

        /// <summary>
        /// The lit ring's turn, called by Ring.cs in place of the stock reactor's burn, which would look for heavy water: what surrounds that
        /// burn for every other torch, with the thrust set between. False for a ship that is not on this drive.
        /// </summary>
        internal static bool RingTurn(FusionIC core, double dt, bool thrusting)
        {
            Ship ship = core.COSelf.ship;
            Rec rec = For(ship);
            if (rec == null) return false;
            FusionPre(core);
            ship.SetThrust(thrusting && rec.Running != TorchRate.Standby ? 1.0 : 0.0);        // SetThrustPre puts in the plant's own figure, or on a course the plan's
            FusionPost(core, dt);
            return true;
        }

        private static void FusionPre(FusionIC __instance)
        {
            try
            {
                CondOwner co = __instance.COSelf;
                Ship ship = co == null ? null : co.ship;
                Rec rec = For(ship);
                if (rec == null) return;
                ModelCheck(ship, co);
                Fit(ship, rec);
                rec.Thrust = 0.0;
                rec.RemainWas = ship.fShallowFusionRemain;
                if (FixedRates)
                {
                    double lever = 0.0;
                    try { double.TryParse(co.GetGPMInfo("Panel A", "slidCycle"), NumberStyles.Float, Inv, out lever); } catch (Exception) { }
                    rec.Selected = RateFor(lever, rec.Plant);
                    rec.Lever = lever;
                    // The lever has four positions (two on a rail plant) and comes to rest in one of them: both consoles follow the reactor's value.
                    double rest = LeverAt(rec.Selected);
                    if (Math.Abs(rest - lever) > 1e-4)
                        try { co.ApplyGPMChanges(new string[] { "Panel A,slidCycle," + rest.ToString("0.####", Inv) }); } catch (Exception) { }
                    rec.Fused = true;
                    // The game is about to draw its own pellet fuel for this stretch, at the rate its FLOW control stands at, and it
                    // shuts the reactor down if the tanks cannot cover that. Its figure is not the plant's (and over a six-hour step
                    // with FLOW open it is more than the tanks hold), so it is given next to nothing to draw. What the plant really
                    // burned is charged afterwards, and the pellet rate the panels read is put right there too.
                    if (co.GetCondAmount("StatICPellRate") > 0.0) co.SetCondAmount("StatICPellRate", 0.001);
                    rec.CoreWas = co.GetCondAmount("StatICCoreTemp");
                    // Not up to temperature: nothing to burn with yet. Judged on the core as it stood before the game's routine ran:
                    // by now that routine has knocked it about with its old FLOW and CYCLE arithmetic, by more the longer the tick,
                    // and a long tick used to read as a cold core and cut the thrust for that tick.
                    if (!rec.Plant.OnRing && (double.IsNaN(rec.CoreBefore) ? rec.CoreWas : rec.CoreBefore) < CoreReady) rec.Selected = TorchRate.Standby;
                    TorchRate running;
                    PlantOutput now = PlantAt(ship, rec, rec.Selected, out running);
                    if (rec.Plant.OnRail && rec.Selected == TorchRate.Full && running == TorchRate.Standby && !OnCourse(ship))
                    {
                        // The safety, or the ceiling with it off, has cut the thrust. There is no lower rate to fall to, so the lever goes back to
                        // STANDBY: a ship that takes on mass later must not find itself under thrust again unasked.
                        rec.Selected = TorchRate.Standby; rec.Lever = 0.0;
                        try { co.ApplyGPMChanges(new string[] { "Panel A,slidCycle,0" }); } catch (Exception) { }
                    }
                    rec.Running = running; rec.RunThrust = now.Thrust; rec.RunHe = now.He3; rec.RunLoad = now.CryoLoad;
                }
                rec.TankCos.Clear();
                rec.TankWas.Clear();
                if (CrewSim.objInstance == null) return;
                List<CondOwner> a = SecondTanks(ship, __instance, out rec.Second);
                List<CondOwner> b = CrewSim.objInstance.coDicts.GetTriggeredCOListByType(__instance.CTReactantB, "ItmCanisterLHe02");
                if (a != null) foreach (CondOwner tank in a) if (tank != null && tank.ship == ship) { rec.TankCos.Add(tank); rec.TankWas.Add(tank.GetCondAmount(rec.Second)); }
                int split = rec.TankCos.Count;
                if (b != null) foreach (CondOwner tank in b) if (tank != null && tank.ship == ship) { rec.TankCos.Add(tank); rec.TankWas.Add(tank.GetCondAmount("StatSolidHe3")); }
                rec.Split = split;
                rec.InFusion = true;
            }
            catch (Exception e) { Report.Once("Torch burn start failed", e); }
        }

        /// <summary>
        /// The game's routine has just charged its own pellet fuel. Put that back and charge what the
        /// thrust it set really costs. On one of our plotted courses the course account does the charging,
        /// so here only the idle cycle is charged.
        /// </summary>
        private static void FusionPost(FusionIC __instance, double fDeltaTime)
        {
            try
            {
                CondOwner co = __instance.COSelf;
                Ship ship = co == null ? null : co.ship;
                Rec rec = ship == null ? null : For(ship);
                if (rec == null || !rec.InFusion) return;
                rec.InFusion = false;
                if (held != null && ReferenceEquals(held.Target, ship)) held = null;       // the reactor has had its turn: the thrust is whatever it set
                int split = rec.Split;
                NavData route = ship.objSS != null && ship.objSS.HasNavData() ? ship.objSS.NavData : null;
                double rate;
                bool onOurs = OurRoute(ship, route, out rate);
                if (route != null && !onOurs) return;       // a course the game plotted before the new drive: leave it wholly to the game

                double afterGame = 0.0;      // what the tanks hold once the game's routine has had its turn
                for (int i = 0; i < rec.TankCos.Count; i++)
                {
                    CondOwner tank = rec.TankCos[i];
                    if (tank == null) continue;
                    string cond = i < split ? rec.Second : "StatSolidHe3";
                    double now = tank.GetCondAmount(cond);
                    afterGame += now;
                    if (now != rec.TankWas[i]) tank.AddCondAmount(cond, rec.TankWas[i] - now);
                }
                // The cycle has to keep turning whenever the reactor is lit, burning or not, plotted or not.
                double seconds = Math.Max(fDeltaTime, 1E-05);
                double he = Plugin.TorchIdle.Value / 86400.0 * seconds;
                if (rec.Plant.OnRing) he = route != null && ship.objSS.vAccIn.sqrMagnitude > 0f ? 0.0 : RingModel.HoldHe3 / 3600.0 * seconds;      // to hold the burn; under thrust that is in the thrust's own share
                if (FixedRates && route == null && rec.Thrust > 0.0)
                    he = rec.RunHe * seconds * (rec.RunThrust > 0.0 ? Math.Min(1.0, rec.Thrust / rec.RunThrust) : 1.0);      // pellets at the rate it ran, in place of the standby shots; while the thrust is easing, in proportion
                else if (route == null && rec.Thrust > 0.0)
                {
                    double burned = TorchLedger.MassForOutput(rec.Thrust, seconds, rec.Rated, rec.MassRate, Cfg) / Cfg.MassPerHe3;
                    he += burned;
                    Wear(ship, rec, burned, rec.Thrust / rec.Rated);
                }
                Warm(ship, rec, route, fDeltaTime);
                if (rec.Plant.OnRail && FixedRates && route == null && rec.Thrust > 0.0) Rail.Wear(co, he);
                if (he > 0.0)
                {
                    double shortHe = Draw(ship, true, he);
                    double shortD = Draw(ship, false, he * CfgOf(rec).D2OPerHe3);
                    if ((shortHe > 0.0 || shortD > 0.0) && route == null && rec.Thrust > 0.0)
                    {
                        if (FixedRates) ship.SetReactorGPMValue("slidCycle", "0");       // a tank has run dry: the plant drops to STANDBY and stays there
                        ship.SetThrust(0.0);
                    }
                }
                Publish(ship, rec, afterGame);
                // Fittings not read yet: keep the figure the ship had (the one saved with it), not the game's.
                if (!(rec.HeRate > 0.0) && rec.RemainWas > 0.0) ship.fShallowFusionRemain = rec.RemainWas;
                // The reactor panel's own fuel-rate displays read these two; the game has just filled them with its figures.
                CondOwner panel = ship.Reactor;
                if (panel != null && rec.RateEpoch >= 0.0) { panel.SetCondAmount("StatICHe3Rate", rec.HeNow); panel.SetCondAmount("StatICDRate", rec.DNow); }
                if (FixedRates && panel != null)
                {
                    double pellets = TorchPlant.Evaluate(rec.Plant, LiveRate(ship, rec), PlantCfg).PelletRate;
                    if (pellets > 0.0) panel.SetCondAmount("StatICPellRate", pellets);
                }
            }
            catch (Exception e) { Report.Once("Torch burn accounting failed", e); }
        }

        /// <summary>
        /// The drive's heat rises with output, steeply above rated. While the fitted cryo pumps can carry it
        /// nothing is added and the game's own balance stands. Past their limit the heat goes into the
        /// game's core temperature, scaled against what its pumps remove, so the core climbs by the excess
        /// and the game's own consequences follow (liner wear, alarm, the autopilot letting go).
        /// </summary>
        private static void Warm(Ship ship, Rec rec, NavData route, double fDeltaTime)
        {
            if (FixedRates) return;      // the plant's heat is set after the reactor's whole routine: see RunPost
            if (!(rec.Rated > 0.0)) return;
            double thrust = rec.Thrust;
            if (route != null && ship.objSS != null) thrust = ship.objSS.vAccIn.magnitude / AccelToGame * DriveMass(ship);   // on a course the plan sets the acceleration
            double x = Math.Min(thrust / rec.Rated, Cfg.MechanicalX);
            if (!(x > 0.0)) return;
            double load = TorchLedger.HeatLoad(rec.Hw, x, Cfg);
            if (load <= 1.0) return;        // the pumps carry it: the game's own balance is left exactly as it was
            CondOwner reactor = ship.Reactor;
            if (reactor == null) return;
            double pumps = Math.Max(reactor.GetCondAmount("StatICCryoMult"), 0.6);       // what the game's pumps take out per second is 0.08 times this
            reactor.AddCondAmount("StatICCoreTemp", 0.08 * pumps * load * Math.Min(Math.Max(fDeltaTime, 0.0), 1.0));
        }

        private const double CoreWorking = 0.72500002384185791;       // where the game's pumps hold the core

        /// <summary>
        /// The plant's own heat, in the game's core temperature. The stock balance of FLOW against CYCLE is retired
        /// with those controls, and the autopilot ends a course whose core strays a fifth either way from its working
        /// point, so once the reactor is lit and up to temperature the core is not left to that balance at all: it is
        /// worked from where it stood before the game's routine ran. A rate the cooling holds brings it to its working
        /// point and keeps it there. One it does not hold warms it by the excess, for as long as it is flown. What
        /// follows from a hot core is the game's own: the gauge, the alarm, the liner, the autopilot letting go.
        /// Lighting the reactor from cold is left to the game.
        /// </summary>
        private static void PlantHeat(Ship ship, Rec rec, CondOwner reactor, double fDeltaTime)
        {
            if (!(reactor.GetCondAmount("StatICPwrTotal") > 0.0)) return;      // not lit
            double dt = Math.Min(Math.Max(fDeltaTime, 0.0), 1.0);              // as the game counts it: a long step warms no more than a second does
            if (rec.CoreBefore < CoreReady)
            {
                // Warming up after ignition is the game's own. Its old CYCLE control cooled the core; the lever that replaced it does not.
                if (rec.Lever > 0.0) reactor.AddCondAmount("StatICCoreTemp", rec.Lever * 0.20000000298023224 * dt);
                return;
            }
            double load = 0.0;
            TorchRate rate = LiveRate(ship, rec);
            if (rate != TorchRate.Standby) load = TorchPlant.Evaluate(rec.Plant, rate, PlantCfg).CryoLoad;
            double pumps = Math.Max(reactor.GetCondAmount("StatICCryoMult"), 0.0);
            if (load > 0.0 && !(pumps > 0.0)) load = double.PositiveInfinity;      // burning with the pumps switched off
            double temp = rec.CoreBefore;
            if (double.IsInfinity(load)) temp += 0.08 * 2.0 * dt;
            else if (load > 1.0) temp += 0.08 * Math.Max(pumps, 0.6) * (load - 1.0) * dt;        // only the excess warms it
            else temp = Math.Max(CoreWorking, temp - 0.08 * Math.Max(pumps, 0.6) * (1.0 - load) * dt);   // spare cooling brings a hot core back down
            reactor.SetCondAmount("StatICCoreTemp", temp);
            reactor.SetCondAmount("StatICPressureA", temp);
        }

        /// <summary>The nav console's safety switch, copied to the reactor so the drive knows it with the panel closed and after a reload.</summary>
        private static void SafetyTogglePost(object __instance, bool ___bTorchSafety)
        {
            try
            {
                Traverse t = Traverse.Create(__instance);
                CondOwner co = t.Property("COSelf").GetValue<CondOwner>();
                if (co == null) co = t.Field("COSelf").GetValue<CondOwner>();
                Ship ship = co == null ? null : co.ship;
                Rec rec = ship == null ? null : For(ship);
                if (rec == null) return;
                rec.SafetyOff = !___bTorchSafety;
                string want = rec.SafetyOff ? "1" : "0";
                if (ship.GetReactorGPMValue(SafetyKey) != want) ship.SetReactorGPMValue(SafetyKey, want);
            }
            catch (Exception e) { Report.Once("Torch safety read failed", e); }
        }

        internal static void MarkPlanned(NavData route, double heRate, CoursePeak peak)
        {
            RouteInfo info;
            if (Planned.TryGetValue(route, out info)) { info.HeRate = heRate; info.Billed = true; info.Peak = peak; }
            else Planned.Add(route, new RouteInfo { HeRate = heRate, Billed = true, Peak = peak });
        }

        /// <summary>
        /// The most acceleration this course will ask from here on, in g, as its plot worked it out at the mass each burn
        /// ends with. False for a course plotted before this was kept (one reloaded from a save), or not on the new drive.
        /// </summary>
        internal static bool PlannedPeak(NavData route, double epoch, out double gees)
        {
            gees = 0.0;
            RouteInfo info;
            if (route == null || !Planned.TryGetValue(route, out info) || info.Peak == null || !info.Peak.Any) return false;
            gees = info.Peak.From(epoch);
            return true;
        }

        /// <summary>
        /// The course plot's acceleration figure reads the course's peak. The game shows what the drive could give at the
        /// ship's present mass, capped at the limit set, which for a course flown at a fixed rate is its first moment and
        /// its gentlest: the ship pulls harder as the tanks empty.
        /// </summary>
        private static void CoursePlotUIPost(Ostranauts.ShipGUIs.NavStation.NavModCoursePlot __instance)
        {
            if (!_on || _crsAcc == null || _coSelf == null) return;
            try
            {
                CondOwner co = _coSelf(__instance);
                Ship ship = co == null ? null : co.ship;
                if (ship == null || !ship.bFusionReactorRunning || For(ship) == null) return;
                NavData route = ship.objSS != null && ship.objSS.HasNavData() ? ship.objSS.NavData : __instance.NavPlan;
                double g;
                if (!PlannedPeak(route, StarSystem.fEpoch, out g)) return;
                TMPro.TMP_Text text = _crsAcc(__instance);
                if (text != null) text.text = g.ToString("#.00") + "G";
            }
            catch (Exception e) { Report.Once("Torch course peak readout failed", e); }
        }

        private static AccessTools.FieldRef<Ostranauts.ShipGUIs.NavStation.NavModCoursePlot, TMPro.TMP_Text> _crsAcc;
        private static AccessTools.FieldRef<Ostranauts.ShipGUIs.NavStation.NavModBase, CondOwner> _coSelf;

        /// <summary>
        /// The course account. The game overwrites the tanks to match its number, which can add fuel.
        /// Here the number only ever takes out the difference since it was last read.
        /// </summary>
        private static bool SetReactantsPre(FusionIC __instance, double fShallowFusionRemain)
        {
            try
            {
                CondOwner co = __instance.COSelf;
                Ship ship = co == null ? null : co.ship;
                Rec rec = ship == null ? null : For(ship);
                if (rec == null) return true;
                NavData route = ship.objSS != null && ship.objSS.HasNavData() ? ship.objSS.NavData : null;
                double rate;
                if (!OurRoute(ship, route, out rate)) return true;
                if (double.IsNaN(fShallowFusionRemain)) return false;

                if (rec.Route == null || !ReferenceEquals(rec.Route.Target, route))
                {
                    rec.Route = new WeakReference(route);
                    // First reading of this course, or first after a reload. What has been paid is what the tanks show, not
                    // what the course says here: a first reading that comes after a long step has a burn behind it already.
                    // The tanks' figure is in seconds at the drive's rate now, the course's at the rate it was plotted at.
                    rec.Ledger = Math.Max(fShallowFusionRemain, ship.fShallowFusionRemain * (rec.HeRate > 0.0 ? rec.HeRate / rate : 1.0));
                    string sig = Signature(route, rate);
                    if (sig != null && ship.GetReactorGPMValue(RouteKey) != sig) ship.SetReactorGPMValue(RouteKey, sig);
                }
                if (fShallowFusionRemain < rec.Ledger)
                {
                    double he = (rec.Ledger - fShallowFusionRemain) * rate;
                    rec.Ledger = fShallowFusionRemain;
                    Count(ship, rec);
                    double before = rec.He + rec.D2O;
                    Draw(ship, true, he);
                    Draw(ship, false, he * CfgOf(rec).D2OPerHe3);
                    Wear(ship, rec, he, LiveOutput(ship, rec));
                    if (rec.Plant.OnRail) Rail.Wear(co, he);
                    Publish(ship, rec, before);
                }
                return false;
            }
            catch (Exception e)
            {
                Report.Once("Torch course accounting failed", e);
                return false;       // never fall back to the game's overwrite on one of our courses
            }
        }

        /// <summary>
        /// Re-bills a course the game has just plotted. Its legs are flown at held acceleration, so each
        /// costs the rocket equation's share of whatever the ship weighs by then: on the plant, at the exhaust speed
        /// of the rate it would run at, as our own plots are billed.
        /// </summary>
        private static void PlanPost(object __instance, NavData __result)
        {
            if (!_on || __result == null) return;
            try
            {
                Ship ship = _shipUs.Invoke(__instance, null) as Ship;
                Rec rec = ship == null ? null : For(ship);
                if (rec == null || !(rec.Rated > 0.0) || !(rec.MassRate > 0.0) || !(rec.HeRate > 0.0)) return;
                RouteInfo done;
                if (Planned.TryGetValue(__result, out done) && done.Billed) return;      // plotted on the drive model, which billed it as it went
                List<NavDataPoint> p = __result.GetNavDataPoints();
                if (p == null || p.Count < 2) return;
                Count(ship, rec);
                TorchState s = Aboard(ship, rec);
                double mass = DriveMass(ship);
                double level = TorchLedger.RatedSeconds(rec.He, rec.D2O, rec.HeRate, CfgOf(rec));
                p[0].TorchFuelLevel = level;
                for (int i = 1; i < p.Count; i++)
                {
                    ShipSitu at = p[i].ObjSS, from = p[i - 1].ObjSS;
                    if (at != null && from != null && (at.vAccIn.x != 0f || at.vAccIn.y != 0f))
                    {
                        double dx = at.vVelX - from.vVelX, dy = at.vVelY - from.vVelY;
                        double deltaV = Math.Sqrt(dx * dx + dy * dy) * MetresPerAU;
                        double span = p[i].ArrivalTime - p[i - 1].ArrivalTime;
                        if (rec.Hw.UsePlant)
                        {
                            if (span > 0.0) level -= TorchCourse.HeldStretch(ref s, rec.Hw, PlantLimits(rec), deltaV / span, deltaV, CfgOf(rec)) / rec.HeRate;
                            p[i].TorchFuelLevel = level;
                            continue;
                        }
                        double lost = mass > 0.0 && span > 0.0 ? TorchLedger.MassForHeldBurn(mass, deltaV / span, span, rec.Rated, rec.MassRate, Cfg) : 0.0;
                        mass -= lost;
                        level -= lost / Cfg.MassPerHe3 / rec.HeRate;
                    }
                    p[i].TorchFuelLevel = level;
                }
                RouteInfo info;
                if (Planned.TryGetValue(__result, out info)) info.HeRate = rec.HeRate;
                else Planned.Add(__result, new RouteInfo { HeRate = rec.HeRate });
            }
            catch (Exception e) { Report.Once("Torch course billing failed", e); }
        }
    }
}
