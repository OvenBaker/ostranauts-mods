using System;
using System.Collections.Generic;

namespace Torchship
{
    /// <summary>A station inside a planet's air, as seen from the planet's centre.</summary>
    public sealed class EntryStation
    {
        public string Name;
        public double Bearing;      // radians
        public double R;            // distance from the planet's centre
        public double W;            // its turn about the centre, radians a second
        public bool NoWake;         // a full station, with a no-wake zone
    }

    public sealed class EntrySpot
    {
        public string Name;         // "VCBR ENTRY W"; "VCBR-VNCA ENTRY" for one between two stations that serves both
        public double Bearing, W;
    }

    /// <summary>
    /// Where a planet's entry points go: one on each side of every station, just over the air and just outside its no-wake
    /// zone, so the torch may brake to the point and still fires on the way down. Stations whose zones run into each other
    /// count as one. Between two that are only just far enough apart, both share the point in the middle. A point high
    /// enough to clear the zone lies straight above its station instead. All lengths in one unit.
    /// </summary>
    public static class EntrySpots
    {
        internal const string Word = " ENTRY";
        private const double Turn = 2.0 * Math.PI;

        private sealed class Arc { public double Lo, Hi, LoExtra, HiExtra; public EntryStation LoAt, HiAt; }

        /// <summary>The angle at the planet's centre between points at r1 and r2 that are d apart; 0 if they are always further apart.</summary>
        public static double Angle(double r1, double r2, double d)
        {
            double c = (r1 * r1 + r2 * r2 - d * d) / (2.0 * r1 * r2);
            return c >= 1.0 ? 0.0 : Math.Acos(Math.Max(-1.0, c));
        }

        /// <param name="clear">how far from a station with a no-wake zone a point must be: the zone and a margin; 0 puts every point straight above its station</param>
        /// <param name="near">stations this close together are one place, and give a point one name</param>
        public static List<EntrySpot> Place(IList<EntryStation> stations, double entryR, double clear, double near)
        {
            List<EntrySpot> spots = new List<EntrySpot>();
            List<Arc> arcs = new List<Arc>();
            foreach (EntryStation s in stations)
            {
                double half = s.NoWake ? Angle(entryR, s.R, clear) : 0.0;
                if (!(half > 0.0)) continue;
                double extra = Math.Max(0.0, Angle(s.R, s.R, clear) - half);      // so much further out and the whole drop, down to the station's height, is outside the zone
                double b = Wrap(s.Bearing);
                arcs.Add(new Arc { Lo = b - half, Hi = b + half, LoExtra = extra, HiExtra = extra, LoAt = s, HiAt = s });
            }
            foreach (EntryStation s in stations)
            {
                if (s.NoWake && Angle(entryR, s.R, clear) > 0.0) continue;
                bool inside = false;
                foreach (Arc a in arcs) if (Wrap(s.Bearing - a.Lo) < a.Hi - a.Lo) inside = true;
                if (!inside) spots.Add(new EntrySpot { Name = s.Name + Word, Bearing = s.Bearing, W = s.W });
            }
            if (arcs.Count == 0) return spots;
            arcs.Sort((x, y) => x.Lo.CompareTo(y.Lo));

            // Join the arcs that run into each other, starting from one that nothing runs into.
            int first = -1;
            for (int i = 0; i < arcs.Count && first < 0; i++)
            {
                bool open = true;
                for (int j = 0; j < arcs.Count; j++)
                {
                    double into = Wrap(arcs[i].Lo - arcs[j].Lo);
                    if (j != i && into <= arcs[j].Hi - arcs[j].Lo && (into > 0.0 || j < i)) open = false;
                }
                if (open) first = i;
            }
            if (first < 0) return spots;      // zones all the way round
            List<Arc> joined = new List<Arc>();
            for (int k = 0; k < arcs.Count; k++)
            {
                Arc a = arcs[(first + k) % arcs.Count];
                double lift = first + k >= arcs.Count ? Turn : 0.0;
                a = new Arc { Lo = a.Lo + lift, Hi = a.Hi + lift, LoExtra = a.LoExtra, HiExtra = a.HiExtra, LoAt = a.LoAt, HiAt = a.HiAt };
                Arc last = joined.Count > 0 ? joined[joined.Count - 1] : null;
                if (last == null || a.Lo > last.Hi) joined.Add(a);
                else if (a.Hi > last.Hi) { last.Hi = a.Hi; last.HiExtra = a.HiExtra; last.HiAt = a.HiAt; }
            }
            for (int i = 0; i < joined.Count; i++)
            {
                Arc a = joined[i], b = joined[(i + 1) % joined.Count];
                double gap = b.Lo + (i + 1 == joined.Count ? Turn : 0.0) - a.Hi;
                string an = NameOf(a.HiAt, stations, near), bn = NameOf(b.LoAt, stations, near);
                if (gap > a.HiExtra + b.LoExtra)
                {
                    spots.Add(new EntrySpot { Name = an + Word + (a.HiAt.W < 0.0 ? " W" : " E"), Bearing = a.Hi + a.HiExtra, W = a.HiAt.W });
                    spots.Add(new EntrySpot { Name = bn + Word + (b.LoAt.W < 0.0 ? " E" : " W"), Bearing = b.Lo - b.LoExtra, W = b.LoAt.W });
                }
                else spots.Add(new EntrySpot { Name = an + "-" + bn + Word, Bearing = a.Hi + 0.5 * gap, W = a.HiAt.W });
            }
            return spots;
        }

        /// <summary>
        /// How far from the planet's centre a point at this bearing has to be to stay clear of every station that has a no-wake zone:
        /// r, or the first height above it that will do. A station that goes round at another rate is passed over: it would only
        /// be in the way now and then, and a point that dodged it would never stand still.
        /// </summary>
        public static double Raise(EntrySpot spot, double r, IList<EntryStation> stations, double clear)
        {
            for (int i = 0; i <= stations.Count; i++)
            {
                double up = r;
                foreach (EntryStation s in stations)
                {
                    if (!s.NoWake || Math.Abs(s.W - spot.W) > Together) continue;
                    double a = s.Bearing - spot.Bearing, along = s.R * Math.Cos(a), aside = s.R * Math.Sin(a);
                    if (Math.Abs(aside) >= clear) continue;
                    double half = Math.Sqrt(clear * clear - aside * aside);
                    if (r > along - half && r < along + half) up = Math.Max(up, along + half);
                }
                if (up == r) break;
                r = up;
            }
            return r;
        }

        private const double Together = 1e-9;       // radians a second: half a kilometre a day at Venus's cloud cities

        /// <summary>Of the stations at one place, the shortest name (the main station's: VNCA, not VNCA_SD).</summary>
        private static string NameOf(EntryStation at, IList<EntryStation> stations, double near)
        {
            string best = at.Name;
            foreach (EntryStation s in stations)
            {
                double dx = s.R * Math.Cos(s.Bearing) - at.R * Math.Cos(at.Bearing), dy = s.R * Math.Sin(s.Bearing) - at.R * Math.Sin(at.Bearing);
                if (!s.NoWake || Math.Sqrt(dx * dx + dy * dy) > near) continue;
                if (s.Name.Length < best.Length || (s.Name.Length == best.Length && string.CompareOrdinal(s.Name, best) < 0)) best = s.Name;
            }
            return best;
        }

        private static double Wrap(double a) { a %= Turn; return a < 0.0 ? a + Turn : a; }
    }
}
