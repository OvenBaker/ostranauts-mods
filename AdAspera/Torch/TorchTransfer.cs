// Ad Aspera fusion drive: a straight transfer from rest to rest.
//
// The first playable slice: burn to a peak speed, coast, burn to stop, in a straight line against a target
// that is not moving. It flies the same TorchModel steps a hand-flown burn does. The moving-target solver
// replaces this later; the phases and their bookkeeping stay the same.
using System;

namespace AdAspera.Torch
{
    public struct TransferPlan
    {
        public bool Ok;
        public string Problem;             // why not, in words a pilot can act on
        public double AccelTime, CoastTime, BrakeTime, TotalTime;      // s
        public double AccelDist, CoastDist, BrakeDist;                 // m
        public double PeakSpeed;           // m/s
        public double DepartG, FlipG, ArriveG;                         // delivered g at departure, at the start of braking, at arrival
        public double He3Used, D2OUsed, LinerUsed;
        public TorchLimit DepartLimit;     // what held the output at departure
        public TorchState End;
    }

    public static class TorchTransfer
    {
        private const double Forever = 1e12;

        /// <summary>Plans on copies: nothing here touches a live ship.</summary>
        public static TransferPlan RestToRest(TorchState start, TorchHardware h, TorchLimits limits, double distance, double requestG, double peakSpeed,
                                              double reserveHe3, double reserveD2O, TorchConfig cfg)
        {
            TransferPlan p = new TransferPlan();
            p.PeakSpeed = peakSpeed;
            if (distance <= 0.0 || peakSpeed <= 0.0 || requestG <= 0.0) { p.Problem = "Nothing to plot: distance, peak speed and acceleration must all be above zero."; return p; }

            TorchCommand go = new TorchCommand();
            go.Mode = TorchMode.Burn; go.DirX = 1.0; go.RequestG = requestG; go.Interval = Forever; go.StopAtDeltaV = peakSpeed;
            go.ReserveHe3 = reserveHe3; go.ReserveD2O = reserveD2O;
            TorchResult up = TorchModel.Advance(start, h, limits, go, cfg);
            p.DepartG = up.GStart; p.DepartLimit = up.Limit;
            if (up.Boundary != TorchBoundary.DeltaVReached)
            {
                p.Problem = up.DeltaV <= 0.0 ? "The torch delivers no thrust as set: " + up.Limit + "."
                    : "Fuel runs out at " + (up.DeltaV / 1000.0).ToString("0") + " km/s, short of the peak speed. Lower the peak speed.";
                return p;
            }

            TorchCommand stop = go;
            stop.DirX = -1.0;
            TorchResult down = TorchModel.Advance(up.State, h, limits, stop, cfg);
            if (down.Boundary != TorchBoundary.DeltaVReached)
            {
                p.Problem = "Not enough fuel left to stop: braking falls short by " + ((peakSpeed - down.DeltaV) / 1000.0).ToString("0") + " km/s. Lower the peak speed.";
                return p;
            }

            p.AccelTime = up.Elapsed; p.BrakeTime = down.Elapsed;
            p.AccelDist = up.DispX; p.BrakeDist = down.DispX;
            p.CoastDist = distance - p.AccelDist - p.BrakeDist;
            if (p.CoastDist < 0.0)
            {
                p.Problem = "That peak speed cannot be reached and shed inside this distance. Lower the peak speed.";
                return p;
            }
            p.CoastTime = p.CoastDist / peakSpeed;
            p.TotalTime = p.AccelTime + p.CoastTime + p.BrakeTime;
            p.FlipG = down.GStart; p.ArriveG = down.GEnd;
            p.He3Used = up.He3Used + down.He3Used; p.D2OUsed = up.D2OUsed + down.D2OUsed; p.LinerUsed = up.LinerUsed + down.LinerUsed;
            TorchState e = down.State;
            e.X = start.X + distance; e.Vx = start.Vx; e.Epoch = start.Epoch + p.TotalTime;
            p.End = e;
            p.Ok = true;
            return p;
        }
    }
}
