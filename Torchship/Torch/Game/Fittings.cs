using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// What stage A's fittings and the L-pump do in the game.
    ///
    /// The game finds what a consumer draws from (or delivers into) by asking the ship for the things on the tile of
    /// its gas point and taking the first airtight one (Ship.GetCOsAtWorldCoords1). Torchship answers that question
    /// for a fitting's outlet tile, but only while one of the game's gas lookups is asking: an air pump finding its
    /// intake or delivery (GasPump.GetA, GetB, Respire2), the thrusters' draw and gauges (Ship.RemoveGasMass,
    /// GetRCSRemain, GetRCSMax, GetRCSCans), the O2 gauge (ShipStatus.GetO2UnderPump), and Torchship's station fill.
    /// Every other caller sees the tile as the game does.
    ///
    /// On a fitting's outlet tile the answer is what the fitting presents, and nothing else (the fitting seals the
    /// tile: no room air comes through it). On a splitter's outlet tile its bottle is added in front of the room. A
    /// fitting only ever looks for bottles standing on its own port tiles, never through another fitting, so fittings
    /// do not chain. The mixing couplers' sharing and the relief valves run once a second, by game time.
    /// </summary>
    internal static class Fittings
    {
        // ---------------------------------------------------------------- who is asking

        /// <summary>One of the game's gas lookups in progress: which side it is on, or how to tell from the point asked.</summary>
        internal sealed class Frame
        {
            internal bool Active, ByPoint, Rev;
            internal FittingModel.Side Side;
            internal Vector2 A, B;
        }

        private static readonly Frame Off = new Frame();
        internal static readonly Frame Drawing = new Frame { Active = true, Side = FittingModel.Side.Draw };

        [ThreadStatic] private static Frame[] stack;
        [ThreadStatic] private static int depth;
        /// <summary>True while a fitting looks at its own ports: those lookups see the tiles as the game does.</summary>
        [ThreadStatic] internal static bool Inner;

        internal static void Push(Frame f)
        {
            if (stack == null) stack = new Frame[16];
            if (depth < stack.Length) stack[depth] = f;
            depth++;
        }
        internal static void Pop() { if (depth > 0) depth--; }
        internal static Frame Top { get { return depth > 0 && stack != null && depth <= stack.Length ? stack[depth - 1] : null; } }

        /// <summary>A pump finding its intake (A) or its delivery (B); the other way round when it runs reversed.</summary>
        internal static Frame ForPump(CondOwner co, bool a)
        {
            if (co == null || co.HasCond("IsHuman")) return Off;
            bool rev = co.HasCond("IsReverseOn");
            return new Frame { Active = true, Side = a != rev ? FittingModel.Side.Draw : FittingModel.Side.Fill };
        }

        /// <summary>A breather or scrubber asking at both its points in one go: the side is told by the point asked.</summary>
        internal static Frame ForRespire(CondOwner co, JsonGasRespire gr)
        {
            if (co == null || gr == null || co.ship == null || co.HasCond("IsHuman")) return Off;
            return new Frame { Active = true, ByPoint = true, Rev = co.HasCond("IsReverseOn"), A = co.GetPos(gr.strPtA), B = co.GetPos(gr.strPtB) };
        }

        // ---------------------------------------------------------------- where the fittings are

        private sealed class Fit
        {
            internal CondOwner Co;
            internal FittingParts.Kind Kind;
            internal bool Alive { get { return Co != null && !Co.bDestroyed && Co.ship != null; } }
        }

        private sealed class ShipIndex
        {
            internal readonly Dictionary<int, Fit> Outlets = new Dictionary<int, Fit>();
            internal readonly Dictionary<int, List<Fit>> Presenters = new Dictionary<int, List<Fit>>();
            internal readonly List<Fit> All = new List<Fit>();
            internal readonly List<CondOwner> Reliefs = new List<CondOwner>();
            internal readonly List<Ship> Docked = new List<Ship>();
        }

        private static readonly Dictionary<Ship, ShipIndex> Index = new Dictionary<Ship, ShipIndex>();
        private static CondTrigger port;
        private static KeptList fitted, reliefs;        // the fittings, sound or not; whatever has a relief valve on it, fitted or loose

        private static bool Ready()
        {
            if (fitted != null) return true;
            if (DataHandler.dictCTs == null || FittingParts.Made == 0) return false;
            port = new CondTrigger { strName = "TIsTsPortVessel", aReqs = new[] { "IsAirtight" }, aForbids = new[] { "IsHuman", "IsRoom", FittingParts.AnyFitting }, bAND = true };
            CondTrigger r;
            reliefs = DataHandler.dictCTs.TryGetValue("TIsTsReliefFitted", out r) ? new KeptList(r) : null;
            fitted = new KeptList(new CondTrigger { strName = "TIsTsFittingFitted", aReqs = new[] { FittingParts.AnyFitting, "IsInstalled" }, aForbids = new string[0], bAND = true });
            return true;
        }

        private static ShipIndex Build(Ship ship)
        {
            ShipIndex ix = new ShipIndex();
            foreach (CondOwner co in fitted.On(ship))
            {
                FittingParts.Kind k = co.HasCond("IsDamaged") ? null : FittingParts.Of(co);
                if (k == null) continue;
                Fit f = new Fit { Co = co, Kind = k };
                ix.All.Add(f);
                if (k == FittingParts.Splitter)
                {
                    for (int i = 1; i <= 2; i++)
                    {
                        int t = ship.GetTileIndexAtWorldCoords1(co.GetPos(FittingLayout.Out(i)));
                        if (t < 0) continue;
                        List<Fit> here;
                        if (!ix.Presenters.TryGetValue(t, out here)) ix.Presenters[t] = here = new List<Fit>();
                        here.Add(f);
                    }
                }
                else if (k != FittingParts.Refiller)
                {
                    int t = ship.GetTileIndexAtWorldCoords1(co.GetPos(FittingLayout.Outlet));
                    if (t >= 0) ix.Outlets[t] = f;
                }
            }
            if (reliefs != null) ix.Reliefs.AddRange(reliefs.On(ship));
            IReadOnlyList<Ship> docked = ship.GetAllDockedShips();
            if (docked != null) foreach (Ship s in docked) if (s != null && s != ship) ix.Docked.Add(s);
            return ix;
        }

        private static ShipIndex IndexOf(Ship ship)
        {
            if (ship == null || !Ready()) return null;
            ShipIndex ix;
            if (Index.TryGetValue(ship, out ix)) return ix;
            if (ship.LoadState < Ship.Loaded.Full) return null;
            ix = Build(ship);
            Index[ship] = ix;
            return ix;
        }

        // ---------------------------------------------------------------- what a fitting presents

        /// <summary>The vessel standing on a tile, as the game would find it there; never a room, a person or a fitting.</summary>
        internal static CondOwner VesselAt(Ship ship, Vector2 at, Func<CondOwner, bool> which = null)
        {
            if (ship == null || !Ready()) return null;
            List<CondOwner> here = new List<CondOwner>();
            bool was = Inner;
            Inner = true;
            try { ship.GetCOsAtWorldCoords1(at, port, false, false, here); }
            finally { Inner = was; }
            foreach (CondOwner c in here) if (c != null && c.GasContainer != null && !c.HasCond("IsRoom") && (which == null || which(c))) return c;
            return null;
        }

        /// <summary>A vessel as the pure model sees it: moles of each gas, volume, temperature, rating.</summary>
        internal static FittingModel.Vessel Model(CondOwner c)
        {
            if (c == null) return null;
            FittingModel.Vessel v = new FittingModel.Vessel(c.GetCondAmount("StatVolume"), Math.Max(1.0, c.GetCondAmount("StatGasTemp")), c.GetCondAmount("StatGasPressureMax"));
            GasContainer gc = c.GasContainer;
            if (gc != null && gc.mapGasMols1 != null)
                foreach (KeyValuePair<string, double> g in gc.mapGasMols1)
                    if (g.Key != "StatGasMolTotal" && g.Key.StartsWith("StatGasMol", StringComparison.Ordinal)) v.Mols[g.Key.Substring("StatGasMol".Length)] = g.Value;
            return v;
        }

        private sealed class Ports
        {
            internal readonly List<CondOwner> Cos = new List<CondOwner>();
            internal readonly List<FittingModel.Port> Model = new List<FittingModel.Port>();
        }

        private static Ports PortsOf(Fit f, int count, bool taps)
        {
            Ports p = new Ports();
            for (int i = 1; i <= count; i++)
            {
                CondOwner v = VesselAt(f.Co.ship, f.Co.GetPos(FittingLayout.Port(i)));
                p.Cos.Add(v);
                p.Model.Add(new FittingModel.Port(Model(v), !taps || f.Co.HasCond(FittingParts.TapOpen(i))));
            }
            return p;
        }

        /// <summary>The vessels a consumer on this fitting's outlet sees, in the order the game will take them.</summary>
        private static List<CondOwner> Presented(Fit f, FittingModel.Side side)
        {
            List<CondOwner> seen = new List<CondOwner>();
            FittingParts.Kind k = f.Kind;
            Ports p;
            List<int> order;
            if (k == FittingParts.CouplerCross || k == FittingParts.CouplerBar) { p = PortsOf(f, 3, true); order = FittingModel.Coupler(p.Model, side); }
            else if (k == FittingParts.PriorityCross || k == FittingParts.PriorityBar) { p = PortsOf(f, 3, false); order = FittingModel.Priority(p.Model, side); }
            else if (k == FittingParts.SwitchConn)
            {
                p = PortsOf(f, 2, false);
                FittingModel.Handle h = f.Co.HasCond(FittingParts.HandleB) ? FittingModel.Handle.B : f.Co.HasCond(FittingParts.HandleA) ? FittingModel.Handle.A : FittingModel.Handle.Shut;
                order = FittingModel.Switch(p.Model, h);
            }
            else return seen;
            foreach (int i in order) if (p.Cos[i] != null && !seen.Contains(p.Cos[i])) seen.Add(p.Cos[i]);
            return seen;
        }

        private static IEnumerable<Ship> Ships(Ship ship, bool docked)
        {
            yield return ship;
            if (!docked) yield break;
            ShipIndex ix = IndexOf(ship);
            if (ix != null) foreach (Ship s in ix.Docked) yield return s;
        }

        private static bool Passes(CondTrigger ct, CondOwner c) { return ct == null || ct.Triggered(c, null, false); }

        /// <summary>
        /// The answer for a gas lookup at vPos, on the side given: a fitting's outlet presents its bottles in place of
        /// whatever the game found; a splitter's outlet adds its bottle in front of the room; a vent target takes a
        /// delivery overboard. Anywhere else nothing changes.
        /// </summary>
        internal static void Answer(Ship ship, Vector2 vPos, CondTrigger ct, bool docked, List<CondOwner> aOut, FittingModel.Side side)
        {
            Fit fit = null;
            List<Fit> presenters = null;
            List<CondOwner> hosed = null;
            foreach (Ship s in Ships(ship, docked))
            {
                ShipIndex ix = IndexOf(s);
                if (ix == null) continue;
                int t = s.GetTileIndexAtWorldCoords1(vPos);
                if (t < 0) continue;
                Fit f;
                if (fit == null && ix.Outlets.TryGetValue(t, out f) && f.Alive) fit = f;
                List<Fit> p;
                if (ix.Presenters.TryGetValue(t, out p)) { if (presenters == null) presenters = new List<Fit>(); presenters.AddRange(p); }
                Hoses.Present(s, t, ref hosed);
            }
            if (fit != null)
            {
                if (fit.Kind == FittingParts.VentTarget) { Vent(fit, aOut, side); return; }
                List<CondOwner> seen = Presented(fit, side);
                List<CondOwner> people = Keep(aOut);
                foreach (CondOwner c in seen) if (Passes(ct, c)) aOut.Add(c);
                aOut.AddRange(people);
                return;
            }
            // A hose end on the tile: the bottle under its other end, in front of the room (as a splitter's outlet).
            if (hosed != null)
                foreach (CondOwner v in hosed)
                {
                    if (v == null || aOut.Contains(v) || !Passes(ct, v)) continue;
                    int at = aOut.FindIndex(c => c != null && c.HasCond("IsRoom"));
                    if (at < 0) aOut.Add(v); else aOut.Insert(at, v);
                }
            if (presenters == null) return;
            foreach (Fit p in presenters)
            {
                if (!p.Alive) continue;
                int tap = 0;
                for (int i = 1; i <= 2 && tap == 0; i++)
                    if (p.Co.ship.GetTileIndexAtWorldCoords1(p.Co.GetPos(FittingLayout.Out(i))) == p.Co.ship.GetTileIndexAtWorldCoords1(vPos)) tap = i;
                if (tap == 0 || !p.Co.HasCond(FittingParts.TapOpen(tap))) continue;
                CondOwner v = VesselAt(p.Co.ship, p.Co.GetPos(FittingLayout.Source));
                if (v == null || aOut.Contains(v) || !Passes(ct, v)) continue;
                int at = aOut.FindIndex(c => c != null && c.HasCond("IsRoom"));
                if (at < 0) aOut.Add(v); else aOut.Insert(at, v);
            }
        }

        /// <summary>
        /// A vent target: a vessel standing on it takes what is delivered (the game finds it first, so nothing changes).
        /// Otherwise a delivery goes through the throat to the outside, if the outside is the ship's exterior; a draw
        /// finds nothing, as the flap stops backflow.
        /// </summary>
        private static void Vent(Fit f, List<CondOwner> aOut, FittingModel.Side side)
        {
            foreach (CondOwner c in aOut) if (c != null && c.GasContainer != null && !c.HasCond("IsRoom") && !c.HasCond("IsHuman")) return;
            List<CondOwner> people = Keep(aOut);
            if (side == FittingModel.Side.Fill)
            {
                CondOwner outside = Outside(f);
                if (outside != null) aOut.Add(outside);
            }
            aOut.AddRange(people);
        }

        /// <summary>
        /// Empties a lookup's answer of the room and the vessels, which the fitting answers for, and gives back the
        /// people standing on the tile: a suit's own lookups still find its wearer.
        /// </summary>
        private static List<CondOwner> Keep(List<CondOwner> aOut)
        {
            List<CondOwner> people = new List<CondOwner>();
            foreach (CondOwner c in aOut) if (c != null && c.HasCond("IsHuman")) people.Add(c);
            aOut.Clear();
            return people;
        }

        /// <summary>
        /// The exterior beyond a vent target's wall, or null if what is there is not the ship's outside. Beyond the edge
        /// of the ship's grid is outside too: the ship's exterior room stands for it.
        /// </summary>
        private static CondOwner Outside(Fit f)
        {
            Ship ship = f.Co.ship;
            Vector2 at = f.Co.GetPos(FittingLayout.Outside);
            Room room = ship.GetRoomAtWorldCoords1(at, false);
            if (room == null && ship.GetTileIndexAtWorldCoords1(at) < 0 && ship.aRooms != null)
                foreach (Room r in ship.aRooms) if (r != null && r.Void && r.CO != null) { room = r; break; }
            return room != null && room.Void && room.CO != null ? room.CO : null;
        }

        /// <summary>A fitting's outlet or a splitter's outlet is on that tile.</summary>
        internal static bool Touches(Ship ship, Vector2 at)
        {
            foreach (Ship s in Ships(ship, true))
            {
                ShipIndex ix = IndexOf(s);
                if (ix == null) continue;
                int t = s.GetTileIndexAtWorldCoords1(at);
                if (t >= 0 && (ix.Outlets.ContainsKey(t) || ix.Presenters.ContainsKey(t) || Hoses.Touches(s, t))) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- once a second

        private static float next;
        private static readonly Dictionary<CondOwner, double> Last = new Dictionary<CondOwner, double>();

        internal static void Tick()
        {
            if (FittingParts.Made == 0 || CrewSim.system == null || !Ready()) return;
            float now = Time.realtimeSinceStartup;
            if (now < next) return;
            next = now + 1f;
            Hoses.Forget();
            HashSet<Ship> live = new HashSet<Ship>();
            foreach (Ship ship in CrewSim.system.GetAllLoadedShips())
            {
                if (ship == null || ship.bDestroyed || ship.LoadState < Ship.Loaded.Full) continue;
                ShipIndex ix = Build(ship);
                Index[ship] = ix;
                live.Add(ship);
                try { Step(ship, ix); }
                catch (Exception e) { Report.Once("Torchship's fittings failed on a ship", e); }
                try { Hoses.Step(ship); }
                catch (Exception e) { Report.Once("Torchship's hoses failed on a ship", e); }
                try { Sleeves.Step(ship); }
                catch (Exception e) { Report.Once("Torchship's cooling sleeves failed on a ship", e); }
                try { Scoops.Step(ship); }
                catch (Exception e) { Report.Once("Torchship's atmosphere scoops failed on a ship", e); }
            }
            List<Ship> gone = new List<Ship>();
            foreach (Ship s in Index.Keys) if (!live.Contains(s)) gone.Add(s);
            foreach (Ship s in gone) Index.Remove(s);
            Sleeves.Forget(live);
            Scoops.Forget();
            List<CondOwner> old = new List<CondOwner>();
            foreach (CondOwner c in Last.Keys) if (c == null || c.bDestroyed) old.Add(c);
            foreach (CondOwner c in old) Last.Remove(c);
        }

        /// <summary>Game seconds since this thing last stepped (none the first time).</summary>
        internal static double Elapsed(CondOwner co)
        {
            double now = co.Clock.Epoch, then;
            bool had = Last.TryGetValue(co, out then);
            Last[co] = now;
            return had ? Math.Max(0.0, now - then) : 0.0;
        }

        private static void Step(Ship ship, ShipIndex ix)
        {
            Dictionary<CondOwner, Fit> overboard = new Dictionary<CondOwner, Fit>();
            foreach (Fit f in ix.All)
            {
                if (!f.Alive) continue;
                if (f.Kind == FittingParts.VentTarget)
                {
                    CondOwner v = VesselAt(ship, f.Co.GetPos(FittingLayout.Outlet));
                    if (v != null) overboard[v] = f; else RoomRelief(ship, f);
                    continue;
                }
                if (f.Kind != FittingParts.CouplerCross && f.Kind != FittingParts.CouplerBar) continue;
                double dt = Elapsed(f.Co);
                Ports p = PortsOf(f, 3, true);
                List<CondOwner> open = new List<CondOwner>();
                for (int i = 0; i < 3; i++)
                {
                    // Taking a bottle off shuts its port.
                    if (p.Cos[i] == null) { if (f.Co.HasCond(FittingParts.TapOpen(i + 1))) f.Co.ZeroCondAmount(FittingParts.TapOpen(i + 1)); continue; }
                    if (p.Model[i].Open && !open.Contains(p.Cos[i])) open.Add(p.Cos[i]);
                }
                if (open.Count < 2 || !(dt > 0.0)) continue;
                Mix(open, FittingModel.Share(dt, FittingModel.MixTau));
            }
            foreach (CondOwner v in ix.Reliefs)
            {
                if (v == null || v.bDestroyed || v.objCOParent != null || v.GasContainer == null) continue;
                double dt = Elapsed(v);
                if (!(dt > 0.0)) continue;
                int stop = StopOn(v, FittingParts.Relief);
                if (stop < 0) continue;
                FittingModel.Vessel m = Model(v);
                double setting = FittingModel.Stops[stop].Setting(m.Rating);
                // Overboard from a vent target against the hull; otherwise into the room the vessel stands in (a vent
                // target against an inner wall leads nowhere, so the vessel relieves into its room as anywhere else).
                Fit vent;
                CondOwner into = overboard.TryGetValue(v, out vent) ? Outside(vent) : null;
                if (into == null) { Room r = ship.GetRoomAtWorldCoords1(v.tf.position, false); into = r != null ? r.CO : null; }
                if (into == null) continue;     // nowhere to bleed to
                double outside = into.GetCondAmount("StatGasPressure");      // the exterior's own pressure: near nothing in space, the air on a planet
                double mols = FittingModel.Relief(m, setting, outside, FittingModel.Share(dt, FittingModel.ReliefTau));
                if (!(mols > 0.0)) continue;
                double total = m.Total;
                Dictionary<string, double> out1 = new Dictionary<string, double>(StringComparer.Ordinal);
                foreach (KeyValuePair<string, double> g in m.Mols) if (g.Value > 0.0) out1[g.Key] = g.Value / total * mols;
                Move(v, into, out1);
            }
        }

        /// <summary>
        /// A pressure valve fitted to a vent target with nothing standing on it: the room's air above the setting goes
        /// overboard, as a vessel's would. A room has no rating, so on RATING the valve stays shut.
        /// </summary>
        private static void RoomRelief(Ship ship, Fit f)
        {
            int stop = StopOn(f.Co, FittingParts.Relief);
            if (stop < 0 || FittingModel.Stops[stop].IsRating) return;
            double dt = Elapsed(f.Co);
            Room r = ship.GetRoomAtWorldCoords1(f.Co.tf.position, false);
            CondOwner outside = Outside(f);
            if (!(dt > 0.0) || r == null || r.Void || r.CO == null || r.CO.GasContainer == null || outside == null) return;
            FittingModel.Vessel m = Model(r.CO);
            double mols = FittingModel.Relief(m, FittingModel.Stops[stop].Setting(0.0), outside.GetCondAmount("StatGasPressure"), FittingModel.Share(dt, FittingModel.ReliefTau));
            double total = m.Total;
            if (!(mols > 0.0) || !(total > 0.0)) return;
            Dictionary<string, double> gone = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, double> g in m.Mols) if (g.Value > 0.0) gone[g.Key] = g.Value / total * mols;
            Move(r.CO, outside, gone);
        }

        /// <summary>
        /// The open bottles on a mixing coupler go part of the way to one pressure and one mixture. Each bottle's change
        /// is put in the game's pending changes with its temperature blended by moles, and run through
        /// GasContainer.Run, as the stock pump does: with Ad Aspera loaded, its patch on Run adds the heating of gas
        /// forced into a bottle and the cooling of gas let out (vessels standing in the world only); without it, the
        /// game's plain blend stands.
        /// </summary>
        internal static void Mix(List<CondOwner> open, double share)
        {
            List<FittingModel.Vessel> models = new List<FittingModel.Vessel>();
            foreach (CondOwner c in open) models.Add(Model(c));
            List<Dictionary<string, double>> change = FittingModel.Mix(models, share);
            double outMols = 0.0, outHeat = 0.0;
            for (int i = 0; i < open.Count; i++)
                foreach (double d in change[i].Values) if (d < 0.0) { outMols -= d; outHeat -= d * models[i].Temp; }
            if (!(outMols > 1e-9)) return;
            double arriving = outHeat / outMols;
            for (int i = 0; i < open.Count; i++)
            {
                GasContainer gc = open[i].GasContainer;
                if (gc == null) continue;
                double got = 0.0, lost = 0.0;
                foreach (KeyValuePair<string, double> d in change[i])
                {
                    if (Math.Abs(d.Value) < 1e-12) continue;
                    string key = "StatGasMol" + d.Key;
                    double v = d.Value < 0.0 ? -Math.Min(-d.Value, open[i].GetCondAmount(key)) : d.Value;
                    Pending(gc, key, v);
                    if (v > 0.0) got += v; else lost -= v;
                }
                double stay = Math.Max(0.0, models[i].Total - lost);
                if (got > 0.0 && stay + got > 0.0) gc.fDGasTemp += (stay * models[i].Temp + got * arriving) / (stay + got) - models[i].Temp;
                open[i].GasChanged = true;
            }
            foreach (CondOwner c in open) if (c.GasContainer != null) c.GasContainer.Run();
        }

        private static void Pending(GasContainer gc, string key, double d)
        {
            double have;
            gc.mapDGasMols.TryGetValue(key, out have);
            gc.mapDGasMols[key] = have + d;
        }

        /// <summary>
        /// Moves gas from one vessel to another (or to nothing: overboard, or into the void outside), the way the stock
        /// pump moves it: pending changes, the receiver's temperature blended by moles, and both run.
        /// </summary>
        internal static double Move(CondOwner from, CondOwner to, Dictionary<string, double> mols)
        {
            GasContainer a = from != null ? from.GasContainer : null;
            if (a == null) return 0.0;
            GasContainer b = to != null ? to.GasContainer : null;
            if (to != null && b == null) return 0.0;        // the receiver holds no gas: nothing moves
            if (b != null && b.IsVoid) b = null;            // into the void outside: the gas is gone
            double ta = Math.Max(1.0, from.GetCondAmount("StatGasTemp")), moved = 0.0;
            foreach (KeyValuePair<string, double> g in mols)
            {
                string key = "StatGasMol" + g.Key;
                double x = Math.Min(g.Value, from.GetCondAmount(key));
                if (!(x > 0.0)) continue;
                Pending(a, key, -x);
                if (b != null) Pending(b, key, x);
                moved += x;
            }
            if (!(moved > 0.0)) return 0.0;
            from.GasChanged = true;
            if (b != null)
            {
                double tb = to.GetCondAmount("StatGasTemp"), nb = 0.0;
                b.mapGasMols1.TryGetValue("StatGasMolTotal", out nb);
                if (nb + moved > 0.0) b.fDGasTemp += (tb * nb + ta * moved) / (nb + moved) - tb;
                to.GasChanged = true;
            }
            a.Run();
            if (b != null) b.Run();
            return moved;
        }

        /// <summary>
        /// Puts gas made from nothing (taken in from outside) into a vessel, as a pump puts it there: pending changes, the
        /// vessel's temperature blended by moles with the gas's, and the vessel run.
        /// </summary>
        internal static void Give(CondOwner to, Dictionary<string, double> mols, double tempK)
        {
            GasContainer b = to != null ? to.GasContainer : null;
            if (b == null || b.IsVoid) return;
            double moved = 0.0;
            foreach (KeyValuePair<string, double> g in mols)
            {
                if (!(g.Value > 0.0) || DataHandler.GetCond("StatGasMol" + g.Key) == null) continue;
                Pending(b, "StatGasMol" + g.Key, g.Value);
                moved += g.Value;
            }
            if (!(moved > 0.0)) return;
            double tb = to.GetCondAmount("StatGasTemp"), nb = 0.0;
            b.mapGasMols1.TryGetValue("StatGasMolTotal", out nb);
            b.fDGasTemp += (tb * nb + tempK * moved) / (nb + moved) - tb;
            to.GasChanged = true;
            b.Run();
        }

        /// <summary>The stop of the valve fitted in that role (relief, regulator, intake), or -1.</summary>
        internal static int StopOn(CondOwner co, Func<int, string> role)
        {
            if (co == null) return -1;
            for (int i = 0; i < FittingModel.Stops.Length; i++) if (co.HasCond(role(i))) return i;
            return -1;
        }

        // ---------------------------------------------------------------- pumps: the L-pump's ceiling, the valve as regulator or intake

        private static readonly MethodInfo GetA = AccessTools.Method(typeof(GasPump), "GetA"), GetB = AccessTools.Method(typeof(GasPump), "GetB");

        /// <summary>
        /// May this pump deliver this step? Only the L-pump and pumps with a pressure valve fitted are asked; the rest
        /// run as the game runs them. A step that would carry the delivery past its ceiling is cut to the share that just
        /// reaches it: off a full canister the L-pump adds over 100 kPa a second to a 20-tile room, and more to an airlock.
        /// </summary>
        internal static bool PumpMay(GasPump pump, CondOwner co, JsonGasRespire gr, ref float seconds)
        {
            if (co == null || FittingParts.Made == 0) return true;
            bool lp = co.HasCond(FittingParts.LPumpMark);
            int reg = StopOn(co, FittingParts.Regulator), intake = StopOn(co, FittingParts.Intake);
            if (!lp && reg < 0 && intake < 0) return true;
            if (GetA == null || GetB == null) return true;
            CondOwner a = (CondOwner)GetA.Invoke(pump, null), b = (CondOwner)GetB.Invoke(pump, null);
            bool rev = co.HasCond("IsReverseOn");
            CondOwner delivery = rev ? a : b, from = rev ? b : a;
            double dp = delivery != null ? delivery.GetCondAmount("StatGasPressure") : 0.0;
            double ip = from != null ? from.GetCondAmount("StatGasPressure") : 0.0;
            double regulator = reg < 0 ? double.NaN : FittingModel.Stops[reg].Setting(delivery != null ? delivery.GetCondAmount("StatGasPressureMax") : 0.0);
            double inlet = intake < 0 ? double.NaN : FittingModel.Stops[intake].Setting(from != null ? from.GetCondAmount("StatGasPressureMax") : 0.0);
            if (FittingModel.PumpMay(lp, regulator, inlet, dp, ip))
            {
                double ceiling = Math.Min(lp ? FittingModel.LPumpCeiling : double.PositiveInfinity, double.IsNaN(regulator) ? double.PositiveInfinity : regulator);
                if (gr != null && delivery != null && from != null && delivery.GasContainer != null && !delivery.GasContainer.IsVoid && !double.IsInfinity(ceiling))
                {
                    double speed = co.HasCond("IsSlowModeOn") ? 0.1 : co.HasCond("IsTurboOn") ? co.GetCondAmount("IsTurbo") : 1.0;       // as GasPump.Pump works it out
                    double temp = Math.Max(1.0, from.GetCondAmount("StatGasTemp")), step = ip * gr.fVol * seconds * speed / (FittingModel.R * temp);
                    seconds *= (float)SleeveModel.StepShare(ceiling, dp, delivery.GetCondAmount("StatVolume"), step, temp, delivery.HasCond("IsRoom") ? 1.0 : 1.4);
                }
                return true;
            }
            co.mapInfo["Status"] = "Idle";
            return false;
        }

        // ---------------------------------------------------------------- the actions, when carried out

        internal static void Done(Interaction ia)
        {
            if (FittingParts.Made == 0) return;
            CondOwner them = ia.objThem, us = ia.objUs;
            string name = ia.strName;
            if (them == null || name == null) return;
            if (Sleeves.Done(name, them)) return;
            if (name.StartsWith(FittingParts.TapOpenAction, StringComparison.Ordinal) || name.StartsWith(FittingParts.TapShutAction, StringComparison.Ordinal))
            {
                int t = name[name.Length - 1] - '0';
                if (t < 1 || t > 3) return;
                if (name.StartsWith(FittingParts.TapOpenAction, StringComparison.Ordinal)) them.AddCondAmount(FittingParts.TapOpen(t), 1.0 - them.GetCondAmount(FittingParts.TapOpen(t)));
                else them.ZeroCondAmount(FittingParts.TapOpen(t));
                return;
            }
            // The switching connector's handle is the game's own mode switch (objLootModeSwitchThem): nothing to do here.
            if (name == FittingParts.RaiseAction || name == FittingParts.LowerAction)
            {
                int stop = StopOn(them, FittingParts.ValveStop);
                if (stop < 0) stop = FittingModel.DefaultStop;
                int now = name == FittingParts.RaiseAction ? FittingModel.Raise(stop) : FittingModel.Lower(stop);
                SetStop(them, FittingParts.ValveStop, now);
                return;
            }
            if (name == FittingParts.ReliefFit || name == FittingParts.VentReliefFit) { FitValve(us, them, FittingParts.Relief); return; }
            if (name == FittingParts.RegulatorFit) { FitValve(us, them, FittingParts.Regulator); return; }
            if (name == FittingParts.IntakeFit) { FitValve(us, them, FittingParts.Intake); return; }
            if (name == FittingParts.ReliefRemove) { RemoveValve(us, them, FittingParts.Relief); return; }
            if (name == FittingParts.RegulatorRemove) { RemoveValve(us, them, FittingParts.Regulator); return; }
            if (name == FittingParts.IntakeRemove) { RemoveValve(us, them, FittingParts.Intake); return; }
            if (name == FittingParts.RefillAction) { Refill(us, them); return; }
        }

        private static void SetStop(CondOwner co, Func<int, string> role, int stop)
        {
            for (int i = 0; i < FittingModel.Stops.Length; i++) if (i != stop && co.HasCond(role(i))) co.ZeroCondAmount(role(i));
            if (stop >= 0) co.AddCondAmount(role(stop), 1.0 - co.GetCondAmount(role(stop)));
        }

        internal static void Say(CondOwner us, string what)
        {
            if (us != null) us.LogMessage(what, "Neutral", us.strID);
        }

        /// <summary>Fits the valve the crew member carries in that role, at its setting; the loose valve is used up.</summary>
        private static void FitValve(CondOwner us, CondOwner them, Func<int, string> role)
        {
            if (StopOn(them, role) >= 0) return;
            CondOwner valve = Carried(us);
            if (valve == null) { Say(us, (us != null ? us.strName : "Someone") + " carries no working pressure valve to fit."); return; }
            int stop = StopOn(valve, FittingParts.ValveStop);
            if (stop < 0) stop = FittingModel.DefaultStop;
            valve.RemoveFromCurrentHome();
            CrewSim.objInstance.ScheduleCODestruction(valve);
            SetStop(them, role, stop);
            if (reliefs != null) reliefs.Drop();        // the vessel was there all along: only its mark is new
        }

        /// <summary>An undamaged pressure valve the crew member carries, in hand, worn or one container deep.</summary>
        private static CondOwner Carried(CondOwner us)
        {
            if (us == null) return null;
            List<CondOwner> carried = us.GetCOs(true, null);
            if (carried == null) return null;
            foreach (CondOwner c in carried)
            {
                if (c == null) continue;
                if (c.HasCond(FittingParts.ValveMark) && !c.HasCond("IsDamaged")) return c;
                List<CondOwner> deeper = c.GetCOs(true, null);
                if (deeper != null) foreach (CondOwner d in deeper) if (d != null && d.HasCond(FittingParts.ValveMark) && !d.HasCond("IsDamaged")) return d;
            }
            return null;
        }

        /// <summary>Takes a fitted valve off, at the setting it had, into the crew member's hands (or at their feet).</summary>
        private static void RemoveValve(CondOwner us, CondOwner them, Func<int, string> role)
        {
            int stop = StopOn(them, role);
            if (stop < 0) return;
            SetStop(them, role, -1);
            if (reliefs != null) reliefs.Drop();
            CondOwner valve = DataHandler.GetCondOwner(FittingParts.ValveDef(false));
            if (valve == null) return;
            SetStop(valve, FittingParts.ValveStop, stop);
            if (us == null) return;
            CondOwner left = us.AddCO(valve, false, true, false);
            if (left != null && us.ship != null)
            {
                left = us.DropCO(left, false, us.ship);
                if (left != null) us.ship.AddCO(left, true);
            }
        }

        /// <summary>
        /// The refiller's source: the vessel standing on its tile, or one a presenting fitting (a splitter's outlet, a
        /// hose end) puts on that tile.
        /// </summary>
        internal static CondOwner SourceOf(CondOwner refiller) { return Reached(refiller.ship, refiller.GetPos(FittingLayout.Source), FittingModel.Side.Draw); }

        /// <summary>The vessel that something putting gas out on this tile fills: the one standing there, or one a fitting or hose end there leads to.</summary>
        internal static CondOwner Filled(Ship ship, Vector2 at) { return Reached(ship, at, FittingModel.Side.Fill); }

        /// <summary>What the game's own pump would find on this tile for that test, through any fitting there: a vessel, a vent target's outside, or the room. Null for nothing.</summary>
        internal static CondOwner At(Ship ship, Vector2 at, CondTrigger ct, FittingModel.Side side)
        {
            List<CondOwner> found = new List<CondOwner>();
            Push(new Frame { Active = true, Side = side });
            try { ship.GetCOsAtWorldCoords1(at, ct, true, false, found); }
            finally { Pop(); }
            return found.Count > 0 ? found[0] : null;
        }

        private static CondOwner Reached(Ship ship, Vector2 at, FittingModel.Side side)
        {
            CondOwner v = VesselAt(ship, at);
            if (v != null) return v;
            List<CondOwner> found = new List<CondOwner>();
            if (!Ready()) return null;
            Answer(ship, at, port, true, found, side);
            foreach (CondOwner c in found) if (c != null && c.GasContainer != null && !c.HasCond("IsRoom")) return c;
            return null;
        }

        private static CondTrigger anySuit;

        /// <summary>
        /// The bottle in the suit the crew member wears, found as the helmet display finds it (the suit slot, then the
        /// first oxygen bottle in the suit), but whether the suit is switched on or not.
        /// </summary>
        internal static CondOwner SuitBottle(CondOwner us)
        {
            if (us == null || us.compSlots == null) return null;
            if (anySuit == null) anySuit = new CondTrigger { strName = "TIsTsSuitWorn", aReqs = new[] { "IsEVASuit" }, bAND = true };
            CondTrigger eva = anySuit, bottle = DataHandler.GetCondTrigger("TIsFitContainerEVABottle");
            List<CondOwner> suits = us.compSlots.GetCOs("shirt_out", false, eva);
            if (suits == null || suits.Count == 0) return null;
            List<CondOwner> inside = suits[0].GetCOs(false);
            if (inside == null) return null;
            foreach (CondOwner c in inside) if (c != null && bottle.Triggered(c, null, false)) return c;
            return null;
        }

        private static void Refill(CondOwner us, CondOwner refiller)
        {
            CondOwner source = SourceOf(refiller), bottle = SuitBottle(us);
            if (bottle == null) { Say(us, (us != null ? us.strName : "Someone") + " is not wearing a suit with a bottle in it."); return; }
            string why;
            FittingModel.Vessel s = Model(source), b = Model(bottle);
            double mols = FittingModel.Refill(s, b, out why);
            if (why == "not oxygen") { Say(us, "The refiller's lamp shows a crossed bottle: what is under it is not oxygen."); return; }
            if (why != null) { Say(us, "The refiller gives nothing: " + why + "."); return; }
            Dictionary<string, double> give = new Dictionary<string, double>(StringComparer.Ordinal);
            double total = s.Total;
            foreach (KeyValuePair<string, double> g in s.Mols) if (g.Value > 0.0) give[g.Key] = g.Value / total * mols;
            Move(source, bottle, give);
        }
    }

    // ---------------------------------------------------------------- the patches

    /// <summary>The answer for a fitting's tiles, while one of the game's gas lookups is asking.</summary>
    [HarmonyPatch(typeof(Ship), "GetCOsAtWorldCoords1")]
    internal static class FittingLookup
    {
        private static void Postfix(Ship __instance, Vector2 vPos, CondTrigger ct, bool bAllowDocked, List<CondOwner> aOut)
        {
            if (aOut == null || Fittings.Inner) return;
            Fittings.Frame f = Fittings.Top;
            if (f == null || !f.Active) return;
            try
            {
                FittingModel.Side side = f.Side;
                if (f.ByPoint)
                {
                    if ((vPos - f.A).sqrMagnitude < 1e-4f) side = f.Rev ? FittingModel.Side.Fill : FittingModel.Side.Draw;
                    else if ((vPos - f.B).sqrMagnitude < 1e-4f) side = f.Rev ? FittingModel.Side.Draw : FittingModel.Side.Fill;
                    else return;
                }
                Fittings.Answer(__instance, vPos, ct, bAllowDocked, aOut, side);
            }
            catch (Exception e) { Report.Once("A Torchship fitting's lookup failed", e); }
        }
    }

    [HarmonyPatch(typeof(GasPump), "GetA")]
    internal static class FittingPumpIntake
    {
        private static void Prefix(CondOwner ___co, out bool __state) { Fittings.Push(Fittings.ForPump(___co, true)); __state = true; }
        private static Exception Finalizer(bool __state, Exception __exception) { if (__state) Fittings.Pop(); return __exception; }
    }

    [HarmonyPatch(typeof(GasPump), "GetB")]
    internal static class FittingPumpDelivery
    {
        private static void Prefix(CondOwner ___co, out bool __state) { Fittings.Push(Fittings.ForPump(___co, false)); __state = true; }
        private static Exception Finalizer(bool __state, Exception __exception) { if (__state) Fittings.Pop(); return __exception; }
    }

    [HarmonyPatch(typeof(GasPump), "Respire2")]
    internal static class FittingRespire
    {
        // Ad Aspera's suit scrubber may skip the game's Respire2 (a prefix returning false); the frame is pushed and
        // popped by this patch alone, whatever runs between.
        private static void Prefix(CondOwner ___co, JsonGasRespire ___gr, out bool __state) { Fittings.Push(Fittings.ForRespire(___co, ___gr)); __state = true; }
        private static Exception Finalizer(bool __state, Exception __exception) { if (__state) Fittings.Pop(); return __exception; }
    }

    [HarmonyPatch(typeof(Ship), "RemoveGasMass")]
    internal static class FittingThrusterDraw
    {
        private static void Prefix(out bool __state) { Fittings.Push(Fittings.Drawing); __state = true; }
        private static Exception Finalizer(bool __state, Exception __exception) { if (__state) Fittings.Pop(); return __exception; }
    }

    [HarmonyPatch(typeof(Ship), "GetRCSRemain")]
    internal static class FittingThrusterGauge
    {
        private static void Prefix(out bool __state) { Fittings.Push(Fittings.Drawing); __state = true; }
        private static Exception Finalizer(bool __state, Exception __exception) { if (__state) Fittings.Pop(); return __exception; }
    }

    [HarmonyPatch(typeof(Ship), "GetRCSMax")]
    internal static class FittingThrusterMax
    {
        private static void Prefix(out bool __state) { Fittings.Push(Fittings.Drawing); __state = true; }
        // A sleeved tank is full with more in it than the 293 K the game counts by; without this it reads over 100%.
        private static void Postfix(Ship __instance, ref double __result)
        {
            try { if (__instance.LoadState > Ship.Loaded.Shallow) __result += Sleeves.GaugeExtra(__instance); }
            catch (Exception e) { Report.Once("The manoeuvring-gas gauge could not allow for cooling sleeves", e); }
        }
        private static Exception Finalizer(bool __state, Exception __exception) { if (__state) Fittings.Pop(); return __exception; }
    }

    [HarmonyPatch(typeof(Ship), "GetRCSCans")]
    internal static class FittingThrusterCans
    {
        private static void Prefix(out bool __state) { Fittings.Push(Fittings.Drawing); __state = true; }
        private static Exception Finalizer(bool __state, Exception __exception) { if (__state) Fittings.Pop(); return __exception; }
    }

    /// <summary>
    /// The ship status O2 figure: the game counts the first vessel on each air pump input. Behind a fitting it counts
    /// every vessel the pump sees, each once.
    /// </summary>
    [HarmonyPatch(typeof(ShipStatus), "GetO2UnderPump")]
    internal static class FittingO2Gauge
    {
        private static void Prefix(out bool __state) { Fittings.Push(Fittings.Drawing); __state = true; }

        private static void Postfix(CondOwner coPump, CondTrigger ctGasCan, ref Ostranauts.Core.Models.Tuple<double, double> __result)
        {
            try
            {
                if (coPump == null || coPump.ship == null || coPump.mapPoints == null || __result == null) return;
                bool behind = false;
                foreach (KeyValuePair<string, Vector2> p in coPump.mapPoints)
                    if (p.Key.IndexOf("GasInput", StringComparison.Ordinal) >= 0 && Fittings.Touches(coPump.ship, coPump.GetPos(p.Key))) behind = true;
                if (!behind) return;
                double o2 = 0.0, inputs = 0.0;
                List<CondOwner> seen = new List<CondOwner>();
                foreach (KeyValuePair<string, Vector2> p in coPump.mapPoints)
                {
                    if (p.Key.IndexOf("GasInput", StringComparison.Ordinal) < 0) continue;
                    List<CondOwner> here = new List<CondOwner>();
                    coPump.ship.GetCOsAtWorldCoords1(coPump.GetPos(p.Key), ctGasCan, true, false, here);
                    bool any = false;
                    foreach (CondOwner c in here)
                    {
                        if (c == null || c.GasContainer == null || seen.Contains(c)) continue;
                        seen.Add(c);
                        double kg = GasContainer.GetGasMass("O2", c.GetCondAmount("StatGasMolO2"));
                        o2 += kg;
                        if (kg > 0.0) any = true;
                    }
                    if (any) inputs++;
                }
                __result.Item1 = o2;
                __result.Item2 = inputs;
            }
            catch (Exception e) { Report.Once("Torchship's O2 count through fittings failed", e); }
        }

        private static Exception Finalizer(bool __state, Exception __exception) { if (__state) Fittings.Pop(); return __exception; }
    }

    /// <summary>The L-pump's 300 kPa ceiling, and a pressure valve fitted to a pump as regulator or on its intake.</summary>
    [HarmonyPatch(typeof(GasPump), "Pump")]
    internal static class FittingPumpLimits
    {
        private static bool Prefix(GasPump __instance, CondOwner ___co, JsonGasRespire ___gr, ref float fCoeff)
        {
            try { return Fittings.PumpMay(__instance, ___co, ___gr, ref fCoeff); }
            catch (Exception e) { Report.Once("Torchship's pump limits failed", e); return true; }
        }
    }
}
