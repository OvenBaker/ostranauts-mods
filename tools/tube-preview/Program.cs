// Runs the tube's own drawing code and writes what it drew, one primitive a line, for render.py to turn into an image.
using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using AdAspera.Torch;

internal sealed class Dump : ITubeSink
{
    public readonly StringWriter Out = new StringWriter(CultureInfo.InvariantCulture);
    public readonly TubeBloom Bloom = new TubeBloom();
    public static float Level(Color32 c) { float l = c.r / 255f * (c.a / 255f); return l * l; }
    public void Stroke(Vector2 a, Vector2 b, float width, Color32 c) { Bloom.Stroke(a.x, a.y, b.x, b.y, width, Level(c)); Out.WriteLine("S {0:0.##} {1:0.##} {2:0.##} {3:0.##} {4:0.###} {5} {6} {7} {8}", a.x, a.y, b.x, b.y, width, c.r, c.g, c.b, c.a); }
    public void Dot(Vector2 at, float radius, Color32 c) { Bloom.Dot(at.x, at.y, radius, Level(c)); Out.WriteLine("D {0:0.##} {1:0.##} {2:0.###} {3} {4} {5} {6}", at.x, at.y, radius, c.r, c.g, c.b, c.a); }
}

internal static class Program
{
    // name, lasers fitted/working, feeders f/w, pumps f/w, firing, rate, plume, load, late, trial, phase, bow
    private static void Scene(string dir, float w, float h, string name, int lf, int lw, int ff, int fw, int pf, int pw, bool firing, double rate, double plume, double load, bool late, bool trial, double phase, float bow)
    {
        TubeArt art = new TubeArt();
        art.Show(lf, lw, ff, fw, pf, pw, firing, rate, plume, load, late, trial);
        art.Gauss(bow); art.Tick(1f, true);
        art.Phase = phase; art.Flow = phase * 0.7;
        Dump dump = new Dump();
        // The game draws in panel units, two screen pixels each at 1440p: the picture is drawn that size here and the image made at twice it.
        dump.Bloom.Begin(-w / 2, -h / 2, w, h);
        art.Draw(dump, new Rect(-w / 2, -h / 2, w, h));
        dump.Bloom.Finish(1f);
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
        float w = args.Length > 1 ? float.Parse(args[1], CultureInfo.InvariantCulture) : 709.5f, h = args.Length > 2 ? float.Parse(args[2], CultureInfo.InvariantCulture) : 282f;
        Scene(dir, w, h, "idle-222", 2, 2, 2, 2, 2, 2, false, 0, 0, 0, false, false, 0, 0f);
        Scene(dir, w, h, "live-222-pellet", 2, 2, 2, 2, 2, 2, true, 2, 0.7, 0.83, false, false, 0.30, 0f);
        Scene(dir, w, h, "live-222-flash", 2, 2, 2, 2, 2, 2, true, 2, 0.7, 0.83, false, false, 0.50, 0f);
        Scene(dir, w, h, "live-222-after", 2, 2, 2, 2, 2, 2, true, 2, 0.7, 0.83, false, false, 0.60, 0f);
        Scene(dir, w, h, "live-222-ring", 2, 2, 2, 2, 2, 2, true, 2, 0.7, 0.83, false, false, 0.70, 0f);
        Scene(dir, w, h, "sim-322-second", 3, 3, 2, 2, 2, 2, true, 2, 0.8, 0.96, true, true, 0.655, 0f);
        Scene(dir, w, h, "bowed-222", 2, 2, 2, 2, 2, 2, true, 2, 1.0, 1.1, false, false, 0.50, 1f);
        Scene(dir, w, h, "big-845", 8, 7, 4, 3, 5, 4, true, 2.6, 1.0, 1.2, true, true, 0.50, 0f);
    }
}
