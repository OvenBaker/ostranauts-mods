using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Ostranauts.Core.Models;
using Ostranauts.ShipGUIs.MFD;
using Ostranauts.Ships.Comms;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// A drydock's other way to lie: the open berth (docs/YARDS.md). A ship docks as at any port, and is then let go of by the port's airlock
    /// and held DockModel.Clear tiles further out by the game's own mooring, with her airlock joined to nothing and free to come off.
    ///
    /// The game takes a mooring for something a pilot does with an asteroid and may undo at will: no clearance, no bill, and full thrust casts off.
    /// So the link is made of the game's mooring parts, which hold her and are saved, loaded and taken away by the game's own code, and
    /// everything the game asks about her is answered as for a ship docked at a port. Clearance, bill, clamps, and jets that
    /// do nothing until she is let go, all follow from that.
    ///
    /// Which way was asked for goes along in the name of the docking port the pilot picked, and so is in the save with the clearance.
    /// </summary>
    internal static class OpenBerth
    {
        private const string Mooring = "MP|", Hers = "MP|I|", Part = "MooringPort";

        // ---------------------------------------------------------------- who lies there

        private static readonly AccessTools.FieldRef<Ship, Dictionary<string, Ship>> Docked = AccessTools.FieldRefAccess<Ship, Dictionary<string, Ship>>("aDocked");
        private static readonly AccessTools.FieldRef<Ship, List<string>> Ports = AccessTools.FieldRefAccess<Ship, List<string>>("aDockingPorts");

        private static bool Moor(string port) { return port != null && port.StartsWith(Mooring, StringComparison.Ordinal); }

        /// <summary>The drydock in whose open berth this ship lies, near or far; or, asked of a drydock, itself if a ship lies there. Null for any other ship.</summary>
        internal static DockModel At(Ship ship)
        {
            if (ship == null) return null;
            DockModel level = Drydock.At(ship);
            Dictionary<string, Ship> near = Docked(ship);
            if (near != null)
            {
                foreach (KeyValuePair<string, Ship> d in near) if (Moor(d.Key) && (level ?? Drydock.At(d.Value)) != null) return level ?? Drydock.At(d.Value);
                return null;
            }
            if (ship.json == null || ship.json.aDocked == null) return null;
            foreach (KeyValuePair<string, string> d in ship.json.aDocked) if (Moor(d.Key) && (level ?? DockModel.Of(d.Value)) != null) return level ?? DockModel.Of(d.Value);
            return null;
        }
        internal static bool Holds(Ship ship) { return At(ship) != null; }

        private static bool Between(Ship a, Ship b) { return a != null && b != null && (Drydock.Here(a) && Holds(b) || Drydock.Here(b) && Holds(a)); }

        // ---------------------------------------------------------------- asking for it

        /// <summary>While the drydock looks whether a ship fits, whether it is the open berth she asked for.</summary>
        private static bool further;
        internal static bool Asking { get { return further; } }

        /// <summary>Whether a message to the drydock, or one of its answers, is about the open berth.</summary>
        internal static bool About(Interaction ia)
        {
            if (ia == null) return false;
            if (ia.strTitle != null && DockModel.All.Any(d => ia.strTitle.StartsWith(d.OpenOffer, StringComparison.Ordinal))) return true;
            string port = ia.LootCTsThem != null && ia.LootCTsThem.aCOs != null ? ia.LootCTsThem.aCOs.FirstOrDefault() : null;
            return port != null && port.Contains(DockModel.OpenTag);
        }

        /// <summary>The drydock answers.</summary>
        [HarmonyPatch(typeof(Comms), "AIReply")]
        internal static class Asked
        {
            private static void Prefix(Ship ____ship, ShipMessage dto) { further = dto != null && Drydock.Here(____ship) && About(dto.Interaction); }
            private static void Finalizer() { further = false; }
        }

        /// <summary>The ports it offers, each named and marked for the open berth if that was asked for.</summary>
        [HarmonyPatch(typeof(MFDComms), "BuildInvIas")]
        internal static class Picked
        {
            private static void Prefix(Interaction reply, CondOwner coThem) { further = coThem != null && Drydock.Here(coThem.ship) && About(reply); }
            private static void Postfix(List<Interaction> __result)
            {
                if (!further || __result == null) return;
                foreach (Interaction i in __result)
                {
                    Loot port = i.LootCTsThem;
                    if (port == null || port.strName != "PortID" || port.aCOs == null || port.aCOs.Length == 0) continue;
                    int end = port.aCOs[0].IndexOf('=');
                    if (end < 0) continue;
                    port.aCOs[0] = port.aCOs[0].Insert(end, DockModel.OpenTag);
                    i.strTitle = DockModel.OpenPort + " " + i.strTitle.Substring(i.strTitle.LastIndexOf(' ') + 1);
                }
            }
            private static void Finalizer() { further = false; }
        }

        /// <summary>The same ship laid over the same berth, so many tiles further out: what her hull may not touch is not the same.</summary>
        [HarmonyPatch(typeof(Ostranauts.Utils.GridUtils), "CanOverlay")]
        internal static class Room
        {
            private static void Prefix(ref Ostranauts.Pathing.Vector2Int dockOffset)
            {
                if (further) dockOffset = new Ostranauts.Pathing.Vector2Int(dockOffset.x * (1 + DockModel.Clear), dockOffset.y * (1 + DockModel.Clear));
            }
        }

        /// <summary>One berth, two ways to lie in it. The game counts free ports, and leaves a moored ship out when it looks for room.</summary>
        [HarmonyPatch(typeof(Ship), "GetOpenDockingPorts")]
        internal static class Taken
        {
            private static void Postfix(Ship __instance, List<string> __result) { if (Drydock.Here(__instance) && Holds(__instance)) __result.Clear(); }
        }

        [HarmonyPatch(typeof(Ship), "GetPortName")]
        internal static class Called
        {
            private static void Postfix(string portID, ref string __result) { if (portID != null && portID.EndsWith(DockModel.OpenTag, StringComparison.Ordinal)) __result = DockModel.OpenPort; }
        }

        // ---------------------------------------------------------------- docking, and out onto the deck

        [HarmonyPatch(typeof(CrewSim), "DockShip")]
        internal static class Docks
        {
            private static void Prefix(string strRegID, Clearance clearance, out bool __state)
            {
                __state = clearance != null && DockModel.Of(strRegID) != null && clearance.DockID != null && clearance.DockID.EndsWith(DockModel.OpenTag, StringComparison.Ordinal);
                if (!__state) return;
                clearance.DockID = clearance.DockID.Substring(0, clearance.DockID.Length - DockModel.OpenTag.Length);
                // The game renames ports as it first makes a station, in every clearance that names one; ours it did not know by its mark. There is one berth.
                Ship level = CrewSim.system.GetShipByRegID(strRegID);
                if (level != null && !Ports(level).Contains(clearance.DockID)) clearance.DockID = level.PrimaryDockingPortID;
            }
            private static void Postfix(Ship shipUs, Ship __result, bool __state)
            {
                if (!__state || __result == null) return;
                try { if (!Shift(shipUs, __result)) Plugin.Log.LogWarning(shipUs.strRegID + " could not be moored in the open berth, and stays at the corridor."); }
                catch (Exception e) { Report.Once("Mooring a ship in the open berth failed", e); }
            }
        }

        /// <summary>
        /// From the corridor's end to the open berth. Two of the game's mooring parts, hers in her airlock's doorway and the drydock's so many tiles
        /// further from it; the game brings the two together, which is the drydock moving back by that much, and puts the mooring in the
        /// docking's place in both ships' books. The bill, the clamps and her place in the sky are the docking's, and stay.
        /// </summary>
        internal static bool Shift(Ship ship, Ship level)
        {
            CondOwner hers = ship.GetCOByID(ship.GetPortIdForDockedShip(level.strRegID)), port = level.GetCOByID(level.GetPortIdForDockedShip(ship.strRegID));
            if (hers == null || port == null) return false;
            Vector3 from = port.tf.position, to = hers.tf.position;
            float x = to.x - from.x, y = to.y - from.y;
            Vector2 way = Math.Abs(x) > Math.Abs(y) ? new Vector2(Math.Sign(x), 0f) : new Vector2(0f, Math.Sign(y));
            Vector2 door = new Vector2(to.x + way.x * 0.5f, to.y + way.y * 0.5f);         // an airlock is two tiles deep: the middle of the one on her side
            string us = Put(ship, Hers, door, hers), them = Put(level, Mooring, door + way * DockModel.Clear, port);
            Ship held = CrewSim.MoorShip(new DockingPortDTO(ship, us), new DockingPortDTO(level, them), true);
            if (held == null || !Holds(ship)) { Sweep(ship); Sweep(level); return false; }
            hers.ZeroCondAmount("IsDockSysInUse");
            port.ZeroCondAmount("IsDockSysInUse");
            return true;
        }

        /// <summary>A mooring part, made and put aboard as the game does it (CrewSim.MoorAddDockingPorts), facing as this airlock does.</summary>
        private static string Put(Ship ship, string kind, Vector2 at, CondOwner like)
        {
            string id = kind + DataHandler.GetNextID();
            CondOwner co = DataHandler.GetCondOwner(Part, id, null, false);
            if (co.strID != id) co.strID = id;
            co.tf.position = new Vector3(at.x, at.y, co.tf.position.z);
            co.Item.fLastRotation = Mathf.Repeat(Mathf.Round(like.tf.rotation.eulerAngles.z / 90f) * 90f, 360f);
            ship.AddCO(co, true);
            return co.strID;
        }

        // ---------------------------------------------------------------- held as a docked ship is

        /// <summary>"Docked, not counting moorings": the clamp's warning, its lamp, the docking page, and the jets go by it.</summary>
        [HarmonyPatch(typeof(Ship), "IsDocked")]
        internal static class AsDocked
        {
            private static void Postfix(Ship __instance, ref bool __result) { if (!__result) __result = Holds(__instance); }
        }

        /// <summary>To whoever asks whether these two are moored, they are docked: there is no UNMOOR button, and letting go needs clearance.</summary>
        [HarmonyPatch(typeof(Ship), "IsMooredWith")]
        internal static class NotMooredWith
        {
            private static void Postfix(Ship __instance, Ship ship, ref bool __result) { if (__result && Between(__instance, ship)) __result = false; }
        }

        /// <summary>The same with no other ship named. One may still have an asteroid in tow.</summary>
        [HarmonyPatch(typeof(Ship), "IsMoored")]
        internal static class NotMoored
        {
            private static void Postfix(Ship __instance, ref bool __result)
            {
                if (!__result || !Holds(__instance)) return;
                __result = !Drydock.Here(__instance) && __instance.GetDockedShipsAndPortIDs().Any(d => Moor(d.Key) && !Drydock.Here(d.Value));
            }
        }

        /// <summary>The station she is at, whose place in the sky is hers.</summary>
        [HarmonyPatch(typeof(Ship), "GetDockedBO")]
        internal static class AtStation
        {
            private static void Postfix(Ship __instance, Ship previous, ref Ship __result)
            {
                if (__result != null || Drydock.Here(__instance) || Drydock.Here(previous)) return;
                DockModel dock = At(__instance);
                if (dock != null) __result = CrewSim.system.GetShipByRegID(dock.Id);
            }
        }

        /// <summary>
        /// Nothing undoes this mooring but undocking: not the mooring console, a pilot's orders, nor the game's habit of casting off
        /// everything moored to a ship when something else undocks from her.
        /// </summary>
        [HarmonyPatch(typeof(CrewSim), "UnMoorShip")]
        internal static class NotCastOff
        {
            private static bool Prefix(Ship shipUs, Ship objShipThem) { return !Between(shipUs, objShipThem); }
        }

        [HarmonyPatch(typeof(Ship), "UnMoorFrom")]
        internal static class NotLetGo
        {
            private static bool Prefix(Ship __instance, Ship oldMooringTarget) { return !Between(__instance, oldMooringTarget); }
        }

        // ---------------------------------------------------------------- leaving

        /// <summary>Undocked, the mooring parts go from both. The game takes them away only when a mooring is undone.</summary>
        [HarmonyPatch(typeof(Ship), "Undock")]
        internal static class Leaves
        {
            private static void Postfix(Ship __instance, Ship objShip)
            {
                if (!Drydock.Here(__instance) && !Drydock.Here(objShip)) return;
                try { Sweep(__instance); Sweep(objShip); }
                catch (Exception e) { Report.Once("Clearing the open berth's moorings failed", e); }
            }
        }

        /// <summary>Takes away a ship's mooring parts that hold nothing, near or far.</summary>
        internal static void Sweep(Ship ship)
        {
            if (ship == null || ship.bDestroyed) return;
            HashSet<string> held = new HashSet<string>(ship.GetDockedShipsAndPortIDs().Keys, StringComparer.Ordinal);
            if (ship.json != null && ship.json.aDocked != null) held.UnionWith(ship.json.aDocked.Keys);
            Func<string, bool> stray = id => Moor(id) && !held.Contains(id);
            if (ship.LoadState > Ship.Loaded.Shallow)
                foreach (CondOwner co in ship.GetMappedCos().Values.Where(c => c != null && stray(c.strID)).ToList())
                {
                    ship.RemoveCO(co);
                    ship.GetMappedCos().Remove(co.strID);
                    co.Destroy();
                }
            List<string> ports = Ports(ship);
            if (ports != null) ports.RemoveAll(id => stray(id));
            if (ship.json == null) return;
            if (ship.json.aDockingPorts != null) ship.json.aDockingPorts = ship.json.aDockingPorts.Where(id => !stray(id)).ToArray();
            if (ship.json.aItems != null && ship.json.aItems.Any(i => i != null && stray(i.strID))) ship.json.aItems = ship.json.aItems.Where(i => i == null || !stray(i.strID)).ToArray();
        }

        // ---------------------------------------------------------------- a ship with no airlock

        /// <summary>Whether a ship has an exterior airlock fitted, near or far.</summary>
        internal static bool Airlock(Ship ship) { return ship == null || ship.HasDockingPorts; }

        /// <summary>
        /// The port lets no ship go that could not dock again. Asked after the game's own look at her bill, so a ship that owes hears of that first.
        /// </summary>
        [HarmonyPatch(typeof(Comms), "CheckDockingFees")]
        internal static class UpToCode
        {
            private static void Postfix(Ship ____ship, ShipMessage dto, ref Interaction __result)
            {
                if (__result == null || !Comms.ContainsClearance(__result.LootCTsThem) || !____ship.IsDockedWith(dto.SenderRegId) || Airlock(CrewSim.system.GetShipByRegID(dto.SenderRegId))) return;
                Interaction no = DataHandler.GetInteraction(DockModel.DenyAirlock);
                if (no == null) return;
                no.objUs = __result.objUs;
                no.objThem = __result.objThem;
                __result = no;
            }
        }

        /// <summary>A clearance to leave given before her last airlock came off is no longer good: the clamps hold, with the game's own "no clearance".</summary>
        [HarmonyPatch(typeof(GUIDockSys), "ClampEngage")]
        internal static class StillUpToCode
        {
            private static void Prefix(GUIDockSys __instance)
            {
                Ship ship = __instance.COSelf != null ? __instance.COSelf.ship : null;
                if (ship != null && ship.Comms.Clearance != null && Holds(ship) && !Airlock(ship)) ship.Comms.Clearance = null;
            }
        }

        /// <summary>
        /// The port a ship docks by. With none left the game goes on answering the last one's name, or nothing at all, which its own docking list
        /// cannot look up; and stepping through a ship's ports it can land on a mooring.
        /// </summary>
        [HarmonyPatch(typeof(Ship), "PrimaryDockingPortID", MethodType.Getter)]
        internal static class Active
        {
            private static void Postfix(Ship __instance, ref string __result)
            {
                List<string> ports = Ports(__instance);
                if (ports == null || !string.IsNullOrEmpty(__result) && !Moor(__result) && ports.Contains(__result)) return;
                __result = ports.FirstOrDefault(p => !string.IsNullOrEmpty(p) && !Moor(p)) ?? "";
            }
        }

        /// <summary>Some skies turn about the first airlock of the ship on screen. With none they turn about the middle of the screen, as the rest do.</summary>
        [HarmonyPatch(typeof(ParallaxController), "PositionLayers")]
        internal static class Skies
        {
            private static void Prefix(ref bool ___m_rotateDock, out bool __state)
            {
                Ship ship = CrewSim.shipCurrentLoaded;
                __state = ___m_rotateDock && (ship == null || ship.aDocksys == null || ship.aDocksys.Count == 0);
                if (__state) ___m_rotateDock = false;
            }
            private static void Finalizer(ref bool ___m_rotateDock, bool __state) { if (__state) ___m_rotateDock = true; }
        }

        /// <summary>The refusal, made from the game's own for unpaid fees.</summary>
        internal static void Define()
        {
            JsonInteraction like;
            if (DataHandler.dictInteractions == null || !DataHandler.dictInteractions.TryGetValue("SHIPUndockDenyUnpaidFee", out like)) return;
            JsonInteraction no = Family.Copy(like);
            no.strName = DockModel.DenyAirlock;
            no.strTitle = DockModel.DenyTitle;
            no.strDesc = DockModel.DenyText;
            DataHandler.dictInteractions[no.strName] = no;
            Equipment.Words(no);
        }
    }
}
