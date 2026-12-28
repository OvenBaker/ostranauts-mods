using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Ostranauts.Ships.Comms;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// Moving a ship's transponder at a drydock (TransponderModel; docs/YARDS.md). In the game one that is taken out breaks four times in five, and only the
    /// port authority can mend it, so nobody building a ship can move it. Harbour control takes the lock off for a ship berthed at a drydock: asked over
    /// the radio, on the page where one asks to undock. Hers then always comes out whole. It keeps her ID, as the game has it.
    ///
    /// In return she leaves with it back in place. Harbour control looks when she asks for clearance, and the clamps look again.
    /// A replacement can always be had, so nobody is held for good by one that is lost.
    /// </summary>
    internal static class Transponders
    {
        private const string Uninstalled = "ItmTransponder01Loose", Data_ = "Data", Id = "strRegID", Fresh = "IsReadyTransponderReset";
        /// <summary>The game's two jobs that take a whole one out, as each ends. The list each picks its result from is mostly broken ones.</summary>
        private static readonly HashSet<string> Removals = new HashSet<string>(StringComparer.Ordinal) { "MSTransponder01OffUninstall", "MSTransponder01OnRUninstall" };

        internal static void Define()
        {
            JsonInteraction ask, say, no;
            JsonCond mark;
            if (DataHandler.dictInteractions == null || !DataHandler.dictInteractions.TryGetValue("SHIPUnDock", out ask) || !DataHandler.dictInteractions.TryGetValue("SHIPUndockAllow", out say)
                || !DataHandler.dictInteractions.TryGetValue("SHIPUndockDenyUnpaidFee", out no) || !DataHandler.dictConds.TryGetValue("StationHasGrav", out mark)) return;
            foreach (string[] a in TransponderModel.Asks) { JsonInteraction i = Made(ask, a); i.aInverse = new[] { a[3] }; i.ShipTestUs = null; }
            foreach (string[] a in TransponderModel.Says) Made(say, a).LootCTsThem = null;
            foreach (string[] a in TransponderModel.Refusals) Made(no, a);
            foreach (string[] c in new[] { new[] { TransponderModel.Released, "Transponder Released", "[us]'s transponder has been released by harbour control." }, new[] { TransponderModel.Fined, "Transponder Fine", "[us] has been fined for the transponder fitted." } })
            {
                JsonCond m = Family.Copy(mark);
                m.replacementValues = new List<TokenData>();
                m.strName = c[0]; m.strNameFriendly = c[1]; m.strDesc = c[2]; m.nDisplaySelf = m.nDisplayOther = 0;
                DataHandler.dictConds[m.strName] = m;
                Equipment.Words(m);
            }
        }

        private static JsonInteraction Made(JsonInteraction like, string[] text)
        {
            JsonInteraction i = Family.Copy(like);
            i.strName = text[0]; i.strTitle = text[1]; i.strDesc = text[2];
            DataHandler.dictInteractions[i.strName] = i;
            Equipment.Words(i);
            return i;
        }

        // ---------------------------------------------------------------- whose is whose

        /// <summary>The drydock this ship is berthed at, either way, or null.</summary>
        private static DockModel Berthed(Ship ship) { return ship == null ? null : Array.Find(DockModel.All, d => d.Id != ship.strRegID && ship.IsDockedWith(d.Id)); }

        internal static bool Released(Ship ship) { return ship != null && ship.ShipCO != null && ship.ShipCO.HasCond(TransponderModel.Released); }

        private static string IdOf(CondOwner co) { return co.GetGPMInfo(Data_, Id); }

        internal static TransponderCheck Look(Ship ship)
        {
            return TransponderModel.Look(ship.strRegID, ship.GetCOs(DataHandler.GetCondTrigger("TIsXPDRInstalled"), false, false, true).Select(IdOf));
        }

        /// <summary>
        /// Whether her own, undamaged and not fitted, is anywhere she or her crew could fetch it from: aboard, at the drydock, or in somebody's pocket there.
        /// One sold to a counter is not: it may never be on the shelf again.
        /// </summary>
        private static bool Loose(Ship ship)
        {
            return ship.GetCOs(DataHandler.GetCondTrigger("TIsTransponder01Uninstalled"), true, true, true).Any(co => IdOf(co) == ship.strRegID && !co.HasCond(Fresh) && co.RootParent("IsTraderNPC") == null);
        }

        /// <summary>What a pilot may ask of the drydock, after the game's own lines.</summary>
        [HarmonyPatch(typeof(Comms), "GetAvailableInteractions")]
        internal static class Offers
        {
            private static void Postfix(Ship ____ship, CondOwner caller, List<Interaction> __result)
            {
                if (__result == null || caller == null || !Drydock.Here(____ship) || !____ship.IsDockedWith(caller.ship) || !caller.OwnsShip(caller.ship.strRegID)) return;
                TransponderCheck now = Look(caller.ship);
                bool own = now == TransponderCheck.InOrder;
                if (own && !Released(caller.ship)) Offer(TransponderModel.AskRelease, ____ship, caller, __result);
                if (!own) Offer(TransponderModel.AskNew, ____ship, caller, __result);
            }
            private static void Offer(string name, Ship level, CondOwner caller, List<Interaction> to)
            {
                Interaction i = DataHandler.GetInteraction(name);
                if (i == null) return;
                i.objUs = caller;
                i.objThem = level.ShipCO;
                to.Add(i);
            }
        }

        // ---------------------------------------------------------------- what harbour control answers

        /// <summary>
        /// Every answer of a station's goes through the game's look at the bill, and here after it. A clearance, or a refusal over the bill, is an answer to
        /// a ship that wants to leave; ours are marked by name, and done as they are given.
        /// </summary>
        [HarmonyPatch(typeof(Comms), "CheckDockingFees")]
        internal static class Answers
        {
            [HarmonyPriority(Priority.Low)]
            private static void Postfix(Ship ____ship, ShipMessage dto, ref Interaction __result)
            {
                DockModel dock = Drydock.At(____ship);
                if (dock == null || __result == null || dto == null) return;
                Ship ship = CrewSim.system.GetShipByRegID(dto.SenderRegId);
                if (ship == null || !____ship.IsDockedWith(ship)) return;
                string say = null;
                if (__result.strName == TransponderModel.SayReleased) ship.ShipCO.SetCondAmount(TransponderModel.Released, 1.0);
                else if (__result.strName == TransponderModel.SayNew) say = Sell(dock, ____ship, ship, dto.Interaction.objUs);
                else if (Comms.ContainsClearance(__result.LootCTsThem) || __result.strName == "SHIPUndockDenyUnpaidFee") say = Leave(dock, ship, __result);
                if (say == null) return;
                Interaction no = DataHandler.GetInteraction(say);
                if (no == null) return;
                no.objUs = __result.objUs;
                no.objThem = __result.objThem;
                __result = no;
            }
        }

        /// <summary>Whether she may go, as far as her transponder is concerned: null, or what she is told instead of the answer she would have had.</summary>
        private static string Leave(DockModel dock, Ship ship, Interaction answer)
        {
            if (!Released(ship)) return null;
            TransponderCheck now = Look(ship);
            if (now == TransponderCheck.Another)
            {
                if (!ship.ShipCO.HasCond(TransponderModel.Fined))
                {
                    Drydock.Owe(dock, ship, TransponderModel.Fine, TransponderModel.FineLine);
                    ship.ShipCO.SetCondAmount(TransponderModel.Fined, 1.0);
                }
                return TransponderModel.DenyAnother;
            }
            // The bill is heard of first, as with everything else. Some pilots dock free, and the game never asks them for it: a fine is no docking fee.
            if (!Comms.ContainsClearance(answer.LootCTsThem)) return null;
            if (Ledger.GetUnpaidLIs(Drydock.Account(dock), CrewSim.coPlayer.strID, null, false, ship.strRegID).Any(l => l.strDesc == TransponderModel.FineLine)) return "SHIPUndockDenyUnpaidFee";
            if (now == TransponderCheck.Missing) return TransponderModel.DenyMissing;
            ship.ShipCO.ZeroCondAmount(TransponderModel.Fined);
            return null;
        }

        /// <summary>One with her own ID, set down in the drydock's Deliveries, or else with whoever asked for it. Null when it is done.</summary>
        private static string Sell(DockModel dock, Ship level, Ship ship, CondOwner asker)
        {
            if (Look(ship) == TransponderCheck.InOrder || Loose(ship)) return TransponderModel.SayAboard;
            CondOwner co = DataHandler.GetCondOwner(Uninstalled);
            if (co == null) return TransponderModel.SayNoRoom;
            co.ApplyGPMChanges(new[] { Data_ + "," + Id + "," + ship.strRegID });
            co.ZeroCondAmount(Fresh);        // set to a ship: the game would else set it to whichever it is first fitted in
            List<CondOwner> left = new List<CondOwner> { co };
            JsonZone zone;
            if (level.mapZones != null && level.mapZones.TryGetValue(DockModel.Deliveries, out zone))
            {
                CondTrigger ok = DataHandler.GetCondTrigger("TIsLootSpawnOK");
                left = TileUtils.DropCOsNearby(left, level, zone, level.GetCOsInZone(zone, ok, true), ok, true, false);
            }
            if (left.Count > 0 && (asker == null || asker.AddCO(co, false, true, true) != null))
            {
                co.Destroy();
                return TransponderModel.SayNoRoom;
            }
            Drydock.Owe(dock, ship, TransponderModel.Price, TransponderModel.PriceLine);
            return null;
        }

        // ---------------------------------------------------------------- taking it out, and leaving

        /// <summary>With the lock off, hers comes out whole. Another ship's, fitted there, goes by the game's own chances.</summary>
        [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
        internal static class Whole
        {
            private static void Prefix(Interaction __instance)
            {
                if (!Removals.Contains(__instance.strName) || __instance.objUs == null || !Released(__instance.objUs.ship) || Berthed(__instance.objUs.ship) == null || IdOf(__instance.objUs) != __instance.objUs.ship.strRegID) return;
                __instance.objLootModeSwitch = DataHandler.GetLoot(Uninstalled);
            }
        }

        /// <summary>A clearance got with the right one in place is no longer good once it is out: the clamps hold, with the game's own "no clearance".</summary>
        [HarmonyPatch(typeof(GUIDockSys), "ClampEngage")]
        internal static class StillInOrder
        {
            private static void Prefix(GUIDockSys __instance)
            {
                Ship ship = __instance.COSelf != null ? __instance.COSelf.ship : null;
                if (ship != null && ship.Comms.Clearance != null && Released(ship) && Berthed(ship) != null && Look(ship) != TransponderCheck.InOrder) ship.Comms.Clearance = null;
            }
        }

        /// <summary>Once she is away the lock is on again.</summary>
        [HarmonyPatch(typeof(Ship), "Undock")]
        internal static class Locked
        {
            private static void Postfix(Ship __instance, Ship objShip)
            {
                foreach (Ship s in new[] { __instance, objShip })
                    if (Released(s) && Berthed(s) == null) { s.ShipCO.ZeroCondAmount(TransponderModel.Released); s.ShipCO.ZeroCondAmount(TransponderModel.Fined); }
            }
        }
    }
}
