namespace Torchship
{
    /// <summary>
    /// What the rail reactor is called, in one place: every description, panel heading and shop line reads it from here.
    /// The author, 26 December 2026: "Great Gong, but parts are referred to as Gong." Nothing inside the game goes by the
    /// name: the parts' own ids are "TsRail", so it can change without breaking a save.
    /// </summary>
    internal static class RailName
    {
        internal const string Maker = "Brave New World", MakerShort = "BNW";
        internal const string English = "Great Gong", Chinese = "大锣";
        /// <summary>What a part of it is called by: "Gong Breech", never "Great Gong Breech".</summary>
        internal const string Part = "Gong";
        internal const string Full = Maker + " '" + English + " " + Chinese + "' Reactor";
        internal const string Breech = Part + " Breech", Section = Part + " Rail Section", Crossing = Part + " Crossing", Chamber = Part + " Chamber";
        /// <summary>The heading of its panels.</summary>
        internal static readonly string Heading = Chinese + " / " + English.ToUpperInvariant();
    }

    /// <summary>
    /// Its four parts' figures and what it takes to mend them. The reactor's weight is the author's (800 kg with 241 kg of
    /// stock parts on it: five cryo pumps, a pellet feeder, a fuel regulator and a generator); the split between the parts
    /// and the prices are this mod's. Work, tools and toughness are the stock core's for the chamber and the stock laser
    /// array's for the rest.
    /// </summary>
    internal static class RailFigures
    {
        internal static readonly PartFigures Breech = new PartFigures("RailBreech", RailName.Breech, 80, 36000, 1000, 3000, 6, "work and toughness the stock laser array's; repairs the stock pellet feeder's, one size up");
        internal static readonly PartFigures Section = new PartFigures("RailSection", RailName.Section, 30, 8000, 1000, 3000, 6, "work, toughness and repairs the stock laser array's and capacitor's");
        internal static readonly PartFigures Crossing = new PartFigures("RailCrossing", RailName.Crossing, 30, 8500, 1000, 3000, 6, "as a rail section");
        internal static readonly PartFigures Chamber = new PartFigures("RailChamber", RailName.Chamber, 269, 70000, 2000, 6000, 25, "work and toughness the stock core's; repairs the stock core's less its screen, with its field coils'");

        /// <summary>What a repair takes, and what taking one apart gives back besides scrap.</summary>
        internal struct Bill
        {
            internal int Motor, HeatSink, Mobo, Elec, Mech, Steel, Aluminium;
        }
        internal static readonly Bill ChamberBill = new Bill { Motor = 1, HeatSink = 2, Mobo = 3, Elec = 9, Mech = 6, Steel = 3 };
        internal static readonly Bill BreechBill = new Bill { Motor = 1, Mobo = 1, Elec = 2, Mech = 4, Steel = 2, Aluminium = 1 };
        internal static readonly Bill SectionBill = new Bill { Mobo = 1, Elec = 6, Mech = 2, Steel = 1 };
    }
}
