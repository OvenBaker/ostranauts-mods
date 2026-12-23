using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;

namespace Torchship
{
    /// <summary>
    /// The drinking water tanks of the Ship's Water mod, by someone else, if the player has it. A tank holds litres in a
    /// condition of its own, and that mod's plumbing draws from any of them, so it does not matter where one stands. How much
    /// one holds is a setting of that mod's, asked of its own routine by name. We do not need the mod: without it there is
    /// nowhere to put water. It loads after us, so it is looked for the first time a tank is wanted.
    /// </summary>
    internal static class WaterTanks
    {
        internal const string Mark = "IsVesselWater";           // its waste water tanks have another
        private const string Mod = "com.ostranauts.shipswater", Litres = "StatLiqH2O", Overboard = "overboard";
        private const double Least = 1e-6;                      // litres: less room than this is a full tank

        private static readonly KeptList fitted = new KeptList(new CondTrigger { strName = "TIsTsWaterTankFitted", aReqs = new[] { Mark, "IsInstalled" }, aForbids = new[] { "IsDamaged" }, bAND = true });
        private static bool looked;
        private static Func<CondOwner, float> capacity;         // null: not to be had, and water goes overboard

        private static void Look()
        {
            looked = true;
            PluginInfo mod;
            if (Chainloader.PluginInfos.TryGetValue(Mod, out mod) && (object)mod.Instance != null) capacity = Find(mod.Instance.GetType().Assembly);
        }

        private static Func<CondOwner, float> Find(Assembly mod)
        {
            Type type = mod.GetType("ShipsWater.Balance", false);
            MethodInfo m = type == null ? null : type.GetMethod("TankCapacity", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(CondOwner) }, null);
            if (m != null && m.ReturnType == typeof(float)) return (Func<CondOwner, float>)Delegate.CreateDelegate(typeof(Func<CondOwner, float>), m);
            Plugin.Log.LogWarning("The Ship's Water mod is here, but not its TankCapacity, which says how much a tank holds. Water from a peroxide condenser goes overboard.");
            return null;
        }

        /// <summary>The whole, fitted tanks on this ship with room in them, and the litres each still takes. why: where water goes instead if there are none.</summary>
        internal static List<KeyValuePair<CondOwner, double>> WithRoom(Ship ship, out string why)
        {
            List<KeyValuePair<CondOwner, double>> open = new List<KeyValuePair<CondOwner, double>>();
            why = Overboard;
            if (!looked) Look();
            if (capacity == null) return open;
            List<CondOwner> tanks = fitted.On(ship);
            try
            {
                foreach (CondOwner co in tanks)
                {
                    double room = capacity(co) - co.GetCondAmount(Litres);          // below nothing if the player has made its tanks smaller
                    if (room > Least) open.Add(new KeyValuePair<CondOwner, double>(co, room));
                }
            }
            catch (Exception e)
            {
                capacity = null;
                Report.Once("The Ship's Water mod could not say how much its tanks hold. Water from a peroxide condenser goes overboard", e);
                return new List<KeyValuePair<CondOwner, double>>();
            }
            why = open.Count > 0 ? null : tanks.Count > 0 ? Overboard + ": tanks are full" : Overboard + ": no water tank aboard";
            return open;
        }

        /// <summary>Puts this many litres into them, one tank after the other. No more than they have room for.</summary>
        internal static void Fill(List<KeyValuePair<CondOwner, double>> open, double litres)
        {
            foreach (KeyValuePair<CondOwner, double> tank in open)
            {
                double some = Math.Min(litres, tank.Value);
                if (!(some > 0.0)) return;
                tank.Key.AddCondAmount(Litres, some);
                litres -= some;
            }
        }
    }
}
