using System;

namespace Torchship
{
    /// <summary>
    /// Huygens Drydock, with nothing of the game in it: names, the berth charge, the delivery bay's size and the marked
    /// zones. Its layout is Torchship/ships/huygens-drydock.plan; docs/YARDS.md has the reasons. Named for Christiaan
    /// Huygens, who found Titan in 1655, beside a port named for Cassini.
    /// </summary>
    internal static class DockModel
    {
        internal const string Name = "Huygens Drydock";
        /// <summary>The port it is a level of, and its own registration. The game takes a name of this shape for a level of the station before the bar.</summary>
        internal const string Port = "SVIR", Id = "SVIR|Huygens";
        /// <summary>Titan Shipyards, the port's other level: the lift goes there too.</summary>
        internal const string Yard = "SVIR_Shipyard";
        /// <summary>The ship file it is made from, and that file's name in the DLL: tools/station-plan.py makes it from the plan.</summary>
        internal const string File = "Station_TsHuygens", Resource = "Station_TsHuygens.json";

        /// <summary>Charged once on docking, over what the port charges any ship. A placeholder, the author's to change.</summary>
        internal const float BerthCharge = 5000f;
        internal const string ChargeText = "$5,000", ChargeLine = Name + ": berth charge";
        /// <summary>Added to what the drydock answers when it is picked, before a docking port is chosen.</summary>
        internal const string Warning = " The berth charge is " + ChargeText + ", on top of Cassini's docking fees.";

        /// <summary>Added when it answers that a ship does not fit, and goods or people are out on the deck, which the game counts against her.</summary>
        internal const string InTheWay = ". There are goods or people on the deck. If they are where you would lie, take the lift from Cassini and clear them.";

        /// <summary>One of the delivery bay's two racking units: a container of so many cells a side, a pile of hull parts to a cell.</summary>
        internal const string Bay = "ItmTsDeliveryBay", BayHolds = "TIsTsFitDeliveryBay", BayName = "Delivery Bay",
            BayDesc = "A floor-to-ceiling rack with a picker on rails, and rollers at the front. Hull parts bought here are racked in it, and a crew building on a ship in the berth takes them straight from it.";
        internal const int BayWide = 20, BayHigh = 20;

        /// <summary>The marked zones, as the plan names them.</summary>
        internal const string Store = "Delivery Bay", Deliveries = "Deliveries", TradeIn = "Trade-in";

        /// <summary>
        /// Which zones a trade window here uses. Selling, it lists what lies in Trade-in and in Deliveries, and never the
        /// bay's stock. Buying, it sends goods to the bay and to Deliveries, and never puts them among the trade-ins.
        /// </summary>
        internal static bool Used(string zone, bool selling) { return zone == Deliveries || zone == (selling ? TradeIn : Store); }

        /// <summary>Whether the lift runs straight between these two.</summary>
        internal static bool Lift(string from, string to) { return from == Id && (to == Port || to == Yard) || to == Id && (from == Port || from == Yard); }

        /// <summary>A line of a screen with the drydock's name in place of its registration, in capitals where the screen has it so.</summary>
        internal static string Named(string line)
        {
            if (string.IsNullOrEmpty(line)) return line;
            return line.Replace(Id, Name).Replace(Id.ToUpperInvariant(), Name.ToUpperInvariant());
        }

        /// <summary>The docking list's line for it: the name, the class of ship the deck takes and the charge in place of the registration.</summary>
        internal static string Offer(string title, string takes) { return title == null || !title.StartsWith(Id, StringComparison.Ordinal) ? title : Name + " (" + takes + "), " + ChargeText + title.Substring(Id.Length); }

        /// <summary>The port's account: what is owed for a berth here is owed to Cassini Spaceport. The game makes an account's name from a registration and these words.</summary>
        internal static string Payee(string payee) { return payee != null && payee.StartsWith(Id, StringComparison.Ordinal) ? Port + payee.Substring(Id.Length) : payee; }
    }
}
