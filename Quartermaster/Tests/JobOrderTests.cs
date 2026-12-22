using System;
using System.Collections.Generic;
using System.Linq;
using Quartermaster.Model;

// The order crew are offered jobs in, and when a haul job is over (Torch/JobOrder.cs), checked outside the game. The search
// is a copy of the counting in the game's WorkManager.ClaimNextTask: a job that fails its first route check costs one, one
// that fails the second as well costs two, and the look ends once more than ten are counted. The case is the author's save
// of 22 Dec 2026: 21 haul jobs on cargo webs already in the haul zone, with no way to the stack the game picks for them,
// and 43 on ore outside, further off. Not run here: the hooks themselves (NearestFirst, Torch/Game/Finished.cs).
internal static class JobOrderTests
{
    private static int passed, failed;

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) { passed++; Console.WriteLine("  pass  " + name + (detail == null ? "" : " (" + detail + ")")); }
        else { failed++; Console.WriteLine("  FAIL  " + name + (detail == null ? "" : ": " + detail)); }
    }

    private sealed class Job { public string Name; public float Far; public bool Can; public double Failed; }

    private static List<Job> Save()
    {
        List<Job> jobs = new List<Job>();
        // Steps to the seven piles from the television, flood-filled over the ship in the save: 14 webs in the four nearest.
        int[] steps = { 30, 31, 32, 33, 80, 81, 81 }, count = { 4, 5, 3, 2, 3, 2, 2 };
        for (int p = 0; p < steps.Length; p++)
            for (int i = 0; i < count[p]; i++) jobs.Add(new Job { Name = "web", Far = steps[p] });
        for (int i = 0; i < 43; i++) jobs.Add(new Job { Name = "ore", Far = 100 + i, Can = true });
        return jobs;
    }

    /// <summary>One look for work at this time; what it found, or null.</summary>
    private static Job Look(List<Job> all, double now, int cost, bool failedLast)
    {
        List<Job> list = all.Where(j => now - j.Failed > 5.0).ToList();
        int[] order = JobOrder.Order(new bool[list.Count], list.Select(j => j.Far).ToArray(), list.Select(j => failedLast ? j.Failed : 0.0).ToArray());
        int tried = 0;
        foreach (int i in order)
        {
            if (tried > 10) return null;
            if (list[i].Can) return list[i];
            tried += cost;
            list[i].Failed = now;
        }
        return null;
    }

    private static int Main()
    {
        Console.WriteLine("Order of jobs:");
        foreach (int cost in new[] { 1, 2 })
        {
            string per = cost == 1 ? "one count a failure" : "two counts a failure";
            List<Job> old = Save();
            int found = 0;
            for (int i = 0; i < 20; i++) if (Look(old, 1000 + 300 * i, cost, false) != null) found++;
            Check("by distance alone, someone who looks every five minutes never gets to the ore, " + per, found == 0, found + " of 20 looks");
            List<Job> now = Save();
            int looks = 0;
            while (looks < 20) { looks++; if (Look(now, 1000 + 300 * looks, cost, true) != null) break; }
            int most = cost == 1 ? 2 : 4;
            Check("failed jobs last, they do, " + per, looks <= most, "look " + looks);
            int again = 0;
            for (int i = 0; i < 20; i++) if (Look(now, 9000 + 300 * i, cost, true) != null) again++;
            Check("and at every look after that, " + per, again == 20, again + " of 20 looks");
        }
        bool[] none = new bool[4];
        Check("nearest first among jobs not tried", JobOrder.Order(none, new[] { 9f, 2f, 5f, 2f }, new double[4]).SequenceEqual(new[] { 1, 3, 2, 0 }));
        Check("the one tried longest ago first among those that failed", JobOrder.Order(none, new[] { 9f, 2f, 5f, 1f }, new[] { 0.0, 70.0, 60.0, 80.0 }).SequenceEqual(new[] { 0, 2, 1, 3 }));
        Check("jobs given by name before all others", JobOrder.Order(new[] { false, true, false, true }, new[] { 1f, 0f, 3f, 0f }, new[] { 0.0, 50.0, 0.0, 0.0 }).SequenceEqual(new[] { 3, 1, 0, 2 }));

        bool[] last = { true, false, true, false };
        Check("rubbish after other work, however near, nearest first among itself", JobOrder.Order(none, new[] { 1f, 50f, 0f, 60f }, new double[4], last).SequenceEqual(new[] { 1, 3, 2, 0 }));
        Check("... but before what has failed, or a full zone would keep its own rubbish", JobOrder.Order(none, new[] { 9f, 1f, 8f, 2f }, new[] { 0.0, 70.0, 0.0, 60.0 }, last).SequenceEqual(new[] { 2, 0, 3, 1 }));
        Check("... and rubbish given to them by name comes first as any job does", JobOrder.Order(new[] { true, false, false, false }, new[] { 9f, 1f, 1f, 2f }, new double[4], last).SequenceEqual(new[] { 0, 1, 3, 2 }));

        bool[] first = { false, false, true, false };
        Check("loading a kept gun before other work, however far", JobOrder.Order(none, new[] { 1f, 5f, 90f, 2f }, new double[4], last, first).SequenceEqual(new[] { 2, 3, 1, 0 }));
        Check("... after a job given by name", JobOrder.Order(new[] { false, true, false, false }, new[] { 1f, 5f, 90f, 2f }, new double[4], null, first).SequenceEqual(new[] { 1, 2, 0, 3 }));
        Check("... and with the failed ones once it has failed", JobOrder.Order(none, new[] { 1f, 5f, 0f, 2f }, new[] { 0.0, 0.0, 60.0, 0.0 }, null, first).SequenceEqual(new[] { 0, 3, 1, 2 }));

        Console.WriteLine("Finished hauls:");
        Yard all = new Yard { Takes = true }, ore = new Yard { Takes = true, Kinds = 1 }, two = new Yard { Takes = true, Kinds = 2 };
        Func<Yard, Yard> at = y => { y.Here = true; return y; };
        Yard notIt = new Yard { Here = true, Kinds = 1 };
        Check("lying in the one zone, which takes everything", FinishedHaul.Already(new[] { at(all) }));
        Check("lying outside it", !FinishedHaul.Already(new[] { all }));
        Check("no zones", !FinishedHaul.Already(new Yard[0]));
        Check("in one of two zones for everything", FinishedHaul.Already(new[] { all, at(all) }));
        Check("in the zone for everything, with one for its kind elsewhere", !FinishedHaul.Already(new[] { at(all), ore }));
        Check("in the zone for its kind", FinishedHaul.Already(new[] { all, at(ore), two }));
        Check("in a zone for two kinds, with one for its kind alone elsewhere", !FinishedHaul.Already(new[] { at(two), ore }));
        Check("in a zone that does not take it", !FinishedHaul.Already(new[] { notIt, all }));
        Check("in a zone that does not take it, and no other", !FinishedHaul.Already(new[] { notIt }));
        Check("a trip that ran its course and put nothing down is left alone for a while", FinishedHaul.CameToNothing(0, null) && FinishedHaul.CameToNothing(0, "no-route"));
        Check("not one that put something down, or was called off", !FinishedHaul.CameToNothing(1, null) && !FinishedHaul.CameToNothing(0, "order") && !FinishedHaul.CameToNothing(0, "auto-off"));
        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
