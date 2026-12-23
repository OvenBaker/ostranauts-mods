using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using LitJson;
using Ostranauts.Trading;

namespace Torchship
{
    /// <summary>
    /// Operating variations of stock ships (stage A, milestone 4). Each is a stock hull as one kind of operator runs it,
    /// stored as a recipe (res/ship-variations.json, built into the DLL): the stock template it starts from, the parts
    /// taken out, moved and put in, with their tile positions, turns, tank contents and settings, and, where walls or
    /// doors change, the rooms that makes (worked out from the parts by tools/ship-variations.py, which checks them). At
    /// load each is built from the player's own copy of that stock template under its own template name, so the stock
    /// design is never changed. A variation is all or nothing: if its base is missing, has changed shape since the recipe
    /// was drawn, or a list it joins has lost its base hull, it is left out with a line in the log and nothing of it is
    /// added. The game then sells, flies and wrecks it through its own loot lists: each variation takes a share of its
    /// own base hull's chance in a list, written just after the base, so every other entry keeps its place in the roll.
    /// tools/ship-variations.py draws and checks the same recipes offline (placement, rooms, reach, mass and price).
    /// </summary>
    internal static class ShipVariations
    {
        internal const string Resource = "ship-variations.json";

        /// <summary>How many variations were added at load, and what the log said about each.</summary>
        internal static int Made;
        internal static readonly List<string> Notes = new List<string>();
        /// <summary>The loot lists changed, and the K-Leg counter lines added (for the tests).</summary>
        internal static readonly List<string> ListsChanged = new List<string>();
        internal static int CounterLines;

        internal const string Counter = "ItmOKLGSupplyKioskInv";

        // ---------------------------------------------------------------- the recipe

        internal sealed class Part
        {
            internal string Name;
            internal double X, Y, Rot;
            /// <summary>Where a moved part goes. It stays the same part: its id, settings and contents go with it.</summary>
            internal double ToX, ToY, ToRot;
            internal readonly List<KeyValuePair<string, double>> Conds = new List<KeyValuePair<string, double>>();
            /// <summary>Keys laid over the part's own "Panel A" settings, as a stock template's are; "@self" is the part's own id, "@NAME" the id of the one NAME the recipe puts in, "@NAME@x,y" that of the base's own NAME at x,y.</summary>
            internal readonly List<KeyValuePair<string, string>> Panel = new List<KeyValuePair<string, string>>();
        }

        /// <summary>A room the changes make or alter: which of the base's rooms it was (-1 for a new one), its kind and its tiles.</summary>
        internal sealed class Room
        {
            internal int From;
            internal string Kind;
            internal int[] Tiles;
        }

        internal sealed class Join
        {
            internal string List, Kind;
            internal double Of;
        }

        internal sealed class Recipe
        {
            internal string Name, Base, Model, Description;
            internal int Cols, Rows;
            internal double OriginX, OriginY;
            internal string Rooms, Region;
            internal readonly List<double[]> Rects = new List<double[]>();
            internal readonly List<Part> Remove = new List<Part>(), Move = new List<Part>(), Add = new List<Part>(), Set = new List<Part>();
            internal readonly List<Room> After = new List<Room>();
            internal readonly List<Join> Joins = new List<Join>();
        }

        private static bool Has(JsonData o, string key) { return o != null && o.IsObject && o.Keys.Contains(key); }
        private static string Str(JsonData o, string key) { return Has(o, key) && o[key] != null && o[key].IsString ? (string)o[key] : null; }
        private static double Num(JsonData d)
        {
            if (d == null) throw new FormatException("a number is missing");
            if (d.IsDouble) return (double)d;
            if (d.IsInt) return (int)d;
            if (d.IsLong) return (long)d;
            throw new FormatException("not a number: " + d.ToJson());
        }
        private static double Num(JsonData o, string key, double dflt) { return Has(o, key) && o[key] != null ? Num(o[key]) : dflt; }

        private static Part ReadPart(JsonData p)
        {
            Part part = new Part { Name = Str(p, "name"), X = Num(p, "x", double.NaN), Y = Num(p, "y", double.NaN), Rot = Num(p, "rot", 0.0) };
            if (part.Name == null || double.IsNaN(part.X) || double.IsNaN(part.Y)) throw new FormatException("a part needs a name, x and y");
            if (Has(p, "conds") && p["conds"] != null)
                foreach (string k in p["conds"].Keys) part.Conds.Add(new KeyValuePair<string, double>(k, Num(p["conds"][k])));
            if (Has(p, "panel") && p["panel"] != null)
                foreach (string k in p["panel"].Keys) part.Panel.Add(new KeyValuePair<string, string>(k, (string)p["panel"][k]));
            if (Has(p, "to"))
            {
                if (p["to"].Count != 3) throw new FormatException(part.Name + ": a moved part's \"to\" is [x, y, turn]");
                part.ToX = Num(p["to"][0]); part.ToY = Num(p["to"][1]); part.ToRot = Num(p["to"][2]);
            }
            return part;
        }

        /// <summary>The recipes, as the game's own JSON reader (LitJson) reads them.</summary>
        internal static List<Recipe> Read(string json)
        {
            List<Recipe> all = new List<Recipe>();
            JsonData root = JsonMapper.ToObject(json);
            JsonData list = Has(root, "variations") ? root["variations"] : null;
            if (list == null || !list.IsArray) throw new FormatException("no \"variations\" list");
            for (int i = 0; i < list.Count; i++)
            {
                JsonData v = list[i];
                Recipe r = new Recipe { Name = Str(v, "name"), Base = Str(v, "base"), Model = Str(v, "model"), Description = Str(v, "description") };
                if (r.Name == null || r.Base == null || r.Model == null) throw new FormatException("variation " + (i + 1) + " needs a name, a base and a model");
                JsonData s = Has(v, "shape") ? v["shape"] : null;
                if (s == null) throw new FormatException(r.Name + " has no \"shape\" (tools/ship-variations.py writes it)");
                r.Cols = (int)Num(s, "cols", -1); r.Rows = (int)Num(s, "rows", -1);
                if (!Has(s, "origin") || s["origin"].Count != 2) throw new FormatException(r.Name + ": shape.origin is [x, y]");
                r.OriginX = Num(s["origin"][0]); r.OriginY = Num(s["origin"][1]);
                r.Rooms = Str(s, "rooms"); r.Region = Str(s, "region");
                if (Has(s, "rects"))
                    for (int j = 0; j < s["rects"].Count; j++)
                    {
                        JsonData q = s["rects"][j];
                        if (q.Count != 4) throw new FormatException(r.Name + ": each of shape.rects is [x0, y0, x1, y1]");
                        r.Rects.Add(new[] { Num(q[0]), Num(q[1]), Num(q[2]), Num(q[3]) });
                    }
                if (Has(s, "after"))
                    for (int j = 0; j < s["after"].Count; j++)
                    {
                        JsonData q = s["after"][j];
                        Room room = new Room { From = (int)Num(q, "from", -1), Kind = Str(q, "kind"), Tiles = new int[q["tiles"].Count] };
                        for (int k = 0; k < room.Tiles.Length; k++) room.Tiles[k] = (int)Num(q["tiles"][k]);
                        r.After.Add(room);
                    }
                foreach (string op in new[] { "remove", "move", "add", "set" })
                {
                    if (!Has(v, op)) continue;
                    List<Part> into = op == "remove" ? r.Remove : op == "move" ? r.Move : op == "add" ? r.Add : r.Set;
                    for (int j = 0; j < v[op].Count; j++)
                    {
                        if (op == "move" && !Has(v[op][j], "to")) throw new FormatException(r.Name + ": each moved part needs a \"to\"");
                        into.Add(ReadPart(v[op][j]));
                    }
                }
                foreach (string kind in new[] { "sold", "flown", "wrecks" })
                {
                    if (!Has(v, kind)) continue;
                    for (int j = 0; j < v[kind].Count; j++)
                    {
                        JsonData q = v[kind][j];
                        Join join = new Join { List = Str(q, "list"), Kind = kind, Of = Num(q, "share", double.NaN) };
                        if (join.List == null || !(join.Of > 0.0 && join.Of < 1.0)) throw new FormatException(r.Name + ": each " + kind + " entry needs a list and a share between 0 and 1");
                        r.Joins.Add(join);
                    }
                }
                all.Add(r);
            }
            return all;
        }

        // ---------------------------------------------------------------- shape fingerprints (the tool computes the same)

        /// <summary>FNV-1a, 32 bits, over UTF-8: the same in tools/ship-variations.py.</summary>
        internal static string Hash(string text)
        {
            uint h = 2166136261;
            foreach (byte b in Encoding.UTF8.GetBytes(text)) { h ^= b; h *= 16777619; }
            return h.ToString("x8", CultureInfo.InvariantCulture);
        }

        internal static int Turn(double rot) { return (((int)Math.Round(rot)) % 360 + 360) % 360; }

        /// <summary>Which tiles are in which room, and which rooms are open to space: walls, doors and floors decide them.</summary>
        internal static string RoomsKey(JsonShip s)
        {
            StringBuilder b = new StringBuilder();
            if (s.aRooms != null)
                foreach (JsonRoom r in s.aRooms)
                {
                    if (r == null) continue;
                    b.Append(r.bVoid ? "V:" : "R:");
                    if (r.aTiles != null) b.Append(string.Join(",", r.aTiles.Select(t => t.ToString(CultureInfo.InvariantCulture)).ToArray()));
                    b.Append('\n');
                }
            return Hash(b.ToString());
        }

        private static bool TopLevel(JsonItem it) { return string.IsNullOrEmpty(it.strParentID) && string.IsNullOrEmpty(it.strSlotParentID); }

        /// <summary>Every top-level part whose centre lies in the work area (the rectangles round each change).</summary>
        internal static string RegionKey(JsonShip s, List<double[]> rects)
        {
            List<string> lines = new List<string>();
            if (s.aItems != null)
                foreach (JsonItem it in s.aItems)
                {
                    if (it == null || !TopLevel(it)) continue;
                    double x = it.fX, y = it.fY;
                    bool inside = false;
                    foreach (double[] q in rects)
                        if (x >= Math.Min(q[0], q[2]) - 0.5 && x <= Math.Max(q[0], q[2]) + 0.5 && y >= Math.Min(q[1], q[3]) - 0.5 && y <= Math.Max(q[1], q[3]) + 0.5) { inside = true; break; }
                    if (!inside) continue;
                    lines.Add(it.strName + "|" + Math.Round(x * 2.0).ToString("0", CultureInfo.InvariantCulture) + "|" + Math.Round(y * 2.0).ToString("0", CultureInfo.InvariantCulture) + "|" + Turn(it.fRotation));
                }
            lines.Sort(StringComparer.Ordinal);
            return Hash(string.Join("\n", lines.ToArray()));
        }

        /// <summary>A stable id for an added part: the same in tools/ship-variations.py (an MD5 read as a GUID).</summary>
        internal static string Id(string variation, int n)
        {
            using (MD5 md5 = MD5.Create())
                return new Guid(md5.ComputeHash(Encoding.UTF8.GetBytes(variation + "#" + n.ToString(CultureInfo.InvariantCulture)))).ToString();
        }

        // ---------------------------------------------------------------- what a part weighs and is worth

        private static JsonCondOwner Co(string name)
        {
            JsonCondOwner co;
            if (name == null) return null;
            if (DataHandler.dictCOs.TryGetValue(name, out co) && co != null) return co;
            JsonCOOverlay o;
            if (DataHandler.dictCOOverlays != null && DataHandler.dictCOOverlays.TryGetValue(name, out o) && o != null && o.strCOBase != null
                && DataHandler.dictCOs.TryGetValue(o.strCOBase, out co)) return co;
            return null;
        }

        private static double Starting(JsonCondOwner co, string cond, out bool found)
        {
            found = false;
            double v = 0.0;
            if (co == null || co.aStartingConds == null) return v;
            foreach (string line in co.aStartingConds)
            {
                if (line == null) continue;
                int eq = line.IndexOf('=');
                if (eq < 0 || line.Substring(0, eq) != cond) continue;
                double a;
                if (double.TryParse(line.Substring(line.LastIndexOf('x') + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out a)) { v = a; found = true; }
            }
            return v;
        }

        internal static double Mass(string name) { bool f; return Starting(Co(name), "StatMass", out f); }

        /// <summary>Whether the game counts a part in its room's value (Ship.CreateRooms: TIsInstalled). A loose crate is not.</summary>
        private static bool Installed(string name) { bool f; Starting(Co(name), "IsInstalled", out f); return f; }

        /// <summary>
        /// CondOwner.GetBasePrice for a part as the template holds it, new: its base price (its mass where it has none),
        /// a quarter more if pristine, plus, for a vessel, the gas it holds at the game's own gas prices. Overrides in
        /// the template (a tank's contents) count instead of the definition's.
        /// </summary>
        internal static double Price(string name, DataCond[] overrides)
        {
            JsonCondOwner co = Co(name);
            if (co == null || co.aStartingConds == null) return 0.0;
            bool f;
            double p = Starting(co, "StatBasePrice", out f);
            if (p == 0.0) p = Starting(co, "StatMass", out f);
            Starting(co, "IsPristine", out f);
            if (f) p *= 1.25;
            Starting(co, "StatVolume", out f);
            if (!f) return p;   // not a vessel; a vessel has StatGasPressure once the game has set up its gas
            Dictionary<string, double> mols = new Dictionary<string, double>();
            foreach (string line in co.aStartingConds)
            {
                int eq = line == null ? -1 : line.IndexOf('=');
                if (eq < 0) continue;
                string head = line.Substring(0, eq);
                if (!head.StartsWith("StatGasMol", StringComparison.Ordinal) || head == "StatGasMolTotal") continue;
                mols[head] = Starting(co, head, out f);
            }
            if (overrides != null)
                foreach (DataCond d in overrides)
                    if (d != null && d.CondName != null && d.CondName.StartsWith("StatGasMol", StringComparison.Ordinal) && d.CondName != "StatGasMolTotal")
                        mols[d.CondName] = d.NegativeValue ? -d.Amount : d.Amount;
            foreach (KeyValuePair<string, double> m in mols)
            {
                string gas = m.Key.Substring("StatGasMol".Length);
                p += GasPrice(gas) * GasContainer.GetGasMass(gas, m.Value);
            }
            return p;
        }

        /// <summary>
        /// A gas's price a kilogram, from the game's GasPrices list ("O2=1x13.2"), as GasContainer.GetGasPrice reads it.
        /// Read here from the list itself: the game's own reader rolls a chance through Unity, which is not running yet.
        /// </summary>
        private static double GasPrice(string gas)
        {
            Loot l;
            if (DataHandler.dictLoot == null || !DataHandler.dictLoot.TryGetValue("GasPrices", out l) || l == null || l.aCOs == null) return 0.0;
            foreach (string line in l.aCOs)
            {
                Match m = Pick.Match(line ?? "");
                double v;
                if (m.Success && m.Groups[1].Value == gas && double.TryParse(m.Groups[3].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            }
            return 0.0;
        }

        private static int RoundAway(double v) { return v >= 0.0 ? (int)(v + 0.5) : (int)(v - 0.5); }

        /// <summary>Which of a template's rooms each tile is in, -1 for none.</summary>
        private static int[] RoomsByTile(JsonShip s)
        {
            int[] of = new int[s.nCols * s.nRows];
            for (int t = 0; t < of.Length; t++) of[t] = -1;
            for (int i = 0; i < s.aRooms.Length; i++)
                if (s.aRooms[i] != null && s.aRooms[i].aTiles != null)
                    foreach (int t in s.aRooms[i].aTiles) if (t >= 0 && t < of.Length) of[t] = i;
            return of;
        }

        /// <summary>The room a part counts in: the one holding the tile under its centre (Ship.GetRoomAtWorldCoords1).</summary>
        private static int RoomOf(JsonShip s, int[] roomsByTile, double x, double y)
        {
            int col = RoundAway(x - s.vShipPos.x), row = -RoundAway(y - s.vShipPos.y);
            return col < 0 || col >= s.nCols || row < 0 || row >= s.nRows ? -1 : roomsByTile[col + row * s.nCols];
        }

        /// <summary>Room.CalculateRoomValue's factor for a kind of room; before the game has parsed its room kinds, from their data.</summary>
        private static double ValueFactor(string spec)
        {
            if (spec == null) return 1.0;
            Ostranauts.Ships.Rooms.RoomSpec rs;
            if (DataHandler.dictRoomSpec != null && DataHandler.dictRoomSpec.TryGetValue(spec, out rs) && rs != null) return rs.ValueModifier;
            JsonRoomSpec js;
            if (DataHandler.dictRoomSpecsTemp != null && DataHandler.dictRoomSpecsTemp.TryGetValue(spec, out js) && js != null) return js.fValueModifier;
            return 1.0;
        }

        // ---------------------------------------------------------------- building one

        /// <summary>New rooms' ids are numbered from here, clear of the parts put in.</summary>
        private const int NewRoom = 100000;

        /// <summary>A panel key's value for the part put in n-th: an id where it names a part (see Part.Panel), else as written; null when that part is not there.</summary>
        private static string PanelValue(Recipe r, JsonShip b, int n, string value)
        {
            if (value == "@self") return Id(r.Name, n);
            if (value == null || !value.StartsWith("@", StringComparison.Ordinal)) return value;
            string[] at = value.Substring(1).Split('@');
            if (at.Length == 1) return r.Add.Count(a => a.Name == at[0]) == 1 ? Id(r.Name, r.Add.FindIndex(a => a.Name == at[0])) : null;
            double[] xy = at[1].Split(',').Select(t => double.Parse(t, CultureInfo.InvariantCulture)).ToArray();
            JsonItem[] hits = b.aItems.Where(i => i != null && TopLevel(i) && i.strName == at[0] && Near(i.fX, xy[0]) && Near(i.fY, xy[1])).ToArray();
            return hits.Length == 1 ? hits[0].strID : null;
        }

        private static bool Near(double a, double b) { return Math.Abs(a - b) < 0.01; }

        private static int Find(JsonShip s, Part p, HashSet<int> taken)
        {
            int found = -1;
            for (int i = 0; i < s.aItems.Length; i++)
            {
                JsonItem it = s.aItems[i];
                if (it == null || taken.Contains(i) || !TopLevel(it) || it.strName != p.Name || !Near(it.fX, p.X) || !Near(it.fY, p.Y) || Turn(it.fRotation) != Turn(p.Rot)) continue;
                if (found >= 0) return -2;
                found = i;
            }
            return found;
        }

        /// <summary>
        /// The variation as a new template, or null with the reason. Nothing is changed: the base is cloned (the
        /// game's own JsonShip.Clone copies every part), and rooms whose value changes are replaced, not edited.
        /// </summary>
        internal static JsonShip Build(Recipe r, out string why)
        {
            why = null;
            JsonShip b;
            if (DataHandler.dictShips == null || !DataHandler.dictShips.TryGetValue(r.Base, out b) || b == null) { why = "its base ship " + r.Base + " is not in the game's data"; return null; }
            if (DataHandler.dictShips.ContainsKey(r.Name)) { why = "a ship template called " + r.Name + " is already in the game's data (another mod?)"; return null; }
            if (b.aItems == null || b.aRooms == null) { why = r.Base + " has no parts or rooms"; return null; }
            if (b.nCols != r.Cols || b.nRows != r.Rows || !Near(b.vShipPos.x, r.OriginX) || !Near(b.vShipPos.y, r.OriginY))
            { why = r.Base + " has changed shape since this variation was drawn (its grid is " + b.nCols + "x" + b.nRows + ", the recipe's " + r.Cols + "x" + r.Rows + ")"; return null; }
            if (RoomsKey(b) != r.Rooms) { why = r.Base + "'s rooms have changed since this variation was drawn"; return null; }
            if (RegionKey(b, r.Rects) != r.Region) { why = "the parts of " + r.Base + " where this variation is fitted have changed since it was drawn"; return null; }

            HashSet<int> gone = new HashSet<int>();
            Dictionary<int, Part> moved = new Dictionary<int, Part>();
            foreach (Part p in r.Remove.Concat(r.Move))
            {
                bool takeOut = r.Remove.Contains(p);
                int i = Find(b, p, gone);
                if (i < 0) { why = r.Base + " has " + (i == -2 ? "more than one " : "no ") + p.Name + " at " + p.X + "," + p.Y + " turned " + Turn(p.Rot); return null; }
                string id = b.aItems[i].strID;
                if (!string.IsNullOrEmpty(id) && b.aItems.Any(it => it != null && (it.strParentID == id || it.strSlotParentID == id))) { why = "the " + p.Name + " to " + (takeOut ? "take out of " : "move in ") + r.Base + " holds other parts"; return null; }
                if (takeOut) gone.Add(i); else moved[i] = p;
            }
            foreach (Room room in r.After)
                if (room.From >= b.aRooms.Length || room.Tiles.Any(t => t < 0 || t >= b.nCols * b.nRows)) { why = "its rooms do not fit " + r.Base; return null; }
            Dictionary<int, int> set = new Dictionary<int, int>();
            foreach (Part p in r.Set)
            {
                int i = Find(b, p, new HashSet<int>(gone));
                if (i < 0) { why = r.Base + " has " + (i == -2 ? "more than one " : "no ") + p.Name + " at " + p.X + "," + p.Y + " to set"; return null; }
                set[r.Set.IndexOf(p)] = i;
            }
            foreach (Part p in r.Add.Concat(r.Set))
            {
                JsonCondOwner co = Co(p.Name);
                JsonItemDef def;
                if (co == null || co.strItemDef == null || !DataHandler.dictItemDefs.TryGetValue(co.strItemDef, out def) || def == null) { why = p.Name + " is not in the game's data"; return null; }
                foreach (KeyValuePair<string, string> k in p.Panel)
                    if (PanelValue(r, b, 0, k.Value) == null) { why = p.Name + "'s panel names a part that is not there, or not alone: " + k.Value; return null; }
                foreach (KeyValuePair<string, double> c in p.Conds)
                    if (DataHandler.dictConds == null || !DataHandler.dictConds.ContainsKey(c.Key)) { why = "the condition " + c.Key + " (on " + p.Name + ") is not in the game's data"; return null; }
            }

            JsonShip v = b.Clone();
            v.strName = r.Name;
            v.model = r.Model;
            if (r.Description != null) v.description = r.Description;

            // The rooms the changes make. The game works a new ship's rooms out from its parts when it spawns one
            // (Ship.CreateRooms); the template's list is what it reads for a ship's value before that.
            List<JsonRoom> rooms = new List<JsonRoom>(v.aRooms);
            foreach (Room room in r.After)
            {
                JsonRoom o = room.From >= 0 ? rooms[room.From] : new JsonRoom { strID = Id(r.Name, NewRoom + rooms.Count) };
                JsonRoom to = new JsonRoom { strID = o.strID, bVoid = o.bVoid, aTiles = room.Tiles, roomSpec = room.Kind, roomValue = o.roomValue };
                if (room.From >= 0) rooms[room.From] = to; else rooms.Add(to);
            }
            v.aRooms = rooms.ToArray();
            int[] was = RoomsByTile(b), now = RoomsByTile(v);

            List<JsonItem> items = new List<JsonItem>();
            double[] worth = new double[rooms.Count];   // what each room's parts are worth more or less than the base's, before its kind's factor
            double mass = 0.0;
            for (int i = 0; i < v.aItems.Length; i++)
            {
                JsonItem it = v.aItems[i];
                bool counts = it != null && TopLevel(it) && Installed(it.strName);
                int from = counts ? RoomOf(b, was, it.fX, it.fY) : -1, to = -1;
                if (gone.Contains(i)) mass -= Mass(it.strName);
                else
                {
                    items.Add(it);
                    Part m;
                    if (moved.TryGetValue(i, out m)) { it.fX = (float)m.ToX; it.fY = (float)m.ToY; it.fRotation = (float)m.ToRot; }
                    if (counts) to = RoomOf(v, now, it.fX, it.fY);
                }
                if (from == to) continue;
                double price = Price(it.strName, it.aCondOverrides);
                if (from >= 0) worth[from] -= price;
                if (to >= 0) worth[to] += price;
            }
            foreach (KeyValuePair<int, int> s in set)
            {
                JsonItem it = v.aItems[s.Value];
                double before = Price(it.strName, it.aCondOverrides);
                foreach (KeyValuePair<string, double> c in r.Set[s.Key].Conds) it.SetCondAmount(c.Key, c.Value);
                int room = RoomOf(v, now, it.fX, it.fY);
                if (room >= 0) worth[room] += Price(it.strName, it.aCondOverrides) - before;
            }
            int n = 0;
            foreach (Part p in r.Add)
            {
                JsonItem it = new JsonItem { strName = p.Name, fX = (float)p.X, fY = (float)p.Y, fRotation = (float)p.Rot, strID = Id(r.Name, n++) };
                foreach (KeyValuePair<string, double> c in p.Conds) it.SetCondAmount(c.Key, c.Value);
                if (p.Panel.Count > 0)
                    it.aGPMSettings = new[] { new JsonGUIPropMap { strName = "Panel A", dictGUIPropMap = p.Panel.SelectMany(k => new[] { k.Key, PanelValue(r, b, n - 1, k.Value) }).ToArray() } };
                items.Add(it);
                mass += Mass(p.Name);
                int room = Installed(p.Name) ? RoomOf(v, now, p.X, p.Y) : -1;
                if (room >= 0) worth[room] += Price(p.Name, it.aCondOverrides);
            }
            v.aItems = items.ToArray();
            for (int i = 0; i < rooms.Count; i++)
            {
                JsonRoom o = v.aRooms[i];
                if (o == null) continue;
                double is1 = ValueFactor(o.roomSpec), was1 = i < b.aRooms.Length ? ValueFactor(b.aRooms[i].roomSpec) : is1;
                double value = (is1 == was1 ? o.roomValue : o.roomValue / was1 * is1) + worth[i] * is1;
                if (value != o.roomValue) v.aRooms[i] = new JsonRoom { strID = o.strID, bVoid = o.bVoid, aTiles = o.aTiles, roomSpec = o.roomSpec, roomValue = value };
            }
            v.fShallowMass = b.fShallowMass + mass;
            return v;
        }

        // ---------------------------------------------------------------- the lists

        private static readonly Regex Pick = new Regex(@"^(.*)=([-+0-9.eE]+)x(.*)$");
        /// <summary>A chance written out in full (the game reads it with float.TryParse): no exponent.</summary>
        private const string Chance = "0.###############";

        /// <summary>One line of a loot list with each variation's share written just after its base hull's.</summary>
        private static string Split(string line, string hull, List<KeyValuePair<string, double>> shares)
        {
            string[] picks = line.Split('|');
            List<string> outp = new List<string>();
            foreach (string pick in picks)
            {
                Match m = Pick.Match(pick);
                if (!m.Success || m.Groups[1].Value != hull) { outp.Add(pick); continue; }
                double c = double.Parse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                double left = c * (1.0 - shares.Sum(s => s.Value));
                outp.Add(hull + "=" + left.ToString(Chance, CultureInfo.InvariantCulture) + "x" + m.Groups[3].Value);
                foreach (KeyValuePair<string, double> s in shares) outp.Add(s.Key + "=" + (c * s.Value).ToString(Chance, CultureInfo.InvariantCulture) + "x" + m.Groups[3].Value);
            }
            return string.Join("|", outp.ToArray());
        }

        /// <summary>Where a hull is in a list: the one line and pick naming it with a chance above nothing; else why not.</summary>
        private static string Locate(Loot l, string hull, out int line)
        {
            line = -1;
            if (l == null || l.aCOs == null) return "has no ships";
            int seen = 0;
            for (int i = 0; i < l.aCOs.Length; i++)
                foreach (string pick in (l.aCOs[i] ?? "").Split('|'))
                {
                    Match m = Pick.Match(pick);
                    if (!m.Success || m.Groups[1].Value != hull) continue;
                    double c;
                    if (!double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out c) || !(c > 0.0)) return "gives " + hull + " no chance";
                    seen++; line = i;
                }
            return seen == 1 ? null : seen == 0 ? "does not name " + hull : "names " + hull + " more than once";
        }

        // ---------------------------------------------------------------- at load

        /// <summary>
        /// Builds every variation and puts the ones that build into the game's ship templates and lists. Returns null,
        /// or why none could be added. Notes says what happened to each, for the log.
        /// </summary>
        internal static string Make(string json)
        {
            Notes.Clear();
            ListsChanged.Clear();
            if (Equipment.Made == 0 || FittingParts.Made == 0) return "Torchship's tanks and fittings were not made, and every variation is fitted with them";
            if (DataHandler.dictShips == null || DataHandler.dictLoot == null) return "the game's ship templates or loot lists are not loaded";
            List<Recipe> recipes;
            try { recipes = Read(json); }
            catch (Exception e) { return "the variations' recipe could not be read: " + e.Message; }

            Dictionary<Recipe, JsonShip> built = new Dictionary<Recipe, JsonShip>();
            HashSet<string> names = new HashSet<string>();
            foreach (Recipe r in recipes)
            {
                string why;
                if (!names.Add(r.Name)) { Notes.Add(r.Name + " left out: named twice in the recipe"); continue; }
                JsonShip v = Build(r, out why);
                if (v == null) { Notes.Add(r.Name + " left out: " + why); continue; }
                foreach (Join j in r.Joins)
                {
                    Loot l;
                    int line;
                    if (!DataHandler.dictLoot.TryGetValue(j.List, out l) || l == null) { why = "the list " + j.List + " is not in the game's data"; break; }
                    string bad = Locate(l, r.Base, out line);
                    if (bad != null) { why = "the list " + j.List + " " + bad; break; }
                }
                if (why != null) { Notes.Add(r.Name + " left out: " + why); continue; }
                built[r] = v;
            }
            // Shares of one base hull in one list, from every variation of it that built.
            Dictionary<string, Dictionary<string, List<KeyValuePair<string, double>>>> byList = new Dictionary<string, Dictionary<string, List<KeyValuePair<string, double>>>>();
            foreach (Recipe r in recipes)
            {
                if (!built.ContainsKey(r)) continue;
                foreach (Join j in r.Joins)
                {
                    Dictionary<string, List<KeyValuePair<string, double>>> hulls;
                    if (!byList.TryGetValue(j.List, out hulls)) byList[j.List] = hulls = new Dictionary<string, List<KeyValuePair<string, double>>>();
                    List<KeyValuePair<string, double>> s;
                    if (!hulls.TryGetValue(r.Base, out s)) hulls[r.Base] = s = new List<KeyValuePair<string, double>>();
                    s.Add(new KeyValuePair<string, double>(r.Name, j.Of));
                }
            }
            foreach (KeyValuePair<string, Dictionary<string, List<KeyValuePair<string, double>>>> l in byList)
                foreach (KeyValuePair<string, List<KeyValuePair<string, double>>> h in l.Value)
                    if (h.Value.Sum(s => s.Value) >= 1.0) return "the variations of " + h.Key + " in " + l.Key + " take all of its share or more; nothing was added";

            foreach (KeyValuePair<Recipe, JsonShip> kv in built) DataHandler.dictShips[kv.Key.Name] = kv.Value;
            foreach (KeyValuePair<string, Dictionary<string, List<KeyValuePair<string, double>>>> l in byList)
            {
                Loot loot = DataHandler.dictLoot[l.Key];
                string[] lines = (string[])loot.aCOs.Clone();
                foreach (KeyValuePair<string, List<KeyValuePair<string, double>>> h in l.Value)
                {
                    int line;
                    Locate(loot, h.Key, out line);
                    lines[line] = Split(lines[line], h.Key, h.Value);
                }
                loot.aCOs = lines;
                ListsChanged.Add(l.Key);
            }
            Made = built.Count;
            foreach (KeyValuePair<Recipe, JsonShip> kv in built)
                Notes.Add(kv.Key.Name + " added: " + kv.Key.Joins.Count + " lists (" + string.Join(", ", kv.Key.Joins.Select(j => j.Kind + " " + j.List).ToArray()) + ")");
            return null;
        }

        /// <summary>
        /// K-Leg's salvage counter: the boneyard's own stock of our parts, mostly damaged ones taken off wrecks, a few
        /// working fittings. Lines are added, never changed, so every stock line keeps its roll. Chances are placeholders.
        /// </summary>
        internal static string[] CounterStock()
        {
            Func<string, string> tank = k => Equipment.Prefix + "Tank" + k;
            return new[]
            {
                tank("1x2O2DmgLoose") + "=0.3x1|" + tank("1x2N2DmgLoose") + "=0.3x1|" + tank("2x2N2DmgLoose") + "=0.15x1|" + tank("1x3GasDmgLoose") + "=0.1x1",
                FittingParts.CouplerCross.Def("DmgLoose") + "=0.3x1-2|" + FittingParts.CouplerBar.Def("DmgLoose") + "=0.2x1|" + FittingParts.Splitter.Def("DmgLoose") + "=0.2x1",
                FittingParts.SwitchConn.Def("DmgLoose") + "=0.15x1|" + FittingParts.PriorityCross.Def("DmgLoose") + "=0.1x1|" + FittingParts.Refiller.Def("DmgLoose") + "=0.15x1|" + FittingParts.VentTarget.Def("DmgLoose") + "=0.1x1",
                FittingParts.ValveDef(true) + "=0.35x1-2",
                FittingParts.LPump(true, "DmgLoose") + "=0.08x1|" + FittingParts.LPump(false, "DmgLoose") + "=0.08x1",
                SleeveParts.CounterLine(),
                FittingParts.CouplerCross.Def("Loose") + "=0.25x1|" + FittingParts.Splitter.Def("Loose") + "=0.15x1|" + FittingParts.ValveDef(false) + "=0.15x1",
            };
        }

        /// <summary>Adds the counter's lines once; null, or why not (every part named must have its loot list).</summary>
        internal static string StockCounter()
        {
            CounterLines = 0;
            Loot l;
            if (DataHandler.dictLoot == null || !DataHandler.dictLoot.TryGetValue(Counter, out l) || l == null) return "K-Leg's salvage counter (" + Counter + ") is not in the game's data";
            string[] lines = CounterStock().Concat(CoolantParts.ScrapLines()).Concat(PeroxideParts.ScrapLines()).Concat(ElectrojetParts.ScrapLines()).ToArray();
            foreach (string line in lines)
                foreach (string pick in line.Split('|'))
                {
                    string name = pick.Substring(0, pick.IndexOf('='));
                    if (!DataHandler.dictLoot.ContainsKey(name)) return name + " has no loot list";
                }
            List<string> stock = new List<string>(l.aLoots ?? new string[0]);
            if (stock.Any(s => s.StartsWith(lines[0].Substring(0, lines[0].IndexOf('=') + 1), StringComparison.Ordinal))) return "K-Leg's counter already sells them";
            stock.AddRange(lines);
            l.aLoots = stock.ToArray();
            CounterLines = lines.Length;
            return null;
        }

        internal static string RecipeText()
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource))
            {
                if (s == null) return null;
                using (StreamReader r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
            }
        }

        /// <summary>Called once the tanks and fittings are made: the counter, then the variations.</summary>
        internal static void Define()
        {
            try
            {
                string why = StockCounter();
                if (why != null) Plugin.Log.LogWarning("Torchship's parts are not stocked at K-Leg's salvage counter: " + why);
                string json = RecipeText();
                why = json == null ? "the recipe is not built into this DLL" : Make(json);
                if (why != null) { Plugin.Log.LogWarning("Torchship's ship variations are unavailable: " + why); return; }
                foreach (string note in Notes) Plugin.Log.LogInfo("Ship variation " + note);
                Plugin.Log.LogInfo("Ship variations: " + Made + " added; lists changed: " + string.Join(", ", ListsChanged.ToArray()) + "; K-Leg counter lines: " + CounterLines + ".");
            }
            catch (Exception e) { Report.Once("Making Torchship's ship variations failed", e); }
        }
    }
}
