using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace AdAspera
{
    /// <summary>
    /// For other mods: insulating jackets with a cooling head on gas vessels (Torchship's cooling sleeve). Ad Aspera
    /// itself fits none, and a vessel nobody has fitted one to is worked out exactly as before.
    ///
    /// The other mod says which vessel wears a jacket and what is on it, and says it again whenever that changes; nothing
    /// here is saved. Ad Aspera does the rest wherever it works the vessel out, in play and in a time skip:
    /// the jacket's conductance in place of the bare surface; the head's cooling, down to its set point, while the head
    /// is powered; what it takes out goes into the room, and the electricity with it, as any equipment's does; and a
    /// station fills a vessel whose head is running at its set point, instead of warming it to the room's temperature.
    ///
    /// Where the heat goes: the room's air; its walls and deck if there is no air; in the open, the hull the vessel
    /// stands on, which is taken to be at the ship's surroundings' temperature and too big to notice.
    /// </summary>
    public static class TankJackets
    {
        public sealed class Jacket
        {
            /// <summary>The installed thing with the cooling head: the head runs while this is powered.</summary>
            public CondOwner Head { get; internal set; }
            /// <summary>W/K through the jacket; W of cooling at most; W of electricity at most; the temperature it cools to, K.</summary>
            public double Conductance { get; internal set; }
            public double HeadWatts { get; internal set; }
            public double HeadPower { get; internal set; }
            public double SetPoint { get; internal set; }

            /// <summary>Readings from the vessel's last step, in watts: heat taken out, electricity for it, heat leaking in.</summary>
            public double Cooling { get; internal set; }
            public double Electric { get; internal set; }
            public double Leak { get; internal set; }

            internal CondOwner Vessel;

            /// <summary>The head has power and is switched on.</summary>
            public bool Running { get { return Head != null && !Head.bDestroyed && Head.HasCond("IsPowered") && !Head.HasCond("IsOverrideOff") && !Head.HasCond("IsDamaged"); } }

            /// <summary>One step; returns the kelvin the vessel's outer body gains.</summary>
            internal double Step(Room room, bool inRoom, double outer, double capacity, double dt)
            {
                Ship ship = Vessel.ship;
                double around = 0.0, aroundCapacity = double.PositiveInfinity, n = 0.0;
                bool air = false, structure = false;
                if (inRoom)
                {
                    room.CO.GasContainer.mapGasMols1.TryGetValue("StatGasMolTotal", out n);
                    double t = room.CO.GetCondAmount("StatGasTemp") + room.CO.GasContainer.fDGasTemp;
                    air = n > 1e-6 && t > 1.0 && room.CO.GetCondAmount("StatGasPressure") > 1.0;
                    if (air) { around = t; aroundCapacity = n * Heat.Cv; }
                    else if (Plugin.WallsEnabled.Value) { structure = true; around = RoomThermal.StructureTemp(room.CO); aroundCapacity = RoomThermal.StructureCapacity(room, ship); }
                }
                if (!air && !structure) around = RoomThermal.Ambient(ship);
                JacketModel.Result r = JacketModel.Step(outer, capacity, around, aroundCapacity, Conductance, Running ? HeadWatts : 0.0, HeadPower, SetPoint, Plugin.CoolerEfficiency.Value, dt);
                if (double.IsNaN(r.Outer) || double.IsInfinity(r.Outer)) return 0.0;
                if (air) room.CO.GasContainer.fDGasTemp -= r.Leak / aroundCapacity;
                else if (structure) room.CO.SetCondAmount(RoomThermal.StructureStat, around - r.Leak / aroundCapacity);
                if (inRoom) Equipment.Give(room, ship, r.Cooled);       // the electricity follows it in when it is drawn (Draw, below)
                Leak = r.Leak / dt;
                Cooling = r.Cooled / dt;
                Electric = r.Electric / dt;
                return r.Outer - outer;
            }
        }

        private static readonly ConditionalWeakTable<CondOwner, Jacket> ByVessel = new ConditionalWeakTable<CondOwner, Jacket>(), ByHead = new ConditionalWeakTable<CondOwner, Jacket>();

        /// <summary>
        /// Puts a jacket on a vessel, or changes the one it wears. head is the installed device whose power runs it.
        /// </summary>
        public static Jacket Fit(CondOwner vessel, CondOwner head, double conductance, double headWatts, double headPower, double setPoint)
        {
            if (vessel == null || head == null) return null;
            Jacket j;
            if (!ByVessel.TryGetValue(vessel, out j)) { j = new Jacket { Vessel = vessel }; ByVessel.Add(vessel, j); }
            if (j.Head != head)
            {
                Jacket had;
                if (!ReferenceEquals(j.Head, null) && ByHead.TryGetValue(j.Head, out had) && had == j) ByHead.Remove(j.Head);
                if (ByHead.TryGetValue(head, out had)) { ByHead.Remove(head); if (had != j && !ReferenceEquals(had.Vessel, null)) ByVessel.Remove(had.Vessel); }
                ByHead.Add(head, j);
                j.Head = head;
            }
            j.Conductance = conductance; j.HeadWatts = headWatts; j.HeadPower = headPower; j.SetPoint = setPoint;
            return j;
        }

        /// <summary>A head on no vessel: it draws an idle device's trickle until it is fitted to one.</summary>
        public static void Idle(CondOwner head)
        {
            Jacket j;
            if (head == null || (ByHead.TryGetValue(head, out j) && ReferenceEquals(j.Vessel, null))) return;
            if (j != null) Clear(j.Vessel);
            ByHead.Remove(head);
            ByHead.Add(head, new Jacket { Head = head });
        }

        /// <summary>Takes the jacket off a vessel. Nothing happens if it has none.</summary>
        public static void Clear(CondOwner vessel)
        {
            Jacket j;
            if (ReferenceEquals(vessel, null) || !ByVessel.TryGetValue(vessel, out j)) return;
            ByVessel.Remove(vessel);
            Jacket had;
            if (!ReferenceEquals(j.Head, null) && ByHead.TryGetValue(j.Head, out had) && had == j) ByHead.Remove(j.Head);
        }

        /// <summary>The jacket on this vessel, or the one this head runs; null if neither.</summary>
        public static Jacket On(CondOwner vessel)
        {
            Jacket j;
            return !ReferenceEquals(vessel, null) && ByVessel.TryGetValue(vessel, out j) ? j : null;
        }
        public static Jacket Of(CondOwner head)
        {
            Jacket j;
            return !ReferenceEquals(head, null) && ByHead.TryGetValue(head, out j) ? j : null;
        }

        /// <summary>
        /// The temperature a station fill leaves this vessel at, if it is given any gas: its set point while its head runs,
        /// otherwise the room's where it stands, 293 K at least. Filled to its rating at this temperature, it is full and
        /// nothing is let out of it afterwards. With the thermal setting off, a fill leaves every vessel as it is.
        /// </summary>
        public static double FillTemperature(CondOwner vessel)
        {
            double t = vessel.GetCondAmount("StatGasTemp") + (vessel.GasContainer != null ? vessel.GasContainer.fDGasTemp : 0.0);
            if (!Plugin.ThermalEnabled.Value) return t;
            Jacket j = On(vessel);
            return JacketModel.FillTemperature(j != null && j.Running, j != null ? j.SetPoint : t, t, StationRefuelPatch.Reference(vessel));
        }

        internal static bool FilledCold(CondOwner vessel)
        {
            Jacket j = On(vessel);
            return j != null && j.Running;
        }

        /// <summary>
        /// A station is putting gas into this vessel: with its head running, gas and shell go to the set point, free. Done
        /// as the gas goes in, not once the fill is over: the game checks for bursting as soon as gas is added, and a cold
        /// fill at the old temperature would be far over the rating.
        /// </summary>
        internal static void ChillAtStation(GasContainer gc, CondOwner vessel)
        {
            if (!FilledCold(vessel)) return;
            double set = On(vessel).SetPoint;
            gc.fDGasTemp = set - vessel.GetCondAmount("StatGasTemp");
            vessel.SetCondAmount(VesselThermalPatch.ShellStat, set);
        }

        /// <summary>
        /// What a head draws, for the power step: its last step's electricity, or a trickle when it has nothing to do. One
        /// that is not running yet is charged its rating, as the game does to see whether there is power to start it.
        /// </summary>
        internal static double Draw(CondOwner co, double rated, double kWh)
        {
            Jacket j = Of(co);
            if (j == null || !(rated > 0.0) || !j.Running) return kWh;
            return kWh * Math.Max(Plugin.IdleDraw.Value, j.Electric) / rated;
        }

        /// <summary>The info panel's rows for a jacket, on the vessel and on the head alike: label and what it means.</summary>
        internal static string[][] Lines(Jacket j)
        {
            return new[]
            {
                new[] { "Tank Gas", "Temperature of the gas in the tank. The colder it is, the more a tank holds at its rated pressure." },
                new[] { "Set Point", "The cooling head stops when the tank is down to this, and holds it there." },
                new[] { "Cooling", "Heat the head is taking out of the tank now. All of it goes into the room, with the electricity." },
                new[] { "Heat Leak", "Heat getting into the tank through the insulation." },
                new[] { "Power", "Electricity the head draws now. The colder the tank and the hotter the room, the more each watt of cooling costs." },
            };
        }

        internal static string Read(Jacket j, string label, Func<double, string> kelvin, Func<double, string> watts)
        {
            bool there = j.Vessel != null && !j.Vessel.bDestroyed;
            switch (label)
            {
                case "Tank Gas": return there ? kelvin(j.Vessel.GetCondAmount("StatGasTemp")) : "-";
                case "Set Point": return there ? kelvin(j.SetPoint) : "-";
                case "Cooling": return !j.Running ? "off" : !there ? "no tank" : j.Cooling > 0.0 ? watts(j.Cooling) : "idle";
                case "Heat Leak": return there ? watts(j.Leak) : "-";
                default: return j.Running ? watts(Math.Max(Plugin.IdleDraw.Value, j.Electric)) : "off";
            }
        }
    }
}
