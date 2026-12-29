// The pictures ship brokers show of our refits: the game's own loader, with the mod's hooks in it as Harmony puts them,
// over a made-up game folder. Stood in for: the engine's making of a picture (what ours show is tested by
// tools/refit-pictures.py check), and the stock ships' pictures, which are only named. Part of AvailabilityRun.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

internal static partial class AvailabilityRun
{
    private static bool broken;         // our pictures cannot be made

    private static class PictureStubs
    {
        internal static bool Make(string ours, ref Texture2D __result)
        {
            if (broken) throw new InvalidOperationException("no picture today");
            if (torch.GetManifestResourceInfo(ours) == null) throw new FileNotFoundException(ours);
            __result = WatchTests.Alive<Texture2D>();
            return false;
        }
    }

    private static void Pictures()
    {
        Console.WriteLine("The pictures of our refits at a ship broker");
        Type ours = torch.GetType("Torchship.RefitPictures", true), variations = torch.GetType("Torchship.ShipVariations", true);
        Harmony mods = new Harmony("test.pictures"), stubs = new Harmony("test.pictures.stubs");
        stubs.Patch(ours.GetMethod("Make", Any), new HarmonyMethod(typeof(PictureStubs).GetMethod("Make", Any)));
        foreach (string t in new[] { "OfShip", "OfFile" })
        {
            string bad = null; int n = 0;
            try { n = mods.CreateClassProcessor(ours.GetNestedType(t, Any)).Patch().Count; } catch (Exception e) { bad = (e.InnerException ?? e).Message; }
            Check("Harmony fits RefitPictures." + t + " to its routine", bad == null && n == 1, bad ?? n.ToString());
        }

        System.Collections.IDictionary sets = (System.Collections.IDictionary)ours.GetProperty("Sets", Any).GetValue(null, null);
        var recipes = ((System.Collections.IEnumerable)variations.GetMethod("Read", Any).Invoke(null, new[] { variations.GetMethod("RecipeText", Any).Invoke(null, null) })).Cast<object>().ToList();
        List<string> wrong = new List<string>();
        var refits = new List<KeyValuePair<string, string>>();
        var shots = new Dictionary<string, List<string[]>>();
        foreach (object r in recipes)
        {
            string name = Of<string>(r, "Name"), from = Of<string>(r, "Base");
            refits.Add(new KeyValuePair<string, string>(name, from));
            if (!sets.Contains(name)) { wrong.Add(name + " has none"); continue; }
            shots[name] = ((System.Collections.IEnumerable)Of<object>(sets[name], "Shots")).Cast<object>().Select(s => new[] { Of<string>(s, "As"), Of<string>(s, "Ours"), Of<string>(s, "Base") }).ToList();
            if (Of<string>(sets[name], "Base") != from) wrong.Add(name + " is not from " + from);
            if (shots[name][0][0] != name || shots[name][0][1] == null) wrong.Add(name + ": the first is not the whole ship");
            foreach (string[] s in shots[name])
                if (s[1] != null ? torch.GetManifestResourceInfo(s[1]) == null : s[2] == null) wrong.Add(name + ": no picture for " + s[0]);
        }
        Check("each of the " + recipes.Count + " refits in the DLL has its list, from the right ship, the whole ship first, with every picture in the DLL", recipes.Count > 0 && wrong.Count == 0 && sets.Count == recipes.Count, string.Join("; ", wrong.ToArray()));
        if (wrong.Count > 0) return;

        string root = Path.Combine(Path.GetTempPath(), "ts-broker-pictures-" + System.Diagnostics.Process.GetCurrentProcess().Id) + "/", game = root + "game/", mod = root + "mod/";
        Dictionary<string, Texture2D> images = DataHandler.dictImages;
        List<string> paths = DataHandler.aModPaths;
        DataHandler.dictImages = new Dictionary<string, Texture2D>();
        DataHandler.aModPaths = new List<string> { mod, game };
        Action<string, string, string> put = (where, ship, room) =>
        {
            Directory.CreateDirectory(where + "images/ships/" + ship);
            File.WriteAllBytes(where + "images/ships/" + ship + "/" + room + ".png", new byte[0]);
            DataHandler.dictImages["ships/" + ship + "/" + room + ".png"] = WatchTests.Alive<Texture2D>();      // as if the game had read it
        };
        Func<string, Dictionary<string, Texture2D>> ask = ship => DataHandler.LoadPNGFolder("ships/" + ship + "/", false);
        Func<string, string, Texture2D> kept = (ship, room) => { Texture2D t; return DataHandler.dictImages.TryGetValue("ships/" + ship + "/" + room + ".png", out t) ? t : null; };
        try
        {
            string first = refits[0].Key;
            Directory.CreateDirectory(game);
            var alone = ask(first);
            Check("with the base ship's folder missing: our pictures alone, and no fault", alone.Count == shots[first].Count(s => s[1] != null) && alone.Keys.First() == first);

            foreach (string b in refits.Select(r => r.Value).Distinct())
            {
                put(game, b, b);
                foreach (string room in shots.Where(s => refits.First(r => r.Key == s.Key).Value == b).SelectMany(s => s.Value).Where(s => s[2] != null).Select(s => s[2]).Distinct()) put(game, b, room);
            }
            put(game, "Some Other Ship", "Some Other Ship");
            foreach (var r in refits)
            {
                var got = ask(r.Key);
                bool right = got.Keys.SequenceEqual(shots[r.Key].Select(s => s[0])) && shots[r.Key].All(s => got[s[0]] != null && ReferenceEquals(got[s[0]], s[1] != null ? kept(r.Key, s[0]) : kept(r.Value, s[2])));
                Check(r.Key + ": " + shots[r.Key].Count(s => s[1] != null) + " of ours, then " + shots[r.Key].Count(s => s[2] != null) + " of the " + r.Value + "'s own, all kept where the game keeps its own", right, string.Join(", ", got.Keys.ToArray()));
                if (!right) continue;
                var again = ask(r.Key);
                if (!again.Keys.SequenceEqual(got.Keys) || again.Any(p => !ReferenceEquals(p.Value, got[p.Key]))) Check("  and the same ones the next time", false);
            }
            Check("a refit's whole picture is also there by its file, as the arena's list asks for it", ReferenceEquals(DataHandler.LoadPNG("ships/" + first + "/" + first + ".png", false), ask(first)[first]));
            var stock = ask(refits[0].Value);
            Check("a stock ship keeps its own and nothing more", stock.Count == Directory.GetFiles(game + "images/ships/" + refits[0].Value).Length && stock.All(p => ReferenceEquals(p.Value, kept(refits[0].Value, p.Key))));
            Check("so does a ship we do not know, and one with no pictures still has none", ask("Some Other Ship").Count == 1 && ask("Nobody's Ship").Count == 0 && ask(first + " II").Count == 0);
            Check("names that are nearly a refit's folder are let be", DataHandler.LoadPNGFolder("ships/" + first, false).Count == 0 && DataHandler.LoadPNGFolder("ships/" + first + "/more/", false).Count == 0);

            string second = refits[1].Key;
            put(mod, second, second);
            Texture2D theirs = kept(second, second);
            var own = ask(second);
            Check("a player's own folder for a refit goes before ours, whole", own.Count == 1 && ReferenceEquals(own[second], theirs));
            Check("  and by its file", ReferenceEquals(DataHandler.LoadPNG("ships/" + second + "/" + second + ".png", false), theirs));

            broken = true;
            var before = ask(first);
            foreach (string k in before.Keys) DataHandler.dictImages.Remove("ships/" + first + "/" + k + ".png");
            var after = ask(first);
            Check("pictures already made are not made again, even if the game has let go of them", after.Count == before.Count && shots[first].Where(x => x[1] != null).All(x => ReferenceEquals(after[x[0]], before[x[0]])));
            ((System.Collections.IDictionary)ours.GetField("made", Any).GetValue(null)).Clear();
            foreach (string k in before.Keys) DataHandler.dictImages.Remove("ships/" + first + "/" + k + ".png");
            System.Reflection.FieldInfo log = torch.GetType("Torchship.Plugin", true).GetField("Log", Any);
            object loud = log.GetValue(null);
            int said = 0;
            var quiet = new BepInEx.Logging.ManualLogSource("Torchship");
            quiet.LogEvent += (o, e) => said++;
            log.SetValue(null, quiet);
            try { Check("if ours cannot be made the broker gets none, as before, and the log says so", ask(first).Count == 0 && said == 1, said.ToString()); }
            finally { log.SetValue(null, loud); }
        }
        finally
        {
            broken = false;
            DataHandler.dictImages = images; DataHandler.aModPaths = paths;
            mods.UnpatchSelf(); stubs.UnpatchSelf();
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }
}
