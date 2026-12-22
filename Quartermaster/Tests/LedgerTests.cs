using System;
using System.Collections.Generic;
using System.Linq;
using Quartermaster.Model;

// The rules of Hauling/Reserve by themselves: room kept for things on their way (Torch/Ledger.cs), the spots found with it
// (Torch/Berths.cs), what is done with a thing that cannot go where it was meant to, and the note a trip leaves in a save
// (Torch/Replans.cs). No game files are needed. The same rules at work on the game's routines are in ReserveTests.cs.
internal static class LedgerTests
{
    private static int passed, failed, serial;

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) { passed++; Console.WriteLine("  pass  " + name + (detail == null ? "" : " (" + detail + ")")); }
        else { failed++; Console.WriteLine("  FAIL  " + name + (detail == null ? "" : ": " + detail)); }
    }

    private static Thing X(string def, int count = 1, int w = 1, int h = 1, int limit = 6)
    {
        return new Thing { Id = def + "#" + ++serial, Def = def, Name = def, Count = count, W = w, H = h, Limit = limit, Space = w * h };
    }

    private static Thing Rack(int w, int h, params Thing[] inside)
    {
        Thing r = X("rack");
        r.Pack = new Pack { W = w, H = h, Used = new bool[w, h], Stacking = true, Owner = r };
        int x = 0;
        foreach (Thing t in inside)
        {
            for (int i = 0; i < t.W; i++) for (int j = 0; j < t.H; j++) r.Pack.Used[x + i, j] = true;
            r.Pack.Contents.Add(t);
            r.Pack.At[t] = new[] { x, 0 };
            t.Parent = r;
            x += t.W;
        }
        return r;
    }

    /// <summary>A zone of free tiles in a row; a wide thing covers the next tile too.</summary>
    private static Ground Zone(string name, int tiles, int from = 0, string takes = null, List<Pile> piles = null, List<Thing> boxes = null)
    {
        return new Ground
        {
            Name = name, Reg = "S", Ship = "S", Tiles = Enumerable.Range(from, tiles).ToArray(), Takes = x => takes == null || x.Def == takes,
            Piles = x => piles ?? new List<Pile>(), Cells = (x, t) => x.W == 1 ? new List<int> { t } : t + 1 < from + tiles ? new List<int> { t, t + 1 } : null,
            Boxes = boxes == null ? (Func<Thing, IEnumerable<Box>>)null : x => boxes.Select(b => new Box { Id = b.Id, Thing = b })
        };
    }

    private static Claim At(string trip, Thing x, int tile, params int[] cells)
    {
        return new Claim { Trip = trip, Item = x.Id, Reg = "S", Tile = tile, Cells = cells.Length == 0 ? new List<int> { tile } : cells.ToList(), Thing = x };
    }

    private static Claim In(string trip, Thing x, Thing box) { return new Claim { Trip = trip, Item = x.Id, Box = box.Id, Thing = x }; }

    private static int Main()
    {
        Spots();
        Containers();
        Rules();
        Resting();
        Notes();
        Console.WriteLine(failed == 0 ? "All " + passed + " ledger checks passed." : failed + " of " + (passed + failed) + " ledger checks FAILED.");
        return failed == 0 ? 0 : 1;
    }

    private static void Spots()
    {
        Console.WriteLine("Ledger 1. Spots on the deck");
        RoomLedger book = new RoomLedger();
        string why;
        Thing a = X("ore", 2), b = X("web"), c = X("ore", 3);
        Berth first = new Berths(new[] { Zone("z", 2) }, book).Find(a, a.Count, out why);
        book.Take(At("A", a, first.Tile));
        Berth second = new Berths(new[] { Zone("z", 2) }, book).Find(b, 1, out why);
        Check("two haulers and one spot: the second gets the next tile", first.Tile == 0 && second.Tile == 1, first.Tile + ", " + second.Tile);
        book.Take(At("B", b, second.Tile));
        Check("... a third, of another kind, finds the zone full", new Berths(new[] { Zone("z", 2) }, book).Find(X("ice"), 1, out why) == null && why == "dest-full", why);
        Check("... the same kind shares the tile up to a full stack", new Berths(new[] { Zone("z", 2) }, book).Find(c, 4, out why).Tile == 0 && new Berths(new[] { Zone("z", 2) }, book).Find(c, 5, out why) == null);
        Check("... and the one whose spot it is does not stand in its own way", new Berths(new[] { Zone("z", 2) }, book) { Items = new[] { b.Id } }.Find(b, 1, out why).Tile == 1);
        book.Release("A", a.Id);
        Check("put down, or skipped: that room is free again", new Berths(new[] { Zone("z", 2) }, book).Find(X("ice"), 1, out why).Tile == 0);
        book.Release("B");
        Check("a trip that ends keeps nothing", book.Count == 0);

        Thing wide = X("crate", 1, 2);
        book.Take(At("A", wide, 1, 1, 2));
        Check("a wide thing keeps every tile it covers", new Berths(new[] { Zone("z", 4) }, book).Find(X("ice"), 1, out why).Tile == 0
            && new Berths(new[] { Zone("z", 3, 1) }, book).Find(X("ice"), 1, out why).Tile == 3);
        Check("... and another wide one keeps clear of it", new Berths(new[] { Zone("z", 5) }, book).Find(X("box", 1, 2), 1, out why).Tile == 3);
        book.Clear();

        List<Pile> piles = new List<Pile> { new Pile { Id = "p", Room = 4, Tile = 9 } };
        book.Take(At("A", X("ore", 3), 9));
        Berth onto = new Berths(new[] { Zone("z", 2, 0, null, piles) }, book).Find(X("ore", 2), 2, out why);
        Check("a stack in the zone is not promised more than it has room for", onto.Pile == null && onto.Tile == 0);
        Check("... what still fits goes on it", new Berths(new[] { Zone("z", 2, 0, null, piles) }, book).Find(X("ore", 1), 1, out why).Pile != null);
        Check("another ship's tile of the same number is another tile", book.Shared("T", 9, null, X("web")) == 0 && book.Shared("S", 9, null, X("web")) == -1 && book.On("S") && !book.On("T"));

        book.Clear();
        Berths again = new Berths(new[] { Zone("z", 2) }, book) { Shut = new[] { RoomLedger.At("S", 0) } };
        Check("a spot that was no good is not offered again", again.Find(X("ore"), 1, out why).Tile == 1);
        Claim one = At("A", a, 0), two = At("A", a, 1);
        book.Take(one);
        book.Take(two);
        Check("sent to a new spot, a thing lets go of the old one", book.Count == 1 && book.Of("A", a.Id).Tile == 1);
    }

    private static void Containers()
    {
        Console.WriteLine("Ledger 2. Racks and containers");
        RoomLedger book = new RoomLedger();
        string why;
        Thing rack = Rack(2, 1);
        Func<Berths> racks = () => new Berths(new[] { Zone("racks", 0, 0, null, null, new List<Thing> { rack }) }, book);
        int sent = 0;
        for (int i = 0; i < 5; i++)
        {
            Thing x = X("tool" + i, 1, 1, 1, 1);
            if (racks().Find(x, 1, out why) == null) continue;
            book.Take(In("", x, rack));
            sent++;
        }
        Check("five things for a rack with room for two: two are sent", sent == 2);
        string job = book.All("")[0].Item;
        Thing waiting = X("other", 1, 1, 1, 1);
        Check("a job's own claim is not counted against it when its trip is planned", racks().Find(waiting, 1, out why) == null && new Berths(new[] { Zone("racks", 0, 0, null, null, new List<Thing> { rack }) }, book) { Items = new[] { job } }.Find(waiting, 1, out why) != null);
        book.Clear();

        Thing half = Rack(2, 1, X("ore", 4), X("web", 1, 1, 1, 1));
        List<Thing> full = new List<Thing> { half };
        book.Take(In("A", X("ore", 2), half));
        Check("a stack in a rack is not promised twice", new Berths(new[] { Zone("r", 0, 0, null, null, full) }, book).Find(X("ore", 1), 1, out why) == null && why == "dest-full");
        book.Release("A");
        Check("... released, it is offered again", new Berths(new[] { Zone("r", 0, 0, null, null, full) }, book).Find(X("ore", 2), 2, out why).Box != null);
        Check("a two-square thing is not sent where one square is free", new Berths(new[] { Zone("r", 0, 0, null, null, new List<Thing> { Rack(2, 1, X("web", 1, 1, 1, 1)) }) }, book).Find(X("motor", 1, 2, 1, 1), 1, out why) == null);
        Check("asking changes nothing in the rack", half.Pack.Contents.Count == 2 && half.Pack.Contents[0].Count == 4 && rack.Pack.Contents.Count == 0);

        Thing bin = Rack(4, 1);
        Berths zone = new Berths(new[] { Zone("z", 1, 0, null, null, new List<Thing> { bin }), Zone("far", 3, 10) }, book);
        Check("the deck of a zone first, then a container standing in it, then the next zone",
            zone.Find(X("ore"), 1, out why).Tile == 0 && zone.Find(X("web", 1, 4), 1, out why).Box != null && zone.Find(X("ice"), 1, out why).Tile == 10);
        Check("a locked container takes nothing", !Loadout.Stows(Locked(Rack(2, 2)), new Thing[0], X("ore")));
    }

    private static Thing Locked(Thing box) { box.Pack.Locked = true; return box; }

    private static void Rules()
    {
        Console.WriteLine("Ledger 3. What is done with a thing that cannot go where it was meant to");
        bool gaveUp;
        Check("another place, if there is one", Replans.Next(Purpose.Haul, 1, true, 0, out gaveUp) == Onward.Another && !gaveUp);
        Check("none: it is set down outside", Replans.Next(Purpose.Haul, 1, false, 0, out gaveUp) == Onward.SetDown && !gaveUp);
        Check("three re-plans, then no more of them, though there is another place", Replans.Next(Purpose.Haul, 3, true, 0, out gaveUp) == Onward.Another && !gaveUp && Replans.Next(Purpose.Haul, 4, true, 0, out gaveUp) == Onward.SetDown && gaveUp);
        Check("mined ore is never set down outside", Replans.Next(Purpose.Mined, 1, false, 0, out gaveUp) == Onward.Keep && Replans.Next(Purpose.Mined, 9, true, 0, out gaveUp) == Onward.Keep && Replans.Next(Purpose.Mined, 1, true, 0, out gaveUp) == Onward.Another);
        foreach (Purpose p in new[] { Purpose.Haul, Purpose.Restock, Purpose.Mined })
            foreach (bool elsewhere in new[] { true, false })
            {
                // Everything fails, for ever.
                int tries = 0, downs = 0, walks = 0;
                Onward next;
                do
                {
                    next = Replans.Next(p, ++tries, elsewhere, downs, out gaveUp);
                    if (next == Onward.SetDown) downs++;
                    if (next != Onward.Keep) walks++;
                } while (next != Onward.Keep && walks < 100);
                Check("everything failing every time ends (" + p + (elsewhere ? ", always another place" : ", nowhere else") + ")", walks <= Replans.Most + Replans.MostDowns, walks + " more walks");
            }
        double last = 1000;
        Check("ten game minutes without anything done", !Replans.Stuck(ref last, 1599) && Replans.Stuck(ref last, 1600));
        Check("a clock that has gone back starts again", !Replans.Stuck(ref last, 10) && last == 10);
    }

    private static void Resting()
    {
        Console.WriteLine("Ledger 4. Things set down are left alone");
        Rests r = new Rests();
        r.Add("a", 1000);
        Check("for five game minutes", r.Has("a", 1000) && r.Has("a", 1299) && !r.Has("a", 1300) && !r.Has("b", 1000) && !r.Has(null, 1000));
        r.Add("a", 5000);
        Check("set down again: twice as long", r.Has("a", 5599) && !r.Has("a", 5600));
        int days = 0;
        double now = 5000;
        for (; now < 5000 + 30 * 86400; now += 60) if (!r.Has("a", now)) { r.Add("a", now); days++; }
        Check("for ever: once an hour at most", days <= 30 * 24 + 4, days + " times in thirty days");
        Check("not for longer after an older save is loaded", !r.Has("a", 100));
        r.Done("a");
        r.Add("a", now);
        Check("put away in between: five minutes again", r.Has("a", now + 299) && !r.Has("a", now + 300));
    }

    private static void Notes()
    {
        Console.WriteLine("Ledger 5. The note in a save");
        TripNote n = new TripNote { ByHand = true, Active = true };
        n.Items.Add(new TripNote.Item { Units = new List<string> { "a-1", "a-2" } });
        n.Items.Add(new TripNote.Item { Restock = true, Units = new List<string> { "b-1" } });
        n.Items.Add(new TripNote.Item());
        TripNote m = TripNote.Read(n.Write());
        Check("written and read back", m.ByHand && m.Active && m.Items.Count == 2 && !m.Items[0].Restock && m.Items[0].Units.SequenceEqual(new[] { "a-1", "a-2" }) && m.Items[1].Restock && m.Items[1].Units[0] == "b-1");
        // The game writes a map as "key,value" strings.
        Check("nothing in it that the game's own way of saving would split", n.Write().All(kv => !kv.Key.Contains(",") && !kv.Value.Contains(",") && !kv.Value.Contains("=")));
        Check("no note, or an empty or strange one, is no trip", TripNote.Read(null).Items.Count == 0 && TripNote.Read(new Dictionary<string, string>()).Items.Count == 0
            && TripNote.Read(new Dictionary<string, string> { { "things", "" } }).Items.Count == 0 && TripNote.Read(new Dictionary<string, string> { { "things", "/h//r|/" } }).Items.Count == 0);
    }
}
