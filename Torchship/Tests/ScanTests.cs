using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using Torchship;

// How often a ship is searched for the parts the mods look after, whether the lists they keep are right, and what one search costs: the game's own
// search (Ship.GetICOs1) and the mods' own bookkeeping, over a ship made here from the parts of the game's biggest station
// template. No Unity: the parts have conditions and nothing else. Part of EquipmentTests.
internal static partial class EquipmentTests
{
    private static T Bare<T>() { return (T)FormatterServices.GetUninitializedObject(typeof(T)); }

    private static CondOwner Thing(string kind, params string[] more)
    {
        CondOwner co = Bare<CondOwner>();
        typeof(UnityEngine.Object).GetField("m_CachedPtr", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(co, new IntPtr(1));      // or Unity calls it destroyed
        co.mapConds = new Dictionary<string, Condition>();
        foreach (string c in Conds(DataHandler.dictCOs[kind]).Select(Head).Concat(more))
        {
            Condition cond = Bare<Condition>();
            cond.strName = c; cond.fCount = 1.0;
            co.mapConds[c] = cond;
        }
        return co;
    }

    /// <summary>A bare thing that can also be given conditions: with the lists and maps a real one starts with.</summary>
    internal static CondOwner Live(string kind, string id)
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        CondOwner co = Thing(kind);
        foreach (FieldInfo f in typeof(CondOwner).GetFields(all))
            if (f.GetValue(co) == null && f.FieldType.IsGenericType && !f.FieldType.IsInterface && f.FieldType.GetConstructor(Type.EmptyTypes) != null) f.SetValue(co, Activator.CreateInstance(f.FieldType));
        // A line with a minus takes a condition away, and a new part has none of it to lose.
        foreach (string gone in co.mapConds.Keys.Where(c => c.StartsWith("-", StringComparison.Ordinal)).ToList()) co.mapConds.Remove(gone);
        foreach (string line in DataHandler.dictCOs[kind].aStartingConds.Where(l => !l.StartsWith("-", StringComparison.Ordinal))) co.mapConds[Head(line)].fCount = double.Parse(line.Substring(line.LastIndexOf('x') + 1), System.Globalization.CultureInfo.InvariantCulture);
        // Worn and switched by hand are there from the start, at nothing: the game draws a face for a condition that is new.
        foreach (string c in new[] { "StatDamage", "IsOverrideOn" }) if (!co.mapConds.ContainsKey(c)) { co.mapConds[c] = Bare<Condition>(); co.mapConds[c].strName = c; }
        foreach (Condition c in co.mapConds.Values)
        {
            c.bPersists = DataHandler.dictConds[c.strName].bPersists;
            c.fClampMax = float.MaxValue;
            foreach (FieldInfo f in typeof(Condition).GetFields(all)) if (f.GetValue(c) == null && f.FieldType == typeof(List<string>)) f.SetValue(c, new List<string>());
        }
        co.Clock = new Condowner.Utils.Clock();
        co.strCODef = kind;
        typeof(CondOwner).GetField("_strID", all).SetValue(co, id);
        return co;
    }

    /// <summary>What a swapped stock cooler hands on to the new cooler and its radiator (Migration.CarryOver).</summary>
    internal static void CarriedOver(Assembly dll, Action<string, bool, string> check)
    {
        CondOwner old = Live("ItmCooler01On", "old"), cooler = Live("ItmTsCoolerStdOn", "new"), radiator = Live("ItmTsRadiator5w450", "rad");
        old.AddCondAmount("StatDamage", 1.2);
        old.AddCondAmount("IsOverrideOn", 1.0);
        old.mapGUIPropMaps["Panel A"] = new Dictionary<string, string> { { "strInput01", "thermostat" }, { "dfltThreshold", "291" } };
        old.mapGUIPropMaps["Electrical"] = new Dictionary<string, string> { { "inputConnections", "alarm" }, { "outputConnections", "fan" } };
        old.mapGUIPropMaps["Rename"] = new Dictionary<string, string> { { "strName", "Galley cooler" } };
        // Whose it is: a station's own things carry its factions.
        StarSystem was = CrewSim.system;
        CrewSim.system = Bare<StarSystem>();
        FieldInfo factions = typeof(StarSystem).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).First(f => f.FieldType == typeof(Dictionary<string, JsonFaction>));
        factions.SetValue(CrewSim.system, new Dictionary<string, JsonFaction> { { "K-Leg", new JsonFaction { strName = "K-Leg" } }, { "Police", new JsonFaction { strName = "Police" } } });
        foreach (string f in new[] { "K-Leg", "Police" }) old.AddFaction(CrewSim.system.GetFaction(f));
        string before = string.Join(";", old.mapConds.Values.Select(c => c.strName + "=" + c.fCount).ToArray());
        dll.GetType("Torchship.Migration", true).GetMethod("CarryOver", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { old, cooler, radiator });
        CrewSim.system = was;
        check("both new parts are the property of whoever the old one was", new[] { old, cooler, radiator }.All(co => string.Join(",", co.GetAllFactions().ToArray()) == "K-Leg,Police"), string.Join(",", radiator.GetAllFactions().ToArray()));
        Func<CondOwner, double> worn = co => co.GetCondAmount("StatDamage") / co.GetCondAmount("StatDamageMax");
        check("the same share of wear on the cooler, and none on the radiator, which would shed less for it", Math.Abs(worn(old) - 0.4) < 1e-9 && Math.Abs(worn(cooler) - 0.4) < 1e-9 && worn(radiator) == 0.0, worn(cooler) + ", " + worn(radiator));
        check("its switch stays as it was set", cooler.GetCondAmount("IsOverrideOn") == 1.0 && radiator.GetCondAmount("IsOverrideOn") == 0.0, null);
        check("mass and price are the new parts' own", cooler.GetCondAmount("StatMass") == 60.0 && radiator.GetCondAmount("StatMass") == 70.0 && cooler.GetCondAmount("StatBasePrice") + radiator.GetCondAmount("StatBasePrice") == 7360.0, null);
        check("panel settings and wiring are carried over, as copies", new[] { "Panel A", "Electrical" }.All(m => cooler.mapGUIPropMaps[m] != old.mapGUIPropMaps[m] && cooler.mapGUIPropMaps[m].SequenceEqual(old.mapGUIPropMaps[m])), null);
        check("the player's name for it is carried over", cooler.strNameFriendly == "Galley cooler", cooler.strNameFriendly);
        check("it starts on automatic, with the radiator that came with it", cooler.mapGUIPropMaps["TsLink"].Count == 1 && cooler.mapGUIPropMaps["TsLink"]["radiator"] == "rad", null);
        check("the old one is untouched", old.strID == "old" && !old.mapGUIPropMaps.ContainsKey("TsLink") && before == string.Join(";", old.mapConds.Values.Select(c => c.strName + "=" + c.fCount).ToArray()), null);
    }

    /// <summary>
    /// Who may share a wall tile with whom, by the parts' own lists as the mod makes them and the rule its patch on
    /// Item.CheckFit adds (CoolantParts.Fit): a wall cooler and a radiator, one of each, in either order. Everything else is
    /// kept off as it was.
    /// </summary>
    private static void BackToBackChecks(Assembly dll)
    {
        MethodInfo clear = dll.GetType("Torchship.CoolantModel", true).GetMethod("Clear", BindingFlags.Static | BindingFlags.NonPublic);
        Func<string, List<string>> marks = l => DataHandler.dictLoot[l].GetAllLootNames();
        const string cooler = "TILTsCooler", root = "TILTsRoot";
        // Whether this part goes onto a tile of plain wall that holds those already.
        Func<string, string[], bool> goes = (part, there) =>
        {
            List<string> tile = there.SelectMany(t => marks(t + "Adds")).ToList();
            if (marks(part == cooler || part == root ? part + "Forbids" : "TILFixture").Any(tile.Contains)) return false;
            string other = part == cooler ? "IsTsRootTile" : part == root ? "IsTsCoolerTile" : null;
            return other == null || (bool)clear.Invoke(null, new object[] { (double)tile.Count(c => c == "IsFixture"), (double)tile.Count(c => c == other) });
        };
        Check("a wall cooler goes onto a radiator's root, and a radiator onto a wall cooler", goes(cooler, new[] { root }) && goes(root, new[] { cooler }) && goes(cooler, new string[0]) && goes(root, new string[0]));
        Check("one of each: a second cooler or a second radiator is refused", !goes(cooler, new[] { cooler }) && !goes(root, new[] { root }) && !goes(cooler, new[] { root, cooler }) && !goes(root, new[] { cooler, root }));
        Check("neither goes onto any other fixture, nor joins the other where one overlaps it", new[] { cooler, root }.All(p => !goes(p, new[] { "TILFixture" }) && !goes(p, new[] { "TILFixture", p == cooler ? root : cooler })));
        Check("anything else kept off a fixture is kept off both", !goes("any", new[] { cooler }) && !goes("any", new[] { root }));
        Check("both are fixtures and obstructions to the rest of the game, as before", new[] { cooler, root }.All(p => marks("TILFixtureAdds").All(marks(p + "Adds").Contains)));
        MethodInfo fit = typeof(Item).GetMethod("CheckFit");
        ParameterInfo[] mine = dll.GetType("Torchship.CoolantParts", true).GetNestedType("BackToBack", BindingFlags.NonPublic).GetMethod("Postfix", BindingFlags.Static | BindingFlags.NonPublic).GetParameters();
        Check("the patch asks Item.CheckFit for things it has", mine.Where(p => !p.Name.StartsWith("__")).All(p => fit.GetParameters().Any(q => q.Name == p.Name && q.ParameterType == p.ParameterType)));
    }

    /// <summary>
    /// Where a cooler's tiles and points come to stand on the deck, turned all four ways, with one, two and three columns. A
    /// part two tiles deep has its middle on a tile's edge, which is where a sign or a rounding would go wrong. The lists are
    /// turned by the game's own RotateTilesCW; the sums of Item.CheckFit, Item.RotateCW, CondOwner.TLTileCoords, CondOwner.GetPos
    /// and Ship.UpdateTiles need Unity and are written out again here, as read in 1.1.0.13. The stock cooler goes through the same sums.
    /// </summary>
    private static void StandChecks(Assembly dll)
    {
        Console.WriteLine("Where a wall cooler stands, turned all four ways");
        const BindingFlags any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        MethodInfo turn = typeof(TileUtils).GetMethod("RotateTilesCW", any).MakeGenericMethod(typeof(string)), rows = dll.GetType("Torchship.CoolantModel", true).GetMethod("Tiles", any);
        Type model = dll.GetType("Torchship.MigrationModel", true), spot = dll.GetType("Torchship.MigrationModel+Spot", true);
        Func<string, JsonItemDef> item = n => DataHandler.dictItemDefs[DataHandler.dictCOs[n].strItemDef];
        // A list turned with its part: turns anticlockwise by a quarter, as the deck counts them, made of the game's clockwise ones.
        Func<string[], int, int, List<string>> turned = (list, wide, quarter) =>
        {
            List<string> l = list.ToList();
            for (int i = 0; i < (4 - quarter) % 4; i++) { int deep = l.Count / wide; l = (List<string>)turn.Invoke(null, new object[] { l, wide }); wide = deep; }
            return l;
        };
        // Every tile a part lays that mark on, or (border) asks or forbids it on.
        Func<string, string, string[], bool, double, double, int, List<string>> on = (part, mark, list, border, x, y, quarter) =>
        {
            int w = item(part).nCols, h = item(part).aSocketAdds.Length / w, b = border ? 1 : 0;
            List<string> l = turned(list, w + 2 * b, quarter), at = new List<string>();
            if (quarter % 2 == 1) { int s = w; w = h; h = s; }
            for (int i = 0; i < h + 2 * b; i++)
                for (int j = 0; j < w + 2 * b; j++)
                    if (l[i * (w + 2 * b) + j] == mark) at.Add(Tile(x - (w / 2f - 0.5f) - b + j, y + (h / 2f - 0.5f) + b - i));
            return at.OrderBy(s => s, StringComparer.Ordinal).ToList();
        };
        // CondOwner.GetPos, before it is rounded to a tile.
        Func<string, string, double, double, int, double[]> pos = (part, name, x, y, quarter) =>
        {
            string line = DataHandler.dictCOs[part].mapPoints.First(p => p.StartsWith(name + ",", StringComparison.Ordinal));
            double px = double.Parse(line.Split(',')[1]), py = double.Parse(line.Split(',')[2]);
            int rx = Cos(quarter), ry = Sin(quarter);
            return new[] { x + (rx * px - ry * py) / 16, y + (ry * px + rx * py) / 16 };
        };
        Func<IEnumerable<string>, string> text = l => string.Join(" ", l.OrderBy(s => s, StringComparer.Ordinal).ToArray());
        var starts = new[] { new[] { 10, 7 }, new[] { -12, -5 }, new[] { 0, 0 }, new[] { -1, 1 } };
        foreach (string size in new[] { "Small", "Std", "Large" })
        {
            string part = "ItmTsCooler" + size + "On";
            int w = item(part).nCols;
            List<string> wrong = new List<string>();
            for (int q = 0; q < 4; q++)
                foreach (int[] s in starts)
                {
                    int rx = Cos(q), ry = Sin(q), ux = -ry, uy = rx;
                    Action<string, bool> must = (what, ok) => { if (!ok) wrong.Add("turned " + 90 * q + " at " + s[0] + "," + s[1] + ": " + what); };
                    // The wall tiles from its left end to its right, and the row so many tiles into the room (outside if negative).
                    Func<int, IEnumerable<string>> row = into => Enumerable.Range(0, w).Select(i => Tile(s[0] + rx * i - ux * into, s[1] + ry * i - uy * into));
                    double x = s[0] + rx * (w - 1) / 2.0 - ux * 0.5, y = s[1] + ry * (w - 1) / 2.0 - uy * 0.5;
                    JsonItemDef it = item(part);
                    must("its wall row is marked in the wall", text(on(part, "TILTsCoolerAdds", it.aSocketAdds, false, x, y, q)) == text(row(0)));
                    must("its body is marked on the floor against it", text(on(part, "TILFixtureAdds", it.aSocketAdds, false, x, y, q)) == text(row(1)));
                    must("it asks for wall under its wall row alone", text(on(part, "TILWall", it.aSocketReqs, true, x, y, q)) == text(row(0)));
                    must("only its wall row may be shared", text(on(part, "TILTsCoolerForbids", it.aSocketForbids, true, x, y, q)) == text(row(0)));
                    must("clear floor under its body and in front", text(on(part, "TILObstruction", it.aSocketForbids, true, x, y, q)) == text(row(1).Concat(row(2))));
                    double[] tx = new double[w], ty = new double[w];
                    rows.Invoke(null, new object[] { x, y, rx, ry, w, 2, 0, tx, ty });
                    must("the link starts from its wall row", text(tx.Select((v, i) => Tile(v, ty[i]))) == text(row(0)));
                    int across = q % 2 == 0 ? w : 2, down = q % 2 == 0 ? 2 : w;
                    must("Ship.UpdateTiles leaves its middle where it is", Stays(x, across) && Stays(y, down));
                    double[] a = pos(part, "PowerA", x, y, q), z = pos(part, "PowerB", x, y, q), use = pos(part, "use", x, y, q), los = pos(part, "LOS", x, y, q), cold = pos(part, "Cool", x, y, q), hot = pos(part, "Heat", x, y, q);
                    must("its sockets are in the wall, at its ends", Tile(a[0], a[1]) == row(0).First() && Tile(z[0], z[1]) == row(0).Last());
                    must("it is worked from the clear floor in front of it", Tile(use[0], use[1]) == row(2).ElementAt(w / 2) && Tile(los[0], los[1]) == row(2).ElementAt(w / 2));
                    must("it cools the air its body stands in", row(1).Contains(Near(cold, 3000, 3000)));
                    must("its hot side points outside", row(-1).Contains(Near(hot, 3000, 3000)));
                    if (size != "Std") continue;
                    // Against the stock cooler it takes the place of, whose middle is in the wall, and with the radiator behind it.
                    const string stock = "ItmCooler01On", radiator = "ItmTsRadiator5w450";
                    double ox = x + ux * 0.5, oy = y + uy * 0.5;
                    foreach (string p in new[] { "use", "LOS", "PowerA", "PowerB", "Cool", "Heat" })
                    {
                        double[] ours = pos(part, p, x, y, q), theirs = pos(stock, p, ox, oy, q);
                        must(p + " is where the stock cooler's is", ours[0] == theirs[0] && ours[1] == theirs[1]);
                    }
                    must("it holds the stock cooler's wall and floor tiles", text(on(stock, "TILFixtureAdds", item(stock).aSocketAdds, false, ox, oy, q)) == text(row(0).Concat(row(1))));
                    must("it wants clear just what the stock cooler does", text(on(stock, "TILObstruction", item(stock).aSocketForbids, true, ox, oy, q)) == text(row(1).Concat(row(2))) && text(on(stock, "TILWall", item(stock).aSocketReqs, true, ox, oy, q)) == text(row(0)));
                    object at = Activator.CreateInstance(spot);
                    Action<string, object> set = (f, v) => spot.GetField(f, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(at, v);
                    set("X", ox); set("Y", oy); set("RightX", rx); set("RightY", ry);
                    Func<string, double[]> to = f => { object o = model.GetMethod(f, any).Invoke(null, new[] { at }); return new[] { (double)spot.GetField("X", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(o), (double)spot.GetField("Y", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(o) }; };
                    double[] cooler = to("Inward"), rad = to("Outward");
                    must("the swap puts it there", cooler[0] == x && cooler[1] == y);
                    must("the swap's radiator holds the stock cooler's outer row", text(on(radiator, "TILTsFinAdds", item(radiator).aSocketAdds, false, rad[0], rad[1], q)) == text(on(stock, "TILWallDecoAdds", item(stock).aSocketAdds, false, ox, oy, q)));
                    List<string> root = on(radiator, "TILTsRootAdds", item(radiator).aSocketAdds, false, rad[0], rad[1], q);
                    must("and its root just the cooler's wall tiles", text(root) == text(row(0)));
                    must("which is all it asks to be wall", text(on(radiator, "TILWall", item(radiator).aSocketReqs, true, rad[0], rad[1], q)) == text(row(0)));
                }
            Check(part + ": " + w + "x2, turned 0, 90, 180 and 270 at four places: tiles, asks, forbids, link and points where they should be" + (size == "Std" ? ", and the stock cooler's; with the swap's radiator, its tiles" : ""), wrong.Count == 0, string.Join("; ", wrong.Take(6).ToArray()));
        }
        List<string> off = new List<string>();
        for (int q = 0; q < 4; q++)
            foreach (int[] s in starts)
            {
                // The peroxide generator, by its left wall tile, with a condenser to its left; then the condenser. No middle on a tile's edge across the wall, one along it.
                int rx = Cos(q), ry = Sin(q), ux = -ry, uy = rx;
                Action<string, bool> must = (what, ok) => { if (!ok) off.Add("turned " + 90 * q + " at " + s[0] + "," + s[1] + ": " + what); };
                Func<int, int, string> t = (right, up) => Tile(s[0] + rx * right + ux * up, s[1] + ry * right + uy * up);
                Func<string, string[], bool, string, double, double, string> laid = (mark, list, border, p, px, py) => text(on(p, mark, list, border, px, py, q));
                foreach (string form in new[] { "On", "Off", "Dmg" })
                {
                    string gen = "ItmTsPeroxideGen" + form;
                    double x = s[0] + rx * 0.5, y = s[1] + ry * 0.5;
                    JsonItemDef it = item(gen);
                    must(form + ": the vent over the left tile alone, nothing over the right", laid("TILWallDecoAdds", it.aSocketAdds, false, gen, x, y) == t(0, 1) && laid("TILWallAndDeco", it.aSocketForbids, true, gen, x, y) == t(0, 1));
                    must(form + ": it holds the left wall tile and both floor tiles, not the right wall tile", laid("TILFixtureAdds", it.aSocketAdds, false, gen, x, y) == text(new[] { t(0, 0), t(0, -1), t(1, -1) }) && laid("TILFixture", it.aSocketForbids, true, gen, x, y) == t(0, 0));
                    must(form + ": it asks for wall under both, and floor under its body", laid("TILWall", it.aSocketReqs, true, gen, x, y) == text(new[] { t(0, 0), t(1, 0) }) && laid("TILFloor", it.aSocketReqs, true, gen, x, y) == text(new[] { t(0, -1), t(1, -1) }));
                    must(form + ": clear floor under its body and where it is worked; the tank's tile is left to the tank", laid("TILObstruction", it.aSocketForbids, true, gen, x, y) == text(new[] { t(0, -1), t(1, -1), t(1, -2) }));
                    must(form + ": the lists ask nothing else", it.aSocketAdds.Count(l => l == "Blank") == 2 && it.aSocketReqs.Count(l => l != "Blank") == 4 && it.aSocketForbids.Count(l => l != "Blank") == 5);
                    Func<string, string> point = n => { double[] a = pos(gen, n, x, y, q); return Tile(a[0], a[1]); };
                    must(form + ": worked from the tile in from its right one", point("use") == t(1, -2) && point("LOS") == t(1, -2));
                    if (form != "Dmg") must(form + ": its power goes to its right wall tile, which it does not claim, and which a conduit may lie in", point("PowerOutput") == t(1, 0) && item("ItmConduit00").aSocketReqs.All(l => l == "Blank") && item("ItmConduit00").aSocketForbids.All(l => l == "Blank" || l == "TILPowerConduitOff"));
                    if (form != "Dmg") must(form + ": vent and tank where they should be", point("TsVent") == t(0, 1) && point("TsFeed") == t(0, -2));
                    must(form + ": Ship.UpdateTiles leaves its middle where it is", Stays(x, q % 2 == 0 ? 2 : 3) && Stays(y, q % 2 == 0 ? 3 : 2));
                }
                double[] wx = new double[2], wy = new double[2], fx = new double[2], fy = new double[2];
                rows.Invoke(null, new object[] { s[0] + rx * 0.5, s[1] + ry * 0.5, rx, ry, 2, 3, 1, wx, wy });
                rows.Invoke(null, new object[] { s[0] + rx * 0.5, s[1] + ry * 0.5, rx, ry, 2, 3, 2, fx, fy });
                must("its rows are counted from its left", Tile(wx[0], wy[0]) == t(0, 0) && Tile(wx[1], wy[1]) == t(1, 0) && Tile(fx[0], fy[0]) == t(0, -1) && Tile(fx[1], fy[1]) == t(1, -1));
                const string cond = "ItmTsPeroxideCondOn", cooler = "ItmTsCoolerSmallOn";
                double cx = s[0] - rx - ux * 0.5, cy = s[1] - ry - uy * 0.5;
                must("a condenser goes where a small wall cooler goes, but asks nothing of the tile in front, where its oxygen vessel may stand", item(cond).aSocketAdds.SequenceEqual(item(cooler).aSocketAdds) && item(cond).aSocketReqs.SequenceEqual(item(cooler).aSocketReqs) && item(cond).aSocketForbids.Take(9).SequenceEqual(item(cooler).aSocketForbids.Take(9)) && item(cond).aSocketForbids.Skip(9).All(l => l == "Blank"));
                double[] front = pos(cond, "use", cx, cy, q);
                must("its oxygen goes to the tile in front of it, beside the tank", Tile(front[0], front[1]) == t(-1, -2));
                // An intake turned as the generator is, sharing its tank: the tank's tile is the intake's open back corner. Wall, generator, tank, intake. Its back row stands where a condenser's oxygen vessel would.
                foreach (string intake in new[] { "ItmTsPeroxideIntake", "ItmTsPeroxideIntakeOff" })
                {
                    double ix = s[0] - rx - ux * 2.5, iy = s[1] - ry - uy * 2.5;
                    string own = text(new[] { t(-2, -2), t(-1, -2), t(-2, -3), t(-1, -3), t(0, -3) });
                    must(intake + ": it feeds from the generator's tank", new[] { pos(intake, "TsFeed", ix, iy, q) }.All(a => Tile(a[0], a[1]) == t(0, -2)));
                    must(intake + ": it holds, and asks clear floor of, only its own five tiles, not the tank's", laid("TILFixtureAdds", item(intake).aSocketAdds, false, intake, ix, iy) == own && laid("TILFloor", item(intake).aSocketReqs, true, intake, ix, iy) == own && laid("TILObstruction", item(intake).aSocketForbids, true, intake, ix, iy) == own);
                    must(intake + ": Ship.UpdateTiles leaves its middle where it is", Stays(ix, q % 2 == 0 ? 3 : 2) && Stays(iy, q % 2 == 0 ? 2 : 3));
                }
            }
        Check("the peroxide generator, 2x3, a condenser at its left, or an intake sharing its tank, turned 0, 90, 180 and 270 at four places: tiles, asks, forbids and points where they should be", off.Count == 0, string.Join("; ", off.Take(6).ToArray()));
        Func<string, List<string>> marks = l => DataHandler.dictLoot[l].GetAllLootNames();
        Check("nothing shares its floor row: a radiator's root, another cooler and any other fixture are kept off it, and it off them", new[] { "TILTsRootAdds", "TILTsCoolerAdds", "TILFixtureAdds" }.All(l => marks("TILObstruction").Any(marks(l).Contains)) && marks("TILFixtureAdds").All(m => !m.StartsWith("IsTs", StringComparison.Ordinal)));
        Check("the stock rule for the floor in front keeps a wall off its face", marks("TILObstruction").Any(marks("TILWallAdds").Contains) && item("ItmWall1x1").aSocketAdds.All(l => l == "TILWallAdds"));
    }

    /// <summary>
    /// Every fitted part in the game's data, and ours, against every radiator, turned all four ways each, wherever the two
    /// touch, in both orders. A part goes on by the game's lists (Item.CheckFit) and by the mod's rule for a radiator's fins
    /// (CoolantParts.Fit, whose answers come from the mod's own code here). Then what was let onto the fins until 0.10.2.
    /// </summary>
    private static void FinChecks(Assembly dll)
    {
        Console.WriteLine("What goes onto a radiator's fins and beside its root");
        const BindingFlags any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        Type parts = dll.GetType("Torchship.CoolantParts", true), model = dll.GetType("Torchship.CoolantModel", true);
        MethodInfo turn = typeof(TileUtils).GetMethod("RotateTilesCW", any).MakeGenericMethod(typeof(string)), fixesTile = parts.GetMethod("Fixes", any), clear = model.GetMethod("Clear", any);
        // A list's marks as bits.
        List<string> known = new List<string>();
        Dictionary<string, ulong> bits = new Dictionary<string, ulong>();
        Dictionary<string, bool> fixing = new Dictionary<string, bool>();
        Func<string, ulong> mark = m => { int i = known.IndexOf(m); if (i < 0) { i = known.Count; known.Add(m); if (i > 63) throw new Exception("more than 64 marks"); } return 1UL << i; };
        Func<string, ulong> of = l =>
        {
            ulong b;
            if (l == null) return 0;
            if (!bits.TryGetValue(l, out b))
            {
                Loot loot;
                if (DataHandler.dictLoot.TryGetValue(l, out loot) && loot != null) foreach (string m in loot.GetAllLootNames()) b |= mark(m);
                bits[l] = b;
                fixing[l] = loot != null && (bool)fixesTile.Invoke(null, new object[] { loot });
            }
            return b;
        };
        ulong fixture = mark("IsFixture"), wall = mark("IsWall"), blocked = mark("IsObstruction"), floor = mark("IsFloor") | mark("IsFloorSealed"), root = mark("IsTsRootTile"), fin = mark("IsTsFinTile"), cooler = mark("IsTsCoolerTile"), deco = mark("IsWallDeco");
        Func<string, int, Shape> shape = (n, quarter) =>
        {
            JsonItemDef it = DataHandler.dictItemDefs[DataHandler.dictCOs[n].strItemDef];
            int w = it.nCols, h = it.aSocketAdds.Length / w;
            List<string> a = it.aSocketAdds.ToList(), r = (it.aSocketReqs ?? new string[0]).ToList(), f = (it.aSocketForbids ?? new string[0]).ToList();
            for (int i = 0; i < (4 - quarter) % 4; i++)
            {
                a = (List<string>)turn.Invoke(null, new object[] { a, w });
                if (r.Count > 0) r = (List<string>)turn.Invoke(null, new object[] { r, w + 2 });
                if (f.Count > 0) f = (List<string>)turn.Invoke(null, new object[] { f, w + 2 });
                int s = w; w = h; h = s;
            }
            Shape made = new Shape { W = w, H = h, Adds = a.Select(of).ToArray(), Fixes = a.Select(l => fixing[l]).ToArray(), Reqs = r.Select(of).ToArray(), Forbids = f.Select(of).ToArray(), Names = f.ToArray() };
            return made;
        };
        // Whether b goes on where a stands, on a plain hull: the wall runs along the radiator's root, with floor inside, and outside too if so asked. Alone, if there is no a.
        Func<Shape, int, int, Shape, int, int, int, bool, bool, bool> goes = (b, bx, by, a, ax, ay, quarter, deck, stockFins) =>
        {
            int ux = -Sin(quarter), uy = Cos(quarter);
            for (int y = -1; y <= b.H; y++)
                for (int x = -1; x <= b.W; x++)
                {
                    int n = (y + 1) * (b.W + 2) + x + 1, tx = bx + x, ty = by - y, away = tx * ux + ty * uy;
                    ulong tile = away == 0 ? wall | blocked | floor : away < 0 || deck ? floor : 0;
                    ulong on = 0;
                    if (a != null && tx >= ax && tx < ax + a.W && ty <= ay && ty > ay - a.H) on = a.Adds[(ay - ty) * a.W + tx - ax];
                    if (stockFins) on &= ~fin;
                    tile |= on;
                    if (n < b.Reqs.Length && (b.Reqs[n] & ~tile) != 0 || n < b.Forbids.Length && (b.Forbids[n] & tile) != 0) return false;
                    if (x < 0 || y < 0 || x == b.W || y == b.H) continue;
                    string kept = n < b.Names.Length ? b.Names[n] : null;
                    ulong other = kept == "TILTsCoolerForbids" ? root : kept == "TILTsRootForbids" ? cooler : 0;
                    if (other != 0 && !(bool)clear.Invoke(null, new object[] { (on & fixture) != 0 ? 1.0 : 0.0, (on & other) != 0 ? 1.0 : 0.0 })) return false;
                    if (b.Fixes[y * b.W + x] && (tile & fin) != 0) return false;
                }
            return true;
        };
        var fitted = DataHandler.dictCOs.Where(c => c.Value.strItemDef != null && DataHandler.dictItemDefs.ContainsKey(c.Value.strItemDef) && Has(c.Value, "IsInstalled")).Select(c => c.Key).OrderBy(n => n, StringComparer.Ordinal).ToList();
        SortedDictionary<string, bool> newly = new SortedDictionary<string, bool>(StringComparer.Ordinal), stay = new SortedDictionary<string, bool>(StringComparer.Ordinal);
        List<string> wrong = new List<string>();
        int places = 0, refusedAt = 0, besideAt = 0, freeAt = 0;
        string[] widths = { "ItmTsRadiator3w450", "ItmTsRadiator5w450", "ItmTsRadiator7w450", "ItmTsRadiator3w550", "ItmTsRadiator5w550", "ItmTsRadiator7w550" };
        var shapes = fitted.ToDictionary(n => n, n => Enumerable.Range(0, 4).Select(q => shape(n, q)).ToArray());
        Check("the 450 K and 550 K radiators of a width, whole or damaged, stand alike", Enumerable.Range(0, 3).All(i => new[] { widths[i], widths[i] + "Dmg", widths[i + 3], widths[i + 3] + "Dmg" }.All(n => Same(shapes[n][0], shapes[widths[i]][0]))));
        for (int size = 0; size < 3; size++)
            for (int q = 0; q < 4; q++)
            {
                Shape rad = shapes[widths[size]][q];
                // Its root on the wall through 0,0: the way out is up from there.
                int ux = -Sin(q), uy = Cos(q), rx = Cos(q), ry = Sin(q), wide = Math.Max(rad.W, rad.H);
                int left = Math.Min(0, Math.Min(ux, Math.Min(rx * (wide - 1), rx * (wide - 1) + ux))), top = Math.Max(0, Math.Max(uy, Math.Max(ry * (wide - 1), ry * (wide - 1) + uy)));
                if (!goes(rad, left, top, null, 0, 0, q, false, false)) wrong.Add(widths[size] + " turned " + 90 * q + " does not stand on a plain hull");
                foreach (string n in fitted)
                    for (int turned = 0; turned < 4; turned++)
                    {
                        Shape it = shapes[n][turned];
                        for (int y = top - rad.H; y <= top + it.H; y++)
                            for (int x = left - it.W; x <= left + rad.W; x++)
                                foreach (bool deck in new[] { false, true })
                                {
                                    bool touches = false, onFin = false, light = false, ends = false;
                                    for (int j = 0; j < it.H; j++)
                                        for (int i = 0; i < it.W; i++)
                                        {
                                            int tx = x + i - left, ty = top - (y - j);
                                            if (tx < 0 || ty < 0 || tx >= rad.W || ty >= rad.H) continue;
                                            ulong mine = it.Adds[j * it.W + i], its = rad.Adds[ty * rad.W + tx];
                                            if (mine == 0) continue;
                                            if ((its & fin) != 0) { if ((mine & (fixture | blocked | wall | deco)) != 0) onFin = true; else light = true; }
                                            else if (its == 0) ends = true;
                                            else touches = true;
                                        }
                                    if (!touches && !onFin && !light && !ends) continue;
                                    if (!goes(it, x, y, null, 0, 0, q, deck, false)) continue;       // it cannot stand there without the radiator either
                                    places++;
                                    bool after = goes(it, x, y, rad, left, top, q, deck, false), before = goes(rad, left, top, it, x, y, q, deck, false);
                                    string where = n + " turned " + 90 * turned + " at " + x + "," + y + " by " + widths[size] + " turned " + 90 * q;
                                    if (onFin)
                                    {
                                        refusedAt++;
                                        if (after || before) wrong.Add(where + ": let onto the fins" + (after ? ", last" : "") + (before ? ", first" : ""));
                                        if (goes(it, x, y, StockFins(rad, fin), left, top, q, deck, true)) newly[n] = true;
                                    }
                                    else if (light && !touches)
                                    {
                                        freeAt++;
                                        stay[n] = true;
                                        if (before != after || !after) { if (!BlockedNearby(it, x, y, rad, left, top, fin, deco)) wrong.Add(where + ": a lamp, conduit or the like, and refused"); }
                                    }
                                    else if (ends && !touches)
                                    {
                                        besideAt++;
                                        if ((!after || !before) && !BlockedNearby(it, x, y, rad, left, top, fin, deco)) wrong.Add(where + ": only over the end of its wall row, and refused" + (after ? "" : " last") + (before ? "" : " first"));
                                    }
                                }
                    }
            }
        Console.WriteLine("  " + fitted.Count + " fitted forms, three widths of radiator, four turns of each: " + places + " places they touch, " + refusedAt + " with something fixed on the fins, " + besideAt + " over the end wall tiles alone, " + freeAt + " with nothing fixed on the fins");
        Check("every part that would fix something on the fins is refused, whichever is fitted first; over the end wall tiles alone, and with lamps and conduit, none is", wrong.Count == 0 && refusedAt > 10000 && besideAt > 1000 && freeAt > 1000, wrong.Count + ": " + string.Join("; ", wrong.Take(8).ToArray()));
        Func<IEnumerable<string>, string> kinds = l => string.Join(", ", l.Select(n => new Regex("(Off|On|OnG|OnR|OnY|Dmg|Dmg0\\d|Closed|Open|Locked|Custom|Batt|Ignition|Stuck)+$").Replace(n.Substring(3), "")).Distinct().ToArray());
        Console.WriteLine("  Let onto the fins until now by its own lists, and refused now: " + kinds(newly.Keys));
        Console.WriteLine("  Let onto them still: " + kinds(stay.Keys));
        Check("the guns, thruster clusters and air pumps that stock lets onto a radiator's fins are among those refused now, no lamp or conduit is", new[] { "ItmShipWeaponPDC02", "ItmAirPump02OnG", "ItmRCSCluster01" }.All(newly.ContainsKey) && !newly.Keys.Any(n => n.StartsWith("ItmLit") || n.StartsWith("ItmConduit")) && stay.Keys.Any(n => n.StartsWith("ItmLit")) && stay.ContainsKey("ItmConduit00"));

        // The link starts from what a part claims in the wall: the mod's own figures for that against the lists.
        var kinds2 = (System.Collections.IDictionary)parts.GetField("Fitted", any).GetValue(null);
        List<string> off = new List<string>();
        foreach (System.Collections.DictionaryEntry k in kinds2)
        {
            Func<string, int> num = f => (int)k.Value.GetType().GetField(f, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(k.Value);
            Shape s = shapes[(string)k.Key][0];
            int w = num("W"), row = num("WallRow"), claims = num("WallW");
            for (int i = 0; i < w; i++) if ((s.Adds[row * w + i] & fixture) != 0 != (i >= (w - claims) / 2 && i < (w + claims) / 2)) off.Add(k.Key + " " + i);
        }
        Check("a link starts from just the wall tiles a part claims: " + kinds2.Count + " fitted forms", off.Count == 0 && kinds2.Count > 20, string.Join(", ", off.ToArray()));

        // Back to back: each cooler slid along the wall under each radiator, its wall row on the root's.
        List<string> pairs = new List<string>();
        bool pair = true;
        for (int size = 0; size < 3; size++)
            foreach (string c in new[] { "Small", "Std", "Large" })
                for (int q = 0; q < 4; q++)
                {
                    int ux = -Sin(q), uy = Cos(q), rx = Cos(q), ry = Sin(q), shared = 0, lean = int.MaxValue;
                    Shape rad = shapes[widths[size]][q], it = shapes["ItmTsCooler" + c + "On"][q];
                    int wide = Math.Max(rad.W, rad.H), cw = c == "Small" ? 1 : c == "Std" ? 2 : 3;
                    // The corner of a part whose first wall tile is at that place along the wall, reaching out (or in) by one.
                    Func<int, int, int, int[]> corner = (first, width, way) => new[] { Math.Min(0, way * ux) + Math.Min(rx * first, rx * (first + width - 1)), Math.Max(0, way * uy) + Math.Max(ry * first, ry * (first + width - 1)) };
                    int[] r = corner(0, wide, 1);
                    for (int first = -cw; first <= wide; first++)
                    {
                        int[] k = corner(first, cw, -1);
                        int on = Enumerable.Range(first, cw).Count(t => t >= 1 && t <= wide - 2);
                        bool last = goes(it, k[0], k[1], rad, r[0], r[1], q, false, false), before = goes(rad, r[0], r[1], it, k[0], k[1], q, false, false);
                        pair &= last && before;
                        if (on > 0) { shared++; lean = Math.Min(lean, Math.Abs(2 * first + cw - wide)); }
                    }
                    pair &= shared == cw + wide - 3;
                    if (q == 0) pairs.Add(c + " with " + wide + " wide: " + shared + " places, " + (lean == 0 ? "in line" : "half a tile off"));
                }
        Check("every cooler goes behind every radiator anywhere along it, whichever is first, and can be back to back with it", pair, string.Join("; ", pairs.ToArray()));
        Console.WriteLine("  " + string.Join("; ", pairs.ToArray()));

        // On a ship: a stock cooler turned 90 at -27,-25.5, with a CIWS turned 90 at -28,-23.5 whose plain column stands on its end fin.
        Shape gun = shapes["ItmShipWeaponPDC02"][1], five = shapes["ItmTsRadiator5w450"][1], two = shapes["ItmTsCoolerStdOn"][1];
        MigrationModel.Spot was = new MigrationModel.Spot { X = -27, Y = -25.5, RightX = 0, RightY = 1 }, rs = MigrationModel.Outward(was), cs = MigrationModel.Inward(was);
        Func<Shape, double, double, int, int, ulong> lays = (s, x, y, tx, ty) =>
        {
            int i = (int)Math.Round(tx - (x - (s.W / 2.0 - 0.5))), j = (int)Math.Round(y + (s.H / 2.0 - 0.5) - ty);
            return i < 0 || j < 0 || i >= s.W || j >= s.H ? 0 : s.Adds[j * s.W + i];
        };
        Func<ulong, List<string>> text = b => known.Where((m, i) => (b & 1UL << i) != 0).ToList();
        List<MigrationModel.Under> under = new List<MigrationModel.Under>();
        List<string> clash = new List<string>();
        foreach (int tx in new[] { -28, -27 })
            foreach (int ty in tx == -28 ? new[] { -27, -26, -25, -24 } : new[] { -26, -25 })
            {
                ulong g = lays(gun, -28, -23.5, tx, ty), r = lays(five, rs.X, rs.Y, tx, ty), c = lays(two, cs.X, cs.Y, tx, ty);
                Func<ulong, double> count = m => ((g & m) != 0 ? 1 : 0) + ((r & m) != 0 ? 1 : 0) + ((c & m) != 0 ? 1 : 0);
                MigrationModel.Under u = new MigrationModel.Under { Fin = tx == -28 };
                u.Crowded = u.Fin ? MigrationModel.OnFin(count(fixture), count(blocked), count(wall), count(deco)) : MigrationModel.Others(count(fixture), count(cooler), count(root)) > 0;
                if (u.Crowded) clash.Add(tx + "," + ty);
                if (g != 0) u.Here.Add(new KeyValuePair<string, List<string>>("the gun", text(g)));
                if (c != 0) u.Here.Add(new KeyValuePair<string, List<string>>("the cooler", text(c)));
                if (((r & fin) != 0) != u.Fin || ((r & root) != 0) == u.Fin) clash.Add("not the radiator's " + tx + "," + ty);
                under.Add(u);
            }
        Check("a CIWS with its plain column on a swapped cooler's end fin: the clash is on that fin alone, and the log names the CIWS once and nothing else", string.Join(" ", clash.ToArray()) == "-28,-24" && MigrationModel.Overlaps(under, "IsTsCoolerTile") == "the gun" && lays(gun, -28, -23.5, -27, -24) != 0, string.Join(" ", clash.ToArray()) + " " + MigrationModel.Overlaps(under, "IsTsCoolerTile"));
        under.ForEach(u => u.Here.Clear());
        Check("and if nothing can be found there, it says another fitting; with nothing fixed there, nothing", MigrationModel.Overlaps(under, "IsTsCoolerTile") == "another fitting" && MigrationModel.Overlaps(under.Where(u => !u.Crowded), "IsTsCoolerTile") == null);
    }

    private sealed class Shape { internal int W, H; internal ulong[] Adds, Reqs, Forbids; internal bool[] Fixes; internal string[] Names; }

    private static bool Same(Shape a, Shape b) { return a.W == b.W && a.Adds.SequenceEqual(b.Adds) && a.Reqs.SequenceEqual(b.Reqs) && a.Forbids.SequenceEqual(b.Forbids); }

    /// <summary>The same radiator with fins marked as the stock cooler's.</summary>
    private static Shape StockFins(Shape r, ulong fin) { return new Shape { W = r.W, H = r.H, Adds = r.Adds.Select(a => a & ~fin).ToArray() }; }

    /// <summary>
    /// Whether one of the two keeps a tile clear that the other marks, by the game's lists alone: an antenna's border, or the
    /// clear floor in front of a cabinet. The stock cooler is refused there in the same way.
    /// </summary>
    private static bool BlockedNearby(Shape it, int x, int y, Shape rad, int left, int top, ulong fin, ulong deco)
    {
        Func<Shape, int, int, Shape, int, int, bool> hits = (b, bx, by, a, ax, ay) =>
        {
            for (int j = -1; j <= b.H; j++)
                for (int i = -1; i <= b.W; i++)
                {
                    int n = (j + 1) * (b.W + 2) + i + 1, tx = bx + i - ax, ty = ay - (by - j);
                    if (tx >= 0 && ty >= 0 && tx < a.W && ty < a.H && n < b.Forbids.Length && (b.Forbids[n] & a.Adds[ty * a.W + tx] & ~fin) != 0) return true;
                }
            return false;
        };
        return hits(it, x, y, rad, left, top) || hits(rad, left, top, it, x, y);
    }

    private static int Cos(int quarter) { return quarter == 0 ? 1 : quarter == 2 ? -1 : 0; }
    private static int Sin(int quarter) { return quarter == 1 ? 1 : quarter == 3 ? -1 : 0; }

    /// <summary>A tile by its middle; a place that is not one says so by its fraction.</summary>
    private static string Tile(double x, double y) { return x.ToString("0.###") + "," + y.ToString("0.###"); }

    /// <summary>Ship.GetTileIndexAtWorldCoords: the nearest tile, counted from the ship's top left corner. Half way it goes away from that corner.</summary>
    private static string Near(double[] at, double left, double top) { return Tile(MathUtils.RoundToInt((float)(at[0] + left)) - left, top - MathUtils.RoundToInt((float)(top - at[1]))); }

    /// <summary>Ship.UpdateTiles moves an odd side's middle to a whole number, and an even side's off one.</summary>
    private static bool Stays(double middle, int side) { return side % 2 != 0 ? MathUtils.RoundToInt((float)middle) == middle : middle % 1 != 0; }

    private static Ship Station(IEnumerable<string> kinds)
    {
        const BindingFlags inside = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Ship ship = Bare<Ship>();
        FieldInfo map = typeof(Ship).GetField("mapICOs", inside);
        object all = Activator.CreateInstance(map.FieldType);
        PropertyInfo item = map.FieldType.GetProperties().First(p => p.GetIndexParameters().Length == 1 && p.GetIndexParameters()[0].ParameterType == typeof(string));
        int n = 0;
        foreach (string kind in kinds) { CondOwner co = Thing(kind); co.ship = ship; item.SetValue(all, co, new object[] { "p" + n++ }); }
        map.SetValue(ship, all);
        ship.aRooms = new List<Room>();
        FieldInfo docked = typeof(Ship).GetField("aDocked", inside);
        docked.SetValue(ship, Activator.CreateInstance(docked.FieldType));
        FieldInfo state = typeof(Ship).GetField("nLoadState", inside);
        state.SetValue(ship, Ship.Loaded.Full);
        return ship;
    }

    /// <summary>Ship.AddCO and RemoveCO, as far as the lists go. asked: something asks for the lists halfway.</summary>
    private static void Put(Ship ship, string id, CondOwner co, MethodInfo tiled, MethodInfo listed, Action asked)
    {
        tiled.Invoke(null, new object[] { ship, co });
        if (asked != null) asked();
        co.ship = ship;
        Map(ship, id, co);
        listed.Invoke(null, new object[] { ship, co });
    }

    private static void Take(Ship ship, KeyValuePair<string, CondOwner> thing, MethodInfo tiled, Action asked)
    {
        tiled.Invoke(null, new object[] { ship, thing.Value });
        if (asked != null) asked();
        Map(ship, thing.Key, null);
        thing.Value.ship = null;
    }

    private static void Map(Ship ship, string id, CondOwner co)
    {
        FieldInfo map = typeof(Ship).GetField("mapICOs", BindingFlags.Instance | BindingFlags.NonPublic);
        object all = map.GetValue(ship);
        if (co == null) map.FieldType.GetMethods().First(m => m.Name == "Remove" && m.GetParameters()[0].ParameterType == typeof(string)).Invoke(all, new object[] { id });
        else map.FieldType.GetProperties().First(p => p.GetIndexParameters().Length == 1 && p.GetIndexParameters()[0].ParameterType == typeof(string)).SetValue(all, co, new object[] { id });
    }

    private static void ScanChecks(Assembly dll, string[] roots)
    {
        Console.WriteLine("Searching a whole ship for its radiators, coolant parts, sleeves, fittings, valves and hoses");
        const BindingFlags any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, own = BindingFlags.Instance | BindingFlags.NonPublic;
        Type radiators = adAspera.GetType("AdAspera.Radiators", true), kept = dll.GetType("Torchship.KeptList", true), fittings = dll.GetType("Torchship.Fittings", true);
        MethodInfo cells = radiators.GetMethod("Cells", any), tiled = adAspera.GetType("AdAspera.LayoutChangedPatch", true).GetMethod("Postfix", any), listed = adAspera.GetType("AdAspera.PartAddedPatch", true).GetMethod("Postfix", any),
            rebuilt = adAspera.GetType("AdAspera.RoomThermal", true).GetMethod("InvalidateGroup", any), on = kept.GetMethod("On", own), drop = kept.GetMethod("Drop", own);
        Func<Ship, int> layout = s => (int)radiators.GetMethod("Layout", any).Invoke(null, new object[] { s }), parts = s => (int)radiators.GetMethod("Parts", any).Invoke(null, new object[] { s });
        kept.GetMethod("Watch", any).Invoke(null, null);
        HashSet<string> watched = (HashSet<string>)radiators.GetField("Watched", any).GetValue(null);
        Check("the marks the lists go by: " + watched.Count, new[] { "IsCooler", "IsTsCoolant", "IsTsPeroxide", "IsTsSleeve", "IsTsFitting", "IsTsHoseLaid", "IsVesselWater" }.All(watched.Contains) && DataHandler.dictCTs["TIsTsReliefFitted"].aReqs.All(watched.Contains), Join(watched));
        fittings.GetMethod("Ready", any).Invoke(null, null);
        var lists = new Dictionary<string, object> {
            { "sleeves", dll.GetType("Torchship.Sleeves", true).GetField("fitted", any).GetValue(null) }, { "coolant parts", dll.GetType("Torchship.Coolant", true).GetField("parts", any).GetValue(null) },
            { "fittings", fittings.GetField("fitted", any).GetValue(null) }, { "relief valves", fittings.GetField("reliefs", any).GetValue(null) }, { "hoses", dll.GetType("Torchship.Hoses", true).GetField("laid", any).GetValue(null) },
            { "water tanks", dll.GetType("Torchship.WaterTanks", true).GetField("fitted", any).GetValue(null) } };
        Func<int> searches = () => lists.Values.Sum(l => (int)kept.GetField("Searches", own).GetValue(l));
        Func<string, Ship, List<CondOwner>> list = (l, s) => (List<CondOwner>)on.Invoke(lists[l], new object[] { s });
        Func<string, CondTrigger> test = l => (CondTrigger)kept.GetField("test", own).GetValue(lists[l]);

        Ship ship = Station(new[] { "ItmWall1x1", "ItmTsSleeve1x1OnG", "ItmTsSleeve1x1Dmg", "ItmTsSleeve1x1OffLoose" });
        layout(ship);
        // What a change does to the two numbers: "." nothing, "L" the layout alone (the links and views, no search), "P" both.
        Func<CondOwner, string> change = co =>
        {
            int l = layout(ship), p = parts(ship);
            tiled.Invoke(null, new object[] { ship, co });
            return parts(ship) != p ? "P" : layout(ship) != l ? "L" : ".";
        };
        Check("a door that opens, shuts or loses power changes nothing", new[] { "ItmDoor01Open", "ItmDoor01Closed", "ItmDoor01ClosedOn", "ItmDockSys02Open" }.All(d => change(Thing(d, "IsModeSwitching")) == "."));
        Check("  one that is put in does; so do a wall and a hatch, whose open form is no wall; none of them has the ship searched",
            change(Thing("ItmDoor01Closed")) == "L" && change(Thing("ItmWall1x1")) == "L" && change(Thing("ItmHatch01Open", "IsModeSwitching")) == "L" && change(Thing("ItmAirPump02OnG")) == "L");
        Check("a cooler, a radiator, a sleeve and a fitting have it searched, fitted or switched; so does a loose canister with a valve on it; other loose things do nothing",
            new[] { "ItmCooler01Off", "ItmTsSleeve1x1Off", "ItmTsSleeve1x1OnG", "ItmTsSplitter" }.Concat(DataHandler.dictCOs.Keys.Where(k => k.StartsWith("ItmTsRadiator") && Has(DataHandler.dictCOs[k], "IsInstalled")).Take(1)).All(k => change(Thing(k)) == "P")
            && change(Thing("ItmRTAN2Loose", DataHandler.dictCTs["TIsTsReliefFitted"].aReqs[0])) == "P" && change(Thing("ItmRTAN2Loose")) == "." && change(Thing("ItmWall1x1Loose")) == ".");

        Func<object> tiles = () => cells.Invoke(null, new object[] { ship });
        Action ask = () => { foreach (string l in lists.Keys) list(l, ship); };
        Check("the sleeves on a ship: the fitted ones", list("sleeves", ship).Count == 2);
        ask();
        object under = tiles(); int count = searches();
        change(Thing("ItmWall1x1")); change(Thing("ItmDoor01Open", "IsModeSwitching")); ask();
        Check("after a wall and a door nothing is searched again", searches() == count && ReferenceEquals(tiles(), under));
        Ship other = Station(new[] { "ItmWall1x1" });
        var docked = (Dictionary<string, Ship>)typeof(Ship).GetField("aDocked", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(other);
        docked["ship"] = ship;
        rebuilt.Invoke(null, new object[] { other }); ask();
        Check("  nor after the rooms of a ship docked to it are rebuilt", searches() == count && ReferenceEquals(tiles(), under));
        rebuilt.Invoke(null, new object[] { ship }); ask();
        Check("  but it is after its own are, once for each list", searches() == count + lists.Count && !ReferenceEquals(tiles(), under));

        // Things come and go as the game does it: its tiles first, then its list (Ship.AddCO, RemoveCO). After each change every
        // list must be what a search of the whole ship finds, as it was when each second had one.
        string valve = DataHandler.dictCTs["TIsTsReliefFitted"].aReqs[0];
        string[] kinds0 = DataHandler.dictCOs.Keys.Where(k => k.StartsWith("ItmTs", StringComparison.Ordinal)).Concat(new[] { "ItmRTAN2", "ItmRTAN2Loose", "ItmRTAN2Dmg", "ItmWall1x1", "ItmDoor01Closed", "ItmCooler01Off" }).ToArray();
        Random rnd = new Random(8);
        ship = Station(new[] { "ItmWall1x1" });
        var aboard = new List<KeyValuePair<string, CondOwner>>();
        int wrong = 0, moves = 0, steps = 4000, seen = 0;
        count = searches();
        for (int n = 0; n < steps; n++)
        {
            int what = rnd.Next(4);
            if (what == 0 && aboard.Count > 0)                      // taken off, picked up or broken up
            {
                int k = rnd.Next(aboard.Count);
                Take(ship, aboard[k], tiled, rnd.Next(2) == 0 ? ask : null);
                aboard.RemoveAt(k); moves++;
            }
            else if (what == 1 && aboard.Count > 0)                 // broken, mended or switched: another form in its place
            {
                int k = rnd.Next(aboard.Count);
                string id = aboard[k].Key;
                Take(ship, aboard[k], tiled, null);
                CondOwner co = Thing(kinds0[rnd.Next(kinds0.Length)]);
                Put(ship, id, co, tiled, listed, null);
                aboard[k] = new KeyValuePair<string, CondOwner>(id, co); moves++;
            }
            else if (what == 2 && aboard.Count > 0 && rnd.Next(4) == 0)     // a pressure valve fitted or taken off where the vessel stands (FitValve, RemoveValve)
            {
                CondOwner co = aboard[rnd.Next(aboard.Count)].Value;
                if (!co.mapConds.Remove(valve)) co.mapConds[valve] = Thing("ItmRTAN2", valve).mapConds[valve];
                drop.Invoke(lists["relief valves"], null);
            }
            else
            {
                string id = "n" + n;
                CondOwner co = rnd.Next(4) == 0 ? Thing(kinds0[rnd.Next(kinds0.Length)], rnd.Next(2) == 0 ? valve : "IsVesselWater") : Thing(kinds0[rnd.Next(kinds0.Length)]);
                Put(ship, id, co, tiled, listed, rnd.Next(2) == 0 ? ask : null);        // asked for in the middle of it, too
                aboard.Add(new KeyValuePair<string, CondOwner>(id, co)); moves++;
            }
            if (rnd.Next(3) == 0) continue;
            foreach (string l in lists.Keys)
            {
                HashSet<CondOwner> want = new HashSet<CondOwner>(ship.GetICOs1(test(l), false, false, false)), got = new HashSet<CondOwner>(list(l, ship));
                seen += want.Count;
                if (!want.SetEquals(got)) wrong++;
            }
        }
        Check("fitted, taken off, broken, switched, picked up, put down, valves on and off: " + steps + " changes, and every list is always what a whole search finds", wrong == 0 && seen > 10000, wrong + " wrong of " + seen);

        string file = roots.Select(r => Path.Combine(r, "ships/LA_MAINTENANCE_1.json")).FirstOrDefault(File.Exists);
        if (file == null) { Console.WriteLine("  (no station template in this data: cost not measured)"); return; }
        Dictionary<string, string> looks = new Dictionary<string, string>();         // most deck and wall pieces are another look of a plain one
        foreach (string f in roots.Select(r => Path.Combine(r, "cooverlays")).Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*.json")))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "\"strName\"\\s*:\\s*\"([^\"]+)\"[^{}]*?\"strCOBase\"\\s*:\\s*\"([^\"]+)\"")) looks[m.Groups[1].Value] = m.Groups[2].Value;
        List<string> kinds = new List<string>();
        foreach (Match m in Regex.Matches(File.ReadAllText(file), "\"strName\"\\s*:\\s*\"([^\"]+)\""))
        {
            string n = m.Groups[1].Value, plain;
            if (looks.TryGetValue(n, out plain)) n = plain;
            // Not its coolers: what is read off each one found needs the engine. The search passes every part either way.
            if (DataHandler.dictCOs.ContainsKey(n) && !Has(DataHandler.dictCOs[n], "IsCooler")) kinds.Add(n);
        }
        ship = Station(kinds);
        Func<Action, double> cost = a => { a(); Stopwatch w = Stopwatch.StartNew(); for (int i = 0; i < 20; i++) a(); return w.Elapsed.TotalMilliseconds / 20; };
        CondOwner door = Thing("ItmDoor01Open", "IsModeSwitching"), sleeve = Thing("ItmTsSleeve1x1OnG");
        ask(); tiles();
        double search = cost(() => { change(sleeve); list("sleeves", ship); }), keep = cost(() => { change(door); ask(); tiles(); });
        Console.WriteLine("  LA_MAINTENANCE_1, " + kinds.Count + " parts: one search " + search.ToString("0.00") + " ms; a door opening and every list asked for again " + keep.ToString("0.0000") + " ms");
        Check("on the biggest station a door costs a small part of one search", kinds.Count > 20000 && keep < search / 5, kinds.Count + " parts, " + keep + " against " + search);
    }
}
