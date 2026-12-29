using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The two counters at each drydock (DockModel), with nothing of the game in them: what each sells and how much of it,
    /// what it charges, and what the refit counters pay for old equipment. docs/YARDS.md has the reasons. Every figure is a
    /// placeholder, the author's to change, except the price factor, which is stock's own for a Testudo kiosk.
    /// </summary>
    internal static class YardModel
    {
        /// <summary>What every counter charges, times a thing's own price, picked anew at each restock. New goods are priced a quarter higher by the game, on top.</summary>
        internal const string PriceFactor = "1.2-1.3";
        /// <summary>
        /// What a refit counter pays for old equipment, times a thing's own price as it stands, worn or broken. The author:
        /// "Not the lowest, but you're definitely not getting a good price and you can see it. If money matters, you fly it away."
        /// </summary>
        internal const string TradeInFactor = "0.125";
        /// <summary>What it buys: whatever a ship's crew can fit or take out, console modules, conduit, hull patches, machine parts and scrap, any maker's.</summary>
        internal static readonly string[] TradeIns =
        {
            "StatInstallProgressMax", "StatUninstallProgressMax", "IsCategoryControlSystems", "IsCategoryIndustrialProducts", "IsPowerConduit", "IsHullPatch", "IsScrap",
        };
        /// <summary>And not, whatever else it is: what stock's scrap kiosks refuse, and cargo.</summary>
        internal static readonly string[] NotTradeIns = { "IsBodyPart", "IsAmmo", "IsDataItem", "IsPermitOKLGSalvage", "IsAntiHypoVMed", "IsCargoPod" };

        /// <summary>One kind of goods: always on the shelf at a restock, always this many.</summary>
        internal struct Goods
        {
            internal readonly string Part;
            internal readonly int Count;
            /// <summary>A console module, which the game makes by a list of that name and not as a part.</summary>
            internal readonly bool Module;
            internal Goods(string part, int count, bool module = false) { Part = part; Count = count; Module = module; }
        }

        internal sealed class Counter
        {
            /// <summary>The kiosk itself and its sign, the list it restocks from, and its trader's settings.</summary>
            internal readonly string Kiosk, List, Map;
            /// <summary>Its name and description. Null while they are undecided: then it goes by those, and the sign, of the game's own supply kiosk.</summary>
            internal readonly string Name, Desc;
            /// <summary>The drydock it stands in: it is made only while that one is in play.</summary>
            internal readonly DockModel Dock;
            internal readonly Goods[] Stock;
            /// <summary>Whether it takes trade-ins.</summary>
            internal readonly bool Buys;
            internal Counter(DockModel dock, string key, string name, string desc, bool buys, Goods[] stock)
            {
                Dock = dock;
                Kiosk = "ItmTsKiosk" + key; List = "ItmTsYard" + key; Map = "TraderTsYard" + key;
                Name = name; Desc = desc; Buys = buys; Stock = stock;
            }
        }

        private static Goods Of(string part, int count) { return new Goods(part, count); }

        /// <summary>
        /// Hull parts in bulk. One visit is a 20x30 hull: up to 120 walls, 333 floors and 123 conduits in the game's own
        /// ships of that size. Testudo's plain plate for that, at a tenth of the price or less, since Testudo takes no
        /// side; Langdon-Phillips' own beside it, enough for the parts of a ship that people see.
        /// </summary>
        internal static readonly Counter Hull = new Counter(DockModel.Huygens, "LangdonPhillips", "Langdon-Phillips Hull Counter",
            "Hull by the pallet. Testudo's plate for people who pay for their own ships, Langdon-Phillips' for people who don't.",
            false, new[]
            {
                Of("ItmWallTSDO01Loose", 130), Of("ItmFloorTSDO01Loose", 350), Of("ItmConduit01Loose", 150),
                Of("ItmWallLDPH01Loose", 60), Of("ItmFloorLDPH01Loose", 100), Of("ItmFloorLDPH03ALoose", 50),
                // Langdon-Phillips' other decking, a few of each, to match or to mend.
                Of("ItmFloorLDPH01bLoose", 5), Of("ItmFloorLDPH02Loose", 5), Of("ItmFloorLDPH02bLoose", 5), Of("ItmFloorLDPH03BLoose", 5), Of("ItmFloorLDPH03CLoose", 5),
                Of("ItmFloorLDPH03DLoose", 5), Of("ItmFloorLDPH04Loose", 5), Of("ItmFloorLDPH04bLoose", 5), Of("ItmFloorLDPH04cLoose", 5),
                Of("ItmDoor05ClosedLoose", 6), Of("ItmDoor01ClosedLoose", 12), Of("ItmHatch01Loose", 6), Of("ItmDockSys03ClosedLoose", 2), Of("ItmDockSys02Loose", 2),
                Of("ItmWallWindow1x1Loose", 20), Of("ItmWallWindow1x1SqLoose", 20),
                Of("ItmWallThin1x1Loose", 40),      // Testudo's outer framework: Langdon-Phillips makes none
                Of("ItmHullPatch01", 30), Of("ItmSealTemp01Loose", 20),
                // What a new room needs besides: air, light and a switch.
                Of("ItmVent01Loose", 20), Of("ItmVent02Loose", 6), Of("ItmVent03Loose", 6), Of("ItmAirPump02OffLoose", 4),
                Of("ItmAlarmO2OffLoose", 4), Of("ItmAlarmCO2OffLoose", 4), Of("ItmAlarmTempOffLoose", 4),
                Of("ItmLitCeiling1x1WhiteOffLoose", 20), Of("ItmLitWall1x0WhiteOffLoose", 20), Of("ItmSwitch01Loose", 20), Of("ItmElectricalBox01Loose", 10),
            });

        /// <summary>
        /// Reactors and jets for refits: two whole Sulaiman plants of two feeders and four laser heads, and the jets of one
        /// heavy tug in either two-wide make. Nothing by Great Gong, Obuya, Tsukuyo or Bellandi. Those last three make
        /// every gas heater there is, so there is none here: the Serenade and the Shire have their own, and the Cob
        /// takes its heat from the peroxide intake.
        /// </summary>
        internal static readonly Counter Refit = new Counter(DockModel.Huygens, "TitanYards", "Titan Shipyards Refit Counter",
            "Everything a torch or a set of jets needs, crated and in stock, so long as it was built by friends of Titan. Fitting it is your problem. Old equipment taken off your hands, any maker's, any state, at our price.",
            true, new[]
            {
                // The core goes together from four, its coils from two.
                Of("ItmFusionReactorCore01Loose", 8), Of("ItmFusionFieldCoils01Loose", 4), Of("ItmFusionPelletFeeder01Loose", 4), Of("ItmFusionLaserArray01Loose", 8),
                Of("ItmFusionFuelRegulator01Loose", 2), Of("ItmFusionCorePump01Loose", 2), Of("ItmFusionCryoPump01Loose", 8), Of("ItmFusionMHDGenerator01Loose", 2),
                Of("ItmCapacitor01Loose", 2), Of("ItmFusionABLWall01Loose", 6),
                Of("ItmCanisterLHe01Loose", 2), Of("ItmCanisterLHe02Loose", 4), Of("ItmCanisterLH02Loose", 2), Of("ItmCanisterLH03Loose", 4),
                Of("ItmBookFusionManual01", 2),
                new Goods("ItmNavModTorchDrive", 2, true), new Goods("ItmNavModCoursePlot", 2, true), new Goods("ItmNavModEngineMode", 2, true), new Goods("ItmNavModReserves", 2, true),
                // Halcyon-Reyes and Osei-Brandt.
                Of("ItmTsSerenadeLoose", 8), Of("ItmTsPeroxideJetLoose", 8), Of("ItmTsShireLoose", 4),
                Of("ItmTsPeroxideIntakeLoose", 4), Of("ItmTsPeroxideTankLoose", 8),
                Of("ItmRCSDistro02Loose", 8), Of("ItmRCSDistro01Loose", 2), Of("ItmRTAN2Loose", 8),
                Of("ItmTsTank1x2N2Loose", 4), Of("ItmTsTank1x3N2Loose", 4), Of("ItmTsTank2x2N2Loose", 2), Of("ItmTsTank3x5N2Loose", 2), Of("ItmTsTank4x4N2Loose", 2),
                Of("ItmTsCouplerCrossLoose", 8), Of("ItmTsCouplerBarLoose", 8), Of("ItmTsSplitterLoose", 4), Of("ItmTsSwitchConnLoose", 4), Of("ItmTsPressureValveOffLoose", 4),
                Of("ItmTsHoseShortBlueLoose", 6), Of("ItmTsHoseMediumBlueLoose", 6), Of("ItmTsHoseLongBlueLoose", 6),
                Of("ItmTsLPumpROffLoose", 2), Of("ItmTsLPumpLOffLoose", 2),
                Of("ItmTsCoolerSmallOffLoose", 2), Of("ItmTsCoolerStdOffLoose", 6), Of("ItmTsCoolerLargeOffLoose", 4),
                Of("ItmTsRadiator3w450Loose", 2), Of("ItmTsRadiator5w450Loose", 6), Of("ItmTsRadiator7w450Loose", 4),
                Of("ItmTsRadiator3w550Loose", 2), Of("ItmTsRadiator5w550Loose", 2), Of("ItmTsRadiator7w550Loose", 2), Of("ItmTsRadPumpOffLoose", 6),
                Of("ItmBattery02Loose", 4), Of("ItmConduit01Loose", 60), Of("ItmSwitch01Loose", 6),
            });

        // ---------------------------------------------------------------- the yard on the ground at Port Yangshan
        // No name, sign or description of their own yet: the author has not settled the yard's style.

        /// <summary>
        /// Hull for a small ship: Minsheng's walls and floors, which are what Mars builds with, and Testudo's plain plate. No Langdon-Phillips,
        /// so no blast door either: they make it.
        /// Both of the game's dollies, by the author: "you'd just steal the dolly. Bring your own or buy one."
        /// </summary>
        internal static readonly Counter MarsHull = new Counter(DockModel.Mars, "Hull", null, null, false, new[]
            {
                Of("ItmWallTSDO01Loose", 80), Of("ItmFloorTSDO01Loose", 200), Of("ItmConduit01Loose", 100),
                Of("ItmWallMSHG01Loose", 20), Of("ItmWallMSHG02Loose", 20), Of("ItmWallMSHG03Loose", 20), Of("ItmWallMSHG04Loose", 20),
                Of("ItmFloorCross01Loose", 20), Of("ItmFloorCross02Loose", 20), Of("ItmFloorCross03Loose", 20), Of("ItmFloorCross04Loose", 20),
                Of("ItmFloorCross05Loose", 20), Of("ItmFloorCross06Loose", 20), Of("ItmFloorCross07Loose", 20),
                Of("ItmFloorMSHG01Loose", 10), Of("ItmFloorMSHG02Loose", 10), Of("ItmFloorMSHG03Loose", 10), Of("ItmFloorMSHG04Loose", 10),
                Of("ItmFloorMSHG05Loose", 10), Of("ItmFloorMSHG06Loose", 10), Of("ItmFloorMSHG07Loose", 10), Of("ItmFloorMSHG08Loose", 10),
                Of("ItmFloorMSHG09ALoose", 5), Of("ItmFloorMSHG09BLoose", 5), Of("ItmFloorMSHG09CLoose", 5), Of("ItmFloorMSHG09DLoose", 5),
                Of("ItmFloorWood01Loose", 10), Of("ItmFloorWood02Loose", 10),
                Of("ItmDoor01ClosedLoose", 6), Of("ItmHatch01Loose", 2), Of("ItmDockSys03ClosedLoose", 1), Of("ItmDockSys02Loose", 1),
                Of("ItmWallWindow1x1Loose", 10), Of("ItmWallWindow1x1SqLoose", 10), Of("ItmWallThin1x1Loose", 20),
                Of("ItmHullPatch01", 20), Of("ItmSealTemp01Loose", 10),
                Of("ItmVent01Loose", 10), Of("ItmVent02Loose", 3), Of("ItmVent03Loose", 3), Of("ItmAirPump02OffLoose", 2),
                Of("ItmAlarmO2OffLoose", 2), Of("ItmAlarmCO2OffLoose", 2), Of("ItmAlarmTempOffLoose", 2),
                Of("ItmLitCeiling1x1WhiteOffLoose", 10), Of("ItmLitWall1x0WhiteOffLoose", 10), Of("ItmSwitch01Loose", 10), Of("ItmElectricalBox01Loose", 5),
                Of("ItmDolly01", 2), Of("ItmDolly02", 1),
            });

        /// <summary>
        /// Jets, heat and spares for a small ship, by the makers Titan does not deal with: Obuya, Tsukuyo, and Valadares for the ring. Nothing by
        /// Great Gong, which stays at its own kiosk by the author's ruling, nor by Titan's friends Halcyon-Reyes and Osei-Brandt.
        /// No Nue Pro: that one is a rare find, never on a yard's shelf (AvailabilityModel.RareFind).
        /// OPEN, the author's to settle: whether a ring reactor is always in stock. If so its plant (the list ItmTsRingPlant, as a Goods with
        /// module true) and the four cryo pumps it needs (ItmFusionCryoPump01Loose) go at the head of this list.
        /// </summary>
        internal static readonly Counter MarsRefit = new Counter(DockModel.Mars, "Refit", null, null, true, new[]
            {
                Of("ItmTsRingPumpLoose", 2), Of("ItmTsRingBankLoose", 2), Of("ItmTsDeuteriumTankLoose", 1),
                Of("ItmTsJikoLoose", 8), Of("ItmTsNueLoose", 4),
                Of("ItmTsHeaterModuleLoose", 2), Of("ItmTsHeaterKilnLoose", 2), Of("ItmTsHeaterOrochiLoose", 1),
                Of("ItmRCSDistro02Loose", 4), Of("ItmRCSDistro01Loose", 1), Of("ItmRTAN2Loose", 4),
                Of("ItmTsTank1x2N2Loose", 2), Of("ItmTsTank1x3N2Loose", 2), Of("ItmTsTank2x2N2Loose", 1), Of("ItmTsTank3x5N2Loose", 1), Of("ItmTsTank4x4N2Loose", 1),
                Of("ItmTsCouplerCrossLoose", 4), Of("ItmTsCouplerBarLoose", 4), Of("ItmTsSplitterLoose", 2), Of("ItmTsSwitchConnLoose", 2), Of("ItmTsPressureValveOffLoose", 2),
                Of("ItmTsHoseShortBlueLoose", 4), Of("ItmTsHoseMediumBlueLoose", 4), Of("ItmTsHoseLongBlueLoose", 4),
                Of("ItmTsCoolerSmallOffLoose", 2), Of("ItmTsCoolerStdOffLoose", 4), Of("ItmTsCoolerLargeOffLoose", 2),
                Of("ItmTsRadiator3w450Loose", 2), Of("ItmTsRadiator5w450Loose", 4), Of("ItmTsRadiator7w450Loose", 2),
                Of("ItmTsRadiator3w550Loose", 1), Of("ItmTsRadiator5w550Loose", 1), Of("ItmTsRadiator7w550Loose", 1), Of("ItmTsRadPumpOffLoose", 4),
                Of("ItmBattery02Loose", 2), Of("ItmConduit01Loose", 40), Of("ItmSwitch01Loose", 4),
            });

        // OPEN, the author's to settle, and neither built: a food kiosk, which would be a counter of its own here and stand at the place the plan
        // keeps free for it (Torchship/ships/mars-drydock.plan), and whether meals come with the berth charge (DockModel.BerthCharge).

        internal static readonly Counter[] Counters = { Hull, Refit, MarsHull, MarsRefit };

        /// <summary>A list's lines for its parts, or for its modules, as the game reads them: always, and that many.</summary>
        internal static string[] Lines(Counter counter, bool modules)
        {
            List<string> lines = new List<string>();
            foreach (Goods g in counter.Stock) if (g.Module == modules) lines.Add(g.Part + "=1.0x" + g.Count);
            return lines.ToArray();
        }

        // ---------------------------------------------------------------- walls in stacks

        /// <summary>How many loose hull walls lie in one pile: the same as stock's floors and outer framework.</summary>
        internal const int WallsInStack = 5;
        /// <summary>
        /// The two loose things all makers' plain 1x1 walls are made from: metal and plastic. The aerodynamic wall is left
        /// alone: its menu swaps it for its slanted form where it lies.
        /// </summary>
        internal static readonly string[] Walls = { "ItmWall1x1Loose", "ItmWallPlastic1x1Loose" };
    }
}
