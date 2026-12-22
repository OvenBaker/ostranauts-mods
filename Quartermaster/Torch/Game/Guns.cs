using System;
using System.Collections.Generic;

namespace Quartermaster
{
    /// <summary>
    /// Keep Stocked on a ship's gun or launcher (Hauling/KeepGunsLoaded). A gun comes above a store: it is filled from the
    /// ammunition aboard, a kept-stocked rack's included, and nothing is ever taken out of it to fill a rack. The loading is
    /// the game's own LOAD job (ACTReloadItem...), as if painted over the gun, one stack at a time while a whole stack has a
    /// place in it. A gun takes one sort of ammunition only, so there is no list to keep, and an empty one can be marked.
    /// </summary>
    internal static class Guns
    {
        internal const string MapKey = "Quartermaster", Mark = "gun";
        internal const string Reload = "ACTReloadItem";
        // On the end of the job's name, so ours can be told from one the player painted. The game asks only how the name starts.
        private const string Ours = "+Qm";

        // The guns to keep loaded, as of the last look round, and those of them with a loading job of ours that can be done.
        private static readonly List<CondOwner> Kept = new List<CondOwner>();
        private static readonly HashSet<string> Ready = new HashSet<string>();
        private static readonly Dictionary<string, CondOwner> Samples = new Dictionary<string, CondOwner>();

        internal static bool On { get { return Plugin.KeepGunsLoaded.Value && Plugin.Enabled.Value; } }

        /// <summary>A fitted gun or launcher that takes ammunition.</summary>
        internal static bool Is(CondOwner co)
        {
            return co != null && co.HasCond("IsShipWeapon") && co.HasCond("IsInstalled") && !co.HasCond("IsPlaceholder")
                && co.objContainer != null && co.objContainer.ctAllowed != null && co.objCOParent == null;
        }

        internal static bool Marked(CondOwner co)
        {
            Dictionary<string, string> map;
            return co != null && co.mapGUIPropMaps != null && co.mapGUIPropMaps.TryGetValue(MapKey, out map) && map != null && map.ContainsKey(Mark) && Is(co);
        }

        internal static void Keep(CondOwner crew, CondOwner gun)
        {
            if (!Is(gun)) return;
            if (gun.mapGUIPropMaps == null) gun.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            Dictionary<string, string> map;
            if (!gun.mapGUIPropMaps.TryGetValue(MapKey, out map) || map == null) gun.mapGUIPropMaps[MapKey] = map = new Dictionary<string, string>();
            map[Mark] = "1";
            Racks.Say(crew, Racks.Name(gun) + " will be kept loaded from the ammunition aboard." + (Sample(gun) == null ? " There is none in store now." : ""), "Neutral");
            Jobs.Soon();
        }

        internal static void Forget() { Kept.Clear(); Samples.Clear(); }

        /// <summary>A gun met on the look round: its actions, and whether it is one to keep loaded.</summary>
        internal static void Found(CondOwner gun)
        {
            if (!On || !Scout.Ours(gun.ship)) { Actions.Withdraw(gun); return; }
            bool marked = Marked(gun);
            Actions.OfferGun(gun, marked);
            if (marked) Kept.Add(gun);
        }

        /// <summary>
        /// One loading job for each gun that has a place for a whole stack while there is ammunition for it; ours on any
        /// other gun are taken off, unless somebody is already on the way.
        /// </summary>
        internal static void Load(WorkManager work)
        {
            Ready.Clear();
            foreach (CondOwner gun in Kept) if (Wanting(gun)) Ready.Add(gun.strID);
            List<Task2> tasks = work.GetAllTasks();
            if (tasks != null)
                foreach (Task2 t in tasks.ToArray())
                    if (Mine(t) && t.GetIA() == null && !Ready.Contains(t.strTargetCOID)) work.RemoveTask(t);
            foreach (CondOwner gun in Kept)
            {
                if (!Ready.Contains(gun.strID)) continue;
                Interaction load = work.GetReloadInteraction(gun.objContainer.ctAllowed);
                if (load == null) continue;
                // Refused by the game if there is one already, ours or painted.
                work.AddTask(new Task2 { strDuty = "Haul", strInteraction = load.strName, strTargetCOID = gun.strID, strName = load.strName + Ours, bManual = false });
            }
        }

        internal static bool Mine(Task2 t)
        {
            return t != null && t.strTargetCOID != null && t.strName != null && t.strName.StartsWith(Reload, StringComparison.Ordinal) && t.strName.EndsWith(Ours, StringComparison.Ordinal);
        }

        /// <summary>A loading job that comes before other work of the duty: a kept gun with room, and ammunition for it.</summary>
        internal static bool First(Task2 t) { return Mine(t) && Ready.Contains(t.strTargetCOID); }

        private static bool Wanting(CondOwner gun)
        {
            if (gun.bDestroyed || gun.HasCond("IsDamaged") || gun.HasCond("IsLocked")) return false;
            CondOwner stack = Sample(gun);
            PairXY where;
            return stack != null && gun.objContainer.CanAddSimple(stack, out where);
        }

        /// <summary>A stack aboard that would do, by the same search the game's job makes: not in another gun, not on anybody.</summary>
        private static CondOwner Sample(CondOwner gun)
        {
            if (gun.ship == null) return null;
            CondTrigger takes = gun.objContainer.ctAllowed;
            string key = gun.ship.strRegID + "|" + takes.strName;
            CondOwner found;
            if (Samples.TryGetValue(key, out found)) return found;
            List<CondOwner> all = gun.ship.GetCOs(takes, true, false, false);
            if (all != null)
                foreach (CondOwner c in all)
                {
                    if (c == null || c.bDestroyed || c.coStackHead != null || c.HasCond("IsCarried")) continue;
                    if (c.objCOParent != null && c.objCOParent.HasCond("IsShipWeapon")) continue;
                    found = c;
                    break;
                }
            Samples[key] = found;
            return found;
        }
    }
}
