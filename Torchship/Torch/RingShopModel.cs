using System;

namespace Torchship
{
    /// <summary>
    /// The ring reactor's maker's two counters, with nothing of the game in them: what each sells and how often, what it charges and
    /// where it stands (docs/RING.md, "In the shop"). Which stations is the author's word of 29 December 2026: a Portuguese maker of
    /// former prisoners "doesn't fit with 100-year-plan central government and CCRE faction vendor"; "Actually, the Labyrinth works."; "It
    /// can have a secondary presence at Porto Nuevo?"; "We can add a vendor kiosk." The odds, the prices and the places are proposals.
    /// </summary>
    internal static class RingShopModel
    {
        internal const string Name = RingName.Maker;
        internal const string Desc = "Forjas Valadares builds one thing, and this is where it sells it: ring reactors, their pumps, banks and metering blocks, and a tank for the deuterium. It buys nothing.";

        internal sealed class Counter
        {
            /// <summary>The kiosk itself, the list it restocks from, its trader's settings and its price list.</summary>
            internal readonly string Kiosk, List, Map, Prices;
            /// <summary>The station's registration, the same in every game; what players call it; and the lift kiosk its places are told from.</summary>
            internal readonly string Station, Place, Lift;
            /// <summary>How the lift kiosk is turned in the station's own file, in degrees.</summary>
            internal readonly double LiftTurn;
            /// <summary>Where the counter may stand, best first: its centre from the lift kiosk's, in tiles, and its turn, as the station's own file has it.</summary>
            internal readonly MigrationModel.Spot[] Spots;
            /// <summary>What it charges, times a thing's own price, picked anew at each restock. New goods are priced a quarter higher by the game, on top.</summary>
            internal readonly string PriceFactor;
            /// <summary>Its stock, a line for each roll. The game rounds a count in these up: "x0-2" is one or two, as often the one as the other.</summary>
            internal readonly string[] Stock;
            internal Counter(string key, string station, string place, string lift, double liftTurn, MigrationModel.Spot[] spots, string priceFactor, string[] stock)
            {
                Kiosk = "ItmTsKioskValadares" + key; List = "ItmTsValadares" + key + "Inv"; Map = "TraderTsValadares" + key; Prices = "CONDTsValadares" + key + "Prices";
                Station = station; Place = place; Lift = lift; LiftTurn = liftTurn; Spots = spots; PriceFactor = priceFactor; Stock = stock;
            }
        }

        private static MigrationModel.Spot At(double x, double y, int rightX, int rightY = 0) { return new MigrationModel.Spot { X = x, Y = y, RightX = rightX, RightY = rightY }; }
        private static string Sometimes(double chance, string count) { return "=" + AvailabilityModel.Chance(chance) + count; }

        /// <summary>
        /// Home. Always a whole plant, a tank, a metering block and one or two of the other spares. It stands in the hall north of the refuel
        /// kiosks (-14, -10 in the station's file), or else against the south wall of the next hall north (-15, -2).
        /// </summary>
        internal static readonly Counter Labyrinth = new Counter("MLAB", "MLAB", "the Labyrinth", "ItmKioskTransit02", 90.0, new[] { At(-9.5, -24.5, 1), At(-10.5, -16.5, -1) }, "1.2-1.3", new[]
        {
            "ItmTsRingPlant=1.0x1", "ItmTsDeuteriumTankLoose=1.0x1", "ItmTsRingPumpLoose=1.0x0-2", "ItmTsRingBankLoose=1.0x0-2", "ItmTsRingMeterLoose=1.0x1",
        });

        /// <summary>
        /// The branch. A whole plant on about one restock in four, always a tank, and spares now and then. It stands on the west side of the
        /// cargo hall, its back to the wall (-9, 30), or else in the north-west corner of the lounge (-7, 48).
        /// </summary>
        internal static readonly Counter PortoNuevo = new Counter("JPTN", "JPTN", "Porto Nuevo", "ItmKioskTransit03", 270.0, new[] { At(-14.5, -10.5, 0, 1), At(-12.5, 7.5, 1) }, "1.3-1.5", new[]
        {
            "ItmTsRingPlant" + Sometimes(AvailabilityModel.Ordinary, "x1"), "ItmTsDeuteriumTankLoose=1.0x1",
            "ItmTsRingPumpLoose" + Sometimes(AvailabilityModel.Everyday, "x0-2"), "ItmTsRingBankLoose" + Sometimes(AvailabilityModel.Everyday, "x0-2"), "ItmTsRingMeterLoose" + Sometimes(AvailabilityModel.Ordinary, "x1"),
        });

        internal static readonly Counter[] Counters = { Labyrinth, PortoNuevo };

        /// <summary>
        /// A place of the counter's in the world, given where the lift kiosk is and how it is turned now. The game turns a whole station by
        /// quarters to dock with it, and turns it on to a zero of its own when you leave: the Labyrinth ends up half round from its file.
        /// </summary>
        internal static MigrationModel.Spot From(double liftX, double liftY, double liftTurn, Counter counter, MigrationModel.Spot spot)
        {
            int quarters = (int)Math.Round((liftTurn - counter.LiftTurn) / 90.0);
            for (int i = ((quarters % 4) + 4) % 4; i > 0; i--) spot = new MigrationModel.Spot { X = -spot.Y, Y = spot.X, RightX = -spot.RightY, RightY = spot.RightX };
            spot.X += liftX; spot.Y += liftY;
            return spot;
        }
    }
}
