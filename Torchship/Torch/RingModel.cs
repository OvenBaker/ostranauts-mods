using System;
using System.Globalization;

namespace Torchship
{
    /// <summary>Why a control on the ring's panels did nothing. None: it did as asked.</summary>
    public enum RingNo
    {
        None = 0, NoPower, PumpLost, ChillerLost, NoSaltPump, Air, WaitForVacuum,
        Tripped, CoilsBroken, BanksBroken, MeteringBroken, CoilsWarm,
        LitAlready, NoFuel, LineWarm, TanksEmpty, NoField, FieldWeak, LeverForward, NotStable, KnobsLocked
    }

    /// <summary>What lost the field.</summary>
    public enum RingCollapse { None = 0, Hot, Power }

    /// <summary>What the ring gives at one place of its lever.</summary>
    public struct RingSetting { public double Thrust, Exhaust, He3, Loop, Pumps; }      // MN, km/s, kg an hour, kW into the salt, stock cryo pumps' worth

    /// <summary>One bulge of the field, or one pair of knobs: how big, and turned how far (radians).</summary>
    public struct RingBulge { public double Size, Shift; }

    /// <summary>
    /// One ring reactor as it stands. The first part is told to it by whoever runs it, before each turn: the room, its wall
    /// coolers, the ship's supply and load, the tanks, and what is broken. The second part is its own and is what a save keeps.
    /// </summary>
    public sealed class RingState
    {
        // ---- told to it
        public double Mass = 40.0;                               // t, the ship as she is, whatever is docked included
        public double He3 = 1000.0, Deuterium = 667.0;           // kg in the tanks
        public double LimitGees = RingModel.LimitTop;            // g: what holds her with the safety off
        public double Room = RingModel.RoomStart;                // °C, the reactor room's air; with no air, the walls and deck
        public bool Air = true;
        public double RoomKJ = RingModel.RoomKJ, RoomLoses = RingModel.RoomLoses;      // kJ a degree; kW it loses by itself for each degree above RoomSet
        public double RoomSet = RingModel.RoomStart;             // °C the wall coolers hold it at if they can
        public double RoomCooling;                               // kW the wall coolers and their radiators could take out of the room now (RESFRIAMENTO DA SALA)
        public double RoomCoolingMore;                           // kW more than that for each degree the room warms: warm air is easier to pump from
        public double CoolerKW, CoolerDraw;                      // kW they do take, and what they draw for it (DA SALA, CONSUMO)
        public readonly bool[] Radiators = new bool[2], LostRadiators = new bool[2];     // there, and there but broken: the panel's two lamps
        public double Energy, Capacity;                          // kWh in the ship's batteries, and what they hold
        public double BusLoad;                                   // kW, everything on the ship's supply (CARGA)
        public readonly bool[] LostPumps = new bool[2], LostChillers = new bool[4];      // broken or not fitted. Pump 1 and refrigerators 1, 2 stand on the left, aft first
        public readonly double[] Damage = new double[3];         // per cent: coils, field banks (the worse of the two), metering block. 100: broken or missing
        public bool Coils;                                       // the high-field coil set is fitted

        // ---- its own
        public bool Bus;                                         // it had power on its last turn
        public bool Vacuum, Fuel, Lit, Building, Falling, Starved, Tripped, Hand, Safety = true;
        public readonly bool[] Pumps = new bool[2], Chillers = new bool[4];              // switches
        public readonly double[] Going = new double[4];          // how far each refrigerator has got going, 0 to 1
        public double Salt = RingModel.SaltStart, KPa = RingModel.AirKPa, Kelvin = RingModel.Warm;
        public double Charge, Field, Built, Settle, Slower = 1.0, Rough = 1.0, Chilled, Lever;    // Charge: the field lever, 0 to 1. Lever: thrust, 0 (ESPERA) or 0.4 to 2
        public readonly RingBulge[] Trim = new RingBulge[3], Lumps = new RingBulge[3];   // the knobs, and the bulges they have to match
        public RingCollapse Collapse;                            // what lost the last field, until the next one is raised
        public readonly double[] Hit = new double[3];            // per cent that loss knocked off coils, banks and metering block; whoever runs it puts it on the parts and clears it

        // ---- the film on the chart: seconds of film run and K, oldest first
        public double Paper;
        private readonly double[] at = new double[RingModel.Marks], kelvin = new double[RingModel.Marks];
        private int first, marks;
        public int TraceCount { get { return marks; } }
        public void Trace(int i, out double paper, out double k) { int j = (first + i) % RingModel.Marks; paper = at[j]; k = kelvin[j]; }
        internal void Mark()
        {
            if (marks > 0 && Paper - at[(first + marks - 1) % RingModel.Marks] < RingModel.PenMark - 1e-6) return;
            if (marks == RingModel.Marks) { first = (first + 1) % RingModel.Marks; marks--; }
            int j = (first + marks++) % RingModel.Marks;
            at[j] = Paper; kelvin[j] = Kelvin;
            while (at[first] < Paper - RingModel.PaperSeconds - 60.0) { first = (first + 1) % RingModel.Marks; marks--; }
        }

        /// <summary>A number from 0 to 1, for the bulges of a new field and the time AUTO takes. A test gives its own.</summary>
        public Func<double> Random;
        private static readonly Random Dice = new Random();

        public RingState()
        {
            Random = Dice.NextDouble;
            double[] angles = { 0.7, 3.6, 5.2 };
            for (int i = 0; i < 3; i++) Trim[i] = new RingBulge { Size = 0.32, Shift = angles[i] };
        }

        // ---- kept in a save: one line of text, its own things only, the film left out
        private const string Mark1 = "ring1";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public string Save()
        {
            System.Text.StringBuilder b = new System.Text.StringBuilder(Mark1);
            foreach (bool f in Flags()) b.Append(f ? "|1" : "|0");
            foreach (double v in Values()) b.Append('|').Append(v.ToString("R", Inv));
            return b.ToString();
        }

        private bool[] Flags() { return new[] { Bus, Vacuum, Fuel, Lit, Building, Falling, Starved, Tripped, Hand, Safety, Pumps[0], Pumps[1], Chillers[0], Chillers[1], Chillers[2], Chillers[3] }; }
        private double[] Values()
        {
            return new[] { Salt, KPa, Kelvin, Charge, Field, Built, Settle, Slower, Rough, Chilled, Lever, (double)(int)Collapse, Going[0], Going[1], Going[2], Going[3],
                Trim[0].Size, Trim[0].Shift, Trim[1].Size, Trim[1].Shift, Trim[2].Size, Trim[2].Shift, Lumps[0].Size, Lumps[0].Shift, Lumps[1].Size, Lumps[1].Shift, Lumps[2].Size, Lumps[2].Shift };
        }

        /// <summary>Reads back what Save wrote. False, with nothing changed, for anything else.</summary>
        public bool Load(string text)
        {
            const int flags = 16, values = 28;
            string[] p = (text ?? "").Split('|');
            if (p.Length != 1 + flags + values || p[0] != Mark1) return false;
            bool[] f = new bool[flags];
            double[] v = new double[values];
            for (int i = 0; i < flags; i++) f[i] = p[1 + i] == "1";
            for (int i = 0; i < values; i++) if (!double.TryParse(p[1 + flags + i], NumberStyles.Float, Inv, out v[i]) || double.IsNaN(v[i]) || double.IsInfinity(v[i])) return false;
            Bus = f[0]; Vacuum = f[1]; Fuel = f[2]; Lit = f[3]; Building = f[4]; Falling = f[5]; Starved = f[6]; Tripped = f[7]; Hand = f[8]; Safety = f[9];
            Pumps[0] = f[10]; Pumps[1] = f[11];
            for (int i = 0; i < 4; i++) { Chillers[i] = f[12 + i]; Going[i] = v[12 + i]; }
            Salt = v[0]; KPa = v[1]; Kelvin = v[2]; Charge = v[3]; Field = v[4]; Built = v[5]; Settle = v[6]; Slower = v[7]; Rough = v[8]; Chilled = v[9]; Lever = v[10];
            Collapse = (RingCollapse)(int)v[11];
            for (int i = 0; i < 3; i++)
            {
                Trim[i] = new RingBulge { Size = v[16 + 2 * i], Shift = v[17 + 2 * i] };
                Lumps[i] = new RingBulge { Size = v[22 + 2 * i], Shift = v[23 + 2 * i] };
            }
            return true;
        }
    }

    /// <summary>
    /// The ring's sums: its cooling, the field with the bulges tuned out by hand, and what the thrust lever asks for. They are the
    /// approved design page's (ring.js, frozen 28 December 2026), name for name, and the tests hold the two together. Which figures
    /// are the author's and which are proposals is in docs/RING.md. The room, its coolers, the batteries and the ship's own load
    /// are the page's stand-ins for the game, so here they are only told to it. Units: seconds, K, kW, kJ, MN, km/s, kg, t, radians.
    /// </summary>
    public static class RingModel
    {
        // the lever
        public const double Thrust = 2.67, Exhaust = 18000.0, He3 = 320.0, PumpsWorth = 6.1;     // the economical mark
        public const double TopThrust = 3.64, TopExhaust = 13200.0, CoilThrust = 4.0, CoilExhaust = 16000.0;     // the end, and the end with the high-field coil set
        public const double Least = 0.4, Economical = 1.0, Most = 2.0;                           // places on the lever: lowest running, the mark, the end
        public const double HoldHe3 = 3.0, HoldLoop = 14.0 / 3.0;
        public const double PumpKW = 11.42 / 3.0;                // kW into the salt for each stock cryo pump's worth of heat
        public const double FuelPerHe3 = 1.0 + 2.0 / 3.0;        // kg from the tanks for each kg of helium-3
        public const double DeuteriumPerHe3 = FuelPerHe3 - 1.0;
        public const double SafetyGees = 2.0, LimitTop = 8.0, DangerGees = 5.0;
        // cooling
        public const int ChillerCount = 4;
        public const double Chill = 19.6 / 3.0, Flow = 39.2 / 3.0, GetGoing = 120.0;             // kW a refrigerator moves, kW a pump moves, seconds for a refrigerator to get going
        public const double Cold = 20.0, Amber = 26.0, Lost = 32.0, Reserve = 4700.0 / 3.0, AlarmMinutes = 5.0;     // K; kJ between cold and lost; minutes left at which the alarm goes
        public const double Warm = 293.0, Cooldown = 19200.0, Leak = 2.0 / 3.0, ChargingKW = 14.0 / 3.0;
        public const double SaltStart = 20.0, SaltKJ = 780.0, SaltOut = 21.7 / 400.0, SaltWarn = 430.0, SaltHot = 440.0, SaltFull = 460.0, SaltTop = 500.0, SaltKg = 500.0;
        public const double RoomStart = 20.0, RoomWarn = 50.0, RoomAmber = 60.0, RoomKJ = 2330.0, RoomLoses = 0.0625;    // the last two are the page's room, for want of a real one
        // starting
        public static readonly double[] SettleMinutes = { 45.0, 60.0, 70.0 };                    // AUTO's time: least, likeliest, most
        public const double Climb = 300.0, Down = 90.0;
        public const double StartKW = 250.0, Slow = 0.5;                                         // at NORMAL, refrigerators included; how much longer on wholly damaged coils
        public const double GeneratorKW = 250.0;                                                 // what its own generator puts back into the batteries
        public const double PanelKW = 1.0, VacuumKW = 4.0, HoldingKW = 0.5, CirculationKW = 2.0;
        public const double AirKPa = 100.0, Vac = 0.01, Poor = 0.1, Pumping = 180.0, Leaking = 480.0;
        public const double ChillLine = 240.0, LineWarm = 300.0, LineCold = 24.0;
        // the field
        public const double Green = 0.28;
        public const double JitterMost = 0.4, JitterEdge = 0.35, JitterFar = 1.0, JitterCalm = 5.0, JitterFade = 90.0, JitterBack = 60.0;
        public const double TrimLeast = 0.05, TrimMost = 0.8, HandSize = 0.004, HandShift = 0.012;
        private static readonly double[] LumpLeast = { 0.28, 0.24, 0.18 }, LumpMost = { 0.42, 0.38, 0.32 };
        private static readonly double[] DamageLeast = { 8.0, 12.0, 5.0 }, DamageMore = { 32.0, 48.0, 25.0 };
        /// <summary>How many bulges each pair of knobs works on: APERTO, VIÉS, GIRO.</summary>
        public static readonly int[] Waves = { 2, 3, 5 };
        // the chart
        public const double PaperSeconds = 1800.0, PenMark = 5.0;
        internal const int Marks = 400;

        private const double G = 9.80665, Turn2 = 2.0 * Math.PI;
        private static double Clamp(double v, double a = 0.0, double b = 1.0) { return v > a ? (v < b ? v : b) : a; }

        // ---------------------------------------------------------------- the lever

        /// <summary>
        /// What the ring gives with the lever here. 0 is ESPERA (hold); 0.4 to 1 is a share of the economical setting; 1 to 2 runs from
        /// there to the end, the exhaust falling evenly. The stock coils keep thrust times exhaust the same, the high-field set raises thrust evenly.
        /// </summary>
        public static RingSetting Setting(double lever, bool coils = false)
        {
            RingSetting r = new RingSetting();
            if (!(lever >= Least)) { r.He3 = HoldHe3; r.Loop = HoldLoop; r.Pumps = 2.0 * HoldLoop / PumpKW; return r; }
            double t = Clamp(lever - 1.0);
            r.Exhaust = Exhaust + ((coils ? CoilExhaust : TopExhaust) - Exhaust) * t;
            r.Thrust = lever <= 1.0 ? Thrust * lever : (coils ? Thrust + (CoilThrust - Thrust) * t : Thrust * Exhaust / r.Exhaust);
            double share = r.Thrust / r.Exhaust / (Thrust / Exhaust);
            r.He3 = He3 * share; r.Pumps = PumpsWorth * share; r.Loop = r.Pumps / 2.0 * PumpKW;
            return r;
        }

        /// <summary>The highest place on the lever that gives no more than this many MN; 0 if even the lowest gives more.</summary>
        public static double LeverFor(double thrust, bool coils = false)
        {
            const double slack = 1.0 + 1e-9;
            if (Thrust * Least > thrust * slack) return 0.0;
            if (Setting(Most, coils).Thrust <= thrust * slack) return Most;
            if (thrust <= Thrust) return Clamp(thrust / Thrust, Least, 1.0);
            return 1.0 + Clamp(coils ? (thrust - Thrust) / (CoilThrust - Thrust) : (Thrust * Exhaust / thrust - Exhaust) / (TopExhaust - Exhaust));
        }

        /// <summary>The game's own control runs 0 to 1. Its middle is the economical mark, its end the lever's end, and a fifth of the way the lowest running setting.</summary>
        public static double ToSlide(double lever) { return lever / Most; }
        /// <summary>The place the lever comes to rest at for the game's control here: below half the lowest setting it falls back to hold, between there and the lowest it goes up to it.</summary>
        public static double FromSlide(double slide)
        {
            double lever = Clamp(slide) * Most;
            return lever < Least / 2.0 ? 0.0 : Math.Max(Least, lever);
        }

        public static double Limit(RingState s) { return s.Safety ? SafetyGees : s.LimitGees; }
        /// <summary>g for this many MN on the ship as she is.</summary>
        public static double Pull(RingState s, double thrust) { return thrust * 1000.0 / (s.Mass * G); }
        /// <summary>What the lever may have on this ship: the safety, or the limit with it off, eases it back to a setting that keeps under it.</summary>
        public static double Allowed(RingState s) { return Math.Min(s.Lever, LeverFor(Limit(s) * s.Mass * G / 1000.0, s.Coils)); }
        /// <summary>
        /// Why a course may not be flown, or null. On a course the ring eases back along its lever as the ship lightens, so it is refused only
        /// when even the lowest setting would pull too much. peakGees: the most the course would pull so eased.
        /// </summary>
        public static string Refusal(double peakGees, double limitGees, bool safety)
        {
            double limit = safety ? Math.Min(limitGees, SafetyGees) : limitGees;
            if (peakGees <= limit * (1.0 + 1e-6)) return null;
            return "SHIP TOO LIGHT FOR THIS COURSE. At the lowest setting it would reach " + peakGees.ToString("0.0#", CultureInfo.InvariantCulture) + " g against a limit of " + limit.ToString("0.##", CultureInfo.InvariantCulture)
                + " g. The lightest ship that may fly is " + (Math.Ceiling(Thrust * Least * 10000.0 / (limit * G) - 1e-6) / 10.0).ToString("0.0", CultureInfo.InvariantCulture) + " t.";
        }
        public static bool TooLight(RingState s) { return s.Lever >= Least && Allowed(s) < s.Lever - 1e-6; }
        public static RingSetting Running(RingState s) { return s.Lit ? Setting(Allowed(s), s.Coils) : new RingSetting(); }
        public static double Gees(RingState s) { return Pull(s, Running(s).Thrust); }
        /// <summary>Hours of fuel at the lever's present setting, by whichever of the two runs out first.</summary>
        public static double Hours(RingState s) { return Math.Min(s.He3, s.Deuterium / DeuteriumPerHe3) / Setting(Allowed(s), s.Coils).He3; }

        // ---------------------------------------------------------------- cooling

        /// <summary>Salt pumps running.</summary>
        public static int Moving(RingState s) { int n = 0; for (int i = 0; i < 2; i++) if (s.Pumps[i] && !s.LostPumps[i]) n++; return n; }
        /// <summary>Refrigerators going, those on their way in proportion.</summary>
        public static double Chilling(RingState s) { return s.Going[0] + s.Going[1] + s.Going[2] + s.Going[3]; }
        /// <summary>kW into the coils' loop. Each refrigerator not running lets an eighth of the whole heat through to it.</summary>
        public static double Heat(RingState s)
        {
            double leak = Leak * Clamp((Warm - s.Kelvin) / (Warm - Cold)), loop = s.Lit ? Running(s).Loop : HoldLoop * s.Field + (s.Building ? ChargingKW * s.Charge : 0.0);
            return Math.Max(leak, loop * (1.0 + (ChillerCount - Chilling(s)) / 4.0));
        }
        private static double SaltTakes(RingState s) { return Clamp((SaltFull - s.Salt) / (SaltFull - SaltHot)); }
        /// <summary>kW that can go from the coils into the salt now, whether or not there is that much.</summary>
        public static double Cooling(RingState s) { return Math.Min(Chilling(s) * Chill, Moving(s) * Flow) * SaltTakes(s); }
        /// <summary>kW that does (DO ANEL). It is also what the refrigerators draw.</summary>
        public static double Shed(RingState s) { return s.Kelvin > Cold + 1e-6 ? Cooling(s) : Math.Min(Heat(s), Cooling(s)); }
        private static double PerK(double k) { return k < Lost ? Reserve / (Lost - Cold) : Cooldown / (Warm - Lost); }
        /// <summary>kW the salt gives the room (SAL PARA O AR): the air, or the walls and deck where there is none.</summary>
        public static double Leaks(RingState s) { return SaltOut * (s.Salt - s.Room); }
        /// <summary>What wall coolers holding the room to its set heat would take out of it, of what they could.</summary>
        public static double Coolers(RingState s) { return Coolers(s, s.RoomCooling); }
        private static double Coolers(RingState s, double could)
        {
            double over = s.Room - s.RoomSet;
            return Math.Min(could, Math.Max(0.0, Leaks(s) - s.RoomLoses * over + over * s.RoomKJ / 300.0));
        }
        /// <summary>Minutes until the coils are lost as things stand, or -1 if they are not warming.</summary>
        public static double MinutesLeft(RingState s)
        {
            double over = Heat(s) - Cooling(s);
            return s.Kelvin < Lost && over > 0.01 ? (Lost - s.Kelvin) * PerK(0.0) / over / 60.0 : -1.0;
        }
        /// <summary>The overheat alarm. It only warns.</summary>
        public static bool Alarm(RingState s)
        {
            if (s.Room >= RoomWarn) return true;
            if (!(s.Field > 0.0)) return false;
            if (s.Salt >= SaltWarn) return true;
            double m = MinutesLeft(s);
            return m >= 0.0 && (m < AlarmMinutes || s.Kelvin >= Amber);
        }
        /// <summary>Hours until the alarm if everything stays as it is now, or -1 if two days go by without it.</summary>
        public static double HoursLeft(RingState s)
        {
            const double dt = 120.0;
            double salt = s.Salt, room = s.Room, hours = -1.0;
            for (double t = 0.0; t <= 48.0 * 3600.0; t += dt)
            {
                if (Alarm(s)) { hours = t / 3600.0; break; }
                double leak = Leaks(s), gone = Coolers(s, s.RoomCooling + s.RoomCoolingMore * (s.Room - room)) + s.RoomLoses * (s.Room - s.RoomSet);
                s.Salt += (Shed(s) - leak) * dt / SaltKJ;
                s.Room += (leak - gone) * dt / s.RoomKJ;
            }
            s.Salt = salt; s.Room = room;
            return hours;
        }

        // ---------------------------------------------------------------- the field

        /// <summary>One time to a stable field on AUTO, in seconds, most often near the middle figure.</summary>
        public static double DrawSettle(Func<double> random)
        {
            double a = SettleMinutes[0], c = SettleMinutes[1], b = SettleMinutes[2], u = random(), m = (c - a) / (b - a);
            return 60.0 * (u < m ? a + Math.Sqrt(u * (b - a) * (c - a)) : b - Math.Sqrt((1.0 - u) * (b - a) * (b - c)));
        }
        private static double SlowerOn(RingState s) { return 1.0 + Slow * s.Damage[0] / 100.0; }

        /// <summary>What the knobs leave of one bulge: its cosine and sine.</summary>
        public static void Left(RingState s, int i, out double cos, out double sin)
        {
            RingBulge a = s.Lumps[i], b = s.Trim[i];
            cos = a.Size * Math.Cos(a.Shift) - b.Size * Math.Cos(b.Shift);
            sin = a.Size * Math.Sin(a.Shift) - b.Size * Math.Sin(b.Shift);
        }
        private const int Round = 72;
        private static readonly double[] Cos = Basis(true), Sin = Basis(false);
        private static double[] Basis(bool cos)
        {
            double[] all = new double[3 * Round];
            for (int k = 0; k < 3; k++) for (int i = 0; i < Round; i++) { double a = Waves[k] * i * Turn2 / Round; all[k * Round + i] = cos ? Math.Cos(a) : Math.Sin(a); }
            return all;
        }
        /// <summary>How far the shape strays from a circle at a place round the ring, jitter left out. 1 is the unit all these distances are in.</summary>
        public static double Stray(RingState s, double angle)
        {
            double d = 0.0, c, q;
            for (int k = 0; k < 3; k++) { Left(s, k, out c, out q); d += c * Math.Cos(Waves[k] * angle) + q * Math.Sin(Waves[k] * angle); }
            return d;
        }
        /// <summary>The bulges at their worst.</summary>
        public static double Lumpy(RingState s)
        {
            double c0, q0, c1, q1, c2, q2, most = 0.0;
            Left(s, 0, out c0, out q0); Left(s, 1, out c1, out q1); Left(s, 2, out c2, out q2);
            for (int i = 0; i < Round; i++)
                most = Math.Max(most, Math.Abs(c0 * Cos[i] + q0 * Sin[i] + c1 * Cos[Round + i] + q1 * Sin[Round + i] + c2 * Cos[2 * Round + i] + q2 * Sin[2 * Round + i]));
            return most;
        }
        public static bool Inside(RingState s) { return s.Field >= 1.0 && Lumpy(s) <= Green; }

        // Jitter. The nearer the loop is to the green the calmer it is, and held in the green it fades away. Rough runs from 1 to 0. The
        // last fiftieth is too small to see, so there it is gone, and gone means stable: never one without the other.
        private const double Last = 0.02;
        private static double Ease(double r) { return r + r * r - r * r * r; }
        private static double Uneased(double j) { double a = 0.0, b = 1.0; for (int i = 0; i < 30; i++) { double m = (a + b) / 2.0; if (Ease(m) < j) a = m; else b = m; } return b; }
        private static readonly double End = Uneased(Last);
        /// <summary>The jitter as a share of its largest.</summary>
        public static double Jitter(RingState s) { return s.Field <= 0.0 ? 0.0 : Math.Max(Ease(s.Rough), Inside(s) ? 0.0 : Last); }
        public static double Fuzz(RingState s) { return JitterMost * Jitter(s); }
        /// <summary>Ready to light: ESTÁVEL stays lit.</summary>
        public static bool Stable(RingState s) { return s.Rough <= 0.0 && Inside(s); }

        private static void Settling(RingState s, double dt)
        {
            double now = Math.Max(Last, Ease(s.Rough)), lumpy = Lumpy(s), to = JitterEdge + (1.0 - JitterEdge) * Clamp((lumpy - Green) / (JitterFar - Green));
            if (now > to + 1e-6) s.Rough = Uneased(Math.Max(to, now - dt / JitterCalm));
            else if (s.Field >= 1.0 && lumpy <= Green)
            {
                s.Rough -= dt * (s.Building ? s.Charge : 1.0) * (Uneased(JitterEdge) - End) / JitterFade;
                if (s.Rough <= End + 1e-9) s.Rough = 0.0;
            }
            else s.Rough = Uneased(Math.Min(to, now + dt / JitterBack));
        }

        private static double Between(Func<double> random, double a, double b) { return a + (b - a) * random(); }
        private static double Wrap(double a) { return ((a + Math.PI) % Turn2 + Turn2) % Turn2 - Math.PI; }

        /// <summary>A new field: how long AUTO will take, and three bulges well away from where the knobs stand.</summary>
        private static void Begin(RingState s)
        {
            Func<double> r = s.Random;
            s.Slower = SlowerOn(s); s.Settle = DrawSettle(r) * s.Slower; s.Built = 0.0; s.Rough = 1.0; s.Building = true; s.Starved = false; s.Collapse = RingCollapse.None;
            for (int i = 0; i < 3; i++)
            {
                RingBulge b;
                b.Size = Between(r, LumpLeast[i], LumpMost[i]) * (1.0 + 0.4 * s.Damage[0] / 100.0);
                double way = r() < 0.5 ? -1.0 : 1.0;
                b.Shift = s.Trim[i].Shift + way * Between(r, 60.0, 110.0) * Math.PI / 180.0;
                s.Lumps[i] = b;
            }
        }

        /// <summary>AUTO turning its own knobs: while the field builds, just fast enough to leave the jitter the time it needs to fade; after that, as fast as it can.</summary>
        private static void SelfTune(RingState s, double dt)
        {
            double enter = s.Settle - JitterFade, share = 1.0;
            if (s.Building && s.Built < enter) { double p = Lumpy(s); if (p > Green) share = Math.Min(1.0, (1.0 - Green * 0.999 / p) * dt * s.Charge / (enter - s.Built)); }
            for (int i = 0; i < 3; i++)
            {
                s.Trim[i].Size += Clamp((s.Lumps[i].Size - s.Trim[i].Size) * share, -HandSize * dt, HandSize * dt);
                s.Trim[i].Shift += Clamp(Wrap(s.Lumps[i].Shift - s.Trim[i].Shift) * share, -HandShift * dt, HandShift * dt);
            }
        }

        private static void Fail(RingState s, RingCollapse why)
        {
            if (s.Field <= 0.0) return;
            double at = s.Lit ? Allowed(s) / 2.0 : 0.0;
            for (int i = 0; i < 3; i++)
            {
                double v = Math.Floor((DamageLeast[i] + DamageMore[i] * at) * s.Field + 0.5);
                s.Hit[i] += v; s.Damage[i] = Math.Min(100.0, s.Damage[i] + v);
            }
            s.Field = s.Built = s.Settle = 0.0; s.Rough = 1.0; s.Building = s.Lit = s.Falling = false; s.Tripped = true; s.Collapse = why;
        }

        // ---------------------------------------------------------------- the controls. Each returns why not, or None when it did as asked.

        public static RingNo ToggleVacuum(RingState s) { if (!s.Bus) return RingNo.NoPower; s.Vacuum = !s.Vacuum; return RingNo.None; }
        public static RingNo TogglePump(RingState s, int i)
        {
            if (!s.Bus) return RingNo.NoPower;
            if (s.LostPumps[i]) return RingNo.PumpLost;
            s.Pumps[i] = !s.Pumps[i];
            return RingNo.None;
        }
        public static RingNo ToggleChiller(RingState s, int i)
        {
            if (!s.Bus) return RingNo.NoPower;
            if (s.LostChillers[i]) return RingNo.ChillerLost;
            if (s.Chillers[i]) { s.Chillers[i] = false; return RingNo.None; }
            if (Moving(s) == 0) return RingNo.NoSaltPump;
            if (s.KPa > Vac * 1.05 && !(Chilling(s) > 0.0)) return s.Vacuum ? RingNo.WaitForVacuum : RingNo.Air;
            s.Chillers[i] = true;
            return RingNo.None;
        }
        /// <summary>The fuel line's temperature (LINHA K).</summary>
        public static double LineK(RingState s) { return LineWarm + (LineCold - LineWarm) * s.Chilled; }
        public static RingNo ToggleFuel(RingState s) { if (!s.Bus) return RingNo.NoPower; s.Fuel = !s.Fuel; if (!s.Fuel) s.Lit = false; return RingNo.None; }

        /// <summary>Why the field will not start to climb.</summary>
        public static RingNo Blocked(RingState s)
        {
            if (!s.Bus) return RingNo.NoPower;
            if (s.Tripped) return RingNo.Tripped;
            for (int i = 0; i < 3; i++) if (s.Damage[i] >= 100.0) return RingNo.CoilsBroken + i;
            return s.Kelvin > Amber ? RingNo.CoilsWarm : RingNo.None;
        }
        /// <summary>The field lever, 0 to 1 (NORMAL). It goes where it is put; the answer says why the field will not climb.</summary>
        public static RingNo SetField(RingState s, double share)
        {
            double was = s.Charge;
            s.Charge = Clamp(share);
            if (s.Charge > 0.0) return !(was > 0.0) && s.Field <= 0.0 ? Blocked(s) : RingNo.None;
            s.Tripped = false;
            if (s.Field > 0.0 && !s.Falling) { s.Lit = s.Building = s.Starved = false; s.Falling = true; }
            return RingNo.None;
        }
        /// <summary>ACENDER.</summary>
        public static RingNo Light(RingState s)
        {
            if (s.Lit) return RingNo.LitAlready;
            if (!s.Bus) return RingNo.NoPower;
            if (!s.Fuel) return RingNo.NoFuel;
            if (s.Chilled < 1.0) return RingNo.LineWarm;
            if (s.He3 <= 0.0 || s.Deuterium <= 0.0) return RingNo.TanksEmpty;
            if (s.Falling || s.Field <= 0.0) return RingNo.NoField;
            if (s.Field < 1.0) return RingNo.FieldWeak;
            if (s.Lever >= Least) return RingNo.LeverForward;
            if (!Stable(s)) return RingNo.NotStable;
            s.Lit = true; s.Building = false;
            return RingNo.None;
        }
        /// <summary>A tuning knob, turned by hand; it takes the tuning off AUTO. Lit, the ring holds its own shape and the knobs do nothing.</summary>
        public static RingNo TurnSize(RingState s, int i, double value) { if (s.Lit) return RingNo.KnobsLocked; s.Hand = true; s.Trim[i].Size = Clamp(value, TrimLeast, TrimMost); return RingNo.None; }
        public static RingNo TurnShift(RingState s, int i, double value) { if (s.Lit) return RingNo.KnobsLocked; s.Hand = true; s.Trim[i].Shift = value; return RingNo.None; }

        // ---------------------------------------------------------------- time

        /// <summary>kW the reactor asks of the ship's supply. The field lever's draw covers the refrigerators too. Lit, its own generator carries it.</summary>
        public static double Load(RingState s)
        {
            if (!s.Bus) return 0.0;
            double shed = Shed(s);
            return PanelKW + (s.Vacuum ? (s.KPa > Vac ? VacuumKW : HoldingKW) : 0.0) + Moving(s) * CirculationKW + (s.Building ? Math.Max(StartKW * s.Charge, shed) : shed);
        }

        private static void PowerLost(RingState s)
        {
            s.Vacuum = s.Fuel = false;
            s.Pumps[0] = s.Pumps[1] = false;
            for (int i = 0; i < 4; i++) s.Chillers[i] = false;
            if (s.Building) { s.Building = false; s.Falling = s.Starved = s.Tripped = true; }     // a field that never settled sinks away
            else if (s.Field > 0.0 && !s.Falling) Fail(s, RingCollapse.Power);                    // one that is up is lost all at once
        }

        /// <summary>
        /// One turn, of a second at most. power: the ship's supply can carry it now (lit, its own generator does). The room is not
        /// moved here, nor is fuel taken: the salt gives the room Leaks(s) kW as it stood before the turn, and the burn is Running(s).He3.
        /// </summary>
        public static void Second(RingState s, double dt, bool power)
        {
            bool had = s.Bus;
            s.Bus = power;
            if (had && !power) PowerLost(s);
            for (int i = 0; i < 2; i++) if (s.LostPumps[i]) s.Pumps[i] = false;             // mended or replaced, they need switching on again
            for (int i = 0; i < 4; i++) if (s.LostChillers[i]) s.Chillers[i] = false;
            // vacuum: on a scale of tens, quick at first and slower as it gets thin
            double thin = Math.Log10(s.KPa), floor = Math.Log10(Vac);
            s.KPa = s.Vacuum ? Math.Max(Vac, Math.Pow(10.0, thin - (thin - floor + 0.3) * (1.0 - Math.Exp(-dt / Pumping)))) : Math.Min(AirKPa, s.KPa * Math.Pow(10.0, dt / Leaking));
            // refrigerators need vacuum and a salt pump all the time; without them they stop, and get going again by themselves
            bool may = Moving(s) > 0 && s.KPa < Poor;
            for (int i = 0; i < 4; i++) s.Going[i] = may && s.Chillers[i] && !s.LostChillers[i] ? Math.Min(1.0, s.Going[i] + dt / GetGoing) : 0.0;
            // coils and salt
            double made = Heat(s), can = Cooling(s), taken = Shed(s), into = made - (made > can || s.Kelvin > Cold ? can : made);
            s.Kelvin = Clamp(s.Kelvin + into * dt / PerK(s.Kelvin), Cold, Warm);
            s.Salt += (taken - Leaks(s)) * dt / SaltKJ;
            if (s.Field > 0.0 && s.Kelvin >= Lost - 1e-9) Fail(s, RingCollapse.Hot);
            // field: the same work whatever the lever, only slower
            if (s.Charge > 0.0 && s.Falling && !s.Starved) { s.Falling = false; s.Building = true; s.Built = s.Field * Climb * s.Slower; }
            if (s.Charge > 0.0 && s.Field <= 0.0 && !s.Building && Blocked(s) == RingNo.None) Begin(s);
            if (s.Building) s.Field = Clamp((s.Built + dt * s.Charge) / (Climb * s.Slower) + 1e-9);
            if ((s.Field > 0.0 || s.Building) && !s.Hand && !s.Falling && s.Bus) SelfTune(s, dt);
            if (s.Building) s.Built += dt * s.Charge; else if (s.Field >= 1.0) s.Built += dt;
            if (s.Field > 0.0 && !s.Lit) Settling(s, dt);        // lit, it holds its own shape
            if (s.Building && Stable(s)) s.Building = false;
            if (s.Falling) { s.Field = Math.Max(0.0, s.Field - dt / Down); if (s.Field <= 0.0) { s.Falling = false; s.Built = s.Settle = 0.0; s.Rough = 1.0; } }
            // fuel
            s.Chilled = Clamp(s.Chilled + (s.Fuel ? dt : -dt) / ChillLine);
            if (s.Lit && (s.He3 <= 0.0 || s.Deuterium <= 0.0)) s.Lit = false;
            // the film only moves while the panel has power
            if (s.Bus) { s.Paper += dt; s.Mark(); }
        }
    }
}
