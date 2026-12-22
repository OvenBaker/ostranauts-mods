using System;
using System.Collections.Generic;

// Pure model code (see Loadout.cs for why the folder is called Torch): no Unity, no game types. The game side is
// Torch/Game/Mined.cs; the tests are Tests/UnloadingTests.cs.
namespace Quartermaster.Model
{
    /// <summary>What the game's work hand-out has for a crew member now.</summary>
    public enum Next
    {
        /// <summary>Still being worked out, or a short wait of the game's own (suiting up).</summary>
        Waiting,
        /// <summary>Something that does not wait for ore: a job given by name, firefighting, reloading.</summary>
        Urgent,
        Mining,
        Other,
        Nothing
    }

    /// <summary>Why a miner goes to put their ore away.</summary>
    public enum Unload { No, Full, RunOut }

    /// <summary>When a miner takes what they mined to the haul zone, and which pieces of a stack are theirs to put down.</summary>
    public static class Unloading
    {
        /// <summary>Work hand-outs in a row that found nothing before mining counts as run out, though untried mining jobs are listed (the game tries about ten a time).</summary>
        public const int Empties = 3;

        /// <param name="on">The setting, and the person is on auto-task.</param>
        /// <param name="mined">Mined pieces on them that could be put down.</param>
        /// <param name="full">No room for another piece (<see cref="NoRoom"/>).</param>
        /// <param name="more">A mining job they may take is listed and has not just been refused.</param>
        /// <param name="empties">Work hand-outs in a row that found nothing, this one included.</param>
        public static Unload Decide(bool on, int mined, Next next, bool full, bool more, int empties)
        {
            if (!on || mined <= 0) return Unload.No;
            switch (next)
            {
                case Next.Mining: return full ? Unload.Full : Unload.No;
                case Next.Other: return more ? Unload.No : Unload.RunOut;
                case Next.Nothing: return more && empties < Empties ? Unload.No : Unload.RunOut;
                default: return Unload.No;
            }
        }

        /// <summary>
        /// Why one more piece of ore would not fit, or null if it would. What a deposit yields next is chance, so the piece is
        /// taken to be of a kind not carried yet: one that joins no stack. A piece that would knock what is dragged onto the
        /// rock does not fit. <paramref name="ore"/> is any piece they carry, for its size and the slots it goes in.
        /// </summary>
        public static string NoRoom(Loadout now, Thing ore)
        {
            Thing piece = Loadout.Fresh(ore);
            piece.Id = piece.Def = "ore of another kind";
            piece.Count = 1;
            piece.Loads = null;
            return now.Clone().Take(piece, true).Why;
        }

        /// <summary>
        /// How many pieces of a stack can be put down as mined: counted from the top, where the game adds pieces and takes
        /// them off, down to the first that was not mined. All of them: the stack goes down whole.
        /// </summary>
        /// <param name="stack">Piece ids, the top of the stack last.</param>
        public static int OnTop(IList<string> stack, ICollection<string> mined)
        {
            int n = 0;
            for (int i = stack.Count - 1; i >= 0 && mined.Contains(stack[i]); i--) n++;
            return n;
        }

        /// <summary>The one reason given when no stack has anywhere to go: a way that is shut before a zone that is full before no zone.</summary>
        public static string Worst(string a, string b)
        {
            string[] order = { "no-zone", "dest-full", "no-route" };
            return Array.IndexOf(order, b) > Array.IndexOf(order, a) ? b : a;
        }
    }

    /// <summary>
    /// Miners whose ore has nowhere to go: they carry on with it, it is looked at again after a while, and each reason is said
    /// once per person until some of their ore has been put away.
    /// </summary>
    public sealed class Patience
    {
        public const float Seconds = 60f;
        private readonly Dictionary<string, float> until = new Dictionary<string, float>();
        private readonly Dictionary<string, HashSet<string>> said = new Dictionary<string, HashSet<string>>();

        /// <summary>Not to be tried yet. A clock that has gone back (a new session) does not count.</summary>
        public bool Waiting(string who, float now)
        {
            float t;
            return until.TryGetValue(who, out t) && now < t && t - now <= Seconds;
        }

        public void Wait(string who, float now) { until[who] = now + Seconds; }

        /// <summary>None of it could go. True if this is to be said.</summary>
        public bool Kept(string who, string why, float now)
        {
            Wait(who, now);
            HashSet<string> s;
            if (!said.TryGetValue(who, out s)) said[who] = s = new HashSet<string>();
            return s.Add(why);
        }

        /// <summary>Some was put away: what was said may be said again.</summary>
        public void PutAway(string who) { said.Remove(who); }
    }
}
