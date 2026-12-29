using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The mod's drydocks, with nothing of the game in them: names, berth charges, the delivery bay's size and the marked
    /// zones. Their layouts are Torchship/ships/huygens-drydock.plan and mars-drydock.plan; docs/YARDS.md has the reasons.
    /// Everything that differs between two yards is a field here, and all the code that makes them work serves both.
    /// </summary>
    internal sealed class DockModel
    {
        // ---------------------------------------------------------------- what differs

        internal string Name;
        /// <summary>The port it is a level of, and its own registration. The game takes a name of this shape for a level of the station before the bar.</summary>
        internal string Port, Id;
        /// <summary>The port's other level, where its shops are.</summary>
        internal string Yard;
        /// <summary>
        /// Reached by the port's train, not its lifts: a stop of its own at the kiosk for the trains, straight to the port and nowhere else.
        /// A lift goes to the port's other level as well.
        /// </summary>
        internal bool Train;
        internal string Way { get { return Train ? "train" : "lift"; } }
        /// <summary>The game's test for the kiosks its trains, or its lifts, stop at.</summary>
        internal string Kiosk { get { return Train ? "TIsTransitNotLift" : "TIsTransitLift"; } }
        /// <summary>What people call the port and its whole.</summary>
        internal string PortName;
        /// <summary>The ship file it is made from, and that file's name in the DLL: tools/station-plan.py makes it, and the deck's, from the plan.</summary>
        internal string File, DeckFile;
        /// <summary>The deck's picture, as the game knows it.</summary>
        internal string Deck;
        internal string Resource { get { return File + ".json"; } }

        /// <summary>Charged once on docking, over what the port charges any ship. A placeholder, the author's to change.</summary>
        internal int BerthCharge;
        /// <summary>Charged for every hour at the berth, the first on docking. For a yard with quarters for the crew; none at one without. A placeholder too.</summary>
        internal int HourlyCharge;
        /// <summary>On a planet's surface: there is weight, thin air, and ground beyond the deck. A ship berthed there stands on it.</summary>
        internal bool Ground;
        /// <summary>What there is to breathe on the way in to the open berth.</summary>
        internal string Outside;
        /// <summary>Whether it is in play. One that is still being drawn leaves no trace in any game, and only the tests open it.</summary>
        internal bool InPlay;

        /// <summary>Its deck, once read.</summary>
        internal DeckModel Plan;

        /// <summary>
        /// Huygens Drydock, in orbit with Cassini Spaceport at Titan. Named for Christiaan Huygens, who found Titan in 1655, beside a port named for Cassini.
        /// </summary>
        internal static readonly DockModel Huygens = new DockModel
        {
            Name = "Huygens Drydock", Port = "SVIR", Id = "SVIR|Huygens", Yard = "SVIR_Shipyard", PortName = "Cassini",
            File = "Station_TsHuygens", DeckFile = "TsHuygensDeck.txt", Deck = "ItmTsDeck", BerthCharge = 5000,
            Outside = " You will be moored out on the deck, clear of the corridor. There is no air on the way in, so everyone needs a suit.", InPlay = true,
        };

        /// <summary>
        /// The civilian yard on the ground at Port Yangshan on Mars. Its name may still change: it stands here and nowhere else in the mod.
        /// It is out on the open ground, level with the port, so the port's train goes there and its lifts do not.
        /// </summary>
        internal static readonly DockModel Mars = new DockModel
        {
            Name = "Crane Three Drydock", Port = "MTRS", Id = "MTRS|Drydock", Yard = "MTRS_SUB", PortName = "Port Yangshan",
            File = "Station_TsMars", DeckFile = "TsMarsDeck.txt", Deck = "ItmTsDeckMars", BerthCharge = 3500, HourlyCharge = 250, Ground = true, Train = true, InPlay = true,
            Outside = " You will be set down out on the pad, clear of the corridor. The air out there is too thin to breathe, so everyone needs a suit.",
        };

        internal static readonly DockModel[] All = { Huygens, Mars };
        internal static IEnumerable<DockModel> Ready { get { foreach (DockModel d in All) if (d.InPlay) yield return d; } }

        /// <summary>The drydock with this registration, or null.</summary>
        internal static DockModel Of(string id)
        {
            if (id != null) foreach (DockModel d in All) if (d.Id == id) return d;
            return null;
        }

        /// <summary>The drydock at this port, or null.</summary>
        internal static DockModel At(string port)
        {
            if (port != null) foreach (DockModel d in All) if (d.Port == port) return d;
            return null;
        }

        // ---------------------------------------------------------------- what they say

        internal static string Money(int sum) { return "$" + sum.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture); }
        internal string ChargeText { get { return Money(BerthCharge); } }
        internal string ChargeLine { get { return Name + ": berth charge"; } }
        /// <summary>
        /// The hourly charge's line in the books. The game stops an hourly charge as a ship undocks if its line has the game's own words for one
        /// ("Facilities Fee (/hr)"). With them in it, the game stops ours too, even with the mod taken out.
        /// </summary>
        internal string HourlyLine(string fee) { return Name + " " + fee + ": berth and crew quarters"; }
        /// <summary>
        /// The two ways to lie here, as the docking list has them. A line of that list holds some 44 letters, or 17 when the list runs to a second
        /// column, so the two differ by the seventeenth. A long name goes without its last word there.
        /// </summary>
        private string Listed { get { return Name.Length > 15 && Name.EndsWith(" Drydock", StringComparison.Ordinal) ? Name.Substring(0, Name.Length - 8) : Name; } }
        private string ListedCharge { get { return HourlyCharge == 0 ? ChargeText : ChargeText + "+" + Money(HourlyCharge) + "/h"; } }
        internal string Corridor { get { return Listed + " corridor, " + ListedCharge; } }
        internal string OpenOffer { get { return Listed + " open berth, suits, " + ListedCharge; } }
        /// <summary>Tiles between the corridor's end and the bow of a ship in the open berth: as far as she can be built forward.</summary>
        internal const int Clear = 12;
        /// <summary>The open berth's name among the docking ports, and its mark on the port's own name in a clearance.</summary>
        internal const string OpenPort = "OPEN BERTH", OpenTag = "~open";

        /// <summary>Added to what the drydock answers when it is picked, before a docking port is chosen.</summary>
        internal string Warning(bool open)
        {
            return (open ? Outside : "") + " We take ships up to " + Plan.Class + ". The berth charge is " + ChargeText + (HourlyCharge == 0 ? "" : " and " + Money(HourlyCharge) + " an hour") + ", on top of " + PortName + "'s docking fees.";
        }

        // ---------------------------------------------------------------- how large a ship it takes

        /// <summary>
        /// The game's classes of ship, by the tiles of her grid, width times height (Ship.CalculateRating), and the first count that is past each.
        /// The plan names the largest the yard takes. She may be built out past it once she lies here.
        /// </summary>
        internal static readonly string[] Classes = { "Small", "Medium", "Lunamax", "Ceresmax", "Titanmax", "Very Large", "Ultra Large" };
        private static readonly int[] Past = { 250, 900, 1600, 2300, 3000, 3700 };
        internal static string ClassOf(int wide, int high)
        {
            int n = 0;
            while (n < Past.Length && wide * high >= Past[n]) n++;
            return Classes[n];
        }
        internal bool TooLarge(int wide, int high) { return Array.IndexOf(Classes, ClassOf(wide, high)) > Array.IndexOf(Classes, Plan.Class); }

        /// <summary>What it tells a ship it is too small for, and the rest of the answer, which goes by the ship.</summary>
        internal const string DenySize = "SHIPTsDockDenyTooLarge", DenySizeTitle = "Docking clearance denied. Ship too large", DenySizeText = "Negative [them-captain].";
        internal string SizeWords(int wide, int high) { return " Your ship is " + ClassOf(wide, high) + ", too large for our berth. We take ships up to " + Plan.Class + "."; }

        /// <summary>What a port says to a ship that asks to leave with nothing to dock by.</summary>
        internal const string DenyAirlock = "SHIPTsUndockDenyNoAirlock", DenyTitle = "Undocking Denied - Not Up To Code",
            DenyText = "Departure clearance denied. Your ship is not up to code: no exterior airlock fitted. The drydock's hull counter sells them.";

        /// <summary>Added when it answers that a ship does not fit, and goods or people are out on the deck, which the game counts against her.</summary>
        internal string InTheWay { get { return ". There are goods or people on the deck. If they are where you would lie, take the " + Way + " from " + PortName + " and clear them."; } }

        // ---------------------------------------------------------------- the bay and the marked zones

        /// <summary>One of the delivery bay's two racking units: a container of so many cells a side, a pile of hull parts to a cell.</summary>
        internal const string Bay = "ItmTsDeliveryBay", BayHolds = "TIsTsFitDeliveryBay", BayName = "Delivery Bay",
            BayDesc = "A floor-to-ceiling rack with a picker on rails, and rollers at the front. Hull parts bought here are racked in it, and a crew building on a ship in the berth takes them straight from it.";
        internal const int BayWide = 20, BayHigh = 20;

        /// <summary>The marked zones, as the plans name them.</summary>
        internal const string Store = "Delivery Bay", Deliveries = "Deliveries", TradeIn = "Trade-in";

        /// <summary>
        /// Which zones a trade window here uses. Selling, it lists what lies in Trade-in and in Deliveries, and never the
        /// bay's stock. Buying, it sends goods to the bay and to Deliveries, and never puts them among the trade-ins.
        /// </summary>
        internal static bool Used(string zone, bool selling) { return zone == Deliveries || zone == (selling ? TradeIn : Store); }

        // ---------------------------------------------------------------- the port it belongs to

        /// <summary>Whether a drydock's lift or train runs straight between these two.</summary>
        internal static bool Linked(string from, string to)
        {
            DockModel here = Of(from), there = Of(to);
            return here != null && here.Goes(to) || there != null && there.Goes(from);
        }
        private bool Goes(string level) { return level == Port || !Train && level == Yard; }

        /// <summary>A line of a screen with a drydock's name in place of its registration, in capitals where the screen has it so.</summary>
        internal static string Named(string line)
        {
            if (string.IsNullOrEmpty(line)) return line;
            foreach (DockModel d in All) line = line.Replace(d.Id, d.Name).Replace(d.Id.ToUpperInvariant(), d.Name.ToUpperInvariant());
            return line;
        }

        /// <summary>The drydock a line of the docking list offers under its registration, or null: any other port's.</summary>
        internal static DockModel Offered(string title)
        {
            if (title != null) foreach (DockModel d in All) if (title.StartsWith(d.Id, StringComparison.Ordinal)) return d;
            return null;
        }

        /// <summary>The port's account: what is owed for a berth at a drydock is owed to its port. The game makes an account's name from a registration and these words.</summary>
        internal static string Payee(string payee)
        {
            DockModel d = Offered(payee);
            return d == null ? payee : d.Port + payee.Substring(d.Id.Length);
        }
    }
}
