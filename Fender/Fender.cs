using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Fender
{
    /// <summary>
    /// Fender: being bumped by another ship no longer flings yours across the system.
    ///
    /// The game treats every ship as a circle. Two ships collide when their circles overlap, whatever
    /// their hulls look like, and three things then go wrong for a large player ship:
    ///  - a long or irregular ship collides with things that are plainly clear of its hull;
    ///  - a ship that has just undocked from you starts inside your circle. The game spares AI ships
    ///    from colliding with the ship they have just left, but not when that ship is yours;
    ///  - each tick of overlap pushes both ships apart by the same distance, whatever they weigh;
    ///  - some paths set your velocity outright, with no regard to mass.
    /// This mod checks the two hull outlines before letting a collision with your ship go ahead, gives
    /// your ship the same grace on undocking, and after a real collision holds the change to your ship
    /// to what the two masses allow.
    /// </summary>
    [BepInPlugin(Guid, "Fender", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.fender";
        public const string Version = "0.4.1";
        internal const double MetresPerAU = 1.0 / 6.6845869117759804E-12;

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, Grace, ByMass, Report, Hulls, Parting, Reveal, Crumple, Spin;
        internal static ConfigEntry<float> CrumpleScale;
        internal static ConfigEntry<int> Margin;
        internal static ConfigEntry<KeyboardShortcut> MatchKey;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "Master switch.");
            Grace = Config.Bind("General", "UndockGrace", true,
                "A ship that has just undocked from yours cannot collide with you until it has moved clear. The game already does this between AI ships.");
            Hulls = Config.Bind("General", "Hulls", true,
                "When the game says another ship has hit yours, check the two hull outlines, as drawn on the nav display. If the hulls are clear of each other there is no collision. The game itself only compares two circles.");
            Margin = Config.Bind("General", "HullMargin", 1,
                new ConfigDescription("How close two hulls may come before it counts as touching, in hull tiles.", new AcceptableValueRange<int>(0, 5)));
            Parting = Config.Bind("General", "Parting", true,
                "Only when a ship's hull outline is not known, so the hulls cannot be compared: two ships that are moving apart, neither of them turning hard, cannot collide.");
            Reveal = Config.Bind("General", "ProximityReveals", true,
                "A ship close enough to set off your proximity alarm is close enough to make out: your nav station identifies it and can draw its hull when you zoom in. Without this an unidentified derelict stays a marker however close you are, and you cannot see the hull you are trying not to hit.");
            Crumple = Config.Bind("Damage", "Crumple", true,
                "A collision damages both hulls where they met, driving inward along the line of the hit. How deep depends on how fast the two parts closed, counting each ship's turning, and on the other ship's mass. The game's own rule does no damage at all below 200 m/s.");
            CrumpleScale = Config.Bind("Damage", "CrumpleScale", 1f,
                new ConfigDescription("Multiplies collision damage. At 1, between ships of equal mass: a 5 m/s bump dents the plating where it touched; 10 m/s holes a wall; 20 m/s destroys about five walls or floors; 70 m/s destroys sixty-odd and kills anyone in the way.", new AcceptableValueRange<float>(0f, 10f)));
            Spin = Config.Bind("Damage", "Spin", true,
                "A hit away from your ship's centre sets it turning.");
            ByMass = Config.Bind("General", "ByMass", true,
                "After a collision, your ship's change of speed and position is held to what the two ships' masses allow. A small ship can no longer shove a large one.");
            Report = Config.Bind("General", "Report", true,
                "Write a line to the BepInEx log for each collision involving your ship: masses, speeds and what was changed.");
            MatchKey = Config.Bind("Rescue", "MatchKey", new KeyboardShortcut(KeyCode.M, KeyCode.LeftControl, KeyCode.LeftShift),
                "A way out if you have already been flung: sets your ship's velocity to that of the nearest station. This is a cheat; it is here to undo a bad collision.");

            Harmony harmony = new Harmony(Guid);
            int failed = 0;
            foreach (Type type in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { harmony.CreateClassProcessor(type).Patch(); }
                catch (Exception e)
                {
                    failed++;
                    Log.LogError("Part unavailable (" + type.Name + "): the game has changed under it. " + e.Message);
                }
            }
            Log.LogInfo("Fender " + Version + " loaded" + (failed > 0 ? " with " + failed + " part(s) unavailable." : "."));
        }

        private void Update()
        {
            try
            {
                if (!Enabled.Value || CrewSim.objInstance == null || CrewSim.system == null) return;
                Leaving.Tick();
                Hull.Tick();
                if (Reveal.Value) Near.Tick();
                if (MatchKey.Value.IsDown()) Rescue.Match();
            }
            catch (Exception e) { Once("Fender's update failed", e); }
        }

        private static readonly HashSet<string> said = new HashSet<string>();
        internal static void Once(string what, Exception e) { if (said.Add(what)) Log.LogError(what + ": " + e); }

        internal static Ship Mine()
        {
            CondOwner crew = CrewSim.GetSelectedCrew();
            return crew != null ? crew.ship : null;
        }

        internal static void Say(string text)
        {
            Log.LogInfo(text);
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew != null) crew.LogMessage(text, "Neutral", crew.strID);
        }
    }

    /// <summary>Which ships have just undocked from yours and are still inside your circle.</summary>
    internal static class Leaving
    {
        private static readonly HashSet<string> docked = new HashSet<string>();
        private static readonly Dictionary<string, float> clearing = new Dictionary<string, float>();
        private static string mine;
        private static float looked;
        private const float Longest = 600f;      // seconds; nothing stays excused for ever

        internal static bool Excused(Ship them) { return them != null && them.strRegID != null && (clearing.ContainsKey(them.strRegID) || docked.Contains(them.strRegID)); }

        internal static void Tick()
        {
            if (Time.unscaledTime - looked < 0.2f) return;
            looked = Time.unscaledTime;
            Ship me = Plugin.Mine();
            if (me == null || me.objSS == null) { docked.Clear(); clearing.Clear(); mine = null; return; }
            if (me.strRegID != mine) { docked.Clear(); clearing.Clear(); mine = me.strRegID; }
            HashSet<string> now = new HashSet<string>();
            foreach (Ship s in me.GetAllDockedShips()) if (s != null && s.strRegID != null) now.Add(s.strRegID);
            foreach (string reg in docked) if (!now.Contains(reg)) clearing[reg] = Time.unscaledTime;
            docked.Clear();
            foreach (string reg in now) { docked.Add(reg); clearing.Remove(reg); }
            if (clearing.Count == 0) return;
            foreach (string reg in new List<string>(clearing.Keys))
            {
                Ship them = CrewSim.system.GetShipByRegID(reg);
                bool gone = Time.unscaledTime - clearing[reg] > Longest;
                // The game unloads a station and loads it afresh as you leave: missing for a moment is not clear of it.
                if (them == null || them.bDestroyed || them.objSS == null) { if (gone) clearing.Remove(reg); continue; }
                // Clear once the two circles no longer overlap, with a little to spare.
                if (!gone) gone = me.objSS.GetRangeTo(them.objSS) > CollisionManager.GetCollisionDistanceAU(me, them) * 1.05;
                // With both outlines known and the hulls apart, the hull test can take over: flying back into the station is a collision.
                if (!gone && Plugin.Hulls.Value && Hull.Both(me, them)) gone = Hull.Clear(me, them);
                if (gone) clearing.Remove(reg);
            }
        }
    }

    /// <summary>One ship and everything docked to it, as it was before a collision.</summary>
    internal sealed class Before
    {
        internal Ship Me, Them;
        internal readonly List<Ship> Mine = new List<Ship>(), Theirs = new List<Ship>();
        internal readonly List<double[]> MineWas = new List<double[]>();     // x, y, vx, vy
        internal double MassMine, MassTheirs, Closing, TheirVx, TheirVy;
        internal bool MineLocked, TheirsLocked;
    }

    [HarmonyPatch(typeof(CollisionManager), "ProcessCollision", new[] { typeof(Ship), typeof(Ship), typeof(double) })]
    internal static class Bump
    {
        private static float reported;

        private static bool Prefix(Ship a, Ship b, out Before __state)
        {
            __state = null;
            try
            {
                if (!Plugin.Enabled.Value || a == null || b == null || a.objSS == null || b.objSS == null || a.bDestroyed || b.bDestroyed) return true;
                bool pa = a.IsPlayerShip(), pb = b.IsPlayerShip();
                if (pa == pb) return true;
                Ship me = pa ? a : b, them = pa ? b : a;
                if (Plugin.Grace.Value && Leaving.Excused(them))
                {
                    if (Plugin.Report.Value && Time.unscaledTime - reported > 5f)
                    {
                        reported = Time.unscaledTime;
                        Plugin.Log.LogInfo(them.strRegID + " has just undocked and is still within your ship's collision circle. No collision.");
                    }
                    return false;
                }
                if (Plugin.Parting.Value && !(Plugin.Hulls.Value && Hull.Both(me, them)) && Apart(me, them))
                {
                    if (Plugin.Report.Value && Time.unscaledTime - reported > 5f)
                    {
                        reported = Time.unscaledTime;
                        Plugin.Log.LogInfo(them.strRegID + " is within your ship's collision circle but the two of you are moving apart. No collision.");
                    }
                    return false;
                }
                if (Plugin.Hulls.Value && Hull.Clear(me, them))
                {
                    if (Plugin.Report.Value && Time.unscaledTime - reported > 5f)
                    {
                        reported = Time.unscaledTime;
                        Plugin.Log.LogInfo("Collision circles overlap with " + them.strRegID + " but the hulls are clear of each other. No collision.");
                    }
                    return false;
                }
                if (!Plugin.ByMass.Value && !Plugin.Report.Value) return true;
                Before s = new Before { Me = me, Them = them, MassMine = me.Mass, MassTheirs = them.Mass, MineLocked = me.objSS.bIsBO, TheirsLocked = them.objSS.bIsBO };
                s.Mine.Add(me);
                foreach (Ship d in me.GetAllDockedShips()) if (d != null && !d.bDestroyed && d.objSS != null) { s.Mine.Add(d); s.MassMine += d.Mass; s.MineLocked |= d.objSS.bIsBO; }
                s.Theirs.Add(them);
                foreach (Ship d in them.GetAllDockedShips()) if (d != null && !d.bDestroyed && d.objSS != null) { s.Theirs.Add(d); s.MassTheirs += d.Mass; s.TheirsLocked |= d.objSS.bIsBO; }
                foreach (Ship m in s.Mine) s.MineWas.Add(new[] { m.objSS.vPosx, m.objSS.vPosy, m.objSS.vVelX, m.objSS.vVelY });
                double rx = me.objSS.vVelX - them.objSS.vVelX, ry = me.objSS.vVelY - them.objSS.vVelY;
                s.Closing = Math.Sqrt(rx * rx + ry * ry);
                s.TheirVx = them.objSS.vVelX; s.TheirVy = them.objSS.vVelY;
                __state = s;
            }
            catch (Exception e) { Plugin.Once("Looking at a collision failed", e); }
            return true;
        }

        /// <summary>
        /// A stand-in for the hull test, used only when that cannot run. It goes by the ships' centres, so with long hulls it can be
        /// wrong: a hull moving sideways into something near its end is closing on it while the centres draw apart.
        /// </summary>
        /// <summary>Moving apart along the line between them, by more than a crawl, and neither turning faster than about three degrees a second.</summary>
        private static bool Apart(Ship me, Ship them)
        {
            double ux = me.objSS.vPosx - them.objSS.vPosx, uy = me.objSS.vPosy - them.objSS.vPosy, len = Math.Sqrt(ux * ux + uy * uy);
            if (len <= 0.0) return false;
            double parting = ((me.objSS.vVelX - them.objSS.vVelX) * ux + (me.objSS.vVelY - them.objSS.vVelY) * uy) / len * Plugin.MetresPerAU;
            return parting > 0.05 && Mathf.Abs(me.objSS.fW) < 0.05f && Mathf.Abs(them.objSS.fW) < 0.05f;
        }

        private static void Postfix(Before __state)
        {
            Before s = __state;
            if (s == null) return;
            try
            {
                if (s.Me.objSS == null || s.MineWas.Count == 0) return;
                double[] was = s.MineWas[0];
                double dvx = s.Me.objSS.vVelX - was[2], dvy = s.Me.objSS.vVelY - was[3], dv = Math.Sqrt(dvx * dvx + dvy * dvy);
                double dpx = s.Me.objSS.vPosx - was[0], dpy = s.Me.objSS.vPosy - was[1];
                string did = "left as the game had it";
                bool known = s.MassMine > 0.0 && s.MassTheirs > 0.0 && !double.IsNaN(dv);
                if (Plugin.ByMass.Value && known)
                {
                    // The most a fully elastic collision could change your speed, given the two masses.
                    double share = s.MassTheirs / (s.MassMine + s.MassTheirs), most = 2.0 * share * s.Closing;
                    double keepV = dv > most * 1.02 && dv > 0.0 ? most / dv : 1.0;
                    // The game pushes both ships apart equally. Yours moves by its share; the other takes the rest.
                    double keepP = share < 0.5 ? 2.0 * share : 1.0;
                    if (keepV < 1.0 || keepP < 1.0)
                    {
                        for (int i = 0; i < s.Mine.Count && i < s.MineWas.Count; i++)
                        {
                            ShipSitu ss = s.Mine[i].objSS;
                            double[] w = s.MineWas[i];
                            if (ss == null) continue;
                            ss.vVelX = w[2] + (ss.vVelX - w[2]) * keepV;
                            ss.vVelY = w[3] + (ss.vVelY - w[3]) * keepV;
                            ss.vPosx = w[0] + (ss.vPosx - w[0]) * keepP;
                            ss.vPosy = w[1] + (ss.vPosy - w[1]) * keepP;
                        }
                        if (keepP < 1.0)
                            foreach (Ship t in s.Theirs)
                                if (t.objSS != null) { t.objSS.vPosx -= dpx * (1.0 - keepP); t.objSS.vPosy -= dpy * (1.0 - keepP); }
                        did = "held to the masses: speed change x" + keepV.ToString("0.###") + ", push x" + keepP.ToString("0.###");
                    }
                }
                try { Crush.Apply(s); }
                catch (Exception e) { Plugin.Once("Working out collision damage failed", e); }
                if (Plugin.Report.Value && (dv * Plugin.MetresPerAU > 0.05 || Time.unscaledTime - reported > 5f))
                {
                    reported = Time.unscaledTime;
                    double after = Math.Sqrt(Math.Pow(s.Me.objSS.vVelX - was[2], 2) + Math.Pow(s.Me.objSS.vVelY - was[3], 2));
                    Plugin.Log.LogInfo("Collision with " + s.Them.strRegID + ": your mass " + s.MassMine.ToString("0") + " kg, theirs " + s.MassTheirs.ToString("0")
                        + " kg; closing at " + (s.Closing * Plugin.MetresPerAU).ToString("0.0") + " m/s; orbit-locked: you " + s.MineLocked + ", them " + s.TheirsLocked
                        + "; the game changed your speed by " + (dv * Plugin.MetresPerAU).ToString("0.0") + " m/s, now " + (after * Plugin.MetresPerAU).ToString("0.0") + " m/s (" + did + ").");
                }
            }
            catch (Exception e) { Plugin.Once("Correcting a collision failed", e); }
        }
    }

    /// <summary>
    /// A ship's hull as the nav display draws it. The game makes the outline from the ship's floor plan: every
    /// tile becomes three by three cells, the cells are centred on the middle of their bounding box, and the
    /// whole is scaled so that the outline's farthest point lies on the collision circle. It is then turned by
    /// the ship's grid rotation and by its heading. The same steps are followed here for the tiles themselves,
    /// so the test agrees with what the display shows.
    /// </summary>
    internal sealed class Hull
    {
        private readonly List<Vector2> cells = new List<Vector2>();      // tile centres, in cells from the middle
        private readonly HashSet<long> near = new HashSet<long>();       // tiles, and those within the margin of one
        private float cx, cy, perCell;
        private int count, size, margin;
        private static readonly Dictionary<string, Hull> Known = new Dictionary<string, Hull>();

        private static long Key(int x, int y) { return ((long)x << 32) ^ (uint)y; }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Ship, object> Asked = new System.Runtime.CompilerServices.ConditionalWeakTable<Ship, object>();

        /// <summary>
        /// The game leaves a station without a floor plan when it loads it from a save, so there is no outline to test or draw.
        /// This makes the plan from the station's saved parts, as the game does for every other ship (and in its own ship-sale list).
        /// </summary>
        internal static void Plan(Ship ship)
        {
            object asked;
            if (ship == null || ship.bDestroyed || (ship.FloorPlan != null && ship.FloorPlan.Count > 0) || Asked.TryGetValue(ship, out asked)) return;
            Asked.Add(ship, ship.strRegID ?? "");
            JsonShip saved = ship.json;
            if (saved == null || saved.aItems == null || saved.nGridRotation != ship.nGridRotation) return;
            List<Vector2> plan = Ostranauts.ShipGUIs.Utilities.SilhouetteUtility.GetFloorVectors(saved.aItems);
            if (plan != null && plan.Count >= 3) { ship.FloorPlan = plan; ship.SilhouettePoints = null; }
        }

        private static Hull Of(Ship ship)
        {
            Plan(ship);
            if (ship == null || ship.strRegID == null || ship.objSS == null || ship.FloorPlan == null || ship.FloorPlan.Count < 3) return null;
            Hull h;
            if (Known.TryGetValue(ship.strRegID, out h) && h != null && h.count == ship.FloorPlan.Count && h.size == ship.objSS.Size && h.margin == Plugin.Margin.Value) return h;
            if (ship.SilhouettePoints == null || ship.SilhouettePoints.Count == 0)
                ship.SilhouettePoints = Ostranauts.ShipGUIs.Utilities.SilhouetteUtility.GenerateVectorPoints(ship.FloorPlan);
            if (ship.SilhouettePoints == null || ship.SilhouettePoints.Count == 0) return null;
            float far = 0f;
            foreach (Vector2 p in ship.SilhouettePoints) far = Mathf.Max(far, p.magnitude);
            if (far <= 0f) return null;
            h = new Hull { count = ship.FloorPlan.Count, size = ship.objSS.Size, margin = Plugin.Margin.Value, perCell = ship.objSS.Size / far };
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (Vector2 t in ship.FloorPlan)
            {
                minX = Mathf.Min(minX, t.x * 3f); maxX = Mathf.Max(maxX, t.x * 3f + 2f);
                minY = Mathf.Min(minY, t.y * 3f); maxY = Mathf.Max(maxY, t.y * 3f + 2f);
            }
            h.cx = (minX + maxX) / 2f; h.cy = (minY + maxY) / 2f;
            int m = h.margin;
            foreach (Vector2 t in ship.FloorPlan)
            {
                h.cells.Add(new Vector2(t.x * 3f + 1f - h.cx, t.y * 3f + 1f - h.cy));
                int tx = Mathf.RoundToInt(t.x), ty = Mathf.RoundToInt(t.y);
                for (int dx = -m; dx <= m; dx++) for (int dy = -m; dy <= m; dy++) h.near.Add(Key(tx + dx, ty + dy));
            }
            Known[ship.strRegID] = h;
            return h;
        }

        /// <summary>Whether both ships have a hull that can be compared.</summary>
        internal static bool Both(Ship a, Ship b)
        {
            try { return Of(a) != null && Of(b) != null; }
            catch (Exception) { return false; }
        }

        private static double epoch = -1.0, frame;

        /// <summary>Where two hulls last touched: a tile of each, in its own floor plan. Good for the frame it was found in.</summary>
        internal static Ship TouchA, TouchB;
        internal static Vector2 TileA, TileB;
        internal static int TouchFrame = -1;

        private Vector2 Tile(Vector2 cell) { return new Vector2((cell.x + cx - 1f) / 3f, (cell.y + cy - 1f) / 3f); }

        /// <summary>A floor-plan tile as an offset from the ship's centre in the world, in metres on the collision scale.</summary>
        internal static bool Offset(Ship ship, Vector2 tile, out double x, out double y)
        {
            x = y = 0.0;
            Hull h = Of(ship);
            if (h == null) return false;
            float lx = (tile.x * 3f + 1f - h.cx) * h.perCell, ly = (tile.y * 3f + 1f - h.cy) * h.perCell;
            float g = Grid(ship), cg = Mathf.Cos(g), sg = Mathf.Sin(g), cf = Mathf.Cos(ship.objSS.fRot), sf = Mathf.Sin(ship.objSS.fRot);
            float gx = lx * cg + ly * sg, gy = -lx * sg + ly * cg;
            x = gx * cf - gy * sf; y = gx * sf + gy * cf;
            return true;
        }

        /// <summary>A direction in the world, turned into the ship's own floor plan.</summary>
        internal static Vector2 Inward(Ship ship, double wx, double wy)
        {
            float g = Grid(ship), cg = Mathf.Cos(g), sg = Mathf.Sin(g), cf = Mathf.Cos(ship.objSS.fRot), sf = Mathf.Sin(ship.objSS.fRot);
            double hx = wx * cf + wy * sf, hy = -wx * sf + wy * cf;
            return new Vector2((float)(hx * cg - hy * sg), (float)(hx * sg + hy * cg));
        }
        private static readonly Dictionary<string, double> Seen = new Dictionary<string, double>();

        /// <summary>Once a frame: how much of the game's time the last frame covered.</summary>
        internal static void Tick()
        {
            double now = StarSystem.fEpoch;
            if (epoch >= 0.0 && now > epoch) frame = now - epoch;
            epoch = now;
        }

        /// <summary>
        /// True only when both hulls are known and no tile of either has come within the margin of the other, now or at any
        /// point since the pair was last looked at. A fast ship covers many tiles between looks, so its path over that time is
        /// walked in steps of under half a tile. If that would take too many steps to do properly, the answer is "not clear"
        /// and the game's own circles decide.
        /// </summary>
        internal static bool Clear(Ship a, Ship b)
        {
            try
            {
                Hull ha = Of(a), hb = Of(b);
                if (ha == null || hb == null) return false;
                double now = StarSystem.fEpoch, last, dt = frame;
                string pair = a.strRegID + "|" + b.strRegID;
                if (Seen.TryGetValue(pair, out last) && now - last < 5.0) dt = Math.Max(dt, now - last);
                if (Seen.Count > 200) Seen.Clear();
                Seen[pair] = now;
                dt = Math.Max(dt, 0.02);
                double dx = (b.objSS.vPosx - a.objSS.vPosx) * Plugin.MetresPerAU, dy = (b.objSS.vPosy - a.objSS.vPosy) * Plugin.MetresPerAU;
                double vx = (b.objSS.vVelX - a.objSS.vVelX) * Plugin.MetresPerAU, vy = (b.objSS.vVelY - a.objSS.vVelY) * Plugin.MetresPerAU;
                double travelled = Math.Sqrt(vx * vx + vy * vy) * dt, stride = 0.4 * 3.0 * Math.Min(ha.perCell, hb.perCell);
                int steps = (int)Math.Ceiling(travelled / stride);
                if (steps > 120) return false;
                for (int i = 0; i <= steps; i++)
                {
                    double back = steps == 0 ? 0.0 : dt * i / steps, x = dx - vx * back, y = dy - vy * back;     // where they stood that long ago
                    Vector2 cell;
                    int ox, oy;
                    if (ha.Reaches(a, hb, b, x, y, out cell, out ox, out oy)) { TouchA = a; TouchB = b; TileA = ha.Tile(cell); TileB = new Vector2(ox, oy); TouchFrame = Time.frameCount; return false; }
                    if (hb.Reaches(b, ha, a, -x, -y, out cell, out ox, out oy)) { TouchA = a; TouchB = b; TileB = hb.Tile(cell); TileA = new Vector2(ox, oy); TouchFrame = Time.frameCount; return false; }
                }
                return true;
            }
            catch (Exception e) { Plugin.Once("Comparing two hulls failed", e); return false; }
        }

        private static float Grid(Ship s)
        {
            float g = s.nGridRotation % 360;
            if (g > 180f) g -= 360f;
            if (g < -180f) g += 360f;
            return g * Mathf.Deg2Rad;
        }

        /// <summary>Does any tile of this hull lie on, or within the margin of, a tile of the other? (tx, ty): from this ship's centre to the other's, in metres.</summary>
        private bool Reaches(Ship me, Hull other, Ship them, double tx, double ty, out Vector2 cell, out int hitX, out int hitY)
        {
            cell = Vector2.zero; hitX = hitY = 0;
            float g = Grid(me), cg = Mathf.Cos(g), sg = Mathf.Sin(g), cf = Mathf.Cos(me.objSS.fRot), sf = Mathf.Sin(me.objSS.fRot);
            float g2 = Grid(them), cg2 = Mathf.Cos(g2), sg2 = Mathf.Sin(g2), cf2 = Mathf.Cos(them.objSS.fRot), sf2 = Mathf.Sin(them.objSS.fRot);
            foreach (Vector2 c in cells)
            {
                // This tile, out to the world: scale to metres, the grid's turn, then the heading.
                float x = c.x * perCell, y = c.y * perCell;
                float gx = x * cg + y * sg, gy = -x * sg + y * cg;
                double wx = gx * cf - gy * sf - tx, wy = gx * sf + gy * cf - ty;
                // And back into the other ship's tiles: undo its heading, its grid's turn and its scale.
                double hx = wx * cf2 + wy * sf2, hy = -wx * sf2 + wy * cf2;
                double lx = (hx * cg2 - hy * sg2) / other.perCell, ly = (hx * sg2 + hy * cg2) / other.perCell;
                int ox = (int)Math.Round((lx + other.cx - 1.0) / 3.0), oy = (int)Math.Round((ly + other.cy - 1.0) / 3.0);
                if (other.near.Contains(Key(ox, oy))) { cell = c; hitX = ox; hitY = oy; return true; }
            }
            return false;
        }
    }

    /// <summary>
    /// The nav display draws a contact's real hull only when the contact is well known (signature above 80) and the view
    /// is zoomed in to 2.5 km or less. An unidentified derelict is a marker at any zoom. Here, anything inside your
    /// proximity alarm's range is given to the nav station as fully identified, the same way the game itself reveals a
    /// ship, and the hull outline the display would have built for a known ship is added to its marker.
    /// </summary>
    internal static class Near
    {
        private static float looked;
        private static readonly System.Reflection.FieldInfo Panel = AccessTools.Field(typeof(GUIOrbitDraw), "goOrbitPanel");

        internal static void Tick()
        {
            if (Time.unscaledTime - looked < 0.5f) return;
            looked = Time.unscaledTime;
            GUIOrbitDraw nav = GUIOrbitDraw.Instance;
            Ship me = Plugin.Mine();
            if (nav == null || me == null || me.aProxCurrent == null || me.aProxCurrent.Count == 0 || nav.ShipPropMap == null) return;
            foreach (string reg in new List<string>(me.aProxCurrent))
            {
                try
                {
                    Ship them = CrewSim.system.GetShipByRegID(reg);
                    if (them == null || them == me || them.bDestroyed || them.objSS == null) continue;
                    Ostranauts.ShipGUIs.Utilities.ShipInfo info = Ostranauts.ShipGUIs.Utilities.ShipInfo.GetShipInfo(reg, nav.ShipPropMap);
                    if (info == null || !info.Known || info.shipSignature <= 80)
                    {
                        int mark = info != null ? info.mark : 0;
                        info = new Ostranauts.ShipGUIs.Utilities.ShipInfo(them, true) { mark = mark };
                        Ostranauts.ShipGUIs.Utilities.ShipInfo.SetShipInfo(info, nav.ShipPropMap, true);
                        if (Plugin.Report.Value) Plugin.Log.LogInfo(reg + " is inside proximity alarm range: identified on the nav display.");
                    }
                    Ostranauts.ShipGUIs.Utilities.ShipDraw draw = nav.FindShipDraw(reg);
                    if (draw == null || draw.lineBody == null || draw.ship != them) continue;      // a marker can outlast its ship, when the game loads that afresh
                    draw.DoNotRotate = them.IsStation();
                    if (draw.lineBodySilhouette != null) continue;
                    if (draw.lineBodySymbol == null) draw.lineBodySymbol = draw.lineBody;
                    Hull.Plan(them);
                    if (draw.silhouetteDrawPoints == null || draw.silhouetteDrawPoints.Count == 0)
                        draw.silhouetteDrawPoints = Ostranauts.ShipGUIs.NavStation.NavIcon.GetSilhouette(them, draw.fRadiusM);
                    GameObject panel = Panel != null ? Panel.GetValue(nav) as GameObject : null;
                    if (panel == null || draw.silhouetteDrawPoints == null || draw.silhouetteDrawPoints.Count < 2) continue;
                    draw.lineBodySilhouette = new Vectrosity.VectorLine(reg + "_sil", draw.silhouetteDrawPoints, draw.lineBody.lineWidth, Vectrosity.LineType.Continuous, Vectrosity.Joins.Weld);
                    draw.lineBodySilhouette.color = draw.lineBody.color;
                    draw.lineBodySilhouette.SetCanvas(panel, false);
                    draw.lineBodySilhouette.active = false;
                }
                catch (Exception e) { Plugin.Once("Identifying a nearby ship on the nav display failed", e); }
            }
        }
    }

    /// <summary>
    /// What a collision does to the two hulls, once the game has dealt with their speeds.
    ///
    /// The point of contact is known from the hull test. The speed that matters is how fast the two parts that met
    /// were closing, which counts each ship's turning as well as its travel. Each ship is then hit by the game's own
    /// damage rays, started just outside its hull at the point of contact and driven inward along the line of the hit.
    /// A ray spends its strength on whatever it passes through and stops when it has none left, so a hard hit goes
    /// deep and a light one stops at the plating. People in the way are hurt by it. A hit away from the centre also
    /// sets the ship turning.
    /// </summary>
    internal static class Crush
    {
        private static float told = -100f;

        internal static void Apply(Before s)
        {
            if (!Plugin.Crumple.Value && !Plugin.Spin.Value) return;
            if (Hull.TouchFrame != Time.frameCount || s.Me == null || s.Them == null || s.Me.objSS == null || s.Them.objSS == null) return;
            Vector2 tileMe, tileThem;
            if (Hull.TouchA == s.Me && Hull.TouchB == s.Them) { tileMe = Hull.TileA; tileThem = Hull.TileB; }
            else if (Hull.TouchA == s.Them && Hull.TouchB == s.Me) { tileMe = Hull.TileB; tileThem = Hull.TileA; }
            else return;
            double mx, my, tx, ty;
            if (!Hull.Offset(s.Me, tileMe, out mx, out my) || !Hull.Offset(s.Them, tileThem, out tx, out ty) || s.MineWas.Count == 0) return;
            double[] was = s.MineWas[0];
            double k = Plugin.MetresPerAU;
            // How fast the two parts that met were closing, before the bounce: each ship's travel plus its turning at that point.
            double vmx = was[2] * k - s.Me.objSS.fW * my, vmy = was[3] * k + s.Me.objSS.fW * mx;
            double vtx = s.TheirVx * k - s.Them.objSS.fW * ty, vty = s.TheirVy * k + s.Them.objSS.fW * tx;
            double rx = vtx - vmx, ry = vty - vmy;                               // the other ship's part, as seen from yours
            double ux = was[0] - s.Them.objSS.vPosx, uy = was[1] - s.Them.objSS.vPosy, len = Math.Sqrt(ux * ux + uy * uy);
            if (len <= 0.0) return;
            double closing = (rx * ux + ry * uy) / len;                          // along the line between the ships; positive is closing
            double speed = Math.Sqrt(rx * rx + ry * ry);
            if (closing < 0.5 || s.MassMine <= 0.0 || s.MassTheirs <= 0.0) return;

            if (Plugin.Spin.Value)
            {
                // The push your ship took, applied at the point of contact, about a ship taken as an even bar as long as its collision circle is wide.
                double jx = (s.Me.objSS.vVelX - was[2]) * k, jy = (s.Me.objSS.vVelY - was[3]) * k, span = 2.0 * s.Me.objSS.Size;
                double turn = (mx * jy - my * jx) / (span * span / 12.0);
                if (!double.IsNaN(turn) && Math.Abs(turn) > 0.0005) s.Me.objSS.fW += (float)Math.Max(-1.0, Math.Min(1.0, turn));
            }
            float mine = 0f, theirs = 0f;
            if (Plugin.Crumple.Value)
            {
                mine = Strike(s.Me, tileMe, Hull.Inward(s.Me, rx, ry), closing, s.MassTheirs / (s.MassMine + s.MassTheirs));
                theirs = Strike(s.Them, tileThem, Hull.Inward(s.Them, -rx, -ry), closing, s.MassMine / (s.MassMine + s.MassTheirs));
            }
            if (Time.unscaledTime - told > 2f)
            {
                told = Time.unscaledTime;
                Plugin.Say("Collision with " + s.Them.strRegID + ": hulls met at " + closing.ToString("0.0") + " m/s" + (speed > closing * 1.2 ? " (" + speed.ToString("0.0") + " m/s glancing)" : "") + ".");
                if (Plugin.Report.Value) Plugin.Log.LogInfo("Crumple: your hull struck at tile " + tileMe + " with strength " + mine.ToString("0") + "; theirs at " + tileThem + " with " + theirs.ToString("0") + ".");
            }
        }

        /// <summary>Drive damage into one ship from the point of contact. Returns the strength used, 0 if the ship could not be struck there.</summary>
        private static float Strike(Ship ship, Vector2 tile, Vector2 along, double closing, double share)
        {
            if (ship == null || ship.LoadState < Ship.Loaded.Edit || ship.DamageSystem == null || ship.FloorPlan == null) return 0f;
            JsonAttackMode mode = DataHandler.GetAttackMode("AModeCollision");
            if (mode == null) return 0f;
            // Strength grows with the square of the speed, and with how much of the pair's mass is on the other side.
            double felt = closing * Math.Sqrt(2.0 * share);
            // The game's collision ray does damage of about half its strength; a wall or a floor takes 15. So at scale 1,
            // equal masses: 5 m/s is a third of a wall, 10 m/s holes one, 20 m/s takes five, 70 m/s takes sixty-odd.
            float strength = (float)(felt * felt * 0.4) * Plugin.CrumpleScale.Value;
            if (strength < 1f) return 0f;
            Vector2 shift;
            if (!Where(ship, out shift)) return 0f;
            if (along.sqrMagnitude < 0.0001f) return 0f;
            along.Normalize();
            Vector2 across = new Vector2(-along.y, along.x);
            int rays = Mathf.Clamp(Mathf.CeilToInt(strength / 150f), 1, 16);
            float each = strength / rays, reach = 4f + strength / 40f;
            for (int i = 0; i < rays; i++)
            {
                // Side by side across the point of contact, each starting two tiles outside the hull.
                float side = (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 0.8f;
                Vector2 at = tile + shift + across * side - along * 2f;
                ship.DamageSystem.DamageRay(new Vector3(at.x, at.y, 0f), new Vector3(along.x, along.y, 0f), reach, each, mode, null, false);
            }
            return strength;
        }

        private static readonly Dictionary<string, Vector2> Shifts = new Dictionary<string, Vector2>();
        private static readonly Dictionary<string, float> ShiftAt = new Dictionary<string, float>();

        /// <summary>
        /// From a ship's floor plan to where its parts stand in the world now. The plan is in the positions the ship was
        /// loaded with, and the ship may have been moved since, so the shift is found by matching: for a sample of the
        /// floors and walls standing now, every shift that would put one on a plan tile gets a vote, and the winner must
        /// carry at least half the sample.
        /// </summary>
        private static bool Where(Ship ship, out Vector2 shift)
        {
            shift = Vector2.zero;
            float when;
            if (Shifts.TryGetValue(ship.strRegID, out shift) && ShiftAt.TryGetValue(ship.strRegID, out when) && Time.unscaledTime - when < 20f) return true;
            List<Vector2> standing = new List<Vector2>();
            foreach (CondOwner co in ship.GetCOs(null, false, false, true))
            {
                if (co == null || co.tf == null || co.ship != ship || co.strCODef == null || !co.HasCond("IsInstalled")) continue;
                string n = co.strCODef;
                if (n.Contains("Placeholder") || !(n.Contains("Floor") || (n.Contains("Wall") && !n.Contains("LitWall")))) continue;
                standing.Add(new Vector2(Mathf.Round(co.tf.position.x), Mathf.Round(co.tf.position.y)));
                if (standing.Count >= 400) break;
            }
            if (standing.Count < 6) return false;
            Dictionary<long, int> votes = new Dictionary<long, int>();
            int step = Math.Max(1, standing.Count / 40), sample = 0, best = 0;
            long winner = 0;
            for (int i = 0; i < standing.Count; i += step)
            {
                sample++;
                HashSet<long> mine = new HashSet<long>();
                foreach (Vector2 t in ship.FloorPlan)
                {
                    long key = ((long)Mathf.RoundToInt(standing[i].x - t.x) << 32) ^ (uint)Mathf.RoundToInt(standing[i].y - t.y);
                    if (!mine.Add(key)) continue;
                    int n;
                    votes.TryGetValue(key, out n);
                    votes[key] = ++n;
                    if (n > best) { best = n; winner = key; }
                }
            }
            if (best * 2 < sample) return false;
            shift = new Vector2((int)(winner >> 32), (int)(uint)(winner & 0xFFFFFFFF));
            Shifts[ship.strRegID] = shift;
            ShiftAt[ship.strRegID] = Time.unscaledTime;
            return true;
        }
    }

    /// <summary>A way out of a fling that has already happened: take up the velocity of the nearest station.</summary>
    internal static class Rescue
    {
        internal static void Match()
        {
            Ship me = Plugin.Mine();
            if (me == null || me.objSS == null || CrewSim.system.dictShips == null) return;
            if (me.IsStation()) { Plugin.Say("Fender: you are aboard a station. Nothing to match."); return; }
            Ship near = null;
            double best = double.MaxValue;
            foreach (Ship s in CrewSim.system.dictShips.Values)
            {
                if (s == null || s == me || s.bDestroyed || s.objSS == null || !s.IsStation()) continue;
                double range = me.objSS.GetRangeTo(s.objSS);
                if (range < best) { best = range; near = s; }
            }
            if (near == null) { Plugin.Say("Fender: no station found to match."); return; }
            double rx = me.objSS.vVelX - near.objSS.vVelX, ry = me.objSS.vVelY - near.objSS.vVelY;
            double was = Math.Sqrt(rx * rx + ry * ry) * Plugin.MetresPerAU;
            List<Ship> group = new List<Ship> { me };
            foreach (Ship d in me.GetAllDockedShips()) if (d != null && !d.bDestroyed && d.objSS != null && !d.IsStation()) group.Add(d);
            foreach (Ship g in group) { g.objSS.vVelX = near.objSS.vVelX; g.objSS.vVelY = near.objSS.vVelY; }
            Plugin.Say("Fender: velocity matched to " + near.strRegID + " (" + (best * 149597872.0).ToString("0") + " km away). You were moving at " + was.ToString("0") + " m/s relative to it.");
        }
    }
}
