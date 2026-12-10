using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Fender
{
    /// <summary>
    /// Fender: being bumped by another ship no longer flings yours across the system.
    ///
    /// The game treats every ship as a circle. Two ships collide when their circles overlap, whatever
    /// their hulls look like, and three things then go wrong for a large player ship:
    ///  - a ship that has just undocked from you starts inside your circle. The game spares AI ships
    ///    from colliding with the ship they have just left, but not when that ship is yours;
    ///  - each tick of overlap pushes both ships apart by the same distance, whatever they weigh;
    ///  - some paths set your velocity outright, with no regard to mass.
    /// This mod gives your ship the same grace on undocking, and after any other collision holds
    /// the change to your ship to what the two masses allow.
    /// </summary>
    [BepInPlugin(Guid, "Fender", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.fender";
        public const string Version = "0.1.0";
        internal const double MetresPerAU = 1.0 / 6.6845869117759804E-12;

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, Grace, ByMass, Report;
        internal static ConfigEntry<KeyboardShortcut> MatchKey;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "Master switch.");
            Grace = Config.Bind("General", "UndockGrace", true,
                "A ship that has just undocked from yours cannot collide with you until it has moved clear. The game already does this between AI ships.");
            ByMass = Config.Bind("General", "ByMass", true,
                "After a collision, your ship's change of speed and position is held to what the two ships' masses allow. A small ship can no longer shove a large one.");
            Report = Config.Bind("General", "Report", true,
                "Write a line to the BepInEx log for each collision involving your ship: masses, speeds and what was changed.");
            MatchKey = Config.Bind("Rescue", "MatchKey", new KeyboardShortcut(KeyCode.M, KeyCode.LeftControl, KeyCode.LeftShift),
                "A way out if you have already been flung: sets your ship's velocity to that of the nearest station. This is a cheat; it is here to undo a bad collision.");

            Harmony harmony = new Harmony(Guid);
            int failed = 0;
            foreach (Type type in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { harmony.CreateClassProcessor(type).Patch(); }
                catch (Exception e)
                {
                    failed++;
                    Log.LogError("Part unavailable (" + type.Name + "): the game has changed under it. " + e.Message);
                }
            }
            Log.LogInfo("Fender " + Version + " loaded" + (failed > 0 ? " with " + failed + " part(s) unavailable." : "."));
        }

        private void Update()
        {
            try
            {
                if (!Enabled.Value || CrewSim.objInstance == null || CrewSim.system == null) return;
                Leaving.Tick();
                if (MatchKey.Value.IsDown()) Rescue.Match();
            }
            catch (Exception e) { Once("Fender's update failed", e); }
        }

        private static readonly HashSet<string> said = new HashSet<string>();
        internal static void Once(string what, Exception e) { if (said.Add(what)) Log.LogError(what + ": " + e); }

        internal static Ship Mine()
        {
            CondOwner crew = CrewSim.GetSelectedCrew();
            return crew != null ? crew.ship : null;
        }

        internal static void Say(string text)
        {
            Log.LogInfo(text);
            CondOwner crew = CrewSim.GetSelectedCrew();
            if (crew != null) crew.LogMessage(text, "Neutral", crew.strID);
        }
    }

    /// <summary>Which ships have just undocked from yours and are still inside your circle.</summary>
    internal static class Leaving
    {
        private static readonly HashSet<string> docked = new HashSet<string>();
        private static readonly Dictionary<string, float> clearing = new Dictionary<string, float>();
        private static string mine;
        private static float looked;
        private const float Longest = 600f;      // seconds; nothing stays excused for ever

        internal static bool Excused(Ship them) { return them != null && them.strRegID != null && (clearing.ContainsKey(them.strRegID) || docked.Contains(them.strRegID)); }

        internal static void Tick()
        {
            if (Time.unscaledTime - looked < 0.2f) return;
            looked = Time.unscaledTime;
            Ship me = Plugin.Mine();
            if (me == null || me.objSS == null) { docked.Clear(); clearing.Clear(); mine = null; return; }
            if (me.strRegID != mine) { docked.Clear(); clearing.Clear(); mine = me.strRegID; }
            HashSet<string> now = new HashSet<string>();
            foreach (Ship s in me.GetAllDockedShips()) if (s != null && s.strRegID != null) now.Add(s.strRegID);
            foreach (string reg in docked) if (!now.Contains(reg)) clearing[reg] = Time.unscaledTime;
            docked.Clear();
            foreach (string reg in now) { docked.Add(reg); clearing.Remove(reg); }
            if (clearing.Count == 0) return;
            foreach (string reg in new List<string>(clearing.Keys))
            {
                Ship them = CrewSim.system.GetShipByRegID(reg);
                bool gone = them == null || them.bDestroyed || them.objSS == null || Time.unscaledTime - clearing[reg] > Longest;
                // Clear once the two circles no longer overlap, with a little to spare.
                if (!gone) gone = me.objSS.GetRangeTo(them.objSS) > CollisionManager.GetCollisionDistanceAU(me, them) * 1.05;
                if (gone) clearing.Remove(reg);
            }
        }
    }

    /// <summary>One ship and everything docked to it, as it was before a collision.</summary>
    internal sealed class Before
    {
        internal Ship Me, Them;
        internal readonly List<Ship> Mine = new List<Ship>(), Theirs = new List<Ship>();
        internal readonly List<double[]> MineWas = new List<double[]>();     // x, y, vx, vy
        internal double MassMine, MassTheirs, Closing;
        internal bool MineLocked, TheirsLocked;
    }

    [HarmonyPatch(typeof(CollisionManager), "ProcessCollision", new[] { typeof(Ship), typeof(Ship), typeof(double) })]
    internal static class Bump
    {
        private static float reported;

        private static bool Prefix(Ship a, Ship b, out Before __state)
        {
            __state = null;
            try
            {
                if (!Plugin.Enabled.Value || a == null || b == null || a.objSS == null || b.objSS == null || a.bDestroyed || b.bDestroyed) return true;
                bool pa = a.IsPlayerShip(), pb = b.IsPlayerShip();
                if (pa == pb) return true;
                Ship me = pa ? a : b, them = pa ? b : a;
                if (Plugin.Grace.Value && Leaving.Excused(them))
                {
                    if (Plugin.Report.Value && Time.unscaledTime - reported > 5f)
                    {
                        reported = Time.unscaledTime;
                        Plugin.Log.LogInfo(them.strRegID + " has just undocked and is still within your ship's collision circle. No collision.");
                    }
                    return false;
                }
                if (!Plugin.ByMass.Value && !Plugin.Report.Value) return true;
                Before s = new Before { Me = me, Them = them, MassMine = me.Mass, MassTheirs = them.Mass, MineLocked = me.objSS.bIsBO, TheirsLocked = them.objSS.bIsBO };
                s.Mine.Add(me);
                foreach (Ship d in me.GetAllDockedShips()) if (d != null && !d.bDestroyed && d.objSS != null) { s.Mine.Add(d); s.MassMine += d.Mass; s.MineLocked |= d.objSS.bIsBO; }
                s.Theirs.Add(them);
                foreach (Ship d in them.GetAllDockedShips()) if (d != null && !d.bDestroyed && d.objSS != null) { s.Theirs.Add(d); s.MassTheirs += d.Mass; s.TheirsLocked |= d.objSS.bIsBO; }
                foreach (Ship m in s.Mine) s.MineWas.Add(new[] { m.objSS.vPosx, m.objSS.vPosy, m.objSS.vVelX, m.objSS.vVelY });
                double rx = me.objSS.vVelX - them.objSS.vVelX, ry = me.objSS.vVelY - them.objSS.vVelY;
                s.Closing = Math.Sqrt(rx * rx + ry * ry);
                __state = s;
            }
            catch (Exception e) { Plugin.Once("Looking at a collision failed", e); }
            return true;
        }

        private static void Postfix(Before __state)
        {
            Before s = __state;
            if (s == null) return;
            try
            {
                if (s.Me.objSS == null || s.MineWas.Count == 0) return;
                double[] was = s.MineWas[0];
                double dvx = s.Me.objSS.vVelX - was[2], dvy = s.Me.objSS.vVelY - was[3], dv = Math.Sqrt(dvx * dvx + dvy * dvy);
                double dpx = s.Me.objSS.vPosx - was[0], dpy = s.Me.objSS.vPosy - was[1];
                string did = "left as the game had it";
                bool known = s.MassMine > 0.0 && s.MassTheirs > 0.0 && !double.IsNaN(dv);
                if (Plugin.ByMass.Value && known)
                {
                    // The most a fully elastic collision could change your speed, given the two masses.
                    double share = s.MassTheirs / (s.MassMine + s.MassTheirs), most = 2.0 * share * s.Closing;
                    double keepV = dv > most * 1.02 && dv > 0.0 ? most / dv : 1.0;
                    // The game pushes both ships apart equally. Yours moves by its share; the other takes the rest.
                    double keepP = share < 0.5 ? 2.0 * share : 1.0;
                    if (keepV < 1.0 || keepP < 1.0)
                    {
                        for (int i = 0; i < s.Mine.Count && i < s.MineWas.Count; i++)
                        {
                            ShipSitu ss = s.Mine[i].objSS;
                            double[] w = s.MineWas[i];
                            if (ss == null) continue;
                            ss.vVelX = w[2] + (ss.vVelX - w[2]) * keepV;
                            ss.vVelY = w[3] + (ss.vVelY - w[3]) * keepV;
                            ss.vPosx = w[0] + (ss.vPosx - w[0]) * keepP;
                            ss.vPosy = w[1] + (ss.vPosy - w[1]) * keepP;
                        }
                        if (keepP < 1.0)
                            foreach (Ship t in s.Theirs)
                                if (t.objSS != null) { t.objSS.vPosx -= dpx * (1.0 - keepP); t.objSS.vPosy -= dpy * (1.0 - keepP); }
                        did = "held to the masses: speed change x" + keepV.ToString("0.###") + ", push x" + keepP.ToString("0.###");
                    }
                }
                if (Plugin.Report.Value && (dv * Plugin.MetresPerAU > 0.05 || Time.unscaledTime - reported > 5f))
                {
                    reported = Time.unscaledTime;
                    double after = Math.Sqrt(Math.Pow(s.Me.objSS.vVelX - was[2], 2) + Math.Pow(s.Me.objSS.vVelY - was[3], 2));
                    Plugin.Log.LogInfo("Collision with " + s.Them.strRegID + ": your mass " + s.MassMine.ToString("0") + " kg, theirs " + s.MassTheirs.ToString("0")
                        + " kg; closing at " + (s.Closing * Plugin.MetresPerAU).ToString("0.0") + " m/s; orbit-locked: you " + s.MineLocked + ", them " + s.TheirsLocked
                        + "; the game changed your speed by " + (dv * Plugin.MetresPerAU).ToString("0.0") + " m/s, now " + (after * Plugin.MetresPerAU).ToString("0.0") + " m/s (" + did + ").");
                }
            }
            catch (Exception e) { Plugin.Once("Correcting a collision failed", e); }
        }
    }

    /// <summary>A way out of a fling that has already happened: take up the velocity of the nearest station.</summary>
    internal static class Rescue
    {
        internal static void Match()
        {
            Ship me = Plugin.Mine();
            if (me == null || me.objSS == null || CrewSim.system.dictShips == null) return;
            if (me.IsStation()) { Plugin.Say("Fender: you are aboard a station. Nothing to match."); return; }
            Ship near = null;
            double best = double.MaxValue;
            foreach (Ship s in CrewSim.system.dictShips.Values)
            {
                if (s == null || s == me || s.bDestroyed || s.objSS == null || !s.IsStation()) continue;
                double range = me.objSS.GetRangeTo(s.objSS);
                if (range < best) { best = range; near = s; }
            }
            if (near == null) { Plugin.Say("Fender: no station found to match."); return; }
            double rx = me.objSS.vVelX - near.objSS.vVelX, ry = me.objSS.vVelY - near.objSS.vVelY;
            double was = Math.Sqrt(rx * rx + ry * ry) * Plugin.MetresPerAU;
            List<Ship> group = new List<Ship> { me };
            foreach (Ship d in me.GetAllDockedShips()) if (d != null && !d.bDestroyed && d.objSS != null && !d.IsStation()) group.Add(d);
            foreach (Ship g in group) { g.objSS.vVelX = near.objSS.vVelX; g.objSS.vVelY = near.objSS.vVelY; }
            Plugin.Say("Fender: velocity matched to " + near.strRegID + " (" + (best * 149597872.0).ToString("0") + " km away). You were moving at " + was.ToString("0") + " m/s relative to it.");
        }
    }
}
