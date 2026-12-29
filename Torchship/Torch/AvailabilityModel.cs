using System;
using System.Collections.Generic;
using System.Linq;

namespace Torchship
{
    /// <summary>What a ship is, so far as our parts go: the first of these that is true of it.</summary>
    internal enum Hull { Reactor, Armed, Cabin, Small }

    /// <summary>
    /// A part of ours that takes a stock part's place on a share of ordinary ships. Both cover the same tiles, and every form
    /// of the stock part has one of ours of the same name ("Itm" + Stock + "Dmg", "Itm" + Ours + "Dmg").
    /// </summary>
    internal sealed class Swap
    {
        /// <summary>What it is, for the log; the stock part's name and ours, without the "Itm" and the form.</summary>
        internal readonly string Called, Stock, Ours;
        /// <summary>Every one aboard, or one.</summary>
        internal readonly bool All;
        private readonly double[] shares;

        /// <summary>The shares are of ships with a reactor; armed ones without; others with a cabin; and pods and racers.</summary>
        internal Swap(string called, string stock, string ours, bool all, double reactor, double armed, double cabin, double small)
        {
            Called = called; Stock = stock; Ours = ours; All = all; shares = new[] { reactor, armed, cabin, small };
        }

        internal double Share(Hull hull) { return shares[(int)hull]; }
    }

    /// <summary>Which of the game's lists a line of stock goes into. How each is found is in Availability.Lists.</summary>
    internal enum Shop
    {
        /// <summary>Every trader's list that sells a stock loose O2 or N2 canister: the supply kiosks, and K-Leg's prospector.</summary>
        Canisters,
        /// <summary>Every trader's list that sells a stock air pump: the supply kiosks and the Kang trader.</summary>
        AirPumps,
        /// <summary>K-Leg's Scrap Kiosk (the game's ItmOKLGSupplyKioskInv): mostly damaged parts, taken off wrecks.</summary>
        KLegScrap,
        /// <summary>
        /// What the game gives in place of one loose stock cooler (ItmCooler01OffLoose), in wrecks and holds. Each line is
        /// one part, so the chances of a line add to 1: a stock cooler found is always a cooler and a radiator.
        /// </summary>
        StockCooler,
        /// <summary>The same for one damaged loose stock cooler (ItmCooler01DmgLoose): among the scrap kiosks' damaged parts, and in wrecks.</summary>
        StockCoolerDamaged,
        /// <summary>K-Leg's fixer, a person.</summary>
        Fixer,
        /// <summary>The Flotilla's broker, a person.</summary>
        FlotillaBroker,
        /// <summary>
        /// What the furnishings kiosks draw KioskDraws times at a restock, in place of six stock coolers (their own
        /// "ItmCooler01OffLoose=1.0x6"): a cooler line and a radiator line, each with a chance of nothing.
        /// </summary>
        CoolantKiosk,
        /// <summary>The equipment sellers at the stations inside a planet's air (AtmosphericDocks).</summary>
        AtmosphericDocks,
        /// <summary>The scrap kiosk at those stations (AtmosphericScrap).</summary>
        AtmosphericScrap,
        /// <summary>The faction kiosk that sells Brave New World's railgun (the game's ItmFactionKioskBCRSInv).</summary>
        Railguns,
        /// <summary>The faction kiosk at Tharsis Landing on Mars (the game's ItmFactionKioskMTRSInv).</summary>
        Tharsis,
        /// <summary>The supply kiosks that sell the stock Course Plot module.</summary>
        NavModules,
        /// <summary>The Polaris trader at the San Diego Mall.</summary>
        Polaris,
        /// <summary>Every trader's list that sells a stock scrubber by name: the furnishings kiosks, two at Venus, and Kang's own counter (ExtractorParts.Sell).</summary>
        Scrubbers,
    }

    /// <summary>
    /// One line of a shop's stock, as the game reads it: one roll at each restock, and at most one of its picks comes,
    /// "part=chance" or "part=chancexcount", separated by "|". The chances of a line add to 1 at most.
    /// </summary>
    internal sealed class StockLine
    {
        internal readonly Shop Shop;
        /// <summary>Whose line it is, so each family adds its own: tanks, fittings, pump, hoses, coolant, peroxide, sleeve, console, tandem, wide, scoop, rail, oxygen, extractor, airdata, approach.</summary>
        internal readonly string Of;
        internal readonly string Line;
        internal StockLine(Shop shop, string of, string line) { Shop = shop; Of = of; Line = line; }
    }

    /// <summary>
    /// Which of our parts turn up on ordinary ships and how often, how a two-panel console found on one is laid out, and
    /// every shop's stock of our parts: the figures and the rules, with nothing of the game in them.
    /// </summary>
    internal static class AvailabilityModel
    {
        /// <summary>
        /// The table. Placeholders, the author's to change. A part of the same tiles and forms as a stock one is one more
        /// line. The electrojets' tiles are their own, so none of them can stand in for a stock jet here.
        /// </summary>
        internal static readonly Swap[] Swaps =
        {
            new Swap("a two-panel nav console", "StationNav", "TsStationNav2", false, 0.15, 0.15, 0.05, 0.0),
        };

        /// <summary>How often each module a found console has beyond the ship's own is there.</summary>
        internal const double Extra = 0.75;

        // ---------------------------------------------------------------- shops: every figure here, all placeholders

        // The scale (the author, 25 December 2026, from the stock shops' chance-based sellers), as the share of restocks
        // with at least one, at each of a part's own shops: the everyday parts 40 to 60 in 100, the ordinary ones 20 to 35,
        // the specialist ones 10 to 15; damaged, the common ones 10 to 25 and the rare ones 1 to 5. Each part has a line of
        // its own where its line would otherwise add to more than 1.
        internal const double Everyday = 0.5, Ordinary = 0.27, Specialist = 0.12, DamagedCommon = 0.15, DamagedRare = 0.03;

        /// <summary>
        /// Tanks where canisters (small) or the big N2 tank (big) are sold: for each size, the chance of each designation,
        /// N2, O2, CO2, any gas, each on a line of its own.
        /// </summary>
        internal static readonly KeyValuePair<string, double[]>[] TankStock =
        {
            new KeyValuePair<string, double[]>("1x2", new[] { Everyday, Everyday, Specialist, Specialist }),
            new KeyValuePair<string, double[]>("1x3", new[] { Everyday, Everyday, Specialist, Specialist }),
            new KeyValuePair<string, double[]>("2x2", new[] { Ordinary, Ordinary, Specialist, Specialist }),
            new KeyValuePair<string, double[]>("3x5", new[] { Ordinary, Specialist, Specialist, Specialist }),
            new KeyValuePair<string, double[]>("4x4", new[] { Ordinary, Specialist, Specialist, Specialist }),
        };
        internal static readonly string[] TankDesignations = { "N2", "O2", "CO2", "Gas" };

        /// <summary>
        /// Each colour of a hose, on one line a length, at the supply kiosks and K-Leg's Scrap Kiosk alike: with six colours,
        /// a hose of some kind on about 56 restocks in 100.
        /// </summary>
        internal static readonly KeyValuePair<string, double>[] HoseEach =
        {
            new KeyValuePair<string, double>("Short", 0.045),
            new KeyValuePair<string, double>("Medium", 0.04),
            new KeyValuePair<string, double>("Long", 0.035),
        };
        /// <summary>K-Leg's Scrap Kiosk, one line for every damaged hose: each colour of each length at this.</summary>
        internal const double HoseScrapDamaged = 0.015;

        /// <summary>
        /// What wrecks and holds give for one stock cooler: one cooler and one radiator, of every size, the standard cooler
        /// and the five-wide 450 K radiator (the stock cooler's own) the most often.
        /// </summary>
        internal static readonly KeyValuePair<string, double>[] CoolerEach =
        {
            new KeyValuePair<string, double>("CoolerSmall", 0.25), new KeyValuePair<string, double>("CoolerStd", 0.5), new KeyValuePair<string, double>("CoolerLarge", 0.25),
        };
        internal static readonly KeyValuePair<string, double>[] RadiatorEach =
        {
            new KeyValuePair<string, double>("Radiator5w450", 0.4), new KeyValuePair<string, double>("Radiator3w450", 0.15), new KeyValuePair<string, double>("Radiator7w450", 0.15),
            new KeyValuePair<string, double>("Radiator5w550", 0.12), new KeyValuePair<string, double>("Radiator3w550", 0.1), new KeyValuePair<string, double>("Radiator7w550", 0.08),
        };
        /// <summary>
        /// What one damaged stock cooler gives, among the scrap kiosks' damaged parts and in wrecks: a damaged pair, nearly
        /// always the standard cooler and the five-wide 450 K radiator, so the other sizes are rare there.
        /// </summary>
        internal static readonly KeyValuePair<string, double>[] DamagedCoolerEach =
        {
            new KeyValuePair<string, double>("CoolerSmall", 0.1), new KeyValuePair<string, double>("CoolerStd", 0.8), new KeyValuePair<string, double>("CoolerLarge", 0.1),
        };
        internal static readonly KeyValuePair<string, double>[] DamagedRadiatorEach =
        {
            new KeyValuePair<string, double>("Radiator5w450", 0.7), new KeyValuePair<string, double>("Radiator3w450", 0.06), new KeyValuePair<string, double>("Radiator7w450", 0.06),
            new KeyValuePair<string, double>("Radiator5w550", 0.06), new KeyValuePair<string, double>("Radiator3w550", 0.06), new KeyValuePair<string, double>("Radiator7w550", 0.06),
        };

        /// <summary>
        /// The furnishings kiosks: two draws a restock, each a chance of a cooler and a chance of a radiator. So the
        /// standard cooler and the five-wide 450 K radiator are there on about half the restocks, each other size on about
        /// one in five.
        /// </summary>
        internal const int KioskDraws = 2;
        internal const string CoolantKioskList = "ItmTsCoolantKiosk";
        internal static readonly KeyValuePair<string, double>[] KioskCoolerEach =
        {
            new KeyValuePair<string, double>("CoolerStd", 0.29), new KeyValuePair<string, double>("CoolerSmall", 0.1), new KeyValuePair<string, double>("CoolerLarge", 0.1),
        };
        internal static readonly KeyValuePair<string, double>[] KioskRadiatorEach =
        {
            new KeyValuePair<string, double>("Radiator5w450", 0.29), new KeyValuePair<string, double>("Radiator3w450", 0.1), new KeyValuePair<string, double>("Radiator7w450", 0.1),
            new KeyValuePair<string, double>("Radiator3w550", 0.1), new KeyValuePair<string, double>("Radiator5w550", 0.1), new KeyValuePair<string, double>("Radiator7w550", 0.1),
        };

        /// <summary>
        /// The atmospheric docks: the stations inside a planet's air, which are the Venus cloud cities (Long Beach Terminal,
        /// San Diego Mall, Cloudbreak and Porto do Encantado; Venus Orbital is above the air, and the Mars surface ports
        /// are in air too thin to bottle). Their sellers of equipment: the supply kiosks at Long Beach, Cloudbreak and
        /// Porto do Encantado, and the Kang trader at the San Diego Mall, who sells the stock intakes and air machines.
        /// </summary>
        internal static readonly string[] AtmosphericDocks = { "ItmSupplyKioskVNCAInv", "ItmSupplyKioskVCBRInv", "ItmSupplyKioskVENCInv", "ItmTraderSanDiegoKangInv" };
        /// <summary>The Aerostat scrap kiosk, at Cloudbreak and Porto do Encantado.</summary>
        internal static readonly string[] AtmosphericScrap = { "ItmAerostatScrapKioskInv" };

        /// <summary>The Polaris trader's stock of each console it sells, as ConsoleModel.Kinds takes it: the chance, then the number.</summary>
        internal const string PolarisTwoPanel = "1.0x0-2", PolarisTandem = "1.0x1";

        private static readonly string[] Colours = HoseModel.Colours.Select(c => c.Key).ToArray();      // before Stock, which uses it

        /// <summary>Every other line, by shop. The hoses come from the tables above; the electrojets and gas heaters have their odds in ElectrojetModel's table, on this scale.</summary>
        internal static readonly StockLine[] Stock = Lines();

        private static StockLine[] Lines()
        {
            var s = new List<StockLine>();
            Action<Shop, string, string> add = (shop, of, line) => s.Add(new StockLine(shop, of, line));

            // A shop rounds a count here up to a whole number: x0-2 is one or two, x0-4 is one to four, and x1-2 would always be two.
            // The supply kiosks, where the stock canisters are.
            add(Shop.Canisters, "fittings", "ItmTsCouplerCrossLoose=" + Chance(Everyday) + "x1");
            add(Shop.Canisters, "fittings", "ItmTsCouplerBarLoose=0.45x1");
            add(Shop.Canisters, "fittings", "ItmTsPriorityCrossLoose=0.25x1|ItmTsPriorityBarLoose=0.22x1");
            add(Shop.Canisters, "fittings", "ItmTsSwitchConnLoose=0.25x1|ItmTsSplitterLoose=0.25x1");
            add(Shop.Canisters, "fittings", "ItmTsPressureValveOffLoose=" + Chance(Everyday) + "x1");
            add(Shop.Canisters, "fittings", "ItmTsVentTargetLoose=0.22x1|ItmTsRefillerLoose=0.25x1");
            foreach (KeyValuePair<string, double> h in HoseEach) add(Shop.Canisters, "hoses", Each(c => "ItmTsHose" + h.Key + c + "Loose", Colours, h.Value));
            add(Shop.Canisters, "coolant", "ItmTsCoolerSmallOffLoose=0.12x1|ItmTsCoolerStdOffLoose=0.27x1|ItmTsCoolerLargeOffLoose=0.12x1");
            add(Shop.Canisters, "coolant", "ItmTsRadiator3w450Loose=0.12x1|ItmTsRadiator5w450Loose=0.27x1|ItmTsRadiator7w450Loose=0.12x1");
            add(Shop.Canisters, "coolant", "ItmTsRadiator3w550Loose=0.12x1|ItmTsRadiator5w550Loose=0.12x1|ItmTsRadiator7w550Loose=0.12x1");
            add(Shop.Canisters, "coolant", "ItmTsRadPumpOffLoose=0.27x1|ItmTsEvaporatorOffLoose=0.12x1");
            add(Shop.Canisters, "coolant", "ItmTsCanisterNH3Loose=" + Chance(Everyday) + "x1");
            add(Shop.Canisters, "peroxide", "ItmTsPeroxideGenOffLoose=0.12x1|ItmTsPeroxideCondOffLoose=0.12x1");
            add(Shop.Canisters, "peroxide", "ItmTsPeroxideTankLoose=" + Chance(Everyday) + "x1");
            add(Shop.Canisters, "peroxide", "ItmTsPeroxideIntakeLoose=0.25x1");
            // The Osei-Brandt Cob, beside what it burns, by the author; the other jets are sold where the stock jets are (ElectrojetParts.Sell).
            add(Shop.Canisters, "peroxide", "ItmTsPeroxideJetLoose=0.25x0-2");
            add(Shop.Canisters, "sleeve", "ItmTsSleeve1x1OffLoose=" + Chance(Ordinary) + "x1");
            // The supply kiosks and the Kang trader, where the stock air pumps are.
            add(Shop.AirPumps, "pump", "ItmTsLPumpROffLoose=0.12x1|ItmTsLPumpLOffLoose=0.12x1");

            // K-Leg's Scrap Kiosk: damaged, with a few working fittings and hoses. The common damaged parts 10 to 25 in 100,
            // the rare ones (the specialist parts, and the CO2 and any-gas tanks) 1 to 5.
            add(Shop.KLegScrap, "tanks", "ItmTsTank1x2O2DmgLoose=0.15x1|ItmTsTank1x2N2DmgLoose=0.15x1|ItmTsTank1x3O2DmgLoose=0.12x1|ItmTsTank1x3N2DmgLoose=0.12x1");
            add(Shop.KLegScrap, "tanks", "ItmTsTank2x2N2DmgLoose=0.12x1|ItmTsTank2x2O2DmgLoose=0.1x1|ItmTsTank3x5N2DmgLoose=0.1x1|ItmTsTank4x4N2DmgLoose=0.1x1");
            add(Shop.KLegScrap, "tanks", "ItmTsTank3x5O2DmgLoose=0.03x1|ItmTsTank4x4O2DmgLoose=0.02x1"
                + "|ItmTsTank1x2CO2DmgLoose=0.03x1|ItmTsTank1x3CO2DmgLoose=0.02x1|ItmTsTank2x2CO2DmgLoose=0.02x1|ItmTsTank3x5CO2DmgLoose=0.01x1|ItmTsTank4x4CO2DmgLoose=0.01x1"
                + "|ItmTsTank1x2GasDmgLoose=0.03x1|ItmTsTank1x3GasDmgLoose=0.02x1|ItmTsTank2x2GasDmgLoose=0.02x1|ItmTsTank3x5GasDmgLoose=0.01x1|ItmTsTank4x4GasDmgLoose=0.01x1");
            add(Shop.KLegScrap, "fittings", "ItmTsCouplerCrossDmgLoose=0.2x0-2|ItmTsCouplerBarDmgLoose=0.15x1|ItmTsSplitterDmgLoose=0.12x1");
            add(Shop.KLegScrap, "fittings", "ItmTsSwitchConnDmgLoose=0.12x1|ItmTsPriorityCrossDmgLoose=0.1x1|ItmTsPriorityBarDmgLoose=0.1x1|ItmTsRefillerDmgLoose=0.12x1|ItmTsVentTargetDmgLoose=0.1x1");
            add(Shop.KLegScrap, "fittings", "ItmTsPressureValveDmgLoose=0.2x0-2");
            add(Shop.KLegScrap, "pump", "ItmTsLPumpRDmgLoose=" + Chance(DamagedRare) + "x1|ItmTsLPumpLDmgLoose=" + Chance(DamagedRare) + "x1");
            add(Shop.KLegScrap, "sleeve", "ItmTsSleeve1x1DmgLoose=0.12x1");
            add(Shop.KLegScrap, "fittings", "ItmTsCouplerCrossLoose=0.45x1|ItmTsSplitterLoose=0.25x1");
            add(Shop.KLegScrap, "fittings", "ItmTsPressureValveOffLoose=0.45x1");
            foreach (KeyValuePair<string, double> h in HoseEach) add(Shop.KLegScrap, "hoses", Each(c => "ItmTsHose" + h.Key + c + "Loose", Colours, h.Value));
            add(Shop.KLegScrap, "hoses", string.Join("|", HoseEach.Select(h => Each(c => "ItmTsHose" + h.Key + c + "DmgLoose", Colours, HoseScrapDamaged)).ToArray()));
            add(Shop.KLegScrap, "coolant", "ItmTsCoolerStdDmgLoose=" + Chance(DamagedCommon) + "x1|ItmTsCoolerSmallDmgLoose=0.03x1|ItmTsCoolerLargeDmgLoose=0.03x1");
            add(Shop.KLegScrap, "coolant", "ItmTsRadiator5w450DmgLoose=" + Chance(DamagedCommon) + "x1|ItmTsRadiator3w450DmgLoose=0.03x1|ItmTsRadiator7w450DmgLoose=0.03x1|ItmTsRadiator3w550DmgLoose=0.02x1|ItmTsRadiator5w550DmgLoose=0.02x1|ItmTsRadiator7w550DmgLoose=0.02x1");
            add(Shop.KLegScrap, "coolant", "ItmTsRadPumpDmgLoose=" + Chance(DamagedCommon) + "x1|ItmTsEvaporatorDmgLoose=0.03x1");
            add(Shop.KLegScrap, "peroxide", "ItmTsPeroxideGenDmgLoose=0.03x1|ItmTsPeroxideCondDmgLoose=0.03x1|ItmTsPeroxideTankDmgLoose=" + Chance(DamagedCommon) + "x1");
            add(Shop.KLegScrap, "peroxide", "ItmTsPeroxideIntakeDmgLoose=0.12x1");
            // The atmosphere scoop: only at the atmospheric docks, from their sellers of equipment; damaged at their scrap kiosk.
            add(Shop.AtmosphericDocks, "scoop", "ItmTsScoopLoose=0.2x1");
            add(Shop.AtmosphericScrap, "scoop", "ItmTsScoopDmgLoose=" + Chance(DamagedRare) + "x1");

            // The Air Data module, on the same odds as the stock nav modules beside it. It goes with the scoop, so it is wherever the
            // scoop is: three of those shops are supply kiosks that sell Course Plot, and at the San Diego Mall it is at Polaris's
            // counter, its maker's, and not at Kang's (the author: a maker's counter "won't be selling a competitors gear").
            add(Shop.NavModules, "airdata", "ItmNavModAirData=" + Chance(Everyday) + "x1");
            // Flight Plan is Polaris's own, so at its counter too. Air Data (NASA's) and Cruise (Van Hummel's) are not.
            add(Shop.NavModules, "flightplan", "ItmNavModFlightPlan=" + Chance(Everyday) + "x1");
            add(Shop.Polaris, "flightplan", "ItmNavModFlightPlan=" + Chance(Everyday) + "x1");
            add(Shop.NavModules, "cruise", "ItmNavModCruise=" + Chance(Everyday) + "x1");
            // Zhuangzi's, so not at Polaris's counter.
            add(Shop.NavModules, "approach", "ItmNavModApproachView=" + Chance(Ordinary) + "x1");

            // The rail reactor's parts, only where the maker's railgun is sold, never at the Sulaiman counter (the author: "Their
            // reactor counter won't be selling a competitors gear"). Each has a line of its own: a whole one is too much for one
            // shelf. A rail wants six sections, so they come a few at a time. Nothing of it at K-Leg, whole or damaged
            // (the author: "It won't be at OKLG"); damaged ones will come from wrecks of ships that fly it.
            // First a whole one of seven sections, every part its own thing to buy (the author, 28 December 2026): of the lines for one part
            // each, no restock ever had a whole seven. These stay as spares.
            add(Shop.Railguns, "rail", "ItmTsRailPlant=" + Chance(Ordinary) + "x1");
            add(Shop.Railguns, "rail", "ItmTsRailBreechLoose=" + Chance(Ordinary) + "x1");
            add(Shop.Railguns, "rail", "ItmTsRailSectionLoose=" + Chance(Everyday) + "x0-4");
            add(Shop.Railguns, "rail", "ItmTsRailCrossingLoose=" + Chance(Ordinary) + "x1");
            add(Shop.Railguns, "rail", "ItmTsRailChamberLoose=" + Chance(Ordinary) + "x1");

            // The ring reactor's parts, only at its maker's home, Tharsis Landing, from the faction kiosk there: the twin of the one at Ceres
            // that sells the Gong. It comes with everything the mod makes for it, each its own thing to buy, and the ring itself always whole, as its
            // four sections with the manual in one of them. The rest are spares. There is always a tank for its fuel. Nothing of it at K-Leg.
            // All of this is the author's, 28 December 2026.
            add(Shop.Tharsis, "ring", "ItmTsRingPlant=" + Chance(Ordinary) + "x1");
            add(Shop.Tharsis, "ring", "ItmTsRingPumpLoose=" + Chance(Everyday) + "x0-2");
            add(Shop.Tharsis, "ring", "ItmTsRingBankLoose=" + Chance(Everyday) + "x0-2");
            add(Shop.Tharsis, "ring", "ItmTsRingMeterLoose=" + Chance(Ordinary) + "x1");
            add(Shop.Tharsis, "ring", "ItmTsDeuteriumTankLoose=1x1");

            // The two extractors, where the stock scrubbers are sold; the gas extractor not at Kang's own counter. Damaged, at K-Leg.
            add(Shop.Scrubbers, "oxygen", "ItmTsOxygenOffLoose=" + Chance(Ordinary) + "x0-2");
            add(Shop.Scrubbers, "extractor", "ItmTsExtractorOffLoose=" + Chance(Specialist) + "x1");
            add(Shop.KLegScrap, "extractor", "ItmTsOxygenDmgLoose=" + Chance(DamagedCommon) + "x1|ItmTsExtractorDmgLoose=" + Chance(DamagedRare) + "x1");

            // In place of the stock cooler, loose and damaged: one cooler and one radiator each time.
            add(Shop.StockCooler, "coolant", Each(k => "ItmTs" + k + "OffLoose", CoolerEach));
            add(Shop.StockCooler, "coolant", Each(k => "ItmTs" + k + "Loose", RadiatorEach));
            add(Shop.StockCoolerDamaged, "coolant", Each(k => "ItmTs" + k + "DmgLoose", DamagedCoolerEach));
            add(Shop.StockCoolerDamaged, "coolant", Each(k => "ItmTs" + k + "DmgLoose", DamagedRadiatorEach));
            // The furnishings kiosks' own draws.
            add(Shop.CoolantKiosk, "coolant", Each(k => "ItmTs" + k + "OffLoose", KioskCoolerEach));
            add(Shop.CoolantKiosk, "coolant", Each(k => "ItmTs" + k + "Loose", KioskRadiatorEach));

            // The two-panel console besides Polaris: half as often as the stock console at K-Leg's fixer; damaged at the Flotilla's
            // broker one time in four and at K-Leg's Scrap Kiosk about half as often as a stock one comes with its damaged parts.
            // The tandem only at Polaris (the author: "I don't think a damaged tandem is for sale in the flotilla").
            add(Shop.Fixer, "console", "ItmTsStationNav2Loose=0.1x1");
            add(Shop.FlotillaBroker, "console", "ItmTsStationNav2DmgLoose=0.25x1");
            add(Shop.KLegScrap, "console", "ItmTsStationNav2DmgLoose=0.05x1");
            // The wide console is Zhuangzi's, so not at Polaris: only at the supply kiosks that have navigation modules to put in it.
            add(Shop.NavModules, "wide", "ItmTsStationNavWideLoose=" + Chance(Ordinary) + "x1");
            return s.ToArray();
        }

        private static string Chance(double c) { return c.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }
        private static string Each(Func<string, string> name, string[] keys, double each) { return string.Join("|", keys.Select(k => name(k) + "=" + Chance(each) + "x1").ToArray()); }
        private static string Each(Func<string, string> name, KeyValuePair<string, double>[] picks) { return string.Join("|", picks.Select(p => name(p.Key) + "=" + Chance(p.Value) + "x1").ToArray()); }

        /// <summary>The lines of one shop and one family, in the table's order.</summary>
        internal static string[] For(Shop shop, string of) { return Stock.Where(l => l.Shop == shop && l.Of == of).Select(l => l.Line).ToArray(); }

        /// <summary>The lines for one size of tank, where canisters or big tanks are sold, one a designation; none for a size with no figures.</summary>
        internal static string[] TankLines(string size)
        {
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, double[]> t in TankStock)
                if (t.Key == size)
                    for (int d = 0; d < TankDesignations.Length; d++) if (t.Value[d] > 0) lines.Add("ItmTsTank" + size + TankDesignations[d] + "Loose=" + Chance(t.Value[d]) + "x1");
            return lines.ToArray();
        }

        // ---------------------------------------------------------------- finds: loose among what lies about

        /// <summary>
        /// What now and then lies loose among the rest: small fittings, and heavier things. The lists named in FindIn are the
        /// game's: what lies about in ships, holds and wrecks, and what is in a locked crate.
        /// </summary>
        internal const string FindSmall = "ItmTsFindSmall", FindBig = "ItmTsFindBig";
        internal static readonly string[] SmallFinds =
        {
            "ItmTsCouplerCrossLoose=0.2x1|ItmTsCouplerBarLoose=0.15x1|ItmTsSplitterLoose=0.1x1|ItmTsSwitchConnLoose=0.1x1|ItmTsPressureValveOffLoose=0.2x1|ItmTsHoseShortOrangeLoose=0.15x1|ItmTsHoseMediumBlueLoose=0.1x1",
        };
        internal static readonly string[] BigFinds =
        {
            "ItmTsTank1x2O2Loose=0.3x1|ItmTsTank1x2N2Loose=0.3x1|ItmTsPeroxideTankLoose=0.15x1|ItmTsPeroxideGenDmgLoose=0.1x1|ItmTsRadiator3w450Loose=0.15x1",
        };
        internal static readonly KeyValuePair<string, string>[] FindIn =
        {
            new KeyValuePair<string, string>("ItmRandomShip", FindSmall + "=0.04x1|" + FindBig + "=0.01x1"),
            new KeyValuePair<string, string>("ItmRandomCrateLockedItem", FindSmall + "=0.03x1"),
        };

        internal static Hull Of(bool reactor, bool armed, bool cabin) { return reactor ? Hull.Reactor : armed ? Hull.Armed : cabin ? Hull.Cabin : Hull.Small; }

        /// <summary>
        /// A number from 0 to 1 that is always the same for one ship and one part, by the ship's registration: a ship the
        /// game puts away before anyone has been aboard, and later makes again, comes out as it was.
        /// </summary>
        internal static double Roll(string ship, string part)
        {
            uint h = 2166136261;
            foreach (char c in ship + "|" + part) h = (h ^ c) * 16777619;
            h ^= h >> 16; h *= 0x85ebca6b; h ^= h >> 13; h *= 0xc2b2ae35; h ^= h >> 16;
            return h / 4294967296.0;
        }

        // ---------------------------------------------------------------- the panels of a found console

        internal const string Map = "NavModMap", Display = "NavModDisplayControls", Zoom = "NavModTimeZoom", Course = "NavModCoursePlot", Torch = "NavModTorchDrive";

        /// <summary>
        /// The first panel, every module in its stock place: module, place, module, place. The course plot and the torch drive
        /// have theirs whatever the ship, for a ship's own modules may include them.
        /// </summary>
        internal static readonly string[] Flight =
        {
            Zoom, "0.00|0.80|0.25|1.00", Display, "0.25|0.80|0.50|1.00", "NavModControlToggle", "0.50|0.80|0.60|1.00", "NavModReserves", "0.60|0.80|0.75|1.00", "NavModWarnings", "0.75|0.80|1.00|1.00",
            Course, "0.00|0.40|0.25|0.80", Torch, "0.00|0.00|0.25|0.40", Map, "0.25|0.00|0.65|0.80", "NavModControls", "0.65|0.00|0.90|0.40", "NavModEngineMode", "0.90|0.00|1.00|0.40",
            "NavModFlightDynamics", "0.65|0.40|0.90|0.60", "NavModTransponder", "0.65|0.60|0.90|0.80", "NavModDiagnostics", "0.90|0.40|1.00|0.80",
        };
        /// <summary>The second, on an unarmed ship. Target data stands at the right, as on many stock ships: its usual place is under the Duhrt module.</summary>
        internal static readonly string[] Approach =
        {
            Zoom, "0.00|0.80|0.25|1.00", Display, "0.25|0.80|0.50|1.00", Map, "0.25|0.00|0.65|0.80", "NavModSensorsMFD", "0.00|0.00|0.25|0.40", "NavModDuhrt", "0.15|0.60|0.25|0.80",
            "NavModMooringControl", "0.65|0.40|0.90|0.60", "NavModTargetData", "0.90|0.40|1.00|0.80",
        };
        /// <summary>The second, on an armed ship: weapons above the sensors, as the stock warships have them, and the two fire controls in their own places.</summary>
        internal static readonly string[] Weapons =
        {
            Zoom, "0.00|0.80|0.25|1.00", Display, "0.25|0.80|0.50|1.00", Map, "0.25|0.00|0.65|0.80", "NavModSensorsMFD", "0.00|0.00|0.25|0.40", "NavModWeaponsMFD", "0.00|0.40|0.25|0.80",
            "NavModFire3x3", "0.65|0.40|0.75|0.80", "NavModFire2x2", "0.80|0.50|0.90|0.70", "NavModTargetData", "0.90|0.40|1.00|0.80", "NavModMooringControl", "0.65|0.20|0.90|0.40",
        };

        internal static string[] Second(bool armed) { return armed ? Weapons : Approach; }
        internal static string SecondName(bool armed) { return armed ? "Weapons" : "Approach"; }
        internal const string FirstName = "Flight";

        /// <summary>
        /// The modules the two panels have a place for and the ship's own set has not, one for each place. The course plot and
        /// the torch drive only with a reactor. Mooring is no extra on an armed ship: its place there is for the ship's own.
        /// </summary>
        internal static List<string> Extras(IEnumerable<string> own, bool reactor, bool armed)
        {
            List<string> have = new List<string>(own), extra = new List<string>();
            foreach (string[] panel in new[] { Flight, Second(armed) })
                for (int i = 0; i < panel.Length; i += 2)
                    if (!have.Remove(panel[i]) && (reactor || panel[i] != Course && panel[i] != Torch) && !(armed && panel[i] == "NavModMooringControl")) extra.Add(panel[i]);
            return extra;
        }

        /// <summary>
        /// The first time a found console is opened, its loose chips go to their places, undamaged ones first: each to the
        /// first panel that has a place for its kind and no chip of it yet. The rest stay loose.
        /// </summary>
        internal static void LayOut(IList<ConsoleModel.Chip> chips, int panels, Func<int, string, bool> placed)
        {
            for (int pass = 0; pass < 2; pass++)
                foreach (ConsoleModel.Chip c in chips)
                    for (int p = 1; p <= panels && c.Panel == 0 && c.Damaged == (pass == 1); p++)
                    {
                        bool taken = false;
                        foreach (ConsoleModel.Chip o in chips) taken |= o.Panel == p && o.Kind == c.Kind;
                        if (!taken && placed(p, c.Kind)) c.Panel = p;
                    }
        }
    }
}
