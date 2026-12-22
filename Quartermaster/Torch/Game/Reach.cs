using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Ostranauts.Pathing;
using Quartermaster.Model;
using UnityEngine;

namespace Quartermaster
{
    /// <summary>
    /// Stock fault fix (setting OtherSides under Mining). Before any walk to a job, the game picks one place to stand
    /// (Pathfinder.GetClosestWalkableDestination): it walks out from the target to the tiles in reach, takes the one
    /// nearest the crew member in a straight line, and tries only that one. On the way out it passes over any tile in a
    /// room other than the crew member's own that has no door (RoomIsReachable), unless both rooms are open to space.
    /// An asteroid has no doors, so for anyone inside a ship no place by a rock face is found at all, and a place that
    /// is found may still be one they cannot walk to; either way the job goes red, "Cannot reach Dark Regolith".
    /// Here, for a mineable target, when the game's own pick cannot be walked to, the other places in reach by the
    /// game's own rule (cost, walls, fixtures, other crew's spots, line of sight) are tried with the game's own path
    /// search, nearest walk first, and the nearest that can be walked to goes first on the game's list. A pick the game
    /// can walk to is left alone. The game's checks for the job and the walk itself both go through the hooked routine,
    /// so they agree.
    /// </summary>
    [HarmonyPatch]
    internal static class MiningReach
    {
        private static readonly Type Request = AccessTools.Inner(typeof(Pathfinder), "PathRequest");
        private static readonly FieldInfo OriginF = Request != null ? AccessTools.Field(Request, "Origin") : null;
        private static readonly FieldInfo DestinationF = Request != null ? AccessTools.Field(Request, "Destination") : null;
        private static readonly FieldInfo CandidatesF = Request != null ? AccessTools.Field(Request, "Candidates") : null;
        private static readonly FieldInfo Provider = AccessTools.Field(typeof(Pathfinder), "_pathSearchProvider");
        private static readonly Dictionary<string, bool> Said = new Dictionary<string, bool>();
        private const int MostSaid = 40;
        private static bool fitted;

        private static MethodBase TargetMethod() { return AccessTools.Method(typeof(Pathfinder), "PreparePathRequest"); }

        private static bool Prepare()
        {
            bool found = TargetMethod() != null && OriginF != null && DestinationF != null && CandidatesF != null && Provider != null;
            if (!found) Plugin.Log.LogWarning("Pathfinder.PreparePathRequest unavailable: a rock face is worked only from where the game's own pick of a place to stand is.");
            else if (!fitted)
            {
                fitted = true;
                Plugin.Log.LogInfo("Mining: where the game's own pick of a place to stand by a rock face cannot be walked to (from inside a ship it finds none), the crew member works it from another side they can walk to, nearest first.");
            }
            return found;
        }

        private static void Postfix(Pathfinder __instance, bool bAllowAirlocks, object __result)
        {
            if (__result == null || !Plugin.MiningSides.Value) return;
            try { Choose(__instance, bAllowAirlocks, __result); }
            catch (Exception e) { Plugin.Once("Finding another side of a rock face to work from failed", e); }
        }

        private static void Choose(Pathfinder pf, bool airlocks, object request)
        {
            CondOwner target = pf.coDest, us = pf.coUs;
            if (target == null || us == null || us.ship == null || target.tf == null || !target.HasCond("IsMineable")) return;
            Tile origin = OriginF.GetValue(request) as Tile, dest = DestinationF.GetValue(request) as Tile;
            List<Tile> picks = CandidatesF.GetValue(request) as List<Tile>;
            if (origin == null || dest == null || picks == null) return;
            Tile first = picks.Count > 0 ? picks[0] : null;
            if (first == origin) return;   // in reach where they stand
            IPathSearchProvider search = Provider.GetValue(pf) as IPathSearchProvider;
            if (search == null) return;
            bool none = first == null || first == dest;
            if (!none && Vector2.Distance(first.tf.position, origin.tf.position) <= pf.fRangeGoal) return;   // the game counts it in reach from where they stand
            if (!none && Walk(search, us, first, airlocks, origin) < float.MaxValue) return;   // the game's own pick can be walked to
            HashSet<Tile> taken = Taken(us);
            List<Tile> sides = Sides.InReach(dest, pf.fRangeGoal, Around, t => t.IsWall || t.IsForbidden(us), t => StandOn(t, us, target, taken, airlocks));
            if (!none) sides.Remove(first);
            Vector2 from = origin.tf.position;
            float length;
            Tile best = Sides.Nearest(sides, t => Vector2.Distance(from, t.tf.position), t => Walk(search, us, t, airlocks, origin), out length);
            if (best == null) return;
            picks.Insert(0, best);
            Note(us, target, none ? null : first, best, length);
        }

        /// <summary>The length of the game's own path search from <paramref name="from"/>; float.MaxValue if there is none.</summary>
        private static float Walk(IPathSearchProvider search, CondOwner us, Tile to, bool airlocks, Tile from)
        {
            if (to == null) return float.MaxValue;
            if (to == from) return 0f;
            if (!to.IsWalkable(us, new PathResult(airlocks))) return float.MaxValue;
            PathResult way = search.GetPath(to, airlocks, from);
            return way != null && way.HasPath ? way.PathLength : float.MaxValue;
        }

        /// <summary>The game's neighbours of a tile: four straight, then four diagonal; none where there is no tile.</summary>
        private static Tile[] Around(Tile t)
        {
            Tile[] a = new Tile[8];
            TileUtils.GetSurroundingTiles(ref a, t);
            for (int i = 0; i < 8; i++) if (a[i] == null || a[i].coProps == null) a[i] = null;
            return a;
        }

        /// <summary>The game's test of a place to stand and work from, and that it can be walked on now.</summary>
        private static bool StandOn(Tile t, CondOwner us, CondOwner target, HashSet<Tile> taken, bool airlocks)
        {
            if (t.IsWall || t.IsFixture || t.IsBurningHazard(us) || taken.Contains(t)) return false;
            if (!t.IsWalkable(us, new PathResult(airlocks))) return false;
            if (target.ship == null) return true;
            Vector3 at = t.coProps.tf.position, them = target.tf.position;
            bool inLine = them.x == at.x || them.y == at.y;
            return Visibility.IsCondOwnerLOSVisibleBlocks(target, at, !inLine, false);
        }

        /// <summary>Where other people are and are going, which the game keeps free when it picks a place to stand.</summary>
        private static HashSet<Tile> Taken(CondOwner us)
        {
            HashSet<Tile> taken = new HashSet<Tile>();
            if (CrewSim.pathfinders == null) return taken;
            foreach (Pathfinder p in CrewSim.pathfinders)
            {
                if (p == null || p.coUs == null || p.coUs == us || p.coUs.ship == null || p.coUs.ship.LoadState < Ship.Loaded.Edit) continue;
                if (p.tilCurrent != null) taken.Add(p.tilCurrent);
                if (p.tilDest != null) taken.Add(p.tilDest);
            }
            return taken;
        }

        private static void Note(CondOwner us, CondOwner target, Tile first, Tile best, float length)
        {
            if (Said.Count > MostSaid) return;
            string key = target.strID ?? "";
            if (Said.ContainsKey(key)) return;
            Said[key] = true;
            Vector3 at = target.tf.position, side = best.tf.position;
            string why = first == null ? "the game found no place to stand (from inside a ship it finds none by a doorless asteroid)"
                : "the game's own pick, at " + first.tf.position.x.ToString("0") + "," + first.tf.position.y.ToString("0") + ", cannot be walked to";
            Plugin.Log.LogInfo("Mining: " + us.strName + " can work " + target.FriendlyName + " at " + at.x.ToString("0") + "," + at.y.ToString("0")
                + " from " + side.x.ToString("0") + "," + side.y.ToString("0") + ", a walk of " + length.ToString("0") + " tiles; " + why
                + (Said.Count > MostSaid ? ". Further cases are not logged." : "."));
        }
    }
}
