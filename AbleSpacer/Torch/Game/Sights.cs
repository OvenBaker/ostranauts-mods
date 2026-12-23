using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using Ostranauts.UI.Quickbar.Models;
using UnityEngine;

namespace AbleSpacer
{
    /// <summary>
    /// Gazing out of a window. A whole window wall with open space on its far side has a "Gaze Out" action: a few minutes at
    /// it lifts the mood as the game's own Admire does for a planter, by the same amounts and with the same half hour before it
    /// works again. The first time a person sees a sight (Venus from orbit, the Boneyard) it is worth several times that, and
    /// does not wait for the half hour.
    ///
    /// What is out there is the backdrop the game is drawing (ParallaxController.ActiveParallax). What each person has seen is
    /// kept with them in the save; what they saw before they came aboard is read from their homeworld, so nobody from Venus is
    /// amazed by Venus.
    /// </summary>
    internal static class Sights
    {
        internal const string GazeIa = "BWGazeOut", Fresh = "IsBwNewSight", Key = "BWSights";
        internal const string Window = "IsWallWindow1x1", Rested = "IsDecorCooldown", Beauty = "CONDDecorAdmire";
        /// <summary>Three minutes at the window, in the game's hours; and how long "Saw Something New" is shown.</summary>
        internal const double GazeHours = 0.05, FreshHours = 24.0;
        private const string Like = "ACTDecorAdmire", Whole = "TIsWallWindow1x1SqInstalledUndamaged";       // despite its name, either kind of window
        private const double Quiet = 600.0;         // game seconds before someone who found no window to get to looks for one again
        internal static bool Made;

        /// <summary>Backdrops worth remembering, and what they are called. One that is not here is a view like any other.</summary>
        internal static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "DeepSpace", "open space, and nothing but stars," },
            { "AsteroidField", "an asteroid field" }, { "CeresField", "the asteroids around Ceres" }, { "BCRSField", "the asteroids around Ring Station" },
            { "OKLGBoneyard", "the Boneyard" },
            { "BCERField", "Ceres up close" }, { "BCERGrav", "Ceres from orbit" },
            { "EJDRGrav", "Luna from orbit" },
            { "MarsSurface", "the surface of Mars" }, { GanymedeGround, "the surface of Ganymede" },
            { "GanymedeGrav", "Ganymede from orbit" }, { "TitanGrav", "Titan from orbit" },
            { "EuropaUnderwater", "the ocean under Europa's ice" },
        };
        private const string GanymedeGround = "GanymedeSurface";       // the game draws Fort Simpson's ground with the Mars picture
        private static readonly string[] Worlds = { "Mercury", "Venus", "Earth", "Mars", "Jupiter", "Saturn", "Uranus", "Neptune", "Europa" };

        /// <summary>What the people of each homeworld (by its code) grew up with outside the window.</summary>
        internal static readonly Dictionary<string, string[]> Home = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "HQCH", World("Mercury") },
            { "VNCA", World("Venus") }, { "VCBR", World("Venus") }, { "VENC", World("Venus") },
            { "ERTH", World("Earth") }, { "EJDR", World("Earth", "EJDRGrav") },
            { "MTRS", World("Mars", "MarsSurface") }, { "MLAB", World("Mars", "MarsSurface") },
            { "MHNG", World("Mars") }, { "MSUZ", World("Mars") }, { "MVOL", World("Mars") },
            { "BCER", new[] { "BCERField", "BCERGrav", "CeresField", "BCRSField" } }, { "BCRS", new[] { "BCERField", "BCERGrav", "CeresField", "BCRSField" } },
            { "OKLG", new[] { "OKLGBoneyard", "AsteroidField" } }, { "OFLT", new[] { "OKLGBoneyard", "AsteroidField" } },
            { "JATL", World("Europa", "EuropaUnderwater", "JupiterGrav") }, { "JPTN", World("Europa", "JupiterGrav") },
            { "JFTS", new[] { "GanymedeGrav", GanymedeGround, "JupiterGrav" } },
            { "SVIR", new[] { "TitanGrav", "SaturnGrav" } },
            { "OXXX", new[] { "DeepSpace" } }, { "OYYY", new[] { "DeepSpace" } },        // born aboard ship
        };

        static Sights()
        {
            foreach (string w in Worlds) { Names[w + "Atmosphere"] = w + " up close"; Names[w + "Grav"] = w + " from orbit"; }
        }

        private static string[] World(string name, params string[] more) { return new[] { name + "Atmosphere", name + "Grav" }.Concat(more).ToArray(); }

        // ---- the action ----

        internal static void Make()
        {
            if (Made || !Plugin.GazeOut.Value || DataHandler.dictInteractions == null || DataHandler.dictCOs == null) return;
            try
            {
                JsonInteraction like;
                JsonCond rested;
                Loot beauty;
                if (!DataHandler.dictInteractions.TryGetValue(Like, out like) || like == null || !DataHandler.dictConds.TryGetValue(Rested, out rested) || rested == null
                    || !DataHandler.dictLoot.TryGetValue(Beauty, out beauty) || beauty == null || !DataHandler.dictCTs.ContainsKey(Whole))
                {
                    Plugin.Log.LogWarning("Gazing out of windows: the game's Admire is not as expected; left out.");
                    return;
                }
                JsonInteraction gaze = Refit.Copy(like);
                gaze.strName = GazeIa;
                gaze.strTitle = "Gaze Out";
                gaze.strDesc = "[us] [gazes] out of [them].";
                gaze.strTooltip = "Look at what is outside for a few minutes. Lifts the mood, more so the first time someone sees a sight.";
                gaze.strAnim = "Idle";
                gaze.fDuration = GazeHours;
                gaze.fTargetPointRange = 2;                 // over a console or a planter under the window, not from across the room
                gaze.aInverse = null;
                gaze.bImmediateReply = false;
                gaze.LootCondsUs = null;                    // paid at the end (Seen), and only for what they saw
                gaze.CTTestUs = "TIsHumanAwake";
                gaze.CTTestThem = Whole;
                gaze.bNoRemember = true;                    // the game's own idle choices come from what is remembered: this mod chooses who goes
                JsonCond fresh = Refit.Copy(rested);
                fresh.strName = Fresh;
                fresh.strNameFriendly = "Saw Something New";
                fresh.strDesc = "[us] [has] seen something for the first time.";
                fresh.fDuration = (float)FreshHours;
                fresh.aPer = null;

                int kinds = 0;
                foreach (JsonCondOwner def in DataHandler.dictCOs.Values)
                {
                    if (def == null || !Marked(def, Window) || !Marked(def, "IsInstalled") || Marked(def, "IsDamaged") || Marked(def, "IsPatched")) continue;
                    def.aInteractions = (def.aInteractions ?? new string[0]).Concat(new[] { GazeIa }).ToArray();
                    kinds++;
                }
                DataHandler.dictInteractions[GazeIa] = gaze;
                DataHandler.dictConds[Fresh] = fresh;
                Known.Show(Rested, Fresh);
                Words.Parse(gaze, gaze.strDesc);
                Words.Parse(fresh, fresh.strDesc);
                Made = true;
                Plugin.Log.LogInfo("Gazing out of windows: " + kinds + " kinds of window.");
            }
            catch (Exception e) { Plugin.Once("Making windows worth looking out of failed", e); }
        }

        private static bool Marked(JsonCondOwner def, string cond) { return def.aStartingConds != null && def.aStartingConds.Any(c => c != null && c.StartsWith(cond + "=", StringComparison.Ordinal)); }

        // ---- what is out there ----

        /// <summary>A whole window with open space straight outside it, on one of its four sides.</summary>
        internal static bool Faces(CondOwner window)
        {
            if (window == null || window.bDestroyed || window.ship == null || window.tf == null || !window.HasCond(Window) || !window.HasCond("IsInstalled")
                || window.HasCond("IsDamaged") || window.HasCond("IsPatched")) return false;
            Vector3 at = window.tf.position;
            return Open(window.ship, at.x + 1f, at.y) || Open(window.ship, at.x - 1f, at.y) || Open(window.ship, at.x, at.y + 1f) || Open(window.ship, at.x, at.y - 1f);
        }

        // Nothing of this ship, nor of one docked to it. A grating or truss outside is open space with something in it.
        private static bool Open(Ship ship, float x, float y)
        {
            Tile tile = ship.GetTileAtWorldCoords1(x, y, true);
            return tile == null || !tile.IsShipTileOrSub || (tile.coProps != null && tile.coProps.HasCond("IsEVATile"));
        }

        /// <summary>The backdrop outside this ship; null if there is none to look at (Blank: the docks at K-Leg and Port Mojave).</summary>
        internal static string Outside(Ship ship)
        {
            string now = ParallaxController.ActiveParallax;
            if (string.IsNullOrEmpty(now) || now == "Blank") return null;
            if (now == "MarsSurface" && ship != null && (Simpson(ship) || (ship.GetAllDockedShips() ?? new List<Ship>()).Any(Simpson))) return GanymedeGround;
            return now;
        }

        private static bool Simpson(Ship ship) { return ship != null && ship.strRegID != null && ship.strRegID.StartsWith("JFTS", StringComparison.Ordinal); }

        // ---- what they have seen ----

        /// <summary>Whether this would be the first time they see it. Never for a view that is not one of the sights.</summary>
        internal static bool New(CondOwner co, string sight)
        {
            if (co == null || sight == null || !Names.ContainsKey(sight)) return false;
            Dictionary<string, string> map;
            if (co.mapGUIPropMaps != null && co.mapGUIPropMaps.TryGetValue(Key, out map) && map != null && map.ContainsKey(sight)) return false;
            return !Grew(HomeOf(co), sight);
        }

        internal static JsonHomeworld HomeOf(CondOwner co)
        {
            GUIChargenStack past = co.GetComponent<GUIChargenStack>();
            return past != null ? past.GetHomeworld() : null;
        }

        /// <summary>Someone from there has seen this. A homeworld not in the table (another mod's) goes by the world its name ends in: "Newcal, Venus".</summary>
        internal static bool Grew(JsonHomeworld home, string sight)
        {
            if (home == null) return false;
            string[] seen;
            if ((home.strName != null && Home.TryGetValue(home.strName, out seen)) || (home.strATCCode != null && Home.TryGetValue(home.strATCCode, out seen))) return seen.Contains(sight);
            string world = (home.strColonyName ?? "").Split(',').Last().Trim();
            return world != "" && sight.StartsWith(world, StringComparison.OrdinalIgnoreCase);
        }

        private static void Remember(CondOwner co, string sight)
        {
            if (co.mapGUIPropMaps == null) co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            Dictionary<string, string> map;
            if (!co.mapGUIPropMaps.TryGetValue(Key, out map) || map == null) co.mapGUIPropMaps[Key] = map = new Dictionary<string, string>();
            map[sight] = StarSystem.fEpoch.ToString("0", CultureInfo.InvariantCulture);
        }

        /// <summary>They have had their few minutes at the window.</summary>
        internal static void Seen(CondOwner co, CondOwner window)
        {
            if (co == null || !Plugin.GazeOut.Value || !Faces(window)) return;
            string sight = Outside(window.ship);
            if (sight == null) return;
            bool first = New(co, sight);
            if (!first && co.HasCond(Rested)) return;
            Loot beauty;
            if (!DataHandler.dictLoot.TryGetValue(Beauty, out beauty) || beauty == null || beauty.aCOs == null) return;
            // The game's own effects of admiring something. The first time, what it does for them counts several times over, and
            // the little it takes (from their sense of achievement) is let off.
            foreach (string line in beauty.aCOs)
            {
                bool lifts = line.StartsWith("-Stat", StringComparison.Ordinal);
                if (first && !lifts && line.StartsWith("Stat", StringComparison.Ordinal)) continue;
                co.ParseCondEquation(line, first && lifts ? Plugin.FirstSightBonus.Value : 1.0);
            }
            if (!first) return;
            Remember(co, sight);
            co.AddCondAmount(Fresh, 1.0);
            co.LogMessage(co.strNameFriendly + " sees " + Names[sight] + " for the first time.", "Good", co.strName);
            Plugin.Log.LogInfo("Sights: " + co.strName + " sees " + sight + " for the first time.");
        }

        /// <summary>Why someone told to look out of this window would get nothing from it, in words for the player; null if they would.</summary>
        internal static string Refuses(CondOwner co, CondOwner window)
        {
            if (co == null || !co.HasCond(Rested)) return null;
            return New(co, Outside(window != null ? window.ship : null)) ? null : co.strNameFriendly + " has admired something in the last half hour, and gets nothing from the view yet.";
        }

        // ---- going to look by themselves ----

        private static readonly Dictionary<CondOwner, double> NoWay = new Dictionary<CondOwner, double>();
        private static CondTrigger whole;

        /// <summary>Sends someone with nothing better to do to the nearest window they can get to. True if they are on their way.</summary>
        /// <param name="onlyNew">Only for a sight they have not seen yet.</param>
        internal static bool Go(CondOwner co, bool onlyNew)
        {
            if (!Made || !Plugin.GazeOut.Value || !Plugin.GazeWhenIdle.Value || co == null || co.ship == null || co.HasCond("IsInCombat")) return false;
            string sight = Outside(co.ship);
            if (sight == null) return false;
            bool first = New(co, sight);
            if (!first && (onlyNew || co.HasCond(Rested) || co.HasCond("DcMeaning01"))) return false;       // nothing to lift
            if (Burns.Holds(co) || Burns.Moving(co.ship) || Burns.UnderThrust(co.ship) || Uniform.Emergency(co.ship)) return false;
            double since;
            if (NoWay.TryGetValue(co, out since) && StarSystem.fEpoch - since < Quiet && StarSystem.fEpoch >= since) return false;
            if (whole == null) whole = DataHandler.GetCondTrigger(Whole);
            if (whole == null) return false;
            IEnumerable<CondOwner> windows = co.ship.GetCOs(whole, false, false, true).Where(Faces);
            if (co.tf != null) windows = windows.OrderBy(w => Vector2.Distance(w.tf.position, co.tf.position));
            foreach (CondOwner w in windows.Take(4)) if (Duties.Queue(co, w, GazeIa)) { NoWay.Remove(co); return true; }
            if (NoWay.Count > 200) NoWay.Clear();
            NoWay[co] = StarSystem.fEpoch;
            return false;
        }
    }

    /// <summary>The menu offers it only at a window with something to see outside.</summary>
    [HarmonyPatch(typeof(CrewSim), "GetAvailActionsForCO")]
    internal static class GazeOffered
    {
        private static void Postfix(CondOwner coTarget, List<AvailableActionDTO> __result)
        {
            try
            {
                if (__result == null || !Sights.Made || !__result.Any(a => a != null && a.Matches(Sights.GazeIa))) return;
                if (!Plugin.GazeOut.Value || !Sights.Faces(coTarget) || Sights.Outside(coTarget.ship) == null) __result.RemoveAll(a => a != null && a.Matches(Sights.GazeIa));
            }
            catch (Exception e) { Plugin.Once("Looking at what is outside a window failed", e); }
        }
    }

    /// <summary>Chosen too soon after the last time: they say so there and then, and stay where they are.</summary>
    [HarmonyPatch(typeof(RadialContextMenuObject), "ProcessInteraction", new[] { typeof(Interaction) })]
    internal static class GazeOrdered
    {
        private static bool Prefix(Interaction interaction)
        {
            try
            {
                if (interaction == null || interaction.strName != Sights.GazeIa) return true;
                string no = Sights.Refuses(interaction.objUs, interaction.objThem);
                if (no == null) return true;
                interaction.objUs.LogMessage(no, "Neutral", interaction.objUs.strName);
                return false;
            }
            catch (Exception e) { Plugin.Once("Ordering someone to a window failed", e); return true; }
        }
    }

    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class GazeEnded
    {
        private static void Postfix(Interaction __instance, bool isCancelIa)
        {
            try { if (!isCancelIa && __instance != null && __instance.strName == Sights.GazeIa) Sights.Seen(__instance.objUs, __instance.objThem); }
            catch (Exception e) { Plugin.Once("Seeing what is outside a window failed", e); }
        }
    }
}
