using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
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
    /// The drydocks (DockModel; docs/YARDS.md): each a level of a port with a berth of its own over an open
    /// deck (DrydockDeck.cs, OpenBerth.cs), a delivery bay and two counters (Yards.cs). The game already knows levels of a station, by the bar in their registration:
    /// it offers their docks when the port gives clearance, keeps them off the nav map and lets a lift or a train reach them. This
    /// makes the level, in a new game and in an old save alike, and mends the few places where the game takes every such
    /// level for a private home, or for a port of its own.
    /// </summary>
    internal static class Drydock
    {
        private const string Bin = "ItmStorageBin3x101";

        // ---------------------------------------------------------------- the definitions

        /// <summary>The bay's racking, the decks and the levels' ship files. Called once the equipment is made.</summary>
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
            foreach (DockModel dock in DockModel.Ready)
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(dock.Resource))
                using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                    DataHandler.dictShips[dock.File] = JsonMapper.ToObject<JsonShip[]>(r.ReadToEnd())[0];
                Stop(dock);
            }
            DrydockDeck.Define();
            DefineSize();
            OpenBerth.Define();
            Transponders.Define();
        }

        /// <summary>
        /// The game looks up where one can go from a level by its port and the bar. A port with no such level of its own, as on Mars, has no entry:
        /// it is given one. By train, that is the port and nowhere else; by lift, the stops the port's own two levels have for each other.
        /// </summary>
        private static void Stop(DockModel dock)
        {
            JsonTransit port, yard;
            Dictionary<string, JsonTransit> all = DataHandler.dictTransit;
            if (all == null || all.ContainsKey(dock.Port + "|") || !all.TryGetValue(dock.Port, out port) || !all.TryGetValue(dock.Yard, out yard)) return;
            JsonTransitConnection itself = Array.Find(port.aConnections, c => c.strTargetRegID == dock.Port);
            all[dock.Port + "|"] = new JsonTransit
            {
                strName = dock.Port + "|",
                aConnections = dock.Train
                    ? new[] { new JsonTransitConnection { strLabelNameOptional = itself != null ? itself.strLabelNameOptional : null, strTargetRegID = dock.Port, ctKioskOrigin = dock.Kiosk, ctKioskDestination = dock.Kiosk } }
                    : Array.FindAll(yard.aConnections, c => c.strTargetRegID == dock.Port).Concat(Array.FindAll(port.aConnections, c => c.strTargetRegID == dock.Yard)).ToArray()
            };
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
        /// Made as the game makes its stations at the start of a game (StarSystem.SpawnStation), but riding the port's own
        /// orbit instead of one more. From then on the save has it.
        /// </summary>
        internal static void Open()
        {
            foreach (DockModel dock in DockModel.Ready) Open(dock);
            gone = CrewSim.system;
        }

        /// <summary>The game whose levels have been gone over. Each load makes a new one.</summary>
        private static StarSystem gone;

        private static void Open(DockModel dock)
        {
            StarSystem stars = CrewSim.system;
            Ship port = stars.GetShipByRegID(dock.Port);
            if (port == null || !DataHandler.dictShips.ContainsKey(dock.File)) return;     // no file: this game version has none of our equipment
            Ship level = stars.GetShipByRegID(dock.Id);
            if (level != null) { Renew(dock, level); return; }
            level = stars.SpawnShip(dock.File, dock.Id, Ship.Loaded.Shallow, Ship.Damage.New, stars.GetShipOwner(dock.Port), 100, true, dock.Port);
            level.strXPDR = dock.Id;
            level.bXPDRAntenna = true;
            level.Classification = dock.Ground ? Ship.TypeClassification.GroundStation : Ship.TypeClassification.OrbitalStation;
            level.objSS.bGrounded = dock.Ground;
            level.publicName = dock.Name;
            level.strLaw = port.strLaw;
            level.objSS.bIsBO = true;
            level.objSS.strBOPORShip = port.objSS.strBOPORShip;
            level.objSS.UpdateTime(StarSystem.fEpoch);
            level.ShipCO.SetCondAmount("StationMaintLvl", port.ShipCO.GetCondAmount("StationMaintLvl"));     // the port's own crew keep it in repair and its air clean
            level.ToggleVis(false);
            Plugin.Log.LogInfo(dock.Name + " is open at " + port.publicName + ".");
        }

        private static readonly FieldInfo Ports = AccessTools.Field(typeof(Ship), "aDockingPorts"), FirstPort = AccessTools.Field(typeof(Ship), "strPrimaryDockingPortID");

        /// <summary>
        /// A save keeps the plan a level was made from, visited or not. Once each time a save is loaded, a level nobody has ever been to
        /// gets the plan of today. It stays the same ship to the game, with its registration, owner, orbit and radio: the game builds a
        /// level from this record when somebody first comes (StarSystem.SpawnShip), and until then nothing of it stands anywhere.
        /// </summary>
        private static void Renew(DockModel dock, Ship level)
        {
            if (ReferenceEquals(gone, CrewSim.system) || Ports == null || FirstPort == null || !Untouched(level)) return;
            JsonShip plan = DataHandler.dictShips[dock.File], now = level.json;
            if (Layout(now) == Layout(plan)) return;
            plan = plan.Clone();
            now.aItems = plan.aItems; now.aRooms = plan.aRooms; now.aZones = plan.aZones;
            now.aBGNames = plan.aBGNames; now.aBGXs = plan.aBGXs; now.aBGYs = plan.aBGYs;
            now.nRows = plan.nRows; now.nCols = plan.nCols; now.nO2PumpCount = plan.nO2PumpCount;
            now.aDockingPorts = plan.aDockingPorts; now.strPrimaryDockingPortID = plan.strPrimaryDockingPortID;
            // What the game has already read from the record, and writes back into the next save.
            level.vShipPos = now.vShipPos = plan.vShipPos;
            level.dimensions = now.dimensions = plan.dimensions;
            level.description = now.description = plan.description;
            level.strParallax = now.strParallax = plan.strParallax;
            Ports.SetValue(level, (plan.aDockingPorts ?? new string[0]).ToList());
            FirstPort.SetValue(level, plan.strPrimaryDockingPortID);
            Plugin.Log.LogInfo(dock.Name + ", where nobody has been yet, has been made again from its plan of today.");
        }

        /// <summary>
        /// Never built since it was made, with nobody and nothing on it, no ship docked, none cleared to come. The game notes a level's first
        /// visit, fills its rooms with air then (bPrefill until it has), and keeps a record of its own for each thing that has ever stood there.
        /// </summary>
        private static bool Untouched(Ship level)
        {
            JsonShip now = level.json;
            if (level.bDestroyed || level.LoadState != Ship.Loaded.Shallow || now == null || now.aItems == null) return false;
            if (!now.bPrefill || now.fLastVisit != 0.0 || now.fFirstVisit != 0.0 || level.fLastVisit != 0.0 || level.fFirstVisit != 0.0) return false;
            if (CrewSim.coPlayer == null || CrewSim.coPlayer.ship == level || level.GetPeople(false).Count > 0 || level.GetMappedCos().Count > 0) return false;
            if (Any(now.aCOs) || Any(now.aCrew) || Any(now.aPlaceholders) || now.aItems.Any(i => i.strID != null && DataHandler.dictCOSaves.ContainsKey(i.strID))) return false;
            if (now.aDocked != null && now.aDocked.Count > 0) return false;
            return !CrewSim.system.dictShips.Values.Any(s => s != null && s != level && (s.IsDockedWith(level) || level.IsDockedWith(s) || s.Comms != null && s.Comms.HasClearanceWithTarget(level.strRegID)));
        }

        private static bool Any(Array list) { return list != null && list.Length > 0; }

        /// <summary>All that a plan lays down, as text: the same for a plan and for a save's copy of it, which the game writes with its own empty lists and noughts.</summary>
        private static string Layout(JsonShip s)
        {
            StringBuilder t = new StringBuilder();
            Action<object> put = o => t.Append(o is float ? ((float)o).ToString("0.00", CultureInfo.InvariantCulture) : o).Append('|');
            Action<Array> all = list => { if (list != null) foreach (object o in list) put(o); t.Append('\n'); };
            put(s.nRows); put(s.nCols); put(s.vShipPos.x); put(s.vShipPos.y); all(s.aDockingPorts);
            foreach (JsonItem i in s.aItems)
            {
                put(i.strName); put(i.fX); put(i.fY); put(i.fRotation); put(i.strID); put(i.strParentID); put(i.strSlotParentID);
                if (i.aGPMSettings != null) foreach (JsonGUIPropMap m in i.aGPMSettings) { put(m.strName); all(m.dictGUIPropMap); }
                t.Append('\n');
            }
            if (s.aRooms != null) foreach (JsonRoom r in s.aRooms) { put(r.roomSpec); put(r.bVoid); all(r.aTiles); }
            if (s.aZones != null) foreach (JsonZone z in s.aZones) { put(z.strName); put(z.bTriggerOnOwner); put(z.strTargetPSpec); all(z.aTiles); all(z.aTileConds); all(z.categoryConds); }
            return t.ToString();
        }

        /// <summary>The drydock this level is, or null for any other ship.</summary>
        internal static DockModel At(Ship ship) { return ship == null ? null : DockModel.Of(ship.strRegID); }
        internal static bool Here(Ship ship) { return At(ship) != null; }

        /// <summary>
        /// Where there is weight, whoever steps off a ship's own tiles falls, and so does every loose thing left there, unless the game holds the ship to stand on
        /// the ground. It says so of a ship that docks at a ground station, but forgets it when that docking is loaded from a save, and never says it of a mooring,
        /// which is what holds a ship in the open berth. Said here after each of them, of every ship joined to the drydock and of the drydock itself.
        /// </summary>
        [HarmonyPatch]
        internal static class Grounded
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(Ship), "Dock", new[] { typeof(Ship), typeof(bool), typeof(string), typeof(string) });
                yield return AccessTools.Method(typeof(Ship), "MoorTo");
                yield return AccessTools.Method(typeof(Ship), "InitDocking");
                yield return AccessTools.Method(typeof(Ship), "Undock");
            }
            private static void Postfix(Ship __instance)
            {
                IReadOnlyList<Ship> joined = __instance.GetAllDockedShips();
                if (!OnGround(__instance) && (joined == null || !joined.Any(OnGround))) return;
                __instance.objSS.bGrounded = true;
                if (joined != null) foreach (Ship other in joined) if (other != null) other.objSS.bGrounded = true;
            }
            private static bool OnGround(Ship ship) { DockModel dock = At(ship); return dock != null && dock.Ground; }
        }

        // ---------------------------------------------------------------- docking

        /// <summary>The list the port's clearance opens: the drydock by name and with its charge, at the corridor or in the open berth (OpenBerth.cs).</summary>
        [HarmonyPatch(typeof(MFDComms), "BuildInvIas")]
        internal static class Choice
        {
            private static void Postfix(List<Interaction> __result)
            {
                if (__result == null) return;
                for (int n = __result.Count - 1; n >= 0; n--)
                {
                    Interaction i = __result[n];
                    DockModel dock = DockModel.Offered(i.strTitle);
                    if (dock == null) continue;
                    i.strTitle = dock.Corridor;
                    Interaction open = DataHandler.GetInteraction(i.strName);
                    open.objUs = i.objUs;
                    open.objThem = i.objThem;
                    open.strTitle = dock.OpenOffer;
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
                DockModel dock = DockModel.Of(__result.SenderRegId);
                if (dock == null) return;
                if (ia.strName == "SHIPMultiDockSelectAllow")
                {
                    if (OpenBerth.Asking) ia.strTitle = dock.OpenOffer;
                    __result.MessageText += dock.Warning(OpenBerth.Asking);
                }
                if (ia.strName.Contains("DoesNotFit") && DrydockDeck.Littered(CrewSim.system.GetShipByRegID(dock.Id))) __result.MessageText += dock.InTheWay;
                Ship asks = ia.strName == DockModel.DenySize ? CrewSim.system.GetShipByRegID(__result.ReceiverRegId) : null;
                if (asks != null) __result.MessageText += dock.SizeWords(asks.nCols, asks.nRows);
            }
        }

        /// <summary>
        /// A ship above the yard's class is told so in place of the list of ports or a clearance, so before anything is charged, and also in place of the game's own
        /// "does not fit", which gives no reason. Only a ship that asks to come in: one that lies here already may have been built out past the class, and stays and leaves as any other.
        /// </summary>
        [HarmonyPatch(typeof(Comms), "CheckDockingFees")]
        internal static class Size
        {
            private static void Postfix(Ship ____ship, ShipMessage dto, ref Interaction __result)
            {
                DockModel dock = At(____ship);
                if (dock == null || __result == null || dto == null || !Plugin.BerthLimits.Value) return;
                if (__result.strName != "SHIPMultiDockSelectAllow" && !__result.strName.Contains("DoesNotFit") && !Comms.ContainsClearance(__result.LootCTsThem)) return;
                Ship asks = CrewSim.system.GetShipByRegID(dto.SenderRegId);
                if (asks == null || ____ship.IsDockedWith(asks) || !dock.TooLarge(asks.nCols, asks.nRows)) return;
                Interaction no = DataHandler.GetInteraction(DockModel.DenySize);
                if (no == null) return;
                no.objUs = __result.objUs;
                no.objThem = __result.objThem;
                __result = no;
            }
        }

        /// <summary>The refusal, made from the game's own for a ship that does not fit.</summary>
        private static void DefineSize()
        {
            JsonInteraction like;
            if (DataHandler.dictInteractions == null || !DataHandler.dictInteractions.TryGetValue("SHIPDockWithShipDenyDoesNotFit", out like)) return;
            JsonInteraction no = Family.Copy(like);
            no.strName = DockModel.DenySize; no.strTitle = DockModel.DenySizeTitle; no.strDesc = DockModel.DenySizeText;
            no.ShipTestUs = null;
            DataHandler.dictInteractions[no.strName] = no;
            Equipment.Words(no);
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

        /// <summary>The DOCKING button stands on the page of whoever gave the clearance. A drydock's is asked for on its port's page, so it stands there too.</summary>
        [HarmonyPatch(typeof(Comms), "HasClearanceWithTarget")]
        internal static class ClearedByPort
        {
            private static void Postfix(Comms __instance, string targetRegID, ref bool __result)
            {
                DockModel dock = __result ? null : DockModel.At(targetRegID);
                if (dock != null) __result = __instance.Clearance != null && __instance.Clearance.TargetRegId == dock.Id;
            }
        }

        // ---------------------------------------------------------------- fees

        /// <summary>The berth charge, beside the game's own charges and on the same terms: once, on a real docking, for the player's ship.</summary>
        [HarmonyPatch(typeof(Ship), "AddDockingFees")]
        internal static class Charge
        {
            private static void Postfix(Ship __instance, Ship dockingTarget)
            {
                DockModel dock = At(dockingTarget);
                if (dock == null || CrewSim.coPlayer == null || CrewSim.coPlayer.ship != __instance) return;
                Owe(dock, __instance, dock.BerthCharge, dock.ChargeLine);
                if (dock.HourlyCharge > 0 && !Running().Any(l => l.strObjId == __instance.strRegID))
                    Ledger.AddLI(new LedgerLI(Account(dock), CrewSim.coPlayer.strID, dock.HourlyCharge, HourlyLine(dock), __instance.strRegID, LedgerLI.Frequency.Hourly));
            }
        }

        // The hourly charge is a line of the game's own among its repeating ones, so the game saves it, lists it and bills the first hour as it is added.

        private static string HourlyLine(DockModel dock) { return dock.HourlyLine(DataHandler.GetString("GUI_REFUEL_SERVICE_FACILITIES")); }
        private static DockModel Hourly(LedgerLI li) { return li.Repeats != LedgerLI.Frequency.Hourly ? null : Array.Find(DockModel.All, d => li.strDesc == HourlyLine(d)); }

        /// <summary>The player's hourly charges at drydocks that are running now.</summary>
        private static List<LedgerLI> Running()
        {
            return CrewSim.coPlayer == null ? new List<LedgerLI>() : Ledger.GetUnpaidLIs(null, CrewSim.coPlayer.strID, null, true).FindAll(l => Hourly(l) != null);
        }

        /// <summary>
        /// Ends every hourly charge whose ship is no longer the player's ship at that berth: gone, lost, or sold where she lies. The game ends its own only
        /// as a ship undocks, and only if she is the player's then. What has fallen due stays owed.
        /// </summary>
        private static void EndHourly()
        {
            foreach (LedgerLI li in Running())
            {
                Ship ship = CrewSim.system.GetShipByRegID(li.strObjId);
                if (ship == null || ship.bDestroyed || !ship.IsDockedWith(Hourly(li).Id) || CrewSim.coPlayer.ship != ship && CrewSim.system.GetShipOwner(li.strObjId) != CrewSim.coPlayer.strID) Ledger.RemoveLI(li);
            }
        }

        [HarmonyPatch(typeof(Ship), "RemoveDockingFees")]
        internal static class Leaves
        {
            private static void Postfix() { EndHourly(); }
        }

        /// <summary>
        /// The game adds up its hourly charges only over time skipped, for each whole hour of the skip; an hour that passes in play costs nothing. Ours is told
        /// as so much an hour, so it is billed for those too. The line's own time is the start of the last hour billed: the game saves it, and so nothing is billed twice.
        /// </summary>
        [HarmonyPatch(typeof(Ledger), "ProcessRepeating")]
        internal static class EachHour
        {
            private const double Hour = 3600.0;
            private static void Prefix() { if (!CrewSim.bShipEdit) EndHourly(); }
            private static void Postfix(double fTimeDelta)
            {
                if (CrewSim.bShipEdit) return;
                foreach (LedgerLI li in Running())
                {
                    for (double t = StarSystem.fEpoch - fTimeDelta + Hour; t <= StarSystem.fEpoch; t += Hour) li.fTime += Hour;       // those the game has just billed, counted as it counts them
                    while (StarSystem.fEpoch - li.fTime > Hour - 0.01)
                    {
                        li.fTime += Hour;
                        LedgerLI due = li.Clone();
                        due.Repeats = LedgerLI.Frequency.OneTime;
                        due.fTime = StarSystem.fEpoch;
                        due.strDesc += " (" + MathUtils.GetUTCFromS(li.fTime) + ")";
                        Ledger.AddLI(due);
                    }
                }
            }
        }

        /// <summary>Puts a sum on the player's account with the port, against this ship: what the port asks for before she may leave.</summary>
        internal static void Owe(DockModel dock, Ship ship, float sum, string line)
        {
            Ledger.AddLI(new LedgerLI(Account(dock), CrewSim.coPlayer.strID, sum, line, ship.strRegID));
        }

        internal static string Account(DockModel dock) { return dock.Port + DataHandler.GetString("GUI_REFUEL_PORT_SUFFIX"); }

        /// <summary>
        /// The game bills a docking to the nearest port of a region, which is the drydock's own, but the undocking check and the fuel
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

        // ---------------------------------------------------------------- the lift or train, crew, and other ships

        /// <summary>The game lists every level as somebody's home. A drydock is a stop of its own, for the player and crew, of the lifts or of the trains and never of both.</summary>
        [HarmonyPatch(typeof(JsonTransit), "GetConnectionsForKiosk")]
        internal static class Stops
        {
            private static void Postfix(CondOwner coKiosk, List<JsonTransitConnection> __result)
            {
                if (__result == null) return;
                __result.RemoveAll(c => DockModel.Of(c.strTargetRegID) != null);
                if (coKiosk.ship == null) return;
                foreach (DockModel dock in DockModel.All)
                {
                    // A train's kiosk shows where it is as well, as the game's own do: a line with one stop on it is no line.
                    bool here = dock.Train && coKiosk.ship.strRegID == dock.Id;
                    if ((here || DockModel.Linked(coKiosk.ship.strRegID, dock.Id)) && CrewSim.system.GetShipByRegID(dock.Id) != null && DataHandler.GetCondTrigger(dock.Kiosk).Triggered(coKiosk))
                        __result.Add(new JsonTransitConnection { strLabelNameOptional = dock.Name, strTargetRegID = dock.Id, ctUserOptional = "TIsPlayerOrPlayerCrew", ctKioskDestination = dock.Kiosk });
                }
            }
        }

        /// <summary>So that crew left on another level find their own way back to the ship, as they do between the port's own.</summary>
        [HarmonyPatch(typeof(JsonTransit), "IsTransitConnected")]
        internal static class Connected
        {
            private static void Postfix(string strRegIDHere, string strRegIDThere, ref bool __result) { __result = __result || DockModel.Linked(strRegIDHere, strRegIDThere); }
        }

        /// <summary>Asked for the station nearest a place, the game answers the port and never this level of it: prices, news, police and computer ships all go by that.</summary>
        [HarmonyPatch(typeof(StarSystem), "GetNearestStation")]
        internal static class Nearest
        {
            private static void Postfix(StarSystem __instance, ref Ship __result) { DockModel dock = At(__result); if (dock != null) __result = __instance.GetShipByRegID(dock.Port) ?? __result; }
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
                DockModel dock = At(__instance.COSelf.ship);
                if (___ddShipSelection == null || dock == null) return;
                ___ddShipSelection.options.Insert(0, new Dropdown.OptionData(dock.Name));
                ___ddShipSelection.RefreshShownValue();
                ___ddShipSelection.interactable = __instance.chkSellToZone.interactable = true;
                __instance.chkSellToZone.isOn = __state || opened != __instance;
                opened = __instance;
            }
        }

        [HarmonyPatch(typeof(GUITradeBase), "GetSelectedBarterZoneShipId")]
        internal static class SentTo
        {
            private static void Postfix(ref string __result) { foreach (DockModel dock in DockModel.All) if (__result == dock.Name) __result = dock.Id; }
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
