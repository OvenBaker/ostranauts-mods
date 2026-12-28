// Ad Aspera fusion drive: the propulsion model.
//
// Pure calculation. No Unity, no game types, no statics that hold state. SI units and doubles throughout;
// the game adapter converts to and from AU and game epochs at its own boundary. Preview and execution call
// the same Step, so a plotted burn and a hand-flown one cost the same for the same commands.
//
// Rules are those of the working design of 14 December 2026, section 4. Coefficients live in TorchConfig.
using System;

namespace Torchship
{
    /// <summary>Every tunable number in one place. Bump Version when a value changes what a saved course means.</summary>
    public sealed class TorchConfig
    {
        public int Version = 1;
        public double G0 = 9.81;                         // m/s2 per g
        public double RatedThrustPerFeeder = 652365.0;   // N at x = 1 and E = 1
        public double DirectedVelocity = PlantConfig.Default.SpeedFull;            // m/s of the fusion stream at E = 1: the plant's at FULL
        public double RatedX = 1.0;                      // output fraction without overdrive
        public double MechanicalX = 1.4;                 // output fraction with overdrive permitted
        public double OverdriveFeed = 1.25;              // y = x + this * max(0, x - 1)^2
        // The fuel split is the plant's pellet, for both drives: change it there.
        public double He3Fraction = PlantConfig.Default.He3Share;                  // of fusion reactants, by mass
        public double D2OPerHe3 = PlantConfig.Default.HeavyWaterPerHe3;            // kg heavy water drawn per kg helium-3
        public double OxygenPerHe3 = PlantConfig.Default.OxygenPerHe3;             // kg oxygen vented per kg helium-3, outside the chamber
        public double MassPerHe3 = PlantConfig.Default.MassPerHe3;                 // kg leaving the ship per kg helium-3
        public double SafetyG = 2.0;                     // torch safety ceiling of the continuous drive; a fixed-rate plant has its own (PlantFit.SafetyGees)
        public double HeatFeed = 0.25;                   // Q = F * (HeatFeed * y + HeatDrive * E * x^2 / y)
        public double HeatDrive = 0.75;
        public double CoolPerPump = 1.2;                 // Q a working cryo pump carries
        public double CoolPerFeed = 1.5;                 // Q the vented oxygen can carry, per F * y
        public double LinerHe3 = 12.0 * 5216.0;          // kg helium-3 one liner lasts at baseline wear
        public double LinerSeverity = 12.5;              // wear multiplier = 1 + this * max(0, E * (x/y)^2 - 1)^2
        public double LasersPerCapacitor = 2.0;
        public double FeedersPerRegulator = 2.0;
        public double IdleHe3PerSecond = 0.0;            // power-only drain; zero until the stock cost is measured
        public double PulseRate = 2.0;                   // pellets a feeder fires per second at rated output, as the game has it; below rated it skips whole pulses

        public static readonly TorchConfig Default = new TorchConfig();

        public TorchConfig Copy() { return (TorchConfig)MemberwiseClone(); }

        /// <summary>The same with a ring reactor's fuel split: liquid deuterium in place of heavy water, all of it burned.</summary>
        public TorchConfig OnRing()
        {
            TorchConfig c = Copy();
            c.D2OPerHe3 = RingModel.DeuteriumPerHe3; c.MassPerHe3 = RingModel.FuelPerHe3; c.OxygenPerHe3 = 0.0; c.He3Fraction = 1.0 / RingModel.FuelPerHe3;
            return c;
        }
    }

    /// <summary>Working reactor hardware, already reduced to what can actually fire.</summary>
    public struct TorchHardware
    {
        public double Lasers;      // L
        public double Feeders;     // F
        public double Pumps;       // active cryo pumps
        public bool Assisted;      // spare laser energy drives the late pulse; only matters when L > F

        // The plant of design R19, when the ship flies on it: what is switched in, the rate selected, and its figures.
        // With these set, the drive runs at fixed rates and the fields above are only what the old screens read.
        public bool UsePlant;
        public PlantFit Plant;
        public TorchRate Rate;
        public PlantConfig PlantCfg;

        /// <summary>The same reactor with the plant of design R19 in charge, at this rate.</summary>
        public TorchHardware OnPlant(PlantFit fit, TorchRate rate, PlantConfig cfg)
        {
            TorchHardware h = this;
            h.UsePlant = true; h.Plant = fit; h.Rate = rate; h.PlantCfg = cfg ?? PlantConfig.Default;
            return h;
        }

        /// <summary>What the plant gives at the rate selected, with no stepping down.</summary>
        public PlantOutput AtRate { get { return TorchPlant.Evaluate(Plant, Rate, PlantCfg ?? PlantConfig.Default); } }

        /// <summary>Applies the capacitor and regulator caps to the installed, working counts.</summary>
        public static TorchHardware From(double lasers, double capacitors, double feeders, double regulators, double pumps, bool assisted, TorchConfig cfg)
        {
            TorchHardware h;
            h.Lasers = Math.Max(0.0, Math.Min(lasers, capacitors * cfg.LasersPerCapacitor));
            h.Feeders = Math.Max(0.0, Math.Min(feeders, regulators * cfg.FeedersPerRegulator));
            h.Pumps = Math.Max(0.0, pumps);
            h.Assisted = assisted;
            h.UsePlant = false; h.Plant = new PlantFit(); h.Rate = TorchRate.Standby; h.PlantCfg = null;
            return h;
        }
    }

    /// <summary>The restrictions the pilot has set. Each is checked on every step, plotted or not.</summary>
    public struct TorchLimits
    {
        public bool TorchSafety;   // hold acceleration to SafetyG, or to the plant's own figure
        public bool Overdrive;     // permit output above rated
        public double OutputCap;   // FLOW: highest output fraction the pilot allows

        public static TorchLimits Normal { get { TorchLimits l; l.TorchSafety = true; l.Overdrive = false; l.OutputCap = 1.0; return l; } }
    }

    public struct TorchState
    {
        public double Epoch;               // s
        public double X, Y;                // m
        public double Vx, Vy;              // m/s
        public double DryMass;             // kg, everything that is not fusion fuel
        public double He3, D2O;            // kg aboard
        public double Liner;               // fraction of the liner left, 1 new to 0 spent

        public double WetMass { get { return DryMass + He3 + D2O; } }
    }

    public enum TorchMode { Coast, Burn }

    public struct TorchCommand
    {
        public TorchMode Mode;
        public double DirX, DirY;          // thrust direction; need not be normalised
        public double RequestG;            // acceleration asked for, in g
        public double Interval;            // s to cover
        public double StopAtDeltaV;        // m/s; a burn ends when it has delivered this. Zero or less: no such stop.
        public double ReserveHe3, ReserveD2O;   // kg the burn may not touch
    }

    /// <summary>What held the output where it was.</summary>
    public enum TorchLimit { None, Request, TorchSafety, OutputCap, Rated, Mechanical, Cooling, NoCooling, NoHardware, NoFuel }

    /// <summary>Why a step ended before its interval did.</summary>
    public enum TorchBoundary { None, RegimeChange, DeltaVReached, He3Empty, D2OEmpty, LinerSpent }

    public struct TorchResult
    {
        public TorchState State;           // after the step
        public double Elapsed;             // s actually covered
        public double Impulse;             // N s
        public double DeltaV;              // m/s delivered along the thrust direction
        public double DispX, DispY;        // m moved
        public double He3Used, D2OUsed, OxygenVented, MassLost;   // kg
        public double LinerUsed;           // fraction of a liner
        public double GStart, GEnd;        // delivered acceleration, in g
        public double GPeak;               // the most delivered over the whole result, in g: a plant that steps down peaks before the end
        public double XStart, XEnd;        // output fraction
        public TorchLimit Limit;
        public TorchBoundary Boundary;
    }

    public static class TorchModel
    {
        private const double Tiny = 1e-12;

        /// <summary>Relative directed energy. Parity is 1; laser-heavy builds exceed it only when assisted.</summary>
        public static double Energy(TorchHardware h)
        {
            if (h.Lasers <= 0.0 || h.Feeders <= 0.0) return 0.0;
            double e = 2.0 * h.Lasers / (h.Lasers + h.Feeders);
            return h.Assisted ? e : Math.Min(e, 1.0);
        }

        /// <summary>Thrust at output fraction 1, N.</summary>
        public static double RatedThrust(TorchHardware h, TorchConfig cfg)
        {
            if (h.UsePlant) return h.AtRate.Thrust;
            double e = Energy(h);
            return e <= 0.0 ? 0.0 : cfg.RatedThrustPerFeeder * h.Feeders * Math.Sqrt(e);
        }

        /// <summary>Feed factor: pellets needed for output x. Overdrive costs extra.</summary>
        public static double Feed(double x, TorchConfig cfg)
        {
            double over = Math.Max(0.0, x - cfg.RatedX);
            return x + cfg.OverdriveFeed * over * over;
        }

        /// <summary>Ship mass leaving per second at feed factor 1, kg/s.</summary>
        public static double MassRate(TorchHardware h, TorchConfig cfg)
        {
            if (h.UsePlant) return h.AtRate.MassLost;
            return cfg.MassPerHe3 * cfg.He3Fraction * (cfg.RatedThrustPerFeeder / cfg.DirectedVelocity) * h.Feeders;
        }

        /// <summary>Auxiliary heat to shed at output x.</summary>
        public static double Heat(TorchHardware h, double x, TorchConfig cfg)
        {
            if (x <= 0.0) return 0.0;
            double y = Feed(x, cfg);
            return h.Feeders * (cfg.HeatFeed * y + cfg.HeatDrive * Energy(h) * x * x / y);
        }

        private static bool Cool(TorchHardware h, double x, TorchConfig cfg)
        {
            double room = Math.Min(cfg.CoolPerPump * h.Pumps, cfg.CoolPerFeed * h.Feeders * Feed(x, cfg));
            return Heat(h, x, cfg) <= room * (1.0 + 1e-12);
        }

        /// <summary>Highest output the cooling sustains, up to cap.</summary>
        public static double CoolingCeiling(TorchHardware h, double cap, TorchConfig cfg)
        {
            if (h.Pumps <= 0.0 || cap <= 0.0) return 0.0;
            if (Cool(h, cap, cfg)) return cap;
            double lo = 0.0, hi = cap;
            for (int i = 0; i < 80; i++)
            {
                double mid = 0.5 * (lo + hi);
                if (Cool(h, mid, cfg)) lo = mid; else hi = mid;
            }
            return lo;
        }

        /// <summary>Highest output every enabled ceiling allows, and which one sets it.</summary>
        public static double OutputCeiling(TorchHardware h, TorchLimits limits, TorchConfig cfg, out TorchLimit why)
        {
            if (h.UsePlant) { PlantOutput at = h.AtRate; why = at.Thrust > 0.0 ? TorchLimit.Rated : TorchLimit.NoHardware; return at.Thrust > 0.0 ? 1.0 : 0.0; }
            if (RatedThrust(h, cfg) <= 0.0) { why = TorchLimit.NoHardware; return 0.0; }
            double machine = limits.Overdrive ? cfg.MechanicalX : cfg.RatedX;
            double cap = machine;
            why = limits.Overdrive ? TorchLimit.Mechanical : TorchLimit.Rated;
            if (limits.OutputCap < cap) { cap = Math.Max(0.0, limits.OutputCap); why = TorchLimit.OutputCap; }
            if (h.Pumps <= 0.0) { why = TorchLimit.NoCooling; return 0.0; }
            double cool = CoolingCeiling(h, cap, cfg);
            if (cool < cap) { cap = cool; why = TorchLimit.Cooling; }
            return cap;
        }

        /// <summary>Liner wear multiplier at output x.</summary>
        public static double LinerWear(TorchHardware h, double x, TorchConfig cfg)
        {
            if (h.UsePlant) return 0.0;      // design R18: burning adds no liner wear of ours
            if (x <= 0.0) return 1.0;
            double r = x / Feed(x, cfg);
            double over = Math.Max(0.0, Energy(h) * r * r - 1.0);
            return 1.0 + cfg.LinerSeverity * over * over;
        }

        /// <summary>The acceleration ceiling for this command, m/s2, and whether the torch safety set it.</summary>
        private static double AccelCap(TorchLimits limits, double requestG, TorchConfig cfg, out bool safety)
        {
            double a = Math.Max(0.0, requestG) * cfg.G0;
            safety = limits.TorchSafety && a > cfg.SafetyG * cfg.G0;
            return safety ? cfg.SafetyG * cfg.G0 : a;
        }

        /// <summary>What the drive would deliver right now, in g, for a request. Changes nothing.</summary>
        public static double DeliveredG(TorchState s, TorchHardware h, TorchLimits limits, double requestG, TorchConfig cfg, out double x, out TorchLimit why)
        {
            if (h.UsePlant)
            {
                PlantConfig pc = h.PlantCfg ?? PlantConfig.Default;
                TorchRate run = TorchPlant.Allowed(h.Plant, h.Rate, s.WetMass, requestG, limits.TorchSafety, pc);
                PlantOutput o = TorchPlant.Evaluate(h.Plant, run, pc), top = h.AtRate;
                x = top.Thrust > 0.0 ? o.Thrust / top.Thrust : 0.0;
                why = run != h.Rate ? (limits.TorchSafety ? TorchLimit.TorchSafety : TorchLimit.Request) : TorchLimit.Rated;
                return TorchPlant.Gees(o, s.WetMass);
            }
            bool safety;
            double aCap = AccelCap(limits, requestG, cfg, out safety);
            double ceil = OutputCeiling(h, limits, cfg, out why);
            double rated = RatedThrust(h, cfg), m = s.WetMass;
            x = 0.0;
            if (aCap <= 0.0 || ceil <= 0.0 || m <= 0.0) { if (aCap <= 0.0) why = TorchLimit.Request; return 0.0; }
            double need = aCap * m / rated;
            if (need >= ceil) { x = ceil; return rated * x / m / cfg.G0; }
            x = need; why = safety ? TorchLimit.TorchSafety : TorchLimit.Request;
            return aCap / cfg.G0;
        }

        // ------------------------------------------------------------------------------------------------ Step

        /// <summary>
        /// Advances one stretch in which the same thing limits the drive. Returns early, with the reason, when
        /// that changes: a ceiling takes over, a delta-v target is met, a tank reaches its reserve, the liner is
        /// spent. It never grants a whole interval of impulse for part of the fuel.
        /// </summary>
        public static TorchResult Step(TorchState s, TorchHardware h, TorchLimits limits, TorchCommand cmd, TorchConfig cfg)
        {
            TorchResult r = new TorchResult();
            double dt = Math.Max(0.0, cmd.Interval);
            double len = Math.Sqrt(cmd.DirX * cmd.DirX + cmd.DirY * cmd.DirY);
            double ux = len > 0.0 ? cmd.DirX / len : 0.0, uy = len > 0.0 ? cmd.DirY / len : 0.0;
            double m0 = s.WetMass;
            if (h.UsePlant) return PlantStep(r, s, h, limits, cmd, cfg, dt, len, ux, uy, m0);

            bool safety;
            double aCap = AccelCap(limits, cmd.RequestG, cfg, out safety);
            TorchLimit ceilWhy;
            double ceil = OutputCeiling(h, limits, cfg, out ceilWhy);
            double rated = RatedThrust(h, cfg);

            // Fuel the burn may use, as ship mass: both tanks drain in a fixed ratio, so the scarcer one sets it.
            double he = Math.Max(0.0, s.He3 - Math.Max(0.0, cmd.ReserveHe3)), d2o = Math.Max(0.0, s.D2O - Math.Max(0.0, cmd.ReserveD2O));
            double budgetHe = he * cfg.MassPerHe3, budgetD = d2o * cfg.MassPerHe3 / cfg.D2OPerHe3;
            double budget = Math.Min(budgetHe, budgetD);
            TorchBoundary dry = budgetHe <= budgetD ? TorchBoundary.He3Empty : TorchBoundary.D2OEmpty;

            bool burn = cmd.Mode == TorchMode.Burn && dt > 0.0 && len > 0.0 && aCap > 0.0 && ceil > 0.0 && rated > 0.0 && m0 > 0.0;
            if (burn && budget <= Tiny * m0)
            {
                burn = false; r.Limit = TorchLimit.NoFuel; r.Boundary = dry;
            }
            if (!burn)
            {
                if (cmd.Mode == TorchMode.Burn && r.Limit == TorchLimit.None)
                    r.Limit = aCap <= 0.0 || len <= 0.0 ? TorchLimit.Request : ceilWhy;
                return Finish(r, s, dt, 0.0, 0.0, 0.0, 0.0, ux, uy, cfg);
            }

            double c = MassRate(h, cfg);                          // kg/s of ship mass at feed factor 1
            double hePerMass = 1.0 / cfg.MassPerHe3;              // kg helium-3 per kg of ship mass lost
            double linerLeft = Math.Max(0.0, s.Liner);
            double wantDv = cmd.StopAtDeltaV > 0.0 ? cmd.StopAtDeltaV : double.PositiveInfinity;
            double need = aCap * m0 / rated;

            double t, m1, dv, along, impulse, liner;
            TorchBoundary end = TorchBoundary.None;

            if (need >= ceil * (1.0 + 1e-12))
            {
                // Output held at a ceiling: constant thrust and flow, acceleration rising as mass falls.
                double x = ceil, y = Feed(x, cfg), thrust = rated * x, rate = c * y, ve = thrust / rate;
                double wear = LinerWear(h, x, cfg) * hePerMass / cfg.LinerHe3;     // liner fraction per kg of mass lost
                t = dt;
                Earlier(ref t, ref end, budget / rate, dry);
                Earlier(ref t, ref end, (m0 - thrust / aCap) / rate, TorchBoundary.RegimeChange);
                if (!double.IsInfinity(wantDv)) Earlier(ref t, ref end, m0 * (1.0 - Math.Exp(-wantDv / ve)) / rate, TorchBoundary.DeltaVReached);
                if (linerLeft > 0.0) Earlier(ref t, ref end, linerLeft / wear / rate, TorchBoundary.LinerSpent);
                m1 = m0 - rate * t;
                double ln = Math.Log(m0 / m1);
                dv = ve * ln;
                along = ve * (t - m1 / rate * ln);
                impulse = thrust * t;
                liner = wear * (m0 - m1);
                r.XStart = r.XEnd = x; r.Limit = ceilWhy;
                r.GStart = thrust / m0 / cfg.G0; r.GEnd = thrust / m1 / cfg.G0;
            }
            else if (need <= cfg.RatedX * (1.0 + 1e-12))
            {
                // Acceleration held within rated output: feed follows output, so mass decays exponentially.
                double k = c * aCap / rated;
                double wear = LinerWear(h, Math.Min(need, cfg.RatedX), cfg) * hePerMass / cfg.LinerHe3;
                t = dt;
                Earlier(ref t, ref end, -Math.Log(1.0 - Math.Min(budget / m0, 1.0 - Tiny)) / k, dry);
                if (!double.IsInfinity(wantDv)) Earlier(ref t, ref end, wantDv / aCap, TorchBoundary.DeltaVReached);
                if (linerLeft > 0.0) Earlier(ref t, ref end, -Math.Log(1.0 - Math.Min(linerLeft / wear / m0, 1.0 - Tiny)) / k, TorchBoundary.LinerSpent);
                m1 = m0 * Math.Exp(-k * t);
                dv = aCap * t;
                along = 0.5 * aCap * t * t;
                impulse = rated / c * (m0 - m1);
                liner = wear * (m0 - m1);
                r.XStart = need; r.XEnd = aCap * m1 / rated; r.Limit = safety ? TorchLimit.TorchSafety : TorchLimit.Request;
                r.GStart = r.GEnd = aCap / cfg.G0;
            }
            else
            {
                // Acceleration held in overdrive: feed is no longer in step with output, so integrate.
                double span = dt;
                TorchBoundary spanEnd = TorchBoundary.None;
                if (!double.IsInfinity(wantDv)) Earlier(ref span, ref spanEnd, wantDv / aCap, TorchBoundary.DeltaVReached);
                double mRated = rated * cfg.RatedX / aCap;        // mass at which output falls back to rated
                double mDry = m0 - budget;
                Overdriven o = new Overdriven(h, cfg, c, aCap, rated, hePerMass);
                int n = (int)Math.Max(16.0, Math.Min(20000.0, Math.Ceiling(span * o.Rate(m0) / (m0 * 2e-4))));
                double step = span / n, m = m0, used = 0.0, imp = 0.0, at = 0.0;
                end = spanEnd;
                for (int i = 0; i < n; i++)
                {
                    double next = o.Advance(m, step);
                    double wornNext = used + o.Worn(m, next);
                    bool hitRated = next <= mRated, hitDry = next <= mDry, hitLiner = linerLeft > 0.0 && wornNext >= linerLeft;
                    if (hitRated || hitDry || hitLiner)
                    {
                        // Find where in this sub-step the first of them falls.
                        double lo = 0.0, hi = step;
                        for (int j = 0; j < 60; j++)
                        {
                            double mid = 0.5 * (lo + hi), mm = o.Advance(m, mid);
                            bool past = mm <= mRated || mm <= mDry || (linerLeft > 0.0 && used + o.Worn(m, mm) >= linerLeft);
                            if (past) hi = mid; else lo = mid;
                        }
                        double part = o.Advance(m, hi);
                        end = part <= mDry * (1.0 + 1e-12) ? dry
                            : (linerLeft > 0.0 && used + o.Worn(m, part) >= linerLeft * (1.0 - 1e-9)) ? TorchBoundary.LinerSpent
                            : TorchBoundary.RegimeChange;
                        imp += 0.5 * aCap * (m + part) * hi; used += o.Worn(m, part); at += hi; m = part;
                        break;
                    }
                    imp += 0.5 * aCap * (m + next) * step; used = wornNext; at += step; m = next;
                }
                t = at; m1 = m;
                dv = aCap * t;
                along = 0.5 * aCap * t * t;
                impulse = imp;
                liner = used;
                r.XStart = need; r.XEnd = aCap * m1 / rated; r.Limit = safety ? TorchLimit.TorchSafety : TorchLimit.Request;
                r.GStart = r.GEnd = aCap / cfg.G0;
            }

            r.Boundary = end;
            r.Impulse = impulse;
            r.LinerUsed = Math.Min(liner, linerLeft > 0.0 ? linerLeft : liner);
            return Finish(r, s, t, m0 - m1, dv, along, r.LinerUsed, ux, uy, cfg);
        }

        /// <summary>The mass equation while acceleration is held above rated output.</summary>
        private struct Overdriven
        {
            private readonly TorchHardware h; private readonly TorchConfig cfg;
            private readonly double c, a, rated, hePerMass;
            public Overdriven(TorchHardware h, TorchConfig cfg, double c, double a, double rated, double hePerMass)
            { this.h = h; this.cfg = cfg; this.c = c; this.a = a; this.rated = rated; this.hePerMass = hePerMass; }

            public double Rate(double m) { return c * Feed(a * m / rated, cfg); }

            public double Advance(double m, double step)
            {
                double k1 = -Rate(m), k2 = -Rate(m + 0.5 * step * k1), k3 = -Rate(m + 0.5 * step * k2), k4 = -Rate(m + step * k3);
                return m + step / 6.0 * (k1 + 2.0 * k2 + 2.0 * k3 + k4);
            }

            /// <summary>Liner fraction worn going from mass m down to mass next.</summary>
            public double Worn(double m, double next)
            {
                double w0 = LinerWear(h, a * m / rated, cfg), w1 = LinerWear(h, a * next / rated, cfg);
                return 0.5 * (w0 + w1) * (m - next) * hePerMass / cfg.LinerHe3;
            }
        }

        private static void Earlier(ref double t, ref TorchBoundary end, double candidate, TorchBoundary why)
        {
            if (double.IsNaN(candidate) || candidate < 0.0) return;
            if (candidate < t) { t = candidate; end = why; }
        }

        /// <summary>
        /// One stretch of a burn on the plant of design R19: the rate does not change within it. The plant runs at the
        /// highest rate, up to the one selected, that the acceleration allowed and (safety on) the cooling permit at
        /// this mass; thrust and flow are then fixed and acceleration climbs as the tanks empty. The stretch ends
        /// early where the next step down falls due, so the caller's next stretch takes it up at the lower rate.
        /// </summary>
        private static TorchResult PlantStep(TorchResult r, TorchState s, TorchHardware h, TorchLimits limits, TorchCommand cmd, TorchConfig cfg,
                                             double dt, double len, double ux, double uy, double m0)
        {
            PlantConfig pc = h.PlantCfg ?? PlantConfig.Default;
            double limitG = Math.Max(0.0, cmd.RequestG);
            bool burn = cmd.Mode == TorchMode.Burn && dt > 0.0 && len > 0.0 && limitG > 0.0 && m0 > 0.0 && h.Rate != TorchRate.Standby;
            // A laser plant is judged by the same g as its next step down is timed by below, and falls to the lower rate once it is there. The plant's own
            // g is a little smaller, and a burn taken up again between the two ran at the lower rate too soon, so its waypoints ended somewhere else.
            double weighed = h.Plant.OnRail || h.Plant.OnRing ? m0 : m0 * (cfg.G0 / TorchPlant.G0) * (1.0 - 1e-9);
            TorchRate run = burn ? TorchPlant.Allowed(h.Plant, h.Rate, weighed, limitG, limits.TorchSafety, pc) : TorchRate.Standby;
            // A ring's lever is worked in small steps, each held until the ship is light enough for it to reach the limit, as the four rates are.
            if (h.Plant.OnRing && run != TorchRate.Standby)
            {
                int lowest = (int)(RingModel.Least * 1000.0), at = (int)(TorchPlant.RingLever(run) * 1000.0 + 0.5) / TorchPlant.RingStep * TorchPlant.RingStep;
                // Already as light as this step may be flown at: the next one down, or the rest of the burn would be flown at this one.
                double most = (limits.TorchSafety ? Math.Min(limitG, h.Plant.SafetyGees) : limitG) * TorchPlant.G0 * m0 * (1.0 - 1e-9);
                if (at > lowest && TorchPlant.Evaluate(h.Plant, (TorchRate)at, pc).Thrust >= most) at -= TorchPlant.RingStep;
                run = (TorchRate)Math.Max(lowest, at);
            }
            PlantOutput o = burn ? TorchPlant.Evaluate(h.Plant, run, pc) : new PlantOutput();
            if (burn && !(o.Thrust > 0.0 && o.MassLost > 0.0)) { burn = false; r.Limit = run != TorchRate.Standby || !h.AtRate.Valid ? TorchLimit.NoHardware : (limits.TorchSafety ? TorchLimit.TorchSafety : TorchLimit.Request); }

            double he = Math.Max(0.0, s.He3 - Math.Max(0.0, cmd.ReserveHe3)), d2o = Math.Max(0.0, s.D2O - Math.Max(0.0, cmd.ReserveD2O));
            double budgetHe = he * cfg.MassPerHe3, budgetD = d2o * cfg.MassPerHe3 / cfg.D2OPerHe3;
            double budget = Math.Min(budgetHe, budgetD);
            TorchBoundary dry = budgetHe <= budgetD ? TorchBoundary.He3Empty : TorchBoundary.D2OEmpty;
            if (burn && budget <= Tiny * m0) { burn = false; r.Limit = TorchLimit.NoFuel; r.Boundary = dry; }
            if (!burn)
            {
                if (cmd.Mode == TorchMode.Burn && r.Limit == TorchLimit.None) r.Limit = TorchLimit.Request;
                return Finish(r, s, dt, 0.0, 0.0, 0.0, 0.0, ux, uy, cfg);
            }

            double thrust = o.Thrust, rate = o.MassLost, ve = thrust / rate;
            double held = limits.TorchSafety ? Math.Min(limitG, h.Plant.SafetyGees) : limitG;
            double t = dt;
            TorchBoundary end = TorchBoundary.None;
            Earlier(ref t, ref end, budget / rate, dry);
            // The next step down falls due when the ship is light enough for this rate to reach the limit. At QUARTER there is nothing lower.
            // A rail plant goes out there, so its limit is taken at the same g that Allowed judges it by.
            if (run != TorchRate.Quarter && !(h.Plant.RingFloor && TorchPlant.RingLever(run) <= RingModel.Least)) Earlier(ref t, ref end, (m0 - thrust / (held * (h.Plant.OnRail || h.Plant.OnRing ? TorchPlant.G0 : cfg.G0))) / rate, TorchBoundary.RegimeChange);
            if (cmd.StopAtDeltaV > 0.0) Earlier(ref t, ref end, m0 * (1.0 - Math.Exp(-cmd.StopAtDeltaV / ve)) / rate, TorchBoundary.DeltaVReached);
            if (t < 0.0) t = 0.0;
            if (end == TorchBoundary.RegimeChange && t <= 0.0) t = Math.Min(dt, 1e-3);      // never stand still on a boundary
            double m1 = m0 - rate * t;
            double ln = Math.Log(m0 / m1);
            double dv = ve * ln, along = ve * (t - m1 / rate * ln);
            PlantOutput top = h.AtRate;
            r.XStart = r.XEnd = top.Thrust > 0.0 ? thrust / top.Thrust : 0.0;
            r.Limit = run != h.Rate ? (limits.TorchSafety && held < limitG ? TorchLimit.TorchSafety : TorchLimit.Request) : TorchLimit.Rated;
            r.GStart = thrust / m0 / cfg.G0; r.GEnd = thrust / m1 / cfg.G0;
            r.Impulse = thrust * t; r.Boundary = end;
            return Finish(r, s, t, m0 - m1, dv, along, 0.0, ux, uy, cfg);
        }

        private static TorchResult Finish(TorchResult r, TorchState s, double t, double massLost, double dv, double along, double liner, double ux, double uy, TorchConfig cfg)
        {
            double heUsed = massLost / cfg.MassPerHe3;
            r.Elapsed = t;
            r.MassLost = massLost;
            r.He3Used = heUsed;
            r.D2OUsed = heUsed * cfg.D2OPerHe3;
            r.OxygenVented = heUsed * cfg.OxygenPerHe3;
            r.DeltaV = dv;
            r.DispX = s.Vx * t + ux * along;
            r.DispY = s.Vy * t + uy * along;
            TorchState e = s;
            e.Epoch = s.Epoch + t;
            e.X = s.X + r.DispX; e.Y = s.Y + r.DispY;
            e.Vx = s.Vx + ux * dv; e.Vy = s.Vy + uy * dv;
            e.He3 = Math.Max(0.0, s.He3 - r.He3Used);
            e.D2O = Math.Max(0.0, s.D2O - r.D2OUsed);
            e.Liner = s.Liner - liner;
            if (e.Liner < 1e-12) e.Liner = 0.0;
            r.State = e;
            return r;
        }

        // --------------------------------------------------------------------------------------------- Advance

        /// <summary>
        /// Covers a whole interval by chaining steps. A burn that runs out of fuel coasts for the rest and says
        /// so; one that meets its delta-v target stops there and returns the shorter time.
        /// </summary>
        public static TorchResult Advance(TorchState s, TorchHardware h, TorchLimits limits, TorchCommand cmd, TorchConfig cfg)
        {
            TorchResult total = new TorchResult();
            total.State = s;
            double left = Math.Max(0.0, cmd.Interval), wantDv = cmd.StopAtDeltaV;
            bool first = true, linerFlagged = false;
            int stalls = 0;
            for (int guard = 0; guard < 100000; guard++)
            {
                TorchCommand c = cmd;
                c.Interval = left;
                c.StopAtDeltaV = wantDv > 0.0 ? Math.Max(wantDv - total.DeltaV, 0.0) : 0.0;
                if (wantDv > 0.0 && c.StopAtDeltaV <= wantDv * 1e-13) { total.Boundary = TorchBoundary.DeltaVReached; break; }
                TorchResult r = Step(total.State, h, limits, c, cfg);
                if (first) { total.GStart = r.GStart; total.XStart = r.XStart; total.Limit = r.Limit; first = false; }
                if (r.Elapsed > 0.0 || r.Limit != TorchLimit.None) { total.GEnd = r.GEnd; total.XEnd = r.XEnd; total.Limit = r.Limit; }
                if (r.Elapsed > 0.0) total.GPeak = Math.Max(total.GPeak, Math.Max(r.GPeak, Math.Max(r.GStart, r.GEnd)));
                total.State = r.State;
                total.Elapsed += r.Elapsed; total.Impulse += r.Impulse; total.DeltaV += r.DeltaV;
                total.DispX += r.DispX; total.DispY += r.DispY;
                total.He3Used += r.He3Used; total.D2OUsed += r.D2OUsed; total.OxygenVented += r.OxygenVented; total.MassLost += r.MassLost;
                total.LinerUsed += r.LinerUsed;
                left -= r.Elapsed;
                if (r.Boundary == TorchBoundary.DeltaVReached) { total.Boundary = r.Boundary; break; }
                if (r.Boundary == TorchBoundary.He3Empty || r.Boundary == TorchBoundary.D2OEmpty) total.Boundary = r.Boundary;
                if (total.Boundary != TorchBoundary.None && total.Boundary != TorchBoundary.LinerSpent && wantDv > 0.0) break;   // out of fuel short of the target
                if (r.Boundary == TorchBoundary.LinerSpent && !linerFlagged) { linerFlagged = true; if (total.Boundary == TorchBoundary.None) total.Boundary = r.Boundary; }
                if (left <= 0.0) break;
                stalls = r.Elapsed > 0.0 ? 0 : stalls + 1;
                if (stalls > 4) break;
            }
            return total;
        }
    }
}
