// Fixtures for the stage A equipment's pure parts: tank sizes, footprints, the station fill order and regional prices.
// Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using Torchship;

internal static partial class TorchTests
{
    private static void EquipmentModel()
    {
        Console.WriteLine("Equipment: tank sizes");
        TankSize s12 = TankModel.Sizes[0], s22 = TankModel.Sizes[1], s13 = TankModel.Sizes[2], s35 = TankModel.Sizes[3];
        True("four sizes, 1x2, 2x2, 1x3, 3x5", TankModel.Sizes.Length == 4 && s12.Key == "1x2" && s22.Key == "2x2" && s13.Key == "1x3" && s35.Key == "3x5");
        True("footprints as named", s12.W == 1 && s12.H == 2 && s22.W == 2 && s22.H == 2 && s13.W == 1 && s13.H == 3 && s35.W == 3 && s35.H == 5);
        Near("1x3 holds 2.5 m3 (ruled)", s13.Volume, 2.5, 0);
        Near("3x5 holds 12.4 m3 (ruled)", s35.Volume, 12.4, 0);
        Near("1x2 holds 1.75 m3 (proposal)", s12.Volume, 1.75, 0);
        Near("2x2 holds 3.9 m3 (proposal)", s22.Volume, 3.9, 0);
        True("the ruled sizes say so", s13.Ruled && s35.Ruled && !s12.Ruled && !s22.Ruled);
        Near("1x3 is 3.18 canisters", s13.Scale, 2.5 / 0.787, 1e-12);
        Near("3x5 full: 13,373 mol a canister, by volume", s35.FullMols, Math.Round(13373.0 * 12.4 / 0.787, 1), 0);
        Near("3x5 weighs the canister's 115 kg by volume", s35.Mass, Math.Round(115.0 * 12.4 / 0.787), 0);
        Near("1x2 costs the canister's $410 by volume", s12.Price, Math.Round(410.0 * 1.75 / 0.787), 0);
        Near("a damaged 1x2 costs the damaged canister's $53 by volume", s12.DamagedPrice, Math.Round(53.0 * 1.75 / 0.787), 0);
        True("bigger tanks take longer to fit", s35.Work(150) > s22.Work(150) && s22.Work(150) > s13.Work(150) && s13.Work(150) > s12.Work(150) && s12.Work(150) > 150);
        True("and take more damage before they break, never less than a canister", s35.Toughness > s12.Toughness && s12.Toughness >= 4);
        // Better per tile in the small sizes (the author: "you're just plain winning"); the long and broad ones at the stock big tank's 0.82.
        True("1x2 and 2x2 a little better per tile than the canister", s12.Volume / 2 > 0.787 && s22.Volume / 4 > 0.787);
        Near("1x3 per tile about the stock big tank's 0.82", s13.Volume / 3, 0.833, 0.02);
        Near("3x5 per tile about the stock big tank's 0.82", s35.Volume / 15, 0.827, 0.02);

        Console.WriteLine("Equipment: designations");
        True("O2, N2, CO2 and any gas", TankModel.Designations.Length == 4 && TankModel.Find("O2") != null && TankModel.Find("N2") != null && TankModel.Find("CO2") != null && TankModel.Find("Gas") != null);
        True("our any-gas tanks do not carry the stock IsVessel01", TankModel.Find("Gas").Mark != "IsVessel01" && TankModel.Find("Gas").StockMark == "IsVessel01");
        True("only O2 and N2 are sold at the kiosk", TankModel.Find("O2").Sold && TankModel.Find("N2").Sold && !TankModel.Find("CO2").Sold && !TankModel.Find("Gas").Sold);
        True("each names its stock canister", TankModel.Find("O2").StockFamily == "ItmRTAO2" && TankModel.Find("Gas").StockFamily == "ItmCanister01");

        Console.WriteLine("Equipment: footprints");
        string[] adds = TankModel.Footprint(3, 5, "TILFixtureAdds");
        True("3x5 adds 15 tiles", adds.Length == 15 && Array.TrueForAll(adds, a => a == "TILFixtureAdds"));
        string[] b = TankModel.Bordered(1, 1, "TILObstruction");
        True("1x1 bordered is the stock canister's 9, test in the middle", b.Length == 9 && b[4] == "TILObstruction" && b[0] == "Blank" && b[8] == "Blank");
        string[] b35 = TankModel.Bordered(3, 5, "TILFloor");
        int inner = 0;
        foreach (string s in b35) if (s == "TILFloor") inner++;
        True("3x5 bordered is 5 by 7 with 15 inside", b35.Length == 35 && inner == 15 && b35[0] == "Blank" && b35[5] == "Blank" && b35[6] == "TILFloor" && b35[8] == "TILFloor" && b35[9] == "Blank" && b35[34] == "Blank");
        True("a starting line reads back", TankModel.Head(TankModel.Line("StatMass", 1812)) == "StatMass" && TankModel.Amount(TankModel.Line("StatMass", 1812)) == 1812);
        True("small amounts keep their digits", TankModel.Amount(TankModel.Line("StatGasMolO2", 0.0001)) == 0.0001);

        Console.WriteLine("Equipment: station fill order");
        {
            // Two attached tanks with 30 and 10 kg of room; one marked tank with 50.
            double[] room = { 30, 10, 50 };
            int[] tier = { 0, 0, 1 };
            double[] a = FillPlan.Share(20, room, tier);
            Near("20 kg: attached share in proportion, 15", a[0], 15, 1e-12);
            Near("  and 5", a[1], 5, 1e-12);
            Near("  the marked tank gets nothing", a[2], 0, 0);
            a = FillPlan.Share(40, room, tier);
            True("40 kg: attached tanks full, nothing left", a[0] == 30 && a[1] == 10 && a[2] == 0);
            a = FillPlan.Share(65, room, tier);
            True("65 kg: attached full, 25 into the marked tank", a[0] == 30 && a[1] == 10 && Math.Abs(a[2] - 25) < 1e-12);
            a = FillPlan.Share(500, room, tier);
            True("more than there is room for: everything full, nothing past full", a[0] == 30 && a[1] == 10 && a[2] == 50);
            a = FillPlan.Share(-5, room, tier);
            True("a sale (negative) fills nothing", a[0] == 0 && a[1] == 0 && a[2] == 0);
            a = FillPlan.Share(10, new double[] { 0, 0, 40 }, tier);
            True("attached tanks already full: straight to the marked ones", a[0] == 0 && a[1] == 0 && a[2] == 10);
            a = FillPlan.Share(10, new double[] { -3, 20 }, new[] { 0, 0 });
            True("a tank over full takes nothing and gives nothing", a[0] == 0 && a[1] == 10);
            a = FillPlan.Share(10, new double[0], new int[0]);
            True("no tanks: nothing", a.Length == 0);
            a = FillPlan.Share(12, new double[] { 8, 8, 8 }, new[] { 1, 0, 1 });
            True("order given is kept; tier 0 first wherever it sits", a[1] == 8 && Math.Abs(a[0] - 2) < 1e-12 && Math.Abs(a[2] - 2) < 1e-12);
        }

        Console.WriteLine("Equipment: regional prices");
        {
            List<string> problems = new List<string>();
            Dictionary<string, double> o2 = RegionPrice.Parse(RegionPrice.DefaultO2, problems);
            Dictionary<string, double> n2 = RegionPrice.Parse(RegionPrice.DefaultN2, problems);
            True("the placeholder tables read cleanly", problems.Count == 0);
            string[] regions = { "OKLG", "EJDR", "HQCH", "VNCA", "MTRS", "MHNG", "MSUZ", "MVOL", "BCER", "JFTS", "JPTN", "SVIR" };
            bool all = true;
            foreach (string r in regions) all &= o2.ContainsKey(r) && n2.ContainsKey(r);
            True("every ATC region is priced", all);
            Near("K-Leg pays the game's price for O2", RegionPrice.Factor(o2, "OKLG"), 1, 0);
            Near("  and for N2", RegionPrice.Factor(n2, "OKLG"), 1, 0);
            foreach (Dictionary<string, double> t in new[] { o2, n2 })
            {
                double lo = double.MaxValue, hi = 0;
                foreach (double f in t.Values) { lo = Math.Min(lo, f); hi = Math.Max(hi, f); }
                True("dearest at most four times the cheapest (" + hi + " / " + lo + ")", hi / lo <= 4.0 + 1e-12);
            }
            True("He3 and heavy water: one price everywhere", RegionPrice.Parse(RegionPrice.DefaultHe3, null).Count == 0 && RegionPrice.Parse(RegionPrice.DefaultD2O, null).Count == 0);
            Near("a region not named pays the game's price", RegionPrice.Factor(o2, "ZZZZ"), 1, 0);
            Near("no region known: the game's price", RegionPrice.Factor(o2, null), 1, 0);
            Near("region codes in any case", RegionPrice.Factor(RegionPrice.Parse("vnca=2.5", null), "VNCA"), 2.5, 0);
            problems.Clear();
            Dictionary<string, double> bad = RegionPrice.Parse("OKLG=1, VNCA, MTRS=x, HQCH=50; BCER = 0.5", problems);
            True("bad entries are reported and left out", problems.Count == 3 && !bad.ContainsKey("VNCA") && !bad.ContainsKey("MTRS"));
            Near("  an extreme factor is kept to 10", RegionPrice.Factor(bad, "HQCH"), 10, 0);
            Near("  spaces and semicolons are fine", RegionPrice.Factor(bad, "BCER"), 0.5, 0);
        }
    }
}
