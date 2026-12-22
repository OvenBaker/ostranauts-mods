using System;
using System.Collections.Generic;

// Pure model code (see Loadout.cs for why the folder is called Torch): no Unity, no game types. The game side
// (Torch/Game/Reach.cs) hands it the game's own tiles through the delegates; the tests (Tests/SidesTests.cs) hand it
// the squares of a drawn grid.
namespace Quartermaster.Model
{
    /// <summary>
    /// Where a crew member can stand to work on something, such as a rock face to mine: the game's own rule for a place
    /// in reach (Pathfinder.GetClosestWalkableDestination) without the part that leaves out rooms it thinks cannot be
    /// entered, and then the place with the shortest walk.
    /// </summary>
    public static class Sides
    {
        /// <summary>The game's step to a diagonal neighbour.</summary>
        public const float Diagonal = 1.4142135f;

        /// <summary>
        /// Every place in reach of <paramref name="target"/>, as the game finds them: walked out from the target eight
        /// ways (the first four of <paramref name="around"/> straight, a step of 1; the last four diagonal, 1.4142135),
        /// never onto a tile that <paramref name="blocks"/> (a wall, a forbidden zone), a place counting when its walk
        /// from the target is within 0.6 of the reach rounded up and someone can <paramref name="standOn"/> it and work
        /// from there. Places found are not walked through. Cheapest first; at most <paramref name="most"/> tiles looked at.
        /// </summary>
        public static List<T> InReach<T>(T target, float reach, Func<T, T[]> around, Func<T, bool> blocks, Func<T, bool> standOn, int most = 64) where T : class
        {
            List<T> found = new List<T>();
            if (target == null || around == null || blocks == null || standOn == null) return found;
            int r = (int)Math.Ceiling(reach);
            Dictionary<T, float> cost = new Dictionary<T, float>();
            HashSet<T> done = new HashSet<T>();
            List<T> open = new List<T>();
            cost[target] = 0f;
            open.Add(target);
            for (int n = 0; n < most && open.Count > 0; n++)
            {
                int at = 0;
                for (int i = 1; i < open.Count; i++) if (cost[open[i]] < cost[open[at]]) at = i;
                T t = open[at];
                open.RemoveAt(at);
                if (!done.Add(t)) continue;
                float c = cost[t];
                float off = c - r;
                if (off > 1f) continue;
                if (off < 0.6f && off >= -0.6f && standOn(t)) { found.Add(t); continue; }
                T[] next = around(t);
                if (next == null) continue;
                for (int j = 0; j < next.Length && j < 8; j++)
                {
                    T u = next[j];
                    if (u == null || done.Contains(u)) continue;
                    float cu = c + (j > 3 ? Diagonal : 1f);
                    float known;
                    if (cost.TryGetValue(u, out known) && !(cu < known)) continue;
                    if (blocks(u)) continue;
                    cost[u] = cu;
                    if (!open.Contains(u)) open.Add(u);
                }
            }
            return found;
        }

        /// <summary>
        /// The place with the shortest walk (<paramref name="walk"/>, float.MaxValue where there is no way), trying them
        /// nearest first in a straight line and stopping once none left could beat the best walk found, since no walk is
        /// shorter than the straight line. Null, with <paramref name="length"/> float.MaxValue, if none can be walked to.
        /// </summary>
        public static T Nearest<T>(List<T> places, Func<T, float> straight, Func<T, float> walk, out float length) where T : class
        {
            length = float.MaxValue;
            T best = null;
            if (places == null || places.Count == 0 || straight == null || walk == null) return null;
            int n = places.Count;
            float[] line = new float[n];
            int[] order = new int[n];
            for (int i = 0; i < n; i++) { order[i] = i; line[i] = places[i] == null ? float.MaxValue : straight(places[i]); }
            Array.Sort(order, (a, b) => { int c = line[a].CompareTo(line[b]); return c != 0 ? c : a.CompareTo(b); });
            foreach (int i in order)
            {
                if (places[i] == null || line[i] == float.MaxValue) continue;
                if (best != null && line[i] > length + 0.01f) break;
                float w = walk(places[i]);
                if (w < length) { length = w; best = places[i]; }
            }
            return best;
        }
    }
}
