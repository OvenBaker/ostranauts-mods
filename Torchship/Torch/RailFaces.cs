using System;

namespace Torchship
{
    /// <summary>What the start-up panel shows, all of it read from the reactor and the ship.</summary>
    internal sealed class StartScene
    {
        public bool On, Purge, Cryo, Coils, Regulator, Charge, Target, Generator, Igniter, SafetyOff, Thrust;      // how the levers stand
        public bool CryoWorks, RegulatorWorks, TargetWorks, GeneratorWorks;                                         // what each of those is for is fitted and unbroken
        public bool Lit, Firing, Proved, Generating, CapUp, GuardUp;
        public bool Able = true;                // warm enough to burn, and its pumps can carry the heat or the safety is off
        public double Battery1, Battery2, Load, Bore = 1.0, Chamber = 1.0;       // 0 to 1
        public RailLine Line;
        public double Charged;                  // of the whole rail, 0 to 1
        public double Passed = -1.0;            // sections the test slug has gone by; -1 with none in the rail
        public int Pumps;                       // cryo pumps working
        public double Helium, Deuterium, Hours, Tonnes;
        public double Pull, Limit = RailModel.SafetyGees;       // g at full thrust now, and the most allowed
        public double Trace;                    // seconds the replay of a shot has run

        public bool Evacuated { get { return Bore < RailStart.Ready && Chamber < RailStart.Ready; } }
        public bool Full { get { return Charged >= RailStart.Full; } }
        public bool TooLight { get { return Pull > Limit * (1.0 + 1e-9); } }

        /// <summary>The steps of a start-up, in the order they are thrown.</summary>
        public bool Done(int step)
        {
            switch (step)
            {
                case 0: return On;
                case 1: return Evacuated;
                case 2: return Cryo && CryoWorks;
                case 3: return Coils;
                case 4: return Regulator && RegulatorWorks;
                case 5: return Full || Lit;
                case 6: return Proved;
                case 7: return Target && TargetWorks;
                case 8: return Generator && GeneratorWorks;
                default: return Lit;
            }
        }

        /// <summary>It lights with the first eight done and the rail charged again after the test shot. The generator can wait.</summary>
        public bool Ready { get { if (!Line.Sound || !Full || Passed >= 0.0) return false; for (int i = 0; i < 8; i++) if (!Done(i)) return false; return true; } }

        /// <summary>How full a section is, S1 at 0.</summary>
        public double Cell(int i)
        {
            if (Lit) return 1.0;
            if (Passed < 0.0) return RailStart.Cell(Charged, i, Line.Sections);
            return i < (int)Passed ? 0.0 : (i > (int)Passed ? 1.0 : 1.0 - (Passed - i));
        }

        /// <summary>The section the charge has stopped short of, S1 at 0; -1 for none.</summary>
        public int Stopped { get { int b = Line.Broken; return On && Charge && b >= 0 && Charged >= RailStart.Limit(Line) - 1e-6 ? b : -1; } }

        /// <summary>The last shot played again, slowed: how far down the rail the slug is, 0 to 1, or -1 between shots; and whether it has just struck.</summary>
        public static double Replay(double clock, int sections, double worst, bool firing, out bool struck)
        {
            struck = false;
            double all = RailModel.Transit(sections, worst) * RailModel.Slowed;
            if (double.IsInfinity(all)) return -1.0;
            double t = clock % (all + (firing ? 0.9 : 3.0));
            struck = t >= all && t < all + 0.35;
            return t < all ? t / all * (t / all) : -1.0;
        }
    }

    /// <summary>The start-up panel of the rail reactor: the machine cut out of the plate, ten steps, what is in the ship, and the order to thrust.</summary>
    internal sealed class StartFace : BnwFace
    {
        internal const int Bus = 1, Purge = 2, Cryo = 3, Coils = 4, Regulator = 5, Charge = 6, Shot = 7, Target = 8, Generator = 9, Ignite = 10, Cap = 11, Guard = 12, Safety = 13, Thrust = 14;

        internal StartScene Now = new StartScene();
        private int refused = -1;           // the step whose lamp shows a refusal
        private double until;

        internal StartFace(string sheet) : base(sheet) { }

        /// <summary>A control that did nothing: the lamp of the step it wants goes red for a moment.</summary>
        internal void Refuse(int step) { refused = step; until = Clock + 1.6; }

        private const float RailLeft = 158f, RailRight = 888f, RailMid = 500f;
        private static readonly string[] Holes = Names("hole"), Grates = Names("grate"), Marks = Array.ConvertAll(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }, i => "S" + i);
        private static readonly string[][] Lenses = Array.ConvertAll(new[] { "w", "g", "y", "r" }, k => Names("lens", k)), Dark = Array.ConvertAll(new[] { "w", "g", "y", "r" }, k => Names("lens", k + "-off"));
        private static string[] Names(string stem, string tail = "") { string[] a = new string[11]; for (int n = 5; n <= 10; n++) a[n] = stem + n + tail; return a; }
        private const int White = 0, Green = 1, Yellow = 2, Red = 3;

        protected override void Lay()
        {
            StartScene s = Now;
            Machine(s);
            Steps(s);
            // What is in her.
            string glass = "glare";
            Needle((float)(s.On ? s.Battery1 : 0.0), 28f, 74f, 110f, 92f, glass, 60);
            Needle((float)(s.On ? s.Battery2 : 0.0), 146f, 74f, 110f, 92f, glass, 61);
            Needle((float)(s.On ? s.Load : 0.0), 264f, 74f, 110f, 92f, glass, 62);
            Needle((float)(s.On ? s.Bore : 0.0), 394f, 74f, 110f, 92f, glass, 63);
            Needle((float)(s.On ? s.Chamber : 0.0), 512f, 74f, 110f, 92f, glass, 64);
            Lamp("gen", s.Generating, 70);
            bool pumping = s.On && s.Purge, rough = Math.Max(s.Bore, s.Chamber) > RailStart.Turbine;
            Lamp("rough", pumping && rough, 71); Lamp("turbine", pumping && !rough, 72);
            Drums(s.Helium, 788f, 138f, 6, 0, 17.5f, 25f, 1); Drums(s.Deuterium, 788f, 101f, 6, 0, 17.5f, 25f, 2);
            Drums(s.Hours, 788f, 64f, 6, 1, 17.5f, 25f, 3); Drums(s.Tonnes, 788f, 27f, 6, 1, 17.5f, 25f, 4);
            // What she will pull, and the order.
            Needle((float)(s.On ? s.Pull / 8.0 : 0.0), 944f, 250f, 243f, 120f, "glareWide", 65);
            Lamp("standby", s.Lit && !s.Firing, 73); Lamp("ready", s.Lit && s.Able && !s.TooLight && !s.Firing, 74); Lamp("thrust", s.Firing, 75);
            Lamp("light", s.On && s.TooLight, 76);
            Lamp("rail", s.On && (s.Stopped >= 0 || (s.Line.Faults & (RailFault.Breech | RailFault.Length)) != 0 || s.Proved && s.Line.Worst < Worn), 77);
            Lamp("crossing", s.On && (s.Line.Faults & RailFault.Crossing) != 0 && Blink, 78);
            Capped("safety", "safetyCap", s.GuardUp, s.SafetyOff, 990f, 58f, 32f, 68f, Guard, Safety, 80);
            Paddle("wide", s.Thrust, 1120f, 58f, 58f, 78f, Thrust, 82);
        }

        private const double Worn = 0.9;                // a section worse than this shows yellow

        private void Machine(StartScene s)
        {
            int n = s.Line.Sections, across = Math.Max(RailModel.Least, Math.Min(RailModel.Most, n)), crossing = -1;
            float step = (RailRight - RailLeft) / across, wide = step - 8f;
            bool struck = false;
            double run = -1.0;
            if (s.Passed >= 0.0 && n > 0) run = s.Passed / n;
            else if (s.Lit && s.Line.Sound) run = StartScene.Replay(s.Trace, n, s.Line.Worst, s.Firing, out struck);
            int at = run >= 0.0 && run < 1.0 ? (int)(run * n) : -1;
            Pic("breech", 0f, 0f, Ease(0, s.On && s.Regulator && s.RegulatorWorks ? 0.75f : 0f, 0.25f));
            // A rail that is too short stands clear of whichever end it does not reach; one too long shows its first ten.
            int shift = s.Line.Breech ? 0 : Math.Max(0, across - n), stopped = s.Stopped;
            for (int i = 0; i < Math.Min(n, across); i++)
            {
                float a = RailLeft + (i + shift) * step + 4f, m = a + wide / 2f;
                bool here = at == i, seen = s.On && (s.Proved || s.Passed > i + 0.5), bad = s.On && (stopped == i || seen && !(s.Line.Condition[i] > 0.0));
                int kind = bad ? Red : (seen ? (s.Line.Condition[i] < Worn ? Yellow : Green) : White);
                float v = Ease(10 + i, here ? 1f : (bad ? (Blink ? 1f : 0.2f) : (s.On ? (float)s.Cell(i) * 0.78f : 0f)), here ? 0.7f : 0.2f);
                Pic(Holes[across], a, RailMid);
                Pic(Dark[kind][across], a, RailMid); Pic(Dark[kind][across], a, RailMid, 1f, true);
                Pic(Lenses[kind][across], a, RailMid, v); Pic(Lenses[kind][across], a, RailMid, v, true);
                Pic("bore", m, RailMid, Ease(20 + i, here ? 1f : 0f, 0.6f));
                Pic(Marks[i], m, 547f);
                if (!s.Line.Crossing[i]) continue;
                Pic(Grates[across], a, RailMid);
                crossing = i + shift;
                Pic("crossingName", m, 424f);
            }
            // RAIL is lettered under the second section, or clear of a crossing that has no business there.
            if (n > 0) Pic("railName", RailLeft + step * (crossing >= 0 && crossing <= 2 && across > 6 || crossing == 0 || crossing == 1 ? across - 1.5f : 1.5f), 424f);
            Lamp("trace", run >= 0.0 && run < 1.0, 79);
            Pic("coil", 0f, 0f, Ease(1, s.On && s.Coils ? 0.55f : 0f, 0.25f));
            float core = Ease(2, struck ? 1f : (s.Firing ? 0.7f : (s.Lit ? 0.45f : (s.On && s.Target && s.TargetWorks ? 0.2f : 0f))), 0.5f);
            if (s.Firing) { Pic("core-y-off", 0f, 0f); Pic("core-y", 0f, 0f, core); } else Pic("core-w", 0f, 0f, core);
            for (int i = 0; i < 5; i++) Pic("pump", PumpX[i], PumpY[i], Ease(30 + i, s.On && s.Cryo && i < s.Pumps ? 0.85f : 0f, 0.25f));
            Pic("target", 0f, 0f, Ease(3, s.On && s.Target && s.TargetWorks ? 0.75f : 0f, 0.25f));
            Pic("mhd", 0f, 0f, Ease(4, s.On && s.Generator && s.GeneratorWorks ? (s.Lit ? 0.8f : 0.25f) : 0f, 0.25f));
        }
        // Two pumps above the chamber, two below, one beside it.
        private static readonly float[] PumpX = { 956f, 1000f, 956f, 1000f, 1056f }, PumpY = { 568f, 568f, 438f, 438f, 534f };

        private void Steps(StartScene s)
        {
            int next = -1;
            for (int i = 0; i < 10 && next < 0; i++) if (!s.Done(i)) next = i;
            int stopped = s.Stopped;
            for (int i = 0; i < 10; i++)
            {
                float x = 58f + i * 88.5f;
                bool bad = refused == i && Clock < until || i == 5 && stopped >= 0, done = s.On && s.Done(i);
                string kind = bad ? "jewel-r" : (done ? "jewel-g" : "jewel-y"), dark = bad ? "jewel-r-off" : (done ? "jewel-g-off" : "jewel-y-off");
                float v = Ease(40 + i, bad || s.On && i == next ? (Blink ? 1f : 0.1f) : (done ? 0.85f : 0f), 0.3f);
                Pic(dark, x + 16f, 366f); Pic(kind, x + 16f, 366f, v);
                if (i == 6) { Lamp("once", s.Passed >= 0.0, 69); Press(x - 31f, 247f, 62f, 58f, Shot); }
                else if (i == 9) Capped("paddle", "cap", s.CapUp, s.Lit || s.Igniter, x, 238f, 34f, 76f, Cap, Ignite, 100);
                else Paddle("paddle", Thrown(s, i), x, 238f, 34f, 76f, i + 1, 90 + i);
            }
        }

        private static bool Thrown(StartScene s, int step)
        {
            switch (step)
            {
                case 0: return s.On;
                case 1: return s.Purge;
                case 2: return s.Cryo;
                case 3: return s.Coils;
                case 4: return s.Regulator;
                case 5: return s.Charge;
                case 7: return s.Target;
                default: return s.Generator;
            }
        }
    }

    /// <summary>What the engineering panel and its tube show: the running plant (LIVE) or a trial of one (SIM).</summary>
    internal sealed class RailScene
    {
        public int View;                        // 0 slug, 1 rail, 2 perf, 3 cooling
        public bool Trial;
        public bool On, Lit, Firing, Proved;
        public double[] Condition = new double[0], Charged = new double[0];
        public bool Crossing;                   // the crossing is wrong
        public bool Sound;
        public double Worst;
        public int Pumps;                       // cryo pumps fitted and working
        public double Cooling;                  // what they carry between them, in new pumps
        public double Ship, Dry, Laden;         // t
        public double Limit = RailModel.SafetyGees;
        public bool SafetyOff;
        public double Trace;

        public int Sections { get { return Condition.Length; } }
        public double Effective { get { return Sound ? RailModel.Effective(Sections, Worst) : 0.0; } }
        public double Pull { get { return Gees(Effective, Ship); } }
        public double Load { get { return Cooling > 0.0 ? RailModel.Heat / Cooling : double.PositiveInfinity; } }
        public bool Hot { get { return Load > 1.0 + 1e-9; } }
        public bool TooLight { get { return Pull > Limit * (1.0 + 1e-9); } }
        public static double Gees(double effective, double tonnes) { return tonnes > 0.0 ? RailModel.Thrust(effective) / (tonnes * 1000.0 * TorchPlant.G0) : 0.0; }
        public static double Lightest(double effective, double gees) { return RailModel.Lightest(effective, gees) / 1000.0; }
    }

    /// <summary>The trial the minus and plus keys set: another mass, rail, worst section or number of pumps.</summary>
    internal sealed class RailTrial
    {
        public double Mass = 0.6;               // from dry (0) to laden (1), by tenths
        public int Sections = RailModel.Standard, Pumps = 5;
        public double Worst = 1.0;

        /// <summary>One press of a key: which figure (0 mass, 1 sections, 2 worst section, 3 pumps), and up or down.</summary>
        public void Step(int which, int by)
        {
            if (which == 0) Mass = Tenth(Mass + 0.1 * by, 0.0, 1.0);
            else if (which == 1) Sections = Math.Max(RailModel.Least, Math.Min(RailModel.Most, Sections + by));
            else if (which == 2) Worst = Tenth(Worst + 0.1 * by, 0.6, 1.0);
            else Pumps = Math.Max(1, Math.Min(5, Pumps + by));
        }
        private static double Tenth(double v, double least, double most) { return Math.Max(least, Math.Min(most, Math.Round(v * 10.0) / 10.0)); }

        public RailScene Scene(RailScene live)
        {
            RailScene s = new RailScene { View = live.View, Trial = true, On = true, Lit = true, Proved = true, Sound = true, Worst = Worst, Pumps = Pumps, Cooling = Pumps, Dry = live.Dry, Laden = live.Laden, Limit = live.Limit, SafetyOff = live.SafetyOff, Trace = live.Trace };
            s.Ship = live.Dry + (live.Laden - live.Dry) * Mass;
            s.Condition = new double[Sections]; s.Charged = new double[Sections];
            for (int i = 0; i < Sections; i++) { s.Condition[i] = i == Math.Min(4, Sections - 1) ? Worst : 1.0; s.Charged[i] = 1.0; }
            s.Firing = !s.TooLight && (!s.Hot || s.SafetyOff);
            return s;
        }
    }

    /// <summary>The engineering panel: number drums, the tube's keys, what is holding thrust, and the trial. The tube's own picture is RailTube's.</summary>
    internal sealed class EngineeringFace : BnwFace
    {
        internal const int View = 1, Mode = 5, Less = 10, More = 20;        // View + 0..3, Less + 0..3, More + 0..3

        internal RailScene Now = new RailScene();
        internal RailTrial Trial = new RailTrial();
        internal double Flash;                  // of the tube, 0 to 1

        internal EngineeringFace(string sheet) : base(sheet) { }

        private static readonly string[] Views = { "view0", "view1", "view2", "view3" };

        protected override void Lay()
        {
            RailScene s = Now;
            double eff = s.Effective;
            Drums(s.Firing ? RailModel.Thrust(eff) / 1e6 : 0.0, 145.5f, 526f, 3, 2, 19f, 28f, 1);
            Drums(s.Firing ? RailModel.Exhaust(eff) / 1000.0 : 0.0, 268.5f, 526f, 5, 0, 19f, 28f, 2);
            Drums(s.Firing ? RailModel.He3PerHour : (s.Lit ? StandbyHe3 : 0.0), 410.5f, 526f, 5, 1, 19f, 28f, 3);
            Drums(s.On ? s.Pull : 0.0, 571.5f, 526f, 3, 2, 19f, 28f, 4);
            Drums(double.IsInfinity(s.Load) ? (s.Lit ? 999.9 : 0.0) : (s.Firing ? s.Load * 100.0 : (s.Lit ? StandbyLoad / s.Cooling : 0.0)), 704f, 526f, 4, 1, 19f, 28f, 5);
            for (int i = 0; i < 4; i++) { float y = 432f - i * 80f; Pic(Views[i], 0f, 0f, Ease(i, s.View == i ? 1f : 0f, 0.35f)); Press(22f, y - 4f, 74f, 62f, View + i); }
            Pic("flash", 0f, 0f, (float)Flash);
            Lamp("heldLight", s.On && s.TooLight, 10); Lamp("heldCooling", s.On && s.Hot, 11);
            Lamp("heldRail", s.On && (eff <= 0.0 && !s.Crossing || !s.Trial && !s.Proved), 12); Lamp("heldCrossing", s.On && s.Crossing, 13);
            Paddle("mode", s.Trial, 1031f, 330f, 44f, 70f, Mode, 14);
            double mass = s.Trial ? s.Ship : s.Dry + (s.Laden - s.Dry) * Trial.Mass;
            Drums(mass, 1038f, 256f, 4, 1, 19f, 30f, 6); Drums(Trial.Sections, 1057f, 182f, 2, 0, 19f, 30f, 7); Drums(Trial.Worst * 100.0, 1047.5f, 108f, 3, 0, 19f, 30f, 8); Drums(Trial.Pumps, 1066.5f, 34f, 1, 0, 19f, 30f, 9);
            for (int i = 0; i < 4; i++) { float y = 248f - i * 74f; Press(964f, y - 4f, 56f, 54f, Less + i); Press(1132f, y - 4f, 56f, 54f, More + i); }
        }

        internal static double StandbyLoad { get { return PlantConfig.Default.StandbyHeat * 100.0; } }        // % of one new pump
        private static double StandbyHe3 { get { return PlantConfig.Default.PelletHe3 / PlantConfig.Default.StandbyInterval * 3600.0; } }     // kg an hour
    }
}
