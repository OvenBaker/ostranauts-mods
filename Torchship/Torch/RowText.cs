using System;

namespace Torchship
{
    /// <summary>
    /// What Torchship's rows on the item info panel can say. Every value is written here, because the panel gives a row one
    /// line and cuts nothing: a value too long for it runs over its own label and off the panel. RowTextTests measures each
    /// of these at its longest. What a short word stands for belongs in the row's help.
    /// </summary>
    internal static class RowText
    {
        internal const string Nothing = "-", None = "none", Off = "off", Running = "running";

        // ---- the scoop
        internal const string Shut = "SHUT", ShutHot = "SHUT: HOT AIR", Open = "OPEN";
        internal const string MouthShut = "mouth shut", NoPower = "no power", NoAir = "no air outside", TooHot = "too hot", NoAirspeed = "no airspeed", NoVessel = "no vessel", VesselFull = "vessel full";
        internal const string NoneOnOutlet = "none on the outlet";
        internal static string Catch(double kg) { return kg.ToString("0.0") + " kg/s"; }
        internal static string Speed(double speed) { return speed.ToString("0") + " m/s"; }
        internal static string Filled(double kpa, double rating) { return (kpa / 1000.0).ToString("0.0") + " of " + (rating / 1000.0).ToString("0.0") + " MPa"; }

        // ---- coolers and radiators
        internal const string ByHand = "by hand", Automatic = "automatic", OutOfReach = "out of reach: automatic";
        internal const string NoCooler = "no cooler", HasCondenser = "none: a condenser has it", Clear = "clear", Auto = "AUTO", Dump = "DUMP", SwitchOff = "OFF";
        internal static string Size(int triangles, string limit) { return triangles + " wide, " + limit; }
        internal static string Link(int tiles, int limit, bool pump, bool flows) { return Run(tiles, limit) + " tiles" + Pump(pump, flows); }
        internal static string Links(int count, int tiles, int limit, bool pump, bool flows) { return count + " links, " + Run(tiles, limit) + Pump(pump, flows); }
        private static string Run(int tiles, int limit) { return Math.Max(1, tiles) + " of " + limit; }
        private static string Pump(bool pump, bool flows) { return !pump ? "" : flows ? ", pumped" : ", pump off"; }
        internal static string Others(int others) { return others <= 0 ? None : others + (others == 1 ? " other" : " others"); }
        internal static string Coolers(int count, int busy) { return count == 0 ? None : count + " (" + busy + " running)"; }
        internal static string Watts(double watts) { return watts.ToString("#,0") + " W"; }
        internal static string Lost(double view) { return view >= 0.995 ? Clear : ((1.0 - view) * 100.0).ToString("0") + "% lost"; }
        internal static string Ammonia(double kg) { return kg.ToString("0") + " kg"; }
        internal static string AnHour(double kg) { return kg.ToString("0.0") + " kg/h"; }

        // ---- the peroxide generator, its condenser and the intake
        internal const string NotJoined = "not joined", Stopped = "stopped", Ready = "ready", ExhaustBlocked = "exhaust blocked", NoTank = "no tank", TankBroken = "tank broken", TankEmpty = "tank empty";
        internal const string Connected = "connected", NoConduit = "none: power is lost";
        internal const string NoCondenser = "no condenser", NoRadiator = "no radiator in reach", PumpOff = "radiator pump off", NoSums = "sums not found";
        internal const string Indoors = "radiator indoors", InSun = "sun on the radiator", InWarmAir = "warm air at radiator", Blocked = "radiator blocked", AtLimit = "radiator's own limit", TheMost = "the most there is";
        internal const string OtherGas = "other gas", NoWaterTank = "no tank", TanksFull = "tanks full";
        internal const string NothingToFeed = "nothing: no jet for hot gas", SwitchedOff = "switched off", NoTankOnInlet = "no tank on its inlet";
        internal static string Recovered(double share, string limit) { return (share * 100.0).ToString("0") + "%: " + limit; }
        /// <summary>Where the condenser's oxygen or water goes: into this, or lost, and why if there is more to say than that.</summary>
        internal static string Kept(double kgAnHour, string into) { return AnHour(kgAnHour) + " into the " + into; }
        internal static string Lost(double kgAnHour, string why) { return AnHour(kgAnHour) + " lost" + (string.IsNullOrEmpty(why) ? "" : ": " + why); }
        internal const string Vessel = "vessel", ShipsTanks = "ship's tanks";
        internal static string Output(double watts, double taken) { return Watts(watts) + ", " + Watts(taken) + " taken"; }
        internal static string Kg(double kg) { return kg.ToString("#,0") + " kg"; }
        internal static string Left(double kg, double hours) { return Kg(kg) + ", " + hours.ToString("0.0") + " h"; }
        internal static string Feeds(int jets) { return jets + (jets == 1 ? " jet" : " jets") + ", before ordinary gas"; }

        // ---- the extractors
        internal const string NoSensor = "waiting for its sensor", NothingAtIntake = "nothing at its intake", NoOxygen = "no oxygen at its intake", NoInlet = "no vessel on its inlet", InletEmpty = "the inlet vessel is empty";
        internal const string Outlet = "outlet";
        internal static string Nowhere(string outlet) { return outlet + " leads nowhere"; }
        internal static string Full(string outlet) { return "STOPPED: " + outlet + " at limit"; }
        internal static string Taking(bool room, double grams) { return grams.ToString("0.00") + " g/s from the " + (room ? "room" : Vessel); }
        internal static string Sorting(double mols) { return "sorting, " + mols.ToString("0.0") + " mol/s"; }

        // ---- jets and gas heaters
        internal const string Cold = "cold", Hot = "hot", Broken = "broken", Performance = "performance", Stock = "stock", No = "no", NotYet = "none yet";
        internal const string NotLimited = "nothing", ComputerPilot = "computer is flying", ShortOfPower = "not enough power", LittleHotGas = "too little hot gas", NoHotGas = "nothing makes hot gas", HeatersShort = "no power for the heaters", FewHeaters = "too few heaters";
        internal const string ColdNoJet = "cold: no jet for hot gas", ColdPilot = "cold: computer flying", ColdPower = "cold: not enough power";
        internal static string Push(double factor) { return factor > 1.0 + 1e-6 ? ElectrojetModel.Shown(factor) + " times plain gas" : Cold; }
        internal static string HeatersOff(int heaters) { return heaters + (heaters == 1 ? " heater off" : " heaters off"); }
        internal static string Twin(string called) { return "yes, with a " + called; }
        internal static string Kw(double kw) { return kw.ToString("#,0") + " kW"; }
        internal static string Drew(double kw) { return kw < 0.0 ? NotYet : kw < 10.0 ? kw.ToString("0.0") + " kW" : Kw(kw); }
    }
}
