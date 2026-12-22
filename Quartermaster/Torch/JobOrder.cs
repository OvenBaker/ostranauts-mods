using System;
using System.Collections.Generic;

// Pure model code (see Loadout.cs for why the folder is called Torch): no Unity. The game side is NearestFirst in
// Quartermaster.cs and Torch/Game/Finished.cs; the tests are Tests/JobOrderTests.cs.
namespace Quartermaster.Model
{
    /// <summary>The order a crew member is offered the jobs of one duty in.</summary>
    public static class JobOrder
    {
        /// <summary>
        /// Jobs given to them by name first, then the nearest. A job that has been tried and failed comes after every job
        /// that has not, the one tried longest ago first. One look for work gives up after about ten jobs that cannot be
        /// done, and the game itself moves each job it tries to the back of its list for that reason: sorted by distance
        /// alone, the same few impossible jobs nearby would use up every look.
        /// </summary>
        /// <param name="named">Given to this crew member by name.</param>
        /// <param name="far">Walking distance to each.</param>
        /// <param name="failed">When each last failed (the game's Task2.fLastCheck), 0 if it never has.</param>
        /// <param name="last">
        /// Rubbish for a furnace: after all other work of the duty, however near. Still before what has failed: hauls that find
        /// no room in a full zone would otherwise use up every look, and the rubbish that fills it would never go.
        /// </param>
        /// <param name="first">Loading a gun that is kept loaded: before all other work of the duty that was not given by name.</param>
        public static int[] Order(bool[] named, float[] far, double[] failed, bool[] last = null, bool[] first = null)
        {
            int[] order = new int[far.Length];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) =>
            {
                if (named[a] != named[b]) return named[a] ? -1 : 1;
                bool fa = failed[a] > 0.0, fb = failed[b] > 0.0;
                if (fa != fb) return fa ? 1 : -1;
                if (first != null && !fa && !named[a] && first[a] != first[b]) return first[a] ? -1 : 1;
                if (last != null && !fa && !named[a] && last[a] != last[b]) return last[a] ? 1 : -1;
                int c = fa ? failed[a].CompareTo(failed[b]) : named[a] ? 0 : far[a].CompareTo(far[b]);
                return c != 0 ? c : a.CompareTo(b);
            });
            return order;
        }
    }

    /// <summary>One stockpile zone, as far as a haul to it is concerned.</summary>
    public struct Yard
    {
        /// <summary>The thing lies in it.</summary>
        public bool Here;
        /// <summary>The zone takes things of this kind.</summary>
        public bool Takes;
        /// <summary>How many kinds of thing the zone is limited to; 0 if it takes everything.</summary>
        public int Kinds;
    }

    public static class FinishedHaul
    {
        /// <summary>
        /// Whether a haul is over before it starts: the thing already lies in a stockpile zone that takes it, and no zone
        /// the game would sooner choose takes it too (a zone for ore ahead of one for everything).
        /// </summary>
        public static bool Already(IList<Yard> zones)
        {
            int here = int.MaxValue;
            foreach (Yard y in zones) if (y.Here && y.Takes) here = Math.Min(here, Rank(y.Kinds));
            if (here == int.MaxValue) return false;
            foreach (Yard y in zones) if (y.Takes && Rank(y.Kinds) < here) return false;
            return true;
        }

        /// <summary>
        /// A trip that ended by itself with nothing put away. Its things are left alone for a while: whatever stopped it is
        /// still there, and the job would be handed out again on the next look for work.
        /// </summary>
        /// <param name="why">Why it was stopped early, or null if it ran its course.</param>
        public static bool CameToNothing(int put, string why)
        {
            return put == 0 && why != "order" && why != "auto-off" && why != "superseded" && why != "timeout" && why != "gone";
        }

        /// <summary>The game's order of choosing (JsonZone.CompareTo): a zone for one kind, then for a few, then for everything.</summary>
        private static int Rank(int kinds) { return kinds <= 0 ? int.MaxValue - 1 : kinds; }
    }
}
