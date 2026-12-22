using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// What stage A's hoses do in the game.
    ///
    /// A hose is one item, its first end (A): the game places it, saves it, selects it and installs or uninstalls it as
    /// it does a splitter. Its path to the second end (B) is kept on that item as two conditions the game saves with
    /// any other (HoseParts.PathStat, OrderStat), relative to the item's rotation, so it turns and moves with the ship.
    /// From those, Torchship works out each time which tiles the hose takes up: no tile is ever marked, so lifting a
    /// hose frees every tile at once and nothing can be left blocked.
    ///
    /// Laying: in build mode with a hose part, each click on a tile adds the straight run from the last point to it;
    /// the first click places end A, a click on the last point again finishes, a click on an earlier tile takes the
    /// path back there. Finishing hands the game the item at end A, turned so its fitting faces the path, with the
    /// path on it; the game makes its placeholder and the crew install it as any part. The path rides from the
    /// placeholder to the fitted hose and between the fitted and damaged forms (a patch on CondOwner.ModeSwitch).
    ///
    /// While laid: other equipment is refused on its tiles (a patch on Item.CheckFit), except a bottle under an end;
    /// each end presents the bottle under the other end to the game's gas lookups (through Fittings.Answer, so pumps,
    /// thrusters, gauges, station fill and the refiller see it); two bottles on one hose share their gas once a second
    /// (Fittings.Tick). The path is drawn from the art's pieces as child quads of the item, so they go with it.
    /// </summary>
    internal static class Hoses
    {
        // ---------------------------------------------------------------- the hoses on a ship

        internal sealed class Hose
        {
            internal CondOwner Co;
            internal HoseLength Len;
            internal HoseColour Colour;
            internal List<int> Local;               // the steps, relative to the item's rotation
            internal double Order;
            internal bool Placeholder, Damaged;
            internal readonly List<Vector2> Points = new List<Vector2>();   // each tile's centre, end A first
            internal readonly List<int> Tiles = new List<int>();            // each tile's index on its ship
            internal bool Alive { get { return Co != null && !Co.bDestroyed && Co.ship != null && Co.tf != null; } }
            internal bool Working { get { return Alive && !Placeholder && !Damaged; } }
        }

        private sealed class OnShip
        {
            internal readonly List<Hose> All = new List<Hose>();
            internal HoseModel.Layout<Hose> Layout = new HoseModel.Layout<Hose>();
            internal double Where = double.NaN;     // where the hoses stood when the layout was made
        }

        private static readonly Dictionary<Ship, OnShip> index = new Dictionary<Ship, OnShip>();
        private static CondTrigger laidTest;
        private static int changes;

        /// <summary>A hose was laid, lifted, damaged or mended: look again.</summary>
        internal static void Changed() { index.Clear(); changes++; }

        /// <summary>Once a second (Fittings.Tick): look again.</summary>
        internal static void Forget() { index.Clear(); }

        private static bool On { get { return HoseParts.Made > 0; } }

        private static OnShip Of(Ship ship)
        {
            if (ship == null || !On) return null;
            OnShip on;
            if (index.TryGetValue(ship, out on))
            {
                foreach (Hose h in on.All) if (!h.Alive) { on = null; break; }
            }
            if (on == null)
            {
                on = new OnShip();
                if (laidTest == null) laidTest = new CondTrigger { strName = "TIsTsHoseLaid", aReqs = new[] { HoseParts.LaidMark }, aForbids = new string[0], bAND = true };
                List<CondOwner> cos = ship.GetICOs1(laidTest, false, false, false);
                if (cos != null) foreach (CondOwner co in cos) { Hose h = Read(co); if (h != null && h.Alive) on.All.Add(h); }
                index[ship] = on;
            }
            double where = Where(on.All);
            if (!(where == on.Where))
            {
                on.Layout = new HoseModel.Layout<Hose>();
                foreach (Hose h in on.All)
                {
                    Place(h, ship);
                    if (h.Tiles.Count >= 2 && !h.Tiles.Contains(-1)) on.Layout.Add(h, h.Tiles);
                }
                on.Where = where;
            }
            return on;
        }

        /// <summary>A number that changes when any hose moves or turns (a ship docking turns every item on it).</summary>
        private static double Where(List<Hose> all)
        {
            double w = 0.0;
            for (int i = 0; i < all.Count; i++)
            {
                Transform t = all[i].Co.tf;
                w += (i + 1) * (t.position.x * 31.0 + t.position.y * 17.0 + Math.Round(t.rotation.eulerAngles.z) * 7.0);
            }
            return w;
        }

        private static readonly HashSet<string> lost = new HashSet<string>();

        /// <summary>A laid hose, placeholder or fitted, as the index keeps it; null for anything else.</summary>
        private static Hose Read(CondOwner co)
        {
            if (co == null || co.bDestroyed) return null;
            bool ph = co.HasCond("IsPlaceholder");
            string name = ph ? co.strPlaceholderInstallFinish : co.strName;
            HoseLength len; HoseColour colour; string form;
            if (!HoseModel.Parse(name, out len, out colour, out form) || !HoseModel.Laid(form)) return null;
            List<int> local = HoseModel.Decode(co.GetCondAmount(HoseParts.PathStat));
            if (local == null || local.Count < len.Min || local.Count > len.Max)
            {
                // Never silent: say so once. A hose without a path takes up, presents and draws nothing; lifting it
                // gives the coil back.
                if (lost.Add(co.strID ?? name) && Plugin.Log != null)
                    Plugin.Log.LogWarning("Torchship: the hose " + co.strID + " (" + name + ") at " + co.tf.position + " has no path it can lie along. It joins nothing; uninstall it and lay it again.");
                return null;
            }
            return new Hose { Co = co, Len = len, Colour = colour, Local = local, Order = co.GetCondAmount(HoseParts.OrderStat), Placeholder = ph, Damaged = form == "Dmg" || co.HasCond("IsDamaged") };
        }

        /// <summary>Where each tile of a hose is now, from its item's position and rotation.</summary>
        private static void Place(Hose h, Ship ship)
        {
            h.Points.Clear(); h.Tiles.Clear();
            Vector3 p = h.Co.tf.position;
            List<int> world = HoseModel.Turn(h.Local, HoseModel.Quarter(h.Co.tf.rotation.eulerAngles.z));
            foreach (int[] o in HoseModel.Offsets(world))
            {
                Vector2 v = new Vector2(p.x + o[0], p.y + o[1]);
                h.Points.Add(v);
                h.Tiles.Add(ship.GetTileIndexAtWorldCoords1(v));
            }
        }

        internal static HoseModel.Role RoleAt(Ship ship, int tile)
        {
            OnShip on = Of(ship);
            return on == null || tile < 0 ? HoseModel.Role.None : on.Layout.RoleAt(tile);
        }

        // ---------------------------------------------------------------- what the ends present, and mixing

        /// <summary>The bottles standing under the far ends of working hoses that end on this tile.</summary>
        internal static void Present(Ship ship, int tile, ref List<CondOwner> found)
        {
            OnShip on = Of(ship);
            if (on == null || tile < 0 || on.Layout.Count == 0) return;
            foreach (Hose h in on.Layout.EndsAt(tile))
            {
                if (!h.Working) continue;
                int far = on.Layout.Far(h, tile);
                if (far < 0) continue;
                Vector2 at = far == h.Tiles[0] ? h.Points[0] : h.Points[h.Points.Count - 1];
                CondOwner v = Fittings.VesselAt(ship, at);
                if (v == null) continue;
                if (found == null) found = new List<CondOwner>();
                if (!found.Contains(v)) found.Add(v);
            }
        }

        /// <summary>A working hose ends on this tile.</summary>
        internal static bool Touches(Ship ship, int tile)
        {
            OnShip on = Of(ship);
            if (on == null || tile < 0) return false;
            foreach (Hose h in on.Layout.EndsAt(tile)) if (h.Working) return true;
            return false;
        }

        /// <summary>Once a second: two bottles on one working hose go part of the way to one pressure and mixture.</summary>
        internal static void Step(Ship ship)
        {
            OnShip on = Of(ship);
            if (on == null) return;
            foreach (Hose h in on.All)
            {
                if (!h.Working || h.Points.Count < 2) continue;
                double dt = Fittings.Elapsed(h.Co);
                CondOwner a = Fittings.VesselAt(ship, h.Points[0]), b = Fittings.VesselAt(ship, h.Points[h.Points.Count - 1]);
                if (a == null || b == null || a == b || !(dt > 0.0)) continue;
                Fittings.Mix(new List<CondOwner> { a, b }, FittingModel.Share(dt, FittingModel.MixTau));
            }
        }

        // ---------------------------------------------------------------- checking a path in the game

        /// <summary>What is on a tile of this ship, for HoseModel.Check.</summary>
        private static HoseModel.Spot SpotAt(Ship ship, Vector2 at, OnShip on)
        {
            HoseModel.Spot s = new HoseModel.Spot();
            Tile t = ship.GetTileAtWorldCoords1(at.x, at.y, false);
            if (t == null || t.coProps == null) return s;
            CondOwner props = t.coProps;
            s.Floor = props.HasCond("IsFloor");
            s.Wall = props.HasCond("IsWall");
            s.Portal = props.HasCond("IsPortal");
            s.Dock = props.HasCond("IsDockSys");
            s.Fixed = props.HasCond("IsFixture") || props.HasCond("IsObstruction");
            s.Head = props.HasCond(FittingParts.HeadTile);
            s.Vent = props.HasCond(FittingParts.VentTile);
            s.Vessel = Fittings.VesselAt(ship, at);
            s.Room = ship.GetRoomAtWorldCoords1(at, false);
            HoseModel.Role r = on != null ? on.Layout.RoleAt(ship.GetTileIndexAtWorldCoords1(at)) : HoseModel.Role.None;
            s.HoseMiddle = r == HoseModel.Role.Middle;
            s.HoseEnd = r == HoseModel.Role.End;
            return s;
        }

        /// <summary>Null if a hose of this length can lie along these steps (world directions) from a; otherwise why not.</summary>
        private static string Check(Ship ship, Vector2 a, IList<int> steps, HoseLength len, bool complete)
        {
            OnShip on = Of(ship);
            Dictionary<long, HoseModel.Spot> seen = new Dictionary<long, HoseModel.Spot>();
            return HoseModel.Check(len, steps, (dx, dy) =>
            {
                long k = ((long)dx << 32) ^ (uint)dy;
                HoseModel.Spot s;
                if (!seen.TryGetValue(k, out s)) seen[k] = s = SpotAt(ship, new Vector2(a.x + dx, a.y + dy), on);
                return s;
            }, complete);
        }

        // ---------------------------------------------------------------- laying

        private sealed class Lay
        {
            internal CondOwner Cursor;
            internal Ship Ship;
            internal readonly List<Vector2> Points = new List<Vector2>();     // each tile's centre, end A first
            internal bool Finishing;
            internal GameObject Preview;
            internal string Shown;
        }

        private static readonly Lay lay = new Lay();

        private static void Reset(CondOwner cursor)
        {
            judged = null;
            if (lay.Preview != null) UnityEngine.Object.Destroy(lay.Preview);
            lay.Preview = null; lay.Shown = null;
            lay.Points.Clear();
            lay.Ship = null;
            lay.Finishing = false;
            lay.Cursor = cursor;
        }

        /// <summary>The build cursor is a hose being laid.</summary>
        internal static bool LayingNow()
        {
            HoseLength len;
            return Cursor(out len) != null;
        }

        /// <summary>The build cursor, if it is a hose being laid (installing, or placing in the ship editor).</summary>
        private static CondOwner Cursor(out HoseLength len)
        {
            len = null;
            CrewSim cs = CrewSim.objInstance;
            if (!On || cs == null || cs.goSelPart == null || CrewSim.bShipEditBG) return null;
            CondOwner co = cs.goSelPart.GetComponent<CondOwner>();
            HoseColour colour; string form;
            if (co == null || !HoseModel.Parse(co.strName, out len, out colour, out form) || !HoseModel.Laid(form)) return null;
            return co;
        }

        /// <summary>The centre of the ship's tile under a point, and the ship it belongs to (docked ships too).</summary>
        private static bool TileUnder(Vector2 v, out Ship ship, out Vector2 centre)
        {
            ship = null; centre = v;
            Ship here = CrewSim.shipCurrentLoaded;
            if (here == null) return false;
            Tile t = here.GetTileAtWorldCoords1(v.x, v.y, true);
            if (t == null || t.coProps == null) return false;
            ship = t.coProps.ship ?? here;
            int i = ship.GetTileIndexAtWorldCoords1(v);
            if (i < 0) return false;
            centre = ship.GetWorldCoordsAtTileIndex1(i);
            return true;
        }

        private static bool Same(Vector2 a, Vector2 b) { return Mathf.Abs(a.x - b.x) < 0.25f && Mathf.Abs(a.y - b.y) < 0.25f; }

        private static int Find(List<Vector2> points, Vector2 at)
        {
            for (int i = 0; i < points.Count; i++) if (Same(points[i], at)) return i;
            return -1;
        }

        /// <summary>The world steps between consecutive points.</summary>
        private static List<int> Steps(List<Vector2> points)
        {
            List<int> steps = new List<int>();
            for (int i = 1; i < points.Count; i++)
            {
                int dx = Mathf.RoundToInt(points[i].x - points[i - 1].x), dy = Mathf.RoundToInt(points[i].y - points[i - 1].y);
                steps.Add(dx > 0 ? HoseModel.E : dx < 0 ? HoseModel.W : dy > 0 ? HoseModel.N : HoseModel.S);
            }
            return steps;
        }

        /// <summary>The straight run from the last point to a tile, or null if it is not in line.</summary>
        private static List<int> Run(Vector2 from, Vector2 to)
        {
            return HoseModel.Segment(0, 0, Mathf.RoundToInt(to.x - from.x), Mathf.RoundToInt(to.y - from.y));
        }

        private static void Say(string what)
        {
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew != null) crew.LogMessage("Hose: " + what + ".", "Bad", crew.strID);
        }

        private static void Set(CondOwner co, string cond, double v)
        {
            if (co == null) return;
            double had = co.GetCondAmount(cond);
            if (v != had) co.AddCondAmount(cond, v - had);
        }

        /// <summary>
        /// A click in build mode (CrewSim.PaintPos) with a hose part. True to let the game place the part (finishing:
        /// placeAt is then end A); false when the click was taken here.
        /// </summary>
        internal static bool Click(ref Vector2 placeAt)
        {
            HoseLength len;
            CondOwner cursor = Cursor(out len);
            if (cursor == null) return true;
            if (Ostranauts.Inventory.GUIInventory.instance != null && Ostranauts.Inventory.GUIInventory.instance.Selected != null) return true;    // the game takes no part then
            if (lay.Cursor != cursor) Reset(cursor);
            Ship ship; Vector2 at;
            if (!TileUnder(placeAt, out ship, out at)) return false;
            Item item = cursor.Item;
            if (item == null) return false;
            if (lay.Points.Count == 0)
            {
                item.SetToMousePosition(at);
                if (!item.CheckFit(item.rend.bounds.center, CrewSim.shipCurrentLoaded, TileUtils.aSelPartTiles)) return false;
                lay.Ship = ship;
                lay.Points.Add(at);
                return false;
            }
            if (ship != lay.Ship) { Say("a hose stays on one ship"); return false; }
            Vector2 last = lay.Points[lay.Points.Count - 1];
            if (Same(at, last))
            {
                List<int> world = Steps(lay.Points);
                string why = Check(ship, lay.Points[0], world, len, true);
                if (why != null) { Say(why); return false; }
                int q = HoseModel.FacingFirst(world[0]);
                item.fLastRotation = q * 90f;
                Set(cursor, HoseParts.PathStat, HoseModel.Encode(HoseModel.Turn(world, -q)));
                Set(cursor, HoseParts.OrderStat, NextOrder(ship));
                lay.Finishing = true;
                placeAt = lay.Points[0];
                return true;
            }
            int back = Find(lay.Points, at);
            if (back >= 0) { lay.Points.RemoveRange(back + 1, lay.Points.Count - back - 1); return false; }
            List<int> run = Run(last, at);
            if (run == null) { Say("a hose runs straight between clicks: click in line with the last point"); return false; }
            List<int> steps = Steps(lay.Points);
            steps.AddRange(run);
            string not = Check(ship, lay.Points[0], steps, len, false);
            if (not != null) { Say(not); return false; }
            for (int i = 0; i < run.Count; i++)
            {
                Vector2 p = lay.Points[lay.Points.Count - 1];
                lay.Points.Add(new Vector2(p.x + HoseModel.DX[run[i]], p.y + HoseModel.DY[run[i]]));
            }
            return false;
        }

        /// <summary>After the game's PaintPos: if it did not take the finished hose, carry on laying.</summary>
        internal static void Clicked()
        {
            if (!lay.Finishing) return;
            lay.Finishing = false;
            if (lay.Cursor != null && !lay.Cursor.bDestroyed)
            {
                Set(lay.Cursor, HoseParts.PathStat, 0.0);
                Set(lay.Cursor, HoseParts.OrderStat, 0.0);
            }
        }

        /// <summary>The cursor changed or went away: nothing is being laid.</summary>
        internal static void Dropped()
        {
            Reset(null);
        }

        private static double NextOrder(Ship ship)
        {
            OnShip on = Of(ship);
            List<double> orders = new List<double>();
            if (on != null) foreach (Hose h in on.All) orders.Add(h.Order);
            return HoseModel.NextOrder(orders);
        }

        // ---------------------------------------------------------------- fitting: refusing equipment, and the hose cursor

        /// <summary>A thing fixed in place, not a loose item: its footprint adds anything but loose-item tiles.</summary>
        private static bool Equipment(Item item)
        {
            if (item.jid == null || item.jid.aSocketAdds == null) return false;
            foreach (string a in item.jid.aSocketAdds) if (a != null && a != "Blank" && a != "TILItemAdds") return true;
            return false;
        }

        /// <summary>
        /// After the game's Item.CheckFit. Equipment (not a loose item) is refused on a hose's tiles, except a bottle
        /// under an end; refused tiles are shown as the game shows them. The hose cursor itself is checked as a path.
        /// </summary>
        internal static void Fit(Item item, Vector3 vCenter, Ship objShip, List<Tile> grid, ref bool result)
        {
            if (!On || item == null || objShip == null) return;
            CondOwner co = item.GetComponent<CondOwner>();
            if (co == null) return;
            HoseLength len; HoseColour colour; string form;
            if (HoseModel.Parse(co.strName, out len, out colour, out form) && HoseModel.Laid(form))
            {
                CrewSim cs = CrewSim.objInstance;
                if (cs != null && cs.goSelPart != null && cs.goSelPart == co.gameObject && !CrewSim.bShipEditBG) Laying(co, len, vCenter, grid, ref result);
                return;
            }
            if (!result || !Equipment(item)) return;
            bool vessel = co.HasCond("IsAirtight") && !co.HasCond("IsRoom") && !co.HasCond("IsHuman");
            int w = item.nWidthInTiles, h = item.nHeightInTiles;
            float x0 = vCenter.x - (w / 2f - 0.5f), y0 = vCenter.y + (h / 2f - 0.5f);
            for (int j = 0; j < h; j++)
                for (int k = 0; k < w; k++)
                {
                    Vector2 at = new Vector2(x0 + k, y0 - j);
                    Tile t = objShip.GetTileAtWorldCoords1(at.x, at.y, true);
                    if (t == null || t.coProps == null) continue;
                    Ship s = t.coProps.ship ?? objShip;
                    if (!HoseModel.Blocks(RoleAt(s, s.GetTileIndexAtWorldCoords1(at)), true, vessel)) continue;
                    result = false;
                    Unfit(grid, (j + 1) * (w + 2) + (k + 1));
                }
        }

        private static void Unfit(List<Tile> grid, int i)
        {
            if (grid == null || i < 0 || i >= grid.Count || grid[i] == null) return;
            grid[i].gameObject.SetActive(true);
            grid[i].SetColor(Item.rgbUnfit);
            grid[i].SetMat(Item.strUnfit);
        }

        private static void Fine(List<Tile> grid, int i)
        {
            if (grid == null || i < 0 || i >= grid.Count || grid[i] == null) return;
            grid[i].SetColor(Item.rgbFit);
            grid[i].SetMat(Item.strFit);
            grid[i].gameObject.SetActive(false);
        }

        private static string judged;
        private static bool judgedOk;
        private static List<int> judgedRun;

        /// <summary>The hose cursor, every frame and on a click: is the tile under it a good next point?</summary>
        private static void Laying(CondOwner cursor, HoseLength len, Vector3 vCenter, List<Tile> grid, ref bool result)
        {
            if (lay.Cursor != cursor) Reset(cursor);
            Ship ship; Vector2 at;
            if (!TileUnder(vCenter, out ship, out at)) { result = false; return; }
            if (lay.Points.Count > 0 && !lay.Finishing)
            {
                // The same tile and path as a moment ago: the same answer (looked at afresh twice a second).
                string key = at + "|" + lay.Points.Count + "|" + lay.Points[lay.Points.Count - 1] + "|" + (ship == lay.Ship) + "|" + Mathf.FloorToInt(Time.realtimeSinceStartup * 2f);
                if (key == judged)
                {
                    result = judgedOk;
                    if (judgedOk) Fine(grid, 4); else Unfit(grid, 4);
                    Show(judgedRun, judgedOk);
                    return;
                }
                judged = key;
            }
            if (lay.Points.Count == 0)
            {
                // End A: where the game fits the part (floor, no wall, no other head), and fit for a hose end.
                if (result && Check(ship, at, new List<int>(), len, false) != null) { result = false; Unfit(grid, 4); }
                Show(null, false);
                return;
            }
            List<int> steps = Steps(lay.Points);
            if (lay.Finishing)
            {
                if (result && Check(lay.Ship, lay.Points[0], steps, len, true) != null) result = false;
                return;
            }
            bool ok;
            List<int> run = null;
            if (ship != lay.Ship) ok = false;
            else if (Same(at, lay.Points[lay.Points.Count - 1])) ok = Check(ship, lay.Points[0], steps, len, true) == null;
            else if (Find(lay.Points, at) >= 0) ok = true;
            else
            {
                run = Run(lay.Points[lay.Points.Count - 1], at);
                List<int> more = new List<int>(steps);
                if (run != null) more.AddRange(run);
                ok = run != null && Check(ship, lay.Points[0], more, len, false) == null;
            }
            result = ok;
            judgedOk = ok; judgedRun = run;
            if (ok) Fine(grid, 4); else Unfit(grid, 4);
            Show(run, ok);
        }

        // ---------------------------------------------------------------- drawing

        private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>(StringComparer.Ordinal);

        /// <summary>
        /// A material for one piece at one depth, made as DataHandler.GetMaterial makes an item's (from the quad's own
        /// material, the picture and its normal map, no damage), with the draw order a game item at that depth has.
        /// Kept here, not in the game's cache, which is keyed by picture names only.
        /// </summary>
        private static Material MaterialFor(Renderer r, string prefab, string img, string norm, double depth)
        {
            int queue = 2000 + Mathf.RoundToInt((float)depth * 100f);
            string key = prefab + "|" + img + "|" + norm + "|" + queue;
            Material m;
            if (materials.TryGetValue(key, out m) && m != null) return m;
            m = new Material(r.sharedMaterial);
            Texture2D tex = DataHandler.LoadPNG(img + ".png", false);
            m.SetTexture("_MainTex", tex);
            m.mainTextureScale = Vector2.one;
            m.mainTextureOffset = Vector2.zero;
            if (norm != null)
            {
                m.SetTexture("_BumpMap", DataHandler.LoadPNG(norm + ".png", true));
                m.SetTextureScale("_BumpMap", Vector2.one);
                m.SetTextureOffset("_BumpMap", Vector2.zero);
            }
            m.SetFloat("_DmgPresent", 0f);
            m.SetVector("_Aspect", new Vector4(1f, 1f, tex != null ? tex.width : 16f, tex != null ? tex.height : 16f));
            m.renderQueue = queue;
            m.name = "TsHose " + key;
            materials[key] = m;
            return m;
        }

        private static void Piece(Transform parent, bool placeholder, string img, string norm, float x, float y, double depth, int quarter, float parentZ)
        {
            string prefab = placeholder ? "prefabQuadPlaceholder" : "prefabQuad";
            GameObject go = DataHandler.GetMesh(prefab, parent);
            foreach (Collider c in go.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            go.name = img;
            go.layer = parent.gameObject.layer;
            go.transform.localPosition = new Vector3(x, y, -(float)depth * 4f - parentZ);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, quarter * 90f);
            go.transform.localScale = Vector3.one;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = MaterialFor(r, prefab, img, norm, depth);
        }

        /// <summary>
        /// Draws a path under parent, in parent's frame: the steps from (0,0). The ends get a stub and a band (and, at
        /// end B, or both ends when drawFirst, the fitting); the tiles between a straight or a bend at the hose's depth.
        /// </summary>
        private static void DrawPath(Transform parent, IList<int> steps, HoseColour colour, double depth, string fitting, bool drawFirst, bool ghost, float parentZ)
        {
            List<HoseModel.Drawn> ps = HoseModel.Pieces(steps);
            for (int i = 0; i < ps.Count; i++)
            {
                HoseModel.Drawn p = ps[i];
                bool g = ghost;
                HoseColour c = colour;
                if (p.End)
                {
                    Piece(parent, g, HoseModel.TintName(HoseParts.Stub, c), HoseParts.StubNormal, p.X, p.Y, HoseModel.StubDepth, p.Quarter, parentZ);
                    if (i > 0 || drawFirst) Piece(parent, g, fitting, HoseParts.EndNormal, p.X, p.Y, HoseModel.FittingDepth, p.Quarter, parentZ);
                    Piece(parent, g, HoseModel.TintName(HoseParts.Band, c), null, p.X, p.Y, HoseModel.BandDepth, p.Quarter, parentZ);
                }
                else if (p.Piece == HoseModel.Piece.Straight)
                    Piece(parent, g, HoseModel.TintName(HoseParts.Straight, c), HoseParts.StraightNormal, p.X, p.Y, depth, p.Quarter, parentZ);
                else
                    Piece(parent, g, HoseModel.TintName(HoseParts.Corner, c), HoseParts.CornerNormal, p.X, p.Y, depth, p.Quarter, parentZ);
            }
        }

        /// <summary>While laying: the path so far and the run to the cursor, half seen; the run red if it cannot go there.</summary>
        private static void Show(List<int> run, bool ok)
        {
            HoseLength len; HoseColour colour = null; string form;
            if (lay.Cursor == null || lay.Points.Count == 0 || !HoseModel.Parse(lay.Cursor.strName, out len, out colour, out form))
            {
                if (lay.Preview != null) UnityEngine.Object.Destroy(lay.Preview);
                lay.Preview = null; lay.Shown = null;
                return;
            }
            List<int> steps = Steps(lay.Points);
            if (run != null && ok) steps.AddRange(run);
            string key = HoseModel.Encode(steps).ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + steps.Count + "|" + lay.Points[0] + "|" + (run != null) + "|" + ok;
            if (key == lay.Shown && lay.Preview != null) return;
            if (lay.Preview != null) UnityEngine.Object.Destroy(lay.Preview);
            lay.Shown = key;
            GameObject root = new GameObject("TsHoseLaying");
            root.transform.position = new Vector3(lay.Points[0].x, lay.Points[0].y, 0f);
            lay.Preview = root;
            if (steps.Count == 0)
            {
                // Only end A so far: its fitting, facing nowhere in particular.
                Piece(root.transform, true, HoseParts.EndPicture, HoseParts.EndNormal, 0f, 0f, HoseModel.FittingDepth, 0, 0f);
                return;
            }
            // Drawn as the game draws a part about to be placed (its placeholder quad). A run that cannot go there is
            // not drawn: the game's own cursor tile shows red.
            DrawPath(root.transform, steps, colour, HoseModel.Depth(1, 2), HoseParts.EndPicture, true, true, 0f);
        }

        private sealed class View
        {
            internal GameObject Root;
            internal string Key;
        }

        private static readonly Dictionary<CondOwner, View> views = new Dictionary<CondOwner, View>();
        private static float nextDraw;
        private static int drawn = -1;

        /// <summary>Every frame (the plugin's Update): redraw when a hose changed, and check every hose once a second.</summary>
        internal static void Update()
        {
            if (!On || CrewSim.system == null) return;
            if (lay.Preview != null && (lay.Cursor == null || lay.Cursor.bDestroyed || CrewSim.objInstance == null || CrewSim.objInstance.goSelPart == null)) Reset(null);
            float now = Time.realtimeSinceStartup;
            if (changes == drawn && now < nextDraw) return;
            drawn = changes;
            nextDraw = now + 1f;
            foreach (Ship ship in CrewSim.system.GetAllLoadedShips())
            {
                if (ship == null || ship.bDestroyed || ship.LoadState < Ship.Loaded.Full) continue;
                try { Draw(Of(ship)); }
                catch (Exception e) { Report.Once("Drawing Torchship's hoses failed", e); }
            }
            List<CondOwner> gone = new List<CondOwner>();
            foreach (KeyValuePair<CondOwner, View> v in views) if (v.Key == null || v.Key.bDestroyed || v.Value.Root == null) gone.Add(v.Key);
            foreach (CondOwner c in gone) views.Remove(c);
        }

        private static void Draw(OnShip on)
        {
            if (on == null) return;
            List<Hose> alive = new List<Hose>();
            foreach (Hose h in on.All) if (h.Alive) alive.Add(h);
            Dictionary<Hose, int> rank = HoseModel.Ranks(alive, h => h.Order, h => h.Co.strID ?? "");
            foreach (Hose h in alive)
            {
                string fitting = h.Co.Item != null && h.Co.Item.jid != null && h.Co.Item.jid.strImg != null ? h.Co.Item.jid.strImg : HoseParts.EndPicture;
                if (h.Placeholder) fitting = HoseParts.EndPicture;
                string key = HoseModel.Encode(h.Local).ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + rank[h] + "|" + alive.Count + "|" + h.Placeholder + "|" + fitting;
                View v;
                if (views.TryGetValue(h.Co, out v) && v.Root != null && v.Key == key) continue;
                if (v != null && v.Root != null) UnityEngine.Object.Destroy(v.Root);
                GameObject root = new GameObject("TsHosePath");
                root.transform.SetParent(h.Co.tf, false);
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;
                root.layer = h.Co.gameObject.layer;
                DrawPath(root.transform, h.Local, h.Colour, HoseModel.Depth(rank[h], alive.Count), fitting, false, h.Placeholder, h.Co.tf.position.z);
                views[h.Co] = new View { Root = root, Key = key };
            }
        }

        // ---------------------------------------------------------------- end B selects the hose

        /// <summary>The mouse over a hose's far end (B) also finds the hose, as over its first end.</summary>
        internal static void AtFarEnd(Vector2 mouse, CondTrigger ct, List<CondOwner> found)
        {
            Ship ship; Vector2 at;
            if (!On || found == null || !TileUnder(mouse, out ship, out at)) return;
            OnShip on = Of(ship);
            if (on == null || on.Layout.Count == 0) return;
            int t = ship.GetTileIndexAtWorldCoords1(at);
            foreach (Hose h in on.Layout.EndsAt(t))
            {
                if (!h.Alive || h.Tiles.Count < 2 || h.Tiles[h.Tiles.Count - 1] != t || found.Contains(h.Co)) continue;
                if (ct != null && !ct.Triggered(h.Co, null, false)) continue;
                found.Add(h.Co);
            }
        }

        // ---------------------------------------------------------------- the path through mode switches

        /// <summary>
        /// After CondOwner.ModeSwitch: a laid hose (placeholder, fitted or damaged) becoming another laid form keeps its
        /// path and order; becoming a coil, it has none. The game copies conditions that persist from the thing used up
        /// (the coil, when a placeholder is installed), not from the placeholder: hence this.
        /// </summary>
        internal static void Switched(CondOwner coNew, double[] had)
        {
            if (coNew == null || !coNew.HasCond(HoseParts.AnyHose)) { if (had != null) Changed(); return; }
            if (coNew.HasCond(HoseParts.LaidMark))
            {
                if (had != null && had[0] > 0.0) { Set(coNew, HoseParts.PathStat, had[0]); Set(coNew, HoseParts.OrderStat, had[1]); }
            }
            else
            {
                Set(coNew, HoseParts.PathStat, 0.0);
                Set(coNew, HoseParts.OrderStat, 0.0);
            }
            Changed();
        }

        /// <summary>After DataHandler.GetCOPlaceholder: a hose laid from the cursor puts its path on its placeholder.</summary>
        internal static void Placed(CondOwner cursor, CondOwner placeholder)
        {
            if (placeholder == null || cursor == null || !cursor.HasCond(HoseParts.LaidMark)) return;
            double path = cursor.GetCondAmount(HoseParts.PathStat);
            if (path > 0.0)
            {
                Set(placeholder, HoseParts.PathStat, path);
                Set(placeholder, HoseParts.OrderStat, cursor.GetCondAmount(HoseParts.OrderStat));
                Set(placeholder, HoseParts.LaidMark, 1.0);
            }
            Changed();
        }

        // ---------------------------------------------------------------- the patches a hose cannot do without

        internal static readonly MethodInfo PaintPos = AccessTools.Method(typeof(CrewSim), "PaintPos");
        internal static readonly FieldInfo MouseField = AccessTools.Field(typeof(CrewSim), "vMouse");

        /// <summary>The game's method a hose needs that Torchship has not patched, or null when all are.</summary>
        internal static string Missing()
        {
            MethodBase[] need =
            {
                AccessTools.Method(typeof(Item), "CheckFit"),
                PaintPos,
                AccessTools.Method(typeof(CrewSim), "PaintBounds"),
                AccessTools.Method(typeof(CrewSim), "SetPartCursor"),
                AccessTools.Method(typeof(CrewSim), "FinishPaintingJob"),
                AccessTools.Method(typeof(DataHandler), "GetCOPlaceholder"),
                AccessTools.Method(typeof(CondOwner), "ModeSwitch"),
            };
            string[] names = { "Item.CheckFit", "CrewSim.PaintPos", "CrewSim.PaintBounds", "CrewSim.SetPartCursor", "CrewSim.FinishPaintingJob", "DataHandler.GetCOPlaceholder", "CondOwner.ModeSwitch" };
            for (int i = 0; i < need.Length; i++)
            {
                if (need[i] == null) return names[i];
                Patches p = Harmony.GetPatchInfo(need[i]);
                if (p == null || p.Owners == null || !p.Owners.Contains(Plugin.Guid)) return names[i];
            }
            if (MouseField == null) return "CrewSim.vMouse";
            return null;
        }
    }

    // ---------------------------------------------------------------- the patches

    /// <summary>Equipment refused on a hose's tiles; the hose cursor checked as a path.</summary>
    [HarmonyPatch(typeof(Item), "CheckFit")]
    internal static class HoseFit
    {
        private static void Postfix(Item __instance, Vector3 vCenter, Ship objShip, List<Tile> aGridSprites, ref bool __result)
        {
            try { Hoses.Fit(__instance, vCenter, objShip, aGridSprites, ref __result); }
            catch (Exception e) { Report.Once("Torchship's hose fit check failed", e); }
        }
    }

    /// <summary>A click in build mode with a hose part: a point of its path, or the finish.</summary>
    [HarmonyPatch(typeof(CrewSim), "PaintPos")]
    internal static class HoseClick
    {
        private static bool Prefix(ref Vector2 vPos)
        {
            bool hose = false;
            try { hose = Hoses.LayingNow(); return Hoses.Click(ref vPos); }
            catch (Exception e) { Report.Once("Torchship's hose laying failed", e); return !hose; }     // never place a hose without its path; never stop anything else
        }

        private static void Postfix()
        {
            try { Hoses.Clicked(); }
            catch (Exception e) { Report.Once("Torchship's hose laying failed", e); }
        }
    }

    /// <summary>A drag in build mode with a hose part is a click where the mouse was let go (hoses are not painted in rectangles).</summary>
    [HarmonyPatch(typeof(CrewSim), "PaintBounds")]
    internal static class HoseDrag
    {
        private static bool Prefix(CrewSim __instance)
        {
            bool hose = false;
            try
            {
                if (!(hose = Hoses.LayingNow())) return true;
                Vector3 m = (Vector3)Hoses.MouseField.GetValue(__instance);
                Hoses.PaintPos.Invoke(__instance, new object[] { new Vector2(m.x, m.y) });
                return false;
            }
            catch (Exception e) { Report.Once("Torchship's hose laying failed", e); return !hose; }
        }
    }

    [HarmonyPatch(typeof(CrewSim), "SetPartCursor")]
    internal static class HoseCursorChanged
    {
        private static void Postfix()
        {
            try { Hoses.Dropped(); }
            catch (Exception e) { Report.Once("Torchship's hose laying failed", e); }
        }
    }

    [HarmonyPatch(typeof(CrewSim), "FinishPaintingJob")]
    internal static class HoseBuildEnded
    {
        private static void Postfix()
        {
            try { Hoses.Dropped(); }
            catch (Exception e) { Report.Once("Torchship's hose laying failed", e); }
        }
    }

    [HarmonyPatch(typeof(DataHandler), "GetCOPlaceholder")]
    internal static class HosePlaceholder
    {
        private static void Postfix(CondOwner coCursor, CondOwner __result)
        {
            try { Hoses.Placed(coCursor, __result); }
            catch (Exception e) { Report.Once("Torchship's hose placeholder failed", e); }
        }
    }

    [HarmonyPatch(typeof(CondOwner), "ModeSwitch")]
    internal static class HoseModeSwitch
    {
        private static void Prefix(CondOwner __instance, out double[] __state)
        {
            __state = null;
            try
            {
                if (__instance != null && __instance.HasCond(HoseParts.LaidMark))
                    __state = new[] { __instance.GetCondAmount(HoseParts.PathStat), __instance.GetCondAmount(HoseParts.OrderStat) };
            }
            catch (Exception e) { Report.Once("Torchship's hose mode switch failed", e); }
        }

        private static void Postfix(CondOwner coNew, double[] __state)
        {
            try { Hoses.Switched(coNew, __state); }
            catch (Exception e) { Report.Once("Torchship's hose mode switch failed", e); }
        }
    }

    /// <summary>The mouse over a hose's far end finds the hose (only where the game looks for things, not tiles).</summary>
    [HarmonyPatch(typeof(CrewSim), "GetMouseOverCO")]
    internal static class HoseFarEnd
    {
        private static void Postfix(CrewSim __instance, string[] aLayerMaskNames, CondTrigger ctFilter, Vector3? mousePosition, List<CondOwner> __result)
        {
            try
            {
                if (__result == null || mousePosition.HasValue || aLayerMaskNames == null || Array.IndexOf(aLayerMaskNames, "Default") < 0 || Hoses.MouseField == null) return;
                Vector3 m = (Vector3)Hoses.MouseField.GetValue(__instance);
                Hoses.AtFarEnd(new Vector2(m.x, m.y), ctFilter, __result);
            }
            catch (Exception e) { Report.Once("Torchship's hose selection failed", e); }
        }
    }
}
