using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace AdAspera
{
    /// <summary>
    /// What a cooler's outside radiator sees, and the way in for a mod whose radiators stand apart from their coolers
    /// (Torchship). This class and TankJackets are Ad Aspera's public entry points: the members marked public keep their meaning, and
    /// everything else in the mod may change.
    ///
    /// Such a mod sets Detached, and Others and Rows if it has anything to give them, once, at load. A cooler is a thing
    /// with the game's own Heater part working on two points, as the stock cooler has; Detached only says where its heat
    /// goes. Each is called on the game's main thread, at most once a second for a cooler (more often in a time skip).
    /// With none of them set nothing here does anything but the clearance check.
    /// </summary>
    public static class Radiators
    {
        /// <summary>A radiator's outer row: the centres of its tiles in the world, in order along the hull, and which way it faces (one of the four deck directions).</summary>
        public sealed class Place
        {
            public readonly Vector2[] Tiles;
            public readonly Vector2 Facing;
            internal int Key = int.MinValue;        // the layout the view was worked out for
            internal double Open = 1.0;

            public Place(Vector2[] tiles, Vector2 facing) { Tiles = tiles; Facing = facing; }

            internal Vector2 Middle { get { return (Tiles[0] + Tiles[Tiles.Length - 1]) * 0.5f; } }
        }

        /// <summary>Where a cooler with no radiator of its own sends its heat.</summary>
        public sealed class HotSide
        {
            /// <summary>The cold plate's rating in watts at one atmosphere, in place of Ad Aspera's PlateCapacity.</summary>
            public double Plate;
            /// <summary>The radiator, or null for none. Keep one Place for as long as the radiator stands: its view is remembered on it.</summary>
            public Place Radiator;
            /// <summary>The radiator's area as the stock cooler's StatHeatArea gives it (2 for the stock five triangles; Ad Aspera's RadiatorArea multiplies it), less whatever damage has taken.</summary>
            public double Area;
            /// <summary>The hottest the radiator can run, in kelvin, in place of Ad Aspera's RadiatorMaxTemp.</summary>
            public double Limit;
            /// <summary>What to say when there is nowhere for the heat to go: no radiator and nothing to boil.</summary>
            public string Missing;
            /// <summary>
            /// Something that boils on the same link, or null. Asked to take this many joules, it uses up what that needs and
            /// answers with the joules it took. It is only asked for what the radiator cannot shed.
            /// </summary>
            public Func<double, double> Boil;
            /// <summary>True to boil away all the heat, leave the radiator alone and run the plate at twice its rating.</summary>
            public bool Dump;
            /// <summary>
            /// The other coolers on the same radiator, or null. Each cooler is asked in its own second, so what the others put on
            /// the radiator is what each wanted in its own last step; one that did nothing then puts nothing on it.
            /// </summary>
            public IList<CondOwner> Sharing;
        }

        /// <summary>One line on the item info panel.</summary>
        public sealed class Row
        {
            public string Label, Help;
            public Func<string> Value;
        }

        /// <summary>What a cooler is doing: watts out of the room, electricity, watts boiled away, watts it puts on its radiator, and its radiator's temperature (0 when it is not in use).</summary>
        public struct Work
        {
            public double Cooling, Electric, Boiling, Shed, HotTemp;
            public bool AtLimit;
        }

        /// <summary>For a cooler whose radiator stands apart: where its heat goes. Null for any other thing, which keeps the stock arrangement.</summary>
        public static Func<CondOwner, HotSide> Detached;
        /// <summary>The radiators on this ship that are not part of a cooler. They block each other's view and other radiators'.</summary>
        public static Func<Ship, IEnumerable<Place>> Others;
        /// <summary>More lines for the item info panel, or null.</summary>
        public static Func<CondOwner, IEnumerable<Row>> Rows;

        /// <summary>
        /// The condition names that mark the things Parts(ship) is about, fitted or loose. Another mod adds the marks of its
        /// own, before any ship loads, and can then keep a list of them instead of searching the whole ship.
        /// </summary>
        public static readonly HashSet<string> Watched = new HashSet<string>(StringComparer.Ordinal) { "IsCooler" };

        private sealed class Known
        {
            internal int Layout, Parts;
            // This ship's own radiators, not its docked ships': the tiles under their outer rows, and what they were found under.
            internal HashSet<long> Cells;
            internal int CellsParts;
            internal Vector2 CellsAt;
            internal bool CellsLoaded;
        }

        private static readonly ConditionalWeakTable<Ship, Known> Ships = new ConditionalWeakTable<Ship, Known>();
        private static readonly ConditionalWeakTable<CondOwner, Place> Own = new ConditionalWeakTable<CondOwner, Place>();

        /// <summary>
        /// A number that changes whenever something is fitted to or taken off this ship, breaks or is switched, its rooms are
        /// rebuilt, its plan is turned, or it docks or undocks. A door that opens or shuts leaves it alone.
        /// </summary>
        public static int Layout(Ship ship) { return ship == null ? 0 : Ships.GetOrCreateValue(ship).Layout; }

        /// <summary>
        /// The same for the Watched things alone, so it stays put when a wall, a lamp or a pump changes. It also changes when
        /// a loose one is put down in the ship or picked up. A mark put on or taken off where a thing stands is not seen.
        /// </summary>
        public static int Parts(Ship ship) { return ship == null ? 0 : Ships.GetOrCreateValue(ship).Parts; }

        internal static void Changed(Ship ship) { Changed(ship, true); }

        internal static void Changed(Ship ship, bool parts)
        {
            Known known;
            if (ship == null || !Ships.TryGetValue(ship, out known)) return;        // nobody has asked about it yet
            unchecked { known.Layout++; if (parts) known.Parts++; }
        }

        /// <summary>A Watched thing, fitted or loose, has come to stand in the ship, or a loose one has been picked up.</summary>
        internal static void Moved(Ship ship, CondOwner co)
        {
            Known known;
            if (ship == null || co == null || !Ships.TryGetValue(ship, out known) || !IsWatched(co)) return;
            unchecked { known.Parts++; if (co.HasCond("IsInstalled")) known.Layout++; }
        }

        internal static bool IsWatched(CondOwner co)
        {
            foreach (string mark in Watched) if (co.HasCond(mark)) return true;
            return false;
        }

        /// <summary>What a cooler did in its last step. False if it has not run.</summary>
        public static bool Read(CondOwner cooler, out Work work)
        {
            work = new Work();
            CoolerPatch.Reading r;
            if (cooler == null || !CoolerPatch.Readings.TryGetValue(cooler, out r) || r.IsHeater) return false;
            work.Cooling = r.Cooling; work.Electric = r.Electric; work.Boiling = r.Boiled; work.Shed = r.Shed; work.HotTemp = r.HotTemp; work.AtLimit = r.AtLimit;
            return true;
        }

        /// <summary>The share of its view of space a radiator keeps, 0.5 to 1. Always 1 with the check switched off or on the ground.</summary>
        public static double View(Ship ship, Place place)
        {
            if (!Plugin.RadiatorClearance.Value || ship == null || place == null) return 1.0;
            Refresh(ship, place);
            if (place.Open >= 1.0) return 1.0;
            // Landed, Ad Aspera takes a radiator to be on the upper hull, facing the open sky (see the sunlight on it), and
            // the deck plan says nothing about what stands above it.
            double up;
            string ground;
            return Sun.Grounded(ship, out up, out ground) ? 1.0 : place.Open;
        }

        /// <summary>The outer row of a radiator that is part of its cooler: the row of the cooler's own tiles its hot side is on.</summary>
        internal static Place Of(CondOwner co, Vector2 cold, Vector2 hot)
        {
            Vector2 facing = Mathf.Abs(hot.x - cold.x) > Mathf.Abs(hot.y - cold.y) ? new Vector2(Mathf.Sign(hot.x - cold.x), 0f) : new Vector2(0f, Mathf.Sign(hot.y - cold.y));
            Item item = co.Item;
            int wide = item == null ? 1 : Math.Max(1, facing.x != 0f ? item.nHeightInTiles : item.nWidthInTiles);
            Vector2 along = Along(facing), first = hot - along * ((wide - 1) * 0.5f);
            Place place;
            if (Own.TryGetValue(co, out place) && place.Tiles.Length == wide && place.Facing == facing && (place.Tiles[0] - first).sqrMagnitude < 0.01f) return place;
            Vector2[] tiles = new Vector2[wide];
            for (int i = 0; i < wide; i++) tiles[i] = first + along * i;
            place = new Place(tiles, facing);
            Own.Remove(co);
            Own.Add(co, place);
            return place;
        }

        private static Vector2 Along(Vector2 facing) { return new Vector2(Mathf.Abs(facing.y), Mathf.Abs(facing.x)); }

        private static long Cell(float x, float y) { return ((long)Mathf.RoundToInt(x) << 32) ^ (uint)Mathf.RoundToInt(y); }

        /// <summary>Works the view out again if this ship, or one docked to it, has changed since it was last worked out.</summary>
        private static void Refresh(Ship ship, Place place)
        {
            IReadOnlyList<Ship> docked = ship.GetAllDockedShips();
            Known known = Ships.GetOrCreateValue(ship);
            int key;
            unchecked
            {
                key = known.Layout * 31 + 17;
                if (docked != null)
                    for (int i = 0; i < docked.Count; i++)
                        if (docked[i] != null)
                            key = ((key * 31 + Layout(docked[i])) * 31 + Mathf.RoundToInt(docked[i].vShipPos.x)) * 31 + Mathf.RoundToInt(docked[i].vShipPos.y);
            }
            if (place.Key == key) return;
            place.Key = key;
            List<HashSet<long>> radiators = new List<HashSet<long>> { Cells(ship) };
            if (docked != null) for (int i = 0; i < docked.Count; i++) if (docked[i] != null) radiators.Add(Cells(docked[i]));
            Vector2 outward = place.Facing, along = Along(outward), first = place.Tiles[0];
            place.Open = Clearance.View(Clearance.Blocked(place.Tiles.Length, (side, away) =>
            {
                Vector2 at = first + along * side + outward * away;
                Tile tile = ship.GetTileAtWorldCoords1(at.x, at.y, true);
                if (tile != null && tile.IsShipTileOrSub) return true;
                long cell = Cell(at.x, at.y);
                foreach (HashSet<long> cells in radiators) if (cells.Contains(cell)) return true;
                return false;
            }));
        }

        /// <summary>
        /// The tiles under this ship's own radiators. Finding them searches the whole ship, and a station has tens of
        /// thousands of parts, so it is only done again when one of the ship's own Watched parts has changed or it has moved.
        /// </summary>
        private static HashSet<long> Cells(Ship ship)
        {
            Known known = Ships.GetOrCreateValue(ship);
            bool loaded = ship.LoadState >= Ship.Loaded.Full;       // the other mod may have nothing to say about a ship before that
            if (known.Cells != null && known.CellsParts == known.Parts && known.CellsAt == ship.vShipPos && known.CellsLoaded == loaded) return known.Cells;
            known.Cells = new HashSet<long>();
            known.CellsParts = known.Parts; known.CellsAt = ship.vShipPos; known.CellsLoaded = loaded;
            Gather(ship, known.Cells);
            return known.Cells;
        }

        private static CondTrigger _coolers;

        private static void Gather(Ship ship, HashSet<long> cells)
        {
            if (_coolers == null) _coolers = new CondTrigger("TIsAdAsperaCooler", new[] { "IsCooler", "IsInstalled" }, new string[0], new string[0], new string[0]);
            foreach (CondOwner co in ship.GetICOs1(_coolers, false, false, false))
            {
                if (co == null || co.Item == null || Detached != null && Detached(co) != null) continue;
                // A cooler's radiator is the row it holds furthest from the room: its top row before it is turned.
                bool turned = Mathf.Abs(co.tf.up.x) > 0.5f;
                int deep = turned ? co.Item.nWidthInTiles : co.Item.nHeightInTiles;
                if (deep < 2) continue;
                Vector2 middle = co.tf.position, up = co.tf.up;
                foreach (Vector2 t in Of(co, middle, middle + up * ((deep - 1) * 0.5f)).Tiles) cells.Add(Cell(t.x, t.y));
            }
            IEnumerable<Place> others = Others == null ? null : Others(ship);
            if (others == null) return;
            foreach (Place p in others)
                foreach (Vector2 t in p.Tiles) cells.Add(Cell(t.x, t.y));
        }
    }

    /// <summary>Something fitted or taken off can open or block a radiator's view.</summary>
    [HarmonyPatch(typeof(Ship), "UpdateTiles")]
    internal static class LayoutChangedPatch
    {
        private static void Postfix(Ship __instance, CondOwner objICO)
        {
            if (objICO == null) return;
            if (!objICO.HasCond("IsInstalled")) { Radiators.Moved(__instance, objICO); return; }
            // A door opening, shutting or losing power is swapped for another form of itself, on the same tiles: hull before
            // and after, and never a run for coolant. Put in or taken out, it has the rooms rebuilt, which counts as a change.
            if (objICO.HasCond("IsModeSwitching") && objICO.HasCond("IsPortal")) return;
            Radiators.Changed(__instance, Radiators.IsWatched(objICO));
        }
    }

    /// <summary>
    /// The patch above comes before a new thing is on the ship's list; a list made in between would lack it. This comes after.
    /// </summary>
    [HarmonyPatch(typeof(Ship), "AddCO", new[] { typeof(CondOwner), typeof(bool), typeof(bool) })]
    internal static class PartAddedPatch
    {
        private static void Postfix(Ship __instance, CondOwner objICO) { Radiators.Moved(__instance, objICO); }
    }
}
