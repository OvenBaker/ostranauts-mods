// Runs the tube's own drawing code and writes what it drew, one primitive a line, for render.py to turn into an image.
using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using Torchship;

internal sealed class Dump : ITubeSink
{
    public readonly StringWriter Out = new StringWriter(CultureInfo.InvariantCulture);
    public readonly TubeBloom Bloom = new TubeBloom();
    public static float Level(Color32 c) { float l = c.r / 255f * (c.a / 255f); return l * l; }
    public int Verts;
    public void Stroke(Vector2 a, Vector2 b, float width, Color32 c) { Verts += c.a < 100 && (b - a).magnitude < 2f ? 4 : 8; Bloom.Stroke(a.x, a.y, b.x, b.y, width, Level(c)); Out.WriteLine("S {0:0.##} {1:0.##} {2:0.##} {3:0.##} {4:0.###} {5} {6} {7} {8}", a.x, a.y, b.x, b.y, width, c.r, c.g, c.b, c.a); }
    public void Dot(Vector2 at, float radius, Color32 c) { Verts += radius < 1.5f ? 8 : 12; Bloom.Dot(at.x, at.y, radius, Level(c)); Out.WriteLine("D {0:0.##} {1:0.##} {2:0.###} {3} {4} {5} {6}", at.x, at.y, radius, c.r, c.g, c.b, c.a); }
}

internal static class Program
{
    private static readonly PlantConfig Cfg = new PlantConfig();

    private static PlantOutput[] Rows(PlantFit fit)
    {
        PlantOutput[] a = new PlantOutput[4];
        for (int i = 0; i < 4; i++) a[i] = TorchPlant.Evaluate(fit, (TorchRate)i, Cfg);
        return a;
    }

    // name, view, feeders, lasers, pumps, rate, trial, clock, bow
    private static void Scene(string dir, float w, float h, string name, int view, int f, int l, int p, TorchRate rate, bool trial, double clock, float bow, bool compare = false)
    {
        PlantFit fit = PlantFit.Stock(f, l, p);
        TubeScene s = new TubeScene { View = view, Trial = trial, Feeders = f, FeedersOn = f, Lasers = l, LasersLit = TorchPlant.Evaluate(fit, rate, Cfg).HeadsLit, Capacitors = (l + 1) / 2, Regulators = 1, Pumps = p, PumpsOn = p, Rate = rate, Rows = Rows(fit) };
        if (compare) { s.Ref = Rows(PlantFit.Stock(2, 2, 2)); s.Actual = Rows(PlantFit.Stock(2, 2, 3)); }
        TubeArt art = new TubeArt();
        art.Show(s);
        art.Gauss(bow); art.Tick(1f, true);
        art.Clock = clock; art.Flow = clock * 0.7;
        Dump dump = new Dump();
        // The game draws in panel units, two screen pixels each at 1440p: the picture is drawn that size here and the image made at twice it.
        dump.Bloom.Begin(-w / 2, -h / 2, w, h);
        art.Draw(dump, new Rect(-w / 2, -h / 2, w, h));
        dump.Bloom.Finish(1f);
        Console.WriteLine(name + ": " + dump.Verts + " mesh points (the game allows 65000)");
        Map(Path.Combine(dir, name + ".tight.pgm"), dump.Bloom.Tight, dump.Bloom.W, dump.Bloom.H);
        Map(Path.Combine(dir, name + ".wide.pgm"), dump.Bloom.Wide, dump.Bloom.Ww, dump.Bloom.Wh);
        File.WriteAllText(Path.Combine(dir, name + ".txt"), w.ToString(CultureInfo.InvariantCulture) + " " + h.ToString(CultureInfo.InvariantCulture) + "\n" + dump.Out);
    }

    private static void Map(string path, byte[] map, int w, int h)
    {
        using (FileStream f = File.Create(path))
        {
            byte[] head = System.Text.Encoding.ASCII.GetBytes("P5\n" + w + " " + h + "\n255\n");
            f.Write(head, 0, head.Length);
            for (int j = h - 1; j >= 0; j--) f.Write(map, j * w, w);       // files run top row first; the maps bottom row first
        }
    }

    private static void Main(string[] args)
    {
        string dir = args.Length > 0 ? args[0] : ".";
        float w = args.Length > 1 ? float.Parse(args[1], CultureInfo.InvariantCulture) : 709.5f, h = args.Length > 2 ? float.Parse(args[2], CultureInfo.InvariantCulture) : 249f;
        Scene(dir, w, h, "cycle-223-inject", 0, 2, 2, 3, TorchRate.Full, false, 2.18, 0f);
        Scene(dir, w, h, "cycle-223-ignite", 0, 2, 2, 3, TorchRate.Full, false, 2.40, 0f);
        Scene(dir, w, h, "cycle-223-exhaust", 0, 2, 2, 3, TorchRate.Full, false, 2.85, 0f);
        Scene(dir, w, h, "cycle-133-sim", 0, 1, 3, 3, TorchRate.Half, true, 0.40, 0f);
        Scene(dir, w, h, "cycle-245-sim", 0, 2, 4, 5, TorchRate.Full, true, 1.80, 0f);
        Scene(dir, w, h, "cycle-standby", 0, 2, 2, 2, TorchRate.Standby, false, 0.40, 0f);
        Scene(dir, w, h, "order-232", 1, 2, 3, 2, TorchRate.Full, true, 3.4, 0f);
        Scene(dir, w, h, "perf-222", 2, 2, 2, 2, TorchRate.Half, true, 0, 0f, true);
        Scene(dir, w, h, "thermal-133", 3, 1, 3, 3, TorchRate.Full, true, 0, 0f, true);
        Scene(dir, w, h, "bowed-223", 0, 2, 2, 3, TorchRate.Full, false, 2.40, 1f);
    }
}
