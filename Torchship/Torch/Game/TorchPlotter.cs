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
                Ship ship = TorchDrive.ShipOf(__instance);
                TorchDrive.Rec rec = ship == null ? null : TorchDrive.ForShip(ship);
                if (rec == null || !(rec.Rated > 0.0) || !(rec.HeRate > 0.0)) return true;
                if (!(rec.Hw.Pumps > 0.0)) return true;      // nothing to cool with: the model would plot no thrust at all, so leave it to the game's plot and the heat gauge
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
            navDestination.ObjSS.UpdateTime(navOrigin.ArrivalTime + fDurationEst);
            // On the fixed-rate drive the limit is the course limiter's position, in g; the game's slider figure is not used.
            double g = TorchDrive.FixedRates ? TorchLimiter.PlanG(ship) : TorchDrive.RequestG(fLimiter);
            if (!(g > 0.0)) return null;

            TorchConfig cfg = TorchDrive.Cfg.Copy();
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
                hw = hw.OnPlant(rec.Plant, TorchRate.Full, TorchDrive.PlantCfg);
                limits.OutputCap = 1.0;
            }

            NavData route = new NavData(ship);
            NavDataPoint first = navOrigin.Clone();
            first.ObjSS.bIsBO = first.ObjSS.bBOLocked = false;
            first.ObjSS.vBOOffsetx = first.ObjSS.vBOOffsety = 0.0;
            route.InAtmo = bInAtmo;

            TorchDrive.Count(ship, rec);
            TorchState s = new TorchState();
            s.He3 = rec.He; s.D2O = rec.D2O; s.Liner = 1.0;
            s.DryMass = Math.Max(1.0, TorchDrive.DriveMass(ship) - rec.He - rec.D2O);      // with anything docked, where the game counts it
            s.Epoch = first.ArrivalTime;
            s.X = first.ObjSS.vPosx * AU; s.Y = first.ObjSS.vPosy * AU;
            s.Vx = first.ObjSS.vVelX * AU; s.Vy = first.ObjSS.vVelY * AU;

            Draft d = new Draft { Route = route, Ship = ship, Limiter = fLimiter, He0 = s.He3, HeRate = rec.HeRate, At = s, Rot = first.ObjSS.fRot, First = first.ObjSS, Plant = rec.Plant, OnPlant = TorchDrive.FixedRates };
            d.Level0 = TorchLedger.RatedSeconds(rec.He, rec.D2O, rec.HeRate, cfg);
            first.TorchFuelLevel = d.Level0;
            route.AddNavDataPoint(first);

            // Leg 1: match the destination's velocity.
            double tvx = navDestination.ObjSS.vVelX * AU, tvy = navDestination.ObjSS.vVelY * AU;
            double destX = navDestination.ObjSS.vPosx * AU, destY = navDestination.ObjSS.vPosy * AU;
            double t0 = first.ArrivalTime;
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
            navDestination.ObjSS.UpdateTime(route.Destination.ArrivalTime);
            TorchDrive.MarkPlanned(route, rec.HeRate, d.Peak);
            return route;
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
            double each = seconds / slices;
            for (int i = 0; i < slices; i++)
            {
                if (i == 0 && easeIn > 0) Cut(spans, each, slices, easeIn - 1, 0);
                else if (i == slices - 1 && easeOut > 0) Cut(spans, each, slices, 0, easeOut - 1);
                else spans.Add(each);
            }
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
                for (int m = 1; m <= 3; m++)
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
