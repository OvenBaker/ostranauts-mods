using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using LitJson;
using Ostranauts.Events.DTOs;
using Ostranauts.ShipGUIs.MFD;
using Ostranauts.ShipGUIs.Trade;
using Ostranauts.Ships.Comms;
using UnityEngine.UI;

namespace Torchship
{
    /// <summary>
    /// Huygens Drydock (DockModel; docs/YARDS.md): a level of Cassini Spaceport with a berth of its own over an open
    /// deck (DrydockDeck.cs, OpenBerth.cs), a delivery bay and the two counters (Yards.cs). The game already knows levels of a station, by the bar in their registration:
    /// it offers their docks when Cassini gives clearance, keeps them off the nav map and lets the lift reach them. This
    /// makes the level, in a new game and in an old save alike, and mends the few places where the game takes every such
    /// level for a private home, or for a port of its own.
    /// </summary>
    internal static class Drydock
    {
        private const string Bin = "ItmStorageBin3x101";

        // ---------------------------------------------------------------- the definitions

        /// <summary>The bay's racking, the deck and the level's ship file. Called once the equipment is made.</summary>
        internal static void Define()
        {
            JsonCondOwner bin;
            JsonItemDef shape;
            if (DataHandler.dictShips == null || !DataHandler.dictCOs.TryGetValue(Bin, out bin) || !DataHandler.dictItemDefs.TryGetValue(bin.strItemDef, out shape)) return;
            DataHandler.dictCTs[DockModel.BayHolds] = new CondTrigger(DockModel.BayHolds, new[] { "IsCategoryHull", "IsPowerConduit" }, new[] { "IsInstalled" }, null, null) { bAND = false, fChance = 1f, fCount = 1f };
            DataHandler.dictItemDefs[DockModel.Bay] = Racking(shape);
            JsonCondOwner bay = Family.Copy(bin);
            bay.strName = bay.strItemDef = bay.strPortraitImg = DockModel.Bay;
            bay.strNameShort = "Bay"; bay.strNameFriendly = DockModel.BayName; bay.strDesc = DockModel.BayDesc;
            // Part of the building, as the game's kiosks are: nobody takes it out, breaks it or breaks it up.
            bay.aStartingConds = new[] { "IsHiddenInv=1.0x1", "IsInstalled=1.0x1", "IsIndestructable=1.0x1", "IsContainer=1.0x1", "IsOversized=1.0x1", "IsSolid=1.0x1", "IsRigid=1.0x1", "StatMass=1.0x400", "StatDamageMax=1.0x70" };
            bay.aUpdateCommands = new string[0];
            bay.mapPoints = new[] { "use,0,-56" };        // from the tile before the middle of the rollers
            bay.strContainerCT = DockModel.BayHolds; bay.nContainerWidth = DockModel.BayWide; bay.nContainerHeight = DockModel.BayHigh;
            DataHandler.dictCOs[DockModel.Bay] = bay;
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(DockModel.Resource))
            using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                DataHandler.dictShips[DockModel.File] = JsonMapper.ToObject<JsonShip[]>(r.ReadToEnd())[0];
            DrydockDeck.Define();
            OpenBerth.Define();
        }

        /// <summary>A unit of the bay: on the floor and filling every tile of it, as stock's racks fill theirs.</summary>
        private static JsonItemDef Racking(JsonItemDef bin)
        {
            const int wide = 5, deep = 6;
            JsonItemDef d = Family.Copy(bin);
            d.strName = d.strImg = DockModel.Bay; d.strImgNorm = DockModel.Bay + "n"; d.strImgDamaged = null;
            d.fZScale = 0.5f;
            d.nCols = wide;
            d.aSocketAdds = new string[wide * deep];
            for (int i = 0; i < d.aSocketAdds.Length; i++) d.aSocketAdds[i] = "TILFixtureAdds";
            d.aSocketReqs = Ringed("TILFloor", wide, deep);
            d.aSocketForbids = Ringed("TILObstruction", wide, deep);
            return d;
        }

        /// <summary>What every tile of a part wants, with nothing wanted of the tiles round it.</summary>
        private static string[] Ringed(string list, int wide, int deep)
        {
            string[] all = new string[(wide + 2) * (deep + 2)];
            for (int i = 0; i < all.Length; i++)
            {
                int c = i % (wide + 2), r = i / (wide + 2);
                all[i] = c == 0 || c > wide || r == 0 || r > deep ? "Blank" : list;
            }
            return all;
        }

        // ---------------------------------------------------------------- the level itself

        /// <summary>
        /// Called on a quiet frame after any ship is spawned whole, so once at least in every game played (Migration.Tick).
        /// Made as the game makes its stations at the start of a game (StarSystem.SpawnStation), but riding Cassini's own
        /// orbit instead of one more. From then on the save has it.
        /// </summary>
        internal static void Open()
        {
            StarSystem stars = CrewSim.system;
            Ship port = stars.GetShipByRegID(DockModel.Port);
            if (port == null || stars.GetShipByRegID(DockModel.Id) != null || !DataHandler.dictShips.ContainsKey(DockModel.File)) return;     // no file: this game version has none of our equipment
            Ship level = stars.SpawnShip(DockModel.File, DockModel.Id, Ship.Loaded.Shallow, Ship.Damage.New, stars.GetShipOwner(DockModel.Port), 100, true, DockModel.Port);
            level.strXPDR = DockModel.Id;
            level.bXPDRAntenna = true;
            level.Classification = Ship.TypeClassification.OrbitalStation;
            level.publicName = DockModel.Name;
            level.strLaw = port.strLaw;
            level.objSS.bIsBO = true;
            level.objSS.strBOPORShip = port.objSS.strBOPORShip;
            level.objSS.UpdateTime(StarSystem.fEpoch);
            level.ShipCO.SetCondAmount("StationMaintLvl", port.ShipCO.GetCondAmount("StationMaintLvl"));     // the port's own crew keep it in repair and its air clean
            level.ToggleVis(false);
            Plugin.Log.LogInfo(DockModel.Name + " is open at " + port.publicName + ".");
        }

        internal static bool Here(Ship ship) { return ship != null && ship.strRegID == DockModel.Id; }

        // ---------------------------------------------------------------- docking

        /// <summary>The list Cassini's clearance opens: the drydock by name and with its charge, at the corridor or in the open berth (OpenBerth.cs).</summary>
        [HarmonyPatch(typeof(MFDComms), "BuildInvIas")]
        internal static class Choice
        {
            private static void Postfix(List<Interaction> __result)
            {
                if (__result == null) return;
                for (int n = __result.Count - 1; n >= 0; n--)
                {
                    Interaction i = __result[n];
                    string offer = DockModel.Offer(i.strTitle);
                    if (offer == i.strTitle) continue;
                    i.strTitle = offer;
                    Interaction open = DataHandler.GetInteraction(i.strName);
                    open.objUs = i.objUs;
                    open.objThem = i.objThem;
                    open.strTitle = DockModel.OpenOffer;
                    __result.Insert(n + 1, open);
                }
            }
        }

        /// <summary>What the drydock answers: its name for its registration, and before a port is picked what it takes and costs. An answer about the open berth is marked as one, for the list of ports.</summary>
        [HarmonyPatch(typeof(Comms), "SendMessage", new[] { typeof(Interaction), typeof(string) })]
        internal static class Answer
        {
            private static void Postfix(Interaction ia, ShipMessage __result)
            {
                if (__result == null) return;
                __result.MessageText = DockModel.Named(__result.MessageText);
                if (__result.SenderRegId != DockModel.Id) return;
                if (ia.strName == "SHIPMultiDockSelectAllow")
                {
                    if (OpenBerth.Asking) ia.strTitle = DockModel.OpenOffer;
                    __result.MessageText += DockModel.Warning(DrydockDeck.Plan.Class, OpenBerth.Asking);
                }
                if (ia.strName.Contains("DoesNotFit") && DrydockDeck.Littered(CrewSim.system.GetShipByRegID(DockModel.Id))) __result.MessageText += DockModel.InTheWay;
            }
        }

        /// <summary>Every other page of the cockpit's side screens.</summary>
        [HarmonyPatch(typeof(GUIMFDDisplay), "ShowMenu")]
        internal static class Screens
        {
            private static void Prefix(MFDDTO mfdDto)
            {
                mfdDto.Title = DockModel.Named(mfdDto.Title);
                Rename(mfdDto.Left);
                Rename(mfdDto.Right);
            }
            private static void Rename(List<string> lines) { if (lines != null) for (int i = 0; i < lines.Count; i++) lines[i] = DockModel.Named(lines[i]); }
        }

        /// <summary>The ship's own log ("Docked with"), and the name over the fuel kiosk's screen.</summary>
        [HarmonyPatch(typeof(Ship), "LogAdd")]
        internal static class Logged
        {
            private static void Prefix(ref string strEntry) { strEntry = DockModel.Named(strEntry); }
        }

        [HarmonyPatch(typeof(GUIStationRefuel), "SetupFields")]
        internal static class FuelKiosk
        {
            private static void Postfix(TMPro.TMP_Text ___txtStationName) { if (___txtStationName != null) ___txtStationName.text = DockModel.Named(___txtStationName.text); }
        }

        /// <summary>The DOCKING button stands on the page of whoever gave the clearance. The drydock's is asked for on Cassini's page, so it stands there too.</summary>
        [HarmonyPatch(typeof(Comms), "HasClearanceWithTarget")]
        internal static class ClearedByPort
        {
            private static void Postfix(Comms __instance, string targetRegID, ref bool __result)
            {
                if (!__result && targetRegID == DockModel.Port) __result = __instance.Clearance != null && __instance.Clearance.TargetRegId == DockModel.Id;
            }
        }

        // ---------------------------------------------------------------- fees

        /// <summary>The berth charge, beside the game's own charges and on the same terms: once, on a real docking, for the player's ship.</summary>
        [HarmonyPatch(typeof(Ship), "AddDockingFees")]
        internal static class Charge
        {
            private static void Postfix(Ship __instance, Ship dockingTarget)
            {
                if (!Here(dockingTarget) || CrewSim.coPlayer == null || CrewSim.coPlayer.ship != __instance) return;
                Ledger.AddLI(new LedgerLI(DockModel.Port + DataHandler.GetString("GUI_REFUEL_PORT_SUFFIX"), CrewSim.coPlayer.strID, DockModel.BerthCharge, DockModel.ChargeLine, __instance.strRegID));
            }
        }

        /// <summary>
        /// The game bills a docking to the nearest port of a region, which is Cassini, but the undocking check and the fuel
        /// kiosk ask after the account of the station one stands in. Here they are one account.
        /// </summary>
        [HarmonyPatch(typeof(Ledger), "AddLI", new[] { typeof(LedgerLI) })]
        internal static class Billed
        {
            private static void Prefix(LedgerLI li) { if (li != null) li.strPayee = DockModel.Payee(li.strPayee); }
        }

        [HarmonyPatch(typeof(Ledger), "GetUnpaidLIs")]
        internal static class Unpaid
        {
            private static void Prefix(ref string strPayee) { strPayee = DockModel.Payee(strPayee); }
        }

        [HarmonyPatch(typeof(Ledger), "GetUnpaidAmount")]
        internal static class UnpaidSum
        {
            private static void Prefix(ref string strPayee) { strPayee = DockModel.Payee(strPayee); }
        }

        // ---------------------------------------------------------------- the lift, crew, and other ships

        /// <summary>The game lists every level as somebody's home. This one is a stop of its own, for the player and crew.</summary>
        [HarmonyPatch(typeof(JsonTransit), "GetConnectionsForKiosk")]
        internal static class Stops
        {
            private static void Postfix(CondOwner coKiosk, List<JsonTransitConnection> __result)
            {
                if (__result == null) return;
                __result.RemoveAll(c => c.strTargetRegID == DockModel.Id);
                if (coKiosk.ship != null && DockModel.Lift(coKiosk.ship.strRegID, DockModel.Id) && CrewSim.system.GetShipByRegID(DockModel.Id) != null)
                    __result.Add(new JsonTransitConnection { strLabelNameOptional = DockModel.Name, strTargetRegID = DockModel.Id, ctUserOptional = "TIsPlayerOrPlayerCrew", ctKioskDestination = "TIsTransitLift" });
            }
        }

        /// <summary>So that crew left on another level find their own way back to the ship, as they do between the port's own.</summary>
        [HarmonyPatch(typeof(JsonTransit), "IsTransitConnected")]
        internal static class Connected
        {
            private static void Postfix(string strRegIDHere, string strRegIDThere, ref bool __result) { __result = __result || DockModel.Lift(strRegIDHere, strRegIDThere); }
        }

        /// <summary>Asked for the station nearest a place, the game answers Cassini and never this level of it: prices, news, police and computer ships all go by that.</summary>
        [HarmonyPatch(typeof(StarSystem), "GetNearestStation")]
        internal static class Nearest
        {
            private static void Postfix(StarSystem __instance, ref Ship __result) { if (Here(__result)) __result = __instance.GetShipByRegID(DockModel.Port) ?? __result; }
        }

        /// <summary>The stations computer ships choose from to fly to.</summary>
        [HarmonyPatch(typeof(StarSystem), "GetStations")]
        internal static class Destinations
        {
            private static void Postfix(List<Ship> __result) { __result.RemoveAll(Here); }
        }

        // ---------------------------------------------------------------- the trade window

        /// <summary>The marked zones on the floor, for whoever of the player's crew stands at a counter here. The game looks only on the player's own ships.</summary>
        [HarmonyPatch(typeof(GUITradeBase), "GetZones")]
        internal static class Zones
        {
            private static void Postfix(GUITradeBase __instance, CondOwner ____coUser, Dictionary<JsonZone, Ship> ____mapZonesUser)
            {
                Ship here = __instance.COSelf.ship;
                if (!Here(here)) return;
                GUITrade window = __instance as GUITrade;
                bool selling = window != null && window.chkSell.isOn;
                foreach (JsonZone zone in here.GetZones("IsZoneBarter", ____coUser, false))
                    if (DockModel.Used(zone.strName, selling)) ____mapZonesUser[zone] = here;
            }
        }

        /// <summary>The drydock heads the list of places to send goods, and is picked when the window opens. With no ship docked the game would switch sending off.</summary>
        [HarmonyPatch(typeof(GUITradeBase), "SetShipDropDown")]
        internal static class SendTo
        {
            private static GUITradeBase opened;
            private static void Prefix(GUITradeBase __instance, out bool __state) { __state = __instance.chkSellToZone.isOn; }
            private static void Postfix(GUITradeBase __instance, bool __state, Dropdown ___ddShipSelection)
            {
                if (___ddShipSelection == null || !Here(__instance.COSelf.ship)) return;
                ___ddShipSelection.options.Insert(0, new Dropdown.OptionData(DockModel.Name));
                ___ddShipSelection.RefreshShownValue();
                ___ddShipSelection.interactable = __instance.chkSellToZone.interactable = true;
                __instance.chkSellToZone.isOn = __state || opened != __instance;
                opened = __instance;
            }
        }

        [HarmonyPatch(typeof(GUITradeBase), "GetSelectedBarterZoneShipId")]
        internal static class SentTo
        {
            private static void Postfix(ref string __result) { if (__result == DockModel.Name) __result = DockModel.Id; }
        }

        /// <summary>
        /// What does not go in the bay is refused at once. The game would first offer it to each thing already inside, in case
        /// one is a box: some hundreds of piles for each piece, which stops the game for seconds.
        /// </summary>
        [HarmonyPatch(typeof(Container), "AddCO")]
        internal static class BayFull
        {
            private static bool Prefix(Container __instance, CondOwner objCO, ref CondOwner __result)
            {
                if (objCO == null || objCO.bDestroyed || objCO.coStackHead != null || __instance.CO.strCODef != DockModel.Bay) return true;
                if (__instance.AllowedCO(objCO) && Room(__instance, objCO)) return true;
                __result = objCO;
                return false;
            }
            private static bool Room(Container bay, CondOwner co)
            {
                foreach (string cell in bay.gridLayout.gridID) if (string.IsNullOrEmpty(cell)) return true;
                foreach (CondOwner pile in bay.ContainedCOs) if (pile.CanStackOnItem(co) > 0) return true;
                return false;
            }
        }
    }
}
