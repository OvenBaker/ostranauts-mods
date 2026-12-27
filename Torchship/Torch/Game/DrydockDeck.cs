using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using Ostranauts.Trading;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The open deck under the berth (DeckModel; docs/YARDS.md). It is a picture on the ship's layer of backgrounds, where stock's
    /// landing pads have their ground, and no floor: nothing of it is on any tile, so ships dock over it and hull is built out over
    /// it as over empty space. Crew walk the level's own bare tiles above it.
    ///
    /// It is laid each time the level is spawned whole and is never saved. The game saves a background's first place, but turns and moves
    /// the whole level to meet a ship and saves its parts where that leaves them; a deck from the save would lie off by as much.
    /// Laid from the berth's docking port it is always under it.
    ///
    /// A ship's tiles reach one past its outermost parts, and nobody walks where there are none. Two parts at the deck's far
    /// corners hold them out. They have no picture, no conditions on their tiles, and are marked as the game marks the invisible works of
    /// its own stations (IsSystem), which docking and building do not count as being there.
    /// </summary>
    internal static class DrydockDeck
    {
        private const string Blank = "Blank", Plain = "AABarTechnoLowPass";      // stock's empty picture, and a part that is nothing but one
        internal static DeckModel Plan;

        /// <summary>The deck as it lies now, if the level is there.</summary>
        private static Ship level;
        private static Transform laid;
        private static readonly List<Item> lamps = new List<Item>();
        private static float next;

        // ---------------------------------------------------------------- the definitions

        internal static void Define()
        {
            using (Stream s = typeof(DrydockDeck).Assembly.GetManifestResourceStream(DeckModel.Resource))
            using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                Plan = new DeckModel(r.ReadToEnd());
            JsonItemDef blank = DataHandler.dictItemDefs[Blank];
            JsonItemDef deck = Family.Copy(blank);
            deck.strName = deck.strImg = DeckModel.Deck; deck.strImgNorm = DeckModel.Norm;
            deck.fZScale = 0.001f;        // as stock's ground: under every floor
            deck.nCols = Plan.Wide;
            deck.aSocketAdds = Enumerable.Repeat(Blank, Plan.Wide * Plan.High).ToArray();
            deck.aSocketReqs = deck.aSocketForbids = new string[0];
            JsonItemDef lamp = Family.Copy(blank);
            lamp.strName = DeckModel.Lamp;
            lamp.aLights = new[] { DeckModel.Light };
            JsonItemDef section = Family.Copy(blank);
            section.strName = section.strImg = DeckModel.Bridge; section.strImgNorm = DeckModel.Bridge + "n";
            section.nCols = 7;
            section.aSocketAdds = Enumerable.Repeat(Blank, 7 * DeckModel.Section).ToArray();
            section.aSocketReqs = section.aSocketForbids = new string[0];
            section.fZScale = 0.004f;       // over the deck and under every floor
            DataHandler.dictItemDefs[DeckModel.Bridge] = section;
            Real(DeckModel.BridgeWall, "ItmWall1x1");
            Real(DeckModel.BridgeFloor, "ItmFloorGrate01");
            DataHandler.dictItemDefs[DeckModel.Deck] = deck;
            DataHandler.dictItemDefs[DeckModel.Lamp] = lamp;
            foreach (string name in new[] { DeckModel.Deck, DeckModel.Lamp, DeckModel.Corner, DeckModel.Bridge })
            {
                JsonCondOwner co = Family.Copy(DataHandler.dictCOs[Plain]);
                co.strName = name; co.strNameShort = co.strNameFriendly = "Deck"; co.strAudioEmitter = null;
                if (name != DeckModel.Corner) co.strItemDef = name;
                co.aStartingConds = new[] { "IsHiddenInv=1.0x1", "IsNonHighlightable=1.0x1", "IsSystem=1.0x1", "IsInstalled=1.0x1", "IsIndestructable=1.0x1" };
                DataHandler.dictCOs[name] = co;
            }
        }

        /// <summary>
        /// The corridor's own wall or floor: stock's in all but looks. It looks like a telescoping bridge, which is three sections' pictures
        /// under it, so nobody takes a piece out or breaks one: the picture would stay whole.
        /// </summary>
        private static void Real(string name, string stock)
        {
            JsonCondOwner co = Family.Copy(DataHandler.dictCOs[stock]);
            JsonItemDef d = Family.Copy(DataHandler.dictItemDefs[co.strItemDef]), none = DataHandler.dictItemDefs[Blank];
            d.strName = name; d.strImg = none.strImg; d.strImgNorm = none.strImgNorm; d.strImgDamaged = none.strImgDamaged; d.bHasSpriteSheet = false; d.ctSpriteSheet = null;
            co.strName = co.strItemDef = name;
            co.aStartingConds = co.aStartingConds.Where(c => !c.Contains("Progress") && !c.StartsWith("StatDamage", StringComparison.Ordinal)).Concat(new[] { "IsIndestructable=1.0x1" }).ToArray();
            co.aUpdateCommands = new string[0];
            DataHandler.dictItemDefs[name] = d;
            DataHandler.dictCOs[name] = co;
        }

        // ---------------------------------------------------------------- the picture

        /// <summary>The deck's picture, or its relief, put together from the game's floor plates; null for any other name. A mod that redraws the plates redraws the deck.</summary>
        internal static Texture2D Picture(string asked, bool norm)
        {
            if (Plan == null || asked != (norm ? DeckModel.Norm : DeckModel.Deck) + ".png") return null;
            Dictionary<string, KeyValuePair<int, byte[]>> read = new Dictionary<string, KeyValuePair<int, byte[]>>(StringComparer.Ordinal);
            byte[] raw = Plan.Compose(name =>
            {
                KeyValuePair<int, byte[]> had;
                return read.TryGetValue(name, out had) ? had : read[name] = Pixels(name);
            }, norm);
            int w = Plan.Wide * DeckModel.Px, h = Plan.High * DeckModel.Px;
            Color32[] px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) { int at = 4 * ((h - 1 - i / w) * w + i % w); px[i] = new Color32(raw[at], raw[at + 1], raw[at + 2], raw[at + 3]); }       // the engine counts rows from the bottom
            Texture2D tex = new Texture2D(w, h, TextureFormat.ARGB32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply();
            if (!norm) return tex;
            Texture2D lit = ShaderSetup.NormalPNGtoDXTnm(tex);
            UnityEngine.Object.Destroy(tex);
            return lit;
        }

        /// <summary>One of the game's pictures from its file, found as the game finds it. Not from what it has in hand: a relief is kept there in another form.</summary>
        private static KeyValuePair<int, byte[]> Pixels(string name)
        {
            foreach (string folder in DataHandler.aModPaths)
            {
                string file = folder + "images/" + name + ".png";
                if (!File.Exists(file)) continue;
                Texture2D tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                tex.LoadImage(File.ReadAllBytes(file));
                Color32[] px = tex.GetPixels32();
                int w = tex.width, h = tex.height;
                UnityEngine.Object.Destroy(tex);
                byte[] raw = new byte[px.Length * 4];
                for (int i = 0; i < px.Length; i++) { int at = 4 * ((h - 1 - i / w) * w + i % w); raw[at] = px[i].r; raw[at + 1] = px[i].g; raw[at + 2] = px[i].b; raw[at + 3] = px[i].a; }
                return new KeyValuePair<int, byte[]>(w, raw);
            }
            throw new FileNotFoundException("the game has no picture " + name);
        }

        // ---------------------------------------------------------------- laying it

        [HarmonyPatch(typeof(Ship), "InitShip")]
        internal static class Spawned
        {
            private static void Postfix(Ship __instance)
            {
                try { if (Drydock.Here(__instance) && __instance.LoadState > Ship.Loaded.Shallow && CrewSim.system.GetShipByRegID(DockModel.Id) == __instance) { OpenBerth.Sweep(__instance); Lay(__instance); } }
                catch (Exception e) { Report.Once("The drydock's deck could not be laid", e); }
            }
        }

        private static JsonItem Port(JsonItem[] items) { return items.First(i => i.strName.StartsWith("ItmDockSys", StringComparison.Ordinal)); }

        /// <summary>How many quarters clockwise the level has been turned from its plan, by how its docking port stands.</summary>
        private static int Turned(double rotation) { return DeckModel.Quarters((int)Math.Round((Port(DataHandler.dictShips[DockModel.File].aItems).fRotation - rotation) / 90.0)); }

        /// <summary>Where a column and a row of the plan lie, with the docking port at x, y.</summary>
        private static double[] Placed(double col, double row, int turned, double x, double y)
        {
            JsonShip file = DataHandler.dictShips[DockModel.File];
            JsonItem port = Port(file.aItems);
            return DeckModel.Placed(file.vShipPos.x + col - port.fX, file.vShipPos.y - row - port.fY, turned, x, y);
        }

        private static double MidCol { get { return Plan.Left + (Plan.Wide - 1) / 2.0; } }
        private static double MidRow { get { return Plan.Top + (Plan.High - 1) / 2.0; } }

        private static void Lay(Ship ship)
        {
            if (Plan == null || ship == level && laid != null) return;
            Transform stands = ship.aDocksys.First().tf;
            int turned = Turned(stands.rotation.eulerAngles.z);
            level = ship;
            lamps.Clear();
            Func<string, double, double, Item> put = (name, c, r) =>
            {
                double[] at = Placed(c, r, turned, stands.position.x, stands.position.y);
                Item item = DataHandler.GetBackground(name);
                item.TF.position = new Vector3((float)at[0], (float)at[1], item.TF.position.z);
                item.TF.rotation = Quaternion.Euler(0f, 0f, -90f * turned);
                item.TF.SetParent(ship.tfBGs, true);
                CrewSim.objInstance.ShowBlocksAndLights(item, true);
                BoxCollider box = item.GetComponent<BoxCollider>();
                if (box != null) box.center += new Vector3(0f, 0f, 125f);        // out of the mouse's way, as the game puts its own
                return item;
            };
            laid = put(DeckModel.Deck, MidCol, MidRow).TF;
            foreach (int[] at in Plan.Lamps) lamps.Add(put(DeckModel.Lamp, at[0], at[1]));
            int sections = Plan.BridgeLong / DeckModel.Section;
            for (int i = 0; i < sections; i++)
            {
                double row = Plan.BridgeRow - 0.5 + DeckModel.Section * (i + 0.5);
                put(DeckModel.Bridge, Plan.BridgeCol, row);
                if (i == 0 || i == sections - 1) put(DeckModel.Lamp, Plan.BridgeCol, row);        // always lit: no ship lies over it
            }
            next = 0f;
        }

        /// <summary>Every frame, and once a second there is something to do: a lamp with a ship standing over it is out, or it would light the ship's cabins from below.</summary>
        internal static void Tick()
        {
            if (laid == null || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            foreach (Item lamp in lamps)
            {
                bool lit = !Covered(lamp.TF.position);
                if (lit == lamp.gameObject.activeSelf) continue;
                lamp.gameObject.SetActive(lit);
                CrewSim.objInstance.ShowBlocksAndLights(lamp, lit);
            }
        }

        private static bool Covered(Vector3 at)
        {
            Tile over = level.GetTileAtWorldCoords1(at.x, at.y, true);
            return over != null && over.IsShipTileOrSub;
        }

        /// <summary>Whether this place is on the deck, however the level has been turned since.</summary>
        private static bool On(Vector3 at) { return laid != null && Plan.On(at.x, at.y, laid.position.x, laid.position.y, (int)Math.Round(laid.rotation.eulerAngles.z / 90.0)); }

        /// <summary>
        /// Whether goods or people are out on the deck. The game counts them when it looks whether a ship fits a berth, and refuses
        /// her with no word of why. The level may be near and whole, or no more than its record.
        /// </summary>
        internal static bool Littered(Ship ship)
        {
            if (Plan == null || !Drydock.Here(ship)) return false;
            bool whole = ship.LoadState > Ship.Loaded.Shallow;
            JsonItem saved = whole ? null : Port(ship.json.aItems);
            Transform stands = whole ? ship.aDocksys.First().tf : null;
            int turned = Turned(whole ? stands.rotation.eulerAngles.z : saved.fRotation);
            double[] mid = Placed(MidCol, MidRow, turned, whole ? stands.position.x : saved.fX, whole ? stands.position.y : saved.fY);
            if (whole) return ship.GetMappedCos().Values.Any(co => co != null && co.objCOParent == null && !co.HasCond("IsInstalled") && !co.HasCond("IsSystem") && Plan.On(co.tf.position.x, co.tf.position.y, mid[0], mid[1], turned));
            return ship.json.aItems.Any(i =>
            {
                if (i.strParentID != null || !Plan.On(i.fX, i.fY, mid[0], mid[1], turned)) return false;
                DataCO co = DataHandler.GetDataCO(i.strName);
                return co != null && !co.HasCond("IsInstalled") && !co.HasCond("IsSystem");
            });
        }

        // ---------------------------------------------------------------- walking on it

        /// <summary>The game trims a ship's bare rows whenever it is saved or cast off, and the deck is nothing but bare rows.</summary>
        [HarmonyPatch(typeof(TileUtils), "TrimTiles")]
        internal static class Kept
        {
            private static bool Prefix(Ship objShip) { return !Drydock.Here(objShip); }
        }

        /// <summary>Crew on the deck walk, as on any floor; over open space they would float along at half the pace.</summary>
        [HarmonyPatch(typeof(Tile), "IsFloatTile")]
        internal static class Underfoot
        {
            private static void Postfix(Tile tile, ref bool __result) { if (__result && tile != null && tile.tf != null && On(tile.tf.position)) __result = false; }
        }

        // ---------------------------------------------------------------- building over it

        /// <summary>
        /// The ship in the berth, if a part meant for this place on the level is really for her. The game gives a part to whichever ship
        /// has a tile there, and over the deck that is the level: hull built out from a ship would stay behind with it, and
        /// crew standing on the deck could order none at all.
        /// </summary>
        private static Ship For(Ship ship, Vector3 at)
        {
            if (!Drydock.Here(ship)) return null;
            Tile own = ship.GetTileAtWorldCoords1(at.x, at.y, false);
            return own != null && own.IsShipTileOrSub ? null : ship.GetAllDockedShips().FirstOrDefault(s => s != null && s != ship);
        }

        /// <summary>
        /// The game fits nothing past a ship's own docking port, and all of the deck is past the level's. So hull ordered there is
        /// fitted from the ship it is for, and loose goods are fitted as if the level had no port.
        /// </summary>
        [HarmonyPatch(typeof(Item), "CheckFit")]
        internal static class Fits
        {
            private static readonly List<CondOwner> None = new List<CondOwner>();

            private static void Prefix(Item __instance, Vector3 vCenter, ref Ship objShip, JsonZone jz, ref KeyValuePair<Ship, List<CondOwner>> __state)
            {
                if (!Drydock.Here(objShip) || __instance.CO == null) return;
                if (__instance.CO.HasCond("IsInstalled")) { if (jz == null) objShip = For(objShip, vCenter) ?? objShip; }
                else if (objShip == level && On(vCenter)) { __state = new KeyValuePair<Ship, List<CondOwner>>(objShip, objShip.aDocksys); objShip.aDocksys = None; }
            }

            private static void Finalizer(KeyValuePair<Ship, List<CondOwner>> __state) { if (__state.Key != null) __state.Key.aDocksys = __state.Value; }
        }

        [HarmonyPatch(typeof(Ship), "AddCO", new[] { typeof(CondOwner), typeof(bool) })]
        internal static class Ordered
        {
            private static bool Prefix(Ship __instance, CondOwner objICO, bool bTiles)
            {
                if (!Drydock.Here(__instance) || objICO == null || !objICO.HasCond("IsPlaceholder")) return true;
                Ship hers = For(__instance, objICO.tf.position);
                if (hers == null) return true;
                hers.AddCO(objICO, bTiles);
                return false;
            }
        }

        /// <summary>
        /// The game builds nothing next to anything of another ship's, crew and loose goods included. Here those stand on the deck,
        /// beside the hull being built, and only what is fixed to the other ship counts.
        /// </summary>
        [HarmonyPatch(typeof(TileUtils), "WouldConnectShips")]
        internal static class Touching
        {
            private static void Postfix(Tile tileToCheck, ref bool __result)
            {
                if (!__result || laid == null) return;
                Ship ship = tileToCheck.coProps.ship;
                if (ship != level && !level.GetAllDockedShips().Contains(ship)) return;
                List<CondOwner> there = new List<CondOwner>();
                foreach (Tile tile in TileUtils.GetSurroundingTiles(tileToCheck, false, true))
                {
                    if (tile == null || tile.coProps == null) continue;
                    there.Clear();
                    ship.GetCOsAtWorldCoords1(tile.tf.position, null, true, true, there);
                    if (there.Any(co => co != null && co.ship != ship && !co.HasCond("IsSystem") && (co.HasCond("IsInstalled") || co.HasCond("IsPlaceholder")))) return;
                }
                __result = false;
            }
        }
    }
}
