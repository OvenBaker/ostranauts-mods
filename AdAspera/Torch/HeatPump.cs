using System;

namespace AdAspera
{
    /// <summary>
    /// A cooler's arithmetic, apart from the game: how hot its radiator has to run and how much heat it can move.
    /// Checked by tools/cooler-tests.sh, which holds a copy of the sums as they were before radiators could be blocked
    /// or stand apart from their cooler.
    /// </summary>
    internal static class HeatPump
    {
        internal const double Sigma = 5.67e-8, Emissivity = 0.9;
        internal const double PlateDrop = 10.0, MinLift = 20.0, CoolestPlate = 200.0;

        internal struct Balance
        {
            /// <summary>The radiator's temperature (K), heat moved per watt of electricity, what the radiator can shed beyond the sunlight on it (W), and the heat taken from the room (W).</summary>
            internal double Hot, Cop, Net, Cooling;
        }

        /// <summary>What another cooler on the same radiator would take from its room (W), and how cold its plate is (K).</summary>
        internal struct Load
        {
            internal double Want, Plate;
        }

        /// <summary>The cold plate runs a little below the room's air.</summary>
        internal static double Plate(double air) { return Math.Max(CoolestPlate, air - PlateDrop); }

        /// <summary>Heat moved per unit of electricity: a share of the ideal, which falls as the lift grows.</summary>
        internal static double Cop(double share, double cold, double hot)
        {
            return Math.Min(12.0, share * cold / Math.Max(MinLift, hot - cold));
        }

        /// <summary>
        /// What a radiator at temperature th gets rid of, in watts: by glowing, less what the sky sends back,
        /// and into the air around it where there is any. Negative when the air is hotter than the radiator.
        /// </summary>
        private static double Sheds(double k, double th, double back, double film, double air)
        {
            return k * th * th * th * th - back + film * (th - air);
        }

        /// <summary>What a radiator at this temperature can shed beyond what the load needs (watts).</summary>
        private static double Spare(double k, double th, double sunLoad, double cooling, double share, double cold, double back, double film, double air)
        {
            return Sheds(k, th, back, film, air) - sunLoad - cooling * (1.0 + 1.0 / Cop(share, cold, th));
        }

        /// <summary>
        /// The radiator runs as hot as it must to shed the heat taken, the electricity used and the sunlight soaked up.
        /// Hotter means a bigger lift and more electricity, so this finds the coolest temperature that balances; at the
        /// limit, less heat is moved instead.
        ///
        /// view is the share of its surroundings the radiator sees open. It scales the glow and what the sky sends back
        /// alike: a blocked share faces something about as warm as itself, and trades nothing. Air still carries heat off
        /// all of it (film, W/K, at outT), and sunLoad is worked out by whoever asks. sink is the sky's temperature, 0
        /// where there is no air.
        /// </summary>
        internal static Balance Solve(double want, double share, double plate, double limit, double area, double view,
            double sunLoad, double sink, double film, double outT)
        {
            double k = Emissivity * Sigma * area;
            if (view < 1.0) k *= view;
            double back = k * sink * sink * sink * sink;
            double top = Math.Max(plate + MinLift, limit);
            double lo = plate + MinLift, hi = top, th;
            if (Spare(k, lo, sunLoad, want, share, plate, back, film, outT) >= 0.0) th = lo;
            else if (Spare(k, hi, sunLoad, want, share, plate, back, film, outT) < 0.0) th = hi;
            else
            {
                for (int i = 0; i < 40; i++)
                {
                    double mid = 0.5 * (lo + hi);
                    if (Spare(k, mid, sunLoad, want, share, plate, back, film, outT) >= 0.0) hi = mid; else lo = mid;
                }
                th = hi;
            }
            Balance b;
            b.Hot = th;
            b.Cop = Cop(share, plate, th);
            b.Net = Math.Max(0.0, Sheds(k, th, back, film, outT) - sunLoad);
            b.Cooling = Math.Min(want, b.Net / (1.0 + 1.0 / b.Cop));
            return b;
        }

        /// <summary>
        /// The same for a cooler that shares its radiator. There is one radiator temperature: where what it sheds beyond the
        /// sunlight equals the heat and the electricity of every cooler on it. At the limit every cooler moves the same share
        /// of what it wants. Net is the whole radiator's, Cop and Cooling this cooler's own. With nobody else on it, it is
        /// the sum above to the last bit.
        ///
        /// The coolest it runs is set by the coldest plate: a cooler with a warmer one then works at the least lift there is.
        /// </summary>
        internal static Balance Solve(double want, double share, double plate, double limit, double area, double view,
            double sunLoad, double sink, double film, double outT, Load[] others)
        {
            if (others == null || others.Length == 0) return Solve(want, share, plate, limit, area, view, sunLoad, sink, film, outT);
            double k = Emissivity * Sigma * area;
            if (view < 1.0) k *= view;
            double back = k * sink * sink * sink * sink, coldest = plate;
            foreach (Load o in others) coldest = Math.Min(coldest, o.Plate);
            double lo = coldest + MinLift, hi = Math.Max(lo, limit), th;
            if (Sheds(k, lo, back, film, outT) - sunLoad >= Together(want, share, plate, others, lo)) th = lo;
            else if (Sheds(k, hi, back, film, outT) - sunLoad < Together(want, share, plate, others, hi)) th = hi;
            else
            {
                for (int i = 0; i < 40; i++)
                {
                    double mid = 0.5 * (lo + hi);
                    if (Sheds(k, mid, back, film, outT) - sunLoad >= Together(want, share, plate, others, mid)) hi = mid; else lo = mid;
                }
                th = hi;
            }
            double load = Together(want, share, plate, others, th);
            Balance b;
            b.Hot = th;
            b.Cop = Cop(share, plate, th);
            b.Net = Math.Max(0.0, Sheds(k, th, back, film, outT) - sunLoad);
            b.Cooling = load > b.Net ? want * b.Net / load : want;
            return b;
        }

        /// <summary>What all the coolers on a radiator at this temperature put on it: the heat they take and the electricity that takes.</summary>
        private static double Together(double want, double share, double plate, Load[] others, double th)
        {
            double all = want * (1.0 + 1.0 / Cop(share, plate, th));
            foreach (Load o in others) all += o.Want * (1.0 + 1.0 / Cop(share, o.Plate, th));
            return all;
        }
    }

    /// <summary>
    /// How much of a radiator's view of space its own ship takes away. Figures are placeholders from the author's page
    /// ("we can be generous"): half the view lies above and below the deck plan and is never blocked; the first quarter
    /// of what is blocked in the plan is free; with all of it blocked the radiator keeps half its view.
    /// </summary>
    internal static class Clearance
    {
        internal const int Reach = 10, Rays = 16;
        internal const double Free = 0.25, Floor = 0.5;

        /// <summary>The cells each ray crosses, nearest first, as (along the hull, outward) from the radiator's outer tile.</summary>
        private static readonly int[][] Paths = Fan();

        private static int[][] Fan()
        {
            int[][] paths = new int[Rays][];
            for (int i = 0; i < Rays; i++)
            {
                // Equal steps in the sine of the angle: a flat plate sheds as the cosine, so each ray then carries the same heat.
                double s = (2 * i + 1) / (double)Rays - 1.0, c = Math.Sqrt(1.0 - s * s);
                System.Collections.Generic.List<int> cells = new System.Collections.Generic.List<int>();
                int x = 0, y = 1, step = s > 0.0 ? 1 : -1;
                // From the middle of the tile's outer face; each crossing is a distance along the ray.
                double nextX = 0.5 / Math.Abs(s), nextY = 1.0 / c, at = 0.0;
                while (at < Reach)
                {
                    cells.Add(x); cells.Add(y);
                    if (nextX < nextY) { at = nextX; nextX += 1.0 / Math.Abs(s); x += step; }
                    else { at = nextY; nextY += 1.0 / c; y++; }
                }
                paths[i] = cells.ToArray();
            }
            return paths;
        }

        /// <summary>
        /// The share of its rays that meet something, for a radiator whose outer tiles stand width in a row; blocked
        /// is asked for a cell by tiles along the row (0 is the first) and tiles outward (1 is the first beyond it).
        /// </summary>
        internal static double Blocked(int width, Func<int, int, bool> blocked)
        {
            int met = 0;
            for (int tile = 0; tile < width; tile++)
                foreach (int[] path in Paths)
                    for (int i = 0; i < path.Length; i += 2)
                        if (blocked(tile + path[i], path[i + 1])) { met++; break; }
            return width > 0 ? met / (double)(width * Rays) : 0.0;
        }

        /// <summary>The share of the view left, 0.5 to 1, once this share of the in-plane rays is blocked.</summary>
        internal static double View(double blocked)
        {
            return 1.0 - (1.0 - Floor) * Math.Max(0.0, (blocked - Free) / (1.0 - Free));
        }
    }
}
