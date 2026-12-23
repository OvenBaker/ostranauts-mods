// The peroxide generator's, tank's and condenser's pure model (Torchship/Torch/PeroxideModel.cs). Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using System.Linq;
using AdAspera;
using Torchship;

internal static partial class TorchTests
{
    /// <summary>A generator or a condenser as Pairs is given it: its wall tiles from left to right, then its room tiles. x, y: its left wall tile.</summary>
    private static CoolantModel.Part Stands(string id, int wide, int x, int y, int quarter)
    {
        int cos = quarter == 0 ? 1 : quarter == 2 ? -1 : 0, sin = quarter == 1 ? 1 : quarter == 3 ? -1 : 0;
        List<int> xy = new List<int>();
        for (int into = 0; into < 2; into++) for (int i = 0; i < wide; i++) { xy.Add(x + cos * i + sin * into); xy.Add(y + sin * i - cos * into); }
        return Set(id, xy.ToArray());
    }

    private static CoolantModel.Part Set(string id, params int[] xy)
    {
        CoolantModel.Cell[] tiles = new CoolantModel.Cell[xy.Length / 2];
        for (int i = 0; i < tiles.Length; i++) tiles[i] = new CoolantModel.Cell(xy[2 * i], xy[2 * i + 1]);
        return new CoolantModel.Part { Id = id, Tiles = tiles };
    }

    private static string Text(Dictionary<string, string> pairs) { return string.Join(", ", pairs.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "-" + p.Value).ToArray()); }

    private static void PeroxideChecks()
    {
        Console.WriteLine("Peroxide: what a kilogram gives");
        const double flow = PeroxideModel.Burn, hour = 3600.0;
        PeroxideModel.Run one = PeroxideModel.Step(1.0, 1000.0, 0.0, 0.0);
        Near("a second of running burns 0.01 kg", one.Burnt, 0.01, 1e-12);
        Near("  and makes 3.6 kW", one.KWh * 3.6e6, 3600.0, 1e-12);
        Near("  and leaks 260 W into the room", one.RoomHeat, 260.0, 1e-12);
        Near("36 kg an hour", PeroxideModel.Step(hour, 1000.0, 0.0, 0.0).Burnt, 36.0, 1e-12);
        Near("the tank is 787 L of 1.39 kg/L", 787.0 * 1.39, PeroxideModel.TankFull, 0.001);
        Near("a full tank lasts 30 hours", PeroxideModel.Hours(PeroxideModel.TankFull), 30.4, 0.002);
        Near("  and gives 109 kWh", PeroxideModel.Step(1e9, PeroxideModel.TankFull, 0.0, 0.0).KWh, 109.4, 0.001);
        Near("each 1% of the flow is 212 W to shed", 0.01 * flow * PeroxideModel.RecoveryHeat, 212.0, 1e-9);

        Console.WriteLine("Peroxide: the radiator");
        const double area = 6.0, sunAtOneAU = 1361.0;
        double shade = PeroxideModel.Sheds(area, 1.0, 0.0, 0.0, 0.0, 0.0), absorb = 0.2;
        Near("6 m2 at 330 K in shade sheds 3.63 kW", shade, 3630.0, 0.002);
        Near("  17.1% of the flow", PeroxideModel.Share(shade), 0.171, 0.003);
        Near("  2.6 kg of oxygen an hour", PeroxideModel.Step(hour, 1000.0, PeroxideModel.Share(shade), 1000.0).OxygenKept, 2.6, 0.01);
        Near("  3.6 kg of water an hour", PeroxideModel.Step(hour, 1000.0, PeroxideModel.Share(shade), 1000.0).WaterLost, 3.6, 0.01);
        double lit = PeroxideModel.Sheds(area, 1.0, absorb * sunAtOneAU * area, 0.0, 0.0, 0.0);
        Near("facing the sun at 1 AU: about 9.4%", PeroxideModel.Share(lit), 0.094, 0.01);
        Near("damage takes its share", PeroxideModel.Share(PeroxideModel.Sheds(area * 0.5, 1.0, 0.0, 0.0, 0.0, 0.0)), PeroxideModel.Share(shade) / 2.0, 1e-9);
        True("swamped by the sun, it recovers nothing", PeroxideModel.Share(PeroxideModel.Sheds(area, 1.0, 5000.0, 0.0, 0.0, 0.0)) == 0.0);
        Near("indoors at one atmosphere and 293 K: the most", PeroxideModel.Share(PeroxideModel.ShedsIndoors(101.3, 293.0)), PeroxideModel.Most, 1e-12);
        Near("  at half an atmosphere: half of it", PeroxideModel.Share(PeroxideModel.ShedsIndoors(50.65, 293.0)), PeroxideModel.Most / 2.0, 1e-9);
        True("  in a room at 320 K: nothing", PeroxideModel.ShedsIndoors(101.3, 320.0) == 0.0);
        // Ad Aspera's own sum, asked for more than the radiator can do: it runs at its limit, here 330 K.
        Random r = new Random(330);
        bool same = true;
        for (int i = 0; i < 500; i++)
        {
            bool air = r.Next(2) == 0;
            double a = 1.0 + 12.0 * r.NextDouble(), view = 0.5 + 0.5 * r.NextDouble(), sun = 3000.0 * r.NextDouble(), sink = air ? 400.0 * r.NextDouble() : 0.0, film = air ? 30.0 * r.NextDouble() : 0.0, outT = air ? 200.0 + 300.0 * r.NextDouble() : 0.0;
            HeatPump.Balance b = HeatPump.Solve(1e9, 0.4, 200.0, PeroxideModel.CondenserTemp, a, view, sun, sink, film, outT);
            same &= b.Hot == PeroxideModel.CondenserTemp && Math.Abs(b.Net - PeroxideModel.Sheds(a, view, sun, sink, film, outT)) <= 1e-6 * Math.Max(1.0, b.Net);
        }
        True("in 500 skies it sheds what Ad Aspera's own radiator does at 330 K", same);

        Console.WriteLine("Peroxide: long steps, and what goes in comes out");
        PeroxideModel.Run dry = PeroxideModel.Step(6 * hour, 100.0, 0.15, 1000.0);
        Near("six hours on 100 kg: it burns 100 kg", dry.Burnt, 100.0, 0.0);
        Near("  and stops after 2.8 hours", dry.Seconds / hour, 100.0 / 36.0, 1e-12);
        Near("  with 10 kWh made", dry.KWh, 10.0, 1e-12);
        PeroxideModel.Run full = PeroxideModel.Step(6 * hour, 1000.0, 0.2, 3.0);
        Near("a receiver with room for 3 kg takes 3 kg", full.OxygenKept, 3.0, 0.0);
        Near("  and the rest goes overboard", full.OxygenLost, 216.0 * 0.2 * 0.42 - 3.0, 1e-9);
        PeroxideModel.Run wet = PeroxideModel.Step(6 * hour, 1000.0, 0.2, 3.0, 20.0);
        Near("water tanks with room for 20 L take 20 kg", wet.WaterKept, 20.0, 0.0);
        Near("  and the rest goes overboard", wet.WaterLost, 216.0 * 0.2 * 0.58 - 20.0, 1e-9);
        True("  and nothing else about it is different", wet.Burnt == full.Burnt && wet.KWh == full.KWh && wet.OxygenKept == full.OxygenKept && wet.RoomHeat == full.RoomHeat && wet.RadiatorHeat == full.RadiatorHeat && wet.PlumeHeat == full.PlumeHeat && wet.Vented == full.Vented);
        True("an empty tank gives nothing", PeroxideModel.Step(hour, 0.0, 0.2, 10.0).KWh == 0.0 && PeroxideModel.Step(hour, 0.0, 0.2, 10.0).RoomHeat == 0.0);
        True("no time, or time gone backwards: nothing", PeroxideModel.Step(0.0, 10.0, 0.2, 1.0).Burnt == 0.0 && PeroxideModel.Step(-5.0, 10.0, 0.2, 1.0).Burnt == 0.0);
        bool mass = true, energy = true, plume = true, steps = true;
        for (int i = 0; i < 500; i++)
        {
            double seconds = Math.Pow(10.0, 6.0 * r.NextDouble() - 1.0), fuel = r.Next(4) == 0 ? 0.5 * r.NextDouble() : 1094.0 * r.NextDouble(), share = 0.3 * r.NextDouble(), space = r.Next(3) == 0 ? 0.0 : 20.0 * r.NextDouble(), litres = r.Next(3) == 0 ? 0.0 : 30.0 * r.NextDouble();
            PeroxideModel.Run w = PeroxideModel.Step(seconds, fuel, share, space, litres);
            mass &= Math.Abs(w.Burnt - (w.OxygenKept + w.OxygenLost + w.WaterKept + w.WaterLost + w.Vented)) < 1e-9 * Math.Max(1.0, w.Burnt);
            energy &= Math.Abs(w.Burnt * PeroxideModel.Released - (w.KWh * 3.6e6 + w.RoomHeat + w.RadiatorHeat + w.PlumeHeat)) < 1e-6 * Math.Max(1.0, w.Burnt * PeroxideModel.Released);
            plume &= w.PlumeHeat >= 0.0 && w.Burnt <= fuel && w.OxygenKept <= space && w.WaterKept <= litres && w.WaterLost >= 0.0;
            // The same stretch in pieces of any size.
            double left = fuel, room = space, water = litres, kwh = 0.0, kept = 0.0, heat = 0.0, gone = 0.0;
            for (int n = 7; n > 0; n--)
            {
                double dt = n == 1 ? seconds - gone : (seconds - gone) * r.NextDouble();
                PeroxideModel.Run s = PeroxideModel.Step(dt, left, share, room, water);
                gone += dt; left -= s.Burnt; room -= s.OxygenKept; water -= s.WaterKept; kwh += s.KWh; kept += s.OxygenKept; heat += s.RoomHeat;
            }
            steps &= Math.Abs(kwh - w.KWh) < 1e-9 * Math.Max(1.0, w.KWh) && Math.Abs(kept - w.OxygenKept) < 1e-9 && Math.Abs(litres - water - w.WaterKept) < 1e-9 && Math.Abs(heat - w.RoomHeat) < 1e-6 * Math.Max(1.0, w.RoomHeat);
        }
        True("500 steps: every kilogram burnt is oxygen kept, oxygen lost, water kept, water lost or exhaust", mass);
        True("  every joule is electricity, room heat, radiator heat or plume", energy);
        True("  never more burnt than there was, nor more oxygen or water kept than there was room for", plume);
        True("  and one long step comes to the same as seven short ones", steps);
        True("a battery that is full: what waits is two seconds' worth, the rest is lost", PeroxideModel.Ready(5.0, 0.001, false) == 0.001 + PeroxideModel.Buffer && PeroxideModel.Ready(0.0015, 0.001, false) == 0.0015);
        True("  but nothing made in this step is cut, however long it was", PeroxideModel.Ready(21.6, 21.6, false) == 21.6);
        True("  what a gap of one to thirty minutes made stays on offer for as long again; the game sees to longer ones", PeroxideModel.Ready(1.2, 0.001, true) == 1.2 && PeroxideModel.Offered(60) == 0 && PeroxideModel.Offered(1200) == 1200 && PeroxideModel.Offered(1800) == 1800 && PeroxideModel.Offered(1801) == 0);

        Console.WriteLine("Peroxide: never a source of cheap oxygen");
        const double o2 = 13.2, h2o = 5.6;      // $ a kilogram, the game's
        const double sold = 8.4;                // the Ship's Water mod's water at a kiosk, by its standard settings
        Near("the oxygen and water in a kilogram are worth $8.79", PeroxideModel.Oxygen * o2 + PeroxideModel.Water * h2o, 8.79, 0.001);
        True("a fifth of them is worth less than the peroxide", PeroxideModel.Most * (PeroxideModel.Oxygen * o2 + PeroxideModel.Water * h2o) < PeroxideModel.Price);
        Near("  and with water at the Ship's Water mod's $8.40, $2.08", PeroxideModel.Most * (PeroxideModel.Oxygen * o2 + PeroxideModel.Water * sold), 2.08, 0.01);
        bool under = true, once = true;
        for (int i = 0; i < 300; i++)
        {
            // Generators and condensers scattered along a wall, each condenser with any radiator at all.
            List<CoolantModel.Part> gens = new List<CoolantModel.Part>(), conds = new List<CoolantModel.Part>();
            for (int x = 0; x < 16; x++) { int k = r.Next(4); if (k == 0) { gens.Add(Stands("g" + x, 2, x, 0, 0)); x++; } else if (k < 3) conds.Add(Stands("c" + x, 1, x, 0, 0)); }
            Dictionary<string, string> pairs = PeroxideModel.Pairs(conds, gens);
            once &= pairs.Values.Distinct().Count() == pairs.Count;
            double burnt = 0.0, worth = 0.0;
            foreach (CoolantModel.Part g in gens)
            {
                double share = pairs.ContainsValue(g.Id) ? PeroxideModel.Share(1e5 * r.NextDouble()) : 0.0;
                PeroxideModel.Run w = PeroxideModel.Step(hour * r.NextDouble() * 10.0, 1094.0, share, 1e9, 1e9);
                burnt += w.Burnt;
                worth += w.OxygenKept * o2 + w.WaterKept * sold;
            }
            under &= gens.Count == 0 || worth < burnt * PeroxideModel.Price;
        }
        True("in 300 layouts with any radiators, what is recovered is worth less than what was burnt", under);
        True("  and no generator has two condensers", once);

        Console.WriteLine("Peroxide: which condenser, which radiator");
        for (int q = 0; q < 4; q++)
        {
            // A generator whose left wall tile is at 0,0, turned; places counted from there to its right and up, outwards.
            int cos = q == 0 ? 1 : q == 2 ? -1 : 0, sin = q == 1 ? 1 : q == 3 ? -1 : 0;
            Func<int, int, int, string> joins = (right, up, turn) => Text(PeroxideModel.Pairs(new[] { Stands("c", 1, cos * right - sin * up, sin * right + cos * up, (q + turn) % 4) }, new[] { Stands("g", 2, 0, 0, q) }));
            Same("turned " + 90 * q + ": a condenser directly to the generator's left, turned as it is, is joined to it", joins(-1, 0, 0), "c-g");
            Same("  not on its right, not a tile further off, not in front, behind or across a corner", joins(2, 0, 0) + joins(3, 0, 0) + joins(-2, 0, 0) + joins(-1, 1, 0) + joins(-1, -1, 0) + joins(0, 1, 0) + joins(1, -2, 0), "");
            string other = "";
            for (int turn = 1; turn < 4; turn++) for (int x = -3; x < 5; x++) for (int y = -3; y < 4; y++) other += joins(x, y, turn);
            Same("  nor turned any other way, wherever it stands", other, "");
        }
        Same("a condenser between two generators works for the one on its right", Text(PeroxideModel.Pairs(new[] { Stands("c", 1, 2, 0, 0) }, new[] { Stands("g", 2, 0, 0, 0), Stands("h", 2, 3, 0, 0) })), "c-h");
        Func<CoolantModel.Cell, bool> along = c => c.Y == 0 && c.X >= 0 && c.X < 40;
        CoolantModel.Part[] none = new CoolantModel.Part[0];
        Func<CoolantModel.Part[], CoolantModel.Part[], CoolantModel.Part[], CoolantModel.Part[], string> solve = (coolers, conds, rads, pumps) =>
        {
            List<CoolantModel.Link> cold = CoolantModel.Solve(coolers, PeroxideModel.ForCoolers(coolers, conds, rads, pumps, along), none, pumps, along);
            return Text(cold) + " | " + Text(PeroxideModel.Links(conds, rads, pumps, cold, along));
        };
        Same("one radiator, a cooler and a condenser, both new: the cooler has it", solve(new[] { Set("cooler", 9, 0) }, new[] { Set("cond", 5, 0) }, new[] { Set("rad", 4, 0) }, none), "cooler-rad 5 | ");
        CoolantModel.Part had = Set("cooler", 9, 0), cond = Set("cond", 5, 0);
        had.Radiator = "rad"; cond.Radiator = "rad";
        Same("the condenser had it, but so did the cooler: the cooler's", solve(new[] { had }, new[] { cond }, new[] { Set("rad", 4, 0) }, none), "cooler-rad 5 | ");
        Same("the condenser had it and the cooler is new: it stays with the condenser", solve(new[] { Set("cooler", 9, 0) }, new[] { cond }, new[] { Set("rad", 4, 0) }, none), " | cond-rad 1");
        CoolantModel.Part picked = Set("cooler", 9, 0);
        picked.Chosen = "rad";
        Same("  until someone gives it to the cooler by hand", solve(new[] { picked }, new[] { cond }, new[] { Set("rad", 4, 0) }, none), "cooler-rad 5 | ");
        cond.Radiator = "far";
        Same("one it had and cannot reach any more is no longer kept for it", solve(new[] { Set("cooler", 30, 0) }, new[] { cond }, new[] { Set("far", 35, 0) }, none), "cooler-far 5 | ");
        Same("two condensers and one radiator: they never share", solve(none, new[] { Set("a", 5, 0), Set("b", 7, 0) }, new[] { Set("rad", 4, 0) }, none), " | a-rad 1");
        Same("eight tiles, and sixteen with a pump", solve(none, new[] { Set("a", 0, 0) }, new[] { Set("rad", 9, 0) }, none) + " / " + solve(none, new[] { Set("a", 0, 0) }, new[] { Set("rad", 16, 0) }, new[] { Set("P", 8, 0) }), " |  /  | a-rad 16 P");
        Same("a pump that works for a cooler is not the condenser's too", solve(new[] { Set("cooler", 0, 0) }, new[] { Set("cond", 2, 0) }, new[] { Set("r1", 14, 0), Set("r2", 16, 0) }, new[] { Set("P", 8, 0) }), "cooler-r1 14 P | ");
        // Without a condenser aboard nothing is held back, so the coolers' own sum is asked the same question.
        CoolantModel.Part[] all = { Set("r1", 1, 0), Set("r2", 2, 0) };
        True("no condenser: every radiator is left to the coolers, in the same order", PeroxideModel.ForCoolers(new[] { had }, none, all, none, along).SequenceEqual(all));

        Console.WriteLine("Peroxide: the jets");
        Func<double, double, double, double, PeroxideModel.Jets> pair = (stock, gas, ours, peroxide) => new PeroxideModel.Jets
        {
            Gas = new PeroxideModel.Kind { Count = (int)stock, Strength = stock, Exhaust = stock > 0 ? 1.0 : 0.0, Fuel = gas },
            Peroxide = new PeroxideModel.Kind { Count = (int)ours, Strength = ours, Exhaust = ours > 0 ? PeroxideModel.JetExhaust : 0.0, Fuel = peroxide },
        };
        PeroxideModel.Jets both = pair(3, 50, 2, 500);
        double kgGas, kgPer;
        Near("three stock jets and two of ours: strength 5", both.Strength, 5.0, 1e-12);
        Near("  thrust 6.6", both.Strength * both.Exhaust, 6.6, 1e-12);
        both.Share(10.0, out kgGas, out kgPer);
        Same("  10 kg is 6 of gas and 4 of peroxide", kgGas.ToString("0.000") + " " + kgPer.ToString("0.000"), "6.000 4.000");
        both.Share(100.0, out kgGas, out kgPer);
        Same("  100 kg is the 50 of gas there are and 40 of peroxide: the other makes up for nothing", kgGas.ToString("0.000") + " " + kgPer.ToString("0.000"), "50.000 40.000");
        Same("one kind dry: the other's strength and factor alone", pair(3, 0, 2, 500).Strength + " " + pair(3, 0, 2, 500).Exhaust + ", " + pair(3, 50, 2, 0).Strength + " " + pair(3, 50, 2, 0).Exhaust, "2 1.8, 3 1");
        Same("both dry: every jet, as the game has a stock ship", pair(3, 0, 2, 0).Strength.ToString(), "5");
        Near("gas with no stock jet to burn it is not counted", pair(0, 50, 2, 500).Fuel, 500.0, 1e-12);
        // Spending all at once is the same as spending it bit by bit.
        System.Random r2 = new System.Random(3);
        bool steady = true, all2 = true;
        for (int i = 0; i < 500; i++)
        {
            PeroxideModel.Jets j = pair(1 + r2.Next(4), r2.NextDouble() * 50, 1 + r2.Next(4), r2.NextDouble() * 50), step = j;
            double push = j.Push * r2.NextDouble(), g0 = 0, p0 = 0;
            j.Spend(push, out kgGas, out kgPer);
            for (int k = 0; k < 200; k++) { double a, b; step.Spend(push / 200, out a, out b); g0 += a; p0 += b; step.Gas.Fuel -= a; step.Peroxide.Fuel -= b; }
            steady &= Math.Abs(kgGas - g0) < 0.05 && Math.Abs(kgPer - p0) < 0.05;
            all2 &= Math.Abs(kgGas + kgPer * PeroxideModel.JetExhaust - push) < 0.05 && kgGas <= j.Gas.Fuel && kgPer <= j.Peroxide.Fuel;
        }
        True("a record's use taken out at once: what was given, and the same from each tank as bit by bit (500 ships)", steady && all2);
        Near("a kilogram of push costs $1.33 on peroxide", PeroxideModel.Price / PeroxideModel.JetExhaust, 1.33, 0.004);
    }
}
