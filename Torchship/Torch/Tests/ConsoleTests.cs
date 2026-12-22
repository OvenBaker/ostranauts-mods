// Fixtures for the nav console with several panels: which chip is on which panel. Run with tools/torch-tests.sh. Not part of the mod DLL.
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
        internal void Flip() { View = ConsoleModel.Next(View, Panels); Open(); }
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
        foreach (int panels in new[] { 2, 3 })
        {
            string with = panels + " panels: ";
            List<int> round = new List<int>();
            for (int i = 0, p = 1; i < 2 * panels; i++) { round.Add(p); p = ConsoleModel.Next(p, panels); }
            True(with + "the key goes through each in turn and back to 1", round.SequenceEqual(Enumerable.Range(1, panels).Concat(Enumerable.Range(1, panels))));
            True(with + "a panel number survives being written and read, and one the console has not got is not taken", Enumerable.Range(1, panels).All(p => ConsoleModel.Panel(ConsoleModel.Write(p), panels, 0) == p)
                && new[] { null, "", "0", "-1", "x", "1.5", ConsoleModel.Write(panels + 1) }.All(t => ConsoleModel.Panel(t, panels, 1) == 1 && ConsoleModel.Panel(t, panels, 0) == 0));
            True(with + "each has a layout map of its own, the first the game's", ConsoleModel.LayoutMap(1) == "NavModConfig" && Enumerable.Range(1, panels).Select(ConsoleModel.LayoutMap).Distinct().Count() == panels);

            // One, then two, then enough for every panel, then one over.
            Bench b = new Bench(panels);
            ConsoleModel.Chip first = b.Add("Map");
            True(with + "a new chip waits in the tray, on every panel", Enumerable.Range(1, panels).All(p => { b.View = p; return b.On().Length == 0 && b.Tray().Single() == first; }));
            b.View = 1; b.Close(first);
            b.Flip();
            True(with + "mounted on 1, it is neither on 2 nor in 2's tray", b.On().Length == 0 && b.Tray().Length == 0 && first.Panel == 1);
            for (int p = 2; p <= panels; p++) { ConsoleModel.Chip c = b.Add("Map"); True(with + "another chip of the kind waits to go on panel " + p, b.Tray().Single() == c); b.Close(c); b.Flip(); }
            True(with + "a chip a panel: every panel has its own and no tray has any", b.View == 1 && Enumerable.Range(1, panels).All(p => { bool ok = b.On().Length == 1 && b.On()[0].Panel == p && b.Tray().Length == 0; b.Flip(); return ok; })
                && b.Rack.Select(c => c.Panel).OrderBy(p => p).SequenceEqual(Enumerable.Range(1, panels)));
            ConsoleModel.Chip over = b.Add("Map");
            True(with + "one more than there are panels stays loose, and nothing else moves", b.On().Single() == first && over.Panel == 0 && b.Rack.Count == panels + 1);

            // The mounted one taken out or sold.
            b.Rack.Remove(first);
            True(with + "take the mounted one out and the loose one does not take its place by itself", b.On().Length == 0 && b.Tray().Single() == over);

            // Damage.
            b = new Bench(panels);
            ConsoleModel.Chip good = b.Add("Map"), bad = b.Add("Map", true);
            b.Close(bad); b.Flip(); b.Close(good);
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
                if (what == 0) b.Flip();
                else if (what == 1) { ConsoleModel.Chip c = b.Rack[rnd.Next(32)]; c.Damaged = !c.Damaged; }
                else if (what == 2) b.Rack[rnd.Next(32)].Panel = rnd.Next(panels + 2);
                else b.Close(b.Open().Where(c => rnd.Next(3) > 0).ToArray());
                b.Open();
                sound &= b.Rack.Count == 32 && all.SetEquals(b.Rack) && b.Rack.All(c => c.Panel >= 0 && c.Panel <= panels)
                    && b.Rack.Where(c => c.Panel > 0).GroupBy(c => c.Panel + c.Kind).All(g => g.Count() == 1)
                    && b.Rack.Where(c => c.Panel > 0).All(c => b.Layouts[c.Panel].ContainsKey(c.Kind));
            }
            True(with + "32 chips through 2,000 flips, breakages, bad marks and rearrangements: all there, each in one place, one of a kind a panel", sound);
        }

        float[] r = new float[4];
        True("a place is written as the game writes it, and read back", ConsoleModel.Rect(0.25, 0, 0.65, 0.8) == "0.25|0.00|0.65|0.80" && ConsoleModel.Rect("0.25|0|0.65|0.8", r) && Math.Abs(r[0] - 0.25f) < 1e-6 && r[1] == 0f && Math.Abs(r[2] - 0.65f) < 1e-6 && Math.Abs(r[3] - 0.8f) < 1e-6);
        True("nothing else is taken for one", !ConsoleModel.Rect(null, r) && !ConsoleModel.Rect("", r) && !ConsoleModel.Rect("0|0|1", r) && !ConsoleModel.Rect("0|0|a|1", r));
        True("one kind is made: two panels, 32 slots, 38,000, 650 kg", ConsoleModel.Kinds.Length == 1 && ConsoleModel.Kinds[0].Panels == 2 && ConsoleModel.Kinds[0].RackW * ConsoleModel.Kinds[0].RackH == 32 && ConsoleModel.Kinds[0].Price == 38000.0 && ConsoleModel.Kinds[0].Mass == 650.0);
    }
}
