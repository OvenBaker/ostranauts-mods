using System;
using System.Collections.Generic;

// Pure model code (see Loadout.cs for why the folder is called Torch): no Unity, no game types. The game side is
// Torch/Game/Reserves.cs; the tests are in Tests/LedgerTests.cs.
namespace Quartermaster.Model
{
    /// <summary>Room kept for one thing on its way: a spot on the deck of a stockpile zone, or room in a container.</summary>
    public sealed class Claim
    {
        /// <summary>The trip it is for. "": a restocking job nobody has taken yet.</summary>
        public string Trip = "";
        /// <summary>The thing on its way, by the id it had when the room was taken.</summary>
        public string Item;
        /// <summary>A spot: the ship's registration, the tile, and every tile the thing covers there.</summary>
        public string Reg;
        public int Tile = -1;
        public List<int> Cells;
        /// <summary>Or the container's id.</summary>
        public string Box;
        /// <summary>What is coming, and how many.</summary>
        public Thing Thing;

        public string Key { get { return Box != null ? RoomLedger.In(Box) : RoomLedger.At(Reg, Tile); } }
    }

    /// <summary>
    /// The one book of room kept for things on their way, read by every planner: haul trips, miners bringing in ore,
    /// restocking, and the game's own look for a free spot. A stack is known by its tile and kind, not its id: the game
    /// puts newcomers on top, and the stack then goes by the newcomer's id. (The game has a Ledger of its own, for money.)
    /// </summary>
    public sealed class RoomLedger
    {
        private readonly List<Claim> claims = new List<Claim>();

        public static string At(string reg, int tile) { return reg + ":" + tile; }
        public static string In(string box) { return "in:" + box; }

        public int Count { get { return claims.Count; } }
        public void Clear() { claims.Clear(); }

        /// <summary>Keeps room. One claim for each thing of a trip: a new one takes the place of the old.</summary>
        public void Take(Claim c)
        {
            Release(c.Trip, c.Item);
            claims.Add(c);
        }

        public void Release(string trip, string item) { claims.RemoveAll(c => c.Trip == trip && c.Item == item); }
        public void Release(string trip) { claims.RemoveAll(c => c.Trip == trip); }

        public Claim Of(string trip, string item) { return claims.Find(c => c.Trip == trip && c.Item == item); }

        /// <summary>Room kept for this thing, whoever is bringing it.</summary>
        public Claim For(string item) { return claims.Find(c => c.Item == item); }

        public List<Claim> All(string trip) { return claims.FindAll(c => c.Trip == trip); }

        /// <summary>Anything kept on this ship's deck.</summary>
        public bool On(string reg) { return claims.Exists(c => c.Box == null && c.Reg == reg); }

        /// <summary>
        /// Whether others have a say in this spot. -1: something else is to lie there, or on part of it. Otherwise how many of
        /// the same kind are to join it there, which more may do up to a full stack.
        /// </summary>
        /// <param name="items">Things whose own claims are not counted: those the question is about.</param>
        public int Shared(string reg, int tile, List<int> cells, Thing x, ICollection<string> items = null)
        {
            int n = 0;
            foreach (Claim c in claims)
            {
                if (c.Box != null || c.Reg != reg || (items != null && items.Contains(c.Item))) continue;
                if (c.Tile == tile && c.Thing.Def == x.Def && (Loadout.Unstackable == null || !Loadout.Unstackable(c.Thing, x))) { n += c.Thing.Count; continue; }
                if (c.Tile == tile || c.Cells.Contains(tile) || (cells != null && cells.Exists(c.Cells.Contains))) return -1;
            }
            return n;
        }

        /// <summary>What is on its way into this container.</summary>
        /// <param name="items">Things not counted: those the question is about.</param>
        public List<Thing> Inside(string box, ICollection<string> items = null)
        {
            List<Thing> all = new List<Thing>();
            foreach (Claim c in claims)
                if (c.Box == box && (items == null || !items.Contains(c.Item))) all.Add(c.Thing);
            return all;
        }
    }
}
