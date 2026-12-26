// The rail reactor's two panels: what each control does and where it is, which lamp stands for what, and the tube's pages.
// They are drawn into a list here and the list is read back by the names on the sheet of parts.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Torchship;

internal static partial class TorchTests
{
    private sealed class Laid : IFaceSink
    {
        private readonly Dictionary<string, string> at = new Dictionary<string, string>();
        public readonly Dictionary<string, float> Shows = new Dictionary<string, float>();
        public Laid(string sheet) { foreach (string l in sheet.Split('\n').Skip(1)) { string[] f = l.Split(' '); if (f.Length == 9) at[f[1] + "," + f[2]] = f[0]; } }
        public void Quad(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy, float u0, float v0, float u1, float v1, byte r, byte g, byte b, float alpha)
        {
            string name;
            if (at.TryGetValue(u0 + "," + Math.Min(v0, v1), out name)) Shows[name] = Math.Max(alpha, On(name));
        }
        public float On(string name) { float v; return Shows.TryGetValue(name, out v) ? v : 0f; }
    }

    private static string sheet;
    private static void True(string what, bool ok, string why) { True(ok ? what : what + "   (" + why + ")", ok); }
    private static Laid Face(BnwFace f, params float[] seconds)
    {
        Laid l = null;
        foreach (float s in seconds.Length > 0 ? seconds : new[] { 0f }) { l = new Laid(sheet); f.Draw(l, s); }
        return l;
    }

    private static StartScene Rail7(int broken = -1, double worn = 1.0)
    {
        RailLine line = Line(7, 3, true, broken);
        if (worn < 1.0) { line.Condition[4] = worn; line = RailModel.Judge(line.Condition, line.Crossing, true); }
        return new StartScene { Line = line, CryoWorks = true, RegulatorWorks = true, TargetWorks = true, GeneratorWorks = true, Pumps = 5, Pull = 2.05, Tonnes = 156.6 };
    }
    private static StartScene Primed(int broken = -1, double worn = 1.0)
    {
        StartScene s = Rail7(broken, worn);
        s.On = s.Purge = s.Cryo = s.Coils = s.Regulator = s.Charge = true; s.Bore = s.Chamber = 0.04;
        s.Charged = RailStart.Limit(s.Line);
        return s;
    }

    private static void RailFaceChecks()
    {
        Console.WriteLine("Rail reactor's start-up panel: controls");
        sheet = File.ReadAllText("Torchship/res/BnwParts.txt");
        StartFace f = new StartFace(sheet) { Now = Rail7() };
        Face(f);
        int[] steps = { StartFace.Bus, StartFace.Purge, StartFace.Cryo, StartFace.Coils, StartFace.Regulator, StartFace.Charge, StartFace.Shot, StartFace.Target, StartFace.Generator };
        True("the nine open controls are under their pictures, in the order they are thrown", Enumerable.Range(0, 9).All(i => f.At(58f + i * 88.5f, 276f) == steps[i]));
        True("the igniter is under its cap, the safety under its own, and THRUST stands open", f.At(854.5f, 276f) == StartFace.Cap && f.At(990f, 92f) == StartFace.Guard && f.At(1120f, 97f) == StartFace.Thrust);
        f.Now.CapUp = f.Now.GuardUp = true; Face(f);
        True("caps up, both levers can be thrown and both caps shut", f.At(854.5f, 276f) == StartFace.Ignite && f.At(854.5f, 335f) == StartFace.Cap && f.At(990f, 92f) == StartFace.Safety && f.At(990f, 145f) == StartFace.Guard);
        True("the plate between them does nothing", f.At(300f, 160f) == 0 && f.At(102f, 276f) == 0 && f.At(600f, 20f) == 0);

        Console.WriteLine("Rail reactor's start-up panel: steps and lamps");
        StartScene s = Primed();
        True("primed and charged: six steps done, the test shot next, and the igniter not ready", Enumerable.Range(0, 10).Count(s.Done) == 6 && !s.Done(6) && !s.Ready);
        s.Proved = s.Target = true;
        True("proved and with a target in, it is ready; the generator can wait", s.Ready && !s.Done(8));
        s.Charged = 0.5; True("not with the rail part charged again after the shot", !s.Ready); s.Charged = 1.0;
        s.Passed = 2.0; True("nor with the slug still in it", !s.Ready); s.Passed = -1.0;
        s.TargetWorks = false; True("nor with a target lever thrown and no feeder fitted", !s.Ready);
        Laid l = Face(new StartFace(sheet) { Now = Rail7() });
        string[] lamps = { "gen", "rough", "turbine", "standby", "ready", "thrust", "light", "rail", "crossing", "trace", "once", "breech", "target", "mhd", "coil", "pump", "core-w", "core-y", "bore", "jewel-g", "jewel-y", "jewel-r", "lens7w", "lens7g", "lens7y", "lens7r" };
        True("cold, every lamp on it is out", lamps.All(n => l.On(n) == 0f), string.Join(" ", lamps.Where(n => l.On(n) > 0f).ToArray()));
        l = Face(new StartFace(sheet) { Now = Primed(5) });
        True("a broken section six: that section red, RAIL lit, step 6 red, and no crossing complaint", l.On("lens7r") > 0.9f && l.On("rail") == 1f && l.On("jewel-r") > 0.9f && l.On("crossing") == 0f && l.On("lens7w") > 0.7f);
        s = Primed(-1, 0.72); s.Proved = true;
        l = Face(new StartFace(sheet) { Now = s });
        True("a worn section five, once proved: yellow among green, and RAIL lit", l.On("lens7y") > 0.7f && l.On("lens7g") > 0.7f && l.On("lens7r") == 0f && l.On("rail") == 1f);
        s.Proved = false; l = Face(new StartFace(sheet) { Now = s });
        True("  and not shown before the test shot has gone by it", l.On("lens7y") == 0f && l.On("rail") == 0f);
        foreach (KeyValuePair<string, RailLine> wrong in new Dictionary<string, RailLine> { { "no crossing", Line(7, -1) }, { "two", Line(7, 3, true, -1, 4) }, { "one off the middle", Line(7, 1) } })
        {
            l = Face(new StartFace(sheet) { Now = new StartScene { On = true, Line = wrong.Value } });
            True("CROSSING lights for " + wrong.Key, l.On("crossing") == 1f && l.On("rail") == 0f);
        }
        foreach (KeyValuePair<string, RailLine> wrong in new Dictionary<string, RailLine> { { "four sections", Line(4, 1) }, { "eleven", Line(11, 5) }, { "no breech", Line(7, 3, false) } })
        {
            f = new StartFace(sheet) { Now = new StartScene { On = true, Line = wrong.Value } };
            True("RAIL lights for " + wrong.Key, Face(f).On("rail") == 1f && f.Missing.Count == 0, string.Join(" ", f.Missing.ToArray()));
        }
        s = Primed(); s.Lit = s.Proved = s.Target = s.Generator = s.Generating = true;
        l = Face(new StartFace(sheet) { Now = s });
        True("lit and heavy enough: STANDBY, READY and GENERATING, TOO LIGHT out", l.On("standby") == 1f && l.On("ready") == 1f && l.On("gen") == 1f && l.On("light") == 0f && l.On("thrust") == 0f);
        s.Able = false; True("  READY waits for a core warm enough to burn, or cooled enough", Face(new StartFace(sheet) { Now = s }).On("ready") == 0f); s.Able = true;
        s.Pull = 3.2; l = Face(new StartFace(sheet) { Now = s });
        True("at 3.2 g: TOO LIGHT and not READY", l.On("light") == 1f && l.On("ready") == 0f);
        s.Limit = 8.0; l = Face(new StartFace(sheet) { Now = s });
        True("  with the safety off: READY again", l.On("light") == 0f && l.On("ready") == 1f);
        s.Firing = true; s.Limit = 3.0; s.Pull = 2.0; l = Face(new StartFace(sheet) { Now = s });
        True("under thrust: THRUST alone of the three", l.On("thrust") == 1f && l.On("standby") == 0f && l.On("ready") == 0f);
        f = new StartFace(sheet) { Now = Rail7() }; Face(f); f.Refuse(9);
        float red = 0f; for (int i = 0; i < 40; i++) red = Math.Max(red, Face(f, 0.05f).On("jewel-r"));
        True("a refused igniter reddens its lamp, for a moment", red > 0.8f && Face(f, 0.05f, 0.25f, 0.25f).On("jewel-r") == 0f);
        bool all = true;
        for (int n = 0; n <= 12; n++)
            for (int x = -1; x < n; x++)
            {
                s = new StartScene { On = true, Proved = true, Regulator = true, Purge = true, Line = Line(n, x, n % 2 == 0, n > 6 ? 2 : -1), Lit = n == 7, Firing = n == 7, CapUp = n > 5 };
                f = new StartFace(sheet) { Now = s }; Face(f, 0f, 0.1f, 0.3f); all &= f.Missing.Count == 0;
            }
        True("any rail from none to twelve sections is drawn, with every picture it asks for on the sheet", all);
        double was = -1.0; bool faster = true, struck = false; int hits = 0;
        for (double t = 0; t < 2.24; t += 0.1) { double r = StartScene.Replay(t, 7, 1.0, true, out struck); faster &= r > was; was = r; }
        for (double t = 0; t < 31.4; t += 0.01) { StartScene.Replay(t, 7, 1.0, true, out struck); if (struck) hits++; }
        True("the slowed trace runs up the rail for 2.24 s, strikes, and goes again", faster && hits > 300 && hits < 400, hits.ToString());

        Console.WriteLine("Rail reactor's engineering panel");
        RailScene live = new RailScene { On = true, Lit = true, Firing = true, Proved = true, Sound = true, Worst = 1.0, Condition = Line(7, 3).Condition, Charged = Enumerable.Repeat(1.0, 7).ToArray(), Pumps = 5, Cooling = 5, Ship = 156.6, Dry = 139.2, Laden = 156.6 };
        EngineeringFace e = new EngineeringFace(sheet) { Now = live };
        l = Face(e);
        True("running well, nothing is holding thrust", new[] { "heldLight", "heldCooling", "heldRail", "heldCrossing" }.All(n => l.On(n) == 0f) && l.On("view0") == 1f && l.On("view2") == 0f);
        True("the four pages, the selector and the eight keys are where they are drawn", Enumerable.Range(0, 4).All(i => e.At(59f, 459f - i * 80f) == EngineeringFace.View + i && e.At(992f, 271f - i * 74f) == EngineeringFace.Less + i && e.At(1160f, 271f - i * 74f) == EngineeringFace.More + i) && e.At(1031f, 365f) == EngineeringFace.Mode);
        live.Cooling = 3.0; live.Pumps = 3; True("COOLING lights when three pumps are asked for 3.7", Face(e).On("heldCooling") == 0f && Face(new EngineeringFace(sheet) { Now = live }).On("heldCooling") == 1f); live.Cooling = 5.0; live.Pumps = 5;
        live.Ship = 90.0; True("TOO LIGHT at 90 t", Face(new EngineeringFace(sheet) { Now = live }).On("heldLight") == 1f); live.Ship = 156.6;
        live.Crossing = true; live.Sound = false; l = Face(new EngineeringFace(sheet) { Now = live }); True("CROSSING for a wrong crossing, and not RAIL as well", l.On("heldCrossing") == 1f && l.On("heldRail") == 0f); live.Crossing = false;
        l = Face(new EngineeringFace(sheet) { Now = live }); True("RAIL for a break", l.On("heldRail") == 1f); live.Sound = true;
        RailTrial t9 = new RailTrial();
        for (int i = 0; i < 30; i++) for (int k = 0; k < 4; k++) t9.Step(k, 1);
        True("the trial's keys stop at full tanks, ten sections, 100% and five pumps", t9.Mass == 1.0 && t9.Sections == 10 && t9.Worst == 1.0 && t9.Pumps == 5);
        for (int i = 0; i < 30; i++) for (int k = 0; k < 4; k++) t9.Step(k, -1);
        True("  and at dry, five sections, 60% and one pump", t9.Mass == 0.0 && t9.Sections == 5 && t9.Worst == 0.6 && t9.Pumps == 1);
        RailScene sim = t9.Scene(live);
        True("  which would be held for its cooling, and touches nothing of the plant's", sim.Hot && !sim.Firing && sim.Ship == 139.2 && live.Sections == 7 && live.Pumps == 5);

        Console.WriteLine("Rail reactor's tube");
        int most = 0; string strange = ""; bool inside = true;
        foreach (int n in new[] { 0, 3, 5, 7, 10, 12 })
            foreach (double w in new[] { 1.0, 0.62, 0.0 })
                for (int v = 0; v < 4; v++)
                {
                    RailScene r = new RailScene { View = v, On = true, Lit = n == 7, Firing = n == 7, Sound = w > 0.0 && n >= 5 && n <= 10, Worst = n == 0 ? 0.0 : w, Condition = Enumerable.Range(0, n).Select(i => i == 2 ? w : 1.0).ToArray(), Charged = new double[n], Pumps = n % 6, Cooling = n % 6, Ship = 850.0, Dry = 760.0, Laden = 870.0 };
                    TubePen p = new TubePen(); RailPages.Write(p, r); RailPages.Live(p, r);
                    most = Math.Max(most, p.Strokes.Sum(k => 24 * Math.Max(1, (int)Math.Ceiling(k.Length / 60.0))));
                    foreach (TubePen.Line k in p.Strokes) inside &= !float.IsNaN(k.Ax + k.Ay + k.Bx + k.By) && Math.Min(k.Ax, k.Bx) > 0f && Math.Max(k.Ax, k.Bx) < 690f && Math.Min(k.Ay, k.By) > 0f && Math.Max(k.Ay, k.By) < 474f;
                }
        True("every page of any rail, sound, worn, broken or absent, stays on the glass", inside);
        True("  and within one mesh: " + most + " points of 64,000", most < 64000);
        foreach (char c in "SIM/LIVE THRUST STANDBY COLD RAIL OPEN SLUG SPEED SECTIONS ACCELERATION BY SHIP MASS COOLING NOT ENOUGH. CORE WILL HEAT. NO SHOT CAN PASS THE BREAK S5 HOLDS TO 72 % MICROSEC 1:100000 KM/S P1 GAIN LADEN DRY EXHAUST Q-+0123456789") if (!TubePen.Knows(c)) strange += c;
        True("the tube can write all its words", strange == "", strange);
        RailTube tube = new RailTube();
        live.View = 0; live.Trace = 0.0;
        tube.Show(live, 10.0, true);
        True("found already written when the panel is opened", tube.Changed && tube.Written == tube.Page.Count);
        int redrawn = 0; bool moved = false;
        for (int i = 1; i < 100; i++) { live.Trace = i * 0.05; tube.Show(live, 10.0 + i * 0.05); if (tube.Changed) redrawn++; moved |= tube.Moving.Count > 0; }
        True("the slug's cross moves for five seconds without the page being written again", redrawn == 0 && moved);
        live.Condition = (double[])live.Condition.Clone(); live.Condition[4] = 0.72; live.Worst = 0.72; tube.Show(live, 20.0);
        True("a section's wear changes a figure, so the page starts again", tube.Changed && tube.Written == 0);
        tube.Show(live, 21.2); int half = tube.Written; tube.Show(live, 22.0);
        True("  written stroke by stroke over a second and a half", half > 0 && half < tube.Page.Count && tube.Written == tube.Page.Count);
        live.View = 2; live.Ship = 150.0; tube.Show(live, 30.0); tube.Show(live, 33.0); live.Ship = 149.0; tube.Show(live, 33.1);
        True("on the mass page the ship's mark moves as she burns and the page stays", !tube.Changed && tube.Moved);
    }
}
