using System.Collections.Generic;

namespace Torchship
{
    /// <summary>What harbour control finds when a ship whose transponder it released asks to leave.</summary>
    internal enum TransponderCheck { InOrder, Missing, Another }

    /// <summary>
    /// Harbour control's transponder service at the drydocks, with nothing of the game in it: its rule, sums and words
    /// (docs/YARDS.md). A ship that never asks for the release is none of its business, and the game treats her as ever.
    /// </summary>
    internal static class TransponderModel
    {
        /// <summary>The author's figure for leaving with another ship's.</summary>
        internal const int Fine = 15000;
        /// <summary>The game's own list price of one.</summary>
        internal const int Price = 29000;

        /// <summary>Marks a ship keeps: her transponder's lock is off, and she has been fined for the one she has fitted now.</summary>
        internal const string Released = "IsTsTransponderReleased", Fined = "IsTsTransponderFined";

        /// <summary>What a pilot asks, and what harbour control says.</summary>
        internal const string AskRelease = "SHIPTsTransponderRelease", AskNew = "SHIPTsTransponderNew", SayReleased = "SHIPTsTransponderReleased", SayNew = "SHIPTsTransponderSold",
            SayAboard = "SHIPTsTransponderAnswers", SayNoRoom = "SHIPTsTransponderNoRoom", DenyMissing = "SHIPTsUndockDenyNoTransponder", DenyAnother = "SHIPTsUndockDenyTransponder";

        internal static readonly string FineLine = "Fine: transponder switched in port", PriceLine = "Replacement transponder";

        /// <summary>Name, title, text, and the answer asked for: each made from one of the game's own of the same kind.</summary>
        internal static readonly string[][] Asks =
        {
            new[] { AskRelease, "Request transponder release", "[us-regID] is in for a refit and we need to move her transponder. Requesting release of its security lock.", SayReleased },
            new[] { AskNew, "Buy new transponder, " + DockModel.Money(Price), "[us-regID] has no working transponder of her own. Requesting a replacement.", SayNew },
        };
        internal static readonly string[][] Says =
        {
            new[] { SayReleased, "Transponder released", "The lock on your transponder is off, and its ID is on file: [them-regID]. Take it out and fit it wherever you like aboard. It must be back in place before you ask to leave. Leaving with any other ID fitted is a fine of " + DockModel.Money(Fine) + ", and we will not clear you." },
            new[] { SayNew, "Transponder supplied", "A new transponder set to [them-regID] is waiting for you. " + DockModel.Money(Price) + " is on your account with the port." },
        };
        internal static readonly string[][] Refusals =
        {
            new[] { SayAboard, "Transponder not supplied", "We can still hear the one registered to [them-regID]. It is somewhere on your ship or in the yard. Find it and fit it." },
            new[] { SayNoRoom, "Transponder not supplied", "There is nowhere to put it down. Clear some space in Deliveries and ask again." },
            new[] { DenyMissing, "Undocking Denied - No Transponder", "Departure clearance denied. We released your transponder and there is none fitted. Fit the one registered to [them-regID], or ask us for a replacement." },
            new[] { DenyAnother, "Undocking Denied - Wrong Transponder", "Departure clearance denied. The transponder fitted is not the one registered to [them-regID]. The fine is " + DockModel.Money(Fine) + ". Pay it, take that one out and fit your own." },
        };

        /// <summary>The rule, given the ID of each undamaged transponder she has fitted. One that has none yet is no other ship's.</summary>
        internal static TransponderCheck Look(string own, IEnumerable<string> fitted)
        {
            bool there = false;
            foreach (string id in fitted)
            {
                if (id == own) there = true;
                else if (!string.IsNullOrEmpty(id) && id != "?") return TransponderCheck.Another;
            }
            return there ? TransponderCheck.InOrder : TransponderCheck.Missing;
        }
    }
}
