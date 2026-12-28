// The ring reactor's two panels, drawn by the mod's own code: in the states tools/ring-panels/states.mjs wrote down from the approved page, so the two can be laid side by side.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Torchship;

internal static class RingProgram
{
    private static RingState Read(string file, out bool[] lids)
    {
        Dictionary<string, double[]> v = File.ReadAllLines(file).Select(l => l.Split(' ')).Where(f => f.Length > 0 && f[0] != "").ToDictionary(f => f[0], f => f.Skip(1).Where(x => x != "").Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray());
        RingState s = new RingState();
        double[] trace = v["Trace"];
        for (int i = 0; i + 1 < trace.Length; i += 2) { s.Paper = trace[i]; s.Kelvin = trace[i + 1]; s.Mark(); }
        foreach (System.Reflection.FieldInfo f in typeof(RingState).GetFields())
        {
            double[] x;
            if (!v.TryGetValue(f.Name, out x)) continue;
            if (f.FieldType == typeof(double)) f.SetValue(s, x[0]);
            else if (f.FieldType == typeof(bool)) f.SetValue(s, x[0] != 0.0);
            else if (f.FieldType == typeof(double[])) Array.Copy(x, (double[])f.GetValue(s), x.Length);
            else if (f.FieldType == typeof(bool[])) Array.Copy(x.Select(q => q != 0.0).ToArray(), (bool[])f.GetValue(s), x.Length);
            else if (f.FieldType == typeof(RingBulge[])) for (int i = 0; i < 3; i++) ((RingBulge[])f.GetValue(s))[i] = new RingBulge { Size = x[2 * i], Shift = x[2 * i + 1] };
        }
        lids = v["Lids"].Select(q => q != 0.0).ToArray();
        return s;
    }

    private static void Glass(string file, int[] points) { byte[] b = new byte[points.Length * 4]; Buffer.BlockCopy(points, 0, b, 0, b.Length); File.WriteAllBytes(file, b); }

    // as RingManualView puts it: the strip by its top right corner, the book by its middle; places in the pictures from the top left
    private static string Book(RingFace face, RingBook book, float up)
    {
        FacePic strip = face.Find("tuck");
        string all = "SCREEN 1280 720\n";
        Func<string, float[], string> line = (pic, v) => "B " + pic + " " + string.Join(" ", v.Select(q => q.ToString("0.###", CultureInfo.InvariantCulture)).ToArray()) + "\n";
        // picture; place, size, which point of it is there (shares from its bottom left), lean; the part of the picture shown, in shares from its top left (the sheet's in points)
        if (up < 1f) all += line("RingParts", new[] { RingBook.TuckX, book.TuckTop(up), strip.Wide, strip.High, (RingBook.TuckW - strip.Left) / strip.Wide, -strip.Foot / strip.High, RingBook.TuckLean, strip.X, strip.Y, strip.X + strip.W, strip.Y + strip.H });
        if (up <= 0f) return all;
        float x, y, lean; const float strips = RingBook.Leaves / 2;
        book.Place(up, out x, out y, out lean);
        all += line("RingManualBar", new[] { x, y, RingBook.Wide, RingBook.BarH, 0.5f, (RingBook.High / 2f - RingBook.LeafH) / RingBook.BarH, lean, 0f, book.Leaf / 2 / strips, 1f, (book.Leaf / 2 + 1f) / strips });
        for (int i = 0; i < 2; i++) all += line(Path.GetFileNameWithoutExtension(RingBook.Pictures[book.Leaf + i]), new[] { x, y, RingBook.LeafW, RingBook.LeafH, 1f - i, RingBook.High / 2f / RingBook.LeafH, lean, 0f, 0f, 1f, 1f });
        return all;
    }

    internal static void Run(string sheetFile, string states, string dir)
    {
        string sheet = File.ReadAllText(sheetFile);
        foreach (string file in Directory.GetFiles(states, "*.state").OrderBy(f => f))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            bool[] lids;
            RingState s = Read(file, out lids);
            CoolingFace cooling = new CoolingFace(sheet) { S = s };
            ThrustFace ring = new ThrustFace(sheet) { S = s, LightOpen = lids[0], SafetyOpen = lids[1] };
            PanelDump film = new PanelDump(), d = new PanelDump();
            cooling.Film(film); cooling.Draw(new PanelDump(), 0f); cooling.Draw(d, 0f);
            File.WriteAllText(Path.Combine(dir, name + "-cooling.txt"), "RingCooling\n" + film.Out + d.Out);
            Console.Write(name + ": film " + film.Quads + ", cooling " + d.Quads);
            d = new PanelDump(); ring.Draw(new PanelDump(), 0f); ring.Draw(d, 0f);
            RingScope scope = new RingScope(new Random(7));
            System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 120; i++) scope.Step(s, true, s.Lit ? 1.0 : 0.0);
            Console.WriteLine(", ring " + d.Quads + " pictures, scope " + (w.Elapsed.TotalMilliseconds / 120.0).ToString("0.00") + " ms a turn" + string.Concat(cooling.Missing.Concat(ring.Missing).Select(m => " MISSING " + m).ToArray()));
            Glass(Path.Combine(dir, name + "-trace.raw"), scope.Trace); Glass(Path.Combine(dir, name + "-glow.raw"), scope.Glow);
            File.WriteAllText(Path.Combine(dir, name + "-ring.txt"), "RingPanel\nG " + name + "\n" + d.Out);
            if (name != "tuning" && name != "cooling") continue;
            // The manual over a panel, on a whole screen of 1280 by 720: tucked, half way up, up, and dragged aside with a page turned.
            bool first = name == "cooling";
            string under = File.ReadAllText(Path.Combine(dir, name + (first ? "-cooling.txt" : "-ring.txt")));
            RingBook book = new RingBook();
            Action<string, float> show = (what, up) => File.WriteAllText(Path.Combine(dir, "manual-" + name + "-" + what + ".txt"), under + Book(ring, book, up));
            show("tucked", 0f);
            book.Raise(first ? RingBook.CoolingLeaf : RingBook.RingLeaf); show("moving", 0.5f); show("up", 1f);
            book.Move(first ? 520f : -640f, 60f); book.Turn(1); show("aside", 1f);
        }
    }
}
