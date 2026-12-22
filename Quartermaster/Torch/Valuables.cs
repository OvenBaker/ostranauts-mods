// Pure model code (see Loadout.cs for why the folder is called Torch): no Unity, no game types. The game side is
// Torch/Game/Spoil.cs; the tests (Tests/ValuablesTests.cs) hand it the kinds in the game's own data.
namespace Quartermaster.Model
{
    /// <summary>What Haul Valuables makes of one loose mineral or piece of ice, or of one stack of them.</summary>
    public enum Pick
    {
        /// <summary>Gets a haul job.</summary>
        Haul,
        /// <summary>Not worth it: one piece is under the least price.</summary>
        Waste,
        /// <summary>Worth it, but someone already has a job on it or is on their way to it.</summary>
        Spoken,
        /// <summary>Worth it, but already lying in a haul zone, or in a zone hauling must keep out of.</summary>
        Zoned
    }

    public static class Valuables
    {
        /// <summary><paramref name="price"/> is the base price of one piece, never of the stack.</summary>
        public static Pick Judge(double price, double least, bool spoken, bool zoned)
        {
            if (price < least) return Pick.Waste;
            if (spoken) return Pick.Spoken;
            return zoned ? Pick.Zoned : Pick.Haul;
        }
    }
}
