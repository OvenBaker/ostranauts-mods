using System;
using System.Collections.Generic;
using Quartermaster.Model;

// Quartermaster 0.5.1: the choice of a side to mine a rock face from (Torch/Sides.cs), checked outside the game on drawn
// grids. Not the game's own code: the game side hands Sides the game's tiles, its own tests of a place to stand and its
// own path search (Torch/Game/Reach.cs), none of which run here. What runs here is
//   1 the reach rule (the game's walk out from the target, 1 straight and 1.4142135 diagonal, a place counting within
//     0.6 of the reach rounded up), on open ground, against walls and with places taken;
//   2 a copy of the game's own pick (Pathfinder.GetClosestWalkableDestination with RoomIsReachable, the nearest place
//     in a straight line, rooms that have no door left out) on an asteroid beside a ship: from inside the ship it finds
//     no place at all, from outside it finds one; Sides finds the side that can be walked to in both cases, passing
//     over a sealed pocket that is nearer in a straight line;
//   3 the nearest walk: tried nearest first in a straight line, stopping once nothing left can be nearer.
internal static class SidesTests
{
    private static int passed, failed;

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) { passed++; Console.WriteLine("  pass  " + name + (detail == null ? "" : " (" + detail + ")")); }
        else { failed++; Console.WriteLine("  FAIL  " + name + (detail == null ? "" : ": " + detail)); }
    }

    /// <summary>A square of a drawn grid. Rows are drawn top first; y grows upwards, as in the game.</summary>
    private sealed class Sq
    {
        public int X, Y;
        public char C;
        public int Room = -1;
        public override string ToString() { return X + "," + Y; }
    }

    private sealed class Grid
    {
        public Sq[,] At;
        public int W, H;
        public readonly List<bool> Outer = new List<bool>();
        public readonly List<bool> Doors = new List<bool>();

        public Grid(params string[] rows)
        {
            H = rows.Length;
            W = rows[0].Length;
            At = new Sq[W, H];
            for (int r = 0; r < H; r++)
                for (int x = 0; x < W; x++)
                    At[x, H - 1 - r] = new Sq { X = x, Y = H - 1 - r, C = rows[r][x] };
            Rooms();
        }

        public Sq Get(int x, int y) { return x < 0 || y < 0 || x >= W || y >= H ? null : At[x, y]; }

        public Sq Find(char c)
        {
            foreach (Sq s in At) if (s.C == c) return s;
            return null;
        }

        // '#' rock, 'T' the rock face to mine, 'H' hull: walls. 'D' an airlock door. ',' and 'o' asteroid ground (an 'o'
        // walled in is a sealed pocket); '.', 's' and 'C' ship's ground, outside and in ('C' where the crew member stands).
        public static bool Wall(Sq s) { return s.C == '#' || s.C == 'T' || s.C == 'H'; }
        public static bool Walkable(Sq s) { return s != null && !Wall(s); }
        private static char Kind(Sq s) { return s.C == ',' || s.C == 'o' ? 'A' : 'S'; }

        /// <summary>The game's neighbours: left, up, right, down, then the four diagonals.</summary>
        public Sq[] Around(Sq s)
        {
            return new[] { Get(s.X - 1, s.Y), Get(s.X, s.Y + 1), Get(s.X + 1, s.Y), Get(s.X, s.Y - 1),
                           Get(s.X - 1, s.Y + 1), Get(s.X + 1, s.Y + 1), Get(s.X - 1, s.Y - 1), Get(s.X + 1, s.Y - 1) };
        }

        /// <summary>Rooms as the game makes them: flooded straight across ground of one ship, doors and walls not crossed; a room reaching the grid's edge is open to space; a door belongs to the rooms beside it.</summary>
        private void Rooms()
        {
            foreach (Sq s in At)
            {
                if (s.Room >= 0 || Wall(s) || s.C == 'D') continue;
                int id = Outer.Count;
                Outer.Add(false);
                Doors.Add(false);
                Stack<Sq> todo = new Stack<Sq>();
                s.Room = id;
                todo.Push(s);
                while (todo.Count > 0)
                {
                    Sq t = todo.Pop();
                    Sq[] a = Around(t);
                    for (int j = 0; j < 4; j++)
                    {
                        Sq u = a[j];
                        if (u == null) { Outer[id] = true; continue; }
                        if (u.C == 'D') { Doors[id] = true; continue; }
                        if (Wall(u) || u.Room >= 0 || Kind(u) != Kind(t)) continue;
                        u.Room = id;
                        todo.Push(u);
                    }
                }
            }
        }

        /// <summary>Walking distance, eight ways, no corner cutting; float.MaxValue if there is no way.</summary>
        public float Walk(Sq from, Sq to)
        {
            if (!Walkable(from) || !Walkable(to)) return float.MaxValue;
            Dictionary<Sq, float> d = new Dictionary<Sq, float> { { from, 0f } };
            List<Sq> open = new List<Sq> { from };
            HashSet<Sq> done = new HashSet<Sq>();
            while (open.Count > 0)
            {
                int at = 0;
                for (int i = 1; i < open.Count; i++) if (d[open[i]] < d[open[at]]) at = i;
                Sq t = open[at];
                open.RemoveAt(at);
                if (t == to) return d[t];
                if (!done.Add(t)) continue;
                Sq[] a = Around(t);
                for (int j = 0; j < 8; j++)
                {
                    Sq u = a[j];
                    if (!Walkable(u) || done.Contains(u)) continue;
                    if (j > 3 && (!Walkable(Get(u.X, t.Y)) || !Walkable(Get(t.X, u.Y)))) continue;
                    float du = d[t] + (j > 3 ? Sides.Diagonal : 1f);
                    float known;
                    if (d.TryGetValue(u, out known) && !(du < known)) continue;
                    d[u] = du;
                    if (!open.Contains(u)) open.Add(u);
                }
            }
            return float.MaxValue;
        }

        public static float Line(Sq a, Sq b) { return (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); }

        /// <summary>
        /// A copy of the game's own pick (Pathfinder.GetClosestWalkableDestination, read in 1.1.0.4 to 1.1.0.13): walked
        /// out from the target by cost plus the straight line to the crew member (half as much again into another room),
        /// leaving out any room that is not theirs and has no door unless both are open to space (RoomIsReachable), the
        /// first place found. Null where it finds none (the game then tries the target itself, a wall, and fails).
        /// </summary>
        public Sq GamePick(Sq target, Sq origin, float reach)
        {
            int r = (int)Math.Ceiling(reach);
            Dictionary<Sq, float> cost = new Dictionary<Sq, float> { { target, 0f } };
            Dictionary<Sq, float> prio = new Dictionary<Sq, float> { { target, 0f } };
            List<Sq> open = new List<Sq> { target };
            for (int n = 0; n < 36 && open.Count > 0; n++)
            {
                int at = 0;
                for (int i = 1; i < open.Count; i++) if (prio[open[i]] < prio[open[at]]) at = i;
                Sq t = open[at];
                open.RemoveAt(at);
                float off = cost[t] - r;
                if (off > 1f) continue;
                if (!Wall(t) && off < 0.6f && off >= -0.6f) return t;
                Sq[] a = Around(t);
                for (int j = 0; j < 8; j++)
                {
                    Sq u = a[j];
                    if (u == null) continue;
                    float step = j > 3 ? Sides.Diagonal : 1f, weight = 1f;
                    if (u.Room >= 0 && origin.Room >= 0 && origin.Room != u.Room) { weight = 1.5f; step += 0.5f; }
                    float cu = cost[t] + step;
                    float known;
                    if (cost.TryGetValue(u, out known) && !(cu < known)) continue;
                    if (Wall(u)) continue;
                    if (!Reachable(u, origin)) continue;
                    cost[u] = cu;
                    prio[u] = cu + Line(origin, u) * weight;
                    if (!open.Contains(u)) open.Add(u);
                }
            }
            return null;
        }

        private bool Reachable(Sq u, Sq origin)
        {
            if (u.Room < 0 || u.Room == origin.Room) return true;
            if (Outer[u.Room] && origin.Room >= 0 && Outer[origin.Room]) return true;
            return Doors[u.Room];
        }

        /// <summary>Sides' choice, with walls and nothing else blocking, any ground a place to stand except where <paramref name="taken"/>.</summary>
        public Sq Choice(Sq target, Sq origin, float reach, out float length, out List<Sq> sides, HashSet<Sq> taken = null)
        {
            sides = Sides.InReach(target, reach, Around, Wall, s => !Wall(s) && (taken == null || !taken.Contains(s)));
            return Sides.Nearest(sides, s => Line(origin, s), s => Walk(origin, s), out length);
        }
    }

    private static int Main(string[] args)
    {
        Console.WriteLine("Quartermaster: sides of a rock face");

        Console.WriteLine("1 The reach rule");
        Grid open = new Grid(
            ".......",
            ".......",
            ".......",
            "...T...",
            ".......",
            ".......",
            ".......");
        Sq t = open.Find('T');
        List<Sq> ring = Sides.InReach(t, 1f, open.Around, Grid.Wall, s => !Grid.Wall(s));
        Check("reach 1: the four sides and the four corners", ring.Count == 8 && ring.TrueForAll(s => Math.Abs(s.X - t.X) <= 1 && Math.Abs(s.Y - t.Y) <= 1), string.Join(" ", ring));
        Check("reach 1: straight sides come before corners", ring.Count == 8 && ring.GetRange(0, 4).TrueForAll(s => s.X == t.X || s.Y == t.Y));
        List<Sq> ring2 = Sides.InReach(t, 2f, open.Around, Grid.Wall, s => !Grid.Wall(s));
        int corners = ring2.FindAll(s => Math.Abs(s.X - t.X) == 1 && Math.Abs(s.Y - t.Y) == 1).Count;
        int two = ring2.FindAll(s => (Math.Abs(s.X - t.X) == 2 && s.Y == t.Y) || (Math.Abs(s.Y - t.Y) == 2 && s.X == t.X)).Count;
        int knights = ring2.FindAll(s => Math.Abs(s.X - t.X) + Math.Abs(s.Y - t.Y) == 3 && Math.Abs(s.X - t.X) <= 2 && Math.Abs(s.Y - t.Y) <= 2).Count;
        Check("reach 2: corners (1.41), two straight (2) and knight's moves (2.41), not the sides (1)", ring2.Count == 16 && corners == 4 && two == 4 && knights == 8,
            ring2.Count + " places: " + corners + " corners, " + two + " two straight, " + knights + " knight's");
        HashSet<Sq> taken = new HashSet<Sq> { open.Get(t.X + 1, t.Y) };
        List<Sq> free = Sides.InReach(t, 1f, open.Around, Grid.Wall, s => !Grid.Wall(s) && !taken.Contains(s));
        Check("a place someone else stands on or is going to is left out", free.Count == 7 && !free.Contains(open.Get(t.X + 1, t.Y)));

        Grid buried = new Grid(
            ",,,,,,,",
            ",#####,",
            ",#####,",
            ",##T##,",
            ",#####,",
            ",#####,",
            ",,,,,,,");
        Sq bt = buried.Find('T');
        Check("rock inside rock has no side to work from", Sides.InReach(bt, 1f, buried.Around, Grid.Wall, s => !Grid.Wall(s)).Count == 0);
        Check("and nothing is chosen", buried.Choice(bt, buried.Get(0, 0), 1f, out float bl, out List<Sq> bs) == null && bl == float.MaxValue);

        Console.WriteLine("2 An asteroid beside a ship");
        // The ship is above, its airlock at D; the face T has a sealed pocket above it (nearer the ship in a straight
        // line) and open ground to its right.
        Grid rock = new Grid(
            "...HHHHH.....",
            "...HsCsH.....",
            "...HHDHH.....",
            ".............",
            ",,,,,,,,,,,,,",
            ",#######,,,,,",
            ",###o###,,,,,",
            ",###T,,,,,,,,",
            ",#######,,,,,",
            ",,,,,,,,,,,,,");
        Sq face = rock.Find('T'), crew = rock.Find('C'), pocket = rock.Find('o'), right = rock.Get(face.X + 1, face.Y);
        Check("the drawing: crew inside a room with a door, not open to space", crew.Room >= 0 && !rock.Outer[crew.Room] && rock.Doors[crew.Room]);
        Check("the drawing: asteroid ground is open to space and has no door", rock.Outer[right.Room] && !rock.Doors[right.Room]);
        Check("the drawing: the pocket is a room of its own, closed, no door", pocket.Room != right.Room && !rock.Outer[pocket.Room] && !rock.Doors[pocket.Room]);
        Check("the drawing: the pocket is nearer the crew member in a straight line than the open side", Grid.Line(crew, pocket) < Grid.Line(crew, right));
        Check("the drawing: the open side can be walked to from inside, through the airlock", rock.Walk(crew, right) < float.MaxValue, rock.Walk(crew, right).ToString("0.0"));

        Check("the game's pick from inside the ship: no place at all (the job goes red)", rock.GamePick(face, crew, 1f) == null);
        Sq chosen = rock.Choice(face, crew, 1f, out float walked, out List<Sq> found);
        Check("the sides found: the pocket and the open side", found.Count == 2 && found.Contains(pocket) && found.Contains(right), string.Join(" ", found));
        Check("chosen from inside: the open side, not the nearer pocket", chosen == right, (chosen == null ? "none" : chosen.ToString()) + ", a walk of " + walked.ToString("0.0"));

        Sq outside = rock.Get(10, 7);
        Sq pickOut = rock.GamePick(face, outside, 1f);
        Check("the game's pick from the ship's outside: the open side (open to space both)", pickOut == right, pickOut == null ? "none" : pickOut.ToString());
        Sq onRock = rock.Get(10, 4);
        Sq pickOn = rock.GamePick(face, onRock, 1f);
        Check("the game's pick from asteroid ground: the open side", pickOn == right, pickOn == null ? "none" : pickOn.ToString());
        Check("Sides agrees from there", rock.Choice(face, onRock, 1f, out float wOn, out List<Sq> sOn) == right);

        // A wall of rock right across, the face in it: ground above and below, no way between them.
        Grid across = new Grid(
            ",,,,,,,,,,,",
            ",,,,,,,,,,,",
            ",,,,,,,,,,,",
            "#####T#####",
            ",,,,,,,,,,,");
        Sq tf = across.Find('T');
        Sq below = across.Get(tf.X, tf.Y - 1), far = across.Get(0, 4);
        Sq ch = across.Choice(tf, below, 1f, out float w2, out List<Sq> f2);
        Check("standing at the side below: that side, no walk", ch == below && w2 == 0f, ch == null ? "none" : ch + " " + w2);
        Check("the sides found: two straight and four corners", f2.Count == 6, string.Join(" ", f2));
        Check("the drawing: the side below cannot be walked to from the top left", across.Walk(far, below) == float.MaxValue);
        Sq ch2 = across.Choice(tf, far, 1f, out float w3, out List<Sq> f3);
        Check("from the top left: a side above", ch2 != null && ch2.Y > tf.Y, (ch2 == null ? "none" : ch2.ToString()) + ", a walk of " + w3.ToString("0.0"));

        Console.WriteLine("3 The nearest walk");
        string[] names = { "a", "b", "c" };
        float[] line = { 1f, 2f, 3f };
        float[] walk = { float.MaxValue, 10f, 2.5f };
        int calls = 0;
        string pick = Sides.Nearest(new List<string>(names), s => line[Array.IndexOf(names, s)], s => { calls++; return walk[Array.IndexOf(names, s)]; }, out float len);
        Check("an unwalkable nearest, a long walk, then a short one: the short one", pick == "c" && len == 2.5f && calls == 3, pick + " " + len);
        float[] walk2 = { 1.2f, 50f, 50f };
        calls = 0;
        string pick2 = Sides.Nearest(new List<string>(names), s => line[Array.IndexOf(names, s)], s => { calls++; return walk2[Array.IndexOf(names, s)]; }, out float len2);
        Check("a short walk to the nearest: the rest are not tried", pick2 == "a" && calls == 1, pick2 + ", " + calls + " tried");
        string none = Sides.Nearest(new List<string>(names), s => line[Array.IndexOf(names, s)], s => float.MaxValue, out float len3);
        Check("none can be walked to: none", none == null && len3 == float.MaxValue);

        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
