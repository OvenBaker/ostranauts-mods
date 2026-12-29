// The ring reactor's two panels: where each control is and what it does, how a knob turns under the hand, the thrust lever's slot,
// which lamp stands for what, the plasma on the round glass, and the manual at the panels.
// The panels are drawn into a list here and the list is read back by the names on the sheet of parts.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Torchship;

internal static partial class TorchTests
{
    private static string ringSheet;
    private static Laid Face(RingFace f, params float[] seconds)
    {
        Laid l = null;
        foreach (float s in seconds.Length > 0 ? seconds : new[] { 0f }) { l = new Laid(ringSheet); f.Draw(l, s); }
        return l;
    }
    /// <summary>Everything cold, clean and fuelled, the field full and tuned: ready to light.</summary>
    private static RingState Tuned()
    {
        RingState s = new RingState { Bus = true, Vacuum = true, Fuel = true, Hand = true, Safety = true, Charge = 1.0, Field = 1.0, Kelvin = RingModel.Cold, KPa = RingModel.Vac, Chilled = 1.0, Salt = 60.0, Room = 20.0, Mass = 156.6, He3 = 10440.0, Deuterium = 6960.0, Energy = 100.0, Capacity = 100.0 };
        for (int i = 0; i < 2; i++) s.Pumps[i] = true;
        for (int i = 0; i < 4; i++) { s.Chillers[i] = true; s.Going[i] = 1.0; }
        for (int i = 0; i < 3; i++) s.Trim[i] = s.Lumps[i] = new RingBulge { Size = 0.4, Shift = 1.0 + i };
        s.Rough = 0.0;
        return s;
    }

    private static void RingFaceChecks()
    {
        ringSheet = File.ReadAllText("Torchship/res/RingParts.txt");
        List<RingCue> cues = new List<RingCue>();

        Console.WriteLine("Ring reactor's cooling panel");
        CoolingFace c = new CoolingFace(ringSheet) { S = new RingState { Bus = true, KPa = 100.0, Kelvin = 293.0 }, Cue = cues.Add };
        Laid laid = Face(c);
        int[] ids = { CoolingFace.Pump, CoolingFace.Chiller, CoolingFace.Chiller + 1, CoolingFace.Pump + 1, CoolingFace.Chiller + 2, CoolingFace.Chiller + 3 };
        True("the pumps' and refrigerators' switches stand at their machines, 1 and 2 on the left, 3 and 4 on the right", Enumerable.Range(0, 6).All(i => c.At(i < 3 ? 132f : 466f, new[] { 562f, 490f, 422f }[i % 3]) == ids[i]));
        True("the vacuum pump's is under the ring, and the chart and meters are not to be pressed", c.At(224f, 324f) == CoolingFace.Vacuum && c.At(900f, 450f) == 0 && c.At(60f, 150f) == 0);
        c.Down(224f, 324f); c.Up();
        True("pressing it starts the vacuum pump and its lamp blinks green until the space round the coils is empty", c.S.Vacuum && cues.Last() == RingCue.ButtonOn && Lit(c, "lamp-green", 0.1f) && !Lit(c, "lamp-green", 0.5f));
        c.S.KPa = RingModel.Vac; Face(c, 0.5f);
        True("then it is steady", Enumerable.Range(0, 10).All(i => Lit(c, "lamp-green", 0.1f)));
        c.Down(132f, 490f); c.Up(); laid = Face(c, 0.05f);
        True("a refrigerator with no salt moving is refused: its lamp shows red for a moment, then goes out", !c.S.Chillers[0] && cues.Last() == RingCue.Refused && laid.On("lamp-red") > 0f && Face(c, 0.2f, 0.25f, 0.25f, 0.25f, 0.25f, 0.25f, 0.25f).On("lamp-red") == 0f);
        c.S.Pumps[0] = true; c.S.LostPumps[0] = true;
        True("a broken machine's lamp is red", Face(c, 0.1f).On("lamp-red") > 0f);
        c.S = Tuned(); laid = Face(c, 1f, 1f, 1f, 1f);
        True("with the field full all twelve lamps round the ring are lit", Enumerable.Range(0, 12).All(i => laid.On("seg" + i + "-amber") > 0.95f && laid.On("seg" + i + "-pink") == 0f));
        c.S.Lit = true; laid = Face(c, 0.25f, 0.25f, 0.25f, 0.25f, 0.25f);
        True("and turn to the plasma's pink within two seconds of lighting", Enumerable.Range(0, 12).All(i => laid.On("seg" + i + "-pink") > 0.95f));
        c.S.Field = 0.5; laid = Face(c, 1f, 1f, 1f, 1f, 1f, 1f);
        True("at half field half of them are, clockwise from the top", Enumerable.Range(0, 12).All(i => (laid.On("seg" + i + "-pink") > 0.5f) == i < 6));
        True("the pen is on the paper when the coils are on its scale and off it when they are not, or there is no power", laid.On("pen") > 0f && Pen(c, s => s.Kelvin = 200.0) && Pen(c, s => s.Bus = false));
        laid = Face(c, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f);
        True("without power no figure and no sign is lit", !laid.Shows.Any(s => s.Value > 0f && (s.Key.StartsWith("nL") || s.Key.StartsWith("nM") || s.Key.StartsWith("nS") || s.Key == "hotCooling" || s.Key == "rad1-green")));

        Console.WriteLine("Ring reactor's ring panel: controls");
        ThrustFace f = new ThrustFace(ringSheet) { S = Tuned(), Cue = cues.Add };
        Face(f);
        True("six trim knobs, the round switch and its two words are where they are drawn", Enumerable.Range(0, 6).All(i => f.At(i < 3 ? 622f : 714f, 494f - i % 3 * 152f) == ThrustFace.Size + i) && f.At(486f, 160f) == ThrustFace.Switch && f.At(429f, 175f) == ThrustFace.ToAuto && f.At(545f, 175f) == ThrustFace.ToHand);
        True("the round glass does nothing", f.At(ThrustFace.ScopeX, ThrustFace.ScopeY) == 0);
        True("both red buttons are under their lids", f.At(381f, 70f) == ThrustFace.LightLid && f.At(1046f, 304f) == ThrustFace.SafetyLid);
        f.Down(1046f, 304f); f.Up(); Face(f, 1f);
        bool open = f.SafetyOpen && f.At(1046f, 304f) == ThrustFace.Safety && f.At(1046f, 345f) == ThrustFace.SafetyLid;
        f.Down(1046f, 304f); f.Up();
        True("a press lifts the lid, the next one works the button, and its raised edge shuts it", open && !f.S.Safety && Shut(f, 1046f, 345f) && !f.SafetyOpen);
        f.Down(429f, 175f); f.Up(); bool auto = !f.S.Hand; f.Down(486f, 160f); f.Up();
        True("the word AUTO turns the switch to it and the switch itself turns it back", auto && f.S.Hand);

        Console.WriteLine("Ring reactor's ring panel: knobs");
        double range = RingModel.TrimMost - RingModel.TrimLeast;
        Hold(f, 714f, 494f, 714f, 494f + 105f);
        Near("dragging an angle knob's face up a quarter of 420 units turns it a quarter", f.S.Trim[0].Shift, 1.0 + Math.PI / 2.0, 1e-3);
        Hold(f, 714f, 494f, 714f - 105f, 494f);
        Near("and dragging left as far turns it back", f.S.Trim[0].Shift, 1.0, 1e-3);
        Hold(f, 622f, 494f, 622f, 494f + 4.2f);
        Near("four units of drag move a size knob by a seventy-fifth of its range: fine enough to tune by", f.S.Trim[0].Size - 0.4, range / 75.0, 1e-3);
        f.S.Trim[0].Size = 0.4;
        f.Down(714f, 494f + 27f); for (int i = 1; i <= 36; i++) { double a = i * Math.PI / 72.0; f.Drag(714f + 60f * (float)Math.Sin(a), 494f + 60f * (float)Math.Cos(a)); } f.Up();
        Near("taken by its rim a knob turns with the hand, however far off the hand strays", f.S.Trim[0].Shift, 1.0 + Math.PI / 2.0, 1e-3);
        f.S.Trim[0].Shift = 1.0;
        f.Wheel(714f, 494f, 1f); f.Wheel(622f, 494f, 7f);
        True("a notch of the wheel is four degrees, or a sixtieth of a size, and a fast wheel counts one notch at a time", Math.Abs(f.S.Trim[0].Shift - 1.0 - Math.PI / 45.0) < 1e-9 && Math.Abs(f.S.Trim[0].Size - 0.4 - range / 60.0) < 1e-9);
        f.Wheel(714f, 494f, -1f); f.Wheel(622f, 494f, -1f);
        True("a size knob stops at the ends of its scale", Ends(f, 900f) == RingModel.TrimMost && Ends(f, -900f) == RingModel.TrimLeast);
        f.S.Trim[0].Size = 0.4;
        f.S.Lit = true; cues.Clear(); f.Down(714f, 494f); for (int i = 0; i < 20; i++) f.Drag(714f, 494f + i); f.Up();
        True("lit, the knobs are locked, and say so once to a pull", Math.Abs(f.S.Trim[0].Shift - 1.0) < 1e-9 && cues.Count(q => q == RingCue.Refused) == 1);

        Console.WriteLine("Ring reactor's ring panel: the thrust lever");
        f.S.Safety = false; Face(f, 1f, 1f, 1f);
        f.Down(832f, 62f); f.Drag(832f, 500f);
        double stuck = f.S.Lever; Face(f, 1f);
        f.Drag(880f, 124f); double least = f.S.Lever; f.Drag(880f, 348f); double mark = f.S.Lever; f.Drag(880f, 700f); double most = f.S.Lever; f.Up();
        True("pushed straight up from ESPERA it stops at the corner and asks nothing", stuck == 0.0);
        Near("across at the foot of the long slot it is at its least", least, RingModel.Least, 1e-3);
        True("it catches at the economical mark, and stops at the end", mark == 1.0 && Math.Abs(most - RingModel.Most) < 1e-9);
        Face(f, 1f, 1f); f.Down(880f, 530f); f.Drag(880f, 124f); f.Drag(832f, 62f); f.Up();
        True("and comes back the same way", f.S.Lever == 0.0);
        double worst = 0.0;
        for (double v = RingModel.Least; v <= RingModel.Most; v += 0.01) worst = Math.Max(worst, Math.Abs(RingGate.Lever(RingGate.Way(v)) - v));
        True("every setting has one place in the slot, and that place gives it back", worst < 1e-9);
        // The reactor may refuse the lever, and it is the one that writes it.
        double asked = -1.0; f.SetLever = v => { asked = v; return false; }; cues.Clear(); Face(f, 1f, 1f);
        f.Down(832f, 62f); f.Drag(832f, 124f); f.Drag(880f, 124f); f.Drag(880f, 300f); f.Up(); Face(f, 1f, 1f);
        True("where the reactor refuses the lever it stays out of the long slot, and says so once", asked >= RingModel.Least && f.S.Lever == 0.0 && cues.Count(q => q == RingCue.Refused) == 1);
        bool? safe = null; f.SetSafety = on => safe = on; f.SafetyOpen = true; Face(f, 1f, 1f); f.Down(1046f, 304f); f.Up();
        True("the safety too is asked for, not written", safe == true && !f.S.Safety);
        f.SetLever = v => { f.S.Lever = v; return true; }; f.SafetyOpen = false;
        f.S.Lever = 1.3; Face(f, 1f, 1f, 1f, 1f);
        double hx, hy; RingGate.Point(RingGate.Way(1.3), out hx, out hy);
        True("moved from elsewhere, as by a course, the lever on the panel goes there", f.At((float)hx, (float)hy) == ThrustFace.Thrust && f.At(832f, 62f) == 0);
        f.S.Lever = 0.0;

        Console.WriteLine("Ring reactor's ring panel: lamps");
        f.S = Tuned(); Face(f, 1f, 1f);
        True("tuned and settled, ESTAVEL is lit and stays lit", Enumerable.Range(0, 30).All(i => Face(f, 0.1f).On("stable") > 0.95f));
        f.S.Rough = 0.5;
        float[] lamp = Enumerable.Range(0, 60).Select(i => Face(f, 0.05f).On("stable")).ToArray();
        True("in the green but still settling, it blinks", lamp.Max() > 0.9f && lamp.Min() < 0.1f);
        f.S.Trim[0].Size = 0.7; Face(f, 1f, 1f, 1f);
        True("out of the green it is dark", Enumerable.Range(0, 30).All(i => Face(f, 0.1f).On("stable") < 0.05f));
        f.LightOpen = true; Face(f); cues.Clear(); f.Down(381f, 70f); f.Up(); laid = Face(f, 0.05f);
        True("lighting it then is refused and the lamp beside the button shows red", !f.S.Lit && cues.SequenceEqual(new[] { RingCue.Refused }) && laid.On("lamp-red") > 0f);
        f.S = Tuned(); Face(f); f.Down(381f, 70f); f.Up(); laid = Face(f, 0.2f, 0.25f, 0.25f, 0.25f, 0.25f, 0.25f, 0.25f, 0.25f, 0.25f, 0.25f, 0.25f, 0.25f);
        True("tuned, it lights: the button glows and the generator's lamp comes on", f.S.Lit && cues.Last() == RingCue.Lit && laid.On("amber38-on") > 0.9f && laid.On("lampBig-green") > 0.8f);
        True("every picture both panels asked for in all of that is on the sheet", c.Missing.Count == 0 && f.Missing.Count == 0, string.Join(", ", c.Missing.Concat(f.Missing).ToArray()));

        Console.WriteLine("Ring reactor's round glass");
        RingScope scope = new RingScope(new Random(7));
        Func<double, int> bright = far => { int n = 0; for (int i = 0; i < 360; i++) { int x = (int)(240.0 + far / 0.7 * Math.Cos(i * Math.PI / 180.0)), y = (int)(240.0 + far / 0.7 * Math.Sin(i * Math.PI / 180.0)); if (scope.Trace[y * RingScope.Fine + x] >> 24 != 0) n++; } return n; };
        RingState cold = new RingState { Bus = true };
        for (int i = 0; i < 40; i++) scope.Step(cold, true, 0.0);
        True("with no field there is nothing on it", scope.Trace.All(p => p >> 24 == 0));
        RingState good = Tuned();
        for (int i = 0; i < 40; i++) scope.Step(good, true, 0.0);
        True("a tuned field is a clean circle on the middle of the green band", bright(90.0) == 360 && bright(80.0) == 0 && bright(100.0) == 0);
        for (int i = 0; i < 40; i++) scope.Step(good, true, 0.0);
        True("and once it stands still nothing more is drawn", !scope.TraceMoved && !scope.GlowMoved);
        good.Lit = true;
        Func<double, int> loose = lever =>
        {
            good.Lever = lever; good.Safety = false; int n = 0;
            for (int i = 0; i < 900; i++) { scope.Step(good, true, 1.0); if (i % 10 == 0 && bright(112.0) > 0) n++; }
            return n;
        };
        int idle = loose(0.0), economical = loose(1.0), top = loose(RingModel.Most);
        True("lit, no arc rises off the ring at idle, some do at the economical mark and more at the end of the lever (" + idle + ", " + economical + " and " + top + " looks in 90)", idle == 0 && economical > 0 && top > economical);
        for (int i = 0; i < 40; i++) scope.Step(good, false, 1.0);
        int[] held = (int[])scope.Trace.Clone(); scope.Step(good, false, 1.0);
        True("while the game is paused the picture stands still", held.SequenceEqual(scope.Trace));
        good.Lit = false; for (int i = 0; i < 60; i++) scope.Step(good, true, 0.0);
        True("put out, it is the clean circle again", bright(90.0) == 360 && bright(112.0) == 0 && scope.Glow.Take(RingScope.Soft * 10).All(p => p >> 24 == 0));

        Console.WriteLine("Ring reactor's manual at the panels");
        RingBook book = new RingBook();
        float bx = RingBook.TuckX - 100f, by = book.TuckTop(0f) - 10f;
        True("tucked away, only the strip at the lower edge can be taken hold of, clear of every control", book.At(bx, by, 0f) == RingBook.Part.Tuck && book.At(600f, 300f, 0f) == RingBook.Part.None && by < 0f);
        True("its title, 31 units down the strip, shows on the ledge below the panel, and the strip covers no more of the panel than its lower frame", RingBook.Ledge > 31f - book.TuckTop(0f) && book.TuckTop(0f) + RingBook.TuckW * Math.Sin(RingBook.TuckLean * Math.PI / 180.0) < 11.0);
        book.Raise(RingBook.CoolingLeaf);
        True("pulled up at the cooling panel it opens at that panel's page, Portuguese on the left", book.Raised && book.Leaf == RingBook.CoolingLeaf && RingBook.CoolingLeaf % 2 == 0);
        float unit = RingBook.LeafW / 650f, l = 605.5f - RingBook.Wide / 2f, t = RingFace.H - 2f;
        float ux, uy, ul; book.Place(1f, out ux, out uy, out ul);
        True("up, all of it is inside the space the game gives a panel", uy + RingBook.High / 2f <= RingFace.H && uy - RingBook.High / 2f >= -RingBook.Ledge);
        True("its bar has Back, Next and Put it back, and the page can be dragged by the rest", book.At(l + 890f * unit, t - 30f * unit, 1f) == RingBook.Part.Back && book.At(l + 1149f * unit, t - 30f * unit, 1f) == RingBook.Part.On && book.At(l + 1240f * unit, t - 30f * unit, 1f) == RingBook.Part.Shut && book.At(605f, 300f, 1f) == RingBook.Part.Page);
        int turns = 0; while (book.Turn(1)) turns++;
        bool last = book.Leaf == 14 && !book.CanOn; int back = 0; while (book.Turn(-1)) back++;
        True("sixteen leaves in eight pairs, and it stops at either cover", last && turns == 6 && back == 7 && book.Leaf == 0 && !book.CanBack && RingBook.Pictures.Length == 16);
        True("every leaf's picture is in the mod", RingBook.Pictures.All(p => File.Exists("Torchship/res/" + p)));
        book.Turn(1); book.Turn(1); book.Turn(1); book.Move(300f, -40f); book.Drop();
        RingBook other = new RingBook(); other.Load(book.Save());
        other.Raise(RingBook.CoolingLeaf);
        True("put away and pulled up again it is at the page and the place it was left", other.Leaf == 6 && other.X == 300f && other.Y == -40f);
        other.Drop(); other.Raise(RingBook.RingLeaf);
        True("pulled up at the other panel it opens at that one's page", other.Leaf == RingBook.RingLeaf);
        other.Move(5000f, -5000f); float x0, y0, lean; other.Place(1f, out x0, out y0, out lean);
        True("dragged as far as it goes there is still some of it to take hold of", x0 - RingBook.Wide / 2f < RingFace.W - 100f && y0 + RingBook.High / 2f > 40f);
        other.Move(0f, 5000f); other.Place(1f, out x0, out y0, out lean);
        True("dragged up as far as it goes its bar is still all on the panel", y0 + RingBook.High / 2f <= RingFace.H);
        other.Move(5000f, -5000f);
        True("dragged aside, the controls beside it are free", other.At(100f, 500f, 1f) == RingBook.Part.None);
        other.Load("nonsense"); RingBook fresh = new RingBook(); fresh.Load(null);
        True("a ring that has never had it up starts with it tucked away at the cover", !fresh.Raised && fresh.Leaf == 0);
    }

    private static bool Lit(RingFace f, string name, float later) { return Face(f, later).On(name) > 0.5f; }
    private static bool Pen(CoolingFace c, Action<RingState> change) { change(c.S); Laid l = Face(c, 0.1f); return l.On("pen") == 0f && l.On("pen-off") > 0f; }
    private static bool Shut(RingFace f, float x, float y) { f.Down(x, y); f.Up(); return true; }
    private static void Hold(RingFace f, float x, float y, float tx, float ty) { f.Down(x, y); for (int i = 1; i <= 10; i++) f.Drag(x + (tx - x) * i / 10f, y + (ty - y) * i / 10f); f.Up(); }
    private static double Ends(ThrustFace f, float far) { Hold(f, 622f, 494f, 622f, 494f + far); return f.S.Trim[0].Size; }
}
