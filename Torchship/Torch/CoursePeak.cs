using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>
    /// The highest acceleration a plotted course asks of the ship, burn slice by burn slice, as the plan itself
    /// worked it out: each slice's figure is the drive's thrust over the ship's mass where that slice ends, after
    /// the reactant the plan bills for it has gone. A ship flying at a fixed rate peaks where it is lightest, at
    /// the end of its last burn, not at the mass it set out with.
    /// </summary>
    public sealed class CoursePeak
    {
        private readonly List<double> ends = new List<double>();
        private readonly List<double> gees = new List<double>();

        /// <summary>A burn slice ending at this epoch, and the most it delivered, in g.</summary>
        public void Note(double endEpoch, double g)
        {
            if (double.IsNaN(g) || !(g > 0.0)) return;
            ends.Add(endEpoch); gees.Add(g);
        }

        public bool Any { get { return gees.Count > 0; } }

        /// <summary>The highest of the whole course.</summary>
        public double Whole { get { double m = 0.0; for (int i = 0; i < gees.Count; i++) m = Math.Max(m, gees[i]); return m; } }

        /// <summary>The highest still to come from this epoch on; the whole course's once every burn is behind.</summary>
        public double From(double epoch)
        {
            double m = 0.0; bool any = false;
            for (int i = 0; i < gees.Count; i++)
                if (ends[i] > epoch) { m = Math.Max(m, gees[i]); any = true; }
            return any ? m : Whole;
        }
    }
}
