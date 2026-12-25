// Fixtures for the stage A equipment's pure parts: tank sizes, footprints, the station fill order and regional prices.
// Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using System.Linq;
using Torchship;

internal static partial class TorchTests
{
    private static void EquipmentModel()
    {
        Console.WriteLine("Equipment: tank sizes");
        TankSize s12 = TankModel.Sizes[0], s22 = TankModel.Sizes[1], s13 = TankModel.Sizes[2], s35 = TankModel.Sizes[3], s44 = TankModel.Sizes[4];
        True("five sizes, 1x2, 2x2, 1x3, 3x5, 4x4", TankModel.Sizes.Length == 5 && s12.Key == "1x2" && s22.Key == "2x2" && s13.Key == "1x3" && s35.Key == "3x5" && s44.Key == "4x4");
        True("footprints as named", s12.W == 1 && s12.H == 2 && s22.W == 2 && s22.H == 2 && s13.W == 1 && s13.H == 3 && s35.W == 3 && s35.H == 5);
        Near("1x3 holds 2.5 m3 (ruled)", s13.Volume, 2.5, 0);
        Near("3x5 holds 12.4 m3 (ruled)", s35.Volume, 12.4, 0);
        Near("1x2 holds 1.75 m3 (proposal)", s12.Volume, 1.75, 0);
        Near("2x2 holds 3.9 m3 (proposal)", s22.Volume, 3.9, 0);
        True("the ruled sizes say so", s13.Ruled && s35.Ruled && !s12.Ruled && !s22.Ruled);
        Near("1x3 is 3.18 canisters", s13.Scale, 2.5 / 0.787, 1e-12);
        Near("3x5 full: 13,373 mol a canister, by volume", s35.FullMols, Math.Round(13373.0 * 12.4 / 0.787, 1), 0);

        Console.WriteLine("Equipment: two families of tank, by the stock vessel each grew from (the author, 22 Dec)");
        True("1x2 and 1x3 grew from the canister, 2x2 and 3x5 from the bulk tanks", s12.Origin == TankOrigin.Canister && s13.Origin == TankOrigin.Canister && s22.Origin == TankOrigin.Bulk && s35.Origin == TankOrigin.Bulk);
        // The stock vessels themselves, as sizes of each family: every figure lands on the stock one (weights: Ad Aspera's).
        TankSize canister = new TankSize("1x1", 1, 1, 0.787, TankOrigin.Canister, "", false, false);
        TankSize shortTank = new TankSize("5x5", 5, 5, 4.04, TankOrigin.Bulk, "", true, false), big = new TankSize("7x7", 7, 7, 40.4, TankOrigin.Bulk, "", true, false);
        True("the canister is on its family's lines: 230 kg, $410, $53 damaged, install 150, repair 250, toughness 4",
            canister.Mass == 230 && canister.Price == 410 && canister.DamagedPrice == 53 && canister.Work(150) == 150 && canister.Work(250) == 250 && canister.Toughness == 4);
        True("the D2O Short Tank is on the bulk curve: $2,062, install 800, toughness 14", shortTank.Price == 2062 && shortTank.Work(150) == 800 && shortTank.Toughness == 14);
        True("and the 7x7 N2 tank: $6,542, install 1,400, toughness 40", big.Price == 6542 && big.Work(150) == 1400 && big.Toughness == 40);
        Near("the 7x7 weighs 6.7 t as a vessel alone", big.Mass, 6700, 0);
        Near("  the curve meets both exactly, before rounding", TankModel.BulkCurve(4.04, 2062, 6542) + TankModel.BulkCurve(40.4, 2062, 6542), 2062 + 6542, 1e-9);
        True("weights: 1x2 511 kg, 1x3 731, 2x2 647, 3x5 2,056", s12.Mass == 511 && s13.Mass == 731 && s22.Mass == 647 && s35.Mass == 2056);
        True("prices: 1x2 $912, 1x3 $1,302, 2x2 $2,026, 3x5 $3,618", s12.Price == 912 && s13.Price == 1302 && s22.Price == 2026 && s35.Price == 3618);
        True("damaged, the canister's share: $118, $168, $262, $468", s12.DamagedPrice == 118 && s13.DamagedPrice == 168 && s22.DamagedPrice == 262 && s35.DamagedPrice == 468);
        True("installing: 224, 267, 793, 1,051", s12.Work(150) == 224 && s13.Work(150) == 267 && s22.Work(150) == 793 && s35.Work(150) == 1051);
        True("toughness: 6, 7, 14, 23", s12.Toughness == 6 && s13.Toughness == 7 && s22.Toughness == 14 && s35.Toughness == 23);
        True("a bigger tank weighs more within its family", s13.Mass > s12.Mass && s35.Mass > s22.Mass);
        True("the step between families: the 2x2 holds more than the 1x3 and weighs less", s22.Volume > s13.Volume && s22.Mass < s13.Mass);
        True("bigger tanks cost more, take longer to fit and take more damage", s35.Price > s22.Price && s22.Price > s13.Price && s13.Price > s12.Price
            && s35.Work(150) > s22.Work(150) && s22.Work(150) > s13.Work(150) && s13.Work(150) > s12.Work(150)
            && s35.Toughness > s22.Toughness && s22.Toughness > s13.Toughness && s13.Toughness >= s12.Toughness);
        // Better per tile in the small sizes (the author: "you're just plain winning"); the long and broad ones at the stock big tank's 0.82.
        True("1x2 and 2x2 a little better per tile than the canister", s12.Volume / 2 > 0.787 && s22.Volume / 4 > 0.787);
        Near("1x3 per tile about the stock big tank's 0.82", s13.Volume / 3, 0.833, 0.02);
        Near("3x5 per tile about the stock big tank's 0.82", s35.Volume / 15, 0.827, 0.02);

        Console.WriteLine("Equipment: the 4x4 bulk tank, set into the deck (the author, 25 Dec)");
        True("4 by 4, 13.2 m3 (ruled), a bulk tank, only it set into the deck", s44.W == 4 && s44.H == 4 && s44.Volume == 13.2 && s44.Ruled && s44.Origin == TankOrigin.Bulk && s44.Big && s44.UnderFloor
            && !s12.UnderFloor && !s22.UnderFloor && !s13.UnderFloor && !s35.UnderFloor);
        Near("  0.82 m3 a tile, the stock big tank's", s44.Volume / 16, 0.825, 0.01);
        Near("Ad Aspera's deck framing: 2.7 t off the stock 7x7's 6.7 t, over its 49 tiles", TankModel.DeckPerTile, 55.1, 0.001);
        TankSize big44 = new TankSize("7x7", 7, 7, 40.4, TankOrigin.Bulk, "", true, false, true);
        Near("  so the 7x7 set into the deck is Ad Aspera's 4.0 t", big44.Mass, 4000, 0);
        Near("the 4x4 weighs its share of the 7x7 by volume, less its 16 tiles of deck: 1,307 kg", s44.Mass, Math.Round(6700.0 * 13.2 / 40.4 - 16 * TankModel.DeckPerTile), 0);
        True("  and costs by the bulk curve: $" + s44.Price + ", install " + s44.Work(150) + ", toughness " + s44.Toughness,
            s44.Price > s35.Price && s44.Price < 6542 && s44.Work(150) > s35.Work(150) && s44.Toughness >= s35.Toughness);
        string[] ring = TankModel.UnderFloor(4, 4, "R", "H"), ringed = TankModel.UnderFloor(4, 4, "F", "F", "B"), big7 = TankModel.UnderFloor(7, 7, "R", "H");
        True("the 4x4: a ring of 12 tiles under the floor round a 2x2 head", ring.Length == 16 && Array.FindAll(ring, t => t == "R").Length == 12 && ring[5] == "H" && ring[6] == "H" && ring[9] == "H" && ring[10] == "H");
        True("  its requirements and forbids with a blank border", ringed.Length == 36 && ringed[0] == "B" && ringed[7] == "F" && ringed[35] == "B" && Array.FindAll(ringed, t => t == "F").Length == 16);
        True("the stock 7x7's own lists come out the same way: a ring two tiles deep round a 3x3 hatch", Array.FindAll(big7, t => t == "H").Length == 9 && big7[16] == "H" && big7[15] == "R" && big7[24] == "H" && big7[32] == "H");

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
        True("a starting line reads back", TankModel.Head(TankModel.Line("StatMass", 2056)) == "StatMass" && TankModel.Amount(TankModel.Line("StatMass", 2056)) == 2056);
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

        Console.WriteLine("Equipment: which canisters the kiosk's ammonia row fills");
        {
            True("an evaporator's, part used or run dry: first", CoolantModel.AmmoniaTurn(5000, 5000, true) == 0 && CoolantModel.AmmoniaTurn(0, 0, true) == 0 && CoolantModel.AmmoniaTurn(0.5, 0, true) == 0);
            True("another holding ammonia: after those", CoolantModel.AmmoniaTurn(5000, 5000, false) == 1);
            True("an empty canister elsewhere: not filled, it could be meant for anything", CoolantModel.AmmoniaTurn(0, 0, false) == -1);
            True("one holding another gas: never, wherever it stands", CoolantModel.AmmoniaTurn(5000, 0, true) == -1 && CoolantModel.AmmoniaTurn(5000, 0, false) == -1);
            True("a mix is ammonia from the share the evaporator takes", CoolantModel.AmmoniaTurn(1000, 950, false) == 1 && CoolantModel.AmmoniaTurn(1000, 949, true) == -1);
            // The kiosk's own sum for what a canister holds at its rating, for the stock 0.787 m3 at 41.4 MPa and 293 K.
            Near("a stock canister takes 228 kg", 0.787 * 41400 / 0.008314000442624092 / 293 * CoolantModel.AmmoniaMolar, 228, 1);
        }

        Console.WriteLine("Equipment: regional prices");
        {
            List<string> problems = new List<string>();
            Dictionary<string, double> o2 = RegionPrice.Parse(RegionPrice.DefaultO2, problems);
            Dictionary<string, double> n2 = RegionPrice.Parse(RegionPrice.DefaultN2, problems);
            Dictionary<string, double> nh3 = RegionPrice.Parse(RegionPrice.DefaultNH3, problems);
            Dictionary<string, double> h2o2 = RegionPrice.Parse(RegionPrice.DefaultH2O2, problems);
            Dictionary<string, double> he3 = RegionPrice.Parse(RegionPrice.DefaultHe3, problems);
            Dictionary<string, double> d2o = RegionPrice.Parse(RegionPrice.DefaultD2O, problems);
            True("the placeholder tables read cleanly", problems.Count == 0);
            string[] regions = { "OKLG", "EJDR", "HQCH", "VNCA", "MTRS", "MHNG", "MSUZ", "MVOL", "BCER", "JFTS", "JPTN", "SVIR" };
            bool all = true;
            foreach (string r in regions) all &= o2.ContainsKey(r) && n2.ContainsKey(r) && nh3.ContainsKey(r) && h2o2.ContainsKey(r) && he3.ContainsKey(r) && d2o.ContainsKey(r);
            True("every ATC region is priced", all);
            Near("K-Leg pays the game's price for O2", RegionPrice.Factor(o2, "OKLG"), 1, 0);
            Near("  and for N2", RegionPrice.Factor(n2, "OKLG"), 1, 0);
            Near("  and for ammonia", RegionPrice.Factor(nh3, "OKLG"), 1, 0);
            True("  and for peroxide, as at Luna and Mars; the Venus aerostats pay the most", RegionPrice.Factor(h2o2, "OKLG") == 1 && RegionPrice.Factor(h2o2, "EJDR") == 1 && RegionPrice.Factor(h2o2, "MTRS") == 1 && RegionPrice.Factor(h2o2, "VNCA") == 4);
            foreach (Dictionary<string, double> t in new[] { o2, n2, nh3, h2o2, he3, d2o })
            {
                double lo = double.MaxValue, hi = 0;
                foreach (double f in t.Values) { lo = Math.Min(lo, f); hi = Math.Max(hi, f); }
                True("dearest at most four times the cheapest (" + hi + " / " + lo + ")", hi / lo <= 4.0 + 1e-12);
            }
            True("K-Leg, Mars and Deimos pay the set price for He3 and heavy water", new[] { "OKLG", "MTRS", "MVOL" }.All(r => RegionPrice.Factor(he3, r) == 1 && RegionPrice.Factor(d2o, r) == 1));
            Near("  He3 is cheapest at Luna, where it is mined", he3.Values.Min(), RegionPrice.Factor(he3, "EJDR"), 0);
            Near("  heavy water is cheapest at Europa, where it is made", d2o.Values.Min(), RegionPrice.Factor(d2o, "JPTN"), 0);
            True("  both are dearest at Mercury and the stations orbiting the Sun", new[] { "HQCH", "MHNG", "MSUZ" }.All(r => RegionPrice.Factor(he3, r) == he3.Values.Max() && RegionPrice.Factor(d2o, r) == d2o.Values.Max()));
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
