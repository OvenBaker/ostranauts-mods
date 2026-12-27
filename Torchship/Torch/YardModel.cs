using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The two counters at Titan Shipyards, with nothing of the game in them: what each sells and how much of it, what
    /// it charges, and where in the public hall it stands. docs/YARDS.md has the reasons. Every figure is a placeholder,
    /// the author's to change, except the price factor, which is stock's own for a Testudo kiosk.
    /// </summary>
    internal static class YardModel
    {
        /// <summary>The station's registration, the same in every game.</summary>
        internal const string Station = "SVIR_Shipyard";
        /// <summary>The lift from Cassini Spaceport. Places are told from it, so they hold wherever the station lies in the world.</summary>
        internal const string Lift = "ItmKioskTransit03b";

        /// <summary>What both counters charge, times a thing's own price, picked anew at each restock. New goods are priced a quarter higher by the game, on top.</summary>
        internal const string PriceFactor = "1.2-1.3";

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
            internal readonly string Name, Desc;
            /// <summary>Where it may stand, best first: the kiosk's centre from the lift's, in tiles.</summary>
            internal readonly MigrationModel.Spot[] Places;
            internal readonly Goods[] Stock;
            internal Counter(string key, string name, string desc, MigrationModel.Spot[] places, Goods[] stock)
            {
                Kiosk = "ItmTsKiosk" + key; List = "ItmTsYard" + key; Map = "TraderTsYard" + key;
                Name = name; Desc = desc; Places = places; Stock = stock;
            }
        }

        private static MigrationModel.Spot At(double x, double y, int rightX, int rightY = 0) { return new MigrationModel.Spot { X = x, Y = y, RightX = rightX, RightY = rightY }; }
        private static Goods Of(string part, int count) { return new Goods(part, count); }

        // Side by side on the hall's north wall. The rest is for a hall that has been built up: the south wall, the west
        // wall and the two sides of the windows, each clear of what stands there in the game's own station.
        private static readonly MigrationModel.Spot West = At(-19.5, 14.5, 1), East = At(-13.5, 14.5, 1);
        private static readonly MigrationModel.Spot[] Else =
        {
            At(-13.5, -12.5, -1), At(-17.5, -12.5, -1), At(-27.5, 10.5, 0, 1), At(-13.5, 8.5, -1), At(-13.5, -6.5, 1),
        };
        private static MigrationModel.Spot[] First(MigrationModel.Spot one, MigrationModel.Spot two)
        {
            List<MigrationModel.Spot> all = new List<MigrationModel.Spot> { one, two };
            all.AddRange(Else);
            return all.ToArray();
        }

        /// <summary>
        /// Hull parts in bulk. One visit is a 20x30 hull: up to 120 walls, 333 floors and 123 conduits in the game's own
        /// ships of that size. Testudo's plain plate for that, at a tenth of the price or less, since Testudo takes no
        /// side; Langdon-Phillips' own beside it, enough for the parts of a ship that people see.
        /// </summary>
        internal static readonly Counter Hull = new Counter("LangdonPhillips", "Langdon-Phillips Hull Counter",
            "Hull by the pallet. Testudo's plate for people who pay for their own ships, Langdon-Phillips' for people who don't.",
            First(West, East), new[]
            {
                Of("ItmWallTSDO01Loose", 130), Of("ItmFloorTSDO01Loose", 350), Of("ItmConduit01Loose", 150),
                Of("ItmWallLDPH01Loose", 60), Of("ItmFloorLDPH01Loose", 100), Of("ItmFloorLDPH03ALoose", 50),
                // Langdon-Phillips' other decking, a few of each, to match or to mend.
                Of("ItmFloorLDPH01bLoose", 5), Of("ItmFloorLDPH02Loose", 5), Of("ItmFloorLDPH02bLoose", 5), Of("ItmFloorLDPH03BLoose", 5), Of("ItmFloorLDPH03CLoose", 5),
                Of("ItmFloorLDPH03DLoose", 5), Of("ItmFloorLDPH04Loose", 5), Of("ItmFloorLDPH04bLoose", 5), Of("ItmFloorLDPH04cLoose", 5),
                Of("ItmDoor05ClosedLoose", 6), Of("ItmDoor01ClosedLoose", 12), Of("ItmHatch01Loose", 6), Of("ItmDockSys03ClosedLoose", 2),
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
        internal static readonly Counter Refit = new Counter("TitanYards", "Titan Shipyards Refit Counter",
            "Everything a torch or a set of jets needs, crated and in stock, so long as it was built by friends of Titan. Fitting it is your problem.",
            First(East, West), new[]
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

        internal static readonly Counter[] Counters = { Hull, Refit };

        /// <summary>A list's lines for its parts, or for its modules, as the game reads them: always, and that many.</summary>
        internal static string[] Lines(Counter counter, bool modules)
        {
            List<string> lines = new List<string>();
            foreach (Goods g in counter.Stock) if (g.Module == modules) lines.Add(g.Part + "=1.0x" + g.Count);
            return lines.ToArray();
        }

        /// <summary>The kiosk's centre, given the lift's.</summary>
        internal static MigrationModel.Spot From(double liftX, double liftY, MigrationModel.Spot place) { place.X += liftX; place.Y += liftY; return place; }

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
