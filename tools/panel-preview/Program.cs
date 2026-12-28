// Runs the rail reactor panels' own drawing code in a set of states and writes what each laid down, for render.py to turn into images.
using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using Torchship;

internal sealed class PanelDump : IFaceSink, ITubeSink
{
    public readonly StringWriter Out = new StringWriter(CultureInfo.InvariantCulture);
    public int Quads, Points;
    public void Quad(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy, float u0, float v0, float u1, float v1, byte r, byte g, byte b, float alpha)
    {
        Quads++;
        Out.WriteLine(string.Join(" ", Array.ConvertAll(new[] { ax, ay, bx, by, cx, cy, dx, dy, u0, v0, u1, v1, r, g, b, alpha }, v => v.ToString("0.###", CultureInfo.InvariantCulture))).Insert(0, "Q "));
    }
    public void Stroke(Vector2 a, Vector2 b, float width, Color32 c) { Points += c.a < 100 && (b - a).magnitude < 2f ? 4 : 8; Out.WriteLine("S {0:0.##} {1:0.##} {2:0.##} {3:0.##} {4:0.###} {5} {6} {7} {8}", a.x, a.y, b.x, b.y, width, c.r, c.g, c.b, c.a); }
    public void Dot(Vector2 at, float radius, Color32 c) { Points += 12; Out.WriteLine("D {0:0.##} {1:0.##} {2:0.###} {3} {4} {5} {6}", at.x, at.y, radius, c.r, c.g, c.b, c.a); }
}

internal static class PanelProgram
{
    private static string sheet, dir;

    private static RailLine Line(int n, int crossing, int worn = -1, double to = 1.0)
    {
        double[] c = new double[n]; bool[] x = new bool[n];
        for (int i = 0; i < n; i++) { c[i] = i == worn ? to : 1.0; x[i] = i == crossing; }
        return RailModel.Judge(c, x, true);
    }

    // The CR-53b of the design page: 139.2 t dry, 156.6 t with full tanks and 100 t of cargo.
    private static StartScene Ship(StartScene s, double dry = 139.2, double wet = 156.6)
    {
        s.CryoWorks = s.RegulatorWorks = s.TargetWorks = s.GeneratorWorks = true; s.Pumps = 5;
        s.Helium = (wet - dry) / (1.0 + 10.0 / 3.0) * 1000.0; s.Deuterium = s.Helium * 2.0 / 3.0; s.Hours = s.Helium / 400.0; s.Tonnes = wet;
        s.Pull = s.Line.Sound ? RailModel.Thrust(RailModel.Effective(s.Line.Sections, s.Line.Worst)) / (wet * 1000.0 * TorchPlant.G0) : 0.0;
        return s;
    }

    private static void Start(string name, StartScene s, Action<StartFace> before = null)
    {
        StartFace f = new StartFace(sheet) { Now = s };
        PanelDump d = new PanelDump();
        if (before != null) before(f);
        f.Draw(d, 0f);
        d = new PanelDump();
        f.Draw(d, 0f);
        Write(name, "BnwStart", d);
    }

    private static void Engineering(string name, RailScene s, RailTrial trial = null, double after = 100.0)
    {
        RailScene show = trial != null ? trial.Scene(s) : s;
        RailTube tube = new RailTube();
        tube.Show(show, 0.0); tube.Show(show, after);
        EngineeringFace f = new EngineeringFace(sheet) { Now = show, Trial = trial ?? new RailTrial(), Flash = tube.Flash };
        PanelDump d = new PanelDump();
        f.Draw(d, 0f);
        Rect glass = new Rect(124f, 28f, 690f, 474f);
        RailTubeArt.Lay(d, glass, tube.Page, tube.Written, tube.Part, 1f);
        RailTubeArt.Lay(d, glass, tube.Moving, tube.Moving.Count, 0f, 1f);
        Write(name, "BnwEngineering", d);
    }

    private static void Write(string name, string back, PanelDump d)
    {
        Console.WriteLine(name + ": " + d.Quads + " pictures, " + d.Points + " tube mesh points (the game allows 65000)");
        File.WriteAllText(Path.Combine(dir, name + ".txt"), back + "\n" + d.Out);
    }

    private static void Main(string[] args)
    {
        if (args.Length > 2) { RingProgram.Run(args[0], args[2], args[1]); return; }
        sheet = File.ReadAllText(args[0]); dir = args[1];
        Start("start-cold", Ship(new StartScene { Line = Line(7, 3) }));
        Start("start-part", Ship(new StartScene { Line = Line(7, 3), On = true, Purge = true, Cryo = true, Coils = true, Regulator = true, Charge = true, Bore = 0.05, Chamber = 0.04, Battery1 = 0.74, Battery2 = 0.68, Load = 0.9, Charged = 0.5 }));
        Start("start-pumping", Ship(new StartScene { Line = Line(7, 3), On = true, Purge = true, Bore = 0.62, Chamber = 0.5, Battery1 = 0.78, Battery2 = 0.72, Load = 0.01 }));
        Start("start-shot", Ship(new StartScene { Line = Line(7, 3), On = true, Purge = true, Cryo = true, Coils = true, Regulator = true, Charge = true, Bore = 0.05, Chamber = 0.04, Battery1 = 0.74, Battery2 = 0.68, Load = 0.22, Charged = 1, Passed = 3.6 }));
        StartScene lit = Ship(new StartScene { Line = Line(7, 3), On = true, Purge = true, Cryo = true, Coils = true, Regulator = true, Charge = true, Target = true, Generator = true, Igniter = true, Thrust = true, Bore = 0.05, Chamber = 0.04, Battery1 = 0.8, Battery2 = 0.74, Load = 0.22, Charged = 1, Proved = true, Lit = true, Firing = true, Generating = true, CapUp = true, Trace = 1.7 });
        Start("start-thrust", lit);
        lit.Trace = 2.35; lit.SafetyOff = lit.GuardUp = true; lit.Limit = 8.0;
        Start("start-safety-off", lit);
        Start("start-worn", Ship(new StartScene { Line = Line(7, 3, 4, 0.72), On = true, Purge = true, Cryo = true, Coils = true, Regulator = true, Charge = true, Bore = 0.05, Chamber = 0.04, Battery1 = 0.74, Battery2 = 0.68, Load = 0.22, Charged = 1, Proved = true }));
        Start("start-broken", Ship(new StartScene { Line = Line(7, 3, 5, 0.0), On = true, Purge = true, Cryo = true, Coils = true, Regulator = true, Charge = true, Bore = 0.05, Chamber = 0.04, Battery1 = 0.74, Battery2 = 0.68, Load = 0.9, Charged = 5.0 / 7.0 }));
        Start("start-ten-light", Ship(new StartScene { Line = Line(10, 4), On = true, Battery1 = 0.5, Battery2 = 0.5, Charged = 0.0 }, 24.8, 70.0));
        Start("start-crossing-off-middle", Ship(new StartScene { Line = Line(8, 1), On = true, Battery1 = 0.5, Battery2 = 0.5 }));
        RailLine three = Line(3, 1);
        Start("start-three", Ship(new StartScene { Line = three, On = true, Battery1 = 0.5, Battery2 = 0.5 }));

        RailScene live = new RailScene { On = true, Lit = true, Firing = true, Proved = true, Sound = true, Worst = 1.0, Condition = Line(7, 3).Condition, Charged = new double[] { 1, 1, 1, 1, 1, 1, 1 }, Pumps = 5, Cooling = 5, Ship = 156.6, Dry = 139.2, Laden = 156.6, Trace = 4.84 };
        string[] names = { "slug", "rail", "perf", "cooling" };
        for (int v = 0; v < 4; v++) { live.View = v; Engineering("eng-" + names[v], live); }
        for (int v = 0; v < 4; v++) { live.View = v; Engineering("eng-sim-" + names[v], live, new RailTrial { Mass = 0.5, Sections = 9, Worst = 0.7, Pumps = 3 }); }
        live.View = 0; Engineering("eng-writing", live, null, 1.1);
        RailScene cold = new RailScene { Condition = Line(7, 3).Condition, Charged = new double[7], Sound = true, Worst = 1.0, Pumps = 5, Cooling = 5, Ship = 156.6, Dry = 139.2, Laden = 156.6 };
        Engineering("eng-cold", cold);
        cold.On = true; cold.Condition = Line(7, 3, 5, 0.0).Condition; cold.Worst = 0.0; cold.Sound = false;
        for (int v = 0; v < 3; v++) { cold.View = v; Engineering("eng-broken-" + names[v], cold); }
    }
}
