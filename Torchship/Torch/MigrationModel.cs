using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The pure rules of swapping a stock wall cooler for a Standard Wall Cooler and a five-triangle 450 K hull radiator,
    /// back to back on the tiles the stock cooler stood on: where each goes, which ships are gone over and when, and how a swap that
    /// fails half way is undone.
    /// </summary>
    internal static class MigrationModel
    {
        internal const string JobWaiting = "a job on it is waiting", Broken = "it is broken";

        /// <summary>Where a part stands: its centre in the world, and the way its right side points.</summary>
        internal struct Spot
        {
            internal double X, Y;
            internal int RightX, RightY;
            internal double Turn { get { return RightX == 1 ? 0.0 : RightY == 1 ? 90.0 : RightX == -1 ? 180.0 : 270.0; } }
        }

        /// <summary>
        /// Where the radiator goes. The stock cooler is three tiles deep: outside, in the wall and on the room's floor. The
        /// radiator has the outer two, so its centre is half a tile further out.
        /// </summary>
        internal static Spot Outward(Spot at)
        {
            at.X -= at.RightY * 0.5;
            at.Y += at.RightX * 0.5;
            return at;
        }

        /// <summary>Where the new cooler goes: it has the inner two, the wall and the floor, so its centre is half a tile nearer the room.</summary>
        internal static Spot Inward(Spot at)
        {
            at.X += at.RightY * 0.5;
            at.Y -= at.RightX * 0.5;
            return at;
        }

        /// <summary>How many fixtures on a wall tile are neither the new cooler nor the new radiator.</summary>
        internal static double Others(double fixtures, double coolers, double roots) { return fixtures - Math.Min(1.0, coolers) - Math.Min(1.0, roots); }

        // ---------------------------------------------------------------- which ships, and when

        /// <summary>
        /// The ships that have been spawned whole and not yet gone over. A ship that leaves and comes back is made anew, so
        /// it is the thing itself that is remembered, never its registration.
        /// </summary>
        internal sealed class Arrivals<T> where T : class
        {
            private readonly List<T> waiting = new List<T>();

            /// <summary>The game has finished spawning a ship as far as it was asked to.</summary>
            internal void Spawned(T ship, bool wasWhole, bool isWhole) { if (isWhole && !wasWhole && !waiting.Contains(ship)) waiting.Add(ship); }

            /// <summary>
            /// The ships to go over now, each given once. None until the game is being played: while a save is loading, the
            /// crew's jobs and whose ship is whose are not known yet. gone: destroyed, or no longer whole; it will be
            /// spawned again if it comes back. unsettled: its rooms are still to be worked out.
            /// </summary>
            internal List<T> Ready(bool playing, Predicate<T> gone, Predicate<T> unsettled)
            {
                if (waiting.Count == 0 || !playing) return null;
                waiting.RemoveAll(gone);
                List<T> ready = waiting.FindAll(s => !unsettled(s));
                waiting.RemoveAll(s => ready.Contains(s));
                return ready;
            }

            internal bool Any { get { return waiting.Count > 0; } }
            internal void Forget() { waiting.Clear(); }
        }

        // ---------------------------------------------------------------- all or nothing

        /// <summary>One thing done to the ship, and how it is put back. Undo must do no harm if Do stopped half way.</summary>
        internal struct Step
        {
            internal readonly Action Do, Undo;
            internal Step(Action act, Action undo) { Do = act; Undo = undo; }
        }

        /// <summary>
        /// Does every step, or puts back all it did, latest first, and throws what stopped it. Putting one step back does
        /// not wait on another: each is tried whatever became of the rest.
        /// </summary>
        internal static void Run(IList<Step> steps, Action<Exception> undoFailed)
        {
            int i = 0;
            try { for (; i < steps.Count; i++) steps[i].Do(); }
            catch (Exception)
            {
                for (; i >= 0; i--)
                    try { if (steps[i].Undo != null) steps[i].Undo(); }
                    catch (Exception e) { undoFailed(e); }
                throw;
            }
        }
    }
}
