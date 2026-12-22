using System;
using System.Collections.Generic;
using System.Text;

// Pure model code (see Loadout.cs for why the folder is called Torch): no Unity, no game types. The game side is
// Torch/Game/Reserves.cs; the tests are in Tests/LedgerTests.cs.
namespace Quartermaster.Model
{
    /// <summary>What a trip is for, which decides what becomes of a thing that cannot go where it was meant to.</summary>
    public enum Purpose { Haul, Restock, Mined }

    /// <summary>What to do with a carried thing that could not be put where it was meant to go.</summary>
    public enum Onward { Another, SetDown, Keep }

    /// <summary>The rules of re-planning (HAULING.md 4.7). Every way out of them ends, or rests.</summary>
    public static class Replans
    {
        /// <summary>Re-plans for one thing before the crew member gives up on the zones.</summary>
        public const int Most = 3;
        /// <summary>Times it is walked to a free piece of deck before it stays with them.</summary>
        public const int MostDowns = 2;
        /// <summary>Times a broken-off trip is picked up again with nothing picked up or put down in between, before it is left alone for as long as Wait.</summary>
        public const int Goes = 3;
        /// <summary>Game seconds without anything picked up or put down before a trip lets go of its room and jobs.</summary>
        public const double Wait = 600.0;
        /// <summary>Game seconds a thing set down for want of room is left alone.</summary>
        public const double Rest = 300.0;

        /// <param name="failed">How often a drop of it has come to nothing.</param>
        /// <param name="elsewhere">There is another place for it that can be walked to.</param>
        /// <param name="downs">How often it was to be set down on the deck, and was not.</param>
        /// <param name="gaveUp">It has used up its re-plans.</param>
        public static Onward Next(Purpose purpose, int failed, bool elsewhere, int downs, out bool gaveUp)
        {
            gaveUp = failed > Most;
            if (purpose == Purpose.Mined) return elsewhere && !gaveUp ? Onward.Another : Onward.Keep;     // mined ore is put in the zone or kept
            if (downs >= MostDowns) return Onward.Keep;
            return elsewhere && !gaveUp && downs == 0 ? Onward.Another : Onward.SetDown;
        }

        /// <summary>Nothing has been picked up or put down for too long. A clock that has gone back (another save) starts again.</summary>
        public static bool Stuck(ref double last, double now)
        {
            if (now < last) last = now;
            return now - last >= Wait;
        }
    }

    /// <summary>
    /// Things left alone for a while, by game time: five minutes the first time, twice as long each time after that until
    /// they are put away, an hour at most.
    /// </summary>
    public sealed class Rests
    {
        private sealed class Stay { public double Until, Length; }

        public const double Longest = 3600.0;
        private readonly Dictionary<string, Stay> stays = new Dictionary<string, Stay>();

        public void Add(string item, double now)
        {
            if (stays.Count > 1000) stays.Clear();
            Stay s;
            if (!stays.TryGetValue(item, out s)) stays[item] = s = new Stay { Length = Replans.Rest };
            else s.Length = Math.Min(Longest, s.Length * 2);
            s.Until = now + s.Length;
        }

        public bool Has(string item, double now)
        {
            Stay s;
            return item != null && stays.TryGetValue(item, out s) && now < s.Until && s.Until - now <= s.Length;
        }

        public int Count { get { return stays.Count; } }

        /// <summary>Put away at last.</summary>
        public void Done(string item) { stays.Remove(item); }

        public void Clear() { stays.Clear(); }
    }

    /// <summary>
    /// The note a trip leaves on its hauler, saved with them: which things are of the trip. Where each one is now is looked
    /// up when it is read, so the note only has to name them.
    /// </summary>
    public sealed class TripNote
    {
        public sealed class Item
        {
            public bool Restock;
            public List<string> Units = new List<string>();
        }

        public readonly List<Item> Items = new List<Item>();
        /// <summary>Given by hand, with auto-task off.</summary>
        public bool ByHand;
        /// <summary>Under way: its steps are in the hauler's queue.</summary>
        public bool Active;

        private const string Things = "things", Hand = "byhand", Queue = "queue";

        public Dictionary<string, string> Write()
        {
            StringBuilder sb = new StringBuilder();
            foreach (Item i in Items)
            {
                if (i.Units.Count == 0) continue;
                if (sb.Length > 0) sb.Append('/');
                sb.Append(i.Restock ? 'r' : 'h').Append(string.Join("|", i.Units.ToArray()));
            }
            Dictionary<string, string> map = new Dictionary<string, string> { { Things, sb.ToString() } };
            if (ByHand) map[Hand] = "1";
            if (Active) map[Queue] = "1";
            return map;
        }

        public static TripNote Read(Dictionary<string, string> map)
        {
            TripNote n = new TripNote();
            string all;
            if (map == null || !map.TryGetValue(Things, out all) || string.IsNullOrEmpty(all)) return n;
            n.ByHand = map.ContainsKey(Hand);
            n.Active = map.ContainsKey(Queue);
            foreach (string s in all.Split('/'))
            {
                if (s.Length < 2) continue;
                Item i = new Item { Restock = s[0] == 'r' };
                foreach (string id in s.Substring(1).Split('|')) if (id.Length > 0) i.Units.Add(id);
                if (i.Units.Count > 0) n.Items.Add(i);
            }
            return n;
        }
    }
}
