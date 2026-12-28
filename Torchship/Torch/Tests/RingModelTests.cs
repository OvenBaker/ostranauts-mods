// The ring reactor's sums against the approved design page's own (ring.js): the lever at both ends, and four whole stories played
// second by second. RingFigures.cs is the page's output, made by ring-figures.mjs. The page's stand-ins for the game (its reactor
// room, wall coolers, radiators, batteries and ships) are here and nowhere else.
using System;
using Torchship;

internal static partial class TorchTests
{
    /// <summary>The page's ship round the ring.</summary>
    private sealed class RingPage
    {
        public readonly RingState S = new RingState();
        public double Dry = 139.2, ShipKW = 46.0;              // its CR-53b with 100 t of cargo
        public bool Berth;
        private const double Most = 6.0, Least = 0.547, Area = 1.2, Share = 0.5, Drop = 10.0, HotK = 550.0, Battery = 81.0;     // the wall coolers, and kWh a battery
        private const int Fitted = 4;
        private uint seed;

        public RingPage(uint seed, int batteries = 5)
        {
            this.seed = seed;
            S.Random = () => { this.seed = (uint)(((ulong)this.seed * 1664525UL + 1013904223UL) % 4294967296UL); return this.seed / 4294967296.0; };
            S.Bus = true;
            S.Radiators[0] = S.Radiators[1] = true;
            S.Energy = S.Capacity = Battery * batteries;
            Tanks(139.2, 156.6);
        }
        public void Tanks(double dry, double wet) { Dry = dry; S.He3 = (wet - dry) * 1000.0 / RingModel.FuelPerHe3; Look(); }

        private double Width { get { double w = 0.0; for (int i = 0; i < 2; i++) if (S.Radiators[i] && !S.LostRadiators[i]) w += 7.0; return w; } }
        private double Plate { get { return S.Room + 273.0 - Drop; } }
        private double Cop(double t) { return Share * Plate / Math.Max(1.0, t - Plate); }
        private double Passes(double t) { return 0.9 * 5.67e-11 * Area * Width * Math.Pow(t, 4.0) / (1.0 + 1.0 / Cop(t)); }

        private double Could { get { return S.Bus && S.Air && Width > 0.0 ? Math.Min(Fitted * Most, Passes(HotK)) : 0.0; } }

        /// <summary>What the game will tell it each turn.</summary>
        public void Look()
        {
            S.Deuterium = S.He3 * RingModel.DeuteriumPerHe3;
            S.Mass = Dry + S.He3 * RingModel.FuelPerHe3 / 1000.0;
            S.RoomCooling = Could;
            S.Room += 10.0; S.RoomCoolingMore = (Could - S.RoomCooling) / 10.0; S.Room -= 10.0;
            double kW = RingModel.Coolers(S), a = Plate + 1.0, b = HotK;
            if (!(kW > 0.0)) { S.CoolerKW = S.CoolerDraw = 0.0; }
            else
            {
                for (int i = 0; i < 30; i++) { double m = (a + b) / 2.0; if (Passes(m) < kW) a = m; else b = m; }
                S.CoolerKW = kW; S.CoolerDraw = Math.Max(kW / Cop(b), Math.Ceiling(kW / Most - 1e-9) * Least);
            }
            S.BusLoad = S.Bus ? ShipKW + S.CoolerDraw + RingModel.Load(S) : 0.0;
        }

        private bool Live { get { return Berth || S.Lit || S.Energy > 0.0; } }
        public void Second()
        {
            S.Bus = Live; Look();
            S.Energy = Math.Max(0.0, Math.Min(S.Capacity, S.Energy + (S.Lit || Berth ? RingModel.GeneratorKW : -S.BusLoad) / 3600.0));
            bool power = Live;
            // The page moves the room by what the salt gives it, and the coolers see a supply that has just gone.
            double leak = RingModel.Leaks(S), taken = power ? S.CoolerKW : 0.0;
            RingModel.Second(S, 1.0, power);
            S.Room += (leak - taken - S.RoomLoses * (S.Room - S.RoomSet)) / S.RoomKJ;
            if (S.Lit) { S.He3 = Math.Max(0.0, S.He3 - RingModel.Running(S).He3 / 3600.0); if (S.He3 <= 0.0) S.Lit = false; }
            Look();
        }

        public void Cool(int t)
        {
            if (t == 0) { RingModel.ToggleVacuum(S); RingModel.TogglePump(S, 0); RingModel.TogglePump(S, 1); }
            for (int i = 0; i < 4; i++) if (!S.Chillers[i] && !S.LostChillers[i] && S.Vacuum) RingModel.ToggleChiller(S, i);
        }

        public double[] Row(int t)
        {
            bool[] on = { S.Bus, S.Vacuum, S.Fuel, S.Lit, S.Building, S.Falling, S.Starved, S.Tripped, S.Hand, S.Pumps[0], S.Pumps[1], S.Chillers[0], S.Chillers[1], S.Chillers[2], S.Chillers[3], RingModel.Stable(S), RingModel.Alarm(S) };
            double bits = 0.0, knobs = 0.0;
            for (int i = 0; i < on.Length; i++) if (on[i]) bits += 1 << i;
            foreach (RingBulge b in S.Trim) knobs += b.Size + b.Shift;
            return new[] { t, S.KPa, S.Kelvin, S.Salt, S.Room, S.Field, RingModel.Lumpy(S), RingModel.Jitter(S), knobs, RingModel.Chilling(S), S.Chilled, S.Energy, S.He3, S.Damage[0] + 1000.0 * S.Damage[1] + 1e6 * S.Damage[2],
                bits, S.BusLoad, RingModel.HoursLeft(S), RingModel.MinutesLeft(S), RingModel.Gees(S) };
        }
    }

    private static readonly string[] RingColumns = { "second", "kPa", "coils", "salt", "room", "field", "bulges", "jitter", "knobs", "refrigerators", "fuel line", "kWh", "helium-3", "damage", "what is on", "load", "hours to the alarm", "minutes to the loss", "g" };

    /// <summary>Plays one of the page's stories and holds every row of it to the page's. Saved and read back at every row when asked, which must change nothing.</summary>
    private static void RingStory(int which, string name, RingPage p, Action<RingPage, int> act, bool saved)
    {
        double[,] want = RingFigures.Stories[which];
        double worst = 0.0; string at = "";
        int last = (int)want[want.GetLength(0) - 1, 0], every = (int)want[1, 0];
        for (int t = 0, r = 0; t <= last; t++)
        {
            if (t % every == 0)
            {
                double[] got = p.Row(t);
                for (int k = 0; k < got.Length; k++)
                {
                    double off = Math.Abs(got[k] - want[r, k]) / Math.Max(1.0, Math.Abs(want[r, k]));
                    if (k == 16) off = Math.Abs(got[k] - want[r, k]) < 0.05 * want[r, k] + 0.04 || got[k] == want[r, k] ? 0.0 : off;      // a forecast, and the coolers' part in it is a straight line
                    if (off > worst) { worst = off; at = RingColumns[k] + " at " + t + " s: " + got[k] + ", the page " + want[r, k]; }
                }
                r++;
                if (saved)
                {
                    string kept = p.S.Save();
                    RingState blank = new RingState();
                    bool read = blank.Load(kept);
                    if (!read || blank.Save() != kept) { True("  a save read back is the same", false); return; }
                    // The real one is wiped by a new reactor's line and given its own back.
                    p.S.Load(new RingState().Save()); p.S.Load(kept);
                }
            }
            act(p, t);
            p.Second();
        }
        True(name + (saved ? ", saved and read back at every row" : "") + ": " + want.GetLength(0) + " rows as the page's" + (worst < 1e-6 ? "" : " (worst " + at + ")"), worst < 1e-6);
    }

    private static void StoryAuto(RingPage p, int t)
    {
        RingState s = p.S;
        p.Cool(t);
        if (t == 1300) RingModel.SetField(s, 1.0);
        if (t == 1500) RingModel.ToggleFuel(s);
        if (RingModel.Stable(s) && !s.Lit && s.Lever == 0.0 && RingModel.Light(s) == RingNo.None) { s.Safety = false; s.Lever = 2.0; }
        if (t == 24000) s.LostRadiators[0] = true;
    }
    private static void StoryHand(RingPage p, int t)
    {
        RingState s = p.S;
        if (t < 6000) p.Cool(t);
        if (t == 1300) RingModel.SetField(s, 0.5);
        if (t == 1400) RingModel.ToggleFuel(s);
        if (t == 1500) for (int i = 0; i < 3; i++) { RingModel.TurnSize(s, i, s.Lumps[i].Size + 0.02); RingModel.TurnShift(s, i, s.Lumps[i].Shift + 0.1); }
        if (RingModel.Stable(s) && !s.Lit && t < 3000 && RingModel.Light(s) == RingNo.None) s.Lever = 1.6;
        if (t == 6000) { s.LostPumps[0] = s.LostPumps[1] = true; s.Pumps[0] = s.Pumps[1] = false; }
    }
    private static void StoryFlat(RingPage p, int t) { p.Cool(t); if (t == 1300) RingModel.SetField(p.S, 1.0); }
    private static void StoryBerth(RingPage p, int t)
    {
        RingState s = p.S;
        if (t < 20000) p.Cool(t);
        if (t == 1300) RingModel.SetField(s, 1.0);
        if (t == 1320) for (int i = 0; i < 3; i++) { RingModel.TurnSize(s, i, s.Lumps[i].Size); RingModel.TurnShift(s, i, s.Lumps[i].Shift); }
        if (t == 20000) p.Berth = true;
        if (t == 20002) { RingModel.SetField(s, 0.0); s.Hand = false; }
        if (t >= 20003) p.Cool(t - 20003);
        if (t == 22000) RingModel.SetField(s, 1.0);
    }

    private static RingPage RingInPort(uint seed)
    {
        RingPage p = new RingPage(seed) { Berth = true };
        RingState s = p.S;
        s.Vacuum = s.Pumps[0] = s.Pumps[1] = true; s.KPa = RingModel.Vac; s.Kelvin = RingModel.Cold;
        for (int i = 0; i < 4; i++) { s.Chillers[i] = true; s.Going[i] = 1.0; }
        return p;
    }

    private static void RingChecks()
    {
        Console.WriteLine("Ring reactor: the design page's sums");
        double worst = 0.0;
        for (int i = 0; i < RingFigures.Settings.GetLength(0); i++)
        {
            RingSetting q = RingModel.Setting(RingFigures.Settings[i, 0], RingFigures.Settings[i, 1] > 0.0);
            double[] got = { q.Thrust, q.Exhaust, q.He3, q.Loop, q.Pumps };
            for (int k = 0; k < got.Length; k++) worst = Math.Max(worst, Math.Abs(got[k] - RingFigures.Settings[i, k + 2]) / Math.Max(1.0, RingFigures.Settings[i, k + 2]));
        }
        True("the lever, stock coils and the high-field set: " + RingFigures.Settings.GetLength(0) + " places", worst < 1e-9);
        for (int again = 0; again < 2; again++)
        {
            bool saved = again == 1;
            RingPage a = new RingPage(7) { Dry = 900.0 };
            RingStory(0, "AUTO, the end of the lever and a radiator lost", a, StoryAuto, saved);
            RingPage b = new RingPage(11) { Berth = true, ShipKW = 66.0 };
            b.Tanks(65.5, 123.6);
            b.S.Damage[0] = 40.0; b.S.Damage[1] = 10.0; b.S.Damage[2] = 3.0;
            RingStory(1, "by hand on worn coils, the safety, both salt pumps lost", b, StoryHand, saved);
            RingStory(2, "two batteries, flat before the field settled", new RingPage(3, 2), StoryFlat, saved);
            RingPage d = new RingPage(5, 3); d.S.Energy = 60.0;
            RingStory(3, "a field lost with the power, and raised again", d, StoryBerth, saved);
        }

        Console.WriteLine("Ring reactor: its controls");
        RingState s = new RingState();
        True("without power nothing answers", RingModel.ToggleVacuum(s) == RingNo.NoPower && RingModel.TogglePump(s, 0) == RingNo.NoPower && RingModel.ToggleChiller(s, 0) == RingNo.NoPower && RingModel.ToggleFuel(s) == RingNo.NoPower && RingModel.Light(s) == RingNo.NoPower && RingModel.SetField(s, 1.0) == RingNo.NoPower);
        s = new RingState { Bus = true };
        True("a refrigerator asks for a salt pump, then for vacuum", RingModel.ToggleChiller(s, 0) == RingNo.NoSaltPump && RingModel.TogglePump(s, 0) == RingNo.None && RingModel.ToggleChiller(s, 0) == RingNo.Air && RingModel.ToggleVacuum(s) == RingNo.None && RingModel.ToggleChiller(s, 0) == RingNo.WaitForVacuum);
        s.LostPumps[1] = s.LostChillers[2] = true;
        True("a lost pump and a lost refrigerator refuse", RingModel.TogglePump(s, 1) == RingNo.PumpLost && RingModel.ToggleChiller(s, 2) == RingNo.ChillerLost);
        True("warm coils carry no field", RingModel.SetField(s, 1.0) == RingNo.CoilsWarm && s.Charge == 1.0);
        s.Kelvin = 20.0; s.Damage[1] = 100.0;
        True("nor do broken banks", RingModel.Blocked(s) == RingNo.BanksBroken);
        RingState t2 = RingInPort(9).S;
        RingModel.ToggleFuel(t2);
        True("ACENDER: the fuel line first", RingModel.Light(t2) == RingNo.LineWarm && RingModel.LineK(t2) == 300.0);
        t2.Chilled = 1.0;
        RingNo none = RingModel.Light(t2);
        t2.Field = 0.5; RingNo weak = RingModel.Light(t2);
        t2.Field = 1.0; t2.Rough = 0.5; RingNo rough = RingModel.Light(t2);
        t2.Lever = 0.4; RingNo lever = RingModel.Light(t2);
        t2.Deuterium = 0.0; RingNo empty = RingModel.Light(t2);
        True("  then a field, a strong one, the lever at ESPERA, a steady loop; and both fuels", none == RingNo.NoField && weak == RingNo.FieldWeak && lever == RingNo.LeverForward && rough == RingNo.NotStable && empty == RingNo.TanksEmpty && RingModel.LineK(t2) == 24.0);
        t2.Deuterium = 1.0; t2.Lever = 0.0; t2.Rough = 0.0;
        for (int i = 0; i < 3; i++) t2.Lumps[i] = t2.Trim[i];
        True("  and it lights, once, and locks the knobs", RingModel.Light(t2) == RingNo.None && t2.Lit && RingModel.Light(t2) == RingNo.LitAlready && RingModel.TurnSize(t2, 0, 0.1) == RingNo.KnobsLocked && RingModel.TurnShift(t2, 0, 0.1) == RingNo.KnobsLocked);

        Console.WriteLine("Ring reactor: how hard it may push");
        bool inverse = true;
        foreach (bool coils in new[] { false, true })
            for (double l = 0.4; l <= 2.0; l += 0.05) inverse &= Math.Abs(RingModel.LeverFor(RingModel.Setting(l, coils).Thrust, coils) - l) < 1e-9;
        True("the lever for a thrust is the lever that gives it, all the way", inverse && RingModel.LeverFor(1.0) == 0.0 && RingModel.LeverFor(9.0) == 2.0);
        t2.Mass = 40.0; t2.Lever = 2.0;
        True("40 t: the lowest running setting is 2.7 g, so under the 2 g safety she holds and LEVE DEMAIS lights", RingModel.Allowed(t2) == 0.0 && RingModel.Running(t2).Thrust == 0.0 && RingModel.TooLight(t2));
        t2.Mass = 100.0;
        Near("  100 t: held at 2 g, short of the economical mark", RingModel.Gees(t2), 2.0, 1e-6);
        t2.Safety = false;
        Near("  with the safety off, the whole 3.64 MN", RingModel.Gees(t2), 2.67 * 18000.0 / 13200.0 * 1000.0 / (100.0 * 9.80665), 1e-9);
        bool rests = RingModel.FromSlide(0.0) == 0.0 && RingModel.FromSlide(0.09) == 0.0 && RingModel.FromSlide(0.11) == 0.4 && RingModel.FromSlide(0.2) == 0.4 && RingModel.FromSlide(0.5) == 1.0 && RingModel.FromSlide(1.0) == 2.0;
        True("the console's control: hold, then from the lowest running setting to the end, the economical mark in the middle", rests && RingModel.ToSlide(1.0) == 0.5);

        Console.WriteLine("Ring reactor: on the torch drive");
        PlantFit ring = PlantFit.Ring();
        PlantConfig pc = PlantConfig.Default;
        PlantOutput mark = TorchPlant.Evaluate(ring, TorchPlant.RingRate(1.0), pc), end = TorchPlant.Evaluate(ring, TorchRate.Full, pc), hold = TorchPlant.Evaluate(ring, TorchRate.Standby, pc);
        True("the economical mark: 2.67 MN at 18,000 km/s on 320 kg/h", mark.Valid && Math.Abs(mark.Thrust - 2.67e6) < 1.0 && Math.Abs(mark.ExhaustSpeed - 1.8e7) < 1.0 && Math.Abs(mark.He3 * 3600.0 - 320.0) < 1e-6);
        True("  the end: 3.64 MN at 13,200 on 595", Math.Abs(end.Thrust - 3.6409e6) < 100.0 && Math.Abs(end.ExhaustSpeed - 1.32e7) < 1.0 && Math.Abs(end.He3 * 3600.0 - 595.0) < 0.1);
        True("  hold: 3 kg/h and no thrust", hold.Valid && hold.Thrust == 0.0 && Math.Abs(hold.He3 * 3600.0 - 3.0) < 1e-9);
        True("  deuterium two thirds of the helium-3, and nothing else leaves", Math.Abs(mark.HeavyWater / mark.He3 - 2.0 / 3.0) < 1e-9 && Math.Abs(mark.MassLost / mark.He3 - 5.0 / 3.0) < 1e-9);
        True("the safety holds a 100 t ship at 2 g, a 50 t one not at all", Math.Abs(TorchPlant.Evaluate(ring, TorchPlant.Allowed(ring, TorchRate.Full, 1e5, 8.0, true, pc), pc).Thrust / 1e5 / TorchPlant.G0 - 2.0) < 0.005
            && TorchPlant.Allowed(ring, TorchRate.Full, 5e4, 8.0, true, pc) == TorchRate.Standby);
        TorchConfig burn = new TorchConfig().OnRing();
        TorchHardware rh = TorchHardware.From(0, 99, 0, 99, 0.0, false, burn);
        ring.RingFloor = true;
        rh = rh.OnPlant(ring, TorchRate.Full, pc);
        TorchLimits held = TorchLimits.Normal; held.OutputCap = 1.0; held.TorchSafety = true;
        TorchState whole = new TorchState(); whole.DryMass = 180000.0; whole.He3 = 6000.0; whole.D2O = 4000.0; whole.Liner = 1.0;
        double extra = 0.0;
        TorchResult out1 = TorchCourse.BurnThrough(whole, rh, held, TorchCourse.BurnTo(1.0, 0.0, 1.5, 3.0e5), burn, ref extra);
        True("a course at 1.5 g is flown whole, never over the limit", out1.Boundary == TorchBoundary.DeltaVReached && out1.GPeak <= 1.5 * (1.0 + 1e-6) && out1.GPeak > 1.45);
        True("  on two parts of deuterium to three of helium-3", Math.Abs(out1.D2OUsed / out1.He3Used - 2.0 / 3.0) < 1e-6 && out1.OxygenVented < 1e-9);
        double ve = 3.0e5 / Math.Log(190000.0 / out1.State.WetMass);
        True("  at the exhaust speed of the settings it runs at, near the economical mark (" + (ve / 1000.0).ToString("0") + " km/s)", ve > 1.55e7 && ve <= 1.8e7 * (1.0 + 1e-6));
        // A course is laid in slices of the burns it was worked out with: the two have to come to the same place.
        StraightCourse run = TorchCourse.RestToRest(whole, rh, held, 1.5, 3.0e9, 1e9, burn);
        whole.DryMass = 167000.0; whole.He3 = 7990.0; whole.D2O = 4990.0;      // turns round just as a step of the lever falls due
        run = TorchCourse.RestToRest(whole, rh, held, 1.5, 3.0e9, 1e9, burn);
        TorchState cut = whole;
        foreach (double way in new[] { 1.0, -1.0 })
            for (int i = 0; i < 40; i++)
            {
                TorchCommand slice = new TorchCommand(); slice.Mode = TorchMode.Burn; slice.DirX = way; slice.RequestG = 1.5; slice.Interval = (way > 0.0 ? run.AccelTime : run.BrakeTime) / 40.0;
                cut = TorchCourse.BurnThrough(cut, rh, held, slice, burn, ref extra).State;
            }
        True("  and laid in slices it ends where it was worked out to, and at rest", run.Ok && Math.Abs(cut.X - 3.0e9 + run.CoastDist) < 1000.0 && Math.Abs(cut.Vx) < 0.01, (cut.X - 3.0e9) + " m, " + cut.Vx + " m/s, coast " + run.CoastDist + " peak " + run.Peak);
        TorchState tiny = whole; tiny.DryMass = 40000.0;
        extra = 0.0;
        TorchResult over = TorchCourse.BurnThrough(tiny, rh, held, TorchCourse.BurnTo(1.0, 0.0, 1.5, 1.0e5), burn, ref extra);
        string no = RingModel.Refusal(over.GPeak, 1.5, true);
        True("a ship too light even for the lowest setting is refused, and told why", over.GPeak > 2.0 && no != null && no.Contains("The lightest ship that may fly is 72.7 t") && RingModel.Refusal(out1.GPeak, 1.5, true) == null);

        Console.WriteLine("Ring reactor: saves and the film");
        True("a save that is not one of its own changes nothing", !s.Load("") && !s.Load(null) && !s.Load("ring1|1|2") && !s.Load(s.Save().Replace("ring1", "ring2")));
        RingPage q2 = RingInPort(4);
        for (int i = 0; i < 4000; i++) q2.Second();
        double from, to, k0;
        q2.S.Trace(0, out from, out k0); q2.S.Trace(q2.S.TraceCount - 1, out to, out k0);
        True("the film holds half an hour and a minute, a mark each 5 s", q2.S.TraceCount == 373 && Math.Abs(to - from - 1860.0) < 1e-6);
    }
}
