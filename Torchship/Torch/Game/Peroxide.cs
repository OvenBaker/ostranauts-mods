using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using AdAspera;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The peroxide generator at work. To the game it is a producer as its RTG and reactors are: it holds a little StatPower,
    /// which the game's own power code gives to whatever draws on its conduit and shares among the batteries there. We only
    /// put that power in, and take the peroxide for it out of the tank (Settle). It is brought up to the present whenever
    /// the game runs it, or something draws on it after a gap, so a gap of any length comes out right whichever is first.
    /// The rules and sums are PeroxideModel's; the condenser's radiator is found by Coolant.
    /// </summary>
    internal static class Peroxide
    {
        /// <summary>A running generator's account, from when it was started or the ship was loaded. Nothing in it needs saving.</summary>
        private sealed class State
        {
            internal double Last = double.NaN;          // the game time it is worked up to
            internal double Banked;                     // kWh made in a time skip and not yet put into the generator
            internal double Made, Held;                 // kWh put in since the game last ran it, and what it held then
            internal double Ran = double.NaN;           // when that was
            internal double Taken;                      // W the network took, lately
            internal double Offer;                      // until when what it made in a gap stays on offer
            internal string Why;                        // why it cannot run, or null
            internal double Share;                      // of the flow, recovered in the last step
            internal string Limit, Oxygen, Water;       // why the share is not more; where the oxygen and the water went, or null if into a tank
        }

        private const double Steady = 60.0;             // s: a longer gap gives no heat to a room (Ad Aspera takes the ship to have been steady through one)
        private const double Behind = 2.0;              // s: a generator this far behind is brought up to date before anything draws on it

        private static readonly ConditionalWeakTable<CondOwner, State> States = new ConditionalWeakTable<CondOwner, State>();
        private static readonly HashSet<CondOwner> Running = new HashSet<CondOwner>();
        private static readonly List<CondOwner> Stopping = new List<CondOwner>();
        private static readonly KeptList parts = new KeptList(new CondTrigger { strName = "TIsTsPeroxidePart", aReqs = new[] { PeroxideParts.AnyPart, "IsInstalled" }, aForbids = new[] { "IsDamaged" }, bAND = true });
        private static readonly CondTrigger tanks = new CondTrigger { strName = "TIsTsPeroxideTankAny", aReqs = new[] { PeroxideParts.TankMark }, aForbids = new string[0], bAND = true };

        private static bool Runs(CondOwner generator) { return generator != null && generator.strCODef == PeroxideParts.Generator("On"); }

        // ---------------------------------------------------------------- what stands where

        /// <summary>The peroxide tank a generator or an intake (user) stands against, whole or not, or null.</summary>
        internal static CondOwner Tank(CondOwner user)
        {
            List<CondOwner> here = new List<CondOwner>();
            user.ship.GetCOsAtWorldCoords1(user.GetPos(PeroxideParts.Feed), tanks, false, false, here);
            return here.Find(c => c != null && c.HasCond("IsInstalled"));
        }

        /// <summary>Whether a conduit lies at the generator's power outlet, by the mark the game follows from tile to tile.</summary>
        private static bool Wired(CondOwner generator)
        {
            Vector2 at = generator.GetPos(PeroxideParts.Outlet);
            Tile tile = generator.ship.GetTileAtWorldCoords1(at.x, at.y, true);
            return tile != null && tile.coProps != null && tile.coProps.HasCond("IsPowerPath");
        }

        /// <summary>Why the generator cannot run, or null.</summary>
        private static string Fault(CondOwner generator, out CondOwner tank)
        {
            tank = Tank(generator);
            Ship ship = generator.ship;
            Vector2 vent = generator.GetPos(PeroxideParts.Vent);
            Room room = ship.GetRoomAtWorldCoords1(vent, false);
            Tile tile = ship.GetTileAtWorldCoords1(vent.x, vent.y, true);
            if (room != null && !room.Void || tile != null && tile.IsShipTileOrSub && (tile.IsWall || tile.IsPortal || tile.IsFixture || !tile.bPassable)) return RowText.ExhaustBlocked;
            if (tank == null) return RowText.NoTank;
            if (tank.HasCond("IsDamaged")) return RowText.TankBroken;
            return tank.GetCondAmount(PeroxideParts.Fuel) > 0.0 ? null : RowText.TankEmpty;
        }

        /// <summary>Which condenser works for which generator on this ship.</summary>
        private static Dictionary<string, string> Pairs(Ship ship, List<CondOwner> cos)
        {
            List<CoolantModel.Part> condensers = new List<CoolantModel.Part>(), generators = new List<CoolantModel.Part>();
            foreach (CondOwner co in cos)
            {
                bool generator = co.HasCond(PeroxideParts.GeneratorMark);
                CoolantParts.Kind kind = PeroxideParts.Body;
                if (!generator && !CoolantParts.Fitted.TryGetValue(co.strCODef, out kind)) continue;        // a tank
                List<Vector2> tiles = new List<Vector2>(Coolant.Row(co, kind, kind.WallRow));
                tiles.AddRange(Coolant.Row(co, kind, kind.WallRow + 1));
                CoolantModel.Cell[] cells = Array.ConvertAll(tiles.ToArray(), at => { int t = ship.GetTileIndexAtWorldCoords1(at); return new CoolantModel.Cell(t % ship.nCols, t / ship.nCols); });
                (generator ? generators : condensers).Add(new CoolantModel.Part { Id = co.strID, Tiles = cells });
            }
            return PeroxideModel.Pairs(condensers, generators);
        }

        private static CondOwner CondenserOf(CondOwner generator)
        {
            List<CondOwner> cos = parts.On(generator.ship);
            foreach (KeyValuePair<string, string> p in Pairs(generator.ship, cos)) if (p.Value == generator.strID) return cos.Find(c => c.strID == p.Key);
            return null;
        }

        private static CondOwner GeneratorOf(CondOwner condenser)
        {
            List<CondOwner> cos = parts.On(condenser.ship);
            string id;
            return Pairs(condenser.ship, cos).TryGetValue(condenser.strID, out id) ? cos.Find(c => c.strID == id) : null;
        }

        /// <summary>
        /// Where the condenser's oxygen goes: the vessel on the tile in front of it, or one a hose or fitting there leads to
        /// (Fittings' rules for something that fills). It has to be empty or hold oxygen. space: kg it still takes at its rating.
        /// </summary>
        private static CondOwner Receiver(CondOwner condenser, out double space, out string why)
        {
            space = 0.0;
            Vector2 at = condenser.GetPos("use");
            CondOwner v = Fittings.Filled(condenser.ship, at);
            why = v == null ? RowText.NoVessel : null;
            if (v == null) return null;
            FittingModel.Vessel m = Fittings.Model(v);
            double total = m.Total;
            if (total > 1.0 && m.Of("O2") / total < PeroxideModel.OxygenPure) { why = RowText.OtherGas; return null; }
            space = Math.Max(0.0, m.Rating * m.Volume / (FittingModel.R * m.Temp) - total) * FittingModel.Molar("O2");
            why = space > 0.0 ? null : RowText.VesselFull;
            return v;
        }

        // ---------------------------------------------------------------- running

        /// <summary>Runs a generator for this long, whatever the length: fuel, power, oxygen, water, heat and the ship's mass.</summary>
        private static void Step(CondOwner co, State s, double seconds)
        {
            CondOwner tank;
            s.Why = Fault(co, out tank);
            s.Share = 0.0;
            if (s.Why != null) return;
            CondOwner condenser = CondenserOf(co), receiver = null;
            double space = 0.0, room = 0.0;
            List<KeyValuePair<CondOwner, double>> tanks = null;
            Room into = null;
            s.Limit = RowText.NoCondenser;
            s.Oxygen = "";
            if (condenser != null)
            {
                s.Share = PeroxideModel.Share(Shed(condenser, out s.Limit, out into));
                receiver = Receiver(condenser, out space, out s.Oxygen);
                tanks = WaterTanks.WithRoom(co.ship, out s.Water);
                foreach (KeyValuePair<CondOwner, double> t in tanks) room += t.Value;
            }
            PeroxideModel.Run r = PeroxideModel.Step(seconds, tank.GetCondAmount(PeroxideParts.Fuel), s.Share, space, room);
            tank.AddCondAmount(PeroxideParts.Fuel, -r.Burnt);
            TorchDrive.FuelChanged(co.ship, -r.Burnt);
            s.Banked += r.KWh;
            if (r.OxygenKept > 0.0) receiver.GasContainer.AddGasMols("O2", r.OxygenKept / FittingModel.Molar("O2"));
            if (r.WaterKept > 0.0) WaterTanks.Fill(tanks, r.WaterKept);
            if (seconds > Steady) return;
            Sky.Give(co.ship.GetRoomAtWorldCoords1(co.GetPos("use"), false), co.ship, r.RoomHeat);
            if (into != null) Sky.Give(into, co.ship, r.RadiatorHeat);
        }

        /// <summary>What the condenser's radiator sheds at the condenser's temperature, in watts, by Ad Aspera's own sums; what holds it back; and the room it stands in, if it is in one.</summary>
        private static double Shed(CondOwner condenser, out string limit, out Room room)
        {
            double area;
            room = null;
            Radiators.Place place = Coolant.Condensing(condenser, out area, out limit);
            if (place == null) return 0.0;
            if (!Sky.Known) { limit = RowText.NoSums; return 0.0; }
            Ship ship = condenser.ship;
            Vector2 at = (place.Tiles[0] + place.Tiles[place.Tiles.Length - 1]) * 0.5f;
            Room here = ship.GetRoomAtWorldCoords1(at, false);
            double watts;
            if (here != null && !here.Void && here.CO != null)
            {
                room = here;
                watts = PeroxideModel.ShedsIndoors(here.CO.GetCondAmount("StatGasPressure"), here.CO.GetCondAmount("StatGasTemp"));
                limit = RowText.Indoors;
            }
            else
            {
                area *= Sky.Area;
                double view = Radiators.View(ship, place), sun = Sky.Sunlight(ship, place, at) * area, sink, film, air;
                Sky.Air(ship, out sink, out film, out air);
                watts = PeroxideModel.Sheds(area, view, sun, sink, film * area, air);
                limit = sun > 0.0 ? RowText.InSun : air > 0.0 ? RowText.InWarmAir : view < 0.995 ? RowText.Blocked : RowText.AtLimit;
            }
            if (watts >= PeroxideModel.MostHeat) limit = RowText.TheMost;
            return watts;
        }

        /// <summary>Brings a running generator up to now, and puts what it made into it for the network to take.</summary>
        private static void Settle(CondOwner co, State s)
        {
            double now = co.Clock.Epoch;
            if (double.IsNaN(s.Last)) s.Last = now;
            if (now > s.Last)
            {
                double seconds = now - s.Last;
                s.Last = now;
                Step(co, s, seconds);
                s.Offer = Math.Max(s.Offer, now + PeroxideModel.Offered(seconds));
            }
            if (!(s.Banked > 0.0)) return;
            co.AddCondAmount("StatPower", s.Banked);
            s.Made += s.Banked;
            s.Banked = 0.0;
        }

        private static State Of(CondOwner co) { return States.GetOrCreateValue(co); }

        /// <summary>The game is about to run this generator: it shares out what the generator holds, straight after this.</summary>
        private static void Ran(CondOwner co)
        {
            State s = Of(co);
            Running.Add(co);
            Settle(co, s);
            double held = co.GetCondAmount("StatPower"), now = co.Clock.Epoch, ready = PeroxideModel.Ready(held, s.Made, now < s.Offer);
            if (now > s.Ran) s.Taken += (Math.Max(0.0, s.Held + s.Made - held) * 3.6e6 / (now - s.Ran) - s.Taken) * 0.3;
            if (ready != held) co.SetCondAmount("StatPower", ready);
            // Stopped only once it has stood a whole run with nothing made, so that what it made last is there for all to take.
            if (s.Why != null && s.Made == 0.0 && now >= s.Offer && !Stopping.Contains(co)) Stopping.Add(co);
            s.Held = ready;
            s.Made = 0.0;
            s.Ran = now;
        }

        private static double next;

        /// <summary>Every frame: stops the generators that have run dry. Once a second: lights the condensers that are at work, and puts out the others.</summary>
        internal static void Tick()
        {
            if (PeroxideParts.Made == 0 || CrewSim.system == null) return;
            foreach (CondOwner co in Stopping) if (co != null && !co.bDestroyed && Runs(co)) Switch(co, false);
            Stopping.Clear();
            GasStream.Tick(Time.realtimeSinceStartup >= next);
            if (Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + 1f;
            Running.RemoveWhere(c => c == null || c.bDestroyed);
            foreach (Ship ship in CrewSim.system.GetAllLoadedShips())
            {
                if (ship == null || ship.bDestroyed || ship.LoadState < Ship.Loaded.Full) continue;
                foreach (CondOwner co in parts.On(ship))
                {
                    if (!co.HasCond(PeroxideParts.CondenserMark)) continue;
                    double area;
                    string missing;
                    bool works = Runs(GeneratorOf(co)) && Coolant.Condensing(co, out area, out missing) != null;
                    if (works != (co.strCODef == PeroxideParts.Condenser("On"))) Become(co, PeroxideParts.Condenser(works ? "On" : "Off"));
                }
            }
        }

        private static CondOwner Become(CondOwner co, string def)
        {
            CondOwner neu = DataHandler.GetCondOwner(def, co.strID);
            if (neu != null) co.ModeSwitch(neu, co.tf.position);
            return neu;
        }

        private static CondOwner Switch(CondOwner co, bool on)
        {
            co.ZeroCondAmount("StatPower");
            Running.Remove(co);
            return Become(co, PeroxideParts.Generator(on ? "On" : "Off"));
        }

        /// <summary>The lever has been pulled, or pushed back.</summary>
        internal static void Done(Interaction ia)
        {
            CondOwner co = ia.objThem, tank;
            if (co == null || co.ship == null) return;
            if (ia.strName.StartsWith(PeroxideParts.Switch, StringComparison.Ordinal)) { co.SetCondAmount(CoolantParts.OffMark, ia.strName == PeroxideParts.Switch + "Off" ? 1.0 : 0.0); return; }        // the game shuts it down, or starts it, within a second
            bool start = ia.strName == PeroxideParts.Action + "Start";
            if (start == Runs(co)) return;
            string why = start ? Fault(co, out tank) : null;
            if (why != null) { Fittings.Say(ia.objUs, "The generator will not start: " + why + "."); return; }
            CondOwner now = Switch(co, start);
            if (now != null) ia.objThem = now;
        }

        // ---------------------------------------------------------------- the info panel

        internal static Radiators.Row Row(string label, string help, Func<string> value) { return new Radiators.Row { Label = label, Help = help, Value = value }; }

        /// <summary>What a condenser puts on its radiator now, in watts.</summary>
        internal static double Heat(CondOwner condenser) { State s = At(GeneratorOf(condenser)); return s == null ? 0.0 : s.Share * PeroxideModel.Burn * PeroxideModel.RecoveryHeat; }

        /// <summary>A running generator's account, or null for one that is stopped, or cannot run.</summary>
        private static State At(CondOwner generator) { State s = Runs(generator) ? Of(generator) : null; return s != null && s.Why == null ? s : null; }

        private static string Recovered(State s) { return s == null ? RowText.Nothing : RowText.Recovered(s.Share, s.Limit); }
        private static string OxygenGoes(State s) { return Goes(s, PeroxideModel.Oxygen, RowText.Vessel, s?.Oxygen); }
        private static string WaterGoes(State s) { return Goes(s, PeroxideModel.Water, RowText.ShipsTanks, s?.Water); }
        private static string Goes(State s, double part, string into, string lost)
        {
            if (s == null || !(s.Share > 0.0)) return RowText.Nothing;
            double kg = s.Share * PeroxideModel.Burn * part * 3600.0;
            return lost == null ? RowText.Kept(kg, into) : RowText.Lost(kg, lost);
        }

        private const string RecoveredHelp = "The share of the exhaust the condenser takes, and what keeps it from being more. It takes what its radiator can cool, a fifth at most, and never needs setting. Sunlight on the radiator, warm air round it, or hull and other radiators in its view leave it less to give. Radiator's own limit: nothing is in its way, and a larger one would do more. Sums not found: this Ad Aspera is not one it can work with.";
        private const string OxygenHelp = "Oxygen the condenser gets back. It fills the vessel in front of it, up to the vessel's rating, if that is empty or holds oxygen. Lost, it goes overboard: no vessel stands there, or it is full, or holds another gas.";
        private const string WaterHelp = "Water the condenser gets back. With the Ship's Water mod it goes into the ship's drinking water tanks, wherever they stand. Without that mod, or with no room in them, it is lost overboard.";

        internal static IEnumerable<Radiators.Row> Rows(CondOwner co)
        {
            if (co != null && Electrojets.Is(co)) return Electrojets.Rows(co);
            if (co != null && Electrojets.IsHeater(co)) return Electrojets.HeaterRows(co);
            if (co == null || !co.HasCond(PeroxideParts.AnyPart) || co.HasCond("IsDamaged")) return null;
            if (co.HasCond(PeroxideParts.CondenserMark))
                return new[]
                {
                    Row("Generator", "The generator whose steam pipe it is bolted to. The pipe leaves a generator's left side, seen with the wall at the top: the condenser stands directly there, on the same wall and turned the same way.", () => { CondOwner g = GeneratorOf(co); return g == null ? RowText.NotJoined : Runs(g) ? RowText.Running : RowText.Stopped; }),
                    Row("Recovered", RecoveredHelp, () => Recovered(At(GeneratorOf(co)))),
                    Row("Oxygen", OxygenHelp, () => OxygenGoes(At(GeneratorOf(co)))),
                    Row("Water", WaterHelp, () => WaterGoes(At(GeneratorOf(co)))),
                };
            if (co.HasCond(PeroxideParts.IntakeMark)) return GasStream.IntakeRows(co);
            if (co.HasCond(PeroxideParts.TankMark))
                return new[] { Row("Holds", "What is in it, and how long that runs a generator.", () => Left(co)) };
            CondOwner tank;
            return new[]
            {
                Row("Generator", "Whether it runs, and if it cannot, why. Its lever is in its menu.", () => { string why = Fault(co, out tank); return why ?? (Runs(co) ? RowText.Running : RowText.Ready); }),
                Row("Output", "What it makes, and how much of that the network takes. With its batteries full the rest is lost, and it burns the same.", () => { State s = At(co); return s == null ? RowText.Watts(0.0) : RowText.Output(PeroxideModel.FullWatts, Math.Min(PeroxideModel.FullWatts, s.Taken)); }),
                Row("Conduit", "Its power goes into a conduit in the wall tile behind its cable box, at its right end, seen with the wall at the top. Without one it runs, and all of its power is lost.", () => Wired(co) ? RowText.Connected : RowText.NoConduit),
                Row("Peroxide", "What is left in the tank against it, and how long that lasts.", () => { CondOwner t = Tank(co); return t == null ? RowText.NoTank : Left(t); }),
                Row("Recovered", RecoveredHelp, () => Recovered(At(co))),
                Row("Oxygen", OxygenHelp, () => OxygenGoes(At(co))),
                Row("Water", WaterHelp, () => WaterGoes(At(co))),
            };
        }

        private static string Left(CondOwner tank) { double kg = tank.GetCondAmount(PeroxideParts.Fuel); return RowText.Left(kg, PeroxideModel.Hours(kg)); }

        // ---------------------------------------------------------------- the refuel kiosk

        private static readonly CondTrigger fittedTanks = new CondTrigger { strName = "TIsTsPeroxideTankFitted", aReqs = new[] { PeroxideParts.TankMark, "IsInstalled" }, aForbids = new[] { "IsDamaged" }, bAND = true };

        /// <summary>Every fitted peroxide tank that is whole, those a generator or an intake feeds from first, each once.</summary>
        internal static void Fillable(Ship ship, List<StationFill.Tank> row)
        {
            HashSet<CondOwner> feeds = new HashSet<CondOwner>();
            foreach (CondOwner co in parts.On(ship)) if (co.HasCond(PeroxideParts.GeneratorMark) || co.HasCond(PeroxideParts.IntakeMark)) feeds.Add(Tank(co));
            foreach (CondOwner co in ship.GetICOs1(fittedTanks, false, false, true))
                if (co != null) row.Add(new StationFill.Tank { Co = co, Cap = PeroxideModel.TankFull, Aboard = co.GetCondAmount(PeroxideParts.Fuel), Tier = feeds.Contains(co) ? 0 : 1 });
        }

        internal static void Fill(CondOwner tank, double kg)
        {
            tank.AddCondAmount(PeroxideParts.Fuel, kg);
            TorchDrive.FuelChanged(tank.ship, kg);
        }

        // ---------------------------------------------------------------- the game's side

        [HarmonyPatch(typeof(Powered), "Run")]
        internal static class RunPatch
        {
            private static void Prefix(Powered __instance)
            {
                JsonPowerInfo pi = __instance.jsonPI;
                if (pi == null || pi.strName != PeroxideParts.Power) return;
                try { CondOwner co = __instance.CO; if (co != null && co.ship != null && Runs(co)) Ran(co); }
                catch (Exception e) { Report.Once("A peroxide generator failed", e); }
            }
        }

        /// <summary>Something draws on these sources. After a long gap the generator may not have had its turn yet: then it takes it first.</summary>
        [HarmonyPatch(typeof(Powered), "GatherPower")]
        internal static class GatherPatch
        {
            private static void Prefix(List<CondOwner> aCOs)
            {
                if (Running.Count == 0 || aCOs == null) return;
                try
                {
                    foreach (CondOwner co in aCOs)
                    {
                        if (co == null || !Running.Contains(co) || co.ship == null) continue;
                        State s = Of(co);
                        if (s.Banked > 0.0 || co.Clock.Epoch - s.Last > Behind) Settle(co, s);
                    }
                }
                catch (Exception e) { Report.Once("A peroxide generator failed", e); }
            }
        }

        /// <summary>The game weighs what is stored aboard: gas, heavy water and helium-3 in tanks. Peroxide is counted with them.</summary>
        [HarmonyPatch(typeof(Ship), "RebuildFluidMass")]
        internal static class MassPatch
        {
            private static void Postfix(Ship __instance, ref double ____fluidMass)
            {
                if (PeroxideParts.Made == 0) return;
                try { foreach (CondOwner co in __instance.GetCOs(tanks, true, false, true)) if (co != null) ____fluidMass += co.GetCondAmount(PeroxideParts.Fuel); }
                catch (Exception e) { Report.Once("The peroxide aboard could not be weighed", e); }
            }
        }

        /// <summary>A wreck's peroxide is gone, or as good as: at most a twentieth of what the ship carried.</summary>
        [HarmonyPatch(typeof(Ship), "BreakIn")]
        internal static class WreckPatch
        {
            private static void Postfix(Ship __instance)
            {
                if (PeroxideParts.Made == 0) return;
                try
                {
                    foreach (CondOwner co in __instance.GetCOs(tanks, true, false, true))
                        if (co != null && co.HasCond(PeroxideParts.Fuel)) Fill(co, -co.GetCondAmount(PeroxideParts.Fuel) * UnityEngine.Random.Range(0.95f, 1f));
                }
                catch (Exception e) { Report.Once("Draining a wreck's peroxide failed", e); }
            }
        }

        /// <summary>
        /// A time skip, which Ad Aspera works through a minute at a time before the game moves the clock: the generators on
        /// that ship run with it, so their heat, their oxygen and their radiators' go with everything else's. What they
        /// make waits until the clock has moved. A skip it does not work through comes out as one long step instead.
        /// </summary>
        [HarmonyPatch(typeof(TimeSkip), "Run")]
        internal static class SkippedShip
        {
            internal static Ship Ship;
            private static void Prefix(Ship ship) { Ship = ship; }
            private static void Postfix() { Ship = null; }
        }

        [HarmonyPatch(typeof(TimeSkip), "Tick")]
        internal static class SkippedStep
        {
            private static void Postfix()
            {
                if (SkippedShip.Ship == null || PeroxideParts.Made == 0) return;
                try
                {
                    foreach (CondOwner co in parts.On(SkippedShip.Ship))
                    {
                        if (!Runs(co)) continue;
                        State s = Of(co);
                        Running.Add(co);
                        if (double.IsNaN(s.Last)) s.Last = co.Clock.Epoch;
                        s.Last += TimeSkip.Step;
                        Step(co, s, TimeSkip.Step);
                    }
                }
                catch (Exception e) { Report.Once("A peroxide generator failed in a time skip", e); }
            }
        }

        /// <summary>
        /// Ad Aspera's own sunlight, outside air and room heat, which it does not offer other mods: looked up by name, all or
        /// nothing. Without them the condenser recovers nothing and says so, and the generator runs but warms no room.
        /// </summary>
        internal static class Sky
        {
            private delegate bool Towards(Ship ship, out double x, out double y, out double au, out string shade);
            private delegate bool Landed(Ship ship, out double up, out string ground);
            private static readonly Towards direction;
            private static readonly Landed grounded;
            private static readonly Func<Ship, Vector3, double, double, bool> exposed;
            private static readonly Func<Ship, object> outside;
            private static readonly Action<Room, Ship, double> give;
            private static readonly FieldInfo any, sink, film, driving, surveyed, boundary;
            private static readonly Func<Ship, object> geometry;
            private static readonly Func<CondOwner, double> wallTemp;
            private static readonly Func<Room, Ship, double> wallHeat;
            private static readonly Func<double, double> convection;
            private static readonly ConfigEntry<bool> walled;
            private static readonly double airHeat, deckArea, wallArea, longest;
            private static readonly ConfigEntry<float> area, absorb;
            private static readonly ConfigEntry<bool> sunny;
            private static readonly double flux;

            internal static readonly bool Known;
            /// <summary>What was not found (for the log and the tests).</summary>
            internal static readonly string Missing;

            static Sky()
            {
                try
                {
                    Assembly aa = typeof(Radiators).Assembly;
                    Type sun = aa.GetType("AdAspera.Sun", true), air = aa.GetType("AdAspera.Outside", true), state = air.GetNestedType("State", Any), plugin = aa.GetType("AdAspera.Plugin", true);
                    direction = (Towards)Delegate.CreateDelegate(typeof(Towards), sun, "Direction");
                    grounded = (Landed)Delegate.CreateDelegate(typeof(Landed), sun, "Grounded");
                    exposed = (Func<Ship, Vector3, double, double, bool>)Delegate.CreateDelegate(typeof(Func<Ship, Vector3, double, double, bool>), sun, "Exposed");
                    flux = (double)Field(sun, "FluxAtOneAU").GetRawConstantValue();
                    outside = (Func<Ship, object>)Delegate.CreateDelegate(typeof(Func<Ship, object>), air.GetMethod("For", Any));
                    any = Field(state, "Any"); sink = Field(state, "Sink"); film = Field(state, "Film"); driving = Field(state, "Driving");
                    give = (Action<Room, Ship, double>)Delegate.CreateDelegate(typeof(Action<Room, Ship, double>), aa.GetType("AdAspera.Equipment", true), "Give");
                    area = (ConfigEntry<float>)Field(plugin, "RadiatorArea").GetValue(null);
                    absorb = (ConfigEntry<float>)Field(plugin, "RadiatorAbsorb").GetValue(null);
                    sunny = (ConfigEntry<bool>)Field(plugin, "SunEnabled").GetValue(null);
                    Type rooms = aa.GetType("AdAspera.RoomThermal", true), heat = aa.GetType("AdAspera.Heat", true);
                    geometry = (Func<Ship, object>)Delegate.CreateDelegate(typeof(Func<Ship, object>), rooms, "Geometry");
                    surveyed = Field(rooms.GetNestedType("ShipGeo", Any), "Geo"); boundary = Field(rooms.GetNestedType("RoomGeo", Any), "Boundary");
                    wallTemp = (Func<CondOwner, double>)Delegate.CreateDelegate(typeof(Func<CondOwner, double>), rooms, "StructureTemp");
                    wallHeat = (Func<Room, Ship, double>)Delegate.CreateDelegate(typeof(Func<Room, Ship, double>), rooms, "StructureCapacity");
                    convection = (Func<double, double>)Delegate.CreateDelegate(typeof(Func<double, double>), heat, "Convection");
                    walled = (ConfigEntry<bool>)Field(plugin, "WallsEnabled").GetValue(null);
                    airHeat = (double)Field(heat, "Cv").GetRawConstantValue(); longest = (double)Field(heat, "LongestStep").GetRawConstantValue();
                    deckArea = (double)Field(rooms, "DeckArea").GetRawConstantValue(); wallArea = (double)Field(rooms, "WallArea").GetRawConstantValue();
                    Known = true;
                }
                catch (Exception e)
                {
                    Missing = e.Message;
                    if (Plugin.Log != null) Plugin.Log.LogError("The peroxide condenser cannot work: Ad Aspera's sunlight, air and room heat were not found. " + e.Message);
                }
            }

            private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            private static FieldInfo Field(Type type, string name) { FieldInfo f = type.GetField(name, Any); if (f == null) throw new MissingFieldException(type.Name, name); return f; }

            /// <summary>The player's own scale for every radiator (Ad Aspera's RadiatorArea).</summary>
            internal static double Area { get { return area.Value; } }

            /// <summary>Sunlight a radiator soaks up, watts for each square metre, as Ad Aspera has it for a cooler's.</summary>
            internal static double Sunlight(Ship ship, Radiators.Place place, Vector2 at)
            {
                double x, y, au, up;
                string shade, ground;
                if (!sunny.Value || !direction(ship, out x, out y, out au, out shade) || shade != null) return 0.0;
                double facing;
                if (grounded(ship, out up, out ground)) facing = Math.Max(0.0, up);        // landed: on the upper hull, open to the sky
                else
                {
                    facing = place.Facing.x * x + place.Facing.y * y;
                    if (facing <= 0.01 || !exposed(ship, new Vector3(at.x, at.y, 0f), x, y)) return 0.0;
                }
                return absorb.Value * flux / (au * au) * facing;
            }

            /// <summary>The air outside: the sky a radiator glows at (K), its pull (W/K for a square metre) and its temperature (K). All 0 in vacuum.</summary>
            internal static void Air(Ship ship, out double sinkK, out double filmW, out double airK)
            {
                object s = outside(ship);
                bool there = (bool)any.GetValue(s);
                sinkK = there ? (double)sink.GetValue(s) : 0.0;
                filmW = there ? (double)film.GetValue(s) : 0.0;
                airK = there ? (double)driving.GetValue(s) : 0.0;
            }

            /// <summary>What it takes to warm the room by a degree, J: its air, and its walls and deck where Ad Aspera warms those.</summary>
            internal static void Holds(Room room, Ship ship, out double air, out double walls)
            {
                air = walls = 0.0;
                if (!Known || room == null || room.CO == null) return;
                double mols;
                GasContainer gas = room.CO.GasContainer;
                if (gas != null && gas.mapGasMols1.TryGetValue("StatGasMolTotal", out mols)) air = mols * airHeat;
                if (walled.Value) walls = wallHeat(room, ship);
            }
            /// <summary>The temperature of a room's walls and deck, K.</summary>
            internal static double Walls(CondOwner room) { return Known ? wallTemp(room) : RingModel.RoomStart + 273.15; }

            internal static void Give(Room room, Ship ship, double joules) { if (Known && room != null) give(room, ship, joules); }

            /// <summary>
            /// The same for heat that came evenly over a step this long. Ad Aspera puts it all into the air at once, which in a
            /// long step is a spike nobody would have felt; so the walls get what they would have by the end of it. Ad Aspera
            /// evens out what was there before, but not over a gap it takes for a time skip: then that is done here too.
            /// </summary>
            internal static void Give(Room room, Ship ship, double joules, double seconds)
            {
                CondOwner co = Known && room != null && !room.Void ? room.CO : null;
                GasContainer gas = co != null ? co.GasContainer : null;
                double mols = 0.0, pressure = co != null ? co.GetCondAmount("StatGasPressure") : 0.0, above = 0.0;
                bool shared = gas != null && walled.Value && gas.mapGasMols1.TryGetValue("StatGasMolTotal", out mols) && mols > 1e-6 && pressure > 1.0;
                if (shared && seconds > longest) above = co.GetCondAmount("StatGasTemp") + gas.fDGasTemp - wallTemp(co);
                Give(room, ship, joules);
                if (!shared) return;
                System.Collections.IDictionary all = (System.Collections.IDictionary)surveyed.GetValue(geometry(ship));
                object walls = co.strID != null ? all[co.strID] : null;
                double film = convection(pressure) * ((room.aTiles != null ? room.aTiles.Count : 0) * deckArea + (walls != null ? (int)boundary.GetValue(walls) : 0) * wallArea);
                double air = mols * airHeat, structure = wallHeat(room, ship), moved = ElectrojetModel.ToWalls(joules, above, air, structure, film, seconds);
                gas.fDGasTemp -= moved / air;
                co.SetCondAmount("StatSolidTemp", wallTemp(co) + moved / structure);
            }
        }
    }
}
