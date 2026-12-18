using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;
using Ostranauts.ShipGUIs.Utilities;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// Watches the game's own fusion drive and writes down who changes what: reactor controls, fuel
    /// tanks, thrust and courses, each with the routine that did it. It changes nothing. The record is
    /// what the new drive is fitted against, so every stock writer is known before any is replaced.
    /// Written to BepInEx/Torchship-trace.log.
    /// </summary>
    internal static class TorchTrace
    {
        private const long Cap = 20L * 1024 * 1024;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static StreamWriter _out;
        private static long _written;
        private static bool _on, _full;
        internal static bool On { get { return _on; } }

        private sealed class Agg
        {
            public float Last = -999f;
            public float Period;
            public int N;
            public string Head, Tail;
            public bool Sums;
            public double A, B, C;
            public Ship Ship;
        }

        internal sealed class RunState
        {
            public Ship Ship;
            public string Flow, Cycle, Knob;
            public double He, D, Shallow;
            public bool Running;
        }

        internal sealed class FuelState
        {
            public Ship Ship;
            public double He, D, Shallow;
            public string Caller;
        }

        internal sealed class StepState
        {
            public Ship Ship;
            public double Epoch, Last, Shallow;
        }

        private static readonly Dictionary<string, Agg> Aggs = new Dictionary<string, Agg>();
        private static readonly List<string> Due = new List<string>();
        private static readonly Dictionary<string, int> Others = new Dictionary<string, int>();
        private static readonly Dictionary<int, bool> Routes = new Dictionary<int, bool>();
        private static readonly Dictionary<int, string> Commands = new Dictionary<int, string>();
        private static readonly Dictionary<string, double> Thrust = new Dictionary<string, double>();
        private static readonly Dictionary<string, string> LastState = new Dictionary<string, string>();
        private static readonly Dictionary<string, float> StateAt = new Dictionary<string, float>();
        private static float _othersAt, _pumpAt;
        private static FieldInfo _propMap;
        private static MethodInfo _shipUs;
        private static PropertyInfo _status;

        internal static void Install(Harmony h)
        {
            try
            {
                if (!Plugin.TraceTorch.Value) return;
                string path = Path.Combine(BepInEx.Paths.BepInExRootPath, "Torchship-trace.log");
                _out = new StreamWriter(path, true, new UTF8Encoding(false));
                _on = true;
                Raw("");
                Raw("==== Torchship " + Plugin.Version + " torch trace, session " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv) + " ====");

                _propMap = AccessTools.Field(typeof(GUIData), "dictPropMap");
                Type baseCommand = AccessTools.TypeByName("Ostranauts.Ships.Commands.BaseCommand");
                Type status = AccessTools.TypeByName("Ostranauts.Ships.Commands.CommandStatus");
                if (baseCommand != null) _shipUs = AccessTools.PropertyGetter(baseCommand, "ShipUs");
                if (status != null) _status = AccessTools.Property(status, "Status");

                Hook(h, typeof(Ship), "SetReactorGPMValue", "PreSetGpm", null);
                Hook(h, typeof(Ship), "SetThrust", "PreSetThrust", null);
                Hook(h, typeof(Ship), "Maneuver", "PreManeuver", null);
                Hook(h, typeof(GUIData), "SetPropMapData", "PrePanel", null);
                Hook(h, typeof(FusionIC), "Run", "PreRun", "PostRun");
                Hook(h, typeof(FusionIC), "SetReactants", "PreFuel", "PostFuel");
                Hook(h, typeof(FusionIC), "SetControlsOff", "PreFusionEvent", null);
                Hook(h, typeof(FusionIC), "ShutDown", "PreFusionEvent", null);
                Hook(h, typeof(FusionIC), "SetDerelict", "PreFusionEvent", null);
                Hook(h, typeof(NavData), "TimeAdvance", "PreStep", "PostStep");
                Type plot = AccessTools.TypeByName("Ostranauts.ShipGUIs.NavStation.NavModCoursePlot");
                Type torch = AccessTools.TypeByName("Ostranauts.ShipGUIs.NavStation.NavModTorchDrive");
                foreach (string name in new[] { "OnPlotCoursePressed", "Engage", "EngageTrip", "EndTrip" })
                    Hook(h, plot, name, "PreNav", null);
                foreach (string name in new[] { "ToggleTorchSafety", "ToggleCycleSafety", "ReactorShutDown" })
                    Hook(h, torch, name, "PreNav", null);
                Type path4 = AccessTools.TypeByName("Ostranauts.Ships.Commands.FlyToPath");
                Hook(h, path4, "PlanTrip4", null, "PostPlan");
                foreach (string name in new[] { "FlyToPath", "FlyToAutoPilot", "HoldThrustAutoPilot", "FlyToManual" })
                    Hook(h, AccessTools.TypeByName("Ostranauts.Ships.Commands." + name), "RunCommand", null, "PostCommand");
                Hook(h, AccessTools.TypeByName("Ostranauts.Ships.Commands.FlyToAutoPilot"), "ResolveInstantly", "PreResolve", null);
                Plugin.Log.LogInfo("Torch trace is recording to " + path);
            }
            catch (Exception e)
            {
                _on = false;
                Plugin.Log.LogError("Torch trace could not start: " + e);
            }
        }

        /// <summary>A line from another part of the mod, in the same form as the trace's own.</summary>
        internal static void Note(string text, Ship ship)
        {
            if (!_on) return;
            try { Line(text, ship); } catch (Exception) { }
        }

        private static void Hook(Harmony h, Type type, string name, string pre, string post)
        {
            string label = (type == null ? "?" : type.Name) + "." + name;
            try
            {
                MethodInfo target = type == null ? null : AccessTools.Method(type, name);
                if (target == null) { Raw("hook MISSING " + label); return; }
                const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
                HarmonyMethod a = pre == null ? null : new HarmonyMethod(typeof(TorchTrace).GetMethod(pre, flags));
                HarmonyMethod b = post == null ? null : new HarmonyMethod(typeof(TorchTrace).GetMethod(post, flags));
                h.Patch(target, a, b);
                Raw("hook ok " + label);
            }
            catch (Exception e)
            {
                Raw("hook FAILED " + label + ": " + e.Message);
            }
        }

        // ---------------------------------------------------------------- writing

        private static void Raw(string line)
        {
            if (_out == null || _full) return;
            try
            {
                _out.WriteLine(line);
                _out.Flush();
                _written += line.Length + 2;
                if (_written > Cap)
                {
                    _out.WriteLine("(size limit reached; nothing more is recorded this session)");
                    _out.Flush();
                    _full = true;
                }
            }
            catch (Exception) { _full = true; }
        }

        private static string F(double v)
        {
            return v.ToString("G7", Inv);
        }

        private static void Line(string text, Ship ship)
        {
            Raw("ep=" + StarSystem.fEpoch.ToString("0.###", Inv) + " " + text + (ship == null ? "" : " | " + State(ship, false)));
        }

        /// <summary>At most one line per period for a key. What is held back is counted, and the latest is written once the period is over.</summary>
        private static void Throttled(string key, float period, string head, Ship ship)
        {
            Agg agg;
            if (!Aggs.TryGetValue(key, out agg)) { agg = new Agg(); Aggs[key] = agg; }
            agg.Period = period;
            agg.Head = head;
            agg.Ship = ship;
            agg.N++;
            if (Time.realtimeSinceStartup - agg.Last >= period) Flush(agg);
        }

        private static void Summed(string key, float period, string head, string tail, Ship ship, double a, double b, double c)
        {
            Agg agg;
            if (!Aggs.TryGetValue(key, out agg)) { agg = new Agg(); Aggs[key] = agg; }
            agg.Period = period;
            agg.Head = head;
            agg.Tail = tail;
            agg.Ship = ship;
            agg.Sums = true;
            agg.N++;
            agg.A += a; agg.B += b; agg.C += c;
            if (Time.realtimeSinceStartup - agg.Last >= period) Flush(agg);
        }

        private static void Flush(Agg agg)
        {
            if (agg.N == 0) return;
            string text = agg.Head + (agg.N > 1 ? " x" + agg.N : "");
            if (agg.Sums) text += " " + string.Format(Inv, agg.Tail, F(agg.A), F(agg.B), F(agg.C));
            Line(text, agg.Ship);
            agg.N = 0; agg.A = 0; agg.B = 0; agg.C = 0;
            agg.Last = Time.realtimeSinceStartup;
            agg.Ship = null;
        }

        private static void Pump()
        {
            float now = Time.realtimeSinceStartup;
            if (now - _pumpAt < 0.5f) return;
            _pumpAt = now;
            Due.Clear();
            foreach (KeyValuePair<string, Agg> kv in Aggs)
                if (kv.Value.N > 0 && now - kv.Value.Last >= kv.Value.Period) Due.Add(kv.Key);
            for (int i = 0; i < Due.Count; i++) Flush(Aggs[Due[i]]);
            if (Aggs.Count > 2000) Aggs.Clear();
            if (now - _othersAt >= 60f)
            {
                _othersAt = now;
                if (Others.Count > 0)
                {
                    StringBuilder sb = new StringBuilder("other ships, last minute:");
                    foreach (KeyValuePair<string, int> kv in Others) sb.Append(' ').Append(kv.Key).Append('=').Append(kv.Value);
                    Others.Clear();
                    Line(sb.ToString(), null);
                }
            }
        }

        private static void Other(string what)
        {
            int n;
            Others.TryGetValue(what, out n);
            Others[what] = n + 1;
        }

        // ---------------------------------------------------------------- reading the game

        /// <summary>The ship the player is aboard, or the one on screen. Everything else is only counted.</summary>
        private static bool Ours(Ship ship)
        {
            if (ship == null) return false;
            try
            {
                if (ship == CrewSim.shipCurrentLoaded) return true;
                CondOwner crew = CrewSim.GetSelectedCrew();
                return crew != null && crew.ship == ship;
            }
            catch (Exception) { return false; }
        }

        private static string Caller()
        {
            try
            {
                StackTrace trace = new StackTrace(2, false);
                StringBuilder sb = new StringBuilder();
                int taken = 0;
                for (int i = 0; i < trace.FrameCount && taken < 3; i++)
                {
                    MethodBase m = trace.GetFrame(i).GetMethod();
                    if (m == null) continue;
                    Type t = m.DeclaringType;
                    if (t == null || t == typeof(TorchTrace)) continue;
                    string ns = t.Namespace ?? "";
                    if (ns.StartsWith("HarmonyLib") || ns.StartsWith("MonoMod") || ns.StartsWith("System")) continue;
                    if (taken > 0) sb.Append(" < ");
                    sb.Append(t.Name).Append('.').Append(m.Name);
                    taken++;
                    if (ns.StartsWith("UnityEngine")) break;
                }
                return taken == 0 ? "?" : sb.ToString();
            }
            catch (Exception) { return "?"; }
        }

        private static FusionIC Core(Ship ship)
        {
            CondOwner reactor = ship == null ? null : ship.Reactor;
            return reactor == null ? null : reactor.GetComponent<FusionIC>();
        }

        /// <summary>What the tanks really hold, counted the way the game counts them. Only possible for a loaded ship.</summary>
        private static bool Tanks(Ship ship, out double he, out double d)
        {
            he = 0.0; d = 0.0;
            try
            {
                FusionIC fic = Core(ship);
                if (fic == null || CrewSim.objInstance == null || ship.LoadState < Ship.Loaded.Edit) return false;
                List<CondOwner> a = TorchDrive.D2OTanks(fic.CTReactantA);
                List<CondOwner> b = CrewSim.objInstance.coDicts.GetTriggeredCOListByType(fic.CTReactantB, "ItmCanisterLHe02");
                if (a != null) foreach (CondOwner co in a) if (co != null && co.ship == ship) d += co.GetCondAmount("StatLiqD2O");
                if (b != null) foreach (CondOwner co in b) if (co != null && co.ship == ship) he += co.GetCondAmount("StatSolidHe3");
                return true;
            }
            catch (Exception) { return false; }
        }

        private static string State(Ship ship, bool full)
        {
            StringBuilder sb = new StringBuilder();
            try
            {
                sb.Append("ship=").Append(ship.strRegID).Append(" load=").Append(ship.LoadState);
                sb.Append(" flow=").Append(ship.GetReactorGPMValue("slidFlow"));
                sb.Append(" cycle=").Append(ship.GetReactorGPMValue("slidCycle"));
                sb.Append(" knob=").Append(ship.GetReactorGPMValue("knobRatio"));
                sb.Append(" remain_s=").Append(F(ship.fShallowFusionRemain));
                double he, d;
                if (Tanks(ship, out he, out d)) sb.Append(" he3=").Append(F(he)).Append(" d2o=").Append(F(d));
                sb.Append(" running=").Append(ship.bFusionReactorRunning ? 1 : 0);
                sb.Append(" torch=").Append(ship.IsUsingTorchDrive ? 1 : 0);
                ShipSitu ss = ship.objSS;
                if (ss != null)
                {
                    sb.Append(" vx=").Append(F(ss.vVelX)).Append(" vy=").Append(F(ss.vVelY));
                    sb.Append(" acc=").Append(F(ss.vAccIn.magnitude));
                    sb.Append(" route=").Append(ss.HasNavData() ? RuntimeHelpers.GetHashCode(ss.NavData).ToString("x") : "none");
                }
                if (full)
                {
                    sb.Append(" mass=").Append(F(ship.Mass));
                    sb.Append(" thrust_max=").Append(F(ship.fFusionThrustMax));
                    sb.Append(" resume=").Append(ship.GetReactorGPMValue("fFlowEpochResume"));
                    if (ss != null) sb.Append(" px=").Append(F(ss.vPosx)).Append(" py=").Append(F(ss.vPosy));
                    CondOwner reactor = ship.Reactor;
                    if (reactor != null) sb.Append(" liner=").Append(F(reactor.GetCondAmount("StatICABLWall"))).Append(" core_temp=").Append(F(reactor.GetCondAmount("StatICCoreTemp")));
                    // What the accelerometer reads is the torch with the thrusters and the air added in: each is recorded, in g.
                    if (ship.objSS != null)
                    {
                        const double toG = 1.0 / 6.6845869117759804E-12 / 9.80665;
                        sb.Append(" g_read=").Append(F(ship.Gravity)).Append(" g_torch=").Append(F(ship.objSS.vAccIn.magnitude * toG))
                          .Append(" g_rcs=").Append(F(ship.objSS.vAccRCS.magnitude * toG)).Append(" g_drag=").Append(F(ship.objSS.vAccDrag.magnitude * toG))
                          .Append(" g_lift=").Append(F(ship.objSS.vAccLift.magnitude * toG));
                    }
                    FusionIC fic = Core(ship);
                    if (fic != null) sb.Append(" core_he3=").Append(F(fic.ReactantHe3)).Append(" core_d=").Append(F(fic.ReactantD));
                }
            }
            catch (Exception e) { sb.Append(" (state failed: ").Append(e.Message).Append(')'); }
            return sb.ToString();
        }

        private static Ship ShipOf(object command)
        {
            try { return _shipUs == null || command == null ? null : _shipUs.Invoke(command, null) as Ship; }
            catch (Exception) { return null; }
        }

        private static Ship ShipOfPanel(object panel)
        {
            try
            {
                Traverse t = Traverse.Create(panel);
                CondOwner co = t.Property("COSelf").GetValue<CondOwner>();
                if (co == null) co = t.Field("COSelf").GetValue<CondOwner>();
                return co == null ? null : co.ship;
            }
            catch (Exception) { return null; }
        }

        // ---------------------------------------------------------------- hooks (all read-only)

        private static void PreSetGpm(Ship __instance, string strName, string strValue)
        {
            if (!_on) return;
            try
            {
                if (!Ours(__instance)) { Other("control"); return; }
                string old = __instance.GetReactorGPMValue(strName);
                if (old == strValue) return;
                string who = Caller();
                Throttled("ctl|" + __instance.strRegID + "|" + strName + "|" + who, 1f,
                    "CONTROL " + strName + " " + old + " -> " + strValue + " by " + who, __instance);
                Pump();
            }
            catch (Exception) { }
        }

        private static void PrePanel(GUIData __instance, string strKey, string strValue)
        {
            if (!_on || !(__instance is GUIReactor) || strKey == null) return;
            try
            {
                Dictionary<string, string> map = _propMap == null ? null : _propMap.GetValue(__instance) as Dictionary<string, string>;
                string old = null;
                if (map != null) map.TryGetValue(strKey, out old);
                if (old == strValue) return;
                CondOwner co = __instance.COSelf;
                Ship ship = co == null ? null : co.ship;
                string who = Caller();
                Throttled("panel|" + strKey + "|" + who, 0.5f, "PANEL " + strKey + " " + old + " -> " + strValue + " by " + who, ship);
                Pump();
            }
            catch (Exception) { }
        }

        private static void PreSetThrust(Ship __instance, double fAmount)
        {
            if (!_on) return;
            try
            {
                if (!Ours(__instance)) { if (fAmount > 0.0) Other("thrust"); return; }
                double old;
                string reg = __instance.strRegID ?? "";
                if (Thrust.TryGetValue(reg, out old) && old == fAmount) return;
                Thrust[reg] = fAmount;
                string who = Caller();
                Throttled("thrust|" + reg + "|" + who, 1f, "THRUST " + F(old) + " -> " + F(fAmount) + " N by " + who, __instance);
            }
            catch (Exception) { }
        }

        private static void PreManeuver(Ship __instance, Ship.EngineMode engineMode)
        {
            if (!_on) return;
            try
            {
                if (!Ours(__instance)) return;
                string who = Caller();
                Throttled("man|" + __instance.strRegID + "|" + engineMode + "|" + who, 5f, "MANEUVER mode=" + engineMode + " by " + who, __instance);
            }
            catch (Exception) { }
        }

        private static void PreRun(FusionIC __instance, out RunState __state)
        {
            __state = null;
            if (!_on) return;
            try
            {
                CondOwner co = __instance.COSelf;
                Ship ship = co == null ? null : co.ship;
                if (!Ours(ship)) return;
                __state = new RunState
                {
                    Ship = ship,
                    Flow = co.GetGPMInfo("Panel A", "slidFlow"),
                    Cycle = co.GetGPMInfo("Panel A", "slidCycle"),
                    Knob = co.GetGPMInfo("Panel A", "knobRatio"),
                    He = __instance.ReactantHe3,
                    D = __instance.ReactantD,
                    Shallow = ship.fShallowFusionRemain,
                    Running = ship.bFusionReactorRunning
                };
            }
            catch (Exception) { __state = null; }
        }

        private static void PostRun(FusionIC __instance, double fDeltaTime, RunState __state)
        {
            if (!_on) return;
            try
            {
                Pump();
                if (__state == null) return;
                Ship ship = __state.Ship;
                CondOwner co = __instance.COSelf;
                if (co == null) return;
                string flow = co.GetGPMInfo("Panel A", "slidFlow");
                string cycle = co.GetGPMInfo("Panel A", "slidCycle");
                string knob = co.GetGPMInfo("Panel A", "knobRatio");
                if (flow != __state.Flow) Line("CONTROL slidFlow " + __state.Flow + " -> " + flow + " by FusionIC.Run (reactor's own logic)", ship);
                if (cycle != __state.Cycle) Line("CONTROL slidCycle " + __state.Cycle + " -> " + cycle + " by FusionIC.Run (reactor's own logic)", ship);
                if (knob != __state.Knob) Line("CONTROL knobRatio " + __state.Knob + " -> " + knob + " by FusionIC.Run (reactor's own logic)", ship);
                if (ship.bFusionReactorRunning != __state.Running)
                    Raw("ep=" + StarSystem.fEpoch.ToString("0.###", Inv) + " REACTOR running " + (__state.Running ? 1 : 0) + " -> " + (ship.bFusionReactorRunning ? 1 : 0) + " | " + State(ship, true));

                double he = __state.He >= 0.0 && __instance.ReactantHe3 >= 0.0 ? __state.He - __instance.ReactantHe3 : 0.0;
                double d = __state.D >= 0.0 && __instance.ReactantD >= 0.0 ? __state.D - __instance.ReactantD : 0.0;
                if (he != 0.0 || d != 0.0)
                    Summed("burn|" + ship.strRegID, 10f, "REACTOR RUN", "game_s={2} he3_used={0} d2o_used={1}", ship, he, d, fDeltaTime);

                string reg = ship.strRegID ?? "";
                float at;
                StateAt.TryGetValue(reg, out at);
                if (Time.realtimeSinceStartup - at >= 10f)
                {
                    StateAt[reg] = Time.realtimeSinceStartup;
                    string state = State(ship, true);
                    string last;
                    if (!LastState.TryGetValue(reg, out last) || last != state)
                    {
                        LastState[reg] = state;
                        Raw("ep=" + StarSystem.fEpoch.ToString("0.###", Inv) + " STATE | " + state);
                    }
                }
            }
            catch (Exception) { }
        }

        private static void PreFuel(FusionIC __instance, out FuelState __state)
        {
            __state = null;
            if (!_on) return;
            try
            {
                CondOwner co = __instance.COSelf;
                Ship ship = co == null ? null : co.ship;
                if (!Ours(ship)) { Other("fuel_set"); return; }
                __state = new FuelState { Ship = ship, Shallow = ship.fShallowFusionRemain, Caller = Caller() };
                Tanks(ship, out __state.He, out __state.D);
            }
            catch (Exception) { __state = null; }
        }

        private static void PostFuel(double fShallowFusionRemain, FuelState __state)
        {
            if (!_on || __state == null) return;
            try
            {
                double he, d;
                Tanks(__state.Ship, out he, out d);
                Summed("fuel|" + __state.Ship.strRegID + "|" + __state.Caller, 2f,
                    "FUEL SET to remain_s=" + F(fShallowFusionRemain) + " (was " + F(__state.Shallow) + ") by " + __state.Caller,
                    "he3_removed={0} d2o_removed={1}", __state.Ship, __state.He - he, __state.D - d, 0.0);
            }
            catch (Exception) { }
        }

        private static void PreFusionEvent(FusionIC __instance, MethodBase __originalMethod)
        {
            if (!_on) return;
            try
            {
                CondOwner co = __instance.COSelf;
                Ship ship = co == null ? null : co.ship;
                if (!Ours(ship)) { Other(__originalMethod.Name); return; }
                Line("REACTOR " + __originalMethod.Name + " by " + Caller(), ship);
            }
            catch (Exception) { }
        }

        private static void PreStep(NavData __instance, Ship ____shipUs, double ___fEpochLast, out StepState __state)
        {
            __state = null;
            if (!_on) return;
            try
            {
                if (!Ours(____shipUs)) { Other("course_step"); return; }
                __state = new StepState { Ship = ____shipUs, Epoch = StarSystem.fEpoch, Last = ___fEpochLast, Shallow = ____shipUs.fShallowFusionRemain };
                int id = RuntimeHelpers.GetHashCode(__instance);
                if (!Routes.ContainsKey(id))
                {
                    if (Routes.Count > 500) Routes.Clear();
                    Routes[id] = true;
                    string about = "";
                    try
                    {
                        about = " points=" + __instance.GetNavDataPoints().Count + " arrives_ep=" + F(__instance.GetArrivalEpoch())
                            + " uses_torch=" + (__instance.IsUsingTorchDrive() ? 1 : 0) + " arrival_remain_s=" + F(__instance.GetArrivalTorchFuel())
                            + " flow_mult=" + F(__instance.fFlowMultPlot);
                    }
                    catch (Exception) { }
                    Raw("ep=" + StarSystem.fEpoch.ToString("0.###", Inv) + " COURSE first step id=" + id.ToString("x") + about + " by " + Caller() + " | " + State(____shipUs, true));
                }
            }
            catch (Exception) { __state = null; }
        }

        private static void PostStep(NavData __instance, bool __result, StepState __state)
        {
            if (!_on || __state == null) return;
            try
            {
                Ship ship = __state.Ship;
                double step = __state.Last > 0.0 ? __state.Epoch - __state.Last : 0.0;
                double used = __state.Shallow - ship.fShallowFusionRemain;
                if (step > 3000.0)
                    Raw("ep=" + StarSystem.fEpoch.ToString("0.###", Inv) + " COURSE LONG STEP game_s=" + F(step) + " remain_s_used=" + F(used) + " result=" + __result + " | " + State(ship, true));
                else
                    Summed("step|" + ship.strRegID + "|" + RuntimeHelpers.GetHashCode(__instance).ToString("x") + "|" + __result, 5f,
                        "COURSE STEP result=" + __result, "game_s={0} remain_s_used={1}", ship, step, used, 0.0);
            }
            catch (Exception) { }
        }

        private static void PreNav(object __instance, MethodBase __originalMethod)
        {
            if (!_on) return;
            try
            {
                Ship ship = ShipOfPanel(__instance);
                Throttled("nav|" + __originalMethod.DeclaringType.Name + "." + __originalMethod.Name, 0.5f,
                    "NAV " + __originalMethod.DeclaringType.Name + "." + __originalMethod.Name, ship);
            }
            catch (Exception) { }
        }

        private static void PostPlan(object __instance, float fLimiter, float fCoast, NavData __result)
        {
            if (!_on) return;
            try
            {
                Ship ship = ShipOf(__instance);
                if (!Ours(ship)) { Other("plan"); return; }
                string about = "no course";
                if (__result != null)
                    about = "points=" + __result.GetNavDataPoints().Count + " arrives_ep=" + F(__result.GetArrivalEpoch())
                        + " uses_torch=" + (__result.IsUsingTorchDrive() ? 1 : 0) + " arrival_remain_s=" + F(__result.GetArrivalTorchFuel())
                        + " id=" + RuntimeHelpers.GetHashCode(__result).ToString("x");
                double limitG;
                string limit = TorchLimiter.Planning(ship, out limitG) ? "limit_g=" + F(limitG) : "limiter=" + F(fLimiter);      // the lever's g on the new drive; the game's slider otherwise
                Throttled("plan|" + ship.strRegID, 1f, "PLAN " + limit + " coast=" + F(fCoast) + " -> " + about + " by " + Caller(), ship);
            }
            catch (Exception) { }
        }

        private static void PostCommand(object __instance, object __result, MethodBase __originalMethod)
        {
            if (!_on) return;
            try
            {
                Ship ship = ShipOf(__instance);
                string name = __originalMethod.DeclaringType.Name;
                if (!Ours(ship)) { Other(name); return; }
                string status = __result == null ? "null" : (_status == null ? __result.ToString() : Convert.ToString(_status.GetValue(__result, null), Inv));
                int id = RuntimeHelpers.GetHashCode(__instance);
                string last;
                if (Commands.TryGetValue(id, out last) && last == status) return;
                if (Commands.Count > 500) Commands.Clear();
                Commands[id] = status;
                Line("COMMAND " + name + " " + (last ?? "start") + " -> " + status, ship);
            }
            catch (Exception) { }
        }

        private static void PreResolve(object __instance)
        {
            if (!_on) return;
            try
            {
                Ship ship = ShipOf(__instance);
                if (!Ours(ship)) { Other("resolve_instantly"); return; }
                Line("COMMAND FlyToAutoPilot.ResolveInstantly by " + Caller(), ship);
            }
            catch (Exception) { }
        }
    }
}
