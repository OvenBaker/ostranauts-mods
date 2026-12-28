// Fixtures for our nav consoles: which chip is on which panel, and where a module drawn small goes. Run with tools/torch-tests.sh. Not part of the mod DLL.
using System;
using System.Collections.Generic;
using System.Linq;
using Torchship;

internal static partial class TorchTests
{
    /// <summary>A console as the game's side of it works: a rack of chips, a layout a panel, and the panel in view.</summary>
    private sealed class Bench
    {
        internal readonly int Panels;
        internal readonly List<ConsoleModel.Chip> Rack = new List<ConsoleModel.Chip>();
        internal readonly Dictionary<string, string>[] Layouts;
        internal int View = 1;
        internal Bench(int panels) { Panels = panels; Layouts = Enumerable.Range(0, panels + 1).Select(i => new Dictionary<string, string>()).ToArray(); }

        internal ConsoleModel.Chip Add(string kind, bool damaged = false) { var c = new ConsoleModel.Chip { Kind = kind, Damaged = damaged }; Rack.Add(c); return c; }
        internal List<ConsoleModel.Chip> Open() { ConsoleModel.Settle(Rack, Panels, (p, k) => Layouts[p].ContainsKey(k)); return ConsoleModel.InView(Rack, View); }
        /// <summary>To the next panel, and after the last to the first.</summary>
        internal void Turn() { View = View % Panels + 1; Open(); }
        /// <summary>The edit tray closing with these on the panel.</summary>
        internal void Close(params ConsoleModel.Chip[] showing)
        {
            List<ConsoleModel.Chip> known = Open();
            HashSet<ConsoleModel.Chip> kept = ConsoleModel.Keep(showing);
            Layouts[View].Clear();
            foreach (ConsoleModel.Chip c in known) c.Panel = 0;
            foreach (ConsoleModel.Chip c in kept) { c.Panel = View; Layouts[View][c.Kind] = "0.00|0.00|0.25|0.40"; }
        }
        internal ConsoleModel.Chip[] Tray() { return Open().Where(c => c.Panel == 0).ToArray(); }
        internal ConsoleModel.Chip[] On() { return Open().Where(c => c.Panel == View).ToArray(); }
    }

    private static void Consoles()
    {
        Console.WriteLine("Nav console with several panels");
        foreach (int panels in new[] { 2, 3, 4 })
        {
            string with = panels + " panels: ";
            // The line, left to right: ... 3, 2, 1, Comms.
            List<int> line = new List<int> { ConsoleModel.First }, back = new List<int>();
            for (int i = 1; i < panels; i++) line.Add(ConsoleModel.Step(line.Last(), true, panels));
            for (int p = panels; p != ConsoleModel.Comms; p = ConsoleModel.Step(p, false, panels)) back.Add(p);
            True(with + "a console opens on panel 1, and left goes through the rest in order", line.SequenceEqual(Enumerable.Range(1, panels)));
            True(with + "right goes back the same way, and from panel 1 to Comms", back.SequenceEqual(Enumerable.Range(1, panels).Reverse()) && ConsoleModel.Step(1, false, panels) == ConsoleModel.Comms);
            True(with + "left on the last stays there: no way round", ConsoleModel.Step(panels, true, panels) == panels);
            True(with + "from no other panel does either way lead to Comms", Enumerable.Range(1, panels).All(p => ConsoleModel.Step(p, true, panels) != ConsoleModel.Comms && (p == 1) == (ConsoleModel.Step(p, false, panels) == ConsoleModel.Comms)));

            Dictionary<string, string> state = new Dictionary<string, string>();
            True(with + "unnamed, they are Panel 1 on", Enumerable.Range(1, panels).All(p => ConsoleModel.Name(null, p) == "Panel " + p && ConsoleModel.Name(state, p) == "Panel " + p));
            for (int p = 1; p <= panels; p++) ConsoleModel.Rename(state, p, "Post " + (char)('A' + p));
            True(with + "each keeps a name of its own", state.Count == panels && Enumerable.Range(1, panels).All(p => ConsoleModel.Name(state, p) == "Post " + (char)('A' + p)));
            ConsoleModel.Rename(state, panels, "  ");
            ConsoleModel.Rename(state, 1, "Panel 1");
            True(with + "blank, or its usual name, goes back to the usual name and keeps nothing", state.Count == panels - 2 && ConsoleModel.Name(state, panels) == "Panel " + panels && ConsoleModel.Name(state, 1) == "Panel 1");
            True(with + "a panel number survives being written and read, and one the console has not got is not taken", Enumerable.Range(1, panels).All(p => ConsoleModel.Panel(ConsoleModel.Write(p), panels, 0) == p)
                && new[] { null, "", "0", "-1", "x", "1.5", ConsoleModel.Write(panels + 1) }.All(t => ConsoleModel.Panel(t, panels, 1) == 1 && ConsoleModel.Panel(t, panels, 0) == 0));
            True(with + "each has a layout map of its own, the first the game's", ConsoleModel.LayoutMap(1) == "NavModConfig" && Enumerable.Range(1, panels).Select(ConsoleModel.LayoutMap).Distinct().Count() == panels);

            // One, then two, then enough for every panel, then one over.
            Bench b = new Bench(panels);
            ConsoleModel.Chip first = b.Add("Map");
            True(with + "a new chip waits in the tray, on every panel", Enumerable.Range(1, panels).All(p => { b.View = p; return b.On().Length == 0 && b.Tray().Single() == first; }));
            b.View = 1; b.Close(first);
            b.Turn();
            True(with + "mounted on 1, it is neither on 2 nor in 2's tray", b.On().Length == 0 && b.Tray().Length == 0 && first.Panel == 1);
            for (int p = 2; p <= panels; p++) { ConsoleModel.Chip c = b.Add("Map"); True(with + "another chip of the kind waits to go on panel " + p, b.Tray().Single() == c); b.Close(c); b.Turn(); }
            True(with + "a chip a panel: every panel has its own and no tray has any", b.View == 1 && Enumerable.Range(1, panels).All(p => { bool ok = b.On().Length == 1 && b.On()[0].Panel == p && b.Tray().Length == 0; b.Turn(); return ok; })
                && b.Rack.Select(c => c.Panel).OrderBy(p => p).SequenceEqual(Enumerable.Range(1, panels)));
            ConsoleModel.Chip over = b.Add("Map");
            True(with + "one more than there are panels stays loose, and nothing else moves", b.On().Single() == first && over.Panel == 0 && b.Rack.Count == panels + 1);

            // The mounted one taken out or sold.
            b.Rack.Remove(first);
            True(with + "take the mounted one out and the loose one does not take its place by itself", b.On().Length == 0 && b.Tray().Single() == over);

            // Damage.
            b = new Bench(panels);
            ConsoleModel.Chip good = b.Add("Map"), bad = b.Add("Map", true);
            b.Close(bad); b.Turn(); b.Close(good);
            True(with + "a damaged and a whole one, each on its own panel, stay where they were put", bad.Panel == 1 && good.Panel == 2);
            b.View = 1; good.Damaged = true; bad.Damaged = false;
            True(with + "and still do when one breaks and the other is mended", b.On().Single() == bad && good.Panel == 2);
            good.Damaged = false; bad.Damaged = true; good.Panel = 0;
            True(with + "a loose whole one never pushes a mounted damaged one off", b.On().Single() == bad && b.Tray().Single() == good);
            b.Close(bad, good);
            True(with + "both dropped on one panel: the whole one stays, the damaged one goes to the tray", b.On().Single() == good && b.Tray().Single() == bad);
            bad.Panel = 1;
            foreach (bool turned in new[] { false, true })
            {
                if (turned) { b.Rack.Reverse(); bad.Panel = good.Panel = 1; }
                b.Open();
                True(with + "two that claim one place: the whole one has it" + (turned ? ", whichever is first in the rack" : ""), good.Panel == 1 && bad.Panel == 0 && b.Rack.Count == 2);
            }

            // A layout the chips do not bear out, and the reverse.
            b = new Bench(panels);
            ConsoleModel.Chip lost = b.Add("Map"); lost.Panel = panels;
            b.Open();
            True(with + "a chip on a panel with no place for it is loose", lost.Panel == 0);
            lost.Panel = panels + 1; b.Layouts[1]["Map"] = "0.25|0.00|0.65|0.80";
            b.Open();
            True(with + "a chip on a panel the console has not got is loose, and a place no chip claims stays empty", lost.Panel == 0 && b.On().Length == 0);

            // What goes on working on the panels out of view.
            b = new Bench(panels);
            Func<string> away = () => string.Join(",", ConsoleModel.Elsewhere(b.Rack, b.View).Select(c => c.Kind + c.Panel).OrderBy(n => n, StringComparer.Ordinal).ToArray());
            ConsoleModel.Chip course = b.Add("NavModCoursePlot"), dock = b.Add("NavModMooringControl"), map = b.Add("NavModMap"), guns = b.Add("NavModWeaponsMFD");
            b.Open();
            True(with + "loose, a course plot, mooring or weapons module does nothing, as on a stock console without it", away() == "");
            b.Close(course, map);
            b.Turn();
            True(with + "a course plot left on panel 1 goes on working from panel 2, and the map, which only draws, has nothing to do", away() == "NavModCoursePlot1");
            b.Close(dock, guns);
            True(with + "nor has one on the panel in view, which works by itself", away() == "NavModCoursePlot1");
            for (int i = 1; i < panels; i++) b.Turn();
            True(with + "back on panel 1 it is the mooring and the weapons", b.View == 1 && away() == "NavModMooringControl2,NavModWeaponsMFD2");
            dock.Damaged = true;
            True(with + "a damaged one does nothing from any panel", away() == "NavModWeaponsMFD2");
            if (panels > 2)
            {
                b.View = 3; ConsoleModel.Chip second = b.Add("NavModWeaponsMFD"); b.Close(second); b.View = 1; b.Open();
                True(with + "two of a kind on two panels out of view work as one", ConsoleModel.Elsewhere(b.Rack, 1).Count(c => c.Kind == "NavModWeaponsMFD") == 1);
            }

            // A full rack, dealt out and shuffled about: never one lost, doubled or on two panels.
            Random rnd = new Random(panels);
            b = new Bench(panels);
            string[] kinds = Enumerable.Range(0, 20).Select(i => "Mod" + i).ToArray();
            for (int i = 0; i < 32; i++) b.Add(kinds[i % kinds.Length], i % 7 == 6);
            HashSet<ConsoleModel.Chip> all = new HashSet<ConsoleModel.Chip>(b.Rack);
            bool sound = true;
            for (int i = 0; i < 2000 && sound; i++)
            {
                int what = rnd.Next(4);
                if (what == 0) b.Turn();
                else if (what == 1) { ConsoleModel.Chip c = b.Rack[rnd.Next(32)]; c.Damaged = !c.Damaged; }
                else if (what == 2) b.Rack[rnd.Next(32)].Panel = rnd.Next(panels + 2);
                else b.Close(b.Open().Where(c => rnd.Next(3) > 0).ToArray());
                b.Open();
                sound &= b.Rack.Count == 32 && all.SetEquals(b.Rack) && b.Rack.All(c => c.Panel >= 0 && c.Panel <= panels)
                    && b.Rack.Where(c => c.Panel > 0).GroupBy(c => c.Panel + c.Kind).All(g => g.Count() == 1)
                    && b.Rack.Where(c => c.Panel > 0).All(c => b.Layouts[c.Panel].ContainsKey(c.Kind));
            }
            True(with + "32 chips through 2,000 changes of panel, breakages, bad marks and rearrangements: all there, each in one place, one of a kind a panel", sound);
        }

        // Course Plot out of view. The game writes the entry (thrust, or the torch lever); this looks once a frame.
        HiddenCourse hidden = new HiddenCourse();
        string entry = "False"; bool flying = false; int ended = 0;
        Action look = () => { bool said; if (hidden.Taken(bool.TryParse(entry, out said) ? said : (bool?)null, flying)) { ended++; flying = false; entry = "False"; } else entry = flying.ToString(); };
        flying = true; look(); look();
        True("opening or stepping on a course with the entry left at off: it flies on, and the entry is put right", flying && ended == 0 && entry == "True");
        entry = "False"; look();
        True("thrusting by hand, or moving the torch lever, then ends it", !flying && ended == 1 && entry == "False");
        for (int i = 0; i < 5; i++) { entry = "False"; look(); }
        True("once, however long the thrust is held", ended == 1);
        entry = "True"; look(); look();
        True("an entry left at on with no course is put right, and ends nothing", ended == 1 && entry == "False");
        flying = true; entry = "True"; look(); flying = false; look();
        True("a course that ends by itself takes the entry with it, so the ship answers the keys as it should", ended == 1 && entry == "False");
        flying = true; entry = "True"; look(); hidden.Forget(); entry = "False"; look();
        True("after a step the first look says nothing", flying && ended == 1 && entry == "True");
        entry = "False"; look();
        True("and thrust held through the step ends the course on the next", !flying && ended == 2);
        flying = true; entry = null; look(); entry = null; look();
        True("no entry at all ends nothing", flying && ended == 2 && entry == "True");

        // The torch drive out of view: why the torch was cut.
        HiddenTorch torch = new HiddenTorch();
        True("a torch found standing by, or found burning, warns of nothing", torch.See(0, false, true) == HiddenTorch.Cut.None && torch.See(0.5, true, false) == HiddenTorch.Cut.None);
        True("cut in a no-wake zone: says so, once", torch.See(0, true, true) == HiddenTorch.Cut.NoWake && torch.See(0, true, true) == HiddenTorch.Cut.None);
        torch.See(0.5, false, false);
        True("cut with the cycle safety off: says so", torch.See(0, false, false) == HiddenTorch.Cut.Safety);
        torch.See(0.5, true, false);
        True("shut down in the open with the safety on: nothing to say", torch.See(0, true, false) == HiddenTorch.Cut.None);
        True("the safety dropping out in a no-wake zone: says so", torch.See(0, false, true) == HiddenTorch.Cut.NoWake);
        torch.See(0.5, true, false); torch.Forget();
        True("after a step, a torch already out says nothing", torch.See(0, true, true) == HiddenTorch.Cut.None);

        Func<string, string, bool> cleans = (typed, name) => ConsoleModel.Clean(typed) == name && ConsoleModel.Clean(name) == name;
        True("a name is trimmed, and cut to 16 without a space left at the end", cleans("  Docking ", "Docking") && cleans("Navigation and the rest", "Navigation and t") && cleans("Fifteen letters and", "Fifteen letters") && cleans(null, "") && cleans(" \t ", ""));
        True("nothing in one can be read as a tag, a code or a line break", cleans("<b>Nav</b>", "bNav/b") && cleans("a\\nb", "anb") && cleans("a\nb\r\0c", "abc") && cleans("\u200bA\u202e", "A") && cleans("<<>>", "") && cleans("\ud83d\ude80 Go", "Go"));
        True("ordinary writing is left alone", new[] { "Ops, main", "Guns & torch", "A|B", "\"Nav\"", "Über 2" }.All(n => cleans(n, n)));
        Dictionary<string, string> odd = new Dictionary<string, string> { { "name1", "<size=900>X" }, { "name2", null } };
        True("one put in a save by hand is cleaned as it is read", ConsoleModel.Name(odd, 1) == "size=900X" && ConsoleModel.Name(odd, 2) == "Panel 2");

        float[] r = new float[4];
        True("a place is written as the game writes it, and read back", ConsoleModel.Rect(0.25, 0, 0.65, 0.8) == "0.25|0.00|0.65|0.80" && ConsoleModel.Rect("0.25|0|0.65|0.8", r) && Math.Abs(r[0] - 0.25f) < 1e-6 && r[1] == 0f && Math.Abs(r[2] - 0.65f) < 1e-6 && Math.Abs(r[3] - 0.8f) < 1e-6);
        True("nothing else is taken for one", !ConsoleModel.Rect(null, r) && !ConsoleModel.Rect("", r) && !ConsoleModel.Rect("0|0|1", r) && !ConsoleModel.Rect("0|0|a|1", r));
        ConsoleKind two = ConsoleModel.Kinds[0], tandem = ConsoleModel.Kinds[1], wide = ConsoleModel.Kinds[2];
        True("three kinds are made, each with a mark of its own", ConsoleModel.Kinds.Select(k => k.Mark).Distinct().Count() == 3 && ConsoleModel.Kinds.Length == 3 && two.Name == "TsStationNav2" && tandem.Name == "TsStationNavTandem" && wide.Name == "TsStationNavWide");
        True("the first: one seat, 3 tiles, two panels, 32 slots, 38,000, 650 kg, a quarter more power than stock", two.Seats == 1 && two.Wide == 3 && two.Panels == 2 && two.RackW * two.RackH == 32 && two.Price == 38000.0 && two.Mass == 650.0 && two.Power == 1.25);
        True("the tandem: two seats, 5 tiles, four panels, 64 slots, 72,000, 1,150 kg, twice the power", tandem.Seats == 2 && tandem.Wide == 5 && tandem.Panels == 4 && tandem.RackW * tandem.RackH == 64 && tandem.Price == 72000.0 && tandem.Mass == 1150.0 && tandem.Power == 2.0);
        True("the wide one: one seat, 3 tiles, one panel, 28 slots, 26,000, 560 kg, 2.75 kW for stock's 2.0, modules at 80% and not of Polaris's make", wide.Seats == 1 && wide.Wide == 3 && wide.Panels == 1 && wide.RackW == 7 && wide.RackH == 4 && wide.Price == 26000.0 && wide.Mass == 560.0 && wide.Power == 1.375 && wide.Drawn == 80 && !wide.Polaris && wide.Stock == null);
        True("the others draw modules at their own size, and are Polaris's", two.Drawn == 100 && tandem.Drawn == 100 && two.Polaris && tandem.Polaris);
        Seating(tandem);
        DrawnSmall();
    }

    /// <summary>A stock console's own layout, a place for every module on its panel at once: name, left, bottom, right, top.</summary>
    private const string StockLayout = "SensorsMFD 0|0|0.25|0.4;CoursePlot 0|0.4|0.15|0.8;TargetData 0.15|0.4|0.25|0.8;TimeZoom 0|0.8|0.25|1;DisplayControls 0.25|0.8|0.5|1;ControlToggle 0.5|0.8|0.6|1;"
        + "Reserves 0.6|0.8|0.75|1;Warnings 0.75|0.8|1|1;Map 0.25|0|0.65|0.8;Controls 0.65|0|0.9|0.4;EngineMode 0.9|0|1|0.4;FlightDynamics 0.65|0.4|0.9|0.6;Transponder 0.65|0.6|0.9|0.8;Diagnostics 0.9|0.4|1|0.8";

    private static void DrawnSmall()
    {
        int[] stock = { 10, 15, 20, 25, 40, 80 };
        True("every size a stock module has is whole hundredths at 80, and at 100 is its own", stock.All(n => ConsoleModel.Small(n, 80) * 5 == n * 4 && ConsoleModel.Small(n, 100) == n));
        True("at 90 the odd ones are rounded up, by no more than half a hundredth", stock.Select(n => ConsoleModel.Small(n, 90)).SequenceEqual(new[] { 9, 14, 18, 23, 36, 72 }));

        Func<List<ConsoleModel.Spot>, int, bool> sound = (l, size) => l.All(s => s.X >= 0 && s.Y >= 0 && s.X + ConsoleModel.Small(s.W, size) <= 100 && s.Y + ConsoleModel.Small(s.H, size) <= 100 && !l.Any(o => o != s && o.Over(s, size)));
        Func<List<ConsoleModel.Spot>, int, string> text = (l, size) => string.Join(";", l.OrderBy(s => s.Kind, StringComparer.Ordinal).Select(s => s.Kind + " " + ConsoleModel.Write(s, size)).ToArray());
        List<ConsoleModel.Spot> full = StockLayout.Split(';').Select(l => l.Split(' ')).Select(l => ConsoleModel.At(l[0], l[1], l[1], 100)).ToList();
        True("a stock console's layout covers its whole panel", sound(full, 100) && full.Sum(s => s.W * s.H) == 10000);
        foreach (int size in ConsoleModel.Sizes)
        {
            List<ConsoleModel.Spot> small = ConsoleModel.LayAgain(full, 100, size);
            True("laid again at " + size + ", all of it is there, inside the panel, and nothing overlaps", small.Count == full.Count && sound(small, size));
            string first = text(small, size), last = first;
            for (int i = 0; i < 200; i++)
                last = string.Join(";", last.Split(';').Select(l => l.Split(' ')).Select(l => l[0] + " " + ConsoleModel.Write(ConsoleModel.At(l[0], l[1], Usual(full, l[0]), size), size)).ToArray());
            True("  written and read back 200 times, not a hundredth of it has moved or grown", last == first);
            True("  and laid again the same way each time, whatever order the modules come in", text(ConsoleModel.LayAgain(full.AsEnumerable().Reverse(), 100, size), size) == first);
        }
        List<ConsoleModel.Spot> eighty = ConsoleModel.LayAgain(full, 100, 80);
        True("at 80 each keeps its place in proportion exactly", full.All(f => eighty.Single(s => s.Kind == f.Kind).X * 5 == f.X * 4 && eighty.Single(s => s.Kind == f.Kind).Y * 5 == f.Y * 4));
        True("and back at 100 the layout is what it was", text(ConsoleModel.LayAgain(eighty, 80, 100), 100) == text(full, 100));

        List<ConsoleModel.Spot> round = full;
        foreach (int[] step in new[] { new[] { 100, 90 }, new[] { 90, 80 }, new[] { 80, 90 }, new[] { 90, 100 } }) round = ConsoleModel.LayAgain(round, step[0], step[1]);
        True("by way of 90 as well, which rounds", text(round, 100) == text(full, 100), text(round, 100));

        // Two that touch at the right edge, drawn larger.
        Func<int, int, int, int, string, ConsoleModel.Spot> at = (x, y, w, h, kind) => new ConsoleModel.Spot { Kind = kind, X = x, Y = y, W = w, H = h };
        List<ConsoleModel.Spot> edge = ConsoleModel.LayAgain(new[] { at(80, 0, 25, 40, "big"), at(72, 0, 10, 40, "small") }, 80, 100);
        True("drawn larger, modules at the edge stay inside the panel and beside each other", edge.Count == 2 && sound(edge, 100) && edge.Single(s => s.Kind == "big").X == 75 && edge.Single(s => s.Kind == "small").X == 65, text(edge, 100));
        // A panel as full as 80 allows cannot all be drawn at 100: 30 of these fit at 80, in rows of 6, and 25 at 100, in rows of 5.
        List<ConsoleModel.Spot> tight = Enumerable.Range(0, 30).Select(i => at(i % 6 * 16, i / 6 * 16, 20, 20, "m" + i)).ToList();
        List<ConsoleModel.Spot> larger = ConsoleModel.LayAgain(tight, 80, 100);
        True("with no room for all, those there is none for are left out, and the rest are sound (" + larger.Count + " of 30)", sound(tight, 80) && sound(larger, 100) && larger.Count == 25);

        // Many arrangements at random, from any size to any other.
        System.Random dice = new System.Random(5);
        int lost = 0, unsound = 0, turned = 0, tries = 0, dropped = 0;
        for (int t = 0; t < 400; t++)
        {
            int was = ConsoleModel.Sizes[dice.Next(3)], now = ConsoleModel.Sizes[dice.Next(3)];
            List<ConsoleModel.Spot> any = new List<ConsoleModel.Spot>();
            for (int i = 0; i < 60; i++)
            {
                int w = stock[dice.Next(5)], h = stock[dice.Next(6)];
                ConsoleModel.Spot s = at(dice.Next(101 - ConsoleModel.Small(w, was)), dice.Next(101 - ConsoleModel.Small(h, was)), w, h, "m" + i);
                if (!any.Exists(o => o.Over(s, was))) any.Add(s);
            }
            List<ConsoleModel.Spot> then = ConsoleModel.LayAgain(any, was, now);
            tries++;
            if (!sound(then, now)) unsound++;
            if (now <= was && then.Count < any.Count) lost++;
            dropped += any.Count - then.Count;
            if (then.Count == any.Count && now <= was)
                foreach (ConsoleModel.Spot a in any) foreach (ConsoleModel.Spot b in any)
                {
                    if (a == b) continue;
                    // On which sides of one the other is: a pair apart both ways keeps one of the two at least.
                    Func<List<ConsoleModel.Spot>, int, bool[]> sides = (l, size) =>
                    {
                        ConsoleModel.Spot p = l.Single(s => s.Kind == a.Kind), q = l.Single(s => s.Kind == b.Kind);
                        return new[] { p.X + ConsoleModel.Small(p.W, size) <= q.X, q.X + ConsoleModel.Small(q.W, size) <= p.X, p.Y + ConsoleModel.Small(p.H, size) <= q.Y, q.Y + ConsoleModel.Small(q.H, size) <= p.Y };
                    };
                    bool[] had = sides(any, was), has = sides(then, now);
                    if (!Enumerable.Range(0, 4).Any(k => had[k] && has[k])) turned++;
                }
        }
        True(tries + " arrangements at random: none ever overlaps or leaves the panel", unsound == 0, unsound.ToString());
        True("... drawn smaller or the same, none loses a module, and what was beside, above or below another still is", lost == 0 && turned == 0, lost + " " + turned);
        Console.WriteLine("       drawn larger, " + dropped + " had no room");

        True("a module with no usual place is as large as it was saved, at any size", ConsoleModel.Write(ConsoleModel.At("x", "0.10|0.20|0.27|0.33", null, 90), 90) == "0.10|0.20|0.27|0.33" && ConsoleModel.Write(ConsoleModel.At("x", "0.10|0.20|0.27|0.33", "", 80), 80) == "0.10|0.20|0.27|0.33");
        True("one saved at another size than its own is set right, from its lower left corner", ConsoleModel.Write(ConsoleModel.At("x", "0.10|0.20|0.35|0.60", "0|0|0.25|0.4", 80), 80) == "0.10|0.20|0.30|0.52");
        True("and what is not a place gives none", ConsoleModel.At("x", "", "0|0|0.25|0.4", 80) == null);
    }
    private static string Usual(List<ConsoleModel.Spot> stock, string kind) { return ConsoleModel.Write(stock.Single(s => s.Kind == kind), 100); }

    /// <summary>A console's points turned as the game turns them (CondOwner.GetPos), in tiles from its middle.</summary>
    private static double[] Turned(string[] points, string name, int quarter)
    {
        string[] p = points.Single(l => l.StartsWith(name + ",")).Split(',');
        double x = double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture) / 16, y = double.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture) / 16;
        int c = new[] { 1, 0, -1, 0 }[quarter], s = new[] { 0, 1, 0, -1 }[quarter];
        return new[] { c * x - s * y, s * x + c * y };
    }

    private static void Seating(ConsoleKind tandem)
    {
        string[] stock = { "PowerA,0,32", "use,0,-32", "sit,0,-10" }, pts = ConsoleModel.Points(stock, tandem.Seats);
        True("a pair of points a seat, the left's the game's own, and the power in the middle", pts.SequenceEqual(new[] { "PowerA,0,32", "use,-16,-32", "use2,16,-32", "sit,-16,-10", "sit2,16,-10" }));
        string[] loose = { "use,0,-32" };
        True("one seat, or a form nobody sits at, keeps the stock points", ConsoleModel.Points(stock, 1) == stock && ConsoleModel.Points(loose, 2) == loose && ConsoleModel.Points(null, 2) == null);
        True("tiles are made wider in the middle, and the edges stay the edges", string.Join("", ConsoleModel.Widen(new[] { "a", "b", "c", "d", "e", "f" }, 3, 2)) == "abbbcdeeef" && ConsoleModel.Widen(new[] { "a", "b", "c" }, 3, 0).SequenceEqual(new[] { "a", "b", "c" }));

        True("each seat has its own Use and Sit", new[] { tandem.UseAction(1), tandem.UseAction(2), tandem.SitAction(1), tandem.SitAction(2) }.SequenceEqual(new[] { "GUITsStationNavTandemLeft", "GUITsStationNavTandemRight", "GUITsStationNavTandemLeftSit", "GUITsStationNavTandemRightSit" }));

        // Who has a seat. Each person is where they are, along a line; the seat is at 0.
        Dictionary<string, double> where = new Dictionary<string, double> { { "watch", 5 }, { "pilot", 6 }, { "gunner", 7 } };
        Func<string, string> holder = me => ConsoleModel.Holder(where.Keys, me, p => Math.Abs(where[p]));
        True("an empty seat is free for anyone", where.Keys.All(p => holder(p) == null));
        where["watch"] = 0.1;
        True("someone in it has it, for everyone but themselves", holder("pilot") == "watch" && holder("gunner") == "watch" && holder("watch") == null);
        where["gunner"] = 0.2;
        True("whoever is in it already is never told to leave, even with another there", holder("watch") == null && holder("gunner") == null && holder("pilot") != null);
        where["watch"] = where["gunner"] = 1.375;
        True("standing behind it is not being in it", holder("pilot") == null);

        Func<bool, bool, bool, string> watch = (taken, uses, right) => ConsoleModel.ForWatch(taken, uses, right).ToString();
        True("a watch has the left seat when it is free, whatever the right", watch(false, false, false) == "Free" && watch(false, false, true) == "Free");
        True("someone using the console from the left moves over if the right is free, and there is no watch if it is not", watch(true, true, false) == "MoveOver" && watch(true, true, true) == "Refused");
        True("someone in the left who is not using it is never moved", watch(true, false, false) == "Refused" && watch(true, false, true) == "Refused");

        for (int q = 0; q < 4; q++)
        {
            string with = "turned " + q * 90 + " degrees: ";
            Func<string, double[]> at = n => Turned(pts, n, q);
            Func<double[], double[], double> apart = (a, b) => Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]));
            double halfX = (q % 2 == 0 ? tandem.Wide : 3) / 2.0, halfY = (q % 2 == 0 ? 3 : tandem.Wide) / 2.0;
            Func<double[], bool> on = p => Math.Abs(p[0]) < halfX && Math.Abs(p[1]) < halfY, middle = p => Math.Abs(p[0] - Math.Round(p[0])) < 1e-9 && Math.Abs(p[1] - Math.Round(p[1])) < 1e-9;
            True(with + "both seats are on the console and both places to stand are off it, each in the middle of a tile", new[] { "sit", "sit2" }.All(n => on(at(n))) && new[] { "use", "use2" }.All(n => !on(at(n)) && middle(at(n))) && apart(at("use"), at("use2")) == 2.0);
            True(with + "each seat is as far from its place to stand as the stock one, within the 1.41 tiles the game lets a person get up over, and the other's is not", new[] { "", "2" }.All(s => Math.Abs(apart(at("sit" + s), at("use" + s)) - 1.375) < 1e-9) && apart(at("sit2"), at("use")) > 1.41);
            Func<double[], int> seat = p => ConsoleModel.SeatOf(tandem.Seats, n => apart(p, at(n)));
            True(with + "in a seat or standing behind it, that is the seat they are at", seat(at("sit")) == ConsoleModel.Left && seat(at("use")) == ConsoleModel.Left && seat(at("sit2")) == ConsoleModel.Right && seat(at("use2")) == ConsoleModel.Right);
            True(with + "the power comes in at the back, a tile behind the middle", middle(at("PowerA")) && !on(at("PowerA")) && apart(at("PowerA"), new[] { 0.0, 0.0 }) == 2.0);
        }
    }
}
