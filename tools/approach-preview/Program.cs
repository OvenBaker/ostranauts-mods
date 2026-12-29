// Runs the Approach View's own sums and drawing on a few approaches and writes what it laid down, one stroke a line, for render.py.
using System;
using System.Globalization;
using System.IO;
using Torchship;
using UnityEngine;

internal static class Program
{
    private sealed class Dump : ITubeSink
    {
        public readonly StringWriter Out = new StringWriter(CultureInfo.InvariantCulture);
        public int Points;
        public void Stroke(Vector2 a, Vector2 b, float width, Color32 c) { Points += 8; Out.WriteLine("S {0:0.##} {1:0.##} {2:0.##} {3:0.##} {4:0.###} {5} {6} {7} {8}", a.x, a.y, b.x, b.y, width, c.r, c.g, c.b, c.a); }
        public void Dot(Vector2 at, float radius, Color32 c) { throw new NotSupportedException(); }
    }

    private static void Main(string[] args)
    {
        // The glass's size in panel units: its share of the plate, the plate 0.15 by 0.4 of a console 1280 by 720.
        const float W = 192f * 901f / 1024f, H = 288f * 1100f / 1536f;
        foreach (ApproachCase c in ApproachCase.All)
        {
            TubePen fair = new TubePen(), bad = new TubePen();
            ApproachSheet.Write(fair, bad, ApproachModel.Read(c.Sight), c.Sight.Name, true);
            Dump d = new Dump();
            ApproachArt.Lay(d, new Rect(-W / 2f, -H / 2f, W, H), fair.Strokes, bad.Strokes, 1f);
            Console.WriteLine(c.File + ": " + d.Points + " mesh points (the game allows 65000)");
            File.WriteAllText(Path.Combine(args[0], c.File + ".txt"), W.ToString(CultureInfo.InvariantCulture) + " " + H.ToString(CultureInfo.InvariantCulture) + "|" + c.What + "\n" + d.Out);
        }
    }
}

internal sealed class ApproachCase
{
    internal string File, What;
    internal ApproachSight Sight;

    /// <summary>range, closing, crossing and bearing as they should read; the target due up the map.</summary>
    private static ApproachCase Of(string file, string what, string name, double range, double closing, double crossing, double bearing, double push, double contact = 120, double down = double.NaN, double pull = 0, double height = 0, double climb = 0)
    {
        ApproachSight s = new ApproachSight { Name = name, Dy = range + contact, Vy = closing, Vx = crossing, Facing = bearing * Math.PI / 180.0, Contact = contact, Push = push, HeightKm = height, Climb = climb };
        if (pull > 0.0) { s.Gx = pull * Math.Sin(down * Math.PI / 180.0); s.Gy = pull * Math.Cos(down * Math.PI / 180.0); }
        return new ApproachCase { File = file, What = what, Sight = s };
    }

    internal static readonly ApproachCase[] All =
    {
        Of("1-wide", "Drifting right: will pass wide", "OKLG", 8400, 96, 24, 8, 3.5),
        Of("2-late", "On line, too fast to stop", "OKLG", 8400, 260, 0.2, 0, 3.5),
        Of("3-air", "Over a planet: which way is down", "VCBR", 3200, 40, -9, -35, 11, 120, 205, 8.8, 51.3, -12),
        Of("4-good", "Lined up, slowing in time", "K-LEG", 1430, 18.5, 0.02, 0.4, 3.5),
        new ApproachCase { File = "5-none", What = "Nothing under the crosshair", Sight = new ApproachSight() },
        Of("6-far", "Leaving it", "Ganymede", 1.234e9, -4200, 310, 171, 3.5, 2.6e6),
    };
}
