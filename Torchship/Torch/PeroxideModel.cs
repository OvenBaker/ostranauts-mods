using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The peroxide generator, its tank, its recovery condenser, and the peroxide jet and its intake: the pure sums and
    /// rules, and the parts' figures. Checked by tools/torch-tests.sh. What the game sees is in Game/PeroxideParts.cs,
    /// Game/Peroxide.cs and Game/PeroxideJets.cs.
    /// </summary>
    internal static class PeroxideModel
    {
        // The author's figures: the vault's power page, "Take 1", and equipment pages 02, 06 and 10.
        internal const double Burn = 0.01;                  // kg/s while it runs
        internal const double Electric = 360e3;             // J of electricity from a kilogram: 3.6 kW
        internal const double Released = 2.6e6;             // J a kilogram gives in all; what is not used leaves with the plume
        internal const double TankFull = 1094.0;            // kg: 787 L of 90% peroxide
        internal const double RoomWatts = 260.0;            // casing heat, into the room
        internal const double Oxygen = 0.42, Water = 0.58;  // kg from each kilogram
        internal const double RecoveryHeat = 2.12e6;        // J to shed for each kilogram recovered: 212 W for 1% of the flow
        internal const double Most = 0.20;                  // the largest share of one generator's flow ever recovered
        internal const double CondenserTemp = 330.0;        // K, the condenser's radiator
        internal const double Price = 2.40;                 // $ a kilogram, before the region's factor
        /// <summary>The generator's output waiting to be drawn: two seconds of it. More than that, with nothing to take it, is lost.</summary>
        internal const double Buffer = 2.0 * Burn * Electric / 3.6e6;       // kWh
        internal const double OxygenPure = 0.95;            // the condenser fills an empty vessel, or one with at least this share of oxygen

        internal const double FullWatts = Burn * Electric, MostHeat = Most * Burn * RecoveryHeat;

        // Every figure here is a placeholder for the author, by the rule in its last column (docs/PEROXIDE.md has the table).
        internal static readonly PartFigures Generator = new PartFigures("PeroxideGen", "Peroxide Generator", 130, 7360, 700, 2100, 3,
            "placeholder: the stock cooler in every figure; its wall and floor rows are the same two by two tiles");
        internal static readonly PartFigures Tank = new PartFigures("PeroxideTank", "Peroxide Tank", 115, 410, 150, 250, 4,
            "placeholder: the stock gas canister of the same 787 L, in every figure");
        internal static readonly PartFigures Condenser = new PartFigures("PeroxideCond", "Peroxide Recovery Condenser", 30, 1900, 180, 540, 3,
            "placeholder: our small wall cooler, in every figure");
        internal static readonly PartFigures Jet = new PartFigures("PeroxideJet", "Peroxide Jet", 50, 8140, 1200, 4500, 15,
            "placeholder: mass and price are guesses of ours; the rest is the stock CL-03's");
        internal static readonly PartFigures Intake = new PartFigures("PeroxideIntake", "Peroxide Intake", 28, 2500, 500, 1500, 5,
            "placeholder: mass and price are guesses of ours; the rest is the stock Kang's");
        internal const double JetExhaust = 1.8;             // exhaust factor, a stock jet's being 1; its strength is 1, as a stock jet's
        internal const double IntakeWatts = 50.0;           // while it feeds a burn
        internal const double IntakeIdle = 0.1;             // between burns: the game has to ask for something to find out whether there is power

        // ---------------------------------------------------------------- running

        /// <summary>What came of one stretch of running, in kg, J and kWh.</summary>
        internal struct Run
        {
            internal double Burnt, Seconds;                 // seconds: how long the fuel lasted, up to the whole step
            internal double KWh;
            internal double Recovered, OxygenKept, OxygenLost, WaterKept, WaterLost, Vented;       // Vented: exhaust the condenser never took
            internal double RoomHeat, RadiatorHeat, PlumeHeat;
        }

        /// <summary>
        /// A step of any length. The fuel runs out where it runs out, and everything else is in proportion to what was
        /// burnt. share: of the flow, to the condenser. space: kg of oxygen the receiver still takes (0 for no receiver). room: the same for water, a litre to the kilogram.
        /// </summary>
        internal static Run Step(double seconds, double fuel, double share, double space, double room = 0.0)
        {
            Run r = new Run();
            r.Burnt = Math.Min(Math.Max(0.0, seconds) * Burn, Math.Max(0.0, fuel));
            r.Seconds = r.Burnt / Burn;
            r.KWh = r.Burnt * Electric / 3.6e6;
            r.Recovered = r.Burnt * Math.Max(0.0, Math.Min(Most, share));
            r.Vented = r.Burnt - r.Recovered;
            r.OxygenKept = Math.Min(r.Recovered * Oxygen, Math.Max(0.0, space));
            r.OxygenLost = r.Recovered * Oxygen - r.OxygenKept;
            r.WaterKept = Math.Min(r.Recovered * Water, Math.Max(0.0, room));
            r.WaterLost = r.Recovered * Water - r.WaterKept;
            r.RoomHeat = r.Seconds * RoomWatts;
            r.RadiatorHeat = r.Recovered * RecoveryHeat;
            r.PlumeHeat = r.Burnt * (Released - Electric) - r.RoomHeat - r.RadiatorHeat;
            return r;
        }

        /// <summary>The share of the flow a radiator that can shed this many watts lets the condenser take.</summary>
        internal static double Share(double watts) { return watts > 0.0 ? Math.Min(Most, watts / (Burn * RecoveryHeat)) : 0.0; }

        /// <summary>What a tank holds, in hours of running.</summary>
        internal static double Hours(double fuel) { return Math.Max(0.0, fuel) / Burn / 3600.0; }

        /// <summary>
        /// What a radiator at the condenser's temperature sheds, in watts: Ad Aspera's own sum (its HeatPump), at a fixed
        /// temperature. area: m2, less damage. view: the share of its surroundings it sees. sun: the sunlight it soaks up.
        /// sink, film and air: the sky it glows at (K), the air's pull (W/K) and that air (K); all 0 in vacuum.
        /// </summary>
        internal static double Sheds(double area, double view, double sun, double sink, double film, double air)
        {
            double k = 0.9 * 5.67e-8 * area * Math.Min(1.0, view), t = CondenserTemp;
            return Math.Max(0.0, k * (t * t * t * t - sink * sink * sink * sink) + film * (t - air) - sun);
        }

        /// <summary>The same for a radiator that stands inside a room, as Ad Aspera has it: as much as is asked at one atmosphere, less in thinner air, nothing once the air is within 10 K of it.</summary>
        internal static double ShedsIndoors(double kPa, double air)
        {
            return air + 10.0 >= CondenserTemp ? 0.0 : MostHeat * Math.Max(0.0, Math.Min(1.0, kPa / 101.3));
        }

        /// <summary>
        /// What the generator has ready for the network (kWh): what is left from before, but no more than the buffer, and
        /// what it has made since. The rest had nothing to take it and is lost. offered: it is still giving out what it made
        /// in a gap (Offered), and nothing is lost yet.
        /// </summary>
        internal static double Ready(double stored, double made, bool offered) { return Math.Max(0.0, offered ? stored : Math.Min(stored, made + Buffer)); }

        /// <summary>
        /// For how many seconds more the output of a step this long stays on offer. A battery takes a thousandth of its room
        /// each time the game shares power out, whether a second has gone by or half an hour, so it gets as many chances as it
        /// would have had. Over half an hour the game itself makes up for that, and up to a minute it does not matter.
        /// </summary>
        internal static double Offered(double seconds) { return seconds > 60.0 && seconds <= 1800.0 ? seconds : 0.0; }

        // ---------------------------------------------------------------- the condenser

        /// <summary>
        /// Which condenser works for which generator: the one joined to it by the steam pipe, which leaves the generator's
        /// left side (seen with outside at the top). So its tiles are the next ones to the left of the generator's left wall
        /// tile and left room tile, and it is turned as the generator is. There is one such place at each generator, so no
        /// second condenser ever raises the limit. Tiles, a condenser's: wall, room; a generator's: wall left and right, room left and right.
        /// </summary>
        internal static Dictionary<string, string> Pairs(IList<CoolantModel.Part> condensers, IList<CoolantModel.Part> generators)
        {
            Dictionary<string, string> pairs = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (CoolantModel.Part g in generators)
            {
                int x = g.Tiles[0].X - g.Tiles[1].X, y = g.Tiles[0].Y - g.Tiles[1].Y;        // one tile to its left
                foreach (CoolantModel.Part c in condensers)
                    if (c.Tiles[0].Equals(new CoolantModel.Cell(g.Tiles[0].X + x, g.Tiles[0].Y + y)) && c.Tiles[1].Equals(new CoolantModel.Cell(g.Tiles[2].X + x, g.Tiles[2].Y + y))) pairs[c.Id] = g.Id;
            }
            return pairs;
        }

        /// <summary>
        /// The radiators left for the coolers: all but those a condenser had before and still reaches. One that a cooler had
        /// before, or was given by hand, is the cooler's.
        /// </summary>
        internal static List<CoolantModel.Part> ForCoolers(IList<CoolantModel.Part> coolers, IList<CoolantModel.Part> condensers, IList<CoolantModel.Part> radiators, IList<CoolantModel.Part> pumps, Func<CoolantModel.Cell, bool> wall)
        {
            List<CoolantModel.Part> left = new List<CoolantModel.Part>();
            foreach (CoolantModel.Part r in radiators)
            {
                bool held = false, claimed = false;
                foreach (CoolantModel.Part c in coolers) claimed |= c.Radiator == r.Id || c.Chosen == r.Id;
                foreach (CoolantModel.Part c in condensers)
                    held |= !claimed && c.Radiator == r.Id && CoolantModel.InReach(c, new[] { r }, pumps, wall).Count > 0;
                if (!held) left.Add(r);
            }
            return left;
        }

        /// <summary>The condensers' links, by the coolers' rules, over the radiators and pumps the coolers have left. A condenser never shares.</summary>
        internal static List<CoolantModel.Link> Links(IList<CoolantModel.Part> condensers, IList<CoolantModel.Part> radiators, IList<CoolantModel.Part> pumps, IList<CoolantModel.Link> coolers, Func<CoolantModel.Cell, bool> wall)
        {
            HashSet<CoolantModel.Part> taken = new HashSet<CoolantModel.Part>();
            foreach (CoolantModel.Link l in coolers) { taken.Add(l.To); if (l.Pump != null) taken.Add(l.Pump); }
            List<CoolantModel.Part> free = new List<CoolantModel.Part>(), through = new List<CoolantModel.Part>();
            foreach (CoolantModel.Part r in radiators) if (!taken.Contains(r)) free.Add(r);
            foreach (CoolantModel.Part p in pumps) if (!taken.Contains(p)) through.Add(p);
            List<CoolantModel.Link> made = CoolantModel.Solve(condensers, free, new CoolantModel.Part[0], through, wall);
            made.RemoveAll(l => l.Spare);
            return made;
        }

        // ---------------------------------------------------------------- the jets

        /// <summary>Propellant a jet uses, kg/s for each unit of strength: the game's own, for every jet.</summary>
        internal const double JetRate = 0.728f;
        /// <summary>Less than this in all a kind's tanks (kg) is as good as empty.</summary>
        internal const double Dregs = 0.01;

        /// <summary>The ship's jets of one kind, stock or peroxide, with what is in the tanks its own intakes feed from.</summary>
        internal struct Kind
        {
            internal int Count;
            internal double Strength, Exhaust, Fuel;        // summed; the plain mean, as the game has it; kg
            internal double Later;                          // what Push is out by for its exhaust factor changing before the fuel is gone (electrojets)
            internal bool Fires { get { return Strength > 0.0 && Fuel > Dregs; } }
        }

        /// <summary>
        /// Both kinds together. They fire on every order, each from its own tanks and at its own exhaust factor; one with
        /// nothing to burn gives nothing, and the ship is weaker by it. The game knows one strength, one mean exhaust
        /// factor and one amount of propellant for a ship: these are the ones that make its own sums come out right.
        /// </summary>
        internal struct Jets
        {
            internal Kind Gas, Peroxide;

            /// <summary>What fires now. With nothing to burn anywhere it is every jet, as the game has a stock ship with dry tanks.</summary>
            internal double Strength { get { return Of(Gas) + Of(Peroxide); } }
            /// <summary>The mean exhaust factor by strength, so that strength times this is the thrust.</summary>
            internal double Exhaust { get { double s = Strength; return s > 0.0 ? (Of(Gas) * Gas.Exhaust + Of(Peroxide) * Peroxide.Exhaust) / s : 0.0; } }
            private double Of(Kind k) { return k.Fires || !Gas.Fires && !Peroxide.Fires ? k.Strength : 0.0; }

            /// <summary>Propellant that has jets to burn it, kg.</summary>
            internal double Fuel { get { return (Gas.Strength > 0.0 ? Gas.Fuel : 0.0) + (Peroxide.Strength > 0.0 ? Peroxide.Fuel : 0.0); } }
            /// <summary>What that can give: each kind's kilograms times its own exhaust factor.</summary>
            internal double Push { get { return (Gas.Strength > 0.0 ? Gas.Fuel * Gas.Exhaust + Gas.Later : 0.0) + (Peroxide.Strength > 0.0 ? Peroxide.Fuel * Peroxide.Exhaust : 0.0); } }

            /// <summary>What each kind burns of an order for this many kilograms in all: its share by strength, as far as its tanks go.</summary>
            internal void Share(double kg, out double gas, out double peroxide)
            {
                double s = Strength;
                gas = Gas.Fires ? Math.Min(Gas.Fuel, kg * Gas.Strength / s) : 0.0;
                peroxide = Peroxide.Fires ? Math.Min(Peroxide.Fuel, kg * Peroxide.Strength / s) : 0.0;
            }

            /// <summary>What each kind has burnt once this much push (Push) is used up, both firing for as long as both can, then the other alone.</summary>
            internal void Spend(double push, out double gas, out double peroxide)
            {
                gas = peroxide = 0.0;
                Jets left = this;
                for (int i = 0; i < 2 && push > 0.0 && (left.Gas.Fires || left.Peroxide.Fires); i++)
                {
                    double kg = push / left.Exhaust, g, p;
                    if (left.Gas.Fires) kg = Math.Min(kg, left.Gas.Fuel * left.Strength / left.Gas.Strength);
                    if (left.Peroxide.Fires) kg = Math.Min(kg, left.Peroxide.Fuel * left.Strength / left.Peroxide.Strength);
                    left.Share(kg, out g, out p);
                    gas += g; peroxide += p;
                    push -= g * Gas.Exhaust + p * Peroxide.Exhaust;
                    left.Gas.Fuel -= g; left.Peroxide.Fuel -= p;
                }
            }
        }
    }
}
