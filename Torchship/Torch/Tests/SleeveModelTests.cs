// Fixtures for the cooling sleeve, the pure parts: Ad Aspera's jacket arithmetic (JacketModel) worked through a pull-down,
// a hold and a power cut on a stock canister of nitrogen, against the workshop pages' figures; the station fill's quote;
// relief and bursting on warming; the pump step at a ceiling; and the cold flood's sums.
// Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using AdAspera;
using Torchship;

internal static partial class TorchTests
{
    private const double GasCv = 20.8, ShellCp = 950.0, ShellGas = 100.0, KgN2 = 0.028013398870825768, KgO2 = 0.03199880197644234;

    /// <summary>A vessel in a sleeve as Ad Aspera steps it: gas and shell trade heat, and the jacket and head act on the shell.</summary>
    private sealed class Sleeved
    {
        internal double Gas, Shell, Volume = 0.787, Mass = 230.0, Mols = 13373.0, Around = 293.0;
        internal double Taken, Used, Leaked, Watts, Seconds, MostRoom, MostWatts;
        internal void Run(double seconds, double dt, double head, double set, Func<Sleeved, bool> until = null)
        {
            double area = 4.836 * Math.Pow(Volume, 2.0 / 3.0), cg = Mols * GasCv, cs = Mass * ShellCp;
            for (double t = 0; t < seconds; t += dt)
            {
                double inverse = 1.0 / cs + 1.0 / cg, q = (Shell - Gas) * (1.0 - Math.Exp(-ShellGas * area * inverse * dt)) / inverse;
                Gas += q / cg; Shell -= q / cs;
                JacketModel.Result r = JacketModel.Step(Shell, cs, Around, double.PositiveInfinity, SleeveModel.Conductance(Volume), head, SleeveModel.RatedWatts, set, 0.5, dt);
                Shell = r.Outer; Taken += r.Cooled; Used += r.Electric; Leaked += r.Leak; Watts = r.Electric / dt; Seconds += dt;
                MostWatts = Math.Max(MostWatts, Watts); MostRoom = Math.Max(MostRoom, (r.Cooled + r.Electric) / dt);
                if (until != null && until(this)) return;
            }
        }
        internal double Kpa { get { return Mols * FittingModel.R * Gas / Volume; } }
    }

    /// <summary>One nitrogen tank at a refuel kiosk: what is in it, and the sleeve on it (set point 0: none).</summary>
    private sealed class Berth
    {
        internal double Kg, Temp = 293, Set, Volume = 0.787, Bought;
        internal bool Running;
        internal int Tier;
        internal double Mols { get { return Kg / KgN2; } }
        internal double Kpa { get { return Mols * FittingModel.R * Temp / Volume; } }
        internal double Fill { get { return Set > 0 ? JacketModel.FillTemperature(Running, Set, Temp, 293) : Temp; } }
        internal double Room { get { double cap, aboard; SleeveModel.Quote(Volume, 41400, Kpa, Temp, Fill, KgN2, out cap, out aboard); return Math.Max(0, cap - aboard); } }
    }

    /// <summary>One purchase, as the kiosk's row is quoted and shared out; a tank given gas leaves at its fill temperature.</summary>
    private static double Buy(double kg, params Berth[] tanks)
    {
        double[] give = FillPlan.Share(kg, Array.ConvertAll(tanks, t => t.Room), Array.ConvertAll(tanks, t => t.Tier));
        double billed = 0;
        for (int i = 0; i < tanks.Length; i++)
        {
            tanks[i].Bought = give[i]; billed += give[i];
            if (give[i] > 0) { double t = tanks[i].Fill; tanks[i].Kg += give[i]; tanks[i].Temp = t; }
        }
        return billed;
    }

    private static void StationVisits(double warm)
    {
        Console.WriteLine("Cooling sleeve: one visit to a station");
        Berth full = new Berth { Kg = warm, Set = 180, Running = true };
        Near("a warm, full canister with a running sleeve is quoted 235 kg", full.Room, 235.0, 0.005);
        Near("  and billed for just that", Buy(full.Room, full), 235.0, 0.005);
        Near("  leaving with 610 kg", full.Kg, 610.0, 0.002);
        True("  at 180 K, at its rating, with no more to sell it", full.Temp == 180 && Math.Abs(full.Kpa - 41400) < 0.01 && full.Room < 1e-6);
        Berth empty = new Berth { Set = 180, Running = true };
        Near("a warm, empty one buys all 610 kg in one visit", Buy(empty.Room, empty), 610.0, 0.002);
        True("  at 180 K and its rating", empty.Temp == 180 && Math.Abs(empty.Kpa - 41400) < 0.01);
        Berth part = new Berth { Kg = warm, Set = 180, Running = true };
        Near("100 kg of the 235: billed for 100", Buy(100, part), 100.0, 1e-12);
        True("  still leaving at 180 K, under its rating", part.Temp == 180 && part.Kpa < 41400);
        Near("  and quoted the other 135 kg next time", part.Room, 135.2, 0.005);
        Berth deep = new Berth { Kg = warm, Set = 130, Running = true };
        Near("set to 130 K, the same canister buys 470 kg more", Buy(deep.Room, deep), 470.0, 0.002);
        True("  leaving with 844 kg at 130 K", Math.Abs(deep.Kg - 844.5) < 0.5 && deep.Temp == 130 && Math.Abs(deep.Kpa - 41400) < 0.01);
        Berth none = new Berth { Kg = warm, Set = 180, Running = true };
        True("nothing bought: nothing billed, nothing chilled", Buy(0, none) == 0 && none.Temp == 293 && none.Kg == warm);
        Berth cold = new Berth { Kg = 700, Temp = 130, Set = 180, Running = true };
        Near("a tank chilled to 130 K, holding more than it could at 180 K, is sold nothing on 180 K", cold.Room, 0.0, 0);

        Berth sleeved = new Berth { Set = 180, Running = true }, bare = new Berth();
        double room = sleeved.Room + bare.Room;
        Near("two empty canisters, one sleeved: quoted 610 and 375 kg", room, 984.6, 0.002);
        Near("  half the quote is billed as half", Buy(room / 2, sleeved, bare), room / 2, 1e-12);
        True("  each getting half its own room, the sleeved one at 180 K and the bare one as it was", Math.Abs(sleeved.Bought - 304.9) < 0.5 && Math.Abs(bare.Bought - 187.3) < 0.5 && sleeved.Temp == 180 && bare.Temp == 293);
        Berth joined = new Berth { Kg = warm, Set = 180, Running = true }, marked = new Berth { Kg = warm, Set = 180, Running = true, Tier = 1 };
        Buy(200, joined, marked);
        True("attached before marked: 200 kg all goes to the attached one; the marked one, given nothing, stays warm", joined.Bought == 200 && joined.Temp == 180 && marked.Bought == 0 && marked.Temp == 293);
        Buy(joined.Room + marked.Room, joined, marked);
        True("  the rest of the quote fills both, at 180 K", Math.Abs(joined.Kg - 609.9) < 0.5 && Math.Abs(marked.Kg - 609.9) < 0.5 && marked.Temp == 180);
        Berth stopped = new Berth { Kg = warm, Set = 180, Running = false };
        Near("sleeve off or without power: a warm fill, so a warm, full one is quoted nothing", stopped.Room, 0.0, 1e-6);

        Console.WriteLine("Cooling sleeve: a row with a tank over its full load");
        // Chilled to 130 K and then set to 180 K, or filled at 180 K and the sleeve then off: it takes nothing, and takes nothing from the others.
        foreach (Berth over in new[] { new Berth { Kg = 844, Temp = 130, Set = 180, Running = true }, new Berth { Kg = 610, Temp = 180, Set = 180, Running = false } })
        {
            Berth beside = new Berth(), half = new Berth { Kg = warm / 2 };
            double have, holds;
            Figures(out have, out holds, over, beside, half);
            Near("the row sells just what the other tanks take", holds - have, beside.Room + half.Room, 1e-9);
            Near("  with what the full one holds counted aboard", have, over.Kg + half.Kg, 1e-6);
            double kg = over.Kg;
            Near("  and all of it goes in and is billed", Buy(holds - have, over, beside, half), warm * 1.5, 1e-6);
            True("  none of it to the full one, which is left as it was", over.Kg == kg && over.Bought == 0 && beside.Room < 1e-6 && half.Room < 1e-6);
            Figures(out have, out holds, over, beside, half);
            True("  after which the row is just full, and still has its slider", (float)have <= (float)holds && holds - have < 1e-6);
        }
        double all, most;
        Figures(out all, out most, new Berth { Kg = 844, Temp = 130, Set = 180, Running = true });
        True("alone on its row it is just full, and the slider stays", (float)all <= (float)most);

        Console.WriteLine("The kiosk's slider, untouched");
        // GUIStationRow: slider = aboard / full, then purchased = full * slider - aboard, in floats.
        Random rnd = new Random(11);
        int hair = 0, taken = 0;
        float worst = 0;
        for (int i = 0; i < 200000; i++)
        {
            float[] f = new float[4];       // kept in memory: mono works out locals in double precision, which leaves no hair
            f[0] = (float)(100 + 300000 * rnd.NextDouble()); f[1] = (float)(f[0] * rnd.NextDouble());
            f[2] = f[1] / f[0]; f[3] = f[0] * f[2];
            f[3] -= f[1];
            float max = f[0], purchased = f[3];
            if (purchased != 0f) hair++;
            if (FillPlan.Buys(purchased, max)) taken++;
            worst = Math.Max(worst, Math.Abs(purchased) / max);
        }
        Console.WriteLine("      of 200,000 rows, " + hair + " left a hair over or under; the worst " + (worst * 1e9).ToString("0") + " billionths of the full load");
        True("none of them is a purchase", hair > 0 && taken == 0);
        True("a hundredth of a kilogram is, on a row of canisters", FillPlan.Buys(0.01f, 9000f) && !FillPlan.Buys(0.00001f, 610f) && !FillPlan.Buys(0f, 0f) && !FillPlan.Buys(-1f, 610f));
        True("the kiosk's empty fill of a row's first tank conditions no gas; a real one does; taking some out is none",
            !StationModel.Delivered(new double[0]) && !StationModel.Delivered(new[] { 0.0, 0.0004 }) && StationModel.Delivered(new[] { 0.0, 0.01 / KgN2 }) && StationModel.Delivered(new[] { 0.01 / KgO2 }) && !StationModel.Delivered(new[] { -5.0 }));
    }

    /// <summary>The figures the kiosk's row shows for these tanks: the mod's own sum.</summary>
    private static void Figures(out double have, out double holds, params Berth[] tanks)
    {
        double[] aboard = new double[tanks.Length], cap = new double[tanks.Length];
        for (int i = 0; i < tanks.Length; i++) SleeveModel.Quote(tanks[i].Volume, 41400, tanks[i].Kpa, tanks[i].Temp, tanks[i].Fill, KgN2, out cap[i], out aboard[i]);
        FillPlan.Row(aboard, cap, out have, out holds);
    }

    private static void SleeveChecks()
    {
        const double Hour = 3600.0;
        Console.WriteLine("Cooling sleeve: the jacket and the head");
        Near("leak through a canister's jacket at 180 K in a 293 K room, about 80 W (page)", SleeveModel.Conductance(0.787) * 113.0, 80.0, 0.02);
        double skin = 4.836 * Math.Pow(TankModel.CanisterVolume, 2.0 / 3.0);
        True("its mass and price: the air pump's, and 5 kg and $100 a square metre of a canister's surface; damaged, the pump's share",
            SleeveModel.Mass == Math.Round(11 + 5 * skin) && SleeveModel.Price == 10 * Math.Round((2050 + 100 * skin) / 10) && SleeveModel.DamagedPrice == Math.Round(SleeveModel.Price * 510 / 2050));

        Sleeved pull = new Sleeved { Gas = 293, Shell = 293 };
        pull.Run(4 * Hour, 1.0, SleeveModel.HeadWatts, 180.0);
        Near("four hours in, the tank is down to about 239 K", pull.Gas, 239.0, 0.01);
        pull.Run(100 * Hour, 1.0, SleeveModel.HeadWatts, 180.0, s => s.Gas <= 180.5);
        Console.WriteLine("      pull-down 293 to 180 K: " + (pull.Seconds / Hour).ToString("0.0") + " h, " + (pull.Taken / 1e6).ToString("0.0") + " MJ taken out (" + (pull.Leaked / 1e6).ToString("0.0") + " of it leaked in), " + (pull.Used / 1e6).ToString("0.0") + " MJ of electricity");
        Near("pulling a full canister of nitrogen from 293 K to 180 K takes 56 MJ out of gas and shell (page)", (pull.Taken - pull.Leaked) / 1e6, 56.0, 0.01);
        Near("  in about 13 hours (page)", pull.Seconds / Hour, 13.3, 0.03);
        True("  never drawing more than its rating", pull.MostWatts <= SleeveModel.RatedWatts + 1e-6 && pull.MostWatts > SleeveModel.RatedWatts - 1);
        Near("  its room gets 3.0 kW at the most (page)", pull.MostRoom, 3000.0, 0.01);
        Sleeved skip = new Sleeved { Gas = 293, Shell = 293 };
        skip.Run(100 * Hour, 60.0, SleeveModel.HeadWatts, 180.0, s => s.Gas <= 180.5);
        Near("  the same in the minute steps of a time skip", skip.Seconds, pull.Seconds, 0.002);
        Near("  2.3 kW at the start", SleeveModel.HeadWatts * (1 + 1 / JacketModel.HeadCop(0.5, 293.0, 293.0)), 2283.0, 0.01);
        Near("  and 1.6 kW at the end", SleeveModel.RatedWatts * (1 + JacketModel.HeadCop(0.5, 180.0, 293.0)), 1639.0, 0.01);
        Sleeved deeper = new Sleeved { Gas = 293, Shell = 293 };
        deeper.Run(200 * Hour, 1.0, SleeveModel.HeadWatts, 130.0, s => s.Gas <= 130.5);
        Console.WriteLine("      pull-down 293 to 130 K: " + (deeper.Seconds / Hour).ToString("0.0") + " h, " + (deeper.Used / 3.6e6).ToString("0.0") + " kWh");
        Near("down to 130 K takes about 33 hours", deeper.Seconds / Hour, 33.3, 0.03);

        Sleeved hold = new Sleeved { Gas = 180, Shell = 180 };
        hold.Run(20 * Hour, 1.0, SleeveModel.HeadWatts, 180.0);
        Near("holding 180 K draws about 125 W (page)", hold.Watts, 125.0, 0.02);
        Near("  and the gas stays there", hold.Gas, 180.0, 0.002);
        Sleeved deep = new Sleeved { Gas = 130, Shell = 130, Mols = 41400.0 * 0.787 / (FittingModel.R * 130) };
        deep.Run(20 * Hour, 1.0, SleeveModel.HeadWatts, 130.0);
        Console.WriteLine("      holding 130 K: " + deep.Watts.ToString("0") + " W (the page says 340)");
        Near("holding 130 K draws about 340 W (page; 2% over)", deep.Watts, 340.0, 0.03);

        True("a new sleeve is on 180 K; its marks say 230 or 130", SleeveModel.SetPoint(false, false) == 180 && SleeveModel.SetPoint(true, false) == 230 && SleeveModel.SetPoint(false, true) == 130);
        Sleeved mild = new Sleeved { Gas = 293, Shell = 293 };
        mild.Run(100 * Hour, 1.0, SleeveModel.HeadWatts, SleeveModel.Mild, s => s.Gas <= 230.5);
        Console.WriteLine("      pull-down 293 to 230 K: " + (mild.Seconds / Hour).ToString("0.0") + " h, " + (mild.Used / 3.6e6).ToString("0.0") + " kWh");
        Near("down to 230 K takes about 5 hours", mild.Seconds / Hour, 5.0, 0.03);
        Near("  and 3.8 kWh", mild.Used / 3.6e6, 3.8, 0.02);
        mild.Run(20 * Hour, 1.0, SleeveModel.HeadWatts, SleeveModel.Mild);
        Near("holding 230 K draws about 33 W", mild.Watts, 33.3, 0.02);

        Sleeved off = new Sleeved { Gas = 180, Shell = 180, Mols = 41400.0 * 0.787 / (FittingModel.R * 180) };
        off.Run(400 * Hour, 60.0, 0.0, 180.0, s => s.Kpa > 41400.0 * 1.1 + 150.0);
        Console.WriteLine("      no power, filled at 180 K: past the burst margin after " + (off.Seconds / Hour).ToString("0.0") + " h, at " + off.Gas.ToString("0.0") + " K and " + (off.Kpa / 1000).ToString("0.0") + " MPa");
        True("without power a tank filled at 180 K takes days, not minutes, to reach its burst margin", off.Seconds > 36 * Hour && off.Seconds < 96 * Hour);
        Near("  and shut in, it would reach 67 MPa at room temperature (page)", 21768.0 * FittingModel.R * 293.0 / 0.787 / 1000.0, 67.4, 0.01);
        JacketModel.Result air = JacketModel.Step(180, 218500, 293, 40000, 0.7, 0, 0, 180, 0.5, 60);
        Near("the heat that leaks in is what the room loses: two bodies, and never past the meeting point", JacketModel.Step(180, 1000, 293, 1000, 1e6, 0, 0, 180, 0.5, 60).Outer, 236.5, 1e-9);
        True("  a leak warms the vessel", air.Leak > 0 && air.Outer > 180);
        Near("a vessel colder than its set point is not cooled", JacketModel.Step(150, 218500, 293, 1e9, 0.7, 500, 1000, 180, 0.5, 1).Cooled, 0.0, 0);

        Console.WriteLine("Cooling sleeve: what it holds, and the station's bill");
        double cap, aboard;
        SleeveModel.Quote(0.787, 41400, 0, 293, 293, KgN2, out cap, out aboard); Near("375 kg of nitrogen at 293 K", cap, 375.0, 0.002);
        double warm = cap;
        SleeveModel.Quote(0.787, 41400, 0, 180, 180, KgN2, out cap, out aboard); Near("610 kg at 180 K", cap, 610.0, 0.002);
        SleeveModel.Quote(0.787, 41400, 0, 230, 230, KgN2, out cap, out aboard); Near("477 kg at 230 K", cap, 477.3, 0.001);
        SleeveModel.Quote(0.787, 41400, 0, 130, 130, KgN2, out cap, out aboard); Near("844 kg at 130 K", cap, 844.0, 0.002);
        SleeveModel.Quote(0.787, 41400, 41400 * 180.0 / 293.0, 180, 180, KgN2, out cap, out aboard);
        Near("a canister filled warm and chilled to 180 K has 375 kg aboard", aboard, warm, 1e-9);
        Near("  and is sold the 235 kg more it now takes", cap - aboard, 235.0, 0.005);
        SleeveModel.Quote(0.787, 41400, 41400 * 180.0 / 293.0, 180, 293, KgN2, out cap, out aboard);
        Near("  with the sleeve off it is full: nothing is sold that would be let out again", cap - aboard, 0.0, 1e-6);
        SleeveModel.Quote(0.787, 41400, 0, 180, 180, KgO2, out cap, out aboard); Near("oxygen the same way: 697 kg at 180 K", cap, 697.0, 0.002);
        StationVisits(warm);
        // Unsleeved: to the last bit what the kiosk quoted before there were sleeves.
        bool same = true;
        Random rnd = new Random(5);
        for (int i = 0; i < 20000; i++)
        {
            double v = 0.05 + 40 * rnd.NextDouble(), pmax = 500 + 41000 * rnd.NextDouble(), t = 60 + 400 * rnd.NextDouble(), p = pmax * 1.2 * rnd.NextDouble(), m = i % 2 == 0 ? KgN2 : KgO2;
            double before = v * pmax / 0.008314000442624092 / t * m;
            SleeveModel.Quote(v, pmax, p, t, t, m, out cap, out aboard);
            same &= cap == before && aboard == p / pmax * before;
        }
        True("a vessel with no sleeve is quoted exactly as before (20,000 at random, to the last bit)", same);

        Console.WriteLine("Cooling sleeve: the manoeuvring-gas gauge");
        foreach (double at in new[] { 180.0, 130.0 })
        {
            SleeveModel.Quote(0.787, 41400, 41400, at, at, KgN2, out cap, out aboard);
            double stock = 0.787 * 41400 / 293.0 / 0.008314000442624092 * KgN2;
            Near("a tank filled at " + at + " K reads 100%, where it read " + (100 * aboard / stock).ToString("0") + "%", aboard / (stock + SleeveModel.GaugeExtra(0.787, 41400, at, KgN2)), 1.0, 1e-9);
        }
        True("at 293 K and above the gauge is the game's", SleeveModel.GaugeExtra(0.787, 41400, 293, KgN2) == 0 && SleeveModel.GaugeExtra(0.787, 41400, 320, KgN2) == 0);

        Console.WriteLine("Cooling sleeve: an ammonia canister in one, for an evaporator");
        const double nh3Mols = CoolantModel.AmmoniaFill, KgNH3 = CoolantModel.AmmoniaMolar;
        True("cold ammonia is still ammonia to the evaporator, and boils for the same heat a kilogram", CoolantModel.AmmoniaTurn(nh3Mols, nh3Mols, true) == 0 && CoolantModel.BoilJoules(CoolantModel.BoilMols(1e6)) > 0.999e6);
        SleeveModel.Quote(0.787, 41400, nh3Mols * FittingModel.R * 293 / 0.787, 293, 180, KgNH3, out cap, out aboard);
        Near("the kiosk fills a sleeved one to 371 kg at 180 K", cap, 371.0, 0.003);
        Near("  with 228 kg aboard to start with", aboard, 227.8, 0.003);

        Console.WriteLine("Cooling sleeve and wall cooler in one room");
        // A 40-tile room's 100 m3 of air, sealed and with no other heat; a stock canister of nitrogen pulled down to 180 K in it.
        Func<double, double, double[]> cooled = (plate, area) =>
        {
            double roomAir = 293, n = 101.3 * 100 / (FittingModel.R * 293), hottest = 293, took = 0, used = 0, taken = 0, leaked = 0, dt = 5, cg = 13373.0 * GasCv, cs = 230.0 * ShellCp, tank = 293;
            for (double sec = 0; sec < 40 * 3600; sec += dt)
            {
                JacketModel.Result r = JacketModel.Step(tank, cg + cs, roomAir, n * GasCv, 0.7, SleeveModel.HeadWatts, SleeveModel.RatedWatts, 180, 0.5, dt);
                tank = r.Outer; used += r.Electric; taken += r.Cooled; leaked += r.Leak;
                roomAir += (r.Cooled + r.Electric - r.Leak) / (n * GasCv);
                if (plate > 0 && roomAir > 293)
                {
                    double q = Math.Min(HeatPump.Solve(plate, 0.5, HeatPump.Plate(roomAir), 450, area, 1, 0, 0, 0, 0).Cooling * dt, (roomAir - 293) * n * GasCv);
                    roomAir -= q / (n * GasCv); took += q;
                }
                hottest = Math.Max(hottest, roomAir);
                if (hottest > 1000) break;
            }
            return new[] { hottest, took, used, taken - leaked, (roomAir - 293) * n * GasCv, tank };
        };
        double[] none = cooled(0, 0), std = cooled(3000, 6.0), small = cooled(1000, 3.6);
        True("with no cooler the sleeve's heat cooks the air", none[0] > 400);
        True("a standard wall cooler holds the room within 1 K while the tank comes down (" + std[0].ToString("0.0") + " K)", std[0] < 294 && std[5] < 180.5);
        Near("  and takes out exactly what came out of the tank and the electricity", std[1] + std[4], std[2] + std[3], 1e-6);
        True("a small one falls well behind, since sleeve and electricity give off more than 1 kW all the way down (" + small[0].ToString("0") + " K)", small[0] > 294);

        Console.WriteLine("Cooling sleeve: warming, with and without a pressure valve");
        FittingModel.Vessel full = new FittingModel.Vessel(0.787, 180.0, 41400.0).With("N2", 41400.0 * 0.787 / (FittingModel.R * 180));
        double left = full.Total;
        for (double t = 180; t <= 293.0; t += 0.01)
        {
            FittingModel.Vessel v = new FittingModel.Vessel(0.787, t, 41400.0).With("N2", left);
            left -= FittingModel.Relief(v, FittingModel.Stops[FittingModel.DefaultStop].Setting(41400), 101.3, 1.0);
        }
        Near("with a valve on RATING it bleeds as it warms, and at 293 K holds a warm fill", left * KgN2, warm, 0.001);
        Near("  235 kg having gone into the room", (full.Total - left) * KgN2, 235.0, 0.005);

        Console.WriteLine("Cold flood");
        // The L-pump on turbo off a full 180 K canister, into a 20-tile room's 50 m3 held at 293 K.
        double step = 41400.0 * Parts.LPumpVolPerIntake * Parts.StockPumpTurbo / (FittingModel.R * 180.0);
        Console.WriteLine("      one intake of the L-pump moves " + (step * KgN2).ToString("0") + " kg in its first second");
        double into = 101.3, sent = 0;
        int seconds = 0;
        for (; seconds < 50 && into < 299.99; seconds++) { double s = step * SleeveModel.StepShare(300, into, 50, step, 180, 1.0); sent += s; into += s * FittingModel.R * 180 / 50; }
        True("the L-pump brings a small room to 300 kPa and no further, whatever the canister's pressure", into <= 300.0 + 1e-6 && into > 299.9);
        Near("  without the cut, a second's pumping begun just under the ceiling would end at 427 kPa", 300.0 + 2 * step * FittingModel.R * 180 / 50, 427.5, 0.001);
        Near("a step well under the ceiling is not touched", SleeveModel.StepShare(300, 0, 50, 10, 180, 1.0), 1.0, 0);
        Near("no ceiling, no cut", SleeveModel.StepShare(double.PositiveInfinity, 0, 50, 1e9, 180, 1.0), 1.0, 0);
        Near("nothing goes in above the ceiling", SleeveModel.StepShare(300, 301, 50, 10, 180, 1.0), 0.0, 0);
        double perKg = GasCv / KgN2;       // J/(kg K): what the game's gas carries
        Near("20 MJ out of a room by nitrogen let in at 180 K and out at 350 K: 158 kg (page)", 20e6 / (perKg * (350 - 180)), 158.0, 0.01);
        Near("  let in at 293 K: 473 kg (page)", 20e6 / (perKg * (350 - 293)), 473.0, 0.01);
        // The same worked through as the room cools, the gas leaving at the room's temperature of the moment: 20 tiles, 10 kJ/K each.
        Func<double, double, double, double> flood = (arriving, end, capacity) =>
        {
            double t = 393, kg = 0, d = 0.05;
            while (t > end) { t -= d * perKg * (t - arriving) / capacity; kg += d; if (kg > 5000) break; }
            return kg;
        };
        Console.WriteLine("      worked through from 393 K, floor alone (200 kJ/K): to 293 K, " + flood(180, 293, 200e3).ToString("0") + " kg at 180 K; to 303 K, "
            + flood(180, 303, 200e3).ToString("0") + " kg at 180 K, " + flood(293, 303, 200e3).ToString("0") + " kg at 293 K, which never gets to 293 K");
        Console.WriteLine("      with half of 18 wall tiles, as Ad Aspera counts structure (290 kJ/K): to 293 K, " + flood(180, 293, 290e3).ToString("0") + " kg at 180 K");
        Near("worked through, 180 K gas takes 171 kg: 8% over the page's average", flood(180, 293, 200e3), 171.0, 0.01);
    }
}
