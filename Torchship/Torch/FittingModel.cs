using System;
using System.Collections.Generic;
using System.Globalization;

namespace Torchship
{
    /// <summary>
    /// The pure parts of stage A's fittings (milestone 2) and the L-pump (milestone 3): the figures of every part, the
    /// pressure valve's stops, what a consumer sees through each fitting, how open bottles on a mixing coupler share
    /// their gas, relief and cutoff, the suit-bottle refill, and the ship's draw from its thruster intakes. No game types
    /// here, so tools/torch-tests.sh can check all of it; Torch/Game/Fittings.cs applies it in the game.
    /// </summary>
    internal static class FittingModel
    {
        /// <summary>The gas constant as the game uses it, in kPa m3 per mol per kelvin.</summary>
        internal const double R = 0.008314000442624092;

        /// <summary>A bottle is empty, for the priority coupler, below this many moles (the game leaves 0.001 in a loose canister).</summary>
        internal const double EmptyMols = 0.01;

        /// <summary>
        /// How quickly open bottles on a mixing coupler settle to one pressure and one mixture: each second they go
        /// 1 - e^(-1/Tau) of the way. Placeholder: the pages say only that they equalise and mix.
        /// </summary>
        internal const double MixTau = 1.0;

        /// <summary>How quickly a relief valve bleeds what is over its setting. Placeholder, as MixTau.</summary>
        internal const double ReliefTau = 1.0;

        /// <summary>The L-pump's own delivery ceiling, kPa (Gareth's spec).</summary>
        internal const double LPumpCeiling = 300.0;

        /// <summary>A suit-bottle refill takes only a source this much oxygen or more, by moles. Placeholder.</summary>
        internal const double RefillO2Share = 0.99;

        /// <summary>The share of the way to settled that a step of dt seconds goes, for a time constant tau.</summary>
        internal static double Share(double dt, double tau)
        {
            if (!(dt > 0.0)) return 0.0;
            if (!(tau > 0.0)) return 1.0;
            return 1.0 - Math.Exp(-dt / tau);
        }

        // ---------------------------------------------------------------- vessels

        /// <summary>What is in a vessel, as the game keeps it: moles of each gas ("O2"), the volume and the temperature.</summary>
        internal sealed class Vessel
        {
            internal readonly Dictionary<string, double> Mols = new Dictionary<string, double>(StringComparer.Ordinal);
            internal double Volume, Temp, Rating;

            internal Vessel(double volume, double temp, double rating = 41400.0) { Volume = volume; Temp = temp; Rating = rating; }

            internal Vessel With(string gas, double mols) { Mols[gas] = mols; return this; }

            internal double Total { get { double n = 0.0; foreach (double m in Mols.Values) n += m; return n; } }

            /// <summary>kPa.</summary>
            internal double Pressure { get { return Volume > 0.0 ? Total * R * Temp / Volume : 0.0; } }

            internal double Of(string gas) { double m; return Mols.TryGetValue(gas, out m) ? m : 0.0; }

            /// <summary>kg, by the game's molar masses.</summary>
            internal double Mass { get { double kg = 0.0; foreach (KeyValuePair<string, double> g in Mols) kg += g.Value * Molar(g.Key); return kg; } }

            internal Vessel Copy()
            {
                Vessel v = new Vessel(Volume, Temp, Rating);
                foreach (KeyValuePair<string, double> g in Mols) v.Mols[g.Key] = g.Value;
                return v;
            }
        }

        /// <summary>kg per mol, as the game's GasContainer.GetGasMass.</summary>
        internal static double Molar(string gas)
        {
            switch (gas)
            {
                case "H2": return 0.0020159;
                case "He2": return 0.004002602 * 2.0;
                case "N2": return 0.0280134;
                case "O2": return 0.031998;
                case "CO2": return 0.04401;
                case "CH4": return 0.01604;
                case "H2O": return 0.018015;
                case "NH3": return 0.017031;
                default: return 0.029;
            }
        }

        // ---------------------------------------------------------------- the pressure valve's stops

        /// <summary>One marked stop on the pressure valve's screw.</summary>
        internal sealed class Stop
        {
            internal readonly string Key, Label;
            internal readonly double Kpa;       // NaN for the RATING stop
            internal Stop(string key, string label, double kpa) { Key = key; Label = label; Kpa = kpa; }
            internal bool IsRating { get { return double.IsNaN(Kpa); } }

            /// <summary>The pressure this stop stands for on a vessel of that rating (RATING: the rating itself).</summary>
            internal double Setting(double rating) { return IsRating ? (rating > 0.0 ? rating : double.PositiveInfinity) : Kpa; }
        }

        /// <summary>
        /// The stops (recommendation on the support parts page, answering Gareth's question of 21 Dec): 50, 100, 150, 200
        /// and 300 kPa for room work; 1, 5, 10, 20.7 and 41.4 MPa for bottles; and RATING.
        /// </summary>
        internal static readonly Stop[] Stops =
        {
            new Stop("50kPa", "50 kPa", 50.0),
            new Stop("100kPa", "100 kPa", 100.0),
            new Stop("150kPa", "150 kPa", 150.0),
            new Stop("200kPa", "200 kPa", 200.0),
            new Stop("300kPa", "300 kPa", 300.0),
            new Stop("1MPa", "1 MPa", 1000.0),
            new Stop("5MPa", "5 MPa", 5000.0),
            new Stop("10MPa", "10 MPa", 10000.0),
            new Stop("20MPa", "20.7 MPa", 20700.0),
            new Stop("41MPa", "41.4 MPa", 41400.0),
            new Stop("Rating", "RATING", double.NaN),
        };

        /// <summary>A new valve's stop: RATING, the one that can never burst what it is fitted to. Placeholder.</summary>
        internal const int DefaultStop = 10;

        internal static int Raise(int stop) { return Math.Min(Stops.Length - 1, Math.Max(0, stop + 1)); }
        internal static int Lower(int stop) { return Math.Max(0, Math.Min(Stops.Length - 1, stop - 1)); }
        internal static int StopIndex(string key)
        {
            for (int i = 0; i < Stops.Length; i++) if (Stops[i].Key == key) return i;
            return -1;
        }

        // ---------------------------------------------------------------- relief, cutoff and the L-pump's ceiling

        /// <summary>
        /// Moles a relief valve bleeds from the vessel in a step: what is over the setting (or over the outside's
        /// pressure, when that is higher: a passive valve cannot push into a higher pressure), times the step's share.
        /// </summary>
        internal static double Relief(Vessel v, double setting, double outside, double share)
        {
            if (v == null || !(share > 0.0)) return 0.0;
            double p = v.Pressure, floor = Math.Max(setting, Math.Max(0.0, outside));
            if (!(p > floor) || !(p > 0.0)) return 0.0;
            return v.Total * (1.0 - floor / p) * Math.Min(1.0, share);
        }

        /// <summary>
        /// May a pump deliver this step? The delivery's pressure must be under every ceiling that applies: the L-pump's
        /// own 300 kPa, and a regulator valve's setting (RATING: the delivery's own rating). A pressure valve on the
        /// pump's intake opens only at or above its setting.
        /// </summary>
        internal static bool PumpMay(bool lPump, double regulator, double intakeSetting, double deliveryKpa, double intakeKpa)
        {
            double ceiling = double.PositiveInfinity;
            if (lPump) ceiling = LPumpCeiling;
            if (!double.IsNaN(regulator)) ceiling = Math.Min(ceiling, regulator);
            if (!(deliveryKpa < ceiling)) return false;
            if (!double.IsNaN(intakeSetting) && !(intakeKpa >= intakeSetting)) return false;
            return true;
        }

        // ---------------------------------------------------------------- what a consumer sees through a fitting

        internal enum Side { Draw, Fill }

        /// <summary>One port of a fitting: whether a bottle stands on it, whether its tap is open, and what is in it.</summary>
        internal sealed class Port
        {
            internal bool Present, Open;
            internal Vessel Bottle;
            internal Port(Vessel bottle, bool open) { Bottle = bottle; Present = bottle != null; Open = open; }
        }

        /// <summary>
        /// Mixing coupler: the bottles on open taps, all of them, both ways (on a pump's delivery it is a filling
        /// manifold). Drawing, the fullest first; filling, the emptiest first. The game takes the first, and the open
        /// bottles share their gas every second besides.
        /// </summary>
        internal static List<int> Coupler(IList<Port> ports, Side side)
        {
            List<int> seen = new List<int>();
            for (int i = 0; i < ports.Count; i++) if (ports[i] != null && ports[i].Present && ports[i].Open) seen.Add(i);
            seen.Sort((a, b) =>
            {
                double pa = ports[a].Bottle.Pressure, pb = ports[b].Bottle.Pressure;
                int c = side == Side.Draw ? pb.CompareTo(pa) : pa.CompareTo(pb);
                return c != 0 ? c : a.CompareTo(b);
            });
            return seen;
        }

        /// <summary>
        /// Priority coupler: drawing, every bottle in port order with the empty ones last, so the game draws port 1 dry,
        /// then port 2, then port 3; it empties each (Gareth, 21 Dec). Filling, nothing: the non-return valves stop it
        /// working as a filling manifold.
        /// </summary>
        internal static List<int> Priority(IList<Port> ports, Side side)
        {
            List<int> full = new List<int>(), empty = new List<int>();
            if (side == Side.Fill) return full;
            for (int i = 0; i < ports.Count; i++)
            {
                if (ports[i] == null || !ports[i].Present) continue;
                if (ports[i].Bottle.Total > EmptyMols) full.Add(i); else empty.Add(i);
            }
            full.AddRange(empty);
            return full;
        }

        internal enum Handle { A, Shut, B }

        /// <summary>Switching connector: the bottle on the live side only, either way; SHUT, nothing at all.</summary>
        internal static List<int> Switch(IList<Port> ports, Handle handle)
        {
            List<int> seen = new List<int>();
            int live = handle == Handle.A ? 0 : handle == Handle.B ? 1 : -1;
            if (live >= 0 && live < ports.Count && ports[live] != null && ports[live].Present) seen.Add(live);
            return seen;
        }

        // ---------------------------------------------------------------- open bottles sharing their gas

        /// <summary>
        /// One step of a mixing coupler: every bottle on an open tap goes the share of the way to where they would all
        /// settle, one pressure and one mixture (Gareth, 20 Dec: "their gases equalise and mix"). At settled, each bottle
        /// holds of each gas its own part of the set's whole, in proportion to its room for gas at its own temperature
        /// (volume over temperature), so the pressures are equal. Every gas is kept: what one bottle loses, the others
        /// gain. Returns the change in moles of each gas, bottle by bottle.
        /// </summary>
        internal static List<Dictionary<string, double>> Mix(IList<Vessel> open, double share)
        {
            List<Dictionary<string, double>> change = new List<Dictionary<string, double>>();
            for (int i = 0; i < open.Count; i++) change.Add(new Dictionary<string, double>(StringComparer.Ordinal));
            if (open.Count < 2 || !(share > 0.0)) return change;
            share = Math.Min(1.0, share);
            double room = 0.0;
            double[] own = new double[open.Count];
            for (int i = 0; i < open.Count; i++)
            {
                Vessel v = open[i];
                own[i] = v.Volume > 0.0 && v.Temp > 0.0 ? v.Volume / (R * v.Temp) : 0.0;
                room += own[i];
            }
            if (!(room > 0.0)) return change;
            Dictionary<string, double> whole = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (Vessel v in open)
                foreach (KeyValuePair<string, double> g in v.Mols)
                {
                    double have;
                    whole.TryGetValue(g.Key, out have);
                    whole[g.Key] = have + g.Value;
                }
            foreach (KeyValuePair<string, double> g in whole)
                for (int i = 0; i < open.Count; i++)
                {
                    double d = (own[i] / room * g.Value - open[i].Of(g.Key)) * share;
                    if (Math.Abs(d) > 0.0) change[i][g.Key] = d;
                }
            return change;
        }

        /// <summary>
        /// Applies one step's change to the bottles, blending temperatures by moles: what leaves a bottle leaves at its
        /// temperature, what arrives comes at the temperature of everything that left. (In the game the same moves go
        /// through GasContainer.Run, where Ad Aspera adds the heating of gas forced in and the cooling of gas let out.)
        /// </summary>
        internal static void Apply(IList<Vessel> open, List<Dictionary<string, double>> change)
        {
            double outMols = 0.0, outHeat = 0.0;
            double[] lost = new double[open.Count], got = new double[open.Count];
            for (int i = 0; i < open.Count; i++)
                foreach (double d in change[i].Values)
                {
                    if (d < 0.0) { lost[i] -= d; outMols -= d; outHeat -= d * open[i].Temp; }
                    else got[i] += d;
                }
            double arriving = outMols > 0.0 ? outHeat / outMols : 0.0;
            for (int i = 0; i < open.Count; i++)
            {
                Vessel v = open[i];
                double stay = Math.Max(0.0, v.Total - lost[i]);
                if (got[i] > 0.0 && stay + got[i] > 0.0) v.Temp = (stay * v.Temp + got[i] * arriving) / (stay + got[i]);
                foreach (KeyValuePair<string, double> d in change[i]) v.Mols[d.Key] = Math.Max(0.0, v.Of(d.Key) + d.Value);
            }
        }

        // ---------------------------------------------------------------- the ship's draw from its thruster intakes

        /// <summary>
        /// The game's thruster draw (Ship.RemoveGasMass): kilograms taken from the vessels in the order the intake finds
        /// them, each giving all it can, every gas in proportion, until the need is met. Returns what was taken.
        /// </summary>
        internal static double Draw(IList<Vessel> found, double kg)
        {
            double taken = 0.0;
            foreach (Vessel v in found)
            {
                if (!(kg - taken > 0.0)) break;
                double mass = v.Mass;
                if (!(mass > 0.0)) continue;
                double part = Math.Min(1.0, (kg - taken) / mass);
                List<string> gases = new List<string>(v.Mols.Keys);
                foreach (string g in gases) v.Mols[g] = v.Mols[g] * (1.0 - part);
                taken += part * mass;
            }
            return taken;
        }

        // ---------------------------------------------------------------- the suit-bottle refiller

        /// <summary>
        /// Moles of the source's gas a refill moves into the suit bottle: until their pressures meet (there is no
        /// booster), never past the bottle's rating. Null reason when it may fill; otherwise why not.
        /// </summary>
        internal static double Refill(Vessel source, Vessel bottle, out string refused)
        {
            refused = null;
            if (source == null) { refused = "nothing to fill from"; return 0.0; }
            double n = source.Total;
            if (!(n > EmptyMols)) { refused = "empty"; return 0.0; }
            if (source.Of("O2") / n < RefillO2Share) { refused = "not oxygen"; return 0.0; }
            if (bottle == null || !(bottle.Volume > 0.0)) { refused = "no bottle"; return 0.0; }
            double cs = source.Volume / (R * source.Temp), cb = bottle.Volume / (R * bottle.Temp);
            double x = (n * cb - bottle.Total * cs) / (cs + cb);       // until (n - x)/cs = (nb + x)/cb
            double room = bottle.Rating > 0.0 ? bottle.Rating * cb - bottle.Total : double.PositiveInfinity;
            x = Math.Min(x, room);
            if (!(x > 1e-6)) { refused = "the bottle is as full as the source can make it"; return 0.0; }
            return x;
        }
    }

    /// <summary>Every part figure of stage A's fittings and the L-pump, where it comes from, for the game and for the report.</summary>
    internal sealed class PartFigures
    {
        internal readonly string Key, Called;
        internal readonly double Mass, Price, Install, Repair, Damage;
        internal readonly string Source;
        internal PartFigures(string key, string called, double mass, double price, double install, double repair, double damage, string source)
        {
            Key = key; Called = called; Mass = mass; Price = price; Install = install; Repair = repair; Damage = damage; Source = source;
        }

        /// <summary>A damaged part's price: the stock canister's damaged share of its price ($53 of $410).</summary>
        internal double DamagedPrice { get { return Math.Round(Price * 53.0 / 410.0); } }

        internal static string Text(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
    }

    internal static class Parts
    {
        // Mass and price: not given on any page ("Mass and price: not yet specified"). Placeholders, kept small and
        // cheap beside the stock intake regulators (Kang $1,692, Hydra $32,266), as the coupler belongs in "the first
        // shop a player sees". Work (install, uninstall, repair) and toughness: the stock N2 canister's, which every
        // floor fitting is copied from; the valve's, the stock N2 alarm's it is copied from.
        internal static readonly PartFigures CouplerCross = new PartFigures("CouplerCross", "Cross Coupler", 3.0, 240.0, 150, 250, 4, "placeholder; work from the stock N2 canister");
        internal static readonly PartFigures CouplerBar = new PartFigures("CouplerBar", "Straight Coupler", 5.0, 320.0, 150, 250, 4, "placeholder; work from the stock N2 canister");
        internal static readonly PartFigures PriorityCross = new PartFigures("PriorityCross", "Priority Coupler", 4.0, 780.0, 150, 250, 4, "placeholder (three small regulators: dearer than the mixing coupler); work from the stock N2 canister");
        internal static readonly PartFigures PriorityBar = new PartFigures("PriorityBar", "Straight Priority Coupler", 6.0, 860.0, 150, 250, 4, "placeholder, as the priority coupler; work from the stock N2 canister");
        internal static readonly PartFigures Splitter = new PartFigures("Splitter", "Splitter", 2.0, 180.0, 150, 250, 4, "placeholder; work from the stock N2 canister");
        internal static readonly PartFigures SwitchConn = new PartFigures("SwitchConn", "Switching Connector", 3.0, 300.0, 150, 250, 4, "placeholder; work from the stock N2 canister");
        internal static readonly PartFigures VentTarget = new PartFigures("VentTarget", "Vent-to-Space Target", 8.0, 335.0, 150, 250, 4, "mass and price from the stock Air Vent (8 kg, $335); work from the stock N2 canister");
        internal static readonly PartFigures Refiller = new PartFigures("Refiller", "Suit-Bottle Refiller", 3.0, 420.0, 150, 250, 4, "placeholder (no booster built, so no power); work from the stock N2 canister");
        internal static readonly PartFigures PressureValve = new PartFigures("PressureValve", "Pressure Valve", 0.5, 120.0, 30, 90, 1, "placeholder price; mass, work and toughness from the stock N2 alarm");

        internal static readonly PartFigures[] Floor = { CouplerCross, CouplerBar, PriorityCross, PriorityBar, Splitter, SwitchConn, VentTarget, Refiller };

        // The L-pump: twice the stock air pump's footprint and four times a turbopump's flow (Gareth's spec, 154 L/s).
        // Everything else is the stock air pump's scaled: mass, price and work by its footprint (two), power by its
        // flow (four). Placeholders for the author to confirm.
        internal const double StockPumpVol = 0.00193, StockPumpTurbo = 20.0, StockPumpWatts = 273.6, StockPumpTurboWatts = 540.0;
        internal const double StockPumpMass = 11.0, StockPumpPrice = 2050.0, StockPumpInstall = 500.0;
        internal const double LPumpFlowFactor = 4.0, LPumpSizeFactor = 2.0;
        /// <summary>Each of the L-pump's two intakes moves half its flow: m3 a second before the turbo multiplier.</summary>
        internal const double LPumpVolPerIntake = StockPumpVol * LPumpFlowFactor / 2.0;
        internal static double LPumpTurboLitres { get { return LPumpVolPerIntake * 2.0 * StockPumpTurbo * 1000.0; } }
        internal static double LPumpLitres { get { return LPumpVolPerIntake * 2.0 * 1000.0; } }
        internal const double LPumpWatts = StockPumpWatts * LPumpFlowFactor, LPumpTurboWatts = StockPumpTurboWatts * LPumpFlowFactor;
        internal const double LPumpMass = StockPumpMass * LPumpSizeFactor, LPumpPrice = StockPumpPrice * LPumpSizeFactor, LPumpInstall = StockPumpInstall * LPumpSizeFactor;

        /// <summary>The game's power figures are kilowatt-hours a second: W / 3,600,000.</summary>
        internal static double PowerAmount(double watts) { return watts / 3600000.0; }
    }

    /// <summary>
    /// Where a fitting's ends are, in the game's point units (16 to a tile, +y to the north, the top of the picture),
    /// from the fitting's own centre. Every rule over the fittings holds here: each joins named ends on its own tiles,
    /// and nothing reaches further.
    /// </summary>
    internal static class FittingLayout
    {
        internal const string Outlet = "TsOutlet", Source = "TsSource", Outside = "TsOutside";
        internal static string Port(int i) { return "TsPort" + i; }
        internal static string Out(int i) { return "TsOut" + i; }

        /// <summary>A cross: ports west, north and east (1, 2, 3 clockwise from west), the outlet on its own tile.</summary>
        internal static readonly string[] Cross = { "use,0,0", Outlet + ",0,0", "TsPort1,-16,0", "TsPort2,0,16", "TsPort3,16,0" };
        /// <summary>A bar three tiles wide: ports on the north side of each tile, west to east; the outlet on the middle tile.</summary>
        internal static readonly string[] Bar = { "use,0,0", Outlet + ",0,0", "TsPort1,-16,16", "TsPort2,0,16", "TsPort3,16,16" };
        /// <summary>The switching connector: A to the west, B to the east, the outlet on its own tile.</summary>
        internal static readonly string[] Switch = { "use,0,0", Outlet + ",0,0", "TsPort1,-16,0", "TsPort2,16,0" };
        /// <summary>The splitter: the bottle under it, outlets east and south.</summary>
        internal static readonly string[] Splitter = { "use,0,0", Source + ",0,0", "TsOut1,16,0", "TsOut2,0,-16" };
        /// <summary>The vent target: its intake on its own tile, its throat through the wall to the north, out two tiles.</summary>
        internal static readonly string[] Vent = { "use,0,0", Outlet + ",0,0", Outside + ",0,32" };
        /// <summary>The refiller: the canister under it.</summary>
        internal static readonly string[] Refiller = { "use,0,0", Source + ",0,0" };

        /// <summary>The L-pump, second intake to the right: delivery, wall and main intake down the left column, the second intake bottom right.</summary>
        internal static readonly string[] LPumpR = { "use,-8,0", "PowerA,-8,0", "GasOutput,-8,16", "GasInput,-8,-16", "GasInput2,8,-16" };
        internal static readonly string[] LPumpL = { "use,8,0", "PowerA,8,0", "GasOutput,8,16", "GasInput,8,-16", "GasInput2,-8,-16" };
        internal static readonly string[] LPumpLoose = { "use,0,0" };

        /// <summary>The L-pump's socket lists, row by row from the top: two columns by three rows, and the border round them.</summary>
        internal static string[] LPumpAdds(bool right)
        {
            return right
                ? new[] { "TILWallDecoAdds", "Blank", "TILFixtureAdds", "Blank", "TILWallDecoAdds", "TILWallDecoAdds" }
                : new[] { "Blank", "TILWallDecoAdds", "Blank", "TILFixtureAdds", "TILWallDecoAdds", "TILWallDecoAdds" };
        }

        /// <summary>The wall tile needs a wall and nothing fixed in it (as the stock pump's); the second intake needs no wall.</summary>
        internal static string[] LPumpReqs(bool right) { return Border(4, 5, right ? 9 : 10, "TILWall", -1, null); }
        internal static string[] LPumpForbids(bool right) { return Border(4, 5, right ? 9 : 10, "TILFixture", right ? 14 : 13, "TILWall"); }

        /// <summary>A loose L-pump on the floor: six item tiles, as the stock loose pump's three.</summary>
        internal static string[] LPumpLooseAdds() { return TankModel.Footprint(2, 3, "TILItemAdds"); }
        internal static string[] LPumpLooseForbids() { return TankModel.Bordered(2, 3, "TILItemForbids"); }

        private static string[] Border(int cols, int rows, int at, string what, int at2, string what2)
        {
            string[] a = new string[cols * rows];
            for (int i = 0; i < a.Length; i++) a[i] = "Blank";
            if (at >= 0) a[at] = what;
            if (at2 >= 0) a[at2] = what2;
            return a;
        }

        /// <summary>A point line ("TsPort1,-16,0") as its name and offset.</summary>
        internal static bool Parse(string line, out string name, out double x, out double y)
        {
            name = null; x = 0.0; y = 0.0;
            if (line == null) return false;
            string[] p = line.Split(',');
            if (p.Length != 3) return false;
            name = p[0];
            return double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out x) && double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out y);
        }
    }
}
