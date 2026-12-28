using System;
using System.Collections.Generic;
using Ostranauts.ShipGUIs.Utilities;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// Plots a torch course for the player's ships on the drive model, in place of the game's
    /// fixed-acceleration legs. The shape is the game's own: first a burn to match the destination's
    /// velocity, then burn, coast and burn across what distance is left. What differs is that each burn
    /// follows the drive: the ship pulls harder as it lightens, and the braking burn is shorter than the
    /// run-up. Like the game's plots it does not check the tanks: a course that needs more fuel than is
    /// aboard is still plotted, and its fuel figure shows the shortfall for the pilot to act on.
    /// The game's planner still decides where the destination will be and how long to coast.
    /// </summary>
    internal static class TorchPlotter
    {
        private const double AU = TorchDrive.MetresPerAU;
        private const double NoLimit = 1e6;        // g

        private sealed class Draft
        {
            public NavData Route;
            public Ship Ship;
            public float Limiter;
            public double Level0, He0, HeRate;
            public double Short;       // kg of helium-3 the course has asked for beyond what is aboard
            public TorchState At;
            public float Rot;
            public ShipSitu First;      // the course's starting point, whose acceleration is set from the first leg and not from whatever the ship was doing when it was plotted
            public bool Begun;
            public PlantFit Plant; public bool OnPlant;
            public CoursePeak Peak = new CoursePeak();      // the most each burn slice asks, at the mass where it ends
        }

        private static bool PlanSubPre(object __instance, NavDataPoint navOrigin, NavDataPoint navDestination, float fLimiter, double fDurationEst,
                                       bool bUsesTorch, bool bInAtmo, ref NavData __result, ref double ___fTorchSpeedLimit, ref double ___LastSpeedMax)
        {
            if (!bUsesTorch || navOrigin == null || navDestination == null) return true;
            try
            {
                NavData settled = Intercept.Again(navDestination, fLimiter, fDurationEst, ___fTorchSpeedLimit);
                if (settled != null) { __result = settled; return false; }
                Ship ship = TorchDrive.ShipOf(__instance);
                TorchDrive.Rec rec = ship == null ? null : TorchDrive.ForShip(ship);
                if (rec == null || !(rec.Rated > 0.0) || !(rec.HeRate > 0.0)) return true;
                if (!(rec.Hw.Pumps > 0.0) && !rec.Plant.OnRail && !rec.Plant.OnRing) return true;      // nothing to cool with: the model would plot no thrust at all, so leave it to the game's plot and the heat gauge (a rail plant's course is refused for it instead)
                __result = Build(ship, rec, navOrigin, navDestination, fLimiter, fDurationEst, bInAtmo, ___fTorchSpeedLimit, ref ___LastSpeedMax);
                return false;
            }
            catch (Exception e)
            {
                Report.Once("Torch course plot failed; the game's own plot was used", e);
                return true;
            }
        }

        private static NavData Build(Ship ship, TorchDrive.Rec rec, NavDataPoint navOrigin, NavDataPoint navDestination, float fLimiter, double fDurationEst,
                                     bool bInAtmo, double speedLimitAU, ref double lastSpeedMax)
        {
            NavDataPoint entry = Pilot.EntryEnd(ship, navDestination, navOrigin.ArrivalTime + fDurationEst);      // a pilot's entry point: the point itself, not the game's stopping point short of it
            if (entry != null) navDestination = entry;
            navDestination.ObjSS.UpdateTime(navOrigin.ArrivalTime + fDurationEst);
            // On the fixed-rate drive the limit is the course limiter's position, in g; the game's slider figure is not used.
            double g = TorchDrive.FixedRates ? TorchLimiter.PlanG(ship) : TorchDrive.RequestG(fLimiter);
            if (!(g > 0.0)) return null;

            TorchConfig cfg = TorchDrive.CfgOf(rec).Copy();
            cfg.RatedThrustPerFeeder *= rec.Health;
            TorchHardware hw = rec.Hw;
            TorchLimits limits;
            limits.TorchSafety = !rec.SafetyOff;
            limits.Overdrive = rec.SafetyOff;
            limits.OutputCap = TorchDrive.OutputCapPlot(rec);     // a plot never asks for more heat than the pumps carry: the model stops at their limit
            if (TorchDrive.FixedRates)
            {
                // One configuration for the whole trip. The course limit is an acceleration, as it reads on the console:
                // the plan flies the highest rate that keeps under it, stepping down as the tanks empty. It never goes
                // below QUARTER: a limit under what QUARTER gives is exceeded, there being no gentler torch.
                PlantFit plant = rec.Plant;
                plant.RingFloor = plant.OnRing;      // a ring's course is worked down to its lowest setting; if that is still too much for the ship, TorchLimiter refuses it
                hw = hw.OnPlant(plant, TorchRate.Full, TorchDrive.PlantCfg);
                limits.OutputCap = 1.0;
                if (rec.Plant.OnRail)
                {
                    // All or nothing. The course is worked as though nothing held the plant, so that its peak is what the ship would really
                    // pull; TorchLimiter then refuses it if that is too much. (Refusing here, part-way through the game's planning, throws.)
                    g = NoLimit; limits.TorchSafety = false;
                }
            }

            Draft d = Begin(ship, rec, navOrigin, fLimiter, bInAtmo, cfg);
            NavData route = d.Route;
            TorchState s = d.At;
            TorchState s0 = s;

            // Leg 1: match the destination's velocity.
            double tvx = navDestination.ObjSS.vVelX * AU, tvy = navDestination.ObjSS.vVelY * AU;
            double destX = navDestination.ObjSS.vPosx * AU, destY = navDestination.ObjSS.vPosy * AU;
            double t0 = s0.Epoch;      // the first waypoint's time
            // The destination is taken to move in a straight line, and to be where the game expects it when the estimate runs out.
            double startX = destX - tvx * fDurationEst, startY = destY - tvy * fDurationEst;
            double limit = Math.Max(1.0, speedLimitAU * AU);
            double dvx = tvx - s.Vx, dvy = tvy - s.Vy;
            double dv = Math.Sqrt(dvx * dvx + dvy * dvy);
            if (dv > 1e-3)
            {
                double unused = 0.0;
                TorchResult whole = TorchCourse.BurnThrough(s, hw, limits, TorchCourse.BurnTo(dvx, dvy, g, dv), cfg, ref unused);
                if (whole.Boundary != TorchBoundary.DeltaVReached) return null;       // the drive gives no thrust at all as set
                double matchTime = whole.Elapsed;

                // Arriving fast: brake straight and then cross whatever gap that leaves, or aim the braking at
                // the destination. Whichever gets there sooner is flown.
                bool aimed = false;
                TorchCourse.AimedBrake aim = new TorchCourse.AimedBrake();
                if (dv > 1000.0 && matchTime > 60.0)
                {
                    aim = TorchCourse.Aim(s, hw, limits, g, startX, startY, tvx, tvy, cfg);
                    if (aim.Ok)
                    {
                        double plainGapX = startX + tvx * matchTime - whole.State.X, plainGapY = startY + tvy * matchTime - whole.State.Y;
                        double plain = matchTime + Crossing(whole.State, hw, limits, g, Math.Sqrt(plainGapX * plainGapX + plainGapY * plainGapY), limit, cfg);
                        double better = aim.Total + Crossing(aim.End, hw, limits, g, aim.Gap, limit, cfg);
                        aimed = better < plain;
                    }
                }
                if (aimed)
                {
                    if (aim.Coast > 0.0) Coast(d, hw, limits, cfg, aim.Coast, 4);
                    Burn(d, hw, limits, cfg, aim.FirstDirX, aim.FirstDirY, g, aim.FirstTime, 10, 1, 0);
                    double mx = tvx - d.At.Vx, my = tvy - d.At.Vy, m = Math.Sqrt(mx * mx + my * my);
                    if (m > 1e-3)
                    {
                        TorchResult rest = TorchCourse.BurnThrough(d.At, hw, limits, TorchCourse.BurnTo(mx, my, g, m), cfg, ref unused);
                        if (rest.Boundary != TorchBoundary.DeltaVReached) return null;
                        Burn(d, hw, limits, cfg, mx, my, g, rest.Elapsed, 10, 0, 2);
                    }
                }
                else Burn(d, hw, limits, cfg, dvx, dvy, g, matchTime, 10, 1, 0);
            }

            // Where the destination is by now, and what is left to cross.
            double gone = d.At.Epoch - t0;
            double ox = startX + tvx * gone - d.At.X, oy = startY + tvy * gone - d.At.Y;
            double dist = Math.Sqrt(ox * ox + oy * oy);
            if (dist > 1.0)
            {
                StraightCourse c = TorchCourse.RestToRest(d.At, hw, limits, g, dist, limit, cfg);
                if (!c.Ok) return null;
                Burn(d, hw, limits, cfg, ox, oy, g, c.AccelTime, 10, 2, 0);
                if (c.CoastTime > 0.0) Coast(d, hw, limits, cfg, c.CoastTime, 4);
                Burn(d, hw, limits, cfg, -ox, -oy, g, c.BrakeTime, 10, 0, 2);
                double peak = c.Peak / AU;
                if (peak > lastSpeedMax) lastSpeedMax = peak;
            }

            List<NavDataPoint> points = route.GetNavDataPoints();
            if (points.Count < 2) return null;
            route.Destination.TorchCycle = 0.0;
            if (Pilot.AvoidOn && Pilot.Qualified(ship))
            {
                Draft around = Around(ship, rec, navOrigin, fLimiter, bInAtmo, cfg, hw, limits, g, s0, d, startX, startY, tvx, tvy,
                                      destX, destY, t0 + fDurationEst, limit, ref lastSpeedMax);
                if (around != null) { d = around; route = around.Route; }
                Pilot.MarkChecked(route);
            }
            navDestination.ObjSS.UpdateTime(route.Destination.ArrivalTime);
            TorchDrive.MarkPlanned(route, rec.HeRate, d.Peak);
            return route;
        }

        /// <summary>The start of a course: its first waypoint where the ship is, and the drive model's state there.</summary>
        private static Draft Begin(Ship ship, TorchDrive.Rec rec, NavDataPoint navOrigin, float fLimiter, bool bInAtmo, TorchConfig cfg)
        {
            NavData route = new NavData(ship);
            NavDataPoint first = navOrigin.Clone();
            first.ObjSS.bIsBO = first.ObjSS.bBOLocked = false;
            first.ObjSS.vBOOffsetx = first.ObjSS.vBOOffsety = 0.0;
            route.InAtmo = bInAtmo;

            TorchDrive.Count(ship, rec);
            TorchState s = TorchDrive.Aboard(ship, rec);
            s.Epoch = first.ArrivalTime;
            s.X = first.ObjSS.vPosx * AU; s.Y = first.ObjSS.vPosy * AU;
            s.Vx = first.ObjSS.vVelX * AU; s.Vy = first.ObjSS.vVelY * AU;

            Draft d = new Draft { Route = route, Ship = ship, Limiter = fLimiter, He0 = s.He3, HeRate = rec.HeRate, At = s, Rot = first.ObjSS.fRot, First = first.ObjSS, Plant = rec.Plant, OnPlant = TorchDrive.FixedRates };
            d.Level0 = TorchLedger.RatedSeconds(rec.He, rec.D2O, rec.HeRate, cfg);
            first.TorchFuelLevel = d.Level0;
            route.AddNavDataPoint(first);
            return d;
        }

        /// <summary>
        /// A pilot's course: the straight one is checked against every body where it will be as the course passes. If one is in
        /// the way, the course is plotted again round it (Detour), flown on the same model so its fuel, time and peak are what the
        /// drive will really do. Null leaves the straight course: nothing was in the way, or no way round was found (the check
        /// at the end of the plot then refuses it).
        /// </summary>
        private static Draft Around(Ship ship, TorchDrive.Rec rec, NavDataPoint navOrigin, float fLimiter, bool bInAtmo, TorchConfig cfg,
                                    TorchHardware hw, TorchLimits limits, double g, TorchState s0, Draft straight,
                                    double startX, double startY, double tvx, double tvy, double destX, double destY, double destT,
                                    double limit, ref double lastSpeedMax)
        {
            try
            {
                Pilot.Plot plot = Pilot.Current();
                List<RailPoint> rails = Pilot.RailsOf(straight.Route.GetNavDataPoints());
                plot.SetLimits(s0.X, s0.Y, s0.Epoch, destX, destY, destT);
                Craft craft = Pilot.CraftOf(ship);
                Approach hit = KeepOut.First(rails, plot.Bodies, craft);
                if (!hit.Found)
                {
                    if (hit.Incomplete) { plot.Summary = "AVOID unchecked: the course was too long to check (the final check refuses it)"; plot.SummaryRoute = null; }
                    return null;
                }
                DetourRequest q = new DetourRequest();
                q.Start = s0; q.Hw = hw; q.Limits = limits; q.Cfg = cfg; q.G = g; q.SpeedLimit = limit;
                q.DestX = startX; q.DestY = startY; q.DestVx = tvx; q.DestVy = tvy; q.Arrival = destT;
                q.Bodies = plot.Bodies; q.Sides = plot.Sides; q.Craft = craft;
                DetourPlan p = Detour.Plan(q);
                Obstacle first = plot.Bodies[hit.Body];
                if (!p.Ok)
                {
                    plot.Summary = "AVOID no_way_round body=" + first.Name + " distance_km=" + Pilot.F(hit.Distance / 1000.0) + " limit_there_km=" + Pilot.F(first.LimitAt(hit.X - hit.Bx, hit.Y - hit.By, hit.T) / 1000.0)
                        + " keepout_km=" + Pilot.F(first.KeepOut / 1000.0) + (hit.InAir ? " in_air felt_g=" + Pilot.F(hit.FeltG) : "") + " why=\"" + p.Why + "\" rounds=" + p.Rounds + " (the final check refuses the straight course)";
                    plot.SummaryRoute = null;
                    return null;
                }
                Draft d = Begin(ship, rec, navOrigin, fLimiter, bInAtmo, cfg);
                foreach (CourseStep step in p.Steps)
                {
                    if (step.Burn) Burn(d, hw, limits, cfg, step.DirX, step.DirY, g, step.Seconds, step.Slices, step.EaseIn, step.EaseOut);
                    else Coast(d, hw, limits, cfg, step.Seconds, step.Slices);
                }
                if (d.Route.GetNavDataPoints().Count < 2) return null;
                d.Route.Destination.TorchCycle = 0.0;
                double peak = p.Speed / AU;
                if (peak > lastSpeedMax) lastSpeedMax = peak;

                // The figures describe the course as engaged (d, the waypoints the game gets), in the destination's frame (taken to move in
                // a straight line at its velocity at arrival, as the plot takes it). The straight course is the drive's own shape (match the
                // destination's velocity, then burn, coast, burn), which can be slower than the detour's single run: vs_straight can be negative.
                List<RailPoint> flown = Pilot.RailsOf(d.Route.GetNavDataPoints());
                double ts = straight.At.Epoch - s0.Epoch, tb = d.At.Epoch - s0.Epoch;
                double fs = straight.He0 - straight.At.He3 + straight.Short, fb = d.He0 - d.At.He3 + d.Short;
                double ls = KeepOut.Length(rails, tvx, tvy), lb = KeepOut.Length(flown, tvx, tvy);
                double top = 0.0;
                foreach (RailPoint r in flown) top = Math.Max(top, Math.Sqrt((r.Vx - tvx) * (r.Vx - tvx) + (r.Vy - tvy) * (r.Vy - tvy)));
                System.Text.StringBuilder sb = new System.Text.StringBuilder("AVOID");
                foreach (Passage a in p.Around)
                {
                    Obstacle o = null;
                    foreach (Obstacle x in plot.Bodies) if (x.Name == a.Body) o = x;
                    Approach c = o == null ? new Approach() : KeepOut.Closest(flown, o);
                    sb.Append(" body=").Append(a.Body).Append(" closest_km=").Append(Pilot.F((c.Found ? c.Distance : a.Closest) / 1000.0)).Append(" at_ep=").Append(Pilot.F(c.Found ? c.T : a.Time))
                      .Append(" keepout_km=").Append(Pilot.F((o == null ? a.Limit : o.KeepOut) / 1000.0));
                    if (o != null && o.DestIn) sb.Append(" dest_limit_km=").Append(Pilot.F(o.DestLimit / 1000.0));
                    if (o != null && o.OriginIn) sb.Append(" origin_limit_km=").Append(Pilot.F(o.OriginLimit / 1000.0));
                    if (o != null && o.AirTop > 0.0) sb.Append(" air_top_km=").Append(Pilot.F(o.AirTop / 1000.0));
                    sb.Append(";");
                }
                sb.Append(" first_in_way=").Append(first.Name).Append(" straight_distance_km=").Append(Pilot.F(hit.Distance / 1000.0)).Append(" straight_limit_there_km=").Append(Pilot.F(first.LimitAt(hit.X - hit.Bx, hit.Y - hit.By, hit.T) / 1000.0));
                if (hit.InAir) sb.Append(" straight_in_air_g=").Append(Pilot.F(hit.FeltG));
                sb.Append(" | engaged: time_s=").Append(Pilot.F(tb)).Append(" he3_kg=").Append(Pilot.F(fb)).Append(" length_km=").Append(Pilot.F(lb / 1000.0))
                  .Append(" top_kms_vs_dest=").Append(Pilot.F(top / 1000.0)).Append(" peak_g=").Append(Pilot.F(d.Peak.Whole)).Append(" points=").Append(flown.Count);
                sb.Append(" | vs_straight: time_s=").Append(Pilot.F(tb - ts)).Append(" he3_kg=").Append(Pilot.F(fb - fs)).Append(" length_km=").Append(Pilot.F((lb - ls) / 1000.0))
                  .Append(" straight_peak_g=").Append(Pilot.F(straight.Peak.Whole));
                sb.Append(" | miss_m=").Append(Pilot.F(p.Miss)).Append(" rounds=").Append(p.Rounds).Append(" steps=").Append(p.Steps.Count);
                plot.Summary = sb.ToString();
                plot.SummaryRoute = d.Route;
                return d;
            }
            catch (Exception e)
            {
                Report.Once("Course round bodies failed; the straight course was kept", e);
                return null;
            }
        }

        /// <summary>How long a burn, coast and burn across this distance takes from here; a very long time if it cannot be flown.</summary>
        private static double Crossing(TorchState from, TorchHardware hw, TorchLimits limits, double g, double dist, double limit, TorchConfig cfg)
        {
            if (!(dist > 1.0)) return 0.0;
            StraightCourse c = TorchCourse.RestToRest(from, hw, limits, g, dist, limit, cfg);
            return c.Ok ? c.AccelTime + c.CoastTime + c.BrakeTime : 1e30;
        }

        /// <summary>
        /// Lays waypoints along one burn. Like the game's own legs it is cut into equal slices, with the
        /// first or last slice cut finer (and its first or last finer again) where the leg starts from, or
        /// ends at, something the ship has to meet precisely.
        /// </summary>
        private static void Burn(Draft d, TorchHardware hw, TorchLimits limits, TorchConfig cfg, double dirX, double dirY, double g, double seconds, int slices, int easeIn, int easeOut)
        {
            if (!(seconds > 0.0)) return;
            List<double> spans = new List<double>();
            Cut(spans, seconds, slices, easeIn, easeOut);
            for (int i = 0; i < spans.Count; i++)
            {
                TorchCommand c = new TorchCommand();
                c.Mode = TorchMode.Burn; c.DirX = dirX; c.DirY = dirY; c.RequestG = g; c.Interval = spans[i];
                TorchState before = d.At;
                TorchResult r = TorchCourse.BurnThrough(before, hw, limits, c, cfg, ref d.Short);
                d.At = r.State;
                d.At.Epoch = before.Epoch + spans[i];
                d.Peak.Note(d.At.Epoch, r.GPeak);
                Add(d, before, true);
            }
        }

        private static void Coast(Draft d, TorchHardware hw, TorchLimits limits, TorchConfig cfg, double seconds, int slices)
        {
            for (int i = 0; i < slices; i++)
            {
                TorchCommand c = new TorchCommand();
                c.Mode = TorchMode.Coast; c.Interval = seconds / slices;
                TorchState before = d.At;
                d.At = TorchModel.Advance(before, hw, limits, c, cfg).State;
                d.At.Epoch = before.Epoch + seconds / slices;
                Add(d, before, false);
            }
        }

        private static void Cut(List<double> spans, double seconds, int slices, int easeIn, int easeOut)
        {
            Rails.Cut(spans, seconds, slices, easeIn, easeOut);      // the same cut the detour planner checks its waypoints with
        }

        private static void Add(Draft d, TorchState before, bool burning)
        {
            TorchState s = d.At;
            double span = s.Epoch - before.Epoch;
            ShipSitu situ = new ShipSitu(false);
            situ.vPosx = s.X / AU; situ.vPosy = s.Y / AU;
            situ.vVelX = s.Vx / AU; situ.vVelY = s.Vy / AU;
            situ.bIsBO = situ.bBOLocked = false;
            situ.vBOOffsetx = situ.vBOOffsety = 0.0;
            double ax = span > 0.0 ? (s.Vx - before.Vx) / span : 0.0, ay = span > 0.0 ? (s.Vy - before.Vy) / span : 0.0;
            bool thrust = burning && (ax != 0.0 || ay != 0.0);
            if (thrust)
            {
                situ.vAccIn = new Vector2((float)(ax * TorchDrive.AccelToGame), (float)(ay * TorchDrive.AccelToGame));
                d.Rot = 0f - Mathf.Atan2((float)ax, (float)ay);
            }
            situ.fRot = d.Rot;
            if (!d.Begun)
            {
                // The game runs the acceleration smoothly from each point to the next. Plotted while burning, the starting point
                // carried that burn's acceleration, and a course opening on a coast read as thrust dying away with no change of speed.
                d.Begun = true;
                if (d.First != null) { d.First.vAccIn = thrust ? situ.vAccIn : Vector2.zero; d.First.vAccRCS = Vector2.zero; }
            }
            // On the plant, the lever position recorded for this leg is the rate it is flown at, so the lever on the consoles shows it.
            double cycle = thrust ? d.Limiter : 0.0;
            if (thrust && d.OnPlant)
            {
                double force = Math.Sqrt(ax * ax + ay * ay) * before.WetMass, best = double.PositiveInfinity;
                if (d.Plant.OnRing) cycle = RingModel.ToSlide(Math.Max(RingModel.Least, RingModel.LeverFor(force / 1e6)));
                else for (int m = 1; m <= 3; m++)
                {
                    double t = TorchPlant.Evaluate(d.Plant, (TorchRate)m, TorchDrive.PlantCfg).Thrust;
                    if (t > 0.0 && Math.Abs(t - force) < best) { best = Math.Abs(t - force); cycle = TorchDrive.LeverAt((TorchRate)m); }
                }
            }
            NavDataPoint last = d.Route.Destination;
            double level = d.Level0 - (d.He0 - s.He3 + d.Short) / d.HeRate;      // goes below zero when the course needs more than is aboard
            NavDataPoint p = new NavDataPoint(s.Epoch, situ, last.FuelLevel, cycle, level, d.Ship.RCSCount);
            d.Route.AddNavDataPoint(p);
        }
    }
}
