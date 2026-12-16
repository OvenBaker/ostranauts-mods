using System;
using System.Collections.Generic;
using HarmonyLib;

namespace AdAspera.Torch
{
    /// <summary>
    /// Which drive a save flies on. The new torch and fuel weight go together and are chosen per save:
    /// the choice is kept in the save's own list of applied patches, as the game keeps its own opt-ins,
    /// and a console command changes it at once. The setting in the mod's config turns the whole thing
    /// off for every save.
    /// </summary>
    internal static class TorchSwitch
    {
        internal const string Key = "AdAsperaTorch";
        private const string Yes = Key + "=true", No = Key + "=false";

        private static bool _newGame;
        private static List<string> _listBefore;

        /// <summary>What this save has chosen, or null where it has never been asked.</summary>
        internal static bool? Choice
        {
            get
            {
                List<string> list = CrewSim.aPatchesApplied;
                if (list == null) return null;
                if (list.Contains(Yes)) return true;
                if (list.Contains(No)) return false;
                return null;
            }
        }

        /// <summary>
        /// True when this save flies the new torch. A save that has not been asked yet flies it too, until
        /// the offer on load is built; from then on it will keep the game's own drive until it answers.
        /// </summary>
        internal static bool On
        {
            get
            {
                try { return Plugin.NewTorch.Value && Choice != false; }
                catch (Exception) { return false; }
            }
        }

        /// <summary>Records the choice in the save and applies it now. A course plotted under the other drive is ended.</summary>
        internal static void Set(bool on)
        {
            List<string> list = CrewSim.aPatchesApplied;
            if (list == null) return;
            bool was = On;
            list.Remove(Yes);
            list.Remove(No);
            list.Add(on ? Yes : No);
            if (On == was) return;
            try
            {
                if (CrewSim.system != null && CrewSim.coPlayer != null)
                    foreach (string reg in CrewSim.system.GetShipsForOwner(CrewSim.coPlayer.strID))
                    {
                        Ship ship = CrewSim.system.GetShipByRegID(reg);
                        if (ship != null && ship.Reactor != null && TorchDrive.OnCourse(ship)) TorchDrive.AbortCourse(ship);
                    }
            }
            catch (Exception e) { Report.Once("Drive changed, but a plotted course could not be ended", e); }
            TorchDrive.Forget();
            Plugin.Log.LogInfo("Fusion drive for this save: " + (on ? "Ad Aspera torch, fuel has weight." : "the game's own."));
        }

        internal static void Install(Harmony h)
        {
            try
            {
                h.Patch(AccessTools.Method(typeof(CrewSim), "NewGame"), prefix: new HarmonyMethod(typeof(TorchSwitch), nameof(NewGamePre)));
                h.Patch(AccessTools.Method(typeof(ConsoleResolver), "ResolveString"), prefix: new HarmonyMethod(typeof(TorchSwitch), nameof(ConsolePre)));
            }
            catch (Exception e) { Report.Once("The per-save drive choice could not be fitted", e); }
        }

        private static void NewGamePre()
        {
            _newGame = true;
            _listBefore = CrewSim.aPatchesApplied;
        }

        /// <summary>A new game starts on the new torch. Waits for the game to make the new save's list before writing to it.</summary>
        internal static void Tick()
        {
            if (!_newGame) return;
            List<string> list = CrewSim.aPatchesApplied;
            if (list == null || ReferenceEquals(list, _listBefore) || CrewSim.coPlayer == null) return;
            _newGame = false;
            _listBefore = null;
            if (Plugin.NewTorch.Value && Choice == null) list.Add(Yes);
        }

        /// <summary>Console: "adaspera torch" reports the choice; "adaspera torch true" or "false" sets it.</summary>
        private static bool ConsolePre(ref string strInput, ref bool __result)
        {
            try
            {
                if (strInput == null) return true;
                string[] words = strInput.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length < 2 || words[0].ToLowerInvariant() != "adaspera" || words[1].ToLowerInvariant() != "torch") return true;
                __result = true;
                if (!Plugin.NewTorch.Value)
                {
                    strInput += "\nThe Ad Aspera torch is turned off in the mod's settings (Torch, NewDrive). No save uses it.";
                    return false;
                }
                if (CrewSim.aPatchesApplied == null || CrewSim.coPlayer == null)
                {
                    strInput += "\nLoad a save first.";
                    __result = false;
                    return false;
                }
                bool on;
                if (words.Length >= 3 && bool.TryParse(words[2], out on)) Set(on);
                else if (words.Length >= 3)
                {
                    strInput += "\nUse: adaspera torch true, or adaspera torch false.";
                    __result = false;
                    return false;
                }
                bool? choice = Choice;
                strInput += "\nThis save flies " + (On ? "the Ad Aspera torch. Fuel has weight." : "the game's own fusion drive.")
                    + (choice == null ? " It has not been asked yet." : "")
                    + (words.Length >= 3 ? " Any plotted torch course has been ended. Close and reopen the reactor and nav panels." : "");
                return false;
            }
            catch (Exception e)
            {
                Report.Once("The drive console command failed", e);
                return true;
            }
        }
    }
}
